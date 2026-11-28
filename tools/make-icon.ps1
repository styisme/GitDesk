# 从 Assets/app-icon-src.png 生成 Windows 图标：
#   Assets/app-icon.png  （256px，界面里当 Logo 用）
#   Assets/app.ico       （16~256 多尺寸，给 exe / 窗口标题栏 / 任务栏）
# 用法：powershell -ExecutionPolicy Bypass -File tools/make-icon.ps1

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $MyInvocation.MyCommand.Path          # tools/
$proj = Join-Path (Split-Path -Parent $root) "src\MGit.Windows"  # 项目目录
$src = Join-Path $proj "Assets\app-icon-src.png"
$outPng = Join-Path $proj "Assets\app-icon.png"
$outIco = Join-Path $proj "Assets\app.ico"

$source = [System.Drawing.Bitmap]::FromFile($src)

# 1) 裁到不透明内容的包围盒，去掉生成图四周的大留白
$minX = $source.Width; $minY = $source.Height; $maxX = 0; $maxY = 0
for ($y = 0; $y -lt $source.Height; $y += 2) {
    for ($x = 0; $x -lt $source.Width; $x += 2) {
        if ($source.GetPixel($x, $y).A -gt 8) {
            if ($x -lt $minX) { $minX = $x }
            if ($y -lt $minY) { $minY = $y }
            if ($x -gt $maxX) { $maxX = $x }
            if ($y -gt $maxY) { $maxY = $y }
        }
    }
}
$side = [Math]::Max($maxX - $minX, $maxY - $minY) + 2
$cx = ($minX + $maxX) / 2
$cy = ($minY + $maxY) / 2
$crop = New-Object System.Drawing.Rectangle ([int]($cx - $side / 2)), ([int]($cy - $side / 2)), $side, $side
$crop.Intersect((New-Object System.Drawing.Rectangle 0, 0, $source.Width, $source.Height))
Write-Host "裁切区域: $($crop.X),$($crop.Y) ${side}x${side}"

# 2) 统一缩放到各尺寸（四周留 3% 透明边，避免贴边）
function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::HighQuality
    $g.Clear([System.Drawing.Color]::Transparent)
    $pad = [Math]::Max(1, [int]($size * 0.03))
    $dest = New-Object System.Drawing.Rectangle $pad, $pad, ($size - 2 * $pad), ($size - 2 * $pad)
    $g.DrawImage($source, $dest, $crop.X, $crop.Y, $crop.Width, $crop.Height, [System.Drawing.GraphicsUnit]::Pixel)
    $g.Dispose()
    return $bmp
}

# 3) 256px PNG 给界面用
$big = New-IconBitmap 256
$big.Save($outPng, [System.Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()

# 4) 组装多尺寸 ICO（每帧直接嵌 PNG，Vista 以后都支持）
$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$frames = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += , @{ Size = $s; Bytes = $ms.ToArray() }
    $ms.Dispose()
    $bmp.Dispose()
}

$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([UInt16]0)              # reserved
$w.Write([UInt16]1)              # type = icon
$w.Write([UInt16]$frames.Count)  # 帧数
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $w.Write([Byte]($(if ($f.Size -ge 256) { 0 } else { $f.Size })))  # width
    $w.Write([Byte]($(if ($f.Size -ge 256) { 0 } else { $f.Size })))  # height
    $w.Write([Byte]0)            # 调色板
    $w.Write([Byte]0)            # reserved
    $w.Write([UInt16]1)          # planes
    $w.Write([UInt16]32)         # bpp
    $w.Write([UInt32]$f.Bytes.Length)
    $w.Write([UInt32]$offset)
    $offset += $f.Bytes.Length
}
foreach ($f in $frames) { $w.Write($f.Bytes) }
$w.Flush()
[System.IO.File]::WriteAllBytes($outIco, $out.ToArray())
$w.Dispose(); $out.Dispose(); $source.Dispose()

Write-Host "生成: $outIco ($([Math]::Round((Get-Item $outIco).Length / 1KB, 1)) KB, $($frames.Count) 个尺寸)"
Write-Host "生成: $outPng"
