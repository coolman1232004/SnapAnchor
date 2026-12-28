param()

# Regenerate Windows PNG/ICO assets from the original SVG with Windows drawing APIs.
# Run with powershell.exe -STA -File .\packaging\generate-icon-assets.ps1.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase, PresentationCore, System.Drawing
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$assets = Join-Path $repo 'Assets'
[xml]$svg = Get-Content -LiteralPath (Join-Path $assets 'SnapAnchor-icon.svg') -Raw
$culture = [Globalization.CultureInfo]::InvariantCulture

function Number([string]$value) { [double]::Parse($value, $culture) }
function Brush([string]$value) {
    if ($value -eq 'none' -or [string]::IsNullOrWhiteSpace($value)) { return $null }
    if ($value -eq 'url(#tile)') {
        $stops = @($svg.svg.defs.linearGradient.stop)
        $brush = [Drawing.Drawing2D.LinearGradientBrush]::new([Drawing.PointF]::new(2,2), [Drawing.PointF]::new(62,62),
            [Drawing.ColorTranslator]::FromHtml($stops[0].GetAttribute('stop-color')),
            [Drawing.ColorTranslator]::FromHtml($stops[-1].GetAttribute('stop-color')))
        $blend = [Drawing.Drawing2D.ColorBlend]::new($stops.Count)
        $blend.Colors = [Drawing.Color[]]@($stops | ForEach-Object { [Drawing.ColorTranslator]::FromHtml($_.GetAttribute('stop-color')) })
        $blend.Positions = [single[]]@($stops | ForEach-Object { Number $_.GetAttribute('offset') })
        $brush.InterpolationColors = $blend
        return $brush
    }
    return [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml($value))
}

