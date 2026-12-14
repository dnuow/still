using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

internal static class ShellIcon {
    internal static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    internal static readonly string InstallDir=Path.Combine(Local,@"Programs\Still");
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern void SHChangeNotify(int change,uint flags,string path,IntPtr unused);
    static void Refresh(string file){
        if(File.Exists(file))SHChangeNotify(0x2000,0x1005,file,IntPtr.Zero);
    }
    internal static bool Publish(string file,Color colour,bool notify){
        if(!File.Exists(file))return false;
        // Compare the first icon before generating the high DPI sizes.
        var sample=StripeIcon.Draw(16,colour);
        using(var stream=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
            var reader=new BinaryReader(stream);
            if(stream.Length>166&&reader.ReadUInt16()==0&&reader.ReadUInt16()==1&&reader.ReadUInt16()==10){
                stream.Position=18;
                if(reader.ReadUInt32()==166){
                    stream.Position=166;
                    if(reader.ReadBytes(sample.Length).SequenceEqual(sample))return false;
                }
            }
        }
        string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{
            File.WriteAllBytes(tmp,StripeIcon.Render(colour,true));
            File.Replace(tmp,file,null);
        }finally{if(File.Exists(tmp))File.Delete(tmp);}
        if(notify){
            Refresh(file);
            Refresh(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"Still.lnk"));
            Refresh(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Still.lnk"));
            Refresh(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar\Still.lnk"));
        }
        return true;
    }
    internal static void WallpaperChanged(string hex){
        try{
            var config=Path.Combine(Local,@"Still\still.ini");
            if(File.Exists(config)&&File.ReadLines(config).Contains("sync=Off"))return;
            Publish(Path.Combine(InstallDir,"Still-stripes.ico"),Color.FromArgb(Convert.ToInt32(hex.Substring(1),16)),true);
        }catch(Exception){ /* A locked shortcut must not interrupt wallpaper sync. */ }
    }
}
