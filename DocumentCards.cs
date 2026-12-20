using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml.Linq;

namespace CheokCheok
{
    internal static class DocumentCards
    {
        internal const string FieldKey = "문서.인식항목";
        const string DefaultFields = "업체명|담당자|전화번호|이메일|계약일|견적일|공급가액|합계|총액";
        const string Folder = "명함함";

        internal static string[] Fields(string input)
        {
            return Regex.Split(input ?? "", @"[|\r\n]+").Select(s => s.Trim())
                .Where(s => s.Length > 0 && s.Length <= 32 && s.IndexOfAny(new[] { ':', '：', '=' }) < 0)
                .GroupBy(Key).Select(g => g.First()).Take(30).ToArray();
        }

        static string Key(string label) { return Regex.Replace(label, @"\s+", "").ToUpperInvariant(); }

        internal static Dictionary<string, string> Extract(string text, string[] fields)
        {
            var result = new Dictionary<string, string>();
            if (fields.Length == 0 || string.IsNullOrWhiteSpace(text)) return result;
            var labels = fields.ToDictionary(Key);
            var patterns = labels.Keys.OrderByDescending(s => s.Length)
                .Select(s => string.Join(@"\s*", s.Select(c => Regex.Escape(c.ToString())).ToArray()));
            string source = string.Join("|", patterns.ToArray());
            var start = new Regex(@"(?:^|[\t|;]| {2,})\s*(?<label>" + source + @")\s*[:：=]\s*", RegexOptions.IgnoreCase);
            string pending = null;
            foreach (string line in Regex.Split(text, @"[\r\n]+"))
            {
                string trimmed = line.Trim();
                if (trimmed.Length == 0) continue;
                var found = start.Matches(trimmed);
                string alone;
                if (labels.TryGetValue(Key(trimmed.TrimEnd(':', '：', '=')), out alone))
                {
                    pending = alone;
                    continue;
                }
                if (found.Count == 0 && pending != null && !Regex.IsMatch(trimmed, @"^[\p{L}\s]{1,20}[:：=]"))
                {
                    if (!result.ContainsKey(pending)) result.Add(pending, trimmed);
                }
                pending = null;
                for (int i = 0; i < found.Count; i++)
                {
                    Match match = found[i];
                    string name = labels[Key(match.Groups["label"].Value)];
                    int begin = match.Index + match.Length;
                    int end = i + 1 < found.Count ? found[i + 1].Index : trimmed.Length;
                    string value = trimmed.Substring(begin, end - begin).Trim();
                    if (value.Length > 0 && !result.ContainsKey(name)) result.Add(name, value);
                    else if (value.Length == 0 && i == found.Count - 1) pending = name;
                }
            }
            return result;
        }

        internal static void Save(Dictionary<string, string> fields)
        {
            DateTime now = DateTime.Now;
            var card = new XElement("card", new XAttribute("date", now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)),
                fields.Select(pair => new XElement("field", new XAttribute("name", pair.Key), pair.Value)));
            string name = now.ToString("yyyyMMdd-HHmmss-fffffff", CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + ".xml";
            Store.WriteStrict(Path.Combine(Folder, name), new[] { card.ToString() });
        }

        internal static string[] ConfiguredFields() { return Fields(Store.Get(FieldKey, DefaultFields)); }

        internal static void Configure()
        {
            string value = EditText("문서 인식 항목", "찾을 항목 이름을 한 줄에 하나씩 적으세요.", string.Join(Environment.NewLine, ConfiguredFields()), "저장");
            if (value == null) return;
            string[] fields = Fields(value);
            if (fields.Length == 0) { Toast.Show("인식 항목을 한 줄 이상 적어 주세요."); return; }
            SettingsDraft.Outside(delegate { Store.Set(FieldKey, string.Join("|", fields)); });
        }

