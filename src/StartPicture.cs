using System;
using System.IO;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Still {
    // An empty source follows the desktop. A local path is saved only by explicit choice.
    string artSource="";
    int artPixel=2,artX=500,artY=500,artSerial;
    bool artFit,artTried,artPressed,artMoved;
    int oldX,oldY;
    Point artAnchor;
    Bitmap art,artFrame;
    Rectangle ArtBounds{get{return new Rectangle(W/2-284,(H-7)/2-94,274,188);}}
    bool HomeVisible{get{return !gallery&&photo==null&&!busy;}}
    void ReadArt(){
        var a=Read("start-picture.txt");
        if(a.Length!=5)return;
        int size,x,y;
        if(!Int32.TryParse(a[1],out size)||!Int32.TryParse(a[3],out x)||!Int32.TryParse(a[4],out y))return;
        artSource=a[0];artPixel=Limit(size,1,6);artFit=a[2]=="fit";
        artX=Limit(x,0,1000);artY=Limit(y,0,1000);
    }
    void SaveArt(){
        Store("start-picture.txt",new[]{artSource,artPixel.ToString(),artFit?"fit":"fill",artX.ToString(),artY.ToString()});
        RedrawArt();
    }
    void RedrawArt(){
        if(artFrame!=null){artFrame.Dispose();artFrame=null;}
        Invalidate(ArtBounds);
    }
    void FreeArt(){
        ++artSerial;artTried=artPressed=false;
        if(art!=null){art.Dispose();art=null;}
        if(artFrame!=null){artFrame.Dispose();artFrame=null;}
    }
    async void LoadArt(string source,bool choosing){
        int id=++artSerial;
        artTried=true;
        string path=source==""?wallPath:source;
        Bitmap next=null;
        try{
            if(source!="-")next=await Task.Run(()=>{
                Size original;
                return WindowsImage.Load(path,540,out original,false);
            });
            if(id!=artSerial||IsDisposed||Disposing)return;
            if(choosing){artSource=source;artX=artY=500;SaveArt();}
            if(art!=null)art.Dispose();
            art=null;
            if(HomeVisible){art=next;next=null;RedrawArt();}
            else artTried=false;
        }catch(Exception){
            if(id!=artSerial||IsDisposed||Disposing)return;
            if(choosing)Say("Could not load that picture");
            else Invalidate(ArtBounds);
        }finally{if(next!=null)next.Dispose();}
    }
    void ArtChanged(){
        if(artSource==""&&HomeVisible&&artTried)LoadArt("",false);
    }
    void ChooseArt(){
        using(var dlg=new OpenFileDialog{Title="Choose a start picture",Filter="Pictures|"+Types+"|All files|*.*"}){
            if(dlg.ShowDialog(this)==DialogResult.OK)LoadArt(dlg.FileName,true);
        }
    }
    void ArtMenu(Point at){
        var menu=new ContextMenuStrip{ShowImageMargin=false,Font=font,Renderer=new MenuPaint{accent=signal}};
        Action<string,bool,Action> add=(label,on,click)=>{
            var item=new ToolStripMenuItem(label){ForeColor=on?signal:light,ShortcutKeyDisplayString=on?"●":"",Padding=new Padding(9,4,10,4)};
            item.Click+=delegate{Safe(click);};menu.Items.Add(item);
        };
        add("Choose picture…",artSource!=""&&artSource!="-",ChooseArt);
        add("Desktop wallpaper",artSource=="",()=>LoadArt("",true));
        add("Plain panel",artSource=="-",()=>LoadArt("-",true));
        menu.Items.Add(new ToolStripSeparator());
        foreach(int n in new[]{2,3,4,6,1}){
            int step=n;
            add(step==1?"Smooth":step+" px blocks",artPixel==step,()=>{artPixel=step;SaveArt();});
        }
        menu.Items.Add(new ToolStripSeparator());
        add("Fill and drag",!artFit,()=>{artFit=false;SaveArt();});
        add("Fit whole picture",artFit,()=>{artFit=true;SaveArt();});
        add("Centre picture",false,()=>{artX=artY=500;SaveArt();});
        menu.Closed+=delegate{if(!IsDisposed)BeginInvoke(new Action(menu.Dispose));};
        menu.Show(this,at);
    }
    Rectangle Placement(){
        double scale=artFit?Math.Min(268d/art.Width,182d/art.Height):Math.Max(268d/art.Width,182d/art.Height);
        int w=Math.Max(1,(int)Math.Round(art.Width*scale)),h=Math.Max(1,(int)Math.Round(art.Height*scale));
        return new Rectangle((268-w)*(artFit?500:artX)/1000,(182-h)*(artFit?500:artY)/1000,w,h);
    }
    void StartDragArt(){
        if(art==null||artFit){ArtMenu(mouse);return;}
        artAnchor=mouse;oldX=artX;oldY=artY;
        artMoved=false;artPressed=true;Capture=true;
    }
    void DragArt(Point pos){
        int x=pos.X-artAnchor.X,y=pos.Y-artAnchor.Y;
        if(!artMoved&&Math.Abs(x)+Math.Abs(y)<4)return;
        artMoved=true;
        var dest=Placement();
        if(dest.Width>268)artX=Limit(oldX-x*1000/(dest.Width-268),0,1000);
        if(dest.Height>182)artY=Limit(oldY-y*1000/(dest.Height-182),0,1000);
        RedrawArt();
    }
    void FinishArt(Point pos){
        artPressed=false;Capture=false;
        if(artMoved)SaveArt();
        else if(ArtBounds.Contains(pos))ArtMenu(pos);
    }
    static readonly int[] bayer={0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5};
    static void PixelPalette(Bitmap b){
        // A fixed 4x4 threshold grid keeps the dither steady while reframing.
        var bits=b.LockBits(new Rectangle(Point.Empty,b.Size),ImageLockMode.ReadWrite,b.PixelFormat);
        try{
            int[] row=new int[b.Width];
            for(int y=0;y<b.Height;y++){
                IntPtr ptr=IntPtr.Add(bits.Scan0,bits.Stride*y);
                System.Runtime.InteropServices.Marshal.Copy(ptr,row,0,row.Length);
                for(int x=0;x<row.Length;x++){
                    int c=row[x];
                    if((c>>24)!=-1)continue;
                    int l=((c&255)*3+((c>>8)&255)*10+((c>>16)&255)*3)/16;
                    int t=bayer[(x&3)+4*(y&3)]-8;
                    int output=unchecked((int)0xff000000);
                    for(int bit=0;bit<=16;bit+=8){
                        int v=(c>>bit)&255;
                        v=Limit(v+(v-l)/3+(v-128)/7+t,0,255);
                        output|=((v+12)/25*25)<<bit;
                    }
                    row[x]=output;
                }
                System.Runtime.InteropServices.Marshal.Copy(row,0,ptr,row.Length);
            }
        }finally{b.UnlockBits(bits);}
    }
    void PaintArt(){
        var display=ArtBounds;
        Well(display);
        var panel=Rectangle.Inflate(display,-3,-3);
        Box(panel,Mix(ink,signal,5));
        if(HomeVisible&&!artTried)LoadArt(artSource,false);
        if(art!=null){
            if(artFrame==null){
                int w=(268+artPixel-1)/artPixel,h=(182+artPixel-1)/artPixel;
                artFrame=new Bitmap(w,h,PixelFormat.Format32bppPArgb);
                using(var painter=Graphics.FromImage(artFrame)){
                    painter.ScaleTransform(w/268f,h/182f);
                    painter.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    painter.PixelOffsetMode=PixelOffsetMode.Half;
                    using(var attr=new ImageAttributes()){
                        attr.SetWrapMode(WrapMode.TileFlipXY);
                        painter.DrawImage(art,Placement(),0,0,art.Width,art.Height,GraphicsUnit.Pixel,attr);
                    }
                }
                if(artPixel>1)PixelPalette(artFrame);
            }
            var state=g.Save();
            g.InterpolationMode=InterpolationMode.NearestNeighbor;g.PixelOffsetMode=PixelOffsetMode.Half;
            g.SetClip(panel,CombineMode.Intersect);
            g.DrawImage(artFrame,new Rectangle(panel.X,panel.Y,artFrame.Width*artPixel,artFrame.Height*artPixel),0,0,artFrame.Width,artFrame.Height,GraphicsUnit.Pixel);
            g.Restore(state);
        }else{
            Label("Choose a picture",panel,signal,dial,1);
        }
        if(panel.Contains(mouse)&&!settings&&!guide&&!artPressed){
            var tag=new Rectangle(panel.X+6,panel.Bottom-29,103,23);
            Box(tag,Color.FromArgb(215,ink));Label("Change picture",tag,light,font,1);
        }
        Hot(display,StartDragArt,"Click to customise   ·   Drag to frame");
    }
}
