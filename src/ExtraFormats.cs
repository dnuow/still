using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

// Pure-C# decoders for QOI, TGA, streaming APNG, and EXIF/PNG metadata reading.
internal static class ExtraFormats {
    static readonly uint[] crcTable=BuildCrc();
    static uint[] BuildCrc(){
        var t=new uint[256];
        for(uint n=0;n<256;n++){
            uint c=n;
            for(int k=0;k<8;k++)c=(c&1)!=0?0xedb88320u^(c>>1):c>>1;
            t[n]=c;
        }
        return t;
    }
    static int BE32(byte[] b,int o){return (b[o]<<24)|(b[o+1]<<16)|(b[o+2]<<8)|b[o+3];}
    static int BE16(byte[] b,int o){return (b[o]<<8)|b[o+1];}
    static void PutBE32(Stream s,int v){s.WriteByte((byte)(v>>24));s.WriteByte((byte)(v>>16));s.WriteByte((byte)(v>>8));s.WriteByte((byte)v);}
    static void WriteChunk(MemoryStream s,string type,byte[] payload,int off,int len){
        PutBE32(s,len);
        byte[] hdr={(byte)type[0],(byte)type[1],(byte)type[2],(byte)type[3]};
        s.Write(hdr,0,4);
        if(len>0)s.Write(payload,off,len);
        uint c=0xffffffffu;
        for(int i=0;i<4;i++)c=crcTable[(c^hdr[i])&255]^(c>>8);
        for(int i=0;i<len;i++)c=crcTable[(c^payload[off+i])&255]^(c>>8);
        PutBE32(s,(int)(c^0xffffffffu));
    }

    struct ApngFrame { public int x,y,w,h,delay; public byte dispose,blend; public List<int[]> chunks; }

