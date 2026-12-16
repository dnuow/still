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
    bool restartAfterUpdate;
    string CancelUpdateText{get{return Local("Cancel","Cancelar","キャンセル");}}
    string VersionLine(Package p){
        return "STILL  "+product+(p==null||p.version<=new Version(product)?"":"   >   "+p.version)+(portable?"    /    PORTABLE":"");
    }
    void UpdateClick(){
#if LINUX
        Safe(()=>RunDesktop("xdg-open",ProjectUrl+"/releases/latest"));
#else
        if(checking){if(updateClient!=null)updateClient.CancelAsync();return;}
        ShowUpdater(pendingUpdate);
#endif
    }
    void ShowUpdater(Package package){
        using(var panel=new UpdatePanel(this)){
            panel.Shown+=async delegate{
                if(pendingUpdate!=null)ShowReady(panel);
                else if(package!=null)ShowOffer(panel,package);
                else await FindUpdate(panel);
            };
            if(panel.ShowDialog(this)==DialogResult.OK&&pendingUpdate!=null){
                manualInstall=true;
                if(settings)EndOptions(true);
                restartAfterUpdate=true;
                Close();
                if(!IsDisposed)restartAfterUpdate=false;
            }
        }
    }
    bool CanRestart{get{return !editing&&!pasted&&!backgroundOpen&&batch==null&&!busy;}}
    void ShowReady(UpdatePanel panel){
        bool canRestart=CanRestart;
        panel.State(Local("Ready to update","Atualização pronta","更新の準備完了"),
            canRestart?Local("Verified. Restart now or let Still update when you quit.","Verificado. Reinicie agora ou atualize ao sair.","検証済みです。今すぐ再起動するか、終了時に更新できます。"):
            Local("Finish your work first. Still will update on exit.","Conclua seu trabalho. O Still atualizará ao sair.","作業を終えてから終了すると更新されます。"),
            VersionLine(pendingUpdate),canRestart?Local("Restart now","Reiniciar agora","今すぐ再起動"):Local("On exit","Ao sair","終了時に更新"),
            ()=>{if(canRestart)panel.DialogResult=DialogResult.OK;else panel.Close();},
            Local("Discard update","Descartar atualização","更新を破棄"),()=>{DiscardPending();panel.Close();});
    }
    void ShowOffer(UpdatePanel panel,Package package){
        bool newer=package.version>new Version(product);
        if(!newer){
            panel.State(Local("You're up to date","Tudo atualizado","最新バージョンです"),
                Local("No restart needed.","Não é preciso reiniciar.","再起動は必要ありません。"),
                VersionLine(null),Local("Done","Concluir","閉じる"),panel.Close,"");
            return;
        }
        bool now=CanRestart;
        panel.State(Local("Update available","Atualização disponível","更新があります"),
            (package.size/1048576.0).ToString("0.0")+" MB   ·   "+
            (now?Local("Save settings and reopen Still after verification.","Salvar ajustes e reabrir o Still após a verificação.","設定を保存し、検証後に Still を再起動します。"):
            Local("Finish your work and quit to apply the update.","Conclua o trabalho e saia para atualizar.","作業を終えてから終了すると更新されます。")),
            VersionLine(package),now?Local("Update & restart","Atualizar e reiniciar","更新して再起動"):Local("Update on exit","Atualizar ao sair","終了時に更新"),
            async ()=>await FetchUpdate(package,panel,now),Local("Later","Mais tarde","後で"));
    }
    void UpdateError(UpdatePanel panel){
        if(panel==null||panel.stopped||IsDisposed)return;
        panel.State(Local("Update unavailable","Atualização indisponível","更新できません"),
            Local("Check your connection and folder permissions, then try again.","Verifique a conexão e as permissões da pasta e tente novamente.","接続とフォルダーのアクセス権を確認してください。"),
            VersionLine(null),Local("Try again","Tentar novamente","再試行"),async ()=>await FindUpdate(panel),
            "GitHub",()=>Safe(()=>Process.Start(ProjectUrl+"/releases/latest")));
    }
    static WebClient ReleaseClient(){
        // The framework compiler targets legacy TLS defaults without an app.config.
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var client=new WebClient();
        client.Headers["User-Agent"]="Still/"+product;
        return client;
    }
    async void CheckRelease(bool manual){
#if LINUX
        await Task.CompletedTask;
#else
        if(test||IsDisposed)return;
        if(manual){UpdateClick();return;}
        await Task.Delay(5000);
        if(IsDisposed||checking||pendingUpdate!=null||!ChecksEnabled||Read("update-day").Contains(UpdateDay))return;
        await FindUpdate(null);
#endif
    }
    static string UpdateDay{get{return DateTime.UtcNow.ToString("yyyyMMdd");}}
    async Task FindUpdate(UpdatePanel panel){
        if(checking)return;
        checking=true;
        Package package;
        try{
            if(panel!=null)panel.State(Local("Checking for updates…","Buscando atualizações…","更新を確認中…"),
                "github.com/dnuow/still",VersionLine(null),"",null,CancelUpdateText);
            Invalidate();
            using(var web=ReleaseClient()){
                updateClient=web;
                var json=await web.DownloadStringTaskAsync(LatestUrl);
                if(IsDisposed||(panel==null?!ChecksEnabled:panel.stopped))return;
                package=Package.Parse(json,portable);
                if(!InstallEnabled||package.version<=new Version(product))Store("update-day",new[]{UpdateDay});
            }
        }catch(OperationCanceledException){return;}
        catch(Exception){UpdateError(panel);return;}
        finally{updateClient=null;checking=false;if(!IsDisposed)Invalidate();}
        if(panel!=null)ShowOffer(panel,package);
        else if(package.version>new Version(product)){
            if(InstallEnabled)await FetchUpdate(package,null);
            else if(!editing&&!settings&&!backgroundOpen&&batch==null&&!full&&Enabled)ShowUpdater(package);
            else Store("update-day",new string[0]);
        }
    }
    async Task FetchUpdate(Package package,UpdatePanel panel,bool restart=false){
        if(checking)return;
        checking=true;
        try{
            if(panel!=null){
                panel.State(Local("Downloading…","Baixando…","ダウンロード中…"),
                    Local("Still will verify the download before applying it.","O Still verificará o arquivo antes de atualizar.","更新前にファイルを検証します。"),VersionLine(package),"",null,CancelUpdateText);
                panel.Progress(0);
            }
            updateProgress=0;Invalidate();
            using(var web=ReleaseClient()){
                updateClient=web;
                web.DownloadProgressChanged+=delegate(object sender,DownloadProgressChangedEventArgs e){
                    if(IsDisposed||updateClient!=web)return;
                    int percent=(int)Math.Min(100,e.BytesReceived*100/package.size);
                    if(updateProgress==percent)return;
                    updateProgress=percent;
                    if(panel!=null)panel.Progress(percent);else Invalidate();
                };
                var bytes=await web.DownloadDataTaskAsync(package.url);
                if(IsDisposed||(panel==null?!InstallEnabled:panel.stopped))return;
                using(var input=new MemoryStream(bytes))package.Verify(input);
                var dir=Directory.CreateDirectory(Path.Combine(data,"Updates",Guid.NewGuid().ToString("N")));
                string filePath=Path.Combine(dir.FullName,package.name);
                File.WriteAllBytes(filePath,bytes);
                pendingFile=filePath;pendingUpdate=package;manualInstall=panel!=null;
                if(panel!=null){
                    if(restart&&CanRestart)panel.DialogResult=DialogResult.OK;
                    else ShowReady(panel);
                }
            }
        }catch(OperationCanceledException){}
        catch(Exception){UpdateError(panel);}
        finally{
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
                    var setup=new ProcessStartInfo(pendingFile,"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NOCLOSEAPPLICATIONS /NORESTARTAPPLICATIONS"+(restartAfterUpdate?" /STILLREOPEN=1":"")){
                        UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(pendingFile)};
                    using(var child=Process.Start(setup)){}
                }
            }
            if(portable){
                DiscardPending();
                if(restartAfterUpdate)Process.Start(Application.ExecutablePath);
            }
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
