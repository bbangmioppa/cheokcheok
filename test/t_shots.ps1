param([string]$Exe, [string]$Dir, [string]$Tag = 'after', [float]$Scale = 1, [string]$Mode = '어둡게', [string]$Only = '')
# 디자인 C안 전/후 화면 캡처 (숨은 데스크톱 + PrintWindow · 가짜 data · 실제 입력 없음)
# 배율 125·150%는 Windows 설정을 바꿀 수 없어, 글꼴만 PhoneUi.Look.TextScale 로 키워 흉내 내요(위치·크기는 그대로 = 지금 프로그램의 배율 동작과 같음).
$ExtraSettings = @("화면.모드=$Mode", '홈새소식닫음=')
. (Join-Path $PSScriptRoot 'lib.ps1')
if ($Dir) { $Out = $Dir; New-Item -ItemType Directory -Force $Out | Out-Null }
$look = $asm.GetType('PhoneUi.Look')
$look.GetField('TextScale', $any).SetValue($null, [single]$Scale)
$tag2 = "{0}_{1}_{2}" -f $Tag, [int]($Scale * 100), $(if ($Mode -eq '어둡게') { 'dark' } else { 'light' })
function Want($n) { -not $Only -or ($Only -split ',') -contains $n }
function Offscreen($f) { $f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point -30000, -30000; $f.ShowInTaskbar = $false }
function Snap($f, $name) { Offscreen $f; $f.Show(); Pump 900; $null = SInv 'Soft' 'Skin' @($f); Pump 500; Shot-Settings $f "${tag2}_$name"; "shot $name $($f.ClientSize.Width)x$($f.ClientSize.Height)" }

$main = New-Main 1000 700
if (Want 'home') { Pump 600; Shot-Settings $script:mainHost "${tag2}_1home"; 'shot home' }

if (Want 'macro') {
  $m = New-I 'Macro' @()
  SF $m 'Name' '예시 매크로'
  $steps = F $m 'Steps'
  foreach ($line in @("200`tT`t가짜 예시 글자", "500`tW`t0", "100`tC`t13`t0", "100`tM`t300`t200`tlclick`t0")) { $s = SInv 'MacroStep' 'Load' @($line); if ($s) { $steps.Add($s) } }
  $e = New-I 'MacroEditForm' @($m, 0)
  Snap $e '2macro'
  $e.Dispose()
}

if (Want 'settings') {
  $delType = ([type]::GetType('System.Action`2')).MakeGenericType((T 'SettingsForm'), (T 'SettingsGroup'))
  $build = [scriptblock]{ param($w, $g) $null = Inv $main 'BuildSettingsPage' @($w, $g, $false) }
  $del = [Management.Automation.LanguagePrimitives]::ConvertTo($build, $delType)
  foreach ($g in 'Macro', 'General', 'Look') {
    $f = New-I 'SettingsForm' @([enum]::Parse((T 'SettingsGroup'), $g), $del, (New-Object Drawing.Size 1400, 900))
    Snap $f "3settings_$g"
    if ($g -eq 'Look') {   # 아래쪽 '움직임' 칸도 찍기
      $stack = New-Object System.Collections.Stack; $stack.Push($f); $hit = $null
      while ($stack.Count) { $c = $stack.Pop(); if ($c.Text -like '끝남 체크*' -or $c.Text -like '토글 밀기*') { $hit = $c; if ($c.Text -like '토글 밀기*') { break } }; foreach ($k in $c.Controls) { $stack.Push($k) } }
      if ($hit) { $sc = $hit.Parent; while ($sc -and -not ($sc -is [Windows.Forms.ScrollableControl] -and $sc.AutoScroll -and $sc.VerticalScroll.Visible)) { $sc = $sc.Parent }; if ($sc) { $sc.ScrollControlIntoView($hit); Pump 500; Shot-Settings $f "${tag2}_3settings_Motion"; 'shot motion' } else { 'motion: 스크롤 칸 못 찾음' } } else { 'motion: 항목 못 찾음' }
    }
    $f.Close(); $f.Dispose()
  }
}

if (Want 'welcome') {
  $w = New-I 'WelcomeForm' @()
  Snap $w '4welcome'
  try { SF $w 'page' 5; $null = Inv $w 'Refresh2' @(); Pump 400; Shot-Settings $w "${tag2}_4welcome_last"; 'shot welcome_last' } catch { "welcome last: $($_.Exception.Message)" }
  $w.Dispose()
}

if (Want 'confirm') {
  $f = SInv 'SkinBox' 'Build' @('새로 녹화한 것으로 바꿀까요?', '척척 도우미', [Windows.Forms.MessageBoxButtons]::YesNo, [Windows.Forms.MessageBoxDefaultButton]::Button2)
  Snap $f '5confirm'
  $f.Dispose()
}
Done $main
