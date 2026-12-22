// 매크로·캡처 손보기 (v1.42.9용 추가 모듈 · 2026-12-22)
// ① 빈 자리에서 [매크로 편집]으로 만든 매크로에도 이름을 붙이고, 좁은 창에서 매크로 화면 오른쪽 칸이 잘리지 않게 자리를 나눠요.
// ② 녹화가 끝나면 이름을 적고 바로 퀵 휠 조각에 올려요.
// ③ 멈춘 매크로는 어느 동작에서 멈췄는지 보여 주고 거기서부터 이어서 해요.
// ④ 캡처 파일 이름 뒤에 찍은 창 이름을 붙여요. ⑤ 다른 프로그램이 형광펜 단축키를 쓰고 있으면 비어 있는 키로 옮겨요.
// 원본 1.42.9 는 그대로 두고 상태만 지켜봐요. C# 5.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace CheokFix
{
    public static class WorkFix
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
        internal const string TitleKey = "캡처.창이름";
        static Form main; static System.Windows.Forms.Timer timer; static object engine;
        static bool wasRec, wasPlay, wasEdit, wasLong, keyDone; static int born;

        public static bool Install(Assembly cc, Form form)
        {
            main = form;
            try
            {
                engine = R.Get(main, "macro");
                foreach (string n in new[] { "Recording", "Playing", "ActiveMacro", "onRecorded", "lastStepNo", "userStopped", "resFail", "resShow", "doneRounds" }) R.Get(engine, n);
                R.Get(main, "editingMacro"); R.Method(R.T("MainForm"), "CloneMacro", new object[] { null, "" });
                born = Environment.TickCount;
                Hear();
                NameBlank();
                timer = new System.Windows.Forms.Timer { Interval = 150 };
                timer.Tick += delegate { try { Tick(); } catch (Exception e) { timer.Stop(); R.Log("매크로 손보기 " + e); } };
                timer.Start();
                return true;
            }
            catch (Exception e) { R.Log("매크로 손보기를 붙이지 못했어요 " + e); return false; }
        }

        internal static void Tick()
        {
            if (main.IsDisposed) { timer.Stop(); return; }
            Page();
            bool rec = (bool)R.Get(engine, "Recording"), play = (bool)R.Get(engine, "Playing"), edit = (bool)R.Get(main, "editingMacro");
            if (rec && !wasRec) CatchRecording();
            if (!edit && wasEdit) NameBlank();
            if (play) Follow(); else if (wasPlay) Ended();
            bool lng = (bool)R.Get(R.T("LongCapture"), "Busy");
            if (lng) longArea = (Rectangle)R.Get(R.T("LongCapture"), "area"); else if (wasLong) LongDone();
            wasRec = rec; wasPlay = play; wasEdit = edit; wasLong = lng;
            if (!keyDone && unchecked(Environment.TickCount - born) > 8000) { keyDone = true; FreeKey("highlight", "형광펜", new[] { "Ctrl+Alt+Shift+H", "Ctrl+Alt+I", "Ctrl+Alt+Shift+J" }, null); }
        }

        // ───── ① 이름과 화면 ─────
        static string Num(int slot) { return ((string[])R.Get(R.T("Slots"), "Nums"))[slot]; }
        static IList Steps(object m) { return (IList)R.Get(m, "Steps"); }
        internal static int NameBlank()
        {
            object[] items = Draft.MacroItems(); int n = 0;
            for (int i = 0; i < items.Length; i++) if (Steps(items[i]).Count > 0 && R.Str(items[i], "Name").Trim().Length == 0) { R.Set(items[i], "Name", "매크로 " + Num(i)); n++; }
            if (n > 0) Saved();
            return n;
        }
        static void Saved() { R.Call(R.Get(main, "Macros"), "SaveMeta"); R.Call(main, "MacrosChanged"); R.Call(main, "FillMacroList"); }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr h, string app, string ids);
        static Control page;
        static void Page()
        {
            var list = R.Get(main, "macroList") as ListView;
            if (list == null || list.IsDisposed || list.Parent == null || list.Parent == page) return;
            page = list.Parent; Control host = page; Panel right = page.Controls.OfType<Panel>().FirstOrDefault(p => p.Dock == DockStyle.Fill);
            var form = right == null ? null : right.Controls.OfType<TableLayoutPanel>().FirstOrDefault(); var buttons = right == null ? null : right.Controls.OfType<FlowLayoutPanel>().FirstOrDefault();
            if (form == null || buttons == null) return;
            if ((bool)R.Get(R.T("Theme"), "Dark")) { EventHandler dark = delegate { try { SetWindowTheme(right.Handle, "DarkMode_Explorer", null); } catch { } }; if (right.IsHandleCreated) dark(null, null); right.HandleCreated += dark; }   // 밀기 막대도 어둡게
            bool busy = false;
            Action fit = delegate
            {
                if (busy || host.IsDisposed || host.ClientSize.Width < 100) return; busy = true;
                try
                {
                    int w = host.ClientSize.Width - host.Padding.Horizontal; float z = list.Font.Size / 10f;
                    int left = (int)Math.Max(190 * z, Math.Min(350 * z, w - 500 * z)); list.Width = left;
                    int room = list.ClientSize.Width; int[] c = { (int)(46 * z), 0, (int)(44 * z), left >= 270 * z ? (int)(64 * z) : 0, left >= 320 * z ? (int)(58 * z) : 0 };
                    c[1] = Math.Max(60, room - c[0] - c[2] - c[3] - c[4]); for (int i = 0; i < 5; i++) if (list.Columns[i].Width != c[i]) list.Columns[i].Width = c[i];
                    form.ColumnStyles[0].Width = w - left < 520 * z ? 112 * z : 150 * z;
                    right.AutoScroll = true;
                    int tall = form.Height + buttons.Height + (int)(26 * z), wide = (int)(form.ColumnStyles[0].Width + 330 * z) + right.Padding.Left;
                    right.AutoScrollMinSize = new Size(wide <= right.ClientSize.Width ? 0 : wide, tall + (int)((tall + 60 * z <= right.ClientSize.Height ? 60 : 130) * z));
                }
                finally { busy = false; }
            };
            host.SizeChanged += delegate { fit(); }; buttons.SizeChanged += delegate { if (host.IsHandleCreated) host.BeginInvoke(fit); };
            fit();
        }

        // ───── ② 녹화가 끝나면 이름 적고 퀵 휠에 ─────
        static Delegate before; static IList[] had;
        internal static Func<string, bool, string> TestName;   // 시험용: (이름, 휠에 올릴 수 있나) → 새 이름, 뒤에 "\n" 이 붙으면 휠에는 안 올림
        static void CatchRecording()
        {
            var now = R.Get(engine, "onRecorded") as Delegate; if (now == null || now == before) return;
            had = Draft.MacroItems().Select(m => Steps(m)).ToArray(); Type type = engine.GetType().GetField("onRecorded", All).FieldType;
            before = now; before = SettingsFix.Wrap(type, typeof(WorkFix).GetMethod("Recorded", All)); original = now; R.Set(engine, "onRecorded", before);
        }
        static Delegate original;
        static void Recorded(object steps)
        {
            original.DynamicInvoke(steps); before = null;
            object[] items = Draft.MacroItems(); int slot = -1;
            for (int i = 0; i < items.Length && i < had.Length; i++) if (!ReferenceEquals(Steps(items[i]), had[i]) && Steps(items[i]).Count > 0) slot = i;
            if (slot >= 0 && R.Flag("녹화뒤이름묻기", true)) main.BeginInvoke((Action)delegate { try { AskName(slot); } catch (Exception e) { R.Log("녹화 이름 " + e); } });
        }
        internal static void AskName(int slot)
        {
            Draft d = Draft.Load(); string id = "macro:" + slot; bool on = d.Cells.Contains(id); int free = Array.IndexOf(d.Cells, null);
            object m = Draft.MacroItems()[slot]; string name = R.Str(m, "Name").Trim(); bool put = !on && free >= 0;
            if (on && name.Length > 0 && name != "매크로 " + Num(slot)) return;   // 이미 이름도 있고 휠에도 있으면 묻지 않아요
            string answer = TestName != null ? TestName(name, put) : Dialog(name, Steps(m).Count, on ? "이미 퀵 휠에 있어요" : free < 0 ? "퀵 휠 칸이 모두 차 있어요(휠에서 칸을 비우면 올릴 수 있어요)" : "퀵 휠에 바로 올리기 (" + (free / 8 + 1) + "쪽 빈 칸)", put);
            if (answer == null) return;
            bool wheel = put && !answer.EndsWith("\n"); answer = answer.Replace("\r", "").Replace("\n", " ").Trim(); m = Draft.MacroItems()[slot];
            if (answer.Length > 0 && answer != name) { R.Set(m, "Name", answer); Saved(); } else answer = name;
            if (wheel)
            {
                Draft from = Draft.Load(), to = from.Copy(); int at = Array.IndexOf(to.Cells, null);
                if (at >= 0 && !to.Cells.Contains(id)) { to.Cells[at] = id; to.Save(from); if (WheelHost.Window != null) WheelHost.Window.Close(); R.Say("'" + answer + "' 매크로를 퀵 휠 " + (at / 8 + 1) + "쪽에 올렸어요."); return; }
            }
            R.Say("'" + answer + "' 매크로를 저장했어요.");
        }
        static string Dialog(string name, int count, string wheel, bool can)
        {
            Func<string, Color> pal = n => (Color)R.Get(R.T("DashPal"), n); float z = Zoom(); Func<int, int> s = n => (int)Math.Round(n * z);
            using (var f = new Form { Text = "녹화를 마쳤어요", FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, TopMost = true, StartPosition = FormStartPosition.CenterScreen, AutoScaleMode = AutoScaleMode.None, Font = (Font)R.Call(R.T("Theme"), "Font", 10f), BackColor = pal("Card"), ForeColor = pal("Ink"), ClientSize = new Size(s(400), s(186)) })
            {
                var g = new Label { Text = "동작 " + count + "개를 담았어요. 무슨 매크로인지 이름을 적어 주세요.", UseMnemonic = false, ForeColor = pal("Sub"), Bounds = new Rectangle(s(16), s(14), s(368), s(24)) };
                var t = new TextBox { Text = name, MaxLength = 40, BorderStyle = BorderStyle.FixedSingle, BackColor = pal("Card2"), ForeColor = pal("Ink"), Bounds = new Rectangle(s(16), s(44), s(368), s(28)), AccessibleName = "매크로 이름" };
                var c = new CheckBox { Text = wheel, UseMnemonic = false, Checked = can, Enabled = can, ForeColor = pal("Ink"), Bounds = new Rectangle(s(16), s(84), s(368), s(28)) };
                var ok = (Button)R.Call(R.T("Ui"), "MainButton", "저장", new Rectangle(s(284), s(134), s(100), s(36))); var no = (Button)R.Call(R.T("Ui"), "SubButton", "그냥 두기", new Rectangle(s(174), s(134), s(100), s(36)));
                ok.DialogResult = DialogResult.OK; no.DialogResult = DialogResult.Cancel; f.Controls.AddRange(new Control[] { g, t, c, no, ok }); f.AcceptButton = ok; f.CancelButton = no; R.Call(R.T("Soft"), "Skin", f);
                f.Shown += delegate { f.Activate(); t.Focus(); t.SelectAll(); if (TestDialog != null) TestDialog(f); };
                return f.ShowDialog() == DialogResult.OK ? t.Text + (c.Checked ? "" : "\n") : null;
            }
        }
        internal static Action<Form> TestDialog;
        static float Zoom() { try { return Convert.ToSingle(R.Get(R.T("Theme"), "Zoom")); } catch { return 1; } }

        // ───── ③ 멈춘 곳부터 이어서 ─────
        internal sealed class Stop { internal int Slot, Step, Round, Total, Rounds, SecondsLeft; internal string Name, Sign; }
        internal sealed class Run { internal object Macro; internal int Slot, Done; internal int[] Map; internal string Sign, Name; internal int Began, Seconds; }
        internal static Stop Left; static Run run; static object playing; static StopPanel panel;
        internal static StopPanel Panel2 { get { return panel != null && !panel.IsDisposed ? panel : null; } }
        internal static string Sign(object m) { return string.Join("\n", Steps(m).Cast<object>().Select(x => (string)R.Call(x, "Save")).ToArray()); }

        static void Follow()
        {
            object now = R.Get(engine, "ActiveMacro"); if (now == null || ReferenceEquals(now, playing)) return;
            playing = now; ClosePanel();
            if (run != null && ReferenceEquals(run.Macro, now)) return;
            Left = null; run = null; int slot = Array.IndexOf(Draft.MacroItems(), now); if (slot < 0) return;
            run = new Run { Macro = now, Slot = slot, Sign = Sign(now), Name = Label(now, slot), Began = Environment.TickCount, Seconds = (int)R.Get(now, "RepeatSeconds") };
        }
        static string Label(object m, int slot) { string n = R.Str(m, "Name").Trim(); return n.Length > 0 ? n : "매크로 " + Num(slot); }

        internal static void Ended()
        {
            Run r = run; run = null; playing = null;
            if (r == null || !(bool)R.Get(engine, "resShow") || !((bool)R.Get(engine, "userStopped") || (int)R.Get(engine, "resFail") == 1)) return;
            object m = Draft.MacroItems()[r.Slot]; string mode = R.Get(m, "Mode").ToString();
            if (mode == "WhileHeld" || Sign(m) != r.Sign) return;
            int no = (int)R.Get(engine, "lastStepNo"), round = (int)R.Get(engine, "doneRounds"), count = Steps(m).Count; if (no < 1) return;
            int step = no - 1;
            if (r.Map != null)
            {
                round = r.Done + round * r.Map.Count(x => x < 0);
                for (int i = 0; i < no - 1; i++) if (r.Map[i] < 0) round++;
                if (r.Map[no - 1] < 0) { round++; step = 0; } else step = r.Map[no - 1];
            }
            if (step >= count || step == 0 && round == 0) return;
            int total = (int)R.Call(m, "PlaybackCount", false);
            Left = new Stop { Slot = r.Slot, Step = step, Round = round, Total = count, Rounds = total, Name = r.Name, Sign = r.Sign, SecondsLeft = Math.Max(1, r.Seconds - unchecked(Environment.TickCount - r.Began) / 1000) };
            ClosePanel(); panel = new StopPanel(); panel.Show();
        }
        static void ClosePanel() { if (Panel2 != null) panel.Close(); panel = null; }

        // 누른 채인 키·마우스가 있으면 그 누름부터 다시 해요(글자가 빠지거나 뗌만 나가지 않게)
        internal static int Safe(IList steps, int at)
        {
            while (at > 0)
            {
                var down = new Dictionary<string, int>();
                for (int i = 0; i < at; i++)
                {
                    object s = steps[i]; string act = R.Str(s, "Act"), key = null; bool up = false;
                    if ((bool)R.Get(s, "IsKey")) { key = "k" + R.Get(s, "Vk"); up = (bool)R.Get(s, "Up"); }
                    else if (act.Length > 2 && act.Substring(1) == "down") key = act.Substring(0, 1);
                    else if (act.Length == 3 && act.Substring(1) == "up") { key = act.Substring(0, 1); up = true; }
                    if (key == null || (bool)R.Get(s, "Off")) continue;
                    if (up) down.Remove(key); else if (!down.ContainsKey(key)) down[key] = i;
                }
                if (down.Count == 0) return at;
                at = down.Values.Min();
            }
            return 0;
        }

        // 남은 동작만 담은 매크로. 되풀이는 한 번에 이어 붙여서, 도중에 Esc 를 눌러도 한 번에 멈춰요.
        internal static object Rest(object m, Stop s, int from, out int[] map)
        {
            object c = R.Call(R.T("MainForm"), "CloneMacro", m, s.Name); IList src = Steps(c); var all = src.Cast<object>().ToList(); src.Clear(); var at = new List<int>();
            Type mode = R.Get(c, "Mode").GetType(); int gap = (int)R.Get(m, "Gap");
            Action<int, int> add = delegate(int a, int b) { for (int i = a; i < b; i++) { src.Add(R.Call(all[i], "Copy")); at.Add(i); } };
            Action rest = delegate { object w = Activator.CreateInstance(all[0].GetType(), true); R.Set(w, "Act", "wait"); R.Set(w, "Wait", gap); src.Add(w); at.Add(-1); };
            add(from, all.Count);
            if (s.Rounds > 0)
            {
                int left = Math.Max(0, s.Rounds - s.Round - 1); if ((long)left * all.Count > 50000) left = 50000 / all.Count;
                for (int i = 0; i < left; i++) { rest(); add(0, all.Count); }
                R.Set(c, "Mode", Enum.Parse(mode, "Once")); R.Set(c, "Repeat", 1);
            }
            else if (from > 0)   // 멈출 때까지·시간 동안·시각까지: 한 바퀴를 돌려 놓으면 순서가 그대로예요
            {
                rest(); add(0, from); R.Set(c, "Gap", 0);
                if (R.Get(c, "Mode").ToString() == "Duration") R.Set(c, "RepeatSeconds", s.SecondsLeft);
            }
            if (from > 0 && src.Count > 0) R.Set(src[0], "Wait", Math.Min(500, (int)R.Get(src[0], "Wait")));
            map = at.ToArray(); return c;
        }
        internal static Action<object> TestPlay;
        internal static void Continue(int step)
        {
            Stop s = Left; if (s == null) return; ClosePanel();
            if ((bool)R.Get(engine, "Playing") || (bool)R.Get(engine, "Recording") || (bool)R.Get(main, "editingMacro")) { R.Say("다른 매크로 작업이 끝난 뒤 다시 눌러 주세요."); return; }
            object m = Draft.MacroItems()[s.Slot]; if (Sign(m) != s.Sign) { Left = null; R.Say("그 사이 매크로가 바뀌어서 이어서 할 수 없어요. 처음부터 실행해 주세요."); return; }
            int from = Safe(Steps(m), Math.Max(0, Math.Min(step, s.Total - 1))); int[] map; object rest = Rest(m, s, from, out map);
            run = new Run { Macro = rest, Slot = s.Slot, Done = s.Round, Map = map, Sign = s.Sign, Name = s.Name, Began = Environment.TickCount, Seconds = s.SecondsLeft }; Left = null; playing = null;
            if (TestPlay != null) { TestPlay(rest); return; }
            R.Call(engine, "Play", rest, s.Name, main, null, null, IntPtr.Zero, null);
            if (!(bool)R.Get(engine, "Playing")) { run = null; Left = s; }   // 앱 창이 없는 등 시작하지 못했으면 그대로 남겨 둬요
        }
        internal static void Again() { Stop s = Left; if (s == null) return; ClosePanel(); Left = null; if (TestPlay != null) TestPlay(null); else R.Call(main, "PlayMacro", s.Slot, null); }
        internal static string StepText(Stop s, int step) { return (string)R.Call(Steps(Draft.MacroItems()[s.Slot])[step], "Describe"); }

        // 초점을 뺏지 않는 작은 알림판
        internal sealed class StopPanel : Form
        {
            internal int At; readonly float k; readonly System.Windows.Forms.Timer life = new System.Windows.Forms.Timer { Interval = 500 }; int hover = -1, quiet; readonly Stop s = WorkFix.Left;
            readonly RectangleF[] spots = { new RectangleF(16, 84, 34, 36), new RectangleF(56, 84, 176, 36), new RectangleF(238, 84, 34, 36), new RectangleF(284, 84, 100, 36), new RectangleF(362, 8, 26, 26) };
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams { get { CreateParams cp = base.CreateParams; cp.ExStyle |= 0x08000088; return cp; } }
            protected override void WndProc(ref Message m) { if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; } base.WndProc(ref m); }
            internal StopPanel()
            {
                Art.Theme(); At = Safe(Steps(Draft.MacroItems()[s.Slot]), s.Step); Text = "멈춘 매크로"; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None; DoubleBuffered = true; BackColor = Art.Card;
                using (Graphics g = CreateGraphics()) k = g.DpiX / 96f;
                Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea; ClientSize = new Size((int)(400 * k), (int)(134 * k)); Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + (int)(90 * k));
                using (var p = Art.Round(new RectangleF(0, 0, Width, Height), 14 * k)) Region = new Region(p);
                life.Tick += delegate { if (Bounds.Contains(Cursor.Position)) quiet = 0; else if (++quiet > 40) Close(); }; life.Start();
            }
            protected override void Dispose(bool d) { if (d) life.Dispose(); base.Dispose(d); }
            int Spot(Point p) { return Array.FindIndex(spots, r => r.Contains(p.X / k, p.Y / k)); }
            protected override void OnMouseMove(MouseEventArgs e) { int h = Spot(e.Location); if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
            protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }
            protected override void OnMouseUp(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Press(Spot(e.Location)); }
            internal void Press(int i)
            {
                try { if (i == 0) { At = Math.Max(0, At - 1); Invalidate(); } else if (i == 2) { At = Math.Min(s.Total - 1, At + 1); Invalidate(); } else if (i == 1) Continue(At); else if (i == 3) Again(); else if (i == 4) Close(); }
                catch (Exception e) { R.Log("이어서 하기 " + e); R.Say("이어서 하지 못했어요. 처음부터 실행해 주세요."); }
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit; g.ScaleTransform(k, k);
                Art.Edge(g, Art.Line, 1.5f, new RectangleF(.75f, .75f, 398.5f, 132.5f), 13);
                Art.Text(g, "'" + s.Name + "' " + (s.Step + 1) + "번째 동작에서 멈췄어요", 14, true, Art.Ink, new RectangleF(18, 10, 336, 24), 0);
                string round = s.Rounds > 1 ? " · " + s.Rounds + "번 중 " + (s.Round + 1) + "번째" : s.Rounds == 0 ? " · " + (s.Round + 1) + "바퀴째" : "";
                Art.Text(g, "모두 " + s.Total + "개" + round, 11.5f, false, Art.Sub, new RectangleF(18, 34, 364, 18), 0);
                Art.Text(g, (At + 1) + ". " + StepText(s, At).Replace("\r", "").Replace("\n", " "), 12.5f, false, Art.Ink, new RectangleF(18, 55, 364, 20), 0);
                string[] t = { null, (At + 1) + "번째부터 이어서", null, "처음부터" };
                for (int i = 0; i < 4; i++) { Color c = i == 1 ? Art.Skin : Art.Field; Art.Fill(g, i == hover ? Art.Mix(c, Art.Ink, .12) : c, spots[i], 9); if (t[i] != null) Art.Text(g, t[i], 12.5f, true, i == 1 ? Color.White : Art.Ink, spots[i], 1); }
                bool first = At == 0, last = At == s.Total - 1; Art.Icon(g, "left", 25, 94, 16, first ? Art.Line : Art.Ink, 2); Art.Icon(g, "right", 247, 94, 16, last ? Art.Line : Art.Ink, 2);
                Art.Icon(g, "x", 367, 13, 16, hover == 4 ? Art.Ink : Art.Sub, 2);
            }
        }

        // ───── ④ 캡처 파일 이름에 창 이름 ─────
        static Rectangle longArea; static readonly Regex plain = new Regex(@"^(캡처_\d{8}_\d{6}(?:_\d+)?)(\.(?:png|jpg))$", RegexOptions.IgnoreCase);
        static void Hear()
        {
            EventInfo e = R.T("CaptureLog").GetEvent("Added", All); if (e == null) return;
            e.GetAddMethod(true).Invoke(null, new object[] { SettingsFix.Wrap(e.EventHandlerType, typeof(WorkFix).GetMethod("Captured", All)) });
        }
        internal static void Captured(object entry)
        {
            string file = R.Str(entry, "File"); if (file.Length == 0 || !R.Flag(TitleKey, true)) return;
            string title = TitleAt(Middle((Size)R.Get(entry, "Size")));
            main.BeginInvoke((Action)delegate { Rename(file, title); });   // 척척이 알림까지 다 띄운 뒤에
        }
        static Point Middle(Size size)
        {
            foreach (Form f in Application.OpenForms.Cast<Form>().Where(x => x.GetType().Name == "CaptureForm").ToArray())
            {
                var r = (Rectangle)R.Get(f, "selRect"); var vs = (Rectangle)R.Get(f, "vs");
                if (Math.Abs(r.Width - size.Width) < 3 && Math.Abs(r.Height - size.Height) < 3) return new Point(vs.X + r.X + r.Width / 2, vs.Y + r.Y + r.Height / 2);
            }
            return Cursor.Position;
        }
        static void LongDone()
        {
            if (!R.Flag(TitleKey, true)) return; string dir = (string)R.Call(R.T("CaptureForm"), "CaptureDir"); if (!Directory.Exists(dir)) return;
            string title = TitleAt(new Point(longArea.X + longArea.Width / 2, longArea.Y + longArea.Height / 2));
            foreach (string f in Directory.GetFiles(dir, "캡처_*").Where(x => plain.IsMatch(Path.GetFileName(x)) && (DateTime.Now - File.GetCreationTime(x)).TotalSeconds < 6)) Rename(f, title);
        }
        internal static string Clean(string s)
        {
            char[] no = Path.GetInvalidFileNameChars(); var b = new StringBuilder();
            foreach (char c in s ?? "") b.Append(char.IsControl(c) || no.Contains(c) ? ' ' : c);
            string t = Regex.Replace(b.ToString(), @"\s+", " ").Trim(); if (t.Length > 40) { t = t.Substring(0, 40); if (char.IsHighSurrogate(t[39])) t = t.Substring(0, 39); }
            return t.Trim(' ', '.');
        }
        internal static string Rename(string file, string title)
        {
            try
            {
                Match m = plain.Match(Path.GetFileName(file)); title = Clean(title); if (!m.Success || title.Length == 0 || !File.Exists(file)) return file;
                string dir = Path.GetDirectoryName(file), to = Path.Combine(dir, m.Groups[1].Value + "_" + title + m.Groups[2].Value); if (to.Length > 250) return file;
                for (int i = 2; File.Exists(to); i++) to = Path.Combine(dir, m.Groups[1].Value + "_" + title + " (" + i + ")" + m.Groups[2].Value);
                File.Move(file, to);
                foreach (object x in (IEnumerable)R.Get(R.T("CaptureLog"), "Items")) if (R.Str(x, "File") == file) R.Set(x, "File", to);
                var toast = R.Get(R.T("Toast"), "Current") as Form; if (toast != null && R.Get(toast, "savedFile") as string == file) { R.Set(toast, "savedFile", to); toast.Invalidate(); }
                var card = R.Get(R.T("CaptureCardFx"), "Current") as Form;
                if (card != null && R.Get(card, "savedFile") as string == file) { R.Set(card, "savedFile", to); var l = (Label)R.Get(card, "statusLabel"); l.Text = l.Text.Replace(Path.GetFileName(file), Path.GetFileName(to)); }
                foreach (Form f in Application.OpenForms.Cast<Form>().Where(x => x.GetType().Name == "CaptureHistoryForm")) foreach (ListViewItem i in ((ListView)R.Get(f, "List")).Items) if (i.SubItems.Count > 3 && i.SubItems[3].Text == file) i.SubItems[3].Text = to;
                return to;
            }
            catch (Exception e) { R.Log("캡처 이름 " + e.Message); return file; }
        }

        delegate bool EnumProc(IntPtr h, IntPtr l);
        struct Box { public int L, T, R, B; }
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out Box r);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int size);
        internal static Func<Point, string> TestTitle;
        internal static string TitleAt(Point p)
        {
            if (TestTitle != null) return TestTitle(p);
            string hit = ""; int me = Process.GetCurrentProcess().Id;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                Box r; int pid, cloak, ex = GetWindowLong(h, -20); if (!IsWindowVisible(h) || IsIconic(h) || !GetWindowRect(h, out r) || p.X < r.L || p.X >= r.R || p.Y < r.T || p.Y >= r.B) return true;
                GetWindowThreadProcessId(h, out pid); if (pid == me || (ex & 0x20) != 0 || DwmGetWindowAttribute(h, 14, out cloak, 4) == 0 && cloak != 0) return true;   // 내 창 · 클릭이 지나가는 창 · 숨은 창은 빼요
                var c = new StringBuilder(64); GetClassName(h, c, 64); string cls = c.ToString();
                if (cls == "Progman" || cls == "WorkerW") { hit = "바탕화면"; return false; }
                if (cls.StartsWith("Shell_")) { hit = "작업 표시줄"; return false; }
                var t = new StringBuilder(300); GetWindowText(h, t, 300); if (t.Length == 0) return true;
                hit = t.ToString(); return false;
            }, IntPtr.Zero);
            return hit;
        }

        // ───── ⑤ 다른 프로그램이 먼저 잡은 단축키 ─────
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        static bool Free(string key)
        {
            var a = new object[] { key, false, 0u, Keys.None }; MethodInfo parse = R.T("Hotkeys").GetMethod("Parse", All); if (!(bool)parse.Invoke(null, a)) return false;
            bool ok = RegisterHotKey(main.Handle, 0x7F31, (uint)a[2], (uint)(Keys)a[3]); if (ok) UnregisterHotKey(main.Handle, 0x7F31); return ok;
        }
        internal static string FreeKey(string id, string name, string[] spare, Func<string, bool> free)
        {
            try
            {
                if (free == null) free = Free;
                object d = R.Call(R.T("Hotkeys"), "ById", id); string now = R.Str(d, "Current"), first = R.Str(d, "Default");
                if (!((ICollection<string>)R.Get(main, "hotkeyFailed")).Contains(id) || now != first) return null;   // 직접 정한 키는 건드리지 않아요
                if (free(now)) { R.Call(main, "RegisterAll"); return now; }                                          // 잠깐 겹쳤던 것
                string to = spare.FirstOrDefault(x => ((ICollection)R.Call(R.T("KeyCheck"), "Inside", d, x)).Count == 0 && free(x)); if (to == null) return null;
                R.Call(R.T("SettingsDraft"), "Outside", (Action)delegate { R.Call(R.T("Store"), "Set", "단축키." + id, to); });
                R.Call(main, "RegisterAll"); R.Log(name + " 단축키: " + now + " 를 다른 프로그램이 쓰고 있어 " + to + " 로 옮겼어요");
                R.Say(name + " 단축키를 " + to + "로 옮겼어요.\n" + now + "는 다른 프로그램이 먼저 쓰고 있어요."); return to;
            }
            catch (Exception e) { R.Log("단축키 옮기기 " + e.Message); return null; }
        }
    }
}
