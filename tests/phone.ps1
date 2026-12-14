param([string]$Apk='artifacts\android\CDZ-Test.apk')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath (Split-Path $PSScriptRoot -Parent)
if(!(Test-Path -LiteralPath $Apk)){throw 'Build an APK first with android\build.ps1 -TestMode or pass -Apk.'}
$bin='artifacts\test'
if(!(Test-Path -LiteralPath "$bin\WebView2Loader.dll")){& .\build.ps1 -OutDir $bin}
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:artifacts\test\Microsoft.Web.WebView2.Core.dll /r:artifacts\test\Microsoft.Web.WebView2.WinForms.dll /out:artifacts\test\PhoneHost.exe tests\PhoneHost.cs
if($LASTEXITCODE){throw 'Phone host compilation failed'}
$folder=Join-Path (Resolve-Path $bin).Path ('phone-'+[guid]::NewGuid().ToString('N'))
New-Item $folder -ItemType Directory | Out-Null
try{
    tar.exe -xf $Apk -C $folder assets
    if($LASTEXITCODE){throw 'Cannot extract APK assets'}
    & .\artifacts\test\PhoneHost.exe "$folder\assets"
    if($LASTEXITCODE){throw 'Android UI checks failed'}
}finally{
    $path=(Resolve-Path -LiteralPath $folder).Path
    if((Split-Path $path -Parent) -eq (Resolve-Path $bin).Path -and (Split-Path $path -Leaf) -match '^phone-[0-9a-f]{32}$'){
        for($n=0;$n -lt 6;$n++){
            Start-Sleep -Milliseconds 400
            try{Remove-Item -LiteralPath $path -Force -Recurse -ErrorAction Stop;break}catch{}
        }
    }
}
