# Run on the release maintainer's Windows machine. Never upload the private key.
[CmdletBinding(DefaultParameterSetName='Sign')]
param(
    [Parameter(ParameterSetName='Init',Mandatory)][switch]$Initialize,
    [Parameter(ParameterSetName='Sign',Mandatory)][string]$AssetDir,
    [Parameter(ParameterSetName='Sign',Mandatory)][ValidatePattern('^[1-9]\d{0,2}\.(0|[1-9]\d?)\.(0|[1-9]\d?)$')][string]$Version
)
$ErrorActionPreference='Stop'
$root=Join-Path $env:LOCALAPPDATA 'CdzBuild\updates'
$file=Join-Path $root 'signing.protected'
$pub=Join-Path $PSScriptRoot 'verify.txt'
$scope=[Security.Cryptography.DataProtectionScope]::CurrentUser
$rsa=[Security.Cryptography.RSA]::Create(3072)
$encoding=[Text.Encoding]::ASCII
function Get-ReleasePublicKey {
    $parts=$rsa.ExportParameters($false)
    if([Convert]::ToBase64String($parts.Exponent) -cne 'AQAB' -or $parts.Modulus.Length -ne 384){throw 'Expected RSA 3072 and exponent 65537'}
    return [Convert]::ToBase64String($parts.Modulus)
}
try{
    if($Initialize){
        if((Test-Path -LiteralPath $file) -or (Test-Path -LiteralPath $pub)){throw 'Key already present. Do not rotate a released signing key.'}
        $null=New-Item $root -ItemType Directory -Force
        $public=Get-ReleasePublicKey
        $private=$rsa.ExportPkcs8PrivateKey()
        try{
            $protected=[Security.Cryptography.ProtectedData]::Protect($private,$null,$scope)
            $out=[IO.File]::Open($file,[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
            try{$out.Write($protected,0,$protected.Length)}finally{$out.Dispose()}
        }finally{[Array]::Clear($private,0,$private.Length)}
        [IO.File]::WriteAllText($pub,$public+[char]10,$encoding)
        Write-Output 'Update verification key created. Back up the signing credentials privately.'
        return
    }
    if(!(Test-Path -LiteralPath $file)){throw 'Release signing key unavailable for this Windows user'}
    $private=[Security.Cryptography.ProtectedData]::Unprotect([IO.File]::ReadAllBytes($file),$null,$scope)
    try{
        $read=0
        $rsa.ImportPkcs8PrivateKey($private,[ref]$read)
        if($read -ne $private.Length -or (Get-ReleasePublicKey) -cne [IO.File]::ReadAllText($pub).Trim()){throw 'Wrong signing key'}
    }finally{[Array]::Clear($private,0,$private.Length)}
    $folder=(Resolve-Path -LiteralPath $AssetDir).Path
    $exe=Get-Item -LiteralPath (Join-Path $folder 'CDZ-Setup.exe')
    $apk=Get-Item -LiteralPath (Join-Path $folder 'CDZ-Android.apk')
    if($exe.Length -lt 10MB -or $exe.Length -gt 180MB -or $exe.VersionInfo.ProductName.Trim() -cne 'Next' -or $exe.VersionInfo.FileVersion.Trim() -cne "$Version.0"){throw 'Check setup version and size'}
    if($apk.Length -lt 100KB -or $apk.Length -gt 70MB){throw 'APK size invalid'}
    $sdk=$env:ANDROID_SDK_ROOT
    if(!$sdk){$sdk=$env:ANDROID_HOME}
    $bt=Join-Path $sdk 'build-tools\35.0.0'
    $meta=& "$bt\aapt2.exe" dump badging $apk.FullName
    $parts=[version]$Version
    $code=$parts.Major*10000+$parts.Minor*100+$parts.Build
    if($LASTEXITCODE -or !$meta[0].StartsWith("package: name='dev.malysh.cdz' versionCode='$code' versionName='$Version' ")){throw 'Wrong APK package or version'}
    $cert=& "$env:JAVA_HOME\bin\java.exe" -jar "$bt\lib\apksigner.jar" verify --print-certs $apk.FullName
    if($LASTEXITCODE -or "Signer #1 certificate SHA-256 digest: 1a484b1823aa864ac7062fcb0661eb8d768bb966c377264d66a8e2d431d9cdd8" -notin $cert){throw 'Wrong Android certificate'}
    $windows=(Get-FileHash -LiteralPath $exe.FullName).Hash.ToLowerInvariant()
    $android=(Get-FileHash -LiteralPath $apk.FullName).Hash.ToLowerInvariant()
    $body=@('CDZ Update 1',"version=$Version","windows=$($exe.Length) $windows","android=$($apk.Length) $android") -join [char]10
    $body+=[char]10
    $hash=[Security.Cryptography.HashAlgorithmName]::SHA256
    $padding=[Security.Cryptography.RSASignaturePadding]::Pkcs1
    $sig=$rsa.SignData($encoding.GetBytes($body),$hash,$padding)
    if(!$rsa.VerifyData($encoding.GetBytes($body),$sig,$hash,$padding)){throw 'Signing failed'}
    $manifest=$body+'signature='+[Convert]::ToBase64String($sig)+[char]10
    $output=Join-Path $folder 'CDZ-Update.txt'
    [IO.File]::WriteAllText($output,$manifest,$encoding)
    $digest=(Get-FileHash -LiteralPath $output).Hash.ToLowerInvariant()
    $sums=@("$windows  CDZ-Setup.exe","$android  CDZ-Android.apk","$digest  CDZ-Update.txt") -join [char]10
    [IO.File]::WriteAllText((Join-Path $folder 'SHA256SUMS.txt'),$sums+[char]10,$encoding)
    Write-Output "Signed update feed v$Version ($code)."
}finally{$rsa.Dispose()}
