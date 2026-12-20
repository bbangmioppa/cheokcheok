// 몇 분 뒤 시작 · 몇 분 뒤 자동 종료 · 쉬었다가 다시 실행 + 남은 시간 안내 창
// 회사PC v1.9.0 의 CheokPlus.dll 에 있던 기능을 v1.10.0 에서 척척 안으로 옮겼어요. 설정 파일(척척플러스.txt)과 항목 이름은 그대로예요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    // 안내 창·예약 창 설정(척척 settings.txt 와 따로): data\척척플러스.txt
    internal static class PlanConf
    {
        const string FileName = "척척플러스.txt";
        internal static string Get(string key, string def)
        {
            foreach (string line in Store.ReadLines(FileName))
                if (line.StartsWith(key + "=", StringComparison.Ordinal)) return line.Substring(key.Length + 1);
            return def;
        }
        internal static int Int(string key, int def) { int v; return int.TryParse(Get(key, ""), out v) ? v : def; }
        internal static void Set(string key, object value)
        {
            var lines = Store.ReadLines(FileName).Where(l => !l.StartsWith("#") && !l.StartsWith(key + "=", StringComparison.Ordinal)).ToList();
            lines.Insert(0, "# 척척 플러스 설정 (몇 분 뒤 실행 · 예전 매크로 불러오기)");
            lines.Add(key + "=" + value);
            Store.WriteLines(FileName, lines);
        }

        internal static string Span(int sec)
        {
            if (sec < 0) sec = 0;
            int h = sec / 3600, m = sec % 3600 / 60, s = sec % 60;
            if (h > 0) return h + "시간" + (m > 0 ? " " + m + "분" : "");
            if (m > 0) return m + "분" + (s > 0 ? " " + s + "초" : "");
            return s + "초";
        }
        // '정한 시각'(0시부터 몇 분)이 after 뒤로 처음 오는 때 · 지난 시각이면 다음 날
        internal static DateTime NextClock(int minuteOfDay, DateTime after)
        {
            DateTime t = after.Date.AddMinutes(minuteOfDay);
            return t > after ? t : t.AddDays(1);
        }
        internal static string When(DateTime t) { return (t.Date > DateTime.Today ? "내일 " : "오늘 ") + t.ToString("HH:mm"); }

        internal static string Minutes(int min) { return min >= 60 ? min / 60 + "시간" + (min % 60 > 0 ? " " + min % 60 + "분" : "") : min + "분"; }
    }

    internal sealed class PlanView { public string Title, Big, Small; public Color Tone; public string[] Buttons; }

    public partial class MainForm
    {
        internal const string PlanMenuText = "몇 분 뒤 실행 · 자동 종료…";
        PlanRunner planRunner;
        internal PlanRunner Plan { get { return planRunner ?? (planRunner = new PlanRunner(this)); } }

        // 반복 사이를 오래 쉬기 시작할 때 엔진이 화면 스레드에서 불러요
        void OnMacroResting() { if (!quitting) Plan.Wake(); }

        internal sealed class PlanRunner : IDisposable
        {
            internal enum St { Idle, Waiting, Running, Resting, Done }
            internal St State = St.Idle;
            internal int Unit = 60;   // 시험에서는 1 = '분'을 '초'로
            internal DateTime StartAt, NextAt;
            internal DateTime? StopAt;
            internal int Runs;
            internal PlanNotice Box;
            readonly MainForm main;
            readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 250 };
            int slot = -1, stopMin, restMin, stopClock = -1;   // stopClock >= 0 이면 '몇 분' 대신 정한 시각에 멈춰요
            string name = "", doneMsg = "";
            DateTime doneAt;
            bool ourStop, onlyWatch, busyNote, passive;

            internal PlanRunner(MainForm owner)
            {
                main = owner;
                timer.Tick += delegate { try { Tick(); } catch (Exception ex) { Store.Log("예약 실행 " + ex.Message); } };
            }

            public void Dispose()
            {
                timer.Dispose();
                if (Box != null) { Box.Dispose(); Box = null; }
            }

            internal bool Active { get { return State == St.Waiting || State == St.Running || State == St.Resting; } }
            internal void Wake() { timer.Start(); Tick(); }

            static int Left(DateTime t) { return (int)Math.Ceiling((t - DateTime.Now).TotalSeconds); }
            int RestSeconds { get { return (int)Math.Ceiling(main.macro.RestRemainMs / 1000.0); } }
            string NameOf(Macro m, int at) { return m.Name.Trim().Length > 0 ? m.Name.Trim() : "매크로 " + Slots.Nums[at]; }

            internal string Describe()
            {
                switch (State)
                {
                    case St.Waiting: return "'" + name + "' " + PlanConf.Span(Left(StartAt)) + " 뒤 시작";
                    case St.Running: return "'" + name + "' 실행 중" + (StopAt.HasValue ? " · " + PlanConf.Span(Left(StopAt.Value)) + " 뒤 자동 종료" : "");
                    case St.Resting: return "'" + name + "' " + PlanConf.Span(Left(NextAt)) + " 뒤 다시 실행";
                }
                return "";
            }

            internal bool Limited { get { return stopMin > 0 || stopClock >= 0; } }
            // "…(30분)이 다 되어" / "…(18:00)이 되어"
            string Reached { get { return stopClock >= 0 ? "정한 시각(" + StopAt.Value.ToString("HH:mm") + ")이 되어" : "정한 시간(" + PlanConf.Minutes(stopMin) + ")이 다 되어"; } }

            internal void Schedule(int at, int delayMin, int stopAfter, int rest, int startClock = -1, int stopAtClock = -1)
            {
                slot = at; name = NameOf(main.Macros.Items[at], at);
                stopClock = stopAtClock; stopMin = stopClock >= 0 ? 0 : stopAfter; restMin = rest; Runs = 0; ourStop = onlyWatch = busyNote = false;
                StartAt = startClock >= 0 ? PlanConf.NextClock(startClock, DateTime.Now) : DateTime.Now.AddSeconds(delayMin * Unit);
                StopAt = stopClock >= 0 ? PlanConf.NextClock(stopClock, StartAt) : (DateTime?)null;
                State = St.Waiting;
                timer.Start();
                if (startClock < 0 && delayMin == 0) Tick();
                Show();
            }

            // 이미 돌고 있는 매크로에 자동 종료만 걸기
            internal void WatchRunning(int stopAfter, int stopAtClock = -1)
            {
                Macro active = main.macro.ActiveMacro;
                name = active != null && active.Name.Trim().Length > 0 ? active.Name.Trim() : "실행 중인 매크로";
                stopClock = stopAtClock;
                slot = -1; stopMin = stopClock >= 0 ? 0 : stopAfter; restMin = 0; Runs = 1; ourStop = false; onlyWatch = true;
                StopAt = stopClock >= 0 ? PlanConf.NextClock(stopClock, DateTime.Now) : DateTime.Now.AddSeconds(stopAfter * Unit);
                State = St.Running;
                timer.Start();
                Show();
            }

            internal void Cancel(string why)
            {
                if (State == St.Running && !onlyWatch) { ourStop = true; main.macro.Stop(); }
                Finish(why);
            }

            void Finish(string msg)
            {
                State = St.Done; doneMsg = msg; doneAt = DateTime.Now;
                timer.Start();
                Show();
            }

            internal void Tick()
            {
                DateTime now = DateTime.Now;
                if (main.macro.RestRemainMs > 0) main.macro.ShowRest("⏳ 약 " + PlanConf.Span(RestSeconds) + " 뒤 다시 실행돼요 (반복 사이 쉬기)");
                if (State == St.Idle) { TickRest(); return; }
                passive = false;
                switch (State)
                {
                    case St.Waiting:
                        if (StopAt.HasValue && now >= StopAt.Value) { Finish("끝낼 시각이 지나서 시작하지 않았어요."); break; }
                        if (now >= StartAt) TryStart();
                        break;
                    case St.Resting:
                        if (StopAt.HasValue && now >= StopAt.Value) { Finish(Reached + " 끝냈어요."); break; }
                        if (now >= NextAt) TryStart();
                        break;
                    case St.Running:
                        if (!main.macro.Playing)
                        {
                            if (onlyWatch) { Finish(main.macro.StopAsked ? "멈췄어요." : "매크로가 끝났어요."); break; }
                            if (ourStop) { Finish(Reached + " 멈췄어요."); break; }
                            if (main.macro.StopAsked) { Finish("멈춤 키로 멈춰서 다시 실행하지 않아요."); break; }
                            if (restMin > 0 && (!StopAt.HasValue || now.AddSeconds(restMin * Unit) < StopAt.Value))
                            {
                                NextAt = now.AddSeconds(restMin * Unit); State = St.Resting;
                            }
                            else if (restMin > 0) Finish("다음 실행 전에 " + Reached + " 끝냈어요. (" + Runs + "번 실행)");
                            else Finish("매크로가 끝났어요.");
                            break;
                        }
                        if (StopAt.HasValue && now >= StopAt.Value && !ourStop) { ourStop = true; main.macro.Stop(); }
                        break;
                    case St.Done:
                        if ((now - doneAt).TotalSeconds > 8) { State = St.Idle; HideBox(); timer.Stop(); }
                        break;
                }
                if (State != St.Idle && Box != null && Box.Visible) Box.Fill(View());
            }

            // 예약이 없어도 '반복 사이 쉬기'가 20초 이상이면 남은 시간 창을 보여요
            void TickRest()
            {
                int left = main.macro.RestRemainMs > 300 ? RestSeconds : 0;
                if ((left >= 20 || (passive && left > 0)) && PlanConf.Get("쉬는시간창", "1") == "1")
                {
                    if (!passive) { passive = true; Show(); }
                    else if (Box != null && Box.Visible) Box.Fill(View());
                }
                else if (passive) { passive = false; HideBox(); }
                if (main.macro.RestRemainMs <= 0 && !passive) timer.Stop();
            }

            void HideBox() { if (Box != null && !Box.IsDisposed) Box.Hide(); }

            void TryStart()
            {
                if (main.macro.Recording || main.macro.Playing || main.editingMacro || main.macroStarting) { busyNote = true; return; }
                busyNote = false;
                Macro m = main.Macros.Items[slot];
                if (m.Steps.Count == 0) { Finish("매크로 " + Slots.Nums[slot] + " 자리가 비어 있어서 시작하지 않았어요."); return; }
                name = NameOf(m, slot);
                // 무한 반복 첫 안내 창이 예약 실행을 막지 않게 '봤음'으로 해 둬요(척척이 한 번만 띄우는 안내예요)
                Store.SetBool("무한반복안내본", true);
                main.PlayMacro(slot);
                if (main.macro.Playing)
                {
                    Runs++; State = St.Running; ourStop = false;
                    if (stopMin > 0 && !StopAt.HasValue) StopAt = DateTime.Now.AddSeconds(stopMin * Unit);
                }
                else Finish("시작하지 못했어요. 설정에서 매크로 기능이 켜져 있는지 봐 주세요.");
            }

            internal PlanView View()
            {
                int rest = main.macro.RestRemainMs > 0 ? RestSeconds : 0;
                if (State == St.Idle && passive)
                {
                    Macro active = main.macro.ActiveMacro;
                    return new PlanView
                    {
                        Title = active != null && active.Name.Trim().Length > 0 ? active.Name.Trim() : "매크로",
                        Big = rest > 0 ? "약 " + PlanConf.Span(rest) + " 뒤 다시 실행돼요" : "곧 다시 실행돼요",
                        Small = "반복 사이 쉬는 중 · 멈추기: Esc 또는 [멈추기]",
                        Tone = Family.Warn,
                        Buttons = new[] { "멈추기", "창 숨기기" }
                    };
                }
                var v = new PlanView { Title = name };
                string stopLine = stopClock >= 0 && StopAt.HasValue ? PlanConf.When(StopAt.Value) + "에 저절로 멈춰요" : StopAt.HasValue ? PlanConf.Span(Left(StopAt.Value)) + " 뒤 저절로 멈춰요" : (stopMin > 0 ? "시작하고 " + PlanConf.Minutes(stopMin) + " 지나면 저절로 멈춰요" : "");
                switch (State)
                {
                    case St.Waiting:
                        v.Big = busyNote ? "다른 매크로가 끝나면 바로 시작해요" : PlanConf.Span(Left(StartAt)) + " 뒤 시작해요";
                        v.Small = Join((StartAt.Date > DateTime.Today ? "내일 " : "") + StartAt.ToString("HH:mm:ss") + "에 시작", stopLine, restMin > 0 ? "끝나면 " + PlanConf.Minutes(restMin) + " 쉬고 다시" : "");
                        v.Tone = Theme.AccentText; v.Buttons = new[] { "지금 시작", "취소" };
                        break;
                    case St.Running:
                        if (rest > 0 && StopAt.HasValue && Left(StopAt.Value) <= rest) v.Big = PlanConf.Span(Left(StopAt.Value)) + " 뒤 저절로 멈춰요";
                        else v.Big = rest > 0 ? "약 " + PlanConf.Span(rest) + " 뒤 다시 실행돼요" : (Runs > 1 ? Runs + "번째 " : "") + "실행 중이에요";
                        v.Small = Join(stopLine, restMin > 0 ? "끝나면 " + PlanConf.Minutes(restMin) + " 뒤 다시 실행돼요" : "", "멈추기: Esc 또는 [멈추기]");
                        v.Tone = Family.Ok; v.Buttons = new[] { "멈추기" };
                        break;
                    case St.Resting:
                        v.Big = busyNote ? "다른 매크로가 끝나면 다시 실행해요" : PlanConf.Span(Left(NextAt)) + " 뒤 다시 실행돼요";
                        v.Small = Join(Runs + "번 실행했어요", stopLine);
                        v.Tone = Family.Warn; v.Buttons = new[] { "지금 다시", "그만" };
                        break;
                    default:
                        v.Big = doneMsg; v.Small = Runs > 0 ? Runs + "번 실행했어요" : ""; v.Tone = Theme.Sub; v.Buttons = new[] { "닫기" };
                        break;
                }
                return v;
            }
            static string Join(params string[] parts) { return string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)).ToArray()); }

            internal void Show()
            {
                if (Box == null || Box.IsDisposed) { Box = new PlanNotice(); Box.Pressed += Press; }
                Box.Fill(View());
                if (!Box.Visible && !Quiet) Box.ShowNear();
            }

            internal void Press(string b)
            {
                if (State == St.Idle && passive)
                {
                    if (b == "멈추기") main.macro.Stop();
                    else if (b == "창 숨기기") { PlanConf.Set("쉬는시간창", "0"); Toast.Show("반복 사이 쉬는 시간 창을 끄고, 매크로 막대에만 남은 시간을 보여요."); }
                    passive = false; HideBox();
                    return;
                }
                switch (b)
                {
                    case "지금 시작": case "지금 다시": if (State == St.Waiting || State == St.Resting) { StartAt = NextAt = DateTime.Now; TryStart(); } break;
                    case "취소": Finish("예약을 취소했어요."); break;
                    case "그만": Finish("다시 실행하지 않기로 했어요."); break;
                    case "멈추기": ourStop = false; main.macro.Stop(); if (onlyWatch) Finish("멈췄어요."); break;
                    case "닫기": State = St.Idle; HideBox(); timer.Stop(); break;
                }
                if (State != St.Idle && Box != null && Box.Visible) Box.Fill(View());
            }
        }

        // ───── 예약 창 ─────
        internal void OpenPlanForm(int preferSlot)
        {
            if (!FeatureSwitch.On("macro")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (TryFocusWorkTool()) return;
            if (Plan.Active)
            {
                var r = SkinBox.Show((Form)settingsWindow ?? this, "지금 예약이 있어요: " + Plan.Describe() + "\n\n지우고 새로 정할까요?\n(아니요를 누르면 남은 시간 창만 다시 보여 줘요)", "척척 도우미", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (r == DialogResult.No) { Plan.Show(); return; }
                if (r != DialogResult.Yes) return;
                Plan.Cancel("새로 정하려고 지금 예약을 지웠어요.");
            }
            if (!Macros.Items.Any(x => x.Steps.Count > 0) && !macro.Playing) { Toast.Show("저장한 매크로가 없어요. 먼저 매크로를 녹화하거나 '예전 매크로 불러오기'로 가져와 주세요."); return; }
            ShowWorkTool(BuildPlanForm(preferSlot));
        }

        internal PlanForm BuildPlanForm(int preferSlot)
        {
            return new PlanForm(Macros, macro.Playing, preferSlot, delegate { return macro.Playing; },
                delegate(int at, int delay, int stop, int rest, int startClock, int stopClock) { Plan.Schedule(at, delay, stop, rest, startClock, stopClock); },
                delegate(int stop, int stopClock) { Plan.WatchRunning(stop, stopClock); });
        }
    }

    internal sealed class PlanForm : WorkToolForm
    {
        internal readonly CheckBox Watch, StopOn, RestOn;
        internal readonly ComboBox Pick;
        internal readonly ComboBox StartWay, StopWay;            // 0 = 몇 분 뒤 · 1 = 정한 시각
        internal readonly DateTimePicker StartTime, StopTime;
        internal readonly NumericUpDown Delay, StopMin, RestMin;
        internal readonly Button Ok;

        internal PlanForm(MacroBook book, bool playing, int preferSlot, Func<bool> stillPlaying, Action<int, int, int, int, int, int> schedule, Action<int, int> watchOnly)
            : base("몇 분 뒤 · 정한 시각 실행", 370, "매크로를 몇 분 뒤 또는 정한 시각에 시작하고, 몇 분이 지나거나 정한 시각이 되면 저절로 멈춰요. 기다리는 동안과 실행 중에는 오른쪽 아래 작은 창에 남은 시간이 보여요. Esc(멈춤 키)로 멈추면 다시 실행하지 않고, 척척을 끄면 예약도 사라져요.", "예약 설정")
        {
            var slots = Enumerable.Range(0, book.Items.Length).Where(i => book.Items[i].Steps.Count > 0).ToList();
            var names = slots.Select(i => (object)(Slots.Nums[i] + ". " + (book.Items[i].Name.Trim().Length > 0 ? book.Items[i].Name : "매크로 " + Slots.Nums[i]) +
                "  (" + book.Items[i].Steps.Count + "줄 · " + book.Items[i].RepeatLabel + ")")).ToArray();
            int sel = slots.IndexOf(preferSlot); if (sel < 0) sel = slots.IndexOf(PlanConf.Int("마지막매크로", -1));
            Pick = Choice(names, names.Length == 0 ? -1 : Math.Max(0, sel));
            StartWay = Way(PlanConf.Get("시작방식", "분"));
            StartTime = Time(PlanConf.Get("시작시각", ""), DateTime.Now.AddHours(1));
            StopWay = Way(PlanConf.Get("종료방식", "분"));
            StopTime = Time(PlanConf.Get("종료시각", ""), DateTime.Now.AddHours(2));
            Delay = Num(0, PlanConf.Int("시작분", 5));
            StopOn = new CheckBox { Text = "켜기", AutoSize = true, Checked = PlanConf.Get("자동종료켬", "1") == "1" };
            StopMin = Num(1, PlanConf.Int("자동종료분", 30));
            RestOn = new CheckBox { Text = "켜기", AutoSize = true, Checked = PlanConf.Get("다시실행켬", "0") == "1" };
            RestMin = Num(1, PlanConf.Int("다시실행분", 10));
            Watch = new CheckBox { Text = "지금 실행 중인 매크로에 '자동 종료'만 걸기", AutoSize = true, Checked = playing };

            if (playing) AddField("실행 중", Watch, 33);
            AddField("매크로", Pick);
            var startNote = Note(); var stopNote = Note();
            AddField("시작", Line(null, StartWay, Delay, StartTime, startNote));
            AddField("자동 종료", Line(StopOn, StopWay, StopMin, StopTime, stopNote));
            AddField("다시 실행", Line(RestOn, RestMin, new Label { Text = "분 쉬고 다시 실행해요 (끝날 때마다)", AutoSize = true, Margin = new Padding(6, 7, 0, 0) }));
            const string hint = "'다시 실행'은 자동 종료 때까지 되풀이해요. 자동 종료를 끄면 멈출 때까지 되풀이해요.";

            Action sync = delegate
            {
                bool w = playing && Watch.Checked;
                Pick.Enabled = StartWay.Enabled = Delay.Enabled = StartTime.Enabled = RestOn.Enabled = !w;
                RestMin.Enabled = !w && RestOn.Checked;
                if (w) StopOn.Checked = true;
                StopOn.Enabled = !w;
                StopWay.Enabled = StopMin.Enabled = StopTime.Enabled = StopOn.Checked;
                bool startAt = StartWay.SelectedIndex == 1, stopAt = StopWay.SelectedIndex == 1;
                Delay.Visible = !startAt; StartTime.Visible = startAt;
                StopMin.Visible = !stopAt; StopTime.Visible = stopAt;
                startNote.Text = startAt ? "에 시작해요" : "분 뒤에 (0 = 바로)";
                stopNote.Text = stopAt ? "에 멈춰요" : "분 지나면 멈춰요";
                // 정한 시각은 '오늘/내일'이 헷갈리지 않게 아래 줄에 미리 보여요
                var parts = new List<string>();
                DateTime from = DateTime.Now;
                if (startAt && !w) { from = PlanConf.NextClock(Minute(StartTime), from); parts.Add(PlanConf.When(from) + "에 시작"); }
                else if (!w) from = from.AddMinutes((int)Delay.Value);
                if (stopAt && StopOn.Checked) parts.Add(PlanConf.When(PlanConf.NextClock(Minute(StopTime), from)) + "에 자동 종료");
                result.Text = parts.Count > 0 ? "→ " + string.Join(" · ", parts.ToArray()) : hint;
            };
            StartWay.SelectedIndexChanged += delegate { sync(); };
            StopWay.SelectedIndexChanged += delegate { sync(); };
            StartTime.ValueChanged += delegate { sync(); };
            StopTime.ValueChanged += delegate { sync(); };
            Delay.ValueChanged += delegate { sync(); };
            Watch.CheckedChanged += delegate { sync(); };
            StopOn.CheckedChanged += delegate { sync(); };
            RestOn.CheckedChanged += delegate { sync(); };
            if (slots.Count == 0) Watch.Enabled = false;
            sync();

            Action saveStop = delegate
            {
                PlanConf.Set("자동종료분", (int)StopMin.Value);
                PlanConf.Set("종료방식", StopWay.SelectedIndex == 1 ? "시각" : "분");
                PlanConf.Set("종료시각", StopTime.Value.ToString("HH:mm"));
            };
            Ok = AddAction("예약하기", 100, delegate
            {
                if (playing && Watch.Checked)
                {
                    if (!stillPlaying()) { result.Text = "그 사이 매크로가 끝났어요."; return; }
                    saveStop();
                    Close(); watchOnly((int)StopMin.Value, StopWay.SelectedIndex == 1 ? Minute(StopTime) : -1);
                    return;
                }
                if (Pick.SelectedIndex < 0) return;
                int at = slots[Pick.SelectedIndex];
                int d = (int)Delay.Value, s = StopOn.Checked ? (int)StopMin.Value : 0, r = RestOn.Checked ? (int)RestMin.Value : 0;
                PlanConf.Set("마지막매크로", at); PlanConf.Set("시작분", d);
                PlanConf.Set("자동종료켬", StopOn.Checked ? "1" : "0"); saveStop();
                PlanConf.Set("시작방식", StartWay.SelectedIndex == 1 ? "시각" : "분"); PlanConf.Set("시작시각", StartTime.Value.ToString("HH:mm"));
                PlanConf.Set("다시실행켬", RestOn.Checked ? "1" : "0"); PlanConf.Set("다시실행분", (int)RestMin.Value);
                Close(); schedule(at, d, s, r, StartWay.SelectedIndex == 1 ? Minute(StartTime) : -1, StopOn.Checked && StopWay.SelectedIndex == 1 ? Minute(StopTime) : -1);
            }, true);
            AcceptButton = Ok;
            ((Button)CancelButton).Text = "취소";
        }

        static NumericUpDown Num(int min, int value)
        {
            var n = new NumericUpDown { Minimum = min, Maximum = 1440, Width = 80, TextAlign = HorizontalAlignment.Right };
            n.Value = Math.Max(min, Math.Min(1440, value));
            return n;
        }

        static int Minute(DateTimePicker p) { return p.Value.Hour * 60 + p.Value.Minute; }
        static ComboBox Way(string saved) { var c = Choice(new object[] { "몇 분 뒤", "정한 시각" }, saved == "시각" ? 1 : 0); c.Width = 96; return c; }
        static Label Note() { return new Label { AutoSize = true, Margin = new Padding(6, 7, 0, 0) }; }

        static DateTimePicker Time(string saved, DateTime def)
        {
            DateTime t;
            if (!DateTime.TryParseExact(saved, "HH:mm", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out t)) t = def;
            return new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Width = 80, Value = DateTime.Today.AddHours(t.Hour).AddMinutes(t.Minute) };
        }

        static FlowLayoutPanel Line(CheckBox on, params Control[] parts)
        {
            var f = new FlowLayoutPanel { Height = 34, WrapContents = false, Margin = Padding.Empty };
            if (on != null) { on.Margin = new Padding(0, 6, 8, 0); f.Controls.Add(on); }
            f.Controls.AddRange(parts);
            return f;
        }
    }

    // 오른쪽 아래 작은 안내 창 (눌러도 글 쓰던 창의 초점을 빼앗지 않아요)
    internal sealed class PlanNotice : Form
    {
        internal event Action<string> Pressed;
        readonly Panel bar = new Panel();
        internal readonly Label Title = new Label(), Big = new Label(), Small = new Label();
        internal readonly FlowLayoutPanel Buttons = new FlowLayoutPanel();
        readonly Label hide = new Label();
        readonly ToolTip tips = new ToolTip();
        string shown = "";
        Point dragFrom; bool dragging;

        internal PlanNotice()
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            BackColor = Family.Card; ForeColor = Theme.Ink; Font = Theme.Font(10f);
            Size = new Size(360, 140);
            bar.Dock = DockStyle.Left; bar.Width = 6;
            Title.SetBounds(16, 8, 310, 22); Title.Font = Theme.Bold(10f); Title.ForeColor = Theme.Sub; Title.AutoEllipsis = true; Title.UseMnemonic = false;
            Big.SetBounds(16, 30, 336, 28); Big.Font = Theme.Bold(12f); Big.AutoEllipsis = true; Big.UseMnemonic = false;
            Small.SetBounds(16, 60, 336, 36); Small.ForeColor = Theme.Sub; Small.Font = Theme.Font(9f);
            Buttons.SetBounds(12, 100, 340, 34); Buttons.WrapContents = false;
            hide.Text = "✕"; hide.SetBounds(332, 4, 22, 22); hide.TextAlign = ContentAlignment.MiddleCenter; hide.Cursor = Cursors.Hand; hide.ForeColor = Theme.Sub;
            hide.Click += delegate { Hide(); Toast.Show("남은 시간 창을 숨겼어요. 트레이 메뉴 '" + MainForm.PlanMenuText + "'로 다시 볼 수 있어요."); };
            tips.SetToolTip(hide, "창만 숨겨요(예약은 그대로예요)");
            Controls.AddRange(new Control[] { hide, Buttons, Small, Big, Title, bar });
            foreach (Control c in new Control[] { this, Title, Big, Small })
            {
                c.MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { dragging = true; dragFrom = PointToClient(((Control)s).PointToScreen(e.Location)); } };
                c.MouseMove += delegate { if (dragging) { var p = Control.MousePosition; Location = new Point(p.X - dragFrom.X, p.Y - dragFrom.Y); } };
                c.MouseUp += delegate { if (dragging) { dragging = false; PlanConf.Set("안내창위치", Left + "," + Top); } };
            }
            Paint += delegate(object s, PaintEventArgs e) { using (var p = new Pen(Theme.Line)) e.Graphics.DrawRectangle(p, 0, 0, Width - 1, Height - 1); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE; return cp; }
        }
        protected override void Dispose(bool disposing) { if (disposing) tips.Dispose(); base.Dispose(disposing); }

        internal void ShowNear()
        {
            var wa = Screen.PrimaryScreen.WorkingArea;
            var p = new Point(wa.Right - Width - 16, wa.Bottom - Height - 90);
            var saved = PlanConf.Get("안내창위치", "").Split(',');
            int x, y;
            if (saved.Length == 2 && int.TryParse(saved[0], out x) && int.TryParse(saved[1], out y))
            {
                var r = new Rectangle(x, y, Width, Height);
                if (Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(r))) p = new Point(x, y);
            }
            Location = p;
            Show();
        }

        internal void Fill(PlanView v)
        {
            if (Title.Text != v.Title) Title.Text = v.Title;
            if (Big.Text != v.Big) Big.Text = v.Big;
            if (Small.Text != (v.Small ?? "")) Small.Text = v.Small ?? "";
            if (bar.BackColor != v.Tone) bar.BackColor = v.Tone;
            Big.ForeColor = v.Tone;
            string key = string.Join("|", v.Buttons);
            if (key == shown) return;
            shown = key;
            foreach (Control old in Buttons.Controls.Cast<Control>().ToArray()) old.Dispose();
            foreach (string b in v.Buttons)
            {
                string pressed = b;
                var button = new FamilyButton(b, FamilyKind.Normal) { TabStop = false };
                button.Click += delegate { if (Pressed != null) Pressed(pressed); };
                Buttons.Controls.Add(button);
            }
        }
    }
}
