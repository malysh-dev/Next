using System;
using System.IO;
using System.Threading;
using Cdz;

// Match the desktop entry assembly in src/Data.cs so HTTPS uses the same system defaults.
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

// Exercise the same .NET implementation used by the desktop client, without launching a setup.
static class Published {
  public static void Main(string[] args){
    string folder=Path.GetFullPath(args[0]);
    UpdatePackage package;
    using(var request=new CancellationTokenSource(TimeSpan.FromMinutes(6))){
      if(args.Length>1&&args[1]=="--online"){
        package=UpdatePackage.Latest(request.Token);
        package.Download(folder,request.Token,p=>{});
      }else package=UpdatePackage.Read(File.ReadAllBytes(Path.Combine(folder,"CDZ-Update.txt")));
    }
    using(var file=UpdatePackage.OpenVerified(package,folder)){
      if(package.version!=System.Diagnostics.FileVersionInfo.GetVersionInfo(file.Name).ProductVersion.Trim())
        throw new InvalidDataException("Setup metadata does not match signed version");
    }
    Console.WriteLine("PASS signed Windows setup "+package.version+" "+package.hash);
  }
}
