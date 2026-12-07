param([string]$Exe)
. (Join-Path $PSScriptRoot 'lib.ps1')
$art = New-Object Drawing.Bitmap 100,100
$g = [Drawing.Graphics]::FromImage($art); $g.Clear([Drawing.Color]::Orange); $g.Dispose()
$mode = [Enum]::Parse((T 'CapMode'),'SaveCopy')
$c = New-I 'CaptureForm' @($mode,$art)
SF $c 'selRect' (New-Object Drawing.Rectangle 10,10,80,80)
SF $c 'mosaicMode' $true
(F $c 'mosaicMasks').Add((New-Object Drawing.Rectangle 15,15,6,6))
$null = Inv $c OnMouseDown @((New-Object Windows.Forms.MouseEventArgs 'Left',1,42,20,0))
$null = Inv $c OnMouseMove @((New-Object Windows.Forms.MouseEventArgs 'Left',0,42,40,0))
$null = Inv $c OnMouseUp @((New-Object Windows.Forms.MouseEventArgs 'Left',1,42,40,0))
$part = Inv $c 'Crop' @((F $c 'selRect'))
Check '1픽셀 드래그도 미리보기와 같이 가림' ($part.GetPixel(32,20).ToArgb() -ne [Drawing.Color]::Orange.ToArgb())
$part.Dispose(); $c.Dispose()
$date = [DateTime]::Today
$memo = New-I 'QuickMemoForm' @($date)
$file = Join-Path $tmp (SInv 'QuickMemoForm' 'MemoFile' @($date))
[IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($file)) | Out-Null
[IO.File]::WriteAllText($file,'기존 시험 자료')
$null = Host-Form $memo $memo.Width $memo.Height
$edit = (F $memo 'rows').Controls | Where-Object { $_ -is [Windows.Forms.TextBox] }
$save = (F $memo 'buttons').Controls | Where-Object Text -EQ '저장'
$edit.Text = '가짜 미저장 내용'
$lock = [IO.File]::Open($file,[IO.FileMode]::Open,[IO.FileAccess]::ReadWrite,[IO.FileShare]::None)
try {
    $save.PerformClick()
    Check '파일 잠금에서는 저장 성공으로 표시하지 않음' ((F $memo 'result').Text -like '*저장하지 못*')
} finally { $lock.Dispose() }
Check '기존 자료 보존' ([IO.File]::ReadAllText($file) -eq '기존 시험 자료')
$save.PerformClick()
Check '잠금을 푼 뒤 같은 입력으로 다시 저장' ([IO.File]::ReadAllText($file).Trim() -eq '가짜 미저장 내용')
Done $null
