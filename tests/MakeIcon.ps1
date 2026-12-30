using namespace System.Drawing
using namespace System.Drawing.Drawing2D
using namespace System.Drawing.Imaging
using namespace System.IO

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing

function New-SailboatBitmap([int]$size) {
    $scale = 8 * $size
    $canvas = [Bitmap]::new($scale, $scale, [PixelFormat]::Format32bppPArgb)
    $graphics = [Graphics]::FromImage($canvas)
    $graphics.SmoothingMode = [SmoothingMode]::AntiAlias
    $graphics.PixelOffsetMode = [PixelOffsetMode]::Half
    $graphics.ScaleTransform(($scale / 32), ($scale / 32))
    $path = [GraphicsPath]::new()
    $brush = [LinearGradientBrush]::new(
        [PointF]::new(0, 0), [PointF]::new(32, 32),
        [Color]::FromArgb(81, 217, 237), [Color]::FromArgb(55, 99, 239))
    $small = [SolidBrush]::new([Color]::FromArgb(202, 247, 255))
    try {
        $path.AddArc(0, 0, 17, 17, 180, 90)
        $path.AddArc(15, 0, 17, 17, 270, 90)
        $path.AddArc(15, 15, 17, 17, 0, 90)
        $path.AddArc(0, 15, 17, 17, 90, 90)
        $path.CloseFigure()
        $graphics.FillPath($brush, $path)

        $path.Reset()
        $path.AddLine([single]16.2, 5, 16.2, 20.5)
        $path.AddBezier([single]6, 20.5, 10.666667, 15.5, 14.066667, 10.333333, 16.2, 5)
        $path.CloseFigure()
        $graphics.FillPath([Brushes]::White, $path)

        $path.Reset()
        $path.AddLine([single]18.4, 10, 26, 20.5)
        $path.AddLine([single]26, 20.5, 18.4, 20.5)
        $path.CloseFigure()
        $graphics.FillPath($small, $path)

        $path.Reset()
        $path.AddBezier([single]5, 22.5, 11.666667, 23.833333, 19, 23.833333, 27, 22.5)
        $path.AddLine([single]23, 26.5, 9, 26.5)
        $path.CloseFigure()
        $graphics.FillPath([Brushes]::White, $path)

        $bitmap = [Bitmap]::new($size, $size, [PixelFormat]::Format32bppArgb)
        $target = [Graphics]::FromImage($bitmap)
        $attributes = [ImageAttributes]::new()
        try {
            $attributes.SetWrapMode([WrapMode]::TileFlipXY)
            $target.InterpolationMode = [InterpolationMode]::HighQualityBicubic
            $target.PixelOffsetMode = [PixelOffsetMode]::Half
            $target.DrawImage($canvas, [Rectangle]::new(0, 0, $size, $size), 0, 0,
                $scale, $scale, [GraphicsUnit]::Pixel, $attributes)
        } finally {
            $target.Dispose()
            $attributes.Dispose()
        }
        return $bitmap
    } finally {
        $path.Dispose()
        $brush.Dispose()
        $small.Dispose()
        $graphics.Dispose()
        $canvas.Dispose()
    }
}

function Get-SailboatFrame([int]$size) {
    $bitmap = New-SailboatBitmap $size
    $buffer = [MemoryStream]::new()
    $writer = [BinaryWriter]::new($buffer)
    try {
        if ($size -ge 128) {
            $bitmap.Save($buffer, [ImageFormat]::Png)
        } else {
            # Smaller sizes use a 32-bit DIB and a bottom-up 1-bit transparency mask.
            $stride = [int][Math]::Ceiling($size / 32.0) * 4
            $mask = [byte[]]::new($stride * $size)
            $writer.Write([int]40)
            $writer.Write([int]$size)
            $writer.Write([int]($size * 2))
            $writer.Write([uint16]1)
            $writer.Write([uint16]32)
            $writer.Write([int]0)
            $writer.Write([int](4 * $size * $size))
            $writer.Write([byte[]]::new(16))
            for ($y = 0; $y -lt $size; $y++) {
                for ($x = 0; $x -lt $size; $x++) {
                    $color = $bitmap.GetPixel($x, $size - $y - 1)
                    $writer.Write($color.ToArgb())
                    if ($color.A -eq 0) {
                        $pos = $stride * $y + ($x -shr 3)
                        $mask[$pos] = $mask[$pos] -bor (128 -shr ($x % 8))
                    }
                }
            }
            $writer.Write($mask)
        }
        return ,$buffer.ToArray()
    } finally {
        $bitmap.Dispose()
        $writer.Dispose()
        $buffer.Dispose()
    }
}

$sizes = 16, 24, 32, 48, 64, 128, 256
$frames = @($sizes | ForEach-Object { Get-SailboatFrame $_ })
$output = [MemoryStream]::new()
$ico = [BinaryWriter]::new($output)
try {
    $ico.Write([uint16]0)
    $ico.Write([uint16]1)
    $ico.Write([uint16]$sizes.Length)
    $offset = 6 + 16 * $sizes.Length
    for ($i = 0; $i -lt $sizes.Length; $i++) {
        $dimension = [byte]($sizes[$i] % 256)
        $ico.Write($dimension)
        $ico.Write($dimension)
        $ico.Write([uint16]0)
        $ico.Write([uint16]1)
        $ico.Write([uint16]32)
        $ico.Write([int]$frames[$i].Length)
        $ico.Write([int]$offset)
        $offset += $frames[$i].Length
    }
    foreach ($frame in $frames) { $ico.Write([byte[]]$frame) }
    [File]::WriteAllBytes((Join-Path $PSScriptRoot '..\src\app.ico'), $output.ToArray())
} finally {
    $ico.Dispose()
    $output.Dispose()
}
