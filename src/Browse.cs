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
    readonly Dictionary<string,Bitmap> thumbs=new Dictionary<string,Bitmap>(PathComparer);
    readonly HashSet<string> queued=new HashSet<string>(PathComparer);
    bool filling;
    int viewportVersion;
    void ToggleStrip(){ClearThumbs();tileVersion++;cfg["strip"]=cfg["strip"]=="Off"?"Top":"Off";SaveConfig();railFirst=-1;Invalidate();}
    void ForgetPaths(IEnumerable<string> paths){
        var gone=new HashSet<string>(paths,PathComparer);
        if(backSheet!=null)backSheet=backSheet.Where(p=>!gone.Contains(p)).ToArray();
        ++scan;++serial;busy=false;requested=-1;tileVersion++;DropAhead();ClearThumbs();
        if(!gallery)return;
        names=names.Where(p=>!gone.Contains(p)).ToArray();
        if(gone.Contains(file)){
            ReleasePictures();photo=reference=glow=edit=null;file="";names=new string[0];current=0;
        }else current=Math.Max(0,Array.IndexOf(names,file));
    }
    void ShowFolder(){if(pasted||names.Length==0||String.IsNullOrEmpty(file))Pick(true);else Sheet(names,Path.GetDirectoryName(file));}
    void Sheet(string[] items,string title){
        CancelSort();FreeArt();DropAhead();ClearPicks();++serial;busy=false;requested=-1;StopSlide();if(gifTimer!=null)gifTimer.Stop();if(full)Fullscreen();
        if(!gallery){painted.Clear();ClearThumbs();}
        DoubleBuffered=true;gallery=true;openingArgs=false;sheet=items;folder=title;filter="";reverse=false;Filter();
        selectedIndex=Math.Max(0,Array.IndexOf(filtered,file));
        cols=Math.Max(1,(W-28)/Number("tiles"));rowOffset=selectedIndex/cols;
    }
    void ReleaseStartBuffer(){
        if(photo!=null||gallery||settings||guide||!DoubleBuffered)return;
        DoubleBuffered=false;
        BufferedGraphicsManager.Current.Invalidate();
    }
    void LeaveSheet(){
        CancelSort();ClearPicks();gallery=false;++scan;++serial;busy=false;requested=-1;tileVersion++;
        sheet=filtered=new string[0];painted.Clear();ClearThumbs();
        if(photo==null&&launchedWithFile){Close();return;}
        SyncGifTimer();
        ReleaseStartBuffer();Invalidate();
    }
    int sortBy,sortMode,sortGeneration;
    string[] sorted,sortSource;
    string[] OrderedSheet{get{return sortSource==sheet&&sortBy==sortMode&&sorted!=null?sorted:sheet;}}
    string GalleryFocus{get{return selectedIndex>=0&&selectedIndex<filtered.Length?filtered[selectedIndex]:null;}}
    string backFilter;
    bool backReverse,backSelecting;
    int backRow,backIndex;
    string[] backPicks;
    void RememberGallery(){
        backSheet=sheet;backFolder=folder;backFilter=filter;backReverse=reverse;
        backSelecting=selecting;backPicks=picks.ToArray();backRow=rowOffset;backIndex=selectedIndex;
        CancelSort();
    }
    void RestoreGallery(string[] paths,string title,string focus){
        Sheet(paths,title);
        filter=backFilter??"";reverse=backReverse;selecting=backSelecting;
        if(backPicks!=null){picks.UnionWith(backPicks);picks.IntersectWith(paths);}
        backPicks=null;
        Filter(focus);
        if(selectedIndex==backIndex&&selectedIndex/cols>=backRow&&selectedIndex/cols<backRow+rows)rowOffset=backRow;
    }
    string[] filterSource;
    string previousQuery="";
    bool previousReverse;
    void CancelSort(){
        filterSource=null;previousQuery="";
        Interlocked.Increment(ref sortGeneration);sorted=sortSource=null;
    }
    // Sort the folder once off the UI thread. Typing only filters the cached order.
    async void SortFolder(){
        CancelSort();
        int generation=sortGeneration,mode=sortMode=sortBy;
        var source=sortSource=sheet;
        var result=await Task.Run(()=>{
            var keys=new long[source.Length];
            for(int i=0;i<keys.Length;i++){
                if(Volatile.Read(ref sortGeneration)!=generation)return null;
                try{keys[i]=mode==1?File.GetLastWriteTimeUtc(source[i]).Ticks:new FileInfo(source[i]).Length;}
                catch(Exception){keys[i]=0;}
            }
            return Enumerable.Range(0,keys.Length).OrderByDescending(i=>keys[i]).Select(i=>source[i]).ToArray();
        });
        if(IsDisposed||!gallery||generation!=sortGeneration||source!=sheet||result==null)return;
        string focus=GalleryFocus;
        sorted=result;Filter(focus);
    }
    void Filter(string focus=null){
        if(sortBy==0){if(sortSource!=null)CancelSort();}
        else if(sortSource!=sheet||sortMode!=sortBy)SortFolder();
        var items=OrderedSheet;
        // Only a longer query against the same ordered snapshot can reuse the previous matches.
        bool narrow=items==filterSource&&previousQuery.Length>0&&filter.StartsWith(previousQuery,StringComparison.Ordinal);
        var source=narrow?filtered:items;
        bool flip=narrow?reverse!=previousReverse:reverse;
        if(filter.Length==0){
            filtered=flip?items.Reverse().ToArray():items;
        }else{
            var matches=new List<string>();
            for(int i=0;i<source.Length;i++){
                string path=source[flip?source.Length-1-i:i];
                int start=path.Length;
                while(start>0){
                    char c=path[start-1];
                    if(c==Path.DirectorySeparatorChar||c==Path.AltDirectorySeparatorChar||c==Path.VolumeSeparatorChar)break;
                    start--;
                }
                if(path.IndexOf(filter,start,StringComparison.OrdinalIgnoreCase)>=0)matches.Add(path);
            }
            filtered=matches.ToArray();
        }
        previousQuery=filter;previousReverse=reverse;filterSource=items;
        pickAnchor=-1;selectedIndex=focus==null?0:Math.Max(0,Array.IndexOf(filtered,focus));
        rowOffset=selectedIndex/Math.Max(1,cols);tileVersion++;Invalidate();
    }
    int ThumbEdge(){
        if(cfg["thumbq"]=="Full")return 0;
        if(cfg["thumbq"]=="Sharp")return gallery?Number("tiles"):Number("rail")+20;
        return Math.Min(144,Number("tiles"));
    }
    void ClearThumbs(){foreach(var thumb in thumbs.Values)if(thumb!=null)thumb.Dispose();thumbs.Clear();queued.Clear();}
    // Rebuild pending work from the viewport. Only one decoder can outlive a scroll.
    void FinishTiles(){
        foreach(var key in thumbs.Keys.Where(k=>!painted.Contains(k)).ToArray()){
            if(thumbs[key]!=null)thumbs[key].Dispose();
            thumbs.Remove(key);
        }
        viewportVersion=tileVersion;queued.Clear();
        foreach(var path in painted)if(!thumbs.ContainsKey(path))queued.Add(path);
        if(!filling&&queued.Count>0)FillTiles();
    }
    async void FillTiles(){
        filling=true;
        try{
            var clock=Stopwatch.StartNew();
            while(!IsDisposed&&queued.Count>0){
                string path=queued.First();
                int edge=ThumbEdge(),cap=gallery?Number("tiles")*2:Number("rail")*2,id=tileVersion;
                Bitmap b=null;
                try{b=await Task.Run(()=>{
                    var raw=Decode(path,edge);
                    if(edge!=0||Math.Max(raw.Width,raw.Height)<=cap)return raw;
                    using(raw)return Raster(raw,cap);
                });}catch(Exception){}
                if(IsDisposed||id!=tileVersion||!queued.Remove(path)){
                    if(b!=null)b.Dispose();
                    if(IsDisposed)return;
                    if(viewportVersion!=tileVersion){queued.Clear();Invalidate();return;}
                    continue;
                }
                thumbs[path]=b;
                if(clock.ElapsedMilliseconds>=45||queued.Count==0){Invalidate();clock.Restart();}
            }
        }finally{filling=false;}
    }
    readonly HashSet<string> painted=new HashSet<string>();
    int visibleTiles,hoveredTile=-1;
    long lastScrollTick;
    void Thumb(string path,Rectangle rect,bool active,Action select,bool caption,int index=-1){
        painted.Add(path);
        bool chosen=caption&&picks.Contains(path),hover=rect.Contains(mouse);
        if(hover&&caption)hoveredTile=index;
        Box(rect,active||chosen?Mix(ink,signal,17):hover?Rgb(0x33363a):Rgb(0x101114));
        Edge(rect,active||hover?signal:Rgb(0x34363a));
        var area=Rectangle.Inflate(rect,-5,-5);
        if(caption)area.Height-=23;else area=Rectangle.Inflate(rect,-3,-5);
        Bitmap source;
        if(!thumbs.TryGetValue(path,out source)){
            Well(new Rectangle(area.X+area.Width/2-11,area.Y+area.Height/2-2,22,4));

        }
        else if(source!=null){
            var prevInterp=g.InterpolationMode;var prevOffset=g.PixelOffsetMode;
            bool fastScroll=scrollGrab>=0||(Environment.TickCount-lastScrollTick)<140;
            g.InterpolationMode=fastScroll?InterpolationMode.Bilinear:InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            g.DrawImage(source,Inside(source,area));
            g.InterpolationMode=prevInterp;g.PixelOffsetMode=prevOffset;
        }
        else Label(Path.GetExtension(path),area,muted,small,1);
        if(caption){
            var band=new Rectangle(rect.X+1,rect.Bottom-27,rect.Width-2,26);
            Box(band,chosen?Mix(ink,signal,22):active?Mix(ink,signal,16):hover?Rgb(0x36393e):Rgb(0x232529));
            Line(band.Left,band.Top,band.Right-1,band.Top,active?signal:Rgb(0x414347));
            if(chosen)Box(new Rectangle(band.X,band.Y,3,band.Height),signal);
            int digits=band.Width>=146?39:0;
            if(digits>0){
                Label((index+1).ToString("000"),new Rectangle(band.X+3,band.Y,digits-4,band.Height),chosen||active?signal:muted,micro,1);
                Line(band.X+digits,band.Top+6,band.X+digits,band.Bottom-7,chosen?Mix(ink,signal,43):Rgb(0x484b50));
            }
            Label(Path.GetFileName(path),new Rectangle(band.X+digits+7,band.Y,band.Width-digits-12,band.Height),light,font);
        }else if(active){
            Box(new Rectangle(rect.Left+1,rect.Bottom-4,rect.Width-2,3),signal);
        }
        Hot(rect,select,path);
        if(caption&&(selecting||picks.Contains(path)||rect.Contains(mouse))){
            bool marked=picks.Contains(path);
            var check=new Rectangle(rect.X+7,rect.Y+7,18,18);
            if(marked){
                Edge(rect,signal);Edge(Rectangle.Inflate(rect,-1,-1),signal);
                Shade(check,Mix(signal,Color.White,22),Mix(signal,ink,14));
                Edge(check,ink);
                Line(check.X+1,check.Y+1,check.Right-2,check.Y+1,Mix(signal,Color.White,55));
                var sm=g.SmoothingMode;g.SmoothingMode=SmoothingMode.AntiAlias;
                using(var p=new Pen(ink,2f){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})
                    g.DrawLines(p,new[]{new PointF(check.X+4.5f,check.Y+9.2f),new PointF(check.X+7.8f,check.Y+12.5f),new PointF(check.X+13.5f,check.Y+5.8f)});
                g.SmoothingMode=sm;
            }else{
                Box(check,Color.FromArgb(196,ink));
                Edge(check,check.Contains(mouse)?signal:Rgb(0x6e7178));
            }
            Hot(check,()=>Mark(index,(ModifierKeys&Keys.Shift)!=0),marked?"Unselect":"Select");
        }
    }
    void Strip(){
        int w=Number("rail"),count=(W-66)/w;
        painted.Clear();visibleTiles=count;
        if(railFirst<0)railFirst=Math.Max(0,current-count/2);
        railFirst=Math.Min(railFirst,Math.Max(0,names.Length-count));
        Shade(rail,Rgb(0x0c0d0f),Rgb(0x1b1c20));
        Button(new Rectangle(7,rail.Y+7,21,rail.Height-14),"",()=>ScrollRail(-count),false,"Previous thumbnails","prev");
        Button(new Rectangle(W-28,rail.Y+7,21,rail.Height-14),"",()=>ScrollRail(count),false,"Next thumbnails","next");
        int span=W-66,offset=names.Length<count?(span-names.Length*w)/2:0;
        for(int i=0;i<count&&i+railFirst<names.Length;i++){
            int n=i+railFirst;
            int x=offset+(names.Length<count?i*w:i*span/count);
            int cell=names.Length<count?w:(i+1)*span/count-i*span/count;
            Thumb(names[n],new Rectangle(35+x,rail.Y+6,cell-4,rail.Height-12),n==current,()=>Request(names,n),false);
        }
        FinishTiles();
        Line(0,rail.Bottom-1,W,rail.Bottom-1,ink);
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
        x=Key(x,93,"Favourites",Faves,"star");x=Key(x,79,"Recent",Recent,"clock");
        var bar=new Rectangle(x+8,39,W-x-226,27);Well(bar);
        Glyph("search",bar.X+8,bar.Y+5,filter==""?muted:accent);
        Label(filter.Length==0?"Type to find images":filter+"|",new Rectangle(bar.X+32,bar.Y,bar.Width-65,27),filter==""?muted:light);
        if(filter!="")Button(new Rectangle(bar.Right-25,bar.Y+2,23,23),"",()=>{filter="";Filter();},false,"Clear filter","exit");
        Key(W-208,55,new[]{"Name","Date","Size"}[sortBy],()=>{sortBy=(sortBy+1)%3;Filter();},"","Sort by Name / Date / Size");
        Button(new Rectangle(W-150,barY,66,27),"",()=>{reverse=!reverse;Filter();});
        Label(reverse?"Z":"A",new Rectangle(W-145,barY,18,27),light,font,1);
        Glyph("forward",W-125,barY+5,light);
        Label(reverse?"A":"Z",new Rectangle(W-107,barY,18,27),light,font,1);
        Key(W-81,33,"−",()=>ResizeTiles(-32));Key(W-45,33,"+",()=>ResizeTiles(32));
        int size=Number("tiles"),height=(int)(size*.73)+29;
        cols=Math.Max(1,(W-26)/size);rows=Math.Max(1,(int)Math.Round((H-120)/(double)height));
        height=(H-120)/rows;
        int w=(W-26)/cols;
        int max=Math.Max(0,(filtered.Length+cols-1)/cols-rows);
        rowOffset=Math.Max(0,Math.Min(max,rowOffset));painted.Clear();visibleTiles=cols*rows;hoveredTile=-1;
        if(filtered.Length==0){
            bool search=filter!="",stars=folder=="Favourites",history=folder=="Recent pictures";
            string title=search?"No matching filenames":stars?"No favourites yet":history?"No recent images":"No images here";
            string hintText=search?"Try a shorter search or clear the filter.":stars?"Press F while viewing a picture to save it here.":history&&!On("history")?"Recent history is off. Enable it in Browsing.":"Choose a folder containing pictures.";
            Label(title,new Rectangle(0,H/2-56,W,33),light,heading,1);
            Label(hintText,new Rectangle(0,H/2-19,W,25),muted,font,1);
            if(search)Primary(new Rectangle(W/2-72,H/2+20,144,32),"Clear filter",()=>{filter="";Filter();});
            else if(history&&!On("history"))Primary(new Rectangle(W/2-72,H/2+20,144,32),"Browsing settings",()=>{tab=1;Options();});
            else Primary(new Rectangle(W/2-72,H/2+20,144,32),"Open folder",()=>Pick(true));
        }
        for(int k=0;k<cols*rows&&k+rowOffset*cols<filtered.Length;k++){
            int n=k+rowOffset*cols;
            Thumb(filtered[n],new Rectangle(10+k%cols*w,82+k/cols*height,w-6,height-6),selectedIndex==n,()=>TileClick(n,ModifierKeys),true,n);
        }
        FinishTiles();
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
        ClearThumbs();
        rowOffset=focus/Math.Max(1,(W-26)/Number("tiles"));tileVersion++;Invalidate();
    }
    void ScrollSheet(int delta){lastScrollTick=Environment.TickCount;rowOffset=Math.Max(0,rowOffset+delta);tileVersion++;Invalidate();}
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
