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
    Color accent {get{return Rgb(Convert.ToInt32((On("sync")?tone:cfg["custom"]).Substring(1),16));}}
    static Color Mix(Color a,Color b,int n){
        return Color.FromArgb((a.R*(100-n)+b.R*n)/100,(a.G*(100-n)+b.G*n)/100,(a.B*(100-n)+b.B*n)/100);
    }
    Font font=new Font("Tahoma",9),small=new Font("Tahoma",8),mono=new Font("Consolas",10),brand=new Font("Arial Black",12,FontStyle.Italic|FontStyle.Bold);
    Graphics g;
    Point mouse=new Point(-1,-1);
    long bytes;
    class Hit {public Rectangle rect;public Action click;public string tip;}
    List<Hit> hits=new List<Hit>();
    Hit Over(Point p){return hits.LastOrDefault(h=>h.rect.Contains(p));}
    int W{get{return ClientSize.Width;}}int H{get{return ClientSize.Height;}}
    int top{get{return full&&!editing&&!gallery?0:On("compact")?66:74;}}
    int bottom{get{return full&&!editing&&!gallery?0:On("compact")?33:40;}}
    Rectangle screen,rail;
    void Box(Rectangle r,Color c){using(var b=new SolidBrush(c))g.FillRectangle(b,r);}
    void Edge(Rectangle r,Color c){using(var p=new Pen(c))g.DrawRectangle(p,r.X,r.Y,r.Width-1,r.Height-1);}
    void Line(int x,int y,int u,int v,Color c){using(var p=new Pen(c))g.DrawLine(p,x,y,u,v);}
    void Label(string text,Rectangle r,Color c,Font f=null,int align=0){
        if(r.Width<=0||String.IsNullOrEmpty(text))return;
        TextRenderer.DrawText(g,text,f??font,r,c,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|(align==1?TextFormatFlags.HorizontalCenter:align==2?TextFormatFlags.Right:TextFormatFlags.Left));
    }
    void Shade(Rectangle r,Color a,Color b){
        if(r.Width<=0||r.Height<=0)return;
        using(var brush=new LinearGradientBrush(r,a,b,90f))g.FillRectangle(brush,r);
    }
    void Plate(Rectangle r,bool key=false){
        var tint=On("tint")?accent:Rgb(0xb1b5bc);
        if(!key){
            Shade(r,Mix(ink,tint,26),Mix(ink,tint,12));
            Line(r.X,r.Y,r.Right-1,r.Y,Mix(ink,tint,41));
            Line(r.X,r.Bottom-1,r.Right-1,r.Bottom-1,ink);
            return;
        }
        int mid=r.Height*4/9;
        Shade(new Rectangle(r.X,r.Y,r.Width,mid+1),Mix(ink,tint,55),Mix(ink,tint,35));
        Shade(new Rectangle(r.X,r.Y+mid,r.Width,r.Height-mid),Mix(ink,tint,29),Mix(ink,tint,22));
        Line(r.X+1,r.Y+1,r.Right-2,r.Y+1,Mix(ink,tint,78));
        Line(r.X+1,r.Y+2,r.X+1,r.Bottom-3,Mix(ink,tint,43));
        Line(r.X+1,r.Bottom-2,r.Right-2,r.Bottom-2,Rgb(0x191a1d));
    }
    void Well(Rectangle r){Shade(r,Rgb(0x0b0c0d),Rgb(0x1b1d21));Edge(r,Rgb(0x08090a));Line(r.Left,r.Bottom,r.Right-1,r.Bottom,Rgb(0x505255));}
    void Hot(Rectangle r,Action action,string tip=""){hits.Add(new Hit{rect=r,click=action,tip=tip});}
    void Button(Rectangle r,string text,Action action,bool on=false,string tip="",string icon=""){
        bool over=r.Contains(mouse)&&action!=null;
        bool pressed=over&&(MouseButtons&MouseButtons.Left)!=0;
        if(on||pressed){
            Shade(r,Mix(ink,accent,8),Mix(ink,accent,23));
            Line(r.Left+3,r.Bottom-3,r.Right-4,r.Bottom-3,accent);
        }else{
            Plate(r,true);
            if(over)using(var brush=new SolidBrush(Color.FromArgb(48,icon=="exit"?Color.IndianRed:accent)))
                g.FillRectangle(brush,Rectangle.Inflate(r,-1,-1));
        }
        Edge(r,over?accent:Rgb(0x08090b));
        Color c=action==null?Rgb(0x989ba1):on?accent:light;
        int shift=0;
        if(icon.Length>0){
            int x=text.Length==0?r.X+(r.Width-16)/2:r.X+8;
            Glyph(icon,x,r.Y+(r.Height-16)/2,c);
            if(text.Length>0)shift=19;
        }
        Label(text,new Rectangle(r.X+shift,r.Y,r.Width-shift,r.Height),c,null,1);
        if(action!=null)Hot(r,action,tip);
    }
    void Glyph(string name,int x,int y,Color c){
        var state=g.Save();g.TranslateTransform(x,y);g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=new Pen(c,1.25f)){
            switch(name){
            case "search":g.DrawEllipse(p,2,2,9,9);g.DrawLine(p,10,10,15,15);break;
            case "play":g.DrawPolygon(p,new[]{new Point(4,2),new Point(14,8),new Point(4,14)});break;
            case "pause":g.DrawRectangle(p,3,3,3,10);g.DrawRectangle(p,10,3,3,10);break;
            case "open":g.DrawLines(p,new[]{new Point(1,13),new Point(1,3),new Point(6,3),new Point(8,5),new Point(13,5),new Point(13,7)});g.DrawPolygon(p,new[]{new Point(1,13),new Point(4,7),new Point(15,7),new Point(12,13)});break;
            case "grid":for(int i=0;i<4;i++)g.DrawRectangle(p,2+7*(i%2),2+7*(i/2),5,5);break;
            case "film":g.DrawRectangle(p,1,3,14,10);g.DrawLine(p,5,3,5,13);g.DrawLine(p,11,3,11,13);break;
            case "left":case "right":if(name=="right"){g.TranslateTransform(16,0);g.ScaleTransform(-1,1);}g.DrawLine(p,3,3,3,13);g.DrawPolygon(p,new[]{new Point(12,3),new Point(5,8),new Point(12,13)});break;
            case "crop":g.DrawLines(p,new[]{new Point(4,1),new Point(4,12),new Point(15,12)});g.DrawLines(p,new[]{new Point(1,4),new Point(12,4),new Point(12,15)});break;
            case "desk":g.DrawRectangle(p,1,2,14,10);g.DrawLine(p,8,12,8,15);g.DrawLine(p,4,15,12,15);break;
            case "full":for(int i=0;i<4;i++){g.DrawLines(p,new[]{new Point(2,6),new Point(2,2),new Point(6,2)});g.TranslateTransform(16,0);g.RotateTransform(90);}break;
            case "copy":g.DrawRectangle(p,5,5,9,10);g.DrawLines(p,new[]{new Point(3,11),new Point(2,11),new Point(2,2),new Point(11,2),new Point(11,3)});break;
            case "settings":g.DrawLine(p,1,5,15,5);g.DrawLine(p,1,11,15,11);g.DrawRectangle(p,4,3,2,4);g.DrawRectangle(p,10,9,2,4);break;
            case "rotate":g.DrawArc(p,2,2,12,12,30,289);g.DrawLines(p,new[]{new Point(9,5),new Point(14,5),new Point(14,0)});break;
            case "star":g.DrawPolygon(p,Enumerable.Range(0,10).Select(i=>new PointF(8+(i%2==0?7:3)* (float)Math.Sin(i*Math.PI/5),8-(i%2==0?7:3)*(float)Math.Cos(i*Math.PI/5))).ToArray());break;
            case "exit":g.DrawLine(p,3,3,13,13);g.DrawLine(p,13,3,3,13);break;
            case "max":g.DrawRectangle(p,3,3,10,10);g.DrawLine(p,3,5,13,5);break;
            case "min":g.DrawLine(p,3,11,13,11);break;
            }
        }
        g.Restore(state);
    }
    void Stripes(int x,int y,int k){
        g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var brush=new SolidBrush(accent))for(int i=0;i<3;i++){
            int a=x+6*k*i;
            g.FillPolygon(brush,new[]{new Point(a,y+12*k),new Point(a+5*k,y),new Point(a+8*k,y),new Point(a+3*k,y+12*k)});
        }
        g.SmoothingMode=SmoothingMode.Default;
    }
    void TitleBar(){
        Shade(new Rectangle(0,0,W,32),Rgb(0x303238),Rgb(0x17181b));
        Line(0,0,W,0,Rgb(0x51545a));Stripes(14,9,1);
        Label("S T I L L",new Rectangle(41,0,99,32),light,brand);
        Line(127,8,127,24,ink);Line(128,8,128,24,Rgb(0x494b50));
        string mode=settings?"SETTINGS":gallery?"GALLERY":editing?(wallMode?"DESKTOP":"EDITOR"):reference!=null?"COMPARE":photo!=null?"VIEWER":"READY";
        Label(mode,new Rectangle(141,0,79,32),accent,mono);
        string path=gallery?folder:photo==null?"":pasted?"Clipboard":Path.GetDirectoryName(file);
        if(!String.IsNullOrEmpty(path)){
            string leaf=Path.GetFileName(path);
            Label(leaf==""?path:leaf,new Rectangle(225,0,W-407,32),muted);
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
        int x=Key(10,68,"Open",()=>Pick(false),"open","Open pictures   Ctrl+O");
        x=Key(x,W>=950?84:32,W>=950?"Gallery":"",()=>ShowFolder(),"grid","Browse folder   Tab");
        x=Key(x,63,"Strip",ToggleStrip,"film","Thumbnail strip   G",ShowStrip);
        x=Key(x+10,33,"",names.Length>1?(Action)(()=>Next(-1)):null,"left","Previous");
        x=Key(x,33,"",names.Length>1?(Action)(()=>Next(1)):null,"right","Next");
        int y=W-46;
        Key(y,36,"",Fullscreen,"full","Full screen   F11");
        if(On("wall"))Key(y-=102,89,"Wallpaper",()=>Editor(true),"desk","Wallpaper   W");
        if(On("crop"))Key(y-=72,69,"Edit",()=>Editor(false),"crop","Crop, resize and adjust   C");
        if(On("rotate"))Key(y-=36,33,"",()=>Rotate(false),"rotate","Rotate right   R");
        if(On("compare"))Key(y-=41,38,"A/B",Compare,"","Compare   A",reference!=null);
        var slot=new Rectangle(x+7,barY,y-x-16,27);Well(slot);
        if(!pasted)Hot(slot,Reveal,file+"   ·   Show in Explorer");
        Line(slot.Right-96,slot.Y+6,slot.Right-96,slot.Bottom-7,Rgb(0x3b3d40));
        Label(Path.GetFileName(file),new Rectangle(slot.X+9,barY,slot.Width-101,27),light);
        Label((current+1).ToString("000")+" / "+names.Length.ToString("000"),new Rectangle(slot.Right-92,barY,83,27),accent,mono,2);
        Plate(new Rectangle(0,H-bottom,W,bottom));barY=H-(bottom+27)/2;
        x=10;
        if(On("folder"))x=Key(x,72,"Folder",Reveal,"open","Show in Explorer");
        if(On("copy"))x=Key(x,63,"Copy",CopyPhoto,"copy","Copy image   Ctrl+C");
        x=Key(x,32,"",Favourite,"star","Favourite   F",favourites.Contains(file));
        y=W-430;
        Label(native.Width+" × "+native.Height+(bytes==0?"":bytes<1048576?"   "+Math.Ceiling(bytes/1024d)+" KB":"   "+(bytes/1048576d).ToString("0.0")+" MB"),new Rectangle(x+10,barY,y-x-14,27),muted,mono);
        x=y;
        x=Key(x,46,"Sync",()=>Cycle("sync"),"","Match wallpaper",On("sync"));
        x=Key(x,89,cfg["mat"],()=>Cycle("mat"),"","Surround   B");
        x=Key(x+9,33,"−",()=>Zoom(.8,Center));
        Well(new Rectangle(x,barY,67,27));Label((scale*100).ToString("0.#")+"%",new Rectangle(x,barY,67,27),accent,mono,1);
        x=Key(x+70,33,"+",()=>Zoom(1.25,Center));
        x=Key(x,43,"1:1",()=>Zoom(1/scale,Center),"","Actual pixels   1",!fit&&scale==1);
        x=Key(x,41,"Fit",Fit,"","Fit   0",fit);
        Key(x,39,"",Play,sliding?"pause":"play","Slideshow   Space",sliding);
    }
    void StartPage(){
        TitleBar();var r=new Rectangle(0,32,W,H-71);
        Shade(r,Rgb(0x212327),Rgb(0x111214));
        int x=W/2,y=H/2-58;
        var bezel=new Rectangle(x-54,y-54,108,108);
        Plate(bezel);Edge(bezel,ink);bezel.Inflate(-6,-6);Well(bezel);Stripes(x-30,y-18,3);
        using(var title=new Font("Arial Black",21,FontStyle.Bold|FontStyle.Italic))Label("S T I L L",new Rectangle(0,y+62,W,38),light,title,1);
        Label("Drop pictures or a folder here",new Rectangle(0,y+102,W,22),muted,font,1);
        barY=y+143;int b=Key(x-150,110,"Open image",()=>Pick(false),"open");
        b=Key(b,108,"Open folder",()=>Pick(true),"grid");
        Key(b,75,"Paste",Paste,"copy","Paste image   Ctrl+V");
        int line=y+190;
        Line(x-150,line,x-18,line,Rgb(0x383a3e));Line(x+18,line,x+150,line,Rgb(0x383a3e));
        Stripes(x-10,line-6,1);
        Hot(bezel,()=>Pick(false),"Open image");

        Plate(new Rectangle(0,H-39,W,39));barY=H-33;
        Key(10,101,"Favourites",Faves,"star");
        Key(114,85,"Recent",Recent);
        Label(busy?"Opening…":"F2   Customise",new Rectangle(215,barY,W-350,27),muted);
        Key(W-118,108,"Shortcuts",HelpKeys);
    }
    protected override void OnPaintBackground(PaintEventArgs e){}
    protected override void OnPaint(PaintEventArgs e){
        g=e.Graphics;hits.Clear();
        // The start page paints the full surface. Keep its hover redraws clipped.
        if(gallery||photo!=null)g.Clear(dark);
        if(gallery)GridView();
        else if(photo==null)StartPage();
        else if(editing)PaintEdit();
        else{
            Arrange();DrawPhoto();
            if(!full){Bars();if(ShowStrip)Strip();}
        }
        if(settings)DrawOptions();
        if(notice.Length>0&&!settings){
            int w=Math.Min(W-36,TextRenderer.MeasureText(notice,font).Width+26);
            var msg=new Rectangle((W-w)/2,H-85,w,30);Well(msg);Label(notice,Rectangle.Inflate(msg,-8,0),accent,font,1);
        }
        g=null;
    }

}
