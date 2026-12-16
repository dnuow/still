using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Forms;
using System.Threading.Tasks;

partial class Still {
    static void Log(string s){File.AppendAllText("log",s+Environment.NewLine);}
    static void Assert(bool pass,string reason){if(!pass)throw new Exception(reason);}
    static async Task Until(Func<bool> pass){
        var t=Stopwatch.StartNew();while(!pass()&&t.ElapsedMilliseconds<6000)await Task.Delay(15);
        Assert(pass(),"Timed out: "+pass.Method.Name);
    }
    static bool saveShots;
    readonly MemoryStorage shotStore=new MemoryStorage();
    void Shot(string name){
        using(var img=new Bitmap(W,H))using(var painter=Graphics.FromImage(img))using(var ms=new MemoryStream()){
            OnPaint(new PaintEventArgs(painter,ClientRectangle));
            img.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
            var raw=ms.ToArray();
            shotStore.WriteBytes(name+".png",raw);
            if(saveShots)File.WriteAllBytes(name+".png",raw);
        }
    }
    static void StorageChecks(){
        var mem=new MemoryStorage();
        Assert(mem.Count==0&&!mem.Exists("still.ini"),"Empty memory store");
        mem.WriteLines("still.ini",new[]{"sync=On","step=25"});
        Assert(mem.Exists("STILL.INI")&&mem.ReadLines("still.ini").SequenceEqual(new[]{"sync=On","step=25"}),"Memory lines");
        mem.WriteText("desktop.cache","123 456 #A2CBEE");
        Assert(mem.ReadText("desktop.cache")=="123 456 #A2CBEE","Memory text");
        var bin=new byte[]{1,2,3,4};
        mem.WriteBytes("blob.bin",bin);
        bin[0]=99;
        Assert(mem.ReadBytes("blob.bin")[0]==1,"Memory byte defensive copy");
        Assert(mem.List().Length==3,"Memory list");
        mem.Delete("blob.bin");
        Assert(!mem.Exists("blob.bin")&&mem.Count==2,"Memory delete");
        mem.Clear();
        Assert(mem.Count==0&&mem.ReadLines("still.ini").Length==0,"Memory clear");
    }
    Color WindowStripe(int size){
#if LINUX
        using(var b=Icon.ToBitmap())
#else
        var handle=SendMessage(Handle,0x7f,(IntPtr)size,IntPtr.Zero);
        Assert(handle!=IntPtr.Zero,"Window has no icon "+size);
        using(var b=Icon.FromHandle(handle).ToBitmap())
#endif
            return b.GetPixel((int)(b.Width*.265625),b.Height/2);
    }
    static void DecoderChecks(){
        string jpeg="progressive.jpg",webp="alpha.webp";
        File.WriteAllBytes(jpeg,Convert.FromBase64String("/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAgGBgcGBQgHBwcJCQgKDBQNDAsLDBkSEw8UHRofHh0aHBwgJC4nICIsIxwcKDcpLDAxNDQ0Hyc5PTgyPC4zNDL/2wBDAQkJCQwLDBgNDRgyIRwhMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjIyMjL/wgARCABbAKEDASIAAhEBAxEB/8QAFQABAQAAAAAAAAAAAAAAAAAAAAX/xAAWAQEBAQAAAAAAAAAAAAAAAAAABAb/2gAMAwEAAhADEAAAAYQ0EYAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAH/xAAUEAEAAAAAAAAAAAAAAAAAAABw/9oACAEBAAEFAnz/xAAUEQEAAAAAAAAAAAAAAAAAAABg/9oACAEDAQE/AQX/xAAUEQEAAAAAAAAAAAAAAAAAAABg/9oACAECAQE/AQX/xAAUEAEAAAAAAAAAAAAAAAAAAABw/9oACAEBAAY/Anz/xAAUEAEAAAAAAAAAAAAAAAAAAABw/9oACAEBAAE/IXz/2gAMAwEAAgADAAAAEPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPPP/8QAFBEBAAAAAAAAAAAAAAAAAAAAYP/aAAgBAwEBPxAF/8QAFBEBAAAAAAAAAAAAAAAAAAAAYP/aAAgBAgEBPxAF/8QAFBABAAAAAAAAAAAAAAAAAAAAcP/aAAgBAQABPxB8/9k="));
        File.WriteAllBytes(webp,Convert.FromBase64String("UklGRh4AAABXRUJQVlA4TBEAAAAvH8ADEAdQvMqUtoCBiOh/AAA="));
        using(var b=ProgressivePreview.TryRead(jpeg,161,91,new Size(16,9))){
            Assert(b!=null,"Progressive preview missing");
            Color c=b.GetPixel(8,4);
            Assert(Math.Abs(c.B-199)<6&&Math.Abs(c.R-33)<6,"Progressive colour");
        }
        Size actual;
        using(var stream=File.OpenRead(webp))
        using(var b=WebPicture.Load(stream,8,out actual)){
            Assert(actual==new Size(32,16)&&b.Size==new Size(8,4),"WebP scaling");
            Color c=b.GetPixel(3,2);
            Assert(c.A==128&&Math.Abs(c.B-180)<=3&&Math.Abs(c.G-120)<=3&&Math.Abs(c.R-50)<=3,"WebP alpha "+c);
        }
        using(var stream=File.OpenRead(webp))
        using(var b=WebPicture.Load(stream,0,out actual)){
            Color c=b.GetPixel(3,2);
            Assert(b.Size==actual&&c.A==128&&Math.Abs(c.B-180)<=2&&Math.Abs(c.G-120)<=2&&Math.Abs(c.R-50)<=2,"WebP full "+c);
        }
        File.WriteAllBytes(jpeg,new byte[]{255,216,255,196,0,9});
        Assert(ProgressivePreview.TryRead(jpeg,161,91,new Size(16,9))==null,"Truncated JPEG");
        // Misnamed WebP (saved as .jpg), QOI, and TGA native decoders.
        string fakeJpg="disguised.jpg";
        File.Copy(webp,fakeJpg,true);
        using(var b=WindowsImage.Load(fakeJpg,0,out actual))
            Assert(actual==new Size(32,16)&&b.GetPixel(3,2).A==128,"Misnamed WebP");
        string qoiPath="sample.qoi";
        byte[] qoi={
            (byte)'q',(byte)'o',(byte)'i',(byte)'f', 0,0,0,2, 0,0,0,2, 4,0,
            0xff, 0x20,0x80,0xe0,0xff, 0xc2,
            0,0,0,0,0,0,0,1
        };
        File.WriteAllBytes(qoiPath,qoi);
        using(var b=WindowsImage.Load(qoiPath,0,out actual)){
            Color c=b.GetPixel(1,1);
            Assert(actual==new Size(2,2)&&c.R==0x20&&c.G==0x80&&c.B==0xe0,"QOI decode");
        }
        string tgaPath="sample.tga";
        byte[] tga={
            0,0,2, 0,0,0,0,0, 0,0,0,0, 2,0, 2,0, 32,0x28,
            0x10,0x90,0xf0,0xff, 0x10,0x90,0xf0,0xff, 0x10,0x90,0xf0,0xff, 0x10,0x90,0xf0,0xff
        };
        File.WriteAllBytes(tgaPath,tga);
        using(var b=WindowsImage.Load(tgaPath,0,out actual)){
            Color c=b.GetPixel(0,0);
            Assert(actual==new Size(2,2)&&c.R==0xf0&&c.G==0x90&&c.B==0x10,"TGA decode");
        }
    }
    static void TestDownload(){
        using(var client=ReleaseClient()){
            string json=client.DownloadString(LatestUrl);
            foreach(bool zip in new[]{false,true}){
                var pkg=Package.Parse(json,zip);
                byte[] bytes=client.DownloadData(pkg.url);
                using(var stream=new MemoryStream(bytes)){
                    pkg.Verify(stream);
                    if(zip){
                        var root=Directory.CreateDirectory("portable-test").FullName;
                        var marker=Path.Combine(Directory.CreateDirectory(Path.Combine(root,"Data")).FullName,"still.ini");
                        File.WriteAllText(marker,"keep");
                        File.WriteAllText(Path.Combine(root,"Still.exe"),"previous");
                        var blocked=Path.Combine(root,"Still.ico");
                        using(var handle=new FileStream(blocked,FileMode.Create,FileAccess.Write,FileShare.None)){
                            bool rolledBack=false;
                            try{ReplacePortable(stream,root);}catch(IOException){rolledBack=true;}
                            Assert(rolledBack&&!File.Exists(Path.Combine(root,"libwebpdecoder.dll"))&&File.ReadAllText(Path.Combine(root,"Still.exe"))=="previous","Rollback");
                        }
                        stream.Position=0;
                        ReplacePortable(stream,root);
                        Assert(File.ReadAllText(marker)=="keep"&&new FileInfo(Path.Combine(root,"Still.exe")).Length>10000,"Portable upgrade");
                    }
                    bytes[0]^=1;stream.Position=0;
                    bool rejected=false;
                    try{pkg.Verify(stream);}catch(InvalidDataException){rejected=true;}
                    Assert(rejected,"Tampered file accepted");
                }
                Log("Verified "+pkg.name+" "+pkg.version+" and rejected modified bytes");
            }
        }
    }
    static int Check(string[] args){
        try{
            if(args.Contains("--check-download")){TestDownload();return 0;}
            saveShots=args.Contains("--shots");
            var cleanArgs=args.Where(a=>a!="--shots"&&a!="--stress").ToArray();
            StorageChecks();
            DecoderChecks();
            Directory.CreateDirectory("Set");
            string path=Path.GetFullPath(Path.Combine("Set","Field 1.png"));
            if(cleanArgs.Length>1)File.Copy(cleanArgs[1],path);
            else using(var img=new Bitmap(1280,960))using(var p=Graphics.FromImage(img)){
                p.Clear(Color.SteelBlue);p.FillEllipse(Brushes.Ivory,600,130,260,260);
                img.Save(path,System.Drawing.Imaging.ImageFormat.Png);
            }
            using(var app=new Still(new[]{cleanArgs.Length>1?cleanArgs[1]:path},true)){
                bool success=false;
                app.Shown+=async delegate{
                    try{await app.Verify(path);success=true;}
                    catch(Exception ex){Log(ex.ToString()+" "+app.notice);}
                    finally{app.Close();}
                };
                Application.Run(app);if(!success)return 1;
            }
            File.WriteAllText("OK","Passed");return 0;
        }catch(Exception e){Log(e.ToString());return 1;}
    }
    async Task Verify(string path){
        await Until(()=>!busy&&photo!=null);
        using(var painter=CreateGraphics())OnPaint(new PaintEventArgs(painter,ClientRectangle));
        var p=Process.GetCurrentProcess();
        Log("To first draw "+(DateTime.Now-p.StartTime).TotalMilliseconds.ToString("0")+" ms");
        await Task.Delay(450);p.Refresh();
        var cpu=p.TotalProcessorTime;
        await Task.Delay(1350);p.Refresh();
        Log("Working set "+p.WorkingSet64+" bytes. Private "+p.PrivateMemorySize64+" bytes. Idle CPU ms "+(p.TotalProcessorTime-cpu).TotalMilliseconds);
        Assert(photo.Width>1&&picture.Height>10,"Load");
        var savedSize=Size;
        var stripMode=cfg["strip"];cfg["strip"]="Off";
        gpuView=new GpuCanvas{OnRender=PaintGpu};
        Controls.Add(gpuView);
        ResizeFrame(true);
        Assert(!UseGpu,"Resize uses the buffered canvas");
        foreach(int height in new[]{710,687,804,601,722,540,672}){
            Size=new Size(1108,height);
            using(var frame=new Bitmap(W,H))using(var canvas=Graphics.FromImage(frame)){
                OnPaint(new PaintEventArgs(canvas,ClientRectangle));
                Assert(!gpuView.Visible&&screen.Top==top&&screen.Bottom==H-bottom,"Resize layout");
                Assert(hits.Any(h=>h.tip=="Close")&&hits.Any(h=>h.rect.Y>H-bottom),"Resize controls");
                Assert(frame.GetPixel(5,10).A==255&&frame.GetPixel(5,H-15).A==255,"Opaque bars");
            }
        }
        Size=savedSize;cfg["strip"]=stripMode;
        ResizeFrame(false);
        Assert(!liveResize,"Exit native size loop");
        gpuView.Dispose();gpuView=null;
        Log("Interactive resize OK");
        cfg["strip"]="Off";Shot("Photo");Options();Shot("Options");EndOptions(false);cfg["strip"]="Top";
        cfg["step"]="25";SaveConfig();cfg["step"]="20";ReadConfig();Assert(Number("step")==25,"Save settings");
        FullPixels();Assert(photo.Size==native,"Original dimensions");InspectTest();
        Editor(false);ratio=3;ResetCrop();widthText="960";bright=10;contrast=20;
        Shot("Editor");
        var slider=hits.First(h=>h.tip.StartsWith("Drag to adjust"));
        mouse=new Point(W-130,slider.rect.Y+6);slider.click();
        Assert(bright==0&&adjusting!=null,"Centre slider");
        DragValue(W);Assert(bright==100,"Clamp high");DragValue(0);Assert(bright==-100,"Clamp low");
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,0,0,0));Assert(adjusting==null,"Release slider");
        bright=10;
        hits.First(h=>h.tip.StartsWith("Hold to bypass")).click();
        Assert(beforeTone,"Before press");Shot("Before");OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,0,0,0));
        Assert(!beforeTone&&bright==10&&contrast==20,"Before release");
        Size=MinimumSize;Shot("CompactEdit");Options();tab=1;Shot("CompactOptions");
        Assert(hits.Any(h=>h.rect.Bottom<H-46&&h.rect.Top>H-110),"Settings bottom row");
        Assert(hits.Any(h=>h.tip=="Close"),"Close button active in settings");
        foreach(var line in labels){var a=line.Split('|');if(a.Length>1)Assert(SettingTip(a[0]).Length>0,"Missing tip "+a[0]);}
        EndOptions(false);Size=new Size(1170,744);
        Editor(true);Editor(false);Assert(widthText=="960"&&ratio==3,"Editor toggle");
        using(var result=Output()){
            Assert(result.Width==960&&result.Height==540,"Resize");Write(result,"result.png");
            bool rejected=false;try{Write(result,"result.png");}catch(IOException){rejected=true;}Assert(rejected,"Overwrite");
        }
        Editor(true);PushUndo();contain=true;wallFill=Rgb(0x537ac1);ResetCrop();Shot("FitColour");
        using(var fitOutput=Output()){
            var inner=Inside(edit,new Rectangle(Point.Empty,fitOutput.Size));
            if(inner.X>1||inner.Y>1)Assert(fitOutput.GetPixel(0,0).ToArgb()==wallFill.ToArgb(),"Wallpaper margins");
        }
        UndoEdit();Assert(!contain&&wallFill==ink,"Margin colour undo");
        wallTarget=1;Shot("Wallpaper");SaveCopy();Assert(notice=="Lock screen applied","Lock screen target");wallTarget=0;using(var wallOutput=Output())Assert(wallOutput.Size==DesktopSize,"Wallpaper dimensions");LeaveEdit(true);
        Compare();Rotate(false);Shot("Comparison");Assert(photo.Width==reference.Height,"Comparison");Compare();Rotate(true);
        using(var thumb=Raster(photo,140)){
            for(int i=2;i<=1000;i++)Write(thumb,Path.Combine("Set","Field "+i+".jpg"));
        }
        var clock=Stopwatch.StartNew();Scan(Path.GetDirectoryName(path),true);await Until(()=>filtered.Length==1000);
        Shot("Gallery");Log("Scan + layout "+clock.ElapsedMilliseconds+" ms");
        var track=hits.First(h=>h.tip=="Drag to scroll");
        mouse=new Point(track.rect.X+1,track.rect.Y+2);track.click();DragScroll(H);
        Assert(rowOffset==(filtered.Length+cols-1)/cols-rows,"Scroll to end");
        DragScroll(0);Assert(rowOffset==0,"Scroll to start");
        OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,0,0,0));
        Assert(scrollGrab<0,"Release scrollbar");
        Log("Slider, Before, compact settings and scrollbar OK");
        Assert(Path.GetFileName(filtered[1])=="Field 2.jpg","Natural sort");
        for(int i=0;i<50;i++){ScrollSheet(4);Refresh();}
        MoveSelection(999);Shot("End");await Until(()=>queued.Count==0);
        Assert(thumbs.Count<=visibleTiles+6,"Too many thumbnails");
        Log("Gallery cached "+thumbs.Count+" thumbnails, end "+rowOffset);
        TileClick(2,Keys.Control);TileClick(6,Keys.Shift);TileClick(4,Keys.Control);
        Assert(Picked().SequenceEqual(new[]{filtered[2],filtered[3],filtered[5],filtered[6]}),"Range and toggle");
        filter="999.";Filter();Assert(filtered.Length==1,"Find");
        KeyAction(new KeyEventArgs(Keys.Control|Keys.A));
        Assert(picks.Count==5,"Filtered select all");
        ClearPicks();filter="";Filter();
        TileClick(0,Keys.Control);TileClick(2,Keys.Shift);
        Size=MinimumSize;Shot("Marked");
        KeyAction(new KeyEventArgs(Keys.Control|Keys.S));Assert(exportPanel,"Export shortcut");Shot("Export");
        string dest=Directory.CreateDirectory("Copies").FullName;
        string existing=Path.Combine(dest,"Field 1.png");
        File.WriteAllText(existing,"protected");
        limitIndex=4;RunExport(dest);await Until(()=>batch==null);
        Assert(File.ReadAllText(existing)=="protected"&&Directory.GetFiles(dest).Length==4,"Safe batch export");
        using(var copy=new Bitmap(Path.Combine(dest,"Field 1 (2).png")))
            Assert(Math.Max(copy.Width,copy.Height)<=640,"Edge limit");
        using(var copy=new Bitmap(Path.Combine(dest,"Field 2.png")))
            Assert(Math.Max(copy.Width,copy.Height)==140,"No enlargement");
        ExportOne("alpha.webp",dest,0,true,95);
        using(var copy=new Bitmap(Path.Combine(dest,"alpha.jpg")))
            Assert(copy.GetPixel(5,5).R>140,"White JPEG matte");
        RunExport(dest);batch.Cancel();await Until(()=>batch==null);
        Assert(Directory.GetFiles(dest).Length==6&&notice.StartsWith("Stopped"),"Stop after current file");
        StarPicks();StarPicks();Assert(favourites.Count==3,"Batch favourites");
        favourites.Clear();Store("favourites",favourites);
        string[] chosen=Picked();OpenPicks();await Until(()=>!gallery&&!busy);
        Assert(names.SequenceEqual(chosen)&&picks.Count==0,"Selection playback");
        Size=new Size(1170,744);Scan(Path.GetDirectoryName(path),true);await Until(()=>filtered.Length==1000);
        Log("Selection, favourites, export, cancellation and playback OK");
        filter="";Filter();Request(filtered,100);await Until(()=>!gallery&&!busy);
        for(int i=0;i<106;i++)Next(1);
        await Until(()=>!busy);Assert(current==206,"Rapid navigation "+current);
        Favourite();Faves();Assert(filtered.Length==1,"Favourites");LeaveSheet();
        Assert(thumbs.Count==0&&filtered.Length==0&&sheet.Length==0,"Gallery storage after Back");
        ToggleStrip();ToggleStrip();Play();Assert(sliding,"Play");StopSlide();
        const string iconPath="Still-stripes.ico";
        var sage=StripeIcon.Render(Color.FromArgb(189,197,155),true);
        File.WriteAllBytes(iconPath,sage);
        using(var blue=new Bitmap(68,42)){
            using(var brush=Graphics.FromImage(blue))brush.Clear(Color.Blue);
            blue.Save("wall.png",System.Drawing.Imaging.ImageFormat.Png);File.Move("wall.png",wallPath);
        }
        await Until(()=>tone.ToLower()=="#a4a4d8");
        Assert(themedIcon!=null&&iconColour==accent.ToArgb(),"Window icon sync");
        var smallBlue=WindowStripe(0);var largeBlue=WindowStripe(1);
        Assert(smallBlue.B>smallBlue.R&&largeBlue.B>largeBlue.R,"Native blue icons");
        var blueIcon=File.ReadAllBytes(iconPath);
        Assert(!blueIcon.SequenceEqual(sage)&&blueIcon.SequenceEqual(StripeIcon.Render(accent,true)),"Shortcut colour");
        Assert(!ShellIcon.Publish(iconPath,accent,false),"Unchanged file rewritten");
        Options();cfg["sync"]="Off";
        using(var title=new Bitmap(W,32))
        using(var painter=Graphics.FromImage(title)){
            var previous=g;
            try{
                g=painter;
                foreach(string colour in new[]{"#780014","#BDC59B"}){
                    cfg["custom"]=colour;TitleBar();
                    Assert(title.GetPixel(16,15).ToArgb()==signal.ToArgb(),"Title stripes match card ink "+colour);
                }
            }finally{g=previous;}
        }
        cfg["custom"]="#fa793a";UpdateIcon();
        Assert(iconColour==accent.ToArgb()&&blueIcon.SequenceEqual(File.ReadAllBytes(iconPath)),"Preview scope");
        Assert(WindowStripe(0).R>smallBlue.R&&WindowStripe(1).R>largeBlue.R,"Native orange icons");
        EndOptions(false);
        Assert(iconColour==accent.ToArgb()&&blueIcon.SequenceEqual(File.ReadAllBytes(iconPath)),"Cancel icon");
        Options();cfg["sync"]="Off";cfg["custom"]="#fa793a";EndOptions(true);
        Assert(File.ReadAllBytes(iconPath).SequenceEqual(StripeIcon.Render(accent,true)),"Custom icon");
        Cycle("sync");await Until(()=>iconColour==Color.FromArgb(164,164,216).ToArgb());
        Log("Window and shortcut icons, colour preview, cancel and save OK");
        Log("Desktop sync OK");Size=MinimumSize;Shot("Small");
        string old=file;File.WriteAllText("invalid.png","invalid");Open(new[]{"invalid.png"});await Until(()=>!busy);
        Assert(file==old&&notice.StartsWith("Cannot"),"Invalid image recovery");
        Size=new Size(1170,744);photo.Dispose();photo=null;tone="#BDC59B";notice="";ReleaseStartBuffer();
        Assert(!DoubleBuffered,"Retained start buffer");Shot("Start");
        Sheet(new[]{path},"Test");Shot("One");await Until(()=>queued.Count==0);
        Assert(thumbs.Count==1&&DoubleBuffered,"Gallery initialisation "+thumbs.Count+" buffered "+DoubleBuffered);
        LeaveSheet();Assert(!DoubleBuffered&&thumbs.Count==0,"Back to empty");
        Log("Start and Back memory checks OK");
        KeyAction(new KeyEventArgs(Keys.F1));Shot("Guide");
        Assert(guide&&hits.Count==3,"Shortcut guide should block underlying controls");
        KeyAction(new KeyEventArgs(Keys.Escape));Assert(!guide&&!DoubleBuffered,"Guide did not release buffer");
        Recent();Shot("EmptyHistory");
        var action=hits.First(h=>h.rect.Width==144);action.click();
        Assert(settings&&tab==1,"History settings link");
        EndOptions(false);LeaveSheet();
        Sheet(new[]{path},"Example");filter="unmatched";Filter();Shot("NoResults");
        hits.First(h=>h.rect.Width==144).click();Assert(filtered.Length==1,"Clear filter");
        LeaveSheet();Log("Guide and empty gallery actions OK");
        LoadArt(path,true);await Until(()=>art!=null&&artSource==path);
        Shot("DitherStart");Assert(artFrame.Width==ArtInnerW&&artFrame.Height==ArtInnerH,"Fine dither size");
        using(var flat=new Bitmap(16,16,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
            using(var painter=Graphics.FromImage(flat))painter.Clear(Color.Gray);
            Halftone(flat);
            Assert(flat.GetPixel(0,0).R!=flat.GetPixel(1,0).R&&flat.GetPixel(0,0)==flat.GetPixel(8,0),"Screen pattern");
        }
        artPixel=2;RedrawArt();Shot("PixelStart");Assert(artFrame.Width==(ArtInnerW+1)/2&&artFrame.Height==(ArtInnerH+1)/2,"Pixel size");
        mouse=new Point(ArtBounds.X+100,ArtBounds.Y+80);StartDragArt();
        DragArt(new Point(mouse.X-70,mouse.Y-70));FinishArt(mouse);
        Assert(artX!=500||artY!=500||Placement().Size==new Size(ArtInnerW,ArtInnerH),"Framing");
        int savedX=artX,savedY=artY;
        artPixel=4;artFit=true;skyMode="blue";SaveArt();skyMode="sync";artPixel=1;artX=artY=0;artSource="";artFit=false;ReadArt();
        Assert(artX==savedX&&artY==savedY&&artPixel==4&&artSource==path&&artFit&&skyMode=="blue","Picture persistence");
        Shot("FitStart");LoadArt("-",true);Assert(art==null&&artSource=="-","Plain panel");
        LoadArt("",true);await Until(()=>art!=null&&artSource=="");
        Assert(art.GetPixel(0,0).B>200,"Wallpaper mode");
#if LINUX
        Assert(!File.Exists(DesktopPath())||Path.IsPathRooted(DesktopPath()),"Desktop wallpaper path");
#else
        string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        Assert(WindowsDefault(Path.Combine(win,@"Web\Wallpaper\Windows\img0.jpg"))&&!WindowsDefault(path),"Stock wallpaper detection");
#endif
        skyMode="sync";stockDesktop=true;LoadArt("",false);Shot("Stock");
        Assert(LogoOnly&&art==null&&ArtBounds.Width==ArtBounds.Height&&SkyColour==Rgb(0x82bfff),"Stock desktop square");
        LoadArt(path,true);await Until(()=>art!=null&&artSource==path);
        Assert(!LogoOnly,"Custom picture should override stock desktop");
        stockDesktop=false;artFit=false;RedrawArt();Shot("Cutouts");
        using(var ms=new MemoryStream(shotStore.ReadBytes("Cutouts.png")))
        using(var capture=new Bitmap(ms)){
            var panel=Rectangle.Inflate(ArtBounds,-1,-1);
            int inner=Mix(ink,signal,5).ToArgb();
            for(int i=0;i<3;i++){
                int x=panel.Right-42+12*i,y=panel.Bottom-22;
                Assert(capture.GetPixel(x,y).ToArgb()==inner,"Cutout did not expose backing");
                Assert(capture.GetPixel(x+6,y).ToArgb()!=inner,"Missing picture between stripes");
            }
        }
        Log("Default desktop, custom override and three cutouts OK");
        Sheet(new[]{path},"Test");Assert(art==null&&artFrame==null&&scenery==null,"Release artwork");
        var saved=new Backdrop{source="folder",folder=@"C:\x",path=@"C:\x\a.jpg",tintMode="custom",hue=0x123456,zoom=180,x=12,y=900,dim=60,blur=24,saturation=-40,tint=80,every=5,pixel=true,cell=4,effect=2,intensity=2,density=0,light=true,fade=false};
        var round=Backdrop.Parse(saved.Lines().ToArray());
        Assert(String.Join("\n",round.Lines())==String.Join("\n",saved.Lines()),"Background persistence");
        Assert(Backdrop.Parse(new[]{"zoom=999","dim=-5","source=evil"}).zoom==400&&Backdrop.Parse(new[]{"source=evil"}).source=="colour","Background limits");
        Assert(!new Backdrop().pixel,"Pixel filter is opt-in");
        string savedFile=file,savedFolder=folder;file="";folder="";
        Assert(CurrentFolder()==null,"Empty file path should not throw");
        file=savedFile;folder=savedFolder;
        Assert(Backdrop.Parse(new[]{"cell=99"}).cell==4,"Pixel size limit");
        foreach(Color c in new[]{Color.FromArgb(189,197,155),Color.FromArgb(130,191,255),Color.Black,Color.White}){
            int[] ramp=SkyRamp(c,true);
            var mid=Color.FromArgb(ramp[128]);
            Assert(mid.GetBrightness()>.52f&&ramp[0]==Color.Black.ToArgb()&&ramp[255]==Color.White.ToArgb(),"Sky lift and endpoints");
            if(c.GetSaturation()>0)Assert(Math.Abs(mid.GetHue()-c.GetHue())<2,"Hue drift");
        }
        EffectChecks();
        await GifTest();
        Assert(store is MemoryStorage,"Test should use in-memory storage");
        Assert(store.Exists("still.ini")&&store.Exists("start-picture.txt")&&store.Exists("desktop.cache"),"In-memory persistence");
        Assert(!File.Exists(Path.Combine(data,"still.ini"))&&!File.Exists(Path.Combine(data,"start-picture.txt"))&&!File.Exists(Path.Combine(data,"desktop.cache")),"No config files leaked to disk");
        Assert(shotStore.Count>=15,"In-memory screenshots captured");
        Log("In-memory storage layer OK ("+store.List().Length+" state keys, "+shotStore.Count+" frames)");
        Log("Pixel panel, framing, persistence, wallpaper and release OK");
        Assert(cfg["language"]=="English","Default language");
        string savedFont=cfg["font"];
        artReveal=1;
        foreach(string language in Choices("language")){
            cfg["language"]=language;Apply();
            using(var b=new Bitmap(W,H))using(var surface=Graphics.FromImage(b)){
                var slot=TagSlot(Rectangle.Inflate(ArtBounds,-1,-1),surface);
                float padding=slot.Width-surface.MeasureString(T("New image"),small).Width-25;
                Assert(padding>=4&&padding<5,"Card label spacing "+language);
                surface.SetClip(slot);OnPaint(new PaintEventArgs(surface,slot));
                if(saveShots)using(var part=b.Clone(slot,b.PixelFormat))part.Save("Tag-"+language+".png");
            }
        }
        artReveal=0;cfg["language"]="English";Apply();
        foreach(string locale in Choices("language").Skip(1)){
            Options();cfg["language"]=locale;Apply();
            Assert(T("Open image")!="Open image","Language preview");
            foreach(var pair in tips)Assert(T(pair.Value)!=pair.Value,"Missing help: "+pair.Key);
            EndOptions(false);Assert(T("Open image")=="Open image","Language cancel");
            Options();cfg["language"]=locale;EndOptions(true);ReadConfig();
            Assert(cfg["language"]==locale&&cfg["font"]==savedFont&&T("Save")!="Save","Language persistence");
            cfg["language"]="English";Apply();SaveConfig();
        }
        var originalLanguage=cfg["language"];
        foreach(string lang in Choices("language")){
            cfg["language"]=lang;
            using(var panel=new UpdatePanel(this){preview=true,StartPosition=FormStartPosition.Manual,Location=new Point(-16000,-16000)}){
                panel.Show();
                var pkg=new Package{version=new Version(product),size=2048000};
                ShowOffer(panel,pkg);
                Assert(panel.AcceptButton!=null&&pendingUpdate==null&&panel.Controls.OfType<Button>().Single(b=>b.Visible&&b.TabStop)==panel.AcceptButton,"Only Done when up to date");
                foreach(string state in new[]{"Current","Available","Ready","Error"}){
                    if(state=="Available"){pkg.version=new Version(99,0,0);ShowOffer(panel,pkg);}
                    if(state=="Ready"){pendingUpdate=pkg;ShowReady(panel);pendingUpdate=null;}
                    if(state=="Error")UpdateError(panel);
                    using(var bmp=new Bitmap(panel.Width,panel.Height)){
                        panel.DrawToBitmap(bmp,panel.ClientRectangle);
                        if(saveShots)bmp.Save("Updater-"+lang+"-"+state+".png",System.Drawing.Imaging.ImageFormat.Png);
                    }
                }
                panel.Close();
                Assert(panel.stopped&&!restartAfterUpdate,"Closing the panel cannot trigger restart");
            }
        }
        cfg["language"]=originalLanguage;
        Log("Language preview, help, cancel and persistence OK");
        if(Environment.GetCommandLineArgs().Contains("--stress"))await Stress();
    }
    async Task Stress(){
        foreach(var monitor in Screen.AllScreens)Log("Display "+PhysicalBounds(monitor));
        PickScope(0);SelectAction(Array.IndexOf(scopeActions,"Control+V"));CaptureShortcut();PickScope(0);
        using(var menu=ChoiceMenu()){
            foreach(var label in modes){
                var item=new ToolStripMenuItem(label);
                StyleChoice(item,label=="Viewer");menu.Items.Add(item);
            }
            FitChoices(menu,180);
            menu.Size=menu.GetPreferredSize(Size.Empty);
            menu.PerformLayout();menu.Items[1].Select();
            using(var bmp=new Bitmap(menu.Width,menu.Height)){
                menu.DrawToBitmap(bmp,new Rectangle(Point.Empty,bmp.Size));bmp.Save("dropdown.png");
            }
            Log("Menu "+menu.Size+" row "+menu.Items[1].Bounds);
            Assert(menu.Width>=180&&menu.Items[1].Width>=menu.Width-5,"Full width dropdown");
        }
        var originalSize=Size;var originalTab=tab;
        Size=MinimumSize;Options();
        for(tab=0;tab<6;tab++)Shot("Settings"+tab);
        using(var picker=new ColourPicker(this,Rgb(0xbdc59b)))picker.Exercise();
        tab=5;autoCheck=autoInstall=true;Shot("UpdateOptions");OpenSupport();Shot("Support");
        Assert(DiagnosticsText().Contains(Application.ProductVersion)&&!DiagnosticsText().Contains(home),"Support metadata");
        KeyAction(new KeyEventArgs(Keys.Escape));Assert(settings&&!about,"About returns to settings");
        LogCrash(Environment.CurrentDirectory,new IOException("PRIVATE_FILE_NAME.png"));
        string report=File.ReadAllText(Path.Combine("Diagnostics","crash.log"));
        Assert(report.Contains("IOException")&&!report.Contains("PRIVATE_FILE_NAME")&&!report.Contains(home),"Private crash log");
        Assert(204+ActionCount*26<H-123,"No shortcut paging overlap");
        tab=4;PickScope(1);Assert(scopeActions.Length==Actions("Gallery").Length,"Gallery shortcuts");
        SelectAction(scopeActions.Length-1);Assert(firstAction+ActionCount>=scopeActions.Length,"Last action visible");
        PickScope(0);var firstTool=order[0][0];bool wasVisible=ToolVisible(firstTool),wasSmart=smart;
        string prior=Assigned(scopeActions[0]);
        AssignShortcut("F9");MoveTool(0,1);SetTool(firstTool,!wasVisible);smart=!smart;
        Assert(order[0][1]==firstTool&&Assigned(scopeActions[0])=="F9","Settings preview");
        EndOptions(false);
        Assert(!autoInstall&&!autoCheck,"Cancel update preferences");
        Assert(order[0][0]==firstTool&&ToolVisible(firstTool)==wasVisible&&smart==wasSmart&&Assigned(scopeActions[0])==prior,"Cancel across tabs");
        Options();autoCheck=autoInstall=true;smart=!wasSmart;MoveTool(0,1);EndOptions(true);
        autoCheck=autoInstall=false;ReadWorkflow();
        Assert(autoInstall&&autoCheck,"Automatic updates saved");
        pendingUpdate=new Package();manualInstall=false;
        Options();autoInstall=autoCheck=false;EndOptions(true);
        Assert(pendingUpdate==null,"Opting out cancels background update");
        ReadWorkflow();Assert(smart!=wasSmart&&order[0][1]==firstTool,"Save preferences across tabs");
        Options();smart=wasSmart;MoveTool(1,-1);EndOptions(true);
        Size=originalSize;tab=originalTab;
        Assert(FitWindow(new Rectangle(-500,200,1000,740),new Rectangle(-1080,0,1080,800))==new Rectangle(-1000,60,1000,740),"Negative monitor restore");
        var rng=new Random(326);
        using(var b=new Bitmap(96,64)){
            for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++)b.SetPixel(x,y,Color.FromArgb(rng.Next(256),rng.Next(256),rng.Next(256)));
            Write(b,"aligned.jpg");
            Assert(SmartQuality(b,80)<=80,"Adaptive cap");
        }
        RotateJpeg("aligned.jpg","right.jpg",false);RotateJpeg("right.jpg","back.jpg",true);
        using(var a=new Bitmap("aligned.jpg"))using(var b=new Bitmap("back.jpg"))
            for(int y=0;y<a.Height;y++)for(int x=0;x<a.Width;x++)Assert(a.GetPixel(x,y)==b.GetPixel(x,y),"JPEG round trip");
        Log("JPEG rotation round trip exact");
        string oldMat=cfg["mat"];cfg["mat"]="#5273AB";
        var preset=ThemeLines();cfg["mat"]=oldMat;
        Assert(!preset.Any(x=>x.Contains("path=")||x.Contains("folder=")),"Preset path leak");
        string face=cfg["font"];cfg["font"]="Arial";ImportTheme(preset);Assert(cfg["font"]==face,"Theme restore");
        Assert(SurroundColour.ToArgb()==Rgb(0x5273ab).ToArgb(),"Custom surround preset");
        cfg["mat"]=oldMat;
        bindings["Viewer/F8"]="F";SaveWorkflow();bindings.Clear();ReadWorkflow();Assert(Mapped("Viewer","F8")=="F","Shortcut restore");bindings.Clear();
        foreach(var m in modes)foreach(var a in Actions(m))if(!gestures.Contains(a))Assert(Chord(ParseKey(a))==a,"Invalid key "+a);
        var damaged=new System.Collections.Generic.List<string>();
        foreach(var ext in new[]{".png",".gif",".jpg",".tif",".qoi",".webp",".bmp",".apng",".ico",".avif"}){
            string name="bad"+ext;damaged.Add(name);
            File.WriteAllBytes(name,new byte[]{1,2,3,4});
        }
        File.WriteAllBytes("short.jpg",File.ReadAllBytes("aligned.jpg").Take(48).ToArray());damaged.Add("short.jpg");
        foreach(var path in damaged){Request(new[]{path},0);await Until(()=>!busy);Assert(notice.StartsWith("Cannot open"),"Reject "+path);}
        string dir=Directory.CreateDirectory("Mass").FullName;
        var bytes=File.ReadAllBytes("aligned.jpg");
        await Task.Run(()=>{for(int i=0;i<10000;i++)File.WriteAllBytes(Path.Combine(dir,i+".jpg"),bytes);});
        var clock=Stopwatch.StartNew();Scan(dir,true);await Until(()=>filtered.Length==10000);
        Log("10,000 files indexed in "+clock.ElapsedMilliseconds+" ms");
        var files=filtered;
        for(int i=0;i<80;i++){MoveSelection(rng.Next(files.Length));Refresh();}
        MoveSelection(9999);Shot("Stress");await Until(()=>queued.Count==0);
        Assert(thumbs.Count<=visibleTiles&&thumbs.ContainsKey(files[9999]),"Stale viewport");
        for(int i=0;i<2000;i++)Request(files,i);
        await Until(()=>!busy);Assert(file==files[1999],"Latest request wins");
        StartPipeServer();await Task.Delay(120);
        clock.Restart();
        Assert(await Task.Run(()=>TryForwardInstance(new[]{files[2050]})),"Single window file forwarding");
        await Until(()=>!busy&&file==files[2050]);
        Assert(file==files[2050]&&names==files,"Warm open");
        Log("11 damaged files, 80 jumps, 2000 opens OK. Warm open "+clock.ElapsedMilliseconds+" ms (15 ms polling)");
        bindings["Viewer/F8"]="G";
        string strip=cfg["strip"];
        OnKeyDown(new KeyEventArgs(Keys.F8));Assert(cfg["strip"]!=strip,"Mapped shortcut");
        OnKeyDown(new KeyEventArgs(Keys.F8));bindings.Clear();
        LeavePhoto();if(gallery)LeaveSheet();
    }

    void EffectChecks(){
        var old=Backdrop.Parse(new[]{"pixel=on","cell=3"});
        Assert(old.pixel&&old.cell==3&&old.effect==1&&!old.fade,"Migrate previous filter");
        Assert(Backdrop.Parse(new[]{"effect=99","density=-2"}).effect==4,"Effect limits");
        for(int mode=1;mode<=4;mode++){
            var o=new Backdrop{pixel=true,effect=mode,fade=false};
            using(var img=new Bitmap(127,91,System.Drawing.Imaging.PixelFormat.Format32bppPArgb)){
                using(var p=Graphics.FromImage(img))p.Clear(Color.FromArgb(123,143,119));
                var rect=new Rectangle(-24,-13,211,140);
                WallpaperFx.Apply(img,o,rect,96);
                var colors=new System.Collections.Generic.HashSet<int>();
                for(int y=0;y<32;y++)for(int x=0;x<32;x++)colors.Add(img.GetPixel(x,y).ToArgb());
                Assert(colors.Count>1,"Missing texture "+mode);
                o.fade=true;o.light=true;o.intensity=2;
                WallpaperFx.Apply(img,o,rect,192);
                Assert(img.GetPixel(20,90).R>=245,"Fade to paper "+mode);
            }
        }
        Log("Dither, ASCII, halftone, scanlines and migration OK");
    }
    async Task GifTest(){
        // Minimal valid 2-frame 2x2 GIF89a (frame 0 = red, frame 1 = blue, 60ms delay each).
        byte[] anim={
            0x47,0x49,0x46,0x38,0x39,0x61, 0x02,0x00,0x02,0x00, 0x91,0x00,0x00,
            0xFF,0x00,0x00, 0x00,0x00,0xFF, 0x00,0x00,0x00, 0x00,0x00,0x00,
            0x21,0xFF,0x0B, 0x4E,0x45,0x54,0x53,0x43,0x41,0x50,0x45,0x32,0x2E,0x30, 0x03,0x01,0x00,0x00,0x00,
            0x21,0xF9,0x04,0x04,0x06,0x00,0x00,0x00,
            0x2C,0x00,0x00,0x00,0x00,0x02,0x00,0x02,0x00,0x00, 0x02,0x02,0x84,0x51,0x00,
            0x21,0xF9,0x04,0x04,0x06,0x00,0x00,0x00,
            0x2C,0x00,0x00,0x00,0x00,0x02,0x00,0x02,0x00,0x00, 0x02,0x02,0x8C,0x53,0x00,
            0x3B
        };
        string gp=Path.Combine(data,"anim.gif");
        File.WriteAllBytes(gp,anim);
        using(var pl=GifPlayer.TryOpen(gp)){
            Assert(pl!=null&&pl.Count==2&&pl.Repeats==-1&&pl.Delay==60,"GIF open");
            using(var f0=pl.Render()){
                pl.Index=1;
                using(var f1=pl.Render())Assert(f0.GetPixel(0,0).R>200&&f1.GetPixel(0,0).B>200,"GIF frames");
            }
        }
        int ext=Array.IndexOf(anim,(byte)0x21);
        int last=Array.LastIndexOf(anim,(byte)0xf9);
        anim[ext+16]=1;anim[last+3]=13;
        File.WriteAllBytes(gp,anim);
        Request(new[]{gp},0);
        await Until(()=>!busy);
        Assert(gif!=null&&gif.Repeats==1&&gif.Index==0,"Finite GIF");
        Size=MinimumSize;
        Shot("GifControls");
        var frame=photo;
        gifTimer.Start();
        await Until(()=>gifEnded);
        Assert(gif.Index==1&&gifPaused&&gif.Delay==130&&gifRepeats==1&&!gifTimer.Enabled,"Repeat and stop");
        Assert(photo==frame&&photo.GetPixel(0,0).B>200,"Reuse GIF surface");
        ToggleGif();
        Assert(!gifPaused&&gif.Index==0&&photo.GetPixel(0,0).R>200,"Replay");
        JogGif(-1);Assert(gifPaused&&gif.Index==1,"Manual step");
        File.WriteAllBytes(gp,anim.Take(ext).Concat(anim.Skip(ext+19)).ToArray());
        using(var once=GifPlayer.TryOpen(gp))Assert(once!=null&&once.Repeats==0,"Play once without extension");
        ShowPhoto(new Bitmap(8,8),"still.png",new[]{"still.png"},0,true);
        Assert(gif==null&&!gifTimer.Enabled,"Release on navigation");
        Log("GIF timer, variable delays, loops, replay, stepping and release OK");
        // Still 2.0 checks: editor undo/redo, redact, histogram, frameless, clean copy.
        using(var sample=new Bitmap(240,160)){
            using(var p=Graphics.FromImage(sample)){p.Clear(Color.FromArgb(40,80,140));p.FillRectangle(Brushes.White,60,40,80,80);}
            string sp=Path.Combine(data,"v2.png");
            Write(sample,sp);
            Request(new[]{sp},0);await Until(()=>!busy);
            Size=new Size(1040,700);
            ToggleFrameless();Assert(frameless&&top==0&&bottom==0,"Frameless mode");Shot("Frameless");
            ToggleFrameless();Assert(!frameless&&top>0,"Exit frameless");
            SaveCleanCopy(".jpg",true);
            Assert(File.Exists(Path.Combine(data,"v2 - clean.jpg")),"Clean copy convert");
            Editor(false);
            marks.Add(new EditMark{kind=EditTool.Redact,rect=new Rectangle(72,48,16,16)});
            marks.Add(new EditMark{kind=EditTool.Pixelate,rect=new Rectangle(30,24,96,80)});
            using(var mosaic=Output()){
                var mixed=mosaic.GetPixel(58,70);
                Assert(mixed.R>45&&mixed.R<250&&mixed==mosaic.GetPixel(62,70),"Pixelate blends across boundary "+mixed);
                Assert(mosaic.GetPixel(80,55).ToArgb()==Color.Black.ToArgb(),"Redact stays opaque under Pixelate");
            }
            marks.Clear();
            PushUndo();bright=20;temp=35;
            marks.Add(new EditMark{kind=EditTool.Redact,rect=new Rectangle(60,40,80,80)});
            marks.Add(new EditMark{kind=EditTool.Arrow,color=EditorFx.InkColors[0],start=new Point(20,20),end=new Point(90,90)});
            marks.Add(new EditMark{kind=EditTool.Box,color=EditorFx.InkColors[1],rect=new Rectangle(140,30,60,50)});
            marks.Add(new EditMark{kind=EditTool.Draw,color=EditorFx.InkColors[2],points=new[]{new Point(15,130),new Point(60,120),new Point(110,145)}});
            Shot("Editor2");
            Assert(histL!=null&&histMax>0,"Editor histogram");
            editTab=1;ApplyLook(1);straighten=4;Shot("EditorFX");
            using(var outImg=Output())Assert(outImg.Size==new Size(240,160),"Edited FX + markup output");
            QuickSaveEdit();Assert(File.Exists(Path.Combine(data,"v2 - edit.png")),"Quick save edit");
            UndoEdit();Assert(bright==20&&marks.Count==4,"Editor undo look");
            UndoEdit();Assert(bright==0&&temp==0&&marks.Count==0,"Editor undo marks");
            RedoEdit();Assert(bright==20&&temp==35&&marks.Count==4,"Editor redo");
            Flip(false);Rotate(false);
            Assert(marks.Count==4&&marks[0].rect==new Rectangle(40,100,80,80),"Rotate redaction");
            Assert(marks[3].points[0]==new Point(30,225),"Transform stroke");
            int corner=edit.GetPixel(100,160).ToArgb();
            UndoEdit();UndoEdit();
            Assert(marks[3].points[0]==new Point(15,130),"Undo stroke");
            RedoEdit();RedoEdit();
            Assert(edit.GetPixel(100,160).ToArgb()==corner&&marks.Count==4,"Mixed orientation redo");
            using(var result=Output())Assert(result.GetPixel(80,140).ToArgb()==Color.Black.ToArgb(),"Opaque redaction");
            LeaveEdit(true);
            cfg["sharp"]="On";Zoom(10/scale,Center);Shot("PixelGrid");Fit();cfg["sharp"]="Off";
            SaveWindowBounds();Assert(store.Exists("window.txt"),"Window bounds persist");
#if LINUX
            Shot("SoftwareCanvas");
            Assert(!UseGpu&&picture.Width>0,"Linux software canvas");
#else
            using(var gpu=new GpuCanvas{Bounds=new Rectangle(0,0,240,160),Visible=true}){
                Controls.Add(gpu);
                Assert(gpu.RenderPhoto(sample,1,new Rectangle(0,0,240,160),new Rectangle(0,0,240,160),Color.Black,null,35,false),"Direct2D first frame");
                Assert(gpu.RenderPhoto(sample,2,new Rectangle(10,10,220,140),new Rectangle(0,0,240,160),Color.Black,sample,35,true),"Direct2D in-place update + glow");
                Controls.Remove(gpu);
            }
#endif
            string motion=Path.Combine(data,"motion.png");
            File.WriteAllBytes(motion,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAADwAAAAoCAIAAAAt2Q6oAAAACGFjVEwAAAACAAAAAPONk3AAAAAaZmNUTAAAAAAAAAA8AAAAKAAAAAAAAAAAAMgD6AAA+vPligAAAFhJREFUeJzVzkERADAIwLCu/j0zD3y4RkHe0CNBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEuR1YOMDtCEBT6b0xuoAAAAaZmNUTAAAAAEAAAA8AAAAKAAAAAAAAAAAAMgD6AAAYYAPXgAAAFxmZEFUAAAAAnic1c5BEQAwCMCwrv49Mw98uEZBHgw1EiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBEiRBXgc2PrIjAU80YaNiAAAAAElFTkSuQmCC"));
            Assert(GifPlayer.AnimatedPng(motion)&&!GifPlayer.AnimatedPng(sp),"PNG animation detection");
            var pair=new[]{sp,motion};
            Sheet(pair,"Review");Request(pair,0);await Until(()=>!busy);
            test=false;
            try{PrefetchNext();}finally{test=true;}
            await Task.Delay(150);
            Next(1);await Until(()=>!busy);
            Assert(gif!=null&&gif.Count==2,"APNG after navigation");
            ForgetPaths(new[]{sp});LeavePhoto();
            Assert(gallery&&sheet.Length==1&&sheet[0]==motion,"Return after move");
            LeaveSheet();
            Log("APNG navigation, moved files, redaction and mixed transforms OK");
            Log("Canvas, editor, histogram, temperature, undo/redo, redact, frameless and grid OK");
        }
    }
    void InspectTest(){
        inspect=true;mouse=Center;Shot("Inspect");Assert(Pixel(Center).StartsWith("#"),"Pixel");inspect=false;
        Zoom(2,Center);Arrange();Assert(!fit,"Zoom");Fit();
    }
}
