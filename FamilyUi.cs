// 12/16 매크로 화면 '한 가족' 틀: 머리줄(제목+설명+선) · 본문 카드 · 아래 단추줄 · 어두운 오른쪽 클릭 메뉴
// 색은 Theme(밝게·어둡게)에서 그대로 가져와요. 글자 크기는 4가지(제목 12.5 · 카드 제목 10.5 · 본문 10 · 설명 9)
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CheokCheok
{
    internal enum FamilyKind { Normal, Primary, Danger }

    internal static class Family
    {
        public static Color Card { get { return Theme.Panel; } }
        public static Color Pick { get { return Theme.Dark ? Soft.Field : Soft.Second; } }
        public static Color Ok { get { return Theme.Tone(Color.FromArgb(63, 182, 139)); } }
        public static Color Warn { get { return Theme.Tone(Color.FromArgb(224, 161, 0)); } }
        public static Color Bad { get { return Theme.Tone(Color.FromArgb(229, 83, 75)); } }

        // "⚠ 말" 처럼 앞에 붙은 상태 그림글자를 색 점으로 바꿔요. 그림글자가 없으면 false(점 없음)
        static readonly string[] Good = { "🟢", "👀", "🔍", "⏳", "✅" };
        static readonly string[] Careful = { "⚠", "🤔", "🙋", "🧯", "⏸", "🔒", "⏱", "🔔", "↩", "🙈", "🧪" };
        static readonly string[] Stopped = { "⛔" };
        static readonly string[] Off = { "⚪", "⏹", "○" };
        public static bool Split(string text, out string rest, out Color dot)
        {
            rest = text ?? ""; dot = Theme.Sub;
            var groups = new[] { Good, Careful, Stopped, Off };
            for (int g = 0; g < groups.Length; g++)
                foreach (string mark in groups[g])
                {
                    if (!rest.StartsWith(mark, StringComparison.Ordinal)) continue;
                    rest = rest.Substring(mark.Length).TrimStart('️', ' ');
                    dot = g == 0 ? Ok : g == 1 ? Warn : g == 2 ? Bad : rest.Contains("쉬어요") ? Warn : Theme.Sub;
                    return true;
                }
            return false;
        }
    }

    // 둥근 테두리 단추. 주 = 청록 바탕 · 위험 = 빨강 글자만 · 보통 = 카드 바탕
    internal sealed class FamilyButton : Button
    {
        readonly FamilyKind kind;
        bool hover, down;

        internal FamilyButton(string text, FamilyKind kind)
        {
            this.kind = kind;
            Text = text; AccessibleName = text;
            Font = kind == FamilyKind.Primary ? Theme.Bold(10f) : Theme.Font(10f);
            BackColor = kind == FamilyKind.Primary ? Theme.Accent : Family.Card;
            ForeColor = kind == FamilyKind.Primary ? Color.White : kind == FamilyKind.Danger ? Family.Bad : Theme.Ink;
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0; Cursor = Cursors.Hand;
            Size = new Size(Math.Max(34, TextRenderer.MeasureText(text, Font).Width + 20), Math.Max(32, Font.Height + 12));
            Margin = new Padding(0, 0, 6, 0);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Soft.Keep(this);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PhoneUi.Look.ParentBack(this));
            bool high = SystemInformation.HighContrast;
            Color fill = high ? SystemColors.Control : BackColor;
            Color ink = high ? (Enabled ? SystemColors.ControlText : SystemColors.GrayText) : Enabled ? ForeColor : PhoneUi.Look.Mix(Theme.Sub, Family.Card, 0.2);
            if (!high && Enabled && (hover || down)) fill = PhoneUi.Look.Mix(fill, kind == FamilyKind.Primary ? Color.Black : Theme.Ink, down ? 0.16 : 0.08);
            if (!high && !Enabled) fill = Family.Card;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            PhoneUi.Look.FillRound(g, fill, rect, 6);
            bool focus = Focused && ShowFocusCues;
            if (focus) PhoneUi.Look.DrawRound(g, kind == FamilyKind.Primary ? Color.White : Theme.AccentText, 2f, rect, 6);
            else if (kind != FamilyKind.Primary || !Enabled) PhoneUi.Look.DrawRound(g, Theme.Line, 1f, rect, 6);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // 머리줄: 제목(굵게) + 설명(흐린 작은 글) + 아래 선. 설명이 길면 줄을 바꾸고 높이를 맞춰요
    internal sealed class FamilyHead : Panel
    {
        readonly Label title, desc;

        internal FamilyHead(string titleText, string descText)
        {
            Dock = DockStyle.Top; Height = 62; BackColor = Theme.Back;
            title = new Label { Text = titleText, AutoSize = true, Font = Theme.Bold(12.5f), ForeColor = Theme.Ink, Location = new Point(16, 10), UseMnemonic = false };
            desc = new Label { Text = descText, AutoSize = true, Font = Theme.Font(9f), ForeColor = Theme.Sub, UseMnemonic = false };
            Controls.Add(title); Controls.Add(desc);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (desc == null || Width < 60) return;
            title.MaximumSize = new Size(Width - 32, 0);
            desc.MaximumSize = new Size(Width - 32, 0);
            desc.Location = new Point(16, title.Bottom + 3);
            int need = desc.Bottom + 10;
            if (Height != need) Height = need;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, Height - 1, Width, Height - 1);
        }
    }

    // 본문 카드: 위쪽에 굵은 제목, 오른쪽에 작은 요약. 안에 넣는 것은 제목 아래에 붙어요
    internal sealed class FamilyCard : Panel
    {
        internal readonly StatusLabel Info;
        readonly Label title;

        internal FamilyCard(string titleText)
        {
            BackColor = Family.Card;
            title = new Label { Text = titleText, AutoSize = true, Font = Theme.Bold(10.5f), ForeColor = Theme.Ink, Location = new Point(12, 9), UseMnemonic = false };
            Padding = new Padding(12, Math.Max(36, title.PreferredHeight + 17), 12, 10);
            Info = new StatusLabel { Font = Theme.Font(9f), ForeColor = Theme.Sub, TextAlign = ContentAlignment.MiddleRight,
                Size = new Size(240, title.PreferredHeight + 4), Location = new Point(12, 8) };
            Controls.Add(title); Controls.Add(Info);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (Info != null) Info.Left = Math.Max(title.Right + 8, ClientSize.Width - Info.Width - 12);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(PhoneUi.Look.ParentBack(this));
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            PhoneUi.Look.FillRound(e.Graphics, BackColor, rect, 8);
            PhoneUi.Look.DrawRound(e.Graphics, Theme.Line, 1f, rect, 8);
        }
    }

    // 상태 글: 앞의 그림글자는 색 점으로 그려요(글 자체는 그대로라 읽는 코드는 안 바뀜)
    internal sealed class StatusLabel : Label
    {
        internal StatusLabel()
        {
            UseMnemonic = false;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnTextChanged(EventArgs e) { base.OnTextChanged(e); Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PhoneUi.Look.ParentBack(this));
            if (Text.Length == 0) return;
            const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl | TextFormatFlags.EndEllipsis;
            string[] lines = Text.Split('\n');
            var rest = new string[lines.Length]; var dots = new Color?[lines.Length]; var heights = new int[lines.Length];
            int total = 0, width = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                Color dot;
                if (Family.Split(lines[i], out rest[i], out dot)) dots[i] = dot;
                Size size = TextRenderer.MeasureText(g, rest[i], Font, new Size(Math.Max(10, Width - (dots[i] == null ? 0 : 16)), int.MaxValue), flags);
                heights[i] = size.Height; total += size.Height;
                width = Math.Max(width, size.Width + (dots[i] == null ? 0 : 16));
            }
            bool right = TextAlign == ContentAlignment.MiddleRight;
            int x = right ? Math.Max(0, Width - width - 2) : 0;
            int y = TextAlign == ContentAlignment.TopLeft ? 0 : Math.Max(0, (Height - total) / 2);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            for (int i = 0; i < lines.Length; i++)
            {
                int indent = 0;
                if (dots[i] != null)
                {
                    using (var b = new SolidBrush(dots[i].Value)) g.FillEllipse(b, x + 2, y + (Font.Height - 8) / 2f, 8, 8);
                    indent = 16;
                }
                TextRenderer.DrawText(g, rest[i], Font, new Rectangle(x + indent, y, Width - x - indent, Math.Max(0, Math.Min(heights[i], Height - y))), ForeColor, flags);
                y += heights[i];
            }
        }
    }

    // 아래 단추줄: 위 선 · 왼쪽 보조 글 · 오른쪽 단추(주 단추가 오른쪽 끝)
    internal sealed class FamilyFoot : Panel
    {
        internal readonly StatusLabel Status;
        internal readonly FlowLayoutPanel Buttons;

        internal FamilyFoot()
        {
            Dock = DockStyle.Bottom; Height = 62; BackColor = Theme.Back; Padding = new Padding(16, 6, 16, 6);
            Status = new StatusLabel { Dock = DockStyle.Fill, Font = Theme.Font(9f), ForeColor = Theme.Sub, TextAlign = ContentAlignment.MiddleLeft };
            Buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(8, 9, 0, 0) };
            Controls.Add(Status); Controls.Add(Buttons);
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);
        }

        internal FamilyButton Add(string text, FamilyKind kind, Action click)
        {
            var b = new FamilyButton(text, kind) { Margin = new Padding(8, 0, 0, 0) };
            if (click != null) b.Click += delegate { click(); };
            Buttons.Controls.Add(b);
            if (kind == FamilyKind.Primary) Buttons.Controls.SetChildIndex(b, 0);   // 주 단추는 늘 오른쪽 끝
            return b;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }

    // 오른쪽 클릭 메뉴를 카드 색으로: 바탕 카드 · 고른 줄 입력칸 색 · 구분선 · 단축키는 흐린 글
    internal sealed class FamilyMenuRenderer : ToolStripProfessionalRenderer
    {
        internal FamilyMenuRenderer() { RoundedEdges = false; }

        static void Fill(Graphics g, Color c, Rectangle r) { using (var b = new SolidBrush(c)) g.FillRectangle(b, r); }

        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            if (e.ToolStrip is ToolStripDropDown) Fill(e.Graphics, Family.Card, e.AffectedBounds);
            else base.OnRenderToolStripBackground(e);
        }
        protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            if (!(e.ToolStrip is ToolStripDropDown)) { base.OnRenderToolStripBorder(e); return; }
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawRectangle(pen, 0, 0, e.ToolStrip.Width - 1, e.ToolStrip.Height - 1);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            var bounds = new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height);
            Fill(e.Graphics, e.Item.Selected && e.Item.Enabled ? Family.Pick : Family.Card, bounds);
        }
        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 8, e.Item.Height / 2, e.Item.Width - 8, e.Item.Height / 2);
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            var menu = e.Item as ToolStripMenuItem;
            bool key = menu != null && !string.IsNullOrEmpty(menu.ShortcutKeyDisplayString) && e.Text == menu.ShortcutKeyDisplayString;
            Color ink = !e.Item.Enabled ? PhoneUi.Look.Mix(Theme.Sub, Family.Card, 0.25) : key ? Theme.Sub : Theme.Ink;
            TextRenderer.DrawText(e.Graphics, e.Text, e.TextFont, e.TextRectangle, ink, e.TextFormat);
        }
        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Theme.Sub; base.OnRenderArrow(e); }
        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            TextRenderer.DrawText(e.Graphics, "✓", e.Item.Font, e.ImageRectangle, Theme.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    // ⋯ 더보기 > 글 넣기: 적은 글을 고른 동작 앞·뒤, 또는 목록 맨 끝에 넣어요
    internal sealed class InsertTextForm : WorkToolForm
    {
        static string last = "";

        internal InsertTextForm(Action<string, int> insert)
            : base("글 넣기", 210, "적은 글을 '글자 입력' 동작으로 넣어요. 앞·뒤는 고른 줄 기준이에요.", "넣을 글")
        {
            var word = new TextBox { Text = last };
            AddField("넣을 글", word);
            word.AccessibleName = "넣을 단어 또는 문장";
            word.TextChanged += delegate { last = word.Text; };
            AddAction("뒤에 넣기", 88, delegate { insert(word.Text, 1); }, false);
            AddAction("앞에 넣기", 88, delegate { insert(word.Text, -1); }, false);
            AddAction("끝에 넣기", 88, delegate { insert(word.Text, 0); }, true);
        }
    }
}
