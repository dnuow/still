using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Path=System.IO.Path;
using Image=System.Windows.Controls.Image;

internal sealed partial class Frame {
    string custom="#A2CBEE",desktop,uiFont="Tahoma";
    int glow=35,thumbSize=170,stepSize=20,railSize=99;
    bool shrinkOnly,wrap=true,sharp,compact,hideRotate,hideWall,hideCrop,hideCopy,hideFolder;
    string[] saved;
    bool optionsOpen { get{return saved!=null;} }
    string SettingsFile {get{return Path.Combine(root,"view.ini");}}
    static string[] fonts={"Tahoma","Segoe UI","Arial","Consolas","IBM Plex Sans","D-DIN","Zen Kaku Gothic New","Yu Gothic UI"};
    string[] Settings(){
        return new[]{"sync="+(sync?"on":"off"),"strip="+(film?"on":"off"),"mat="+mat,"strip="+(lower?"bottom":"top"),
            "wheel="+(browseWheel?"browse":"zoom"),"custom="+custom,"font="+uiFont,"glow="+glow,"tile="+thumbSize,
            "step="+stepSize,"rail="+railSize,"shrink="+shrinkOnly,"sharp="+sharp,"wrap="+wrap,"compact="+compact,
            "noRotate="+hideRotate,"noCrop="+hideCrop,"noWall="+hideWall,"noCopy="+hideCopy,"noFolder="+hideFolder};
    }
    void ReadSettings(string[] p){
        Func<string,string> value=k=>(p.FirstOrDefault(x=>x.StartsWith(k+"="))??(k+"=")).Substring(k.Length+1);
        Func<string,int,int,int,int> number=(name,min,max,fallback)=>{
            int n;return int.TryParse(value(name),out n)&&n>=min&&n<=max?n:fallback;
        };
        lower=p.Contains("strip=bottom");browseWheel=p.Contains("wheel=browse");
        sync=!p.Contains("sync=off");film=!p.Contains("strip=off");mat=number("mat",0,2,0);
        custom=Regex.IsMatch(value("custom"),"^#[a-fA-F0-9]{6}$")?value("custom"):"#A2CBEE";
        uiFont=fonts.Contains(value("font"))?value("font"):"Tahoma";
        glow=number("glow",0,90,35);thumbSize=number("tile",100,300,170);stepSize=number("step",5,50,20);railSize=number("rail",75,144,99);
        shrinkOnly=p.Contains("shrink=True");sharp=p.Contains("sharp=True");wrap=!p.Contains("wrap=False");compact=p.Contains("compact=True");
        hideRotate=p.Contains("noRotate=True");hideWall=p.Contains("noWall=True");hideCrop=p.Contains("noCrop=True");hideCopy=p.Contains("noCopy=True");hideFolder=p.Contains("noFolder=True");
    }
    void LoadSettings(){
#if !TEST
        try{ReadSettings(File.ReadAllLines(SettingsFile));}catch(IOException){}catch(UnauthorizedAccessException){}
#endif
    }
    void Persist(){
#if !TEST
        if(optionsOpen)return;
        Safe(()=>{Directory.CreateDirectory(root);File.WriteAllLines(SettingsFile,Settings());});
#endif
    }
    string DesktopFile{get{
#if TEST
        return Path.GetFullPath(@"sync-test\TranscodedWallpaper");
#else
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper");
#endif
    }}
    int paletteVersion;
    bool closed;
    async void ReadDesktop(){
        if(!sync||closed)return;
        var version=++paletteVersion;var path=DesktopFile;
        for(int attempt=0;attempt<4;attempt++){
            if(closed||!sync||version!=paletteVersion)return;
            try{
                string hex=await Task.Run(()=>SampleDesktop(path));
                if(!closed&&sync&&version==paletteVersion&&desktop!=hex){desktop=hex;Palette();}
                return;
            }catch(Exception){}
            await Task.Delay(300);
        }
    }
    string SampleDesktop(string path){
#if TEST
        return DesktopAccent.Sample(path);
#else
        // Avoid a full wallpaper decode on every shell launch.
        var stamp=new FileInfo(path);
        var key=stamp.LastWriteTimeUtc.Ticks+" "+stamp.Length+" ";
        string cacheFile=Path.Combine(root,"desktop.cache");
        try{
            var line=File.ReadAllText(cacheFile);
            if(line.StartsWith(key)&&Regex.IsMatch(line.Substring(key.Length),"^#[0-9a-fA-F]{6}$"))return line.Substring(key.Length);
        }catch(IOException){}catch(UnauthorizedAccessException){}
        var result=DesktopAccent.Sample(path);
        stamp.Refresh();
        if(key!=stamp.LastWriteTimeUtc.Ticks+" "+stamp.Length+" ")throw new IOException("Wallpaper changed");
        try{Directory.CreateDirectory(root);File.WriteAllText(cacheFile,key+result);}
        catch(IOException){}catch(UnauthorizedAccessException){}
        return result;
#endif
    }
    void Watch(){
        settle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
        settle.Tick+=delegate{settle.Stop();ReadDesktop();};
        try{
            listener=new FileSystemWatcher(Path.GetDirectoryName(DesktopFile),Path.GetFileName(DesktopFile));
            FileSystemEventHandler notify=delegate{if(!closed)win.Dispatcher.BeginInvoke(new Action(()=>{
                if(!closed&&sync){settle.Stop();settle.Start();}
            }));};
            listener.Changed+=notify;listener.Created+=notify;listener.Renamed+=(o,e)=>notify(o,e);
            listener.EnableRaisingEvents=true;
        }catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
        ReadDesktop();
    }
    static Visibility Vis(bool on){return on?Visibility.Visible:Visibility.Collapsed;}
    void StyleView(){
        Palette();
        var viewer=N<Grid>("Viewer");
        TextBlock.SetFontFamily(viewer,new FontFamily(uiFont+", Tahoma"));
        win.FontFamily=new FontFamily(uiFont+", Tahoma");
        N<Image>("Ambience").Opacity=glow*.01;
        N<Border>("Toolbar").Height=compact?32:42;N<Border>("Foot").Height=compact?32:40;
        N<Border>("Rail").Height=Math.Round(railSize*.65)+(compact?10:22);
        B("Spin").Visibility=Vis(!hideRotate);B("Trim").Visibility=Vis(!hideCrop);B("Desk").Visibility=Vis(!hideWall);
        B("Duplicate").Visibility=Vis(!hideCopy);B("RevealFile").Visibility=Vis(!hideFolder);
        Lights();Position();
        if(original!=null&&RailVisible)Reel(index-Capacity/2);
    }
    void Preferences(){
        if(big)FullScreen();
        saved=Settings();
        N<Grid>("Viewer").IsHitTestVisible=false;N<Grid>("Prefs").Visibility=Visibility.Visible;
        OptionsList();B("Keep").Focus();
    }
    void EndOptions(bool save){
        if(!optionsOpen)return;
        if(!save)ReadSettings(saved);
        saved=null;N<Grid>("Prefs").Visibility=Visibility.Collapsed;N<Grid>("Viewer").IsHitTestVisible=true;
        if(save)Persist();
        if(sync)ReadDesktop();
        StyleView();win.Focus();
    }
    void OptionsList(){
        var stack=N<StackPanel>("SettingsRows");stack.Children.Clear();
        Action<string> section=label=>{
            var t=new TextBlock{Text=label,FontWeight=FontWeights.Bold,Margin=new Thickness(0,10,0,5)};
            t.SetResourceReference(TextBlock.ForegroundProperty,"accent");stack.Children.Add(t);
        };
        Action<string,FrameworkElement> row=(label,field)=>{
            var r=new DockPanel{Height=31};
            DockPanel.SetDock(field,Dock.Right);field.Width=166;field.Height=27;field.Margin=new Thickness(1);r.Children.Add(field);
            r.Children.Add(new TextBlock{Text=label,VerticalAlignment=VerticalAlignment.Center});stack.Children.Add(r);
        };
        Action<string,Func<string>,Action> choice=(label,text,change)=>{
            var button=new Button{Padding=new Thickness(4,0,4,0)};
            Action refresh=()=>{
                string v=text();bool binary=v=="On"||v=="Off";button.Tag=v=="On"?"on":"";
                button.Content=binary?v:v+"    ›";
                button.ToolTip=binary?"Toggle "+label.ToLowerInvariant():"Click to cycle "+label.ToLowerInvariant();
            };
            refresh();button.Click+=delegate{change();refresh();StyleView();};
            row(label,button);
        };
        Action<string,Func<bool>,Action> toggle=(name,get,flip)=>choice(name,()=>get()?"On":"Off",flip);
        section("Appearance");
        var syncButton=new Button{Padding=new Thickness(4,0,4,0)};
        Action reflect=()=>{syncButton.Content=sync?"Desktop    "+(desktop??custom).ToUpperInvariant():"Custom";syncButton.Tag=sync?"on":"";};
        reflect();row("Accent source",syncButton);
        syncButton.Click+=delegate{sync=!sync;reflect();if(sync)ReadDesktop();StyleView();};
        var fieldGrid=new DockPanel();
        var swatch=new Border{Width=26,BorderBrush=Brushes.Black,BorderThickness=new Thickness(1)};
        swatch.Background=new SolidColorBrush(Hex(custom));fieldGrid.Children.Add(swatch);
        var hex=new TextBox{Text=custom,MaxLength=7,FontFamily=new FontFamily("Consolas"),Padding=new Thickness(8,1,0,0),
            VerticalContentAlignment=VerticalAlignment.Center,Background=Brushes.Black,Foreground=Brushes.WhiteSmoke,BorderBrush=Brushes.Black};
        hex.TextChanged+=delegate{
            var val=hex.Text.TrimStart('#');
            if(Regex.IsMatch(val,"^[a-fA-F0-9]{6}$")){
                custom="#"+val.ToUpperInvariant();sync=false;swatch.Background=new SolidColorBrush(Hex(custom));reflect();StyleView();hex.BorderBrush=Brushes.Black;
            }else hex.BorderBrush=Brushes.IndianRed;
        };
        fieldGrid.Children.Add(hex);row("Custom colour",fieldGrid);
        choice("Interface font",()=>uiFont,()=>uiFont=fonts[(Array.IndexOf(fonts,uiFont)+1)%fonts.Length]);
        choice("Surround",()=>new[]{"Image glow","Graphite","Black"}[mat],()=>mat=(mat+1)%3);
        choice("Glow strength",()=>glow+"%",()=>glow=glow>=85?5:glow+10);
        toggle("Compact controls",()=>compact,()=>compact=!compact);
        section("Browsing");
        choice("Filmstrip",()=>!film?"Hidden":lower?"Bottom":"Top",()=>{if(!film){film=true;lower=false;}else if(!lower)lower=true;else film=false;});
        choice("Filmstrip size",()=>railSize+" px",()=>railSize=railSize==99?128:railSize==128?78:99);
        choice("Mouse wheel",()=>browseWheel?"Change image":"Zoom",()=>browseWheel=!browseWheel);
        choice("Zoom step",()=>stepSize+"%",()=>stepSize=stepSize>=30?5:stepSize+5);
        toggle("Loop at last image",()=>wrap,()=>wrap=!wrap);
        toggle("Keep small images 1:1",()=>shrinkOnly,()=>shrinkOnly=!shrinkOnly);
        toggle("Sharp pixel zoom",()=>sharp,()=>sharp=!sharp);
        section("Visible buttons");
        toggle("Rotate",()=>!hideRotate,()=>hideRotate=!hideRotate);
        toggle("Crop",()=>!hideCrop,()=>hideCrop=!hideCrop);
        toggle("Wallpaper",()=>!hideWall,()=>hideWall=!hideWall);
        toggle("Show in folder",()=>!hideFolder,()=>hideFolder=!hideFolder);
        toggle("Copy",()=>!hideCopy,()=>hideCopy=!hideCopy);
    }
}
