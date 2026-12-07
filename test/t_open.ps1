param([string]$Exe, [int]$Rounds = 3, [switch]$Dark)
# 설정창 버벅임 측정 (숨은 데스크톱 · 가짜 data 폴더 · 실제 입력 없음)
# 열기·탭 전환·스크롤·저장·검색 시간(ms)과 CPU 시간·작업 집합·GDI/USER 개수를 한 줄씩 'M 이름 값' 으로 출력해요.
if ($Dark) { $ExtraSettings = @('화면.모드=어둡게') }
. (Join-Path $PSScriptRoot 'lib.ps1')
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class GuiCount { [DllImport("user32.dll")] public static extern uint GetGuiResources(IntPtr h, uint f); }
'@
$proc = [Diagnostics.Process]::GetCurrentProcess()
function Gdi { [GuiCount]::GetGuiResources($proc.Handle, 0) }
function Usr { [GuiCount]::GetGuiResources($proc.Handle, 1) }
function Cpu { $proc.Refresh(); $proc.TotalProcessorTime.TotalMilliseconds }
function Ws { $proc.Refresh(); [math]::Round($proc.WorkingSet64 / 1MB, 1) }
function Med($a) { $s = @($a | Sort-Object); if ($s.Count -eq 0) { return 0 }; $s[[int][math]::Floor(($s.Count - 1) / 2)] }
function M($name, $v) { "M $name $([math]::Round([double]$v, 1))" }
function Ms([scriptblock]$b) { $w = [Diagnostics.Stopwatch]::StartNew(); & $b | Out-Null; $w.Stop(); $w.Elapsed.TotalMilliseconds }

# 1) 본 창 만들기 + 대기 CPU
$main = New-Main 1000 700
Pump 1500
$c0 = Cpu; $w0 = [Diagnostics.Stopwatch]::StartNew(); Pump 5000; $idleCpu = (Cpu) - $c0; $idleWall = $w0.Elapsed.TotalMilliseconds
M 'idle_cpu_ms_per_5s' $idleCpu
M 'idle_ws_mb' (Ws)
M 'idle_gdi' (Gdi)

# 2) 설정창 만들기(여는 시간) — 처음 그룹(일반)
$delType = ([type]::GetType('System.Action`2')).MakeGenericType((T 'SettingsForm'), (T 'SettingsGroup'))
$build = [scriptblock]{ param($w, $g) $null = Inv $main 'BuildSettingsPage' @($w, $g, $false) }
$del = [Management.Automation.LanguagePrimitives]::ConvertTo($build, $delType)
$grp = [enum]::Parse((T 'SettingsGroup'), 'General')
$gdi0 = Gdi; $usr0 = Usr
$cpuOpen = Cpu
$sw = [Diagnostics.Stopwatch]::StartNew()
$f = New-I 'SettingsForm' @($grp, $del, (New-Object Drawing.Size 1400, 900))
$tCreate = $sw.Elapsed.TotalMilliseconds
$f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point -30000, -30000; $f.ShowInTaskbar = $false
$sw.Restart(); $f.Show(); [Windows.Forms.Application]::DoEvents(); $f.Refresh(); $tShow = $sw.Elapsed.TotalMilliseconds
M 'open_create_ms' $tCreate
M 'open_show_ms' $tShow
M 'open_total_ms' ($tCreate + $tShow)
M 'open_cpu_ms' ((Cpu) - $cpuOpen)
Pump 300
$nav = F $f 'navigation'

$f.Close(); $f.Dispose(); Pump 200
Done $main
