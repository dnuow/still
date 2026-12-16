using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;

static class LinuxImage {
    [DllImport("libstilldecode.so")]
    static extern int still_open(string path,out IntPtr decoder,out int w,out int h,out int orientation);
    [DllImport("libstilldecode.so")]
    static extern int still_read(IntPtr decoder,IntPtr pixels,int stride,int width,int height);
    [DllImport("libstilldecode.so")]
    static extern void still_free(IntPtr decoder);
    static Bitmap ReadRows(string path,int edge,out Size actual){
        IntPtr decoder=IntPtr.Zero;
        actual=Size.Empty;
        try{
            int w,h,angle;
            int rc=still_open(path,out decoder,out w,out h,out angle);
            if(rc==0)return null;
            if(rc<0)throw new InvalidDataException("Invalid image header");
            actual=angle>=5&&angle<=8?new Size(h,w):new Size(w,h);
            var size=WindowsImage.Target(w,h,edge);
            var result=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppArgb);
            try{
                var bits=result.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.WriteOnly,result.PixelFormat);
                try{
                    if(still_read(decoder,bits.Scan0,bits.Stride,size.Width,size.Height)==0)
                        throw new InvalidDataException("Invalid image data");
                }finally{result.UnlockBits(bits);}
                if(angle>=2&&angle<=8)
                    Transform(ref result,(RotateFlipType)new[]{0,0,4,2,6,5,1,7,3}[angle]);
                return result;
            }catch{result.Dispose();throw;}
        }finally{if(decoder!=IntPtr.Zero)still_free(decoder);}
    }
    internal static void Transform(ref Bitmap bitmap,RotateFlipType mode){
        int code=(int)mode,turn=code&3;
        int w=bitmap.Width,h=bitmap.Height;
        var dest=new Bitmap(turn%2==0?w:h,turn%2==0?h:w,PixelFormat.Format32bppArgb);
        try{
            using(var g=Graphics.FromImage(dest)){
                g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                if((code&4)!=0){g.TranslateTransform(dest.Width,0);g.ScaleTransform(-1,1);}
                g.TranslateTransform(turn==1?h:turn==2?w:0,turn==2?h:turn==3?w:0);
                g.RotateTransform(turn*90);
                g.DrawImage(bitmap,new Rectangle(0,0,w,h),0,0,w,h,GraphicsUnit.Pixel);
            }
        }catch{dest.Dispose();throw;}
        bitmap.Dispose();bitmap=dest;
    }
    // libgdiplus exposes only the current frame's delay. Walk GIF sub-blocks
    // so compressed image bytes cannot be mistaken for control records.
    public static void FrameDelays(byte[] bytes,int[] delays){
        int pos=13+((bytes[10]&128)==0?0:6<<(bytes[10]&7));
        int frame=0,delay=100;
        while(pos<bytes.Length&&frame<delays.Length){
            byte tag=bytes[pos++];
            if(tag==0x21&&pos<bytes.Length){
                if(bytes[pos++]==0xf9&&pos+5<bytes.Length&&bytes[pos]==4){
                    int value=BitConverter.ToUInt16(bytes,pos+2)*10;
                    delay=value<20?100:value;
                }
            }else if(tag==0x2c&&pos+9<bytes.Length){
                int packed=bytes[pos+8];
                pos+=10+((packed&128)==0?0:6<<(packed&7));
                delays[frame++]=delay;delay=100;
            }else return;
            while(pos<bytes.Length&&bytes[pos]!=0)pos+=1+bytes[pos];
            pos++;
        }
    }
    public static Bitmap Load(string path,int edge,out Size actual){
        using(var input=File.OpenRead(path)){
            var other=ExtraFormats.TryLoad(input,path,edge,out actual);
            if(other!=null)return other;
            var rows=ReadRows(path,edge,out actual);
            if(rows!=null)return rows;
            input.Position=0;
            using(var src=Image.FromStream(input)){
                if((long)src.Width*src.Height>135000000)throw new IOException("Unsupported image dimensions");
                if(src.PropertyIdList.Contains(274)){
                    int orientation=src.GetPropertyItem(274).Value[0];
                    int[] turns={0,0,4,2,6,5,1,7,3};
                    if(orientation>=2&&orientation<=8)src.RotateFlip((RotateFlipType)turns[orientation]);
                }
                actual=src.Size;
                Size size=WindowsImage.Target(src.Width,src.Height,edge);
                var output=new Bitmap(size.Width,size.Height,PixelFormat.Format32bppArgb);
                try{
                    using(var g=Graphics.FromImage(output)){
                        if(size!=actual)g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(src,new Rectangle(Point.Empty,size),0,0,actual.Width,actual.Height,GraphicsUnit.Pixel);
                    }
                    return output;
                }catch{output.Dispose();throw;}
            }
        }
    }
}
partial class Still {
    [DllImport("libc.so.6",EntryPoint="strverscmp")]
    static extern int NaturalOrder(string a,string b);
    int windowDrag;
    Point windowDragStart;
    Rectangle dragBounds;
    int LinuxEdge(Point p){
        if(full||WindowState!=FormWindowState.Normal)return 0;
        return (p.X<5?1:p.X>=W-5?2:0)|(p.Y<4?4:p.Y>=H-5?8:0);
    }
    void StartWindowDrag(int edge){
        windowDragStart=Cursor.Position;dragBounds=Bounds;windowDrag=edge;Capture=true;
    }
    bool LinuxMotion(Point p){
        if(windowDrag!=0){
            int x=Cursor.Position.X-windowDragStart.X,y=Cursor.Position.Y-windowDragStart.Y;
            var r=dragBounds;
            if(windowDrag==16)r.Offset(x,y);
            if((windowDrag&1)!=0){x=Math.Min(x,r.Width-MinimumSize.Width);r.X+=x;r.Width-=x;}
            if((windowDrag&2)!=0)r.Width=Math.Max(MinimumSize.Width,r.Width+x);
            if((windowDrag&4)!=0){y=Math.Min(y,r.Height-MinimumSize.Height);r.Y+=y;r.Height-=y;}
            if((windowDrag&8)!=0)r.Height=Math.Max(MinimumSize.Height,r.Height+y);
            Bounds=r;return true;
        }
        int edge=LinuxEdge(p);
        if(edge==0||Capture)return false;
        Cursor=edge<3?Cursors.SizeWE:edge==4||edge==8?Cursors.SizeNS:
               edge==5||edge==10?Cursors.SizeNWSE:Cursors.SizeNESW;
        return true;
    }
    static string Arg(string arg){return "\""+arg.Replace("\\","\\\\").Replace("\"","\\\"")+"\"";}
    static string RunDesktop(string program,params string[] args){
        var start=new ProcessStartInfo(program,String.Join(" ",args.Select(Arg))){
            UseShellExecute=false,RedirectStandardOutput=true};
        if(program=="xdg-open"||program=="gnome-control-center"){
            start.RedirectStandardOutput=false;
            using(Process.Start(start)){}
            return "";
        }
        using(var process=Process.Start(start)){
            var result=process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();
            if(process.ExitCode!=0)throw new IOException(program+" failed");
            return result;
        }
    }
    static int SHFileOperation(ref SHFILEOPSTRUCT op){
        if(op.wFunc!=3)return 1;
        var files=op.pFrom.Split(new[]{'\0'},StringSplitOptions.RemoveEmptyEntries);
        RunDesktop("gio",new[]{"trash","--"}.Concat(files).ToArray());return 0;
    }
    static string DesktopPath(){
        try{
            var dark=RunDesktop("gsettings","get","org.gnome.desktop.interface","color-scheme").Contains("prefer-dark");
            var uri=RunDesktop("gsettings","get","org.gnome.desktop.background",dark?"picture-uri-dark":"picture-uri").Trim('\'');
            if(new Uri(uri).IsFile)return new Uri(uri).LocalPath;
        }catch(Exception){}
        return Path.Combine(home,"wallpaper.jpg");
    }
    void SetLinuxBackground(string path){
        if(wallMonitor>=0&&wallTarget!=1)throw new NotSupportedException("Choose All displays on Linux.");
        if(!(Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP")??"").ToUpperInvariant().Contains("GNOME"))
            throw new NotSupportedException("Applying a wallpaper requires a GNOME desktop.");
        string uri=new Uri(path).AbsoluteUri;
        if(wallTarget!=1){
            RunDesktop("gsettings","set","org.gnome.desktop.background","picture-uri",uri);
            RunDesktop("gsettings","set","org.gnome.desktop.background","picture-uri-dark",uri);
        }
        if(wallTarget!=0)RunDesktop("gsettings","set","org.gnome.desktop.screensaver","picture-uri",uri);
        wallPath=DesktopPath();DetectDesktop();Palette();
    }
    static void DragBar(Form form){
        if(form is Still){
            if(form.WindowState==FormWindowState.Normal)((Still)form).StartWindowDrag(16);
            return;
        }
        var from=Cursor.Position;var origin=form.Location;
        MouseEventHandler move=(s,e)=>{
            if(form.WindowState==FormWindowState.Normal)form.Location=origin+new Size(Cursor.Position.X-from.X,Cursor.Position.Y-from.Y);
        };
        MouseEventHandler up=null;
        up=(s,e)=>{form.MouseMove-=move;form.MouseUp-=up;form.Capture=false;};
        form.MouseMove+=move;form.MouseUp+=up;form.Capture=true;
    }
    void LinuxEvents(){
        if(test)return;
        AllowDrop=true;
        DragEnter+=(s,e)=>e.Effect=e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;
        DragDrop+=(s,e)=>{var files=e.Data.GetData(DataFormats.FileDrop) as string[];if(files!=null)Safe(()=>Open(files));};
        Activated+=(s,e)=>{
            if(!On("sync"))return;
            string latest=DesktopPath();
            if(latest!=wallPath){
                wallPath=latest;DetectDesktop();artDirty=true;
                if(watcher!=null){watcher.Dispose();watcher=null;}
                Watch();debounce.Start();
            }
        };
    }
}
