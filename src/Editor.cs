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
    Bitmap edit;
    Rectangle page,crop,startCrop;
    Point anchor;
    bool wallMode,contain,moving,sizing;
    Rectangle beforeWall;string restoreWidth;
    int bright,contrast,saturation,ratio;
    string widthText="";
    static readonly string[] ratios={"Free","Original","1:1","16:9","4:3","9:16"};
    void Editor(bool wall){
        if(full)Fullscreen();StopSlide();serial++;busy=false;requested=-1;
        if(!editing){
            FullPixels();edit=(Bitmap)photo.Clone();editing=true;bright=contrast=saturation=ratio=0;contain=false;
            wallMode=false;ResetCrop();
        }
        if(wall==wallMode)return;
        wallMode=wall;
        if(wall){beforeWall=crop;restoreWidth=widthText;ResetCrop();}
        else{crop=beforeWall;widthText=restoreWidth;Invalidate();}
    }
    void LeaveEdit(bool discard){
        if(!editing)return;
        if(edit!=null)edit.Dispose();edit=null;editing=false;sizing=false;dragging=false;Invalidate();
    }
    Size DesktopSize{get{return Screen.PrimaryScreen.Bounds.Size;}}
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
        float r=.2126f*(1-s),gr=.7152f*(1-s),b=.0722f*(1-s);
        var m=new ColorMatrix(new[]{
            new[]{(r+s)*c,r*c,r*c,0f,0f},new[]{gr*c,(gr+s)*c,gr*c,0f,0f},
            new[]{b*c,b*c,(b+s)*c,0f,0f},new[]{0f,0f,0f,1f,0f},new[]{t,t,t,0f,1f}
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
    Bitmap Output(){
        var size=OutputSize();
        if(size.IsEmpty)throw new IOException("Choose a smaller, positive width");
        var dest=new Bitmap(size.Width,size.Height);
        var r=new Rectangle(Point.Empty,size);
        using(var p=Graphics.FromImage(dest))using(var a=Tone()){
            if(wallMode){p.Clear(ink);if(contain)r=Inside(edit,r);}
            p.InterpolationMode=InterpolationMode.HighQualityBicubic;p.PixelOffsetMode=PixelOffsetMode.Half;
            p.DrawImage(edit,r,crop.X,crop.Y,crop.Width,crop.Height,GraphicsUnit.Pixel,a);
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
    void SaveCopy(){
        if(editing&&wallMode){
            Directory.CreateDirectory(data);
            var path=Path.Combine(data,"Wallpaper-"+Guid.NewGuid().ToString("N")+".jpg");
            using(var b=Output())Write(b,path);
#if !TEST
            if(!SystemParametersInfoW(20,0,path,3))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
#endif
            Say("Wallpaper applied");return;
        }
        using(var d=new SaveFileDialog{Title="Save a copy",Filter="PNG|*.png|JPEG|*.jpg",AddExtension=true,OverwritePrompt=false,
            FileName=Path.GetFileNameWithoutExtension(file)+" - copy",InitialDirectory=pasted?Environment.GetFolderPath(Environment.SpecialFolder.MyPictures):Path.GetDirectoryName(file)}){
            if(d.ShowDialog(this)!=DialogResult.OK)return;
            if(File.Exists(d.FileName)){Say("Choose a new filename");return;}
            if(editing){using(var b=Output())Write(b,d.FileName);}else{FullPixels();Write(photo,d.FileName);}
            Say("Saved "+Path.GetFileName(d.FileName));
        }
    }
    Rectangle Frame{
        get{return new Rectangle(page.X+(int)((long)crop.X*page.Width/edit.Width),page.Y+(int)((long)crop.Y*page.Height/edit.Height),
             Math.Max(1,(int)((long)crop.Width*page.Width/edit.Width)),Math.Max(1,(int)((long)crop.Height*page.Height/edit.Height)));}
    }
    Point ToImage(Point p){
        return new Point(Limit((int)Math.Round((p.X-page.X)*(double)edit.Width/page.Width),0,edit.Width),
            Limit((int)Math.Round((p.Y-page.Y)*(double)edit.Height/page.Height),0,edit.Height));
    }
    void BeginCrop(Point p){
        if(!page.Contains(p)||wallMode&&contain)return;
        dragging=true;Capture=true;startCrop=crop;anchor=ToImage(p);
        var f=Frame;
        moving=f.Contains(p)&&!(ratio==0&&!wallMode&&crop.Size==edit.Size);
        if(Math.Min(Math.Abs(p.X-f.Left),Math.Abs(p.X-f.Right))<13&&Math.Min(Math.Abs(p.Y-f.Top),Math.Abs(p.Y-f.Bottom))<13){
            moving=false;anchor=new Point(p.X<f.X+f.Width/2?crop.Right:crop.Left,p.Y<f.Y+f.Height/2?crop.Bottom:crop.Top);
        }
    }
    void DragCrop(Point point){
        var q=ToImage(point);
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
    void ScaleCrop(int delta){
        if(wallMode&&contain)return;
        double z=Math.Min(delta>0?.90:1.0/.90,Math.Min((double)edit.Width/crop.Width,(double)edit.Height/crop.Height));
        int w=(int)Math.Round(crop.Width*z),h=(int)Math.Round(crop.Height*z);if(w<2||h<2)return;
        crop=new Rectangle(Limit(crop.X+(crop.Width-w)/2,0,edit.Width-w),Limit(crop.Y+(crop.Height-h)/2,0,edit.Height-h),w,h);Invalidate();
    }
    void Adjust(int y,string label,int value,Action<int> change){
        int x=W-243;
        Label(label,new Rectangle(x,y,104,27),light);
        Button(new Rectangle(x+112,y,29,27),"−",()=>{change(Limit(value-10,-100,100));Invalidate();});
        Button(new Rectangle(x+143,y,54,27),value.ToString(),()=>{change(0);Invalidate();},value!=0);
        Button(new Rectangle(x+199,y,29,27),"+",()=>{change(Limit(value+10,-100,100));Invalidate();});
    }
    void PaintEdit(){
        TitleBar();Plate(new Rectangle(0,32,W,42));barY=39;
        int x=Key(10,77,"‹   Viewer",()=>LeaveEdit(true));
        Key(x,80,"Reset",()=>{LeaveEdit(true);Editor(wallMode);});
        Label(Path.GetFileName(file),new Rectangle(181,39,W-449,27),light);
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
        using(var a=Tone())g.DrawImage(edit,page,0,0,edit.Width,edit.Height,GraphicsUnit.Pixel,a);
        g.PixelOffsetMode=PixelOffsetMode.Default;
        var r=Frame;
        if(!wallMode||!contain){
            using(var shade=new Region(page)){
                shade.Exclude(r);using(var brush=new SolidBrush(Color.FromArgb(161,0,0,0)))g.FillRegion(brush,shade);
            }
            Edge(r,accent);
            if(crop.Size!=edit.Size)for(int i=1;i<=2;i++){
                int u=r.X+r.Width*i/3,v=r.Y+r.Height*i/3;
                Line(u,r.Y,u,r.Bottom,Color.FromArgb(95,255,255,255));Line(r.X,v,r.Right,v,Color.FromArgb(95,255,255,255));
            }
            foreach(var u in new[]{r.Left,r.Right})foreach(var v in new[]{r.Top,r.Bottom})Box(new Rectangle(u-3,v-3,6,6),accent);
        }
        x=W-243;
        Label(wallMode?"Desktop fit":"Crop and resize",new Rectangle(x,83,219,26),accent);
        if(wallMode){
            Button(new Rectangle(x,116,112,28),"Fill",()=>{contain=false;ResetCrop();},!contain);
            Button(new Rectangle(x+115,116,112,28),"Fit",()=>{contain=true;ResetCrop();},contain);
            Label("Primary resolution   ·   All monitors",new Rectangle(x,156,233,24),muted);
        }else{
            for(int i=0;i<6;i++){int n=i;Button(new Rectangle(x+(i%3)*77,113+(i/3)*31,74,28),ratios[i],()=>{ratio=n;ResetCrop();},ratio==n);}
            Label("Width (px)",new Rectangle(x,181,88,26),muted);
            Button(new Rectangle(x+85,181,84,27),widthText==""?(sizing?"|":"Auto"):widthText+(sizing?"|":""),()=>{sizing=true;widthText="";Invalidate();},sizing);
            Button(new Rectangle(x+172,181,55,27),"Reset",()=>{widthText="";Invalidate();});
        }
        var dims=OutputSize();
        Label(dims.IsEmpty?"Invalid size":"Output   "+dims.Width+" × "+dims.Height,new Rectangle(x,213,222,25),accent,mono);
        Line(x,247,W-17,247,Rgb(0x42444a));
        Adjust(264,"Brightness",bright,n=>bright=n);Adjust(298,"Contrast",contrast,n=>contrast=n);Adjust(332,"Saturation",saturation,n=>saturation=n);
        Button(new Rectangle(x,374,110,28),"Mono",()=>{saturation=saturation==-100?0:-100;Invalidate();},saturation==-100);
        Button(new Rectangle(x+114,374,112,28),"Mirror",()=>{edit.RotateFlip(RotateFlipType.RotateNoneFlipX);Invalidate();});
        Button(new Rectangle(x,H-94,228,31),"Copy result",CopyPhoto);
        Button(new Rectangle(x,H-57,228,40),wallMode?"Set as wallpaper":"Save a copy",SaveCopy,true);
        Plate(new Rectangle(0,H-41,W-256,41));barY=H-34;
        Key(10,72,"Left",()=>Rotate(true));Key(85,72,"Right",()=>Rotate(false),"rotate");
        Label("Drag a corner to crop   ·   Wheel to resize",new Rectangle(177,barY,W-446,27),muted);
    }

}
