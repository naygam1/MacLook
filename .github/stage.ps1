# Clicks through Stage Manager on a clean PC, with coloured windows of its own, and takes pictures.
param($Exe, $Out, [switch]$Hide, [switch]$Probe)
$ErrorActionPreference = 'Continue'; Add-Type -AssemblyName System.Windows.Forms, System.Drawing; New-Item -ItemType Directory -Force $Out | Out-Null; $Out = (Resolve-Path $Out).Path
Add-Type -TypeDefinition @'
using System; using System.Text; using System.Diagnostics; using System.Threading; using System.Collections.Generic; using System.Runtime.InteropServices;
public static class S {
  public delegate bool E(IntPtr h, IntPtr l); [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, X, B; } [StructLayout(LayoutKind.Sequential)] public struct P { public int X, Y; }
  [DllImport("user32.dll")] static extern bool EnumWindows(E e, IntPtr l); [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h); [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h); [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
  [DllImport("user32.dll")] public static extern IntPtr GetShellWindow(); [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool ShowWindowAsync(IntPtr h, int c); [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r); [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(P p); [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y); [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, IntPtr e); [DllImport("user32.dll")] static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint a, uint b, out R r, uint f); [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool on); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId(); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint p);
  public static string Text(IntPtr h) { var s = new StringBuilder(200); GetWindowTextW(h, s, 200); return s.ToString(); } public static string Class(IntPtr h) { var s = new StringBuilder(200); GetClassNameW(h, s, 200); return s.ToString(); }
  public static string Place(IntPtr h) { R r; GetWindowRect(h, out r); return r.L + "," + r.T + " " + (r.X - r.L) + "x" + (r.B - r.T); } public static R Rect(IntPtr h) { R r; GetWindowRect(h, out r); return r; } public static R Work() { R r; SystemParametersInfoW(0x30, 0, out r, 0); return r; }
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DM { [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string n; public short sv, dv, size, ex; public int fields, x, y, o, fo; public short c, du, yr, tt, co; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string f; public short lp; public int bpp, w, h, fl, hz, a, b, d, e, g, i, j, k; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string d, int n, ref DM m); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(ref DM m, uint f);
  public static int Size(int w, int h) { var m = new DM(); m.size = (short)Marshal.SizeOf(typeof(DM)); EnumDisplaySettingsW(null, -1, ref m); m.w = w; m.h = h; m.fields = 0x180000; return ChangeDisplaySettingsW(ref m, 0); }
  [DllImport("user32.dll", SetLastError = true)] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f); [DllImport("user32.dll")] static extern long GetWindowLongPtrW(IntPtr h, int i);
  public static bool Put2(IntPtr h, IntPtr after, uint f) { return SetWindowPos(h, after, 0, 0, 0, 0, f); } public static void RightClick(int x, int y) { SetCursorPos(x, y); Thread.Sleep(120); mouse_event(8, 0, 0, 0, IntPtr.Zero); Thread.Sleep(40); mouse_event(16, 0, 0, 0, IntPtr.Zero); }
  public static bool Put(IntPtr h, IntPtr after) { return SetWindowPos(h, after, 0, 0, 0, 0, 0x13); } public static IntPtr LastTop() { var last = IntPtr.Zero; EnumWindows((h, _) => { if (IsWindowVisible(h) && (GetWindowLongPtrW(h, -20) & 8) != 0) last = h; return true; }, IntPtr.Zero); return last; }
  [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Spi(uint a, uint b, IntPtr v, uint f); [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW")] static extern bool Ask(uint a, uint b, out int v, uint f); [DllImport("user32.dll")] public static extern bool IsWindowArranged(IntPtr h);
  public static bool Along(bool on) { return Spi(0x25, on ? 1u : 0, IntPtr.Zero, 2); } public static bool Dock(bool on) { return Spi(0x91, 0, on ? (IntPtr)1 : IntPtr.Zero, 0); } public static int Docks() { int v; Ask(0x90, 0, out v, 0); return v; } public static bool Bounds(IntPtr h, int x, int y, int w, int hh) { return SetWindowPos(h, IntPtr.Zero, x, y, w, hh, 0x14); }
  public static string End(string t) { string s = ""; EnumWindows((h, _) => { if (Text(h) == t) { uint q; GetWindowThreadProcessId(h, out q); var o = System.Diagnostics.Process.GetProcessById((int)q); s += t + ": " + o.ProcessName + " "; if (o.ProcessName != "explorer" && o.ProcessName != "winlogon" && o.ProcessName != "csrss") o.Kill(); } return true; }, IntPtr.Zero); return s; }
  static bool Mine(string t) { foreach (var n in new[] { "Alpha", "Beta", "Gamma", "Delta", "Epsilon", "Zeta" }) if (t.StartsWith(n)) return true; return false; }
  /// The coloured windows, the cover and the desktop, front to back.
  public static string Order() { var l = new List<string>(); var d = GetShellWindow(); EnumWindows((h, _) => { if (h == d) l.Add("[DESKTOP]"); else if (IsWindowVisible(h)) { var t = Text(h); if (Mine(t)) l.Add((IsIconic(h) ? "(" + t + ")" : t) + ((GetWindowLongPtrW(h, -20) & 8) != 0 ? "!!" : "")); else if (Class(h) == "MacLookStage") l.Add("[COVER]"); else if (t != "" && t != "MacLook" && Place(h) != "0,0 0x0") l.Add("{" + (IsIconic(h) ? "min " : "") + (GetWindowLongPtrW(h, -20) & 8) + " " + Class(h) + "}"); } return true; }, IntPtr.Zero); return string.Join(" > ", l) + "   keyboard: " + (Text(GetForegroundWindow()) + " " + Class(GetForegroundWindow())).Trim(); }
  public static string At(int x, int y) { return Class(WindowFromPoint(new P { X = x, Y = y })); }
  /// A free spot of the desktop.
  public static P Free() { for (int y = 200; y < 900; y += 40) for (int x = 1880; x > 300; x -= 40) if (At(x, y) == "MacLookStage") return new P { X = x, Y = y }; return new P { X = -1 }; }
  public static void Move(int x, int y) { SetCursorPos(x, y); } public static void Down() { mouse_event(2, 0, 0, 0, IntPtr.Zero); } public static void Up() { mouse_event(4, 0, 0, 0, IntPtr.Zero); }
  public static void Click(int x, int y) { SetCursorPos(x, y); Thread.Sleep(120); Down(); Thread.Sleep(40); Up(); }
  public static void Slide(int x0, int y0, int x1, int y1, int ms) { var c = Stopwatch.StartNew(); while (c.ElapsedMilliseconds < ms) { double t = c.ElapsedMilliseconds / (double)ms; t = t * t * (3 - 2 * t); SetCursorPos((int)(x0 + (x1 - x0) * t), (int)(y0 + (y1 - y0) * t)); Thread.Sleep(8); } SetCursorPos(x1, y1); }
  public static void Keys(params byte[] k) { foreach (var b in k) keybd_event(b, 0, (uint)(b > 0x20 && b < 0x29 ? 1 : 0), IntPtr.Zero); Thread.Sleep(30); for (int i = k.Length - 1; i >= 0; i--) keybd_event(k[i], 0, (uint)(2 | (k[i] > 0x20 && k[i] < 0x29 ? 1 : 0)), IntPtr.Zero); }
  public static bool Raise(IntPtr h) { uint p; uint me = GetCurrentThreadId(), t = GetWindowThreadProcessId(GetForegroundWindow(), out p); keybd_event(0xFC, 0, 0, IntPtr.Zero); keybd_event(0xFC, 0, 2, IntPtr.Zero); AttachThreadInput(me, t, true); SetForegroundWindow(h); AttachThreadInput(me, t, false); Thread.Sleep(60); return GetForegroundWindow() == h; }
  public static IntPtr Yellow() { var hit = IntPtr.Zero; var mine = new HashSet<uint>(); foreach (var p in Process.GetProcessesByName("MacLook")) mine.Add((uint)p.Id); EnumWindows((h, l) => { uint pid; GetWindowThreadProcessId(h, out pid); R r; if (hit != IntPtr.Zero || !mine.Contains(pid) || !IsWindowVisible(h) || !GetWindowRect(h, out r) || r.X - r.L != 72 || r.B - r.T != 26) return true; hit = h; Click((r.L + r.X) / 2, (r.T + r.B) / 2); return true; }, IntPtr.Zero); return hit; }
}
'@ -ErrorAction Stop
[void][S]::SetProcessDPIAware(); "screen: $([S]::Size(1920, 1080))"; "windows move along: $([S]::Along($true))"; Start-Sleep 1; $clock = [Diagnostics.Stopwatch]::StartNew(); $n = 0; $jpg = [Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'; $q = New-Object Drawing.Imaging.EncoderParameters 1; $q.Param[0] = New-Object Drawing.Imaging.EncoderParameter ([Drawing.Imaging.Encoder]::Quality), 82L
function Grab { $b = New-Object Drawing.Bitmap 1920, 1080; $g = [Drawing.Graphics]::FromImage($b); try { $g.CopyFromScreen(0, 0, 0, 0, $b.Size) } catch { }; $g.Dispose(); $b }
function Keep($b, $name) { $script:n++; $b.Save((Join-Path $Out ('{0:00}-{1}.jpg' -f $script:n, $name)), $jpg, $q); $b.Dispose() }
function Say($t) { '{0,7:0.00}  {1,-44} {2}' -f $clock.Elapsed.TotalSeconds, $t, [S]::Order() }
function Shot($name, $wait = 1200) { Start-Sleep -Milliseconds $wait; Keep (Grab) $name; Say $name }
function Film($name, $count = 9) { $t0 = $clock.ElapsedMilliseconds; $l = 1..$count | ForEach-Object { [pscustomobject]@{ t = $clock.ElapsedMilliseconds - $t0; b = Grab } }; $l | ForEach-Object { Keep $_.b "$name-$('{0:0000}' -f $_.t)ms" } }
function Card($i, $count) { $w = [S]::Work(); [int](($w.T + $w.B) / 2 + ($i - ($count - 1) / 2) * 136) }
$csc = Get-ChildItem C:\Windows\Microsoft.NET\Framework*\v4*\csc.exe | Select-Object -First 1; foreach ($a in 'Alpha', 'Beta', 'Gamma', 'Delta', 'Epsilon', 'Zeta') { & $csc /nologo /target:winexe "/out:$Out\$a.exe" "$PSScriptRoot\win.cs" }
$app = Split-Path (Split-Path (Resolve-Path $Exe)); $path = (Resolve-Path $Exe).Path; Set-Content "$app\settings.json" ('{ "Stage": true, "StageHide": ' + "$([bool]$Hide)".ToLower() + ' }'); (New-Object -ComObject Shell.Application).MinimizeAll(); Start-Sleep 1
$p = @{}; function Win($name, $say) { $script:p[$name] = Start-Process "$Out\$name.exe" "$name $say" -PassThru; Start-Sleep -Milliseconds 900; $script:p[$name].Refresh() }
Win 'Delta' '#8e44ad 100 100 700 500 max'; Win 'Alpha' '#c0392b 60 160 900 600 two'; Win 'Beta' '#2980b9 700 300 900 600 box'; Win 'Gamma' '#27ae60 1200 180 600 460'
[S]::End('System Properties') + [S]::End('Performance Options'); Start-Sleep 1; Say 'before'
if ($Probe) {
  $h = $p['Alpha'].MainWindowHandle
  function Drag($t, $mid, $edge, $after) {
    [void][S]::ShowWindowAsync($h, 9); [S]::Keys(0x1B); Start-Sleep -Milliseconds 300; [void][S]::Bounds($h, 500, 300, 900, 600); [void][S]::Raise($h); Start-Sleep -Milliseconds 300; [S]::Move(700, 314); Start-Sleep -Milliseconds 150; [S]::Down(); [S]::Slide(700, 314, 300, 500, 300); if ($mid) { "  halfway: $(& $mid)" }; [S]::Slide(300, 500, 0, 520, 300); Start-Sleep -Milliseconds 300; if ($edge) { "  at the edge: $(& $edge)"; [S]::Slide(0, 520, 0, 560, 200); Start-Sleep -Milliseconds 200 }
    [S]::Up(); if ($after) { "  after: $(& $after)" }; foreach ($w in 50, 300, 900) { Start-Sleep -Milliseconds $w; "$t +$w ms: $([S]::Place($h)) arranged $([S]::IsWindowArranged($h)), keyboard: $([S]::Class([S]::GetForegroundWindow())) $([S]::Text([S]::GetForegroundWindow()))" }; "  docking is on: $([S]::Docks()); set back: $([S]::Dock($true))"; Shot ($t -replace '\W+', '-') 100
  }
  Drag 'plain'; Drag 'off halfway' { [S]::Dock($false) }; Drag 'off at the edge' $null { [S]::Dock($false) }; Drag 'taken away at once' $null $null { [S]::ShowWindowAsync($h, 4); [S]::Bounds($h, 500, 300, 900, 600) }; Drag 'plain again'
  $p.Values | ForEach-Object { if (-not $_.HasExited) { $_.Kill() } }; Remove-Item "$Out\*.exe" -ErrorAction SilentlyContinue; exit 0
}
explorer.exe $path; Start-Sleep 6; Shot 'start' 4000; "work area: $([S]::Work().L),$([S]::Work().T) to $([S]::Work().X),$([S]::Work().B); left edge: $([S]::At(90, (Card 0 3)))"
if ($Hide) {
  [S]::Move(900, 500); Shot 'hidden'; [S]::Move(1, 520); Film 'edge' 8; Shot 'edge-shown' 500; [S]::Move(900, 700); Shot 'edge-gone' 900
} else {
  [S]::Click(90, (Card 0 3)); Film 'pick'; Shot 'picked'
  $f = [S]::Free(); "free spot: $($f.X),$($f.Y)"; [S]::Click($f.X, $f.Y); Film 'desk' 7; Shot 'desktop'; "at the free spot now: $([S]::At($f.X, $f.Y))"; [S]::Click(38, 40); Shot 'icon' 700
  [S]::Click(90, (Card 1 4)); Film 'back' 7; Shot 'back-again'; "Delta still full: $([S]::IsZoomed($p['Delta'].MainWindowHandle))"
  $f = [S]::Free(); [S]::Click($f.X, $f.Y); Start-Sleep -Milliseconds 1500; Say 'desktop again'; Win 'Zeta' '#16a085 620 260 760 520'; Film 'zeta' 5; Shot 'new-on-desktop'; $p['Zeta'].Kill(); Shot 'zeta-closed'
  [S]::Click(90, (Card 0 3)); Film 'full' 5; Shot 'full-picked'; "Delta full: $([S]::IsZoomed($p['Delta'].MainWindowHandle)) at $([S]::Place($p['Delta'].MainWindowHandle))"
  [S]::Keys(0x5B, 0x44); Shot 'win-d'; [S]::Click(90, (Card 2 4)); Film 'after-d' 7; Shot 'win-d-picked'; [S]::Keys(0x5B, 0x44); Start-Sleep 1; [S]::Keys(0x5B, 0x44); Film 'd-d' 5; Shot 'win-d-twice'
  $y = Card 0 3; [S]::Move(90, $y); Start-Sleep -Milliseconds 150; [S]::Down(); [S]::Slide(90, $y, 1000, 560, 500); Film 'drag' 2; [S]::Up(); Film 'join' 6; Shot 'joined'
  function Pull($name, $ours) { $h = [S]::GetForegroundWindow(); $r = [S]::Rect($h); "in front: $([S]::Text($h)) at $([S]::Place($h))"; $x = if ($ours) { $r.X - 70 } else { $r.L + 200 }; [S]::Move($x, $r.T + 14); Start-Sleep -Milliseconds 150; [S]::Down(); [S]::Slide($x, ($r.T + 14), 90, 540, 600); Film "pull$name" 2; [S]::Up(); Film "leave$name" 6; Shot "left$name"; Start-Sleep 2; Say '  2 s later'; "its real place now: $([S]::Place($h)), full: $([S]::IsZoomed($h)), arranged: $([S]::IsWindowArranged($h))" }
  Pull '-a'; Pull '-b' $true; [S]::Click(90, (Card 0 4)); Film 'return' 7; Shot 'returned'; $h = [S]::GetForegroundWindow(); "back: $([S]::Text($h)) at $([S]::Place($h)), full: $([S]::IsZoomed($h))"
  function Bring($name, $count) { foreach ($k in 0..($count - 1)) { [S]::Click(90, (Card $k $count)); Start-Sleep -Milliseconds 1100; if ([S]::Text([S]::GetForegroundWindow()) -eq $name) { return "$name was card $k" } }; "$name not found" }
  $d = $p['Delta'].MainWindowHandle; Bring 'Delta' 4; "Delta at $([S]::Place($d)), full: $([S]::IsZoomed($d))"; Pull '-full'; [S]::Click(90, (Card 0 5)); Film 'full-again' 6; Shot 'full-returned'; "Delta at $([S]::Place($d)), full: $([S]::IsZoomed($d))"; [void][S]::ShowWindowAsync($d, 9); Shot 'full-small' 700; "Delta at $([S]::Place($d)), full: $([S]::IsZoomed($d))"
  $r = [S]::Rect($d); [S]::Move($r.L + 3, 500); Start-Sleep -Milliseconds 150; [S]::Down(); [S]::Slide(($r.L + 3), 500, 100, 500, 500); Film 'wider' 1; [S]::Up(); Shot 'widened'; "Delta at $([S]::Place($d))"
  [S]::Keys(0x11, 0x26); Film 'mission' 5; Shot 'mission-open'; [S]::Keys(0x1B); Film 'mission-shut' 5; Shot 'mission-gone'
  Win 'Epsilon' '#d35400 500 250 800 560'; Film 'new' 6; Shot 'new-window'; $p['Epsilon'].Kill(); Film 'closed' 6; Shot 'closed-window'
  $h = [S]::GetForegroundWindow(); "in front: $([S]::Text($h)); yellow button: $([S]::Yellow() -ne 0)"; Film 'yellow' 6; Shot 'minimized'; [void][S]::ShowWindowAsync($h, 9); Film 'restore' 6; Shot 'restored'
  $g = $p['Gamma'].MainWindowHandle; "Windows brings Gamma to the front: $([S]::Raise($g))"; Film 'raise' 6; Shot 'raised'
}
Start-Process $path -ArgumentList '--quit' -Wait; Shot 'after-quit' 2500
'==== its own log'; Get-Content "$app\log.txt" -ErrorAction SilentlyContinue
'==== crashes'; Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'Application Error', '.NET Runtime' } -MaxEvents 4 -ErrorAction SilentlyContinue | ForEach-Object { "$($_.TimeCreated) $($_.Message)" }
$p.Values | ForEach-Object { if (-not $_.HasExited) { $_.Kill() } }; Remove-Item "$app\log.txt", "$Out\*.exe" -ErrorAction SilentlyContinue; exit 0
