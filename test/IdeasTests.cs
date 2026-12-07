// 12/7 아이디어 묶음 시험: 숨은 데스크톱에서 가짜 화면·가짜 창만 씀(진짜 마우스·키보드 입력 없음)
// 결과: test\ideas-results.log
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using CheokCheok;

internal static class IdeasTests
{
    static int fails, passes;
    static void Check(bool ok, string name) { Console.WriteLine((ok ? "PASS " : "FAIL ") + name); Console.Out.Flush(); if (ok) passes++; else fails++; }
    static void Note(string s) { Console.WriteLine("  · " + s); Console.Out.Flush(); }
    static string tmp, root;

    [STAThread]
    static int Main(string[] args)
    {
        root = Path.GetDirectoryName(AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'));
        string logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ideas-results.log");
        tmp = Path.Combine(Path.GetTempPath(), "cheok_ideas_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmp);
        using (var file = new StreamWriter(logPath, false, new UTF8Encoding(true)))
        {
            Console.SetOut(file);
            try
            {
                Store.Dir = tmp; Store.AppDir = tmp; Store.Init();
                Application.EnableVisualStyles();
                try { Theme.Load(); } catch { }
                Store.SetBool("매크로사람우선", false);
                Formats();
                Speed();
                Tables();
                Xlsx();
                Finder();
                FinderRun();
                Engine();
                ListEnd();
                Screens();
                Schedule();
                Motions();
                SafeConfirm();
            }
            catch (Exception ex) { fails++; Console.WriteLine("FAIL 예외: " + ex); }
            finally
            {
                Console.WriteLine("== 통과 " + passes + " · 실패 " + fails);
                try { string el = Path.Combine(tmp, "error.log"); if (File.Exists(el)) Console.WriteLine("-- error.log --\r\n" + File.ReadAllText(el)); } catch { }
                try { Directory.Delete(tmp, true); } catch { }
            }
        }
        return fails == 0 ? 0 : 1;
    }

    // ───── ② 저장 모양 · 옛 파일 호환 ─────
    static void Formats()
    {
        string[] old = {
            "500\tT\t안녕하세요", "0\tM\t120\t340\tldown\t0", "35\tM\t120\t340\tlup\t0", "15\tK\t65\t30\t0\tdown", "15\tK\t65\t30\t0\tup",
            "200\tC\t67\t2", "1000\tW\t0", "300\tF\t다음\t10", "100\tM\t10\t20\tlclick\t1" };
        bool allSame = true; int loaded = 0;
        foreach (string line in old)
        {
            MacroStep s = MacroStep.Load(line);
            if (s == null) { Note("옛 줄 못 읽음: " + line); allSame = false; continue; }
            loaded++;
            if (s.Save() != line) { Note("저장이 달라짐: [" + line + "] → [" + s.Save() + "]"); allSame = false; }
            if (s.Repeat != 1) allSame = false;
        }
        Check(allSame && loaded == old.Length, "② 옛 모양 동작 " + old.Length + "종이 그대로 열리고 똑같이 저장돼요(횟수 1)");

        // 횟수 붙은 새 줄
        var t = MacroStep.Load("500\tT\t안녕");
        t.Repeat = 3;
        string saved = t.Save();
        MacroStep back = MacroStep.Load(saved);
        Check(saved.EndsWith("\t*3") && back != null && back.Repeat == 3 && back.Text == "안녕", "② 횟수 3은 줄 끝 \\t*3 으로만 붙고 다시 읽혀요");
        var click = MacroStep.Load("100\tM\t10\t20\tlclick\t1"); click.Repeat = 5;
        MacroStep clickBack = MacroStep.Load(click.Save());
        Check(clickBack != null && clickBack.Repeat == 5 && clickBack.Act == "lclick" && clickBack.X == 10, "② 클릭 동작 횟수 저장·읽기");
        var down = MacroStep.Load("0\tM\t120\t340\tldown\t0"); down.Repeat = 4;
        Check(down.Save() == "0\tM\t120\t340\tldown\t0", "② 마우스 누름/뗌 동작은 횟수가 있어도 저장 안 해요(짝이 깨지지 않게)");
        // 옛 프로그램이 새 줄을 읽는 방식(필드 수만 보고 앞 칸만 씀)과 같은지: 앞 칸이 그대로인지
        string[] parts = saved.Split('\t');
        Check(parts.Length == 4 && parts[0] == "500" && parts[1] == "T" && parts[2] == "안녕", "② 새 줄의 앞 3칸은 옛 모양 그대로(옛 프로그램은 뒤 칸을 무시)");
        // 그림 동작
        var img = new MacroStep { Act = "img", Word = "확인단추", Acc = 85, Area = "r:10,20,300,200", Data = 7, Miss = 1, Wait = 250 };
        img.Repeat = 2;
        string il = img.Save();
        MacroStep ib = MacroStep.Load(il);
        Check(ib != null && ib.Act == "img" && ib.Word == "확인단추" && ib.Acc == 85 && ib.Area == "r:10,20,300,200" && ib.Data == 7 && ib.Miss == 1 && ib.Repeat == 2 && ib.Wait == 250, "③ 그림 동작 저장·읽기(" + il.Replace("\t", "⇥") + ")");
        Check(MacroStep.Load("0\tI\t\t10\t90\tfront\t0") == null && MacroStep.Load("0\tI\tx\t10") == null, "③ 이상한 그림 줄은 건너뛰어요(null)");
        var weird = MacroStep.Load("0\tI\t글자\t9999\t5\tbad\t7");
        Check(weird != null && weird.Data == 600 && weird.Acc == 70 && weird.Area == "front" && weird.Miss == 0, "③ 범위를 벗어난 값은 안전한 값으로 고쳐 읽어요");

        // 매크로 목록 파일(옛 8칸 줄 → 읽고 → 다시 저장해도 같은 글)
        Directory.CreateDirectory(Path.Combine(tmp, "매크로"));
        string meta = "# 매크로 목록 (자리=이름<탭>반복<탭>속도<탭>반복 사이 쉼ms<탭>단축키<탭>마우스 버튼<탭>반복 방식<탭>앱 이름). 동작은 매크로 폴더에 있어요.\r\n"
            + "M1=인사\t3\t2\t700\tCtrl+Alt+K\t0\t3\tnotepad.exe\r\nM2=\t1\t1\t500\t\t0\t0\t\r\n";
        File.WriteAllText(Path.Combine(tmp, "매크로.txt"), meta, new UTF8Encoding(true));
        var book = new MacroBook();
        book.Load();
        Check(book.Items[0].Name == "인사" && book.Items[0].Repeat == 3 && book.Items[0].Speed == "2" && book.Items[0].Gap == 700 && !book.Items[0].HasList, "⑪ 옛 매크로 목록 줄을 그대로 읽어요(연결 안 함)");
        book.SaveMeta();
        string[] before = File.ReadAllLines(Path.Combine(tmp, "매크로.txt"), Encoding.UTF8).Skip(1).Take(2).ToArray();
        string[] expect = meta.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(2).ToArray();
        Check(before.SequenceEqual(expect), "⑪ 목록 안 쓰는 매크로의 저장 줄은 옛 모양과 글자까지 같아요");
        book.Items[0].ListFile = "C:\\x\\명단.xlsx"; book.Items[0].ListSheet = "시트1"; book.Items[0].ListHeader = false; book.Items[0].ListEmpty = 1;
        book.SaveMeta();
        var book2 = new MacroBook(); book2.Load();
        Macro m0 = book2.Items[0];
        Check(m0.HasList && m0.ListFile == "C:\\x\\명단.xlsx" && m0.ListSheet == "시트1" && !m0.ListHeader && m0.ListEmpty == 1 && m0.AppName == "notepad.exe", "⑪ 목록 연결 설정이 저장·읽기돼요");
        string metaLine = File.ReadAllLines(Path.Combine(tmp, "매크로.txt"), Encoding.UTF8)[1];
        Check(metaLine.Split('\t').Take(8).SequenceEqual(expect[0].Split('\t')), "⑪ 목록 칸은 8칸 뒤에만 붙어요(옛 프로그램은 앞 8칸만 읽음)");

        // 동작 파일 통째 왕복(옛 줄 + 새 줄)
        book2.Items[1].Steps = old.Select(l => MacroStep.Load(l)).ToList();
        book2.Items[1].Steps[0].Repeat = 2;
        book2.SaveSteps(1);
        var book3 = new MacroBook(); book3.Load();
        Check(book3.Items[1].Steps.Count == old.Length && book3.Items[1].Steps[0].Repeat == 2 && book3.Items[1].Steps[1].Save() == old[1], "② 동작 파일 왕복(횟수 2 + 옛 줄 그대로)");
        // 가져오기·내보내기 묶음(PackageMacros 가 쓰는 줄 모양)에서도 줄 수가 같아요
        var lines = File.ReadAllLines(Path.Combine(tmp, "매크로", "M2.txt"), Encoding.UTF8);
        Check(lines.Length == old.Length, "② 동작 파일 줄 수 그대로");
    }

    // ───── ⑫ 빠르기 ─────
    static void Speed()
    {
        Check(MacroSpeed.Scale(1000, false, 1, 30) == 1000, "⑫ 보통(1배)은 녹화 그대로");
        Check(MacroSpeed.Scale(1000, false, 2, 30) == 500, "⑫ 빠르게(2배) 대기 1000→500");
        Check(MacroSpeed.Scale(40, false, 4, 30) == 30, "⑫ 아주 빠르게도 하한 30ms 밑으론 안 줄어요(40→30)");
        Check(MacroSpeed.Scale(20, false, 4, 30) == 20, "⑫ 원래 하한보다 짧은 대기는 그대로(20→20, 늘리지 않음)");
        Check(MacroSpeed.Scale(1000, false, 0.5, 30) == 2000, "⑫ 아주 느리게(0.5) 1000→2000");
        Check(MacroSpeed.Scale(1000, true, 4, 30) == 1000 && MacroSpeed.Scale(1000, true, 2, 30) == 1000, "⑫ '기다리기' 동작은 빠르게 해도 안 줄어요");
        Check(MacroSpeed.Scale(1000, true, 0.5, 30) == 2000, "⑫ '기다리기' 동작은 느리게 하면 같이 늘어요");
        Check(MacroSpeed.Scale(1000, false, 0, 30) == 15 && MacroSpeed.Scale(1000, true, 0, 30) == 1000, "⑫ 기다림 없이(0): 일반 15ms · 기다리기는 그대로(옛 동작)");
        Check(MacroSpeed.Scale(0, false, 0.5, 30) == 0, "⑫ 대기 0은 늘 0");
        Check(MacroSpeed.StopOf("0.5") == 0 && MacroSpeed.StopOf("1") == 2 && MacroSpeed.StopOf("2") == 4 && MacroSpeed.StopOf("4") == 5 && MacroSpeed.StopOf("0") == 6 && MacroSpeed.StopOf("망가진값") == 2,
            "⑫ 옛 빠르기 값(0.5·1·2·4·0)이 슬라이더 자리에 맞게 읽혀요");
        Check(MacroSpeed.Values.Length == MacroSpeed.Labels.Length, "⑫ 슬라이더 칸 수와 안내 글 수가 같아요");
    }

    // ───── ⑪ 표 읽기 ─────
    static void Tables()
    {
        string err;
        string csv = Path.Combine(tmp, "t1.csv");
        File.WriteAllText(csv, "이름,전화,메모\r\n김철수,010-1111-2222,\"줄\n바꿈, 쉼표\"\r\n,,\r\n이영희,010-3333-4444,끝\r\n", new UTF8Encoding(true));
        MacroTable t = MacroTable.Read(csv, "", true, out err);
        Check(t != null && t.Columns.SequenceEqual(new[] { "이름", "전화", "메모" }) && t.Rows.Count == 3, "⑪ CSV(UTF-8·따옴표·줄바꿈) 읽기: 열 3 · 줄 3 (" + err + ")");
        Check(t != null && t.Rows[0][2] == "줄\n바꿈, 쉼표", "⑪ 따옴표 안의 줄바꿈·쉼표 보존");
        Check(t != null && t.IsEmptyRow(1) && !t.IsEmptyRow(0), "⑪ 빈 줄 찾기");
        Check(t != null && t.Apply("{이름}님 {전화} 줄{번호}/{줄수} {{끝}}", 0, 1) == "김철수님 010-1111-2222 줄1/3 {끝}", "⑪ {열이름}·{번호}·{줄수}·{{ }} 바꾸기: " + (t != null ? t.Apply("{이름}님 {전화} 줄{번호}/{줄수} {{끝}}", 0, 1) : ""));
        Check(t != null && t.Apply("{A}-{b}", 2, 3) == "이영희-010-3333-4444", "⑪ 열 글자({A}·{b})로도 읽어요");
        var unknown = t.UnknownNames("{이름} {없는열} {번호}");
        Check(unknown.Count == 1 && unknown[0] == "없는열", "⑪ 없는 열 이름 미리 알려줘요");
        Check(t.BadValue(0, t.UsedColumns(new[] { "{이름}" })) == null && t.IsEmptyRow(1), "⑪ 값이 있는 줄은 문제 없음 · 빈 줄은 IsEmptyRow 로 구분");
        var longRow = new MacroTable(); longRow.Columns.Add("긴칸"); longRow.Rows.Add(new[] { new string('가', 5000) });
        Check(longRow.BadValue(0, new List<int> { 0 }) != null, "⑪ 너무 긴 값은 쓸 수 없는 줄로 알려줘요");

        string cp949 = Path.Combine(tmp, "t2.csv");
        File.WriteAllBytes(cp949, Encoding.GetEncoding(949).GetBytes("이름;나이\r\n홍길동;30\r\n"));
        MacroTable t2 = MacroTable.Read(cp949, "", true, out err);
        Check(t2 != null && t2.Columns[0] == "이름" && t2.Rows[0][0] == "홍길동" && t2.Columns.Count == 2, "⑪ CP949 + 세미콜론 구분 자동 인식 (" + err + ")");
        string tab = Path.Combine(tmp, "t3.txt");
        File.WriteAllText(tab, "A1\tB1\r\nA2\tB2", new UTF8Encoding(false));
        MacroTable t3 = MacroTable.Read(tab, "", false, out err);
        Check(t3 != null && t3.Rows.Count == 2 && t3.Columns[0] == "A" && t3.Rows[0][1] == "B1", "⑪ 탭 표 + 첫 줄 이름 아님: 열 A·B");
        Check(MacroTable.Read(Path.Combine(tmp, "없는파일.csv"), "", true, out err) == null && !string.IsNullOrEmpty(err), "⑪ 없는 파일은 이유와 함께 거절");
        string empty = Path.Combine(tmp, "t4.csv"); File.WriteAllText(empty, "");
        MacroTable t4 = MacroTable.Read(empty, "", true, out err);
        Check(t4 == null || t4.Rows.Count == 0, "⑪ 빈 파일은 줄 0개로 거절/처리");
        // 원본 읽기 전용: 읽은 뒤 파일 시각·내용이 그대로
        DateTime stamp = File.GetLastWriteTimeUtc(csv); byte[] bytes = File.ReadAllBytes(csv);
        MacroTable.Read(csv, "", true, out err);
        Check(File.GetLastWriteTimeUtc(csv) == stamp && File.ReadAllBytes(csv).SequenceEqual(bytes), "⑪ 원본 파일은 읽기만 해요(시각·내용 그대로)");
        // 잠긴 파일(다른 프로그램이 열어 둔 엑셀)도 읽혀야
        using (var lockFs = new FileStream(csv, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            MacroTable locked = MacroTable.Read(csv, "", true, out err);
            Check(locked != null && locked.Rows.Count == 3, "⑪ 다른 프로그램이 연 파일도 읽어요");
        }
        // 이어하기 기록
        MacroListProgress.Save(3, 5); Check(MacroListProgress.Next(3) == 5 && MacroListProgress.Next(4) == 1, "⑪ 다음 시작 줄 기록(자리별)");
        MacroListProgress.Save(3, 1); Check(MacroListProgress.Next(3) == 1, "⑪ '처음부터' = 기록 지우기");
    }

    static string Cell(string r, string text) { return "<c r=\"" + r + "\" t=\"inlineStr\"><is><t>" + text + "</t></is></c>"; }

    static void Xlsx()
    {
        string path = Path.Combine(tmp, "명단.xlsx");
        using (var fs = new FileStream(path, FileMode.Create))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            Action<string, string> add = delegate(string name, string body)
            {
                var e = zip.CreateEntry(name);
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(body);
            };
            add("[Content_Types].xml", "<?xml version=\"1.0\"?><Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"/>");
            add("xl/workbook.xml", "<?xml version=\"1.0\"?><workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\"><sheets><sheet name=\"명단\" sheetId=\"1\" r:id=\"rId1\"/><sheet name=\"두번째\" sheetId=\"2\" r:id=\"rId2\"/></sheets></workbook>");
            add("xl/_rels/workbook.xml.rels", "<?xml version=\"1.0\"?><Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"rId1\" Type=\"x/worksheet\" Target=\"worksheets/sheet1.xml\"/><Relationship Id=\"rId2\" Type=\"x/worksheet\" Target=\"worksheets/sheet2.xml\"/></Relationships>");
            add("xl/sharedStrings.xml", "<?xml version=\"1.0\"?><sst xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" count=\"5\" uniqueCount=\"5\"><si><t>이름</t></si><si><t>입사일</t></si><si><t>금액</t></si><si><t>김철수</t></si><si><r><t>이</t></r><r><t>영희</t></r></si></sst>");
            add("xl/styles.xml", "<?xml version=\"1.0\"?><styleSheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><cellXfs count=\"2\"><xf numFmtId=\"0\"/><xf numFmtId=\"14\"/></cellXfs></styleSheet>");
            add("xl/worksheets/sheet1.xml", "<?xml version=\"1.0\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData>"
                + "<row r=\"1\"><c r=\"A1\" t=\"s\"><v>0</v></c><c r=\"B1\" t=\"s\"><v>1</v></c><c r=\"C1\" t=\"s\"><v>2</v></c></row>"
                + "<row r=\"2\"><c r=\"A2\" t=\"s\"><v>3</v></c><c r=\"B2\" s=\"1\"><v>45000</v></c><c r=\"C2\"><f>1000*3</f><v>3000</v></c></row>"
                + "<row r=\"4\"><c r=\"A4\" t=\"s\"><v>4</v></c><c r=\"C4\" t=\"e\"><v>#N/A</v></c></row>"
                + "</sheetData></worksheet>");
            add("xl/worksheets/sheet2.xml", "<?xml version=\"1.0\"?><worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData><row r=\"1\">" + Cell("A1", "열") + "</row><row r=\"2\">" + Cell("A2", "둘째값") + "</row></sheetData></worksheet>");
        }
        string err;
        var names = XlsxReader.SheetNames(path);
        Check(names.Count == 2 && names[0] == "명단" && names[1] == "두번째", "⑪ 엑셀 시트 이름 읽기");
        MacroTable t = MacroTable.Read(path, "명단", true, out err);
        Check(t != null && t.Columns.SequenceEqual(new[] { "이름", "입사일", "금액" }), "⑪ 엑셀 첫 시트 열 이름 (" + err + ")");
        Check(t != null && t.Rows.Count == 3, "⑪ 엑셀 줄 수: 빈 줄 포함 3 (행 1건 건너뜀) — 실제 " + (t == null ? -1 : t.Rows.Count));
        if (t != null && t.Rows.Count >= 3)
        {
            Check(t.Rows[0][0] == "김철수" && t.Rows[0][2] == "3000", "⑪ 공유 문자열·수식 저장값(1000*3=3000)");
            Check(t.Rows[0][1] == "2023-03-15" || t.Rows[0][1].StartsWith("2023-03-15"), "⑪ 날짜 칸(45000)은 날짜 글자로: " + t.Rows[0][1]);
            Check(t.IsEmptyRow(1), "⑪ 비어 있는 3번째 행은 빈 줄");
            Check(t.Rows[2][0] == "이영희", "⑪ 서식 조각이 나뉜 글(이+영희) 이어 붙임");
            Check(t.BadValue(2, new List<int> { 2 }) != null, "⑪ 오류 값(#N/A) 칸은 쓸 수 없는 값으로 알려줘요");
        }
        MacroTable t2 = MacroTable.Read(path, "두번째", true, out err);
        Check(t2 != null && t2.Rows.Count == 1 && t2.Rows[0][0] == "둘째값", "⑪ 다른 시트 고르기(inlineStr)");
        Check(MacroTable.Read(path, "없는시트", true, out err) == null, "⑪ 없는 시트는 거절");
        // 엑셀이 연 채로도 읽기
        using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            Check(MacroTable.Read(path, "명단", true, out err) != null, "⑪ 엑셀 파일이 열려 있어도 읽어요");
        // 망가진 파일
        string bad = Path.Combine(tmp, "깨짐.xlsx"); File.WriteAllText(bad, "이건 zip이 아니에요");
        Check(MacroTable.Read(bad, "", true, out err) == null && !string.IsNullOrEmpty(err), "⑪ 망가진 xlsx는 이유와 함께 거절(" + err + ")");
    }

    // ───── ③ 그림 찾기(가짜 화면) ─────
    static Bitmap MakeScreen(int w, int h, int seed)
    {
        var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var rnd = new Random(seed);
        using (Graphics g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.FromArgb(235, 238, 242));
            using (var f = new Font("Malgun Gothic", 10f))
                for (int i = 0; i < 120; i++)
                {
                    var r = new Rectangle(rnd.Next(0, w - 120), rnd.Next(0, h - 40), rnd.Next(40, 120), rnd.Next(20, 40));
                    using (var br = new SolidBrush(Color.FromArgb(rnd.Next(120, 255), rnd.Next(120, 255), rnd.Next(120, 255)))) g.FillRectangle(br, r);
                    g.DrawRectangle(Pens.Gray, r);
                    g.DrawString("항목 " + rnd.Next(1000), f, Brushes.Black, r.X + 3, r.Y + 3);
                }
        }
        return bmp;
    }

    static Bitmap MakeButton(string text, int w, int h, Color fill)
    {
        var b = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        using (Graphics g = Graphics.FromImage(b))
        using (var f = new Font("Malgun Gothic", 10f, FontStyle.Bold))
        {
            g.Clear(fill);
            g.DrawRectangle(Pens.DarkSlateGray, 0, 0, w - 1, h - 1);
            g.DrawString(text, f, Brushes.White, 6, (h - 18) / 2);
        }
        return b;
    }

    static void Paste(Bitmap screen, Bitmap piece, int x, int y)
    {
        using (Graphics g = Graphics.FromImage(screen)) g.DrawImageUnscaled(piece, x, y);
    }

    static ImageFind.Hit Find(Bitmap screen, Bitmap tpl, double acc)
    {
        int iw, ih, tw, th;
        byte[] ig = ImageFind.Gray(screen, out iw, out ih), tg = ImageFind.Gray(tpl, out tw, out th);
        return ImageFind.Locate(ig, iw, ih, tg, tw, th, acc, null);
    }

    static void Finder()
    {
        // 큰 단추(60x30) · 작은 단추(26x22) 를 가짜 화면 곳곳(모든 위치 나머지 0~7)에 놓고 정확히 찾는지
        Bitmap decoy = MakeButton("취소", 60, 30, Color.FromArgb(150, 50, 50));
        foreach (int[] size in new[] { new[] { 60, 30 }, new[] { 26, 22 }, new[] { 120, 44 } })
        {
            using (Bitmap target = MakeButton("확인", size[0], size[1], Color.FromArgb(30, 110, 200)))
            {
                int ok = 0, total = 0, worst = 0;
                var sw = Stopwatch.StartNew(); long maxMs = 0;
                for (int dx = 0; dx < 8; dx++)
                    for (int dy = 0; dy < 4; dy++)
                    {
                        using (Bitmap screen = MakeScreen(1280, 720, 7 + dx * 4 + dy))
                        {
                            int bx = 300 + dx, by = 200 + dy * 3 + dx;
                            Paste(screen, decoy, 700 + dx, 120 + dy);
                            Paste(screen, target, bx, by);
                            long t0 = sw.ElapsedMilliseconds;
                            ImageFind.Hit h = Find(screen, target, 0.9);
                            maxMs = Math.Max(maxMs, sw.ElapsedMilliseconds - t0);
                            total++;
                            if (h != null && Math.Abs(h.TopLeft.X - bx) <= 1 && Math.Abs(h.TopLeft.Y - by) <= 1) ok++;
                            else if (h != null) worst = Math.Max(worst, Math.Abs(h.TopLeft.X - bx) + Math.Abs(h.TopLeft.Y - by));
                        }
                    }
                Check(ok == total, "③ 단추 " + size[0] + "x" + size[1] + " 를 위치 " + total + "곳(모든 나머지)에서 ±1px로 찾음: " + ok + "/" + total + " · 가장 느린 1280x720 한 번 " + maxMs + "ms");
            }
        }

        // 없는 그림은 안 찾고, 밝기가 달라져도 모양이 같으면 찾고, 비슷하지만 다른 글자는 낮은 점수
        using (Bitmap screen = MakeScreen(1280, 720, 99))
        using (Bitmap target = MakeButton("확인", 60, 30, Color.FromArgb(30, 110, 200)))
        {
            Check(Find(screen, target, 0.9) == null, "③ 화면에 없는 그림은 못 찾았다고 해요(엉뚱한 곳 안 누름)");
            Paste(screen, MakeButton("취소", 60, 30, Color.FromArgb(30, 110, 200)), 400, 300);
            ImageFind.Hit h = Find(screen, target, 0.9);
            Check(h == null, "③ 색은 같고 글자만 다른 단추('취소')를 '확인'으로 착각하지 않아요" + (h == null ? "" : " (점수 " + h.Score.ToString("0.00") + ")"));
            // 밝기 바꾸기
            using (Bitmap dim = new Bitmap(60, 30, PixelFormat.Format32bppArgb))
            {
                for (int y = 0; y < 30; y++) for (int x = 0; x < 60; x++) { Color c = target.GetPixel(x, y); dim.SetPixel(x, y, Color.FromArgb(Math.Min(255, c.R + 25), Math.Min(255, c.G + 25), Math.Min(255, c.B + 25))); }
                Paste(screen, dim, 900, 500);
                ImageFind.Hit h2 = Find(screen, target, 0.9);
                Check(h2 != null && Math.Abs(h2.TopLeft.X - 900) <= 1 && Math.Abs(h2.TopLeft.Y - 500) <= 1, "③ 밝기가 조금 달라진 같은 단추도 찾아요" + (h2 == null ? " (못 찾음)" : ""));
            }
        }

        // 속도: 1920x1080 큰 화면 · 작은 그림
        using (Bitmap big = MakeScreen(1920, 1080, 5))
        using (Bitmap small = MakeButton("저장", 40, 24, Color.FromArgb(20, 140, 90)))
        using (Bitmap mid = MakeButton("다음 단계", 110, 36, Color.FromArgb(120, 60, 170)))
        {
            Paste(big, small, 1500, 900); Paste(big, mid, 321, 777);
            var sw = Stopwatch.StartNew();
            ImageFind.Hit a = Find(big, small, 0.9); long ta = sw.ElapsedMilliseconds; sw.Restart();
            ImageFind.Hit b = Find(big, mid, 0.9); long tb = sw.ElapsedMilliseconds; sw.Restart();
            Check(a != null && a.TopLeft.X == 1500 && b != null && b.TopLeft.Y == 777, "③ 1920x1080 전체 화면에서 찾음 (40x24: " + ta + "ms · 110x36: " + tb + "ms)");
            Note("1920x1080 한 번 훑기 시간: 작은 그림 " + ta + "ms · 중간 그림 " + tb + "ms (범위를 좁히면 훨씬 빨라져요)");
            Check(ta < 3000 && tb < 3000, "③ 전체 화면 한 번 훑기 3초 안");
            // 범위를 좁히면
            using (Bitmap crop = big.Clone(new Rectangle(1400, 800, 400, 250), PixelFormat.Format32bppArgb))
            {
                sw.Restart(); ImageFind.Hit c = Find(crop, small, 0.9); long tc = sw.ElapsedMilliseconds;
                Check(c != null && c.TopLeft.X == 100 && c.TopLeft.Y == 100, "③ 좁힌 범위(400x250)에서 찾기 " + tc + "ms");
            }
            // 취소: 바로 멈춤
            int iw, ih, tw, th; byte[] ig = ImageFind.Gray(big, out iw, out ih), tg = ImageFind.Gray(mid, out tw, out th);
            var stopAt = Stopwatch.StartNew();
            ImageFind.Hit cancelled = ImageFind.Locate(ig, iw, ih, tg, tw, th, 0.9, delegate { return stopAt.ElapsedMilliseconds > 30; });
            long took = stopAt.ElapsedMilliseconds;
            Check(cancelled == null && took < 400, "③ 훑는 중 멈춤 신호가 오면 바로 멈춰요(" + took + "ms)");
        }
        decoy.Dispose();
    }

    // ───── ③ 한 단계 실행(가짜 화면 · 가짜 앞 창) ─────
    static void FinderRun()
    {
        Rectangle virt = SystemInformation.VirtualScreen;
        Note("숨은 화면 크기 " + virt.Width + "x" + virt.Height);
        using (Bitmap screen = MakeScreen(virt.Width, virt.Height, 3))
        using (Bitmap target = MakeButton("확인", 60, 30, Color.FromArgb(30, 110, 200)))
        {
            int bx = Math.Min(virt.Width - 100, 220), by = Math.Min(virt.Height - 60, 140);
            Paste(screen, target, bx, by);
            string why;
            string saved = ImageFind.Save(target, "시험_확인", out why);
            Check(saved == "시험_확인" && ImageFind.Exists("시험_확인") && ImageFind.Names().Contains("시험_확인"), "③ 그림 저장·목록 (" + why + ")");
            using (var one = new Bitmap(10, 10)) { using (Graphics g = Graphics.FromImage(one)) g.Clear(Color.White); string w2; Check(ImageFind.Save(one, "단색", out w2) == null && w2 != null, "③ 한 가지 색뿐인 그림은 등록 거절: " + w2); }
            using (var tiny = new Bitmap(4, 4)) { string w3; Check(ImageFind.Save(tiny, "작음", out w3) == null, "③ 너무 작은 그림 거절"); }

            var oldGrab = ImageFind.Grab; var oldFront = ImageFind.FrontWindow; var oldSafe = ImageFind.SafetyCheck;
            try
            {
                int grabs = 0;
                ImageFind.Grab = delegate(Rectangle r) { grabs++; return screen.Clone(new Rectangle(r.X - virt.X, r.Y - virt.Y, r.Width, r.Height), PixelFormat.Format32bppArgb); };
                ImageFind.FrontWindow = delegate { return new Rectangle(virt.X + 100, virt.Y + 60, virt.Width - 200, virt.Height - 120); };
                ImageFind.SafetyCheck = delegate(Point p) { return null; };
                var step = new MacroStep { Act = "img", Word = "시험_확인", Acc = 90, Area = "front", Data = 0, Miss = 0 };
                bool miss; Point clicked = Point.Empty; int clicks = 0;
                string said = ImageFind.Run(step, delegate { return false; }, delegate { return true; }, delegate(Point p) { clicked = p; clicks++; }, out miss);
                Check(said.StartsWith("✅") && !miss && clicks == 1 && Math.Abs(clicked.X - (virt.X + bx + 30)) <= 1 && Math.Abs(clicked.Y - (virt.Y + by + 15)) <= 1, "③ 맨 앞 창 범위에서 찾아 가운데를 한 번 클릭: " + said);
                // 범위 밖이면 못 찾음 → 건너뜀
                step.Area = "r:" + (virt.X + bx + 100) + "," + (virt.Y + 0) + ",300," + Math.Min(100, by + 10);
                clicks = 0;
                var sw = Stopwatch.StartNew();
                said = ImageFind.Run(step, delegate { return false; }, delegate { return true; }, delegate(Point p) { clicks++; }, out miss);
                Check(miss && clicks == 0 && said.StartsWith("⏱") && sw.ElapsedMilliseconds < 1500, "③ 시간 0(한 번만): 안 보이면 바로 건너뜀(miss) " + sw.ElapsedMilliseconds + "ms");
                // 기다리다 나타나기: 1초 뒤 화면에 단추가 생김
                Rectangle area2 = new Rectangle(virt.X + bx - 40, virt.Y + by - 40, 200, 120);
                step.Area = ImageFind.RectText(area2); step.Data = 5;
                Bitmap blank = MakeScreen(virt.Width, virt.Height, 55);
                DateTime appearAt = DateTime.Now.AddMilliseconds(1200);
                ImageFind.Grab = delegate(Rectangle r)
                {
                    Bitmap src = DateTime.Now >= appearAt ? screen : blank;
                    return src.Clone(new Rectangle(r.X - virt.X, r.Y - virt.Y, r.Width, r.Height), PixelFormat.Format32bppArgb);
                };
                clicks = 0; sw.Restart();
                said = ImageFind.Run(step, delegate { return false; }, delegate { return true; }, delegate(Point p) { clicks++; }, out miss);
                Check(said.StartsWith("✅") && clicks == 1 && sw.ElapsedMilliseconds >= 1000 && sw.ElapsedMilliseconds < 3500, "③ 나타날 때까지 기다렸다가 클릭 (" + sw.ElapsedMilliseconds + "ms)");
                // 한도 시간 안에 안 나타남
                ImageFind.Grab = delegate(Rectangle r) { return blank.Clone(new Rectangle(r.X - virt.X, r.Y - virt.Y, r.Width, r.Height), PixelFormat.Format32bppArgb); };
                step.Data = 2; clicks = 0; sw.Restart();
                said = ImageFind.Run(step, delegate { return false; }, delegate { return true; }, delegate(Point p) { clicks++; }, out miss);
                Check(miss && clicks == 0 && sw.ElapsedMilliseconds >= 1900 && sw.ElapsedMilliseconds < 4000, "③ 한도(2초) 안에 못 찾으면 건너뜀(miss) " + sw.ElapsedMilliseconds + "ms");
                // 기다리는 중 멈춤 키
                step.Data = 30; sw.Restart();
                var stopTimer = Stopwatch.StartNew();
                said = ImageFind.Run(step, delegate { return stopTimer.ElapsedMilliseconds > 400; }, delegate { return true; }, delegate(Point p) { clicks++; }, out miss);
                Check(sw.ElapsedMilliseconds < 1200 && said.StartsWith("⏹"), "③ 기다리는 중 멈춤 신호에 바로 멈춤(" + sw.ElapsedMilliseconds + "ms 만에)");
                // 사람이 쓰는 중이면 누르지 않고 기다림
                ImageFind.Grab = delegate(Rectangle r) { return screen.Clone(new Rectangle(r.X - virt.X, r.Y - virt.Y, r.Width, r.Height), PixelFormat.Format32bppArgb); };
                step.Data = 3; clicks = 0; sw.Restart();
                bool humanBusy = true; var busyTimer = Stopwatch.StartNew();
                said = ImageFind.Run(step, delegate { return false; }, delegate { if (busyTimer.ElapsedMilliseconds > 800) humanBusy = false; return !humanBusy; }, delegate(Point p) { clicks++; }, out miss);
                Check(clicks == 1 && sw.ElapsedMilliseconds >= 700, "③ 사람이 쓰는 중이면 손 뗄 때까지 기다렸다 클릭(" + sw.ElapsedMilliseconds + "ms)");
                // 위험한 창
                ImageFind.SafetyCheck = delegate(Point p) { return "⛔ 시험: 결제 창"; };
                clicks = 0; step.Data = 0;
                said = ImageFind.Run(step, delegate { return false; }, delegate { return true; }, delegate(Point p) { clicks++; }, out miss);
                Check(clicks == 0 && said.StartsWith("⛔"), "③ 결제·보안 창으로 보이면 안 눌러요: " + said);
                ImageFind.SafetyCheck = delegate(Point p) { return null; };
                // 그림 파일이 사라짐
                step.Word = "없는그림"; step.Data = 0;
                said = ImageFind.Run(step, delegate { return false; }, delegate { return true; }, delegate(Point p) { clicks++; }, out miss);
                Check(miss && said.StartsWith("⚠"), "③ 등록한 그림 파일이 없으면 miss + 안내: " + said);
                // 편집 창 '지금 찾아보기'
                Rectangle spot;
                string tryText = ImageFind.TryOnce("시험_확인", 90, "screen", out spot);
                Check(!spot.IsEmpty && Math.Abs(spot.X - (virt.X + bx)) <= 1 && tryText.Contains("찾았어요"), "③ '지금 찾아보기' 결과·자리 표시: " + tryText);
                blank.Dispose();
            }
            finally { ImageFind.Grab = oldGrab; ImageFind.FrontWindow = oldFront; ImageFind.SafetyCheck = oldSafe; }
        }
    }

    // ───── 엔진: 목록 반복 · 횟수 · 빠르기(숨은 데스크톱의 가짜 입력칸에 실제로 타자) ─────
    static void Engine()
    {
        using (var form = new Form { Width = 500, Height = 300, StartPosition = FormStartPosition.Manual, Location = new Point(10, 10), ShowInTaskbar = false })
        {
            var box = new TextBox { Multiline = true, Dock = DockStyle.Fill, AcceptsReturn = true };
            form.Controls.Add(box);
            form.Show(); form.Activate(); box.Focus();
            Pump(300);
            Sender.TextTest = delegate(char c) { lock (sink) sink.Append(c); };
            var engine = new MacroEngine();
            Store.Set("매크로최소간격", "0");

            // 1) 횟수: "A" 를 3번
            var m = new Macro { Name = "횟수시험", Speed = "0" };
            m.Steps.Add(new MacroStep { Text = "A", Repeat = 3 });
            m.Steps.Add(new MacroStep { Text = "-" });
            Reset();
            RunAndWait(engine, m, form, "횟수시험");
            Check(Typed() == "AAA-", "② 동작 횟수 3: 입력창에 'AAA-' → 실제 '" + Typed() + "'");

            // 2) 목록(CSV) : 이름 3줄 중 가운데 빈 줄 건너뛰기
            string csv = Path.Combine(tmp, "run1.csv");
            File.WriteAllText(csv, "이름,과\r\n가나,1\r\n,\r\n다라,2\r\n", new UTF8Encoding(true));
            var m2 = new Macro { Name = "목록시험", Speed = "0", ListFile = csv, ListHeader = true, ListEmpty = 0, Slot = 4 };
            m2.Steps.Add(new MacroStep { Text = "[{이름}/{과}/{번호}]" });
            MacroListProgress.Save(4, 1);
            Reset();
            RunAndWait(engine, m2, form, "목록시험");
            Check(Typed() == "[가나/1/1][다라/2/3]", "⑪ 목록 3줄(빈 줄 1개 건너뜀): " + Typed());
            Check(MacroListProgress.Next(4) == 1, "⑪ 끝까지 다 돌면 다음엔 처음부터(기록 지움)");

            // 3) 멈추기 정책 + 이어하기
            var m3 = new Macro { Name = "멈춤시험", Speed = "0", ListFile = csv, ListHeader = true, ListEmpty = 1, Slot = 5 };
            m3.Steps.Add(new MacroStep { Text = "<{이름}>" });
            MacroListProgress.Save(5, 1);
            Reset();
            RunAndWait(engine, m3, form, "멈춤시험");
            Check(Typed() == "<가나>" && MacroListProgress.Next(5) == 2, "⑪ 빈 줄에서 멈추기: 첫 줄만 입력 · 다음 시작 줄 기록=" + MacroListProgress.Next(5) + " (" + Typed() + ")");
            // 사용자가 파일의 빈 줄을 채웠다고 하고 이어하기
            File.WriteAllText(csv, "이름,과\r\n가나,1\r\n마바,9\r\n다라,2\r\n", new UTF8Encoding(true));
            Reset();
            RunAndWait(engine, m3, form, "멈춤시험");
            Check(Typed() == "<마바><다라>", "⑪ 이어하기: 2번째 줄부터 계속 → " + Typed());

            // 4) 목록에 없는 열 이름이면 시작 안 함
            var m4 = new Macro { Name = "열없음", Speed = "0", ListFile = csv, ListHeader = true, Slot = 6 };
            m4.Steps.Add(new MacroStep { Text = "{없는열}" });
            Reset();
            engine.Play(m4, "열없음", form);
            Pump(400);
            Check(!engine.Playing && Typed() == "", "⑪ 없는 열 이름({없는열})이면 아무것도 입력하지 않고 시작 안 함");

            // 5) 파일이 사라지면 시작 안 함
            var m5 = new Macro { Name = "파일없음", Speed = "0", ListFile = Path.Combine(tmp, "없어졌어요.csv"), Slot = 7 };
            m5.Steps.Add(new MacroStep { Text = "x" });
            engine.Play(m5, "파일없음", form); Pump(400);
            Check(!engine.Playing && Typed() == "", "⑪ 목록 파일이 없으면 시작 안 함");

            // 6) 빠르기: 대기 600ms × 2번(첫 대기+둘째 대기). 보통 vs 아주 빠르게 vs 느리게
            Func<string, long> Timed = delegate(string speed)
            {
                var mm = new Macro { Name = "빠르기" + speed, Speed = speed };
                mm.Steps.Add(new MacroStep { Text = "a", Wait = 600 });
                mm.Steps.Add(new MacroStep { Text = "b", Wait = 600 });
                Reset();
                var sw = Stopwatch.StartNew();
                RunAndWait(engine, mm, form, "빠르기");
                return sw.ElapsedMilliseconds;
            };
            long normal = Timed("1"), fast = Timed("4"), slow = Timed("0.5");
            Note("빠르기 시간: 보통 " + normal + "ms · 4배 " + fast + "ms · 0.5배 " + slow + "ms");
            Check(normal > 1000 && normal < 1900, "⑫ 보통(1배) 대기 1200ms 쯤: " + normal);
            Check(fast < normal * 0.55 && fast >= 250, "⑫ 4배 빠르게: 약 300ms(하한 30ms 이상): " + fast);
            Check(slow > normal * 1.7, "⑫ 0.5배(느리게): 약 2400ms: " + slow);

            // 7) 멈춤 키: 그림 기다리는 도중·횟수 반복 도중 바로 멈춤
            var mStop = new Macro { Name = "멈춤", Speed = "1" };
            mStop.Steps.Add(new MacroStep { Text = "z", Repeat = 5000, Wait = 20 });
            Reset();
            engine.Play(mStop, "멈춤", form);
            Pump(500);
            var sw2 = Stopwatch.StartNew();
            engine.Stop();
            while (engine.Playing && sw2.ElapsedMilliseconds < 3000) Pump(20);
            int typed = Typed().Length;
            Check(!engine.Playing && sw2.ElapsedMilliseconds < 700 && typed > 5 && typed < 5000, "② 횟수 5000짜리도 멈춤을 누르면 " + sw2.ElapsedMilliseconds + "ms 만에 멈춤(입력된 글자 " + typed + "개)");

            // 8) 그림 단계가 엔진에서 가짜 화면으로 돌아가고 멈추기 정책이 먹음
            Rectangle virt = SystemInformation.VirtualScreen;
            var oldGrab = ImageFind.Grab; var oldSafe = ImageFind.SafetyCheck; var oldFront = ImageFind.FrontWindow;
            try
            {
                using (Bitmap blank = MakeScreen(virt.Width, virt.Height, 8))
                {
                    ImageFind.Grab = delegate(Rectangle r) { return blank.Clone(new Rectangle(r.X - virt.X, r.Y - virt.Y, r.Width, r.Height), PixelFormat.Format32bppArgb); };
                    ImageFind.SafetyCheck = delegate(Point p) { return null; };
                    ImageFind.FrontWindow = delegate { return virt; };
                    var mi = new Macro { Name = "그림멈춤", Speed = "4" };
                    mi.Steps.Add(new MacroStep { Act = "img", Word = "시험_확인", Acc = 90, Area = "screen", Data = 0, Miss = 1 });
                    mi.Steps.Add(new MacroStep { Text = "NO" });
                    Reset();
                    RunAndWait(engine, mi, form, "그림멈춤");
                    Check(Typed() == "", "③ 못 찾으면 '매크로 멈추기'로 정한 그림 단계: 뒤 동작(NO)이 실행되지 않음 → '" + Typed() + "'");
                    mi.Steps[0].Miss = 0;
                    Reset();
                    RunAndWait(engine, mi, form, "그림건너뜀");
                    Check(Typed() == "NO", "③ 못 찾으면 '건너뛰고 계속': 뒤 동작이 실행됨 → '" + Typed() + "'");
                }
            }
            finally { ImageFind.Grab = oldGrab; ImageFind.SafetyCheck = oldSafe; ImageFind.FrontWindow = oldFront; }
            string logFile = Path.Combine(tmp, "매크로실행기록.txt");
            if (File.Exists(logFile)) foreach (string l in File.ReadAllLines(logFile, Encoding.UTF8).Reverse().Take(8).Reverse()) Note("기록: " + l);
        }
    }


    // ───── 화면(창) 시험: 숨은 데스크톱에서 창을 만들어 단추·칸을 직접 눌러 봄 ─────
    static List<T> All<T>(Control root) where T : Control
    {
        var res = new List<T>();
        foreach (Control c in root.Controls) { if (c is T) res.Add((T)c); res.AddRange(All<T>(c)); }
        return res;
    }
    static Button Btn(Control root, string text) { return All<Button>(root).FirstOrDefault(b => b.Text == text); }
    static T Field<T>(object o, string name) where T : class
    {
        var f = o.GetType().GetField(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
        return f == null ? null : f.GetValue(o) as T;
    }

    static void Screens()
    {
        // 편집 창: 시간·횟수 적용 · 순서 · 삭제 · 복제 · 되돌리기
        var m = new Macro { Name = "화면시험", Speed = "1" };
        m.Steps.Add(new MacroStep { Text = "하나", Wait = 100 });
        m.Steps.Add(new MacroStep { Text = "둘", Wait = 200 });
        m.Steps.Add(new MacroStep { Text = "셋", Wait = 300 });
        using (var f = new MacroEditForm(m, 0))
        {
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(20, 20);
            f.Show(); Pump(300);
            ListView list = Field<ListView>(f, "list");
            NumericUpDown qw = Field<NumericUpDown>(f, "quickWait"), qr = Field<NumericUpDown>(f, "quickRepeat");
            Button undo = Btn(f, "되돌리기");
            Check(list != null && list.Items.Count == 3 && qw != null && qr != null && undo != null, "② 편집 창이 열리고 표·시간칸·횟수칸·되돌리기 단추가 있어요");
            Check(undo != null && !undo.Enabled, "② 처음엔 되돌릴 게 없어서 '되돌리기'가 꺼져 있어요");
            Check(list.Columns.Count >= 5, "② 표에 열 " + list.Columns.Count + "개(번호·동작·내용·시간·횟수…)");
            list.Items[1].Selected = true; Pump(100);
            Check(qw.Enabled && qw.Value == 200 && qr.Enabled, "② 한 줄을 고르면 시간(200)·횟수 칸이 켜지고 값이 보여요");
            qr.Value = 4; Btn(f, "횟수 적용").PerformClick(); Pump(100);
            Check(f.Steps[1].Repeat == 4 && list.Items[1].SubItems[list.Columns.Count - 1].Text == "4", "② 횟수 4 적용 → 동작 · 표에 반영");
            qw.Value = 750; Btn(f, "시간 적용").PerformClick(); Pump(100);
            Check(f.Steps[1].Wait == 750, "② 시간 750ms 적용");
            Check(undo.Enabled, "② 바꾸고 나면 '되돌리기'가 켜져요");
            list.Items[1].Selected = true; Btn(f, "위로").PerformClick(); Pump(100);
            Check(f.Steps[0].Text == "둘" && f.Steps[1].Text == "하나", "② 위로: 둘이 맨 앞으로");
            Btn(f, "복제").PerformClick(); Pump(100);
            Check(f.Steps.Count == 4 && f.Steps[1].Text == "둘" && f.Steps[1].Repeat == 4, "② 복제: 4개가 되고 복사본도 횟수 4");
            list.SelectedIndices.Clear(); list.Items[1].Selected = true; Btn(f, "지우기").PerformClick(); Pump(100);
            Check(f.Steps.Count == 3, "② 삭제: 3개");
            Btn(f, "되돌리기").PerformClick(); Pump(100);
            Check(f.Steps.Count == 4, "② 되돌리기 1번: 삭제 취소(4개)");
            Btn(f, "되돌리기").PerformClick(); Pump(100);
            Check(f.Steps.Count == 3 && f.Steps[0].Text == "둘", "② 되돌리기 2번: 복제 취소(3개)");
            Btn(f, "되돌리기").PerformClick(); Pump(100);
            Check(f.Steps[0].Text == "하나", "② 되돌리기 3번: 위로 취소 → 하나가 다시 맨 앞 (" + f.Steps[0].Text + ")");
            Btn(f, "되돌리기").PerformClick(); Btn(f, "되돌리기").PerformClick(); Pump(100);
            Check(f.Steps[1].Wait == 200 && f.Steps[1].Repeat == 1, "② 되돌리기로 시간·횟수도 처음대로 (" + f.Steps[1].Wait + "ms · ×" + f.Steps[1].Repeat + ")");
            Check(!Btn(f, "되돌리기").Enabled, "② 다 되돌리면 단추가 다시 꺼져요");
            // 마우스 누름/뗌에는 횟수 적용 안 됨
            f.Steps.Add(MacroStep.Load("0\tM\t5\t5\tldown\t0"));
            f.Close();
        }

        // 그림 단계 창
        using (var f = new MacroStepForm("그림 보이면 클릭", new MacroStep { Act = "img", Word = "시험_확인", Acc = 80, Area = "screen", Data = 3, Miss = 1 }))
        {
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(40, 40);
            f.Show(); Pump(300);
            var combos = All<ComboBox>(f); var nums = All<NumericUpDown>(f);
            Check(combos.Count >= 3 && nums.Count >= 3 && All<PictureBox>(f).Count == 1, "③ 그림 단계 창: 그림 고르기·범위·못 찾을 때 칸 + 정확도·기다릴 시간 칸 + 미리보기");
            Check(Btn(f, "화면에서 그림 따기") != null || All<Button>(f).Any(b => b.Text.Contains("따기") || b.Text.Contains("찍")), "③ 그림 따기 단추가 있어요");
            Check(All<Button>(f).Any(b => b.Text.Contains("찾아보기")), "③ '지금 찾아보기' 단추가 있어요");
            f.Close();
        }
        // 설명(툴팁) 글이 있는지: 그림 단계 창
        using (var f = new MacroStepForm("그림 보이면 클릭", null))
        {
            ToolTip tt = Field<ToolTip>(f, "tips");
            int tipped = 0, total = 0;
            foreach (Control c in All<Control>(f))
                if (c is ComboBox || c is NumericUpDown || c is Button) { total++; if (!string.IsNullOrEmpty(tt.GetToolTip(c))) tipped++; else Note("설명 없음: " + c.GetType().Name + " '" + c.Text + "' " + c.AccessibleName); }
            Check(tt != null && tipped >= total - 2 && tipped >= 6, "③ 그림 단계 창의 칸·단추에 쉬운 설명(마우스 올리면): " + tipped + "/" + total);
            f.Dispose();
        }

        // 목록 연결 창
        using (var f = new MacroListForm(new Macro { Name = "목록창", Slot = 3 }, 3))
        {
            f.StartPosition = FormStartPosition.Manual; f.Location = new Point(60, 60);
            f.Show(); Pump(300);
            Check(f.File == "" && f.Header && (f.OnEmpty == 0 || f.OnEmpty == 1), "⑪ 목록 연결 창이 열리고 처음 값은 비어 있어요 (첫 줄=이름 켜짐)");
            Check(All<Button>(f).Any(b => b.Text.Contains("파일 고르기")) && All<Button>(f).Any(b => b.Text.Contains("붙여넣기")) && All<Button>(f).Any(b => b.Text == "연결"), "⑪ 파일 고르기·붙여넣기·연결 단추");
            f.Close();
        }

        // 처음 안내: 6번째 쪽 = 추천 설정
        foreach (string k in new[] { "매크로사람우선", "매크로창없으면멈춤", "클립보드되돌리기", "문장입력상태맞춤", "기록자동정리", "매크로미리보기" }) Store.SetBool(k, false);
        using (var w = new WelcomeForm())
        {
            w.StartPosition = FormStartPosition.Manual; w.Location = new Point(80, 80);
            w.Show(); Pump(300);
            Button next = Btn(w, "다음 →");
            for (int i = 0; i < 5 && next != null; i++) { next.PerformClick(); Pump(60); }
            Button apply = Btn(w, "추천대로 켜기 ✓"), later = Btn(w, "나중에");
            Check(apply != null && later != null, "⑩ 6번째 쪽에 [추천대로 켜기]·[나중에] 단추");
            var checks = All<CheckBox>(w);
            Check(checks.Count == 6 && checks.Count(c => c.Checked) == 5, "⑩ 추천 설정 6개 중 5개가 처음부터 체크(매크로 미리보기는 꺼 둠): " + checks.Count + "개 · 체크 " + checks.Count(c => c.Checked));
            ToolTip tt = Field<ToolTip>(w, "tips");
            var whyLabels = All<Label>(w).Where(l => l.Text.Length > 15 && l.Bounds.Width > 100 && l.Parent != w).ToList();
            Check(whyLabels.Count >= 6, "⑩ 각 설정 밑에 한 줄 '왜' 설명이 있어요: " + whyLabels.Count + "줄");
            apply.PerformClick(); Pump(200);
            Check(Store.GetBool("매크로사람우선", false) && Store.GetBool("클립보드되돌리기", false) && Store.GetBool("기록자동정리", false) && !Store.GetBool("매크로미리보기", false), "⑩ [추천대로 켜기] → 체크한 5개가 켜지고 미리보기는 그대로 꺼짐");
        }
        // [나중에]는 아무것도 안 바꿈
        foreach (string k in new[] { "매크로사람우선", "클립보드되돌리기" }) Store.SetBool(k, false);
        using (var w = new WelcomeForm())
        {
            w.StartPosition = FormStartPosition.Manual; w.Location = new Point(80, 80);
            w.Show(); Pump(200);
            Button next = Btn(w, "다음 →");
            for (int i = 0; i < 5 && next != null; i++) { next.PerformClick(); Pump(60); }
            Btn(w, "나중에").PerformClick(); Pump(100);
            Check(!Store.GetBool("매크로사람우선", false) && !Store.GetBool("클립보드되돌리기", false), "⑩ [나중에]를 누르면 설정을 하나도 안 바꿔요");
        }
    }


    // ───── ⑤ 예약 다듬기 ─────
    static void Schedule()
    {
        DateTime now = new DateTime(2026, 12, 7, 9, 0, 0);
        var plan = new MacroSchedule { Slot = 2, Days = 127, Next = new DateTime(2026, 12, 7, 18, 30, 0), Enabled = true };
        string on = MacroSchedule.DetailLine(plan, now);
        Check(on.Contains("매일") && on.Contains("18:30") && on.Contains("남은 시간 9시간 30분"), "⑤ 켜진 예약 줄: 어느 매크로·반복·다음 시각·남은 시간 → " + on);
        plan.Enabled = false;
        string off = MacroSchedule.DetailLine(plan, now);
        Check(off.StartsWith("예약 꺼짐") && off.Contains("예약 켜기"), "⑤ 꺼 둔 예약은 '꺼짐'과 다시 켜는 법을 알려줘요 → " + off);
        Check(MacroSchedule.DetailLine(null, now) == "예약 없음", "⑤ 예약이 없으면 '예약 없음'");
        Check(new MacroSchedule { Days = 0 }.Describe() == "한 번" && new MacroSchedule { Days = 2 | 8 }.Describe() == "매주 월수", "⑤ 반복 설명 '한 번'·'매주 월수'");
        var rt = MacroSchedule.Parse(plan.Serialize());
        Check(rt != null && !rt.Enabled && rt.Slot == 2 && rt.Days == 127, "⑤ 꺼짐 상태 저장·읽기");
        Check(MacroSchedule.StatusLine(new MacroSchedule { Slot = 0, Days = 0, Next = now.AddMinutes(5), Enabled = true }, now).StartsWith("다음 알림 09:05"), "⑤ 기존 상태줄(StatusLine) 글은 그대로");
    }

    // ───── 고침1: 목록 끝 · 누르고 있는 동안/토글/계속/한 단계씩 모드에서도 예외 없이 끝나요 ─────
    static void ListEnd()
    {
        using (var form = new Form { Width = 500, Height = 300, StartPosition = FormStartPosition.Manual, Location = new Point(10, 10), ShowInTaskbar = false })
        {
            var box = new TextBox { Multiline = true, Dock = DockStyle.Fill, AcceptsReturn = true };
            form.Controls.Add(box);
            form.Show(); form.Activate(); box.Focus();
            Pump(300);
            Sender.TextTest = delegate(char c) { lock (sink) sink.Append(c); };
            var engine = new MacroEngine();
            Store.Set("매크로최소간격", "0");
            string errLog = Path.Combine(tmp, "error.log");
            string full = Path.Combine(tmp, "end_full.csv"), blank = Path.Combine(tmp, "end_blank.csv");
            File.WriteAllText(full, "이름\r\n가\r\n나\r\n다\r\n", new UTF8Encoding(true));
            File.WriteAllText(blank, "이름\r\n가\r\n\r\n다\r\n", new UTF8Encoding(true));
            string[] names = { "누르는동안", "토글", "계속(0)", "횟수10" };
            int slot = 20;
            foreach (string csv in new[] { full, blank })
            {
                bool hasBlank = csv == blank;
                string want = hasBlank ? "[가][다]" : "[가][나][다]";
                for (int k = 0; k < 4; k++)
                {
                    var m = new Macro { Name = names[k], Speed = "0", ListFile = csv, ListHeader = true, ListEmpty = 0, Slot = slot++ };
                    m.Steps.Add(new MacroStep { Text = "[{이름}]" });
                    var press = new MacroTriggers.Press();
                    if (k == 0) m.Mode = MacroRepeatMode.WhileHeld;
                    else if (k == 1) m.Mode = MacroRepeatMode.Toggle;
                    else { m.Mode = MacroRepeatMode.Count; m.Repeat = k == 2 ? 0 : 10; }
                    long errBefore = File.Exists(errLog) ? new FileInfo(errLog).Length : 0;
                    Reset();
                    engine.Play(m, names[k], form, k == 0 ? press : null);
                    var sw = Stopwatch.StartNew();
                    Pump(150);
                    while (engine.Playing && sw.ElapsedMilliseconds < 5000) Pump(20);
                    bool endedByItself = !engine.Playing;
                    if (!endedByItself) { press.Released = true; engine.Stop(); Pump(500); }
                    Pump(250);
                    string err = File.Exists(errLog) ? File.ReadAllText(errLog) : "";
                    err = err.Length >= errBefore ? err.Substring((int)errBefore) : err;
                    bool noCrash = err.IndexOf("실패", StringComparison.Ordinal) < 0 && err.IndexOf("Exception", StringComparison.Ordinal) < 0;
                    Check(endedByItself && Typed() == want && noCrash, "고침1 목록 " + (hasBlank ? "(빈 줄 섞임) " : "(3줄) ") + names[k] + ": 스스로 끝남=" + endedByItself + " · 입력 '" + Typed() + "' · 예외 없음=" + noCrash);
                }
                // 한 단계씩 모드: 한 줄만 처리하고 끝(남은 줄 수를 넘지 않음)
                Store.SetBool("매크로단계실행", true);
                var ms = new Macro { Name = "단계", Speed = "0", ListFile = csv, ListHeader = true, ListEmpty = 0, Slot = slot++ };
                ms.Steps.Add(new MacroStep { Text = "[{이름}]" });
                long errB = File.Exists(errLog) ? new FileInfo(errLog).Length : 0;
                Reset();
                engine.Play(ms, "단계", form);
                var sw2 = Stopwatch.StartNew();
                while (engine.Playing && sw2.ElapsedMilliseconds < 5000) { engine.NextStep(); Pump(30); }
                bool ended = !engine.Playing;
                if (!ended) { engine.Stop(); Pump(500); }
                Store.SetBool("매크로단계실행", false);
                Pump(250);
                string e2 = File.Exists(errLog) ? File.ReadAllText(errLog) : "";
                e2 = e2.Length >= errB ? e2.Substring((int)errB) : e2;
                Check(ended && Typed() == "[가]" && e2.IndexOf("실패", StringComparison.Ordinal) < 0, "고침1 목록 한 단계씩: 끝남=" + ended + " · 입력 '" + Typed() + "'");
            }
            // 줄이 0개인 목록(제목 줄만)도 무한 반복 모드에서 바로 끝남
            string none = Path.Combine(tmp, "end_none.csv");
            File.WriteAllText(none, "이름\r\n", new UTF8Encoding(true));
            var mz = new Macro { Name = "빈목록", Speed = "0", Mode = MacroRepeatMode.WhileHeld, ListFile = none, ListHeader = true, Slot = slot++ };
            mz.Steps.Add(new MacroStep { Text = "x" });
            var pz = new MacroTriggers.Press();
            Reset();
            engine.Play(mz, "빈목록", form, pz);
            var sw3 = Stopwatch.StartNew(); Pump(150);
            while (engine.Playing && sw3.ElapsedMilliseconds < 5000) Pump(20);
            bool z = !engine.Playing; if (!z) { pz.Released = true; engine.Stop(); Pump(500); }
            Check(z, "고침1 줄이 0개인 목록 + 누르는 동안: 스스로 끝남=" + z + " · 입력 '" + Typed() + "'");
            // MacroTable 세 함수 범위 검사
            string er;
            MacroTable t = MacroTable.Read(full, "", true, out er);
            Check(t.IsEmptyRow(99) && t.IsEmptyRow(-1) && t.BadValue(99, new List<int> { 0 }) == null && t.Apply("{이름}", 99, 100) == "{이름}" && t.Apply("{이름}", -1, 0) == "{이름}", "고침1 MacroTable 범위 밖(99·-1)은 예외 없이 빈 줄·문제없음·원문 그대로");
            Sender.TextTest = null;
        }
    }

    // ───── 12/7 C안 움직임: 시계 1개 · 움직일 때만 ─────
    // C안 규칙 3: 지우기·덮어쓰기 확인 창은 부르는 곳이 '예'를 기본으로 줘도 Enter·처음 초점이 안전한 쪽
    static void SafeConfirm()
    {
        foreach (string q in new[] { "‘보기’ 조건을 지울까요?", "녹화한 것을 버릴까요?", "이 매크로를 비울까요?",
            "이 자리에 있던 매크로를 새로 녹화한 걸로 바꿀까요?", "3장이 휴지통으로 갑니다.\n\n이렇게 할까요?" })
            using (Form f = SkinBox.Build(q, "시험", MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1))
            {
                var enter = f.AcceptButton as Button;
                Check(enter != null && enter.DialogResult == DialogResult.No && f.ActiveControl == enter, "위험 확인 창 Enter=아니요: " + q.Split('\n')[0]);
            }
        using (Form f = SkinBox.Build("이제 이 규칙이 진짜로 누르게 할까요?", "시험", MessageBoxButtons.YesNo, MessageBoxDefaultButton.Button1))
            Check(((Button)f.AcceptButton).DialogResult == DialogResult.Yes, "보통 확인 창은 부르는 곳이 준 기본값 그대로");
    }

    static void Motions()
    {
        Store.SetBool("움직임.전체", true);
        foreach (var e in Motion.Effects) Store.SetBool("움직임." + e.Id, true);
        Store.Set("움직임.빠르기", "보통");
        Motion.Apply();
        var busy = Anim.Busy; Anim.Busy = null;
        using (var f = new Form { Size = new Size(320, 220), Text = "motion" })
        {
            // 앞 시험이 띄운 알림은 닫고 시계가 쉴 때부터 셈
            foreach (var old in Application.OpenForms.OfType<Toast>().ToArray()) old.Close();
            f.Show(); Pump(600);
            float last = -1f; int ends = 0;
            if (Motion.WindowsAllows)
            {
                Anim.Run(f, "slide", 150, t => last = t, () => ends++);
                bool started = Anim.Running && Anim.Active == 1;
                Anim.Run(f, "slide", 150, t => last = t, () => ends++);
                bool replaced = Anim.Active == 1;
                Pump(600);
                Check(started && replaced && !Anim.Running && Anim.Active == 0 && last == 1f && ends == 1, "움직임: 움직일 때만 시계 1개 · 같은 열쇠는 바꿔치기 · 끝나면 없어짐 (시작=" + started + " 바꿔치기=" + replaced + " last=" + last + " ends=" + ends + ")");
            }
            else Note("Windows 애니메이션이 꺼져 있어 '움직이는' 확인은 건너뜀");
            Store.SetBool("움직임.전체", false); Motion.Apply();
            last = -1f; Anim.Run(f, "slide", 150, t => last = t);
            Check(!Anim.Running && last == 1f, "움직임 모두 끔: 타이머 없이 바로 끝 모양");
            Check(!Motion.On("pulse"), "움직임 모두 끔: 매크로 막대 숨쉬기도 꺼짐");
            Store.SetBool("움직임.전체", true); Motion.Apply();
            Anim.Busy = () => true;
            last = -1f; Anim.Run(f, "done", 240, t => last = t);
            Check(!Anim.Running && last == 1f && (!Motion.WindowsAllows || Motion.On("pulse")), "매크로 재생 중: 새 움직임은 타이머 없음 · 숨쉬기 설정은 그대로");
            Anim.Busy = null;
            var box = new PhoneUi.ToggleBox { Text = "x", Size = new Size(200, 28) };
            var pill = PhoneUi.PillButton.Primary("저장"); pill.Top = 60;
            f.Controls.Add(box); f.Controls.Add(pill); Pump(80);
            box.Checked = true; Anim.Enter(pill);
            bool moving = Anim.Active == 2;
            Pump(450);
            Anim.Enter(pill);
            Check((moving || !Motion.WindowsAllows) && box.Knob < 0f && pill.Sheen < 0f && !Anim.Running, "토글 밀기·빛 스침: 끝나면 남는 것 없고, 0.6초 안에 다시 들어와도 안 함 (moving=" + moving + ")");

            var picker = new PickerForm("문장 고르기", i => "가짜 " + i, i => { });
            picker.Show(); Pump(600);
            Check(picker.Opacity > 0.98 && !Anim.Running, "문장 판: 나타남이 끝나면 또렷함 (불투명도 " + picker.Opacity.ToString("0.000") + ")");
            if (!picker.IsDisposed) picker.Close();

            Toast.Done("저장했어요.\n(가짜 알림)");
            Pump(600);
            var toast = Application.OpenForms.OfType<Toast>().FirstOrDefault();
            bool shown = toast != null && toast.Opacity > 0.98;
            if (toast != null) using (var bmp = new Bitmap(toast.Width, toast.Height)) { toast.DrawToBitmap(bmp, new Rectangle(0, 0, bmp.Width, bmp.Height)); bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "motion_toast.png"), ImageFormat.Png); }
            Pump(3200);
            Check(shown && Application.OpenForms.OfType<Toast>().Count() == 0 && !Anim.Running, "성공 알림: 올라와 또렷 → 스스로 사라지고 타이머 안 남음");
        }
        using (var bmp = new Bitmap(520, 60))
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(PhoneUi.Look.Ground);
            float[] at = { -1f, 0.25f, 0.5f, 0.75f };
            for (int i = 0; i < at.Length; i++)
                using (var one = new Bitmap(120, 36))
                using (var og = Graphics.FromImage(one))
                {
                    Color fill, ink, icon;
                    PhoneUi.CButton.Tones(PhoneUi.Kind.Primary, i > 0, false, true, out fill, out ink, out icon);
                    PhoneUi.CButton.Draw(og, one.Size, PhoneUi.Look.Ground, fill, ink, icon, "저장", Theme.Font(10f), "save", false, false, false, true, at[i], 60);
                    g.DrawImage(one, 8 + i * 128, 12);
                }
            bmp.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "motion_sheen.png"), ImageFormat.Png);
        }
        Anim.Busy = busy;
    }

    static StringBuilder sink = new StringBuilder();
    static void Reset() { lock (sink) sink.Length = 0; }
    static string Typed() { lock (sink) return sink.ToString(); }

    static void Pump(int ms)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < ms) { Application.DoEvents(); Thread.Sleep(5); }
    }

    static void RunAndWait(MacroEngine engine, Macro m, Form ui, string name)
    {
        engine.Play(m, name, ui);
        var sw = Stopwatch.StartNew();
        Pump(150);
        while (engine.Playing && sw.ElapsedMilliseconds < 20000) Pump(20);
        Pump(250);
    }
}
