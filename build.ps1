# Builds SeasonUnlock.exe (with its bat icon) using the C# compiler that ships with Windows.
# Then double-click SeasonUnlock.exe to install and configure it.
#
# Copyright (C) 2026 酷通工具箱
# This file is part of Season Unlock, licensed under the GNU General Public License v3 or later.
# It comes with ABSOLUTELY NO WARRANTY. See the LICENSE file for details.
param([string]$Out)   # optional output path, e.g. when SeasonUnlock.exe here is open and locked
$ErrorActionPreference = 'Stop'
$dir = Split-Path -Parent $MyInvocation.MyCommand.Path
if (-not $Out) { $Out = Join-Path $dir 'SeasonUnlock.exe' }
Add-Type -AssemblyName PresentationCore, WindowsBase

# --- icon: black bat on an orange moon, as a PNG-compressed .ico ---
$batPath = 'F1 M0,-0.12 Q0.35,-0.42 1,-0.32 Q0.9,-0.02 0.78,0.12 Q0.66,0 0.55,0.16 Q0.44,0.04 0.32,0.2 Q0.2,0.08 0,0.22 Z ' +
           'M0,-0.12 Q-0.35,-0.42 -1,-0.32 Q-0.9,-0.02 -0.78,0.12 Q-0.66,0 -0.55,0.16 Q-0.44,0.04 -0.32,0.2 Q-0.2,0.08 0,0.22 Z ' +
           'M-0.08,-0.12 L-0.075,-0.32 L-0.02,-0.18 L0.02,-0.18 L0.075,-0.32 L0.08,-0.12 Z'

function Render-Png([int]$size) {
    $dv = New-Object System.Windows.Media.DrawingVisual
    $dc = $dv.RenderOpen()
    $moon = New-Object System.Windows.Media.RadialGradientBrush
    $moon.GradientOrigin = New-Object System.Windows.Point 0.35, 0.35
    $moon.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromRgb(255, 226, 170)), 0))
    $moon.GradientStops.Add((New-Object System.Windows.Media.GradientStop ([System.Windows.Media.Color]::FromRgb(255, 122, 0)), 1))
    $c = $size / 2
    $dc.DrawEllipse($moon, $null, (New-Object System.Windows.Point $c, $c), $size * 0.48, $size * 0.48)
    $ink = New-Object System.Windows.Media.SolidColorBrush ([System.Windows.Media.Color]::FromRgb(12, 4, 18))
    $s = $size * 0.43
    $dc.PushTransform((New-Object System.Windows.Media.MatrixTransform $s, 0, 0, $s, $c, ($c + 0.05 * $s)))
    $dc.DrawGeometry($ink, $null, [System.Windows.Media.Geometry]::Parse($batPath))
    $dc.DrawEllipse($ink, $null, (New-Object System.Windows.Point 0, 0.02), 0.1, 0.2)
    $dc.Pop()
    $dc.Close()
    $rtb = New-Object System.Windows.Media.Imaging.RenderTargetBitmap $size, $size, 96, 96, ([System.Windows.Media.PixelFormats]::Pbgra32)
    $rtb.Render($dv)
    $enc = New-Object System.Windows.Media.Imaging.PngBitmapEncoder
    $enc.Frames.Add([System.Windows.Media.Imaging.BitmapFrame]::Create($rtb))
    $ms = New-Object System.IO.MemoryStream
    $enc.Save($ms)
    return , $ms.ToArray()
}

$sizes = 256, 48, 32, 16
$pngs = New-Object System.Collections.Generic.List[object]
foreach ($sz in $sizes) { $pngs.Add((Render-Png $sz)) }
$ms = New-Object System.IO.MemoryStream
$w = New-Object System.IO.BinaryWriter $ms
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$sizes.Count)
$offset = 6 + 16 * $sizes.Count
for ($i = 0; $i -lt $sizes.Count; $i++) {
    $d = if ($sizes[$i] -ge 256) { 0 } else { $sizes[$i] }
    $w.Write([byte]$d); $w.Write([byte]$d); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write([byte[]]$p) }
$w.Flush()
$ico = Join-Path $dir 'icon.ico'
[System.IO.File]::WriteAllBytes($ico, $ms.ToArray())

# --- compile ---
$fw  = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$wpf = "$fw\WPF"
& "$fw\csc.exe" /nologo /target:winexe /optimize+ "/out:$Out" "/win32icon:$ico" "/resource:$ico,SeasonUnlock.ico" `
    "/r:$wpf\PresentationFramework.dll" "/r:$wpf\PresentationCore.dll" "/r:$wpf\WindowsBase.dll" "/r:$fw\System.Xaml.dll" "/r:$fw\System.Windows.Forms.dll" `
    (Join-Path $dir 'SeasonUnlock.cs')
if ($LASTEXITCODE -ne 0) { throw 'Build failed.' }
Write-Host 'Built SeasonUnlock.exe. Double-click it to install or change settings.' -ForegroundColor DarkYellow
