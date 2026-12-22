// 척척 도우미 새 모양 모듈 (v1.42.9용 · 2026-12-22)
// 척척이 원래 꾸미지 않던 Windows 기본 모양(네모 체크 · 동그라미 고르기 · 날짜/시각 칸 · 밀대 · 진행 막대)과
// 떠 있는 작은 창의 각진 버튼을 척척 색과 둥근 모양으로 그려요. 값·누르는 동작·글자는 하나도 바꾸지 않아요.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokFix
{
    public static class LookFix
    {
        static readonly ConditionalWeakTable<Control, object> done = new ConditionalWeakTable<Control, object>();
        static Type theme, soft, look, field;
        static bool on;

        public static void Install(Assembly cc)
        {
            try
            {
                if (on || SystemInformation.HighContrast) return;
                theme = cc.GetType("CheokCheok.Theme"); soft = cc.GetType("CheokCheok.Soft"); look = cc.GetType("PhoneUi.Look"); field = cc.GetType("CheokCheok.RoundField");
                if (theme == null || soft == null || look == null) return;
                C("Accent"); C("Ink"); C("Sub"); C("Line"); object probe = Field;   // 하나라도 없으면 다른 판이니 아무것도 안 함
                on = true;
                Application.Idle += delegate { Sweep(); };
            }
            catch { }
        }

        internal static Color C(string name) { return (Color)R.Get(theme, name); }
        internal static Color Field { get { return (Color)R.Get(soft, "Field"); } }
        internal static float Zoom { get { return (float)R.Get(theme, "Zoom"); } }
        internal static Color Behind(Control c)
        {
            try { return (Color)R.Call(look, "ParentBack", c); }
            catch { return c.Parent == null ? C("Back") : c.Parent.BackColor; }
        }
        internal static Color Mix(Color a, Color b, double t)   // t = b 의 몫
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }
        internal static GraphicsPath Round(RectangleF r, float d)
        {
            var p = new GraphicsPath(); d = Math.Min(d, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }

        static void Sweep()
        {
            try
            {
                for (int i = 0; i < Application.OpenForms.Count; i++)
                {
                    Form f = Application.OpenForms[i];
                    if (f.Visible) Watch(f);
                }
            }
            catch { }   // 도는 사이 창 목록이 바뀐 것 — 다음 번에 다시
        }

        // 한 칸에 한 번. 나중에 더해지는 칸도 따라가요
        public static void Watch(Control c)
        {
            object seen;
            if (done.TryGetValue(c, out seen)) return;
            done.Add(c, c);
            try { One(c); } catch (Exception e) { R.Log("새 모양: " + c.GetType().Name + " " + e.Message); }
            c.ControlAdded += delegate(object s, ControlEventArgs e) { Watch(e.Control); };
            var kids = new Control[c.Controls.Count]; c.Controls.CopyTo(kids, 0);
            foreach (Control k in kids) Watch(k);
        }

        static readonly object paintKey = typeof(Control).GetField("EventPaint", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);
        static readonly PropertyInfo events = typeof(Component).GetProperty("Events", BindingFlags.Instance | BindingFlags.NonPublic);
        // 이미 자기 모양을 그리는 칸은 건드리지 않아요
        static bool Painted(Control c) { return ((EventHandlerList)events.GetValue(c, null))[paintKey] != null; }

        static void One(Control c)
        {
            Type t = c.GetType();
            if (t == typeof(CheckBox) || t == typeof(RadioButton)) { if (!Painted(c)) Tick.Attach((ButtonBase)c); }
            else if (t == typeof(DateTimePicker)) new DatePaint((DateTimePicker)c);
            else if (t == typeof(TrackBar)) new TrackPaint((TrackBar)c);
            else if (t == typeof(ProgressBar)) new BarPaint((ProgressBar)c);
            else if (t == typeof(Button)) Floating((Button)c);
            else if (t == field) MakeRoom(c);
            else if (t == typeof(Label) && c.Cursor == Cursors.Hand && c.Parent is Form && c.Parent.GetType().Name == "ScheduleNoticeForm") Pill((Label)c);
            else if (c is FlowLayoutPanel && c.Name == "tabs" && c.Parent is Form && c.Parent.GetType().Name == "SymbolForm") Even(c);
        }

        // 테두리 없는 떠 있는 창은 척척이 버튼을 꾸미지 않아서 각진 채였어요. 색은 그대로, 모양만 척척 버튼으로
        static void Floating(Button b)
        {
            Form f = b.FindForm();
            if (f == null || f.FormBorderStyle != FormBorderStyle.None || !f.TopLevel || f == R.Main) return;
            if (f.GetType().Name == "SettingsForm" || f.GetType().Name == "PickerForm") return;
            if (Painted(b) || b.Image != null || b.BackgroundImage != null || b.BackColor.A < 255) return;
            R.Call(soft, "Set", b, null, "");
        }

        // 매크로 예약 알림의 [지금 시작]·[건너뛰기]는 버튼이 아니라 색칠한 글이라 각져 있었어요
        static void Pill(Label l)
        {
            bool hover = false; l.MouseEnter += delegate { hover = true; l.Invalidate(); }; l.MouseLeave += delegate { hover = false; l.Invalidate(); };
            l.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics; g.Clear(l.Parent.BackColor); g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                using (var p = Round(new RectangleF(0.5f, 0.5f, l.Width - 1, l.Height - 1), 14)) using (var f = new SolidBrush(Mix(l.BackColor, Color.White, hover ? 0.12 : 0))) g.FillPath(f, p);
                TextRenderer.DrawText(g, l.Text, l.Font, l.ClientRectangle, l.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }
        // 특수기호 판 위쪽 묶음 단추: 글마다 달랐던 높이를 가장 큰 것에 맞춰요
        static void Even(Control tabs)
        {
            Action same = delegate { int h = 0; foreach (Control k in tabs.Controls) h = Math.Max(h, k.Height); foreach (Control k in tabs.Controls) if (k.Height != h) k.MinimumSize = new Size(0, h); };
            if (tabs.IsHandleCreated) tabs.BeginInvoke(same); else tabs.HandleCreated += delegate { tabs.BeginInvoke(same); };
        }

        // 숫자 칸이 둥근 판으로 넓어지면서 바로 옆 글('시간' 등)을 덮던 것: 같은 줄의 오른쪽 칸들을 그만큼 밀어요
        static void MakeRoom(Control box)
        {
            Control p = box.Parent;
            if (p == null || p is TableLayoutPanel || p is FlowLayoutPanel || box.Dock != DockStyle.None) return;
            int over = 0;
            foreach (Control k in p.Controls)
                if (k is Label && SameRow(k, box) && k.Left > box.Left + 8 && k.Left < box.Right + 4) over = Math.Max(over, box.Right + 4 - k.Left);
            if (over == 0 || over > 40) return;
            int end = 0;
            foreach (Control k in p.Controls) if (k != box && SameRow(k, box) && k.Left > box.Left + 8) end = Math.Max(end, k.Right);
            if (end + over > p.ClientSize.Width) return;   // 밀 자리가 없으면 그대로
            foreach (Control k in p.Controls) if (k != box && SameRow(k, box) && k.Left > box.Left + 8) k.Left += over;
        }
        static bool SameRow(Control a, Control b) { return a.Visible && a.Top + a.Height / 2 > b.Top && a.Top + a.Height / 2 < b.Bottom; }
    }

    // ───── 네모 체크 · 동그라미 고르기 ─────
    static class Tick
    {
        internal static void Attach(ButtonBase b)
        {
            bool hover = false, down = false;
            b.MouseEnter += delegate { hover = true; b.Invalidate(); };
            b.MouseLeave += delegate { hover = down = false; b.Invalidate(); };
            b.MouseDown += delegate { down = true; b.Invalidate(); };
            b.MouseUp += delegate { down = false; b.Invalidate(); };
            if (b.AutoSize) b.Padding = new Padding(b.Padding.Left, b.Padding.Top, b.Padding.Right + (int)(6 * LookFix.Zoom), b.Padding.Bottom);
            b.Paint += delegate(object s, PaintEventArgs e) { try { Draw(e.Graphics, b, hover, down); } catch { } };
            b.Invalidate();
        }

        static void Draw(Graphics g, ButtonBase b, bool hover, bool down)
        {
            var check = b as CheckBox; var radio = b as RadioButton;
            bool yes = check != null ? check.Checked : radio.Checked, half = check != null && check.CheckState == CheckState.Indeterminate;
            bool button = (check != null ? check.Appearance : radio.Appearance) == Appearance.Button;
            Color back = b.BackColor.A == 255 && !button ? b.BackColor : LookFix.Behind(b);
            Color accent = LookFix.C("Accent"), ink = b.Enabled ? b.ForeColor : LookFix.Mix(LookFix.C("Sub"), back, 0.45), line = LookFix.Mix(LookFix.C("Sub"), back, hover ? 0 : 0.25);
            float z = LookFix.Zoom;
            g.Clear(back);
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | (b.UseMnemonic ? TextFormatFlags.HidePrefix : TextFormatFlags.NoPrefix);
            if (button)
            {
                using (var p = LookFix.Round(new RectangleF(0.5f, 0.5f, b.Width - 1, b.Height - 1), 14 * z))
                using (var f = new SolidBrush(LookFix.Mix(yes ? accent : LookFix.Field, LookFix.C("Ink"), down ? 0.16 : hover ? 0.08 : 0))) g.FillPath(f, p);
                TextRenderer.DrawText(g, b.Text, b.Font, b.ClientRectangle, yes ? Color.White : ink, flags | TextFormatFlags.HorizontalCenter);
                return;
            }
            float d = (float)Math.Round(16 * z), x = b.Padding.Left + 0.5f, y = (float)Math.Round((b.Height - d) / 2f);
            string align = (check != null ? check.CheckAlign : radio.CheckAlign).ToString();
            if (align.StartsWith("Top")) y = 2;
            bool right = align.EndsWith("Right"); if (right) x = b.Width - d - 1.5f;
            var box = new RectangleF(x, y, d, d);
            Color fill = yes || half ? accent : LookFix.Field; if (!b.Enabled) fill = LookFix.Mix(fill, back, 0.55);
            if (down) fill = LookFix.Mix(fill, LookFix.C("Ink"), 0.16); else if (hover) fill = LookFix.Mix(fill, LookFix.C("Ink"), 0.08);
            using (var p = new GraphicsPath())
            using (var f = new SolidBrush(fill))
            {
                if (radio != null) p.AddEllipse(box); else p.AddPath(LookFix.Round(box, 9 * z), false);
                g.FillPath(f, p);
                if (!yes && !half) using (var pen = new Pen(line, 1.3f)) g.DrawPath(pen, p);
            }
            if (yes || half)
            {
                Color white = b.Enabled ? Color.White : LookFix.Mix(Color.White, back, 0.45);
                if (radio != null) { float k = d * 0.38f; using (var f = new SolidBrush(white)) g.FillEllipse(f, x + (d - k) / 2, y + (d - k) / 2, k, k); }
                else using (var pen = new Pen(white, 2f * z) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    if (half) g.DrawLine(pen, x + d * 0.28f, y + d / 2, x + d * 0.72f, y + d / 2);
                    else g.DrawLines(pen, new[] { new PointF(x + d * 0.26f, y + d * 0.52f), new PointF(x + d * 0.43f, y + d * 0.69f), new PointF(x + d * 0.75f, y + d * 0.33f) });
                }
            }
            int tx = right ? 0 : (int)(x + d + 5 * z);
            var text = new Rectangle(tx, 0, (right ? (int)x - 4 : b.Width) - tx, b.Height);
            if (b.Height > b.Font.Height * 1.8) flags |= TextFormatFlags.WordBreak;
            TextRenderer.DrawText(g, b.Text, b.Font, text, ink, flags | TextFormatFlags.Left | TextFormatFlags.NoPadding);
            if (b.Focused && b.GetType().GetProperty("ShowFocusCues", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(b, null).Equals(true))
                using (var p = LookFix.Round(RectangleF.Inflate(box, 2.2f, 2.2f), 12 * z)) using (var pen = new Pen(LookFix.C("AccentText"), 1.4f)) g.DrawPath(pen, p);
        }
    }

    // ───── Windows가 직접 그리는 칸: 그리는 순간(WM_PAINT)만 넘겨받아요 ─────
    abstract class Overpaint : NativeWindow
    {
        [StructLayout(LayoutKind.Sequential)] protected struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct PAINT { public IntPtr Dc; public bool Erase; public RECT Area; public bool A, B; public int R0, R1, R2, R3, R4, R5, R6, R7; }
        [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr h, out PAINT p);
        [DllImport("user32.dll")] static extern bool EndPaint(IntPtr h, ref PAINT p);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool InvalidateRect(IntPtr h, IntPtr r, bool erase);
        [DllImport("user32.dll", EntryPoint = "SendMessageW")] protected static extern IntPtr Send(IntPtr h, int m, IntPtr w, ref RECT r);
        protected Control Owner; bool failed;

        protected void Follow(Control c)
        {
            Owner = c;
            c.HandleCreated += delegate { AssignHandle(c.Handle); };
            c.HandleDestroyed += delegate { ReleaseHandle(); };
            c.EnabledChanged += delegate { Refresh(); }; c.GotFocus += delegate { Refresh(); }; c.LostFocus += delegate { Refresh(); };
            if (c.IsHandleCreated) { AssignHandle(c.Handle); Refresh(); }
        }
        protected void Refresh() { if (Handle != IntPtr.Zero) InvalidateRect(Handle, IntPtr.Zero, false); }
        protected abstract void Draw(Graphics g, Size s);
        protected virtual bool Redraws(int msg) { return false; }   // 이 소식 뒤에는 Windows가 직접 그렸을 수 있어 다시 그려요

        protected override void WndProc(ref Message m)
        {
            if (failed) { base.WndProc(ref m); return; }
            if (m.Msg == 0x14) { m.Result = (IntPtr)1; return; }
            if (m.Msg == 0xF)
            {
                PAINT p; IntPtr dc = BeginPaint(Handle, out p);
                try { Paint(dc); }
                catch { failed = true; }
                finally { EndPaint(Handle, ref p); }
                if (failed) InvalidateRect(Handle, IntPtr.Zero, true);   // 못 그리면 원래 모양으로
                return;
            }
            if (m.Msg == 0x318 || m.Msg == 0x317) { if (m.WParam != IntPtr.Zero && Printing == 0) { try { Paint(m.WParam); return; } catch { } } }
            base.WndProc(ref m);
            if (Redraws(m.Msg)) Refresh();
        }
        protected int Printing;
        void Paint(IntPtr dc)
        {
            RECT r; GetClientRect(Handle, out r);
            if (r.R < 1 || r.B < 1) return;
            using (var b = new Bitmap(r.R, r.B, PixelFormat.Format32bppRgb))
            {
                using (Graphics g = Graphics.FromImage(b)) { g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; Draw(g, b.Size); }
                using (Graphics to = Graphics.FromHdc(dc)) to.DrawImageUnscaled(b, 0, 0);
            }
        }
        // 원래 모양을 그림으로 받아 와요(글자 자리·고른 칸 표시를 그대로 쓰려고)
        protected Bitmap Native(Size s)
        {
            var b = new Bitmap(s.Width, s.Height, PixelFormat.Format32bppRgb);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.Clear(Color.White); IntPtr dc = g.GetHdc(); Printing++;
                try { var m = Message.Create(Handle, 0x318, dc, (IntPtr)4); base.WndProc(ref m); }
                finally { Printing--; g.ReleaseHdc(dc); }
            }
            return b;
        }
        protected static void Arrow(Graphics g, Color c, float x, float y, float w, bool up)
        {
            using (var pen = new Pen(c, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                g.DrawLines(pen, new[] { new PointF(x - w, y + (up ? w / 2 : -w / 2)), new PointF(x, y - (up ? w / 2 : -w / 2)), new PointF(x + w, y + (up ? w / 2 : -w / 2)) });
        }
    }

    sealed class DatePaint : Overpaint
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string name);
        readonly DateTimePicker date; Spin spin;
        internal DatePaint(DateTimePicker d)
        {
            date = d; Follow(d);
            d.ValueChanged += delegate { Refresh(); };
            d.HandleCreated += delegate { Arrows(); }; if (d.IsHandleCreated) Arrows();
        }
        void Arrows()
        {
            if (spin != null) { spin.ReleaseHandle(); spin = null; }
            IntPtr h = date.ShowUpDown ? FindWindowEx(date.Handle, IntPtr.Zero, "msctls_updown32", null) : IntPtr.Zero;
            if (h != IntPtr.Zero) spin = new Spin(h);
        }
        protected override bool Redraws(int m) { return m >= 0x100 && m <= 0x109 || m == 0x201 || m == 0x202 || m == 0x20A || m == 0x1005 || m == 0x2111; }

        protected override void Draw(Graphics g, Size s)
        {
            Color back = LookFix.Behind(date), fill = LookFix.Field, ink = date.Enabled ? LookFix.C("Ink") : LookFix.Mix(LookFix.C("Sub"), fill, 0.4), accent = LookFix.C("Accent");
            g.Clear(back);
            using (var p = LookFix.Round(new RectangleF(0.5f, 0.5f, s.Width - 1, s.Height - 1), 14))
            {
                using (var f = new SolidBrush(fill)) g.FillPath(f, p);
                int side = SystemInformation.VerticalScrollBarWidth + (date.ShowUpDown ? 3 : 18);
                var text = new Rectangle(3, 3, Math.Max(1, s.Width - side - 9), Math.Max(1, s.Height - 6));
                using (Bitmap n = Native(s)) { Tint(n, text, fill, ink, accent); g.DrawImage(n, new Rectangle(text.X + 4, text.Y, text.Width, text.Height), text, GraphicsUnit.Pixel); }
                using (var pen = new Pen(date.Focused ? LookFix.C("AccentText") : LookFix.C("Line"), date.Focused ? 1.4f : 1f)) g.DrawPath(pen, p);
            }
            if (!date.ShowUpDown)
            {
                float x = s.Width - 23, y = s.Height / 2f - 6;
                using (var pen = new Pen(date.Enabled ? LookFix.C("AccentText") : ink, 1.4f))
                {
                    using (var p = LookFix.Round(new RectangleF(x, y, 13, 12), 5)) g.DrawPath(pen, p);
                    g.DrawLine(pen, x, y + 4, x + 13, y + 4); g.DrawLine(pen, x + 4, y - 2, x + 4, y + 1); g.DrawLine(pen, x + 9, y - 2, x + 9, y + 1);
                }
            }
        }
        // 흰 바탕·검은 글자를 척척 색으로. 고른 칸(파란 띠)은 대표 색으로
        static void Tint(Bitmap b, Rectangle area, Color fill, Color ink, Color accent)
        {
            BitmapData d = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);
            try
            {
                var px = new int[b.Width * b.Height]; Marshal.Copy(d.Scan0, px, 0, px.Length);
                int hl = SystemColors.Highlight.ToArgb() & 0xFFFFFF, x0 = int.MaxValue, y0 = int.MaxValue, x1 = -1, y1 = -1;
                for (int y = area.Top; y < area.Bottom; y++) for (int x = area.Left; x < area.Right; x++)
                    if ((px[y * b.Width + x] & 0xFFFFFF) == hl) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
                for (int y = area.Top; y < area.Bottom; y++) for (int x = area.Left; x < area.Right; x++)
                {
                    int i = y * b.Width + x; Color c = Color.FromArgb(px[i]);
                    if (x >= x0 && x <= x1 && y >= y0 && y <= y1) c = LookFix.Mix(accent, Color.White, Math.Max(0, Math.Min(1, (c.R - (hl >> 16 & 255)) / Math.Max(1.0, 255 - (hl >> 16 & 255)))));
                    else c = LookFix.Mix(ink, fill, (c.R * 0.3 + c.G * 0.59 + c.B * 0.11) / 255);
                    px[i] = c.ToArgb();
                }
                Marshal.Copy(px, 0, d.Scan0, px.Length);
            }
            finally { b.UnlockBits(d); }
        }

        sealed class Spin : Overpaint
        {
            internal Spin(IntPtr h) { AssignHandle(h); Refresh(); }
            protected override bool Redraws(int m) { return m >= 0x200 && m <= 0x203 || m == 0x2A3; }
            protected override void Draw(Graphics g, Size s)
            {
                g.Clear(LookFix.Field); Color c = LookFix.C("AccentText");
                Arrow(g, c, s.Width / 2f, s.Height * 0.3f, 3.2f, true); Arrow(g, c, s.Width / 2f, s.Height * 0.7f, 3.2f, false);
            }
        }
    }

    sealed class TrackPaint : Overpaint
    {
        readonly TrackBar bar;
        internal TrackPaint(TrackBar t) { bar = t; Follow(t); t.ValueChanged += delegate { Refresh(); }; }
        protected override bool Redraws(int m) { return m >= 0x200 && m <= 0x20A || m >= 0x100 && m <= 0x101 || m == 0x405 || m == 0x2A3; }
        protected override void Draw(Graphics g, Size s)
        {
            var line = new RECT(); var knob = new RECT(); Send(Handle, 0x41A, IntPtr.Zero, ref line); Send(Handle, 0x419, IntPtr.Zero, ref knob);
            Color back = LookFix.Behind(bar), accent = LookFix.C("Accent"), rail = LookFix.C("Line"); if (!bar.Enabled) accent = LookFix.Mix(accent, back, 0.6);
            g.Clear(back);
            float x = (knob.L + knob.R) / 2f, y = (knob.T + knob.B) / 2f, d = 16;
            if (bar.Orientation == Orientation.Vertical) { using (var pen = new Pen(rail, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, x, 8, x, s.Height - 8); }
            else
            {
                using (var pen = new Pen(rail, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, line.L + 3, y, line.R - 3, y);
                using (var pen = new Pen(accent, 5) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(pen, line.L + 3, y, Math.Max(line.L + 3, x), y);
            }
            using (var f = new SolidBrush(accent)) g.FillEllipse(f, x - d / 2, y - d / 2, d, d);
            using (var f = new SolidBrush(Color.White)) g.FillEllipse(f, x - 3, y - 3, 6, 6);
            if (bar.Focused) using (var pen = new Pen(LookFix.C("AccentText"), 1.4f)) g.DrawEllipse(pen, x - d / 2 - 2, y - d / 2 - 2, d + 4, d + 4);
        }
    }

    sealed class BarPaint : Overpaint
    {
        readonly ProgressBar bar;
        internal BarPaint(ProgressBar p) { bar = p; Follow(p); }
        protected override bool Redraws(int m) { return m >= 0x401 && m <= 0x410; }
        protected override void Draw(Graphics g, Size s)
        {
            g.Clear(LookFix.Behind(bar));
            var r = new RectangleF(0.5f, 0.5f, s.Width - 1, s.Height - 1);
            using (var p = LookFix.Round(r, s.Height)) using (var f = new SolidBrush(LookFix.C("Line"))) g.FillPath(f, p);
            float part; float left = 0;
            if (bar.Style == ProgressBarStyle.Marquee) { part = 0.3f; left = (Environment.TickCount % 1600) / 1600f * 0.7f; }
            else part = (bar.Value - bar.Minimum) / (float)Math.Max(1, bar.Maximum - bar.Minimum);
            if (part <= 0) return;
            using (var p = LookFix.Round(new RectangleF(0.5f + left * r.Width, 0.5f, Math.Max(r.Height, part * r.Width), r.Height), s.Height)) using (var f = new SolidBrush(LookFix.C("Accent"))) g.FillPath(f, p);
        }
    }
}
