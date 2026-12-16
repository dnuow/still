using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

// Build as a separate TEST entry point with src/*.cs in a fresh run directory.
partial class Still {
    static void Assert(bool ok,string reason){if(!ok)throw new Exception(reason);}
    static int Check(string[] args){
        bool ok=false;
        using(var app=new Still(new string[0],true)){
            app.Shown+=async delegate{
                try{await app.Regression();ok=true;}
                catch(Exception e){File.WriteAllText("failure.txt",e.ToString());}
                finally{app.Close();}
            };
            Application.Run(app);
        }
        return ok?0:1;
    }
    async Task Settle(){
        for(int i=0;i<500&&busy;i++)await Task.Delay(10);
        Assert(!busy,"Open timed out");
    }
    async Task Regression(){
        string a=Path.GetFullPath("test-a.png"),b=Path.GetFullPath("test-b.png");
        using(var image=new Bitmap(240,160)){
            using(var painter=Graphics.FromImage(image)){
                painter.Clear(Color.Black);painter.FillRectangle(Brushes.White,66,60,6,6);
            }
            image.Save(a,System.Drawing.Imaging.ImageFormat.Png);
            using(var small=new Bitmap(20,20))small.Save(b,System.Drawing.Imaging.ImageFormat.Png);
        }
        // One pixel of growth must not double the scale of the cached sky.
        back.source="sky";back.pixel=false;back.blur=0;
        DropScenery();
        scenery=new Bitmap(800,460);
        using(var brush=Graphics.FromImage(scenery)){
            brush.Clear(Color.Red);
            brush.FillRectangle(Brushes.Blue,400,0,400,460);
        }
        sceneryKey="old size";
        ResizeFrame(true);
        using(var canvas=new Bitmap(930,630))using(var painter=Graphics.FromImage(canvas)){
            g=painter;
            foreach(var bounds in new[]{new Rectangle(0,32,801,460),new Rectangle(0,32,930,590),new Rectangle(0,32,640,400)}){
                painter.Clear(Color.Black);
                PaintScenery(bounds);
                Assert(canvas.GetPixel(bounds.Width/4,120).R>200&&canvas.GetPixel(bounds.Width*3/4,120).B>200,"Background jumped on resize");
                Assert(canvas.GetPixel(bounds.Width-4,bounds.Bottom-4).B>200,"Unpainted edge");
                Assert(backLoading==null,"Resize started a redundant decode");
            }
            g=null;
        }
        ResizeFrame(false);DropScenery();back=new Backdrop();
        LoadArt(a,true);
        for(int i=0;i<200&&art==null;i++)await Task.Delay(10);
        Assert(art!=null,"Card load");
        var anchor=new Point(ArtBounds.Left+51,ArtBounds.Top+51);
        var wheel=new MouseEventArgs(MouseButtons.None,0,anchor.X,anchor.Y,120);
        Wheel(wheel,false);Assert(artZoom==100,"Plain scroll");
        Wheel(wheel,true);
        Assert(artZoom==110&&Math.Abs(Placement().X+5)<=1,"Card zoom anchor");
        artZoom=100;ReadArt();Assert(artZoom==110,"Saved zoom");
        artFit=true;Wheel(wheel,true);Assert(artZoom==120,"Zoom in Fit");
        Size=MinimumSize;tab=2;Options();
        cfg["ditherfade"]="On";cfg["fadeheight"]="60";cfg["fadestrength"]="75";Apply();
        using(var shot=new Bitmap(W,H))using(var painter=Graphics.FromImage(shot)){
            RenderStill(painter);shot.Save("Fade.png",System.Drawing.Imaging.ImageFormat.Png);
        }
        var theme=ThemeLines();EndOptions(false);
        Assert(cfg["fadeheight"]=="100","Cancel fade");
        ImportTheme(theme);
        Assert(CardFxConfig().fadeHeight==60&&CardFxConfig().fadeStrength==75,"Preset fade");
        var pair=new[]{b,a};
        Request(pair,1);await Settle();
        Editor(false);straighten=15;crop=new Rectangle(30,20,100,100);
        var mask=new Rectangle(51,31,17,17);
        using(var unmasked=Output())Assert(unmasked.GetPixel(29,19).R>180,"Missing marker");
        marks.Add(new EditMark{kind=EditTool.Redact,rect=mask});
        foreach(string size in new[]{"","50","175"}){
            widthText=size;
            using(var result=Output())
                for(int y=0;y<result.Height;y++)for(int x=0;x<result.Width;x++)
                    Assert(result.GetPixel(x,y).R<15,"Marker escaped the redaction");
        }
        widthText="";Size=MinimumSize;editTool=EditTool.Draw;
        foreach(string lang in Choices("language")){
            cfg["language"]=lang;Apply();
            using(var screenShot=new Bitmap(W,H))using(var painter=Graphics.FromImage(screenShot)){
                RenderStill(painter);screenShot.Save(lang+".png",System.Drawing.Imaging.ImageFormat.Png);
            }
        }
        Rotate(false);LeaveEdit(true);
        Assert(photo.Size==new Size(240,160),"Editor changed viewer pixels");
        Sheet(pair,"test");filter="test-";reverse=true;Filter();Mark(1,false);
        Request(filtered,1);await Settle();LeavePhoto();
        Assert(gallery&&selectedIndex==1&&filter=="test-"&&reverse&&picks.Contains(b),"Gallery return");
        sortBy=2;reverse=false;Filter();
        for(int i=0;i<100&&sorted==null;i++)await Task.Delay(10);
        picks.UnionWith(pair);
        Assert(filtered[0]==a&&Picked().SequenceEqual(filtered),"Selection order");
        ComparePicks();LeaveSheet();await Settle();
        Assert(reference==null&&photo==null,"Late comparison");
        recent.Add(a);Options();clearRecentPending=true;EndOptions(false);
        Assert(recent.Contains(a),"Cancel history");
        Options();clearRecentPending=true;EndOptions(true);Assert(recent.Count==0,"Save history");
        bindings["Editor/D7"]="-";bindings["Editor/F8"]="D7";
        Assert(GuideKeys("Editor","D7")=="F8","Guide mapping");
#if LINUX
        Sheet(new[]{"A.png","a.png"},"test");picks.Add("a.png");
        Assert(Picked().Single()=="a.png","Case-sensitive selection");
#endif
    }
}
