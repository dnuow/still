using System;
using System.IO;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Windows.Shell;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Image=System.Windows.Controls.Image;
using Path=System.IO.Path;
internal sealed partial class Frame {
    [DllImport("shlwapi.dll", CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int StrCmpLogicalW(string a,string b);
    bool lower, browseWheel, singleRail;
    bool RailVisible{get{return files.Length>1?film:singleRail;}}
    bool viewing, sync=true, film=true, big, fitting=true;
    int mat, index, first, generation, scan;
    volatile int reelId;
    string[] files={};
    Canvas surface;
    StackPanel strip;
    Image print;
    double scale=1,px,py;
    Point panDown;
    WindowState previous;
    ResizeMode resize;
    Rect before;
    FileSystemWatcher listener;
    DispatcherTimer settle;
    Dictionary<string,BitmapSource> cache=new Dictionary<string,BitmapSource>(StringComparer.OrdinalIgnoreCase);
    static readonly string[] formats={".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff",".webp",".heic",".avif",".jfif"};
    void LoadSettings(){
        try{
            var p=File.ReadAllLines(Path.Combine(root,"view.ini"));
            lower=p.Contains("strip=bottom");browseWheel=p.Contains("wheel=browse");
            sync=!p.Contains("sync=off");film=!p.Contains("strip=off");mat=p.Contains("mat=1")?1:p.Contains("mat=2")?2:0;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void Persist(){
#if !TEST
        Safe(()=>{Directory.CreateDirectory(root);File.WriteAllLines(Path.Combine(root,"view.ini"),new[]{"sync="+(sync?"on":"off"),"strip="+(film?"on":"off"),"mat="+mat,"strip="+(lower?"bottom":"top"),"wheel="+(browseWheel?"browse":"zoom")});});
#endif
    }
    string PaletteFolder{get{
#if TEST
        return Path.GetFullPath("sync-test");
#else
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Vivaldi\Mint-UI");
#endif
    }}
    void Watch(){
        settle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
        settle.Tick+=delegate{settle.Stop();if(sync)Safe(Palette);};
        var path=PaletteFolder;
        if(!Directory.Exists(path))return;
        try{
            listener=new FileSystemWatcher(path,"desktop.css");
            FileSystemEventHandler notify=delegate{win.Dispatcher.BeginInvoke(new Action(()=>{settle.Stop();settle.Start();}));};
            listener.Changed+=notify;listener.Created+=notify;listener.Renamed+=(o,e)=>notify(o,e);
            listener.EnableRaisingEvents=true;
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    void SetupViewer(){
        surface=N<Canvas>("Surface");strip=N<StackPanel>("Reel");print=N<Image>("Print");
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(win.Dispatcher)); Watch();
        win.Closed+=delegate{if(listener!=null)listener.Dispose();settle.Stop();reelId++;scan++;generation++;};
        Click("Back",ShowView);
        Click("Exit",()=>win.Close());
        Click("SizeWin",()=>win.WindowState=win.WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal);
        Click("HideWin",()=>win.WindowState=WindowState.Minimized);
        Click("Browse",()=>OpenFile());
        Click("Film",ToggleStrip);
        Click("Desk",()=>EditImage(true));
        Click("Trim",()=>EditImage(false));
        Click("Screen",FullScreen);
        Click("RevealFile",()=>Process.Start("explorer.exe","/select,\""+file+"\""));
        Click("Duplicate",CopyView);
        Click("Sync",()=>{sync=!sync;Palette();Lights();Persist();});
        Click("Mat",Cycle);
        Click("Real",()=>ZoomView(1,Centre));Click("FitView",FitPicture);
        Click("Smaller",()=>ZoomView(scale/1.25,Centre));Click("Bigger",()=>ZoomView(scale*1.25,Centre));
        Click("Prev",()=>Step(-1));Click("Next",()=>Step(1));
        Click("PageL",()=>Reel(first-Capacity));Click("PageR",()=>Reel(first+Capacity));
        strip.SizeChanged+=delegate{if(viewing)Reel(index-Capacity/2);};
        strip.MouseWheel+=(o,e)=>{Reel(first+(e.Delta<0?3:-3));e.Handled=true;};
        surface.SizeChanged+=delegate{if(viewing)Position();};
        surface.MouseWheel+=(o,e)=>{if(browseWheel&&(Keyboard.Modifiers&ModifierKeys.Control)==0)Step(e.Delta>0?-1:1);else ZoomView(scale*Math.Pow(1.2,e.Delta/120.0),e.GetPosition(surface));e.Handled=true;};
        surface.MouseLeftButtonDown+=(o,e)=>{
            if(e.ClickCount==2){FullScreen();return;}
            panDown=e.GetPosition(surface);surface.CaptureMouse();
        };
        surface.MouseMove+=(o,e)=>{
            if(!surface.IsMouseCaptured)return;
            var here=e.GetPosition(surface);
            px+=here.X-panDown.X;py+=here.Y-panDown.Y;panDown=here;Position();
        };
        surface.MouseLeftButtonUp+=delegate{surface.ReleaseMouseCapture();};
        surface.MouseDown+=(o,e)=>{
            if(e.ChangedButton==MouseButton.Middle)FitPicture();
            if(e.ChangedButton==MouseButton.XButton1)Step(-1);
            if(e.ChangedButton==MouseButton.XButton2)Step(1);
        };
        MenuSetup();Lights();
    }
    void MenuSetup(){
        var menu=new ContextMenu{Background=new SolidColorBrush(Hex("#222428")),BorderBrush=Brushes.Black,
            BorderThickness=new Thickness(1),Padding=new Thickness(2),FontFamily=new FontFamily("Tahoma"),FontSize=12};
        Action<string,string,Action,Func<bool>> add=(name,key,action,state)=>{
            if(action==null){
                menu.Items.Add(new Separator{Height=2,Opacity=.28});return;
            }
            var row=new DockPanel{Width=213};
            var led=new TextBlock{Width=18,Text="▪",FontSize=14,Foreground=Brushes.Gainsboro};
            var keys=new TextBlock{Text=key,Foreground=Brushes.Silver,VerticalAlignment=VerticalAlignment.Center};
            DockPanel.SetDock(keys,Dock.Right);row.Children.Add(keys);row.Children.Add(led);
            row.Children.Add(new TextBlock{Text=name,VerticalAlignment=VerticalAlignment.Center});
            var item=new MenuItem{Background=Brushes.Transparent,Header=row,Foreground=Brushes.WhiteSmoke,Padding=new Thickness(8,1,9,1),Height=27};
            var temp=new ControlTemplate(typeof(MenuItem));
            var basePlate=new FrameworkElementFactory(typeof(Border));
            basePlate.SetValue(Border.PaddingProperty,new Thickness(9,1,9,1));
            basePlate.SetBinding(Border.BackgroundProperty,new System.Windows.Data.Binding("Background"){RelativeSource=new System.Windows.Data.RelativeSource(System.Windows.Data.RelativeSourceMode.TemplatedParent)});
            var presenter=new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.ContentSourceProperty,"Header");
            basePlate.AppendChild(presenter);temp.VisualTree=basePlate;
            
            var hi=new Trigger{Property=MenuItem.IsHighlightedProperty,Value=true};
            hi.Setters.Add(new Setter(MenuItem.BackgroundProperty,new SolidColorBrush(Hex("#494D54"))));temp.Triggers.Add(hi);item.ClearValue(MenuItem.BackgroundProperty);item.Template=temp;
            item.Click+=delegate{menu.IsOpen=false;Safe(action);};menu.Items.Add(item);
            menu.Opened+=delegate{led.Text=state!=null&&state()?"■":"";led.Foreground=(Brush)win.Resources["accent"];};
        };
        add("Open image","Ctrl+O",()=>OpenFile(),null);
        add("Show in folder","",()=>Process.Start("explorer.exe","/select,\""+file+"\""),null);
        add("Copy image","Ctrl+C",CopyView,null);
        add(null,null,null,null);
        add("Crop a copy","C",()=>EditImage(false),null);
        add("Set wallpaper…","W",()=>EditImage(true),null);
        add(null,null,null,null);
        add("Full screen","F11",FullScreen,()=>big);
        add("Thumbnail strip","G",ToggleStrip,()=>RailVisible);
        add("Strip at bottom","",()=>{lower=!lower;Lights();Persist();},()=>lower);
        add("Wheel browses photos","",()=>{browseWheel=!browseWheel;Persist();},()=>browseWheel);
        add("Match desktop accent","",()=>{sync=!sync;Palette();Lights();Persist();},()=>sync);
        add("Cycle background","B",Cycle,null);
        // Keep keyboard navigation and right-click dismissal native.
        var template=new ControlTemplate(typeof(ContextMenu));
        var casework=new FrameworkElementFactory(typeof(Border));
        casework.SetValue(Border.BorderBrushProperty,new SolidColorBrush(Hex("#686A70")));
        casework.SetValue(Border.BorderThicknessProperty,new Thickness(1));
        casework.SetValue(Border.PaddingProperty,new Thickness(3));
        casework.SetValue(Border.BackgroundProperty,new SolidColorBrush(Hex("#242529")));
        casework.AppendChild(new FrameworkElementFactory(typeof(ItemsPresenter)));
        template.VisualTree=casework;menu.Template=template;surface.ContextMenu=menu;
    }
    void CopyView(){Clipboard.SetImage(original);Text("Info","Image copied");}
    void NewPicture(){
        generation++;
        Text("Message","");
        print.Source=original;
        Text("Nameplate",Path.GetFileName(file));Text("Folder",Path.GetDirectoryName(file));
        string size="";
        try{var len=new FileInfo(file).Length;size=len>=1048576?(len/1048576.0).ToString("0.0")+" MB":Math.Ceiling(len/1024.0)+" KB";}catch(IOException){}
        Text("Info",original.PixelWidth+" × "+original.PixelHeight+"   "+size);
        N<Image>("Ambience").Source=Glow(original);
        FitPicture();
        index=Array.FindIndex(files,f=>String.Equals(f,file,StringComparison.OrdinalIgnoreCase));
        if(index>=0){UpdateStrip();return;}
        files=new[]{file};index=0;cache.Clear();UpdateStrip();
        ScanFolder();
    }
    // A low resolution colour wash keeps picture edges distinct without a live GPU blur.
    static BitmapSource Glow(BitmapSource photo){
        var v=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
        using(var c=v.RenderOpen())c.DrawImage(photo,new Rect(0,0,14,10));
        var sample=new RenderTargetBitmap(14,10,96,96,PixelFormats.Pbgra32);
        sample.Render(v);
        var pixels=new byte[14*10*4];sample.CopyPixels(pixels,56,0);
        for(int pass=0;pass<3;pass++){
            var copy=(byte[])pixels.Clone();
            for(int y=0;y<10;y++)for(int x=0;x<14;x++)for(int i=0;i<4;i++){
                int n=(y*14+x)*4+i;
                pixels[n]=(byte)((4*copy[n]+copy[x==0?n:n-4]+copy[x==13?n:n+4]+copy[y==0?n:n-56]+copy[y==9?n:n+56])/8);
            }
        }
        var glow=BitmapSource.Create(14,10,96,96,PixelFormats.Pbgra32,null,pixels,56);
        glow.Freeze();return glow;
    }
    async void ScanFolder(){
        int id=++scan;var dir=Path.GetDirectoryName(file);
        try{
            var paths=await Task.Run(()=>{
                var list=Directory.EnumerateFiles(dir).Where(f=>formats.Contains(Path.GetExtension(f),StringComparer.OrdinalIgnoreCase)).ToArray();
                Array.Sort(list,(a,b)=>StrCmpLogicalW(Path.GetFileName(a),Path.GetFileName(b)));
                return list;
            });
            if(id!=scan)return;
            var i=Array.FindIndex(paths,f=>String.Equals(f,file,StringComparison.OrdinalIgnoreCase));
            if(i<0)return;
            files=paths;index=i;UpdateStrip();
        }catch(Exception){if(id==scan)Note("Can't browse this folder.");}
    }
    int Capacity{get{return Math.Max(1,(int)strip.ActualWidth/99);}}
    void UpdateStrip(){
        Text("Count",(index+1).ToString("000")+" / "+files.Length.ToString("000"));
        B("Prev").IsEnabled=files.Length>1;B("Next").IsEnabled=files.Length>1;
        Lights();if(viewing&&RailVisible&&!big)Reel(index-Capacity/2);
    }
    static BitmapSource Thumb(string path){
        using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            var bmp=new BitmapImage();
            bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=f;bmp.DecodePixelWidth=130;bmp.EndInit();bmp.Freeze();return bmp;
        }
    }
    async void Reel(int at){
        if(!viewing||!RailVisible||big||files.Length<1||strip.ActualWidth<1)return;
        int count=Capacity,id=++reelId;
        first=Math.Max(0,Math.Min(files.Length-count,at));int last=Math.Min(first+count,files.Length);
        B("PageL").IsEnabled=first>0;B("PageR").IsEnabled=last<files.Length;
        strip.Children.Clear();
        var batch=new List<KeyValuePair<Image,string>>();
        for(int i=first;i<last;i++){
            int n=i;
            var item=files[n];
            var image=new Image{Stretch=Stretch.Uniform,Width=88,Height=57};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            var tile=new Button{Content=image,Width=95,Height=65,Margin=new Thickness(2,0,2,0),Padding=new Thickness(1),ToolTip=Path.GetFileName(item),Background=Brushes.Black,BorderBrush=Brushes.DimGray,Focusable=false};
            if(n==index){
                tile.SetResourceReference(Button.BorderBrushProperty,"accent");tile.SetResourceReference(Button.BackgroundProperty,"active");
                image.Source=original;
            }else if(cache.ContainsKey(item))image.Source=cache[item];
            else batch.Add(new KeyValuePair<Image,string>(image,item));
            tile.Click+=delegate{Go(n);};strip.Children.Add(tile);
        }
        foreach(var job in batch){
            if(id!=reelId)return;
            try{
                var bmp=await Task.Run(()=>Thumb(job.Value));
                if(id!=reelId)return;
                if(cache.Count>=90)cache.Clear();
                cache[job.Value]=bmp;job.Key.Source=bmp;
            }catch(Exception){var b=job.Key.Parent as Button;if(b!=null)b.Content=Path.GetExtension(job.Value).ToUpperInvariant();}
        }
    }
    int pending=-1;
    void Step(int d){if(files.Length>1)Go(((pending<0?index:pending)+d+files.Length)%files.Length);}
    async void Go(int n){
        if(n<0||n>=files.Length||!viewing)return;
        int id=++generation;string path=files[n];pending=n;
        try{
            var pic=await Task.Run(()=>{var bitmap=new WriteableBitmap(Decode(path));bitmap.Freeze();return bitmap;});
            if(id!=generation)return;
            Load(path,pic);
        }catch(Exception ex){if(id==generation)Note("Cannot open "+Path.GetFileName(path)+"  ·  "+ex.GetBaseException().Message);}
        finally{if(pending==n)pending=-1;}
    }
    void ShowView(){
        viewing=true;
        N<Border>("EditorPart").Visibility=Visibility.Collapsed;
        N<Grid>("Viewer").Visibility=Visibility.Visible;
        Lights();UpdateStrip();Position();if(win.IsActive)win.Focus();
    }
    void EditImage(bool wallpaper){
        if(big)FullScreen();
        viewing=false;reelId++;generation++;pending=-1;
        N<Grid>("Viewer").Visibility=Visibility.Collapsed;
        N<Border>("EditorPart").Visibility=Visibility.Visible;
        Mode(wallpaper);Layout();if(win.IsActive)board.Focus();
    }
    void Cycle(){mat=(mat+1)%3;Lights();Persist();}
    void ToggleStrip(){if(files.Length==1)singleRail=!singleRail;else film=!film;Lights();UpdateStrip();Persist();}
    void Lights(){
        Mark("Sync",sync);Mark("Film",RailVisible);
        B("Mat").Content=new[]{"Image glow","Graphite","Black"}[mat];
        N<Grid>("Monitor").Background=new SolidColorBrush(Hex(mat==2?"#000000":mat==1?"#242529":"#08090C"));
        N<Image>("Ambience").Visibility=mat==0?Visibility.Visible:Visibility.Collapsed;
        var grid=N<Grid>("Viewer");var rail=N<Border>("Rail");
        Grid.SetRow(rail,lower?2:1);Grid.SetRow(N<Grid>("Monitor"),lower?1:2);
        grid.RowDefinitions[1].Height=lower?new GridLength(1,GridUnitType.Star):GridLength.Auto;
        grid.RowDefinitions[2].Height=lower?GridLength.Auto:new GridLength(1,GridUnitType.Star);
        rail.Visibility=RailVisible&&!big?Visibility.Visible:Visibility.Collapsed;
        N<StackPanel>("Head").Visibility=N<Border>("Foot").Visibility=big?Visibility.Collapsed:Visibility.Visible;
    }
    void SetCaption(int height){
        var chrome=(WindowChrome)WindowChrome.GetWindowChrome(win).Clone();chrome.CaptionHeight=height;
        chrome.ResizeBorderThickness=new Thickness(height==0?0:6);WindowChrome.SetWindowChrome(win,chrome);
    }
    void FullScreen(){
        if(!big){
            previous=win.WindowState;resize=win.ResizeMode;
            var screen=System.Windows.Forms.Screen.FromHandle(new System.Windows.Interop.WindowInteropHelper(win).Handle).Bounds;
            var transform=PresentationSource.FromVisual(win).CompositionTarget.TransformFromDevice;
            win.WindowState=WindowState.Normal;before=new Rect(win.Left,win.Top,win.Width,win.Height);
            SetCaption(0);
            win.ResizeMode=ResizeMode.NoResize;
            var origin=transform.Transform(new Point(screen.X,screen.Y));
#if TEST
            origin=new Point(-15000,-15000);
#endif
            win.Left=origin.X;win.Top=origin.Y;win.Width=screen.Width*transform.M11;win.Height=screen.Height*transform.M22;
        }else{
            win.ResizeMode=resize;SetCaption(28);
            win.Left=before.X;win.Top=before.Y;win.Width=before.Width;win.Height=before.Height;win.WindowState=previous;
        }
        big=!big;Lights();UpdateStrip();
    }
    Point Centre{get{return new Point(surface.ActualWidth/2,surface.ActualHeight/2);}}
    void FitPicture(){fitting=true;px=py=0;Position();}
    void ZoomView(double s, Point at){
        double next=Clamp(s,.005,32),factor=next/scale;
        fitting=false;px=(px+Centre.X-at.X)*factor+at.X-Centre.X;py=(py+Centre.Y-at.Y)*factor+at.Y-Centre.Y;
        scale=next;Position();
    }
    void Position(){
        if(original==null||surface.ActualWidth<=0||surface.ActualHeight<=0)return;
        var c=Centre;
        if(fitting)scale=Math.Min(c.X*2/original.PixelWidth,c.Y*2/original.PixelHeight);
        double w=original.PixelWidth*scale,h=original.PixelHeight*scale;
        double dx=Math.Max(0,w/2-c.X),dy=Math.Max(0,h/2-c.Y);
        px=Clamp(px,-dx,dx);py=Clamp(py,-dy,dy);
        surface.Cursor=dx>.5||dy>.5?Cursors.Hand:Cursors.Arrow;
        Locate(print,new Rect(c.X-w/2+px,c.Y-h/2+py,w,h));
        Text("Percent",(scale*100).ToString("0.#")+"%");
        Mark("FitView",fitting);Mark("Real",!fitting&&Math.Abs(scale-1)<.001);
    }
    void ViewKey(KeyEventArgs e){
        bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
        if((Keyboard.Modifiers&ModifierKeys.Alt)!=0)return;
        if(ctrl){
            if(e.Key==Key.O)OpenFile();else if(e.Key==Key.C)CopyView();else return;
        }else switch(e.Key){
            case Key.F11:case Key.Enter:FullScreen();break;
            case Key.Escape:if(big)FullScreen();else win.Close();break;
            case Key.Right:case Key.PageDown:Step(1);break;
            case Key.Left:case Key.PageUp:Step(-1);break;
            case Key.Home:Go(0);break;case Key.End:Go(files.Length-1);break;
            case Key.Add:case Key.OemPlus:ZoomView(scale*1.25,Centre);break;
            case Key.Subtract:case Key.OemMinus:ZoomView(scale/1.25,Centre);break;
            case Key.D1:case Key.NumPad1:ZoomView(1,Centre);break;
            case Key.D0:case Key.NumPad0:FitPicture();break;
            case Key.G:ToggleStrip();break;
            case Key.B:Cycle();break;
            case Key.C:EditImage(false);break;case Key.W:EditImage(true);break;
            case Key.F5:cache.Clear();ScanFolder();break;
            default:return;
        }
        e.Handled=true;
    }
#if TEST
    void TestView(string dir){
        ShowView();win.UpdateLayout();Pump();
        Render(Path.Combine(dir,"Viewer.png"));
        FullScreen();win.UpdateLayout();FullScreen();win.UpdateLayout();
        var menu=surface.ContextMenu;menu.ApplyTemplate();foreach(var m in menu.Items.OfType<MenuItem>())m.ApplyTemplate();
        var start=file;
        var samples=Path.Combine(dir,"roll");Directory.CreateDirectory(samples);
        File.Copy(start,Path.Combine(samples,"Photo 1.png"));
        File.Copy(Path.Combine("..","faststone","trial-3","sample.jpg"),Path.Combine(samples,"Photo 2.jpg"));
        File.Copy(start,Path.Combine(samples,"Photo 10.png"));
        Load(Path.Combine(samples,"Photo 1.png"));Pump();win.UpdateLayout();
        if(files.Length!=3||strip.Children.Count!=3)throw new Exception("Missing thumbs");
        Step(1);Pump();if(Path.GetFileName(file)!="Photo 2.jpg"||index!=1||N<TextBlock>("Info").Text.StartsWith("Cannot"))throw new Exception("Bad next image "+file);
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
#endif
}
