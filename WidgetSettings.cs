using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class WidgetSettings : Form
    {
        readonly CheckBox enabledBox;
        readonly ComboBox stylesBox;
        readonly CheckBox lockedBox;
        readonly NumericUpDown countBox;
        readonly CheckBox[] itemBoxes;
        readonly Action refresh;
        readonly bool initEnabled, initLocked;
        readonly int initStyle, initCount;
        readonly bool[] initItems;
        bool saved;

        internal WidgetSettings(Action refresh)
        {
            this.refresh = refresh;
            Text = "위젯 설정";
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            Font = Theme.Font(10);
            ClientSize = new Size(490, 560);
            MinimumSize = new Size(405, 420);
            StartPosition = FormStartPosition.CenterParent;

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                Height = 56,
                FlowDirection = FlowDirection.RightToLeft,
                Padding = new Padding(14, 10, 14, 10),
                BackColor = Theme.Panel
            };
            var cancelBtn = Ui.SubButton("취소", new Rectangle(0, 0, 96, 35));
            cancelBtn.DialogResult = DialogResult.Cancel;
            cancelBtn.Click += delegate { Close(); };
            var saveBtn = Ui.MainButton("저장", new Rectangle(0, 0, 96, 35));
            saveBtn.Margin = new Padding(0, 0, 8, 0);
            saveBtn.Click += delegate { SaveAndClose(); };
            bottom.Controls.Add(cancelBtn);
            bottom.Controls.Add(saveBtn);
            Controls.Add(bottom);

            var list = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(16)
            };
            Controls.Add(list);
            list.BringToFront();

            initEnabled = Store.GetBool(WidgetOptions.Enabled, false);
            enabledBox = new CheckBox { Text = "화면에 위젯 띄우기", AutoSize = true, Checked = initEnabled, ForeColor = Theme.Ink };
            list.Controls.Add(enabledBox);

            stylesBox = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 255, BackColor = Theme.Panel, ForeColor = Theme.Ink };
            stylesBox.Items.AddRange(WidgetOptions.Styles);
            initStyle = WidgetOptions.Drawer ? 1 : 0;
            stylesBox.SelectedIndex = initStyle;
            list.Controls.Add(stylesBox);

            list.Controls.Add(Note("알약 바는 구석에 작게 떠 있다가 마우스를 올리면 또렷해져요. 숨김 서랍은 화면 끝 주황 손잡이에 마우스를 대면 열려요."));

            initLocked = Store.GetBool(WidgetOptions.Locked, false);
            lockedBox = new CheckBox { Text = "위치 잠금 (손잡이를 끌어도 안 움직이기)", AutoSize = true, Checked = initLocked, ForeColor = Theme.Ink };
            list.Controls.Add(lockedBox);

            list.Controls.Add(Note("한 번에 보일 버튼 수"));
            initCount = WidgetOptions.Limit;
            countBox = new NumericUpDown
            {
                Minimum = 1,
                Maximum = WidgetOptions.Ids.Length,
                Value = initCount,
                BackColor = Theme.Panel,
                ForeColor = Theme.Ink,
                Width = 78
            };
            list.Controls.Add(countBox);

            list.Controls.Add(Note("체크한 기능만 위젯에 나와요. 선택한 기능이 많으면 버튼 위에서 휠을 돌리거나 목록을 끌어 넘겨요."));
            var ids = WidgetOptions.Ids;
            var current = WidgetOptions.Selected();
            itemBoxes = ids.Select((id, i) => new CheckBox
            {
                Text = WidgetOptions.Labels[i],
                AutoSize = true,
                Checked = current.Contains(id),
                ForeColor = Theme.Ink
            }).ToArray();
            initItems = itemBoxes.Select(b => b.Checked).ToArray();
            foreach (var box in itemBoxes) list.Controls.Add(box);

            list.Controls.Add(Note("모두 해제하면 처음 목록으로 돌아가요. 전체 화면 앱을 쓰는 동안에는 위젯이 숨겨져요. [저장]을 눌러야 적용돼요."));

            AcceptButton = saveBtn;
            CancelButton = cancelBtn;
        }

        bool IsDirty()
        {
            if (enabledBox.Checked != initEnabled) return true;
            if (stylesBox.SelectedIndex != initStyle) return true;
            if (lockedBox.Checked != initLocked) return true;
            if ((int)countBox.Value != initCount) return true;
            for (int i = 0; i < itemBoxes.Length; i++)
                if (itemBoxes[i].Checked != initItems[i]) return true;
            return false;
        }

        void SaveChanges()
        {
            var ids = WidgetOptions.Ids;
            Store.SetBool(WidgetOptions.Enabled, enabledBox.Checked);
            if (stylesBox.SelectedIndex >= 0 && stylesBox.SelectedIndex < WidgetOptions.Styles.Length)
                Store.Set(WidgetOptions.Style, WidgetOptions.Styles[stylesBox.SelectedIndex]);
            Store.SetBool(WidgetOptions.Locked, lockedBox.Checked);
            Store.Set(WidgetOptions.Count, ((int)countBox.Value).ToString());
            Store.Set(WidgetOptions.Items, string.Join(",", ids.Where((id, i) => itemBoxes[i].Checked)));
            saved = true;
            if (refresh != null) refresh();
        }

        void SaveAndClose()
        {
            SaveChanges();
            DialogResult = DialogResult.OK;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!saved && DialogResult != DialogResult.Cancel && e.CloseReason == CloseReason.UserClosing && IsDirty())
            {
                DialogResult ask = SkinBox.Show(this, "바꾼 위젯 설정을 저장할까요?", "위젯 설정", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (ask == DialogResult.Cancel) { e.Cancel = true; return; }
                if (ask == DialogResult.Yes) SaveChanges();
            }
            base.OnFormClosing(e);
        }

        Label Note(string text)
        {
            return new Label
            {
                Text = text,
                ForeColor = Theme.Ink,
                AutoSize = true,
                MaximumSize = new Size(430, 0),
                Margin = new Padding(3, 5, 3, 5)
            };
        }
    }

    internal sealed class FirstSetupCard : Form
    {
        internal FirstSetupCard()
        {
            Text = "척척 도우미에 오신 걸 환영해요";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            Font = Theme.Font(11);
            ClientSize = new Size(480, 300);
            MinimumSize = new Size(425, 275);
            var body = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                WrapContents = false,
                FlowDirection = FlowDirection.TopDown,
                Padding = new Padding(20)
            };
            Controls.Add(body);
            body.Controls.Add(new Label
            {
                Text = "지금 적용된 설정이에요",
                AutoSize = true,
                Font = Theme.Font(15),
                Margin = new Padding(3, 3, 3, 13)
            });
            foreach (string line in WidgetOptions.WelcomeLines())
                body.Controls.Add(new Label { Text = "•  " + line, AutoSize = true, Margin = new Padding(3, 4, 3, 4) });
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 12, 0, 0) };
            var settings = Ui.MainButton("설정 바로 바꾸기", new Rectangle(0, 0, 178, 39));
            settings.DialogResult = DialogResult.Retry;
            var ok = Ui.MainButton("확인", new Rectangle(0, 0, 104, 39));
            ok.DialogResult = DialogResult.OK;
            row.Controls.Add(settings);
            row.Controls.Add(ok);
            body.Controls.Add(row);
            AcceptButton = ok;
        }
    }
}
