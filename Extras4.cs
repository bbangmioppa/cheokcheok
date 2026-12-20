// 편의 기능 4종(후보판 20261220_extras4)
//  ① 복사한 내용 유형에 맞춰 기능 추천  ④ 마우스를 올리면 짧은 사용 시범  ⑤ 초보자 모드  ⑧ 엑셀·한글·브라우저별 도구 자동 전환
// 약속: 복사한 글은 이 PC 안에서 분류만 하고 바로 버려요(파일·기록·네트워크로 내보내지 않음). 모든 창은 초점을 가져가지 않아요.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CheokCheok
{
    internal enum ClipKind { None, Table, Text, Link }
    internal enum ToolSet { Default, Excel, Hangul, Browser }

    internal static class Extras4
    {
        internal const string KeyClip = "편의.복사추천", KeyDemo = "편의.시범", KeyDemoMotion = "편의.시범움직임", KeyBeginner = "편의.초보자", KeyToolset = "편의.도구자동";
        internal static bool ClipOn { get { return Store.GetBool(KeyClip, false); } }
        internal static bool DemoOn { get { return Store.GetBool(KeyDemo, true); } }
        // 시범을 움직여 보일지: 이 칸이 켜져 있고, 설정 > 화면 꾸미기의 '모든 움직임'과 Windows 애니메이션도 켜져 있을 때
        internal static bool DemoMoves { get { return Store.GetBool(KeyDemoMotion, true) && Motion.AllOn && Motion.WindowsAllows; } }
        internal static bool Beginner { get { return Store.GetBool(KeyBeginner, false); } }
        internal static bool ToolsetOn { get { return Store.GetBool(KeyToolset, true); } }
        internal static bool Expanded;   // 초보자 모드에서 '전체 기능 펼치기'를 눌렀는지(켤 때마다 접힌 채 시작)

        // ───── ① 복사한 글 분류(기기 안에서만 · 글은 저장하지 않음) ─────
        static readonly Regex LinkRe = new Regex(@"^(https?://|www\.)\S+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex NumRe = new Regex(@"^[\(\-\+]?[\d,\.]+[\)%원]?$", RegexOptions.CultureInvariant);

        internal static ClipKind Classify(string text)
        {
            if (text == null) return ClipKind.None;
            string t = text.Trim();
            if (t.Length == 0 || t.Length > 20000) return ClipKind.None;
            if (LinkRe.IsMatch(t)) return ClipKind.Link;
            string[] lines = t.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            // 표: 줄마다 탭이 있거나(엑셀·표를 복사하면 이렇게 와요), 줄마다 쉼표 수가 같거나
            if (lines.Length >= 2 && lines.All(l => l.IndexOf('\t') >= 0)) return ClipKind.Table;
            if (lines.Length >= 3)
            {
                int commas = lines[0].Count(c => c == ',');
                if (commas >= 2 && lines.All(l => l.Count(c => c == ',') == commas)) return ClipKind.Table;
            }
            // 숫자 모음: 덩어리가 3개 넘고 7할 넘게 숫자
            string[] keyParts = t.Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            if (keyParts.Length >= 3 && keyParts.Count(x => NumRe.IsMatch(x) && x.Any(char.IsDigit)) * 10 >= keyParts.Length * 7) return ClipKind.Table;
            // 한글 문단: 한글 글자 30개 이상이고 글자 중 한글이 절반 가까이
            int hangul = 0, letters = 0;
            foreach (char c in t)
            {
                if (c >= '가' && c <= '힣') { hangul++; letters++; }
                else if (char.IsLetter(c)) letters++;
            }
            if (hangul >= 30 && hangul * 10 >= letters * 4) return ClipKind.Text;
            return ClipKind.None;
        }

        internal static string KindTool(ClipKind k)
        {
            switch (k) { case ClipKind.Table: return "엑셀 도구"; case ClipKind.Text: return "글 도구"; case ClipKind.Link: return "브라우저 도구"; default: return ""; }
        }

        internal static string HintText(ClipKind k)
        {
            switch (k)
            {
                case ClipKind.Table: return "표·숫자를 복사했어요.\n엑셀 도구: ‘합계 검산’으로 합계가 맞는지 볼 수 있어요.";
                case ClipKind.Text: return "글을 복사했어요.\n글 도구: ‘선택한 글 바꾸기’로 줄 번호·빈칸을 정리할 수 있어요.";
                case ClipKind.Link: return "주소를 복사했어요.\n브라우저 도구: ‘빠른 실행’에 넣어 두면 다음에 바로 열려요.";
                default: return "";
            }
        }

        // ───── ⑧ 프로그램 이름(실행 파일 이름)으로 도구 모음 고르기 · 창 제목 글자는 보지 않아요 ─────
        internal static ToolSet ToolSetOf(string exe)
        {
            if (string.IsNullOrEmpty(exe)) return ToolSet.Default;
            string n = exe.Trim();
            try { n = Path.GetFileNameWithoutExtension(n); } catch { }
            switch ((n ?? "").ToLowerInvariant())
            {
                case "excel": return ToolSet.Excel;
                case "hwp": return ToolSet.Hangul;
                case "chrome": case "msedge": case "whale": case "firefox": return ToolSet.Browser;
                default: return ToolSet.Default;
            }
        }

        internal static string ToolSetName(ToolSet s)
        {
            switch (s) { case ToolSet.Excel: return "엑셀 도구"; case ToolSet.Hangul: return "한글 도구"; case ToolSet.Browser: return "브라우저 도구"; default: return "기본 도구"; }
        }

        // ───── ⑤ 초보자 모드: 자주 쓰는 핵심만 ─────
        internal static readonly string[] HomeCore = { "자주 쓰는 문장 넣기", "화면 캡처", "날짜 넣기", "금액 한글로 바꾸기", "빠른 실행", "단축키가 기억 안 날 때" };
        internal static readonly string[] TrayCore = { "척척 도우미 열기", "글쓰기", "화면 캡처", "설정", "❓ 도움말", "끝내기" };
        internal static bool HomeAllows(string title) { return !Beginner || Expanded || HomeCore.Contains(title); }
        internal static bool TrayAllows(ToolStripItem it) { return !Beginner || Expanded || "fav".Equals(it.Tag) || "open".Equals(it.Tag) || "ex".Equals(it.Tag) || TrayCore.Contains(it.Text); }

        // 홈 줄·카드에 마우스 시범을 달아요(시범이 있고 켜져 있으면 겹치는 풍선 설명은 치워요)
        internal static void Hover(Control c, string title, ToolTip tips, string when, string steps)
        {
            if (!DemoOn) return;
            c.MouseEnter += delegate { HoverDemo.Begin(title, c.RectangleToScreen(c.ClientRectangle), HoverDemo.FromGuide(when, steps)); };
            c.MouseLeave += delegate { HoverDemo.Stop(); };
            c.Disposed += delegate { HoverDemo.Stop(); };
            if (tips != null) tips.SetToolTip(c, "");
        }
    }

    // ───── 초점을 가져가지 않는 작은 창 바탕 ─────
    internal class NoFocusPopup : Form
    {
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE; return cp; }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }   // WM_MOUSEACTIVATE → 눌러도 활성화하지 않음
            base.WndProc(ref m);
        }
        internal NoFocusPopup()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Line; Padding = new Padding(1); Font = Theme.Font(10f);
        }
        internal static void Place(Form f, Rectangle anchor, bool nearAnchor)
        {
            Rectangle wa = Screen.FromRectangle(anchor.IsEmpty ? new Rectangle(Cursor.Position, new Size(1, 1)) : anchor).WorkingArea;
            int x, y;
            if (nearAnchor)
            {
                x = anchor.Right + 8; y = anchor.Top;
                if (x + f.Width > wa.Right) x = anchor.Left - f.Width - 8;
                if (x < wa.Left) x = Math.Max(wa.Left, Math.Min(wa.Right - f.Width, anchor.Left));
                if (x == anchor.Left) y = anchor.Bottom + 6;
                if (y + f.Height > wa.Bottom) y = wa.Bottom - f.Height - 8;
                if (y < wa.Top) y = wa.Top + 8;
            }
            else { x = wa.Right - f.Width - 16; y = wa.Bottom - f.Height - 96; }
            f.Location = new Point(x, y);
        }
    }

    // ───── ④ 마우스를 올리면 짧은 시범 ─────
    internal static class HoverDemo
    {
        internal const int DelayMs = 500, StepMs = 1400;
        static System.Windows.Forms.Timer delay, step;
        static DemoPopup popup;
        static string[] frames; static int at;
        internal static Form Popup { get { return popup != null && !popup.IsDisposed ? popup : null; } }
        internal static int Frame { get { return at; } }

        // 쓰는 법 표(HelpTable)의 '무엇·언제·어떻게'를 1~3장으로 써요. 없으면 null
        internal static string[] Frames(string name)
        {
            HelpEntry e = null;
            try { e = HelpTable.Find(name); } catch { }
            if (e == null) return null;
            var list = new List<string>();
            if (!string.IsNullOrEmpty(e.What)) list.Add(Short(e.What));
            if (!string.IsNullOrEmpty(e.When)) list.Add("언제: " + Short(e.When));
            string how = "";
            try { how = e.HowText ?? ""; } catch { }
            how = how.Replace("\r", "").Split('\n').FirstOrDefault(l => l.Trim().Length > 0) ?? "";
            if (how.Length > 0) list.Add("어떻게: " + Short(how.Trim()));
            return list.Count == 0 ? null : list.Take(3).ToArray();
        }
        // 홈 카드·줄의 '언제 쓰나요'와 단계 글에서 1~3장
        internal static string[] FromGuide(string when, string steps)
        {
            var list = new List<string>();
            if (!string.IsNullOrEmpty(when)) list.Add("언제: " + Short(when));
            string filled = "";
            try { filled = Hotkeys.Fill(steps ?? ""); } catch { filled = steps ?? ""; }
            foreach (string l in filled.Replace("\r", "").Split('\n'))
                if (l.Trim().Length > 0 && list.Count < 3) list.Add(Short(l.Trim()));
            return list.Count == 0 ? null : list.ToArray();
        }
        static string Short(string s) { s = s.Replace("\r", " ").Replace("\n", " ").Trim(); return s.Length > 70 ? s.Substring(0, 70) + "…" : s; }

        internal static void Begin(string name, Rectangle anchor) { Begin(name, anchor, null); }
        internal static void Begin(string name, Rectangle anchor, string[] custom)
        {
            Stop();
            if (!Extras4.DemoOn) return;
            string[] f = custom ?? Frames(name);
            if (f == null) return;
            bool moves = Extras4.DemoMoves;
            frames = moves ? f : new[] { f[0] };   // 움직임을 끄면 정적 설명 한 줄만
            at = 0;
            delay = new System.Windows.Forms.Timer { Interval = DelayMs };
            delay.Tick += delegate
            {
                delay.Stop();
                try
                {
                    popup = new DemoPopup(name, frames);
                    NoFocusPopup.Place(popup, anchor, true);
                    popup.Show();
                    if (frames.Length > 1)
                    {
                        step = new System.Windows.Forms.Timer { Interval = StepMs };
                        step.Tick += delegate { at = (at + 1) % frames.Length; if (popup != null && !popup.IsDisposed) popup.SetFrame(at); };
                        step.Start();
                    }
                }
                catch (Exception e) { Store.Log("시범 " + e.Message); }
            };
            delay.Start();
        }

        internal static void Stop()
        {
            foreach (var t in new[] { delay, step }) if (t != null) { t.Stop(); t.Dispose(); }
            delay = null; step = null;
            if (popup != null) { try { popup.Close(); popup.Dispose(); } catch { } popup = null; }
        }

        sealed class DemoPopup : NoFocusPopup
        {
            readonly Label body = new Label(), dots = new Label(), head = new Label();
            readonly string[] texts;
            internal DemoPopup(string name, string[] frames)
            {
                texts = frames;
                int w = 330;
                Panel inner = new Panel { BackColor = Theme.Panel, Dock = DockStyle.Fill };
                head.Text = name; head.Font = Theme.Bold(10f); head.ForeColor = Theme.Ink; head.SetBounds(12, 8, w - 24, 22);
                body.Font = Theme.Font(10f); body.ForeColor = Theme.Ink; body.AutoSize = false;
                int bodyH = 0;
                foreach (string t in frames) bodyH = Math.Max(bodyH, TextRenderer.MeasureText(t, body.Font, new Size(w - 24, 0), TextFormatFlags.WordBreak).Height);
                body.SetBounds(12, 34, w - 24, bodyH + 4);
                dots.Font = Theme.Font(9f); dots.ForeColor = Theme.Sub; dots.SetBounds(12, 34 + bodyH + 8, w - 24, 18);
                inner.Controls.AddRange(new Control[] { head, body, dots });
                Controls.Add(inner);
                ClientSize = new Size(w, 34 + bodyH + 8 + 18 + 10);
                SetFrame(0);
            }
            internal void SetFrame(int i)
            {
                body.Text = texts[i];
                var sb = new StringBuilder();
                if (texts.Length > 1) for (int k = 0; k < texts.Length; k++) sb.Append(k == i ? "● " : "○ ");
                dots.Text = sb.ToString().TrimEnd();
                dots.Visible = texts.Length > 1;
            }
        }
    }

    // ───── ① 복사 추천 알림(작은 한 줄 · 닫을 수 있음 · 초점 안 가져감) ─────
    internal sealed class ClipHint : NoFocusPopup
    {
        static ClipHint current;
        internal static ClipHint Current { get { return current != null && !current.IsDisposed ? current : null; } }
        internal string Message { get { return msg.Text; } }
        readonly Label msg = new Label();
        readonly System.Windows.Forms.Timer life = new System.Windows.Forms.Timer { Interval = 8000 };

        internal static void Show(ClipKind kind, Action open)
        {
            if (current != null && !current.IsDisposed) { current.Close(); current.Dispose(); }
            current = new ClipHint(kind, open);
            NoFocusPopup.Place(current, Rectangle.Empty, false);
            current.Show();
        }

        ClipHint(ClipKind kind, Action open)
        {
            int w = 340;
            Panel inner = new Panel { BackColor = Theme.Panel, Dock = DockStyle.Fill };
            string text = Extras4.HintText(kind);
            msg.Text = text; msg.Font = Theme.Font(10f); msg.ForeColor = Theme.Ink; msg.AutoSize = false;
            int h = TextRenderer.MeasureText(text, msg.Font, new Size(w - 28, 0), TextFormatFlags.WordBreak).Height;
            msg.SetBounds(12, 10, w - 52, h + 4);
            Label close = new Label { Text = "✕", Font = Theme.Bold(10f), ForeColor = Theme.Sub, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleCenter };
            close.SetBounds(w - 36, 6, 28, 26);
            Label go = new Label { Text = "열기", Font = Theme.Bold(10f), ForeColor = Theme.AccentText, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft };
            go.SetBounds(12, 10 + h + 8, 80, 24);
            Label note = new Label { Text = "닫아도 괜찮아요 · 설정에서 끌 수 있어요", Font = Theme.Font(8.5f), ForeColor = Theme.Sub, TextAlign = ContentAlignment.MiddleRight };
            note.SetBounds(90, 10 + h + 8, w - 102, 24);
            inner.Controls.AddRange(new Control[] { msg, close, go, note });
            Controls.Add(inner);
            ClientSize = new Size(w, 10 + h + 8 + 24 + 10);
            close.Click += delegate { Close(); };
            go.Click += delegate { Close(); try { if (open != null) open(); } catch (Exception e) { Store.Log("복사추천 열기 " + e.Message); } };
            life.Tick += delegate { life.Stop(); Close(); };
            life.Start();
            FormClosed += delegate { life.Stop(); life.Dispose(); };
        }
    }

    // 클립보드가 바뀌었다는 알림만 받아요(내용은 알림이 켜져 있을 때만 읽고, 분류한 뒤 바로 버려요)
    internal sealed class ClipWatch : NativeWindow, IDisposable
    {
        [DllImport("user32.dll", SetLastError = true)] static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        readonly Action<ClipKind> onKind;
        System.Windows.Forms.Timer wait;
        ClipKind lastKind; DateTime lastAt = DateTime.MinValue;

        internal ClipWatch(Action<ClipKind> onKind)
        {
            this.onKind = onKind;
            CreateHandle(new CreateParams { Parent = (IntPtr)(-3) });   // 보이지 않는 '메시지 전용' 창
            AddClipboardFormatListener(Handle);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x031D) Changed();   // WM_CLIPBOARDUPDATE
            base.WndProc(ref m);
        }

        void Changed()
        {
            if (!Extras4.ClipOn) return;
            if (Anim.IsBusy) return;   // 매크로가 도는 중에는 척척이 클립보드를 빌려 써요
            try
            {
                uint pid; GetWindowThreadProcessId(GetClipboardOwner(), out pid);
                if (pid == (uint)Process.GetCurrentProcess().Id) return;   // 척척이 직접 복사한 것은 건너뜀
            }
            catch { }
            if (wait != null) { wait.Stop(); wait.Dispose(); }
            wait = new System.Windows.Forms.Timer { Interval = 350 };   // 복사한 프로그램이 다 끝낼 때까지 잠깐
            wait.Tick += delegate { wait.Stop(); wait.Dispose(); wait = null; Read(); };
            wait.Start();
        }

        void Read()
        {
            if (!Extras4.ClipOn) return;
            ClipKind kind = ClipKind.None;
            try
            {
                IDataObject d = Clipboard.GetDataObject();
                if (d == null || d.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing")) return;   // 암호 관리자 등이 '보지 말아 달라'고 표시한 것
                if (!d.GetDataPresent(DataFormats.UnicodeText)) return;
                kind = Extras4.Classify(d.GetData(DataFormats.UnicodeText) as string);   // 글은 이 줄 안에서만 쓰고 버려요
            }
            catch { return; }
            if (kind == ClipKind.None) return;
            if (kind == lastKind && (DateTime.Now - lastAt).TotalSeconds < 30) return;   // 같은 종류는 30초에 한 번만
            lastKind = kind; lastAt = DateTime.Now;
            onKind(kind);
        }

        public void Dispose()
        {
            if (wait != null) { wait.Stop(); wait.Dispose(); wait = null; }
            if (Handle != IntPtr.Zero) { RemoveClipboardFormatListener(Handle); DestroyHandle(); }
        }
    }

    // ───── ⑧ 앞에 있는 창의 프로그램 지켜보기(1초에 한 번 보기만 · 초점은 건드리지 않음) ─────
    internal static class ForegroundWatch
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int max);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder buffer, ref int size);

        internal static ToolSet Current = ToolSet.Default;   // 마지막으로 본 '다른 프로그램'의 도구 모음
        static readonly Dictionary<uint, string> names = new Dictionary<uint, string>();
        // 작업 표시줄·트레이를 눌러서 앞 창이 잠깐 바뀌는 것은 무시(그래야 트레이 메뉴를 열 때 직전 프로그램이 남아 있어요)
        static readonly string[] Ignore = { "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "NotifyIconOverflowWindow", "TopLevelWindowForOverflowXamlIsland", "#32768", "TaskListThumbnailWnd", "XamlExplorerHostIslandWindow" };

        internal static string ExeOverride;   // 시험용: 진짜 앞 창 대신 이 프로그램 이름을 본 것처럼

        internal static void Poll()
        {
            if (!Extras4.ToolsetOn) { Current = ToolSet.Default; return; }
            if (ExeOverride != null) { Current = Extras4.ToolSetOf(ExeOverride); return; }
            try
            {
                IntPtr w = GetForegroundWindow();
                if (w == IntPtr.Zero) return;
                uint pid; GetWindowThreadProcessId(w, out pid);
                if (pid == (uint)Process.GetCurrentProcess().Id) return;   // 척척 자신의 창은 건너뜀
                var cls = new StringBuilder(64); GetClassName(w, cls, 64);
                if (Ignore.Contains(cls.ToString())) return;
                Current = Extras4.ToolSetOf(NameOf(pid));
            }
            catch { }
        }

        static string NameOf(uint pid)
        {
            string n;
            if (names.TryGetValue(pid, out n)) return n;
            n = "";
            IntPtr h = OpenProcess(0x1000, false, pid);   // PROCESS_QUERY_LIMITED_INFORMATION
            if (h != IntPtr.Zero)
            {
                try { var sb = new StringBuilder(520); int size = sb.Capacity; if (QueryFullProcessImageName(h, 0, sb, ref size)) n = Path.GetFileName(sb.ToString()); }
                finally { CloseHandle(h); }
            }
            if (names.Count > 100) names.Clear();
            names[pid] = n;
            return n;
        }
    }

    public partial class MainForm
    {
        System.Windows.Forms.Timer extrasTimer;
        ClipWatch clipWatch;
        SmartClipboard smartClipboard;

        void OpenSmartClipboard()
        {
            if (smartClipboard != null) smartClipboard.Open();
        }
        ToolStripMenuItem extraExpand;
        readonly List<ToolStripItem> extraHidden = new List<ToolStripItem>();
        readonly HashSet<ToolStripItem> extraDemoItems = new HashSet<ToolStripItem>();
        PhoneUi.PillButton homeExpand;

        // 설정 값에 맞춰 복사 지켜보기를 켜고 끔 + 앞 창 살피기(1초마다)
        void SyncExtras()
        {
            if (smartClipboard != null) smartClipboard.TrackTarget();
            bool want = Extras4.ClipOn && !quitting;
            if (want && clipWatch == null && IsHandleCreated) clipWatch = new ClipWatch(ShowClipHint);
            else if (!want && clipWatch != null) { clipWatch.Dispose(); clipWatch = null; }
            ForegroundWatch.Poll();
        }

        void ShowClipHint(ClipKind kind)
        {
            if (quitting) return;
            Action open = null;
            if (kind == ClipKind.Table) open = delegate { SumCheckForm.Open(); };
            else if (kind == ClipKind.Text) open = MakeAction("text_tools");
            else if (kind == ClipKind.Link) open = delegate { OpenRunPicker(); };
            ClipHint.Show(kind, open);
        }

        // 트레이 메뉴 끝에서 한 번: 열 때마다 초보자 모드·창별 도구 줄을 맞추고, 줄마다 시범을 달아요
        void AttachExtras4(ContextMenuStrip m)
        {
            if (smartClipboard == null)
            {
                smartClipboard = new SmartClipboard(delegate { return quitting || Anim.IsBusy; });
                Disposed += delegate { smartClipboard.Dispose(); smartClipboard = null; };
            }
            extraExpand = new ToolStripMenuItem("▾ 전체 기능 펼치기", null, delegate
            {
                Extras4.Expanded = !Extras4.Expanded;
                BeginInvoke((Action)delegate { try { typeof(NotifyIcon).GetMethod("ShowContextMenu", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(tray, null); } catch { m.Show(Cursor.Position); } });
            }) { Tag = "ex", Visible = false, ToolTipText = "초보자 모드에서 숨긴 줄까지 모두 보여 줘요. 다시 누르면 핵심만 보여요." };
            m.Closed += delegate { HoverDemo.Stop(); };
            m.Opening += delegate { try { ApplyExtrasTray(m); } catch (Exception e) { Store.Log("추가 메뉴 " + e.Message); } };
            extrasTimer = new System.Windows.Forms.Timer { Interval = 1000 };
            extrasTimer.Tick += delegate { if (!quitting) SyncExtras(); };
            extrasTimer.Start();
        }

        internal ToolStripItem[] ExtraToolItems(ToolSet s)
        {
            switch (s)
            {
                case ToolSet.Excel: return new ToolStripItem[] {
                    new ToolStripMenuItem("합계 검산 (엑셀)", null, delegate { SumCheckForm.Open(); }),
                    new ToolStripMenuItem("금액 한글로 바꾸기", null, delegate { OpenMoneyInput(IntPtr.Zero, null); }),
                    new ToolStripMenuItem("매크로 실행", null, delegate { OpenMacroPicker(); }) };
                case ToolSet.Hangul: return new ToolStripItem[] {
                    new ToolStripMenuItem("문장 고르기", null, delegate { OpenPhrasePicker(); }),
                    new ToolStripMenuItem("특수기호 판", null, delegate { OpenSymbolBoard(); }),
                    new ToolStripMenuItem("금액 한글로 바꾸기", null, delegate { OpenMoneyInput(IntPtr.Zero, null); }) };
                case ToolSet.Browser: return new ToolStripItem[] {
                    new ToolStripMenuItem("화면 캡처 (저장 + 복사)", null, delegate { StartCapture(CapMode.SaveCopy); }),
                    new ToolStripMenuItem("긴 화면 캡처 (스크롤하며 이어 찍기)", null, delegate { StartCapture(CapMode.LongShot); }),
                    new ToolStripMenuItem("캡처해서 글자 뽑기", null, delegate { StartCapture(CapMode.Ocr); }),
                    new ToolStripMenuItem("빠른 실행", null, delegate { OpenRunPicker(); }) };
                default: return new ToolStripItem[0];
            }
        }

        internal void ApplyExtrasTray(ContextMenuStrip m)
        {
            // 창별 도구 모음(앞에 둔 프로그램이 엑셀·한글·브라우저일 때만 · 기본이면 줄 없음)
            foreach (ToolStripItem old in m.Items.Cast<ToolStripItem>().Where(x => "ex_tools".Equals(x.Tag)).ToArray()) { m.Items.Remove(old); old.Dispose(); }
            ForegroundWatch.Poll();
            ToolSet s = ForegroundWatch.Current;
            if (Extras4.ToolsetOn && s != ToolSet.Default)
            {
                var g = new ToolStripMenuItem("📌 지금 창 · " + Extras4.ToolSetName(s)) { Tag = "ex_tools", Font = Theme.Bold(10f),
                    ToolTipText = "지금 쓰던 프로그램(" + (s == ToolSet.Excel ? "엑셀" : s == ToolSet.Hangul ? "한글" : "인터넷 창") + ")에서 자주 쓰는 기능만 모았어요. 설정에서 끌 수 있어요." };
                g.DropDownItems.AddRange(ExtraToolItems(s));
                g.Image = IconTile.For("지금 창", 16);
                foreach (ToolStripMenuItem sub in g.DropDownItems.OfType<ToolStripMenuItem>()) sub.Image = IconTile.For(sub.Text, 16);
                int at = 1;
                for (int i = 0; i < m.Items.Count; i++) if ("open".Equals(m.Items[i].Tag) || "fav".Equals(m.Items[i].Tag)) at = i + 1;
                m.Items.Insert(at, g);
            }
            // 초보자 모드: 핵심 줄만 · [전체 기능 펼치기]
            foreach (ToolStripItem it in extraHidden) it.Visible = true;
            extraHidden.Clear();
            bool hide = Extras4.Beginner && !Extras4.Expanded;
            if (hide)
            {
                foreach (ToolStripItem it in m.Items)
                {
                    if (it is ToolStripSeparator || !it.Available || Extras4.TrayAllows(it)) continue;
                    it.Visible = false; extraHidden.Add(it);
                }
                bool prevSep = true;
                foreach (ToolStripItem it in m.Items)
                {
                    if (it is ToolStripSeparator)
                    {
                        if (!it.Available) continue;
                        if (prevSep) { it.Visible = false; extraHidden.Add(it); } else prevSep = true;
                    }
                    else if (it.Available) prevSep = false;
                }
                for (int i = m.Items.Count - 1; i >= 0; i--)
                {
                    if (!m.Items[i].Available) continue;
                    if (m.Items[i] is ToolStripSeparator) { m.Items[i].Visible = false; extraHidden.Add(m.Items[i]); }
                    break;
                }
            }
            // [전체 기능 펼치기] 줄은 초보자 모드일 때만 메뉴에 넣어요(꺼 두면 예전 메뉴 그대로)
            if (m.Items.Contains(extraExpand)) m.Items.Remove(extraExpand);
            if (Extras4.Beginner)
            {
                int at = m.Items.Count;
                for (int i = 0; i < m.Items.Count; i++) if ("설정".Equals(m.Items[i].Text)) { at = i; break; }
                m.Items.Insert(at, extraExpand);
                extraExpand.Visible = true;
            }
            extraExpand.Text = Extras4.Expanded ? "▴ 핵심만 보기" : "▾ 전체 기능 펼치기";
            // 마우스 올림 시범(줄마다 한 번만 달아요)
            foreach (ToolStripMenuItem item in AllMenuItems(m.Items))
            {
                if (extraDemoItems.Contains(item)) continue;
                if (!Extras4.DemoOn || HoverDemo.Frames(item.Text) == null) continue;
                ToolStripMenuItem it2 = item;
                it2.MouseEnter += delegate { HoverDemo.Begin(it2.Text, it2.Owner == null ? Rectangle.Empty : it2.Owner.RectangleToScreen(it2.Bounds)); };
                it2.MouseLeave += delegate { HoverDemo.Stop(); };
                extraDemoItems.Add(it2);
            }
        }

        void BuildHomeExpand()
        {
            homeExpand = PhoneUi.PillButton.Soft(Extras4.Expanded ? "▴ 핵심만 보기" : "▾ 전체 기능 펼치기");
            homeExpand.Font = Theme.Bold(9.5f * Theme.Zoom);
            homeExpand.Visible = false;
            homeExpand.AccessibleName = "초보자 모드 전체 기능 펼치기";
            homeExpand.Click += delegate { Extras4.Expanded = !Extras4.Expanded; BeginInvoke((Action)BuildHomeContent); };
            tips.SetToolTip(homeExpand, "초보자 모드에서 숨긴 기능까지 모두 보여 줘요. 다시 누르면 핵심만 보여요.");
            homeColumn.Controls.Add(homeExpand);
        }

        void AddExtras4Settings(SettingsForm f)
        {
            f.AddHeading("편의 도우미", "", "복사한 내용 추천 · 마우스 올림 시범 · 초보자 모드 · 창별 도구", "처음 쓰거나 엑셀·한글·인터넷을 오가며 쓸 때");
            f.AddCheck("복사한 내용에 맞는 기능 추천", Extras4.KeyClip, false,
                "언제: 표·숫자·글·주소를 복사했을 때 어떤 척척 기능이 어울리는지 알고 싶을 때.\n어떻게: 켜 두면 복사한 뒤 작은 알림이 한 줄 떠요(닫아도 돼요). 복사한 글은 이 PC 안에서 종류만 가리고 바로 버려요. 저장·기록·전송은 하지 않아요.");
            f.AddCheck("기능에 마우스를 올리면 짧은 시범 보기", Extras4.KeyDemo, true,
                "언제: 기능이 무엇인지 눌러 보기 전에 알고 싶을 때.\n어떻게: 메뉴·홈의 기능 위에 마우스를 0.5초 올려 두면 쓰는 법이 1~3장으로 바뀌며 보여요. 마우스를 떼면 사라지고, 쓰던 창의 입력은 그대로예요.");
            f.AddCheck("시범 움직이기 (끄면 설명 한 줄만)", Extras4.KeyDemoMotion, true,
                "끄면 시범이 장면을 바꾸지 않고 설명 한 줄만 보여 줘요. 화면 꾸미기의 '모든 움직임'을 꺼도 같아요.");
            f.AddCheck("초보자 모드 (핵심 기능만 보기)", Extras4.KeyBeginner, false,
                "언제: 처음 써서 기능이 너무 많아 보일 때.\n어떻게: 켜면 홈과 트레이 메뉴에 자주 쓰는 핵심(문장·캡처·날짜·금액·빠른 실행·글쓰기)만 보여요. 맨 아래 [전체 기능 펼치기]를 누르면 모두 보여요. 끄면 예전 화면 그대로예요.");
            f.AddCheck("엑셀·한글·인터넷 창에 맞춰 도구 모음 바꾸기", Extras4.KeyToolset, true,
                "언제: 엑셀·한글·인터넷 창에서 일하다 트레이 메뉴를 열 때.\n어떻게: 앞에 두었던 프로그램의 이름(EXCEL·Hwp·chrome·msedge·whale·firefox)을 보고, 트레이 메뉴 위쪽에 그 프로그램용 기능 줄을 보여 줘요. 그 밖의 프로그램은 기본 메뉴 그대로예요. 창 제목은 읽지 않고, 창 포커스도 바꾸지 않아요.");
            f.AddNote("언제·어떻게는 각 줄 위에 마우스를 올리면 나와요. 복사 추천은 처음에는 꺼져 있어요(켜야 복사를 살펴봐요).");
        }
    }
}
