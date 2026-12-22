using System; using System.Collections; using System.Collections.Generic; using System.Drawing; using System.IO; using System.Linq; using System.Reflection; using System.Text; using System.Windows.Forms;
namespace CheokFix {
public static class SideTest {
  static WheelWindow W { get { return WheelTest.W; } }
  static void Ok(string n, bool ok, string x) { WheelTest.Ok(n, ok, x); }
  static void Pump(int ms) { WheelTest.Pump(ms); }
  static void Shot(string n) { WheelTest.Shot(n); }
  static void To(Point p, int ms) { WheelTest.To(p, ms); }
  static void Key(string k) { WheelTest.Key(k); }
  static string Last { get { return WheelTest.typed.LastOrDefault(); } }
  static void Side(string id) { WheelTest.Open(700, 420); int i = Array.IndexOf(W.Cells, id); To(W.ScreenOf(i), 520); }
  static void Drag(string from, string to, float dy) { Drag(from, to, dy, true); }
  static void Drag(string from, string to, float dy, bool drop) {
    Point a = W.ScreenOf(from), b = W.ScreenOf(to); if (a == Point.Empty || b == Point.Empty) { Ok("끌 자리 " + from + "→" + to, false, "없음"); return; }
    To(a, 60); W.Down(a, MouseButtons.Left); Pump(480); b = new Point(b.X, b.Y + (int)dy); for (int i = 1; i <= 12; i++) To(new Point(a.X + (b.X - a.X) * i / 12, a.Y + (b.Y - a.Y) * i / 12), 30); if (drop) { W.Up(b, MouseButtons.Left); Pump(80); } }
  static string Set(string k) { return R.Setting(k, ""); }
  public static string Run(Assembly cc, Form main, string outDir) {
    WheelTest.log = new StringBuilder(); WheelTest.dir = outDir; WheelTest.bad = 0;
    try { Go(cc, main); } catch (Exception e) { WheelTest.bad++; WheelTest.log.AppendLine("== 예외 " + e); }
    WheelTest.log.AppendLine("== 실패 " + WheelTest.bad); return WheelTest.log.ToString();
  }
  static void Go(Assembly cc, Form main) {
    WheelWindow.Hooks = false; WheelWindow.TestCursor = () => WheelTest.cur; WheelWindow.TestRun = WheelTest.ran.Add; WheelWindow.TestType = WheelTest.typed.Add; WheelWindow.TestAsk = (t, s) => WheelTest.answer;
    Ok("붙이기", WheelHost.Install(cc, main), "");
    DateTime T = new DateTime(2026, 12, 22); WheelWindow.TestToday = T;
    // 날짜 셈
    Func<int, string> one = i => Days.Of(i, T).ToString("yyyyMMdd"); Func<int, string> sp = i => Days.SpanOf(i, T)[0].ToString("yyyyMMdd") + "-" + Days.SpanOf(i, T)[1].ToString("yyyyMMdd");
    string got = string.Join(" ", Enumerable.Range(0, 16).Select(one).ToArray()); Ok("자주 쓰는 날 16개", got == "20261222 20261223 20261221 20261224 20261221 20261225 20261228 20270101 20261201 20261231 20261130 20270131 20251222 20271222 20261231 20270101", got);
    got = string.Join(" ", Enumerable.Range(0, 12).Select(sp).ToArray()); Ok("기간 12개", got == "20261221-20261225 20261214-20261218 20261228-20270101 20261222-20261228 20261201-20261231 20261101-20261130 20270101-20270131 20261222-20270120 20260101-20261231 20250101-20251231 20270101-20271231 20261201-20261222", got);
    Ok("일요일의 이번 주", Days.Of(4, new DateTime(2026, 12, 27)) == new DateTime(2026, 12, 21) && Days.Of(12, new DateTime(2028, 2, 29)) == new DateTime(2027, 2, 28), "");
    // 달력
    Side("key:date"); Ok("날짜 칸 열림", W.ListKind == "date", W.State()); Shot("20_date"); To(W.ScreenOf("d220261225"), 100); Shot("20_date_hover"); Ok("올리면 설명", W.OverText != null && W.OverText.Contains("3일 뒤") && W.OverText.Contains("공휴일"), W.OverText);
    Key("d220261225"); Ok("날짜 누르면 입력", Last == "2026. 12. 25." && W == null, Last);
    Side("key:date"); Key("dmn"); Key("dyn"); Key("d220280131"); Ok("달·해 넘기기", Last == "2028. 1. 31.", Last);
    Side("key:date"); W.Wheel(new PointF(W.ListBounds.X + 60, W.ListBounds.Y + 100), 120); Pump(50); Key("d220261130"); Ok("휠로 달 넘기기", Last == "2026. 11. 30.", Last);
    Side("key:date"); Key("q12"); Ok("작년 오늘", Last == "2025. 12. 22.", Last); Side("key:date"); Ok("숫자키는 안 가로챔", !W.WantsKey(0x31, false, false), "");
    Key("sspan"); Pump(60); Shot("20_span"); Key("d220261224"); Ok("시작 고르면 안 닫힘", W != null && W.OverText.Contains("부터"), ""); To(W.ScreenOf("d220261231"), 100); Shot("20_span_pick"); Ok("기간 설명", W.OverText.Contains("8일 동안"), W.OverText); Key("d220261231"); Ok("언제 ~ 언제", Last == "2026. 12. 24. ~ 2026. 12. 31." && W == null, Last);
    Side("key:date"); Key("sspan"); Key("d220261231"); Key("dmb"); Key("d220261110"); Ok("거꾸로 골라도 앞뒤 맞춤, 달을 넘겨도 시작 유지", Last == "2026. 11. 10. ~ 2026. 12. 31.", Last);
    Side("key:date"); Key("sspan"); Key("q9"); Ok("작년 한 해", Last == "2025. 1. 1. ~ 2025. 12. 31.", Last);
    foreach (var v in new[] { "q14=2026. 12. 31.", "q15=2027. 1. 1.", "q16=2026. 1. 1.", "q17=2025. 1. 1.", "q18=2025. 12. 31.", "q19=2027. 12. 31." }) { Side("key:date"); if (v[1] == '1' && v[2] == '6') Shot("20_year"); Key(v.Split('=')[0]); Ok("해 초·말 " + v, Last == v.Split('=')[1], Last); }
    foreach (var v in new[] { "q12=2026. 1. 1. ~ 2026. 12. 22.", "q13=2025. 1. 1. ~ 2026. 12. 22.", "q14=2026. 12. 22. ~ 2026. 12. 31.", "q15=2026. 12. 22. ~ 2026. 12. 31." }) { Side("key:date"); Key("sspan"); if (v[2] == '2') Shot("20_year_span"); Key(v.Split('=')[0]); Ok("기간 " + v, Last == v.Split('=')[1], Last); }
    Side("key:date"); Ok("다음에 열면 하루부터", W.ScreenOf("q15") != Point.Empty, ""); Key("f1"); Pump(50); Shot("20_shape"); Key("m2"); Pump(50); Ok("모양 바꾸기", Set("날짜모양") == "yyyy년 M월 d일" && W.NoteText.Contains("2026년 12월 22일"), Set("날짜모양")); Shot("20_shape_done"); Key("txundo"); Ok("모양 되돌리기", Set("날짜모양") == "yyyy. M. d.", Set("날짜모양"));
    Drag("q12", "q0", 0, false); Shot("20_drag"); W.Up(WheelTest.cur, MouseButtons.Left); Pump(60); Ok("자주 쓰는 날 순서", Set("퀵휠.목록.date.순서").StartsWith("12,0,1"), Set("퀵휠.목록.date.순서")); Shot("20_order"); Key("txundo"); Ok("순서 되돌리기", Set("퀵휠.목록.date.순서") == "", Set("퀵휠.목록.date.순서"));
    Drag("q13", "q0", 0); W.TryClose(); Pump(60); Side("key:date"); Point p13 = W.ScreenOf("q13"), p0 = W.ScreenOf("q0"); Ok("다시 열어도 순서 유지", p13.X < p0.X && p13.Y == p0.Y, ""); W.TryClose(); Pump(60);
    WheelTest.Open(700, 420); WheelTest.Click(W.ScreenOf(Array.IndexOf(W.Cells, "key:date"))); Ok("조각을 바로 누르면 예전처럼", WheelTest.ran.Last() == "key:date" && W == null, WheelTest.ran.Last());
    // 형광펜
    Side("key:highlight"); Ok("형광펜 칸 열림", W.ListKind == "hl", W.State()); Shot("21_hl"); Key("c2"); Ok("색 바로 저장", Set("형광펜색") == "2", Set("형광펜색"));
    { Point a = W.ScreenOf("hw"); W.Down(a, MouseButtons.Left); Pump(40); To(new Point(a.X + 200, a.Y + 60), 60); Ok("끄는 동안 안 닫힘", W.ListKind == "hl", ""); Shot("21_hl_drag"); W.Up(WheelTest.cur, MouseButtons.Left); Pump(60); Ok("굵기 끝까지 60", Set("형광펜굵기") == "60", Set("형광펜굵기")); }
    To(W.ScreenOf("ho"), 80); { RectangleF l = W.ListBounds; W.Wheel(new PointF(l.X + 100, l.Y + 100), 120); Pump(40); } Ok("휠로 진하기", int.Parse(Set("형광펜진하기")) == 46, Set("형광펜진하기")); Key("hs0"); Pump(40); Shot("21_hl_thin"); Ok("바로 고르기", Set("형광펜굵기") == "8" && Set("형광펜진하기") == "60", "");
    Drag("c4", "c0", 0); Ok("색 순서", Set("퀵휠.목록.hl.순서") == "4,0,1,2,3" && Set("형광펜색") == "2", Set("퀵휠.목록.hl.순서")); Key("hgo"); Ok("이대로 켜기", WheelTest.ran.Last() == "key:highlight" && W == null, "");
    { var hf = (Form)Activator.CreateInstance(R.T("HighlightForm"), true); Ok("진짜 형광펜이 이 값으로", (int)R.Get(hf, "width") == 8 && (int)R.Get(hf, "colorIdx") == 2, ""); hf.Dispose(); }
    // 메모
    string md = Path.Combine((string)R.Get(R.T("Store"), "Dir"), "메모"); Directory.CreateDirectory(md); Func<string, string> F = d => Path.Combine(md, d + ".txt"); Func<string, string> Rd = d => File.Exists(F(d)) ? string.Join("|", File.ReadAllLines(F(d))) : "";
    Side("key:quick_memo"); Ok("빈 메모", W.ListKind == "memo" && W.RowText().Contains("오늘 적은 메모가 없어요"), W.RowText()); Shot("22_memo_empty"); W.TryClose(); Pump(60);
    File.WriteAllLines(F("2026-12-18"), new[] { "출입증 갱신 1월 5일까지", "✓ 끝난 일" }); File.WriteAllLines(F("2026-12-21"), new[] { "월말 기성 서류 챙기기", "", "배전함 견적 다시 받기" });
    Side("key:quick_memo"); Ok("어제 남은 것", W.RowText().Contains("[어제 남은 것 2개]") && !W.RowText().Contains("출입증"), W.RowText()); Key("madd"); W.Box.Write("김 과장님께 분전반 도면 다시 보내기"); Shot("22_memo_new"); W.Box.Save(); Pump(80); Ok("적기", Rd("2026-12-22") == "김 과장님께 분전반 도면 다시 보내기" && W.Box == null, Rd("2026-12-22"));
    WheelWindow.TestSelection = () => "가산 현장 케이블\r\n120m 추가\r\n"; Key("msel"); Ok("고른 글 담기", Rd("2026-12-22").EndsWith("|가산 현장 케이블 / 120m 추가"), Rd("2026-12-22")); Key("txundo"); Ok("담은 것 되돌리기", !Rd("2026-12-22").Contains("가산"), ""); Key("msel"); WheelWindow.TestSelection = () => ""; Key("msel"); Ok("고른 글 없음", W.NoteText.Contains("고른 글이 없어요"), "");
    Shot("22_memo"); Key("r1a"); Ok("하나만 가져오기", Rd("2026-12-22").EndsWith("|월말 기성 서류 챙기기") && Rd("2026-12-21").StartsWith("→ 월말") && W.RowText().Contains("[어제 남은 것 1개]"), Rd("2026-12-21")); Key("txundo"); Ok("가져온 것 되돌리기", Rd("2026-12-21").StartsWith("월말") && !Rd("2026-12-22").Contains("월말"), "");
    Key("h0"); Ok("모두 가져오기", Rd("2026-12-22").Split('|').Length == 4 && !W.RowText().Contains("어제") && Rd("2026-12-21") == "→ 월말 기성 서류 챙기기||→ 배전함 견적 다시 받기", W.RowText()); Shot("22_memo_brought");
    Key("r1c"); Ok("네모 = 끝냄", Rd("2026-12-22").StartsWith("✓ 김 과장님께") && W.RowText().Contains("[오늘 3개]") && W.RowText().Contains("[끝낸 것 1개]"), Rd("2026-12-22")); To(W.ScreenOf("r2"), 100); Shot("22_memo_done"); Key("r1c"); Ok("다시 누르면 풀림", Rd("2026-12-22").StartsWith("김 과장님께"), "");
    Drag("r4", "r1", -6, false); Shot("22_memo_drag"); W.Up(WheelTest.cur, MouseButtons.Left); Pump(60); Ok("메모 순서 바꾸기", Rd("2026-12-22").StartsWith("배전함 견적 다시 받기|김 과장님께"), Rd("2026-12-22")); Key("txundo"); Ok("메모 순서 되돌리기", Rd("2026-12-22").StartsWith("김 과장님께"), "");
    Drag("r1", "r4", 0, false); W.Key(0x1B); Pump(60); W.Up(WheelTest.cur, MouseButtons.Left); Pump(60); Ok("끌다가 Esc = 그대로", W != null && Rd("2026-12-22").StartsWith("김 과장님께") && W.RowText().Contains("[오늘 4개] / 김 과장"), W == null ? "" : W.RowText());
    // 고치기·지우기·알림
    Func<int> al = () => ((IList)R.Get(R.Get(main, "Alarms"), "Items")).Cast<object>().Count(a => (bool)R.Get(a, "On") && R.Str(a, "Repeat") == "한번"); int al0 = al();
    To(W.ScreenOf("r1"), 80); Key("r1b"); Pump(60); Shot("22_memo_bell"); Key("m1"); Pump(60); Ok("30분 뒤 알림", al() == al0 + 1 && W.RowText().Contains("에 알려 드려요") && W.NoteText.Contains("에 알려 드려요"), W.NoteText); Shot("22_memo_alarm");
    string saved = File.ReadAllText(Path.Combine((string)R.Get(R.T("Store"), "Dir"), "알리미.txt")); Ok("알리미에 저장됨", saved.Contains("한번\t김 과장님께"), "");
    Key("r1a"); W.Box.Write("박 과장님께 도면 보내기"); W.Box.Save(); Pump(80); Ok("고치면 알림 글도 바뀜", Rd("2026-12-22").StartsWith("박 과장님께 도면 보내기|") && W.RowText().Contains("박 과장님께 도면 보내기 (") && W.RowText().Contains("에 알려"), W.RowText()); Key("r1c"); Ok("끝내면 알림도 꺼짐", al() == al0, ""); Key("r1c");
    To(W.ScreenOf("r1"), 80); Key("r1b"); WheelTest.answer = "25시"; Key("m" + 5); Pump(40); Ok("이상한 시각", W.NoteText != null && W.NoteText.Contains("15:30") || W.State().Contains("메뉴0"), W.NoteText); W.TryClose(); Pump(60);
    Side("key:quick_memo"); Key("r1a"); Key("txdel"); Ok("지우기", !Rd("2026-12-22").Contains("박 과장"), ""); Key("txundo"); Ok("지운 것 되돌리기", Rd("2026-12-22").StartsWith("박 과장"), Rd("2026-12-22"));
    Key("r1c"); { string k = "h" + (W.RowText().Split(new[] { " / [", " / " }, StringSplitOptions.None).Length); int n = 0; for (int i = 0; i < 12; i++) if (W.ScreenOf("h" + i) != Point.Empty) n = i; Key("h" + n); } Ok("끝낸 것 모두 지우기", !Rd("2026-12-22").Contains("박 과장") && Rd("2026-12-22").Split('|').Length == 3, Rd("2026-12-22")); Key("r1"); Ok("누르면 넣기", Last == "가산 현장 케이블 / 120m 추가" && W == null, Last);
    // 지난 메모 찾기
    Side("key:quick_memo"); Key("f1"); Pump(60); Ok("지난 메모 찾기 열림", W.Box != null && W.FoundText.StartsWith("오늘:가산") && !W.FoundText.Contains("기능:"), W.FoundText); Shot("23_past"); W.Box.Text2.Text = "ㅊㅇㅈ"; Pump(60); Shot("23_past_find"); Ok("첫소리로 지난 메모", W.FoundText == "12월 18일:출입증 갱신 1월 5일까지", W.FoundText); W.Box.Save(); Pump(60); Ok("고르면 넣기", Last == "출입증 갱신 1월 5일까지" && W == null, Last);
    { WheelTest.Open(700, 420); WheelTest.Click(W.ScreenAt(530, 310)); Pump(60); Ok("가운데 찾기는 그대로", W.FoundText.StartsWith("기능:") && !W.FoundText.Contains("출입증"), ""); W.TryClose(); Pump(60); }
    { var q = (Form)Activator.CreateInstance(R.T("QuickMemoForm"), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new object[] { DateTime.Today }, null); q.StartPosition = FormStartPosition.Manual; q.Location = new Point(20, 20); q.Show(); Side("key:quick_memo"); string b4 = Rd("2026-12-22"); Key("r1c"); Ok("메모 창이 열려 있으면 안 덮음", Rd("2026-12-22") == b4 && W.NoteText.Contains("메모 창이 열려"), W.NoteText); q.Close(); W.TryClose(); Pump(60); }
    // 다른 목록 순서
    var it = (string[])R.Get(R.Get(main, "Phrases"), "Items"); for (int i = 0; i < it.Length; i++) it[i] = i < 12 ? "문구 " + (char)('가' + i * 588) : "";
    Side("key:phrase_pick"); Drag("r3", "r0", -8, false); Shot("24_phr_drag"); int tb = WheelTest.typed.Count; W.Up(WheelTest.cur, MouseButtons.Left); Pump(60); Ok("문구 순서", W.RowText().StartsWith("문구 " + (char)('가' + 3 * 588)) && WheelTest.typed.Count == tb && !W.Editing, W.RowText().Substring(0, 60)); Key("txundo"); Ok("문구 순서 되돌리기", W.RowText().StartsWith("문구 가"), "");
    { Point a = W.ScreenOf("r1"); To(a, 60); W.Down(a, MouseButtons.Left); Pump(500); W.Up(a, MouseButtons.Left); Pump(60); Ok("제자리에서 떼면 메뉴", W.State().Contains("메뉴") && !W.State().Contains("메뉴0"), W.State()); W.Key(0x1B); Pump(40); }
    { Point a = W.ScreenOf("r0"); To(a, 60); W.Down(a, MouseButtons.Left); Pump(480); RectangleF l = W.ListBounds; for (int i = 0; i < 60; i++) To(W.ScreenAt(l.X + 60, l.Bottom - 145), 30); W.Up(WheelTest.cur, MouseButtons.Left); Pump(60); Shot("24_phr_bottom"); string rt = W.RowText(); Ok("끝까지 끌면 목록이 따라 움직임", rt.LastIndexOf("문구 가 ") > rt.Length - 40, rt.Substring(Math.Max(0, rt.Length - 60))); }
    W.TryClose(); Pump(60); Side("key:phrase_pick"); Ok("문구 순서 유지", !W.RowText().StartsWith("문구 가"), ""); W.TryClose(); Pump(60);
    Side("key:capture"); Drag("t5", "t0", 0, false); Shot("24_cap_drag"); W.Up(WheelTest.cur, MouseButtons.Left); Pump(60); Ok("캡처 칸 순서", Set("퀵휠.목록.cap.순서") == "5,0,1,2,3,4", Set("퀵휠.목록.cap.순서")); W.Key(0x54); Pump(60); Ok("글자 단축키는 그 기능 그대로", WheelTest.ran.Last() == "key:capture_delay", WheelTest.ran.Last());
    Side("key:money"); W.NumSet("in", "1250000"); Pump(40); Drag("r2", "r0", -8); Ok("금액 순서", Set("퀵휠.목록.num.순서").StartsWith("2,0,1"), Set("퀵휠.목록.num.순서")); W.TryClose(); Pump(60);
    { object[] ms = Draft.MacroItems(); for (int i = 0; i < 3; i++) { R.Set(ms[i], "Name", "매크로" + i); var l = (IList)R.Get(ms[i], "Steps"); l.Clear(); object s = Activator.CreateInstance(R.T("MacroStep"), true); R.Set(s, "Vk", 116); R.Set(s, "IsKey", true); l.Add(s); } Side("key:macro_pick"); Drag("r2", "r0", -8); Ok("매크로 순서", W.RowText().StartsWith("매크로2") && Set("퀵휠.목록.mac.정렬") == "slot", W.RowText()); Shot("24_mac"); Key("txundo"); Ok("매크로 순서 되돌리기", W.RowText().StartsWith("매크로0") && Set("퀵휠.목록.mac.정렬") == "", ""); W.TryClose(); Pump(60); }
    { object bd = R.Get(main, "smartClipboard"); Func<string, object> clip = s => Activator.CreateInstance(R.T("SmartClip"), BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new object[] { s, null, null }, null); R.Call(bd, "Pin", 0, clip("하나")); R.Call(bd, "Pin", 3, clip("둘")); R.Call(bd, "Pin", 5, clip("셋")); var pins = (Array)R.Get(bd, "Pins"); Func<string> ps = () => string.Join(",", Enumerable.Range(0, pins.Length).Where(i => pins.GetValue(i) != null).Select(i => i + R.Str(pins.GetValue(i), "Text")).ToArray());
      Side("key:smart_clip"); Drag("r3", "r1", -8); Ok("고정 순서", ps() == "0셋,3하나,5둘", ps()); Shot("24_clip"); Key("txundo"); Ok("고정 순서 되돌리기", ps() == "0하나,3둘,5셋", ps()); W.TryClose(); Pump(60); }
    // 편집 중·화면 밖·어두운 화면
    Side("key:date"); W.EnterEdit(); tb = WheelTest.typed.Count; Key("d220261225"); Ok("편집 중엔 입력 안 함", WheelTest.typed.Count == tb && W != null, ""); W.CancelEdit(); W.TryClose(); Pump(60);
    foreach (string id in new[] { "key:date", "key:highlight", "key:quick_memo" }) foreach (bool end in new[] { false, true }) { Rectangle wa = Screen.PrimaryScreen.WorkingArea; WheelTest.Open(end ? wa.Right - 3 : 2, end ? wa.Bottom - 3 : 2); To(W.ScreenOf(Array.IndexOf(W.Cells, id)), 520); RectangleF l = W.ListBounds; Ok("구석에서도 화면 안 " + id, W.ListKind != null && wa.Contains(W.ScreenAt(l.X, l.Y)) && wa.Contains(W.ScreenAt(l.Right, l.Bottom)), l + ""); if (id == "key:date") Shot("25_corner" + (end ? 2 : 1)); }
    R.Set(R.T("Theme"), "Dark", true); Side("key:date"); Key("sspan"); Pump(60); Shot("26_dark_date"); Side("key:highlight"); Shot("26_dark_hl"); Side("key:quick_memo"); Shot("26_dark_memo"); W.TryClose(); Pump(60);
    { var sw = System.Diagnostics.Stopwatch.StartNew(); Side("key:date"); sw.Restart(); for (int j = 0; j < 30; j++) using (W.Snapshot()) { } WheelTest.log.AppendLine("  날짜 칸 한 번 그리기 " + sw.ElapsedMilliseconds / 30.0 + "ms"); W.TryClose(); }
    }
}}