param([string]$Exe)
. (Join-Path $PSScriptRoot 'lib.ps1')
$mode = [Enum]::Parse((T 'CapMode'),'SaveCopy')
$c = New-I 'CaptureForm' @($mode,(New-Object Drawing.Bitmap 100,100))
function Key($key) { $null = Inv $c OnKeyDown @((New-Object Windows.Forms.KeyEventArgs ([Windows.Forms.Keys]$key))) }
function Mouse($method,$x,$y) { $null = Inv $c $method @((New-Object Windows.Forms.MouseEventArgs 'Left',1,$x,$y,0)) }
Key 'M'
Key 'M'
Check 'M 반복 입력에서도 가림 모드 유지' ((F $c 'mosaicMode'))
Mouse OnMouseDown 10 10
Mouse OnMouseMove 80 80
Key 'M'
Key 'D5'
Check '영역 선택 중 반복 키에도 가림과 캡처 모드 유지' ((F $c 'mosaicMode') -and (F $c 'mode') -eq 'SaveCopy')
if ((F $c 'mosaicMode')) { Mouse OnMouseUp 80 80 }
Check '영역 선택 후 출력하기 전에 가림 입력 대기' (-not $c.IsDisposed -and (F $c 'mosaicMasks').Count -eq 0)
$c.Dispose()
Done $null
