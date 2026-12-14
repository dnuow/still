using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
class Logo {
    static GraphicsPath Plate(float x,float y,float w,float h,float radius){
        var r=new GraphicsPath();
        r.AddArc(x,y,radius,radius,180,90);r.AddArc(x+w-radius,y,radius,radius,270,90);
        r.AddArc(x+w-radius,y+h-radius,radius,radius,0,90);r.AddArc(x,y+h-radius,radius,radius,90,90);r.CloseFigure();
        return r;
    }
    static byte[] Draw(int size){
        using(var bmp=new Bitmap(size,size))using(var g=Graphics.FromImage(bmp))using(var buffer=new MemoryStream()){
            g.ScaleTransform(size/64f,size/64f);
            g.SmoothingMode=SmoothingMode.AntiAlias;
            using(var frame=Plate(0,3,64,58,12))using(var face=Plate(1.5f,4.5f,61,55,10))
            using(var shade=new LinearGradientBrush(new Point(0,4),new Point(0,60),Color.White,Color.Black)){
                shade.InterpolationColors=new ColorBlend{Positions=new[]{0f,.055f,.48f,.51f,.95f,1f},Colors=new[]{Color.FromArgb(125,127,131),Color.FromArgb(75,76,83),Color.FromArgb(54,55,62),Color.FromArgb(43,44,49),Color.FromArgb(32,33,37),Color.FromArgb(47,48,52)}};
                g.FillPath(Brushes.Black,frame);g.FillPath(shade,face);
            }
            using(var shine=new LinearGradientBrush(new Point(0,16),new Point(0,48),Color.FromArgb(225,232,190),Color.FromArgb(166,177,126))){
                for(int i=0;i<3;i++){
                    int x=7+15*i;
                    Point[] bar={new Point(x,47),new Point(x+12,17),new Point(x+20,17),new Point(x+8,47)};
                    g.TranslateTransform(0,1.6f);g.FillPolygon(Brushes.Black,bar);g.TranslateTransform(0,-1.6f);
                    g.FillPolygon(shine,bar);
                }
            }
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
    static void Main(){
        int[] sizes={16,20,24,32,40,48,64,96,128,256};var all=Array.ConvertAll(sizes,Draw);
        using(var w=new BinaryWriter(File.Create("Still.ico"))){
            w.Write((short)0);w.Write((short)1);w.Write((short)sizes.Length);
            int offset=6+16*sizes.Length;
            for(int i=0;i<sizes.Length;i++){
                w.Write((byte)sizes[i]);w.Write((byte)sizes[i]);w.Write((short)0);w.Write((short)1);w.Write((short)32);
                w.Write(all[i].Length);w.Write(offset);offset+=all[i].Length;
            }
            foreach(var bytes in all)w.Write(bytes);
        }
        File.WriteAllBytes(@"bin\Still-logo.png",all[all.Length-1]);
    }
}
