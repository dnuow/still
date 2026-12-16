using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;
using Timer=System.Windows.Forms.Timer;

partial class Still {
    // "-" shows the Still stripes card by default. Empty follows the desktop; a local path is saved by choice.
    string artSource="-",lastCustomArt="";
    int artZoom=100,artPixel=0,artX=500,artY=500,artSerial;
    bool artFit,artTried,artPressed,artMoved,artHasAlpha;
    int oldX,oldY;
    Point artAnchor;
    Bitmap art,artFrame;
    GifPlayer artGif;
    Timer artGifTimer;
    const int ArtInnerH=186;
    int ArtInnerW {
        get{
            if(LogoOnly)return ArtInnerH;
            if(cfg["cardshape"]=="Square")return ArtInnerH;
            if(cfg["cardshape"]=="Wide")return 332;
            return art==null?332:Limit((int)Math.Round((double)ArtInnerH*art.Width/art.Height),ArtInnerH,332);
        }
    }
    int ArtBoxW {get{return ArtInnerW+2;}}
    int CardArea {get{return backgroundOpen||settings?W-352:W;}}
    bool PreviewArtOnly {get{return CardArea<ArtBoxW+362;}}
    int CardWidth {get{return ArtBoxW+(PreviewArtOnly?44:338);}}
    Rectangle ArtBounds{get{return new Rectangle((CardArea-CardWidth)/2+22,(H-7)/2-94,ArtBoxW,188);}}
    bool HomeVisible{get{return !gallery&&photo==null&&!busy&&!openingArgs;}}
    void ReadArt(){
        var a=Read("start-picture.txt");
        if(a.Length<5)return;
        if(a.Length>=6&&(a[5]=="plain"||a[5]=="blue"))skyMode=a[5];
        int size,x,y;
        if(!Int32.TryParse(a[1],out size)||!Int32.TryParse(a[3],out x)||!Int32.TryParse(a[4],out y))return;
        artSource=a[0];artPixel=Limit(size,0,6);artFit=a[2]=="fit";
        artX=Limit(x,0,1000);artY=Limit(y,0,1000);
        if(a.Length>=7)lastCustomArt=a[6];
        int percent;
        artZoom=a.Length>=8&&int.TryParse(a[7],out percent)?Limit(percent,100,400):100;
        if(artSource!=""&&artSource!="-")lastCustomArt=artSource;
    }
    void SaveArt(){
        if(artSource!=""&&artSource!="-")lastCustomArt=artSource;
        Store("start-picture.txt",new[]{artSource,artPixel.ToString(),artFit?"fit":"fill",artX.ToString(),artY.ToString(),skyMode,lastCustomArt,artZoom.ToString()});
        RedrawArt();
    }
    void RedrawArt(){
        if(artFrame!=null){artFrame.Dispose();artFrame=null;}
        Invalidate(ArtBounds);
    }
    void FreeArt(){
        DropScenery();
        if(artGifTimer!=null)artGifTimer.Stop();
        if(artGif!=null){artGif.Dispose();artGif=null;}
        ++artSerial;artTried=artPressed=false;
        if(art!=null){art.Dispose();art=null;}
        if(artFrame!=null){artFrame.Dispose();artFrame=null;}
    }
    void StartArtGif(GifPlayer player){
        if(artGifTimer!=null)artGifTimer.Stop();
        if(artGif!=null)artGif.Dispose();
        artGif=player;
        if(artGif==null)return;
        if(artGifTimer==null){
            artGifTimer=new Timer();
            artGifTimer.Tick+=delegate{
                if(artGif==null||!HomeVisible||settings||guide||backgroundOpen||WindowState==FormWindowState.Minimized){artGifTimer.Stop();return;}
                try{
                    artGif.Index=(artGif.Index+1)%artGif.Count;
                    Bitmap next=artGif.Render(art);
                    if(next!=art){if(art!=null)art.Dispose();art=next;}
                    artGifTimer.Interval=Math.Max(20,artGif.Delay);
                    RedrawArt();
                }catch(Exception){artGifTimer.Stop();}
            };
        }
        artGifTimer.Interval=Math.Max(20,artGif.Delay);
        if(!test)artGifTimer.Start();
    }
    async void LoadArt(string source,bool choosing){
        int id=++artSerial;
        artTried=true;
        string path=source==""?wallPath:source;
        Bitmap next=null;
        GifPlayer anim=null;
        try{
            if(source!="-"&&!(source==""&&stockDesktop))next=await Task.Run(()=>{
                anim=GifPlayer.TryOpen(path);
                if(anim!=null)return anim.Render();
                Size original;
                return WindowsImage.Load(path,540,out original,false);
            });
            if(id!=artSerial||IsDisposed||Disposing){if(anim!=null)anim.Dispose();return;}
            if(choosing){artSource=source;artZoom=100;artX=artY=500;SaveArt();}
            if(art!=null)art.Dispose();
            art=null;
            if(HomeVisible){art=next;next=null;artHasAlpha=HasAlpha(art);StartArtGif(anim);anim=null;RedrawArt();Invalidate();}
            else{if(anim!=null)anim.Dispose();artTried=false;}
        }catch(Exception){
            if(anim!=null)anim.Dispose();
            if(id!=artSerial||IsDisposed||Disposing)return;
            if(choosing)Say("Could not load that picture");
            else Invalidate(ArtBounds);
        }finally{if(next!=null)next.Dispose();}
    }
    void ArtChanged(){
        DetectDesktop();
        if(back.source=="desktop")DropScenery();
        if(artSource==""&&HomeVisible&&artTried)LoadArt("",false);
        if(HomeVisible)Invalidate();
    }
    void ChooseArt(){
        using(var dlg=new OpenFileDialog{Title=T("Choose a start picture"),Filter=T("Pictures")+"|"+Types+"|"+T("All files")+"|*.*"}){
            if(dlg.ShowDialog(this)==DialogResult.OK)LoadArt(dlg.FileName,true);
        }
    }
    void ArtMenu(Point at){
        var menu=new ContextMenuStrip{ShowImageMargin=false,Font=font,Renderer=new MenuPaint{accent=signal}};
        Action<string,bool,Action> add=(label,on,click)=>{
            var item=new ToolStripMenuItem(T(label)){ForeColor=on?signal:light,ShortcutKeyDisplayString=on?"●":"",Padding=new Padding(9,4,10,4)};
            item.Click+=delegate{Safe(click);};menu.Items.Add(item);
        };
        bool hasCustom=!String.IsNullOrEmpty(lastCustomArt)&&File.Exists(lastCustomArt);
        add("Choose picture…",!hasCustom&&artSource!=""&&artSource!="-",ChooseArt);
        if(hasCustom){
            string name=Path.GetFileName(lastCustomArt);
            if(name.Length>24)name=name.Substring(0,21)+"…";
            add(T("Custom · ")+name,String.Equals(artSource,lastCustomArt,StringComparison.OrdinalIgnoreCase),()=>LoadArt(lastCustomArt,true));
        }
        add("Desktop wallpaper",artSource=="",()=>LoadArt("",true));
        add("Stripes only",artSource=="-",()=>LoadArt("-",true));
        menu.Items.Add(new ToolStripSeparator());
        add("Pixelate",artPixel!=1,()=>{artPixel=artPixel==1?0:1;SaveArt();});
        add("Dither && card settings…",false,()=>{tab=2;Options();});
        add("Fine dither",artPixel==0,()=>{artPixel=0;SaveArt();});
        foreach(int n in new[]{2,3,4,6,1}){
            int step=n;
            add(step==1?"Smooth":step+T(" px blocks"),artPixel==step,()=>{artPixel=step;SaveArt();});
        }
        menu.Items.Add(new ToolStripSeparator());
        add("Fill and drag",!artFit,()=>{artFit=false;SaveArt();});
        add("Fit whole picture",artFit,()=>{artFit=true;artZoom=100;SaveArt();});
        if(art!=null)add(Local("Reset zoom","Redefinir zoom","ズームをリセット")+"   "+artZoom+"%",false,()=>{artZoom=100;artX=artY=500;SaveArt();});
        add("Centre picture",false,()=>{artX=artY=500;SaveArt();});
        menu.Items.Add(new ToolStripSeparator());
        add("Edit background…",false,()=>BeginBackdrop());
        if(!ProceduralBack){
            add("Wallpaper effects…",false,()=>BeginBackdrop(null,true));
            add(T(Backdrop.Effects[back.effect])+T(" (background)"),back.pixel,TogglePixel);
        }
        add("Sky · Match desktop",skyMode=="sync"&&back.tintMode!="custom",()=>SetSky("sync"));
        add("Sky · Blue",skyMode=="blue",()=>SetSky("blue"));
        add(Local("Sky · Custom…","Céu · Outra cor…","空 · 指定色…"),back.source=="sky"&&back.tintMode=="custom",()=>{
            var colour=PickColour(BackTint.ToArgb()&0xffffff);
            if(!colour.HasValue)return;
            if(back.source!="sky")back=Backdrop.Preset("sync");
            back.hue=colour.Value;back.tintMode="custom";skyMode="sync";
            DropScenery();SaveBackdrop();SaveArt();if(cfg["syncsrc"]=="App background")Palette();Invalidate();
        });
        add("Plain background",skyMode=="plain",()=>SetSky("plain"));
        menu.Closed+=delegate{if(!IsDisposed)BeginInvoke(new Action(menu.Dispose));};
        menu.Show(this,at);
    }
    Rectangle Placement(){
        int pw=ArtInnerW;
        double scale=artFit?Math.Min((double)pw/art.Width,(double)ArtInnerH/art.Height):Math.Max((double)pw/art.Width,(double)ArtInnerH/art.Height);
        scale*=artZoom/100.0;
        int w=Math.Max(1,(int)Math.Round(art.Width*scale)),h=Math.Max(1,(int)Math.Round(art.Height*scale));
        return new Rectangle((int)((long)(pw-w)*(w<=pw?500:artX)/1000),
            (int)((long)(ArtInnerH-h)*(h<=ArtInnerH?500:artY)/1000),w,h);
    }
    static int ZoomOffset(int cursor,int origin,int prior,int size,int viewport){
        if(size<=viewport)return 500;
        double offset=(cursor-origin)*(double)size/prior-cursor;
        return Limit((int)Math.Round(1000*offset/(size-viewport)),0,1000);
    }
    void ZoomArt(Point point,int delta){
        if(art==null||artPressed||LogoOnly||delta==0)return;
        int next=Limit(artZoom+10*Math.Sign(delta),100,400);
        if(next==artZoom)return;
        var before=Placement();
        artZoom=next;
        var after=Placement();
        artX=ZoomOffset(point.X-ArtBounds.X-1,before.X,before.Width,after.Width,ArtInnerW);
        artY=ZoomOffset(point.Y-ArtBounds.Y-1,before.Y,before.Height,after.Height,ArtInnerH);
        SaveArt();
    }
    void StartDragArt(){
        if(art==null||artFit&&artZoom==100){ArtMenu(mouse);return;}
        artAnchor=mouse;oldX=artX;oldY=artY;
        artMoved=false;artPressed=true;Capture=true;
    }
    void DragArt(Point pos){
        int x=pos.X-artAnchor.X,y=pos.Y-artAnchor.Y;
        if(!artMoved&&Math.Abs(x)+Math.Abs(y)<4)return;
        artMoved=true;
        int pw=ArtInnerW;
        var dest=Placement();
        if(dest.Width>pw)artX=Limit(oldX-x*1000/(dest.Width-pw),0,1000);
        if(dest.Height>ArtInnerH)artY=Limit(oldY-y*1000/(dest.Height-ArtInnerH),0,1000);
        RedrawArt();
    }
    void FinishArt(Point pos){
        artPressed=false;Capture=false;
        if(artMoved)SaveArt();
        else if(ArtBounds.Contains(pos))ArtMenu(pos);
    }
    static readonly int[] bayer={0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5};
    static void PixelPalette(Bitmap b){
        // A fixed 4x4 threshold grid keeps the dither steady while reframing.
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadWrite,b.PixelFormat);
        try{
            int[] row=new int[b.Width];
            for(int y=0;y<b.Height;y++){
                IntPtr ptr=IntPtr.Add(bits.Scan0,bits.Stride*y);
                System.Runtime.InteropServices.Marshal.Copy(ptr,row,0,row.Length);
                for(int x=0;x<row.Length;x++){
                    int c=row[x];
                    if((c>>24)!=-1)continue;
                    int l=((c&255)*3+((c>>8)&255)*10+((c>>16)&255)*3)/16;
                    int t=(bayer[(x&3)+4*(y&3)]-8)/2;
                    int output=unchecked((int)0xff000000);
                    for(int bit=0;bit<=16;bit+=8){
                        int v=(c>>bit)&255;
                        v=Limit(v+(v-l)/5+t,0,255);
                        output|=((v+8)/17*17)<<bit;
                    }
                    row[x]=output;
                }
                System.Runtime.InteropServices.Marshal.Copy(row,0,ptr,row.Length);
            }
        }finally{b.UnlockBits(bits);}
    }
    void SetSky(string mode){
        skyMode=mode;back=Backdrop.Preset(mode);DropScenery();SaveBackdrop();SaveArt();Invalidate();
    }
    static GraphicsPath StripeCuts(Rectangle area,int unit){
        var cuts=new GraphicsPath();
        for(int i=0;i<3;i++){
            int x=area.X+i*6*unit,y=area.Y;
            cuts.AddPolygon(new[]{new Point(x,y+12*unit),new Point(x+5*unit,y),
                new Point(x+8*unit,y),new Point(x+3*unit,y+12*unit)});
        }
        return cuts;
    }
    Backdrop CardFxConfig(){
        string fx=cfg["cardfx"];
        int effect=fx=="ASCII"?2:fx=="Halftone"?3:fx=="Scanlines"?4:1;
        int intensity=cfg["ditherint"]=="Subtle"?0:cfg["ditherint"]=="Strong"?2:1;
        int cell=cfg["dithergrid"]=="Fine"?1:cfg["dithergrid"]=="Large"?3:cfg["dithergrid"]=="Coarse"?4:2;
        int density=cell<=1?0:cell>=3?2:1;
        return new Backdrop{pixel=fx!="Smooth",effect=effect,intensity=intensity,cell=cell,density=density,light=cfg["ditherpaper"]=="Light",fade=On("ditherfade"),
            fadeHeight=Number("fadeheight"),fadeStrength=Number("fadestrength")};
    }
    static void Halftone(Bitmap frame){
        // Fancy 8x8 linear-light Bayer ordered dither (SwiftDL spec) for the start card.
        WallpaperFx.Apply(frame,new Backdrop{pixel=true,effect=1,intensity=1,cell=1,fade=false,light=false},
            new Rectangle(Point.Empty,frame.Size),0);
    }
    static bool HasAlpha(Bitmap b){
        if(b==null)return false;
        int sx=Math.Max(1,b.Width/24),sy=Math.Max(1,b.Height/24);
        for(int y=0;y<b.Height;y+=sy)
            for(int x=0;x<b.Width;x+=sx)
                if(b.GetPixel(x,y).A<245)return true;
        return false;
    }
    static byte[] CopyAlpha(Bitmap b){
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadOnly,b.PixelFormat);
        try{
            var alpha=new byte[b.Width*b.Height];
            int[] row=new int[b.Width];
            for(int y=0;y<b.Height;y++){
                System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(bits.Scan0,bits.Stride*y),row,0,row.Length);
                int off=y*b.Width;
                for(int x=0;x<row.Length;x++)alpha[off+x]=(byte)((row[x]>>24)&255);
            }
            return alpha;
        }finally{b.UnlockBits(bits);}
    }
    static void RestoreAlpha(Bitmap b,byte[] alpha){
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadWrite,b.PixelFormat);
        try{
            int[] row=new int[b.Width];
            for(int y=0;y<b.Height;y++){
                IntPtr ptr=IntPtr.Add(bits.Scan0,bits.Stride*y);
                System.Runtime.InteropServices.Marshal.Copy(ptr,row,0,row.Length);
                int off=y*b.Width;
                for(int x=0;x<row.Length;x++){
                    int a=alpha[off+x],c=row[x];
                    if(a==0){row[x]=0;continue;}
                    if(a==255){row[x]=unchecked((int)0xff000000)|(c&0xffffff);continue;}
                    int r=(((c>>16)&255)*a+127)/255,gr=(((c>>8)&255)*a+127)/255,bl=((c&255)*a+127)/255;
                    row[x]=(a<<24)|(r<<16)|(gr<<8)|bl;
                }
                System.Runtime.InteropServices.Marshal.Copy(row,0,ptr,row.Length);
            }
        }finally{b.UnlockBits(bits);}
    }
    void PaintPngStudio(Rectangle panel){
        Shade(panel,Mix(Rgb(0x1b1e25),signal,22),Mix(Rgb(0x0f1116),signal,9));
        using(var path=new GraphicsPath()){
            var halo=Rectangle.Inflate(panel,24,24);
            path.AddEllipse(halo);
            using(var rad=new PathGradientBrush(path)){
                rad.CenterColor=Color.FromArgb(62,signal);
                rad.SurroundColors=new[]{Color.FromArgb(0,signal)};
                g.FillRectangle(rad,panel);
            }
        }
        fillBrush.Color=Color.FromArgb(30,signal);
        for(int y=panel.Y+6;y<panel.Bottom-3;y+=10)
            for(int x=panel.X+6;x<panel.Right-3;x+=10)
                g.FillRectangle(fillBrush,x,y,1,1);
    }
    void ApplyCardFx(Bitmap frame){
        var o=CardFxConfig();
        if(!o.pixel)return;
        byte[] alpha=artHasAlpha?CopyAlpha(frame):null;
        WallpaperFx.Apply(frame,o,new Rectangle(Point.Empty,frame.Size),0);
        if(alpha!=null)RestoreAlpha(frame,alpha);
    }
    int logoCacheKey;
    bool artDarkCorner;
    static bool CornerIsDark(Bitmap frame,Rectangle panel,Rectangle pos,int step){
        int x0=Math.Max(0,(pos.Left-panel.X)/step),x1=Math.Min(frame.Width-1,(pos.Right-panel.X)/step);
        int y0=Math.Max(0,(pos.Top-panel.Y)/step),y1=Math.Min(frame.Height-1,(pos.Bottom-panel.Y)/step);
        if(x1<x0||y1<y0)return false;
        long sum=0;int count=0;
        for(int y=y0;y<=y1;y+=Math.Max(1,(y1-y0)/5))
            for(int x=x0;x<=x1;x+=Math.Max(1,(x1-x0)/7)){
                Color c=frame.GetPixel(x,y);
                sum+=299*c.R+587*c.G+114*c.B;
                count++;
            }
        return count>0&&sum/(double)(count*255000)<.40;
    }
    void PaintArt(){
        var display=ArtBounds;
        var panel=Rectangle.Inflate(display,-1,-1);
        Box(panel,Mix(ink,signal,5));
        if(HomeVisible&&!artTried)LoadArt(artSource,false);
        if(LogoOnly){
            if(artPixel==1){
                Shade(panel,Rgb(0x202329),Rgb(0x0d0e11));
                using(var logo=StripeCuts(new Rectangle(panel.X+53,panel.Y+69,80,48),4))
                using(var paint=new SolidBrush(SkyColour)){
                    var smooth=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
                    g.FillPath(paint,logo);g.SmoothingMode=smooth;
                }
            }else{
                int step=artPixel==0?2:artPixel;
                int key=SkyColour.ToArgb()^(artPixel*397);
                if(artFrame==null||logoCacheKey!=key){
                    if(artFrame!=null)artFrame.Dispose();
                    int w=(ArtInnerH+step-1)/step,h=(ArtInnerH+step-1)/step;
                    artFrame=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                    using(var painter=Graphics.FromImage(artFrame)){
                        using(var bg=new LinearGradientBrush(new Rectangle(0,0,w,h),Rgb(0x202329),Rgb(0x0d0e11),90f))
                            painter.FillRectangle(bg,0,0,w,h);
                        painter.ScaleTransform(w/(float)ArtInnerH,h/(float)ArtInnerH);
                        painter.SmoothingMode=SmoothingMode.None;
                        using(var logo=StripeCuts(new Rectangle(53,69,80,48),4))
                        using(var paint=new SolidBrush(SkyColour))
                            painter.FillPath(paint,logo);
                    }
                    if(artPixel==0)ApplyCardFx(artFrame);
                    else PixelPalette(artFrame);
                    logoCacheKey=key;
                }
                var state=g.Save();
                g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
                g.SetClip(panel,CombineMode.Intersect);
                g.DrawImage(artFrame,new Rectangle(panel.X,panel.Y,artFrame.Width*step,artFrame.Height*step),0,0,artFrame.Width,artFrame.Height,GraphicsUnit.Pixel);
                g.Restore(state);
            }
        }else if(art!=null){
            int step=Math.Max(1,artPixel),pw=ArtInnerW;
            if(artFrame==null){
                int w=(pw+step-1)/step,h=(ArtInnerH+step-1)/step;
                artFrame=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                using(var painter=Graphics.FromImage(artFrame)){
                    painter.ScaleTransform(w/(float)pw,h/(float)ArtInnerH);
                    painter.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    painter.PixelOffsetMode=PixelOffsetMode.Half;
                    using(var attr=new ImageAttributes()){
                        attr.SetWrapMode(WrapMode.TileFlipXY);
                        painter.DrawImage(art,Placement(),0,0,art.Width,art.Height,GraphicsUnit.Pixel,attr);
                    }
                }
                if(artPixel==0)ApplyCardFx(artFrame);
                else if(artPixel>1){
                    byte[] alpha=artHasAlpha?CopyAlpha(artFrame):null;
                    PixelPalette(artFrame);
                    if(alpha!=null)RestoreAlpha(artFrame,alpha);
                }
            }
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.SetClip(panel,CombineMode.Intersect);
            if(artHasAlpha)PaintPngStudio(panel);
            // Punch out the actual image layer so the dark recessed panel shows through.
            Rectangle area=artFit?Placement():new Rectangle(0,0,panel.Width,panel.Height);
            area.Offset(panel.Location);area.Intersect(panel);
            int unit=area.Width>=78&&area.Height>=44?2:1;
            var pos=new Rectangle(area.Right-20*unit-10,area.Bottom-12*unit-10,20*unit,12*unit);
            artDarkCorner=artHasAlpha||CornerIsDark(artFrame,panel,pos,step);
            var dest=new Rectangle(panel.X,panel.Y,artFrame.Width*step,artFrame.Height*step);
            using(var cuts=StripeCuts(pos,unit)){
                if(On("cardcut")&&area.Contains(pos)&&!artDarkCorner)g.SetClip(cuts,CombineMode.Exclude);
                if(artHasAlpha){
                    using(var shadow=new ImageAttributes()){
                        shadow.SetColorMatrix(new ColorMatrix(new[]{
                            new[]{0f,0f,0f,0f,0f},new[]{0f,0f,0f,0f,0f},new[]{0f,0f,0f,0f,0f},
                            new[]{0f,0f,0f,.38f,0f},new[]{0f,0f,0f,0f,1f}
                        }));
                        var off=dest;off.Offset(3,4);
                        g.DrawImage(artFrame,off,0,0,artFrame.Width,artFrame.Height,GraphicsUnit.Pixel,shadow);
                    }
                }
                g.DrawImage(artFrame,dest,0,0,artFrame.Width,artFrame.Height,GraphicsUnit.Pixel);
                if(On("cardcut")&&area.Contains(pos)&&artDarkCorner){
                    var sm=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
                    fillBrush.Color=signal;
                    g.FillPath(fillBrush,cuts);
                    g.SmoothingMode=sm;
                }
            }
            g.Restore(state);
        }else{
            Label("Choose a picture",panel,signal,dial,1);
        }
        Edge(display,Rgb(0x101114));
        Line(display.Left,display.Bottom,display.Right-1,display.Bottom,Rgb(0x46484e));
        Hot(display,StartDragArt);
        PictureTag(panel);
    }
    // A small picture icon that slides open into "New image" while the card is hovered.
    float artReveal;
    Timer revealTimer;
    bool RevealWanted {get{return HomeVisible&&!settings&&!guide&&!backgroundOpen&&!artPressed&&ArtBounds.Contains(mouse);}}
    Rectangle TagSlot(Rectangle panel,Graphics surface){
        int width=(int)Math.Ceiling(surface.MeasureString(T("New image"),small,Int32.MaxValue,tagFormat).Width);
        return new Rectangle(panel.X+6,panel.Bottom-28,Math.Min(panel.Width-12,29+width),22);
    }
    void SlideTag(){
        if(revealTimer==null){
            revealTimer=new Timer{Interval=15};
            revealTimer.Tick+=delegate{
                float goal=RevealWanted?1:0;
                artReveal+=Math.Sign(goal-artReveal)*.14f;
                if(Math.Abs(goal-artReveal)<.14f){artReveal=goal;revealTimer.Stop();}
                if(HomeVisible)Invalidate(new Rectangle(ArtBounds.X+7,ArtBounds.Bottom-29,ArtBounds.Width-14,22));
            };
        }
        if((RevealWanted?1:0)!=artReveal)revealTimer.Start();
    }
    void PictureTag(Rectangle panel){
        if(backgroundOpen||settings||guide)return;
        float t=1-(1-artReveal)*(1-artReveal)*(1-artReveal);
        var slot=TagSlot(panel,g);
        var tag=new Rectangle(slot.X,slot.Y,24+(int)Math.Round((slot.Width-24)*t),slot.Height);
        bool over=tag.Contains(mouse);
        Box(tag,Color.FromArgb(over?235:205,ink));
        Edge(tag,over?signal:Color.FromArgb(120,Rgb(0x505359)));
        Glyph("image",tag.X+4,tag.Y+3,over?signal:light);
        if(tag.Width>40){
            var state=g.Save();g.SetClip(tag,CombineMode.Intersect);
            // GDI+ text: TextRenderer loses this nested clip on the partial back buffer.
            var hint=g.TextRenderingHint;g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            fillBrush.Color=light;
            g.DrawString(T("New image"),small,fillBrush,new RectangleF(tag.X+25,tag.Y+1,slot.Width-29,tag.Height),tagFormat);
            g.TextRenderingHint=hint;
            g.Restore(state);
        }
        Hot(tag,()=>ArtMenu(new Point(tag.X,tag.Bottom+2)));
    }
    readonly StringFormat tagFormat=new StringFormat(StringFormatFlags.NoWrap){LineAlignment=StringAlignment.Center};
}
