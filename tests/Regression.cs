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
