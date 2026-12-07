param([string]$Exe)
. (Join-Path $PSScriptRoot 'lib.ps1')
$box = New-Object Drawing.Rectangle 12,14,17,15
$shot = New-Object Drawing.Bitmap 100,100
$g = [Drawing.Graphics]::FromImage($shot); $g.Clear([Drawing.Color]::Orange); $g.Dispose()
$c = New-I 'CaptureForm' @((([enum]::GetValues((T 'CapMode')))[0]), $shot)
SF $c 'selRect' (New-Object Drawing.Rectangle 10,10,50,50)
(F $c 'mosaicMasks').Add($box)
$part = Inv $c 'Crop' @((F $c 'selRect'))
Check '가릴 영역은 원래 색이 출력되지 않음' ($part.GetPixel(2,4).ToArgb() -ne [Drawing.Color]::Orange.ToArgb())
Check '밖의 화소는 보존' ($part.GetPixel(1,4).ToArgb() -eq [Drawing.Color]::Orange.ToArgb())
$before = $part.GetPixel(2,4).ToArgb(); $part.Dispose()
$g = [Drawing.Graphics]::FromImage($shot); $g.Clear([Drawing.Color]::Cyan); $g.Dispose()
$part = Inv $c 'Crop' @((F $c 'selRect'))
Check '모자이크 무늬는 원본에 관계없이 동일' ($part.GetPixel(2,4).ToArgb() -eq $before)
$part.Dispose()
$null = Inv $c 'ChooseCaptureMode' @((([enum]::GetValues((T 'CapMode')))[4]))
Check '표시가 있을 때 녹화로 바뀌지 않음' ((F $c 'mode') -eq 'SaveCopy')
$c.Dispose()
$now = [datetime]'2026-12-04'
Check '오늘 마감 D-day' ((SInv 'DeadlineForm' 'Caption' @($now, $now)) -eq 'D-day')
Check '앞으로 남은 날' ((SInv 'DeadlineForm' 'Caption' @($now.AddDays(3), $now)) -eq 'D-3')
Check '지난 날' ((SInv 'DeadlineForm' 'Caption' @($now.AddDays(-1), $now)) -eq 'D+1')
$text = SInv 'PhoneMemoForm' 'Card' @(([datetime]'2026-12-04T12:03:00'), '가짜 이름', '000-0000', '회신 요청', '내일 연락')
Check '전화 카드에 입력한 4칸과 시각이 들어감' ($text -match '12:03' -and $text -match '가짜 이름' -and $text -match '000-0000' -and $text -match '회신 요청' -and $text -match '내일 연락')
$book = New-I 'RunBook'
$book.Items[0].Title = '아침 문서'; $book.Items[0].Target = 'C:\fake\file.txt'
$book.Items[2].Title = '가짜 사이트'; $book.Items[2].Target = 'https://example.invalid/'
$null = SInv 'Store' 'Set' @('아침시작묶음','0,2,3,99')
$script:targets = $null
$submit = [Action[CheokCheok.RunItem[]]]{ param($v) $script:targets = $v }
$f = New-I 'MorningForm' @($book, $submit)
$list = F $f 'items'
Check '비어 있는 항목을 빼고 선택 복원' ($list.Items.Count -eq 2 -and $list.CheckedItems.Count -eq 2)
Check '열기 전 항목이 실행되지 않음' ($null -eq $script:targets)
$null = Inv $f 'OpenChecked'
Check '가짜 실행 콜백에 현재 대상 두 개만 전달됨' ($script:targets.Length -eq 2 -and $script:targets[0].Target -eq 'C:\fake\file.txt' -and $script:targets[1].Target -eq 'https://example.invalid/')
$f.Dispose()
Done $null
