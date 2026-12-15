param([string]$AssetDir,[string]$Jdk=$env:JAVA_HOME)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=Join-Path $root ('artifacts\published-'+[guid]::NewGuid().ToString('N'))
$null=New-Item $work -ItemType Directory
if(!$Jdk){$Jdk=Join-Path $root '.tools\android\jdk'}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 "/resource:$root\updates\verify.txt,CdzUpdateKey" "/out:$work\Check.exe" "$root\src\UpdatePackage.cs" "$PSScriptRoot\Published.cs"
if($LASTEXITCODE){throw 'Failed update verifier build'}
& "$Jdk\bin\javac.exe" -d $work "$PSScriptRoot\UpdateFeedTest.java" "$root\android\app\src\main\java\dev\malysh\cdz\UpdateFeed.java"
if($LASTEXITCODE){throw 'Failed APK verifier build'}
Push-Location $root
try{
    if($AssetDir){
        $folder=(Resolve-Path -LiteralPath $AssetDir).Path
        $options=@($folder)
        $feed=Join-Path $folder 'CDZ-Update.txt'
    }else{
        $folder=$work
        $options=@($folder,'--online')
        $feed='--online'
    }
    & "$work\Check.exe" @options
    if($LASTEXITCODE){throw 'Signed setup verification failed'}
    & "$Jdk\bin\java.exe" -cp $work dev.malysh.cdz.UpdateFeedTest $feed "$folder\CDZ-Android.apk"
    if($LASTEXITCODE){throw 'Signed APK verification failed'}
    Get-FileHash -LiteralPath "$folder\CDZ-Setup.exe","$folder\CDZ-Android.apk","$folder\CDZ-Update.txt"
}finally{Pop-Location}
