param([string]$Exe,[string]$Shots,[string]$Dll,[string]$Mode='어둡게')
$NewDefaults=$true
$ExtraSettings=@('클립보드.기록=0',"화면.모드=$Mode")
. (Join-Path $PSScriptRoot 'lib.ps1')
$Out=Join-Path $Shots ($(if($Dll){'new'}else{'old'})+$(if($Mode -eq '밝게'){'L'}else{'D'})); New-Item -ItemType Directory -Force $Out | Out-Null
[Windows.Forms.Application]::SetCompatibleTextRenderingDefault($false)
try { SS 'Boot' 'RunKey' 'Software\CheokTestRun' } catch { "Boot: $_" }
$main = New-Main 1200 800
$lk=$null; if($Dll){ $dl=[Reflection.Assembly]::LoadFrom($Dll); $rt=$dl.GetType('CheokFix.R'); $rt.GetField('Cc',$any).SetValue($null,$asm); $rt.GetField('Main',$any).SetValue($null,(Raw $main)); $lk=$dl.GetType('CheokFix.LookFix'); $lk.GetMethod('Install').Invoke($null,@($asm)); "설치 $($lk.GetField('on',$any).GetValue($null))" }
function Walk($c){ $c; foreach($k in $c.Controls){ Walk $k } }
function Look($f,$name){ $g=@{}; foreach($c in (Walk $f)){ $n=$c.GetType().FullName
  if($c -is [Windows.Forms.ButtonBase]){ $n+=" flat=$($c.FlatStyle)"; if($c.Region){$n+=' region'} } elseif($c -is [Windows.Forms.ComboBox]){ $n+=" flat=$($c.FlatStyle) draw=$($c.DrawMode)" } elseif(-not($c -is [Windows.Forms.UpDownBase] -or $c -is [Windows.Forms.ListView] -or $c -is [Windows.Forms.ListBox] -or $c -is [Windows.Forms.ScrollBar] -or $c -is [Windows.Forms.DataGridView] -or $c -is [Windows.Forms.TabControl] -or $c -is [Windows.Forms.DateTimePicker] -or $c -is [Windows.Forms.TrackBar])){ continue }
  if($n -match 'UpDownButtons|UpDownEdit'){continue}; $g[$n]=@($g[$n])+@(($c.Text -replace '\s+',' ')) }
 "## $name $($f.Size)"; foreach($k in $g.Keys){ $v=@($g[$k] | Where-Object {$_}); "   $($g[$k].Count-0) $k :: $((($v | Select-Object -First 8) -join ' / '))" } }
$none=[Action]{}
$list=@(
 @('AutoKeepForm',@($none)),@('AutoPressForm',$null),@('CaptureEditForm',@((New-Object Drawing.Bitmap 600,300),'복사')),@('CaptureHistoryForm',@()),@('ChangeLogForm',@()),@('CheatSheetForm',@()),@('DateCalculatorForm',@($true,$null)),@('DeadlineForm',@()),@('FirstSetupCard',@()),@('HelpForm',@()),@('HolidayEditForm',@()),@('ImageConversionForm',@()),@('InsertTextForm',@($null)),@('MacroStepForm',@('click',$null)),@('MacroTimeForm',@($true)),@('MergeForm',@()),@('MoneyInputForm',@('1250000',$null)),@('NoteInputForm',@()),@('PasteCleanForm',@()),@('PlainTextDropForm',@($null)),@('PowerForm',@()),@('PowerWarnForm',@($false,60)),@('QuickMemoForm',@([DateTime]::Now)),@('ReviveForm',@()),@('ScheduleNoticeForm',@('시험',$none,$none)),@('SumCheckForm',@()),@('SymbolForm',@()),@('TemplateEditForm',@()),@('TemplateFillForm',@('2026. 12. 22.',$true,$null)),@('TextPickerForm',@('홍길동 010-1234-5678',$null)),@('UnitConverterForm',@('100',$true,$null)),@('WelcomeForm',@()),@('WidgetSettings',@($none)),@('WindowLayoutForm',@()),@('MacroBar',@([Drawing.Color]::FromArgb(30,40,50),$true,$true)),@('PhoneMemoForm',@([DateTime]::Now,$null)),@('PlanNotice',@()),@('AutoPressEditForm',@($null,$null,$null)),@('OldMacroForm',@($null,$null,$null,$null)),@('AutoHelperPanel',@($null,(New-Object Windows.Forms.ToolTip))),@('SnipKeyNotice',@($none)),@('CaptureCardForm',@((New-Object Drawing.Bitmap 300,200),'찍었어요','',$true)),@('HighlightForm',@()),@('AlarmPopup',@('회의','14:00',$null)))
foreach($x in $list){ "> $($x[0])"; [Console]::Out.Flush(); try{ $a=$x[1]; if($null -eq $a){ $a=@($null) }; $f=New-I $x[0] ([object[]]$a)
  $f.StartPosition='Manual'; $f.Location=New-Object Drawing.Point 40,40; $f.ShowInTaskbar=$false; $f.Show(); Pump 200; $null=SInv 'Soft' 'Skin' @($f); if($lk){ $lk.GetMethod('Watch').Invoke($null,@((Raw $f))) }; Pump 350; Look $f $x[0]; try{ Shot-Settings $f $x[0] }catch{ "   사진 $_" }; $f.Hide() }catch{ "## $($x[0]) 못 엶: $($_.Exception.GetBaseException().Message)" } }
$null=SInv 'Soft' 'Skin' @($main); Look $main 'MainForm'
Done $main