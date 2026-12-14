using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using Timer=System.Windows.Forms.Timer;

// Native animated GIF decoder and frame stepper. Keeps bytes in memory so the file is never locked.
sealed class GifPlayer:IDisposable {
    MemoryStream stream;
    Image image;
    readonly int[] delays;
    public readonly int Count;
    public int Index;
    int turns;
    public Size Size {get{return (turns&1)==0?image.Size:new Size(image.Height,image.Width);}}
    public int Delay {get{return delays[Index];}}

    GifPlayer(MemoryStream s,Image img,int count,int[] ms){
        stream=s;image=img;Count=count;delays=ms;
    }
    public static GifPlayer TryOpen(string path){
        if(!String.Equals(Path.GetExtension(path),".gif",StringComparison.OrdinalIgnoreCase))return null;
        MemoryStream ms=null;Image img=null;
        try{
            ms=new MemoryStream(File.ReadAllBytes(path));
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
                        msList[i]=d<20?100:Math.Min(d,10000);
                    }
                }
            }catch(ArgumentException){}
            return new GifPlayer(ms,img,count,msList);
        }catch(Exception){
            if(img!=null)img.Dispose();
            if(ms!=null)ms.Dispose();
            return null;
        }
    }
    public void Rotate(bool left){turns=(turns+(left?3:1))&3;}
    public Bitmap Render(Bitmap reuse=null){
        image.SelectActiveFrame(FrameDimension.Time,Index);
        Size sz=Size;
        Bitmap target=reuse!=null&&reuse.Width==sz.Width&&reuse.Height==sz.Height?reuse:
            new Bitmap(sz.Width,sz.Height,PixelFormat.Format32bppPArgb);
        using(var gr=Graphics.FromImage(target)){
            gr.CompositingMode=CompositingMode.SourceCopy;
            gr.Clear(Color.Transparent);
            if(turns==0){
                gr.DrawImage(image,0,0,image.Width,image.Height);
            }else{
                gr.TranslateTransform(sz.Width/2f,sz.Height/2f);
                gr.RotateTransform(turns*90);
                gr.DrawImage(image,-image.Width/2f,-image.Height/2f,image.Width,image.Height);
            }
        }
        return target;
    }
    public void Dispose(){
        if(image!=null){image.Dispose();image=null;}
        if(stream!=null){stream.Dispose();stream=null;}
    }
}

partial class Still {
    GifPlayer gif;
    Timer gifTimer;
    bool gifPaused;

    void StopGif(){
        if(gifTimer!=null)gifTimer.Stop();
        if(gif!=null){gif.Dispose();gif=null;}
        gifPaused=false;
    }
    void PauseGif(bool pause){
        if(gif==null)return;
        gifPaused=pause;
        if(gifTimer!=null){if(pause)gifTimer.Stop();else{gifTimer.Interval=gif.Delay;gifTimer.Start();}}
        Invalidate(new Rectangle(0,H-bottom,W,bottom));
    }
    void ToggleGif(){
        if(gif==null)return;
        PauseGif(!gifPaused);
    }
    void StartGif(GifPlayer player){
        StopGif();
        gif=player;gifPaused=false;
        if(gifTimer==null){
            gifTimer=new Timer();
            gifTimer.Tick+=delegate{
                if(gif==null||gifPaused||gallery||editing||settings||guide||backgroundOpen||photo==null)return;
                StepGif(1);
            };
        }
        gifTimer.Interval=gif.Delay;
        if(!test)gifTimer.Start();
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
        if(gifTimer!=null&&!gifPaused){gifTimer.Interval=gif.Delay;}
        Invalidate(screen);
        if(!full)Invalidate(new Rectangle(0,H-bottom,W,bottom));
    }
}
