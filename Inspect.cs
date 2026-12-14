using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using Image=System.Windows.Controls.Image;
using Path=System.IO.Path;
internal sealed partial class Frame {
    BitmapSource reference;
    string refName;
    double split=.5;
    bool inspecting;
    Image compare;
    Border divider;
    void InspectSetup(){
        compare=N<Image>("Reference");divider=N<Border>("Divider");
        Click("Compare",Compare);
        divider.MouseLeftButtonDown+=(o,e)=>{divider.CaptureMouse();e.Handled=true;};
        divider.MouseMove+=(o,e)=>{
            if(!divider.IsMouseCaptured)return;
            split=Clamp(e.GetPosition(surface).X/Math.Max(1,surface.ActualWidth),.04,.96);
            PlaceReference();
        };
        divider.MouseLeftButtonUp+=delegate{divider.ReleaseMouseCapture();};
        surface.MouseLeave+=delegate{N<Border>("Readout").Visibility=Visibility.Collapsed;};
    }
    void Compare(){
        reference=reference==null?original:null;split=.5;
        refName=reference!=null?Path.GetFileName(file):null;
        compare.Source=reference;
        N<Canvas>("LeftSide").Visibility=divider.Visibility=Vis(reference!=null);
        Text("RefName","A   "+refName);
        Mark("Compare",reference!=null);
        PlaceReference();
    }
    void PlaceReference(){
        if(reference==null||original==null||surface.ActualWidth<1)return;
        double x=Math.Round(surface.ActualWidth*split);
        var left=N<Canvas>("LeftSide");
        left.Width=x;left.Height=surface.ActualHeight;
        Locate(divider,new Rect(x-7,0,15,left.Height));
        double ratio=Math.Min(print.Width/reference.PixelWidth,print.Height/reference.PixelHeight);
        double w=ratio*reference.PixelWidth,h=ratio*reference.PixelHeight;
        Locate(compare,new Rect(Centre.X+px-w/2,Centre.Y+py-h/2,w,h));
        Text("RefName",reference==original?"A   Choose another image  →":"A   "+refName);
        N<TextBlock>("RefName").MaxWidth=Math.Max(0,x-44);
    }
    string Pixel(Point p){
        bool a=reference!=null&&p.X<N<Canvas>("LeftSide").Width;
        var img=a?compare:print;
        var bitmap=a?reference:original;
        if(bitmap==null||!(img.Width>0)||!(img.Height>0))return null;
        int x=(int)Math.Floor((p.X-Canvas.GetLeft(img))*bitmap.PixelWidth/img.Width);
        int y=(int)Math.Floor((p.Y-Canvas.GetTop(img))*bitmap.PixelHeight/img.Height);
        if(x<0||x>=bitmap.PixelWidth||y<0||y>=bitmap.PixelHeight)return null;
        var one=new CroppedBitmap(bitmap,new Int32Rect(x,y,1,1));
        var colour=new FormatConvertedBitmap(one,PixelFormats.Bgra32,null,0);
        var b=new byte[4];colour.CopyPixels(b,4,0);
        var hex=String.Format("#{0:X2}{1:X2}{2:X2}",b[2],b[1],b[0]);
        Text("Value",x+" , "+y+"    "+hex+"   "+Math.Round(b[3]*100/255.0)+"%");
        N<Border>("Chip").Background=new SolidColorBrush(Color.FromRgb(b[2],b[1],b[0]));
        return hex;
    }
    void Inspect(Point p,bool copy){
        try{
            var value=Pixel(p);
            var box=N<Border>("Readout");box.Visibility=Vis(value!=null);
            box.VerticalAlignment=p.Y>surface.ActualHeight-55?VerticalAlignment.Top:VerticalAlignment.Bottom;
            if(copy&&value!=null){Clipboard.SetText(value);Text("Value","Copied   "+value);}
        }catch(Exception){N<Border>("Readout").Visibility=Visibility.Collapsed;}
    }
    void Inspector(){
        inspecting=!inspecting;
        if(inspecting)Inspect(Mouse.GetPosition(surface),false);
        else N<Border>("Readout").Visibility=Visibility.Collapsed;
        Position();
    }
}
