// 원형 퀵 휠 팝업 창 (후보판 20261219_quickwheel)
// 마우스 둘레에 원형 메뉴를 띄우고, 초점을 뺏지 않아요(WS_EX_NOACTIVATE).
// 오른쪽 아래 압정을 누르면 화면에 고정돼서 실행해도 닫히지 않고 끌어서 옮길 수 있어요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class QuickWheelForm : Form
    {
        const int WM_MOUSEACTIVATE = 0x21;
        const int MA_NOACTIVATE = 3;
        const int VK_LBUTTON = 0x01;
        const int VK_RBUTTON = 0x02;
        const int VK_ESCAPE = 0x1B;

        readonly List<QuickWheelItem> allItems = new List<QuickWheelItem>();   // 즐겨찾기 전체(쪽 여러 개)
        readonly List<QuickWheelItem> items = new List<QuickWheelItem>();      // 지금 쪽에 보이는 것(한 쪽 최대 8개)
        readonly Action<string> onRun;
        readonly Timer watchTimer;
        readonly Timer pagePulseTimer;
        readonly System.Diagnostics.Stopwatch pagePulse = new System.Diagnostics.Stopwatch();
        const int PagePulseMs = 180;
        readonly ToolTip tips;

        float zoom = 1f;
        int outerR, innerR, pad, cx, cy;
        Rectangle pillRect, closeRect, pinBtnRect, pageRect;

        int page;                       // 지금 보이는 쪽(0부터)
        QuickWheelItem centerItem;      // 가운데 버튼에 올린 기능(null = 압정)

        int hoverSlice = -1;
        bool hoverPin;                  // 가운데 버튼 위(압정이든 기능이든)
        bool hoverPinBtn;               // 아래 알약의 작은 압정 단추(가운데가 기능일 때만)
        int hoverPage;                  // 쪽 표시 위: -1 이전 · 1 다음 · 0 없음
        bool hoverClose;
        int pressedSlice = -1;

        bool pinned;
        bool pressDown;
        bool pressOnPin;
        bool dragging;
        Point pressScreen;
        Point pressOrigin;

        bool escWas;
        bool lbtnWas;
        bool rbtnWas;
        string lastTip = "";

        internal bool Pinned { get { return pinned; } }
        internal int HoverIndex { get { return hoverSlice; } }
        internal bool HoverOnPin { get { return hoverPin; } }
        internal int ItemCount { get { return items.Count; } }   // 지금 쪽에 보이는 칸 수
        internal int TotalCount { get { return allItems.Count; } }
        internal int Page { get { return page; } }
        // 즐겨찾기가 한 쪽(8칸) 이하면 2쪽부터는 '즐겨찾기 밖 다른 기능'이 나와요(그래야 휠을 굴리면 늘 넘어갈 곳이 있어요)
        readonly List<QuickWheelItem> extraItems = new List<QuickWheelItem>();
        bool UseExtra { get { return allItems.Count <= QuickWheel.PageSize && extraItems.Count > 0; } }
        internal bool OnExtraPage { get { return UseExtra && page > 0; } }
        internal int PageCount { get { return UseExtra ? 1 + QuickWheel.PageCountOf(extraItems.Count) : QuickWheel.PageCountOf(allItems.Count); } }
        internal QuickWheelItem CenterItem { get { return centerItem; } }
        internal Rectangle PinButtonBounds { get { return pinBtnRect; } }
        internal Rectangle PageBounds { get { return pageRect; } }
        internal string CurrentItemId(int sliceIndex) { return sliceIndex >= 0 && sliceIndex < items.Count ? items[sliceIndex].Id : null; }
        internal Point WheelCenter { get { return new Point(cx, cy); } }
        internal int OuterRadius { get { return outerR; } }
        internal int InnerRadius { get { return innerR; } }
        internal Rectangle PillBounds { get { return pillRect; } }
        internal Rectangle CloseBounds { get { return closeRect; } }

        // 시험에서 외부 입력 감시 타이머 간섭을 피하고 싶을 때 끌 수 있어요.
        internal static bool AutoWatch = true;

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
                return cp;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
            base.WndProc(ref m);
        }

        internal QuickWheelForm(IEnumerable<QuickWheelItem> initialItems, Action<string> runAction)
        {
            onRun = runAction;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            DoubleBuffered = true;
            AccessibleName = "원형 퀵 휠";
            AccessibleDescription = "자주 쓰는 단축키와 매크로를 마우스 둘레에서 바로 실행해요.";

            tips = new ToolTip { InitialDelay = 450, ReshowDelay = 200, AutoPopDelay = 6000, ShowAlways = true };
            watchTimer = new Timer { Interval = 60 };
            watchTimer.Tick += WatchOutside;
            pagePulseTimer = new Timer { Interval = 16 };
            pagePulseTimer.Tick += delegate
            {
                if (!Visible || PageCount <= 1 || pagePulse.ElapsedMilliseconds >= PagePulseMs)
                {
                    pagePulseTimer.Stop();
                    pagePulse.Reset();
                }
                if (!pageRect.IsEmpty) Invalidate(pageRect);
            };

            SetItems(initialItems);
            RebuildMetrics();
            RefreshTheme();

            Shown += delegate
            {
                escWas = Native.Down(VK_ESCAPE);
                lbtnWas = Native.Down(VK_LBUTTON);
                rbtnWas = Native.Down(VK_RBUTTON);
                if (AutoWatch) { watchTimer.Start(); StartWheelHook(); }
            };
        }

        internal void SetItems(IEnumerable<QuickWheelItem> list)
        {
            allItems.Clear();
            if (list != null)
            {
                foreach (QuickWheelItem item in list)
                {
                    if (item != null) allItems.Add(item);
                    if (allItems.Count >= QuickWheel.MaxItems) break;
                }
            }
            if (page >= PageCount) page = 0;
            ShowPage();
        }

        internal void SetExtras(IEnumerable<QuickWheelItem> list)
        {
            extraItems.Clear();
            if (list != null)
            {
                foreach (QuickWheelItem item in list)
                {
                    if (item != null) extraItems.Add(item);
                    if (extraItems.Count >= QuickWheel.PageSize * 2) break;
                }
            }
            if (page >= PageCount) page = 0;
            ShowPage();
        }

        // 가운데 버튼에 올린 기능(null 이면 예전처럼 압정)
        internal void SetCenter(QuickWheelItem item)
        {
            centerItem = item;
            LayoutPill();
            Invalidate();
        }

        // 지금 쪽의 칸만 items 에 담아요
        void ShowPage()
        {
            items.Clear();
            List<QuickWheelItem> source = OnExtraPage ? extraItems : allItems;
            int from = (OnExtraPage ? page - 1 : page) * QuickWheel.PageSize;
            for (int i = from; i < source.Count && items.Count < QuickWheel.PageSize; i++) items.Add(source[i]);
            if (hoverSlice >= items.Count) hoverSlice = -1;
            LayoutPill();
            Invalidate();
        }

        // 마우스 휠·쪽 표시 누르기: 다음(+1)/이전(-1) 쪽. 끝에서는 처음/마지막으로 돌아요.
        internal void FlipPage(int dir)
        {
            int n = PageCount;
            if (n <= 1 || dir == 0) return;
            page = ((page + (dir > 0 ? 1 : -1)) % n + n) % n;
            hoverSlice = -1; pressedSlice = -1;
            ShowPage();
            if (Visible && VisualFx.Animate)
            {
                pagePulse.Restart();
                pagePulseTimer.Start();
            }
            Point cur = PointToClient(Cursor.Position);
            if (ClientRectangle.Contains(cur)) { int s = HitTestSlice(cur); if (!IsPinHit(cur) && s >= 0) hoverSlice = s; }
            lastTip = null; UpdateTooltip();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (PageCount > 1 && e.Delta != 0) FlipPage(e.Delta < 0 ? 1 : -1);
        }

        // 이 창은 초점을 안 뺏어서(NOACTIVATE) 윈도우의 '마우스 올린 창에 휠 보내기' 설정이 꺼진 PC에서는 휠이 뒤 프로그램으로 가요.
        // 그래서 휠이 이 창 위에서 굴러갈 때만 척척이 먼저 받아 쪽을 넘기고(뒤 프로그램은 안 굴러가요), 창이 닫히면 바로 풀어요.
        static Hook.Proc wheelProc;
        static QuickWheelForm wheelOwner;
        IntPtr wheelHook;

        internal bool WheelHookOn { get { return wheelHook != IntPtr.Zero; } }

        internal void StartWheelHook()
        {
            if (wheelHook != IntPtr.Zero) return;
            wheelOwner = this;
            wheelProc = WheelHookProc;
            try { wheelHook = Hook.SetWindowsHookEx(Hook.WH_MOUSE_LL, wheelProc, Hook.GetModuleHandle(null), 0); }
            catch { wheelHook = IntPtr.Zero; }
        }

        internal void StopWheelHook()
        {
            if (wheelHook != IntPtr.Zero) { try { Hook.UnhookWindowsHookEx(wheelHook); } catch { } wheelHook = IntPtr.Zero; }
            if (ReferenceEquals(wheelOwner, this)) wheelOwner = null;
        }

        static IntPtr WheelHookProc(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && w.ToInt32() == 0x020A)
            {
                QuickWheelForm f = wheelOwner;
                if (f != null && !f.IsDisposed && f.IsHandleCreated)
                {
                    Hook.MS m = (Hook.MS)Marshal.PtrToStructure(l, typeof(Hook.MS));
                    int delta = (short)((m.data >> 16) & 0xFFFF);
                    if (f.WheelWouldFlip(new Point(m.x, m.y), delta))
                    {
                        try { f.BeginInvoke(new Action(delegate { f.HandleWheelAt(new Point(m.x, m.y), delta); })); } catch { }
                        return (IntPtr)1;
                    }
                }
            }
            return Hook.CallNextHookEx(IntPtr.Zero, code, w, l);
        }

        // 화면 좌표 screen 에서 휠(delta)이 구르면 이 창이 쪽을 넘길까? (쪽이 하나뿐이면 뒤 프로그램에 그대로 맡겨요)
        internal bool WheelWouldFlip(Point screen, int delta)
        {
            if (delta == 0 || IsDisposed || !Visible || PageCount <= 1) return false;
            if (!Bounds.Contains(screen)) return false;
            return Region == null || Region.IsVisible(PointToClient(screen));
        }

        // 위 훅이 받은 휠을 그대로 처리해요(시험에서도 이 함수를 불러요). 쪽을 넘겼으면 true.
        internal bool HandleWheelAt(Point screen, int delta)
        {
            if (!WheelWouldFlip(screen, delta)) return false;
            FlipPage(delta < 0 ? 1 : -1);
            return true;
        }

        // 아래 알약 오른쪽 단추 자리: [‹ 1/3 ›] [압정(가운데가 기능일 때)] [✕]
        void LayoutPill()
        {
            if (pillRect.IsEmpty) return;
            int gap = (int)Math.Round(6 * zoom);
            int left = closeRect.Left - gap;
            int btn = (int)Math.Round(26 * zoom);
            if (centerItem != null)
            {
                pinBtnRect = new Rectangle(left - btn, pillRect.Top + (pillRect.Height - btn) / 2, btn, btn);
                left = pinBtnRect.Left - gap;
            }
            else pinBtnRect = Rectangle.Empty;
            if (PageCount > 1)
            {
                int w = (int)Math.Round(82 * zoom), h = (int)Math.Round(42 * zoom);
                pageRect = new Rectangle(left - w, pillRect.Top + (pillRect.Height - h) / 2, w, h);
            }
            else pageRect = Rectangle.Empty;
        }

        internal bool IsPinButtonHit(Point p) { return !pinBtnRect.IsEmpty && pinBtnRect.Contains(p); }
        // -1 이전 · 1 다음 · 0 쪽 표시 밖
        internal int PageHit(Point p)
        {
            if (pageRect.IsEmpty || !pageRect.Contains(p)) return 0;
            return p.X < pageRect.Left + pageRect.Width / 2 ? -1 : 1;
        }

        internal void RefreshTheme()
        {
            BackColor = Theme.Panel;
            ForeColor = Theme.Ink;
            Font = Theme.Font(9f * zoom);
            Invalidate();
        }

        void RebuildMetrics()
        {
            zoom = Math.Max(1f, Math.Min(1.25f, Theme.Zoom));
            outerR = (int)Math.Round(136 * zoom);
            innerR = (int)Math.Round(42 * zoom);
            pad = (int)Math.Round(6 * zoom);
            int pillW = Math.Max(outerR * 2, (int)Math.Round(332 * zoom));
            int pillH = (int)Math.Round(54 * zoom);
            int gap = (int)Math.Round(8 * zoom);

            int formW = pillW + pad * 2;
            int formH = pad + outerR * 2 + gap + pillH + pad;
            ClientSize = new Size(formW, formH);

            cx = formW / 2;
            cy = pad + outerR;
            pillRect = new Rectangle(pad, pad + outerR * 2 + gap, pillW, pillH);
            int closeSize = (int)Math.Round(26 * zoom);
            closeRect = new Rectangle(pillRect.Right - closeSize - (int)Math.Round(8 * zoom),
                pillRect.Top + (pillRect.Height - closeSize) / 2, closeSize, closeSize);

            LayoutPill();
            ApplyRegion();
        }

        void ApplyRegion()
        {
            Region old = Region;
            using (var circle = new GraphicsPath())
            using (var pill = RoundedRect(pillRect, (int)Math.Round(14 * zoom)))
            {
                circle.AddEllipse(cx - outerR, cy - outerR, outerR * 2, outerR * 2);
                var rgn = new Region(circle);
                rgn.Union(pill);
                Region = rgn;
            }
            if (old != null) old.Dispose();
        }

        internal void PlaceAround(Point screenPoint)
        {
            Rectangle wa = Screen.FromPoint(screenPoint).WorkingArea;
            int x = screenPoint.X - cx;
            int y = screenPoint.Y - cy;
            Location = ClampToWorkingArea(new Point(x, y), wa);
        }

        Point ClampToWorkingArea(Point p, Rectangle wa)
        {
            int margin = 8;
            int minX = wa.Left + margin;
            int maxX = Math.Max(minX, wa.Right - Width - margin);
            int minY = wa.Top + margin;
            int maxY = Math.Max(minY, wa.Bottom - Height - margin);
            return new Point(
                Math.Min(Math.Max(minX, p.X), maxX),
                Math.Min(Math.Max(minY, p.Y), maxY));
        }

        internal bool IsPinHit(Point clientPt)
        {
            int dx = clientPt.X - cx;
            int dy = clientPt.Y - cy;
            return dx * dx + dy * dy <= innerR * innerR;
        }

        internal bool IsCloseHit(Point clientPt)
        {
            return closeRect.Contains(clientPt);
        }

        internal int HitTestSlice(Point clientPt)
        {
            if (items.Count == 0) return -1;
            double dx = clientPt.X - cx;
            double dy = clientPt.Y - cy;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist <= innerR || dist > outerR) return -1;
            if (items.Count == 1) return 0;
            double sweep = 360.0 / items.Count;
            double start0 = -90.0 - sweep / 2.0;
            double ang = Math.Atan2(dy, dx) * 180.0 / Math.PI;
            double rel = ((ang - start0) % 360.0 + 360.0) % 360.0;
            int idx = (int)(rel / sweep);
            if (idx < 0) idx = 0;
            if (idx >= items.Count) idx = items.Count - 1;
            return idx;
        }

        internal Point SliceSamplePoint(int index)
        {
            if (items.Count == 0 || index < 0 || index >= items.Count) return new Point(cx, cy);
            double sweep = 360.0 / items.Count;
            double midRad = (-90.0 + index * sweep) * Math.PI / 180.0;
            double midR = (innerR + outerR) * 0.55;
            return new Point((int)Math.Round(cx + Math.Cos(midRad) * midR), (int)Math.Round(cy + Math.Sin(midRad) * midR));
        }

        internal void HoverSlice(int index)
        {
            hoverPin = false;
            hoverClose = false;
            hoverSlice = (index >= 0 && index < items.Count) ? index : -1;
            Invalidate();
        }

        internal void TogglePin()
        {
            SetPinned(!pinned);
        }

        internal void SetPinned(bool value)
        {
            if (pinned == value) return;
            pinned = value;
            Invalidate();
        }

        internal void TriggerSlice(int index)
        {
            if (index < 0 || index >= items.Count) return;
            string id = items[index].Id;
            if (!pinned) Dismiss();
            if (onRun != null)
            {
                try { onRun(id); }
                catch (Exception ex) { Store.Log("퀵 휠 실행 " + ex.Message); }
            }
        }

        // 가운데 버튼에 기능을 올려 둔 경우: 누르면 그 기능을 실행해요(고정이 아니면 휠은 닫혀요)
        internal void TriggerCenter()
        {
            if (centerItem == null) return;
            string id = centerItem.Id;
            if (!pinned) Dismiss();
            if (onRun != null)
            {
                try { onRun(id); }
                catch (Exception ex) { Store.Log("퀵 휠 가운데 실행 " + ex.Message); }
            }
        }

        internal void Dismiss()
        {
            watchTimer.Stop();
            StopWheelHook();
            if (!IsDisposed) Close();
        }

        void WatchOutside(object sender, EventArgs e)
        {
            if (IsDisposed || !Visible) { watchTimer.Stop(); return; }
            bool escNow = Native.Down(VK_ESCAPE);
            bool lNow = Native.Down(VK_LBUTTON);
            bool rNow = Native.Down(VK_RBUTTON);

            if (!pinned)
            {
                if (escNow && !escWas) { Dismiss(); return; }
                if ((lNow && !lbtnWas) || (rNow && !rbtnWas))
                {
                    if (!Bounds.Contains(Cursor.Position)) { Dismiss(); return; }
                }
            }
            escWas = escNow;
            lbtnWas = lNow;
            rbtnWas = rNow;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (pressDown)
            {
                Point cur = PointToScreen(e.Location);
                int dx = cur.X - pressScreen.X;
                int dy = cur.Y - pressScreen.Y;
                if (pinned && (dragging || Math.Abs(dx) >= 5 || Math.Abs(dy) >= 5))
                {
                    dragging = true;
                    Cursor = Cursors.SizeAll;
                    Point next = new Point(pressOrigin.X + dx, pressOrigin.Y + dy);
                    Location = ClampToWorkingArea(next, Screen.FromPoint(cur).WorkingArea);
                    return;
                }
            }

            bool nextClose = IsCloseHit(e.Location);
            bool nextPinBtn = !nextClose && IsPinButtonHit(e.Location);
            int nextPage = (!nextClose && !nextPinBtn) ? PageHit(e.Location) : 0;
            bool nextPin = !nextClose && !nextPinBtn && nextPage == 0 && IsPinHit(e.Location);
            int nextSlice = (!nextClose && !nextPinBtn && nextPage == 0 && !nextPin) ? HitTestSlice(e.Location) : -1;

            if (nextClose != hoverClose || nextPin != hoverPin || nextSlice != hoverSlice || nextPinBtn != hoverPinBtn || nextPage != hoverPage)
            {
                hoverClose = nextClose;
                hoverPin = nextPin;
                hoverPinBtn = nextPinBtn;
                hoverPage = nextPage;
                hoverSlice = nextSlice;
                Cursor = (hoverClose || hoverPin || hoverPinBtn || hoverPage != 0 || hoverSlice >= 0) ? Cursors.Hand : (pinned && pillRect.Contains(e.Location) ? Cursors.SizeAll : Cursors.Default);
                UpdateTooltip();
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (!pressDown && (hoverSlice != -1 || hoverPin || hoverClose || hoverPinBtn || hoverPage != 0))
            {
                hoverSlice = -1;
                hoverPin = false;
                hoverPinBtn = false;
                hoverPage = 0;
                hoverClose = false;
                Cursor = Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                Dismiss();
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            if (IsCloseHit(e.Location))
            {
                Dismiss();
                return;
            }
            if (IsPinButtonHit(e.Location)) { TogglePin(); return; }
            int pg = PageHit(e.Location);
            if (pg != 0) { FlipPage(pg); return; }
            if (IsPinHit(e.Location))
            {
                pressDown = true;
                pressOnPin = true;
                dragging = false;
                pressScreen = PointToScreen(e.Location);
                pressOrigin = Location;
                return;
            }
            if (pillRect.Contains(e.Location) && pinned)
            {
                pressDown = true;
                pressOnPin = false;
                dragging = false;
                pressScreen = PointToScreen(e.Location);
                pressOrigin = Location;
                return;
            }
            pressedSlice = HitTestSlice(e.Location);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button != MouseButtons.Left) return;

            if (pressDown)
            {
                bool wasPinClick = pressOnPin && !dragging && IsPinHit(e.Location);
                pressDown = false;
                pressOnPin = false;
                dragging = false;
                Cursor = Cursors.Default;
                if (wasPinClick) { if (centerItem == null) TogglePin(); else TriggerCenter(); }
                return;
            }

            if (pressedSlice >= 0)
            {
                int hit = HitTestSlice(e.Location);
                int idx = pressedSlice;
                pressedSlice = -1;
                if (hit == idx) TriggerSlice(idx);
            }
        }

        void UpdateTooltip()
        {
            string tip = "";
            if (hoverClose) tip = "원형 퀵 휠을 닫아요.";
            else if (hoverPinBtn) tip = pinned ? "화면에 고정돼 있어요. 다시 누르면 고정을 풀어요." : "누르면 화면에 고정돼서 항목을 실행해도 휠이 계속 떠 있어요.";
            else if (hoverPage != 0) tip = "마우스 휠을 굴리거나 ‹ › 를 눌러 쪽을 넘겨요. (" + (page + 1) + " / " + PageCount + "쪽)";
            else if (hoverPin && centerItem != null) tip = centerItem.Title + (string.IsNullOrEmpty(centerItem.HotkeyText) ? "" : " (" + centerItem.HotkeyText + ")") + "\n가운데 버튼: " + centerItem.Hint;
            else if (hoverPin)
                tip = pinned
                    ? "지금 화면에 고정돼 있어요. 끌어서 위치를 옮기거나, 다시 눌러 고정을 풀어요."
                    : "압정을 누르면 화면에 고정돼서 항목을 실행해도 휠이 계속 떠 있어요.";
            else if (hoverSlice >= 0 && hoverSlice < items.Count)
            {
                QuickWheelItem it = items[hoverSlice];
                string key = string.IsNullOrEmpty(it.HotkeyText) ? "" : " (" + it.HotkeyText + ")";
                tip = it.Title + key + "\n" + it.Hint;
            }
            if (tip != lastTip)
            {
                lastTip = tip;
                tips.SetToolTip(this, tip);
            }
        }

        internal string CaptionTitle()
        {
            if (hoverClose) return "퀵 휠 닫기";
            if (hoverPinBtn) return pinned ? "압정 고정 (고정됨)" : "압정 고정 (꺼짐)";
            if (hoverPage != 0) return "쪽 넘기기 (" + (page + 1) + " / " + PageCount + ")";
            if (hoverPin && centerItem != null) return centerItem.Title + " · 가운데 버튼";
            if (hoverPin) return pinned ? "압정 고정 (고정됨)" : "압정 고정 (꺼짐)";
            if (hoverSlice >= 0 && hoverSlice < items.Count)
            {
                QuickWheelItem it = items[hoverSlice];
                string suffix = string.IsNullOrEmpty(it.HotkeyText) ? (" · " + it.KindBadge) : (" · " + it.HotkeyText);
                return it.Title + suffix;
            }
            if (UseExtra && !pinned) return OnExtraPage ? "다른 기능 · 눌러서 실행" : "즐겨찾기 · 눌러서 실행";
            return pinned ?"원형 퀵 휠 · 고정됨 (끌어서 이동)" : "원형 퀵 휠 · 항목을 눌러 바로 실행해요";
        }

        internal string CaptionSub()
        {
            if (hoverClose) return "누르면 지금 띄워 둔 퀵 휠을 닫아요.";
            if (hoverPinBtn) return pinned ? "다시 누르면 고정을 풀어요." : "누르면 실행해도 닫히지 않고 화면에 계속 남아 있어요.";
            if (hoverPage != 0) return "휠이나 ‹ › 로 쪽 넘기기";
            if (hoverPin && centerItem != null) return centerItem.Hint;
            if (hoverPin)
                return pinned
                    ? "다시 누르면 고정을 풀고, 끌어서 원하는 자리로 옮겨요."
                    : "누르면 실행해도 닫히지 않고 화면에 계속 남아 있어요.";
            if (hoverSlice >= 0 && hoverSlice < items.Count)
                return items[hoverSlice].Hint;
            if (PageCount > 1) return "휠로 넘기기 · 우클릭 닫기";
            if (centerItem != null) return pinned ? "항목을 눌러 계속 실행해요 · 오른쪽 클릭으로 닫기" : "가운데 = 바로 실행 · 오른쪽 아래 압정 = 고정 · 오른쪽 클릭 = 닫기";
            return pinned
                ? "항목을 눌러 계속 실행해요 · 오른쪽 ✕나 오른쪽 클릭으로 닫기"
                : "가운데 압정 = 화면에 고정 · 오른쪽 클릭·Esc = 닫기";
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            Rectangle wheelRect = new Rectangle(cx - outerR, cy - outerR, outerR * 2, outerR * 2);
            Rectangle innerRect = new Rectangle(cx - innerR, cy - innerR, innerR * 2, innerR * 2);

            // 1. 바깥 원 바탕
            using (var bg = new SolidBrush(Theme.Panel))
                g.FillEllipse(bg, wheelRect);

            // 2. 부채꼴 항목 그리기
            int n = items.Count;
            if (n > 0)
            {
                float sweep = 360f / n;
                for (int i = 0; i < n; i++)
                {
                    float startAngle = -90f - sweep / 2f + i * sweep;
                    bool hot = (i == hoverSlice);

                    if (hot)
                    {
                        using (var path = new GraphicsPath())
                        {
                            if (n == 1)
                            {
                                path.AddEllipse(wheelRect);
                                path.AddEllipse(innerRect);
                            }
                            else
                            {
                                path.AddArc(wheelRect, startAngle, sweep);
                                path.AddArc(innerRect, startAngle + sweep, -sweep);
                                path.CloseFigure();
                            }
                            using (var fill = new SolidBrush(Theme.AccentSoft))
                                g.FillPath(fill, path);
                        }
                        RectangleF accentArc = new RectangleF(cx - outerR + 2.5f, cy - outerR + 2.5f, (outerR - 2.5f) * 2, (outerR - 2.5f) * 2);
                        using (var accentPen = new Pen(Theme.Accent, 3.2f * zoom))
                        {
                            if (n == 1) g.DrawEllipse(accentPen, accentArc);
                            else g.DrawArc(accentPen, accentArc, startAngle + 1f, sweep - 2f);
                        }
                    }

                    // 구분선 (2개 이상일 때)
                    if (n > 1)
                    {
                        double rad = startAngle * Math.PI / 180.0;
                        float x1 = (float)(cx + Math.Cos(rad) * innerR);
                        float y1 = (float)(cy + Math.Sin(rad) * innerR);
                        float x2 = (float)(cx + Math.Cos(rad) * outerR);
                        float y2 = (float)(cy + Math.Sin(rad) * outerR);
                        using (var div = new Pen(Theme.Line, 1f))
                            g.DrawLine(div, x1, y1, x2, y2);
                    }

                    // 아이콘 + 짧은 이름
                    double midRad = (-90.0 + i * sweep) * Math.PI / 180.0;
                    double midR = (innerR + outerR) * 0.54;
                    float ix = (float)(cx + Math.Cos(midRad) * midR);
                    float iy = (float)(cy + Math.Sin(midRad) * midR);

                    QuickWheelItem item = items[i];
                    Color ink = hot ? Theme.AccentText : Theme.Ink;
                    Color iconColor = hot ? Theme.AccentText : Theme.Ink;

                    float iconSize = (n >= 7 ? 15f : 17f) * zoom;
                    float iconX = ix - iconSize / 2f;
                    float iconY = iy - iconSize - 2f * zoom;
                    PhoneUi.Icons.Draw(g, PhoneUi.Icons.Has(item.IconName) ? item.IconName : "bolt", iconColor, iconX, iconY, iconSize);

                    float boxW = (n >= 7 ? 62f : (n >= 5 ? 72f : 86f)) * zoom;
                    float boxH = 26f * zoom;
                    RectangleF textRect = new RectangleF(ix - boxW / 2f, iy + 1f * zoom, boxW, boxH);
                    using (Font f = hot ? Theme.Bold((n >= 7 ? 8.2f : 8.7f) * zoom) : Theme.Font((n >= 7 ? 8.2f : 8.7f) * zoom))
                    using (var br = new SolidBrush(ink))
                    using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                    {
                        g.DrawString(item.ShortTitle, f, br, textRect, sf);
                    }
                }
            }

            // 3. 바깥 원 테두리
            using (var rim = new Pen(pinned ? Theme.Accent : Theme.Line, pinned ? 2f : 1.5f))
                g.DrawEllipse(rim, cx - outerR + 1, cy - outerR + 1, outerR * 2 - 2, outerR * 2 - 2);

            // 4. 가운데 압정(고정) 버튼
            bool hubOn = centerItem == null ? (pinned || hoverPin) : hoverPin;   // 가운데가 기능이면 고정 표시는 테두리·아래 압정 단추가 맡아요
            Color hubFill = hubOn ? Theme.AccentSoft : Theme.Back;
            Color hubBorder = hubOn ? Theme.Accent : Theme.Line;
            Color hubInk = hubOn ? Theme.AccentText : Theme.Ink;
            using (var br = new SolidBrush(hubFill))
                g.FillEllipse(br, innerRect);
            using (var pen = new Pen(hubBorder, hubOn ? 2.2f : 1.4f))
                g.DrawEllipse(pen, innerRect.X + 1, innerRect.Y + 1, innerRect.Width - 2, innerRect.Height - 2);

            if (centerItem != null)
            {
                float hs = 16f * zoom;
                PhoneUi.Icons.Draw(g, PhoneUi.Icons.Has(centerItem.IconName) ? centerItem.IconName : "bolt", hubInk, cx - hs / 2f, cy - hs - 1f * zoom, hs);
                using (Font cf = hoverPin ? Theme.Bold(7.8f * zoom) : Theme.Font(7.8f * zoom))
                using (var br = new SolidBrush(hubInk))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString(centerItem.ShortTitle, cf, br, new RectangleF(cx - innerR + 3, cy + 2f * zoom, innerR * 2 - 6, 18f * zoom), sf);
                }
            }
            else
            {
                DrawPushPin(g, cx, cy - 7f * zoom, 15f * zoom, hubInk, pinned);

                string pinLabel = pinned ? "고정됨" : "고정";
                using (Font pf = pinned ? Theme.Bold(8.2f * zoom) : Theme.Font(8.2f * zoom))
                using (var br = new SolidBrush(hubInk))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Near, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString(pinLabel, pf, br, new RectangleF(cx - innerR + 4, cy + 7f * zoom, innerR * 2 - 8, 18f * zoom), sf);
                }
            }

            // 5. 아래 안내 알약(언제·어떻게 + 닫기 ✕)
            using (var pillPath = RoundedRect(pillRect, (int)Math.Round(14 * zoom)))
            using (var pFill = new SolidBrush(Theme.Panel))
            using (var pBorder = new Pen(pinned ? Theme.Accent : Theme.Line, pinned ? 1.5f : 1.2f))
            {
                g.FillPath(pFill, pillPath);
                g.DrawPath(pBorder, pillPath);
            }

            int textLeft = pillRect.Left + (int)Math.Round(14 * zoom);
            int rightEdge = closeRect.Left;
            if (!pinBtnRect.IsEmpty) rightEdge = Math.Min(rightEdge, pinBtnRect.Left);
            if (!pageRect.IsEmpty) rightEdge = Math.Min(rightEdge, pageRect.Left);
            int textRight = rightEdge - (int)Math.Round(6 * zoom);
            int textW = Math.Max(40, textRight - textLeft);

            Color titleColor = (hoverSlice >= 0 || hoverPin) ? Theme.AccentText : Theme.Ink;
            Color subColor = Theme.Readable(Theme.Sub, 4.6, Theme.Panel);

            using (Font tf = Theme.Bold(9.2f * zoom))
            using (Font sfFont = Theme.Font(8.2f * zoom))
            using (var tBrush = new SolidBrush(titleColor))
            using (var sBrush = new SolidBrush(subColor))
            using (var fmt = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Near, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.DrawString(CaptionTitle(), tf, tBrush, new RectangleF(textLeft, pillRect.Top + 7f * zoom, textW, 20f * zoom), fmt);
                g.DrawString(CaptionSub(), sfFont, sBrush, new RectangleF(textLeft, pillRect.Top + 28f * zoom, textW, 18f * zoom), fmt);
            }

            // 닫기 ✕ 버튼
            if (hoverClose)
            {
                using (var cb = new SolidBrush(Theme.AccentSoft))
                    g.FillEllipse(cb, closeRect);
            }
            Color closeInk = hoverClose ? Theme.AccentText : Theme.Readable(Theme.Sub, 4.6, Theme.Panel);
            float padX = 7.5f * zoom;
            using (var cp = new Pen(closeInk, 1.8f * zoom) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                g.DrawLine(cp, closeRect.Left + padX, closeRect.Top + padX, closeRect.Right - padX, closeRect.Bottom - padX);
                g.DrawLine(cp, closeRect.Right - padX, closeRect.Top + padX, closeRect.Left + padX, closeRect.Bottom - padX);
            }

            // 가운데가 기능일 때: 압정(고정) 단추를 아래 알약에 따로 둬요
            if (!pinBtnRect.IsEmpty)
            {
                if (pinned || hoverPinBtn)
                {
                    using (var pb = new SolidBrush(Theme.AccentSoft))
                        g.FillEllipse(pb, pinBtnRect);
                }
                Color pinInk = (pinned || hoverPinBtn) ? Theme.AccentText : Theme.Readable(Theme.Sub, 4.6, Theme.Panel);
                using (var pp = new Pen(pinned ? Theme.Accent : Theme.Line, 1.2f))
                    g.DrawEllipse(pp, pinBtnRect);
                DrawPushPin(g, pinBtnRect.Left + pinBtnRect.Width / 2f, pinBtnRect.Top + pinBtnRect.Height / 2f - 2f * zoom, 12f * zoom, pinInk, pinned);
            }

            // 쪽이 여러 개일 때: ‹ 1/3 › (마우스 휠로도 넘겨요)
            if (!pageRect.IsEmpty)
            {
                using (var rp = RoundedRect(pageRect, (int)Math.Round(11 * zoom)))
                using (var rb = new SolidBrush(hoverPage != 0 ? Theme.AccentSoft : Theme.Back))
                using (var rl = new Pen(hoverPage != 0 ? Theme.Accent : Theme.Line, 1.2f))
                {
                    g.FillPath(rb, rp);
                    g.DrawPath(rl, rp);
                }
                Color pageInk = hoverPage != 0 ? Theme.AccentText : Theme.Ink;
                float middle = pageRect.Left + pageRect.Width / 2f, top = pageRect.Top;
                using (Font pf = Theme.Bold(9f * zoom))
                using (Font groupFont = Theme.Font(8f * zoom))
                using (var pbr = new SolidBrush(pageInk))
                using (var psf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, FormatFlags = StringFormatFlags.NoWrap })
                {
                    g.DrawString("‹  " + (page + 1) + "/" + PageCount + "  ›", pf, pbr, new RectangleF(pageRect.Left, top + zoom, pageRect.Width, 15f * zoom), psf);
                    g.DrawString(OnExtraPage ? "다른 기능" : "즐겨찾기", groupFont, pbr, new RectangleF(pageRect.Left, top + 16f * zoom, pageRect.Width, 13f * zoom), psf);
                }

                for (int i = 0; i < PageCount; i++)
                {
                    bool active = i == page;
                    float pulse = active && pagePulse.IsRunning ? Math.Max(0f, 1f - pagePulse.ElapsedMilliseconds / (float)PagePulseMs) : 0f;
                    float diameter = (active ? 7f + 4f * pulse : 5f) * zoom;
                    float x = middle + (i - (PageCount - 1) / 2f) * 13f * zoom;
                    float y = top + 35f * zoom;
                    var dot = new RectangleF(x - diameter / 2f, y - diameter / 2f, diameter, diameter);
                    if (active)
                    {
                        using (var light = new SolidBrush(PageLight(i))) g.FillEllipse(light, dot);
                    }
                    else
                    {
                        using (var off = new Pen(Theme.Readable(Theme.Sub, 3, Theme.Back), zoom)) g.DrawEllipse(off, dot);
                    }
                }
            }
        }

        static Color PageLight(int index)
        {
            switch (index % 3)
            {
                case 0: return Theme.Dark ? Color.FromArgb(74, 222, 128) : Color.FromArgb(21, 128, 61);
                case 1: return Theme.Dark ? Color.FromArgb(253, 224, 71) : Color.FromArgb(156, 111, 0);
                default: return Theme.Dark ? Color.FromArgb(251, 113, 133) : Color.FromArgb(190, 18, 60);
            }
        }

        static void DrawPushPin(Graphics g, float centerX, float centerY, float size, Color color, bool pushed)
        {
            GraphicsState state = g.Save();
            g.TranslateTransform(centerX, centerY);
            if (!pushed) g.RotateTransform(32f);
            float s = size / 16f;
            g.ScaleTransform(s, s);

            using (var pen = new Pen(color, 1.6f) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
            using (var brush = new SolidBrush(color))
            {
                PointF[] body = new PointF[]
                {
                    new PointF(-3.8f, -6.2f),
                    new PointF(3.8f, -6.2f),
                    new PointF(2.6f, -1.2f),
                    new PointF(5.2f, 1.4f),
                    new PointF(-5.2f, 1.4f),
                    new PointF(-2.6f, -1.2f)
                };
                if (pushed) g.FillPolygon(brush, body);
                g.DrawPolygon(pen, body);
                g.DrawLine(pen, 0f, 1.4f, 0f, 6.8f);
            }
            g.Restore(state);
        }

        static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = Math.Max(2, radius * 2);
            var p = new GraphicsPath();
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try { StopWheelHook(); } catch { }
                try { watchTimer.Stop(); watchTimer.Dispose(); } catch { }
                pagePulseTimer.Dispose();
                try { tips.Dispose(); } catch { }
            }
            base.Dispose(disposing);
        }
    }
}
