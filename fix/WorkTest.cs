using System; using System.Collections; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Reflection; using System.Text; using System.Windows.Forms;
namespace CheokFix {
public static class WorkTest {
  const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
  static void Ok(string n, bool ok, string x) { WheelTest.Ok(n, ok, x); File.AppendAllText(Path.Combine(dir, "work_trace.txt"), (ok ? "OK " : "실패 ") + n + "  " + x + "\r\n"); }
  static void Pump(int ms) { WheelTest.Pump(ms); }
  static string dir;
  static void Shot(Control c, string n) { using (var b = new Bitmap(c.Width, c.Height)) { c.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(dir, n + ".png")); } }
  static object Item(int i) { return Draft.MacroItems()[i]; }
  static IList Steps(object m) { return (IList)R.Get(m, "Steps"); }
  static object Step(string text) { object s = Activator.CreateInstance(R.T("MacroStep"), true); R.Set(s, "Text", text); return s; }
  static object Wait(int ms) { object s = Activator.CreateInstance(R.T("MacroStep"), true); R.Set(s, "Act", "wait"); R.Set(s, "Wait", ms); return s; }
  static object Key(int vk, bool up) { object s = Activator.CreateInstance(R.T("MacroStep"), true); R.Set(s, "IsKey", true); R.Set(s, "Vk", vk); R.Set(s, "Up", up); return s; }
  static void Fill(int slot, string name, string mode, int repeat, params object[] steps) { object m = Item(slot); Steps(m).Clear(); foreach (object q in steps) Steps(m).Add(q); R.Set(m, "Name", name); R.Set(m, "Mode", Enum.Parse(R.T("MacroRepeatMode"), mode)); R.Set(m, "Repeat", repeat); R.Set(m, "Gap", 100); }
  static string Texts(object m) { return string.Join(",", Steps(m).Cast<object>().Select(s => R.Get(s, "Text") as string ?? R.Str(s, "Act") + R.Get(s, "Wait")).ToArray()); }
  public static string Go(Assembly cc, Form main, string outDir) {
    WheelTest.log = new StringBuilder(); WheelTest.dir = dir = outDir; WheelTest.bad = 0;
    try { All1(cc, main); } catch (Exception e) { WheelTest.bad++; WheelTest.log.AppendLine("== 예외 " + e); }
    WheelTest.log.AppendLine("== 실패 " + WheelTest.bad); return WheelTest.log.ToString();
  }
  static void All1(Assembly cc, Form main) {
    WheelWindow.Hooks = false; WheelWindow.TestCursor = () => WheelTest.cur; WheelWindow.TestRun = WheelTest.ran.Add; WheelWindow.TestType = WheelTest.typed.Add; WheelWindow.TestAsk = (t, q) => WheelTest.answer;
    Ok("휠 붙이기", WheelHost.Install(cc, main), ""); LookFix.Install(cc);
    // ① 빈 이름
    Fill(3, "", "Once", 1, Step("가")); Ok("붙이기", WorkFix.Install(cc, main), ""); Ok("켤 때 빈 이름 채움", R.Str(Item(3), "Name") == "매크로 4", R.Str(Item(3), "Name"));
    R.Set(main, "editingMacro", true); Pump(400); Fill(4, " ", "Once", 1, Step("나")); Pump(300); Ok("편집 중에는 그대로", R.Str(Item(4), "Name") == " ", ""); R.Set(main, "editingMacro", false); Pump(400); Ok("편집이 끝나면 이름", R.Str(Item(4), "Name") == "매크로 5", R.Str(Item(4), "Name"));
    // 화면 폭
    var tabs = (TabControl)R.Get(main, "tabs"); R.Call(main, "DashShowTab", 4); R.Call(main, "PopulatePage", tabs.TabPages[4]); Pump(400);
    foreach (Size z in new[] { new Size(1200, 800), new Size(1000, 700), new Size(760, 520) }) {
      main.Size = z; Pump(500); var list = (ListView)R.Get(main, "macroList"); Panel right = list.Parent.Controls.OfType<Panel>().First(p => p.Dock == DockStyle.Fill); var form = right.Controls.OfType<TableLayoutPanel>().First(); var steps = right.Controls.OfType<ListBox>().First();
      int over = form.Controls.OfType<FlowLayoutPanel>().Max(f => f.Controls.Cast<Control>().Max(c => c.Right) - f.ClientSize.Width);
      Ok("화면 " + z.Width, over <= 0 && steps.Height >= 58, "넘침 " + over + " 목록높이 " + steps.Height + " 왼쪽 " + list.Width + " 가로밀기 " + right.HorizontalScroll.Visible); Shot(main, "41_mac_" + z.Width); }
    // ② 녹화 뒤 이름
    object engine = R.Get(main, "macro"); Type act = engine.GetType().GetField("onRecorded", All).FieldType; bool[] got = { false };
    string offered = null; WorkFix.TestName = (n, w) => { offered = n + "|" + w; return "견적서 보내기"; };
    recorded = delegate(object st) { object m = Item(5); R.Set(m, "Steps", st); if (R.Str(m, "Name").Trim().Length == 0) R.Set(m, "Name", "매크로 6"); };
    Action<string> record = delegate(string text) { R.Set(engine, "onRecorded", SettingsFix.Wrap(act, typeof(WorkTest).GetMethod("Got", All))); R.Set(engine, "Recording", true); Pump(400); object l = Activator.CreateInstance(act.GetGenericArguments()[0]); if (text != null) ((IList)l).Add(Step(text)); ((Delegate)R.Get(engine, "onRecorded")).DynamicInvoke(l); R.Set(engine, "Recording", false); Pump(500); };
    record("다"); Ok("녹화 뒤 묻기", offered == "매크로 6|True", offered); Ok("이름 저장", R.Str(Item(5), "Name") == "견적서 보내기", ""); Draft d = Draft.Load(); Ok("휠에 올림", d.Cells.Contains("macro:5"), string.Join("|", d.Cells));
    WheelTest.Open(700, 420); Ok("휠이 열림", WheelTest.W != null, ""); if (WheelTest.W != null) { WheelTest.Shot("42_wheel"); WheelTest.W.Close(); Pump(100); }
    offered = null; record("라"); Ok("이름도 있고 휠에도 있으면 안 물음", offered == null, offered ?? "");
    WorkFix.TestName = null; WorkFix.TestDialog = f => { Shot(f, "43_name"); ((Button)f.AcceptButton).PerformClick(); }; Fill(6, "매크로 7", "Once", 1, Step("마")); WorkFix.AskName(6); Pump(100); Ok("진짜 창으로 저장", Draft.Load().Cells.Contains("macro:6"), "");
    WorkFix.TestDialog = f => ((Button)f.CancelButton).PerformClick(); Fill(7, "매크로 8", "Once", 1, Step("바")); WorkFix.AskName(7); Ok("그냥 두기", !Draft.Load().Cells.Contains("macro:7") && R.Str(Item(7), "Name") == "매크로 8", "");
    // ③ 진짜 재생기로 멈추고 이어서 (기다리기 동작만 써서 아무 키도 안 나가요)
    R.Call(R.T("Store"), "Set", "매크로사람우선", "0"); R.Call(R.T("Store"), "Set", "무한반복안내본", "1");
    Fill(0, "점검", "Count", 3, Wait(60), Wait(60), Wait(4000), Wait(70)); object m0 = Item(0);
    Action<object, string> play = delegate(object m, string n) { R.Call(engine, "Play", m, n, main, null, null, IntPtr.Zero, null); };
    play(m0, "점검"); Pump(1500); Ok("도는 중", (bool)R.Get(engine, "Playing"), "" + R.Get(engine, "lastStepNo")); R.Call(engine, "Stop"); Pump(700);
    WorkFix.Stop s = WorkFix.Left; Ok("세 번째에서 멈춤", s != null && s.Step == 2 && s.Round == 0 && s.Rounds == 3 && s.Total == 4, s == null ? "없음" : s.Step + "/" + s.Round + "/" + s.Rounds);
    Ok("알림판", WorkFix.Panel2 != null, ""); if (WorkFix.Panel2 != null) { Shot(WorkFix.Panel2, "44_stop"); WorkFix.Panel2.Press(2); Ok("다음 동작으로", WorkFix.Panel2.At == 3, ""); WorkFix.Panel2.Press(0); WorkFix.Panel2.Press(0); Ok("앞 동작으로", WorkFix.Panel2.At == 1, ""); }
    WheelTest.Open(700, 420); int cell = Array.IndexOf(WheelTest.W.Cells, "key:macro_pick"); WheelTest.To(WheelTest.W.ScreenOf(cell), 520); Ok("휠 매크로 목록에 이어서", WheelTest.W.RowText().Contains("이어서"), WheelTest.W.RowText()); WheelTest.Shot("45_wheel_continue"); WheelTest.W.Close(); Pump(100);
    int[] map; object rest = WorkFix.Rest(m0, s, 2, out map); Ok("남은 동작", Steps(rest).Count == 2 + 2 * 5 && map[2] == -1 && map[3] == 0 && R.Get(rest, "Mode").ToString() == "Once", string.Join(",", map.Select(x => x.ToString()).ToArray())); Ok("원래 매크로는 그대로", Steps(m0).Count == 4 && (int)R.Get(m0, "Repeat") == 3, "");
    WorkFix.Continue(3); Pump(1200); Ok("이어서 도는 중", (bool)R.Get(engine, "Playing"), "" + R.Get(engine, "lastStepNo")); R.Call(engine, "Stop"); Pump(700); s = WorkFix.Left; Ok("이어서 하다 또 멈춤", s != null && s.Step == 2 && s.Round == 1, s == null ? "없음" : s.Step + "/" + s.Round);
    foreach (object w in Steps(m0)) R.Set(w, "Wait", 30); WorkFix.Continue(2); Ok("바뀐 매크로는 안 이어감", !(bool)R.Get(engine, "Playing") && WorkFix.Left == null, "");
    play(m0, "점검"); Pump(2500); Ok("끝까지 돌면 안 물음", !(bool)R.Get(engine, "Playing") && WorkFix.Left == null && WorkFix.Panel2 == null, "");
    Fill(1, "계속", "Toggle", 1, Wait(50), Wait(3000), Wait(50)); play(Item(1), "계속"); Pump(1000); R.Call(engine, "Stop"); Pump(600); s = WorkFix.Left; Ok("멈출 때까지 방식", s != null && s.Step == 1 && s.Rounds == 0, ""); rest = WorkFix.Rest(Item(1), s, 1, out map); Ok("돌려 놓기", string.Join(",", map.Select(x => x.ToString()).ToArray()) == "1,2,-1,0" && R.Get(rest, "Mode").ToString() == "Toggle" && (int)R.Get(rest, "Gap") == 0, "");
    object[] keys = { Step("a"), Key(16, false), Key(65, false), Key(65, true), Key(16, true), Step("b") }; Ok("누른 키부터 다시", WorkFix.Safe(keys, 3) == 1 && WorkFix.Safe(keys, 5) == 5 && WorkFix.Safe(keys, 2) == 1, WorkFix.Safe(keys, 3) + "");
    WorkFix.Again(); Pump(600); Ok("처음부터", (bool)R.Get(engine, "Playing"), ""); R.Call(engine, "Stop"); Pump(500);
    // ④ 캡처 이름
    string cap = (string)R.Call(R.T("CaptureForm"), "CaptureDir"); Directory.CreateDirectory(cap); WorkFix.TestTitle = p => "견적서: 가산/현장 *최종*.xlsx - Excel.";
    string file; using (var b = new Bitmap(40, 30)) file = (string)R.Call(R.T("CaptureForm"), "SaveFile", b, ""); Ok("척척 이름", file != null, file); R.Call(R.T("CaptureLog"), "Add", "저장 + 복사", new Size(40, 30), file); R.Call(R.T("Toast"), "Saved", "복사하고 저장했어요.", file, null, null); Pump(200);
    string want = file.Replace(".png", "_견적서 가산 현장 최종 .xlsx - Excel.png"); string now = R.Str(((IEnumerable)R.Get(R.T("CaptureLog"), "Items")).Cast<object>().First(), "File"); Ok("창 이름 붙음", File.Exists(now) && !File.Exists(file) && Path.GetFileName(now).StartsWith(Path.GetFileNameWithoutExtension(file) + "_견적서"), now);
    object toast = R.Get(R.T("Toast"), "Current"); Ok("알림의 파일도 새 이름", toast != null && (string)R.Get(toast, "savedFile") == now, "");
    R.Call(R.T("Store"), "Set", WorkFix.TitleKey, "0"); using (var b = new Bitmap(40, 30)) file = (string)R.Call(R.T("CaptureForm"), "SaveFile", b, "_9"); R.Call(R.T("CaptureLog"), "Add", "저장 + 복사", new Size(40, 30), file); Pump(200); Ok("끄면 그대로", File.Exists(file), "");
    Ok("긴 이름·빈 이름", WorkFix.Clean(new string('가', 90)).Length == 40 && WorkFix.Clean(" ..?? ") == "" && WorkFix.Rename(file, "") == file, ""); Ok("다른 파일은 안 건드림", WorkFix.Rename(Path.Combine(cap, "사진.png"), "가") == Path.Combine(cap, "사진.png"), "");
    ReadTest(main);
    // ⑤ 단축키
    var failed = (ICollection<string>)R.Get(main, "hotkeyFailed"); Ok("안 겹치면 그대로", WorkFix.FreeKey("highlight", "형광펜", new[] { "Ctrl+Alt+Shift+H" }, k => true) == null, ""); failed.Add("highlight");
    string moved = WorkFix.FreeKey("highlight", "형광펜", new[] { "Ctrl+Alt+S", "Ctrl+Alt+Shift+H" }, k => k != "Ctrl+Alt+H"); Ok("빈 키로 옮김(척척이 쓰는 키는 건너뜀)", moved == "Ctrl+Alt+Shift+H" && R.Setting("단축키.highlight", "") == moved, moved ?? "없음");
    failed.Add("highlight"); Ok("직접 정한 키는 그대로", WorkFix.FreeKey("highlight", "형광펜", new[] { "Ctrl+Alt+I" }, k => k != moved) == null, "");
  }
  static void ReadTest(Form main) {
    Ok("글자 뽑기 붙이기", ReadFix.Install(main), ""); string[] want = { "처음 시작할 때 서류를 먼저 정리해 주세요", "품목별 수량과 단가를 비교했습니다", "휴대폰 번호 010-1234-5678로 문자 주세요" };
    Func<bool, Bitmap> draw = delegate(bool art) { var b = new Bitmap(420, 160); using (Graphics g = Graphics.FromImage(b)) using (var f = new Font("맑은 고딕", 9)) { g.Clear(Color.White); g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit; for (int i = 0; i < 3; i++) TextRenderer.DrawText(g, want[i], f, new Point(50, 30 + i * 26), Color.Black, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix); if (art) { g.FillRectangle(Brushes.SteelBlue, 60, 118, 90, 22); g.DrawLine(Pens.Gray, 10, 20, 400, 20); } } return b; };
    string text = null, error = null; Rectangle where = Rectangle.Empty; ReadFix.TestArea = (a, s, e) => { where = a; text = s ?? ""; error = e; };
    Type form = R.T("CaptureForm"), mode = R.T("CapMode");
    foreach (bool art in new[] { false, true }) {
      text = null; var f = (Form)Activator.CreateInstance(form, All, null, new object[] { Enum.Parse(mode, "Ocr"), draw(art) }, null); f.Show(); Pump(200);
      Ok("고르기 전에는 안 건드림", !ReadFix.Arm(f) && R.Get(form, "PickOnce") == null, ""); R.Set(f, "selRect", new Rectangle(40, 14, 360, 136)); Ok("고른 뒤 받을 준비", ReadFix.Arm(f), ""); R.Call(f, "Finish", new Rectangle(40, 14, 360, 136));
      for (int i = 0; i < 100 && text == null; i++) Pump(100); string flat = (text ?? "없음").Replace("\r", ""); Ok(art ? "그림이 섞여도 세 줄은 맞음" : "세 줄 모두 맞음", art ? want.All(w => flat.Contains(w)) : flat.Trim() == string.Join("\n", want), flat.Replace("\n", " / ") + "  " + ReadFix.State() + " " + error); Ok("끝나면 창 닫힘", f.IsDisposed && !(bool)R.Get(R.T("OcrTools"), "busy") && R.Get(form, "PickOnce") == null, where.ToString()); }
    var k = (Form)Activator.CreateInstance(form, All, null, new object[] { Enum.Parse(mode, "Ocr"), draw(false) }, null); k.Show(); Pump(100); R.Set(k, "selRect", new Rectangle(40, 14, 360, 136)); ReadFix.Arm(k); Pump(200); Ok("안 고르고 두면 원래대로", R.Get(form, "PickOnce") == null && !(bool)R.Get(k, "pickMine"), ""); k.Close();
    k = (Form)Activator.CreateInstance(form, All, null, new object[] { Enum.Parse(mode, "SaveCopy"), draw(false) }, null); k.Show(); R.Set(k, "selRect", new Rectangle(40, 14, 360, 136)); Ok("다른 캡처는 안 건드림", !ReadFix.Arm(k), ""); k.Close();
    using (var b = new Bitmap(200, 60)) { using (Graphics g = Graphics.FromImage(b)) g.Clear(Color.White); Ok("빈 그림은 그대로", ReadFix.Refine(b, "가나다라") == "가나다라", ""); }
  }
  static Action<object> recorded;
  static void Got(object steps) { recorded(steps); }
}}
