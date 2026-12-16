using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal enum EditTool { Crop, Draw, Arrow, Box, Redact }

internal struct EditMark {
    public EditTool kind;
    public Color color;
    public Rectangle rect;
    public Point start,end;
    public Point[] points;
}

internal static class EditorFx {
    internal static readonly Color[] InkColors={
        Color.FromArgb(232,72,85),   // Signal Red
        Color.FromArgb(242,193,78),  // Amber
        Color.FromArgb(80,210,130),  // Mint
        Color.FromArgb(90,175,255),  // Sky
        Color.FromArgb(245,246,248), // White
        Color.FromArgb(20,22,26)     // Ink Black
    };

    static int Clamp(int v){return v<0?0:v>255?255:v;}

    internal static float StraightenScale(int w,int h,float deg){
        if(Math.Abs(deg)<.01f||w<=0||h<=0)return 1f;
        double a=Math.Abs(deg)*Math.PI/180.0,c=Math.Cos(a),s=Math.Sin(a);
        return (float)Math.Max(c+s*h/w,c+s*w/h);
    }

    internal static void ApplySharpen(Bitmap bmp,int amount){
        if(amount<=0||bmp.Width<3||bmp.Height<3)return;
        float k=amount/55f;
        int w=bmp.Width,h=bmp.Height;
        var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        try{
            var prev=new int[w];var cur=new int[w];var next=new int[w];var dst=new int[w];
            Marshal.Copy(data.Scan0,prev,0,w);
            Marshal.Copy(IntPtr.Add(data.Scan0,data.Stride),cur,0,w);
            for(int y=1;y<h-1;y++){
                Marshal.Copy(IntPtr.Add(data.Scan0,(y+1)*data.Stride),next,0,w);
                dst[0]=cur[0];dst[w-1]=cur[w-1];
                for(int x=1;x<w-1;x++){
                    int c=cur[x],l=cur[x-1],r=cur[x+1],u=prev[x],d=next[x];
                    int a=(c>>24)&255;
                    int cr=(c>>16)&255,cg=(c>>8)&255,cb=c&255;
                    int ar=(((l>>16)&255)+((r>>16)&255)+((u>>16)&255)+((d>>16)&255))>>2;
                    int ag=(((l>>8)&255)+((r>>8)&255)+((u>>8)&255)+((d>>8)&255))>>2;
                    int ab=((l&255)+(r&255)+(u&255)+(d&255))>>2;
                    int nr=Clamp((int)(cr+(cr-ar)*k));
                    int ng=Clamp((int)(cg+(cg-ag)*k));
                    int nb=Clamp((int)(cb+(cb-ab)*k));
                    dst[x]=(a<<24)|(nr<<16)|(ng<<8)|nb;
                }
                Marshal.Copy(dst,0,IntPtr.Add(data.Scan0,y*data.Stride),w);
                var tmp=prev;prev=cur;cur=next;next=tmp;
            }
        }finally{bmp.UnlockBits(data);}
    }

    internal static void ApplyVignette(Graphics g,Rectangle bounds,int amount){
        if(amount<=0||bounds.Width<4||bounds.Height<4)return;
        int alpha=Math.Min(215,Math.Max(0,amount*215/100));
        var inflated=Rectangle.Inflate(bounds,bounds.Width/5,bounds.Height/5);
        using(var path=new GraphicsPath()){
            path.AddEllipse(inflated);
            using(var brush=new PathGradientBrush(path)){
                brush.CenterColor=Color.FromArgb(0,0,0,0);
                brush.SurroundColors=new[]{Color.FromArgb(alpha,0,0,0)};
                brush.FocusScales=new PointF(.42f,.42f);
                var state=g.Save();
                g.SetClip(bounds,CombineMode.Intersect);
                g.FillRectangle(brush,bounds);
                g.Restore(state);
            }
        }
    }

    internal static void PixelateArea(Graphics target,Bitmap src,Rectangle srcRect,Rectangle destRect,ImageAttributes attr){
        if(srcRect.Width<=0||srcRect.Height<=0||destRect.Width<=0||destRect.Height<=0)return;
        int cell=Math.Max(6,Math.Min(18,Math.Min(srcRect.Width,srcRect.Height)/8));
        int sw=Math.Max(1,(srcRect.Width+cell-1)/cell),sh=Math.Max(1,(srcRect.Height+cell-1)/cell);
        using(var tiny=new Bitmap(sw,sh,PixelFormat.Format32bppPArgb)){
            using(var tg=Graphics.FromImage(tiny)){
                tg.InterpolationMode=InterpolationMode.Bilinear;
                tg.PixelOffsetMode=PixelOffsetMode.Half;
                tg.DrawImage(src,new Rectangle(0,0,sw,sh),srcRect.X,srcRect.Y,srcRect.Width,srcRect.Height,GraphicsUnit.Pixel,attr);
            }
            var state=target.Save();
            target.InterpolationMode=InterpolationMode.NearestNeighbor;
            target.PixelOffsetMode=PixelOffsetMode.Half;
            target.DrawImage(tiny,destRect,0,0,sw,sh,GraphicsUnit.Pixel);
            target.Restore(state);
        }
    }

