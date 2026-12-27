<#
.SYNOPSIS
    Generates a multi-resolution Tokyo Night PowerShell Theme .ico file (16..256 px PNG-in-ICO).
#>

[CmdletBinding()]
param(
    [string]$OutputPath,
    [string]$SecondaryCopyPath
)

$ErrorActionPreference = 'Stop'

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$repoRoot = Split-Path -Parent $scriptDir

if (-not $OutputPath) {
    $OutputPath = Join-Path $repoRoot "assets\app-icon.ico"
}
if (-not $SecondaryCopyPath) {
    $SecondaryCopyPath = Join-Path $repoRoot "installer\TokyoNightInstaller\Assets\app-icon.ico"
}

Add-Type -AssemblyName System.Drawing

function New-RoundedRectPath {
    param(
        [float]$X,
        [float]$Y,
        [float]$Width,
        [float]$Height,
        [float]$Radius
    )
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $Radius * 2.0
    $path.AddArc($X, $Y, $d, $d, 180, 90)
    $path.AddArc($X + $Width - $d, $Y, $d, $d, 270, 90)
    $path.AddArc($X + $Width - $d, $Y + $Height - $d, $d, $d, 0, 90)
    $path.AddArc($X, $Y + $Height - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    return $path
}

function Render-IconPngBytes {
    param([int]$Size)

    $bmp = New-Object System.Drawing.Bitmap($Size, $Size, [System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)

    $s = [float]$Size
    $margin = [Math]::Max(1.0, $s * 0.045)
    $tileSize = $s - ($margin * 2.0)
    $radius = $tileSize * 0.23

    # 1. Subtle outer drop shadow for larger sizes
    if ($Size -ge 48) {
        $shadowRect = New-RoundedRectPath -X $margin -Y ($margin + $s * 0.025) -Width $tileSize -Height $tileSize -Radius $radius
        $shadowBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(75, 10, 10, 18))
        $g.FillPath($shadowBrush, $shadowRect)
        $shadowBrush.Dispose()
        $shadowRect.Dispose()
    }

    # 2. Dark Tokyo Night obsidian squircle background (#16161E -> #1F2335)
    $tilePath = New-RoundedRectPath -X $margin -Y $margin -Width $tileSize -Height $tileSize -Radius $radius
    $bgBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new(0, $margin),
        [System.Drawing.PointF]::new($s, $s - $margin),
        [System.Drawing.Color]::FromArgb(255, 22, 22, 30),
        [System.Drawing.Color]::FromArgb(255, 31, 35, 53)
    )
    $g.FillPath($bgBrush, $tilePath)
    $bgBrush.Dispose()

    # 3. Soft internal ambient Tokyo Night glow
    if ($Size -ge 32) {
        $glowPath = New-Object System.Drawing.Drawing2D.GraphicsPath
        $glowPath.AddEllipse($s * 0.14, $s * 0.12, $s * 0.72, $s * 0.72)
        $pgb = New-Object System.Drawing.Drawing2D.PathGradientBrush($glowPath)
        $pgb.CenterColor = [System.Drawing.Color]::FromArgb(42, 122, 162, 247)
        $pgb.SurroundColors = @([System.Drawing.Color]::FromArgb(0, 187, 154, 247))
        $g.SetClip($tilePath)
        $g.FillPath($pgb, $glowPath)
        $g.ResetClip()
        $pgb.Dispose()
        $glowPath.Dispose()
    }

    # 4. Crisp gradient rim (#7AA2F7 -> #BB9AF7 -> #9ECE6A)
    $borderWidth = [Math]::Max(1.25, $s * 0.042)
    $inset = $margin + ($borderWidth * 0.5)
    $borderPath = New-RoundedRectPath -X $inset -Y $inset -Width ($s - $inset * 2.0) -Height ($s - $inset * 2.0) -Radius ($radius * 0.96)
    $borderBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new(0, 0),
        [System.Drawing.PointF]::new($s, $s),
        [System.Drawing.Color]::FromArgb(255, 122, 162, 247),
        [System.Drawing.Color]::FromArgb(255, 158, 206, 106)
    )
    $blend = New-Object System.Drawing.Drawing2D.ColorBlend(3)
    $blend.Colors = @(
        [System.Drawing.Color]::FromArgb(255, 122, 162, 247),
        [System.Drawing.Color]::FromArgb(255, 187, 154, 247),
        [System.Drawing.Color]::FromArgb(255, 158, 206, 106)
    )
    $blend.Positions = @(0.0, 0.52, 1.0)
    $borderBrush.InterpolationColors = $blend
    $borderPen = New-Object System.Drawing.Pen($borderBrush, $borderWidth)
    $g.DrawPath($borderPen, $borderPath)
    $borderPen.Dispose()
    $borderBrush.Dispose()
    $borderPath.Dispose()

    # 5. Subtle top terminal titlebar indicator dots on >= 48px
    if ($Size -ge 48) {
        $dotY = $margin + $tileSize * 0.14
        $dotR = [Math]::Max(1.5, $s * 0.025)
        $dotColors = @(
            [System.Drawing.Color]::FromArgb(220, 247, 118, 142),
            [System.Drawing.Color]::FromArgb(220, 224, 175, 104),
            [System.Drawing.Color]::FromArgb(220, 158, 206, 106)
        )
        for ($i = 0; $i -lt 3; $i++) {
            $dotX = $margin + $tileSize * (0.14 + $i * 0.09)
            $dotBrush = New-Object System.Drawing.SolidBrush($dotColors[$i])
            $g.FillEllipse($dotBrush, $dotX - $dotR, $dotY - $dotR, $dotR * 2.0, $dotR * 2.0)
            $dotBrush.Dispose()
        }
    }

    # 6. Bold Tokyo Night prompt chevron '>' (#7AA2F7 -> #7DCFFF)
    $stroke = [Math]::Max(1.9, $s * 0.095)
    $chevronBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new($s * 0.22, $s * 0.34),
        [System.Drawing.PointF]::new($s * 0.56, $s * 0.72),
        [System.Drawing.Color]::FromArgb(255, 125, 207, 255),
        [System.Drawing.Color]::FromArgb(255, 122, 162, 247)
    )
    $chevronPen = New-Object System.Drawing.Pen($chevronBrush, $stroke)
    $chevronPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $chevronPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $chevronPen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round

    $yOffset = if ($Size -ge 48) { $s * 0.05 } else { 0.0 }
    $p1 = [System.Drawing.PointF]::new($s * 0.27, $s * 0.36 + $yOffset)
    $p2 = [System.Drawing.PointF]::new($s * 0.48, $s * 0.52 + $yOffset)
    $p3 = [System.Drawing.PointF]::new($s * 0.27, $s * 0.68 + $yOffset)
    $g.DrawLines($chevronPen, @($p1, $p2, $p3))
    $chevronPen.Dispose()
    $chevronBrush.Dispose()

    # 7. Crisp terminal cursor bar '_' (#9ECE6A)
    $cursorBrush = New-Object System.Drawing.Drawing2D.LinearGradientBrush(
        [System.Drawing.PointF]::new($s * 0.52, $s * 0.64 + $yOffset),
        [System.Drawing.PointF]::new($s * 0.77, $s * 0.64 + $yOffset),
        [System.Drawing.Color]::FromArgb(255, 158, 206, 106),
        [System.Drawing.Color]::FromArgb(255, 42, 195, 222)
    )
    $cursorPen = New-Object System.Drawing.Pen($cursorBrush, $stroke)
    $cursorPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $cursorPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine(
        $cursorPen,
        [System.Drawing.PointF]::new($s * 0.54, $s * 0.68 + $yOffset),
        [System.Drawing.PointF]::new($s * 0.74, $s * 0.68 + $yOffset)
    )
    $cursorPen.Dispose()
    $cursorBrush.Dispose()

    $tilePath.Dispose()
    $g.Dispose()

    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    $bytes = $ms.ToArray()
    $ms.Dispose()
    return ,$bytes
}

