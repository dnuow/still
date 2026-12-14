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
    public string source="sky",path="",folder="",tintMode="sync";
    public int colour=0x1d2532,hue=0x82bfff,zoom=100,x=500,y=500,dim=18,blur=0,saturation=0,tint=100,every=0;
    public bool pixel;
    public Backdrop Copy(){return (Backdrop)MemberwiseClone();}
    public static Backdrop Preset(string mode){
        var b=new Backdrop();
        if(mode=="blue")b.tintMode="blue";
        else if(mode=="plain"){b.source="colour";b.colour=0x1a1c20;b.tintMode="none";}
        return b;
    }
    public IEnumerable<string> Lines(){
        return new[]{"source="+source,"path="+path,"folder="+folder,"tint-mode="+tintMode,
            "colour="+colour.ToString("X6"),"hue="+hue.ToString("X6"),"zoom="+zoom,"x="+x,"y="+y,
            "dim="+dim,"blur="+blur,"saturation="+saturation,"tint="+tint,"every="+every,"pixel="+(pixel?"on":"off")};
    }
    static int Clamp(int v,int lo,int hi){return Math.Max(lo,Math.Min(hi,v));}
    public static Backdrop Parse(string[] lines){
        var b=new Backdrop();
        var d=new Dictionary<string,string>();
        foreach(var line in lines){int i=line.IndexOf('=');if(i>0)d[line.Substring(0,i)]=line.Substring(i+1);}
        Func<string,int,int,int,int> num=(k,lo,hi,def)=>{int v;return d.ContainsKey(k)&&Int32.TryParse(d[k],out v)?Clamp(v,lo,hi):def;};
        Func<string,int,int> hex=(k,def)=>{int v;return d.ContainsKey(k)&&Int32.TryParse(d[k],System.Globalization.NumberStyles.HexNumber,null,out v)?v&0xffffff:def;};
        string s;
        if(d.TryGetValue("source",out s)&&new[]{"sky","desktop","picture","folder","colour"}.Contains(s))b.source=s;
        if(d.TryGetValue("path",out s))b.path=s;
        if(d.TryGetValue("folder",out s))b.folder=s;
        if(d.TryGetValue("tint-mode",out s)&&new[]{"sync","blue","custom","none"}.Contains(s))b.tintMode=s;
        b.colour=hex("colour",b.colour);b.hue=hex("hue",b.hue);
        b.zoom=num("zoom",100,300,100);b.x=num("x",0,1000,500);b.y=num("y",0,1000,500);
        b.dim=num("dim",0,90,18);b.blur=num("blur",0,40,0);b.saturation=num("saturation",-100,100,0);
        b.tint=num("tint",0,100,100);b.every=num("every",0,60,0);
        b.pixel=d.TryGetValue("pixel",out s)&&s=="on";
        return b;
    }
}

