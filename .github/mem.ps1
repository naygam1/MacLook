param([string[]]$Exe)
foreach ($e in $Exe) {
  $dir = Split-Path (Split-Path $e); $t = [Diagnostics.Stopwatch]::StartNew(); $p = Start-Process $e -PassThru; $l = @()
  foreach ($at in 6, 20, 45) { while ($t.Elapsed.TotalSeconds -lt $at) { Start-Sleep -Milliseconds 200 }; $w = Get-CimInstance Win32_PerfRawData_PerfProc_Process -Filter "IDProcess=$($p.Id)"; $p.Refresh(); $l += "after $at s: own RAM {0:n0} MB, asked for {1:n0} MB, {2:n1} s of work" -f ($w.WorkingSetPrivate/1MB), ($w.PrivateBytes/1MB), $p.TotalProcessorTime.TotalSeconds }
  "$e  ({0:n0} MB)" -f ((Get-Item $e).Length/1MB); $l; Get-Process MacLook -ErrorAction SilentlyContinue | Stop-Process -Force; Start-Sleep 4
}
