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
    Color wallFill=Rgb(0x0d0e10);
    struct EditSnap {
        public Color fill;
        public Rectangle crop;
        public int pixelLevel,blurLevel,ratio,bright,contrast,saturation,temp,sharpen,vignette,straighten,turns;
        public bool flipX,flipY,contain,wall;
        public Rectangle beforeWall;
        public string restoreWidth,look;
        public string widthText;
        public EditMark[] marks;
    }
    Bitmap edit,editWork,editSharp,histSample;
    int editSharpVal=-1;
    Rectangle page,crop,startCrop,markRect;
    Point anchor,markStart,markEnd;
    bool wallMode,contain,moving,sizing,editFlipX,editFlipY,saveJpg;
    Rectangle beforeWall;string restoreWidth;
    int bright,contrast,saturation,temp,sharpen,vignette,straighten,ratio,editTurns,wallTarget,wallMonitor=-1,editTab;
    Color drawingInk=EditorFx.InkColors[0];
    EditTool editTool=EditTool.Crop;
    string widthText="",activeLook="";
    readonly List<EditMark> marks=new List<EditMark>();
    readonly List<Point> strokeDraft=new List<Point>();
    readonly List<EditSnap> undoStack=new List<EditSnap>(),redoStack=new List<EditSnap>();
    EditSnap? pendingSnap;
    int[] histL,histR,histG,histB;
    int histMax;
    string histKey;
    static readonly string[] ratios={"Free","Original","1:1","16:9","4:3","9:16"};
    static readonly string[] lookNames={"Neutral","Vivid","Warm","Cool","Noir","Fade"};
    static readonly int[][] lookVals={
        new[]{0,0,0,0,0,0},
        new[]{4,16,26,6,18,10},
        new[]{5,8,12,32,0,14},
        new[]{2,10,-8,-30,0,12},
        new[]{-4,28,-100,0,22,35},
        new[]{10,-16,-22,10,0,18}
    };
    EditSnap CaptureEdit(){
        return new EditSnap{
            pixelLevel=pixelLevel,blurLevel=blurLevel,crop=crop,ratio=ratio,bright=bright,contrast=contrast,saturation=saturation,temp=temp,
            sharpen=sharpen,vignette=vignette,straighten=straighten,
            turns=editTurns,flipX=editFlipX,flipY=editFlipY,widthText=widthText,
            marks=marks.ToArray(),fill=wallFill,contain=contain,wall=wallMode,beforeWall=beforeWall,restoreWidth=restoreWidth,look=activeLook
        };
    }
    void PushUndo(EditSnap? snap=null){
        undoStack.Add(snap??CaptureEdit());
        if(undoStack.Count>40)undoStack.RemoveAt(0);
        redoStack.Clear();
    }
    void DropEditCaches(){
        if(editWork!=null&&editWork!=edit){editWork.Dispose();}editWork=null;
        if(editSharp!=null){editSharp.Dispose();editSharp=null;}editSharpVal=-1;
        DropHistogram();
    }
    void EnsureWorkPreview(){
        if(edit==null)return;
        if(editWork==null){
            editWork=Math.Max(edit.Width,edit.Height)>1400?Raster(edit,1400):edit;
        }
        if(sharpen>0){
            if(editSharp==null||editSharpVal!=sharpen){
                if(editSharp!=null)editSharp.Dispose();
                editSharp=(Bitmap)editWork.Clone();
                EditorFx.ApplySharpen(editSharp,sharpen);
                editSharpVal=sharpen;
            }
        }else if(editSharp!=null){editSharp.Dispose();editSharp=null;editSharpVal=-1;}
    }
    // Borrow an unchanged source until a destructive rotation or flip.
    Bitmap editSource;
    void ReleaseEditPixels(){
        DropEditCaches();
        if(edit!=null&&edit!=editSource)edit.Dispose();
        if(editSource!=null&&editSource!=photo)editSource.Dispose();
        edit=editSource=null;
    }
    void DetachEdit(){
        DropEditCaches();
        if(edit==editSource)edit=(Bitmap)editSource.Clone();
    }
    void RebuildEditBitmap(){
        DropEditCaches();
        if(edit!=null&&edit!=editSource)edit.Dispose();
        edit=editSource;
        if(editTurns!=0||editFlipX||editFlipY)DetachEdit();
        int t=((editTurns%4)+4)%4;
        if(t==1)TransformBitmap(ref edit,RotateFlipType.Rotate90FlipNone);
        else if(t==2)TransformBitmap(ref edit,RotateFlipType.Rotate180FlipNone);
        else if(t==3)TransformBitmap(ref edit,RotateFlipType.Rotate270FlipNone);
        if(editFlipX)TransformBitmap(ref edit,RotateFlipType.RotateNoneFlipX);
        if(editFlipY)TransformBitmap(ref edit,RotateFlipType.RotateNoneFlipY);
    }
    void RestoreEdit(EditSnap s){
        bool geom=s.turns!=editTurns||s.flipX!=editFlipX||s.flipY!=editFlipY;
        editTurns=s.turns;editFlipX=s.flipX;editFlipY=s.flipY;
        if(geom)RebuildEditBitmap();
        pixelLevel=s.pixelLevel;blurLevel=s.blurLevel;crop=s.crop;ratio=s.ratio;bright=s.bright;contrast=s.contrast;saturation=s.saturation;temp=s.temp;
        sharpen=s.sharpen;vignette=s.vignette;straighten=s.straighten;
        widthText=s.widthText??"";activeLook=s.look??"";
        wallFill=s.fill;contain=s.contain;wallMode=s.wall;beforeWall=s.beforeWall;restoreWidth=s.restoreWidth;
        marks.Clear();if(s.marks!=null)marks.AddRange(s.marks);
        histKey=null;
        Invalidate();
    }
    void UndoEdit(){
        if(!editing||undoStack.Count==0)return;
        redoStack.Add(CaptureEdit());
        var prev=undoStack[undoStack.Count-1];
        undoStack.RemoveAt(undoStack.Count-1);
        RestoreEdit(prev);
        Say("Undo");
    }
    void RedoEdit(){
        if(!editing||redoStack.Count==0)return;
        undoStack.Add(CaptureEdit());
        var next=redoStack[redoStack.Count-1];
        redoStack.RemoveAt(redoStack.Count-1);
        RestoreEdit(next);
        Say("Redo");
    }
    void DropHistogram(){
        if(histSample!=null){histSample.Dispose();histSample=null;}
        histKey=null;
    }
    void ApplyLook(int idx){
        PushUndo();
        var v=lookVals[idx];
        bright=v[0];contrast=v[1];saturation=v[2];temp=v[3];sharpen=v[4];vignette=v[5];
        activeLook=lookNames[idx];
        Invalidate();
    }
    void Editor(bool wall){
        if(full)Fullscreen();frameless=false;StopSlide();if(gifTimer!=null)gifTimer.Stop();serial++;busy=false;requested=-1;
        if(!editing){
            DropAhead();ClearThumbs();tileVersion++;
            editSource=preview?ReadOriginal():photo;
            edit=editSource;editing=true;
            pixelLevel=blurLevel=DefaultFilterLevel;
            bright=contrast=saturation=temp=sharpen=vignette=straighten=ratio=editTurns=editTab=0;
            wallFill=ink;contain=editFlipX=editFlipY=false;wallMonitor=-1;editTool=EditTool.Crop;activeLook="";
            string ext=pasted||String.IsNullOrEmpty(file)?"":Path.GetExtension(file).ToLowerInvariant();
            saveJpg=ext==".jpg"||ext==".jpeg";
            marks.Clear();strokeDraft.Clear();markRect=Rectangle.Empty;undoStack.Clear();redoStack.Clear();pendingSnap=null;
            DropEditCaches();
            wallMode=false;ResetCrop();
        }
        if(wall==wallMode)return;
        wallMode=wall;
        if(wall){beforeWall=crop;restoreWidth=widthText;editTab=0;ResetCrop();}
        else{crop=beforeWall;widthText=restoreWidth;Invalidate();}
    }
    void LeaveEdit(bool discard){
        if(!editing)return;
        adjusting=null;beforeTone=false;editTool=EditTool.Crop;markRect=Rectangle.Empty;pendingSnap=null;
        marks.Clear();strokeDraft.Clear();undoStack.Clear();redoStack.Clear();
        ReleaseEditPixels();editing=false;sizing=false;dragging=false;
        SyncGifTimer();
        Invalidate();
    }
    Size DesktopSize{
        get{
            var all=Screen.AllScreens;
            if(wallMonitor>=0&&wallTarget!=1){
                var s=all.FirstOrDefault(m=>m.DeviceName==wallDevice);
                if(s!=null)return PhysicalBounds(s).Size;
            }
            return PhysicalBounds(Screen.PrimaryScreen).Size;
        }
    }
    [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitorID,[MarshalAs(UnmanagedType.LPWStr)]string wallpaper);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitorID);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetMonitorDevicePathAt(uint monitorIndex);
        uint GetMonitorDevicePathCount();
        void GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)]string id,out MonitorRect rect);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct MonitorRect { public int left,top,right,bottom; }
    string wallDevice;
    static bool SetMonitorWallpaper(string device,string path){
        try{
            var dw=(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
            try{
                uint count=dw.GetMonitorDevicePathCount();
                var target=Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==device);
                if(target==null)return false;
                for(uint i=0;i<count;i++){
                    var id=dw.GetMonitorDevicePathAt(i);
                    if(String.IsNullOrEmpty(id))continue;
                    MonitorRect r;dw.GetMonitorRECT(id,out r);
                    if(Rectangle.FromLTRB(r.left,r.top,r.right,r.bottom)!=PhysicalBounds(target))continue;
                    dw.SetWallpaper(id,path);
                    return true;
                }
                return false;
            }finally{Marshal.ReleaseComObject(dw);}
        }catch(Exception){return false;}
    }
    double Aspect{
        get{return wallMode?(double)DesktopSize.Width/DesktopSize.Height:new[]{0.0,(double)edit.Width/edit.Height,1,16d/9,4d/3,9d/16}[ratio];}
    }
    void ResetCrop(){
        widthText="";sizing=false;crop=new Rectangle(0,0,edit.Width,edit.Height);
        if(Aspect>0&&!(wallMode&&contain)){
            int w=Math.Max(1,(int)Math.Round(Math.Min(edit.Width,edit.Height*Aspect))),h=Math.Max(1,(int)Math.Round(Math.Min(edit.Height,edit.Width/Aspect)));
            crop=new Rectangle((edit.Width-w)/2,(edit.Height-h)/2,w,h);
        }
        Invalidate();
    }
    ImageAttributes Tone(){
        float c=1+contrast/100f,s=1+saturation/100f,t=(1-c)/2+bright/100f;
        float wr=temp/500f,wg=wr*.2f,wb=-wr;
        float r=.2126f*(1-s),gr=.7152f*(1-s),b=.0722f*(1-s);
        var m=new ColorMatrix(new[]{
            new[]{(r+s)*c,r*c,r*c,0f,0f},new[]{gr*c,(gr+s)*c,gr*c,0f,0f},
            new[]{b*c,b*c,(b+s)*c,0f,0f},new[]{0f,0f,0f,1f,0f},new[]{t+wr,t+wg,t+wb,0f,1f}
        });
        var a=new ImageAttributes();a.SetColorMatrix(m);a.SetWrapMode(WrapMode.TileFlipXY);return a;
    }
    Size OutputSize(){
        if(wallMode)return DesktopSize;
        if(widthText.Length==0)return crop.Size;
        int width;if(!int.TryParse(widthText,out width)||width<=0||width>32768)return Size.Empty;
        var height=Math.Max(1,Math.Round(width*(double)crop.Height/crop.Width));
        if(height>32768||height*width>100000000)return Size.Empty;
        return new Size(width,(int)height);
    }
    void DrawStraightened(Graphics p,Bitmap src,Rectangle dest,Rectangle srcCrop,ImageAttributes attr){
        if(straighten==0){
            p.DrawImage(src,dest,srcCrop.X,srcCrop.Y,srcCrop.Width,srcCrop.Height,GraphicsUnit.Pixel,attr);
            return;
        }
        var state=p.Save();
        p.SetClip(dest,CombineMode.Intersect);
        // Crop is a viewport into the straightened image. Always rotate about
        // the original centre, including when sampling a filtered selection.
        p.TranslateTransform(dest.X,dest.Y);
        p.ScaleTransform((float)dest.Width/srcCrop.Width,(float)dest.Height/srcCrop.Height);
        p.TranslateTransform(-srcCrop.X,-srcCrop.Y);
        float cx=src.Width/2f,cy=src.Height/2f;
        float sc=EditorFx.StraightenScale(src.Width,src.Height,straighten);
        p.TranslateTransform(cx,cy);
        p.RotateTransform(straighten);
        p.ScaleTransform(sc,sc);
        p.TranslateTransform(-cx,-cy);
        p.DrawImage(src,new Rectangle(0,0,src.Width,src.Height),0,0,src.Width,src.Height,GraphicsUnit.Pixel,attr);
        p.Restore(state);
    }
    // Bound mosaic scratch space to 256 x 256, even on large originals.
    void PaintMarks(Graphics target,Rectangle area,Rectangle dest,ImageAttributes tone){
        foreach(var m in marks){
            if(IsFilter(m.kind))FilterSelection(target,m.rect,area,dest,tone,m.kind);
            else if(m.kind!=EditTool.Redact)EditorFx.DrawMark(target,m,area,dest,edit,tone);
        }
    }
    const int DefaultFilterLevel=3;
    static readonly int[] filterSteps={2,4,8,12,16,24,32,48,64,96,128};
    static readonly int[] blurSteps={2,3,4,6,8,10,12,16,20,24,32};
    int pixelLevel=DefaultFilterLevel,blurLevel=DefaultFilterLevel;
    void FilterSlider(int y){
        bool blur=editTool==EditTool.Blur;
        int level=blur?blurLevel:pixelLevel;
        string label=blur?Local("Blur strength","Força do desfoque","ぼかしの強さ")
            :Local("Pixelate strength","Força da pixelização","モザイクの強さ");
        Adjust(y,label,level,n=>{if(blur)blurLevel=n;else pixelLevel=n;},0,filterSteps.Length-1,"",true);
    }
    static bool IsFilter(EditTool tool){return tool==EditTool.Pixelate||tool==EditTool.Blur;}
    void FilterSelection(Graphics target,Rectangle rect,Rectangle area,Rectangle dest,ImageAttributes tone,EditTool tool){
        rect.Intersect(area);
        if(rect.Width<=0||rect.Height<=0)return;
        int extent=Math.Max(rect.Width,rect.Height);
        int step=Math.Max(tool==EditTool.Blur?6:12,(extent+255)/256);
        // Keep the original adaptive size at level 4 and bound temporary buffers.
        int scaledStep=tool==EditTool.Blur?(step*blurSteps[blurLevel]+3)/6:(step*filterSteps[pixelLevel]+6)/12;
        step=Math.Max((extent+511)/512,scaledStep);
        int w=(rect.Width+step-1)/step,h=(rect.Height+step-1)/step;
        using(var tiles=new Bitmap(w,h,PixelFormat.Format32bppPArgb)){
            using(var p=Graphics.FromImage(tiles)){
                p.InterpolationMode=InterpolationMode.HighQualityBilinear;
                p.PixelOffsetMode=PixelOffsetMode.Half;
                p.ScaleTransform((float)w/rect.Width,(float)h/rect.Height);
                p.TranslateTransform(-rect.X,-rect.Y);
                DrawStraightened(p,edit,area,area,tone);
            }
            double sx=(double)dest.Width/area.Width,sy=(double)dest.Height/area.Height;
            var box=Rectangle.FromLTRB(dest.X+(int)Math.Floor((rect.Left-area.Left)*sx),
                dest.Y+(int)Math.Floor((rect.Top-area.Top)*sy),
                dest.X+(int)Math.Ceiling((rect.Right-area.Left)*sx),
                dest.Y+(int)Math.Ceiling((rect.Bottom-area.Top)*sy));
            var state=target.Save();
            try{
                if(tool==EditTool.Blur){
                    EditorFx.BlurSelection(tiles);
                    target.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    target.PixelOffsetMode=PixelOffsetMode.Half;
                    using(var edges=new ImageAttributes()){
                        edges.SetWrapMode(WrapMode.TileFlipXY);
                        target.DrawImage(tiles,box,0,0,w,h,GraphicsUnit.Pixel,edges);
                    }
                    return;
                }
#if LINUX
                // libgdiplus interpolates scaled image rectangles even in nearest mode.
                target.SmoothingMode=SmoothingMode.None;
                target.PixelOffsetMode=PixelOffsetMode.Default;
                using(var brush=new SolidBrush(Color.Black)){
                    for(int y=0;y<h;y++)for(int x=0;x<w;x++){
                        int l=x*box.Width/w,t=y*box.Height/h;
                        brush.Color=tiles.GetPixel(x,y);
                        target.FillRectangle(brush,box.X+l,box.Y+t,(x+1)*box.Width/w-l,(y+1)*box.Height/h-t);
                    }
                }
#else
                target.InterpolationMode=InterpolationMode.NearestNeighbor;
                target.PixelOffsetMode=PixelOffsetMode.Half;
                target.DrawImage(tiles,box,0,0,w,h,GraphicsUnit.Pixel);
#endif
            }finally{target.Restore(state);}
        }
    }
    Bitmap Output(){
        var size=OutputSize();
        if(size.IsEmpty)throw new IOException("Choose a smaller, positive width");
        var dest=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppPArgb);
        var r=new Rectangle(Point.Empty,size);
        using(var p=Graphics.FromImage(dest))using(var a=Tone()){
            if(wallMode){p.Clear(contain?wallFill:ink);if(contain)r=Inside(edit,r);}
            p.InterpolationMode=InterpolationMode.HighQualityBicubic;p.PixelOffsetMode=PixelOffsetMode.Half;
            DrawStraightened(p,edit,r,crop,a);
            if(vignette>0)EditorFx.ApplyVignette(p,r,vignette);
            PaintMarks(p,crop,r,a);
        }
        if(sharpen>0)EditorFx.ApplySharpen(dest,sharpen);
        if(marks.Any(m=>m.kind==EditTool.Redact))
            using(var p=Graphics.FromImage(dest))
                foreach(var m in marks)if(m.kind==EditTool.Redact)EditorFx.DrawMark(p,m,crop,r,edit,null);
        return dest;
    }
    void Write(Bitmap b,string dest,int quality=0){
        string ext=Path.GetExtension(dest).ToLowerInvariant();
        string tmp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                if(ext==".png")b.Save(output,ImageFormat.Png);
                else if(ext==".jpg"||ext==".jpeg"){
                    using(var args=new EncoderParameters(1)){
                        int limit=quality==0?Number("jpeg"):quality;
                        args.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,(long)(smart?SmartQuality(b,limit):limit));
                        b.Save(output,ImageCodecInfo.GetImageEncoders().First(x=>x.FormatID==ImageFormat.Jpeg.Guid),args);
                    }
                }else throw new IOException("Choose PNG or JPEG");
            }
            File.Move(tmp,dest);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
    }
    static object WaitWinRt(object op,Type opType){
        var infoType=Type.GetType("Windows.Foundation.IAsyncInfo, Windows.Foundation, ContentType=WindowsRuntime");
        if(infoType==null)throw new PlatformNotSupportedException("Windows Runtime unavailable");
        var statusProp=infoType.GetProperty("Status");
        while((int)statusProp.GetValue(op,null)==0)Thread.Sleep(10);
        int st=(int)statusProp.GetValue(op,null);
        if(st!=1){
            var err=infoType.GetProperty("ErrorCode").GetValue(op,null) as Exception;
            throw err??new IOException("Lock screen update failed ("+st+")");
        }
        return opType.GetMethod("GetResults").Invoke(op,null);
    }
    static void SetLockScreen(string path){
        var sf=Type.GetType("Windows.Storage.StorageFile, Windows.Storage, ContentType=WindowsRuntime");
        var ls=Type.GetType("Windows.System.UserProfile.LockScreen, Windows.System.UserProfile, ContentType=WindowsRuntime");
        if(sf==null||ls==null)throw new PlatformNotSupportedException("Lock screen API requires Windows 10 or newer");
        var openMethod=sf.GetMethod("GetFileFromPathAsync",new[]{typeof(string)});
        var fileObj=WaitWinRt(openMethod.Invoke(null,new object[]{path}),openMethod.ReturnType);
        var setMethod=ls.GetMethod("SetImageFileAsync");
        WaitWinRt(setMethod.Invoke(null,new[]{fileObj}),setMethod.ReturnType);
    }
    void QuickSaveEdit(){
        if(!editing||wallMode)return;
        string dir=pasted||String.IsNullOrEmpty(file)?Environment.GetFolderPath(Environment.SpecialFolder.MyPictures):Path.GetDirectoryName(file);
        string stem=String.IsNullOrEmpty(file)?"Still":Path.GetFileNameWithoutExtension(file);
        string ext=saveJpg?".jpg":".png";
        string dest=UniqueDest(dir,stem+" - edit"+ext);
        using(var b=Output()){
            if(saveJpg){
                using(var flat=new Bitmap(b.Width,b.Height,PixelFormat.Format24bppRgb)){
                    using(var c=Graphics.FromImage(flat)){c.Clear(Color.White);c.DrawImageUnscaled(b,0,0);}
                    Write(flat,dest);
                }
            }else Write(b,dest);
        }
        Say(T("Saved ")+Path.GetFileName(dest));
    }
    void SaveCopy(){
        if(editing&&wallMode){
            Directory.CreateDirectory(data);
            var path=Path.Combine(data,(wallTarget==1?"LockScreen-":"Wallpaper-")+Guid.NewGuid().ToString("N")+".jpg");
            using(var b=Output())Write(b,path);
#if LINUX && !TEST
            SetLinuxBackground(path);
#elif !TEST
            if(wallTarget==0||wallTarget==2){
                if(wallMonitor>=0){
                    if(!SetMonitorWallpaper(wallDevice,path))throw new IOException("Selected display unavailable. Choose a display again.");
                }else if(!SystemParametersInfoW(20,0,path,3))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
            if(wallTarget==1||wallTarget==2)SetLockScreen(path);
#endif
            string scope=wallTarget!=1&&wallMonitor>=0?T(" (Display ")+(wallMonitor+1)+")":"";
            Say(wallTarget==0?T("Wallpaper applied")+scope:wallTarget==1?"Lock screen applied":T("Desktop & lock screen applied")+scope);return;
        }
        using(var d=new SaveFileDialog{Title=T("Save a copy"),Filter="PNG|*.png|JPEG|*.jpg",FilterIndex=saveJpg?2:1,AddExtension=true,OverwritePrompt=false,
            FileName=(String.IsNullOrEmpty(file)?"Still":Path.GetFileNameWithoutExtension(file))+" - copy",InitialDirectory=pasted||String.IsNullOrEmpty(file)?Environment.GetFolderPath(Environment.SpecialFolder.MyPictures):Path.GetDirectoryName(file)}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            if(File.Exists(d.FileName)){Say("Choose a new filename");return;}
            if(editing){using(var b=Output())Write(b,d.FileName);}else{FullPixels();Write(photo,d.FileName);}
            Say(T("Saved ")+Path.GetFileName(d.FileName));
        }
    }
    Rectangle MapToPage(Rectangle box){
        return new Rectangle(page.X+(int)((long)box.X*page.Width/edit.Width),page.Y+(int)((long)box.Y*page.Height/edit.Height),
             Math.Max(1,(int)((long)box.Width*page.Width/edit.Width)),Math.Max(1,(int)((long)box.Height*page.Height/edit.Height)));
    }
    Rectangle Frame{get{return MapToPage(crop);}}
    Point ToImage(Point p){
        return new Point(Limit((int)Math.Round((p.X-page.X)*(double)edit.Width/page.Width),0,edit.Width),
            Limit((int)Math.Round((p.Y-page.Y)*(double)edit.Height/page.Height),0,edit.Height));
    }
    void BeginCrop(Point p){
        if(!page.Contains(p))return;
        if(editTool!=EditTool.Crop){
            dragging=true;Capture=true;anchor=ToImage(p);
            markStart=markEnd=anchor;markRect=Rectangle.Empty;
            strokeDraft.Clear();if(editTool==EditTool.Draw)strokeDraft.Add(anchor);
            return;
        }
        if(wallMode&&contain)return;
        pendingSnap=CaptureEdit();
        dragging=true;Capture=true;startCrop=crop;anchor=ToImage(p);
        var f=Frame;
        moving=f.Contains(p)&&!(ratio==0&&!wallMode&&crop.Size==edit.Size);
        if(Math.Min(Math.Abs(p.X-f.Left),Math.Abs(p.X-f.Right))<13&&Math.Min(Math.Abs(p.Y-f.Top),Math.Abs(p.Y-f.Bottom))<13){
            moving=false;anchor=new Point(p.X<f.X+f.Width/2?crop.Right:crop.Left,p.Y<f.Y+f.Height/2?crop.Bottom:crop.Top);
        }
    }
    void DragCrop(Point point){
        var q=ToImage(point);
        if(editTool!=EditTool.Crop){
            markEnd=q;
            if(editTool==EditTool.Draw){
                var last=strokeDraft.Count>0?strokeDraft[strokeDraft.Count-1]:q;
                if(Math.Abs(q.X-last.X)+Math.Abs(q.Y-last.Y)>=2)strokeDraft.Add(q);
            }else{
                markRect=new Rectangle(Math.Min(anchor.X,q.X),Math.Min(anchor.Y,q.Y),Math.Abs(q.X-anchor.X),Math.Abs(q.Y-anchor.Y));
            }
            Invalidate();return;
        }
        if(moving){
            crop.X=Limit(startCrop.X+q.X-anchor.X,0,edit.Width-crop.Width);
            crop.Y=Limit(startCrop.Y+q.Y-anchor.Y,0,edit.Height-crop.Height);
        }else{
            int w=Math.Abs(q.X-anchor.X),h=Math.Abs(q.Y-anchor.Y);
            if(Aspect>0){w=(int)Math.Min(w,h*Aspect);h=(int)Math.Round(w/Aspect);}
            if(w<1||h<1)return;
            crop=new Rectangle(q.X<anchor.X?anchor.X-w:anchor.X,q.Y<anchor.Y?anchor.Y-h:anchor.Y,w,h);
        }
        Invalidate();
    }
    void EndEditDrag(){
        if(editing&&editTool!=EditTool.Crop&&dragging){
            Color inkColor=drawingInk;
            if(editTool==EditTool.Draw&&strokeDraft.Count>=2){
                PushUndo();marks.Add(new EditMark{kind=EditTool.Draw,color=inkColor,points=strokeDraft.ToArray()});
            }else if(editTool==EditTool.Arrow&&Math.Abs(markEnd.X-markStart.X)+Math.Abs(markEnd.Y-markStart.Y)>=6){
                PushUndo();marks.Add(new EditMark{kind=EditTool.Arrow,color=inkColor,start=markStart,end=markEnd});
            }else if((editTool==EditTool.Box||editTool==EditTool.Redact||IsFilter(editTool))&&markRect.Width>=4&&markRect.Height>=4){
                PushUndo();marks.Add(new EditMark{kind=editTool,color=inkColor,rect=markRect});
            }
        }else if(editing&&pendingSnap!=null){
            var s=pendingSnap.Value;
            if(s.pixelLevel!=pixelLevel||s.blurLevel!=blurLevel||s.crop!=crop||s.bright!=bright||s.contrast!=contrast||s.saturation!=saturation||s.temp!=temp||s.sharpen!=sharpen||s.vignette!=vignette||s.straighten!=straighten)
                PushUndo(s);
        }
        markRect=Rectangle.Empty;strokeDraft.Clear();pendingSnap=null;
    }
    void ScaleCrop(int delta){
        if(editTool!=EditTool.Crop||(wallMode&&contain))return;
        double z=Math.Min(delta>0?.90:1.0/.90,Math.Min((double)edit.Width/crop.Width,(double)edit.Height/crop.Height));
        int w=(int)Math.Round(crop.Width*z),h=(int)Math.Round(crop.Height*z);if(w<2||h<2)return;
        crop=new Rectangle(Limit(crop.X+(crop.Width-w)/2,0,edit.Width-w),Limit(crop.Y+(crop.Height-h)/2,0,edit.Height-h),w,h);Invalidate();
    }
    Action<int> adjusting;
    int adjMin=-100,adjMax=100;
    bool beforeTone,adjustingFilter;
    void DragValue(int x){
        if(adjusting==null)return;
        int v=adjMin<0
            ?Limit((int)Math.Round((x-(W-130))*(double)adjMax/107),adjMin,adjMax)
            :Limit((int)Math.Round((x-(W-239))*(double)adjMax/214),0,adjMax);
        adjusting(v);if(!adjustingFilter)activeLook="";Invalidate();
    }
    void Adjust(int y,string label,int value,Action<int> change,int min=-100,int max=100,string unit="",bool strength=false){
        int x=W-243;
        Label(label,new Rectangle(x,y,134,21),light);
        var readout=new Rectangle(x+168,y,59,21);
        Well(readout);
        int reset=strength?DefaultFilterLevel:0;
        string txt=strength?(value+1)+" / "+(max+1):min<0?value.ToString("+0;-0;0")+unit:value.ToString()+unit;
        Label(txt,readout,!strength&&value==0?muted:accent,strength?font:mono,1);
        Hot(readout,()=>{if(value!=reset){PushUndo();change(reset);if(!strength)activeLook="";Invalidate();}},T("Reset ")+label.ToLowerInvariant());
        int cy=y+(strength?30:H<600?29:32);
        Well(new Rectangle(W-239,cy-3,219,6));
        int at;
        if(min<0){
            int mid=W-130;at=mid+(int)Math.Round(value*107.0/max);
            Box(new Rectangle(Math.Min(mid,at),cy-1,Math.Abs(mid-at)+1,3),accent);
            for(int i=-2;i<=2;i++)Line(mid+53*i,cy+5,mid+53*i,cy+7,i==0?accent:muted);
        }else{
            at=(W-239)+(int)Math.Round(value*214.0/max);
            Box(new Rectangle(W-239,cy-1,Math.Max(1,at-(W-239)),3),accent);
            int ticks=strength?max:4;
            for(int i=0;i<=ticks;i++){
                int tx=W-239+(int)Math.Round(i*214.0/ticks);
                Line(tx,cy+5,tx,cy+7,i==reset?accent:muted);
            }
        }
        var cap=new Rectangle(at-5,cy-8,11,17);
        Plate(cap,true);Edge(cap,ink);Line(at,cy-4,at,cy+4,accent);
        Hot(new Rectangle(x,cy-9,228,18),()=>{pendingSnap=CaptureEdit();adjMin=min;adjMax=max;adjustingFilter=strength;adjusting=change;Capture=true;DragValue(mouse.X);},"Drag to adjust   ·   Click the number to reset");
    }
    void EnsureHistogram(){
        string key=(beforeTone?"0":bright+","+contrast+","+saturation+","+temp);
        if(histL!=null&&histKey==key)return;
        histKey=key;
        if(histSample==null)histSample=Raster(edit,128);
        histL=new int[64];histR=new int[64];histG=new int[64];histB=new int[64];
        float c=beforeTone?1f:1+contrast/100f,s=beforeTone?1f:1+saturation/100f,t=beforeTone?0f:(1-c)/2+bright/100f;
        float wr=beforeTone?0f:temp/500f,wg=wr*.2f,wb=-wr;
        float lr=.2126f*(1-s),lg=.7152f*(1-s),lb=.0722f*(1-s);
        var data=histSample.LockBits(new Rectangle(0,0,histSample.Width,histSample.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        try{
            var row=new int[histSample.Width];
            for(int y=0;y<histSample.Height;y++){
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
                for(int x=0;x<row.Length;x++){
                    int px=row[x];
                    float r=((px>>16)&255)/255f,gr=((px>>8)&255)/255f,b=(px&255)/255f;
                    float nr=((lr+s)*r+lg*gr+lb*b)*c+t+wr;
                    float ng=(lr*r+(lg+s)*gr+lb*b)*c+t+wg;
                    float nb=(lr*r+lg*gr+(lb+s)*b)*c+t+wb;
                    int br=Limit((int)(nr*63.5f),0,63),bg=Limit((int)(ng*63.5f),0,63),bb=Limit((int)(nb*63.5f),0,63);
                    int bl=Limit((int)((.2126f*nr+.7152f*ng+.0722f*nb)*63.5f),0,63);
                    histR[br]++;histG[bg]++;histB[bb]++;histL[bl]++;
                }
            }
        }finally{histSample.UnlockBits(data);}
        int peak=1;
        for(int i=1;i<63;i++){if(histL[i]>peak)peak=histL[i];}
        histMax=Math.Max(peak,Math.Max(histL[0],histL[63])/3);
    }
    void DrawHistogram(Rectangle box){
        EnsureHistogram();
        Well(box);
        var inner=Rectangle.Inflate(box,-2,-2);
        Box(inner,Rgb(0x0d0e11));
        for(int i=1;i<=3;i++){int gx=inner.X+inner.Width*i/4;Line(gx,inner.Y,gx,inner.Bottom-1,Rgb(0x1b1d22));}
        Line(inner.X,inner.Y+inner.Height/2,inner.Right-1,inner.Y+inner.Height/2,Rgb(0x1b1d22));
        int max=Math.Max(1,histMax);
        using(var pR=new Pen(Color.FromArgb(105,224,85,85)))
        using(var pG=new Pen(Color.FromArgb(105,85,200,120)))
        using(var pB=new Pen(Color.FromArgb(105,85,153,232)))
        using(var pL=new Pen(Color.FromArgb(195,signal))){
            for(int i=0;i<64;i++){
                int bx=inner.X+i*inner.Width/64;
                int bw=Math.Max(1,(i+1)*inner.Width/64-i*inner.Width/64);
                int hR=Math.Min(inner.Height,histR[i]*inner.Height/max);
                int hG=Math.Min(inner.Height,histG[i]*inner.Height/max);
                int hB=Math.Min(inner.Height,histB[i]*inner.Height/max);
                int hL=Math.Min(inner.Height,histL[i]*inner.Height/max);
                for(int k=0;k<bw;k++){
                    if(hR>0)g.DrawLine(pR,bx+k,inner.Bottom-1,bx+k,inner.Bottom-hR);
                    if(hG>0)g.DrawLine(pG,bx+k,inner.Bottom-1,bx+k,inner.Bottom-hG);
                    if(hB>0)g.DrawLine(pB,bx+k,inner.Bottom-1,bx+k,inner.Bottom-hB);
                    if(hL>0)g.DrawLine(pL,bx+k,inner.Bottom-1,bx+k,inner.Bottom-hL);
                }
            }
        }
    }
    void ClearMarks(){PushUndo();marks.Clear();Invalidate();}
    void PaintEdit(){
        EnsureWorkPreview();
        Bitmap live=beforeTone?editWork:(editSharp??editWork);
        TitleBar();Plate(new Rectangle(0,32,W,42));barY=39;
        int x=Key(10,77,"Viewer",()=>LeaveEdit(true),"prev");
        x=Key(x,63,"Undo",undoStack.Count>0?(Action)UndoEdit:null,"","Undo   Ctrl+Z");
        x=Key(x,63,"Redo",redoStack.Count>0?(Action)RedoEdit:null,"","Redo   Ctrl+Y");
        x=Key(x,64,"Reset",()=>{PushUndo();wallFill=ink;editFlipX=editFlipY=contain=false;
            editTurns=bright=contrast=saturation=temp=sharpen=vignette=straighten=ratio=0;
            pixelLevel=blurLevel=DefaultFilterLevel;marks.Clear();activeLook="";RebuildEditBitmap();ResetCrop();
            beforeWall=new Rectangle(Point.Empty,edit.Size);restoreWidth="";});
        bool compactClear=marks.Count>0&&W<950;
        bool strength=IsFilter(editTool);
        int modeX=W-248;
        int clearX=modeX-86;
        int titleEnd=(compactClear?clearX:modeX)-6;
        if(titleEnd-x>=54)Label(Path.GetFileName(file),new Rectangle(x+8,39,titleEnd-x-8,27),light);
        if(compactClear){
            int clearWidth=Math.Min(80,modeX-x-6);
            Key(modeX-6-clearWidth,clearWidth,clearWidth<52?"×":T("Clear ")+marks.Count,ClearMarks,"","Clear all drawings & redactions");
        }
        Key(modeX,109,"Crop",()=>Editor(false),"crop","",!wallMode);
        Key(modeX+112,122,"Wallpaper",()=>Editor(true),"desk","",wallMode);
        Box(new Rectangle(0,74,W-256,H-74),ink);
        var stage=new Rectangle(26,98,W-308,H-167);
        if(wallMode&&contain){
            var s=DesktopSize;double z=Math.Min((double)stage.Width/s.Width,(double)stage.Height/s.Height);
            int w=(int)(s.Width*z),h=(int)(s.Height*z);
            stage=new Rectangle(stage.X+(stage.Width-w)/2,stage.Y+(stage.Height-h)/2,w,h);
            Box(stage,wallFill);Edge(stage,accent);
        }
        page=Inside(edit,stage);
        g.InterpolationMode=dragging||adjusting!=null?InterpolationMode.Bilinear:InterpolationMode.HighQualityBilinear;
        g.PixelOffsetMode=PixelOffsetMode.Half;
        var fullImg=new Rectangle(0,0,edit.Width,edit.Height);
        using(var a=beforeTone?new ImageAttributes():Tone()){
            DrawStraightened(g,live,page,new Rectangle(0,0,live.Width,live.Height),a);
            if(!beforeTone&&vignette>0)EditorFx.ApplyVignette(g,page,vignette);
            PaintMarks(g,fullImg,page,a);
            if(dragging&&IsFilter(editTool))FilterSelection(g,markRect,fullImg,page,a,editTool);
            foreach(var m in marks)if(m.kind==EditTool.Redact)EditorFx.DrawMark(g,m,fullImg,page,edit,a);
            if(dragging&&editTool!=EditTool.Crop){
                Color ic=drawingInk;
                if(editTool==EditTool.Draw&&strokeDraft.Count>=2)
                    EditorFx.DrawMark(g,new EditMark{kind=EditTool.Draw,color=ic,points=strokeDraft.ToArray()},fullImg,page,edit,a);
                else if(editTool==EditTool.Arrow)
                    EditorFx.DrawMark(g,new EditMark{kind=EditTool.Arrow,color=ic,start=markStart,end=markEnd},fullImg,page,edit,a);
                else if(editTool==EditTool.Box&&markRect.Width>1&&markRect.Height>1)
                    EditorFx.DrawMark(g,new EditMark{kind=EditTool.Box,color=ic,rect=markRect},fullImg,page,edit,a);
                else if(editTool==EditTool.Redact&&markRect.Width>1&&markRect.Height>1){
                    var dr=MapToPage(markRect);
                    Box(dr,Color.Black);
                    using(var pen=new Pen(signal){DashStyle=DashStyle.Dash})g.DrawRectangle(pen,dr.X,dr.Y,Math.Max(1,dr.Width-1),Math.Max(1,dr.Height-1));
                }
            }
        }
        g.PixelOffsetMode=PixelOffsetMode.Default;
        var r=Frame;
        if(!wallMode||!contain){
            using(var shade=new Region(page)){
                shade.Exclude(r);using(var brush=new SolidBrush(Color.FromArgb(161,0,0,0)))g.FillRegion(brush,shade);
            }
            Edge(r,editTool==EditTool.Crop?accent:muted);
            if(crop.Size!=edit.Size)for(int i=1;i<=2;i++){
                int u=r.X+r.Width*i/3,v=r.Y+r.Height*i/3;
                Line(u,r.Y,u,r.Bottom,Color.FromArgb(95,255,255,255));Line(r.X,v,r.Right,v,Color.FromArgb(95,255,255,255));
            }
            if(editTool==EditTool.Crop)foreach(var u in new[]{r.Left,r.Right})foreach(var v in new[]{r.Top,r.Bottom})Box(new Rectangle(u-3,v-3,6,6),accent);
        }
        x=W-243;
        Box(new Rectangle(W-256,74,256,H-74),Rgb(0x212327));
        Seam(W-256,74,H-74);
        Button(new Rectangle(x,82,112,24),"Crop & Tone",()=>{editTab=0;Invalidate();},editTab==0);
        Button(new Rectangle(x+115,82,112,24),"FX & Looks",()=>{editTab=1;Invalidate();},editTab==1);
        int y;
        if(editTab==0){
            Section(wallMode?"01   WALLPAPER":"01   CROP  /  RESIZE",x,111,227);
            if(wallMode){
                Button(new Rectangle(x,136,112,26),"Fill",()=>{PushUndo();contain=false;ResetCrop();},!contain);
                Button(new Rectangle(x+115,136,contain?83:112,26),"Fit",()=>{PushUndo();contain=true;ResetCrop();},contain);
                if(contain){
                    var fillKey=new Rectangle(x+201,136,26,26);
                    Button(fillKey,"",()=>{
                        var c=PickColour(wallFill.ToArgb()&0xffffff);
                        if(c.HasValue){PushUndo();wallFill=Rgb(c.Value);Invalidate();}
                    },false,Local("Margin colour","Cor da margem","余白の色"));
                    Box(Rectangle.Inflate(fillKey,-5,-5),wallFill);
                    Edge(Rectangle.Inflate(fillKey,-5,-5),Color.Black);
                }
                Label("Apply to",new Rectangle(x,167,108,20),muted);
                int displays=Screen.AllScreens.Length;
#if LINUX
                Label("GNOME",new Rectangle(x+115,165,112,22),muted);
#else
                if(displays>1&&wallTarget!=1){
                    string monLabel=wallMonitor<0?"All displays":T("Display ")+(wallMonitor+1);
                    Button(new Rectangle(x+115,165,112,22),monLabel,()=>{wallMonitor=wallMonitor+1>=displays?-1:wallMonitor+1;wallDevice=wallMonitor<0?null:Screen.AllScreens[wallMonitor].DeviceName;ResetCrop();},wallMonitor>=0,"Target monitor for desktop wallpaper");
                }
#endif
                Button(new Rectangle(x,190,74,26),"Desktop",()=>{wallTarget=0;ResetCrop();},wallTarget==0,"Desktop wallpaper only");
                Button(new Rectangle(x+77,190,74,26),"Lock",()=>{wallTarget=1;ResetCrop();},wallTarget==1,"Lock screen only");
                Button(new Rectangle(x+154,190,74,26),"Both",()=>{wallTarget=2;ResetCrop();},wallTarget==2,"Desktop and lock screen");
            }else{
                for(int i=0;i<6;i++){int n=i;Button(new Rectangle(x+(i%3)*77,135+(i/3)*29,74,26),ratios[i],()=>{PushUndo();ratio=n;ResetCrop();},ratio==n);}
                Label("Width (px)",new Rectangle(x,196,84,24),muted);
                Button(new Rectangle(x+85,196,84,25),widthText==""?(sizing?"|":"Auto"):widthText+(sizing?"|":""),()=>{sizing=true;widthText="";Invalidate();},sizing);
                Button(new Rectangle(x+172,196,55,25),"Reset",()=>{if(widthText!=""){PushUndo();widthText="";Invalidate();}});
            }
            var dims=OutputSize();
            Display(new Rectangle(x,226,228,25));
            DisplayText(new Rectangle(x+8,226,211,25),dims.IsEmpty?"Invalid size":T("OUTPUT     ")+dims.Width+" × "+dims.Height,dial);
            bool tight=strength&&H<600;
            bool showHist=H>=(strength?680:675),showTemp=H>=(strength?630:615);
            if(showHist)DrawHistogram(new Rectangle(x,257,228,44));
            y=showHist?318:Math.Min(284,H-278);
            if(!tight)Section("02   TONE",x,strength&&!showHist?254:y-14,227);
            int count=showTemp?4:3;
            y=tight?255:strength&&!showHist?278:y+10;
            int step=Math.Min(showTemp?47:54,(H-y-(strength?(tight?168:182):133))/count);
            Adjust(y,"Brightness",bright,n=>bright=n);Adjust(y+step,"Contrast",contrast,n=>contrast=n);Adjust(y+2*step,"Saturation",saturation,n=>saturation=n);
            if(showTemp)Adjust(y+3*step,"Temperature",temp,n=>temp=n);
            y+=step*count+2;
            Button(new Rectangle(x,y,54,26),"Mono",()=>{PushUndo();saturation=saturation==-100?0:-100;activeLook="";Invalidate();},saturation==-100);
            Button(new Rectangle(x+57,y,54,26),"Flip H",()=>{Flip(false);});
            Button(new Rectangle(x+114,y,54,26),"Flip V",()=>{Flip(true);});
            Button(new Rectangle(x+171,y,57,26),"Before",()=>{beforeTone=true;Capture=true;Invalidate();},beforeTone,"Hold to bypass adjustments");
        }else{
            Section("01   LOOKS",x,111,227);
            for(int i=0;i<6;i++){
                int idx=i;
                Button(new Rectangle(x+(i%3)*77,138+(i/3)*31,74,28),lookNames[i],()=>ApplyLook(idx),activeLook==lookNames[i]);
            }
            y=214;
            Section("02   EFFECTS",x,y,227);
            int step=Math.Min(54,(H-y-(strength?212:168))/3);
            y+=26;
            Adjust(y,"Sharpen",sharpen,n=>sharpen=n,0,100);
            Adjust(y+step,"Vignette",vignette,n=>vignette=n,0,100);
            Adjust(y+2*step,"Straighten",straighten,n=>straighten=n,-15,15,"°");
            y+=step*3+6;
            Button(new Rectangle(x,y,112,26),"Reset FX",()=>{PushUndo();sharpen=vignette=straighten=0;Invalidate();});
            Button(new Rectangle(x+115,y,112,26),"Before",()=>{beforeTone=true;Capture=true;Invalidate();},beforeTone,"Hold to bypass adjustments");
        }
        if(strength){
            int sliderY=y+(H<600?30:36);
            FilterSlider(sliderY);
            y=sliderY+14;
        }
        if(H-135>y+28)Section("03   OUTPUT",x,H-126,227);
        else if(!strength||y+27<H-103)Rule(x,H-103,227);
        if(wallMode){
            Button(new Rectangle(x,H-94,228,31),"Copy result",CopyPhoto);
            Primary(new Rectangle(x,H-57,228,40),wallTarget==0?"Set as wallpaper":wallTarget==1?"Set lock screen":"Set desktop & lock",SaveCopy,"Ctrl+S");
        }else{
            Button(new Rectangle(x,H-94,54,31),saveJpg?"JPG":"PNG",()=>{saveJpg=!saveJpg;Invalidate();},false,"Toggle Quick save format");
            Button(new Rectangle(x+57,H-94,70,31),"Copy",CopyPhoto,false,"Copy result   Ctrl+C");
            Button(new Rectangle(x+130,H-94,98,31),"Quick save",QuickSaveEdit,false,"Save next to original without dialog");
            Primary(new Rectangle(x,H-57,228,40),"Save a copy…",SaveCopy,"Ctrl+S");
        }
        Plate(new Rectangle(0,H-41,W-256,41));barY=H-34;
        int turnWidth=W<870?27:37;
        int bx=Key(6,turnWidth,"",()=>Rotate(true),"rotateL","Rotate left   Shift+R");
        bx=Key(bx,turnWidth,"",()=>Rotate(false),"rotate","Rotate right   R");
        Seam(bx+2,barY+4,19);bx+=8;
        int plus=W>=1010?13:W>=870?1:-4;
        bx=Key(bx,54+plus,"Crop",()=>{editTool=EditTool.Crop;Invalidate();},"","Crop & frame",editTool==EditTool.Crop);
        Seam(bx+4,barY+4,19);bx+=11;
        bx=Key(bx,54+plus,"Draw",()=>{editTool=EditTool.Draw;Invalidate();},"","Freehand draw over image",editTool==EditTool.Draw);
        bx=Key(bx,58+plus,"Arrow",()=>{editTool=EditTool.Arrow;Invalidate();},"","Draw pointer arrow",editTool==EditTool.Arrow);
        bx=Key(bx,46+plus,"Box",()=>{editTool=EditTool.Box;Invalidate();},"","Draw highlight box",editTool==EditTool.Box);
        bx=Key(bx,62+plus,"Redact",()=>{editTool=EditTool.Redact;Invalidate();},"","Cover with solid black",editTool==EditTool.Redact);
        bx=Key(bx,76+plus,"Pixelate",()=>{editTool=EditTool.Pixelate;Invalidate();},"","Drag to pixelate",editTool==EditTool.Pixelate);
        bx=Key(bx,68+plus,"Blur",()=>{editTool=EditTool.Blur;Invalidate();},"","Drag to blur",editTool==EditTool.Blur);
        if(editTool==EditTool.Draw||editTool==EditTool.Arrow||editTool==EditTool.Box){
            var sw=new Rectangle(bx+2,barY,27,27);
            Button(sw,"",()=>{var c=PickColour(drawingInk.ToArgb()&0xffffff);if(c.HasValue)drawingInk=Rgb(c.Value);Invalidate();},false,"Choose ink colour");
            Box(Rectangle.Inflate(sw,-6,-6),drawingInk);
            Edge(Rectangle.Inflate(sw,-6,-6),ink);
            bx+=32;
        }
        if(marks.Count>0&&!compactClear)bx=Key(bx+6,Math.Min(80,W-270-bx),W-270-bx<74?T("Clear"):T("Clear ")+marks.Count,ClearMarks,"","Clear all drawings & redactions");
        if(W-268-bx>110){
            string hintTxt=editTool==EditTool.Draw?"Drag to draw   ·   Ctrl+Z to undo":editTool==EditTool.Arrow?"Drag to draw arrow":editTool==EditTool.Box?"Drag to draw box":editTool==EditTool.Redact?"Drag to cover in black":editTool==EditTool.Pixelate?"Drag to pixelate":editTool==EditTool.Blur?"Drag to blur":beforeTone?"Original colours":"Drag to crop   ·   Wheel to resize";
            Label(hintTxt,new Rectangle(bx+8,barY,W-268-bx,27),muted,W<960?small:font);
        }
    }
}
