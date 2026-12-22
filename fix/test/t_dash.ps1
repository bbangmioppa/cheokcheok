param([string]$Exe,[string]$Shots)
$NewDefaults=$true
$ExtraSettings=@('클립보드.기록=0')
. (Join-Path $PSScriptRoot 'lib.ps1')
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
try { SS 'Boot' 'RunKey' 'Software\CheokTestRun' } catch { "Boot: $_" }
$main = New-Main 1200 800
$shell=$null; foreach($fi in $main.GetType().GetFields($any)){ if($fi.FieldType.Name -eq 'DashShell'){ $shell=$fi.GetValue($main) } }; "shell $($shell -ne $null)"
if($shell){ $v=$null; foreach($fi in $shell.GetType().GetFields($any)){ $x=$fi.GetValue($shell); if($x -and $x.GetType().Name -eq 'DashSettingsView'){ $v=$x } }
 if(-not $v){ $v=New-I 'DashSettingsView' @($shell) }
 foreach($g in (Inv $v 'BuildGroups' @())){ "## $(F $g 'Name')"; foreach($it in (F $g 'Items')){ "  $(F $it 'Kind') | $(F $it 'Label') | $(F $it 'Key') | 자세히=$(F $it 'Detail')" } } }
$script:fails=0; Done $main