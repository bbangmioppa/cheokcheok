// 🎞 화면 효과 A~D
// 선·점·빛·색 같은 단순한 모양만 그려요. 모든 효과는 설정 › 움직임 고르기에서 따로 끌 수 있고(처음엔 켜짐),
// 끄면(또는 '모든 움직임'·Windows 애니메이션을 끄면) 예전 동작과 똑같아요.
// 공통 약속: 마우스가 그대로 통과 · 초점을 안 뺏음 · 캡처·그림 찾기에 안 찍힘(캡처 제외를 못 믿는 Windows면 효과를 건너뜀)
//          · 움직일 때만 타이머가 돌고 끝나면 없앰(쉴 때 CPU 0) · 색은 화면 꾸미기의 대표색(스킨)을 따름
//   A 녹화 시작 링(Effect id "ring"): 녹화 단축키를 누르면 커서 둘레에서 링이 한 바퀴 돈 뒤 녹화가 시작되고, 작은 점이 '녹화 중' 표시로 날아가요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    // 효과 그림을 얹는 얇은 창: 한 장씩 그려서(UpdateLayeredWindow) 화면 좌표 그대로 놓아요.
    internal sealed class FxLayer : ClickDots.DotWindow
    {
        internal static Action<Bitmap, Rectangle> Peek;   // 점검용: 그린 그림을 그대로 받아 봄(화면 캡처에는 안 찍히는 창이라)
        internal FxLayer() { Text = "척척 화면 효과"; }

        // 이 창이 캡처에서 빠지는 것이 확인돼야만 효과를 보여요(안 그러면 그림 찾기에 비칠 수 있어서)
        // 캡처 제외를 못 믿는 예전 Windows(빌드 19041 아래)에서도 효과를 건너뛰어요
        internal bool Safe { get { if (!IsHandleCreated) CreateHandle(); return ExcludedFromCapture && ClickDots.CaptureExclusionTrusted; } }

        // area(화면 픽셀 사각형) 안을 paint 로 그려요. 그림 좌표는 화면 좌표 그대로예요.
        internal void Draw(Rectangle area, Action<Graphics> paint)
        {
            if (IsDisposed || area.Width < 1 || area.Height < 1) return;
            if (!IsHandleCreated) CreateHandle();
            using (var bmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb))
            {
                bmp.SetResolution(96, 96);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                    g.TranslateTransform(-area.X, -area.Y);
                    paint(g);
                }
                if (Peek != null) try { Peek(bmp, area); } catch { }
                Push(bmp, area.Location);
            }
            ShowNoActivate(true);
        }

        internal void Hide() { if (!IsDisposed && IsHandleCreated) ShowNoActivate(false); }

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
                if (!Native.UpdateLayeredWindow(Handle, screenDc, ref pos, ref size, memDc, ref src, 0, ref bl, 2))
                    throw new InvalidOperationException("효과 그리기를 Windows 가 거절했어요 (" + Marshal.GetLastWin32Error() + ")");
            }
            finally
            {
                Native.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, oldBmp); Native.DeleteObject(hBmp); }
                Native.DeleteDC(memDc);
            }
        }
    }

    // 효과들이 같이 쓰는 그리기 도구 · 켜짐 판단
    internal static class Fx
    {
        // 효과를 보여도 되나: 설정 › 움직임(전체·그 효과) + Windows 애니메이션. (매크로 재생 중 여부는 효과마다 달라서 따로 봐요)
        internal static bool On(string id) { return Motion.On(id); }
        // 지금 설정의 빠르기(빠름 0.6 · 보통 1 · 느림 1.7)를 곱한 시간
        internal static int Ms(int ms) { return (int)Math.Max(60, ms * Motion.Speed); }
        internal static float Ease(float t) { float u = 1f - Math.Min(1f, Math.Max(0f, t)); return 1f - u * u * u; }

        // 스킨 대표색 · 어떤 배경 위에서도 보이게 흰 테두리(빛)를 먼저 깔고 그 위에 대표색을 그려요
        internal static Color Ink { get { return Theme.Accent; } }
        internal static void Halo(Graphics g, Action<Pen> draw, float width, Color color)
        {
            using (var wide = new Pen(Color.FromArgb(215, 255, 255, 255), width + 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                draw(wide);
            using (var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                draw(pen);
        }
        // 작은 알약 이름표(짙은 바탕 + 흰 글자: 어느 화면 모드·스킨에서도 읽혀요)
        internal static void Label(Graphics g, string text, Font font, RectangleF box)
        {
            using (var path = Pill(box))
            using (var back = new SolidBrush(Color.FromArgb(235, Theme.Header.R, Theme.Header.G, Theme.Header.B))) g.FillPath(back, path);
            using (var rim = new Pen(Color.FromArgb(120, 255, 255, 255))) using (var path = Pill(box)) g.DrawPath(rim, path);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var ink = new SolidBrush(Color.White)) g.DrawString(text, font, ink, box, sf);
        }
        static GraphicsPath Pill(RectangleF r)
        {
            var p = new GraphicsPath(); float d = r.Height;
            p.AddArc(r.Left, r.Top, d, d, 90, 180); p.AddArc(r.Right - d, r.Top, d, d, 270, 180); p.CloseFigure();
            return p;
        }
        [DllImport("user32.dll")] internal static extern short GetAsyncKeyState(int vKey);
    }

    // A) 녹화 시작 링: 커서 둘레에서 링이 한 바퀴(0.9초) 돈 뒤 녹화가 시작되고, 링이 작은 점이 되어 '녹화 중' 표시로 날아가요.
    //    준비하는 동안 Esc 나 녹화 단축키를 한 번 더 누르면 시작하지 않고 취소돼요.
    internal static class RecRing
    {
        internal const int RingMs = 900, FlyMs = 320;
        static Run active;
        internal static bool Active { get { return active != null; } }
        internal static void Cancel() { if (active != null) active.Finish(true); }

        // begin = 링이 닫히는 순간 실제 녹화를 시작하는 일 · target = 날아갈 곳(녹화 중 표시의 점, 모르면 null)
        // 돌려주는 값: false = 효과를 못 써서(꺼짐·안전하지 않음) 호출한 쪽이 바로 녹화를 시작해야 함
        internal static bool Start(Action begin, Func<Point?> target)
        {
            if (active != null || !Fx.On("ring")) return false;
            Run r = null;
            try { r = new Run(begin, target); if (!r.Safe) { r.Dispose(); return false; } }
            catch (Exception e) { Store.Log("녹화 링 " + e.Message); if (r != null) r.Dispose(); return false; }   // 창을 못 만들면 호출한 쪽이 바로 녹화해요
            active = r;
            r.Go();
            return true;
        }

        sealed class Run : IDisposable
        {
            readonly FxLayer layer = new FxLayer();
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
            readonly Action begin; readonly Func<Point?> target;
            readonly long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            readonly int ringMs, flyMs;
            bool started, done; Point from, to; double k = 1;
            readonly Font font = Theme.Bold(9.5f);
            internal Run(Action begin, Func<Point?> target) { this.begin = begin; this.target = target; ringMs = Fx.Ms(RingMs); flyMs = Fx.Ms(FlyMs); }
            internal bool Safe { get { return layer.Safe; } }
            double Elapsed { get { return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; } }

            internal void Go() { Fx.GetAsyncKeyState(0x1B); tick.Tick += delegate { Step(); }; tick.Start(); Step(); }

            void Step()
            {
                if (done) return;
                double e = Elapsed;
                try
                {
                    if (!started)
                    {
                        if ((Fx.GetAsyncKeyState(0x1B) & 0x8001) != 0) { Finish(true); Toast.Show("녹화 준비를 취소했어요."); return; }   // Esc
                        if (e < ringMs) { DrawRing((float)(e / ringMs)); return; }
                        started = true; from = Cursor.Position;
                        try { begin(); } catch (Exception ex) { Store.Log("녹화 시작 " + ex); }
                        Point? t = null; try { t = target(); } catch { }
                        if (t == null) { Finish(false); return; }
                        to = t.Value;
                    }
                    double f = (e - ringMs) / flyMs;
                    if (f >= 1) { Finish(false); return; }
                    DrawFly(Fx.Ease((float)f));
                }
                catch (Exception ex)
                {
                    Store.Log("녹화 링 그리기 " + ex.Message);
                    if (!started) { started = true; try { begin(); } catch (Exception ex2) { Store.Log("녹화 시작 " + ex2); } }   // 링을 못 그려도 녹화 요청은 버리지 않아요
                    Finish(false);
                }
            }

            // 1) 커서 둘레 링: 옅은 바탕 링 위로 진한 호가 시계 방향으로 한 바퀴
            void DrawRing(float t)
            {
                Point c = Cursor.Position; k = MultiMon.ScaleAt(c);
                float R = (float)(26 * k), pad = (float)(10 * k), labelH = (float)(22 * k), labelW = (float)(84 * k);
                int w = (int)Math.Ceiling(Math.Max(2 * (R + pad), labelW) + 2), h = (int)Math.Ceiling(2 * (R + pad) + labelH + 8 * k);
                var area = new Rectangle(c.X - w / 2, c.Y - (int)(R + pad), w, h);
                layer.Draw(area, delegate(Graphics g)
                {
                    float width = (float)(3.2 * k);
                    var ring = new RectangleF(c.X - R, c.Y - R, 2 * R, 2 * R);
                    Fx.Halo(g, p => g.DrawEllipse(p, ring), width, Color.FromArgb(70, Fx.Ink));
                    float sweep = 360f * Fx.Ease(t);
                    if (sweep > 1f) Fx.Halo(g, p => g.DrawArc(p, ring, -90f, sweep), width, Fx.Ink);
                    var box = new RectangleF(c.X - labelW / 2, c.Y + R + (float)(6 * k), labelW, labelH);
                    Fx.Label(g, "녹화 준비", font, box);
                });
            }

            // 2) 링이 작은 점이 되어 '녹화 중' 표시의 점으로 날아감
            void DrawFly(float f)
            {
                float x = from.X + (to.X - from.X) * f, y = from.Y + (to.Y - from.Y) * f - (float)(Math.Sin(f * Math.PI) * 36 * k);
                float r = (float)((26 - 21 * f) * k);
                int s = (int)Math.Ceiling(2 * r + 12 * k);
                var area = new Rectangle((int)(x - s / 2f), (int)(y - s / 2f), s, s);
                layer.Draw(area, delegate(Graphics g)
                {
                    Color dot = f > 0.6f ? RecordingBar.Red : Fx.Ink;
                    if (f < 0.55f) Fx.Halo(g, p => g.DrawEllipse(p, x - r, y - r, 2 * r, 2 * r), (float)(3.2 * k), Fx.Ink);
                    else
                    {
                        using (var halo = new SolidBrush(Color.FromArgb(215, 255, 255, 255))) g.FillEllipse(halo, x - r - 2, y - r - 2, 2 * r + 4, 2 * r + 4);
                        using (var fill = new SolidBrush(dot)) g.FillEllipse(fill, x - r, y - r, 2 * r, 2 * r);
                    }
                });
            }

            // 끝내요(취소 = 녹화를 시작하지 않고 그만둠)
            internal void Finish(bool cancel)
            {
                if (done) return;
                done = true; tick.Stop();
                if (active == this) active = null;
                Dispose();
            }
            public void Dispose()
            {
                try { tick.Dispose(); font.Dispose(); layer.Close(); layer.Dispose(); } catch { }
            }
        }
    }

    // C) 글자 찾기: 찾는 동안 옅은 빛줄기가 창을 위에서 아래로 훑고(0.6초), 찾은 글자에는 테두리·밑줄이 그어지고, 누르면 체크가 떠요.
    //    못 찾으면 '다시 찾는 중' 동그란 시계 이름표가 떠서 멈춘 건지 기다리는 건지 헷갈리지 않아요.
    //    매크로의 '글자 보이면 클릭' 단계에서 쓰여요. 화면 일은 모두 화면 스레드에서(매크로 스레드에서 불러도 알아서 넘겨요).
    //    효과는 일을 기다리지 않아요(찾기·누르기는 그대로 진행). 끄면 예전의 빨간 '여기 누름' 테두리만 나와요.
    internal static class FindFx
    {
        internal const int SweepMs = 600, UnderMs = 260, HoldMs = 1500, CheckMs = 260, CheckHoldMs = 1000;
        static Run cur;
        static int uiThread;
        static Control ui;

        // 매크로를 돌리는 화면 창을 알려 줘요(화면 스레드에서 한 번)
        internal static void Attach(Control owner) { ui = owner; uiThread = Environment.CurrentManagedThreadId; }

        static void Post(Action a)
        {
            try
            {
                if (uiThread == 0) return;
                if (uiThread == Environment.CurrentManagedThreadId) { a(); return; }
                Control c = ui;
                if (c != null && !c.IsDisposed && c.IsHandleCreated) c.BeginInvoke(a);
            }
            catch (Exception e) { Store.Log("글자 찾기 효과 " + e.Message); }
        }
        static Run Get() { if (cur == null) cur = new Run(); return cur.Usable ? cur : null; }

        // 찾기를 시작할 때(처음 한 번): 이 영역을 빛줄기가 훑어요
        internal static void Sweep(Rectangle area)
        {
            if (!Fx.On("find") || area.Width < 8 || area.Height < 8) return;
            Post(delegate { Run r = Get(); if (r != null) r.StartSweep(area); });
        }
        // 찾았을 때(화면 스레드에서 직접 부름). 돌려주는 값 false = 효과를 못 써서 예전 표시를 써야 함
        internal static bool Found(Rectangle box, string word)
        {
            if (!Fx.On("find") || box.Width <= 0 || box.Height <= 0 || uiThread != Environment.CurrentManagedThreadId) return false;
            Run r = Get();
            if (r == null) return false;
            return r.ShowFound(box, word);   // 그리기를 Windows 가 거절하면 false → 예전 빨간 표시를 써요
        }
        internal static void Clicked() { Post(delegate { if (cur != null) cur.Click(); }); }
        // 못 찾고 다시 찾는 중: 남은 시간(초)
        internal static void Miss(int secsLeft, Rectangle area)
        {
            if (!Fx.On("find") || area.Width < 8 || area.Height < 8) return;
            Post(delegate { Run r = Get(); if (r != null) r.ShowMiss(secsLeft, area); });
        }
        // 찾기가 끝났을 때: 빛줄기·시계는 걷고, 찾은 표시는 제 시간까지 둬요
        internal static void End() { Post(delegate { if (cur != null) cur.Finish(); }); }
        internal static bool Active { get { return cur != null && cur.Running; } }   // 점검용
        internal static string Mode { get { return cur == null ? "" : cur.ModeName; } }   // 점검용

        sealed class Run
        {
            FxLayer sweepLayer, markLayer;
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
            bool? usable;
            bool sweeping; long sweepT0; Rectangle sweepArea;
            int mode;   // 0 없음 · 1 찾음 · 2 못 찾음
            long markT0, clickT0; bool clicked; Rectangle box; string word = ""; Rectangle missArea; int secsLeft;
            readonly Font bold = Theme.Bold(9.5f);
            internal Run() { tick.Tick += delegate { Frame(); }; }
            internal bool Running { get { return tick.Enabled; } }
            internal string ModeName { get { return sweeping ? "sweep" : mode == 1 ? "found" : mode == 2 ? "miss" : ""; } }

            internal bool Usable
            {
                get
                {
                    if (usable == null)
                    {
                        try { sweepLayer = new FxLayer(); markLayer = new FxLayer(); usable = sweepLayer.Safe && markLayer.Safe; }
                        catch (Exception e) { Store.Log("글자 찾기 효과 창 " + e.Message); usable = false; }
                    }
                    return usable == true;
                }
            }
            static long Now { get { return System.Diagnostics.Stopwatch.GetTimestamp(); } }
            static double Since(long t0) { return (Now - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }

            internal void StartSweep(Rectangle area) { sweeping = true; sweepT0 = Now; sweepArea = area; Go(); }
            internal bool ShowFound(Rectangle b, string w) { mode = 1; box = b; word = w ?? ""; markT0 = Now; clicked = false; Go(); return mode == 1; }
            internal void ShowMiss(int left, Rectangle area) { if (mode != 2) markT0 = Now; mode = 2; missArea = area; secsLeft = left; Go(); }
            internal void Click() { if (mode == 1 && !clicked) { clicked = true; clickT0 = Now; Go(); } }
            internal void Finish()
            {
                sweeping = false; if (sweepLayer != null) sweepLayer.Hide();
                if (mode == 2) { mode = 0; if (markLayer != null) markLayer.Hide(); }
                if (mode == 0) tick.Stop();
            }
            void Go() { if (!tick.Enabled) tick.Start(); Frame(); }

            void Frame()
            {
                bool any = false;
                try
                {
                    if (!Fx.On("find"))   // 찾는 도중에 설정에서 껐으면 바로 걷어요
                    {
                        sweeping = false; mode = 0; sweepLayer.Hide(); markLayer.Hide(); tick.Stop(); return;
                    }
                    if (sweeping)
                    {
                        double t = Since(sweepT0) / Fx.Ms(SweepMs);
                        if (t >= 1) { sweeping = false; sweepLayer.Hide(); } else { DrawSweep(Fx.Ease((float)t)); any = true; }
                    }
                    if (mode == 1)
                    {
                        bool over = clicked ? Since(clickT0) > CheckHoldMs : Since(markT0) > HoldMs;
                        if (over) { mode = 0; markLayer.Hide(); } else { DrawFound(); any = true; }
                    }
                    else if (mode == 2) { DrawMiss(); any = true; }
                }
                catch (Exception e)
                {
                    Store.Log("글자 찾기 효과 그리기 " + e.Message);
                    sweeping = false; mode = 0;
                    try { sweepLayer.Hide(); markLayer.Hide(); } catch { }
                }
                if (!any) tick.Stop();
            }

            static Point Center(Rectangle r) { return new Point(r.X + r.Width / 2, r.Y + r.Height / 2); }

            // 1) 훑는 빛: 위에서 아래로 한 번. 옅은 띠 + 앞쪽 가는 선
            void DrawSweep(float f)
            {
                double k = MultiMon.ScaleAt(Center(sweepArea));
                int band = (int)(64 * k);
                int y = sweepArea.Top - band + (int)((sweepArea.Height + band) * f);
                int top = Math.Max(sweepArea.Top, y), bottom = Math.Min(sweepArea.Bottom, y + band);
                if (bottom - top < 2) { sweepLayer.Hide(); return; }
                Color a = Fx.Ink;
                var strip = new Rectangle(sweepArea.X, top, sweepArea.Width, bottom - top);
                sweepLayer.Draw(strip, delegate(Graphics g)
                {
                    var rect = new Rectangle(sweepArea.X, y, sweepArea.Width, band);
                    using (var br = new LinearGradientBrush(rect, Color.FromArgb(0, a), Color.FromArgb(95, a), 90f)) g.FillRectangle(br, rect);
                    int ly = y + band - 1;
                    if (ly >= strip.Top && ly <= strip.Bottom) Fx.Halo(g, p => g.DrawLine(p, strip.Left, ly, strip.Right, ly), (float)(2 * k), a);
                });
            }

            // 2) 찾은 글자: 테두리 → 밑줄이 왼쪽에서 오른쪽으로 · 이름표 · 누르면 오른쪽 위에 체크
            void DrawFound()
            {
                double k = MultiMon.ScaleAt(Center(box));
                float pad = (float)(5 * k);
                var fr = new RectangleF(box.X - pad, box.Y - pad, box.Width + 2 * pad, box.Height + 2 * pad);
                string text = "찾았어요 · ‘" + (word.Length > 14 ? word.Substring(0, 14) + "…" : word) + "’";
                Size ts = TextRenderer.MeasureText(text, bold, Size.Empty, TextFormatFlags.NoPadding);
                float lh = (float)(22 * k), lw = ts.Width + (float)(22 * k);
                Rectangle wa = Screen.FromRectangle(box).WorkingArea;
                float ly = fr.Top - lh - (float)(6 * k);
                if (ly < wa.Top) ly = fr.Bottom + (float)(8 * k);   // 위에 자리가 없으면 아래
                var label = new RectangleF(fr.Left, ly, lw, lh);
                float badge = (float)(24 * k);
                RectangleF all = RectangleF.Union(RectangleF.Union(fr, label), new RectangleF(fr.Right - badge / 2, fr.Top - badge / 2, badge, badge));
                var area = Rectangle.Ceiling(RectangleF.Inflate(all, (float)(8 * k), (float)(8 * k)));
                double e = Since(markT0);
                float u = Fx.Ease((float)(e / Fx.Ms(UnderMs)));
                float width = (float)(2.6 * k);
                markLayer.Draw(area, delegate(Graphics g)
                {
                    Color a = Fx.Ink;
                    using (var path = Round(fr, (float)(6 * k)))
                        Fx.Halo(g, p => g.DrawPath(p, path), width, Color.FromArgb((int)(255 * u), a));
                    float uy = fr.Bottom - (float)(1.5 * k);
                    Fx.Halo(g, p => g.DrawLine(p, fr.Left + pad, uy, fr.Left + pad + (fr.Width - 2 * pad) * u, uy), (float)(3.4 * k), a);
                    if (u > 0.3f) Fx.Label(g, text, bold, label);
                    if (clicked)
                    {
                        float c = Fx.Ease((float)(Since(clickT0) / Fx.Ms(CheckMs)));
                        var circle = new RectangleF(fr.Right - badge / 2, fr.Top - badge / 2, badge, badge);
                        using (var white = new SolidBrush(Color.White)) g.FillEllipse(white, RectangleF.Inflate(circle, 2, 2));
                        using (var fill = new SolidBrush(a)) g.FillEllipse(fill, circle);
                        float side = badge * 0.62f;
                        Anim.DrawCheck(g, Color.White, circle.X + (badge - side) / 2, circle.Y + (badge - side) / 2, side, c);
                    }
                });
            }

            // 3) 못 찾음: 창 아래쪽에 '다시 찾는 중' 시계 이름표
            void DrawMiss()
            {
                double k = MultiMon.ScaleAt(Center(missArea));
                string text = "못 찾았어요 · 다시 찾는 중" + (secsLeft > 0 ? " · 남은 " + secsLeft + "초" : "");
                Size ts = TextRenderer.MeasureText(text, bold, Size.Empty, TextFormatFlags.NoPadding);
                float h = (float)(30 * k), clock = (float)(16 * k), w = ts.Width + clock + (float)(36 * k);
                Rectangle wa = Screen.FromRectangle(missArea).WorkingArea;
                float bottom = Math.Min(missArea.Bottom, wa.Bottom) - (float)(24 * k);
                var pill = new RectangleF(missArea.X + (missArea.Width - w) / 2, bottom - h, w, h);
                pill.X = Math.Max(wa.Left + 4, Math.Min(pill.X, wa.Right - w - 4));
                var area = Rectangle.Ceiling(RectangleF.Inflate(pill, 3, 3));
                double e = Since(markT0);
                markLayer.Draw(area, delegate(Graphics g)
                {
                    Fx.Label(g, "", bold, pill);
                    float cx = pill.Left + (float)(14 * k), cy = pill.Top + pill.Height / 2, r = clock / 2;
                    using (var track = new Pen(Color.FromArgb(90, 255, 255, 255), (float)(2.2 * k)))
                        g.DrawEllipse(track, cx - r, cy - r, 2 * r, 2 * r);
                    using (var arc = new Pen(Color.White, (float)(2.4 * k)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawArc(arc, cx - r, cy - r, 2 * r, 2 * r, (float)((e / 1200.0 % 1.0) * 360 - 90), 100f);
                    var textBox = new RectangleF(cx + r + (float)(8 * k), pill.Top, pill.Right - (cx + r + (float)(8 * k)) - (float)(10 * k), pill.Height);
                    using (var sf = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                    using (var ink = new SolidBrush(Color.White)) g.DrawString(text, bold, ink, textBox, sf);
                });
            }

            static GraphicsPath Round(RectangleF r, float d)
            {
                var p = new GraphicsPath(); d = Math.Min(d * 2, Math.Min(r.Width, r.Height));
                p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
                return p;
            }
        }
    }

    // B) 재생 물결: 매크로를 돌리는 동안 ① 다음에 누를 자리를 빈 원 + 점선으로 미리 보여 주고 ② 누른 자리에 물결이 한 번(0.35초) 퍼지고
    //    ③ 오른쪽 위 '재생' 알약에서 점이 하나씩 차서 몇 번째 동작인지 알려 줘요.
    //    마우스 통과 · 초점 안 뺏음 · 캡처에 안 찍힘 · 그림/글자 찾는 동작 중에는 아예 걷어 둬요. 매크로 스레드가 화면 일을 기다리지 않아요.
    //    끄면(또는 '모든 움직임'을 끄면) 예전처럼 아무것도 안 그려요.
    internal static class PlayFx
    {
        internal const int RippleMs = 350, MaxDots = 10;
        static volatile Run cur;   // 켜져 있을 때만 있어요(꺼져 있으면 null → 매크로 스레드는 화면 일을 하나도 예약하지 않아요)
        static int uiThread, total, lastPosted = -1; static long lastPostedAt;
        static Control ui;

        // 매크로를 돌리는 화면 창을 알려 줘요(화면 스레드에서, 매크로 재생을 시작할 때). steps = 동작 개수
        internal static void Begin(Control owner, int steps)
        {
            ui = owner; uiThread = Environment.CurrentManagedThreadId; total = steps; lastPosted = -1; lastPostedAt = 0;
            if (cur != null) { cur.Dispose(); cur = null; }
            if (!Fx.On("ripple") || steps < 1) return;
            Run r = null;
            try { r = new Run(steps); if (!r.Safe) { r.Dispose(); return; } cur = r; }
            catch (Exception e) { Store.Log("재생 물결 " + e.Message); if (r != null) r.Dispose(); cur = null; }
        }

        // 화면 스레드로 넘겨요. 못 넘기면 false
        static bool Post(Action a)
        {
            try
            {
                if (uiThread == 0) return false;
                if (uiThread == Environment.CurrentManagedThreadId) { a(); return true; }
                Control c = ui;
                if (c != null && !c.IsDisposed && c.IsHandleCreated) { c.BeginInvoke(a); return true; }
            }
            catch (Exception e) { Store.Log("재생 물결 " + e.Message); }
            return false;
        }
        // 화면 스레드가 일을 끝낼 때까지 기다려요(그림·글자 찾기 직전에 표시를 확실히 걷으려고 · 아주 가끔만 써요)
        static void Send(Action a)
        {
            try
            {
                if (uiThread == 0) return;
                if (uiThread == Environment.CurrentManagedThreadId) { a(); return; }
                Control c = ui;
                if (c != null && !c.IsDisposed && c.IsHandleCreated) c.Invoke(a);
            }
            catch (Exception e) { Store.Log("재생 물결 " + e.Message); }
        }

        // 지금 누르거나 누를 자리(클릭·단추 누르기만. 그 밖의 동작은 null)
        internal static Point? Spot(MacroStep s)
        {
            if (s == null) return null;
            if (s.IsClick) return s.AtCursor ? Cursor.Position : new Point(s.X, s.Y);   // (미리 보기는 AtCursor 면 안 써요 — 누르는 순간의 커서 자리를 미리 알 수 없어서)
            if (s.Act == "ldown" || s.Act == "rdown" || s.Act == "mdown") return new Point(s.X, s.Y);
            return null;
        }

        // 몇 번째 동작인지(0부터)
        // 점 모양이 그대로면 화면 스레드에 일을 안 넘겨요(대기 없는 빠른 반복에서도 화면 일이 쌓이지 않게)
        internal static void Step(int index)
        {
            if (cur == null) return;
            int f = total <= MaxDots ? Math.Min(total, index + 1) : (int)Math.Ceiling((index + 1) * (double)MaxDots / total);
            long now = Environment.TickCount;
            if (f == lastPosted && (total <= MaxDots || now - lastPostedAt < 80)) return;
            lastPosted = f; lastPostedAt = now;
            Post(delegate { if (cur != null) cur.SetStep(index); });
        }
        // 다음에 누를 자리를 미리 보여 줘요
        internal static void Preview(Point spot, Point from) { if (cur == null) return; Post(delegate { if (cur != null) cur.ShowPreview(spot, from); }); }
        internal static void HidePreview() { if (cur == null) return; Post(delegate { if (cur != null) cur.ClearPreview(); }); }
        // 누른 자리에 물결 한 번
        internal static void Ripple(Point spot) { if (cur == null) return; Post(delegate { if (cur != null) cur.StartRipple(spot); }); }
        // 그림·글자를 찾는 동안에는 모두 걷어 둬요(다음 동작에서 Step 이 다시 보여 줘요)
        internal static void Pause() { if (cur == null) return; lastPosted = -1; Send(delegate { if (cur != null) cur.Pause(); }); }
        // 재생이 끝났을 때. 화면 창이 없어졌거나 다시 만드는 중이라 못 넘기면 여기서 바로 치워요(창·타이머가 남지 않게)
        internal static void End()
        {
            if (cur == null) return;
            if (!Post(delegate { if (cur != null) { cur.Dispose(); cur = null; } })) { try { Run r = cur; cur = null; if (r != null) r.Dispose(); } catch { } }
        }

        internal static bool Active { get { return cur != null; } }   // 점검용
        internal static int Filled { get { return cur == null ? -1 : cur.FilledDots; } }
        internal static int Dots { get { return cur == null ? 0 : cur.DotCount; } }
        internal static bool PreviewOn { get { return cur != null && cur.PreviewShown; } }
        internal static int Ripples { get { return cur == null ? 0 : cur.RippleCount; } }
        internal static bool Running { get { return cur != null && cur.TimerOn; } }
        internal static bool Paused { get { return cur != null && cur.IsPaused; } }

        sealed class Item { internal FxLayer Layer; internal Point At; internal long T0; }

        sealed class Run : IDisposable
        {
            readonly int total, dotN;
            readonly FxLayer pill = new FxLayer(), line = new FxLayer(), mark = new FxLayer();
            readonly List<Item> ripples = new List<Item>();
            readonly List<FxLayer> idle = new List<FxLayer>();
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 25 };
            readonly Font bold = Theme.Bold(9f), small = Theme.Font(8.5f);
            int step = -1, drawnFilled = -1; bool paused; bool disposed; long pillT0;
            bool previewOn; Point spot; long previewT0, lastRipple;
            internal Run(int total) { this.total = total; dotN = Math.Min(total, MaxDots); tick.Tick += delegate { Frame(); }; }
            internal bool Safe { get { return pill.Safe && line.Safe && mark.Safe; } }
            internal int FilledDots { get { return Filled(step); } }
            internal int DotCount { get { return dotN; } }
            internal bool PreviewShown { get { return previewOn; } }
            internal int RippleCount { get { return ripples.Count; } }
            internal bool TimerOn { get { return tick.Enabled; } }
            internal bool IsPaused { get { return paused; } }
            static long Now { get { return System.Diagnostics.Stopwatch.GetTimestamp(); } }
            static double Since(long t0) { return (Now - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; }

            int Filled(int s) { if (s < 0) return 0; return total <= MaxDots ? Math.Min(total, s + 1) : (int)Math.Ceiling((s + 1) * (double)MaxDots / total); }

            bool Off()
            {
                if (Fx.On("ripple")) return false;
                Pause(); ClearPreview(); return true;   // 도는 도중에 설정에서 껐으면 바로 걷어요
            }

            internal void SetStep(int s)
            {
                if (disposed || Off()) return;
                bool wasPaused = paused; step = s; paused = false;
                // 같은 점 모양이면 다시 안 그려요(동작이 아주 빠르게 이어져도 가벼움)
                int shown = Filled(s);
                if (!wasPaused && shown == drawnFilled && (total <= MaxDots || Since(pillT0) < 80)) return;
                drawnFilled = shown; pillT0 = Now;
                Safely(DrawPill);
            }

            // 효과를 그리다 Windows 가 거절해도 매크로는 계속 돌아야 해서 예외는 기록만 하고 효과를 접어요
            void Safely(Action a)
            {
                try { a(); }
                catch (Exception e) { Store.Log("재생 물결 그리기 " + e.Message); Pause(); ClearPreview(); ripples.Clear(); tick.Stop(); disposed = true; }
            }

            internal void Pause()
            {
                paused = true; drawnFilled = -1;
                try { pill.Hide(); } catch { }
                foreach (Item it in ripples) { try { it.Layer.Hide(); } catch { } idle.Add(it.Layer); }
                ripples.Clear();
                if (previewOn) ClearPreview();
                tick.Stop();
            }

            // 1) 오른쪽 위 '재생' 알약: ▶ 재생 ● ● ● ○ ○
            void DrawPill()
            {
                Rectangle wa = Screen.PrimaryScreen.WorkingArea;
                double k = MultiMon.ScaleAt(new Point(wa.X + wa.Width / 2, wa.Y + 10));
                int shown = Filled(step);
                string count = total > MaxDots ? (step + 1) + "/" + total : "";
                Size tw = TextRenderer.MeasureText("재생", bold, Size.Empty, TextFormatFlags.NoPadding);
                Size cw = count.Length == 0 ? Size.Empty : TextRenderer.MeasureText(count, small, Size.Empty, TextFormatFlags.NoPadding);
                float h = (float)(28 * k), dot = (float)(10 * k), gap = (float)(6 * k), pad = (float)(12 * k);
                float w = pad + (float)(10 * k) + (float)(6 * k) + tw.Width + (float)(10 * k) + dotN * dot + (dotN - 1) * gap + (cw.Width > 0 ? (float)(8 * k) + cw.Width : 0) + pad;
                // MacroBar 는 가운데 위(너비 560)에 떠 있어서 겹치면 그 아래로 내려요
                float barRight = wa.X + (wa.Width + (float)(560 * k)) / 2f;
                float x = wa.Right - w - (float)(16 * k), y = wa.Y + (float)(8 * k) + ((float)(56 * k) - h) / 2f;
                if (x < barRight + 8) y = wa.Y + (float)(8 * k) + (float)(56 * k) + (float)(8 * k);
                var box = new RectangleF(x, y, w, h);
                var area = Rectangle.Ceiling(RectangleF.Inflate(box, 3, 3));
                pill.Draw(area, delegate(Graphics g)
                {
                    float d = box.Height;
                    using (var path = new GraphicsPath())
                    {
                        path.AddArc(box.Left, box.Top, d, d, 90, 180); path.AddArc(box.Right - d, box.Top, d, d, 270, 180); path.CloseFigure();
                        using (var back = new SolidBrush(Color.FromArgb(245, 255, 255, 255))) g.FillPath(back, path);
                        using (var rim = new Pen(Fx.Ink, (float)(1.6 * k))) g.DrawPath(rim, path);
                    }
                    float cy = box.Top + box.Height / 2, px = box.Left + pad;
                    float tri = (float)(10 * k);
                    using (var br = new SolidBrush(Fx.Ink)) g.FillPolygon(br, new[] { new PointF(px, cy - tri / 2), new PointF(px, cy + tri / 2), new PointF(px + tri * 0.85f, cy) });
                    float tx = px + tri + (float)(6 * k);
                    using (var ink = new SolidBrush(Theme.Header)) g.DrawString("재생", bold, ink, tx, cy - tw.Height / 2f, StringFormat.GenericTypographic);   // 투명 그림 위라 TextRenderer 대신 DrawString
                    float dx = tx + tw.Width + (float)(10 * k);
                    for (int i = 0; i < dotN; i++)
                    {
                        var c = new RectangleF(dx + i * (dot + gap), cy - dot / 2, dot, dot);
                        if (i < shown) using (var fill = new SolidBrush(Fx.Ink)) g.FillEllipse(fill, c);
                        else
                        {
                            using (var fill = new SolidBrush(Color.FromArgb(225, 230, 235))) g.FillEllipse(fill, c);
                            using (var rim = new Pen(Color.FromArgb(120, 130, 140), 1f)) g.DrawEllipse(rim, c);
                        }
                    }
                    if (count.Length > 0)
                        using (var ink = new SolidBrush(Theme.Header)) g.DrawString(count, small, ink, (float)(dx + dotN * (dot + gap) - gap + 8 * k), cy - cw.Height / 2f, StringFormat.GenericTypographic);
                });
            }

            // 2) 다음 자리 미리 보기: 지금 마우스 자리에서 점선이 이어지고 끝에 빈 원이 가볍게 숨 쉬어요
            internal void ShowPreview(Point to, Point from)
            {
                if (disposed || Off()) return;
                Safely(delegate
                {
                    spot = to; previewOn = true; previewT0 = Now; paused = false;
                    double k = MultiMon.ScaleAt(to);
                    float dist = (float)Math.Sqrt((to.X - from.X) * (double)(to.X - from.X) + (to.Y - from.Y) * (double)(to.Y - from.Y));
                    if (dist > 26 * k)
                    {
                        var box = Rectangle.FromLTRB(Math.Min(from.X, to.X), Math.Min(from.Y, to.Y), Math.Max(from.X, to.X), Math.Max(from.Y, to.Y));
                        box.Inflate((int)(10 * k), (int)(10 * k));
                        // 시작·끝 둘레는 비워서 원과 마우스 모양을 안 가려요
                        float ux = (to.X - from.X) / dist, uy = (to.Y - from.Y) / dist, startCut = (float)(8 * k), endCut = (float)(19 * k);
                        PointF a = new PointF(from.X + ux * startCut, from.Y + uy * startCut), b = new PointF(to.X - ux * endCut, to.Y - uy * endCut);
                        line.Draw(box, delegate(Graphics g)
                        {
                            Fx.Halo(g, delegate(Pen p)
                            {
                                float u = Math.Max(0.5f, p.Width);
                                p.DashCap = DashCap.Round; p.DashPattern = new[] { 0.01f, (float)(7 * k) / u };
                                g.DrawLine(p, a, b);
                            }, (float)(3.2 * k), Fx.Ink);
                        });
                    }
                    else line.Hide();
                    DrawMark(0);
                    if (!tick.Enabled) tick.Start();
                });
            }

            void DrawMark(double e)
            {
                double k = MultiMon.ScaleAt(spot);
                float r = (float)((15 + 1.6 * Math.Sin(e / 180.0)) * k), s = (float)(30 * k);
                var area = new Rectangle((int)(spot.X - s), (int)(spot.Y - s), (int)(2 * s), (int)(2 * s));
                mark.Draw(area, delegate(Graphics g)
                {
                    Fx.Halo(g, p => g.DrawEllipse(p, spot.X - r, spot.Y - r, 2 * r, 2 * r), (float)(2.4 * k), Fx.Ink);
                });
            }

            internal void ClearPreview()
            {
                if (!previewOn) return;
                previewOn = false;
                try { line.Hide(); mark.Hide(); } catch { }
            }

            // 3) 누른 자리 물결: 퍼지면서 옅어지는 링 한 겹(0.35초 × 빠르기)
            internal void StartRipple(Point at)
            {
                if (disposed || Off()) return;
                ClearPreview();
                long now = Now;
                if (ripples.Count > 0 && Since(lastRipple) < 90) return;   // 아주 빠른 반복에선 물결이 겹쳐 번쩍이지 않게
                lastRipple = now;
                Safely(delegate
                {
                    FxLayer l;
                    if (ripples.Count >= 3) { Item old = ripples[0]; ripples.RemoveAt(0); l = old.Layer; }
                    else if (idle.Count > 0) { l = idle[idle.Count - 1]; idle.RemoveAt(idle.Count - 1); }
                    else
                    {
                        l = new FxLayer();
                        bool ok = false;
                        try { ok = l.Safe; } finally { if (!ok) { try { l.Close(); l.Dispose(); } catch { } } }   // 창을 못 만들어도 새지 않게
                        if (!ok) return;
                    }
                    var it = new Item { Layer = l, At = at, T0 = now };
                    ripples.Add(it);
                    DrawRipple(it, 0f);
                    if (!tick.Enabled) tick.Start();
                });
            }

            void DrawRipple(Item it, float f)
            {
                double k = MultiMon.ScaleAt(it.At);
                float s = (float)(46 * k);
                float e = Fx.Ease(f), r = (float)((6 + 34 * e) * k), alpha = 1f - f;
                var area = new Rectangle((int)(it.At.X - s), (int)(it.At.Y - s), (int)(2 * s), (int)(2 * s));
                it.Layer.Draw(area, delegate(Graphics g)
                {
                    var c = Color.FromArgb((int)(255 * (0.25 + 0.75 * alpha)), Fx.Ink);
                    Fx.Halo(g, p => g.DrawEllipse(p, it.At.X - r, it.At.Y - r, 2 * r, 2 * r), (float)((1.6 + 2.0 * alpha) * k), c);
                    if (f < 0.4f)
                    {
                        float q = (float)(4 * k * (1 - f / 0.4f));
                        using (var br = new SolidBrush(Fx.Ink)) g.FillEllipse(br, it.At.X - q, it.At.Y - q, 2 * q, 2 * q);
                    }
                });
            }

            void Frame()
            {
                if (disposed || Off()) { tick.Stop(); return; }
                Safely(delegate
                {
                    if (previewOn) DrawMark(Since(previewT0));
                    for (int i = ripples.Count - 1; i >= 0; i--)
                    {
                        Item it = ripples[i];
                        double e = Since(it.T0) / Fx.Ms(RippleMs);
                        if (e >= 1) { it.Layer.Hide(); idle.Add(it.Layer); ripples.RemoveAt(i); }
                        else DrawRipple(it, (float)e);
                    }
                    if (!previewOn && ripples.Count == 0) tick.Stop();
                });
            }

            public void Dispose()
            {
                disposed = true;
                try
                {
                    tick.Stop(); tick.Dispose();
                    foreach (Item it in ripples) { it.Layer.Close(); it.Layer.Dispose(); }
                    foreach (FxLayer l in idle) { l.Close(); l.Dispose(); }
                    ripples.Clear(); idle.Clear();
                    pill.Close(); pill.Dispose(); line.Close(); line.Dispose(); mark.Close(); mark.Dispose();
                    bold.Dispose(); small.Dispose();
                }
                catch { }
            }
        }
    }

    // D) 단축키 키 모양: '단축키 바꾸기' 창에서 누른 키가 키보드 키 모양으로 하나씩(0.18초) 툭 떨어져요.
    //    안 겹치면 초록 체크 · 이미 다른 기능이 쓰면 주황 깜빡임 + '이미 ○○가 써요' + [바꿔 쓰기].
    //    글자(Text)는 그대로 두고 그리기만 바꿔서(Label 의 자식) 끄면 예전 글자 라벨 그대로예요. 키 입력은 안 막아요.
    internal sealed class KeyCapBox : Label
    {
        internal const int DropMs = 180, CheckMs = 260, HoldMs = 350, PulseMs = 700;
        sealed class Cap { internal string Text; internal double Born; internal bool Ghost; }
        readonly List<Cap> caps = new List<Cap>();
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
        readonly Font capFont = Theme.Bold(10.5f), noteFont = Theme.Bold(9.5f), subFont = Theme.Font(9f);
        string pre = ""; bool plain = true;
        int state;                       // 0 없음 · 1 안 겹침 · 2 겹침/못 씀 · 3 정할 수는 있음(안내 있음)
        string caption = "";
        double stateAt;                  // 상태 표시를 시작할 때(키 모양이 다 떨어진 뒤)
        Action settled; double settleAt = -1;
        internal Button Swap;            // [바꿔 쓰기] (겹침 때만 보임)
        internal const int RowH = 48, NoteH = 36;
        static double Now { get { return System.Diagnostics.Stopwatch.GetTimestamp() * 1000.0 / System.Diagnostics.Stopwatch.Frequency; } }

        internal KeyCapBox() { tick.Tick += delegate { Tock(); }; DoubleBuffered = true; }

        public override string Text
        {
            get { return base.Text; }
            set { base.Text = value; Retarget(value); }
        }

        // ── 글자 → 키 모양 ──
        static List<string> Parse(string t)
        {
            t = (t ?? "").Trim();
            if (t.Length == 0) return null;
            string[] parts = t.Replace(" + ", "+").Split('+');
            var list = new List<string>();
            foreach (string p0 in parts)
            {
                string p = p0.Trim();
                if (p.Length == 0) return null;
                bool ok = p == "…" || p == "숫자";
                if (!ok) { ok = true; foreach (char c in p) if (!((c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9'))) ok = false; }
                if (!ok) return null;
                list.Add(p);
            }
            return list;
        }

        void Retarget(string text)
        {
            string t = text ?? ""; bool now = false;
            if (t.StartsWith("지금: ")) { t = t.Substring(4); now = true; }
            List<string> keyParts = Parse(t);
            pre = now ? "지금" : "";
            if (keyParts == null) { plain = true; caps.Clear(); StopIdle(); Invalidate(); return; }
            plain = false;
            int common = 0;
            while (common < caps.Count && common < keyParts.Count && caps[common].Text == keyParts[common]) common++;
            if (common == keyParts.Count && common == caps.Count) return;   // 같은 모양이면 그대로
            double at = Now;
            var next = new List<Cap>();
            for (int i = 0; i < keyParts.Count; i++)
            {
                if (i < common) next.Add(caps[i]);
                else next.Add(new Cap { Text = keyParts[i], Ghost = keyParts[i] == "…", Born = now ? at - 10000 : at + (i - common) * Fx.Ms(DropMs) });   // '지금' 키는 가만히 보여 줘요
            }
            caps.Clear(); caps.AddRange(next);
            // 새로 누른 키가 오면 앞의 판정은 지움
            state = 0; caption = ""; settled = null; settleAt = -1;
            if (Swap != null) Swap.Visible = false;
            stateAt = LastDrop();
            Go();
        }

        double LastDrop() { double m = Now; foreach (Cap c in caps) m = Math.Max(m, c.Born + Fx.Ms(DropMs)); return m; }

        // 판정이 나오면 키 모양이 다 떨어진 뒤에 체크·깜빡임을 보여 줘요
        internal void SetState(int s, string text, bool swap)
        {
            if (s == state && text == caption && (Swap == null || Swap.Visible == swap)) return;
            state = s; caption = text ?? ""; stateAt = LastDrop();
            if (Swap != null) Swap.Visible = swap && !plain;
            Go(); Invalidate();
        }

        // 키 모양·체크가 보인 뒤에(한 번) 부를 일 — 새 키를 누르면 취소돼요
        internal void WhenSettled(Action a) { settled = a; settleAt = Math.Max(Now, stateAt) + Fx.Ms(CheckMs) + HoldMs; Go(); }
        internal void CancelSettle() { settled = null; settleAt = -1; }

        // 점검용
        internal int Shown { get { double n = Now; int c = 0; foreach (Cap x in caps) if (n - x.Born >= Fx.Ms(DropMs)) c++; return c; } }
        internal int CapCount { get { return caps.Count; } }
        internal int StateId { get { return state; } }
        internal string Caption { get { return caption; } }
        internal bool Running { get { return tick.Enabled; } }
        internal bool IsPlain { get { return plain; } }
        internal float ShakeOffset;   // 8차 점검용: 마지막으로 그린 때의 가로 흔들림(픽셀)

        void Go() { if (!tick.Enabled && IsHandleCreated) tick.Start(); Invalidate(); }
        void StopIdle() { tick.Stop(); }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); if (NeedsFrames()) tick.Start(); }
        protected override void OnHandleDestroyed(EventArgs e) { tick.Stop(); base.OnHandleDestroyed(e); }
        protected override void Dispose(bool disposing) { if (disposing) { tick.Dispose(); capFont.Dispose(); noteFont.Dispose(); subFont.Dispose(); } base.Dispose(disposing); }

        bool NeedsFrames()
        {
            double n = Now;
            foreach (Cap c in caps) if (n < c.Born + Fx.Ms(DropMs)) return true;
            if (state != 0 && n < stateAt + Fx.Ms(PulseMs) + Fx.Ms(CheckMs)) return true;
            return settled != null;
        }

        void Tock()
        {
            if (IsDisposed) return;
            if (settled != null && Now >= settleAt) { Action a = settled; settled = null; settleAt = -1; try { a(); } catch (Exception e) { Store.Log("키 모양 " + e.Message); } if (IsDisposed) return; }
            Invalidate();
            if (!NeedsFrames()) tick.Stop();
        }

        // ── 그리기 ──
        protected override void OnPaint(PaintEventArgs e)
        {
            if (plain) { base.OnPaint(e); return; }
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            double now = Now; float k = DeviceDpi / 96f;
            Color face = Theme.Dark ? ControlPaint.Light(Theme.Panel, 0.25f) : Color.White;
            Color edge = Theme.AccentText;
            float capH = 32 * k, gap = 20 * k, y0 = (RowH * k - capH) / 2;
            // 폭 재기
            var widths = new List<float>();
            float total = 0;
            for (int i = 0; i < caps.Count; i++)
            {
                float w = Math.Max(36 * k, TextRenderer.MeasureText(caps[i].Text, capFont, Size.Empty, TextFormatFlags.NoPadding).Width + 24 * k);
                widths.Add(w); total += w + (i > 0 ? gap : 0);
            }
            float badge = 26 * k;
            float x = (Width - total) / 2f - (state == 1 ? (badge + 12 * k) / 2f : 0);
            ShakeOffset = 0f;
            if (state == 2 && now >= stateAt && now - stateAt < Fx.Ms(KeyShakeFx.Ms) && Fx.On("keyshake"))
                ShakeOffset = KeyShakeFx.Offset((float)((now - stateAt) / Fx.Ms(KeyShakeFx.Ms)), k);   // 8차 · 겹치는 키면 키 모양이 좌우로 떨려요
            x += ShakeOffset;
            if (pre.Length > 0) using (var br = new SolidBrush(Theme.Sub)) g.DrawString(pre, subFont, br, 14 * k, y0 + capH / 2 - subFont.Height / 2f);
            for (int i = 0; i < caps.Count; i++)
            {
                Cap c = caps[i];
                if (i > 0) TextRenderer.DrawText(g, "+", subFont, new Rectangle((int)(x - gap), (int)y0, (int)gap, (int)capH), Theme.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                double e0 = (now - c.Born) / Fx.Ms(DropMs);
                if (e0 >= 0)
                {
                    float p = Fx.Ease((float)Math.Min(1, e0));
                    float yy = y0 - (1 - p) * 14 * k;
                    var r = new RectangleF(x, yy, widths[i], capH);
                    int a = (int)(255 * p);
                    DrawCap(g, r, c, face, edge, a, k);
                }
                x += widths[i] + gap;
            }
            float capsRight = x - gap;
            // 판정: 체크(안 겹침) · 주황 깜빡임(겹침)
            double since = now - stateAt;
            if (state == 1 && since >= 0)
            {
                float t = Fx.Ease((float)Math.Min(1, since / Fx.Ms(CheckMs)));
                Color green = Theme.Tone(Color.FromArgb(40, 140, 80));
                var circle = new RectangleF(capsRight + 14 * k, RowH * k / 2 - badge / 2, badge, badge);
                using (var br = new SolidBrush(Color.FromArgb((int)(255 * t), green))) g.FillEllipse(br, circle);
                float side = badge * 0.62f;
                Anim.DrawCheck(g, Color.White, circle.X + (badge - side) / 2, circle.Y + (badge - side) / 2, side, t);
            }
            if (state == 2 && since >= 0)
            {
                Color orange = Theme.Tone(Color.FromArgb(190, 120, 20));
                double pulse = since / Fx.Ms(PulseMs);
                int alpha = pulse >= 1 ? 255 : (int)(255 * (0.35 + 0.65 * Math.Abs(Math.Sin(pulse * Math.PI * 2.5))));   // 두세 번 깜빡이고 주황 테두리로 남음
                using (var pen = new Pen(Color.FromArgb(alpha, orange), 2.4f * k)) g.DrawRectangle(pen, 1.2f * k, 1.2f * k, Width - 2.4f * k, Height - 2.4f * k);
            }
            // 아랫줄: 설명(처음엔 안내 · 판정이 나오면 그 뜻)
            if (Height > RowH * k + 4)
            {
                string note; Color noteCol;
                if (state == 0) { note = caps.Count > 0 && caps[caps.Count - 1].Ghost ? "계속 눌러 보세요" : "누른 키가 키 모양으로 하나씩 떨어져요"; noteCol = Theme.Sub; }
                else if (since < 0) { note = ""; noteCol = Theme.Sub; }
                else { note = caption; noteCol = state == 1 ? Theme.Tone(Color.FromArgb(40, 140, 80)) : state == 2 ? Theme.Tone(Color.FromArgb(190, 120, 20)) : Theme.Sub; }
                int right = Swap != null && Swap.Visible ? Swap.Left - 8 : Width - 12;
                var box = new Rectangle((int)(14 * k), (int)(RowH * k), Math.Max(10, right - (int)(14 * k)), (int)(NoteH * k));
                TextRenderer.DrawText(g, note, state == 0 ? subFont : noteFont, box, noteCol, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }

        // 키 한 개: 둥근 몸통 + 아래쪽 두꺼운 밑선(눌리는 키 느낌) + 글자
        void DrawCap(Graphics g, RectangleF r, Cap c, Color face, Color edge, int alpha, float k)
        {
            float rad = 7 * k;
            using (var path = Round(r, rad))
            {
                using (var br = new SolidBrush(Color.FromArgb(alpha, face))) g.FillPath(br, path);
                if (c.Ghost)
                {
                    using (var pen = new Pen(Color.FromArgb(alpha, Theme.Sub), 1.4f * k) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, path);
                }
                else
                {
                    using (var pen = new Pen(Color.FromArgb(alpha, edge), 1.6f * k)) g.DrawPath(pen, path);
                    using (var pen = new Pen(Color.FromArgb(alpha, edge), 3.4f * k) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(pen, r.Left + rad, r.Bottom - 1.2f * k, r.Right - rad, r.Bottom - 1.2f * k);
                }
            }
            Color ink = Color.FromArgb(alpha, c.Ghost ? Theme.Sub : Theme.Ink);
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
            using (var br = new SolidBrush(ink)) g.DrawString(c.Text, capFont, br, new RectangleF(r.X, r.Y - 1 * k, r.Width, r.Height), sf);
        }

        static GraphicsPath Round(RectangleF r, float d)
        {
            var p = new GraphicsPath(); d = Math.Min(d * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }
    }

    // E) 캡처 모서리: 영역 캡처를 끝내면 찍힌 곳의 네 모서리에 스킨 색 ㄱ자 표시가 잠깐(0.52초) 나타났다가 짧아지며 사라져요.
    //    화면을 번쩍이게 하지 않고, 미리보기는 그대로 남아요. 네 모서리마다 작은 창 하나씩(큰 화면이어도 가벼움)
    //    · 마우스 클릭 통과 · 캡처에 안 찍힘 · 움직일 때만 타이머가 돌고 끝나면 모두 없앰
    internal static class CornerFx
    {
        internal const int Ms = 520;
        static Run cur;
        internal static bool Active { get { return cur != null; } }   // 점검용
        internal static bool TimerOn { get { return cur != null && cur.TimerOn; } }
        internal static int Windows { get { return cur == null ? 0 : cur.Count; } }

        // area = 찍힌 범위(화면 좌표). 효과를 못 쓰면(꺼짐·캡처 제외를 못 믿음) 아무 일도 안 해요.
        internal static void Show(Rectangle area)
        {
            if (!Fx.On("corners") || area.Width < 2 || area.Height < 2) return;
            if (cur != null) cur.Finish();
            Run r = null;
            try { r = new Run(area); if (!r.Safe) { r.Dispose(); return; } }
            catch (Exception e) { Store.Log("캡처 모서리 " + e.Message); if (r != null) r.Dispose(); return; }
            cur = r;
            try { r.Go(); }
            catch (Exception e) { Store.Log("캡처 모서리 시작 " + e.Message); r.Finish(); }   // 효과가 못 돌아도 캡처(복사·저장)는 그대로 이어져요
        }

        sealed class Run : IDisposable
        {
            readonly FxLayer[] layers = new FxLayer[4];
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
            readonly long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            readonly Rectangle box; readonly int total; readonly double[] ks = new double[4]; readonly float[] arms = new float[4]; readonly Rectangle[] screens = new Rectangle[4];
            bool done;
            internal Run(Rectangle box)
            {
                this.box = box; total = Fx.Ms(Ms);
                for (int i = 0; i < 4; i++)
                {
                    Point corner = new Point((i & 1) == 0 ? box.Left : box.Right - 1, (i & 2) == 0 ? box.Top : box.Bottom - 1);
                    ks[i] = MultiMon.ScaleAt(corner);   // 모서리마다 그 모니터의 배율로
                    arms[i] = (float)Math.Max(8, Math.Min(36 * ks[i], Math.Min(box.Width, box.Height) / 3.0));
                    screens[i] = Screen.FromPoint(corner).Bounds;   // 화면 가장자리에 닿은 모서리가 잘리지 않게
                    layers[i] = new FxLayer();
                }
            }
            internal bool Safe { get { foreach (FxLayer l in layers) if (!l.Safe) return false; return true; } }
            internal bool TimerOn { get { return !done && tick.Enabled; } }
            internal int Count { get { int n = 0; foreach (FxLayer l in layers) if (l != null && !l.IsDisposed && l.Visible) n++; return n; } }
            double Elapsed { get { return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; } }

            internal void Go() { tick.Tick += delegate { Step(); }; tick.Start(); Step(); }

            void Step()
            {
                if (done) return;
                double e = Elapsed;
                if (e >= total || !Fx.On("corners")) { Finish(); return; }   // 도중에 끄면 바로 걷어요
                try { Paint((float)(e / total)); }
                catch (Exception ex) { Store.Log("캡처 모서리 그리기 " + ex.Message); Finish(); }
            }

            // 앞 30% 동안 바깥에서 안쪽으로 자리를 잡으며 나타나고, 뒤 70% 동안 짧아지며 옅어져 사라져요
            void Paint(float t)
            {
                float appear = Fx.Ease(Math.Min(1f, t / 0.3f));
                float s = t < 0.3f ? 0f : (t - 0.3f) / 0.7f;
                float a = t < 0.3f ? appear : 1f - s * s;
                for (int i = 0; i < 4; i++)
                {
                    double k = ks[i]; float arm = arms[i];
                    float len = t < 0.3f ? arm * (0.55f + 0.45f * appear) : arm * (1f - 0.7f * Fx.Ease(s));
                    float off = (float)(2 * k) + (t < 0.3f ? (1f - appear) * (float)(8 * k) : 0f);   // 모서리 바깥쪽으로 살짝
                    float pad = (float)(10 * k), w = (float)(3.2 * k);
                    int dx = (i & 1) == 0 ? 1 : -1, dy = (i & 2) == 0 ? 1 : -1;   // 0 왼위 · 1 오른위 · 2 왼아래 · 3 오른아래
                    float edge = (float)(w / 2 + 2.3);   // 범위가 화면 끝에 닿으면 꼭짓점을 화면 안쪽으로 당겨 두 획이 모두 보이게
                    Rectangle sc = screens[i];
                    float cx = (dx > 0 ? box.Left : box.Right) - dx * off, cy = (dy > 0 ? box.Top : box.Bottom) - dy * off;
                    cx = Math.Min(Math.Max(cx, sc.Left + edge), sc.Right - edge); cy = Math.Min(Math.Max(cy, sc.Top + edge), sc.Bottom - edge);
                    int size = (int)Math.Ceiling(arm + off + 2 * pad + (float)(8 * k));
                    float x0 = Math.Min(cx, cx + dx * arm) - pad, y0 = Math.Min(cy, cy + dy * arm) - pad;
                    Rectangle area = new Rectangle((int)Math.Floor(x0), (int)Math.Floor(y0), size, size);
                    layers[i].Draw(area, delegate(Graphics g)
                    {
                        var pts = new PointF[] { new PointF(cx + dx * len, cy), new PointF(cx, cy), new PointF(cx, cy + dy * len) };
                        using (var wide = new Pen(Color.FromArgb((int)(215 * a), 255, 255, 255), w + 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                            g.DrawLines(wide, pts);
                        using (var pen = new Pen(Color.FromArgb((int)(255 * a), Fx.Ink), w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                            g.DrawLines(pen, pts);
                    });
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
                foreach (FxLayer l in layers) { try { if (l != null) { l.Close(); l.Dispose(); } } catch { } }
            }
        }
    }

    // F) 목록 자리: 매크로 편집의 동작 줄을 끌어다 놓거나 ↑↓ 로 옮기면, 옮긴 줄과 밀려난 줄이 0.32초 동안 자리를 바꾸며 움직여요.
    //    목록은 이미 새 순서로 바뀐 뒤라 그림은 '옛 자리 → 새 자리'로 미끄러지는 줄 복사본일 뿐이에요(마지막엔 옅어지며 진짜 줄과 겹쳐 사라져요).
    //    마우스 클릭 통과 · 캡처 제외 · 목록이 스크롤되거나 창이 닫히거나 접히면 바로 걷음 · 끄면 예전처럼 바로 바뀜
    internal static class RowSwapFx
    {
        internal const int Ms = 320;
        static Run cur;
        internal static bool Active { get { return cur != null; } }   // 점검용
        internal static bool TimerOn { get { return cur != null && cur.TimerOn; } }
        internal static int Moving { get { return cur == null ? 0 : cur.MovingCount; } }

        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        // oldIndex[새 번호] = 그 줄이 옮기 전에 있던 번호. 목록은 이미 새 순서로 다시 그려진 뒤에 불러요.
        // 효과를 못 쓰면(꺼짐·안전하지 않음·보이는 줄이 없음) 아무 일도 안 해요. 어떤 경우에도 예외를 밖으로 안 내요.
        internal static void Play(ListView list, int[] oldIndex)
        {
            try
            {
                if (!Fx.On("rows") || list == null || oldIndex == null || list.IsDisposed || !list.IsHandleCreated || !list.Visible || list.Items.Count != oldIndex.Length || list.Items.Count > 600) return;
                if (cur != null) cur.Finish();
                Run r = null;
                try { r = new Run(list, oldIndex); if (r.MovingCount == 0 || !r.Safe) { r.Dispose(); return; } }
                catch (Exception e) { Store.Log("목록 자리 " + e.Message); if (r != null) r.Dispose(); return; }
                cur = r;
                try { r.Go(); } catch (Exception e) { Store.Log("목록 자리 시작 " + e.Message); r.Finish(); }
            }
            catch (Exception e) { Store.Log("목록 자리 " + e.Message); }
        }

        sealed class Row { internal int New; internal float FromTop, ToTop, X; internal bool Mine; internal string[] Cells; internal int H, W; }

        sealed class Run : IDisposable
        {
            readonly FxLayer layer = new FxLayer();
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
            readonly long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            ListView list; Form form; int total, topIndex, scrollX; ListViewItem firstItem;
            readonly List<Row> rows = new List<Row>();
            Rectangle clip;   // 목록 안에서 줄이 보이는 곳(머리글 아래) · 화면 좌표
            Point origin;     // 목록 왼위 모서리의 화면 좌표
            int[] widths; Font font; double k = 1; bool done;
            internal Run(ListView list, int[] old)
            {
                try { Setup(list, old); } catch { Dispose(); throw; }
            }
            void Setup(ListView list, int[] old)
            {
                this.list = list; form = list.FindForm(); total = Fx.Ms(Ms);
                topIndex = list.TopItem == null ? 0 : list.TopItem.Index;
                scrollX = list.Items.Count > 0 ? list.Items[0].Bounds.X : 0; firstItem = list.Items.Count > 0 ? list.Items[0] : null;
                origin = list.PointToScreen(Point.Empty);
                k = MultiMon.ScaleAt(origin);
                int head = 0;
                IntPtr hh = SendMessage(list.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero);   // LVM_GETHEADER
                RECT hr; if (hh != IntPtr.Zero && GetWindowRect(hh, out hr)) head = hr.B - hr.T;
                clip = new Rectangle(origin.X, origin.Y + head, list.ClientSize.Width, Math.Max(0, list.ClientSize.Height - head));
                widths = new int[list.Columns.Count]; for (int c = 0; c < widths.Length; c++) widths[c] = list.Columns[c].Width;
                font = (Font)list.Font.Clone();
                for (int i = 0; i < old.Length; i++)
                {
                    int o = old[i]; if (o < 0 || o >= old.Length || o == i) continue;
                    Rectangle to = list.Items[i].Bounds, from = list.Items[o].Bounds;
                    // 이 동안 보이는 곳과 하나도 안 겹치는 줄은 그리지 않아요
                    Rectangle a = new Rectangle(origin.X + to.X, origin.Y + to.Y, to.Width, to.Height), b = new Rectangle(origin.X + from.X, origin.Y + from.Y, from.Width, from.Height);
                    if (!clip.IntersectsWith(a) && !clip.IntersectsWith(b)) continue;
                    var row = new Row { New = i, FromTop = origin.Y + from.Y, ToTop = origin.Y + to.Y, X = origin.X + to.X, Mine = list.Items[i].Selected, H = to.Height, W = to.Width };
                    ListViewItem it = list.Items[i]; row.Cells = new string[it.SubItems.Count];
                    for (int c = 0; c < row.Cells.Length; c++) row.Cells[c] = it.SubItems[c].Text;
                    rows.Add(row);
                }
                layer.Hide();
            }
            internal int MovingCount { get { return rows.Count; } }
            internal bool Safe { get { return layer.Safe; } }
            internal bool TimerOn { get { return !done && tick.Enabled; } }
            double Elapsed { get { return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; } }

            internal void Go() { tick.Tick += delegate { Step(); }; tick.Start(); Step(); }

            void Step()
            {
                if (done) return;
                double e = Elapsed;
                bool gone = list.IsDisposed || !list.IsHandleCreated || !list.Visible || form == null || form.IsDisposed || !form.Visible || form.WindowState == FormWindowState.Minimized
                    || (list.TopItem == null ? 0 : list.TopItem.Index) != topIndex || list.PointToScreen(Point.Empty) != origin
                    || list.Items.Count == 0 || !object.ReferenceEquals(list.Items[0], firstItem) || list.Items[0].Bounds.X != scrollX;   // 스크롤하거나 창이 닫히거나 접히거나 목록이 다시 그려지면 바로 걷어요
                if (e >= total || !Fx.On("rows") || gone) { Finish(); return; }
                try { Paint((float)(e / total)); }
                catch (Exception ex) { Store.Log("목록 자리 그리기 " + ex.Message); Finish(); }
            }

            void Paint(float t)
            {
                float f = Fx.Ease(Math.Min(1f, t / 0.85f));          // 앞 85%: 미끄러져 자리 잡기
                float alpha = t < 0.75f ? 1f : Math.Max(0f, 1f - (t - 0.75f) / 0.25f);   // 마지막 25%: 옅어지며 진짜 줄과 겹쳐 사라짐
                Rectangle area = clip; if (area.Width < 1 || area.Height < 1) { Finish(); return; }
                layer.Draw(area, delegate(Graphics g)
                {
                    using (var tmp = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppPArgb))
                    {
                        tmp.SetResolution(96, 96);
                        using (Graphics tg = Graphics.FromImage(tmp))
                        {
                            tg.SmoothingMode = SmoothingMode.AntiAlias;
                            tg.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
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
                // 움직이는 줄의 옛 칸과 새 칸은 먼저 목록 바탕색으로 덮어 같은 줄이 두 군데 보이지 않게(사이에 가만히 있는 줄은 그대로)
                using (var back = new SolidBrush(list.BackColor))
                    foreach (Row r in rows) { g.FillRectangle(back, r.X, r.FromTop, r.W, r.H); g.FillRectangle(back, r.X, r.ToTop, r.W, r.H); }
                foreach (Row r in rows.Where(x => !x.Mine)) DrawRow(g, r, f);
                foreach (Row r in rows.Where(x => x.Mine)) DrawRow(g, r, f);
            }

            void DrawRow(Graphics g, Row r, float f)
            {
                float y = r.FromTop + (r.ToTop - r.FromTop) * f;
                var box = new RectangleF(r.X, y, r.W, r.H);
                using (var back = new SolidBrush(list.BackColor)) g.FillRectangle(back, box);
                if (r.Mine)
                {
                    using (var tint = new SolidBrush(Color.FromArgb(46, Fx.Ink))) g.FillRectangle(tint, box);
                    using (var pen = new Pen(Fx.Ink, (float)(1.6 * k))) g.DrawRectangle(pen, box.X + 0.8f, box.Y + 0.8f, box.Width - 1.6f, box.Height - 1.6f);
                }
                float x = r.X;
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

    // H) 스킨 색바꿈: 설정 › 화면 꾸미기에서 '대표 색'을 고르면 바로 아래 미리보기의 버튼과 고른 칸 색이 0.40초 동안 함께 새 색으로 바뀌어요.
    //    글자와 버튼 자리는 그대로이고 색만 달라져서 지금 고른 색을 바로 알 수 있어요(설정 창 전체는 [저장]할 때 바뀌어요).
    //    움직일 때만 타이머가 돌고 끝나면 멈춤 · 끄면 색이 바로 바뀜 · 마우스는 막지 않음(그냥 그림)
    internal sealed class SkinSample : Control
    {
        internal const int Ms = 400;
        Color shown, from, to, soft, softFrom, softTo; long t0; bool tweening;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
        int total;

        // 그 스킨의 고른 칸 바탕: 청록은 Theme.Load 가 쓰는 전용 색, 나머지는 대표색을 연하게 푼 색
        internal static Color SoftOf(string skin)
        {
            if (skin == "청록") return Theme.Dark ? Color.FromArgb(33, 56, 61) : Color.FromArgb(227, 241, 242);
            return PhoneUi.Look.Soft(AccentOf(skin));
        }

        // 그 스킨을 저장했을 때 버튼에 깔릴 대표색(흰 글자 4.6:1 이상이 되도록 Theme.Load 와 같은 보정)
        internal static Color AccentOf(string skin)
        {
            Color a = PhoneUi.Look.AccentFor(skin, Color.FromArgb(14, 100, 112));
            while (Theme.Ratio(a, Color.White) < 4.6) a = PhoneUi.Look.Mix(a, Color.Black, 0.03);
            return a;
        }
        internal Color Shown { get { return shown; } }
        internal Color Target { get { return to; } }
        internal bool Tweening { get { return tweening; } }
        internal bool TimerOn { get { return tick.Enabled; } }
        internal Color SoftNow { get { return soft; } }
        internal Color Outline { get { return PhoneUi.Look.Mix(shown, Theme.Ink, 0.5); } }

        internal SkinSample(ToolTip tips)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            total = Fx.Ms(Ms);
            Size = new Size(620, (int)(84 * Theme.Zoom)); Margin = new Padding(0, 6, 0, 12);
            BackColor = Theme.Panel;
            shown = from = to = AccentOf(Store.Get("화면.색", Theme.DefaultColor)); soft = softFrom = softTo = SoftOf(Store.Get("화면.색", Theme.DefaultColor));
            Tag = (Action<int>)delegate(int w) { Width = Math.Min(620, w); };   // 설정 카드 폭에 맞춤
            if (tips != null) tips.SetToolTip(this, "대표 색을 고르면 이 버튼과 고른 칸 색이 바로 바뀌어요. 눌러도 아무 일도 없는 미리보기예요. 마음에 들면 [저장]을 눌러 주세요.");
            tick.Tick += delegate { Step(); };
            Disposed += delegate { try { tick.Dispose(); } catch { } };
        }

        // 설정 창에서 값이 바뀔 때마다 불러요: 고른 대표색이 달라졌으면 새 색으로 바꿔요
        internal new void Refresh()
        {
            string skin = Store.Get("화면.색", Theme.DefaultColor);
            Color target = AccentOf(skin);
            Color targetSoft = SoftOf(skin);
            if (target == to && targetSoft == softTo) { if (tweening && !Fx.On("tint")) Settle(); else Invalidate(); return; }   // 도중에 끈 채 같은 색을 또 고르면 바로 끝냄
            total = Fx.Ms(Ms);   // 설정 창에서 빠르기를 바꿨을 수 있어 매번 다시 계산
            from = shown; to = target; softFrom = soft; softTo = targetSoft;
            if (!Fx.On("tint") || !IsHandleCreated || !Visible) { Settle(); return; }   // 끄면 바로
            t0 = System.Diagnostics.Stopwatch.GetTimestamp(); tweening = true; tick.Start(); Step();
        }

        void Settle() { shown = to; soft = softTo; tweening = false; tick.Stop(); Invalidate(); }

        void Step()
        {
            if (!tweening) return;
            if (!Fx.On("tint") || IsDisposed) { Settle(); return; }   // 도중에 끄면 바로 새 색
            double e = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (e >= total) { Settle(); return; }
            double k = Fx.Ease((float)(e / total));
            shown = PhoneUi.Look.Mix(from, to, k); soft = PhoneUi.Look.Mix(softFrom, softTo, k);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(BackColor);
            float z = Theme.Zoom;
            using (Font cap = Theme.Font(9f), body = Theme.Bold(10f))
            {
                TextRenderer.DrawText(g, "미리보기 · 눌러도 아무 일 없어요", cap, new Point((int)(2 * z), 0), Theme.Sub);
                var row = new RectangleF(2, 24 * z, Math.Max(40, Width - 8), 46 * z);
                PhoneUi.Look.FillRound(g, soft, row, 12);
                PhoneUi.Look.FillRound(g, shown, new RectangleF(row.X + 8, row.Y + 10 * z, 4, row.Height - 20 * z), 2);
                TextRenderer.DrawText(g, "고른 항목", body, new Rectangle((int)row.X + 22, (int)row.Y, (int)row.Width / 2, (int)row.Height), Theme.Ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                var btn = new RectangleF(row.Right - 96 * z, row.Y + 8 * z, 84 * z, row.Height - 16 * z);
                PhoneUi.Look.FillRound(g, shown, btn, 10);
                using (var path = PhoneUi.Look.Round(btn, 10)) using (var rim = new Pen(Outline, 1.2f)) g.DrawPath(rim, path);   // 어두운 카드 위의 어두운 버튼(먹색)도 윤곽이 보이게
                TextRenderer.DrawText(g, "실행", body, Rectangle.Round(btn), Color.White,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // M) 재생 끝 깃발: 매크로가 끝까지 잘 끝나면 재생 막대가 '재생 끝 · 동작 N개를 마쳤어요'로 바뀌고 작은 깃발이 0.48초 동안 펴져요.
    //    중간에 멈추거나 실패하면 깃발 없이 예전처럼 막대가 바로 사라져요 · 끄면 같은 글자가 바로 보이고 깃발은 이미 펴진 채예요
    //    막대는 클릭을 막지 않는 작은 창(글자 위주)이라 아래 창을 가리지 않고, 1.5초쯤 뒤 알아서 사라져요
    internal static class FlagFx
    {
        internal const int Ms = 480, HoldMs = 1500;
        static MacroBar lingering;
        static FlagMark mark;
        internal static MacroBar Lingering { get { return lingering != null && !lingering.IsDisposed ? lingering : null; } }
        internal static FlagMark Mark { get { return mark; } }

        // 새 재생이 시작되면 남은 '재생 끝' 막대를 바로 걷어요
        internal static void CloseLingering()
        {
            MacroBar b = lingering; lingering = null; mark = null;
            try { if (b != null && !b.IsDisposed) b.Close(); } catch { }
        }

        internal static string DoneText(int steps, int rounds)
        {
            return rounds > 1 ? "동작 " + steps + "개를 " + rounds + "번 마쳤어요" : "동작 " + steps + "개를 마쳤어요";
        }

        // 끝까지 잘 끝났을 때(화면 스레드). bar 를 닫는 대신 '재생 끝'으로 바꿔 잠시 남겨요
        internal static void Finish(MacroBar bar, int steps, int rounds)
        {
            CloseLingering();
            try
            {
                var m = new FlagMark(Fx.On("flag"));
                bar.ShowDone("재생 끝", DoneText(steps, rounds), m);
                lingering = bar; mark = m;
                m.Closed = delegate { if (lingering == bar) { lingering = null; mark = null; } try { if (!bar.IsDisposed) bar.Close(); } catch { } };
                m.Go();
            }
            catch { try { bar.Close(); } catch { } lingering = null; mark = null; }   // 효과가 잘못돼도 막대는 예전처럼 닫혀요
        }
    }

    internal sealed class FlagMark : Control
    {
        readonly bool animate; readonly int total;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
        long t0; double p;
        internal Action Closed;
        internal double Progress { get { return p; } }
        internal bool TimerOn { get { return tick.Enabled; } }
        internal bool Animating { get { return animate && p < 1; } }

        internal FlagMark(bool animate)
        {
            this.animate = animate; total = Fx.Ms(FlagFx.Ms);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Size = new Size(34, 34); TabStop = false;
            p = animate ? 0 : 1;
            tick.Tick += delegate { Step(); };
            Disposed += delegate { try { tick.Dispose(); } catch { } };
        }

        internal void Go()
        {
            t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            tick.Interval = animate ? 16 : FlagFx.HoldMs;
            tick.Start();
        }

        void Step()
        {
            if (IsDisposed) return;
            double e = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (animate && e < total) { p = Fx.Ease((float)(e / total)); Invalidate(); return; }
            if (p < 1) { p = 1; Invalidate(); }
            if (e >= total + FlagFx.HoldMs - 20 || !animate)
            {
                tick.Stop();
                if (Closed != null) { Action c = Closed; Closed = null; c(); }
                return;
            }
            if (tick.Interval != 100) tick.Interval = 100;   // 다 펴진 뒤엔 가끔만 확인(그림은 안 그려요)
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Parent != null ? Parent.BackColor : BackColor);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float s = Width / 34f;
            float px = 9 * s, top = 5 * s, bot = 29 * s, w = 18 * s * (float)p;
            using (var pen = new Pen(Color.White, 2.2f * s) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                g.DrawLine(pen, px, top, px, bot);
            if (w < 0.6f) return;
            float wave = 1.4f * s * (float)Math.Sin(p * Math.PI);
            var cloth = new[] {
                new PointF(px + 1f * s, top), new PointF(px + w * 0.5f, top - wave), new PointF(px + w, top + 1f * s),
                new PointF(px + w - 4f * s * (float)p, top + 7f * s), new PointF(px + w, top + 13f * s),
                new PointF(px + w * 0.5f, top + 14f * s + wave), new PointF(px + 1f * s, top + 14f * s) };
            using (var br = new SolidBrush(Color.White)) g.FillPolygon(br, cloth);
        }
    }

    // O) 반복 남은 숫자: 반복 재생(횟수를 정한 매크로)에서 한 바퀴를 마칠 때마다 재생 막대의 '남은 횟수 3 번'이 2 → 1 처럼 숫자만 위로 밀리며 바뀌어요(0.32초).
    //    글자와 막대 자리는 그대로예요 · 끄면 숫자가 바로 바뀜 · 움직일 때만 타이머가 돌고 끝나면 멈춤 · 클릭을 막지 않음
    internal sealed class CountSlide : Control
    {
        internal const int Ms = 320;
        int shown, prev, widest = 1; double p = 1; long t0; bool animating;
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
        int total;
        internal int Shown { get { return shown; } }
        internal int Prev { get { return prev; } }
        internal double Progress { get { return p; } }
        internal bool Animating { get { return animating; } }
        internal bool TimerOn { get { return tick.Enabled; } }

        internal CountSlide(int start)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Font = Theme.Bold(12f); TabStop = false; Size = new Size(118, 26);
            shown = prev = start; widest = start.ToString().Length;
            tick.Tick += delegate { Step(); };
            Disposed += delegate { try { tick.Dispose(); } catch { } };
        }

        // 남은 횟수가 바뀌었을 때(화면 스레드): 끄면 바로, 켜면 0.32초 동안 숫자만 위로 밀림
        internal void Set(int n)
        {
            if (n == shown && !animating) return;
            prev = shown; shown = n; widest = Math.Max(widest, Math.Max(shown.ToString().Length, prev.ToString().Length));   // 자리 폭은 지금까지 본 가장 긴 숫자에 맞춰 두어 
            total = Fx.Ms(Ms);
            if (!Fx.On("count") || !IsHandleCreated || !Visible) { Settle(); return; }
            p = 0; animating = true; t0 = System.Diagnostics.Stopwatch.GetTimestamp(); tick.Start(); Step();
        }

        void Settle() { p = 1; animating = false; tick.Stop(); Invalidate(); }

        void Step()
        {
            if (!animating) return;
            if (!Fx.On("count") || IsDisposed) { Settle(); return; }   // 도중에 끄면 바로 새 숫자
            double e = (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency;
            if (e >= total) { Settle(); return; }
            p = Fx.Ease((float)(e / total)); Invalidate();
        }

        protected override void OnParentBackColorChanged(EventArgs e) { base.OnParentBackColorChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Parent != null ? Parent.BackColor : BackColor);
            var flags = TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.PreserveGraphicsClipping;
            Size label = TextRenderer.MeasureText(g, "남은 횟수 ", Font, new Size(Width, Height), flags);
            Size digits = TextRenderer.MeasureText(g, new string((char)56, Math.Max(widest, shown.ToString().Length)), Font, new Size(Width, Height), flags);
            TextRenderer.DrawText(g, "남은 횟수 ", Font, new Rectangle(0, 0, label.Width, Height), Color.White, flags);
            int x = label.Width, w = digits.Width;
            var cell = new Rectangle(x, 0, w, Height);
            g.SetClip(cell);
            // 옛 숫자는 위로 나가고 새 숫자는 아래에서 올라와요
            int dy = (int)Math.Round(Height * p);
            if (p < 1) TextRenderer.DrawText(g, prev.ToString(), Font, new Rectangle(x, -dy, w, Height), Color.White, flags);
            TextRenderer.DrawText(g, shown.ToString(), Font, new Rectangle(x, Height - dy, w, Height), Color.White, flags);
            g.ResetClip();
            TextRenderer.DrawText(g, " 번", Font, new Rectangle(x + w, 0, Width - x - w, Height), Color.White, flags);
        }
    }

    // W) 매크로 삭제 접힘: 매크로를 지우면 지운 줄이 블라인드처럼 위아래로 접히며 옅어지고, 그 자리는 바로 '(비어 있음)'으로 보여요(0.40초).
    //    목록의 자리 번호(M1~M10)는 고정이라 아래 줄이 올라오지 않고 지운 줄만 접히며 사라져요(짐작: 시안의 '올라옴'은 이렇게 바꿨어요).
    //    삭제 안내와 [되살리기] 단추는 효과와 상관없이 바로 보여요 · 끄면 접힘 없이 바로 비어요 · 마우스는 막지 않음 · 끝나면 타이머·창 없앰
    internal static class DeleteFx
    {
        internal const int Ms = 400;
        static Run cur;
        internal static bool Active { get { return cur != null; } }
        internal static bool TimerOn { get { return cur != null && cur.TimerOn; } }
        internal static double LastProgress { get { return cur == null ? -1 : cur.Progress; } }

        // cells = 지우기 전 그 줄의 칸 글자 · 목록은 이미 새로 채워진 뒤에 불러요. 못 쓰면 아무 일도 안 해요(예외 안 냄)
        internal static void Play(ListView list, int index, string[] cells)
        {
            try
            {
                if (!Fx.On("delete") || list == null || cells == null || list.IsDisposed || !list.IsHandleCreated || !list.Visible || index < 0 || index >= list.Items.Count) return;
                if (cur != null) cur.Finish();
                Run r = null;
                try { r = new Run(list, index, cells); if (!r.Safe) { r.Dispose(); return; } }
                catch (Exception e) { Store.Log("삭제 접힘 " + e.Message); if (r != null) r.Dispose(); return; }
                cur = r;
                try { r.Go(); } catch (Exception e) { Store.Log("삭제 접힘 시작 " + e.Message); r.Finish(); }
            }
            catch (Exception e) { Store.Log("삭제 접힘 " + e.Message); }
        }

        sealed class Run : IDisposable
        {
            readonly FxLayer layer = new FxLayer();
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
            readonly long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            ListView list; Form form; string[] cells; int[] widths; Font font; Rectangle row, clip; Point origin; int total, topIndex; bool done, selected; double p;
            internal Run(ListView list, int index, string[] cells)
            {
                try
                {
                    this.list = list; this.cells = cells; form = list.FindForm(); total = Fx.Ms(Ms);
                    topIndex = list.TopItem == null ? 0 : list.TopItem.Index;
                    origin = list.PointToScreen(Point.Empty);
                    Rectangle b = list.Items[index].Bounds;
                    row = new Rectangle(origin.X + b.X, origin.Y + b.Y, b.Width, b.Height);
                    clip = new Rectangle(origin.X, origin.Y, list.ClientSize.Width, list.ClientSize.Height);
                    selected = list.Items[index].Selected;
                    widths = new int[list.Columns.Count]; for (int c = 0; c < widths.Length; c++) widths[c] = list.Columns[c].Width;
                    font = (Font)list.Font.Clone();
                    layer.Hide();
                }
                catch { Dispose(); throw; }
            }
            internal bool Safe { get { return layer.Safe && row.Height > 2 && clip.IntersectsWith(row); } }
            internal bool TimerOn { get { return !done && tick.Enabled; } }
            internal double Progress { get { return p; } }
            double Elapsed { get { return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; } }
            internal void Go() { tick.Tick += delegate { Step(); }; tick.Start(); Step(); }

            void Step()
            {
                if (done) return;
                double e = Elapsed;
                bool gone = list.IsDisposed || !list.IsHandleCreated || !list.Visible || form == null || form.IsDisposed || !form.Visible || form.WindowState == FormWindowState.Minimized
                    || (list.TopItem == null ? 0 : list.TopItem.Index) != topIndex || list.PointToScreen(Point.Empty) != origin;
                if (e >= total || !Fx.On("delete") || gone) { Finish(); return; }
                p = Fx.Ease((float)(e / total));
                try
                {
                    Rectangle area = Rectangle.Intersect(row, clip); if (area.Width < 1 || area.Height < 1) { Finish(); return; }
                    float f = (float)p, alpha = 1f - f;
                    layer.Draw(area, delegate(Graphics g)
                    {
                        float h = row.Height * (1f - f), y = row.Y + (row.Height - h) / 2f;   // 가운데로 접힘
                        g.SetClip(new RectangleF(row.X, y, row.Width, h));
                        using (var back = new SolidBrush(Color.FromArgb((int)(235 * alpha), list.BackColor))) g.FillRectangle(back, row);
                        if (selected) using (var tint = new SolidBrush(Color.FromArgb((int)(60 * alpha), Fx.Ink))) g.FillRectangle(tint, row);
                        float x = row.X;
                        using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                        using (var ink = new SolidBrush(Color.FromArgb((int)(255 * alpha), list.ForeColor)))
                            for (int c = 0; c < cells.Length && c < widths.Length; c++)
                            {
                                g.DrawString(cells[c], font, ink, new RectangleF(x + 6, row.Y, Math.Max(1, widths[c] - 8), row.Height), sf);
                                x += widths[c];
                            }
                        g.ResetClip();
                    });
                }
                catch (Exception ex) { Store.Log("삭제 접힘 그리기 " + ex.Message); Finish(); }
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

    // X) 캡처 저장 완료 문서: 캡처를 파일로 저장하면 알림 아래 줄에 작은 문서 아이콘이 나오고, 접힌 모서리가 0.44초 동안 펴져요.
    //    파일 이름과 저장 위치, [폴더 열기] 단추는 효과와 상관없이 바로 보여요 · 끄면 모서리가 처음부터 펴진 채예요
    //    움직일 때만 타이머가 돌고 끝나면 멈춤 · 알림 창은 초점을 안 뺏어요(단추 말고 다른 곳을 누르면 알림이 닫혀요)
    internal static class FileFoldFx
    {
        internal const int Ms = 440;

        // f: 0 = 모서리가 크게 접힌 모습 · 1 = 다 펴진 보통 문서 모양. r 안(세로로 긴 사각형)에 그려요
        internal static void Draw(Graphics g, RectangleF r, float f, Color ink)
        {
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            float c = r.Width * (0.62f - 0.34f * f);   // 접힌 모서리 크기
            var page = new[] { new PointF(r.X, r.Y), new PointF(r.Right - c, r.Y), new PointF(r.Right, r.Y + c), new PointF(r.Right, r.Bottom), new PointF(r.X, r.Bottom) };
            using (var pen = new Pen(ink, 1.7f) { LineJoin = LineJoin.Round })
            {
                g.DrawPolygon(pen, page);
                var flap = new[] { new PointF(r.Right - c, r.Y), new PointF(r.Right - c, r.Y + c), new PointF(r.Right, r.Y + c) };
                using (var fill = new SolidBrush(Color.FromArgb(70 + (int)(60 * (1 - f)), ink))) g.FillPolygon(fill, flap);
                g.DrawPolygon(pen, flap);
                int a = (int)(255 * (0.25f + 0.75f * f));
                using (var line = new Pen(Color.FromArgb(a, ink), 1.5f))
                    for (int i = 0; i < 3; i++)
                    {
                        float y = r.Y + r.Height * (0.52f + 0.15f * i);
                        g.DrawLine(line, r.X + r.Width * 0.22f, y, r.Right - r.Width * 0.22f - (i == 2 ? r.Width * 0.2f : 0), y);
                    }
            }
            g.SmoothingMode = old;
        }
    }

    // Q) 복사 확인: 캡처 편집 창에서 [복사]가 잘 되면 아래 상태 줄 글자 앞에 작은 체크가 0.32초 동안 그려져요.
    //    체크는 그 줄 글자가 바뀔 때까지 남아요 · 끄면 체크 없이 글자만(예전 그대로) · 마우스는 막지 않음(글자 줄 안의 그림일 뿐)
    internal static class CopyCheckFx
    {
        internal const int Ms = 320;

        internal static bool Has(Label status) { return Find(status) != null; }
        internal static float Progress(Label status) { var m = Find(status); return m == null ? -1f : m.P; }
        internal static Rectangle MarkBounds(Label status) { var m = Find(status); return m == null ? Rectangle.Empty : m.Bounds; }
        internal static Color InkOn(Color back) { return Contrast(Fx.Ink, back) >= 3.0 ? Fx.Ink : (Luma(back) > 0.5 ? Theme.Header : Color.White); }

        // 복사가 잘 됐을 때: status 에 새 글자를 넣은 뒤 불러요. 못 쓰는 때(끔·매크로 재생 중)는 아무 일도 안 해요
        internal static void Show(Label status)
        {
            try
            {
                if (status == null || status.IsDisposed || !Anim.Can("copycheck")) { Clear(status); return; }
                Mark m = Find(status);
                if (m == null)
                {
                    int side = Math.Max(16, status.Font.Height);
                    m = new Mark(side, status.Padding);
                    m.Location = new Point(status.Padding.Left, status.Padding.Top + Math.Max(0, (status.Font.Height - side) / 2));
                    status.Padding = new Padding(status.Padding.Left + side + 6, status.Padding.Top, status.Padding.Right, status.Padding.Bottom);
                    status.Controls.Add(m);
                }
                m.BackColor = status.BackColor; m.Ink = InkOn(status.BackColor);
                Anim.Run(m, "copycheck", Ms, t => { m.P = t; m.Invalidate(); });
            }
            catch (Exception e) { Store.Log("복사 체크 " + e.Message); }
        }

        // 다른 글자로 바뀔 때(복사 실패·저장 등): 체크를 치우고 글자 자리를 원래대로
        internal static void Clear(Label status)
        {
            try
            {
                Mark m = status == null ? null : Find(status);
                if (m == null) return;
                status.Padding = m.Saved; status.Controls.Remove(m); m.Dispose();
            }
            catch (Exception e) { Store.Log("복사 체크 치우기 " + e.Message); }
        }

        static Mark Find(Label status)
        {
            if (status == null || status.IsDisposed) return null;
            foreach (Control c in status.Controls) { var m = c as Mark; if (m != null) return m; }
            return null;
        }
        static double Luma(Color c) { return (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0; }
        static double Lin(int v) { double s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        internal static double Contrast(Color a, Color b)
        {
            double la = 0.2126 * Lin(a.R) + 0.7152 * Lin(a.G) + 0.0722 * Lin(a.B), lb = 0.2126 * Lin(b.R) + 0.7152 * Lin(b.G) + 0.0722 * Lin(b.B);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        sealed class Mark : Control
        {
            internal float P; internal Color Ink = Color.Black; internal readonly Padding Saved;
            internal Mark(int side, Padding saved) { Saved = saved; Size = new Size(side, side); TabStop = false; SetStyle(ControlStyles.Selectable, false); AccessibleRole = AccessibleRole.None; }
            protected override void OnPaint(PaintEventArgs e) { Anim.DrawCheck(e.Graphics, Ink, 0, 0, Width, P); }
        }
    }

    // R) 녹화 일시정지: 녹화 막대의 [일시정지]를 누르면 경과 시간이 멈추고, 빨간 점이 있던 자리에 일시정지 두 줄이 양쪽에서 가운데로 모여요(0.36초).
    //    '일시정지' 글자와 멈춘 시간은 효과와 상관없이 바로 보여요 · 끄면 두 줄이 처음부터 모인 모습 · 마우스를 막지 않음(막대 안의 그림일 뿐)
    internal static class PauseFx
    {
        internal const int Ms = 360;

        // 두 줄을 box 안에 그려요. t: 0 = 양쪽으로 벌어지고 옅음 · 1 = 가운데로 모인 일시정지 모양
        internal static void Draw(Graphics g, RectangleF box, float t, Color ink)
        {
            t = Math.Min(1f, Math.Max(0f, t));
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            float bw = box.Width * 0.30f, cx = box.X + box.Width / 2f;
            float off = box.Width * (0.80f - 0.50f * t);   // 가운데에서 두 줄 가운데까지의 거리
            int alpha = (int)(255 * (0.25f + 0.75f * t));
            using (var b = new SolidBrush(Color.FromArgb(alpha, ink)))
                foreach (int side in new[] { -1, 1 })
                    using (var path = Round(new RectangleF(cx + side * off - bw / 2f, box.Y, bw, box.Height), bw / 2f)) g.FillPath(b, path);
            g.SmoothingMode = old;
        }
        // 두 줄이 모이는 간격 · 점검용: 가운데에서 한 줄 가운데까지의 거리 비율(box 폭 기준)
        internal static float Offset(float t) { t = Math.Min(1f, Math.Max(0f, t)); return 0.80f - 0.50f * t; }

        static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = Math.Min(rad * 2f, Math.Min(r.Width, r.Height));
            p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
            return p;
        }
    }

    // S) 창 고정: '항상 위'로 창을 고정하면 알림 글 앞에 작은 핀이 위에서 아래로 0.28초 동안 내려앉아요(끝에서 살짝 눌림).
    //    '현재 창을 항상 위에 표시해요' 글자는 효과와 상관없이 바로 보여요 · 끄면 핀 없이 글자만(예전 그대로) · 알림은 마우스를 막지 않고 초점을 안 뺏어요
    internal static class PinFx
    {
        internal const int Ms = 280;

        // side x side 칸 안에 핀을 그려요. t: 0 = 위에서 옅게 · 1 = 자리에 앉음 (앉을 때 0.82 → 1 에서 살짝 눌렸다 올라와요)
        internal static void Draw(Graphics g, Color ink, float x, float y, float side, float t)
        {
            t = Math.Min(1f, Math.Max(0f, t));
            float drop = (1f - Fx.Ease(t)) * side * 0.55f;                       // 떨어질 거리
            float press = t > 0.7f ? (float)Math.Sin((t - 0.7f) / 0.3f * Math.PI) * side * 0.06f : 0f;   // 앉을 때 살짝 눌림
            float oy = y - drop + press, cx = x + side / 2f;
            int alpha = (int)(255 * Math.Min(1f, 0.2f + t * 2.2f));
            var old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fill = new SolidBrush(Color.FromArgb(alpha, ink)))
            using (var pen = new Pen(Color.FromArgb(alpha, ink), Math.Max(1.5f, side * 0.1f)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.FillRectangle(fill, cx - side * 0.26f, oy + side * 0.04f, side * 0.52f, side * 0.14f);   // 머리
                g.FillPolygon(fill, new[] { new PointF(cx - side * 0.17f, oy + side * 0.18f), new PointF(cx + side * 0.17f, oy + side * 0.18f), new PointF(cx + side * 0.23f, oy + side * 0.52f), new PointF(cx - side * 0.23f, oy + side * 0.52f) });   // 몸통
                g.DrawLine(pen, cx - side * 0.34f, oy + side * 0.54f, cx + side * 0.34f, oy + side * 0.54f);   // 받침
                g.DrawLine(pen, cx, oy + side * 0.56f, cx, y + side * 0.94f);                                   // 바늘(끝은 제자리에 박힘)
            }
            g.SmoothingMode = old;
        }
    }

    // T) 이름 확정: 매크로 이름을 고쳐 쓰고 Enter 를 누르거나 다른 곳으로 넘어가면, 이름 칸 둘레의 테두리가 양쪽 모서리로 접히며 0.40초 만에 사라져요.
    //    목록의 같은 줄에는 새 이름이 이미 바로 보여요(글자는 효과와 상관없음) · 끄면 테두리 없이 바로 확정 · 마우스는 막지 않음 · 끝나면 타이머·창 없앰
    internal static class NameFoldFx
    {
        internal const int Ms = 400;
        static Run cur;
        internal static bool Active { get { return cur != null; } }
        internal static bool TimerOn { get { return cur != null && cur.TimerOn; } }
        internal static double LastProgress { get { return cur == null ? -1 : cur.Progress; } }
        internal static Rectangle LastFrame { get { return cur == null ? Rectangle.Empty : cur.Frame; } }

        // box = 이름 칸 · 못 쓰면 아무 일도 안 해요(예외 안 냄)
        internal static void Play(Control box)
        {
            try
            {
                if (!Fx.On("namefold") || box == null || box.IsDisposed || !box.IsHandleCreated || !box.Visible || box.Width < 20 || box.Height < 10) return;
                if (cur != null) cur.Finish();
                Run r = null;
                try { r = new Run(box); if (!r.Safe) { r.Dispose(); return; } }
                catch (Exception e) { Store.Log("이름 확정 " + e.Message); if (r != null) r.Dispose(); return; }
                cur = r;
                try { r.Go(); } catch (Exception e) { Store.Log("이름 확정 시작 " + e.Message); r.Finish(); }
            }
            catch (Exception e) { Store.Log("이름 확정 " + e.Message); }
        }

        // f: 0 = 칸을 온통 두른 테두리 · 1 = 다 접혀 사라짐. 모서리마다 ㄱ자 두 팔이 짧아져요
        internal static void Draw(Graphics g, Rectangle r, float f, Color ink)
        {
            float ha = r.Width / 2f * (1f - f), va = r.Height / 2f * (1f - f);
            if (ha < 1f || va < 1f) return;
            float x0 = r.Left + 0.5f, y0 = r.Top + 0.5f, x1 = r.Right - 0.5f, y1 = r.Bottom - 0.5f;
            Fx.Halo(g, pen =>
            {
                g.DrawLines(pen, new[] { new PointF(x0, y0 + va), new PointF(x0, y0), new PointF(x0 + ha, y0) });
                g.DrawLines(pen, new[] { new PointF(x1, y0 + va), new PointF(x1, y0), new PointF(x1 - ha, y0) });
                g.DrawLines(pen, new[] { new PointF(x0, y1 - va), new PointF(x0, y1), new PointF(x0 + ha, y1) });
                g.DrawLines(pen, new[] { new PointF(x1, y1 - va), new PointF(x1, y1), new PointF(x1 - ha, y1) });
            }, 1.8f, ink);
        }

        sealed class Run : IDisposable
        {
            readonly FxLayer layer = new FxLayer();
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 16 };
            readonly long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            Control box; Form form; Rectangle frame; Point origin; int total; bool done; double p;
            internal Run(Control box)
            {
                try
                {
                    this.box = box; form = box.FindForm(); total = Fx.Ms(Ms);
                    origin = box.PointToScreen(Point.Empty);
                    frame = Rectangle.Inflate(new Rectangle(origin, box.Size), 2, 2);
                    layer.Hide();
                }
                catch { Dispose(); throw; }
            }
            internal Rectangle Frame { get { return frame; } }
            internal bool Safe { get { return layer.Safe; } }
            internal bool TimerOn { get { return !done && tick.Enabled; } }
            internal double Progress { get { return p; } }
            double Elapsed { get { return (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; } }
            internal void Go() { tick.Tick += delegate { Step(); }; tick.Start(); Step(); }

            void Step()
            {
                if (done) return;
                double e = Elapsed;
                bool gone = box.IsDisposed || !box.IsHandleCreated || !box.Visible || form == null || form.IsDisposed || !form.Visible || form.WindowState == FormWindowState.Minimized || box.PointToScreen(Point.Empty) != origin;
                if (e >= total || !Fx.On("namefold") || gone) { Finish(); return; }
                p = Fx.Ease((float)(e / total));
                try
                {
                    Rectangle area = Rectangle.Inflate(frame, 4, 4);
                    layer.Draw(area, delegate(Graphics g) { Draw(g, frame, (float)p, Fx.Ink); });
                }
                catch (Exception ex) { Store.Log("이름 확정 그리기 " + ex.Message); Finish(); }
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
            }
        }
    }
}