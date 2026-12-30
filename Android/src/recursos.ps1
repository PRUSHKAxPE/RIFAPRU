Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path '..\Rifapru.exe').Path))
$land=$assembly.GetType('Paisaje').GetMethod('Ilustracion').Invoke($null,$null)
$stream=$assembly.GetManifestResourceStream('Rifapru.ico')
try {
    $ico=[Windows.Media.Imaging.IconBitmapDecoder]::new($stream,'PreservePixelFormat','OnLoad')
    $logo=$ico.Frames | Sort-Object PixelWidth -Descending | Select-Object -First 1
} finally { $stream.Dispose() }
New-Item -ItemType Directory -Force -Path 'res\drawable-nodpi' | Out-Null
function Export-RifapruAsset($name,$picture) {
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($picture))
    $stream=[IO.File]::Create((Join-Path (Get-Location) "res\drawable-nodpi\$name.png"))
    try { $encoder.Save($stream) } finally { $stream.Dispose() }
}
Export-RifapruAsset 'logo' $logo
$visual=[Windows.Media.DrawingVisual]::new()
$dc=$visual.RenderOpen()
$dc.DrawRectangle($land,$null,[Windows.Rect]::new(0,0,1540,1084))
$dc.Close()
$bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new(1540,1084,96,96,[Windows.Media.PixelFormats]::Pbgra32)
$bitmap.Render($visual)
Export-RifapruAsset 'landscape' $bitmap
