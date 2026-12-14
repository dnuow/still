using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

partial class Still:Form {
    int railFirst=-1,rowOffset,selectedIndex,cols=1,tileVersion;
    bool reverse;
    bool ShowStrip{get{return names.Length>1&&cfg["strip"]!="Off";}}
    readonly Dictionary<string,Bitmap> thumbs=new Dictionary<string,Bitmap>(StringComparer.OrdinalIgnoreCase);
    readonly HashSet<string> queued=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    readonly SemaphoreSlim thumbWorker=new SemaphoreSlim(1);
    void ToggleStrip(){cfg["strip"]=cfg["strip"]=="Off"?"Top":"Off";SaveConfig();railFirst=-1;Invalidate();}
    void ShowFolder(){if(pasted||names.Length==0)Pick(true);else Sheet(names,Path.GetDirectoryName(file));}
    void Sheet(string[] items,string title){
        ClearPicks();++serial;busy=false;requested=-1;StopSlide();if(full)Fullscreen();
        if(!gallery){painted.Clear();ClearThumbs();}
        DoubleBuffered=true;gallery=true;sheet=items;folder=title;filter="";reverse=false;Filter();
        selectedIndex=Math.Max(0,Array.IndexOf(items,file));
        cols=Math.Max(1,(W-28)/Number("tiles"));rowOffset=selectedIndex/cols;
    }
    void ReleaseStartBuffer(){
        if(photo!=null||gallery||settings||!DoubleBuffered)return;
        DoubleBuffered=false;
        BufferedGraphicsManager.Current.Invalidate();
    }
    void LeaveSheet(){
        ClearPicks();gallery=false;++scan;++serial;busy=false;requested=-1;tileVersion++;
        sheet=filtered=new string[0];painted.Clear();ClearThumbs();
        ReleaseStartBuffer();Invalidate();
    }
    void Filter(){
        filtered=filter==""?sheet:sheet.Where(f=>Path.GetFileName(f).IndexOf(filter,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        if(reverse)filtered=filtered.Reverse().ToArray();
        pickAnchor=-1;selectedIndex=rowOffset=0;tileVersion++;Invalidate();
    }
    void ClearThumbs(){foreach(var thumb in thumbs.Values)if(thumb!=null)thumb.Dispose();thumbs.Clear();}
    async void QueueThumb(string path){
        if(!queued.Add(path))return;
        int id=tileVersion;
        await thumbWorker.WaitAsync();
        try{
            if(IsDisposed||id!=tileVersion)return;
            Bitmap b=null;
            try{b=await Task.Run(()=>Decode(path,176));}catch(Exception){}
            if(IsDisposed||id!=tileVersion){if(b!=null)b.Dispose();return;}
            while(thumbs.Count>=visibleTiles+Math.Min(6,cols)){
                var victim=thumbs.FirstOrDefault(x=>!painted.Contains(x.Key));
                if(victim.Key==null)break;
                if(victim.Value!=null)victim.Value.Dispose();thumbs.Remove(victim.Key);
            }
            thumbs[path]=b;
        }finally{
            queued.Remove(path);thumbWorker.Release();
            if(!IsDisposed)Invalidate();
        }
    }
    readonly HashSet<string> painted=new HashSet<string>();
    int visibleTiles;
    void Thumb(string path,Rectangle rect,bool active,Action select,bool caption,int index=-1){
        painted.Add(path);
        Box(rect,active?Mix(ink,accent,19):rect.Contains(mouse)?Rgb(0x34363a):Rgb(0x111215));
        Edge(rect,active?accent:Rgb(0x35373a));
        var area=Rectangle.Inflate(rect,-5,-5);
        if(caption)area.Height-=22;
        Bitmap source;
        if(!thumbs.TryGetValue(path,out source))QueueThumb(path);
        else if(source!=null)g.DrawImage(source,Inside(source,area));
        else Label(Path.GetExtension(path),area,muted,small,1);
        if(caption){
            var band=new Rectangle(rect.X+1,rect.Bottom-26,rect.Width-2,25);
            Shade(band,active?Mix(ink,accent,25):Rgb(0x2b2d31),active?Mix(ink,accent,13):Rgb(0x1b1c20));
            Line(band.Left,band.Top,band.Right-1,band.Top,active?accent:Rgb(0x414347));
            Label(Path.GetFileName(path),Rectangle.Inflate(band,-6,0),active?accent:light,font,1);
        }else if(active){
            Box(new Rectangle(rect.Left+1,rect.Bottom-4,rect.Width-2,3),accent);
        }
        Hot(rect,select,path);
        if(caption&&(selecting||picks.Contains(path)||rect.Contains(mouse))){
            bool marked=picks.Contains(path);
            var check=new Rectangle(rect.X+6,rect.Y+6,21,21);
            Box(check,marked?accent:ink);Edge(check,marked?light:muted);
            if(marked){
                Edge(rect,accent);Edge(Rectangle.Inflate(rect,-1,-1),accent);
                int x=check.X,y=check.Y;
                for(int j=0;j<2;j++){Line(x+4,y+10+j,x+9,y+15+j,ink);Line(x+9,y+15+j,x+17,y+5+j,ink);}
            }
            Hot(check,()=>Mark(index,(ModifierKeys&Keys.Shift)!=0),marked?"Unselect":"Select");
        }
    }
    void Strip(){
        int w=Number("rail"),count=(W-66)/w;
        painted.Clear();visibleTiles=count;
        if(railFirst<0)railFirst=Math.Max(0,current-count/2);
        railFirst=Math.Min(railFirst,Math.Max(0,names.Length-count));
        Box(rail,ink);
        Button(new Rectangle(6,rail.Y+7,21,rail.Height-14),"‹",()=>ScrollRail(-count));
        Button(new Rectangle(W-27,rail.Y+7,21,rail.Height-14),"›",()=>ScrollRail(count));
        for(int i=0;i<count&&i+railFirst<names.Length;i++){
            int n=i+railFirst;
            Thumb(names[n],new Rectangle(33+i*w,rail.Y+6,w-4,rail.Height-12),n==current,()=>Request(names,n),false);
        }
    }
    void ScrollRail(int d){railFirst=Math.Max(0,railFirst+d);tileVersion++;Invalidate();}
    int scrollGrab=-1,scrollTravel,scrollMax;
    void DragScroll(int y){
        int next=Limit((int)Math.Round((y-80-scrollGrab)*(double)scrollMax/scrollTravel),0,scrollMax);
        if(next!=rowOffset)ScrollSheet(next-rowOffset);
    }
    int rows;
    void GridView(){
        TitleBar();Plate(new Rectangle(0,32,W,42));barY=39;
        int x=Key(9,59,"Back",LeaveSheet);
        x=Key(x,99,"Open folder",()=>Pick(true),"open");
        x=Key(x,93,"Favourites",Faves,"star");x=Key(x,69,"Recent",Recent);
        var bar=new Rectangle(x+8,39,W-x-168,27);Well(bar);
        Glyph("search",bar.X+8,bar.Y+5,filter==""?muted:accent);
        Label(filter.Length==0?"Type to find images":filter+"|",new Rectangle(bar.X+32,bar.Y,bar.Width-65,27),filter==""?muted:light);
        if(filter!="")Button(new Rectangle(bar.Right-25,bar.Y+2,23,23),"",()=>{filter="";Filter();},false,"Clear filter","exit");
        Key(W-150,66,reverse?"Z → A":"A → Z",()=>{reverse=!reverse;Filter();});
        Key(W-81,33,"−",()=>ResizeTiles(-32));Key(W-45,33,"+",()=>ResizeTiles(32));
        int size=Number("tiles"),height=(int)(size*.73)+29;
        cols=Math.Max(1,(W-26)/size);rows=Math.Max(1,(int)Math.Round((H-120)/(double)height));
        height=(H-120)/rows;
        int w=(W-26)/cols;
        int max=Math.Max(0,(filtered.Length+cols-1)/cols-rows);
        rowOffset=Math.Max(0,Math.Min(max,rowOffset));painted.Clear();visibleTiles=cols*rows;
        if(filtered.Length==0)Label(filter==""?"No images here":"No matching filenames",new Rectangle(0,100,W,H-200),muted,null,1);
        for(int k=0;k<cols*rows&&k+rowOffset*cols<filtered.Length;k++){
            int n=k+rowOffset*cols;
            Thumb(filtered[n],new Rectangle(10+k%cols*w,82+k/cols*height,w-6,height-6),selectedIndex==n,()=>TileClick(n,ModifierKeys),true,n);
        }
        if(max>0){
            int range=H-122,thumb=Math.Max(15,range*rows/(max+rows));
            Box(new Rectangle(W-11,80,5,range),ink);Box(new Rectangle(W-11,80+(range-thumb)*rowOffset/max,5,thumb),accent);
            Hot(new Rectangle(W-16,80,16,range),()=>{
                int topY=80+(range-thumb)*rowOffset/max;
                scrollGrab=mouse.Y>=topY&&mouse.Y<topY+thumb?mouse.Y-topY:thumb/2;
                scrollTravel=range-thumb;scrollMax=max;Capture=true;DragScroll(mouse.Y);
            },"Drag to scroll");
        }
        Plate(new Rectangle(0,H-37,W,37));
        PickBar();
    }
    void ResizeTiles(int d){
        int first=rowOffset*cols;
        int focus=selectedIndex>=first&&selectedIndex<first+cols*rows?selectedIndex:first;
        cfg["tiles"]=Limit(Number("tiles")+d,112,304).ToString();SaveConfig();
        rowOffset=focus/Math.Max(1,(W-26)/Number("tiles"));tileVersion++;Invalidate();
    }
    void ScrollSheet(int delta){rowOffset=Math.Max(0,rowOffset+delta);tileVersion++;Invalidate();}
    void MoveSelection(int n){
        if(filtered.Length==0)return;
        selectedIndex=Limit(n,0,filtered.Length-1);
        rowOffset=Limit(rowOffset,selectedIndex/cols-rows+1,selectedIndex/cols);
        tileVersion++;Invalidate();
    }
    void Faves(){Sheet(favourites.Where(File.Exists).ToArray(),"Favourites");}
    void Recent(){Sheet(recent.Where(File.Exists).ToArray(),"Recent pictures");}
    void Favourite(){
        if(pasted){Say("Save a copy first");return;}
        if(!favourites.Remove(file))favourites.Insert(0,file);
        Store("favourites",favourites);Say(favourites.Contains(file)?"Added to favourites":"Removed from favourites");
    }
    void AddRecent(string path){
        recent.Remove(path);recent.Insert(0,path);if(recent.Count>40)recent.RemoveAt(recent.Count-1);Store("recent",recent);
    }

}
