using System.Drawing;
using System.IO;
using System.Drawing.Drawing2D;
class Logo {
    static byte[] Document(int size){
        using(var bitmap=new Bitmap(size,size))
        using(var g=Graphics.FromImage(bitmap))
        using(var page=new GraphicsPath())
        using(var outline=new Pen(Color.FromArgb(60,76,104),size<=24?4:4.8f))
        using(var fold=new SolidBrush(Color.FromArgb(219,237,255)))
        using(var sky=new LinearGradientBrush(new Point(0,21),new Point(0,55),Color.FromArgb(46,120,196),Color.FromArgb(116,191,249))){
            g.SmoothingMode=SmoothingMode.AntiAlias;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.ScaleTransform(size/64f,size/64f);
            outline.LineJoin=LineJoin.Round;
            page.AddArc(8,3,6,6,180,90);
            page.AddLine(11,3,42,3);
            page.AddLine(42,3,56,17);
            page.AddArc(50,55,6,6,0,90);
            page.AddArc(8,55,6,6,90,90);
            page.CloseFigure();
            g.FillPath(Brushes.White,page);
            var corner=new[]{new Point(42,3),new Point(42,17),new Point(56,17)};
            g.FillPolygon(fold,corner);
            g.DrawLines(outline,corner);
            g.DrawPath(outline,page);
            // Keep the picture square and simplify the landscape at small shell sizes.
            if(size>=32){
                g.FillRectangle(sky,15,21,34,34);
                using(var ridge=new SolidBrush(Color.FromArgb(42,110,179)))
                    g.FillPolygon(ridge,new[]{new Point(15,49),new Point(23,43),new Point(31,49),
                        new Point(42,40),new Point(49,45),new Point(49,55),new Point(15,55)});
                using(var frame=new Pen(Color.FromArgb(48,96,151),1.5f))
                    g.DrawRectangle(frame,15,21,34,34);
            }else{
                using(var tile=new SolidBrush(Color.FromArgb(37,110,185)))g.FillRectangle(tile,14,20,36,36);
            }
            for(int i=0;i<3;i++){
                float x=19.5f+i*7.5f;
                g.FillPolygon(Brushes.White,new[]{new PointF(x,45.5f),new PointF(x+6,30.5f),
                    new PointF(x+10,30.5f),new PointF(x+4,45.5f)});
            }
            return StripeIcon.Encode(bitmap);
        }
    }
    static void Main(){
        File.WriteAllBytes(@"bin\Still-image.ico",StripeIcon.Pack(new[]{16,20,24,32,40,48,64,96,128,256},Document));
        var silver=Color.FromArgb(230,232,236);
        File.WriteAllBytes("Still.ico",StripeIcon.Render(silver,true));
        File.WriteAllBytes(@"bin\Still-logo.png",StripeIcon.Draw(256,silver));
    }
}
