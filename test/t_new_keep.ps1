# 켜 두기: 화면 꺼짐 방지(Windows 에 실제로 걸리고 풀리는지) · 꺼진 프로그램 다시 켜기(사람 우선·1분 5번·진짜 exe)
param([string]$Exe)
. (Join-Path $PSScriptRoot 'lib.ps1')
Add-Type -TypeDefinition 'using System.Runtime.InteropServices; public static class Es { [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f); }'
$ES = [uint32]'0x80000000'
$main = New-Main 900 640

Check '켜기' (SInv 'KeepAwake' 'Set' @($true))
Check 'Windows 에 걸림(컴퓨터+화면)' ([Es]::SetThreadExecutionState($ES) -eq [uint32]'0x80000003')
SInv 'Store' 'SetBool' @('꺼짐방지.화면', $false) | Out-Null
Check '화면 끄기 허용으로 켜기' (SInv 'KeepAwake' 'Set' @($true))
Check 'Windows 에 걸림(컴퓨터만)' ([Es]::SetThreadExecutionState($ES) -eq [uint32]'0x80000001')
Check '끄기' (SInv 'KeepAwake' 'Set' @($false))
Check '풀림' ([Es]::SetThreadExecutionState($ES) -eq $ES)

$rv = T 'Revive'
Check 'exe 아니면 거절' ((SInv 'Revive' 'Add' @("$tmp\a.txt")) -ne $null)
Check '없는 파일 거절' ((SInv 'Revive' 'Add' @("$tmp\none.exe")) -ne $null)
$name = 'cheok_revive_' + [guid]::NewGuid().ToString('N').Substring(0, 8)
$prog = Join-Path $tmp "$name.exe"
Add-Type -TypeDefinition "public static class P$name { public static void Main() { System.Threading.Thread.Sleep(30000); } }" -OutputAssembly $prog -OutputType WindowsApplication
Check '넣기' ((SInv 'Revive' 'Add' @($prog)) -eq $null)
Check '겹치면 거절' ((SInv 'Revive' 'Add' @($prog)) -ne $null)
$null = SInv 'Revive' 'Load' @()
$items = GetS 'Revive' 'Items'
Check '저장·다시 읽기' ($items.Count -eq 1 -and $items[0].GetType().GetField('Path', $any).GetValue($items[0]) -eq $prog)
function State { $items = GetS 'Revive' 'Items'; $items[0].GetType().GetField('State', $any).GetValue($items[0]) }

$realBg = GetS 'Revive' 'Background'
SS 'Revive' 'Background' ([Action[Action]]{ param($w) $w.Invoke() })   # PowerShell 가짜 함수는 화면 줄에서만 돌 수 있어요
$realRun = GetS 'Revive' 'IsRunning'; $realLaunch = GetS 'Revive' 'Launch'; $realIdle = GetS 'Revive' 'IdleMs'
$script:launched = 0; $script:idle = 0
SS 'Revive' 'IsRunning' ([Func[string,bool]]{ param($p) $false })
SS 'Revive' 'Launch' ([Action[string]]{ param($p) $script:launched++ })
SS 'Revive' 'IdleMs' ([Func[int]]{ $script:idle })
$null = SInv 'Revive' 'Start' @()
Check '내가 쓰는 중이면 안 켬' ($script:launched -eq 0 -and (State) -like '*손을 떼면*') (State)
$script:idle = 600000
SS 'Revive' 'Busy' ([Func[bool]]{ $true })
$null = SInv 'Revive' 'Check' @([datetime]::Now)
Check '매크로 중이면 안 켬' ($script:launched -eq 0 -and (State) -like '*매크로*') (State)
SS 'Revive' 'Busy' $null
$t0 = [datetime]::Now
1..8 | ForEach-Object { $null = SInv 'Revive' 'Check' @($t0.AddSeconds($_)) }
Check '1분에 5번까지만 켜고 일시정지' ($script:launched -eq 5 -and (State) -like '일시정지*') "(켠 수 $script:launched)"
$null = SInv 'Revive' 'Stop' @()
$null = SInv 'Revive' 'Check' @($t0.AddSeconds(120))
Check '감시 중지하면 안 켬' ($script:launched -eq 5)

