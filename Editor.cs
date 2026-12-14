using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using Microsoft.Win32;
using Image=System.Windows.Controls.Image;
using Path=System.IO.Path;
using Shape=System.Windows.Shapes;
using Brush=System.Windows.Media.Brush;

[assembly:AssemblyTitle("Still")]
[assembly:AssemblyDescription("Still image viewer")]
[assembly:AssemblyVersion("1.0.0.0")]
internal sealed partial class Frame {
    Window win;
    Canvas board;
    Image picture;
    BitmapSource source,original;
    string file, preset="Free",beforeWall="Free";
    Rect selection,start,frame,display,kept;
    double zoom,ratio;
    bool wall,fit,drag;
    int corner=-1;
    Point down;
    int sw,sh,turn;
    Color accent,deep;
    static readonly string[] keys={"Free","Original","Square","Wide","Classic","Tall"};
    readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Still");
    [DllImport("user32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
    static extern bool SystemParametersInfoW(uint action,uint param,string file,uint flags);
    [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
    T N<T>(string id) where T:class {return win.FindName(id) as T;}
    Button B(string id){return N<Button>(id);}
    void Text(string id,string s){N<TextBlock>(id).Text=s;}
    void Mark(string id,bool on){B(id).Tag=on?"on":"";}
    void Note(string s){Text("Message",s);if(viewing)Text("Info",s);}
    void Safe(Action act) {
        try{act();}catch(Exception ex){Note(ex.Message);}
    }
    void Click(string id,Action action){B(id).Click+=delegate{Safe(action);};}
    static Color Hex(string hex){return (Color)ColorConverter.ConvertFromString(hex);}
    static Color Mix(Color a,Color b,double f){return Color.FromRgb((byte)(a.R*(1-f)+b.R*f),(byte)(a.G*(1-f)+b.G*f),(byte)(a.B*(1-f)+b.B*f));}
    void Colour(string k, Color c){var b=new SolidColorBrush(c);b.Freeze();win.Resources[k]=b;}
    void Palette(){
        string hex="#a2cbee";
        try{
            var css=File.ReadAllText(Path.Combine(PaletteFolder,"desktop.css"));
            var m=System.Text.RegularExpressions.Regex.Match(css,@"--mint-desktop:\s*(#[0-9A-Fa-f]{6})");
            if(sync && m.Success)hex=m.Groups[1].Value;
        }catch(IOException){}
        accent=Hex(hex);
        Color tone=Color.FromRgb((byte)Math.Max(0,accent.R*2-252),(byte)Math.Max(0,accent.G*2-252),(byte)Math.Max(0,accent.B*2-252));
        deep=Hex("#101114");
        Colour("accent",accent); Colour("fg",Mix(accent,Colors.White,.79)); Colour("deep",deep);
        Colour("soft",Mix(accent,Hex("#b9bebe"),.63));Colour("panel",Hex("#242529"));
        Colour("tile",Mix(deep,accent,.104));Colour("hover",Mix(deep,accent,.21));Colour("active",Mix(deep,accent,.19));
        Colour("edge",Mix(deep,accent,.52));Colour("line",Mix(deep,accent,.19));
        win.Resources["bar"]=new LinearGradientBrush(Hex("#44464b"),Hex("#242529"),90);
        win.Resources["veil"]=new LinearGradientBrush(Color.FromArgb(86,deep.R,deep.G,deep.B),Color.FromArgb(220,deep.R,deep.G,deep.B),90);
    }
    Frame(){
        using(var data=Assembly.GetExecutingAssembly().GetManifestResourceStream("Frame.xaml")) win=(Window)XamlReader.Load(data);
        LoadSettings();Palette();
        var bounds=SystemParameters.WorkArea;
        win.Width=Math.Min(win.Width,bounds.Width-34);win.Height=Math.Min(win.Height,bounds.Height-34);
        var size=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
        sw=size.Width;sh=size.Height;
        board=N<Canvas>("Board");picture=N<Image>("Picture");
        board.SizeChanged+=delegate{Layout();};
        board.MouseLeftButtonDown+=Begin;board.MouseMove+=Move;board.MouseLeftButtonUp+=End;
        board.LostMouseCapture+=delegate{drag=false;Draw();};
        board.MouseWheel+=Wheel;
        SetupViewer();win.PreviewKeyDown+=KeyDown;
        win.Activated+=delegate{Palette();};
        win.Drop+=delegate(object o,DragEventArgs e){
            var list=e.Data.GetData(DataFormats.FileDrop) as string[];
            if(list!=null && list.Length>0)Safe(()=>{Load(list[0]);ShowView();});
        };
        Click("Min",()=>win.WindowState=WindowState.Minimized);
        Click("Max",()=>win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
        Click("Quit",()=>win.Close());
        Click("Open",()=>OpenFile());
        Click("Reset",()=>{turn=0;source=original;picture.Source=source;kept=Full;beforeWall="Free";Choose("Free");});
        Click("TurnL",()=>Rotate(3));Click("TurnR",()=>Rotate(1));
        Click("CropTab",()=>Mode(false));Click("WallTab",()=>Mode(true));
        Click("Fit",()=>{fit=true;Choose(preset);});Click("Fill",()=>{fit=false;Choose(preset);});
        Click("Save",Save);
        Click("CopyImage",()=>{Clipboard.SetImage(Output());Note("Image copied.");});
        Click("CopyPath",()=>{Clipboard.SetText(file);Note("Original path copied.");});
        Click("Reveal",()=>Process.Start("explorer.exe","/select,\""+file+"\""));
        foreach(string name in keys){var id=name;Click(id,()=>Choose(id));}
        Text("ScreenInfo","Primary resolution  ·  All monitors");
    }
    bool OpenFile(){
        var dlg=new OpenFileDialog{Title="Open image",Filter="Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp;*.heic;*.avif;*.jfif|All files|*.*"};
        if((win.IsVisible?dlg.ShowDialog(win):dlg.ShowDialog())!=true)return false;
        Load(dlg.FileName);return true;
    }
    Rect Full{get{return new Rect(0,0,source.PixelWidth,source.PixelHeight);}}
    static BitmapSource Decode(string path){
        BitmapSource img;
        using(var fileStream=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            var dec=BitmapDecoder.Create(fileStream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
            if(dec.Frames.Count==0)throw new NotSupportedException("No image in this file.");
            var f=dec.Frames[0];
            if((long)f.PixelWidth*f.PixelHeight>150000000)throw new NotSupportedException("This image is too large for Still.");
            int orientation=1;
            try{
                var md=f.Metadata as BitmapMetadata;
                if(md!=null)orientation=Convert.ToInt32(md.GetQuery("/app1/ifd/{ushort=274}")??md.GetQuery("/ifd/{ushort=274}")??1);
            }catch(Exception){}
            img=f;
            if(orientation>=2&&orientation<=8){
                var t=new TransformGroup();
                if(orientation==2||orientation==4||orientation==5||orientation==7)t.Children.Add(new ScaleTransform(-1,1));
                t.Children.Add(new RotateTransform(orientation==3||orientation==4?180:orientation==6||orientation==7?90:orientation==5||orientation==8?270:0));
                img=new TransformedBitmap(img,t);
            }
            img.Freeze();
        }
        return img;
    }
    void Load(string name,BitmapSource ready=null){
        string path=Path.GetFullPath(name);
        var decoded=ready??Decode(path);
        file=path;original=source=decoded;turn=0;wall=false;fit=false;preset="Free";
        Text("FileName",Path.GetFileName(file));win.Title="Still — "+Path.GetFileName(file);
        picture.Source=source;
        var small=new TransformedBitmap(source,new ScaleTransform(Math.Min(1,84.0/source.PixelWidth),Math.Min(1,84.0/source.PixelWidth)));
        small.Freeze();N<Image>("Backdrop").Source=small;
        selection=kept=Full;beforeWall="Free";Mode(false);Choose("Free");
        NewPicture();
    }
    void Rotate(int amount){
        turn=(turn+amount)%4;
        source=turn==0?original:new TransformedBitmap(original,new RotateTransform(turn*90));
        picture.Source=source;
        kept=Full;beforeWall="Free";
        Choose(preset);
    }
    void Mode(bool wallpaper){
        if(wall==wallpaper && wall)return;
        bool was=wall;
        if(wallpaper&&!was){kept=selection;beforeWall=preset;}
        wall=wallpaper;
        Mark("WallTab",wall);Mark("CropTab",!wall);
        N<StackPanel>("WallPanel").Visibility=wall?Visibility.Visible:Visibility.Collapsed;
        N<StackPanel>("CropPanel").Visibility=wall?Visibility.Collapsed:Visibility.Visible;
        Text("Heading",wall?"Desktop":"Crop image");
        B("Save").Content=wall?"Set as wallpaper":"Save a copy";
        B("Save").ToolTip=wall?"Apply the preview to your Windows desktop":"Save this crop as a new file  ·  Ctrl+S";
        if(wall)Choose(preset);
        else if(was){Choose(beforeWall);selection=kept;Layout();}
        else if(selection.Width<=0)Choose("Free");
    }
    void Choose(string name){
        preset=name;
        ratio=wall?(double)sw/sh:name=="Original"?Full.Width/Full.Height:name=="Square"?1:name=="Wide"?16.0/9:name=="Classic"?4.0/3:name=="Tall"?9.0/16:0;
        foreach(var id in keys)Mark(id,id==name);
        Mark("Fit",fit);Mark("Fill",!fit);
        Text("Details",wall?(fit?"Keep the entire image with a tinted border.":"Drag the frame to position your wallpaper. Scroll to zoom in."):"Drag to crop or move the frame. Scroll to resize it.");
        selection=Full;
        if(ratio>0 && !(wall&&fit)){
            Rect basis=wall?kept:Full;
            double w=Math.Min(basis.Width,basis.Height*ratio),h=w/ratio;
            selection=new Rect(basis.X+(basis.Width-w)/2,basis.Y+(basis.Height-h)/2,w,h);
        }
        Note(wall?"Your original image stays untouched.":"The original file stays unchanged.");
        Layout();
    }
    static void Locate(FrameworkElement item,Rect r){
        Canvas.SetLeft(item,r.Left);Canvas.SetTop(item,r.Top);
        item.Width=r.Width;item.Height=r.Height;
    }
    void Layout(){
        if(source==null||board.ActualWidth<80||board.ActualHeight<80)return;
        double w=board.ActualWidth,h=board.ActualHeight;
        double areaW=w-68,areaH=h-68;
        if(wall&&fit){
            double m=Math.Min(areaW/sw,areaH/sh);
            areaW=sw*m;areaH=sh*m;
        }
        zoom=Math.Min(areaW/Full.Width,areaH/Full.Height);
        display=new Rect((w-Full.Width*zoom)/2,(h-Full.Height*zoom)/2,Full.Width*zoom,Full.Height*zoom);
        Locate(picture,display);
        Locate(N<Border>("Paper"),wall&&fit?new Rect((w-areaW)/2,(h-areaH)/2,areaW,areaH):display);
        Text("SourceSize",Full.Width+" × "+Full.Height+" px");
        Text("ScaleInfo",Math.Round(zoom*100)+"%");
        Draw();
    }
    Int32Rect Crop{
        get{
            int x=Math.Max(0,Math.Min((int)Full.Width-1,(int)Math.Round(selection.Left)));
            int y=Math.Max(0,Math.Min((int)Full.Height-1,(int)Math.Round(selection.Top)));
            return new Int32Rect(x,y,Math.Max(1,Math.Min((int)Math.Round(selection.Width),source.PixelWidth-x)),Math.Max(1,Math.Min((int)Math.Round(selection.Height),source.PixelHeight-y)));
        }
    }
    Point[] Points(Rect r){return new[]{r.TopLeft,r.TopRight,r.BottomRight,r.BottomLeft};}
    void Draw(){
        if(source==null||zoom<=0||selection.Width<=0)return;
        frame=new Rect(display.X+selection.X*zoom,display.Y+selection.Y*zoom,selection.Width*zoom,selection.Height*zoom);
        Locate(N<Shape.Rectangle>("Outline"),frame);
        bool visible=!(wall&&fit);
        N<Shape.Rectangle>("Outline").Visibility=visible?Visibility.Visible:Visibility.Hidden;
        var mask=new GeometryGroup{FillRule=FillRule.EvenOdd};
        mask.Children.Add(new RectangleGeometry(display));mask.Children.Add(new RectangleGeometry(frame));
        N<Shape.Path>("Mask").Data=visible?mask:null;
        var corners=new GeometryGroup();
        foreach(Point q in Points(frame)){
            double a=Math.Min(15,frame.Width*.18),b=Math.Min(15,frame.Height*.18);
            corners.Children.Add(new LineGeometry(q,new Point(q.X+(q.X==frame.Left?a:-a),q.Y)));
            corners.Children.Add(new LineGeometry(q,new Point(q.X,q.Y+(q.Y==frame.Top?b:-b))));
        }
        N<Shape.Path>("Handles").Data=visible?corners:null;
        var lines=new GeometryGroup();
        if(visible&&(drag||selection!=Full))for(int i=1;i<3;i++){
            double xx=frame.X+frame.Width*i/3,yy=frame.Y+frame.Height*i/3;
            lines.Children.Add(new LineGeometry(new Point(xx,frame.Top),new Point(xx,frame.Bottom)));
            lines.Children.Add(new LineGeometry(new Point(frame.Left,yy),new Point(frame.Right,yy)));
        }
        N<Shape.Path>("Thirds").Data=lines;
        Text("OutputInfo",wall?sw+" × "+sh+" px":Crop.Width+" × "+Crop.Height+" px");
    }
    static double Clamp(double v,double a,double b){return Math.Max(a,Math.Min(b,v));}
    Point InImage(Point pt){return new Point(Clamp((pt.X-display.X)/zoom,0,Full.Width),Clamp((pt.Y-display.Y)/zoom,0,Full.Height));}
    int Hit(Point q){
        var arr=Points(frame);
        for(int i=0;i<4;i++)if((q-arr[i]).Length<Math.Min(22,Math.Min(frame.Width,frame.Height)*.34))return i;
        if(!wall && preset=="Free" && selection==Full)return 5;
        return frame.Contains(q)?4:5;
    }
    void Begin(object sender,MouseButtonEventArgs e){
        if(wall&&fit)return;
        Point pt=e.GetPosition(board);
        corner=Hit(pt);
        if(corner==5&&!display.Contains(pt))return;
        down=InImage(pt);start=selection;drag=true;
        board.Focus();board.CaptureMouse();Draw();
    }
    void Offset(Rect from,double dx,double dy){
        selection=new Rect(Clamp(from.X+dx,0,Full.Width-from.Width),Clamp(from.Y+dy,0,Full.Height-from.Height),from.Width,from.Height);
        Draw();
    }
    void Resize(Point anchor,Point to){
        int sx=to.X<anchor.X?-1:1,sy=to.Y<anchor.Y?-1:1;
        double mw=sx==1?Full.Width-anchor.X:anchor.X,mh=sy==1?Full.Height-anchor.Y:anchor.Y;
        double w=Math.Min(mw,Math.Max(2,Math.Abs(to.X-anchor.X))),h=Math.Min(mh,Math.Max(2,Math.Abs(to.Y-anchor.Y)));
        if(ratio>0){w=Math.Min(Math.Min(mw,mh*ratio),Math.Max(w,h*ratio));h=w/ratio;}
        if(w<1||h<1)return;
        selection=new Rect(anchor,new Point(anchor.X+sx*w,anchor.Y+sy*h));Draw();
    }
    void Move(object sender, MouseEventArgs e){
        if(wall&&fit){board.Cursor=Cursors.Arrow;return;}
        Point pt=e.GetPosition(board);
        if(!drag){
            int i=Hit(pt);
            board.Cursor=i<4?(i%2==0?Cursors.SizeNWSE:Cursors.SizeNESW):i==4?Cursors.SizeAll:display.Contains(pt)?Cursors.Cross:Cursors.Arrow;
            return;
        }
        Point to=InImage(pt);
        if(corner==4){Offset(start,to.X-down.X,to.Y-down.Y);return;}
        Resize(corner==5?down:Points(start)[(corner+2)%4],to);
    }
    void End(object sender,MouseButtonEventArgs e){drag=false;board.ReleaseMouseCapture();Draw();}
    void Wheel(object sender,MouseWheelEventArgs e){
        if((wall&&fit)||drag)return;
        Point focal=InImage(e.GetPosition(board));
        double scale=e.Delta>0?.90:1/.90;
        if(scale<1&&Math.Min(selection.Width,selection.Height)<20)return;
        scale=Math.Min(scale,Math.Min(Full.Width/selection.Width,Full.Height/selection.Height));
        double w=selection.Width*scale,h=selection.Height*scale;
        selection=new Rect(Clamp(focal.X+(selection.X-focal.X)*scale,0,Full.Width-w),Clamp(focal.Y+(selection.Y-focal.Y)*scale,0,Full.Height-h),w,h);
        Draw();
    }
    void KeyDown(object sender,KeyEventArgs e){
        if(viewing){Safe(()=>ViewKey(e));return;}
        if(e.Key==Key.Escape){if(drag){selection=start;drag=false;board.ReleaseMouseCapture();Draw();}else ShowView();e.Handled=true;return;}
        bool ctrl=(Keyboard.Modifiers&ModifierKeys.Control)!=0;
        if(e.Key==Key.C&&ctrl)Safe(()=>ClipboardCopy());
        else if(e.Key==Key.S&&ctrl&&!wall)Safe(Save);
        else if(e.Key==Key.O&&ctrl)Safe(()=>OpenFile());
        else if(!ctrl&&e.Key==Key.W)Mode(true);
        else if(!ctrl&&e.Key==Key.C)Mode(false);
        else if(!ctrl&&e.Key==Key.R)B("Reset").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        else if(!(wall&&fit)&&e.Key>=Key.Left&&e.Key<=Key.Down){
            int step=(Keyboard.Modifiers&ModifierKeys.Shift)!=0?10:1;
            Offset(selection,e.Key==Key.Left?-step:e.Key==Key.Right?step:0,e.Key==Key.Up?-step:e.Key==Key.Down?step:0);
        }else return;
        e.Handled=true;
    }
    void ClipboardCopy(){Clipboard.SetImage(Output());Note("Image copied.");}
    BitmapSource Output(){
        var crop=new CroppedBitmap(source,Crop);
        if(!wall)return crop;
        var v=new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
        using(var ctx=v.RenderOpen()){
            ctx.DrawRectangle(new SolidColorBrush(deep),null,new Rect(0,0,sw,sh));
            double z=Math.Min((double)sw/crop.PixelWidth,(double)sh/crop.PixelHeight);
            double width=fit?crop.PixelWidth*z:sw,height=fit?crop.PixelHeight*z:sh;
            ctx.DrawImage(crop,new Rect((sw-width)/2,(sh-height)/2,width,height));
        }
        var bmp=new RenderTargetBitmap(sw,sh,96,96,PixelFormats.Pbgra32);
        bmp.Render(v);bmp.Freeze();return bmp;
    }
    static void Encode(string dest,BitmapSource img){
        var ext=Path.GetExtension(dest).ToLowerInvariant();
        BitmapEncoder encoder;
        if(ext==".jpg"||ext==".jpeg")encoder=new JpegBitmapEncoder{QualityLevel=97};
        else if(ext==".png")encoder=new PngBitmapEncoder();
        else throw new InvalidOperationException("Use a PNG or JPEG filename.");
        encoder.Frames.Add(BitmapFrame.Create(img));
        string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None))encoder.Save(stream);
            File.Move(temp,dest);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    void Save(){
        if(wall){
            Directory.CreateDirectory(root);
            var dest=Path.Combine(root,"Wallpaper-"+Guid.NewGuid().ToString("N")+".jpg");
            Encode(dest,Output());
            if(!SystemParametersInfoW(20,0,dest,3))throw new System.ComponentModel.Win32Exception(Marshal.GetLastWin32Error());
            Note("Desktop wallpaper applied.");
        }else{
            var dlg=new SaveFileDialog{Title="Save a cropped copy",Filter="PNG image|*.png|JPEG image|*.jpg",AddExtension=true,
                InitialDirectory=Path.GetDirectoryName(file),FileName=Path.GetFileNameWithoutExtension(file)+" - crop",OverwritePrompt=false};
            if(dlg.ShowDialog(win)!=true)return;
            if(File.Exists(dlg.FileName)||string.Equals(dlg.FileName,file,StringComparison.OrdinalIgnoreCase)){
                Note("That file already exists. Choose a new filename.");return;
            }
            Encode(dlg.FileName,Output());
            Note("Saved  ·  "+Path.GetFileName(dlg.FileName));
        }
    }
#if TEST
    static void MakeIcon(){
        var v=new DrawingVisual();
        using(var ctx=v.RenderOpen()) {
            ctx.DrawRoundedRectangle(new SolidColorBrush(Hex("#202227")),null,new Rect(0,0,32,32),5,5);
            ctx.DrawGeometry(new SolidColorBrush(Hex("#dee3e9")),null,Geometry.Parse("M4 6 H28 V26 H4 Z M6 8 H26 V24 H6 Z M8 22 L14 13 18 18 21 15 25 22 Z"));
            ctx.DrawEllipse(new SolidColorBrush(Hex("#87c5f0")),null,new Point(21,11),2,2);
        }
        using(var fileOut=new BinaryWriter(File.Create("Still.ico"))){
            int[] sizes={16,24,32,48,64,128,256};
            fileOut.Write((ushort)0);fileOut.Write((ushort)1);fileOut.Write((ushort)sizes.Length);
            var body=new MemoryStream();
            foreach(int size in sizes){
                var r=new RenderTargetBitmap(size,size,size*3,size*3,PixelFormats.Pbgra32);
                r.Render(v);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(r));
                int offset=(int)body.Length;
                encoder.Save(body);
                fileOut.Write((byte)size);fileOut.Write((byte)size);fileOut.Write((ushort)0);
                fileOut.Write((ushort)1);fileOut.Write((ushort)32);
                fileOut.Write((int)body.Length-offset);fileOut.Write(6+16*sizes.Length+offset);
            }
            fileOut.Write(body.ToArray());
        }
    }
    void Render(string dest){
        win.UpdateLayout();Layout();win.UpdateLayout();
        var child=win.Content as FrameworkElement;
        var target=new RenderTargetBitmap((int)child.ActualWidth,(int)child.ActualHeight,96,96,PixelFormats.Pbgra32);
        target.Render(child);Encode(dest,target);
    }
    void Verify(string dir){
        Directory.CreateDirectory(dir);
        MakeIcon();
        win.ShowInTaskbar=false;win.ShowActivated=false;win.Left=-17000;win.Top=-17000;
        win.WindowStartupLocation=WindowStartupLocation.Manual;win.Show();
        try{
            TestView(dir);
            Choose("Classic");
            Resize(new Point(0,0),new Point(Full.Width*.72,Full.Height*.65));
            Offset(selection,Full.Width*.20,Full.Height*.10);
            Render(Path.Combine(dir,"Crop.png"));
            var src=Output();
            if(Math.Abs((double)src.PixelWidth/src.PixelHeight-4.0/3)>.01)throw new Exception("Crop ratio");
            var dest=Path.Combine(dir,"test.png");Encode(dest,src);
            var check=Decode(dest);if(check.PixelWidth!=Crop.Width||check.PixelHeight!=Crop.Height)throw new Exception("Bad crop");
            var prev=selection;
            Mode(true);Render(Path.Combine(dir,"Wallpaper.png"));
            if(Output().PixelWidth!=sw||Output().PixelHeight!=sh)throw new Exception("Wallpaper size");
            fit=true;Choose(preset);
            Encode(Path.Combine(dir,"sample.jpg"),Output());
            Mode(false);if(selection!=prev)throw new Exception("Crop lost");
            Choose("Free");
            if(Hit(new Point(display.X+display.Width/2,display.Y+display.Height/2))!=5)throw new Exception("Free drag");
            Mode(true);Render(Path.Combine(dir,"Desktop.png"));Mode(false);
            Rotate(1);if(source.PixelHeight!=original.PixelWidth)throw new Exception("Bad rotation");
            Rotate(3);Choose("Wide");win.Width=842;win.Height=588;
            Render(Path.Combine(dir,"Small.png"));
            File.WriteAllText(Path.Combine(dir,"OK"),sw+" x "+sh);
        }finally{win.Close();}
    }
#endif
    [STAThread] static int Main(string[] args){
        SetProcessDPIAware();
#if TEST
        bool test=args.Length==3&&args[0]=="--verify";
#endif
        try{
            var app=new Application();
            app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
            var tool=new Frame();
#if TEST
            if(test){tool.Load(args[1]);tool.Verify(args[2]);return 0;}
#endif
            bool editor=args.Length==2&&args[0]=="--edit";
            if(args.Length>0)tool.Load(args[editor?1:0]);
            else if(!tool.OpenFile())return 0;
            if(!editor)tool.ShowView();
            tool.win.Closed+=delegate{app.Shutdown();};
            return app.Run(tool.win);
        }catch(Exception e){
#if TEST
            if(test){File.WriteAllText("verify-error.txt",e.ToString());return 1;}
#endif
            MessageBox.Show("Could not open this image.\n"+e.GetBaseException().Message,"Still",MessageBoxButton.OK,MessageBoxImage.Information);
            return 1;
        }
    }
}
