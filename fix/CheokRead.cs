// 글자 뽑기 다듬기 (v1.42.9용 추가 모듈 · 2026-12-22)
// Windows 글자 읽기가 작은 한글을 헷갈려서(처음 → 치음), 읽은 글을 같은 글꼴·크기로 다시 그려 그림과 견줘요.
// 그림과 맞지 않는 글자만, 닿소리·홀소리 하나가 다른 글자 가운데 훨씬 잘 맞는 것이 있을 때 바꿔요.
// 맞는 글꼴을 못 찾거나 줄 수가 다르면 읽은 글을 그대로 둬요. C# 5.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CheokFix
{
    public static class ReadFix
    {
        // ───── 척척에 붙이기: '글자 뽑기'로 고른 그림을 받아서 척척과 같은 차례로 읽고, 다듬어서 돌려줘요 ─────
        internal const string Key = "글씨뽑기다듬기"; static Form main;
        public static bool Install(Form form)
        {
            main = form; try { R.Method(R.T("OcrTools"), "Deliver", new object[] { "", true, null, null }); R.Get(R.T("OcrTools"), "busy"); R.Get(R.T("CaptureForm"), "PickOnce"); Application.AddMessageFilter(new Catch()); return true; }
            catch (Exception e) { R.Log("글자 다듬기를 붙이지 못했어요 " + e); return false; }
        }
        sealed class Catch : IMessageFilter
        {
            public bool PreFilterMessage(ref Message m) { if (m.Msg == 0x202 || m.Msg == 0x100 && (int)m.WParam == 13) try { Arm(Control.FromHandle(m.HWnd)); } catch (Exception e) { R.Log("글자 다듬기 " + e.Message); } return false; }
        }
        internal static bool Arm(Control c)
        {
            if (c == null || c.GetType().Name != "CaptureForm" || !R.Flag(Key, true) || R.Get(c, "mode").ToString() != "Ocr" || (bool)R.Get(c, "pickMine") || R.Get(R.T("CaptureForm"), "PickOnce") != null) return false;
            var r = (Rectangle)R.Get(c, "selRect"); if (r.Width < 4 || r.Height < 4) return false;
            Action<Bitmap> mine = delegate(Bitmap b) { var s = (Rectangle)R.Get(c, "selRect"); var v = (Rectangle)R.Get(c, "vs"); s.Intersect(new Rectangle(0, 0, v.Width, v.Height)); Read(b, new Rectangle(s.X + v.X, s.Y + v.Y, b.Width, b.Height)); };
            R.Set(R.T("CaptureForm"), "PickOnce", mine); R.Set(c, "pickMine", true);
            main.BeginInvoke((Action)delegate { if (ReferenceEquals(R.Get(R.T("CaptureForm"), "PickOnce"), mine)) { R.Set(R.T("CaptureForm"), "PickOnce", null); if (!c.IsDisposed) R.Set(c, "pickMine", false); } });   // 아직 고르는 중이면 되돌려 둬요
            return true;
        }
        internal static void Read(Bitmap part, Rectangle area)
        {
            Type tools = R.T("OcrTools"); bool note = R.Flag("글씨뽑기방식안내", true); if ((bool)R.Get(tools, "busy")) { R.Call(tools, "ReadToClipboard", part, area, note); return; }   // '아직 안 끝났어요' 안내는 척척이 해요
            int w = part.Width, h = part.Height; R.Set(tools, "busy", true);
            try { if (note) R.Say("글자 뽑는 중…\n" + R.Call(tools, "PreviewLine", w, h)); R.Call(R.T("CornerFx"), "Show", area); R.Call(R.T("OcrLaserFx"), "Start", area); } catch (Exception e) { R.Log("글자 뽑기 그림 " + e.Message); }
            var th = new System.Threading.Thread((System.Threading.ThreadStart)delegate
            {
                string text = null, error = null; bool korean = false, direct = false;
                try
                {
                    using (part)
                    {
                        var a = new object[] { area, null, 0 }; if (TestArea == null && (bool)OutCall("OcrHybridUia", "TryExtract", a)) { text = (string)a[1]; korean = direct = true; }
                        else { var b = new object[] { part, false }; text = (string)OutCall("OcrEnsemble", "RecognizeBest", b); korean = (bool)b[1]; if (korean) text = Refine(part, text); }
                    }
                }
                catch (Exception e) { error = (e.InnerException ?? e).Message; }
                main.BeginInvoke((Action)delegate
                {
                    R.Set(tools, "busy", false); try { R.Call(R.T("OcrLaserFx"), "Finish"); } catch { }
                    if (TestArea != null) { TestArea(area, text, error); return; }
                    R.Call(tools, "Deliver", text, korean, error, !note ? null : direct ? R.Call(tools, "ResultLineUia", w, h) : R.Call(tools, "ResultLine", w, h, korean));
                });
            });
            th.IsBackground = true; th.SetApartmentState(System.Threading.ApartmentState.MTA); th.Start();
        }
        static object OutCall(string type, string name, object[] a) { return R.T(type).GetMethod(name, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public).Invoke(null, a); }
        internal static Action<Rectangle, string, string> TestArea;

        // ───── 견주기 ─────
        static readonly string[] Fonts = { "맑은 고딕", "굴림", "돋움", "바탕", "함초롬바탕", "함초롬돋움", "나눔고딕" };
        internal static double Bad = .04, Better = .5, Good = .10, Fit = .12;   // 이만큼 어긋나면 의심 · 이만큼 줄어야 바꿈 · 바꾼 뒤 어긋남 · 글꼴이 맞다고 볼 값
        internal static int MaxMs = 3000; internal static string LastNote = "";
        const TextFormatFlags Gdi = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;

        sealed class Glyph { internal int W, Adv, L, R; internal float[] A; }   // 왼쪽 여백 2칸을 두고 그린 글자
        sealed class Face : IDisposable
        {
            internal string Name; internal float Px; internal bool Bold; internal int Mode;   // 0 화면 글자(색 번짐) 1 화면 글자(회색) 2 그림 글자(회색) 3 그림 글자(부드럽게)
            internal int H, Dy; readonly Font f; readonly Color ink, back; readonly float span, zero; Bitmap b; Graphics g; readonly Dictionary<char, Glyph> made = new Dictionary<char, Glyph>();
            internal Face(string name, float px, bool bold, int mode, Color ink, Color back)
            {
                Name = name; Px = px; Bold = bold; Mode = mode; f = new Font(name, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel); H = (int)(px * 1.9f) + 4; this.ink = ink; this.back = back; zero = Lum(back.R, back.G, back.B); span = Lum(ink.R, ink.G, ink.B) - zero;
            }
            [ThreadStatic] static Graphics small0; static Graphics small { get { return small0 ?? (small0 = Graphics.FromImage(new Bitmap(1, 1))); } }
            internal bool Real { get { return f.Name == Name; } }
            public void Dispose() { f.Dispose(); if (g != null) g.Dispose(); if (b != null) b.Dispose(); }
            internal float[] Draw(string s, int w)
            {
                if (b == null || b.Width < w) { if (g != null) g.Dispose(); if (b != null) b.Dispose(); b = new Bitmap(Math.Max(w, 64), H, PixelFormat.Format32bppRgb); g = Graphics.FromImage(b); g.TextRenderingHint = Mode == 0 ? TextRenderingHint.ClearTypeGridFit : Mode == 3 ? TextRenderingHint.AntiAlias : TextRenderingHint.AntiAliasGridFit; }
                g.Clear(back);
                if (Mode < 2) TextRenderer.DrawText(g, s, f, new Point(2, 2), ink, Gdi); else using (var br = new SolidBrush(ink)) g.DrawString(s, f, br, 2, 2, StringFormat.GenericTypographic);
                g.Flush(); return Ink(b, new Rectangle(0, 0, w, H), zero, span);
            }
            internal float Wide(string s)
            {
                if (Mode < 2) { { return TextRenderer.MeasureText(small, s, f, new Size(9999, 99), Gdi).Width; } }
                using (var sf = new StringFormat(StringFormat.GenericTypographic)) { sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces; return small.MeasureString(s, f, 9999, sf).Width; }
            }
            internal readonly Dictionary<char, float> Advs = new Dictionary<char, float>();
            internal float Adv(char c) { float v; char k = Hangul(c) ? '가' : c; if (!Advs.TryGetValue(k, out v)) Advs[k] = v = Wide(k.ToString()); return v; }   // 한글은 폭이 같아요
            internal Glyph Of(char c)
            {
                Glyph q; if (made.TryGetValue(c, out q)) return q; int adv = (int)Math.Ceiling(Adv(c)), w = adv + 5; q = new Glyph { W = w, Adv = adv, A = Draw(c.ToString(), w), L = w, R = -1 };
                for (int y = 0; y < H; y++) for (int x = 0; x < w; x++) if (q.A[y * w + x] > .3f) { if (x < q.L) q.L = x; if (x > q.R) q.R = x; }
                return made[c] = q;
            }
        }
        static float Lum(int r, int g, int b) { return (r * 77 + g * 150 + b * 29) / 256f; }
        static bool Hangul(char c) { return c >= 0xAC00 && c <= 0xD7A3; }
        static float[] Ink(Bitmap b, Rectangle r, float zero, float span)
        {
            BitmapData d = b.LockBits(r, ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); var o = new float[r.Width * r.Height]; var row = new byte[r.Width * 4];
            for (int y = 0; y < r.Height; y++) { Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), row, 0, row.Length); for (int x = 0; x < r.Width; x++) o[y * r.Width + x] = (Lum(row[x * 4 + 2], row[x * 4 + 1], row[x * 4]) - zero) / span; }
            b.UnlockBits(d); return o;
        }

        sealed class Line { internal int Y0, Y1, X0, X1; internal float[] A; internal int W, H; internal Color Ink, Back; }
        sealed class Spot { internal int At, X; internal double E; }

        static int Usual(int[] px, float[] lum, int w, int a, int z, float top)   // 색 번짐 때문에 튀는 점은 빼고, 진한 점 가운데 가장 많은 색
        {
            var n = new Dictionary<int, int>(); for (int i = a * w; i < (z + 1) * w; i++) if (Math.Abs(lum[i]) > top * .8f) { int c; n.TryGetValue(px[i], out c); n[px[i]] = c + 1; }
            return n.OrderByDescending(k => k.Value).First().Key;
        }
        // 그림을 줄로 나눠요. 바탕색은 가장 많은 색, 글자색은 바탕과 가장 다른 색이에요.
        static List<Line> Lines(Bitmap b)
        {
            int w = b.Width, h = b.Height; var px = new int[w * h]; BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
            for (int y = 0; y < h; y++) Marshal.Copy(IntPtr.Add(d.Scan0, y * d.Stride), px, y * w, w); b.UnlockBits(d);
            var count = new Dictionary<int, int>(); foreach (int p in px) { int k = p & 0xFFFFFF, n; count.TryGetValue(k, out n); count[k] = n + 1; }
            int back = count.OrderByDescending(k => k.Value).First().Key; float zero = Lum(back >> 16 & 255, back >> 8 & 255, back & 255); var lum = new float[w * h]; float most = 0;
            for (int i = 0; i < px.Length; i++) { lum[i] = Lum(px[i] >> 16 & 255, px[i] >> 8 & 255, px[i] & 255) - zero; most = Math.Max(most, Math.Abs(lum[i])); }
            var list = new List<Line>(); if (most < 40) return list; int from = -1, gap = 0;
            Action<int, int> put = delegate(int a, int z)
            {
                int l = w, r = -1; float top = 0; int at = 0; for (int y = a; y <= z; y++) for (int x = 0; x < w; x++) { float v = Math.Abs(lum[y * w + x]); if (v > most * .3f) { if (x < l) l = x; if (x > r) r = x; } if (v > top) { top = v; at = y * w + x; } }
                if (r < 0 || z - a < 4) return; list.Add(new Line { Y0 = a, Y1 = z, X0 = l, X1 = r, W = w, H = h, Ink = Color.FromArgb(Usual(px, lum, w, a, z, top) | unchecked((int)0xFF000000)), Back = Color.FromArgb(back | unchecked((int)0xFF000000)) });
            };
            for (int y = 0; y < h; y++)
            {
                bool ink = false; for (int x = 0; x < w && !ink; x++) ink = Math.Abs(lum[y * w + x]) > most * .3f;
                if (ink) { if (from < 0) from = y; gap = 0; } else if (from >= 0 && ++gap > 1) { put(from, y - gap); from = -1; gap = 0; }
            }
            if (from >= 0) put(from, h - 1 - gap);
            if (list.Count > 1) { var main = list.GroupBy(q => q.Ink).OrderByDescending(k => k.Count()).First().Key; float m = Lum(main.R, main.G, main.B); foreach (Line q in list) if (Math.Abs(Lum(q.Ink.R, q.Ink.G, q.Ink.B) - m) < most * .25f) q.Ink = main; }   // 거의 같은 색이면 한 가지로
            foreach (Line q in list) { float z = Lum(q.Back.R, q.Back.G, q.Back.B), s = Lum(q.Ink.R, q.Ink.G, q.Ink.B) - z; q.A = lum.Select(v => v / s).ToArray(); }
            return list;
        }

        // 그림 (x, 줄)에 놓인 모습과 그린 글자가 얼마나 다른지: 0 = 똑같음, 1 = 겹치지 않음
        static double Miss(Line q, Face f, Glyph g, int x)
        {
            double d = 0, s = 0; int a = 2, z = 2 + g.Adv, y0 = Math.Max(0, q.Y0 - 1), y1 = Math.Min(q.H - 1, q.Y1 + 1);
            for (int y = y0; y <= y1; y++)
            {
                int gy = y - q.Y0 + f.Dy; bool on = gy >= 0 && gy < f.H;
                for (int c = a; c < z; c++) { int ix = x + c - 2; float i = ix >= 0 && ix < q.W ? q.A[y * q.W + ix] : 0, v = on ? g.A[gy * g.W + c] : 0; d += (i - v) * (i - v); s += i * i + v * v; }
            }
            return s < .5 ? 0 : d / s;
        }

        static List<Spot> Walk(Line q, Face f, string s)
        {
            var spots = new List<Spot>(); int first = 0; while (first < s.Length && s[first] == ' ') first++; if (first == s.Length) return spots;
            double x = q.X0 - (f.Of(s[first]).L - 2); bool start = true; int loose = f.Mode < 2 ? 1 : 2, space = (int)Math.Ceiling(f.Adv(' ')), wide = (int)Math.Ceiling(f.Adv('가'));
            for (int i = first; i < s.Length; i++)
            {
                if (s[i] == ' ') { x += f.Adv(' '); start = true; continue; }
                int reach = start ? space + wide / 2 : loose, best = 0, x0 = (int)Math.Round(x); double low = 9;
                for (int k = 0; k <= reach * 2; k++)   // 가까운 자리부터
                {
                    int dx = (k + 1) / 2 * (k % 2 == 0 ? 1 : -1); double e = 0, at = x0 + dx; int n = 0;
                    for (int j = i; j < s.Length && s[j] != ' ' && n < (start ? 3 : 1); j++, n++) { e += Miss(q, f, f.Of(s[j]), (int)Math.Round(at)); at += f.Adv(s[j]); }
                    e = e / n + Math.Abs(dx) * .002; if (e < low) { low = e; best = dx; }
                }
                int px = x0 + best; double miss = Miss(q, f, f.Of(s[i]), px); if (start || miss < .3) x = best == 0 ? x : px; start = false;
                spots.Add(new Spot { At = i, X = px, E = miss }); x += f.Adv(s[i]);
            }
            return spots;
        }
        static double Middle(List<Spot> v, string s) { var e = v.Where(p => Hangul(s[p.At])).Select(p => p.E).OrderBy(p => p).ToArray(); return e.Length < 3 ? 9 : e[e.Length / 4]; }

        static bool Place(Line q, Face f, string s)   // 줄 높이와 폭이 비슷한지 먼저 봐요
        {
            int w = (int)f.Wide(s) + 6; if (w > 6000 || Math.Abs(q.X1 - q.X0 - w + 6) > Math.Max(12, (q.X1 - q.X0) * .15)) return false; float[] a = f.Draw(s, w); int top = -1, bottom = -1, l = w, r = -1;
            for (int y = 0; y < f.H; y++) for (int x = 0; x < w; x++) if (a[y * w + x] > .3f) { if (top < 0) top = y; bottom = y; if (x < l) l = x; if (x > r) r = x; }
            if (top < 0) return false; f.Dy = top; int width = q.X1 - q.X0, mine = r - l;
            return Math.Abs(bottom - top - (q.Y1 - q.Y0)) <= 2 && Math.Abs(width - mine) <= Math.Max(8, width * .12);
        }
        static Face Search(Line q, string s, IEnumerable<string> names, bool bold, bool gdi)
        {
            Face found = null; double low = gdi ? Fit : .2; int tall = q.Y1 - q.Y0 + 1; List<Spot> spots = null;
            foreach (string name in names) foreach (float px in Sizes(tall, gdi)) foreach (int mode in gdi ? new[] { 0, 1 } : new[] { 2, 3 })
            {
                if (clock.ElapsedMilliseconds > MaxMs) goto done;
                var f = new Face(name, px, bold, mode, q.Ink, q.Back); if (!f.Real || !Place(q, f, s)) { f.Dispose(); continue; }
                double e = Middle(Walk(q, f, s), s); if (e < low) { low = e; if (found != null) found.Dispose(); found = f; if (e < .02) goto done; } else f.Dispose();
            }
            done: return found == null ? null : Settle(q, found, s, ref spots);
        }
        static Face Settle(Line q, Face f, string s, ref List<Spot> spots)   // 위아래로 한 칸 어긋난 것까지 맞춰요(첫 줄이 틀린 글자로 맞춰졌을 수 있어요)
        {
            int home = f.Dy, best = home; double low = 9; foreach (int dy in new[] { 0, -1, 1 }) { f.Dy = home + dy; var v = Walk(q, f, s); double e = Middle(v, s); if (e < low - .001) { low = e; best = f.Dy; spots = v; } if (e < .02) break; }
            f.Dy = best; return f;
        }
        static IEnumerable<float> Sizes(int tall, bool gdi)
        {
            if (gdi) { for (int p = Math.Max(9, (int)(tall * .85)); p <= tall * 1.35 + 1; p++) yield return p; }
            else foreach (float pt in new[] { 8, 8.25f, 8.5f, 9, 9.5f, 10, 10.5f, 11, 12, 13, 14, 16, 18 }) { float p = pt * 96 / 72; if (p >= tall * .85 && p <= tall * 1.35 + 1) yield return p; }
        }

        // 글꼴이 똑같이 들어맞으면 그 글꼴로 줄을 처음부터 읽어요. 한 글자라도 안 맞으면 null.
        static char[] every;
        static char[] Every()
        {
            if (every != null) return every; var v = new List<char>(); for (char c = '!'; c <= '~'; c++) v.Add(c);
            Encoding ks = Encoding.GetEncoding(51949); for (int a = 0xB0; a <= 0xC8; a++) for (int b = 0xA1; b <= 0xFE; b++) { string s = ks.GetString(new[] { (byte)a, (byte)b }); if (s.Length == 1 && Hangul(s[0])) v.Add(s[0]); }
            v.AddRange("·…“”‘’→←↑↓■□●○◆◇▶◀▲▼★☆※㎡㎥㎜㎝㎞㎏℃°±×÷²³①②③④⑤⑥⑦⑧⑨⑩「」『』【】〔〕–—~₩ㄱㄴㄷㄹㅁㅂㅅㅇㅈㅊㅋㅌㅍㅎㅏㅑㅓㅕㅗㅛㅜㅠㅡㅣ"); return every = v.Distinct().ToArray();
        }
        static string Spell(Line q, Face f, string hint)
        {
            int home = f.Dy; string best = null; foreach (int dy in Enumerable.Range(1, (int)(f.Px * .7f) + 2).OrderBy(v => Math.Abs(v - home))) { f.Dy = dy; best = Spell1(q, f, hint); if (best != null) return best; } f.Dy = home; return null;
        }
        static readonly Dictionary<string, Face> kin = new Dictionary<string, Face>();
        internal static string Stuck = ""; static double Mean; static string Sister(Line q, Face f, string s, double was)
        {
            string found = null; foreach (string name in Fonts) if (name != f.Name && f.Name.EndsWith("움") == !name.EndsWith("움") && f.Name != "맑은 고딕" && name != "맑은 고딕" && name[0] != '함' && name[0] != '나')
            {
                Face k; if (!kin.TryGetValue(name, out k)) kin[name] = k = new Face(name, f.Px, f.Bold, f.Mode, q.Ink, q.Back); if (!k.Real) continue; k.Dy = f.Dy;
                string r = Spell(q, k, s); if (r != null && Mean < was) { was = Mean; found = r; }
            }
            return found;
        }
        static string Spell1(Line q, Face f, string hint)
        {
            var all = q.A; q.A = (float[])all.Clone();
            try
            {
                var o = new StringBuilder(); double pen = q.X0, sum = 0; float space = f.Adv(' '); int count = 0, y0 = q.Y0, y1 = q.Y1; char[] set = Every(), now = hint.Where(c => c != ' ').Distinct().ToArray(); bool first = true;
                while (true)
                {
                    int nx = -1; for (int x = Math.Max(0, (int)pen - 1); x <= q.X1 && nx < 0; x++) for (int y = y0; y <= y1; y++) if (q.A[y * q.W + x] > .3f) { nx = x; break; }
                    if (nx < 0) break; if (clock.ElapsedMilliseconds > MaxMs) return null;
                    Glyph pick = null; char ch = ' '; double low = 9; int at = 0;
                    foreach (char c in now.Concat(set))
                    {
                        Glyph g = f.Of(c); if (g.R < 0) continue; int x = nx - (g.L - 2); double off = x - pen; if (!first && Math.Abs(off) > 1.01 && off < space - 1.01) continue;
                        if (!first) { double k = Math.Abs(off) <= 1.01 ? 0 : Math.Round(off / space); if (Math.Abs(off - k * space) <= 1.01) x = (int)Math.Round(pen + k * space); }   // 왼쪽 끝이 흐린 글자(4)도 제자리에
                        double e = Miss(q, f, g, x); if (e > .1) continue; double score = e - g.Adv * .006 - (hint.IndexOf(c) >= 0 ? .000005 : 0); if (score < low) { low = score; pick = g; ch = c; at = x; if (e < 1e-6 && (Hangul(c) || c >= '0' && c <= '9')) break; }   // 점 하나까지 같으면 더 안 봐요
                    }
                    if (pick == null) { if (o.Length >= Stuck.Length - 24 || Stuck == "") { var near = set.Select(c => new { c, g = f.Of(c) }).Where(v => v.g.R >= 0).Select(v => new { v.c, v.g, e = Miss(q, f, v.g, nx - (v.g.L - 2)) }).OrderBy(v => v.e).First(); Stuck = o + "|" + nx + " " + pen + " " + near.c + " " + near.e.ToString("0.000") + " dy" + f.Dy; } return null; } double miss = Miss(q, f, pick, at); sum += miss; count++;
                    if (!first && at - pen >= space - 1.01) o.Append(' '); o.Append(ch); first = false; pen = at + f.Adv(ch);
                    for (int y = 0; y < q.H; y++) { int gy = y - q.Y0 + f.Dy; if (gy < 0 || gy >= f.H) continue; for (int c = 0; c < pick.W; c++) { int ix = at + c - 2; if (ix >= 0 && ix < q.W) q.A[y * q.W + ix] -= pick.A[gy * pick.W + c]; } }
                }
                Mean = count > 0 ? sum / count : 9; return Mean < .04 ? o.ToString() : null;
            }
            finally { q.A = all; }
        }

        static IEnumerable<char> Near(char c)   // 닿소리·홀소리·받침 가운데 하나가 다른 글자
        {
            int n = c - 0xAC00, cho = n / 588, jung = n % 588 / 28, jong = n % 28;
            for (int i = 0; i < 19; i++) if (i != cho) yield return (char)(0xAC00 + i * 588 + jung * 28 + jong);
            for (int i = 0; i < 21; i++) if (i != jung) yield return (char)(0xAC00 + cho * 588 + i * 28 + jong);
            for (int i = 0; i < 28; i++) if (i != jong) yield return (char)(0xAC00 + cho * 588 + jung * 28 + i);
        }

        static bool Alike(string a, string b)
        {
            a = a.Replace(" ", ""); b = b.Replace(" ", ""); if (a.Length == 0 || b.Length == 0) return false; int[] p = Enumerable.Range(0, b.Length + 1).ToArray();
            for (int i = 1; i <= a.Length; i++) { var c = new int[b.Length + 1]; c[0] = i; for (int j = 1; j <= b.Length; j++) c[j] = Math.Min(Math.Min(c[j - 1] + 1, p[j] + 1), p[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1)); p = c; } return p[b.Length] <= Math.Max(a.Length, b.Length) * .5;
        }
        [ThreadStatic] static Stopwatch clock; internal static int Fixed, Fitted, Near1;
        internal static string Refine(Bitmap b, string text)
        {
            Fixed = Fitted = Near1 = 0; Stuck = ""; if (string.IsNullOrEmpty(text) || !text.Any(Hangul)) return text; clock = Stopwatch.StartNew(); Face last = null;
            try
            {
                string[] rows = text.Replace("\r", "").Split('\n'); int[] full = Enumerable.Range(0, rows.Length).Where(i => rows[i].Trim().Length > 0).ToArray(); List<Line> lines = Lines(b);
                bool even = lines.Count == full.Length; if (lines.Count == 0 || lines.Count > 200) return text;
                // 글꼴은 가장 잘 들어맞는 줄에서 찾고, 나머지 줄에 그대로 써요
                int[] tryOn = Enumerable.Range(0, full.Length).Where(i => rows[full[i]].Count(Hangul) >= 4).OrderByDescending(i => Math.Min(16, rows[full[i]].Count(Hangul))).Take(6).ToArray();
                foreach (int way in new[] { 0, 1, 2, 3 }) foreach (int n in way == 0 ? tryOn : tryOn.Take(2)) foreach (int m in even ? new[] { n } : Enumerable.Range(0, lines.Count).OrderBy(v => Math.Abs(v - n * lines.Count / full.Length)).Take(8).ToArray()) if (last == null) last = Search(lines[m], rows[full[n]], way == 1 ? Fonts.Skip(3) : Fonts.Take(3), way == 3, way != 2);   // 화면 글꼴 → 다른 글꼴 → 그림 글자 → 굵은 글자
                long found = clock.ElapsedMilliseconds;
                if (last == null) { LastNote = "맞는 글꼴이 없어요"; return text; }
                LastNote = found + "ms " + last.Name + " " + last.Px + " " + last.Mode + (last.Bold ? " 굵게" : "");
                if (!even)
                {
                    int from = 0; for (int m = 0; m < lines.Count && clock.ElapsedMilliseconds < MaxMs; m++)
                    {
                        string near = from < full.Length ? rows[full[from]] : ""; Place(lines[m], last, near); string read = Spell(lines[m], last, near); if (read == null) continue;
                        int hit = Enumerable.Range(from, full.Length - from).FirstOrDefault(i => Alike(read, rows[full[i]])); if (hit < from || !Alike(read, rows[full[hit]])) continue;
                        Fitted++; if (rows[full[hit]].Trim() != read) { rows[full[hit]] = read; Fixed++; } from = hit + 1;
                    }
                }
                else for (int n = 0; n < full.Length; n++)
                {
                    string s = rows[full[n]]; if (clock.ElapsedMilliseconds > MaxMs) break; Face f = last; Place(lines[n], f, s);
                    if (f.Mode < 2) { string read = Spell(lines[n], f, s); double was = read == null ? 9 : Mean; if (was > .0005 && (read != null || f.Name != "맑은 고딕")) { string other = Sister(lines[n], f, s, was); if (other != null) read = other; } if (read != null) { Fitted++; if (read != s.Trim()) { Fixed++; rows[full[n]] = read; } continue; } }
                    if (!s.Any(Hangul)) continue; List<Spot> spots = null; if (!Place(lines[n], f, s)) continue; Settle(lines[n], f, s, ref spots); double floor = Middle(spots, s); if (floor > Good) continue; var c = s.ToCharArray(); Near1++;
                    foreach (Spot p in spots) if (Hangul(c[p.At]) && p.E > Math.Max(Bad, floor * 2.5))
                    {
                        char pick = c[p.At]; double low = p.E;
                        foreach (char k in Near(c[p.At])) { Glyph g = f.Of(k); for (int dx = -1; dx <= 1; dx++) { double e = Miss(lines[n], f, g, p.X + dx); if (e < low) { low = e; pick = k; } } }
                        if (pick != c[p.At] && low < Math.Max(.02, floor * 1.1) && low < p.E * .4) { c[p.At] = pick; Fixed++; }
                    }
                    rows[full[n]] = new string(c);
                }                return Fixed == 0 ? text : string.Join(text.Contains("\r\n") ? "\r\n" : "\n", rows);
            }
            catch (Exception e) { LastNote = e.Message; R.Log("글자 다듬기 " + e.Message); return text; }
            finally { if (last != null) last.Dispose(); foreach (Face k in kin.Values) k.Dispose(); kin.Clear(); }
        }
        public static string ForTest(Bitmap b, string text) { return Refine(b, text); }
        public static string Probe(Bitmap b, string[] want)   // 시험용: 바른 글로 견줬을 때 얼마나 맞나
        {
            var o = new StringBuilder(); clock = Stopwatch.StartNew(); List<Line> ls = Lines(b); o.AppendLine("줄 " + ls.Count);
            for (int n = 0; n < Math.Min(3, ls.Count); n++) { Line q = ls[n]; o.AppendLine(q.Y0 + "-" + q.Y1 + " x" + q.X0 + "-" + q.X1 + " 색 " + q.Ink + " / " + q.Back);
                for (int mode = 0; mode < 4; mode++) foreach (float px in new[] { 10.66667f, 11, 12, 13, 13.33333f, 14 }) { var f = new Face("맑은 고딕", px, false, mode, q.Ink, q.Back); bool ok = Place(q, f, want[n]); var v = Walk(q, f, want[n]); o.AppendLine("  " + mode + " " + px + " 자리 " + ok + " 어긋남 " + Middle(v, want[n]).ToString("0.000") + " 폭 " + f.Wide(want[n])); f.Dispose(); } }
            return o.ToString();
        }
        public static string State() { return LastNote + " · 바로 읽은 줄 " + Fitted + " · 견준 줄 " + Near1 + " · 막힌 곳 " + Stuck + " · 고친 글자 " + Fixed; }
    }
}
