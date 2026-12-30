param([switch]$Prueba)
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    # El PNG original se conserva intacto. El encuadre muestra la insignia RFP.
    Add-Type -AssemblyName PresentationCore
    $source = [Windows.Media.Imaging.BitmapImage]::new([Uri]::new((Join-Path $PSScriptRoot 'Rifapru.png')))
    $brush = [Windows.Media.ImageBrush]::new($source)
    $brush.ViewboxUnits = 'RelativeToBoundingBox'
    $brush.Viewbox = [Windows.Rect]::new((294/2048),(294/2048),(1460/2048),(1455/2048))
    $brush.Stretch = 'Fill'
    $frames = [ordered]@{}
    foreach ($size in 16,20,24,32,40,48,64,96,128,256) {
        $visual = [Windows.Media.DrawingVisual]::new()
        [Windows.Media.RenderOptions]::SetBitmapScalingMode($visual,'HighQuality')
        $ctx = $visual.RenderOpen()
        $radius = $size * .217
        $ctx.DrawRoundedRectangle($brush,$null,[Windows.Rect]::new(0,0,$size,$size),$radius,$radius)
        $ctx.Close()
        $bitmap = [Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
        $bitmap.Render($visual)
        $encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
        $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
        $ms = [IO.MemoryStream]::new()
        try {
            $encoder.Save($ms)
            $frames.Add($size.ToString(),$ms.ToArray())
        } finally { $ms.Dispose() }
    }
    # Directorio de imágenes ICO. Windows identifica el tamaño 256 con el valor 0.
    $out = [IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'app.ico')))
    try {
        $out.Write([byte[]]@(0,0,1,0,$frames.Count,0))
        $offset = 6 + 16*$frames.Count
        foreach ($key in $frames.Keys) {
            $side = [int]$key % 256
            $out.Write([byte[]]@($side,$side,0,0,1,0,32,0))
            $out.Write([int]$frames[$key].Length)
            $out.Write([int]$offset)
            $offset += $frames[$key].Length
        }
        foreach ($bytes in $frames.Values) { $out.Write([byte[]]$bytes) }
    } finally { $out.Dispose() }

    $framework = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
    $options = @('/nologo','/optimize+','/codepage:65001','/win32icon:app.ico','/resource:app.ico,Rifapru.ico','/resource:Ventana.xaml','/r:System.Xaml.dll,System.Web.Extensions.dll,System.Windows.Forms.dll,System.Net.Http.dll',"/r:$framework\WPF\WindowsBase.dll,$framework\WPF\PresentationCore.dll,$framework\WPF\PresentationFramework.dll",'Motor.cs','App.cs')
    $options += @('/platform:x64','/r:..\motor\Microsoft.Web.WebView2.Core.dll,..\motor\Microsoft.Web.WebView2.Wpf.dll','VisorX.cs')
    $options += @('Interfaz.cs','Paisaje.cs','Multimedia.cs','Opciones.cs','Panel.cs','Actualizador.cs')
    if ($Prueba) {
        Copy-Item -LiteralPath 'Aplicacion.config' -Destination '..\Prueba.exe.config' -Force
        & "$framework\csc.exe" /target:exe /main:Prueba /out:..\Prueba.exe @options ..\pruebas\Prueba.cs
    } else {
        Copy-Item -LiteralPath 'Aplicacion.config' -Destination '..\Rifapru.exe.config' -Force
        & "$framework\csc.exe" /target:winexe '/out:..\Rifapru.exe' @options
    }
    if ($LASTEXITCODE -ne 0) { throw 'Error de compilación' }
} finally { Pop-Location }
