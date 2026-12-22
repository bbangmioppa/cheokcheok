param([string]$Exe,[string]$Shots)
$NewDefaults=$true
$ExtraSettings=@('클립보드.기록=0')
. (Join-Path $PSScriptRoot 'lib.ps1')
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
try { SS 'Boot' 'RunKey' 'Software\CheokTestRun' } catch { "Boot: $_" }
$main = New-Main 1200 800
function Dump($c,$d){ foreach($k in ($c.Controls | Sort-Object Top,Left)){ $t=($k.Text -replace '\s+',' ').Trim(); if($k -is [Windows.Forms.ComboBox]){ $t='{'+(($k.Items|ForEach-Object{"$_"}) -join ' | ')+'} = '+$k.Text }; if($t){ $a=$k.AccessibleDescription; (' '*$d)+$k.GetType().Name+' : '+$t+$(if($a){" <<$a>>"}) }; Dump $k ($d+1) } }
$gt=T 'SettingsGroup'
foreach($g in [Enum]::GetValues($gt)){ "##### $g"; try {
  $mi=(T 'MainForm').GetMethods($any)|Where-Object{$_.Name -eq 'BuildSettingsPage'}|Select-Object -First 1
  if(-not $script:shown){ $script:shown=1; ($mi.GetParameters()|ForEach-Object{"$($_.ParameterType.Name) $($_.Name)"}) -join ', ' }
  $ct=(T 'SettingsForm').GetConstructors($any)|Select-Object -First 1
  $dt=$ct.GetParameters()[1].ParameterType
  $script:mm=$main; $script:bp=$mi
  $n=$mi.GetParameters().Count
  $cb=if($n -eq 3){ { param($w,$q) $null=$script:bp.Invoke($script:mm,@((Raw $w),(Raw $q),$false)) } } else { { param($w,$q) $null=$script:bp.Invoke($script:mm,@((Raw $w),(Raw $q))) } }
  $ar=New-Object object[] 3; $ar[0]=Raw $g; $ar[1]=Raw ($cb -as $dt); $ar[2]=(New-Object Drawing.Size 1100,1400).PSObject.BaseObject; $f=$ct.Invoke($ar)
  $f.StartPosition='Manual'; $f.Location=New-Object Drawing.Point -20000,0; $f.Show(); Pump 500
  Dump $f 0
  $f.Dispose() } catch { "오류 $($_.Exception.InnerException) $_" } }
'##### 대시보드 설정 탭'
try { $v=(T 'DashSettingsView'); $v.GetConstructors($any)|ForEach-Object{ "$_" }; $v.GetFields($any)|ForEach-Object{"$_"}; $v.GetMethods($any)|Where-Object DeclaringType -eq $v|ForEach-Object{"$_"} } catch { "$_" }
$script:fails=0; Done $main