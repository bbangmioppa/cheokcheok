param([string]$Exe,[string]$Dll,[string]$Shots)
$ExtraSettings=@('클립보드.기록=0')
. (Join-Path $PSScriptRoot 'lib.ps1')
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
try { SS 'Boot' 'RunKey' 'Software\CheokTestRun' } catch { "Boot: $_" }
$main = New-I 'MainForm' @($true); SF $main 'allowShow' $true; $main.StartPosition='Manual'; $main.Location=New-Object Drawing.Point 0,0; $main.Show(); Pump 1500
$d=[Reflection.Assembly]::LoadFrom($Dll)
$d.GetType('CheokFix.MoveTest').GetMethod('Run').Invoke($null,@($asm,$main))
$script:fails=0; Done $main