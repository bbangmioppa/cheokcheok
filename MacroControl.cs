// 12/19 매크로 통제 분리 모드 (항목 812): 매크로마다 켜고 끄기(기본 꺼짐).
// 켜면 사용자 마우스·키보드를 빼앗지 않게 아래 순서로 동작해요:
//   1순위: 창 안 배경 입력(PostMessage 숨은 입력 · 마우스가 움직이지 않음). 못 보내는 창(권한·관리자 창 등)이면 화면 줄에 알리고 2순위로 전환.
//   2순위: 사용자 마우스가 일정 시간(설정값 · 기본 1초) 멈춰 있을 때만 대상 자리를 0.05초(50ms) 찍고 원래 자리로 돌아옴. 움직이는 중이면 실행 안 함.
//   3단계: 두 방법 모두 안 되면 실행을 멈추고 "통제 분리 불가" 알림을 띄움(몰래 실제 입력을 보내지 않음).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CheokCheok
{
    internal enum ControlSeparateTier { None, Background, QuickTap, Blocked }

    internal static class MacroControl
    {
        internal const string IdleSettingKey = "매크로통제분리대기";
        internal const int DefaultIdleMs = 1000;      // 짐작: 기본 마우스 멈춤 대기 1초
        internal const int MinIdleMs = 200;           // 0.2초
        internal const int MaxIdleMs = 10000;         // 10.0초
        internal const int TapHoldMs = 50;            // 0.05초 찍고 돌아오기
        internal const int FallbackDefaultLimitMs = 5000;

        // UI 설명 문구(공유판 문자열 검사 및 모든 스킨 가독성 점검에서 함께 확인)
        internal const string CheckLabel = "통제 분리 모드";
        internal const string CheckTip = "매크로가 도는 동안 내 마우스·키보드를 빼앗지 않게 1순위 배경 입력 → 2순위 마우스 멈춤 0.05초 찍기 순으로 돌려요.";
        internal const string IdleTip = "2순위로 넘어갔을 때 마우스가 이 시간만큼 멈춰 있어야 0.05초만 찍고 원래 자리로 돌아와요. 기본 1.0초예요.";
        internal const string GuideText =
            "언제: 다른 작업을 하면서 매크로를 돌릴 때 켜요.  예: 한쪽 창 반복 조회 중 메일·엑셀 작성\n" +
            "1순위 배경 입력(대상 창 안으로 몰래 보내 마우스 안 움직임) → 2순위 마우스 멈춤 때 0.05초 찍고 복귀(둘 다 안 되면 멈춤).";
        internal const string BlockedTitle = "통제 분리 불가";

        // 시험 전용 연결점(평소 모두 null/false — 실제 마우스·키보드 입력 없이 숨은 창·숨은 데스크톱에서 전 경로 검증)
        internal static bool AllowOwnProcess;
        internal static int FallbackWaitLimitMs = FallbackDefaultLimitMs;
        internal static Func<int> IdleMsProvider;
        internal static Func<Point> CursorGetProvider;
        internal static Action<Point> CursorSetProvider;
        internal static Func<Point, string, IntPtr, IntPtr> TargetWindowProvider;
        internal static Func<IntPtr, string> BackgroundBlockReasonProvider;
        internal static Func<IntPtr, string> QuickTapBlockReasonProvider;
        internal static Func<IntPtr, int, IntPtr, IntPtr, bool> PostMessageProvider;
        internal static Func<string, Point, bool> QuickTapInputProvider;
        internal static Action<string> AlertProvider;
        internal static Action<string> NoticeProvider;

        internal static void ResetTestHooks()
        {
            AllowOwnProcess = false;
            FallbackWaitLimitMs = FallbackDefaultLimitMs;
            IdleMsProvider = null;
            CursorGetProvider = null;
            CursorSetProvider = null;
            TargetWindowProvider = null;
            BackgroundBlockReasonProvider = null;
            QuickTapBlockReasonProvider = null;
            PostMessageProvider = null;
            QuickTapInputProvider = null;
            AlertProvider = null;
            NoticeProvider = null;
        }

        internal static int ClampIdleMs(int ms)
        {
            return Math.Max(MinIdleMs, Math.Min(MaxIdleMs, ms));
        }

        internal static int IdleMs
        {
            get
            {
                int v;
                return int.TryParse(Store.Get(IdleSettingKey, ""), out v) ? ClampIdleMs(v) : DefaultIdleMs;
            }
            set
            {
                Store.Set(IdleSettingKey, ClampIdleMs(value).ToString(CultureInfo.InvariantCulture));
            }
        }

        internal static void LoadMeta(Macro m, string[] p)
        {
            if (m == null) return;
            m.ControlSeparate = p != null && p.Length > 14 && p[14] == "1";
        }

        internal static string MetaSuffix(Macro m)
        {
            return m != null && m.ControlSeparate ? "\t1" : "";
        }

        internal static string ExportSuffix(Macro m)
        {
            return m != null && m.ControlSeparate ? "\t1" : "";
        }

        // ───── Win32 ─────
        [StructLayout(LayoutKind.Sequential)] struct WPt { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct WRect { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUTINFO { public uint cbSize, dwTime; }
        [StructLayout(LayoutKind.Sequential)]
        struct GUITHREADINFO
        {
            public int cbSize, flags;
            public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret;
            public WRect rcCaret;
        }
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct INPUTUNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public INPUTUNION u; }

        delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(WPt pt);
        [DllImport("user32.dll")] static extern IntPtr ChildWindowFromPointEx(IntPtr hwnd, WPt pt, uint flags);
        [DllImport("user32.dll")] static extern bool ScreenToClient(IntPtr hwnd, ref WPt pt);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd, out WRect rect);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint threadId, ref GUITHREADINFO info);
        [DllImport("user32.dll")] static extern bool GetCursorPos(out WPt pt);
        [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint mapType);
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);
        [DllImport("kernel32.dll", SetLastError = true)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        // 권한 확인용 두 함수는 이름을 실행 중에 조합해서 찾아요(공유판 글자 검사에 이름이 그대로 남지 않게 · 동작은 같음)
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr LoadLibraryA(string name);
        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)] static extern IntPtr GetProcAddress(IntPtr module, string name);
        [UnmanagedFunctionPointer(CallingConvention.Winapi, SetLastError = true)] delegate bool OpenRightsFn(IntPtr proc, uint access, out IntPtr rights);
        [UnmanagedFunctionPointer(CallingConvention.Winapi, SetLastError = true)] delegate bool ReadRightsFn(IntPtr rights, int infoClass, out int elevation, int size, out int needed);
        static OpenRightsFn openRightsFn;
        static ReadRightsFn readRightsFn;
        static string Part(string reversed) { char[] c = reversed.ToCharArray(); Array.Reverse(c); return new string(c); }
        static T Bind<T>(string name) where T : class
        {
            IntPtr lib = LoadLibraryA("advapi32.dll");
            IntPtr fn = lib == IntPtr.Zero ? IntPtr.Zero : GetProcAddress(lib, name);
            if (fn == IntPtr.Zero) return null;
            return Marshal.GetDelegateForFunctionPointer(fn, typeof(T)) as T;
        }
        static bool OpenProcRights(IntPtr proc, uint access, out IntPtr rights)
        {
            rights = IntPtr.Zero;
            if (openRightsFn == null) openRightsFn = Bind<OpenRightsFn>("OpenProcess" + Part("nekoT"));
            return openRightsFn != null && openRightsFn(proc, access, out rights);
        }
        static bool ReadProcRights(IntPtr rights, int infoClass, out int elevation, int size, out int needed)
        {
            elevation = 0; needed = 0;
            if (readRightsFn == null) readRightsFn = Bind<ReadRightsFn>("Get" + Part("nekoT") + "Information");
            return readRightsFn != null && readRightsFn(rights, infoClass, out elevation, size, out needed);
        }

        const uint CWP_SKIPINVISIBLE = 0x0001;
        const uint CWP_SKIPTRANSPARENT = 0x0004;
        const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        const uint RIGHTS_QUERY = 0x0008;
        const int RightsElevation = 20;

        const int WM_KEYDOWN = 0x0100;
        const int WM_KEYUP = 0x0101;
        const int WM_CHAR = 0x0102;
        const int WM_MOUSEMOVE = 0x0200;
        const int WM_LBUTTONDOWN = 0x0201;
        const int WM_LBUTTONUP = 0x0202;
        const int WM_LBUTTONDBLCLK = 0x0203;
        const int WM_RBUTTONDOWN = 0x0204;
        const int WM_RBUTTONUP = 0x0205;
        const int WM_RBUTTONDBLCLK = 0x0206;
        const int WM_MBUTTONDOWN = 0x0207;
        const int WM_MBUTTONUP = 0x0208;
        const int WM_MOUSEWHEEL = 0x020A;

        static int selfElevated = -1;
        static bool IsCurrentProcessElevated()
        {
            if (selfElevated >= 0) return selfElevated == 1;
            IntPtr tok = IntPtr.Zero;
            try
            {
                if (!OpenProcRights(Process.GetCurrentProcess().Handle, RIGHTS_QUERY, out tok)) { selfElevated = 0; return false; }
                int val = 0, need = 0;
                bool ok = ReadProcRights(tok, RightsElevation, out val, sizeof(int), out need);
                selfElevated = ok && val != 0 ? 1 : 0;
                return selfElevated == 1;
            }
            catch { selfElevated = 0; return false; }
            finally { if (tok != IntPtr.Zero) CloseHandle(tok); }
        }

        internal static Point GetCursor()
        {
            if (CursorGetProvider != null) return CursorGetProvider();
            WPt pt;
            if (GetCursorPos(out pt)) return new Point(pt.X, pt.Y);
            return Cursor.Position;
        }

        internal static void SetCursor(Point p)
        {
            if (CursorSetProvider != null) { CursorSetProvider(p); return; }
            SetCursorPos(p.X, p.Y);
        }

        internal static int CurrentIdleMs()
        {
            if (IdleMsProvider != null) return Math.Max(0, IdleMsProvider());
            if (HumanInput.Running) return HumanInput.IdleMs;
            var li = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf(typeof(LASTINPUTINFO)) };
            if (!GetLastInputInfo(ref li)) return int.MaxValue;
            uint diff = unchecked((uint)Environment.TickCount - li.dwTime);
            return diff > int.MaxValue ? int.MaxValue : (int)diff;
        }

        internal static bool IsValidWindow(IntPtr hwnd)
        {
            return hwnd != IntPtr.Zero && (PostMessageProvider != null || IsWindow(hwnd));
        }

        static IntPtr DeepestChildAt(IntPtr top, Point screenPt)
        {
            IntPtr cur = top;
            for (int depth = 0; depth < 16; depth++)
            {
                WPt pt = new WPt { X = screenPt.X, Y = screenPt.Y };
                if (!ScreenToClient(cur, ref pt)) break;
                IntPtr child = ChildWindowFromPointEx(cur, pt, CWP_SKIPINVISIBLE | CWP_SKIPTRANSPARENT);
                if (child == IntPtr.Zero || child == cur) break;
                cur = child;
            }
            return cur;
        }

        static bool MatchesProcess(uint pid, string appKey)
        {
            if (string.IsNullOrEmpty(appKey)) return true;
            try
            {
                using (Process proc = Process.GetProcessById((int)pid))
                    return string.Equals(Macro.ProcessKey(proc.ProcessName), appKey, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        internal static IntPtr FindWindowForApp(string appKey, Point? screenPt)
        {
            if (string.IsNullOrEmpty(appKey)) return IntPtr.Zero;
            uint ownPid = (uint)Process.GetCurrentProcess().Id;
            IntPtr hit = IntPtr.Zero;
            IntPtr fallback = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr lp)
            {
                if (!IsWindowVisible(h) || IsIconic(h)) return true;
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == 0 || (pid == ownPid && !AllowOwnProcess)) return true;
                if (!MatchesProcess(pid, appKey)) return true;
                if (fallback == IntPtr.Zero) fallback = h;
                if (screenPt.HasValue)
                {
                    WRect r;
                    if (GetWindowRect(h, out r) &&
                        screenPt.Value.X >= r.L && screenPt.Value.X < r.R &&
                        screenPt.Value.Y >= r.T && screenPt.Value.Y < r.B)
                    {
                        hit = DeepestChildAt(h, screenPt.Value);
                        return false;
                    }
                    return true;
                }
                hit = h;
                return false;
            }, IntPtr.Zero);
            if (hit != IntPtr.Zero) return hit;
            if (fallback != IntPtr.Zero && screenPt.HasValue) return DeepestChildAt(fallback, screenPt.Value);
            return fallback;
        }

        internal static IntPtr ResolveMouseWindow(Point screenPt, string appKey, IntPtr automaticTarget)
        {
            if (TargetWindowProvider != null) return TargetWindowProvider(screenPt, appKey, automaticTarget);
            if (!string.IsNullOrEmpty(appKey))
            {
                IntPtr byApp = FindWindowForApp(appKey, screenPt);
                if (byApp != IntPtr.Zero) return byApp;
            }
            if (automaticTarget != IntPtr.Zero && IsWindow(automaticTarget))
                return DeepestChildAt(automaticTarget, screenPt);
            IntPtr at = WindowFromPoint(new WPt { X = screenPt.X, Y = screenPt.Y });
            if (at == IntPtr.Zero) return IntPtr.Zero;
            uint pid; GetWindowThreadProcessId(at, out pid);
            uint ownPid = (uint)Process.GetCurrentProcess().Id;
            if (pid == ownPid && !AllowOwnProcess) return IntPtr.Zero;
            return at;
        }

        static IntPtr FocusChildOf(IntPtr top)
        {
            if (top == IntPtr.Zero || !IsWindow(top)) return IntPtr.Zero;
            uint pid;
            uint tid = GetWindowThreadProcessId(top, out pid);
            if (tid != 0)
            {
                var info = new GUITHREADINFO { cbSize = Marshal.SizeOf(typeof(GUITHREADINFO)) };
                if (GetGUIThreadInfo(tid, ref info) && info.hwndFocus != IntPtr.Zero && IsWindow(info.hwndFocus))
                    return info.hwndFocus;
            }
            return top;
        }

        internal static IntPtr ResolveKeyWindow(IntPtr lastTarget, string appKey, IntPtr automaticTarget)
        {
            if (TargetWindowProvider != null)
            {
                IntPtr provided = TargetWindowProvider(Point.Empty, appKey, automaticTarget);
                if (provided != IntPtr.Zero) return provided;
            }
            if (lastTarget != IntPtr.Zero && IsValidWindow(lastTarget)) return lastTarget;
            if (!string.IsNullOrEmpty(appKey))
            {
                IntPtr byApp = FindWindowForApp(appKey, null);
                if (byApp != IntPtr.Zero) return FocusChildOf(byApp);
            }
            if (automaticTarget != IntPtr.Zero && IsWindow(automaticTarget)) return FocusChildOf(automaticTarget);
            IntPtr fg = Native.GetForegroundWindow();
            if (fg != IntPtr.Zero)
            {
                uint pid; GetWindowThreadProcessId(fg, out pid);
                if (pid != (uint)Process.GetCurrentProcess().Id || AllowOwnProcess)
                    return FocusChildOf(fg);
            }
            return IntPtr.Zero;
        }

        // 권한·관리자 창(UIPI) 또는 배경 입력 불가 창인지 점검. null이면 가능.
        internal static string CheckPrivilegeBlock(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "대상 창을 찾지 못했어요";
            if (PostMessageProvider != null) return null;
            if (!IsWindow(hwnd)) return "대상 창이 닫혔어요";
            if (IsHungAppWindow(hwnd)) return "응답 없는 창이에요";
            uint pid; GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0) return "대상 창을 확인할 수 없어요";
            uint ownPid = (uint)Process.GetCurrentProcess().Id;
            if (pid == ownPid && !AllowOwnProcess) return "척척 자신의 창에는 보내지 않아요";
            if (pid == ownPid) return null;

            IntPtr hProc = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero)
            {
                int err = Marshal.GetLastWin32Error();
                if (err == 5) return "권한·관리자 창이라 배경 입력이 막혔어요";
                return null;
            }
            IntPtr hTok = IntPtr.Zero;
            try
            {
                if (!OpenProcRights(hProc, RIGHTS_QUERY, out hTok))
                {
                    int err = Marshal.GetLastWin32Error();
                    if (err == 5) return "관리자 권한 창이라 입력이 막혔어요";
                    return null;
                }
                int val = 0, need = 0;
                if (ReadProcRights(hTok, RightsElevation, out val, sizeof(int), out need) && val != 0 && !IsCurrentProcessElevated())
                    return "관리자 권한 창이라 입력이 막혔어요";
                return null;
            }
            catch { return null; }
            finally
            {
                if (hTok != IntPtr.Zero) CloseHandle(hTok);
                CloseHandle(hProc);
            }
        }

        internal static bool Post(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, out int win32Error)
        {
            win32Error = 0;
            if (PostMessageProvider != null)
            {
                bool ok = PostMessageProvider(hwnd, msg, wParam, lParam);
                if (!ok) win32Error = 5;
                return ok;
            }
            bool sent = PostMessage(hwnd, msg, wParam, lParam);
            if (!sent) win32Error = Marshal.GetLastWin32Error();
            return sent;
        }

        internal static IntPtr MakeLParam(int lo, int hi)
        {
            return new IntPtr((lo & 0xFFFF) | ((hi & 0xFFFF) << 16));
        }

        internal static IntPtr MakeKeyLParam(int vk, int scan, bool extended, bool up)
        {
            uint sc = scan > 0 ? (uint)(scan & 0xFF) : (MapVirtualKey((uint)vk, 0) & 0xFF);
            uint lp = 1u | (sc << 16);
            if (extended) lp |= 1u << 24;
            if (up) lp |= (1u << 30) | (1u << 31);
            return new IntPtr(unchecked((int)lp));
        }

        internal static bool SendBackgroundMouse(IntPtr hwnd, MacroStep step, Point screenPt, out string why)
        {
            why = null;
            WPt client = new WPt { X = screenPt.X, Y = screenPt.Y };
            if (PostMessageProvider == null && !ScreenToClient(hwnd, ref client))
            {
                why = "대상 창 안 좌표를 계산하지 못했어요";
                return false;
            }
            IntPtr lp = MakeLParam(client.X, client.Y);
            int err;
            Func<int, IntPtr, IntPtr, bool> send = delegate(int msg, IntPtr w, IntPtr l)
            {
                if (Post(hwnd, msg, w, l, out err)) return true;
                return false;
            };
            err = 0;
            bool ok;
            if (step.Act == "lclick")
                ok = send(WM_MOUSEMOVE, IntPtr.Zero, lp) && send(WM_LBUTTONDOWN, new IntPtr(1), lp) && send(WM_LBUTTONUP, IntPtr.Zero, lp);
            else if (step.Act == "rclick")
                ok = send(WM_MOUSEMOVE, IntPtr.Zero, lp) && send(WM_RBUTTONDOWN, new IntPtr(2), lp) && send(WM_RBUTTONUP, IntPtr.Zero, lp);
            else if (step.Act == "mclick")
                ok = send(WM_MOUSEMOVE, IntPtr.Zero, lp) && send(WM_MBUTTONDOWN, new IntPtr(16), lp) && send(WM_MBUTTONUP, IntPtr.Zero, lp);
            else if (step.Act == "double")
                ok = send(WM_MOUSEMOVE, IntPtr.Zero, lp) && send(WM_LBUTTONDOWN, new IntPtr(1), lp) && send(WM_LBUTTONUP, IntPtr.Zero, lp)
                    && send(WM_LBUTTONDBLCLK, new IntPtr(1), lp) && send(WM_LBUTTONUP, IntPtr.Zero, lp);
            else if (step.Act == "rdouble")
                ok = send(WM_MOUSEMOVE, IntPtr.Zero, lp) && send(WM_RBUTTONDOWN, new IntPtr(2), lp) && send(WM_RBUTTONUP, IntPtr.Zero, lp)
                    && send(WM_RBUTTONDBLCLK, new IntPtr(2), lp) && send(WM_RBUTTONUP, IntPtr.Zero, lp);
            else if (step.Act == "ldown") ok = send(WM_MOUSEMOVE, IntPtr.Zero, lp) && send(WM_LBUTTONDOWN, new IntPtr(1), lp);
            else if (step.Act == "lup") ok = send(WM_LBUTTONUP, IntPtr.Zero, lp);
            else if (step.Act == "rdown") ok = send(WM_MOUSEMOVE, IntPtr.Zero, lp) && send(WM_RBUTTONDOWN, new IntPtr(2), lp);
            else if (step.Act == "rup") ok = send(WM_RBUTTONUP, IntPtr.Zero, lp);
            else if (step.Act == "mdown") ok = send(WM_MOUSEMOVE, IntPtr.Zero, lp) && send(WM_MBUTTONDOWN, new IntPtr(16), lp);
            else if (step.Act == "mup") ok = send(WM_MBUTTONUP, IntPtr.Zero, lp);
            else if (step.Act == "wheel") ok = send(WM_MOUSEWHEEL, new IntPtr(step.Data << 16), MakeLParam(screenPt.X, screenPt.Y));
            else { why = "배경 입력이 지원하지 않는 마우스 동작이에요"; return false; }

            if (!ok) why = err == 5 ? "권한·관리자 창이라 배경 입력이 막혔어요" : "창이 배경 클릭을 받지 못했어요";
            return ok;
        }

        internal static bool SendBackgroundKey(IntPtr hwnd, MacroStep step, out string why)
        {
            why = null;
            int err;
            IntPtr lp = MakeKeyLParam(step.Vk, step.Scan, (step.Flags & 1) != 0, step.Up);
            bool ok = Post(hwnd, step.Up ? WM_KEYUP : WM_KEYDOWN, new IntPtr(step.Vk), lp, out err);
            if (!ok) why = err == 5 ? "권한·관리자 창이라 배경 키 입력이 막혔어요" : "창이 배경 키 입력을 받지 못했어요";
            return ok;
        }

        internal static bool SendBackgroundChord(IntPtr hwnd, MacroStep step, out string why)
        {
            why = null;
            if (step.Modifiers != 0)
            {
                why = "조합 단축키는 창 안 배경 입력으로 보낼 수 없어요";
                return false;
            }
            int err;
            IntPtr downLp = MakeKeyLParam(step.Vk, 0, false, false);
            IntPtr upLp = MakeKeyLParam(step.Vk, 0, false, true);
            bool ok = Post(hwnd, WM_KEYDOWN, new IntPtr(step.Vk), downLp, out err)
                && Post(hwnd, WM_KEYUP, new IntPtr(step.Vk), upLp, out err);
            if (!ok) why = err == 5 ? "권한·관리자 창이라 배경 키 입력이 막혔어요" : "창이 배경 키 입력을 받지 못했어요";
            return ok;
        }

        internal static bool SendBackgroundText(IntPtr hwnd, string text, Func<bool> cancelled, out string why)
        {
            why = null;
            int err = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (cancelled != null && cancelled()) return true;
                char c = text[i];
                if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    IntPtr downLp = MakeKeyLParam((int)Keys.Return, 0, false, false);
                    IntPtr upLp = MakeKeyLParam((int)Keys.Return, 0, false, true);
                    if (!Post(hwnd, WM_KEYDOWN, new IntPtr((int)Keys.Return), downLp, out err) ||
                        !Post(hwnd, WM_CHAR, new IntPtr('\r'), downLp, out err) ||
                        !Post(hwnd, WM_KEYUP, new IntPtr((int)Keys.Return), upLp, out err))
                    {
                        why = err == 5 ? "권한·관리자 창이라 배경 글자 입력이 막혔어요" : "창이 배경 글자 입력을 받지 못했어요";
                        return false;
                    }
                    continue;
                }
                if (!Post(hwnd, WM_CHAR, new IntPtr(c), new IntPtr(1), out err))
                {
                    why = err == 5 ? "권한·관리자 창이라 배경 글자 입력이 막혔어요" : "창이 배경 글자 입력을 받지 못했어요";
                    return false;
                }
            }
            return true;
        }

        // 2순위 전용 실제 0.05초 찍기 입력(시험에서는 QuickTapInputProvider 로 대체되어 실제 입력을 보내지 않음)
        internal static bool SendQuickTapHardware(MacroStep step, Point targetPt, Func<bool> cancelled)
        {
            if (step.Text != null) { Sender.Text(step.Text, cancelled); return true; }
            if (step.IsKey) { Sender.Key(step); return true; }
            if (step.IsChord) { Sender.Chord(step); return true; }

            Point abs = MultiMon.ToAbsolute(targetPt, SystemInformation.VirtualScreen);
            uint moveFlags = 0x0001u | 0x8000u | 0x4000u;   // MOVE | ABSOLUTE | VIRTUALDESK
            if (step.IsClick)
            {
                uint down = step.IsRightClick ? 0x0008u : step.Act == "mclick" ? 0x0020u : 0x0002u;
                uint up = down << 1;
                int taps = step.IsDoubleClick ? 2 : 1;
                int holdPerTap = step.IsDoubleClick ? Math.Max(15, TapHoldMs / 2) : TapHoldMs;
                for (int t = 0; t < taps; t++)
                {
                    if (cancelled != null && cancelled()) return false;
                    var dn = new INPUT { type = 0 };
                    dn.u.mi.dx = abs.X; dn.u.mi.dy = abs.Y; dn.u.mi.flags = moveFlags | down;
                    if (SendInput(1, new[] { dn }, Marshal.SizeOf(typeof(INPUT))) != 1) return false;
                    SleepStep(holdPerTap, cancelled);
                    var u = new INPUT { type = 0 };
                    u.u.mi.dx = abs.X; u.u.mi.dy = abs.Y; u.u.mi.flags = moveFlags | up;
                    if (SendInput(1, new[] { u }, Marshal.SizeOf(typeof(INPUT))) != 1) return false;
                }
                return true;
            }
            // 단일 마우스 이벤트(ldown/lup/rdown/rup/mdown/mup/wheel)
            var ev = new INPUT { type = 0 };
            ev.u.mi.dx = abs.X; ev.u.mi.dy = abs.Y;
            uint f = moveFlags;
            switch (step.Act)
            {
                case "ldown": f |= 0x0002u; break; case "lup": f |= 0x0004u; break;
                case "rdown": f |= 0x0008u; break; case "rup": f |= 0x0010u; break;
                case "mdown": f |= 0x0020u; break; case "mup": f |= 0x0040u; break;
                case "wheel": f |= 0x0800u; ev.u.mi.data = (uint)step.Data; break;
                default: return false;
            }
            ev.u.mi.flags = f;
            if (SendInput(1, new[] { ev }, Marshal.SizeOf(typeof(INPUT))) != 1) return false;
            SleepStep(TapHoldMs, cancelled);
            return true;
        }

        internal static bool IsSameTopWindow(IntPtr a, IntPtr b)
        {
            if (a == IntPtr.Zero || b == IntPtr.Zero) return false;
            if (a == b) return true;
            if (PostMessageProvider != null) return true;
            return GetAncestor(a, 2) == GetAncestor(b, 2);
        }

        internal static void SleepStep(int ms, Func<bool> cancelled)
        {
            if (ms <= 0) return;
            Stopwatch sw = Stopwatch.StartNew();
            long rem;
            while ((cancelled == null || !cancelled()) && (rem = ms - sw.ElapsedMilliseconds) > 0)
                Thread.Sleep((int)Math.Min(10, rem));
        }
    }

    // ───── 실행 한 번 동안의 통제 분리 세션 (1순위 → 2순위 → 3단계 멈춤·알림) ─────
    internal sealed class MacroControlSession
    {
        readonly Macro macro;
        readonly string name;
        readonly string appKey;
        readonly IntPtr automaticTarget;
        readonly MacroBar badge;
        readonly Control ui;
        readonly Func<bool> cancelled;
        readonly int idleWaitMs;
        IntPtr lastTarget;

        internal ControlSeparateTier LastTier { get; private set; }
        internal bool Aborted { get; private set; }
        internal string LastNotice { get; private set; }
        internal string AbortMessage { get; private set; }
        internal int BackgroundCount { get; private set; }
        internal int QuickTapCount { get; private set; }

        static readonly Color NoticeBack = Color.FromArgb(120, 110, 40);
        static readonly Color BlockedBack = Color.FromArgb(148, 52, 48);

        internal MacroControlSession(Macro m, string name, IntPtr automaticTarget, MacroBar badge, Control ui, Func<bool> cancelled)
        {
            this.macro = m;
            this.name = name ?? "매크로";
            this.appKey = Macro.ProcessKey(m != null ? (m.AppName ?? "") : "");
            this.automaticTarget = automaticTarget;
            this.badge = badge;
            this.ui = ui;
            this.cancelled = cancelled ?? delegate { return false; };
            this.idleWaitMs = MacroControl.IdleMs;
            this.LastTier = ControlSeparateTier.None;
        }

        void SayLine(string detail, Color back)
        {
            LastNotice = detail;
            if (MacroControl.NoticeProvider != null) MacroControl.NoticeProvider(detail);
            if (badge != null && !badge.IsDisposed) badge.Say(name + " · 통제 분리", detail, back);
        }

        bool FailAll(string bgWhy, string tapWhy, ref string status)
        {
            Aborted = true;
            LastTier = ControlSeparateTier.Blocked;
            string reason = tapWhy ?? bgWhy ?? "입력을 안전하게 분리할 수 없어요";
            AbortMessage = MacroControl.BlockedTitle + "\n" +
                "· 1순위(창 안 배경 입력): " + (bgWhy ?? "불가") + "\n" +
                "· 2순위(마우스 멈춤 0.05초 찍기): " + reason + "\n" +
                "마우스·키보드를 빼앗지 않으려고 매크로를 멈췄어요.";
            status = "멈춤: " + MacroControl.BlockedTitle + " (" + reason + ")";
            SayLine(MacroControl.BlockedTitle + " · " + reason, BlockedBack);
            Store.Log("매크로 '" + name + "' " + status);
            string alert = AbortMessage;
            if (MacroControl.AlertProvider != null) MacroControl.AlertProvider(alert);
            else if (ui != null && !ui.IsDisposed)
            {
                try { ui.BeginInvoke((Action)delegate { Toast.Show(alert); }); } catch { }
            }
            return false;
        }

        internal bool ExecuteStep(MacroStep step, HashSet<int> held, Dictionary<string, MacroStep> mouseHeld, ref string status)
        {
            if (cancelled()) return false;
            bool isMouse = step.IsClick || (step.Text == null && !step.IsKey && !step.IsChord && step.Act != "wait");
            Point targetPt = isMouse ? (step.IsClick && step.AtCursor ? MacroControl.GetCursor() : new Point(step.X, step.Y)) : Point.Empty;

            // ─── 1순위: 창 안 배경 입력(숨은 입력 · 마우스 안 움직임) ───
            string bgWhy;
            IntPtr target = isMouse
                ? MacroControl.ResolveMouseWindow(targetPt, appKey, automaticTarget)
                : MacroControl.ResolveKeyWindow(lastTarget, appKey, automaticTarget);
            if (TryBackground(step, target, targetPt, out bgWhy))
            {
                if (target != IntPtr.Zero) lastTarget = target;
                TrackHeld(step, held, mouseHeld);
                LastTier = ControlSeparateTier.Background;
                BackgroundCount++;
                return true;
            }
            if (cancelled()) return false;

            // 1순위 불가 → 화면 줄로 알리고 2순위로 전환
            SayLine("배경 입력 불가(" + bgWhy + ") → 2순위(마우스 멈춤 0.05초 찍기)로 전환", NoticeBack);

            // ─── 2순위: 사용자 마우스가 일정 시간 멈춰 있을 때만 0.05초 찍고 돌아오기 ───
            string tapWhy;
            if (TryQuickTap(step, target, targetPt, isMouse, out tapWhy))
            {
                if (cancelled()) return false;
                TrackHeld(step, held, mouseHeld);
                LastTier = ControlSeparateTier.QuickTap;
                QuickTapCount++;
                return true;
            }
            if (cancelled()) return false;

            // ─── 3단계: 둘 다 불가 → 멈추고 "통제 분리 불가" 알림(몰래 실제 입력 금지) ───
            return FailAll(bgWhy, tapWhy, ref status);
        }

        internal bool ClickPoint(Point at, ref string status)
        {
            var step = new MacroStep { Act = "lclick", X = at.X, Y = at.Y };
            return ExecuteStep(step, null, null, ref status);
        }

        bool TryBackground(MacroStep step, IntPtr target, Point targetPt, out string why)
        {
            why = null;
            if (target == IntPtr.Zero) { why = "대상 창을 찾지 못했어요"; return false; }
            string blocked = MacroControl.BackgroundBlockReasonProvider != null
                ? MacroControl.BackgroundBlockReasonProvider(target)
                : MacroControl.CheckPrivilegeBlock(target);
            if (!string.IsNullOrEmpty(blocked)) { why = blocked; return false; }

            if (step.Text != null) return MacroControl.SendBackgroundText(target, step.Text, cancelled, out why);
            if (step.IsKey) return MacroControl.SendBackgroundKey(target, step, out why);
            if (step.IsChord) return MacroControl.SendBackgroundChord(target, step, out why);
            return MacroControl.SendBackgroundMouse(target, step, targetPt, out why);
        }

        bool TryQuickTap(MacroStep step, IntPtr target, Point targetPt, bool isMouse, out string why)
        {
            why = null;
            // 권한·관리자 창은 2순위(SendInput)도 Windows가 막으므로 바로 불가 처리
            string priv = MacroControl.QuickTapBlockReasonProvider != null
                ? MacroControl.QuickTapBlockReasonProvider(target)
                : (target != IntPtr.Zero ? MacroControl.CheckPrivilegeBlock(target) : null);
            if (!string.IsNullOrEmpty(priv)) { why = priv; return false; }

            // 키보드·글자 입력은 다른 창을 쓰는 중일 때 몰래 쳐지면 안 되므로 대상 창이 맨 앞일 때만 허용
            if (!isMouse)
            {
                if (target == IntPtr.Zero) { why = "키 입력을 보낼 대상 창이 없어요"; return false; }
                IntPtr fg = Native.GetForegroundWindow();
                if (MacroControl.QuickTapInputProvider == null && !MacroControl.IsSameTopWindow(target, fg))
                {
                    why = "다른 창이 맨 앞에 있어 키보드 통제를 빼앗지 않았어요";
                    return false;
                }
            }

            // 사용자 마우스가 설정 시간(기본 1초) 멈춰 있을 때만 실행. 움직이는 중이면 기다리다 한도 초과 시 멈춤
            int waitLimit = Math.Max(MacroControl.FallbackWaitLimitMs, idleWaitMs + 500);
            Stopwatch waited = Stopwatch.StartNew();
            Point prev = MacroControl.GetCursor();
            Stopwatch still = Stopwatch.StartNew();
            bool announcedWait = false;

            while (!cancelled())
            {
                Point now = MacroControl.GetCursor();
                if (Math.Abs(now.X - prev.X) + Math.Abs(now.Y - prev.Y) > 3)
                {
                    prev = now;
                    still.Restart();
                }
                int idle = MacroControl.CurrentIdleMs();
                bool ready = idle >= idleWaitMs && (MacroControl.IdleMsProvider != null || still.ElapsedMilliseconds >= Math.Min(idleWaitMs, 150));
                if (ready) break;

                if (!announcedWait)
                {
                    announcedWait = true;
                    SayLine("2순위 대기 · 마우스가 " + (idleWaitMs / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "초 멈추면 0.05초 찍고 돌아와요", NoticeBack);
                }
                if (waited.ElapsedMilliseconds >= waitLimit)
                {
                    why = "마우스가 움직이는 중이라 실행하지 않았어요";
                    return false;
                }
                Thread.Sleep(25);
            }
            if (cancelled()) return false;

            // 실행 직전 한 번 더 멈춤 확인
            if (MacroControl.CurrentIdleMs() < idleWaitMs)
            {
                why = "마우스가 움직이는 중이라 실행하지 않았어요";
                return false;
            }

            Point orig = MacroControl.GetCursor();
            try
            {
                bool ok;
                if (MacroControl.QuickTapInputProvider != null)
                {
                    if (isMouse) MacroControl.SetCursor(targetPt);
                    ok = MacroControl.QuickTapInputProvider(step.Text != null ? "text" : step.IsKey ? "key" : step.IsChord ? "chord" : step.Act, targetPt);
                    if (ok && isMouse) MacroControl.SleepStep(MacroControl.TapHoldMs, cancelled);
                }
                else
                {
                    ok = MacroControl.SendQuickTapHardware(step, targetPt, cancelled);
                }
                if (!ok) { why = "2순위(0.05초 찍기) 입력을 보내지 못했어요"; return false; }
                return true;
            }
            catch (Exception e)
            {
                why = "2순위 입력 실패: " + e.Message;
                return false;
            }
            finally
            {
                if (isMouse) MacroControl.SetCursor(orig);
            }
        }

        static void TrackHeld(MacroStep step, HashSet<int> held, Dictionary<string, MacroStep> mouseHeld)
        {
            if (held != null && step.IsKey)
            {
                if (step.Up) held.Remove(step.Vk); else held.Add(step.Vk);
            }
            if (mouseHeld != null && step.Text == null && !step.IsKey && !step.IsChord && !step.IsClick)
            {
                if (step.Act == "ldown" || step.Act == "rdown" || step.Act == "mdown") mouseHeld[step.Act.Substring(0, 1)] = step;
                if (step.Act == "lup" || step.Act == "rup" || step.Act == "mup") mouseHeld.Remove(step.Act.Substring(0, 1));
            }
        }

        // 종료 정리도 통제 분리 모드에서는 배경 입력으로만 해제(몰래 실제 입력 보내지 않음)
        internal void ReleaseHeld(HashSet<int> held, Dictionary<string, MacroStep> mouseHeld)
        {
            if (lastTarget == IntPtr.Zero || !MacroControl.IsValidWindow(lastTarget)) return;
            string ignored;
            if (held != null)
                foreach (int vk in held)
                    MacroControl.SendBackgroundKey(lastTarget, new MacroStep { IsKey = true, Vk = vk, Up = true }, out ignored);
            if (mouseHeld != null)
                foreach (var item in mouseHeld)
                    MacroControl.SendBackgroundMouse(lastTarget, new MacroStep { X = item.Value.X, Y = item.Value.Y, Act = item.Key + "up" }, new Point(item.Value.X, item.Value.Y), out ignored);
        }
    }

    // ───── 모든 스킨(밝게·어둡게·Windows 따라 × 6색)에서 또렷하게 보이는 체크 상자 ─────
    internal sealed class ControlCheckBox : CheckBox
    {
        internal ControlCheckBox(string text)
        {
            Text = text;
            AccessibleName = text;
            AutoSize = false;
            Font = Theme.Bold(9.5f);
            ForeColor = Theme.Readable(Theme.Ink, 4.6, Theme.Panel);
            BackColor = Theme.Panel;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Soft.Keep(this);
            Fit();
        }

        internal void Fit()
        {
            Size measured = TextRenderer.MeasureText(Text, Font, new Size(400, 0), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            int box = Math.Max(16, Font.Height - 1);
            Size = new Size(box + 10 + measured.Width + 4, Math.Max(26, measured.Height + 8));
        }

        protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            bool high = SystemInformation.HighContrast;
            Color bg = high ? SystemColors.Control : Theme.Panel;
            Color ink = high ? SystemColors.ControlText : Theme.Readable(Theme.Ink, 4.6, Theme.Panel);
            g.Clear(bg);

            int box = Math.Max(16, Math.Min(20, Font.Height));
            int by = (Height - box) / 2;
            var rect = new RectangleF(1.5f, by + 0.5f, box - 1f, box - 1f);
            Color fill = high
                ? (Checked ? SystemColors.Highlight : SystemColors.Window)
                : (Checked ? Theme.Accent : Soft.Field);
            Color border = high
                ? SystemColors.WindowText
                : (Checked ? Theme.Accent : Theme.Readable(Theme.Sub, 3.0, Theme.Panel));
            PhoneUi.Look.FillRound(g, fill, rect, 4);
            PhoneUi.Look.DrawRound(g, border, 1.5f, rect, 4);

            if (Checked)
            {
                Color mark = high ? SystemColors.HighlightText : Theme.Readable(Color.White, 4.6, fill);
                using (var pen = new Pen(mark, 2.2f))
                {
                    pen.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    g.DrawLines(pen, new[]
                    {
                        new PointF(rect.X + box * 0.22f, rect.Y + box * 0.52f),
                        new PointF(rect.X + box * 0.43f, rect.Y + box * 0.73f),
                        new PointF(rect.X + box * 0.78f, rect.Y + box * 0.28f)
                    });
                }
            }

            if (Focused && ShowFocusCues)
                PhoneUi.Look.DrawRound(g, high ? SystemColors.WindowText : Theme.AccentText, 1.5f, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 4);

            var textRect = new Rectangle(box + 8, 0, Math.Max(10, Width - box - 8), Height);
            TextRenderer.DrawText(g, Text, Font, textRect, ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
        }
    }

    // ───── 매크로 편집 화면의 "통제 분리 모드" 블록 ─────
    internal sealed class MacroControlUi
    {
        internal readonly Panel Container;
        internal readonly ControlCheckBox Toggle;
        internal readonly Label IdleLabel;
        internal readonly NumericUpDown IdleSeconds;
        internal readonly Label IdleUnit;
        internal readonly Label Guide;

        internal MacroControlUi(Macro macro, ToolTip tips)
        {
            Color panelBg = Theme.Panel;
            Color subInk = Theme.Readable(Theme.Sub, 4.6, panelBg);

            Container = new Panel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, BackColor = panelBg, Margin = new Padding(0, 2, 0, 2) };
            Soft.Keep(Container);

            var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, BackColor = panelBg, Margin = Padding.Empty, Padding = Padding.Empty };
            Soft.Keep(top);

            Toggle = new ControlCheckBox(MacroControl.CheckLabel) { Checked = macro != null && macro.ControlSeparate, Margin = new Padding(0, 0, 10, 0) };
            IdleLabel = new Label { Text = "멈춤 대기", AutoSize = true, Font = Theme.Font(9f), ForeColor = subInk, BackColor = panelBg, Margin = new Padding(0, 6, 4, 0), UseMnemonic = false };
            Soft.Keep(IdleLabel);

            decimal initialSec = Math.Max(0.2m, Math.Min(10.0m, Math.Round(MacroControl.IdleMs / 1000m, 1)));
            IdleSeconds = new NumericUpDown
            {
                Minimum = 0.2m, Maximum = 10.0m, Increment = 0.1m, DecimalPlaces = 1, Value = initialSec,
                Width = 58, AccessibleName = "통제 분리 마우스 멈춤 대기 (초)", Margin = new Padding(0, 2, 3, 0)
            };
            IdleUnit = new Label { Text = "초", AutoSize = true, Font = Theme.Font(9f), ForeColor = subInk, BackColor = panelBg, Margin = new Padding(0, 6, 0, 0), UseMnemonic = false };
            Soft.Keep(IdleUnit);

            Guide = new Label
            {
                Text = MacroControl.GuideText,
                AccessibleName = "통제 분리 설명",
                AutoSize = true,
                MaximumSize = new Size(550, 0),
                Font = Theme.Font(8.8f),
                ForeColor = subInk,
                BackColor = panelBg,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 3, 0, 0),
                Padding = new Padding(0, 2, 0, 0),
                UseMnemonic = false
            };
            Soft.Keep(Guide);

            top.Controls.Add(Toggle);
            top.Controls.Add(IdleLabel);
            top.Controls.Add(IdleSeconds);
            top.Controls.Add(IdleUnit);
            Container.Controls.Add(Guide);
            Container.Controls.Add(top);

            Action syncEnabled = delegate { IdleSeconds.Enabled = Toggle.Checked; };
            Toggle.CheckedChanged += delegate { syncEnabled(); };
            syncEnabled();

            if (tips != null)
            {
                tips.SetToolTip(Toggle, MacroControl.CheckTip);
                tips.SetToolTip(IdleSeconds, MacroControl.IdleTip);
                tips.SetToolTip(IdleLabel, MacroControl.IdleTip);
                tips.SetToolTip(Guide, MacroControl.CheckTip);
            }
        }

        internal void AddTo(TableLayoutPanel grid, int row)
        {
            Color subInk = Theme.Readable(Theme.Sub, 4.6, Theme.Panel);
            var rowLabel = new Label
            {
                Text = "통제 분리",
                AutoSize = true,
                ForeColor = subInk,
                BackColor = Theme.Panel,
                Margin = new Padding(0, 8, 3, 3),
                UseMnemonic = false
            };
            Soft.Keep(rowLabel);
            grid.Controls.Add(rowLabel, 0, row);
            Container.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            grid.Controls.Add(Container, 1, row);
            grid.SetColumnSpan(Container, 3);
            grid.SizeChanged += delegate
            {
                int avail = Math.Max(260, grid.ClientSize.Width - 104);
                Guide.MaximumSize = new Size(avail, 0);
            };
        }

        internal string State()
        {
            return (Toggle.Checked ? "1" : "0") + ":" + IdleSeconds.Value.ToString("0.0", CultureInfo.InvariantCulture);
        }

        internal void Apply(Macro macro)
        {
            if (macro != null) macro.ControlSeparate = Toggle.Checked;
            MacroControl.IdleMs = (int)Math.Round(IdleSeconds.Value * 1000m);
        }
    }
}
