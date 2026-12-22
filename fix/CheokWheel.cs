// 척척 새 퀵 휠 (v1.42.9용 추가 모듈 · 2026-12-22 · 913 쪽 이름 + 917 고치기 + 919 컬러풀(띠 있음) + 922 투명도 대상 + 923 옆 목록)
// 기준 화면: 척척_컬러풀퀵휠_준비_20261222\퀵휠_써보기.html (정현님 확정)
// 방법: 척척이 만드는 원래 휠 창을 화면 밖에 '고정된 채'로 하나 켜 두면, 척척은 휠을 열 때마다 그 창을 마우스 자리로 옮기기만 해요.
//       옮기는 순간 이 모듈이 새 휠을 그 자리에 띄워요. 실행은 모두 척척의 원래 함수를 불러요.
// CheokFix.dll 과 CheokCheok.exe.config 를 지우면 원래 휠로 돌아가요. C# 5.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CheokFix
{
    // ───── 척척 안쪽 것을 이름으로 부르기 ─────
    internal static class R
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        internal static Assembly Cc; internal static Form Main;
        internal static Type T(string name) { return Cc.GetType("CheokCheok." + name); }
        static Type TypeOf(object o) { return o as Type ?? o.GetType(); }
        static object Self(object o) { return o is Type ? null : o; }

        internal static object Get(object o, string name)
        {
            for (Type t = TypeOf(o); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, All); if (f != null) return f.GetValue(Self(o));
                PropertyInfo p = t.GetProperty(name, All); if (p != null) return p.GetValue(Self(o), null);
            }
            throw new MissingMemberException(TypeOf(o).Name, name);
        }
        internal static void Set(object o, string name, object v)
        {
            for (Type t = TypeOf(o); t != null; t = t.BaseType)
            {
                FieldInfo f = t.GetField(name, All); if (f != null) { f.SetValue(Self(o), v); return; }
                PropertyInfo p = t.GetProperty(name, All); if (p != null) { p.SetValue(Self(o), v, null); return; }
            }
            throw new MissingMemberException(TypeOf(o).Name, name);
        }
        internal static MethodInfo Method(object o, string name, object[] a)
        {
            for (Type t = TypeOf(o); t != null; t = t.BaseType)
                foreach (MethodInfo m in t.GetMethods(All))
                {
                    if (m.Name != name) continue;
                    ParameterInfo[] p = m.GetParameters();
                    if (p.Length != a.Length) continue;
                    bool ok = true;
                    for (int i = 0; i < p.Length && ok; i++)
                    {
                        Type want = p[i].ParameterType;
                        ok = want.IsByRef || (a[i] == null ? !want.IsValueType || Nullable.GetUnderlyingType(want) != null : want.IsInstanceOfType(a[i]));
                    }
                    if (ok) return m;
                }
            throw new MissingMethodException(TypeOf(o).Name, name);
        }
        internal static object Call(object o, string name, params object[] a)
        {
            try { return Method(o, name, a).Invoke(Self(o), a); }
            catch (TargetInvocationException e) { throw e.InnerException ?? e; }
        }
        internal static string Str(object o, string name) { return Get(o, name) as string ?? ""; }
        internal static string Setting(string key, string def) { return (string)Call(T("Store"), "Get", key, def); }
        internal static bool Flag(string key, bool def) { return (bool)Call(T("Store"), "GetBool", key, def); }
        internal static void Log(string s) { try { Call(T("Store"), "Log", s); } catch { } }
        internal static void Say(string s) { try { Call(T("Toast"), "Show", s); } catch { } }
        internal static void Run(string id) { Call(Main, "ExecuteQuickWheelItem", id); }
    }

    // ───── 원래 휠 대신 새 휠 띄우기 ─────
    public static class WheelHost
    {
        static readonly Point Far = new Point(-32000, -32000);
        static Form anchor; static bool moving;
        static WheelWindow window;
        static System.Windows.Forms.Timer dropWatch;
        internal static WheelWindow Window { get { return window != null && !window.IsDisposed ? window : null; } }

        public static bool Install(Assembly cc, Form main)
        {
            R.Cc = cc; R.Main = main;
            try
            {
                Type old = R.T("QuickWheelForm");
                foreach (string n in new[] { "QuickWheelFavorites", "QuickWheelCatalog", "ToggleQuickWheel", "MacrosChanged", "ToggleMacroRecord" }) R.Method(main, n, new object[0]);
                R.Method(main, "ExecuteQuickWheelItem", new object[] { "" });
                foreach (string n in new[] { "quickWheel", "Phrases", "Macros", "macro", "quitting" }) R.Get(main, n);
                R.Set(old, "AutoWatch", false);
                try { MakeAnchor(); }
                catch { R.Set(old, "AutoWatch", true); throw; }
                return true;
            }
            catch (Exception e) { R.Log("새 퀵 휠을 붙이지 못했어요(원래 휠을 써요) " + e.Message); return false; }
        }

        static void MakeAnchor()
        {
            var run = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), R.Main, R.Method(R.Main, "ExecuteQuickWheelItem", new object[] { "" }));
            ConstructorInfo c = R.T("QuickWheelForm").GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).First(x => x.GetParameters().Length == 2);
            anchor = (Form)c.Invoke(new[] { R.Call(R.Main, "QuickWheelFavorites"), run });
            R.Set(anchor, "pinned", true);
            anchor.Location = Far;
            anchor.LocationChanged += delegate { if (!moving) { Park(); Open(Cursor.Position); } };
            anchor.FormClosed += delegate
            {
                anchor = null;
                if (Window != null) window.Close();
                if ((bool)R.Get(R.Main, "quitting") || R.Main.IsDisposed || !R.Main.IsHandleCreated) return;
                R.Main.BeginInvoke((Action)delegate { try { if (!(bool)R.Get(R.Main, "quitting") && anchor == null) MakeAnchor(); } catch (Exception e) { R.Log("새 퀵 휠 " + e.Message); } });
            };
            R.Set(R.Main, "quickWheel", anchor);
            moving = true;
            try { anchor.Show(); anchor.Location = Far; } finally { moving = false; }
        }

        static void Park() { moving = true; try { if (anchor != null) anchor.Location = Far; } finally { moving = false; } }

        internal static void Open(Point at)
        {
            try
            {
                if (Window != null)
                {
                    if (!window.Pinned) { window.TryClose(); return; }
                    window.MoveTo(at); return;
                }
                window = new WheelWindow(at);
                window.Show();
            }
            catch (Exception e) { R.Log("새 퀵 휠 열기 " + e); }
        }

        // 그림 파일을 끌고 오면 '그림 형식 바꾸기'는 원래 휠이 받아요
        internal static bool TakesDrop(IDataObject data)
        {
            try { var p = R.Call(R.T("QuickWheelForm"), "DroppedPaths", data) as string[]; return p != null && p.Length > 0; } catch { return false; }
        }
        internal static void HandDrop(Point at)
        {
            if (anchor == null) return;
            Form a = anchor; Point c = (Point)R.Get(a, "WheelCenter");
            moving = true; try { a.Location = new Point(at.X - c.X, at.Y - c.Y); } finally { moving = false; }
            if (dropWatch != null) dropWatch.Dispose();
            int up = 0;
            dropWatch = new System.Windows.Forms.Timer { Interval = 200 };
            dropWatch.Tick += delegate
            {
                bool busy = false; try { busy = !a.IsDisposed && (bool)R.Get(a, "ConvertingDrop"); } catch { }
                if ((Control.MouseButtons & MouseButtons.Left) != 0 || busy) { up = 0; return; }
                if (++up < 4) return;
                dropWatch.Stop(); if (!a.IsDisposed) Park();
            };
            dropWatch.Start();
        }
    }

    // ───── 그림 도구 ─────
    internal static class Art
    {
        internal static bool Dark;
        internal static Color Card, Ink, Sub, Line, Field;
        internal static readonly Color Skin = Hex(0x1f8a8a);
        static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        static string family = "맑은 고딕";

        internal static void Theme()
        {
            Dark = (bool)R.Get(R.T("Theme"), "Dark");
            try { using (var f = (Font)R.Call(R.T("Theme"), "Font", 10f)) if (f.FontFamily.Name != family) { family = f.FontFamily.Name; fonts.Clear(); } } catch { }
            Card = Hex(Dark ? 0x21252c : 0xffffff); Ink = Hex(Dark ? 0xeaeef3 : 0x1d2430); Sub = Hex(Dark ? 0xa3adb9 : 0x5d6876);
            Line = Hex(Dark ? 0x3a414c : 0xd3d8df); Field = Hex(Dark ? 0x2d333c : 0xeceff3);
        }
        internal static Color Hex(int rgb) { return Color.FromArgb(255, Color.FromArgb(rgb)); }
        internal static Color A(Color c, double a) { return Color.FromArgb((int)Math.Max(0, Math.Min(255, c.A * a)), c); }
        internal static Color Mix(Color a, Color b, double k)
        {
            k = Math.Max(0, Math.Min(1, k));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }
        internal static Font F(float px, bool bold)
        {
            string key = px.ToString(CultureInfo.InvariantCulture) + bold; Font f;
            if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(family, px, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
            return f;
        }
        static readonly StringFormat[] formats = Enumerable.Range(0, 6).Select(i => new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = (StringAlignment)(i % 3), LineAlignment = i < 3 ? StringAlignment.Center : StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter,
            FormatFlags = i < 3 ? StringFormatFlags.NoWrap : StringFormatFlags.LineLimit
        }).ToArray();   // 0 왼쪽 · 1 가운데 · 2 오른쪽 · +3 여러 줄
        internal static void Text(Graphics g, string s, float px, bool bold, Color c, RectangleF r, int align)
        {
            if (string.IsNullOrEmpty(s)) return;
            using (var b = new SolidBrush(c)) g.DrawString(s, F(px, bold), b, r, formats[align]);
        }
        internal static float Width(Graphics g, string s, float px, bool bold) { return g.MeasureString(s, F(px, bold), 9999, formats[0]).Width; }

        internal static GraphicsPath Round(RectangleF r, float d)
        {
            d = Math.Min(d * 2, Math.Min(r.Width, r.Height)); var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
        internal static void Fill(Graphics g, Color c, RectangleF r, float d) { using (var p = Round(r, d)) using (var b = new SolidBrush(c)) g.FillPath(b, p); }
        internal static void Edge(Graphics g, Color c, float w, RectangleF r, float d) { using (var p = Round(r, d)) using (var n = new Pen(c, w)) g.DrawPath(n, p); }
        internal static void Circle(Graphics g, Color c, float x, float y, float r) { using (var b = new SolidBrush(c)) g.FillEllipse(b, x - r, y - r, r * 2, r * 2); }
        // 카드: 부드러운 그림자 + 바탕 + 테두리
        internal static void Panel(Graphics g, RectangleF r, float d)
        {
            for (int i = 7; i > 0; i--) { var s = RectangleF.Inflate(r, i * 1.6f, i * 1.6f); s.Offset(0, 5); Fill(g, Color.FromArgb(Dark ? 14 : 5, 0, 0, 0), s, d + i * 1.6f); }
            Fill(g, Card, r, d); Edge(g, Line, 1, r, d);
        }

        // 24×24 칸에 그린 아이콘. M·L·H·V·C·Q·Z(소문자 = 상대) + O(원 cx cy r) + B(둥근 네모 x y w h r) + G(호 cx cy r 시작 각도)
        static readonly Dictionary<string, string> icons = new Dictionary<string, string>
        {
            {"phrase","M5 6h14M5 11h14M5 16h8M15 15l2 2l4 -4"},{"capture","B3 6 18 13 2O12 12.5 3.5"},{"copy","B8 8 12 12 2M4 16V5Q4 4 5 4H16"},
            {"pin","M9 4h6l-1 6l4 3v2H6v-2l4 -3zM12 15v6"},{"ocr","M4 7V4h3M17 4h3v3M20 17v3h-3M7 20H4v-3M9 9h6M12 9v7"},{"tall","B6 3 12 18 2M12 8v8M9 13l3 3l3 -3"},
            {"timer","O12 13 8M12 9v4l3 2M9 2h6"},{"clip","B6 5 12 16 2M9 3h6v4H9z"},{"macro","O12 12 8M10 9l5 3l-5 3z"},{"money","M5 7h6M8 7v10M14 7l3 10l3 -10M13 12h8"},
            {"marker","M5 19h14M8 15l8 -8l3 3l-8 8H8z"},{"date","B4 5 16 15 2M4 10h16M9 3v4M15 3v4"},{"memo","M6 4h9l4 4v12H6zM9 12h7M9 16h5"},{"tidy","M4 7h16M4 12h10M4 17h13"},
            {"unit","M4 8h13l-3 -3M20 16H7l3 3"},{"run","M13 2L5 14h6l-1 8l8 -12h-6z"},{"plain","M6 6h12M12 6v13M4 4l16 16"},
            {"gear","O12 12 3M12 2v3M12 19v3M2 12h3M19 12h3M5 5l2 2M17 17l2 2M5 19l2 -2M17 7l2 -2"},{"window","B3 5 18 14 2M3 10h18"},{"search","O11 11 6M16 16l5 5"},
            {"save","M12 4v10M8 10l4 4l4 -4M5 19h14"},{"home","M4 11l8 -7l8 7M6 10v10h12V10"},{"help","O12 12 9M9.5 9.5Q9.5 7 12 7Q14.5 7 14.5 9.3Q14.5 11 12 12.5V14M12 17v.5"},
            {"symbol","M12 3v18M4 8l16 8M20 8l-16 8"},{"keyboard","B3 6 18 12 2M7 10h1M11 10h1M15 10h1M8 14h8"},{"mouse","B7 3 10 18 5M12 7v3"},{"doc","M6 4h9l4 4v12H6zM9 13h7M9 17h5"},
            {"text","M5 6h14M5 11h14M5 16h9"},{"link","M9 8H7Q3 8 3 12Q3 16 7 16H9M15 8h2Q21 8 21 12Q21 16 17 16H15M8 12h8"},{"lock","B5 11 14 10 2M8 11V8Q8 4 12 4Q16 4 16 8V11"},
            {"x","M6 6l12 12M18 6L6 18"},{"add","M12 5v14M5 12h14"},{"edit","M4 20h4L19 9l-4 -4L4 16zM13 7l4 4"},{"folder","M3 6h7l2 2h9v11H3z"},{"stop","B7 7 10 10 1"},{"left","M14 6l-6 6l6 6"},{"right","M10 6l6 6l-6 6"},{"again","G12 12 8 -30 300M20 4v6h-6"},{"bell","M6 17V11Q6 5 12 5Q18 5 18 11V17L20 19H4zM10 21h4"},{"down","M12 5v13M6 12l6 6l6 -6"},{"check","M5 12l5 5l9 -10"}
        };
        internal static void Icon(Graphics g, string name, float x, float y, float size, Color c, float width)
        {
            string d; if (!icons.TryGetValue(name ?? "", out d)) d = icons["run"];
            GraphicsState st = g.Save(); g.TranslateTransform(x, y); g.ScaleTransform(size / 24, size / 24);
            using (var p = Parse(d)) using (var pen = new Pen(c, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawPath(pen, p);
            g.Restore(st);
        }
        static GraphicsPath Parse(string d)
        {
            var p = new GraphicsPath(); float x = 0, y = 0, sx = 0, sy = 0; int i = 0; char cmd = ' ';
            Func<float> num = delegate
            {
                while (i < d.Length && (d[i] == ' ' || d[i] == ',')) i++;
                int a = i; if (i < d.Length && d[i] == '-') i++;
                while (i < d.Length && (char.IsDigit(d[i]) || d[i] == '.')) i++;
                return float.Parse(d.Substring(a, i - a), CultureInfo.InvariantCulture);
            };
            while (i < d.Length)
            {
                if (d[i] == ' ') { i++; continue; }
                if (char.IsLetter(d[i])) cmd = d[i++];
                bool rel = char.IsLower(cmd); float ox = rel ? x : 0, oy = rel ? y : 0, nx = x, ny = y;
                switch (char.ToUpperInvariant(cmd))
                {
                    case 'M': p.StartFigure(); x = sx = ox + num(); y = sy = oy + num(); cmd = rel ? 'l' : 'L'; continue;
                    case 'L': nx = ox + num(); ny = oy + num(); break;
                    case 'H': nx = ox + num(); break;
                    case 'V': ny = oy + num(); break;
                    case 'Z': p.CloseFigure(); x = sx; y = sy; cmd = ' '; continue;
                    case 'Q': { float cx = ox + num(), cy = oy + num(); nx = ox + num(); ny = oy + num();
                        p.AddBezier(x, y, x + (cx - x) * 2 / 3, y + (cy - y) * 2 / 3, nx + (cx - nx) * 2 / 3, ny + (cy - ny) * 2 / 3, nx, ny); x = nx; y = ny; continue; }
                    case 'O': { float a = num(), b = num(), r = num(); p.StartFigure(); p.AddEllipse(a - r, b - r, r * 2, r * 2); continue; }
                    case 'B': { float a = num(), b = num(), w = num(), h = num(), r = num(); p.StartFigure(); using (var q = Round(new RectangleF(a, b, w, h), r)) p.AddPath(q, false); continue; }
                    case 'G': { float a = num(), b = num(), r = num(), s = num(), w = num(); p.StartFigure(); p.AddArc(a - r, b - r, r * 2, r * 2, s, w); continue; }
                    default: i++; continue;
                }
                p.AddLine(x, y, nx, ny); x = nx; y = ny;
            }
            return p;
        }
    }

    // ───── 금액 읽기 (923 §3 규칙: 음수·소수는 '한글만'에서만, 18자리까지) ─────
    internal sealed class Num
    {
        internal bool Neg, Big; internal string Int, Dec;
        static readonly string[] D = { "", "일", "이", "삼", "사", "오", "육", "칠", "팔", "구" }, U = { "", "십", "백", "천" }, G = { "", "만", "억", "조", "경" };
        internal static readonly string[] Ids = { "han", "won", "geum", "cont", "set", "man" };
        internal static readonly string[] Names = { "한글만", "원 붙임", "금 … 원정", "계약서형", "지금 설정 모양", "만 단위 숫자" };

        internal static Num Parse(string raw)
        {
            var sb = new StringBuilder();
            foreach (char c in raw ?? "") if (!char.IsWhiteSpace(c) && ",원₩\\금정".IndexOf(c) < 0) sb.Append(c);
            string t = sb.ToString(); bool neg = t.StartsWith("-"); if (neg) t = t.Substring(1);
            string[] p = t.Split('.');
            if (p.Length > 2 || p[0].Length == 0 || p.Any(x => x.Length == 0 || x.Any(c => c < '0' || c > '9'))) return null;
            string n = p[0].TrimStart('0'); if (n.Length == 0) n = "0";
            return new Num { Neg = neg, Int = n, Dec = p.Length == 2 ? p[1] : "", Big = n.Length > 18 };
        }
        internal static string Hangul(string s, bool il)
        {
            s = s.TrimStart('0'); if (s.Length == 0) return "영";
            var o = new StringBuilder();
            for (int g = (s.Length + 3) / 4 - 1; g >= 0; g--)
            {
                int end = s.Length - g * 4; string q = s.Substring(Math.Max(0, end - 4), end - Math.Max(0, end - 4)), t = "";
                for (int i = 0; i < q.Length; i++) { int d = q[i] - '0', p = q.Length - 1 - i; if (d > 0) t += (d == 1 && p > 0 && !il ? "" : D[d]) + U[p]; }
                if (t.Length > 0) o.Append(t).Append(G[g]);
            }
            return o.ToString();
        }
        // ok 가 false 면 돌려주는 글은 못 쓰는 까닭
        internal static string Make(string id, Num v, bool il, Func<long, string> setting, out bool ok)
        {
            ok = false;
            if (v == null) return "숫자를 찾지 못했어요";
            if (v.Big) return "너무 커요 · 18자리(경)까지 읽어요";
            string h = Hangul(v.Int, il);
            if (id == "han")
            {
                ok = true;
                return (v.Neg ? "마이너스 " : "") + h + (v.Dec.Length > 0 ? " 점 " + string.Concat(v.Dec.Select(c => c == '0' ? "영" : D[c - '0'])) : "");
            }
            if (v.Neg) return "음수는 금액으로 못 써요 · '한글만'에서 읽어요";
            if (v.Dec.Length > 0) return "소수는 금액에 안 맞아요 · '한글만'에서 읽어요";
            ok = true; long n = long.Parse(v.Int); string comma = n.ToString("#,0", CultureInfo.InvariantCulture);
            switch (id)
            {
                case "won": return h + "원";
                case "geum": return "금 " + h + "원정";
                case "cont": return "금" + h + "원정(₩" + comma + ")";
                case "set": return setting(n);
            }
            if (n == 0) return "0원";
            var parts = new List<string>();
            for (int g = (v.Int.Length + 3) / 4 - 1; g >= 0; g--) { int end = v.Int.Length - g * 4; int q = int.Parse(v.Int.Substring(Math.Max(0, end - 4), end - Math.Max(0, end - 4))); if (q > 0) parts.Add(q.ToString("#,0", CultureInfo.InvariantCulture) + G[g]); }
            return string.Join(" ", parts.ToArray()) + "원";
        }
    }

    // ───── 고치는 중인 값 (저장 전에는 여기만 바뀌어요) ─────
    internal sealed class Draft
    {
        internal const int Pages = 3, Size = 8;
        internal const string KeyCells = "퀵휠.배치", KeyMirror = "퀵휠.배치짝", KeyNames = "퀵휠.쪽이름", KeyList = "퀵휠.목록.";
        internal static readonly string[] First = { "key:phrase_pick", "key:capture", "key:smart_clip", "key:macro_pick", "key:money", "key:highlight", "key:date", "key:quick_memo" };
        static readonly string[] Second = { "key:run_pick", "key:capture_pin", "key:capture_ocr", "key:capture_long", "key:capture_delay", "key:text_tools", "key:paste_plain", "key:open" };
        static readonly string[] Third = { "key:unit_convert", "key:date_calc" };
        internal static readonly string[] PageNames = { "즐겨찾기", "다른 기능", "내 묶음" };
        static readonly string[] OptKeys = { "phr.순서", "phr.숨김", "phr.고정", "phr.정렬", "mac.순서", "mac.숨김", "mac.고정", "mac.정렬", "num.순서", "num.숨김", "cap.순서", "date.순서", "span.순서", "hl.순서" };

        internal string[] Cells = new string[Pages * Size], Names = new string[Pages], Phr, Mac;
        internal Dictionary<string, string> Opt = new Dictionary<string, string>();

        internal Draft Copy()
        {
            return new Draft { Cells = (string[])Cells.Clone(), Names = (string[])Names.Clone(), Phr = (string[])Phr.Clone(), Mac = (string[])Mac.Clone(), Opt = new Dictionary<string, string>(Opt) };
        }
        static bool Valid(string id) { return !string.IsNullOrEmpty(id) && (bool)R.Call(R.T("QuickWheel"), "IsValidId", id); }
        static string Favorites() { return string.Join("|", ((IEnumerable<string>)R.Call(R.T("QuickWheel"), "LoadIds")).ToArray()); }

        internal void Defaults() { Cells = First.Concat(Second).Concat(Third).Concat(new string[Pages * Size]).Take(Pages * Size).ToArray(); Names = new string[Pages]; Opt.Clear(); }
        internal static Draft Load()
        {
            var d = new Draft();
            string saved = R.Setting(KeyCells, ""), favs = Favorites(), raw = R.Setting("퀵휠.즐겨찾기", "");
            if (saved.Length > 0 && R.Setting(KeyMirror, "") == favs)
            {
                string[] p = saved.Split('|');
                for (int i = 0; i < d.Cells.Length && i < p.Length; i++) d.Cells[i] = Valid(p[i]) && !d.Cells.Contains(p[i]) ? p[i] : null;
            }
            else
            {
                d.Defaults();
                // 쓰던 배치가 있으면 그대로 앞에 두고, 빈 쪽에만 기본 묶음을 채워요
                if (raw.Length > 0 && raw != (string)R.Get(R.T("QuickWheel"), "DefaultSerialized"))
                {
                    string[] mine = favs.Split('|'); int full = (mine.Length + Size - 1) / Size;
                    d.Cells = new string[Pages * Size]; mine.CopyTo(d.Cells, 0);
                    var rest = new Queue<string>(Second.Concat(Third).Concat(First).Where(x => !mine.Contains(x)));
                    for (int i = full * Size; i < d.Cells.Length && rest.Count > 0; i++) d.Cells[i] = rest.Dequeue();
                }
            }
            foreach (string part in R.Setting(KeyNames, "").Split('|'))
            {
                int eq = part.IndexOf('='), page;
                if (eq > 0 && int.TryParse(part.Substring(0, eq), out page) && page > 0 && page <= Pages) d.Names[page - 1] = CleanName(part.Substring(eq + 1));   // 1.42.8_913 과 같은 모양(1부터 셈)
            }
            foreach (string k in OptKeys) { string v = R.Setting(KeyList + k, null); if (v != null) d.Opt[k] = v; }
            d.Phr = (string[])((string[])R.Get(R.Get(R.Main, "Phrases"), "Items")).Clone();
            d.Mac = MacroItems().Select(m => R.Str(m, "Name")).ToArray();
            return d;
        }
        internal static object[] MacroItems() { return ((Array)R.Get(R.Get(R.Main, "Macros"), "Items")).Cast<object>().ToArray(); }
        internal static string CleanName(string s) { s = (s ?? "").Replace("\r", "").Replace("\n", " ").Replace("|", "").Replace("=", "").Trim(); return s.Length > 10 ? s.Substring(0, 10) : s; }

        internal void Refresh() { Phr = (string[])((string[])R.Get(R.Get(R.Main, "Phrases"), "Items")).Clone(); Mac = MacroItems().Select(m => R.Str(m, "Name")).ToArray(); }
        internal void Save(Draft from)   // 바꾼 것만 저장(그 사이 다른 창에서 고친 문구·이름을 덮지 않게)
        {
            object phrases = R.Get(R.Main, "Phrases"); var items = (string[])R.Get(phrases, "Items");
            bool wrote = false; for (int i = 0; i < items.Length; i++) if (Phr[i] != from.Phr[i]) { items[i] = Phr[i]; wrote = true; }
            if (wrote) { R.Call(phrases, "Save"); Grid(); }
            object[] macros = MacroItems(); bool renamed = false;
            for (int i = 0; i < macros.Length; i++) if (Mac[i] != from.Mac[i]) { R.Set(macros[i], "Name", Mac[i]); renamed = true; }
            if (renamed) { R.Call(R.Get(R.Main, "Macros"), "SaveMeta"); R.Call(R.Main, "MacrosChanged"); }
            Action write = delegate
            {
                R.Call(R.T("QuickWheel"), "SaveIds", Cells.Where(x => x != null));
                var v = new Dictionary<string, string>();
                v[KeyCells] = string.Join("|", Cells.Select(x => x ?? "").ToArray()); v[KeyMirror] = Favorites();
                v[KeyNames] = string.Join("|", Names.Select((n, i) => string.IsNullOrEmpty(n) ? null : (i + 1) + "=" + n).Where(x => x != null).ToArray());
                foreach (string k in OptKeys) { string o; v[KeyList + k] = Opt.TryGetValue(k, out o) ? o : ""; }
                R.Call(R.T("Store"), "SetMany", v);
            };
            R.Call(R.T("SettingsDraft"), "Outside", write);
        }

        // 본 창의 '자주 쓰는 문장' 표가 열려 있으면 거기도 새 글로(표에서 고치는 중이면 두어요)
        static void Grid()
        {
            try { var g = R.Get(R.Main, "phraseGrid") as DataGridView; if (g != null && !g.IsDisposed && !g.IsCurrentCellInEditMode) R.Call(R.Main, "FillPhraseGrid"); }
            catch (Exception e) { R.Log("새 퀵 휠 문장 표 " + e.Message); }
        }
        internal string Get(string key) { string v; return Opt.TryGetValue(key, out v) ? v : ""; }
        internal List<int> Ints(string key) { int n; return Get(key).Split(',').Where(x => int.TryParse(x, out n)).Select(int.Parse).Distinct().ToList(); }
        internal void SetInts(string key, IEnumerable<int> v) { Opt[key] = string.Join(",", v.Select(x => x.ToString()).ToArray()); }
    }

    internal sealed class Cell { internal string Id, Label, Title, Hint, Icon, Sub, Key; internal Color Color; }
    internal sealed class Hit { internal RectangleF R; internal string Key; internal Action<Point> Click, Right, Hold; internal Action Hover; internal bool Menu; internal string Group; internal int Id; internal Action<PointF> Drag; }
    internal sealed class MenuRow { internal string Text, Note; internal bool Off, Red; internal Action Do; }
    internal sealed class Row
    {
        internal string Head, Note, Title, Sub, Key, Badge, Detail, Icon; internal Color Color; internal bool Off, Warn, Pin, Edit, Always, Sel; internal Image Thumb, Big;
        internal Action Do, Side1, Side2, Mark; internal string Icon1, Icon2, Group; internal int Index = -1, Check = -1; internal bool Lit;
    }

    // ───── 문구 한 줄을 고칠 때 글 쓰는 칸(이것만 초점을 가져요) ─────
    internal sealed class PhraseBox : Form
    {
        internal readonly TextBox Text2; internal bool Enter; internal Action Save, Cancel; internal Action<int> Step; readonly Font font;
        internal PhraseBox(string start, float k, bool one = false)
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; Text = one ? "무엇이든 찾기" : "문구 고치기"; BackColor = Art.Field; Location = new Point(-32000, -32000);
            font = new Font(Art.F(13, false).FontFamily, (one ? 16 : 13) * k, GraphicsUnit.Pixel);
            Text2 = new TextBox { Multiline = !one, AcceptsReturn = !one, WordWrap = !one, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, BackColor = Art.Field, ForeColor = Art.Ink, Font = font, AccessibleName = one ? "무엇이든 찾기" : "문구" };
            Controls.Add(Text2); Write(start);
            Text2.KeyDown += delegate(object o, KeyEventArgs e)
            {
                if (one && (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)) { e.SuppressKeyPress = true; if (Step != null) Step(e.KeyCode == Keys.Up ? -1 : 1); }
                else if ((one || Enter || e.Control) && e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; if (Save != null) BeginInvoke(Save); }
                else if (e.Control && e.KeyCode == Keys.A) { e.SuppressKeyPress = true; Text2.SelectAll(); }
                else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; if (Cancel != null) BeginInvoke(Cancel); }
            };
        }
        protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } }
        internal void Write(string s) { Text2.Text = (s ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n"); Text2.SelectionStart = Text2.TextLength; Text2.ScrollToCaret(); }
        // 조합 중이던 한글을 마무리하고 읽어요
        internal string Read() { IntPtr c = ImmGetContext(Text2.Handle); if (c != IntPtr.Zero) { ImmNotifyIME(c, 0x15, 1, 0); ImmReleaseContext(Text2.Handle, c); } return Text2.Text; }
        protected override void Dispose(bool disposing) { base.Dispose(disposing); if (disposing) font.Dispose(); }
        [DllImport("imm32.dll")] static extern IntPtr ImmGetContext(IntPtr h);
        [DllImport("imm32.dll")] static extern bool ImmReleaseContext(IntPtr h, IntPtr c);
        [DllImport("imm32.dll")] static extern bool ImmNotifyIME(IntPtr c, int action, int index, int value);
    }

    // ───── 새 휠 창 ─────
    internal sealed partial class WheelWindow : Form
    {
        const int W = 1060, H = 700; const float CX = 530, CY = 310;
        const float Disc = 196, Rout = 186, Rin = 58, ListW = 290, ListGap = 14;
        const int HoldMs = 400, OpenDelay = 120, CloseDelay = 400;

        internal static Func<Point> TestCursor;      // 시험용: 진짜 마우스 대신
        internal static Action<string> TestRun, TestType;
        internal static bool Hooks = true;

        readonly float k; readonly IntPtr under;     // under = 퀵 휠을 연 자리 아래에 있던 창 (922)
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 15 };
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly bool animate; readonly object main = R.Main;
        Draft draft, saved; readonly Stack<Draft> undo = new Stack<Draft>();
        Dictionary<string, Cell> cells = new Dictionary<string, Cell>();
        int page; bool editing, pinned, asking, modal, closing;
        readonly float[] push = new float[8], speed = new float[8];
        readonly List<Hit> hits = new List<Hit>(); Hit hot, pressed; PointF mouse; bool dirty = true; long last, turnAt;
        int hover = -1, pressK = -1, dragK = -1, dropK = -1; Point pressScreen; long pressAt; bool held, hubPress, dragWindow; Point windowAt;
        // 옆 목록
        int listK = -1, pendK = -1; long pendAt, closeAt, listAt; PointF apex; RectangleF listR; GraphicsPath bridge; bool safe, listLeft;
        List<Row> rows = new List<Row>(); float scroll, scrollMax; Row over; int confirm = -1;
        // 메뉴·고르기
        List<MenuRow> menu; string menuTitle; PointF menuAt; int pickK = -1; float pickScroll, pickMax; RectangleF popR;
        // 매크로 3초 세기
        int countSlot = -1; long countAt; string countName;
        string numSource = "copy", numText = ""; List<Cell> catalog;
        static readonly Dictionary<string, Bitmap> thumbs = new Dictionary<string, Bitmap>();
        readonly Dictionary<object, Bitmap> clipThumbs = new Dictionary<object, Bitmap>();
        List<string[]> runLog;
        bool playing;                                // 매크로가 도는 중(가운데가 [멈추기]가 돼요)
        // 문구를 그 줄에서 고치기: 글 쓰는 칸만 작은 창(box)이고 나머지는 이 휠이 그려요
        const int NoText = int.MinValue, NewText = -2; int textSlot = NoText; string textWas = ""; PhraseBox box; IntPtr textBack; bool outside; RectangleF textR; float viewH;
        string note; Action noteUndo; long noteUntil;
        // 무엇이든 찾기: 가운데를 누르면 뜨는 칸. 기능·문구·매크로를 한꺼번에 찾아요
        bool finding; PhraseBox findBox; IntPtr findBack; RectangleF findR; List<Row> found = new List<Row>(), findAll; int findSel, findTop; internal const string KeyFind = "퀵휠.가운데찾기";
        bool TextOn { get { return textSlot != NoText; } }

        internal bool Pinned { get { return pinned; } }
        internal bool Editing { get { return editing; } }
        internal string ListKind { get { return listK >= 0 && Of(listK) != null ? Of(listK).Sub : null; } }
        long Now { get { return clock.ElapsedMilliseconds; } }

        internal WheelWindow(Point at)
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            AccessibleName = "원형 퀵 휠"; Text = "척척 퀵 휠"; AllowDrop = true;
            Art.Theme();
            Rectangle wa = Screen.FromPoint(at).WorkingArea;
            float zoom = 1; try { zoom = (float)R.Get(R.T("Theme"), "Zoom"); } catch { }
            k = Math.Min(Math.Max(.9f, Math.Min(1.4f, zoom)), Math.Min(wa.Width / 440f, wa.Height / 500f));
            animate = (bool)R.Get(R.T("VisualFx"), "Animate");
            under = GetAncestor(WindowFromPoint(at), 2);
            draft = Draft.Load(); saved = draft.Copy();
            Size = new Size((int)(W * k), (int)(H * k));
            MoveTo(at);
            timer.Tick += delegate { try { Tick(); } catch (Exception e) { R.Log("새 퀵 휠 " + e); Quit(); } };
            DragEnter += delegate(object o, DragEventArgs e) { if (WheelHost.TakesDrop(e.Data)) { e.Effect = DragDropEffects.Copy; BeginInvoke((Action)delegate { WheelHost.HandDrop(Cursor.Position); Quit(); }); } };
            Shown += delegate { last = Now; turnAt = Now; if (Hooks) Hook(); Render(); timer.Start(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x80000 | 0x80 | 0x8 | 0x08000000; return cp; } }
        protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; } base.WndProc(ref m); }

        internal void MoveTo(Point at)
        {
            Rectangle wa = Screen.FromPoint(at).WorkingArea; int r = (int)(204 * k), foot = (int)(262 * k);
            int x = Math.Max(wa.Left + r, Math.Min(wa.Right - r, at.X)), y = Math.Max(wa.Top + r, Math.Min(wa.Bottom - foot, at.Y));
            Location = new Point(x - (int)(CX * k), y - (int)(CY * k)); dirty = true;
        }
        // 작업 영역 가운데 이 창과 겹치는 부분(그림 좌표). 목록·메뉴는 이 안에서만 떠요
        RectangleF Visible2()
        {
            Rectangle wa = Screen.FromPoint(new Point(Left + (int)(CX * k), Top + (int)(CY * k))).WorkingArea;
            return RectangleF.Intersect(new RectangleF(10, 10, W - 20, H - 20), new RectangleF((wa.Left - Left) / k + 4, (wa.Top - Top) / k + 4, wa.Width / k - 8, wa.Height / k - 8));
        }

        // ───── 조각 ─────
        Cell Of(int slot) { string id = draft.Cells[page * 8 + slot]; return id == null ? null : CellFor(id); }
        Cell CellFor(string id)
        {
            Cell c; if (cells.TryGetValue(id, out c)) return c;
            object item = R.Call(main, "ResolveQuickWheelItem", id);
            if (item != null)
            {
                c = new Cell { Id = id, Title = R.Str(item, "Title"), Hint = R.Str(item, "Hint"), Key = R.Str(item, "HotkeyText"), Label = R.Str(item, "ShortTitle") };
                Look(c); if (R.Str(item, "CustomName").Length > 0) c.Label = R.Str(item, "ShortTitle");
            }
            return cells[id] = c;
        }
        static void Look(Cell c)
        {
            string id = c.Id.StartsWith("key:") ? c.Id.Substring(4) : "macro"; int rgb = 0x6b7685; c.Icon = "gear";
            switch (id)
            {
                case "phrase_pick": c.Label = "문구"; c.Sub = "phr"; c.Icon = "phrase"; rgb = 0x1f8a8a; break;
                case "phrase_search": c.Icon = "search"; rgb = 0x1f8a8a; break;
                case "phrase_save": c.Icon = "save"; rgb = 0x1f8a8a; break;
                case "capture": c.Label = "캡처"; c.Sub = "cap"; c.Icon = "capture"; rgb = 0x3b82f6; break;
                case "capture_clip": c.Icon = "copy"; rgb = 0x3b82f6; break;
                case "capture_pin": c.Icon = "pin"; rgb = 0x14a3a3; break;
                case "capture_ocr": c.Icon = "ocr"; rgb = 0x8b6cf0; break;
                case "capture_long": c.Icon = "tall"; rgb = 0x2fa4e7; break;
                case "capture_delay": c.Icon = "timer"; rgb = 0x5b6cf0; break;
                case "smart_clip": c.Label = "클립보드"; c.Sub = "clip"; c.Icon = "clip"; rgb = 0x14a3a3; break;
                case "macro_pick": c.Label = "매크로"; c.Sub = "mac"; c.Icon = "macro"; rgb = 0x5b6cf0; break;
                case "macro_rec": case "macro_again": case "macro_stop": case "macro": c.Icon = id == "macro_stop" ? "stop" : id == "macro_again" ? "again" : "macro"; rgb = 0x5b6cf0; break;
                case "money": c.Label = "금액 한글"; c.Sub = "num"; c.Icon = "money"; rgb = 0xc2410c; break;
                case "highlight": c.Label = "형광펜"; c.Sub = "hl"; c.Icon = "marker"; rgb = 0xe39a00; break;
                case "date": c.Label = "날짜"; c.Sub = "date"; c.Icon = "date"; rgb = 0xf0705a; break;
                case "datetime": case "date_calc": c.Icon = "date"; rgb = 0xf0705a; break;
                case "quick_memo": c.Label = "빠른 메모"; c.Sub = "memo"; c.Icon = "memo"; rgb = 0x20a97f; break;
                case "text_tools": c.Icon = "tidy"; rgb = 0x8b6cf0; break;
                case "unit_convert": c.Icon = "unit"; rgb = 0xe0559a; break;
                case "run_pick": c.Icon = "run"; rgb = 0xf08a24; break;
                case "paste_plain": c.Icon = "plain"; rgb = 0x8b6cf0; break;
                case "template_fill": case "doc_tools": c.Icon = "doc"; rgb = 0x20a97f; break;
                case "symbol_pick": c.Icon = "symbol"; rgb = 0xe0559a; break;
                case "hangul_fix": c.Icon = "keyboard"; rgb = 0x20a97f; break;
                case "mouse_coords": c.Icon = "mouse"; break;
                case "open": c.Icon = "home"; rgb = 0x1f8a8a; break;
                case "help": c.Icon = "help"; break;
                case "magnifier": c.Icon = "search"; rgb = 0x2fa4e7; break;
                default: if (id.StartsWith("win_")) { c.Icon = "window"; rgb = 0x2fa4e7; } break;
            }
            c.Color = Art.Hex(rgb);
        }

        // ───── 좌표 ─────
        static PointF At(float r, double deg) { double a = deg * Math.PI / 180; return new PointF(CX + (float)(r * Math.Cos(a)), CY + (float)(r * Math.Sin(a))); }
        PointF Local(Point screen) { return new PointF((screen.X - Left) / k, (screen.Y - Top) / k); }
        static int SliceAt(PointF p, float reach)
        {
            double dx = p.X - CX, dy = p.Y - CY, d = Math.Sqrt(dx * dx + dy * dy);
            if (d < Rin - 6 || d > reach) return -1;
            return (((int)Math.Round((Math.Atan2(dy, dx) * 180 / Math.PI + 90) / 45)) % 8 + 8) % 8;
        }
        static bool InDisc(PointF p, float r) { float dx = p.X - CX, dy = p.Y - CY; return dx * dx + dy * dy <= r * r; }
        static bool InTri(PointF p, PointF a, PointF b, PointF c)
        {
            Func<PointF, PointF, float> s = (u, v) => (p.X - v.X) * (u.Y - v.Y) - (u.X - v.X) * (p.Y - v.Y);
            float d1 = s(a, b), d2 = s(b, c), d3 = s(c, a); return !((d1 < 0 || d2 < 0 || d3 < 0) && (d1 > 0 || d2 > 0 || d3 > 0));
        }
        bool Popup { get { return menu != null || pickK >= 0 || asking || finding; } }
        bool Mine(PointF p) { return InDisc(p, Disc) || hits.Any(h => h.R.Contains(p)) || (listK >= 0 && listR.Contains(p)) || (Popup && popR.Contains(p)); }
        Hit HitAt(PointF p) { for (int i = hits.Count - 1; i >= 0; i--) if (hits[i].R.Contains(p) && (!Popup || hits[i].Menu)) return hits[i]; return null; }

        // ───── 시간마다: 마우스 자리·꾹 누르기·목록 열고 닫기·움직임 ─────
        internal void Tick()
        {
            if (closing) return;
            long now = Now; float dt = Math.Min(.05f, (now - last) / 1000f); last = now;
            if (countSlot >= 0) { CountTick(); return; }
            bool play = Playing(); if (play != playing) { playing = play; dirty = true; }
            if (noteUntil > 0 && now > noteUntil) { noteUntil = 0; note = null; noteUndo = null; dirty = true; }
            Point cur = TestCursor != null ? TestCursor() : Cursor.Position; PointF p = Local(cur);
            bool moved = p != mouse; mouse = p;
            Hit h = modal ? null : HitAt(p);
            bool inList = listK >= 0 && listR.Contains(p);
            int s = modal || Popup || h != null || inList ? -1 : SliceAt(p, Rout + 4);
            if (h != hot)
            {
                bool same = h != null && hot != null && h.Key == hot.Key; hot = h; string was = over == null ? null : over.Detail;
                if (h != null && h.Hover != null && !finding) h.Hover(); if (!same || (over == null ? null : over.Detail) != was) dirty = true;
            }
            if (finding && moved && h != null && h.Hover != null) h.Hover();

            if (dragK >= 0)
            {
                int t = SliceAt(p, Disc + 24); if (t == dragK) t = -1;
                if (t != dropK || moved) { dropK = t; dirty = true; }
            }
            else if (dragWindow) { if (moved) Location = new Point(windowAt.X + cur.X - pressScreen.X, windowAt.Y + cur.Y - pressScreen.Y); }
            else
            {
                if (pressK >= 0)
                {
                    bool far = Far(cur);
                    if (far) { if (editing) StartDrag(pressK); else pressK = -1; dirty = true; }
                    else if (!editing && now - pressAt >= HoldMs && Of(pressK) != null) StartDrag(pressK);
                    else if (!editing) dirty = true;
                }
                if (hubPress && pinned && Far(cur)) { hubPress = false; dragWindow = true; }
                if (Lifting) LiftTick(p, cur); else if (pressed != null && pressed.Drag != null) { if (moved) { pressed.Drag(p); dirty = true; } }
                else if (pressed != null && (pressed.Hold != null || pressed.Group != null) && !held) { if (Far(cur)) pressed = null; else if (now - pressAt >= HoldMs) { held = true; if (pressed.Group != null) StartLift(pressed); else pressed.Hold(Point.Round(p)); pressed = null; } }
                if (dragK < 0) Follow(p, s, inList, now);
            }
            if (s != hover) { hover = s; dirty = true; }

            // 조각이 밀려 나오는 움직임(스프링 ζ 0.72)
            bool busy = false;
            for (int i = 0; i < 8; i++)
            {
                float goal = (i == hover || (i == listK && !editing)) && dragK < 0 && !Popup ? 1 : 0;
                if (!animate) { if (push[i] != goal) { push[i] = goal; dirty = true; } continue; }
                if (Math.Abs(goal - push[i]) < .004f && Math.Abs(speed[i]) < .02f) { if (push[i] != goal) { push[i] = goal; dirty = true; } speed[i] = 0; continue; }
                const float w = 16f; speed[i] += (w * w * (goal - push[i]) - 2 * .72f * w * speed[i]) * dt; push[i] += speed[i] * dt; busy = true;
            }
            bool show = animate && (now - turnAt < 800 || editing || (listK >= 0 && now - listAt < 4600) || closeAt > 0);
            if (busy || show) dirty = true;
            timer.Interval = busy || now - turnAt < 800 || dragK >= 0 || pressK >= 0 || Lifting || (pressed != null && pressed.Drag != null) ? 15 : 33;
            if (dirty) Render();
        }
        bool Far(Point cur) { return Math.Abs(cur.X - pressScreen.X) > 8 || Math.Abs(cur.Y - pressScreen.Y) > 8; }

        void Follow(PointF p, int s, bool inList, long now)
        {
            if (Popup || modal || TextOn || Lifting || (pressed != null && pressed.Drag != null)) { closeAt = 0; pendK = -1; return; }
            safe = false;
            if (listK >= 0)
            {
                if (s == listK) apex = p;
                float edge = listLeft ? listR.Right : listR.Left;
                safe = InTri(p, apex, new PointF(edge, listR.Top), new PointF(edge, listR.Bottom)) || (bridge != null && bridge.IsVisible(p));
                if (s == listK || inList || safe || (hot != null && hot.Key == "edit")) { if (closeAt > 0) dirty = true; closeAt = 0; }
                else if (closeAt == 0) { closeAt = now + CloseDelay; dirty = true; }
                else if (now >= closeAt) CloseList();
            }
            if (s >= 0 && s != listK && Of(s) != null && Of(s).Sub != null)
            {
                if (pendK != s) { pendK = s; pendAt = now + OpenDelay; }
                else if (now >= pendAt && (listK < 0 || !safe)) OpenList(s);
            }
            else { pendK = -1; if (s >= 0 && s != listK && listK >= 0 && !safe) CloseList(); }
        }

        // ───── 누르기 ─────
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); try { Down(PointToScreen(e.Location), e.Button); } catch (Exception x) { Oops(x); } }
        protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); try { Up(PointToScreen(e.Location), e.Button); } catch (Exception x) { Oops(x); } }
        void Oops(Exception x) { R.Log("새 퀵 휠 " + x); R.Say("이 동작을 하지 못했어요. " + x.Message); }

        internal void Down(Point screen, MouseButtons b)
        {
            if (countSlot >= 0 || closing) return;
            PointF p = Local(screen); Hit h = HitAt(p); dirty = true;
            if (Popup && h == null) { if (!popR.Contains(p) && !asking) ClosePopup(); return; }
            if (TextOn && !(h != null && h.Key.StartsWith("tx")))
            {
                if (h == null ? !InDisc(p, Disc) : h.Key == "list") return;
                if (!LeaveText()) return;
            }
            int s = h != null || (listK >= 0 && listR.Contains(p)) ? -1 : SliceAt(p, Rout + 4);
            if (b == MouseButtons.Right)
            {
                if (h != null) { if (h.Right != null) h.Right(Point.Round(p)); }
                else if (s >= 0) SliceMenu(s, p);
                else if (InDisc(p, Rin - 6)) ShowMenu(p, "퀵 휠", new List<MenuRow> { editing ? new MenuRow { Text = "저장하고 편집 끝내기", Do = SaveEdit } : new MenuRow { Text = "편집 모드 켜기", Note = "꾹 누르기", Do = EnterEdit }, new MenuRow { Text = "퀵 휠 닫기", Note = "Esc", Do = TryClose } });
                return;
            }
            if (b != MouseButtons.Left) return;
            pressScreen = screen; pressAt = Now; held = false;
            if (h != null) { pressed = h; if (h.Drag != null) h.Drag(p); }
            else if (s >= 0) pressK = s;
            else if (InDisc(p, Rin - 6)) { hubPress = true; windowAt = Location; }
        }

        internal void Up(Point screen, MouseButtons b)
        {
            if (b != MouseButtons.Left || closing) return;
            PointF p = Local(screen); dirty = true;
            if (dragK >= 0)
            {
                int a = dragK, t = SliceAt(p, Disc + 24); dragK = dropK = -1; pressK = -1;
                if (!Far(screen)) { Pick(a); return; }
                if (t >= 0 && t != a)
                {
                    string A = Of(a).Label, B = Of(t) == null ? "빈 칸" : Of(t).Label;
                    Change(delegate { int i = page * 8 + a, j = page * 8 + t; string x = draft.Cells[i]; draft.Cells[i] = draft.Cells[j]; draft.Cells[j] = x; }, "'" + A + "' ↔ '" + B + "' 자리를 바꿨어요");
                }
                return;
            }
            if (dragWindow) { dragWindow = false; return; }
            if (Lifting) { DropLift(Point.Round(p)); return; }
            if (pressed != null && pressed.Drag != null) { Hit d = pressed; pressed = null; d.Drag(p); HlSave(); return; }
            if (pressed != null) { Hit h = pressed; pressed = null; if (h.Click != null && h.R.Contains(p)) h.Click(Point.Round(p)); return; }
            if (hubPress) { hubPress = false; if (InDisc(p, Rin - 6)) HubClick(); return; }
            if (pressK >= 0) { int s = pressK; pressK = -1; if (SliceAt(p, Rout + 4) == s) SliceClick(s); }
        }
        void HubClick()
        {
            if (editing) { R.Say("편집 중이에요. 끝내려면 [저장]이나 [취소]를 눌러 주세요."); return; }
            if (Playing()) Go("key:macro_stop"); else if (R.Flag(KeyFind, true)) Find(); else Go((string)R.Call(R.T("QuickWheel"), "LoadCenter"));
        }
        bool Playing() { try { return (bool)R.Get(R.Get(main, "macro"), "Playing"); } catch { return false; } }
        void SliceClick(int s)
        {
            if (Of(s) == null || editing) { Pick(s); return; }
            Go(Of(s).Id);
        }
        // 휠을 닫고 척척의 원래 기능 실행
        void Go(string id)
        {
            if (!pinned) Quit();
            if (TestRun != null) { TestRun(id); return; }
            if (id == "key:win_dim") { DimUnder(); return; }
            R.Run(id);
        }
        // 922: 지금 초점 창이 아니라 퀵 휠을 연 자리 아래 창을 투명하게
        void DimUnder()
        {
            if (!(bool)R.Call(R.T("FeatureSwitch"), "On", "windows")) { R.Run("key:win_dim"); return; }
            int percent; if (!int.TryParse(R.Setting("창불투명도", "75"), out percent)) percent = 75;
            uint pid; GetWindowThreadProcessId(under, out pid);
            var cls = new StringBuilder(64); GetClassName(under, cls, 64);
            string c = cls.ToString();
            if (under == IntPtr.Zero || pid == Process.GetCurrentProcess().Id || c == "Progman" || c == "WorkerW" || c.StartsWith("Shell_")) { R.Say("여기 아래에는 투명하게 할 창이 없어요. 창 위에서 퀵 휠을 열어 주세요."); return; }
            var a = new object[] { under, Math.Max(35, Math.Min(95, percent)), false };
            bool ok = (bool)R.Call(R.T("WindowTools"), "ToggleTranslucent", a);
            R.Say(!ok ? "이 창의 투명도를 바꾸지 못했어요." : (bool)a[2] ? "퀵 휠을 연 자리의 창을 반투명하게 했어요." : "창의 투명도를 되돌렸어요.");
        }

        // ───── 고치기 ─────
        void StartDrag(int s) { if (Of(s) == null) return; pressK = -1; EnterEdit(); CloseList(); dragK = s; dropK = -1; dirty = true; }
        internal void EnterEdit() { if (editing) return; editing = true; draft.Refresh(); saved = draft.Copy(); undo.Clear(); dirty = true; }
        void Change(Action act, string msg)
        {
            EnterEdit(); undo.Push(draft.Copy()); act(); dirty = true; confirm = -1; Rebuild();
            R.Call(R.T("Toast"), "Show", msg + "\n[저장]해야 남아요. 여기를 누르면 되돌려요.", (Action)Undo);
        }
        internal void Undo() { if (!editing || undo.Count == 0 || IsDisposed) return; draft = undo.Pop(); Rebuild(); dirty = true; }
        internal void SaveEdit()
        {
            ClosePopup();
            if (undo.Count > 0) try { draft.Save(saved); } catch (Exception e) { R.Log("새 퀵 휠 저장 " + e); R.Say("저장하지 못했어요. 다시 눌러 주세요."); return; }
            cells.Clear(); saved = draft.Copy(); undo.Clear(); editing = false; Rebuild(); dirty = true; R.Say("퀵 휠을 저장했어요.");
        }
        internal void CancelEdit() { ClosePopup(); draft = saved.Copy(); undo.Clear(); editing = false; Rebuild(); dirty = true; }
        internal void TryClose()
        {
            if (closing || modal) return;
            if (TextOn && !LeaveText()) return;
            if (countSlot >= 0) { countSlot = -1; Quit(); R.Say("취소했어요. 매크로는 돌지 않았어요."); return; }
            if (editing && undo.Count > 0) { menu = null; pickK = -1; asking = true; dirty = true; return; }
            Quit();
        }
        void Quit() { if (closing) return; EndText(); EndFind(); closing = true; timer.Stop(); Unhook(); Close(); }

        internal void Pick(int s) { CloseList(); menu = null; pickK = s; pickScroll = 0; dirty = true; if (catalog == null) catalog = Catalog(); }
        List<Cell> Catalog()
        {
            var list = new List<Cell>();
            foreach (object o in (IEnumerable)R.Call(main, "QuickWheelCatalog")) { Cell c = CellFor(R.Str(o, "Id")); if (c != null) list.Add(c); }
            string[] order = Draft.First.Concat(new[] { "key:run_pick", "key:text_tools", "key:paste_plain", "key:capture_pin", "key:capture_ocr", "key:capture_long", "key:capture_delay", "key:unit_convert", "key:date_calc" }).ToArray();
            return list.OrderBy(c => { int i = Array.IndexOf(order, c.Id); return i < 0 ? 99 : i; }).ToList();
        }
        void Put(int s, Cell c)
        {
            int i = page * 8 + s, j = Array.IndexOf(draft.Cells, c.Id); bool had = draft.Cells[i] != null; ClosePopup();
            Change(delegate { if (j >= 0) draft.Cells[j] = draft.Cells[i]; draft.Cells[i] = c.Id; }, j >= 0 ? "'" + c.Label + "'와(과) 자리를 바꿨어요" : "이 칸을 '" + c.Label + "'(으)로 " + (had ? "바꿨어요" : "채웠어요"));
        }
        void SliceMenu(int s, PointF p)
        {
            var m = new List<MenuRow>(); Cell c = Of(s);
            m.Add(new MenuRow { Text = c == null ? "여기에 추가" : "기능 바꾸기", Note = "꾹 눌러도 돼요", Do = delegate { Pick(s); } });
            if (c != null) m.Add(new MenuRow { Text = "이 조각 빼기", Do = delegate { Change(delegate { draft.Cells[page * 8 + s] = null; }, "'" + c.Label + "' 조각을 뺐어요"); } });
            m.Add(null);
            m.Add(editing ? new MenuRow { Text = "저장하고 편집 끝내기", Do = SaveEdit } : new MenuRow { Text = "편집 모드 켜기", Do = EnterEdit });
            m.Add(new MenuRow { Text = "기본값 복원", Do = Reset });
            CloseList(); ShowMenu(p, c == null ? "빈 칸" : "'" + c.Label + "' 조각", m);
        }
        void Reset() { Change(delegate { draft.Defaults(); }, "조각 자리와 숨김을 기본값으로 돌렸어요"); }
        void ShowMenu(PointF at, string title, List<MenuRow> m) { pickK = -1; menu = m; menuTitle = title; menuAt = at; dirty = true; }
        void ClosePopup() { EndFind(); menu = null; pickK = -1; asking = false; popR = RectangleF.Empty; dirty = true; }
        internal void Flip(int d)
        {
            if (dragK >= 0 || Lifting || Popup || modal || (TextOn && !LeaveText())) return;
            CloseList(); page = (page + d + Draft.Pages) % Draft.Pages; Array.Clear(push, 0, 8); Array.Clear(speed, 0, 8); turnAt = Now - 60; hover = -1; pressK = -1; dirty = true;
        }
        internal string PageName(int i) { return string.IsNullOrEmpty(draft.Names[i]) ? Draft.PageNames[i] : draft.Names[i]; }
        void RenamePage()
        {
            string v = Ask("쪽 이름 바꾸기", "이 쪽의 이름을 적어 주세요. (10자까지)", PageName(page), false);
            if (v == null) return;
            v = Draft.CleanName(v); if (v == Draft.PageNames[page]) v = "";
            if (editing) { Change(delegate { draft.Names[page] = v; }, "쪽 이름을 바꿨어요"); return; }
            draft.Names[page] = v; draft.Save(saved); saved = draft.Copy(); dirty = true; R.Say("쪽 이름을 저장했어요.");
        }

        // 글을 쓰는 작은 창(이 휠은 초점을 안 가져서 글은 따로 받아요). 취소하면 null
        internal static Func<string, string, string> TestAsk;
        string Ask(string title, string guide, string start, bool lines)
        {
            if (TestAsk != null) return TestAsk(title, start);
            IntPtr back = GetForegroundWindow(); modal = true;
            try
            {
                using (var f = new Form { Text = title, FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, TopMost = true, StartPosition = FormStartPosition.Manual, BackColor = Art.Card, ForeColor = Art.Ink, Font = Art.F(14, false), AutoScaleMode = AutoScaleMode.None })
                {
                    f.ClientSize = new Size(400, lines ? 220 : 128);
                    var g = new Label { Text = guide, Bounds = new Rectangle(16, 12, 368, 22) };
                    var t = new TextBox { Text = start.Replace("\r\n", "\n").Replace("\n", "\r\n"), Multiline = lines, AcceptsReturn = lines, Bounds = new Rectangle(16, 40, 368, lines ? 122 : 28), BackColor = Art.Field, ForeColor = Art.Ink, BorderStyle = BorderStyle.FixedSingle, ScrollBars = lines ? ScrollBars.Vertical : ScrollBars.None };
                    var ok = new Button { Text = "저장", DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat, BackColor = Art.Skin, ForeColor = Color.White, Bounds = new Rectangle(296, f.ClientSize.Height - 44, 88, 32) };
                    var no = new Button { Text = "취소", DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat, BackColor = Art.Field, ForeColor = Art.Ink, Bounds = new Rectangle(200, f.ClientSize.Height - 44, 88, 32) };
                    f.Controls.AddRange(new Control[] { g, t, no, ok }); f.CancelButton = no; if (!lines) f.AcceptButton = ok;
                    Rectangle wa = Screen.FromControl(this).WorkingArea;
                    f.Location = new Point(Math.Max(wa.Left, Math.Min(wa.Right - f.Width, Left + (int)(CX * k) - f.Width / 2)), Math.Max(wa.Top, Math.Min(wa.Bottom - f.Height, Top + (int)(CY * k) - f.Height / 2)));
                    f.Shown += delegate { SetForegroundWindow(f.Handle); f.Activate(); t.Focus(); t.SelectAll(); };
                    return f.ShowDialog() == DialogResult.OK ? t.Text.Replace("\r\n", "\n") : null;
                }
            }
            finally { modal = false; if (back != IntPtr.Zero) SetForegroundWindow(back); dirty = true; }
        }

        // ───── 무엇이든 찾기 ─────
        bool findMemo;
        internal void Find(bool memo = false)
        {
            if (closing || editing || (TextOn && !LeaveText())) return;
            CloseList(); menu = null; pickK = -1; asking = false; confirm = -1; draft.Refresh(); if (catalog == null) catalog = Catalog();
            findMemo = memo; findBack = GetForegroundWindow(); finding = true; findSel = findTop = 0; findAll = null; Refind(); dirty = true;
            findBox = new PhraseBox("", k, true); SendMessage(findBox.Text2.Handle, 0x1501, (IntPtr)1, memo ? "지난 메모에서 찾기" : "기능, 문구, 매크로 이름"); findBox.Cancel = delegate { ClosePopup(); }; findBox.Save = delegate { findBox.Read(); Refind(); if (findSel < found.Count) Choose(found[findSel]); }; findBox.Step = FindStep;
            findBox.Text2.TextChanged += delegate { findSel = findTop = 0; confirm = -1; Refind(); };
            Render(); findBox.Show(this); if (Hooks) SetForegroundWindow(findBox.Handle); findBox.Activate(); findBox.Text2.Focus(); dirty = true;
        }
        void EndFind()
        {
            if (!finding) return; finding = false; findAll = null; found.Clear(); dirty = true;
            PhraseBox b = findBox; findBox = null; if (b == null) return;
            bool front = GetForegroundWindow() == b.Handle; b.Close(); b.Dispose();
            if (front && !outside && findBack != IntPtr.Zero) SetForegroundWindow(findBack);
        }
        void FindStep(int d) { if (found.Count == 0) return; findSel = Math.Max(0, Math.Min(found.Count - 1, findSel + d)); if (findSel < findTop) findTop = findSel; if (findSel >= findTop + FindRows) findTop = findSel - FindRows + 1; dirty = true; }
        const int FindRows = 6;
        // 이름이 그 글자로 시작 › 이름에 있음 › 설명이나 내용에 있음. 첫소리(ㄱㅇ)와 띄어 쓴 낱말도 돼요
        internal static int Score(string[] words, string title, string more)
        {
            Func<string, string, bool> has = (w, s) => (bool)R.Call(R.T("Chosung"), "Match", w, s);
            int worst = 0;
            foreach (string w in words)
            {
                int s = has(w, title.Length > w.Length ? title.Substring(0, w.Length) : title) ? 0 : has(w, title) ? 1 : has(w, more) ? 2 : -1;
                if (s < 0) return -1; worst = Math.Max(worst, s);
            }
            return worst;
        }
        void Refind()
        {
            if (!finding) return;
            if (findAll == null)
            {
                findAll = findMemo ? PastMemos() : new List<Row>(); int n = 0;
                foreach (Cell cell in catalog.Where(x => !findMemo && !x.Id.StartsWith("macro:"))) { Cell c = cell; findAll.Add(new Row { Index = 1000 + n++, Title = c.Title, Sub = c.Hint, Badge = null, Key = "기능", Note = c.Label + " " + c.Hint, Detail = c.Label, Icon = c.Icon, Color = c.Color, Do = delegate { Go(c.Id); } }); }
                for (int i = 0; i < draft.Phr.Length && !findMemo; i++) if (!string.IsNullOrWhiteSpace(draft.Phr[i])) { Row r = PhraseRow(i, false); r.Icon = "phrase"; r.Color = Art.Hex(0x1f8a8a); r.Icon1 = null; r.Always = false; r.Note = r.Detail + " " + r.Sub + " 문구"; r.Key = "문구"; findAll.Add(r); }
            }
            string[] words = (findBox == null ? "" : findBox.Text2.Text).Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            object[] items = Draft.MacroItems(); string[] nums = (string[])R.Get(R.T("Slots"), "Nums"); var all = new List<Row>(findAll);
            for (int i = 0; i < items.Length && !findMemo; i++)
                if (((ICollection)R.Get(items[i], "Steps")).Count > 0) { string v = R.Str(items[i], "Name").Trim(); Row r = MacroRow(i, items[i], nums[i], v.Length > 0 ? v : "매크로 " + nums[i], false); r.Note = "매크로 " + r.Key + " " + r.Sub; r.Key = "매크로"; r.Index = 500 + i; all.Add(r); }
            found = findMemo ? all.Where(r => words.Length == 0 || Score(words, r.Title, r.Sub) >= 0).ToList() : words.Length == 0 ? all.Where(r => r.Index >= 1000).ToList() : all.Select(r => new { r, s = Math.Min(Score(words, r.Title, r.Note) & 0xff, r.Index >= 1000 ? Score(words, r.Detail, "") & 0xff : 0xff) }).Where(x => x.s < 0xff).OrderBy(x => x.s).Select(x => x.r).ToList();
            findSel = Math.Max(0, Math.Min(found.Count - 1, findSel)); dirty = true;
        }
        void Choose(Row r)
        {
            if (!finding || r.Do == null) return;
            if (r.Off || (r.Index >= 500 && r.Index < 1000 && r.Badge != null && confirm != r.Index - 500)) { r.Do(); Refind(); return; }   // 창이 없거나 한 번 더 확인할 매크로
            Action act = r.Do; EndFind();
            if (!Hooks || findBack == IntPtr.Zero) { act(); return; }
            // 글 쓰던 창이 앞으로 온 다음에 해야 문구가 그 자리로 들어가요
            int n = 0; var wait = new System.Windows.Forms.Timer { Interval = 20 };
            wait.Tick += delegate { if (GetForegroundWindow() != findBack && ++n < 20) return; wait.Dispose(); if (closing) return; try { act(); } catch (Exception e) { Oops(e); } };
            wait.Start();
        }
        void DrawFind(Graphics g)
        {
            const float w = 420; float h = 56 + FindRows * RowH + 34; RectangleF v = Visible2(); popR = new RectangleF(Math.Max(v.Left, Math.Min(v.Right - w, CX - w / 2)), Math.Max(v.Top, Math.Min(v.Bottom - h, CY - 150)), w, h);
            Art.Panel(g, popR, 16); var b = new RectangleF(popR.X + 10, popR.Y + 10, w - 20, 38); Art.Fill(g, Art.Field, b, 10); Art.Edge(g, Art.Skin, 1.4f, b, 10); Art.Icon(g, "search", b.X + 10, b.Y + 10, 18, Art.Skin, 2.2f);
            findR = new RectangleF(b.X + 38, b.Y + 9, b.Width - 74, 22);
            var x = new RectangleF(b.Right - 32, b.Y + 6, 26, 26); if (Hot("fx")) Art.Fill(g, Art.Mix(Art.Field, Art.Ink, .12), x, 7); Art.Icon(g, "x", x.X + 6, x.Y + 6, 14, Art.Sub, 2.2f); Add(x, "fx", delegate { ClosePopup(); });
            float y = popR.Y + 54; findTop = Math.Max(0, Math.Min(Math.Max(0, found.Count - FindRows), findTop));
            for (int i = 0; i < found.Count; i++) found[i].Sel = i == findSel;
            for (int i = findTop; i < found.Count && i < findTop + FindRows; i++)
            {
                int n = i; Row r = found[i]; string key = "f" + i; int at = hits.Count; Action old = r.Do; r.Do = delegate { };
                DrawRow(g, r, new RectangleF(popR.X + 10, y, w - 24, RowH), key, r.Key, "find"); r.Do = old; y += RowH;
                hits[at].Click = delegate { findSel = n; Choose(r); }; hits[at].Hover = delegate { if (findSel != n) { findSel = n; dirty = true; } };
            }
            if (found.Count == 0) { Art.Text(g, "찾는 것이 없어요", 14, true, Art.Ink, new RectangleF(popR.X, popR.Y + 130, w, 24), 1); Art.Text(g, findMemo && findAll.Count == 0 ? "빠른 메모에 적은 것이 여기에 쌓여요" : "글자를 줄이거나 첫소리만 적어 보세요. 예: ㅋㅊ", 12, false, Art.Sub, new RectangleF(popR.X, popR.Y + 154, w, 20), 1); }
            if (found.Count > FindRows) { float all = FindRows * RowH, th = all * FindRows / found.Count, ty = popR.Y + 54 + (all - th) * findTop / (found.Count - FindRows); Art.Fill(g, Art.A(Art.Sub, .5), new RectangleF(popR.Right - 8, ty, 3, th), 1.5f); }
            bool blank = findBox == null || findBox.Text2.TextLength == 0;
            Art.Text(g, blank ? (findMemo ? "새 메모부터 보여요" : "첫소리만 적어도 찾아요 (ㅋㅊ)") : found.Count + "개 찾음", 11.5f, false, Art.Sub, new RectangleF(popR.X + 16, popR.Bottom - 30, 210, 22), 0); Art.Text(g, "↑↓ 고르기 · Enter " + (findMemo ? "넣기" : "실행") + " · Esc 닫기", 11.5f, false, Art.Sub, new RectangleF(popR.X + 200, popR.Bottom - 30, w - 216, 22), 2);
        }

        // ───── 옆 목록 ─────
        internal void OpenList(int s)
        {
            listK = s; pendK = -1; closeAt = 0; listAt = Now; scroll = 0; over = null; confirm = -1; apex = At(Rout - 30, -90 + s * 45);
            if (!editing) { draft.Refresh(); saved = draft.Copy(); } if (ListKind == "num") NumStart(); if (ListKind == "date") DateStart(); if (ListKind == "hl") HlStart();
            Rebuild(); dirty = true;
        }
        internal void CloseList() { if (listK < 0) return; if (Lifting) EndLift(); EndText(); noteUntil = 0; note = null; noteUndo = null; listK = -1; closeAt = 0; confirm = -1; over = null; rows.Clear(); if (bridge != null) { bridge.Dispose(); bridge = null; } dirty = true; }
        void Rebuild()
        {
            if (listK < 0) return;
            string kind = ListKind; if (kind == null) { CloseList(); return; }
            int keep = over == null ? -1 : over.Index;
            try { rows = kind == "phr" ? Phrases() : kind == "cap" ? Captures() : kind == "clip" ? Clips() : kind == "mac" ? Macros() : kind == "num" ? Numbers() : kind == "memo" ? Memos() : new List<Row>(); }
            catch (Exception e) { R.Log("새 퀵 휠 목록 " + e); rows = new List<Row> { new Row { Title = "목록을 읽지 못했어요", Sub = "조각을 눌러 원래 창을 열어 주세요", Off = true, Color = Art.Sub } }; }
            over = keep < 0 ? null : rows.FirstOrDefault(r => r.Index == keep); dirty = true;
        }
        // 숨긴 것 빼고, 고정한 것 먼저, 내가 정한 순서대로
        List<int> Order(string kind, IEnumerable<int> all, bool mine)
        {
            var hide = draft.Ints(kind + ".숨김"); var pins = draft.Ints(kind + ".고정"); var order = draft.Ints(kind + ".순서");
            var v = all.Where(i => !hide.Contains(i)).ToList();
            if (mine && order.Count > 0) v = v.OrderBy(i => { int at = order.IndexOf(i); return at < 0 ? 1000 + i : at; }).ToList();
            return v.Where(pins.Contains).Concat(v.Where(i => !pins.Contains(i))).ToList();
        }
        void RowMenu(Row r, PointF p)
        {
            string kind = ListKind; int i = r.Index; if (i < 0 || (kind != "phr" && kind != "mac" && kind != "num")) return;
            var m = new List<MenuRow>(); string name = r.Title; if (name.Length > 14) name = name.Substring(0, 13) + "…";
            var pins = draft.Ints(kind + ".고정"); bool pin = pins.Contains(i);
            if (kind == "phr") m.Add(new MenuRow { Text = "문구 고치기", Do = delegate { BeginText(i, draft.Phr[i]); } });
            if (kind == "mac") m.Add(new MenuRow { Text = "이름 바꾸기", Do = delegate { string v = Ask("매크로 이름 바꾸기", "새 이름을 적어 주세요.", r.Title, false); if (!string.IsNullOrWhiteSpace(v) && v.Trim() != r.Title) Change(delegate { draft.Mac[i] = v.Replace("\n", " ").Trim(); }, "이름을 바꿨어요"); } });
            if (kind != "num") m.Add(new MenuRow { Text = pin ? "맨 위 고정 풀기" : "맨 위에 고정", Do = delegate { Change(delegate { if (pin) pins.Remove(i); else pins.Add(i); draft.SetInts(kind + ".고정", pins); }, pin ? "고정을 풀었어요" : "맨 위에 고정했어요"); } });
            m.Add(null);
            bool canMove = kind == "num" || Sort(kind) == (kind == "phr" ? "mine" : "slot");
            var shown = rows.Where(x => x.Index >= 0).Select(x => x.Index).ToList(); int at = shown.IndexOf(i);
            foreach (int d in new[] { -1, 1 })
            {
                int to = at + d; bool ok = canMove && to >= 0 && to < shown.Count && pins.Contains(shown[to]) == pin;
                m.Add(new MenuRow { Text = d < 0 ? "위로" : "아래로", Off = !ok, Note = canMove ? "" : kind == "phr" ? "내 순서일 때" : "내 순서일 때", Do = delegate { Change(delegate { shown[at] = shown[to]; shown[to] = i; draft.SetInts(kind + ".순서", shown); }, "순서를 바꿨어요"); } });
            }
            m.Add(null);
            m.Add(new MenuRow { Text = "퀵 휠에서 숨기기", Note = kind == "num" ? "" : "원래 창엔 남아요", Do = delegate { Change(delegate { var h = draft.Ints(kind + ".숨김"); h.Add(i); draft.SetInts(kind + ".숨김", h); }, "퀵 휠에서 숨겼어요"); } });
            if (kind == "phr") m.Add(new MenuRow { Text = "지우기", Red = true, Do = delegate { ShowMenu(p, "이 문구를 지울까요?", new List<MenuRow> { new MenuRow { Text = "지우기", Red = true, Do = delegate { Change(delegate { draft.Phr[i] = ""; }, "문구를 지웠어요"); } }, new MenuRow { Text = "취소", Do = delegate { } } }); } });
            ShowMenu(p, "'" + name + "'", m);
        }
        string Sort(string kind) { if (kind == "date") return span ? "span" : "one"; string v = draft.Get(kind + ".정렬"); return v.Length > 0 ? v : kind == "phr" ? "mine" : "recent"; }
        void SetSort(string kind, string v)
        {
            if (kind == "date") { span = v == "span"; spanFrom = null; over = null; dirty = true; return; } draft.Opt[kind + ".정렬"] = v; Rebuild();
            if (!editing) try { draft.Save(saved); saved = draft.Copy(); } catch (Exception e) { Oops(e); } else if (undo.Count == 0) undo.Push(saved.Copy());
        }
        void HiddenRow(List<Row> list, string kind)
        {
            int n = draft.Ints(kind + ".숨김").Count; if (n == 0) return;
            list.Add(new Row { Head = "숨긴 것 " + n + "개", Note = "다시 보이기", Do = delegate { Change(delegate { draft.Opt[kind + ".숨김"] = ""; }, "숨긴 것을 다시 보여요"); } });
        }

        static readonly int[] Pal = { 0x3b82f6, 0xf0705a, 0x20a97f, 0x8b6cf0, 0xe39a00, 0xe0559a, 0x14a3a3, 0x5b6cf0 };
        List<Row> Phrases()
        {
            var list = new List<Row>(); var all = Enumerable.Range(0, draft.Phr.Length).Where(i => !string.IsNullOrWhiteSpace(draft.Phr[i])).ToList();
            bool mine = Sort("phr") == "mine";
            if (!mine) { var top = ((IEnumerable<int>)R.Call(R.T("PhraseUse"), "Top", (object)draft.Phr)).Where(all.Contains).ToList(); all = top.Concat(all.Except(top)).ToList(); }
            var pins = draft.Ints("phr.고정");
            if (textSlot == NewText) list.Add(new Row { Edit = true, Index = NewText });
            foreach (int i in Order("phr", all, mine))
            {
                if (i == textSlot) { list.Add(new Row { Edit = true, Index = i }); continue; }
                list.Add(PhraseRow(i, pins.Contains(i)));
            }
            if (all.Count == 0 && !TextOn) list.Add(new Row { Title = "아직 저장한 문구가 없어요", Sub = "누르면 새 문구를 적어요", Color = Art.Sub, Do = delegate { BeginText(NewText, ""); } });
            HiddenRow(list, "phr"); return list;
        }
        Row PhraseRow(int i, bool pin)
        {
            int n = i; string t = draft.Phr[i].Replace("\r", ""); string[] lines = t.Split('\n').Where(x => x.Trim().Length > 0).ToArray();
            return new Row { Index = i, Group = "phr", Title = lines[0].Trim(), Sub = (string)R.Call(R.T("Slots"), "Name", i) + (lines.Length > 1 ? " · " + lines.Length + "줄 · " + t.Length + "자" : " · " + t.Length + "자"), Color = Art.Hex(Pal[i % 8]), Detail = t, Pin = pin, Always = true, Icon1 = "edit", Side1 = delegate { BeginText(n, draft.Phr[n]); },
                Do = delegate { string text = draft.Phr[n]; Leave(); try { R.Call(R.T("PhraseUse"), "Used", n); } catch { } Type(text, true); } };
        }

        // ───── 문구를 그 줄에서 고치기 ─────
        internal static Func<string> TestSelection;
        internal void BeginText(int slot, string start)
        {
            if (listK < 0 || (TextOn && !LeaveText())) return;
            textBack = GetForegroundWindow(); textSlot = slot; textWas = Clean(start); noteUntil = 0; note = null; noteUndo = null; over = null;
            Rebuild(); PlaceList(); ScrollTo(rows.FindIndex(r => r.Edit));
            box = new PhraseBox(textWas, k); if (ListKind == "memo") { box.Enter = true; box.Text = "빠른 메모"; box.Text2.AccessibleName = "메모"; } box.Save = SaveText; box.Cancel = CancelText;
            Render(); box.Show(this); if (Hooks) SetForegroundWindow(box.Handle); box.Activate(); box.Text2.Focus(); dirty = true;
        }
        static string Clean(string s) { return (s ?? "").Replace("\r\n", "\n").Replace("\r", "\n").Trim(); }
        string Written() { return box == null ? textWas : Clean(box.Read()); }
        void EndText()
        {
            if (!TextOn) return;
            bool front = box != null && GetForegroundWindow() == box.Handle; textSlot = NoText; textR = RectangleF.Empty;
            if (box != null) { PhraseBox b = box; box = null; b.Close(); b.Dispose(); }
            if (front && !outside && textBack != IntPtr.Zero) SetForegroundWindow(textBack);   // 글 쓰던 창으로 돌려놓기
            dirty = true;
        }
        void CancelText() { EndText(); Rebuild(); }
        // 다른 것을 누를 때: 바꾼 글이 없으면 그냥 접고, 있으면 먼저 저장·취소를 고르게 해요
        bool LeaveText()
        {
            if (!TextOn) return true;
            if (Written() == textWas) { CancelText(); return true; }
            Note("쓰던 글이 있어요. [저장]이나 [취소]를 눌러 주세요.", null); return false;
        }
        void Note(string text, Action undoIt) { note = text; noteUndo = undoIt; noteUntil = Now + 6000; dirty = true; }
        void SaveText()
        {
            if (!TextOn) return;
            int slot = textSlot; string v = Written(); bool fresh = slot == NewText;
            if (v.Length == 0) { Note("글을 적어 주세요.", null); return; }
            if (!fresh && v == textWas) { CancelText(); return; }
            if (ListKind == "memo") { SaveMemo(slot, v, fresh); return; }
            if (!editing) draft.Refresh();
            for (int i = 0; i < draft.Phr.Length; i++) if (i != slot && Clean(draft.Phr[i]) == v) { Note("똑같은 문구가 이미 있어요.", null); return; }
            if (fresh) { slot = Array.FindIndex(draft.Phr, string.IsNullOrWhiteSpace); if (slot < 0) { Note("문구 " + draft.Phr.Length + "자리가 꽉 찼어요. 안 쓰는 것을 지워 주세요.", null); return; } }
            EndText(); Write(slot, v, fresh, fresh ? "새 문구를 추가했어요" : "문구를 고쳤어요");
            int at = rows.FindIndex(r => r.Index == slot); if (at >= 0) { PlaceList(); ScrollTo(at); over = rows[at]; }
        }
        void DeleteText() { int slot = textSlot; if (slot < 0) return; if (ListKind == "memo") { DeleteMemo(slot); return; } EndText(); Write(slot, "", false, "문구를 지웠어요"); }
        void Write(int slot, string v, bool first, string said)
        {
            Action act = delegate
            {
                if (first)   // 새 문구는 맨 앞에. 그 자리에 남아 있던 숨김·고정 표시는 지워요
                {
                    foreach (string o in new[] { "phr.숨김", "phr.고정" }) { var l = draft.Ints(o); if (l.Remove(slot)) draft.SetInts(o, l); }
                    var now = Order("phr", Enumerable.Range(0, draft.Phr.Length).Where(i => i != slot && !string.IsNullOrWhiteSpace(draft.Phr[i])), true);
                    draft.SetInts("phr.순서", new[] { slot }.Concat(now));
                }
                draft.Phr[slot] = v;
            };
            if (editing) { Change(act, said); return; }
            draft.Refresh(); saved = draft.Copy(); string was = draft.Phr[slot]; var opt = new Dictionary<string, string>(draft.Opt);
            act(); if (!Keep()) return;
            Note(said + ".", delegate
            {
                if (editing) return;
                draft.Refresh(); saved = draft.Copy();
                if (draft.Phr[slot] != v) { Note("그 사이 다른 곳에서 바뀌어서 되돌리지 않았어요.", null); return; }
                draft.Phr[slot] = was; draft.Opt = new Dictionary<string, string>(opt); if (Keep()) Note("되돌렸어요.", null);
            });
        }
        bool Keep()
        {
            bool ok = true;
            try { draft.Save(saved); } catch (Exception e) { ok = false; R.Log("새 퀵 휠 문구 저장 " + e); R.Say("저장하지 못했어요. 다시 해 주세요."); draft = saved.Copy(); }
            saved = draft.Copy(); Rebuild(); return ok;
        }
        // [고른 글로 추가]: 글 쓰던 창으로 잠깐 돌아가 고른 글을 읽어 와요
        void TakeSelection()
        {
            if (!TextOn || box == null) return; PhraseBox mine = box;
            Action<string> put = delegate(string s)
            {
                if (IsDisposed || closing || box != mine) return;
                s = Clean(s); if (s.Length == 0) Note("고른 글이 없어요. 글을 끌어서 고른 뒤 다시 눌러 주세요.", null); else { box.Write(s); dirty = true; }
                if (Hooks) SetForegroundWindow(box.Handle); box.Text2.Focus();
            };
            if (TestSelection != null) { put(TestSelection()); return; }
            if (textBack != IntPtr.Zero) SetForegroundWindow(textBack);
            var wait = new System.Windows.Forms.Timer { Interval = 120 };
            wait.Tick += delegate { wait.Dispose(); if (box != mine || closing) return; try { R.Call(R.T("Typer"), "ReadSelection", put); } catch (Exception e) { Oops(e); } };
            wait.Start();
        }
        float High(Row r) { return r.Head != null ? SecH : r.Edit ? EditH : r.Check >= 0 && r.Sub == null ? 34 : RowH; }
        void ScrollTo(int at)
        {
            if (at < 0) return; float y = rows.Take(at).Sum(r => High(r)), h = High(rows[at]);
            if (y < scroll) scroll = y; else if (y + h > scroll + viewH) scroll = y + h - viewH; dirty = true;
        }
        void DrawEdit(Graphics g, RectangleF b)
        {
            b = RectangleF.Inflate(b, 0, -2); Art.Fill(g, Art.Mix(Art.Card, Art.Skin, .08), b, 10); Art.Edge(g, Art.Skin, 1.4f, RectangleF.Inflate(b, -.7f, -.7f), 10);
            var t = new RectangleF(b.X + 8, b.Y + 8, b.Width - 16, b.Height - 50); Art.Fill(g, Art.Field, t, 8); textR = RectangleF.Inflate(t, -8, -6);
            float y = b.Bottom - 34;
            if (textSlot == NewText) Button(g, new RectangleF(b.X + 8, y, 104, 27), "고른 글로 추가", "txsel", TakeSelection, false);
            else { var d = new RectangleF(b.X + 8, y, 58, 27); if (Hot("txdel")) Art.Fill(g, Art.A(Art.Hex(0xe5484d), .14), d, 8); Art.Text(g, "지우기", 12.5f, true, Art.Hex(Art.Dark ? 0xff7b7b : 0xd23b3b), d, 1); Add(d, "txdel", delegate { DeleteText(); }); }
            Button(g, new RectangleF(b.Right - 128, y, 56, 27), "취소", "txno", CancelText, false); Button(g, new RectangleF(b.Right - 66, y, 58, 27), "저장", "txok", SaveText, true);
        }
        void PlaceBox()
        {
            if (findBox != null) { int hh = findBox.Text2.PreferredHeight; var q = new Rectangle(Left + (int)(findR.X * k), Top + (int)((findR.Y + findR.Height / 2) * k) - hh / 2, (int)(findR.Width * k), hh); if (findBox.Bounds != q) findBox.Bounds = q; }
            if (box == null) return; var r = new Rectangle(Left + (int)(textR.X * k), Top + (int)(textR.Y * k), (int)(textR.Width * k), (int)(textR.Height * k));
            if (box.Bounds != r) box.Bounds = r;
        }

        static readonly string[][] Modes = { new[] { "저장+복사", "1", "capture", "capture", "화면을 끌어 찍고 저장과 복사를 한 번에 해요." }, new[] { "복사만", "2", "copy", "capture_clip", "파일로 남기지 않고 바로 붙여넣게 복사만 해요." }, new[] { "화면에 고정", "3", "pin", "capture_pin", "찍은 화면을 다른 창 위에 띄워 두고 보면서 작업해요." },
            new[] { "글자 뽑기", "4", "ocr", "capture_ocr", "그림이나 PDF 속 글자를 읽어 클립보드에 복사해요." }, new[] { "긴 화면", "6", "tall", "capture_long", "긴 표나 웹 페이지를 내리며 한 장으로 이어 찍어요." }, new[] { "3초 뒤", "T", "timer", "capture_delay", "메뉴를 열어 둘 수 있게 3초 뒤 화면을 찍어요." } };
        static readonly int[] ModeColors = { 0x3b82f6, 0x14a3a3, 0xe0559a, 0x8b6cf0, 0x20a97f, 0xe39a00 };
        static string Ago(DateTime at)
        {
            double m = (DateTime.Now - at).TotalMinutes;
            return m < 1 ? "방금" : m < 60 ? (int)m + "분 전" : m < 1440 && at.Date == DateTime.Today ? (int)(m / 60) + "시간 전" : at.Date == DateTime.Today.AddDays(-1) ? "어제" : (int)Math.Max(1, (DateTime.Today - at.Date).TotalDays) + "일 전";
        }
        List<Row> Captures()
        {
            var list = new List<Row> { new Row { Head = "최근 캡처 · 누르면 붙여넣기", Note = "척척 켠 동안" } };
            foreach (object e in ((IEnumerable)R.Get(R.T("CaptureLog"), "Items")).Cast<object>().Take(4))
            {
                string file = R.Str(e, "File"); bool has = file.Length > 0 && File.Exists(file); var size = (Size)R.Get(e, "Size");
                Bitmap th = has ? Thumb(file) : null;
                list.Add(new Row { Index = list.Count - 1, Title = Ago((DateTime)R.Get(e, "At")), Sub = size.Width + "×" + size.Height + (has ? " · 파일 저장됨" : " · 복사만 · 파일 없음"), Icon = "capture", Color = Art.Hex(0x3b82f6), Thumb = th, Big = th, Off = !has,
                    Detail = has ? Path.GetFileName(file) + "\n누르면 그림 그대로 붙여요" : "파일 없이 복사만 한 캡처라 여기서는 다시 붙일 수 없어요",
                    Do = delegate { if (!has) { R.Say("파일로 저장한 캡처만 다시 붙일 수 있어요."); return; } Leave(); PasteFile(file); },
                    Icon1 = has ? "folder" : null, Side1 = delegate { Leave(); Process.Start("explorer.exe", "/select,\"" + file + "\""); },
                    Icon2 = has ? "pin" : null, Side2 = delegate { Leave(); PinFile(file); } });
            }
            if (list.Count == 1) list.Add(new Row { Title = "아직 찍은 캡처가 없어요", Sub = "찍으면 여기에 최근 4장이 보여요", Color = Art.Sub, Off = true });
            return list;
        }
        Bitmap Thumb(string file)
        {
            lock (thumbs) { Bitmap b; if (thumbs.TryGetValue(file, out b)) return b; thumbs[file] = null; if (thumbs.Count > 24) thumbs.Clear(); }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    Bitmap small; using (Image img = Image.FromFile(file)) small = Shrink(img);
                    lock (thumbs) thumbs[file] = small;
                    BeginInvoke((Action)delegate { if (ListKind == "cap") Rebuild(); });
                }
                catch { }
            });
            return null;
        }
        static Bitmap Shrink(Image img)
        {
            float z = Math.Min(1, Math.Min(260f / img.Width, 150f / img.Height)); var b = new Bitmap(Math.Max(1, (int)(img.Width * z)), Math.Max(1, (int)(img.Height * z)), PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(img, 0, 0, b.Width, b.Height); }
            return b;
        }
        static void PinFile(string file) { using (Image i = Image.FromFile(file)) { var f = (Form)Activator.CreateInstance(R.T("PinForm"), BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, new object[] { new Bitmap(i), Cursor.Position }, null); f.Show(); } }
        void PasteFile(string file)
        {
            object clip; using (Image i = Image.FromFile(file)) clip = R.Call(R.T("SmartClip"), "FromImage", i);
            if (clip == null) { R.Say("그림이 너무 커서 붙이지 못했어요. 폴더에서 열어 주세요."); return; }
            PasteClip(clip);
        }

        object Board() { return R.Get(main, "smartClipboard"); }
        void PasteClip(object clip)
        {
            if (TestType != null) { TestType("clip:" + R.Get(clip, "Kind")); return; }
            object b = Board(); if (b == null) { R.Say("클립보드 기능이 꺼져 있어요."); return; }
            R.Call(b, "TrackTarget");
            R.Say((bool)R.Call(b, "PasteNow", clip) ? "붙였어요. 되돌리려면 Ctrl+Z를 누르세요." : "붙이지 못했어요. 붙일 곳을 한 번 누르고 다시 해 주세요.");
        }
        List<Row> Clips()
        {
            var list = new List<Row>(); object b = Board();
            if (b == null) { list.Add(new Row { Title = "클립보드 기능이 꺼져 있어요", Sub = "설정 › 사용할 기능에서 켜 주세요", Color = Art.Sub, Off = true }); return list; }
            var pins = (Array)R.Get(b, "Pins"); var history = (IList)R.Get(b, "History"); int n = 0;
            for (int i = 0; i < pins.Length; i++)
            {
                object c = pins.GetValue(i); if (c == null) continue; int slot = i;
                if (n == 0) list.Add(new Row { Head = "고정", Note = "판에서 1~9" });
                Row r = ClipRow(c, n++, true); r.Group = "clip"; r.Icon1 = "pin"; r.Side1 = delegate { R.Call(b, "Pin", slot, null); R.Call(b, "RefreshForm"); Rebuild(); }; list.Add(r);
            }
            if (!(bool)R.Get(b, "Recording"))
            {
                list.Add(new Row { Title = "클립보드 기록이 꺼져 있어요", Sub = "누르면 켜요. 켠 뒤 복사한 것부터 쌓여요", Icon = "clip", Color = Art.Hex(0x14a3a3), Detail = "기록은 척척을 켜 둔 동안만 남고, 비밀번호처럼 보이는 글은 가려요.", Do = delegate { R.Call(b, "SetRecording", true); Rebuild(); } });
                return list;
            }
            list.Add(new Row { Head = "최근 복사", Note = "척척 켠 동안" });
            foreach (object c in history.Cast<object>().Take(12).ToArray())
            {
                object item = c; Row r = ClipRow(c, n++, false); bool text = c != null && R.Str(c, "Text").Length > 0 && Kind(c) != 3;
                if (text)
                {
                    r.Icon1 = "pin";
                    r.Side1 = delegate
                    {
                        int free = -1; for (int i = 0; i < pins.Length && free < 0; i++) if (pins.GetValue(i) == null) free = i;
                        if (free < 0) { R.Say("고정 자리가 꽉 찼어요. 하나를 풀고 다시 해 주세요."); return; }
                        if (!(bool)R.Call(R.T("SmartClipboard"), "CanPin", R.Str(item, "Text"))) { R.Say("2,000자가 넘거나 민감해 보이는 글은 고정할 수 없어요."); return; }
                        R.Call(b, "Pin", free, item); R.Call(b, "RefreshForm"); Rebuild();
                    };
                }
                r.Icon2 = "x"; r.Side2 = delegate { history.Remove(item); R.Call(b, "RefreshForm"); Rebuild(); }; list.Add(r);
            }
            if (history.Count == 0) list.Add(new Row { Title = "아직 복사한 것이 없어요", Sub = "Ctrl+C 하면 여기에 쌓여요", Color = Art.Sub, Off = true });
            return list;
        }
        static int Kind(object clip) { return Convert.ToInt32(R.Get(clip, "Kind")); }   // 0 글 · 1 링크 · 2 그림 · 3 가림
        Row ClipRow(object c, int index, bool pin)
        {
            int kind = Kind(c); string t = R.Str(c, "Text").Replace("\r", ""), when = pin ? "" : " · " + Ago((DateTime)R.Get(c, "At")); string[] lines = t.Split('\n');
            var r = new Row { Index = index, Color = Art.Hex(0x14a3a3), Pin = pin, Icon = kind == 1 ? "link" : kind == 2 ? "capture" : kind == 3 ? "lock" : "text" };
            if (kind == 3) { r.Title = "●●●● ●●●●●"; r.Sub = "민감해 보여서 가렸어요" + when; r.Off = true; r.Detail = "민감해 보이는 내용이라 여기에도 보여 주지 않아요."; r.Do = delegate { R.Say("민감해 보여서 여기서는 붙이지 않아요. 클립보드 판에서 확인해 주세요."); }; return r; }
            if (kind == 2)
            {
                r.Title = "그림"; r.Sub = "그림" + when; r.Detail = "누르면 그림 그대로 붙여요"; Bitmap th;
                if (!clipThumbs.TryGetValue(c, out th)) { var bytes = (R.Get(c, "Thumbnail") ?? R.Get(c, "Picture")) as byte[]; try { if (bytes != null) using (var ms = new MemoryStream(bytes)) using (Image i = Image.FromStream(ms)) th = Shrink(i); } catch { } clipThumbs[c] = th; }
                r.Thumb = r.Big = th;
            }
            else { r.Title = (lines.FirstOrDefault(x => x.Trim().Length > 0) ?? "").Trim(); r.Sub = (kind == 1 ? "링크" : lines.Length > 1 ? lines.Length + "줄 · " + t.Length + "자" : t.Length + "자") + when; r.Detail = t.Length > 300 ? t.Substring(0, 300) + "…" : t; }
            r.Do = delegate { Leave(); PasteClip(c); }; return r;
        }

        List<string[]> RunLog()
        {
            if (runLog != null) return runLog; runLog = new List<string[]>();
            try
            {
                string f = Path.Combine((string)R.Get(R.T("Store"), "Dir"), "매크로실행기록.txt");
                if (File.Exists(f)) foreach (string l in File.ReadAllLines(f, Encoding.UTF8).Reverse().Take(2000)) { string[] p = l.Split('\t'); if (p.Length >= 4) runLog.Add(new[] { p[0], (string)R.Call(R.T("Store"), "Unescape", p[1]) }); }
            }
            catch { }
            return runLog;
        }
        internal static string Risk(object m)
        {
            object[] steps = ((IEnumerable)R.Get(m, "Steps")).Cast<object>().Where(s => !(bool)R.Get(s, "Off")).ToArray();
            object end = steps.LastOrDefault(s => !((bool)R.Get(s, "IsKey") && (bool)R.Get(s, "Up")));
            if (end != null && ((bool)R.Get(end, "IsKey") || (bool)R.Get(end, "IsChord")))
            {
                int vk = (int)R.Get(end, "Vk");
                if (vk == 13) return "Enter로 끝나요. 바로 보내지거나 올라갈 수 있어요";
                if (vk == 46) return "Del로 끝나요. 지워질 수 있어요";
                if (vk == 115 && ((uint)R.Get(end, "Modifiers") & 1) != 0) return "Alt+F4로 끝나요. 창이 닫혀요";
            }
            if (steps.Any(s => R.Str(s, "Text").Length > 0)) return "글자를 입력해요. 칸 자리가 다르면 엉뚱한 곳에 써요";
            string mode = R.Get(m, "Mode").ToString(); int count = (int)R.Get(m, "Repeat");
            if (mode == "Toggle" || (mode == "Count" && count == 0)) return "멈출 때까지 되풀이해요";
            if (mode == "Count" && count > 20) return count + "번 되풀이해요";
            string bad = (string)R.Call(R.T("AutoPressSafety"), "Danger", (object)steps.Select(s => R.Str(s, "Word")).Concat(new[] { R.Str(m, "Name") }).ToArray());
            return bad == null ? null : "'" + bad + "' 낱말이 있어요";
        }
        List<Row> Macros()
        {
            var list = new List<Row>(); object[] items = Draft.MacroItems(); string[] nums = (string[])R.Get(R.T("Slots"), "Nums"); object engine = R.Get(main, "macro");
            if ((bool)R.Get(engine, "Playing")) list.Add(new Row { Title = "멈추기", Sub = "지금 매크로가 돌고 있어요", Icon = "stop", Color = Art.Hex(0xe5484d), Do = delegate { Leave(); R.Run("key:macro_stop"); } });
            else if (WorkFix.Left != null) { WorkFix.Stop w = WorkFix.Left; list.Add(new Row { Title = "이어서: " + w.Name, Sub = (w.Step + 1) + "번째 동작부터 · 모두 " + w.Total + "개", Icon = "again", Color = Art.Skin, Detail = "멈춘 곳: " + (w.Step + 1) + ". " + WorkFix.StepText(w, w.Step), Do = delegate { Leave(); WorkFix.Continue(w.Step); } }); }
            var all = Enumerable.Range(0, items.Length).Where(i => ((ICollection)R.Get(items[i], "Steps")).Count > 0).ToList();
            Func<int, string> logName = i => { string v = R.Str(items[i], "Name").Trim(); return v.Length > 0 ? v : "매크로 " + nums[i]; };
            string sort = Sort("mac"); var log = RunLog();
            if (sort == "recent") all = all.OrderBy(i => { int at = log.FindIndex(l => l[1] == logName(i)); return at < 0 ? 100000 : at; }).ToList();
            else if (sort == "used") all = all.OrderByDescending(i => log.Count(l => l[1] == logName(i))).ToList();
            var pins = draft.Ints("mac.고정");
            foreach (int i in Order("mac", all, sort == "slot"))
            {
                list.Add(MacroRow(i, items[i], nums[i], logName(i), pins.Contains(i)));
            }
            if (all.Count == 0) list.Add(new Row { Title = "아직 녹화한 매크로가 없어요", Sub = "아래 [새로 녹화]를 눌러 보세요", Color = Art.Sub, Off = true });
            HiddenRow(list, "mac"); return list;
        }
        Row MacroRow(int i, object m, string no, string logName, bool pin)
        {
                int slot = i; string name = draft.Mac[i].Trim().Length > 0 ? draft.Mac[i].Trim() : "매크로 " + no; object[] steps = ((IEnumerable)R.Get(m, "Steps")).Cast<object>().ToArray(); string app = R.Str(m, "AppName").Trim(), risk = Risk(m), rep = R.Str(m, "RepeatLabel");
                bool gone = app.Length > 0 && (IntPtr)R.Call(R.T("MacroControl"), "FindWindowForApp", app, null) == IntPtr.Zero; bool cf = confirm == i;
                string[] seen = RunLog().FirstOrDefault(l => l[1] == logName); DateTime when; string ago = seen != null && DateTime.TryParse(seen[0], CultureInfo.InvariantCulture, DateTimeStyles.None, out when) ? " · " + Ago(when) : "";
                var d = new StringBuilder(string.Join("\n", steps.Take(4).Select((s, j) => (j + 1) + ". " + R.Call(s, "Describe")).ToArray()));
                if (steps.Length > 4) d.Append("\n… 모두 동작 " + steps.Length + "개");
                if (risk != null) d.Insert(0, "⚠ " + risk + "\n");
                return new Row { Index = i, Group = "mac", Title = name, Key = "M" + no, Icon = "macro", Color = Art.Hex(Pal[(i + 7) % 8]), Badge = risk != null ? "확인" : null, Off = gone, Warn = cf, Pin = pin,
                    Sub = cf ? "한 번 더 누르면 3초 뒤 실행해요" : gone ? app + " 창이 없어요 · 켜면 쓸 수 있어요" : "동작 " + steps.Length + "개 · " + rep + (app.Length > 0 ? " · " + app : "") + ago, Detail = d.ToString(),
                    Do = delegate
                    {
                        if (gone) { R.Say(app + " 창이 없어요. 켠 뒤 다시 눌러 주세요."); return; }
                        if (risk != null && confirm != slot) { confirm = slot; Rebuild(); return; }
                        CountDown(slot, name);
                    } };
        }
        void CountDown(int slot, string name)
        {
            CloseList(); ClosePopup(); countSlot = slot; countName = name; countAt = Now + 3000; timer.Interval = 50; timer.Start(); Render();
        }
        void CountTick()
        {
            if (Now >= countAt)
            {
                int s = countSlot; bool keep = pinned; countSlot = -1;
                if (keep) { dirty = true; } else Quit();
                if (TestRun != null) TestRun("macro:" + s); else R.Run("macro:" + s);
                return;
            }
            Render();
        }

        void NumStart()
        {
            numSource = "copy"; numText = "";
            try { if (TestCursor == null && Clipboard.ContainsText()) { string t = Clipboard.GetText().Trim(); if (t.Length <= 40 && Num.Parse(t) != null) numText = t; } } catch { }
            if (numText.Length == 0) numSource = "";
        }
        internal void NumSet(string source, string text) { numSource = source; numText = (text ?? "").Trim(); if (numText.Length > 40) numText = numText.Substring(0, 40); Rebuild(); }
        void NumFrom(string source)
        {
            if (source == "copy") { NumStart(); if (numSource == "") R.Say("복사한 것 가운데 숫자가 없어요."); Rebuild(); return; }
            if (source == "in") { string v = Ask("숫자 직접 입력", "바꿀 숫자를 적어 주세요. 예: 1,250,000", numText, false); if (v != null) NumSet("in", v); return; }
            R.Call(R.T("Typer"), "ReadSelection", (Action<string>)delegate(string s) { if (IsDisposed || ListKind != "num") return; if (string.IsNullOrWhiteSpace(s)) { R.Say("고른 글자가 없어요. 숫자를 끌어서 고른 뒤 다시 눌러 주세요."); return; } NumSet("sel", s); });
        }
        List<Row> Numbers()
        {
            var list = new List<Row>(); Num v = Num.Parse(numText); bool il = (bool)R.Get(R.T("Money"), "AutoIl");
            foreach (int i in Order("num", Enumerable.Range(0, 6), true))
            {
                bool ok; string t = numText.Length == 0 ? "" : Num.Make(Num.Ids[i], v, il, n => (string)R.Call(R.T("Money"), "MakeForInput", n), out ok); ok = numText.Length > 0 && Works(i, v);
                list.Add(new Row { Index = i, Group = "num", Title = ok ? t : Num.Names[i], Sub = ok ? Num.Names[i] : numText.Length == 0 ? "위에서 숫자를 먼저 골라 주세요" : t, Color = Art.A(Art.Hex(0xc2410c), 1 - i * .12), Off = !ok, Detail = ok ? t + "\n누르면 글 쓰던 자리에 넣어요. 고른 글자가 있으면 바꿔 넣어요" : null,
                    Do = delegate { if (!ok) { R.Say(numText.Length == 0 ? "먼저 위에서 숫자를 골라 주세요." : t); return; } Leave(); Type(t, false); } });
            }
            HiddenRow(list, "num"); return list;
        }
        static bool Works(int i, Num v) { return v != null && !v.Big && (i == 0 || (!v.Neg && v.Dec.Length == 0)); }

        // 목록에서 하나 고른 뒤: 고정이 아니면 휠을 닫아요
        new void Leave() { if (pinned) CloseList(); else Quit(); }
        void Type(string text, bool sentence)
        {
            if (TestType != null) { TestType(text); return; }
            Type mt = R.T("MainForm"); IntPtr to = GetForegroundWindow(); Action<string> put = null;
            if (sentence) put = (Action<string>)Delegate.CreateDelegate(typeof(Action<string>), R.Method(mt, "PasteSentence", new object[] { "" }));
            R.Call(mt, "DeliverWorkText", to, text, true, put); R.Say("넣었어요. 되돌리려면 Ctrl+Z를 누르세요.");
        }

        // ───── 그리기 ─────
        IntPtr dib, dc, bits; Bitmap canvas;
        void Render()
        {
            if (closing || IsDisposed || !IsHandleCreated) return;
            dirty = false;
            if (canvas == null)
            {
                var bi = new BITMAPINFO { size = 40, width = Width, height = -Height, planes = 1, bits = 32 };
                IntPtr screen = GetDC(IntPtr.Zero); dc = CreateCompatibleDC(screen); ReleaseDC(IntPtr.Zero, screen);
                dib = CreateDIBSection(dc, ref bi, 0, out bits, IntPtr.Zero, 0); SelectObject(dc, dib);
                canvas = new Bitmap(Width, Height, Width * 4, PixelFormat.Format32bppPArgb, bits);
            }
            using (Graphics g = Graphics.FromImage(canvas)) { g.Clear(Color.Transparent); g.ScaleTransform(k, k); Paint2(g); }
            var pos = new Point(Left, Top); var size = new Size(Width, Height); var zero = Point.Empty; var blend = new BLEND { alpha = 255, format = 1 };
            UpdateLayeredWindow(Handle, IntPtr.Zero, ref pos, ref size, dc, ref zero, 0, ref blend, 2); PlaceBox();
        }
        internal Bitmap Snapshot() { Render(); return new Bitmap(canvas); }

        void Add(RectangleF r, string key, Action<Point> click) { hits.Add(new Hit { R = r, Key = key, Click = click, Menu = Popup }); }
        bool Hot(string key) { return hot != null && hot.Key == key; }
        void Button(Graphics g, RectangleF r, string text, string key, Action click, bool strong)
        {
            Art.Fill(g, strong ? (Hot(key) ? Art.Mix(Art.Skin, Color.Black, .12) : Art.Skin) : Hot(key) ? Art.Mix(Art.Field, Art.Ink, .1) : Art.Field, r, 8);
            Art.Text(g, text, 12.5f, true, strong ? Color.White : Art.Ink, r, 1); Add(r, key, delegate { click(); });
        }

        void Paint2(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.TextRenderingHint = TextRenderingHint.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            hits.Clear();
            if (countSlot >= 0)
            {
                int left = (int)Math.Ceiling((countAt - Now) / 1000.0); var r = new RectangleF(CX - 190, CY - 26, 380, 52); Art.Panel(g, r, 26);
                Art.Circle(g, Art.Hex(0x5b6cf0), r.X + 27, CY, 15); Art.Text(g, left.ToString(), 16, true, Color.White, new RectangleF(r.X + 12, CY - 15, 30, 30), 1);
                Art.Text(g, "'" + countName + "' " + left + "초 뒤 시작", 14, true, Art.Ink, new RectangleF(r.X + 52, r.Y, 226, 52), 0); Art.Text(g, "Esc 취소", 12.5f, false, Art.Sub, new RectangleF(r.Right - 100, r.Y, 82, 52), 2); return;
            }
            // 목록 자리를 먼저 정해야 빛길을 휠 뒤에 깔 수 있어요
            if (listK >= 0) { PlaceList(); DrawBridge(g); }
            DrawWheel(g);
            if (editing) DrawEditBar(g); else DrawPageBar(g);
            if (listK >= 0) DrawList(g);
            if (dragK >= 0 && Of(dragK) != null)
            {
                Cell c = Of(dragK); float w = Art.Width(g, c.Label, 13, true) + 52; var r = new RectangleF(mouse.X - w / 2, mouse.Y - 19, w, 38); Art.Panel(g, r, 12); Art.Edge(g, Art.Skin, 1.5f, r, 12);
                Art.Circle(g, c.Color, r.X + 20, mouse.Y, 13); Art.Icon(g, c.Icon, r.X + 12, mouse.Y - 8, 16, Color.White, 2.2f); Art.Text(g, c.Label, 13, true, Art.Ink, new RectangleF(r.X + 40, r.Y, w, 38), 0);
            }
            if (Popup) { hits.Clear(); if (finding) DrawFind(g); else if (asking) DrawAsk(g); else if (pickK >= 0) DrawPick(g); else DrawMenu(g); }
        }

        static float Spring(double t)
        {
            if (t <= 0) return 0; if (t >= 1) return 1;
            const double z = .72; double w = 4.8 / z, wd = w * Math.Sqrt(1 - z * z);
            return (float)(1 - Math.Exp(-z * w * t) * (Math.Cos(wd * t) + z * w / wd * Math.Sin(wd * t)));
        }
        static GraphicsPath Slice(float a0, float a1)
        {
            const float gap = 6, rc = 9; var p = new GraphicsPath(); float r0 = Rin + rc, r1 = Rout - rc, h = gap / 2 + rc;
            float d0 = (float)(Math.Asin(h / r0) * 180 / Math.PI), d1 = (float)(Math.Asin(h / r1) * 180 / Math.PI);
            Action<PointF, float, float> corner = (c, s, w) => p.AddArc(c.X - rc, c.Y - rc, rc * 2, rc * 2, s, w);
            p.AddArc(CX - Rout, CY - Rout, Rout * 2, Rout * 2, a0 + d1, a1 - a0 - 2 * d1);
            corner(At(r1, a1 - d1), a1 - d1, 90 + d1); corner(At(r0, a1 - d0), a1 + 90, 90 - d0);
            p.AddArc(CX - Rin, CY - Rin, Rin * 2, Rin * 2, a1 - d0, -(a1 - a0 - 2 * d0));
            corner(At(r0, a0 + d0), a0 + d0 + 180, 90 - d0); corner(At(r1, a0 + d1), a0 - 90, 90 + d1); p.CloseFigure(); return p;
        }
        void DrawWheel(Graphics g)
        {
            for (float d = -4; d < 15; d++) { double a = (Art.Dark ? .45 : .13) / (1 + Math.Exp(1.7 * d / 6)); using (var pen = new Pen(Color.FromArgb((int)(255 * a), 0, 0, 0), 1.05f)) g.DrawEllipse(pen, CX - Disc - d, CY + 3 - Disc - d, (Disc + d) * 2, (Disc + d) * 2); }
            Art.Circle(g, Art.Card, CX, CY, Disc); using (var pen = new Pen(pinned ? Art.Skin : Art.A(Art.Line, .55), pinned ? 1.6f : 1)) g.DrawEllipse(pen, CX - Disc + .5f, CY - Disc + .5f, Disc * 2 - 1, Disc * 2 - 1);
            long t = Now - turnAt;
            for (int i = 0; i < 8; i++)
            {
                float enter = animate ? Spring((t - 60 - i * 32) / 440.0) : 1; if (enter <= 0) continue;
                Cell c = Of(i); float mid = -90 + i * 45, h = Math.Max(0, push[i]); PointF lab = At(120, mid); double fade = Math.Min(1, enter) * (i == dragK ? .35 : 1);
                PointF go = At(6 * push[i] * (c == null ? 0 : 1) - 90 * (1 - enter), mid);
                GraphicsState st = g.Save(); g.TranslateTransform(go.X - CX, go.Y - CY);
                if (editing && animate && dragK < 0) { float wob = (float)(Math.Sin((Now / 1500.0 + (i % 2) * .5) * Math.PI * 2) * .6); g.TranslateTransform(CX, CY); g.RotateTransform(wob); g.TranslateTransform(-CX, -CY); }
                using (GraphicsPath path = Slice(mid - 22.5f, mid + 22.5f))
                {
                    if (c == null)
                    {
                        using (var b = new SolidBrush(Art.A(i == hover ? Art.Mix(Art.Field, Art.Skin, .12) : Art.Field, fade))) g.FillPath(b, path);
                        Dash(g, path, Art.A(Art.Sub, .6 * fade)); Art.Text(g, "+ 추가", 13, false, Art.A(Art.Sub, fade), new RectangleF(lab.X - 45, lab.Y - 10, 90, 20), 1);
                    }
                    else
                    {
                        float rest = Art.Dark ? .16f : .08f, hi = Art.Dark ? .26f : .15f; Color fill = Art.Mix(Art.Card, c.Color, rest + (hi - rest) * h);
                        using (Brush b = Band(fill, Art.Mix(fill, c.Color, Art.Dark ? .85 : .7), (int)(255 * fade))) g.FillPath(b, path);
                        if (editing) Dash(g, path, Art.A(Art.Skin, .55));
                        if (i == pressK && !editing && Now - pressAt > 100)   // 꾹 누르는 동안 바깥 띠가 차오름
                            using (var pen = new Pen(c.Color, 10) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, CX - Rout + 3, CY - Rout + 3, Rout * 2 - 6, Rout * 2 - 6, mid - 19, Math.Max(.5f, 38 * Math.Min(1, (Now - pressAt - 100) / 300f)));
                        float chip = 13 * (i == pressK ? .88f : 1 + .12f * push[i]), y = lab.Y - 12, gl = chip * 16 / 13f;
                        Art.Circle(g, Art.A(c.Color, fade), lab.X, y, chip); Art.Icon(g, c.Icon, lab.X - gl / 2, y - gl / 2, gl, Art.A(Color.White, fade), 2.2f);
                        Art.Text(g, c.Label + (c.Sub != null ? " ›" : ""), 13, c.Sub != null, Art.A(Art.Ink, fade), new RectangleF(lab.X - 46, lab.Y + 2, 92, 20), 1);
                    }
                    if (i == dropK) { using (var b = new SolidBrush(Art.A(Art.Skin, .14))) g.FillPath(b, path); using (var pen = new Pen(Art.Skin, 2.5f)) g.DrawPath(pen, path); }
                }
                g.Restore(st);
            }
            DrawHub(g);
        }
        // 가운데: 쪽 고리(지금 쪽의 띠에 색) + 누르면 할 일. 조각에 올리면 그 조각 이름, 매크로가 도는 동안은 [멈추기]
        void DrawHub(Graphics g)
        {
            bool on = InDisc(mouse, Rin - 6) && !Popup && hot == null && dragK < 0;
            if (playing && !editing)
            {
                Color red = Art.Hex(0xd93a40); Art.Circle(g, on ? Art.Mix(red, Color.White, .1) : red, CX, CY, 51);
                using (var pen = new Pen(Color.FromArgb(90, 255, 255, 255), 3.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, CX - 46, CY - 46, 92, 92, -90, 230);
                Art.Icon(g, "stop", CX - 13, CY - 27, 26, Color.White, 2.2f); Art.Text(g, "멈추기", 13.5f, true, Color.White, new RectangleF(CX - 42, CY + 2, 84, 20), 1); Art.Text(g, "도는 중", 10, false, Color.White, new RectangleF(CX - 38, CY + 20, 76, 16), 1); return;
            }
            Cell c = null; string name, low; bool slice = hover >= 0 && dragK < 0;
            if (slice) { c = Of(hover); name = c == null ? "추가" : c.Label; low = c == null ? "빈 칸이에요" : c.Sub == "phr" ? "골라서 넣기" : c.Sub == "cap" ? "6가지로 찍기" : c.Sub == "clip" ? "골라 붙이기" : c.Sub == "mac" ? "골라 실행" : c.Sub == "num" ? "숫자 바꾸기" : c.Sub == "hl" ? "색·굵기 고르기" : c.Sub == "date" ? "달력에서 고르기" : c.Sub == "memo" ? "적고 꺼내 쓰기" : !string.IsNullOrEmpty(c.Key) ? c.Key : "누르면 실행"; }
            else if (editing) { name = "편집 중"; low = PageName(page); }
            else if (R.Flag(KeyFind, true)) { name = "찾기"; low = PageName(page); }
            else { c = CellFor((string)R.Call(R.T("QuickWheel"), "LoadCenter")); name = c == null ? "척척" : c.Label; low = PageName(page); }
            Color col = c == null ? Art.Skin : c.Color;
            if (on && !editing) Art.Circle(g, Art.Mix(Art.Card, col, Art.Dark ? .2 : .1), CX, CY, 45);
            for (int i = 0; i < Draft.Pages; i++) using (var pen = new Pen(i == page ? col : Art.Line, 4.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pen, CX - 50, CY - 50, 100, 100, -142 + i * 120, 104);
            Art.Circle(g, Art.Mix(Art.Card, col, Art.Dark ? .26 : .16), CX, CY - 14, 14.5f); Art.Icon(g, c == null ? (slice ? "add" : editing ? "edit" : "search") : c.Icon, CX - 9, CY - 23, 18, Art.Dark ? Art.Mix(col, Color.White, .3) : col, 2.2f);
            Art.Text(g, name, 13, true, Art.Ink, new RectangleF(CX - 43, CY + 2, 86, 20), 1); Art.Text(g, low, 10, false, Art.Sub, new RectangleF(CX - 37, CY + 20, 74, 15), 1);
        }
        static void Dash(Graphics g, GraphicsPath p, Color c) { using (var pen = new Pen(c, 1.5f) { DashPattern = new[] { 3.3f, 2.7f } }) g.DrawPath(pen, p); }
        static Brush Band(Color fill, Color band, int alpha)
        {
            const float r = Rout + 2;
            using (var p = new GraphicsPath())
            {
                p.AddEllipse(CX - r, CY - r, r * 2, r * 2); Color a = Color.FromArgb(alpha, band), b = Color.FromArgb(alpha, fill);
                return new PathGradientBrush(p) { CenterPoint = new PointF(CX, CY), InterpolationColors = new ColorBlend { Colors = new[] { a, a, b, b }, Positions = new[] { 0f, 7.6f / r, 8.4f / r, 1f } } };
            }
        }
        void DrawPageBar(Graphics g)
        {
            var r = new RectangleF(CX - 171, CY + Disc + 12, 342, 40); Art.Panel(g, r, 12);
            Action<float, string, string, Action, bool> small = (x, icon, key, act, on) =>
            {
                var b = new RectangleF(x, r.Y + 6, 28, 28); Art.Fill(g, on ? Art.Skin : Hot(key) ? Art.Mix(Art.Field, Art.Ink, .1) : Art.Field, b, 8); Art.Icon(g, icon, b.X + 7, b.Y + 7, 14, on ? Color.White : Art.Ink, 2.4f); Add(b, key, delegate { act(); });
            };
            small(r.X + 7, "left", "prev", delegate { Flip(-1); }, false); small(r.X + 205, "right", "next", delegate { Flip(1); }, false);
            small(r.X + 239, "edit", "edit", EnterEdit, false);
            small(r.X + 273, "pin", "pin", delegate { pinned = !pinned; dirty = true; R.Say(pinned ? "퀵 휠을 화면에 고정했어요. 가운데를 끌면 옮겨져요." : "고정을 풀었어요."); }, pinned); small(r.X + 307, "x", "close", TryClose, false);
            var n = new RectangleF(r.X + 40, r.Y + 6, 160, 28); if (Hot("name")) Art.Fill(g, Art.Field, n, 8);
            string s = (page + 1) + "/" + Draft.Pages + " " + PageName(page); Art.Text(g, s, 13, true, Art.Ink, new RectangleF(n.X + 4, n.Y, n.Width - 8, 28), 1); Add(n, "name", delegate { RenamePage(); });
        }
        void DrawEditBar(Graphics g)
        {
            var r = new RectangleF(CX - 222, CY + Disc + 10, 444, 62); Art.Panel(g, r, 13); Art.Edge(g, Art.Skin, 1.2f, r, 13);
            Art.Icon(g, "edit", r.X + 13, r.Y + 14, 13, Art.Skin, 2.4f); Art.Text(g, "편집 중", 13, true, Art.Skin, new RectangleF(r.X + 31, r.Y + 8, 60, 26), 0);
            Art.Text(g, undo.Count == 0 ? "바꾼 것 없음" : "바꾼 것 " + undo.Count + "개", 12, false, Art.Sub, new RectangleF(r.X + 84, r.Y + 8, 100, 26), 0);
            Button(g, new RectangleF(r.X + 186, r.Y + 8, 56, 26), "기본값", "e0", Reset, false); Button(g, new RectangleF(r.X + 248, r.Y + 8, 68, 26), "되돌리기", "e1", Undo, false);
            Button(g, new RectangleF(r.X + 322, r.Y + 8, 52, 26), "취소", "e2", CancelEdit, false); Button(g, new RectangleF(r.X + 380, r.Y + 8, 54, 26), "저장", "e3", SaveEdit, true);
            Art.Text(g, "조각을 누르면 기능 바꾸기 · 끌면 자리 바꾸기 · 다 되면 [저장]", 12, false, Art.Sub, new RectangleF(r.X + 14, r.Y + 37, r.Width - 24, 20), 0);
        }

        // 빛길: 조각에서 목록까지 이어지는 여유 구역. 이 위에서는 목록이 안 닫히고, 벗어나면 0.4초 동안 흐려져요
        void DrawBridge(Graphics g)
        {
            float x = listLeft ? listR.Right - 2 : listR.Left + 2, t = listR.Top + 16, b = listR.Bottom - 16, mid = -90 + listK * 45;
            PointF p = At(Rout - 22, mid - 19), q = At(Rout - 22, mid + 19); if (listLeft) { PointF s = p; p = q; q = s; }
            if (bridge != null) bridge.Dispose(); bridge = new GraphicsPath(); float m1 = (p.X + x) / 2, m2 = (q.X + x) / 2;
            bridge.AddBezier(p, new PointF(m1, p.Y), new PointF(m1, t), new PointF(x, t)); bridge.AddLine(x, t, x, b); bridge.AddBezier(new PointF(x, b), new PointF(m2, b), new PointF(m2, q.Y), q); bridge.CloseFigure();
            double show = closeAt > 0 ? Math.Max(0, (closeAt - Now) / (double)CloseDelay) : animate ? Math.Min(1, (Now - listAt) / 160.0) : 1; if (show <= 0) return;
            Color c = Of(listK).Color; float from = listLeft ? Math.Max(p.X, q.X) : Math.Min(p.X, q.X); float dir = listLeft ? -1 : 1;
            var box = RectangleF.FromLTRB(Math.Min(from, x) - 2, 0, Math.Max(from, x) + 2, H);
            Color c0 = Art.A(c, .06 * show), c1 = Art.A(c, (Art.Dark ? .55 : .42) * show);
            using (var br = new LinearGradientBrush(box, listLeft ? c1 : c0, listLeft ? c0 : c1, 0f)) g.FillPath(br, bridge);
            for (int i = 1; i <= 4; i++) using (var pen = new Pen(Art.A(c, .05 * show), i * 3f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, bridge);   // 가장자리를 번지게
            if (!animate) return;
            double cyc = (Now - listAt) / 1500.0; if (cyc > 3) return;   // 빛은 세 번만 흘러요(계속 그리지 않게)
            double f = cyc % 1; f = f * f * (3 - 2 * f); float len = Math.Abs(x - from) + 80, sx = from + dir * (float)(f * len) - dir * 80;
            var beam = new RectangleF(Math.Min(sx, sx + dir * 70), 0, 70, H); GraphicsState st = g.Save(); g.SetClip(bridge, CombineMode.Intersect);
            using (var br = new LinearGradientBrush(RectangleF.Inflate(beam, 1, 0), Color.Transparent, Color.Transparent, 0f) { InterpolationColors = new ColorBlend { Colors = new[] { Color.FromArgb(0, 255, 255, 255), Color.FromArgb((int)((Art.Dark ? 70 : 170) * show), 255, 255, 255), Color.FromArgb(0, 255, 255, 255) }, Positions = new[] { 0f, .5f, 1f } } }) g.FillRectangle(br, beam);
            g.Restore(st);
        }

        const float RowH = 42, SecH = 22, EditH = 142;
        float RowsHeight() { return rows.Sum(r => High(r)); }
        float Above() { string s = ListKind; return s == "cap" ? 30 + 2 * 60 + 24 : s == "num" ? 30 + 32 + 38 : s == "phr" || s == "memo" ? 68 : s == "date" ? 34 + 29 + 17 + 6 * DayH + 6 + (span ? 4 : 5) * 26 + 2 : s == "hl" ? 34 + 70 + 38 + 28 + 31 + 32 + 36 : 32; }
        const float DetailH = 78;
        void PlaceList()
        {
            RectangleF v = Visible2(); float free = Math.Min(560, v.Height) - Above() - DetailH - 58, view = viewH = Math.Min(Math.Min(RowsHeight(), RowH * 6 + SecH), Math.Max(TextOn ? EditH : RowH * 2, free));
            scrollMax = Math.Max(0, RowsHeight() - view); scroll = Math.Max(0, Math.Min(scrollMax, scroll));
            float h = Above() + view + DetailH + 58, mid = (float)((-90 + listK * 45) * Math.PI / 180), y = CY + 120 * (float)Math.Sin(mid) - h / 2; y = Math.Max(v.Top, Math.Min(v.Bottom - h, y));
            float right = CX + Rout + ListGap, left = CX - Rout - ListGap - ListW; bool wantLeft = listK > 4;   // 왼쪽 반 조각은 왼쪽에
            listLeft = wantLeft ? left >= v.Left || right + ListW > v.Right : right + ListW > v.Right && left >= v.Left;
            listR = new RectangleF(listLeft ? left : Math.Min(right, Math.Max(CX, v.Right - ListW)), y, ListW, h);
        }
        void DrawList(Graphics g)
        {
            string kind = ListKind; if (kind == null) return; Cell cell = Of(listK); RectangleF r = listR; float x = r.X + 8, w = r.Width - 16, y = r.Y + 8;
            float z = animate ? Math.Min(1, Spring((Now - listAt) / 300.0)) : 1; GraphicsState st = g.Save(); if (z < 1) g.TranslateTransform((listLeft ? 14 : -14) * (1 - z), 0);
            Art.Panel(g, r, 14); hits.Add(new Hit { R = r, Key = "list", Menu = false });
            Art.Circle(g, cell.Color, x + 11, y + 11, 5); Art.Text(g, cell.Label, 13, true, Art.Ink, new RectangleF(x + 22, y, 90, 22), 0);
            string[][] sorts = kind == "phr" ? new[] { new[] { "mine", "내 순서" }, new[] { "used", "많이 쓴 순" } } : kind == "mac" ? new[] { new[] { "recent", "최근" }, new[] { "slot", "내 순서" }, new[] { "used", "많이" } } : kind == "date" ? new[] { new[] { "one", "하루" }, new[] { "span", "기간" } } : null;
            if (sorts != null)
            {
                float sx = x + w - 4; foreach (string[] s in sorts.Reverse()) { string v = s[0]; float sw = Art.Width(g, s[1], 11.5f, true) + 14; sx -= sw; var b = new RectangleF(sx, y + 1, sw, 20); bool on = Sort(kind) == v; if (on || Hot("s" + v)) Art.Fill(g, Art.Field, b, 6); Art.Text(g, s[1], 11.5f, on, on ? Art.Ink : Art.Sub, b, 1); Add(b, "s" + v, delegate { SetSort(kind, v); }); }
            }
            else Art.Text(g, kind == "cap" ? "누르면 바로 찍어요" : kind == "num" ? "누르면 바꿔 넣어요" : kind == "hl" ? "바꾸면 바로 기억해요" : kind == "memo" ? "누르면 쓰던 자리에 넣어요" : "누르면 붙여 넣어요", 11.5f, false, Art.Sub, new RectangleF(x + 100, y, w - 106, 22), 2);
            y = r.Y + 34;
            if (kind == "phr") { Button(g, new RectangleF(x, y, w, 28), "+ 새 문구 추가", "add", delegate { BeginText(NewText, ""); }, false); y += 34; }
            if (kind == "memo") { Button(g, new RectangleF(x, y, w / 2 - 3, 28), "+ 메모 적기", "madd", delegate { BeginText(NewText, ""); }, true); Button(g, new RectangleF(x + w / 2 + 3, y, w / 2 - 3, 28), "고른 글 담기", "msel", MemoSelection, false); y += 34; }
            if (kind == "date") { DrawDate(g, x, y, w); y = r.Y + Above(); }
            if (kind == "hl") { DrawHl(g, x, y, w); y = r.Y + Above(); }
            if (kind == "cap")
            {
                List<int> modes = Slots2("cap", 6);
                for (int at = 0; at < 6; at++)
                {
                    int i = modes[at], n = i; string[] m = Modes[i]; var b = new RectangleF(x + (at % 3) * (w + 4) / 3, y + (at / 3) * 60, (w - 8) / 3, 56); string key = "t" + i;
                    Art.Fill(g, Hot(key) ? Art.Mix(Art.Field, Art.Hex(ModeColors[i]), .16) : Art.Field, b, 10); Art.Circle(g, Art.Hex(ModeColors[i]), b.X + b.Width / 2, b.Y + 20, 13); Art.Icon(g, m[2], b.X + b.Width / 2 - 8, b.Y + 12, 16, Color.White, 2.2f);
                    Art.Text(g, m[0], 12, i == 0, Art.Ink, new RectangleF(b.X, b.Y + 35, b.Width, 18), 1); Art.Text(g, m[1], 10.5f, false, Art.Sub, new RectangleF(b.Right - 18, b.Y + 3, 12, 14), 1);
                    Add(b, key, delegate { Shoot(n); }); Hit th = hits[hits.Count - 1]; th.Group = "cap"; th.Id = n; th.Hover = delegate { over = new Row { Detail = m[4] }; }; if (IsUp("cap", n)) Art.Edge(g, Art.Skin, 1.8f, b, 10);
                }
                Art.Text(g, "찍는 화면에서 W = 창 하나 · Enter = 전체 화면", 11.5f, false, Art.Sub, new RectangleF(x + 6, y + 118, w - 8, 22), 0); y += 144;
            }
            if (kind == "num")
            {
                string[][] src = { new[] { "sel", "선택한 글자" }, new[] { "copy", "복사한 숫자" }, new[] { "in", "직접 입력" } };
                for (int i = 0; i < 3; i++) { string v = src[i][0]; var b = new RectangleF(x + i * (w + 4) / 3, y, (w - 8) / 3, 26); bool on = numSource == v; Art.Fill(g, on ? Art.A(Art.Skin, .16) : Hot("n" + v) ? Art.Mix(Art.Field, Art.Ink, .08) : Art.Field, b, 8); if (on) Art.Edge(g, Art.Skin, 1.2f, b, 8); Art.Text(g, src[i][1], 11.5f, on, on ? Art.Skin : Art.Ink, b, 1); Add(b, "n" + v, delegate { NumFrom(v); }); }
                var box = new RectangleF(x, y + 32, w, 30); Art.Fill(g, Art.Card, box, 8); Art.Edge(g, Hot("nbox") ? Art.Skin : Art.Line, 1.2f, box, 8);
                Art.Text(g, numText.Length == 0 ? "여기를 눌러 숫자를 적어 주세요" : numText, numText.Length == 0 ? 12 : 14, numText.Length > 0, numText.Length == 0 ? Art.Sub : Art.Ink, new RectangleF(box.X + 10, box.Y, box.Width - 36, 30), 0); Art.Icon(g, "edit", box.Right - 22, box.Y + 9, 12, Art.Sub, 2.2f); Add(box, "nbox", delegate { NumFrom("in"); }); y += 68;
            }
            // 줄
            float bottom = r.Bottom - 50 - DetailH, view = bottom - y; GraphicsState clip = g.Save(); g.SetClip(new RectangleF(r.X, y, r.Width, view), CombineMode.Intersect); float ry = y - scroll; int num = 0;
            foreach (Row row in rows)
            {
                Row q = row; float rh = High(q); bool seen = ry + rh > y + 4 && ry < bottom - 4; if (q.Head == null && q.Index >= 0) num++;
                if (seen)
                {
                    var b = new RectangleF(x, ry, w, rh);
                    if (q.Head != null) { Art.Text(g, q.Head, 11.5f, true, Art.Sub, new RectangleF(x + 6, ry, w, rh), 0); Art.Text(g, q.Note, 11.5f, q.Do != null, q.Do != null ? Art.Skin : Art.Sub, new RectangleF(x, ry, w - 6, rh), 2); if (q.Do != null) Add(b, "h" + rows.IndexOf(q), delegate { q.Do(); }); }
                    else if (q.Edit) DrawEdit(g, b);
                    else DrawRow(g, q, b, "r" + rows.IndexOf(q), kind == "mac" ? q.Key : num <= 8 && q.Index >= 0 && kind != "cap" && kind != "memo" ? num.ToString() : "", kind);
                }
                ry += rh;
            }
            g.Restore(clip);
            if (scrollMax > 0) { float th = view * view / (view + scrollMax), ty = y + (view - th) * scroll / scrollMax; Art.Fill(g, Art.A(Art.Sub, .5), new RectangleF(r.Right - 6, ty, 3, th), 1.5f); }
            // 자세히 칸
            var full = new RectangleF(x, r.Bottom - 46 - DetailH, w, DetailH - 6); using (var pen = new Pen(Art.Line, 1)) g.DrawLine(pen, x, full.Y - 2, x + w, full.Y - 2);
            if (note != null)
            {
                float bw = noteUndo != null ? 78 : 0; Art.Text(g, note, 12.5f, true, Art.Ink, new RectangleF(full.X + 6, full.Y + 8, full.Width - bw - 14, 40), 3);
                if (noteUndo != null) Button(g, new RectangleF(full.Right - 74, full.Y + 4, 72, 27), "되돌리기", "txundo", delegate { Action a = noteUndo; noteUntil = 0; note = null; noteUndo = null; if (a != null) a(); }, false);
            }
            else if (TextOn && kind == "memo") Art.Text(g, "Enter를 누르면 저장돼요.\nEsc 취소", 12, false, Art.Sub, new RectangleF(full.X + 6, full.Y + 3, full.Width - 12, full.Height), 3);
            else if (TextOn) Art.Text(g, (textSlot == NewText ? "자주 쓰는 글을 적어 주세요.\n" : "글을 고친 뒤 [저장]을 눌러 주세요.\n") + "Ctrl+Enter 저장 · Esc 취소", 12, false, Art.Sub, new RectangleF(full.X + 6, full.Y + 3, full.Width - 12, full.Height), 3);
            else if (over != null && over.Detail != null)
            {
                float tx = full.X + 6, tw = full.Width - 12;
                if (over.Big != null) { float s = Math.Min(116f / over.Big.Width, (full.Height - 8) / over.Big.Height); var ir = new RectangleF(full.Right - over.Big.Width * s - 4, full.Y + 4, over.Big.Width * s, over.Big.Height * s); g.DrawImage(over.Big, ir); using (var pen = new Pen(Art.Line)) g.DrawRectangle(pen, ir.X, ir.Y, ir.Width, ir.Height); tw -= ir.Width + 8; }
                Art.Text(g, over.Detail, kind == "num" ? 13 : 12, false, over.Detail.StartsWith("⚠") ? Art.Hex(Art.Dark ? 0xf5b041 : 0xa85a00) : Art.Ink, new RectangleF(tx, full.Y + 3, tw, full.Height - 4), 3);
            }
            else Art.Text(g, kind == "date" ? (span ? spanFrom == null ? "시작하는 날을 먼저 눌러 주세요" : Days.Text(spanFrom.Value) + " 부터\n이제 끝나는 날을 눌러 주세요" : "날짜를 누르면 쓰던 자리에 들어가요\n아래 칸은 꾹 눌러 끌면 순서가 바뀌어요") : kind == "hl" ? "조각을 바로 누르면 이 모양으로 켜져요\n끝낼 때는 Esc를 눌러요" : "줄에 올리면 자세한 내용이 보여요\n꾹 눌러 끌면 순서가 바뀌어요", 12, false, Art.Sub, new RectangleF(full.X + 6, full.Y + 3, full.Width - 12, full.Height), 3);
            // 맨 아래 단추
            var f = new RectangleF(x, r.Bottom - 40, w, 32); var half = new RectangleF(f.X, f.Y, f.Width / 2 - 3, f.Height); var other = new RectangleF(f.X + f.Width / 2 + 3, f.Y, f.Width / 2 - 3, f.Height); string id = cell.Id;
            switch (kind)
            {
                case "date": Button(g, half, "날짜 모양", "f1", delegate { ShapeMenu(Point.Round(mouse)); }, false); Button(g, other, "날짜 계산기", "f2", delegate { Go("key:date_calc"); }, false); break;
                case "hl": Button(g, f, "형광펜 설정 열기", "f1", delegate { Leave(); R.Call(main, "HighlightSettings"); }, false); break;
                case "memo": Button(g, half, "지난 메모 찾기", "f1", delegate { Find(true); }, false); Button(g, other, "메모 창 열기", "f2", delegate { Go(id); }, false); break;
                case "phr": Button(g, f, "전체 목록 창 열기 (검색)", "f1", delegate { Go(id); }, false); break;
                case "clip": Button(g, f, "클립보드 판 열기 (검색·편집)", "f1", delegate { Go(id); }, false); break;
                case "cap": Button(g, half, "캡처 기록 열기", "f1", delegate { Leave(); OpenHistory(); }, false); Button(g, other, "폴더 열기", "f2", delegate { Leave(); OpenFolder(); }, false); break;
                case "mac": Button(g, half, "● 새로 녹화", "f1", delegate { Leave(); if (TestRun != null) TestRun("key:macro_rec"); else R.Run("key:macro_rec"); }, false); Button(g, other, "매크로 화면 열기", "f2", delegate { Leave(); R.Call(main, "ShowMain"); if (R.Get(main, "dash") != null) R.Call(main, "DashShowTab", 4); else ((TabControl)R.Get(main, "tabs")).SelectedIndex = 4; }, false); break;
                default: Button(g, half, "금액 넣는 창", "f1", delegate { Leave(); R.Call(main, "OpenMoneyInput", GetForegroundWindow(), null); }, false); Button(g, other, "모양 설정", "f2", delegate { Leave(); R.Call(main, "MoneySettings"); }, false); break;
            }
            g.Restore(st);
        }
        static void OpenHistory() { Type t = R.T("CaptureHistoryForm"); var f = R.Get(t, "Current") as Form; if (f == null || f.IsDisposed) f = (Form)Activator.CreateInstance(t, true); f.Show(); f.Activate(); }
        static void OpenFolder() { string d = (string)R.Call(R.T("CaptureForm"), "CaptureDir"); if (Directory.Exists(d)) Process.Start("explorer.exe", "\"" + d + "\""); else R.Say("아직 캡처 폴더가 없어요. 한 번 찍으면 생겨요."); }
        void Shoot(int i) { if (editing) { R.Say("편집 중이라 찍지 않아요. [저장]이나 [취소]를 먼저 눌러 주세요."); return; } Go("key:" + Modes[i][3]); }
        void DrawRow(Graphics g, Row q, RectangleF b, string key, string tail, string kind)
        {
            bool on = kind == "find" ? q.Sel : hot != null && (hot.Key == key || hot.Key == key + "a" || hot.Key == key + "b" || hot.Key == key + "c"); double fade = q.Off ? .5 : 1; bool lift = q.Group != null && IsUp(q.Group, q.Index); if (Lifting && !lift) on = false; float low = q.Check >= 0 && q.Sub == null ? 34 : RowH; RectangleF full = b; b = new RectangleF(b.X, b.Y - (RowH - low) / 2, b.Width, RowH);
            if (q.Warn) { Art.Fill(g, Art.A(Art.Hex(0xe39a00), .18), RectangleF.Inflate(b, 0, -1), 9); Art.Edge(g, Art.Hex(0xe39a00), 1.2f, RectangleF.Inflate(b, -1, -2), 9); } else if (lift) { Art.Fill(g, Art.Mix(Art.Card, Art.Skin, .2), RectangleF.Inflate(full, 0, -1), 9); Art.Edge(g, Art.Skin, 1.6f, RectangleF.Inflate(full, -1, -2), 9); } else if (on) Art.Fill(g, Art.Field, RectangleF.Inflate(full, 0, -1), 9);
            float tx = b.X + 24;
            if (q.Thumb != null) { float s = Math.Max(48f / q.Thumb.Width, 32f / q.Thumb.Height); GraphicsState st = g.Save(); var tr = new RectangleF(b.X + 6, b.Y + 5, 48, 32); using (var p = Art.Round(tr, 5)) g.SetClip(p, CombineMode.Intersect); g.DrawImage(q.Thumb, tr.X + (48 - q.Thumb.Width * s) / 2, tr.Y, q.Thumb.Width * s, q.Thumb.Height * s); g.Restore(st); Art.Edge(g, Art.Line, 1, tr, 5); tx = b.X + 62; }
            else if (q.Icon != null) { Art.Circle(g, Art.A(q.Color, fade), b.X + 21, b.Y + 21, 13); Art.Icon(g, q.Icon, b.X + 13, b.Y + 13, 16, Color.White, 2.2f); tx = b.X + 42; }
            else if (q.Check < 0) Art.Circle(g, Art.A(q.Color, fade), b.X + 12, b.Y + 21, 4);
            else { var c = new RectangleF(b.X + 8, b.Y + 13, 16, 16); if (q.Check == 1) { Art.Fill(g, Art.Skin, c, 4); Art.Icon(g, "check", c.X + 2, c.Y + 2, 12, Color.White, 3f); } else Art.Edge(g, Hot(key + "c") ? Art.Skin : Art.Sub, 1.6f, c, 4); tx = b.X + 32; }
            float right = b.Right - 8, sideW = 0;
            Add(full, key, delegate(Point p) { if (editing && q.Index >= 0 && (kind == "phr" || kind == "mac" || kind == "num")) RowMenu(q, p); else if (editing) R.Say("편집 중이라 실행하지 않아요."); else if (q.Do != null) q.Do(); });
            Hit h = hits[hits.Count - 1]; h.Right = delegate(Point p) { RowMenu(q, p); }; if (q.Index >= 0 && !editing && (kind == "phr" || kind == "mac" || kind == "num")) h.Hold = h.Right; h.Group = kind == "find" ? null : q.Group; h.Id = q.Index; h.Hover = delegate { over = q; }; if (q.Mark != null) Add(new RectangleF(b.X, full.Y, 30, full.Height), key + "c", delegate { q.Mark(); });
            if ((on || q.Always) && (q.Icon1 != null || q.Icon2 != null))
                foreach (string[] s in new[] { new[] { q.Icon2, "b" }, new[] { q.Icon1, "a" } }) { if (s[0] == null) continue; var c = new RectangleF(right - 24, b.Y + 9, 24, 24); right -= 26; sideW += 26; string kk = key + s[1]; if (Hot(kk)) Art.Fill(g, Art.Mix(Art.Field, Art.Ink, .14), c, 6); Art.Icon(g, s[0], c.X + 5, c.Y + 5, 14, q.Pin && s[0] == "pin" || q.Lit && s[0] == "bell" ? Art.Skin : on && q.Always ? Art.Ink : Art.Sub, 2.2f); Action act = s[1] == "a" ? q.Side1 : q.Side2; Add(c, kk, delegate { act(); }); }
            if ((!on || q.Always || kind == "find") && !string.IsNullOrEmpty(tail)) { float w = Math.Max(20, Art.Width(g, tail, 11, false) + 10); var c = new RectangleF(right - w, b.Y + 12, w, 18); Art.Fill(g, Art.Field, c, 5); Art.Text(g, tail, 11, false, Art.Sub, c, 1); right -= w + 6; }
            float avail = right - tx - 2, extra = (q.Badge != null ? 38 : 0) + (q.Pin ? 16 : 0), nw = Math.Min(avail - extra, Art.Width(g, q.Title, 13, true) + 3);
            if (q.Check >= 0) { var tr = new RectangleF(tx, q.Sub == null ? b.Y + 11 : b.Y + 3, avail, 20); Art.Text(g, q.Title, 13, false, q.Check == 1 ? Art.Sub : Art.Ink, tr, 0); if (q.Check == 1) using (var pen = new Pen(Art.Sub, 1)) g.DrawLine(pen, tx, tr.Y + 10.5f, tx + nw - 3, tr.Y + 10.5f); if (q.Sub != null) Art.Text(g, q.Sub, 11.5f, false, Art.Skin, new RectangleF(tx, b.Y + 21, avail, 17), 0); return; }
            Art.Text(g, q.Title, 13, true, Art.A(Art.Ink, fade), new RectangleF(tx, b.Y + 3, nw, 20), 0); float ex = tx + nw + 4;
            if (q.Badge != null) { var c = new RectangleF(ex, b.Y + 5, 32, 16); Art.Fill(g, Art.A(Art.Hex(0xe39a00), .2), c, 5); Art.Text(g, q.Badge, 10.5f, true, Art.Hex(Art.Dark ? 0xf5b041 : 0xa85a00), c, 1); ex += 36; }
            if (q.Pin) Art.Icon(g, "pin", ex, b.Y + 7, 12, Art.Skin, 2.4f);
            Art.Text(g, q.Sub, 11.5f, false, q.Warn ? Art.Hex(Art.Dark ? 0xf5b041 : 0xa85a00) : Art.A(Art.Sub, q.Off ? .8 : 1), new RectangleF(tx, b.Y + 21, avail, 17), 0);
        }

        void DrawMenu(Graphics g)
        {
            float w = 250, h = 34 + menu.Sum(m => m == null ? 9f : 30f); RectangleF v = Visible2(); popR = new RectangleF(Math.Max(v.Left, Math.Min(menuAt.X, v.Right - w)), Math.Max(v.Top, Math.Min(menuAt.Y, v.Bottom - h)), w, h);
            Art.Panel(g, popR, 11); Art.Text(g, menuTitle, 11.5f, false, Art.Sub, new RectangleF(popR.X + 14, popR.Y + 5, w - 24, 20), 0); float y = popR.Y + 28; int i = 0;
            foreach (MenuRow row in menu)
            {
                MenuRow m = row; if (m == null) { using (var pen = new Pen(Art.Line)) g.DrawLine(pen, popR.X + 8, y + 4, popR.Right - 8, y + 4); y += 9; continue; }
                var b = new RectangleF(popR.X + 5, y, w - 10, 30); string key = "m" + i++; if (Hot(key) && !m.Off) Art.Fill(g, Art.Field, b, 7);
                Art.Text(g, m.Text, 13, false, m.Off ? Art.A(Art.Sub, .6) : m.Red ? Art.Hex(Art.Dark ? 0xff7b7b : 0xd23b3b) : Art.Ink, new RectangleF(b.X + 9, y, w - 20, 30), 0); Art.Text(g, m.Note, 11, false, Art.A(Art.Sub, .9), new RectangleF(b.X, y, b.Width - 9, 30), 2);
                Add(b, key, delegate { if (m.Off) return; ClosePopup(); m.Do(); }); y += 30;
            }
        }
        void DrawPick(Graphics g)
        {
            var list = catalog.Where(c => c.Id != draft.Cells[page * 8 + pickK]).ToList(); Cell now = Of(pickK); const float cw = 72, ch = 62; int lines = (list.Count + 3) / 4; float w = 304, view = Math.Min(lines, 5) * ch; pickMax = Math.Max(0, lines * ch - view); pickScroll = Math.Max(0, Math.Min(pickMax, pickScroll));
            float h = 32 + view + (now != null ? 38 : 4) + 24; RectangleF v = Visible2(); float mid = (float)((-90 + pickK * 45) * Math.PI / 180), y = Math.Max(v.Top, Math.Min(v.Bottom - h, CY + 120 * (float)Math.Sin(mid) - h / 2));
            float x = CX + Rout + ListGap; if (x + w > v.Right && CX - Rout - ListGap - w >= v.Left) x = CX - Rout - ListGap - w; x = Math.Min(x, v.Right - w); popR = new RectangleF(x, y, w, h); Art.Panel(g, popR, 13);
            Art.Text(g, now != null ? "'" + now.Label + "' 칸을 무엇으로 바꿀까요?" : "이 칸에 무엇을 넣을까요?", 12, true, Art.Ink, new RectangleF(x + 12, y + 6, w - 20, 22), 0);
            GraphicsState st = g.Save(); g.SetClip(new RectangleF(x, y + 30, w, view), CombineMode.Intersect);
            for (int i = 0; i < list.Count; i++)
            {
                Cell c = list[i]; float cy = y + 30 + (i / 4) * ch - pickScroll; if (cy < y + 30 - 6 || cy + ch > y + 30 + view + 6) continue;
                var b = new RectangleF(x + 8 + (i % 4) * cw, cy, cw, ch - 2); string key = "p" + i; if (Hot(key)) Art.Fill(g, Art.Field, b, 9);
                Art.Circle(g, c.Color, b.X + cw / 2, cy + 21, 14); Art.Icon(g, c.Icon, b.X + cw / 2 - 8.5f, cy + 12.5f, 17, Color.White, 2.2f); Art.Text(g, c.Label, 11.5f, false, Art.Ink, new RectangleF(b.X + 1, cy + 38, cw - 2, 18), 1);
                int at = Array.IndexOf(draft.Cells, c.Id); if (at >= 0) { var t = new RectangleF(b.Right - 30, cy + 2, 28, 14); Art.Fill(g, Art.Field, t, 5); Art.Text(g, at / 8 == page ? "이 쪽" : (at / 8 + 1) + "쪽", 9.5f, false, Art.Sub, t, 1); }
                Add(b, key, delegate { Put(pickK, c); });
            }
            g.Restore(st); if (pickMax > 0) { float th = view * view / (view + pickMax); Art.Fill(g, Art.A(Art.Sub, .5), new RectangleF(popR.Right - 6, y + 30 + (view - th) * pickScroll / pickMax, 3, th), 1.5f); }
            float by = y + 34 + view; int s = pickK;
            if (now != null) { Button(g, new RectangleF(x + 8, by, w - 16, 30), "이 조각 빼기", "pout", delegate { ClosePopup(); Change(delegate { draft.Cells[page * 8 + s] = null; }, "'" + now.Label + "' 조각을 뺐어요"); }, false); by += 34; }
            Art.Text(g, "쪽 표시가 있는 기능을 고르면 두 칸이 서로 바뀌어요", 11, false, Art.Sub, new RectangleF(x, by, w, 20), 1);
        }
        void DrawAsk(Graphics g)
        {
            popR = new RectangleF(CX - 170, CY - 62, 340, 124); Art.Panel(g, popR, 14); Art.Text(g, "저장할까요?", 15, true, Art.Ink, new RectangleF(popR.X + 18, popR.Y + 12, 300, 24), 0);
            Art.Text(g, "바꾼 것 " + undo.Count + "개가 있어요. 저장하지 않으면 처음대로 돌아가요.", 12, false, Art.Sub, new RectangleF(popR.X + 18, popR.Y + 38, 306, 36), 3);
            Button(g, new RectangleF(popR.X + 18, popR.Y + 80, 92, 30), "계속 고치기", "a1", ClosePopup, false); Button(g, new RectangleF(popR.X + 118, popR.Y + 80, 108, 30), "저장 안 함", "a2", delegate { CancelEdit(); Quit(); }, false); Button(g, new RectangleF(popR.X + 234, popR.Y + 80, 88, 30), "저장", "a3", delegate { SaveEdit(); if (!editing) Quit(); }, true);
        }

        // ───── 키·휠·바깥 누르기 (떠 있는 동안만 듣고, 닫히면 바로 풀어요) ─────
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        static HookProc keyProc, mouseProc; IntPtr keyHook, mouseHook;
        void Hook()
        {
            keyProc = OnKey; mouseProc = OnWheel; IntPtr m = GetModuleHandle(null);
            keyHook = SetWindowsHookEx(13, keyProc, m, 0); mouseHook = SetWindowsHookEx(14, mouseProc, m, 0);
        }
        void Unhook() { if (keyHook != IntPtr.Zero) UnhookWindowsHookEx(keyHook); if (mouseHook != IntPtr.Zero) UnhookWindowsHookEx(mouseHook); keyHook = mouseHook = IntPtr.Zero; }
        void Later(Action a) { try { BeginInvoke((Action)delegate { try { if (!closing) a(); } catch (Exception e) { Oops(e); } }); } catch { } }
        IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            try
            {
                int msg = w.ToInt32();
                if (code >= 0 && !modal && !closing && (msg == 0x100 || msg == 0x104))
                {
                    int vk = Marshal.ReadInt32(l); bool mod = Down(0x11) || Down(0x12) || Down(0x5B) || Down(0x5C), ctrl = Down(0x11) && !Down(0x12);
                    if (WantsKey(vk, mod, ctrl)) { Later(delegate { Key(vk); }); return (IntPtr)1; }
                }
            }
            catch { }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        internal bool WantsKey(int vk, bool mod, bool ctrl)
        {
            if (finding) return vk == 0x1B && !mod;
            if (TextOn) return vk == 0x1B && !mod && box != null && GetForegroundWindow() == box.Handle;   // 글 쓰는 동안 키는 글 쓰는 칸으로
            if (vk == 0x1B && !mod) return countSlot >= 0 || !pinned || listK >= 0 || Popup || editing;
            if (vk == 0x5A && ctrl) return editing && undo.Count > 0;
            if (mod || listK < 0 || editing || Popup || countSlot >= 0) return false;
            return (vk >= 0x31 && vk <= 0x38 && ListKind != "date" && ListKind != "hl" && ListKind != "memo") || (ListKind == "cap" && vk == 0x54);
        }
        internal void Key(int vk)
        {
            if (vk == 0x1B)
            {
                if (Lifting) CancelLift(); else if (TextOn) CancelText(); else if (countSlot >= 0) TryClose(); else if (Popup) ClosePopup(); else if (confirm >= 0) { confirm = -1; Rebuild(); } else if (pinned && listK >= 0) CloseList(); else TryClose();
                return;
            }
            if (vk == 0x5A) { Undo(); return; }
            string kind = ListKind;
            if (kind == "cap") { string c = ((char)vk).ToString(); int m = Array.FindIndex(Modes, x => x[1] == c); if (m >= 0) Shoot(m); return; }
            Row r = rows.Where(x => x.Head == null && x.Index >= 0).Skip(vk - 0x31).FirstOrDefault(); if (r == null || r.Do == null) return;
            if (kind == "mac" && r.Badge != null) { confirm = r.Index; Rebuild(); return; }   // 위험해 보이는 매크로는 숫자키로 돌리지 않아요
            r.Do();
        }
        IntPtr OnWheel(int code, IntPtr w, IntPtr l)
        {
            try
            {
                int msg = w.ToInt32();
                if (code >= 0 && !modal && !closing && (msg == 0x20A || msg == 0x201 || msg == 0x204))
                {
                    var at = new Point(Marshal.ReadInt32(l), Marshal.ReadInt32(l, 4)); PointF p = Local(at); bool mine = Mine(p);
                    if (msg == 0x20A) { int d = Marshal.ReadInt32(l, 8) >> 16; if (mine && !(TextOn && textR.Contains(p))) { Later(delegate { Wheel(p, d); }); return (IntPtr)1; } }
                    else if (!mine && !pinned && countSlot < 0)
                    {
                        uint pid; GetWindowThreadProcessId(WindowFromPoint(at), out pid);
                        if (!editing || pid != Process.GetCurrentProcess().Id) Later(delegate { outside = true; try { TryClose(); } finally { outside = false; } });   // 편집 중 [되돌리기] 알림을 누를 때는 닫지 않아요
                    }
                }
            }
            catch { }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }
        long flipAt;
        internal void Wheel(PointF p, int delta)
        {
            if (countSlot >= 0) return;
            if (pickK >= 0 && !asking) { pickScroll = Math.Max(0, Math.Min(pickMax, pickScroll - Math.Sign(delta) * 62)); dirty = true; return; }
            if (finding) { findTop = Math.Max(0, Math.Min(Math.Max(0, found.Count - FindRows), findTop - Math.Sign(delta))); findSel = Math.Max(findTop, Math.Min(findTop + FindRows - 1, findSel)); dirty = true; return; }
            if (Popup || TextOn) return;
            if (listK >= 0 && listR.Contains(p) && ListKind == "date") { Turn(delta < 0 ? 1 : -1); return; }
            if (listK >= 0 && listR.Contains(p) && ListKind == "hl") { if (hot != null && (hot.Key == "hw" || hot.Key == "ho")) HlWheel(Math.Sign(delta)); return; }
            if (listK >= 0 && listR.Contains(p)) { scroll = Math.Max(0, Math.Min(scrollMax, scroll - Math.Sign(delta) * RowH)); dirty = true; return; }
            if (Now - flipAt < 180) return; flipAt = Now; Flip(delta < 0 ? 1 : -1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                closing = true; timer.Dispose(); Unhook(); if (box != null) box.Dispose(); box = null; if (findBox != null) findBox.Dispose(); findBox = null; if (bridge != null) bridge.Dispose(); if (canvas != null) canvas.Dispose(); canvas = null;
                foreach (Bitmap b in clipThumbs.Values) if (b != null) b.Dispose();
                if (dc != IntPtr.Zero) DeleteDC(dc); if (dib != IntPtr.Zero) DeleteObject(dib); dc = dib = IntPtr.Zero;
            }
            base.Dispose(disposing);
        }

        // 시험에서 쓰는 창구
        internal Point ScreenOf(int slice) { PointF p = At(120, -90 + slice * 45); return new Point(Left + (int)(p.X * k), Top + (int)(p.Y * k)); }
        internal Point ScreenOf(string key) { Hit h = hits.LastOrDefault(x => x.Key == key); if (h == null) return Point.Empty; return new Point(Left + (int)((h.R.X + h.R.Width / 2) * k), Top + (int)((h.R.Y + h.R.Height / 2) * k)); }
        internal Point ScreenAt(float x, float y) { return new Point(Left + (int)(x * k), Top + (int)(y * k)); }
        internal string State() { return "쪽" + (page + 1) + " 편집" + (editing ? 1 : 0) + " 바꿈" + undo.Count + " 목록=" + (ListKind ?? "-") + " 줄" + rows.Count(r => r.Head == null) + " 고르기" + pickK + " 메뉴" + (menu == null ? 0 : menu.Count) + " 묻기" + (asking ? 1 : 0) + " 끌기" + dragK + " 세기" + countSlot; }
        internal string[] Cells { get { return draft.Cells; } }
        internal PhraseBox Box { get { return box ?? findBox; } }
        internal string FoundText { get { return finding ? string.Join(" / ", found.Select(r => r.Key + ":" + r.Title).ToArray()) : null; } }
        internal string OverText { get { return over == null ? null : over.Detail; } }
        internal string NoteText { get { return note; } }
        internal string RowText() { return string.Join(" / ", rows.Select(r => r.Head != null ? "[" + r.Head + "]" : r.Title + " (" + r.Sub + ")").ToArray()); }
        internal RectangleF ListBounds { get { return listR; } }
        internal bool Safe { get { return safe; } }

        [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int size, width, height; public short planes, bits; public int comp, image, xp, yp, used, imp, color; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct BLEND { public byte op, flags, alpha, format; }
        [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref Point pos, ref Size size, IntPtr src, ref Point from, int key, ref BLEND blend, int flags);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, int usage, out IntPtr bits, IntPtr sec, int off);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int f);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
        static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc f, IntPtr mod, int thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string n);
    }
}
