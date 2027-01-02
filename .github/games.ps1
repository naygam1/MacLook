# Is a game left alone? With a window that behaves like one, in a folder where Steam keeps its games.
param([string]$Exe, [string]$Out); New-Item -ItemType Directory -Force $Out | Out-Null; $Exe = (Resolve-Path $Exe).Path; $home1 = Split-Path (Split-Path $Exe)
Add-Type -ReferencedAssemblies System.Drawing.Common, System.Drawing.Primitives, System.Windows.Forms, System.Collections, System.Console, Microsoft.Win32.Primitives @'
using System; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class Z {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rt, B; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string t); [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] static extern long GetWindowLongPtrW(IntPtr h, int i); [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
  public static string Size() { return GetSystemMetrics(0) + "x" + GetSystemMetrics(1); }
  static IEnumerable<R> Ours(string cls) { for (IntPtr h = IntPtr.Zero; (h = FindWindowEx(IntPtr.Zero, h, cls, null)) != IntPtr.Zero;) if (IsWindowVisible(h) && (GetWindowLongPtrW(h, -20) & 0x20) == 0) { R r; GetWindowRect(h, out r); yield return r; } }
  public static bool Bar() { foreach (var r in Ours("MacLookWindow")) if (r.T == 0 && r.L == 0 && r.Rt - r.L >= 800 && r.B - r.T < 60) return true; return false; }
  public static bool Dock() { foreach (var r in Ours("MacLookWindow")) if (r.T > 400 && r.B - r.T < 160 && r.Rt - r.L > 200) return true; return false; }
  public static bool Lights() { foreach (var r in Ours("MacLookWindow")) if (r.Rt - r.L < 110 && r.B - r.T < 50) return true; return false; }
  public static int Lids() { int n = 0; foreach (var r in Ours("MacLookLid")) n++; return n; }
}
'@
$all = [Collections.Generic.List[string]]::new(); function Test-It($what, $ok, $but = '') { $l = "$(if ($ok) { 'ok     ' } else { 'WRONG  ' })$what$(if (-not $ok) { ": $but" })"; $all.Add($l); $l }
function Get-Main { (Get-CimInstance Win32_Process -Filter "Name = 'MacLook.exe'" | Where-Object { $_.CommandLine -notmatch '--(guard|quit|shot|film)' }).ProcessId }
function Save-Screen($n) { $b = New-Object Drawing.Bitmap ([Windows.Forms.SystemInformation]::VirtualScreen.Width), ([Windows.Forms.SystemInformation]::VirtualScreen.Height); $g = [Drawing.Graphics]::FromImage($b); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $b.Save((Join-Path (Resolve-Path $Out) "$n.png")); $g.Dispose(); $b.Dispose() }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
# waits until dock and bar are there (or gone) and says how long it took
function Wait-For([bool]$there, $max = 6000) { $t = [Diagnostics.Stopwatch]::StartNew(); while ($t.ElapsedMilliseconds -lt $max) { if ([Z]::Dock() -eq $there -and [Z]::Bar() -eq $there) { return [int]$t.ElapsedMilliseconds }; Start-Sleep -Milliseconds 15 }; -1 }
$dir = 'C:\Play\steamapps\common\Test Game'; New-Item -ItemType Directory -Force $dir | Out-Null; $cs = (Resolve-Path "$PSScriptRoot\game.cs").Path
powershell -NoProfile -Command "Add-Type -Path '$cs' -OutputAssembly '$dir\game.exe' -OutputType WindowsApplication -ReferencedAssemblies System.Windows.Forms, System.Drawing"; "the test game is there: $(Test-Path "$dir\game.exe"), screen $([Z]::Size())"
function Send-Game($c) { Set-Content "$dir\do.txt" $c -NoNewline }
foreach ($known in $false, $true) {
"== $(if ($known) { 'he has said that it is a game' } else { 'a game that nobody knows' })"; Set-Content "$home1\settings.json" $(if ($known) { '{ "Games": { "game.exe": true } }' } else { '{ }' })
Start-Process $Exe; Start-Sleep 14; $id = Get-Main; Test-It 'dock and bar are there at first' (([Z]::Dock()) -and ([Z]::Bar())); $n = Start-Process notepad -PassThru; Start-Sleep 5; Test-It 'a normal window gets the round buttons' ([Z]::Lights()) 'none'; Save-Screen 'notepad'
$g = Start-Process "$dir\game.exe" -PassThru; $ms = Wait-For $false; Test-It 'a game without a border: dock and bar are gone' ($ms -ge 0) 'still there'; "       after $ms ms, with its start"; Start-Sleep 2; Save-Screen 'full'
Send-Game 'resolution'; Start-Sleep 9; $said = Get-Content "$dir\said.txt" -ErrorAction SilentlyContinue; "       other resolution: $said, screen now $([Z]::Size())"; Test-It 'another resolution: still gone' (-not [Z]::Dock() -and -not [Z]::Bar()) 'they came back'; Test-It 'it did not start again' ((Get-Main) -eq $id) "$id became $(Get-Main)"; Save-Screen 'resolution'
Send-Game 'resolution back'; Start-Sleep 4; Test-It 'the old resolution: still gone' (-not [Z]::Dock() -and -not [Z]::Bar()) 'they came back'
Send-Game 'window'; $ms = Wait-For $true; Test-It 'the game in a window: dock and bar are there' ($ms -ge 0) 'missing'; "       after $ms ms"; Start-Sleep 3; if ($known) { Test-It 'no round buttons for it' (-not [Z]::Lights()) 'it has them' }; Save-Screen "window-$known"
Send-Game 'large window'; Start-Sleep 4; Test-It 'a window as large as the screen, with its title bar: they stay' (([Z]::Dock()) -and ([Z]::Bar())) 'gone'; Save-Screen 'large'
Send-Game 'full'; $ms = Wait-For $false 4000; Test-It 'full again: gone' ($ms -ge 0) 'still there'; "       after $ms ms"
Send-Game 'quit'; $ms = Wait-For $true; Test-It 'the game is over: they are back' ($ms -ge 0) 'missing'; "       after $ms ms"; Start-Sleep 6; Test-It 'still the same program' ((Get-Main) -eq $id) "$id became $(Get-Main)"
& $Exe --quit; Start-Sleep 5; if (-not $n.HasExited) { $n.Kill() } }
$g = Start-Process "$dir\game.exe" -PassThru; Start-Sleep 3; & $Exe --quit; Start-Sleep 5; $seen = $false; Start-Process $Exe; for ($i = 0; $i -lt 400; $i++) { if ([Z]::Dock() -or [Z]::Bar()) { $seen = $true }; Start-Sleep -Milliseconds 20 }; Test-It 'started in the middle of a game: never seen' (-not $seen) 'it was seen'; Send-Game 'quit'; $ms = Wait-For $true; Test-It 'and there when the game is over' ($ms -ge 0) 'missing'
"$(if ($all | Where-Object { $_ -like 'WRONG*' }) { 'NOT GOOD' } else { 'all good' })"; '== its log'; Get-Content "$home1\log.txt" -ErrorAction SilentlyContinue
