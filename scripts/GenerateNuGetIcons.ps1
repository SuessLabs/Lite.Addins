# SPDX-License-Identifier: Apache-2.0
# Regenerate the Lite.Addins package icon on Windows with PowerShell 7.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing.Common
$directory = Join-Path (Split-Path -Parent $PSScriptRoot) 'docs'
[IO.Directory]::CreateDirectory($directory) | Out-Null

function Draw-Tile($brush, $x, $y, $width, $height, $radius) {
  $path = [Drawing.Drawing2D.GraphicsPath]::new()
  $d = 2 * $radius
  $path.AddArc($x, $y, $d, $d, 180, 90)
  $path.AddArc(($x + $width - $d), $y, $d, $d, 270, 90)
  $path.AddArc(($x + $width - $d), ($y + $height - $d), $d, $d, 0, 90)
  $path.AddArc($x, ($y + $height - $d), $d, $d, 90, 90)
  $g.FillPath($brush, $path)
  $path.Dispose()
}

$white = [Drawing.Brushes]::White
$mint = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#54FFD4'))
$blue = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#82C6FF'))
$image = [Drawing.Bitmap]::new(128, 128)
$g = [Drawing.Graphics]::FromImage($image)
$background = [Drawing.Drawing2D.LinearGradientBrush]::new(
  [Drawing.Rectangle]::new(0, 0, 128, 128),
  [Drawing.ColorTranslator]::FromHtml('#1460B1'),
  [Drawing.ColorTranslator]::FromHtml('#231664'), 60.0)

try {
  $g.SmoothingMode = 'AntiAlias'
  Draw-Tile $background 2 2 124 124 28
  Draw-Tile $white 22 22 37 37 8
  Draw-Tile $white 22 69 37 37 8
  Draw-Tile $blue 69 69 37 37 8

  # Plus sign in the open module slot.
  Draw-Tile $mint 67 35 40 12 4
  Draw-Tile $mint 81 21 12 40 4

  $image.Save((Join-Path $directory 'Lite.Addins-logo.png'), [Drawing.Imaging.ImageFormat]::Png)
}
finally {
  $background.Dispose()
  $g.Dispose()
  $image.Dispose()
  $mint.Dispose()
  $blue.Dispose()
}
