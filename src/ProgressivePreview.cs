using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;

// For large progressive 4:2:0 and 4:4:4 photos the initial DC data already
// contains the mean colour of each 8x8 or 16x16 region. Read just those means.
// Other JPEG layouts, restart markers and incomplete scans fall back to WIC.
internal sealed class ProgressivePreview {
    readonly Stream input;
    readonly int[] quant=new int[4],predictor=new int[3];
    readonly Table[] tables=new Table[4];
    int bits,left;
    sealed class Table {
        internal readonly int[] counts=new int[16];
        internal readonly int[] symbols=new int[12];
    }
    ProgressivePreview(Stream source){input=source;}
    int Byte(){
        int v=input.ReadByte();
        if(v<0)throw new EndOfStreamException();
        return v;
    }
    int Word(){return (Byte()<<8)|Byte();}
    int Bit(){
        if(left==0){
            bits=Byte();
            if(bits==255&&Byte()!=0)throw new InvalidDataException();
            left=8;
        }
        return (bits>>--left)&1;
    }
    int Mean(Table t,int channel,int step){
        int code=0,index=0;
        foreach(int count in t.counts){
            code=2*code+Bit();
            if(code<count){
                int n=t.symbols[index+code],v=0;
                for(int i=0;i<n;i++)v=v*2+Bit();
                if(n>0&&v<(1<<(n-1)))v-=(1<<n)-1;
                int dc=predictor[channel]+=v;
                if(dc < -2048||dc>2047)throw new InvalidDataException();
                return dc*step;
            }
            code-=count;index+=count;
        }
        throw new InvalidDataException();
    }
    static int Clamp(double n){return n<0?0:n>255?255:(int)(n+.5);}
    Bitmap Read(int w,int h,Size target){
        if(Word()!=0xffd8)return null;
        int block=0,plane=0;
        short[][] channels=new short[3][];
        for(int segment=0;segment<128;segment++){
            int marker=Word(),length=Word()-2;
            long end=input.Position+length;
            if(marker<0xff00||length<0||end>input.Length||end>4194304)return null;
            if(marker==0xffc2){
                if(length!=15||Byte()!=8||Word()!=h||Word()!=w||Byte()!=3||
                   Byte()!=1)return null;
                int sample=Byte();
                if((sample!=0x11&&sample!=0x22)||Byte()!=0||Word()!=0x0211||Byte()!=1||Word()!=0x0311||Byte()!=1)return null;
                block=sample==0x22?16:8;
            }else if(marker==0xffdb){
                while(input.Position<end){
                    int slot=Byte();
                    if(slot>3||end-input.Position<64)return null;
                    quant[slot]=Byte();input.Position+=63;
                }
            }else if(marker==0xffc4){
                while(input.Position<end){
                    int slot=Byte(),total=0;
                    if(slot>=16&&slot<=19){
                        int skip=0;
                        for(int i=0;i<16;i++)skip+=Byte();
                        input.Position+=skip;
                        continue;
                    }
                    if(slot>3)return null;
                    var table=tables[slot]=new Table();
                    for(int i=0;i<16;i++)total+=(table.counts[i]=Byte());
                    if(total>12)return null;
                    for(int i=0;i<total;i++)if((table.symbols[i]=Byte())>11)return null;
                }
                if(input.Position!=end)return null;
            }else if(marker==0xffda){
                if(block==8&&length==6&&plane<3){
                    if(Byte()!=1||Byte()!=plane+1)return null;
                    int table=Byte()>>4;
                    if(table>3||tables[table]==null||Word()!=0)return null;
                    int shiftDc=Byte(),step=quant[plane==0?0:1];
                    if(step==0||shiftDc>2)return null;
                    left=0;
                    short[] values=channels[plane]=new short[((w+7)/8)*((h+7)/8)];
                    for(int i=0;i<values.Length;i++)values[i]=(short)Math.Max(-2048,Math.Min(2047,Mean(tables[table],plane,step<<shiftDc)));
                    if(++plane==3)return Render(w,h,8,target,0,0,channels);
                    continue;
                }
                if(plane!=0||block==0||length!=10||Byte()!=3||(Word()&0xfff0)!=0x0100||
                   (Word()&0xfff0)!=0x0210||(Word()&0xfff0)!=0x0310||Word()!=0||tables[0]==null||tables[1]==null||
                    quant[0]==0||quant[1]==0)return null;
                int shift=Byte();
                if(shift>2)return null;
                return Render(w,h,block,target,quant[0]<<shift,quant[1]<<shift,null);
            }else if(marker==0xffee){
                if(length<12)return null;
                input.Position+=11;
                if(Byte()!=1)return null;
            }else if(marker==0xffc0||marker==0xffdd)return null;
            input.Position=end;
        }
        return null;
    }
    Bitmap Render(int w,int h,int block,Size target,int luma,int chroma,short[][] planes){
        int cols=(w+block-1)/block,rows=(h+block-1)/block,samples=block==16?4:1;
        // Preserve all four luma samples for 4:2:0 instead of averaging edges.
        int side=block/8,width=cols*side;
        using(var small=new Bitmap(width,rows*side,PixelFormat.Format32bppRgb)){
            var data=small.LockBits(new Rectangle(0,0,width,rows*side),ImageLockMode.WriteOnly,small.PixelFormat);
            try{
                int[] strip=new int[width*side],light=new int[samples];
                for(int y=0;y<rows;y++){
                    for(int x=0;x<cols;x++){
                        double cb,cr;
                        if(planes!=null){
                            int i=y*cols+x;
                            light[0]=planes[0][i];cb=planes[1][i]/8.0;cr=planes[2][i]/8.0;
                        }else{
                            for(int i=0;i<samples;i++)light[i]=Mean(tables[0],0,luma);
                            cb=Mean(tables[1],1,chroma)/8.0;cr=Mean(tables[1],2,chroma)/8.0;
                        }
                        for(int i=0;i<samples;i++){
                            double lum=128+light[i]/8.0;
                            strip[(i/side)*width+x*side+i%side]=(Clamp(lum+1.402*cr)<<16)|
                                (Clamp(lum-.344136*cb-.714136*cr)<<8)|Clamp(lum+1.772*cb);
                        }
                    }
                    Marshal.Copy(strip,0,IntPtr.Add(data.Scan0,y*side*data.Stride),strip.Length);
                }
            }finally{small.UnlockBits(data);}
            var result=new Bitmap(target.Width,target.Height,PixelFormat.Format32bppPArgb);
            try{
                using(var g=Graphics.FromImage(result))
                using(var attr=new ImageAttributes()){
                    attr.SetWrapMode(WrapMode.TileFlipXY);
                    g.InterpolationMode=InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    g.DrawImage(small,new Rectangle(Point.Empty,target),0,0,w/8f,h/8f,GraphicsUnit.Pixel,attr);
                }
                return result;
            }catch{result.Dispose();throw;}
        }
    }
    internal static Bitmap TryRead(string path,int w,int h,Size target){
        if(w<target.Width*8||h<target.Height*8||(long)w*h>32000000)return null;
        try{
            using(var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                return new ProgressivePreview(stream).Read(w,h,target);
        }catch(InvalidDataException){return null;}
        catch(IOException){return null;}
    }
}
