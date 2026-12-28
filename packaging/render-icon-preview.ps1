param([Parameter(Mandatory)][string]$OutputPng)

# A design sheet drawn directly from the shipped vector resources. This is
# intentionally independent of WPF's desktop compositor and is not a UI screenshot.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName WindowsBase, PresentationCore, System.Drawing
$repo = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
[xml]$resources = Get-Content -LiteralPath (Join-Path $repo 'Resources\ToolbarResources.xaml') -Raw
$nodes = @{}
foreach ($node in $resources.DocumentElement.ChildNodes) {
    if ($node.LocalName -in @('Geometry','PathGeometry')) {
        $nodes[$node.GetAttribute('Key','http://schemas.microsoft.com/winfx/2006/xaml')] = $node
    }
}
function Color([string]$hex) { [Drawing.ColorTranslator]::FromHtml($hex) }
function DrawText([string]$value, [single]$x, [single]$y, [single]$size, [string]$ink, [bool]$bold = $false) {
    $style = if ($bold) { [Drawing.FontStyle]::Bold } else { [Drawing.FontStyle]::Regular }
    $font = [Drawing.Font]::new('Segoe UI', $size, $style, [Drawing.GraphicsUnit]::Pixel)
    $brush = [Drawing.SolidBrush]::new((Color $ink))
    $graphics.DrawString($value, $font, $brush, $x, $y)
    $font.Dispose(); $brush.Dispose()
}
function DrawGlyph([string]$key, [single]$x, [single]$y, [single]$size, [string]$ink) {
    $node = $nodes[$key]
    $data = if ($node.LocalName -eq 'PathGeometry') { $node.GetAttribute('Figures') } else { $node.InnerText }
    $geometry = [Windows.Media.Geometry]::Parse($data).GetFlattenedPathGeometry(0.02, [Windows.Media.ToleranceType]::Absolute)
    $path = [Drawing.Drawing2D.GraphicsPath]::new()
    foreach ($figure in $geometry.Figures) {
        $path.StartFigure()
        $point = [Drawing.PointF]::new($figure.StartPoint.X, $figure.StartPoint.Y)
        foreach ($segment in $figure.Segments) {
            $points = if ($segment -is [Windows.Media.LineSegment]) { @($segment.Point) } else { @($segment.Points) }
            foreach ($next in $points) {
                $end = [Drawing.PointF]::new($next.X, $next.Y)
                $path.AddLine($point, $end); $point = $end
            }
        }
        if ($figure.IsClosed) { $path.CloseFigure() }
    }
    if ($key -eq 'ToolbarPinIcon') {
        $rotation = $node.'PathGeometry.Transform'.RotateTransform
        $matrix = [Drawing.Drawing2D.Matrix]::new()
        $matrix.RotateAt([single]$rotation.Angle, [Drawing.PointF]::new([single]$rotation.CenterX, [single]$rotation.CenterY))
        $path.Transform($matrix); $matrix.Dispose()
    }
    $bounds = $path.GetBounds()
    $scale = $size / [Math]::Max($bounds.Width, $bounds.Height)
    $matrix = [Drawing.Drawing2D.Matrix]::new($scale, 0, 0, $scale,
        $x + ($size - $bounds.Width * $scale) / 2 - $bounds.Left * $scale,
        $y + ($size - $bounds.Height * $scale) / 2 - $bounds.Top * $scale)
    $path.Transform($matrix); $matrix.Dispose()
    if ($key -eq 'ToolbarQuickSaveIcon') {
        $brush = [Drawing.SolidBrush]::new((Color $ink)); $graphics.FillPath($brush, $path); $brush.Dispose()
    } else {
        $pen = [Drawing.Pen]::new((Color $ink), 1.6)
        $pen.StartCap = $pen.EndCap = [Drawing.Drawing2D.LineCap]::Round
        $pen.LineJoin = [Drawing.Drawing2D.LineJoin]::Round
        $graphics.DrawPath($pen, $path); $pen.Dispose()
    }
    $path.Dispose()
}

$bitmap = [Drawing.Bitmap]::new(1000, 650)
$graphics = [Drawing.Graphics]::FromImage($bitmap)
$graphics.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
$graphics.TextRenderingHint = [Drawing.Text.TextRenderingHint]::AntiAliasGridFit
$graphics.Clear((Color '#EEF2F7'))
$logo = [Drawing.Image]::FromFile((Join-Path $repo 'Assets\SnapAnchor-icon-512.png'))
$graphics.DrawImage($logo, 30, 24, 70, 70)
DrawText 'SnapAnchor' 118 25 28 '#202124' $true
DrawText 'Capture / annotate / pin  -  Original icon redesign' 119 64 13 '#616773'
for ($index = 0; $index -lt 4; $index++) {
    $size = @(16,24,32,48)[$index]
    $graphics.DrawImage($logo, [Drawing.Rectangle]::new(665 + 70 * $index + (48 - $size) / 2, 72 - $size, $size, $size))
    DrawText "${size}px" (672 + 70 * $index) 78 11 '#616773'
}
$names = @('Rectangle','Ellipse','Arrow','Line','Pencil','Marker','Blur','Text','Eraser','Magnify','Number','Callout','Undo','Redo','Pin','PinThumbnail','Copy','Save','QuickSave','LongCapture','Record','Ocr','Recapture','Apply','Cancel','Workspace','History','Settings')
$labels = @('Rectangle','Ellipse','Arrow','Line','Pencil','Marker','Blur','Text','Eraser','Magnify','Number','Callout','Undo','Redo','Pin','Thumbnail','Copy','Save','Quick save','Scroll','Record','OCR','Recapture','Apply','Cancel','Workspace','History','Settings')
foreach ($theme in 0,1) {
    $left = 24 + 486 * $theme
    $ink = @('#202124','#F4F4F5')[$theme]; $muted = @('#616773','#B6BAC3')[$theme]
    $surface = [Drawing.SolidBrush]::new((Color @('#FFFFFF','#2B2C30')[$theme]))
    $graphics.FillRectangle($surface, $left, 115, 466, 500); $surface.Dispose()
    DrawText @('Light appearance','Dark appearance')[$theme] ($left + 18) 132 17 $ink $true
    for ($index = 0; $index -lt $names.Count; $index++) {
        $x = $left + 18 + ($index % 6) * 71
        $y = 181 + [Math]::Floor($index / 6) * 68
        $prefix = if ($index -ge 25) { 'Navigation' } else { 'Toolbar' }
        DrawGlyph ($prefix + $names[$index] + 'Icon') ($x + 21) $y 25 $ink
        DrawText $labels[$index] $x ($y + 35) 10 $muted
    }
    DrawText 'Compact glyphs / 18 px' ($left + 18) 532 11 $muted
    $index = 0
    foreach ($name in @('Rectangle','Arrow','Pencil','Blur','Text','Pin','Save','Copy','Ocr','Cancel')) {
        DrawGlyph ('Toolbar' + $name + 'Icon') ($left + 28 + $index * 30) 564 18 $ink
        $index++
    }
}
DrawText 'Design preview from application vector assets / 2.2.1' 30 628 11 '#616773'
try { $bitmap.Save([IO.Path]::GetFullPath($OutputPng), [Drawing.Imaging.ImageFormat]::Png) }
finally { $logo.Dispose(); $graphics.Dispose(); $bitmap.Dispose() }
Write-Output "Rendered original icon design sheet: $OutputPng"
