param([string]$Exe,[string]$Dll,[string]$Shots)
[Console]::OutputEncoding=New-Object Text.UTF8Encoding($false)
Add-Type -TypeDefinition 'using System;using System.Text;using System.Runtime.InteropServices;public static class FW{ public delegate bool P(IntPtr h,IntPtr l);[DllImport("user32.dll")]static extern bool EnumWindows(P p,IntPtr l);[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr h,StringBuilder s,int n);[DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,int m,IntPtr w,IntPtr l);[DllImport("user32.dll")]static extern IntPtr GetDlgItem(IntPtr h,int i);[DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);
public static IntPtr Find(uint pid){IntPtr r=IntPtr.Zero;EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p==pid&&IsWindowVisible(h)&&GetDlgItem(h,6)!=IntPtr.Zero){r=h;return false;}return true;},IntPtr.Zero);return r;}
public static string Text(IntPtr h){var s=new StringBuilder(900);GetWindowText(GetDlgItem(h,0xFFFF),s,900);return s.ToString();}}'
$v=Join-Path (Split-Path -Parent $PSScriptRoot) 'firsttest'; $ap="$v\새 척척"
$rk='HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
foreach($ans in 6,7){
  Remove-Item "$ap\data_share" -Recurse -Force -ErrorAction SilentlyContinue; Remove-Item "$ap\main_saw.txt" -ErrorAction SilentlyContinue
  $p=Start-Process "$ap\CheokCheok.exe" -PassThru; $h=[IntPtr]::Zero; for($i=0;$i -lt 100 -and $h -eq [IntPtr]::Zero;$i++){ Start-Sleep -Milliseconds 100; $h=[FW]::Find($p.Id) }
  if($h -eq [IntPtr]::Zero){ "  실패 물음 창이 안 뜸"; if(!$p.HasExited){$p.Kill()}; continue }
  "  물음: "+([FW]::Text($h) -replace "`n",' ')
  $null=[FW]::PostMessage($h,0x111,[IntPtr]$ans,[IntPtr]::Zero); $null=$p.WaitForExit(8000); "  답 $ans 끝남 $($p.HasExited)"; Get-Content "$ap\main_saw.txt" -Encoding UTF8
}
$p=Start-Process "$ap\CheokCheok.exe" -PassThru; Start-Sleep 3; "  두 번째 켤 때 안 물음: "+$p.HasExited; if(!$p.HasExited){$p.Kill()}
Remove-Item "$ap\data_share" -Recurse -Force; $p=Start-Process "$ap\CheokCheok.exe" '/tray' -PassThru; Start-Sleep 3; "  로그인 때 켜지면 안 물음: "+$p.HasExited; if(!$p.HasExited){$p.Kill()}