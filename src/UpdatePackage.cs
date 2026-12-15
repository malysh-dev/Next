using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Diagnostics;
using System.Security.Cryptography;

namespace Cdz {
  // A release can identify a newer version and two hashes, never a URL, command or path.
  public sealed class UpdatePackage {
    const string ReleasePath="/malysh-dev/Next/releases/";
    public const string Root="https://github.com"+ReleasePath;
    public const string Feed=Root+"latest/download/CDZ-Update.txt";
    const string Pattern=@"\ACDZ Update 1\nversion=([1-9][0-9]{0,2}\.(?:0|[1-9][0-9]?)\.(?:0|[1-9][0-9]?))\nwindows=([1-9][0-9]{0,8}) ([a-f0-9]{64})\nandroid=([1-9][0-9]{0,8}) ([a-f0-9]{64})\nsignature=([A-Za-z0-9+/]{512})\n\z";
    public readonly string version,hash;
    public readonly int size;
    public readonly byte[] signed;
    public string Address { get {return Root+"download/v"+version+"/CDZ-Setup.exe";} }
    public bool Newer(Version current){return new Version(version).CompareTo(current)>0;}
    UpdatePackage(Match fields,byte[] file){
      version=fields.Groups[1].Value;
      size=Int32.Parse(fields.Groups[2].Value);
      hash=fields.Groups[3].Value;
      int android=Int32.Parse(fields.Groups[4].Value);
      if(size<10*1024*1024||size>180*1024*1024||android<102400||android>70*1024*1024)throw new InvalidDataException();
      signed=file;
    }
    public static UpdatePackage Read(byte[] file){
      using(var stream=typeof(UpdatePackage).Assembly.GetManifestResourceStream("CdzUpdateKey")){
        if(stream==null)throw new InvalidDataException();
        using(var reader=new StreamReader(stream,Encoding.ASCII))return Decode(file,reader.ReadToEnd().Trim());
      }
    }
    internal static UpdatePackage Decode(byte[] file,string modulus){
      if(file==null||file.Length>2048)throw new InvalidDataException();
      string text=Encoding.ASCII.GetString(file);
      Match fields=Regex.Match(text,Pattern);
      if(!fields.Success)throw new InvalidDataException();
      byte[] payload=Encoding.ASCII.GetBytes(text.Substring(0,text.IndexOf("signature=",StringComparison.Ordinal)));
      using(var rsa=new RSACryptoServiceProvider(new CspParameters(24){Flags=CspProviderFlags.CreateEphemeralKey})){
        rsa.ImportParameters(new RSAParameters{Modulus=Convert.FromBase64String(modulus),Exponent=new byte[]{1,0,1}});
        if(rsa.KeySize!=3072||!rsa.VerifyData(payload,"SHA256",Convert.FromBase64String(fields.Groups[6].Value)))throw new InvalidDataException();
      }
      return new UpdatePackage(fields,file);
    }
    public void Verify(Stream stream){
      if(stream.Length!=size)throw new InvalidDataException();
      using(var sha=SHA256.Create()){
        if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant()!=hash)throw new InvalidDataException();
      }
    }
    internal static bool Allowed(Uri u){
      if(u==null||!u.IsAbsoluteUri||u.Scheme!="https"||!u.IsDefaultPort||u.UserInfo!=""||u.Fragment!="")return false;
      switch(u.Host){
        case "github.com":return u.AbsolutePath.StartsWith(ReleasePath,StringComparison.Ordinal);
        case "release-assets.githubusercontent.com":
        case "objects.githubusercontent.com":
        case "github-releases.githubusercontent.com":return true;
        default:return false;
      }
    }
    // GitHub redirects the public release URL to its asset CDN. No credentials,
    // cookies, diary data or parameters from the WebView are sent with requests.
    static void Get(string url,Stream target,int limit,CancellationToken cancel,Action<int> progress){
      Uri address=new Uri(url);
      for(int redirects=0;redirects<5&&Allowed(address);redirects++){
        cancel.ThrowIfCancellationRequested();
        var req=(HttpWebRequest)WebRequest.Create(address);
        req.Method="GET";req.AllowAutoRedirect=false;req.UserAgent="CDZ-Update";req.Accept="application/octet-stream";
        req.Timeout=20000;req.ReadWriteTimeout=25000;
        req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using(cancel.Register(()=>req.Abort()))
        using(var response=(HttpWebResponse)req.GetResponse()){
          int code=(int)response.StatusCode;
          if(code==301||code==302||code==303||code==307||code==308){
            Uri next;
            if(!Uri.TryCreate(address,response.Headers["Location"],out next))throw new InvalidDataException();
            address=next;continue;
          }
          if(code!=200||response.ContentLength>limit)throw new InvalidDataException();
          using(var input=response.GetResponseStream()){
            var buffer=new byte[65536];int n,count=0,previous=-1;
            while((n=input.Read(buffer,0,buffer.Length))>0){
              cancel.ThrowIfCancellationRequested();
              count+=n;if(count>limit)throw new InvalidDataException();
              target.Write(buffer,0,n);
              int pct=(int)(count*100L/limit);
              if(progress!=null&&pct/4>previous){previous=pct/4;progress(pct);}
            }
            if(count==0||progress!=null&&count!=limit)throw new InvalidDataException();
          }
          return;
        }
      }
      throw new InvalidDataException();
    }
    public static UpdatePackage Latest(CancellationToken cancel){
      using(var feed=new MemoryStream()){
        Get(Feed,feed,2048,cancel,null);
        return Read(feed.ToArray());
      }
    }
    public void Download(string folder,CancellationToken cancel,Action<int> progress){
      Directory.CreateDirectory(folder);
      var temp=Path.Combine(folder,Guid.NewGuid().ToString("N")+".part");
      try{
        using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
          Get(Address,stream,size,cancel,progress);
          stream.Flush(true);stream.Position=0;Verify(stream);
        }
        cancel.ThrowIfCancellationRequested();
        Replace(temp,Path.Combine(folder,"CDZ-Setup.exe"));
        File.WriteAllBytes(temp,signed);
        Replace(temp,Path.Combine(folder,"CDZ-Update.txt"));
      }finally{try{File.Delete(temp);}catch{}}
    }
    static void Replace(string file,string target){
      if(File.Exists(target))File.Replace(file,target,null);else File.Move(file,target);
    }
    public static UpdatePackage Cached(string folder,Version current){
      try{
        string meta=Path.Combine(folder,"CDZ-Update.txt");
        var info=new FileInfo(meta);
        if(!info.Exists||info.Length>2048)return null;
        var pkg=Read(File.ReadAllBytes(meta));
        if(!pkg.Newer(current))return null;
        using(var exe=OpenVerified(pkg,folder))return pkg;
      }catch{return null;}
    }
    internal static FileStream OpenVerified(UpdatePackage pkg,string folder){
      var stream=new FileStream(Path.Combine(folder,"CDZ-Setup.exe"),FileMode.Open,FileAccess.Read,FileShare.Read);
      try{pkg.Verify(stream);return stream;}catch{stream.Dispose();throw;}
    }
    internal static Process StartInstaller(string folder,Version installed,string version,string hash,string mode){
      var pkg=Cached(folder,installed);
      if(pkg==null||pkg.version!=version||pkg.hash!=hash)throw new InvalidDataException();
      using(var verified=OpenVerified(pkg,folder)){
        string args="/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /NORESTARTAPPLICATIONS /SP-";
        if(mode=="open"||mode=="tray")args+=" /CDZRETURN="+mode;
        var process=Process.Start(new ProcessStartInfo(verified.Name,args){
          WorkingDirectory=folder,UseShellExecute=false,CreateNoWindow=true
        });
        if(process==null)throw new IOException();
        return process;
      }
    }
  }
}
