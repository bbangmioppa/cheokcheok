// 2026-12-15 밤 묶음 3건: ① 한/영 잘못 친 글 바로잡기 ② 컴퓨터 끄기 예약 ③ 특수기호 판
// 셋 다 파일·인터넷·개인 정보를 안 써요. 설정은 척척 설정 파일(Store)에만 남겨요.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    // ───────────────────────── ① 한/영 잘못 친 글 바로잡기 ─────────────────────────
    // 두벌식 한글 자판에서 한글 입력으로 쳐야 할 글을 영문 상태로 친 것(dkssud → 안녕), 또는 그 반대(안녕 → dkssud).
    internal static class HangulFix
    {
        // 영문 자판 글쇠 → 두벌식 자모. 소문자 기준이고, 쌍자음·ㅒ·ㅖ는 Shift(대문자)일 때만 달라요.
        const string KeyLow = "qwertyuiopasdfghjklzxcvbnm";
        const string JamoLow = "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔㅁㄴㅇㄹㅎㅗㅓㅏㅣㅋㅌㅊㅍㅠㅜㅡ";
        const string KeyUp = "QWERTOP";
        const string JamoUp = "ㅃㅉㄸㄲㅆㅒㅖ";
        const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        const string Jung = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
        static readonly string[] Jong = { "", "ㄱ", "ㄲ", "ㄳ", "ㄴ", "ㄵ", "ㄶ", "ㄷ", "ㄹ", "ㄺ", "ㄻ", "ㄼ", "ㄽ", "ㄾ", "ㄿ", "ㅀ", "ㅁ", "ㅂ", "ㅄ", "ㅅ", "ㅆ", "ㅇ", "ㅈ", "ㅊ", "ㅋ", "ㅌ", "ㅍ", "ㅎ" };
        // 겹모음·겹받침: "앞 뒤 합친것"
        static readonly string[] VowelPairs = { "ㅗㅏㅘ", "ㅗㅐㅙ", "ㅗㅣㅚ", "ㅜㅓㅝ", "ㅜㅔㅞ", "ㅜㅣㅟ", "ㅡㅣㅢ" };
        static readonly string[] FinalPairs = { "ㄱㅅㄳ", "ㄴㅈㄵ", "ㄴㅎㄶ", "ㄹㄱㄺ", "ㄹㅁㄻ", "ㄹㅂㄼ", "ㄹㅅㄽ", "ㄹㅌㄾ", "ㄹㅍㄿ", "ㄹㅎㅀ", "ㅂㅅㅄ" };

        // 글쇠 한 개 → 자모(영문 글자가 아니면 '\0')
        static char KeyToJamo(char ch)
        {
            int i = KeyUp.IndexOf(ch);
            if (i >= 0) return JamoUp[i];
            if (ch >= 'A' && ch <= 'Z') ch = (char)(ch + 32);
            i = KeyLow.IndexOf(ch);
            return i >= 0 ? JamoLow[i] : '\0';
        }

        static bool IsAsciiLetter(char c) { return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z'); }
        // Caps Lock을 켠 채 친 글(영문이 2자 이상이고 전부 대문자)은 쌍자음(Shift)이 아니라 그냥 켜져 있던 것이라 소문자로 봐요
        static bool IsCapsLockText(string s) { return s.Count(c => c >= 'A' && c <= 'Z') >= 2 && !s.Any(c => c >= 'a' && c <= 'z'); }
        static bool IsHangul(char c) { return (c >= 0xAC00 && c <= 0xD7A3) || (c >= 0x3131 && c <= 0x3163); }

        // 글자를 한 자씩 받아 한글 글자로 맞춰 가는 틀(첫소리·가운뎃소리·받침)
        sealed class Composer
        {
            internal readonly StringBuilder Sb = new StringBuilder();
            int cho = -1, jung = -1, jong;

            internal void Flush()
            {
                if (cho >= 0 && jung >= 0) Sb.Append((char)(0xAC00 + (cho * 21 + jung) * 28 + jong));
                else if (cho >= 0) Sb.Append(Cho[cho]);
                else if (jung >= 0) Sb.Append(Jung[jung]);
                cho = -1; jung = -1; jong = 0;
            }

            static int JoinVowel(int a, int b)
            {
                foreach (string p in VowelPairs) if (p[0] == Jung[a] && p[1] == Jung[b]) return Jung.IndexOf(p[2]);
                return -1;
            }
            static int JoinFinal(int a, char b)
            {
                foreach (string p in FinalPairs) if (p[0] == Jong[a][0] && p[1] == b) return Array.IndexOf(Jong, p[2].ToString());
                return -1;
            }

            internal void Add(char j)
            {
                int v = Jung.IndexOf(j);
                if (v >= 0) AddVowel(v); else AddConsonant(j);
            }

            void AddVowel(int v)
            {
                if (cho < 0)
                {
                    // 첫소리 없이 모음만: 앞이 홀로 모음이면 겹모음으로 합쳐 봐요
                    if (jung >= 0) { int c = JoinVowel(jung, v); if (c >= 0) { jung = c; return; } }
                    Flush(); jung = v; return;
                }
                if (jung < 0) { jung = v; return; }
                if (jong == 0)
                {
                    int c = JoinVowel(jung, v);
                    if (c >= 0) { jung = c; return; }
                    Flush(); jung = v; return;
                }
                // 받침 뒤에 모음이 오면 받침(겹받침이면 뒤쪽)이 다음 글자의 첫소리가 돼요 (값+ㅣ → 갑시)
                char f = Jong[jong][0];
                int keep = 0; char moved = f;
                foreach (string p in FinalPairs)
                    if (p[2] == f) { keep = Array.IndexOf(Jong, p[0].ToString()); moved = p[1]; break; }
                jong = keep; Flush();
                cho = Cho.IndexOf(moved); jung = v;
            }

            void AddConsonant(char c)
            {
                int ci = Cho.IndexOf(c);
                if (cho < 0) { if (jung >= 0) Flush(); if (ci >= 0) cho = ci; else Sb.Append(c); return; }
                if (jung < 0) { Flush(); cho = ci; return; }
                int fi = Array.IndexOf(Jong, c.ToString());
                if (jong == 0)
                {
                    if (fi > 0) { jong = fi; return; }
                    Flush(); cho = ci; return;   // ㄸ ㅃ ㅉ 는 받침이 못 돼요
                }
                int comb = JoinFinal(jong, c);
                if (comb >= 0) { jong = comb; return; }
                Flush(); cho = ci;
            }
        }

        // 영문 자판으로 친 글 → 한글 (dkssud → 안녕). 영문 글자가 아닌 것(공백·숫자·기호·한글)은 그대로 두고 거기서 글자를 끊어요.
        internal static string ToHangul(string s)
        {
            if (s == null) return "";
            var c = new Composer();
            foreach (char ch in s)
            {
                char j = KeyToJamo(ch);
                if (j != '\0') c.Add(j);
                else { c.Flush(); c.Sb.Append(ch); }
            }
            c.Flush();
            return c.Sb.ToString();
        }

        static Dictionary<char, string> keyOf;
        static string KeysOf(char jamo)
        {
            if (keyOf == null)
            {
                var d = new Dictionary<char, string>();
                for (int i = 0; i < KeyLow.Length; i++) d[JamoLow[i]] = KeyLow[i].ToString();
                for (int i = 0; i < KeyUp.Length; i++) d[JamoUp[i]] = KeyUp[i].ToString();
                foreach (string p in VowelPairs) d[p[2]] = d[p[0]] + d[p[1]];
                foreach (string p in FinalPairs) d[p[2]] = d[p[0]] + d[p[1]];
                keyOf = d;
            }
            string k;
            return keyOf.TryGetValue(jamo, out k) ? k : jamo.ToString();
        }

        // 한글로 친 글 → 영문 자판 글쇠 (안녕 → dkssud)
        internal static string ToKeys(string s)
        {
            if (s == null) return "";
            var sb = new StringBuilder();
            foreach (char ch in s)
            {
                if (ch >= 0xAC00 && ch <= 0xD7A3)
                {
                    int n = ch - 0xAC00;
                    sb.Append(KeysOf(Cho[n / 28 / 21]));
                    sb.Append(KeysOf(Jung[n / 28 % 21]));
                    if (n % 28 > 0) sb.Append(KeysOf(Jong[n % 28][0]));
                }
                else sb.Append(ch >= 0x3131 && ch <= 0x3163 ? KeysOf(ch) : ch.ToString());
            }
            return sb.ToString();
        }

        // 고른 글에서 어느 쪽이 잘못 친 건지 정해 바로잡아요. 바꿀 게 없으면 null.
        // 영문 글자와 한글이 섞여 있으면 더 많은 쪽을 잘못 친 것으로 봐요(같으면 영문 → 한글). 적은 쪽은 그대로 둬요.
        internal static string Fix(string text, out string how)
        {
            how = null;
            if (String.IsNullOrEmpty(text)) return null;
            int letters = text.Count(IsAsciiLetter), hangul = text.Count(IsHangul);
            if (letters == 0 && hangul == 0) return null;
            string result;
            if (letters >= hangul) { result = ToHangul(IsCapsLockText(text) ? text.ToLowerInvariant() : text); how = "영문 자판으로 친 글을 한글로"; }
            else { result = ToKeys(text); how = "한글로 친 글을 영문 자판 글쇠로"; }
            return result == text ? null : result;
        }

        // 아래 셋은 시험에서 가짜로 바꿔 끼워요(진짜 키 입력이 없게)
        internal static Action<Action<string>> ReadSelection = Typer.ReadSelection;
        internal static Action<string> PasteText = Typer.Paste;
        internal static Func<IntPtr> Foreground = Native.GetForegroundWindow;

        internal const string HowTo = "한글로 쳐야 하는데 영문 상태로 쳐서 'dkssud'처럼 나온 글을 마우스로 끌어 고른 뒤 단축키를 누르면 '안녕'으로 바뀌어요(잘못 친 부분만 골라 주세요). 반대로 영문을 한글 상태로 쳐서 'ㅗ디ㅣㅐ'가 된 글도 'hello'로 돌아와요.";

        internal static void Run()
        {
            if (!FeatureSwitch.On("text")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            IntPtr target = Foreground();
            ReadSelection(delegate(string selection)
            {
                if (String.IsNullOrEmpty(selection) || target != Foreground())
                { Toast.Show("바로잡을 글을 먼저 마우스로 끌어 고른 뒤 단축키를 눌러 주세요."); return; }
                string how;
                string fixedText = Fix(selection, out how);
                if (fixedText == null) { Toast.Show("바꿀 글자를 못 찾았어요. 영문이나 한글 글자가 있는 글을 골라 주세요."); return; }
                PasteText(fixedText);
                Toast.Done("바로잡았어요 (" + how + ")\n" + Cut(selection) + "  →  " + Cut(fixedText) + "\n잘못 바뀌었으면 Ctrl+Z로 되돌려요.");
            });
        }

        static string Cut(string s)
        {
            s = s.Replace("\r", " ").Replace("\n", " ");
            return s.Length > 24 ? s.Substring(0, 24) + "…" : s;
        }
    }

    // ───────────────────────── ② 컴퓨터 끄기 예약 ─────────────────────────
    // 정한 시각이 되면 '취소할 수 있는 창'(60초 카운트다운)을 먼저 띄우고, 그대로 두면 컴퓨터를 꺼요.
    // 저장하지 않은 글이 있으면 Windows가 끄기를 막아 줘요(강제로 끄지 않아요). 척척이 꺼져 있으면 예약은 실행되지 않아요.
    internal static class PowerPlan
    {
        internal const string KeyDue = "끄기예약.시각", KeyMode = "끄기예약.동작";
        const string Stamp = "yyyy-MM-dd HH:mm";
        internal static DateTime? Due;
        internal static bool Restart;                  // false = 끄기 · true = 다시 시작
        internal static int WarnSeconds = 60;
        internal static int StaleMinutes = 2;          // 예약 시각을 이만큼 넘겨서 깨어나면(절전 등) 끄지 않고 예약을 지워요
        internal static Func<DateTime> Now = delegate { return DateTime.Now; };
        internal static Action<bool> Execute = Real;   // 시험에서는 가짜로 바꿔요
        internal static Action Changed;
        static System.Windows.Forms.Timer timer;
        static PowerWarnForm warn;
        internal static bool Warning { get { return warn != null && !warn.IsDisposed; } }

        internal const string HowTo = "정한 시각에 컴퓨터를 꺼 줘요. 시각이 되면 '곧 꺼져요' 창이 60초 동안 먼저 뜨고, 그 안에 [취소]를 누르면 안 꺼요.\n저장하지 않은 글이 있으면 Windows가 끄기를 막아 주지만, 끄기 전에 꼭 저장해 두세요. 척척이 꺼져 있으면 예약은 실행되지 않아요.";

        internal static string Program = System.IO.Path.Combine(Environment.SystemDirectory, "shutdown.exe");   // 시스템 폴더의 것만 써요 · 시험에서는 아무것도 안 끄는 가짜 프로그램으로 바꿔요
        static void Real(bool restart)
        {
            if (MainForm.Quiet) return;   // 점검·시험 때는 절대 진짜로 끄지 않아요
            try
            {
                Process.Start(new ProcessStartInfo(Program, restart ? "/r /t 0" : "/s /t 0") { CreateNoWindow = true, UseShellExecute = false });
            }
            catch (Exception e) { Store.Log("power " + e.Message); Toast.Show("컴퓨터를 끄지 못했어요. 직접 꺼 주세요."); }
        }

        // 켤 때: 남은 예약이 있으면 이어서, 시각이 이미 지났으면 끄지 않고 지워요
        internal static void Load()
        {
            string s = Store.Get(KeyDue, "");
            Restart = Store.Get(KeyMode, "끄기") == "다시시작";
            DateTime d;
            Due = null;
            if (s.Length > 0 && DateTime.TryParseExact(s, Stamp, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out d))
            {
                if (d > Now()) { Due = d; Toast.Show("예약해 둔 " + ModeName(Restart) + "가 남아 있어요: " + Describe()); }
                else { Clear(); Toast.Show("예약한 시각(" + d.ToString("M월 d일 HH:mm") + ")이 척척이 꺼져 있는 동안 지나서, " + ModeName(Restart) + " 예약을 지웠어요."); }
            }
            else if (s.Length > 0) Clear();
            Sync();
        }

        internal static string ModeName(bool restart) { return restart ? "다시 시작" : "컴퓨터 끄기"; }

        static void Clear() { Due = null; Store.Remove(KeyDue); Store.Remove(KeyMode); }

        // 예약하기. 실패하면 이유 글을, 잘 됐으면 null
        internal static string Set(DateTime due, bool restart)
        {
            if (due <= Now().AddSeconds(30)) return "지금보다 뒤의 시각으로 정해 주세요.";
            if (due > Now().AddDays(2)) return "2일 안으로만 예약할 수 있어요.";
            if (Warning) return "곧 꺼져요 창이 떠 있어요. 먼저 그 창에서 [취소]를 눌러 주세요.";
            Due = due; Restart = restart;
            Store.Set(KeyDue, due.ToString(Stamp, System.Globalization.CultureInfo.InvariantCulture));
            Store.Set(KeyMode, restart ? "다시시작" : "끄기");
            Sync();
            return null;
        }

        internal static void Cancel()
        {
            Clear(); Sync();
        }

        // 타이머 켜고 끄기 + 화면에 알리기
        static void Sync()
        {
            if (Due.HasValue)
            {
                if (timer == null) { timer = new System.Windows.Forms.Timer { Interval = 1000 }; timer.Tick += delegate { Tick(); }; }
                timer.Start();
            }
            else if (timer != null) timer.Stop();
            if (Changed != null) Changed();
        }

        internal static void Stop() { if (timer != null) { timer.Stop(); timer.Dispose(); timer = null; } if (Warning) warn.Close(); }

        // 1초마다 (시험에서는 직접 불러요)
        internal static void Tick()
        {
            if (!Due.HasValue || Warning) return;
            DateTime now = Now();
            if (now < Due.Value) { if (Changed != null) Changed(); return; }
            if (now > Due.Value.AddMinutes(StaleMinutes))
            {
                string was = Due.Value.ToString("M월 d일 HH:mm");
                bool r = Restart; Clear(); Sync();
                Toast.Show("예약한 시각(" + was + ")이 한참 지나서 " + ModeName(r) + " 예약을 지웠어요. 필요하면 다시 예약해 주세요.");
                return;
            }
            bool restart = Restart;
            Clear(); Sync();   // 취소할 창이 뜨는 동안 예약은 이미 비워 둬요(척척이 멈춰도 다음에 또 끄지 않게)
            warn = new PowerWarnForm(restart, WarnSeconds);
            warn.Show();
        }

        internal static string Describe()
        {
            if (!Due.HasValue) return "예약이 없어요";
            TimeSpan left = Due.Value - Now();
            return Due.Value.ToString("M월 d일 HH:mm") + "에 " + ModeName(Restart) + " (" + Remain(left) + " 남음)";
        }

        internal static string Remain(TimeSpan t)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            if (t.TotalHours >= 1) return (int)t.TotalHours + "시간 " + t.Minutes + "분";
            if (t.TotalMinutes >= 1) return (int)t.TotalMinutes + "분";
            return (int)t.TotalSeconds + "초";
        }

        internal static void WarnClosed(PowerWarnForm f, string result)
        {
            if (f.Preview) return;   // 미리 보기는 아무것도 안 해요
            if (warn == f) warn = null;
            if (result == "cancel") Toast.Show(ModeName(f.Restart) + "를 취소했어요.");
            else if (result == "sleep") Toast.Show("자는 사이에 시간이 흘러서 " + ModeName(f.Restart) + "를 하지 않았어요. 필요하면 다시 예약해 주세요.");
            else if (result == "later")
            {
                string err = Set(Now().AddMinutes(10), f.Restart);
                Toast.Show(err ?? ("10분 뒤로 미뤘어요: " + Describe()));
            }
            else if (result == "now") Execute(f.Restart);
        }
    }

    // '곧 꺼져요' 창: 가운데에 맨 위로 떠서 카운트다운. [취소]가 기본 단추라서 실수로 Enter·Esc를 눌러도 안전한 쪽(안 끔)이에요.
    internal sealed class PowerWarnForm : Form
    {
        internal readonly bool Restart;
        internal bool Preview;   // true면 [지금 끄기]·시간 끝에도 진짜로 안 해요(예약 창의 '창 미리 보기')
        readonly Label info;
        readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer { Interval = 1000 };
        int left;
        DateTime lastTick = DateTime.UtcNow;
        string result = "cancel";
        bool finishing;

        internal PowerWarnForm(bool restart, int seconds)
        {
            Restart = restart; left = seconds;
            float z = Theme.Zoom;
            string what = PowerPlan.ModeName(restart);
            Text = what + " 예약 · 곧 실행돼요"; Font = Theme.Font(10.5f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ControlBox = false;
            TopMost = true; ShowInTaskbar = true; StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size((int)(500 * z), (int)(250 * z));
            Label head = new Label { Text = "곧 " + what + "를 해요", Font = Theme.Bold(15f * z), ForeColor = Theme.Ink, Bounds = new Rectangle((int)(20 * z), (int)(16 * z), (int)(460 * z), (int)(34 * z)) };
            info = new Label { Font = Theme.Bold(20f * z), ForeColor = Theme.AccentText, Bounds = new Rectangle((int)(20 * z), (int)(56 * z), (int)(460 * z), (int)(44 * z)) };
            Label note = new Label { Text = "하던 일을 저장해 두세요. 끄지 않으려면 [취소]를 누르세요.\n(저장하지 않은 글이 있으면 Windows가 끄기를 막을 수 있어요.)", ForeColor = Theme.Sub, Font = Theme.Font(9.5f * z), Bounds = new Rectangle((int)(20 * z), (int)(104 * z), (int)(460 * z), (int)(44 * z)) };
            Button cancel = Ui.MainButton("취소 (끄지 않기)", new Rectangle((int)(20 * z), (int)(168 * z), (int)(200 * z), (int)(54 * z)));
            Button later = Ui.SubButton("10분 뒤로 미루기", new Rectangle((int)(230 * z), (int)(168 * z), (int)(140 * z), (int)(54 * z)));
            Button now = Ui.SubButton("지금 " + (restart ? "다시 시작" : "끄기"), new Rectangle((int)(380 * z), (int)(168 * z), (int)(100 * z), (int)(54 * z)));
            cancel.Name = "cancel"; later.Name = "later"; now.Name = "now";
            cancel.Click += delegate { Finish("cancel"); };
            later.Click += delegate { Finish("later"); };
            now.Click += delegate { Finish("now"); };
            AcceptButton = cancel; CancelButton = cancel;
            var tips = new ToolTip { AutoPopDelay = 15000, ShowAlways = true };
            FormClosed += delegate { tips.Dispose(); };
            tips.SetToolTip(cancel, "끄기를 없던 일로 해요. 예약도 같이 지워져요.");
            tips.SetToolTip(later, "10분 뒤에 다시 이 창을 띄워요.");
            tips.SetToolTip(now, "기다리지 않고 바로 실행해요.");
            Controls.AddRange(new Control[] { head, info, note, cancel, later, now });
            clock.Tick += delegate
            {
                DateTime t = DateTime.UtcNow;
                bool jumped = (t - lastTick).TotalSeconds > 10;   // 절전·최대절전에서 깨어나면 1초 사이가 크게 벌어져요
                lastTick = t;
                if (jumped && !Preview) { Finish("sleep"); return; }
                left--; Show2(); if (left <= 0) Finish("now");
            };
            Shown += delegate { if (!MainForm.Quiet) { try { System.Media.SystemSounds.Exclamation.Play(); } catch { } } cancel.Focus(); };
            FormClosing += delegate { clock.Stop(); };
            FormClosed += delegate { clock.Dispose(); PowerPlan.WarnClosed(this, result); };
            Show2();
            clock.Start();
        }

        void Show2() { info.Text = Math.Max(0, left) + "초 뒤 " + (Restart ? "다시 시작해요" : "꺼져요"); }

        internal int SecondsLeft { get { return left; } }
        internal void Finish(string how)
        {
            if (finishing) return;
            finishing = true; result = how;
            Close();
        }
    }

    // 예약하는 창
    internal sealed class PowerForm : Form
    {
        static PowerForm current;
        readonly RadioButton after, at;
        readonly NumericUpDown hours, minutes;
        readonly DateTimePicker clock;
        readonly ComboBox mode;
        readonly Label status;
        readonly System.Windows.Forms.Timer refresh = new System.Windows.Forms.Timer { Interval = 1000 };
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 20000, ShowAlways = true };

        internal static void Open()
        {
            if (current == null || current.IsDisposed) current = new PowerForm();
            current.Show(); current.Activate();
        }

        internal PowerForm()
        {
            float z = Theme.Zoom;
            Text = "컴퓨터 끄기 예약"; Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size((int)(560 * z), (int)(420 * z));
            Func<int, int> s = delegate(int v) { return (int)(v * z); };
            Label how = new Label { Text = PowerPlan.HowTo, ForeColor = Theme.Sub, Bounds = new Rectangle(s(18), s(14), s(524), s(74)) };

            after = new RadioButton { Text = "지금부터", Checked = true, AutoSize = true, Location = new Point(s(22), s(100)), Name = "after" };
            hours = new NumericUpDown { Minimum = 0, Maximum = 48, Value = 1, Width = s(60), Location = new Point(s(130), s(97)), Name = "hours" };
            Label l1 = new Label { Text = "시간", AutoSize = true, Location = new Point(s(194), s(101)) };
            minutes = new NumericUpDown { Minimum = 0, Maximum = 59, Value = 0, Width = s(60), Location = new Point(s(238), s(97)), Name = "minutes" };
            Label l2 = new Label { Text = "분 뒤에", AutoSize = true, Location = new Point(s(302), s(101)) };
            at = new RadioButton { Text = "정한 시각에", AutoSize = true, Location = new Point(s(22), s(140)), Name = "at" };
            clock = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = s(90), Location = new Point(s(160), s(137)), Name = "clock" };
            clock.Value = DateTime.Today.AddHours(18);
            Label l3 = new Label { Text = "(이미 지난 시각이면 내일)", AutoSize = true, ForeColor = Theme.Sub, Location = new Point(s(262), s(141)) };
            Label l4 = new Label { Text = "할 일", AutoSize = true, Location = new Point(s(22), s(184)) };
            mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = s(160), Location = new Point(s(100), s(180)), Name = "mode" };
            mode.Items.AddRange(new object[] { "컴퓨터 끄기", "다시 시작" });
            mode.SelectedIndex = PowerPlan.Restart ? 1 : 0;

            status = new Label { Font = Theme.Bold(12f * z), ForeColor = Theme.AccentText, BackColor = Theme.Panel, Padding = new Padding(s(10), s(8), s(10), s(8)), Bounds = new Rectangle(s(18), s(226), s(524), s(60)), Name = "status" };
            Button reserve = Ui.MainButton("예약하기", new Rectangle(s(18), s(304), s(150), s(46))); reserve.Name = "reserve";
            Button cancel = Ui.SubButton("예약 지우기", new Rectangle(s(178), s(304), s(130), s(46))); cancel.Name = "cancel";
            Button test = Ui.SubButton("창 미리 보기", new Rectangle(s(318), s(304), s(130), s(46))); test.Name = "preview";
            Button close = Ui.SubButton("닫기", new Rectangle(s(458), s(304), s(84), s(46))); close.Name = "close";
            Label foot = new Label { Text = "예약은 척척이 켜져 있는 동안에만 지켜져요. 척척을 끝내면 예약이 남아 있다가, 다시 켰을 때 시각이 지났으면 끄지 않고 지워요.", ForeColor = Theme.Sub, Font = Theme.Font(9f * z), Bounds = new Rectangle(s(18), s(360), s(524), s(44)) };

            reserve.Click += delegate { Reserve(); };
            cancel.Click += delegate { PowerPlan.Cancel(); };
            close.Click += delegate { Close(); };
            test.Click += delegate
            {
                // 진짜로 끄지 않는 미리 보기(시간 안 되어도 취소 창이 어떻게 뜨는지)
                if (PowerPlan.Warning) return;
                var f = new PowerWarnForm(mode.SelectedIndex == 1, 8); f.Preview = true; f.Show();
            };
            tips.SetToolTip(after, "예: 1시간 30분 뒤. 다운로드·렌더링처럼 끝나는 때를 어림잡을 때 써요.");
            tips.SetToolTip(at, "예: 오늘 18:00. 퇴근 시각처럼 정해진 때에 맞출 때 써요.");
            tips.SetToolTip(hours, "몇 시간 뒤인지 적어요.");
            tips.SetToolTip(minutes, "몇 분 뒤인지 적어요.");
            tips.SetToolTip(clock, "24시간 방식이에요. 18:30 = 오후 6시 30분.");
            tips.SetToolTip(mode, "끄기 = 컴퓨터를 꺼요 · 다시 시작 = 껐다가 바로 켜요.");
            tips.SetToolTip(reserve, "예약해요. 시각이 되면 60초 동안 취소할 수 있는 창이 먼저 떠요.");
            tips.SetToolTip(cancel, "해 둔 예약을 지워요.");
            tips.SetToolTip(test, "취소 창이 어떻게 보이는지 8초짜리로 미리 봐요. 진짜로 끄지는 않아요.");
            tips.SetToolTip(close, "이 창을 닫아요. 해 둔 예약은 그대로 남아요.");
            Controls.AddRange(new Control[] { how, after, hours, l1, minutes, l2, at, clock, l3, l4, mode, status, reserve, cancel, test, close, foot });
            AcceptButton = reserve; CancelButton = close;
            Action changed = delegate { Show2(); };
            PowerPlan.Changed += changed;
            refresh.Tick += delegate { Show2(); };
            refresh.Start();
            Disposed += delegate { refresh.Dispose(); tips.Dispose(); PowerPlan.Changed -= changed; };   // 닫기 없이 없어지는 길에서도 풀어요
            Show2();
        }

        void Show2()
        {
            status.Text = PowerPlan.Due.HasValue ? "예약됨: " + PowerPlan.Describe() : "지금은 예약이 없어요";
        }

        internal void Reserve()
        {
            DateTime now = PowerPlan.Now(), due;
            if (after.Checked) due = now.AddHours((double)hours.Value).AddMinutes((double)minutes.Value);
            else
            {
                due = now.Date.AddHours(clock.Value.Hour).AddMinutes(clock.Value.Minute);
                if (due <= now.AddSeconds(30)) due = due.AddDays(1);
            }
            string err = PowerPlan.Set(due, mode.SelectedIndex == 1);
            if (err != null) { Toast.Show(err); return; }
            Toast.Done("예약했어요: " + PowerPlan.Describe());
        }
    }

    // ───────────────────────── ③ 특수기호 판 ─────────────────────────
    // 글 쓰던 곳을 그대로 두고(이 창은 초점을 안 가져가요) 기호를 누르면 그 자리에 바로 들어가요.
    internal sealed class SymbolForm : Form
    {
        sealed class Group
        {
            internal readonly string Name;
            internal readonly List<string[]> Items = new List<string[]>();   // { 기호, 이름 }
            internal Group(string name) { Name = name; }
            internal Group Add(string symbols, string names)
            {
                string[] n = names.Split(',');
                for (int i = 0; i < symbols.Length; i++) Items.Add(new[] { symbols[i].ToString(), i < n.Length ? n[i].Trim() : "" });
                return this;
            }
        }

        static List<Group> Groups()
        {
            var list = new List<Group>();
            list.Add(new Group("단위·전기").Add("㎡㎥㎠㎝㎜㎞㎏㎎㎖ℓ㎘㏊℃℉°′″‰㎸㎄㎃㎾㎿㎐㎑㏈Ω",
                "제곱미터,세제곱미터,제곱센티미터,센티미터,밀리미터,킬로미터,킬로그램,밀리그램,밀리리터,리터,킬로리터,헥타르,섭씨 온도,화씨 온도,도,분(′),초(″),퍼밀,킬로볼트,킬로암페어,밀리암페어,킬로와트,메가와트,헤르츠,킬로헤르츠,데시벨,옴"));
            list.Add(new Group("문서 기호").Add("※○●◎◇◆□■△▲▽▼☆★◈▣☞☎㈜№℡·…‥〃•◦",
                "참고(※),동그라미,검은 동그라미,겹동그라미,마름모,검은 마름모,네모,검은 네모,세모,검은 세모,역삼각형,검은 역삼각형,별,검은 별,마름모 겹,네모 겹,손가락(☞),전화,주식회사(㈜),번호(№),전화(℡),가운뎃점,말줄임표,두 점 말줄임,같음(〃),작은 점,흰 점"));
            list.Add(new Group("번호").Add("①②③④⑤⑥⑦⑧⑨⑩⑪⑫⑬⑭⑮⑯⑰⑱⑲⑳㉠㉡㉢㉣㉤㉥㉦㉧㉨㉩㉪㉫㉬㉭㉮㉯㉰㉱㉲㉳㉴㉵㉶㉷㉸㉹㉺㉻ⅠⅡⅢⅣⅤⅥⅦⅧⅨⅩ",
                "원 1,원 2,원 3,원 4,원 5,원 6,원 7,원 8,원 9,원 10,원 11,원 12,원 13,원 14,원 15,원 16,원 17,원 18,원 19,원 20,원 ㄱ,원 ㄴ,원 ㄷ,원 ㄹ,원 ㅁ,원 ㅂ,원 ㅅ,원 ㅇ,원 ㅈ,원 ㅊ,원 ㅋ,원 ㅌ,원 ㅍ,원 ㅎ,원 가,원 나,원 다,원 라,원 마,원 바,원 사,원 아,원 자,원 차,원 카,원 타,원 파,원 하,로마 1,로마 2,로마 3,로마 4,로마 5,로마 6,로마 7,로마 8,로마 9,로마 10"));
            list.Add(new Group("화살표").Add("→←↑↓↔↕⇒⇐⇔↗↘↙↖▶◀▷◁",
                "오른쪽,왼쪽,위,아래,좌우,상하,오른쪽 이중,왼쪽 이중,양방향 이중,오른쪽 위,오른쪽 아래,왼쪽 아래,왼쪽 위,오른쪽 삼각,왼쪽 삼각,오른쪽 빈 삼각,왼쪽 빈 삼각"));
            list.Add(new Group("수학").Add("±×÷≠≤≥≒≈∞√∑∏∴∵∠⊥∥∫∂∈∩∪⊂⊃½⅓¼¾²³¹",
                "플러스마이너스,곱하기,나누기,같지 않음,작거나 같음,크거나 같음,거의 같음,근사,무한대,루트,합,곱,그러므로,왜냐하면,각,수직,평행,적분,편미분,속함,교집합,합집합,부분집합,상위집합,2분의 1,3분의 1,4분의 1,4분의 3,제곱,세제곱,위첨자 1"));
            list.Add(new Group("괄호·따옴표").Add("「」『』〈〉《》【】〔〕‘’“”",
                "낫표 열기,낫표 닫기,겹낫표 열기,겹낫표 닫기,홑화살괄호 열기,홑화살괄호 닫기,겹화살괄호 열기,겹화살괄호 닫기,검은 괄호 열기,검은 괄호 닫기,거북 괄호 열기,거북 괄호 닫기,작은따옴표 열기,작은따옴표 닫기,큰따옴표 열기,큰따옴표 닫기"));
            list.Add(new Group("돈").Add("￦₩$€£¥¢",
                "원(전각),원,달러,유로,파운드,엔·위안,센트"));
            return list;
        }

        static SymbolForm current;
        internal static Action<string> PasteText = Typer.Paste;     // 시험에서 가짜로 바꿔 끼워요(진짜 키 입력이 없게)
        internal static Func<string, bool> CopyText = Typer.Copy;
        internal static Func<IntPtr> Foreground = Native.GetForegroundWindow;

        readonly List<Group> groups = Groups();
        readonly Group recent = new Group("최근");
        readonly FlowLayoutPanel grid, tabs;
        readonly CheckBox copyOnly;
        readonly Label hint;
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 15000, InitialDelay = 300, ShowAlways = true };
        string shown = "";
        internal string LastInserted;

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x00000080; return p; }   // 활성화 안 함 + 도구 창
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0021) { m.Result = (IntPtr)3; return; }   // WM_MOUSEACTIVATE → MA_NOACTIVATE: 눌러도 이 창이 앞으로 나서지 않아요
            base.WndProc(ref m);
        }

        // 눌러도 초점을 받지 않는 단추(글 쓰던 곳의 초점을 그대로 둬요)
        sealed class KeyButton : Button
        {
            internal KeyButton() { SetStyle(ControlStyles.Selectable, false); TabStop = false; }
        }

        internal const string HowTo = "글을 쓰던 곳을 누른 채로 이 판의 기호를 누르면 그 자리에 바로 들어가요(이 창은 글 쓰던 곳의 초점을 가져가지 않아요). 기호에 마우스를 올리면 이름이 보여요. 붙여 넣기가 안 되는 곳은 '복사만 하기'를 켜고 Ctrl+V로 붙이세요.";

        internal static void Open()
        {
            if (current != null && !current.IsDisposed) { current.Close(); return; }   // 단축키를 한 번 더 누르면 닫혀요
            current = new SymbolForm();
            current.Show();
        }

        internal SymbolForm()
        {
            float z = Theme.Zoom;
            Text = "특수기호 판"; Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            FormBorderStyle = FormBorderStyle.FixedToolWindow; TopMost = true; ShowInTaskbar = false; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.Manual;
            ClientSize = new Size((int)(500 * z), (int)(330 * z));
            Point c = Cursor.Position;
            Rectangle wa = Screen.FromPoint(c).WorkingArea;
            Location = new Point(Math.Min(Math.Max(wa.Left, c.X - 40), wa.Right - Width), Math.Min(Math.Max(wa.Top, c.Y + 24), wa.Bottom - Height));

            hint = new Label { Text = "기호를 누르면 글 쓰던 곳에 바로 들어가요. 마우스를 올리면 이름이 보여요.", ForeColor = Theme.Sub, Dock = DockStyle.Top, Height = (int)(28 * z), Padding = new Padding((int)(8 * z), (int)(6 * z), 0, 0), Name = "hint" };
            tabs = new FlowLayoutPanel { Dock = DockStyle.Top, Height = (int)(78 * z), Padding = new Padding((int)(4 * z), (int)(2 * z), 0, 0), Name = "tabs" };
            var foot = new Panel { Dock = DockStyle.Bottom, Height = (int)(38 * z) };
            copyOnly = new CheckBox { Text = "붙이지 않고 복사만 하기", AutoSize = true, Location = new Point((int)(10 * z), (int)(9 * z)), Checked = Store.GetBool("특수기호.복사만", false), Name = "copyOnly" };
            copyOnly.CheckedChanged += delegate { Store.SetBool("특수기호.복사만", copyOnly.Checked); };
            Button close = Ui.SubButton("닫기", new Rectangle((int)(400 * z), (int)(3 * z), (int)(84 * z), (int)(32 * z))); close.Name = "close";
            close.Click += delegate { Close(); };
            foot.Controls.AddRange(new Control[] { copyOnly, close });
            grid = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding((int)(6 * z)), Name = "grid" };
            Controls.Add(grid); Controls.Add(foot); Controls.Add(tabs); Controls.Add(hint);
            tips.SetToolTip(copyOnly, "켜면 글 쓰던 곳에 붙이지 않고 복사만 해요. 붙여 넣기가 안 되는 프로그램에서 Ctrl+V로 직접 붙일 때 써요.");
            tips.SetToolTip(close, "판을 닫아요. 단축키를 한 번 더 눌러도 닫혀요.");

            LoadRecent();
            var all = new List<Group>(); all.Add(recent); all.AddRange(groups);
            foreach (Group g in all)
            {
                Group group = g;
                Button b = new KeyButton { Text = g.Name, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Theme.Panel, ForeColor = Theme.Ink, Font = Theme.Font(9.5f * z), Cursor = Cursors.Hand, Margin = new Padding(2), Tag = g.Name, Name = "tab_" + g.Name };
                b.FlatAppearance.BorderColor = Theme.Line;
                b.Click += delegate { ShowGroup(group); };
                tabs.Controls.Add(b);
            }
            ShowGroup(recent.Items.Count > 0 ? recent : groups[0]);
            FormClosed += delegate { tips.Dispose(); };
        }

        void LoadRecent()
        {
            recent.Items.Clear();
            string s = Store.Get("특수기호.최근", "");
            foreach (char ch in s)
            {
                string name = null;
                foreach (Group g in groups) { var hit = g.Items.FirstOrDefault(i => i[0][0] == ch); if (hit != null) { name = hit[1]; break; } }
                recent.Items.Add(new[] { ch.ToString(), name ?? "" });
            }
        }

        void ShowGroup(Group g)
        {
            shown = g.Name;
            foreach (Control t in tabs.Controls)
            {
                bool on = (string)t.Tag == g.Name;
                t.BackColor = on ? Theme.Accent : Theme.Panel;
                t.ForeColor = on ? Color.White : Theme.Ink;
            }
            grid.SuspendLayout();
            foreach (Control old in grid.Controls.Cast<Control>().ToArray()) { tips.SetToolTip(old, null); old.Dispose(); }
            grid.Controls.Clear();
            if (g.Items.Count == 0)
                grid.Controls.Add(new Label { Text = "아직 쓴 기호가 없어요. 위쪽 다른 묶음에서 눌러 보세요.", AutoSize = true, ForeColor = Theme.Sub, Padding = new Padding(6) });
            float z = Theme.Zoom;
            foreach (string[] item in g.Items)
            {
                string sym = item[0];
                Button b = new KeyButton { Text = sym, Width = (int)(44 * z), Height = (int)(40 * z), FlatStyle = FlatStyle.Flat, BackColor = Theme.Panel, ForeColor = Theme.Ink, Font = Theme.Font(13f * z), Margin = new Padding(2), Cursor = Cursors.Hand, Tag = sym, UseMnemonic = false };
                b.FlatAppearance.BorderColor = Theme.Line;
                b.FlatAppearance.MouseOverBackColor = Theme.AccentSoft;
                b.Click += delegate { Insert(sym); };
                tips.SetToolTip(b, sym + "  " + item[1] + "\n눌러서 글 쓰던 곳에 넣어요");
                grid.Controls.Add(b);
            }
            grid.ResumeLayout();
        }

        internal string CurrentGroup { get { return shown; } }

        internal void Insert(string sym)
        {
            if (!copyOnly.Checked && Foreground() == Handle) { Toast.Show("글을 쓸 곳을 먼저 눌러 주세요."); return; }
            LastInserted = sym;
            if (copyOnly.Checked)
            {
                if (CopyText(sym)) Toast.Done("복사했어요: " + sym + "  (붙일 곳에서 Ctrl+V)");
            }
            else PasteText(sym);
            string s = Store.Get("특수기호.최근", "").Replace(sym, "");
            Store.Set("특수기호.최근", (sym + s).Substring(0, Math.Min(24, (sym + s).Length)));
            LoadRecent();
            if (shown == "최근" && IsHandleCreated) BeginInvoke(new Action(delegate { if (!IsDisposed && shown == "최근") ShowGroup(recent); }));   // 누른 버튼이 자기 클릭 안에서 없어지지 않게 한 박자 뒤에
        }
    }
}
