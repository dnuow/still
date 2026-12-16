using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Windows.Forms;

partial class Still {
    sealed class FolderPicker:WorkflowDialog {
        readonly Still app;
        readonly TextBox address,search;
        readonly ListBox places,folders;
        readonly Label status,count;
        readonly MetalKey back,up,choose,createFolder;
        readonly List<string> paths=new List<string>();
        readonly Stack<string> history=new Stack<string>();
        List<string> entries=new List<string>();
        string current,result;
        int generation;
        bool loading;

        public static string Show(Still owner,string title,string initial){
            using(var picker=new FolderPicker(owner,title)){
                picker.Shown+=delegate{picker.Start(initial);};
                return picker.ShowDialog(owner)==DialogResult.OK?picker.result:null;
            }
        }
        public FolderPicker(Still owner,string title):base(owner,title,708,470){
            app=owner;
            back=KeyAt(14,45,58,app.Local("Back","Voltar","戻る"),Back);
            up=KeyAt(76,45,48,app.Local("Up","Acima","上へ"),Up);
            address=Field(130,46,505,app.Local("Folder path","Caminho","パス"));
            KeyAt(641,45,53,app.Local("Go","Ir","移動"),Go);
            Caption(16,84,147,app.Local("PLACES","LOCAIS","場所"));
            count=Caption(182,84,123,"");
            Caption(310,84,88,app.Local("Filter","Filtrar","絞り込み"));
            search=Field(400,84,294,app.Local("Filter folders","Filtrar pastas","フォルダーを絞り込む"));
            places=ListAt(14,156);
            folders=ListAt(178,516);
            places.AccessibleName=app.Local("Places","Locais","場所");
            folders.AccessibleName=app.Local("Folders","Pastas","フォルダー");
            status=Caption(16,383,675,"");
            KeyAt(14,426,112,app.Local("System…","Sistema…","システム…"),SystemPicker);
            createFolder=KeyAt(132,426,120,app.Local("New folder","Nova pasta","新規フォルダー"),NewFolder);
            KeyAt(425,426,105,app.T("Cancel"),Close);
            choose=KeyAt(536,426,158,app.Local("Select folder","Escolher pasta","フォルダーを選択"),Choose);
            choose.primary=true;
            search.TextChanged+=delegate{if(!loading)FilterList();};
            folders.SelectedIndexChanged+=delegate{
                if(loading)return;
                if(folders.SelectedIndex>=0&&current!=null&&address.Text!=current)address.Text=current;
                UpdateTarget();
            };
            folders.MouseDoubleClick+=delegate(object sender,MouseEventArgs e){
                if(e.Button==MouseButtons.Left&&folders.IndexFromPoint(e.Location)>=0)EnterFolder();
            };
            places.MouseClick+=delegate(object sender,MouseEventArgs e){
                if(e.Button==MouseButtons.Left&&places.IndexFromPoint(e.Location)>=0)VisitPlace();
            };
            address.TextChanged+=delegate{if(!loading)UpdateTarget();};
            string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            Place(app.Local("Home","Início","ホーム"),home);
            Place(app.Local("Pictures","Imagens","ピクチャ"),Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
            Place(app.Local("Desktop","Área de trabalho","デスクトップ"),Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
            Place(app.Local("Documents","Documentos","ドキュメント"),Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
            if(home.Length>0&&Directory.Exists(Path.Combine(home,"Downloads")))Place(app.Local("Downloads","Downloads","ダウンロード"),Path.Combine(home,"Downloads"));
            try{foreach(string drive in Directory.GetLogicalDrives())Place(drive,drive);}catch(IOException){}
        }
        void Place(string name,string path){
            if(String.IsNullOrEmpty(path)||paths.Exists(p=>PathComparer.Equals(p,path)))return;
            paths.Add(path);places.Items.Add(name);
        }
        MetalKey KeyAt(int x,int y,int width,string text,Action action){
            var key=new MetalKey(app){Bounds=new Rectangle(x,y,width,28),Text=text};
            key.Click+=delegate{action();};Controls.Add(key);return key;
        }
        Label Caption(int x,int y,int width,string text){
            var label=new Label{Bounds=new Rectangle(x,y,width,26),Text=text,AutoEllipsis=true,
                ForeColor=app.signal,TextAlign=ContentAlignment.MiddleLeft,UseMnemonic=false};
            Controls.Add(label);return label;
        }
        TextBox Field(int x,int y,int width,string name){
            var field=new TextBox{BorderStyle=BorderStyle.FixedSingle,BackColor=app.ink,ForeColor=app.light,
                AccessibleName=name,Bounds=new Rectangle(x,y+2,width,24)};
            Controls.Add(field);return field;
        }
        ListBox ListAt(int x,int width){
            var list=new ListBox{Bounds=new Rectangle(x,116,width,262),IntegralHeight=false,
                BackColor=app.ink,ForeColor=app.light,BorderStyle=BorderStyle.FixedSingle,
                DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=26};
            list.DrawItem+=delegate(object sender,DrawItemEventArgs e){
                if(e.Index<0||e.Index>=list.Items.Count)return;
                bool selected=(e.State&DrawItemState.Selected)!=0;
                var r=e.Bounds;var fg=selected?app.ink:app.light;
                using(var brush=new SolidBrush(selected?app.signal:app.ink))e.Graphics.FillRectangle(brush,r);
                int left=r.X+10,top=r.Y+7;
                using(var pen=new Pen(selected?app.ink:app.signal)){
                    e.Graphics.DrawRectangle(pen,left,top+2,14,9);
                    e.Graphics.DrawLines(pen,new[]{new Point(left,top+2),new Point(left,top),new Point(left+5,top),new Point(left+7,top+2)});
                }
                TextRenderer.DrawText(e.Graphics,list.Items[e.Index].ToString(),Font,new Rectangle(left+22,r.Y,r.Width-40,r.Height),fg,
                    TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            };
            Controls.Add(list);return list;
        }
        void Start(string initial){
            if(String.IsNullOrEmpty(initial))initial=paths.Count>0?paths[0]:Environment.CurrentDirectory;
            Navigate(initial);
        }
        async void Navigate(string path,bool goingBack=false){
            int id=Interlocked.Increment(ref generation);
            loading=true;choose.Enabled=back.Enabled=up.Enabled=folders.Enabled=createFolder.Enabled=false;
            address.ReadOnly=search.ReadOnly=true;
            address.Text=path;
            status.Text=app.Local("Loading…","Carregando…","読み込み中…");
            try{
                string full=Path.GetFullPath(path);
                var items=await Task.Run(()=>{
                    var names=new List<string>();
                    foreach(string dir in Directory.EnumerateDirectories(full)){
                        if(Volatile.Read(ref generation)!=id)return null;
                        names.Add(Path.GetFileName(dir));
                    }
                    names.Sort(StringComparer.CurrentCultureIgnoreCase);
                    return names;
                });
                if(IsDisposed||generation!=id||items==null)return;
                if(goingBack)history.Pop();
                else if(current!=null&&!PathComparer.Equals(current,full))history.Push(current);
                current=full;entries=items;address.Text=current;address.Select(current.Length,0);address.ScrollToCaret();search.Clear();
                places.SelectedIndex=paths.FindIndex(p=>PathComparer.Equals(p,current));
                loading=false;FilterList();
            }catch(Exception ex){
                if(IsDisposed||generation!=id)return;
                loading=false;address.Text=current??path;
                if(goingBack)history.Pop();
                places.SelectedIndex=paths.FindIndex(p=>PathComparer.Equals(p,current));
                choose.Enabled=current!=null;
                status.Text=ex.GetBaseException().Message;
            }finally{
                if(!IsDisposed&&generation==id){
                    back.Enabled=history.Count>0;up.Enabled=current!=null&&Directory.GetParent(current)!=null;
                    address.ReadOnly=search.ReadOnly=false;
                    createFolder.Enabled=current!=null;folders.Enabled=true;folders.Focus();
                }
            }
        }
        void FilterList(){
            folders.BeginUpdate();
            try{
                folders.Items.Clear();
                string query=search.Text;
                foreach(string name in entries)
                    if(query.Length==0||name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0)folders.Items.Add(name);
            }finally{folders.EndUpdate();}
            count.Text=app.Local("FOLDERS","PASTAS","フォルダー")+"   "+folders.Items.Count;
            UpdateTarget();
        }
        string Target(){
            return folders.SelectedIndex<0?current:Path.Combine(current,(string)folders.SelectedItem);
        }
        void UpdateTarget(){
            bool typed=address.Text!=current;
            string target=typed?address.Text:Target();
            status.Text=target??"";
            createFolder.Enabled=!typed&&current!=null;
            choose.Enabled=!loading&&(typed?address.Text.Length>0:current!=null);
        }
        void VisitPlace(){if(places.SelectedIndex>=0)Navigate(paths[places.SelectedIndex]);}
        void Back(){if(!loading&&history.Count>0)Navigate(history.Peek(),true);}
        void Up(){if(!loading&&current!=null){var parent=Directory.GetParent(current);if(parent!=null)Navigate(parent.FullName);}}
        void EnterFolder(){if(!loading&&folders.SelectedIndex>=0)Navigate(Target());}
        string TypedPath(){
            string path=address.Text.Trim('"');
            if(path.Length==0)return null;
            return current==null?path:Path.Combine(current,path);
        }
        void Go(){try{var path=TypedPath();if(path!=null)Navigate(path);}catch(ArgumentException ex){status.Text=ex.Message;}}
        void Choose(){
            if(loading)return;
            try{
                string path=address.Text==current?Target():TypedPath();
                if(!Directory.Exists(path)){status.Text=app.Local("Folder unavailable","Pasta indisponível","フォルダーが見つかりません");return;}
                result=Path.GetFullPath(path);DialogResult=DialogResult.OK;
            }catch(ArgumentException ex){status.Text=ex.Message;}
        }
        void SystemPicker(){
            var path=SystemFolderPicker.Show(this,Text,current);
            if(path!=null){result=path;DialogResult=DialogResult.OK;}
        }
        void NewFolder(){
            if(loading||current==null)return;
            using(var dialog=new WorkflowDialog(app,app.Local("New folder","Nova pasta","新規フォルダー"),372,116)){
                var name=new TextBox{BackColor=app.ink,ForeColor=app.light,Bounds=new Rectangle(14,44,344,24)};
                var create=new MetalKey(app){Text=app.Local("Create","Criar","作成"),Bounds=new Rectangle(246,77,112,28),primary=true};
                dialog.Controls.Add(name);dialog.Controls.Add(create);dialog.AcceptButton=create;
                string created=null;
                create.Click+=delegate{
                    try{
                        string leaf=name.Text.Trim();
                        if(leaf==""||leaf=="."||leaf==".."||leaf.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
                            throw new ArgumentException(app.Local("Invalid name","Nome inválido","無効な名前"));
                        string path=Path.Combine(current,leaf);
                        if(Directory.Exists(path))throw new IOException(app.Local("Folder already exists","Pasta já existe","フォルダーは既に存在します"));
                        Directory.CreateDirectory(path);created=path;dialog.DialogResult=DialogResult.OK;
                    }catch(Exception ex){dialog.Text=ex.Message;dialog.Invalidate();}
                };
                if(dialog.ShowDialog(this)==DialogResult.OK)Navigate(created);
            }
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys key){
            if(key==Keys.Escape){Close();return true;}
            if(key==(Keys.Control|Keys.L)){address.Focus();address.SelectAll();return true;}
            if(key==(Keys.Control|Keys.F)){search.Focus();search.SelectAll();return true;}
            if(key==(Keys.Alt|Keys.Left)){Back();return true;}
            if(key==(Keys.Alt|Keys.Up)||(key==Keys.Back&&folders.Focused)){Up();return true;}
            if(key==Keys.F5&&current!=null){Navigate(current);return true;}
            if(key==(Keys.Control|Keys.Enter)){Choose();return true;}
            if(key==Keys.Enter){
                if(address.Focused){Go();return true;}
                if(places.Focused){VisitPlace();return true;}
                if(search.Focused||folders.Focused){
                    if(search.Focused&&folders.Items.Count>0)folders.SelectedIndex=0;
                    if(folders.SelectedIndex>=0)EnterFolder();else if(folders.Focused)Choose();
                    return true;
                }
            }
            return base.ProcessCmdKey(ref msg,key);
        }
        protected override void OnFormClosed(FormClosedEventArgs e){
            Interlocked.Increment(ref generation);base.OnFormClosed(e);
        }
    }
}

// Modern Windows Explorer folder picker (IFileOpenDialog + FOS_PICKFOLDERS)
// with an editable address bar and folder path field.
internal static class SystemFolderPicker {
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
