using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

// x64 libwebp 1.6.0, src/webp/decode.h. Decode directly to the requested surface.
internal static class WebPicture {
    const string Library="libwebpdecoder.dll";
    [StructLayout(LayoutKind.Explicit,Size=240)]
    struct Config {
        [FieldOffset(40)] public int mode;
        [FieldOffset(52)] public int external;
        [FieldOffset(56)] public IntPtr pixels;
        [FieldOffset(64)] public int stride;
        [FieldOffset(72)] public UIntPtr capacity;
        [FieldOffset(188)] public int scale;
        [FieldOffset(192)] public int width;
        [FieldOffset(196)] public int height;
    }
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    [DllImport(Library)] static extern int WebPInitDecoderConfigInternal(out Config cfg,int version);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    [DllImport(Library)] static extern int WebPGetInfo(IntPtr data,UIntPtr len,out int width,out int height);
    [DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory | DllImportSearchPath.System32)]
    [DllImport(Library)] static extern int WebPDecode(IntPtr data,UIntPtr len,ref Config cfg);

    internal static Bitmap Load(FileStream input,int edge,out Size actual){
        Config c;
        if(WebPInitDecoderConfigInternal(out c,0x210)==0)throw new IOException("Incompatible WebP decoder");
        long length=input.Length;
        if(length<12||length>Int32.MaxValue)throw new IOException("Invalid WebP size");
        using(var map=MemoryMappedFile.CreateFromFile(input,null,0,MemoryMappedFileAccess.Read,null,HandleInheritability.None,true))
        using(var view=map.CreateViewAccessor(0,length,MemoryMappedFileAccess.Read)){
            IntPtr src=view.SafeMemoryMappedViewHandle.DangerousGetHandle();
            var bytes=new UIntPtr((ulong)length);
            int w,h;
            if(WebPGetInfo(src,bytes,out w,out h)==0||w<=0||h<=0||(long)w*h>135000000)
                throw new IOException("Unsupported WebP picture");
            actual=new Size(w,h);
            Size size=WindowsImage.Target(w,h,edge);
            c.width=size.Width;c.height=size.Height;c.scale=size==actual?0:1;
            c.mode=8; // MODE_bgrA, premultiplied
            c.external=1;
            var result=new Bitmap(c.width,c.height,PixelFormat.Format32bppPArgb);
            try{
                var bits=result.LockBits(new Rectangle(Point.Empty,size),ImageLockMode.WriteOnly,result.PixelFormat);
                try{
                    c.pixels=bits.Scan0;c.stride=bits.Stride;
                    c.capacity=new UIntPtr(checked((uint)(bits.Stride*size.Height)));
                    if(WebPDecode(src,bytes,ref c)!=0)throw new IOException("WebP decode failed");
                }finally{result.UnlockBits(bits);}
                return result;
            }catch{result.Dispose();throw;}
        }
    }
}
