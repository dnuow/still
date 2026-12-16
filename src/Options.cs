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
        "Appearance","sync|Auto accent|On|Off","syncsrc|Sync source|Desktop|App background","custom|Custom accent|#A2CBEE","font|Interface font|IBM Plex Sans|Tahoma|Segoe UI|Arial|Consolas|D-DIN|Zen Kaku Gothic New|Yu Gothic UI","tint|Tint grey controls|Off|On","compact|Compact controls|Off|On","mat|Surround|Image glow|Graphite|Black","glow|Glow strength|35|45|55|65|75|15|25","sharp|Sharp pixel zoom|Off|On","shrink|Small pictures|Fit|Actual size",
        "Browsing","eco|Lightweight previews|On|Off","strip|Filmstrip|Top|Bottom|Off","rail|Filmstrip size|99|128|78","tiles|Gallery size|176","thumbq|Gallery quality|Sharp|Full|Fast","wheel|Wheel action|Zoom|Browse","step|Zoom step %|20|25|30|5|10|15","dblclick|Double-click|Zoom 100%|Fullscreen|Off","esc|Esc behaviour|Back|Close","loop|Loop at end|On|Off","history|Remember recent|Off|On",
        "Start","cardfx|Card effect|Dither|ASCII|Halftone|Scanlines|Smooth","ditherint|Effect intensity|Medium|Subtle|Strong","dithergrid|Dither grid|Fine|Normal|Large|Coarse","ditherpaper|Dither paper|Dark|Light","ditherfade|Fade bottom|Off|On","cardcut|Card slashes|On|Off","cardshape|Card aspect|Auto|Square|Wide","bgtint|Start backdrop|Accent|Neutral|Deep",
        "Buttons","rotate|Rotate|On|Off","wall|Wallpaper|On|Off","crop|Edit|On|Off","compare|A/B|On|Off","folder|Show in folder|On|Off","copy|Copy|On|Off","delay|Slide interval (s)|4|6|8|12|20|1|2|3","jpeg|JPEG quality|95|98|100|75|85|90","single|Single window|Off|On"
    };
    bool On(string k){return cfg[k]=="On";}
    int Number(string k){return Int32.Parse(cfg[k]);}
    static bool ValidHex(string s){return s.Length==7&&s[0]=='#'&&s.Skip(1).All(Uri.IsHexDigit);}
    string[] Read(string name){
        try{return store.ReadLines(name);}catch(Exception){return new string[0];}
    }
    void Store(string name,IEnumerable<string> lines){
        try{store.WriteLines(name,lines);}
        catch(Exception){Say("Couldn't save "+name);}
    }
    void ReadConfig(){
        Defaults();
        foreach(string s in Read("still.ini")){
            var p=s.Split('=');if(p.Length!=2||!cfg.ContainsKey(p[0]))continue;
            var a=Choices(p[0]);int n;
            if(p[0]=="custom"?ValidHex(p[1]):p[0]=="tiles"?Int32.TryParse(p[1],out n)&&n>=112&&n<=304:a.Contains(p[1]))cfg[p[0]]=p[1];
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
    string lastThumbQ;
    void Apply(){
        font.Dispose();font=new Font(cfg["font"],9);railFirst=-1;
        slide.Interval=Number("delay")*1000;
        if(lastThumbQ!=cfg["thumbq"]){lastThumbQ=cfg["thumbq"];ClearThumbs();tileVersion++;}
        RedrawArt();Invalidate();
    }
    void Cycle(string k){
        if(k=="custom"){
            using(var picker=new ColorDialog{FullOpen=true,Color=accent}){
                if(picker.ShowDialog(this)==DialogResult.OK){cfg["custom"]="#"+(picker.Color.ToArgb()&0xffffff).ToString("X6");cfg["sync"]="Off";}
            }
        }else if(k=="tiles")ResizeTiles(Number("tiles")>=304?-192:32);
        else{
            var a=Choices(k);cfg[k]=a[(Array.IndexOf(a,cfg[k])+1)%a.Length];
            if(k=="sync"||k=="syncsrc")Palette();
        }
        Apply();SaveConfig();UpdateIcon();
    }
    int tab;
    void Options(){
        if(settings){EndOptions(true);return;}
        DoubleBuffered=true;StopSlide();snapshot=new Dictionary<string,string>(cfg);settings=true;Invalidate();
    }
    void EndOptions(bool keep){
        if(!keep)cfg=snapshot;
        settings=false;ReleaseStartBuffer();Apply();if(keep)SaveConfig();UpdateIcon();Palette();
    }
    void ChooseSetting(string key,Rectangle bounds){
        string[] values=key=="tiles"?new[]{"112","144","176","208","240","272","304"}:Choices(key);
        if(values.Length<=2){Cycle(key);return;}
        var menu=new ContextMenuStrip{ShowImageMargin=false,Font=font,Renderer=new MenuPaint{accent=signal}};
        foreach(string val in values){
            string choice=val;
            var item=new ToolStripMenuItem(choice){ForeColor=choice==cfg[key]?accent:light,
                Padding=new Padding(12,5,18,5),ShortcutKeyDisplayString=choice==cfg[key]?"●":""};
            item.Click+=delegate{
                if(key=="tiles")ResizeTiles(Int32.Parse(choice)-Number(key));
                else{cfg[key]=choice;Apply();}
            };
            menu.Items.Add(item);
        }
        menu.Closed+=delegate{if(!IsDisposed)BeginInvoke(new Action(menu.Dispose));};
        menu.Show(this,new Point(bounds.X,bounds.Bottom));
    }
    void DrawOptions(){
        hits.Clear();int x=W-352;
        Box(new Rectangle(0,32,x,H-32),Color.FromArgb(132,0,0,0));
        for(int i=10;i>0;i-=2)Box(new Rectangle(x-i,32,i,H-32),Color.FromArgb(18,0,0,0));
        Hot(new Rectangle(W-154,4,32,24),()=>EndOptions(true),"Save and close");
        var frame=new Rectangle(x,32,352,H-32);
        Box(frame,Rgb(0x232528));Edge(frame,ink);
        Plate(new Rectangle(x,33,352,40));Label("Customise",new Rectangle(x+15,33,204,40),light,heading);
        Label("LIVE PREVIEW",new Rectangle(x+205,33,129,40),signal,micro,2);
        barY=82;int b=x+12;
        for(int i=0;i<4;i++){int j=i;b=Key(b,80,new[]{"Appearance","Browsing","Start","Buttons"}[i],()=>{tab=j;Invalidate();},"","",tab==i);}
        int section=-1,y=119,step=Math.Min(38,(H-169)/(tab==1?12:10));
        foreach(var line in labels){
            var a=line.Split('|');if(a.Length==1){section++;continue;}
            if(section!=tab)continue;
            string k=a[0];string v=cfg[k];
            if(y>119)Rule(x+15,y-(step-27)/2-1,322);
            Label(a[1],new Rectangle(x+15,y,143,27),light);
            var r=new Rectangle(x+160,y,177,27);
            if(v=="On"||v=="Off"){
                bool enabled=On(k);
                int u=r.Right-104;
                if(k=="sync"){var sw=new Rectangle(r.X+19,y+6,27,15);Box(sw,accent);Edge(sw,ink);}
                Button(new Rectangle(u,y,51,27),"Off",()=>{if(On(k))Cycle(k);},!enabled);
                Button(new Rectangle(u+53,y,51,27),"On",()=>{if(!On(k))Cycle(k);},enabled);
            }else if(a.Length==4&&k!="custom"&&k!="tiles"){
                string c0=a[2],c1=a[3];
                string l0=c0=="App background"?"App bg":c0,l1=c1=="App background"?"App bg":c1=="Actual size"?"1:1":c1;
                Button(new Rectangle(r.X,y,87,27),l0,()=>{if(cfg[k]!=c0){cfg[k]=c0;Apply();if(k=="syncsrc")Palette();}},v==c0,c0);
                Button(new Rectangle(r.X+90,y,87,27),l1,()=>{if(cfg[k]!=c1){cfg[k]=c1;Apply();if(k=="syncsrc")Palette();}},v==c1,c1);
            }else{
                Button(r,v,()=>ChooseSetting(k,r),false,a[1]);
                if(k=="custom"){var sw=new Rectangle(r.X+8,y+6,15,15);Box(sw,Rgb(Convert.ToInt32(v.Substring(1),16)));Edge(sw,ink);}
                else if(a.Length>4||k=="tiles")Glyph("next",r.Right-22,y+5,signal);
            }
            y+=step;
        }
        if(tab==1)Button(new Rectangle(x+160,y,177,27),"Clear recent list",()=>{recent.Clear();Store("recent",recent);});
        else if(tab==2)Button(new Rectangle(x+160,y,177,27),"Edit background…",()=>{EndOptions(true);BeginBackdrop();});
        else if(tab==3)Button(new Rectangle(x+160,y,177,27),"Set as default app…",()=>{Process.Start("ms-settings:defaultapps");});
        Plate(new Rectangle(x,H-46,352,46));barY=H-36;
        Key(x+10,86,"Defaults",()=>{Defaults();Apply();Palette();});Key(W-176,81,"Cancel",()=>EndOptions(false));Primary(new Rectangle(W-92,barY,81,27),"Save",()=>EndOptions(true));
    }

}
