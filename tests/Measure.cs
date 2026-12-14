using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
class Measure {
    static object frame;
    static T Get<T>(string name){return (T)frame.GetType().GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(frame);}
    static object Call(string method,params object[] args){
        return frame.GetType().GetMethod(method,BindingFlags.NonPublic|BindingFlags.Instance).Invoke(frame,args);
    }
    [STAThread] static int Main(string[] args){
        try{
            var p=Process.GetCurrentProcess();
            var start=p.StartTime;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            var type=Assembly.LoadFrom("Still.exe").GetType("Frame",true);
            frame=Activator.CreateInstance(type,true);
            var w=Get<Window>("win");
            w.ShowInTaskbar=false;w.ShowActivated=false;w.Left=-16000;w.Top=-16000;
            w.WindowStartupLocation=WindowStartupLocation.Manual;
            Call("BeginHome");Call("OpenPaths",new string[]{args[0]},false);
            var stopwatch=Stopwatch.StartNew();int ready=-1;
            EventHandler render=(o,e)=>{
                if(ready==-1 && Get<Image>("print").Source!=null && Get<Image>("print").ActualHeight>0)
                    ready=(int)(DateTime.Now-start).TotalMilliseconds;
            };
            System.Windows.Media.CompositionTarget.Rendering+=render;
            var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(40)};
            timer.Tick+=delegate{
                if(ready<0&&stopwatch.ElapsedMilliseconds<5000)return;
                System.Windows.Media.CompositionTarget.Rendering-=render;
                timer.Stop();p.Refresh();var cpu=p.TotalProcessorTime;
                var idle=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1.5)};
                idle.Tick+=delegate{
                    idle.Stop();p.Refresh();
                    File.AppendAllText("measure.log",String.Format("first layout {0} ms, private {1:F1} MiB, working set {2:F1} MiB, CPU over 1.5s idle {3:F1} ms\n",ready,p.PrivateMemorySize64/1048576.0,p.WorkingSet64/1048576.0,(p.TotalProcessorTime-cpu).TotalMilliseconds));
                    w.Close();app.Shutdown();
                };idle.Start();
            };
            timer.Start();app.Run(w);return ready<0?1:0;
        }catch(Exception ex){File.AppendAllText("measure.log",ex.ToString());return 2;}
    }
}
