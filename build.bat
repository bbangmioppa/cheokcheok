@echo off
rem CheokCheok Helper build - uses only the C# compiler that ships with Windows (.NET Framework 4)
rem usage: build.bat [out.exe] [TEST|APTEST|IDEATEST]
rem common-ui\PhoneUi.cs = shared UI components
cd /d "%~dp0"
set CSC=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe
if not exist "%CSC%" set CSC=%WINDIR%\Microsoft.NET\Framework\v4.0.30319\csc.exe
for %%I in ("%CSC%") do set FW=%%~dpI
set WM=%WINDIR%\System32\WinMetadata
rem Windows built-in OCR (Windows.Media.Ocr) - no SDK needed
set WINRT=/r:"%FW%System.Runtime.dll" /r:"%FW%System.Runtime.WindowsRuntime.dll" /r:"%WM%\Windows.Foundation.winmd" /r:"%WM%\Windows.Media.winmd" /r:"%WM%\Windows.Graphics.winmd" /r:"%WM%\Windows.Storage.winmd" /r:"%WM%\Windows.Globalization.winmd" /r:"%WM%\Windows.Data.winmd"
set "OUT=CheokCheok.exe"
if not "%~1"=="" set "OUT=%~1"
set TESTSRC=
if /i "%~2"=="TEST" set TESTSRC=/define:CHEOK_SCHEDULE_TEST /target:exe /main:ScheduleTests test\ScheduleTests.cs
if /i "%~2"=="APTEST" set TESTSRC=/target:exe /main:AutoPressTests test\AutoPressTests.cs
if /i "%~2"=="IDEATEST" set TESTSRC=/target:exe /main:IdeasTests test\IdeasTests.cs
"%CSC%" /nologo /target:winexe /codepage:65001 /optimize+ /win32icon:cheok.ico /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Core.dll /r:System.Xml.dll /r:System.Xml.Linq.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll /r:Microsoft.VisualBasic.dll /r:"%FW%WPF\UIAutomationClient.dll" /r:"%FW%WPF\UIAutomationTypes.dll" /r:"%FW%WPF\WindowsBase.dll" %WINRT% /out:"%OUT%" %TESTSRC% CheokCheok.cs OcrEnsemble.cs OcrHybridUia.cs /resource:ko_dic.gz,ko_dic.gz ShortcutUi.cs PasteClean.cs Widget.cs WidgetSettings.cs /resource:widget-icons\1.png,WidgetIcon1 /resource:widget-icons\2.png,WidgetIcon2 /resource:widget-icons\3.png,WidgetIcon3 /resource:widget-icons\4.png,WidgetIcon4 ImageFind.cs MacroSchedule.cs MacroPlan.cs MacroImport.cs AutoPress.cs CheokHelp.cs LastMacro.cs MacroRepeat.cs HomeBoard.cs ClickDots.cs SumCheck.cs SumCheckForm.cs KeepRun.cs NightTools.cs CaptureEdit.cs Extras4.cs SmartClipboard.cs SmartClipboardForm.cs Arithmetic.cs SettingsDraft.cs common-ui\PhoneUi.cs FamilyUi.cs IconTiles.cs Version.cs WindowPlace.cs MacroGuide.cs OldSettings.cs Effects.cs Effects8.cs Effects9.cs VisualFx.cs QuickWheel.cs QuickWheelForm.cs QuickWheelSettings.cs MacroControl.cs FocusFail.cs Magnifier.cs Dash.cs DashIcons.cs DashShell.cs DashViews.cs DashSettings.cs DocumentCards.cs ButtonHover.cs SmoothScroll.cs Comfort.cs /resource:CHANGELOG.md,CHANGELOG.md common-ui\BotBanner.cs
if errorlevel 1 (echo BUILD FAILED & exit /b 1)
echo BUILD OK: %OUT%
