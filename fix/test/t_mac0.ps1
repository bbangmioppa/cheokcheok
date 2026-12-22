param([string]$Exe,[string]$Dll,[string]$Shots)
$NewDefaults=$true
$ExtraSettings=@('클립보드.기록=0')
. (Join-Path $PSScriptRoot 'lib.ps1')
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
try { SS 'Boot' 'RunKey' 'Software\CheokTestRun' } catch { "Boot: $_" }
$main = New-Main 1200 800
$tabs=F $main 'tabs'; for($n=0;$n -lt $tabs.TabPages.Count;$n++){ "$n $($tabs.TabPages[$n].Text)" }
$k=0; for($n=0;$n -lt $tabs.TabPages.Count;$n++){ if($tabs.TabPages[$n].Text -match '매크로'){ $k=$n } }
$null=Inv $main 'DashShowTab' @($k); $null=Inv $main 'PopulatePage' @($tabs.TabPages[$k]); Pump 600
$st=T 'MacroStep'; $bk=F $main 'Macros'; $m=(F $bk 'Items').GetValue(0)
foreach($w in '첫 줄','둘째 줄'){ $s=New-I 'MacroStep' @(); SF $s 'Text' $w; (F $m 'Steps').Add($s) | Out-Null }; SF $m 'Name' '견적서 넣기'; $null=Inv $main 'FillMacroList' @()
foreach($z in @(1200,800),@(1000,700),@(760,520)){ $main.Size=New-Object Drawing.Size $z[0],$z[1]; Pump 500; Shot $main "40_mac_$($z[0])"
 $ml=F $main 'macroList'; "== $($z -join 'x')"; $c=$ml.Parent; while($c -and $c -ne $main){ "$($c.GetType().Name) $($c.Bounds) dock=$($c.Dock)"; $c=$c.Parent }
 foreach($x in $ml.Parent.Controls){ "  $($x.GetType().Name) $($x.Bounds) $($x.Dock)"; foreach($j in $x.Controls){ "     $($j.GetType().Name) $($j.Bounds)"; if($j.GetType().Name -match 'Table'){ foreach($y in $j.Controls){ "        $($y.GetType().Name) $($y.Bounds) '$($y.Text)' pref=$($y.PreferredSize)" } } } } }
Done $main