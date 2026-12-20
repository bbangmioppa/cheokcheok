# 캡처 뒤 편집 창(네모·화살표·번호·되돌리기·복사·저장·끄기)과 3초 뒤 찍기. 클립보드는 가짜(내 클립보드 안 건드림).
param([string]$Exe)
. (Join-Path $PSScriptRoot 'lib.ps1')
$script:copies = @()
SS 'CaptureForm' 'CopyForTest' ([Func[Drawing.Image,bool]]{ param($i) $script:copies += ,(New-Object Drawing.Bitmap $i); $true })
$main = New-Main 900 640
$mode = T 'CapMode'
function Source { $b = New-Object Drawing.Bitmap 900, 600; $g = [Drawing.Graphics]::FromImage($b); $g.Clear([Drawing.Color]::White); $g.FillRectangle([Drawing.Brushes]::SteelBlue, 40, 40, 300, 200); $g.Dispose(); return ,$b }
function Editors { @([Windows.Forms.Application]::OpenForms | Where-Object { $_.GetType().Name -eq 'CaptureEditForm' }) }
function Take($m, $rect) { $c = New-I 'CaptureForm' @([enum]::Parse($mode, $m), (Source)); $c.Show(); Pump 150; $null = Inv $c 'Finish' @($rect); Pump 400; $c.Dispose() }
function Files { @(Get-ChildItem (Join-Path $tmp '캡처') -File -ErrorAction SilentlyContinue) }
$rect = New-Object Drawing.Rectangle 0, 0, 800, 500

Take 'SaveCopy' $rect
Check '저장+복사(1번): 편집 창 안 뜸(기본)' ((Editors).Count -eq 0 -and $script:copies.Count -eq 1 -and (Files).Count -eq 1)
Remove-Item (Files).FullName; $script:copies = @(); Start-Sleep -Milliseconds 1100
Take 'Edit' $rect
$e = Editors
Check '편집(7번): 원본 복사·저장' ($script:copies.Count -eq 1 -and (Files).Count -eq 1 -and $script:copies[0].Width -eq 800)
Check '편집(7번): 편집 창이 뜸' ($e.Count -eq 1)
$ed = $e[0]; $null = SInv 'Soft' 'Skin' @($ed); Pump 300
$original = (Files)[0].FullName; $hash = (Get-FileHash $original).Hash

# 마우스 대신 같은 함수를 직접 불러요(진짜 입력 없음)
$view = Inv $ed 'View' @()
function At($x, $y) { New-Object Windows.Forms.MouseEventArgs ([Windows.Forms.MouseButtons]::Left), 1, ($view.X + [int]($x * $view.Width / 800)), ($view.Y + [int]($y * $view.Height / 500)), 0 }
$null = Inv $ed 'Down' @((At 100 100)); $null = Inv $ed 'Up' @((At 300 200))
Check '끌면 네모 1개' ((F $ed 'marks').Count -eq 1)
$null = Inv $ed 'Pick' @([enum]::Parse((T 'CaptureEditForm+Tool'), 'Arrow'))
$null = Inv $ed 'Down' @((At 600 400)); $null = Inv $ed 'Up' @((At 420 300))
$null = Inv $ed 'Pick' @([enum]::Parse((T 'CaptureEditForm+Tool'), 'Number'))
$null = Inv $ed 'Down' @((At 650 100)); $null = Inv $ed 'Down' @((At 720 100))
Check '화살표 1 + 번호 2' ((F $ed 'marks').Count -eq 4)
$null = Inv $ed 'Down' @((At 760 100)); $null = Inv $ed 'Undo' @()
Check '되돌리기 한 개' ((F $ed 'marks').Count -eq 4)
Pump 300; Shot-Settings $ed 'new_editor'
function Red($p) { $p.R -gt 180 -and $p.G -lt 90 -and $p.B -lt 90 }
$pic = Inv $ed 'Render' @()
Check '내보낸 그림: 원본 크기' ($pic.Width -eq 800 -and $pic.Height -eq 500)
Check '내보낸 그림: 네모 빨간 선' (Red $pic.GetPixel(200, 100))
Check '내보낸 그림: 화살표 빨간 선' (Red $pic.GetPixel(510, 350))
$hit = $false; foreach ($dx in -14..14) { $c = $pic.GetPixel(650 + $dx, 100); if ($c.ToArgb() -ne [Drawing.Color]::White.ToArgb()) { $hit = $true } }
Check '내보낸 그림: 번호 동그라미' $hit
$pic.Save((Join-Path $Out 'new_editor_result.png'))
Check '아직 안 내보냄 표시' (F $ed 'unsaved')
$saved = Inv $ed 'SaveEdited' @()
Check "저장: '_표시' 새 파일" ($saved -and (Test-Path $saved) -and $saved -like '*_표시.png')
Check '저장해도 원본 파일 그대로' ((Get-FileHash $original).Hash -eq $hash)
Check '저장 뒤에는 안 물어봄' (-not (F $ed 'unsaved'))
$null = Inv $ed 'CopyEdited' @()
Check '복사: 표시가 든 그림' ($script:copies.Count -eq 2 -and (Red $script:copies[1].GetPixel(200, 100)))
$null = Inv $ed 'OnKeyDown' @((New-Object Windows.Forms.KeyEventArgs ([Windows.Forms.Keys]'Control, Z')))
Check 'Ctrl+Z' ((F $ed 'marks').Count -eq 3)
$null = Inv $ed 'SaveEdited' @()
$ed.Close(); Pump 300
Check '닫힘' ((Editors).Count -eq 0)

