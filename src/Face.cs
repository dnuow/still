using System;
using System.IO;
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
    readonly Color dark=Rgb(0x18191c),ink=Rgb(0x0d0e10),light=Rgb(0xeff0f3),muted=Rgb(0xbec1c6);
    static Color Rgb(int n){return Color.FromArgb(unchecked((int)0xff000000)|n);}
    string accentKey;
    Color accentValue;
    Color accent {
        get{
            string hex=On("sync")?tone:cfg["custom"];
            if(!ReferenceEquals(hex,accentKey)&&hex!=accentKey){
                accentKey=hex;
                accentValue=Rgb(Convert.ToInt32(hex.Substring(1),16));
            }
            return accentValue;
        }
    }
    static Color Mix(Color a,Color b,int n){
        return Color.FromArgb((a.R*(100-n)+b.R*n)/100,(a.G*(100-n)+b.G*n)/100,(a.B*(100-n)+b.B*n)/100);
    }
    static HashSet<string> installedFonts;
    static System.Drawing.Text.PrivateFontCollection bundledFonts;
    static Dictionary<string,FontFamily> privateFonts;
    static Font PickFont(float size,FontStyle style,bool monospace,params string[] families){
        if(installedFonts==null){
            installedFonts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            privateFonts=new Dictionary<string,FontFamily>(StringComparer.OrdinalIgnoreCase);
            try{
                using(var fc=new System.Drawing.Text.InstalledFontCollection())
                    foreach(var fam in fc.Families)installedFonts.Add(fam.Name);
            }catch(Exception){}
            try{
                string dir=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"fonts");
                if(Directory.Exists(dir)){
                    var files=Directory.GetFiles(dir,"*.ttf");
                    if(files.Length>0){
                        bundledFonts=new System.Drawing.Text.PrivateFontCollection();
                        foreach(string f in files)try{bundledFonts.AddFontFile(f);}catch(Exception){}
                        foreach(var fam in bundledFonts.Families)privateFonts[fam.Name]=fam;
                    }
                }
            }catch(Exception){}
        }
        foreach(string name in families){
            if(String.IsNullOrEmpty(name))continue;
            if(installedFonts.Contains(name))return new Font(name,size,style);
            FontFamily pf;
            if(privateFonts.TryGetValue(name,out pf))return new Font(pf,size,style);
        }
        return new Font(monospace?FontFamily.GenericMonospace:FontFamily.GenericSansSerif,size,style);
    }
    Font font=PickFont(9,FontStyle.Regular,false,"IBM Plex Sans","Segoe UI","Tahoma","Liberation Sans","Noto Sans","DejaVu Sans");
    Font small=PickFont(8,FontStyle.Regular,false,"IBM Plex Sans","Segoe UI","Tahoma","Liberation Sans","Noto Sans","DejaVu Sans");
    Font mono=PickFont(10,FontStyle.Regular,true,"Consolas","Cascadia Mono","IBM Plex Mono","Liberation Mono","DejaVu Sans Mono");
    Font brand=PickFont(10.5f,FontStyle.Italic|FontStyle.Bold,false,"Arial Black","Liberation Sans","Noto Sans","DejaVu Sans");
    readonly SolidBrush fillBrush=new SolidBrush(Color.Black);
    readonly Pen linePen=new Pen(Color.Black),glyphPen=new Pen(Color.Black,1.25f);
    static readonly PointF[] starPoints=Enumerable.Range(0,10).Select(i=>new PointF(8+(i%2==0?7:3)*(float)Math.Sin(i*Math.PI/5),8-(i%2==0?7:3)*(float)Math.Cos(i*Math.PI/5))).ToArray();
    Graphics g;
    Point mouse=new Point(-1,-1);
    long bytes;
    class Hit {public Rectangle rect;public Action click;public string tip;}
    List<Hit> hits=new List<Hit>();
    Hit Over(Point p){
        for(int i=hits.Count-1;i>=0;i--)if(hits[i].rect.Contains(p))return hits[i];
        return null;
    }
    int W{get{return ClientSize.Width;}}int H{get{return ClientSize.Height;}}
    bool Chromeless{get{return (full||frameless)&&!editing&&!gallery;}}
    int top{get{return Chromeless?0:On("compact")?66:74;}}
    int bottom{get{return Chromeless?0:On("compact")?33:40;}}
    Rectangle screen,rail;
    void Box(Rectangle r,Color c){fillBrush.Color=c;g.FillRectangle(fillBrush,r);}
    void Edge(Rectangle r,Color c){linePen.Color=c;g.DrawRectangle(linePen,r.X,r.Y,r.Width-1,r.Height-1);}
    void Line(int x,int y,int u,int v,Color c){linePen.Color=c;g.DrawLine(linePen,x,y,u,v);}
    void Label(string text,Rectangle r,Color c,Font f=null,int align=0,bool literal=false){
        if(r.Width<=0||String.IsNullOrEmpty(text))return;
        TextRenderer.DrawText(g,literal?text:T(text),f??font,r,c,TextFormatFlags.PreserveGraphicsTranslateTransform|TextFormatFlags.PreserveGraphicsClipping|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|(align==1?TextFormatFlags.HorizontalCenter:align==2?TextFormatFlags.Right:TextFormatFlags.Left));
    }
    void Shade(Rectangle r,Color a,Color b){
        if(r.Width<=0||r.Height<=0)return;
        using(var brush=new LinearGradientBrush(r,a,b,90f))g.FillRectangle(brush,r);
    }
    void Plate(Rectangle r,bool key=false){
        var tint=On("tint")?accent:Rgb(0xbabec5);
        if(!key){
            Shade(r,Mix(ink,tint,23),Mix(ink,tint,13));
            Line(r.X,r.Y,r.Right-1,r.Y,Mix(ink,tint,41));
            Line(r.X,r.Bottom-1,r.Right-1,r.Bottom-1,ink);
            return;
        }
        int mid=r.Height*4/9;
        Shade(new Rectangle(r.X,r.Y,r.Width,mid+1),Mix(ink,tint,58),Mix(ink,tint,40));
        Shade(new Rectangle(r.X,r.Y+mid,r.Width,r.Height-mid),Mix(ink,tint,32),Mix(ink,tint,23));
        Line(r.X+1,r.Y+1,r.Right-2,r.Y+1,Mix(ink,tint,78));
        Line(r.X+1,r.Y+2,r.X+1,r.Bottom-3,Mix(ink,tint,43));
        Line(r.X+1,r.Bottom-2,r.Right-2,r.Bottom-2,Rgb(0x191a1d));
    }
    void Well(Rectangle r){Shade(r,Rgb(0x0b0c0d),Rgb(0x1b1d21));Edge(r,Rgb(0x08090a));Line(r.Left,r.Bottom,r.Right-1,r.Bottom,Rgb(0x505255));}
    void Hot(Rectangle r,Action action,string tip=""){hits.Add(new Hit{rect=r,click=action,tip=tip});}
    void Button(Rectangle r,string text,Action action,bool on=false,string tip="",string icon=""){
        text=T(text);
        bool over=r.Contains(mouse)&&action!=null;
        bool pressed=over&&(MouseButtons&MouseButtons.Left)!=0;
        DrawKeyFace(r,text,on,icon,over,pressed,action!=null);
        if(action!=null)Hot(r,action,tip);
    }
    void DrawKeyFace(Rectangle r,string text,bool on,string icon,bool over,bool pressed,bool enabled){
        if(on||pressed){
            Shade(r,Mix(ink,accent,8),Mix(ink,accent,23));
            Line(r.Left+r.Width/4,r.Bottom-3,r.Right-1-r.Width/4,r.Bottom-3,signal);
        }else{
            Plate(r,true);
            if(over)Box(Rectangle.Inflate(r,-1,-1),Color.FromArgb(48,icon=="exit"?Color.IndianRed:accent));
        }
        Edge(r,over?accent:Rgb(0x08090b));
        Color c=!enabled?Rgb(0x989ba1):on?signal:light;
        int shift=0;
        if(icon.Length>0){
            int tw=text.Length==0?0:TextRenderer.MeasureText(g,text,font,new Size(512,40),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width;
            int pad=tw==0?0:5;
            int left=Math.Max(4,(r.Width-16-pad-tw)/2);
            Glyph(icon,r.X+left,r.Y+(r.Height-16)/2,c);
            if(tw>0)shift=left+16+pad;
        }
        if(text.Length>0)Label(text,new Rectangle(r.X+shift,r.Y+(pressed?1:0),r.Width-shift-2,r.Height),c,null,shift==0?1:0);
    }
    void Glyph(string name,int x,int y,Color c){
        var state=g.Save();g.TranslateTransform(x,y);g.SmoothingMode=SmoothingMode.AntiAlias;
        // Keep navigation marks independent of theme tint and subpixel font rendering.
        switch(name){
            case "up":case "down":case "forward":case "prev":case "next":
            case "left":case "right":case "rotateL":case "rotate":
                c=c==Rgb(0x989ba1)?Rgb(0x929292):Rgb(0xeaeaea);
                break;
        }
        var p=glyphPen;p.Color=c;
        switch(name){
            case "up":case "down":case "forward":
                if(name=="down"){g.TranslateTransform(0,16);g.ScaleTransform(1,-1);}
                if(name=="forward"){g.TranslateTransform(16,0);g.RotateTransform(90);}
                g.DrawLine(p,8,3,8,13);
                g.DrawLine(p,4,7,8,3);
                g.DrawLine(p,8,3,12,7);
                break;
            case "clock":g.DrawEllipse(p,1,1,14,14);g.DrawLines(p,new[]{new Point(8,4),new Point(8,8),new Point(12,10)});break;
            case "prev":case "next":if(name=="next"){g.TranslateTransform(16,0);g.ScaleTransform(-1,1);}g.DrawLines(p,new[]{new Point(11,2),new Point(5,8),new Point(11,14)});break;
            case "search":g.DrawEllipse(p,2,2,9,9);g.DrawLine(p,10,10,15,15);break;
            case "play":g.DrawPolygon(p,new[]{new Point(4,2),new Point(14,8),new Point(4,14)});break;
            case "pause":g.DrawRectangle(p,3,3,3,10);g.DrawRectangle(p,10,3,3,10);break;
            case "open":g.DrawLines(p,new[]{new Point(1,13),new Point(1,3),new Point(6,3),new Point(8,5),new Point(13,5),new Point(13,7)});g.DrawPolygon(p,new[]{new Point(1,13),new Point(4,7),new Point(15,7),new Point(12,13)});break;
            case "grid":for(int i=0;i<4;i++)g.DrawRectangle(p,2+7*(i%2),2+7*(i/2),5,5);break;
            case "film":g.DrawRectangle(p,1,3,14,10);g.DrawLine(p,5,3,5,13);g.DrawLine(p,11,3,11,13);break;
            case "left":case "right":if(name=="right"){g.TranslateTransform(16,0);g.ScaleTransform(-1,1);}g.DrawLine(p,3,3,3,13);g.DrawPolygon(p,new[]{new Point(12,3),new Point(5,8),new Point(12,13)});break;
            case "crop":g.DrawLines(p,new[]{new Point(4,1),new Point(4,12),new Point(15,12)});g.DrawLines(p,new[]{new Point(1,4),new Point(12,4),new Point(12,15)});break;
            case "image":g.DrawRectangle(p,1,2,14,12);g.DrawLines(p,new[]{new Point(2,13),new Point(6,8),new Point(9,11),new Point(11,9),new Point(14,12)});g.DrawEllipse(p,10,4,2,2);break;
            case "pixel":g.SmoothingMode=SmoothingMode.None;fillBrush.Color=c;for(int i=0;i<16;i++)if((i%4+i/4)%2==0)g.FillRectangle(fillBrush,2+3*(i%4),2+3*(i/4),3,3);break;
            case "desk":g.DrawRectangle(p,1,2,14,10);g.DrawLine(p,8,12,8,15);g.DrawLine(p,4,15,12,15);break;
            case "full":for(int i=0;i<4;i++){g.DrawLines(p,new[]{new Point(2,6),new Point(2,2),new Point(6,2)});g.TranslateTransform(16,0);g.RotateTransform(90);}break;
            case "copy":g.DrawRectangle(p,5,5,9,10);g.DrawLines(p,new[]{new Point(3,11),new Point(2,11),new Point(2,2),new Point(11,2),new Point(11,3)});break;
            case "settings":g.DrawLine(p,1,5,15,5);g.DrawLine(p,1,11,15,11);g.DrawRectangle(p,4,3,2,4);g.DrawRectangle(p,10,9,2,4);break;
            case "rotateL":case "rotate":if(name=="rotateL"){g.TranslateTransform(16,0);g.ScaleTransform(-1,1);}g.DrawArc(p,2,2,12,12,30,289);g.DrawLines(p,new[]{new Point(9,5),new Point(14,5),new Point(14,0)});break;
            case "star":g.DrawPolygon(p,starPoints);break;
            case "exit":g.DrawLine(p,3,3,13,13);g.DrawLine(p,13,3,3,13);break;
            case "max":g.DrawRectangle(p,3,3,10,10);g.DrawLine(p,3,5,13,5);break;
            case "min":g.DrawLine(p,3,11,13,11);break;
        }
        g.Restore(state);
    }
    void Stripes(int x,int y,int k){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        fillBrush.Color=signal;
        for(int i=0;i<3;i++){
            int a=x+6*k*i;
            g.FillPolygon(fillBrush,new[]{new Point(a,y+12*k),new Point(a+5*k,y),new Point(a+8*k,y),new Point(a+3*k,y+12*k)});
        }
        g.SmoothingMode=SmoothingMode.Default;
    }
    void TitleBar(){
        Shade(new Rectangle(0,0,W,32),Rgb(0x303238),Rgb(0x17181b));
        Line(0,0,W,0,Rgb(0x51545a));Stripes(12,9,1);
        Label("STILL",new Rectangle(37,0,62,32),light,brand);
        string mode=settings?"SETTINGS":gallery?"GALLERY":editing?(wallMode?(wallTarget==1?"LOCK":"WALLPAPER"):"EDITOR"):reference!=null?"COMPARE":photo!=null?"VIEWER":"";
        if(mode.Length>0){
            Line(99,8,99,24,ink);Line(100,8,100,24,Rgb(0x494b50));
            Pilot(112,13,true);Label(mode,new Rectangle(129,0,74,32),signal,micro);
        }
        if(TopMost){
            var pin=new Rectangle(W-196,6,36,20);
            Well(pin);Label("PIN",pin,signal,micro,1);
            Hot(pin,TogglePin,"Always on top   T");
        }
        string path=gallery?folder:photo==null||String.IsNullOrEmpty(file)?"":pasted?"Clipboard":Path.GetDirectoryName(file);
        if(!String.IsNullOrEmpty(path)){
            string leaf=Path.GetFileName(path);
            Seam(206,10,12);
            Label(leaf==""?path:leaf,new Rectangle(222,0,W-403,32),muted,literal:Path.IsPathRooted(path));
        }
        Button(new Rectangle(W-154,4,32,24),"",Options,settings,"Customise   F2","settings");
        Button(new Rectangle(W-110,3,32,26),"",()=>WindowState=FormWindowState.Minimized,false,"Minimise","min");
        Button(new Rectangle(W-76,3,32,26),"",Maximise,false,"Maximise","max");
        Button(new Rectangle(W-42,3,36,26),"",Close,false,"Close","exit");
    }
    int barY;
    int Key(int x,int width,string label,Action click,string glyph="",string tip="",bool selected=false){
        Button(new Rectangle(x,barY,width,27),label,click,selected,tip,glyph);return x+width+3;
    }
    void Bars(){
        TitleBar();
        Plate(new Rectangle(0,32,W,top-32));barY=32+(top-59)/2;
        int x=10,y=W-10;
        foreach(string tool in order[0]){
            if(hiddenTools.Contains(tool))continue;
            switch(tool){
            case "Open":x=Key(x,68,"Open",()=>Pick(false),"open","Open pictures   Ctrl+O");break;
            case "Gallery":x=Key(x,W>=950?84:32,W>=950?"Gallery":"",ShowFolder,"grid","Browse folder   Tab");break;
            case "Strip":x=Key(x,W<950?32:63,W<950?"":"Strip",ToggleStrip,"film","Thumbnail strip   G",ShowStrip);break;
            case "Previous":x=Key(x,33,"",names.Length>1?(Action)(()=>Next(-1)):null,"left","Previous");break;
            case "Next":x=Key(x,33,"",names.Length>1?(Action)(()=>Next(1)):null,"right","Next");break;
            }
        }
        foreach(string tool in order[1]){
            if(hiddenTools.Contains(tool))continue;
            switch(tool){
            case "Full":Key(y-=36,36,"",Fullscreen,"full","Full screen   F11");break;
            case "Wall":if(On("wall"))Key(y-=W<950?45:102,W<950?34:89,W<950?"":"Wallpaper",()=>Editor(true),"desk","Wallpaper   W");break;
            case "Edit":if(On("crop"))Key(y-=72,69,"Edit",()=>Editor(false),"crop","Crop, resize and adjust   C");break;
            case "Rotate":if(On("rotate"))Key(y-=36,33,"",()=>Rotate(false),"rotate","Rotate right   R");break;
            case "Compare":if(On("compare"))Key(y-=41,38,"A/B",Compare,"","Compare   A",reference!=null);break;
            }
        }
        var slot=new Rectangle(x+7,barY-1,y-x-16,29);Well(slot);
        int countWidth=names.Length<1000?94:114;
        var countBox=new Rectangle(slot.Right-countWidth,slot.Y,countWidth,slot.Height);
        Display(countBox);
        if(!pasted)Hot(slot,Reveal,file+T("   ·   Show in Explorer"));
        Label(Path.GetFileName(file),new Rectangle(slot.X+10,barY,slot.Width-countWidth-16,27),light);
        DisplayText(countBox,(current+1).ToString("000")+" / "+names.Length.ToString("000"),dial);
        Plate(new Rectangle(0,H-bottom,W,bottom));barY=H-(bottom+27)/2;
        x=10;
        foreach(string tool in order[2]){
            if(hiddenTools.Contains(tool))continue;
            if(tool=="Folder"&&On("folder"))x=Key(x,W<950?34:72,W<950?"":"Folder",Reveal,"open","Show in Explorer");
            if(tool=="Copy"&&On("copy"))x=Key(x,W<950?34:63,W<950?"":"Copy",CopyPhoto,"copy","Copy image   Ctrl+C");
            if(tool=="Star")x=Key(x,32,"",Favourite,"star","Favourite   F",favourites.Contains(file));
        }
        y=W-381;
        int infoEnd=y-14;
        if(gif!=null){
            int u=y-182;
            infoEnd=u-4;
            u=Key(u,27,"",()=>JogGif(-1),"prev","Previous frame   ,");
            u=Key(u,31,"",ToggleGif,gifPaused?"play":"pause",gifEnded?"Replay   P":"Play / pause   P");
            var counter=new Rectangle(u,barY,75,27);
            Display(counter);
            DisplayText(counter,(gif.Index+1)+" / "+gif.Count,micro);
            Hot(counter,ToggleGif,"GIF   ·   "+gif.Delay+T(" ms   ·   Space to play or pause"));
            Key(counter.Right+3,27,"",()=>JogGif(1),"next","Next frame   .");
        }else if(y-x>=272){
            string type=pasted?"CLIP":Path.GetExtension(file).TrimStart('.').ToUpperInvariant();
            var badge=new Rectangle(y-72,barY+3,53,21);
            Well(badge);Label(type,badge,signal,micro,1);
            infoEnd=badge.X-4;
        }
        if(infoEnd-x>96){
            string size=bytes==0||infoEnd-x<166?"":bytes<1048576?"   "+Math.Ceiling(bytes/1024d)+" KB":"   "+(bytes/1048576d).ToString("0.0")+" MB";
            var infoRect=new Rectangle(x+10,barY,infoEnd-x-10,27);
            Label(native.Width+" × "+native.Height+size,infoRect,showInfo?signal:muted,mono);
            Hot(infoRect,()=>{showInfo=!showInfo;Invalidate();},"Image info   O");
        }
        Seam(y-10,barY+4,19);
        x=y;
        x=Key(x,89,cfg["mat"],()=>Cycle("mat"),"","Surround   B");
        Seam(x+3,barY+4,19);
        x=Key(x+9,33,"−",()=>Zoom(.8,Center));
        var zoomBox=new Rectangle(x,barY,67,27);Display(zoomBox);
        DisplayText(zoomBox,(scale*100).ToString("0.#")+"%",dial);
        Hot(zoomBox,()=>{if(fit)Zoom(1/scale,Center);else Fit();},"Toggle fit and actual size");
        x=Key(x+70,33,"+",()=>Zoom(1.25,Center));
        x=Key(x,43,"1:1",()=>Zoom(1/scale,Center),"","Actual pixels   1",!fit&&scale==1);
        x=Key(x,41,"Fit",Fit,"","Fit   0",fit);
        Key(x,39,"",Play,sliding?"pause":"play",gif==null?"Slideshow   Space":"Slideshow   Shift+Space",sliding);
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
#if LINUX
        if(g!=null)return; // Mono can synchronously repaint during a layout change.
#endif
        if(W<=0||H<=0)return;
        var clip=e.ClipRectangle;
        if(HomeVisible&&!DoubleBuffered&&clip.Width>0&&clip.Height>0){
            // Present each dirty region in one copy. Do not retain a desktop-sized buffer.
            using(var pool=new BufferedGraphicsContext())
            using(var surface=pool.Allocate(e.Graphics,clip)){
                surface.Graphics.SetClip(clip);
                RenderStill(surface.Graphics);
                surface.Render(e.Graphics);
            }
        }else RenderStill(e.Graphics);
    }
    // Draw the first picture before creating the Direct2D device.
    // Subsequent paints (including playback and zoom) can use the GPU.
    bool paintedPicture;
    bool UseGpu{
        get{
            return paintedPicture&&!liveResize&&gpuView!=null&&gpuView.Active&&On("gpu")&&photo!=null&&!gallery&&!editing&&!settings&&!guide&&!backgroundOpen
                &&reference==null&&!showInfo&&!inspect&&notice.Length==0&&!(scale>=8&&On("sharp"));
        }
    }
    void PaintGpu(GpuCanvas gpu){
        if(photo==null||!UseGpu)return;
        Color bg=SurroundColour;
        Bitmap useGlow=null;
        if(cfg["mat"]=="Image glow"&&!picture.Contains(screen)){
            if(glow==null)glow=Raster(photo,12);
            useGlow=glow;
        }
        if(!gpu.RenderPhoto(photo,photoVer,picture,screen,bg,useGlow,Number("glow"),scale>=1&&On("sharp"))){
            gpu.Visible=false;
            Invalidate(screen);
        }
    }
    Padding WindowRim{get{return !full&&WindowState==FormWindowState.Normal?new Padding(2,1,2,1):Padding.Empty;}}
    void DrawRim(){
        var rim=WindowRim;
        if(rim==Padding.Empty)return;
        var color=Rgb(0x51545a);
        Box(new Rectangle(0,0,W,rim.Top),color);
        Box(new Rectangle(0,0,rim.Left,H),color);
        Box(new Rectangle(W-rim.Right,0,rim.Right,H),color);
        Box(new Rectangle(0,H-rim.Bottom,W,rim.Bottom),color);
    }
    void RenderStill(Graphics canvas){
        g=canvas;hits.Clear();
        if(backgroundOpen){
            if(gpuView!=null&&gpuView.Visible)gpuView.Visible=false;
            DrawBackdropPanel();
            DrawRim();
            g=null;return;
        }
        // The start page paints the full surface. Keep its hover redraws clipped.
        if(gallery||photo!=null||openingArgs||busy)g.Clear(dark);
        bool gpuOn=UseGpu;
        if(!gpuOn&&gpuView!=null&&gpuView.Visible)gpuView.Visible=false;
        if(gallery)GridView();
        else if(photo==null){if(openingArgs||busy)TitleBar();else Welcome();}
        else if(editing)PaintEdit();
        else{
            Arrange();
            if(gpuOn){
                if(gpuView.Bounds!=screen)gpuView.Bounds=screen;
                if(!gpuView.Visible)gpuView.Visible=true;
                PaintGpu(gpuView);
            }else{DrawPhoto();paintedPicture=true;}
            if(!full&&!frameless){Bars();if(ShowStrip)Strip();}
        }
        if(settings)DrawOptions();
        if(guide)Guide();
        if(notice.Length>0&&!settings&&!guide){
            int w=Math.Min(W-36,TextRenderer.MeasureText(notice,font).Width+26);
            var msg=new Rectangle((W-w)/2,H-88,w,33);Well(msg);Box(new Rectangle(msg.X+2,msg.Y+2,3,msg.Height-4),signal);Label(notice,Rectangle.Inflate(msg,-8,0),light,font,1);
        }
        DrawRim();
        g=null;
    }

}
