param([string]$Compiler)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
if (!$Compiler) {
    $cmd=Get-Command 'ISCC.exe' -ErrorAction SilentlyContinue
    if ($cmd) { $Compiler=$cmd.Source }
    else {
        $Compiler=@('ProgramFiles(x86)','ProgramFiles','LOCALAPPDATA') |
          ForEach-Object { if ($_ -eq 'LOCALAPPDATA') { Join-Path $env:LOCALAPPDATA 'Programs' } else { [Environment]::GetEnvironmentVariable($_) } } |
          Where-Object { $_ } | ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } |
          Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
    }
}
if (!$Compiler -or !(Test-Path -LiteralPath $Compiler -PathType Leaf)) { throw 'Inno Setup 6.6 or newer is required. Specify -Compiler path\to\ISCC.exe.' }

# The setup program receives only the newly built, allow-listed payload. Never package a development folder.
$build=Join-Path $root 'artifacts\windows'
$payload=Join-Path $build ('payload-'+[guid]::NewGuid().ToString('N'))
$null=New-Item -ItemType Directory -Path $payload
& (Join-Path $root 'build.ps1') -OutDir $payload | Out-Host
$versionInfo=(Get-Item -LiteralPath (Join-Path $payload 'CDZ.exe')).VersionInfo
$version='{0}.{1}.{2}' -f $versionInfo.FileMajorPart,$versionInfo.FileMinorPart,$versionInfo.FileBuildPart
if ($version -notmatch '^\d+\.\d+\.\d+$' -or $versionInfo.FileMajorPart -lt 3) { throw 'Application version is missing' }
$files=Get-ChildItem -LiteralPath $payload -File -Recurse -Force
$hashes=foreach($f in $files){
    $name=$f.FullName.Substring($payload.Length+1)
    if ($name -notmatch '^(CDZ\.exe|opencode\.exe|Microsoft\.Web\.WebView2\.(Core|WinForms)\.dll|WebView2Loader\.dll|(OpenCode|WebView2)-LICENSE\.txt|scripts\\(diary|numbers|question)\.js|ui\\[\w.-]+\.(js|css|html|ico|png|woff2|svg)|ui\\Onest-LICENSE\.txt)$') {
        throw "Unexpected payload file $name"
    }
    [pscustomobject]@{name=$name;hash=(Get-FileHash -LiteralPath $f.FullName).Hash}
}
if ($hashes.Count -lt 30) {throw 'Incomplete Windows payload'}
$hashes | Sort-Object name | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $build 'manifest.json') -Encoding utf8
& $Compiler '/Qp' "/DSourceRoot=$payload" "/DProductVersion=$version" (Join-Path $PSScriptRoot 'setup.iss')
if ($LASTEXITCODE) {throw 'Failed to build CDZ-Setup.exe'}
$setup=Join-Path $build 'CDZ-Setup.exe'
if (!(Test-Path -LiteralPath $setup) -or (Get-Item -LiteralPath $setup).Length -lt 10MB) {throw 'No complete Windows setup'}
Get-FileHash -LiteralPath $setup
