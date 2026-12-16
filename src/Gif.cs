using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Timer=System.Windows.Forms.Timer;

// Streaming animation source (used by animated WebP and APNG).
internal interface IAnimSource:IDisposable {
    Size Size {get;}
    int Count {get;}
    int Repeats {get;}
    int Delay(int index);
    Bitmap Frame(int index);
}

// Native animated GIF, WebP & APNG decoder and frame stepper. Keeps bytes in memory so the file is never locked.
sealed class GifPlayer:IDisposable {
    MemoryStream stream;
    Image image;
    IAnimSource source;
    readonly int[] delays;
    public readonly int Count;
    public readonly int Repeats;
    // NETSCAPE2.0 stores repeats after the initial pass. No extension means play once.
    static int LoopLimit(byte[] data){
        if(data.Length<13)return 0;
        int i=13+((data[10]&128)==0?0:6<<(data[10]&7));
        while(i+2<data.Length&&data[i]==0x21){
            bool app=data[i+1]==0xff;
            i+=2;
            if(app&&i+16<data.Length&&data[i]==11&&data[i+12]==3&&data[i+13]==1){
                string name=System.Text.Encoding.ASCII.GetString(data,i+1,11);
                if(name=="NETSCAPE2.0"||name=="ANIMEXTS1.0"){
                    int n=data[i+14]+256*data[i+15];
                    return n==0?-1:n;
                }
            }
            while(i<data.Length&&data[i]!=0)i+=1+data[i];
            i++;
        }
        return 0;
    }
    public int Index;
    int turns;
    Size BaseSize {get{return source!=null?source.Size:image.Size;}}
    public Size Size {get{var s=BaseSize;return (turns&1)==0?s:new Size(s.Height,s.Width);}}
    public int Delay {get{return source!=null?source.Delay(Index):delays[Index];}}

    GifPlayer(MemoryStream s,Image img,int count,int[] ms,int repeats){
        Repeats=repeats;
        stream=s;image=img;Count=count;delays=ms;
    }
    GifPlayer(IAnimSource src){
        source=src;Count=src.Count;Repeats=src.Repeats;
    }
    internal static GifPlayer FromSource(IAnimSource src){
        return new GifPlayer(src);
    }
    // PNG animation control must precede the first image-data chunk.
    internal static bool AnimatedPng(string path){
        using(var f=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            f.Position=8;
            var header=new byte[8];
            while(f.Read(header,0,8)==8){
                uint n=(uint)(header[0]<<24|header[1]<<16|header[2]<<8|header[3]);
                int tag=header[4]<<24|header[5]<<16|header[6]<<8|header[7];
                if(tag==0x6163544c)return true;
                if(tag==0x49444154||n>f.Length-f.Position-4)return false;
                f.Position+=n+4L;
            }
            return false;
        }
    }
    public static GifPlayer TryOpen(string path){
        MemoryStream ms=null;Image img=null;
        try{
            byte[] head=new byte[12];
            int got;
            using(var fs=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                got=fs.Read(head,0,12);
            bool isGif=got>=6&&head[0]=='G'&&head[1]=='I'&&head[2]=='F'&&head[3]=='8';
            bool isWebp=WebPicture.IsWebP(head,got);
            bool isPng=got>=8&&head[0]==137&&head[1]==80&&head[2]==78&&head[3]==71;
            if(!isGif&&!isWebp&&(!isPng||!AnimatedPng(path)))return null;
            if(isWebp){
                // Only an extended WebP with the animation flag needs the frame parser.
                using(var stream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
                    stream.Position=12;
                    if(stream.Read(head,0,9)!=9||head[0]!='V'||head[1]!='P'||head[2]!='8'||head[3]!='X'||(head[8]&2)==0)return null;
                }
            }
            var bytes=File.ReadAllBytes(path);
            if(isWebp)return WebPicture.TryOpenAnimation(bytes);
            if(isPng)return ExtraFormats.TryOpenApng(bytes);
            if(bytes.Length<13||(long)BitConverter.ToUInt16(bytes,6)*BitConverter.ToUInt16(bytes,8)>135000000)return null;
#if LINUX
            // Mono requires a loop extension to expose the Time dimension.
            // Read the real repeat limit from the unchanged original below.
            if(LoopLimit(bytes)==0){
                int start=13+((bytes[10]&128)==0?0:6<<(bytes[10]&7));
                if(start>=bytes.Length)return null;
                ms=new MemoryStream(bytes.Length+19);
                ms.Write(bytes,0,start);
                ms.Write(new byte[]{33,255,11,78,69,84,83,67,65,80,69,50,46,48,3,1,1,0,0},0,19);
                ms.Write(bytes,start,bytes.Length-start);
                ms.Position=0;
            }else
#endif
            ms=new MemoryStream(bytes);
            img=Image.FromStream(ms,false,false);
            if(!img.FrameDimensionsList.Length.Equals(0)){
                bool hasTime=false;
                foreach(var g in img.FrameDimensionsList)if(g==FrameDimension.Time.Guid){hasTime=true;break;}
                if(!hasTime){img.Dispose();ms.Dispose();return null;}
            }
            int count=img.GetFrameCount(FrameDimension.Time);
            if(count<=1){img.Dispose();ms.Dispose();return null;}
            var msList=new int[count];
            for(int i=0;i<count;i++)msList[i]=100;
            try{
                var prop=img.GetPropertyItem(0x5100);
                if(prop!=null&&prop.Value!=null){
                    for(int i=0;i<count&&i*4+4<=prop.Value.Length;i++){
                        int d=BitConverter.ToInt32(prop.Value,i*4)*10;
                        msList[i]=d<20?100:d;
                    }
                }
            }catch(ArgumentException){}
#if LINUX
            LinuxImage.FrameDelays(bytes,msList);
#endif
            return new GifPlayer(ms,img,count,msList,LoopLimit(bytes));
        }catch(Exception){
            if(img!=null)img.Dispose();
            if(ms!=null)ms.Dispose();
            return null;
        }
    }
    bool flipX,flipY;
    public void Rotate(bool left){turns=(turns+(left?3:1))&3;}
    public void Flip(bool vertical){
        bool swap=(turns&1)!=0;
        if(vertical^swap)flipY=!flipY;else flipX=!flipX;
    }
    public Bitmap Render(Bitmap reuse=null){
        Image src=source!=null?(Image)source.Frame(Index):image;
        if(source==null)image.SelectActiveFrame(FrameDimension.Time,Index);
        Size sz=Size;
        Bitmap target=reuse!=null&&reuse.Width==sz.Width&&reuse.Height==sz.Height?reuse:
            new Bitmap(sz.Width,sz.Height,PixelFormat.Format32bppPArgb);
        using(var gr=Graphics.FromImage(target)){
            gr.CompositingMode=CompositingMode.SourceCopy;
            gr.Clear(Color.Transparent);
            if(turns==0&&!flipX&&!flipY){
                gr.DrawImage(src,0,0,src.Width,src.Height);
            }else{
                gr.TranslateTransform(sz.Width/2f,sz.Height/2f);
                gr.RotateTransform(turns*90);
                gr.ScaleTransform(flipX?-1:1,flipY?-1:1);
                gr.DrawImage(src,-src.Width/2f,-src.Height/2f,src.Width,src.Height);
            }
        }
        return target;
    }
    public void Dispose(){
        if(source!=null){source.Dispose();source=null;}
        if(image!=null){image.Dispose();image=null;}
        if(stream!=null){stream.Dispose();stream=null;}
    }
}

partial class Still {
    GifPlayer gif;
    Timer gifTimer;
    bool gifPaused,gifEnded;
    int gifRepeats;

