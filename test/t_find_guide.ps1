param([string]$Exe, [string]$ThemeMode = '밝게')
$ExtraSettings = @("화면.모드=$ThemeMode")
. (Join-Path $PSScriptRoot 'lib.ps1')
$help = New-I 'HelpForm'
$null = Host-Form $help $help.Width $help.Height
Check '찾기 판 제목' ($help.Text -like '*기능 찾기 판*')
$null = Inv $help Query @('아침 시작 묶음')
$grid = F $help 'grid'
Check '검색 결과와 여는 위치' ($grid.CurrentRow -and $grid.CurrentRow.Cells[0].Value -eq '아침 시작 묶음' -and (F $help 'how').Text -like '*홈 또는 트레이*')
foreach ($control in (F $help 'search'), $grid) {
    $control.Select()
    $before = $grid.CurrentCell
    $focus = $help.ActiveControl
    $handled = $true
    foreach ($i in 1..8) {
        $msg = [Windows.Forms.Message]::Create($control.Handle, 0x100, [IntPtr]13, [IntPtr]0)
        $handled = ($control.PreProcessMessage([ref]$msg) -and $handled)
    }
    Check 'Enter 반복은 화면과 선택을 바꾸지 않음' ($handled -and $help.Visible -and $grid.CurrentCell -eq $before -and $help.ActiveControl -eq $focus)
}
Check '찾기 판 검색 결과는 읽기 전용' ($grid.ReadOnly -and -not $help.AcceptButton)
Shot $help "기능찾기_$ThemeMode"
$null = Inv $help Query @('없는기능999')
Check '검색 결과 없음 표시' ($grid.Rows.Count -eq 0 -and (F $help 'how').Text -eq '')
$null = Inv $help Query @('캡처')
Check '기존 도움말 검색 유지' ($grid.Rows.Count -gt 0 -and (F $help 'tip').Text.Length -gt 0)
Done $null