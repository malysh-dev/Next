using System;
using System.IO;
using System.Text;
using System.Threading;
using Cdz;

static class UpdateChecks {
  static int count;
  static void Expect(bool ok,string name){
    if(!ok)throw new InvalidOperationException(name);
    Console.WriteLine("OK "+name);count++;
  }
  static bool Reject(Action test){
    try{test();return false;}catch(InvalidDataException){return true;}
  }
  static void Main(string[] args){
    if(args.Length==0)throw new InvalidOperationException();
    string folder=Path.GetFullPath(args[0]);
    var bytes=File.ReadAllBytes(Path.Combine(folder,"CDZ-Update.txt"));
    var release=UpdatePackage.Read(bytes);
    var old=new Version(3,3,0,0);
    var current=new Version(release.version+".0");
    Expect(release.Newer(old)&&!release.Newer(current)&&!release.Newer(new Version(999,99,99)),"refuse same version and downgrade");
    Expect(release.Address=="https://github.com/malysh-dev/Next/releases/download/v"+release.version+"/CDZ-Setup.exe","fixed official installer URL");
    Expect(UpdatePackage.Feed=="https://github.com/malysh-dev/Next/releases/latest/download/CDZ-Update.txt","Next release feed");
    Expect(UpdatePackage.Allowed(new Uri(UpdatePackage.Feed))&&UpdatePackage.Allowed(new Uri(release.Address))&&UpdatePackage.Allowed(new Uri("https://release-assets.githubusercontent.com/asset")),"GitHub and asset CDN");
    Expect(!UpdatePackage.Allowed(new Uri("https://github.com/malysh-dev/CDZ/releases/latest/download/CDZ-Update.txt")),"do not trust the retired repository name");
    foreach(string address in new[]{"http://github.com/malysh-dev/Next/releases/","https://github.com.invalid/","https://github.com/elsewhere/releases/","https://user@github.com/malysh-dev/Next/releases/a","https://github.com:9090/malysh-dev/Next/releases/file","file:///example"}){
      Expect(!UpdatePackage.Allowed(new Uri(address)),"reject non-release redirect");
    }
    Expect(Reject(()=>UpdatePackage.Read(new byte[4096])),"reject oversized update data");
    Expect(Reject(()=>UpdatePackage.Read(new byte[0])),"reject missing signature");
    string body=Encoding.ASCII.GetString(bytes);
    foreach(string start in new[]{"version=","windows=","android=","signature="}){
      byte[] bad=(byte[])bytes.Clone();
      int pos=body.IndexOf(start,StringComparison.Ordinal)+start.Length;
      bad[pos]=(byte)(bad[pos]=='4'?'5':'4');
      Expect(Reject(()=>UpdatePackage.Read(bad)),"reject changed "+start);
    }
    Expect(Reject(()=>UpdatePackage.Read(Encoding.ASCII.GetBytes(body+"command=ignored\n"))),"reject additional fields");
    var file=Path.Combine(folder,"CDZ-Setup.exe");
    Expect(UpdatePackage.Cached(folder,old)!=null&&UpdatePackage.Cached(folder,current)==null,"verified pending update after restart");
    Expect(Reject(()=>release.Verify(new MemoryStream(new byte[46]))),"reject truncated setup");
    if(args.Length==2&&args[1]=="--runner-install"){
      if(Environment.GetEnvironmentVariable("RUNNER_ENVIRONMENT")!="github-hosted"||
         Environment.GetEnvironmentVariable("GITHUB_ACTIONS")!="true")throw new InvalidOperationException("Run only on CI");
      using(var p=UpdatePackage.StartInstaller(folder,old,release.version,release.hash,"")){
        if(!p.WaitForExit(150000)||p.ExitCode!=0)throw new IOException("Automatic installation failed");
      }
      Console.WriteLine("Verified Windows update handoff");
    }
    // Only the disposable test copy is changed, never the setup in the release folder.
    if(Path.GetFileName(folder).StartsWith("update-fixture-",StringComparison.Ordinal)&&args.Length==1){
      using(var stream=new FileStream(file,FileMode.Open,FileAccess.ReadWrite)){
        stream.Position=12;int b=stream.ReadByte();stream.Position=12;stream.WriteByte((byte)(b^1));
      }
      Expect(UpdatePackage.Cached(folder,old)==null,"reject a setup changed after download");
      Expect(Reject(()=>UpdatePackage.StartInstaller(folder,old,release.version,release.hash,"")),"reject before process launch");
    }
    Console.WriteLine("PASS "+count+" Windows update checks");
  }
}
