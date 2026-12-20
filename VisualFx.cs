// ✨ 시각 연출 4종 (2026-12-19 · 항목 807 후보판)
//  1) OCR 레이저 스캔 바 (연출.ocr스캔)
//  2) 다이나믹 아일랜드식 알약 알림 (연출.알약알림)
//  3) 캡처 직후 미니 썸네일 카드 (연출.캡처카드)
//  4) 매크로 실행 중 화면 테두리 네온 + 클릭 물결 (연출.매크로네온)
// 약속:
//  · 모두 기본값은 꺼짐(false) → 켜기 전에는 기존 동작과 100% 같아요.
//  · 설정 › 화면 꾸미기 › 연출에서 하나씩 켜고 끌 수 있어요([저장]·[취소]·기본값 되돌리기 지원).
//  · 모든 창·오버레이는 포커스를 뺏지 않아요(NOACTIVATE · WS_EX_TOOLWINDOW).
//  · 화면 오버레이(OCR 레이저 · 매크로 네온/물결)는 마우스가 그대로 통과하고 캡처 제외(Safe)가 확인될 때만 그려요.
//  · 쉴 때는 타이머 0개(CPU 0) · 색은 현재 스킨(Theme)을 따라 모든 스킨에서 또렷하게 보여요.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class VisualFx
    {
        internal const string KeyOcrLaser = "연출.ocr스캔";
        internal const string KeyIslandToast = "연출.알약알림";
        internal const string KeyCaptureCard = "연출.캡처카드";
        internal const string KeyMacroNeon = "연출.매크로네온";

        internal static bool OcrLaserOn { get { return !Motion.LightMode && Store.GetBool(KeyOcrLaser, true); } }   // 글자 뽑기 스캔선은 처음부터 켜짐(1.40.0)
        internal static bool IslandToastOn { get { return !Motion.LightMode && Store.GetBool(KeyIslandToast, false); } }
        internal static bool CaptureCardOn { get { return !Motion.LightMode && Store.GetBool(KeyCaptureCard, false); } }
        internal static bool MacroNeonOn { get { return !Motion.LightMode && Store.GetBool(KeyMacroNeon, false); } }
        internal static bool Animate { get { return Motion.AllOn && Motion.WindowsAllows; } }

        internal const string TipOcrLaser =
            "무엇을: 글자 뽑기로 고른 곳 위에 스캔선(빛 막대)이 훑고 지나가요. 지금 글자를 읽는 중이라는 걸 눈으로 알 수 있어요.\n" +
            "어떻게: 읽기가 끝나도 한 번은 끝까지 보이고(약 1초) 사라져요. 마우스 클릭을 막지 않아요.\n" +
            "끄면: 스캔선 없이 알림만 떠요.";

        internal const string TipIslandToast =
            "언제: 복사·저장·고정 같은 짧은 알림을 화면 위 가운데에서 깔끔하게 보고 싶을 때.\n" +
            "어떻게: 화면 맨 위 가운데에 둥근 알약 알림이 부드럽게 펼쳐졌다가 잠시 뒤 접혀요. 누르면 닫히고 초점을 뺏지 않아요.\n" +
            "끄면: 예전처럼 오른쪽 아래 알림이 떠요.";

        internal const string TipCaptureCard =
            "언제: 캡처 직후 찍힌 그림을 구석에서 작게 확인하고 바로 복사하거나 폴더를 열고 싶을 때.\n" +
            "어떻게: 캡처가 끝나면 오른쪽 아래에 미니 썸네일 카드가 부드럽게 나타나고 [복사]·[폴더 열기]·[닫기]를 누를 수 있어요.\n" +
            "끄면: 예전 알림 방식 그대로예요.";

        internal const string TipMacroNeon =
            "언제: 매크로가 지금 돌아가는지, 방금 어느 자리를 눌렀는지 화면에서 한눈에 확인하고 싶을 때.\n" +
            "어떻게: 매크로 실행 중 화면 테두리에 대표색 네온 빛이 부드럽게 숨 쉬고, 클릭할 때마다 그 자리에 빛 물결이 퍼져요. 그림·글자 찾기 중에는 잠깐 숨겨요.\n" +
            "끄면: 예전 표시만 써요.";

        internal static GraphicsPath RoundRectPath(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Max(2f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        internal static void StopAll()
        {
            OcrLaserFx.Stop();
            IslandToastFx.CloseCurrent();
            CaptureCardFx.CloseCurrent();
            MacroNeonFx.End();
        }
    }

    // ───────────────────────── 1) OCR 레이저 스캔 바 ─────────────────────────
    internal static class OcrLaserFx
    {
        internal const int CycleMs = 1100;
        internal const int MaxRunMs = 15000;
        static Run active;

        internal static bool Active { get { return active != null && !active.Disposed; } }
        internal static bool TimerOn { get { return active != null && active.Running; } }
        internal static int FrameCount { get { return active == null ? 0 : active.Frames; } }
        internal static Rectangle LastArea { get { return active == null ? Rectangle.Empty : active.Area; } }

        internal static void Start(Rectangle area) { Start(area, false, MaxRunMs); }

        internal static void Preview()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            var box = new Rectangle(wa.Left + (wa.Width - 360) / 2, wa.Top + (wa.Height - 150) / 2, 360, 150);
            Start(box, true, 1800);
        }

        internal static void Start(Rectangle area, bool forcePreview, int maxMs)
        {
            Stop();
            if (!forcePreview && !VisualFx.OcrLaserOn) return;
            Rectangle target = Normalize(area);
            var r = new Run(target, Math.Max(400, maxMs));
            if (!r.Safe) { r.Dispose(); return; }
            active = r;
            r.Go();
        }

        internal static void Stop()
        {
            Run r = active;
            active = null;
            if (r != null) { try { r.Dispose(); } catch { } }
        }

        // 글자 읽기가 끝났을 때: 너무 빨리 끝나서 스캔선이 안 보이는 일이 없도록, 켜진 지 MinShowMs 가 안 됐으면 그때까지만 더 보여 주고 꺼요.
        internal const int MinShowMs = 1100;
        internal static void Finish()
        {
            Run r = active;
            if (r == null) return;
            try { r.FinishAfter(MinShowMs); } catch { Stop(); }
        }

        static Rectangle Normalize(Rectangle area)
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            if (area.Width < 24 || area.Height < 20)
                return new Rectangle(wa.Left + (wa.Width - 320) / 2, wa.Top + (wa.Height - 120) / 2, 320, 120);
            Rectangle r = Rectangle.Intersect(area, vs);
            if (r.Width < 24 || r.Height < 20) r = new Rectangle(wa.Left + (wa.Width - 320) / 2, wa.Top + (wa.Height - 120) / 2, 320, 120);
            // 지나치게 큰 영역도 가볍게 유지
            int maxW = Math.Min(r.Width, 1600), maxH = Math.Min(r.Height, 1000);
            if (r.Width > maxW || r.Height > maxH)
                r = new Rectangle(r.X + (r.Width - maxW) / 2, r.Y + (r.Height - maxH) / 2, maxW, maxH);
            return r;
        }

        sealed class Run : IDisposable
        {
            readonly FxLayer layer = new FxLayer();
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 24 };
            readonly Font badgeFont = Theme.Bold(8.5f);
            readonly Rectangle box;
            readonly Rectangle canvas;
            readonly int maxMs;
            readonly long t0;
            internal int Frames;
            internal bool Disposed;
            internal bool Running { get { return !Disposed && tick.Enabled; } }
            internal Rectangle Area { get { return box; } }
            internal bool Safe { get { return layer.Safe; } }

            internal Run(Rectangle box, int maxMs)
            {
                this.box = box;
                this.maxMs = maxMs;
                this.t0 = Stopwatch.GetTimestamp();
                Rectangle vs = SystemInformation.VirtualScreen;
                int pad = 16;
                int topExtra = 28;
                var c = Rectangle.FromLTRB(box.Left - pad, box.Top - topExtra, box.Right + pad, box.Bottom + pad);
                canvas = Rectangle.Intersect(c, vs);
                if (canvas.Width < 16 || canvas.Height < 16) canvas = box;
            }

            internal void Go()
            {
                DrawFrame(0.25f, true);
                if (!VisualFx.Animate)
                {
                    tick.Interval = Math.Min(maxMs, 15000);
                    tick.Tick += delegate { StopSelf(); };
                    tick.Start();
                    return;
                }
                tick.Tick += delegate { Step(); };
                tick.Start();
            }

            bool finishing; int minShow;
            internal void FinishAfter(int minMs)
            {
                if (Disposed) return;
                double elapsed = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                if (elapsed >= minMs) { StopSelf(); return; }
                finishing = true; minShow = minMs;
                if (!VisualFx.Animate) { tick.Stop(); tick.Interval = Math.Max(30, (int)(minMs - elapsed)); tick.Start(); }
            }

            void Step()
            {
                if (Disposed) return;
                double elapsed = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency;
                if (elapsed >= maxMs || (finishing && elapsed >= minShow)) { StopSelf(); return; }
                int cycle = Fx.Ms(CycleMs);
                double phase = (elapsed % (cycle * 2.0)) / cycle;   // 0..1 아래로, 1..2 위로
                bool down = phase <= 1.0;
                double u = down ? phase : 2.0 - phase;
                float pos = (float)(0.5 - 0.5 * Math.Cos(u * Math.PI));
                DrawFrame(pos, down);
            }

            void DrawFrame(float pos, bool down)
            {
                try
                {
                    Frames++;
                    Color accent = Theme.Accent;
                    double k = MultiMon.ScaleAt(new Point(box.X + box.Width / 2, box.Y + box.Height / 2));
                    float corner = (float)Math.Min(18 * k, Math.Min(box.Width, box.Height) * 0.25);
                    float y = box.Top + 4f + pos * Math.Max(4f, box.Height - 8f);
                    float trailH = (float)Math.Min(Math.Max(22 * k, box.Height * 0.24), 56 * k);
                    layer.Draw(canvas, delegate(Graphics g)
                    {
                        // 1) 은은한 스캔 영역 테두리
                        using (var fill = new SolidBrush(Color.FromArgb(20, accent.R, accent.G, accent.B)))
                            g.FillRectangle(fill, box);
                        using (var border = new Pen(Color.FromArgb(145, accent.R, accent.G, accent.B), (float)(1.4 * k)))
                            g.DrawRectangle(border, box.X, box.Y, box.Width - 1, box.Height - 1);

                        // 2) 네 모서리 ㄱ자 꺾쇠(흰 빛 + 대표색)
                        Fx.Halo(g, delegate(Pen p)
                        {
                            float l = box.Left, t = box.Top, r = box.Right, b = box.Bottom;
                            g.DrawLine(p, l, t, l + corner, t); g.DrawLine(p, l, t, l, t + corner);
                            g.DrawLine(p, r, t, r - corner, t); g.DrawLine(p, r, t, r, t + corner);
                            g.DrawLine(p, l, b, l + corner, b); g.DrawLine(p, l, b, l, b - corner);
                            g.DrawLine(p, r, b, r - corner, b); g.DrawLine(p, r, b, r, b - corner);
                        }, (float)(2.4 * k), accent);

                        // 3) 레이저 빛 꼬리 + 중심 광선
                        g.SetClip(box);
                        float ty = down ? Math.Max(box.Top, y - trailH) : y;
                        float th = down ? Math.Max(2f, y - ty) : Math.Max(2f, Math.Min(box.Bottom, y + trailH) - y);
                        var trailRect = new RectangleF(box.Left, ty, box.Width, th);
                        if (trailRect.Height >= 2f && trailRect.Width >= 2f)
                        {
                            Color cTop = down ? Color.FromArgb(0, accent.R, accent.G, accent.B) : Color.FromArgb(125, accent.R, accent.G, accent.B);
                            Color cBot = down ? Color.FromArgb(125, accent.R, accent.G, accent.B) : Color.FromArgb(0, accent.R, accent.G, accent.B);
                            using (var lgb = new LinearGradientBrush(trailRect, cTop, cBot, LinearGradientMode.Vertical))
                                g.FillRectangle(lgb, trailRect);
                        }
                        using (var glow = new Pen(Color.FromArgb(150, accent.R, accent.G, accent.B), (float)(6.0 * k)))
                            g.DrawLine(glow, box.Left + 2, y, box.Right - 2, y);
                        using (var core = new Pen(Color.FromArgb(245, 255, 255, 255), (float)(2.0 * k)))
                            g.DrawLine(core, box.Left + 2, y, box.Right - 2, y);
                        g.ResetClip();

                        // 4) 작은 상태 이름표('글자 읽는 중') — 어느 스킨·배경에서도 잘 보임
                        string badgeText = "글자 읽는 중";
                        SizeF ts = g.MeasureString(badgeText, badgeFont);
                        float bw = ts.Width + (float)(18 * k);
                        float bh = Math.Max((float)(20 * k), ts.Height + (float)(4 * k));
                        float bx = Math.Max(canvas.Left + 2, Math.Min(canvas.Right - bw - 2, box.Left + (box.Width - bw) / 2f));
                        float by = box.Top - bh - 4 >= canvas.Top + 1 ? box.Top - bh - 4 : box.Top + 4;
                        Fx.Label(g, badgeText, badgeFont, new RectangleF(bx, by, bw, bh));
                    });
                }
                catch (Exception ex)
                {
                    Store.Log("OCR 레이저 스캔 " + ex.Message);
                    StopSelf();
                }
            }

            void StopSelf()
            {
                if (active == this) active = null;
                Dispose();
            }

            public void Dispose()
            {
                if (Disposed) return;
                Disposed = true;
                try { tick.Stop(); tick.Dispose(); } catch { }
                try { layer.Hide(); layer.Close(); layer.Dispose(); } catch { }
                try { badgeFont.Dispose(); } catch { }
            }
        }
    }

    // ───────────────────────── 2) 다이나믹 아일랜드식 알약 알림 ─────────────────────────
    internal static class IslandToastFx
    {
        static IslandToastForm current;
        internal static IslandToastForm Current { get { return current != null && !current.IsDisposed ? current : null; } }
        internal static bool Active { get { return Current != null && Current.Visible; } }

        internal static bool TryShow(string text, Action onClick, bool done, bool pinned)
        {
            if (!VisualFx.IslandToastOn) return false;
            Show(text, onClick, done, pinned, false);
            return true;
        }

        internal static void Preview()
        {
            Show("알약 알림 미리보기 · 복사·저장 알림이 화면 위 가운데에 떠요.", null, true, false, true);
        }

        internal static void Show(string text, Action onClick, bool done, bool pinned, bool forcePreview)
        {
            if (!forcePreview && !VisualFx.IslandToastOn) return;
            try
            {
                CloseCurrent();
                current = new IslandToastForm(text ?? "", onClick, done, pinned);
                current.Show();
            }
            catch (Exception ex)
            {
                Store.Log("알약 알림 " + ex.Message);
            }
        }

        internal static void CloseCurrent()
        {
            IslandToastForm c = current;
            current = null;
            if (c != null && !c.IsDisposed) { try { c.Close(); c.Dispose(); } catch { } }
        }
    }

    internal sealed class IslandToastForm : NoFocusPopup
    {
        readonly string message;
        readonly Action onClick;
        readonly bool isDone, isPinned;
        readonly int targetW, targetH, targetY, centerX;
        readonly int holdMs;
        readonly System.Windows.Forms.Timer animTimer = new System.Windows.Forms.Timer { Interval = 16 };
        readonly Font textFont;
        long phaseT0;
        int phase;   // 0 = 펼침, 1 = 머묾, 2 = 접힘
        float progress;
        bool hovered;
        long hoverPausedAt;
        long hoverPausedTotal;
        Region pillRegion;

        internal string MessageText { get { return message; } }
        internal int Phase { get { return phase; } }
        internal bool TimerOn { get { return animTimer.Enabled; } }

        internal IslandToastForm(string text, Action click, bool done, bool pinned)
        {
            message = CleanOneBlock(text);
            onClick = click;
            isDone = done;
            isPinned = pinned;
            DoubleBuffered = true;
            Padding = Padding.Empty;
            BackColor = IslandSurface();
            ForeColor = Color.White;
            textFont = Theme.Bold(9.5f * Theme.Zoom);
            Font = textFont;
            Cursor = click != null ? Cursors.Hand : Cursors.Default;

            int maxTextW = (int)(380 * Theme.Zoom);
            Size measured;
            using (Graphics g = CreateGraphics())
                measured = TextRenderer.MeasureText(g, message, textFont, new Size(maxTextW, 80), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);

            int iconSlot = (int)(26 * Theme.Zoom);
            targetW = Math.Max((int)(180 * Theme.Zoom), Math.Min((int)(470 * Theme.Zoom), measured.Width + iconSlot + (int)(34 * Theme.Zoom)));
            targetH = Math.Max((int)(40 * Theme.Zoom), Math.Min((int)(78 * Theme.Zoom), measured.Height + (int)(18 * Theme.Zoom)));

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            centerX = wa.Left + wa.Width / 2;
            targetY = wa.Top + (int)(12 * Theme.Zoom);
            // 매크로 재생 막대가 맨 위 가운데에 떠 있으면 그 아래로 살짝 비켜요
            foreach (Form open in Application.OpenForms)
            {
                if (open != this && !open.IsDisposed && open.Visible && open.TopMost && open.Top < wa.Top + 90
                    && open.Left < centerX + 120 && open.Right > centerX - 120 && open.Height >= 30 && open.Height <= 90)
                {
                    targetY = Math.Max(targetY, open.Bottom + 8);
                }
            }

            holdMs = click != null ? 4500 : (message.Length > 45 ? 3600 : 2700);

            if (VisualFx.Animate)
            {
                Opacity = 0.02;
                ApplyShape((int)(96 * Theme.Zoom), Math.Max((int)(30 * Theme.Zoom), targetH - 8), targetY - 6);
                phase = 0;
            }
            else
            {
                Opacity = 0.97;
                ApplyShape(targetW, targetH, targetY);
                phase = 1;
            }

            phaseT0 = Stopwatch.GetTimestamp();
            animTimer.Tick += delegate { OnTick(); };
            animTimer.Start();

            MouseEnter += delegate { hovered = true; hoverPausedAt = Stopwatch.GetTimestamp(); };
            MouseLeave += delegate
            {
                if (hovered) { hoverPausedTotal += Stopwatch.GetTimestamp() - hoverPausedAt; hovered = false; }
            };
            MouseClick += delegate
            {
                Action cb = onClick;
                Close();
                if (cb != null) try { cb(); } catch (Exception ex) { Store.Log("알약 알림 클릭 " + ex.Message); }
            };
        }

        static Color IslandSurface()
        {
            // 밝은 스킨·어두운 스킨 모두에서 흰 글자가 선명하게 보이도록 짙은 캡슐 바탕을 써요
            return PhoneUi.Look.Mix(Theme.Header, Color.FromArgb(18, 22, 28), 0.45);
        }

        static string CleanOneBlock(string s)
        {
            s = (s ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Trim();
            string[] lines = s.Split('\n');
            if (lines.Length > 2) return lines[0].Trim() + "\n" + lines[1].Trim() + "…";
            return s;
        }

        void ApplyShape(int w, int h, int y)
        {
            w = Math.Max(40, w);
            h = Math.Max(26, h);
            SetBounds(centerX - w / 2, y, w, h);
            Region next = null;
            using (var gp = VisualFx.RoundRectPath(new RectangleF(0, 0, w, h), h / 2f))
                next = new Region(gp);
            Region old = pillRegion;
            pillRegion = next;
            Region = next;
            if (old != null) old.Dispose();
        }

        void OnTick()
        {
            if (IsDisposed) { animTimer.Stop(); return; }
            long now = Stopwatch.GetTimestamp();
            double elapsed = (now - phaseT0) * 1000.0 / Stopwatch.Frequency;

            if (phase == 0)
            {
                int dur = Fx.Ms(220);
                float t = Math.Min(1f, (float)(elapsed / dur));
                float e = Fx.Ease(t);
                int startW = (int)(96 * Theme.Zoom);
                int startH = Math.Max((int)(30 * Theme.Zoom), targetH - 8);
                int w = startW + (int)Math.Round((targetW - startW) * e);
                int h = startH + (int)Math.Round((targetH - startH) * e);
                int y = targetY - (int)Math.Round(6 * (1f - e));
                ApplyShape(w, h, y);
                Opacity = 0.05 + 0.92 * e;
                Invalidate();
                if (t >= 1f) { phase = 1; phaseT0 = now; hoverPausedTotal = 0; }
            }
            else if (phase == 1)
            {
                if (hovered) return;
                double holdElapsed = (now - phaseT0 - hoverPausedTotal) * 1000.0 / Stopwatch.Frequency;
                progress = Math.Min(1f, (float)(holdElapsed / holdMs));
                Invalidate();
                if (holdElapsed >= holdMs)
                {
                    if (!VisualFx.Animate) { animTimer.Stop(); Close(); return; }
                    phase = 2; phaseT0 = now;
                }
            }
            else
            {
                int dur = Fx.Ms(180);
                float t = Math.Min(1f, (float)(elapsed / dur));
                float e = Fx.Ease(t);
                int endW = (int)(96 * Theme.Zoom);
                int w = targetW - (int)Math.Round((targetW - endW) * e);
                int y = targetY - (int)Math.Round(6 * e);
                ApplyShape(w, targetH, y);
                Opacity = Math.Max(0.01, 0.97 * (1f - e));
                Invalidate();
                if (t >= 1f) { animTimer.Stop(); Close(); }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            Color bg = IslandSurface();
            using (var gp = VisualFx.RoundRectPath(rect, Height / 2f))
            {
                using (var br = new SolidBrush(bg)) g.FillPath(br, gp);
                using (var rim = new Pen(Color.FromArgb(190, Theme.Accent.R, Theme.Accent.G, Theme.Accent.B), 1.6f))
                    g.DrawPath(rim, gp);
            }

            // 앞쪽 상태 점/체크/핀
            float padX = 14f * Theme.Zoom;
            float dotSize = 14f * Theme.Zoom;
            float cy = Height / 2f;
            RectangleF dotRect = new RectangleF(padX, cy - dotSize / 2f, dotSize, dotSize);
            using (var glow = new SolidBrush(Color.FromArgb(60, Theme.Accent.R, Theme.Accent.G, Theme.Accent.B)))
                g.FillEllipse(glow, RectangleF.Inflate(dotRect, 3f, 3f));
            using (var core = new SolidBrush(Theme.Accent))
                g.FillEllipse(core, dotRect);
            if (isDone)
            {
                using (var ck = new Pen(Color.White, 1.8f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    g.DrawLines(ck, new[]
                    {
                        new PointF(dotRect.Left + dotSize * 0.25f, dotRect.Top + dotSize * 0.52f),
                        new PointF(dotRect.Left + dotSize * 0.45f, dotRect.Top + dotSize * 0.72f),
                        new PointF(dotRect.Left + dotSize * 0.76f, dotRect.Top + dotSize * 0.30f)
                    });
                }
            }
            else if (isPinned)
            {
                using (var pk = new SolidBrush(Color.White))
                    g.FillEllipse(pk, dotRect.Left + dotSize * 0.3f, dotRect.Top + dotSize * 0.3f, dotSize * 0.4f, dotSize * 0.4f);
            }

            // 본문 글자 (충분히 펼쳐졌을 때 표시)
            if (Width > (int)(130 * Theme.Zoom))
            {
                int tx = (int)(padX + dotSize + 10 * Theme.Zoom);
                Rectangle textRect = new Rectangle(tx, 4, Math.Max(10, Width - tx - (int)(14 * Theme.Zoom)), Height - 10);
                TextRenderer.DrawText(g, message, textFont, textRect, Color.White,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            }

            // 하단 남은 시간 가느다란 진행선
            if (phase == 1 && progress < 1f && Width > 140)
            {
                float barMargin = Math.Max(22f, Height * 0.55f);
                float barFull = Math.Max(10f, Width - barMargin * 2f);
                float barW = barFull * (1f - progress);
                if (barW > 2f)
                {
                    using (var pen = new Pen(Color.FromArgb(165, Theme.Accent.R, Theme.Accent.G, Theme.Accent.B), 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(pen, barMargin, Height - 4f, barMargin + barW, Height - 4f);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animTimer.Stop(); animTimer.Dispose();
                if (pillRegion != null) { pillRegion.Dispose(); pillRegion = null; }
                textFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ───────────────────────── 3) 캡처 직후 미니 썸네일 카드 ─────────────────────────
    internal static class CaptureCardFx
    {
        static CaptureCardForm current;
        internal static CaptureCardForm Current { get { return current != null && !current.IsDisposed ? current : null; } }
        internal static bool Active { get { return Current != null && Current.Visible; } }

        internal static void Show(Image img, string msg, string savedFile, bool copied)
        {
            Show(img, msg, savedFile, copied, false);
        }

        internal static void Preview()
        {
            var bmp = new Bitmap(320, 190);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var bg = new LinearGradientBrush(new Rectangle(0, 0, 320, 190), Theme.Header, Theme.Accent, 35f))
                    g.FillRectangle(bg, 0, 0, 320, 190);
                using (var card = new SolidBrush(Color.FromArgb(45, 255, 255, 255)))
                    g.FillRectangle(card, 20, 24, 280, 142);
                using (var f = Theme.Bold(13f))
                using (var br = new SolidBrush(Color.White))
                    g.DrawString("캡처 미리보기 카드", f, br, 36, 56);
                using (var f2 = Theme.Font(9.5f))
                using (var br2 = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                    g.DrawString("구석에서 바로 확인 · 복사 · 폴더 열기", f2, br2, 36, 94);
            }
            Show(bmp, "캡처 카드 미리보기예요.", null, true, true);
        }

        internal static void Show(Image img, string msg, string savedFile, bool copied, bool forcePreview)
        {
            if (!forcePreview && !VisualFx.CaptureCardOn) { if (img != null) img.Dispose(); return; }
            try
            {
                CloseCurrent();
                current = new CaptureCardForm(img, msg, savedFile, copied);
                current.Show();
            }
            catch (Exception ex)
            {
                if (img != null) try { img.Dispose(); } catch { }
                Store.Log("캡처 미니 카드 " + ex.Message);
            }
        }

        internal static void CloseCurrent()
        {
            CaptureCardForm c = current;
            current = null;
            if (c != null && !c.IsDisposed) { try { c.Close(); c.Dispose(); } catch { } }
        }
    }

    internal sealed class CaptureCardForm : NoFocusPopup
    {
        readonly Image image;
        readonly string savedFile;
        readonly string sizeBadge;
        readonly int targetX, targetY;
        readonly int holdMs;
        readonly System.Windows.Forms.Timer animTimer = new System.Windows.Forms.Timer { Interval = 20 };
        readonly Panel previewBox;
        readonly Label statusLabel;
        readonly Button copyBtn, folderBtn, closeBtn;
        readonly ToolTip tips = new ToolTip();
        long phaseT0;
        int phase;   // 0 = 입장, 1 = 머묾, 2 = 퇴장
        float countdown;
        bool hovered;
        long hoverPausedAt;
        long hoverPausedTotal;

        internal string SavedFile { get { return savedFile; } }
        internal Button CopyButton { get { return copyBtn; } }
        internal Button FolderButton { get { return folderBtn; } }
        internal Button CloseButton { get { return closeBtn; } }
        internal Label StatusLabel { get { return statusLabel; } }
        internal bool TimerOn { get { return animTimer.Enabled; } }

        internal CaptureCardForm(Image img, string msg, string file, bool copied)
        {
            image = img;
            savedFile = file;
            sizeBadge = img != null ? (img.Width + " × " + img.Height) : "";
            DoubleBuffered = true;
            BackColor = Theme.Line;
            Padding = new Padding(1);

            float z = Theme.Zoom;
            int cardW = (int)(300 * z);
            int thumbH = (int)(146 * z);
            int pad = (int)(12 * z);

            var inner = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel };
            inner.Paint += delegate(object s, PaintEventArgs pe)
            {
                // 상단 대표색 띠 + 하단 남은 시간 막대
                using (var top = new SolidBrush(Theme.Accent))
                    pe.Graphics.FillRectangle(top, 0, 0, inner.Width, 3);
                if (phase == 1 && countdown < 1f)
                {
                    int bw = (int)Math.Round(inner.Width * (1f - countdown));
                    if (bw > 0) using (var bar = new SolidBrush(Theme.Accent)) pe.Graphics.FillRectangle(bar, 0, inner.Height - 3, bw, 3);
                }
            };

            previewBox = new Panel { Bounds = new Rectangle(pad, pad + 3, cardW - pad * 2 - 2, thumbH), BackColor = Soft.Second };
            previewBox.Paint += PaintPreview;

            string shortStatus = string.IsNullOrEmpty(file)
                ? (copied ? "클립보드에 복사했어요 · Ctrl+V 로 붙여넣기" : FirstLine(msg))
                : "복사하고 저장했어요 · " + Path.GetFileName(file);
            statusLabel = new Label
            {
                Text = shortStatus,
                Font = Theme.Bold(9f * z),
                ForeColor = Theme.Ink,
                BackColor = Theme.Panel,
                AutoEllipsis = true,
                Bounds = new Rectangle(pad, previewBox.Bottom + (int)(8 * z), cardW - pad * 2 - 2, (int)(22 * z)),
                TextAlign = ContentAlignment.MiddleLeft
            };

            int btnY = statusLabel.Bottom + (int)(8 * z);
            int btnH = (int)(30 * z);
            int gap = (int)(6 * z);
            int avail = cardW - pad * 2 - 2;
            bool hasFolder = !string.IsNullOrEmpty(file);

            closeBtn = Ui.SubButton("닫기", new Rectangle(0, btnY, (int)(62 * z), btnH));
            closeBtn.Font = Theme.Font(8.5f * z);
            if (hasFolder)
            {
                int fw = (int)(96 * z);
                int cw = avail - closeBtn.Width - fw - gap * 2;
                copyBtn = Ui.MainButton("복사", new Rectangle(pad, btnY, Math.Max((int)(68 * z), cw), btnH));
                copyBtn.Font = Theme.Bold(8.5f * z);
                folderBtn = Ui.SubButton("폴더 열기", new Rectangle(copyBtn.Right + gap, btnY, fw, btnH));
                folderBtn.Font = Theme.Font(8.5f * z);
                closeBtn.Left = folderBtn.Right + gap;
            }
            else
            {
                int cw = avail - closeBtn.Width - gap;
                copyBtn = Ui.MainButton("다시 복사", new Rectangle(pad, btnY, Math.Max((int)(96 * z), cw), btnH));
                copyBtn.Font = Theme.Bold(8.5f * z);
                folderBtn = null;
                closeBtn.Left = copyBtn.Right + gap;
            }

            copyBtn.Click += delegate
            {
                if (image != null && CaptureForm.Copy(image))
                {
                    copyBtn.Text = "복사됨 ✓";
                    statusLabel.Text = "클립보드에 다시 복사했어요.";
                }
                else statusLabel.Text = "복사하지 못했어요.";
            };
            if (folderBtn != null)
            {
                folderBtn.Click += delegate
                {
                    string f = savedFile;
                    Close();
                    OpenSavedFolder(f);
                };
            }
            closeBtn.Click += delegate { Close(); };

            tips.SetToolTip(copyBtn, "찍은 그림을 클립보드에 다시 복사해요.");
            if (folderBtn != null) tips.SetToolTip(folderBtn, "저장한 파일이 있는 폴더를 열어요: " + file);
            tips.SetToolTip(closeBtn, "미리보기 카드를 닫아요.");

            inner.Controls.Add(previewBox);
            inner.Controls.Add(statusLabel);
            inner.Controls.Add(copyBtn);
            if (folderBtn != null) inner.Controls.Add(folderBtn);
            inner.Controls.Add(closeBtn);
            Controls.Add(inner);

            int cardH = btnY + btnH + pad + 4;
            ClientSize = new Size(cardW, cardH);

            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            targetX = wa.Right - Width - 16;
            targetY = wa.Bottom - Height - 16;
            holdMs = hasFolder ? 6000 : 4800;

            if (VisualFx.Animate)
            {
                Location = new Point(targetX, targetY + 18);
                Opacity = 0.02;
                phase = 0;
            }
            else
            {
                Location = new Point(targetX, targetY);
                Opacity = 0.98;
                phase = 1;
            }

            WireHover(this);
            phaseT0 = Stopwatch.GetTimestamp();
            animTimer.Tick += delegate { OnTick(inner); };
            animTimer.Start();
        }

        void WireHover(Control root)
        {
            root.MouseEnter += delegate { if (!hovered) { hovered = true; hoverPausedAt = Stopwatch.GetTimestamp(); } };
            root.MouseLeave += delegate
            {
                if (hovered && !Bounds.Contains(Cursor.Position))
                {
                    hoverPausedTotal += Stopwatch.GetTimestamp() - hoverPausedAt;
                    hovered = false;
                }
            };
            foreach (Control c in root.Controls) WireHover(c);
        }

        static string FirstLine(string s)
        {
            s = (s ?? "").Replace("\r", "").Trim();
            int nl = s.IndexOf('\n');
            return nl >= 0 ? s.Substring(0, nl).Trim() : (s.Length > 0 ? s : "캡처를 완료했어요.");
        }

        static void OpenSavedFolder(string file)
        {
            if (string.IsNullOrEmpty(file)) return;
            if (Toast.OpenForTest != null) { Toast.OpenForTest(file); return; }
            try { Process.Start("explorer.exe", "/select,\"" + file + "\""); }
            catch (Exception ex) { Store.Log("캡처 카드 폴더 열기 " + ex.Message); }
        }

        void PaintPreview(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            Rectangle r = previewBox.ClientRectangle;
            using (var bg = new SolidBrush(Soft.Second)) g.FillRectangle(bg, r);
            if (image != null && image.Width > 0 && image.Height > 0)
            {
                float sx = (r.Width - 8f) / image.Width;
                float sy = (r.Height - 8f) / image.Height;
                float sc = Math.Min(1f, Math.Min(sx, sy));
                int dw = Math.Max(1, (int)Math.Round(image.Width * sc));
                int dh = Math.Max(1, (int)Math.Round(image.Height * sc));
                var dst = new Rectangle(r.X + (r.Width - dw) / 2, r.Y + (r.Height - dh) / 2, dw, dh);
                g.DrawImage(image, dst);
                using (var rim = new Pen(Theme.Line)) g.DrawRectangle(rim, dst.X, dst.Y, dst.Width - 1, dst.Height - 1);
            }
            if (sizeBadge.Length > 0)
            {
                using (var bf = Theme.Bold(8f))
                {
                    Size bs = TextRenderer.MeasureText(sizeBadge, bf);
                    RectangleF badge = new RectangleF(r.Right - bs.Width - 12, r.Top + 6, bs.Width + 8, bs.Height + 4);
                    Fx.Label(g, sizeBadge, bf, badge);
                }
            }
        }

        void OnTick(Panel inner)
        {
            if (IsDisposed) { animTimer.Stop(); return; }
            long now = Stopwatch.GetTimestamp();
            double elapsed = (now - phaseT0) * 1000.0 / Stopwatch.Frequency;
            if (phase == 0)
            {
                int dur = Fx.Ms(240);
                float t = Math.Min(1f, (float)(elapsed / dur));
                float e = Fx.Ease(t);
                Location = new Point(targetX, targetY + (int)Math.Round(18 * (1f - e)));
                Opacity = 0.04 + 0.94 * e;
                if (t >= 1f) { phase = 1; phaseT0 = now; hoverPausedTotal = 0; }
            }
            else if (phase == 1)
            {
                if (hovered) return;
                double holdElapsed = (now - phaseT0 - hoverPausedTotal) * 1000.0 / Stopwatch.Frequency;
                countdown = Math.Min(1f, (float)(holdElapsed / holdMs));
                inner.Invalidate(new Rectangle(0, inner.Height - 4, inner.Width, 4));
                if (holdElapsed >= holdMs)
                {
                    if (!VisualFx.Animate) { animTimer.Stop(); Close(); return; }
                    phase = 2; phaseT0 = now;
                }
            }
            else
            {
                int dur = Fx.Ms(180);
                float t = Math.Min(1f, (float)(elapsed / dur));
                float e = Fx.Ease(t);
                Location = new Point(targetX, targetY + (int)Math.Round(12 * e));
                Opacity = Math.Max(0.01, 0.98 * (1f - e));
                if (t >= 1f) { animTimer.Stop(); Close(); }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                animTimer.Stop(); animTimer.Dispose();
                tips.Dispose();
                if (image != null) image.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // ───────────────────────── 4) 매크로 실행 중 화면 테두리 네온 + 클릭 물결 ─────────────────────────
    internal static class MacroNeonFx
    {
        internal const int RippleMs = 380;
        static Control ui;
        static int uiThread;
        static Run active;
        static System.Windows.Forms.Timer previewStop;

        internal static bool Active { get { return active != null && !active.Disposed; } }
        internal static bool Paused { get { return active != null && active.IsPaused; } }
        internal static bool TimerOn { get { return active != null && active.Running; } }
        internal static int BorderFrames { get { return active == null ? 0 : active.BorderDraws; } }
        internal static int RippleCount { get { return active == null ? 0 : active.ActiveRipples; } }
        internal static int TotalRipples { get { return active == null ? 0 : active.SpawnedRipples; } }

        internal static void Begin(Control uiHost, string macroName) { Begin(uiHost, macroName, false); }

        internal static void Begin(Control uiHost, string macroName, bool forcePreview)
        {
            End();
            if (!forcePreview && !VisualFx.MacroNeonOn) return;
            ui = uiHost;
            uiThread = Environment.CurrentManagedThreadId;
            var r = new Run(macroName ?? "매크로");
            if (!r.Safe) { r.Dispose(); return; }
            active = r;
            r.Start();
        }

        internal static void Preview(Control uiHost)
        {
            StopPreviewTimer();
            Begin(uiHost, "미리보기", true);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClickRipple(new Point(wa.Left + wa.Width / 2, wa.Top + wa.Height / 2));
            previewStop = new System.Windows.Forms.Timer { Interval = 1600 };
            previewStop.Tick += delegate { StopPreviewTimer(); End(); };
            previewStop.Start();
        }

        static void StopPreviewTimer()
        {
            if (previewStop != null) { previewStop.Stop(); previewStop.Dispose(); previewStop = null; }
        }

        static bool Post(Action a)
        {
            try
            {
                if (uiThread == 0) return false;
                if (uiThread == Environment.CurrentManagedThreadId) { a(); return true; }
                Control c = ui;
                if (c == null || c.IsDisposed || !c.IsHandleCreated) return false;
                c.BeginInvoke(a);
                return true;
            }
            catch (Exception ex) { Store.Log("매크로 네온 " + ex.Message); return false; }
        }

        static void Send(Action a)
        {
            try
            {
                if (uiThread == 0) return;
                if (uiThread == Environment.CurrentManagedThreadId) { a(); return; }
                Control c = ui;
                if (c != null && !c.IsDisposed && c.IsHandleCreated) c.Invoke(a);
            }
            catch (Exception ex) { Store.Log("매크로 네온 " + ex.Message); }
        }

        internal static void Pause()
        {
            if (active == null) return;
            Send(delegate { if (active != null) active.Pause(); });
        }

        internal static void Resume()
        {
            if (active == null) return;
            Post(delegate { if (active != null) active.Resume(); });
        }

        internal static void ClickRipple(Point at)
        {
            if (active == null) return;
            Post(delegate { if (active != null) active.SpawnRipple(at); });
        }

        internal static void End()
        {
            StopPreviewTimer();
            if (active == null) return;
            if (!Post(delegate { if (active != null) { active.Dispose(); active = null; } }))
            {
                try { Run r = active; active = null; if (r != null) r.Dispose(); } catch { }
            }
        }

        sealed class RippleItem
        {
            internal FxLayer Layer;
            internal Point At;
            internal long T0;
        }

        sealed class Run : IDisposable
        {
            readonly FxLayer top = new FxLayer(), bottom = new FxLayer(), left = new FxLayer(), right = new FxLayer();
            readonly List<RippleItem> ripples = new List<RippleItem>();
            readonly List<FxLayer> pool = new List<FxLayer>();
            readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 33 };
            readonly long t0 = Stopwatch.GetTimestamp();
            readonly Rectangle bounds = Screen.PrimaryScreen.Bounds;
            readonly int thickness;
            readonly double scale;
            long lastRipple;

            internal bool Disposed;
            internal bool IsPaused;
            internal int BorderDraws;
            internal int SpawnedRipples;
            internal int ActiveRipples { get { return ripples.Count; } }
            internal bool Running { get { return !Disposed && tick.Enabled; } }
            internal bool Safe { get { return top.Safe && bottom.Safe && left.Safe && right.Safe; } }

            internal Run(string name)
            {
                scale = MultiMon.ScaleAt(new Point(bounds.Left + bounds.Width / 2, bounds.Top + 10));
                thickness = Math.Max(10, (int)Math.Round(14 * scale));
                tick.Tick += delegate { Frame(); };
            }

            internal void Start()
            {
                DrawBorders(0.75f, 0f);
                if (VisualFx.Animate) tick.Start();
            }

            internal void Pause()
            {
                if (Disposed) return;
                IsPaused = true;
                HideBorders();
                foreach (RippleItem it in ripples) { try { it.Layer.Hide(); } catch { } pool.Add(it.Layer); }
                ripples.Clear();
                tick.Stop();
            }

            internal void Resume()
            {
                if (Disposed || !IsPaused) return;
                IsPaused = false;
                DrawBorders(0.75f, 0f);
                if (VisualFx.Animate && !tick.Enabled) tick.Start();
            }

            internal void SpawnRipple(Point at)
            {
                if (Disposed || IsPaused) return;
                long now = Stopwatch.GetTimestamp();
                double sinceLast = (now - lastRipple) * 1000.0 / Stopwatch.Frequency;
                if (ripples.Count > 0 && sinceLast < 60.0) return;
                lastRipple = now;

                FxLayer l;
                if (ripples.Count >= 4) { RippleItem old = ripples[0]; ripples.RemoveAt(0); l = old.Layer; }
                else if (pool.Count > 0) { l = pool[pool.Count - 1]; pool.RemoveAt(pool.Count - 1); }
                else
                {
                    l = new FxLayer();
                    bool ok = false;
                    try { ok = l.Safe; } finally { if (!ok) { try { l.Close(); l.Dispose(); } catch { } } }
                    if (!ok) return;
                }

                var item = new RippleItem { Layer = l, At = at, T0 = now };
                ripples.Add(item);
                SpawnedRipples++;
                DrawRipple(item, VisualFx.Animate ? 0.05f : 0.45f);
                if (!tick.Enabled) tick.Start();
            }

            void Frame()
            {
                if (Disposed || IsPaused) { tick.Stop(); return; }
                long now = Stopwatch.GetTimestamp();
                double elapsed = (now - t0) * 1000.0 / Stopwatch.Frequency;
                if (VisualFx.Animate)
                {
                    double pulse = 0.5 + 0.5 * Math.Sin(elapsed / (420.0 * Motion.Speed));
                    float travel = (float)((elapsed / (2600.0 * Motion.Speed)) % 1.0);
                    DrawBorders((float)(0.50 + 0.45 * pulse), travel);
                }
                int dur = Fx.Ms(RippleMs);
                for (int i = ripples.Count - 1; i >= 0; i--)
                {
                    RippleItem it = ripples[i];
                    double rEl = (now - it.T0) * 1000.0 / Stopwatch.Frequency;
                    double f = rEl / dur;
                    if (f >= 1.0)
                    {
                        try { it.Layer.Hide(); } catch { }
                        pool.Add(it.Layer);
                        ripples.RemoveAt(i);
                    }
                    else
                    {
                        DrawRipple(it, (float)f);
                    }
                }
                if (!VisualFx.Animate && ripples.Count == 0) tick.Stop();
            }

            void DrawBorders(float intensity, float travel)
            {
                try
                {
                    BorderDraws++;
                    Color c = Theme.Accent;
                    int t = thickness;
                    int aOuter = Math.Min(230, Math.Max(60, (int)Math.Round(185 * intensity)));
                    int aCore = Math.Min(255, Math.Max(120, (int)Math.Round(240 * intensity)));
                    Color cBright = PhoneUi.Look.Mix(c, Color.White, 0.55);

                    Rectangle rTop = new Rectangle(bounds.Left, bounds.Top, bounds.Width, t);
                    Rectangle rBot = new Rectangle(bounds.Left, bounds.Bottom - t, bounds.Width, t);
                    Rectangle rLeft = new Rectangle(bounds.Left, bounds.Top + t, t, Math.Max(1, bounds.Height - t * 2));
                    Rectangle rRight = new Rectangle(bounds.Right - t, bounds.Top + t, t, Math.Max(1, bounds.Height - t * 2));

                    top.Draw(rTop, delegate(Graphics g)
                    {
                        using (var br = new LinearGradientBrush(rTop, Color.FromArgb(aOuter, c), Color.FromArgb(0, c), LinearGradientMode.Vertical))
                            g.FillRectangle(br, rTop);
                        using (var core = new Pen(Color.FromArgb(aCore, cBright), (float)(2.4 * scale)))
                            g.DrawLine(core, rTop.Left, rTop.Top + 1, rTop.Right, rTop.Top + 1);
                        float hx = rTop.Left + rTop.Width * travel;
                        using (var hi = new Pen(Color.FromArgb(215, 255, 255, 255), (float)(2.6 * scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            g.DrawLine(hi, hx - 70, rTop.Top + 1.5f, hx + 70, rTop.Top + 1.5f);
                    });

                    bottom.Draw(rBot, delegate(Graphics g)
                    {
                        using (var br = new LinearGradientBrush(rBot, Color.FromArgb(0, c), Color.FromArgb(aOuter, c), LinearGradientMode.Vertical))
                            g.FillRectangle(br, rBot);
                        using (var core = new Pen(Color.FromArgb(aCore, cBright), (float)(2.4 * scale)))
                            g.DrawLine(core, rBot.Left, rBot.Bottom - 2, rBot.Right, rBot.Bottom - 2);
                        float hx = rBot.Right - rBot.Width * travel;
                        using (var hi = new Pen(Color.FromArgb(215, 255, 255, 255), (float)(2.6 * scale)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                            g.DrawLine(hi, hx - 70, rBot.Bottom - 2f, hx + 70, rBot.Bottom - 2f);
                    });

                    left.Draw(rLeft, delegate(Graphics g)
                    {
                        using (var br = new LinearGradientBrush(rLeft, Color.FromArgb(aOuter, c), Color.FromArgb(0, c), LinearGradientMode.Horizontal))
                            g.FillRectangle(br, rLeft);
                        using (var core = new Pen(Color.FromArgb(aCore, cBright), (float)(2.4 * scale)))
                            g.DrawLine(core, rLeft.Left + 1, rLeft.Top, rLeft.Left + 1, rLeft.Bottom);
                    });

                    right.Draw(rRight, delegate(Graphics g)
                    {
                        using (var br = new LinearGradientBrush(rRight, Color.FromArgb(0, c), Color.FromArgb(aOuter, c), LinearGradientMode.Horizontal))
                            g.FillRectangle(br, rRight);
                        using (var core = new Pen(Color.FromArgb(aCore, cBright), (float)(2.4 * scale)))
                            g.DrawLine(core, rRight.Right - 2, rRight.Top, rRight.Right - 2, rRight.Bottom);
                    });
                }
                catch (Exception ex)
                {
                    Store.Log("매크로 네온 테두리 " + ex.Message);
                    Pause();
                }
            }

            void DrawRipple(RippleItem it, float f)
            {
                try
                {
                    double k = MultiMon.ScaleAt(it.At);
                    float half = (float)(56 * k);
                    float e = Fx.Ease(f);
                    float alpha = Math.Max(0f, 1f - f);
                    Color c = Theme.Accent;
                    Color cBright = PhoneUi.Look.Mix(c, Color.White, 0.5);
                    Rectangle area = new Rectangle((int)(it.At.X - half), (int)(it.At.Y - half), (int)(half * 2), (int)(half * 2));
                    it.Layer.Draw(area, delegate(Graphics g)
                    {
                        // 바깥 네온 광채 링
                        float r1 = (float)((8 + 38 * e) * k);
                        using (var glow = new Pen(Color.FromArgb((int)(120 * alpha), c), (float)((5.0 + 3.0 * alpha) * k)))
                            g.DrawEllipse(glow, it.At.X - r1, it.At.Y - r1, r1 * 2, r1 * 2);
                        using (var core = new Pen(Color.FromArgb((int)(240 * alpha), cBright), (float)((2.0 + 1.4 * alpha) * k)))
                            g.DrawEllipse(core, it.At.X - r1, it.At.Y - r1, r1 * 2, r1 * 2);

                        // 두 번째 잔물결 링
                        if (f > 0.12f)
                        {
                            float f2 = (f - 0.12f) / 0.88f;
                            float e2 = Fx.Ease(f2);
                            float a2 = Math.Max(0f, 1f - f2);
                            float r2 = (float)((5 + 24 * e2) * k);
                            using (var p2 = new Pen(Color.FromArgb((int)(180 * a2), 255, 255, 255), (float)(1.6 * k)))
                                g.DrawEllipse(p2, it.At.X - r2, it.At.Y - r2, r2 * 2, r2 * 2);
                        }

                        // 클릭 중심 빛 점
                        if (f < 0.35f)
                        {
                            float q = (float)(5.5 * k * (1f - f / 0.35f));
                            using (var br = new SolidBrush(Color.FromArgb((int)(230 * (1f - f / 0.35f)), 255, 255, 255)))
                                g.FillEllipse(br, it.At.X - q, it.At.Y - q, q * 2, q * 2);
                        }
                    });
                }
                catch (Exception ex)
                {
                    Store.Log("매크로 네온 물결 " + ex.Message);
                }
            }

            void HideBorders()
            {
                foreach (FxLayer l in new[] { top, bottom, left, right })
                    try { l.Hide(); } catch { }
            }

            public void Dispose()
            {
                if (Disposed) return;
                Disposed = true;
                try { tick.Stop(); tick.Dispose(); } catch { }
                foreach (FxLayer l in new[] { top, bottom, left, right })
                    try { l.Hide(); l.Close(); l.Dispose(); } catch { }
                foreach (RippleItem it in ripples)
                    try { it.Layer.Hide(); it.Layer.Close(); it.Layer.Dispose(); } catch { }
                ripples.Clear();
                foreach (FxLayer l in pool)
                    try { l.Hide(); l.Close(); l.Dispose(); } catch { }
                pool.Clear();
            }
        }
    }

    // ───────────────────────── 설정 › 화면 꾸미기 › 연출 ─────────────────────────
    public partial class MainForm
    {
        void AddVisualFxSettings(SettingsForm f)
        {
            f.AddHeading("연출", "\uE734", "글씨뽑기·알림·캡처·매크로에 부드러운 시각 연출을 켜고 꺼요", "작업 진행을 눈으로 또렷하게 보고 싶을 때", true);
            f.AddNote("글자 뽑기 스캔선만 처음부터 켜져 있고, 나머지 셋은 꺼져 있어요. 마음에 드는 연출만 켜고 [저장]을 누르세요. 아래 미리보기 버튼으로 바로 확인해 볼 수 있어요.");
            f.AddCheck("OCR 레이저 스캔 바", VisualFx.KeyOcrLaser, true, VisualFx.TipOcrLaser);
            f.AddNote("무엇을: 글자 뽑기로 고른 곳 위에 스캔선이 훑고 지나가요 · 어떻게: 읽는 동안 오르내리다 끝나면 사라져요(너무 빨리 끝나도 한 번은 보여요).");
            f.AddCheck("다이나믹 아일랜드식 알약 알림", VisualFx.KeyIslandToast, false, VisualFx.TipIslandToast);
            f.AddNote("언제: 짧은 알림을 화면 위 가운데에서 깔끔하게 보고 싶을 때 · 어떻게: 둥근 알약 알림이 부드럽게 펼쳐졌다가 잠시 뒤 접혀요.");
            f.AddCheck("캡처 직후 미니 썸네일 카드", VisualFx.KeyCaptureCard, false, VisualFx.TipCaptureCard);
            f.AddNote("언제: 캡처 직후 구석에서 미리보기를 보고 바로 복사·폴더 열기를 하고 싶을 때 · 어떻게: 오른쪽 아래에 작은 미리보기 카드가 떠요.");
            f.AddCheck("매크로 실행 중 화면 테두리 네온 + 클릭 물결", VisualFx.KeyMacroNeon, false, VisualFx.TipMacroNeon);
            f.AddNote("언제: 매크로가 도는 중인지, 방금 어디를 눌렀는지 한눈에 보고 싶을 때 · 어떻게: 화면 테두리가 부드럽게 빛나고 클릭 자리에 물결이 퍼져요.");
            f.AddControl(new VisualFxPreviewBar(f, f.Tips));
        }

        sealed class VisualFxPreviewBar : FlowLayoutPanel
        {
            internal VisualFxPreviewBar(Control host, ToolTip tips)
            {
                FlowDirection = FlowDirection.LeftToRight;
                WrapContents = true;
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                Margin = new Padding(0, 4, 0, 8);
                Padding = new Padding(0);
                BackColor = Theme.Back;

                AddBtn("OCR 스캔 미리보기", "글자 뽑기 레이저 스캔 바를 1.8초 동안 시범으로 보여 줘요.", delegate { OcrLaserFx.Preview(); }, tips);
                AddBtn("알약 알림 미리보기", "화면 위 가운데 알약 알림을 시범으로 띄워 줘요.", delegate { IslandToastFx.Preview(); }, tips);
                AddBtn("캡처 카드 미리보기", "오른쪽 아래 미니 썸네일 카드를 시범으로 띄워 줘요.", delegate { CaptureCardFx.Preview(); }, tips);
                AddBtn("매크로 네온 미리보기", "화면 테두리 네온 빛과 클릭 물결을 1.6초 동안 시범으로 보여 줘요.", delegate { MacroNeonFx.Preview(host); }, tips);

                Tag = (Action<int>)delegate(int w)
                {
                    MaximumSize = new Size(Math.Max(220, w), 0);
                    Size = GetPreferredSize(new Size(Math.Max(220, w), 0));
                };
            }

            void AddBtn(string text, string tip, Action run, ToolTip tips)
            {
                Font bf = Theme.Font(9f * Theme.Zoom);
                int w = Math.Max((int)(120 * Theme.Zoom), TextRenderer.MeasureText(text, bf).Width + (int)(28 * Theme.Zoom));
                int h = (int)(32 * Theme.Zoom);
                Button b = Ui.SubButton(text, new Rectangle(0, 0, w, h));
                b.Font = bf;
                b.Margin = new Padding(0, 0, 8, 6);
                b.Click += delegate { try { run(); } catch (Exception ex) { Store.Log("연출 미리보기 " + ex.Message); } };
                tips.SetToolTip(b, tip);
                Controls.Add(b);
            }
        }
    }
}
