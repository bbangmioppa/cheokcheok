# Run every test: build the 3 test exes, then run them and the .ps1 tests on a hidden desktop. No real input.
# usage: powershell -NoProfile -ExecutionPolicy Bypass -File test\run_all.ps1   (after build.bat)
param([string]$Exe)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
$root = Split-Path -Parent $PSScriptRoot
if (-not $Exe) { $Exe = Join-Path $root 'CheokCheok.exe' }
Set-Location $root
Remove-Item 'ideas-results.log', 'test\schedule-results.log', 'test\autopress-results.log' -ErrorAction SilentlyContinue
foreach ($t in @(@('test\ScheduleTests.exe', 'TEST'), @('test\AutoPressTests.exe', 'APTEST'), @('ideas_test.exe', 'IDEATEST'))) {
    $o = cmd /c ".\build.bat $($t[0]) $($t[1])"
    if (-not ($o -match 'BUILD OK') -or ($o -match ': error ')) { "== BUILD FAILED $($t[0])"; $o | Select-String 'error' | Select-Object -First 8; continue }
    $o = & (Join-Path $PSScriptRoot 'hidden.ps1') -Script 'exe.ps1' -ArgLine "-Path '$(Join-Path $root $t[0])'" -TimeoutSec 420
    "== $($t[0]) $($o -join ' ')"
}
foreach ($f in 'ideas-results.log', 'test\schedule-results.log', 'test\autopress-results.log') {
    if (Test-Path $f) { "-- $f"; Get-Content $f -Encoding UTF8 | Select-String '^FAIL|^== |ALL PASS|실패 \d' | Select-Object -Last 8 }
}
foreach ($s in Get-ChildItem $PSScriptRoot -Filter 't_*.ps1') {
    $arg = "-Exe '$Exe'"
    if ($s.BaseName -eq 't_shots') { $arg += " -Dir '$(Join-Path $root 'shots')' -Tag 'all' -Scale 1 -Mode '어둡게' -Only ''" }
    $o = & (Join-Path $PSScriptRoot 'hidden.ps1') -Script $s.Name -ArgLine $arg -TimeoutSec 200
    "-- $($s.BaseName)"; $o | Select-String '^FAIL|실패|== 끝 코드|시험 중 오류|== 통과' | Select-Object -Last 8
}
