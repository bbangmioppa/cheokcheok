# 공통 시험 틀: 후보 exe 를 올리고 '만든 가짜 data'(임시 폴더)로, 화면 밖·초점 안 뺏는 창에서만 시험. 진짜 입력 없음.
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$root = Split-Path -Parent $PSScriptRoot
if (-not $Exe) { $Exe = Join-Path $root 'CheokCheok.exe' }
$Out = Join-Path $root 'shots'; New-Item -ItemType Directory -Force $Out | Out-Null
$asm = [Reflection.Assembly]::LoadFrom($Exe)
$any = [Reflection.BindingFlags]'Public,NonPublic,Static,Instance'
function T($n) { $t = $asm.GetType("CheokCheok.$n"); if (-not $t) { $t = $asm.GetType($n) }; if (-not $t) { throw "형식 없음 $n" }; $t }
function Raw($v) { if ($v -is [psobject]) { return ,$v.PSObject.BaseObject }; return ,$v }
function FI($t, $n) { while ($t) { $f = $t.GetField($n, $any); if ($f) { return $f }; $t = $t.BaseType }; throw "칸 없음 $n" }
function F($o, $n) { return ,(FI $o.GetType() $n).GetValue($o) }
function SF($o, $n, $v) { (FI $o.GetType() $n).SetValue($o, (Raw $v)) }
function GetS($tn, $n) { return ,(FI (T $tn) $n).GetValue($null) }
function SS($tn, $n, $v) { (FI (T $tn) $n).SetValue($null, (Raw $v)) }
function Call($t, $o, $n, [object[]]$a) { if ($null -eq $a) { $a = @() }; $m = $null; while ($t -and -not $m) { $m = $t.GetMethods($any) | Where-Object { $_.Name -eq $n -and $_.GetParameters().Count -eq $a.Count } | Select-Object -First 1; $t = $t.BaseType }; if (-not $m) { throw "함수 없음 $n" }; $r = New-Object object[] $a.Count; for ($i=0; $i -lt $a.Count; $i++) { $r[$i] = Raw $a[$i] }; return ,$m.Invoke($o, $r) }
function Inv($o, $n, [object[]]$a) { return ,(Call $o.GetType() $o $n $a) }
function SInv($tn, $n, [object[]]$a) { return ,(Call (T $tn) $null $n $a) }
function New-I($tn, [object[]]$a) { if ($null -eq $a) { $a = @() }; $c = (T $tn).GetConstructors($any) | Where-Object { -not $_.IsStatic -and $_.GetParameters().Count -eq $a.Count } | Select-Object -First 1; if (-not $c) { throw "생성자 없음 $tn" }; $r = New-Object object[] $a.Count; for ($i=0; $i -lt $a.Count; $i++) { $r[$i] = Raw $a[$i] }; return ,$c.Invoke($r) }
function Pump($ms) { $s = [Diagnostics.Stopwatch]::StartNew(); while ($s.ElapsedMilliseconds -lt $ms) { [Windows.Forms.Application]::DoEvents(); [Threading.Thread]::Sleep(10) } }
function Shot($c, $name) { $b = New-Object Drawing.Bitmap ([Math]::Max(1,$c.Width)), ([Math]::Max(1,$c.Height)); $c.DrawToBitmap($b, (New-Object Drawing.Rectangle 0,0,$b.Width,$b.Height)); $b.Save((Join-Path $Out "$name.png")); $b.Dispose() }
function Shot-Settings($form, $name) {
  if (-not ('SettingsWindowShot' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SettingsWindowShot {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
}
'@
  }
  $size = $form.ClientSize
  $bitmap = New-Object Drawing.Bitmap $size.Width,$size.Height
  try {
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    try {
      $dc = $graphics.GetHdc()
      try { $ok = [SettingsWindowShot]::PrintWindow($form.Handle, $dc, 1) }
      finally { $graphics.ReleaseHdc($dc) }
    } finally { $graphics.Dispose() }
    if (-not $ok) { throw "PrintWindow $name" }
    $bitmap.Save((Join-Path $Out "$name.png"), [Drawing.Imaging.ImageFormat]::Png)
  } finally { $bitmap.Dispose() }
}
function Host-Form($f, $w, $h) {
  $size = New-Object Drawing.Size $w,$h
  if ($asm.GetType('CheokCheok.MainForm+DashTest+Host')) { $hf = New-I 'MainForm+DashTest+Host' @($size) }
  else {
    $hf = New-Object Windows.Forms.Form
    $hf.StartPosition = 'Manual'; $hf.Location = New-Object Drawing.Point -30000,-30000
    $hf.ClientSize = $size; $hf.ShowInTaskbar = $false
  }
  $f.TopLevel = $false; $hf.Controls.Add($f); $hf.Show(); $f.Show(); $f.Location = [Drawing.Point]::Empty
  return ,$hf
}
$script:fails = 0
function Check($name, $ok, $extra) { if ($ok) { "  OK   $name $extra" } else { $script:fails++; "  실패 $name $extra" } }
$tmp = Join-Path $env:TEMP ('cheok_cand_' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $tmp | Out-Null
$base = @('윈도우키안내=0','기록자동정리=0','첫안내본=1','트레이안내함=1')
# 12/19 대시보드 개편: 예전 시험은 예전 화면·예전 색(밝게·청록)으로 그대로 돌리고, 새 시험만 $NewDefaults 로 새 기본값(대시보드·어둡게·에메랄드)을 써요.
if (-not $NewDefaults) { $base += @('화면.대시보드=0','화면.모드=밝게','화면.색=청록') }
$base += @($ExtraSettings)
[IO.File]::WriteAllLines((Join-Path $tmp 'settings.txt'), [string[]]($base | Where-Object { $_ }), (New-Object Text.UTF8Encoding($true)))
SS 'Store' 'Dir' $tmp
SS 'Store' 'AppDir' $tmp
$null = SInv 'Store' 'Init' @()
[Windows.Forms.Application]::EnableVisualStyles()
try { $null = SInv 'Theme' 'Load' @() } catch { "Theme.Load: $_" }
SS 'MainForm' 'Quiet' $true
function New-Main($w, $h) { $m = New-I 'MainForm' @($true); SF $m 'allowShow' $true; $m.FormBorderStyle = 'None'; $script:mainHost = Host-Form $m $w $h; $m.Bounds = New-Object Drawing.Rectangle 0,0,$w,$h; Pump 1200; return ,$m }
function Done($main) {
  $log = Join-Path $tmp 'error.log'
  if (Test-Path $log) { '== 임시 error.log'; Get-Content $log -Encoding UTF8 -TotalCount 15 }
  try { if ($main) { $tray = F $main 'tray'; if ($tray) { $tray.Visible = $false; $tray.Dispose() } } } catch {}
  Remove-Item -Recurse -Force $tmp -ErrorAction SilentlyContinue
  "== 실패 $script:fails"
  [Environment]::Exit($script:fails)
}
