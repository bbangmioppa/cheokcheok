using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class WidgetOptions
    {
        internal const string Enabled = "위젯.켜기", Style = "위젯.형태", Locked = "위젯.위치잠금";
        internal const string Items = "위젯.항목", Count = "위젯.개수", Position = "위젯.위치";
        internal static readonly string[] Styles = { "미니 알약 바", "화면 끝 숨김 서랍" };
        internal static readonly string[] Ids = { "capture", "capture_ocr", "macro_pick", "tools", "paste_plain", "quick_memo", "off" };
        internal static readonly string[] Labels = { "화면 캡처", "글씨뽑기", "자주 쓰는 매크로", "도구함", "서식 떼고 붙여넣기", "빠른 메모", "위젯 끄기" };
        internal static bool Drawer { get { return Store.Get(Style, Styles[0]) == Styles[1]; } }
        internal static int Limit
        {
            get
            {
                int n;
                return int.TryParse(Store.Get(Count, "4"), out n) && n >= 1 && n <= Ids.Length ? n : 4;
            }
        }

        internal static string[] Selected()
        {
            var ids = Store.Get(Items, "").Split(',').Where(Ids.Contains).Distinct().ToArray();
            return ids.Length == 0 ? Ids.Take(6).ToArray() : ids;
        }

        internal static int First(int wanted, int total, int limit) { return Math.Max(0, Math.Min(wanted, total - limit)); }
        internal static bool CoversScreen(Rectangle window, Rectangle screen)
        {
            return !screen.IsEmpty && window.Contains(screen);
        }

        internal static string[] WelcomeLines()
        {
            return new[] {
                "컴퓨터를 켜면 자동 실행  ·  " + (Boot.IsOn() ? "켜짐" : "꺼짐"),
                "화면 캡처와 글씨뽑기  ·  " + (FeatureSwitch.On("screen") ? "사용할 수 있어요" : "꺼짐"),
                "화면 위젯  ·  " + (Store.GetBool(Enabled, false) ? "켜짐" : "꺼짐"),
                "위젯 형태  ·  " + (Drawer ? Styles[1] : Styles[0])
            };
        }
    }

    internal sealed class WidgetWindow : Form
    {
        const int Grip = 19, HandleWidth = 11;
        static readonly Color Orange = Color.FromArgb(242, 125, 66);
        readonly Action<string> run;
        readonly Func<string, string> shortcut;
        readonly Timer timer = new Timer { Interval = 35 };
        readonly ToolTip tip = new ToolTip();
        readonly Image[] icons = Enumerable.Range(1, 4).Select(LoadIcon).ToArray();
        readonly bool test;
        string[] items;
        int count, first, target, slide, wheel, hot = -1, pressed = -1;
        bool drawer, hovered, left, moving, scrolling, suppressed;
        Point anchor, down, original;
        int Step { get { return drawer ? 56 : hovered ? 48 : 36; } }
        int ListX { get { return drawer ? (left ? 8 : 20) : Grip + 4; } }
        string PositionKey { get { return WidgetOptions.Position + (drawer ? ".서랍" : ".알약"); } }
        bool HasPages { get { return items.Length > count; } }

        internal WidgetWindow(Action<string> run, Func<string, string> shortcut, bool test)
        {
            this.run = run;
            this.shortcut = shortcut;
            this.test = test;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Text = "척척 위젯";
            timer.Tick += delegate { TickWidget(); };
            Reload();
            if (!test) timer.Start();
        }

        static Image LoadIcon(int number)
        {
            using (var stream = typeof(WidgetWindow).Assembly.GetManifestResourceStream("WidgetIcon" + number))
            using (var source = new Bitmap(stream))
                return new Bitmap(source);
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var p = base.CreateParams; p.ExStyle |= 0x08000080; return p; }
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; } // MA_NOACTIVATE
            base.WndProc(ref m);
        }

        internal void Reload()
        {
            drawer = WidgetOptions.Drawer;
            items = WidgetOptions.Selected();
            count = Math.Min(WidgetOptions.Limit, items.Length);
            first = target = WidgetOptions.First(target, items.Length, count);
            slide = wheel = 0;
            hot = -1;
            Rectangle work = Screen.PrimaryScreen.WorkingArea;
            anchor = new Point(work.Right - 16, drawer ? work.Top + work.Height / 2 : work.Bottom - 14);
            string[] xy = Store.Get(PositionKey, "").Split(',');
            int x, y;
            if (xy.Length == 2 && int.TryParse(xy[0], out x) && int.TryParse(xy[1], out y)) anchor = new Point(x, y);
            LayoutWidget();
            if (!test) TickWidget();
        }

        internal void Suppress(bool value) { suppressed = value; TickWidget(); }

        void TickWidget()
        {
            bool visible = Store.GetBool(WidgetOptions.Enabled, false) && !suppressed && !FullscreenOn(Screen.FromPoint(anchor).Bounds);
            // 꺼져 있을 땐 천천히 살피고, 보일 땐 부드럽게(최적화 모드면 조금 덜 자주) 살펴요
            int want = !visible ? 250 : (Motion.LightMode ? 60 : 35);
            if (!test && timer.Interval != want) timer.Interval = want;
            if (!visible)
            {
                if (Visible) { Hide(); SetHover(false); }
                return;
            }
            if (!Visible) Show();
            if (!Capture) SetHover(Bounds.Contains(Cursor.Position));
            Advance();
        }

        internal void SetHover(bool value)
        {
            if (hovered == value) return;
            hovered = value;
            hot = -1;
            tip.Hide(this);
            tip.SetToolTip(this, null);
            LayoutWidget();
        }

        void LayoutWidget()
        {
            Rectangle work = Screen.FromPoint(anchor).WorkingArea;
            left = anchor.X < work.Left + work.Width / 2;
            int width = drawer ? (hovered ? 238 : HandleWidth) : Grip + 10 + count * Step;
            int height = drawer ? (hovered ? 47 + count * Step + (HasPages ? 24 : 10) : 106) :
                (hovered ? 55 : 42) + (HasPages ? 8 : 0);
            int x = drawer ? (left ? work.Left : work.Right - width) : anchor.X - width;
            int y = drawer ? anchor.Y - height / 2 : anchor.Y - height;
            Bounds = new Rectangle(Math.Max(work.Left, Math.Min(x, work.Right - width)),
                Math.Max(work.Top, Math.Min(y, work.Bottom - height)), width, height);
            using (var shape = Round(new Rectangle(0, 0, width, height), drawer ? (hovered ? 15 : 5) : height / 2))
            {
                var old = Region;
                Region = new Region(shape);
                if (old != null) old.Dispose();
            }
            Opacity = drawer || hovered ? 1.0 : 0.58;
            Invalidate();
        }

        static GraphicsPath Round(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.Left, r.Top, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        Rectangle Slot(int i)
        {
            return drawer ? new Rectangle(ListX, 47 + Step * i, 210, Step) :
                new Rectangle(ListX + Step * i, 5, Step, hovered ? 45 : 32);
        }

        int Hit(Point p)
        {
            if (drawer && !hovered) return -1;
            for (int i = 0; i < count; i++) if (Slot(i).Contains(p)) return i;
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            var surface = Theme.Dark ? Color.FromArgb(29, 33, 45) : Color.FromArgb(249, 250, 253);
            var active = Theme.Dark ? Color.FromArgb(54, 61, 78) : Color.FromArgb(218, 228, 248);
            g.Clear(drawer && !hovered ? Orange : surface);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            int gripX = drawer && hovered && left ? Width - HandleWidth : 0;
            if (drawer)
                using (var brush = new SolidBrush(Orange))
                    g.FillRectangle(brush, gripX, (Height - 102) / 2, HandleWidth, 102);
            using (var brush = new SolidBrush(drawer ? Color.White : Theme.Sub))
                for (int i = -1; i <= 1; i++) g.FillEllipse(brush, gripX + (drawer ? 3 : 8), Height / 2 + i * 7 - 2, 5, 5);
            if (drawer && !hovered) return;

            using (var title = PhoneUi.Look.Font(13, true))
            using (var small = Theme.Font(8.5f))
            using (var label = PhoneUi.Look.Font(10, true))
            {
                if (drawer)
                {
                    TextRenderer.DrawText(g, "척척", title, new Point(ListX + 5, 10), Theme.Ink);
                    TextRenderer.DrawText(g, Store.GetBool(WidgetOptions.Locked, false) ? "고정" : "이동 가능",
                        small, new Rectangle(ListX, 10, 205, 24), Theme.Sub, TextFormatFlags.Right);
                    using (var pen = new Pen(Theme.Line)) g.DrawLine(pen, ListX, 43, ListX + 205, 43);
                }
                var state = g.Save();
                g.SetClip(Rectangle.Union(Slot(0), Slot(count - 1)));
                for (int i = Math.Max(0, first - (slide > 0 ? 1 : 0)); i < Math.Min(items.Length, first + count + (slide < 0 ? 1 : 0)); i++)
                {
                    var box = Slot(i - first);
                    box.Offset(drawer ? 0 : slide, drawer ? slide : 0);
                    if (slide == 0 && i - first == hot)
                        using (var brush = new SolidBrush(active))
                        using (var shape = Round(Rectangle.Inflate(box, -2, -2), 9)) g.FillPath(brush, shape);
                    int size = drawer || hovered ? 40 : 31;
                    var rect = new Rectangle(box.X + (drawer ? 5 : (box.Width - size) / 2), box.Y + (box.Height - size) / 2, size, size);
                    int n = Array.IndexOf(WidgetOptions.Ids, items[i]);
                    if (n < icons.Length) g.DrawImage(icons[n], rect);
                    else
                    {
                        using (var fill = new SolidBrush(n == 4 ? Color.Teal : n == 5 ? Color.DarkGoldenrod : Color.DimGray))
                        using (var shape = Round(rect, 8)) g.FillPath(fill, shape);
                        TextRenderer.DrawText(g, n == 4 ? "T" : n == 5 ? "✎" : "×", title, rect, Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.PreserveGraphicsClipping);
                    }
                    if (drawer)
                    {
                        TextRenderer.DrawText(g, WidgetOptions.Labels[n], label, new Point(box.X + 54, box.Y + 8), Theme.Ink, TextFormatFlags.PreserveGraphicsClipping);
                        TextRenderer.DrawText(g, shortcut(items[i]) ?? "", small, new Point(box.X + 54, box.Y + 31), Theme.Sub, TextFormatFlags.PreserveGraphicsClipping);
                    }
                }
                g.Restore(state);
                if (!HasPages) return;
                if (drawer)
                    TextRenderer.DrawText(g, String.Format("{0}–{1} / {2}", first + 1, first + count, items.Length),
                        small, new Rectangle(0, Height - 23, Width, 20), Theme.Sub, TextFormatFlags.HorizontalCenter);
                else
                    using (var track = new SolidBrush(Theme.Line))
                    using (var bar = new SolidBrush(Theme.AccentText))
                    {
                        int unit = (Width - ListX - 12) / items.Length;
                        g.FillRectangle(track, ListX, Height - 8, items.Length * unit, 3);
                        g.FillRectangle(bar, ListX + first * unit, Height - 8, count * unit, 3);
                    }
            }
        }

        internal void Advance()
        {
            if (slide == 0 && first != target)
            {
                int direction = Math.Sign(target - first);
                first += direction;
                slide = direction * Step;
            }
            if (slide == 0) return;
            slide -= Math.Sign(slide) * Math.Min(Math.Abs(slide), Math.Max(6, Step / 5));
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            wheel += e.Delta;
            int steps = wheel / SystemInformation.MouseWheelScrollDelta;
            wheel %= SystemInformation.MouseWheelScrollDelta;
            target = WidgetOptions.First(target - steps, items.Length, count);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            down = PointToScreen(e.Location);
            original = anchor;
            pressed = Hit(e.Location);
            moving = scrolling = false;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (Capture && e.Button == MouseButtons.Left)
            {
                Point screen = PointToScreen(e.Location);
                int dx = screen.X - down.X, dy = screen.Y - down.Y;
                if (!moving && !scrolling && Math.Max(Math.Abs(dx), Math.Abs(dy)) >= 6)
                {
                    scrolling = pressed >= 0;
                    moving = pressed < 0 && !Store.GetBool(WidgetOptions.Locked, false);
                }
                if (moving)
                {
                    anchor = new Point(original.X + dx, original.Y + dy);
                    LayoutWidget();
                }
                if (scrolling)
                {
                    int delta = drawer ? dy : dx;
                    if (Math.Abs(delta) >= Step / 2)
                    {
                        target = WidgetOptions.First(target - Math.Sign(delta), items.Length, count);
                        down = screen;
                    }
                }
                return;
            }
            int hit = Hit(e.Location);
            if (hit == hot) return;
            hot = hit;
            tip.Hide(this);
            string id = hit < 0 ? null : items[first + hit];
            string keys = id == null ? "" : shortcut(id);
            tip.SetToolTip(this, id == null ? null : WidgetOptions.Labels[Array.IndexOf(WidgetOptions.Ids, id)] +
                (string.IsNullOrEmpty(keys) ? "" : "  " + keys));
            Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left || !Capture) return;
            Capture = false;
            if (moving)
            {
                Rectangle work = Screen.FromPoint(anchor).WorkingArea;
                anchor = new Point(Math.Max(work.Left, Math.Min(anchor.X, work.Right - 1)),
                    Math.Max(work.Top, Math.Min(anchor.Y, work.Bottom - 1)));
                Store.Set(PositionKey, anchor.X + "," + anchor.Y);
                LayoutWidget();
            }
            else if (!scrolling && pressed >= 0 && pressed == Hit(e.Location) && slide == 0) run(items[first + pressed]);
        }

        static bool FullscreenOn(Rectangle monitor)
        {
            IntPtr window = GetForegroundWindow();
            if (window == IntPtr.Zero || window == GetDesktopWindow() || window == GetShellWindow() || IsIconic(window)) return false;
            if (Screen.FromHandle(window).Bounds != monitor) return false;
            NativeRect r;
            if (DwmGetWindowAttribute(window, 9, out r, Marshal.SizeOf(typeof(NativeRect))) != 0 &&
                !GetWindowRect(window, out r)) return false;
            return WidgetOptions.CoversScreen(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), monitor);
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeRect { internal int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr window, out NativeRect rect);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out NativeRect rect, int size);

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
                tip.Dispose();
                foreach (var icon in icons) icon.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