        internal static void Open()
        {
            var entries = new List<string>();
            string path = Path.Combine(Store.Dir, Folder);
            if (Directory.Exists(path))
            {
                foreach (string file in Directory.GetFiles(path, "*.xml").OrderByDescending(f => f, StringComparer.Ordinal))
                {
                    try
                    {
                        XElement card = XElement.Load(file);
                        entries.Add((string)card.Attribute("date") + Environment.NewLine +
                            string.Join(Environment.NewLine, card.Elements("field").Select(f => (string)f.Attribute("name") + ": " + f.Value)));
                    }
                    catch (IOException) { }
                    catch (System.Xml.XmlException) { }
                }
            }
            EditText("명함함", "이 PC에 저장한 계약서·견적서 항목", string.Join(Environment.NewLine + Environment.NewLine, entries), "닫기", true);
        }

        // 글을 고치는 작은 창(클립보드 항목 · 문서 인식 항목 · 명함함). 시험에서는 만들기만 하고 직접 눌러 봐요.
        internal sealed class EditTextForm : Form
        {
            internal readonly TextBox Box;
            internal readonly Button Ok, Reset;
            internal readonly Label Count;
            readonly string original;
            internal EditTextForm(string title, string hint, string value, string action, bool readOnly)
            {
                original = value ?? "";
                Text = title; StartPosition = FormStartPosition.CenterScreen; ShowInTaskbar = false;
                BackColor = Theme.Back; ForeColor = Theme.Ink; ClientSize = new Size(520, 420); MinimumSize = new Size(340, 300); Font = Theme.Font(10f);
                KeyPreview = true;
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), ColumnCount = 1, RowCount = 3 };
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
                layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                Box = new TextBox { Multiline = true, AcceptsReturn = true, ReadOnly = readOnly, Dock = DockStyle.Fill,
                    ScrollBars = ScrollBars.Vertical, Text = original, BackColor = Theme.Panel, ForeColor = Theme.Ink, AccessibleName = title };
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, AutoSize = true };
                Ok = new Button { Text = action, AutoSize = true, DialogResult = DialogResult.OK, ForeColor = SystemColors.ControlText };
                buttons.Controls.Add(Ok);
                Count = new Label { AutoSize = true, ForeColor = Theme.Sub, Margin = new Padding(8, 8, 8, 0) };
                if (!readOnly)
                {
                    var cancel = new Button { Text = "취소", AutoSize = true, DialogResult = DialogResult.Cancel, ForeColor = SystemColors.ControlText };
                    buttons.Controls.Add(cancel);
                    Reset = new Button { Text = "원래대로", AutoSize = true, ForeColor = SystemColors.ControlText };
                    Reset.Click += delegate { Box.Text = original; Box.Focus(); Box.SelectionStart = Box.TextLength; };
                    buttons.Controls.Add(Reset);
                    buttons.Controls.Add(Count);
                    CancelButton = cancel;
                    Box.TextChanged += delegate { ShowCount(); };
                    ShowCount();
                }
                else CancelButton = Ok;
                layout.Controls.Add(new Label { Text = hint + (readOnly ? "" : "\nCtrl+Enter 로 바로 저장해요. 줄을 바꾸려면 Enter."), AutoSize = true, MaximumSize = new Size(480, 0) }, 0, 0);
                layout.Controls.Add(Box, 0, 1);
                layout.Controls.Add(buttons, 0, 2);
                Controls.Add(layout);
                // 열자마자 맨 끝에서 이어 쓰게(전체 선택돼 있으면 한 글자만 쳐도 다 사라져요)
                Shown += delegate { Box.Focus(); Box.SelectionStart = Box.TextLength; Box.SelectionLength = 0; };
            }
            void ShowCount() { Count.Text = Box.TextLength + "자" + (Box.Text == original ? "" : " · 고쳐졌어요"); }
            protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
            {
                if (keyData == (Keys.Control | Keys.Enter) && !Box.ReadOnly) { DialogResult = DialogResult.OK; Close(); return true; }
                if (keyData == (Keys.Control | Keys.A) && Box.Focused) { Box.SelectAll(); return true; }   // 여러 줄 칸은 Ctrl+A 가 기본으로 안 돼요
                return base.ProcessCmdKey(ref msg, keyData);
            }
        }

        internal static string EditText(string title, string hint, string value, string action, bool readOnly = false)
        {
            using (var form = new EditTextForm(title, hint, value, action, readOnly))
                return form.ShowDialog() == DialogResult.OK ? form.Box.Text : null;
        }
    }
}