    static PointF MapPt(Point p,Rectangle crop,Rectangle dest){
        return new PointF(
            dest.X+(float)((p.X-crop.X)*(double)dest.Width/crop.Width),
            dest.Y+(float)((p.Y-crop.Y)*(double)dest.Height/crop.Height));
    }

    internal static void DrawMark(Graphics g,EditMark m,Rectangle crop,Rectangle dest,Bitmap src,ImageAttributes tone){
        if(crop.Width<=0||crop.Height<=0||dest.Width<=0||dest.Height<=0)return;
        if(m.kind==EditTool.Redact){
            var inter=Rectangle.Intersect(m.rect,crop);
            if(inter.Width<=0||inter.Height<=0)return;
            int dx=dest.X+(int)Math.Round((inter.X-crop.X)*(double)dest.Width/crop.Width);
            int dy=dest.Y+(int)Math.Round((inter.Y-crop.Y)*(double)dest.Height/crop.Height);
            int dw=Math.Max(1,(int)Math.Round(inter.Width*(double)dest.Width/crop.Width));
            int dh=Math.Max(1,(int)Math.Round(inter.Height*(double)dest.Height/crop.Height));
            PixelateArea(g,src,inter,new Rectangle(dx,dy,dw,dh),tone);
            return;
        }
        float w=Math.Max(2.2f,Math.Min(dest.Width,dest.Height)/170f);
        var state=g.Save();
        g.SetClip(dest,CombineMode.Intersect);
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Color outline=m.color.GetBrightness()<.35f?Color.FromArgb(160,255,255,255):Color.FromArgb(165,0,0,0);
        if(m.kind==EditTool.Box){
            var p0=MapPt(new Point(m.rect.Left,m.rect.Top),crop,dest);
            var p1=MapPt(new Point(m.rect.Right,m.rect.Bottom),crop,dest);
            var r=RectangleF.FromLTRB(p0.X,p0.Y,p1.X,p1.Y);
            if(r.Width>1&&r.Height>1){
                using(var op=new Pen(outline,w+2.2f){LineJoin=LineJoin.Round})g.DrawRectangle(op,r.X,r.Y,r.Width,r.Height);
                using(var p=new Pen(m.color,w){LineJoin=LineJoin.Round})g.DrawRectangle(p,r.X,r.Y,r.Width,r.Height);
            }
        }else if(m.kind==EditTool.Arrow){
            var a=MapPt(m.start,crop,dest);
            var b=MapPt(m.end,crop,dest);
            float dx=b.X-a.X,dy=b.Y-a.Y,len=(float)Math.Sqrt(dx*dx+dy*dy);
            if(len>3){
                float head=Math.Max(10f,w*4.4f);
                float ux=dx/len,uy=dy/len,px=-uy,py=ux;
                var shaftEnd=new PointF(b.X-ux*head*.65f,b.Y-uy*head*.65f);
                var tri=new[]{b,new PointF(b.X-ux*head+px*head*.45f,b.Y-uy*head+py*head*.45f),new PointF(b.X-ux*head-px*head*.45f,b.Y-uy*head-py*head*.45f)};
                using(var op=new Pen(outline,w+2.2f){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(op,a,shaftEnd);
                using(var ob=new SolidBrush(outline))g.FillPolygon(ob,new[]{
                    new PointF(b.X+ux*1.4f,b.Y+uy*1.4f),
                    new PointF(tri[1].X-ux*1.1f+px*1.3f,tri[1].Y-uy*1.1f+py*1.3f),
                    new PointF(tri[2].X-ux*1.1f-px*1.3f,tri[2].Y-uy*1.1f-py*1.3f)
                });
                using(var p=new Pen(m.color,w){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawLine(p,a,shaftEnd);
                using(var fb=new SolidBrush(m.color))g.FillPolygon(fb,tri);
            }
        }else if(m.kind==EditTool.Draw&&m.points!=null&&m.points.Length>=2){
            var pts=new PointF[m.points.Length];
            for(int i=0;i<pts.Length;i++)pts[i]=MapPt(m.points[i],crop,dest);
            using(var op=new Pen(outline,w+2f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawLines(op,pts);
            using(var p=new Pen(m.color,w){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawLines(p,pts);
        }
        g.Restore(state);
    }
}
