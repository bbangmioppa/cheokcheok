// 12/8 설정 창 공통: [저장]을 눌러야 저장 · [취소] = 연 때 값으로 · X·Esc = 바꾼 게 있으면 "저장할까요?"
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    // 설정 창에서 바꾼 값은 화면에는 바로 보이지만, 디스크(settings.txt)에는 [저장] 전까지 '열기 전 값'만 적어요.
    internal sealed class SettingsDraft
    {
        static readonly object gate = new object();
        static readonly List<SettingsDraft> live = new List<SettingsDraft>();
        [ThreadStatic] static SettingsDraft recording;

        sealed class Part { public string Id; public Func<bool> Changed; public Action Keep, Undo, Release; }
        readonly Dictionary<string, string> was = new Dictionary<string, string>();       // 바꾼 키 → 열기 전 값(null = 없던 값)
        readonly Dictionary<string, string> mine = new Dictionary<string, string>();      // 이 창이 처음 바꾸기 직전 값(취소하면 여기로)
        readonly Dictionary<string, string> defaults = new Dictionary<string, string>();  // 없던 키의 처음 값(같으면 안 바꾼 것)
        readonly Dictionary<string, Action> later = new Dictionary<string, Action>();     // [저장] 때만 할 일
        readonly List<Part> parts = new List<Part>();
        internal Action<ICollection<string>> Reverted;   // 되돌린 뒤 화면·단축키에 다시 적용

        internal SettingsDraft() { lock (gate) live.Add(this); }

        // 이 안에서 바꾼 Store 값만 '임시'예요
        internal void Edit(Action change)
        {
            SettingsDraft before = recording;
            recording = this;
            try { change(); } finally { recording = before; }
        }

        // 설정 창이 열려 있어도 프로그램이 스스로 남기는 기록은 바로 저장
        internal static void Outside(Action change)
        {
            SettingsDraft before = recording;
            recording = null;
            try { change(); } finally { recording = before; }
        }

        // Store 가 값을 바꾸기 직전에 부름
        internal static void Note(string key, string current)
        {
            lock (gate)
            {
                if (recording != null && live.Contains(recording))
                {
                    if (!recording.was.ContainsKey(key)) { recording.was[key] = Committed(key, current); recording.mine[key] = current; }
                }
                else foreach (SettingsDraft d in live) d.was.Remove(key);   // 설정 창 밖에서 바꾼 값은 그대로 확정
            }
        }

        static string Committed(string key, string current)
        {
            foreach (SettingsDraft d in live) { string v; if (d.was.TryGetValue(key, out v)) return v; }
            return current;
        }

        // 디스크에 적을 모습 / 저장된 값만 봐야 하는 곳(파일을 지우는 정리 등)
        internal static Dictionary<string, string> OnDisk(Dictionary<string, string> now)
        {
            var view = new Dictionary<string, string>(now);
            lock (gate)
                foreach (SettingsDraft d in live)
                    foreach (var kv in d.was) { if (kv.Value == null) view.Remove(kv.Key); else view[kv.Key] = kv.Value; }
            return view;
        }

        internal void Default(string key, string value) { defaults[key] = value; }

        internal void Later(string id, Action apply) { if (apply == null) later.Remove(id); else later[id] = apply; }
        internal bool Waiting(string id) { return later.ContainsKey(id); }

        // Store 밖의 자료(알리미 목록 등)
        internal bool Holds(string id) { return parts.Any(p => p.Id == id); }
        internal void Hold(string id, Func<bool> changed, Action keep, Action undo, Action release)
        {
            if (!Holds(id)) parts.Add(new Part { Id = id, Changed = changed, Keep = keep, Undo = undo, Release = release });
        }

        bool Differs(string key, string before)
        {
            string fallback;
            if (before == null && defaults.TryGetValue(key, out fallback)) before = fallback;
            string now = Store.Has(key) ? Store.Get(key, "") : null;
            if (now == null && defaults.TryGetValue(key, out fallback)) now = fallback;
            return now != before;
        }

        internal bool Dirty
        {
            get
            {
                List<KeyValuePair<string, string>> keys;
                lock (gate) keys = was.Keys.Select(k => new KeyValuePair<string, string>(k, mine[k])).ToList();
                return later.Count > 0 || keys.Any(kv => Differs(kv.Key, kv.Value)) || parts.Any(p => p.Changed());
            }
        }

        internal bool Kept;   // 730: [저장]으로 남겼는지(창을 닫은 뒤 "저장했어요" 안내용)

        internal void Keep()
        {
            // 다른 창도 같은 항목을 바꾸던 중이면, 지금 저장하는 값이 새 '저장된 값'
            lock (gate)
            {
                foreach (SettingsDraft d in live) if (d != this) foreach (string key in was.Keys) d.was.Remove(key);
                was.Clear();
            }
            Kept = true;
            Store.Flush();
            foreach (Part p in parts) Try(p.Keep, p.Id);
            var todo = later.ToList();
            later.Clear();
            foreach (var item in todo) Try(item.Value, item.Key);
        }

        internal void Undo()
        {
            List<KeyValuePair<string, string>> back;
            lock (gate) { back = was.Keys.Select(k => new KeyValuePair<string, string>(k, mine[k])).ToList(); was.Clear(); }
            later.Clear();
            foreach (var kv in back) Store.Restore(kv.Key, kv.Value);
            if (back.Count > 0) Store.Flush();
            foreach (Part p in parts) Try(p.Undo, p.Id);
            if (back.Count > 0 && Reverted != null) { var keys = back.Select(kv => kv.Key).ToList(); Try(delegate { Reverted(keys); }, "다시 적용"); }
        }

        // 창이 닫힐 때(이미 Keep 이나 Undo 를 한 뒤)
        internal void Close()
        {
            lock (gate) { if (!live.Remove(this)) return; }
            foreach (Part p in parts) Try(p.Release, p.Id);
            parts.Clear();
        }

        internal bool Closed { get { lock (gate) return !live.Contains(this); } }

        // 파일에서 불러오기·자동 보관 되돌리기처럼 설정 전체를 새로 읽을 때
        internal static void ForgetAll()
        {
            lock (gate)
                foreach (SettingsDraft d in live)
                {
                    d.was.Clear(); d.later.Clear();
                    foreach (Part p in d.parts) Try(p.Release, p.Id);
                    d.parts.Clear();
                }
        }

        static void Try(Action work, string name)
        {
            if (work == null) return;
            try { work(); }
            catch (Exception e) { Store.Log("설정 저장·되돌리기 " + name + ": " + e.Message); }
        }
    }

    internal static class SaveAsk
    {
        // Yes = 저장 · No = 저장 안 함 · Cancel = 창에 남기
        internal static Func<IWin32Window, DialogResult> Answer = delegate(IWin32Window owner)
        {
            using (Form box = Box()) return box.ShowDialog(owner);
        };
        internal static bool Quitting;   // 척척을 끝내는 중에는 묻지 않아요(저장 안 한 것은 버림)

        internal static Form Box()
        {
            float z = Theme.Zoom;
            var f = new Form { Text = "저장할까요?", Font = Theme.Font(10f * z), BackColor = Theme.Back, ForeColor = Theme.Ink,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                StartPosition = FormStartPosition.CenterParent };
            int pad = (int)(16 * z), h = (int)(36 * z), gap = (int)(8 * z), w = (int)(380 * z);
            var text = new Label { Text = "바꾼 내용을 저장할까요?", ForeColor = Theme.Ink, BackColor = Theme.Back, Bounds = new Rectangle(pad, pad, w - pad * 2, (int)(28 * z)) };
            int y = text.Bottom + pad, side = (int)(88 * z), middle = (int)(112 * z), main = w - pad * 2 - gap * 2 - side - middle;
            Button stay = Ui.SubButton("취소", new Rectangle(pad, y, side, h));
            Button no = Ui.SubButton("저장 안 함", new Rectangle(stay.Right + gap, y, middle, h));
            Button yes = Ui.MainButton("저장", new Rectangle(no.Right + gap, y, main, h));
            stay.DialogResult = DialogResult.Cancel; no.DialogResult = DialogResult.No; yes.DialogResult = DialogResult.Yes;
            var tips = new ToolTip();
            tips.SetToolTip(yes, "바꾼 내용을 남기고 창을 닫아요.");
            tips.SetToolTip(no, "바꾼 내용을 버리고 창을 닫아요.");
            tips.SetToolTip(stay, "닫지 않고 창으로 돌아가요.");
            f.Disposed += delegate { tips.Dispose(); };
            f.Controls.AddRange(new Control[] { text, yes, no, stay });
            f.AcceptButton = yes; f.CancelButton = stay; f.ActiveControl = yes;
            f.ClientSize = new Size(w, y + h + pad);
            return f;
        }

        // Esc 는 X 와 같게(실수로 눌러도 바꾼 게 있으면 물어봄)
        sealed class Escape : IButtonControl
        {
            internal Form Form;
            public DialogResult DialogResult { get; set; }
            public void NotifyDefault(bool value) { }
            public void PerformClick() { Form.Close(); }
        }
        internal static void EscapeCloses(Form form) { form.CancelButton = new Escape { Form = form }; }

        // save = 저장하고 성공하면 true(검사에서 막히면 false → 창에 남음) · cancel = 묻지 않고 버리는 단추
        internal static void Attach(Form form, Button cancel, Func<bool> dirty, Func<bool> save, Action discard = null)
        {
            bool drop = false;
            if (cancel != null) cancel.Click += delegate { drop = true; if (!form.IsDisposed && form.Visible && !form.Modal) form.Close(); };
            EscapeCloses(form);
            form.FormClosing += delegate(object s, FormClosingEventArgs e)
            {
                if (e.Cancel) return;
                bool dropping = drop; drop = false;
                if (form.DialogResult == DialogResult.OK && !dropping) return;
                bool system = Quitting || e.CloseReason == CloseReason.WindowsShutDown || e.CloseReason == CloseReason.TaskManagerClosing
                    || e.CloseReason == CloseReason.ApplicationExitCall;
                if (!dropping && !system && dirty())
                {
                    DialogResult answer = Answer(form);
                    if (answer == DialogResult.Yes) { if (!save()) e.Cancel = true; return; }
                    if (answer != DialogResult.No) { e.Cancel = true; return; }
                }
                if (discard != null) discard();
            };
        }

        // 창 안 입력 칸들의 지금 값(열 때와 비교해서 바꿨는지 봄)
        internal static string Snapshot(Control root, params Control[] skip)
        {
            var text = new StringBuilder();
            Walk(root, skip, text);
            return text.ToString();
        }
        static void Walk(Control root, Control[] skip, StringBuilder text)
        {
            foreach (Control c in root.Controls)
            {
                if (Array.IndexOf(skip, c) >= 0) continue;
                var box = c as CheckBox; var number = c as NumericUpDown; var date = c as DateTimePicker;
                var choice = c as ComboBox; var input = c as TextBoxBase; var radio = c as RadioButton;
                if (box != null) text.Append(box.Checked);
                else if (radio != null) text.Append(radio.Checked);
                else if (number != null) text.Append(number.Value);
                else if (date != null) text.Append(date.Value.ToString("yyyyMMddHHmm"));
                else if (choice != null) text.Append(choice.DropDownStyle == ComboBoxStyle.DropDownList ? choice.SelectedIndex.ToString() : choice.Text);
                else if (input != null) { if (!input.ReadOnly) text.Append(input.Text); }
                else { Walk(c, skip, text); continue; }
                text.Append('\u0001');
            }
        }

        // 아래쪽 [저장] [취소] 줄 (작은 편집 창용)
        internal static Button Footer(Form form, Button save)
        {
            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Height = 54, Padding = new Padding(8, 8, 8, 8) };
            Button cancel = Ui.SubButton("취소", new Rectangle(0, 0, 90, 36));
            cancel.DialogResult = DialogResult.Cancel;
            save.Dock = DockStyle.None; save.Size = new Size(110, 36);
            bar.Controls.AddRange(new Control[] { cancel, save });
            var tips = new ToolTip();
            tips.SetToolTip(save, "바꾼 내용을 남기고 창을 닫아요.");
            tips.SetToolTip(cancel, "바꾼 것을 버리고 닫아요.");
            form.Disposed += delegate { tips.Dispose(); };
            form.Controls.Add(bar);
            return cancel;
        }
    }
}
