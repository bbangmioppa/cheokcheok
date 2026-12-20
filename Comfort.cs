// 12/20 item 864 편의 4종: 야간 블루라이트 필터 · 흔들면 커서 크게 · Alt+휠 창 투명도 · 사진 합치기
// 셋(필터·커서·투명도)은 처음엔 꺼짐. 화면·커서 설정을 바꾸지 않고 클릭이 통과하는 덧창만 써서, 척척이 꺼지면 같이 사라져요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class Comfort
    {
        internal const string Night = "편의.야간필터", BigCursor = "편의.커서확대", AltFade = "편의.휠투명";
        internal const string NightTitle = "야간 블루라이트 필터", CursorTitle = "흔들면 커서 크게", FadeTitle = "Alt+휠 창 투명도", MergeTitle = "사진 합치기";
        internal const string NightHow = "· 밤에 눈이 부실 때 켜요. 화면 전체가 살짝 주황빛이 돼요(클릭은 그대로 통과 · 캡처에는 안 묻어요).\n· 다시 누르면 바로 원래 색이에요.";
        internal const string CursorHow = "· 마우스를 어디 뒀는지 안 보일 때, 좌우로 빠르게 서너 번 흔들어요.\n· 1초쯤 커서가 2배 크기로 보였다가 돌아와요(윈도우 설정은 안 바꿔요).";
        internal const string FadeHow = "· 뒤의 창을 비춰 보고 싶을 때, 그 창 위에서 Alt를 누른 채 마우스 휠을 굴려요.\n· 아래로 = 더 투명하게, 위로 = 더 진하게(끝까지 올리면 원래대로). 예: 엑셀을 반쯤 비치게 두고 뒤 도면 보기.";
        internal const string MergeHow = "· 사진 2~3장을 한 장으로 붙여 보낼 때 써요.\n· [사진 고르기] → 가로/세로 선택 → [복사]해서 Ctrl+V 하거나 [파일로 저장].";

        static List<Overlay> night = new List<Overlay>();
        static string nightScreens;
        static System.Windows.Forms.Timer nightKeep, shakeTimer;
        static Shake shake;
        static Overlay big;
        static int bigUntil;
        static IntPtr hook;
        static Hook.Proc proc;   // 훅이 쓰는 동안 버려지지 않게 잡아 둠
        static System.Threading.SynchronizationContext ui;
        static readonly HashSet<IntPtr> faded = new HashSet<IntPtr>();

        internal static bool On(string key) { return Store.GetBool(key, false); }
        internal static void Toggle(string key) { Set(key, !On(key)); }
        internal static void Set(string key, bool on)
        {
            SettingsDraft.Outside(delegate { Store.SetBool(key, on); });
            Apply();
        }

        // 저장된 켜짐/꺼짐대로 맞춰요(켤 때 한 번 + 바꿀 때마다)
        internal static void Apply()
        {
            try { ApplyNight(On(Night)); ApplyShake(On(BigCursor)); ApplyFade(On(AltFade)); }
            catch (Exception e) { Store.Log("편의 기능 " + e.Message); }
        }
        internal static void StopAll() { ApplyNight(false); ApplyShake(false); ApplyFade(false); }

        // ── 야간 필터: 모니터마다 옅은 주황 덧창 ──
        internal static int NightWindows { get { return night.Count; } }
        static string Screens() { return String.Join(";", Screen.AllScreens.Select(s => s.Bounds.ToString()).ToArray()); }
        static void ApplyNight(bool on)
        {
            if (!on)
            {
                if (nightKeep != null) { nightKeep.Dispose(); nightKeep = null; }
                foreach (Overlay o in night) o.Dispose();
                night.Clear(); nightScreens = null;
                return;
            }
            if (nightKeep == null)
            {
                nightKeep = new System.Windows.Forms.Timer { Interval = 2000 };
                nightKeep.Tick += delegate
                {
                    if (Screens() != nightScreens) ApplyNight(true);
                    else foreach (Overlay o in night) o.Raise();   // 나중에 뜬 맨 위 창도 덮게
                };
                nightKeep.Start();
            }
            if (nightScreens == Screens()) return;
            foreach (Overlay o in night) o.Dispose();
            night = Screen.AllScreens.Select(s => new Overlay(s.Bounds, Color.FromArgb(255, 120, 0), 38, false, null)).ToList();
            nightScreens = Screens();
        }

        // ── 흔들면 커서 크게 ──
        internal static bool ShakeWatching { get { return shakeTimer != null; } }
        static void ApplyShake(bool on)
        {
            if (!on)
            {
                if (shakeTimer != null) { shakeTimer.Dispose(); shakeTimer = null; }
                if (big != null) { big.Dispose(); big = null; }
                return;
            }
            if (shakeTimer != null) return;
            shake = new Shake();
            shakeTimer = new System.Windows.Forms.Timer { Interval = 25 };
            shakeTimer.Tick += delegate { ShakeStep(Cursor.Position, Environment.TickCount, Control.MouseButtons != MouseButtons.None); };
            shakeTimer.Start();
        }
        internal static bool BigShown { get { return big != null; } }
        internal static void ShakeStep(Point at, int now, bool dragging)
        {
            if (shake == null) shake = new Shake();
            if (!dragging && shake.Feed(at.X, now)) bigUntil = now + 900;   // 끌기(드래그) 중 흔들림은 무시
            bool show = bigUntil != 0 && unchecked(bigUntil - now) > 0;
            if (!show) { bigUntil = 0; if (big != null) { big.Dispose(); big = null; } return; }
            int z = Math.Max(1, (int)Math.Round(SystemInformation.CursorSize.Height / 32.0));
            if (big == null) big = new Overlay(new Rectangle(at, new Size(46 * z, 68 * z)), Color.Magenta, 255, true, delegate(Graphics g) { DrawArrow(g, z); });
            big.MoveTo(at);
        }
        // 윈도우 화살표 모양을 2배로(끝이 덧창의 왼쪽 위 = 실제 커서 끝)
        static void DrawArrow(Graphics g, int z)
        {
            Point[] p = new[] { new Point(0, 0), new Point(0, 34), new Point(8, 27), new Point(13, 40), new Point(20, 37), new Point(15, 25), new Point(25, 24) }
                .Select(q => new Point(q.X * z * 8 / 5 + 1, q.Y * z * 8 / 5 + 1)).ToArray();
            g.FillPolygon(Brushes.White, p);
            using (var pen = new Pen(Color.Black, 2.5f * z)) g.DrawPolygon(pen, p);
        }

        // ── Alt+휠 창 투명도 ──
        internal static bool FadeHooked { get { return hook != IntPtr.Zero; } }
        static void ApplyFade(bool on)
        {
            if (on && hook == IntPtr.Zero)
            {
                ui = System.Threading.SynchronizationContext.Current;
                if (ui == null) ui = new WindowsFormsSynchronizationContext();
                proc = OnWheel;
                hook = Hook.SetWindowsHookEx(Hook.WH_MOUSE_LL, proc, Hook.GetModuleHandle(null), 0);
                if (hook == IntPtr.Zero) Store.Log("휠 투명도: 훅을 못 걸었어요");
            }
            else if (!on)
            {
                if (hook != IntPtr.Zero) { Hook.UnhookWindowsHookEx(hook); hook = IntPtr.Zero; }
                foreach (IntPtr w in faded) WindowTools.Fade(w, 100);   // 끄면 흐리게 해 둔 창을 되돌려요
                faded.Clear();
            }
        }

        [StructLayout(LayoutKind.Sequential)] struct POINT { internal int X, Y; }
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr w, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr w, StringBuilder name, int max);
        [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr w);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint process);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);

        internal static bool Fadeable(IntPtr w)
        {
            if (w == IntPtr.Zero || IsHungAppWindow(w)) return false;
            uint process;
            GetWindowThreadProcessId(w, out process);
            if (process == System.Diagnostics.Process.GetCurrentProcess().Id) return false;
            var name = new StringBuilder(64);
            GetClassName(w, name, name.Capacity);
            string c = name.ToString();
            return c != "Progman" && c != "WorkerW" && c != "Shell_TrayWnd" && c != "Shell_SecondaryTrayWnd";   // 바탕화면·작업표시줄은 제외
        }

        static IntPtr OnWheel(int code, IntPtr w, IntPtr l)
        {
            const int WM_MOUSEWHEEL = 0x020A;
            if (code >= 0 && w.ToInt32() == WM_MOUSEWHEEL && Native.Down((int)Keys.Menu) && !Native.Down((int)Keys.ControlKey))
            {
                var m = (Hook.MS)Marshal.PtrToStructure(l, typeof(Hook.MS));
                if ((m.flags & Hook.LLMHF_INJECTED) == 0 && !HelpKey.Busy)   // 매크로가 보낸 휠은 그대로 둠
                {
                    IntPtr target = GetAncestor(WindowFromPoint(new POINT { X = m.x, Y = m.y }), 2);
                    if (Fadeable(target))
                    {
                        int step = (short)(m.data >> 16) > 0 ? 10 : -10;
                        // 안 쓰는 키를 한 번 섞어, Alt를 뗄 때 앞 창의 메뉴줄이 켜지지 않게 해요
                        keybd_event(0xE8, 0, 0, Sender.Mark);
                        keybd_event(0xE8, 0, 2, Sender.Mark);
                        ui.Post(delegate { if (WindowTools.Fade(target, step) >= 0) faded.Add(target); }, null);   // 훅은 바로 돌려줌
                        return new IntPtr(1);
                    }
                }
            }
            return Hook.CallNextHookEx(hook, code, w, l);
        }
    }

    // 좌우로 빠르게 여러 번 방향을 바꾸면 '흔들기'
    internal sealed class Shake
    {
        const int Stroke = 40, Turns = 4, Span = 700;
        readonly Queue<int> turns = new Queue<int>();
        int dir, edge;
        bool started;
        internal bool Feed(int x, int ms)
        {
            if (!started) { started = true; edge = x; return false; }
            if (dir == 0) { if (Math.Abs(x - edge) >= Stroke) { dir = Math.Sign(x - edge); edge = x; } }
            else if ((x - edge) * dir > 0) edge = x;
            else if ((edge - x) * dir >= Stroke) { dir = -dir; edge = x; turns.Enqueue(ms); }
            while (turns.Count > 0 && unchecked(ms - turns.Peek()) > Span) turns.Dequeue();
            return turns.Count >= Turns;
        }
    }

    // 클릭이 통과하고 초점을 안 뺏는 맨 위 덧창(Form 이 아니라서 '열린 창 모두' 처리에 안 섞여요)
    internal sealed class Overlay : NativeWindow, IDisposable
    {
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr w, int key, byte alpha, uint flags);
        [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr w, uint affinity);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr w, int action);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
        static readonly IntPtr TopMost = new IntPtr(-1);
        readonly Color back;
        readonly Action<Graphics> paint;

        internal Overlay(Rectangle at, Color back, byte alpha, bool keyed, Action<Graphics> paint)
        {
            this.back = back; this.paint = paint;
            CreateHandle(new CreateParams
            {
                Style = unchecked((int)0x80000000),   // WS_POPUP
                ExStyle = Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE,
                X = at.X, Y = at.Y, Width = at.Width, Height = at.Height
            });
            SetLayeredWindowAttributes(Handle, keyed ? ColorTranslator.ToWin32(back) : 0, alpha, keyed ? 1u : 2u);
            SetWindowDisplayAffinity(Handle, 0x11);   // 화면 캡처·글자 뽑기에는 안 찍힘
            ShowWindow(Handle, 4);                     // 초점 안 뺏고 보이기
        }
        internal void Raise() { SetWindowPos(Handle, TopMost, 0, 0, 0, 0, 0x13); }
        internal void MoveTo(Point p) { SetWindowPos(Handle, TopMost, p.X, p.Y, 0, 0, 0x11); }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x14)   // WM_ERASEBKGND
            {
                using (Graphics g = Graphics.FromHdc(m.WParam)) { g.Clear(back); if (paint != null) paint(g); }
                m.Result = new IntPtr(1);
                return;
            }
            base.WndProc(ref m);
        }
        public void Dispose() { if (Handle != IntPtr.Zero) DestroyHandle(); }
    }

    // ── 사진 2~3장을 한 장으로 ──
    internal sealed class MergeForm : WorkToolForm
    {
        internal const int MaxSide = 3000;
        static MergeForm current;
        readonly List<string> files = new List<string>();
        readonly ListBox list;
        readonly RadioButton across, down;
        readonly PictureBox preview;
        Bitmap made;

        internal static void Open()
        {
            if (current == null || current.IsDisposed) current = new MergeForm();
            current.Show(); current.Activate();
        }

        internal MergeForm() : base(Comfort.MergeTitle, 470)
        {
            ClientSize = new Size(600, ClientSize.Height); MinimumSize = new Size(600, MinimumSize.Height);   // 아래 단추 5개가 잘리지 않게
            var tips = new ToolTip { AutoPopDelay = 20000, ShowAlways = true };
            Disposed += delegate { tips.Dispose(); if (made != null) made.Dispose(); };
            list = new ListBox { Height = 62, IntegralHeight = false, BackColor = Theme.Panel, ForeColor = Theme.Ink };
            AddField("고른 사진", list, 70);
            var way = new FlowLayoutPanel { Height = 30, WrapContents = false };
            across = new RadioButton { Text = "가로로 (옆으로)", AutoSize = true, Checked = true };
            down = new RadioButton { Text = "세로로 (위아래)", AutoSize = true };
            across.CheckedChanged += delegate { Render(); };
            way.Controls.Add(across); way.Controls.Add(down);
            AddField("붙이는 방향", way);
            preview = new PictureBox { Height = 170, SizeMode = PictureBoxSizeMode.Zoom, BackColor = Theme.Panel };
            AddField("미리보기", preview, 178);
            tips.SetToolTip(AddAction("사진 고르기", 100, Pick, true), "사진 2~3장을 Ctrl 누른 채 한 번에 골라요.");
            tips.SetToolTip(AddAction("순서 바꾸기", 100, delegate
            {
                if (files.Count < 2) return;
                string first = files[0]; files.RemoveAt(0); files.Add(first);
                Render();
            }, false), "맨 앞 사진을 맨 뒤로 보내요.");
            tips.SetToolTip(AddAction("복사", 62, delegate
            {
                if (!Ready()) return;
                try { Clipboard.SetImage(made); result.Text = "복사했어요. 붙일 곳에서 Ctrl+V"; }
                catch (ExternalException) { result.Text = "다른 프로그램이 클립보드를 쓰는 중이에요. 다시 눌러 주세요."; }
            }, false), "합친 사진을 클립보드에 넣어요(메신저·문서에 Ctrl+V).");
            tips.SetToolTip(AddAction("파일로 저장", 100, Save, false), "합친 사진을 PNG나 JPG 파일로 저장해요.");
            result.Text = "[사진 고르기]로 2~3장을 골라 주세요.";
        }

        bool Ready()
        {
            if (made == null) result.Text = "먼저 사진 2~3장을 골라 주세요.";
            return made != null;
        }

        void Pick()
        {
            using (var open = new OpenFileDialog { Multiselect = true, Title = "합칠 사진 2~3장", Filter = "사진|*.jpg;*.jpeg;*.png;*.bmp;*.gif" })
                if (open.ShowDialog(this) == DialogResult.OK) Use(open.FileNames);
        }

        internal void Use(string[] picked)
        {
            if (picked.Length < 2 || picked.Length > 3) { result.Text = "2장 또는 3장을 골라 주세요. (지금 " + picked.Length + "장)"; return; }
            files.Clear();
            files.AddRange(picked.OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase));
            Render();
        }

        void Render()
        {
            if (files.Count < 2) return;
            list.Items.Clear();
            foreach (string f in files) list.Items.Add(Path.GetFileName(f));
            preview.Image = null;
            if (made != null) { made.Dispose(); made = null; }
            var images = new List<Bitmap>();
            try
            {
                foreach (string f in files) images.Add(Load(f));
                made = Merge(images, down.Checked);
                preview.Image = made;
                result.Text = made.Width + " × " + made.Height + " 로 합쳤어요. [복사] 또는 [파일로 저장]";
            }
            catch (Exception ex)
            {
                Store.Log("사진 합치기 실패: " + ex.GetType().Name);
                result.Text = "사진을 열지 못했어요. 다른 파일을 골라 주세요.";
            }
            finally { foreach (Bitmap b in images) b.Dispose(); }
        }

        // 파일을 잡아 두지 않게 복사해 읽고, 휴대폰 사진의 회전 표시(EXIF)를 적용
        internal static Bitmap Load(string path)
        {
            using (var stream = new MemoryStream(File.ReadAllBytes(path)))
            using (Image image = Image.FromStream(stream))
            {
                if (image.PropertyIdList.Contains(0x0112))
                {
                    int o = image.GetPropertyItem(0x0112).Value[0];
                    RotateFlipType[] turn = { RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipNone, RotateFlipType.RotateNoneFlipX,
                        RotateFlipType.Rotate180FlipNone, RotateFlipType.Rotate180FlipX, RotateFlipType.Rotate90FlipX,
                        RotateFlipType.Rotate90FlipNone, RotateFlipType.Rotate270FlipX, RotateFlipType.Rotate270FlipNone };
                    if (o > 1 && o < turn.Length) image.RotateFlip(turn[o]);
                }
                return new Bitmap(image);
            }
        }

        // 가로 = 높이를 맞춰 옆으로, 세로 = 너비를 맞춰 아래로(가장 작은 쪽에 맞춰 흐려지지 않게)
        internal static Bitmap Merge(IList<Bitmap> images, bool vertical)
        {
            int side = Math.Min(MaxSide, images.Min(i => vertical ? i.Width : i.Height));
            Size[] sizes = images.Select(i => vertical
                ? new Size(side, Math.Max(1, (int)Math.Round(i.Height * (double)side / i.Width)))
                : new Size(Math.Max(1, (int)Math.Round(i.Width * (double)side / i.Height)), side)).ToArray();
            var all = new Bitmap(vertical ? side : sizes.Sum(s => s.Width), vertical ? sizes.Sum(s => s.Height) : side);
            using (Graphics g = Graphics.FromImage(all))
            using (var edge = new ImageAttributes())
            {
                edge.SetWrapMode(WrapMode.TileFlipXY);   // 이음새에 흰 줄이 안 생기게
                g.Clear(Color.White);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                int at = 0;
                for (int i = 0; i < images.Count; i++)
                {
                    var to = new Rectangle(new Point(vertical ? 0 : at, vertical ? at : 0), sizes[i]);
                    g.DrawImage(images[i], to, 0, 0, images[i].Width, images[i].Height, GraphicsUnit.Pixel, edge);
                    at += vertical ? sizes[i].Height : sizes[i].Width;
                }
            }
            return all;
        }

        void Save()
        {
            if (!Ready()) return;
            using (var save = new SaveFileDialog { Title = "합친 사진 저장", Filter = "PNG|*.png|JPG|*.jpg",
                FileName = "합친사진_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"), OverwritePrompt = true })
            {
                if (save.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    made.Save(save.FileName, save.FilterIndex == 2 ? ImageFormat.Jpeg : ImageFormat.Png);
                    result.Text = "저장했어요: " + Path.GetFileName(save.FileName);
                }
                catch (Exception ex)
                {
                    Store.Log("사진 저장 실패: " + ex.GetType().Name);
                    result.Text = "저장하지 못했어요. 다른 폴더나 이름으로 해 주세요.";
                }
            }
        }
    }
}
