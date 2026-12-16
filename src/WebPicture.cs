using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Runtime.InteropServices;

// x64 libwebp 1.6.0, src/webp/decode.h. Supports static WebP and low-RAM streaming animated WebP.
internal static class WebPicture {

#if LINUX
    const string Library="libwebp.so.7";
#else
    const string Library="libwebpdecoder.dll";
#endif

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

    internal static bool IsWebP(byte[] header,int len){
        return len>=12&&header[0]=='R'&&header[1]=='I'&&header[2]=='F'&&header[3]=='F'
            &&header[8]=='W'&&header[9]=='E'&&header[10]=='B'&&header[11]=='P';
    }
    static bool Tag(byte[] b,int off,string id){
        return off+4<=b.Length&&b[off]==id[0]&&b[off+1]==id[1]&&b[off+2]==id[2]&&b[off+3]==id[3];
    }
    static int U24(byte[] b,int off){return b[off]|(b[off+1]<<8)|(b[off+2]<<16);}
    static void PutU32(byte[] b,int off,int v){b[off]=(byte)v;b[off+1]=(byte)(v>>8);b[off+2]=(byte)(v>>16);b[off+3]=(byte)(v>>24);}
    static void PutU24(byte[] b,int off,int v){b[off]=(byte)v;b[off+1]=(byte)(v>>8);b[off+2]=(byte)(v>>16);}

    static Bitmap DecodeBytes(byte[] webp,int edge,out Size actual){
        Config c;
        if(WebPInitDecoderConfigInternal(out c,0x210)==0)throw new IOException("Incompatible WebP decoder");
        var pin=GCHandle.Alloc(webp,GCHandleType.Pinned);
        try{
            IntPtr src=pin.AddrOfPinnedObject();
            var bytes=new UIntPtr((ulong)webp.Length);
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
        }finally{pin.Free();}
    }

    static byte[] WrapFrame(byte[] src,int off,int len,int fw,int fh){
        bool hasAlph=len>=8&&Tag(src,off,"ALPH");
        int extra=hasAlph?18:0;
        var buf=new byte[12+extra+len];
        buf[0]=(byte)'R';buf[1]=(byte)'I';buf[2]=(byte)'F';buf[3]=(byte)'F';
        PutU32(buf,4,4+extra+len);
        buf[8]=(byte)'W';buf[9]=(byte)'E';buf[10]=(byte)'B';buf[11]=(byte)'P';
        if(hasAlph){
            buf[12]=(byte)'V';buf[13]=(byte)'P';buf[14]=(byte)'8';buf[15]=(byte)'X';
            PutU32(buf,16,10);
            buf[20]=0x10;
            PutU24(buf,24,fw-1);PutU24(buf,27,fh-1);
        }
        Buffer.BlockCopy(src,off,buf,12+extra,len);
        return buf;
    }

    struct AnmfFrame { public int off,len,x,y,w,h,delay; public bool disposeBg,noBlend; }

    // Streams frames on demand onto one reusable canvas instead of keeping all decoded bitmaps in RAM.
    sealed class WebpStream:IAnimSource {
        readonly byte[] data;
        readonly AnmfFrame[] list;
        readonly Color bg;
        Bitmap canvas;
        int current=-1;
        public Size Size {get;private set;}
        public int Count {get{return list.Length;}}
        public int Repeats {get;private set;}
        public int Delay(int i){return list[i].delay;}
        public WebpStream(byte[] raw,AnmfFrame[] frames,Size sz,Color back,int rep){
            data=raw;list=frames;Size=sz;bg=back;Repeats=rep;
            canvas=new Bitmap(sz.Width,sz.Height,PixelFormat.Format32bppPArgb);
        }
        void Apply(int i){
            var f=list[i];
            if(i>0&&list[i-1].disposeBg){
                var prev=list[i-1];
                using(var g=Graphics.FromImage(canvas)){
                    g.CompositingMode=CompositingMode.SourceCopy;
                    using(var br=new SolidBrush(bg))g.FillRectangle(br,prev.x,prev.y,prev.w,prev.h);
                }
            }
            Size ignored;
            using(var sub=DecodeBytes(WrapFrame(data,f.off,f.len,f.w,f.h),0,out ignored))
            using(var g=Graphics.FromImage(canvas)){
                g.CompositingMode=f.noBlend?CompositingMode.SourceCopy:CompositingMode.SourceOver;
                g.DrawImage(sub,f.x,f.y,f.w,f.h);
            }
        }
        public Bitmap Frame(int index){
            if(index<current||current<0){
                using(var g=Graphics.FromImage(canvas))g.Clear(Color.Transparent);
                current=-1;
            }
            while(current<index)Apply(++current);
            return canvas;
        }
        public void Dispose(){if(canvas!=null){canvas.Dispose();canvas=null;}}
    }

