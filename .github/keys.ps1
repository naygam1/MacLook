# Chooses other keys for the shortcuts on a clean PC, with real key presses, and checks that they work.
param($Exe, $Out)
$ErrorActionPreference = 'Continue'; Add-Type -AssemblyName System.Windows.Forms, System.Drawing; New-Item -ItemType Directory -Force $Out | Out-Null; $Out = (Resolve-Path $Out).Path
$t = Get-Content "$PSScriptRoot/stage.ps1" -Raw; $a = $t.IndexOf("@'") + 2; Add-Type -TypeDefinition $t.Substring($a, $t.IndexOf("'@") - $a) -ErrorAction Stop
Add-Type 'using System; using System.Runtime.InteropServices; public static class K { [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint m, uint k); [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e); [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f); }'
[void][S]::SetProcessDPIAware(); "screen: $([S]::Size(1920, 1080))"; Start-Sleep 1; $n = 0; $z = [IntPtr]::Zero
$app = Split-Path (Split-Path (Resolve-Path $Exe)); $path = (Resolve-Path $Exe).Path; Set-Content "$app\settings.json" '{ "Weekday": false, "Date": false, "H24": true }'; (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
function Shot($name) { $script:n++; $b = New-Object Drawing.Bitmap 1920, 1080; $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $g.Dispose(); $b.Save(("$Out\{0:00}-$name.jpg" -f $script:n), [Drawing.Imaging.ImageFormat]::Jpeg); $b.Dispose() }
function Is($what, $want, $is) { if ("$is" -eq "$want") { "ok     $what" } else { "WRONG  ${what}: $is, not $want" } }
function Tap([byte[]]$k, $wait = 900) { [S]::Keys($k); Start-Sleep -Milliseconds $wait }
function Row($i) { [S]::Click(1176, 374 + 50 * $i); Start-Sleep -Milliseconds 450 }
function Mission { [S]::At(300, 930) -eq 'MacLookWindow' }
function Opens($what, $want, [byte[]]$k) { Tap $k; Is "$what opens Mission Control: $want" $want (Mission); if (Mission) { Tap 0x1B } }
function Saved { Start-Sleep -Milliseconds 800; $j = Get-Content "$app\settings.json" -Raw | ConvertFrom-Json; "$($j.MissionKeys) $($j.AppKeys) $($j.SearchKeys) $($j.KeyMission) $($j.KeyApp) $($j.KeySearch)" }
function Page { [S]::Click(1843, 15); Start-Sleep -Milliseconds 900; [S]::Click(1753, 347); Start-Sleep -Milliseconds 1200; [S]::Click(667, 505); Start-Sleep -Milliseconds 700 }
$altW = 0x12, 0x57; $up = 0x11, 0x26; $down = 0x11, 0x28; $csJ = 0x11, 0x10, 0x4A; $note = Start-Process notepad -PassThru; Start-Sleep 2; $note.Refresh(); $hn = $note.MainWindowHandle; [void][K]::SetWindowPos($hn, $z, 20, 500, 500, 380, 4); Start-Process $path; Start-Sleep 7
Opens 'at first Ctrl + Up' $true $up; Page; Shot 'page'; $first = Saved
Row 0; Shot 'asking'; Tap 0x57; Shot 'only-w'; Is 'a letter alone changes nothing' $first (Saved)
[K]::keybd_event(0x12, 0, 0, $z); [K]::keybd_event(0x57, 0, 0, $z); Start-Sleep -Milliseconds 400; $seen = 0; 1..45 | ForEach-Object { [K]::keybd_event(0x57, 0, 0, $z); Start-Sleep -Milliseconds 33; if (Mission) { $seen++ } }; Is 'holding the new keys never opens it' 0 $seen; Shot 'held'; [K]::keybd_event(0x57, 0, 2, $z); [K]::keybd_event(0x12, 0, 2, $z)
Shot 'alt-w'; Is 'Alt + W is saved' '343 552 288 True True False' (Saved); Tap $altW; Shot 'mission'; Is 'Alt + W opens it' $true (Mission); Tap 0x1B; Opens 'the old Ctrl + Up' $false $up
Row 1; Tap $altW; Shot 'same-twice'; Opens 'Alt + W, now chosen twice,' $true $altW
Row 1; Tap $csJ; Shot 'ctrl-shift-j'; Is 'Ctrl + Shift + J is saved' '343 1610 288 True True False' (Saved); [void][S]::Raise($hn); Start-Sleep -Milliseconds 600; Tap $csJ; Shot 'app-windows'; Is 'Ctrl + Shift + J opens the app windows' $true (Mission); Tap 0x1B
Row 2; Tap (0x12, 0x20); Shot 'alt-space'; Is 'Alt + Space is saved and switched on' '343 1610 288 True True True' (Saved); Tap (0x12, 0x20); Shot 'search'; Tap 0x1B
Row 2; Tap (0x12, 0x51); Is 'Alt + Q is saved' '343 1610 337 True True True' (Saved); Tap (0x12, 0x51); Shot 'search-alt-q'; Tap 0x1B
Row 0; Tap 0x1B; Shot 'esc'; Opens 'Alt + W after Esc' $true $altW
Row 0; [S]::Click(1221, 221); Start-Sleep -Milliseconds 400; Shot 'clicked-elsewhere'; Opens 'Alt + W after a click elsewhere' $true $altW
Row 0; [void][S]::Raise($hn); Start-Sleep -Milliseconds 600; Opens 'Alt + W after another window came to the front' $true $altW
Row 0; Tap $down; Row 1; Tap $up; Is 'both changed places' '552 550 337 True True True' (Saved); Opens 'Ctrl + Down' $true $down
Row 0; Tap $up; Shot 'taken-by-the-other'; Row 1; Tap $down; Shot 'back'; Is 'and back' '550 552 337 True True True' (Saved); Opens 'Ctrl + Up' $true $up
Is 'another program takes Ctrl + Alt + J' $true ([K]::RegisterHotKey($z, 77, 3, 0x4A)); Row 0; Tap (0x11, 0x12, 0x4A); Shot 'nothing-happens'; Tap 0x1B; Is 'nothing changed' '550 552 337 True True True' (Saved)
Row 0; Tap $altW; Row 0; [S]::Click(593, 220); Start-Sleep -Milliseconds 900; Shot 'closed-while-asking'; Opens 'Alt + W after the window was closed' $true $altW
Start-Process $path -ArgumentList '--quit' -Wait; Start-Sleep 2; Is 'another program takes Ctrl + Down' $true ([K]::RegisterHotKey($z, 78, 2, 0x28)); Start-Process $path; Start-Sleep 7
Opens 'Alt + W after a new start' $true $altW; Page; Shot 'taken-at-start'
"running: $(@(Get-Process MacLook -ErrorAction SilentlyContinue).Count)"; Start-Process $path -ArgumentList '--quit' -Wait; Get-Content "$app\log.txt" | ForEach-Object { $_.Substring(0, [Math]::Min(150, $_.Length)) }; Remove-Item "$app\log.txt", "$app\settings.json" -ErrorAction SilentlyContinue; if (-not $note.HasExited) { $note.Kill() }; exit 0
