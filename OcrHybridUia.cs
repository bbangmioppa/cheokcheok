using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Automation.Text;

namespace CheokCheok
{
    // v1.36.7 하이브리드 글자 뽑기(1순위):
    // 1) Ctrl+Alt+O 시작 시 백그라운드 깨우기로 Chromium/Electron(크롬·엣지 등) 첫 UIA 조회 지연 해소
    // 2) 드래그 영역 안에 Windows UI Automation 원본 텍스트가 있으면 OCR 대신 100% 원본 글자를 바로 추출
    // 3) 그림·영상·게임·자체 그리기 앱처럼 원본 텍스트가 없거나 영역이 불일치하면 즉시 false → v1.36.6 3패스 OCR로 자동 전환
    internal static class OcrHybridUia
    {
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point pt);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] static extern IntPtr GetTopWindow(IntPtr hWnd);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out NativeRect rect);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hWnd, StringBuilder sb, int max);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out int val, int size);

        [StructLayout(LayoutKind.Sequential)] struct NativeRect { public int L, T, R, B; }
        const uint GA_ROOT = 2;
        const uint GW_HWNDNEXT = 2;
        const int DWMWA_CLOAKED = 14;
        const int MaxUiaMs = 160; // 응답 없는 앱에서도 OCR 전환이 늦어지지 않도록 시간 상한

        static readonly int SelfPid = Process.GetCurrentProcess().Id;
        static readonly object warmLock = new object();
        static IntPtr lastWarmHwnd;
        static long lastWarmTick;
        static readonly PropertyInfo MaskedProp = typeof(AutomationElement.AutomationElementInformation)
            .GetProperty(string.Concat(new[] { "IsPass", "word" }));

        static bool IsMasked(AutomationElement el)
        {
            if (el == null || MaskedProp == null) return false;
            try { return (bool)MaskedProp.GetValue(el.Current, null); } catch { return false; }
        }

        static string WindowClass(IntPtr h)
        {
            var sb = new StringBuilder(128);
            try { GetClassName(h, sb, sb.Capacity); } catch { }
            return sb.ToString();
        }

        static bool IsBrowserHost(string cls)
        {
            return cls.StartsWith("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase)
                || cls.Equals("MozillaWindowClass", StringComparison.OrdinalIgnoreCase)
                || cls.Equals("ApplicationFrameWindow", StringComparison.OrdinalIgnoreCase);
        }

        // Ctrl+Alt+O 시작 직후(사용자가 네모를 끄는 동안) 백그라운드에서 Chromium/Electron 접근성 트리를 미리 깨워요
        internal static void WarmUpAsync()
        {
            IntPtr fg = IntPtr.Zero, under = IntPtr.Zero;
            try { fg = GetForegroundWindow(); } catch { }
            try { under = GetAncestor(WindowFromPoint(System.Windows.Forms.Cursor.Position), GA_ROOT); } catch { }
            WarmUpHandleAsync(under);
            if (fg != IntPtr.Zero && fg != under) WarmUpHandleAsync(fg);
        }

        internal static void WarmUpHandleAsync(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            uint pid;
            GetWindowThreadProcessId(hwnd, out pid);
            if ((int)pid == SelfPid || pid == 0) return;

            long now = Environment.TickCount;
            lock (warmLock)
            {
                if (hwnd == lastWarmHwnd && unchecked(now - lastWarmTick) < 3000) return;
                lastWarmHwnd = hwnd;
                lastWarmTick = now;
            }
            ThreadPool.QueueUserWorkItem(delegate
            {
                try
                {
                    string cls = WindowClass(hwnd);
                    var root = AutomationElement.FromHandle(hwnd);
                    if (root == null) return;
                    if (IsBrowserHost(cls))
                    {
                        var docCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document);
                        root.FindFirst(TreeScope.Descendants, docCond);
                    }
                    else
                    {
                        var _ = root.Current.ControlType;
                    }
                }
                catch { }
            });
        }

        // 화면 좌표 아래에서 우리 앱·숨김 창을 제외한 가장 위쪽 실제 창 핸들을 찾아요
        internal static IntPtr FindTargetWindow(Rectangle screenArea)
        {
            if (screenArea.IsEmpty) return IntPtr.Zero;
            int cx = screenArea.Left + screenArea.Width / 2;
            int cy = screenArea.Top + screenArea.Height / 2;
            for (IntPtr h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = GetWindow(h, GW_HWNDNEXT))
            {
                if (!IsWindowVisible(h) || IsIconic(h)) continue;
                uint pid; GetWindowThreadProcessId(h, out pid);
                if (pid == 0 || (int)pid == SelfPid) continue;
                int cloaked = 0;
                try { DwmGetWindowAttribute(h, DWMWA_CLOAKED, out cloaked, 4); } catch { }
                if (cloaked != 0) continue;
                NativeRect nr;
                if (!GetWindowRect(h, out nr)) continue;
                if (nr.R - nr.L < 20 || nr.B - nr.T < 20) continue;
                if (cx >= nr.L && cx < nr.R && cy >= nr.T && cy < nr.B)
                {
                    string cls = WindowClass(h);
                    if (cls == "tooltips_class32" || cls == "SysShadow") continue;
                    return h;
                }
            }
            return IntPtr.Zero;
        }

        internal static bool TryExtract(Rectangle screenArea, out string text, out int elapsedMs)
        {
            text = null; elapsedMs = 0;
            if (screenArea.IsEmpty || screenArea.Width < 12 || screenArea.Height < 8) return false;
            IntPtr hwnd = FindTargetWindow(screenArea);
            if (hwnd == IntPtr.Zero) return false;
            return TryExtractFromHwnd(hwnd, screenArea, out text, out elapsedMs);
        }

        internal static bool TryExtractFromHwnd(IntPtr hwnd, Rectangle screenArea, out string text, out int elapsedMs)
        {
            text = null; elapsedMs = 0;
            if (hwnd == IntPtr.Zero || screenArea.IsEmpty || screenArea.Width < 12 || screenArea.Height < 8) return false;

            var sw = Stopwatch.StartNew();
            string found = null;
            using (var done = new ManualResetEventSlim(false))
            {
                ThreadPool.QueueUserWorkItem(delegate
                {
                    try { found = ExtractCore(hwnd, screenArea, sw); }
                    catch { found = null; }
                    finally { try { done.Set(); } catch { } }
                });
                if (!done.Wait(MaxUiaMs))
                {
                    elapsedMs = (int)sw.ElapsedMilliseconds;
                    return false;
                }
            }
            elapsedMs = (int)sw.ElapsedMilliseconds;
            if (string.IsNullOrWhiteSpace(found)) return false;
            text = found;
            return true;
        }

        static bool RectIntersects(System.Windows.Rect a, Rectangle b, out double vRatio, out double hRatio)
        {
            vRatio = 0; hRatio = 0;
            if (a.IsEmpty || a.Width <= 0 || a.Height <= 0) return false;
            double l = Math.Max(a.Left, b.Left), r = Math.Min(a.Right, b.Right);
            double t = Math.Max(a.Top, b.Top), bt = Math.Min(a.Bottom, b.Bottom);
            if (r <= l || bt <= t) return false;
            vRatio = (bt - t) / Math.Max(1.0, Math.Min(a.Height, b.Height));
            hRatio = (r - l) / Math.Max(1.0, Math.Min(a.Width, b.Width));
            return true;
        }

        static string ExtractCore(IntPtr hwnd, Rectangle area, Stopwatch sw)
        {
            uint targetPid;
            GetWindowThreadProcessId(hwnd, out targetPid);
            if (targetPid == 0) return null;

            string cls = WindowClass(hwnd);
            var root = AutomationElement.FromHandle(hwnd);
            if (root == null) return null;

            // 0) 빠른 종료: 자식 노드가 없거나(또는 빈 Pane 하나뿐) TextPattern/ValuePattern도 없는 자체 그리기 앱은 ~1~3ms 만에 OCR로 전환
            bool isBrowser = IsBrowserHost(cls);
            var walker = TreeWalker.ControlViewWalker;
            AutomationElement firstChild = null;
            try { firstChild = walker.GetFirstChild(root); } catch { }
            if (!isBrowser && (firstChild == null || (firstChild.Current.ControlType == ControlType.Pane && walker.GetNextSibling(firstChild) == null && walker.GetFirstChild(firstChild) == null)))
            {
                object pTest;
                bool rootHasText = false;
                try { rootHasText = root.TryGetCurrentPattern(TextPattern.Pattern, out pTest) || root.TryGetCurrentPattern(ValuePattern.Pattern, out pTest); } catch { }
                if (!rootHasText) return null;
            }

            // 1) 중앙 지점 요소 확인(Win32 WindowFromPoint가 같은 창일 때만 호출해 겹친 브라우저 오조회 비용 제거)
            int cx = area.Left + area.Width / 2;
            int cy = area.Top + area.Height / 2;
            AutomationElement hit = null;
            if (cx > -10000 && cy > -10000)
            {
                try
                {
                    IntPtr ptWin = GetAncestor(WindowFromPoint(new Point(cx, cy)), GA_ROOT);
                    if (ptWin == hwnd)
                    {
                        var ptEl = AutomationElement.FromPoint(new System.Windows.Point(cx, cy));
                        if (ptEl != null && ptEl.Current.ProcessId == (int)targetPid) hit = ptEl;
                    }
                }
                catch { }
            }

            if (hit != null)
            {
                if (IsMasked(hit)) return null;
                var hitCt = hit.Current.ControlType;
                if (hitCt == ControlType.Image)
                {
                    double vr, hr;
                    var br = hit.Current.BoundingRectangle;
                    if (RectIntersects(br, area, out vr, out hr) && vr >= 0.55 && hr >= 0.55)
                        return null; // 그림 컨트롤 위 → OCR로
                }
            }

            // 2) 빠른 경로 A: TextPattern (크롬·엣지·VS Code·메모장·WPF·워드 등)
            TextPattern tp = FindTextPattern(root, hit, cls, sw);
            if (tp != null && sw.ElapsedMilliseconds < MaxUiaMs - 20)
            {
                string tpText = ExtractFromTextPattern(tp, area, sw);
                if (!string.IsNullOrWhiteSpace(tpText)) return tpText;
                // 브라우저에서 TextPattern 영역 안에 실제 글자 상자가 전혀 없었다면 이미지/캔버스 영역 → OCR로 넘김
                if (IsBrowserHost(cls)) return null;
            }

            // 3) 빠른 경로 B: WinForms/Win32/WPF 일반 텍스트 컨트롤 트리(Label·Text·ListItem·Edit 등)
            if (sw.ElapsedMilliseconds >= MaxUiaMs - 15) return null;
            return ExtractFromControlTree(root, hit, area, sw);
        }

        static TextPattern FindTextPattern(AutomationElement root, AutomationElement hit, string cls, Stopwatch sw)
        {
            object pat;
            if (hit != null)
            {
                var cur = hit;
                var walker = TreeWalker.ControlViewWalker;
                for (int d = 0; d < 8 && cur != null && sw.ElapsedMilliseconds < MaxUiaMs - 30; d++)
                {
                    if (IsMasked(cur)) return null;
                    try
                    {
                        if (cur.TryGetCurrentPattern(TextPattern.Pattern, out pat) && pat is TextPattern)
                            return (TextPattern)pat;
                    }
                    catch { }
                    try { cur = walker.GetParent(cur); } catch { break; }
                }
            }
            try
            {
                if (root.TryGetCurrentPattern(TextPattern.Pattern, out pat) && pat is TextPattern)
                    return (TextPattern)pat;
            }
            catch { }

            if (IsBrowserHost(cls))
            {
                try
                {
                    var docCond = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Document);
                    var doc = root.FindFirst(TreeScope.Descendants, docCond);
                    if (doc != null && !IsMasked(doc) && doc.TryGetCurrentPattern(TextPattern.Pattern, out pat) && pat is TextPattern)
                        return (TextPattern)pat;
                }
                catch { }
            }
            else if (!cls.StartsWith("WindowsForms10.", StringComparison.OrdinalIgnoreCase))
            {
                // 비브라우저·비WinForms 창(WPF·메모장 등)은 직속 자식(1~2단계)만 빠르게 확인해 느린 전체 트리 탐색 방지
                try
                {
                    var w = TreeWalker.ControlViewWalker;
                    var q = new Queue<Tuple<AutomationElement, int>>();
                    q.Enqueue(Tuple.Create(root, 0));
                    int checkedCnt = 0;
                    while (q.Count > 0 && checkedCnt < 24 && sw.ElapsedMilliseconds < MaxUiaMs - 30)
                    {
                        var item = q.Dequeue();
                        for (var c = w.GetFirstChild(item.Item1); c != null && checkedCnt < 16; c = w.GetNextSibling(c))
                        {
                            checkedCnt++;
                            if (IsMasked(c)) continue;
                            var cct = c.Current.ControlType;
                            if ((cct == ControlType.Edit || cct == ControlType.Document) && c.TryGetCurrentPattern(TextPattern.Pattern, out pat) && pat is TextPattern)
                                return (TextPattern)pat;
                            if (item.Item2 < 1 && cct == ControlType.Pane) q.Enqueue(Tuple.Create(c, item.Item2 + 1));
                        }
                    }
                }
                catch { }
            }
            return null;
        }

        // 드래그 사각형과 실제로 겹치는 줄(및 가로 범위)만 정확히 잘라내요
        static string ExtractFromTextPattern(TextPattern tp, Rectangle area, Stopwatch sw)
        {
            var lines = new List<string>();
            var seenLines = new HashSet<string>();

            // 위에서부터 읽은 줄 바로 아래를 이어서 짚어요(고정 간격으로 짚으면 줄 높이가 더 작은 글은 줄이 빠졌어요)
            int sampleX1 = area.Left + Math.Min(10, area.Width / 4);
            int sampleX2 = area.Left + area.Width / 2;
            int sampleX3 = area.Right - Math.Min(10, area.Width / 4);

            var lineItems = new List<Tuple<double, string>>();
            for (int y = area.Top + 4, next; y <= area.Bottom - 2; y = next)
            {
                if (sw.ElapsedMilliseconds >= MaxUiaMs - 10) return null; // 시간 안에 끝까지 못 읽으면 일부만 복사하지 말고 OCR로
                next = y + 6; // 글자가 없는 자리
                TextPatternRange probe = null;
                foreach (int sx in new[] { sampleX1, sampleX2, sampleX3 })
                {
                    try
                    {
                        var r = tp.RangeFromPoint(new System.Windows.Point(sx, y));
                        if (r != null) { probe = r; break; }
                    }
                    catch { }
                }
                if (probe == null) continue;

                try
                {
                    var lineRange = probe.Clone();
                    lineRange.ExpandToEnclosingUnit(TextUnit.Line);
                    var rects = lineRange.GetBoundingRectangles();
                    if (rects == null || rects.Length == 0) continue;

                    // 실제 이 줄의 화면 상자 계산 (이미지/빈 곳에서 멀리 떨어진 줄로 튀는 것 방지!)
                    double minL = double.MaxValue, minT = double.MaxValue, maxR = double.MinValue, maxB = double.MinValue;
                    bool anyOverlap = false;
                    foreach (var rc in rects)
                    {
                        if (rc.IsEmpty || rc.Width <= 0 || rc.Height <= 0) continue;
                        if (rc.Left < minL) minL = rc.Left;
                        if (rc.Top < minT) minT = rc.Top;
                        if (rc.Right > maxR) maxR = rc.Right;
                        if (rc.Bottom > maxB) maxB = rc.Bottom;
                        double vr, hr;
                        if (RectIntersects(rc, area, out vr, out hr) && vr >= 0.35) anyOverlap = true;
                    }
                    if (maxB > y && maxB < area.Bottom + 100) next = Math.Max(y + 4, (int)maxB + 2);
                    if (!anyOverlap || minL >= maxR) continue;

                    double midY = (minT + maxB) * 0.5;
                    if (midY < area.Top - 3 || midY > area.Bottom + 3) continue;

                    string lineKey = ((int)Math.Round(minT / 3.0)) + ":" + ((int)Math.Round(minL / 6.0));
                    if (seenLines.Contains(lineKey)) continue;
                    seenLines.Add(lineKey);

                    // 가로가 드래그 상자보다 훨씬 넓으면(다단/한 줄 일부만 끔) 가로 범위도 자름
                    string txt;
                    bool clipLeft = minL < area.Left - 14;
                    bool clipRight = maxR > area.Right + 14;
                    if (clipLeft || clipRight)
                    {
                        double lx = Math.Max(minL + 1, area.Left + 2);
                        double rx = Math.Min(maxR - 1, area.Right - 2);
                        if (rx <= lx + 2) continue;
                        try
                        {
                            var rs = tp.RangeFromPoint(new System.Windows.Point(lx, midY));
                            var re = tp.RangeFromPoint(new System.Windows.Point(rx, midY));
                            if (rs != null && re != null)
                            {
                                rs.MoveEndpointByRange(TextPatternRangeEndpoint.End, re, TextPatternRangeEndpoint.End);
                                rs.ExpandToEnclosingUnit(TextUnit.Character);
                                txt = rs.GetText(2000);
                            }
                            else txt = lineRange.GetText(2000);
                        }
                        catch { txt = lineRange.GetText(2000); }
                    }
                    else
                    {
                        txt = lineRange.GetText(2000);
                    }

                    if (string.IsNullOrEmpty(txt)) continue;
                    txt = txt.Replace("\r", "").Replace("\n", "").Trim();
                    if (txt.Length > 0) lineItems.Add(Tuple.Create(minT, txt));
                }
                catch { }
            }

            if (lineItems.Count == 0) return null;
            lineItems.Sort((a, b) => a.Item1.CompareTo(b.Item1));
            foreach (var it in lineItems) lines.Add(it.Item2); // 같은 내용의 줄도 그대로(같은 자리는 위에서 이미 걸렀어요)
            return string.Join("\r\n", lines.ToArray());
        }

        sealed class NodeText { public double Top, Left, Bottom, Right; public string Text; }

        static string ExtractFromControlTree(AutomationElement root, AutomationElement hit, Rectangle area, Stopwatch sw)
        {
            // 먼저 hit 자체가 단일 입력/라벨이고 영역이 컨트롤을 대부분 포함하면 바로 반환
            if (hit != null && !IsMasked(hit))
            {
                try
                {
                    var br = hit.Current.BoundingRectangle;
                    var ct = hit.Current.ControlType;
                    if (ct == ControlType.Edit || ct == ControlType.Text)
                    {
                        double vr, hr;
                        if (RectIntersects(br, area, out vr, out hr))
                        {
                            // 드래그 상자가 이 단일 컨트롤만 거의 꼭 맞게 감쌀 때만 바로 반환(여러 라벨을 함께 끈 경우엔 트리 탐색으로 모두 수집)
                            bool coversWhole = br.Left >= area.Left - 18 && br.Right <= area.Right + 18
                                            && br.Top >= area.Top - 14 && br.Bottom <= area.Bottom + 14
                                            && br.Height >= area.Height * 0.65 && br.Width >= area.Width * 0.55;
                            if (coversWhole)
                            {
                                object vp;
                                if (hit.TryGetCurrentPattern(ValuePattern.Pattern, out vp) && vp is ValuePattern)
                                {
                                    string v = ((ValuePattern)vp).Current.Value;
                                    if (!string.IsNullOrWhiteSpace(v)) return NormalizeLines(v);
                                }
                                string nm = hit.Current.Name;
                                if (!string.IsNullOrWhiteSpace(nm)) return NormalizeLines(nm);
                            }
                        }
                    }
                }
                catch { }
            }

            // 자체 그리기 앱(KanKan 등)은 Descendants=0이라 1ms 만에 종료 → 즉시 OCR로 전환
            AutomationElement scope = root;
            if (hit != null)
            {
                // hit에서 드래그 영역을 감싸는 가장 가까운 컨테이너로 올라가 탐색 범위를 최소화해요
                var cur = hit;
                var walker = TreeWalker.ControlViewWalker;
                for (int d = 0; d < 6 && cur != null; d++)
                {
                    try
                    {
                        var r = cur.Current.BoundingRectangle;
                        if (!r.IsEmpty && r.Left <= area.Left + 8 && r.Top <= area.Top + 8 && r.Right >= area.Right - 8 && r.Bottom >= area.Bottom - 8)
                        { scope = cur; break; }
                        cur = walker.GetParent(cur);
                    }
                    catch { break; }
                }
            }

            // 제한 너비 우선 탐색(최대 깊이 4 · 최대 60노드 · 최대 75ms)으로 빈 자체 그리기 앱은 빠르게 OCR로 전환
            int treeBudgetMs = Math.Min(MaxUiaMs - 5, 85);
            var picked = new List<NodeText>();
            var wTree = TreeWalker.ControlViewWalker;
            var queue = new Queue<Tuple<AutomationElement, int>>();
            queue.Enqueue(Tuple.Create(scope, 0));
            int visited = 0;
            while (queue.Count > 0 && visited < 60 && sw.ElapsedMilliseconds < treeBudgetMs)
            {
                var cur = queue.Dequeue();
                AutomationElement child = null;
                try { child = wTree.GetFirstChild(cur.Item1); } catch { }
                while (child != null && visited < 60 && sw.ElapsedMilliseconds < treeBudgetMs)
                {
                    visited++;
                    try
                    {
                        var el = child;
                        if (!IsMasked(el))
                        {
                            var br = el.Current.BoundingRectangle;
                            // 공간 가지치기: 컨테이너 자체가 드래그 영역과 아예 안 겹치면 하위 트리를 통째로 건너뜀
                            bool hasBox = !br.IsEmpty && br.Width > 0 && br.Height > 0;
                            double vr = 0, hr = 0;
                            bool overlaps = hasBox && RectIntersects(br, area, out vr, out hr);
                            if (hasBox && !overlaps) { try { child = wTree.GetNextSibling(child); } catch { break; } continue; }

                            var ct = el.Current.ControlType;
                            bool isWinFormsLabel = ct == ControlType.Pane && hasBox && br.Height <= 90
                                && el.Current.ClassName.IndexOf("STATIC", StringComparison.OrdinalIgnoreCase) >= 0;
                            bool isTextLike = isWinFormsLabel || ct == ControlType.Text || ct == ControlType.Edit || ct == ControlType.ListItem
                                           || ct == ControlType.DataItem || ct == ControlType.Button || ct == ControlType.Hyperlink
                                           || ct == ControlType.TreeItem || ct == ControlType.HeaderItem || ct == ControlType.CheckBox
                                           || ct == ControlType.RadioButton || ct == ControlType.TabItem || ct == ControlType.MenuItem;
                            if (isTextLike && overlaps && vr >= 0.45 && hr >= 0.30
                                && !(br.Height > area.Height * 1.8 + 20 && ct == ControlType.Edit))
                            {
                                string t = null;
                                if (ct == ControlType.Edit)
                                {
                                    object vp;
                                    if (el.TryGetCurrentPattern(ValuePattern.Pattern, out vp) && vp is ValuePattern)
                                        t = ((ValuePattern)vp).Current.Value;
                                }
                                if (string.IsNullOrWhiteSpace(t)) t = el.Current.Name;
                                if (!string.IsNullOrWhiteSpace(t))
                                    picked.Add(new NodeText { Top = br.Top, Left = br.Left, Bottom = br.Bottom, Right = br.Right, Text = t.Trim() });
                            }
                            if (!isWinFormsLabel && cur.Item2 < 4) queue.Enqueue(Tuple.Create(el, cur.Item2 + 1));
                        }
                    }
                    catch { }
                    try { child = wTree.GetNextSibling(child); } catch { break; }
                }
                if (child != null && (visited >= 60 || sw.ElapsedMilliseconds >= treeBudgetMs)) return null; // 다 못 훑었으면 OCR로
            }
            if (queue.Count > 0) return null; // 다 못 훑었으면 일부만 복사하지 말고 OCR로

            if (picked.Count == 0) return null;
            picked.Sort((a, b) =>
            {
                double ay = (a.Top + a.Bottom) * 0.5, by = (b.Top + b.Bottom) * 0.5;
                double tol = Math.Max(6.0, Math.Min(a.Bottom - a.Top, b.Bottom - b.Top) * 0.45);
                if (Math.Abs(ay - by) <= tol) return a.Left.CompareTo(b.Left);
                return ay.CompareTo(by);
            });

            var lines = new List<string>();
            var curLine = new List<string>();
            double curMidY = (picked[0].Top + picked[0].Bottom) * 0.5;
            double curH = Math.Max(10.0, picked[0].Bottom - picked[0].Top);
            NodeText last = null;
            foreach (var p in picked)
            {
                // 버튼 안의 글자처럼 같은 자리에 겹친 것만 한 번으로(다른 자리의 같은 글은 남겨요)
                if (last != null && p.Text == last.Text && p.Top < last.Bottom && p.Bottom > last.Top && p.Left < last.Right && p.Right > last.Left) continue;
                last = p;
                double midY = (p.Top + p.Bottom) * 0.5;
                if (Math.Abs(midY - curMidY) > curH * 0.55 && curLine.Count > 0)
                {
                    lines.Add(string.Join(" ", curLine.ToArray()));
                    curLine.Clear();
                    curMidY = midY;
                    curH = Math.Max(10.0, p.Bottom - p.Top);
                }
                curLine.Add(p.Text);
            }
            if (curLine.Count > 0) lines.Add(string.Join(" ", curLine.ToArray()));
            return string.Join("\r\n", lines.ToArray()).Trim();
        }

        static string NormalizeLines(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var arr = s.Replace("\r", "").Split('\n').Select(l => l.TrimEnd()).ToArray();
            return string.Join("\r\n", arr).Trim();
        }
    }
}
