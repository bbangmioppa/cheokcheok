param([string]$Exe,[string]$Dll,[string]$Shots)
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
$asm=[Reflection.Assembly]::LoadFrom($Exe)
Add-Type -Path (Join-Path $PSScriptRoot 'OcrBench.cs') -ReferencedAssemblies System.Windows.Forms,System.Drawing,System.Core
$a=@('처음 시작할 때 서류를 먼저 정리해 주세요','현장에 도착하면 전화 부탁드립니다','견적서 금액은 1,250,000원입니다','케이블 길이를 다시 확인했습니다','어제 저장한 파일을 열어 보세요','설치 일정이 다음 주로 변경되었습니다','거래처에서 세금계산서를 요청했어요','점검 결과 이상이 없었습니다','처리가 끝나면 바로 연락드리겠습니다','전기 공사 내역서를 첨부합니다')
$b=@('회의 자료는 저녁까지 보내 주시기 바랍니다','먼저 배전반 위치를 표시해 두었습니다','천천히 읽고 서명한 뒤 제출하세요','지난번 처음으로 계약한 업체입니다','커피는 컵에 담아 탁자 위에 놓았다','창고 열쇠를 어디에 두었는지 모르겠어요','품목별 수량과 단가를 비교했습니다','터파기 작업은 오전에 마쳤습니다','휴대폰 번호 010-1234-5678로 문자 주세요','추가 비용이 발생하면 미리 알려 드립니다')
$d=[Reflection.Assembly]::LoadFrom($Dll); $rt=$d.GetType('CheokFix.ReadFix'); $m=[OcrBench].GetMethod('Draw',[Reflection.BindingFlags]'NonPublic,Static')
$bmp=$m.Invoke($null,@([string[]]$a,'맑은 고딕',[single]8,$true,$false)); $bmp.Save("$Shots\50_ocr.png"); $rt.GetMethod('Probe').Invoke($null,@($bmp,[string[]]$a))