using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer=System.Windows.Forms.Timer;

// Everything that defines the full-window start background. Saved as key=value lines.
class Backdrop {
    public string source="colour",path="",folder="",tintMode="sync";
    public int colour=0x1e2024,hue=0x82bfff,zoom=100,x=500,y=500,dim=0,blur=0,saturation=0,tint=100,every=0;
    public bool pixel;
    public int cell=2,effect=1,intensity=1,density=1;
    public bool light,fade=false;
    public int fadeHeight=100,fadeStrength=100;
    public static readonly string[] Effects={"None","Dither","ASCII","Halftone","Scanlines"};
    public Backdrop Copy(){return (Backdrop)MemberwiseClone();}
    public static Backdrop Preset(string mode){
        var b=new Backdrop();
        if(mode=="sync"){b.source="sky";b.tintMode="sync";b.dim=10;}
        else if(mode=="blue"){b.source="sky";b.tintMode="blue";b.dim=10;}
        else if(mode=="plain"){b.source="colour";b.colour=0x101114;b.tintMode="none";}
        return b;
    }
    public IEnumerable<string> Lines(){
        return new[]{"source="+source,"path="+path,"folder="+folder,"tint-mode="+tintMode,
            "colour="+colour.ToString("X6"),"hue="+hue.ToString("X6"),"zoom="+zoom,"x="+x,"y="+y,
            "dim="+dim,"blur="+blur,"saturation="+saturation,"tint="+tint,"every="+every,"cell="+cell,"effect="+effect,
            "intensity="+intensity,"density="+density,"paper="+(light?"light":"dark"),"fade="+(fade?"on":"off"),"pixel="+(pixel?"on":"off")};
    }
    static int Clamp(int v,int lo,int hi){return Math.Max(lo,Math.Min(hi,v));}
    public static Backdrop Parse(string[] lines){
        var b=new Backdrop();
        var d=new Dictionary<string,string>();
        foreach(var line in lines){int i=line.IndexOf('=');if(i>0)d[line.Substring(0,i)]=line.Substring(i+1);}
        Func<string,int,int,int,int> num=(k,lo,hi,def)=>{int v;return d.ContainsKey(k)&&Int32.TryParse(d[k],out v)?Clamp(v,lo,hi):def;};
        Func<string,int,int> hex=(k,def)=>{int v;return d.ContainsKey(k)&&Int32.TryParse(d[k],System.Globalization.NumberStyles.HexNumber,null,out v)?v&0xffffff:def;};
        string s;
        if(d.TryGetValue("source",out s)&&new[]{"sky","desktop","picture","folder","faves","colour","gradient","grid","dots"}.Contains(s))b.source=s;
        if(d.TryGetValue("path",out s))b.path=s;
        if(d.TryGetValue("folder",out s))b.folder=s;
        if(d.TryGetValue("tint-mode",out s)&&new[]{"sync","blue","custom","none"}.Contains(s))b.tintMode=s;
        b.colour=hex("colour",b.colour);b.hue=hex("hue",b.hue);
        b.zoom=num("zoom",100,400,100);b.x=num("x",0,1000,500);b.y=num("y",0,1000,500);
        b.dim=num("dim",0,90,0);b.blur=num("blur",0,40,0);b.saturation=num("saturation",-100,100,0);
        b.tint=num("tint",0,100,100);b.every=num("every",0,60,0);
        b.effect=num("effect",1,4,1);
        b.intensity=num("intensity",0,2,1);b.density=num("density",0,2,1);
        b.light=d.TryGetValue("paper",out s)&&s=="light";
        b.fade=d.TryGetValue("fade",out s)?s=="on":!d.ContainsKey("pixel");
        b.cell=num("cell",1,4,2);
        b.pixel=d.TryGetValue("pixel",out s)&&s=="on";
        return b;
    }
}

partial class Still {
    Bitmap scenery,backImage;
    int backLoad;
    string skyMode="sync",sceneryKey="",backImageKey="",backLoading;
    Size backImageSize;
    bool stockDesktop,backgroundOpen,backPreview=true;
    Backdrop back=new Backdrop(),backSaved;
    Action<Point> backDrag;
    Timer backTimer;
    static readonly Random shuffle=new Random();
    bool LogoOnly {get{return artSource=="-"||(artSource==""&&stockDesktop);}}
    Color SkyColour {get{return back.source=="sky"&&back.tintMode=="custom"?Rgb(back.hue):skyMode=="blue"||(stockDesktop&&On("sync"))?Rgb(0x82bfff):signal;}}
    Rectangle BackBounds {get{return new Rectangle(0,32,W,H-71);}}

