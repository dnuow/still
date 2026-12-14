using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Path = System.IO.Path;

internal sealed partial class Frame {
    // Work only in the fresh test directory supplied by Build.ps1.
    void CheckBuild(){
        var art = new DrawingVisual();
        using(var c=art.RenderOpen()){
            c.DrawRectangle(new LinearGradientBrush(Hex("#1c2631"), Hex("#86a5bf"), 90),null,new Rect(0,0,1280,720));
            c.DrawEllipse(Brushes.Ivory,null,new Point(904,280),143,143);
            c.DrawGeometry(new SolidColorBrush(Hex("#18222c")),null,Geometry.Parse("M0 575 L300 372 680 620 1050 480 1280 580 V720 H0Z"));
        }
        var img = new RenderTargetBitmap(1280,720,96,96,PixelFormats.Pbgra32);
        img.Render(art);
        img.Freeze();
        Encode("source.png",img);
        Load("source.png");
        Verify(Path.GetFullPath("results"));
        File.Copy(Path.Combine("results","OK"),"OK");
    }
    void Render(string dest){
        win.UpdateLayout();Layout();win.UpdateLayout();
        var child=win.Content as FrameworkElement;
        var target=new RenderTargetBitmap((int)child.ActualWidth,(int)child.ActualHeight,96,96,PixelFormats.Pbgra32);
        target.Render(child);Encode(dest,target);
    }
    void Verify(string dir){
        Directory.CreateDirectory(dir);

        win.ShowInTaskbar=false;win.ShowActivated=false;win.Left=-17000;win.Top=-17000;
        win.WindowStartupLocation=WindowStartupLocation.Manual;win.Show();
        try{
            TestView(dir);
            Choose("Classic");
            Resize(new Point(0,0),new Point(Full.Width*.72,Full.Height*.65));
            Offset(selection,Full.Width*.20,Full.Height*.10);
            Render(Path.Combine(dir,"Crop.png"));
            var src=Output();
            if(Math.Abs((double)src.PixelWidth/src.PixelHeight-4.0/3)>.01)throw new Exception("Crop ratio");
            var dest=Path.Combine(dir,"test.png");Encode(dest,src);
            var check=Decode(dest);if(check.PixelWidth!=Crop.Width||check.PixelHeight!=Crop.Height)throw new Exception("Bad crop");
            var prev=selection;
            Mode(true);Render(Path.Combine(dir,"Wallpaper.png"));
            if(Output().PixelWidth!=sw||Output().PixelHeight!=sh)throw new Exception("Wallpaper size");
            fit=true;Choose(preset);
            Encode(Path.Combine(dir,"sample.jpg"),Output());
            Mode(false);if(selection!=prev)throw new Exception("Crop lost");
            Choose("Free");
            if(Hit(new Point(display.X+display.Width/2,display.Y+display.Height/2))!=5)throw new Exception("Free drag");
            Mode(true);Render(Path.Combine(dir,"Desktop.png"));Mode(false);
            Rotate(1);if(source.PixelHeight!=original.PixelWidth)throw new Exception("Bad rotation");
            Rotate(3);Choose("Wide");win.Width=842;win.Height=588;
            Render(Path.Combine(dir,"Small.png"));
            File.WriteAllText(Path.Combine(dir,"OK"),sw+" x "+sh);
        }finally{win.Close();}
    }
    void TestView(string dir){
        ShowView();win.UpdateLayout();Pump();
        Render(Path.Combine(dir,"Viewer.png"));
        FullScreen();win.UpdateLayout();FullScreen();win.UpdateLayout();
        var menu=surface.ContextMenu;menu.ApplyTemplate();foreach(var m in menu.Items.OfType<MenuItem>())m.ApplyTemplate();
        var start=file;
        var samples=Path.Combine(dir,"roll");Directory.CreateDirectory(samples);
        File.Copy(start,Path.Combine(samples,"Photo 1.png"));
        Encode(Path.Combine(samples,"Photo 2.jpg"),new TransformedBitmap(original,new RotateTransform(90)));
        File.Copy(start,Path.Combine(samples,"Photo 10.png"));
        Load(Path.Combine(samples,"Photo 1.png"));Pump();win.UpdateLayout();
        if(files.Length!=3||strip.Children.Count!=3)throw new Exception("Missing thumbs");
        Step(1);Pump();if(Path.GetFileName(file)!="Photo 2.jpg"||index!=1||original.PixelWidth!=720||N<TextBlock>("Info").Text.StartsWith("Cannot"))throw new Exception("Bad next image "+file);
        EditImage(false);Choose("Square");var cropCheck=Output();if(cropCheck.PixelWidth!=cropCheck.PixelHeight)throw new Exception("Wrong crop after navigation");ShowView();lower=true;Lights();win.UpdateLayout();
        sync=true;File.WriteAllText(Path.Combine(PaletteFolder,"desktop.css"),":root{--mint-desktop:#ABCDEF;}");Pump();
        if(accent!=Hex("#abcdef"))throw new Exception("Live sync failed");
        Render(Path.Combine(dir,"Strip.png"));
        File.WriteAllText(Path.Combine(PaletteFolder,"desktop.css"),":root{--mint-desktop:#bdc59b;}");Pump();
        lower=false;Load(start);Pump();win.UpdateLayout();
        ZoomView(1,Centre);if(scale!=1)throw new Exception("Actual size failed");
        ToggleStrip();FitPicture();Cycle();Cycle();Cycle();ToggleStrip();
        EditImage(true);win.UpdateLayout();if(!wall)throw new Exception("Wallpaper view");
        ShowView();EditImage(false);win.UpdateLayout();
        if(wall||viewing||board.ActualWidth<20)throw new Exception("View switch");
    }
    void Pump(){
        var wait=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(650)};
        timer.Tick+=delegate{timer.Stop();wait.Continue=false;};timer.Start();Dispatcher.PushFrame(wait);
    }
}