function RenderIcon([int]$size) {
    $bitmap = [Drawing.Bitmap]::new($size, $size, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $drawing = [Drawing.Graphics]::FromImage($bitmap)
    $drawing.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $drawing.PixelOffsetMode = [Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $drawing.Clear([Drawing.Color]::Transparent)
    $drawing.ScaleTransform($size / 64.0, $size / 64.0)
    foreach ($node in $svg.svg.ChildNodes) {
        if ($node.LocalName -notin @('rect','path')) { continue }
        $path = [Drawing.Drawing2D.GraphicsPath]::new()
        $fill = Brush $node.fill
        $pen = $null
        if ($node.LocalName -eq 'rect') {
            $x = Number $node.x; $y = Number $node.y
            $width = Number $node.width; $height = Number $node.height; $diameter = 2 * (Number $node.rx)
            $path.AddArc($x, $y, $diameter, $diameter, 180, 90)
            $path.AddArc($x + $width - $diameter, $y, $diameter, $diameter, 270, 90)
            $path.AddArc($x + $width - $diameter, $y + $height - $diameter, $diameter, $diameter, 0, 90)
            $path.AddArc($x, $y + $height - $diameter, $diameter, $diameter, 90, 90)
            $path.CloseFigure()
        }
        elseif ($node.LocalName -eq 'path') {
            $geometry = [Windows.Media.Geometry]::Parse($node.d).GetFlattenedPathGeometry(0.02, [Windows.Media.ToleranceType]::Absolute)
            foreach ($figure in $geometry.Figures) {
                $path.StartFigure()
                $point = [Drawing.PointF]::new($figure.StartPoint.X, $figure.StartPoint.Y)
                foreach ($segment in $figure.Segments) {
                    $points = if ($segment -is [Windows.Media.LineSegment]) { @($segment.Point) } else { @($segment.Points) }
                    foreach ($next in $points) {
                        $end = [Drawing.PointF]::new($next.X, $next.Y)
                        $path.AddLine($point, $end)
                        $point = $end
                    }
                }
                if ($figure.IsClosed) { $path.CloseFigure() }
            }
            if ($node.HasAttribute('stroke')) {
                $pen = [Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml($node.stroke), (Number $node.GetAttribute('stroke-width')))
                $pen.StartCap = [Drawing.Drawing2D.LineCap]::Round
                $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
                $pen.LineJoin = [Drawing.Drawing2D.LineJoin]::Round
            }
        }
        if ($node.HasAttribute('transform')) {
            if ($node.transform -notmatch '^rotate\(([-\d.]+) ([-\d.]+) ([-\d.]+)\)$') { throw 'Unsupported SVG transform' }
            $matrix = [Drawing.Drawing2D.Matrix]::new()
            $matrix.RotateAt((Number $Matches[1]), [Drawing.PointF]::new((Number $Matches[2]), (Number $Matches[3])))
            $path.Transform($matrix); $matrix.Dispose()
        }
        if ($fill) { $drawing.FillPath($fill, $path); $fill.Dispose() }
        if ($pen) { $drawing.DrawPath($pen, $path); $pen.Dispose() }
        $path.Dispose()
    }
    if ($bitmap.GetPixel([int]($size / 2), [int]($size / 2)).A -eq 0) { throw "The $size px icon rendered empty." }
    $stream = [IO.MemoryStream]::new()
    $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png)
    $bytes = $stream.ToArray()
    $stream.Dispose(); $drawing.Dispose(); $bitmap.Dispose()
    return ,$bytes
}

$frames = @{}
foreach ($size in @(16,20,24,32,40,48,64,96,128,256,512)) { $frames[$size] = RenderIcon $size }
foreach ($name in @('SnapAnchor-icon-512.png','SnapAnchor-icon.png','SnapAnchor-icon-source.png')) {
    [IO.File]::WriteAllBytes((Join-Path $assets $name), $frames[512])
}
[IO.File]::WriteAllBytes((Join-Path $assets 'SnapAnchor-tray-icon-preview.png'), $frames[16])
[IO.File]::WriteAllBytes((Join-Path $assets 'SnapAnchor-exe-icon-preview.png'), $frames[48])

# DIB frames keep small shell/tray icons compatible with Win32 icon consumers;
# the 256 px Explorer frame uses PNG compression.
function IconPayload([byte[]]$png, [int]$size) {
    if ($size -eq 256) { return ,$png }
    $inputStream = [IO.MemoryStream]::new($png, $false)
    $bitmap = [Drawing.Bitmap]::new($inputStream)
    $locked = $bitmap.LockBits([Drawing.Rectangle]::new(0,0,$size,$size), [Drawing.Imaging.ImageLockMode]::ReadOnly, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
    try {
        $pixels = [byte[]]::new($locked.Stride * $size)
        [Runtime.InteropServices.Marshal]::Copy($locked.Scan0, $pixels, 0, $pixels.Length)
    } finally { $bitmap.UnlockBits($locked); $bitmap.Dispose(); $inputStream.Dispose() }
    $maskStride = [int]([Math]::Ceiling($size / 32.0) * 4)
    $mask = [byte[]]::new($maskStride * $size)
    $outputStream = [IO.MemoryStream]::new()
    $dib = [IO.BinaryWriter]::new($outputStream)
    $dib.Write([uint32]40); $dib.Write([int]$size); $dib.Write([int]($size * 2))
    $dib.Write([uint16]1); $dib.Write([uint16]32); $dib.Write([uint32]0)
    $dib.Write([uint32]($size * $size * 4)); $dib.Write([int]0); $dib.Write([int]0)
    $dib.Write([uint32]0); $dib.Write([uint32]0)
    for ($row = 0; $row -lt $size; $row++) {
        $sourceOffset = ($size - 1 - $row) * $locked.Stride
        $dib.Write($pixels, $sourceOffset, $size * 4)
        for ($column = 0; $column -lt $size; $column++) {
            if ($pixels[$sourceOffset + $column * 4 + 3] -eq 0) {
                $offset = $row * $maskStride + [int][Math]::Floor($column / 8.0)
                $mask[$offset] = $mask[$offset] -bor (128 -shr ($column % 8))
            }
        }
    }
    $dib.Write($mask); $dib.Flush()
    $bytes = $outputStream.ToArray()
    $dib.Dispose(); $outputStream.Dispose()
    return ,$bytes
}
$sizes = @($frames.Keys | Where-Object { $_ -le 256 } | Sort-Object)
$icoFrames = @{}
foreach ($size in $sizes) { $icoFrames[$size] = IconPayload $frames[$size] $size }
$stream = [IO.File]::Create((Join-Path $assets 'SnapAnchor.ico'))
$writer = [IO.BinaryWriter]::new($stream)
try {
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    foreach ($size in $sizes) {
        $dimension = if ($size -eq 256) { 0 } else { $size }
        $writer.Write([byte]$dimension); $writer.Write([byte]$dimension)
        $writer.Write([byte]0); $writer.Write([byte]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$icoFrames[$size].Length); $writer.Write([uint32]$offset)
        $offset += $icoFrames[$size].Length
    }
    foreach ($size in $sizes) { $writer.Write([byte[]]$icoFrames[$size]) }
}
finally { $writer.Dispose(); $stream.Dispose() }
Write-Output 'Generated the original SVG logo previews and 10 Windows ICO sizes (16-256 px).'
