$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
New-Item -ItemType Directory -Force bin,bin\obj | Out-Null
Add-Type -AssemblyName PresentationCore,WindowsBase
[xml]$mark=Get-Content -LiteralPath 'assets\resflip.svg' -Raw -Encoding UTF8
$images=foreach($size in 16,20,24,32,40,48,64,128,256) {
    $visual=[Windows.Media.DrawingVisual]::new()
    $context=$visual.RenderOpen()
    $context.PushTransform([Windows.Media.ScaleTransform]::new($size/64,$size/64))
    foreach($path in $mark.svg.path) {
        $brush=[Windows.Media.SolidColorBrush]::new([Windows.Media.ColorConverter]::ConvertFromString($path.fill))
        $context.DrawGeometry($brush,$null,[Windows.Media.Geometry]::Parse($path.d))
    }
    $context.Pop()
    $context.Close()
    $bitmap=[Windows.Media.Imaging.RenderTargetBitmap]::new($size,$size,96,96,[Windows.Media.PixelFormats]::Pbgra32)
    $bitmap.Render($visual)
    $encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
    $encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bitmap))
    $stream=[IO.MemoryStream]::new()
    $encoder.Save($stream)
    [PSCustomObject]@{Size=$size%256;Data=$stream.ToArray()}
    $stream.Dispose()
}
$writer=[IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\bin\obj\logo.ico"))
try {
    $writer.Write([byte[]]@(0,0,1,0,$images.Count,0))
    $offset=6+16*$images.Count
    foreach($image in $images) {
        $writer.Write([byte[]]@($image.Size,$image.Size,0,0,1,0,32,0))
        $writer.Write([int]$image.Data.Length)
        $writer.Write([int]$offset)
        $offset+=$image.Data.Length
    }
    foreach($image in $images){$writer.Write($image.Data)}
} finally {$writer.Dispose()}
& "$fx\csc.exe" /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /out:bin\obj\Resflip.exe /win32icon:bin\obj\logo.ico /resource:bin\obj\logo.ico,logo.ico /resource:Main.xaml /resource:Strings.txt /r:"$fx\WPF\PresentationCore.dll" /r:"$fx\WPF\PresentationFramework.dll" /r:"$fx\WPF\WindowsBase.dll" /r:System.Xaml.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll Shared.cs Displays.cs Locale.cs Motion.cs ButtonTests.cs App.cs
if($LASTEXITCODE){throw 'Build failed'}
$target="$PSScriptRoot\bin\Resflip.exe"
if(Test-Path -LiteralPath $target) {
    [IO.File]::Replace("$PSScriptRoot\bin\obj\Resflip.exe",$target,[System.Management.Automation.Language.NullString]::Value)
} else {
    Move-Item -LiteralPath "$PSScriptRoot\bin\obj\Resflip.exe" -Destination $target
}
