# Runs one test exe on the desktop of the caller (run_all.ps1 calls this through hidden.ps1).
param([string]$Path)
$root = Split-Path -Parent $PSScriptRoot
$log = Join-Path $env:TEMP ('cheok_exe_' + [guid]::NewGuid().ToString('N') + '.txt')
$p = Start-Process -FilePath $Path -WorkingDirectory $root -PassThru -RedirectStandardOutput $log
$null = $p.Handle
if (-not $p.WaitForExit(400000)) { $p.Kill(); 'TIMEOUT'; exit 99 }
Remove-Item $log -ErrorAction SilentlyContinue
"exit code $($p.ExitCode)"
