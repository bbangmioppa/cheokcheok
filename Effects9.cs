// 🎞 화면 효과 9차 — 캡처 6개 + 매크로 6개
// 모두 설정 › 움직임 고르기에서 따로 끌 수 있고(처음엔 켜짐), 끄면(또는 '모든 움직임'·Windows 애니메이션을 끄면) 예전 동작과 똑같아요.
// 공통 약속: 글자·단추는 처음부터 보임(효과는 그림만 움직여요) · 0.5초 안쪽(0.26~0.40초) · 마우스 클릭 통과 · 캡처에 안 찍힘
//          · 움직일 때만 타이머가 돌고 끝나면 없앰 · 색은 화면 꾸미기의 대표색(스킨)을 따름 · 동물 캐릭터 없음
//   캡처   C9-2 자르기 손잡이(cropgrip) · C9-3 글자 메모 꼬리선(notetail) · C9-4 이어붙인 자리 빛(seamglow)
//          C9-5 강조 조명(spotlight) · C9-7 격자 맞춤 줄(gridsnap) · C9-8 끌어 놓기 퍼짐(dropspread)
//   매크로 M9-1 대기 시간 막대(waitbar) · M9-2 조건 갈림길(branch) · M9-5 즐겨찾기 별(starfill)
//          M9-6 순서 바꾸기 비켜섬(rowgap) · M9-7 단계 끄기(stepoff) · M9-8 반복 묶음 괄호(brace)
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    // 목록(ListView) 위에 효과 그림을 얹을 때 같이 쓰는 도구
    internal static class ListGeo
    {
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }

        // 줄이 보이는 곳(머리줄 아래)의 화면 사각형
        internal static Rectangle Clip(ListView list)
        {
            Point o = list.PointToScreen(Point.Empty); int head = 0; RECT hr;
            IntPtr hh = SendMessage(list.Handle, 0x101F, IntPtr.Zero, IntPtr.Zero);   // LVM_GETHEADER
            if (hh != IntPtr.Zero && GetWindowRect(hh, out hr)) head = hr.B - hr.T;
            return new Rectangle(o.X, o.Y + head, list.ClientSize.Width, Math.Max(0, list.ClientSize.Height - head));
        }
        // 효과를 얹어도 되는 목록인가(보이고 · 창이 접히지 않았고 · 너무 길지 않음)
        internal static bool Usable(ListView list)
        {
            if (list == null || list.IsDisposed || !list.IsHandleCreated || !list.Visible || list.Items.Count > 600) return false;
            Form f = list.FindForm();
            return f != null && !f.IsDisposed && f.Visible && f.WindowState != FormWindowState.Minimized;
        }
        internal static string[] Cells(ListViewItem it)
        {
            var cells = new string[it.SubItems.Count];
            for (int c = 0; c < cells.Length; c++) cells[c] = it.SubItems[c].Text;
            return cells;
        }
        // 줄 한 개의 칸 글자를 그려요(효과용 복사본)
        internal static void DrawCells(Graphics g, ListView list, string[] cells, float x0, float y, float h, Color fore, double k)
        {
            float x = x0;
            using (var sf = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            using (var ink = new SolidBrush(fore))
                for (int c = 0; c < cells.Length && c < list.Columns.Count; c++)
                {
                    int w = list.Columns[c].Width;
                    g.DrawString(cells[c], list.Font, ink, new RectangleF(x + (float)(6 * k), y, Math.Max(1, w - (float)(8 * k)), h), sf);
                    x += w;
                }
        }
    }

    // ───────────────────────── 캡처 ─────────────────────────

    // C9-2 자르기 손잡이: 고를 칸을 정하면(손을 떼면) 네 모서리의 손잡이가 바깥에서 모서리로 딱 맞춰져요(0.30초).
    //     캡처 화면 안(모자이크·번호 도장을 쓰거나 W 로 창을 고른 때)에서는 그 자리에서, 바로 찍는 때는 찍은 자리 위에 잠깐 나타나요.
    internal static class CropGripFx
    {
        internal const int Ms = 300, Hold = 180;
        // 1 = 바깥에 떠 있음 · 0 = 모서리에 붙음
        internal static float Pull(float t) { return 1f - Fx.Ease(Fx8.Clamp(t)); }
        // o = 고른 칸 둘레 사각형(2px 키운 것) · 손잡이 네 개의 가운데
        internal static PointF[] Centers(Rectangle o, float t, double k)
        {
            float off = (float)(20 * k) * Pull(t);
            return new[] { new PointF(o.Left - off, o.Top - off), new PointF(o.Right + off, o.Top - off),
                new PointF(o.Left - off, o.Bottom + off), new PointF(o.Right + off, o.Bottom + off) };
        }
        internal static void DrawHandles(Graphics g, Rectangle o, float t, double k, float fade)
        {
            float pull = Pull(t), half = (float)(5 * k) * (1f + 0.7f * pull);
            PointF[] cs = Centers(o, t, k);
            PointF[] real = { new PointF(o.Left, o.Top), new PointF(o.Right, o.Top), new PointF(o.Left, o.Bottom), new PointF(o.Right, o.Bottom) };
            using (var guide = new Pen(Fx8.A(Fx.Ink, 0.6f * fade * pull), 2f))
                for (int i = 0; i < 4; i++) if (pull > 0.02f) g.DrawLine(guide, cs[i], real[i]);
            using (var fill = new SolidBrush(Fx8.A(Color.White, fade)))
            using (var pen = new Pen(Fx8.A(Fx.Ink, fade), 2f))
                foreach (PointF c in cs) { g.FillRectangle(fill, c.X - half, c.Y - half, 2 * half, 2 * half); g.DrawRectangle(pen, c.X - half, c.Y - half, 2 * half, 2 * half); }
        }
        // sel = 화면 좌표의 고른 칸. 못 쓰면 false
        internal static bool Play(Rectangle sel)
        {
            if (sel.Width < 12 || sel.Height < 12) return false;
            double k = MultiMon.ScaleAt(sel.Location); int pad = (int)Math.Ceiling(34 * k);
            Rectangle o = Rectangle.Inflate(sel, 2, 2);
            Func<float, Rectangle[]> areas = delegate(float t)
            {
                return new[] { new Rectangle(o.Left - pad, o.Top - pad, 2 * pad, 2 * pad), new Rectangle(o.Right - pad, o.Top - pad, 2 * pad, 2 * pad),
                    new Rectangle(o.Left - pad, o.Bottom - pad, 2 * pad, 2 * pad), new Rectangle(o.Right - pad, o.Bottom - pad, 2 * pad, 2 * pad) };
            };
            return Fx8Run.Start("cropgrip", Ms, Hold, areas, delegate(Graphics g, float t, float fade) { DrawHandles(g, o, t, k, fade); }, null, true) != null;
        }
    }

    // C9-5 강조 조명: 고른 칸이 정해지면 고른 칸만 밝게 남고 바깥은 조금 밝았다가 천천히 어두워져요(0.30초).
    internal static class SpotFx
    {
        internal const int Ms = 300;
        // 바깥에 얹는 '원래 화면'의 진하기(0.62 → 0)
        internal static float Lift(float t) { return 0.62f * (1f - Fx.Ease(Fx8.Clamp(t))); }
        internal static void Draw(Graphics g, Bitmap shot, Rectangle sel, Size client, float t)
        {
            float a = Lift(t);
            if (t >= 1f || a <= 0.01f || shot == null) return;
            var state = g.Save();
            try
            {
                g.SetClip(sel, CombineMode.Exclude);
                using (var ia = new ImageAttributes())
                {
                    ia.SetColorMatrix(new ColorMatrix { Matrix33 = a });
                    g.DrawImage(shot, new Rectangle(0, 0, client.Width, client.Height), 0, 0, shot.Width, shot.Height, GraphicsUnit.Pixel, ia);
                }
            }
            finally { g.Restore(state); }
        }
    }

    // C9-7 격자 맞춤: 범위를 끌어 고를 때 가장자리가 화면의 100칸(픽셀) 격자 줄에 맞으면 그 줄만 잠깐 진해져요(0.28초).
    internal static class GridSnapFx
    {
        internal const int Ms = 280, Step = 100, Tol = 1;
        // v 가 격자 줄(100의 배수 ±1)에 맞으면 그 줄 번호
        internal static bool Aligned(int v, out int line)
        {
            int r = ((v % Step) + Step) % Step;
            if (r <= Tol) { line = v - r; return true; }
            if (Step - r <= Tol) { line = v + (Step - r); return true; }
            line = int.MinValue; return false;
        }
        // 고른 칸의 네 가장자리 중 격자에 맞은 줄들(세로 "v400" · 가로 "h200"). 0 줄은 화면 가장자리라 뺌
        internal static List<string> Lines(Rectangle sel)
        {
            var list = new List<string>(); int line;
            if (Aligned(sel.Left, out line) && line > 0) list.Add("v" + line);
            if (Aligned(sel.Right, out line) && line > 0 && !list.Contains("v" + line)) list.Add("v" + line);
            if (Aligned(sel.Top, out line) && line > 0) list.Add("h" + line);
            if (Aligned(sel.Bottom, out line) && line > 0 && !list.Contains("h" + line)) list.Add("h" + line);
            return list;
        }
        // on = 지금 맞아 있는 줄(옅게) · fresh = 방금 맞은 줄(t: 0 진함 → 1 옅음)
        internal static void Draw(Graphics g, Size client, ICollection<string> on, ICollection<string> fresh, float t)
        {
            t = Fx8.Clamp(t);
            using (var thin = new Pen(Fx8.A(Fx.Ink, 0.42f), 1f))
                foreach (string s in on)
                {
                    int pos = int.Parse(s.Substring(1), CultureInfo.InvariantCulture);
                    if (s[0] == 'v') g.DrawLine(thin, pos, 0, pos, client.Height); else g.DrawLine(thin, 0, pos, client.Width, pos);
                }
            float strong = 1f - t;
            if (strong <= 0.02f) return;
            using (var halo = new Pen(Fx8.A(Color.White, 0.85f * strong), 5f))
            using (var line = new Pen(Fx8.A(Fx.Ink, strong), 3f))
            using (var font = Theme.Bold(9.5f))
                foreach (string s in fresh)
                {
                    int pos = int.Parse(s.Substring(1), CultureInfo.InvariantCulture);
                    bool vertical = s[0] == 'v';
                    if (vertical) { g.DrawLine(halo, pos, 0, pos, client.Height); g.DrawLine(line, pos, 0, pos, client.Height); }
                    else { g.DrawLine(halo, 0, pos, client.Width, pos); g.DrawLine(line, 0, pos, client.Width, pos); }
                    Fx.Label(g, "격자 " + pos, font, vertical ? new RectangleF(pos + 8, 40, 78, 22) : new RectangleF(40, pos + 8, 78, 22));
                }
        }
    }

    // C9-3 글자 메모 꼬리선: 캡처 편집의 [메모]로 글을 붙이면 메모 상자가 내려앉고 가리키는 꼬리선이 대상까지 그어져요(0.32초).
    internal static class NoteFx
    {
        internal const int Ms = 320;
        internal const int MaxWidth = 240;
        internal static Font NoteFont() { using (Font base_ = Theme.Font(10f)) return new Font(base_.FontFamily, 15f, FontStyle.Regular, GraphicsUnit.Pixel); }
        internal static SizeF Measure(Graphics g, string text)
        {
            using (var f = NoteFont()) { SizeF s = g.MeasureString(text ?? "", f, MaxWidth); return new SizeF((float)Math.Ceiling(s.Width) + 18f, (float)Math.Ceiling(s.Height) + 12f); }
        }
        // 메모 상자 왼쪽 위: 가리킬 곳 위쪽(자리가 없으면 아래쪽) · 그림 안에 다 들어오게
        internal static Point BoxPos(Point target, SizeF size, Size image)
        {
            float x = Math.Max(4f, Math.Min(target.X + 36f, image.Width - size.Width - 4f));
            float y = target.Y - size.Height - 38f;
            if (y < 4f) y = target.Y + 38f;
            y = Math.Max(4f, Math.Min(y, image.Height - size.Height - 4f));
            return new Point((int)x, (int)y);
        }
        // t = 1 이면 완성 모양(저장·복사 그림은 늘 이 모양)
        internal static void Draw(Graphics g, Point target, Point boxPos, string text, float t)
        {
            t = Fx8.Clamp(t);
            SizeF sz = Measure(g, text);
            float e = Fx.Ease(Math.Min(1f, t / 0.6f)), drop = (1f - e) * 16f;
            var box = new RectangleF(boxPos.X, boxPos.Y - drop, sz.Width, sz.Height);
            PointF anchor = new PointF(Math.Max(box.Left + 8f, Math.Min(box.Right - 8f, target.X)), target.Y < box.Top ? box.Top : box.Bottom);
            if (target.Y >= box.Top && target.Y <= box.Bottom) anchor = new PointF(target.X < box.Left ? box.Left : box.Right, (box.Top + box.Bottom) / 2f);
            float tail = Fx.Ease(Fx8.Clamp((t - 0.35f) / 0.65f));
            PointF tip = new PointF(anchor.X + (target.X - anchor.X) * tail, anchor.Y + (target.Y - anchor.Y) * tail);
            using (var halo = new Pen(Color.White, 7f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var red = new Pen(Color.FromArgb(224, 36, 36), 3f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (tail > 0.01f) { g.DrawLine(halo, anchor, tip); g.DrawLine(red, anchor, tip); }
                using (var path = Fx8.RoundRect(box, 10f))
                using (var fill = new SolidBrush(Color.FromArgb(255, 244, 196)))
                { g.FillPath(fill, path); g.DrawPath(halo, path); g.DrawPath(red, path); }
                if (tail > 0.9f)
                {
                    float r = 6f;
                    using (var dot = new SolidBrush(Color.FromArgb(224, 36, 36)))
                    { g.FillEllipse(Brushes.White, target.X - r - 2, target.Y - r - 2, 2 * r + 4, 2 * r + 4); g.FillEllipse(dot, target.X - r, target.Y - r, 2 * r, 2 * r); }
                }
            }
            using (var f = NoteFont())
            using (var ink = new SolidBrush(Color.FromArgb(40, 36, 28)))
                g.DrawString(text ?? "", f, ink, new RectangleF(box.X + 9f, box.Y + 6f, MaxWidth, box.Height));
        }
    }

    // 메모 글을 한 줄 받는 작은 창(캡처 편집 [메모])
    internal sealed class NoteInputForm : Form
    {
        internal static Func<string> Override;   // 점검용: 창을 띄우지 않고 글을 정해 줘요
        readonly TextBox box;
        internal static string Ask(IWin32Window owner)
        {
            if (Override != null) return Override();
            using (var f = new NoteInputForm()) return f.ShowDialog(owner) == DialogResult.OK ? f.box.Text.Trim() : null;
        }
        NoteInputForm()
        {
            float z = Theme.Zoom;
            Text = "메모 글"; Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size((int)(360 * z), (int)(124 * z));
            var label = new Label { Text = "그림에 붙일 메모를 적어 주세요 (한두 줄)", AutoSize = true, Location = new Point(14, 12) };
            box = new TextBox { Location = new Point(14, (int)(38 * z)), Width = ClientSize.Width - 28, MaxLength = 80, AccessibleName = "메모 글" };
            var ok = new Button { Text = "붙이기", DialogResult = DialogResult.OK, Size = new Size((int)(88 * z), (int)(30 * z)) };
            var cancel = new Button { Text = "취소", DialogResult = DialogResult.Cancel, Size = new Size((int)(80 * z), (int)(30 * z)) };
            cancel.Location = new Point(ClientSize.Width - cancel.Width - 14, ClientSize.Height - cancel.Height - 12);
            ok.Location = new Point(cancel.Left - ok.Width - 8, cancel.Top);
            Controls.AddRange(new Control[] { label, box, ok, cancel });
            AcceptButton = ok; CancelButton = cancel;
            var tip = new ToolTip { AutoPopDelay = 20000 };
            tip.SetToolTip(box, "언제: 그림의 한 곳을 글로 설명할 때. 어떻게: 적고 Enter를 누르면 그 곳을 가리키는 메모 상자가 붙어요.");
            Disposed += delegate { tip.Dispose(); };
        }
    }

    // C9-4 이어붙인 자리 빛: 긴 화면(스크롤) 캡처가 끝나 알림 미리보기가 뜨면 장과 장이 이어진 자리마다 얇은 선이 한 번 빛나요(0.40초).
    internal static class SeamGlow
    {
        internal const int Ms = 400;
        // 알림이 곧 읽어 가는 값(긴 화면 캡처가 끝나는 곳에서 정해요): 이어진 자리의 세로 위치(그림 px) · 그림 전체 높이
        internal static int[] PendingSeams; internal static int PendingHeight;
        internal static float Intensity(float t) { return (float)Math.Sin(Math.PI * Fx8.Clamp(t)); }
        internal static void Draw(Graphics g, Rectangle thumb, int[] seams, int imageH, float t)
        {
            if (seams == null || imageH <= 0 || t >= 1f) return;
            float it = Intensity(t); if (it <= 0.02f) return;
            using (var glow = new Pen(Fx8.A(Fx.Ink, 0.35f * it), 6f))
            using (var halo = new Pen(Fx8.A(Color.White, 0.9f * it), 3f))
            using (var line = new Pen(Fx8.A(Fx.Ink, it), 1.5f))
            {
                float lastY = -100f;
                foreach (int y in seams)
                {
                    float ty = thumb.Y + (float)y * thumb.Height / imageH;
                    if (ty <= thumb.Top || ty >= thumb.Bottom || ty - lastY < 3f) continue;   // 너무 촘촘한 줄은 건너뜀
                    lastY = ty;
                    g.DrawLine(glow, thumb.Left, ty, thumb.Right, ty); g.DrawLine(halo, thumb.Left, ty, thumb.Right, ty); g.DrawLine(line, thumb.Left, ty, thumb.Right, ty);
                }
            }
        }
    }

    // C9-8 캡처 끌어 놓기: [캡처 기록]의 줄을 다른 창으로 끌어다 놓으면 놓은 자리에 테두리가 한 번 퍼져요(0.34초).
    internal static class DropSpreadFx
    {
        internal const int Ms = 340, Hold = 160;
        // t: 0 = 작은 상자 → 1 = 퍼진 상자
        internal static RectangleF BoxAt(Point at, float t, double k)
        {
            float s = 0.35f + 0.65f * Fx.Ease(Fx8.Clamp(t)), w = (float)(190 * k) * s, h = (float)(124 * k) * s;
            return new RectangleF(at.X - w / 2f, at.Y - h / 2f, w, h);
        }
        internal static bool Play(Point at)
        {
            double k = MultiMon.ScaleAt(at); int rw = (int)(230 * k), rh = (int)(190 * k);
            var area = new Rectangle(at.X - rw / 2, at.Y - (int)(80 * k), rw, rh);
            Func<float, Rectangle[]> areas = delegate(float t) { return new[] { area }; };
            return Fx8Run.Start("dropspread", Ms, Hold, areas, delegate(Graphics g, float t, float fade) { Draw(g, at, t, fade, k); }, null, true) != null;
        }
        internal static void Draw(Graphics g, Point at, float t, float fade, double k)
        {
            RectangleF b = BoxAt(at, t, k);
            using (var path = Fx8.RoundRect(b, (float)(14 * k)))
            {
                using (var tint = new SolidBrush(Fx8.A(Fx.Ink, 0.16f * fade))) g.FillPath(tint, path);
                using (var halo = new Pen(Fx8.A(Color.White, 0.9f * fade), (float)(7 * k))) g.DrawPath(halo, path);
                using (var pen = new Pen(Fx8.A(Fx.Ink, fade), (float)(3.5 * k))) g.DrawPath(pen, path);
            }
            if (t > 0.35f && fade > 0.45f)
                using (var font = Theme.Bold(10f))
                    Fx.Label(g, "여기에 놓았어요", font, new RectangleF(at.X - (float)(64 * k), b.Bottom + (float)(8 * k), (float)(128 * k), (float)(24 * k)));
        }
    }

    // ───────────────────────── 매크로 ─────────────────────────

    // M9-1 대기 시간 막대: 동작 편집 창의 '기다릴 시간' 숫자와 같은 값을 막대로 끌어서 정해요. 길이와 초 숫자가 같이 늘어요(0.30초).
    internal sealed class WaitBar : Control
    {
        internal const int MaxMs = 10000, StepMs = 100, Ms = 300;
        readonly NumericUpDown box;
        bool dragging; double shown, from, to;   // shown = 지금 보이는 시간(ms)
        internal WaitBar(NumericUpDown source)
        {
            box = source;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            float z = Theme.Zoom;
            Size = new Size((int)(350 * z), (int)(34 * z)); Cursor = Cursors.Hand; TabStop = false; AccessibleName = "기다릴 시간 막대";
            shown = (double)box.Value;
            box.ValueChanged += delegate { OnValue(); };
        }
        internal double Shown { get { return shown; } }
        internal bool Dragging { get { return dragging; } }
        static double Frac(double ms) { return Math.Max(0.0, Math.Min(1.0, ms / MaxMs)); }
        void OnValue()
        {
            if (IsDisposed) return;
            if (dragging) { shown = (double)box.Value; Invalidate(); return; }
            from = shown; to = (double)box.Value;
            Anim.Run(this, "waitbar", Ms, delegate(float t) { shown = from + (to - from) * t; Invalidate(); });
        }
        Rectangle Track { get { int labelW = (int)(112 * Theme.Zoom); return new Rectangle(8, Height / 2 - 4, Math.Max(20, Width - labelW - 24), 8); } }
        internal int MsAt(int x)
        {
            Rectangle tr = Track;
            double f = Math.Max(0.0, Math.Min(1.0, (x - tr.Left) / (double)tr.Width));
            return (int)(Math.Round(f * MaxMs / StepMs) * StepMs);
        }
        internal void SetMs(int ms)
        {
            ms = Math.Max(0, Math.Min(MaxMs, ms));
            if (ms > (int)box.Maximum) ms = (int)box.Maximum;
            box.Value = ms;
        }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button != MouseButtons.Left) return; dragging = true; Capture = true; SetMs(MsAt(e.X)); }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) SetMs(MsAt(e.X)); }
        protected override void OnMouseUp(MouseEventArgs e) { if (dragging) { dragging = false; Capture = false; shown = (double)box.Value; Invalidate(); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle tr = Track; float z = Theme.Zoom;
            using (var back = new SolidBrush(Theme.Line)) g.FillRectangle(back, tr);
            int fill = (int)Math.Round(tr.Width * Frac(shown));
            if (fill > 0) using (var br = new SolidBrush(Theme.Accent)) g.FillRectangle(br, tr.Left, tr.Top, fill, tr.Height);
            float cx = tr.Left + fill, cy = tr.Top + tr.Height / 2f, r = 8f * z;
            g.FillEllipse(Brushes.White, cx - r, cy - r, 2 * r, 2 * r);
            using (var pen = new Pen(Theme.Accent, 2.5f)) g.DrawEllipse(pen, cx - r, cy - r, 2 * r, 2 * r);
            string text = ((double)Math.Max(0, shown) / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + "초 기다림";
            using (var f = Theme.Bold(9.5f * z))
                TextRenderer.DrawText(g, text, f, new Rectangle(tr.Right + 10, 0, Width - tr.Right - 10, Height), Theme.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }
    }

    // M9-2 조건 갈림길: '글자·그림이 보이면 클릭' 편집 창에서 "보이면 / 안 보이면" 두 갈래 선이 갈라지며 그려져요(0.40초).
    //     갈림길 글(있으면·없으면)은 처음부터 다 보여요.
    internal sealed class BranchView : Control
    {
        internal const int Ms = 400;
        readonly Func<string> subject, missText;
        float t = 1f;
        internal BranchView(Func<string> subject, Func<string> missText)
        {
            this.subject = subject; this.missText = missText;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            float z = Theme.Zoom;
            Size = new Size((int)(350 * z), (int)(104 * z)); TabStop = false; AccessibleName = "조건 갈림길 그림";
        }
        internal float Progress { get { return t; } }
        // 선을 처음부터 다시 그어요(끄면 바로 다 그어진 모양)
        internal void Replay()
        {
            if (IsDisposed) return;
            t = 0f;
            Anim.Run(this, "branch", Ms, delegate(float p) { t = p; Invalidate(); });
            Invalidate();
        }
        // 갈래 선 끝 점들(점검용): 가운데 줄기 아래 · 왼쪽 갈래 · 오른쪽 갈래
        internal static readonly Color Warn = Color.FromArgb(214, 130, 30);
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; float z = Theme.Zoom;
            string s = subject == null ? "" : subject(); if (s.Length > 26) s = s.Substring(0, 26) + "…";
            var root = new RectangleF(Width / 2f - 96 * z, 2, 192 * z, 24 * z);
            float lx = Width * 0.25f, rx = Width * 0.75f, cx = Width / 2f, midY = 46 * z, boxTop = Height - 30 * z - 2;
            var left = new RectangleF(2, boxTop, Width / 2f - 8, 30 * z);
            var right = new RectangleF(Width / 2f + 6, boxTop, Width / 2f - 8, 30 * z);
            // 선: 줄기(0~0.3) → 가로 갈래(0.3~0.65) → 아래로(0.65~1)
            float stem = Fx8.Clamp(t / 0.3f), spread = Fx8.Clamp((t - 0.3f) / 0.35f), down = Fx8.Clamp((t - 0.65f) / 0.35f);
            using (var accent = new Pen(Theme.Accent, 2.5f * z) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var warn = new Pen(Warn, 2.5f * z) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                float y1 = root.Bottom + (midY - root.Bottom) * stem;
                g.DrawLine(accent, cx, root.Bottom, cx, y1);
                if (spread > 0f)
                {
                    g.DrawLine(accent, cx, midY, cx + (lx - cx) * spread, midY);
                    g.DrawLine(warn, cx, midY, cx + (rx - cx) * spread, midY);
                }
                if (down > 0f)
                {
                    g.DrawLine(accent, lx, midY, lx, midY + (boxTop - midY) * down);
                    g.DrawLine(warn, rx, midY, rx, midY + (boxTop - midY) * down);
                }
            }
            Fx.Label(g, s, Font, root);
            Pill(g, left, "보이면 → 그 자리 클릭", Color.FromArgb(214, 240, 233), Theme.Accent, 9f * z);
            Pill(g, right, "안 보이면 → " + (missText == null ? "" : missText()), Color.FromArgb(255, 238, 208), Warn, 9f * z);
        }
        // 글이 칸보다 길면 글자를 조금씩 줄여서라도 다 보이게 해요(칸 바탕은 연한 색 · 글자는 짙은 색이라 어느 스킨에서도 읽혀요)
        static void Pill(Graphics g, RectangleF r, string text, Color fill, Color edge, float size)
        {
            using (var path = Fx8.RoundRect(r, 10f))
            {
                using (var b = new SolidBrush(fill)) g.FillPath(b, path);
                using (var p = new Pen(edge, 1.5f)) g.DrawPath(p, path);
            }
            Font f = Theme.Bold(size);
            while (size > 7f && g.MeasureString(text, f).Width > r.Width - 8) { f.Dispose(); size -= 0.5f; f = Theme.Bold(size); }
            using (f)
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            using (var ink = new SolidBrush(Color.FromArgb(29, 36, 48))) g.DrawString(text, f, ink, new RectangleF(r.X + 4, r.Y, r.Width - 8, r.Height), sf);
        }
    }

    // M9-5 즐겨찾기 별: 문장 고르기 판에서 ★ 고정을 하면 별 테두리 안쪽이 가운데부터 채워져요(0.26초).
    internal static class StarFx
    {
        internal const int Ms = 260;
        internal static GraphicsPath StarPath(PointF c, float r)
        {
            var pts = new PointF[10];
            for (int i = 0; i < 10; i++)
            {
                double a = -Math.PI / 2 + i * Math.PI / 5; float rad = i % 2 == 0 ? r : r * 0.42f;
                pts[i] = new PointF(c.X + (float)(Math.Cos(a) * rad), c.Y + (float)(Math.Sin(a) * rad));
            }
            var p = new GraphicsPath(); p.AddPolygon(pts); return p;
        }
        // fill: 0 = 테두리만 · 1 = 안쪽이 다 참(가운데부터 번져요)
        internal static void Draw(Graphics g, PointF c, float r, float fill, Color ink)
        {
            fill = Fx8.Clamp(fill);
            var mode = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var star = StarPath(c, r))
            {
                if (fill > 0.01f)
                {
                    float rr = r * 1.1f * Fx.Ease(fill);
                    var state = g.Save();
                    using (var circle = new GraphicsPath())
                    {
                        circle.AddEllipse(c.X - rr, c.Y - rr, 2 * rr, 2 * rr);
                        g.SetClip(circle, CombineMode.Intersect);
                        using (var br = new SolidBrush(ink)) g.FillPath(br, star);
                    }
                    g.Restore(state);
                }
                using (var pen = new Pen(ink, 1.6f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, star);
            }
            g.SmoothingMode = mode;
        }
    }

    // M9-6 순서 바꾸기 비켜섬: 동작 줄을 끌어 놓을 자리가 정해지면 그 아래 줄들이 비켜서 자리를 열어 줘요(0.34초). 놓으면 기존 '목록 자리 바꿈'이 이어져요.
    internal static class RowGapFx
    {
        internal const int Ms = 340, Gap = 16;
        static ListView curList; static int curBoundary = -1;
        internal static int Boundary { get { return curBoundary; } }
        internal static float Shift(float t, double k) { return (float)(Gap * k) * Fx.Ease(Fx8.Clamp(t)); }
        // boundary = 이 번호 줄 위에 놓음(줄 수와 같으면 맨 끝). 같은 자리면 그대로 둬요
        internal static void Show(ListView list, int boundary)
        {
            try
            {
                if (!Fx.On("rowgap") || !ListGeo.Usable(list) || boundary < 0 || boundary > list.Items.Count) { Hide(); return; }
                if (curList == list && curBoundary == boundary && Fx8.Active("rowgap")) return;
                Hide();
                curList = list; curBoundary = boundary;
                ListView l = list; int b = boundary; Rectangle clip = ListGeo.Clip(l); Point origin = l.PointToScreen(Point.Empty); double k = MultiMon.ScaleAt(origin);
                Func<float, Rectangle[]> areas = delegate(float t) { return new[] { clip }; };
                Func<bool> gone = delegate { return curList != l || curBoundary != b || !ListGeo.Usable(l); };
                Fx8Run r = Fx8Run.Start("rowgap", Ms, 600000, areas, delegate(Graphics g, float t, float fade) { Paint(g, l, b, clip, origin, k, t); }, gone, true);
                if (r == null) { curList = null; curBoundary = -1; }
            }
            catch (Exception e) { Store.Log("비켜섬 " + e.Message); }
        }
        internal static void Hide() { Fx8Run.Stop("rowgap"); curList = null; curBoundary = -1; }

        static void Paint(Graphics g, ListView list, int boundary, Rectangle clip, Point origin, double k, float t)
        {
            float shift = Shift(t, k);
            int n = list.Items.Count;
            float baseY = boundary < n ? origin.Y + list.Items[boundary].Bounds.Y : (n > 0 ? origin.Y + list.Items[n - 1].Bounds.Bottom : clip.Y);
            using (var back = new SolidBrush(list.BackColor))
                if (boundary < n) g.FillRectangle(back, clip.X, baseY, clip.Width, Math.Max(0, clip.Bottom - baseY));
            for (int i = boundary; i < n; i++)
            {
                Rectangle bd = list.Items[i].Bounds;
                float y = origin.Y + bd.Y + shift;
                if (y > clip.Bottom) break;
                if (list.Items[i].Selected) using (var sel = new SolidBrush(Fx8.A(Fx.Ink, 0.18f))) g.FillRectangle(sel, origin.X + bd.X, y, bd.Width, bd.Height);
                ListGeo.DrawCells(g, list, ListGeo.Cells(list.Items[i]), origin.X + bd.X, y, bd.Height, list.ForeColor, k);
            }
            float by = baseY + shift / 2f - 1.5f;
            using (var halo = new SolidBrush(Fx8.A(Color.White, 0.9f))) g.FillRectangle(halo, clip.X + 2, by - 1.5f, clip.Width - 4, 6f);
            using (var bar = new SolidBrush(Fx.Ink)) g.FillRectangle(bar, clip.X + 2, by, clip.Width - 4, 3f);
        }
    }

    // M9-7 단계 끄기: 동작 줄을 끄면 줄이 흐려지며 가운데 줄이 그어져요(0.26초). 끈 단계는 재생 때 건너뛰어요.
    internal static class StepOffFx
    {
        internal const int Ms = 260;
        internal static bool Play(ListView list, int index)
        {
            try
            {
                if (!Fx.On("stepoff") || !ListGeo.Usable(list) || index < 0 || index >= list.Items.Count) return false;
                Rectangle clip = ListGeo.Clip(list); Point o = list.PointToScreen(Point.Empty); double k = MultiMon.ScaleAt(o);
                Rectangle bd = list.Items[index].Bounds;
                var row = new Rectangle(o.X + bd.X, o.Y + bd.Y, bd.Width, bd.Height);
                Rectangle area = Rectangle.Intersect(row, clip);
                if (area.Width < 2 || area.Height < 2) return false;
                string[] cells = ListGeo.Cells(list.Items[index]);
                if (cells.Length > 2 && cells[2] != null && cells[2].StartsWith("(끔) ")) cells[2] = cells[2].Substring(4);   // 켜 있던 모습으로
                ListView l = list; Color back = list.BackColor, fore = list.ForeColor;
                Func<float, Rectangle[]> areas = delegate(float t) { return new[] { area }; };
                Func<bool> gone = delegate { return !ListGeo.Usable(l); };
                return Fx8Run.Start("stepoff", Ms, 0, areas, delegate(Graphics g, float t, float fade) { Draw(g, l, row, cells, back, fore, k, t); }, gone, true) != null;
            }
            catch (Exception e) { Store.Log("단계 끄기 " + e.Message); return false; }
        }
        // 처음엔 켜 있던 모습 그대로(옅어지며 진짜 줄이 비침) · 가운데 줄이 왼쪽부터 그어져요
        internal static void Draw(Graphics g, ListView list, Rectangle row, string[] cells, Color back, Color fore, double k, float t)
        {
            float e = Fx.Ease(Fx8.Clamp(t)), a = 1f - e;
            using (var bg = new SolidBrush(Fx8.A(back, a))) g.FillRectangle(bg, row);
            ListGeo.DrawCells(g, list, cells, row.X, row.Y, row.Height, Fx8.A(fore, a), k);
            float y = row.Y + row.Height / 2f;
            using (var pen = new Pen(Fx8.A(Fx.Ink, 0.5f + 0.5f * e), (float)(2 * k)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(pen, row.X + 4, y, row.X + 4 + (row.Width - 8) * e, y);
        }
    }

    // M9-8 반복 묶음 괄호: 고른 줄들에 [횟수 적용]을 하면 줄들 왼쪽에 묶음 괄호가 그어지고 '× N'이 붙어요(0.36초 · 1.3초쯤 남아요).
    internal static class BraceFx
    {
        internal const int Ms = 360, Hold = 1300;
        // 이어진 줄 묶음 → {처음, 마지막}
        internal static List<int[]> Groups(int[] rows)
        {
            var sorted = rows.Distinct().OrderBy(i => i).ToList(); var result = new List<int[]>();
            foreach (int i in sorted)
            {
                if (result.Count > 0 && result[result.Count - 1][1] == i - 1) result[result.Count - 1][1] = i;
                else result.Add(new[] { i, i });
            }
            return result;
        }
        internal static bool Play(ListView list, int[] rows, int times)
        {
            try
            {
                if (!Fx.On("brace") || !ListGeo.Usable(list) || rows == null || rows.Length == 0 || times < 2) return false;
                Rectangle clip = ListGeo.Clip(list); Point o = list.PointToScreen(Point.Empty); double k = MultiMon.ScaleAt(o);
                var boxes = new List<Rectangle>();
                foreach (int[] grp in Groups(rows.Where(i => i >= 0 && i < list.Items.Count).ToArray()).Take(8))
                {
                    Rectangle a = list.Items[grp[0]].Bounds, b = list.Items[grp[1]].Bounds;
                    Rectangle r = Rectangle.Intersect(new Rectangle(o.X, o.Y + a.Y, (int)(78 * k), b.Bottom - a.Y), clip);
                    if (r.Width > 4 && r.Height > 4) boxes.Add(r);
                }
                if (boxes.Count == 0) return false;
                ListView l = list; Rectangle[] arr = boxes.ToArray();
                Func<float, Rectangle[]> areas = delegate(float t) { return arr; };
                Func<bool> gone = delegate { return !ListGeo.Usable(l); };
                return Fx8Run.Start("brace", Ms, Hold, areas, delegate(Graphics g, float t, float fade)
                { foreach (Rectangle r in arr) Draw(g, r, times, t, fade, k); }, gone, true) != null;
            }
            catch (Exception e) { Store.Log("묶음 괄호 " + e.Message); return false; }
        }
        // 가운데에서 위아래로 괄호가 그어지고(0~1) '× N' 이름표가 붙어요
        internal static void Draw(Graphics g, Rectangle r, int times, float t, float fade, double k)
        {
            float e = Fx.Ease(Fx8.Clamp(t)), x = r.X + (float)(5 * k), top = r.Y + (float)(2 * k), bot = r.Bottom - (float)(2 * k), mid = (top + bot) / 2f;
            float y0 = mid - (mid - top) * e, y1 = mid + (bot - mid) * e, tick = (float)(9 * k);
            using (var halo = new Pen(Fx8.A(Color.White, 0.9f * fade), (float)(5.5 * k)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var pen = new Pen(Fx8.A(Fx.Ink, fade), (float)(2.5 * k)) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(halo, x, y0, x, y1); g.DrawLine(pen, x, y0, x, y1);
                if (e > 0.85f)
                {
                    g.DrawLine(halo, x, top, x + tick, top); g.DrawLine(pen, x, top, x + tick, top);
                    g.DrawLine(halo, x, bot, x + tick, bot); g.DrawLine(pen, x, bot, x + tick, bot);
                }
            }
            if (e > 0.45f && fade > 0.4f)
                using (var font = Theme.Bold(9.5f))
                    Fx.Label(g, "× " + times, font, new RectangleF(x + (float)(12 * k), mid - (float)(11 * k), (float)(46 * k), (float)(22 * k)));
        }
    }
}
