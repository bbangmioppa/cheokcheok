param([string]$Exe,[string]$Script='t_wheel.ps1',[int]$Sec=240)
$m=Split-Path -Parent $MyInvocation.MyCommand.Path; Set-Location $m
$csc='C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src=@('CheokFix.cs','CheokWheel.cs','CheokSide.cs','CheokLook.cs','CheokWork.cs','CheokRead.cs'); if(Test-Path 'CheokSettings.cs'){$src+='CheokSettings.cs'}; if(Test-Path 'CheokMove.cs'){$src+='CheokMove.cs'}
$o='/nologo','/nowarn:0649','/target:library','/codepage:65001','/optimize+','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Core.dll'
& $csc $o /out:out\CheokFix.dll $src; if($LASTEXITCODE){exit 1}
& $csc $o /out:out\WheelTest.dll $src (Get-ChildItem *Test.cs | ForEach-Object Name); if($LASTEXITCODE){exit 1}
powershell -NoProfile -ExecutionPolicy Bypass -File test\hidden.ps1 -Script $Script -ArgLine "-Exe '$m\test\cc.exe' -Dll '$m\out\WheelTest.dll' -Shots '$m\shots'" -TimeoutSec $Sec
