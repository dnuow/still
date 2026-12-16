using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// WIC is shipped with Windows. Unused COM slots keep the order in wincodec.h.
internal static class WindowsImage {
    [ComImport,Guid("ec5ec8a9-c395-4314-9c77-54d7a935ff70"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Factory {
        void Filename(); void Stream();
        void FromFile(IntPtr handle,IntPtr vendor,int flags,out Decoder decoder);
        void Info(); void CreateDecoder(); void Encoder(); void Palette(); void Converter();
        void CreateBitmapScaler(out Scaler scaler);
    }
    [ComImport,Guid("9edde9e7-8dee-47ea-99df-e6faf2ed44bf"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Decoder {
        void Query(); void Init(); void Container(); void Info(); void Palette();
        void Metadata(); void Preview(); void Contexts(); void Thumbnail();void Count();
        void FrameAt(int n,out Frame frame);
    }
    [ComImport,Guid("00000120-a8f2-4877-ba0a-fd2b6645fb94"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Source {
        void GetSize(out int w,out int h);
        void Format(); void Resolution(); void Palette();
        void CopyPixels(IntPtr rect,int stride,int bytes,IntPtr pixels);
    }
    [ComImport,Guid("3b16811b-6a43-4ec9-a813-3d930c13b940"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Frame {
        void GetSize(out int w,out int h);
        void Format(); void Resolution(); void Palette(); void Copy();
        void Reader(out Metadata m);void ColorContexts();[PreserveSig]int Thumbnail(out Source preview);
    }
    [ComImport,Guid("00000302-a8f2-4877-ba0a-fd2b6645fb94"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Scaler {
        void GetSize();void Format();void Resolution();void Palette();void Copy();
        void Init(Source source,int w,int h,int interpolation);
    }
    [StructLayout(LayoutKind.Explicit,Size=24)]
    struct Prop { [FieldOffset(0)] public ushort type; [FieldOffset(8)] public ushort n; }
    [ComImport,Guid("30989668-e1c9-4597-b395-458eedb808df"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Metadata {
        void Format();void Location();
        [PreserveSig]int Read([MarshalAs(UnmanagedType.LPWStr)]string path,out Prop value);
    }
    [DllImport("ole32.dll")]static extern int PropVariantClear(ref Prop pv);
    [DllImport("WindowsCodecs.dll",PreserveSig=false)]
    static extern void WICConvertBitmapSource(ref Guid format,Source source,out Source output);

#if LINUX
    static readonly Type ComFactory=null;
#else
    static readonly Type ComFactory=Type.GetTypeFromCLSID(new Guid("cacaf262-9370-4615-a13b-9f5539da4c0a"));
#endif

    static void Release(object obj){if(obj!=null)Marshal.ReleaseComObject(obj);}
    static int Orientation(Frame frame){
        Metadata reader=null;
        try{
            frame.Reader(out reader);
            foreach(var key in new[]{"/app1/ifd/{ushort=274}","/ifd/{ushort=274}"}){
                Prop v;
                if(reader.Read(key,out v)<0)continue;
                try{if(v.type==18&&v.n>=1&&v.n<=8)return v.n;}
                finally{PropVariantClear(ref v);}
            }
        }catch(COMException){}finally{Release(reader);}
        return 1;
    }
    internal static Size Target(int w,int h,int edge){
        double z=1;
        if(edge<0){
            double pixels=edge==-1?1550000d:Math.Min(1550000d,-(double)edge);
            z=Math.Min(1,Math.Min(2400d/Math.Max(w,h),Math.Sqrt(pixels/w/h)));
        }
        if(edge>0)z=Math.Min(1,edge/(double)Math.Max(w,h));
        return new Size(Math.Max(1,(int)Math.Round(w*z)),Math.Max(1,(int)Math.Round(h*z)));
    }
    public static Bitmap Load(string path,int edge,out Size actual,bool allowPreview=true){
#if LINUX
        return LinuxImage.Load(path,edge,out actual);
    }
    static Bitmap LoadWic(string path,int edge,out Size actual,bool allowPreview){
#endif
        using(var input=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            var factory=(Factory)Activator.CreateInstance(ComFactory);
            Decoder decoder=null;Frame f=null;Scaler scaler=null;Source output=null,embedded=null;
            try{
                try{factory.FromFile(input.SafeFileHandle.DangerousGetHandle(),IntPtr.Zero,0,out decoder);}
                catch(COMException){
                    var alt=ExtraFormats.TryLoad(input,path,edge,out actual);
                    if(alt!=null)return alt;
                    throw;
                }
                decoder.FrameAt(0,out f);
                int w,h;f.GetSize(out w,out h);
                if(w<=0||h<=0||(long)w*h>135000000)throw new IOException("Unsupported image dimensions");
                int angle=Orientation(f);
                actual=angle>=5?new Size(h,w):new Size(w,h);
                Size target=Target(w,h,edge);
                Source src=(Source)f;
                if(w!=target.Width||h!=target.Height){
                    w=target.Width;h=target.Height;
                    // A matching EXIF preview is enough for the grid. Never use it for viewing or edits.
                    if(allowPreview&&edge>0&&f.Thumbnail(out embedded)>=0&&embedded!=null){
                        int tw,th;embedded.GetSize(out tw,out th);
                        if(tw>=w*.82&&th>=h*.82&&Math.Abs((double)tw*h/((double)th*w)-1)<.03)src=embedded;
                    }
                    if(allowPreview&&edge>0&&angle==1&&src==(Source)f){
                        var quick=ProgressivePreview.TryRead(path,actual.Width,actual.Height,target);
                        if(quick!=null)return quick;
                    }
                    factory.CreateBitmapScaler(out scaler);
                    scaler.Init(src,w,h,3);src=(Source)scaler;
                }
                var format=new Guid("6fddc324-4e03-4bfe-b185-3d77768dc910");
                WICConvertBitmapSource(ref format,src,out output);
                var result=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                try{
                    var bits=result.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,result.PixelFormat);
                    try{output.CopyPixels(IntPtr.Zero,bits.Stride,checked(bits.Stride*h),bits.Scan0);}
                    finally{result.UnlockBits(bits);}
                    if(angle>1)result.RotateFlip((RotateFlipType)new[]{0,0,4,2,6,5,1,7,3}[angle]);
                    return result;
                }catch{result.Dispose();throw;}
            }finally{Release(output);Release(scaler);Release(embedded);Release(f);Release(decoder);Release(factory);GC.KeepAlive(input);}
        }
    }
}
