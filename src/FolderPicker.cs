using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Modern Windows Explorer folder picker (IFileOpenDialog + FOS_PICKFOLDERS)
// with an editable address bar and folder path field.
internal static class FolderPicker {
    const uint FOS_NOCHANGEDIR=0x00000008;
    const uint FOS_PICKFOLDERS=0x00000020;
    const uint FOS_FORCEFILESYSTEM=0x00000040;
    const uint FOS_PATHMUSTEXIST=0x00000800;
    const uint SIGDN_FILESYSPATH=0x80058000;
    const int ERROR_CANCELLED=unchecked((int)0x800704C7);

    [ComImport,Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    class FileOpenDialogRCW {}

    [ComImport,Guid("42f85136-db7e-439c-85f1-e4075d135fc8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IFileDialog {
        [PreserveSig] int Show(IntPtr parent);
        void SetFileTypes(); void SetFileTypeIndex(); void GetFileTypeIndex();
        void Advise(); void Unadvise();
        void SetOptions(uint fos);
        void GetOptions(out uint fos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        void GetFolder(); void GetCurrentSelection();
        void SetFileName(); void GetFileName();
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);
        void SetFileNameLabel();
        void GetResult(out IShellItem ppsi);
    }

    [ComImport,Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(); void GetParent();
        void GetDisplayName(uint sigdnName,[MarshalAs(UnmanagedType.LPWStr)] out string name);
    }

    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=true)]
    static extern int SHCreateItemFromParsingName(string path,IntPtr pbc,ref Guid riid,out IShellItem item);

    public static string Show(IWin32Window owner,string title,string initial=null){
#if LINUX
        using(var d=new FolderBrowserDialog{Description=title,SelectedPath=initial??""})
            return d.ShowDialog(owner)==DialogResult.OK?d.SelectedPath:null;
    }
#else
        return WindowsShow(owner,title,initial);
    }
#endif
    static string WindowsShow(IWin32Window owner,string title,string initial){
        IFileDialog dlg=null;
        try{
            dlg=(IFileDialog)new FileOpenDialogRCW();
            uint opts;
            dlg.GetOptions(out opts);
            dlg.SetOptions(opts|FOS_PICKFOLDERS|FOS_FORCEFILESYSTEM|FOS_NOCHANGEDIR|FOS_PATHMUSTEXIST);
            if(!String.IsNullOrEmpty(title))dlg.SetTitle(title);
            if(!String.IsNullOrEmpty(initial)&&Directory.Exists(initial)){
                var iid=typeof(IShellItem).GUID;
                IShellItem start;
                if(SHCreateItemFromParsingName(initial,IntPtr.Zero,ref iid,out start)==0&&start!=null){
                    try{dlg.SetFolder(start);}finally{Marshal.ReleaseComObject(start);}
                }
            }
            int hr=dlg.Show(owner!=null?owner.Handle:IntPtr.Zero);
            if(hr==ERROR_CANCELLED)return null;
            if(hr!=0)Marshal.ThrowExceptionForHR(hr);
            IShellItem item;
            dlg.GetResult(out item);
            if(item==null)return null;
            try{
                string path;
                item.GetDisplayName(SIGDN_FILESYSPATH,out path);
                return path;
            }finally{Marshal.ReleaseComObject(item);}
        }catch(Exception){
            using(var fallback=new FolderBrowserDialog{Description=title??"Select folder",SelectedPath=initial??""})
                return fallback.ShowDialog(owner)==DialogResult.OK?fallback.SelectedPath:null;
        }finally{
            if(dlg!=null)Marshal.ReleaseComObject(dlg);
        }
    }
}
