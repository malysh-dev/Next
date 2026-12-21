param([switch]$Catalog,[switch]$ReserveOnly,[switch]$ExamOnly)
$ErrorActionPreference='Stop'
Set-Location (Split-Path $PSScriptRoot -Parent)
& .\tests\updates.ps1
& .\build.ps1 -OutDir 'artifacts\test'
$compiler="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$flags=@('/nologo','/resource:updates\verify.txt,CdzUpdateKey','/resource:ui\catalog.js,CdzCatalog','/target:exe','/platform:x64','/codepage:65001','/r:System.Drawing.dll','/r:System.Core.dll','/r:System.Web.Extensions.dll','/r:System.Security.dll')
& $compiler @flags /d:TESTS /out:.tools\Checks.exe src\Data.cs src\Models.cs src\Cloud.cs src\Notes.cs src\Books.cs src\Shelf.cs src\Diagrams.cs src\Literature.cs tests\Checks.cs
if($LASTEXITCODE){throw 'Checks compilation failed'}
$flags+='/r:System.IO.Compression.dll'
if($Catalog){& .\.tools\Checks.exe --catalog}else{& .\.tools\Checks.exe}
if($LASTEXITCODE){throw 'Unit tests failed'}
& $compiler @flags /d:TESTS /r:System.Windows.Forms.dll /r:artifacts\test\Microsoft.Web.WebView2.Core.dll /r:artifacts\test\Microsoft.Web.WebView2.WinForms.dll /out:artifacts\test\Integration.exe src\*.cs tests\Integration.cs tests\Studio.cs
if($LASTEXITCODE){throw 'WebView tests compilation failed'}
Copy-Item tests/clip.webm artifacts/test/clip.webm -Force
$integrationArgs=@('--background')
if($ExamOnly){$integrationArgs+='--exam-only'}
if($ReserveOnly){$integrationArgs+='--reserve-only'}
& .\artifacts\test\Integration.exe @integrationArgs
if($LASTEXITCODE){throw 'Integration tests failed'}
