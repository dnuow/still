using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
internal static class StripeIcon {
    static GraphicsPath Plate(float x,float y,float w,float h,float radius){
        var r=new GraphicsPath();
        r.AddArc(x,y,radius,radius,180,90);r.AddArc(x+w-radius,y,radius,radius,270,90);
        r.AddArc(x+w-radius,y+h-radius,radius,radius,0,90);r.AddArc(x,y+h-radius,radius,radius,90,90);r.CloseFigure();
        return r;
    }
    internal static byte[] Draw(int size,Color accent){
        using(var bmp=new Bitmap(size,size))using(var g=Graphics.FromImage(bmp)){
            g.ScaleTransform(size/64f,size/64f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var frame=Plate(0,3,64,58,12))using(var face=Plate(1.5f,4.5f,61,55,10))
            using(var shade=new LinearGradientBrush(new Point(0,4),new Point(0,60),Color.White,Color.Black)){
                shade.InterpolationColors=new ColorBlend{Positions=new[]{0f,.055f,.48f,.51f,.95f,1f},Colors=new[]{Color.FromArgb(125,127,131),Color.FromArgb(75,76,83),Color.FromArgb(54,55,62),Color.FromArgb(43,44,49),Color.FromArgb(32,33,37),Color.FromArgb(47,48,52)}};
                g.FillPath(Brushes.Black,frame);g.FillPath(shade,face);
            }
            using(var shine=new LinearGradientBrush(new Point(0,16),new Point(0,48),Tint(accent,255,30),Tint(accent,0,13))){
                for(int i=0;i<3;i++){
                    int x=7+15*i;
                    Point[] bar={new Point(x,47),new Point(x+12,17),new Point(x+20,17),new Point(x+8,47)};
                    g.TranslateTransform(0,1.6f);g.FillPolygon(Brushes.Black,bar);g.TranslateTransform(0,-1.6f);
                    g.FillPolygon(shine,bar);
                }
            }
            return Encode(bmp);
        }
    }
    internal static byte[] Encode(Bitmap bmp){
        int size=bmp.Width;
        using(var buffer=new MemoryStream()){
            // Store small icons as native BGRA so Windows can paint the title icon without a PNG codec.
            if(size<=64){
                using(var w=new BinaryWriter(buffer)){
                    w.Write(40);w.Write(size);w.Write(size*2);w.Write((short)1);w.Write((short)32);
                    w.Write(new byte[24]);
                    for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++)w.Write(bmp.GetPixel(x,y).ToArgb());
                    w.Write(new byte[((size+31)/32)*4*size]);
                }
            }else bmp.Save(buffer,ImageFormat.Png);
            return buffer.ToArray();
        }
    }
    static Color Tint(Color c,int target,int percent){
        int baseWeight=100-percent;
        return Color.FromArgb((c.R*baseWeight+target*percent)/100,
            (c.G*baseWeight+target*percent)/100,(c.B*baseWeight+target*percent)/100);
    }
    internal static byte[] Render(Color accent,bool shell){
        int[] sizes=shell?new[]{16,20,24,32,40,48,64,96,128,256}:new[]{16,32,48};
        return Pack(sizes,n=>Draw(n,accent));
    }
    internal static byte[] Pack(int[] sizes,Converter<int,byte[]> draw){
        var all=Array.ConvertAll(sizes,draw);
        using(var buffer=new MemoryStream())
        using(var w=new BinaryWriter(buffer)){
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);
                w.Write(all[i].Length);w.Write(offset);offset+=all[i].Length;
            }
            foreach(var bytes in all)w.Write(bytes);
            return buffer.ToArray();
        }
    }
}
