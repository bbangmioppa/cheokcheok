// 척척 도우미 고침 모듈 (v1.42.9용 · 2026-12-22)
// 고치는 것: 설정·매크로를 저장할 때마다 '자동 보관'이 옛 보관 30개를 화면 쪽에서 모두 다시 읽어 몇 초씩 멈추던 문제.
//            녹화 테두리(ㄱ자 선 3px)가 Windows 창 최소 크기(48x39)로 늘어나 빨간 네모로 보이던 문제(EdgeFix).
// 방법: 저장 순간의 보관은 건너뛰고, 저장이 끝나고 손이 쉬는 때 뒤쪽에서 한 번만 보관해요(보관 함수는 척척 것을 그대로 씀).
// CheokCheok.exe.config 의 appDomainManager 로 불려 와요. config 와 이 dll 을 지우면 원래 v1.42.9 그대로예요.
// 원본 소스에서 고치면 이 모듈은 필요 없어요. C# 5 (Windows 기본 csc)로 빌드해요.
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace CheokFix
{
    public sealed class Manager : AppDomainManager
    {
        public override void InitializeNewDomain(AppDomainSetup info)
        {
            base.InitializeNewDomain(info);
            try { if (AppDomain.CurrentDomain.IsDefaultAppDomain()) { try { MoveFix.FirstRun(); } catch { } KeepFix.Begin(); } } catch { }
        }
    }

    public static class KeepFix
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        const int QuietMs = 3000, HandsOffMs = 2000, LongestMs = 60000;
        static int started;
        static Type tMain, tForm;
        static string[] tracked, original;
        static string dir;
        static MethodInfo save, saved;
        static FileSystemWatcher watcher;
        static System.Windows.Forms.Timer timer;
        static int dirty, running, firstChange, lastChange;   // dirty: 0/1
        static bool viewing;

        public static void Begin()
        {
            if (Interlocked.Exchange(ref started, 1) != 0) return;
            var t = new Thread(Find) { IsBackground = true, Name = "CheokFix" };
            t.Start();
        }

        static void Find()
        {
            try
            {
                Assembly cc = null;
                for (int i = 0; i < 1500 && cc == null; i++)
                {
                    cc = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => a.GetName().Name == "CheokCheok");
                    if (cc == null) Thread.Sleep(20);
                }
                if (cc == null) return;
                tMain = cc.GetType("CheokCheok.MainForm");
                tForm = cc.GetType("CheokCheok.AutoKeepForm");
                Type keep = cc.GetType("CheokCheok.AutoKeep"), store = cc.GetType("CheokCheok.Store");
                if (tMain == null || tForm == null || keep == null || store == null) return;
                save = keep.GetMethod("Save", All, null, new[] { typeof(DateTime) }, null);
                saved = store.GetMethod("Saved", All, null, new[] { typeof(string), typeof(string) }, null);
                FieldInfo fTracked = keep.GetField("Tracked", All), fDir = store.GetField("Dir", All);
                if (save == null || saved == null || fTracked == null || fDir == null) return;   // 다른 판이면 아무것도 안 바꿈
                for (int i = 0; i < 6000; i++)
                {
                    Form main = MainWindow();
                    if (main != null)
                    {
                        main.BeginInvoke((Action)delegate { EdgeFix.Install(cc); WheelHost.Install(cc, main); LookFix.Install(cc); SettingsFix.Install(cc, main); WorkFix.Install(cc, main); ReadFix.Install(main); Install((string[])fTracked.GetValue(null), (string)fDir.GetValue(null)); });
                        return;
                    }
                    Thread.Sleep(50);
                }
            }
            catch { }   // 고침 모듈이 실패해도 척척은 원래대로 돌아가요
        }

        // 화면 쪽에서 한 번: 지켜보기를 먼저 켠 다음에만 저장 순간 보관을 건너뛰게 함
        static void Install(string[] list, string folder)
        {
            try
            {
                if (timer != null || list == null || list.Length == 0 || !Directory.Exists(folder)) return;
                original = (string[])list.Clone(); dir = folder;
                watcher = new FileSystemWatcher(folder) { IncludeSubdirectories = true, InternalBufferSize = 32768,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
                watcher.Changed += Seen; watcher.Created += Seen; watcher.Deleted += Seen;
                watcher.Renamed += delegate(object o, RenamedEventArgs e) { Seen(o, e); };
                watcher.Error += delegate { Mark(); };
                watcher.EnableRaisingEvents = true;
                tracked = list;
                Application.ApplicationExit += delegate { Flush(); };
                timer = new System.Windows.Forms.Timer { Interval = 250 };
                timer.Tick += delegate { Tick(); };
                timer.Start();
                Skip(true);
            }
            catch { if (tracked != null) Skip(false); }
        }

        // 목록 칸을 비우면 척척의 '저장할 때 바로 보관'이 건너뛰어져요. 되돌리면 원래대로.
        static void Skip(bool on)
        {
            for (int i = 0; i < tracked.Length; i++) tracked[i] = on ? "\0" + i : original[i];
        }

        static void Seen(object sender, FileSystemEventArgs e)
        {
            if (e.Name != null && original.Contains(e.Name, StringComparer.OrdinalIgnoreCase)) Mark();
        }

        static void Mark()
        {
            int now = Environment.TickCount;
            Volatile.Write(ref lastChange, now);
            if (Interlocked.Exchange(ref dirty, 1) == 0) Volatile.Write(ref firstChange, now);
        }

        static void Tick()
        {
            try
            {
                Form form = Application.OpenForms.Cast<Form>().FirstOrDefault(f => f.GetType() == tForm);
                if ((form != null) != viewing)
                {
                    viewing = form != null;
                    Skip(!viewing);   // 되돌리기 창은 '달라진 자료' 이름을 보여 줘야 해서 그동안은 원래대로
                    if (viewing) Reselect(form);
                }
                if (Volatile.Read(ref dirty) == 0 || Volatile.Read(ref running) != 0) return;
                int now = Environment.TickCount;
                if (now - Volatile.Read(ref lastChange) < QuietMs) return;
                if (HandsOff() < HandsOffMs && now - Volatile.Read(ref firstChange) < LongestMs) return;
                if (!Wanted()) { Interlocked.Exchange(ref dirty, 0); return; }
                Interlocked.Exchange(ref running, 1);
                Interlocked.Exchange(ref dirty, 0);
                ThreadPool.QueueUserWorkItem(delegate { Keep(); });
            }
            catch { }
        }

        static void Keep()
        {
            try { save.Invoke(null, new object[] { DateTime.Now }); }
            catch { }
            finally { Interlocked.Exchange(ref running, 0); }
        }

        // 끝낼 때: 아직 보관 못 한 저장이 있으면 끝내기 전에 보관
        static void Flush()
        {
            try
            {
                for (int i = 0; i < 100 && Volatile.Read(ref running) != 0; i++) Thread.Sleep(100);
                Thread.Sleep(50);   // 마지막 저장 소식이 도착할 틈
                if (Interlocked.Exchange(ref dirty, 0) != 0 && Wanted()) Keep();
            }
            catch { }
        }

        static bool Wanted() { return (string)saved.Invoke(null, new object[] { "자동보관", "1" }) == "1"; }

        static void Reselect(Control c)
        {
            var list = c as ListBox;
            if (list != null && list.SelectedIndex >= 0) { int i = list.SelectedIndex; list.SelectedIndex = -1; list.SelectedIndex = i; }
            foreach (Control k in c.Controls) Reselect(k);
        }

        static int HandsOff()
        {
            var info = new LastInput { Size = 8 };
            return GetLastInputInfo(ref info) ? unchecked(Environment.TickCount - (int)info.Time) : int.MaxValue;
        }

        [StructLayout(LayoutKind.Sequential)] struct LastInput { public uint Size, Time; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput info);
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);

        // 트레이로 숨어서 켜져도 찾게 창 목록에서 찾아요
        static Form MainWindow()
        {
            Form hit = null; int me = System.Diagnostics.Process.GetCurrentProcess().Id;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                int pid; GetWindowThreadProcessId(h, out pid);
                if (pid != me) return true;
                var c = Control.FromHandle(h) as Form;
                if (c == null || c.GetType() != tMain) return true;
                hit = c; return false;
            }, IntPtr.Zero);
            return hit;
        }
    }

    // 녹화 테두리 창은 WS_POPUP이 없어서 Windows가 최소 크기로 늘려요. 창이 보이는 순간 WS_POPUP을 주고 원래 자리(wanted)로 되돌려요.
    // 원본에서는 RecordingEdge·RecordingFrame 의 CreateParams 에 cp.Style |= WS_POPUP(0x80000000) 한 줄이면 돼요.
    public static class EdgeFix
    {
        delegate void WinEvent(IntPtr hook, int ev, IntPtr h, int obj, int child, int thread, int time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(int min, int max, IntPtr mod, WinEvent f, int pid, int thread, int flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, int flags);
        [DllImport("kernel32.dll")] static extern int GetCurrentThreadId();
        static WinEvent keep;   // 콜백이 치워지지 않게 잡아 둠
        static FieldInfo[] wanted;

        // 화면 스레드에서 한 번
        public static void Install(Assembly cc)
        {
            try
            {
                if (keep != null) return;
                wanted = new[] { "CheokCheok.RecordingEdge", "CheokCheok.RecordingFrame" }
                    .Select(n => cc.GetType(n)).Where(x => x != null)
                    .Select(x => x.GetField("wanted", BindingFlags.Instance | BindingFlags.NonPublic))
                    .Where(x => x != null && x.FieldType == typeof(System.Drawing.Rectangle)).ToArray();
                if (wanted.Length == 0) return;
                keep = Shown;
                SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, keep, System.Diagnostics.Process.GetCurrentProcess().Id, GetCurrentThreadId(), 0);
            }
            catch { }
        }

        static void Shown(IntPtr hook, int ev, IntPtr h, int obj, int child, int thread, int time)
        {
            try
            {
                if (obj != 0) return;
                Control c = Control.FromHandle(h);
                if (c == null) return;
                FieldInfo f = wanted.FirstOrDefault(x => x.DeclaringType == c.GetType());
                if (f == null) return;
                var r = (System.Drawing.Rectangle)f.GetValue(c);
                SetWindowLong(h, -16, GetWindowLong(h, -16) | unchecked((int)0x80000000));
                SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, 0x0034);   // NOZORDER·NOACTIVATE·FRAMECHANGED
            }
            catch { }
        }
    }
}