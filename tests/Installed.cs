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
    [STAThread] static int Main(string[] args){
        try{
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            type=Assembly.LoadFrom(args[0]).GetType("Still",true);
            bool ok=false;
            using(var w=(Form)Activator.CreateInstance(type,BindingFlags.Instance|BindingFlags.NonPublic,null,new object[]{args.Length==2?new[]{args[1]}:new string[0],true},null)){
                type.GetField("wallPath",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(w,Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"Microsoft\Windows\Themes\TranscodedWallpaper"));
                w.Shown+=async delegate{
                    try{
                        var p=Process.GetCurrentProcess();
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