partial class Still {
    Bitmap scenery,backImage;
    int skylineTint=0,backLoad;
    string skyMode="sync",sceneryKey="",backImageKey="",backLoading;
    Size backImageSize;
    bool stockDesktop,backgroundOpen,backPreview=true;
    Backdrop back=new Backdrop(),backSaved;
    Action<Point> backDrag;
    Timer backTimer;
    static readonly Random shuffle=new Random();
    bool LogoOnly {get{return artSource=="-"||(artSource==""&&stockDesktop);}}
    Color SkyColour {get{return skyMode=="blue"||(stockDesktop&&On("sync"))?Rgb(0x82bfff):signal;}}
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
        back=a.Length>0?Backdrop.Parse(a):Backdrop.Preset(skyMode);
        Rotation();
    }
    void SaveBackdrop(){Store("background.txt",back.Lines());Rotation();}
    void Rotation(){
        if(back.source=="folder"&&back.every>0&&!test){
            if(backTimer==null){
                backTimer=new Timer();
                // Rotate only while the start screen is actually showing.
                backTimer.Tick+=delegate{if(HomeVisible&&!settings&&!guide&&!backgroundOpen)Safe(NextBackground);};
            }
            backTimer.Stop();backTimer.Interval=back.every*60000;backTimer.Start();
        }else if(backTimer!=null)backTimer.Stop();
    }
    void NextBackground(){
        if(!Directory.Exists(back.folder)){Say("That folder is no longer available");return;}
        var files=Directory.EnumerateFiles(back.folder)
            .Where(f=>extensions.Contains(Path.GetExtension(f).ToLowerInvariant())).ToList();
        if(files.Count==0){Say("No pictures in that folder");return;}
        if(files.Count>1)files.Remove(back.path);
        back.path=files[shuffle.Next(files.Count)];back.x=back.y=500;
        if(!backgroundOpen)SaveBackdrop();
        Invalidate();
    }
    void TogglePixel(){back.pixel=!back.pixel;if(!backgroundOpen)SaveBackdrop();Invalidate();}

    // ---- Rendering ----
    void DropScenery(){
        ++backLoad;backLoading=null;
        if(scenery!=null){scenery.Dispose();scenery=null;}
        if(backImage!=null){backImage.Dispose();backImage=null;}
        sceneryKey=backImageKey="";skylineTint=0;
    }
    string BackFile(){
        string sky=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Still-sky.jpg");
        switch(back.source){
            case "desktop":return stockDesktop?sky:wallPath;
            case "picture":case "folder":return File.Exists(back.path)?back.path:sky;
            default:return sky;
        }
    }
    Color BackTint {get{return back.tintMode=="blue"?Rgb(0x82bfff):back.tintMode=="custom"?Rgb(back.hue):stockDesktop&&On("sync")?Rgb(0x82bfff):signal;}}
    int Divider {get{return back.pixel?3:1+back.blur/8;}}
    string SceneKey(Rectangle bounds,string file){
        return String.Join("|",file,bounds.Width,bounds.Height,back.zoom,back.x,back.y,back.dim,back.blur,
            back.saturation,back.tint,back.tintMode,BackTint.ToArgb(),back.pixel);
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
        if(busy){Shade(bounds,Rgb(0x212327),Rgb(0x101114));return;}
        if(back.source=="colour"){
            var c=Mix(Rgb(back.colour),ink,back.dim*2/3);
            Shade(bounds,c,Mix(c,ink,55));
            return;
        }
        string file=BackFile(),key=SceneKey(bounds,file);
        if(key!=sceneryKey){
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
        int d=sceneryKey==key?Divider:Math.Max(1,(bounds.Width+scenery.Width-1)/scenery.Width);
        g.DrawImage(scenery,new Rectangle(bounds.X,bounds.Y,scenery.Width*d,scenery.Height*d),0,0,scenery.Width,scenery.Height,GraphicsUnit.Pixel);
        g.Restore(state);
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
    static void LuminosityTint(Bitmap b,Color tint,float k,float dim){
        // Matches Mint-UI's CSS `background-blend-mode: luminosity` over --mint-sage:
        // preserves the sky's original light and shadows while taking the accent's hue & saturation.
        float cR=tint.R/255f,cG=tint.G/255f,cB=tint.B/255f;
        float cLum=.30f*cR+.59f*cG+.11f*cB;
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadWrite,b.PixelFormat);
        try{
            int[] row=new int[b.Width];
            for(int y=0;y<b.Height;y++){
                IntPtr ptr=IntPtr.Add(bits.Scan0,bits.Stride*y);
                System.Runtime.InteropServices.Marshal.Copy(ptr,row,0,row.Length);
                for(int x=0;x<row.Length;x++){
                    int c=row[x];
                    float sR=((c>>16)&255)/255f,sG=((c>>8)&255)/255f,sB=(c&255)/255f;
                    float r=sR,gr=sG,bl=sB;
                    if(k>0f){
                        float l=.30f*sR+.59f*sG+.11f*sB;
                        float d=l-cLum;
                        float tR=cR+d,tG=cG+d,tB=cB+d;
                        float mn=Math.Min(tR,Math.Min(tG,tB)),mx=Math.Max(tR,Math.Max(tG,tB));
                        if(mn<0f){float f=l/(l-mn);tR=l+(tR-l)*f;tG=l+(tG-l)*f;tB=l+(tB-l)*f;}
                        if(mx>1f){float f=(1f-l)/(mx-l);tR=l+(tR-l)*f;tG=l+(tG-l)*f;tB=l+(tB-l)*f;}
                        r=sR+(tR-sR)*k;gr=sG+(tG-sG)*k;bl=sB+(tB-sB)*k;
                    }
                    int oR=Limit((int)(r*dim*255f+.5f),0,255);
                    int oG=Limit((int)(gr*dim*255f+.5f),0,255);
                    int oB=Limit((int)(bl*dim*255f+.5f),0,255);
                    row[x]=unchecked((int)0xff000000)|(oR<<16)|(oG<<8)|oB;
                }
                System.Runtime.InteropServices.Marshal.Copy(row,0,ptr,row.Length);
            }
        }finally{b.UnlockBits(bits);}
    }
    static void PixelScene(Bitmap b){
        // Retro 16-bit style ordered dither: boosts saturation/contrast slightly
        // and quantizes with a clean 4x4 Bayer grid for crisp sky dither bands.
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadWrite,b.PixelFormat);
        try{
            int[] row=new int[b.Width];
            for(int y=0;y<b.Height;y++){
                IntPtr ptr=IntPtr.Add(bits.Scan0,bits.Stride*y);
                System.Runtime.InteropServices.Marshal.Copy(ptr,row,0,row.Length);
                for(int x=0;x<row.Length;x++){
                    int c=row[x];
                    if((c>>24)!=-1)continue;
                    int l=((c&255)*2+((c>>8)&255)*11+((c>>16)&255)*3)/16;
                    int t=(bayer[(x&3)+4*(y&3)]-8)*3/2;
                    int output=unchecked((int)0xff000000);
                    for(int bit=0;bit<=16;bit+=8){
                        int v=(c>>bit)&255;
                        v=v+(v-l)/4+(v-128)/12;
                        v=Limit(((v+t+12)/24)*24,0,255);
                        output|=v<<bit;
                    }
                    row[x]=output;
                }
                System.Runtime.InteropServices.Marshal.Copy(row,0,ptr,row.Length);
            }
        }finally{b.UnlockBits(bits);}
    }
    void Compose(Rectangle bounds,string key){
        int d=Divider,w=Math.Max(1,(bounds.Width+d-1)/d),h=Math.Max(1,(bounds.Height+d-1)/d);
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
        float k=back.tintMode=="none"?0:back.tint/100f,dim=1-back.dim/100f;
        if(k>0f||dim<1f)LuminosityTint(next,BackTint,k,dim);
        using(var p=Graphics.FromImage(next))
        using(var fade=new LinearGradientBrush(new Rectangle(0,0,w,h),Color.FromArgb(10,ink),Color.FromArgb(84,ink),90f))
            p.FillRectangle(fade,0,0,w,h);
        if(back.pixel)PixelScene(next);
        if(scenery!=null)scenery.Dispose();
        scenery=next;sceneryKey=key;
        // Outside the editor only the composed frame is kept.
        if(!backgroundOpen){backImage.Dispose();backImage=null;}
    }

    // ---- Editor ----
    void BeginBackdrop(string file=null){
        if(backgroundOpen)return;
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
            skyMode=back.source=="colour"?"plain":back.tintMode=="blue"?"blue":"sync";
            SaveArt();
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
        using(var dlg=new OpenFileDialog{Title="Choose a background",Filter="Pictures|"+Types+"|All files|*.*"})
            if(dlg.ShowDialog(this)==DialogResult.OK)PickBackdropPath(dlg.FileName);
    }
    void ChooseBackFolder(){
        using(var dlg=new FolderBrowserDialog{Description="Choose a folder to shuffle through",SelectedPath=back.folder})
            if(dlg.ShowDialog(this)==DialogResult.OK)PickBackdropPath(dlg.SelectedPath);
    }
    int? PickColour(int start){
        using(var picker=new ColorDialog{FullOpen=true,Color=Rgb(start)})
            return picker.ShowDialog(this)==DialogResult.OK?picker.Color.ToArgb()&0xffffff:(int?)null;
    }
    void StartBackDrag(){
        if(back.source=="colour")return;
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
        Hot(readout,()=>{set(zero);Invalidate();},"Reset "+label.ToLowerInvariant());
        int left=x+6,len=w-12,cy=y+28;
        int at=left+(value-min)*len/(max-min),origin=left+(zero-min)*len/(max-min);
        Well(new Rectangle(left-2,cy-3,len+4,6));
        Box(new Rectangle(Math.Min(origin,at),cy-1,Math.Abs(at-origin)+1,3),signal);
        var cap=new Rectangle(at-5,cy-8,11,17);
        Plate(cap,true);Edge(cap,ink);Line(at,cy-4,at,cy+4,signal);
        Hot(new Rectangle(x,y+19,w,19),()=>{
            Action<Point> drag=p=>{set(Limit(min+(int)Math.Round((p.X-left)*(double)(max-min)/len),min,max));Invalidate();};
            backDrag=drag;Capture=true;drag(mouse);
        },"Drag to adjust   ·   Click the number to reset");
    }
    void DrawBackdropPanel(){
        if(backPreview)Welcome();
        else{TitleBar();PaintScenery(BackBounds);}
        Plate(new Rectangle(0,H-39,W,39));
        hits.Clear();
        int x=W-352;
        Hot(new Rectangle(0,32,x,H-32),StartBackDrag,back.source=="colour"?"":"Drag to position   ·   Scroll to zoom");
        if(back.source!="colour"){
            barY=H-33;
            Label("Drag to position   ·   Scroll to zoom   ·   Space toggles the card",new Rectangle(14,H-39,x-28,39),muted);
        }
        var frame=new Rectangle(x,32,352,H-32);
        Box(frame,Rgb(0x232528));Edge(frame,ink);
        Plate(new Rectangle(x,33,352,40));Label("Background",new Rectangle(x+15,33,204,40),light,heading);
        Label("LIVE PREVIEW",new Rectangle(x+205,33,129,40),signal,micro,2);
        int u=x+15,y=81;

        Section("SOURCE",u,y,322);y+=24;barY=y;
        Key(u,106,"Sky",()=>back.source="sky","","Painted sky",back.source=="sky");
        Key(u+108,106,"Desktop",()=>back.source="desktop","desk","Windows wallpaper",back.source=="desktop");
        Key(u+216,106,"Colour…",()=>{var c=PickColour(back.colour);if(c!=null){back.colour=c.Value;back.source="colour";}},"","Solid colour",back.source=="colour");
        y+=30;barY=y;
        Key(u,106,"Picture…",ChooseBackPicture,"open","One picture",back.source=="picture");
        Key(u+108,106,"Folder…",ChooseBackFolder,"grid","Shuffle a folder",back.source=="folder");
        if(back.source=="folder"){
            int[] steps={0,1,5,15,60};
            Key(u+216,70,back.every==0?"Manual":back.every<60?back.every+" min":"1 hr",()=>{
                back.every=steps[(Array.IndexOf(steps,back.every)+1)%steps.Length];
            },"","Change automatically");
            Key(u+288,34,"",NextBackground,"next","Next picture");
        }
        y+=30;
        var name=new Rectangle(u,y,322,22);Well(name);
        string what=back.source=="sky"?"Painted sky":back.source=="desktop"?(stockDesktop?"Windows default · painted sky":"Desktop wallpaper"):
            back.source=="colour"?"#"+back.colour.ToString("X6"):back.source=="folder"?Path.GetFileName(back.folder.TrimEnd('\\'))+"   ·   "+Path.GetFileName(back.path):Path.GetFileName(back.path);
        if(back.source=="colour")Box(new Rectangle(name.Right-20,name.Y+4,14,14),Rgb(back.colour));
        Label(what,new Rectangle(u+8,y,296,22),muted,small);
        y+=31;

        Section("TINT",u,y,322);y+=24;barY=y;
        Key(u,79,"Desktop",()=>back.tintMode="sync","","Follow the wallpaper accent",back.tintMode=="sync");
        Key(u+81,79,"Blue",()=>back.tintMode="blue","","",back.tintMode=="blue");
        Key(u+162,79,"Custom…",()=>{var c=PickColour(back.hue);if(c!=null){back.hue=c.Value;back.tintMode="custom";}},"","",back.tintMode=="custom");
        Key(u+243,79,"None",()=>back.tintMode="none","","Original colours",back.tintMode=="none");
        if(back.tintMode=="custom")Box(new Rectangle(u+162+66,y+10,7,7),Rgb(back.hue));
        y+=32;
        if(back.tintMode!="none"){BackSlider(u,y,"Strength",back.tint,0,100,100,"%",v=>back.tint=v);}
        y+=38;

        Section("IMAGE",u,y,322);y+=24;
        int step=Math.Max(36,Math.Min(42,(H-54-y-31)/4));
        BackSlider(u,y,"Zoom",back.zoom,100,300,100,"%",v=>back.zoom=v);y+=step;
        BackSlider(u,y,"Dim",back.dim,0,90,18,"%",v=>back.dim=v);y+=step;
        BackSlider(u,y,"Blur",back.blur,0,40,0,"",v=>back.blur=v);y+=step;
        BackSlider(u,y,"Saturation",back.saturation,-100,100,0,"",v=>back.saturation=v);y+=step;
        barY=y+1;
        Key(u,106,"Centre",()=>{back.x=back.y=500;},"","Centre the picture");
        Key(u+108,106,"Pixel",TogglePixel,"pixel","Pixel filter",back.pixel);
        Key(u+216,106,"Card",()=>backPreview=!backPreview,"","Show the start card   Space",backPreview);

        Plate(new Rectangle(x,H-46,352,46));barY=H-36;
        Key(x+10,86,"Reset",()=>{back=Backdrop.Preset("sync");},"","Painted sky with desktop tint");
        Key(W-176,81,"Cancel",()=>EndBackdrop(false),"","Esc");
        Primary(new Rectangle(W-92,barY,81,27),"Save",()=>EndBackdrop(true),"Enter");
    }
}
