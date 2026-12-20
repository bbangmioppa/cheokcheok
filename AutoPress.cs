// 🎯 조건 자동 누르기 — 지정한 버튼이나 글자가 화면에 보일 때 자동으로 누르는 기능
// 조건 = 어느 창(제목 낱말 + 프로그램) · 무엇을 찾나(버튼 글자 / 화면에 보이는 단어 / 버튼 모양 사진)
//        · 아니면(선택: 정한 초 안에 안 보이면 다른 단어 누르기 / 알림만) · 무엇을(누르기, 원하면 그 뒤에 매크로)
//        · 몇 번(한 번 / 계속 + 간격 + 끝 시각) · 🧪 시험 모드(새 규칙 기본: 보이면 알림·기록만, 안 누름)
// 안전: ① 커서를 안 움직이는 배경 누르기(UI Automation)가 먼저 · 진짜 클릭은 조건마다 따로 켜야 하고 사람 우선 규칙대로
//       ② 등록한 창 안에서, 그 자리에서 맨 위로 보이는 창일 때만 ③ 같은 것이 2개 이상이거나 닮은 정도가 낮으면 안 누름
//       ④ 결제·구매·송금·로그인·비밀번호·약관 동의·삭제·보안/설치 허용 창과 버튼은 막음(시험 모드와 상관없이 늘) ⑤ 1시간 30번 · 1분 10번 넘으면 멈춤
//       ⑥ 척척이 켜져 있고 매크로 기능이 켜져 있을 때만 · 잠금 화면·매크로 실행 중엔 쉼
//       ⑦ 비상 중지: 목록 창 '⛔ 모두 멈춤' · 알림 아이콘 메뉴 · '매크로 멈춤' 단축키(Ctrl+Alt+F10) — 모든 조건을 꺼진 채로 저장
// 글자 읽기: UI Automation 이름 먼저 → 없으면 Windows 내장 글자 인식(OCR · 그 창만 찍어 메모리에서 읽음 · 밖으로 안 보냄)
// 사진 맞추기는 PicMatch.Judge를 씀. 개인 연결 없음(공유판에도 들어감).
// 사람 손 판단은 Windows '마지막 입력 시각'(GetLastInputInfo)만 씀 — 훅을 쓰지 않아 훅이 조용히 빠지는 문제가 없음.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using UIA = System.Windows.Automation;

namespace CheokCheok
{
    internal sealed class AutoPressRule
    {
        internal const int FindButton = 0, FindShape = 1, FindWord = 2;      // 버튼 글자 · 버튼 모양 · 화면에 보이는 단어
        internal const int ElseNone = 0, ElseNotify = 1, ElseClick = 2;      // 아니면: 아무것도 · 알림만 · 다른 단어 누르기
        internal string Id = Guid.NewGuid().ToString("N").Substring(0, 10);
        internal bool On = true;
        internal string Name = "", WinKey = "", Proc = "", Text = "", Kind = "", Photo = "";
        internal int Find = FindButton;
        internal bool RealClick;
        internal bool Test = true;                                           // 🧪 새 규칙은 시험 모드(누르지 않음)로 시작
        internal int ElseMode = ElseNone, ElseWait = 5;
        internal string ElseText = "";
        internal int MacroSlot = -1, GapSec = 30, Count;
        internal bool Once = true;
        internal DateTime EndAt = DateTime.MaxValue, LastAt = DateTime.MinValue;
        internal double Need = 0.92;
        internal const int MinGap = 10, MaxGap = 86400, MinElseWait = 3, MaxElseWait = 30;

        internal bool ByText { get { return Find == FindButton; } }
        internal AutoPressRule Copy() { return (AutoPressRule)MemberwiseClone(); }

        static string D(DateTime t) { return t == DateTime.MaxValue || t == DateTime.MinValue ? "" : t.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture); }
        static DateTime P(string s, DateTime def)
        {
            DateTime t;
            return DateTime.TryParseExact(s, "yyyyMMddHHmmss", CultureInfo.InvariantCulture, DateTimeStyles.None, out t) ? t : def;
        }
        static readonly string[] FindNames = { "글자", "모양", "화면글자" };
        static string I(int v) { return v.ToString(CultureInfo.InvariantCulture); }

        internal string Serialize()
        {
            return string.Join("\t", new[] { "AP2", Id, On ? "1" : "0", Store.Escape(Name), Store.Escape(WinKey), Store.Escape(Proc), FindNames[Find],
                Store.Escape(Text), Store.Escape(Kind), Store.Escape(Photo), I(MacroSlot), Once ? "1" : "0",
                I(GapSec), D(EndAt), Need.ToString("0.00", CultureInfo.InvariantCulture), RealClick ? "1" : "0",
                I(Count), D(LastAt), Test ? "1" : "0", I(ElseMode), Store.Escape(ElseText), I(ElseWait) });
        }

        // 고장 난 줄·이상한 값은 버림(안전 쪽으로): 사진 이름에 폴더 경로 X · 간격·정확도·기다림은 허용 범위로 · 시험 표시가 이상하면 시험 모드
        internal static AutoPressRule Parse(string line)
        {
            if (string.IsNullOrEmpty(line)) return null;
            string[] p = line.Split('\t');
            if (p.Length != 22 || p[0] != "AP2") return null;
            var r = new AutoPressRule();
            r.Id = p[1];
            if (r.Id.Length < 4 || r.Id.Length > 32 || !r.Id.All(c => (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f'))) return null;
            r.On = p[2] == "1";
            r.Name = Store.Unescape(p[3]); r.WinKey = Store.Unescape(p[4]).Trim(); r.Proc = Store.Unescape(p[5]).Trim();
            r.Find = Array.IndexOf(FindNames, p[6]);
            if (r.Find < 0) return null;
            r.Text = Store.Unescape(p[7]).Trim(); r.Kind = Store.Unescape(p[8]); r.Photo = Store.Unescape(p[9]);
            if (r.Photo.Length > 0 && (r.Photo.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || r.Photo.Contains("..") || !r.Photo.EndsWith(".png", StringComparison.OrdinalIgnoreCase))) return null;
            int slot, gap, count, em, ew; double need;
            if (!int.TryParse(p[10], NumberStyles.Integer, CultureInfo.InvariantCulture, out slot) || slot < -1 || slot > 9) return null;
            r.MacroSlot = slot;
            r.Once = p[11] != "0";
            if (!int.TryParse(p[12], NumberStyles.Integer, CultureInfo.InvariantCulture, out gap)) return null;
            r.GapSec = Math.Max(MinGap, Math.Min(MaxGap, gap));
            r.EndAt = P(p[13], DateTime.MaxValue);
            if (!double.TryParse(p[14], NumberStyles.Float, CultureInfo.InvariantCulture, out need)) return null;
            r.Need = Math.Max(0.85, Math.Min(0.98, need));
            r.RealClick = p[15] == "1";
            r.Count = int.TryParse(p[16], NumberStyles.Integer, CultureInfo.InvariantCulture, out count) && count >= 0 ? count : 0;
            r.LastAt = P(p[17], DateTime.MinValue);
            r.Test = p[18] != "0";                                              // '0'이 아닌 건 모두 시험 모드(안전 쪽)
            r.ElseMode = int.TryParse(p[19], NumberStyles.Integer, CultureInfo.InvariantCulture, out em) && em >= 0 && em <= 2 ? em : ElseNone;
            r.ElseText = Store.Unescape(p[20]).Trim();
            r.ElseWait = int.TryParse(p[21], NumberStyles.Integer, CultureInfo.InvariantCulture, out ew) ? Math.Max(MinElseWait, Math.Min(MaxElseWait, ew)) : 5;
            if (r.ElseMode == ElseClick && r.ElseText.Length == 0) r.ElseMode = ElseNotify;
            if (r.WinKey.Length == 0) return null;                              // 창을 안 정한 조건은 받지 않음(엉뚱한 창 방지)
            if (r.Find == FindShape ? r.Photo.Length == 0 : r.Text.Length == 0) return null;
            return r;
        }

        internal string What
        {
            get { return Find == FindButton ? "‘" + Text + "’ 버튼" : Find == FindWord ? "‘" + Text + "’ 글자" : "모양 사진 버튼"; }
        }
        internal string RepeatText
        {
            get
            {
                string s = Once ? "한 번" : "계속 · " + Gap(GapSec) + "마다";
                if (EndAt != DateTime.MaxValue) s += " · " + EndAt.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture) + "까지";
                return s;
            }
        }
        // 화면에 보이는 쉬운 문장: "'다음'이 보이면 누르고, 5초 안에 없으면 '확인'을 눌러요"
        internal string Sentence
        {
            get
            {
                string a = Find == FindShape ? "등록한 모양 버튼" : "‘" + Text + "’";
                string s = a + (Find == FindShape ? "이 보이면 누르고" : Josa(Text, "이", "가") + " 보이면 누르고");
                if (ElseMode == ElseClick) s += ", " + ElseWait + "초 안에 없으면 ‘" + ElseText + "’" + Josa(ElseText, "을", "를") + " 눌러요";
                else if (ElseMode == ElseNotify) s += ", " + ElseWait + "초 안에 없으면 알려만 줘요";
                else s = s.Substring(0, s.Length - "누르고".Length) + "눌러요";
                return s + (Test ? " (시험 모드: 실제로는 안 누르고 알림·기록만)" : "");
            }
        }
        internal static string Josa(string word, string withFinal, string without)
        {
            if (string.IsNullOrEmpty(word)) return without;
            char c = word[word.Length - 1];
            if (c >= 0xAC00 && c <= 0xD7A3) return (c - 0xAC00) % 28 != 0 ? withFinal : without;
            return withFinal == "이" ? "이(가)" : "을(를)";
        }
        internal static string Gap(int sec) { return sec % 3600 == 0 ? sec / 3600 + "시간" : sec % 60 == 0 ? sec / 60 + "분" : sec + "초"; }
    }

    // ⛔ 자동으로 누르면 안 되는 곳: 돈·로그인·약관·삭제·보안/설치 허용 (창 제목·버튼 이름·프로그램 이름을 모두 봄)
    internal static class AutoPressSafety
    {
        internal static readonly string[] Words = {
            "결제", "구매", "구입", "주문", "송금", "이체", "출금", "입금", "계좌", "카드", "충전", "환불", "후원", "기부",
            "로그인", "로그 인", "비밀번호", "암호", "인증", "본인확인", "본인 확인", "약관", "동의", "개인정보",
            "삭제", "지우기", "제거", "영구", "포맷", "초기화", "설치", "허용", "보안", "관리자", "권한", "사용자 계정 컨트롤",
            "pay", "purchase", "buy", "order", "checkout", "transfer", "billing", "subscribe", "donate",
            "login", "log in", "logon", "sign in", "signin", "sign-in", "password", "passcode", "credential", "verify",
            "agree", "accept", "consent", "terms", "delete", "remove", "erase", "format", "reset", "wipe",
            "install", "uninstall", "allow", "permission", "security", "administrator", "admin", "user account control" };
        static readonly string[] Procs = { "consent", "credentialuibroker", "logonui", "lockapp", "msiexec", "sechealthui", "securityhealthsystray",
            "winlogon", "lsass", "useraccountcontrolsettings", "mmc", "regedit", "taskmgr", "cmd", "powershell", "pwsh", "windowsterminal" };

        // 막을 낱말이 들어 있으면 그 낱말, 아니면 null
        // 한글 낱말은 어디에 있든 · 영어 낱말은 단어 첫머리에서만(‘Payment’는 막고 ‘Information’의 format·‘Recorder’의 order는 안 막음)
        internal static string Danger(params string[] texts)
        {
            foreach (string t in texts)
            {
                if (string.IsNullOrEmpty(t)) continue;
                string s = t.Replace("&", "");
                foreach (string w in Words)
                {
                    bool latin = w[0] < 128;
                    for (int i = s.IndexOf(w, StringComparison.OrdinalIgnoreCase); i >= 0; i = s.IndexOf(w, i + 1, StringComparison.OrdinalIgnoreCase))
                        if (!latin || i == 0 || !char.IsLetter(s[i - 1]) || (char.IsLower(s[i - 1]) && char.IsUpper(s[i]))) return w;   // btnLogin 같은 이름도
                }
            }
            return null;
        }

        internal static bool BlockedProcess(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToLowerInvariant();
            if (Procs.Contains(n)) return true;
            return n.Contains("setup") || n.Contains("install") || n.Contains("uninst") || n.Contains("update");
        }
    }

    // 🧯 연속 오작동 막기: 조건 하나가 1시간에 HourCap 번 · 모든 조건 합쳐 1분에 BurstCount 번 넘으면 멈춤
    internal sealed class AutoPressLimits
    {
        internal const int HourCap = 30, BurstCount = 10, BurstSec = 60;
        readonly Dictionary<string, List<DateTime>> perRule = new Dictionary<string, List<DateTime>>();
        readonly List<DateTime> all = new List<DateTime>();

        static void Trim(List<DateTime> l, DateTime from) { l.RemoveAll(t => t <= from); }

        internal bool RuleAllowed(string id, DateTime now)
        {
            List<DateTime> l;
            if (!perRule.TryGetValue(id, out l)) return true;
            Trim(l, now.AddHours(-1));
            return l.Count < HourCap;
        }

        // 누른 걸 적고, 1분 상한을 넘었으면 true(모두 멈춰야 함)
        internal bool Record(string id, DateTime now)
        {
            List<DateTime> l;
            if (!perRule.TryGetValue(id, out l)) perRule[id] = l = new List<DateTime>();
            l.Add(now); all.Add(now);
            Trim(all, now.AddSeconds(-BurstSec));
            return all.Count >= BurstCount;
        }

        internal void Clear() { perRule.Clear(); all.Clear(); }
    }

    // 🔤 글자 읽기: 그 창만 찍은 그림을 Windows 내장 OCR 로 읽어 낱말과 자리(그림 좌표)를 돌려줌 · 인터넷·파일 X
    internal static class AutoPressOcr
    {
        internal sealed class Word { public string Text = ""; public RectangleF Box; public int Line; }
        internal sealed class Page { public List<Word> Words = new List<Word>(); public List<string> Lines = new List<string>(); }
        static readonly object engLock = new object();
        static Windows.Media.Ocr.OcrEngine eng; static bool tried;
        internal static Func<Bitmap, Page> Override;       // 시험용: 가짜 읽기

        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            var sw = Stopwatch.StartNew();
            while (op.Status == Windows.Foundation.AsyncStatus.Started)
            {
                if (sw.ElapsedMilliseconds > 15000) { try { op.Cancel(); } catch { } throw new TimeoutException("글자 읽기가 너무 오래 걸렸어요"); }
                Thread.Sleep(5);
            }
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new Exception(op.Status.ToString());
            return op.GetResults();
        }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static Windows.Media.Ocr.OcrEngine Engine()
        {
            lock (engLock)
            {
                if (tried) return eng;
                tried = true;
                foreach (var l in Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages)
                    if (l.LanguageTag.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) { eng = Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(l); break; }
                if (eng == null) eng = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
                return eng;
            }
        }

        // 결과 null = 이 PC에 글자 읽기 언어가 없음
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static Page Read(Bitmap shot)
        {
            if (Override != null) return Override(shot);
            var e = Engine();
            if (e == null) return null;
            int max = (int)Windows.Media.Ocr.OcrEngine.MaxImageDimension;
            double scale = Math.Min(1.0, (double)max / Math.Max(shot.Width, shot.Height));
            byte[] png;
            using (var b = scale < 1 ? new Bitmap(shot, Math.Max(1, (int)(shot.Width * scale)), Math.Max(1, (int)(shot.Height * scale))) : null)
            using (var ms = new MemoryStream()) { (b ?? shot).Save(ms, ImageFormat.Png); png = ms.ToArray(); }
            var page = new Page();
            using (var st = new Windows.Storage.Streams.InMemoryRandomAccessStream())
            {
                using (var w = new Windows.Storage.Streams.DataWriter(st))
                {
                    w.WriteBytes(png);
                    Wait(w.StoreAsync());
                    w.DetachStream();
                }
                st.Seek(0);
                var dec = Wait(Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(st));
                using (var sb = Wait(dec.GetSoftwareBitmapAsync()))
                {
                    Windows.Media.Ocr.OcrResult res;
                    lock (engLock) res = Wait(e.RecognizeAsync(sb));
                    int li = 0;
                    double? ang = res.TextAngle;
                    foreach (var ln in res.Lines)
                    {
                        page.Lines.Add(ln.Text);
                        foreach (var wd in ln.Words)
                        {
                            var r = wd.BoundingRect;
                            // 12/16 (596) 글이 기울었다고 읽히면 자리가 '그만큼 돌려 놓은 그림' 좌표로 와요 → 원래 그림 좌표로 되돌려요(안 하면 수십 px 옆을 눌러요)
                            PointF mid = Unrotate(r.X + r.Width / 2, r.Y + r.Height / 2, ang ?? 0, sb.PixelWidth, sb.PixelHeight);
                            page.Words.Add(new Word { Text = wd.Text, Line = li, Box = new RectangleF((float)((mid.X - r.Width / 2) / scale), (float)((mid.Y - r.Height / 2) / scale), (float)(r.Width / scale), (float)(r.Height / scale)) });
                        }
                        li++;
                    }
                }
            }
            return page;
        }

        // OCR 의 TextAngle(도 · 시계 방향 · 그림 가운데 기준)만큼 점을 되돌림
        internal static PointF Unrotate(double x, double y, double degrees, int width, int height)
        {
            if (degrees == 0) return new PointF((float)x, (float)y);
            double a = degrees * Math.PI / 180, cx = width / 2.0, cy = height / 2.0, dx = x - cx, dy = y - cy;
            return new PointF((float)(cx + dx * Math.Cos(a) - dy * Math.Sin(a)), (float)(cy + dx * Math.Sin(a) + dy * Math.Cos(a)));
        }

        static string Norm(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "") if (!char.IsWhiteSpace(c)) sb.Append(char.ToLowerInvariant(c));
            return sb.ToString();
        }
        static string Trim(string s)
        {
            int a = 0, b = s.Length;
            while (a < b && !char.IsLetterOrDigit(s[a])) a++;
            while (b > a && !char.IsLetterOrDigit(s[b - 1])) b--;
            return s.Substring(a, b - a);
        }

