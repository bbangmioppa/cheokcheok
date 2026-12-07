# 시험 ps1 을 '숨은 데스크톱'에서 돌림: 창·알림창이 사용자 화면에 안 뜨고 초점도 안 뺏음. 출력은 파일로 받아 보여 줌.
# 사용: powershell -File hidden.ps1 -Script t_search.ps1 [-Args '-Mode 밝게'] [-TimeoutSec 180]
param([Parameter(Mandatory=$true)][string]$Script, [string]$ArgLine = '', [int]$TimeoutSec = 240)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = New-Object Text.UTF8Encoding($false)
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class HidDesk {
  [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct SI { public int cb; public string r1; public string desktop; public string title; public int x,y,cx,cy,xc,yc,fill,flags; public short show, r2; public IntPtr r3, i, o, e; }
  [StructLayout(LayoutKind.Sequential)] public struct PI { public IntPtr p, t; public int pid, tid; }
  [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern IntPtr CreateDesktop(string n, IntPtr dev, IntPtr mode, int flags, uint access, IntPtr sa);
  [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr h);
  [DllImport("kernel32.dll", CharSet=CharSet.Unicode, SetLastError=true)] static extern bool CreateProcess(string app, System.Text.StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref SI si, out PI pi);
  [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr h, uint ms);
  [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr h, uint code);
  [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr h, out uint code);
  [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
  public static int Run(string cmd, string dir, int ms) {
    string name = "cheoktest" + System.Diagnostics.Process.GetCurrentProcess().Id;
    IntPtr d = CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
    if (d == IntPtr.Zero) throw new Exception("CreateDesktop " + Marshal.GetLastWin32Error());
    try {
      SI si = new SI(); si.cb = Marshal.SizeOf(typeof(SI)); si.desktop = "winsta0\\" + name; PI pi;
      if (!CreateProcess(null, new System.Text.StringBuilder(cmd), IntPtr.Zero, IntPtr.Zero, false, 0x08000000, IntPtr.Zero, dir, ref si, out pi)) throw new Exception("CreateProcess " + Marshal.GetLastWin32Error());
      uint code = 0;
      if (WaitForSingleObject(pi.p, (uint)ms) != 0) { TerminateProcess(pi.p, 99); code = 99; WaitForSingleObject(pi.p, 3000); } else GetExitCodeProcess(pi.p, out code);
      CloseHandle(pi.p); CloseHandle(pi.t); return (int)code;
    } finally { CloseDesktop(d); }
  }
}
'@
$path = Join-Path $PSScriptRoot $Script
$log = Join-Path $env:TEMP ('cheok_hidden_' + [guid]::NewGuid().ToString('N') + '.txt')
$wrap = "$log.ps1"
$body = "[Console]::OutputEncoding = New-Object Text.UTF8Encoding(`$false)`r`ntry { & '$path' $ArgLine *>&1 | Out-String -Stream -Width 300 | ForEach-Object { [IO.File]::AppendAllText('$log', `$_ + `"``r``n`") } }`r`ncatch { [IO.File]::AppendAllText('$log', `"== 시험 중 오류: `" + (`$_ | Out-String)); exit 1 }"
[IO.File]::WriteAllText($wrap, $body, (New-Object Text.UTF8Encoding($true)))
$code = [HidDesk]::Run("powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File `"$wrap`"", $PSScriptRoot, $TimeoutSec * 1000)
if (Test-Path $log) { Get-Content $log -Encoding UTF8 }
"== 끝 코드 $code$(if ($code -eq 99) { ' (시간 초과 또는 99)' })"
Remove-Item $log, $wrap -ErrorAction SilentlyContinue
