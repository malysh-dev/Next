using System;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Cdz {
  public partial class Desk {
    static readonly Version Installed=typeof(Desk).Assembly.GetName().Version;
    static readonly string UpdateDirectory=Path.Combine(Data.Profile,"Updates");
    readonly bool updateInstall=IsInstalled();
    string updatePhase="idle",updateWhen="",returnMode="";
    int updateProgress;
    UpdatePackage candidate;
    CancellationTokenSource updateRequest;
    DateTime nextUpdate=DateTime.MinValue,hiddenSince=DateTime.UtcNow;
    bool checkingIdle;
    static bool IsInstalled(){
#if TESTS
      return true;
#else
      try{
        string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","CDZ");
        using(var uninstall=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\{BC314B7C-977F-4F29-9543-C56DF8ED624F}_is1")){
          return uninstall!=null&&String.Equals(Application.ExecutablePath,Path.Combine(dir,"CDZ.exe"),StringComparison.OrdinalIgnoreCase);
        }
      }catch{return false;}
#endif
    }
    object UpdateState(){
      return new {type="update",enabled=data.autoUpdate&&updateInstall,supported=updateInstall,
        current=Installed.ToString(3),latest=candidate==null?"":candidate.version,phase=updatePhase,when=updateWhen,percent=updateProgress};
    }
    void ShowUpdate(string phase){
      updatePhase=phase;
      if(!closed)Post(UpdateState());
    }
    void SetAutoUpdate(bool value){
      if(!updateInstall||data.autoUpdate==value){Post(UpdateState());return;}
      bool old=data.autoUpdate;data.autoUpdate=value;
      try{Data.Save(data);}catch{
        data.autoUpdate=old;Post(UpdateState());Toast("Не получилось сохранить настройку обновлений.");return;
      }
      if(updateRequest!=null){updateRequest.Cancel();updateRequest=null;}
      candidate=null;updateProgress=0;returnMode="";
      ShowUpdate("idle");
      if(value){nextUpdate=DateTime.MinValue;UpdateTick();}
    }
    void UpdateTick(){
      if(closed||!ready||!updateInstall||!data.autoUpdate||updateRequest!=null)return;
      if(DateTime.UtcNow>=nextUpdate){CheckUpdate(false);return;}
      if(updatePhase=="ready"&&TrayIsIdle()&&!checkingIdle)ApplyWhenIdle();
    }
    bool TrayIsIdle(){
      return !Visible&&!split&&DateTime.UtcNow-hiddenSince>=TimeSpan.FromMinutes(2)&&!working&&!scanning&&
        (widget==null||widget.IsDisposed||!widget.Visible)&&
        (test.Source==null||test.Source.AbsoluteUri=="about:blank")&&
        (diary.Source==null||diary.Source.AbsoluteUri=="about:blank");
    }
    async void ApplyWhenIdle(){
      checkingIdle=true;
      try{
        string safe=await ui.CoreWebView2.ExecuteScriptAsync("window.cdzSafeToUpdate?.()===true");
        if(safe=="true"&&!closed&&data.autoUpdate&&updatePhase=="ready"&&TrayIsIdle()){
          returnMode="tray";Close();
        }
      }catch{}finally{checkingIdle=false;}
    }
    static void ClearUpdateFiles(){
      foreach(var name in new[]{"CDZ-Setup.exe","CDZ-Update.txt"}){
        try{File.Delete(Path.Combine(UpdateDirectory,name));}catch{}
      }
    }
    async void CheckUpdate(bool manual,bool fetch=false){
      if(closed||!ready||updateRequest!=null||!updateInstall||!manual&&!data.autoUpdate){if(!closed)Post(UpdateState());return;}
      using(var request=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
        updateRequest=request;request.CancelAfter(TimeSpan.FromMinutes(7));
        var cancel=request.Token;
        nextUpdate=DateTime.UtcNow.AddMinutes(45);
        var previous=candidate;
        var wasReady=updatePhase=="ready";
        updateProgress=0;ShowUpdate("checking");
        try{
#if TESTS
          await Task.Yield();
          if(cancel.IsCancellationRequested||updateRequest!=request)return;
          updateWhen=Data.Now;nextUpdate=DateTime.UtcNow.AddHours(6);ShowUpdate("latest");
#else
          var pkg=await Task.Run(()=>UpdatePackage.Latest(cancel),cancel);
          cancel.ThrowIfCancellationRequested();
          updateWhen=Data.Now;candidate=null;
          nextUpdate=DateTime.UtcNow.AddHours(6);
          if(!pkg.Newer(Installed)){
            ClearUpdateFiles();ShowUpdate("latest");return;
          }
          candidate=pkg;
          if(!data.autoUpdate&&!fetch){ShowUpdate("available");return;}
          if(fetch&&(previous==null||previous.version!=pkg.version)){
            ShowUpdate("available");return;
          }
          var progress=new Progress<int>(p=>{
            if(updateRequest==request&&!closed&&updatePhase=="download"){updateProgress=p;Post(UpdateState());}
          });
          ShowUpdate("download");
          await Task.Run(()=>{
            var cached=UpdatePackage.Cached(UpdateDirectory,Installed);
            if(cached==null||cached.version!=pkg.version||cached.hash!=pkg.hash)
              pkg.Download(UpdateDirectory,cancel,p=>((IProgress<int>)progress).Report(p));
          },cancel);
          cancel.ThrowIfCancellationRequested();
          updateProgress=100;ShowUpdate("ready");
          if(!wasReady)Toast("Обновление Next "+pkg.version+" готово к установке.");
#endif
        }catch(Exception ex){
          if(closed||request!=updateRequest)return;
          nextUpdate=DateTime.UtcNow.AddMinutes(45);
          bool invalid=ex is InvalidDataException||ex is System.Security.Cryptography.CryptographicException;
          if(wasReady&&!invalid&&candidate==previous){ShowUpdate("ready");return;}
          candidate=null;
          ShowUpdate(invalid?"invalid":ex is IOException||ex is UnauthorizedAccessException?"storage":"network");
        }finally{if(updateRequest==request)updateRequest=null;}
      }
    }
    void InstallUpdateNow(){
      if(!updateInstall||candidate==null||updateRequest!=null)return;
      if(updatePhase=="available"){CheckUpdate(true,true);return;}
      if(updatePhase!="ready")return;
      if(scanning||working||split){Toast("Закройте дневник и дождитесь завершения текущей задачи.");return;}
      returnMode="open";Close();
    }
    void FinishUpdate(CloseReason reason){
      if(updateRequest!=null)updateRequest.Cancel();
      if(reason!=CloseReason.UserClosing||!updateInstall||updatePhase!="ready"||candidate==null||
        !(data.autoUpdate||returnMode=="open"))return;
      string version=candidate.version,hash=candidate.hash,mode=returnMode;
      // The application mutex and WebViews must be released before starting Inno Setup.
      Program.AfterExit=()=>LaunchUpdate(version,hash,mode);
    }
    static void LaunchUpdate(string version,string hash,string mode){
#if !TESTS
      try{
        if(!IsInstalled())throw new InvalidDataException();
        UpdatePackage.StartInstaller(UpdateDirectory,Installed,version,hash,mode).Dispose();
      }catch{
        if(mode=="open")MessageBox.Show("Не удалось запустить обновление. Откройте Next и повторите проверку.","Next");
      }
#endif
    }
  }
}
