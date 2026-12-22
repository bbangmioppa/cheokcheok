using System; using System.Collections; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Reflection; using System.Runtime.InteropServices; using System.Text; using System.Windows.Forms;
namespace CheokFix {
public static class SettingsTest {
  static StringBuilder log = new StringBuilder(); static int fails; static Form main; static string shots;
  static void Ok(string n, bool ok, string x) { if (!ok) fails++; log.AppendLine((ok ? "  OK   " : "  실패 ") + n + "  " + x); }
  static void Pump(int ms) { var s = System.Diagnostics.Stopwatch.StartNew(); while (s.ElapsedMilliseconds < ms) { Application.DoEvents(); System.Threading.Thread.Sleep(8); } }
  static object V { get { return R.Get(R.Get(main, "dash"), "Settings"); } }
  static object D { get { return R.Get(V, "draft"); } }
  static IEnumerable<object> Groups { get { return ((IList)R.Get(V, "groups")).Cast<object>(); } }
  static IEnumerable<object> Items(object g) { return ((IList)R.Get(g, "Items")).Cast<object>(); }
  static object Item(string label) { return Groups.SelectMany(Items).First(i => R.Str(i, "Label") == label); }
  static void Act(string label) { ((Action)R.Get(Item(label), "Act"))(); }
  static void Pick(string label, string text) { SettingsFix.LastMenu = null; Act(label); ToolStripItem i = SettingsFix.LastMenu.Items.Cast<ToolStripItem>().First(x => x.Text.Trim('✓', ' ').StartsWith(text)); i.PerformClick(); Application.DoEvents(); }
  static void Shot(Control c, string name) { using (var b = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height))) { c.DrawToBitmap(b, new Rectangle(Point.Empty, b.Size)); b.Save(Path.Combine(shots, name + ".png")); } }
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumThreadWindows(uint t, EnumProc p, IntPtr l); [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
  static HashSet<IntPtr> Wins() { var l = new HashSet<IntPtr>(); EnumThreadWindows(GetCurrentThreadId(), (h, p) => { if (IsWindowVisible(h)) l.Add(h); return true; }, IntPtr.Zero); return l; }
  static string Title(IntPtr h) { var s = new StringBuilder(200); GetWindowText(h, s, 200); var c = new StringBuilder(80); GetClassName(h, c, 80); return s.Length > 0 ? s.ToString() : "(" + c + ")"; }
  // 누르면 새로 뜬 창 이름을 적고 닫아요
  static string Opened(Action a, int wait, Action<Form> look)
  {
    var before = Wins(); var seen = new List<string>(); var t = new System.Windows.Forms.Timer { Interval = wait }; int n = 0;
    t.Tick += delegate { n++; foreach (IntPtr h in Wins()) if (!before.Contains(h)) { string s = Title(h); var f = Control.FromHandle(h) as Form; if (f == null && !s.Contains("#32770") && s.StartsWith("(")) continue; if (!seen.Contains(s)) { seen.Add(s); if (look != null && f != null) look(f); } if (f != null) { var tb = f; if (f.Modal) f.DialogResult = DialogResult.Cancel; else f.Close(); } else PostMessage(h, 0x10, IntPtr.Zero, IntPtr.Zero); } if (n > 25) t.Stop(); };
    t.Start(); try { a(); } catch (Exception e) { seen.Add("예외 " + e.Message); } Pump(wait + 120); t.Dispose(); foreach (IntPtr h in Wins()) if (!before.Contains(h)) { var f = Control.FromHandle(h) as Form; if (f != null) f.Close(); } Pump(30);
    return string.Join(" / ", seen.ToArray());
  }
  public static string Run(Assembly cc, Form m, string dir, string exe)
  {
    main = m; shots = dir; R.Cc = cc; R.Main = m; try { Go(exe); } catch (Exception e) { fails++; log.AppendLine("== 예외 " + e); }
    log.AppendLine("== 실패 " + fails); return log.ToString();
  }
  static void Go(string exe)
  {
    R.Call(R.T("Store"), "Set", "움직임.sheen", "0");
    Ok("붙임", SettingsFix.Install(R.Cc, main), ""); object shell = R.Get(main, "dash"); R.Call(shell, "ShowPage", 9); Pump(300);
    log.AppendLine("  " + string.Join(" | ", Groups.Select(g => R.Str(g, "Name") + " " + Items(g).Count(i => !(bool)R.Get(i, "Detail")) + "+" + Items(g).Count(i => (bool)R.Get(i, "Detail"))).ToArray()));
    byte[] raw = File.ReadAllBytes(exe); string u = Encoding.Unicode.GetString(raw) + Encoding.Unicode.GetString(raw, 1, raw.Length - 1);
    foreach (object i in Groups.SelectMany(Items)) { string key = R.Get(i, "Key") as string; if (key != null && !key.StartsWith("설정모음") && key != "캡처.창이름" && key != "녹화뒤이름묻기" && key != "글씨뽑기다듬기" && !u.Contains(key) && !key.StartsWith("기능.")) Ok("척척에 없는 이름", false, key); string t = R.Get(i, "ActText") as string; if (t == "바꾸기") Ok("값을 못 읽음", false, R.Str(i, "Label")); if (R.Get(i, "Options") != null && Array.IndexOf((string[])R.Get(i, "Options"), R.Setting(key, R.Str(i, "Def"))) < 0) Ok("고를 값에 없음", false, key + "=" + R.Setting(key, R.Str(i, "Def"))); }
    var labels = Groups.SelectMany(Items).Select(i => R.Str(i, "Label")).ToArray(); Ok("이름이 겹치지 않음", labels.Distinct().Count() == labels.Length, labels.Length + "줄");
    // 예전 창의 처음 값과 비교
    Type tf = R.T("SettingsForm"); ConstructorInfo ctor = tf.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).First(x => x.GetParameters().Length == 3); var old = new Dictionary<string, bool>();
    foreach (string g in new[] { "Phrase", "Macro", "Screen", "Format", "Alarm", "General", "Look" }) { Delegate build = SettingsFix.Wrap(ctor.GetParameters()[1].ParameterType, typeof(SettingsTest).GetMethod("BuildOld", BindingFlags.Static | BindingFlags.NonPublic)); using (var f = (Form)ctor.Invoke(new object[] { Enum.Parse(R.T("SettingsGroup"), g), build, new Size(1200, 900) })) { foreach (Control c in Deep(f)) if (c.GetType().Name == "ToggleBox") old[c.Text] = ((CheckBox)c).Checked; R.Call(R.Get(f, "Draft"), "Close"); } }
    log.AppendLine("  예전 창 켜기 칸 " + old.Count + "개"); foreach (string s in old.Keys.Where(x => x.Contains("자동 등록") || x.Contains("Windows 키"))) log.AppendLine("  예전: " + s + " = " + old[s]);
    foreach (string[] q in new[] { new[] { "캡처를 클립보드 기록에도 넣기", "자동 등록" }, new[] { "한글·영문 상태 맞추기", "한글·영문 입력 상태" }, new[] { "붙일 때 줄바꿈 정리", "붙일 때 줄바꿈" }, new[] { "녹화 중 누른 자리 번호", "번호 점" }, new[] { "목록에 아이콘", "아이콘 보이기" }, new[] { "Windows 키 길게 눌러 단축키 보기", "Windows 키" }, new[] { "날짜 계산기", "날짜 계산기" }, new[] { "글자 뽑는 중 표시", "OCR 레이저" }, new[] { "둥근 알림", "알약" }, new[] { "퀵휠 쓰기", "" } }) { if (q[1] == "") continue; string k = old.Keys.FirstOrDefault(x => x.Contains(q[1])); object it = Item(q[0]); if (k == null) { Ok("예전 칸 찾기", false, q[1]); continue; } Ok("처음 값 같음: " + q[0], R.Flag(R.Str(it, "Key"), R.Str(it, "Def") == "1") == old[k], ""); }
    // 여덟 묶음 그리기(간단히·자세히)
    foreach (bool more in new[] { false, true }) { R.Call(R.T("Store"), "SetBool", "대시보드.설정자세히", more); for (int i = 0; i < 8; i++) { R.Set(V, "sel", i); R.Call(V, "Rebuild"); Pump(40); int rows = Deep((Control)V).Count(c => c is Panel && c.Controls.OfType<Label>().Any(l => labels.Contains(l.Text))); int want = Items(Groups.ElementAt(i)).Count(x => more || !(bool)R.Get(x, "Detail")); Ok("그리기 " + R.Str(Groups.ElementAt(i), "Name") + (more ? " 자세히" : ""), rows == want, rows + "줄"); foreach (Label l in Deep((Control)V).OfType<Label>().Where(l => labels.Contains(l.Text))) if (TextRenderer.MeasureText(l.Text, l.Font).Width > l.Width + 4) log.AppendLine("  글 잘림 " + l.Text); if (!more || i == 1 || i == 6) Shot(main, "set_" + i + (more ? "m" : "")); } }
    // 값 바꾸기 → 취소
    SettingsFix.TestMenu = true; SettingsFix.TestInput = (t, s) => "55"; SettingsFix.TestYes = s => { log.AppendLine("  물음: " + s.Replace("\n", " ")); return true; };
    Pick("형광펜 색", "하늘"); Ok("형광펜 색", R.Setting("형광펜색", "") == "3" && (bool)R.Get(D, "Dirty"), ""); Pick("형광펜 굵기", "직접"); Ok("직접 쓰기", R.Setting("형광펜굵기", "") == "55", ""); SettingsFix.TestInput = (t, s) => "999"; Pick("형광펜 굵기", "직접"); Ok("범위 밖은 안 받음", R.Setting("형광펜굵기", "") == "55", "");
    R.Set(V, "sel", 4); R.Call(V, "Rebuild"); Pick("날짜 모양", "2026년"); Pump(300); Ok("보이는 단추 글도 바뀜", Deep((Control)V).Any(c => c.GetType().Name == "DashButton" && c.Text.StartsWith("2026년 12월")), ""); Shot(main, "set_retitle"); Ok("날짜 모양", R.Setting("날짜모양", "") == "yyyy년 M월 d일", ""); Pick("Win+N 눌렀을 때", "아무것도"); Pick("캡처 보관 기간", "30일"); Pick("가운데 단추", "문구"); Pump(300); Ok("단추 글이 따라 바뀜", R.Str(Item("날짜 모양"), "ActText").Contains("년") && R.Str(Item("가운데 단추"), "ActText").StartsWith("문구"), R.Str(Item("날짜 모양"), "ActText"));
    string disk = File.ReadAllText(Path.Combine((string)R.Get(R.T("Store"), "Dir"), "settings.txt")); Ok("[저장] 전엔 파일에 없음", !disk.Contains("형광펜색=3"), ""); R.Call(V, "Revert"); Pump(300); Ok("[취소]하면 모두 처음으로", R.Setting("형광펜색", "0") == "0" && R.Setting("날짜모양", "yyyy. M. d.") == "yyyy. M. d." && !(bool)R.Get(D, "Dirty") && R.Str(Item("날짜 모양"), "ActText").StartsWith("2026. 12"), R.Str(Item("날짜 모양"), "ActText"));
    // 움직임 한 줄
    string[] ids = ((IEnumerable)R.Get(R.T("Motion"), "Effects")).Cast<object>().Select(e => R.Str(e, "Id")).ToArray(); Func<string> state = () => string.Join("", ids.Select(i => R.Flag("움직임." + i, true) ? "1" : "0").ToArray()); string was = state();
    Pick("움직임", "조금"); Ok("조금 = 알림만", state().Count(c => c == '1') == 15 && R.Flag("움직임.전체", true), state()); R.Call(V, "Commit"); Pump(300); Pick("움직임", "없음"); Ok("없음", !R.Flag("움직임.전체", true), ""); Pick("움직임", "보통"); Ok("보통 = 하나씩 꺼 둔 것까지 그대로", state() == was && R.Flag("움직임.전체", true) && was.Contains("0"), state()); R.Call(V, "Commit"); Pump(300); Ok("움직임 글", R.Str(Item("움직임"), "ActText").StartsWith("보통"), "");
    // 일 붙이기 합친 칸
    R.Call(R.T("Store"), "Set", "금액일붙이기", "1"); R.Call(D, "Edit", (Action)delegate { R.Call(R.T("Store"), "SetBool", "금액넣기일자동", false); }); Pump(300); Ok("'일' 끄면 두 칸 모두 꺼짐", !R.Flag("금액일붙이기", false), ""); R.Call(V, "Revert"); Pump(300); R.Call(R.T("Store"), "Set", "금액일붙이기", "0");
    // 저장 뒤 적용
    Action<string, bool> flip = (k, v) => R.Call(D, "Edit", (Action)delegate { R.Call(R.T("Store"), "SetBool", k, v); }); Func<bool> boot = () => (bool)R.Call(R.T("Boot"), "IsOn");
    bool b0 = boot(); flip("설정모음.자동시작", !b0); Pump(300); Ok("[저장] 전엔 자동 켜기 그대로", boot() == b0, ""); R.Call(V, "Commit"); Pump(400); Ok("[저장]하면 자동 켜기 바뀜", boot() == !b0, ""); flip("설정모음.자동시작", b0); R.Call(V, "Commit"); Pump(400); Ok("다시 저장하면 처음대로", boot() == b0, "");
    R.Call(R.T("Boot"), "Set", !b0); Pump(400); Ok("밖에서 바뀌면 따라감", R.Flag("설정모음.자동시작", false) == !b0, ""); R.Call(R.T("Boot"), "Set", b0); Pump(400);
    flip("설정모음.꺼짐방지", true); R.Call(V, "Commit"); Pump(400); Ok("꺼짐 방지 켜짐", (bool)R.Get(R.T("KeepAwake"), "On"), ""); flip("설정모음.꺼짐방지", false); R.Call(V, "Commit"); Pump(400); Ok("꺼짐 방지 꺼짐", !(bool)R.Get(R.T("KeepAwake"), "On"), "");
    Pick("Win+N 눌렀을 때", "Windows"); R.Call(V, "Commit"); Pump(300); object off = R.Get(main, "notifyKey"); Pick("Win+N 눌렀을 때", "척척"); R.Call(V, "Commit"); Pump(300); Ok("Win+N 바로 적용", off == null && R.Get(main, "notifyKey") != null, ""); 
    // 예전 설정 창은 새 화면으로
    foreach (string[] q in new[] { new[] { "MoneySettings", "4" }, new[] { "PhraseSettings", "2" }, new[] { "MacroSettings", "3" }, new[] { "CaptureSettings", "1" }, new[] { "AlarmSettings", "6" }, new[] { "GeneralSettings", "6" } }) { R.Call(shell, "ShowPage", 0); var sw = System.Diagnostics.Stopwatch.StartNew(); var stop = new System.Windows.Forms.Timer { Interval = 4000 }; bool stuck = false; stop.Tick += delegate { stuck = true; var f = R.Get(main, "settingsWindow") as Form; if (f != null) f.DialogResult = DialogResult.Cancel; }; stop.Start(); R.Call(main, q[0]); stop.Dispose(); long ms = sw.ElapsedMilliseconds; Pump(150); Ok("넘김 " + q[0], !stuck && (int)R.Get(V, "sel") == int.Parse(q[1]) && ((Control)V).Visible && R.Get(main, "settingsWindow") == null, ms + "ms"); }
    string k1 = Opened(delegate { Act("단축키 모두 보고 바꾸기"); }, 900, delegate(Form f) { Shot(f, "set_keys"); }); Ok("단축키 모음은 예전 창 그대로", k1.Length > 0, k1);
    string k2 = Opened(delegate { Act("예전 설정 창 그대로 열기"); }, 900, delegate(Form f) { ((ListBox)R.Get(f, "navigation")).SelectedIndex = 6; Pump(400); Ok("예전 창에서 묶음을 옮겨도 그대로", !f.IsDisposed && f.Visible, ""); }); Ok("예전 설정 창 그대로", k2.Length > 0, k2);
    // 열기 단추 모두
    SettingsFix.TestMenu = true; SettingsFix.TestYes = s => { log.AppendLine("  물음: " + s.Replace("\n", " ")); return false; }; string[] skip = { "단축키 모두 보고 바꾸기", "예전 설정 창 그대로 열기", "설정 폴더 열기", "척척 다시 시작", "처음 안내 다시 보기" };
    foreach (object i in Groups.SelectMany(Items).Where(x => R.Get(x, "Act") != null).ToArray()) { string l = R.Str(i, "Label"); if (skip.Contains(l)) continue; SettingsFix.LastMenu = null; int e0 = Errors(); string w = Opened((Action)R.Get(i, "Act"), 450, delegate(Form f) { if (l == "홈에 보일 기능" || l == "공휴일 목록" || l == "틀 편집") Shot(f, "set_" + l); }); bool menu = SettingsFix.LastMenu != null; string page = Shown(shell); Ok("누르기 " + l, Errors() == e0 && !w.Contains("예외") && !w.StartsWith("(") | l == "정한 시각에 시작하기" && (menu || l == "기본 배치로 되돌리기" || w.Length > 0 || page != "설정"), menu ? "메뉴 " + SettingsFix.LastMenu.Items.Count : w.Length > 0 ? w : page); if (WheelHost.Window != null) { WheelHost.Window.CancelEdit(); WheelHost.Window.TryClose(); } if (page != "설정") { R.Call(shell, "ShowPage", 9); Pump(80); } }
    string wel = Opened(delegate { Act("처음 안내 다시 보기"); }, 500, null); Ok("처음 안내", wel.Length > 0, wel);
  }
  static string Shown(object shell) { return ((Control)V).Visible ? "설정" : "다른 화면"; }
  static int Errors() { string p = Path.Combine((string)R.Get(R.T("Store"), "Dir"), "error.log"); return File.Exists(p) ? File.ReadAllText(p).Split(new[] { "설정 줄" }, StringSplitOptions.None).Length : 0; }
  static void BuildOld(object f, object g) { R.Call(main, "BuildSettingsPage", f, g, false); }
  static IEnumerable<Control> Deep(Control c) { foreach (Control x in c.Controls) { yield return x; foreach (Control y in Deep(x)) yield return y; } }
}}
