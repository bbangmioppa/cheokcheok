// 12/7 ③ 이미지 인식 클릭: 사용자가 캡처해 둔 작은 그림을 화면에서 찾아 그 자리를 클릭해요.
// 외부 라이브러리 없이 .NET 안만 써요. 회색조 + 줄여서 먼저 훑고(거칠게), 후보 몇 곳만 정확히 따져요(정규화 상관).
// CPU 를 오래 잡지 않게: 줄여 찾기 · 일찍 포기하기 · 찾는 범위 제한 · 훑는 사이 쉬기 · 낮은 우선순위.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class ImageFind
    {
        internal const string Folder = "매크로그림";
        internal const int MinSide = 8, MaxSide = 400;
        internal static bool DryRun;                                  // 시험용: 찾기만 하고 누르지 않음
        internal static Func<Rectangle, Bitmap> Grab = GrabScreen;     // 시험에서는 가짜 화면으로 바꿔요
        internal static Func<Rectangle> FrontWindow = FrontWindowRect;

        internal static string Dir { get { return Path.Combine(Store.Dir, Folder); } }

        // ───── 등록한 그림 ─────
        internal static List<string> Names()
        {
            var list = new List<string>();
            try
            {
                if (Directory.Exists(Dir))
                    foreach (string f in Directory.GetFiles(Dir, "*.png").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                        list.Add(Path.GetFileNameWithoutExtension(f));
            }
            catch { }
            return list;
        }

        internal static string SafeName(string name)
        {
            var sb = new StringBuilder();
            foreach (char c in (name ?? "").Trim())
                if (!Path.GetInvalidFileNameChars().Contains(c) && c != '.' && c != '\t') sb.Append(c);
            string s = sb.ToString().Trim();
            return s.Length > 40 ? s.Substring(0, 40) : s;
        }

        internal static string PathOf(string name)
        {
            string safe = SafeName(name);
            return safe.Length == 0 ? null : Path.Combine(Dir, safe + ".png");
        }

        internal static bool Exists(string name) { string p = PathOf(name); return p != null && File.Exists(p); }

        internal static Bitmap LoadBitmap(string name)
        {
            string p = PathOf(name);
            if (p == null || !File.Exists(p)) return null;
            try
            {
                using (var fs = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var tmp = new Bitmap(fs)) return new Bitmap(tmp);   // 파일 잠금을 바로 풀려고 복사
            }
            catch { return null; }
        }

        // 그림을 저장해요. 안 되면 null + 까닭
        internal static string Save(Bitmap shot, string name, out string why)
        {
            why = null;
            if (shot == null) { why = "그림이 없어요."; return null; }
            if (shot.Width < MinSide || shot.Height < MinSide) { why = "그림이 너무 작아요(가로·세로 " + MinSide + "픽셀 이상으로 골라 주세요)."; return null; }
            if (shot.Width > MaxSide || shot.Height > MaxSide) { why = "그림이 너무 커요(" + MaxSide + "픽셀 이하로 버튼·아이콘만 작게 골라 주세요)."; return null; }
            int w, h; byte[] g = Gray(shot, out w, out h);
            if (Std(g) < 10) { why = "한 가지 색뿐인 그림이라 찾을 수 없어요. 글자나 모양이 들어 있게 다시 골라 주세요."; return null; }
            string safe = SafeName(name);
            if (safe.Length == 0) safe = "그림_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
            try
            {
                Directory.CreateDirectory(Dir);
                shot.Save(Path.Combine(Dir, safe + ".png"), ImageFormat.Png);
            }
            catch (Exception e) { why = "그림을 저장하지 못했어요: " + e.Message; return null; }
            return safe;
        }

        // ───── 회색조 ─────
        internal static byte[] Gray(Bitmap b, out int w, out int h)
        {
            w = b.Width; h = b.Height;
            byte[] gray = new byte[w * h];
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[w * 4];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, w * 4);
                    int o = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        int j = x * 4;
                        gray[o + x] = (byte)((row[j + 2] * 77 + row[j + 1] * 150 + row[j] * 29) >> 8);
                    }
                }
            }
            finally { b.UnlockBits(d); }
            return gray;
        }

        static double Std(byte[] g)
        {
            if (g.Length == 0) return 0;
            double s = 0, s2 = 0;
            foreach (byte v in g) { s += v; s2 += (double)v * v; }
            double m = s / g.Length;
            return Math.Sqrt(Math.Max(0, s2 / g.Length - m * m));
        }

        static byte[] Reduce(byte[] src, int w, int h, int f, out int rw, out int rh)
        {
            if (f <= 1) { rw = w; rh = h; return src; }
            rw = w / f; rh = h / f;
            byte[] r = new byte[Math.Max(0, rw * rh)];
            int area = f * f;
            for (int y = 0; y < rh; y++)
                for (int x = 0; x < rw; x++)
                {
                    int sum = 0, o = (y * f) * w + x * f;
                    for (int dy = 0; dy < f; dy++) { int p = o + dy * w; for (int dx = 0; dx < f; dx++) sum += src[p + dx]; }
                    r[y * rw + x] = (byte)(sum / area);
                }
            return r;
        }

        // ───── 찾기 ─────
        internal sealed class Hit { internal Point TopLeft; internal double Score; internal int W, H; }

        // 샘플 점: (x,y,값) — 무늬가 뚜렷한 점부터 앞에 둬서 틀린 자리는 빨리 포기하게 해요
        sealed class Samples { internal int[] Off; internal int[] X, Y; internal byte[] V; internal double Mean, Norm; internal int Count; }

        static Samples MakeSamples(byte[] t, int tw, int th, int max)
        {
            int total = tw * th;
            int stride = 1;
            while ((tw / stride) * (th / stride) > max) stride++;
            var pts = new List<int[]>();
            for (int y = 0; y < th; y += stride) for (int x = 0; x < tw; x += stride) pts.Add(new[] { x, y, t[y * tw + x] });
            double mean = 0; foreach (int[] p in pts) mean += p[2]; mean /= pts.Count;
            pts.Sort(delegate(int[] a, int[] b) { return Math.Abs(b[2] - mean).CompareTo(Math.Abs(a[2] - mean)); });
            var s = new Samples { Count = pts.Count, X = new int[pts.Count], Y = new int[pts.Count], V = new byte[pts.Count], Mean = mean };
            double norm = 0;
            for (int i = 0; i < pts.Count; i++) { s.X[i] = pts[i][0]; s.Y[i] = pts[i][1]; s.V[i] = (byte)pts[i][2]; norm += (pts[i][2] - mean) * (pts[i][2] - mean); }
            s.Norm = Math.Sqrt(norm);
            return s;
        }

        // 정규화 상관 점수(−1~1). 밝기가 통째로 달라져도 모양이 같으면 높아요.
        static double Ncc(byte[] img, int iw, int x0, int y0, Samples s)
        {
            double si = 0, sii = 0, sit = 0;
            int n = s.Count;
            for (int k = 0; k < n; k++)
            {
                int v = img[(y0 + s.Y[k]) * iw + x0 + s.X[k]];
                si += v; sii += (double)v * v; sit += (double)v * s.V[k];
            }
            double mi = si / n;
            double varI = sii - n * mi * mi;
            if (varI < 1e-6 || s.Norm < 1e-6) return 0;
            double cov = sit - n * mi * s.Mean;
            return cov / (Math.Sqrt(varI) * s.Norm);
        }

        // 화면(gray)에서 그림(t)을 찾아요. 정확도(0.7~0.99) 이상인 가장 좋은 자리 하나, 없으면 null.
        internal static Hit Locate(byte[] img, int iw, int ih, byte[] t, int tw, int th, double accuracy, Func<bool> cancelled)
        {
            if (tw > iw || th > ih || tw < 4 || th < 4) return null;
            accuracy = Math.Max(0.5, Math.Min(0.995, accuracy));
            int side = Math.Min(tw, th);
            int f = side >= 40 ? 4 : side >= 20 ? 2 : 1;
            int rw, rh, rtw, rth;
            byte[] ri = Reduce(img, iw, ih, f, out rw, out rh);
            byte[] rt = Reduce(t, tw, th, f, out rtw, out rth);
            if (rtw > rw || rth > rh) return null;
            Samples coarse = MakeSamples(rt, rtw, rth, 260);
            double tol = ((1 - accuracy) * 255 * 1.2 + 8) * (f > 1 ? 1.5 : 1.0);   // 거친 훑기에서 봐줄 평균 차이
            double limit = tol * coarse.Count;
            var cands = new List<KeyValuePair<double, long>>();
            int maxX = rw - rtw, maxY = rh - rth;
            for (int y = 0; y <= maxY; y++)
            {
                if ((y & 15) == 0 && cancelled != null && cancelled()) return null;
                for (int x = 0; x <= maxX; x++)
                {
                    double sum = 0; int k = 0;
                    for (; k < coarse.Count; k++)
                    {
                        int d = ri[(y + coarse.Y[k]) * rw + x + coarse.X[k]] - coarse.V[k];
                        sum += d < 0 ? -d : d;
                        if (sum > limit) break;
                    }
                    if (k == coarse.Count) { cands.Add(new KeyValuePair<double, long>(sum, ((long)y << 32) | (uint)x)); if (cands.Count > 4000) Trim(cands, 200); }
                }
            }
            if (cands.Count == 0) return null;
            Trim(cands, 40);

            Samples fine = MakeSamples(t, tw, th, 1500);
            Hit best = null;
            var done = new HashSet<long>();
            foreach (var c in cands)
            {
                if (cancelled != null && cancelled()) return null;
                int cx = (int)(c.Value & 0xFFFFFFFF), cy = (int)(c.Value >> 32);
                int bx = cx * f, by = cy * f;
                for (int dy = -f; dy <= f; dy++)
                    for (int dx = -f; dx <= f; dx++)
                    {
                        int x = bx + dx, y = by + dy;
                        if (x < 0 || y < 0 || x + tw > iw || y + th > ih) continue;
                        long key = ((long)y << 32) | (uint)x;
                        if (!done.Add(key)) continue;
                        double score = Ncc(img, iw, x, y, fine);
                        if (best == null || score > best.Score) best = new Hit { TopLeft = new Point(x, y), Score = score, W = tw, H = th };
                    }
            }
            return best != null && best.Score >= accuracy ? best : null;
        }

        static void Trim(List<KeyValuePair<double, long>> list, int keep)
        {
            list.Sort(delegate(KeyValuePair<double, long> a, KeyValuePair<double, long> b) { return a.Key.CompareTo(b.Key); });
            if (list.Count > keep) list.RemoveRange(keep, list.Count - keep);
        }

        // ───── 화면 가져오기 · 찾는 범위 ─────
        static Bitmap GrabScreen(Rectangle r)
        {
            var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            try { using (Graphics g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size); }
            catch { bmp.Dispose(); throw; }
            return bmp;
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

        static Rectangle FrontWindowRect()
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero) return Rectangle.Empty;
            IntPtr top = GetAncestor(fg, 2); if (top == IntPtr.Zero) top = fg;
            RECT r;
            if (IsIconic(top) || !GetWindowRect(top, out r)) return Rectangle.Empty;
            return new Rectangle(r.L, r.T, r.R - r.L, r.B - r.T);
        }

        // 범위 글: "front" = 맨 앞 창 · "screen" = 화면 전체 · "r:x,y,w,h" = 내가 고른 영역
        internal static Rectangle ResolveArea(string area, out string why)
        {
            why = null;
            Rectangle virt = SystemInformation.VirtualScreen;
            Rectangle r;
            if (string.IsNullOrEmpty(area) || area == "front")
            {
                r = FrontWindow();
                if (r.IsEmpty) { why = "맨 앞에 찾을 창이 없어요"; return Rectangle.Empty; }
            }
            else if (area == "screen") r = virt;
            else if (area.StartsWith("r:") && TryRect(area.Substring(2), out r)) { }
            else { why = "찾는 범위를 읽을 수 없어요"; return Rectangle.Empty; }
            r.Intersect(virt);
            if (r.Width < 4 || r.Height < 4) { why = "찾는 범위가 화면 밖이에요"; return Rectangle.Empty; }
            return r;
        }

        internal static bool TryRect(string s, out Rectangle r)
        {
            r = Rectangle.Empty;
            string[] p = (s ?? "").Split(',');
            int x, y, w, h;
            if (p.Length != 4 || !int.TryParse(p[0], out x) || !int.TryParse(p[1], out y) || !int.TryParse(p[2], out w) || !int.TryParse(p[3], out h) || w < 4 || h < 4 || w > 20000 || h > 20000) return false;
            r = new Rectangle(x, y, w, h);
            return true;
        }
        internal static string RectText(Rectangle r) { return "r:" + r.X + "," + r.Y + "," + r.Width + "," + r.Height; }

        internal static string AreaLabel(string area)
        {
            if (string.IsNullOrEmpty(area) || area == "front") return "맨 앞 창";
            if (area == "screen") return "화면 전체";
            Rectangle r; if (area.StartsWith("r:") && TryRect(area.Substring(2), out r)) return "고른 영역 " + r.Width + "×" + r.Height;
            return "맨 앞 창";
        }

        // ───── 안전: 돈·로그인·삭제·보안 창에서는 안 눌러요(조건 자동 누르기와 같은 규칙) ─────
        static string TitleOf(IntPtr h) { var sb = new StringBuilder(256); GetWindowText(h, sb, 256); return sb.ToString(); }
        static string ProcOf(IntPtr h)
        {
            uint pid; GetWindowThreadProcessId(h, out pid);
            try { using (Process p = Process.GetProcessById((int)pid)) return p.ProcessName; } catch { return ""; }
        }
        internal static Func<Point, string> SafetyCheck = DefaultSafety;
        static string DefaultSafety(Point at)
        {
            IntPtr w = WindowFromPoint(new POINT { X = at.X, Y = at.Y });
            if (w == IntPtr.Zero) return null;
            IntPtr top = GetAncestor(w, 2); if (top == IntPtr.Zero) top = w;
            string bad = AutoPressSafety.Danger(TitleOf(top));
            if (bad != null) return "⛔ 창 제목에 ‘" + bad + "’이(가) 있어 안 눌렀어요";
            if (AutoPressSafety.BlockedProcess(ProcOf(top))) return "⛔ 보안·설치 관련 프로그램이라 안 눌렀어요";
            return null;
        }

        // ───── 매크로 한 단계 실행 ─────
        // 돌려주는 글이 '✅'로 시작하면 눌렀거나(시험이면 찾기만) 성공. miss = 끝내 못 찾음(또는 그림 파일 없음).
        internal static string Run(MacroStep step, Func<bool> cancelled, Func<bool> canClick, Action<Point> click, out bool miss)
        {
            miss = false;
            string name = step.Word ?? "";
            Bitmap tb = LoadBitmap(name);
            if (tb == null) { miss = true; return "⚠ 그림 ‘" + name + "’ 파일을 찾을 수 없어요"; }
            int tw, th; byte[] tg;
            try { tg = Gray(tb, out tw, out th); } finally { tb.Dispose(); }
            double acc = Math.Max(70, Math.Min(99, step.Acc)) / 100.0;
            long limit = Math.Max(0, Math.Min(600, step.Data)) * 1000L;   // 배율(빠르기)은 일부러 안 곱해요
            var sw = Stopwatch.StartNew();
            ThreadPriority old = Thread.CurrentThread.Priority;
            try
            {
                Thread.CurrentThread.Priority = ThreadPriority.BelowNormal;   // 훑는 동안 다른 프로그램이 먼저 일하게
                string note = null;
                while (true)
                {
                    if (cancelled()) return "⏹ 멈췄어요";
                    long t0 = sw.ElapsedMilliseconds;
                    string why;
                    Rectangle area = ResolveArea(step.Area, out why);
                    if (!area.IsEmpty)
                    {
                        Hit hit = null;
                        using (Bitmap shot = Grab(area))
                        {
                            int iw, ih; byte[] ig = Gray(shot, out iw, out ih);
                            hit = Locate(ig, iw, ih, tg, tw, th, acc, cancelled);
                        }
                        if (cancelled()) return "⏹ 멈췄어요";
                        if (hit != null)
                        {
                            Point at = new Point(area.X + hit.TopLeft.X + hit.W / 2, area.Y + hit.TopLeft.Y + hit.H / 2);
                            string bad = SafetyCheck(at);
                            if (bad != null) return bad;
                            if (!canClick()) { SleepCancel(60, cancelled); continue; }   // 🙋 사람이 마우스·키보드를 쓰는 중 → 손 뗄 때까지 기다리다 다시 확인
                            if (DryRun) return "✅ 시험(안 누름) " + at.X + "," + at.Y + " · 닮은 정도 " + (int)Math.Round(hit.Score * 100) + "%";
                            click(at);
                            return "✅ 그림 ‘" + name + "’ 클릭 · 닮은 정도 " + (int)Math.Round(hit.Score * 100) + "%";
                        }
                        note = null;
                    }
                    else note = why;
                    if (sw.ElapsedMilliseconds >= limit) break;
                    long took = sw.ElapsedMilliseconds - t0;
                    SleepCancel((int)Math.Max(250, Math.Min(1500, took * 2)), cancelled);   // 느린 훑기는 더 쉬어서 CPU 를 오래 안 잡아요
                }
                miss = true;
                return limit == 0 ? "⏱ 그림 ‘" + name + "’이(가) 지금 안 보여서 건너뛰었어요" + (note != null ? " (" + note + ")" : "")
                    : "⏱ " + (limit / 1000) + "초 안에 그림 ‘" + name + "’을(를) 못 찾았어요" + (note != null ? " (" + note + ")" : "");
            }
            finally { Thread.CurrentThread.Priority = old; }
        }

        static void SleepCancel(int ms, Func<bool> cancelled)
        {
            var w = Stopwatch.StartNew();
            while (!cancelled() && w.ElapsedMilliseconds < ms) Thread.Sleep(Math.Max(1, (int)Math.Min(15, ms - w.ElapsedMilliseconds)));
        }

        // 편집 창의 '지금 찾아보기' — 한 번만 훑고 결과 글(찾았으면 그 자리를 빨간 테두리로 보여 줘요 · 누르지는 않아요)
        internal static string TryOnce(string name, int accuracyPercent, string area, out Rectangle spot)
        {
            spot = Rectangle.Empty;
            Bitmap tb = LoadBitmap(name);
            if (tb == null) return "그림 파일이 없어요. 먼저 '화면에서 새로 찍기'로 등록해 주세요.";
            int tw, th; byte[] tg;
            try { tg = Gray(tb, out tw, out th); } finally { tb.Dispose(); }
            string why; Rectangle a = ResolveArea(area, out why);
            if (a.IsEmpty) return "찾아볼 수 없어요: " + why;
            var sw = Stopwatch.StartNew();
            Hit hit;
            using (Bitmap shot = Grab(a))
            {
                int iw, ih; byte[] ig = Gray(shot, out iw, out ih);
                hit = Locate(ig, iw, ih, tg, tw, th, accuracyPercent / 100.0, null);
            }
            long ms = sw.ElapsedMilliseconds;
            if (hit == null) return "못 찾았어요 (찾는 데 " + ms + "ms). 정확도를 낮추거나 찾는 범위를 넓혀 보세요.";
            spot = new Rectangle(a.X + hit.TopLeft.X, a.Y + hit.TopLeft.Y, hit.W, hit.H);
            return "찾았어요! 닮은 정도 " + (int)Math.Round(hit.Score * 100) + "% · 찾는 데 " + ms + "ms · 빨간 테두리가 그 자리예요(눌러 보지는 않았어요).";
        }
    }

    // 화면을 얼려 놓고 끌어서 네모를 고르는 창(그림 등록·찾을 영역 고르기). Esc 로 취소.
    internal sealed class RegionPickForm : Form
    {
        readonly Bitmap frozen;
        readonly Rectangle virt;
        Point down, now; bool dragging;
        internal Rectangle Picked = Rectangle.Empty;   // 화면 좌표

        RegionPickForm(string hint)
        {
            virt = SystemInformation.VirtualScreen;
            frozen = ImageFindGrab(virt);
            FormBorderStyle = FormBorderStyle.None; StartPosition = FormStartPosition.Manual; ShowInTaskbar = false; TopMost = true;
            Bounds = virt; Cursor = Cursors.Cross; DoubleBuffered = true; KeyPreview = true;
            Text = hint;
            Tag = hint;
        }

        static Bitmap ImageFindGrab(Rectangle r)
        {
            var bmp = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(bmp)) g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            return bmp;
        }

        // 고른 영역(없으면 Empty)과 잘라낸 그림을 돌려줘요
        internal static Rectangle Pick(IWin32Window owner, string hint, out Bitmap crop)
        {
            crop = null;
            using (var f = new RegionPickForm(hint))
            {
                f.ShowDialog(owner);
                if (f.Picked.IsEmpty) return Rectangle.Empty;
                Rectangle local = new Rectangle(f.Picked.X - f.virt.X, f.Picked.Y - f.virt.Y, f.Picked.Width, f.Picked.Height);
                crop = f.frozen.Clone(local, PixelFormat.Format32bppArgb);
                return f.Picked;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImage(frozen, 0, 0);
            using (var dim = new SolidBrush(Color.FromArgb(110, 0, 0, 0))) g.FillRectangle(dim, ClientRectangle);
            if (dragging)
            {
                Rectangle r = Norm(down, now);
                g.DrawImage(frozen, r, r, GraphicsUnit.Pixel);
                using (var pen = new Pen(Color.FromArgb(230, 40, 40), 2)) g.DrawRectangle(pen, r);
                string size = r.Width + " × " + r.Height;
                TextRenderer.DrawText(g, size, Font, new Point(r.X + 4, Math.Max(0, r.Y - 22)), Color.White, Color.FromArgb(180, 0, 0, 0));
            }
            string hint = (string)Tag;
            Size sz = TextRenderer.MeasureText(hint, Font);
            Rectangle primary = Screen.PrimaryScreen.Bounds;
            Point hp = new Point(primary.X - virt.X + (primary.Width - sz.Width) / 2, primary.Y - virt.Y + 24);
            TextRenderer.DrawText(g, hint, Font, hp, Color.White, Color.FromArgb(200, 30, 30, 30));
        }

        static Rectangle Norm(Point a, Point b) { return new Rectangle(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y)); }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { dragging = true; down = now = e.Location; Invalidate(); } else if (e.Button == MouseButtons.Right) Close(); }
        protected override void OnMouseMove(MouseEventArgs e) { if (dragging) { now = e.Location; Invalidate(); } }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (!dragging) return;
            dragging = false;
            Rectangle r = Norm(down, e.Location);
            if (r.Width >= 4 && r.Height >= 4) { Picked = new Rectangle(r.X + virt.X, r.Y + virt.Y, r.Width, r.Height); Close(); }
            else Invalidate();
        }
        protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Escape) Close(); base.OnKeyDown(e); }
        protected override void Dispose(bool disposing) { if (disposing && frozen != null) frozen.Dispose(); base.Dispose(disposing); }
    }

    // ⑫ 매크로 속도: 대기시간에 곱하는 배율(느리게·보통·빠르게) · 매크로마다 저장(Macro.Speed)
    internal static class MacroSpeed
    {
        // 저장 글(= 지금까지의 '빠르기' 값 그대로): 클수록 빨라요. "0" = 기다림 없이
        internal static readonly string[] Values = { "0.5", "0.75", "1", "1.5", "2", "4", "0" };
        internal static readonly string[] Labels = {
            "아주 느리게 · 대기시간 2배", "조금 느리게 · 대기시간 1.3배", "보통 · 녹화한 그대로",
            "조금 빠르게 · 대기시간 0.7배", "빠르게 · 대기시간 0.5배", "아주 빠르게 · 대기시간 0.25배", "기다림 없이 · 최소 간격만" };

        internal static int StopOf(string speed)
        {
            double v;
            if (!double.TryParse(speed ?? "1", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) return 2;
            int best = 2; double bestDiff = double.MaxValue;
            for (int i = 0; i < Values.Length; i++)
            {
                double s = double.Parse(Values[i], System.Globalization.CultureInfo.InvariantCulture);
                double diff = (v <= 0) == (s <= 0) ? Math.Abs(Math.Log((v <= 0 ? 1 : v) / (s <= 0 ? 1 : s))) : double.MaxValue;
                if (diff < bestDiff) { bestDiff = diff; best = i; }
            }
            return best;
        }

        // 설정 '매크로속도하한'(ms · 기본 30): 빠르게 할 때 이보다 짧게 줄이지 않아요(대상 창이 못 따라오는 것 막기)
        internal static int Floor { get { return MacroEngine.ReadPause("매크로속도하한", 30); } }

        // 한 동작 앞 대기(ms). 배율은 '대기시간'에만 · 이미지·글자 찾기의 기다리는 한도(초)는 안 곱해요
        internal static int Scale(int recordedWait, bool isWaitStep, double speed, int floor)
        {
            if (recordedWait <= 0) return 0;
            if (speed <= 0) return isWaitStep ? recordedWait : 15;                   // 기다림 없이(기존 동작)
            if (speed >= 1)
            {
                if (isWaitStep) return recordedWait;                                // '기다리기' 동작은 빠르게 해도 안 줄여요(프로그램이 뜨길 기다리는 일이 많아서)
                int scaled = (int)(recordedWait / speed);
                return Math.Max(scaled, Math.Min(recordedWait, floor));             // 하한
            }
            return (int)Math.Min(int.MaxValue / 2, recordedWait / speed);           // 느리게: '기다리기'도 같이 늘려요
        }
    }
}