$sizes = @(16, 24, 32, 48, 64, 128, 256)
$frames = @()
foreach ($sz in $sizes) {
    $png = Render-IconPngBytes -Size $sz
    $frames += [PSCustomObject]@{
        Size  = $sz
        Bytes = $png
    }
}

$outDir = Split-Path -Parent $OutputPath
if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }

$fs = [System.IO.File]::Open($OutputPath, [System.IO.FileMode]::Create, [System.IO.FileAccess]::Write)
$bw = New-Object System.IO.BinaryWriter($fs)

# ICONDIR header: Reserved=0 (UInt16), Type=1 (UInt16), Count (UInt16)
$bw.Write([uint16]0)
$bw.Write([uint16]1)
$bw.Write([uint16]$frames.Count)

$offset = 6 + (16 * $frames.Count)
foreach ($frame in $frames) {
    $dim = if ($frame.Size -ge 256) { [byte]0 } else { [byte]$frame.Size }
    $bw.Write($dim)                          # bWidth
    $bw.Write($dim)                          # bHeight
    $bw.Write([byte]0)                       # bColorCount
    $bw.Write([byte]0)                       # bReserved
    $bw.Write([uint16]1)                     # wPlanes
    $bw.Write([uint16]32)                    # wBitCount
    $bw.Write([uint32]$frame.Bytes.Length)   # dwBytesInRes
    $bw.Write([uint32]$offset)               # dwImageOffset
    $offset += $frame.Bytes.Length
}

foreach ($frame in $frames) {
    $bw.Write($frame.Bytes)
}

$bw.Flush()
$bw.Dispose()
$fs.Dispose()

$secDir = Split-Path -Parent $SecondaryCopyPath
if (-not (Test-Path $secDir)) { New-Item -ItemType Directory -Path $secDir -Force | Out-Null }
Copy-Item -Path $OutputPath -Destination $SecondaryCopyPath -Force

Write-Host "Generated multi-size ICO ($($sizes -join ', ') px) -> $OutputPath" -ForegroundColor Green
Write-Host "Copied ICO -> $SecondaryCopyPath" -ForegroundColor Green