    internal static GifPlayer TryOpenAnimation(byte[] data){
        if(!IsWebP(data,data.Length))return null;
        int cw=0,ch=0,repeats=-1;
        bool animated=false;
        Color bg=Color.Transparent;
        var list=new List<AnmfFrame>();
        int pos=12;
        while(pos+8<=data.Length){
            int size=(int)BitConverter.ToUInt32(data,pos+4);
            int payload=pos+8;
            if(size<0||payload+size>data.Length)break;
            if(Tag(data,pos,"VP8X")&&size>=10){
                animated=(data[payload]&0x02)!=0;
                cw=1+U24(data,payload+4);ch=1+U24(data,payload+7);
                if(!animated||cw<=0||ch<=0||(long)cw*ch>135000000)return null;
            }else if(Tag(data,pos,"ANIM")&&size>=6){
                bg=Color.FromArgb(data[payload+3],data[payload+2],data[payload+1],data[payload]);
                int loops=BitConverter.ToUInt16(data,payload+4);
                repeats=loops==0?-1:loops-1;
            }else if(Tag(data,pos,"ANMF")&&animated&&size>16&&cw>0&&ch>0){
                int dur=U24(data,payload+12),flags=data[payload+15];
                list.Add(new AnmfFrame{
                    off=payload+16,len=size-16,
                    x=2*U24(data,payload),y=2*U24(data,payload+3),
                    w=1+U24(data,payload+6),h=1+U24(data,payload+9),
                    delay=dur<16?100:dur,disposeBg=(flags&0x01)!=0,noBlend=(flags&0x02)!=0
                });
            }
            pos=payload+size+(size&1);
        }
        if(list.Count<=1)return null;
        return GifPlayer.FromSource(new WebpStream(data,list.ToArray(),new Size(cw,ch),bg,repeats));
    }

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
                    if(WebPDecode(src,bytes,ref c)!=0){
                        result.UnlockBits(bits);bits=null;result.Dispose();result=null;
                        input.Position=0;
                        var raw=new byte[length];
                        input.Read(raw,0,raw.Length);
                        using(var anim=TryOpenAnimation(raw)){
                            if(anim==null)throw new IOException("WebP decode failed");
                            actual=anim.Size;
                            using(var f0=anim.Render())return ScaleBitmap(f0,WindowsImage.Target(actual.Width,actual.Height,edge));
                        }
                    }
                }finally{if(bits!=null&&result!=null)result.UnlockBits(bits);}
                return result;
            }catch{if(result!=null)result.Dispose();throw;}
        }
    }
    static Bitmap ScaleBitmap(Bitmap src,Size target){
        if(src.Size==target)return (Bitmap)src.Clone();
        var dst=new Bitmap(target.Width,target.Height,PixelFormat.Format32bppPArgb);
        using(var g=Graphics.FromImage(dst)){
            g.CompositingMode=CompositingMode.SourceCopy;
            g.InterpolationMode=InterpolationMode.HighQualityBilinear;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(src,0,0,target.Width,target.Height);
        }
        return dst;
    }
}
