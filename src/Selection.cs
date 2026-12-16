using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class Still {
    readonly HashSet<string> picks=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    int pickAnchor=-1;
    bool selecting,exportPanel,jpegBatch;
    readonly int[] limits={1920,2560,3840,0,640,1280};
    int limitIndex;
    CancellationTokenSource batch;
    string progress="";
    void ClearPicks(){
        picks.Clear();pickAnchor=-1;selecting=exportPanel=false;Invalidate();
    }
    void Mark(int n,bool range){
        if(n<0||n>=filtered.Length)return;
        if(range){
            int from=pickAnchor<0?selectedIndex:pickAnchor;
            pickAnchor=from;
            for(int i=Math.Min(from,n);i<=Math.Max(from,n);i++)picks.Add(filtered[i]);
        }else{
            pickAnchor=n;
            if(!picks.Add(filtered[n]))picks.Remove(filtered[n]);
        }
        selectedIndex=n;
        if(picks.Count==0)exportPanel=false;
        Invalidate();
    }
    void TileClick(int n,Keys mods){
        if(selecting||(mods&(Keys.Control|Keys.Shift))!=0)Mark(n,(mods&Keys.Shift)!=0);
        else Request(filtered,n);
    }
    string[] Picked(){
        // Keep sheet order, including marked files temporarily hidden by a filter.
        IEnumerable<string> ordered=reverse?sheet.Reverse():sheet;
        return ordered.Where(picks.Contains).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }
    void OpenPicks(){
        if(picks.Count!=0)Request(Picked(),0);
        else Request(filtered,selectedIndex);
    }
    async void ComparePicks(){
        var two=Picked();
        if(two.Length!=2)return;
        Bitmap leftBmp=null;
        try{
            leftBmp=await Task.Run(()=>Decode(two[0],On("eco")?-1:0));
            if(IsDisposed||Disposing){leftBmp.Dispose();return;}
            if(reference!=null&&reference!=photo)reference.Dispose();
            reference=leftBmp;leftBmp=null;refTitle=Path.GetFileName(two[0]);split=.5;
            Request(two,1);
        }catch(Exception e){
            if(leftBmp!=null)leftBmp.Dispose();
            Say(T("Cannot compare   ")+e.GetBaseException().Message);
        }
    }
    void CopyPicks(){
        var files=new System.Collections.Specialized.StringCollection();
        files.AddRange(Picked());Clipboard.SetFileDropList(files);
        Say(T("Copied ")+files.Count+T(" files"));
    }
    void TransferPicks(bool move){
        var targets=Picked();
        if(targets.Length==0)return;
        string initial=!String.IsNullOrEmpty(lastTransferDir)&&Directory.Exists(lastTransferDir)?lastTransferDir:(!String.IsNullOrEmpty(folder)&&Directory.Exists(folder)?folder:null);
        string dir=FolderPicker.Show(this,T(move?"Move selected images to folder":"Copy selected images to folder"),initial);
        if(String.IsNullOrEmpty(dir)||!Directory.Exists(dir))return;
        lastTransferDir=dir;
        var moved=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int count=0;
        try{
            foreach(string src in targets){
                if(!File.Exists(src))continue;
                if(move&&String.Equals(Path.GetDirectoryName(src),dir,StringComparison.OrdinalIgnoreCase))continue;
                string dest=UniqueDest(dir,Path.GetFileName(src));
                if(move){
                    File.Move(src,dest);moved.Add(src);
                    int fi=favourites.IndexOf(src);if(fi>=0)favourites[fi]=dest;
                    int ri=recent.IndexOf(src);if(ri>=0)recent[ri]=dest;
                }else File.Copy(src,dest,false);
                count++;
            }
        }finally{
            if(move&&moved.Count>0){
                ForgetPaths(moved);
                Store("favourites",favourites);Store("recent",recent);
                sheet=sheet.Where(f=>!moved.Contains(f)).ToArray();
                picks.ExceptWith(moved);
                int keep=selectedIndex;Filter();
                selectedIndex=filtered.Length==0?0:Limit(keep,0,filtered.Length-1);
            }
        }
        Say((move?T("Moved "):T("Copied "))+count+(count==1?T(" file to "):T(" files to "))+Path.GetFileName(dir));
    }
    void RecycleGallery(){
        string[] targets=picks.Count>0?Picked():(selectedIndex>=0&&selectedIndex<filtered.Length?new[]{filtered[selectedIndex]}:new string[0]);
        if(targets.Length==0)return;
        string list=String.Join("\0",targets)+"\0\0";
        var op=new SHFILEOPSTRUCT{hwnd=Handle,wFunc=3,pFrom=list,fFlags=0x40|0x10|0x04};
        if(SHFileOperation(ref op)!=0||op.fAnyOperationsAborted){Say("Could not move to Recycle Bin");return;}
        var gone=new HashSet<string>(targets,StringComparer.OrdinalIgnoreCase);
        ForgetPaths(gone);
        sheet=sheet.Where(f=>!gone.Contains(f)).ToArray();
        picks.ExceptWith(gone);
        int keep=selectedIndex;
        Filter();
        selectedIndex=filtered.Length==0?0:Limit(keep,0,filtered.Length-1);
        Say(targets.Length==1?"Moved to Recycle Bin":targets.Length+T(" files moved to Recycle Bin"));
    }
    void StarPicks(){
        var added=Picked().Except(favourites,StringComparer.OrdinalIgnoreCase).ToArray();
        favourites.InsertRange(0,added);
        Say(added.Length==0?"Already in favourites":T("Added ")+added.Length+T(" to favourites"));
        Store("favourites",favourites);
    }
    void PickBar(){
        barY=H-32;
        if(batch!=null){
            Label(progress,new Rectangle(14,H-37,W-130,37),accent);
            Key(W-99,88,"Cancel",()=>batch.Cancel());return;
        }
        int x=10;
        if(exportPanel){
            x=Key(x,64,"Back",()=>exportPanel=false);
            x=Key(x,85,jpegBatch?"JPEG":"PNG",()=>jpegBatch=!jpegBatch,"","Switch format. JPEG uses a white background.");
            int edge=limits[limitIndex];
            x=Key(x,118,edge==0?"Original size":edge+T(" px max"),()=>limitIndex=(limitIndex+1)%limits.Length,"","Limit longest side without enlarging");
            Label(jpegBatch?T("White background  /  Quality ")+Number("jpeg"):"Preserve transparency",new Rectangle(x+8,H-37,W-x-180,37),light);
            Primary(new Rectangle(W-165,barY,154,27),T("Export ")+picks.Count+T(" copies…"),ChooseExport,"Choose destination folder");
            return;
        }
        x=Key(x,70,selecting?"Done":"Select",()=>selecting=!selecting,"","Select by clicking tiles, or use Ctrl / Shift + click",selecting);
        if(selecting||picks.Count>0){
            x=Key(x,77,"All found",()=>picks.UnionWith(filtered),"","Add matching files   Ctrl+A");
            if(picks.Count>0){
                x=Key(x,68,"Open",OpenPicks,"","Browse only selected images   Enter");
                if(picks.Count==2)x=Key(x,96,"Compare A/B",ComparePicks,"","Compare selected pair   A");
                x=Key(x,78,"Copy files",CopyPicks,"","Copy files to clipboard   Ctrl+C");
                x=Key(x,100,"Favourite",StarPicks,"star");
                Primary(new Rectangle(x,barY,80,27),"Export…",()=>exportPanel=true,"Resize and convert copies   Ctrl+S");x+=83;
            }
            x=Key(x,62,"Clear",ClearPicks);
            int hidden=filter==""?0:picks.Count-filtered.Count(picks.Contains);
            string status=hidden>0?picks.Count+T(" total / ")+hidden+T(" hidden"):picks.Count+T(" selected");
            var count=new Rectangle(x+4,barY,W-x-14,27);
            Display(count);DisplayText(count,count.Width<116&&hidden>0?hidden+T(" hidden"):status,micro);
        }else{
            int shown=hoveredTile>=0&&hoveredTile<filtered.Length?hoveredTile:selectedIndex;
            if(filtered.Length>0)Label(Path.GetFileName(filtered[shown]),new Rectangle(x+9,H-37,W-x-215,37),light);
            Label(filtered.Length+T(" images"),new Rectangle(W-196,H-37,180,37),accent,mono,2);
        }
    }
    void ChooseExport(){
        string chosen=FolderPicker.Show(this,T("Save copies here. Existing files will be kept."),!String.IsNullOrEmpty(folder)&&Directory.Exists(folder)?folder:null);
        if(!String.IsNullOrEmpty(chosen))RunExport(chosen);
    }
    void ExportOne(string source,string dir,int edge,bool jpeg,int quality){
        Size original;
        using(var image=WindowsImage.Load(source,edge,out original,false)){
            string stem=Path.Combine(dir,Path.GetFileNameWithoutExtension(source));
            string ext=jpeg?".jpg":".png",dest=stem+ext;
            for(int n=2;File.Exists(dest)||Directory.Exists(dest);n++)dest=stem+" ("+n+")"+ext;
            if(!jpeg){Write(image,dest,quality);return;}
            using(var flat=new Bitmap(image.Width,image.Height,System.Drawing.Imaging.PixelFormat.Format24bppRgb)){
                using(var canvas=Graphics.FromImage(flat)){
                    canvas.Clear(Color.White);canvas.DrawImageUnscaled(image,0,0);
                }
                Write(flat,dest,quality);
            }
        }
    }
    async void RunExport(string dir){
        if(batch!=null||picks.Count==0)return;
        string[] files=Picked();
        int edge=limits[limitIndex],quality=Number("jpeg"),saved=0,failed=0;
        bool jpeg=jpegBatch;
        string firstError="";
        batch=new CancellationTokenSource();
        try{
            foreach(string path in files){
                if(batch.IsCancellationRequested||IsDisposed)break;
                progress=T("Exporting ")+(saved+failed+1)+" / "+files.Length+"     "+Path.GetFileName(path);
                Invalidate();
                try{await Task.Run(()=>ExportOne(path,dir,edge,jpeg,quality));saved++;}
                catch(Exception ex){if(failed++==0)firstError=Path.GetFileName(path)+"   "+ex.GetBaseException().Message;}
            }
            if(!IsDisposed)Say((batch.IsCancellationRequested?T("Stopped   "):"")+saved+T(" saved")+
                (failed==0?"":"   "+failed+T(" failed   ")+firstError));
        }finally{
            batch.Dispose();batch=null;exportPanel=false;
            if(!IsDisposed)Invalidate();
        }
    }
    protected override void OnFormClosing(FormClosingEventArgs e){
        if(batch!=null&&e.CloseReason==CloseReason.UserClosing){
            batch.Cancel();e.Cancel=true;Say("Stopping after this file");
        }
        base.OnFormClosing(e);
    }
}
