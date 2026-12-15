param([string]$OutDir='dist\3')
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
New-Item .tools,$OutDir,"$OutDir\ui","$OutDir\scripts" -ItemType Directory -Force | Out-Null
function Get-VerifiedArchive($url,$file,$algorithm,$hash) {
    if (!(Test-Path -LiteralPath $file)) {
        Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $file -TimeoutSec 180
    }
    if ((Get-FileHash -LiteralPath $file -Algorithm $algorithm).Hash -ne $hash) { throw "File integrity error: $file" }
}
$version='1.0.4258.31'
Get-VerifiedArchive "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg" '.tools\webview2.zip' SHA256 '56F7F4B8BF9AEE4B8EFEFBBDD4F67D5F74EBD1B100ED0806DA71BF76AF481AA9'
New-Item '.tools\webview2' -ItemType Directory -Force | Out-Null
tar.exe -xf .tools/webview2.zip -C .tools/webview2 lib/net462 build/native/x64/WebView2Loader.dll LICENSE.txt
if($LASTEXITCODE){throw 'WebView2 extraction failed'}
$digest=([BitConverter]::ToString([Convert]::FromBase64String('qCh34hNhX4yaNmOfXZXjxbai5Y/HXgTgWKaTk/5TfDEAs+0QWr9OFiebJU/J3tvZnCLktjsEMAXJsoYwKI2mxg=='))).Replace('-','')
Get-VerifiedArchive 'https://registry.npmjs.org/opencode-windows-x64/-/opencode-windows-x64-1.19.6.tgz' '.tools\opencode.tgz' SHA512 $digest
if (!(Test-Path .tools\opencode.exe) -or (Get-FileHash .tools\opencode.exe).Hash -ne '9A735720499BFAED8FC62DB6F45123AEBFF929F33AF885038068E8068DA51CF5') {
    tar.exe -xzf .tools/opencode.tgz -C .tools --strip-components=2 package/bin/opencode.exe
    if ($LASTEXITCODE) {throw 'OpenCode extraction failed'}
}
$dll='.tools\webview2\lib\net462\Microsoft.Web.WebView2'
foreach ($file in @("$dll.Core.dll","$dll.WinForms.dll",'.tools\webview2\build\native\x64\WebView2Loader.dll','.tools\opencode.exe')) {
    $target=Join-Path $OutDir (Split-Path -Leaf $file)
    if (!(Test-Path -LiteralPath $target) -or (Get-FileHash $file).Hash -ne (Get-FileHash $target).Hash) { Copy-Item -LiteralPath $file -Destination $OutDir -Force }
}
Copy-Item .tools\webview2\LICENSE.txt "$OutDir\WebView2-LICENSE.txt" -Force
Get-VerifiedArchive 'https://raw.githubusercontent.com/anomalyco/opencode/v1.19.6/LICENSE' '.tools\OpenCode-license.txt' SHA256 '625F0F619133F89BBBB2ABE37369613DFA1885EBA1E50D02170DEB62BB42CB6B'
Copy-Item .tools\OpenCode-license.txt "$OutDir\OpenCode-LICENSE.txt" -Force
foreach($name in 'index.html','app.js','agenda.js','shelf.js','shelf.css','liquid.js','rain.js','liquid.css','bridge.js','studio.js','transfer.js','style.css','studio.css','hills.svg','prism.svg','ribbon.png','icon.ico','mark.png','onest-cyrillic-wght-normal.woff2','onest-latin-wght-normal.woff2','Onest-LICENSE.txt'){
    Copy-Item -LiteralPath "ui\$name" -Destination "$OutDir\ui" -Force
}
foreach($name in 'diary.js','numbers.js','question.js'){
    Copy-Item -LiteralPath "scripts\$name" -Destination "$OutDir\scripts" -Force
}
$flags=@('/nologo','/resource:updates\verify.txt,CdzUpdateKey','/resource:ui\catalog.js,CdzCatalog','/target:winexe','/platform:x64','/optimize+','/codepage:65001','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll',"/r:$dll.Core.dll","/r:$dll.WinForms.dll","/out:$OutDir\CDZ.exe",'/win32manifest:src\app.manifest')
$flags+='/r:System.IO.Compression.dll'
if (Test-Path ui\icon.ico) { $flags+='/win32icon:ui\icon.ico' }
& $compiler @flags src\*.cs
if ($LASTEXITCODE) {throw 'Compilation failed'}
$program=(Resolve-Path "$OutDir\CDZ.exe").Path
if($OutDir -eq 'dist\3'){
    $shell=New-Object -ComObject WScript.Shell
    $link=$shell.CreateShortcut((Join-Path $PSScriptRoot 'Next.lnk'))
    $link.TargetPath=$program
    $link.WorkingDirectory=Split-Path $program -Parent
    $link.IconLocation="$program,0"
    $link.Description='Письменные задания и тесты МЭШ'
    $link.Save()
}
Write-Output (Resolve-Path "$OutDir\CDZ.exe").Path
