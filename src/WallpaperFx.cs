using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// CPU port of the supplied SwiftDL wallpaper filters. Work only on the
// composed backdrop. Two cell rows suffice, even for a large monitor.
sealed class WallpaperFx {
    static readonly byte[] glyph={
        0,0,0,0,0,0,0, 0,0,0,0,0,4,0, 0,4,0,0,4,0,0,
        0,0,0,14,0,0,0, 0,0,14,0,14,0,0, 0,4,4,31,4,4,0,
        0,21,14,31,14,21,0, 10,10,31,10,31,10,10, 14,17,23,21,23,16,14
    };
    static readonly float[] linear=new float[256],curve=new float[256];
    static readonly byte[] srgb=new byte[4097];
    static readonly float[] threshold=new float[64];
    static WallpaperFx(){
        for(int i=0;i<256;i++){
            double v=i/255.0;
            linear[i]=(float)(v<=.04045?v/12.92:Math.Pow((v+.055)/1.055,2.4));
            curve[i]=(float)Math.Pow(v,1.06);
        }
        for(int i=0;i<=4096;i++){
            double v=i/4096.0;
            srgb[i]=(byte)Math.Round(255*(v<=.0031308?12.92*v:1.055*Math.Pow(v,1/2.4)-.055));
        }
        for(int y=0;y<8;y++)for(int x=0;x<8;x++){
            int v=0;
            for(int i=0;i<3;i++)v|=((((x^y)>>i&1)<<1)|(y>>i&1))<<(4-2*i);
            threshold[8*y+x]=(v+.5f)/64;
        }
    }
    static int Byte(float v){return v<=0?0:v>=255?255:(int)(v+.5f);}
    static int Encode(float v){return srgb[v<=0?0:v>=1?4096:(int)(v*4096+.5f)];}
    static int Pack(int r,int g,int b){return unchecked((int)0xff000000)|(r<<16)|(g<<8)|b;}
    static float Luma(int c){return (.2126f*((c>>16)&255)+.7152f*((c>>8)&255)+.0722f*(c&255))/255;}
    struct Cell { public float r,g,b; }
    readonly Backdrop opt;
    readonly int w,h,paper;
    readonly float strength;
    readonly int[] row,a,b;
    readonly BitmapData bits;
    WallpaperFx(Backdrop o,BitmapData data){
        opt=o;bits=data;w=data.Width;h=data.Height;
        row=new int[w];a=new int[w];b=new int[w];
        paper=o.light?0xf7f5f1:0x0b0a0e;
        strength=o.intensity==0?.6f:o.intensity==1?1:1.3f;
    }
    public static void Apply(Bitmap image,Backdrop o,Rectangle placement,int scale){
        if(!o.pixel)return;
        var data=image.LockBits(new Rectangle(Point.Empty,image.Size),ImageLockMode.ReadWrite,image.PixelFormat);
        try{
            var fx=new WallpaperFx(o,data);
            if(o.effect==1)fx.Dither(placement,scale==0);
            else fx.Print(Math.Max(1,(int)Math.Round(1.1*(scale==0?96:scale)/96.0)));
        }finally{image.UnlockBits(data);}
    }
    IntPtr Line(int y){return IntPtr.Add(bits.Scan0,y*bits.Stride);}
    void Read(int y,int[] target){Marshal.Copy(Line(Math.Max(0,Math.Min(h-1,y))),target,0,w);}
    void Write(int y){
        if(opt.fade&&opt.fadeStrength>0){
            float v=(y+.5f)/h;
            if(opt.fadeHeight<100)v=Math.Max(0,1-(1-v)*100/Math.Max(1,opt.fadeHeight));
            int f=(int)(256*v*v*(3-2*v)*(opt.fadeStrength/100f));
            for(int i=0;i<w;i++){
                int c=row[i];
                row[i]=Pack((((c>>16)&255)*(256-f)+(paper>>16)*f)>>8,
                    (((c>>8)&255)*(256-f)+((paper>>8)&255)*f)>>8,((c&255)*(256-f)+(paper&255)*f)>>8);
            }
        }
        Marshal.Copy(row,0,Line(y),w);
    }
    int Mix(int src,float r,float g,float b){
        float k=1-strength;
        return Pack(Encode(linear[(src>>16)&255]*k+r*strength),
                    Encode(linear[(src>>8)&255]*k+g*strength),
                    Encode(linear[src&255]*k+b*strength));
    }
    // Paper recedes in sRGB before linear sampling, per fx_src.
    readonly float[][] samples={new float[256],new float[256],new float[256]};
    float Mean(int x,int u,int shift){
        var t=samples[shift/8];
        float v=(t[(a[x]>>shift)&255]+t[(a[u]>>shift)&255]+
                 t[(b[x]>>shift)&255]+t[(b[u]>>shift)&255])*.25f;
        return curve[Encode(v)];
    }
    void Cells(Cell[] line,int j,int start,Rectangle pos,double unit){
        Read((int)Math.Floor(pos.Y+(j+.25)*unit),a);
        Read((int)Math.Floor(pos.Y+(j+.75)*unit),b);
        for(int i=0;i<line.Length;i++){
            int k=start+i;
            int x=Math.Max(0,Math.Min(w-1,(int)Math.Floor(pos.X+(k+.25)*unit)));
            int u=Math.Max(0,Math.Min(w-1,(int)Math.Floor(pos.X+(k+.75)*unit)));
            float r=Mean(x,u,16),g=Mean(x,u,8),bl=Mean(x,u,0);
            float share=.15f+.7f*(.2126f*r+.7152f*g+.0722f*bl);
            float spread=.55f*Math.Min(Math.Min(r,Math.Min(g,bl))/share,
                (1-Math.Max(r,Math.Max(g,bl)))/(1-share));
            float delta=spread*((share>threshold[(j&7)*8+(k&7)]?1:0)-share);
            line[i]=new Cell{r=linear[Byte((r+delta)*255)],g=linear[Byte((g+delta)*255)],b=linear[Byte((bl+delta)*255)]};
        }
    }
    void Dither(Rectangle pos,bool card){
        float recede=opt.light?.08f:.07f;
        for(int i=0;i<3;i++)for(int j=0;j<256;j++)
            samples[i][j]=linear[Byte(j*(1-recede)+((paper>>(8*i))&255)*recede)];
        // Normal selects the reference 2.5-unit grid. Clamp to one display
        // pixel at small sizes to avoid unresolved subpixel patterns.
        double unit=card?new[]{1.0,1.5,2.5,3.5}[Math.Max(0,Math.Min(3,opt.cell-1))]:Math.Max(1,Math.Max(pos.Width,pos.Height)*2.5/2048*opt.cell/2);
        int start=(int)Math.Floor(-pos.X/unit);
        int n=(int)Math.Ceiling(w/unit)+3;
        var top=new Cell[n];var bot=new Cell[n];
        int[] ix=new int[w];float[] ox=new float[w];
        for(int x=0;x<w;x++){
            int k=(int)Math.Floor((x-pos.X)/unit);
            ix[x]=k-start;ox[x]=(float)Math.Max(0,x+1-pos.X-(k+1)*unit);
        }
        int last=int.MinValue;
        for(int y=0;y<h;y++){
            int j=(int)Math.Floor((y-pos.Y)/unit);
            if(last!=j){
                if(last==int.MinValue)Cells(top,j,start,pos,unit);
                else{var swap=top;top=bot;bot=swap;}
                Cells(bot,j+1,start,pos,unit);last=j;
            }
            float v=(float)Math.Max(0,y+1-pos.Y-(j+1)*unit);
            Read(y,row);
            for(int x=0;x<w;x++){
                int k=ix[x];float u=ox[x];
                float l=(1-u)*(1-v),r=u*(1-v),s=(1-u)*v,t=u*v;
                row[x]=Mix(row[x],top[k].r*l+top[k+1].r*r+bot[k].r*s+bot[k+1].r*t,
                    top[k].g*l+top[k+1].g*r+bot[k].g*s+bot[k+1].g*t,
                    top[k].b*l+top[k+1].b*r+bot[k].b*s+bot[k+1].b*t);
            }
            Write(y);
        }
    }
    int Stroke(int c,int shift,float peak){
        float v=(c>>shift)&255;
        return Byte(.39f*(v+v*255/peak)+(opt.light?0:56.1f));
    }
    int CharChannel(int src,int here,int ink,int shift){
        float v=ink<0?.7f*((paper>>shift)&255)+.225f*((here>>shift)&255):(ink>>shift)&255;
        return Byte(.66f*((src>>shift)&255)+.34f*v);
    }
    void Print(int px){
        int cw=6*px,ch=8*px;
        float cut=opt.density==0?.35f:opt.density==1?.10f:0;
        int[] masks=new int[w/cw+1],inks=new int[masks.Length];
        for(int y=0;y<h;y++){
            Read(y,row);
            if(opt.effect==2&&y%ch==0){
                Read(y+ch/2,a);
                for(int i=0;i<masks.Length;i++){
                    int c=a[Math.Min(w-1,i*cw+cw/2)];
                    float lum=Luma(c);
                    double level=Math.Pow(Math.Max(0,((opt.light?1-lum:lum)-cut)/(1-cut)),.8);
                    masks[i]=7*Math.Min(8,(int)(level*8.999));
                    float peak=Math.Max(1.02f,Math.Max((c>>16)&255,Math.Max((c>>8)&255,c&255)));
                    inks[i]=Pack(Stroke(c,16,peak),Stroke(c,8,peak),Stroke(c,0,peak))&0xffffff;
                }
            }
            if(opt.effect==2&&y%px==0)Read(y+px/2,b);
            for(int x=0;x<w;x++){
                int c=row[x];
                if(opt.effect==2){
                    int i=x/cw,u=x%cw/px,v=y%ch/px;
                    int ink=u<5&&v<7&&(glyph[masks[i]+v]&(16>>u))!=0?inks[i]:-1;
                    int here=b[Math.Min(w-1,x-x%px+px/2)];
                    row[x]=Mix(c,linear[CharChannel(c,here,ink,16)],linear[CharChannel(c,here,ink,8)],linear[CharChannel(c,here,ink,0)]);
                }else{
                    int pitch=opt.cell+2;
                    float lum=Luma(c);
                    float share=.12f+.50f*(opt.light?1-lum:lum);
                    float dx=((x%pitch)+.5f)/pitch-.5f,dy=((y%pitch)+.5f)/pitch-.5f;
                    bool mark=opt.effect==3?dx*dx+dy*dy<share*.31831f:y%pitch<Math.Max(1,(int)Math.Round(share*pitch));
                    float d=((mark?1:0)-share)*(opt.light?-1:1)*.35f*Math.Min(lum,1-lum)*2*255;
                    row[x]=Mix(c,linear[Byte(((c>>16)&255)+d)],linear[Byte(((c>>8)&255)+d)],linear[Byte((c&255)+d)]);
                }
            }
            Write(y);
        }
    }
}