    static bool WindowsDefault(string path){
        if(String.IsNullOrWhiteSpace(path))return true;
        string web=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"Web");
        string full=Environment.ExpandEnvironmentVariables(path).Replace('/','\\');
        return String.Equals(full,Path.Combine(web,@"Wallpaper\Windows\img0.jpg"),StringComparison.OrdinalIgnoreCase)
            ||full.StartsWith(Path.Combine(web,@"4K\Wallpaper\Windows\img0_"),StringComparison.OrdinalIgnoreCase)
            ||String.Equals(full,Path.Combine(web,@"Wallpaper\Windows\img19.jpg"),StringComparison.OrdinalIgnoreCase);
    }
    void DetectDesktop(){
        if(test)return;
        try{
            string path=Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop","Wallpaper",null) as string;
            stockDesktop=(path!=null&&WindowsDefault(path))||!File.Exists(wallPath);
        }catch(Exception){stockDesktop=!File.Exists(wallPath);}
    }

    // ---- Persistence and folder rotation ----
    void ReadBackdrop(){
        var a=Read("background.txt");
        back=a.Length>0?Backdrop.Parse(a):new Backdrop();
        Rotation();
    }
    void SaveBackdrop(){Store("background.txt",back.Lines());Rotation();}
    bool ProceduralBack{get{return back.source=="colour"||back.source=="gradient"||back.source=="grid"||back.source=="dots";}}
    void Rotation(){
        if((back.source=="folder"||back.source=="faves")&&back.every>0&&!test){
            if(backTimer==null){
                backTimer=new Timer();
                // Rotate only while the start screen is actually showing.
                backTimer.Tick+=delegate{if(HomeVisible&&!settings&&!guide&&!backgroundOpen)Safe(NextBackground);};
            }
            backTimer.Stop();backTimer.Interval=back.every*60000;backTimer.Start();
        }else if(backTimer!=null)backTimer.Stop();
    }
    void NextBackground(){
        List<string> files;
        if(back.source=="faves"){
            files=favourites.Where(File.Exists).ToList();
            if(files.Count==0){Say("No favourites yet   ·   Press F on a photo to star it");return;}
        }else{
            if(!Directory.Exists(back.folder)){Say("That folder is no longer available");return;}
            files=Directory.EnumerateFiles(back.folder)
                .Where(f=>extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
            if(files.Count==0){Say("No pictures in that folder");return;}
        }
        if(files.Count>1)files.Remove(back.path);
        back.path=files[shuffle.Next(files.Count)];back.x=back.y=500;
        if(!backgroundOpen){SaveBackdrop();if(cfg["syncsrc"]=="App background")Palette();}
        Invalidate();
    }
    void TogglePixel(){back.pixel=!back.pixel;if(!backgroundOpen)SaveBackdrop();Invalidate();}

    // ---- Rendering ----
    void DropScenery(){
        ++backLoad;backLoading=null;
        if(scenery!=null){scenery.Dispose();scenery=null;}
        if(backImage!=null){backImage.Dispose();backImage=null;}
        sceneryKey=backImageKey="";
    }
    string BackFile(){
        string sky=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Still-sky.jpg");
        switch(back.source){
            case "desktop":return stockDesktop?sky:wallPath;
            case "picture":case "folder":case "faves":return File.Exists(back.path)?back.path:sky;
            default:return sky;
        }
    }
    Color BackTint {get{return back.tintMode=="blue"?Rgb(0x82bfff):back.tintMode=="custom"?Rgb(back.hue):stockDesktop&&On("sync")?Rgb(0x82bfff):signal;}}
    int Divider {get{return back.pixel?1:1+back.blur/8;}}
    string SceneKey(Rectangle bounds,string file){
        return String.Join("|",file,bounds.Width,bounds.Height,back.zoom,back.x,back.y,back.dim,back.blur,
            back.saturation,back.tint,back.tintMode,BackTint.ToArgb(),back.pixel,back.cell,back.effect,back.light,back.fade,back.intensity,back.density,back.source);
    }
    async void LoadBackImage(string file){
        int id=++backLoad;backLoading=file;
        int edge=backgroundOpen?2560:Math.Min(2560,Math.Max(W,H)*back.zoom/100);
        Bitmap next=null;Size original=Size.Empty;
        try{
            next=await Task.Run(()=>WindowsImage.Load(file,edge,out original,false));
            if(id!=backLoad||IsDisposed||Disposing)return;
            if(backImage!=null)backImage.Dispose();
            backImage=next;next=null;backImageKey=file;backImageSize=backImage.Size;
        }catch(Exception){
            if(id!=backLoad||IsDisposed)return;
            backImageKey=file;backImageSize=Size.Empty;
        }finally{
            if(next!=null)next.Dispose();
            if(id==backLoad){backLoading=null;if(!IsDisposed)Invalidate();}
        }
    }
    void PaintScenery(Rectangle bounds){
        if(bounds.Width<=0||bounds.Height<=0)return;
        if(busy){Shade(bounds,Rgb(0x212327),Rgb(0x101114));return;}
        if(ProceduralBack){
            PaintProceduralBack(bounds);
            return;
        }
        string file=BackFile(),key=SceneKey(bounds,file);
        // Reuse the last complete frame throughout a native sizing gesture.
        if(key!=sceneryKey&&(!liveResize||scenery==null)){
            if(backImage!=null&&backImageKey==file)Compose(bounds,key);
            else if(backImageKey==file&&backImageSize.IsEmpty){}
            else if(backLoading!=file)LoadBackImage(file);
        }
        // While a new picture loads, keep showing the previous one instead of flashing.
        if(scenery==null){Shade(bounds,Mix(ink,BackTint,31),ink);return;}
        var state=g.Save();
        g.SetClip(bounds,CombineMode.Intersect);
        g.InterpolationMode=back.pixel?InterpolationMode.NearestNeighbor:Divider>1?InterpolationMode.HighQualityBilinear:InterpolationMode.Bilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        // A stale frame can differ by just one pixel. Rounding its scale up to
        // an integer would zoom the entire image by 2x until decoding finishes.
        var dest=bounds;
        if(sceneryKey==key){
            dest.Width=scenery.Width*Divider;
            dest.Height=scenery.Height*Divider;
        }
        g.DrawImage(scenery,dest,0,0,scenery.Width,scenery.Height,GraphicsUnit.Pixel);
        g.Restore(state);
    }
    void PaintProceduralBack(Rectangle bounds){
        Color baseTint=back.tintMode=="none"?Rgb(0x6e737d):BackTint;
        int strength=back.tintMode=="none"?0:back.tint;
        Color topCol,botCol;
        if(back.source=="colour"){
            if(back.tintMode=="sync"&&On("sync")&&cfg["bgtint"]=="Accent"){
                topCol=Mix(Rgb(0x1c1e22),baseTint,14);botCol=Mix(Rgb(0x141619),baseTint,9);
            }else if(back.tintMode=="sync"||back.tintMode=="none"){
                bool deep=cfg["bgtint"]=="Deep";
                topCol=Rgb(deep?0x111215:0x1e2024);botCol=Rgb(deep?0x0b0c0e:0x15171a);
            }else{
                topCol=Mix(Rgb(back.colour),ink,back.dim*2/3);botCol=Mix(topCol,ink,45);
            }
            if(back.dim>0&&(back.tintMode=="sync"||back.tintMode=="none")){
                topCol=Mix(topCol,ink,back.dim*2/3);botCol=Mix(botCol,ink,back.dim*2/3);
            }
            Shade(bounds,topCol,botCol);
            return;
        }
        int dim=back.dim;
        if(back.source=="gradient"){
            Color hi=Mix(Rgb(0x1f2228),baseTint,Math.Max(14,strength*44/100));
            Color lo=Mix(Rgb(0x0d0e11),baseTint,Math.Max(4,strength*12/100));
            if(dim>0){hi=Mix(hi,ink,dim*3/4);lo=Mix(lo,ink,dim*3/4);}
            Shade(bounds,hi,lo);
            using(var path=new GraphicsPath()){
                var glowR=new Rectangle(bounds.X-bounds.Width/5,bounds.Y-bounds.Height/3,bounds.Width*7/5,bounds.Height*6/5);
                path.AddEllipse(glowR);
                using(var br=new PathGradientBrush(path)){
                    int a=Limit((100-dim)*Math.Max(24,strength*72/100)/100,0,90);
                    br.CenterColor=Color.FromArgb(a,baseTint);
                    br.SurroundColors=new[]{Color.FromArgb(0,0,0,0)};
                    g.FillRectangle(br,bounds);
                }
            }
            return;
        }
        topCol=Mix(Rgb(0x17191d),baseTint,strength*10/100);
        botCol=Mix(Rgb(0x0e1013),baseTint,strength*6/100);
        if(dim>0){topCol=Mix(topCol,ink,dim*2/3);botCol=Mix(botCol,ink,dim*2/3);}
        Shade(bounds,topCol,botCol);
        int pitch=Limit(18*back.zoom/100,14,72);
        if(back.source=="grid"){
            Color minor=Color.FromArgb(Limit((100-dim)*26/100,4,34),Mix(Rgb(0x9ca3af),baseTint,strength*55/100));
            Color major=Color.FromArgb(Limit((100-dim)*58/100,8,72),baseTint);
            using(var pm=new Pen(minor))using(var pM=new Pen(major)){
                int idx=0;
                for(int gx=bounds.Left+pitch;gx<bounds.Right;gx+=pitch,idx++)
                    g.DrawLine(idx%4==3?pM:pm,gx,bounds.Top,gx,bounds.Bottom);
                idx=0;
                for(int gy=bounds.Top+pitch;gy<bounds.Bottom;gy+=pitch,idx++)
                    g.DrawLine(idx%4==3?pM:pm,bounds.Left,gy,bounds.Right,gy);
            }
        }else if(back.source=="dots"){
            int dotA=Limit((100-dim)*72/100,10,88);
            fillBrush.Color=Color.FromArgb(dotA,Mix(Rgb(0x8e95a2),baseTint,strength*65/100));
            for(int gy=bounds.Top+pitch/2;gy<bounds.Bottom;gy+=pitch)
                for(int gx=bounds.Left+pitch/2;gx<bounds.Right;gx+=pitch)
                    g.FillRectangle(fillBrush,gx,gy,2,2);
        }
    }
    Rectangle BackPlacement(Rectangle bounds){
        if(backImageSize.IsEmpty)return Rectangle.Empty;
        double z=Math.Max(bounds.Width/(double)backImageSize.Width,bounds.Height/(double)backImageSize.Height)*back.zoom/100;
        int w=(int)Math.Ceiling(backImageSize.Width*z),h=(int)Math.Ceiling(backImageSize.Height*z);
        return new Rectangle((bounds.Width-w)*back.x/1000,(bounds.Height-h)*back.y/1000,w,h);
    }
    ColorMatrix BackMatrix(){
        float s=1+back.saturation/100f;
        float[] l={.2126f,.7152f,.0722f};
        var m=new float[5][];
        for(int i=0;i<5;i++)m[i]=new float[5];
        for(int i=0;i<3;i++)for(int j=0;j<3;j++)m[i][j]=(1-s)*l[i]+(i==j?s:0);
        m[3][3]=1;m[4][4]=1;
        return new ColorMatrix(m);
    }
    // Use one luminance ramp for the whole frame. Scaling towards graphite
    // and paper at the ends keeps the desktop hue intact through the clouds.
    static int[] SkyRamp(Color accent,bool lift){
        int[] ramp=new int[256];
        double pivot=.30*accent.R+.59*accent.G+.11*accent.B;
        for(int i=0;i<256;i++){
            double l=lift?i+.32*i*(255-i)/255:i;
            double a=l<pivot?l/pivot:pivot==255?1:(255-l)/(255-pivot);
            int r=Limit((int)Math.Round(l+(accent.R-pivot)*a),0,255);
            int g=Limit((int)Math.Round(l+(accent.G-pivot)*a),0,255);
            int b=Limit((int)Math.Round(l+(accent.B-pivot)*a),0,255);
            ramp[i]=unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;
        }
        return ramp;
    }
    static void FinishScene(Bitmap b,Color accent,int tint,int dim,bool sky){
        int[] ramp=SkyRamp(accent,sky);
        int[] row=new int[b.Width];
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadWrite,b.PixelFormat);
        try{
            for(int y=0;y<b.Height;y++){
                IntPtr ptr=IntPtr.Add(bits.Scan0,bits.Stride*y);
                System.Runtime.InteropServices.Marshal.Copy(ptr,row,0,row.Length);
                int gain=(100-dim)*(1024-(sky?36:112)*y/b.Height)/100;
                for(int x=0;x<row.Length;x++){
                    int c=row[x],r=(c>>16)&255,g=(c>>8)&255,bl=c&255;
                    int l=(30*r+59*g+11*bl+50)/100;
                    int t=ramp[l];
                    if(tint<100){
                        int k=100-tint;
                        r=(r*k+((t>>16)&255)*tint+50)/100;
                        g=(g*k+((t>>8)&255)*tint+50)/100;
                        bl=(bl*k+(t&255)*tint+50)/100;
                        t=(r<<16)|(g<<8)|bl;
                    }
                    row[x]=unchecked((int)0xff000000)|((((t>>16)&255)*gain>>10)<<16)
                         |((((t>>8)&255)*gain>>10)<<8)|((t&255)*gain>>10);
                }
                System.Runtime.InteropServices.Marshal.Copy(row,0,ptr,row.Length);
            }
        }finally{b.UnlockBits(bits);}
    }
    void Compose(Rectangle bounds,string key){
        if(bounds.Width<=0||bounds.Height<=0)return;
        int d=1+back.blur/8,w=Math.Max(1,(bounds.Width+d-1)/d),h=Math.Max(1,(bounds.Height+d-1)/d);
        var next=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        using(var p=Graphics.FromImage(next))
        using(var attr=new ImageAttributes()){
            p.ScaleTransform(w/(float)bounds.Width,h/(float)bounds.Height);
            p.InterpolationMode=backgroundOpen?InterpolationMode.HighQualityBilinear:InterpolationMode.HighQualityBicubic;
            p.PixelOffsetMode=PixelOffsetMode.Half;
            attr.SetWrapMode(WrapMode.TileFlipXY);
            attr.SetColorMatrix(BackMatrix());
            p.DrawImage(backImage,BackPlacement(bounds),0,0,backImage.Width,backImage.Height,GraphicsUnit.Pixel,attr);
        }
        FinishScene(next,BackTint,back.tintMode=="none"?0:back.tint,back.dim,back.source=="sky");
        if(back.pixel&&d>1){
            using(var small=next){
                next=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb);
                using(var p=Graphics.FromImage(next))
                using(var attr=new ImageAttributes()){
                    p.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    p.DrawImage(small,new Rectangle(Point.Empty,next.Size),0,0,w,h,GraphicsUnit.Pixel,attr);
                }
            }
        }
        WallpaperFx.Apply(next,back,BackPlacement(bounds),(int)g.DpiX);
        if(scenery!=null)scenery.Dispose();
        scenery=next;sceneryKey=key;
        // Outside the editor only the composed frame is kept.
        if(!backgroundOpen){backImage.Dispose();backImage=null;}
    }

    // ---- Editor ----
    bool fxPage;
    void BeginBackdrop(string file=null,bool effects=false){
        if(backgroundOpen)return;
        fxPage=effects;
        if(settings)EndOptions(true);
        guide=false;StopSlide();
        backSaved=back.Copy();backgroundOpen=true;DoubleBuffered=true;
        if(backImage==null)sceneryKey="";
        if(file!=null)PickBackdropPath(file);
        Invalidate();
    }
    void EndBackdrop(bool keep){
        if(!backgroundOpen)return;
        if(!keep)back=backSaved;
        backgroundOpen=false;backDrag=null;Capture=false;
        if(keep){
            SaveBackdrop();
            skyMode=ProceduralBack?"plain":back.tintMode=="blue"?"blue":"sync";
            SaveArt();
            if(cfg["syncsrc"]=="App background")Palette();
        }else Rotation();
        if(backImage!=null){backImage.Dispose();backImage=null;backImageKey="";}
        if(!HomeVisible)DropScenery();
        ReleaseStartBuffer();Invalidate();
    }
    void PickBackdropPath(string path){
        if(Directory.Exists(path)){back.source="folder";back.folder=path;NextBackground();}
        else if(File.Exists(path)){back.source="picture";back.path=path;back.x=back.y=500;back.zoom=100;}
        Invalidate();
    }
    void ChooseBackPicture(){
        using(var dlg=new OpenFileDialog{Title=T("Choose a background"),Filter=T("Pictures")+"|"+Types+"|"+T("All files")+"|*.*"})
            if(dlg.ShowDialog(this)==DialogResult.OK)PickBackdropPath(dlg.FileName);
    }
    void ChooseBackFolder(){
        string chosen=FolderPicker.Show(this,T("Choose a folder to shuffle through"),back.folder);
        if(!String.IsNullOrEmpty(chosen))PickBackdropPath(chosen);
    }
    void PickSolid(){
        var c=PickColour(back.colour);
        if(!c.HasValue)return;
        back.colour=back.hue=c.Value;back.source="colour";back.tintMode="custom";Invalidate();
    }
    void PickTint(){
        if(back.source=="colour"){PickSolid();return;}
        var c=PickColour(BackTint.ToArgb()&0xffffff);
        if(c.HasValue){back.hue=c.Value;back.tintMode="custom";Invalidate();}
    }
    void StartBackDrag(){
        if(ProceduralBack)return;
        var anchor=mouse;int ox=back.x,oy=back.y;
        Capture=true;
        backDrag=p=>{
            var b=BackBounds;var dest=BackPlacement(b);
            if(dest.IsEmpty)return;
            if(dest.Width>b.Width)back.x=Limit(ox-(p.X-anchor.X)*1000/(dest.Width-b.Width),0,1000);
            if(dest.Height>b.Height)back.y=Limit(oy-(p.Y-anchor.Y)*1000/(dest.Height-b.Height),0,1000);
            Invalidate();
        };
    }
    void BackSlider(int x,int y,string label,int value,int min,int max,int zero,string unit,Action<int> set){
        const int w=322;
        Label(label,new Rectangle(x,y,200,18),light);
        var readout=new Rectangle(x+w-58,y,58,18);Well(readout);
        Label(value+unit,readout,value==zero?muted:signal,mono,1);
        Hot(readout,()=>{set(zero);Invalidate();},T("Reset ")+label.ToLowerInvariant());
        int left=x+6,len=w-12,cy=y+(H<580?25:28);
        int at=left+(value-min)*len/(max-min),origin=left+(zero-min)*len/(max-min);
        Well(new Rectangle(left-2,cy-3,len+4,6));
        Box(new Rectangle(Math.Min(origin,at),cy-1,Math.Abs(at-origin)+1,3),signal);
        var cap=new Rectangle(at-5,cy-8,11,17);
        Plate(cap,true);Edge(cap,ink);Line(at,cy-4,at,cy+4,signal);
        Hot(new Rectangle(x,cy-8,w,17),()=>{
            Action<Point> drag=p=>{set(Limit(min+(int)Math.Round((p.X-left)*(double)(max-min)/len),min,max));Invalidate();};
            backDrag=drag;Capture=true;drag(mouse);
        },"Drag to adjust   ·   Click the number to reset");
    }
    void DrawBackdropPanel(){
        if(backPreview)Welcome();
        else{TitleBar();PaintScenery(BackBounds);}
        Plate(new Rectangle(0,H-39,W,39));
        hits.Clear();
        Button(new Rectangle(W-154,4,32,24),"",()=>{EndBackdrop(true);Options();},false,"Customise   F2","settings");
        Button(new Rectangle(W-110,3,32,26),"",()=>WindowState=FormWindowState.Minimized,false,"Minimise","min");
        Button(new Rectangle(W-76,3,32,26),"",Maximise,false,"Maximise","max");
        Button(new Rectangle(W-42,3,36,26),"",Close,false,"Close","exit");
        int x=W-352;
        Hot(new Rectangle(0,32,x,H-32),StartBackDrag,ProceduralBack?"":"Drag to position   ·   Scroll to zoom");
        if(!ProceduralBack){
            barY=H-33;
            Label("Drag to position   ·   Scroll to zoom   ·   Space toggles the card",new Rectangle(14,H-39,x-28,39),muted);
        }
        var frame=new Rectangle(x,32,352,H-32);
        Box(frame,Rgb(0x232528));Edge(frame,ink);
        Plate(new Rectangle(x,33,352,40));barY=39;
        Key(x+14,107,"Background",()=>fxPage=false,"","Picture and framing",!fxPage);
        Key(x+124,91,"Effects",()=>fxPage=true,"pixel","Background effects",fxPage);
        Label(backPreview?"LIVE PREVIEW":"BACKGROUND ONLY",new Rectangle(x+219,33,115,40),signal,micro,2);
        int u=x+15,y=81;

        if(fxPage)DrawEffects(u,y);
        else{
        Section("SOURCE",u,y,322);y+=22;barY=y;
        Key(u,106,"Sky",()=>back.source="sky","","Painted sky",back.source=="sky");
        Key(u+108,106,"Desktop",()=>{back.source="desktop";back.tintMode="none";},"desk","Windows wallpaper",back.source=="desktop");
        Key(u+216,106,"Colour…",PickSolid,"","Solid colour",back.source=="colour");
        y+=29;barY=y;
        Key(u,106,"Picture…",ChooseBackPicture,"open","One picture",back.source=="picture");
        Key(u+108,106,"Folder…",ChooseBackFolder,"grid","Shuffle a folder",back.source=="folder");
        Key(u+216,106,"Favourites",()=>{back.source="faves";NextBackground();},"star","Shuffle your starred pictures",back.source=="faves");
        y+=29;barY=y;
        Key(u,106,"Gradient",()=>back.source="gradient","","Atmospheric accent gradient",back.source=="gradient");
        Key(u+108,106,"Grid",()=>back.source="grid","","Architectural drafting grid",back.source=="grid");
        Key(u+216,106,"Dots",()=>back.source="dots","","Minimal dot matrix",back.source=="dots");
        y+=30;
        bool shuffleMode=back.source=="folder"||back.source=="faves";
        int nameW=shuffleMode?214:322;
        var name=new Rectangle(u,y,nameW,24);Well(name);
        string what=back.source=="sky"?"Painted sky":back.source=="desktop"?(stockDesktop?"Windows default · painted sky":"Desktop wallpaper"):
            back.source=="colour"?"#"+back.colour.ToString("X6"):back.source=="gradient"?"Accent studio gradient":back.source=="grid"?"Drafting grid":back.source=="dots"?"Dot matrix":
            back.source=="faves"?(String.IsNullOrEmpty(back.path)?"Favourites":Path.GetFileName(back.path)):
            back.source=="folder"?Path.GetFileName(back.folder.TrimEnd('\\'))+"   ·   "+Path.GetFileName(back.path):Path.GetFileName(back.path);
        if(back.source=="colour"){Box(new Rectangle(name.Right-20,name.Y+5,14,14),Rgb(back.colour));Hot(name,PickSolid,"Solid colour");}
        Label(what,new Rectangle(u+8,y,nameW-26,24),muted,small);
        if(shuffleMode){
            barY=y-1;
            int[] steps={0,1,5,15,60};
            Key(u+218,68,back.every==0?"Manual":back.every<60?back.every+T(" min"):T("1 hr"),()=>{
                back.every=steps[(Array.IndexOf(steps,back.every)+1)%steps.Length];
            },"","Change automatically");
            Key(u+288,34,"",NextBackground,"next","Next picture");
        }
        y+=29;

        Section("TINT",u,y,322);y+=22;barY=y;
        Key(u,79,"Desktop",()=>back.tintMode="sync","","Follow the wallpaper accent",back.tintMode=="sync");
        Key(u+81,79,"Blue",()=>back.tintMode="blue","","",back.tintMode=="blue");
        Key(u+162,79,"Custom…",PickTint,"","",back.tintMode=="custom");
        Key(u+243,79,"None",()=>back.tintMode="none","","Original colours",back.tintMode=="none");
        if(back.tintMode=="custom")Box(new Rectangle(u+162+66,y+10,7,7),Rgb(back.source=="colour"?back.colour:back.hue));
        y+=30;
        if(back.tintMode!="none"&&back.source!="colour"){BackSlider(u,y,"Strength",back.tint,0,100,100,"%",v=>back.tint=v);}
        else{
            var strip=new Rectangle(u,y+5,322,22);Well(strip);
            Label(back.tintMode=="none"?"Original colours":"Dim controls background brightness",strip,muted,small,1);
        }
        y+=36;

        Section(ProceduralBack?"STYLE":"IMAGE",u,y,322);y+=22;
        int step=Math.Max(34,Math.Min(40,(H-50-y-29)/4));
        if(back.source=="grid"||back.source=="dots"){
            BackSlider(u,y,"Pattern scale",back.zoom,100,400,100,"%",v=>back.zoom=v);y+=step;
            BackSlider(u,y,"Dim",back.dim,0,90,0,"%",v=>back.dim=v);y+=step;
        }else if(ProceduralBack){
            BackSlider(u,y,"Dim",back.dim,0,90,0,"%",v=>back.dim=v);y+=step;
        }else{
            BackSlider(u,y,"Zoom",back.zoom,100,400,100,"%",v=>back.zoom=v);y+=step;
            BackSlider(u,y,"Dim",back.dim,0,90,10,"%",v=>back.dim=v);y+=step;
            BackSlider(u,y,"Blur",back.blur,0,40,0,"",v=>back.blur=v);y+=step;
            BackSlider(u,y,"Saturation",back.saturation,-100,100,0,"",v=>back.saturation=v);y+=step;
        }
        barY=y+1;
        if(!ProceduralBack){
            Key(u,106,"Centre",()=>{back.x=back.y=500;},"","Centre the picture");
            Key(u+108,106,back.pixel?Backdrop.Effects[back.effect]:"Effects",()=>fxPage=true,"pixel","Choose an effect",back.pixel);
        }
        Key(u+216,106,backPreview?"Hide card":"Show card",()=>backPreview=!backPreview,"","Show the start card   Space",backPreview);

        }
        Plate(new Rectangle(x,H-46,352,46));barY=H-36;
        Key(x+10,86,"Reset",()=>{if(fxPage){back.effect=back.intensity=back.density=1;back.cell=2;back.fade=false;back.pixel=back.light=false;}else back=new Backdrop();},"","Clean black background");
        Key(W-176,81,"Cancel",()=>EndBackdrop(false),"","Esc");
        Primary(new Rectangle(W-92,barY,81,27),"Save",()=>EndBackdrop(true),"Enter");
    }
    void FxRow(int u,int y,string title,string[] labels,int selected,Action<int> set){
        Section(title,u,y,322);barY=y+22;
        for(int i=0;i<labels.Length;i++){
            int j=i,x=324*i/labels.Length;
            Key(u+x,324*(i+1)/labels.Length-x-2,labels[i],()=>set(j),"","",i==selected);
        }
    }
    void DrawEffects(int u,int y){
        if(ProceduralBack){
            Section("PICTURE EFFECTS",u,y,322);
            Label("Choose a picture or try the sky to preview filters.",new Rectangle(u,y+25,322,28),muted);
            barY=y+59;
            Key(u+157,165,"Preview sky",()=>{back.source="sky";back.pixel=true;},"image","Preview with the built-in sky");
            barY=y+59;Key(u,154,"Choose picture…",ChooseBackPicture,"open");return;
        }
        Section("WALLPAPER EFFECT",u,y,322);
        for(int i=0;i<5;i++){
            int j=i;barY=y+23+30*(i/3);
            Key(u+108*(i%3),106,Backdrop.Effects[i],()=>{back.pixel=j!=0;if(j!=0)back.effect=j;},"","",i==(back.pixel?back.effect:0));
        }
        barY=y+53;
        Key(u+216,106,backPreview?"Hide card":"Show card",()=>backPreview=!backPreview,"","Show the start card   Space",backPreview);
        y+=91;
        if(back.pixel){
            FxRow(u,y,"INTENSITY",new[]{"Subtle","Medium","Strong"},back.intensity,v=>back.intensity=v);
            y+=61;
            if(back.effect==2)FxRow(u,y,"CHARACTER DENSITY",new[]{"Sparse","Medium","Dense"},back.density,v=>back.density=v);
            else FxRow(u,y,back.effect==1?"PICTURE GRID":"PATTERN SIZE",new[]{"Fine","Normal","Large","Coarse"},back.cell-1,v=>back.cell=v+1);
            y+=61;
            FxRow(u,y,"PAPER",new[]{"Dark","Light"},back.light?1:0,v=>back.light=v==1);
            y+=61;
            barY=y;
            FxRow(u,y,"FADE TOWARD BOTTOM",new[]{"Off","On"},back.fade?1:0,v=>back.fade=v==1);y+=20;
            y+=40;
        }
        if(y+32>H-51)return;
        var box=new Rectangle(u,y,322,32);Well(box);
        Label(!back.pixel?"Original background":back.effect==1?"8 × 8 Bayer    /    Picture grid":back.effect==2?"5 × 7 glyphs    /    . : - = + * # @":back.effect==3?"Halftone    /    Dot screen":"Scanlines    /    Horizontal",box,signal,mono,1);
    }
}
