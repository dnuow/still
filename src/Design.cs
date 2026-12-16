using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Still {
    readonly Font dial=PickFont(10.5f,FontStyle.Bold,false,"D-DIN","Bahnschrift","IBM Plex Sans","Liberation Sans Narrow","Liberation Sans","Noto Sans","Segoe UI","DejaVu Sans");
    readonly Font micro=PickFont(8.5f,FontStyle.Bold,false,"D-DIN","Bahnschrift","IBM Plex Sans","Liberation Sans Narrow","Liberation Sans","Noto Sans","Segoe UI","DejaVu Sans");
    readonly Font heading=PickFont(15,FontStyle.Bold,false,"D-DIN","Bahnschrift","IBM Plex Sans","Liberation Sans Narrow","Liberation Sans","Noto Sans","Segoe UI","DejaVu Sans");
    bool guide;
    Color signal {get{return accent.GetBrightness()<.56f?Mix(accent,Color.White,48):accent;}}
    void DisplayText(Rectangle r,string text,Font face){
        var old=g.TextRenderingHint;
        try{
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
            using(var brush=new SolidBrush(Rgb(0x17191b)))
                g.DrawString(T(text),face,brush,r,format);
        }finally{g.TextRenderingHint=old;}
    }
    void Display(Rectangle r){
        Well(r);
        var a=Rectangle.Inflate(r,-2,-2);
        Shade(a,Mix(signal,ink,9),Mix(signal,ink,25));
        Line(a.Left,a.Top,a.Right-1,a.Top,Mix(signal,ink,35));
    }
    void Seam(int x,int y,int h){
        Line(x,y,x,y+h,ink);Line(x+1,y,x+1,y+h,Rgb(0x515359));
    }
    void Rule(int x,int y,int w){
        Line(x,y,x+w,y,Rgb(0x101114));Line(x,y+1,x+w,y+1,Rgb(0x414348));
    }
    void Pilot(int x,int y,bool lit){
        Box(new Rectangle(x,y,9,6),ink);
        Box(new Rectangle(x+1,y+1,7,4),lit?signal:Rgb(0x424549));
        if(lit)Line(x+2,y+1,x+6,y+1,Mix(signal,Color.White,60));
    }
    void Primary(Rectangle r,string label,Action action,string tip=""){
        DrawPrimaryFace(r,label,r.Contains(mouse));
        Hot(r,action,tip);
    }
    void DrawPrimaryFace(Rectangle r,string label,bool hover){
        Box(r,ink);var a=Rectangle.Inflate(r,-1,-1);
        Shade(a,Mix(signal,Color.White,hover?56:31),Mix(signal,ink,hover?6:18));
        Line(a.X,a.Y,a.Right-1,a.Y,Mix(signal,Color.White,70));
        Line(a.X,a.Bottom-1,a.Right-1,a.Bottom-1,Mix(signal,ink,52));
        DisplayText(r,label,dial);
    }
    void Section(string title,int x,int y,int width){
        int len=TextRenderer.MeasureText(T(title),micro).Width+9;
        Label(title,new Rectangle(x,y,len,21),signal,micro);
        Rule(x+len,y+10,width-len);
    }
    void Pad(int x,int y,string icon,string label,string key,Action click){
        var r=new Rectangle(x,y,260,42);
        Plate(r,true);Edge(r,r.Contains(mouse)?signal:ink);
        if(r.Contains(mouse))Box(Rectangle.Inflate(r,-2,-2),Color.FromArgb(40,signal));
        Glyph(icon,x+14,y+13,signal);Seam(x+43,y+9,23);
        Label(label,new Rectangle(x+57,y,116,42),light);
        Label(Shortcut(key),new Rectangle(x+174,y,72,42),muted,small,2);
        Hot(r,click,T(label)+"   "+Shortcut(key));
    }
    void Welcome(){
        TitleBar();
        int y=(H-7)/2;
        PaintScenery(new Rectangle(0,32,W,H-71));
        int cardW=CardWidth;
        var body=new Rectangle((CardArea-cardW)/2,y-116,cardW,232);
        for(int i=12;i>0;i-=2){
            var shadow=Rectangle.Inflate(body,i,i);shadow.Offset(0,5);
            Box(shadow,Color.FromArgb(19,0,0,0));
        }
        Plate(body);Edge(body,ink);
        Line(body.Left+1,body.Top+1,body.Right-2,body.Top+1,Rgb(0x61636a));
        Line(body.Left+1,body.Bottom-3,body.Right-2,body.Bottom-3,Rgb(0x121317));
        foreach(int u in new[]{body.Left+8,body.Right-12})foreach(int v in new[]{body.Top+8,body.Bottom-12}){
            Box(new Rectangle(u,v,4,4),ink);Line(u+1,v+2,u+2,v+2,Rgb(0x62646a));
        }
        PaintArt();
        if(!PreviewArtOnly){
            int seamX=ArtBounds.Right+17,bx=seamX+18;
            Seam(seamX,y-93,185);
            Pad(bx,y-94,"open","Open image","Ctrl+O",()=>Pick(false));
            Pad(bx,y-48,"grid","Open folder","Ctrl+Shift+O",()=>Pick(true));
            Pad(bx,y-2,"copy","Paste image","Ctrl+V",Paste);
            Button(new Rectangle(bx,y+52,129,42),"Favourites",Faves,false,"Ctrl+L","star");
            Button(new Rectangle(bx+132,y+52,128,42),"Recent",Recent,false,"Ctrl+H","clock");
        }
        Plate(new Rectangle(0,H-39,W,39));barY=H-33;
        Pilot(14,H-22,true);
        if(settings){
            Label("Enter to save   ·   Esc to cancel",new Rectangle(32,H-39,W-390,39),muted);
            return;
        }
        bool canNext=back.source=="folder"||back.source=="faves";
        Label(busy?"Opening image…":ArtBounds.Contains(mouse)?"Click to customise   ·   Drag to frame":"Drop pictures or a folder here",new Rectangle(32,H-39,W-(canNext?452:415),39),muted);
        Key(W-375,123,"Background",()=>BeginBackdrop(),"desk","Edit the full background");
        if(canNext)Key(W-412,34,"",NextBackground,"next","Next background");
        Key(W-249,118,"Shortcuts   F1",HelpKeys);
        Key(W-128,118,"Customise   F2",Options);
    }
    void HelpKeys(){
        guide=!guide;
        if(guide){StopSlide();DoubleBuffered=true;hits.Clear();}
        else ReleaseStartBuffer();
        Invalidate();
    }
    string GuideKeys(string mode,string codes){
        var parts=codes.Split(' ');
        for(int i=0;i<parts.Length;i++){
            string k=Assigned(parts[i],mode);
            parts[i]=k.Length==2&&k[0]=='D'&&Char.IsDigit(k[1])?k.Substring(1):Pretty(k);
        }
        return String.Join(" / ",parts);
    }
    void Guide(){
        hits.Clear();
        Box(ClientRectangle,Color.FromArgb(164,0,0,0));
        Hot(ClientRectangle,HelpKeys);
        int x=W/2-352,y=H/2-228;
        var frame=new Rectangle(x,y,704,456);
        for(int i=12;i>0;i-=2){var sh=Rectangle.Inflate(frame,i,i);sh.Offset(0,4);Box(sh,Color.FromArgb(18,0,0,0));}
        Box(frame,Rgb(0x212327));Edge(frame,ink);Hot(frame,()=>{});
        Plate(new Rectangle(x+1,y+1,702,47));
        Stripes(x+20,y+18,1);
        Label("Keyboard shortcuts",new Rectangle(x+54,y,460,48),light,heading);
        Button(new Rectangle(x+660,y+10,32,28),"",HelpKeys,false,"Close   Esc","exit");
        string[][] groups={
            new[]{"OPEN","Open image|Ctrl+O","Open folder|Ctrl+Shift+O","Paste image|Ctrl+V","Favourites|Ctrl+L","Recent pictures|Ctrl+H"},
            new[]{"GALLERY","Select range / mark|Shift / Ctrl+click","All matches|Ctrl+A","Compare 2 picks|A","Open selection|Enter","Export copies|Ctrl+S"},
            new[]{"VIEWER","Previous / next|Left / Right","Gallery / filmstrip|Tab / G","Fit / actual size|0 / 1",gif!=null?"GIF play / step / speed|P / , . / [ ]":"Slideshow / GIF|Space / P","Full / Frameless / Pin|F11 / M / T","Star / Info / Rename|F / O / F3"},
            new[]{"TOOLS","Crop / wallpaper|C / W","Rotate / Flip|R / H / V","Editor tools|1 - 7","Editor undo / redo|Ctrl+Z / Ctrl+Y","Save / Quick save|Ctrl+S / Ctrl+Shift+S","Customise|F2"}
        };
        string context=gallery?"Gallery":editing?"Editor":photo==null?"Start":"Viewer";
        string[][] commands={
            new[]{"Control+O","Control+Shift+O","Control+V","Control+L","Control+H"},
            new[]{"ShiftClick CtrlClick","Control+A","A","Enter","Control+S"},
            new[]{"Left Right","Tab G","D0 D1",gif!=null?"P Oemcomma OemPeriod OemOpenBrackets OemCloseBrackets":"Space P","F11 M T","F O F3"},
            new[]{"C W","R H V","D1 D2 D3 D4 D5 D6 D7","Control+Z Control+Y","Control+S Control+Shift+S","F2"}
        };
        for(int i=0;i<4;i++){
            int u=x+22+(i%2)*343,v=y+60+(i/2)*166;
            Section(groups[i][0],u,v,315);
            for(int j=1;j<groups[i].Length;j++){
                string[] entry=groups[i][j].Split('|');
                var row=new Rectangle(u,v+j*25,315,23);
                string mode=i==0||i==3&&j==6?context:i==1?"Gallery":i==2||j<=2&&!editing?"Viewer":"Editor";
                string keys=bindings.Count==0?entry[1]:GuideKeys(mode,commands[i][j-1]);
                if(i==3&&j==3)keys=keys.Replace(" / "," ");
                int width=Math.Min(210,TextRenderer.MeasureText(keys,mono).Width);
                Label(entry[0],new Rectangle(row.X,row.Y,row.Width-width-4,row.Height),light);
                Label(keys,new Rectangle(row.Right-width,row.Y,width,row.Height),signal,mono,2,true);
            }
        }
        Seam(x+351,y+64,336);
        Rule(x+22,y+408,660);
        Label(bindings.Count==0?"Esc or F1 to close":GuideKeys("Help","Escape F1"),new Rectangle(x+22,y+415,660,27),muted,small,2);
    }
}
