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
    struct EditSnap {
        public Rectangle crop;
        public int ratio,bright,contrast,saturation,temp,turns;
        public bool flipX,flipY;
        public string widthText;
        public Rectangle[] redacts;
    }
    Bitmap edit,histSample;
    Rectangle page,crop,startCrop,redactDraft;
    Point anchor;
    bool wallMode,contain,moving,sizing,redacting,editFlipX,editFlipY;
    Rectangle beforeWall;string restoreWidth;
    int bright,contrast,saturation,temp,ratio,editTurns,wallTarget,wallMonitor=-1;
    string widthText="";
    readonly List<Rectangle> redacts=new List<Rectangle>();
    readonly List<EditSnap> undoStack=new List<EditSnap>(),redoStack=new List<EditSnap>();
    EditSnap? pendingSnap;
    int[] histL,histR,histG,histB;
    int histMax;
    string histKey;
    static readonly string[] ratios={"Free","Original","1:1","16:9","4:3","9:16"};
    EditSnap CaptureEdit(){
        return new EditSnap{
            crop=crop,ratio=ratio,bright=bright,contrast=contrast,saturation=saturation,temp=temp,
            turns=editTurns,flipX=editFlipX,flipY=editFlipY,widthText=widthText,
            redacts=redacts.ToArray()
        };
    }
    void PushUndo(EditSnap? snap=null){
        undoStack.Add(snap??CaptureEdit());
        if(undoStack.Count>40)undoStack.RemoveAt(0);
        redoStack.Clear();
    }
    void RebuildEditBitmap(){
        if(edit!=null)edit.Dispose();
        edit=(Bitmap)photo.Clone();
        int t=((editTurns%4)+4)%4;
        if(t==1)edit.RotateFlip(RotateFlipType.Rotate90FlipNone);
        else if(t==2)edit.RotateFlip(RotateFlipType.Rotate180FlipNone);
        else if(t==3)edit.RotateFlip(RotateFlipType.Rotate270FlipNone);
        if(editFlipX)edit.RotateFlip(RotateFlipType.RotateNoneFlipX);
        if(editFlipY)edit.RotateFlip(RotateFlipType.RotateNoneFlipY);
        DropHistogram();
    }
    void RestoreEdit(EditSnap s){
        bool geom=s.turns!=editTurns||s.flipX!=editFlipX||s.flipY!=editFlipY;
        editTurns=s.turns;editFlipX=s.flipX;editFlipY=s.flipY;
        if(geom)RebuildEditBitmap();
        crop=s.crop;ratio=s.ratio;bright=s.bright;contrast=s.contrast;saturation=s.saturation;temp=s.temp;
        widthText=s.widthText??"";
        redacts.Clear();if(s.redacts!=null)redacts.AddRange(s.redacts);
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
    void Editor(bool wall){
        if(full)Fullscreen();frameless=false;StopSlide();if(gifTimer!=null)gifTimer.Stop();serial++;busy=false;requested=-1;
        if(!editing){
            FullPixels();edit=(Bitmap)photo.Clone();editing=true;bright=contrast=saturation=temp=ratio=editTurns=0;
            contain=redacting=editFlipX=editFlipY=false;wallMonitor=-1;
            redacts.Clear();redactDraft=Rectangle.Empty;undoStack.Clear();redoStack.Clear();pendingSnap=null;
            DropHistogram();
            wallMode=false;ResetCrop();
        }
        if(wall==wallMode)return;
        wallMode=wall;
        if(wall){beforeWall=crop;restoreWidth=widthText;ResetCrop();}
        else{crop=beforeWall;widthText=restoreWidth;Invalidate();}
    }
    void LeaveEdit(bool discard){
        if(!editing)return;
        adjusting=null;beforeTone=false;redacting=false;redactDraft=Rectangle.Empty;pendingSnap=null;
        redacts.Clear();undoStack.Clear();redoStack.Clear();DropHistogram();
        if(edit!=null)edit.Dispose();edit=null;editing=false;sizing=false;dragging=false;
        SyncGifTimer();
        Invalidate();
    }
    Size DesktopSize{
        get{
            var all=Screen.AllScreens;
            if(wallMonitor>=0&&wallMonitor<all.Length)return all[wallMonitor].Bounds.Size;
            return Screen.PrimaryScreen.Bounds.Size;
        }
    }
    [ComImport,Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IDesktopWallpaper {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitorID,[MarshalAs(UnmanagedType.LPWStr)]string wallpaper);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)]string monitorID);
        [return:MarshalAs(UnmanagedType.LPWStr)]string GetMonitorDevicePathAt(uint monitorIndex);
        uint GetMonitorDevicePathCount();
    }
    static bool SetMonitorWallpaper(int monitorIndex,string path){
        try{
            var dw=(IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
            try{
                uint count=dw.GetMonitorDevicePathCount();
                if(monitorIndex<0||(uint)monitorIndex>=count)return false;
                string id=dw.GetMonitorDevicePathAt((uint)monitorIndex);
                dw.SetWallpaper(id,path);
                return true;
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
    static void PixelateArea(Graphics target,Bitmap src,Rectangle srcRect,Rectangle destRect,ImageAttributes attr){
        if(srcRect.Width<=0||srcRect.Height<=0||destRect.Width<=0||destRect.Height<=0)return;
        int cell=Limit(Math.Min(srcRect.Width,srcRect.Height)/8,6,18);
        int sw=Math.Max(1,(srcRect.Width+cell-1)/cell),sh=Math.Max(1,(srcRect.Height+cell-1)/cell);
        using(var tiny=new Bitmap(sw,sh,PixelFormat.Format32bppPArgb)){
            using(var tg=Graphics.FromImage(tiny)){
                tg.InterpolationMode=InterpolationMode.Bilinear;
                tg.PixelOffsetMode=PixelOffsetMode.Half;
                tg.DrawImage(src,new Rectangle(0,0,sw,sh),srcRect.X,srcRect.Y,srcRect.Width,srcRect.Height,GraphicsUnit.Pixel,attr);
            }
            var state=target.Save();
            target.InterpolationMode=InterpolationMode.NearestNeighbor;
            target.PixelOffsetMode=PixelOffsetMode.Half;
            target.DrawImage(tiny,destRect,0,0,sw,sh,GraphicsUnit.Pixel);
            target.Restore(state);
        }
    }
    Bitmap Output(){
        var size=OutputSize();
        if(size.IsEmpty)throw new IOException("Choose a smaller, positive width");
        var dest=new Bitmap(size.Width,size.Height);
        var r=new Rectangle(Point.Empty,size);
        using(var p=Graphics.FromImage(dest))using(var a=Tone()){
            if(wallMode){p.Clear(ink);if(contain)r=Inside(edit,r);}
            p.InterpolationMode=InterpolationMode.HighQualityBicubic;p.PixelOffsetMode=PixelOffsetMode.Half;
            p.DrawImage(edit,r,crop.X,crop.Y,crop.Width,crop.Height,GraphicsUnit.Pixel,a);
            if(redacts.Count>0){
                foreach(var box in redacts){
                    var inter=Rectangle.Intersect(box,crop);
                    if(inter.Width<=0||inter.Height<=0)continue;
                    int dx=r.X+(int)Math.Round((inter.X-crop.X)*(double)r.Width/crop.Width);
                    int dy=r.Y+(int)Math.Round((inter.Y-crop.Y)*(double)r.Height/crop.Height);
                    int dw=Math.Max(1,(int)Math.Round(inter.Width*(double)r.Width/crop.Width));
                    int dh=Math.Max(1,(int)Math.Round(inter.Height*(double)r.Height/crop.Height));
                    PixelateArea(p,edit,inter,new Rectangle(dx,dy,dw,dh),a);
                }
            }
        }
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
                        args.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,(long)(quality==0?Number("jpeg"):quality));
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
    void SaveCopy(){
        if(editing&&wallMode){
            Directory.CreateDirectory(data);
            var path=Path.Combine(data,(wallTarget==1?"LockScreen-":"Wallpaper-")+Guid.NewGuid().ToString("N")+".jpg");
            using(var b=Output())Write(b,path);
#if !TEST
            if(wallTarget==0||wallTarget==2){
                if(wallMonitor<0||!SetMonitorWallpaper(wallMonitor,path))
                    if(!SystemParametersInfoW(20,0,path,3))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            }
            if(wallTarget==1||wallTarget==2)SetLockScreen(path);
#endif
            string scope=wallMonitor>=0?" (Display "+(wallMonitor+1)+")":"";
            Say(wallTarget==0?"Wallpaper applied"+scope:wallTarget==1?"Lock screen applied":"Desktop & lock screen applied"+scope);return;
        }
        using(var d=new SaveFileDialog{Title="Save a copy",Filter="PNG|*.png|JPEG|*.jpg",AddExtension=true,OverwritePrompt=false,
            FileName=(String.IsNullOrEmpty(file)?"Still":Path.GetFileNameWithoutExtension(file))+" - copy",InitialDirectory=pasted||String.IsNullOrEmpty(file)?Environment.GetFolderPath(Environment.SpecialFolder.MyPictures):Path.GetDirectoryName(file)}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            if(File.Exists(d.FileName)){Say("Choose a new filename");return;}
            if(editing){using(var b=Output())Write(b,d.FileName);}else{FullPixels();Write(photo,d.FileName);}
            Say("Saved "+Path.GetFileName(d.FileName));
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
        if(redacting){
            dragging=true;Capture=true;anchor=ToImage(p);redactDraft=Rectangle.Empty;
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
        if(redacting){
            redactDraft=new Rectangle(Math.Min(anchor.X,q.X),Math.Min(anchor.Y,q.Y),Math.Abs(q.X-anchor.X),Math.Abs(q.Y-anchor.Y));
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
        if(editing&&redacting&&redactDraft.Width>=4&&redactDraft.Height>=4){
            PushUndo();
            redacts.Add(redactDraft);
            redactDraft=Rectangle.Empty;
        }else if(editing&&pendingSnap!=null){
            var s=pendingSnap.Value;
            if(s.crop!=crop||s.bright!=bright||s.contrast!=contrast||s.saturation!=saturation||s.temp!=temp)PushUndo(s);
        }
        redactDraft=Rectangle.Empty;
        pendingSnap=null;
    }
    void ScaleCrop(int delta){
        if(wallMode&&contain)return;
        double z=Math.Min(delta>0?.90:1.0/.90,Math.Min((double)edit.Width/crop.Width,(double)edit.Height/crop.Height));
        int w=(int)Math.Round(crop.Width*z),h=(int)Math.Round(crop.Height*z);if(w<2||h<2)return;
        crop=new Rectangle(Limit(crop.X+(crop.Width-w)/2,0,edit.Width-w),Limit(crop.Y+(crop.Height-h)/2,0,edit.Height-h),w,h);Invalidate();
    }
    Action<int> adjusting;
    bool beforeTone;
    void DragValue(int x){
        if(adjusting==null)return;
        int v=Limit((int)Math.Round((x-(W-130))*100.0/107),-100,100);
        adjusting(v);Invalidate();
    }
    void Adjust(int y,string label,int value,Action<int> change){
        int x=W-243;
        Label(label,new Rectangle(x,y,121,21),light);
        var readout=new Rectangle(x+168,y,59,21);
        Well(readout);
        Label(value.ToString("+0;-0;0"),readout,value==0?muted:accent,mono,1);
        Hot(readout,()=>{if(value!=0){PushUndo();change(0);Invalidate();}},"Reset "+label.ToLowerInvariant());
        int mid=W-130,at=mid+(int)Math.Round(value*1.07),cy=y+32;
        Well(new Rectangle(mid-109,cy-3,219,6));
        Box(new Rectangle(Math.Min(mid,at),cy-1,Math.Abs(mid-at)+1,3),accent);
        for(int i=-2;i<=2;i++)Line(mid+53*i,cy+5,mid+53*i,cy+7,i==0?accent:muted);
        var cap=new Rectangle(at-5,cy-8,11,17);
        Plate(cap,true);Edge(cap,ink);Line(at,cy-4,at,cy+4,accent);
        Hot(new Rectangle(x,y+22,228,21),()=>{pendingSnap=CaptureEdit();adjusting=change;Capture=true;DragValue(mouse.X);},"Drag to adjust   ·   Click the number to reset");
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
        for(int i=1;i<=3;i++){
            int gx=inner.X+inner.Width*i/4;
            Line(gx,inner.Y,gx,inner.Bottom-1,Rgb(0x1b1d22));
        }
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
    void PaintEdit(){
        TitleBar();Plate(new Rectangle(0,32,W,42));barY=39;
        int x=Key(10,77,"‹   Viewer",()=>LeaveEdit(true));
        x=Key(x,50,"Undo",undoStack.Count>0?(Action)UndoEdit:null,"","Undo   Ctrl+Z");
        x=Key(x,50,"Redo",redoStack.Count>0?(Action)RedoEdit:null,"","Redo   Ctrl+Y");
        x=Key(x,64,"Reset",()=>{PushUndo();LeaveEdit(true);Editor(wallMode);});
        Label(Path.GetFileName(file),new Rectangle(x+8,39,Math.Max(40,W-260-x),27),light);
        Key(W-248,109,"Crop",()=>Editor(false),"crop","",!wallMode);Key(W-136,122,"Wallpaper",()=>Editor(true),"desk","",wallMode);
        Box(new Rectangle(0,74,W-256,H-74),ink);
        var stage=new Rectangle(26,98,W-308,H-167);
        if(wallMode&&contain){
            var s=DesktopSize;double z=Math.Min((double)stage.Width/s.Width,(double)stage.Height/s.Height);
            int w=(int)(s.Width*z),h=(int)(s.Height*z);
            stage=new Rectangle(stage.X+(stage.Width-w)/2,stage.Y+(stage.Height-h)/2,w,h);
            Edge(stage,accent);
        }
        page=Inside(edit,stage);
        g.InterpolationMode=InterpolationMode.HighQualityBilinear;g.PixelOffsetMode=PixelOffsetMode.Half;
        using(var a=beforeTone?new ImageAttributes():Tone()){
            g.DrawImage(edit,page,0,0,edit.Width,edit.Height,GraphicsUnit.Pixel,a);
            foreach(var box in redacts)PixelateArea(g,edit,box,MapToPage(box),a);
        }
        g.PixelOffsetMode=PixelOffsetMode.Default;
        var r=Frame;
        if(!wallMode||!contain){
            using(var shade=new Region(page)){
                shade.Exclude(r);using(var brush=new SolidBrush(Color.FromArgb(161,0,0,0)))g.FillRegion(brush,shade);
            }
            Edge(r,redacting?muted:accent);
            if(crop.Size!=edit.Size)for(int i=1;i<=2;i++){
                int u=r.X+r.Width*i/3,v=r.Y+r.Height*i/3;
                Line(u,r.Y,u,r.Bottom,Color.FromArgb(95,255,255,255));Line(r.X,v,r.Right,v,Color.FromArgb(95,255,255,255));
            }
            if(!redacting)foreach(var u in new[]{r.Left,r.Right})foreach(var v in new[]{r.Top,r.Bottom})Box(new Rectangle(u-3,v-3,6,6),accent);
        }
        if(redacting&&redactDraft.Width>0&&redactDraft.Height>0){
            var dr=MapToPage(redactDraft);
            Box(dr,Color.FromArgb(72,signal));
            using(var pen=new Pen(signal){DashStyle=DashStyle.Dash})g.DrawRectangle(pen,dr.X,dr.Y,Math.Max(1,dr.Width-1),Math.Max(1,dr.Height-1));
        }
        x=W-243;
        Box(new Rectangle(W-256,74,256,H-74),Rgb(0x212327));
        Seam(W-256,74,H-74);
        Section(wallMode?"01   WALLPAPER":"01   CROP  /  RESIZE",x,83,227);
        if(wallMode){
            Button(new Rectangle(x,113,112,28),"Fill",()=>{PushUndo();contain=false;ResetCrop();},!contain);
            Button(new Rectangle(x+115,113,112,28),"Fit",()=>{PushUndo();contain=true;ResetCrop();},contain);
            Label("Apply to",new Rectangle(x,148,108,20),muted);
            int displays=Screen.AllScreens.Length;
            if(displays>1&&wallTarget!=1){
                string monLabel=wallMonitor<0?"All displays":"Display "+(wallMonitor+1);
                Button(new Rectangle(x+115,146,112,22),monLabel,()=>{wallMonitor=wallMonitor+1>=displays?-1:wallMonitor+1;ResetCrop();},wallMonitor>=0,"Target monitor for desktop wallpaper");
            }
            Button(new Rectangle(x,171,74,28),"Desktop",()=>{wallTarget=0;Invalidate();},wallTarget==0,"Desktop wallpaper only");
            Button(new Rectangle(x+77,171,74,28),"Lock",()=>{wallTarget=1;Invalidate();},wallTarget==1,"Lock screen only");
            Button(new Rectangle(x+154,171,74,28),"Both",()=>{wallTarget=2;Invalidate();},wallTarget==2,"Desktop and lock screen");
        }else{
            for(int i=0;i<6;i++){int n=i;Button(new Rectangle(x+(i%3)*77,113+(i/3)*31,74,28),ratios[i],()=>{PushUndo();ratio=n;ResetCrop();},ratio==n);}
            Label("Width (px)",new Rectangle(x,181,88,26),muted);
            Button(new Rectangle(x+85,181,84,27),widthText==""?(sizing?"|":"Auto"):widthText+(sizing?"|":""),()=>{sizing=true;widthText="";Invalidate();},sizing);
            Button(new Rectangle(x+172,181,55,27),"Reset",()=>{if(widthText!=""){PushUndo();widthText="";Invalidate();}});
        }
        var dims=OutputSize();
        Display(new Rectangle(x,215,228,27));
        DisplayText(new Rectangle(x+8,215,211,27),dims.IsEmpty?"Invalid size":"OUTPUT     "+dims.Width+" × "+dims.Height,dial);
        bool showHist=H>=660,showTemp=H>=600;
        if(showHist)DrawHistogram(new Rectangle(x,249,228,46));
        int y=showHist?312:Math.Min(282,H-282);
        Section("02   TONE",x,y-14,227);
        int count=showTemp?4:3;
        int step=Math.Min(showTemp?48:58,(H-y-140)/count);
        y+=11;
        Adjust(y,"Brightness",bright,n=>bright=n);Adjust(y+step,"Contrast",contrast,n=>contrast=n);Adjust(y+2*step,"Saturation",saturation,n=>saturation=n);
        if(showTemp)Adjust(y+3*step,"Temperature",temp,n=>temp=n);
        y+=step*count+3;
        Button(new Rectangle(x,y,66,28),"Mono",()=>{PushUndo();saturation=saturation==-100?0:-100;Invalidate();},saturation==-100);
        Button(new Rectangle(x+69,y,66,28),"Mirror",()=>{PushUndo();editFlipX=!editFlipX;edit.RotateFlip(RotateFlipType.RotateNoneFlipX);DropHistogram();Invalidate();});
        Button(new Rectangle(x+138,y,90,28),"Before",()=>{beforeTone=true;Capture=true;Invalidate();},beforeTone,"Hold to bypass tone adjustments");
        if(H-135>y+32)Section("03   OUTPUT",x,H-126,227);
        else Rule(x,H-103,227);
        Button(new Rectangle(x,H-94,228,31),"Copy result",CopyPhoto);
        Primary(new Rectangle(x,H-57,228,40),wallMode?(wallTarget==0?"Set as wallpaper":wallTarget==1?"Set lock screen":"Set desktop & lock"):"Save a copy",SaveCopy,"Ctrl+S");
        Plate(new Rectangle(0,H-41,W-256,41));barY=H-34;
        int bx=Key(10,75,"Left",()=>Rotate(true),"rotateL","Rotate left   Shift+R");
        bx=Key(bx,75,"Right",()=>Rotate(false),"rotate","Rotate right   R");
        bx=Key(bx,82,"Redact",()=>{redacting=!redacting;Invalidate();},"pixel","Drag to pixelate sensitive areas",redacting);
        if(redacts.Count>0)bx=Key(bx,54,"Clear",()=>{PushUndo();redacts.Clear();Invalidate();},"","Clear redactions");
        Label(redacting?"Drag over areas to pixelate   ·   Ctrl+Z to undo":wallMode&&contain?"Fit the whole picture":beforeTone?"Original colours":"Drag a corner to crop   ·   Wheel to resize",new Rectangle(bx+10,barY,Math.Max(40,W-268-bx),27),muted);
    }

}
