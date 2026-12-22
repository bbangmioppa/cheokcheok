param([string]$Exe,[string]$Dll,[string]$Shots)
$NewDefaults=$true
$ExtraSettings=@('클립보드.기록=0')
. (Join-Path $PSScriptRoot 'lib.ps1')
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
SS 'Boot' 'RunKey' 'Software\CheokTestRun'
$main = New-Main 1240 860
$d=[Reflection.Assembly]::LoadFrom($Dll)
$t=$d.GetType('CheokFix.WheelHost'); $null=$t.GetMethod('Install').Invoke($null,@($asm,$main))
$d.GetType('CheokFix.SettingsTest').GetMethod('Run').Invoke($null,@($asm,$main,$Shots,$Exe))
$script:fails=0; Done $main
