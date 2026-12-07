// BotBanner.cs — 프로그램이 PC를 대신 조작하는 동안 화면에 보이는 표시
//  · 모든 모니터 가장자리 얇은 테두리 + 위쪽 가운데 작은 띠 · 맨 위 · 클릭 통과 · 포커스 안 뺏음
//  · 사람이 진짜 마우스·키보드를 만지면(INJECTED 표시가 없는 입력) 바로 사라지고 OnHuman 이 불려요
//  · 프로그램 안에서 BotControl.Begin / Tick / End 로 써요. Win32 만 사용.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace BotBannerKit
{
    public static class BotBanner
    {
        // ── 공개 ─────────────────────────────────────────────
        public static Action OnHuman;                 // 사용자 손이 닿아 사라질 때(다른 스레드에서 불림)
        public static int TtlSeconds = 120;           // 0 이면 시간 제한 없음(프로그램 안에서 쓸 때)
        public static int TopOffset = 0;              // 띠를 더 아래로 내릴 값(96dpi 기준 px) · 척척 매크로 막대(맨 위 가운데)와 안 겹치게
        public static volatile bool Active;           // 지금 화면에 떠 있나
        public static volatile bool HumanHalt;        // 사용자 손이 닿아 멈춤(ResetHalt 전까지 Show 안 함)

        public static bool Show(string who, string what) { return Show(who, what, 0); }
        public static bool Show(string who, string what, int ageMs)
        {
            lock (gate)
            {
                if (HumanHalt) return false;
                who = Clip(who, 24); what = Clip(what, 60);
                beatTick = unchecked(Environment.TickCount - ageMs);
                bool changed = who != whoS || what != whatS;
                whoS = who; whatS = what;
                if (th != null && th.IsAlive && !closing)
                {
                    if (changed && pill != IntPtr.Zero) PostMessage(pill, WM_APP_UPDATE, IntPtr.Zero, IntPtr.Zero);
                    return true;
                }
                if (th != null && th.IsAlive) { Thread old = th; Monitor.Exit(gate); try { old.Join(1500); } finally { Monitor.Enter(gate); } }
                closing = false; humanFlag = false; farewell = false; humanFired = false;
                th = new Thread(Run) { IsBackground = true, Name = "BotBanner" };
                th.Start();
                return true;
            }
        }
        public static void Beat() { beatTick = Environment.TickCount; }
        public static void Hide()
        {
            lock (gate)
            {
                if (closing) return;
                closing = true;
                IntPtr p = pill; if (p != IntPtr.Zero) PostMessage(p, WM_APP_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
        }
        public static void ResetHalt() { HumanHalt = false; }
        public static string Describe() { return whoS + " | " + whatS; }

        // ── 안쪽 ─────────────────────────────────────────────
        const uint WM_APP = 0x8000, WM_APP_UPDATE = WM_APP + 1, WM_APP_CLOSE = WM_APP + 2, WM_APP_HUMAN = WM_APP + 3;
        static readonly object gate = new object();
        static Thread th; static volatile bool closing; static volatile bool humanFlag;
        static string whoS = "", whatS = ""; static int beatTick;
        static volatile IntPtr pill = IntPtr.Zero;
        static List<IntPtr> edges = new List<IntPtr>();
        static bool classes;
        static WndProcDelegate wndProc = new WndProcDelegate(WndProc);
        static HookProc mouseProc = new HookProc(MouseHook), keyProc = new HookProc(KeyHook);
        static IntPtr hMouse, hKey;
        static int tickCount; static int lastX = int.MinValue, lastY, humanMove;
        static HashSet<uint> downKeys = new HashSet<uint>(); static int downButtons;
        static double pillScale = 1.0; static IntPtr fReg, fBold, fEmoji; static int pillW, pillH, padXs = 12, gaps = 8;
        static string shownWho = "", shownWhat = "";

        // 색 (DESIGN.md) — COLORREF 는 0x00BBGGRR
        static uint Rgb(int r, int g, int b) { return (uint)(r | (g << 8) | (b << 16)); }
        static readonly uint WARN = Rgb(0xe0, 0xa1, 0x00), CARD = Rgb(0x21, 0x25, 0x2c), INK = Rgb(0xea, 0xee, 0xf3), SUB = Rgb(0xa3, 0xad, 0xb9), OK = Rgb(0x3f, 0xb6, 0x8b);
        public static long TargetHwnd;               // 봇이 조작하는 창(0이면 커서가 있는 모니터에 띠)
        static volatile bool farewell; static string endIcon = "", endText = ""; static bool humanFired;
        static RECT curRect;
        const int FAREWELL_MS = 500;
        static int Rnd(double v, double s) { return (int)Math.Round(v * s); }
        const string Emoji = "🤖";   // 🤖

        // 점검용(평소엔 안 씀): 환경변수 BOTBANNER_TEST_HUMAN=1 이면 봇이 보낸 입력도 '손 닿음'으로 쳐서 멈춤 연결(훅→사라짐→깃발 halted)을 사람 없이 시험
        static readonly bool TestHuman = Environment.GetEnvironmentVariable("BOTBANNER_TEST_HUMAN") == "1";

        static string Clip(string s, int n) { s = (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim(); return s.Length > n ? s.Substring(0, n - 1) + "…" : s; }

        struct Mon { public RECT r; public int dpi; public bool primary; }

        static void Run()
        {
            try
            {
                try { SetThreadDpiAwarenessContext(new IntPtr(-4)); } catch { }   // 모니터마다 다른 배율에서도 진짜 픽셀로(없는 Windows 면 그냥 지나감)
                EnsureClasses();
                tickCount = 0; humanMove = 0; { POINT cp; if (GetCursorPos(out cp)) { lastX = cp.x; lastY = cp.y; } else lastX = int.MinValue; } downKeys.Clear(); downButtons = 0; shownWho = shownWhat = "";
                pill = CreateWindowEx(0x08 | 0x80 | 0x08000000 | 0x20 | 0x80000, "BotBannerPill", "", 0x80000000, 0, 0, 10, 10, IntPtr.Zero, IntPtr.Zero, GetModuleHandle(null), IntPtr.Zero);
                if (pill == IntPtr.Zero) return;
                SetLayeredWindowAttributes(pill, 0, 240, 2);
                BuildEdges(); UpdatePill();
                IntPtr mod = GetModuleHandle(null);
                hMouse = SetWindowsHookEx(14, mouseProc, mod, 0);
                hKey = SetWindowsHookEx(13, keyProc, mod, 0);
                SetTimer(pill, new UIntPtr(1), 250, IntPtr.Zero);
                Active = true;
                if (closing) PostMessage(pill, WM_APP_CLOSE, IntPtr.Zero, IntPtr.Zero);
                MSG msg;
                while (GetMessage(out msg, IntPtr.Zero, 0, 0) > 0) { TranslateMessage(ref msg); DispatchMessage(ref msg); }
            }
            catch (Exception) { }
            finally
            {
                Active = false;
                try { if (hMouse != IntPtr.Zero) UnhookWindowsHookEx(hMouse); if (hKey != IntPtr.Zero) UnhookWindowsHookEx(hKey); } catch { }
                hMouse = hKey = IntPtr.Zero;
                foreach (IntPtr e in edges) DestroyWindow(e);
                edges.Clear();
                IntPtr p = pill; pill = IntPtr.Zero; if (p != IntPtr.Zero) DestroyWindow(p);
                if (fReg != IntPtr.Zero) { DeleteObject(fReg); DeleteObject(fBold); DeleteObject(fEmoji); fReg = fBold = fEmoji = IntPtr.Zero; }
                if (humanFlag) FireHuman();
            }
        }

        static void FireHuman()
        {
            if (humanFired) return; humanFired = true;
            HumanHalt = true; Action a = OnHuman; if (a != null) ThreadPool.QueueUserWorkItem(delegate { try { a(); } catch { } });
        }

        // 끝날 때 0.5초 보여 주고 사라짐: 끝남(✓ OK 색) · 손 닿아 멈춤(⏸)
        static void StartFarewell(bool human)
        {
            if (farewell) return;   // 이미 끝내는 중(0.5초 타이머가 끝냄)
            if (pill == IntPtr.Zero) { PostQuitMessage(0); return; }
            farewell = true;
            endIcon = human ? "\u23F8" : "\u2713";
            endText = human ? " 멈췄어요" : " 끝났어요 · 다시 쓰셔도 돼요";
            try { if (hMouse != IntPtr.Zero) UnhookWindowsHookEx(hMouse); if (hKey != IntPtr.Zero) UnhookWindowsHookEx(hKey); } catch { }
            hMouse = hKey = IntPtr.Zero;
            foreach (IntPtr e in edges) DestroyWindow(e);   // 테두리는 바로 끔
            edges.Clear();
            KillTimer(pill, new UIntPtr(1));
            UpdatePill();
            SetTimer(pill, new UIntPtr(2), FAREWELL_MS, IntPtr.Zero);
        }

        static Seg[] BuildSegs(string who, string what)
        {
            if (farewell)
                return new Seg[] { new Seg { T = endIcon, F = fEmoji, C = OK }, new Seg { T = endText, F = fReg, C = OK } };
            return new Seg[] {
                new Seg { T = Emoji, F = fEmoji, C = INK },
                new Seg { T = who, F = fBold, C = INK },
                new Seg { T = " 조작 중" + (what.Length > 0 ? " · " + what : ""), F = fReg, C = INK },
                new Seg { T = " · 손대면 바로 멈춰요", F = fReg, C = SUB } };
        }

        // 띠를 띄울 모니터: 조작하는 창이 있는 모니터 → 없으면 커서가 있는 모니터 → 없으면 주 모니터
        static Mon PickMonitor()
        {
            List<Mon> all = Monitors();
            Mon pick = new Mon(); pick.dpi = 96; pick.r.right = 1920; pick.r.bottom = 1080; bool got = false;
            foreach (Mon m in all) { if (!got || m.primary) { pick = m; got = true; if (m.primary) break; } }
            IntPtr hm = IntPtr.Zero;
            long hw = TargetHwnd;
            if (hw != 0 && IsWindow(new IntPtr(hw))) hm = MonitorFromWindow(new IntPtr(hw), 0);
            if (hm == IntPtr.Zero) { POINT cp; if (GetCursorPos(out cp)) hm = MonitorFromPoint(cp, 0); }
            if (hm != IntPtr.Zero)
            {
                MONITORINFO mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (GetMonitorInfo(hm, ref mi))
                    foreach (Mon m in all) if (m.r.left == mi.rcMonitor.left && m.r.top == mi.rcMonitor.top && m.r.right == mi.rcMonitor.right) { pick = m; break; }
            }
            return pick;
        }

        static void EnsureClasses()
        {
            if (classes) return;
            IntPtr inst = GetModuleHandle(null);
            WNDCLASSEX e = new WNDCLASSEX(); e.cbSize = (uint)Marshal.SizeOf(typeof(WNDCLASSEX));
            e.lpfnWndProc = wndProc; e.hInstance = inst; e.hbrBackground = CreateSolidBrush(WARN); e.lpszClassName = "BotBannerEdge";
            RegisterClassEx(ref e);
            WNDCLASSEX p = new WNDCLASSEX(); p.cbSize = e.cbSize; p.lpfnWndProc = wndProc; p.hInstance = inst; p.lpszClassName = "BotBannerPill";
            RegisterClassEx(ref p);
            classes = true;
        }

        static List<Mon> Monitors()
        {
            List<Mon> list = new List<Mon>();
            MonitorEnumProc cb = delegate(IntPtr hm, IntPtr hdc, ref RECT r, IntPtr d)
            {
                Mon m = new Mon(); m.r = r; m.dpi = 96;
                MONITORINFO mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (GetMonitorInfo(hm, ref mi)) m.primary = (mi.dwFlags & 1) != 0;
                try { uint dx, dy; if (GetDpiForMonitor(hm, 0, out dx, out dy) == 0 && dx >= 96) m.dpi = (int)dx; } catch { }
                list.Add(m); return true;
            };
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return list;
        }

        static void BuildEdges()
        {
            foreach (IntPtr e in edges) DestroyWindow(e);
            edges.Clear();
            IntPtr inst = GetModuleHandle(null);
            foreach (Mon m in Monitors())
            {
                int w = m.r.right - m.r.left, h = m.r.bottom - m.r.top;
                int t = Math.Max(3, (int)Math.Round(4.0 * m.dpi / 96.0));
                IntPtr hw = CreateWindowEx(0x08 | 0x80 | 0x08000000 | 0x20 | 0x80000, "BotBannerEdge", "", 0x80000000, m.r.left, m.r.top, w, h, IntPtr.Zero, IntPtr.Zero, inst, IntPtr.Zero);
                if (hw == IntPtr.Zero) continue;
                IntPtr outer = CreateRectRgn(0, 0, w, h), inner = CreateRectRgn(t, t, w - t, h - t);
                CombineRgn(outer, outer, inner, 4);    // RGN_DIFF = 바깥 − 안쪽 = 테두리만
                DeleteObject(inner);
                SetWindowRgn(hw, outer, true);         // 영역은 창이 가져가서 지우지 않음
                SetLayeredWindowAttributes(hw, 0, 235, 2);
                SetWindowPos(hw, new IntPtr(-1), m.r.left, m.r.top, w, h, 0x10 | 0x40);   // TOPMOST + NOACTIVATE + SHOWWINDOW
                edges.Add(hw);
            }
        }

        struct Seg { public string T; public IntPtr F; public uint C; public int W; }

        static void UpdatePill()
        {
            IntPtr p = pill; if (p == IntPtr.Zero) return;
            Mon prim = PickMonitor(); curRect = prim.r;
            double s = prim.dpi / 96.0;
            if (fReg != IntPtr.Zero) { DeleteObject(fReg); DeleteObject(fBold); DeleteObject(fEmoji); }
            int fh = -(int)Math.Round(13 * s);   // 본문 10pt ≈ 13px (DESIGN: 맑은 고딕 10)
            fReg = CreateFont(fh, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Malgun Gothic");
            fBold = CreateFont(fh, 0, 0, 0, 700, 0, 0, 0, 1, 0, 0, 5, 0, "Malgun Gothic");
            fEmoji = CreateFont(fh, 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI Emoji");
            string who = whoS, what = whatS;
            IntPtr dc = GetDC(p);
            int maxW = (int)((prim.r.right - prim.r.left) * 0.7), padX = (int)Math.Round(12 * s), gap = (int)Math.Round(8 * s);
            Seg[] segs = null; int total = 0;
            for (int guard = 0; guard < 80; guard++)
            {
                segs = BuildSegs(who, what);
                total = padX * 2 + gap;
                for (int i = 0; i < segs.Length; i++) { segs[i].W = Measure(dc, segs[i].F, segs[i].T); total += segs[i].W; }
                if (total <= maxW || what.Length <= 4) break;
                what = what.Substring(0, what.Length - 2) + "…";
            }
            SIZE ext; IntPtr old = SelectObject(dc, fReg); GetTextExtentPoint32(dc, "가", 1, out ext); SelectObject(dc, old);
            ReleaseDC(p, dc);
            padXs = padX; gaps = gap; pillScale = s;
            pillW = total; pillH = Math.Max(ext.cy + (int)Math.Round(12 * s), (int)Math.Round(32 * s));
            int x = prim.r.left + ((prim.r.right - prim.r.left) - pillW) / 2;
            int y = prim.r.top + (int)Math.Round((4 + 8 + TopOffset) * s);   // 테두리(4) 아래 8 (+ 같은 자리에 다른 안내 띠가 있으면 그만큼 더 아래로)
            shownWho = who; shownWhat = what;
            SetWindowRgn(p, CreateRoundRectRgn(0, 0, pillW + 1, pillH + 1, Rnd(12, s), Rnd(12, s)), true);
            SetWindowPos(p, new IntPtr(-1), x, y, pillW, pillH, 0x10 | 0x40);
            InvalidateRect(p, IntPtr.Zero, true);
        }

        static int Measure(IntPtr dc, IntPtr font, string t) { IntPtr old = SelectObject(dc, font); SIZE sz; GetTextExtentPoint32(dc, t, t.Length, out sz); SelectObject(dc, old); return sz.cx; }

        static void PaintPill(IntPtr h)
        {
            PAINTSTRUCT ps; IntPtr dc = BeginPaint(h, out ps);
            RECT rc; GetClientRect(h, out rc);
            IntPtr bw = CreateSolidBrush(WARN), bc = CreateSolidBrush(CARD);
            FillRect(dc, ref rc, bw);
            int bd = Math.Max(2, Rnd(2, pillScale)), rr = Rnd(12, pillScale);   // 노란 테두리 2*s · 안쪽 칠은 창 모양과 같은 12*s (안쪽은 테두리만큼 작게)
            IntPtr inner = CreateRoundRectRgn(bd, bd, rc.right - bd + 1, rc.bottom - bd + 1, Math.Max(2, rr - bd * 2), Math.Max(2, rr - bd * 2));
            FillRgn(dc, inner, bc);
            DeleteObject(inner); DeleteObject(bw); DeleteObject(bc);
            SetBkMode(dc, 1);
            int x = padXs, gap = gaps;
            string who = shownWho, what = shownWhat;
            Seg[] segs = BuildSegs(who, what);
            for (int i = 0; i < segs.Length; i++)
            {
                IntPtr old = SelectObject(dc, segs[i].F);
                SIZE sz; GetTextExtentPoint32(dc, segs[i].T, segs[i].T.Length, out sz);
                SetTextColor(dc, segs[i].C);
                TextOut(dc, x, (rc.bottom - sz.cy) / 2, segs[i].T, segs[i].T.Length);
                SelectObject(dc, old);
                x += sz.cx + (i == 0 ? gap : 0);
            }
            EndPaint(h, ref ps);
        }

        static IntPtr WndProc(IntPtr h, uint msg, IntPtr w, IntPtr l)
        {
            switch (msg)
            {
                case 0x84: return new IntPtr(-1);              // WM_NCHITTEST → HTTRANSPARENT (마우스가 그냥 통과)
                case 0x21: return new IntPtr(3);               // WM_MOUSEACTIVATE → MA_NOACTIVATE (포커스 안 뺏음)
                case 0x14: if (h == pill) return new IntPtr(1); break;   // 바탕은 우리가 칠함
                case 0x0F: if (h == pill) { PaintPill(h); return IntPtr.Zero; } break;
                case 0x7E: if (h == pill) { BuildEdges(); UpdatePill(); } break;   // WM_DISPLAYCHANGE 모니터 바뀜
                case 0x113:                                    // WM_TIMER
                    if (h == pill && w.ToInt32() == 2) { PostQuitMessage(0); return IntPtr.Zero; }
                    if (h == pill && farewell) return IntPtr.Zero;
                    if (h == pill)
                    {
                        tickCount++;
                        int ttl = TtlSeconds;
                        if (ttl > 0 && unchecked(Environment.TickCount - beatTick) > ttl * 1000) { closing = true; StartFarewell(false); return IntPtr.Zero; }
                        if (whoS != shownWho || whatS != shownWhat) UpdatePill();
                        else if (tickCount % 4 == 0) { Mon pm = PickMonitor(); if (pm.r.left != curRect.left || pm.r.top != curRect.top || pm.r.right != curRect.right) UpdatePill(); }   // 조작하는 곳이 다른 모니터로 옮겨 가면 띠도 따라감
                        if (tickCount % 8 == 0 && !FullscreenFront())   // 2초마다 맨 위 다시 확인(작업표시줄 등 다른 맨 위 창에 가려지지 않게) · 전체 화면 영상·게임이 앞이면 건드리지 않음(깜빡임 방지)
                        {
                            foreach (IntPtr e in edges) SetWindowPos(e, new IntPtr(-1), 0, 0, 0, 0, 0x10 | 0x02 | 0x01);
                            SetWindowPos(pill, new IntPtr(-1), 0, 0, 0, 0, 0x10 | 0x02 | 0x01);
                        }
                    }
                    return IntPtr.Zero;
                case WM_APP_UPDATE: if (h == pill) UpdatePill(); return IntPtr.Zero;
                case WM_APP_CLOSE: if (h == pill) StartFarewell(false); return IntPtr.Zero;
                case WM_APP_HUMAN: if (h == pill) { humanFlag = true; if (!farewell) { FireHuman(); StartFarewell(true); } } return IntPtr.Zero;   // 이미 끝내는 중이면 무시(0.5초는 채움)
            }
            return DefWindowProc(h, msg, w, l);
        }

        // ── 사용자 손 감지: 봇이 보낸 입력(INJECTED 표시)은 무시, 진짜 하드웨어 입력만 ──
        static bool FullscreenFront()
        {
            try
            {
                IntPtr fg = GetForegroundWindow(); if (fg == IntPtr.Zero) return false;
                if (fg == pill || edges.Contains(fg)) return false;
                RECT wr; if (!GetWindowRect(fg, out wr)) return false;
                IntPtr hm = MonitorFromWindow(fg, 0); if (hm == IntPtr.Zero) return false;
                MONITORINFO mi = new MONITORINFO(); mi.cbSize = Marshal.SizeOf(typeof(MONITORINFO));
                if (!GetMonitorInfo(hm, ref mi)) return false;
                if (!(wr.left <= mi.rcMonitor.left && wr.top <= mi.rcMonitor.top && wr.right >= mi.rcMonitor.right && wr.bottom >= mi.rcMonitor.bottom)) return false;
                StringBuilder cn = new StringBuilder(64); GetClassName(fg, cn, 64);
                string c = cn.ToString();
                return c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd";   // 바탕화면은 전체 화면이어도 제외
            }
            catch { return false; }
        }

        static void Human()
        {
            IntPtr p = pill;
            if (p != IntPtr.Zero) PostMessage(p, WM_APP_HUMAN, IntPtr.Zero, IntPtr.Zero);
        }

        static IntPtr MouseHook(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                try
                {
                    MSLLHOOKSTRUCT s = (MSLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(MSLLHOOKSTRUCT));
                    int msg = w.ToInt32();
                    if ((s.flags & 3) != 0 && !TestHuman) { lastX = s.pt.x; lastY = s.pt.y; }   // 봇이 보낸 것 → 기준 위치만 갱신
                    else if (msg == 0x200)                                          // 진짜 마우스 이동: 살짝 흔들림은 무시, 8px 넘게 움직이면 손댄 것
                    {
                        if (lastX == int.MinValue) { lastX = s.pt.x; lastY = s.pt.y; }
                        humanMove += Math.Abs(s.pt.x - lastX) + Math.Abs(s.pt.y - lastY); lastX = s.pt.x; lastY = s.pt.y;
                        if (humanMove >= 8) Human();
                    }
                    else if (msg == 0x201 || msg == 0x204 || msg == 0x207 || msg == 0x20B) { downButtons++; Human(); }   // 누름
                    else if (msg == 0x202 || msg == 0x205 || msg == 0x208 || msg == 0x20C) { if (downButtons > 0) { downButtons--; Human(); } }   // 뗌: 표시 켜기 전에 누르고 있던 손가락의 '뗌'은 무시
                    else if (msg == 0x20A || msg == 0x20E) Human();                 // 휠
                }
                catch { }
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        static IntPtr KeyHook(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                try
                {
                    KBDLLHOOKSTRUCT k = (KBDLLHOOKSTRUCT)Marshal.PtrToStructure(l, typeof(KBDLLHOOKSTRUCT));
                    if ((k.flags & 0x12) == 0 || TestHuman)   // LLKHF_INJECTED(0x10)·LOWER_IL_INJECTED(0x02) 가 아니면 진짜 키보드
                    {
                        int msg = w.ToInt32();
                        bool down = msg == 0x100 || msg == 0x104;
                        if (down) { downKeys.Add(k.vkCode); Human(); }
                        else if (downKeys.Remove(k.vkCode)) Human();   // 표시 켜기 전에 눌러 둔 키를 떼는 건 무시(단축키로 시작했을 때)
                    }
                }
                catch { }
            }
            return CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        // ── Win32 ───────────────────────────────────────────
        delegate IntPtr WndProcDelegate(IntPtr h, uint msg, IntPtr w, IntPtr l);
        delegate IntPtr HookProc(int code, IntPtr w, IntPtr l);
        delegate bool MonitorEnumProc(IntPtr hm, IntPtr hdc, ref RECT r, IntPtr d);
        [StructLayout(LayoutKind.Sequential)] struct POINT { public int x, y; }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int cx, cy; }
        [StructLayout(LayoutKind.Sequential)] struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct WNDCLASSEX { public uint cbSize, style; public WndProcDelegate lpfnWndProc; public int cbClsExtra, cbWndExtra; public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName; public IntPtr hIconSm; }
        [StructLayout(LayoutKind.Sequential)]
        struct PAINTSTRUCT { public IntPtr hdc; public bool fErase; public RECT rcPaint; public bool fRestore, fIncUpdate; [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] rgbReserved; }
        [StructLayout(LayoutKind.Sequential)] struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct KBDLLHOOKSTRUCT { public uint vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern ushort RegisterClassEx(ref WNDCLASSEX c);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowEx(int ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
        [DllImport("user32.dll")] static extern IntPtr DefWindowProc(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] static extern bool InvalidateRect(IntPtr h, IntPtr r, bool erase);
        [DllImport("user32.dll")] static extern int GetMessage(out MSG m, IntPtr h, uint min, uint max);
        [DllImport("user32.dll")] static extern bool TranslateMessage(ref MSG m);
        [DllImport("user32.dll")] static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern void PostQuitMessage(int code);
        [DllImport("user32.dll")] static extern UIntPtr SetTimer(IntPtr h, UIntPtr id, uint ms, IntPtr proc);
        [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr h, out PAINTSTRUCT ps);
        [DllImport("user32.dll")] static extern bool EndPaint(IntPtr h, ref PAINTSTRUCT ps);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern int FillRect(IntPtr dc, ref RECT r, IntPtr brush);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc cb, IntPtr data);
        [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr hm, ref MONITORINFO mi);
        [DllImport("user32.dll")] static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] static extern bool KillTimer(IntPtr h, UIntPtr id);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr ctx);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hm, int type, out uint x, out uint y);
        [DllImport("gdi32.dll")] static extern IntPtr CreateSolidBrush(uint c);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRectRgn(int a, int b, int c, int d);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int a, int b, int c, int d, int e, int f);
        [DllImport("gdi32.dll")] static extern int CombineRgn(IntPtr dst, IntPtr a, IntPtr b, int mode);
        [DllImport("gdi32.dll")] static extern bool FillRgn(IntPtr dc, IntPtr rgn, IntPtr brush);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
        [DllImport("gdi32.dll")] static extern int SetBkMode(IntPtr dc, int m);
        [DllImport("gdi32.dll")] static extern uint SetTextColor(IntPtr dc, uint c);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFont(int h, int w, int esc, int ori, int weight, uint i, uint u, uint s, uint cs, uint op, uint cp, uint q, uint pf, string face);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool GetTextExtentPoint32(IntPtr dc, string s, int n, out SIZE sz);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] static extern bool TextOut(IntPtr dc, int x, int y, string s, int n);
    }

    // ── 프로그램 안에서 쓰는 짝 도우미 (척척처럼 exe 한 개로 도는 프로그램용) ──
    //  Begin = 진짜 입력을 시작할 때(표시 켜기) · Tick = 오래 걸리는 반복 안에서 가끔 · End = 끝날 때(꼭 finally 에서)
    //  Halted = 사용자 손이 닿아서 표시가 사라진 상태(다시 하려면 손 뗀 걸 확인하고 Begin 을 또 부름)
    public static class BotControl
    {
        public static volatile bool Halted;
        static volatile bool on;
        static string who = "", what = "";
        public static bool IsOn { get { return on; } }
        public static void Begin(string whoName, string whatName) { Begin(whoName, whatName, 0); }
        public static void Begin(string whoName, string whatName, int topOffset)
        {
            who = whoName; what = whatName; BotBanner.TopOffset = topOffset;
            BotBanner.TtlSeconds = 600;                        // 같은 프로그램 안이라 주인이 죽으면 표시도 같이 사라짐 · 그래도 Tick 이 10분 넘게 없으면 스스로 끔(End 를 깜빡한 경우 안전망)
            BotBanner.OnHuman = delegate { Halted = true; };
            BotBanner.ResetHalt(); Halted = false;
            on = BotBanner.Show(who, what);
        }
        public static void Say(string whatName) { what = whatName; if (on && !Halted) BotBanner.Show(who, what); }
        public static void Tick() { if (on && !Halted) BotBanner.Beat(); }
        public static void End() { on = false; BotBanner.Hide(); }
    }

}
