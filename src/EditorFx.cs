using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal enum EditTool { Crop, Draw, Arrow, Box, Redact, Pixelate, Blur }

internal struct EditMark {
    public EditTool kind;
    public Color color;
    public Rectangle rect;
    public Point start,end;
    public Point[] points;
}

internal static class EditorFx {
    // Separable binomial filter on the bounded, premultiplied selection.
    // Reuse both rows of scratch storage across marks and drag frames.
    static readonly int[] kernel={1,6,15,20,15,6,1};
    [ThreadStatic] static byte[] blurInput,blurTemp;
    internal static void BlurSelection(Bitmap sample){
        int w=sample.Width,h=sample.Height;
        int bytes=w*h*4;
        if(blurInput==null||blurInput.Length<bytes){
            blurInput=new byte[bytes];blurTemp=new byte[bytes];
        }
        var data=sample.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppPArgb);
        try{
            for(int y=0;y<h;y++)Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),blurInput,y*w*4,w*4);
            BlurRows(blurInput,blurTemp,w,h);
            BlurRows(blurTemp,blurInput,h,w);
            for(int y=0;y<h;y++)Marshal.Copy(blurInput,y*w*4,IntPtr.Add(data.Scan0,y*data.Stride),w*4);
        }finally{sample.UnlockBits(data);}
    }
    // Transpose on write so the second pass filters the other axis.
    static void BlurRows(byte[] from,byte[] to,int w,int h){
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int b=0,g=0,r=0,a=0;
            for(int k=0;k<kernel.Length;k++){
                int i=4*(y*w+Math.Max(0,Math.Min(w-1,x+k-3))),weight=kernel[k];
                b+=from[i]*weight;g+=from[i+1]*weight;r+=from[i+2]*weight;a+=from[i+3]*weight;
            }
            int pos=4*(x*h+y);
            to[pos]=(byte)((b+32)>>6);to[pos+1]=(byte)((g+32)>>6);
            to[pos+2]=(byte)((r+32)>>6);to[pos+3]=(byte)((a+32)>>6);
        }
    }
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
            int x=dest.X+(int)Math.Floor((inter.Left-crop.Left)*(double)dest.Width/crop.Width);
            int y=dest.Y+(int)Math.Floor((inter.Top-crop.Top)*(double)dest.Height/crop.Height);
            int right=dest.X+(int)Math.Ceiling((inter.Right-crop.Left)*(double)dest.Width/crop.Width);
            int bottom=dest.Y+(int)Math.Ceiling((inter.Bottom-crop.Top)*(double)dest.Height/crop.Height);
            g.FillRectangle(Brushes.Black,x,y,right-x,bottom-y);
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
