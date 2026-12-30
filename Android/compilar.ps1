param([switch]$SoloEmulador)
$ErrorActionPreference='Stop'
$ProgressPreference='SilentlyContinue'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$cache=Join-Path $env:LOCALAPPDATA 'Rifapru-Android'
$env:JAVA_HOME='C:\Program Files\Android\Android Studio\jbr'
$env:Path="$env:JAVA_HOME\bin;"+$env:Path
$sdk=Join-Path $env:LOCALAPPDATA 'Android\Sdk'
$bt=Join-Path $sdk 'build-tools\36.0.0'
$platform=Join-Path $sdk 'platforms\android-36\android.jar'
$build=Join-Path $cache ('build-'+[guid]::NewGuid().ToString('N').Substring(0,8))
$abis=if ($SoloEmulador){@('x86_64')}else{@('arm64-v8a','armeabi-v7a','x86_64')}
function RequireSuccess([string]$step) { if ($LASTEXITCODE -ne 0){throw "Falló $step ($LASTEXITCODE)"} }
function Get-AndroidComponent([string]$file,[string]$url,[string]$sha) {
    $path=Join-Path $cache $file
    if(!(Test-Path -LiteralPath $path)){Invoke-WebRequest $url -OutFile $path -TimeoutSec 300}
    if((Get-FileHash -LiteralPath $path).Hash -ne $sha){throw "No coincide la suma de $file"}
}
Push-Location $PSScriptRoot
try {
    New-Item -ItemType Directory -Force -Path "$build\classes","$build\dex","$build\gen","$build\assets","$PSScriptRoot\APK" | Out-Null
    $base='https://repo.maven.apache.org/maven2/io/github/junkfood02/youtubedl-android'
    Get-AndroidComponent 'library-0.18.1.aar' "$base/library/0.18.1/library-0.18.1.aar" '579B5FB480892B1ABC2B218C2089699D52759CC8D7BA256BF876453F0365FAEF'
    Get-AndroidComponent 'ffmpeg-0.18.1.aar' "$base/ffmpeg/0.18.1/ffmpeg-0.18.1.aar" '0A87FFA6CF912B0FE76C1A99B9107F543EE2F247935FAE2C71F0822EB7BC5F49'
    Get-AndroidComponent 'yt-dlp' 'https://github.com/yt-dlp/yt-dlp/releases/download/2026.12.12/yt-dlp' '64dc23fcd1838b1c085d20b4e60c63add7d8847f93348f58f28dc91ddf9a07cf'
    Copy-Item -LiteralPath "$cache\yt-dlp" -Destination "$build\assets\yt-dlp"
    Copy-Item -LiteralPath '.\src\media.py' -Destination "$build\assets\media.py"
    Copy-Item -LiteralPath '.\LICENCIAS.txt' -Destination "$build\assets\LICENCIAS.txt"
    Copy-Item -LiteralPath '..\motor\FFmpeg-LICENSE.txt' -Destination "$build\assets\GPL.txt"
    & "$bt\aapt2.exe" compile --dir res -o "$build\res.zip"
    RequireSuccess 'aapt2 compile'
    & "$bt\aapt2.exe" link -I $platform --manifest AndroidManifest.xml -A "$build\assets" -o "$build\base.apk" --java "$build\gen" "$build\res.zip"
    RequireSuccess 'aapt2 link'
    $src=Get-ChildItem "$PSScriptRoot\src","$build\gen" -Recurse -Filter *.java | Select-Object -ExpandProperty FullName
    & javac -encoding UTF-8 -source 17 -target 17 -Xlint:-options -classpath "$platform;$bt\core-lambda-stubs.jar" -d "$build\classes" $src
    RequireSuccess 'javac'
    & jar cf "$build\classes.jar" -C "$build\classes" .
    RequireSuccess 'jar'
    & "$bt\d8.bat" --release --min-api 29 --lib $platform --output "$build\dex" "$build\classes.jar"
    RequireSuccess 'D8'
    $apk=[IO.Compression.ZipFile]::Open("$build\base.apk",'Update')
    try {
        [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($apk,"$build\dex\classes.dex",'classes.dex') | Out-Null
        foreach($lib in 'library','ffmpeg') {
            $aar=[IO.Compression.ZipFile]::OpenRead("$cache\$lib-0.18.1.aar")
            try {
                foreach($bin in $aar.Entries) {
                    if($bin.FullName -notmatch '^jni/([^/]+)/(lib.+\.so)$' -or $abis -notcontains $Matches[1]) {continue}
                    $abi=$Matches[1]; $file=$Matches[2]
                    $isBundle=$file.EndsWith('.zip.so')
                    $entry=if($isBundle){$apk.CreateEntry("assets/$abi/$file",'NoCompression')}else{$apk.CreateEntry("lib/$abi/$file",'Optimal')}
                    $inStream=$bin.Open(); $outStream=$entry.Open()
                    try { $inStream.CopyTo($outStream) } finally { $inStream.Dispose(); $outStream.Dispose() }
                    if($isBundle) {
                        $memory=[IO.MemoryStream]::new()
                        $inputZip=$bin.Open()
                        try {$inputZip.CopyTo($memory)} finally {$inputZip.Dispose()}
                        $memory.Position=0
                        $zip=[IO.Compression.ZipArchive]::new($memory)
                        $links=$apk.CreateEntry("assets/$abi/$file.links")
                        $writer=[IO.StreamWriter]::new($links.Open(),[Text.UTF8Encoding]::new($false))
                        try {
                            foreach($ln in $zip.Entries) {
                                if(($ln.ExternalAttributes -shr 16 -band 0xf000) -eq 0xa000){$writer.WriteLine($ln.FullName)}
                            }
                        } finally {$writer.Dispose(); $zip.Dispose()}
                    }
                }
            } finally { $aar.Dispose() }
        }
    } finally { $apk.Dispose() }
    & "$bt\zipalign.exe" -f -P 16 4 "$build\base.apk" "$build\aligned.apk"
    RequireSuccess 'zipalign'
    $keys=Join-Path $env:USERPROFILE '.android\rifapru'
    New-Item -ItemType Directory -Path $keys -Force | Out-Null
    $ks=Join-Path $keys 'rifapru.p12'
    $pw=Join-Path $keys 'signing.dpapi'
    if(!(Test-Path $pw)){
        if(Test-Path $ks){throw 'Falta la contraseña local de firma. No se ha reemplazado la clave.'}
        $bytes=[Security.Cryptography.RandomNumberGenerator]::GetBytes(36)
        $secure=ConvertTo-SecureString ([Convert]::ToBase64String($bytes)) -AsPlainText -Force
        ConvertFrom-SecureString $secure | Set-Content -LiteralPath $pw -Encoding ascii
    }
    $secret=Get-Content -LiteralPath $pw | ConvertTo-SecureString
    $env:RIFAPRU_SIGN=[Net.NetworkCredential]::new('',$secret).Password
    if(!(Test-Path $ks)){
        & keytool -genkeypair -keystore $ks -storetype PKCS12 -storepass:env RIFAPRU_SIGN -alias rifapru -keyalg RSA -keysize 3072 -validity 10000 -dname "CN=Rifapru, O=Rifapru" -noprompt
        RequireSuccess 'keytool'
    }
    $output=if($SoloEmulador){"$cache\emulador.apk"}else{"$PSScriptRoot\APK\Rifapru-1.2.0.apk"}
    & "$bt\apksigner.bat" sign --ks $ks --ks-key-alias rifapru --ks-pass env:RIFAPRU_SIGN --v4-signing-enabled false --out $output "$build\aligned.apk"
    RequireSuccess 'apksigner'
    & "$bt\apksigner.bat" verify --verbose --print-certs $output
    RequireSuccess 'verificación de firma'
    & "$bt\zipalign.exe" -c -P 16 4 $output
    RequireSuccess 'alineación'
    Get-Item -LiteralPath $output | Format-List Name,Length
    Get-FileHash -LiteralPath $output | Format-List Hash
} finally {
    $env:RIFAPRU_SIGN=$null
    Pop-Location
}
