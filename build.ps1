# Rebuilds Mac Look after a change in src, then swaps it in. A failed build leaves the running one alone.
$app = "$PSScriptRoot\app\MacLook.exe"; $new = "$PSScriptRoot\src\obj\new"
$skin = "$PSScriptRoot\skin"; $more = if (Test-Path "$skin\skin.json") { "-p:AssemblyTitle=$((Get-Content "$skin\skin.json" -Raw -Encoding utf8 | ConvertFrom-Json).Name)"; "-p:ApplicationIcon=$skin\icon.ico" } # another name and icon (see src\Skin.cs)
$out = dotnet build "$PSScriptRoot\src\MacLook.csproj" -c Release -o $new -v q --nologo @more 2>&1
if ($LASTEXITCODE) { $out | Select-String 'error' | Select-Object -Unique; return }
function Running { Get-Process MacLook -ErrorAction SilentlyContinue | Where-Object Path -eq $app }
if (Test-Path $app) { Start-Process $app -ArgumentList '--quit' -Wait }
for ($i = 0; $i -lt 40 -and (Running); $i++) { Start-Sleep -Milliseconds 300 }
if (Running) { 'The old copy is still running, nothing was changed.'; return }
New-Item "$PSScriptRoot\app" -ItemType Directory -Force | Out-Null
Remove-Item "$PSScriptRoot\app\*" -Recurse -Force
Copy-Item "$new\*" "$PSScriptRoot\app" -Recurse -Force
explorer.exe $app # through Explorer, so it runs on its own and not as a part of whatever started this script
'built and started'
