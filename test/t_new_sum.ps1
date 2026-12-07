# 합계 검산: 원래 '합계검산기'와 같은 답인지(가짜 시험 파일 · 임시 폴더 복사본), 원본 안 건드림, 창.
param([string]$Exe)
. (Join-Path $PSScriptRoot 'lib.ps1')
$orig = Join-Path $root '..\..\..\합계검산기'
$origExe = Join-Path $orig 'HapgyeCheck.exe'
$env:HAPGYE_MEMORY = Join-Path $tmp 'orig_memory.txt'   # 원래 폴더의 기억 파일을 안 만들게
$main = New-Main 900 640
$n = 0
foreach ($name in '가짜시험.xlsx', '가짜시험2.xlsx') {
  $src = Join-Path $orig "시험\$name"
  if (-not (Test-Path $src) -or -not (Test-Path $origExe)) { "  건너뜀 $name (원래 합계검산기 없음)"; continue }
  $n++
  $a = Join-Path $tmp "a$n"; $b = Join-Path $tmp "b$n"; New-Item -ItemType Directory -Force $a, $b | Out-Null
  Copy-Item $src $a; Copy-Item $src $b
  $res = Join-Path $a 'out.txt'
  $p = Start-Process -FilePath $origExe -ArgumentList '--test', "`"$a\$name`"", "`"$res`"" -PassThru -WindowStyle Hidden
  $null = $p.WaitForExit(60000)
  $want = @(Get-Content $res -Encoding UTF8 | Where-Object { $_ -match '!' -and $_ -match '\[L' })
  $before = (Get-FileHash "$b\$name").Hash
  $r = SInv 'Hapgye.Checker' 'Run' @("$b\$name")
  $got = @($r.Issues | ForEach-Object { "$($_.Sheet)!$($_.Ref) [L$($_.Level) $($_.Kind)] $($_.Reason)" })
  Check "$name 원래 프로그램과 같은 답" (($want -join "`n") -ceq ($got -join "`n") -and $want.Count -gt 0) "($($got.Count)건)"
  Check "$name 원본 그대로" ((Get-FileHash "$b\$name").Hash -eq $before)
  Check "$name 검사본 새로 저장" ($r.Output -and (Test-Path $r.Output) -and $r.Output -ne "$b\$name")
}
Check '기억 파일은 척척 data 안' ((SInv 'Hapgye.Memory' 'PathFile' @()) -eq (Join-Path $tmp '합계검산_기억.txt'))

$f = New-I 'SumCheckForm' @()
$f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point -30000,-30000; $f.Show(); Pump 700; $null = SInv 'Soft' 'Skin' @($f); Pump 300
$null = Inv $f 'CheckNow' @("$tmp\없음.xls")
Check '옛 형식 안내' ((F $f 'summary').Text.Length -gt 10 -and -not (F $f 'open').Enabled) (F $f 'summary').Text
Set-Content "$tmp\깨진.xlsx" 'not a zip'
$null = Inv $f 'CheckNow' @("$tmp\깨진.xlsx")
Check '깨진 파일은 안내만' ((F $f 'summary').Text.Length -gt 10 -and -not (F $f 'open').Enabled) (((F $f 'summary').Text -split "`n")[0])
if ($n -gt 0) {
  Copy-Item (Join-Path $orig '시험\가짜시험.xlsx') "$tmp\창시험.xlsx"
  $null = Inv $f 'CheckNow' @("$tmp\창시험.xlsx")
  Check '창 목록에 나옴' ((F $f 'list').Items.Count -gt 0 -and (F $f 'open').Enabled) "($((F $f 'list').Items.Count)줄)"
  Pump 300; Shot-Settings $f 'new_sum'
  # 뒤에서 검사하는 길(끌어다 놓기와 같은 함수)
  $null = Inv $f 'Check' @("$tmp\창시험.xlsx"); Pump 2500
  Check '뒤에서 검사 끝' (-not (F $f 'busy') -and (F $f 'list').Items.Count -gt 0)
}
# ── 정상 기억: 파일을 못 읽거나 못 쓸 때 예전 기억이 남아야 해요
$memFile = Join-Path $tmp '합계검산_기억.txt'
Remove-Item $memFile -ErrorAction SilentlyContinue
function Entry($cell) { $d = New-Object 'System.Collections.Generic.Dictionary[string,string[]]'; $d.Add("S|$cell|k", [string[]]('S', $cell, 'k', "H$cell")); return ,$d }
function Lines { @(Get-Content $memFile -Encoding UTF8 | Where-Object { $_ -and $_[0] -ne '#' }).Count }
foreach ($c in 'A1', 'A2', 'A3') { $null = SInv 'Hapgye.Memory' 'Merge' @('키', (Entry $c)) }
Check '기억 3줄 준비' ((Lines) -eq 3)
# 읽기는 막히고 쓰기는 되는 잠금(고치기 전에는 여기서 3줄이 1줄로 덮였어요)
$lock = New-Object IO.FileStream $memFile, 'Open', 'Read', 'Write'
$m = SInv 'Hapgye.Memory' 'Merge' @('키', (Entry 'B1')); $c = SInv 'Hapgye.Memory' 'Clear' @('키')
$lock.Dispose()
Check '못 읽으면 Merge 는 안 씀' ($m -eq $false -and (Lines) -eq 3) "($((Lines))줄 · $m)"
Check '못 읽으면 지우기도 안 함' ($c -eq -1 -and (Lines) -eq 3) "($c)"
# 읽기는 되고 바꿔치기가 막히는 잠금
$lock = New-Object IO.FileStream $memFile, 'Open', 'Read', 'Read'
$m = SInv 'Hapgye.Memory' 'Merge' @('키', (Entry 'B1'))
$lock.Dispose()
Check '못 쓰면 원본 그대로 · 임시 파일 안 남음' ($m -eq $false -and (Lines) -eq 3 -and -not (Test-Path "$memFile.tmp")) "($((Lines))줄)"
$m = SInv 'Hapgye.Memory' 'Merge' @('키', (Entry 'B1'))
Check '풀리면 정상으로 더함' ($m -eq $true -and (Lines) -eq 4 -and -not (Test-Path "$memFile.tmp")) "($((Lines))줄)"
if ($n -gt 0) {
  $lock = New-Object IO.FileStream $memFile, 'Open', 'Read', 'None'
  $null = Inv $f 'CheckNow' @("$tmp\창시험.xlsx")
  $lock.Dispose()
  Check '검사 중에 못 읽으면 창에 알림' ((F $f 'memo').Text -like '*기억 파일을*' -and (F $f 'list').Items.Count -gt 0) (F $f 'memo').Text
}
$f.Dispose()
Done $main
