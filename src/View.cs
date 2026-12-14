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
    Bitmap reference;
    string refTitle;
    bool fit=true,inspect,dragging,dividing;
    int dx,dy;
    double scale=1,split=.5;
    Rectangle picture,other;
    Point Center{get{return new Point(screen.X+screen.Width/2,screen.Y+screen.Height/2);}}
    static int Limit(int x,int min,int max){return Math.Max(min,Math.Min(max,x));}
    static Rectangle Inside(Image img,Rectangle area){
        double s=Math.Min(area.Width/(double)img.Width,area.Height/(double)img.Height);
        int w=Math.Max(1,(int)Math.Round(img.Width*s)),h=Math.Max(1,(int)Math.Round(img.Height*s));
        return new Rectangle(area.X+(area.Width-w)/2,area.Y+(area.Height-h)/2,w,h);
    }
    void Arrange(){
        int strip=ShowStrip&&!full?(int)(Number("rail")*.82):0;
        bool lower=cfg["strip"]=="Bottom";
        rail=new Rectangle(0,lower?H-bottom-strip:top,W,strip);
        screen=new Rectangle(0,top+(lower?0:strip),W,H-top-bottom-strip);
        if(fit)scale=Math.Min(cfg["shrink"]=="Fit"?1e5:1,Math.Min(W/(double)native.Width,screen.Height/(double)native.Height));
        int w=Math.Max(1,(int)Math.Round(scale*native.Width)),h=Math.Max(1,(int)Math.Round(scale*native.Height));
        int mx=Math.Max(0,(w-W)/2),my=Math.Max(0,(h-screen.Height)/2);
        dx=Limit(dx,-mx,mx);dy=Limit(dy,-my,my);
        picture=new Rectangle(Center.X+dx-w/2,Center.Y+dy-h/2,w,h);
    }
    void Zoom(double factor,Point focus){
        FullPixels();
        double next=Math.Min(48,Math.Max(.002,scale*factor));factor=next/scale;
        dx=(int)Math.Round((dx+Center.X-focus.X)*factor+focus.X-Center.X);
        dy=(int)Math.Round((dy+Center.Y-focus.Y)*factor+focus.Y-Center.Y);
        fit=false;scale=next;Invalidate();
    }
    void Fit(){fit=true;dx=dy=0;Invalidate();}
    void Compare(){
        if(reference!=null){if(reference!=photo)reference.Dispose();reference=null;}
        else{reference=photo;refTitle=Path.GetFileName(file);split=.5;Say("Choose another image and drag the divider");}
        Invalidate();
    }
    void DrawPhoto(){
        if(!g.IsVisible(screen))return;
        var saved=g.Save();g.SetClip(screen,System.Drawing.Drawing2D.CombineMode.Intersect);
        Box(screen,cfg["mat"]=="Graphite"?Rgb(0x27282c):Color.Black);
        if(cfg["mat"]=="Image glow"&&!picture.Contains(screen)){
            if(glow==null)glow=Raster(photo,12);
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.DrawImage(glow,screen);
            Box(screen,Color.FromArgb(255-Number("glow")*255/100,7,9,13));
        }
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.InterpolationMode=scale>=1&&On("sharp")?InterpolationMode.NearestNeighbor:scale<1&&!dragging?InterpolationMode.HighQualityBilinear:InterpolationMode.Bilinear;
        g.DrawImage(photo,picture);
        if(reference!=null){
            int x=(int)(W*split);
            var left=new Rectangle(0,screen.Y,x,screen.Height);
            var keep=g.Save();g.SetClip(left,CombineMode.Intersect);Box(left,ink);
            other=Inside(reference,picture);g.DrawImage(reference,other);
            g.Restore(keep);
            int aWidth=Math.Min(x-24,258),bWidth=Math.Min(W-x-24,258);
            if(aWidth>=34)CompareLabel(new Rectangle(12,screen.Y+12,aWidth,27),"A",refTitle);
            if(bWidth>=34)CompareLabel(new Rectangle(W-bWidth-12,screen.Y+12,bWidth,27),"B",Path.GetFileName(file));
            Line(x-1,screen.Y,x-1,screen.Bottom,ink);Line(x,screen.Y,x,screen.Bottom,signal);
            var handle=new Rectangle(x-9,Center.Y-25,19,50);
            Plate(handle,true);Edge(handle,signal);
            for(int i=-1;i<=1;i++)Seam(x-1+i*4,Center.Y-8,16);
        }
        if(inspect&&screen.Contains(mouse)){
            var val=Pixel(mouse);
            if(val!=""){
                var r=new Rectangle(12,screen.Bottom-44,213,32);Well(r);
                Box(new Rectangle(r.X+7,r.Y+7,18,18),Rgb(Convert.ToInt32(val.Substring(1,6),16)));
                Label(val,new Rectangle(r.X+34,r.Y,178,32),light,mono);
            }
        }
        g.Restore(saved);
    }
    void CompareLabel(Rectangle area,string tag,string name){
        Well(area);var badge=new Rectangle(area.X+2,area.Y+2,26,23);
        Display(badge);DisplayText(badge,tag,dial);
        Label(name,new Rectangle(area.X+35,area.Y,area.Width-41,area.Height),light);
    }
    string Pixel(Point p){
        bool left=reference!=null&&p.X<(int)(W*split);
        var b=left?reference:photo;var r=left?other:picture;
        if(!r.Contains(p))return "";
        int x=(int)((long)(p.X-r.X)*b.Width/r.Width),y=(int)((long)(p.Y-r.Y)*b.Height/r.Height);
        return "#"+(b.GetPixel(x,y).ToArgb()&0xffffff).ToString("X6")+"   "+x+", "+y;
    }
    void Rotate(bool left){
        if(editing){edit.RotateFlip(left?RotateFlipType.Rotate270FlipNone:RotateFlipType.Rotate90FlipNone);if(wallMode){beforeWall=new Rectangle(0,0,edit.Width,edit.Height);restoreWidth="";}ResetCrop();return;}
        FullPixels();
        if(photo==reference)photo=(Bitmap)photo.Clone();
        photo.RotateFlip(left?RotateFlipType.Rotate270FlipNone:RotateFlipType.Rotate90FlipNone);
        if(gif!=null)gif.Rotate(left);
        native=photo.Size;
        if(glow!=null){glow.Dispose();glow=null;}
        Fit();Say("Rotated   ·   Ctrl+S to save a copy");
    }
    void Flip(bool vertical){
        var mode=vertical?RotateFlipType.RotateNoneFlipY:RotateFlipType.RotateNoneFlipX;
        if(editing){edit.RotateFlip(mode);Invalidate();return;}
        FullPixels();
        if(photo==reference)photo=(Bitmap)photo.Clone();
        photo.RotateFlip(mode);
        if(gif!=null)gif.Flip(vertical);
        if(glow!=null){glow.Dispose();glow=null;}
        Invalidate();Say(vertical?"Flipped vertically   ·   Ctrl+S to save a copy":"Flipped horizontally   ·   Ctrl+S to save a copy");
    }
    void TogglePin(){
        TopMost=!TopMost;
        Say(TopMost?"Always on top   ·   T to unpin":"Unpinned");
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct SHFILEOPSTRUCT {
        public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo;
        public ushort fFlags; public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle;
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
    void RecycleCurrent(){
        if(photo==null||pasted||editing||String.IsNullOrEmpty(file)||!File.Exists(file))return;
        string victim=file;
        var op=new SHFILEOPSTRUCT{hwnd=Handle,wFunc=3,pFrom=victim+"\0\0",fFlags=0x40|0x10|0x04};
        if(SHFileOperation(ref op)!=0||op.fAnyOperationsAborted){Say("Could not move to Recycle Bin");return;}
        var remaining=names.Where(n=>!String.Equals(n,victim,StringComparison.OrdinalIgnoreCase)).ToArray();
        if(remaining.Length==0){
            ReleasePictures();photo=null;file="";names=new string[0];current=0;
            Text="Still";ReleaseStartBuffer();Invalidate();
        }else{
            Request(remaining,Math.Min(current,remaining.Length-1));
        }
        Say("Moved to Recycle Bin");
    }
    void Reveal(){if(!pasted)Process.Start("explorer.exe","/select,\""+file+"\"");}
    void CopyPhoto(){
        if(editing){using(var b=Output())Clipboard.SetImage(b);}
        else{FullPixels();Clipboard.SetImage(photo);}Say("Image copied");
    }
    Rectangle restore;
    FormWindowState previous;
    void Maximise(){
        if(full)Fullscreen();else{MaximizedBounds=Screen.FromControl(this).WorkingArea;WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;}
    }
    void Fullscreen(){
        if(full){Bounds=restore;WindowState=previous;}
        else{previous=WindowState;WindowState=FormWindowState.Normal;restore=Bounds;Bounds=Screen.FromControl(this).Bounds;}
        full=!full;Invalidate();
    }

}
