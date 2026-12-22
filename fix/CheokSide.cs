// 퀵 휠 옆 칸 더하기: 날짜(달력·기간) · 형광펜(색·굵기·진하기) · 빠른 메모(줄 목록) · 꾹 눌러 순서 바꾸기. CheokWheel.cs 의 나머지 반쪽이에요. C# 5.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CheokFix
{
    // 날짜 셈: 자주 쓰는 날과 기간
    internal static class Days
    {
        internal static readonly string[] One = { "오늘", "내일", "어제", "모레", "이번 주 월", "이번 주 금", "다음 주 월", "다음 주 금", "이번 달 1일", "이번 달 말일", "지난달 말일", "다음 달 말일", "작년 오늘", "내년 오늘", "올해 말", "내년 초", "올해 초", "작년 초", "작년 말", "내년 말" };
        internal static readonly string[] Span = { "이번 주", "지난주", "다음 주", "앞으로 7일", "이번 달", "지난달", "다음 달", "앞으로 30일", "올해", "작년", "내년", "1일~오늘", "연초~오늘", "작년초~오늘", "오늘~월말", "오늘~연말" };
        static DateTime Monday(DateTime t) { return t.AddDays(-(((int)t.DayOfWeek + 6) % 7)); }
        static DateTime First(DateTime t, int months) { return new DateTime(t.Year, t.Month, 1).AddMonths(months); }
        internal static DateTime Of(int i, DateTime t)
        {
            switch (i)
            {
                case 1: return t.AddDays(1); case 2: return t.AddDays(-1); case 3: return t.AddDays(2);
                case 4: return Monday(t); case 5: return Monday(t).AddDays(4); case 6: return Monday(t).AddDays(7); case 7: return Monday(t).AddDays(11);
                case 8: return First(t, 0); case 9: return First(t, 1).AddDays(-1); case 10: return First(t, 0).AddDays(-1); case 11: return First(t, 2).AddDays(-1);
                case 12: return t.AddYears(-1); case 13: return t.AddYears(1); case 14: return new DateTime(t.Year, 12, 31); case 15: return new DateTime(t.Year + 1, 1, 1);
                case 16: return new DateTime(t.Year, 1, 1); case 17: return new DateTime(t.Year - 1, 1, 1); case 18: return new DateTime(t.Year - 1, 12, 31); case 19: return new DateTime(t.Year + 1, 12, 31);
            }
            return t;
        }
        internal static DateTime[] SpanOf(int i, DateTime t)
        {
            switch (i)
            {
                case 0: return new[] { Monday(t), Monday(t).AddDays(4) }; case 1: return new[] { Monday(t).AddDays(-7), Monday(t).AddDays(-3) }; case 2: return new[] { Monday(t).AddDays(7), Monday(t).AddDays(11) };
                case 3: return new[] { t, t.AddDays(6) }; case 4: return new[] { First(t, 0), First(t, 1).AddDays(-1) }; case 5: return new[] { First(t, -1), First(t, 0).AddDays(-1) }; case 6: return new[] { First(t, 1), First(t, 2).AddDays(-1) };
                case 7: return new[] { t, t.AddDays(29) }; case 8: case 9: case 10: { int y = t.Year + (i == 8 ? 0 : i == 9 ? -1 : 1); return new[] { new DateTime(y, 1, 1), new DateTime(y, 12, 31) }; }
                case 12: return new[] { new DateTime(t.Year, 1, 1), t }; case 13: return new[] { new DateTime(t.Year - 1, 1, 1), t }; case 14: return new[] { t, First(t, 1).AddDays(-1) }; case 15: return new[] { t, new DateTime(t.Year, 12, 31) };
            }
            return new[] { First(t, 0), t };
        }
        internal const string Key = "날짜모양", Def = "yyyy. M. d.";
        internal static readonly string[] Shapes = { Def, "yyyy. M. d.(ddd)", "yyyy년 M월 d일", "yyyy-MM-dd", "yyyy.MM.dd", "M월 d일(ddd)", "M/d" };
        internal static string Text(DateTime d, string shape) { try { return d.ToString(shape.Length == 1 ? "%" + shape : shape, new CultureInfo("ko-KR")); } catch { return d.ToString(Def); } }
        internal static string Text(DateTime d) { return Text(d, R.Setting(Key, Def)); }
        internal static string Text(DateTime a, DateTime b) { if (b < a) { DateTime c = a; a = b; b = c; } return Text(a) + " ~ " + Text(b); }
        internal static string Far(DateTime d, DateTime t) { int n = (d - t).Days; return n == 0 ? "오늘" : n > 0 ? n + "일 뒤" : -n + "일 전"; }
    }

    internal sealed partial class WheelWindow
    {
        // ───── 꾹 눌러 순서 바꾸기 (줄·칸 모두) ─────
        string liftKind; int liftId = -1; List<int> liftOrder, liftWas; Hit liftHit; bool liftMoved;
        internal bool Lifting { get { return liftKind != null; } }
        bool IsUp(string kind, int id) { return liftKind == kind && liftId == id; }
        // 칸(캡처·날짜·색) 차례: 끄는 중이면 그 차례, 아니면 저장한 차례
        List<int> Slots2(string kind, int n)
        {
            if (liftKind == kind) return liftOrder;
            var v = draft.Ints(kind + ".순서").Where(i => i >= 0 && i < n).ToList(); return v.Concat(Enumerable.Range(0, n).Except(v)).ToList();
        }
        static int CountOf(string kind) { return kind == "cap" ? 6 : kind == "hl" ? 5 : kind == "date" ? Days.One.Length : kind == "span" ? Days.Span.Length : 0; }
        void StartLift(Hit h)
        {
            int n = CountOf(h.Group); liftWas = n > 0 ? Slots2(h.Group, n) : rows.Where(r => r.Group == h.Group).Select(r => r.Index).ToList();
            liftOrder = new List<int>(liftWas); liftKind = h.Group; liftId = h.Id; liftHit = h; liftMoved = false; confirm = -1; dirty = true;
        }
        void EndLift() { liftKind = null; liftId = -1; liftHit = null; dirty = true; }
        void CancelLift() { liftOrder = liftWas; Arrange(); EndLift(); Rebuild(); }
        void LiftTick(PointF p, Point cur)
        {
            closeAt = 0; if (!liftMoved) { if (!Far(cur)) return; liftMoved = true; }
            bool grid = CountOf(liftKind) > 0; var mine = hits.Where(h => h.Group == liftKind).ToList(); if (mine.Count == 0) return;
            if (!grid && scrollMax > 0)   // 끝에 가까이 끌면 목록이 천천히 움직여요
            {
                float top = listR.Y + Above(), bottom = top + viewH; int d = p.Y < top + 18 ? -1 : p.Y > bottom - 18 ? 1 : 0;
                float to = Math.Max(0, Math.Min(scrollMax, scroll + d * 5)); if (to != scroll) { scroll = to; dirty = true; }
            }
            PointF q = grid ? p : new PointF(mine[0].R.X + 30, Math.Max(mine.Min(h => h.R.Top) + 1, Math.Min(mine.Max(h => h.R.Bottom) - 1, p.Y)));
            Hit t = mine.FirstOrDefault(h => h.Id != liftId && h.R.Contains(q)); if (t == null) return;
            int a = liftOrder.IndexOf(liftId), b = liftOrder.IndexOf(t.Id); if (a < 0 || b < 0) return;
            if (!grid)
            {
                float mid = t.R.Y + t.R.Height / 2; if (b > a ? q.Y < mid : q.Y > mid) return;
                if (liftKind != "clip") { Row x = rows.FirstOrDefault(r => r.Group == liftKind && r.Index == liftId), y = rows.FirstOrDefault(r => r.Group == liftKind && r.Index == t.Id); if (x == null || y == null || x.Pin != y.Pin) return; }   // 맨 위에 고정한 것끼리, 아닌 것끼리
            }
            liftOrder = new List<int>(liftOrder); liftOrder.RemoveAt(a); liftOrder.Insert(b, liftId); if (!grid) Arrange(); dirty = true;
        }
        void Arrange()
        {
            if (CountOf(liftKind) > 0) return;
            var at = new List<int>(); for (int i = 0; i < rows.Count; i++) if (rows[i].Group == liftKind) at.Add(i);
            var by = at.Select(i => rows[i]).ToDictionary(r => r.Index); if (at.Count != liftOrder.Count) return;
            for (int i = 0; i < at.Count; i++) rows[at[i]] = by[liftOrder[i]];
        }
        void DropLift(Point p)
        {
            string kind = liftKind; Hit h = liftHit; bool moved = liftMoved; List<int> to = liftOrder, was = liftWas; EndLift();
            if (!moved) { Rebuild(); if (h.Hold != null) h.Hold(p); else if (editing && h.Click != null) h.Click(p); return; }   // 제자리에서 떼면 예전처럼 메뉴
            if (to.SequenceEqual(was)) return;
            if (kind == "clip") { MovePins(to); return; }
            if (kind == "memo") { MemoChange("순서를 바꿨어요.", a => { var pos = was.OrderBy(x => x).ToList(); var old = a.ToArray(); for (int i = 0; i < pos.Count; i++) a[pos[i]] = old[to[i]]; }); return; }
            Action act = delegate { draft.SetInts(kind + ".순서", to); if (kind == "phr") draft.Opt["phr.정렬"] = "mine"; if (kind == "mac") draft.Opt["mac.정렬"] = "slot"; };
            if (editing) { Change(act, "순서를 바꿨어요"); return; }
            draft.Refresh(); saved = draft.Copy(); var opt = new Dictionary<string, string>(draft.Opt); act(); if (!Keep()) return;
            Note("순서를 바꿨어요.", delegate { if (editing) return; draft.Refresh(); saved = draft.Copy(); draft.Opt = new Dictionary<string, string>(opt); if (Keep()) Note("되돌렸어요.", null); });
        }
        // 고정한 클립보드는 판의 1~9 자리도 함께 바뀌어요
        void MovePins(List<int> to)
        {
            object b = Board(); if (b == null) return; var pins = (Array)R.Get(b, "Pins"); var at = Enumerable.Range(0, pins.Length).Where(i => pins.GetValue(i) != null).ToList(); if (at.Count != to.Count) { Rebuild(); return; }
            object[] was = at.Select(i => pins.GetValue(i)).ToArray(), now = to.Select(i => was[i]).ToArray();
            Action<object[]> put = v => { for (int i = 0; i < at.Count; i++) pins.SetValue(v[i], at[i]); R.Call(b, "Pin", at[0], v[0]); R.Call(b, "RefreshForm"); Rebuild(); };
            put(now); Note("고정 순서를 바꿨어요.", delegate { if (!at.Select(i => pins.GetValue(i) == null ? null : R.Str(pins.GetValue(i), "Text")).SequenceEqual(now.Select(c => R.Str(c, "Text")))) { Note("그 사이 고정이 바뀌어서 되돌리지 않았어요.", null); return; } put(was); Note("되돌렸어요.", null); });
        }
        // 끌 수 있는 작은 칸 하나
        void Chip(Graphics g, RectangleF b, string text, string key, string group, int id, float px, Action click, Action over2)
        {
            bool up = IsUp(group, id); Art.Fill(g, up ? Art.Mix(Art.Card, Art.Skin, .2) : Hot(key) ? Art.Mix(Art.Field, Art.Ink, .1) : Art.Field, b, 7); if (up) Art.Edge(g, Art.Skin, 1.5f, b, 7);
            Art.Text(g, text, px, false, Art.Ink, b, 1); Add(b, key, delegate { click(); }); Hit h = hits[hits.Count - 1]; h.Group = group; h.Id = id; h.Hover = over2;
        }
        bool Busy2() { if (!editing) return false; R.Say("편집 중이라 실행하지 않아요."); return true; }

        // ───── 날짜 ─────
        internal static DateTime? TestToday; static DateTime Today2 { get { return TestToday ?? DateTime.Today; } }
        DateTime month; bool span; DateTime? spanFrom; HashSet<DateTime> holidays;
        void DateStart()
        {
            month = new DateTime(Today2.Year, Today2.Month, 1); span = false; spanFrom = null;
            try { holidays = new HashSet<DateTime>(((IEnumerable<DateTime>)R.Call(R.T("WorkCalculations"), "Holidays")).Select(d => d.Date)); } catch (Exception e) { holidays = new HashSet<DateTime>(); R.Log("새 퀵 휠 공휴일 " + e.Message); }
        }
        static readonly string[] Fixed = { "1-1", "3-1", "5-5", "6-6", "8-15", "10-3", "10-9", "12-25" };
        bool Holiday(DateTime d) { return Fixed.Contains(d.Month + "-" + d.Day) || (holidays != null && holidays.Contains(d.Date)); }
        void Turn(int months) { DateTime m; try { m = month.AddMonths(months); } catch { return; } if (m.Year < 1900 || m.Year > 2999) return; month = m; over = null; dirty = true; }
        void PutDay(DateTime d)
        {
            if (Busy2()) return;
            if (!span) { Leave(); Type(Days.Text(d), false); return; }
            if (spanFrom == null) { spanFrom = d; over = new Row { Detail = Days.Text(d) + " 부터\n이제 끝나는 날을 눌러 주세요" }; dirty = true; return; }
            DateTime a = spanFrom.Value; Leave(); Type(Days.Text(a, d), false);
        }
        void SayDay(DateTime d)
        {
            string s; if (span && spanFrom == d) { over = new Row { Detail = Days.Text(d) + " 부터\n이제 끝나는 날을 눌러 주세요" }; return; }
            if (span && spanFrom != null) { DateTime a = spanFrom.Value; s = Days.Text(a, d) + "\n" + (Math.Abs((d - a).Days) + 1) + "일 동안 · 누르면 바로 들어가요"; }
            else s = Days.Text(d) + (span ? " 부터" : "") + "\n" + d.ToString("dddd", new CultureInfo("ko-KR")) + " · " + Days.Far(d, Today2) + (Holiday(d) ? " · 공휴일" : "");
            over = new Row { Detail = s };
        }
        const float DayH = 23;
        void DrawDate(Graphics g, float x, float y, float w)
        {
            Action<float, string, string, int> nav = (bx, t, key, m) => Button(g, new RectangleF(bx, y, 26, 25), t, key, delegate { Turn(m); }, false);
            nav(x, "«", "dyb", -12); nav(x + 30, "‹", "dmb", -1); nav(x + w - 56, "›", "dmn", 1); nav(x + w - 26, "»", "dyn", 12);
            var mr = new RectangleF(x + 60, y, w - 120, 25); if (Hot("dnow")) Art.Fill(g, Art.Field, mr, 7); Art.Text(g, month.Year + "년 " + month.Month + "월", 13.5f, true, Art.Ink, mr, 1); Add(mr, "dnow", delegate { month = new DateTime(Today2.Year, Today2.Month, 1); dirty = true; }); hits[hits.Count - 1].Hover = delegate { over = new Row { Detail = "누르면 이번 달로 돌아와요\n« » 는 한 해씩 넘겨요" }; };
            y += 29; float cw = w / 7; Color red = Art.Hex(Art.Dark ? 0xff8585 : 0xd0433c), blue = Art.Hex(Art.Dark ? 0x7fb2ff : 0x2f6fd0);
            for (int i = 0; i < 7; i++) Art.Text(g, "일월화수목금토".Substring(i, 1), 11, false, i == 0 ? red : i == 6 ? blue : Art.Sub, new RectangleF(x + i * cw, y, cw, 16), 1);
            y += 17; DateTime from = month.AddDays(-(int)month.DayOfWeek), today = Today2; DateTime? hotDay = null;
            if (hot != null && hot.Key.StartsWith("d2")) { DateTime h; if (DateTime.TryParseExact(hot.Key.Substring(2), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out h)) hotDay = h; }
            for (int i = 0; i < 42; i++)
            {
                DateTime d = from.AddDays(i); var b = new RectangleF(x + (i % 7) * cw, y + (i / 7) * DayH, cw, DayH); string key = "d2" + d.ToString("yyyyMMdd", CultureInfo.InvariantCulture); bool other = d.Month != month.Month;
                if (span && spanFrom != null) { DateTime a = spanFrom.Value, e = hotDay ?? a; if (e < a) { DateTime c = a; a = e; e = c; } if (d >= a && d <= e) { using (var br = new SolidBrush(Art.A(Art.Skin, .2))) g.FillRectangle(br, b.X, b.Y + 1.5f, b.Width, b.Height - 3); } }
                var pill = new RectangleF(b.X + cw / 2 - 14, b.Y + 1, 28, DayH - 2); bool now = d == today, start = span && spanFrom == d;
                if (now) Art.Fill(g, Art.Skin, pill, 8); else if (Hot(key)) Art.Fill(g, Art.Mix(Art.Field, Art.Skin, .25), pill, 8); if (start) Art.Edge(g, now ? Art.Ink : Art.Skin, 1.8f, pill, 8);
                Color ink = now ? Color.White : i % 7 == 0 || Holiday(d) ? red : i % 7 == 6 ? blue : Art.Ink; Art.Text(g, d.Day.ToString(), 13, now || start, other && !now ? Art.A(ink, .45) : ink, b, 1);
                Add(b, key, delegate { PutDay(d); }); hits[hits.Count - 1].Hover = delegate { SayDay(d); };
            }
            y += 6 * DayH + 6; string kind = span ? "span" : "date"; string[] names = span ? Days.Span : Days.One; List<int> order = Slots2(kind, names.Length); int cols = 4; float gap = 4, bw = (w - gap * (cols - 1)) / cols;
            for (int i = 0; i < order.Count; i++)
            {
                int n = order[i]; DateTime t = Today2; var b = new RectangleF(x + (i % cols) * (bw + gap), y + (i / cols) * 26, bw, 23);
                if (span) { DateTime[] v = Days.SpanOf(n, t); Chip(g, b, names[n], "q" + n, kind, n, names[n].Length > 6 ? 10.5f : 11.5f, delegate { if (Busy2()) return; Leave(); Type(Days.Text(v[0], v[1]), false); }, delegate { over = new Row { Detail = Days.Text(v[0], v[1]) + "\n" + ((v[1] - v[0]).Days + 1) + "일 동안" + (n < 3 ? " · 월요일부터 금요일까지" : "") }; }); }
                else { DateTime d = Days.Of(n, t); Chip(g, b, names[n], "q" + n, kind, n, names[n].Length > 6 ? 10.5f : 11.5f, delegate { PutDay(d); }, delegate { SayDay(d); }); }
            }
        }
        void ShapeMenu(Point p)
        {
            string now = R.Setting(Days.Key, Days.Def); var list = Days.Shapes.ToList(); if (!list.Contains(now)) list.Insert(0, now); DateTime t = Today2;
            ShowMenu(p, "날짜가 들어가는 모양", list.Select(s => new MenuRow { Text = Days.Text(t, s), Note = s == now ? "지금" : "", Do = delegate { Put2(Days.Key, s); Note("모양을 바꿨어요: " + Days.Text(t, s), delegate { Put2(Days.Key, now); Note("되돌렸어요.", null); }); } }).ToList());
        }
        // 설정 창이 열려 있어도 바로 저장돼요
        static void Put2(params string[] kv)
        {
            Action write = delegate { var v = new Dictionary<string, string>(); for (int i = 0; i + 1 < kv.Length; i += 2) v[kv[i]] = kv[i + 1]; R.Call(R.T("Store"), "SetMany", v); };
            R.Call(R.T("SettingsDraft"), "Outside", write);
        }

        // ───── 형광펜 ─────
        static readonly string[] HlNames = { "노랑", "연두", "분홍", "하늘", "빨강" }; static readonly string[][] HlSets = { new[] { "가는 밑줄", "8", "60" }, new[] { "보통", "18", "41" }, new[] { "두껍고 옅게", "40", "30" } };
        int hlC, hlW, hlO;
        static int IntSetting(string key, int def, int lo, int hi) { int v; return int.TryParse(R.Setting(key, ""), out v) ? Math.Max(lo, Math.Min(hi, v)) : def; }
        void HlStart() { hlC = IntSetting("형광펜색", 0, 0, 4); hlW = IntSetting("형광펜굵기", 18, 4, 60); hlO = IntSetting("형광펜진하기", 41, 15, 90); }
        void HlSave() { try { Put2("형광펜색", hlC.ToString(), "형광펜굵기", hlW.ToString(), "형광펜진하기", hlO.ToString()); } catch (Exception e) { Oops(e); } dirty = true; }
        static Color HlColor(int i) { return ((Color[])R.Get(R.T("HighlightForm"), "Colors"))[i]; }
        void DrawHl(Graphics g, float x, float y, float w)
        {
            var pv = new RectangleF(x, y, w, 62); Art.Fill(g, Color.White, pv, 9); Art.Edge(g, Art.Line, 1, pv, 9);
            Art.Text(g, "공사금액 1,250,000원", 14, false, Color.FromArgb(29, 36, 48), new RectangleF(x + 14, y, w - 20, 62), 0);
            GraphicsState st = g.Save(); using (var p = Art.Round(pv, 9)) g.SetClip(p, CombineMode.Intersect); using (var pen = new Pen(Color.FromArgb(Math.Max(20, hlO * 255 / 100), HlColor(hlC)), hlW)) g.DrawLine(pen, x + 10, y + 31, x + 168, y + 31); g.Restore(st);
            Art.Text(g, HlNames[hlC], 11.5f, true, Color.FromArgb(93, 104, 118), new RectangleF(x + w - 80, y + 4, 70, 18), 2);
            y += 70; List<int> order = Slots2("hl", 5);
            for (int i = 0; i < 5; i++)
            {
                int n = order[i]; var b = new RectangleF(x + i * w / 5, y, w / 5, 34); float cx = b.X + b.Width / 2, cy = y + 17; string key = "c" + n; bool on = n == hlC;
                Art.Circle(g, HlColor(n), cx, cy, Hot(key) ? 13.5f : 12.5f); using (var pen = new Pen(on || IsUp("hl", n) ? Art.Ink : Art.A(Art.Sub, .4), on || IsUp("hl", n) ? 2.4f : 1)) g.DrawEllipse(pen, cx - 15, cy - 15, 30, 30);
                Add(b, key, delegate { hlC = n; HlSave(); }); Hit h = hits[hits.Count - 1]; h.Group = "hl"; h.Id = n; h.Hover = delegate { over = new Row { Detail = HlNames[n] + "\n꾹 눌러 끌면 색 순서가 바뀌어요" }; };
            }
            y += 38; Slider(g, x, y, w, "굵기", hlW, 4, 60, "", "hw", v => hlW = v); y += 28; Slider(g, x, y, w, "진하기", hlO, 15, 90, "%", "ho", v => hlO = v); y += 31;
            for (int i = 0; i < 3; i++) { string[] s = HlSets[i]; int ww = int.Parse(s[1]), oo = int.Parse(s[2]); var b = new RectangleF(x + i * (w + 4) / 3, y, (w - 8) / 3, 26); bool on = hlW == ww && hlO == oo; Art.Fill(g, on ? Art.A(Art.Skin, .16) : Hot("hs" + i) ? Art.Mix(Art.Field, Art.Ink, .08) : Art.Field, b, 8); if (on) Art.Edge(g, Art.Skin, 1.2f, b, 8); Art.Text(g, s[0], 11.5f, on, on ? Art.Skin : Art.Ink, b, 1); Add(b, "hs" + i, delegate { hlW = ww; hlO = oo; HlSave(); }); }
            y += 32; Button(g, new RectangleF(x, y, w, 32), "이대로 형광펜 켜기", "hgo", delegate { if (!Busy2()) Go("key:highlight"); }, true);
        }
        void Slider(Graphics g, float x, float y, float w, string name, int v, int lo, int hi, string unit, string key, Action<int> set)
        {
            float a = x + 56, b = x + w - 48; var r = new RectangleF(a - 8, y, b - a + 16, 26); Art.Text(g, name, 12.5f, false, Art.Ink, new RectangleF(x + 4, y, 52, 26), 0); Art.Text(g, v + unit, 12.5f, true, Art.Ink, new RectangleF(b + 8, y, 38, 26), 2);
            float at = a + (b - a) * (v - lo) / (hi - lo); Art.Fill(g, Art.Mix(Art.Field, Art.Ink, .12), new RectangleF(a, y + 11, b - a, 4), 2); Art.Fill(g, Art.Skin, new RectangleF(a, y + 11, Math.Max(4, at - a), 4), 2);
            bool on = Hot(key) || (pressed != null && pressed.Key == key); Art.Circle(g, Art.Skin, at, y + 13, on ? 9 : 7.5f); Art.Circle(g, Color.White, at, y + 13, 3);
            Add(r, key, null); Hit h = hits[hits.Count - 1]; h.Drag = delegate(PointF p) { set(Math.Max(lo, Math.Min(hi, (int)Math.Round(lo + (p.X - a) * (hi - lo) / (b - a))))); dirty = true; }; h.Hover = delegate { over = new Row { Detail = name + "\n끌거나, 올려놓고 마우스 휠을 돌려요" }; };
        }
        void HlWheel(int d) { if (hot.Key == "hw") hlW = Math.Max(4, Math.Min(60, hlW + d * 2)); else hlO = Math.Max(15, Math.Min(90, hlO + d * 5)); HlSave(); }

        // ───── 빠른 메모: 메모\yyyy-MM-dd.txt 의 한 줄이 메모 하나. 끝낸 줄은 앞에 '✓ ', 다음 날로 옮긴 줄은 '→ ' ─────
        const string Done = "✓ ", Moved = "→ ";
        static string MemoFile(DateTime d) { return Path.Combine("메모", d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".txt"); }
        static List<string> MemoLines(DateTime d) { return ((string[])R.Call(R.T("Store"), "ReadLines", MemoFile(d))).ToList(); }
        static bool Marked(string s) { return s.StartsWith(Done) || s.StartsWith(Moved); }
        static string Bare(string s) { return (Marked(s) ? s.Substring(2) : s).Trim(); }
        static string DayName(DateTime d) { return d == Today2 ? "오늘" : d == Today2.AddDays(-1) ? "어제" : d.Year == Today2.Year ? d.Month + "월 " + d.Day + "일" : d.ToString("yyyy. M. d."); }
        bool MemoWrite(DateTime d, List<string> v)
        {
            if (Application.OpenForms.Cast<Form>().Any(f => f.GetType() == R.T("QuickMemoForm"))) { Note("빠른 메모 창이 열려 있어요. 그 창을 닫고 다시 해 주세요.", null); return false; }
            try { R.Call(R.T("Store"), "WriteStrict", MemoFile(d), v); return true; } catch (Exception e) { R.Log("새 퀵 휠 메모 " + e); Note("메모를 저장하지 못했어요. 다시 해 주세요.", null); return false; }
        }
        bool MemoChange(string said, Action<List<string>> act, Action also = null)
        {
            DateTime day = Today2; List<string> was = MemoLines(day), now = new List<string>(was); act(now); if (!MemoWrite(day, now)) { Rebuild(); return false; } noteUntil = 0; note = null; noteUndo = null; Rebuild();
            if (said != null) Note(said, delegate { if (!MemoLines(day).SequenceEqual(now)) { Note("그 사이 메모가 바뀌어서 되돌리지 않았어요.", null); return; } if (!MemoWrite(day, was)) return; if (also != null) also(); Rebuild(); Note("되돌렸어요.", null); });
            return true;
        }
        // 마지막으로 메모한 날(2주 안)에 끝내지 않은 줄
        static List<string> Left2(out DateTime day)
        {
            day = Today2; for (int i = 1; i <= 14; i++) { DateTime d = Today2.AddDays(-i); var v = MemoLines(d).Where(s => s.Trim().Length > 0).ToList(); if (v.Count == 0) continue; day = d; return v.Where(s => !Marked(s)).ToList(); }
            return new List<string>();
        }
        void Bring(List<string> what, DateTime day)
        {
            DateTime now = Today2; List<string> oldWas = MemoLines(day), was = MemoLines(now), next = was.Concat(what).ToList(), old = oldWas.Select(s => what.Contains(s) ? Moved + s : s).ToList();
            if (!MemoWrite(now, next)) return; if (!MemoWrite(day, old)) { MemoWrite(now, was); return; } Rebuild();
            Note((what.Count == 1 ? "" : what.Count + "개를 ") + "오늘로 가져왔어요.", delegate { if (!MemoLines(now).SequenceEqual(next)) { Note("그 사이 메모가 바뀌어서 되돌리지 않았어요.", null); return; } if (MemoWrite(now, was) && MemoWrite(day, oldWas)) { Rebuild(); Note("되돌렸어요.", null); } });
        }
        List<Row> Memos()
        {
            var list = new List<Row>(); Color green = Art.Hex(0x20a97f);
            if (!(bool)R.Call(R.T("FeatureSwitch"), "On", "memo")) { list.Add(new Row { Title = "빠른 메모가 꺼져 있어요", Sub = "설정 › 사용할 기능에서 켜 주세요", Color = Art.Sub, Off = true }); return list; }
            if (textSlot == NewText) list.Add(new Row { Edit = true, Index = NewText });
            DateTime day; List<string> left = Left2(out day), now = MemoLines(Today2);
            if (left.Count > 0)
            {
                list.Add(new Row { Head = DayName(day) + " 남은 것 " + left.Count + "개", Note = "오늘로 가져오기", Do = delegate { Bring(left, day); } });
                foreach (string line in left.Take(3))
                {
                    string s = line, t = Bare(line); list.Add(new Row { Title = t, Color = Art.Sub, Check = 0, Detail = t, Always = true, Icon1 = "down", Side1 = delegate { Bring(new List<string> { s }, day); }, Do = delegate { Leave(); Type(t, false); },
                        Mark = delegate { var v = MemoLines(day); int i = v.IndexOf(s); if (i < 0) return; v[i] = Done + s; if (MemoWrite(day, v)) Rebuild(); } });
                }
                if (left.Count > 3) list.Add(new Row { Head = "…  " + (left.Count - 3) + "개 더", Note = "" });
            }
            int done = now.Count(s => s.StartsWith(Done)), live = now.Count(s => s.Trim().Length > 0);
            if (live > 0) list.Add(new Row { Head = "오늘 " + (live - done) + "개", Note = live > 1 ? "꾹 눌러 끌면 순서가 바뀌어요" : "" });
            for (int j = 0; j < now.Count; j++)
            {
                if (now[j].Trim().Length == 0) continue; int i = j; string s = now[j], t = Bare(s); bool ok = Marked(s);
                if (i == textSlot) { list.Add(new Row { Edit = true, Index = i }); continue; }
                object al = ok ? null : AlarmOf(t);
                list.Add(new Row { Index = i, Group = "memo", Title = t, Sub = al == null ? null : R.Str(al, "Time") + "에 알려 드려요", Color = green, Check = ok ? 1 : 0, Detail = t, Always = true, Icon1 = "edit", Side1 = delegate { BeginText(i, t); }, Icon2 = ok ? null : "bell", Side2 = delegate { BellMenu(t); }, Lit = al != null,
                    Do = delegate { Leave(); Type(t, false); },
                    Mark = delegate { object a = AlarmOf(t); MemoChange(null, v => { if (i < v.Count && v[i] == s) v[i] = ok ? t : Done + t; }); if (!ok && a != null) { DropAlarm(a); Rebuild(); } } });
            }
            if (live == 0 && !TextOn) list.Add(new Row { Title = "오늘 적은 메모가 없어요", Sub = "누르면 바로 적어요", Icon = "memo", Color = green, Do = delegate { BeginText(NewText, ""); } });
            if (done > 0) list.Add(new Row { Head = "끝낸 것 " + done + "개", Note = "모두 지우기", Do = delegate { MemoChange("끝낸 메모를 지웠어요.", v => v.RemoveAll(s => s.StartsWith(Done))); } });
            return list;
        }
        void SaveMemo(int slot, string v, bool fresh)
        {
            v = string.Join(" / ", v.Split('\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToArray()); string was = textWas; object al = fresh ? null : AlarmOf(was); EndText();
            if (!MemoChange(fresh ? "메모를 담았어요." : "메모를 고쳤어요.", a => { if (fresh) a.Add(v); else if (slot < a.Count && Bare(a[slot]) == was) a[slot] = (a[slot].StartsWith(Done) ? Done : "") + v; }, delegate { if (al != null) { R.Set(al, "Message", was); AlarmsSaved(); } })) return;
            if (al != null) { R.Set(al, "Message", v); AlarmsSaved(); Rebuild(); }
            int at = fresh ? rows.FindLastIndex(r => r.Group == "memo") : rows.FindIndex(r => r.Group == "memo" && r.Index == slot); if (at >= 0) { PlaceList(); ScrollTo(at); }
        }
        void DeleteMemo(int slot)
        {
            string was = textWas; object al = AlarmOf(was); EndText();
            if (MemoChange("메모를 지웠어요.", a => { if (slot < a.Count && Bare(a[slot]) == was) a.RemoveAt(slot); }, delegate { if (al != null) PutAlarm(al); }) && al != null) DropAlarm(al);
        }
        void MemoSelection()
        {
            if (TextOn && !LeaveText()) return;
            Action<string> put = delegate(string s)
            {
                if (IsDisposed || closing || ListKind != "memo") return; s = string.Join(" / ", Clean(s).Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).ToArray());
                if (s.Length == 0) { Note("고른 글이 없어요. 글을 끌어서 고른 뒤 다시 눌러 주세요.", null); return; }
                if (MemoChange("고른 글을 담았어요.", a => a.Add(s))) { int at = rows.FindLastIndex(r => r.Group == "memo"); PlaceList(); ScrollTo(at); }
            };
            if (TestSelection != null) { put(TestSelection()); return; }
            R.Call(R.T("Typer"), "ReadSelection", put);
        }
        // 지난 메모 찾기는 '무엇이든 찾기' 칸을 그대로 써요
        List<Row> PastMemos()
        {
            var list = new List<Row>(); string dir = Path.Combine((string)R.Get(R.T("Store"), "Dir"), "메모"); if (!Directory.Exists(dir)) return list; int n = 0;
            foreach (string f in Directory.GetFiles(dir, "*.txt").OrderByDescending(x => Path.GetFileName(x)))
            {
                DateTime d; if (!DateTime.TryParseExact(Path.GetFileNameWithoutExtension(f), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) continue;
                foreach (string line in MemoLines(d)) { if (line.Trim().Length == 0 || line.StartsWith(Moved)) continue; string t = Bare(line); list.Add(new Row { Index = 2000 + n++, Title = t, Sub = d.ToString("yyyy. M. d.(ddd)", new CultureInfo("ko-KR")) + (Marked(line) ? " · 끝냄" : ""), Key = DayName(d), Note = "", Detail = t, Icon = "memo", Color = Art.Hex(0x20a97f), Do = delegate { Leave(); Type(t, false); } }); }
                if (n > 3000) break;
            }
            return list;
        }

        // 알림은 척척의 알리미(한번)에 넣어요. 24시간 안의 시각만 돼요
        object Alarms2() { return R.Get(main, "Alarms"); }
        object AlarmOf(string text) { try { return ((IList)R.Get(Alarms2(), "Items")).Cast<object>().FirstOrDefault(a => (bool)R.Get(a, "On") && R.Str(a, "Repeat") == "한번" && R.Str(a, "Message") == text); } catch { return null; } }
        void AlarmsSaved() { R.Call(Alarms2(), "Save"); R.Call(main, "FillAlarmGrid"); R.Call(main, "ScheduleAlarm"); }
        void PutAlarm(object a) { ((IList)R.Get(Alarms2(), "Items")).Add(a); AlarmsSaved(); }
        void DropAlarm(object a) { ((IList)R.Get(Alarms2(), "Items")).Remove(a); AlarmsSaved(); }
        void SetAlarm(string text, DateTime at)
        {
            if (!(bool)R.Call(R.T("FeatureSwitch"), "On", "alarms")) { Note("알리미가 꺼져 있어요. 설정 › 사용할 기능에서 켜 주세요.", null); return; }
            if ((bool)R.Get(Alarms2(), "Held")) { Note("설정에서 알리미를 고치는 중이에요. 설정을 닫고 다시 해 주세요.", null); return; }
            object was = AlarmOf(text), a = Activator.CreateInstance(R.T("Alarm"), true); R.Set(a, "On", true); R.Set(a, "Time", at.ToString("HH:mm", CultureInfo.InvariantCulture)); R.Set(a, "Repeat", "한번"); R.Set(a, "Message", text);
            if (was != null) ((IList)R.Get(Alarms2(), "Items")).Remove(was); PutAlarm(a); Rebuild();
            Note((at.Date == DateTime.Today ? "오늘 " : "내일 ") + at.ToString("HH:mm") + "에 알려 드려요. 척척이 켜져 있어야 해요.", delegate { DropAlarm(a); if (was != null) PutAlarm(was); Rebuild(); Note("알림을 되돌렸어요.", null); });
        }
        void BellMenu(string text)
        {
            DateTime n = DateTime.Now; object al = AlarmOf(text); var m = new List<MenuRow>(); Action<string, DateTime> add = (t, at) => m.Add(new MenuRow { Text = t, Note = at.ToString("HH:mm"), Do = delegate { SetAlarm(text, at); } });
            add("10분 뒤", n.AddMinutes(10)); add("30분 뒤", n.AddMinutes(30)); add("1시간 뒤", n.AddHours(1)); DateTime nine = n.Date.AddHours(9), five = n.Date.AddHours(17);
            if (n < five.AddMinutes(-1)) add("오늘 오후 5시", five); add(n < nine.AddMinutes(-1) ? "오늘 아침 9시" : "내일 아침 9시", n < nine.AddMinutes(-1) ? nine : nine.AddDays(1));
            m.Add(new MenuRow { Text = "시각 직접 적기", Note = "예: 15:30", Do = delegate
            {
                string v = Ask("알림 시각", "몇 시에 알려 드릴까요? 예: 15:30", "", false); if (v == null) return; var a = new object[] { v, 0, 0 };
                if (!(bool)R.Call(R.T("AlarmBook"), "TryTime", a)) { Note("시각을 알아보지 못했어요. 15:30처럼 적어 주세요.", null); return; }
                DateTime at = DateTime.Today.AddHours((int)a[1]).AddMinutes((int)a[2]); if (at <= DateTime.Now) at = at.AddDays(1); SetAlarm(text, at);
            } });
            if (al != null) { m.Add(null); m.Add(new MenuRow { Text = "알림 끄기", Red = true, Do = delegate { DropAlarm(al); Rebuild(); Note("알림을 껐어요.", delegate { PutAlarm(al); Rebuild(); Note("되돌렸어요.", null); }); } }); }
            ShowMenu(mouse, "언제 알려 드릴까요?", m);
        }
    }
}
