Add-Type -AssemblyName System.Drawing
$width = 64
$height = 64
$path = "c:\ScreenShare\screenshare\Assets\TrayIcon.ico"
$bitmap = New-Object System.Drawing.Bitmap($width, $height)
$graphics = [System.Drawing.Graphics]::FromImage($bitmap)
$blueColor = [System.Drawing.Color]::FromArgb(255, 0, 120, 215)
$blueBrush = New-Object System.Drawing.SolidBrush($blueColor)
$graphics.FillRectangle($blueBrush, 0, 0, $width, $height)
$font = New-Object System.Drawing.Font("Segoe UI", 36, [System.Drawing.FontStyle]::Bold)
$whiteBrush = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::White)
$stringFormat = New-Object System.Drawing.StringFormat
$stringFormat.Alignment = [System.Drawing.StringAlignment]::Center
$stringFormat.LineAlignment = [System.Drawing.StringAlignment]::Center
$rect = New-Object System.Drawing.RectangleF(0, 0, $width, $height)
$graphics.DrawString("S", $font, $whiteBrush, $rect, $stringFormat)

$hIcon = $bitmap.GetHicon()
$icon = [System.Drawing.Icon]::FromHandle($hIcon)
$fs = New-Object System.IO.FileStream($path, [System.IO.FileMode]::Create)
$icon.Save($fs)
$fs.Close()
$icon.Dispose()

$bitmap.Dispose()
$graphics.Dispose()
