using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Path=System.IO.Path;

internal sealed partial class Frame {
    bool gallery,pasted;
    string[] roll={},matches={};
    string location="";
    int highlighted,columns=1,rowHeight=150,sheetVersion;
    Dictionary<int,Button> visible=new Dictionary<int,Button>();
    ScrollViewer shelf;
    Canvas tiles;
    static bool Supported(string path){return formats.Contains(Path.GetExtension(path),StringComparer.OrdinalIgnoreCase);}
    static string[] Sorted(string folder){
        var list=Directory.EnumerateFiles(folder).Where(Supported).ToArray();
        Array.Sort(list,StrCmpLogicalW);
        return list;
    }
    void SetupLibrary(){
        shelf=N<ScrollViewer>("Shelf");tiles=N<Canvas>("Tiles");
        shelf.ScrollChanged+=delegate{DrawSheet();};
        tiles.SizeChanged+=delegate{DrawSheet();};
        N<TextBox>("Find").TextChanged+=delegate{if(gallery)Filter();};
        Click("StartOpen",()=>OpenFile());Click("StartFolder",PickFolder);Click("SheetOpen",PickFolder);
        Click("StartPaste",Paste);Click("GridView",Gallery);Click("SheetBack",LeaveGallery);
        Click("SheetSort",()=>{Array.Reverse(roll);B("SheetSort").Content=(string)B("SheetSort").Content=="A → Z"?"Z → A":"A → Z";Filter();});
        Click("SheetSmall",()=>ResizeSheet(-35));Click("SheetLarge",()=>ResizeSheet(35));
        Click("StartOptions",Preferences);Click("Options",Preferences);Click("Keep",()=>EndOptions(true));Click("Discard",()=>EndOptions(false));
        Click("Defaults",()=>{ReadSettings(new string[0]);StyleView();OptionsList();ReadDesktop();});
        Click("Spin",Spin);
        var iris=N<Canvas>("Iris");
        for(int i=0;i<6;i++){
            var path=new System.Windows.Shapes.Path{
                Data=Geometry.Parse("M64 19 A45 45 0 0 1 103 41.5 L73.5 47.55 L54.5 47.55 Z"),
                Fill=new LinearGradientBrush(Hex("#B8BAC0"),Hex("#414448"),45+i*13),
                Stroke=Brushes.Black,StrokeThickness=.75,RenderTransform=new RotateTransform(i*60,64,64)};
            if(i==0)path.SetResourceReference(System.Windows.Shapes.Path.FillProperty,"accent");
            iris.Children.Add(path);
        }
        StyleView();
    }
    void Page(){
        bool home=original==null&&!gallery;
        N<Grid>("StartPage").Visibility=Vis(home);N<Grid>("Sheet").Visibility=Vis(gallery);
        N<Grid>("Monitor").Visibility=Vis(!home&&!gallery);
        N<Border>("Toolbar").Visibility=Vis(!home&&!gallery);
        N<Border>("Foot").Visibility=Vis(!home&&!gallery&&!big);
        N<Border>("Rail").Visibility=Vis(!home&&!gallery&&RailVisible&&!big);
        Text("Folder",gallery?location:home?"Image viewer":pasted?"Clipboard":Path.GetDirectoryName(file));
        if(home)win.Title="Still";
        else if(gallery)win.Title="Still — "+location;
        else win.Title="Still — "+Path.GetFileName(file);
    }
    void BeginHome(){ShowView();Text("StartStatus","Ready");}
    void PickFolder(){
        using(var pick=new System.Windows.Forms.FolderBrowserDialog{Description="Browse pictures in a folder",ShowNewFolderButton=false}){
            if(original!=null&&!pasted)pick.SelectedPath=Path.GetDirectoryName(file);
            if(pick.ShowDialog()==System.Windows.Forms.DialogResult.OK)OpenDirectory(pick.SelectedPath);
        }
    }
    void OpenPaths(string[] names,bool editor=false){
        if(names==null||names.Length==0||optionsOpen)return;
        if(Directory.Exists(names[0])){OpenDirectory(names[0]);return;}
        string[] chosen=names.Length>1?names.Where(Supported).Select(Path.GetFullPath).ToArray():null;
        Request(chosen!=null&&chosen.Length>0?chosen[0]:names[0],-1,editor,chosen);
    }
    void Paste(){
        if(Clipboard.ContainsFileDropList()){OpenPaths(Clipboard.GetFileDropList().Cast<string>().ToArray());return;}
        var data=Clipboard.GetImage();
        if(data==null){Note("Copy an image or a picture file first.");return;}
        generation++;scan++;pending=-1;
        var bmp=new WriteableBitmap(data);bmp.Freeze();
        files=new string[0];CloseSheet();Load("Clipboard.png",bmp,true);ShowView();
    }
    void Spin(){
        if(original==null)return;
        var rotated=new TransformedBitmap(original,new RotateTransform(90));rotated.Freeze();
        original=source=rotated;turn=0;picture.Source=original;selection=kept=Full;beforeWall=preset="Free";
        Choose("Free");NewPicture();Note(original.PixelWidth+" × "+original.PixelHeight+"   Rotated   ·   Ctrl+S to save a copy");
    }
    void Gallery(){
        if(gallery){LeaveGallery();return;}
        if(original==null||pasted){PickFolder();return;}
        Present(files,Path.GetDirectoryName(file));
    }
    async void OpenDirectory(string folder){
        try{
            Present(new string[0],folder);
            int id=sheetVersion;Text("EmptySheet","Reading folder…");
            var list=await Task.Run(()=>Sorted(folder));
            if(closed||!gallery||id!=sheetVersion)return;
            roll=list;Filter();
        }catch(Exception e){Note(e.GetBaseException().Message);Text("EmptySheet","Cannot read this folder");}
    }
    void Present(string[] items,string path){
        if(big)FullScreen();
        if(!viewing)ShowView();
        generation++;reelId++;pending=-1;sheetVersion++;
        location=path;gallery=true;roll=(string[])items.Clone();
        B("SheetSort").Content="A → Z";Page();
        N<TextBox>("Find").Clear();Filter();win.Focus();
    }
    void CloseSheet(){
        if(!gallery)return;
        gallery=false;sheetVersion++;visible.Clear();tiles.Children.Clear();
        roll=matches=new string[0];Page();
    }
    void LeaveGallery(){generation++;pending=-1;CloseSheet();ShowView();}
    void Filter(){
        var find=N<TextBox>("Find").Text.Trim();N<TextBlock>("Hint").Visibility=Vis(find.Length==0);
        matches=find.Length==0?roll:roll.Where(p=>Path.GetFileName(p).IndexOf(find,StringComparison.OrdinalIgnoreCase)>=0).ToArray();
        highlighted=Math.Max(0,Array.IndexOf(matches,file));
        Text("EmptySheet",matches.Length>0?"":roll.Length>0?"No matching filenames":"No pictures in this folder");
        ResetTiles();Highlight(highlighted);
    }
    void ResizeSheet(int delta){
        thumbSize=(int)Clamp(thumbSize+delta,100,300);Persist();ResetTiles();Highlight(highlighted);
    }
    void ResetTiles(){
        visible.Clear();tiles.Children.Clear();shelf.ScrollToTop();DrawSheet();
    }
    void Highlight(int value){
        if(matches.Length==0){Text("SheetCount","0 images");Text("SheetInfo","");return;}
        highlighted=(int)Clamp(value,0,matches.Length-1);
        double y=(highlighted/columns)*rowHeight;
        if(y<shelf.VerticalOffset)shelf.ScrollToVerticalOffset(y);
        else if(y+rowHeight>shelf.VerticalOffset+shelf.ViewportHeight)shelf.ScrollToVerticalOffset(y+rowHeight-shelf.ViewportHeight);
        Text("SheetInfo",Path.GetFileName(matches[highlighted]));
        Text("SheetCount",(highlighted+1)+" / "+matches.Length);
        foreach(var pair in visible)pair.Value.Tag=pair.Key==highlighted?"on":"";
    }
    void SelectImage(int n){
        if(n>=0&&n<matches.Length)Request(matches[n],-1,false,matches);
    }
    readonly SemaphoreSlim smallJobs=new SemaphoreSlim(2);
    async void TileImage(int i,Button cell,Image thumb){
        var name=matches[i];BitmapSource result;
        if(cache.TryGetValue(name,out result)){thumb.Source=result;return;}
        await smallJobs.WaitAsync();
        try{
            Button alive;
            if(!gallery||!visible.TryGetValue(i,out alive)||cell!=alive||closed)return;
            result=await Task.Run(()=>Thumb(name));
            if(gallery&&visible.TryGetValue(i,out alive)&&cell==alive&&!closed){Remember(name,result);thumb.Source=result;}
        }catch(Exception){cell.ToolTip="Cannot preview "+Path.GetFileName(name);}
        finally{smallJobs.Release();}
    }
    void Remember(string name,BitmapSource image){
        if(cache.Count>=110)cache.Remove(cache.Keys.First());
        cache[name]=image;
    }
    void DrawSheet(){
        if(!gallery||closed||tiles.ActualWidth<10)return;
        int cols=Math.Max(1,(int)tiles.ActualWidth/thumbSize);
        int height=(int)(thumbSize*.72)+33;
        if(columns!=cols||rowHeight!=height){visible.Clear();tiles.Children.Clear();}
        columns=cols;rowHeight=height;
        tiles.Height=((matches.Length+cols-1)/cols)*(double)height;
        int a=Math.Max(0,(int)(shelf.VerticalOffset/height)-1)*cols;
        int b=Math.Min(matches.Length,((int)((shelf.VerticalOffset+shelf.ViewportHeight)/height)+2)*cols);
        foreach(var k in visible.Keys.Where(k=>k<a||k>=b).ToArray()){tiles.Children.Remove(visible[k]);visible.Remove(k);}
        double w=Math.Floor(tiles.ActualWidth/cols);
        for(int i=a;i<b;i++){
            Button cell;
            if(!visible.TryGetValue(i,out cell)){
                int n=i;
                var image=new Image{Height=height-40,Stretch=Stretch.Uniform};
                RenderOptions.SetBitmapScalingMode(image,BitmapScalingMode.HighQuality);
                var group=new StackPanel{Width=thumbSize-14};group.Children.Add(image);
                group.Children.Add(new TextBlock{Text=Path.GetFileName(matches[i]),Margin=new Thickness(2,4,2,0),TextAlignment=TextAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis});
                cell=new Button{Content=group,Background=Brushes.Transparent,BorderBrush=Brushes.Transparent,Focusable=false,
                    ToolTip=matches[i],Height=height-5,Padding=new Thickness(1),Tag=i==highlighted?"on":""};
                cell.Click+=delegate{SelectImage(n);};visible[i]=cell;tiles.Children.Add(cell);
                TileImage(i,cell,image);
            }
            cell.Width=w-6;Canvas.SetLeft(cell,(i%cols)*w+2);Canvas.SetTop(cell,(i/cols)*height+2);
        }
    }
    bool LibraryKey(KeyEventArgs e){
        var ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
        if(optionsOpen){
            if(e.Key==Key.Escape)EndOptions(false);else if(e.Key==Key.Enter)EndOptions(true);else return false;
        }else if(ctrl&&e.Key==Key.O&&(Keyboard.Modifiers&ModifierKeys.Shift)!=0)PickFolder();
        else if(ctrl&&e.Key==Key.O)OpenFile();
        else if(ctrl&&e.Key==Key.OemComma)Preferences();
        else if(ctrl&&e.Key==Key.V&&!N<TextBox>("Find").IsKeyboardFocused)Paste();
        else if(gallery){
            var f=N<TextBox>("Find");
            if(e.Key==Key.Escape){if(f.Text.Length>0)f.Clear();else LeaveGallery();}
            else if(e.Key==Key.Enter)SelectImage(highlighted);
            else if(ctrl&&e.Key==Key.F){f.Focus();f.SelectAll();}
            else if(e.Key==Key.Down)Highlight(highlighted+columns);
            else if(e.Key==Key.Up)Highlight(highlighted-columns);
            else if(e.Key==Key.Tab)LeaveGallery();
            else if(f.IsKeyboardFocused)return false;
            else if(e.Key==Key.Left)Highlight(highlighted-1);
            else if(e.Key==Key.Right)Highlight(highlighted+1);
            else if(e.Key==Key.Home)Highlight(0);
            else if(e.Key==Key.End)Highlight(matches.Length-1);
            else return false;
        }else if(original==null){
            if(e.Key==Key.Escape)win.Close();else return false;
        }else return false;
        return true;
    }
}