        // 12/9 작은 글자는 그대로 읽으면 거의 놓쳐요(맑은 고딕 9pt 시험 10개 중 0개) → 못 찾았을 때만 2배로 키워(색 그대로·회색) 한 번씩 더 읽어요
        // page = 처음 읽은 것(못 찾은 까닭 안내용). null = 이 PC에 글자 읽기 언어가 없음
        // 12/16 (596) 그래도 못 찾으면 3·4배(회색 · 둘레 여백 · 고른 영역만 잘라서)로 더 읽어요. seen = 읽은 것 모음('읽은 글자' 보여 주기용)
        const long MaxBigPixels = 12000000;   // 더 키우는 그림의 크기 한도(넘으면 건너뜀 · 큰 창은 2배까지만)
        internal static List<KeyValuePair<RectangleF, string>> Find(Bitmap shot, string text, out Page page, RectangleF only = default(RectangleF), List<Page> seen = null)
        {
            page = Read(shot);
            if (page == null) return null;
            if (seen != null) seen.Add(page);
            var hits = Match(page, text).Where(h => In(only, h.Key)).ToList();   // 영역 밖 것만 읽혔으면 키워서 더 읽어요
            if (hits.Count > 0) return hits;
            foreach (bool gray in new[] { false, true })
                using (Bitmap big = Enlarge(shot, gray))
                    Collect(Moved(Read(big), 2, 0, Point.Empty), text, only, hits, seen);
            if (hits.Count > 0) return hits;
            var all = new Rectangle(0, 0, shot.Width, shot.Height);
            Rectangle crop = only.IsEmpty ? all : Rectangle.Intersect(all, Rectangle.Ceiling(RectangleF.Inflate(only, 8, 8)));
            foreach (int k in new[] { 3, 4 })
            {
                if (crop.Width < 1 || crop.Height < 1 || (long)crop.Width * k * crop.Height * k > MaxBigPixels) continue;
                using (Bitmap big = Padded(shot, crop, k)) Collect(Moved(Read(big), k, Pad, crop.Location), text, only, hits, seen);
            }
            return hits;
        }

        static void Collect(Page p, string text, RectangleF only, List<KeyValuePair<RectangleF, string>> hits, List<Page> seen)
        {
            if (p == null) return;
            if (seen != null) seen.Add(p);
            foreach (var h in Match(p, text))
                if (In(only, h.Key) && !hits.Any(k => k.Key.IntersectsWith(h.Key))) hits.Add(h);
        }

        // 키운 그림에서 읽은 자리를 원래 그림 좌표로 (새 목록을 만들어요 · 받은 것은 그대로)
        static Page Moved(Page p, float k, float pad, Point origin)
        {
            if (p == null) return null;
            var res = new Page(); res.Lines.AddRange(p.Lines);
            foreach (var w in p.Words)
                res.Words.Add(new Word { Text = w.Text, Line = w.Line, Box = new RectangleF((w.Box.X - pad) / k + origin.X, (w.Box.Y - pad) / k + origin.Y, w.Box.Width / k, w.Box.Height / k) });
            return res;
        }

        // 한 번 더 키워 읽기('읽은 글자' 목록을 알차게 · 찾기 판단에는 안 씀)
        internal static Page ReadBig(Bitmap shot) { using (Bitmap big = Enlarge(shot, false)) return Moved(Read(big), 2, 0, Point.Empty); }

        // 읽은 글자 목록: 같은 자리는 한 번만(글자를 가장 많이 읽은 쪽 먼저) · 위에서 아래로. 한글은 글자마다 끊겨 읽혀서 붙어 있으면 이어 씀
        internal static List<string> ReadLines(List<Page> seen, RectangleF only)
        {
            var rows = new List<KeyValuePair<RectangleF, string>>();
            foreach (Page p in seen.Select(x => Only(x, only)).OrderByDescending(x => x.Words.Sum(w => w.Text.Length)))
                foreach (var line in p.Words.GroupBy(w => w.Line))
                {
                    RectangleF box = line.Select(w => w.Box).Aggregate(RectangleF.Union);
                    if (rows.Any(r => r.Key.IntersectsWith(box))) continue;
                    var sb = new StringBuilder(); float right = 0;
                    foreach (var w in line)
                    {
                        if (sb.Length > 0 && w.Box.X - right > w.Box.Height * 0.3f) sb.Append(' ');
                        sb.Append(w.Text); right = w.Box.Right;
                    }
                    rows.Add(new KeyValuePair<RectangleF, string>(box, sb.ToString()));
                }
            return rows.OrderBy(r => r.Key.Y).ThenBy(r => r.Key.X).Select(r => r.Value).ToList();
        }

        const int Pad = 20;
        static Bitmap Padded(Bitmap shot, Rectangle crop, int k)
        {
            var big = new Bitmap(crop.Width * k + Pad * 2, crop.Height * k + Pad * 2, PixelFormat.Format32bppArgb);
            Color bg = shot.GetPixel(crop.X, crop.Y);
            int light = (int)(0.3f * bg.R + 0.59f * bg.G + 0.11f * bg.B);
            using (Graphics g = Graphics.FromImage(big))
            using (var attr = Gray())
            {
                g.Clear(Color.FromArgb(light, light, light));
                attr.SetWrapMode(System.Drawing.Drawing2D.WrapMode.TileFlipXY);
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(shot, new Rectangle(Pad, Pad, crop.Width * k, crop.Height * k), crop.X, crop.Y, crop.Width, crop.Height, GraphicsUnit.Pixel, attr);
            }
            return big;
        }

        static ImageAttributes Gray()
        {
            var attr = new ImageAttributes();
            attr.SetColorMatrix(new ColorMatrix(new[] {
                new float[] { 0.3f, 0.3f, 0.3f, 0, 0 }, new float[] { 0.59f, 0.59f, 0.59f, 0, 0 }, new float[] { 0.11f, 0.11f, 0.11f, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 }, new float[] { 0, 0, 0, 0, 1 } }));
            return attr;
        }

        // 글자 가운데가 고른 영역 안인지(영역이 비어 있으면 모두)
        static bool In(RectangleF only, RectangleF box) { return only.IsEmpty || only.Contains(box.X + box.Width / 2, box.Y + box.Height / 2); }
        internal static Page Only(Page page, RectangleF only)
        {
            if (page == null || only.IsEmpty) return page;
            var p = new Page(); p.Words.AddRange(page.Words.Where(w => In(only, w.Box)));
            return p;
        }

        static Bitmap Enlarge(Bitmap shot, bool gray)
        {
            var big = new Bitmap(shot.Width * 2, shot.Height * 2, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(big))
            using (var attr = gray ? Gray() : new ImageAttributes())
            {
                g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                g.DrawImage(shot, new Rectangle(0, 0, big.Width, big.Height), 0, 0, shot.Width, shot.Height, GraphicsUnit.Pixel, attr);
            }
            return big;
        }

        // 12/9 못 찾았을 때 '가장 비슷하게 읽힌 글자'와 닮은 정도(%) — 낱말이 쪼개져 읽혀도 한 줄 안에서 이어 봐요
        internal static int Closest(Page page, string text, out string read, out RectangleF at)
        {
            read = ""; at = RectangleF.Empty;
            string t = Norm(text);
            if (t.Length == 0 || page == null) return 0;
            int best = 0;
            var ws = page.Words;
            for (int i = 0; i < ws.Count; i++)
            {
                string acc = ""; RectangleF box = RectangleF.Empty;
                for (int j = i; j < ws.Count && ws[j].Line == ws[i].Line && acc.Length <= t.Length + 2; j++)
                {
                    acc += Norm(ws[j].Text);
                    box = box.IsEmpty ? ws[j].Box : RectangleF.Union(box, ws[j].Box);
                    string cmp = Trim(acc);
                    if (cmp.Length == 0) continue;
                    int percent = 100 - 100 * Distance(cmp, t) / Math.Max(cmp.Length, t.Length);
                    if (percent > best) { best = percent; read = cmp; at = box; }
                }
            }
            return best;
        }

