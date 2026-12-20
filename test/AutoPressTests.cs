// 조건 자동 누르기 시험: 숨은 데스크톱에서 가짜 창만 씀 · 실제 마우스·키보드 입력 없음(진짜 클릭은 꺼 둔 채로 시험)
// 결과: test\autopress-results.log · 화면 캡처: shots\autopress_*.png
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using CheokCheok;

internal static class AutoPressTests
{
    static int fails, passes;
    static void Check(bool ok, string name) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); Console.Out.Flush(); if (ok) passes++; else fails++; }

    [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);

    // 가짜 창 · 누름 횟수
    static int okA, okB, pay, next, panelClicks, okD, okE, goG, paintClicks;
    static Form A, B, C, D, E, F, G, H, I;
    static Rectangle paintBox;
    static Panel panelA;
    static Point ptOkA, ptPayA, ptPanelA, ptOkE;
    static string root, outDir;

    [STAThread]
    static int Main()
    {
        root = Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));   // 후보 폴더(test 의 위)
        outDir = Path.Combine(root, "shots"); Directory.CreateDirectory(outDir);
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "autopress-results.log");
        string tmp = Path.Combine(Path.GetTempPath(), "cheok_autopress_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        using (var file = new StreamWriter(logPath, false, new System.Text.UTF8Encoding(true)))
        {
            Console.SetOut(file);
            try
            {
                Store.Dir = tmp; Store.AppDir = tmp; Store.Init();
                Application.EnableVisualStyles();
                try { Theme.Load(); } catch { }
                Pure();
                Ui();
            }
            catch (Exception ex) { fails++; Console.WriteLine("FAIL 예외: " + ex); }
            finally
            {
                try { AutoPress.Shutdown(); } catch { }
                Console.WriteLine("== 통과 " + passes + " · 실패 " + fails);
                try { string el = Path.Combine(tmp, "error.log"); if (File.Exists(el)) Console.WriteLine("-- error.log --\r\n" + File.ReadAllText(el)); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
            }
        }
        return fails == 0 ? 0 : 1;
    }

    // ───── 순수 계산 ─────
    static void Pure()
    {
        var r = new AutoPressRule { Name = "확인 누르기", WinKey = "가짜 업무창", Proc = "AutoPressTests", Text = "확인", Kind = "ControlType.Button", MacroSlot = 2, Once = false, GapSec = 45, EndAt = new DateTime(2026, 12, 7, 18, 0, 0), RealClick = true, Count = 3, LastAt = new DateTime(2026, 12, 6, 9, 1, 2), Test = false, ElseMode = 2, ElseText = "건너뛰기", ElseWait = 7 };
        var back = AutoPressRule.Parse(r.Serialize());
        Check(back != null && back.Id == r.Id && back.Text == "확인" && back.MacroSlot == 2 && !back.Once && back.GapSec == 45 && back.EndAt == r.EndAt && back.RealClick && back.Count == 3 && back.LastAt == r.LastAt
            && !back.Test && back.ElseMode == 2 && back.ElseText == "건너뛰기" && back.ElseWait == 7, "저장 줄을 다시 읽으면 같은 조건(시험 모드·아니면 포함)");
        Check(new AutoPressRule().Test, "새 조건은 🧪 시험 모드로 시작");
        r.Name = "탭\t줄\n이름"; back = AutoPressRule.Parse(r.Serialize());
        Check(back != null && back.Name == "탭\t줄\r\n이름", "탭·줄바꿈이 든 이름도 안전하게 저장");
        Check(AutoPressRule.Parse("AP1\tabc") == null && AutoPressRule.Parse("") == null && AutoPressRule.Parse(null) == null, "고장 난 줄은 버림");
        string[] p = r.Serialize().Split('\t');
        Func<int, string, AutoPressRule> with = delegate (int i, string v) { var q = (string[])p.Clone(); q[i] = v; return AutoPressRule.Parse(string.Join("\t", q)); };
        Check(with(4, "") == null, "창 낱말이 빈 조건은 버림(엉뚱한 창 방지)");
        Check(with(6, "모양") == null, "사진 없는 모양 조건은 버림");
        var bad1 = with(9, "..\\..\\x.png"); var bad2 = with(9, "a/b.png");
        Check(bad1 == null && bad2 == null, "사진 이름에 폴더 경로가 있으면 버림");
        Check(with(10, "12") == null, "없는 매크로 자리(12)는 버림");
        var g = with(12, "1"); Check(g != null && g.GapSec == AutoPressRule.MinGap, "간격 1초 → 최소 " + AutoPressRule.MinGap + "초로 올림");
        var n = with(14, "0.10"); Check(n != null && n.Need == 0.85, "정확도 0.10 → 0.85로 올림");
        Check(with(18, "x").Test && with(18, "1").Test && !with(18, "0").Test, "시험 표시가 이상하면 시험 모드(안전 쪽)");
        Check(with(21, "99").ElseWait == 30 && with(21, "1").ElseWait == 3, "아니면 기다림은 3~30초로 맞춤");
        Check(with(19, "7").ElseMode == 0, "모르는 아니면 방식 → 없음");
        var e0 = with(20, ""); Check(e0 != null && e0.ElseMode == AutoPressRule.ElseNotify, "아니면 단어가 비면 누르기 대신 알림만");
        Check(with(6, "화면글자") != null && with(6, "화면글자").Find == AutoPressRule.FindWord && with(6, "엉뚱") == null, "찾는 법 ‘화면글자’ 읽음 · 모르는 값은 버림");
        var sw = new AutoPressRule { Find = AutoPressRule.FindWord, Text = "다음", ElseMode = 2, ElseText = "확인", ElseWait = 5, Test = false };
        Check(sw.Sentence == "‘다음’이 보이면 누르고, 5초 안에 ‘다음’ 없으면 ‘확인’을 눌러요" || sw.Sentence == "‘다음’이 보이면 누르고, 5초 안에 없으면 ‘확인’을 눌러요", "쉬운 문장: " + sw.Sentence);
        sw.ElseMode = 1; sw.Test = true; Check(sw.Sentence.StartsWith("‘다음’이 보이면 누르고, 5초 안에 없으면 알려만 줘요") && sw.Sentence.Contains("시험 모드"), "알림만·시험 문장: " + sw.Sentence);
        sw.ElseMode = 0; sw.Text = "계속하기"; sw.Test = false; Check(sw.Sentence == "‘계속하기’가 보이면 눌러요", "아니면 없음 문장: " + sw.Sentence);

        // 글자 읽기 맞추기(가짜 읽기 결과): 똑같은 낱말만 · 쪼개진 낱말 이어 붙임 · 앞뒤 기호 봐줌
        var pg = new AutoPressOcr.Page();
        pg.Lines.Add("다음 > 다음에"); pg.Lines.Add("확 인"); pg.Lines.Add("[건너뛰기]");
        pg.Words.Add(new AutoPressOcr.Word { Text = "다음", Line = 0, Box = new RectangleF(10, 10, 30, 12) });
        pg.Words.Add(new AutoPressOcr.Word { Text = ">", Line = 0, Box = new RectangleF(45, 10, 5, 12) });
        pg.Words.Add(new AutoPressOcr.Word { Text = "다음에", Line = 0, Box = new RectangleF(60, 10, 40, 12) });
        pg.Words.Add(new AutoPressOcr.Word { Text = "확", Line = 1, Box = new RectangleF(10, 40, 12, 12) });
        pg.Words.Add(new AutoPressOcr.Word { Text = "인", Line = 1, Box = new RectangleF(24, 40, 12, 12) });
        pg.Words.Add(new AutoPressOcr.Word { Text = "[건너뛰기]", Line = 2, Box = new RectangleF(10, 70, 60, 12) });
        Check(AutoPressOcr.Match(pg, "다음").Count == 1, "‘다음에’는 ‘다음’으로 안 셈 (1곳)");
        var hk = AutoPressOcr.Match(pg, "확인"); Check(hk.Count == 1 && hk[0].Key.Width >= 25, "쪼개 읽힌 ‘확 인’ 이어 붙여 찾음");
        Check(AutoPressOcr.Match(pg, "건너뛰기").Count == 1 && AutoPressOcr.Match(pg, "취소").Count == 0, "앞뒤 괄호 봐줌 · 없는 글자는 0곳");

        // 매크로 단계 '글자 보이면 클릭' 저장·읽기·가져오기
        var ms = new MacroStep { Act = "word", Word = "다음", Data = 7, Wait = 300 };
        var mb = MacroStep.Load(ms.Save());
        Check(mb != null && mb.Act == "word" && mb.Word == "다음" && mb.Data == 7 && mb.Wait == 300 && mb.Kind == "글자 보이면 클릭" && mb.DescribeAction().Contains("‘다음’ 보이면 클릭"), "매크로 글자 단계 저장 줄 왕복 (" + ms.Save().Replace("\t", " | ") + ")");
        Check(MacroStep.Load("0\tF\t다음\t999").Data == 60 && MacroStep.Load("0\tF\t\t5") == null && MacroStep.Load("0\tF\t다음") == null, "매크로 글자 단계: 초는 1~60 · 빈 글자 버림");
        string mf = Path.Combine(Store.Dir, "m.cheokmacro");
        var book = new MacroBook(); book.Items[0].Name = "글자"; book.Items[0].Steps.Add(ms);
        LocalPackages.ExportMacros(mf, book);
        var rb = LocalPackages.ReadMacros(mf);
        Check(rb.Items[0].Steps.Count == 1 && rb.Items[0].Steps[0].Act == "word" && rb.Items[0].Steps[0].Word == "다음", "매크로 내보내기·가져오기에 글자 단계가 살아 있음");
        Check(AutoPress.MacroWord("결제", 1, delegate { return false; }, delegate (Point q) { return true; }).StartsWith("⛔"), "매크로 글자 단계도 ‘결제’는 막음");

        Check(AutoPressSafety.Danger("결제하기") == "결제" && AutoPressSafety.Danger("Sign in") != null && AutoPressSafety.Danger("약관에 동의") != null
            && AutoPressSafety.Danger("Delete") != null && AutoPressSafety.Danger("Payment") != null && AutoPressSafety.Danger("btnLogin") != null
            && AutoPressSafety.Danger("송금") != null && AutoPressSafety.Danger("비밀번호 입력") != null && AutoPressSafety.Danger("설치 허용") != null, "위험 낱말(결제·로그인·약관·삭제·송금·비밀번호·설치) 막음");
        Check(AutoPressSafety.Danger("확인") == null && AutoPressSafety.Danger("다음") == null && AutoPressSafety.Danger("OK") == null && AutoPressSafety.Danger("Next")
            == null && AutoPressSafety.Danger("More information") == null && AutoPressSafety.Danger("Voice Recorder") == null && AutoPressSafety.Danger("계속") == null, "평범한 버튼(확인·다음·OK·Information·Recorder)은 안 막음");
        Check(AutoPressSafety.BlockedProcess("consent") && AutoPressSafety.BlockedProcess("Setup_x64") && AutoPressSafety.BlockedProcess("msiexec") && !AutoPressSafety.BlockedProcess("notepad"), "보안·설치 프로그램(UAC·setup·msiexec) 막음");

        var lim = new AutoPressLimits(); var t0 = new DateTime(2026, 12, 6, 10, 0, 0);
        for (int i = 0; i < AutoPressLimits.HourCap; i++) lim.Record("a", t0.AddMinutes(i * 1.9));
        Check(!lim.RuleAllowed("a", t0.AddMinutes(58)) && lim.RuleAllowed("b", t0.AddMinutes(58)), "한 조건 1시간 " + AutoPressLimits.HourCap + "번이면 그 조건만 쉼");
        Check(lim.RuleAllowed("a", t0.AddMinutes(62)), "1시간이 지나면 다시 누를 수 있음");
        var lim2 = new AutoPressLimits(); bool tripped = false; int at = -1;
        for (int i = 0; i < AutoPressLimits.BurstCount; i++) { if (lim2.Record("x" + i, t0.AddSeconds(i * 5))) { tripped = true; at = i + 1; break; } }
        Check(tripped && at == AutoPressLimits.BurstCount, "모든 조건 합쳐 1분에 " + AutoPressLimits.BurstCount + "번째에 비상 멈춤 신호 (" + at + "번째)");
        var lim3 = new AutoPressLimits(); bool trip3 = false;
        for (int i = 0; i < 30; i++) trip3 |= lim3.Record("k", t0.AddSeconds(i * AutoPressRule.MinGap));
        Check(!trip3, "최소 간격(" + AutoPressRule.MinGap + "초) 조건 하나만으론 비상 멈춤 안 걸림");

        // 사진 맞추기: 하나면 찾음 · 둘이면 안 누름 · 없으면 못 찾음
        int W = 640, H = 360; var rnd = new Random(3);
        byte[] bg = new byte[W * H]; for (int i = 0; i < bg.Length; i++) bg[i] = (byte)(120 + rnd.Next(-5, 6));
        byte[] btn = new byte[60 * 24];
        for (int y = 0; y < 24; y++) for (int x = 0; x < 60; x++) btn[y * 60 + x] = (byte)((x < 2 || y < 2 || x > 57 || y > 21) ? 20 : (y > 8 && y < 16 && (x / 4) % 3 != 0) ? 240 : 60);
        Func<int[], byte[]> place = delegate (int[] xy)
        {
            byte[] s = (byte[])bg.Clone();
            for (int k = 0; k + 1 < xy.Length; k += 2) for (int y = 0; y < 24; y++) for (int x = 0; x < 60; x++) s[(xy[k + 1] + y) * W + xy[k] + x] = btn[y * 60 + x];
            return s;
        };
        var pic = new PicMatch.Pic { Name = "t", Px = btn, W = 60, H = 24 };
        Point c; double sc; bool twice;
        bool one = AutoPress.MatchUnique(place(new[] { 300, 200 }), W, H, pic, 0.92, out c, out sc, out twice);
        Check(one && !twice && Math.Abs(c.X - 330) <= 2 && Math.Abs(c.Y - 212) <= 2, "모양 하나 → 찾음 (가운데 " + c.X + "," + c.Y + " · 닮음 " + sc.ToString("0.00") + ")");
        bool two = AutoPress.MatchUnique(place(new[] { 100, 50, 400, 250 }), W, H, pic, 0.92, out c, out sc, out twice);
        Check(!two && twice, "같은 모양 둘 → 확신 낮음으로 안 누름");
        bool none = AutoPress.MatchUnique(bg, W, H, pic, 0.92, out c, out sc, out twice);
        Check(!none && !twice, "모양이 없으면 못 찾음");
    }

    // ───── 가짜 창 ─────
    static Form MakeForm(string title, int x, int y, int w, int h)
    {
        var f = new Form { Text = title, StartPosition = FormStartPosition.Manual, Location = new Point(x, y), Size = new Size(w, h), ShowInTaskbar = false, BackColor = Color.White };
        return f;
    }
    static Button Btn(Form f, string text, int x, int y, Action click) { var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(110, 36) }; b.Click += delegate { click(); }; f.Controls.Add(b); return b; }
    static Panel Shape(Form f, int x, int y)
    {
        var p = new Panel { Location = new Point(x, y), Size = new Size(120, 44), BackColor = Color.FromArgb(30, 90, 160) };
        p.Paint += delegate (object s, PaintEventArgs e)
        {
            e.Graphics.FillEllipse(Brushes.Gold, 6, 6, 32, 32);
            e.Graphics.FillPolygon(Brushes.Black, new[] { new Point(16, 12), new Point(16, 32), new Point(32, 22) });
            for (int i = 0; i < 6; i++) e.Graphics.FillRectangle(i % 2 == 0 ? Brushes.White : Brushes.Orange, 46 + i * 11, 10 + (i % 3) * 6, 8, 20);
        };
        p.MouseClick += delegate { panelClicks++; };
        f.Controls.Add(p);
        return p;
    }
    // 글자를 그림으로만 그린 칸(UI 이름 없음 → 글자 인식으로만 찾을 수 있음)
    static Panel Painted(Form f, string text)
    {
        var p = new Panel { Location = new Point(20, 20), Size = new Size(text.Length * 30 + 40, 56), BackColor = Color.White };
        p.Paint += delegate (object s, PaintEventArgs e)
        {
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (var font = new Font("Malgun Gothic", 20f)) e.Graphics.DrawString(text, font, Brushes.Black, 10, 10);
        };
        p.MouseClick += delegate { paintClicks++; };
        f.Controls.Add(p);
        return p;
    }
    static Point Center(Control c) { return c.PointToScreen(new Point(c.Width / 2, c.Height / 2)); }

    static void Ui()
    {
        A = MakeForm("가짜 업무창 AP", 10, 10, 560, 300);
        var bOk = Btn(A, "확인", 20, 20, delegate { okA++; });
        var bPay = Btn(A, "결제하기", 150, 20, delegate { pay++; });
        Btn(A, "다음", 280, 20, delegate { next++; }); Btn(A, "다음", 410, 20, delegate { next++; });
        panelA = Shape(A, 30, 120);
        B = MakeForm("다른 창 AP", 600, 10, 400, 300);
        Btn(B, "확인", 20, 20, delegate { okB++; }); Shape(B, 30, 120);
        C = MakeForm("모양둘 AP", 10, 340, 400, 260);
        Shape(C, 20, 20); Shape(C, 200, 120);
        D = MakeForm("결제 확인 AP", 600, 340, 300, 200);
        Btn(D, "확인", 20, 20, delegate { okD++; });
        E = MakeForm("가림 AP", 1050, 10, 300, 200);
        var bE = Btn(E, "확인", 20, 20, delegate { okE++; });
        G = MakeForm("글자창 AP", 10, 620, 300, 160);
        Btn(G, "진행", 20, 20, delegate { goG++; });
        H = MakeForm("그림글자 AP", 420, 620, 360, 180);
        var ph1 = Painted(H, "계속하기"); 
        I = MakeForm("그림결제 AP", 820, 620, 420, 180);
        Painted(I, "결제 후 계속");
        foreach (var f in new[] { A, B, C, D, E, G, H, I }) f.Show();
        F = new Form { Text = "덮개", StartPosition = FormStartPosition.Manual, Location = new Point(1040, 0), Size = new Size(330, 230), TopMost = true, ShowInTaskbar = false, FormBorderStyle = FormBorderStyle.None, BackColor = Color.Gray };
        F.Show();
        Application.DoEvents(); Thread.Sleep(400); Application.DoEvents();
        ptOkA = Center(bOk); ptPayA = Center(bPay); ptPanelA = Center(panelA); ptOkE = Center(bE);
        paintBox = ph1.RectangleToScreen(ph1.ClientRectangle);

        var done = new ManualResetEvent(false);
        Exception err = null;
        var worker = new Thread(delegate () { try { Work(); } catch (Exception ex) { err = ex; } finally { done.Set(); } }) { IsBackground = true };
        worker.SetApartmentState(ApartmentState.MTA);
        worker.Start();
        while (!done.WaitOne(15)) Application.DoEvents();
        if (err != null) { fails++; Console.WriteLine("FAIL 시험 중 예외: " + err); }
        try { string el0 = Path.Combine(Store.Dir, "error.log"); if (File.Exists(el0)) Console.WriteLine("-- error.log (중간) --\r\n" + File.ReadAllText(el0)); } catch { }
        Console.WriteLine("-- 화면 시험 --"); Console.Out.Flush();
        var mainT = Thread.CurrentThread; var dog = new Thread(delegate () { Thread.Sleep(12000); try {
#pragma warning disable 618
            mainT.Suspend(); var st = new System.Diagnostics.StackTrace(mainT, false); mainT.Resume();
#pragma warning restore 618
            Console.WriteLine("-- 멈춘 곳 --\r\n" + st); Console.Out.Flush(); } catch (Exception ex) { Console.WriteLine("dog " + ex.Message); Console.Out.Flush(); } }) { IsBackground = true }; dog.Start();
        Screens();
        Console.WriteLine("-- 화면 시험 끝 --"); Console.Out.Flush();
        foreach (var f in new[] { A, B, C, D, E, F, G, H, I }) f.Close();
    }

    static T OnUi<T>(Func<T> f) { return (T)A.Invoke(f); }
    static bool WaitFor(Func<bool> cond, int ms) { var sw = System.Diagnostics.Stopwatch.StartNew(); while (sw.ElapsedMilliseconds < ms) { if (cond()) return true; Thread.Sleep(30); } return cond(); }

    static AutoPressRule Rule(string win, string text) { var r = new AutoPressRule { WinKey = win, Text = text, Name = text, Once = true, Test = false }; AutoPress.Put(r); return r; }
    static AutoPressRule WordRule(string win, string text, bool test) { var r = new AutoPressRule { WinKey = win, Text = text, Name = "글자 " + text, Find = AutoPressRule.FindWord, Once = true, Test = test }; AutoPress.Put(r); return r; }
    static string Run(AutoPressRule r) { return AutoPress.CheckOne(AutoPress.Get(r.Id), CancellationToken.None) ?? "(null)"; }

    // (591) 매크로 '글자 보이면 클릭'의 찾을 영역: 같은 글자 단추가 둘인 시험 창에서 영역 안의 것만 배경으로 누름
    static void WordArea()
    {
        int left = 0, right = 0; Button bR = null;
        Form w = OnUi(delegate
        {
            var f = MakeForm("단어영역 AP", 10, 320, 420, 160); f.TopMost = true;
            Btn(f, "다음", 20, 20, delegate { left++; }); bR = Btn(f, "다음", 220, 20, delegate { right++; });
            f.Show(); return f;
        });
        Thread.Sleep(400);
        IntPtr handle = OnUi(delegate { return w.Handle; });
        Rectangle around = OnUi(delegate { var r = bR.RectangleToScreen(bR.ClientRectangle); r.Inflate(10, 10); return r; });
        var front = AutoPress.FrontHandle; AutoPress.FrontHandle = delegate { return handle; };
        Func<string, string> go = delegate (string area) { return AutoPress.MacroWord("다음", 1, delegate { return false; }, delegate (Point q) { return false; }, area); };
        string s0 = go("front");
        Check(s0.StartsWith("🤔") && s0.Contains("2개") && left + right == 0, "영역 없음: 같은 글자 2개 → 지금처럼 안 누름 (" + s0 + ")");
        string s1 = go(ImageFind.RectText(around));
        Check(s1.StartsWith("✅") && WaitFor(delegate { return right == 1; }, 2000) && left == 0, "영역 지정: 그 안의 단추만 누름 (왼쪽 " + left + " · 오른쪽 " + right + ") " + s1);
        string s2 = go(ImageFind.RectText(new Rectangle(around.X, around.Bottom + 40, 60, 30)));
        Check(s2.StartsWith("⏱") && s2.Contains("고른 영역") && left == 0 && right == 1, "영역 안에 없으면 안 누르고 건너뜀 (" + s2.Split('\n')[0] + ")");
        AutoPress.FrontHandle = front;
        OnUi(delegate { w.Close(); return true; });
    }

    // (596) 누를 자리 표시 · 👀 위치만 보기 · 표시 창이 클릭을 안 가로채는지
    static void WordShow()
    {
        int hit = 0, twoL = 0, twoR = 0; Button b = null;
        Form w = OnUi(delegate
        {
            var f = MakeForm("위치표시 AP", 10, 320, 420, 200); f.TopMost = true;
            b = Btn(f, "다음", 40, 40, delegate { hit++; });
            Btn(f, "확인", 40, 110, delegate { twoL++; }); Btn(f, "확인", 220, 110, delegate { twoR++; });
            f.Show(); return f;
        });
        Thread.Sleep(400);
        IntPtr handle = OnUi(delegate { return w.Handle; });
        Rectangle want = OnUi(delegate { return b.RectangleToScreen(new Rectangle(Point.Empty, b.Size)); });
        var shown = new List<Rectangle>(); var sw = System.Diagnostics.Stopwatch.StartNew(); long shownAt = -1; int clicks = 0;
        Func<string, bool, int, string> go = delegate (string word, bool look, int sec)
        {
            shown.Clear(); shownAt = -1; sw.Restart();
            return AutoPress.MacroWordRun(word, sec, delegate { return false; }, delegate (Point q) { clicks++; return true; }, "front",
                delegate (Rectangle r) { shown.Add(r); shownAt = sw.ElapsedMilliseconds; }, look, delegate { return handle; });
        };
        string s1 = go("다음", true, 1); Thread.Sleep(300);
        Point center = new Point(want.X + want.Width / 2, want.Y + want.Height / 2);
        Check(s1.StartsWith("👀") && s1.Contains(center.X + ", " + center.Y) && hit == 0 && clicks == 0, "위치만 보기: 찾은 자리만 알려 주고 안 누름 (" + s1 + " · 누름 " + hit + ")");
        Check(shown.Count == 1 && Math.Abs(shown[0].X - want.X) <= 2 && Math.Abs(shown[0].Y - want.Y) <= 2 && Math.Abs(shown[0].Width - want.Width) <= 3, "표시 좌표 = 단추 자리 (" + (shown.Count > 0 ? shown[0].ToString() : "없음") + " / " + want + ")");
        string s2 = go("확인", true, 1);
        Check(s2.StartsWith("🤔") && shown.Count == 2 && twoL + twoR == 0, "위치만 보기: 2개면 후보 2곳 표시 (" + s2 + ")");
        sw.Restart(); string s3 = go("없는글자", true, 10);
        Check(s3.StartsWith("⚠") && s3.Contains("못 찾았어요") && shown.Count == 0 && sw.ElapsedMilliseconds < 8000, "위치만 보기: 못 찾으면 한 번만 보고 바로 알림 (" + sw.ElapsedMilliseconds + "ms)");
        string s4 = go("다음", false, 1); long total = sw.ElapsedMilliseconds;
        Check(s4.StartsWith("✅") && WaitFor(delegate { return hit == 1; }, 2000) && shown.Count == 1, "실행: 자리 표시 뒤 누름 (" + s4 + " · 누름 " + hit + ")");
        Check(shownAt >= 0 && total - shownAt >= AutoPress.ShowBeforeClickMs - 20, "표시하고 " + AutoPress.ShowBeforeClickMs + "ms 뒤에 누름 (" + (total - shownAt) + "ms)");
        string s5 = go("확인", false, 1);
        Check(s5.StartsWith("🤔") && shown.Count == 0 && twoL + twoR == 0, "실행: 2개라 안 누를 땐 '여기 누름' 표시도 없음");

        // 진짜 표시 창: 위에 떠 있어도 그 자리의 클릭은 아래 창 몫(마우스 통과) · 초점 안 뺏음 · 1.5초 뒤 사라짐
        AutoPressSpot spot = OnUi(delegate { AutoPressSpot.Clear(); AutoPressSpot.Press(want, "다음"); return AutoPressSpot.Marks[0]; });
        Thread.Sleep(300);
        Check(OnUi(delegate { return spot.Visible && spot.Bounds.Contains(center) && spot.Caption == "여기 누름 · ‘다음’"; }), "표시 창이 누를 곳을 덮고 낱말을 적음");
        Check(AutoPress.OnTop(handle, center), "표시가 떠 있어도 그 자리 클릭은 아래 창이 받음");
        Check(go("다음", false, 1).StartsWith("✅") && WaitFor(delegate { return hit == 2; }, 2000), "표시가 떠 있는 동안에도 누름");
        Check(WaitFor(delegate { return OnUi(delegate { return AutoPressSpot.Marks.Count == 0 && spot.IsDisposed; }); }, 2500), "표시는 잠깐 뒤 스스로 사라짐");
        OnUi(delegate { w.Close(); return true; });
    }

    // 효과 C(글자 찾기 빛·밑줄): 훑는 빛 · 찾은 글자 밑줄/체크 · 못 찾음 시계 · 끄면 예전 표시 · 클릭 안 막음
    static void FindFxTest()
    {
        int hit = 0, fallback = 0; Button b = null;
        Form w = OnUi(delegate
        {
            var f = MakeForm("글자효과 AP", 10, 320, 420, 200); f.TopMost = true;
            b = Btn(f, "결재 올리기", 40, 40, delegate { hit++; });
            f.Show(); FindFx.Attach(f); return f;
        });
        Thread.Sleep(400);
        IntPtr handle = OnUi(delegate { return w.Handle; });
        Rectangle form = OnUi(delegate { return w.Bounds; });
        var front = AutoPress.FrontHandle; AutoPress.FrontHandle = delegate { return handle; };
        var frames = new List<Rectangle>(); var pics = new List<Bitmap>(); object gate = new object();
        FxLayer.Peek = delegate (Bitmap bmp, Rectangle area) { lock (gate) { frames.Add(area); if (pics.Count < 400) pics.Add((Bitmap)bmp.Clone()); } };
        Func<string, int, string> go = delegate (string word, int sec)
        {
            return AutoPress.MacroWordRun(word, sec, delegate { return false; }, delegate (Point q) { return false; }, "front",
                delegate (Rectangle r) { w.BeginInvoke((Action)delegate { if (!FindFx.Found(r, word)) fallback++; }); }, false, delegate { return handle; });
        };

        // 1) 켜짐: 찾아서 누름 → 빛이 훑고(창 폭 띠) · 찾은 표시 · 체크 · 제 시간에 사라짐
        Store.SetBool("움직임.find", true); Store.SetBool("움직임.전체", true);
        frames.Clear(); pics.Clear();
        var sw = System.Diagnostics.Stopwatch.StartNew(); string seenMode = ""; bool sawFound = false;
        var watch = new Thread(delegate () { while (sw.ElapsedMilliseconds < 3500) { string m = ""; try { m = OnUi(delegate { return FindFx.Mode; }); } catch { } if (m == "found") sawFound = true; Thread.Sleep(30); } }) { IsBackground = true };
        watch.Start();
        string s1 = go("결재 올리기", 3);
        Check(s1.StartsWith("✅") && WaitFor(delegate { return hit == 1; }, 2000), "켬: 글자를 찾아서 누름 (" + s1 + " · 누름 " + hit + ")");
        int wide; lock (gate) wide = frames.Count(r => r.Width >= form.Width - 4 && r.Height <= 120);
        Check(wide >= 3, "켬: 빛줄기가 창 폭으로 훑음(띠 " + wide + "장)");
        Check(fallback == 0, "켬: 예전 빨간 '여기 누름' 테두리 대신 새 표시를 씀");
        Check(WaitFor(delegate { return sawFound; }, 1500), "켬: 찾은 글자 표시(found) 단계가 있었음");
        int small; lock (gate) small = frames.Count(r => r.Width < form.Width && r.Width >= 40 && r.Height >= 30);
        Check(small >= 5, "켬: 찾은 글자 둘레 테두리·밑줄 그림 " + small + "장");
        Check(WaitFor(delegate { return OnUi(delegate { return FindFx.Mode == "" && !FindFx.Active; }); }, 3500), "켬: 시간이 지나면 표시가 사라지고 타이머도 멈춤(쉴 때 0)");
        // 그림 저장(눈으로 확인용)
        lock (gate)
        {
            int k = 0;
            foreach (Bitmap pic in pics) { if (pic.Width < form.Width && pic.Width >= 100 && k++ == 12) { pic.Save(Path.Combine(outDir, "fx_c_found.png")); break; } }
        }

        // 2) 못 찾음: 시계 이름표(miss) → 끝나면 걷음. 시계 동안에도 매크로 쪽 시간은 그대로(3초 안에 끝남)
        frames.Clear(); pics.Clear();
        bool sawMiss = false; sw.Restart();
        var watch2 = new Thread(delegate () { while (sw.ElapsedMilliseconds < 4500) { string m = ""; try { m = OnUi(delegate { return FindFx.Mode; }); } catch { } if (m == "miss") sawMiss = true; Thread.Sleep(30); } }) { IsBackground = true };
        watch2.Start();
        string s2 = go("없는글자", 2); long took = sw.ElapsedMilliseconds;
        Check(s2.StartsWith("⏱") && took >= 1800 && took < 4000, "못 찾으면 2초 기다렸다 건너뜀 (" + took + "ms)");
        Check(sawMiss, "켬: 못 찾는 동안 '다시 찾는 중' 시계(miss) 단계가 있었음");
        Check(WaitFor(delegate { return OnUi(delegate { return FindFx.Mode == "" && !FindFx.Active; }); }, 1500), "끝나면 시계·빛이 걷힘");
        lock (gate)
        {
            Bitmap last = null; foreach (Bitmap pic in pics) if (pic.Width < form.Width && pic.Width > 150 && pic.Height < 60) last = pic;
            Check(last != null, "시계 이름표 그림이 그려짐");
            if (last != null) last.Save(Path.Combine(outDir, "fx_c_miss.png"));
        }

        // 3) 끔: 예전과 같음 — 새 그림 0장 · 예전 표시(Found=false → 빨간 테두리) 사용
        Store.SetBool("움직임.find", false);
        frames.Clear(); fallback = 0; hit = 0;
        string s3 = go("결재 올리기", 3);
        Check(s3.StartsWith("✅") && WaitFor(delegate { return hit == 1; }, 2000), "끔: 그래도 찾아서 누름 (" + s3 + ")");
        Thread.Sleep(300);
        int drawn; lock (gate) drawn = frames.Count;
        Check(drawn == 0 && WaitFor(delegate { return fallback == 1; }, 1500), "끔: 새 효과 그림 0장 · 예전 '여기 누름' 표시로 돌아감 (그림 " + drawn + "장 · 예전표시 " + fallback + ")");
        string s4 = go("없는글자", 1); Thread.Sleep(200);
        lock (gate) drawn = frames.Count;
        Check(s4.StartsWith("⏱") && drawn == 0, "끔: 못 찾아도 시계 없음 (그림 " + drawn + "장)");
        Store.SetBool("움직임.find", true); Store.SetBool("움직임.전체", false);
        frames.Clear(); go("없는글자", 1); Thread.Sleep(200);
        lock (gate) drawn = frames.Count;
        Check(drawn == 0, "'모든 움직임' 끔: 효과 없음 (그림 " + drawn + "장)");
        Store.SetBool("움직임.전체", true);

        // 4) 효과 창이 떠 있는 동안에도 누름이 막히지 않음
        hit = 0; frames.Clear();
        var t = new Thread(delegate () { go("없는글자", 2); }) { IsBackground = true }; t.Start();
        Thread.Sleep(900);   // 시계가 떠 있는 때
        Point at = OnUi(delegate { var r = b.RectangleToScreen(new Rectangle(Point.Empty, b.Size)); return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); });
        Check(AutoPress.OnTop(handle, at), "효과 창이 떠 있어도 그 자리는 아래 창이 받음(마우스 통과)");
        t.Join(4000);
        // 5) 찾는 도중에 설정에서 끄면(점검 반영): 이미 뜬 '다시 찾는 중' 시계가 바로 걷힘
        var t2 = new Thread(delegate () { go("없는글자", 4); }) { IsBackground = true }; t2.Start();
        Check(WaitFor(delegate { return OnUi(delegate { return FindFx.Mode == "miss"; }); }, 2500), "도중 끄기: 시계가 떠 있음");
        Store.SetBool("움직임.find", false);
        Check(WaitFor(delegate { return OnUi(delegate { return FindFx.Mode == "" && !FindFx.Active; }); }, 600), "도중 끄기: 끄자마자 시계가 걷히고 타이머가 멈춤");
        t2.Join(6000);
        Store.SetBool("움직임.find", true);
        FxLayer.Peek = null;
        AutoPress.FrontHandle = front;
        OnUi(delegate { w.Close(); return true; });
    }

    static void Work()
    {
        var notes = new List<string>(); var macros = new List<string>();
        AutoPress.AllowOwnProcess = true;
        AutoPress.Busy = delegate { return false; };
        AutoPress.Unlocked = delegate { return true; };
        AutoPress.HumanIdleMs = delegate { return 999999; };
        AutoPress.Notify = delegate (string s) { lock (notes) notes.Add(s); };
        AutoPress.Changed = delegate { };
        AutoPress.RunMacro = delegate (int slot, IntPtr h) { lock (macros) macros.Add(slot + "|" + h); return null; };
        Point cur0; GetCursorPos(out cur0);
        WordArea();
        WordShow();
        FindFxTest();

        var r1 = Rule("가짜 업무창", "확인");
        string s1 = Run(r1);
        Check(s1.StartsWith("✅") && s1.Contains("배경 누르기") && WaitFor(delegate { return okA == 1; }, 2000) && okB == 0, "글자 ‘확인’ → 등록한 창에서만 배경으로 누름 (A " + okA + " · 다른 창 B " + okB + ") " + s1);
        Check(!AutoPress.Get(r1.Id).On && AutoPress.Get(r1.Id).Count == 1, "한 번 조건은 누른 뒤 꺼짐 · 기록 1번");
        Check(notes.Count == 1 && notes[0].Contains("확인"), "누르면 알림 1개");

        var r2 = Rule("가짜 업무창", "확인"); r2 = AutoPress.Get(r2.Id); r2.Once = false; r2.GapSec = 30; AutoPress.Put(r2);
        string s2a = Run(r2), s2b = Run(r2);
        Check(s2a.StartsWith("✅") && s2b.StartsWith("⏱") && WaitFor(delegate { return okA == 2; }, 2000), "계속 조건: 누른 뒤 간격 동안은 안 누름 (" + s2b + ")");
        AutoPress.Remove(r2.Id);

        var r3 = Rule("가짜 업무창", "결제하기");
        string s3 = Run(r3); Thread.Sleep(300);
        Check(s3.StartsWith("⛔") && pay == 0, "‘결제하기’ 버튼은 막음 (" + s3 + ")");
        var r4 = Rule("가짜 업무창", "다음");
        string s4 = Run(r4); Thread.Sleep(300);
        Check(s4.StartsWith("🤔") && next == 0, "같은 글자 버튼 2개 → 안 누름 (" + s4 + ")");
        var r5 = Rule("없는창zz", "확인");
        Check(Run(r5).StartsWith("🔍"), "창이 없으면 기다림");
        var r6 = Rule("결제 확인 AP", "확인");
        string s6 = Run(r6); Thread.Sleep(300);
        Check(s6.StartsWith("⛔") && okD == 0, "창 제목에 ‘결제’ → 안 누름 (" + s6 + ")");
        var r7 = Rule("가림 AP", "확인");
        string s7 = Run(r7); Thread.Sleep(300);
        Check(s7.StartsWith("🙈") && okE == 0, "다른 창에 가려진 버튼 → 안 누름 (" + s7 + ")");

        var r8 = Rule("가짜 업무창", "확인");
        AutoPress.Busy = delegate { return true; }; string b1 = Run(r8); AutoPress.Busy = delegate { return false; };
        AutoPress.Unlocked = delegate { return false; }; string b2 = Run(r8); AutoPress.Unlocked = delegate { return true; };
        AutoPress.HumanIdleMs = delegate { return 100; }; string b3 = Run(r8); AutoPress.HumanIdleMs = delegate { return 999999; };
        Thread.Sleep(300);
        Check(b1.StartsWith("⏸") && b2.StartsWith("🔒") && b3.StartsWith("🙋") && okA == 2, "매크로 중·잠금·사람 쓰는 중 → 안 누름 (" + b1 + " / " + b2 + " / " + b3 + ")");
        var r9 = AutoPress.Get(r8.Id); r9.EndAt = DateTime.Now.AddMinutes(-1); AutoPress.Put(r9);
        string s9 = AutoPress.CheckOne(AutoPress.Get(r9.Id), CancellationToken.None);
        Check(s9 == null && !AutoPress.Get(r9.Id).On && AutoPress.StateOf(r9.Id).StartsWith("⏹"), "끝 시각이 지나면 스스로 꺼짐");
        AutoPress.Remove(r9.Id);

        var r10 = Rule("가짜 업무창", "확인"); r10 = AutoPress.Get(r10.Id); r10.MacroSlot = 2; AutoPress.Put(r10);
        string s10 = Run(r10);
        Check(s10.Contains("매크로 M3 시작") && macros.Count == 1 && macros[0].StartsWith("2|") && WaitFor(delegate { return okA == 3; }, 2000), "누른 뒤 매크로 M3 요청 (" + s10 + ")");

        // 화면에서 가리켜 등록(가짜 점): 글자 버튼 · 위험 버튼 · 모양
        Bitmap ph; string why;
        var dOk = AutoPress.Draft(ptOkA, out ph, out why);
        Check(dOk != null && dOk.Find == AutoPressRule.FindButton && dOk.Test && dOk.Text == "확인" && dOk.WinKey.Contains("가짜 업무창") && dOk.Proc.Length > 0 && ph != null, "가리켜 등록: ‘확인’ 글자·창·프로그램·사진을 읽음 (" + (dOk == null ? why : dOk.Kind + " · " + dOk.Proc) + ")");
        if (ph != null) ph.Dispose();
        var dPay = AutoPress.Draft(ptPayA, out ph, out why);
        Check(dPay == null && why != null && why.Contains("결제"), "가리켜 등록: ‘결제하기’는 거절 (" + why + ")");
        var dShape = AutoPress.Draft(ptPanelA, out ph, out why);
        Check(dShape != null && dShape.Find == AutoPressRule.FindShape && ph != null, "가리켜 등록: 글자 없는 그림 버튼 → 모양 사진으로 (" + (dShape == null ? why : ph.Width + "×" + ph.Height) + ")");
        Check(okA == 3 && panelClicks == 0, "가리켜 등록할 때는 누르지 않음");
        if (dShape != null && ph != null)
        {
            dShape.Photo = AutoPress.SavePhoto(dShape.Id, ph); ph.Dispose(); dShape.Test = false;
            AutoPress.Put(dShape);
            string m1 = Run(dShape);
            Point cur1; GetCursorPos(out cur1);
            Check(m1.Contains("배경 누르기가 안 되는") && panelClicks == 0 && cur1 == cur0, "모양 찾음 → 배경 누르기 안 되는 그림 · 진짜 클릭 꺼짐 → 안 누르고 커서 그대로 (" + m1 + ")");
            AutoPress.DryRun = true; string m2 = Run(dShape); AutoPress.DryRun = false;
            Check(m2.StartsWith("✅") && m2.Contains("시험"), "모양 조건 판단 끝까지 통과(시험 모드라 안 누름) (" + m2 + ")");
            var twin = AutoPress.Get(dShape.Id); twin.Id = Guid.NewGuid().ToString("N").Substring(0, 10); twin.WinKey = "모양둘 AP"; twin.Proc = ""; twin.On = true;
            File.Copy(Path.Combine(AutoPress.PhotoDir, dShape.Photo), Path.Combine(AutoPress.PhotoDir, twin.Id + ".png")); twin.Photo = twin.Id + ".png"; AutoPress.Put(twin);
            string m3 = Run(twin);
            Check(m3.StartsWith("🤔"), "같은 모양 2개 있는 창 → 안 누름 (" + m3 + ")");
            var again = AutoPress.Get(dShape.Id); again.On = true; AutoPress.Put(again);
            OnUi<bool>(delegate { panelA.Visible = false; A.Update(); return true; }); Thread.Sleep(200);
            string m4 = Run(again);
            Check(m4.StartsWith("👀"), "등록한 창에 그 모양이 없으면, 다른 창(B)에 같은 모양이 있어도 안 누름 (" + m4 + ")");
            OnUi<bool>(delegate { panelA.Visible = true; return true; });
        }
        else { Check(false, "모양 시험 건너뜀(등록 실패)"); }

        WordAndTest(notes, cur0);

        // 일꾼: 켜면 1개, 저절로 누르고, 끄면 0개
        AutoPress.ResetForTest();
        foreach (var x in AutoPress.Snapshot()) AutoPress.Remove(x.Id);
        int before = okA;
        var auto = Rule("가짜 업무창", "확인");
        OnUi<bool>(delegate { AutoPress.Apply(true); AutoPress.Apply(true); return true; });
        bool pressed = WaitFor(delegate { return okA == before + 1; }, 6000);
        Check(pressed && AutoPress.AliveWorkers == 1, "켜 두면 일꾼 1개가 버튼을 저절로 누름 (일꾼 " + AutoPress.AliveWorkers + ")");
        Check(!AutoPress.Get(auto.Id).On, "한 번 누른 뒤 꺼짐");
        OnUi<bool>(delegate { AutoPress.Apply(false); return true; });
        Check(WaitFor(delegate { return AutoPress.AliveWorkers == 0; }, 3000), "끄면 일꾼 0개");

        // 비상 멈춤: 1분에 10번 넘게 누르면 다른 조건까지 모두 끔
        AutoPress.ResetForTest();
        var bystander = Rule("없는창zz", "확인");
        string last = "";
        for (int i = 0; i < AutoPressLimits.BurstCount; i++) { var q = Rule("가짜 업무창", "확인"); last = Run(q); AutoPress.Remove(q.Id); }
        Check(!AutoPress.Get(bystander.Id).On && AutoPress.StateOf(bystander.Id).Contains("1분에"), "1분에 " + AutoPressLimits.BurstCount + "번 → 모두 멈춤 (" + AutoPress.StateOf(bystander.Id) + ")");
        var st = Rule("없는창zz", "다음");
        Check(AutoPress.StopAll("⛔ 시험 멈춤") == 1 && !AutoPress.Get(st.Id).On, "모두 멈춤 버튼은 켜진 조건을 끄고 파일에도 꺼진 채 저장");
        AutoPress.Reload();
        Check(!AutoPress.Get(st.Id).On, "다시 읽어도 꺼져 있음");
        Point cur2; GetCursorPos(out cur2);
        Check(cur2 == cur0, "시험 내내 마우스 커서 그대로 (" + cur0 + " → " + cur2 + ")");
    }

    // ───── 화면 글자 · 아니면 · 🧪 시험 모드 ─────
    static void WordAndTest(List<string> notes, Point cur0)
    {
        AutoPress.ResetForTest();
        foreach (var x in AutoPress.Snapshot()) AutoPress.Remove(x.Id);
        var spots = new List<Rectangle>();
        AutoPress.ShowSpot = delegate (Rectangle q) { lock (spots) spots.Add(q); };
        DateTime clock = DateTime.Now; AutoPress.Now = delegate { return clock; };
        try
        {
            // 🧪 시험 모드: 찾아도 안 누르고 기록·알림·자리 표시만
            int okBefore = okA, nBefore = notes.Count;
            var t1 = Rule("가짜 업무창", "확인"); t1 = AutoPress.Get(t1.Id); t1.Test = true; AutoPress.Put(t1);
            string ts = Run(t1); Thread.Sleep(400);
            string log = AutoPress.LastLog(3);
            Check(ts.StartsWith("🧪") && ts.Contains("누를 뻔") && okA == okBefore && AutoPress.Get(t1.Id).On && AutoPress.Get(t1.Id).Count == 0, "🧪 시험 모드: 찾아도 안 누르고 켜진 채 (" + ts + ")");
            Check(log.Contains("누를 뻔") && spots.Count == 1 && spots[0].Contains(ptOkA) && notes.Count == nBefore + 1 && notes[notes.Count - 1].Contains("시험"), "🧪 누를 뻔한 곳 기록·빨간 테두리 자리·알림 1개 (" + (spots.Count > 0 ? spots[0].ToString() : "없음") + ")");
            Check(Run(t1) == "(null)" && spots.Count == 1, "🧪 같은 규칙은 " + AutoPress.TestQuietSec + "초 안에 다시 안 알림");
            clock = clock.AddSeconds(AutoPress.TestQuietSec + 1);
            Check(Run(t1).StartsWith("🧪") && okA == okBefore, "🧪 " + AutoPress.TestQuietSec + "초 뒤 다시 ‘누를 뻔’ · 여전히 안 누름");
            var t2 = Rule("가짜 업무창", "결제하기"); t2 = AutoPress.Get(t2.Id); t2.Test = true; AutoPress.Put(t2);
            string ts2 = Run(t2);
            Check(ts2.StartsWith("⛔") && spots.Count == 2, "🧪 시험 모드에서도 막는 목록은 그대로 (" + ts2 + ")");
            AutoPress.Remove(t1.Id); AutoPress.Remove(t2.Id);

            // 화면 글자(UI 이름): 버튼 ‘진행’ 하나 → 진짜 누르기 모드에서 배경 누르기
            int g0 = goG;
            var w1 = WordRule("글자창 AP", "진행", false);
            string ws1 = Run(w1);
            Check(ws1.StartsWith("✅") && WaitFor(delegate { return goG == g0 + 1; }, 2000), "화면 글자 ‘진행’(UI 이름) → 배경 누르기 (" + ws1 + ")");
            var w2 = WordRule("가짜 업무창", "다음", false);
            string ws2 = Run(w2); Thread.Sleep(200);
            Check(ws2.StartsWith("🤔") && next == 0, "화면 글자 ‘다음’ 2개 → 안 누름 (" + ws2 + ")");

            // 화면 글자(Windows 글자 인식): 그림으로만 그린 ‘계속하기’ (UI 이름 없음)
            var w3 = WordRule("그림글자 AP", "계속하기", true);
            string ws3 = Run(w3);
            bool ocrOk = ws3.StartsWith("🧪");
            Console.WriteLine("  (글자 인식 결과: " + ws3 + ")");
            Check(ocrOk && paintClicks == 0 && spots.Count == 3 && Rectangle.Inflate(paintBox, 8, 8).Contains(spots[2]), "Windows 글자 인식으로 그림 글자 ‘계속하기’ 찾음 → 🧪 자리 표시만 (" + (spots.Count > 2 ? spots[2].ToString() : "-") + " / 그림 " + paintBox + ")");
            var w4 = WordRule("그림결제 AP", "계속", true);
            string ws4 = Run(w4);
            Check(ws4.StartsWith("⛔") && spots.Count == 3, "글자 인식으로 찾은 줄에 ‘결제’가 있으면 막음 (" + ws4 + ")");
            var w5 = WordRule("그림글자 AP", "계속하기", false); 
            string ws5 = Run(w5); Point cur1; GetCursorPos(out cur1);
            Check(ws5.Contains("배경 누르기가 안 되는") && paintClicks == 0 && cur1 == cur0, "그림 글자는 배경 누르기가 안 되고 진짜 클릭 꺼짐 → 안 누르고 커서 그대로 (" + ws5 + ")");
            foreach (var x in new[] { w1, w2, w3, w4, w5 }) AutoPress.Remove(x.Id);

            // 아니면: 5초 안에 A 가 없으면 B
            int ok0 = okA;
            var e1 = WordRule("가짜 업무창", "없는글자", false); e1 = AutoPress.Get(e1.Id); e1.ElseMode = 2; e1.ElseText = "확인"; e1.ElseWait = 5; AutoPress.Put(e1);
            string es1 = Run(e1);
            clock = clock.AddSeconds(2); string es2 = Run(e1);
            Check(es1.StartsWith("⏳") && es1.Contains("5초") && es2.Contains("3초") && okA == ok0, "아니면: 기다리는 동안 ‘⏳ n초 남음’ 표시 · 안 누름 (" + es1 + " / " + es2 + ")");
            clock = clock.AddSeconds(4); string es3 = Run(e1);
            Check(es3.StartsWith("✅") && es3.Contains("아니면") && WaitFor(delegate { return okA == ok0 + 1; }, 2000), "아니면: 5초 지나도 A 가 없으면 ‘확인’(B)을 누름 (" + es3 + ")");
            AutoPress.Remove(e1.Id);
            var e2 = WordRule("가짜 업무창", "다음", false); e2 = AutoPress.Get(e2.Id); e2.ElseMode = 2; e2.ElseText = "확인"; e2.ElseWait = 3; AutoPress.Put(e2);
            Run(e2); clock = clock.AddSeconds(5); string es4 = Run(e2);
            Check(es4.StartsWith("🤔") && okA == ok0 + 1, "아니면: A 가 2개라 확실하지 않으면 B 로도 안 넘어감 (" + es4 + ")");
            AutoPress.Remove(e2.Id);
            var e3 = WordRule("가짜 업무창", "없는글자", false); e3 = AutoPress.Get(e3.Id); e3.ElseMode = 2; e3.ElseText = "결제하기"; e3.ElseWait = 3; AutoPress.Put(e3);
            Run(e3); clock = clock.AddSeconds(5); string es5 = Run(e3);
            Check(es5.StartsWith("⛔") && pay == 0, "아니면 쪽 B 도 막는 목록 적용 (‘결제하기’) (" + es5 + ")");
            AutoPress.Remove(e3.Id);
            int n0 = notes.Count;
            var e4 = WordRule("가짜 업무창", "없는글자", false); e4 = AutoPress.Get(e4.Id); e4.ElseMode = 1; e4.ElseWait = 3; AutoPress.Put(e4);
            Run(e4); clock = clock.AddSeconds(4); string es6 = Run(e4); string es7 = Run(e4);
            Check(es6.StartsWith("🔔") && es7.StartsWith("🔔") && notes.Count == n0 + 1 && notes[notes.Count - 1].Contains("안 보였어요") && okA == ok0 + 1, "아니면 알림만: 한 번 알리고 누르지 않음 (" + es6 + ")");
            AutoPress.Remove(e4.Id);
            var e5 = WordRule("없는창zz", "없는글자", false); e5 = AutoPress.Get(e5.Id); e5.ElseMode = 2; e5.ElseText = "확인"; e5.ElseWait = 3; AutoPress.Put(e5);
            Run(e5); clock = clock.AddSeconds(10); string es8 = Run(e5);
            Check(es8.StartsWith("🔍"), "아니면: 창이 없으면 셈을 시작하지 않음 (" + es8 + ")");
            AutoPress.Remove(e5.Id);
            var e6 = WordRule("가짜 업무창", "없는글자", true); e6 = AutoPress.Get(e6.Id); e6.ElseMode = 2; e6.ElseText = "확인"; e6.ElseWait = 3; AutoPress.Put(e6);
            Run(e6); clock = clock.AddSeconds(4); string es9 = Run(e6);
            Check(es9.StartsWith("🧪") && es9.Contains("아니면") && okA == ok0 + 1, "🧪 시험 모드면 아니면 쪽 B 도 안 누름 (" + es9 + ")");
            AutoPress.Remove(e6.Id);
        }
        finally { AutoPress.Now = delegate { return DateTime.Now; }; AutoPress.ShowSpot = delegate { }; }
    }

    static void Screens()
    {
        try
        {
            var r = new AutoPressRule { Name = "작업 끝 ‘확인’", WinKey = "업무 프로그램", Proc = "work", Text = "확인", Once = false, GapSec = 60, EndAt = DateTime.Now.AddHours(3), Count = 4, LastAt = DateTime.Now.AddMinutes(-3) };
            AutoPress.Put(r);
            AutoPress.Put(new AutoPressRule { Name = "다음 버튼", WinKey = "문서 창", Find = AutoPressRule.FindWord, Text = "다음", ElseMode = 2, ElseText = "확인", ElseWait = 5 });
            Console.WriteLine("·목록 창 만들기"); Console.Out.Flush();
            using (var f = new AutoPressForm(delegate { return new string[10]; }))
            {
                Soft.Skin(f);
                f.StartPosition = FormStartPosition.Manual; f.Location = new Point(10, 10);
                f.Show(); Application.DoEvents(); Thread.Sleep(300); Application.DoEvents();
                Console.WriteLine("·목록 창 보임"); Console.Out.Flush();
                Save(f, "buttonwatch_list");
                Check(f.Text == "조건 자동 누르기", "목록 창이 가짜 자료로 열림");
                Check(AutoPress.Get(r.Id).On, "목록 창을 열어도 켜진 조건이 저절로 꺼지지 않음");
                var lv = FindList(f); var item = lv == null ? null : lv.Items.Cast<ListViewItem>().FirstOrDefault(x => (x.Tag as string) == r.Id);
                if (item != null) { item.Checked = false; Application.DoEvents(); Thread.Sleep(100); Application.DoEvents(); }
                Check(item != null && !AutoPress.Get(r.Id).On, "목록에서 체크를 끄면 그 조건이 꺼짐");
                var back2 = AutoPress.Get(r.Id); back2.On = true; AutoPress.Put(back2);
            }
            Console.WriteLine("·고치기 창 만들기"); Console.Out.Flush();
            using (var e = new AutoPressEditForm(r, null, new[] { "보고서 저장", "", "", "", "", "", "", "", "", "" }))
            {
                Soft.Skin(e);
                e.StartPosition = FormStartPosition.Manual; e.Location = new Point(10, 10);
                e.Show(); Application.DoEvents(); Thread.Sleep(300); Application.DoEvents();
                Save(e, "buttonwatch_edit");
                var bad = r.Copy(); bad.Text = "결제하기";
                Check(e.Check(bad) != null && e.Check(r) == null, "고치기 창: ‘결제하기’ 글자는 저장 거절 · 평범한 건 통과");
                var b2 = r.Copy(); b2.ElseMode = 2; b2.ElseText = "삭제";
                var b3 = r.Copy(); b3.ElseMode = 2; b3.ElseText = "";
                var b4 = r.Copy(); b4.ElseMode = 2; b4.ElseText = "확인";
                var b5 = r.Copy(); b5.ElseMode = 2; b5.ElseText = "건너뛰기";
                Check(e.Check(b2) != null && e.Check(b3) != null && e.Check(b4) != null && e.Check(b5) == null, "고치기 창: 아니면 쪽 ‘삭제’·빈 칸·같은 단어는 거절 · ‘건너뛰기’는 통과");
            }
            var w = new AutoPressRule { Name = "다음 누르기", WinKey = "문서 창", Find = AutoPressRule.FindWord, Text = "다음", ElseMode = 2, ElseText = "확인", ElseWait = 5 };
            int asked = 0; bool answer = false;
            AutoPressEditForm.ConfirmReal = delegate { asked++; return answer; };
            using (var e = new AutoPressEditForm(w, null, new string[10]))
            {
                Soft.Skin(e);
                e.StartPosition = FormStartPosition.Manual; e.Location = new Point(10, 10);
                e.Show(); Application.DoEvents(); Thread.Sleep(300); Application.DoEvents();
                Save(e, "buttonwatch_edit_word");
                var tb = FindCheck(e, "시험 모드");
                var sent = FindLabel(e, "보이면 누르고");
                Check(sent != null && sent.Text.StartsWith("‘다음’이 보이면 누르고, 5초 안에 없으면 ‘확인’을 눌러요"), "고치기 창 한 줄 요약: " + (sent == null ? "없음" : sent.Text));
                tb.Checked = false; Application.DoEvents();
                Check(asked == 1 && tb.Checked, "시험 모드 끄기 → 한 번 더 묻고, ‘아니요’면 시험 모드 그대로");
                answer = true; tb.Checked = false; Application.DoEvents();
                Check(asked == 2 && !tb.Checked && sent.Text.IndexOf("시험 모드") < 0, "‘예’면 진짜 누르기로 바뀜");
            }
            AutoPressEditForm.ConfirmReal = delegate { return false; };
        }
        catch (Exception ex) { fails++; Console.WriteLine("FAIL 화면 시험 " + ex); }
    }

    static CheckBox FindCheck(Control c, string start) { foreach (Control k in c.Controls) { if (k is CheckBox && k.Text.StartsWith(start)) return (CheckBox)k; var x = FindCheck(k, start); if (x != null) return x; } return null; }
    static Label FindLabel(Control c, string part) { foreach (Control k in c.Controls) { if (k is Label && k.Text.Contains(part)) return (Label)k; var x = FindLabel(k, part); if (x != null) return x; } return null; }
    static ListView FindList(Control c) { foreach (Control k in c.Controls) { if (k is ListView) return (ListView)k; var x = FindList(k); if (x != null) return x; } return null; }

    static void Save(Form f, string name)
    {
        using (var b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, f.Width, f.Height)); b.Save(Path.Combine(outDir, name + ".png")); }
    }
}
