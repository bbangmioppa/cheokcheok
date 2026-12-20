// 척척 돋보기 (항목 822 · 누르는 동안 2배) — 키를 누르고 있는 동안 커서 옆에 작은 확대창이 떠요. 떼면 바로 닫혀요.
// 둥근 사각형 240x160px(실제 확대 범위 120x80px · 배율 2배 고정) · 모서리 10px · 테두리 대표색 2px + 바깥 바탕색 1px
// 가운데 1px 십자선(보조 글자색 40%) · 커서 오른쪽 아래 24px · 화면 끝이면 반대쪽 · 클릭 통과 · 포커스 안 뺏음 · 화면 캡처에서 제외
// 아래 끝 안쪽 안내 '2배 · 키를 떼면 닫혀요'는 처음 3번만 · 누르면 0.1초 페이드인
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class Magnifier
    {
        internal const int W = 240, H = 160, SrcW = 120, SrcH = 80, Radius = 10, Gap = 24, FadeMs = 100, HintTimes = 3;
        internal const string HintText = "2배 · 키를 떼면 닫혀요";
        internal const string HintKey = "돋보기.안내횟수";

        // 커서 오른쪽 아래 24px · 화면(작업 영역 아닌 모니터 전체) 끝에 닿으면 그쪽만 반대쪽으로
        internal static Point Place(Point cursor, Rectangle screen)
        {
            int x = cursor.X + Gap, y = cursor.Y + Gap;
            if (x + W > screen.Right) x = cursor.X - Gap - W;
            if (y + H > screen.Bottom) y = cursor.Y - Gap - H;
            if (x < screen.Left) x = screen.Left;
            if (y < screen.Top) y = screen.Top;
            return new Point(x, y);
        }
        internal static Rectangle SourceAround(Point cursor) { return new Rectangle(cursor.X - SrcW / 2, cursor.Y - SrcH / 2, SrcW, SrcH); }
        internal static float FadeAlpha(double ms) { return ms <= 0 ? 0f : ms >= FadeMs ? 1f : (float)(ms / FadeMs); }

        static MagnifierForm current;
        internal static MagnifierForm Current { get { return current != null && !current.IsDisposed ? current : null; } }

        // 단축키가 눌린 순간: 지금 누르고 있는 키(vk)를 떼면 닫혀요
        internal static void Hold(int vk)
        {
            if (Current != null) return;
            try
            {
                int shown = 0;
                try { int.TryParse(Store.Get(HintKey, "0"), out shown); } catch { }
                bool hint = shown < HintTimes;
                if (hint) Store.Set(HintKey, (shown + 1).ToString());
                current = new MagnifierForm(vk, hint);
                current.Start();
            }
            catch (Exception ex) { Store.Log("돋보기 " + ex.Message); current = null; }
        }
        internal static void CloseNow() { Release(Current); }
        internal static void Release(MagnifierForm f)
        {
            if (f == null) return;
            if (ReferenceEquals(current, f)) current = null;
            try { f.Close(); f.Dispose(); } catch { }
        }
        internal static Func<int, bool> DownProbe = delegate(int vk) { return Native.Down(vk); };   // 시험이 키 누름을 흉내 낼 수 있게
        internal static Func<Point> CursorProbe = delegate { return Cursor.Position; };            // 시험이 커서 자리를 정할 수 있게
    }

    internal sealed class MagnifierForm : ClickDots.DotWindow
    {
        readonly int vk;
        readonly bool hint;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
        long t0;
        bool started;
        internal Point Where { get; private set; }
        internal Point CursorUsed { get; private set; }
        internal float AlphaNow { get; private set; }
        internal bool HintShown { get { return hint; } }
        internal Bitmap LastFrame { get; private set; }
        internal int Frames { get; private set; }

        internal MagnifierForm(int vk, bool hint)
        {
            this.vk = vk; this.hint = hint;
            Text = "척척 돋보기";
        }

        internal void Start()
        {
            if (!IsHandleCreated) CreateHandle();
            t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            started = true;
            Step();
            tick.Tick += delegate { Step(); };
            tick.Start();
        }

        void Step()
        {
            if (!started || IsDisposed) return;
            if (!Magnifier.DownProbe(vk)) { Magnifier.Release(this); return; }   // 키를 떼면 즉시 닫힘(페이드 아웃 없음)
            Point cur = Magnifier.CursorProbe();
            CursorUsed = cur;
            Rectangle screen = Screen.FromPoint(cur).Bounds;
            Point at = Magnifier.Place(cur, screen);
            Where = at;
            double ms = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            float a = VisualFx.Animate ? Magnifier.FadeAlpha(ms) : 1f;
            AlphaNow = a;
            // 화면 캡처 제외가 안 되는 Windows 면 찍는 순간만 잠깐 숨겨요
            if (!ExcludedFromCapture) ShowNoActivate(false);
            Bitmap shot = new Bitmap(Magnifier.SrcW, Magnifier.SrcH, PixelFormat.Format32bppArgb);
            try
            {
                using (Graphics g = Graphics.FromImage(shot)) g.CopyFromScreen(Magnifier.SourceAround(cur).Location, Point.Empty, shot.Size);
            }
            catch { using (Graphics g = Graphics.FromImage(shot)) g.Clear(Color.Black); }
            Bitmap frame = Render(shot);
            shot.Dispose();
            Push(frame, at, a);
            if (LastFrame != null) LastFrame.Dispose();
            LastFrame = frame;
            Frames++;
            ShowNoActivate(true);
        }

        // 2배(정확히 120x80 → 240x160 · 픽셀 그대로 키움) + 테두리·십자선·안내 글
        internal Bitmap Render(Bitmap shot)
        {
            Bitmap bmp = new Bitmap(Magnifier.W, Magnifier.H, PixelFormat.Format32bppPArgb);
            bmp.SetResolution(96, 96);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.PixelOffsetMode = PixelOffsetMode.Half;   // 선이 정확히 한 칸 위에 놓이게
                RectangleF all = new RectangleF(0, 0, Magnifier.W, Magnifier.H);
                using (GraphicsPath clip = VisualFx.RoundRectPath(all, Magnifier.Radius))
                {
                    g.SetClip(clip);
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.DrawImage(shot, new Rectangle(0, 0, Magnifier.W, Magnifier.H), 0, 0, shot.Width, shot.Height, GraphicsUnit.Pixel);
                    using (var cross = new SolidBrush(Color.FromArgb(102, Theme.Sub)))   // 보조 글자색 40% · 1px
                    {
                        g.FillRectangle(cross, Magnifier.W / 2, 0, 1, Magnifier.H);
                        g.FillRectangle(cross, 0, Magnifier.H / 2, Magnifier.W, 1);
                    }
                    if (hint)
                    {
                        using (Font f = Theme.Font(9f))
                        {
                            Rectangle strip = new Rectangle(3, Magnifier.H - 3 - 20, Magnifier.W - 6, 20);
                            using (var br = new SolidBrush(Color.FromArgb(214, Theme.Back))) g.FillRectangle(br, strip);
                            TextRenderer.DrawText(g, Magnifier.HintText, f, strip, Theme.Sub,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                        }
                    }
                    g.ResetClip();
                }
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath outer = VisualFx.RoundRectPath(new RectangleF(0.5f, 0.5f, Magnifier.W - 1f, Magnifier.H - 1f), Magnifier.Radius - 0.5f))
                using (var penBg = new Pen(Theme.Back, 1f)) g.DrawPath(penBg, outer);              // 바깥 바탕색 1px
                using (GraphicsPath inner = VisualFx.RoundRectPath(new RectangleF(2f, 2f, Magnifier.W - 4f, Magnifier.H - 4f), Magnifier.Radius - 2f))
                using (var penAc = new Pen(Theme.Accent, 2f)) g.DrawPath(penAc, inner);            // 대표색 2px
            }
            return bmp;
        }

        void Push(Bitmap bmp, Point at, float alpha)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                oldBmp = Native.SelectObject(memDc, hBmp);
                Native.PT pos = new Native.PT(at.X, at.Y);
                Native.SZ size = new Native.SZ(bmp.Width, bmp.Height);
                Native.PT src = new Native.PT(0, 0);
                Native.BLEND bl = new Native.BLEND { Op = 0, Flags = 0, Alpha = (byte)Math.Max(0, Math.Min(255, (int)Math.Round(255 * alpha))), Format = 1 };
                Native.UpdateLayeredWindow(Handle, screenDc, ref pos, ref size, memDc, ref src, 0, ref bl, 2);
            }
            finally
            {
                Native.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, oldBmp); Native.DeleteObject(hBmp); }
                Native.DeleteDC(memDc);
            }
        }

        protected override void Dispose(bool d)
        {
            if (d) { started = false; try { tick.Stop(); tick.Dispose(); } catch { } if (LastFrame != null) { LastFrame.Dispose(); LastFrame = null; } }
            base.Dispose(d);
        }
    }

    public partial class MainForm
    {
        // 돋보기 단축키: 누르는 동안만 떠 있어요(단축키의 마지막 글쇠를 떼면 닫힘)
        internal void HoldMagnifier()
        {
            if (quitting) return;
            uint mods; Keys key;
            HotkeyDef d = Hotkeys.ById("magnifier");
            if (d == null || !Hotkeys.Parse(d.Current, false, out mods, out key)) return;
            Magnifier.Hold((int)key);
        }
    }
}
