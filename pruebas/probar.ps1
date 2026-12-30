$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot)
try {
    $test = Join-Path $env:TEMP ('Rifapru-' + [Guid]::NewGuid().ToString('N'))
    New-Item -Path $test -ItemType Directory | Out-Null
    foreach($h in 360,720) {
        & .\motor\ffmpeg.exe -loglevel error -f lavfi -i "testsrc2=size=$($h*16/9)x$($h):rate=10:duration=2" -f lavfi -i 'anullsrc=r=44100:cl=stereo:d=2' -c:v libx264 -preset ultrafast -c:a aac -f hls -hls_time 2 "$test\$h.m3u8"
        if ($LASTEXITCODE) { throw 'FFmpeg' }
    }
    & .\motor\ffmpeg.exe -loglevel error -y -i "$test\7200.ts" -c:a copy -vn -f hls -hls_time 2 "$test\audio.m3u8"
    if ($LASTEXITCODE) { throw 'No se pudo separar el audio' }
    & .\motor\ffmpeg.exe -loglevel error -y -i "$test\7200.ts" -c:v copy -an -f hls -hls_time 2 "$test\alta.m3u8"
    if ($LASTEXITCODE) { throw 'No se pudo separar el video' }
    @"
#EXTM3U
#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID="voz",NAME="Español",DEFAULT=YES,AUTOSELECT=YES,LANGUAGE="es",URI="audio.m3u8"
#EXT-X-STREAM-INF:BANDWIDTH=900000,RESOLUTION=640x360
360.m3u8
#EXT-X-STREAM-INF:BANDWIDTH=2500000,RESOLUTION=1280x720,AUDIO="voz",CODECS="avc1.42c01e,mp4a.40.2"
alta.m3u8
"@ | Set-Content -Encoding utf8NoBOM -LiteralPath "$test\demo.m3u8"
    & .\motor\ffmpeg.exe -loglevel error -f lavfi -i 'color=c=navy:s=320x180' -frames:v 1 "$test\imagen.jpg"
    & .\motor\ffmpeg.exe -loglevel error -f lavfi -i 'anullsrc=r=48000:cl=stereo:d=3' -c:a libopus "$test\silencio.opus"
    & .\src\compilar.ps1 -Prueba
    try { & .\Prueba.exe $test }
    finally { Remove-Item -LiteralPath '.\Prueba.exe','.\Prueba.exe.config' }
    if ($LASTEXITCODE) { throw 'Prueba fallida' }
    $audio=Get-ChildItem -LiteralPath $test -Filter '*.mp3' | Select-Object -First 1
    $mp3=& .\motor\ffprobe.exe -v error -show_streams -of json $audio.FullName | ConvertFrom-Json
    if($mp3.streams[0].bit_rate -ne 128000){throw 'Bitrate MP3 incorrecto'}
    foreach($i in 0..5){
        $file=Get-ChildItem -LiteralPath "$test\media$i" -File | Where-Object { $_.Name -match '^video\.(mp3|m4a|opus|mp4|mkv)$' } | Select-Object -First 1
        $result=& .\motor\ffprobe.exe -v error -show_format -show_streams -of json $file.FullName | ConvertFrom-Json
        if([Math]::Abs([double]$result.format.duration-1) -gt 0.1){throw "Duración incorrecta en $i"}
        if($i -lt 4){
            $tags=if($i -eq 0 -or $i -eq 3){$result.streams[0].tags}else{$result.format.tags}
            if($tags.title -ne 'Uno = #1' -or $tags.artist -ne 'Prueba' -or $tags.album -ne 'Álbum de prueba' -or $tags.track -ne 4 -or $result.streams.codec_name -notcontains 'mjpeg'){ $tags;throw "Metadatos o carátula incorrectos en $i" }
            $sub=Get-ChildItem -Path "$test\media$i\video.es.*" | Get-Content -Raw
            if($sub -notmatch '00:00[.,]500'){throw "Tiempos incorrectos en $i"}
        }elseif ($result.streams.codec_type -notcontains 'subtitle'){throw 'Falta la pista de subtítulos'}
    }
    Write-Host 'OK: MP3 128 kb/s, audio original, Opus, M4A, álbum, carátula, recorte y subtítulos'
    $heights = foreach ($file in (Get-ChildItem -LiteralPath $test -Filter '*.mp4')) {
        $media = & .\motor\ffprobe.exe -v error -show_entries stream=codec_type,height -of json $file.FullName | ConvertFrom-Json
        if ($media.streams.codec_type -notcontains 'audio') { throw 'Sin audio' }
        $data = Get-Content -Raw -LiteralPath ([IO.Path]::ChangeExtension($file.FullName,'.json')) | ConvertFrom-Json
        $video = $media.streams | Where-Object codec_type -eq video
        if ($data.video.height -ne $video.height) { throw 'Resolución incorrecta en JSON' }
        $video.height
    }
    if (($heights | Sort-Object) -join ',' -ne '360,720') { throw 'Resolución incorrecta' }
    Write-Host 'OK: 360p y 720p con audio y JSON'
} finally { Pop-Location }
