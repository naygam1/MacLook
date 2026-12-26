# Draws the icons Windows has no Mac-like version of, 512 x 512. Only needed again if one of them changes.
param($out = "$PSScriptRoot\assets", $icons = "$PSScriptRoot\icons")
Add-Type -AssemblyName PresentationCore, WindowsBase
function Color($c) { [Windows.Media.ColorConverter]::ConvertFromString($c) }
function Fill($a, $b = $a, $angle = 90) { New-Object Windows.Media.LinearGradientBrush (Color $a), (Color $b), $angle }
function Line($c, $w) { $p = New-Object Windows.Media.Pen (Fill $c), $w; $p.StartLineCap = $p.EndLineCap = 'Round'; $p.LineJoin = 'Round'; $p }
function Box($d, $brush, $x, $y, $w, $h, $r = 0) { $d.DrawRoundedRectangle($brush, $null, (New-Object Windows.Rect $x, $y, $w, $h), $r, $r) }
function Shape($d, $brush, $pen, $path) { $d.DrawGeometry($brush, $pen, [Windows.Media.Geometry]::Parse($path)) }
function Save($file, [scriptblock]$draw) {
    $v = New-Object Windows.Media.DrawingVisual; $d = $v.RenderOpen(); & $draw $d; $d.Close()
    $b = New-Object Windows.Media.Imaging.RenderTargetBitmap 512, 512, 96, 96, ([Windows.Media.PixelFormats]::Pbgra32); $b.Render($v)
    $e = New-Object Windows.Media.Imaging.PngBitmapEncoder; $e.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($b)); $s = [IO.File]::Create($file); $e.Save($s); $s.Close()
}
Save "$out\Face.png" { param($d) # the picture in the corner, until somebody chooses another one
    Box $d (Fill '#4A5AE8' '#B44CD8' 45) 0 0 512 512
    foreach ($c in ('#FF5F57', 118), ('#FEBC2E', 256), ('#28C840', 394)) { $d.DrawEllipse((Fill $c[0]), $null, (New-Object Windows.Point $c[1], 256), 56, 56) }
}
Save "$out\Finder.png" { param($d)
    Box $d (Fill '#28C9FF' '#0A8DFF') 0 0 512 512
    Shape $d (Fill '#FFFFFF' '#DDEFFF') $null 'M300,0 C250,90 222,190 216,292 L286,292 C284,372 294,450 316,512 L512,512 L512,0 Z'
    $p = Line '#101418' 21; Shape $d $null $p 'M142,158 L142,206 M372,158 L372,206'; Shape $d $null $p 'M94,338 C188,444 326,444 420,334'
}
Save "$out\Apps.png" { param($d)
    Box $d (Fill '#FFFFFF' '#ECECF0') 0 0 512 512; Box $d (Fill '#C3C3C9' '#AEAEB5') 88 92 336 74 37
    Shape $d $null (Line '#FFFFFF' 9) 'M140,126 A15,15 0 1 1 139.9,126 M150,138 L161,149'
    $c = '#1E9BF6', '#34C759', '#FF375F', '#FF9500', '#AF52DE', '#8E8E93'
    for ($i = 0; $i -lt 6; $i++) { Box $d (Fill $c[$i]) (88 + ($i % 3) * 124) (212 + [math]::Floor($i / 3) * 124) 88 88 24 }
}
Save "$out\Settings.png" { param($d)
    Box $d (Fill '#A2A2A8' '#5A5A60') 0 0 512 512; $w = Fill '#FFFFFF' '#D9D9DE'
    for ($i = 0; $i -lt 24; $i++) { $d.PushTransform((New-Object Windows.Media.RotateTransform ($i * 15), 256, 256)); Box $d $w 246 72 20 42 7; $d.Pop() }
    $p = New-Object Windows.Media.Pen $w, 26; $c = New-Object Windows.Point 256, 256; $d.DrawEllipse($null, $p, $c, 146, 146); $p2 = New-Object Windows.Media.Pen $w, 20; $d.DrawEllipse($null, $p2, $c, 56, 56)
    for ($i = 0; $i -lt 3; $i++) { $d.PushTransform((New-Object Windows.Media.RotateTransform ($i * 120), 256, 256)); Box $d $w 246 112 20 90 4; $d.Pop() }
}
foreach ($full in $false, $true) {
    Save "$out\Trash$(if($full){'Full'}).png" { param($d)
        $d.PushTransform((New-Object Windows.Media.ScaleTransform 9.3, 9.3)); $d.PushTransform((New-Object Windows.Media.TranslateTransform 1, 1))
        if ($full) { Shape $d (Fill '#FAFAFC' '#D5D6DA') $null 'M9,12 L15,2 L24,6 L23,14 Z M30,13 L37,3 L44,9 L42,14 Z'; Shape $d (Fill '#E6E8EC' '#C4C6CC') $null 'M20,13 L27,0 L36,5 L33,14 Z M14,13 L20,6 L30,8 L31,14 Z' }
        Shape $d (Fill '#D8B9BCC4' '#E86A6D75') $null 'M5.5,11 L47.5,11 L43,50 Q42.6,53 39.5,53 L13.5,53 Q10.4,53 10,50 Z'
        Shape $d (Fill '#50FFFFFF' '#08FFFFFF') $null 'M7.5,13 L16,13 L16.5,51 L13.5,51 Q12,51 11.8,49.5 Z'
        foreach ($x in 15, 22, 31, 38) { Shape $d $null (Line '#4CFFFFFF' 1.3) "M$x,17 L$(26.5 + ($x - 26.5) * .84),48" }
        Box $d (Fill '#FFF4F5F7' '#FFB4B7BE') 3.5 8.4 46 4.6 2.3
    }
}
$svg = (Invoke-WebRequest 'https://cdn.jsdelivr.net/npm/simple-icons@13/icons/valorant.svg' -UseBasicParsing -TimeoutSec 20).Content
$path = [regex]::Match($svg, ' d="([^"]+)"').Groups[1].Value -replace '[^0-9a-zA-Z .,\-]', ''
Save "$icons\VALORANT.png" { param($d)
    Box $d (Fill '#1B2A38' '#0B131B') 0 0 512 512; $d.PushTransform((New-Object Windows.Media.TranslateTransform 88, 88)); $d.PushTransform((New-Object Windows.Media.ScaleTransform 14, 14)); Shape $d (Fill '#FF5563' '#F53447') $null $path
}
