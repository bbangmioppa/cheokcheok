// 12/7 ⑪ '목록 연결' 창: 엑셀·CSV·붙여넣은 표를 고르고, 첫 줄이 열 이름인지·빈 줄을 어떻게 할지 정해요.
// 원본 파일은 읽기만 해요. 붙여 넣은 표는 data 폴더 안에 사본(.txt)으로만 저장해요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class MacroListForm : Form
    {
        readonly TextBox path;
        readonly ComboBox sheet, empty;
        readonly CheckBox header;
        readonly Label info, error;
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 25000, InitialDelay = 350 };
        readonly int slot;
        internal string File { get { return path.Text.Trim(); } }
        internal string Sheet { get { return sheet.Enabled && sheet.SelectedItem != null ? (string)sheet.SelectedItem : ""; } }
        internal bool Header { get { return header.Checked; } }
        internal int OnEmpty { get { return empty.SelectedIndex == 1 ? 1 : 0; } }

        internal MacroListForm(Macro m, int slot)
        {
            this.slot = slot;
            Text = "목록(표) 연결";
            Font = Theme.Font(10f); ForeColor = Theme.Ink; BackColor = Theme.Back;
            FormBorderStyle = FormBorderStyle.FixedDialog; StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false; MaximizeBox = MinimizeBox = false;
            AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink; Padding = new Padding(12);
            Disposed += delegate { tips.Dispose(); };

            var col = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false, MinimumSize = new Size(470, 0) };
            col.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(460, 0),
                Text = "엑셀(.xlsx)이나 CSV의 줄을 하나씩 매크로에 넣어요. '글자 입력' 동작에 {열이름}을 쓰면 그 자리에 이번 줄의 값이 들어가요. 예: 이름 열이면 {이름}" });

            var fileRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            path = new TextBox { Width = 290, ReadOnly = true, Text = m.ListFile ?? "", AccessibleName = "목록 파일" };
            Button pick = new Button { Text = "파일 고르기…", AutoSize = true };
            Button paste = new Button { Text = "복사한 표 붙여넣기", AutoSize = true };
            fileRow.Controls.Add(path); fileRow.Controls.Add(pick);
            col.Controls.Add(fileRow);
            col.Controls.Add(paste);
            tips.SetToolTip(pick, "엑셀(.xlsx)·CSV·탭으로 나뉜 글 파일을 골라요. 원본은 읽기만 하고 바꾸지 않아요.");
            tips.SetToolTip(paste, "엑셀에서 칸들을 복사(Ctrl+C)한 뒤 누르세요. 그 표의 사본을 척척 data 폴더에 따로 저장해서 써요.");

            var sheetRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            sheet = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, AccessibleName = "시트" };
            sheetRow.Controls.Add(new Label { Text = "시트", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            sheetRow.Controls.Add(sheet);
            col.Controls.Add(sheetRow);
            tips.SetToolTip(sheet, "엑셀 파일에서 어느 시트를 쓸지 골라요. CSV는 시트가 없어요.");

            header = new CheckBox { Text = "첫 줄은 열 이름이에요", AutoSize = true, Checked = m.ListHeader };
            col.Controls.Add(header);
            tips.SetToolTip(header, "켜면 첫 줄 글자(예: 이름, 전화)를 {이름}처럼 쓸 수 있어요. 끄면 {A}, {B}처럼 열 글자로 써요.");

            var emptyRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            empty = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, AccessibleName = "빈 줄을 만나면" };
            empty.Items.AddRange(new object[] { "건너뛰고 다음 줄로", "거기서 매크로를 멈추기" });
            empty.SelectedIndex = m.ListEmpty == 1 ? 1 : 0;
            emptyRow.Controls.Add(new Label { Text = "빈 줄이나 쓸 수 없는 값", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            emptyRow.Controls.Add(empty);
            col.Controls.Add(emptyRow);
            tips.SetToolTip(empty, "줄이 비었거나 글자 입력에 쓸 칸이 비었거나 오류 값(#N/A 등)이면 어떻게 할지예요. 건너뛴 줄은 끝난 뒤에 알려 드려요.");

            info = new Label { AutoSize = true, MaximumSize = new Size(460, 0), ForeColor = Theme.Sub, Text = "" };
            error = new Label { AutoSize = true, MaximumSize = new Size(460, 0), ForeColor = Color.Firebrick };
            col.Controls.Add(info); col.Controls.Add(error);

            var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            Button ok = new Button { Text = "연결", AutoSize = true, MinimumSize = new Size(70, 28) };
            Button cancel = new Button { Text = "취소", AutoSize = true, MinimumSize = new Size(70, 28), DialogResult = DialogResult.Cancel };
            buttons.Controls.Add(ok); buttons.Controls.Add(cancel);
            col.Controls.Add(buttons);
            Controls.Add(col);
            AcceptButton = ok; CancelButton = cancel;

            pick.Click += delegate
            {
                using (var d = new OpenFileDialog { Title = "목록 파일 고르기", Filter = "표 파일 (*.xlsx;*.csv;*.txt;*.tsv)|*.xlsx;*.csv;*.txt;*.tsv|모든 파일|*.*", CheckFileExists = true })
                    if (d.ShowDialog(this) == DialogResult.OK) { path.Text = d.FileName; LoadSheets(null); Reload(); }
            };
            paste.Click += delegate
            {
                string text = null;
                try { if (Clipboard.ContainsText()) text = Clipboard.GetText(); } catch { }
                if (string.IsNullOrWhiteSpace(text)) { error.Text = "복사한 표가 없어요. 엑셀에서 칸을 복사(Ctrl+C)한 뒤 다시 눌러 주세요."; return; }
                try
                {
                    string copy = Path.Combine(Store.Dir, "매크로목록_M" + Slots.Nums[slot] + ".txt");
                    Directory.CreateDirectory(Store.Dir);
                    File_WriteAll(copy, text);
                    path.Text = copy; LoadSheets(null); Reload();
                }
                catch (Exception e) { error.Text = "표를 저장하지 못했어요: " + e.Message; }
            };
            sheet.SelectedIndexChanged += delegate { Reload(); };
            header.CheckedChanged += delegate { Reload(); };
            ok.Click += delegate
            {
                if (File.Length == 0) { error.Text = "먼저 목록 파일을 골라 주세요."; return; }
                string err;
                MacroTable t = MacroTable.Read(File, Sheet, Header, out err);
                if (t == null) { error.Text = err; return; }
                if (t.Rows.Count == 0) { error.Text = "값이 있는 줄이 없어요."; return; }
                DialogResult = DialogResult.OK;
            };
            LoadSheets(m.ListSheet);
            Reload();
        }

        static void File_WriteAll(string p, string text) { System.IO.File.WriteAllText(p, text, new System.Text.UTF8Encoding(true)); }

        bool loading;
        void LoadSheets(string want)
        {
            loading = true;
            sheet.Items.Clear();
            bool isXlsx = File.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(File);
            if (isXlsx)
            {
                foreach (string n in XlsxReader.SheetNames(File)) sheet.Items.Add(n);
                if (sheet.Items.Count > 0) sheet.SelectedItem = want != null && sheet.Items.Contains(want) ? want : sheet.Items[0];
            }
            sheet.Enabled = isXlsx && sheet.Items.Count > 0;
            loading = false;
        }

        void Reload()
        {
            if (loading) return;
            error.Text = ""; info.Text = "";
            if (File.Length == 0) return;
            string err;
            MacroTable t = MacroTable.Read(File, Sheet, Header, out err);
            if (t == null) { error.Text = err; return; }
            info.Text = t.Preview(3) + "\n(표시 서식은 반영하지 않고 저장된 값 그대로 읽어요.)";
        }
    }
}