    sealed class ApngStream:IAnimSource {
        readonly byte[] raw,ihdr;
        readonly List<byte[]> shared;
        readonly ApngFrame[] list;
        Bitmap canvas,saved;
        int current=-1;
        public Size Size {get;private set;}
        public int Count {get{return list.Length;}}
        public int Repeats {get;private set;}
        public int Delay(int i){return list[i].delay;}
        public ApngStream(byte[] data,byte[] ihdrData,List<byte[]> sharedChunks,ApngFrame[] frames,Size sz,int rep){
            raw=data;ihdr=ihdrData;shared=sharedChunks;list=frames;Size=sz;Repeats=rep;
            canvas=new Bitmap(sz.Width,sz.Height,PixelFormat.Format32bppPArgb);
        }
        Bitmap DecodeFrame(ApngFrame f){
            using(var ms=new MemoryStream()){
                ms.Write(raw,0,8);
                var h=(byte[])ihdr.Clone();
                h[0]=(byte)(f.w>>24);h[1]=(byte)(f.w>>16);h[2]=(byte)(f.w>>8);h[3]=(byte)f.w;
                h[4]=(byte)(f.h>>24);h[5]=(byte)(f.h>>16);h[6]=(byte)(f.h>>8);h[7]=(byte)f.h;
                WriteChunk(ms,"IHDR",h,0,13);
                foreach(var ch in shared)ms.Write(ch,0,ch.Length);
                foreach(var c in f.chunks)WriteChunk(ms,"IDAT",raw,c[0],c[1]);
                WriteChunk(ms,"IEND",raw,0,0);
                ms.Position=0;
                using(var img=Image.FromStream(ms,false,false))return new Bitmap(img);
            }
        }
        void Apply(int i){
            var f=list[i];
            if(i>0){
                var prev=list[i-1];
                if(prev.dispose==1){
                    using(var g=Graphics.FromImage(canvas)){g.CompositingMode=CompositingMode.SourceCopy;g.FillRectangle(Brushes.Transparent,prev.x,prev.y,prev.w,prev.h);}
                }else if(prev.dispose==2&&saved!=null){
                    using(var g=Graphics.FromImage(canvas)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(saved,0,0);}
                }
            }
            if(f.dispose==2){
                if(saved==null)saved=new Bitmap(Size.Width,Size.Height,PixelFormat.Format32bppPArgb);
                using(var g=Graphics.FromImage(saved)){g.CompositingMode=CompositingMode.SourceCopy;g.DrawImageUnscaled(canvas,0,0);}
            }
            using(var sub=DecodeFrame(f))
            using(var g=Graphics.FromImage(canvas)){
                g.CompositingMode=f.blend==0?CompositingMode.SourceCopy:CompositingMode.SourceOver;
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
        public void Dispose(){
            if(canvas!=null){canvas.Dispose();canvas=null;}
            if(saved!=null){saved.Dispose();saved=null;}
        }
    }

    internal static GifPlayer TryOpenApng(byte[] data){
        if(data.Length<33)return null;
        byte[] ihdr=null;
        var shared=new List<byte[]>();
        var frames=new List<ApngFrame>();
        bool hasActl=false;
        int cw=0,ch=0,repeats=-1,pos=8;
        ApngFrame? cur=null;
        while(pos+12<=data.Length){
            int len=BE32(data,pos);
            if(len<0||pos+12+len>data.Length)break;
            string tag=Encoding.ASCII.GetString(data,pos+4,4);
            int pay=pos+8;
            if(tag=="IHDR"&&len==13){
                ihdr=new byte[13];Buffer.BlockCopy(data,pay,ihdr,0,13);
                cw=BE32(ihdr,0);ch=BE32(ihdr,4);
                if(cw<=0||ch<=0||(long)cw*ch>135000000)return null;
            }else if(tag=="acTL"&&len>=8){
                hasActl=true;
                int plays=BE32(data,pay+4);
                repeats=plays==0?-1:plays-1;
            }else if(tag=="PLTE"||tag=="tRNS"){
                var copy=new byte[len+12];Buffer.BlockCopy(data,pos,copy,0,copy.Length);
                shared.Add(copy);
            }else if(tag=="fcTL"&&hasActl&&len>=26){
                if(cur!=null&&cur.Value.chunks.Count>0)frames.Add(cur.Value);
                int num=BE16(data,pay+20),den=BE16(data,pay+22);
                int ms=den==0?num*10:(int)Math.Round(num*1000d/den);
                cur=new ApngFrame{
                    w=BE32(data,pay+4),h=BE32(data,pay+8),x=BE32(data,pay+12),y=BE32(data,pay+16),
                    delay=ms<16?100:ms,dispose=data[pay+24],blend=data[pay+25],chunks=new List<int[]>()
                };
            }else if(tag=="IDAT"&&cur!=null){
                cur.Value.chunks.Add(new[]{pay,len});
            }else if(tag=="fdAT"&&cur!=null&&len>4){
                cur.Value.chunks.Add(new[]{pay+4,len-4});
            }else if(tag=="IEND")break;
            pos+=12+len;
        }
        if(cur!=null&&cur.Value.chunks.Count>0)frames.Add(cur.Value);
        if(!hasActl||ihdr==null||frames.Count<=1)return null;
        return GifPlayer.FromSource(new ApngStream(data,ihdr,shared,frames.ToArray(),new Size(cw,ch),repeats));
    }

    internal static List<string[]> ReadMeta(string path){
        var list=new List<string[]>();
        if(String.IsNullOrEmpty(path)||!File.Exists(path))return list;
        // 1. Fast PNG tEXt header scan (Software / Author / Title / Source).
        try{
            using(var fs=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                byte[] sig=new byte[8];
                if(fs.Read(sig,0,8)==8&&sig[0]==137&&sig[1]==80&&sig[2]==78&&sig[3]==71){
                    byte[] hdr=new byte[8];
                    while(fs.Read(hdr,0,8)==8&&list.Count<4){
                        int len=BE32(hdr,0);
                        string tag=Encoding.ASCII.GetString(hdr,4,4);
                        if(tag=="IDAT"||tag=="IEND"||len<0||len>65536)break;
                        if(tag=="tEXt"&&len>2){
                            var buf=new byte[len];
                            if(fs.Read(buf,0,len)==len){
                                int nul=Array.IndexOf(buf,(byte)0);
                                if(nul>0&&nul<len-1){
                                    string k=Encoding.ASCII.GetString(buf,0,nul);
                                    if(k=="Software"||k=="Author"||k=="Artist"||k=="Title"||k=="Source"){
                                        string v=Encoding.UTF8.GetString(buf,nul+1,Math.Min(80,len-nul-1)).Replace("\r"," ").Replace("\n"," ").Trim();
                                        if(v.Length>0)list.Add(new[]{k.ToUpperInvariant().Substring(0,Math.Min(4,k.Length)),v});
                                    }
                                }
                            }
                            fs.Seek(4,SeekOrigin.Current);
                        }else fs.Seek(len+4,SeekOrigin.Current);
                    }
                    return list;
                }
            }
        }catch(Exception){}
        // 2. EXIF via GDI+ PropertyItems (JPEG / TIFF).
        try{
            using(var fs=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            using(var img=Image.FromStream(fs,false,false)){
                Func<int,string> str=id=>{
                    try{var p=img.GetPropertyItem(id);return p!=null&&p.Value!=null?Encoding.ASCII.GetString(p.Value).TrimEnd('\0').Trim():"";}catch{return "";}
                };
                Func<int,double?> rat=id=>{
                    try{
                        var p=img.GetPropertyItem(id);
                        if(p==null||p.Value==null||p.Value.Length<8)return null;
                        uint a=BitConverter.ToUInt32(p.Value,0),b=BitConverter.ToUInt32(p.Value,4);
                        return b==0?(double?)null:(double)a/b;
                    }catch{return null;}
                };
                string cam=str(0x0110);if(cam.Length>0)list.Add(new[]{"CAM",cam});
                var parts=new List<string>();
                var fnum=rat(0x829D);if(fnum!=null)parts.Add("f/"+fnum.Value.ToString("0.#"));
                var exp=rat(0x829A);if(exp!=null&&exp.Value>0)parts.Add(exp.Value<1?"1/"+Math.Round(1/exp.Value)+"s":exp.Value.ToString("0.#")+"s");
                try{var iso=img.GetPropertyItem(0x8827);if(iso!=null&&iso.Value!=null&&iso.Value.Length>=2)parts.Add("ISO "+BitConverter.ToUInt16(iso.Value,0));}catch{}
                if(parts.Count>0)list.Add(new[]{"SHOT",String.Join("  ·  ",parts)});
                string taken=str(0x9003);if(taken.Length>0)list.Add(new[]{"EXIF",taken});
                string artist=str(0x013B);if(artist.Length>0)list.Add(new[]{"ART",artist});
            }
        }catch(Exception){}
        return list;
    }
    internal static bool IsQoi(byte[] head,int len){
        return len>=14&&head[0]=='q'&&head[1]=='o'&&head[2]=='i'&&head[3]=='f';
    }
    static readonly HashSet<string> rawExts=new HashSet<string>(StringComparer.OrdinalIgnoreCase){".cr2",".nef",".arw",".dng",".orf",".rw2"};
    internal static Bitmap TryLoad(FileStream input,string path,int edge,out Size actual){
        actual=Size.Empty;
        long len=input.Length;
        if(len<14||len>128*1024*1024)return null;
        byte[] head=new byte[18];
        input.Position=0;
        int got=input.Read(head,0,head.Length);
        input.Position=0;
        if(WebPicture.IsWebP(head,got))return WebPicture.Load(input,edge,out actual);
        if(IsQoi(head,got))return Scale(DecodeQoi(ReadAll(input,len)),edge,out actual);
        string ext=Path.GetExtension(path);
        if(String.Equals(ext,".tga",StringComparison.OrdinalIgnoreCase)&&got==18)
            return Scale(DecodeTga(ReadAll(input,len)),edge,out actual);
        if(rawExts.Contains(ext)){
            var rawBmp=DecodeRawPreview(input,len);
            if(rawBmp!=null)return Scale(rawBmp,edge,out actual);
        }
        return null;
    }
    static uint U16(byte[] b,int o,bool le){return le?(uint)(b[o]|(b[o+1]<<8)):(uint)((b[o]<<8)|b[o+1]);}
    static uint U32(byte[] b,int o,bool le){
        return le?(uint)(b[o]|(b[o+1]<<8)|(b[o+2]<<16)|(b[o+3]<<24))
                 :(uint)((b[o]<<24)|(b[o+1]<<16)|(b[o+2]<<8)|b[o+3]);
    }
    static Bitmap DecodeRawPreview(FileStream fs,long fileLen){
        try{
            byte[] hdr=new byte[8];
            fs.Position=0;
            if(fs.Read(hdr,0,8)!=8)return null;
            bool le=hdr[0]=='I'&&hdr[1]=='I',be=hdr[0]=='M'&&hdr[1]=='M';
            long bestOff=-1,bestLen=0;
            if(le||be){
                var queue=new Queue<long>();
                var seen=new HashSet<long>();
                uint first=U32(hdr,4,le);
                if(first>=8&&first<fileLen)queue.Enqueue(first);
                while(queue.Count>0&&seen.Count<32){
                    long ifd=queue.Dequeue();
                    if(!seen.Add(ifd)||ifd+2>fileLen)continue;
                    fs.Position=ifd;
                    byte[] cb=new byte[2];
                    if(fs.Read(cb,0,2)!=2)continue;
                    int entries=(int)U16(cb,0,le);
                    if(entries<=0||entries>256||ifd+2+entries*12+4>fileLen)continue;
                    var table=new byte[entries*12+4];
                    if(fs.Read(table,0,table.Length)!=table.Length)continue;
                    long jpgOff=0,jpgLen=0,stripOff=0,stripLen=0;
                    int comp=0;
                    for(int i=0;i<entries;i++){
                        int o=i*12;
                        uint tag=U16(table,o,le),type=U16(table,o+2,le),cnt=U32(table,o+4,le),val=U32(table,o+8,le);
                        uint v=(type==3&&cnt==1)?U16(table,o+8,le):val;
                        if(tag==0x0103)comp=(int)v;
                        else if(tag==0x0201)jpgOff=v;
                        else if(tag==0x0202)jpgLen=v;
                        else if(tag==0x0111&&cnt==1)stripOff=v;
                        else if(tag==0x0117&&cnt==1)stripLen=v;
                        else if(tag==0x014A&&cnt>0&&cnt<=8){
                            if(cnt==1){if(val>=8&&val<fileLen)queue.Enqueue(val);}
                            else if(val>=8&&val+cnt*4<=fileLen){
                                fs.Position=val;var sb=new byte[cnt*4];
                                if(fs.Read(sb,0,sb.Length)==sb.Length)
                                    for(int k=0;k<cnt;k++){uint sub=U32(sb,k*4,le);if(sub>=8&&sub<fileLen)queue.Enqueue(sub);}
                            }
                        }
                    }
                    if(jpgOff>0&&jpgLen>2048&&jpgOff+jpgLen<=fileLen&&jpgLen>bestLen){bestOff=jpgOff;bestLen=jpgLen;}
                    if((comp==6||comp==7)&&stripOff>0&&stripLen>2048&&stripOff+stripLen<=fileLen&&stripLen>bestLen){bestOff=stripOff;bestLen=stripLen;}
                    uint nextIfd=U32(table,entries*12,le);
                    if(nextIfd>=8&&nextIfd<fileLen)queue.Enqueue(nextIfd);
                }
            }
            if(bestOff>=0&&bestLen>0){
                var jpg=new byte[bestLen];
                fs.Position=bestOff;
                int got=0,n;
                while(got<jpg.Length&&(n=fs.Read(jpg,got,jpg.Length-got))>0)got+=n;
                if(got>3&&jpg[0]==0xff&&jpg[1]==0xd8&&jpg[2]==0xff){
                    using(var ms=new MemoryStream(jpg,0,got))
                    using(var img=Image.FromStream(ms,false,false))
                        return new Bitmap(img);
                }
            }
        }catch(Exception){}
        return null;
    }
    static byte[] ReadAll(FileStream s,long len){
        var buf=new byte[len];
        int off=0,n;
        while(off<buf.Length&&(n=s.Read(buf,off,buf.Length-off))>0)off+=n;
        return buf;
    }
    static Bitmap Scale(Bitmap src,int edge,out Size actual){
        actual=src.Size;
        Size target=WindowsImage.Target(actual.Width,actual.Height,edge);
        if(target==actual)return src;
        var dst=new Bitmap(target.Width,target.Height,PixelFormat.Format32bppPArgb);
        try{
            using(var g=Graphics.FromImage(dst)){
                g.CompositingMode=CompositingMode.SourceCopy;
                g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                g.PixelOffsetMode=PixelOffsetMode.Half;
                g.DrawImage(src,0,0,target.Width,target.Height);
            }
            src.Dispose();
            return dst;
        }catch{dst.Dispose();src.Dispose();throw;}
    }
    static int Premul(int a,int r,int g,int b){
        if(a==255)return unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;
        if(a==0)return 0;
        return (a<<24)|(((r*a+127)/255)<<16)|(((g*a+127)/255)<<8)|((b*a+127)/255);
    }

    static Bitmap DecodeQoi(byte[] data){
        int w=(data[4]<<24)|(data[5]<<16)|(data[6]<<8)|data[7];
        int h=(data[8]<<24)|(data[9]<<16)|(data[10]<<8)|data[11];
        if(w<=0||h<=0||(long)w*h>135000000)throw new IOException("Invalid QOI dimensions");
        var index=new int[64*4];
        int r=0,g=0,b=0,a=255,run=0,p=14,end=data.Length-8;
        var bmp=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        try{
            var bits=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bmp.PixelFormat);
            try{
                var row=new int[w];
                for(int y=0;y<h;y++){
                    for(int x=0;x<w;x++){
                        if(run>0)run--;
                        else if(p<end){
                            int b1=data[p++];
                            if(b1==0xfe&&p+3<=data.Length){r=data[p++];g=data[p++];b=data[p++];}
                            else if(b1==0xff&&p+4<=data.Length){r=data[p++];g=data[p++];b=data[p++];a=data[p++];}
                            else if((b1&0xc0)==0x00){int idx=(b1&0x3f)*4;r=index[idx];g=index[idx+1];b=index[idx+2];a=index[idx+3];}
                            else if((b1&0xc0)==0x40){r=(r+((b1>>4)&3)-2)&255;g=(g+((b1>>2)&3)-2)&255;b=(b+(b1&3)-2)&255;}
                            else if((b1&0xc0)==0x80&&p<data.Length){
                                int b2=data[p++],vg=(b1&0x3f)-32;
                                r=(r+vg-8+((b2>>4)&15))&255;g=(g+vg)&255;b=(b+vg-8+(b2&15))&255;
                            }else if((b1&0xc0)==0xc0)run=b1&0x3f;
                            int hash=((r*3+g*5+b*7+a*11)&63)*4;
                            index[hash]=r;index[hash+1]=g;index[hash+2]=b;index[hash+3]=a;
                        }
                        row[x]=Premul(a,r,g,b);
                    }
                    Marshal.Copy(row,0,IntPtr.Add(bits.Scan0,y*bits.Stride),w);
                }
            }finally{bmp.UnlockBits(bits);}
            return bmp;
        }catch{bmp.Dispose();throw;}
    }

    static Bitmap DecodeTga(byte[] data){
        int idLen=data[0],colorMap=data[1],type=data[2];
        int w=data[12]|(data[13]<<8),h=data[14]|(data[15]<<8),bpp=data[16],desc=data[17];
        if(colorMap!=0||(type!=2&&type!=10)||(bpp!=24&&bpp!=32)||w<=0||h<=0||(long)w*h>135000000)
            throw new IOException("Unsupported TGA variant");
        bool topDown=(desc&0x20)!=0,rle=type==10;
        int bytesPerPx=bpp/8,p=18+idLen;
        var pixels=new int[w*h];
        int idx=0,total=w*h;
        while(idx<total&&p<data.Length){
            if(!rle){
                if(p+bytesPerPx>data.Length)break;
                int b=data[p++],g=data[p++],r=data[p++],a=bytesPerPx==4?data[p++]:255;
                pixels[idx++]=Premul(a,r,g,b);
            }else{
                int hdr=data[p++],cnt=(hdr&0x7f)+1;
                if((hdr&0x80)!=0){
                    if(p+bytesPerPx>data.Length)break;
                    int b=data[p++],g=data[p++],r=data[p++],a=bytesPerPx==4?data[p++]:255;
                    int px=Premul(a,r,g,b);
                    for(int k=0;k<cnt&&idx<total;k++)pixels[idx++]=px;
                }else{
                    for(int k=0;k<cnt&&idx<total&&p+bytesPerPx<=data.Length;k++){
                        int b=data[p++],g=data[p++],r=data[p++],a=bytesPerPx==4?data[p++]:255;
                        pixels[idx++]=Premul(a,r,g,b);
                    }
                }
            }
        }
        var bmp=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
        try{
            var bits=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.WriteOnly,bmp.PixelFormat);
            try{
                for(int y=0;y<h;y++){
                    int srcY=topDown?y:h-1-y;
                    Marshal.Copy(pixels,srcY*w,IntPtr.Add(bits.Scan0,y*bits.Stride),w);
                }
            }finally{bmp.UnlockBits(bits);}
            return bmp;
        }catch{bmp.Dispose();throw;}
    }
}
