// 12/19 06시 채택 4·5번
//  4) 실패 도리도리: 단축키·매크로가 실패하면 척척 창이 좌우로 6→4→2px 세 번(0.3초) 흔들리고, 빨간 테두리(2px)와 아래 안내 글이 나와요.
//     포커스를 안 뺏고, 창이 숨어 있으면 흔들지 않고 작업표시줄 아이콘만 깜빡여요. 5초 안에 같은 실패는 한 번만.
//  5) 25분 집중 타이머: 홈 위쪽 '집중' 칸(남은 시간 + 아래 2px 진행선) · 끝나면 우측 하단 작은 카드(소리·포커스 없음) → 쉬는 5분 표시.
//     시간은 실제 시계 기준이라 절전 뒤에도 맞아요. 쉬는 중이 아니면 타이머를 돌리지 않아요(쉴 때 CPU 0).
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    // ───── 4) 실패 도리도리 ─────
    internal static class FailShake
    {
        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASHWINFO f);
        [StructLayout(LayoutKind.Sequential)] struct FLASHWINFO { public uint cbSize; public IntPtr hwnd; public uint dwFlags; public uint uCount; public uint dwTimeout; }

        internal const int AmpMs = 100;                         // 한 번 흔들리는 데 걸리는 시간(3번 = 0.3초)
        internal static readonly int[] Amps = { 6, 4, 2 };      // 좌우 6px → 4px → 2px
        internal const int BorderPx = 2, BorderAfterMs = 400, NoteMs = 3000, SameMs = 5000;
        internal static Func<DateTime> Now = delegate { return DateTime.UtcNow; };
        internal static int ShakeCount, FlashCount;             // 점검용 세기

        static DateTime lastAt = DateTime.MinValue; static string lastKey = "";
        static Form borderForm, noteForm; static Timer shakeTimer, noteTimer;
        internal static Form BorderForm { get { return borderForm != null && !borderForm.IsDisposed ? borderForm : null; } }
        internal static Form NoteForm { get { return noteForm != null && !noteForm.IsDisposed ? noteForm : null; } }
        internal static readonly Color BorderColor = Color.FromArgb(229, 83, 75);   // BAD #e5534b
        internal static Color BadColor { get { return Family.Bad; } }   // 글자는 밝기에 맞춰 읽기 좋게 조정된 BAD

        // 어느 스레드에서 불러도 돼요. 같은 안내는 5초 안에 한 번만.
        internal static void Raise(string message)
        {
            try
            {
                MainForm main = Application.OpenForms.OfType<MainForm>().FirstOrDefault();
                if (main == null || main.IsDisposed) return;
                if (main.InvokeRequired) { main.BeginInvoke((Action)delegate { Raise(message); }); return; }
                string key = message ?? "";
                DateTime now = Now();
                if (key == lastKey && (now - lastAt).TotalMilliseconds < SameMs) return;
                lastKey = key; lastAt = now;
                bool shown = main.Visible && main.WindowState != FormWindowState.Minimized && main.Opacity > 0;
                if (!shown) { Flash(main); FlashCount++; return; }
                Stop();
                ShakeCount++;
                Start(main, message);
            }
            catch (Exception e) { Store.Log("실패 흔들기 " + e.Message); }
        }

        static void Flash(Form main)
        {
            try
            {
                if (!main.IsHandleCreated) return;
                FLASHWINFO f = new FLASHWINFO { hwnd = main.Handle, dwFlags = 2 | 12, uCount = 3, dwTimeout = 0 };   // 작업표시줄 아이콘 + 창이 앞에 올 때까지 3번
                f.cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO));
                FlashWindowEx(ref f);
            }
            catch { }
        }

        static void Stop()
        {
            if (shakeTimer != null) { shakeTimer.Stop(); shakeTimer.Dispose(); shakeTimer = null; }
            if (noteTimer != null) { noteTimer.Stop(); noteTimer.Dispose(); noteTimer = null; }
            if (borderForm != null) { try { borderForm.Close(); borderForm.Dispose(); } catch { } borderForm = null; }
            if (noteForm != null) { try { noteForm.Close(); noteForm.Dispose(); } catch { } noteForm = null; }
        }

        class Overlay : Form
        {
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams
            {
                get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE; return cp; }
            }
            internal Overlay() { FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; }
        }

        static void Start(MainForm main, string message)
        {
            float z = Theme.Zoom;
            Point origin = main.Location;
            bool canMove = main.WindowState == FormWindowState.Normal && Motion.AllOn && Motion.WindowsAllows;   // 움직임을 끈 사람에겐 테두리·글만
            Rectangle r = main.Parent == null ? main.Bounds : main.Parent.RectangleToScreen(main.Bounds);   // 점검에서는 창이 다른 창 안에 있어서 화면 자리로 바꿔요
            Point sOrigin = r.Location;

            // 빨간 테두리: 창 둘레 2px 만 남기고 가운데는 뚫어 둠(바탕을 칠하지 않아요 · 클릭은 그대로 아래 창으로)
            var border = new Overlay { BackColor = BorderColor, Bounds = r };
            Region hole = new Region(new Rectangle(0, 0, r.Width, r.Height));
            hole.Exclude(new Rectangle(BorderPx, BorderPx, Math.Max(1, r.Width - BorderPx * 2), Math.Max(1, r.Height - BorderPx * 2)));
            border.Region = hole;
            border.Show();
            borderForm = border;

            // 창 아래 작은 글 한 줄(3초)
            string text = message ?? "";
            Font font = Theme.Font(9.5f * z);
            Size ts = TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            var note = new NoteBox(text, font, new Size(ts.Width + (int)(20 * z), ts.Height + (int)(10 * z)));
            Rectangle wa = Screen.FromRectangle(r).WorkingArea;
            int nx = Math.Max(wa.Left + 4, Math.Min(r.Left + (r.Width - note.Width) / 2, wa.Right - note.Width - 4));
            int ny = r.Bottom + 4;
            if (ny + note.Height > wa.Bottom) ny = Math.Max(wa.Top, wa.Bottom - note.Height - 8);   // 아래 자리가 없으면 창 안쪽 아래
            note.Location = new Point(nx, ny);
            note.Show();
            noteForm = note;
            noteTimer = new Timer { Interval = NoteMs };
            noteTimer.Tick += delegate { Stop(); };
            noteTimer.Start();

            // 흔들기: 시간에 맞춰 좌우로만(상하 0) → 0.3초 뒤 원래 자리 → 0.4초 더 있다가 테두리 걷음
            long t0 = Environment.TickCount;
            int shakeEnd = AmpMs * Amps.Length;
            shakeTimer = new Timer { Interval = 15 };
            shakeTimer.Tick += delegate
            {
                int t = unchecked(Environment.TickCount - (int)t0);
                if (main.IsDisposed) { Stop(); return; }
                if (t >= shakeEnd)
                {
                    if (canMove && main.WindowState == FormWindowState.Normal) main.Location = origin;
                    if (borderForm != null) borderForm.Location = sOrigin;
                    if (t >= shakeEnd + BorderAfterMs) { if (shakeTimer != null) { shakeTimer.Stop(); shakeTimer.Dispose(); shakeTimer = null; } if (borderForm != null) { try { borderForm.Close(); borderForm.Dispose(); } catch { } borderForm = null; } }
                    return;
                }
                if (!canMove) return;
                int dx = Offset(t);
                main.Location = new Point(origin.X + dx, origin.Y);
                if (borderForm != null) borderForm.Location = new Point(sOrigin.X + dx, sOrigin.Y);
            };
            shakeTimer.Start();
        }

        // t(ms) 때의 좌우 이동량: 6 → 4 → 2px 로 줄어드는 사인 세 번
        internal static int Offset(int t)
        {
            if (t < 0 || t >= AmpMs * Amps.Length) return 0;
            int cycle = t / AmpMs;
            double phase = (t % AmpMs) / (double)AmpMs;
            return (int)Math.Round(Amps[cycle] * Math.Sin(phase * 2 * Math.PI));
        }

        sealed class NoteBox : Overlay
        {
            readonly string text; readonly Font font; readonly ToolTip tip = new ToolTip { ShowAlways = true, InitialDelay = 300, AutoPopDelay = 8000 };
            internal NoteBox(string text, Font font, Size size)
            {
                this.text = text; this.font = font; Size = size; BackColor = Theme.Panel;
                SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
                tip.SetToolTip(this, "단축키나 매크로가 끝까지 못 갔다는 안내예요. 3초 뒤 저절로 사라져요.");
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                e.Graphics.Clear(Theme.Panel);
                TextRenderer.DrawText(e.Graphics, text, font, new Rectangle(0, 0, Width, Height), BadColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis);
                using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            }
            protected override void Dispose(bool disposing) { if (disposing) tip.Dispose(); base.Dispose(disposing); }
        }
    }

    // ───── 5) 25분 집중 타이머 ─────
    internal enum FocusState { Idle, Running, Paused, Break }

    internal static class FocusTimer
    {
        internal const int FocusMin = 25, BreakMin = 5;
        internal static Func<DateTime> Now = delegate { return DateTime.UtcNow; };   // 실제 시계(절전해도 흐름) · 점검용으로 바꿀 수 있어요
        internal static Func<bool> Confirm = delegate
        {
            return MessageBox.Show("지금까지 센 시간이 사라져요. 처음부터 다시 할까요?", "집중", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
        };
        internal static event Action Changed;            // 상태가 바뀌거나 보이는 초가 바뀔 때
        internal static event Action FocusFinished;      // 25분이 끝났을 때(카드가 이걸 들어요)
        internal static event Action BreakFinished;

        static FocusState state = FocusState.Idle;
        static DateTime endAt;
        static TimeSpan leftWhenPaused = TimeSpan.FromMinutes(FocusMin);
        static TimeSpan total = TimeSpan.FromMinutes(FocusMin);
        static Timer tick; static int shownSec = -1;

        internal static FocusState State { get { return state; } }
        internal static TimeSpan Total { get { return total; } }
        internal static TimeSpan Left
        {
            get
            {
                if (state == FocusState.Running || state == FocusState.Break) { TimeSpan l = endAt - Now(); return l < TimeSpan.Zero ? TimeSpan.Zero : l; }
                if (state == FocusState.Paused) return leftWhenPaused;
                return TimeSpan.FromMinutes(FocusMin);
            }
        }
        internal static double Done { get { double d = 1 - Left.TotalSeconds / total.TotalSeconds; return Math.Max(0, Math.Min(1, d)); } }   // 진행선 길이 0~1
        internal static bool Started { get { return state == FocusState.Running || state == FocusState.Paused; } }
        internal static string Format(TimeSpan t)
        {
            int s = (int)Math.Ceiling(t.TotalSeconds);
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        static void Begin(FocusState to, TimeSpan len)
        {
            state = to; total = len; endAt = Now() + len; leftWhenPaused = len;
            StartTick(); Raise();
        }
        internal static void Start() { Begin(FocusState.Running, TimeSpan.FromMinutes(FocusMin)); }
        internal static void StartBreak() { Begin(FocusState.Break, TimeSpan.FromMinutes(BreakMin)); }
        internal static void Pause()
        {
            if (state != FocusState.Running) return;
            leftWhenPaused = Left; state = FocusState.Paused; StopTick(); Raise();
        }
        internal static void Resume()
        {
            if (state != FocusState.Paused) return;
            endAt = Now() + leftWhenPaused; state = FocusState.Running; StartTick(); Raise();
        }
        // 진행 중(돌거나 멈춘 상태)이면 확인 한 번. 확인하면 처음 모습(25:00)으로 돌아가요.
        internal static void Reset()
        {
            if (Started && !Confirm()) return;
            state = FocusState.Idle; total = TimeSpan.FromMinutes(FocusMin); leftWhenPaused = total; StopTick(); Raise();
        }

        static void StartTick()
        {
            shownSec = -1;
            if (tick == null) { tick = new Timer { Interval = 250 }; tick.Tick += delegate { Tick(); }; }
            tick.Start();
        }
        static void StopTick() { if (tick != null) tick.Stop(); }
        static void Raise() { Action a = Changed; if (a != null) a(); }

        // 늦게 깨어나도(절전 뒤) 시계로 다시 재서 정확해요.
        internal static void Tick()
        {
            if (state != FocusState.Running && state != FocusState.Break) return;
            TimeSpan left = Left;
            if (left <= TimeSpan.Zero)
            {
                bool wasFocus = state == FocusState.Running;
                state = FocusState.Idle; total = TimeSpan.FromMinutes(FocusMin); leftWhenPaused = total; StopTick();
                Action a = wasFocus ? FocusFinished : BreakFinished; if (a != null) a(); Raise();   // 끝 알림(카드)이 먼저, 그다음 화면 갱신
                return;
            }
            int sec = (int)Math.Ceiling(left.TotalSeconds);
            if (sec != shownSec) { shownSec = sec; Raise(); }
        }
    }

    // 홈의 '집중' 칸: 집중 · 남은 시간(글) · 아래 2px 진행선 · [집중 시작 / 잠깐 멈춤 / 이어서 / 처음부터]
    internal sealed class FocusStrip : PhoneUi.RoundCard
    {
        readonly Label title, time;
        readonly PhoneUi.PillButton main, pause, reset;
        readonly ToolTip tips;
        Rectangle lineRect;

        internal FocusStrip(ToolTip tips)
        {
            this.tips = tips;
            float z = Theme.Zoom;
            Fill = Theme.Panel; Height = (int)(64 * z); AccessibleName = "집중 타이머";
            title = new Label { Text = "집중", Font = Theme.Bold(10f * z), ForeColor = Theme.Sub, AutoSize = true, BackColor = Color.Transparent, UseMnemonic = false };
            time = new Label { Text = "25:00", Font = Theme.Bold(15f * z), ForeColor = PhoneUi.Look.Ink, AutoSize = true, BackColor = Color.Transparent, UseMnemonic = false, AccessibleName = "집중 남은 시간" };
            main = PhoneUi.PillButton.Primary("집중 시작"); pause = PhoneUi.PillButton.Soft("잠깐 멈춤"); reset = PhoneUi.PillButton.Soft("처음부터");
            foreach (PhoneUi.PillButton b in new[] { main, pause, reset }) { b.Font = Theme.Bold(9.5f * z); b.Size = new Size((int)(100 * z), (int)(38 * z)); b.FitText(); }
            Controls.AddRange(new Control[] { title, time, main, pause, reset });
            main.Click += delegate
            {
                if (FocusTimer.State == FocusState.Paused) FocusTimer.Resume(); else FocusTimer.Start();
            };
            pause.Click += delegate { FocusTimer.Pause(); };
            reset.Click += delegate { FocusTimer.Reset(); };
            Tip(this, "25분 집중 타이머예요. 공부·작업에 집중할 시간을 재요. 끝나면 오른쪽 아래에 작은 알림이 떠요. 쉬는 5분도 이어서 보여 줘요.");
            Tip(title, "25분 동안 한 가지에 집중할 때 써요.");
            Tip(time, "남은 시간이에요. 컴퓨터를 잠깐 재워도 실제 시간으로 맞춰 줘요.");
            Tip(main, "누르면 25분 집중이 시작돼요. 멈췄다면 이어서 세요.");
            Tip(pause, "잠깐 자리를 비울 때 시간을 멈춰 둬요. 다시 누르면 이어서 세요.");
            Tip(reset, "처음부터 다시 세요. 세던 중이면 한 번 물어봐요.");
            FocusTimer.Changed += Sync;
            Disposed += delegate { FocusTimer.Changed -= Sync; };
            Resize += delegate { Place(); };
            Sync();
        }

        void Tip(Control c, string text) { if (tips != null) tips.SetToolTip(c, text); }

        void Sync()
        {
            if (IsDisposed) return;
            FocusState s = FocusTimer.State;
            title.Text = s == FocusState.Break ? "쉬는 중" : s == FocusState.Paused ? "집중 · 멈춤" : "집중";
            time.Text = FocusTimer.Format(FocusTimer.Left);
            main.Text = s == FocusState.Paused ? "이어서" : "집중 시작";
            main.Visible = s == FocusState.Idle || s == FocusState.Paused || s == FocusState.Break;   // 주 버튼은 시작·이어서만
            pause.Visible = s == FocusState.Running;
            reset.Visible = FocusTimer.Started;
            main.AccessibleName = main.Text;
            Place();
            Invalidate();
        }

        void Place()
        {
            float z = Theme.Zoom;
            int pad = (int)(18 * z);
            title.Location = new Point(pad, (Height - title.Height) / 2);
            time.Location = new Point(title.Right + (int)(10 * z), (Height - time.Height) / 2 - 2);
            lineRect = new Rectangle(time.Left, time.Bottom + 1, time.Width, 2);
            int x = Width - pad;
            foreach (PhoneUi.PillButton b in new[] { reset, main, pause })
            {
                if (!b.Visible) continue;
                x -= b.Width; b.Location = new Point(x, (Height - b.Height) / 2); x -= (int)(8 * z);
            }
        }

        // 남은 시간 글 아래 2px 진행선(대표색) · 뒤에는 옅은 선
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (lineRect.Width <= 0) return;
            using (var track = new SolidBrush(Theme.Line)) e.Graphics.FillRectangle(track, lineRect);
            int w = (int)Math.Round(lineRect.Width * FocusTimer.Done);
            if (FocusTimer.State == FocusState.Idle) w = 0;
            if (w > 0) using (var fill = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(fill, lineRect.X, lineRect.Y, w, lineRect.Height);
        }

        // 점검용
        internal Label TimeLabel { get { return time; } }
        internal PhoneUi.PillButton MainButton { get { return main; } }
        internal PhoneUi.PillButton PauseButton { get { return pause; } }
        internal PhoneUi.PillButton ResetButton { get { return reset; } }
        internal Rectangle LineRect { get { return lineRect; } }
    }

    // 끝났을 때 오른쪽 아래 작은 카드(포커스·소리 없음) → 10초 뒤(또는 [쉬기 시작]) '쉬는 중 4:12' 로 줄어들어요
    internal sealed class FocusCard : Form
    {
        internal const int ShrinkMs = 10000, EndNoteMs = 4000;
        static FocusCard current;
        internal static FocusCard Current { get { return current != null && !current.IsDisposed ? current : null; } }
        static bool hooked;

        internal static void Hook()
        {
            if (hooked) return; hooked = true;
            FocusTimer.FocusFinished += delegate { Pop(); };
            FocusTimer.BreakFinished += delegate { if (Current != null) Current.ShowEnded(); };
        }

        static void Pop()
        {
            try
            {
                if (current != null && !current.IsDisposed) { current.Close(); current.Dispose(); }
                current = new FocusCard(); current.Show();
            }
            catch (Exception e) { Store.Log("집중 카드 " + e.Message); }
        }

        readonly ToolTip tips = new ToolTip { ShowAlways = true, InitialDelay = 300, AutoPopDelay = 8000 };
        readonly PhoneUi.PillButton startBreak, later;
        readonly Timer shrink = new Timer { Interval = ShrinkMs };
        readonly Timer endTimer = new Timer { Interval = EndNoteMs };
        string headline = "25분 집중 끝 · 5분 쉬어요";
        bool chip, ended;
        Font font, small;

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE; return cp; }
        }

        FocusCard()
        {
            float z = Theme.Zoom;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = Theme.Panel; DoubleBuffered = true; AccessibleName = "집중 끝 알림";
            font = Theme.Bold(10.5f * z); small = Theme.Font(10f * z);
            startBreak = PhoneUi.PillButton.Primary("쉬기 시작"); later = PhoneUi.PillButton.Soft("나중에");
            foreach (PhoneUi.PillButton b in new[] { startBreak, later }) { b.Font = Theme.Bold(9.5f * z); b.Size = new Size((int)(96 * z), (int)(36 * z)); b.FitText(); b.TabStop = false; }
            Controls.AddRange(new Control[] { startBreak, later });
            startBreak.Click += delegate { FocusTimer.StartBreak(); ToChip(); };
            later.Click += delegate { Close(); };
            tips.SetToolTip(this, "25분 집중이 끝났다는 작은 알림이에요. 쉬고 싶으면 [쉬기 시작]을 누르세요. 아무것도 안 하면 10초 뒤 쉬는 시간이 저절로 시작돼요.");
            tips.SetToolTip(startBreak, "5분 쉬는 시간을 시작해요.");
            tips.SetToolTip(later, "쉬지 않고 이 알림만 닫아요.");
            shrink.Tick += delegate { shrink.Stop(); if (FocusTimer.State != FocusState.Break) FocusTimer.StartBreak(); ToChip(); };
            endTimer.Tick += delegate { endTimer.Stop(); Close(); };
            FocusTimer.Changed += OnTimer;
            LayoutCard();
            shrink.Start();
        }

        void LayoutCard()
        {
            float z = Theme.Zoom;
            int pad = (int)(16 * z);
            Size ts = TextRenderer.MeasureText(headline, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            int w = Math.Max(ts.Width, startBreak.Width + later.Width + (int)(8 * z)) + pad * 2;
            int h = pad + ts.Height + (int)(10 * z) + startBreak.Height + pad;
            Size = new Size(w, h);
            startBreak.Location = new Point(pad, h - pad - startBreak.Height);
            later.Location = new Point(startBreak.Right + (int)(8 * z), startBreak.Top);
            PlaceBottomRight();
        }

        void PlaceBottomRight()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);
        }

        void ToChip()
        {
            shrink.Stop(); chip = true; startBreak.Visible = false; later.Visible = false;
            tips.SetToolTip(this, "쉬는 시간이에요. 끝나면 저절로 사라져요. 집중 칸에서 '집중 시작'을 누르면 쉬는 시간을 건너뛰어요.");
            RefreshChip();
        }

        void RefreshChip()
        {
            float z = Theme.Zoom;
            headline = ended ? "쉬는 시간 끝" : "쉬는 중 " + FocusTimer.Format(FocusTimer.Left);
            Size ts = TextRenderer.MeasureText("쉬는 중 00:00", small, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding);
            Size = new Size(ts.Width + (int)(28 * z), ts.Height + (int)(16 * z));
            PlaceBottomRight(); Invalidate();
        }

        void ShowEnded() { ended = true; if (!chip) ToChip(); RefreshChip(); endTimer.Start(); }

        void OnTimer()
        {
            if (IsDisposed) return;
            if (!chip || ended) return;
            if (FocusTimer.State == FocusState.Break) RefreshChip();
            else Close();   // 쉬는 시간을 건너뛰면(집중 시작) 칩을 접어요
        }

        internal string Headline { get { return headline; } }
        internal bool IsChip { get { return chip; } }
        internal PhoneUi.PillButton StartBreakButton { get { return startBreak; } }
        internal PhoneUi.PillButton LaterButton { get { return later; } }
        internal void ShrinkNow() { shrink.Stop(); if (FocusTimer.State != FocusState.Break) FocusTimer.StartBreak(); ToChip(); }   // 점검: 10초 기다리지 않고

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Panel);
            float z = Theme.Zoom; int pad = (int)(16 * z);
            if (chip)
                TextRenderer.DrawText(e.Graphics, headline, small, new Rectangle(0, 0, Width, Height), PhoneUi.Look.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            else
                TextRenderer.DrawText(e.Graphics, headline, font, new Point(pad, pad), PhoneUi.Look.Ink, TextFormatFlags.NoPadding);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                FocusTimer.Changed -= OnTimer;
                shrink.Dispose(); endTimer.Dispose(); tips.Dispose();
                if (current == this) current = null;
            }
            base.Dispose(disposing);
        }
    }
}
