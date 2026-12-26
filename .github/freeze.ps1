# freezes and crashes the program on purpose: does the guard bring it back, and does it stay away when it should?
param([string]$Exe, [string]$Out); New-Item -ItemType Directory -Force $Out | Out-Null; $Exe = (Resolve-Path $Exe).Path
Add-Type 'using System; using System.Runtime.InteropServices; public static class Z { [DllImport("ntdll.dll")] public static extern int NtSuspendProcess(IntPtr h); [DllImport("kernel32.dll")] public static extern bool TerminateProcess(IntPtr h, uint code); [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t); [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h); }'
function Get-Main { (Get-CimInstance Win32_Process -Filter "Name = 'MacLook.exe'" | Where-Object { $_.CommandLine -notmatch '--(guard|quit|shot|film)' }).ProcessId }
function Show-State($what) { "{0:HH:mm:ss} {1,-34} main: {2,-6} copies: {3}  taskbar visible: {4}" -f (Get-Date), $what, ((Get-Main) -join ','), @(Get-Process MacLook -ErrorAction SilentlyContinue).Count, [Z]::IsWindowVisible([Z]::FindWindow('Shell_TrayWnd', [NullString]::Value)) }
function Test-Back($what, $old, $want) { $now = $null; for ($i = 0; $i -lt 15; $i++) { Start-Sleep 3; $now = Get-Main; if ($now -and $now -ne $old) { break }; if (-not $want -and $i -ge 3) { break } }; Start-Sleep 5; Show-State $what; $back = [bool]($now -and $now -ne $old); "$(if ($back -eq $want) { 'ok     ' } else { 'WRONG  ' })${what}: started again = $back" }
New-Item -ItemType Directory -Force "$Out\copies" | Out-Null; & $Exe --shot (Resolve-Path "$Out\copies").Path copies | Out-Null; Get-Content "$Out\copies\*.txt"
Show-State 'before'; Start-Process $Exe; Start-Sleep 72; Show-State 'runs for a minute'; $a = Get-Main
[void][Z]::NtSuspendProcess((Get-Process -Id $a).Handle); Show-State 'frozen'; Test-Back 'frozen' $a $true
$b = Get-Main; Stop-Process -Id $b -Force; Test-Back 'ended by hand' $b $false
Start-Process $Exe; Start-Sleep 70; $c = Get-Main; Show-State 'runs again'; [void][Z]::TerminateProcess((Get-Process -Id $c).Handle, 3221225477); Test-Back 'crashed' $c $true
$d = Get-Main; [void][Z]::TerminateProcess((Get-Process -Id $d).Handle, 3221225477); Test-Back 'crashed at once' $d $false
'== its log'; Get-Content (Join-Path (Split-Path (Split-Path $Exe)) 'log.txt') -ErrorAction SilentlyContinue