        static int Distance(string a, string b)
        {
            var row = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) row[j] = j;
            for (int i = 1; i <= a.Length; i++)
            {
                int diag = row[0]; row[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int up = row[j];
                    row[j] = Math.Min(Math.Min(up + 1, row[j - 1] + 1), diag + (a[i - 1] == b[j - 1] ? 0 : 1));
                    diag = up;
                }
            }
            return row[b.Length];
        }

        // 찾는 글자와 '똑같은' 곳만(앞뒤 기호 ‘>’ ‘:’ 정도만 봐줌 · ‘다음에’처럼 더 붙은 건 아님) · 한 줄 안에서 낱말이 쪼개져 읽혀도 이어 붙여 봄
        internal static List<KeyValuePair<RectangleF, string>> Match(Page page, string text)
        {
            var hits = new List<KeyValuePair<RectangleF, string>>();
            string t = Norm(text);
            if (t.Length == 0 || page == null) return hits;
            var ws = page.Words;
            for (int i = 0; i < ws.Count; i++)
            {
                string acc = ""; RectangleF box = RectangleF.Empty;
                for (int j = i; j < ws.Count && ws[j].Line == ws[i].Line; j++)
                {
                    acc += Norm(ws[j].Text);
                    box = box.IsEmpty ? ws[j].Box : RectangleF.Union(box, ws[j].Box);
                    string cmp = Trim(acc);
                    if (cmp == t && (j == i || Trim(Norm(ws[i].Text)).Length > 0)) { hits.Add(new KeyValuePair<RectangleF, string>(box, page.Lines[ws[i].Line])); break; }
                    if (cmp.Length > t.Length + 2) break;
                }
            }
            return hits;
        }
    }

    internal static class AutoPress
    {
        internal const string FileName = "조건자동누르기.txt";
        internal static string PhotoDir { get { return Path.Combine(Store.Dir, "조건자동누르기"); } }
        internal const int TestQuietSec = 30;          // 시험 모드: 같은 규칙이 '누를 뻔'을 알리는 최소 간격

        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out WRect r);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(WPt p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint flags);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
        [DllImport("user32.dll")] static extern void mouse_event(uint f, int dx, int dy, int d, UIntPtr e);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint ms, out IntPtr result);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
        [DllImport("user32.dll")] static extern IntPtr OpenInputDesktop(uint flags, bool inherit, uint access);
        [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr handle, int index, StringBuilder name, int length, out int needed);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] struct WRect { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct WPt { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct LastInput { internal uint Size, Time; }

        // ── 바깥에서 이어 주는 것(척척 본창이 채움 · 시험은 가짜로 바꿈) ──
        internal static Func<bool> Busy = delegate { return false; };                 // 매크로 실행·녹화 중
        internal static Func<int, IntPtr, string> RunMacro;                            // 누른 뒤 매크로(실패 이유 · 성공 null)
        internal static Action<string> Notify = delegate { };                          // 알림(작은 안내)
        internal static Action<Rectangle> ShowSpot = delegate { };                     // 🧪 '누를 뻔한 곳' 잠깐 표시(빨간 테두리 · 마우스 통과)
        internal static Action Changed = delegate { };                                 // 엔진이 조건을 껐을 때 화면 쪽 다시 맞추기
        internal static Func<bool> Unlocked = IsUnlocked;
        internal static Func<int> HumanIdleMs = DefaultHumanIdle;
        internal static Func<DateTime> Now = delegate { return DateTime.Now; };
        internal static bool AllowOwnProcess;          // 시험용: 척척 자신의 가짜 창도 대상으로
        internal static bool DryRun;                   // 시험용: 찾기·판단만 하고 절대 안 누름
        internal static int TickMs = 1000;

        static readonly object gate = new object(), pressLock = new object();
        static List<AutoPressRule> rules;
        static readonly Dictionary<string, string> states = new Dictionary<string, string>();
        static readonly Dictionary<string, DateTime> nextCheck = new Dictionary<string, DateTime>();
        static readonly Dictionary<string, DateTime> waitFrom = new Dictionary<string, DateTime>();   // 아니면: 창이 보인 때부터 셈
        static readonly HashSet<string> elseTold = new HashSet<string>();                             // 아니면-알림을 이번 차례에 했나
        static readonly Dictionary<string, DateTime> testAt = new Dictionary<string, DateTime>();     // 🧪 마지막 '누를 뻔'
        static readonly AutoPressLimits limits = new AutoPressLimits();
        static readonly Dictionary<string, KeyValuePair<long, PicMatch.Pic>> picCache = new Dictionary<string, KeyValuePair<long, PicMatch.Pic>>();
        static Thread th; static CancellationTokenSource cts;
        static volatile bool allowed;
        internal static volatile string Overall = "⚪ 꺼져 있어요";
        static int alive;
        internal static int AliveWorkers { get { return Volatile.Read(ref alive); } }

        // ── 조건 목록 (파일: data\조건자동누르기.txt) ──
        static void EnsureLoaded()
        {
            if (rules != null) return;
            var l = new List<AutoPressRule>();
            foreach (string line in Store.ReadLines(FileName))
            {
                AutoPressRule r = AutoPressRule.Parse(line);
                if (r != null && l.All(x => x.Id != r.Id)) l.Add(r);
            }
            rules = l;
        }
        static void ForgetRun(string id) { states.Remove(id); nextCheck.Remove(id); picCache.Remove(id); waitFrom.Remove(id); elseTold.Remove(id); testAt.Remove(id); }
        internal static void Reload() { lock (gate) { rules = null; EnsureLoaded(); picCache.Clear(); } }
        static void SaveLocked() { Store.WriteLines(FileName, rules.Select(r => r.Serialize()).ToList()); }
        internal static List<AutoPressRule> Snapshot() { lock (gate) { EnsureLoaded(); return rules.Select(r => r.Copy()).ToList(); } }
        internal static AutoPressRule Get(string id) { lock (gate) { EnsureLoaded(); var r = rules.FirstOrDefault(x => x.Id == id); return r == null ? null : r.Copy(); } }
        internal static string StateOf(string id) { lock (gate) { string s; return states.TryGetValue(id, out s) ? s : ""; } }
        internal static bool AnyOn { get { lock (gate) { EnsureLoaded(); return rules.Any(r => r.On); } } }

        internal static void Put(AutoPressRule rule)
        {
            lock (gate)
            {
                EnsureLoaded();
                int i = rules.FindIndex(x => x.Id == rule.Id);
                if (i >= 0) rules[i] = rule.Copy(); else rules.Add(rule.Copy());
                ForgetRun(rule.Id);
                SaveLocked();
            }
            Changed();
        }

        internal static void Remove(string id)
        {
            string photo = null;
            lock (gate)
            {
                EnsureLoaded();
                var r = rules.FirstOrDefault(x => x.Id == id);
                if (r == null) return;
                rules.Remove(r); ForgetRun(id);
                photo = r.Photo;
                SaveLocked();
            }
            if (!string.IsNullOrEmpty(photo)) { try { File.Delete(Path.Combine(PhotoDir, Path.GetFileName(photo))); } catch { } }
            Changed();
        }

        internal static void SetOn(string id, bool on)
        {
            lock (gate)
            {
                EnsureLoaded();
                var r = rules.FirstOrDefault(x => x.Id == id);
                if (r == null || r.On == on) return;
                if (on && r.EndAt <= Now()) { states[id] = "⏹ 끝 시각이 지나서 못 켜요 (고치기에서 끝 시각을 바꿔 주세요)"; return; }
                r.On = on; ForgetRun(id); states[id] = on ? "🟢 켜는 중…" : "⚪ 꺼짐";
                SaveLocked();
            }
            Changed();
        }

        // ⛔ 비상 중지: 모든 조건을 끔(파일에도 꺼진 채로 남아 다시 켜도 저절로 안 켜짐)
        internal static int StopAll(string why)
        {
            int n = 0;
            lock (gate)
            {
                EnsureLoaded();
                foreach (var r in rules.Where(x => x.On)) { r.On = false; states[r.Id] = why; n++; }
                if (n > 0) SaveLocked();
            }
            if (n > 0) { Store.Log("조건 자동 누르기 모두 멈춤: " + why); Changed(); }
            return n;
        }

        // ── 켜고 끄기: 척척 본창이 화면 스레드에서 부름(매크로 기능 켜짐 + 켜진 조건이 있을 때만 일꾼 1개) ──
        internal static void Apply(bool featureOn)
        {
            allowed = featureOn;
            bool want = featureOn && AnyOn;
            if (want)
            {
                if (th == null || !th.IsAlive || cts == null || cts.IsCancellationRequested)
                {
                    cts = new CancellationTokenSource();
                    var token = cts.Token;
                    th = new Thread(delegate () { Loop(token); }) { IsBackground = true, Name = "조건자동누르기" };
                    th.SetApartmentState(ApartmentState.MTA);
                    th.Start();
                }
                Overall = "🟢 지켜보는 중";
            }
            else
            {
                if (cts != null) cts.Cancel();
                Overall = featureOn ? "⚪ 켜진 조건이 없어요" : "⚪ 매크로 기능이 꺼져 있어 쉬어요";
            }
        }

        internal static void Shutdown() { Apply(false); }

        static void Loop(CancellationToken ct)
        {
            Interlocked.Increment(ref alive);
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    try { CheckAll(ct); }
                    catch (Exception e) { Overall = "⚠ 잠깐 문제: " + e.Message; Store.Log("조건 자동 누르기 " + e.Message); }
                    try { if (ct.WaitHandle.WaitOne(TickMs)) break; } catch (ObjectDisposedException) { break; }
                }
            }
            finally { Interlocked.Decrement(ref alive); }
        }

        static void CheckAll(CancellationToken ct)
        {
            if (!allowed) return;
            DateTime now = Now();
            List<AutoPressRule> due;
            lock (gate)
            {
                EnsureLoaded();
                due = new List<AutoPressRule>();
                foreach (var r in rules.Where(x => x.On))
                {
                    DateTime t;
                    if (nextCheck.TryGetValue(r.Id, out t) && t > now) continue;
                    nextCheck[r.Id] = now.AddSeconds(r.Find == AutoPressRule.FindButton ? 2 : 3);
                    due.Add(r.Copy());
                }
            }
            foreach (var r in due)
            {
                if (ct.IsCancellationRequested || !allowed) return;
                string s;
                try { s = CheckOne(r, ct); }
                catch (Exception e) { s = "⚠ 잠깐 문제: " + e.Message; Store.Log("조건 자동 누르기 '" + r.Name + "' " + e.Message); }
                if (s != null) lock (gate) { var cur = rules.FirstOrDefault(x => x.Id == r.Id); if (cur != null && (cur.On || s.StartsWith("✅") || s.StartsWith("🧪"))) states[r.Id] = s; }
            }
        }

        // 찾을 것 하나(A 또는 B): 어떤 방법으로 무슨 글자/사진을
        internal sealed class Look
        {
            public int Find; public string Text = "", Kind = ""; public AutoPressRule Rule;
            public Rectangle Within;   // 글자를 이 화면 영역 안에서만(비어 있으면 창 전체)
            internal static Look A(AutoPressRule r) { return new Look { Find = r.Find, Text = r.Text, Kind = r.Kind, Rule = r }; }
            internal static Look B(AutoPressRule r) { return new Look { Find = AutoPressRule.FindWord, Text = r.ElseText, Rule = r }; }
            internal string Label { get { return Find == AutoPressRule.FindShape ? "모양 버튼" : "‘" + Text + "’"; } }
        }

        static void SetWaitFrom(string id, DateTime? t)
        {
            lock (gate)
            {
                if (t == null) { waitFrom.Remove(id); elseTold.Remove(id); }
                else if (!waitFrom.ContainsKey(id)) { waitFrom[id] = t.Value; elseTold.Remove(id); }
            }
        }

        // ── 조건 하나 확인 → 화면에 보일 한 줄(누르면 '✅ …', 시험이면 '🧪 …') ── 시험에서 바로 부를 수 있게 internal
        internal static string CheckOne(AutoPressRule r, CancellationToken ct)
        {
            DateTime now = Now();
            if (r.EndAt <= now) { TurnOff(r.Id, "⏹ 끝 시각이 지나 껐어요"); return null; }
            if (Busy()) return "⏸ 매크로가 도는 중이라 쉬어요";
            if (!Unlocked()) return "🔒 화면이 잠겨 있어 쉬어요";
            if (!r.Once && r.LastAt != DateTime.MinValue && r.LastAt.AddSeconds(r.GapSec) > now)
                return "⏱ 다음 누르기까지 " + AutoPressRule.Gap(Math.Max(1, (int)Math.Ceiling((r.LastAt.AddSeconds(r.GapSec) - now).TotalSeconds)));
            if (r.Test)
            {
                DateTime t; bool quiet;
                lock (gate) quiet = testAt.TryGetValue(r.Id, out t) && t.AddSeconds(TestQuietSec) > now;
                if (quiet) return null;                                          // 방금 '누를 뻔'을 알렸으니 그 줄을 그대로 둠
            }
            bool capOk; lock (gate) capOk = limits.RuleAllowed(r.Id, now);
            if (!capOk) return "🧯 1시간에 " + AutoPressLimits.HourCap + "번을 넘어 잠깐 쉬어요";
            string badWord = AutoPressSafety.Danger(r.Find == AutoPressRule.FindShape ? "" : r.Text, r.ElseMode == AutoPressRule.ElseClick ? r.ElseText : "", r.Name);
            if (badWord != null) return "⛔ 안전: 조건에 ‘" + badWord + "’ 낱말이 있어 안 눌러요";

            var wins = FindWindows(r);
            if (wins.Count == 0) { SetWaitFrom(r.Id, null); return "🔍 ‘" + r.WinKey + "’ 창을 기다리는 중"; }
            foreach (var w in wins)
            {
                string bad = AutoPressSafety.Danger(w.Title);
                if (bad != null) return "⛔ 안전: 창 제목에 ‘" + bad + "’이(가) 있어 안 눌러요";
                if (AutoPressSafety.BlockedProcess(w.Proc)) return "⛔ 안전: 보안·설치 관련 프로그램이라 안 눌러요";
            }
            SetWaitFrom(r.Id, now);

            string why;
            Cand a = FindOne(Look.A(r), wins, ct, out why);
            if (ct.IsCancellationRequested) return null;
            if (a != null) return Act(r, a, "A", ct);
            if (why != null) return why;                                          // 둘 이상 보임 등 → 확신이 낮아 B 로도 안 넘어감

            string aLabel = Look.A(r).Label;
            if (r.ElseMode == AutoPressRule.ElseNone) return "👀 지켜보는 중 · 아직 " + aLabel + Josa2(aLabel) + " 안 보여요";
            DateTime from; bool told;
            lock (gate) { if (!waitFrom.TryGetValue(r.Id, out from)) from = now; told = elseTold.Contains(r.Id); }
            double left = r.ElseWait - (now - from).TotalSeconds;
            if (left > 0)
                return "⏳ " + aLabel + " 기다리는 중 · " + Math.Ceiling(left).ToString(CultureInfo.InvariantCulture) + "초 남음"
                    + (r.ElseMode == AutoPressRule.ElseClick ? " (없으면 ‘" + r.ElseText + "’)" : " (없으면 알림)");
            if (r.ElseMode == AutoPressRule.ElseNotify)
            {
                if (!told)
                {
                    lock (gate) elseTold.Add(r.Id);
                    Notify("🎯 조건 자동 누르기: " + (r.Name.Length > 0 ? r.Name : r.What) + "\n" + r.ElseWait + "초 안에 " + aLabel + Josa2(aLabel) + " 안 보였어요. 계속 지켜볼게요.");
                    LogLine(r.Name.Length > 0 ? r.Name : r.What, wins[0].Title, "🔔 " + r.ElseWait + "초 안에 안 보여 알림", 1);
                }
                return "🔔 " + r.ElseWait + "초 안에 " + aLabel + Josa2(aLabel) + " 안 보여 알렸어요 · 계속 지켜봐요";
            }
            Cand b = FindOne(Look.B(r), wins, ct, out why);
            if (ct.IsCancellationRequested) return null;
            if (b != null) return Act(r, b, "B", ct);
            if (why != null) return why.Replace("같은 ", "‘" + r.ElseText + "’ ");
            return "⏳ " + aLabel + "도 ‘" + r.ElseText + "’도 아직 안 보여요";
        }

        static string Josa2(string label) { return label.EndsWith("’") ? AutoPressRule.Josa(label.Trim('‘', '’'), "이", "가") : "이"; }

        // A/B 찾기: 하나만 확실히 보이면 그것 · 없으면 null(why=null) · 둘 이상 등 확신이 낮으면 null(why=이유)
        static Cand FindOne(Look look, List<Win> wins, CancellationToken ct, out string why)
        {
            why = null;
            var found = new List<Cand>();
            foreach (var w in wins)
            {
                if (ct.IsCancellationRequested) return null;
                if (look.Find == AutoPressRule.FindButton) found.AddRange(FindByText(w, look));
                else if (look.Find == AutoPressRule.FindWord) { string note; found.AddRange(FindWordIn(w, look, out note)); if (note != null) why = note; }
                else
                {
                    bool twice;
                    Cand c = FindByShape(w, look.Rule, out twice);
                    if (twice) { why = "🤔 같은 모양이 2개 이상 보여서 안 눌러요"; return null; }
                    if (c != null) found.Add(c);
                }
            }
            if (found.Count > 1) { why = "🤔 같은 " + (look.Find == AutoPressRule.FindShape ? "버튼" : "글자 " + look.Label) + "이(가) " + found.Count + "개 보여서 안 눌러요"; return null; }
            if (found.Count == 0) return null;
            why = null;
            found[0].Look = look;
            return found[0];
        }

        // 찾은 것 하나에 대해: 가려짐·둘레 위험 낱말·사람 손 확인 → 🧪 시험이면 기록만 · 아니면 누름
        static string Act(AutoPressRule r, Cand f, string which, CancellationToken ct)
        {
            if (!OnTop(f.Win.Handle, f.Screen)) return "🙈 " + f.Look.Label + Josa2(f.Look.Label) + " 다른 창에 가려져 있어 안 눌러요";
            string bad2 = AutoPressSafety.Danger(f.Names.ToArray());
            if (bad2 != null) return "⛔ 안전: " + f.Look.Label + " 둘레에 ‘" + bad2 + "’ 글자가 있어 안 눌러요";
            string what = r.Name.Length > 0 ? r.Name : r.What;
            string whichText = which == "B" ? " (아니면 쪽 ‘" + r.ElseText + "’)" : "";
            if (r.Test)
            {
                if (!Verify(f)) return "↩ 확인하는 사이 달라져서 이번엔 건너뛰었어요";
                DateTime at0 = Now();
                lock (gate) { testAt[r.Id] = at0; waitFrom.Remove(r.Id); elseTold.Remove(r.Id); }
                LogLine(what, f.Win.Title, "🧪 누를 뻔(시험 · 안 누름) " + f.Look.Label + " @" + f.Screen.X + "," + f.Screen.Y, f.Score);
                try { ShowSpot(f.Bounds); } catch { }
                string l0 = "🧪 " + at0.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + f.Look.Label + Josa3(f.Look.Label) + " 누를 뻔했어요" + whichText + " · 시험 모드라 안 눌렀어요";
                Notify("🎯 조건 자동 누르기 (🧪 시험): " + what + "\n" + l0.Substring(2) + "\n자리: " + f.Screen.X + ", " + f.Screen.Y);
                return l0;
            }
            int need = NeedIdleMs();
            if (HumanIdleMs() < need) return "🙋 직접 쓰시는 중이라 기다려요 (손 떼고 " + (need / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "초 뒤)";
            if (ct.IsCancellationRequested) return null;

            string how = Press(r, f, ct);
            if (how == null || how.StartsWith("!")) return how == null ? "↩ 누르기 직전에 달라져서 취소했어요" : how.Substring(1);

            DateTime at = Now();
            bool burst;
            lock (gate)
            {
                burst = limits.Record(r.Id, at);
                waitFrom.Remove(r.Id); elseTold.Remove(r.Id);
                var cur = rules.FirstOrDefault(x => x.Id == r.Id);
                if (cur != null) { cur.Count++; cur.LastAt = at; if (cur.Once) cur.On = false; SaveLocked(); }
            }
            LogLine(what, f.Win.Title, how + " " + f.Look.Label, f.Score);
            string line = "✅ " + at.ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " " + f.Look.Label + Josa3(f.Look.Label) + " 눌렀어요" + whichText + " (" + how + ")" + (r.Once ? " · 한 번이라 껐어요" : "");
            if (r.MacroSlot >= 0)
            {
                string why = RunMacro == null ? "매크로를 시작할 수 없어요" : RunMacro(r.MacroSlot, f.Win.Handle);
                line += why == null ? " · 매크로 M" + Slots.Nums[r.MacroSlot] + " 시작" : " · 매크로는 건너뜀: " + why;
            }
            Notify("🎯 조건 자동 누르기: " + what + "\n" + line.Substring(2));
            if (burst) StopAll("⛔ 1분에 " + AutoPressLimits.BurstCount + "번 넘게 눌러서 모두 멈췄어요 (오작동 방지)");
            else if (r.Once) Changed();
            return line;
        }
        static string Josa3(string label) { return label.EndsWith("’") ? AutoPressRule.Josa(label.Trim('‘', '’'), "을", "를") : "을"; }

        static void TurnOff(string id, string why)
        {
            lock (gate)
            {
                var cur = rules == null ? null : rules.FirstOrDefault(x => x.Id == id);
                if (cur == null || !cur.On) return;
                cur.On = false; states[id] = why; SaveLocked();
            }
            Changed();
        }

        // ── 창 찾기: 제목에 낱말이 있고(+ 정한 프로그램), 보이고, 최소화·다른 가상 데스크톱 X, 척척 자신 X ──
        internal sealed class Win { public IntPtr Handle; public Rectangle Rect; public string Title = "", Proc = ""; }
        internal sealed class Cand { public Win Win; public Point Screen; public Rectangle Bounds; public double Score = 1; public List<string> Names = new List<string>(); public UIA.AutomationElement El; public Look Look; }

        internal static string ProcName(IntPtr h)
        {
            uint pid; GetWindowThreadProcessId(h, out pid);
            try { using (var p = Process.GetProcessById((int)pid)) return p.ProcessName; } catch { return ""; }
        }
        static string TitleOf(IntPtr h) { var sb = new StringBuilder(512); GetWindowText(h, sb, 512); return sb.ToString(); }

        internal static List<Win> FindWindows(AutoPressRule r)
        {
            var res = new List<Win>();
            uint me = (uint)Process.GetCurrentProcess().Id;
            string key = (r.WinKey ?? "").Trim();
            if (key.Length == 0) return res;
            EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                try
                {
                    if (!IsWindowVisible(h) || IsIconic(h)) return true;
                    int cloaked; if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                    uint pid; GetWindowThreadProcessId(h, out pid);
                    if (pid == me && !AllowOwnProcess) return true;
                    string t = TitleOf(h);
                    if (t.IndexOf(key, StringComparison.OrdinalIgnoreCase) < 0) return true;
                    string pn = ProcName(h);
                    if (r.Proc.Length > 0 && !string.Equals(pn, r.Proc, StringComparison.OrdinalIgnoreCase)) return true;
                    WRect wr; if (!GetWindowRect(h, out wr) || wr.R - wr.L < 40 || wr.B - wr.T < 30) return true;
                    res.Add(new Win { Handle = h, Rect = new Rectangle(wr.L, wr.T, wr.R - wr.L, wr.B - wr.T), Title = t, Proc = pn });
                }
                catch { }
                return res.Count < 8;
            }, IntPtr.Zero);
            return res;
        }

        // 그 점에서 맨 위로 보이는 창이 그 창일 때만(가려졌거나 창 밖이면 false)
        internal static bool OnTop(IntPtr win, Point pt)
        {
            WRect wr;
            if (!GetWindowRect(win, out wr) || pt.X < wr.L || pt.X >= wr.R || pt.Y < wr.T || pt.Y >= wr.B) return false;
            IntPtr at = WindowFromPoint(new WPt { X = pt.X, Y = pt.Y });
            return at != IntPtr.Zero && GetAncestor(at, 2) == win;
        }

        // ── 버튼 글자로 찾기(UI Automation): 그 창 안, 이름이 똑같고(대소문자 무시) 눌 수 있는 상태, 화면에 보이는 것만 ──
        static readonly UIA.ControlType[] Pressable = { UIA.ControlType.Button, UIA.ControlType.SplitButton, UIA.ControlType.Hyperlink, UIA.ControlType.MenuItem };
        internal static bool IsPressableType(UIA.ControlType t) { return Pressable.Contains(t); }

        static List<Cand> FindByText(Win w, Look look)
        {
            var res = new List<Cand>();
            UIA.AutomationElement root = UIA.AutomationElement.FromHandle(w.Handle);
            if (root == null) return res;
            var cond = new UIA.AndCondition(
                new UIA.PropertyCondition(UIA.AutomationElement.NameProperty, look.Text, UIA.PropertyConditionFlags.IgnoreCase),
                new UIA.PropertyCondition(UIA.AutomationElement.IsEnabledProperty, true));
            UIA.AutomationElementCollection all = root.FindAll(UIA.TreeScope.Descendants, cond);
            for (int i = 0; i < all.Count && i < 20; i++)
            {
                UIA.AutomationElement el = all[i];
                try
                {
                    var cur = el.Current;
                    if (!IsPressableType(cur.ControlType) || cur.IsOffscreen) continue;
                    if (look.Kind.Length > 0 && cur.ControlType.ProgrammaticName != look.Kind) continue;
                    System.Windows.Rect b = cur.BoundingRectangle;
                    if (b.IsEmpty || b.Width < 2 || b.Height < 2) continue;
                    var c = new Cand { Win = w, El = el, Bounds = new Rectangle((int)b.X, (int)b.Y, (int)b.Width, (int)b.Height) };
                    c.Screen = new Point(c.Bounds.X + c.Bounds.Width / 2, c.Bounds.Y + c.Bounds.Height / 2);
                    if (!w.Rect.Contains(c.Screen)) continue;
                    c.Names = NamesAround(el);
                    res.Add(c);
                }
                catch (UIA.ElementNotAvailableException) { }
            }
            return res;
        }

        // ── 화면에 보이는 단어로 찾기: ① UI Automation 이름이 똑같은 것(어떤 종류든) ② 없으면 그 창만 찍어 Windows 글자 인식 ──
        // note: 글자 읽기 언어가 없을 때 등 안내(누르지 않음)
        internal static List<Cand> FindWordIn(Win w, Look look, out string note, bool enlarge = false)
        {
            note = null;
            var res = new List<Cand>();
            Rectangle area = look.Within.IsEmpty ? w.Rect : Rectangle.Intersect(w.Rect, look.Within);
            if (area.IsEmpty) return res;
            try
            {
                UIA.AutomationElement root = UIA.AutomationElement.FromHandle(w.Handle);
                if (root != null)
                {
                    var all = root.FindAll(UIA.TreeScope.Descendants, new UIA.PropertyCondition(UIA.AutomationElement.NameProperty, look.Text, UIA.PropertyConditionFlags.IgnoreCase));
                    var raw = new List<Cand>();
                    for (int i = 0; i < all.Count && i < 30; i++)
                    {
                        try
                        {
                            var el = all[i]; var cur = el.Current;
                            if (cur.IsOffscreen || cur.ControlType == UIA.ControlType.Window || cur.ControlType == UIA.ControlType.TitleBar) continue;
                            if (cur.ControlType == UIA.ControlType.Edit || cur.ControlType == UIA.ControlType.Document) continue;   // 쓰는 칸 안 글자는 아님
                            System.Windows.Rect b = cur.BoundingRectangle;
                            if (b.IsEmpty || b.Width < 2 || b.Height < 2) continue;
                            var c = new Cand { Win = w, El = el, Bounds = new Rectangle((int)b.X, (int)b.Y, (int)b.Width, (int)b.Height) };
                            c.Screen = new Point(c.Bounds.X + c.Bounds.Width / 2, c.Bounds.Y + c.Bounds.Height / 2);
                            if (!area.Contains(c.Screen)) continue;
                            c.Names = NamesAround(el);
                            raw.Add(c);
                        }
                        catch (UIA.ElementNotAvailableException) { }
                    }
                    // 버튼과 그 안의 글자처럼 겹친 것은 하나로(큰 것 하나만 남김)
                    foreach (var c in raw.OrderByDescending(x => x.Bounds.Width * x.Bounds.Height))
                        if (!res.Any(k => k.Bounds.Contains(c.Screen))) res.Add(c);
                    if (res.Count > 0) return res;
                }
            }
            catch (Exception e) { Store.Log("조건 자동 누르기 글자(UIA) " + e.GetType().Name); }

            Rectangle rect;
            using (Bitmap shot = WindowShot(w.Handle, out rect))
            {
                if (shot == null) return res;
                AutoPressOcr.Page page;
                List<KeyValuePair<RectangleF, string>> found = null;
                try
                {
                    RectangleF only = look.Within.IsEmpty ? RectangleF.Empty : new RectangleF(area.X - rect.X, area.Y - rect.Y, area.Width, area.Height);
                    if (enlarge) found = AutoPressOcr.Find(shot, look.Text, out page, only);   // 매크로 글자 단계: 작은 글자는 키워서 다시
                    else { page = AutoPressOcr.Read(shot); if (page != null) found = AutoPressOcr.Match(page, look.Text); }
                }
                catch (Exception e) { note = "⚠ 글자 읽기 문제: " + e.Message; return res; }
                if (page == null) { note = "⚠ 이 PC에 글자 읽기(한국어 OCR) 언어가 없어 화면 글자를 못 읽어요"; return res; }
                foreach (var hit in found)
                {
                    RectangleF bx = hit.Key;
                    var c = new Cand { Win = w, Bounds = new Rectangle(rect.X + (int)bx.X, rect.Y + (int)bx.Y, Math.Max(2, (int)bx.Width), Math.Max(2, (int)bx.Height)) };
                    c.Screen = new Point(c.Bounds.X + c.Bounds.Width / 2, c.Bounds.Y + c.Bounds.Height / 2);
                    if (!area.Contains(c.Screen)) continue;
                    c.Names.Add(hit.Value);                                       // 그 글자가 있는 줄 전체도 위험 낱말 검사
                    try
                    {
                        UIA.AutomationElement el = UIA.AutomationElement.FromPoint(new System.Windows.Point(c.Screen.X, c.Screen.Y));
                        if (el != null) { c.El = el; c.Names.AddRange(NamesAround(el)); }
                    }
                    catch { }
                    res.Add(c);
                }
            }
            return res;
        }

        // 버튼 이름 + 위로 2단계 이름(‘결제’ 영역 안의 ‘확인’ 같은 것도 막으려고)
        static List<string> NamesAround(UIA.AutomationElement el)
        {
            var names = new List<string>();
            try
            {
                for (int d = 0; el != null && d < 3; d++)
                {
                    var cur = el.Current;
                    if (cur.ControlType == UIA.ControlType.Window) break;   // 창 제목은 따로 봄
                    names.Add(cur.Name); names.Add(cur.HelpText); names.Add(cur.AutomationId);
                    el = UIA.TreeWalker.ControlViewWalker.GetParent(el);
                }
            }
            catch { }
            return names;
        }

        // ── 모양으로 찾기: 그 창만 PrintWindow 로 찍어(가려져도 찍힘) 등록 사진과 맞춰 봄 · 같은 모양 두 개면 안 누름 ──
        internal static Bitmap WindowShot(IntPtr h, out Rectangle rect)
        {
            rect = Rectangle.Empty;
            WRect wr; if (!GetWindowRect(h, out wr)) return null;
            rect = new Rectangle(wr.L, wr.T, wr.R - wr.L, wr.B - wr.T);
            if (rect.Width < 8 || rect.Height < 8 || rect.Width > 10000 || rect.Height > 10000) return null;
            var b = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
            foreach (uint flag in new uint[] { 2, 0 })          // 2 = 브라우저 등 전체 그리기 · 안 되면 기본
            {
                bool ok;
                using (Graphics g = Graphics.FromImage(b))
                {
                    g.Clear(Color.Black);
                    IntPtr dc = g.GetHdc();
                    try { ok = PrintWindow(h, dc, flag); } finally { g.ReleaseHdc(dc); }
                }
                if (ok && !AllBlack(b)) return b;
            }
            b.Dispose();
            Rectangle vis = Rectangle.Intersect(rect, SystemInformation.VirtualScreen);
            if (vis.Width < 8 || vis.Height < 8) return null;
            try { Bitmap s = MultiMon.Capture(vis); rect = vis; return s; } catch { return null; }
        }

        static bool AllBlack(Bitmap b)
        {
            for (int i = 0; i < 64; i++)
            {
                Color c = b.GetPixel((i * 7919) % b.Width, (i * 104729) % b.Height);
                if (c.R + c.G + c.B > 30) return false;
            }
            return true;
        }

        internal static PicMatch.Pic PicOf(AutoPressRule r)
        {
            string file = Path.Combine(PhotoDir, r.Photo);
            long stamp; try { stamp = File.GetLastWriteTimeUtc(file).Ticks; } catch { return null; }
            lock (gate)
            {
                KeyValuePair<long, PicMatch.Pic> kv;
                if (picCache.TryGetValue(r.Id, out kv) && kv.Key == stamp) return kv.Value;
            }
            PicMatch.Pic p = null;
            try
            {
                using (var ms = new MemoryStream(File.ReadAllBytes(file)))
                using (var src = new Bitmap(ms))
                using (var b = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb))
                {
                    using (Graphics g = Graphics.FromImage(b)) g.DrawImage(src, 0, 0, src.Width, src.Height);
                    int w, h; byte[] gray = PicMatch.ToGray(b, out w, out h);
                    if (PicMatch.IsUsable(gray)) p = new PicMatch.Pic { Name = r.Photo, Px = gray, W = w, H = h };
                }
            }
            catch (Exception e) { Store.Log("조건 자동 누르기 사진 " + e.Message); }
            lock (gate) picCache[r.Id] = new KeyValuePair<long, PicMatch.Pic>(stamp, p);
            return p;
        }

        // 회색 화면에서 사진 찾기 + 같은 모양이 또 있는지(찾은 자리를 지우고 한 번 더 찾음) — 순수 계산이라 가짜 그림으로 시험
        internal static bool MatchUnique(byte[] gray, int w, int h, PicMatch.Pic p, double need, out Point center, out double score, out bool twice)
        {
            twice = false;
            if (!PicMatch.Judge(gray, w, h, p, need, out score, out center)) return false;
            byte[] g2 = (byte[])gray.Clone();
            int hw = (int)(p.W * 0.65) + 2, hh = (int)(p.H * 0.65) + 2;
            for (int y = Math.Max(0, center.Y - hh); y < Math.Min(h, center.Y + hh); y++)
                for (int x = Math.Max(0, center.X - hw); x < Math.Min(w, center.X + hw); x++) g2[y * w + x] = 128;
            double s2; Point c2;
            PicMatch.Judge(g2, w, h, p, 0.5, out s2, out c2);
            if (s2 >= need - 0.04) { twice = true; return false; }
            return true;
        }

        static Cand FindByShape(Win w, AutoPressRule r, out bool twice)
        {
            twice = false;
            PicMatch.Pic p = PicOf(r);
            if (p == null) return null;
            Rectangle rect;
            using (Bitmap b = WindowShot(w.Handle, out rect))
            {
                if (b == null) return null;
                int bw, bh; byte[] gray = PicMatch.ToGray(b, out bw, out bh);
                Point c; double sc;
                if (!MatchUnique(gray, bw, bh, p, r.Need, out c, out sc, out twice)) return null;
                var cand = new Cand { Win = w, Score = sc, Screen = new Point(rect.X + c.X, rect.Y + c.Y), Bounds = new Rectangle(rect.X + c.X - p.W / 2, rect.Y + c.Y - p.H / 2, p.W, p.H) };
                try
                {
                    UIA.AutomationElement el = UIA.AutomationElement.FromPoint(new System.Windows.Point(cand.Screen.X, cand.Screen.Y));
                    if (el != null) { cand.El = el; cand.Names = NamesAround(el); }
                }
                catch { }
                return cand;
            }
        }

        // 누르기 직전 재확인: 같은 창·같은 자리에 아직 그대로 있나(글자·모양은 다시 찾아 하나뿐이고 같은 자리인지)
        static bool Verify(Cand f)
        {
            if (!OnTop(f.Win.Handle, f.Screen)) return false;
            if (!string.Equals(TitleOf(f.Win.Handle), f.Win.Title, StringComparison.Ordinal)) return false;
            Look look = f.Look;
            if (look.Find == AutoPressRule.FindButton)
            {
                try
                {
                    var cur = f.El.Current;
                    if (!cur.IsEnabled || cur.IsOffscreen || !string.Equals(cur.Name, look.Text, StringComparison.OrdinalIgnoreCase)) return false;
                    System.Windows.Rect b = cur.BoundingRectangle;
                    return Math.Abs(b.X - f.Bounds.X) <= 3 && Math.Abs(b.Y - f.Bounds.Y) <= 3;
                }
                catch { return false; }
            }
            if (look.Find == AutoPressRule.FindWord)
            {
                string note; var again = FindWordIn(f.Win, look, out note);
                return again.Count == 1 && Math.Abs(again[0].Screen.X - f.Screen.X) <= 4 && Math.Abs(again[0].Screen.Y - f.Screen.Y) <= 4;
            }
            bool twice; Cand a2 = FindByShape(f.Win, look.Rule, out twice);
            return a2 != null && !twice && Math.Abs(a2.Screen.X - f.Screen.X) <= 4 && Math.Abs(a2.Screen.Y - f.Screen.Y) <= 4;
        }

        // 배경 누르기(커서 안 움직임) 먼저 → 안 되면 조건이 허락했을 때만 진짜 클릭(사람 우선) · 결과 글자, null=취소, "!이유"=못 누름
        static string Press(AutoPressRule r, Cand f, CancellationToken ct)
        {
            lock (pressLock)
            {
                if (ct.IsCancellationRequested) return null;
                if (!Verify(f)) return null;
                if (DryRun || r.Test) return "시험(안 누름)";
                if (Invoke(f)) return "배경 누르기";
                if (!r.RealClick) return "!👀 찾았지만 배경 누르기가 안 되는 곳이에요 (고치기에서 ‘진짜 클릭’을 켜면 눌러요)";
                return RealClick(r, f, ct);
            }
        }

        internal static bool Invoke(Cand f)
        {
            try
            {
                UIA.AutomationElement el = f.El;
                for (int d = 0; el != null && d < 4; d++)
                {
                    var cur = el.Current;
                    if (cur.ControlType == UIA.ControlType.Window) break;
                    System.Windows.Rect b = cur.BoundingRectangle;
                    if (b.Width > 0 && b.Height > 0 && b.Width <= 700 && b.Height <= 260 && b.Contains(new System.Windows.Point(f.Screen.X, f.Screen.Y)) && cur.IsEnabled)
                    {
                        // ⚠ 옛 Win32·WinForms 버튼은 Windows 의 대리 누르기가 초점을 빼앗고 가짜 Alt 키(SendInput)까지 보냄 → 쓰지 않고
                        //    그 버튼 창에 BM_CLICK 메시지만 직접 보냄(커서·키보드·초점 안 건드림). 버튼 창이 아니면 배경 누르기 포기.
                        string fw = cur.FrameworkId ?? "";
                        if (fw == "Win32" || fw == "WinForm" || fw.Length == 0) return ClickMessage(new IntPtr(cur.NativeWindowHandle));
                        object pat;
                        if (el.TryGetCurrentPattern(UIA.InvokePattern.Pattern, out pat)) { ((UIA.InvokePattern)pat).Invoke(); return true; }
                    }
                    el = UIA.TreeWalker.ControlViewWalker.GetParent(el);
                }
            }
            catch (Exception e) { Store.Log("조건 자동 누르기 배경 누르기 " + e.GetType().Name + ": " + e.Message); }
            return false;
        }

        // 누름 버튼(BUTTON 창 · 체크/라디오/그룹 아님)에만 BM_CLICK · 2초 안에 답 없으면 포기
        static bool ClickMessage(IntPtr h)
        {
            if (h == IntPtr.Zero || !IsWindowVisible(h) || !IsWindowEnabled(h)) return false;
            var sb = new StringBuilder(128); GetClassName(h, sb, sb.Capacity);
            string cls = sb.ToString();
            if (cls.IndexOf("button", StringComparison.OrdinalIgnoreCase) < 0) return false;
            int type = GetWindowLong(h, -16) & 0x0F;                    // GWL_STYLE · BS_TYPEMASK
            if (type >= 2 && type <= 0xA) return false;                 // 체크·라디오·그룹 등은 빼고 누름 버튼(기본·직접 그림·나눔·명령 링크)만
            IntPtr res;
            return SendMessageTimeout(h, 0x00F5 /*BM_CLICK*/, IntPtr.Zero, IntPtr.Zero, 0x0002 /*SMTO_ABORTIFHUNG*/, 2000, out res) != IntPtr.Zero;
        }

        static bool HumanHolding() { return Control.MouseButtons != MouseButtons.None || Control.ModifierKeys != Keys.None; }

        // 🖱 진짜 클릭: 손 뗀 지 충분 · 아무 버튼·보조키도 안 잡고 있음 · 다른 봇 조작 중 아님 → '봇 조작 중' 표시 0.4초 → 다시 확인 → 클릭 → 커서 원위치
        static string RealClick(AutoPressRule r, Cand f, CancellationToken ct)
        {
            int need = NeedIdleMs();
            if (HumanIdleMs() < need || HumanHolding()) return "!🙋 직접 쓰시는 중이라 기다려요";
            if (BotBannerKit.BotControl.IsOn) return "!⏸ 다른 자동 조작이 진행 중이라 기다려요";
            Point old; if (!GetCursorPos(out old)) return "!⚠ 마우스 커서 자리를 못 읽어서 안 눌렀어요";
            bool moved = false, down = false; string result = null;
            BotBannerKit.BotControl.Begin("척척 조건 자동 누르기", "‘" + (r.Name.Length > 0 ? r.Name : r.What) + "’ 누르는 중");
            try
            {
                if (ct.WaitHandle.WaitOne(400)) return null;
                if (BotBannerKit.BotControl.Halted || HumanIdleMs() < need || HumanHolding()) return "!🙋 직접 쓰시는 중이라 기다려요";
                if (!Verify(f)) return null;
                moved = true;
                if (!SetCursorPos(f.Screen.X, f.Screen.Y)) throw new InvalidOperationException("마우스 커서를 옮기지 못했어요");
                Thread.Sleep(40);
                mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); down = true; Thread.Sleep(40);
                mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); down = false; Thread.Sleep(40);
                result = "진짜 클릭";
            }
            finally
            {
                try { if (down) mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); } catch { }
                try { if (moved && !SetCursorPos(old.X, old.Y)) Store.Log("조건 자동 누르기: 커서 원위치 실패"); } catch { }
                try { BotBannerKit.BotControl.End(); } catch { }
            }
            return result;
        }

        // Windows 의 '마지막 입력' 시각(가짜 입력도 포함 → 더 조심스러운 쪽) · 훅 없음
        static int DefaultHumanIdle()
        {
            var info = new LastInput { Size = (uint)Marshal.SizeOf(typeof(LastInput)) };
            if (!GetLastInputInfo(ref info)) return 0;
            int ms = unchecked((int)((uint)Environment.TickCount - info.Time));
            return ms < 0 ? 0 : ms;
        }

        // 잠금 화면·UAC 같은 다른 데스크톱이면 false
        internal static bool IsUnlocked()
        {
            IntPtr desktop = OpenInputDesktop(0, false, 1); // DESKTOP_READOBJECTS
            if (desktop == IntPtr.Zero) return false;
            try
            {
                int needed;
                var name = new StringBuilder(128);
                return GetUserObjectInformation(desktop, 2, name, name.Capacity * 2, out needed) && string.Equals(name.ToString(), "Default", StringComparison.OrdinalIgnoreCase);
            }
            finally { CloseDesktop(desktop); }
        }

        // 🙋 척척의 기존 설정 '매크로사람우선대기'와 같은 값(최소 1.5초)
        internal static int NeedIdleMs() { return Math.Max(1500, MacroEngine.ReadPause("매크로사람우선대기", 1500)); }

        static void LogLine(string what, string title, string how, double score)
        {
            try
            {
                Directory.CreateDirectory(PhotoDir);
                string t = title.Length > 40 ? title.Substring(0, 40) + "…" : title;
                File.AppendAllText(Path.Combine(PhotoDir, "기록.txt"), Now().ToString("MM/dd HH:mm:ss", CultureInfo.InvariantCulture) + "\t" + what + "\t" + t + "\t" + how
                    + (score < 1 ? "\t" + score.ToString("0.00", CultureInfo.InvariantCulture) : "") + Environment.NewLine, Encoding.UTF8);
            }
            catch { }
        }

        internal static string LastLog(int n)
        {
            try
            {
                string f = Path.Combine(PhotoDir, "기록.txt");
                if (!File.Exists(f)) return "";
                var lines = File.ReadAllLines(f, Encoding.UTF8);
                return string.Join("\n", lines.Skip(Math.Max(0, lines.Length - n)).Reverse().Select(x => x.Replace('\t', ' ')).ToArray());
            }
            catch { return ""; }
        }

        // 👀 위치만 보기: 지금은 척척이 맨 앞이라, 바로 뒤에 있던 창(영역을 골랐으면 그 영역에 걸친 창)을 '맨 앞 창'으로 봐요
        internal static IntPtr WindowBehind(Rectangle within)
        {
            IntPtr found = IntPtr.Zero;
            uint me = (uint)Process.GetCurrentProcess().Id;
            EnumWindows(delegate (IntPtr h, IntPtr l)
            {
                if (!IsWindowVisible(h) || IsIconic(h)) return true;
                int cloaked; if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == me) return true;
                if ((GetWindowLong(h, -20) & (0x80 | 0x20 | 0x8)) != 0) return true;   // 도구 창 · 마우스 통과 · 늘 위(작업 표시줄·겹침 표시)
                string t = TitleOf(h);
                if (t.Length == 0 || t == "Program Manager") return true;
                WRect wr; if (!GetWindowRect(h, out wr) || wr.R - wr.L < 200 || wr.B - wr.T < 100) return true;
                if (!within.IsEmpty && !within.IntersectsWith(Rectangle.FromLTRB(wr.L, wr.T, wr.R, wr.B))) return true;
                found = h;
                return false;
            }, IntPtr.Zero);
            return found;
        }
        internal static Func<Rectangle, IntPtr> Behind = WindowBehind;   // 시험에서는 시험 창으로 바꿔요
        internal static string TitleFor(IntPtr h) { return h == IntPtr.Zero ? "" : TitleOf(h); }

        // ── 📝 매크로 단계 '이 단어가 보이면 클릭': 맨 앞 창 안에서 그 글자를 찾아(최대 timeoutSec초) 배경 누르기 → 안 되면 매크로의 클릭으로 ──
        // 막는 창 목록·둘 이상이면 안 누름은 조건 자동 누르기와 같음. 결과는 한 줄(✅로 시작하면 누름).
        internal static Func<IntPtr> FrontHandle = GetForegroundWindow;   // 시험에서는 시험 창으로 바꿔요
        internal static string MacroWord(string word, int timeoutSec, Func<bool> cancelled, Func<Point, bool> click, string area = "front")
        {
            return MacroWordRun(word, timeoutSec, cancelled, click, area, null, false);
        }
        internal const int ShowBeforeClickMs = 400;          // 자리를 먼저 보여 주고 이만큼 뒤에 눌러요
        // show = 누를 자리(화면 좌표) 표시 · lookOnly = 누르지 않고 한 번 찾아 자리만(front = 어느 창에서 찾을지)
        internal static string MacroWordRun(string word, int timeoutSec, Func<bool> cancelled, Func<Point, bool> click, string area,
            Action<Rectangle> show, bool lookOnly, Func<IntPtr> front = null)
        {
            try { return MacroWordRunCore(word, timeoutSec, cancelled, click, area, show, lookOnly, front); }
            finally { FindFx.End(); }   // 효과 C: 어떻게 끝나든 훑는 빛·'다시 찾는 중' 표시는 걷어요(설정 › 움직임 › 글자 찾기 빛·밑줄)
        }
        static string MacroWordRunCore(string word, int timeoutSec, Func<bool> cancelled, Func<Point, bool> click, string area,
            Action<Rectangle> show, bool lookOnly, Func<IntPtr> front)
        {
            word = (word ?? "").Trim();
            if (word.Length == 0) return "⚠ 찾을 글자가 비어 있어요";
            string bad = AutoPressSafety.Danger(word);
            if (bad != null) return "⛔ ‘" + bad + "’ 낱말은 자동으로 누르지 않아요";
            var look = new Look { Find = AutoPressRule.FindWord, Text = word };
            bool picked = area != null && area.StartsWith("r:");
            if (picked && !ImageFind.TryRect(area.Substring(2), out look.Within)) return "⚠ 찾는 범위를 읽을 수 없어 안 눌렀어요\n→ 매크로 편집에서 '영역 고르기'로 다시 골라 주세요.";
            var sw = Stopwatch.StartNew();
            uint me = (uint)Process.GetCurrentProcess().Id;
            string last = "⏱ " + Math.Max(1, timeoutSec) + "초 안에 " + (picked ? "고른 영역에서 " : "") + "‘" + word + "’" + AutoPressRule.Josa(word, "이", "가") + " 안 보여서 건너뛰었어요\n→ 매크로 편집에서 이 동작의 '지금 찾아보기'로 확인하고, 계속 못 읽으면 '그림 보이면 클릭'으로 찍어 주세요.";
            bool swept = false; Rectangle seen = Rectangle.Empty;   // 효과 C: 처음 한 번만 훑는 빛 · 못 찾았을 때 시계를 둘 창 자리
            do
            {
                if (cancelled()) return "⏹ 멈췄어요";
                IntPtr fg = (front ?? FrontHandle)();
                IntPtr top = fg == IntPtr.Zero ? IntPtr.Zero : GetAncestor(fg, 2);
                uint pid = 0; if (top != IntPtr.Zero) GetWindowThreadProcessId(top, out pid);
                WRect wr;
                if (top != IntPtr.Zero && (pid != me || AllowOwnProcess) && GetWindowRect(top, out wr))
                {
                    var w = new Win { Handle = top, Title = TitleOf(top), Proc = ProcName(top), Rect = new Rectangle(wr.L, wr.T, wr.R - wr.L, wr.B - wr.T) };
                    string b1 = AutoPressSafety.Danger(w.Title);
                    if (b1 != null) return "⛔ 창 제목에 ‘" + b1 + "’이(가) 있어 안 눌렀어요";
                    if (AutoPressSafety.BlockedProcess(w.Proc)) return "⛔ 보안·설치 관련 프로그램이라 안 눌렀어요";
                    seen = picked && !look.Within.IsEmpty ? look.Within : w.Rect;
                    if (!swept) { swept = true; FindFx.Sweep(seen); }
                    string note; var hits = FindWordIn(w, look, out note, true);
                    if (hits.Count > 1)
                    {
                        if (lookOnly && show != null) foreach (var h in hits.Take(5)) show(h.Bounds);
                        return "🤔 ‘" + word + "’" + AutoPressRule.Josa(word, "이", "가") + " " + hits.Count + "개 보여서 안 눌렀어요";
                    }
                    if (note != null && hits.Count == 0 && (lookOnly || note.StartsWith("⚠ 이 PC"))) return note;
                    if (hits.Count == 1)
                    {
                        Cand c = hits[0]; c.Look = look;
                        if (OnTop(top, c.Screen))
                        {
                            string b2 = AutoPressSafety.Danger(c.Names.ToArray());
                            if (b2 != null) return "⛔ 글자 둘레에 ‘" + b2 + "’이(가) 있어 안 눌렀어요";
                            if (show != null) show(c.Bounds);
                            if (lookOnly) return "👀 ‘" + word + "’ 자리를 찾았어요 (" + c.Screen.X + ", " + c.Screen.Y + ")";
                            if (DryRun) return "✅ 시험(안 누름) " + c.Screen.X + "," + c.Screen.Y;
                            if (show != null)
                            {
                                for (int i = 0; i < ShowBeforeClickMs / 100 && !cancelled(); i++) Thread.Sleep(100);
                                if (cancelled()) return "⏹ 멈췄어요";
                                if (!OnTop(top, c.Screen)) continue;       // 그 사이 다른 창이 덮었으면 처음부터
                            }
                            if (Invoke(c)) { FindFx.Clicked(); return "✅ ‘" + word + "’ 배경 누르기"; }
                            bool clickedOk = click(c.Screen);
                            if (clickedOk) FindFx.Clicked();
                            return clickedOk ? "✅ ‘" + word + "’ 클릭" : "⏹ 멈췄어요";
                        }
                        if (lookOnly) return "⚠ 글자는 있는데 다른 창에 가려져 있어요";
                    }
                }
                if (lookOnly) return top == IntPtr.Zero ? "⚠ 찾아볼 창이 없어요" : "⚠ " + (picked ? "고른 영역에서 " : "") + "‘" + word + "’" + AutoPressRule.Josa(word, "을", "를") + " 못 찾았어요";
                if (!seen.IsEmpty) FindFx.Miss((int)Math.Ceiling(Math.Max(0, Math.Max(1, timeoutSec) - sw.ElapsedMilliseconds / 1000.0)), seen);   // 효과 C: 다시 찾는 중 시계
                for (int i = 0; i < 7 && !cancelled(); i++) Thread.Sleep(100);
            } while (sw.ElapsedMilliseconds < Math.Max(1, timeoutSec) * 1000L);
            return last;
        }

        // ── 👉 화면에서 한 번 가리켜 등록: 그 점의 창·프로그램·버튼 이름·모양 사진을 읽어 조건 초안을 만듦(누르지는 않음) ──
        internal static AutoPressRule Draft(Point pt, out Bitmap photo, out string why)
        {
            photo = null; why = null;
            IntPtr at = WindowFromPoint(new WPt { X = pt.X, Y = pt.Y });
            IntPtr win = at == IntPtr.Zero ? IntPtr.Zero : GetAncestor(at, 2);
            if (win == IntPtr.Zero) { why = "가리킨 곳에서 창을 찾지 못했어요."; return null; }
            uint pid; GetWindowThreadProcessId(win, out pid);
            if (pid == (uint)Process.GetCurrentProcess().Id && !AllowOwnProcess) { why = "척척 자신의 창은 등록할 수 없어요."; return null; }
            string title = TitleOf(win).Trim(), proc = ProcName(win);
            if (title.Length == 0) { why = "제목이 없는 창이라 어느 창인지 정할 수 없어요. 다른 버튼을 골라 주세요."; return null; }
            if (AutoPressSafety.BlockedProcess(proc)) { why = "보안·설치 관련 프로그램(" + proc + ")은 자동 누르기를 만들 수 없어요."; return null; }
            string bad = AutoPressSafety.Danger(title);
            if (bad != null) { why = "창 제목에 ‘" + bad + "’이(가) 있어요. 돈·로그인·약관·삭제·보안 관련 창은 자동으로 누르지 않아요."; return null; }

            var r = new AutoPressRule { WinKey = title.Length > 40 ? title.Substring(0, 40) : title, Proc = proc };
            Rectangle box = Rectangle.Empty;
            try
            {
                UIA.AutomationElement el = UIA.AutomationElement.FromPoint(new System.Windows.Point(pt.X, pt.Y));
                for (int d = 0; el != null && d < 4; d++)
                {
                    var cur = el.Current;
                    if (cur.ControlType == UIA.ControlType.Window) break;
                    if (IsPressableType(cur.ControlType) && !string.IsNullOrWhiteSpace(cur.Name))
                    {
                        string b2 = AutoPressSafety.Danger(NamesAround(el).ToArray());
                        if (b2 != null) { why = "버튼 둘레에 ‘" + b2 + "’ 글자가 있어요. 돈·로그인·약관·삭제·보안 관련 버튼은 자동으로 누르지 않아요."; return null; }
                        r.Text = cur.Name.Trim(); r.Kind = cur.ControlType.ProgrammaticName;
                        System.Windows.Rect b = cur.BoundingRectangle;
                        box = new Rectangle((int)b.X, (int)b.Y, (int)b.Width, (int)b.Height);
                        break;
                    }
                    el = UIA.TreeWalker.ControlViewWalker.GetParent(el);
                }
            }
            catch { }
            r.Find = r.Text.Length > 0 ? AutoPressRule.FindButton : AutoPressRule.FindShape;
            r.Name = r.Text.Length > 0 ? r.Text : "가리킨 버튼";
            // 모양 사진: 버튼 칸(알맞은 크기면) 또는 가리킨 점 둘레 96×40 — 그 창만 찍은 그림에서 잘라냄
            Rectangle wr;
            using (Bitmap shot = WindowShot(win, out wr))
            {
                if (shot != null)
                {
                    Rectangle crop = box.Width >= 12 && box.Height >= 10 && box.Width <= 400 && box.Height <= 160 ? box : new Rectangle(pt.X - 48, pt.Y - 20, 96, 40);
                    crop.Offset(-wr.X, -wr.Y);
                    crop = Rectangle.Intersect(crop, new Rectangle(0, 0, shot.Width, shot.Height));
                    if (crop.Width >= 12 && crop.Height >= 10)
                    {
                        Bitmap part = shot.Clone(crop, PixelFormat.Format32bppArgb);
                        int w, h; byte[] g = PicMatch.ToGray(part, out w, out h);
                        if (PicMatch.IsUsable(g)) photo = part; else part.Dispose();
                    }
                }
            }
            if (r.Find == AutoPressRule.FindShape && photo == null) { why = "버튼 글자를 읽지 못했고, 모양도 무늬가 거의 없어 등록할 수 없어요. 버튼 한가운데를 다시 가리켜 주세요."; return null; }
            return r;
        }

        // 사진 저장(조건 id 이름으로) — 성공하면 파일 이름
        internal static string SavePhoto(string id, Bitmap photo)
        {
            Directory.CreateDirectory(PhotoDir);
            string name = id + ".png";
            photo.Save(Path.Combine(PhotoDir, name), ImageFormat.Png);
            lock (gate) picCache.Remove(id);
            return name;
        }

        // 지금 보이는 창 제목(고르기용) — 열려 있는 창 목록
        internal static List<string> OpenWindowTitles() { return PicMatch.OpenWindowTitles().Where(t => AutoPressSafety.Danger(t) == null).ToList(); }

        // 시험용: 상태·한도 비우기
        internal static void ResetForTest() { lock (gate) { rules = null; states.Clear(); nextCheck.Clear(); picCache.Clear(); limits.Clear(); waitFrom.Clear(); elseTold.Clear(); testAt.Clear(); } }
    }

    // 🧪 '누를 뻔한 곳' 잠깐 보여 주기: 빨간 테두리 · 마우스 통과 · 초점 안 뺏음 · 3초 뒤 사라짐
    internal sealed class AutoPressSpot : Form
    {
        internal static readonly List<AutoPressSpot> Marks = new List<AutoPressSpot>();
        internal static readonly Color Red = Color.FromArgb(230, 40, 40), Orange = Color.FromArgb(235, 130, 0);
        readonly System.Windows.Forms.Timer life = new System.Windows.Forms.Timer { Interval = 3000 };
        readonly Color color;
        internal readonly string Caption;
        Rectangle frame, tag;
        bool dot;                       // 누를 곳(가운데) 점
        internal const int PressMs = 1500;
        // 🎯 실행·위치만 보기: 누를 자리를 테두리 + 가운데 점 + 낱말로 잠깐 (마우스 통과라 클릭을 안 가로채요)
        internal static void Press(Rectangle r, string word, int ms = PressMs)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            var spot = new AutoPressSpot(r, Red, "여기 누름 · ‘" + word + "’");
            spot.dot = true;
            spot.life.Stop(); spot.life.Interval = ms; spot.life.Start();
            Marks.Add(spot);
            spot.Show();
        }
        AutoPressSpot(Rectangle r, Color color, string caption)
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = Color.Magenta; TransparencyKey = Color.Magenta;
            this.color = color; Caption = caption;
            r.Inflate(6, 6);
            Rectangle box = r;
            if (!string.IsNullOrEmpty(caption))
            {
                // 12/9 테두리 위(자리가 없으면 아래)에 '92%' 같은 글을 붙여요
                Size s = TextRenderer.MeasureText(caption, Theme.Bold(10f)); s.Width += 8; s.Height += 4;
                bool above = r.Y - s.Height >= SystemInformation.VirtualScreen.Y;
                box = new Rectangle(r.X, above ? r.Y - s.Height : r.Y, Math.Max(r.Width, s.Width), r.Height + s.Height);
                tag = new Rectangle(0, above ? 0 : r.Height, s.Width, s.Height);
                frame = new Rectangle(0, above ? s.Height : 0, r.Width, r.Height);
                life.Interval = 5000;
            }
            else frame = new Rectangle(0, 0, r.Width, r.Height);
            Bounds = box;
            life.Tick += delegate { Close(); };
            life.Start();
            Disposed += delegate { life.Dispose(); Marks.Remove(this); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x08000000 | 0x20 | 0x80000 | 0x80 | 0x8; return cp; }   // 초점 X · 마우스 통과 · 겹침 · 작업 표시줄 X · 맨 위
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (var pen = new Pen(color, 3)) e.Graphics.DrawRectangle(pen, frame.X + 1, frame.Y + 1, frame.Width - 3, frame.Height - 3);
            if (dot)
            {
                var at = new Rectangle(frame.X + frame.Width / 2 - 5, frame.Y + frame.Height / 2 - 5, 10, 10);
                using (var fill = new SolidBrush(color)) e.Graphics.FillEllipse(fill, at);
                e.Graphics.DrawEllipse(Pens.White, at);
            }
            if (string.IsNullOrEmpty(Caption)) return;
            using (var fill = new SolidBrush(color)) e.Graphics.FillRectangle(fill, tag);
            TextRenderer.DrawText(e.Graphics, Caption, Theme.Bold(10f), tag, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
        internal static void Flash(Rectangle r) { Clear(); Add(r, Red, null); }
        internal static void Clear() { foreach (AutoPressSpot s in Marks.ToArray()) s.Close(); Marks.Clear(); }
        // 먼저 보인 표시를 두고 하나 더(찾은 곳 + 비슷한 곳)
        internal static void Add(Rectangle r, Color color, string caption)
        {
            if (r.Width <= 0 || r.Height <= 0) return;
            var spot = new AutoPressSpot(r, color, caption);
            Marks.Add(spot);
            spot.Show();
        }
    }

    // ───────── 목록 창: 켜고 끄기 · 지금 상태 · 마지막 누름 · 추가(가리키기 / 단어) · 고치기 · 지우기 · ⛔ 모두 멈춤 ─────────
    internal sealed class AutoPressForm : WorkToolForm
    {
        readonly ListView list = new ListView { View = View.Details, CheckBoxes = true, FullRowSelect = true, HideSelection = false, MultiSelect = false };
        readonly Label recent = new Label { AutoSize = false, ForeColor = Theme.Sub, Font = Theme.Font(9f), UseMnemonic = false };
        readonly FamilyCard listCard = new FamilyCard("조건 목록") { Dock = DockStyle.Fill };
        const string Guide = "원하는 버튼·글자가 화면에 나타나면 척척이 대신 눌러요. ‘버튼 가리켜 추가’는 그 버튼을 한 번 클릭해 등록(그때는 안 눌러요), ‘단어로 추가’는 ‘다음’ 같은 글자를 적어 등록해요.\n"
            + "새 규칙은 시험 모드로 시작해요(보이면 알림·기록만). 한 주쯤 지켜본 뒤 고치기에서 ‘진짜 누르기’로 바꾸세요. 결제·로그인·약관·삭제·보안 창은 늘 안 눌러요 · 급하면 ‘모두 멈춤’(Ctrl+Alt+F10도 같음).";
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 700 };
        readonly Func<string[]> macroNames;
        bool filling, ready;
        internal static Func<Point?> PickPoint = delegate { return MacroClickCapture.Pick(null); };   // 시험에서 가짜 점으로 바꿈

        internal AutoPressForm(Func<string[]> macroNames) : base("조건 자동 누르기", 620, Guide)
        {
            this.macroNames = macroNames;
            ClientSize = new Size(860, ClientSize.Height); MinimumSize = new Size(780, ClientSize.Height + 40);
            list.Columns.Add("켬 · 이름", 130); list.Columns.Add("창", 110); list.Columns.Add("조건", 220);
            list.Columns.Add("방식", 70); list.Columns.Add("몇 번", 80); list.Columns.Add("지금 상태", 200);
            list.AccessibleName = "조건 목록"; recent.AccessibleName = "최근 기록";
            list.Dock = DockStyle.Fill; recent.Dock = DockStyle.Fill;
            var tools = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
            var tips = new ToolTip { AutoPopDelay = 15000 };
            Disposed += delegate { tips.Dispose(); };
            Action<string, FamilyKind, Action, string> tool = delegate (string text, FamilyKind kind, Action click, string tip)
            {
                var b = new FamilyButton(text, kind);
                b.Click += delegate { click(); };
                tips.SetToolTip(b, tip);
                tools.Controls.Add(b);
            };
            tool("＋ 버튼 가리켜 추가", FamilyKind.Primary, AddByPointing, "누를 버튼을 한 번 클릭해 등록해요. 그때는 실제로 누르지 않아요.");
            tool("＋ 단어로 추가", FamilyKind.Normal, AddByWord, "‘다음’ 같은 글자를 적어 등록해요.");
            tool("고치기", FamilyKind.Normal, EditSelected, "고른 조건을 바꿔요. 두 번 눌러도 돼요.");
            tool("지우기", FamilyKind.Danger, DeleteSelected, "고른 조건을 지워요. 먼저 물어봐요.");
            listCard.Controls.Add(list); listCard.Controls.Add(tools);
            list.BringToFront();
            var recentCard = new FamilyCard("최근 기록") { Dock = DockStyle.Bottom, Height = 104 };
            recentCard.Controls.Add(recent);
            recent.BringToFront();
            Body.Controls.Add(listCard);
            Body.Controls.Add(new Panel { Dock = DockStyle.Bottom, Height = 8 });
            Body.Controls.Add(recentCard);
            tips.SetToolTip(AddAction("■ 모두 멈춤 (Ctrl+Alt+F10)", 112, delegate { int n = AutoPress.StopAll("⛔ 모두 멈춤으로 껐어요"); Fill(); result.Text = n > 0 ? "켜져 있던 조건 " + n + "개를 모두 껐어요." : "켜져 있는 조건이 없어요."; }, false),
                "켜져 있는 조건을 한 번에 모두 꺼요.");
            // 창이 처음 그려질 때(목록 손잡이 만들기) 체크 이벤트가 저절로 오므로, 화면에 다 뜬 뒤 사람이 바꾼 것만 받음 · 목록 다시 채우기는 이벤트 밖에서
            list.ItemChecked += delegate (object s, ItemCheckedEventArgs e)
            {
                if (filling || !ready || !(e.Item.Tag is string)) return;
                string id = (string)e.Item.Tag; bool on = e.Item.Checked;
                var cur = AutoPress.Get(id); if (cur == null || cur.On == on) return;
                AutoPress.SetOn(id, on);
                BeginInvoke(new Action(Fill));
            };
            Shown += delegate { ready = true; list.BackColor = Family.Card; };
            list.DoubleClick += delegate { EditSelected(); };
            tick.Tick += delegate { RefreshStates(); };
            tick.Start();
            Disposed += delegate { tick.Stop(); tick.Dispose(); };
            Fill();
        }

        static string ModeText(AutoPressRule r) { return (r.Test ? "시험" : "누르기") + (r.MacroSlot < 0 ? "" : " → M" + Slots.Nums[r.MacroSlot]); }

        internal void Fill()
        {
            filling = true;
            string sel = list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag as string : null;
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var r in AutoPress.Snapshot())
            {
                var it = new ListViewItem(r.Name.Length > 0 ? r.Name : r.What) { Tag = r.Id, Checked = r.On };
                it.SubItems.Add(r.WinKey + (r.Proc.Length > 0 ? " (" + r.Proc + ")" : ""));
                string sentence = r.Sentence; int cut = sentence.IndexOf(" (시험 모드");
                it.SubItems.Add((cut > 0 ? sentence.Substring(0, cut) : sentence) + (r.RealClick ? " · 진짜 클릭 허용" : ""));
                it.SubItems.Add(ModeText(r));
                it.SubItems.Add(r.RepeatText);
                it.UseItemStyleForSubItems = false;
                SetState(it.SubItems.Add(""), StateText(r));
                it.ToolTipText = r.Sentence;
                if (r.Id == sel) it.Selected = true;
                list.Items.Add(it);
            }
            list.ShowItemToolTips = true;
            if (list.Items.Count == 0) list.Items.Add(new ListViewItem("아직 조건이 없어요 — ‘버튼 가리켜 추가’나 ‘단어로 추가’를 눌러 주세요"));
            list.EndUpdate();
            filling = false;
            RefreshStates();
        }

        static string StateText(AutoPressRule r)
        {
            string s = AutoPress.StateOf(r.Id);
            if (!r.On && (s.Length == 0 || s.StartsWith("🟢") || s.StartsWith("👀") || s.StartsWith("🔍") || s.StartsWith("⏳"))) s = "⚪ 꺼짐";
            if (r.On && s.Length == 0) s = "🟢 켜는 중…";
            string last = r.LastAt == DateTime.MinValue ? "" : " · 마지막 " + r.LastAt.ToString("MM-dd HH:mm", CultureInfo.InvariantCulture) + " (" + r.Count + "번)";
            return s + last;
        }

        // 상태 그림글자는 색 점으로
        static void SetState(ListViewItem.ListViewSubItem cell, string raw)
        {
            string rest; Color dot;
            if (Family.Split(raw, out rest, out dot)) { raw = "● " + rest; if (cell.ForeColor != dot) cell.ForeColor = dot; }
            if (cell.Text != raw) cell.Text = raw;
        }

        void RefreshStates()
        {
            if (IsDisposed) return;
            var snap = AutoPress.Snapshot().ToDictionary(x => x.Id);
            foreach (ListViewItem it in list.Items)
            {
                string id = it.Tag as string; AutoPressRule r;
                if (id == null || !snap.TryGetValue(id, out r)) continue;
                if (it.Checked != r.On) { filling = true; it.Checked = r.On; filling = false; }
                if (it.SubItems.Count > 5) SetState(it.SubItems[5], StateText(r));
            }
            int on = snap.Values.Count(x => x.On);
            listCard.Info.Text = (on > 0 ? "🟢 " : "⚪ ") + "켜짐 " + on + " · 꺼짐 " + (snap.Count - on);
            string all = on == 0 ? "⚪ 켜진 조건이 없어요" : AutoPress.Overall + " · 켜진 조건 " + on + "개";
            if (result.Text != all && !result.Text.StartsWith("켜져 있던") && !result.Text.StartsWith("⚠") && !result.Text.StartsWith("추가") && !result.Text.StartsWith("고쳤")) result.Text = all;
            string rec = AutoPress.LastLog(3);
            rec = rec.Length == 0 ? "아직 기록이 없어요." : rec;
            if (recent.Text != rec) recent.Text = rec;
        }

        AutoPressRule Selected()
        {
            if (list.SelectedItems.Count == 0) return null;
            string id = list.SelectedItems[0].Tag as string;
            return id == null ? null : AutoPress.Get(id);
        }

        void DeleteSelected()
        {
            var r = Selected(); if (r == null) { result.Text = "지울 조건을 먼저 골라 주세요."; return; }
            if (SkinBox.Show(this, "‘" + (r.Name.Length > 0 ? r.Name : r.What) + "’ 조건을 지울까요?", "조건 자동 누르기", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            AutoPress.Remove(r.Id); Fill(); result.Text = "지웠어요.";
        }

        void EditSelected()
        {
            var r = Selected(); if (r == null) { result.Text = "고칠 조건을 먼저 골라 주세요."; return; }
            using (var f = new AutoPressEditForm(r, null, macroNames()))
            {
                Soft.Skin(f);
                if (f.ShowDialog(this) == DialogResult.OK) { AutoPress.Put(f.Rule); Fill(); result.Text = "고쳤어요."; }
            }
        }

        void AddByWord()
        {
            var draft = new AutoPressRule { Find = AutoPressRule.FindWord, Name = "", Text = "다음" };
            using (var f = new AutoPressEditForm(draft, null, macroNames()))
            {
                Soft.Skin(f);
                if (f.ShowDialog(this) != DialogResult.OK) { result.Text = "추가를 취소했어요."; return; }
                AutoPress.Put(f.Rule);
            }
            Fill();
            result.Text = "추가했어요. 시험 모드라 보이면 알림·기록만 해요.";
        }

        void AddByPointing()
        {
            Hide();
            Point? pt = null;
            try { Application.DoEvents(); Thread.Sleep(200); pt = PickPoint(); }
            finally { if (!IsDisposed) { Show(); Activate(); } }
            if (!pt.HasValue) { result.Text = "가리키기를 취소했어요."; return; }
            Bitmap photo; string why;
            AutoPressRule draft = AutoPress.Draft(pt.Value, out photo, out why);
            if (draft == null) { result.Text = "⚠ " + why; return; }
            using (photo)
            using (var f = new AutoPressEditForm(draft, photo, macroNames()))
            {
                Soft.Skin(f);
                if (f.ShowDialog(this) != DialogResult.OK) { result.Text = "추가를 취소했어요."; return; }
                AutoPressRule r = f.Rule;
                if (photo != null) { try { r.Photo = AutoPress.SavePhoto(r.Id, photo); } catch (Exception e) { if (r.Find == AutoPressRule.FindShape) { result.Text = "⚠ 사진을 저장하지 못했어요: " + e.Message; return; } } }
                AutoPress.Put(r);
            }
            Fill();
            result.Text = "추가했어요. 시험 모드라 보이면 알림·기록만 해요.";
        }
    }

    // ───────── 조건 하나 고치기: 이름 · 창 · 찾을 것 · 아니면 · 할 일 · 몇 번 · 간격 · 끝 시각 · 정확도 · 누르는 법 · 🧪 시험 모드 ─────────
    internal sealed class AutoPressEditForm : WorkToolForm
    {
        internal AutoPressRule Rule;
        readonly TextBox name = new TextBox(), win = new TextBox(), text = new TextBox(), elseText = new TextBox { Width = 160 };
        readonly CheckBox onlyProc = new CheckBox { AutoSize = true }, real = new CheckBox { AutoSize = true, Text = "배경 누르기가 안 되면 진짜 클릭 (사람 우선 · 커서 제자리)" };
        readonly CheckBox useEnd = new CheckBox { AutoSize = true, Text = "이 시각이 지나면 끄기" };
        readonly CheckBox test = new CheckBox { AutoSize = true, Text = "시험 모드 — 보이면 알림·기록만, 실제로는 안 눌러요" };
        readonly DateTimePicker end = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "MM-dd HH:mm", ShowUpDown = true, Width = 140 };
        readonly NumericUpDown gap = new NumericUpDown { Minimum = AutoPressRule.MinGap, Maximum = 3600, Increment = 5, Width = 90 };
        readonly NumericUpDown elseWait = new NumericUpDown { Minimum = AutoPressRule.MinElseWait, Maximum = AutoPressRule.MaxElseWait, Width = 60 };
        readonly ComboBox how, act, times, acc, elseMode;
        readonly Label sentence = new Label { AutoSize = false, ForeColor = Theme.Ink, Font = Theme.Bold(10f) };
        readonly PictureBox pic = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
        readonly bool hasPhoto;
        readonly int[] howMap;                      // 고르기 칸 순서 → Find
        bool syncing;
        // 시험에서 바꿈: 진짜 누르기로 바꿀 때 한 번 더 묻기
        internal static Func<IWin32Window, bool> ConfirmReal = delegate (IWin32Window owner)
        {
            return SkinBox.Show(owner, "이제 이 규칙이 진짜로 누르게 할까요?\n\n한 주쯤 시험 모드로 ‘누를 뻔한 곳’ 기록을 지켜본 뒤 켜는 걸 추천해요.\n"
                + "진짜 누르기에서도 결제·로그인·약관·삭제·보안 창은 늘 막고, 둘 이상 보이거나 확실하지 않으면 안 눌러요.", "조건 자동 누르기 · 진짜 누르기", MessageBoxButtons.YesNo) == DialogResult.Yes;
        };

        internal AutoPressEditForm(AutoPressRule r, Bitmap newPhoto, string[] macroNames)
            : base("조건 자동 누르기 · 조건", 820, "무엇이 보이면 누를지 정해요. 새 규칙은 시험 모드로 시작해요.", "조건")
        {
            Rule = r.Copy();
            ClientSize = new Size(700, ClientSize.Height);
            name.Text = r.Name; win.Text = r.WinKey; text.Text = r.Text; elseText.Text = r.ElseText;
            onlyProc.Text = r.Proc.Length > 0 ? "‘" + r.Proc + "’ 프로그램 창에서만" : "프로그램을 가리지 않음";
            onlyProc.Checked = r.Proc.Length > 0; onlyProc.Enabled = r.Proc.Length > 0;
            hasPhoto = newPhoto != null || (r.Photo.Length > 0 && File.Exists(Path.Combine(AutoPress.PhotoDir, r.Photo)));
            var hows = new List<object> { "버튼 글자로 찾기 (UI 이름)", "화면에 보이는 단어로 찾기 (글자 읽기)" };
            var map = new List<int> { AutoPressRule.FindButton, AutoPressRule.FindWord };
            if (hasPhoto) { hows.Add("버튼 모양(사진)으로 찾기"); map.Add(AutoPressRule.FindShape); }
            howMap = map.ToArray();
            how = Choice(hows.ToArray(), Math.Max(0, Array.IndexOf(howMap, r.Find)));
            elseMode = Choice(new object[] { "없음 (계속 기다려요)", "정한 초 안에 안 보이면 알림만", "정한 초 안에 안 보이면 다른 단어 누르기" }, r.ElseMode);
            elseWait.Value = Math.Max(elseWait.Minimum, Math.Min(elseWait.Maximum, r.ElseWait));
            var acts = new List<object> { "누르기만" };
            for (int i = 0; i < 10; i++) acts.Add("누른 뒤 매크로 M" + Slots.Nums[i] + (macroNames != null && i < macroNames.Length && (macroNames[i] ?? "").Trim().Length > 0 ? " · " + macroNames[i].Trim() : ""));
            act = Choice(acts.ToArray(), r.MacroSlot + 1);
            times = Choice(new object[] { "한 번 누르고 끄기", "계속 (간격마다 다시)" }, r.Once ? 0 : 1);
            acc = Choice(new object[] { "0.88 (잘 못 찾을 때)", "0.92 (기본)", "0.96 (엉뚱한 걸 누를 때)" }, r.Need < 0.90 ? 0 : r.Need >= 0.95 ? 2 : 1);
            gap.Value = Math.Max(gap.Minimum, Math.Min(gap.Maximum, r.GapSec));
            useEnd.Checked = r.EndAt != DateTime.MaxValue;
            DateTime soon = DateTime.Now.AddHours(1);
            end.Value = r.EndAt != DateTime.MaxValue ? r.EndAt : new DateTime(soon.Year, soon.Month, soon.Day, soon.Hour, soon.Minute, 0);
            real.Checked = r.RealClick;
            test.Checked = r.Test;
            if (newPhoto != null) pic.Image = new Bitmap(newPhoto);
            else if (hasPhoto) { try { using (var ms = new MemoryStream(File.ReadAllBytes(Path.Combine(AutoPress.PhotoDir, r.Photo)))) pic.Image = new Bitmap(new Bitmap(ms)); } catch { } }
            Disposed += delegate { if (pic.Image != null) pic.Image.Dispose(); };

            AddField("한 줄 요약", sentence, 46);
            sentence.Dock = DockStyle.Fill;
            AddField("이름", name);
            AddField("어느 창", win);
            var pickWin = new FamilyButton("열린 창에서 고르기 ▾", FamilyKind.Normal);
            pickWin.Click += delegate { PickMenu().Show(pickWin, new Point(0, pickWin.Height)); };
            AddField("", pickWin);
            AddField("프로그램", onlyProc);
            AddField("찾는 법", how);
            AddField("찾을 글자", text);
            if (hasPhoto) AddField("버튼 모양", pic, 64);
            AddField("아니면", elseMode);
            var elseRow = new FlowLayoutPanel { AutoSize = false, WrapContents = false, Height = 32 };
            elseRow.Controls.Add(elseWait);
            elseRow.Controls.Add(new Label { Text = "초 안에 없으면 →", AutoSize = true, Padding = new Padding(4, 6, 4, 0) });
            elseRow.Controls.Add(elseText);
            elseRow.Controls.Add(new Label { Text = "단어를 눌러요", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
            AddField("", elseRow);
            AddField("할 일", act);
            AddField("몇 번", times);
            var gapRow = new FlowLayoutPanel { AutoSize = false, WrapContents = false, Height = 32 };
            gapRow.Controls.Add(gap); gapRow.Controls.Add(new Label { Text = "초 (계속일 때, 최소 " + AutoPressRule.MinGap + "초)", AutoSize = true, Padding = new Padding(4, 6, 0, 0) });
            AddField("다시 누르기", gapRow);
            var endRow = new FlowLayoutPanel { AutoSize = false, WrapContents = false, Height = 32 };
            endRow.Controls.Add(useEnd); endRow.Controls.Add(end);
            AddField("끝 시각", endRow);
            if (hasPhoto) AddField("모양 정확도", acc);
            AddField("누르는 법", real);
            AddField("시험", test);
            var note = new Label { AutoSize = false, Text = "시험 모드에서는 누를 뻔한 곳을 빨간 테두리로 잠깐 보여 주고 기록만 해요. 한 주쯤 지켜본 뒤 체크를 끄면 진짜로 눌러요.\n"
                + "같은 것이 두 개 보이면 안 눌러요(아니면 쪽도 같아요). 1시간 " + AutoPressLimits.HourCap + "번 · 모든 조건 합쳐 1분 " + AutoPressLimits.BurstCount + "번을 넘으면 멈춰요." };
            AddField("안내", note, 64);
            note.Dock = DockStyle.Fill;
            AddAction("저장", 80, SaveAndClose, true);
            how.SelectedIndexChanged += delegate { SyncEnabled(); };
            times.SelectedIndexChanged += delegate { SyncEnabled(); };
            useEnd.CheckedChanged += delegate { SyncEnabled(); };
            elseMode.SelectedIndexChanged += delegate { SyncEnabled(); };
            text.TextChanged += delegate { SyncEnabled(); };
            elseText.TextChanged += delegate { SyncEnabled(); };
            elseWait.ValueChanged += delegate { SyncEnabled(); };
            test.CheckedChanged += delegate
            {
                if (syncing || test.Checked) { SyncEnabled(); return; }
                if (!Rule.Test || ConfirmReal(this)) { SyncEnabled(); return; }
                syncing = true; test.Checked = true; syncing = false;              // 아니요 → 시험 모드 그대로
                SyncEnabled();
            };
            SyncEnabled();
            string opened = Collect().Serialize();
            SaveOrCancel(delegate { return Collect().Serialize() != opened; }, Keep);
        }

        int FindSel { get { return how.SelectedIndex >= 0 && how.SelectedIndex < howMap.Length ? howMap[how.SelectedIndex] : AutoPressRule.FindButton; } }

        void SyncEnabled()
        {
            int f = FindSel;
            text.Enabled = f != AutoPressRule.FindShape; acc.Enabled = f == AutoPressRule.FindShape;
            gap.Enabled = times.SelectedIndex == 1;
            end.Enabled = useEnd.Checked;
            elseWait.Enabled = elseMode.SelectedIndex != 0;
            elseText.Enabled = elseMode.SelectedIndex == 2;
            sentence.Text = Collect().Sentence;
        }

        ContextMenuStrip PickMenu()
        {
            var menu = new ContextMenuStrip();
            foreach (string t0 in AutoPress.OpenWindowTitles())
            {
                string t = t0;
                menu.Items.Add(new ToolStripMenuItem((t.Length > 60 ? t.Substring(0, 60) + "…" : t).Replace("&", "&&"), null, delegate { win.Text = t; win.Focus(); win.SelectAll(); }));
            }
            if (menu.Items.Count == 0) menu.Items.Add("고를 수 있는 창이 없어요").Enabled = false;
            return menu;
        }

        AutoPressRule Collect()
        {
            var r = Rule.Copy();
            r.Name = name.Text.Trim(); r.WinKey = win.Text.Trim(); r.Text = text.Text.Trim();
            if (!onlyProc.Checked) r.Proc = "";
            r.Find = FindSel;
            r.ElseMode = elseMode.SelectedIndex; r.ElseWait = (int)elseWait.Value; r.ElseText = elseText.Text.Trim();
            r.MacroSlot = act.SelectedIndex - 1;
            r.Once = times.SelectedIndex == 0;
            r.GapSec = (int)gap.Value;
            r.EndAt = useEnd.Checked ? end.Value : DateTime.MaxValue;
            r.Need = acc.SelectedIndex == 0 ? 0.88 : acc.SelectedIndex == 2 ? 0.96 : 0.92;
            r.RealClick = real.Checked;
            r.Test = test.Checked;
            return r;
        }

        void SaveAndClose()
        {
            if (Keep()) Close();
        }

        bool Keep()
        {
            var r = Collect();
            string err = Check(r);
            if (err != null) { result.Text = "⚠ " + err; return false; }
            Rule = r; DialogResult = DialogResult.OK; return true;
        }

        // 저장 전에 막을 것: 빈 창·빈 글자 · 위험한 낱말(아니면 쪽도) · 사진 없는 모양 조건
        internal string Check(AutoPressRule r)
        {
            if (r.WinKey.Length == 0) return "‘어느 창’을 적어 주세요. 엉뚱한 창을 누르지 않게 꼭 필요해요.";
            if (r.Find != AutoPressRule.FindShape && r.Text.Length == 0) return "‘찾을 글자’를 적어 주세요.";
            if (r.Find == AutoPressRule.FindShape && !hasPhoto) return "모양 사진이 없어요. 목록에서 ‘버튼 가리켜 추가’로 다시 등록해 주세요.";
            if (r.ElseMode == AutoPressRule.ElseClick && r.ElseText.Length == 0) return "‘아니면’ 쪽에 누를 단어를 적어 주세요.";
            if (r.ElseMode == AutoPressRule.ElseClick && string.Equals(r.ElseText, r.Text, StringComparison.OrdinalIgnoreCase)) return "‘아니면’ 쪽 단어가 찾을 글자와 같아요. 다른 단어를 적어 주세요.";
            string bad = AutoPressSafety.Danger(r.WinKey, r.Find == AutoPressRule.FindShape ? "" : r.Text, r.Name, r.ElseMode == AutoPressRule.ElseClick ? r.ElseText : "");
            if (bad != null) return "‘" + bad + "’ 낱말이 있어요. 돈·로그인·약관·삭제·보안 관련은 자동으로 누르지 않아요.";
            if (r.EndAt != DateTime.MaxValue && r.EndAt <= DateTime.Now) return "끝 시각이 이미 지났어요.";
            return null;
        }
    }
}
