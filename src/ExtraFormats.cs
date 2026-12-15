using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

// Pure-C# decoders for QOI (Quite OK Image) and TGA (Targa 24/32-bit raw & RLE).
internal static class ExtraFormats {
    internal static bool IsQoi(byte[] head,int len){
        return len>=14&&head[0]=='q'&&head[1]=='o'&&head[2]=='i'&&head[3]=='f';
    }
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
        if(String.Equals(Path.GetExtension(path),".tga",StringComparison.OrdinalIgnoreCase)&&got==18)
            return Scale(DecodeTga(ReadAll(input,len)),edge,out actual);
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