# ── 확인·실행이 느려도 화면 줄은 안 멈춰야 해요(진짜 뒤 줄기 + 1.5초씩 걸리는 가짜)
Add-Type -TypeDefinition @'
using System.Threading;
public static class Slow {
  public static int Screen, Launched; public static bool OnScreenThread;
  static void Wait() { if (Thread.CurrentThread.ManagedThreadId == Screen) OnScreenThread = true; Thread.Sleep(1500); }
  public static bool Running(string p) { Wait(); return false; }
  public static void Launch(string p) { Wait(); Launched++; }
  public static int Idle() { return 600000; }
}
'@
[Slow]::Screen = [Threading.Thread]::CurrentThread.ManagedThreadId
SS 'Revive' 'Background' $realBg
SS 'Revive' 'IsRunning' ([Delegate]::CreateDelegate([Func[string,bool]], [Slow].GetMethod('Running')))
SS 'Revive' 'Launch' ([Delegate]::CreateDelegate([Action[string]], [Slow].GetMethod('Launch')))
SS 'Revive' 'IdleMs' ([Delegate]::CreateDelegate([Func[int]], [Slow].GetMethod('Idle')))
$sw = [Diagnostics.Stopwatch]::StartNew(); $null = SInv 'Revive' 'Start' @(); $took = $sw.ElapsedMilliseconds
Check '느려도 감시 시작이 바로 돌아옴' ($took -lt 500) "($($took)ms)"
$null = SInv 'Revive' 'Check' @([datetime]::Now)   # 앞 확인 중에 또 불려도 두 번 켜지 않아야 해요
$gap = 0; $last = $sw.ElapsedMilliseconds
while ($sw.ElapsedMilliseconds -lt 5000) { [Windows.Forms.Application]::DoEvents(); [Threading.Thread]::Sleep(10); $now = $sw.ElapsedMilliseconds; $gap = [Math]::Max($gap, $now - $last); $last = $now }
Check '켜는 동안 화면 줄이 안 멈춤' ($gap -lt 500 -and -not [Slow]::OnScreenThread) "(가장 긴 멈춤 $($gap)ms)"
Check '한 번만 켜고 결과를 화면에 표시' ([Slow]::Launched -eq 1 -and (State) -like '다시 켰어요*') "($([Slow]::Launched)번 · $(State))"
$null = SInv 'Revive' 'Start' @(); $null = SInv 'Revive' 'Stop' @(); Pump 4000
Check '확인 중에 감시를 끄면 안 켬' ([Slow]::Launched -eq 1 -and (State) -eq '') "($([Slow]::Launched)번)"

SS 'Revive' 'IsRunning' $realRun; SS 'Revive' 'Launch' $realLaunch; SS 'Revive' 'IdleMs' ([Delegate]::CreateDelegate([Func[int]], [Slow].GetMethod('Idle')))
try {
  Check '아직 안 켜져 있음' (-not (Get-Process $name -ErrorAction SilentlyContinue))
  $null = SInv 'Revive' 'Start' @(); Pump 1200
  Check '진짜 프로그램을 켬' ([bool](Get-Process $name -ErrorAction SilentlyContinue)) (State)
  $null = SInv 'Revive' 'Check' @([datetime]::Now); Pump 800
  Check '켜져 있으면 실행 중' ((State) -eq '실행 중') (State)
  Get-Process $name -ErrorAction SilentlyContinue | Stop-Process -Force; Pump 500
  $null = SInv 'Revive' 'Check' @([datetime]::Now); Pump 800
  Check '꺼지면 다시 켬' ([bool](Get-Process $name -ErrorAction SilentlyContinue))

  $f = New-I 'ReviveForm' @()
  $f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point -30000,-30000; $f.Show(); Pump 700; $null = SInv 'Soft' 'Skin' @($f); Pump 300
  Check '창: 목록과 단추 글' ((F $f 'list').Items.Count -eq 1 -and (F $f 'toggle').Text -eq '감시 중지')
  Shot-Settings $f 'new_revive'
  (F $f 'toggle').PerformClick(); Pump 200
  Check '창에서 감시 중지' ((F $f 'toggle').Text -eq '감시 시작')
  $f.Dispose()
} finally {
  $null = SInv 'Revive' 'Stop' @()
  Get-Process $name -ErrorAction SilentlyContinue | Stop-Process -Force
  Pump 500
}
SS 'Revive' 'IdleMs' $realIdle
Done $main
