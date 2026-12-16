using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

partial class Still {
    const string LatestUrl="https://api.github.com/repos/dnuow/still/releases/latest";
    sealed class Package {
        internal string name,url,digest;
        internal int size;
        internal Version version;
        internal static Package Parse(string json,bool zip){
            var root=(Dictionary<string,object>)new JavaScriptSerializer().DeserializeObject(json);
            var tag=(string)root["tag_name"];
            Version version;
            if(!tag.StartsWith("v")||!Version.TryParse(tag.Substring(1),out version)||tag!="v"+version||
                (bool)root["draft"]||(bool)root["prerelease"])throw new InvalidDataException();
            string name=zip?"Still-Portable-x64.zip":"Still-Setup-x64.exe";
            var asset=((object[])root["assets"]).Cast<Dictionary<string,object>>().Single(a=>(string)a["name"]==name);
            string digest=(string)asset["digest"];
            int size=Convert.ToInt32(asset["size"]);
            if(size<1||size>64*1024*1024||digest==null||digest.Length!=71||!digest.StartsWith("sha256:"))throw new InvalidDataException();
            return new Package{name=name,url=ProjectUrl+"/releases/download/"+tag+"/"+name,
                version=version,size=size,digest=digest.Substring(7)};
        }
        internal void Verify(Stream input){
            using(var sha=SHA256.Create()){
                if(input.Length!=size||!String.Equals(BitConverter.ToString(sha.ComputeHash(input)).Replace("-",""),digest,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Package checksum mismatch");
            }
            input.Position=0;
        }
    }

    bool autoInstall,oldInstall,manualInstall;
    Package pendingUpdate;
    string pendingFile;
    WebClient updateClient;
    int updateProgress=-1;
    bool ChecksEnabled {get{return settings?oldAuto:autoCheck;}}
    bool InstallEnabled {get{return settings?oldInstall:autoInstall;}}
    string UpdateLabel(){
        if(pendingUpdate!=null)return Local("Ready on exit","Ao fechar","終了時に更新");
        if(!checking)return Local("Check now","Verificar agora","今すぐ確認");
        if(updateProgress<0)return Local("Checking…","Verificando…","確認中…");
        return Local("Cancel","Cancelar","キャンセル")+"  "+updateProgress+"%";
    }
    void UpdateClick(){
        if(pendingUpdate!=null){
            if(MessageBox.Show(this,Local("Cancel the update scheduled for exit?","Cancelar a atualização ao sair?","終了時の更新を取り消しますか？"),"Still",MessageBoxButtons.YesNo)==DialogResult.Yes)
                DiscardPending();
        }else if(checking){if(updateClient!=null)updateClient.CancelAsync();}
        else CheckRelease(true);
    }
    static WebClient ReleaseClient(){
        // The framework compiler targets legacy TLS defaults without an app.config.
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var client=new WebClient();
        client.Headers["User-Agent"]="Still/"+product;
        return client;
    }
    async void CheckRelease(bool manual){
        if(test||IsDisposed)return;
        if(!manual)await Task.Delay(5000);
        if(checking||pendingUpdate!=null||IsDisposed)return;
        string date=DateTime.UtcNow.ToString("yyyyMMdd");
        if(!manual&&(!ChecksEnabled||Read("update-day").Contains(date)))return;
        checking=true;
        try{
            Invalidate();
            using(var web=ReleaseClient()){
                updateClient=web;
                var json=await web.DownloadStringTaskAsync(LatestUrl);
                if(IsDisposed||(!manual&&!ChecksEnabled))return;
                var package=Package.Parse(json,portable);
                var local=new Version(product);
                if(!InstallEnabled||package.version<=local)Store("update-day",new[]{date});
                if(package.version<local||(!manual&&package.version==local))return;
                bool newer=package.version>local;
                bool prompted=manual||!InstallEnabled;
                if(prompted){
                    string question=newer?
                        Local("Download now and update when Still closes?","Baixar agora e atualizar ao fechar o Still?","今すぐダウンロードして終了時に更新しますか？"):
                        Local("Already up to date. Download a copy?","Já está atualizado. Baixar uma cópia?","最新版です。コピーを保存しますか？");
                    if(MessageBox.Show(this,"Still "+package.version+"   ·   "+package.name+"\n\n"+question,"Still",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
                }
                string output=null;
                if(!newer){
                    using(var save=new SaveFileDialog{FileName=package.name,Filter=portable?"ZIP|*.zip":"Still Setup|*.exe"}){
                        if(save.ShowDialog(this)!=DialogResult.OK)return;
                        output=save.FileName;
                    }
                }
                updateProgress=0;Invalidate();
                web.DownloadProgressChanged+=delegate(object sender,DownloadProgressChangedEventArgs e){
                    if(!IsDisposed&&updateProgress!=e.ProgressPercentage){updateProgress=e.ProgressPercentage;Invalidate();}
                };
                var bytes=await web.DownloadDataTaskAsync(package.url);
                if(IsDisposed||(!prompted&&!InstallEnabled))return;
                using(var input=new MemoryStream(bytes))package.Verify(input);
                if(output!=null){
                    File.WriteAllBytes(output,bytes);
                    MessageBox.Show(this,Local("Download verified and saved.","Download verificado e salvo.","検証して保存しました。"),"Still");
                    return;
                }
                var dir=Directory.CreateDirectory(Path.Combine(data,"Updates",Guid.NewGuid().ToString("N")));
                string filePath=Path.Combine(dir.FullName,package.name);
                File.WriteAllBytes(filePath,bytes);
                pendingFile=filePath;pendingUpdate=package;manualInstall=prompted;
                if(prompted)MessageBox.Show(this,Local("Verified. Close Still to apply the update.","Verificado. Feche o Still para atualizar.","検証が完了しました。Still を終了すると更新されます。"),"Still");
            }
        }catch(OperationCanceledException){}
        catch(Exception){
            if(!IsDisposed&&manual&&MessageBox.Show(this,Local("Could not verify the download. Open GitHub?","Não foi possível verificar o download. Abrir o GitHub?","ダウンロードを確認できません。GitHub を開きますか？"),"Still",MessageBoxButtons.YesNo)==DialogResult.Yes)
                Safe(()=>Process.Start(ProjectUrl+"/releases/latest"));
        }finally{
            updateClient=null;checking=false;updateProgress=-1;
            if(!IsDisposed)Invalidate();
        }
    }
    void DiscardPending(){
        if(pendingFile!=null){
            try{File.Delete(pendingFile);Directory.Delete(Path.GetDirectoryName(pendingFile));}catch(Exception){}
        }
        pendingFile=null;pendingUpdate=null;
    }
    void ApplyPending(){
        if(pendingUpdate==null)return;
        if(!manualInstall&&!InstallEnabled){DiscardPending();return;}
        try{
            using(var stream=new FileStream(pendingFile,FileMode.Open,FileAccess.Read,FileShare.Read)){
                pendingUpdate.Verify(stream);
                if(portable)ReplacePortable(stream,AppDomain.CurrentDomain.BaseDirectory);
                else{
                    var setup=new ProcessStartInfo(pendingFile,"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS"){
                        UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(pendingFile)};
                    using(var child=Process.Start(setup)){}
                }
            }
            if(portable)DiscardPending();
        }catch(Exception){
            try{store.WriteLines("update-day",new string[0]);}catch(Exception){}
            MessageBox.Show(Local("Update failed. Close all Still windows and retry.","Falha na atualização. Feche todas as janelas e tente novamente.","更新できません。他の Still を終了して再試行してください。"),"Still");
        }
    }
    static readonly string[] portableFiles={"libwebpdecoder.dll","libwebp-LICENSE.txt","Still.ico","Still-sky.jpg","LICENSE","SUPPORT.md","Still.exe"};
    static void ReplacePortable(Stream input,string root){
        // Only replace shipped files. Stage on the same volume and keep backups until the switch succeeds.
        string stage=Directory.CreateDirectory(Path.Combine(root,".update-"+Guid.NewGuid().ToString("N"))).FullName;
        var moved=new Stack<string>();
        try{
            using(var zip=new ZipArchive(input,ZipArchiveMode.Read,true)){
                foreach(string name in portableFiles){
                    var item=zip.GetEntry(name);
                    if(item==null||item.Length<=0||item.Length>64000000)throw new InvalidDataException();
                    using(var src=item.Open())using(var dest=File.Create(Path.Combine(stage,name)))src.CopyTo(dest);
                }
            }
            foreach(string name in portableFiles){
                string target=Path.Combine(root,name),replacement=Path.Combine(stage,name);
                if(File.Exists(target))File.Move(target,replacement+".old");
                moved.Push(name);
                File.Move(replacement,target);
            }
        }catch{
            while(moved.Count>0){
                string name=moved.Pop(),target=Path.Combine(root,name),replacement=Path.Combine(stage,name);
                if(!File.Exists(replacement))File.Move(target,replacement);
                if(File.Exists(replacement+".old"))File.Move(replacement+".old",target);
            }
            throw;
        }finally{
            foreach(string name in portableFiles){
                try{File.Delete(Path.Combine(stage,name));}catch(IOException){}
            }
        }
        foreach(string name in moved){
            try{File.Delete(Path.Combine(stage,name+".old"));}catch(Exception){}
        }
        try{Directory.Delete(stage);}catch(IOException){}
    }
}
