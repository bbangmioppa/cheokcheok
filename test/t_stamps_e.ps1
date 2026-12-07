param([switch]$Before)
if ($Before) { $Exe = Join-Path $PSScriptRoot '..\InstalledBaseline.exe' }
. (Join-Path $PSScriptRoot 'lib.ps1')
function ClickAt($form, $x, $y) {
    $null = Inv $form 'OnMouseDown' @((New-Object Windows.Forms.MouseEventArgs 'Left',1,$x,$y,0))
    $null = Inv $form 'OnMouseUp' @((New-Object Windows.Forms.MouseEventArgs 'Left',1,$x,$y,0))
}
function KeyAt($form, $key) { $null = Inv $form OnKeyDown @((New-Object Windows.Forms.KeyEventArgs ([Windows.Forms.Keys]$key))) }
function Art($w,$h) {
    $bmp = New-Object Drawing.Bitmap $w,$h
    $g = [Drawing.Graphics]::FromImage($bmp)
    try { $g.Clear([Drawing.Color]::AliceBlue) } finally { $g.Dispose() }
    return ,$bmp
}
try {
    $mode = [Enum]::Parse((T CapMode),'SaveCopy')
    $width = [Windows.Forms.Screen]::PrimaryScreen.Bounds.Width
    $bmp = Art $width 480
    $f = New-I CaptureForm @($mode, $bmp)
    $f.ClientSize = New-Object Drawing.Size $width,480
    SF $f selRect (New-Object Drawing.Rectangle 80,150,440,230)
    Shot $f 'stamps-capture-before-mark'
    $numbers = F $f stamps
    $toggle = (F $numbers buttons)[0]
    ClickAt $f ($toggle.X + 10) ($toggle.Y + 10)
    Check '캡처 도장 단추로 켜기' (Inv $numbers get_Active @())
    SF $f selRect ([Drawing.Rectangle]::Empty)
    $null = Inv $f OnMouseDown @((New-Object Windows.Forms.MouseEventArgs 'Left',1,80,150,0))
    $null = Inv $f OnMouseMove @((New-Object Windows.Forms.MouseEventArgs 'Left',0,519,379,0))
    $null = Inv $f OnMouseUp @((New-Object Windows.Forms.MouseEventArgs 'Left',1,519,379,0))
    Check '도장 모드는 영역을 끈 뒤 기다림' ((F $f selRect).Width -eq 440 -and -not $f.IsDisposed)
    foreach($x in 140,240,340){ ClickAt $f $x 185 }
    Check '캡처 클릭 세 번' ((F $numbers points).Count -eq 3)
    $crop = Inv $f Crop @((New-Object Drawing.Rectangle 80,150,440,230))
    Check '출력 그림에 번호 픽셀' ($crop.GetPixel(60,24).R -gt 120 -and $crop.GetPixel(60,24).G -lt 90)
    $crop.Save((Join-Path $Out 'stamps-captured-output.png'))
    $crop.Dispose()
    Shot $f 'stamps-capture-after'
    KeyAt $f 'Control, Z'
    Check '캡처 번호 하나 취소' ((F $numbers points).Count -eq 2)
    KeyAt $f Delete
    Check '캡처 번호 모두 지움' ((F $numbers points).Count -eq 0)
    $f.Dispose()

    $h = New-I HighlightForm @()
    SF $h vs (New-Object Drawing.Rectangle 0,0,$width,480)
    $layer = Art $width 480
    $g = [Drawing.Graphics]::FromImage($layer)
    try {
        KeyAt $h N
        foreach($x in 140,240,340){ ClickAt $h $x 210 }
        $marks = F $h stamps
        Check '화면 위 번호 세 개' ((F $marks points).Count -eq 3)
        $null = Inv $h RenderLayer @($g)
        $layer.Save((Join-Path $Out 'stamps-screen-after.png'))
        Check '화면 위 번호 픽셀' ($layer.GetPixel(140,199).R -gt 120 -and $layer.GetPixel(140,199).G -lt 90)
        KeyAt $h 'Control, Z'
        Check '화면 위 마지막 번호 취소' ((F $marks points).Count -eq 2)
        KeyAt $h Delete
        Check '화면 위 번호 모두 지움' ((F $marks points).Count -eq 0)
    } finally { $g.Dispose(); $layer.Dispose(); $h.Dispose() }
} catch { Check '예외 없이 종료' $false $_.Exception.GetBaseException().Message; $_.ScriptStackTrace }
Done $null
