using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Still {
    const string ProjectUrl="https://github.com/dnuow/still";
    static readonly string BuildId=typeof(Still).Module.ModuleVersionId.ToString("N").Substring(0,10);
    static readonly object logLock=new object();
    static readonly bool portable=File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"portable.txt"));
    static readonly string product=Application.ProductVersion;
    bool about,diagnosticsCopied;
    string[] supportInfo;

    // Never serialize exception messages, file names, arguments or foreign stack frames.
    static string CrashSummary(Exception error){
        string kind=error==null?"Unknown":error.GetType().Assembly==typeof(Exception).Assembly?error.GetType().Name:"ApplicationError";
        string site="";
        if(error!=null){
            foreach(var frame in new StackTrace(error,false).GetFrames()??new StackFrame[0]){
                var method=frame.GetMethod();
                if(method==null||method.Module!=typeof(Still).Module)continue;
                site=" "+method.Name+"+"+frame.GetILOffset().ToString(CultureInfo.InvariantCulture);
                break;
            }
        }
        return DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ",CultureInfo.InvariantCulture)+" Still "+product+" "+BuildId+" "+kind+site;
    }
    static void LogCrash(string root,Exception error){
        try{
            lock(logLock){
                string dir=Path.Combine(root,"Diagnostics");
                Directory.CreateDirectory(dir);
                string path=Path.Combine(dir,"crash.log");
                var info=new FileInfo(path);
                if(info.Exists&&info.Length>32768)File.WriteAllText(path,"");
                File.AppendAllText(path,CrashSummary(error)+Environment.NewLine);
            }
        }catch(Exception){/* Crash reporting must never trigger a second failure. */}
    }
    static string WindowsBuild(){
        try{
            int build;
            string value=Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion","CurrentBuildNumber",null) as string;
            if(Int32.TryParse(value,out build))return build.ToString(CultureInfo.InvariantCulture);
        }catch(Exception){}
        return "—";
    }
    void OpenSupport(){
        about=true;diagnosticsCopied=false;
        supportInfo=new[]{
            "Still "+product+"  /  "+BuildId,
            portable?"Portable":"Standard",
            WindowsBuild()+"  /  x64",
            Environment.Version.ToString(),
            cfg["language"],
            cfg["gpu"],
            scaled?"On":"Off",
            File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"libwebpdecoder.dll"))?"Present":"Missing"
        };
#if LINUX
        supportInfo[2]=Environment.OSVersion.Version+" / x64";
        supportInfo[5]="Software";
        supportInfo[6]="System";
        supportInfo[7]="libwebp.so.7";
        reportFields[2]="Linux";reportFields[7]="WebP";
#endif
        Invalidate();
    }
    static readonly string[] reportFields={"Build","Mode","Windows build","CLR","Language","GPU setting","DPI scaling setting","WebP DLL"};
    string DiagnosticsText(){
        return String.Join(Environment.NewLine,reportFields.Select((key,i)=>key+" = "+supportInfo[i]));
    }
    void DrawSupport(int x){
        int y=83;
        Button(new Rectangle(x,y,100,27),"Back",()=>{about=false;Invalidate();},false,"","prev");
        Label(Local("About Still","Sobre o Still","Still について"),new Rectangle(x+110,y,212,27),signal,heading,2);
        y+=39;
        string[] titles={Local("Build","Versão","ビルド"),Local("Mode","Modo","モード"),"Windows","CLR",T("Language"),"GPU",Local("DPI scaling","Escala DPI","DPI倍率"),"WebP DLL"};
#if LINUX
        titles[2]="Linux";titles[3]="Mono";titles[5]="Renderer";titles[7]="WebP";
#endif
        int step=Math.Min(34,(H-302)/8);
        for(int i=0;i<titles.Length;i++,y+=step){
            if(i%2==0)Box(new Rectangle(x,y,322,step),dark);
            Label(titles[i],new Rectangle(x+7,y,101,step),muted);
            Label(supportInfo[i],new Rectangle(x+109,y,206,step),light,font,2,true);
        }
        y+=10;
        Button(new Rectangle(x,y,159,27),diagnosticsCopied?Local("Copied","Copiado","コピー済み"):Local("Copy diagnostics","Copiar diagnóstico","診断情報をコピー"),()=>{
            try{Clipboard.SetText(DiagnosticsText());diagnosticsCopied=true;}
            catch(System.Runtime.InteropServices.ExternalException){MessageBox.Show(this,Local("Clipboard busy. Try again.","Área de transferência ocupada.","クリップボードを使用できません。"));}
            Invalidate();
        });
        Button(new Rectangle(x+163,y,159,27),Local("Report bug","Relatar erro","不具合を報告"),()=>Process.Start(ProjectUrl+"/issues/new?template=bug_report.yml"));
        y+=34;
        Button(new Rectangle(x,y,159,27),Local("Troubleshooting","Solução de problemas","トラブル対処"),()=>Process.Start(ProjectUrl+"/blob/main/SUPPORT.md"));
        Button(new Rectangle(x+163,y,159,27),Local("Local logs","Registros locais","ログを開く"),()=>{
            var dir=Directory.CreateDirectory(Path.Combine(data,"Diagnostics"));Process.Start(dir.FullName);
        });
        Label(Local("Reports open on GitHub. Nothing is attached.","O GitHub abre sem anexos automáticos.","GitHub を開きます。自動添付はありません。"),new Rectangle(x,y+35,322,23),muted,small,1);
        Label("MIT   /   dnuow   /   2026",new Rectangle(x,H-40,322,28),muted,mono,1,true);
    }
}
