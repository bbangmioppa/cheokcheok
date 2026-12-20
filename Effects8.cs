// 🎞 화면 효과 8차 — 캡처 8개 + 매크로 8개
// 모두 설정 › 움직임 고르기에서 따로 끌 수 있고(처음엔 켜짐), 끄면(또는 '모든 움직임'·Windows 애니메이션을 끄면) 예전 동작과 똑같아요.
// 공통 약속: 글자·단추는 처음부터 보임(효과는 그림만 움직여요) · 0.5초 안쪽(0.24~0.44초) · 마우스 클릭 통과 · 캡처에 안 찍힘
//          · 움직일 때만 타이머가 돌고 끝나면 없앰 · 색은 화면 꾸미기의 대표색(스킨)을 따름 · 동물 캐릭터 없음
//   캡처   C8-1 전체 화면(shotfull) · C8-2 창 하나(shotwin) · C8-3 지연 3·2·1(delayring) · C8-4 돋보기(loupe)
//          C8-5 화살표 머리(arrowhead) · C8-6 가리기 조각(maskfill) · C8-7 캡처 취소(shotcancel) · C8-8 캡처 기록(shotlog)
//   매크로 M8-1 클릭 번호(clickmark) · M8-2 키 입력 줄(keyslide) · M8-3 단축키 겹침(keyshake) · M8-4 재생 전 3초(countbar)
//          M8-5 비상 정지(stopmark) · M8-6 결과 요약(resultbars) · M8-7 동작 복제(dupslide) · M8-8 예약 시계(schedclock)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    // 8차 효과들이 같이 쓰는 도구
    internal static class Fx8
    {
        internal static Color A(Color c, float f) { return Color.FromArgb((int)Math.Round(c.A * Math.Max(0f, Math.Min(1f, f))), c); }
        internal static float Clamp(float v) { return Math.Max(0f, Math.Min(1f, v)); }
        // 끝에서 살짝 넘쳤다 돌아오는 느낌(톡 붙음)
        internal static float Back(float t)
        {
            t = Clamp(t); float u = t - 1f; const float s = 1.9f;
            return 1f + u * u * ((s + 1f) * u + s);
        }
        internal static bool Active(string id) { return Fx8Run.Count(id) > 0; }
        internal static bool TimerOn(string id) { return Fx8Run.AnyTimer(id); }
        internal static float Progress(string id) { return Fx8Run.Progress(id); }
        internal static Rectangle LastArea(string id) { return Fx8Run.LastArea(id); }
        internal static void StopAll() { Fx8Run.StopAll(); }
        internal static GraphicsPath RoundRect(RectangleF r, float d)
        {
            var p = new GraphicsPath(); d = Math.Max(0.1f, Math.Min(d, Math.Min(r.Width, r.Height)));
            p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }
    }

    // 한 번 재생하는 화면 효과 한 개: 효과 창(FxLayer)에 0.3초쯤 그리고, 남기는 시간(hold)이 있으면 끝 모양을 그대로 보여 준 뒤 사라져요.
    // areas = 지금 그릴 화면 사각형(들) · paint = 그리는 일(화면 좌표 그대로) · gone = true 가 되면 바로 걷음
    internal sealed class Fx8Run : IDisposable
    {
        internal delegate void Painter(Graphics g, float t, float fade);
        static readonly List<Fx8Run> live = new List<Fx8Run>();
        internal readonly string Id;
        readonly List<FxLayer> layers = new List<FxLayer>();
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
        readonly long t0 = Stopwatch.GetTimestamp();
        readonly int ms, hold;
        readonly Func<float, Rectangle[]> areas; readonly Painter paint; readonly Func<bool> gone;
        bool done; float p; Rectangle[] last = new Rectangle[0];

        internal static int Count(string id) { return live.Count(r => r.Id == id && !r.done); }
        internal static bool AnyTimer(string id) { return live.Any(r => r.Id == id && !r.done && r.tick.Enabled); }
        internal static float Progress(string id) { Fx8Run r = live.FirstOrDefault(x => x.Id == id && !x.done); return r == null ? -1f : r.p; }
        internal static Rectangle LastArea(string id) { Fx8Run r = live.FirstOrDefault(x => x.Id == id && !x.done); return r == null || r.last.Length == 0 ? Rectangle.Empty : r.last[0]; }
        internal static void StopAll() { foreach (Fx8Run r in live.ToArray()) r.Finish(); }
        internal static void Stop(string id) { foreach (Fx8Run r in live.ToArray()) if (r.Id == id) r.Finish(); }

        // 못 쓰면(꺼짐·안전하지 않음·그림을 못 그림) null — 부른 쪽은 아무 일도 안 해도 돼요. 예외를 밖으로 안 내요.
        internal static Fx8Run Start(string id, int ms, int hold, Func<float, Rectangle[]> areas, Painter paint, Func<bool> gone, bool exclusive)
        {
            try
            {
                if (!Fx.On(id)) return null;
                if (exclusive) Stop(id);
                else if (Count(id) >= 8) return null;
                var r = new Fx8Run(id, Fx.Ms(ms), hold, areas, paint, gone);
                try { if (!r.layers[0].Safe) { r.Dispose(); return null; } }
                catch (Exception e) { Store.Log("효과 " + id + " " + e.Message); r.Dispose(); return null; }
                live.Add(r);
                try { r.tick.Tick += delegate { r.Step(); }; r.tick.Start(); r.Step(); }
                catch (Exception e) { Store.Log("효과 " + id + " 시작 " + e.Message); r.Finish(); return null; }
                return r;
            }
            catch (Exception e) { Store.Log("효과 " + id + " " + e.Message); return null; }
        }

        Fx8Run(string id, int ms, int hold, Func<float, Rectangle[]> areas, Painter paint, Func<bool> gone)
        {
            Id = id; this.ms = Math.Max(60, ms); this.hold = hold; this.areas = areas; this.paint = paint; this.gone = gone;
            layers.Add(new FxLayer());
        }

        double Elapsed { get { return (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; } }

        void Step()
        {
            if (done) return;
            double e = Elapsed;
            if (e >= ms + hold || !Fx.On(Id) || (gone != null && gone())) { Finish(); return; }
            p = (float)Math.Min(1.0, e / ms);
            float fade = 1f;
            if (hold > 0 && e > ms + hold - 240) fade = (float)Math.Max(0.0, (ms + hold - e) / 240.0);
            try
            {
                Rectangle[] rs = areas(p); float pp = p, ff = fade;
                last = rs;
                while (layers.Count < rs.Length) layers.Add(new FxLayer());
                for (int i = 0; i < layers.Count; i++)
                {
                    if (i >= rs.Length || rs[i].Width < 1 || rs[i].Height < 1) { layers[i].Hide(); continue; }
                    layers[i].Draw(rs[i], delegate(Graphics g) { paint(g, pp, ff); });
                }
            }
            catch (Exception ex) { Store.Log("효과 " + Id + " 그리기 " + ex.Message); Finish(); }
        }

        internal void Finish()
        {
            if (done) return;
            done = true; try { tick.Stop(); } catch { }
            live.Remove(this);
            Dispose();
        }

        public void Dispose()
        {
            try { tick.Dispose(); } catch { }
            foreach (FxLayer l in layers) { try { l.Close(); l.Dispose(); } catch { } }
            layers.Clear();
        }
    }

    // ───────────────────────── 캡처 ─────────────────────────

    // C8-1 전체 화면 캡처: 화면 전체를 찍는 순간, 화면 가장자리의 흰 테두리가 한 번 안쪽으로 좁혀지며 옅어져요(0.30초).
    //     가장자리 띠 4개만 그려서(큰 화면이어도 가벼움) 찍힌 그림에는 안 들어가요.
    internal static class ShotFullFx
    {
        internal const int Ms = 300;
        internal static bool Play(Rectangle mon)
        {
            if (mon.Width < 80 || mon.Height < 80) return false;
            double k = MultiMon.ScaleAt(mon.Location); int s = (int)Math.Ceiling(72 * k);
            Func<float, Rectangle[]> areas = delegate(float t)
            {
                return new[]
                {
                    new Rectangle(mon.X, mon.Y, mon.Width, s), new Rectangle(mon.X, mon.Bottom - s, mon.Width, s),
                    new Rectangle(mon.X, mon.Y + s, s, mon.Height - 2 * s), new Rectangle(mon.Right - s, mon.Y + s, s, mon.Height - 2 * s)
                };
            };
            return Fx8Run.Start("shotfull", Ms, 0, areas, delegate(Graphics g, float t, float fade) { Draw(g, mon, t, fade, Fx.Ink, k); }, null, true) != null;
        }
        // t: 0 = 가장자리에 딱 붙은 테두리 · 1 = 안쪽으로 좁혀져 사라짐
        internal static void Draw(Graphics g, Rectangle mon, float t, float fade, Color ink, double k)
        {
            float f = Fx.Ease(t), w = (float)(12 * k), inset = (float)(36 * k) * f;
            int a = (int)(235 * fade * (1f - 0.85f * f * f));
            var r = new RectangleF(mon.X + inset + w / 2f, mon.Y + inset + w / 2f, mon.Width - 2 * inset - w, mon.Height - 2 * inset - w);
            using (var pen = new Pen(Color.FromArgb(a, Color.White), w) { LineJoin = LineJoin.Miter }) g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
            using (var pen = new Pen(Color.FromArgb(a, ink), (float)(2 * k)))
                g.DrawRectangle(pen, r.X + w / 2f + 1f, r.Y + w / 2f + 1f, r.Width - w - 2f, r.Height - w - 2f);
        }
    }

    // C8-2 창 하나 캡처: 고른 창의 사각형에 선택 테두리가 바깥에서 착 달라붙어요(0.28초).
    //     W 를 누르면 마우스 아래 창이 선택돼요(그림은 캡처 화면 안에서 그려요). 창 찾기는 WinPick.
    internal static class WinSnapFx
    {
        internal const int Ms = 280;
        // t: 0 = 28px 바깥 · 1 = 창 테두리에 딱 붙음. 보통 테두리 위에 덧그리는 '그림자 테두리'와 옅은 면
        internal static void Draw(Graphics g, Rectangle r, float t)
        {
            t = Fx8.Clamp(t); if (t >= 1f) return;
            float grow = (1f - t) * 28f;
            RectangleF o = RectangleF.Inflate(r, grow, grow);
            using (var tint = new SolidBrush(Color.FromArgb((int)(55 * t), Fx.Ink))) g.FillRectangle(tint, r);
            using (var halo = new Pen(Color.FromArgb((int)(200 * (1f - t * 0.6f)), Color.White), 6f)) g.DrawRectangle(halo, o.X, o.Y, o.Width, o.Height);
            using (var pen = new Pen(Fx8.A(Fx.Ink, 0.55f + 0.45f * t), 3f)) g.DrawRectangle(pen, o.X, o.Y, o.Width, o.Height);
        }
    }

    // 창 찾기: 마우스 아래 가장 위에 보이는 창의 화면 사각형(그림자 뺀 진짜 테두리). 못 찾으면 null
    internal static class WinPick
    {
        internal static Func<Point, Rectangle?> Override;   // 점검용: 숨은 화면에는 창이 없어서
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        internal static Rectangle? RectAt(Point screenPt, IntPtr skip)
        {
            if (Override != null) return Override(screenPt);
            Rectangle? found = null;
            try
            {
                EnumWindows(delegate(IntPtr h, IntPtr l)
                {
                    if (h == skip || !IsWindowVisible(h) || IsIconic(h)) return true;
                    if ((GetWindowLong(h, -20) & 0x20) != 0) return true;   // 마우스 통과 창(효과·표시 창)은 건너뜀
                    int cloaked; if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;
                    var sb = new StringBuilder(64); GetClassName(h, sb, 64); string cls = sb.ToString();
                    if (cls == "Progman" || cls == "WorkerW") return true;
                    RECT r;
                    if (DwmGetWindowAttribute(h, 9, out r, 16) != 0 && !GetWindowRect(h, out r)) return true;
                    var rect = Rectangle.FromLTRB(r.L, r.T, r.R, r.B);
                    if (rect.Width < 20 || rect.Height < 20 || !rect.Contains(screenPt)) return true;
                    found = rect; return false;
                }, IntPtr.Zero);
            }
            catch (Exception e) { Store.Log("창 찾기 " + e.Message); }
            return found;
        }
    }

    // C8-3 지연 캡처 3·2·1: 숫자가 바뀔 때마다 숫자를 둘러싼 둥근 줄이 한 칸(3분의 1)씩 줄어요(0.30초).
    internal static class DelayRingFx
    {
        internal const int Ms = 300;
        internal static float Fraction(int left, int total) { return Math.Max(0f, Math.Min(1f, left / (float)Math.Max(1, total))); }
        // 둥근 줄 그리기: 바탕 줄(옅은 흰색) 위에 남은 만큼의 흰 호
        internal static void Draw(Graphics g, RectangleF circle, float frac, float width)
        {
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var track = new Pen(Color.FromArgb(80, 255, 255, 255), width)) g.DrawEllipse(track, circle);
            if (frac > 0.002f)
                using (var arc = new Pen(Color.White, width) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(arc, circle, -90f, 360f * Math.Min(1f, frac));
            g.SmoothingMode = old;
        }
    }

    // C8-4 확대 돋보기: 영역을 끌어 고르는 동안 커서 옆에 작은 확대 창(4배)이 커지며 나타나요(0.24초).
    internal static class LoupeFx
    {
        internal const int Ms = 240, Zoom = 4;
        internal static int BaseSize(float k) { return (int)Math.Round(132 * k); }
        // 확대 창이 놓일 자리(캡처 화면 안 · 오른쪽 아래가 모자라면 왼쪽·위로). t: 0 → 1 커짐
        internal static Rectangle Place(Point mouse, Rectangle bounds, float k, float t)
        {
            int full = BaseSize(k), size = Math.Max(8, (int)Math.Round(full * (0.35f + 0.65f * Fx.Ease(t))));
            int off = (int)Math.Round(26 * k);
            int x = mouse.X + off, y = mouse.Y + off;
            if (x + full > bounds.Right) x = mouse.X - off - size;
            if (y + full > bounds.Bottom) y = mouse.Y - off - size;
            return new Rectangle(Math.Max(bounds.Left, x), Math.Max(bounds.Top, y), size, size);
        }
        internal static void Draw(Graphics g, Bitmap shot, Point mouse, Rectangle bounds, float k, float t)
        {
            if (shot == null) return;
            Rectangle box = Place(mouse, bounds, k, t);
            int srcSize = Math.Max(4, BaseSize(k) / Zoom);
            var src = new Rectangle(mouse.X - srcSize / 2, mouse.Y - srcSize / 2, srcSize, srcSize);
            var state = g.Save();
            try
            {
                using (var path = new GraphicsPath()) { path.AddEllipse(box); g.SetClip(path, CombineMode.Intersect); }
                g.InterpolationMode = InterpolationMode.NearestNeighbor; g.PixelOffsetMode = PixelOffsetMode.Half;
                g.FillRectangle(Brushes.Black, box);
                g.DrawImage(shot, box, src, GraphicsUnit.Pixel);
                g.ResetClip();
                var cx = box.X + box.Width / 2f; var cy = box.Y + box.Height / 2f; float c = Math.Max(3f, box.Width / 12f);
                using (var cross = new Pen(Color.FromArgb(220, 255, 255, 255), 1f)) { g.DrawLine(cross, cx - c, cy, cx + c, cy); g.DrawLine(cross, cx, cy - c, cx, cy + c); }
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var halo = new Pen(Color.White, 5f)) g.DrawEllipse(halo, box);
                using (var rim = new Pen(Fx.Ink, 3f)) g.DrawEllipse(rim, box);
            }
            finally { g.Restore(state); }
        }
    }

    // C8-5 화살표 머리: 캡처 위에 화살표를 그으면, 선 끝에 머리가 작게 생겨 톡 붙어요(0.32초).
    internal static class ArrowHeadFx
    {
        internal const int Ms = 320;
        // 머리 크기 배율: 0 → 약 1.2 → 1 (톡 붙는 느낌)
        internal static float Scale(float t) { return t >= 1f ? 1f : Math.Max(0f, Fx8.Back(t)); }
        // a→b 선 + b 끝의 머리(배율 s). 머리는 직접 그려서 크기를 바꿔요(끝 모양은 AdjustableArrowCap(4,4)과 비슷하게)
        internal static void Draw(Graphics g, Point a, Point b, float s, Color line, float width, float shadow)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y, len = Math.Sqrt(dx * dx + dy * dy); if (len < 1) return;
            float ux = (float)(dx / len), uy = (float)(dy / len);
            float head = width * 4f * Math.Max(0f, s), half = width * 2f * Math.Max(0f, s);
            var baseP = new PointF(b.X - ux * head, b.Y - uy * head);
            var p1 = new PointF(baseP.X - uy * half, baseP.Y + ux * half); var p2 = new PointF(baseP.X + uy * half, baseP.Y - ux * half);
            using (var pen = new Pen(Color.White, width + shadow)) { g.DrawLine(pen, a, baseP); }
            using (var pen = new Pen(line, width)) { g.DrawLine(pen, a, baseP); }
            if (head < 0.5f) return;
            var tri = new[] { new PointF(b.X, b.Y), p1, p2 };
            using (var halo = new Pen(Color.White, shadow) { LineJoin = LineJoin.Round }) g.DrawPolygon(halo, tri);
            using (var fill = new SolidBrush(line)) g.FillPolygon(fill, tri);
        }
    }

    // C8-6 가리기 조각: 가림 칸(모자이크)을 정하면 칸이 왼쪽부터 네모 조각으로 덮여요(0.36초).
    internal static class MaskFillFx
    {
        internal const int Ms = 360, Tile = 12;
        // 가림 칸 안에서 x 번째 조각 열이 지금(t)까지 덮였나(왼쪽부터)
        internal static bool Shown(int tileX, int tileLeft, int width, float t)
        {
            if (t >= 1f) return true;
            return tileX - tileLeft <= Math.Max(0f, t) * Math.Max(1, width) - 1;
        }
        // 끌고 있는 동안(아직 덮기 전)의 모양: 점선 테두리 + 옅은 면 — 놓으면 조각이 덮여요
        internal static void DrawPending(Graphics g, Rectangle r)
        {
            if (r.Width < 1 || r.Height < 1) return;
            using (var tint = new SolidBrush(Color.FromArgb(70, 44, 51, 64))) g.FillRectangle(tint, r);
            using (var halo = new Pen(Color.White, 3f)) g.DrawRectangle(halo, r.X, r.Y, r.Width - 1, r.Height - 1);
            using (var pen = new Pen(Fx.Ink, 2f) { DashStyle = DashStyle.Dash }) g.DrawRectangle(pen, r.X, r.Y, r.Width - 1, r.Height - 1);
        }
    }

    // C8-7 캡처 취소: Esc·오른쪽 클릭으로 닫을 때 고르던 상자가 가운데로 오므라들며 사라져요(0.24초).
    internal static class ShotCancelFx
    {
        internal const int Ms = 240;
        internal static Rectangle Shrunk(Rectangle sel, float f)
        {
            float s = Math.Max(0.02f, 1f - f);
            float w = Math.Max(2f, sel.Width * s), h = Math.Max(2f, sel.Height * s);
            return new Rectangle((int)(sel.X + (sel.Width - w) / 2f), (int)(sel.Y + (sel.Height - h) / 2f), (int)w, (int)h);
        }
        internal static bool Play(Rectangle sel)
        {
            if (sel.Width < 6 || sel.Height < 6) return false;
            Func<float, Rectangle[]> areas = delegate(float t) { return new[] { Rectangle.Inflate(Shrunk(sel, Fx.Ease(t)), 10, 10) }; };
            return Fx8Run.Start("shotcancel", Ms, 0, areas, delegate(Graphics g, float t, float fade) { Draw(g, sel, t, fade); }, null, true) != null;
        }
        internal static void Draw(Graphics g, Rectangle sel, float t, float fade)
        {
            float f = Fx.Ease(t); Rectangle r = Shrunk(sel, f);
            using (var tint = new SolidBrush(Fx8.A(Fx.Ink, 0.16f * (1f - f) * fade))) g.FillRectangle(tint, r);
            float a = fade * (1f - 0.7f * f);
            using (var halo = new Pen(Fx8.A(Color.White, 0.85f * a), 6f)) g.DrawRectangle(halo, r.X, r.Y, r.Width, r.Height);
            using (var pen = new Pen(Fx8.A(Fx.Ink, a), 3f)) g.DrawRectangle(pen, r.X, r.Y, r.Width, r.Height);
        }
    }

    // C8-8 캡처 기록: 찍은 캡처를 '이번에 켠 뒤' 기록으로 쌓아 두고(최근 100개), 기록 창이 열려 있을 때 새 캡처가 맨 위에 내려앉아요.
    internal static class CaptureLog
    {
        internal sealed class Entry { public DateTime At; public string Mode; public Size Size; public string File; }
        static readonly List<Entry> items = new List<Entry>();
        internal static event Action<Entry> Added;
        internal static IList<Entry> Items { get { return items.AsReadOnly(); } }
        internal static void Clear() { items.Clear(); }
        internal static void Add(string mode, Size size, string file)
        {
            var e = new Entry { At = DateTime.Now, Mode = mode ?? "", Size = size, File = file };
            items.Insert(0, e);
            if (items.Count > 100) items.RemoveAt(items.Count - 1);
            Action<Entry> a = Added; if (a != null) try { a(e); } catch (Exception ex) { Store.Log("캡처 기록 " + ex.Message); }
        }
        internal static string[] Cells(Entry e)
        {
            return new[] { e.At.ToString("HH:mm:ss", CultureInfo.InvariantCulture), e.Mode, e.Size.Width + " × " + e.Size.Height,
                string.IsNullOrEmpty(e.File) ? "복사만 했어요" : e.File };
        }
    }

    internal sealed class CaptureHistoryForm : Form
    {
        static CaptureHistoryForm current;
        internal static CaptureHistoryForm Current { get { return current != null && !current.IsDisposed ? current : null; } }
        internal readonly ListView List;
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 20000 };

        internal static void OpenOrFocus()
        {
            if (Current != null) { Current.WindowState = FormWindowState.Normal; Current.Activate(); return; }
            current = new CaptureHistoryForm(); current.Show();
        }

        internal CaptureHistoryForm()
        {
            float z = Theme.Zoom;
            Text = "캡처 기록"; Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size((int)(720 * z), (int)(380 * z)); MinimumSize = new Size((int)(520 * z), (int)(260 * z));
            var head = new Label { Dock = DockStyle.Top, Height = (int)(44 * z), BackColor = Theme.Header, ForeColor = Color.White, Padding = new Padding(12, 8, 12, 0), Font = Theme.Bold(10f * z), AutoEllipsis = true };
            List = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, BackColor = Theme.Panel, ForeColor = Theme.Ink };
            List.Columns.Add("시각", (int)(90 * z)); List.Columns.Add("방식", (int)(110 * z)); List.Columns.Add("크기", (int)(110 * z)); List.Columns.Add("저장 위치", (int)(380 * z));
            var note = new Label { Dock = DockStyle.Bottom, Height = (int)(36 * z), ForeColor = Theme.Sub, Padding = new Padding(12, 8, 12, 0), AutoEllipsis = true,
                Text = "줄을 두 번 누르면 저장된 파일이 있는 폴더가 열려요. 줄을 끌어 다른 창에 놓으면 그 파일이 복사돼요. 척척을 다시 켜면 기록은 비워져요." };
            foreach (CaptureLog.Entry e in CaptureLog.Items) List.Items.Add(new ListViewItem(CaptureLog.Cells(e)) { Tag = e });
            head.Text = HeadText();
            List.DoubleClick += delegate { OpenFolder(); };
            List.ItemDrag += delegate(object s, ItemDragEventArgs a) { DragOut(a.Item as ListViewItem); };   // 9차 · 끌어 놓기
            tips.SetToolTip(List, "언제: 방금 찍은 캡처가 어디 저장됐는지 볼 때. 어떻게: 새로 캡처하면 맨 위에 내려앉아요. 줄을 두 번 누르면 그 파일이 있는 폴더가 열리고, 줄을 끌어 메모장·메일 같은 다른 창에 놓으면 그 파일이 복사돼요.");
            Controls.Add(List); Controls.Add(note); Controls.Add(head);
            CaptureLog.Added += OnAdded;
            Disposed += delegate { CaptureLog.Added -= OnAdded; tips.Dispose(); };
        }

        string HeadText() { return List.Items.Count == 0 ? "아직 찍은 캡처가 없어요. 캡처하면 여기 맨 위에 쌓여요." : "이번에 켠 뒤 찍은 캡처 · 최근 100개 · 새로 찍으면 맨 위에 쌓여요"; }

        void OnAdded(CaptureLog.Entry e)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { try { BeginInvoke((Action)delegate { OnAdded(e); }); } catch { } return; }
            List.Items.Insert(0, new ListViewItem(CaptureLog.Cells(e)) { Tag = e });
            while (List.Items.Count > 100) List.Items.RemoveAt(List.Items.Count - 1);
            ((Label)Controls[Controls.Count - 1]).Text = HeadText();
            RowInFx.Play(List, "shotlog", new[] { 0 }, null, RowInFx.Mode.Drop);
        }

        // 9차 · 캡처 끌어 놓기: 줄을 끌어 다른 창에 놓으면 저장한 파일이 복사되고, 놓은 자리에 테두리가 한 번 퍼져요(파일이 없으면 알림만)
        internal static Func<string, DragDropEffects> DragForTest;   // 점검용: 진짜 끌기 대신 결과를 정해 줘요
        internal void DragOut(ListViewItem item)
        {
            var e = item == null ? null : item.Tag as CaptureLog.Entry;
            if (e == null || string.IsNullOrEmpty(e.File) || !File.Exists(e.File)) { Toast.Show("저장한 파일이 없어요. (복사만 했거나 파일이 옮겨졌어요)"); return; }
            DragDropEffects result;
            try
            {
                result = DragForTest != null ? DragForTest(e.File)
                    : DoDragDrop(new DataObject(DataFormats.FileDrop, new[] { e.File }), DragDropEffects.Copy);
            }
            catch (Exception ex) { Store.Log("캡처 기록 끌기 " + ex.Message); return; }
            if (result != DragDropEffects.None) DropSpreadFx.Play(Cursor.Position);
        }

        void OpenFolder()
        {
            if (List.SelectedItems.Count == 0) return;
            var e = List.SelectedItems[0].Tag as CaptureLog.Entry;
            if (e == null || string.IsNullOrEmpty(e.File) || !File.Exists(e.File)) { Toast.Show("저장한 파일이 없어요. (복사만 했거나 파일이 옮겨졌어요)"); return; }
            try { Process.Start("explorer.exe", "/select,\"" + e.File + "\""); } catch (Exception ex) { Store.Log("캡처 기록 폴더 " + ex.Message); }
        }
    }

    // ───────────────────────── 줄이 들어오는 움직임(C8-8 · M8-2 · M8-7) ─────────────────────────
    // 목록은 이미 새 모양으로 바뀐 뒤라 그림은 '옛 자리 → 새 자리'로 움직이는 줄 복사본일 뿐이에요(마지막엔 옅어지며 진짜 줄과 겹쳐 사라져요).
    //   Right = 새 줄이 오른쪽에서 들어옴(M8-2) · Below = 새 줄이 원래 줄 아래로 미끄러져 나옴(M8-7) · Drop = 맨 위에 내려앉고 아래 줄이 한 칸 밀림(C8-8)
    // 목록이 스크롤되거나 창이 닫히거나 접히면 바로 걷음 · 끄면 예전처럼 바로 바뀜 · 클릭 통과 · 캡처에 안 찍힘
    internal static class RowInFx
    {
        internal enum Mode { Right, Below, Drop }
        internal const int RightMs = 280, BelowMs = 320, DropMs = 400;
        static Run cur;
        internal static bool Active { get { return cur != null; } }
        internal static bool TimerOn { get { return cur != null && cur.TimerOn; } }
        internal static int Moving { get { return cur == null ? 0 : cur.MovingCount; } }
        internal static double LastProgress { get { return cur == null ? -1 : cur.Progress; } }

        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        // rows = 새로 생긴 줄 번호 · from = (Below 만) 그 줄이 나올 원래 줄 번호. 못 쓰면 아무 일도 안 해요
        internal static void Play(ListView list, string id, int[] rows, int[] from, Mode mode)
        {
            try
            {
                if (!Fx.On(id) || list == null || rows == null || rows.Length == 0 || list.IsDisposed || !list.IsHandleCreated || !list.Visible || list.Items.Count > 600) return;
                if (cur != null) cur.Finish();
                Run r = null;
                try { r = new Run(list, id, rows, from, mode); if (r.MovingCount == 0 || !r.Safe) { r.Dispose(); return; } }
                catch (Exception e) { Store.Log("줄 들어옴 " + e.Message); if (r != null) r.Dispose(); return; }
                cur = r;
                try { r.Go(); } catch (Exception e) { Store.Log("줄 들어옴 시작 " + e.Message); r.Finish(); }
            }
            catch (Exception e) { Store.Log("줄 들어옴 " + e.Message); }
        }

        sealed class Row { internal float FromTop, ToTop, X, FromX; internal bool Mine; internal string[] Cells; internal int H, W; }

        sealed class Run : IDisposable
        {
            readonly FxLayer layer = new FxLayer();
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
            readonly long t0 = Stopwatch.GetTimestamp();
            ListView list; Form form; string id; Mode mode; int total, topIndex, scrollX; ListViewItem firstItem;
            readonly List<Row> rows = new List<Row>();
            Rectangle clip; Point origin; int[] widths; Font font; double k = 1; bool done; double p;
            internal Run(ListView list, string id, int[] news, int[] from, Mode mode)
            {
                try { Setup(list, id, news, from, mode); } catch { Dispose(); throw; }
            }
            void Setup(ListView list, string id, int[] news, int[] from, Mode mode)
            {
                this.list = list; this.id = id; this.mode = mode; form = list.FindForm();
                total = Fx.Ms(mode == Mode.Right ? RightMs : mode == Mode.Below ? BelowMs : DropMs);
                topIndex = list.TopItem == null ? 0 : list.TopItem.Index;
                scrollX = list.Items.Count > 0 ? list.Items[0].Bounds.X : 0; firstItem = list.Items.Count > 0 ? list.Items[0] : null;
                origin = list.PointToScreen(Point.Empty); k = MultiMon.ScaleAt(origin);
                int head = 0; RECT hr;
                IntPtr hh = SendMessage(list.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero);   // LVM_GETHEADER
                if (hh != IntPtr.Zero && GetWindowRect(hh, out hr)) head = hr.B - hr.T;
                clip = new Rectangle(origin.X, origin.Y + head, list.ClientSize.Width, Math.Max(0, list.ClientSize.Height - head));
                widths = new int[list.Columns.Count]; for (int c = 0; c < widths.Length; c++) widths[c] = list.Columns[c].Width;
                font = (Font)list.Font.Clone();
                var mine = new HashSet<int>(news);
                for (int j = 0; j < news.Length; j++)
                {
                    int i = news[j]; if (i < 0 || i >= list.Items.Count) continue;
                    int o = mode == Mode.Below && from != null && j < from.Length && from[j] >= 0 && from[j] < list.Items.Count ? from[j] : i;
                    AddRow(i, o, true, mode == Mode.Right);
                }
                if (mode == Mode.Drop)
                    for (int i = 0; i < list.Items.Count; i++)
                        if (!mine.Contains(i) && i > news.Max()) AddRow(i, i - 1, false, false);   // 아래 줄은 한 칸씩 밀려 내려와요
                layer.Hide();
            }
            void AddRow(int i, int o, bool isMine, bool slideX)
            {
                Rectangle to = list.Items[i].Bounds;
                float fromTop = origin.Y + to.Y;
                if (mode == Mode.Below) fromTop = origin.Y + list.Items[Math.Max(0, Math.Min(o, list.Items.Count - 1))].Bounds.Y;   // 원래 줄 자리에서 나와요
                else if (mode == Mode.Drop) fromTop = origin.Y + to.Y - to.Height;                                                   // 한 줄 위에서 내려와요
                var a = new Rectangle(origin.X + to.X, origin.Y + to.Y, to.Width, to.Height);
                var b = new Rectangle(origin.X + to.X, (int)fromTop, to.Width, to.Height);
                if (!clip.IntersectsWith(a) && !clip.IntersectsWith(b)) return;
                var row = new Row { FromTop = fromTop, ToTop = origin.Y + to.Y, X = origin.X + to.X, FromX = origin.X + to.X + (slideX ? Math.Min(to.Width, (int)(260 * k)) : 0), Mine = isMine, H = to.Height, W = to.Width };
                ListViewItem it = list.Items[i]; row.Cells = new string[it.SubItems.Count];
                for (int c = 0; c < row.Cells.Length; c++) row.Cells[c] = it.SubItems[c].Text;
                rows.Add(row);
            }
            internal int MovingCount { get { return rows.Count; } }
            internal bool Safe { get { return layer.Safe; } }
            internal bool TimerOn { get { return !done && tick.Enabled; } }
            internal double Progress { get { return p; } }
            double Elapsed { get { return (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; } }
            internal void Go() { tick.Tick += delegate { Step(); }; tick.Start(); Step(); }

            void Step()
            {
                if (done) return;
                double e = Elapsed;
                bool gone = list.IsDisposed || !list.IsHandleCreated || !list.Visible || form == null || form.IsDisposed || !form.Visible || form.WindowState == FormWindowState.Minimized
                    || (list.TopItem == null ? 0 : list.TopItem.Index) != topIndex || list.PointToScreen(Point.Empty) != origin
                    || list.Items.Count == 0 || !object.ReferenceEquals(list.Items[0], firstItem) || list.Items[0].Bounds.X != scrollX;
                if (e >= total || !Fx.On(id) || gone) { Finish(); return; }
                p = e / total;
                try { Paint((float)p); }
                catch (Exception ex) { Store.Log("줄 들어옴 그리기 " + ex.Message); Finish(); }
            }

            void Paint(float t)
            {
                float f = Fx.Ease(Math.Min(1f, t / 0.85f));
                float alpha = t < 0.75f ? 1f : Math.Max(0f, 1f - (t - 0.75f) / 0.25f);
                Rectangle area = clip; if (area.Width < 1 || area.Height < 1) { Finish(); return; }
                layer.Draw(area, delegate(Graphics g)
                {
                    using (var tmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb))
                    {
                        tmp.SetResolution(96, 96);
                        using (Graphics tg = Graphics.FromImage(tmp))
                        {
                            tg.SmoothingMode = SmoothingMode.AntiAlias; tg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                            tg.TranslateTransform(-area.X, -area.Y);
                            Content(tg, f);
                        }
                        using (var ia = new ImageAttributes())
                        {
                            ia.SetColorMatrix(new ColorMatrix { Matrix33 = alpha });
                            g.DrawImage(tmp, new Rectangle(area.X, area.Y, area.Width, area.Height), 0, 0, area.Width, area.Height, GraphicsUnit.Pixel, ia);
                        }
                    }
                });
            }

            void Content(Graphics g, float f)
            {
                g.SetClip(clip);
                using (var back = new SolidBrush(list.BackColor))
                    foreach (Row r in rows) { g.FillRectangle(back, r.X, r.FromTop, r.W, r.H); g.FillRectangle(back, r.X, r.ToTop, r.W, r.H); }
                foreach (Row r in rows.Where(x => !x.Mine)) DrawRow(g, r, f);
                foreach (Row r in rows.Where(x => x.Mine)) DrawRow(g, r, f);
            }

            void DrawRow(Graphics g, Row r, float f)
            {
                float y = r.FromTop + (r.ToTop - r.FromTop) * f, x0 = r.FromX + (r.X - r.FromX) * f;
                var box = new RectangleF(x0, y, r.W, r.H);
                using (var back = new SolidBrush(list.BackColor)) g.FillRectangle(back, box);
                if (r.Mine)
                {
                    using (var tint = new SolidBrush(Color.FromArgb(46, Fx.Ink))) g.FillRectangle(tint, box);
                    using (var pen = new Pen(Fx.Ink, (float)(1.6 * k))) g.DrawRectangle(pen, box.X + 0.8f, box.Y + 0.8f, box.Width - 1.6f, box.Height - 1.6f);
                }
                float x = x0;
                using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                using (var ink = new SolidBrush(list.ForeColor))
                    for (int c = 0; c < r.Cells.Length && c < widths.Length; c++)
                    {
                        var cell = new RectangleF(x + (float)(6 * k), y, Math.Max(1, widths[c] - (float)(8 * k)), r.H);
                        g.DrawString(r.Cells[c], font, ink, cell, sf);
                        x += widths[c];
                    }
            }

            internal void Finish()
            {
                if (done) return;
                done = true; tick.Stop();
                if (cur == this) cur = null;
                Dispose();
            }
            public void Dispose()
            {
                try { tick.Dispose(); } catch { }
                try { layer.Close(); layer.Dispose(); } catch { }
                try { if (font != null) font.Dispose(); } catch { }
            }
        }
    }

    // ───────────────────────── 매크로 ─────────────────────────

    // M8-1 클릭 기록 번호: 녹화 중 누른 자리에서 큰 원이 점 크기로 오므라들며 번호가 찍혀요(0.30초). 번호 점 자체는 그대로 남아요.
    internal static class ClickMarkFx
    {
        internal const int Ms = 300;
        internal static bool Play(Point p, int num, double scale)
        {
            int r = ClickDots.Radius(scale), box = (int)Math.Ceiling(r * 4.4) + 12;
            var area = new Rectangle(p.X - box / 2, p.Y - box / 2, box, box);
            return Fx8Run.Start("clickmark", Ms, 0, delegate(float t) { return new[] { area }; },
                delegate(Graphics g, float t, float fade) { Draw(g, p, num, r, t, fade); }, null, false) != null;
        }
        internal static void Draw(Graphics g, Point c, int num, int r, float t, float fade)
        {
            float f = Fx.Ease(t), ring = r * (3.3f - 2.3f * f);
            using (var halo = new Pen(Fx8.A(Color.White, 0.85f * fade), 5f)) g.DrawEllipse(halo, c.X - ring, c.Y - ring, 2 * ring, 2 * ring);
            using (var pen = new Pen(Fx8.A(Fx.Ink, fade), 3f)) g.DrawEllipse(pen, c.X - ring, c.Y - ring, 2 * ring, 2 * ring);
            float dot = r * (0.45f + 0.55f * Fx8.Clamp((f - 0.3f) / 0.7f));
            using (var fill = new SolidBrush(Fx8.A(Fx.Ink, fade * Fx8.Clamp(f * 1.6f)))) g.FillEllipse(fill, c.X - dot, c.Y - dot, 2 * dot, 2 * dot);
            string s = num.ToString(CultureInfo.InvariantCulture);
            float px = (float)((s.Length >= 3 ? 7.5 : s.Length == 2 ? 9 : 10.5) * 4.0 / 3.0 * r / 13.0);
            using (var font = new Font("Malgun Gothic", Math.Max(6f, px), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var ink = new SolidBrush(Fx8.A(Color.White, fade * Fx8.Clamp(f * 1.6f))))
                g.DrawString(s, font, ink, new RectangleF(c.X - r, c.Y - r + 0.5f, 2 * r, 2 * r), sf);
        }
    }

    // M8-3 단축키 겹침 흔들림: 이미 다른 기능이 쓰는 키면 키 칸이 좌우로 살짝 흔들려요(0.32초).
    internal static class KeyShakeFx
    {
        internal const int Ms = 320;
        // t: 0..1 → 가로로 움직일 거리(픽셀). 점점 잦아들어요
        internal static float Offset(float t, float k)
        {
            t = Fx8.Clamp(t);
            return (float)(Math.Sin(t * Math.PI * 6.0) * (1.0 - t) * 7.0 * k);
        }
    }

    // M8-4 재생 전 3초: 미리 보기 창 아래 막대가 '남은 초'가 줄 때마다 한 칸(3분의 1)씩 줄어요(0.30초).
    internal sealed class CountBar : Control
    {
        internal const int Ms = 300;
        readonly int total; float shown, from, to; internal int Left_;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
        long t0;
        internal CountBar(int seconds)
        {
            total = Math.Max(1, seconds); Left_ = total; shown = 1f; DoubleBuffered = true; Height = 12;
            tick.Tick += delegate { Tock(); };
        }
        internal float Shown { get { return shown; } }
        internal bool TimerOn { get { return tick.Enabled; } }
        // 남은 초가 바뀌었을 때(화면 스레드). 이 막대는 매크로가 '시작되기 전'에 떠서 Anim(재생 중이면 바로 끝 모양)을 안 쓰고 자기 타이머를 써요.
        internal void SetLeft(int left)
        {
            Left_ = Math.Max(0, Math.Min(total, left));
            from = shown; to = Left_ / (float)total;
            if (!Motion.On("countbar") || !IsHandleCreated) { shown = to; tick.Stop(); Invalidate(); return; }
            t0 = Stopwatch.GetTimestamp(); tick.Start();
        }
        void Tock()
        {
            float t = (float)((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency / Fx.Ms(Ms));
            if (t >= 1f || !Motion.On("countbar")) { shown = to; tick.Stop(); }
            else shown = from + (to - from) * Fx.Ease(t);
            Invalidate();
        }
        protected override void Dispose(bool disposing) { if (disposing) tick.Dispose(); base.Dispose(disposing); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Theme.Header);
            int gap = 3; float seg = (Width - gap * (total + 1)) / (float)total;
            for (int i = 0; i < total; i++)
            {
                float x = gap + i * (seg + gap);
                using (var back = new SolidBrush(Color.FromArgb(70, 255, 255, 255))) g.FillRectangle(back, x, 3, seg, Height - 6);
                float part = Math.Max(0f, Math.Min(1f, shown * total - i));
                if (part > 0f) using (var fill = new SolidBrush(Color.White)) g.FillRectangle(fill, x, 3, seg * part, Height - 6);
            }
        }
    }

    // M8-5 비상 정지: Esc 나 멈춤 단축키로 매크로를 멈추면 막대 자리에서 빨간 정지 네모가 커지고 '몇 번째 동작에서 멈췄는지'가 보여요(0.30초 + 1.9초 남김).
    internal static class StopMarkFx
    {
        internal const int Ms = 300, Hold = 1900;
        internal static string Text(int step) { return step > 0 ? "멈췄어요 · " + step + "번째 동작에서" : "멈췄어요"; }
        internal static bool Play(Rectangle bar, int step)
        {
            var area = Rectangle.Inflate(bar, 6, 6);
            return Fx8Run.Start("stopmark", Ms, Hold, delegate(float t) { return new[] { area }; },
                delegate(Graphics g, float t, float fade) { Draw(g, bar, step, t, fade); }, null, true) != null;
        }
        internal static void Draw(Graphics g, Rectangle bar, int step, float t, float fade)
        {
            float k = Math.Max(1f, bar.Height / 56f);
            using (var path = Fx8.RoundRect(bar, bar.Height))
            {
                using (var back = new SolidBrush(Fx8.A(Theme.Header, fade))) g.FillPath(back, path);
                using (var rim = new Pen(Fx8.A(Color.White, 0.35f * fade), 1.5f)) g.DrawPath(rim, path);
            }
            float side = 22f * k * Fx8.Back(t), cx = bar.Left + 14 * k + 16 * k, cy = bar.Top + bar.Height / 2f;
            using (var red = new SolidBrush(Fx8.A(RecordingBar.Red, fade))) g.FillRectangle(red, cx - side / 2f, cy - side / 2f, side, side);
            using (var font = Theme.Bold(12f * Math.Min(1.4f, k)))
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
            using (var ink = new SolidBrush(Fx8.A(Color.White, fade)))
                g.DrawString(Text(step), font, ink, new RectangleF(bar.Left + 14 * k + 40 * k, bar.Top, bar.Width - 60 * k, bar.Height), sf);
        }
    }

    // M8-6 실행 결과 요약: 매크로가 끝나면 막대 아래에 성공·건너뜀·실패 막대가 각자 길이만큼 차올라요(0.44초 + 2.4초 남김). 숫자와 글자는 처음부터 보여요.
    internal static class ResultBarsFx
    {
        internal const int Ms = 440, Hold = 2400;
        internal static readonly Color Good = Color.FromArgb(76, 190, 116), Skip = Color.FromArgb(236, 178, 62), Bad = Color.FromArgb(240, 98, 90);
        internal static Rectangle Where(Rectangle bar) { return new Rectangle(bar.Left, bar.Bottom + 8, bar.Width, 88); }
        internal static bool Play(Rectangle bar, int ok, int skip, int fail)
        {
            if (ok + skip + fail <= 0) return false;
            Rectangle area = Where(bar);
            return Fx8Run.Start("resultbars", Ms, Hold, delegate(float t) { return new[] { area }; },
                delegate(Graphics g, float t, float fade) { Draw(g, area, ok, skip, fail, t, fade); }, null, true) != null;
        }
        internal static void Draw(Graphics g, Rectangle r, int ok, int skip, int fail, float t, float fade)
        {
            float k = Math.Max(1f, r.Height / 88f), f = Fx.Ease(t);
            using (var path = Fx8.RoundRect(r, 18 * k))
            {
                using (var back = new SolidBrush(Fx8.A(Theme.Header, fade))) g.FillPath(back, path);
                using (var rim = new Pen(Fx8.A(Color.White, 0.30f * fade), 1.5f)) g.DrawPath(rim, path);
            }
            int total = Math.Max(1, ok + skip + fail);
            string[] names = { "성공", "건너뜀", "실패" }; int[] counts = { ok, skip, fail }; Color[] cols = { Good, Skip, Bad };
            float rowH = (r.Height - 16 * k) / 3f, left = r.Left + 18 * k, labelW = 64 * k, numW = 52 * k;
            float barL = left + labelW, barW = r.Width - 36 * k - labelW - numW;
            using (var font = Theme.Font(10.5f * Math.Min(1.4f, k)))
            using (var sfL = new StringFormat { LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var sfR = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var ink = new SolidBrush(Fx8.A(Color.White, fade)))
                for (int i = 0; i < 3; i++)
                {
                    float y = r.Top + 8 * k + i * rowH;
                    g.DrawString(names[i], font, ink, new RectangleF(left, y, labelW, rowH), sfL);
                    var track = new RectangleF(barL, y + rowH / 2f - 4 * k, barW, 8 * k);
                    using (var tb = new SolidBrush(Color.FromArgb((int)(60 * fade), 255, 255, 255))) g.FillRectangle(tb, track);
                    float len = counts[i] <= 0 ? 0f : Math.Max(6f * k, barW * counts[i] / total) * f;
                    if (len > 0.5f) using (var fb = new SolidBrush(Fx8.A(cols[i], fade))) g.FillRectangle(fb, track.X, track.Y, Math.Min(barW, len), track.Height);
                    g.DrawString(counts[i] + "개", font, ink, new RectangleF(r.Right - 18 * k - numW, y, numW, rowH), sfR);
                }
        }
    }

    // M8-8 예약 시계: 예약 시각을 정하면 작은 시계의 시침·분침이 그 시각까지 돌아가요(0.40초).
    internal sealed class SchedClock : Control
    {
        internal const int Ms = 400;
        float hourDeg, minDeg;
        internal float HourDeg { get { return hourDeg; } }
        internal float MinuteDeg { get { return minDeg; } }
        internal SchedClock() { DoubleBuffered = true; Size = new Size(40, 40); SetStyle(ControlStyles.SupportsTransparentBackColor, true); BackColor = Color.Transparent; }
        internal static float HourTarget(int h, int m) { return (h % 12) * 30f + m * 0.5f; }
        internal static float MinuteTarget(int m) { return m * 6f; }
        // 처음 놓을 때나 효과를 못 쓸 때는 바로 그 시각으로(animate=false)
        internal void SetTime(int h, int m, bool animate)
        {
            float th = HourTarget(h, m), tm = MinuteTarget(m);
            if (!animate) { hourDeg = th; minDeg = tm; Invalidate(); return; }
            float h0 = hourDeg, m0 = minDeg;
            float h1 = th, m1 = tm;
            while (h1 < h0) h1 += 360f; while (m1 < m0) m1 += 360f;   // 시계 방향으로만 돌아가요
            Anim.Run(this, "schedclock", Ms, delegate(float t)
            {
                hourDeg = (h0 + (h1 - h0) * t) % 360f; minDeg = (m0 + (m1 - m0) * t) % 360f; Invalidate();
            });
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(Width, Height) - 4, cx = Width / 2f, cy = Height / 2f, r = s / 2f;
            using (var face = new SolidBrush(Theme.Panel)) g.FillEllipse(face, cx - r, cy - r, s, s);
            using (var rim = new Pen(Theme.Accent, 2f)) g.DrawEllipse(rim, cx - r, cy - r, s, s);
            using (var tick = new Pen(Theme.Sub, 1f))
                for (int i = 0; i < 12; i += 3) { double a = i * Math.PI / 6; g.DrawLine(tick, cx + (float)Math.Sin(a) * (r - 4), cy - (float)Math.Cos(a) * (r - 4), cx + (float)Math.Sin(a) * (r - 1.5f), cy - (float)Math.Cos(a) * (r - 1.5f)); }
            using (var hp = new Pen(Theme.Ink, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var mp = new Pen(Theme.AccentText, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                double ha = hourDeg * Math.PI / 180, ma = minDeg * Math.PI / 180;
                g.DrawLine(hp, cx, cy, cx + (float)Math.Sin(ha) * r * 0.5f, cy - (float)Math.Cos(ha) * r * 0.5f);
                g.DrawLine(mp, cx, cy, cx + (float)Math.Sin(ma) * r * 0.78f, cy - (float)Math.Cos(ma) * r * 0.78f);
            }
            using (var dot = new SolidBrush(Theme.Ink)) g.FillEllipse(dot, cx - 2, cy - 2, 4, 4);
        }
    }
}
