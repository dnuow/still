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
    bool fit=true,inspect,dragging,dividing,showInfo,frameless;
    string metaFile;
    List<string[]> metaRows;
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
        int strip=ShowStrip&&!full&&!frameless?(int)(Number("rail")*.82):0;
        bool lower=cfg["strip"]=="Bottom";
        rail=new Rectangle(0,lower?H-bottom-strip:top,W,strip);
        screen=new Rectangle(0,top+(lower?0:strip),W,H-top-bottom-strip);
        // Keep the GPU child window inside the rim, including in frameless mode.
        var rim=WindowRim;
        screen.Intersect(new Rectangle(rim.Left,rim.Top,W-rim.Horizontal,H-rim.Vertical));
        if(fit)scale=Math.Min(cfg["shrink"]=="Fit"?1e5:1,Math.Min(screen.Width/(double)native.Width,screen.Height/(double)native.Height));
        int w=Math.Max(1,(int)Math.Round(scale*native.Width)),h=Math.Max(1,(int)Math.Round(scale*native.Height));
        int mx=Math.Max(0,(w-screen.Width)/2),my=Math.Max(0,(h-screen.Height)/2);
        dx=Limit(dx,-mx,mx);dy=Limit(dy,-my,my);
        picture=new Rectangle(Center.X+dx-w/2,Center.Y+dy-h/2,w,h);
    }
    void Zoom(double factor,Point focus){
        FullPixels();
        double next=Math.Min(48,Math.Max(.002,scale*factor));factor=next/scale;
        dx=(int)Math.Round((dx+Center.X-focus.X)*factor+focus.X-Center.X);
        dy=(int)Math.Round((dy+Center.Y-focus.Y)*factor+focus.Y-Center.Y);
        fit=false;scale=next;
        if(UseGpu&&gpuView.Visible){
            Arrange();PaintGpu(gpuView);
            if(!full&&!frameless)Invalidate(new Rectangle(0,H-bottom,W,bottom));
            return;
        }
        Invalidate();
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
        Box(screen,SurroundColour);
        if(cfg["mat"]=="Image glow"&&!picture.Contains(screen)){
            if(glow==null)glow=Raster(photo,12);
            g.InterpolationMode=liveResize?InterpolationMode.Bilinear:InterpolationMode.HighQualityBilinear;
            g.DrawImage(glow,screen);
            Box(screen,Color.FromArgb(255-Number("glow")*255/100,7,9,13));
        }
        g.PixelOffsetMode=PixelOffsetMode.Half;
        g.InterpolationMode=scale>=1&&On("sharp")?InterpolationMode.NearestNeighbor:scale<1&&!dragging&&!liveResize?InterpolationMode.HighQualityBilinear:InterpolationMode.Bilinear;
        g.DrawImage(photo,picture);
        if(scale>=8&&On("sharp")&&reference==null){
            g.PixelOffsetMode=PixelOffsetMode.Default;
            using(var gridPen=new Pen(Color.FromArgb(46,128,128,128))){
                int x0=Math.Max(1,(int)Math.Floor((screen.Left-picture.Left)/scale));
                int x1=Math.Min(native.Width,(int)Math.Ceiling((screen.Right-picture.Left)/scale));
                int y0=Math.Max(1,(int)Math.Floor((screen.Top-picture.Top)/scale));
                int y1=Math.Min(native.Height,(int)Math.Ceiling((screen.Bottom-picture.Top)/scale));
                int topY=Math.Max(screen.Top,picture.Top),botY=Math.Min(screen.Bottom,picture.Bottom);
                int leftX=Math.Max(screen.Left,picture.Left),rightX=Math.Min(screen.Right,picture.Right);
                for(int ix=x0;ix<x1;ix++){int gx=picture.Left+(int)Math.Round(ix*scale);g.DrawLine(gridPen,gx,topY,gx,botY);}
                for(int iy=y0;iy<y1;iy++){int gy=picture.Top+(int)Math.Round(iy*scale);g.DrawLine(gridPen,leftX,gy,rightX,gy);}
            }
        }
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
        if(showInfo&&reference==null)DrawInfoHud();
        g.Restore(saved);
    }
    static int Gcd(int a,int b){while(b!=0){int t=a%b;a=b;b=t;}return Math.Max(1,a);}
    void DrawInfoHud(){
        int gdiv=Gcd(native.Width,native.Height);
        int rw=native.Width/gdiv,rh=native.Height/gdiv;
        string ratio=rw<=32&&rh<=32?rw+":"+rh:((double)native.Width/native.Height).ToString("0.##")+":1";
        double mp=native.Width*(double)native.Height/1000000d;
        string fmt=pasted?"CLIP":Path.GetExtension(file).TrimStart('.').ToUpperInvariant();
        string sz=bytes==0?"—":bytes<1048576?Math.Ceiling(bytes/1024d)+" KB":(bytes/1048576d).ToString("0.00")+" MB";
        var rows=new List<string[]>{
            new[]{"FILE",pasted?"Clipboard":Path.GetFileName(file)},
            new[]{"SIZE",native.Width+" × "+native.Height+"   ("+mp.ToString("0.#")+" MP · "+ratio+")"},
            new[]{"DISK",sz+"   ·   "+fmt}
        };
        if(!pasted&&!String.IsNullOrEmpty(file)){
            string dir=Path.GetDirectoryName(file);
            rows.Add(new[]{"DIR",String.IsNullOrEmpty(dir)?"":Path.GetFileName(dir)==""?dir:Path.GetFileName(dir)});
            try{rows.Add(new[]{"DATE",File.GetLastWriteTime(file).ToString("dd MMM yyyy  HH:mm")});}catch(Exception){}
        }
        if(gif!=null)rows.Add(new[]{"GIF",gif.Count+T(" frames  ·  ")+gif.Delay+" ms  ·  "+gifSpeeds[gifSpeed]+"×"});
        if(!pasted&&metaFile!=file){metaFile=file;metaRows=ExtraFormats.ReadMeta(file);}
        if(!pasted&&metaRows!=null)foreach(var mr in metaRows)rows.Add(mr);
        int h=36+rows.Count*23,w=328;
        var box=new Rectangle(screen.X+14,screen.Y+14,Math.Min(w,screen.Width-28),h);
        for(int i=8;i>0;i-=2){var sh=Rectangle.Inflate(box,i/2,i/2);sh.Offset(0,2);Box(sh,Color.FromArgb(24,0,0,0));}
        Box(box,Color.FromArgb(236,Rgb(0x181a1e)));
        Plate(new Rectangle(box.X+1,box.Y+1,box.Width-2,24));
        Pilot(box.X+9,box.Y+10,true);
        Label("IMAGE INFO",new Rectangle(box.X+24,box.Y+1,box.Width-54,24),signal,micro);
        var close=new Rectangle(box.Right-23,box.Y+3,20,20);
        Glyph("exit",close.X+2,close.Y+2,close.Contains(mouse)?signal:muted);
        Hot(close,()=>{showInfo=false;Invalidate();},"Close   O / Esc");
        Edge(box,ink);
        Line(box.X+1,box.Y+1,box.Right-2,box.Y+1,Rgb(0x52555c));
        int y=box.Y+31;
        for(int i=0;i<rows.Count;i++){
            var r=rows[i];
            if(i>0)Line(box.X+10,y-2,box.Right-10,y-2,Color.FromArgb(44,Rgb(0x6b6f78)));
            Label(r[0],new Rectangle(box.X+10,y,44,21),signal,micro);
            Label(r[1],new Rectangle(box.X+56,y,box.Width-66,21),light,small,literal:true);
            y+=23;
        }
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
    // Mark coordinates describe pixel boundaries, including Width and Height.
    // Copy stroke arrays so history keeps its original coordinates.
    void TransformMarks(Func<Point,Point> map){
        for(int i=0;i<marks.Count;i++){
            var m=marks[i];
            if(m.points!=null)m.points=m.points.Select(map).ToArray();
            m.start=map(m.start);m.end=map(m.end);
            var a=map(m.rect.Location);var b=map(new Point(m.rect.Right,m.rect.Bottom));
            m.rect=new Rectangle(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Abs(a.X-b.X),Math.Abs(a.Y-b.Y));
            marks[i]=m;
        }
    }
    static void TransformBitmap(ref Bitmap bitmap,RotateFlipType mode){
#if LINUX
        // libgdiplus has inconsistent in-place transforms on alpha surfaces.
        LinuxImage.Transform(ref bitmap,mode);
#else
        bitmap.RotateFlip(mode);
#endif
    }
    void Rotate(bool left){
        if(editing){
            PushUndo();
            editTurns=(editTurns+(left?3:1))%4;
            // History rebuilds rotations first, so swap the reflection axes.
            bool fx=editFlipX;editFlipX=editFlipY;editFlipY=fx;
            DetachEdit();
            TransformMarks(p=>left?new Point(p.Y,edit.Width-p.X):new Point(edit.Height-p.Y,p.X));
            TransformBitmap(ref edit,left?RotateFlipType.Rotate270FlipNone:RotateFlipType.Rotate90FlipNone);
            DropEditCaches();
            if(wallMode){beforeWall=new Rectangle(0,0,edit.Width,edit.Height);restoreWidth="";}
            ResetCrop();return;
        }
        FullPixels();
        if(photo==reference)photo=(Bitmap)photo.Clone();
        TransformBitmap(ref photo,left?RotateFlipType.Rotate270FlipNone:RotateFlipType.Rotate90FlipNone);
        photoVer++;
        if(gif!=null)gif.Rotate(left);
        native=photo.Size;
        if(glow!=null){glow.Dispose();glow=null;}
        Fit();Say("Rotated   ·   Ctrl+S to save a copy");
    }
    void Flip(bool vertical){
        var mode=vertical?RotateFlipType.RotateNoneFlipY:RotateFlipType.RotateNoneFlipX;
        if(editing){
            PushUndo();
            if(vertical)editFlipY=!editFlipY;else editFlipX=!editFlipX;
            DetachEdit();
            TransformMarks(p=>vertical?new Point(p.X,edit.Height-p.Y):new Point(edit.Width-p.X,p.Y));
            straighten=-straighten;
            TransformBitmap(ref edit,mode);DropEditCaches();Invalidate();return;
        }
        FullPixels();
        if(photo==reference)photo=(Bitmap)photo.Clone();
        TransformBitmap(ref photo,mode);
        photoVer++;
        if(gif!=null)gif.Flip(vertical);
        if(glow!=null){glow.Dispose();glow=null;}
        Invalidate();Say(vertical?"Flipped vertically   ·   Ctrl+S to save a copy":"Flipped horizontally   ·   Ctrl+S to save a copy");
    }
    void TogglePin(){
        TopMost=!TopMost;
        Say(TopMost?"Always on top   ·   T to unpin":"Unpinned");
    }
    void ToggleFrameless(){
        if(full)Fullscreen();
        frameless=!frameless;
        Say(frameless?"Frameless mode   ·   M or Esc to exit":"Bars restored");
        Invalidate();
    }
    void SaveCleanCopy(string ext,bool stripLabel){
        if(photo==null||gallery||editing)return;
        FullPixels();
        string dir=pasted||String.IsNullOrEmpty(file)?Environment.GetFolderPath(Environment.SpecialFolder.MyPictures):Path.GetDirectoryName(file);
        string stem=String.IsNullOrEmpty(file)?"Still":Path.GetFileNameWithoutExtension(file);
        string basePath=Path.Combine(dir,stem+(stripLabel?" - clean":""));
        string dest=basePath+ext;
        for(int n=2;File.Exists(dest)||Directory.Exists(dest);n++)dest=basePath+" ("+n+")"+ext;
        if(ext==".jpg"){
            using(var flat=new Bitmap(photo.Width,photo.Height,PixelFormat.Format24bppRgb)){
                using(var c=Graphics.FromImage(flat)){c.Clear(Color.White);c.DrawImageUnscaled(photo,0,0);}
                Write(flat,dest);
            }
        }else Write(photo,dest);
        Say(T("Saved ")+Path.GetFileName(dest)+T("   (no EXIF)"));
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct SHFILEOPSTRUCT {
        public IntPtr hwnd; public uint wFunc; public string pFrom; public string pTo;
        public ushort fFlags; public bool fAnyOperationsAborted; public IntPtr hNameMappings; public string lpszProgressTitle;
    }

#if LINUX

#else
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern int SHFileOperation(ref SHFILEOPSTRUCT op);
#endif

    void RenameCurrent(){
        if(photo==null||pasted||editing||String.IsNullOrEmpty(file)||!File.Exists(file))return;
        string dir=Path.GetDirectoryName(file),ext=Path.GetExtension(file),stem=Path.GetFileNameWithoutExtension(file);
        using(var dlg=new Form{Text=T("Rename"),FormBorderStyle=FormBorderStyle.FixedDialog,StartPosition=FormStartPosition.CenterParent,
            ClientSize=new Size(360,104),MaximizeBox=false,MinimizeBox=false,BackColor=Rgb(0x212327),ForeColor=light,Font=font}){
            var lbl=new Label{Text=T("New name (")+ext+")",Left=14,Top=12,Width=332,Height=18,ForeColor=muted};
            var box=new TextBox{Text=stem,Left=14,Top=34,Width=332,BackColor=Rgb(0x141619),ForeColor=light,BorderStyle=BorderStyle.FixedSingle};
            var ok=new Button{Text=T("Rename"),DialogResult=DialogResult.OK,Left=192,Top=66,Width=74,Height=26,FlatStyle=FlatStyle.Flat,BackColor=Rgb(0x30333a),ForeColor=light};
            var cancel=new Button{Text=T("Cancel"),DialogResult=DialogResult.Cancel,Left=272,Top=66,Width=74,Height=26,FlatStyle=FlatStyle.Flat,BackColor=Rgb(0x282a30),ForeColor=muted};
            ok.FlatAppearance.BorderColor=signal;cancel.FlatAppearance.BorderColor=Rgb(0x3f424a);
            dlg.Controls.AddRange(new Control[]{lbl,box,ok,cancel});
            dlg.AcceptButton=ok;dlg.CancelButton=cancel;
            if(dlg.ShowDialog(this)!=DialogResult.OK)return;
            string nextStem=box.Text.Trim();
            if(nextStem.Length==0||nextStem==stem)return;
            if(nextStem.IndexOfAny(Path.GetInvalidFileNameChars())>=0){Say("Invalid filename characters");return;}
            string target=Path.Combine(dir,nextStem+ext);
            if(File.Exists(target)){Say("A file with that name already exists");return;}
            string old=file;
            File.Move(old,target);
            if(backPicks!=null)backPicks=backPicks.Select(p=>PathComparer.Equals(p,old)?target:p).ToArray();
            if(backSheet!=null)backSheet=backSheet.Select(p=>String.Equals(p,old,PathComparison)?target:p).ToArray();
            DropAhead();ClearThumbs();tileVersion++;
            file=target;
            if(current>=0&&current<names.Length)names[current]=target;
            int fi=favourites.IndexOf(old);if(fi>=0){favourites[fi]=target;Store("favourites",favourites);}
            int ri=recent.IndexOf(old);if(ri>=0){recent[ri]=target;Store("recent",recent);}
            Text="Still — "+Path.GetFileName(target);
            Say(T("Renamed to ")+Path.GetFileName(target));
        }
    }
    string lastTransferDir;
    static string UniqueDest(string dir,string fileName){
        string stem=Path.GetFileNameWithoutExtension(fileName),ext=Path.GetExtension(fileName);
        string dest=Path.Combine(dir,fileName);
        for(int n=2;File.Exists(dest)||Directory.Exists(dest);n++)dest=Path.Combine(dir,stem+" ("+n+")"+ext);
        return dest;
    }
    void TransferCurrent(bool move){
        if(photo==null||pasted||editing||String.IsNullOrEmpty(file)||!File.Exists(file))return;
        string initial=!String.IsNullOrEmpty(lastTransferDir)&&Directory.Exists(lastTransferDir)?lastTransferDir:Path.GetDirectoryName(file);
        string dir=FolderPicker.Show(this,T(move?"Move image to folder":"Copy image to folder"),initial);
        if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir))return;
        lastTransferDir=dir;
        string src=file,dest=UniqueDest(dir,Path.GetFileName(src));
        if(String.Equals(Path.GetDirectoryName(src),dir,PathComparison)&&move){Say("Already in that folder");return;}
        if(move){
            File.Move(src,dest);
            ForgetPaths(new[]{src});
            int fi=favourites.IndexOf(src);if(fi>=0){favourites[fi]=dest;Store("favourites",favourites);}
            int ri=recent.IndexOf(src);if(ri>=0){recent[ri]=dest;Store("recent",recent);}
            var remaining=names.Where(n=>!String.Equals(n,src,PathComparison)).ToArray();
            if(remaining.Length==0){
                StopSlide();ReleasePictures();photo=glow=reference=edit=null;file="";names=new string[0];current=0;
                Text="Still";ReleaseStartBuffer();Invalidate();
            }else Request(remaining,Math.Min(current,remaining.Length-1));
            Say(T("Moved to ")+Path.GetFileName(dir));
        }else{
            File.Copy(src,dest,false);
            Say(T("Copied to ")+Path.GetFileName(dir));
        }
    }
    void RecycleCurrent(){
        if(photo==null||pasted||editing||String.IsNullOrEmpty(file)||!File.Exists(file))return;
        string victim=file;
        var op=new SHFILEOPSTRUCT{hwnd=Handle,wFunc=3,pFrom=victim+"\0\0",fFlags=0x40|0x10|0x04};
        if(SHFileOperation(ref op)!=0||op.fAnyOperationsAborted){Say("Could not move to Recycle Bin");return;}
        ForgetPaths(new[]{victim});
        var remaining=names.Where(n=>!String.Equals(n,victim,PathComparison)).ToArray();
        if(remaining.Length==0){
            StopSlide();ReleasePictures();photo=glow=reference=edit=null;file="";names=new string[0];current=0;
            Text="Still";ReleaseStartBuffer();Invalidate();
        }else{
            Request(remaining,Math.Min(current,remaining.Length-1));
        }
        Say("Moved to Recycle Bin");
    }

#if LINUX
    void Reveal(){if(!pasted)RunDesktop("xdg-open",Path.GetDirectoryName(file));}
#else
    void Reveal(){if(!pasted)Process.Start("explorer.exe","/select,\""+file+"\"");}
#endif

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
        if(full){Bounds=FitWindow(restore,Screen.FromRectangle(restore).WorkingArea);WindowState=previous;}
        else{var monitor=Screen.FromControl(this);previous=WindowState;WindowState=FormWindowState.Normal;restore=Bounds;Bounds=monitor.Bounds;}
        full=!full;Invalidate();
    }

}
