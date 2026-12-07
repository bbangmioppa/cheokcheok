@echo off
rem CheokCheok build - uses only the C# compiler that ships with Windows (.NET Framework 4)
rem usage: build.bat [out.exe] [TEST|APTEST|IDEATEST]
rem common-ui\PhoneUi.cs = shared phone-style UI parts (also used by KanKan)
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
for %%I in ("%CSC%") do set FW=%%~dpI
set WM=%WINDIR%\System32\WinMetadata
rem Windows built-in OCR (Windows.Media.Ocr) - no SDK needed
set WINRT=/r:"%FW%System.Runtime.dll" /r:"%FW%System.Runtime.WindowsRuntime.dll" /r:"%WM%\Windows.Foundation.winmd" /r:"%WM%\Windows.Media.winmd" /r:"%WM%\Windows.Graphics.winmd" /r:"%WM%\Windows.Storage.winmd" /r:"%WM%\Windows.Globalization.winmd"
set "OUT=CheokCheok.exe"
if not "%~1"=="" set "OUT=%~1"
set TESTSRC=
if /i "%~2"=="TEST" set TESTSRC=/define:CHEOK_SCHEDULE_TEST /target:exe /main:ScheduleTests test\ScheduleTests.cs
if /i "%~2"=="APTEST" set TESTSRC=/target:exe /main:AutoPressTests test\AutoPressTests.cs
if /i "%~2"=="IDEATEST" set TESTSRC=/target:exe /main:IdeasTests test\IdeasTests.cs
"%CSC%" /nologo /target:winexe /codepage:65001 /optimize+ /win32icon:cheok.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Xml.Linq.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.VisualBasic.dll /r:"%FW%WPF\UIAutomationClient.dll" /r:"%FW%WPF\UIAutomationTypes.dll" /r:"%FW%WPF\WindowsBase.dll" %WINRT% /out:"%OUT%" %TESTSRC% CheokCheok.cs MacroTable.cs MacroListForm.cs ImageFind.cs MacroSchedule.cs AutoPress.cs CheokHelp.cs LastMacro.cs HomeBoard.cs ClickDots.cs SumCheck.cs SumCheckForm.cs KeepRun.cs CaptureEdit.cs common-ui\PhoneUi.cs common-ui\BotBanner.cs
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
echo BUILD OK: %OUT%
