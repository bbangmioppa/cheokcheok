// 🔢 클릭 번호 점 (2026-12-03)
// 매크로를 녹화하는 동안 누른 자리마다 점 + 순서 번호(= 매크로 목록의 동작 번호)를 보여 줘요. 녹화가 끝나면 사라져요.
// 저장한 매크로는 '클릭 위치 보기'로 같은 점을 잠깐 볼 수 있어요.
// · 마우스가 그대로 통과(WS_EX_TRANSPARENT) · 앞으로 안 나오고 포커스도 안 뺏음(NOACTIVATE)
// · 캡처·그림 찾기에 안 찍힘(WDA_EXCLUDEFROMCAPTURE · 못 믿는 Windows·GIF 녹화는 찍는 동안 숨김)
// · 좌표는 녹화 좌표(실제 화면 픽셀) 그대로
// 12/3 마무리(검토 반영):
// · 모니터마다 작은 점 창(Pane) 하나 → 비트맵은 그 모니터 안, 그중 점이 있는 곳만(면적 상한 MaxPixels) · 어느 화면에도 없는 좌표는 안 그림
// · 녹화 중 여러 번 누르면 30ms 묶어서, 바뀐 모니터 창만 다시 그림
// · 배율은 그 모니터에 놓인 점 창의 배율(GetDpiForWindow · 모니터별 배율 권장 API)로, 점·글자 크기는 화면 픽셀 기준
// · 캡처가 겹치면 마지막 캡처가 끝날 때 다시 보임(Out 숫자 세기)
// · 바깥 어두운 1px 테두리(파란 버튼 위에서도 보이게)
// 12/3 마무리 2차: 점이 0개여도 '찍는 중'을 세고, 숨김 판단은 실제 점 창(Pane)마다 · 터무니없는 좌표는 먼저 버림 · 그리기에 실패하면 점만 치우고 녹화는 계속
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class ClickDots
    {
        internal const string SettingKey = "매크로클릭번호";
        internal static bool Enabled { get { return Store.GetBool(SettingKey, true); } }
        internal const long MaxPixels = 3840L * 2160L;   // 점 창 하나의 비트맵 면적 상한(4K 한 화면 · 약 33MB)

        internal sealed class Dot
        {
            internal Point P;          // 화면 픽셀(녹화 좌표 그대로)
            internal int Num;          // 매크로 목록의 동작 번호(1부터)
            internal bool Right, Double, Middle;
            internal double Scale = 1; // 그 자리 모니터 배율(1 = 100%)
            internal int Time;         // 녹화 때 누른 시각(두 번 클릭 알아보기)
        }

        // 이보다 먼 좌표는 어떤 화면에도 없는 값(망가졌거나 가져온 매크로) → 계산하기 전에 버려요(숫자 넘침 막기)
        internal const int Reach = 200000;
        internal static bool Sane(Point p) { return p.X >= -Reach && p.X <= Reach && p.Y >= -Reach && p.Y <= Reach; }

        // ── 모양 계산(화면 없이 시험) ──
        internal static int Radius(double scale) { return (int)Math.Round(13 * Math.Max(1.0, scale)); }
        internal static Rectangle DotRect(Dot d)
        {
            double s = Math.Max(1.0, d.Scale);
            int r = Radius(d.Scale) + (d.Double ? (int)Math.Round(5 * d.Scale) : 0) + (int)Math.Ceiling(3 * s) + 1;   // 그림자·바깥 테두리 자리까지
            return new Rectangle(d.P.X - r, d.P.Y - r, r * 2, r * 2);
        }
        internal static Rectangle Union(IEnumerable<Dot> dots)
        {
            Rectangle u = Rectangle.Empty;
            foreach (Dot d in dots) u = u.IsEmpty ? DotRect(d) : Rectangle.Union(u, DotRect(d));
            return u;
        }

        // 모니터별로 나누기: 점 가운데가 들어 있는 화면에만. 어느 화면에도 없는 좌표(예전 배치·가져온 매크로)는 빼요.
        internal static Dictionary<Rectangle, List<Dot>> SplitByScreen(IEnumerable<Dot> dots, IList<Rectangle> screens)
        {
            var res = new Dictionary<Rectangle, List<Dot>>();
            foreach (Dot d in dots)
            {
                Rectangle m = Rectangle.Empty;
                foreach (Rectangle b in screens) if (b.Contains(d.P)) { m = b; break; }
                if (m.IsEmpty) continue;
                List<Dot> l;
                if (!res.TryGetValue(m, out l)) res[m] = l = new List<Dot>();
                l.Add(d);
            }
            return res;
        }

        // 한 모니터에 그릴 점 고르기: 최근 점부터, 화면 안쪽만, 합친 넓이가 상한을 넘지 않을 때까지(오래된 점이 빠짐)
        internal static List<Dot> Fit(IList<Dot> dots, Rectangle monitor, long maxPixels, out Rectangle area)
        {
            var use = new List<Dot>();
            area = Rectangle.Empty;
            for (int i = dots.Count - 1; i >= 0; i--)
            {
                Rectangle r = Rectangle.Intersect(DotRect(dots[i]), monitor);
                if (r.Width <= 0 || r.Height <= 0) continue;
                Rectangle u = area.IsEmpty ? r : Rectangle.Union(area, r);
                if ((long)u.Width * u.Height > maxPixels) break;
                area = u; use.Add(dots[i]);
            }
            use.Reverse();
            return use;
        }

        // 저장한 매크로에서 점 만들기(번호 = 목록 번호 i+1). 지금 커서 자리에서 누르는 동작은 자리가 없어 빼요.
        internal static List<Dot> FromSteps(IList<MacroStep> steps, Func<Point, double> scaleAt)
        {
            var dots = new List<Dot>();
            Dot lastLeft = null; int sinceLast = int.MaxValue;
            for (int i = 0; i < steps.Count; i++)
            {
                MacroStep s = steps[i];
                if (sinceLast != int.MaxValue) sinceLast += Math.Max(0, s.Wait);
                if (s.IsKey || s.Text != null || s.IsChord || s.Act == "wait" || s.Act == "word") continue;
                bool down = s.Act == "ldown" || s.Act == "rdown" || s.Act == "mdown";
                bool click = s.IsClick;
                if (!down && !click) continue;
                if (click && s.AtCursor) continue;
                var p = new Point(s.X, s.Y);
                if (!Sane(p)) continue;
                // 녹화된 두 번 클릭(누름·뗌·누름·뗌이 짧은 사이에 같은 자리): 앞 점을 '두 번'으로
                if (s.Act == "ldown" && lastLeft != null && sinceLast <= SystemInformation.DoubleClickTime && Near(lastLeft.P, p))
                {
                    lastLeft.Double = true; lastLeft = null; sinceLast = int.MaxValue;
                    continue;
                }
                var d = new Dot { P = p, Num = i + 1, Scale = scaleAt(p),
                    Right = s.Act == "rdown" || s.IsRightClick, Middle = s.Act == "mdown" || s.Act == "mclick", Double = s.IsDoubleClick };
                dots.Add(d);
                if (s.Act == "ldown") { lastLeft = d; sinceLast = 0; } else { lastLeft = null; sinceLast = int.MaxValue; }
            }
            return dots;
        }
        internal static bool Near(Point a, Point b)
        {
            Size z = SystemInformation.DoubleClickSize;
            return Math.Abs((long)a.X - b.X) <= Math.Max(4, z.Width) && Math.Abs((long)a.Y - b.Y) <= Math.Max(4, z.Height);
        }

        // ── 녹화 중 번호 세기 ──
        // 녹화가 끝날 때 '시작 단축키를 떼는 동작(누름 없이 뗌만)'은 목록에서 빠져요. 그만큼 미리 빼고 세야 번호가 목록과 같아요.
        internal sealed class LiveCounter
        {
            readonly HashSet<int> seenDown = new HashSet<int>();
            int skipped;
            internal void Key(int vk, bool up) { if (up) { if (!seenDown.Contains(vk)) skipped++; } else seenDown.Add(vk); }
            internal int NumberOf(int recCount) { return recCount - skipped; }   // 방금 넣은 동작의 목록 번호
        }

        // ── 찍는 동안 숨기기(모든 화면 찍기가 이 길을 지나요) ──
        // 캡처 제외(WDA 0x11)는 Windows 10 2004(빌드 19041)부터 믿어요. 그 아래이거나 제외가 안 걸렸으면 찍는 동안 숨겨요.
        // GIF 녹화처럼 always=true 면 늘 숨겨요(녹화 구간 전체). 캡처가 겹치면 마지막 것이 끝날 때 다시 보여요.
        static readonly List<Overlay> open = new List<Overlay>();
        static readonly object shootLock = new object();
        static int shooting, forced;
        internal static int Shooting { get { lock (shootLock) return shooting; } }   // 점검용

        [StructLayout(LayoutKind.Sequential)]
        struct OsInfo { public int Size, Major, Minor, Build, Platform; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Csd; }
        [DllImport("ntdll.dll")] static extern int RtlGetVersion(ref OsInfo info);
        static int windowsBuild = -1;
        internal static int WindowsBuild
        {
            get
            {
                if (windowsBuild < 0)
                {
                    try { var v = new OsInfo { Size = Marshal.SizeOf(typeof(OsInfo)) }; windowsBuild = RtlGetVersion(ref v) == 0 ? (v.Major > 10 ? 99999 : v.Major == 10 ? v.Build : 0) : 0; }
                    catch { windowsBuild = 0; }
                }
                return windowsBuild;
            }
        }
        internal static bool? TrustOverride;   // 점검용(예전 Windows 흉내)
        internal static bool CaptureExclusionTrusted { get { return TrustOverride ?? WindowsBuild >= 19041; } }

        internal static ShootScope Out() { return Out(false); }
        internal static ShootScope Out(bool always)
        {
            // 점이 하나도 없어도 늘 세요: 찍는 도중에 새로 생기는 점 창이 '지금 찍는 중'인 걸 알아야 해요
            lock (shootLock) { shooting++; if (always) forced++; }
            Overlay[] all;
            lock (open) all = open.ToArray();
            bool changed = false;
            // 기다림 상한은 창 전체를 합쳐 ClearWaitMs(창마다 1초씩 늘어나지 않게) · 못 확인한 창은 한 번 더 차례를 넣어 확인
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var unsure = new List<Overlay>();
            foreach (Overlay o in all)
            {
                int r = o.ApplyShooting(Remaining(clock));
                if (r == Overlay.Changed) changed = true;
                else if (r == Overlay.Unconfirmed) unsure.Add(o);
            }
            if (unsure.Count > 0)
            {
                // 앞서 넣은 차례가 먼저 처리되니, 두 번째 차례가 끝났다는 건 숨김 적용까지 끝났다는 뜻이에요
                changed = true;
                // 다시 확인도 창 전체를 합쳐 한 번의 상한(남은 시간, 적어도 RetryWaitMs) — 창마다 0.5초씩 늘지 않게
                int retryUntil = Math.Max((int)clock.ElapsedMilliseconds + RetryWaitMs, ClearWaitMs);
                var still = new List<Overlay>();
                foreach (Overlay o in unsure) if (o.ApplyShooting(Math.Max(1, retryUntil - (int)clock.ElapsedMilliseconds)) == Overlay.Unconfirmed) still.Add(o);
                unsure = still;
            }
            if (changed) System.Threading.Thread.Sleep(40);   // 화면에서 실제로 지워질 틈(처음 숨길 때만)
            return new ShootScope(always, unsure.Count == 0);
        }
        static int Remaining(System.Diagnostics.Stopwatch clock) { return Math.Max(1, ClearWaitMs - (int)clock.ElapsedMilliseconds); }
        const int RetryWaitMs = 500;   // 다시 확인할 때 최소 기다림

        // 점 숨김을 확인 못 한 채 찍으려 할 때(배경 캡처) — 부르는 쪽은 이 장면을 건너뛰어요
        internal sealed class NotHiddenException : Exception
        {
            internal NotHiddenException() : base("클릭 점 숨김을 확인 못 해서 이번 장면은 건너뜀") { }
        }
        // 이 창이 지금 숨어야 하나(인자 = 그 창에 캡처 제외가 실제로 걸렸는지)
        static bool HideWhileShooting(bool excludedFromCapture)
        {
            lock (shootLock) return shooting > 0 && (forced > 0 || !excludedFromCapture || !CaptureExclusionTrusted);
        }
        internal sealed class ShootScope : IDisposable
        {
            readonly bool always; bool done;
            // true = 모든 점 창이 '숨김 적용됨' 또는 '원래 안전함'을 확인함 · false = UI 가 제때 답하지 않아 숨었는지 모름
            internal readonly bool Confirmed;
            internal ShootScope(bool a, bool confirmed) { always = a; Confirmed = confirmed; }
            public void Dispose()
            {
                lock (shootLock) { if (done) return; done = true; shooting--; if (always) forced--; }
                Overlay[] all;
                lock (open) all = open.ToArray();
                foreach (Overlay o in all) o.ApplyShooting(0);
            }
        }
        const int ClearWaitMs = 1000;   // 찍기 전에 점 창이 지워지길 배경 스레드가 기다리는 가장 긴 시간
        internal static void CloseAll() { Overlay[] all; lock (open) all = open.ToArray(); foreach (Overlay o in all) { try { o.Close(); o.Dispose(); } catch { } } }

        // ── 점 창 공통(마우스 통과·포커스 안 뺏음·캡처 제외) ──
        internal class DotWindow : Form
        {
            internal const int WsExStyles = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST;
            [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
            [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hWnd, int cmd);
            const uint WDA_EXCLUDEFROMCAPTURE = 0x11;
            protected bool excluded;
            bool shown;
            internal DotWindow()
            {
                FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
                StartPosition = FormStartPosition.Manual; Bounds = new Rectangle(-32000, -32000, 1, 1); MinimumSize = new Size(1, 1);
                Text = "척척 클릭 번호";
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { var cp = base.CreateParams; cp.ExStyle |= WsExStyles; return cp; } }
            protected override void WndProc(ref Message m)
            {
                const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3, WM_NCHITTEST = 0x84, HTTRANSPARENT = -1;
                if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
                if (m.Msg == WM_NCHITTEST) { m.Result = (IntPtr)HTTRANSPARENT; return; }
                if (m.Msg == 0x02E0) { OnDpiChanged(); m.Result = IntPtr.Zero; return; }   // WM_DPICHANGED: 크기는 우리가 정해요
                base.WndProc(ref m);
                if (m.Msg == 0x0024) { Marshal.WriteInt32(m.LParam, 24, 1); Marshal.WriteInt32(m.LParam, 28, 1); }   // 최소 크기 1
            }
            protected virtual void OnDpiChanged() { }
            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                try { excluded = SetWindowDisplayAffinity(Handle, WDA_EXCLUDEFROMCAPTURE); } catch { excluded = false; }
            }
            internal bool ExcludedFromCapture { get { return excluded; } }
            internal bool Shown { get { return shown; } }
            protected void ShowNoActivate(bool show) { if (!IsHandleCreated || shown == show) return; shown = show; ShowWindow(Handle, show ? 4 : 0); }   // 4 = SW_SHOWNOACTIVATE · 0 = SW_HIDE
        }

        // ── 모니터 하나의 점 창 ──
        internal sealed class Pane : DotWindow
        {
            readonly Overlay owner;
            internal Rectangle Monitor;
            internal Rectangle Area;
            internal int Drawn;
            bool placed;
            internal bool HiddenForShot;   // 지금 찍는 중이라 숨겨 둠(이 창의 캡처 제외 결과로 판단)
            [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
            internal Pane(Overlay o) { owner = o; }
            protected override void OnDpiChanged() { owner.MarkDirty(Monitor); owner.ScheduleRedraw(); }
            // 그 모니터에 놓인 이 창의 배율(모니터별 배율에서 권장하는 GetDpiForWindow) · 아직 못 놓았거나 못 읽으면 0
            internal double WindowScale
            {
                get
                {
                    if (!placed || !IsHandleCreated) return 0;
                    try { uint dpi = GetDpiForWindow(Handle); return dpi >= 48 ? dpi / 96.0 : 0; } catch { return 0; }   // Windows 10 1607 아래엔 없음
                }
            }
            internal void Draw(IList<Dot> all)
            {
                double ws = WindowScale;
                if (ws > 0) foreach (Dot d in all) d.Scale = ws;
                Rectangle u;
                List<Dot> use = Fit(all, Monitor, MaxPixels, out u);
                Area = u; Drawn = use.Count;
                if (use.Count == 0) { ShowNoActivate(false); return; }
                if (!IsHandleCreated) CreateHandle();
                using (var bmp = new Bitmap(u.Width, u.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
                {
                    bmp.SetResolution(96, 96);   // 글자·선은 화면 픽셀 기준(비트맵 DPI 로 한 번 더 커지지 않게)
                    using (Graphics g = Graphics.FromImage(bmp)) Overlay.Paint(g, u.Location, use);
                    Push(bmp, u.Location);
                }
                bool first = !placed; placed = true;
                HiddenForShot = HideWhileShooting(ExcludedFromCapture);   // 창을 만든 뒤라 이 창의 캡처 제외 결과를 알아요
                ShowNoActivate(!HiddenForShot);
                // 처음 놓은 뒤 그 모니터의 실제 배율이 녹화 때 값과 다르면 한 번 더 그림
                if (first) { double now = WindowScale; if (now > 0 && Math.Abs(now - (ws > 0 ? ws : all[0].Scale)) > 0.01) { owner.MarkDirty(Monitor); owner.ScheduleRedraw(); } }
            }
            internal void SetVisible(bool on) { ShowNoActivate(on && Drawn > 0); }
            void Push(Bitmap bmp, Point at)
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
                    Native.BLEND bl = new Native.BLEND { Op = 0, Flags = 0, Alpha = 255, Format = 1 };
                    // Windows 가 거절하면 점이 빠지거나 옛 그림이 남으니, 아래에서 정리한 뒤 '그리기 실패'로 보내요
                    if (!Native.UpdateLayeredWindow(Handle, screenDc, ref pos, ref size, memDc, ref src, 0, ref bl, 2))
                        throw new InvalidOperationException("Windows 가 점 그리기를 거절했어요 (" + Marshal.GetLastWin32Error() + ")");
                }
                finally
                {
                    Native.ReleaseDC(IntPtr.Zero, screenDc);
                    if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, oldBmp); Native.DeleteObject(hBmp); }
                    Native.DeleteDC(memDc);
                }
            }
        }

        // ── 점 묶음(관리 창 · 자기 자신은 화면에 안 그리고 모니터마다 Pane 을 둬요) ──
        internal sealed class Overlay : DotWindow
        {
            readonly List<Dot> dots = new List<Dot>();
            readonly Dictionary<Rectangle, Pane> panes = new Dictionary<Rectangle, Pane>();
            readonly HashSet<Rectangle> dirty = new HashSet<Rectangle>();
            bool allDirty, captureHidden;
            volatile Pane[] paneList = new Pane[0];   // 다른 스레드(화면 찍기)가 읽는 점 창 목록 사본
            internal Action TestFault;                // 점검용: 그리기 실패 흉내
            Rectangle area;
            System.Windows.Forms.Timer batch;
            static readonly Color left = Color.FromArgb(0, 110, 200);    // 파랑 동그라미 = 왼쪽 클릭
            static readonly Color right = Color.FromArgb(214, 96, 0);    // 주황 네모 = 오른쪽 클릭 (모양도 달라 색을 못 봐도 구분)

            internal Overlay() { lock (open) open.Add(this); }
            protected override void OnFormClosed(FormClosedEventArgs e) { lock (open) open.Remove(this); base.OnFormClosed(e); }
            protected override void Dispose(bool disposing)
            {
                lock (open) open.Remove(this);
                if (disposing)
                {
                    if (batch != null) { batch.Dispose(); batch = null; }
                    foreach (Pane p in panes.Values) { try { p.Dispose(); } catch { } }
                    panes.Clear(); paneList = new Pane[0];
                }
                base.Dispose(disposing);
            }

            internal bool Headless;   // 점검용(화면에 안 띄움)
            internal bool CaptureHidden { get { return captureHidden; } }
            internal int Count { get { return dots.Count; } }
            internal IList<Dot> Dots { get { return dots.AsReadOnly(); } }
            internal Rectangle Area { get { return area; } }
            internal int PaneCount { get { return panes.Count; } }
            internal bool AnyPaneShown { get { return panes.Values.Any(p => p.Shown); } }

            // 지금 찍는 중인지에 맞춰 숨기거나 다시 보이기. 견주고 적용하는 일은 점 창의 UI 스레드에서만 차례대로 해요
            // (배경에서 미리 견주면, UI 가 값을 적기 직전의 옛 상태를 보고 건너뛰어 점이 계속 숨을 수 있었어요).
            // 배경에서 부르면 UI 에 맡기고 waitMs 만큼만 기다려요(0 = 안 기다림 · UI 가 바빠도 서로 멈추지 않게).
            // 돌려주는 값: Changed = 바꾼 것을 확인 · Same = 바꿀 게 없음(이미 안전) · Unconfirmed = 제때 답이 없어 모름
            internal const int Same = 0, Changed = 1, Unconfirmed = -1;
            internal int ApplyShooting(int waitMs)
            {
                if (IsDisposed || !IsHandleCreated) return Same;   // 닫힌 창은 화면에 없어요
                if (!InvokeRequired) return ApplyHere() ? Changed : Same;
                bool[] changed = { false };
                try
                {
                    IAsyncResult r = BeginInvoke((Action)delegate { changed[0] = ApplyHere(); });
                    if (waitMs <= 0 || !r.AsyncWaitHandle.WaitOne(waitMs)) return Unconfirmed;
                    return changed[0] ? Changed : Same;
                }
                catch (InvalidOperationException) { return Same; }   // 그 사이 창이 닫힘
            }
            bool ApplyHere()
            {
                if (IsDisposed || !IsHandleCreated || !ShootingDiffers()) return false;
                Pane[] list = paneList;
                foreach (Pane p in list) { p.HiddenForShot = HideWhileShooting(p.ExcludedFromCapture); p.SetVisible(!p.HiddenForShot); }
                captureHidden = HiddenNow(list);
                return true;
            }
            // 바꿀 게 있나(점 창마다 따로). 점 창이 아직 없으면 관리 창 기준
            bool ShootingDiffers()
            {
                Pane[] list = paneList;
                if (list.Length == 0) return HideWhileShooting(excluded) != captureHidden;
                return list.Any(p => HideWhileShooting(p.ExcludedFromCapture) != p.HiddenForShot);
            }
            bool HiddenNow(Pane[] list) { return list.Length == 0 ? HideWhileShooting(excluded) : list.Any(p => p.HiddenForShot); }

            // 녹화 중 누를 때마다(왼쪽·오른쪽·가운데). 짧은 사이 같은 자리 왼쪽 두 번 = 앞 점을 '두 번'으로
            internal void AddPress(Point p, int num, string act, int time)
            {
                if (IsDisposed || !Sane(p)) return;
                try { Press(p, num, act, time); }
                catch (Exception e) { GiveUp(e); }
            }
            void Press(Point p, int num, string act, int time)
            {
                if (act == "ldown" && dots.Count > 0)
                {
                    Dot last = dots[dots.Count - 1];
                    if (!last.Right && !last.Middle && !last.Double && unchecked(time - last.Time) <= SystemInformation.DoubleClickTime && Near(last.P, p))
                    { last.Double = true; MarkDirtyAt(last.P); ScheduleRedraw(); return; }
                }
                dots.Add(new Dot { P = p, Num = num, Right = act == "rdown", Middle = act == "mdown", Time = time, Scale = MultiMon.ScaleAt(p) });
                MarkDirtyAt(p);
                ScheduleRedraw();
            }
            internal void SetDots(IEnumerable<Dot> list) { dots.Clear(); dots.AddRange(list.Where(d => Sane(d.P))); allDirty = true; Redraw(); }

            void MarkDirtyAt(Point p) { foreach (Rectangle b in Screens()) if (b.Contains(p)) { dirty.Add(b); return; } }
            internal void MarkDirty(Rectangle monitor) { dirty.Add(monitor); }
            static Rectangle[] Screens() { return Screen.AllScreens.Select(s => s.Bounds).ToArray(); }

            // 짧은 사이(30ms)에 여러 번 눌러도 한 번만 그림
            internal void ScheduleRedraw()
            {
                if (IsDisposed) return;
                if (Headless || !IsHandleCreated) { SafeRedraw(); return; }
                if (InvokeRequired) { try { BeginInvoke((Action)ScheduleRedraw); } catch { } return; }
                try
                {
                    if (batch == null)
                    {
                        var t = new System.Windows.Forms.Timer { Interval = 30 };
                        t.Tick += delegate { t.Stop(); SafeRedraw(); };
                        batch = t;
                    }
                    if (!batch.Enabled) batch.Start();
                }
                catch (Exception e) { GiveUp(e); }
            }
            // 나중에 예약해서 그리는 길: 실패해도 오류창을 띄우지 않고 점만 치워요
            void SafeRedraw()
            {
                try { Redraw(); }
                catch (Exception e) { GiveUp(e); }
            }
            // 점 창·타이머를 모두 정리. 매크로 녹화는 그대로 이어가요(번호 점만 사라짐)
            void GiveUp(Exception e)
            {
                Store.Log("클릭 번호 점 그리기 " + e.Message);
                try { Dispose(); } catch { }
            }

            internal void Redraw()
            {
                if (IsDisposed) return;
                if (TestFault != null) TestFault();
                area = Union(dots);
                if (Headless) { captureHidden = HideWhileShooting(excluded); dirty.Clear(); allDirty = false; return; }   // 점검: 화면에 안 띄우고 계산만
                if (!IsHandleCreated) CreateHandle();
                var byMon = SplitByScreen(dots, Screens());
                foreach (Rectangle gone in panes.Keys.Where(k => !byMon.ContainsKey(k)).ToList()) { panes[gone].Dispose(); panes.Remove(gone); }
                foreach (var kv in byMon)
                {
                    Pane p;
                    bool fresh = !panes.TryGetValue(kv.Key, out p);
                    if (!fresh && !allDirty && !dirty.Contains(kv.Key)) continue;   // 바뀐 모니터만 다시 그림
                    if (fresh) { p = new Pane(this) { Monitor = kv.Key }; panes[kv.Key] = p; paneList = panes.Values.ToArray(); }
                    p.Draw(kv.Value);
                }
                paneList = panes.Values.ToArray();
                captureHidden = HiddenNow(paneList);
                dirty.Clear(); allDirty = false;
            }

            internal static void Paint(Graphics g, Point origin, IEnumerable<Dot> list)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                foreach (Dot d in list)
                {
                    double s = Math.Max(1.0, d.Scale);
                    int r = Radius(d.Scale);
                    var c = new Point(d.P.X - origin.X, d.P.Y - origin.Y);
                    var box = new Rectangle(c.X - r, c.Y - r, r * 2, r * 2);
                    Color fill = d.Right ? right : left;
                    // 어떤 바탕에서도 보이게: 흰 테두리 + 검은 그림자 줄 + 바깥 어두운 1px 테두리(파란 버튼 위에서도 경계가 보이게)
                    using (var shadow = new Pen(Color.FromArgb(150, 0, 0, 0), (float)(4 * s)))
                    using (var edge = new Pen(Color.White, (float)(2 * s)))
                    using (var b = new SolidBrush(Color.FromArgb(235, fill)))
                    using (GraphicsPath path = Shape(box, d.Right, d.Middle))
                    {
                        g.DrawPath(shadow, path); g.FillPath(b, path); g.DrawPath(edge, path);
                    }
                    Outline(g, Rectangle.Inflate(box, (int)Math.Round(1.5 * s), (int)Math.Round(1.5 * s)), d, s);
                    if (d.Double)
                    {
                        int o = (int)Math.Round(5 * s);
                        var outer = Rectangle.Inflate(box, o, o);
                        using (var shadow = new Pen(Color.FromArgb(150, 0, 0, 0), (float)(4 * s)))
                        using (var ring = new Pen(fill, (float)(2.5 * s)))
                        using (GraphicsPath path = Shape(outer, d.Right, d.Middle)) { g.DrawPath(shadow, path); g.DrawPath(ring, path); }
                        Outline(g, Rectangle.Inflate(outer, (int)Math.Round(1.75 * s), (int)Math.Round(1.75 * s)), d, s);
                    }
                    string t = d.Num.ToString();
                    // 글자 크기는 화면 픽셀로(포인트×4/3×배율) — 비트맵 DPI 와 상관없이 점 크기와 같은 비율
                    float px = (float)((t.Length >= 3 ? 7.5 : t.Length == 2 ? 9 : 10.5) * 4.0 / 3.0 * s);
                    using (var f = new Font("Malgun Gothic", px, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                        g.DrawString(t, f, Brushes.White, new RectangleF(box.X, box.Y + 0.5f, box.Width, box.Height), sf);
                }
            }
            static void Outline(Graphics g, Rectangle r, Dot d, double s)
            {
                using (var pen = new Pen(Color.FromArgb(220, 16, 20, 28), (float)Math.Max(1.0, Math.Round(s))))
                using (GraphicsPath path = Shape(r, d.Right, d.Middle)) g.DrawPath(pen, path);
            }

            static GraphicsPath Shape(Rectangle r, bool square, bool diamond)
            {
                var p = new GraphicsPath();
                if (diamond)
                    p.AddPolygon(new[] { new Point(r.X + r.Width / 2, r.Y), new Point(r.Right, r.Y + r.Height / 2), new Point(r.X + r.Width / 2, r.Bottom), new Point(r.X, r.Y + r.Height / 2) });
                else if (square)
                {
                    int k = Math.Max(2, r.Width / 4);
                    p.AddArc(r.X, r.Y, k * 2, k * 2, 180, 90); p.AddArc(r.Right - k * 2, r.Y, k * 2, k * 2, 270, 90);
                    p.AddArc(r.Right - k * 2, r.Bottom - k * 2, k * 2, k * 2, 0, 90); p.AddArc(r.X, r.Bottom - k * 2, k * 2, k * 2, 90, 90);
                    p.CloseFigure();
                }
                else p.AddEllipse(r);
                return p;
            }

            // 점검용: 지금 그림을 비트맵으로(창 없이)
            internal Bitmap Render()
            {
                Rectangle u = Union(dots);
                var bmp = new Bitmap(Math.Max(1, u.Width), Math.Max(1, u.Height), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                bmp.SetResolution(96, 96);
                using (Graphics g = Graphics.FromImage(bmp)) Paint(g, u.Location, dots);
                return bmp;
            }
        }
    }
}
