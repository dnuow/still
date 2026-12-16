using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

partial class Still:Form {
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    [DllImport("shlwapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]static extern int StrCmpLogicalW(string a,string b);
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool SystemParametersInfoW(uint action,uint param,string file,uint flags);
    const string Types="*.png;*.apng;*.jpg;*.jpeg;*.jpe;*.jfif;*.bmp;*.dib;*.gif;*.tif;*.tiff;*.webp;*.heic;*.heif;*.avif;*.jxl;*.jxr;*.wdp;*.hdp;*.dds;*.tga;*.qoi;*.cr2;*.nef;*.arw;*.dng;*.orf;*.rw2;*.ico;*.cur";
    static readonly string[] extensions=Types.Replace("*","").Split(';');
    static readonly HashSet<string> supportedExtensions=new HashSet<string>(extensions,StringComparer.OrdinalIgnoreCase);
    static string ResolveHome(){
        string dir=AppDomain.CurrentDomain.BaseDirectory;
        if(File.Exists(Path.Combine(dir,"portable.txt")))return Path.Combine(dir,"Data");
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Still");
    }
    static readonly string home=ResolveHome();
    static readonly string wallpaper=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");
    string data=home,wallPath=wallpaper;
    IStorage store;
    bool test;
    string[] names={},sheet={},filtered={};
    string file="",folder="",notice="",filter="";
    Bitmap photo,glow;
    GpuCanvas gpuView;
    int photoVer;
    bool gallery,full,editing,settings,pasted,sliding;
#if LINUX
    const StringComparison PathComparison=StringComparison.Ordinal;
    static readonly StringComparer PathComparer=StringComparer.Ordinal;
#else
    const StringComparison PathComparison=StringComparison.OrdinalIgnoreCase;
    static readonly StringComparer PathComparer=StringComparer.OrdinalIgnoreCase;
#endif
    int current,serial,scan,requested=-1;
    readonly Timer toast=new Timer{Interval=3300},slide=new Timer(),debounce=new Timer{Interval=230};
    readonly SemaphoreSlim decoding=new SemaphoreSlim(1);
    FileSystemWatcher watcher;
    string tone="#D4D8E0";
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SetCurrentProcessExplicitAppUserModelID(string id);
    [DllImport("user32.dll",EntryPoint="LoadIconW")]
    static extern IntPtr LoadIcon(IntPtr module,IntPtr resource);
    static readonly string PipeName=InstanceName();
    static string InstanceName(){
        uint hash=2166136261;
        foreach(char c in home.ToUpperInvariant())hash=unchecked((hash^c)*16777619);
        string name="Still.SingleInstance."+Environment.UserName+"."+hash.ToString("X8");
#if TEST
        name+=".Test."+Process.GetCurrentProcess().Id;
#endif
        return name;
    }
    static bool SingleWindowEnabled(){
        try{
            string ini=Path.Combine(home,"still.ini");
            if(!File.Exists(ini))return false;
            foreach(var line in File.ReadAllLines(ini))if(line=="single=On")return true;
        }catch(Exception){}
        return false;
    }
#if !LINUX
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool WaitNamedPipe(string name,uint timeout);
#endif
    static bool TryForwardInstance(string[] args){
#if !LINUX
        // No listener: avoid paying the connection timeout on every cold launch.
        // A busy listener still gets the normal retry window.
        if(!WaitNamedPipe(@"\\.\pipe\"+PipeName,1)&&Marshal.GetLastWin32Error()==2)return false;
#endif
        try{
            using(var client=new NamedPipeClientStream(".",PipeName,PipeDirection.Out)){
                client.Connect(45);
                using(var w=new StreamWriter(client,System.Text.Encoding.UTF8))w.Write(String.Join("\n",args));
                return true;
            }
        }catch(Exception){return false;}
    }
    CancellationTokenSource pipeCancel;
    void StartPipeServer(){
        if(pipeCancel!=null)return;
        pipeCancel=new CancellationTokenSource();
        var token=pipeCancel.Token;
        Task.Run(()=>{
            while(!token.IsCancellationRequested){
                try{
                    using(var server=new NamedPipeServerStream(PipeName,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
                        var ar=server.BeginWaitForConnection(null,null);
                        int idx=WaitHandle.WaitAny(new[]{ar.AsyncWaitHandle,token.WaitHandle});
                        if(idx!=0)return;
                        server.EndWaitForConnection(ar);
                        string payload;
                        using(var r=new StreamReader(server,System.Text.Encoding.UTF8))payload=r.ReadToEnd();
                        var incoming=String.IsNullOrEmpty(payload)?new string[0]:payload.Split('\n');
                        if(!IsDisposed&&IsHandleCreated)BeginInvoke(new Action(()=>{
                            if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
                            if(!test)Activate();
                            bool crop=incoming.Length==2&&incoming[0]=="--edit";
                            if(incoming.Length>0&&(editing||settings||backgroundOpen||batch!=null)){Say(Local("Finish the current task first","Conclua a tarefa atual","現在の作業を終了してください"));return;}
                            if(incoming.Length>0)Safe(()=>Open(crop?incoming.Skip(1).ToArray():incoming,crop));
                        }));
                    }
                }catch(Exception){if(token.IsCancellationRequested)return;Thread.Sleep(250);}
            }
        });
    }
    sealed class EarlyResult {
        public Bitmap bitmap;
        public GifPlayer anim;
        public Size actual;
        public DateTime stamp;
        public int budget;
    }
    static string earlyPath;
    static Task<EarlyResult> earlyTask;
    static void StartEarlyDecode(string[] args){
        if(args==null||args.Length==0)return;
        bool crop=args.Length==2&&args[0]=="--edit";
        if(!crop&&args.Length!=1)return;
        string target=crop?args[1]:args[0];
        if(String.IsNullOrEmpty(target)||Directory.Exists(target)||!File.Exists(target))return;
        string fullPath=Path.GetFullPath(target);
        int budget=crop?0:-1200000;
        if(!crop){
            try{
                string ini=Path.Combine(home,"still.ini");
                if(File.Exists(ini))foreach(var line in File.ReadAllLines(ini))if(line=="eco=Off"){budget=0;break;}
            }catch(Exception){}
        }
        earlyPath=fullPath;
        earlyTask=Task.Run(()=>{
            try{
                var mod=File.GetLastWriteTimeUtc(fullPath);
                var anim=GifPlayer.TryOpen(fullPath);
                if(anim!=null){
                    try{return new EarlyResult{bitmap=anim.Render(),anim=anim,actual=anim.Size,stamp=mod,budget=budget};}
                    catch{anim.Dispose();throw;}
                }
                Size act;
                var bmp=Decode(fullPath,budget,out act);
                return new EarlyResult{bitmap=bmp,actual=act,stamp=mod,budget=budget};
            }catch(Exception){return null;}
        });
    }
    static void DiscardEarly(){
        var pre=earlyTask;earlyTask=null;earlyPath=null;
        if(pre!=null)pre.ContinueWith(t=>{
            if(t.Status==TaskStatus.RanToCompletion&&t.Result!=null){
                if(t.Result.bitmap!=null)t.Result.bitmap.Dispose();
                if(t.Result.anim!=null)t.Result.anim.Dispose();
            }
        });
    }
    [STAThread]static int Main(string[] args){
#if !TEST
        AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){
            LogCrash(home,e.ExceptionObject as Exception);
        };
        Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e){
            LogCrash(home,e.Exception);
            using(var dialog=new ThreadExceptionDialog(e.Exception)){
                if(dialog.ShowDialog()==DialogResult.Abort)Application.Exit();
            }
        };
        if(SingleWindowEnabled()&&TryForwardInstance(args))return 0;
        StartEarlyDecode(args);
#endif

#if !LINUX
        DisplayMode();
        SetCurrentProcessExplicitAppUserModelID("Still.ImageViewer");
#endif

        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
#if TEST
        return Check(args);
#else
        using(var s=new Still(args,false)){Application.Run(s);s.ApplyPending();}
        return 0;
#endif
    }
    protected override bool ShowWithoutActivation{get{return test;}}
    bool launchedWithFile,openingArgs,homeLoaded;
    void EnsureHomeLoaded(){
        if(homeLoaded)return;
        homeLoaded=true;
        ReadArt();DetectDesktop();ReadBackdrop();
    }
    Still(string[] args,bool testing,IStorage storage=null){
        test=testing;launchedWithFile=!testing&&args.Length>0;openingArgs=args.Length>0;
        if(test){data=Environment.CurrentDirectory;wallPath=Path.Combine(data,"TranscodedWallpaper");}
        store=storage??(testing?(IStorage)new MemoryStorage():new DiskStorage(data));
        Text="Still";FormBorderStyle=FormBorderStyle.None;
        var bounds=Screen.FromPoint(Cursor.Position).WorkingArea;
        MinimumSize=new Size(804,540);Size=new Size(Math.Min(1170,bounds.Width),Math.Min(744,bounds.Height));
        StartPosition=FormStartPosition.Manual;Location=new Point(bounds.X+(bounds.Width-Width)/2,bounds.Y+(bounds.Height-Height)/2);
        if(test){ShowInTaskbar=false;StartPosition=FormStartPosition.Manual;Location=new Point(-16000,-16000);}
        else ReadWindowBounds();
        Resize+=delegate{SyncGifTimer();};
        ResizeRedraw=true;KeyPreview=true;

#if LINUX
        LinuxEvents();
#else
        if(!test){gpuView=new GpuCanvas{OnRender=PaintGpu};Controls.Add(gpuView);}
#endif

        // Use the compiler's embedded icon directly, without asking Explorer to resolve a file type.

#if LINUX
        wallPath=test?wallPath:DesktopPath();
#else
        var icon=LoadIcon(Marshal.GetHINSTANCE(typeof(Still).Module),(IntPtr)32512);
        if(icon!=IntPtr.Zero)Icon=Icon.FromHandle(icon);
#endif

        ReadConfig();ReadWorkflow();
        if(!launchedWithFile){EnsureHomeLoaded();}
        else if(cfg["syncsrc"]=="App background"){ReadBackdrop();}
        SeedTone();
        if(!test&&!launchedWithFile)UpdateIcon();
        toast.Tick+=delegate{toast.Stop();notice="";Invalidate();};
        slide.Tick+=delegate{if(!busy)Next(1);};
        debounce.Tick+=delegate{debounce.Stop();Palette();if(artDirty){artDirty=false;ArtChanged();}};
        Shown+=delegate{
            if(!test&&On("single"))StartPipeServer();
            bool crop=args.Length==2&&args[0]=="--edit";
            if(args.Length>0){Safe(()=>Open(crop?args.Skip(1).ToArray():args,crop));if(!busy&&photo==null&&!gallery){openingArgs=false;Invalidate();}}
            if(launchedWithFile){
                // Keep shell integration and network checks off the first paint path.
                var startup=new Timer{Interval=300};
                startup.Tick+=delegate{
                    if(openingArgs||busy)return;
                    startup.Dispose();
                    StartServices();
                };
                FormClosed+=delegate{startup.Dispose();};
                startup.Start();
            }else StartServices();
        };
        FormClosed+=delegate{
            DiscardEarly();
            if(!test)SaveWindowBounds();
            if(pipeCancel!=null){pipeCancel.Cancel();pipeCancel.Dispose();pipeCancel=null;}
            if(themedIcon!=null){Icon=null;themedIcon.Dispose();themedIcon=null;}
            CancelSort();++serial;++scan;++tileVersion;toast.Dispose();slide.Dispose();debounce.Dispose();
            if(watcher!=null)watcher.Dispose();
            if(gpuView!=null){gpuView.Dispose();gpuView=null;}
            FreeArt();if(backTimer!=null)backTimer.Dispose();if(revealTimer!=null)revealTimer.Dispose();if(gifTimer!=null)gifTimer.Dispose();if(artGifTimer!=null)artGifTimer.Dispose();ClearThumbs();ReleasePictures();fillBrush.Dispose();linePen.Dispose();glyphPen.Dispose();tagFormat.Dispose();font.Dispose();small.Dispose();mono.Dispose();brand.Dispose();dial.Dispose();micro.Dispose();heading.Dispose();
        };
    }
    void StartServices(){
        EnsureHomeLoaded();
        Watch();
        if(!On("sync")||themedIcon==null&&!test)UpdateIcon();
        if(autoCheck)CheckRelease(false);
    }
    void ReadWindowBounds(){
        var a=Read("window.txt");
        if(a.Length<5)return;
        int x,y,w,h,max;
        if(!Int32.TryParse(a[0],out x)||!Int32.TryParse(a[1],out y)||!Int32.TryParse(a[2],out w)||!Int32.TryParse(a[3],out h)||!Int32.TryParse(a[4],out max))return;
        if(w<MinimumSize.Width||h<MinimumSize.Height)return;
        var rect=new Rectangle(x,y,w,h);
        if(!Screen.AllScreens.Any(s=>Rectangle.Intersect(s.WorkingArea,rect).Width>=120&&Rectangle.Intersect(s.WorkingArea,rect).Height>=80))return;
        StartPosition=FormStartPosition.Manual;
        Bounds=FitWindow(rect,Screen.FromRectangle(rect).WorkingArea);
        if(max==1){MaximizedBounds=Screen.FromRectangle(rect).WorkingArea;WindowState=FormWindowState.Maximized;}
    }
    void SaveWindowBounds(){
        var r=full?restore:WindowState==FormWindowState.Normal?Bounds:RestoreBounds;
        if(r.Width<MinimumSize.Width||r.Height<MinimumSize.Height)return;
        Store("window.txt",new[]{r.X.ToString(),r.Y.ToString(),r.Width.ToString(),r.Height.ToString(),WindowState==FormWindowState.Maximized?"1":"0"});
    }
    void Safe(Action a){try{a();}catch(Exception e){Say(e.GetBaseException().Message);}}
    void Say(string message){notice=T(message);toast.Stop();toast.Start();Invalidate();}
    bool artDirty;
    void SeedTone(){
        if(!On("sync"))return;
        string fixedHex;
        string source=PaletteTarget(out fixedHex);
        if(fixedHex!=null){tone=fixedHex;return;}
        string key="";
        long ticks=0;
        try{
            var info=new FileInfo(source);
            if(info.Exists){ticks=info.LastWriteTimeUtc.Ticks;key=ticks+" "+info.Length+" ";}
        }catch(Exception){}
        string fallback=null;
        string cache=source==wallPath?"desktop.cache":"bg.cache";
        if(store.Exists(cache))try{
            string stored=(store.ReadText(cache)??"").Trim();
            if(key.Length>0&&stored.StartsWith(key,StringComparison.Ordinal)&&ValidHex(stored.Substring(key.Length))){
                tone=stored.Substring(key.Length);return;
            }
            int sp=stored.LastIndexOf(' ');
            if(sp>=0&&ValidHex(stored.Substring(sp+1)))fallback=stored.Substring(sp+1);
        }catch(IOException){}
        if(!test){
            string css=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Vivaldi\Mint-UI\desktop.css");
            if(File.Exists(css))try{
                string raw=File.ReadAllText(css);
                int at=raw.IndexOf("--mint-desktop:",StringComparison.Ordinal);
                if(at>=0){
                    string hex=raw.Substring(at+15).Trim();
                    int end=hex.IndexOfAny(new[]{';','}',' ','\r','\n'});
                    if(end>0)hex=hex.Substring(0,end);
                    if(ValidHex(hex)){
                        if(ticks>0&&raw.Contains("--mint-stamp:"+ticks)){tone=hex;return;}
                        fallback=hex;
                    }
                }
            }catch(IOException){}
        }
        if(fallback!=null)tone=fallback;
    }
    void Watch(){
        Palette();
        try{
            watcher=new FileSystemWatcher(Path.GetDirectoryName(wallPath),Path.GetFileName(wallPath)){SynchronizingObject=this};
            FileSystemEventHandler change=delegate{if(!IsDisposed){artDirty=true;debounce.Stop();debounce.Start();}};
            watcher.Deleted+=change;watcher.Created+=change;watcher.Changed+=change;watcher.Renamed+=(o,e)=>change(o,e);
            watcher.EnableRaisingEvents=true;
        }catch(Exception){}
    }
    int paletteId;
    string PaletteTarget(out string fixedHex){
        fixedHex=null;
        if(cfg["syncsrc"]!="App background")return wallPath;
        if(back.source=="colour"){
            if(back.tintMode=="custom"){fixedHex="#"+back.colour.ToString("X6");return null;}
            return wallPath;
        }
        if(back.tintMode=="blue"){fixedHex="#82BFFF";return null;}
        if(back.tintMode=="custom"){fixedHex="#"+back.hue.ToString("X6");return null;}
        string bf=BackFile();
        return File.Exists(bf)?bf:wallPath;
    }
    async void Palette(){
        int id=++paletteId;
        if(!On("sync")){UpdateIcon();return;}
        try{
            string fixedHex;
            string source=PaletteTarget(out fixedHex);
            if(fixedHex!=null){tone=fixedHex;UpdateIcon();Invalidate();return;}
            var info=new FileInfo(source);
            string key=info.LastWriteTimeUtc.Ticks+" "+info.Length+" ";
            string cache=source==wallPath?"desktop.cache":"bg.cache";
            if(store.Exists(cache))try{
                string stored=store.ReadText(cache)??"";
                if(stored.StartsWith(key,StringComparison.Ordinal)&&ValidHex(stored.Substring(key.Length))){
                    tone=stored.Substring(key.Length);UpdateIcon();Invalidate();return;
                }
            }catch(IOException){}
            string next=await Task.Run(()=>{
                string hex=DesktopAccent.Sample(source);
                info.Refresh();if(info.LastWriteTimeUtc.Ticks+" "+info.Length+" "!=key)throw new IOException();
                try{store.WriteText(cache,key+hex);}catch(Exception){}
                return hex;
            });
            if(id==paletteId&&!IsDisposed){tone=next;UpdateIcon();Invalidate();}
        }catch(Exception){if(id==paletteId&&!IsDisposed)UpdateIcon();}
    }
    string CurrentFolder(){
        if(!String.IsNullOrEmpty(folder)&&Directory.Exists(folder))return folder;
        if(!String.IsNullOrEmpty(file)&&!pasted){
            try{string dir=Path.GetDirectoryName(file);if(!String.IsNullOrEmpty(dir)&&Directory.Exists(dir))return dir;}catch(Exception){}
        }
        return null;
    }
    void Pick(bool directory){
        string start=CurrentFolder();
        if(directory){
            string chosen=FolderPicker.Show(this,T("Open folder"),start);
            if(!String.IsNullOrEmpty(chosen))Open(new[]{chosen});
        }else using(var d=new OpenFileDialog{Filter=T("Pictures")+"|"+Types+"|"+T("All files")+"|*.*",Multiselect=true,InitialDirectory=start??""}){
            if(d.ShowDialog(this)==DialogResult.OK)Open(d.FileNames);
        }
    }
    void Paste(){
        if(Clipboard.ContainsFileDropList()){Open(Clipboard.GetFileDropList().Cast<string>().ToArray());return;}
        if(Clipboard.ContainsText()){
            string raw=Clipboard.GetText().Trim().Trim('"');
            if(raw.Length>2&&raw.Length<260&&(File.Exists(raw)||Directory.Exists(raw))){Open(new[]{raw});return;}
        }
        using(var img=Clipboard.GetImage()){
            if(img==null){Say("Copy a picture first");return;}
            ++serial;++scan;busy=false;ShowPhoto(new Bitmap(img),"Clipboard.png",new[]{"Clipboard.png"},0,true);
        }
    }
    void Open(string[] paths,bool crop=false){
        if(backgroundOpen){if(paths!=null&&paths.Length>0)PickBackdropPath(paths[0]);return;}
        if(batch!=null)return;
        if(paths==null||paths.Length==0||settings)return;
        if(Directory.Exists(paths[0])){Scan(Path.GetFullPath(paths[0]),true);return;}
        var list=paths.Where(x=>paths.Length==1||supportedExtensions.Contains(Path.GetExtension(x))).Select(Path.GetFullPath).ToArray();
        if(list.Length==0){Say("No supported pictures");return;}
        if(paths.Length==1&&!gallery&&!pasted&&names.Length>1){
            int found=Array.FindIndex(names,f=>String.Equals(f,list[0],PathComparison));
            if(found>=0){Request(names,found,crop);return;}
        }
        Request(list,0,crop,paths.Length==1);
    }
    async void Scan(string dir,bool show){
        int id=++scan;
        if(show){if(editing)LeaveEdit(true);serial++;busy=false;requested=-1;Sheet(new string[0],dir);Say("Reading folder…");}
        try{
            var paths=await Task.Run(()=>{
                var a=Directory.EnumerateFiles(dir).TakeWhile(x=>id==Volatile.Read(ref scan)).Where(x=>supportedExtensions.Contains(Path.GetExtension(x))).ToArray();
                if(id!=scan)return a;

#if LINUX
                Array.Sort(a,NaturalOrder);return a;
#else
                Array.Sort(a,StrCmpLogicalW);return a;
#endif

            });
            if(IsDisposed||id!=scan)return;
            if(show){notice="";Sheet(paths,dir);return;}
            int at=Array.FindIndex(paths,x=>String.Equals(x,file,PathComparison));
            if(at<0)return;
            names=paths;current=at;railFirst=-1;Invalidate();
            if(gallery&&folder==dir)Sheet(paths,dir);
            // Discover neighbours for the strip, but wait for navigation before decoding ahead.
        }catch(Exception ex){if(!IsDisposed&&id==scan)Say(ex.GetBaseException().Message);}
    }
    Size native;
    DateTime stamp;
    bool preview;
    Bitmap ReadOriginal(){
        if(File.GetLastWriteTimeUtc(file)!=stamp)throw new IOException("Picture changed. Press F5 to reload.");
        var next=Decode(file,0);
        if(next.Size!=native){next.Dispose();throw new IOException("Picture changed. Press F5 to reload.");}
        return next;
    }
    void FullPixels(){
        if(!preview)return;
        var next=ReadOriginal();
        if(photo!=reference)photo.Dispose();
        photo=next;photoVer++;preview=false;Arrange();Invalidate();
    }
    static Bitmap Decode(string path,int edge){
        Size ignored;
        return Decode(path,edge,out ignored);
    }
    // Negative edge requests a fit preview. Only explicit pixel operations need full resolution.
    static Bitmap Decode(string path,int edge,out Size actual){
        return WindowsImage.Load(path,edge,out actual);
    }
    static Bitmap Raster(Image image,int edge){
        double ratio=edge==0?1:Math.Min(1,edge/(double)Math.Max(image.Width,image.Height));
        var b=new Bitmap(Math.Max(1,(int)Math.Round(image.Width*ratio)),Math.Max(1,(int)Math.Round(image.Height*ratio)),PixelFormat.Format32bppPArgb);
        try{
            using(var g=Graphics.FromImage(b)){
                g.CompositingMode=CompositingMode.SourceCopy;
                g.InterpolationMode=ratio==1?InterpolationMode.NearestNeighbor:InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(image,new Rectangle(0,0,b.Width,b.Height),0,0,image.Width,image.Height,GraphicsUnit.Pixel);
            }
            return b;
        }catch{b.Dispose();throw;}
    }
    Action pendingOpen;
    bool busy;
    string aheadPath;
    Bitmap aheadBitmap;
    Size aheadActual;
    DateTime aheadStamp;
    int aheadId,lastDir=1;
    void DropAhead(){
        ++aheadId;aheadPath=null;
        if(aheadBitmap!=null){aheadBitmap.Dispose();aheadBitmap=null;}
    }
    // Limit fit previews to the current screen area. Pixel tools still request originals.
    int FitBudget(){return On("eco")?-Math.Min(1550000,Math.Max(480000,W*Math.Max(1,H-top-bottom))):0;}
    bool prefetchBusy;
    async void PrefetchNext(){
        if(test||gallery||editing||names.Length<2||prefetchBusy||sliding||gif!=null)return;
        int n=(current+lastDir+names.Length)%names.Length;
        if(n==current)return;
        string path=names[n];
        if(String.Equals(path,aheadPath,PathComparison))return;
        string ext=Path.GetExtension(path).ToLowerInvariant();
        if(ext==".gif"||ext==".webp"||ext==".apng")return;
        DropAhead();
        int id=++aheadId;
        int edge=FitBudget();
        if(edge==0)return; // Never speculate with an unlimited full-resolution decode.
        Bitmap next=null;Size actual=Size.Empty;DateTime mod=DateTime.MinValue;
        try{
            prefetchBusy=true;mod=File.GetLastWriteTimeUtc(path);
            next=await Task.Run(()=>ext==".png"&&GifPlayer.AnimatedPng(path)?null:Decode(path,edge,out actual));
            if(next==null)return;
            if(id!=aheadId||IsDisposed||Disposing||gallery||editing){next.Dispose();return;}
            aheadPath=path;aheadBitmap=next;aheadActual=actual;aheadStamp=mod;next=null;
        }catch(Exception){if(next!=null)next.Dispose();}finally{prefetchBusy=false;}
    }
    async void Request(string[] list,int n,bool crop=false,bool discover=false,bool comparePair=false){
        if(n<0||n>=list.Length)return;
        int id=++serial;requested=n;busy=true;
        string path=list[n];Invalidate();
        if(decoding.CurrentCount==0){
            pendingOpen=()=>Request(list,n,crop,discover,comparePair);return;
        }
        Bitmap left=null;
        await decoding.WaitAsync();
        try{
            if(IsDisposed||id!=serial)return;
            Size actual=Size.Empty;
            var modified=File.GetLastWriteTimeUtc(path);
            if(discover||crop||!String.Equals(path,aheadPath,PathComparison)||modified!=aheadStamp)DropAhead();
            GifPlayer anim=null;
            Bitmap b=null;int budget=crop?0:FitBudget();
            if(comparePair){
                left=await Task.Run(()=>Decode(list[0],budget));
                if(IsDisposed||id!=serial)return;
            }
            var pre=earlyTask;string prePath=earlyPath;earlyTask=null;earlyPath=null;
            if(pre!=null){
                var res=await pre;
                if(res!=null){
                    if(!IsDisposed&&id==serial&&!comparePair&&String.Equals(path,prePath,PathComparison)&&res.stamp==modified&&(res.budget==0||!crop)){
                        b=res.bitmap;anim=res.anim;actual=res.actual;
                    }else{
                        if(res.bitmap!=null)res.bitmap.Dispose();
                        if(res.anim!=null)res.anim.Dispose();
                    }
                }
            }
            if(IsDisposed||id!=serial){if(b!=null)b.Dispose();if(anim!=null)anim.Dispose();return;}
            if(b==null&&!crop&&aheadBitmap!=null&&String.Equals(path,aheadPath,PathComparison)&&modified==aheadStamp){
                b=aheadBitmap;actual=aheadActual;aheadBitmap=null;aheadPath=null;
            }else if(b==null){
                b=await Task.Run(()=>{
                    anim=GifPlayer.TryOpen(path);
                    if(anim!=null){try{actual=anim.Size;return anim.Render();}catch{anim.Dispose();throw;}}
                    return Decode(path,budget,out actual);
                });
            }
            if(IsDisposed||id!=serial){b.Dispose();if(anim!=null)anim.Dispose();return;}
            if(left!=null){
                if(reference!=null&&reference!=photo)reference.Dispose();
                reference=left;left=null;refTitle=Path.GetFileName(list[0]);split=.5;
            }
            scan++;ShowPhoto(b,path,list,n,false);native=actual;stamp=modified;preview=anim==null&&b.Size!=actual;
            if(anim!=null)StartGif(anim);
            if(crop)Editor(false);else if(inspect)FullPixels();
            if(discover)Scan(Path.GetDirectoryName(path),false);
            else if(!crop)PrefetchNext();
        }catch(Exception e){if(!IsDisposed&&id==serial)Say(T("Cannot open ")+Path.GetFileName(path)+"   "+e.GetBaseException().Message);}
        finally{
            if(id==serial){busy=false;openingArgs=false;requested=-1;if(!IsDisposed)Invalidate();}
            if(left!=null)left.Dispose();
            decoding.Release();
            var run=pendingOpen;pendingOpen=null;
            if(run!=null&&busy&&!IsDisposed)run();
        }
    }
    void Next(int d){
        if(names.Length<2)return;
        lastDir=d<0?-1:1;
        int n=(requested>=0?requested:current)+d;
        if(On("loop"))n=(n+names.Length)%names.Length;
        if(n<0||n>=names.Length){if(sliding)Play();return;}
        Request(names,n);
    }
    string[] backSheet;
    string backFolder="";
    void ShowPhoto(Bitmap b,string path,string[] list,int n,bool memory){
        if(gallery){RememberGallery();}
        else if(photo==null){backPicks=null;backSheet=null;backFolder="";}
        FreeArt();StopGif();DoubleBuffered=true;
        LeaveEdit(true);
        if(!gallery&&(list.Length<=1||cfg["strip"]=="Off"))ClearThumbs();
        if(gallery){ClearPicks();sheet=filtered=new string[0];painted.Clear();ClearThumbs();}
        if(photo!=null&&photo!=reference)photo.Dispose();
        if(glow!=null)glow.Dispose();
        photo=b;photoVer++;native=b.Size;preview=false;glow=null;file=path;names=list;current=n;pasted=memory;requested=-1;
        notice="";gallery=false;openingArgs=false;railFirst=-1;filter="";tileVersion++;
        Text="Still — "+Path.GetFileName(path);
        bytes=0;if(!memory)try{bytes=new FileInfo(path).Length;}catch(IOException){}
        if(!memory&&On("history"))AddRecent(path);
        Fit();Invalidate();
    }
    void LeavePhoto(){
        ++serial;++scan;busy=false;requested=-1;
        string[] prevSheet=backSheet;string prevFolder=backFolder,previous=file;
        backSheet=null;backFolder="";
        StopSlide();inspect=false;frameless=false;
        ReleasePictures();
        photo=null;reference=null;glow=null;edit=null;
        file="";names=new string[0];current=0;pasted=false;bytes=0;
        if(prevSheet!=null&&prevSheet.Length>0){
            Text="Still — "+prevFolder;
            RestoreGallery(prevSheet,prevFolder,previous);
            ScanMissing(prevSheet);
        }else if(launchedWithFile){
            Close();
        }else{
            EnsureHomeLoaded();
            Text="Still";
            ReleaseStartBuffer();
            Invalidate();
        }
    }
    async void ScanMissing(string[] original){
        int id=scan;
        var missing=await Task.Run(()=>original.Where(p=>!File.Exists(p)).ToArray());
        if(IsDisposed||!gallery||scan!=id||sheet!=original||missing.Length==0)return;
        var gone=new HashSet<string>(missing,PathComparer);
        string focus=GalleryFocus;
        sheet=original.Where(p=>!gone.Contains(p)).ToArray();
        picks.ExceptWith(gone);
        Filter(focus);
    }
    void ReleasePictures(){
        StopGif();DropAhead();
        if(gpuView!=null)gpuView.DropTextures();
        if(photo!=null&&photo!=reference)photo.Dispose();
        if(reference!=null)reference.Dispose();
        if(glow!=null)glow.Dispose();
        ReleaseEditPixels();
    }
    void Play(){
        sliding=!sliding&&names.Length>1;
        slide.Interval=Number("delay")*1000;slide.Enabled=sliding;
        Say(sliding?T("Slideshow   ·   ")+Number("delay")+" s":names.Length<2?"Open a folder for a slideshow":"Slideshow paused");
    }
    void StopSlide(){sliding=false;slide.Stop();}

}