$n = (Files).Count
SInv 'Store' 'SetBool' @('캡처뒤편집', $true) | Out-Null
Take 'ClipOnly' $rect
Check '항상 열기를 켜면 클립보드에만도 편집 창 · 파일은 안 남김' ((Editors).Count -eq 1 -and (Files).Count -eq $n)
(Editors)[0].Close(); Pump 200
Take 'Pin' $rect
Check '화면에 고정: 편집 창 안 뜸' ((Editors).Count -eq 0)
@([Windows.Forms.Application]::OpenForms | Where-Object { $_.GetType().Name -eq 'PinForm' }) | ForEach-Object { $_.Close() }
SInv 'Store' 'SetBool' @('캡처뒤편집', $false) | Out-Null
Start-Sleep -Milliseconds 1100
Take 'SaveCopy' $rect
Check '설정에서 끄면 예전처럼(편집 창 없음·저장은 됨)' ((Editors).Count -eq 0 -and (Files).Count -gt $n)
SInv 'Store' 'SetBool' @('캡처뒤편집', $true) | Out-Null
$busy = GetS 'CaptureEditForm' 'MacroBusy'
SS 'CaptureEditForm' 'MacroBusy' ([Func[bool]]{ $true })
Take 'ClipOnly' $rect
Check '매크로 녹화·실행 중에는 편집 창 안 뜸' ((Editors).Count -eq 0)
Take 'Edit' $rect
Check '매크로 중에는 7번도 편집 창 안 뜸' ((Editors).Count -eq 0)
$bar = New-I 'CaptureForm' @([enum]::Parse($mode, 'SaveCopy'), (Source)); $bar.Show(); Pump 200
$null = Inv $bar 'OnKeyDown' @((New-Object Windows.Forms.KeyEventArgs ([Windows.Forms.Keys]::D7))); Pump 150
Check '숫자 7 → 편집 방식' ((F $bar 'mode').ToString() -eq 'Edit')
Shot $bar 'new_capture_bar'
$bar.Close(); $bar.Dispose()
Check '척척이 매크로 상태를 연결해 둠' ($busy -ne $null)
SS 'CaptureEditForm' 'MacroBusy' $busy

# ── 3초 뒤 찍기
Add-Type -TypeDefinition 'using System; using System.Runtime.InteropServices; public static class Ex { [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i); }'
$script:shots = 0
$go = [Action]{ $script:shots++ }
$sw = [Diagnostics.Stopwatch]::StartNew()
Check '세기 시작' (SInv 'DelayShot' 'Toggle' @($go))
$d = (T 'DelayShot').GetProperty('Current', $any).GetValue($null, $null)
$style = [Ex]::GetWindowLong($d.Handle, -20)
Check '초점을 안 가져가는 창 · 클릭 통과' (($style -band 0x08000000) -ne 0 -and ($style -band 0x20) -ne 0)
$scr = [Windows.Forms.Screen]::PrimaryScreen.Bounds
Check '화면 위쪽 가장자리' ($d.Top -eq $scr.Top -and $d.Height -lt 80)
Pump 300; Shot $d 'new_delay'
while ($script:shots -eq 0 -and $sw.ElapsedMilliseconds -lt 6000) { Pump 50 }
Check '3초쯤 뒤 한 번 찍음' ($script:shots -eq 1 -and $sw.ElapsedMilliseconds -ge 2900) "($($sw.ElapsedMilliseconds)ms)"
$null = SInv 'DelayShot' 'Toggle' @($go)
Check '세는 중 한 번 더 = 취소' (-not (SInv 'DelayShot' 'Toggle' @($go)))
Pump 3600
Check '취소하면 안 찍음' ($script:shots -eq 1)

# 찍는 화면의 단추와 T
$c = New-I 'CaptureForm' @([enum]::Parse($mode, 'SaveCopy'), (New-Object Drawing.Bitmap 1280, 720))
$c.Show(); Pump 300
$bmp = New-Object Drawing.Bitmap 1280, 720; $c.DrawToBitmap($bmp, (New-Object Drawing.Rectangle 0,0,1280,720)); $bmp.Save((Join-Path $Out 'new_capture_bar.png')); $bmp.Dispose()
Check "찍는 화면에 '3초 뒤 찍기' 단추" (-not (F $c 'delayButton').IsEmpty)
Check "찍는 화면에 '모자이크' 단추" (-not (F $c 'mosaicButton').IsEmpty)
SF $c 'mouse' (New-Object Drawing.Point (F $c 'delayButton').X, (F $c 'delayButton').Y)
$c.Invalidate(); Pump 200; Shot $c 'new_capture_tools'
SInv 'Store' 'SetBool' @('캡처.모자이크단추', $false) | Out-Null
SInv 'Store' 'SetBool' @('캡처.지연단추', $false) | Out-Null
$c.Invalidate(); Pump 200
$null = Inv $c 'OnKeyDown' @((New-Object Windows.Forms.KeyEventArgs ([Windows.Forms.Keys]::M)))
Check '설정에서 끄면 두 단추가 사라지고 M 키도 안 먹음' ((F $c 'delayButton').IsEmpty -and (F $c 'mosaicButton').IsEmpty -and -not (F $c 'mosaicMode'))
SInv 'Store' 'SetBool' @('캡처.모자이크단추', $true) | Out-Null
SInv 'Store' 'SetBool' @('캡처.지연단추', $true) | Out-Null
$c.Invalidate(); Pump 200
$null = Inv $c 'OnKeyDown' @((New-Object Windows.Forms.KeyEventArgs ([Windows.Forms.Keys]::T)))
$d = (T 'DelayShot').GetProperty('Current', $any).GetValue($null, $null)
Check 'T 를 누르면 화면을 닫고 세기' ($c.IsDisposed -and $d -ne $null)
if ($d) { $d.Close() }
SS 'CaptureForm' 'CopyForTest' $null
Done $main
