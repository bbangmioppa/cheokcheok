param([string]$Exe)
. (Join-Path $PSScriptRoot 'lib.ps1')
$sample = "한글 & ABC ř`r`n둘째 줄"
$read = [Func[string]]{ $sample }
$form = New-I 'PlainTextDropForm' @($read)
$hostForm = Host-Form $form $form.Width $form.Height
$preview = F $form 'preview'
$hold = F $form 'drag'
Check '열 때 복사함을 읽지 않음' ($preview.Text -eq '' -and -not $hold.Enabled)
(F $form 'load').PerformClick()
Check '미리보기에서 유니코드, 줄바꿈 유지' ($preview.Text -ceq $sample -and $preview.ReadOnly -and $hold.Enabled)
$obj = Inv $form DragData
Check 'UnicodeText 하나만 제공' ((@($obj.GetFormats($false)) -join ',') -eq 'UnicodeText')
Check '끌 내용은 화면에 보인 글과 같음' ($obj.GetData('UnicodeText', $false) -ceq $sample)
$sample = ''
(F $form 'load').PerformClick()
Check '글자가 없으면 이전 내용 지우기' ($preview.Text -eq '' -and -not $hold.Enabled)
$sample = "세 번째"
(F $form 'load').PerformClick()
Check '다시 읽으면 최신 내용' ($preview.Text -ceq $sample -and $hold.Enabled)
$memo = New-I 'QuickMemoForm' @([DateTime]::Today)
$memoHost = Host-Form $memo $memo.Width $memo.Height
function TextFields($control) { foreach ($c in $control.Controls) { if ($c -is [Windows.Forms.TextBox]) { $c }; TextFields $c } }
$memoBox = @(TextFields $memo)[0]
$memoBox.Text = 'original'
$memoBox.Select(0,0)
Add-Type -Name NativeEdit -Namespace CheokTesting -MemberDefinition '[System.Runtime.InteropServices.DllImport("user32.dll", CharSet=System.Runtime.InteropServices.CharSet.Unicode)] public static extern System.IntPtr SendMessage(System.IntPtr hwnd, int msg, System.IntPtr flags, string text);'
$null = [CheokTesting.NativeEdit]::SendMessage($memoBox.Handle, 0xC2, [IntPtr]1, 'edit-')
(F $form 'load').PerformClick()
Check '빠른 메모 본문·되돌리기 유지' ($memoBox.Text -eq 'edit-original' -and $memoBox.CanUndo -and -not $memoBox.AllowDrop)
$memoBox.Undo()
Check '빠른 메모 기존 편집 복구' ($memoBox.Text -eq 'original')
$form.Close()
$memo.Dispose()
$memoHost.Dispose()
$hostForm.Dispose()
Done $null
