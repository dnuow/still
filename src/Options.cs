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
    List<string> favourites=new List<string>(),recent=new List<string>();
    Dictionary<string,string> cfg=new Dictionary<string,string>(),snapshot;
    string[] labels={
        "Appearance","language|Language|English|Português (Brasil)|日本語","sync|Auto accent|On|Off","syncsrc|Sync source|Desktop|App background","custom|Custom accent|#A2CBEE","font|Interface font|IBM Plex Sans|Tahoma|Segoe UI|Arial|Consolas|D-DIN|Zen Kaku Gothic New|Yu Gothic UI","tint|Tint grey controls|Off|On","compact|Compact controls|Off|On","mat|Surround|Image glow|Graphite|Black","glow|Glow strength|35|45|55|65|75|15|25","sharp|Sharp pixel zoom|Off|On","shrink|Small pictures|Fit|Actual size",
        "Browsing","eco|Lightweight previews|On|Off","strip|Filmstrip|Top|Bottom|Off","rail|Filmstrip size|99|128|78","tiles|Gallery size|176","thumbq|Gallery quality|Sharp|Full|Fast","wheel|Wheel action|Zoom|Browse","step|Zoom step %|20|25|30|5|10|15","dblclick|Double-click|Zoom 100%|Fullscreen|Off","esc|Esc behaviour|Back|Close","loop|Loop at end|On|Off","history|Remember recent|Off|On",
        "Start","cardfx|Card effect|Dither|ASCII|Halftone|Scanlines|Smooth","ditherint|Effect intensity|Medium|Subtle|Strong","dithergrid|Dither grid|Fine|Normal|Large|Coarse","ditherpaper|Dither paper|Dark|Light","ditherfade|Fade bottom|Off|On","fadeheight|Fade height|100","fadestrength|Fade strength|100","cardcut|Card slashes|On|Off","cardshape|Card aspect|Auto|Square|Wide","bgtint|Start backdrop|Accent|Neutral|Deep",
        "Buttons","rotate|Rotate|On|Off","wall|Wallpaper|On|Off","crop|Edit|On|Off","compare|A/B|On|Off","folder|Show in folder|On|Off","copy|Copy|On|Off",
        "System","gpu|GPU acceleration|On|Off","delay|Slide interval (s)|4|6|8|12|20|1|2|3","jpeg|JPEG quality|95|98|100|75|85|90","single|Single window|Off|On"
    };
    bool On(string k){return cfg[k]=="On";}
    int Number(string k){return Int32.Parse(cfg[k]);}
    static bool ValidHex(string s){return s.Length==7&&s[0]=='#'&&s.Skip(1).All(Uri.IsHexDigit);}
    string[] Read(string name){
        try{return store.ReadLines(name);}catch(Exception){return new string[0];}
    }
    void Store(string name,IEnumerable<string> lines){
        try{store.WriteLines(name,lines);}
        catch(Exception){Say(T("Couldn't save ")+name);}
    }
    void ReadConfig(){
        Defaults();
        foreach(string s in Read("still.ini")){
            var p=s.Split('=');if(p.Length!=2||!cfg.ContainsKey(p[0]))continue;
            var a=Choices(p[0]);int n;
            if(IsFadeValue(p[0])?ValidFade(p[0],p[1]):p[0]=="custom"?ValidHex(p[1]):p[0]=="tiles"?Int32.TryParse(p[1],out n)&&n>=112&&n<=304:(a.Contains(p[1])||p[0]=="mat"&&ValidHex(p[1])))cfg[p[0]]=p[1];
        }
        if(!store.Exists("still.ini")){
            var old=Read("view.ini");
            if(old.Contains("wheel=browse"))cfg["wheel"]="Browse";
            if(old.Contains("sync=off"))cfg["sync"]="Off";
            if(old.Contains("strip=bottom"))cfg["strip"]="Bottom";
            if(old.Contains("strip=off"))cfg["strip"]="Off";
            if(old.Contains("mat=1"))cfg["mat"]="Graphite";if(old.Contains("mat=2"))cfg["mat"]="Black";
        }
        favourites=Read("favourites").ToList();recent=Read("recent").ToList();Apply();
    }
    void Defaults(){foreach(var s in labels){var a=s.Split('|');if(a.Length>2)cfg[a[0]]=a[2];}}
    void SaveConfig(){if(!settings)Store("still.ini",cfg.Select(p=>p.Key+"="+p.Value));}
    string[] Choices(string name){return labels.First(x=>x.StartsWith(name+"|")).Split('|').Skip(2).ToArray();}
    string lastThumbQ,appliedFont;
    void Apply(){
        ApplyLanguage();
        if(font==null||appliedFont!=cfg["font"]){
            if(font!=null)font.Dispose();
            if(small!=null)small.Dispose();
            appliedFont=cfg["font"];
            font=PickFont(9,FontStyle.Regular,false,appliedFont,"IBM Plex Sans","Segoe UI","Liberation Sans","Noto Sans","DejaVu Sans");
            small=PickFont(8,FontStyle.Regular,false,appliedFont,"IBM Plex Sans","Segoe UI","Liberation Sans","Noto Sans","DejaVu Sans");
        }
        railFirst=-1;
        slide.Interval=Number("delay")*1000;
        if(lastThumbQ!=cfg["thumbq"]){lastThumbQ=cfg["thumbq"];ClearThumbs();tileVersion++;}
        RedrawArt();Invalidate();
    }
    Color SurroundColour{
        get{
            string mat=cfg["mat"];
            return ValidHex(mat)?Rgb(Convert.ToInt32(mat.Substring(1),16)):mat=="Graphite"?Rgb(0x27282c):Color.Black;
        }
    }
    void Cycle(string k){
        if(k=="custom"){
            var picked=PickColour(accent.ToArgb()&0xffffff);
            if(!picked.HasValue)return;
            cfg["custom"]="#"+picked.Value.ToString("X6");cfg["sync"]="Off";Palette();
        }else if(k=="tiles")ResizeTiles(Number("tiles")>=304?-192:32);
        else{
            var a=Choices(k);cfg[k]=a[(Array.IndexOf(a,cfg[k])+1)%a.Length];
            if(k=="sync"||k=="syncsrc")Palette();
        }
        Apply();SaveConfig();UpdateIcon();
    }
    bool clearRecentPending;
    int tab;
    void Options(){
        if(settings){EndOptions(true);return;}
        clearRecentPending=false;DoubleBuffered=true;StopSlide();BeginPreferences();snapshot=new Dictionary<string,string>(cfg);settings=true;Invalidate();
    }
    void EndOptions(bool keep){
        backDrag=null;Capture=false;
        about=false;supportInfo=null;
        if(keep&&clearRecentPending){recent.Clear();Store("recent",recent);}
        clearRecentPending=false;
        if(!keep)cfg=snapshot;
        settings=false;FinishPreferences(keep);ReleaseStartBuffer();Apply();if(keep){SaveConfig();if(!test&&On("single"))StartPipeServer();}UpdateIcon();Palette();
    }
    ContextMenuStrip ChoiceMenu(){
        return new ContextMenuStrip{ShowImageMargin=false,Font=font,Renderer=new MenuPaint{accent=signal}};
    }
    void StyleChoice(ToolStripMenuItem item,bool selected){
        item.ForeColor=selected?accent:light;
        item.Padding=new Padding(12,5,18,5);
        item.ShortcutKeyDisplayString=selected?"●":"";
    }
    void FitChoices(ContextMenuStrip menu,int width){
        int target=Math.Max(width,menu.GetPreferredSize(Size.Empty).Width);
        menu.MinimumSize=new Size(target,0);
        menu.MaximumSize=new Size(target,0);
        foreach(ToolStripItem item in menu.Items){
            item.AutoSize=false;
            item.Size=new Size(target,item.Height);
        }
    }
    void ChooseSetting(string key,Rectangle bounds){
        string[] values=key=="tiles"?new[]{"112","144","176","208","240","272","304"}:Choices(key);
        if(key=="mat")values=values.Concat(new[]{"Custom…"}).ToArray();
        if(values.Length<=2){Cycle(key);return;}
        var menu=ChoiceMenu();
        foreach(string val in values){
            string choice=val;
            var item=new ToolStripMenuItem(T(choice));
            StyleChoice(item,choice==cfg[key]||(key=="mat"&&choice=="Custom…"&&ValidHex(cfg[key])));
            item.Click+=delegate{
                if(key=="mat"&&choice=="Custom…"){
                    var picked=PickColour(SurroundColour.ToArgb()&0xffffff);
                    if(picked.HasValue){cfg[key]="#"+picked.Value.ToString("X6");Invalidate();}
                }
                else if(key=="tiles")ResizeTiles(Int32.Parse(choice)-Number(key));
                else{cfg[key]=choice;Apply();}
            };
            menu.Items.Add(item);
        }
        FitChoices(menu,bounds.Width);
        menu.Closed+=delegate{if(!IsDisposed)BeginInvoke(new Action(menu.Dispose));};
        menu.Show(this,new Point(bounds.X,bounds.Bottom));
    }
    static readonly Dictionary<string,string> tips=new Dictionary<string,string>{
        {"language","Choose the interface language."},
        {"sync","Automatically derive the accent colour from your wallpaper or start background."},
        {"syncsrc","Choose whether Auto accent samples your Windows desktop wallpaper or Still's start background."},
        {"custom","Pick a fixed accent colour when Auto accent is turned off."},
        {"font","Typeface used for labels, menus, and buttons across Still."},
        {"tint","Subtly tint the graphite plates and button surfaces with the active accent colour."},
        {"compact","Use slimmer top and bottom toolbars in the viewer for more image space."},
        {"mat","Choose Image glow, Graphite, Black or a custom surround colour."},
        {"glow","Brightness of the blurred Image glow backdrop around smaller pictures."},
        {"sharp","Use crisp nearest-neighbour pixels when zoomed in past 100%, with a pixel grid at 800%+."},
        {"shrink","Scale small pictures up to fill the window (Fit) or keep them at 1:1 (Actual size)."},
        {"gpu","Hardware-accelerate viewer panning, zooming, and animations with Direct2D."},
        {"eco","Decode large photos at screen-fit size first for faster browsing and lower RAM."},
        {"strip","Show a thumbnail filmstrip along the top or bottom of the viewer, or hide it."},
        {"rail","Width of each thumbnail in the viewer filmstrip."},
        {"tiles","Target width of each thumbnail card in the folder gallery."},
        {"thumbq","Sharp fits each tile. Full samples the original and caches a 2× preview. Fast caps the longest side at 144 px."},
        {"wheel","Use the mouse wheel in the viewer to zoom in/out or step between pictures."},
        {"step","Percentage change for each mouse-wheel zoom notch."},
        {"dblclick","Action when double-clicking a photo: toggle 100% zoom, toggle fullscreen, or do nothing."},
        {"esc","Pressing Esc in the viewer either steps back to gallery/start or closes Still immediately."},
        {"loop","Wrap around from the last image in a folder back to the first (and vice versa)."},
        {"history","Keep a list of recently opened pictures accessible from the start screen and Ctrl+H."},
        {"cardfx","Visual filter applied to the start-screen preview card."},
        {"ditherint","Strength of the selected start-card effect."},
        {"dithergrid","Dot/pixel cell size used by the start-card dither filter."},
        {"ditherpaper","Dark or light base tone for start-card dithering and ASCII shading."},
        {"fadeheight","How far the fade extends up from the bottom. Click the percentage to reset."},
        {"fadestrength","How much of the paper tone shows at the bottom. Click the percentage to reset."},
        {"ditherfade","Softly fade the bottom edge of the start-card effect into the paper tone."},
        {"cardcut","Show the subtle three-stripe cutout mark in the corner of the start card."},
        {"cardshape","Resize the start card to match the picture's aspect ratio (Auto), Square, or Wide."},
        {"bgtint","Tint style for the plain start backdrop when no background image is set."},
        {"rotate","Show the Rotate button on the viewer toolbar."},
        {"wall","Show the Wallpaper button on the viewer toolbar."},
        {"crop","Show the Edit / Crop button on the viewer toolbar."},
        {"compare","Show the A/B Split Compare button on the viewer toolbar."},
        {"folder","Show the Explorer Folder button on the viewer bottom bar."},
        {"copy","Show the Copy Image button on the viewer bottom bar."},
        {"delay","Seconds between images during a slideshow (Space)."},
        {"jpeg","Compression quality (75-100) used when saving JPEG copies and batch exports."},
        {"single","Reuse the already-open Still window when launching new images from Explorer."}
    };
    static string SettingTip(string key){
        string s;return tips.TryGetValue(key,out s)?s:"";
    }
    void TogglePair(int x,int y,bool value,Action<bool> change){
        Button(new Rectangle(x,y,51,27),"Off",()=>change(false),!value);
        Button(new Rectangle(x+53,y,51,27),"On",()=>change(true),value);
    }
    void SystemRow(int x,int y,string title,bool value,Action<bool> change){
        Label(title,new Rectangle(x,y,215,27),light);
        TogglePair(x+218,y,value,change);
    }
    static bool IsFadeValue(string key){return key=="fadeheight"||key=="fadestrength";}
    static bool ValidFade(string key,string value){
        int n;
        return int.TryParse(value,out n)&&n>=(key=="fadeheight"?1:0)&&n<=100;
    }
    void FadeSlider(string key,Rectangle r){
        int min=key=="fadeheight"?1:0,value=Number(key);
        int left=r.X+5,length=r.Width-68,y=r.Y+13;
        int knob=left+(int)Math.Round((value-min)*length/(100.0-min));
        Well(new Rectangle(left-3,y-3,length+6,7));
        Box(new Rectangle(left,y-1,knob-left,3),signal);
        var handle=new Rectangle(knob-5,y-9,11,19);
        Shade(handle,Rgb(0x777b82),Rgb(0x33353a));Edge(handle,ink);
        Line(knob,y-4,knob,y+4,signal);
        Action<int> set=n=>{
            if(n==Number(key))return;
            cfg[key]=n.ToString();RedrawArt();Invalidate();
        };
        Hot(new Rectangle(r.X,r.Y,r.Width-55,27),()=>{
            backDrag=p=>set(min+(int)Math.Round((100-min)*Limit(p.X-left,0,length)/(double)length));
            Capture=true;backDrag(mouse);
        });
        Button(new Rectangle(r.Right-52,r.Y,52,27),value+"%",()=>set(100),false,"Reset");
    }
    void DrawOptions(){
        hits.Clear();int x=W-352;
        Box(new Rectangle(0,32,x,H-32),Color.FromArgb(132,0,0,0));
        Hot(new Rectangle(0,32,x,H-32),()=>EndOptions(true));
        for(int i=10;i>0;i-=2)Box(new Rectangle(x-i,32,i,H-32),Color.FromArgb(18,0,0,0));
        Button(new Rectangle(W-154,4,32,24),"",()=>EndOptions(true),true,"Save and close","settings");
        Button(new Rectangle(W-110,3,32,26),"",()=>WindowState=FormWindowState.Minimized,false,"Minimise","min");
        Button(new Rectangle(W-76,3,32,26),"",Maximise,false,"Maximise","max");
        Button(new Rectangle(W-42,3,36,26),"",Close,false,"Close","exit");
        var frame=new Rectangle(x,32,352,H-32);
        Box(frame,Rgb(0x232528));Edge(frame,ink);
        Plate(new Rectangle(x,33,352,40));Label("Customise",new Rectangle(x+15,33,204,40),light,heading);
        if(about){DrawSupport(x+15);return;}
        int changed=cfg.Count(pair=>snapshot[pair.Key]!=pair.Value);
        if(autoCheck!=oldAuto)changed++;
        if(autoInstall!=oldInstall)changed++;
        if(scaled!=oldScale)changed++;
        if(smart!=oldSmart)changed++;
        if(!hiddenTools.SetEquals(oldHidden))changed++;
        if(!order.SelectMany(row=>row).SequenceEqual(oldOrder.SelectMany(row=>row)))changed++;
        if(bindings.Count!=oldBindings.Count||bindings.Except(oldBindings).Any())changed++;
        if(back!=oldBackdrop)changed++;
        Label(changed==0?"LIVE PREVIEW":changed+T(" CHANGED"),new Rectangle(x+205,33,129,40),signal,micro,2);
        string[] tabs={"Appearance","Browsing","Start","Buttons",Local("Keys & mouse","Teclas e mouse","キーとマウス"),Local("System","Sistema","システム")};
        for(int i=0;i<tabs.Length;i++){
            int j=i;
            Button(new Rectangle(x+12+i%3*110,80+i/3*31,107,27),tabs[i],()=>{tab=j;Invalidate();},tab==i);
        }
        int section=-1,y=148,step=Math.Min(38,(H-196)/(tab<2?12:tab==2&&On("ditherfade")?11:10));
        if(tab==3)DrawTools(x+15,y);
        if(tab==4)DrawShortcuts(x+15,y);
        string hoverTitle=null,hoverTip=null;
        int hoverY=0;
        foreach(var line in labels){
            var a=line.Split('|');if(a.Length==1){section++;continue;}
            if(tab==3||tab==4||section!=(tab==5?4:tab))continue;
            string k=a[0];string v=cfg[k];
            if(IsFadeValue(k)&&!On("ditherfade"))continue;
#if LINUX
            if(k=="gpu")continue;
#endif
            if(snapshot[k]!=v)Box(new Rectangle(x+6,y+5,3,17),signal);
            if(y>148&&step>=30)Rule(x+15,y-(step-27)/2-1,322);
            int lw=Math.Min(122,TextRenderer.MeasureText(g,T(a[1]),font,new Size(124,27),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine).Width);
            Label(a[1],new Rectangle(x+15,y,lw+2,27),light);
            string tip=T(SettingTip(k));
            if(tip.Length>0){
                var info=new Rectangle(x+15+lw+6,y+6,15,15);
                bool overInfo=info.Contains(mouse);
                var sm=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
                fillBrush.Color=overInfo?Mix(ink,signal,24):Rgb(0x17191d);
                g.FillEllipse(fillBrush,info);
                linePen.Color=overInfo?signal:Rgb(0x6b6f78);
                g.DrawEllipse(linePen,info);
                g.SmoothingMode=sm;
                fillBrush.Color=overInfo?signal:muted;
                g.FillRectangle(fillBrush,info.X+7,info.Y+4,2,2);
                g.FillRectangle(fillBrush,info.X+7,info.Y+7,2,5);
                Hot(info,()=>{},tip);
                if(overInfo||new Rectangle(x+12,y,144,27).Contains(mouse)){hoverTitle=T(a[1]);hoverTip=tip;hoverY=y;}
            }
            var r=new Rectangle(x+160,y,177,27);
            if(IsFadeValue(k))FadeSlider(k,r);
            else if(a.Length==4&&a.Contains("On")&&a.Contains("Off")){
                bool enabled=On(k);
                int u=r.Right-104;
                if(k=="sync"){var sw=new Rectangle(r.X+19,y+6,27,15);Box(sw,accent);Edge(sw,ink);}
                Button(new Rectangle(u,y,51,27),"Off",()=>{if(On(k))Cycle(k);},!enabled);
                Button(new Rectangle(u+53,y,51,27),"On",()=>{if(!On(k))Cycle(k);},enabled);
            }else if(a.Length==4&&k!="custom"&&k!="tiles"){
                string c0=a[2],c1=a[3];
                string l0=c0=="App background"?"App BG":c0,l1=c1=="App background"?"App BG":c1=="Actual size"?"1:1":c1;
                Button(new Rectangle(r.X,y,87,27),l0,()=>{if(cfg[k]!=c0){cfg[k]=c0;Apply();if(k=="syncsrc")Palette();}},v==c0,c0);
                Button(new Rectangle(r.X+90,y,87,27),l1,()=>{if(cfg[k]!=c1){cfg[k]=c1;Apply();if(k=="syncsrc")Palette();}},v==c1,c1);
            }else{
                Button(r,v,()=>ChooseSetting(k,r),false,a[1]);
                if(k=="custom"||k=="mat"&&ValidHex(v)){var sw=new Rectangle(r.X+8,y+6,15,15);Box(sw,Rgb(Convert.ToInt32(v.Substring(1),16)));Edge(sw,ink);}
                else if(a.Length>4||k=="tiles")Glyph("next",r.Right-22,y+5,signal);
            }
            y+=step;
        }
        if(tab==0){
            Button(new Rectangle(x+15,y,159,27),Local("Import appearance","Importar aparência","外観を読み込む"),()=>Preset(false));
            Button(new Rectangle(x+178,y,159,27),Local("Export appearance","Exportar aparência","外観を書き出す"),()=>Preset(true));
        }
        else if(tab==1)Button(new Rectangle(x+160,y,177,27),clearRecentPending?Local("Undo clear","Desfazer limpeza","消去を取り消す"):"Clear recent list",()=>{clearRecentPending=!clearRecentPending;Invalidate();},clearRecentPending);
        else if(tab==2)Button(new Rectangle(x+160,y,177,27),"Edit background…",()=>{EndOptions(true);BeginBackdrop();});
        else if(tab==5){
            int u=x+15;
            SystemRow(u,y,Local("Adaptive JPEG quality","JPEG adaptável","JPEG画質の自動調整"),smart,v=>smart=v);y+=step;
#if LINUX
            Label("Linux   /   Mono",new Rectangle(u,y,141,27),muted);
            Button(new Rectangle(x+160,y,177,27),Local("Releases","Versões","リリース"),UpdateClick);y+=step;
            Button(new Rectangle(u,y,141,27),Local("About Still","Sobre o Still","Still について"),OpenSupport);
            Button(new Rectangle(x+160,y,177,27),"Set as default app…",()=>RunDesktop("gnome-control-center","default-apps"));
#else
            SystemRow(u,y,Local("DPI scaling (restart)","Escala DPI (reinicie)","DPI倍率（要再起動）"),scaled,v=>scaled=v);y+=step;
            SystemRow(u,y,Local("Daily update check","Verificar atualizações","毎日更新を確認"),autoCheck,v=>{autoCheck=v;if(!v)autoInstall=false;});y+=step;
            SystemRow(u,y,Local("Auto update on exit","Atualizar ao sair","終了時に自動更新"),autoInstall,v=>{autoInstall=v;if(v)autoCheck=true;});y+=step;
            Button(new Rectangle(x+160,y,177,27),UpdateLabel(),UpdateClick);y+=step;
            Button(new Rectangle(u,y,141,27),Local("About Still","Sobre o Still","Still について"),OpenSupport);
            Button(new Rectangle(x+160,y,177,27),"Set as default app…",()=>Process.Start("ms-settings:defaultapps"));
#endif
        }
        Plate(new Rectangle(x,H-46,352,46));barY=H-36;
        Key(x+10,110,Local("Reset all","Restaurar tudo","全てリセット"),()=>{Defaults();autoInstall=autoCheck=scaled=smart=false;hiddenTools.Clear();order=defaults.Select(s=>s.Split(' ')).ToArray();bindings.Clear();Apply();Palette();});
        Key(W-176,81,"Cancel",()=>EndOptions(false));Primary(new Rectangle(W-92,barY,81,27),"Save",()=>EndOptions(true));
        if(hoverTip!=null){
            int cw=Math.Min(264,x-24);
            var flags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding;
            int th=TextRenderer.MeasureText(g,hoverTip,font,new Size(cw-22,200),flags).Height;
            int ch=th+34;
            int cy=Limit(hoverY-4,40,H-ch-12);
            var card=new Rectangle(x-cw-12,cy,cw,ch);
            for(int i=8;i>0;i-=2){var sh=Rectangle.Inflate(card,i/2,i/2);sh.Offset(0,2);Box(sh,Color.FromArgb(24,0,0,0));}
            Box(card,Rgb(0x181a1e));Edge(card,ink);
            Box(new Rectangle(card.X+1,card.Y+1,3,card.Height-2),signal);
            Label(hoverTitle.ToUpperInvariant(),new Rectangle(card.X+12,card.Y+7,card.Width-18,16),signal,micro);
            TextRenderer.DrawText(g,hoverTip,font,new Rectangle(card.X+12,card.Y+25,card.Width-20,th+4),light,flags);
        }
    }

}
