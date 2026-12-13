# Draws the app icons: a blue diamond with one person (controller) or two people (host).
# Writes assets\controller.ico and assets\host.ico with PNG frames from 16 to 256 px.
Add-Type -AssemblyName System.Drawing
$root = Split-Path $PSScriptRoot
$assets = Join-Path $root 'assets'

function Draw-Person($g, [single]$cx, [single]$cy, [single]$s, $brush) {
  # head
  $hr = 0.19 * $s
  $g.FillEllipse($brush, $cx - $hr, $cy - 0.42 * $s, 2 * $hr, 2 * $hr)
  # shoulders: a rounded dome
  $p = New-Object Drawing.Drawing2D.GraphicsPath
  $w = 0.62 * $s; $top = $cy + 0.02 * $s; $h = 0.46 * $s
  $p.AddArc($cx - $w / 2, $top, $w, $h * 1.6, 180, 180)
  $p.CloseFigure()
  $g.FillPath($brush, $p)
}

function Draw-Icon([int]$n, [int]$people) {
  $bmp = New-Object Drawing.Bitmap($n, $n, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
  $g = [Drawing.Graphics]::FromImage($bmp)
  $g.SmoothingMode = 'AntiAlias'; $g.PixelOffsetMode = 'HighQuality'; $g.Clear([Drawing.Color]::Transparent)
  $c = $n / 2.0; $r = $n * 0.49
  # diamond with softly rounded corners
  $k = $r * 0.16
  $pts = @(
    @($c, ($c - $r)), @(($c + $r), $c), @($c, ($c + $r)), @(($c - $r), $c)
  )
  $path = New-Object Drawing.Drawing2D.GraphicsPath
  for ($i = 0; $i -lt 4; $i++) {
    $a = $pts[$i]; $b = $pts[($i + 1) % 4]; $d = $pts[($i + 3) % 4]
    $dx1 = $d[0] - $a[0]; $dy1 = $d[1] - $a[1]; $l1 = [Math]::Sqrt($dx1 * $dx1 + $dy1 * $dy1)
    $dx2 = $b[0] - $a[0]; $dy2 = $b[1] - $a[1]; $l2 = [Math]::Sqrt($dx2 * $dx2 + $dy2 * $dy2)
    $p1 = New-Object Drawing.PointF(($a[0] + $dx1 / $l1 * $k), ($a[1] + $dy1 / $l1 * $k))
    $p2 = New-Object Drawing.PointF(($a[0] + $dx2 / $l2 * $k), ($a[1] + $dy2 / $l2 * $k))
    $pa = New-Object Drawing.PointF($a[0], $a[1])
    $path.AddBezier($p1, $pa, $pa, $p2)
    $nb = $pts[($i + 1) % 4]; $nn = $pts[($i + 2) % 4]
    $dx3 = $nn[0] - $nb[0]; $dy3 = $nn[1] - $nb[1]
    $q = New-Object Drawing.PointF(($nb[0] - $dx2 / $l2 * $k), ($nb[1] - $dy2 / $l2 * $k))
    $path.AddLine($p2, $q)
  }
  $path.CloseFigure()
  $grad = New-Object Drawing.Drawing2D.LinearGradientBrush((New-Object Drawing.PointF(0, 0)), (New-Object Drawing.PointF($n, $n)),
    [Drawing.Color]::FromArgb(255, 0x1D, 0x8C, 0xF8), [Drawing.Color]::FromArgb(255, 0x33, 0x58, 0xF4))
  $g.FillPath($grad, $path)
  # soft top highlight
  $hl = New-Object Drawing.Drawing2D.LinearGradientBrush((New-Object Drawing.PointF(0, 0)), (New-Object Drawing.PointF(0, $c)),
    [Drawing.Color]::FromArgb(60, 255, 255, 255), [Drawing.Color]::FromArgb(0, 255, 255, 255))
  $g.SetClip($path); $g.FillRectangle($hl, 0, 0, $n, $c); $g.ResetClip()
  $white = New-Object Drawing.SolidBrush([Drawing.Color]::White)
  $s = $n * 0.40
  if ($people -eq 1) {
    Draw-Person $g $c ($c + 0.05 * $n) $s $white
  } else {
    $back = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(170, 255, 255, 255))
    $s2 = $s * 0.82
    Draw-Person $g ($c + 0.13 * $n) ($c + 0.02 * $n) $s2 $back
    # a thin gap so the front person reads clearly
    $gap = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(255, 0x27, 0x72, 0xF6))
    Draw-Person $g ($c - 0.07 * $n) ($c + 0.07 * $n) ($s * 1.0 + 0.05 * $n) $gap
    Draw-Person $g ($c - 0.07 * $n) ($c + 0.07 * $n) $s $white
  }
  $g.Dispose()
  return $bmp
}

function Write-Ico([string]$file, [int]$people) {
  $sizes = 16, 20, 24, 32, 40, 48, 64, 128, 256
  $pngs = foreach ($n in $sizes) {
    $b = Draw-Icon $n $people; $ms = New-Object IO.MemoryStream; $b.Save($ms, [Drawing.Imaging.ImageFormat]::Png); $b.Dispose(); , $ms.ToArray()
  }
  $out = New-Object IO.MemoryStream; $w = New-Object IO.BinaryWriter($out)
  $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
  $off = 6 + 16 * $sizes.Count
  for ($i = 0; $i -lt $sizes.Count; $i++) {
    $n = $sizes[$i]; $len = $pngs[$i].Length
    $w.Write([byte]($n % 256)); $w.Write([byte]($n % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$len); $w.Write([uint32]$off); $off += $len
  }
  foreach ($p in $pngs) { $w.Write($p) }
  [IO.File]::WriteAllBytes($file, $out.ToArray())
  $prev = Draw-Icon 256 $people; $prev.Save(($file -replace '\.ico$', '.png'), [Drawing.Imaging.ImageFormat]::Png); $prev.Dispose()
}

Write-Ico (Join-Path $assets 'controller.ico') 1
Write-Ico (Join-Path $assets 'host.ico') 2
Write-Host 'icons written'
