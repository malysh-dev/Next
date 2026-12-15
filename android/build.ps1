param(
    [string]$Sdk=$env:ANDROID_SDK_ROOT,
    [string]$Jdk=$env:JAVA_HOME,
    [string]$OutFile="dist\3-android\CDZ-Android.apk",
    [switch]$TestMode,
    [switch]$NextFixture,
    [switch]$WithUpdate
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path (Join-Path $PSScriptRoot '..')).Path
Set-Location -LiteralPath $root
$private=Join-Path $env:LOCALAPPDATA 'CdzBuild'
if(!$Sdk){$Sdk=if($env:ANDROID_HOME){$env:ANDROID_HOME}else{Join-Path $private 'android-sdk'}}
if(!$Jdk){$Jdk=Join-Path $root '.tools\android\jdk'}
$platform=Join-Path $Sdk 'platforms\android-35\android.jar'
$bt=Join-Path $Sdk 'build-tools\35.0.0'
if(!(Test-Path -LiteralPath $platform) -or !(Test-Path -LiteralPath "$bt\aapt2.exe") -or !(Test-Path -LiteralPath "$Jdk\bin\javac.exe")){
    throw 'Install JDK 21, Android SDK Platform 35 and Android Build Tools 35.0.0. Specify -Jdk and -Sdk if needed.'
}
$stage=Join-Path $private ("compile-"+[guid]::NewGuid().ToString('N'))
if(($NextFixture -or $WithUpdate) -and (!$TestMode -or ($NextFixture -and $WithUpdate))){throw 'Update fixtures require a separate mock package'}
if($TestMode){$OutFile=if($NextFixture){'artifacts\android\CDZ-Test-Next.apk'}else{'artifacts\android\CDZ-Test.apk'}}
$dest=[IO.Path]::GetFullPath((Join-Path $root $OutFile))
New-Item $stage,"$stage\assets","$stage\classes","$stage\dex","$stage\gen",(Split-Path $dest -Parent) -ItemType Directory -Force | Out-Null
function Invoke-BuildTool([string]$program,[string[]]$params){
    & $program @params
    if($LASTEXITCODE){throw "Android build failed ($program, exit $LASTEXITCODE)"}
}
function Save-Utf8File($path,$text){[IO.File]::WriteAllText($path,$text,(New-Object System.Text.UTF8Encoding($false)))}
$src=Join-Path $PSScriptRoot 'app\src\main'
$store=Join-Path $private 'signing'
$key=Join-Path $store 'cdz-release.p12'
$pass=Join-Path $store 'cdz-release.protected'
$java=Join-Path $Jdk 'bin\java.exe'
if($TestMode){$key=Join-Path $store 'cdz-test.p12';$pass=Join-Path $store 'cdz-test.protected'}
try{
    $manifest=[IO.File]::ReadAllText("$src\AndroidManifest.xml")
    if($TestMode){$manifest=$manifest.Replace('package="dev.malysh.cdz"','package="dev.malysh.cdz.mock"')}
    if($WithUpdate -or $NextFixture){
        $code=1+[int]([regex]::Match($manifest,'versionCode="(\d+)"').Groups[1].Value)
        $version='{0}.{1}.{2}' -f [Math]::Floor($code/10000),[Math]::Floor(($code%10000)/100),($code%100)
        if($NextFixture){
            $manifest=$manifest -replace 'versionCode="\d+"',("versionCode="+'"'+$code+'"')
            $manifest=$manifest -replace 'versionName="[^"]+"',("versionName="+'"'+$version+'"')
        }
    }
    Save-Utf8File "$stage\AndroidManifest.xml" $manifest
    Copy-Item -LiteralPath "$root\updates\verify.txt" -Destination "$stage\assets\verify.txt"
    Copy-Item -LiteralPath "$src\res" -Destination "$stage\res" -Recurse
    if($TestMode){
        $testValues=[IO.File]::ReadAllText("$stage\res\values\resources.xml").Replace('>Next<','>Next Тест<')
        Save-Utf8File "$stage\res\values\resources.xml" $testValues
    }
    foreach($name in 'app.js','agenda.js','catalog.js','shelf.js','shelf.css','liquid.js','rain.js','liquid.css','bridge.js','studio.js','transfer.js','style.css','studio.css','hills.svg','prism.svg','ribbon.png','mark.png','onest-cyrillic-wght-normal.woff2','onest-latin-wght-normal.woff2','Onest-LICENSE.txt'){
        Copy-Item -LiteralPath "ui\$name" "$stage\assets"
    }
    # Keep assets flat. Some Windows versions of aapt2 encode nested filenames
    # with a backslash, which does not resolve through Android AssetManager.
    foreach($name in 'diary','question','numbers'){Copy-Item -LiteralPath "scripts\$name.js" "$stage\assets\scan-$name.txt"}
    foreach($name in 'library.js','mobile.js'){Copy-Item -LiteralPath "$src\assets\$name" "$stage\assets"}
    $head=[IO.File]::ReadAllText("$root\ui\index.html")
    $extra='<script src="catalog.js" defer></script><script src="library.js" defer></script><script src="mobile.js" defer></script>'
    if($TestMode){
        Copy-Item -LiteralPath "$root\tests\mobile-demo.js" "$stage\assets"
        if($WithUpdate){
            $next=Get-Item -LiteralPath "$root\artifacts\android\CDZ-Test-Next.apk"
            $badging=& "$bt\aapt2.exe" dump badging $next.FullName
            if($LASTEXITCODE -or !$badging[0].StartsWith("package: name='dev.malysh.cdz.mock' versionCode='$code' versionName='$version' ")){throw 'Build the next mock APK first'}
            $digest=(Get-FileHash -LiteralPath $next.FullName).Hash.ToLowerInvariant()
            $testKey=[Security.Cryptography.RSA]::Create(3072)
            try{
                $body=(@('CDZ Update 1',"version=$version",("windows=10485760 "+('0'*64)),"android=$($next.Length) $digest") -join [char]10)+[char]10
                $signature=$testKey.SignData([Text.Encoding]::ASCII.GetBytes($body),[Security.Cryptography.HashAlgorithmName]::SHA256,[Security.Cryptography.RSASignaturePadding]::Pkcs1)
                Save-Utf8File "$stage\assets\verify.txt" ([Convert]::ToBase64String($testKey.ExportParameters($false).Modulus))
                Save-Utf8File "$stage\assets\test-update.txt" ($body+'signature='+[Convert]::ToBase64String($signature)+[char]10)
                Copy-Item -LiteralPath $next.FullName "$stage\assets\test-update.apk"
            }finally{$testKey.Dispose()}
        }
        Invoke-BuildTool 'node' @("$root\tests\reader.cjs","$stage\assets\reader-sample.txt")
        $extra='<script src="mobile-demo.js" defer></script>'+$extra
    }
    Save-Utf8File "$stage\assets\index.html" $head.Replace('<script src="app.js"',$extra+'<script src="app.js"')
    Invoke-BuildTool "$bt\aapt2.exe" @('compile','--dir',"$stage\res",'-o',"$stage\res.zip")
    Invoke-BuildTool "$bt\aapt2.exe" @('link','-o',"$stage\base.apk",'-I',$platform,'--manifest',"$stage\AndroidManifest.xml",'--java',"$stage\gen",'--custom-package','dev.malysh.cdz','-A',"$stage\assets",'--no-auto-version',"$stage\res.zip")
    Copy-Item -LiteralPath "$src\java" "$stage\java" -Recurse
    $sources=Get-ChildItem "$stage\java","$stage\gen" -Filter '*.java' -Recurse -File | Select-Object -ExpandProperty FullName
    Invoke-BuildTool "$Jdk\bin\javac.exe" (@('-J-Dfile.encoding=UTF-8','-encoding','UTF-8','-g:none','-source','8','-target','8','-Xlint:-options','-bootclasspath',"$platform;$bt\core-lambda-stubs.jar",'-d',"$stage\classes")+$sources)
    Invoke-BuildTool "$Jdk\bin\jar.exe" @('cf',"$stage\code.jar",'-C',"$stage\classes",'.')
    Invoke-BuildTool $java @('-cp',"$bt\lib\d8.jar",'com.android.tools.r8.D8','--release','--min-api','26','--lib',$platform,'--output',"$stage\dex","$stage\code.jar")
    Invoke-BuildTool "$Jdk\bin\jar.exe" @('uf',"$stage\base.apk",'-C',"$stage\dex",'classes.dex')
    Invoke-BuildTool "$bt\zipalign.exe" @('-f','-P','16','4',"$stage\base.apk","$stage\ready.apk")
    New-Item $store -ItemType Directory -Force | Out-Null
    if(!(Test-Path -LiteralPath $pass)){
        if(Test-Path -LiteralPath $key){throw 'Restore the original signing password in the Windows profile.'}
        $rng=[Security.Cryptography.RandomNumberGenerator]::Create()
        $random=New-Object byte[] 36
        $rng.GetBytes($random);$rng.Dispose()
        $secret=ConvertTo-SecureString -String ([Convert]::ToBase64String($random)) -AsPlainText -Force
        ConvertFrom-SecureString $secret | Set-Content -LiteralPath $pass -Encoding Ascii
    }
    $sec=Get-Content -LiteralPath $pass | ConvertTo-SecureString
    $env:CDZ_SIGN_PASS=(New-Object System.Management.Automation.PSCredential('release',$sec)).GetNetworkCredential().Password
    if(!(Test-Path -LiteralPath $key)){
        Invoke-BuildTool "$Jdk\bin\keytool.exe" @('-genkeypair','-keystore',$key,'-alias','release','-keyalg','RSA','-keysize','3072','-validity','11000','-storetype','PKCS12','-storepass:env','CDZ_SIGN_PASS','-dname','CN=CDZ','-noprompt')
    }
    Invoke-BuildTool $java @('-jar',"$bt\lib\apksigner.jar",'sign','--ks',$key,'--ks-key-alias','release','--ks-pass','env:CDZ_SIGN_PASS','--v4-signing-enabled','false','--out',"$stage\final.apk","$stage\ready.apk")
    Remove-Item Env:\CDZ_SIGN_PASS -ErrorAction SilentlyContinue
    Invoke-BuildTool $java @('-jar',"$bt\lib\apksigner.jar",'verify','--verbose',"$stage\final.apk")
    Invoke-BuildTool "$bt\zipalign.exe" @('-c','-P','16','4',"$stage\final.apk")
    $package=[IO.Compression.ZipFile]::OpenRead("$stage\final.apk")
    try{
        if($package.Entries.FullName -match '\\'){throw 'Invalid APK path separator'}
        if(!$TestMode -and ($package.GetEntry('assets/mobile-demo.js') -or $package.GetEntry('assets/reader-sample.txt') -or $package.Entries.FullName -match 'test-update')){throw 'Test data in release'}
        foreach($file in (Get-ChildItem -LiteralPath "$stage\assets" -File)){
            $entry=$package.GetEntry('assets/'+$file.Name)
            if(!$entry){throw "Missing Android asset: $($file.Name)"}
            $stream=$entry.Open()
            try{
                if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw "Invalid asset: $($file.Name)"}
            }finally{$stream.Dispose()}
        }
    }finally{$package.Dispose()}
    Copy-Item -LiteralPath "$stage\final.apk" -Destination $dest -Force
    Get-FileHash -LiteralPath $dest -Algorithm SHA256
}finally{
    Remove-Item Env:\CDZ_SIGN_PASS -ErrorAction SilentlyContinue
    $resolved=(Resolve-Path -LiteralPath $stage).Path
    if((Split-Path $resolved -Parent) -eq (Resolve-Path -LiteralPath $private).Path -and (Split-Path $resolved -Leaf) -match '^compile-[0-9a-f]{32}$'){
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
