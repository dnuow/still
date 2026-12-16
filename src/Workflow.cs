using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Collections.Generic;

partial class Still {
    string Local(string en,string pt,string ja){return cfg["language"]=="English"?en:cfg["language"]=="日本語"?ja:pt;}
    [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr mode);
    static void DisplayMode(){
        try{
            string path=Path.Combine(home,"workflow.ini");
            if(File.Exists(path)&&File.ReadAllLines(path).Contains("scale")&&SetProcessDpiAwarenessContext(new IntPtr(-5)))return;
        }catch(Exception){}
        SetProcessDPIAware();
    }
    // DEVMODEW current settings are in physical pixels even with Windows scaling.
    [StructLayout(LayoutKind.Explicit,Size=220)]
    struct DisplaySettings{
        [FieldOffset(68)] public ushort size;
        [FieldOffset(76)] public int x;
        [FieldOffset(80)] public int y;
        [FieldOffset(172)] public int width;
        [FieldOffset(176)] public int height;
    }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]
    static extern bool EnumDisplaySettings(string device,int index,ref DisplaySettings mode);
    static Rectangle PhysicalBounds(Screen monitor){
        var mode=new DisplaySettings{size=220};
        return EnumDisplaySettings(monitor.DeviceName,-1,ref mode)&&mode.width>0&&mode.height>0?
            new Rectangle(mode.x,mode.y,mode.width,mode.height):monitor.Bounds;
    }
    static Rectangle FitWindow(Rectangle r,Rectangle area){
        int w=Math.Min(area.Width,r.Width),h=Math.Min(area.Height,r.Height);
        return new Rectangle(Math.Max(area.Left,Math.Min(area.Right-w,r.Left)),Math.Max(area.Top,Math.Min(area.Bottom-h,r.Top)),w,h);
    }
    bool autoCheck,scaled,smart,checking;
    const string releasePage="https://github.com/dnuow/still/releases/latest";
    async void CheckRelease(bool manual){
        if(checking||test)return;
        checking=true;
        try{
            string date=DateTime.UtcNow.ToString("yyyyMMdd");
            if(!manual){
                if(!autoCheck||Read("update-day").Contains(date))return;
                await Task.Delay(5000);
                if(IsDisposed||!autoCheck)return;
            }
            using(var web=new WebClient()){
                web.Headers["User-Agent"]="Still/"+Application.ProductVersion;
                string json=await web.DownloadStringTaskAsync("https://api.github.com/repos/dnuow/still/releases/latest");
                if(IsDisposed||(!manual&&!autoCheck))return;
                var tag=Regex.Match(json,"\"tag_name\"\\s*:\\s*\"v?([0-9.]+)\"");
                Version remote;
                if(!Version.TryParse(tag.Groups[1].Value,out remote))throw new InvalidDataException();
                Store("update-day",new[]{date});
                if(remote>new Version(Application.ProductVersion)){
                    if(MessageBox.Show(this,"Still "+remote+"\n"+Local("Open release page?","Abrir página da versão?","リリースページを開きますか？"),"Still",MessageBoxButtons.YesNo)==DialogResult.Yes)Process.Start(releasePage);
                }else if(manual)MessageBox.Show(this,"Still "+remote+" · "+Local("Up to date","Atualizado","最新版です"));
            }
        }catch(Exception){if(manual&&!IsDisposed)MessageBox.Show(this,Local("Could not check GitHub.","Falha ao consultar o GitHub.","GitHubに接続できません。"));}
        finally{checking=false;}
    }
    // GDI+ can rotate JPEG coefficients directly for full, aligned MCU blocks.
    static void RotateJpeg(string source,string dest,bool left){
        using(var img=Image.FromFile(source)){
            if(img.RawFormat.Guid!=ImageFormat.Jpeg.Guid||img.Width%16!=0||img.Height%16!=0||
                (img.PropertyIdList.Contains(274)&&BitConverter.ToUInt16(img.GetPropertyItem(274).Value,0)!=1))
                throw new IOException("JPEG: 16 × 16 alignment required, EXIF orientation 1");
            using(var pars=new EncoderParameters(1)){
                pars.Param[0]=new EncoderParameter(Encoder.Transformation,(long)(left?EncoderValue.TransformRotate270:EncoderValue.TransformRotate90));
                using(var buffer=new MemoryStream()){
                    img.Save(buffer,ImageCodecInfo.GetImageEncoders().First(x=>x.FormatID==ImageFormat.Jpeg.Guid),pars);
                    buffer.Position=0;
                    using(var check=Image.FromStream(buffer))if(check.Width!=img.Height||check.Height!=img.Width)throw new IOException("JPEG transform failed");
                    string temp=dest+"."+Guid.NewGuid().ToString("N")+".tmp";
                    try{
                        using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write))buffer.WriteTo(output);
                        File.Move(temp,dest);
                    }finally{if(File.Exists(temp))File.Delete(temp);}
                }
            }
        }
    }
    static bool RegexJpeg(string path){return Regex.IsMatch(path,@"\.jpe?g$",RegexOptions.IgnoreCase);}
    void JpegCopy(bool left){
        using(var d=new SaveFileDialog{Title=T("Save a copy"),Filter="JPEG|*.jpg",OverwritePrompt=false,FileName=Path.GetFileNameWithoutExtension(file)+" - rotated.jpg"}){
            if(d.ShowDialog(this)==DialogResult.OK){RotateJpeg(file,d.FileName,left);Say(T("Saved ")+Path.GetFileName(d.FileName));}
        }
    }
    static int SmartQuality(Bitmap image,int max){
        int detail=0,count=0;
        for(int y=0;y<image.Height;y+=Math.Max(1,image.Height/32))
            for(int x=1;x<image.Width;x+=Math.Max(1,image.Width/32)){
                if(Math.Abs(image.GetPixel(x,y).GetBrightness()-image.GetPixel(x-1,y).GetBrightness())>.09)detail++;
                count++;
            }
        return Math.Min(max,detail*10>count?94:detail*40>count?89:84);
    }
    static readonly string[] styleKeys="sync syncsrc custom font tint compact mat glow cardfx ditherint dithergrid ditherpaper ditherfade cardcut cardshape bgtint".Split(' ');
    string[] ThemeLines(){
        return new[]{"Still.Theme.1"}.Concat(styleKeys.Select(k=>k+"="+cfg[k])).Concat(back.Lines()
            .Where(l=>!l.StartsWith("path=")&&!l.StartsWith("folder=")&&!l.StartsWith("source="))
            .Select(l=>"bg."+l)).ToArray();
    }
    void ImportTheme(string[] lines){
        if(lines.FirstOrDefault()!="Still.Theme.1")throw new InvalidDataException("Still.Theme.1");
        var next=new Dictionary<string,string>(cfg);
        foreach(string line in lines.Skip(1)){
            var pair=line.Split('=');
            if(pair.Length!=2||!styleKeys.Contains(pair[0]))continue;
            if(pair[0]=="custom"?ValidHex(pair[1]):Choices(pair[0]).Contains(pair[1]))next[pair[0]]=pair[1];
        }
        var bg=Backdrop.Parse(lines.Where(l=>l.StartsWith("bg.")).Select(l=>l.Substring(3)).ToArray());
        bg.source=back.source;bg.path=back.path;bg.folder=back.folder;bg.every=back.every;
        cfg=next;back=bg;if(!settings)SaveBackdrop();else DropScenery();Apply();SaveConfig();Palette();UpdateIcon();Invalidate();
    }
    void Preset(bool save){
        using(FileDialog d=save?(FileDialog)new SaveFileDialog():new OpenFileDialog()){
            d.Filter="Still theme|*.stilltheme";
            if(d.ShowDialog()!=DialogResult.OK)return;
            if(save)File.WriteAllLines(d.FileName,ThemeLines());
            else if(new FileInfo(d.FileName).Length<65536)ImportTheme(File.ReadAllLines(d.FileName));
        }
    }
    string[] dragFiles;Point dragStart;
    bool PrepareDrag(MouseEventArgs e){
        if(e.Button!=MouseButtons.Left||settings||guide||editing||backgroundOpen||batch!=null)return false;
        var h=Over(e.Location);
        if(gallery&&h!=null&&painted.Contains(h.tip)){
            dragFiles=picks.Contains(h.tip)?Picked():new[]{h.tip};dragStart=e.Location;pendingClick=h.click;Capture=true;return true;
        }
        if(photo!=null&&!gallery&&!pasted&&((h!=null&&h.tip.StartsWith(file+T("   ·   Show in Explorer")))||
            (ModifierKeys==Keys.Alt&&screen.Contains(e.Location)))){
            dragFiles=new[]{file};pendingClick=h==null?null:h.click;dragStart=e.Location;Capture=true;return true;
        }
        return false;
    }
    Action pendingClick;
    void DragOutside(Point p){
        var sz=SystemInformation.DragSize;
        if(Math.Abs(p.X-dragStart.X)<sz.Width&&Math.Abs(p.Y-dragStart.Y)<sz.Height)return;
        var files=dragFiles;dragFiles=null;pendingClick=null;Capture=false;
        Application.OleRequired();var payload=new DataObject();payload.SetData(DataFormats.FileDrop,files);DoDragDrop(payload,DragDropEffects.Copy);
    }
}
