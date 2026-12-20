using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class SmartClipboardForm : Form
    {
        static readonly string[] Tabs = { "전체", "글", "링크", "이미지", "고정 문장" };
        // 색 뜻: 글·링크·사진·가림. 흰 글자를 얹어도 모든 스킨에서 읽히는 진한 색이에요.
        static readonly string[] KindNames = { "≡ 글", "↗ 링크", "▣ 사진", "● 가림" };
        static readonly Color[] KindColors = { Color.FromArgb(31, 95, 191), Color.FromArgb(27, 115, 64), Color.FromArgb(154, 74, 0), Color.FromArgb(90, 98, 112) };
        static readonly string[] KindTips = { "파랑: 복사한 글이에요.", "초록: 인터넷 주소(링크)예요.", "주황: 사진·캡처예요. 이미지 탭에서 모아 봐요.", "회색: 암호처럼 보여서 가린 글이에요. 내용은 남기지 않아요." };
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr window, int message, IntPtr w, string text);
        readonly SmartClipboard clipboard;
        readonly ToolTip tips = new ToolTip();
        readonly Timer searchDelay = new Timer { Interval = 120 };
        readonly Timer peek = new Timer { Interval = 1000 };
        readonly Timer follow = new Timer { Interval = 150 };
        readonly TextBox search;
        readonly Button record, start, startLines, stop;
        readonly Button[] tabs = new Button[Tabs.Length];
        readonly Label state, destination;
        readonly FlowLayoutPanel cards;
        readonly TableLayoutPanel layout;
        readonly float zoom;
        Button mini, clear;
        int tab;
        string shown;

        internal SmartClipboardForm(SmartClipboard clipboard)
        {
            this.clipboard = clipboard;
            zoom = Theme.Zoom;
            Text = "척척 도우미 · 클립보드";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = Theme.Font(10f * zoom);
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            KeyPreview = true;
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            ClientSize = new Size(Math.Min(Px(740), area.Width - 32), Math.Min(Px(670), area.Height - 64));
            layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(Px(12)), ColumnCount = 1 };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Controls.Add(layout);
            var header = Bar();
            record = Button("", "업무 중 복사한 것을 다시 쓸 때 켜요. 기록은 척척을 닫으면 사라져요.", ToggleRecording);
            header.Controls.Add(record);
            header.Controls.Add(Button("지금 가져오기", "방금 찍은 캡처 등 지금 복사함에 있는 항목을 한 번 가져와요.", delegate
            {
                if (!clipboard.ImportCurrent()) Say(SmartClip.LastTooBig ? SmartClip.TooBig : "가져올 수 있는 글이나 이미지가 없어요.");
                else if (SmartClip.LastShrunk) Say(SmartClip.Shrunk);
            }));
            AddRow(header, false);
            var filters = Bar();
            for (int i = 0; i < Tabs.Length; i++)
            {
                int choice = i;
                tabs[i] = Button(Tabs[i], i == 4 ? "저장해 둔 문장을 골라 넣어요." : "복사한 내용을 종류별로 찾아요.",
                    delegate { tab = choice; Render(); });
                filters.Controls.Add(tabs[i]);
            }
            AddRow(filters, false);
            search = new TextBox { Dock = DockStyle.Top, BackColor = Theme.Panel, ForeColor = Theme.Ink, AccessibleName = "복사 기록 검색" };
            searchDelay.Tick += delegate { searchDelay.Stop(); Render(); };
            search.TextChanged += delegate { searchDelay.Stop(); searchDelay.Start(); };
            // 빈 검색창에 흐린 안내 글
            search.HandleCreated += delegate { SendMessage(search.Handle, 0x1501, (IntPtr)1, "🔍 글 내용으로 찾기 (초성도 돼요: 안녕하세요 → ㅇㄴㅎㅅㅇ)"); };
            tips.SetToolTip(search, "한글 제목이 기억 안 나면 초성만 넣어요. 예를 들어 안녕하세요는 ㅇㄴㅎㅅㅇ로 찾아요.");
            var find = new TableLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, ColumnCount = 2 };
            find.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            find.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            search.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            search.Dock = DockStyle.None;
            clear = Button("✕ 지우기", "찾는 말을 지우고 전체 기록을 다시 봐요.", delegate { search.Text = ""; search.Focus(); });
            find.Controls.Add(search, 0, 0);
            find.Controls.Add(clear, 1, 0);
            AddRow(find, false);
            var legend = Bar();
            legend.Controls.Add(new Label { Text = "색 뜻", AutoSize = true, ForeColor = Theme.Sub, Margin = new Padding(3, 5, 3, 0) });
            for (int i = 0; i < KindNames.Length; i++) legend.Controls.Add(Chip(i));
            AddRow(legend, false);
            AddRow(Guide("글꼴을 빼려면 글 카드에 마우스를 올리고 1초 안에 [서식 떼기]를 눌러요."), false);
            AddRow(Guide("자주 쓰는 글은 [고정]하고, 고정 문장 탭에서 숫자 1~9를 눌러 넣어요."), false);
            destination = Guide("");
            AddRow(destination, false);
            cards = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Back };
            SmoothScroll.Attach(cards);
            cards.ClientSizeChanged += delegate { SizeCards(); };
            AddRow(cards, true);
            var actions = Bar();
            start = Button("연속 시작", "여러 칸에 붙일 때 카드의 [+ 순서]를 누른 순서대로 준비해요.", delegate
            {
                if (!clipboard.Start()) { Say("이 단축키를 다른 기능에서 쓰고 있어요."); return; }
                Render();
            });
            startLines = Button("복사한 글 한 줄씩", "여러 줄을 한 번에 복사한 뒤 누르세요. 위에서부터 한 줄씩 넣고 빈 줄은 건너뛰어요.", delegate
            {
                string error = clipboard.StartLines();
                if (error != null) { Say(error); return; }
                Render();
            });
            stop = Button("순서 비우기", "고른 순서를 비우고 연속 붙여넣기를 멈춰요.", delegate { clipboard.Stop(); Render(); });
            actions.Controls.AddRange(new Control[] { start, startLines, stop });
            AddRow(actions, false);
            state = Guide("");
            state.ForeColor = Theme.AccentText;
            AddRow(state, false);
            peek.Tick += delegate { HideMini(); };
            follow.Tick += delegate { clipboard.TrackTarget(); ShowTarget(); UpdateTimes(); };
            Shown += delegate { follow.Start(); FocusSearch(); };
            // 바뀐 것이 없으면 카드를 다시 만들지 않아요. 다시 만들면 창을 누른 첫 클릭의 단추가 사라져 버려요.
            Activated += delegate { ShowTarget(); if (Stamp() != shown) Render(); };
            Render();
        }

        int Px(int size) { return (int)Math.Ceiling(size * zoom); }

        internal void FocusSearch()
        {
            if (!search.Enabled) return;
            ActiveControl = search;
            search.Focus();
            search.SelectAll();
        }

        Label Chip(int kind)
        {
            var chip = new Label { Text = KindNames[kind], AutoSize = true, UseMnemonic = false, BackColor = KindColors[kind], ForeColor = Color.White,
                Padding = new Padding(Px(4), Px(2), Px(4), Px(2)), Margin = new Padding(3, 2, 3, 2), Anchor = AnchorStyles.Left, AccessibleName = KindTips[kind] };
            tips.SetToolTip(chip, KindTips[kind]);
            return chip;
        }

        static string Ago(DateTime at)
        {
            TimeSpan passed = DateTime.Now - at;
            return passed.TotalMinutes < 1 ? "방금" : passed.TotalHours < 1 ? (int)passed.TotalMinutes + "분 전"
                : passed.TotalDays < 1 ? (int)passed.TotalHours + "시간 전" : (int)passed.TotalDays + "일 전";
        }

        void UpdateTimes()
        {
            foreach (Control card in cards.Controls)
                foreach (Control row in card.Controls)
                    foreach (Control part in row.Controls)
                        if (part.Tag is DateTime && part.Text != Ago((DateTime)part.Tag)) part.Text = Ago((DateTime)part.Tag);
        }

        // [바로 붙여넣기]가 어느 창에 넣을지 늘 보여 줘요
        void ShowTarget()
        {
            string name = clipboard.TargetName();
            if (name.Length > 40) name = name.Substring(0, 40) + "…";
            string text = name.Length == 0 ? "붙일 곳을 한 번 누른 뒤 이 창으로 돌아와요. 그러면 [바로 붙여넣기]가 거기에 넣어요."
                : "붙일 창  " + name + "\n[바로 붙여넣기] = 이 창에 바로 넣기   [복사] = 복사만 (붙일 곳에서 Ctrl+V)";
            if (destination.Text != text) destination.Text = text;
        }

        // 지금 카드에 보이는 것이 무엇인지 한 줄로
        string Stamp()
        {
            var sb = new StringBuilder();
            sb.Append(tab).Append('|').Append(search.Text).Append('|').Append(clipboard.Recording).Append(clipboard.Playing);
            foreach (SmartClip item in clipboard.History) sb.Append('|').Append(RuntimeHelpers.GetHashCode(item)).Append(':').Append(clipboard.Queue.Position(item));
            foreach (SmartClip pin in clipboard.Pins) sb.Append('|').Append(pin == null ? 0 : RuntimeHelpers.GetHashCode(pin));
            return sb.ToString();
        }

        Label Guide(string text)
        {
            var label = new Label { Text = text, AutoSize = true, ForeColor = Theme.Sub, UseMnemonic = false, Margin = new Padding(3, 3, 3, 3) };
            label.MaximumSize = new Size(Math.Max(80, ClientSize.Width - Px(35)), 0);
            ClientSizeChanged += delegate { label.MaximumSize = new Size(Math.Max(80, ClientSize.Width - Px(35)), 0); };
            return label;
        }

        void AddRow(Control control, bool fill)
        {
            int row = layout.RowCount++;
            layout.RowStyles.Add(new RowStyle(fill ? SizeType.Percent : SizeType.AutoSize, fill ? 100 : 0));
            layout.Controls.Add(control, 0, row);
        }

        FlowLayoutPanel Bar()
        {
            return new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill, WrapContents = true };
        }

        Button Button(string text, string tip, Action action)
        {
            var button = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(0, Px(28)),
                FlatStyle = FlatStyle.Flat, BackColor = Theme.Panel, ForeColor = Theme.Ink, UseVisualStyleBackColor = false };
            button.FlatAppearance.BorderColor = Theme.Line;
            button.FlatAppearance.MouseOverBackColor = Theme.Back;
            button.Click += delegate { action(); };
            // 못 누르는 단추 글자가 어두운 스킨에서 안 보이지 않게 흐린 색으로 다시 그려요
            button.Paint += delegate(object sender, PaintEventArgs e)
            {
                if (button.Enabled) return;
                Rectangle inner = Rectangle.Inflate(button.ClientRectangle, -2, -2);
                using (var back = new SolidBrush(button.BackColor)) e.Graphics.FillRectangle(back, inner);
                TextRenderer.DrawText(e.Graphics, button.Text, button.Font, inner, Theme.Sub,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            };
            tips.SetToolTip(button, tip);
            return button;
        }

        void ToggleRecording()
        {
            clipboard.SetRecording(!clipboard.Recording);
            Render();
            Say(clipboard.Recording ? "이제 복사하는 항목을 모아요." : "복사 기록을 지웠어요. 고정한 문장은 남아요.");
        }

        void Say(string text) { state.Text = text; }

        internal void Render()
        {
            HideMini();
            record.Enabled = clipboard.Available;
            record.Text = clipboard.Recording ? "기록 끄기 · 기록 지우기" : "기록 켜기";
            start.Enabled = !clipboard.Playing && clipboard.Queue.Count > 0;
            startLines.Enabled = !clipboard.Playing;
            stop.Enabled = clipboard.Queue.Count > 0;
            stop.Text = clipboard.Playing ? "중단" : "순서 비우기";
            for (int i = 0; i < tabs.Length; i++)
            {
                tabs[i].ForeColor = i == tab ? Theme.AccentText : Theme.Ink;
                tabs[i].FlatAppearance.BorderColor = i == tab ? Theme.AccentText : Theme.Line;
                tabs[i].AccessibleName = Tabs[i] + (i == tab ? " 선택됨" : "");
            }
            search.Enabled = tab != 4;
            ShowTarget();
            Say(clipboard.Playing
                ? "붙일 곳에서 " + SmartClipboard.Shortcut + "를 누를 때마다 하나씩 넣어요. " + clipboard.Queue.Count + "개 남았어요. "
                    + (clipboard.CanStopByShortcut ? "중단 " + SmartClipboard.StopShortcut : "멈추려면 이 창의 [중단]을 눌러요.")
                : "한 번에 복사한 여러 줄은 [복사한 글 한 줄씩], 여러 카드는 [+ 순서] → [연속 시작]을 눌러요.");
            int scroll = -cards.AutoScrollPosition.Y;
            cards.SuspendLayout();
            while (cards.Controls.Count > 0) cards.Controls[0].Dispose();
            if (tab == 4)
            {
                for (int i = 0; i < clipboard.Pins.Length; i++) AddCard(clipboard.Pins[i], i);
            }
            else
            {
                var items = clipboard.History.Where(item => (tab == 0 || (int)item.Kind == tab - 1) && item.Matches(search.Text.Trim()));
                foreach (SmartClip item in items) AddCard(item, -1);
                if (cards.Controls.Count == 0)
                    cards.Controls.Add(new Label { AutoSize = true, ForeColor = Theme.Sub, UseMnemonic = false,
                        Text = search.Text.Trim().Length > 0 && clipboard.History.Count > 0 ? "'" + search.Text.Trim() + "'와 맞는 글이 없어요. [✕ 지우기]를 누르면 전체가 보여요."
                            : clipboard.Recording ? "이 탭에 맞는 복사 기록이 없어요." : "기록을 켜거나 [지금 가져오기]를 눌러요." });
            }
            SizeCards();
            cards.ResumeLayout();
            cards.AutoScrollPosition = new Point(0, scroll);
            shown = Stamp();
        }

        void SizeCards()
        {
            int width = Math.Max(100, cards.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - Px(10));
            foreach (Control card in cards.Controls)
            {
                if (!(card is TableLayoutPanel)) continue;
                var bounds = new Size(width, 0);
                if (card.MinimumSize == bounds && card.MaximumSize == bounds) continue;
                card.MinimumSize = Size.Empty;
                card.MaximumSize = bounds;
                card.MinimumSize = bounds;
                // 단추 줄의 폭을 알려 줘야 카드 높이가 딱 맞아요(안 그러면 빈 공간이 크게 남아요)
                var inside = new Size(Math.Max(50, width - card.Padding.Horizontal - 6), 0);
                foreach (Control row in card.Controls)
                    if (row is FlowLayoutPanel) { row.MinimumSize = Size.Empty; row.MaximumSize = inside; row.MinimumSize = inside; }
            }
        }

        void AddCard(SmartClip item, int slot)
        {
            int order = item == null ? 0 : clipboard.Queue.Position(item);
            var card = new TableLayoutPanel { BackColor = Theme.Panel, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 2, Padding = new Padding(Px(12), Px(6), Px(8), Px(6)), Margin = new Padding(2, 2, 2, 5) };
            card.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            card.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            string prefix = slot >= 0 ? (slot + 1) + "  " : order > 0 ? "순서 " + order + "  " : "";
            var summary = new Label { Text = prefix + (item == null ? "비어 있어요" : item.Preview),
                AutoEllipsis = true, Dock = DockStyle.Top, Height = Px(25), UseMnemonic = false, TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = order > 0 ? Theme.AccentText : item == null || item.Kind == SmartClipKind.Hidden ? Theme.Sub : Theme.Ink };
            card.Controls.Add(summary, 1, 0);
            Label chip = null;
            if (item != null)
            {
                int kind = (int)item.Kind;
                chip = Chip(kind);
                card.Controls.Add(chip, 0, 0);
                card.Paint += delegate(object sender, PaintEventArgs e) { using (var stripe = new SolidBrush(KindColors[kind])) e.Graphics.FillRectangle(stripe, 0, 0, Px(4), card.Height); };
            }
            cards.Controls.Add(card);
            if (item == null && slot >= 0)
            {
                // 비어 있는 고정 칸: 복사해 두지 않았어도 여기서 바로 써 넣을 수 있어요
                var emptyBar = Bar();
                card.Controls.Add(emptyBar, 0, 1);
                card.SetColumnSpan(emptyBar, 2);
                var write = Button("직접 쓰기", "이 번호에 넣을 문장을 직접 적어요. 저장하면 숫자 " + (slot + 1) + "을 눌러 바로 넣어요.", delegate { NewPin(slot); });
                write.Enabled = !clipboard.Playing;
                emptyBar.Controls.Add(write);
                summary.DoubleClick += delegate { NewPin(slot); };
                return;
            }
            if (item == null || item.Kind == SmartClipKind.Hidden) return;
            if (item.Text != null)
            {
                // 카드를 두 번 누르거나 오른쪽 단추로도 고칠 수 있어요(수정 단추를 찾지 않아도 돼요)
                var menu = new ContextMenuStrip();
                menu.Items.Add("수정 (두 번 누르기)", null, delegate { EditItem(item, slot); }).Enabled = !clipboard.Playing;
                menu.Items.Add("복사", null, delegate { Copy(item, false); });
                menu.Items.Add("글자만 복사", null, delegate { Copy(item, true); });
                card.ContextMenuStrip = menu; summary.ContextMenuStrip = menu;
                card.Disposed += delegate { menu.Dispose(); };
                EventHandler open = delegate { if (!clipboard.Playing) EditItem(item, slot); };
                card.DoubleClick += open; summary.DoubleClick += open;
                tips.SetToolTip(summary, "두 번 누르면 내용을 고쳐요. 오른쪽 단추로 메뉴가 열려요.");
            }

            var actions = Bar();
            card.Controls.Add(actions, 0, 1);
            card.SetColumnSpan(actions, 2);
            if (item.Thumbnail != null)
            {
                using (var bytes = new MemoryStream(item.Thumbnail))
                using (var source = new Bitmap(bytes))
                {
                    var image = new Bitmap(source);
                    var preview = new PictureBox { Image = image, Size = new Size(Px(112), Px(72)),
                        SizeMode = PictureBoxSizeMode.Zoom, AccessibleName = "복사한 이미지 미리 보기" };
                    preview.Disposed += delegate { image.Dispose(); };
                    card.Controls.Add(preview, 0, 2);
                    card.SetColumnSpan(preview, 2);
                }
            }
            actions.Controls.Add(Primary("바로 붙여넣기", slot >= 0 ? "위의 '붙일 창'에 고정 문장을 바로 넣어요. 숫자 " + (slot + 1) + "을 눌러도 돼요."
                    : "위의 '붙일 창'에 바로 넣어요. Ctrl+V를 누를 필요 없어요.",
                delegate { if (slot >= 0) UsePin(slot); else PasteNow(item, "붙였어요.", "붙일 곳을 눌렀다가 이 창으로 돌아와 다시 시도해요."); }));
            var copy = Button("복사", "복사함에만 넣어요. 붙일 곳에서 Ctrl+V를 눌러요.", delegate { Copy(item, false); });
            copy.Margin = new Padding(3, 3, Px(16), 3);
            actions.Controls.Add(copy);
            if (slot < 0)
            {
                var orderButton = Button(order > 0 ? "순서 빼기" : "+ 순서", "이 항목을 연속 붙여넣기에 넣거나 빼요.", delegate { clipboard.Queue.Toggle(item); Render(); });
                orderButton.Enabled = !clipboard.Playing;
                actions.Controls.Add(orderButton);
                if (SmartClipboard.CanPin(item.Text))
                    actions.Controls.Add(Button("고정", "문장을 넣을 번호를 골라요. 고정한 문장은 이 PC에 저장돼요.", delegate { PickSlot(item); }));
            }
            if (item.Text != null)
            {
                var edit = Button("수정", "내용을 글자로 수정해요. 저장할 때 기존 글꼴과 색은 빠져요.", delegate { EditItem(item, slot); });
                edit.Enabled = !clipboard.Playing;
                actions.Controls.Add(edit);
            }
            if (slot >= 0)
            {
                actions.Controls.Add(Button("고정 풀기", "이 번호를 비워요.", delegate { SavePin(slot, null); }));
                return;
            }
            var when = new Label { Text = Ago(item.At), Tag = item.At, AutoSize = true, ForeColor = Theme.Sub, Margin = new Padding(3, Px(8), 3, 0) };
            tips.SetToolTip(when, "복사한 지 얼마나 지났는지예요.");
            actions.Controls.Add(when);
            if (item.Text != null)
            {
                var convert = Button("서식 떼기", "글꼴과 색을 빼고 글자만 복사해요.", delegate { Copy(item, true); HideMini(); });
                // 자리를 남겨 둬서 버튼이 나타날 때 카드 높이가 움직이지 않아요.
                var place = new Panel { Size = new Size(convert.PreferredSize.Width + 6, Px(34)), Margin = Padding.Empty, BackColor = Theme.Panel };
                place.Controls.Add(convert);
                actions.Controls.Add(place);
                convert.Visible = false;
                foreach (Control hover in new Control[] { card, summary, chip, actions, place }.Concat(actions.Controls.Cast<Control>().Where(c => c != place)))
                    hover.MouseEnter += delegate { ShowMini(convert); };
            }
        }

        // 이 창에서 가장 많이 누르는 단추는 색을 채워 [복사]와 구분해요
        Button Primary(string text, string tip, Action action)
        {
            Button button = Button(text, tip, action);
            button.BackColor = Theme.Accent;
            button.ForeColor = Color.White;
            button.FlatAppearance.BorderColor = Theme.Accent;
            button.FlatAppearance.MouseOverBackColor = Theme.Hovered(Theme.Accent, Color.White);
            button.FlatAppearance.MouseDownBackColor = Theme.Pushed(Theme.Accent, Color.White);
            return button;
        }

        void PasteNow(SmartClip item, string done, string failed)
        {
            Say(clipboard.PasteNow(item) ? done : failed);
        }

        void EditItem(SmartClip item, int slot)
        {
            string text = DocumentCards.EditText("클립보드 항목 수정", "내용을 바꾸고 저장하세요. 글꼴과 색은 빠져요.", item.Text, "저장");
            if (text == null || text == item.Text) return;
            try
            {
                if (!clipboard.EditItem(item, slot, text)) { Say("수정할 수 없어요. 빈 글이나 암호처럼 보이는 글은 저장하지 않아요."); return; }
                Render();
                Say("항목을 수정했어요.");
            }
            catch (IOException) { Say("수정 내용을 저장하지 못했어요."); }
            catch (UnauthorizedAccessException) { Say("수정 내용을 저장할 권한이 없어요."); }
        }

        void NewPin(int slot)
        {
            string text = DocumentCards.EditText("고정 문장 쓰기 (" + (slot + 1) + "번)", "자주 쓰는 문장을 적으세요. 암호·카드번호처럼 보이는 글은 저장하지 않아요.", "", "저장");
            if (string.IsNullOrWhiteSpace(text)) return;
            if (!SmartClipboard.CanPin(text)) { Say("저장할 수 없어요. 빈 글이거나 2000자가 넘거나 암호처럼 보이는 글이에요."); return; }
            SavePin(slot, new SmartClip(text, null, null));
        }

        void ShowMini(Button button)
        {
            if (mini == button) return;
            HideMini();
            mini = button;
            button.Show();
            peek.Start();
        }

        void HideMini()
        {
            peek.Stop();
            if (mini != null && !mini.IsDisposed) mini.Hide();
            mini = null;
        }

        void Copy(SmartClip item, bool plain)
        {
            Say(item.Copy(plain) ? (plain ? "글자만 복사했어요. 붙일 곳에서 Ctrl+V를 눌러요." : "복사했어요. 붙일 곳에서 Ctrl+V를 눌러요.")
                : "복사함을 다른 프로그램이 쓰고 있어요. 다시 눌러 주세요.");
        }

        void PickSlot(SmartClip item)
        {
            if (clipboard.Pins.All(pin => pin != null))
            {
                Say("고정 문장 탭에서 빈자리를 만들어 주세요.");
                return;
            }
            using (var picker = new Form { Text = "고정할 번호", StartPosition = FormStartPosition.CenterParent, AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink, ShowInTaskbar = false, BackColor = Theme.Back, ForeColor = Theme.Ink, Font = Font })
            {
                var choices = Bar();
                choices.WrapContents = false;
                picker.Controls.Add(choices);
                for (int i = 0; i < clipboard.Pins.Length; i++)
                {
                    int slot = i;
                    if (clipboard.Pins[i] == null)
                        choices.Controls.Add(Button((i + 1).ToString(), "비어 있는 번호에 고정해요.",
                            delegate { picker.Close(); SavePin(slot, item); }));
                }
                picker.ShowDialog(this);
            }
        }

        void SavePin(int slot, SmartClip item)
        {
            try { clipboard.Pin(slot, item); }
            catch (System.IO.IOException) { Say("고정 문장을 저장하지 못했어요. 다시 눌러 주세요."); return; }
            catch (UnauthorizedAccessException) { Say("이 폴더에 고정 문장을 저장할 수 없어요."); return; }
            Render();
            Say(item == null ? "고정을 풀었어요." : (slot + 1) + "번에 고정했어요. 고정 문장 탭에서 이 숫자를 눌러요.");
        }

        void UsePin(int slot)
        {
            SmartClip item = clipboard.Pins[slot];
            if (item == null) { Say("아직 문장이 없는 번호예요."); return; }
            PasteNow(item, (slot + 1) + "번 문장을 붙였어요.", "붙일 곳을 눌렀다가 이 창으로 돌아와 다시 시도해요.");
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape)
            {
                if (clipboard.Playing) { clipboard.Stop(); Render(); }
                else Close();
                return true;
            }
            if (tab == 4)
            {
                if (keyData >= Keys.D1 && keyData <= Keys.D9) { UsePin(keyData - Keys.D1); return true; }
                if (keyData >= Keys.NumPad1 && keyData <= Keys.NumPad9) { UsePin(keyData - Keys.NumPad1); return true; }
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { searchDelay.Dispose(); follow.Dispose(); peek.Dispose(); tips.Dispose(); }
            base.Dispose(disposing);
        }
    }
}
