param([string]$Exe,[string]$Dll,[string]$Shots)
$NewDefaults=$true
$ExtraSettings=@('클립보드.기록=0')
. (Join-Path $PSScriptRoot 'lib.ps1')
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
try { SS 'Boot' 'RunKey' 'Software\CheokTestRun' } catch { "Boot: $_" }
$main = New-Main 1000 700
$d=[Reflection.Assembly]::LoadFrom($Dll)
$d.GetType('CheokFix.WorkTest').GetMethod('Go').Invoke($null,@($asm,$main,$Shots))
$script:fails=0; Done $main