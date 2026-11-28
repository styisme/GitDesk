# 生成 MGit for Windows 的矢量图标（不依赖 AI 生图，按尺寸逐帧绘制，保证小尺寸也锐利）
#   Assets/app-icon.png  （256px，界面 Logo）
#   Assets/app.ico        （16~256 多尺寸，给 exe / 窗口 / 任务栏）
# 设计：深石墨色圆角底 + 由提交节点和分支线构成的「M」字形 Git 图，中心节点是唯一的高亮蓝（当前 HEAD）
# 用法：& .\tools\make-icon.ps1        （必须 pwsh 7）

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Join-Path (Split-Path -Parent $root) "src\MGit.Windows"
$outPng = Join-Path $proj "Assets\app-icon.png"
$outIco = Join-Path $proj "Assets\app.ico"

$tileColor  = [System.Drawing.Color]::FromArgb(255, 24, 27, 33)     # #181B21 石墨底
$lineColor  = [System.Drawing.Color]::FromArgb(255, 235, 240, 246)  # #EBF0F6 提交连线
$nodeColor  = [System.Drawing.Color]::FromArgb(255, 235, 240, 246)  # 普通提交
$headColor  = [System.Drawing.Color]::FromArgb(255, 78, 168, 255)   # #4EA8FF 当前分支
$rimColor   = [System.Drawing.Color]::FromArgb(255, 48, 53, 62)     # 顶边微光

function New-RoundedPath([single]$x, [single]$y, [single]$w, [single]$h, [single]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = $r * 2
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    return $p
}

function New-IconBitmap([int]$size) {
    $bmp = New-Object System.Drawing.Bitmap $size, $size, ([System.Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.Clear([System.Drawing.Color]::Transparent)
    $g.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::HighQuality
    $g.CompositingQuality = [System.Drawing.Drawing2D.CompositingQuality]::HighQuality

    # 底板：四周留 4% 透明边，圆角约 18%
    $pad = [single]($size * 0.04)
    $t = [single]($size - 2 * $pad)
    $radius = [single]($t * 0.18)
    $tileRect = New-Object System.Drawing.RectangleF $pad, $pad, $t, $t
    $tilePath = New-RoundedPath $pad $pad $t $t $radius

    $g.FillPath((New-Object System.Drawing.SolidBrush $tileColor), $tilePath)

    # 大尺寸加一道极细的顶边微光，让底板有边缘而不发灰扑扑
    if ($size -ge 48) {
        $rim = New-Object System.Drawing.Pen $rimColor, ([single][Math]::Max(1, $t * 0.008))
        $g.DrawPath($rim, $tilePath)
        $rim.Dispose()
    }

    # 「M」形的提交图：左腿、右腿各两点，中间下凹点 + 中间节点
    $x0 = $pad + $t * 0.27
    $x1 = $pad + $t * 0.73
    $yTop = $pad + $t * 0.235
    $yLow = $pad + $t * 0.745
    $yMid = $pad + $t * 0.575
    $xm = $pad + $t * 0.5

    # 小尺寸线条更粗、节点更大，保证 16px 还能看出字形
    if ($size -le 24) {
        $stroke = [single][Math]::Max(1.2, $t * 0.055)
        $nodeR = [single]($t * 0.085)
    } elseif ($size -le 40) {
        $stroke = [single][Math]::Max(1.5, $t * 0.046)
        $nodeR = [single]($t * 0.072)
    } else {
        $stroke = [single][Math]::Max(2.0, $t * 0.036)
        $nodeR = [single]($t * 0.062)
    }

    $linePen = New-Object System.Drawing.Pen $lineColor, $stroke
    $linePen.LineJoin = [System.Drawing.Drawing2D.LineJoin]::Round
    $linePen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $linePen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $g.DrawLine($linePen, $x0, $yLow, $x0, $yTop)
    $g.DrawLine($linePen, $x0, $yTop, $xm, $yMid)
    $g.DrawLine($linePen, $xm, $yMid, $x1, $yTop)
    $g.DrawLine($linePen, $x1, $yTop, $x1, $yLow)
    $linePen.Dispose()

    $normal = New-Object System.Drawing.SolidBrush $nodeColor
    $head = New-Object System.Drawing.SolidBrush $headColor
    foreach ($p in @(@($x0, $yLow), @($x0, $yTop), @($x1, $yTop), @($x1, $yLow))) {
        $g.FillEllipse($normal, ($p[0] - $nodeR), ($p[1] - $nodeR), $nodeR * 2, $nodeR * 2)
    }
    # 中心节点即「当前 HEAD」，小尺寸下也保留唯一蓝点作为识别特征
    $g.FillEllipse($head, ($xm - $nodeR), ($yMid - $nodeR), $nodeR * 2, $nodeR * 2)
    $normal.Dispose(); $head.Dispose()
    $tilePath.Dispose()
    $g.Dispose()
    return $bmp
}

$big = New-IconBitmap 256
$big.Save($outPng, [System.Drawing.Imaging.ImageFormat]::Png)
$big.Dispose()

$sizes = 16, 20, 24, 32, 40, 48, 64, 96, 128, 256
$frames = @()
foreach ($s in $sizes) {
    $bmp = New-IconBitmap $s
    $ms = New-Object System.IO.MemoryStream
    $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    $frames += , @{ Size = $s; Bytes = $ms.ToArray() }
    $ms.Dispose(); $bmp.Dispose()
}

$out = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $out
$w.Write([UInt16]0); $w.Write([UInt16]1); $w.Write([UInt16]$frames.Count)
$offset = 6 + 16 * $frames.Count
foreach ($f in $frames) {
    $w.Write([Byte]($(if ($f.Size -ge 256) { 0 } else { $f.Size })))
    $w.Write([Byte]($(if ($f.Size -ge 256) { 0 } else { $f.Size })))
    $w.Write([Byte]0); $w.Write([Byte]0); $w.Write([UInt16]1); $w.Write([UInt16]32)
    $w.Write([UInt32]$f.Bytes.Length); $w.Write([UInt32]$offset)
    $offset += $f.Bytes.Length
}
foreach ($f in $frames) { $w.Write($f.Bytes) }
$w.Flush()
[System.IO.File]::WriteAllBytes($outIco, $out.ToArray())
$w.Dispose(); $out.Dispose()

Write-Host "生成: $outIco ($([Math]::Round((Get-Item $outIco).Length / 1KB, 1)) KB, $($frames.Count) 个尺寸)"
Write-Host "生成: $outPng"
