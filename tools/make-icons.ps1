# Draws the app icons: a wall with an opening, and a dot passing through it.
Add-Type -AssemblyName System.Drawing
$target = Join-Path $PSScriptRoot '..\src\MnknDpi.App\Assets'

function New-IconImage([int]$size, [string]$background, [string]$foreground) {
    $bitmap = New-Object System.Drawing.Bitmap $size, $size
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $s = $size / 32.0
    $fill = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($background))
    $mark = New-Object System.Drawing.SolidBrush ([System.Drawing.ColorTranslator]::FromHtml($foreground))

    $r = 16 * $s
    $path = New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0, 0, $r, $r, 180, 90)
    $path.AddArc($size - $r, 0, $r, $r, 270, 90)
    $path.AddArc($size - $r, $size - $r, $r, $r, 0, 90)
    $path.AddArc(0, $size - $r, $r, $r, 90, 90)
    $path.CloseFigure()
    $g.FillPath($fill, $path)

    $g.FillRectangle($mark, 14 * $s, 5 * $s, 4 * $s, 5 * $s)
    $g.FillRectangle($mark, 14 * $s, 22 * $s, 4 * $s, 5 * $s)
    $g.FillRectangle($mark, 5 * $s, 14.5 * $s, 12 * $s, 3 * $s)
    $g.FillEllipse($mark, 16 * $s, 11.5 * $s, 9 * $s, 9 * $s)
    $g.Dispose()

    $stream = New-Object System.IO.MemoryStream
    $bitmap.Save($stream, [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
    , $stream.ToArray()
}

function Save-Icon([string]$name, [string]$background, [string]$foreground) {
    $sizes = 16, 20, 24, 32, 48, 64, 256
    $images = $sizes | ForEach-Object { , (New-IconImage $_ $background $foreground) }
    $writer = New-Object System.IO.BinaryWriter ([System.IO.File]::Create((Join-Path $target $name)))
    $writer.Write([uint16]0); $writer.Write([uint16]1); $writer.Write([uint16]$sizes.Count)
    $offset = 6 + 16 * $sizes.Count
    for ($i = 0; $i -lt $sizes.Count; $i++) {
        $dimension = [byte]($sizes[$i] % 256)
        $writer.Write($dimension); $writer.Write($dimension); $writer.Write([uint16]0)
        $writer.Write([uint16]1); $writer.Write([uint16]32)
        $writer.Write([uint32]$images[$i].Length); $writer.Write([uint32]$offset)
        $offset += $images[$i].Length
    }
    foreach ($image in $images) { $writer.Write([byte[]]$image) }
    $writer.Close()
}

Save-Icon 'app.ico' '#0E8A5B' '#FFFFFF'
Save-Icon 'app-off.ico' '#5B636B' '#FFFFFF'
