param([string]$Exe,[string]$Shots)
$NewDefaults=$true
$ExtraSettings=@('클립보드.기록=0')
. (Join-Path $PSScriptRoot 'lib.ps1')
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
try { SS 'Boot' 'RunKey' 'Software\CheokTestRun' } catch { "Boot: $_" }
$bf=[Windows.Forms.Form]
foreach($t in ($asm.GetTypes() | Where-Object { $bf.IsAssignableFrom($_) -and -not $_.IsAbstract } | Sort-Object Name)){
 $c=$t.GetConstructors($any) | Where-Object { -not $_.IsStatic } | ForEach-Object { '('+(($_.GetParameters() | ForEach-Object { "$($_.ParameterType.Name) $($_.Name)" }) -join ', ')+')' }
 "$($t.FullName) $($c -join ' ')" }
'--- 단추 계열'
foreach($t in ($asm.GetTypes() | Where-Object { [Windows.Forms.ButtonBase].IsAssignableFrom($_) })){ "$($t.FullName) : $($t.BaseType.Name)" }
Done $null