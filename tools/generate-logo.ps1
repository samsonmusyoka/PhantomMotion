param([string]$OutputDirectory = "assets")

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
New-Item -ItemType Directory -Force $OutputDirectory | Out-Null

$bitmap = New-Object System.Drawing.Bitmap 512, 512
$mask = New-Object System.Drawing.Bitmap 512, 512
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$maskGraphics = [System.Drawing.Graphics]::FromImage($mask)
$path = New-Object System.Drawing.Drawing2D.GraphicsPath
try {
    $graphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $maskGraphics.SmoothingMode = [System.Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $background = [System.Drawing.Color]::FromArgb(11, 16, 32)
    $graphics.Clear($background)
    $maskGraphics.Clear([System.Drawing.Color]::Black)
    $path.AddBezier(350, 112, 332, 68, 232, 62, 190, 113)
    $path.AddBezier(190, 113, 148, 166, 215, 213, 278, 236)
    $path.AddBezier(278, 236, 338, 257, 359, 296, 332, 342)
    $path.AddBezier(332, 342, 303, 392, 216, 402, 170, 360)

    $maskPen = New-Object System.Drawing.Pen ([System.Drawing.Color]::White), 62
    $maskPen.StartCap = [System.Drawing.Drawing2D.LineCap]::Round
    $maskPen.EndCap = [System.Drawing.Drawing2D.LineCap]::Round
    $maskGraphics.DrawPath($maskPen, $path)
    $maskPen.Dispose()

    $anchors = @(
        [System.Drawing.Color]::FromArgb(43, 220, 139),
        [System.Drawing.Color]::FromArgb(246, 215, 74),
        [System.Drawing.Color]::FromArgb(248, 141, 56),
        [System.Drawing.Color]::FromArgb(234, 61, 125)
    )
    for ($y = 0; $y -lt 512; $y++) {
        $scaled = ($y / 511.0) * 3
        $segment = [Math]::Min(2, [int][Math]::Floor($scaled))
        $local = $scaled - $segment
        $from = $anchors[$segment]
        $to = $anchors[$segment + 1]
        $red = [int]($from.R + ($to.R - $from.R) * $local)
        $green = [int]($from.G + ($to.G - $from.G) * $local)
        $blue = [int]($from.B + ($to.B - $from.B) * $local)
        for ($x = 0; $x -lt 512; $x++) {
            $alpha = $mask.GetPixel($x, $y).R / 255.0
            if ($alpha -le 0) { continue }
            $bitmap.SetPixel($x, $y, [System.Drawing.Color]::FromArgb(
                [int]($red * $alpha + $background.R * (1 - $alpha)),
                [int]($green * $alpha + $background.G * (1 - $alpha)),
                [int]($blue * $alpha + $background.B * (1 - $alpha))))
        }
    }

    $bitmap.Save((Join-Path $OutputDirectory "phantom-brand.png"), [System.Drawing.Imaging.ImageFormat]::Png)
    $small = New-Object System.Drawing.Bitmap 256, 256
    $smallGraphics = [System.Drawing.Graphics]::FromImage($small)
    $stream = New-Object System.IO.MemoryStream
    try {
        $smallGraphics.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
        $smallGraphics.DrawImage($bitmap, 0, 0, 256, 256)
        $small.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
        $png = $stream.ToArray()
        $header = [byte[]](0, 0, 1, 0, 1, 0, 0, 0, 0, 0, 1, 0, 32, 0)
        $length = [BitConverter]::GetBytes([uint32]$png.Length)
        $offset = [BitConverter]::GetBytes([uint32]22)
        [System.IO.File]::WriteAllBytes((Join-Path $OutputDirectory "phantom.ico"), $header + $length + $offset + $png)
    }
    finally {
        $smallGraphics.Dispose()
        $small.Dispose()
        $stream.Dispose()
    }
}
finally {
    $path.Dispose()
    $maskGraphics.Dispose()
    $mask.Dispose()
    $graphics.Dispose()
    $bitmap.Dispose()
}
