// 켜 두기 두 가지: ① 화면 꺼짐 방지(옛 '화면꺼짐방지') ② 꺼진 프로그램 다시 켜기(옛 '자동재실행').
// 둘 다 마우스·키보드를 대신 움직이지 않아요. ②는 사람이 쓰는 중이면 손을 뗄 때까지 기다렸다 켜요.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class KeepAwake
    {
        internal const string HowTo = "언제: 긴 내려받기·발표·화면 보기 중에 화면이 꺼지거나 절전되면 곤란할 때\n"
            + "어떻게: 켜 두면 그동안만 막아요. 끄거나 척척을 끝내면 원래대로예요. 마우스를 대신 움직이지 않고, 회사 보안의 자동 잠금은 못 막을 수 있어요.";
        const uint Continuous = 0x80000000, System_ = 0x1, Display = 0x2;
        [DllImport("kernel32.dll")] static extern uint SetThreadExecutionState(uint flags);

        internal static bool On { get; private set; }
        internal static bool KeepDisplay { get { return Store.GetBool("꺼짐방지.화면", true); } }

        internal static uint Flags(bool on, bool display) { return on ? Continuous | System_ | (display ? Display : 0) : Continuous; }

        // Windows 는 부른 실(thread)마다 따로 기억해요 → 늘 화면 실에서 불러요. 척척이 끝나면 저절로 풀려요.
        internal static bool Set(bool on)
        {
            if (SetThreadExecutionState(Flags(on, KeepDisplay)) == 0) { Store.Log("화면 꺼짐 방지 실패"); return false; }
            On = on;
            return true;
        }
    }

    internal static class Revive
    {
        internal const string HowTo = "언제: 늘 켜 둬야 하는 프로그램이 가끔 저절로 꺼질 때\n"
            + "어떻게: 프로그램(.exe)을 넣고 [감시 시작]. 꺼지면 다시 켜요(직접 끈 것도 다시 켜니, 끌 때는 먼저 [감시 중지]). 내가 마우스·키보드를 쓰는 중이면 손을 뗀 뒤에 켜요.";
        const string ListFile = "다시켜기.txt";
        internal const int MaxPerMinute = 5;

        internal sealed class Item
        {
            internal string Path = "", State = "";
            internal bool Paused;
            internal readonly List<DateTime> Starts = new List<DateTime>();
        }

        internal static readonly List<Item> Items = new List<Item>();
        internal static bool Watching { get; private set; }
        internal static event Action Changed;
        internal static Func<bool> Busy;   // 매크로가 도는 중이면 쉬기
        static Timer timer;
        static bool loaded;
        static bool checking;        // 앞 확인이 아직 안 끝났으면 건너뜀(두 번 켜지 않게)
        static volatile int round;   // 감시를 끄거나 다시 시작하면 늘어나서, 뒤에서 하던 일은 버려요
        static Control screen;       // 뒤에서 한 일을 화면 줄로 돌려보내는 곳

        // 확인·실행은 뒤에서(느린 경로·백신 검사에 화면이 멈추지 않게). 시험에서는 바로 실행으로 바꿔 끼워요
        internal static Action<Action> Background = work =>
        {
            var thread = new System.Threading.Thread(() => work()) { IsBackground = true };
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
        };

        // 시험에서 바꿔 끼우는 곳
        internal static Func<string, bool> IsRunning = path =>
        {
            Process[] found = Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(path));
            foreach (Process p in found) p.Dispose();
            return found.Length > 0;
        };
        internal static Action<string> Launch = path =>
        {
            using (Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = System.IO.Path.GetDirectoryName(path) })) { }
        };
        internal static Func<int> IdleMs = () =>
        {
            var info = new LASTINPUT { Size = 8 };
            return GetLastInputInfo(ref info) ? unchecked(Environment.TickCount - (int)info.Tick) : 0;
        };
        [StructLayout(LayoutKind.Sequential)] struct LASTINPUT { public uint Size, Tick; }
        [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LASTINPUT info);

        internal static int Seconds
        {
            get { int s; return int.TryParse(Store.Get("다시켜기.간격", "10"), out s) ? Math.Max(3, Math.Min(600, s)) : 10; }
        }

        static void Raise() { Action a = Changed; if (a != null) a(); }

        internal static void Load()
        {
            Items.Clear(); loaded = true;
            foreach (string line in Store.ReadLines(ListFile))
                if (line.Trim().Length > 0 && !line.StartsWith("#")) Items.Add(new Item { Path = line.Trim() });
        }
        static void Save() { Store.WriteLines(ListFile, new[] { "# 꺼지면 다시 켤 프로그램(한 줄에 하나)" }.Concat(Items.Select(i => i.Path))); }

        // null = 넣었어요, 아니면 까닭
        internal static string Add(string path)
        {
            if (!loaded) Load();
            path = (path ?? "").Trim().Trim('"');
            if (!path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return ".exe 프로그램만 넣을 수 있어요.";
            if (!System.IO.Path.IsPathRooted(path) || !File.Exists(path)) return "파일을 찾지 못했어요.";
            if (string.Equals(path, Application.ExecutablePath, StringComparison.OrdinalIgnoreCase)) return "척척 자신은 넣을 수 없어요.";
            if (Items.Any(i => string.Equals(i.Path, path, StringComparison.OrdinalIgnoreCase))) return "이미 목록에 있어요.";
            Items.Add(new Item { Path = path }); Save(); Raise();
            return null;
        }
        internal static void Remove(Item item) { if (Items.Remove(item)) { Save(); Raise(); } }

        internal static void Start()
        {
            if (!loaded) Load();
            foreach (Item i in Items) { i.Paused = false; i.Starts.Clear(); i.State = ""; }
            Watching = true; round++;
            if (timer == null) { timer = new Timer(); timer.Tick += delegate { Check(DateTime.Now); }; }
            timer.Interval = Seconds * 1000; timer.Start();
            Check(DateTime.Now);
        }

        internal static void Stop()
        {
            Watching = false; round++;
            if (timer != null) { timer.Stop(); timer.Dispose(); timer = null; }
            foreach (Item i in Items) i.State = "";
            Raise();
        }

        sealed class Seen { internal Item Item; internal bool Running, Exists; internal string Error; }

        static void OnScreen(Action work)
        {
            if (!screen.InvokeRequired) { work(); return; }
            try { screen.BeginInvoke(work); } catch (InvalidOperationException) { checking = false; }   // 척척이 끝나는 중
        }

        // shortcut: 한 번에 한 줄기라 켜기 하나가 오래 걸리면(관리자 확인 창 등) 다음 확인도 밀려요. 문제 되면 프로그램마다 따로.
        internal static void Check(DateTime now)
        {
            if (!Watching || checking) return;
            checking = true;
            if (screen == null) { screen = new Control(); IntPtr made = screen.Handle; }
            int mine = round, need = Math.Max(500, MacroEngine.ReadPause("매크로사람우선대기", 1500));
            Item[] items = Items.ToArray();
            Background(delegate
            {
                Seen[] seen = items.Select(Look).ToArray();
                OnScreen(delegate { Decide(seen, now, need, mine); });
            });
        }

        static Seen Look(Item i)   // 뒤에서
        {
            var s = new Seen { Item = i };
            try { s.Running = IsRunning(i.Path); if (!s.Running) s.Exists = File.Exists(i.Path); }
            catch (Exception e) { s.Error = e.Message; }
            return s;
        }

        static string Waiting(int need)
        {
            if (Busy != null && Busy()) return "꺼짐 · 매크로가 끝나면 켜요";
            return IdleMs() < need ? "꺼짐 · 손을 떼면 켜요" : null;
        }

        static void Decide(Seen[] seen, DateTime now, int need, int mine)   // 화면 줄
        {
            if (mine != round) { checking = false; return; }
            var go = new List<Item>();
            foreach (Seen s in seen)
            {
                Item i = s.Item;
                if (!Items.Contains(i)) continue;
                string name = System.IO.Path.GetFileName(i.Path);
                if (s.Error != null) { i.State = "실패 · " + s.Error; Store.Log("다시 켜기 " + s.Error); continue; }
                if (s.Running) { i.State = "실행 중"; continue; }
                if (i.Paused) continue;
                if (!s.Exists) { i.State = "실패 · 파일이 없어요"; continue; }
                i.Starts.RemoveAll(t => (now - t).TotalSeconds >= 60);
                if (i.Starts.Count >= MaxPerMinute)
                {
                    i.Paused = true; i.State = "일시정지 · 1분에 " + MaxPerMinute + "번 꺼짐";
                    Store.Log("다시 켜기 일시정지: " + name);
                    Toast.Show(name + " 이(가) 계속 꺼져서 다시 켜기를 멈췄어요.\n[감시 중지] 뒤 다시 시작하면 또 켜요.");
                    continue;
                }
                string wait = Waiting(need);
                if (wait != null) { i.State = wait; continue; }
                i.Starts.Add(now); i.State = "켜는 중…"; go.Add(i);
            }
            Raise();
            if (go.Count == 0) { checking = false; return; }
            Background(delegate
            {
                foreach (Item item in go)
                {
                    Item i = item;
                    if (mine != round) break;
                    string wait = null, error = null;
                    try { wait = Waiting(need); if (wait == null) Launch(i.Path); }   // 앞 것을 켜는 사이에 손을 댔을 수 있어요
                    catch (Exception e) { error = e.Message; }
                    OnScreen(delegate { Launched(i, now, wait, error, mine); });
                }
                OnScreen(delegate { checking = false; });
            });
        }

        static void Launched(Item i, DateTime now, string wait, string error, int mine)   // 화면 줄
        {
            string name = System.IO.Path.GetFileName(i.Path);
            if (wait != null) i.Starts.Remove(now);
            else if (error != null) Store.Log("다시 켜기 " + error);
            else { Store.Log("다시 켜기: " + name); Toast.Show("꺼져 있어서 다시 켰어요: " + name); }
            if (mine != round) return;
            i.State = wait ?? (error != null ? "실패 · " + error : "다시 켰어요 (" + now.ToString("HH:mm:ss") + ")");
            Raise();
        }
    }

    internal sealed class ReviveForm : Form
    {
        readonly ListView list;
        readonly Button toggle;
        static ReviveForm current;
        readonly SettingsDraft draft = new SettingsDraft();   // 아래 두 설정(자동 시작·간격)은 [저장] 때 남겨요

        protected override void Dispose(bool disposing)
        {
            if (disposing && !draft.Closed) { draft.Undo(); draft.Close(); }
            base.Dispose(disposing);
        }

        internal static void Open()
        {
            if (current == null || current.IsDisposed) current = new ReviveForm();
            current.Show(); current.Activate();
        }

        internal ReviveForm()
        {
            float z = Theme.Zoom;
            Text = "꺼진 프로그램 다시 켜기"; Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            ClientSize = new Size(640, 494); MinimumSize = new Size(560, 434);
            StartPosition = FormStartPosition.CenterScreen;
            if (!Revive.Watching) Revive.Load();

            var head = new Label { Text = Revive.HowTo, Dock = DockStyle.Top, Height = (int)(66 * z), ForeColor = Theme.Sub, Padding = new Padding(0, 0, 0, 8) };
            list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, ShowItemToolTips = true };
            list.Columns.Add("프로그램", 200); list.Columns.Add("상태", 360);

            var options = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = (int)(40 * z), WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
            var auto = new CheckBox { Text = "척척을 켜면 바로 감시 시작", AutoSize = true, Checked = Store.GetBool("다시켜기.자동", false) };
            auto.CheckedChanged += delegate { draft.Edit(delegate { Store.SetBool("다시켜기.자동", auto.Checked); }); };
            var seconds = new NumericUpDown { Minimum = 3, Maximum = 600, Value = Revive.Seconds, Width = 60 };
            seconds.ValueChanged += delegate { draft.Edit(delegate { Store.Set("다시켜기.간격", ((int)seconds.Value).ToString()); }); if (Revive.Watching) Revive.Start(); };
            options.Controls.AddRange(new Control[] { auto, new Label { Text = "   확인 간격(초)", AutoSize = true, Padding = new Padding(0, 3, 0, 0) }, seconds });

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = (int)(52 * z), FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 12, 0, 0) };
            toggle = Ui.MainButton("감시 시작", new Rectangle(0, 0, 120, 36));
            toggle.Click += delegate
            {
                if (Revive.Watching) Revive.Stop();
                else if (Revive.Items.Count == 0) Toast.Show("먼저 다시 켤 프로그램을 넣어 주세요.");
                else Revive.Start();
            };
            var remove = Ui.SubButton("지우기", new Rectangle(0, 0, 90, 36));
            remove.Click += delegate { if (list.SelectedItems.Count > 0) Revive.Remove((Revive.Item)list.SelectedItems[0].Tag); };
            var file = Ui.SubButton("파일에서 추가", new Rectangle(0, 0, 130, 36)); file.Click += delegate { PickFile(); };
            var running = Ui.SubButton("켜진 것에서 추가", new Rectangle(0, 0, 150, 36)); running.Click += delegate { PickRunning(running); };
            bar.Controls.AddRange(new Control[] { toggle, remove, file, running });

            var tips = new ToolTip { AutoPopDelay = 20000 };
            tips.SetToolTip(toggle, "감시를 켜면 이 창을 닫아도 척척이 켜져 있는 동안 계속 지켜봐요.");
            tips.SetToolTip(running, "지금 켜 둔 프로그램 목록에서 골라 넣어요.");
            tips.SetToolTip(file, "프로그램(.exe) 파일을 직접 골라 넣어요.");
            tips.SetToolTip(remove, "고른 줄을 목록에서만 지워요(프로그램 파일은 그대로).");
            tips.SetToolTip(auto, "다음에 척척을 켤 때 [감시 시작]을 누르지 않아도 바로 지켜봐요.");
            tips.SetToolTip(seconds, "몇 초마다 꺼졌는지 볼지 정해요(처음 10초).");

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
            body.Controls.Add(list); body.Controls.Add(head); body.Controls.Add(options); body.Controls.Add(bar);
            Controls.Add(body);
            var save = Ui.SubButton("저장", new Rectangle(0, 0, 110, 36));
            save.Click += delegate { draft.Keep(); DialogResult = DialogResult.OK; Close(); };
            Button cancel = SaveAsk.Footer(this, save);
            draft.Default("다시켜기.자동", "0");
            draft.Default("다시켜기.간격", "10");
            draft.Reverted = delegate { if (Revive.Watching) Revive.Start(); };
            SaveAsk.Attach(this, cancel, delegate { return draft.Dirty; }, delegate { draft.Keep(); return true; }, delegate { draft.Undo(); });
            FormClosed += delegate { draft.Close(); };
            Revive.Changed += Fill;
            Disposed += delegate { Revive.Changed -= Fill; tips.Dispose(); };
            Fill();
        }

        void Fill()
        {
            toggle.Text = Revive.Watching ? "감시 중지" : "감시 시작";
            var keep = list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag : null;
            list.BeginUpdate(); list.Items.Clear();
            foreach (Revive.Item i in Revive.Items)
            {
                var row = new ListViewItem(new[] { Path.GetFileName(i.Path), i.State.Length > 0 ? i.State : Revive.Watching ? "확인 중" : "감시 안 함" }) { Tag = i, ToolTipText = i.Path };
                row.Selected = ReferenceEquals(i, keep);
                list.Items.Add(row);
            }
            list.EndUpdate();
        }

        void Added(string why) { if (why != null) Toast.Show(why); }

        void PickFile()
        {
            using (var d = new OpenFileDialog { Filter = "프로그램 (*.exe)|*.exe", DereferenceLinks = true })
                if (d.ShowDialog(this) == DialogResult.OK) Added(Revive.Add(d.FileName));
        }

        void PickRunning(Control under)
        {
            var found = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int mine = Process.GetCurrentProcess().Id;
            foreach (Process p in Process.GetProcesses())
            {
                try { if (p.Id != mine && p.MainWindowHandle != IntPtr.Zero) found[p.ProcessName] = p.MainModule.FileName; }
                catch { }   // 권한이 다른 프로그램은 건너뜀
                finally { p.Dispose(); }
            }
            var menu = new ContextMenuStrip { Font = Theme.Font(10f * Theme.Zoom) };
            foreach (var one in found) { string path = one.Value; menu.Items.Add(one.Key, null, delegate { Added(Revive.Add(path)); }); }
            if (found.Count == 0) menu.Items.Add("고를 수 있는 프로그램이 없어요").Enabled = false;
            menu.Closed += delegate { BeginInvoke((Action)menu.Dispose); };
            menu.Show(under, new Point(0, 0), ToolStripDropDownDirection.AboveRight);
        }
    }
}
