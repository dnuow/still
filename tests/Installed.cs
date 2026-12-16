using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
class Installed {
    static Type type;
    static object Read(Form f,string k){return type.GetField(k,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(f);}
    static void Call(Form w,string name,params object[] args){
        type.GetMethod(name,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,args);
    }
    static void Paint(Form w){
        using(var g=w.CreateGraphics())Call(w,"OnPaint",new PaintEventArgs(g,w.ClientRectangle));
    }
    static void Measure(Process p,Form w,string stage,long ms){
        p.Refresh();
        File.AppendAllText("installed.log",String.Format("{0}: {1} ms, WS {2}, private {3}, peak WS {4}, cached {5}\n",
            stage,ms,p.WorkingSet64,p.PrivateMemorySize64,p.PeakWorkingSet64,((System.Collections.IDictionary)Read(w,"thumbs")).Count));
    }
    static async Task Gallery(Form w,Process p){
        var t=Stopwatch.StartNew();
        while(((string[])Read(w,"filtered")).Length==0){
            if(t.ElapsedMilliseconds>10000)throw new Exception("No images to benchmark");
            await Task.Delay(10);
        }
        int n=((string[])Read(w,"filtered")).Length, seen=0,failed=0;
        var failures=new System.Collections.Generic.HashSet<string>();
        var cache=(System.Collections.IDictionary)Read(w,"thumbs");
        while(seen<n){
            if(seen!=0)Call(w,"ScrollSheet",(int)Read(w,"rows"));
            Paint(w);
            var paths=(System.Collections.Generic.HashSet<string>)Read(w,"painted");
            var wait=Stopwatch.StartNew();
            while(true){
                bool ready=true;foreach(string path in paths)if(!cache.Contains(path)){ready=false;break;}
                if(ready)break;
                if(wait.ElapsedMilliseconds>30000)throw new Exception("Thumbnail timeout");
                await Task.Delay(15);
                if(((System.Collections.Generic.HashSet<string>)Read(w,"queued")).Count==0)Paint(w);
            }
            Paint(w);
            int start=(int)Read(w,"rowOffset")*(int)Read(w,"cols");
            if(start>seen||start+paths.Count<=seen)throw new Exception("Incomplete scroll");
            var list=(string[])Read(w,"filtered");
            for(int i=seen;i<start+paths.Count;i++)if(cache[list[i]]==null){failed++;failures.Add(Path.GetExtension(list[i]));}
            if(seen==0){
                long ms=(long)(DateTime.Now-p.StartTime).TotalMilliseconds;
                await Task.Delay(1400);Measure(p,w,"First "+paths.Count+" of "+n,ms);
                t.Restart();
            }
            seen=start+paths.Count;
        }
        Measure(p,w,"Scroll, "+failed+" failed "+String.Join(",",failures),t.ElapsedMilliseconds);
        Call(w,"LeaveSheet");Paint(w);await Task.Delay(1000);Measure(p,w,"Back",0);
    }
    [STAThread] static int Main(string[] args){
        try{
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            type=Assembly.LoadFrom(args[0]).GetType("Still",true);
            bool ok=false;
            using(var w=(Form)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{args.Length==2?new[]{args[1]}:new string[0],true,null},null)){
                type.GetField("wallPath",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(w,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper"));
                string tiles=Environment.GetEnvironmentVariable("STILL_TEST_TILES");
                if(tiles!=null)((System.Collections.IDictionary)Read(w,"cfg"))["tiles"]=tiles;
                w.Shown+=async delegate{
                    try{
                        var p=Process.GetCurrentProcess();
                        if(args.Length==2&&Directory.Exists(args[1])){await Gallery(w,p);ok=true;return;}
                        for(int i=0;args.Length==2&&Read(w,"photo")==null&&i<300;i++)await Task.Delay(10);
                        if(args.Length==2&&Read(w,"photo")==null)throw new Exception("No image");
                        using(var g=w.CreateGraphics()){
                            type.GetMethod("OnPaint",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,new object[]{new PaintEventArgs(g,w.ClientRectangle)});
                        }
                        var ms=(int)(DateTime.Now-p.StartTime).TotalMilliseconds;
                        await Task.Delay(1400);p.Refresh();
                        var cpu=p.TotalProcessorTime;await Task.Delay(1500);p.Refresh();
                        File.AppendAllText("installed.log",String.Format("Layout {0} ms   Working set {1} B   Private {2} B   Idle CPU {3:F1} ms   Accent {4}\n",ms,p.WorkingSet64,p.PrivateMemorySize64,(p.TotalProcessorTime-cpu).TotalMilliseconds,Read(w,"tone")));
                        ok=true;
                    }catch(Exception ex){File.AppendAllText("installed.log",ex.ToString());}
                    finally{w.Close();}
                };Application.Run(w);
            }
            return ok?0:1;
        }catch(Exception ex){File.AppendAllText("installed.log",ex.ToString());return 1;}
    }
}
