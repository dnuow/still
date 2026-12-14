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
    void SetupViewer(){
        surface=N<Canvas>("Surface");strip=N<StackPanel>("Reel");print=N<Image>("Print");
        System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(win.Dispatcher)); Watch();
        win.Closed+=delegate{closed=true;if(listener!=null)listener.Dispose();settle.Stop();reelId++;scan++;generation++;};
        Click("Back",ShowView);
        Click("Exit",()=>win.Close());
        Click("SizeWin",()=>win.WindowState=win.WindowState==WindowState.Normal?WindowState.Maximized:WindowState.Normal);
        Click("HideWin",()=>win.WindowState=WindowState.Minimized);
        Click("Browse",()=>OpenFile());
        Click("Film",ToggleStrip);
        Click("Desk",()=>EditImage(true));
        Click("Trim",()=>EditImage(false));
        Click("Screen",FullScreen);
        Click("RevealFile",RevealSource);
        Click("Duplicate",CopyView);
        Click("Sync",()=>{sync=!sync;if(sync)ReadDesktop();Palette();Lights();Persist();});
        Click("Mat",Cycle);
        Click("Real",()=>ZoomView(PixelScale,Centre));Click("FitView",FitPicture);
        Click("Smaller",()=>ZoomView(scale/1.25,Centre));Click("Bigger",()=>ZoomView(scale*1.25,Centre));
        Click("Prev",()=>Step(-1));Click("Next",()=>Step(1));
        Click("PageL",()=>Reel(first-Capacity));Click("PageR",()=>Reel(first+Capacity));
        N<Border>("RailSlot").SizeChanged+=delegate{if(viewing)Reel(index-Capacity/2);};
        strip.MouseWheel+=(o,e)=>{Reel(first+(e.Delta<0?3:-3));e.Handled=true;};
        surface.SizeChanged+=delegate{if(viewing)Position();};
        surface.MouseWheel+=(o,e)=>{if(browseWheel&&(Keyboard.Modifiers&ModifierKeys.Control)==0)Step(e.Delta>0?-1:1);else ZoomView(scale*Math.Pow(1+stepSize*.01,e.Delta/120.0),e.GetPosition(surface));e.Handled=true;};
        surface.MouseLeftButtonDown+=(o,e)=>{
            if(inspecting||Keyboard.Modifiers==ModifierKeys.Control){Inspect(e.GetPosition(surface),true);e.Handled=true;return;}
            if(e.ClickCount==2){FullScreen();return;}
            panDown=e.GetPosition(surface);surface.CaptureMouse();
        };
        surface.MouseMove+=(o,e)=>{
            if(inspecting)Inspect(e.GetPosition(surface),false);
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
        InspectSetup();SetupLibrary();MenuSetup();Lights();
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
        add("Browse folder","Tab",Gallery,null);
        add("Open folder…","Ctrl+Shift+O",PickFolder,null);
        add("Paste image","Ctrl+V",Paste,null);
        add("Show in folder","",RevealSource,null);
        add("Copy image","Ctrl+C",CopyView,null);
        add(null,null,null,null);
        add("Compare images","A",Compare,()=>reference!=null);
        add("Inspect pixel colour","I",Inspector,()=>inspecting);
        add("Rotate right","R",Spin,null);
        add("Save a copy…","Ctrl+S",Export,null);
        add("Crop a copy","C",()=>EditImage(false),null);
        add("Set wallpaper…","W",()=>EditImage(true),null);
        add(null,null,null,null);
        add("Full screen","F11",FullScreen,()=>big);
        add("Thumbnail strip","G",ToggleStrip,()=>RailVisible);
        add("Strip at bottom","",()=>{lower=!lower;Lights();Persist();},()=>lower);
        add("Wheel browses photos","",()=>{browseWheel=!browseWheel;Persist();},()=>browseWheel);
        add("Match desktop accent","",()=>{sync=!sync;if(sync)ReadDesktop();Palette();Lights();Persist();},()=>sync);
        add("Cycle background","B",Cycle,null);
        add("Customise…","Ctrl+,",Preferences,null);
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
    void RevealSource(){if(!pasted)Process.Start("explorer.exe","/select,\""+file+"\"");}
    void CopyView(){Clipboard.SetImage(original);Text("Info","Image copied");}
    void NewPicture(){
        generation++;pending=-1;
        Text("Message","");N<Border>("Readout").Visibility=Visibility.Collapsed;
        print.Source=original;
        Text("Nameplate",Path.GetFileName(file));Text("Folder",Path.GetDirectoryName(file));
        string size="";
        if(!pasted)try{var len=new FileInfo(file).Length;size=len>=1048576?(len/1048576.0).ToString("0.0")+" MB":Math.Ceiling(len/1024.0)+" KB";}catch(IOException){}
        Text("Info",original.PixelWidth+" × "+original.PixelHeight+"   "+size);
        N<Image>("Ambience").Source=mat==0?Glow(original):null;
        FitPicture();
        index=Array.FindIndex(files,f=>String.Equals(f,file,StringComparison.OrdinalIgnoreCase));
        if(index>=0){UpdateStrip();return;}
        files=new[]{file};index=0;cache.Clear();UpdateStrip();if(pasted)return;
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
            var paths=await Task.Run(()=>Sorted(dir));
            if(id!=scan||closed)return;
            var i=Array.FindIndex(paths,f=>String.Equals(f,file,StringComparison.OrdinalIgnoreCase));
            if(i<0)return;
            files=paths;index=i;UpdateStrip();if(gallery&&location==dir)Present(files,dir);
        }catch(Exception){if(id==scan)Note("Can't browse this folder.");}
    }
    int Capacity{get{return Math.Max(1,(int)N<Border>("RailSlot").ActualWidth/railSize);}}
    void UpdateStrip(){
        Text("Count",(index+1).ToString("000")+" / "+files.Length.ToString("000"));
        B("Prev").IsEnabled=files.Length>1;B("Next").IsEnabled=files.Length>1;
        Lights();if(viewing&&RailVisible&&!big)Reel(index-Capacity/2);else{reelId++;strip.Children.Clear();}
    }
    static BitmapSource Thumb(string path){return Decode(path,220);}
    async void Reel(int at){
        if(!viewing||!RailVisible||big||files.Length<1||gallery||N<Border>("RailSlot").ActualWidth<1)return;
        int count=Capacity,id=++reelId;
        first=Math.Max(0,Math.Min(files.Length-count,at));int last=Math.Min(first+count,files.Length);
        B("PageL").IsEnabled=first>0;B("PageR").IsEnabled=last<files.Length;
        strip.Children.Clear();
        var batch=new List<KeyValuePair<Image,string>>();
        for(int i=first;i<last;i++){
            int n=i;
            var item=files[n];
            var image=new Image{Stretch=Stretch.Uniform,Width=railSize-11,Height=railSize*.57};
            RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
            var tile=new Button{Content=image,Width=railSize-4,Height=railSize*.65,Margin=new Thickness(2,0,2,0),Padding=new Thickness(1),ToolTip=Path.GetFileName(item),Background=Brushes.Black,BorderBrush=Brushes.DimGray,Focusable=false};
            if(n==index){
                tile.SetResourceReference(Button.BorderBrushProperty,"accent");tile.SetResourceReference(Button.BackgroundProperty,"active");
                image.Source=original;
            }else if(cache.ContainsKey(item))image.Source=cache[item];
            else batch.Add(new KeyValuePair<Image,string>(image,item));
            tile.Click+=delegate{Go(n);};strip.Children.Add(tile);
        }
        foreach(var job in batch){
            if(id!=reelId||closed)return;
            await smallJobs.WaitAsync();
            try{
                if(id!=reelId||closed)return;
                var bmp=await Task.Run(()=>Thumb(job.Value));
                if(id!=reelId||closed)return;
                Remember(job.Value,bmp);job.Key.Source=bmp;
            }catch(Exception){var b=job.Key.Parent as Button;if(b!=null)b.Content=Path.GetExtension(job.Value).ToUpperInvariant();}
            finally{smallJobs.Release();}
        }
    }
    int pending=-1;
    void Step(int d){
        if(files.Length<2)return;
        int n=(pending<0?index:pending)+d;
        Go(wrap?(n+files.Length)%files.Length:n);
    }
    void Go(int n){
        if(n<0||n>=files.Length||!viewing)return;
        Request(files[n],n,false,null);
    }
    readonly System.Threading.SemaphoreSlim loader=new System.Threading.SemaphoreSlim(1);
    async void Request(string path,int n,bool editor,string[] list){
        int id=++generation;pending=n;
        if(original==null&&!gallery)Note("Opening "+Path.GetFileName(path)+"…");
        await loader.WaitAsync();
        try{
            if(closed||id!=generation)return;
            var pic=await Task.Run(()=>Decode(path));
            if(closed||id!=generation)return;
            scan++;CloseSheet();
            if(list!=null&&list.Length>0)files=list;
            else if(n<0)files=new string[0];
            pending=-1;Load(path,pic);
            if(editor)EditImage(false);else if(!viewing)ShowView();else{Page();if(win.IsActive)win.Focus();}
        }catch(Exception ex){if(!closed&&id==generation)Note("Cannot open "+Path.GetFileName(path)+"  ·  "+ex.GetBaseException().Message);}
        finally{loader.Release();if(id==generation)pending=-1;}
    }
    void ShowView(){
        viewing=true;
        N<Border>("EditorPart").Visibility=Visibility.Collapsed;
        N<Grid>("Viewer").Visibility=Visibility.Visible;
        Lights();if(original!=null)UpdateStrip();Position();if(win.IsActive)win.Focus();
    }
    void EditImage(bool wallpaper){
        if(big)FullScreen();
        N<Image>("Backdrop").Source=N<Image>("Ambience").Source;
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
        var wash=N<Image>("Ambience");
        wash.Visibility=Vis(mat==0);
        if(mat==0&&wash.Source==null&&original!=null)wash.Source=Glow(original);
        var grid=N<Grid>("Viewer");var rail=N<Border>("Rail");
        Grid.SetRow(rail,lower?2:1);Grid.SetRow(N<Grid>("Monitor"),lower?1:2);
        grid.RowDefinitions[1].Height=lower?new GridLength(1,GridUnitType.Star):GridLength.Auto;
        grid.RowDefinitions[2].Height=lower?GridLength.Auto:new GridLength(1,GridUnitType.Star);
        rail.Visibility=RailVisible&&!big?Visibility.Visible:Visibility.Collapsed;
        N<StackPanel>("Head").Visibility=Vis(!big);
        Page();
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
    double PixelScale{get{var src=PresentationSource.FromVisual(win);return src==null?1:src.CompositionTarget.TransformFromDevice.M11;}}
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
        if(fitting)scale=Math.Min(shrinkOnly?PixelScale:double.MaxValue,Math.Min(c.X*2/original.PixelWidth,c.Y*2/original.PixelHeight));
        RenderOptions.SetBitmapScalingMode(print,sharp&&scale>PixelScale?BitmapScalingMode.NearestNeighbor:BitmapScalingMode.HighQuality);
        double w=original.PixelWidth*scale,h=original.PixelHeight*scale;
        double dx=Math.Max(0,w/2-c.X),dy=Math.Max(0,h/2-c.Y);
        px=Clamp(px,-dx,dx);py=Clamp(py,-dy,dy);
        surface.Cursor=inspecting?Cursors.Cross:dx>.5||dy>.5?Cursors.Hand:Cursors.Arrow;
        Locate(print,new Rect(c.X-w/2+px,c.Y-h/2+py,w,h));
        PlaceReference();
        Text("Percent",(scale*100/PixelScale).ToString("0.#")+"%");
        Mark("FitView",fitting);Mark("Real",!fitting&&Math.Abs(scale-PixelScale)<.001);
    }
    void ViewKey(KeyEventArgs e){
        bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
        if((Keyboard.Modifiers&ModifierKeys.Alt)!=0)return;
        if(ctrl){
            if(e.Key==Key.O)OpenFile();else if(e.Key==Key.C)CopyView();else if(e.Key==Key.S)Export();else return;
        }else switch(e.Key){
            case Key.A:Compare();break;case Key.I:Inspector();break;
            case Key.Tab:Gallery();break;case Key.R:Spin();break;
            case Key.F11:case Key.Enter:FullScreen();break;
            case Key.Escape:if(inspecting)Inspector();else if(reference!=null)Compare();else if(big)FullScreen();else win.Close();break;
            case Key.Right:case Key.PageDown:Step(1);break;
            case Key.Left:case Key.PageUp:Step(-1);break;
            case Key.Home:Go(0);break;case Key.End:Go(files.Length-1);break;
            case Key.Add:case Key.OemPlus:ZoomView(scale*1.25,Centre);break;
            case Key.Subtract:case Key.OemMinus:ZoomView(scale/1.25,Centre);break;
            case Key.D1:case Key.NumPad1:ZoomView(PixelScale,Centre);break;
            case Key.D0:case Key.NumPad0:FitPicture();break;
            case Key.G:ToggleStrip();break;
            case Key.B:Cycle();break;
            case Key.C:EditImage(false);break;case Key.W:EditImage(true);break;
            case Key.F5:if(!pasted){cache.Clear();Request(file,-1,false,null);}break;
            default:return;
        }
        e.Handled=true;
    }
}
