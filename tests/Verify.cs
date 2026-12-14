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
    BitmapSource imgSolid(Color color){
        var v=new DrawingVisual();
        using(var c=v.RenderOpen())c.DrawRectangle(new SolidColorBrush(color),null,new Rect(0,0,68,42));
        var b=new RenderTargetBitmap(68,42,96,96,PixelFormats.Pbgra32);b.Render(v);b.Freeze();return b;
    }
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
            BeginHome();Render(Path.Combine(dir,"Start.png"));
            var timer=System.Diagnostics.Stopwatch.StartNew();
            OpenPaths(new[]{"source.png"});
            WaitFor(()=>original!=null);
            win.UpdateLayout();
            Stats("open generated 1280x720 PNG ms "+timer.ElapsedMilliseconds);
            if(Environment.GetEnvironmentVariable("STILL_PREVIEW_FILE")!=null){
                var sample=Environment.GetEnvironmentVariable("STILL_PREVIEW_FILE");
                var desk=Environment.GetEnvironmentVariable("STILL_PREVIEW_DESKTOP");
                if(!String.IsNullOrEmpty(desk))desktop=DesktopAccent.Sample(desk);
                Palette();Render(Path.Combine(dir,"StartColour.png"));
                OpenPaths(new[]{sample});WaitFor(()=>file==sample);Pump();
                Render(Path.Combine(dir,"Photo.png"));
                Preferences();Render(Path.Combine(dir,"PhotoOptions.png"));EndOptions(false);
                EditImage(false);Choose("Wide");N<TextBox>("ResizeWidth").Text="960";Render(Path.Combine(dir,"PhotoCrop.png"));ShowView();
                Compare();Spin();Pump();Render(Path.Combine(dir,"PhotoCompare.png"));Compare();
                Load("source.png");Pump();
            }
            TestView(dir);
            Choose("Classic");
            Resize(new Point(0,0),new Point(Full.Width*.72,Full.Height*.65));
            Offset(selection,Full.Width*.20,Full.Height*.10);
            Render(Path.Combine(dir,"Crop.png"));
            var src=Output();
            if(Math.Abs((double)src.PixelWidth/src.PixelHeight-4.0/3)>.01)throw new Exception("Crop ratio");
            var dest=Path.Combine(dir,"test.png");Encode(dest,src);
            var check=Decode(dest);if(check.PixelWidth!=Crop.Width||check.PixelHeight!=Crop.Height)throw new Exception("Bad crop");
            var width=N<TextBox>("ResizeWidth");width.Text="320";
            var resized=Output();if(resized.PixelWidth!=320||resized.PixelHeight!=240)throw new Exception("Resize mismatch");
            width.Text="0";if(B("Save").IsEnabled)throw new Exception("Invalid resize accepted");
            width.Clear();if(!B("Save").IsEnabled)throw new Exception("Original size");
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
        sync=true;Encode("wall.png",imgSolid(Colors.Blue));File.Move("wall.png",DesktopFile);Pump();
        if(accent!=Hex("#a4a4d8"))throw new Exception("Wallpaper sync failed "+accent);
        Render(Path.Combine(dir,"Strip.png"));
        File.Delete(DesktopFile);Encode("wall.png",imgSolid(Colors.Yellow));File.Move("wall.png",DesktopFile);Pump();
        if(accent!=Hex("#bdc59b"))throw new Exception("Fallback sync failed");
        Gallery();Pump();Render(Path.Combine(dir,"Gallery.png"));
        if(visible.Count!=3)throw new Exception("Sheet failed "+visible.Count);
        N<TextBox>("Find").Text="10";if(matches.Length!=1)throw new Exception("Search failed");
        SelectImage(0);Pump();if(gallery||files.Length!=1)throw new Exception("Select failed");
        Preferences();Render(Path.Combine(dir,"Options.png"));EndOptions(false);
        Compare();Spin();win.UpdateLayout();
        if(reference==null||original.PixelHeight!=1280)throw new Exception("Compare or spin");
        if(Pixel(new Point(Centre.X-20,Centre.Y))==null||Pixel(new Point(Centre.X+20,Centre.Y))==null)throw new Exception("Pixel probe");
        Render(Path.Combine(dir,"Compare.png"));Compare();Spin();Spin();Spin();
        var savedSet=Settings();
        ReadSettings(new[]{"sync=off","strip=bottom","step=10","custom=#DC9347","font=Arial","compact=True","noWall=True","sharp=True","wrap=False"});
        var set=Settings();ReadSettings(set);StyleView();
        if(!set.SequenceEqual(Settings())||accent!=Hex("#dc9347")||!compact||wrap||B("Desk").Visibility!=Visibility.Collapsed)throw new Exception("Options failed");
        ReadSettings(savedSet);StyleView();
        var stress=Path.Combine(dir,"large");Directory.CreateDirectory(stress);
        Encode("tiny.png",imgSolid(Colors.Blue));
        for(int n=0;n<1000;n++)File.Copy("tiny.png",Path.Combine(stress,"Shot "+n+".png"));
        var watch=System.Diagnostics.Stopwatch.StartNew();
        OpenDirectory(stress);WaitFor(()=>matches.Length==1000&&visible.Count>0);
        Stats("1000 filenames to first grid layout ms "+watch.ElapsedMilliseconds);
        for(int n=0;n<30;n++){shelf.ScrollToVerticalOffset(n*710);win.UpdateLayout();}
        Highlight(999);Pump();
        if(visible.Count>90||visible.Count==0||!visible.ContainsKey(999)||cache.Count>110)throw new Exception("Sheet limit "+visible.Count+" "+shelf.VerticalOffset);
        Stats("live tiles "+visible.Count+" cached thumbnails "+cache.Count);
        SelectImage(400);WaitFor(()=>index==400&&!gallery);
        for(int n=0;n<106;n++)Step(1);
        WaitFor(()=>pending<0);
        if(index!=506)throw new Exception("Rapid navigation "+index);
        Stats("106 next requests landed on index "+index);
        var last=file;
        File.WriteAllText("invalid.png","bad");OpenPaths(new[]{"invalid.png"});Pump();
        if(file!=last||!N<TextBlock>("Info").Text.StartsWith("Cannot open"))throw new Exception("Bad file recovery");
        win.Width=810;win.Height=574;Render(Path.Combine(dir,"Minimum.png"));win.Width=1170;win.Height=744;
        lower=false;Load(start);Pump();win.UpdateLayout();
        ZoomView(1,Centre);if(scale!=1)throw new Exception("Actual size failed");
        ToggleStrip();FitPicture();Cycle();Cycle();Cycle();ToggleStrip();
        EditImage(true);win.UpdateLayout();if(!wall)throw new Exception("Wallpaper view");
        ShowView();EditImage(false);win.UpdateLayout();
        if(wall||viewing||board.ActualWidth<20)throw new Exception("View switch");
    }
    void Stats(string text){
        using(var p=System.Diagnostics.Process.GetCurrentProcess()){
            File.AppendAllText("metrics.txt",text+"   working set MiB "+(p.WorkingSet64/1048576.0).ToString("0.0")+Environment.NewLine);
        }
    }
    void WaitFor(Func<bool> done){
        var watch=System.Diagnostics.Stopwatch.StartNew();
        while(!done()&&watch.ElapsedMilliseconds<6500)Pump(10);
        if(!done())throw new Exception("Timed out "+N<TextBlock>("Info").Text+" "+N<TextBlock>("StartStatus").Text);
    }
    void Pump(int ms=470){
        var wait=new DispatcherFrame();var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
        timer.Tick+=delegate{timer.Stop();wait.Continue=false;};timer.Start();Dispatcher.PushFrame(wait);
    }
}
