// 매크로 예약 = '시작 알림'만 (2026-12-06 새 설계 · 항목 313)
// 예약 시각이 되면 초점을 뺏지 않는 알림을 띄우고, 사람이 [▶ 지금 시작]을 눌렀을 때만
// 평소 실행(PlayMacro · 실행 판에서 고른 것과 같은 길)으로 한 번 시작해요.
// 예약 코드는 키·마우스 입력을 보내지 않고, 입력 감시 훅·눌림 정리도 하지 않아요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class MacroSchedule
    {
        internal int Slot, Days;   // Days: 0 = 날짜 지정 한 번, 요일 비트(일=1 … 토=64)
        internal DateTime Next;    // MinValue = 남은 회차 없음
        internal bool Enabled = true;

        internal DateTime NextAfter(DateTime now)
        {
            if (Days == 0) return DateTime.MinValue;
            for (int day = 0; day <= 7; day++)
            {
                DateTime candidate = now.Date.AddDays(day).Add(Next.TimeOfDay);
                if (candidate > now && (Days & (1 << (int)candidate.DayOfWeek)) != 0) return candidate;
            }
            return DateTime.MinValue;
        }

        // 12/7 ⑤ 목록·상태줄에 보일 짧은 반복 설명
        internal string Describe()
        {
            if (Days == 127) return "매일";
            if (Days == 0) return "한 번";
            string[] names = { "일", "월", "화", "수", "목", "금", "토" };
            var picked = new List<string>();
            for (int i = 0; i < 7; i++) if ((Days & (1 << i)) != 0) picked.Add(names[i]);
            return "매주 " + string.Join("", picked.ToArray());
        }

        internal bool Active { get { return Enabled && Next != DateTime.MinValue; } }

        internal static string StatusLine(MacroSchedule plan, DateTime now)
        {
            if (plan == null || !plan.Active) return "예약 없음";
            string next = "다음 알림 " + plan.Next.ToString(plan.Next.Date == now.Date ? "HH:mm" : "MM-dd HH:mm");
            long seconds = (long)Math.Ceiling((plan.Next - now).TotalSeconds);
            if (seconds <= 0) return next + " · 알림 중";
            TimeSpan left = TimeSpan.FromSeconds(seconds);
            return next + " · 남은 시간 " + (left.Days > 0 ? left.Days + "일 " : "") +
                (left.Hours > 0 ? left.Hours + "시간 " : "") + left.Minutes + "분 " + left.Seconds + "초";
        }

        // 12/7 ⑤ 화면에 보이는 줄: 어느 매크로·어떤 반복인지를 앞에 붙이고, 꺼 둔 예약도 알려요(시험에 쓰는 StatusLine 은 그대로)
        internal static string DetailLine(MacroSchedule plan, DateTime now)
        {
            if (plan == null) return "예약 없음";
            string who = "M" + Slots.Nums[plan.Slot] + " " + plan.Describe();
            if (!plan.Enabled) return "예약 꺼짐 (" + who + ") · 예약 창에서 '예약 켜기'로 다시 켜요";
            if (!plan.Active) return "예약 없음";
            return who + " · " + StatusLine(plan, now);
        }

        internal string Serialize()
        {
            return String.Join("|", Slot.ToString(), Days.ToString(), Next.Ticks.ToString(), Enabled ? "1" : "0");
        }

        internal static MacroSchedule Parse(string value)
        {
            if (value == null) return null;
            string[] parts = value.Split('|');
            int slot, days;
            long ticks;
            if (parts.Length != 4 || !int.TryParse(parts[0], out slot) || slot < 0 || slot >= 10 ||
                !int.TryParse(parts[1], out days) || days < 0 || days > 127 ||
                !long.TryParse(parts[2], out ticks) || ticks < 0 || ticks > DateTime.MaxValue.Ticks ||
                (parts[3] != "0" && parts[3] != "1")) return null;
            return new MacroSchedule { Slot = slot, Days = days, Next = new DateTime(ticks), Enabled = parts[3] == "1" };
        }

        internal MacroSchedule Copy() { return Parse(Serialize()); }
    }

    // 예약 판단(화면·입력과 떨어져 있어 가짜 시계로 시험해요)
    internal sealed class ScheduleRunner
    {
        internal static readonly TimeSpan Window = TimeSpan.FromMinutes(30);   // 이만큼 늦으면 놓침 · 알림도 이만큼만 떠 있음
        internal Func<DateTime> Now = delegate { return DateTime.Now; };
        internal Func<MacroSchedule, string, bool> Store;
        internal Action<string> ShowNotice;
        internal Action CloseNotice;
        internal Func<int, string> SlotName;   // null = 빈 칸
        internal Func<int, bool> CanStart;
        internal Action<int> Start;
        internal Action<string> Tell;

        internal MacroSchedule Plan;
        internal string Status = "";
        int pendingSlot = -1;
        DateTime pendingDue, pendingShown;

        internal bool Pending { get { return pendingSlot >= 0; } }

        internal void Load(MacroSchedule plan, string status) { Plan = plan; Status = status ?? ""; }

        internal bool Save(MacroSchedule plan, string status)
        {
            if (!Store(plan, status))
            {
                // 저장에 실패해도 같은 회차를 되풀이하지 않게 메모리에서는 꺼 둬요.
                if (plan != null) plan.Enabled = false;
                Plan = plan;
                return false;
            }
            Plan = plan;
            Status = status;
            return true;
        }

        internal void Tick()
        {
            DateTime now = Now();
            if (Pending && now >= pendingShown + Window)
            {
                ClearPending();
                Save(Plan, pendingDue.ToString("HH:mm") + " 예약 알림에 답이 없어 이번 실행은 건너뛰었어요.");
            }
            if (Plan == null || !Plan.Active || now < Plan.Next) return;

            DateTime due = Plan.Next;
            var next = Plan.Copy();
            next.Next = Plan.NextAfter(now > due ? now : due);
            if (now >= due + Window)
            {
                Save(next, due.ToString("MM-dd HH:mm") + " 예약을 놓쳤어요(척척이 꺼져 있었거나 잠금·절전 중).");
                return;
            }
            string name = SlotName(Plan.Slot);
            if (name == null)
            {
                Save(next, due.ToString("HH:mm") + " 예약 매크로 칸이 비어 있어 알림을 건너뛰었어요.");
                return;
            }
            int slot = Plan.Slot;
            // 알림을 띄우기 전에 다음 회차로 넘겨 저장해요(다시 켜도 같은 회차 알림이 또 뜨지 않게).
            Save(next, due.ToString("HH:mm") + " 예약 알림을 띄웠어요.");
            if (Pending) ClearPending();
            pendingSlot = slot;
            pendingDue = due;
            pendingShown = now;
            int late = (int)(now - due).TotalMinutes;
            ShowNotice("⏰ " + due.ToString("HH:mm") + " 예약" + (late >= 1 ? " (" + late + "분 지남)" : "") + " · " + name +
                "\n실행할 창을 앞에 두고 [▶ 지금 시작]을 누르세요. 누르지 않으면 실행하지 않아요.");
        }

        internal void ClickStart()
        {
            if (!Pending) return;
            int slot = pendingSlot;
            DateTime due = pendingDue;
            ClearPending();
            if (!CanStart(slot)) { Tell("다른 매크로를 실행·녹화·편집 중이라 예약 매크로를 시작하지 않았어요."); return; }
            Save(Plan, due.ToString("HH:mm") + " 예약 매크로를 직접 시작했어요.");
            Start(slot);
        }

        internal void ClickSkip()
        {
            if (!Pending) return;
            DateTime due = pendingDue;
            ClearPending();
            Save(Plan, due.ToString("HH:mm") + " 예약을 건너뛰었어요.");
        }

        internal void Cancel() { if (Pending) ClearPending(); }

        void ClearPending()
        {
            pendingSlot = -1;
            CloseNotice();
        }
    }

    // 초점을 뺏지 않는 예약 알림(오른쪽 아래 · 30분 동안)
    internal sealed class ScheduleNoticeForm : Form
    {
        readonly Action start, skip;
        bool answered;

        internal ScheduleNoticeForm(string text, Action start, Action skip)
        {
            this.start = start; this.skip = skip;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual; BackColor = Theme.Header; Font = Theme.Font(10f);
            Text = "척척 매크로 예약";
            var body = new Label { Text = text, ForeColor = Color.White, AutoSize = false, Location = new Point(18, 12),
                Size = new Size(360, 64), BackColor = Color.Transparent };
            var go = Choice("▶ 지금 시작", 18, Theme.Accent);
            var no = Choice("건너뛰기", 148, Color.FromArgb(90, 90, 90));
            go.Click += delegate { PressStart(); };
            no.Click += delegate { PressSkip(); };
            Controls.Add(body); Controls.Add(go); Controls.Add(no);
            Size = new Size(396, 124);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 16, wa.Bottom - Height - 16);
        }

        Label Choice(string text, int x, Color back)
        {
            return new Label { Text = text, ForeColor = Color.White, BackColor = back, TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(x, 82), Size = new Size(120, 30), Cursor = Cursors.Hand, Font = Theme.Bold(10f) };
        }

        internal bool NoActivate
        {
            get { return ShowWithoutActivation && (CreateParams.ExStyle & Native.WS_EX_NOACTIVATE) != 0; }
        }

        internal void PressStart() { if (answered) return; answered = true; Close(); start(); }
        internal void PressSkip() { if (answered) return; answered = true; Close(); skip(); }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE; return cp; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(b, 0, 0, 5, Height);
        }
    }

    internal sealed class MacroScheduleForm : WorkToolForm
    {
        readonly ComboBox slot, frequency;
        readonly CheckBox[] days;
        readonly DateTimePicker date, time;
        readonly SchedClock clock;
        readonly Label status;
        bool showingError;

        internal MacroScheduleForm(MacroSchedule saved, MacroBook book, Func<string> describe, Func<MacroSchedule, bool> save, Func<bool> remove)
            : base("매크로 예약", 370, "정한 시각에 오른쪽 아래에 알림만 떠요. [▶ 지금 시작]을 눌러야 매크로가 돌아요(누르지 않으면 실행 안 함). 알림은 30분 동안 떠 있고, 척척이 꺼져 있었거나 30분 넘게 늦으면 놓친 것으로 적어요.", "예약 설정")
        {
            ClientSize = new Size(620, ClientSize.Height);
            var now = DateTime.Now;
            var first = saved == null || saved.Next <= now ? now.AddMinutes(5) : saved.Next;
            slot = Choice(book.Items.Select((m, i) => (object)("M" + Slots.Nums[i] + "  " +
                (m.Steps.Count == 0 ? "(비어 있음)" : LastMacro.Shown(m, i)))).ToArray(), saved == null ? 0 : saved.Slot);
            frequency = Choice(new object[] { "날짜 지정 · 한 번", "매일", "요일 선택" }, saved == null || saved.Days == 0 ? 0 : saved.Days == 127 ? 1 : 2);
            date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd", Value = first.Date };
            time = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Value = first };
            days = new CheckBox[7];
            var weekdays = new FlowLayoutPanel { Width = 330, Height = 31, WrapContents = false, Margin = Padding.Empty };
            string[] labels = { "일", "월", "화", "수", "목", "금", "토" };
            for (int i = 0; i < days.Length; i++)
            {
                days[i] = new CheckBox { Text = labels[i], AutoSize = true, Margin = new Padding(0, 4, 5, 0),
                    Checked = saved == null ? i == (int)now.DayOfWeek : (saved.Days & (1 << i)) != 0 };
                weekdays.Controls.Add(days[i]);
            }
            frequency.SelectedIndexChanged += delegate { date.Enabled = frequency.SelectedIndex == 0; weekdays.Enabled = frequency.SelectedIndex == 2; };
            date.Enabled = frequency.SelectedIndex == 0;
            weekdays.Enabled = frequency.SelectedIndex == 2;

            AddField("매크로", slot);
            AddField("반복", frequency);
            AddField("날짜", date);
            AddField("요일", weekdays, 33);
            // 8차 · 예약 시계: 시각을 바꾸면 작은 시계 바늘이 고른 시각으로 돌아가요(끄면 바로 가리킴)
            clock = new SchedClock { Location = new Point(150, 0) };
            clock.SetTime(time.Value.Hour, time.Value.Minute, false);
            time.Location = new Point(0, 4); time.Width = 140; time.AccessibleName = "알림 시각";
            time.ValueChanged += delegate { clock.SetTime(time.Value.Hour, time.Value.Minute, true); };
            var clockTip = new ToolTip { AutoPopDelay = 20000 };
            clockTip.SetToolTip(clock, "언제: 알림 시각을 고를 때. 어떻게: 시각 칸의 시·분을 바꾸면 작은 시계의 짧은 바늘(시)과 긴 바늘(분)이 그 시각으로 돌아가요.");
            Disposed += delegate { clockTip.Dispose(); };
            var timeRow = new Panel { Height = 38 };
            timeRow.Controls.Add(time); timeRow.Controls.Add(clock);
            AddField("알림 시각", timeRow);
            status = result;
            status.Text = describe();

            Func<bool> keep = delegate
            {
                var m = book.Items[slot.SelectedIndex];
                if (m.Steps.Count == 0) { Error("먼저 녹화한 매크로를 골라 주세요."); return false; }
                int mask = frequency.SelectedIndex == 1 ? 127 : 0;
                if (frequency.SelectedIndex == 2)
                {
                    for (int i = 0; i < days.Length; i++) if (days[i].Checked) mask |= 1 << i;
                    if (mask == 0) { Error("알림 받을 요일을 하나 이상 골라 주세요."); return false; }
                }
                DateTime current = DateTime.Now;
                var plan = new MacroSchedule { Slot = slot.SelectedIndex, Days = mask,
                    Next = date.Value.Date.AddMinutes(time.Value.Hour * 60 + time.Value.Minute) };
                if (mask != 0) plan.Next = plan.NextAfter(current);
                if (plan.Next <= current) { Error("지금보다 나중 시각을 골라 주세요."); return false; }
                if (save(plan)) return true;
                Error(describe());
                return false;
            };
            AddAction("켜고 저장", 102, delegate { if (keep()) { DialogResult = DialogResult.OK; Close(); } }, true);
            if (saved != null && !saved.Enabled)
                AddAction("예약 켜기", 100, delegate
                {
                    // 12/7 ⑤ 꺼 둔 예약을 같은 설정 그대로 다시 켜요(반복 예약은 다음 회차부터 · 한 번짜리는 시각이 안 지났을 때만)
                    var on = saved.Copy();
                    on.Enabled = true;
                    if (on.Days != 0) on.Next = on.NextAfter(DateTime.Now);
                    if (on.Next <= DateTime.Now) { Error("한 번만 하는 예약은 시각이 지나 다시 켤 수 없어요. 새 시각을 정하고 '켜고 저장'을 눌러 주세요."); return; }
                    if (save(on)) { DialogResult = DialogResult.OK; Close(); } else Error(describe());
                }, false);
            if (saved != null && saved.Enabled)
                AddAction("예약 끄기", 100, delegate
                {
                    var off = saved.Copy();
                    off.Enabled = false;
                    if (save(off)) { DialogResult = DialogResult.OK; Close(); } else Error(describe());
                }, false);
            if (saved != null) AddAction("지우기", 72, delegate { if (remove()) { DialogResult = DialogResult.OK; Close(); } else Error(describe()); }, false);
            string opened = SaveAsk.Snapshot(rows);
            SaveOrCancel(delegate { return SaveAsk.Snapshot(rows) != opened; }, keep);
        }

        internal void RefreshStatus(string text)
        {
            if (!showingError && status.Text != text) status.Text = text;
        }

        void Error(string text) { showingError = true; status.Text = text; }
    }

    public partial class MainForm
    {
        const string ScheduleFile = "매크로예약알림.txt";
        readonly ScheduleRunner scheduleRunner = new ScheduleRunner();
        readonly System.Windows.Forms.Timer scheduleTimer = new System.Windows.Forms.Timer { Interval = 1000 };
        ScheduleNoticeForm scheduleNotice;
        Label macroScheduleStatus;
        MacroScheduleForm macroScheduleForm;

        void InitMacroSchedule()
        {
            MacroSchedule plan = null;
            string status = "";
            try
            {
                string path = Path.Combine(Store.Dir, ScheduleFile);
                if (File.Exists(path))
                {
                    string[] lines = File.ReadAllLines(path, Encoding.UTF8);
                    if (lines.Length > 0) plan = MacroSchedule.Parse(lines[0]);
                    if (lines.Length > 1) status = lines[1];
                }
            }
            catch (Exception ex) { Store.Log("예약 읽기 실패 " + ex.Message); }
            scheduleRunner.Store = delegate(MacroSchedule p, string s)
            {
                try { Store.WriteStrict(ScheduleFile, new[] { p == null ? "" : p.Serialize(), s }); return true; }
                catch (Exception ex) { Store.Log("예약 저장 실패 " + ex.Message); return false; }
            };
            scheduleRunner.ShowNotice = ShowScheduleNotice;
            scheduleRunner.CloseNotice = CloseScheduleNotice;
            scheduleRunner.SlotName = delegate(int slot)
            {
                Macro m = Macros.Items[slot];
                return m.Steps.Count == 0 ? null : "M" + Slots.Nums[slot] + " " + LastMacro.Shown(m, slot);
            };
            scheduleRunner.CanStart = CanRunMacroTrigger;
            scheduleRunner.Start = delegate(int slot) { PlayMacro(slot); };   // 실행 판에서 고른 것과 같은 길
            scheduleRunner.Tell = delegate(string text) { Toast.Show(text); };
            scheduleRunner.Load(plan, status);
            scheduleTimer.Tick += delegate { scheduleRunner.Tick(); RefreshScheduleDisplay(); };
            RefreshScheduleDisplay();
            scheduleTimer.Start();
        }

        void DisposeMacroSchedule()
        {
            scheduleTimer.Stop();
            scheduleRunner.Cancel();
            scheduleTimer.Dispose();
        }

        void ShowScheduleNotice(string text)
        {
            CloseScheduleNotice();
            try
            {
                scheduleNotice = new ScheduleNoticeForm(text, scheduleRunner.ClickStart, scheduleRunner.ClickSkip);
                scheduleNotice.Show();
            }
            catch (Exception ex) { Store.Log("예약 알림 실패 " + ex.Message); scheduleNotice = null; }
        }

        void CloseScheduleNotice()
        {
            var n = scheduleNotice;
            scheduleNotice = null;
            if (n != null && !n.IsDisposed) n.Close();
        }

        bool SaveScheduleFromForm(MacroSchedule plan, string status)
        {
            scheduleRunner.Cancel();
            if (scheduleRunner.Save(plan, status)) return true;
            Toast.Show("예약을 저장할 수 없어요. 다시 시도해 주세요.");
            return false;
        }

        void OpenMacroSchedule()
        {
            if (TryFocusWorkTool()) return;
            macroScheduleForm = new MacroScheduleForm(scheduleRunner.Plan, Macros, DescribeMacroSchedule,
                delegate(MacroSchedule plan) { return SaveScheduleFromForm(plan, plan.Enabled ? "예약을 저장했어요." : "예약을 껐어요."); },
                delegate { return SaveScheduleFromForm(null, "예약을 지웠어요."); });
            ShowWorkTool(macroScheduleForm);
        }

        // 12/7 ⑤ 매크로 목록의 '예약' 칸: 예약이 걸린 자리에 다음 알림 시각(꺼져 있으면 '꺼짐')
        string ScheduleCell(int slot)
        {
            MacroSchedule p = scheduleRunner.Plan;
            if (p == null || p.Slot != slot) return "";
            if (!p.Enabled) return "꺼짐";
            if (!p.Active) return "";
            return "⏰ " + p.Next.ToString(p.Next.Date == DateTime.Now.Date ? "HH:mm" : "MM-dd HH:mm");
        }

        void UpdateScheduleCells()
        {
            if (macroList == null || macroList.IsDisposed) return;
            for (int i = 0; i < macroList.Items.Count && i < 10; i++)
            {
                string cell = ScheduleCell(i);
                if (macroList.Items[i].SubItems.Count > 4 && macroList.Items[i].SubItems[4].Text != cell) macroList.Items[i].SubItems[4].Text = cell;
            }
        }

        string ScheduleLine() { return MacroSchedule.DetailLine(scheduleRunner.Plan, DateTime.Now); }

        string DescribeMacroSchedule()
        {
            string line = ScheduleLine();
            return scheduleRunner.Status.Length == 0 ? line : line + "\n" + scheduleRunner.Status;
        }

        void RefreshScheduleDisplay()
        {
            string line = ScheduleLine();
            UpdateScheduleCells();
            if (macroScheduleStatus != null && !macroScheduleStatus.IsDisposed && macroScheduleStatus.Text != line)
                macroScheduleStatus.Text = line;
            string tip = "척척 도우미 · " + line;
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            if (tray != null && tray.Text != tip) tray.Text = tip;
            if (macroScheduleForm != null && !macroScheduleForm.IsDisposed)
                macroScheduleForm.RefreshStatus(DescribeMacroSchedule());
        }
    }
}
