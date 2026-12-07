# 새 기능이 메뉴·홈·설정·도움말에 붙었는지, 설명(언제·어떻게)이 있는지 + 화면 그림
param([string]$Exe)
. (Join-Path $PSScriptRoot 'lib.ps1')
$main = New-Main 1000 700
$menu = (F $main 'tray').ContextMenuStrip
$null = Inv $menu 'OnOpening' @((New-Object ComponentModel.CancelEventArgs))
$all = @((T 'MainForm').GetMethod('AllMenuItems', $any).Invoke($null, @(,$menu.Items)))
foreach ($t in '3초 뒤 찍기', '합계 검산 (엑셀)', '화면 꺼짐 방지', '꺼진 프로그램 다시 켜기') {
  $item = $all | Where-Object { $_.Text -eq $t } | Select-Object -First 1
  Check "트레이 '$t' + 올려 두면 설명" ($item -and $item.ToolTipText) $(if ($item) { $item.ToolTipText -replace "`n", ' / ' })
}
foreach ($t in '3초 뒤 찍기', '캡처 편집 창', '화면 꺼짐 방지', '꺼진 프로그램 다시 켜기', '합계 검산 (엑셀)') {
  $h = SInv 'HelpTable' 'Find' @($t)
  Check "도움말 '$t' 언제·어떻게" ($h -and $h.When.Length -gt 5 -and $h.How.Length -gt 20)
}
Check '단축키 목록(비워 둠)' ((SInv 'Hotkeys' 'ById' @('capture_delay')) -ne $null)
$guides = F $main 'guides'
foreach ($t in '합계 검산', '화면 꺼짐 방지', '꺼진 프로그램 다시 켜기') {
  $g = @($guides | Where-Object { $_.GetType().GetField('Title', $any).GetValue($_) -eq $t })
  Check "홈 '$t'" ($g.Count -eq 1)
}
Pump 500; Shot-Settings $script:mainHost 'new_home'
$delType = ([type]::GetType('System.Action`2')).MakeGenericType((T 'SettingsForm'), (T 'SettingsGroup'))
$del = [Management.Automation.LanguagePrimitives]::ConvertTo([scriptblock]{ param($w, $g) $null = Inv $main 'BuildSettingsPage' @($w, $g, $false) }, $delType)
$want = @{ Screen = '캡처 뒤 편집 창'; Format = '합계 검산 열기'; General = '꺼진 프로그램 다시 켜기' }
foreach ($g in $want.Keys) {
  $f = New-I 'SettingsForm' @([enum]::Parse((T 'SettingsGroup'), $g), $del, (New-Object Drawing.Size 1400, 900))
  $f.StartPosition = 'Manual'; $f.Location = New-Object Drawing.Point -30000,-30000; $f.Show(); Pump 900; $null = SInv 'Soft' 'Skin' @($f); Pump 400
  $stack = New-Object System.Collections.Stack; $stack.Push($f); $hit = $null
  while ($stack.Count -and -not $hit) { $c = $stack.Pop(); if ($c.Text -like "$($want[$g])*") { $hit = $c }; foreach ($k in $c.Controls) { $stack.Push($k) } }
  Check "설정($g)에 '$($want[$g])'" ([bool]$hit)
  if ($hit) { $sc = $hit.Parent; while ($sc -and -not ($sc -is [Windows.Forms.ScrollableControl] -and $sc.AutoScroll)) { $sc = $sc.Parent }; if ($sc) { $sc.ScrollControlIntoView($hit); Pump 400 } }
  Shot-Settings $f "new_settings_$g"
  $f.Close(); $f.Dispose()
}
Done $main
