param([switch]$RunnerInstall)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$dir=Join-Path $root ('artifacts\update-fixture-'+[guid]::NewGuid().ToString('N'))
$null=New-Item $dir -ItemType Directory
$exe=Join-Path $dir 'CDZ-Setup.exe'
$options=@()
if($RunnerInstall){
    if($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted' -or $env:RUNNER_OS -ne 'Windows'){throw 'Only on a disposable GitHub runner'}
    $setup=Join-Path $root 'artifacts\windows\CDZ-Setup.exe'
    Copy-Item -LiteralPath $setup -Destination $exe
    $version=(Get-Item -LiteralPath $exe).VersionInfo.ProductVersion.Trim()
    $options+=@('--runner-install')
}else{
    $file=[IO.File]::Open($exe,[IO.FileMode]::CreateNew)
    try{$file.SetLength(10MB)}finally{$file.Dispose()}
    $version='3.3.12'
}
$bytes=(Get-Item -LiteralPath $exe).Length
$hash=(Get-FileHash -LiteralPath $exe).Hash.ToLowerInvariant()
$body=(@('CDZ Update 1',"version=$version","windows=$bytes $hash",("android=1048576 "+('0'*64))) -join [char]10)+[char]10
$fixture=[Security.Cryptography.RSA]::Create(3072)
$encoding=[Text.Encoding]::ASCII
try{
    $sig=$fixture.SignData($encoding.GetBytes($body),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
    [IO.File]::WriteAllText("$dir\verify.txt",[Convert]::ToBase64String($fixture.ExportParameters($false).Modulus),$encoding)
    [IO.File]::WriteAllText("$dir\CDZ-Update.txt",$body+'signature='+[Convert]::ToBase64String($sig)+[char]10,$encoding)
}finally{$fixture.Dispose()}
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $compiler /nologo /target:exe /platform:x64 /codepage:65001 "/resource:$dir\verify.txt,CdzUpdateKey" "/out:$dir\Check.exe" "$root\src\UpdatePackage.cs" "$PSScriptRoot\UpdateChecks.cs"
if($LASTEXITCODE){throw 'Failed update test build'}
& "$dir\Check.exe" $dir @options
if($LASTEXITCODE){throw 'Update verification tests failed'}
