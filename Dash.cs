// 척항 대시보드 전면 개편(후보판 20261219_dash) · 바탕이 되는 부품들
// 색은 지금 스킨(Theme·PhoneUi.Look)에서 읽어요. 기본은 옵시디언 에메랄드 다크(#0d1117 · #161b22 · #10b981).
// 효과 5종(젤리 스위치 · 카드 들림 · 버튼 물결 · 메뉴 막대 · 키캡 눌림)은 모두 한 번 움직이고 멈춰요.
// 설정 › 움직임 고르기에서 '모든 움직임'이나 '대시보드 효과 5종'을 끄면 전부 바로 끝 모양으로 보여요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CheokCheok
{
    // ───── 색(스킨을 따라가요) ─────
    internal static class DashPal
    {
        internal static bool Dark { get { return Theme.Dark; } }
        internal static bool Emerald { get { return Store.Get("화면.색", Theme.DefaultColor) == "에메랄드"; } }
        internal static Color Bg { get { return Theme.Back; } }
        internal static Color Card { get { return PhoneUi.Look.Card; } }
        internal static Color Card2 { get { return PhoneUi.Look.Card2; } }
        internal static Color Line { get { return Theme.Line; } }
        internal static Color Ink { get { return Theme.Ink; } }
        internal static Color Sub { get { return Theme.Sub; } }
        // 채움·테두리·켜짐 트랙·막대에 쓰는 강조색(에메랄드 다크는 #10b981 그대로)
        internal static Color Accent
        {
            get
            {
                if (Emerald) return Dark ? Color.FromArgb(16, 185, 129) : Color.FromArgb(4, 120, 87);
                return Dark ? Theme.AccentText : Theme.Accent;
            }
        }
        // 강조색 위에 얹는 글자색(검정·흰색 중 더 잘 보이는 쪽)
        internal static Color OnAccent
        {
            get
            {
                Color a = Accent, dark = Color.FromArgb(13, 17, 23);
                return Theme.Ratio(Color.White, a) >= Theme.Ratio(dark, a) ? Color.White : dark;
            }
        }
        internal static Color AccentSoft { get { return PhoneUi.Look.Mix(Accent, Card, Dark ? 0.84 : 0.90); } }
        // 강조색을 '글자'로 쓸 때(바탕 위에서 4.5:1 이상)
        internal static Color AccentInk { get { return Theme.Readable(Accent, 4.6, Bg, Card, AccentSoft, Card2); } }
        internal static Color OffTrack { get { return Dark ? Color.FromArgb(62, 70, 80) : Color.FromArgb(160, 169, 180); } }
        internal static float Z { get { return Theme.Zoom; } }
        internal static int S(float v) { return (int)Math.Round(v * Theme.Zoom); }
    }

    // ───── 한 번 움직이고 멈추는 일꾼(반복·깜빡임 없음) ─────
    internal static class DashAnim
    {
        sealed class Job { public Control Owner; public string Key; public long Start; public int Ms; public Action<float> Step; public Action Done; }
        static readonly List<Job> jobs = new List<Job>();
        static System.Windows.Forms.Timer clock;
        internal static bool Enabled { get { return Motion.On("dash") && !Anim.IsBusy; } }
        internal static int Active { get { return jobs.Count; } }
        internal static float OutCubic(float t) { float u = 1f - Math.Max(0f, Math.Min(1f, t)); return 1f - u * u * u; }
        // 살짝 지나쳤다가 돌아오는 탄성(젤리)
        internal static float OutBack(float t, float s)
        {
            t = Math.Max(0f, Math.Min(1f, t)) - 1f;
            return 1f + (s + 1f) * t * t * t + s * t * t;
        }

        internal static void Run(Control owner, string key, int ms, Action<float> step, Action done)
        {
            jobs.RemoveAll(delegate(Job j) { return j.Owner == owner && j.Key == key; });
            if (owner == null || owner.IsDisposed) return;
            if (!Enabled || !Anim.IsOnScreen(owner))
            {
                try { step(1f); } catch { }
                if (done != null) try { done(); } catch { }
                return;
            }
            jobs.Add(new Job { Owner = owner, Key = key, Start = System.Diagnostics.Stopwatch.GetTimestamp(), Ms = Math.Max(60, ms), Step = step, Done = done });
            try { step(0f); } catch { }
            if (clock != null) return;
            clock = new System.Windows.Forms.Timer { Interval = 16 };
            clock.Tick += delegate { Tick(); };
            clock.Start();
        }

        static void Tick()
        {
            long now = System.Diagnostics.Stopwatch.GetTimestamp();
            foreach (Job j in jobs.ToArray())
            {
                if (!jobs.Contains(j)) continue;
                if (j.Owner.IsDisposed) { jobs.Remove(j); continue; }
                float t = (float)((now - j.Start) * 1000.0 / System.Diagnostics.Stopwatch.Frequency / j.Ms);
                if (t < 1f && Enabled && Anim.IsOnScreen(j.Owner)) { try { j.Step(t); continue; } catch { } }
                jobs.Remove(j);
                try { j.Step(1f); } catch { }
                if (j.Done != null) try { j.Done(); } catch { }
            }
            if (jobs.Count == 0 && clock != null) { clock.Stop(); clock.Dispose(); clock = null; }
        }
    }

    // ───── ① 젤리 탄성 스위치 ─────
    internal sealed class DashSwitch : Control
    {
        bool on;
        internal float Pos;          // 손잡이 위치(0 끔 · 1 켬 · 움직이는 동안 1을 살짝 넘어요)
        internal float Stretch;      // 늘어남(0~1)
        int dir = 1;
        internal event EventHandler CheckedChanged;

        internal DashSwitch()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true; Cursor = Cursors.Hand;
            Size = new Size(DashPal.S(46), DashPal.S(26));
            AccessibleRole = AccessibleRole.CheckButton;
        }

        public bool Checked
        {
            get { return on; }
            set
            {
                if (on == value) return;
                on = value;
                Move();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }
        // 이벤트·움직임 없이 모양만 맞춰요(화면을 새로 그릴 때)
        internal void Set(bool value) { on = value; Pos = value ? 1f : 0f; Stretch = 0f; Invalidate(); }

        void Move()
        {
            float from = Pos, to = on ? 1f : 0f;
            dir = to >= from ? 1 : -1;
            DashAnim.Run(this, "jelly", 360, delegate(float t)
            {
                Pos = from + (to - from) * DashAnim.OutBack(t, 2.2f);
                Stretch = t >= 1f ? 0f : (float)Math.Sin(Math.PI * t);
                Invalidate();
            }, delegate { Pos = to; Stretch = 0f; Invalidate(); });
        }

        protected override void OnClick(EventArgs e) { if (Enabled) Checked = !Checked; base.OnClick(e); }
        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Space || base.IsInputKey(keyData); }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space && Enabled) { Checked = !Checked; e.Handled = true; } base.OnKeyDown(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            bool high = SystemInformation.HighContrast;
            g.Clear(high ? SystemColors.Control : PhoneUi.Look.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = Width, h = Height;
            float p = Math.Max(0f, Math.Min(1f, Pos));
            Color track = high ? (on ? SystemColors.Highlight : SystemColors.ControlDark) : PhoneUi.Look.Mix(DashPal.OffTrack, DashPal.Accent, p);
            if (!Enabled) track = PhoneUi.Look.Mix(track, DashPal.Bg, 0.5);
            PhoneUi.Look.FillRound(g, track, new RectangleF(0, 0, w, h), h / 2f);
            float d = h - 6, kw = d + d * 0.5f * Stretch, kh = d * (1f - 0.14f * Stretch);
            float x0 = 3, x1 = w - 3 - d;
            float kx = x0 + (x1 - x0) * Pos;
            if (dir < 0) kx = kx + d - kw;   // 왼쪽으로 갈 땐 왼쪽 끝이 앞서요
            kx = Math.Max(2f, Math.Min(w - 2f - kw, kx));
            using (SolidBrush b = new SolidBrush(high ? SystemColors.HighlightText : Enabled ? Color.White : DashPal.Sub))
                g.FillEllipse(b, kx, (h - kh) / 2f, kw, kh);
            if (Focused && ShowFocusCues) PhoneUi.Look.DrawRound(g, high ? SystemColors.WindowText : DashPal.AccentInk, 2f, new RectangleF(-1, -1, w + 1, h + 1), h / 2f + 1);
        }
    }

    // ───── ③ 메인 버튼: 호버 에메랄드 물결 채우기 + 클릭 탄성 ─────
    internal sealed class DashButton : Control
    {
        internal bool Primary;
        internal string Glyph;       // Segoe MDL2 글자 하나(없으면 글자만)
        bool hover, down;
        internal float Wave;         // 물결이 퍼진 정도(0~1)
        internal float WaveAlpha;    // 물결 진하기(0~1)
        internal float Scale = 1f;   // 누르면 살짝 작아졌다 돌아와요
        Point origin;
        internal float HoverLift, HoverLine, HoverIcon;

        internal DashButton(string text, bool primary)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true; Cursor = Cursors.Hand; Text = text; Primary = primary;
            Font = Theme.Bold(10f); Height = DashPal.S(36);
            AccessibleRole = AccessibleRole.PushButton;
            FitWidth(0);
        }
        internal void FitWidth(int min)
        {
            int w = TextRenderer.MeasureText(Text, Font).Width + DashPal.S(36) + (Glyph != null ? DashPal.S(24) : 0);
            Width = Math.Max(min, w);
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            hover = true;
            origin = PointToClient(Cursor.Position);
            WaveAlpha = 1f;
            float lift = HoverLift, line = HoverLine;
            DashAnim.Run(this, "wave", 260, delegate(float t)
            {
                Wave = DashAnim.OutCubic(t);
                HoverLift = lift + (1f - lift) * Wave;
                HoverLine = line + (1f - line) * Wave;
                HoverIcon = (float)Math.Sin(t * Math.PI);
                Invalidate();
            }, null);
            base.OnMouseEnter(e);
        }
        protected override void OnMouseLeave(EventArgs e)
        {
            hover = false;
            if (down) { down = false; Scale = 1f; }
            float from = WaveAlpha, lift = HoverLift, line = HoverLine, icon = HoverIcon;
            DashAnim.Run(this, "wave", 150, delegate(float t)
            {
                float left = 1f - t;
                WaveAlpha = from * left;
                HoverLift = lift * left;
                HoverLine = line * left;
                HoverIcon = icon * left;
                Invalidate();
            }, delegate { Wave = 0f; });
            base.OnMouseLeave(e);
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { down = true; Scale = 0.95f; Invalidate(); }
            base.OnMouseDown(e);
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (down) { down = false; Bounce(); }
            base.OnMouseUp(e);
        }
        void Bounce()
        {
            DashAnim.Run(this, "bounce", 300, delegate(float t) { Scale = 0.95f + 0.05f * DashAnim.OutBack(t, 3.2f); Invalidate(); }, delegate { Scale = 1f; Invalidate(); });
        }
        protected override bool IsInputKey(Keys keyData) { return keyData == Keys.Enter || keyData == Keys.Space || base.IsInputKey(keyData); }
        protected override void OnKeyUp(KeyEventArgs e)
        {
            if ((e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) && Enabled) { Bounce(); OnClick(EventArgs.Empty); e.Handled = true; }
            base.OnKeyUp(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        internal Color RestFill { get { return Primary ? DashPal.Accent : DashPal.Card; } }
        internal Color InkColor { get { return !Enabled ? DashPal.Sub : Primary ? DashPal.OnAccent : DashPal.Ink; } }
        internal Color WaveFill { get { return Primary ? Theme.Hovered(DashPal.Accent, DashPal.OnAccent) : DashPal.AccentSoft; } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PhoneUi.Look.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float inset = (1f - Scale) * Math.Min(Width, Height) * 0.5f;
            bool moving = Enabled && DashAnim.Enabled;
            float lift = moving ? DashPal.S(2) * HoverLift : 0f;
            float room = DashPal.S(2);
            RectangleF r = new RectangleF(0.5f + inset, 0.5f + inset + room - lift, Width - 1f - inset * 2, Height - 1f - inset * 2 - room);
            if (lift > 0.1f)
                PhoneUi.Look.FillRound(g, Color.FromArgb(45, Color.Black), new RectangleF(r.X, r.Y + lift, r.Width, r.Height), DashPal.S(9));
            float radius = DashPal.S(9);
            using (GraphicsPath path = PhoneUi.Look.Round(r, radius))
            {
                Color fill = Enabled ? RestFill : PhoneUi.Look.Mix(RestFill, DashPal.Card2, 0.78);
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, path);
                if (moving && WaveAlpha > 0.01f && Wave > 0f)
                {
                    GraphicsState st = g.Save();
                    g.SetClip(path, CombineMode.Intersect);
                    float far = (float)Math.Sqrt(Math.Pow(Math.Max(origin.X, Width - origin.X), 2) + Math.Pow(Math.Max(origin.Y, Height - origin.Y), 2));
                    float rad = far * Wave + 1f;
                    Color wc = WaveFill;
                    using (SolidBrush b = new SolidBrush(Color.FromArgb((int)(255 * Math.Min(1f, WaveAlpha)), wc)))
                        g.FillEllipse(b, origin.X - rad, origin.Y - rad, rad * 2, rad * 2);
                    g.Restore(st);
                }
                Color edge = !Enabled ? DashPal.Line : Primary ? PhoneUi.Look.Mix(DashPal.Accent, DashPal.Bg, 0.15) : (hover ? DashPal.Accent : DashPal.Line);
                using (Pen pen = new Pen(edge, 1f)) g.DrawPath(pen, path);
                if (moving && HoverLine > 0.01f)
                {
                    float length = (r.Width - 2 * radius) * HoverLine;
                    using (Pen underline = new Pen(InkColor, DashPal.S(1)))
                        g.DrawLine(underline, r.Left + radius, r.Bottom - DashPal.S(2), r.Left + radius + length, r.Bottom - DashPal.S(2));
                }
            }
            Rectangle box = Rectangle.Round(r);
            Color ink = InkColor;
            if (Glyph != null)
            {
                Size ts = TextRenderer.MeasureText(Text, Font);
                int gw = DashPal.S(20), total = gw + ts.Width;
                int gx = box.X + (box.Width - total) / 2;
                DashIcons.Draw(g, Glyph, ink, new Rectangle(gx, box.Y - (moving ? (int)Math.Round(DashPal.S(2) * HoverIcon) : 0), gw, box.Height), DashPal.S(15));
                TextRenderer.DrawText(g, Text, Font, new Rectangle(gx + gw, box.Y, ts.Width + 4, box.Height), ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
            else
                TextRenderer.DrawText(g, Text, Font, box, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
                PhoneUi.Look.DrawRound(g, SystemInformation.HighContrast ? SystemColors.WindowText : DashPal.AccentInk, 2f, new RectangleF(1, 1, Width - 2, Height - 2), radius);
        }
    }

    // ───── 단축키 키캡(고정 배지 · 불필요한 눌림 애니메이션 없음) ─────
    internal sealed class KeyCap : Control
    {
        internal float Press;        // 항상 0(고정 표시)
        internal readonly string KeyText;
        internal KeyCap(string text)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            KeyText = text; Text = text; Font = Theme.Bold(9f); Cursor = Cursors.Default;
            Size sz = TextRenderer.MeasureText(text, Font);
            Size = new Size(Math.Max(DashPal.S(24), sz.Width + DashPal.S(14)), DashPal.S(24));
            AccessibleRole = AccessibleRole.StaticText; AccessibleName = text + " 키";
        }
        // 키캡 눌림 애니메이션 제거 — 단축키는 깔끔한 고정 키 모양으로 표시
        internal void PressOnce() { Press = 0f; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PhoneUi.Look.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int depth = DashPal.S(2);
            Color side = PhoneUi.Look.Mix(DashPal.Line, DashPal.Ink, DashPal.Dark ? 0.12 : 0.18);
            PhoneUi.Look.FillRound(g, side, new RectangleF(0, depth, Width, Height - depth), 5f);
            RectangleF fr = new RectangleF(0, 0, Width, Height - depth);
            PhoneUi.Look.FillRound(g, DashPal.Card2, fr, 5f);
            PhoneUi.Look.DrawRound(g, DashPal.Line, 1f, new RectangleF(0.5f, 0.5f, Width - 1f, Height - depth - 1f), 5f);
            TextRenderer.DrawText(g, KeyText, Font, Rectangle.Round(fr), DashPal.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    // ───── ② 홈 카드: 마우스를 올리면 1~2px 들리고 테두리가 에메랄드로 ─────
    internal class DashCard : Panel
    {
        internal int BaseTop;
        internal float Lift;         // 0~1
        int liftPx;                  // 지금 위로 올려 둔 점 수(스크롤로 자리가 바뀌어도 이만큼만 더하고 빼요)
        internal bool Selected;      // 눌러서 고른 카드(테두리 계속 강조)
        internal int Radius = 12;
        bool inside;

        internal DashCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = DashPal.Card; DoubleBuffered = true;
        }
        // 자리를 정해요(들린 만큼 위로 올려서 놓아요)
        internal void PlaceAt(int x, int y, int w, int h)
        {
            BaseTop = y;
            liftPx = (int)Math.Round(Lift * DashPal.S(2));
            SetBounds(x, y - liftPx, w, h);
        }
        // 들림 정도가 바뀐 만큼만 지금 자리에서 위·아래로 옮겨요(스크롤로 움직인 카드가 처음 자리로 튀지 않게)
        void ApplyLift()
        {
            int px = (int)Math.Round(Lift * DashPal.S(2));
            if (px != liftPx) { Top -= px - liftPx; liftPx = px; }
        }
        // 자식까지 마우스 들어옴·나감을 한곳으로 모아요(자식 사이를 지날 때 깜빡이지 않게 마지막에 한 번만 따져요)
        internal void WatchHover()
        {
            Hook(this);
        }
        void Hook(Control c)
        {
            c.MouseEnter += HoverEdge; c.MouseLeave += HoverEdge;
            foreach (Control k in c.Controls) Hook(k);
        }
        void HoverEdge(object s, EventArgs e)
        {
            if (!IsHandleCreated) return;
            try { BeginInvoke((Action)CheckHover); } catch (InvalidOperationException) { }
        }
        internal void CheckHover()
        {
            if (IsDisposed || !Visible) return;
            SetHover(ClientRectangle.Contains(PointToClient(Cursor.Position)));
        }
        // 마우스가 올라왔는지(시험에서는 마우스를 건드리지 않고 이걸 직접 불러요)
        internal void SetHover(bool now)
        {
            if (IsDisposed || now == inside) return;
            inside = now;
            float from = Lift, to = now ? 1f : 0f;
            DashAnim.Run(this, "lift", now ? 150 : 120, delegate(float t)
            {
                Lift = from + (to - from) * DashAnim.OutCubic(t);
                ApplyLift();
                Invalidate();
            }, delegate { Lift = to; ApplyLift(); Invalidate(); });
        }
        internal bool Hot { get { return inside; } }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent == null ? DashPal.Bg : PhoneUi.Look.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            PhoneUi.Look.FillRound(g, BackColor, r, DashPal.S(Radius));
            float k = Selected ? 1f : Lift;
            Color edge = PhoneUi.Look.Mix(DashPal.Line, DashPal.Accent, k);
            PhoneUi.Look.DrawRound(g, edge, 1f + 0.5f * k, r, DashPal.S(Radius));
        }
    }

    // ───── ④ 왼쪽 메뉴: 선택한 항목 옆 세로 막대가 미끄러져 옮겨 가요 ─────
    internal sealed class DashMenu : Control
    {
        internal sealed class Entry { public string Text, Glyph, Tip; public bool Gap; }
        internal readonly List<Entry> Items = new List<Entry>();
        int selected = -1, hot = -1;
        internal float BarY = -1f;       // 막대 가운데 높이(움직이는 값)
        internal event Action<int> ItemClicked;
        internal Func<Rectangle, Graphics, bool> PaintFooter;

        internal DashMenu()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true; Font = Theme.Font(10.5f); Width = DashPal.S(200);
            AccessibleRole = AccessibleRole.List; AccessibleName = "왼쪽 메뉴";
        }
        internal int ItemH { get { return DashPal.S(38); } }
        internal int Pad { get { return DashPal.S(10); } }
        internal Rectangle RectOf(int i)
        {
            int y = Pad;
            for (int j = 0; j <= i && j < Items.Count; j++)
            {
                if (j > 0 && Items[j].Gap) y += DashPal.S(14);
                if (j == i) break;
                y += ItemH + DashPal.S(2);
            }
            return new Rectangle(DashPal.S(10), y, Width - DashPal.S(20), ItemH);
        }
        float CenterY(int i) { Rectangle r = RectOf(i); return r.Y + r.Height / 2f; }

        internal int Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                int old = selected; selected = value;
                if (value < 0) { BarY = -1f; Invalidate(); return; }
                float to = CenterY(value);
                if (old < 0 || BarY < 0) { BarY = to; Invalidate(); return; }
                float from = BarY;
                DashAnim.Run(this, "bar", 260, delegate(float t) { BarY = from + (to - from) * DashAnim.OutCubic(t); Invalidate(); }, delegate { BarY = to; Invalidate(); });
            }
        }
        // 막대 자리를 다시 맞춰요(창 크기·글자 크기가 바뀐 뒤)
        internal void Relayout() { if (selected >= 0) BarY = CenterY(selected); Invalidate(); }

        int HitTest(Point p) { for (int i = 0; i < Items.Count; i++) if (RectOf(i).Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int h = HitTest(e.Location);
            if (h >= 0 && e.Button == MouseButtons.Left && ItemClicked != null) ItemClicked(h);
            base.OnMouseDown(e);
        }
        protected override bool IsInputKey(Keys k) { return k == Keys.Up || k == Keys.Down || k == Keys.Home || k == Keys.End || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            int n = Items.Count, cur = selected < 0 ? 0 : selected, to = cur;
            if (e.KeyCode == Keys.Down) to = Math.Min(n - 1, cur + 1);
            else if (e.KeyCode == Keys.Up) to = Math.Max(0, cur - 1);
            else if (e.KeyCode == Keys.Home) to = 0;
            else if (e.KeyCode == Keys.End) to = n - 1;
            else { base.OnKeyDown(e); return; }
            e.Handled = true;
            if (to != selected && ItemClicked != null) ItemClicked(to);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(DashPal.Bg);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen line = new Pen(DashPal.Line)) g.DrawLine(line, Width - 1, 0, Width - 1, Height);
            for (int i = 0; i < Items.Count; i++)
            {
                Rectangle r = RectOf(i);
                if (Items[i].Gap)
                    using (Pen line = new Pen(DashPal.Line)) g.DrawLine(line, r.X + 4, r.Y - DashPal.S(9), r.Right - 4, r.Y - DashPal.S(9));
                bool sel = i == selected;
                if (sel) PhoneUi.Look.FillRound(g, DashPal.AccentSoft, r, DashPal.S(9));
                else if (i == hot) PhoneUi.Look.FillRound(g, DashPal.Card, r, DashPal.S(9));
                Color ink = sel ? DashPal.AccentInk : DashPal.Ink;
                DashIcons.Draw(g, Items[i].Glyph, sel ? DashPal.AccentInk : DashPal.Sub, new Rectangle(r.X + DashPal.S(10), r.Y, DashPal.S(24), r.Height), DashPal.S(17));
                using (Font f = sel ? Theme.Bold(10.5f) : Theme.Font(10.5f))
                    TextRenderer.DrawText(g, Items[i].Text, f, new Rectangle(r.X + DashPal.S(42), r.Y, r.Width - DashPal.S(46), r.Height), ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                if (Focused && ShowFocusCues && (sel || (selected < 0 && i == 0)))
                    PhoneUi.Look.DrawRound(g, DashPal.AccentInk, 1.5f, new RectangleF(r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2), DashPal.S(9));
            }
            if (BarY >= 0f && selected >= 0)
            {
                float bh = DashPal.S(22), bw = DashPal.S(4);
                PhoneUi.Look.FillRound(g, DashPal.Accent, new RectangleF(0, BarY - bh / 2f, bw, bh), bw / 2f);
            }
            if (PaintFooter != null) PaintFooter(new Rectangle(0, 0, Width, Height), g);
        }
    }
}
