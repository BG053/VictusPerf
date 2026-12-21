# Gera icon.ico (16/24/32/48/64/256 px) no mesmo desenho do icone da bandeja.
Add-Type -AssemblyName System.Drawing
$sizes = 16, 24, 32, 48, 64, 256
$pngs = foreach ($n in $sizes) {
    $bmp = New-Object Drawing.Bitmap $n, $n
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $k = $n / 32.0
    $g.FillEllipse((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(28, 30, 38))), 1 * $k, 1 * $k, 30 * $k, 30 * $k)
    $arc = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(64, 156, 255)), ([Math]::Max(1.5, 4 * $k))
    $g.DrawArc($arc, 5 * $k, 5 * $k, 22 * $k, 22 * $k, 135, 270)
    $needle = New-Object Drawing.Pen ([Drawing.Color]::FromArgb(236, 238, 243)), ([Math]::Max(1.2, 3 * $k))
    $needle.StartCap = 'Round'; $needle.EndCap = 'Round'
    $g.DrawLine($needle, 16 * $k, 16 * $k, 23 * $k, 9 * $k)
    $g.Dispose()
    $ms = New-Object IO.MemoryStream
    $bmp.Save($ms, [Drawing.Imaging.ImageFormat]::Png)
    , $ms.ToArray()
}
$out = New-Object IO.MemoryStream
$w = New-Object IO.BinaryWriter $out
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $n = $sizes[$i]; $d = $pngs[$i]
    $w.Write([byte]($n % 256)); $w.Write([byte]($n % 256)); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32); $w.Write([uint32]$d.Length); $w.Write([uint32]$offset)
    $offset += $d.Length
}
foreach ($d in $pngs) { $w.Write($d) }
[IO.File]::WriteAllBytes((Join-Path $PSScriptRoot 'icon.ico'), $out.ToArray())