    static readonly double[] gifSpeeds={.25,.5,1,1.5,2};
    int gifSpeed=2;
    int GifInterval {get{return Math.Max(16,(int)Math.Round(gif.Delay/gifSpeeds[gifSpeed]));}}
    void SpeedGif(int delta){
        if(gif==null)return;
        gifSpeed=Limit(gifSpeed+delta,0,gifSpeeds.Length-1);
        SyncGifTimer();
        Say(T("GIF speed   ·   ")+gifSpeeds[gifSpeed]+"×");
    }
    void StopGif(){
        if(gifTimer!=null)gifTimer.Stop();
        if(gif!=null){gif.Dispose();gif=null;}
        gifPaused=false;gifSpeed=2;
    }
    void SyncGifTimer(){
        if(gifTimer==null||IsDisposed||Disposing)return;
        bool run=gif!=null&&!gifPaused&&!gallery&&!editing&&WindowState!=System.Windows.Forms.FormWindowState.Minimized;
        if(!run){gifTimer.Stop();return;}
        gifTimer.Interval=GifInterval;
        if(!test)gifTimer.Start();
    }
    void PauseGif(bool pause){
        if(gif==null)return;
        gifPaused=pause;
        if(!pause&&gifEnded){
            gifEnded=false;gifRepeats=0;
            StepGif(1);
        }
        SyncGifTimer();
        Invalidate(new Rectangle(0,H-bottom,W,bottom));
    }
    void ToggleGif(){PauseGif(!gifPaused);}
    void JogGif(int delta){
        if(gif==null)return;
        PauseGif(true);gifEnded=false;gifRepeats=0;
        StepGif(delta);
    }
    void AdvanceGif(){
        if(gif==null||gifPaused||gallery||editing||settings||guide||backgroundOpen||photo==null)return;
        if(gif.Index==gif.Count-1&&gif.Repeats>=0){
            if(gifRepeats>=gif.Repeats){gifEnded=true;PauseGif(true);return;}
            gifRepeats++;
        }
        StepGif(1);
    }
    void StartGif(GifPlayer player){
        StopGif();
        gif=player;gifEnded=false;gifRepeats=0;
        if(gifTimer==null){
            gifTimer=new Timer();
            gifTimer.Tick+=delegate{
                try{AdvanceGif();}
                catch(Exception){StopGif();Say("GIF playback stopped. Unable to read frame.");}
            };
        }
        SyncGifTimer();
    }
    void StepGif(int delta){
        if(gif==null||photo==null)return;
        gif.Index=(gif.Index+delta+gif.Count)%gif.Count;
        // Reuse photo in-place to avoid per-frame allocations unless Compare holds a reference to it.
        Bitmap reuse=photo==reference?null:photo;
        Bitmap next=gif.Render(reuse);
        if(next!=photo){
            if(photo!=reference)photo.Dispose();
            photo=next;
        }
        photoVer++;
        if(gifTimer!=null&&!gifPaused){gifTimer.Interval=GifInterval;}
        if(UseGpu&&gpuView.Visible)PaintGpu(gpuView);
        else Invalidate(screen);
        if(!full&&!frameless)Invalidate(new Rectangle(0,H-bottom,W,bottom));
    }
}
