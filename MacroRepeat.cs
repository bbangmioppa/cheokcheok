// 12/9 매크로 반복 방식 고르는 칸: 매크로 화면과 '매크로 편집' 창이 같이 써요.
// 방식: 한 번 · 횟수만큼 · 무한 반복 · 시간 동안 · 시각까지 · 키 누르는 동안 · 키로 켜고 끄기
using System;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class RepeatPicker : FlowLayoutPanel
    {
        internal static readonly string[] Kinds = { "한 번", "횟수만큼", "무한 반복", "시간 동안", "시각까지", "키 누르는 동안", "키로 켜고 끄기" };
        const int Once = 0, Times = 1, Forever = 2, ForTime = 3, ToClock = 4, Held = 5, Switch = 6;
        internal const int MaxCount = 100000;

        internal readonly ComboBox Kind;
        internal readonly Label Hint = new Label { AccessibleName = "반복 안내" };
        readonly NumericUpDown count, hours, minutes, endHour, endMinute;
        readonly Control[] countRow, timeRow, clockRow;
        bool loading;
        internal event EventHandler Changed;

        internal RepeatPicker()
        {
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; WrapContents = false; Margin = Padding.Empty;
            Kind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "반복 방식", Margin = new Padding(3, 3, 6, 3) };
            Kind.Items.AddRange(Kinds);
            Controls.Add(Kind);
            Kind.HandleCreated += delegate { FitKind(); };
            Kind.FontChanged += delegate { FitKind(); };
            FitKind();
            count = Number("반복 횟수", 0, MaxCount, 80);
            hours = Number("반복 시간 (시간)", 0, 99, 52);
            minutes = Number("반복 시간 (분)", 0, 59, 52);
            endHour = Number("끝낼 시각 (시)", 0, 23, 52);
            endMinute = Number("끝낼 시각 (분)", 0, 59, 52);
            countRow = new Control[] { count, Unit("번") };
            timeRow = new Control[] { hours, Unit("시간"), minutes, Unit("분") };
            clockRow = new Control[] { endHour, Unit("시"), endMinute, Unit("분까지") };
            Controls.AddRange(countRow.Concat(timeRow).Concat(clockRow).ToArray());

            Kind.SelectedIndexChanged += delegate
            {
                if (loading) return;
                loading = true;
                if (Kind.SelectedIndex == Once) Set(count, 1);
                else if (Kind.SelectedIndex == Times && Read(count, 0) < 1) Set(count, 2);
                loading = false;
                Arrange(); Raise();
            };
            // '한 번'인 채로 숫자를 올리면 '횟수만큼'으로, 0 이면 '무한 반복'으로 알아서 바꿔요(옛 '0 = 계속' 습관 그대로)
            count.ValueChanged += delegate
            {
                if (loading) return;
                if (count.Value == 0) Kind.SelectedIndex = Forever;
                else if (Kind.SelectedIndex == Once && count.Value > 1) Kind.SelectedIndex = Times;
                else Raise();
            };
            count.TextChanged += delegate
            {
                if (loading) return;
                if (Kind.SelectedIndex == Once && Read(count, 1) > 1) Kind.SelectedIndex = Times;
                else if (Read(count, 0) > 0) Raise();
            };
            foreach (NumericUpDown n in new[] { hours, minutes, endHour, endMinute })
            {
                n.ValueChanged += delegate { if (!loading) Raise(); };
                n.TextChanged += delegate { if (!loading) Raise(); };
            }
        }

        void FitKind()
        {
            int w = Kinds.Max(k => TextRenderer.MeasureText(k, Kind.Font).Width);
            Kind.Width = w + SystemInformation.VerticalScrollBarWidth + 16;
        }
        static NumericUpDown Number(string name, int min, int max, int width)
        {
            return new NumericUpDown { Minimum = min, Maximum = max, Width = width, AccessibleName = name, Margin = new Padding(0, 3, 2, 3) };
        }
        static Label Unit(string text) { return new Label { Text = text, AutoSize = true, Margin = new Padding(0, 7, 6, 0) }; }

        // 글칸에 치는 중에도 커서가 안 튀게 Value 대신 글을 읽어요
        static int Read(NumericUpDown n, int fallback)
        {
            int v;
            return int.TryParse(n.Text, out v) ? (int)Math.Max(n.Minimum, Math.Min(n.Maximum, v)) : fallback;
        }
        static void Set(NumericUpDown n, int v)
        {
            v = (int)Math.Max(n.Minimum, Math.Min(n.Maximum, v));
            n.Value = v; n.Text = v.ToString();
        }
        void Raise() { if (Changed != null) Changed(this, EventArgs.Empty); }

        internal void LoadFrom(Macro m)
        {
            loading = true;
            int kind = m.Mode == MacroRepeatMode.Count ? (m.Repeat == 0 ? Forever : Times)
                : m.Mode == MacroRepeatMode.WhileHeld ? Held : m.Mode == MacroRepeatMode.Toggle ? Switch
                : m.Mode == MacroRepeatMode.Duration ? ForTime : m.Mode == MacroRepeatMode.Until ? ToClock : Once;
            Kind.SelectedIndex = kind;
            Set(count, kind == Times ? m.Repeat : 1);
            Set(hours, m.RepeatSeconds / 3600); Set(minutes, m.RepeatSeconds / 60 % 60);
            Set(endHour, m.UntilMinute / 60); Set(endMinute, m.UntilMinute % 60);
            loading = false;
            Arrange();
        }

        internal void Apply(Macro m)
        {
            switch (Kind.SelectedIndex)
            {
                case Once: m.Mode = MacroRepeatMode.Once; m.Repeat = 1; break;
                case Times: m.Mode = MacroRepeatMode.Count; m.Repeat = Read(count, Math.Max(1, m.Repeat)); break;   // 0 = 무한(치다 말고 Enter 로 저장해도)
                case Forever: m.Mode = MacroRepeatMode.Count; m.Repeat = 0; break;
                case ForTime:
                    m.Mode = MacroRepeatMode.Duration; m.Repeat = 1;
                    int s = Read(hours, 0) * 3600 + Read(minutes, 0) * 60;
                    m.RepeatSeconds = s > 0 ? s : 60;
                    break;
                case ToClock: m.Mode = MacroRepeatMode.Until; m.Repeat = 1; m.UntilMinute = Read(endHour, 0) * 60 + Read(endMinute, 0); break;
                case Held: m.Mode = MacroRepeatMode.WhileHeld; break;
                case Switch: m.Mode = MacroRepeatMode.Toggle; break;
            }
        }

        // 바뀌었는지 비교하는 글('저장할까요?'에 써요)
        internal string State()
        {
            var m = new Macro();
            Apply(m);
            return (int)m.Mode + "," + m.Repeat + "," + m.RepeatSeconds + "," + m.UntilMinute;
        }

        void Arrange()
        {
            int k = Kind.SelectedIndex;
            foreach (Control c in countRow) c.Visible = k == Once || k == Times;
            foreach (Control c in timeRow) c.Visible = k == ForTime;
            foreach (Control c in clockRow) c.Visible = k == ToClock;
            Hint.Text = HintOf(k, Hotkeys.Show(Hotkeys.ById("macro_stop")));
        }

        static string HintOf(int kind, string stopKey)
        {
            string stop = "멈추기: Esc 또는 " + stopKey;
            switch (kind)
            {
                case Times: return "정한 횟수만큼 하고 끝나요. 중간에 " + stop;
                case Forever: return "멈출 때까지 계속해요. " + stop;
                case ForTime: return "시간이 지나면 하던 한 바퀴를 마치고 끝나요. 바로 " + stop;
                case ToClock: return "그 시각이 지나면 한 바퀴를 마치고 끝나요. 바로 " + stop;
                case Held: return "실행 단축키·마우스 버튼을 누르고 있는 동안만 반복해요. 손을 떼면 멈춰요.";
                case Switch: return "실행 단축키를 누르면 시작, 다시 누르면 멈춰요. " + stop;
                default: return "한 번 해요. 여러 번 하려면 숫자를 올리거나 방식을 바꿔요.";
            }
        }
    }

    internal static class MacroTimeLimit
    {
        // '시간 동안'·'시각까지'의 끝나는 때. 다른 방식이면 end = null. 시작하면 안 되면 false + 까닭
        internal static bool End(Macro m, DateTime now, out DateTime? end, out string why)
        {
            end = null; why = null;
            if (m.Mode == MacroRepeatMode.Duration) end = now.AddSeconds(Math.Max(1, m.RepeatSeconds));
            else if (m.Mode == MacroRepeatMode.Until)
            {
                DateTime t = now.Date.AddMinutes(m.UntilMinute);
                bool passed = t <= now;
                if (passed) t = t.AddDays(1);                      // 밤 11시에 '새벽 1시까지'처럼 날을 넘기는 경우
                if (passed && t - now > TimeSpan.FromHours(12))    // 오늘 아직 안 온 시각은 멀어도 그대로 해요
                {
                    why = "정한 시각(" + Clock(m.UntilMinute) + ")이 이미 지나서 시작하지 않았어요.\n매크로 화면의 '반복'에서 시각을 바꿔 주세요.";
                    return false;
                }
                end = t;
            }
            return true;
        }
        internal static string Clock(int minute) { return (minute / 60).ToString("00") + ":" + (minute % 60).ToString("00"); }
        internal static string Span(int seconds)
        {
            int h = seconds / 3600, m = seconds / 60 % 60, s = seconds % 60;
            string t = (h > 0 ? h + "시간 " : "") + (m > 0 ? m + "분 " : "") + (s > 0 || (h == 0 && m == 0) ? s + "초 " : "");
            return t.Trim();
        }
    }
}
