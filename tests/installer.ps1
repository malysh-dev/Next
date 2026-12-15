param([string]$Build=(Join-Path $PSScriptRoot '..\artifacts\windows'))
$ErrorActionPreference='Stop'
# Registry, desktop and user-profile assertions run only on a fresh disposable runner.
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows') {
    throw 'Run this test on a fresh GitHub-hosted Windows runner'
}
$Build=(Resolve-Path -LiteralPath $Build).Path
$installer=Join-Path $Build 'CDZ-Setup.exe'
$payload=Get-Content -LiteralPath (Join-Path $Build 'manifest.json') -Raw | ConvertFrom-Json
$target=Join-Path $env:LOCALAPPDATA 'Programs\CDZ'
$app=Join-Path $target 'CDZ.exe'
$programs=Join-Path ([Environment]::GetFolderPath('Programs')) 'ЦДЗ.lnk'
$desktop=Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'ЦДЗ.lnk'
$profilePath=Join-Path $env:LOCALAPPDATA 'CdzDesk'
$probe=Join-Path $profilePath 'empty-test-profile.txt'
$uninstall='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\{BC314B7C-977F-4F29-9543-C56DF8ED624F}_is1'
$run='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$quiet=@('/VERYSILENT','/NORESTART','/SUPPRESSMSGBOXES')
foreach ($path in @($uninstall,$target,$programs,$desktop,$profilePath)) {
    if (Test-Path -LiteralPath $path) {throw 'Expected an empty test computer'}
}
function Test-CdzInstallation {
    if (!(Test-Path -LiteralPath $uninstall) -or !(Test-Path -LiteralPath $app)) {throw 'Missing registration'}
    # Read the original Unicode shell item even on English-language Windows.
    # WScript.Shell.CreateShortcut can return an empty shortcut for a Cyrillic file name.
    $shell=New-Object -ComObject Shell.Application
    foreach ($link in @($programs,$desktop)) {
        $parent=Split-Path -Parent $link
        $name=Split-Path -Leaf $link
        if (!(Test-Path -LiteralPath $link -PathType Leaf)) {
            Get-Content -LiteralPath (Join-Path $Build 'setup.log') | Select-String 'shortcut|[.]lnk'
            throw "Missing shortcut $link"
        }
        $item=$shell.NameSpace($parent).ParseName($name)
        $actual=[Environment]::ExpandEnvironmentVariables([string]$item.GetLink.Path)
        if (!$item.IsLink -or $actual -ne $app -or $item.GetLink.Arguments) {
            throw "Invalid shortcut $link. Expected $app, got '$actual'"
        }
        Write-Output "Verified shortcut $link"
    }
    foreach ($file in $payload) {
        $path=Join-Path $target $file.name
        if ((Get-FileHash -LiteralPath $path).Hash -ne $file.hash) {throw "Mismatch after installation of $($file.name)"}
    }
    if ((Get-ItemProperty -LiteralPath $run -Name 'CdzDesk' -ErrorAction SilentlyContinue).CdzDesk) {throw 'Autostart must remain disabled'}
    if ((Get-ItemProperty -LiteralPath $uninstall).DisplayVersion+'.0' -ne (Get-Item -LiteralPath $app).VersionInfo.FileVersion) {throw 'Incorrect version'}
    Write-Output "Verified $($payload.Count) files, Windows registration and both shortcuts"
}
function Install-CdzOnRunner([string]$Path) {
    $p=Start-Process -FilePath $Path -ArgumentList ($quiet+@('/SP-','/TASKS=desktopicon',('/LOG="'+$Build+'\setup.log"'))) -WindowStyle Hidden -Wait -PassThru
    if($p.ExitCode){throw "Setup returned $($p.ExitCode)"}
}
# Bootstrap with the public version that first shipped automatic updates.
$initial=Join-Path $env:RUNNER_TEMP 'CDZ-Setup-3.2.0.exe'
$origin='https://github.com/malysh-dev/CDZ/releases/download/v3.2.0/CDZ-Setup.exe'
& curl.exe -q -fsSL --proto '=https' --proto-redir '=https' --retry 2 --connect-timeout 25 --max-time 180 -o $initial $origin
if($LASTEXITCODE -or (Get-FileHash -LiteralPath $initial).Hash -ne '55bd3e450d354ba57bd55346a53a3b0052ab95db47b5e7406b7bba8a642cc159'){throw 'Check the original public setup'}
Install-CdzOnRunner $initial
if((Get-Item -LiteralPath $app).VersionInfo.FileVersion -ne '3.2.0.0'){throw 'Previous version missing'}
Write-Output 'Verified installed public version 3.2.0'
$null=New-Item -ItemType Directory -Path $profilePath
'fixture' | Set-Content -LiteralPath $probe
& (Join-Path $PSScriptRoot 'updates.ps1') -RunnerInstall
Test-CdzInstallation
if ((Get-Content -LiteralPath $probe -Raw).Trim() -ne 'fixture') {throw 'Upgrade changed the profile'}
Write-Output ("Verified upgrade from 3.2.0 to "+(Get-ItemProperty -LiteralPath $uninstall).DisplayVersion)
function Uninstall-CdzOnRunner {
    $remove=Join-Path $target 'unins000.exe'
    if (!(Test-Path -LiteralPath $remove)) {throw 'Missing uninstaller'}
    $p=Start-Process -FilePath $remove -ArgumentList $quiet -WindowStyle Hidden -PassThru -Wait
    if ($p.ExitCode) {throw "Uninstall returned $($p.ExitCode)"}
    foreach ($path in @($app,$uninstall,$programs,$desktop)) {
        if (Test-Path -LiteralPath $path) {throw 'Uninstall did not remove the program'}
    }
    if ((Get-Content -LiteralPath $probe -Raw).Trim() -ne 'fixture') {throw 'Uninstall changed the profile'}
}
Uninstall-CdzOnRunner
Install-CdzOnRunner $installer
Test-CdzInstallation
Uninstall-CdzOnRunner
Write-Output 'PASS Windows setup, upgrade and removal. User data retained.'
