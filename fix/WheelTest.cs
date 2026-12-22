using System; using System.Collections; using System.Collections.Generic; using System.Drawing; using System.Drawing.Imaging; using System.IO; using System.Linq; using System.Reflection; using System.Text; using System.Threading; using System.Windows.Forms;
namespace CheokFix {
public static class WheelTest {
  internal static StringBuilder log; internal static int bad; internal static string dir; internal static Point cur; internal static List<string> ran = new List<string>(), typed = new List<string>(); internal static string answer;
  internal static void Ok(string n, bool ok, string extra) { if (!ok) bad++; log.AppendLine((ok ? "  OK   " : "  실패 ") + n + "  " + extra); }
  internal static void Pump(int ms) { var sw = System.Diagnostics.Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); } }
  internal static WheelWindow W { get { return WheelHost.Window; } }
  internal static void Shot(string n) { using (Bitmap b = W.Snapshot()) using (var o = new Bitmap(b.Width, b.Height)) { using (Graphics g = Graphics.FromImage(o)) { g.Clear(Color.FromArgb(150, 170, 190)); g.DrawImage(b, 0, 0, b.Width, b.Height); if (W.Box != null) using (var tb = new Bitmap(W.Box.Width, W.Box.Height)) { W.Box.DrawToBitmap(tb, new Rectangle(0, 0, tb.Width, tb.Height)); g.DrawImage(tb, W.Box.Left - W.Left, W.Box.Top - W.Top, tb.Width, tb.Height); } } o.Save(Path.Combine(dir, n + ".png"), ImageFormat.Png); } }
  internal static void To(Point p, int ms) { cur = p; Pump(ms); }
  internal static void Click(Point p) { cur = p; Pump(60); if (W == null) return; W.Down(p, MouseButtons.Left); Pump(40); if (W != null) W.Up(p, MouseButtons.Left); Pump(60); }
  internal static void Key(string k) { Point p = W.ScreenOf(k); if (p == Point.Empty) { Ok("단추 " + k, false, "없음"); return; } Click(p); }
  internal static void Open(int x, int y) { if (W != null) { W.CancelEdit(); W.TryClose(); Pump(80); } cur = new Point(x, y); WheelHost.Open(cur); Pump(900); }
  static object Step(int vk, string text, bool key, bool up) { object s = Activator.CreateInstance(R.T("MacroStep"), true); R.Set(s, "Vk", vk); R.Set(s, "IsKey", key); R.Set(s, "Up", up); if (text != null) R.Set(s, "Text", text); return s; }
  static void Mac(int i, string name, int repeat, params object[] steps) { object m = Draft.MacroItems()[i]; R.Set(m, "Name", name); R.Set(m, "Repeat", repeat); var l = (IList)R.Get(m, "Steps"); l.Clear(); foreach (object s in steps) l.Add(s); }

  public static string Load(Form main) { log = new StringBuilder(); bad = 0; KeepFix.Begin(); for (int i = 0; i < 200 && R.Main == null; i++) Pump(50); Ok("켤 때 불리는 길로 붙음", R.Main == main, ""); if (R.Main != null) { Pump(300); WheelWindow.Hooks = false; cur = new Point(500, 400); WheelWindow.TestCursor = () => cur; R.Call(main, "ToggleQuickWheel"); Pump(500); Ok("단축키 함수로 새 휠", W != null, ""); R.Call(main, "ToggleQuickWheel"); Pump(100); Ok("다시 누르면 닫힘", W == null, ""); R.Set(main, "quitting", true); R.Call(main, "CloseQuickWheel"); Pump(200); Ok("끝낼 때 다시 안 만듦", R.Get(main, "quickWheel") == null || ((Form)R.Get(main, "quickWheel")).IsDisposed, ""); } return log.ToString(); }
  public static string Run(Assembly cc, Form main, string outDir) {
    log = new StringBuilder(); dir = outDir; bad = 0;
    try { Go(cc, main); } catch (Exception e) { bad++; log.AppendLine("== 예외 " + e); }
    log.AppendLine("== 실패 " + bad); return log.ToString();
  }
  static void Go(Assembly cc, Form main) {
    WheelWindow.Hooks = false; WheelWindow.TestCursor = () => cur; WheelWindow.TestRun = ran.Add; WheelWindow.TestType = typed.Add; WheelWindow.TestAsk = (t, s) => answer;
    log.AppendLine("  이름 " + cc.GetName().Name + " · 열린 창 " + Application.OpenForms.Count); Ok("직접 붙이기", WheelHost.Install(cc, main), "");
    IntPtr z = IntPtr.Zero; Action<string> say = x => { }; object sc = R.T("SmartClipboard"), mf = R.T("MainForm");
    Action<object, string, object[]> has = (o, n, ar) => { try { R.Method(o, n, ar); Ok("함수 " + n, true, ""); } catch (Exception e) { Ok("함수 " + n, false, e.Message); } };
    has(mf, "DeliverWorkText", new object[] { z, "", true, say }); has(mf, "DeliverWorkText", new object[] { z, "", true, null }); has(mf, "PasteSentence", new object[] { "" }); has(R.T("Typer"), "ReadSelection", new object[] { say }); has(R.T("Money"), "MakeForInput", new object[] { 1L });
    foreach (string n in new[] { "TrackTarget", "RefreshForm" }) has(sc, n, new object[0]); has(sc, "PasteNow", new object[] { null }); has(sc, "Pin", new object[] { 0, null }); has(sc, "CanPin", new object[] { "" }); has(sc, "SetRecording", new object[] { true }); has(R.T("SmartClip"), "FromImage", new object[] { null });
    has(mf, "OpenMoneyInput", new object[] { z, null }); foreach (string n in new[] { "MoneySettings", "PhraseSettings", "ShowMain", "ShowMacro" }) has(mf, n, new object[0]); has(R.T("CaptureForm"), "CaptureDir", new object[0]); has(R.T("WindowTools"), "ToggleTranslucent", new object[] { z, 75, false }); has(R.T("Toast"), "Show", new object[] { "", (Action)delegate { } }); has(R.T("PhraseUse"), "Used", new object[] { 1 });
    object ph = R.Get(main, "Phrases"); var items = (string[])R.Get(ph, "Items"); string[] p = { "안녕하세요. 첨부한 자료 검토 부탁드립니다.", "항상 수고 많으십니다.", "", "말씀하신 부분 수정해서\n다시 올렸습니다.\n확인 부탁드려요.", "편하실 때 잠깐 통화 가능하실까요?" }; for (int i = 0; i < items.Length; i++) items[i] = i < p.Length ? p[i] : "";
    Mac(0, "결재 올리기", 1, Step(0, "검토했습니다", false, false), Step(13, null, true, false), Step(13, null, true, true));
    Mac(1, "화면 새로고침", 1, Step(116, null, true, false), Step(116, null, true, true)); Mac(4, "받은 메일 지우기", 20, Step(46, null, true, false), Step(46, null, true, true));
    string png = Path.Combine(dir, "sample_cap.png"); using (var b = new Bitmap(800, 500)) { using (Graphics g = Graphics.FromImage(b)) { g.Clear(Color.White); g.FillRectangle(Brushes.SeaGreen, 0, 0, 800, 60); g.FillRectangle(Brushes.Khaki, 100, 120, 400, 200); } b.Save(png); }
    R.Call(R.T("CaptureLog"), "Add", "저장+복사", new Size(800, 500), png); R.Call(R.T("CaptureLog"), "Add", "복사만", new Size(400, 300), null);

    // 척척이 원래 하던 방식으로 열기
    cur = new Point(700, 420); R.Call(main, "OpenQuickWheelAt", cur, false); Pump(900);
    Ok("척척의 여는 함수로 새 휠이 뜸", W != null && W.Visible, ""); if (W == null) return;
    var old = (Form)R.Get(main, "quickWheel"); Ok("원래 휠은 화면 밖", old.Left < -20000, old.Location.ToString()); Shot("1_wheel");
    R.Call(main, "OpenQuickWheelAt", new Point(600, 420), false); Pump(100); Ok("한 번 더 누르면 닫힘", W == null, "");
    R.Call(main, "ToggleQuickWheel"); Pump(100); Ok("단축키 함수로도 열림", W != null, "");
    Open(700, 420);
    Click(W.ScreenOf(5)); Ok("조각 누르면 실행하고 닫힘", ran.LastOrDefault() == "key:highlight" && W == null, string.Join(",", ran));
    Open(700, 420); R.Call(R.T("Store"), "SetBool", WheelWindow.KeyFind, false); Click(W.ScreenAt(530, 310)); Ok("가운데를 다른 기능으로 정하면 그 기능", ran.Last() == "key:smart_clip" && W == null, ran.Last()); R.Call(R.T("Store"), "SetBool", WheelWindow.KeyFind, true);
    // 무엇이든 찾기
    { Point mid; Action find = () => { Open(700, 420); mid = W.ScreenAt(530, 310); Click(mid); Pump(80); }; Action<string> put = s => { W.Box.Text2.Text = s; Pump(60); }; Action enter = () => { W.Box.Save(); Pump(60); };
      find(); Ok("가운데 = 찾기 칸", W != null && W.Box != null && W.FoundText.StartsWith("기능:"), W.FoundText); Shot("13_find"); string cat = W.FoundText;
      put("글자"); Shot("13_find_ocr"); Ok("기능 찾기", W.FoundText.StartsWith("기능:") && W.FoundText.Contains("글자"), W.FoundText); put("ㅋㅊ"); Ok("첫소리로 찾기", W.FoundText.Contains("캡처"), W.FoundText);
      put("통화"); Ok("문구 찾기", W.FoundText.StartsWith("문구:편하실"), W.FoundText); enter(); Ok("Enter = 맨 위 문구 넣기", typed.LastOrDefault() == p[4] && W == null, typed.LastOrDefault());
      find(); put("결재"); Ok("매크로 찾기", W.FoundText.StartsWith("매크로:결재 올리기"), W.FoundText); enter(); Ok("위험한 매크로는 한 번 더", W != null && W.Box != null && W.State().Contains("세기-1"), W.State()); Shot("13_find_risk"); enter(); Ok("두 번째에 3초 세기", W != null && W.Box == null && W.State().Contains("세기0"), W.State()); W.Key(0x1B); Pump(60);
      find(); put("없는말쀍"); Ok("없으면 비어 있음", W.FoundText == "", ""); Shot("13_find_none"); enter(); Ok("없을 때 Enter 는 아무 일 없음", W != null && W.Box != null, ""); put("캡처"); W.Box.Step(1); W.Box.Step(1); Pump(40); string third = W.FoundText.Split(new[] { " / " }, StringSplitOptions.None)[2]; int cnt = ran.Count; Shot("13_find_down"); enter(); Ok("아래로 두 번 + Enter", ran.Count == cnt + 1 && W == null, third + " -> " + ran.Last());
      find(); put("날짜"); To(W.ScreenOf("f1"), 80); cnt = ran.Count; Click(W.ScreenOf("f1")); Ok("줄 누르기", ran.Count == cnt + 1 && W == null, ran.Last()); find(); W.Wheel(new PointF(530, 300), -120); W.Wheel(new PointF(530, 300), -120); Pump(40); Shot("13_find_scroll"); W.Key(0x1B); Pump(40); Ok("Esc = 찾기만 닫힘", W != null && W.Box == null, ""); Click(W.ScreenAt(530, 310)); Click(W.ScreenAt(530, 130)); Ok("바깥을 누르면 찾기 닫힘", W != null && W.Box == null, ""); W.TryClose(); Pump(60);
      Open(2, 2); Click(W.ScreenAt(530, 310)); Pump(60); Rectangle wa0 = Screen.PrimaryScreen.WorkingArea; Ok("구석에서도 칸이 화면 안", wa0.Contains(W.Box.Bounds), W.Box.Bounds.ToString()); W.TryClose(); Pump(60); }

    // 옆 목록
    string[] kinds = { "phr", "cap", "clip", "mac", "num" };
    for (int i = 0; i < 5; i++) { Open(700, 420); To(W.ScreenOf(i), 60); bool early = W.ListKind != null; Pump(450); Ok("목록 " + kinds[i], W.ListKind == kinds[i] && !early, W.RowText()); if (i == 0 || i == 3) To(W.ScreenOf("r0"), 120); if (i == 4) { W.NumSet("in", "1,250,000원"); Pump(80); } Shot("2_" + kinds[i]); if (i == 1) { var sw = System.Diagnostics.Stopwatch.StartNew(); for (int j = 0; j < 30; j++) using (W.Snapshot()) { } log.AppendLine("  한 번 그리는 시간 " + sw.ElapsedMilliseconds / 30.0 + "ms (복사 포함)"); } }
    { var it = (string[])R.Get(R.Get(main, "Phrases"), "Items"); Open(700, 420); To(W.ScreenOf(0), 400); W.EnterEdit(); it[1] = "다른 창에서 고친 글"; To(W.ScreenOf("r0"), 100); Key("r0"); Shot("2_rowmenu"); Key("m0"); W.Box.Write("새 인사말"); Key("txok"); Ok("문구 고치기는 저장 전엔 그대로", it[0] == p[0] && W.State().Contains("바꿈1"), W.State()); W.SaveEdit(); Pump(50); Ok("저장하면 바꾼 것만 바뀜", it[0] == "새 인사말" && it[1] == "다른 창에서 고친 글", it[0] + " / " + it[1]); it[0] = p[0]; it[1] = p[1]; W.TryClose(); Pump(60); }
    // 문구를 그 줄에서 고치기 · 추가 · 지우기 · 되돌리기
    { var it = (string[])R.Get(R.Get(main, "Phrases"), "Items"); Action list = () => { Open(700, 420); To(W.ScreenOf(0), 450); }; Func<string> disk = () => File.ReadAllText(Path.Combine((string)R.Get(R.T("Store"), "Dir"), "문장.txt"));
      list(); To(W.ScreenOf("r1"), 100); Shot("11_pencil"); int typedBefore = typed.Count; Key("r1a"); Ok("연필 = 그 줄에서 고치기", W != null && W.Box != null && W.Box.Text2.Text == p[1] && !W.Editing && typed.Count == typedBefore, ""); Pump(200); Shot("11_edit");
      Rectangle bx = W.Box.Bounds; RectangleF lb0 = W.ListBounds; Point l0 = W.ScreenAt(lb0.X, lb0.Y), l1 = W.ScreenAt(lb0.Right, lb0.Bottom); Ok("글 쓰는 칸이 목록 안", bx.Left > l0.X && bx.Top > l0.Y && bx.Right < l1.X && bx.Bottom < l1.Y && bx.Height > 40, bx.ToString());
      To(new Point(100, 100), 900); Ok("고치는 동안 목록이 안 닫힘", W.ListKind == "phr" && W.Box != null, "");
      W.Box.Write("늘 고맙습니다.\n전기팀 드림"); Click(W.ScreenOf("r0")); Ok("바꾼 글이 있으면 다른 줄을 눌러도 그대로", W != null && W.Box != null && W.NoteText.Contains("저장") && typed.Count == typedBefore, ""); W.TryClose(); Pump(50); Ok("바꾼 글이 있으면 안 닫힘", W != null && W.Box != null, "");
      Key("txok"); Ok("저장하면 바로 남음", it[1] == "늘 고맙습니다.\n전기팀 드림" && disk().Contains("늘 고맙습니다.") && W.Box == null && W.State().Contains("바꿈0"), it[1]); Shot("11_saved"); Key("txundo"); Ok("되돌리기", it[1] == p[1] && !disk().Contains("늘 고맙습니다."), it[1]);
      Key("r1a"); W.Box.Write("지울 글자"); W.Key(0x1B); Pump(60); Ok("Esc = 취소하고 목록은 그대로", it[1] == p[1] && W != null && W.Box == null && W.ListKind == "phr", "");
      Key("r1a"); W.Box.Write("  "); Key("txok"); Ok("빈 글은 저장 안 함", W.Box != null && it[1] == p[1], W.NoteText); W.Box.Write(p[0] + " "); Key("txok"); Ok("똑같은 문구는 막음", W.Box != null && W.NoteText.Contains("똑같은"), W.NoteText); Key("txno"); Ok("취소 단추", W.Box == null && it[1] == p[1], "");
      Key("add"); Pump(100); Shot("11_new"); WheelWindow.TestSelection = () => ""; Key("txsel"); Ok("고른 글이 없으면 알려 줌", W.NoteText.Contains("고른 글이 없어요"), ""); WheelWindow.TestSelection = () => "수량산출서 3쪽 확인 부탁드립니다.\r\n"; Key("txsel"); Ok("고른 글로 채우기", W.Box.Text2.Text == "수량산출서 3쪽 확인 부탁드립니다.", W.Box.Text2.Text); Key("txok");
      Ok("추가는 첫 빈 자리에, 목록은 맨 위에", it[2] == "수량산출서 3쪽 확인 부탁드립니다." && W.RowText().StartsWith("수량산출서"), W.RowText()); Shot("11_added"); W.Key(0x31); Pump(60); Ok("숫자 1 = 새 문구", typed.Last() == it[2] && W == null, "");
      list(); Key("r0a"); Key("txdel"); Ok("지우기", it[2] == "" && !W.RowText().Contains("수량산출서"), W.RowText()); Key("txundo"); Ok("지운 것 되돌리기", it[2].StartsWith("수량산출서") && W.RowText().StartsWith("수량산출서"), ""); Key("r0a"); Key("txdel"); Pump(6300); Ok("되돌리기 안내는 6초 뒤 사라짐", W.NoteText == null, "");
      Key("r1a"); To(new Point(60, 60), 100); W.TryClose(); Pump(60); Ok("안 바꿨으면 그냥 닫힘", W == null && it[1] == p[1], ""); for (int i = 0; i < it.Length; i++) it[i] = "글 " + i; list(); Key("add"); W.Box.Write("넘치는 글"); Key("txok"); Ok("자리가 꽉 차면 알려 줌", W.Box != null && W.NoteText.Contains("꽉"), W.NoteText); Key("txno"); for (int i = 0; i < 9; i++) W.Wheel(new PointF(W.ListBounds.X + 50, W.ListBounds.Y + 150), -120); Pump(60); Shot("11_scrolled"); Key("r12a"); Pump(60); Shot("11_scrolled_edit"); bx = W.Box.Bounds; Ok("내려간 줄도 칸이 목록 안", bx.Top > W.ScreenAt(0, W.ListBounds.Y + 60).Y && bx.Bottom < W.ScreenAt(0, W.ListBounds.Bottom - 100).Y, bx.ToString()); Key("txno");
      for (int i = 0; i < it.Length; i++) it[i] = i < p.Length ? p[i] : ""; W.TryClose(); Pump(60); Open(700, 420); To(W.ScreenOf(0), 400); W.EnterEdit(); Key("r1a"); W.Box.Write("편집 모드에서"); Key("txok"); Ok("편집 모드에서는 [저장] 뒤에 남음", it[1] == p[1] && W.State().Contains("바꿈1"), W.State()); W.CancelEdit(); Ok("편집 취소", it[1] == p[1], ""); W.TryClose(); Pump(60); R.Call(R.T("Store"), "Set", "퀵휠.목록.phr.순서", ""); }
    // 가운데: 매크로가 도는 동안은 멈추기
    { object eng = R.Get(main, "macro"); Open(700, 420); To(W.ScreenOf(1), 80); Shot("12_hub_hover"); try { R.Set(eng, "Playing", true); Pump(80); To(W.ScreenAt(530, 310), 80); Shot("12_hub_stop"); Click(W.ScreenAt(530, 310)); Ok("도는 중 가운데 = 멈추기", ran.Last() == "key:macro_stop" && W == null, ran.Last()); } catch (Exception e) { Ok("도는 중 흉내", false, e.Message); } finally { try { R.Set(eng, "Playing", false); } catch { } } Open(700, 420); Key("edit"); Ok("이름 줄 연필 = 편집", W.Editing, ""); W.CancelEdit(); W.TryClose(); Pump(60); }
    // 닫힘·빛길
    Open(700, 420); To(W.ScreenOf(1), 400); To(new Point(200, 700), 150); Ok("벗어나도 0.4초는 남음", W.ListKind == "cap", ""); Shot("3_fade"); Pump(500); Ok("그 뒤 닫힘", W.ListKind == null, "");
    To(W.ScreenOf(1), 400); RectangleF lb = W.ListBounds; To(W.ScreenAt(lb.X - 6, lb.Y + 40), 700); Ok("빛길 위에서는 안 닫힘", W.ListKind == "cap" && W.Safe, "");
    // 문구·숫자
    Open(700, 420); To(W.ScreenOf(0), 400); Key("r1"); Ok("문구 넣고 닫힘", typed.LastOrDefault() == p[1] && W == null, typed.LastOrDefault());
    Open(700, 420); To(W.ScreenOf(0), 400); Ok("숫자키는 목록이 열렸을 때만", W.WantsKey(0x33, false, false) && !W.WantsKey(0x33, true, false), ""); W.Key(0x33); Pump(60); Ok("숫자 3 = 세 번째 문구", typed.Last() == p[3] && W == null, "");
    Open(700, 420); To(W.ScreenOf(4), 400); W.NumSet("in", "-1250.5"); Ok("음수·소수는 한글만", W.RowText().StartsWith("마이너스 ") && W.RowText().Contains("음수는"), W.RowText()); W.NumSet("in", "1234567890123456789"); Ok("19자리는 너무 커요", W.RowText().Contains("너무 커요"), ""); W.NumSet("in", "1,250,000"); Key("r2"); Ok("금액 넣기", typed.Last().StartsWith("금 ") && typed.Last().Contains("백이십오만"), typed.Last());
    // 매크로 확인·3초
    Open(700, 420); To(W.ScreenOf(3), 400); Key("r0"); Ok("위험한 매크로는 확인", W != null && W.RowText().Contains("한 번 더"), W.State()); Shot("4_confirm"); int before = ran.Count; Key("r0"); Pump(600); Ok("3초 세는 중", W != null && W.State().Contains("세기0") && ran.Count == before, W.State()); Shot("4_count"); W.Key(0x1B); Pump(3200); Ok("Esc 로 취소", ran.Count == before && W == null, "");
    Open(700, 420); To(W.ScreenOf(3), 400); Key("r1"); Pump(3300); Ok("안전한 매크로는 3초 뒤 실행", ran.Last() == "macro:1" && W == null, ran.Last());
    // 꾹 누르기
    Open(700, 420); Point a = W.ScreenOf(6); To(a, 60); W.Down(a, MouseButtons.Left); Pump(250); Shot("5_hold"); Ok("0.25초엔 편집 아님", !W.Editing, ""); Pump(300); Ok("0.4초 꾹 = 편집", W.Editing, W.State()); W.Up(a, MouseButtons.Left); Pump(80); Ok("떼면 고르기 창", W.State().Contains("고르기6"), W.State()); Shot("5_pick"); string was = W.Cells[6]; Key("p9"); Ok("고르면 바뀜", W.Cells[6] != was && W.State().Contains("바꿈1"), W.Cells[6]); Shot("5_edit"); W.Undo(); Ok("되돌리기", W.Cells[6] == was, "");
    a = W.ScreenOf(0); To(a, 60); W.Down(a, MouseButtons.Left); To(W.ScreenOf(2), 120); Shot("6_drag"); string c0 = W.Cells[0], c2 = W.Cells[2]; W.Up(cur, MouseButtons.Left); Pump(60); Ok("끌어서 자리 바꾸기", W.Cells[0] == c2 && W.Cells[2] == c0, "");
    W.Key(0x1B); Pump(60); Ok("저장 안 한 채 Esc = 묻기", W != null && W.State().Contains("묻기1"), ""); Shot("6_ask"); Key("a3"); Ok("저장하고 닫힘", W == null, "");
    Open(700, 420); Ok("다시 열어도 바뀐 자리", W.Cells[0] == c2 && W.Cells[2] == c0, ""); Ok("척척 즐겨찾기에도 반영", ((IEnumerable<string>)R.Call(R.T("QuickWheel"), "LoadIds")).First() == c2, "");
    // 쪽
    W.Wheel(new PointF(530, 200), -120); Pump(700); Shot("7_page2"); W.Wheel(new PointF(530, 200), -120); Pump(700); Ok("마우스 휠로 3쪽", W.State().StartsWith("쪽3"), ""); Shot("7_page3"); answer = "내 일감"; Key("name"); Ok("쪽 이름", W.PageName(2) == "내 일감" && R.Setting("퀵휠.쪽이름", "").Contains("3="), R.Setting("퀵휠.쪽이름", ""));
    Click(W.ScreenOf(5)); Ok("빈 칸 누르면 고르기", W.State().Contains("고르기5"), ""); W.Key(0x1B);
    // 구석
    foreach (Point q in new[] { new Point(2, 2), new Point(Screen.PrimaryScreen.WorkingArea.Right - 3, Screen.PrimaryScreen.WorkingArea.Bottom - 3) }) { Open(q.X, q.Y); To(W.ScreenOf(1), 450); Rectangle wa = Screen.PrimaryScreen.WorkingArea; RectangleF l = W.ListBounds; Point t1 = W.ScreenAt(l.X, l.Y), t2 = W.ScreenAt(l.Right, l.Bottom); Ok("구석에서도 목록이 화면 안", W.ListKind == "cap" && wa.Contains(t1) && wa.Contains(t2), t1 + " " + t2); Shot(q.X < 9 ? "8_corner1" : "8_corner2"); }
    // 클립보드 기록 켠 모습(가짜 글) · 어두운 화면
    object board = R.Get(main, "smartClipboard"); if (board != null) { string rk = "클립보드.기록"; var h = (IList)R.Get(board, "History"); foreach (string s in new[] { "2026-12-22 현장 점검 결과 이상 없음", "https://www.law.go.kr/법령", "첫 줄\n둘째 줄" }) h.Add(Activator.CreateInstance(R.T("SmartClip"), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new object[] { s, null, null }, null)); R.Call(R.T("Store"), "SetBool", rk, true); try { R.Set(R.T("Theme"), "Dark", true); } catch (Exception e) { log.AppendLine("  어둡게 못 바꿈 " + e.Message); } Open(700, 420); To(W.ScreenOf(W.Cells.ToList().IndexOf("key:smart_clip")), 450); Shot("9_dark_clip"); Ok("클립보드 기록 줄", W.RowText().Contains("현장 점검"), W.RowText()); R.Call(R.T("Store"), "SetBool", rk, false); }
    // 진짜 훅 걸고 풀기
    WheelWindow.Hooks = true; Open(700, 420); W.TryClose(); Pump(80); Ok("훅 걸고 닫기", W == null, "");
    R.Call(main, "CloseQuickWheel"); Pump(200); Ok("원래 휠을 닫아도 다시 준비됨", R.Get(main, "quickWheel") != null && !((Form)R.Get(main, "quickWheel")).IsDisposed, "");
    WheelHost.Open(cur); Pump(100); Ok("그 뒤에도 열림", W != null, "");
  }
}}