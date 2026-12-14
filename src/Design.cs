using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

partial class Still {
    readonly Font dial=new Font("D-DIN",10.5f,FontStyle.Bold);
    readonly Font micro=new Font("D-DIN",8.5f,FontStyle.Bold);
    readonly Font heading=new Font("D-DIN",15,FontStyle.Bold);
    bool guide;
    Color signal {get{return accent.GetBrightness()<.56f?Mix(accent,Color.White,48):accent;}}
    void DisplayText(Rectangle r,string text,Font face){
        var old=g.TextRenderingHint;
        try{
            g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using(var format=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center,FormatFlags=StringFormatFlags.NoWrap,Trimming=StringTrimming.EllipsisCharacter})
            using(var brush=new SolidBrush(Rgb(0x17191b)))
                g.DrawString(text,face,brush,r,format);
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
        bool hover=r.Contains(mouse);
        Box(r,ink);var a=Rectangle.Inflate(r,-1,-1);
        Shade(a,Mix(signal,Color.White,hover?56:31),Mix(signal,ink,hover?6:18));
        Line(a.X,a.Y,a.Right-1,a.Y,Mix(signal,Color.White,70));
        Line(a.X,a.Bottom-1,a.Right-1,a.Bottom-1,Mix(signal,ink,52));
        DisplayText(r,label,dial);Hot(r,action,tip);
    }
    void Section(string title,int x,int y,int width){
        int len=TextRenderer.MeasureText(title,micro).Width+9;
        Label(title,new Rectangle(x,y,len,21),signal,micro);
        Rule(x+len,y+10,width-len);
    }
    void Pad(int x,int y,string icon,string label,string key,Action click){
        var r=new Rectangle(x,y,260,42);
        Plate(r,true);Edge(r,r.Contains(mouse)?signal:ink);
        if(r.Contains(mouse))Box(Rectangle.Inflate(r,-2,-2),Color.FromArgb(40,signal));
        Glyph(icon,x+14,y+13,signal);Seam(x+43,y+9,23);
        Label(label,new Rectangle(x+57,y,124,42),light,dial);
        Label(key,new Rectangle(x+174,y,72,42),muted,small,2);
        Hot(r,click,label+"   "+key);
    }
    void Welcome(){
        TitleBar();
        int x=W/2,y=(H-7)/2;
        PaintScenery(new Rectangle(0,32,W,H-71));
        int half=LogoOnly?263:336;
        var body=new Rectangle(x-half,y-116,half*2,232);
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
        x+=LogoOnly?-43:30;
        Seam(x+7,y-93,185);
        Pad(x+25,y-94,"open","Open image","Ctrl+O",()=>Pick(false));
        Pad(x+25,y-48,"grid","Open folder","Ctrl+Shift+O",()=>Pick(true));
        Pad(x+25,y-2,"copy","Paste image","Ctrl+V",Paste);
        Button(new Rectangle(x+25,y+52,129,42),"Favourites",Faves,false,"Ctrl+L","star");
        Button(new Rectangle(x+157,y+52,128,42),"Recent",Recent,false,"Ctrl+H","clock");
        Plate(new Rectangle(0,H-39,W,39));barY=H-33;
        Pilot(14,H-22,true);
        Label(busy?"Opening image…":ArtBounds.Contains(mouse)?"Click to customise   ·   Drag to frame":"Drop pictures or a folder here",new Rectangle(32,H-39,W-592,39),muted);
        Key(W-375,123,"Background",()=>BeginBackdrop(),"desk","Edit the full background");
        if(back.source!="colour"){
            Key(W-477,99,Backdrop.Effects[back.effect],TogglePixel,"pixel","Toggle wallpaper effect",back.pixel);
            Key(W-514,34,"",()=>BeginBackdrop(null,true),"settings","Choose a wallpaper effect");
        }
        if(back.source=="folder")Key(W-551,34,"",NextBackground,"next","Next background");
        Key(W-249,118,"Shortcuts   F1",HelpKeys);
        Key(W-128,118,"Customise   F2",Options);
    }
    void HelpKeys(){
        guide=!guide;
        if(guide){StopSlide();DoubleBuffered=true;hits.Clear();}
        else ReleaseStartBuffer();
        Invalidate();
    }
    void Guide(){
        hits.Clear();
        Box(ClientRectangle,Color.FromArgb(164,0,0,0));
        Hot(ClientRectangle,HelpKeys);
        int x=W/2-352,y=H/2-220;
        var frame=new Rectangle(x,y,704,440);
        Box(frame,Rgb(0x212327));Edge(frame,ink);Hot(frame,()=>{});
        Plate(new Rectangle(x+1,y+1,702,47));
        Stripes(x+20,y+18,1);
        Label("Keyboard shortcuts",new Rectangle(x+54,y,460,48),light,heading);
        Button(new Rectangle(x+660,y+10,32,28),"",HelpKeys,false,"Close   Esc","exit");
        string[][] groups={
            new[]{"OPEN","Open image|Ctrl+O","Open folder|Ctrl+Shift+O","Paste image|Ctrl+V","Favourites|Ctrl+L","Recent pictures|Ctrl+H"},
            new[]{"GALLERY","Select range|Shift+click","Mark picture|Ctrl+click","All matches|Ctrl+A","Open selection|Enter","Export copies|Ctrl+S"},
            new[]{"VIEWER","Previous / next|Left / Right","Gallery / filmstrip|Tab / G","Fit / actual size|0 / 1 / Dbl-click",gif!=null?"GIF play / step|P / , / .":"Slideshow / GIF|Space / P","Full screen / Pin|F11 / T","Star / Recycle|F / Del"},
            new[]{"TOOLS","Crop / wallpaper|C / W","Rotate / Flip|R / H / V","Compare / inspect|A / I","Copy colour|Ctrl+click","Copy / save image|Ctrl+C / Ctrl+S","Customise|F2"}
        };
        for(int i=0;i<4;i++){
            int u=x+22+(i%2)*343,v=y+60+(i/2)*160;
            Section(groups[i][0],u,v,315);
            for(int j=1;j<groups[i].Length;j++){
                string[] entry=groups[i][j].Split('|');
                var row=new Rectangle(u,v+j*25,315,23);
                Label(entry[0],row,light);
                Label(entry[1],row,signal,mono,2);
            }
        }
        Seam(x+351,y+64,322);
        Label("Esc or F1 to close",new Rectangle(x+22,y+399,650,27),muted,small,2);
    }
}
