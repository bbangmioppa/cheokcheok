// 부드러운 휠 스크롤(12/19): 설정 창·대시보드 판·단축키 모음·스마트 클립보드 목록에서 휠 한 칸에 바로 점프하지 않고 미끄러져요.
// 휠은 '마우스가 올라 있는 판'만 굴려요(초점이 어디 있든 · 숫자 칸·고르기 칸이 휠을 가로채 값이 바뀌던 것도 막아요).
// 설정 › 움직임 고르기의 '부드러운 스크롤'(기본 켜짐)이나 '모든 움직임'·최적화 모드를 끄면 같은 거리를 한 번에 옮겨요.
// 타이머는 움직이는 동안만 돌아요(쉬는 동안 CPU 0). 스크롤 막대를 끌거나 키로 움직이면 움직임을 바로 멈춰요.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class SmoothScroll
    {
        internal const string Id = "smoothscroll";
        const int WM_MOUSEWHEEL = 0x020A, GWL_STYLE = -16, WS_VSCROLL = 0x00200000, Millis = 220;

        sealed class State { internal int Step; internal bool Running; internal double From, To; internal long Start; internal int Last; }

        static readonly ConditionalWeakTable<ScrollableControl, State> states = new ConditionalWeakTable<ScrollableControl, State>();
        static readonly List<ScrollableControl> running = new List<ScrollableControl>();
        static Timer clock;
        static bool filterOn;

        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] static extern int GetWindowLong(IntPtr h, int index);

        internal static bool Enabled { get { return Motion.On(Id); } }
        internal static int Moving { get { return running.Count; } }
        internal static bool Ticking { get { return clock != null; } }

        // 이 판을 휠로 굴릴 수 있게 맡겨요. step = 휠 한 칸에 옮길 거리(점) · 0이면 기본
        internal static void Attach(ScrollableControl c, int step = 0)
        {
            if (c == null) return;
            State st;
            if (!states.TryGetValue(c, out st)) { states.Add(c, new State { Step = step }); }
            else if (step > 0) st.Step = step;
            if (!filterOn)
            {
                filterOn = true;
                Application.AddMessageFilter(new Filter());
            }
        }

        internal static bool IsAttached(ScrollableControl c) { State st; return c != null && states.TryGetValue(c, out st); }

        static int StepOf(ScrollableControl c)
        {
            State st;
            int step = states.TryGetValue(c, out st) ? st.Step : 0;
            return step > 0 ? step : Math.Max(48, (int)Math.Round(96 * Theme.Zoom));
        }

        static int Max(ScrollableControl c)
        {
            if (!c.VerticalScroll.Visible) return 0;
            return Math.Max(0, c.VerticalScroll.Maximum - c.VerticalScroll.LargeChange + 1);
        }

        static int Pos(ScrollableControl c) { return -c.AutoScrollPosition.Y; }

        static void Move(ScrollableControl c, int y)
        {
            c.AutoScrollPosition = new Point(-c.AutoScrollPosition.X, Math.Max(0, Math.Min(Max(c), y)));
            Moved(c);
        }

        // 굴림이 멎고 0.14초 뒤에 판을 한 번만 새로 그려요(굴리는 동안은 옮겨진 그림만 쓰고 전체를 다시 그리지 않아요 · 혹시 남은 잔상 정리)
        static readonly List<ScrollableControl> settle = new List<ScrollableControl>();
        static Timer settleClock;
        static void Moved(ScrollableControl c)
        {
            if (!settle.Contains(c)) settle.Add(c);
            if (settleClock == null) { settleClock = new Timer { Interval = 140 }; settleClock.Tick += delegate { Settle(); }; }
            settleClock.Stop(); settleClock.Start();
        }
        static void Settle()
        {
            settleClock.Stop();
            foreach (ScrollableControl c in settle.ToArray())
            {
                State st;
                if (c.IsDisposed || !c.IsHandleCreated) continue;
                if (states.TryGetValue(c, out st) && st.Running) { Moved(c); continue; }
                c.Invalidate(true);
            }
            settle.Clear();
        }

        internal static bool CanScroll(ScrollableControl c, int delta)
        {
            if (c.IsDisposed || !c.IsHandleCreated || !c.Visible) return false;
            int max = Max(c);
            if (max <= 0) return false;
            State st;
            double at = states.TryGetValue(c, out st) && st.Running ? st.To : Pos(c);
            return delta > 0 ? at > 0 : at < max;   // 휠 위로(delta>0) = 위쪽 · 아래로 = 아래쪽
        }

        // px 만큼(양수 = 아래로) 옮겨요. 켜져 있으면 미끄러지고, 꺼져 있으면 한 번에 옮겨요. 쌓아서 누르면 목표가 이어져요.
        internal static void By(ScrollableControl c, int px)
        {
            if (c == null || c.IsDisposed || !c.IsHandleCreated || px == 0) return;
            int cur = Pos(c), max = Max(c);
            State st;
            if (!states.TryGetValue(c, out st)) { st = new State(); states.Add(c, st); }
            bool smooth = Enabled;
            if (st.Running && Math.Abs(cur - st.Last) > 2) st.Running = false;     // 그 사이 스크롤 막대·키로 움직였으면 거기서부터
            double basePos = st.Running ? st.To : cur;
            int to = (int)Math.Max(0, Math.Min(max, Math.Round(basePos + px)));
            if (!smooth)
            {
                st.Running = false; running.Remove(c);
                if (to != cur) Move(c, to);
                return;
            }
            if (to == cur && !st.Running) return;
            st.From = cur; st.To = to; st.Start = Stopwatch.GetTimestamp(); st.Last = cur; st.Running = true;
            if (!running.Contains(c)) running.Add(c);
            if (clock == null)
            {
                clock = new Timer { Interval = 15 };
                clock.Tick += delegate { Tick(); };
                clock.Start();
            }
        }

        // 마우스가 (screen) 자리에 있을 때 휠(delta, 120이 한 칸 · 위로 +)을 굴려요. 맡은 판이 받았으면 true
        internal static bool Route(Point screen, int delta)
        {
            if (delta == 0) return false;
            IntPtr h;
            try { h = WindowFromPoint(screen); } catch { return false; }
            if (h == IntPtr.Zero) return false;
            Control hit = Control.FromChildHandle(h);
            if (hit == null) return false;
            bool sawTarget = false;
            for (Control k = hit; k != null; k = k.Parent)
            {
                ScrollableControl sc = k as ScrollableControl;
                State st;
                if (sc != null && states.TryGetValue(sc, out st))
                {
                    sawTarget = true;
                    if (!CanScroll(sc, delta)) continue;
                    By(sc, (int)Math.Round(-delta / 120.0 * StepOf(sc)));
                    return true;
                }
                if (OwnsWheel(k)) return false;
            }
            return sawTarget;   // 맡은 판 위인데 끝까지 갔으면 다른 칸이 가로채지 못하게 여기서 끝
        }

        // 목록·글 상자처럼 자기 안에서 굴릴 게 있는 칸은 원래대로 두고, 숫자 칸·고르기 칸은 판을 굴려요
        static bool OwnsWheel(Control k)
        {
            var combo = k as ComboBox;
            if (combo != null) return combo.DroppedDown;
            var grid = k as DataGridView;
            if (grid != null)
            {
                foreach (Control v in grid.Controls) { var vs = v as VScrollBar; if (vs != null && vs.Visible) return true; }
                return false;
            }
            if (k is ListBox || k is ListView || k is TreeView || k is TextBoxBase)
            {
                try { return k.IsHandleCreated && (GetWindowLong(k.Handle, GWL_STYLE) & WS_VSCROLL) != 0; } catch { return false; }
            }
            var area = k as ScrollableControl;
            return area != null && area.AutoScroll && area.VerticalScroll.Visible;   // 맡기지 않은 다른 스크롤 판은 그대로
        }

        static float Ease(float t) { float u = 1f - t; return 1f - u * u * u; }

        static void Tick()
        {
            long now = Stopwatch.GetTimestamp();
            for (int i = running.Count - 1; i >= 0; i--)
            {
                ScrollableControl c = running[i];
                State st;
                if (c.IsDisposed || !c.IsHandleCreated || !states.TryGetValue(c, out st) || !st.Running) { running.RemoveAt(i); continue; }
                int cur = Pos(c);
                if (Math.Abs(cur - st.Last) > 2) { st.Running = false; running.RemoveAt(i); continue; }   // 다른 방법으로 움직였어요
                float t = (float)((now - st.Start) * 1000.0 / Stopwatch.Frequency / Millis);
                try
                {
                    if (t >= 1f) { Move(c, (int)Math.Round(st.To)); st.Running = false; running.RemoveAt(i); }
                    else
                    {
                        int y = (int)Math.Round(st.From + (st.To - st.From) * Ease(t));
                        if (y != cur) { Move(c, y); st.Last = Pos(c); }
                    }
                }
                catch { st.Running = false; running.RemoveAt(i); }
            }
            if (running.Count == 0 && clock != null) { clock.Stop(); clock.Dispose(); clock = null; }
        }

        sealed class Filter : IMessageFilter
        {
            public bool PreFilterMessage(ref Message m)
            {
                if (m.Msg != WM_MOUSEWHEEL) return false;
                if ((Control.ModifierKeys & (Keys.Control | Keys.Alt | Keys.Shift)) != 0) return false;   // Ctrl+휠(확대)·Shift+휠(가로)은 원래대로
                long w = m.WParam.ToInt64(), l = m.LParam.ToInt64();
                int delta = (short)((w >> 16) & 0xffff);
                Point p = new Point((short)(l & 0xffff), (short)((l >> 16) & 0xffff));
                try { return Route(p, delta); } catch (Exception ex) { Store.Log("부드러운 스크롤 " + ex.Message); return false; }
            }
        }
    }
}
