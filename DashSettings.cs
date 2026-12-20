// 척항 대시보드 설정 보기: 8묶음 + [간단히/자세히] + 오른쪽 도움 칸(그림 포함) · [저장]/[취소]
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    // 간단히 / 자세히 고르는 두 칸짜리 알약
    internal sealed class DashSegment : Control
    {
        internal string[] Names = { "간단히", "자세히" };
        internal int Value;
        internal event Action Changed;
        internal DashSegment()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Font = Theme.Bold(10f); Cursor = Cursors.Hand; TabStop = true;
            Size = new Size(DashPal.S(170), DashPal.S(34)); AccessibleName = "설정 보기 방식 (간단히 · 자세히)";
        }
        protected override void OnMouseDown(MouseEventArgs e) { Set(e.X < Width / 2 ? 0 : 1); base.OnMouseDown(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left) Set(0); else if (e.KeyCode == Keys.Right) Set(1); else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) Set(1 - Value);
            base.OnKeyDown(e);
        }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        void Set(int v) { if (v == Value) return; Value = v; Invalidate(); if (Changed != null) Changed(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PhoneUi.Look.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            PhoneUi.Look.FillRound(g, DashPal.Card, r, Height / 2f);
            PhoneUi.Look.DrawRound(g, DashPal.Line, 1f, r, Height / 2f);
            float half = Width / 2f;
            RectangleF sel = new RectangleF(Value * half + 3, 3, half - 6, Height - 6);
            PhoneUi.Look.FillRound(g, DashPal.Accent, sel, sel.Height / 2f);
            for (int i = 0; i < 2; i++)
                TextRenderer.DrawText(g, Names[i], Font, new Rectangle((int)(i * half), 0, (int)half, Height), i == Value ? DashPal.OnAccent : DashPal.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            if (Focused && ShowFocusCues) PhoneUi.Look.DrawRound(g, DashPal.AccentInk, 1.5f, new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f), Height / 2f);
        }
    }

    // 도움 칸의 간단한 그림(화면 모양을 도형으로 그려서 어떤 설정인지 보여 줘요)
    internal sealed class DashIllustration : Control
    {
        internal string Kind = "start";
        internal DashIllustration() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); AccessibleName = "설명 그림"; AccessibleRole = AccessibleRole.Graphic; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PhoneUi.Look.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF box = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            PhoneUi.Look.FillRound(g, DashPal.Card2, box, DashPal.S(10));
            PhoneUi.Look.DrawRound(g, DashPal.Line, 1f, box, DashPal.S(10));
            int m = DashPal.S(14);
            Rectangle win = new Rectangle(m, m, Width - m * 2, Height - m * 2);
            using (Pen p = new Pen(DashPal.Line, 1.5f)) g.DrawRectangle(p, win);
            using (SolidBrush b = new SolidBrush(DashPal.Line)) g.FillRectangle(b, win.X + 1, win.Y + 1, win.Width - 1, DashPal.S(12));
            Color acc = DashPal.Accent;
            using (SolidBrush ab = new SolidBrush(acc))
            using (SolidBrush sb = new SolidBrush(DashPal.Line))
            using (Pen ap = new Pen(acc, 2f))
            {
                int x = win.X + DashPal.S(12), y = win.Y + DashPal.S(24), w = win.Width - DashPal.S(24);
                switch (Kind)
                {
                    case "macro":   // 재생 막대 + 사람 손
                        g.FillRectangle(sb, x, y, w, DashPal.S(10)); g.FillRectangle(ab, x, y, w * 2 / 3, DashPal.S(10));
                        g.FillEllipse(ab, x + w / 2, y + DashPal.S(30), DashPal.S(18), DashPal.S(18));
                        g.DrawEllipse(ap, x + w / 2 - DashPal.S(6), y + DashPal.S(24), DashPal.S(30), DashPal.S(30));
                        break;
                    case "screen":  // 화면 + 점선 고르기 네모
                        using (Pen dp = new Pen(acc, 2f) { DashStyle = DashStyle.Dash }) g.DrawRectangle(dp, x + w / 6, y + DashPal.S(6), w * 2 / 3, DashPal.S(50));
                        g.FillRectangle(sb, x + w / 6 + DashPal.S(10), y + DashPal.S(18), w / 3, DashPal.S(6));
                        g.FillRectangle(sb, x + w / 6 + DashPal.S(10), y + DashPal.S(32), w / 2, DashPal.S(6));
                        break;
                    case "clip":    // 쌓인 종이
                        for (int i = 2; i >= 0; i--) { Rectangle r = new Rectangle(x + i * DashPal.S(12), y + i * DashPal.S(10), w * 2 / 3, DashPal.S(36)); g.FillRectangle(i == 0 ? ab : sb, r); }
                        break;
                    case "wheel":   // 동그란 바퀴
                        {
                            int d = Math.Min(win.Height - DashPal.S(40), w / 2); int cx = x + w / 2 - d / 2, cy = y + DashPal.S(4);
                            g.DrawEllipse(ap, cx, cy, d, d); g.DrawEllipse(ap, cx + d / 3, cy + d / 3, d / 3, d / 3);
                            for (int i = 0; i < 6; i++) { double a = i * Math.PI / 3; g.FillEllipse(ab, (float)(cx + d / 2 + Math.Cos(a) * d / 2.7) - 4, (float)(cy + d / 2 + Math.Sin(a) * d / 2.7) - 4, 8, 8); }
                            break;
                        }
                    case "keys":    // 키캡 세 개
                        for (int i = 0; i < 3; i++) { Rectangle r = new Rectangle(x + i * (DashPal.S(48) + DashPal.S(8)), y + DashPal.S(14), DashPal.S(48), DashPal.S(40)); using (GraphicsPath gp = PhoneUi.Look.Round(r, 6)) { g.FillPath(i == 2 ? ab : sb, gp); } }
                        break;
                    case "backup":  // 서류철 + 되돌림 화살표
                        g.FillRectangle(sb, x, y + DashPal.S(10), w / 2, DashPal.S(44)); g.FillRectangle(ab, x, y + DashPal.S(10), w / 2, DashPal.S(10));
                        g.DrawArc(ap, x + w / 2 + DashPal.S(14), y + DashPal.S(10), DashPal.S(44), DashPal.S(44), 200, 260);
                        break;
                    case "look":    // 밝고 어두운 두 칸
                        g.FillRectangle(sb, x, y, w / 2 - 4, DashPal.S(56)); g.FillRectangle(ab, x + w / 2 + 4, y, w / 2 - 4, DashPal.S(56));
                        break;
                    default:        // 시작 · 알림: 종 모양 동그라미 + 막대
                        g.FillEllipse(ab, x, y + DashPal.S(4), DashPal.S(34), DashPal.S(34));
                        g.FillRectangle(sb, x + DashPal.S(46), y + DashPal.S(8), w - DashPal.S(46), DashPal.S(8));
                        g.FillRectangle(sb, x + DashPal.S(46), y + DashPal.S(26), w * 2 / 3, DashPal.S(8));
                        break;
                }
            }
        }
    }

    // 고르기 메뉴 색(어두운 바탕에서도 글자가 보이게)
    internal sealed class DashMenuColors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return DashPal.Card2; } }
        public override Color ImageMarginGradientBegin { get { return DashPal.Card2; } }
        public override Color ImageMarginGradientMiddle { get { return DashPal.Card2; } }
        public override Color ImageMarginGradientEnd { get { return DashPal.Card2; } }
        public override Color MenuBorder { get { return DashPal.Line; } }
        public override Color MenuItemBorder { get { return DashPal.Accent; } }
        public override Color MenuItemSelected { get { return DashPal.AccentSoft; } }
        public override Color MenuItemSelectedGradientBegin { get { return DashPal.AccentSoft; } }
        public override Color MenuItemSelectedGradientEnd { get { return DashPal.AccentSoft; } }
        public override Color SeparatorDark { get { return DashPal.Line; } }
    }

    // ───────────── 설정 보기 ─────────────
    internal sealed class DashSettingsView : DashPage
    {
        internal enum Kind { Check, Choice, Action }
        internal sealed class Item
        {
            internal string Label, Help, Key, Def, Illust;
            internal Kind Kind;
            internal string[] Options;
            internal bool Detail;
            internal Action Act;
            internal string ActText;
        }
        internal sealed class Group
        {
            internal string Name, Glyph, Blurb, Illust;
            internal List<Item> Items = new List<Item>();
        }

        internal List<Group> Groups { get { if (groups == null) groups = BuildGroups(); return groups; } }
        List<Group> groups;
        int sel;
        bool detail { get { return Store.GetBool("대시보드.설정자세히", false); } }
        SettingsDraft draft;
        string help = "", helpTitle = "", helpIllust = "start";
        readonly List<Action> refreshers = new List<Action>();
        DashButton save, cancel;
        Label dirtyNote;

        internal DashSettingsView(DashShell shell) : base(shell) { }

        List<Group> BuildGroups()
        {
            MainForm o = Owner;
            Func<string, string, string, string, Item> chk = delegate(string label, string key, string def, string help) { return new Item { Kind = Kind.Check, Label = label, Key = key, Def = def, Help = help }; };
            var list = new List<Group>();

            var g1 = new Group { Name = "시작 · 알림", Glyph = "alarms", Blurb = "켤 때와 알림이 어떻게 보일지 정해요", Illust = "start" };
            g1.Items.Add(chk("켤 때 마지막에 쓴 화면 바로 열기", "마지막화면열기", "1", "끄면 켤 때 항상 홈부터 보여요."));
            g1.Items.Add(new Item { Kind = Kind.Choice, Label = "알림 소리", Key = "소리.알림", Def = "별표", Options = Sounds.Names, Help = "알림이 뜰 때 나는 소리예요. '끄기'를 고르면 조용해요." });
            g1.Items.Add(chk("트레이 메뉴 맨 위에 자주 쓰는 기능 3개", "트레이자주쓰는", "1", "단축키로 많이 쓴 기능이 ★로 맨 위에 와요."));
            g1.Items.Add(chk("매크로 도는 동안 알림 잠깐 쉬기", "매크로중부가쉬기", "1", "알림 창이 매크로 클릭을 가로채지 않게 해요."));
            g1.Items.Add(new Item { Kind = Kind.Action, Label = "화면 위젯 설정 (미니 알약 바 · 숨김 서랍)", ActText = "위젯 설정", Act = delegate { o.DashOpenWidgetSettings(); }, Help = "화면 구석에 작게 떠 있는 미니 알약 바나 화면 끝 숨김 서랍을 켜고 항목·위치를 정해요." });
            g1.Items.Add(chk("일일 단축키 사용 기록 남기기", "일일사용기록", "1", "하루에 단축키를 몇 번 썼는지만 세어요. 내용은 남기지 않아요.") );
            g1.Items[g1.Items.Count - 1].Detail = true;
            list.Add(g1);

            var g2 = new Group { Name = "매크로 통제", Glyph = "macro", Blurb = "내 손과 매크로가 부딪히지 않게 해요", Illust = "macro" };
            g2.Items.Add(chk("사람 우선 켜기", "매크로사람우선", "1", "내가 마우스·키보드를 움직이는 동안은 기다렸다가, 1.5초 쉬면 이어서 해요."));
            g2.Items.Add(chk("실행 전 동작 목록을 3초 보여 주기", "매크로미리보기", "0", "매크로가 뭘 할지 미리 보고 Esc로 멈출 수 있어요."));
            g2.Items.Add(chk("한 단계씩 실행", "매크로단계실행", "0", "단축키를 누를 때마다 한 동작씩 해요. 처음 만든 매크로를 확인할 때 좋아요."));
            g2.Items.Add(chk("앱 이름을 정한 매크로: 그 창이 없으면 멈추기", "매크로창없으면멈춤", "1", "엉뚱한 창에 클릭이 가지 않게 시작할 때와 누르기 직전에 확인해요."));
            g2.Items.Add(new Item { Kind = Kind.Action, Label = "매크로를 몇 분 뒤·정한 시각에 시작하고 멈추기", ActText = "예약하기", Act = delegate { o.DashOpenPlan(); }, Help = "언제 쓰나요: 자리를 비운 사이에 매크로를 돌리고, 정한 때에 저절로 멈추게 하고 싶을 때요.\n어떻게 쓰나요: [예약하기]를 눌러 매크로를 고르고, 시작과 멈춤을 '몇 분 뒤' 또는 '정한 시각'으로 정해요. 남은 시간은 작은 안내 창에서 보여 줘요." });
            g2.Items.Add(new Item { Kind = Kind.Action, Label = "왼쪽 누름+뗌을 클릭 한 줄로 합치기", ActText = "설정 열기", Act = delegate { o.DashOpenSettings(SettingsGroup.Macro); }, Help = "언제 쓰나요: 녹화한 동작 목록이 '누름'·'뗌' 두 줄씩이라 길고 보기 어려울 때요.\n어떻게 쓰나요: [설정 열기] → 매크로 → '녹화할 때 보이는 것' 아래 켜기 칸을 켜고 [저장]해요. 새로 녹화하면 클릭 한 줄로 저장되고, 이미 만든 매크로도 바꿀지 물어봐요. 끌기·길게 누르기·오른쪽 클릭은 그대로예요." });
            g2.Items.Add(new Item { Kind = Kind.Choice, Label = "매크로 끝 소리", Key = "소리.매크로끝", Def = "끄기", Options = Sounds.Names, Help = "매크로가 끝났을 때 나는 소리예요.", Detail = true });
            g2.Items.Add(new Item { Kind = Kind.Action, Label = "매크로 더 자세히 설정", ActText = "설정 열기", Act = delegate { o.DashOpenSettings(SettingsGroup.Macro); }, Help = "매크로 이름·반복·예약 같은 자세한 설정은 기존 설정 창에서 해요.", Detail = true });
            list.Add(g2);

            var g3 = new Group { Name = "화면 효과", Glyph = "effects", Blurb = "움직임·시각 연출 4종과 색을 골라요", Illust = "look" };
            g3.Items.Add(chk("최적화 모드 (가장 빠르게)", Motion.LightKey, "0", "언제 쓰나요: 척척이 느리거나 버벅거릴 때, 컴퓨터가 느릴 때, 매크로를 가장 빠르게 돌리고 싶을 때요.\n어떻게 쓰나요: 켜고 [저장]을 누르면 장식용 움직임·카드 들림·물결·화면 연출 4종이 한꺼번에 멈추고 화면이 바로바로 바뀌어요. 기능은 그대로예요. 끄면 원래대로 돌아와요."));
            g3.Items.Add(chk("창 크기 고정", MainForm.FixedWindowKey, "0", "언제 쓰나요: 척척 창이 자꾸 커지거나 줄어들어 화면이 흐트러질 때요.\n어떻게 쓰나요: 켜면 창 가장자리를 끌거나 제목줄을 두 번 눌러도 크기가 바뀌지 않아요. 끄면 다시 마음대로 키울 수 있어요."));
            g3.Items.Add(chk("모든 움직임 쓰기", "움직임.전체", "1", "끄면 모든 움직임이 멈추고 바로 바뀌어요. (화면 효과 메뉴의 '움직임 줄이기'와 같은 설정이에요)"));
            g3.Items.Add(chk("대시보드 효과 4종", "움직임.dash", "1", "스위치 탄성 · 카드 들림 · 버튼 물결 · 메뉴 막대가 한 번 움직여요."));
            g3.Items.Add(chk("OCR 레이저 스캔 바", VisualFx.KeyOcrLaser, "1", "글자 뽑기를 할 때 고른 곳 위로 스캔선이 훑고 지나가요. 읽는 중이라는 걸 눈으로 알 수 있어요."));
            g3.Items.Add(chk("다이나믹 아일랜드식 알약 알림", VisualFx.KeyIslandToast, "0", "화면 위쪽 가운데에 둥근 알약 모양으로 짧은 알림을 띄워요."));
            g3.Items.Add(chk("캡처 직후 미니 썸네일 카드", VisualFx.KeyCaptureCard, "0", "캡처한 직후 오른쪽 아래에 작은 미리보기 카드를 띄워요."));
            g3.Items[g3.Items.Count - 1].Detail = true;
            g3.Items.Add(chk("매크로 실행 중 화면 테두리 네온", VisualFx.KeyMacroNeon, "0", "매크로가 도는 동안 화면 가장자리에 은은한 테두리와 클릭 물결을 보여요."));
            g3.Items[g3.Items.Count - 1].Detail = true;
            g3.Items.Add(new Item { Kind = Kind.Choice, Label = "빠르기", Key = "움직임.빠르기", Def = "보통", Options = Motion.Speeds, Help = "움직임이 빠를지 느릴지 골라요." });
            g3.Items.Add(new Item { Kind = Kind.Choice, Label = "화면 모드", Key = "화면.모드", Def = Theme.DefaultMode, Options = Theme.ModeNames, Help = "밝게 · 어둡게 · Windows 설정 따라. [저장]하면 바로 바뀌어요.", Detail = true });
            g3.Items.Add(new Item { Kind = Kind.Choice, Label = "대표 색", Key = "화면.색", Def = Theme.DefaultColor, Options = PhoneUi.Look.ColorNames, Help = "버튼·스위치·고른 칸 색이에요. 에메랄드가 기본이에요.", Detail = true });
            g3.Items.Add(new Item { Kind = Kind.Action, Label = "움직임 하나씩 고르기", ActText = "설정 열기", Act = delegate { o.DashOpenSettings(SettingsGroup.Look); }, Help = "카드·알림·매크로 막대 같은 다른 움직임은 기존 설정 창에서 하나씩 끄고 켜요.", Detail = true });
            list.Add(g3);

            var g4 = new Group { Name = "캡처 · 글자 뽑기", Glyph = "capture", Blurb = "화면을 찍을 때의 모양과 저장을 정해요", Illust = "screen" };
            g4.Items.Add(new Item { Kind = Kind.Action, Label = "계약서·견적서 인식 항목", ActText = "항목 정하기", Act = DocumentCards.Configure, Help = "캡처에서 8번 문서 인식을 고르면 지정한 이름과 값을 읽어 명함함에 저장해요." });
            g4.Items.Add(new Item { Kind = Kind.Action, Label = "명함함", ActText = "열기", Act = DocumentCards.Open, Help = "이 PC에 저장한 계약서·견적서 항목을 봐요." });
            g4.Items.Add(chk("찍은 뒤 작은 미리보기 보여 주기", "캡처미리보기", "1", "찍자마자 오른쪽 아래에 작은 그림이 떠요."));
            g4.Items.Add(chk("'저장 + 복사'로 찍을 때 파일로도 저장하기", "캡처파일저장", "1", "끄면 복사만 해요. Ctrl+V로 붙여 넣을 수 있어요."));
            g4.Items.Add(chk("캡처 뒤 편집 창 열기", "캡처뒤편집", "0", "빨간 네모·화살표·순서 번호를 그려 넣고 싶을 때 켜요."));
            g4.Items.Add(chk("찍을 곳을 고를 때 십자선 보여 주기", "캡처십자선", "1", "찍을 범위를 맞추기 쉽게 마우스에 가로·세로 선을 보여요."));
            g4.Items.Add(chk("글자 뽑을 때 방식·영역 알려 주기", "글씨뽑기방식안내", "1", "글자를 뽑는 동안 방식·영역을, 끝나면 뽑은 방식 한 줄을 알림에 같이 보여 줘요."));
            g4.Items.Add(chk("글자 뽑기: 클릭만 하면 창을 알아서 고르기", "글씨뽑기자동범위", "0", "글자 뽑기 화면에서 끌지 않고 한 번 클릭하면 마우스 아래 창이 자동으로 골라져 바로 읽어요."));
            g4.Items.Add(new Item { Kind = Kind.Choice, Label = "캡처 소리", Key = "소리.캡처", Def = "끄기", Options = Sounds.Names, Help = "찍을 때 나는 소리예요.", Detail = true });
            g4.Items.Add(new Item { Kind = Kind.Choice, Label = "움직임 녹화 최대 길이(초)", Key = "캡처.녹화초", Def = "10", Options = new string[] { "3", "5", "10" }, Help = "움직이는 그림(GIF)으로 녹화할 때 최대 몇 초까지 찍을지 정해요.", Detail = true });
            g4.Items.Add(new Item { Kind = Kind.Action, Label = "캡처 더 자세히 설정", ActText = "설정 열기", Act = delegate { o.DashOpenSettings(SettingsGroup.Screen); }, Help = "저장 폴더·파일 이름 같은 자세한 설정은 기존 설정 창에서 해요.", Detail = true });
            list.Add(g4);

            var g5 = new Group { Name = "클립보드", Glyph = "clipboard", Blurb = "복사 기록을 어떻게 다룰지 정해요", Illust = "clip" };
            g5.Items.Add(chk("복사 기록 모아 두기", SmartClipboard.RecordKey, "0", "켜면 복사한 글을 이 PC 안에 모아 여러 개를 골라 붙여요. 암호처럼 보이는 글은 남기지 않아요. 끄면 모아 둔 기록도 지워요."));
            g5.Items.Add(chk("문장 넣은 뒤 원래 복사한 글자 되살리기", "클립보드되돌리기", "1", "문장을 붙여 넣느라 바뀐 복사 내용을 원래대로 돌려놔요."));
            g5.Items.Add(new Item { Kind = Kind.Action, Label = "클립보드 열기", ActText = "열기", Act = delegate { o.DashOpenClipboard(); }, Help = "모아 둔 복사 기록을 보고 골라 붙여요." });
            list.Add(g5);

            var g6 = new Group { Name = "퀵 휠 · 압정", Glyph = "wheel", Blurb = "원형 퀵 휠과 화면 고정을 켜고 꺼요", Illust = "wheel" };
            g6.Items.Add(chk("원형 퀵 휠 쓰기", "기능.wheel", "1", "단축키를 누르면 마우스 둘레에 자주 쓰는 기능이 동그랗게 떠요."));
            g6.Items.Add(chk("압정 고정 쓰기", "기능.pin", "1", "찍은 그림이나 창을 화면 맨 위에 고정해요."));
            g6.Items.Add(new Item { Kind = Kind.Action, Label = "퀵 휠 즐겨찾기 고치기", ActText = "설정 열기", Act = delegate { o.DashOpenGeneral(); }, Help = "퀵 휠에 어떤 기능을 넣을지는 기존 설정 창 '일반'에서 골라요.", Detail = true });
            list.Add(g6);

            var g7 = new Group { Name = "단축키", Glyph = "keys", Blurb = "키 모양과 겹침을 확인해요", Illust = "keys" };
            g7.Items.Add(new Item { Kind = Kind.Action, Label = "단축키 모음 보기", ActText = "열기", Act = delegate { Shell.ShowPage(DashShell.PKeys); }, Help = "모든 단축키와 겹치거나 안 잡힌 키를 한눈에 봐요." });
            g7.Items.Add(new Item { Kind = Kind.Action, Label = "단축키 바꾸기", ActText = "설정 열기", Act = delegate { o.DashOpenKeys(); }, Help = "키를 직접 눌러 새 단축키를 정해요. 겹치면 알려 줘요." });
            list.Add(g7);

            var g8 = new Group { Name = "백업 · 되돌리기", Glyph = "backup", Blurb = "설정이 사라지지 않게 지켜요", Illust = "backup" };
            g8.Items.Add(chk("설정·문장·매크로 자동 보관", "자동보관", "1", "저장할 때마다, 켜진 날 하루 한 번씩 설정 폴더의 '자동보관'에 남겨요."));
            g8.Items.Add(new Item { Kind = Kind.Action, Label = "백업·되돌리기 열기", ActText = "설정 열기", Act = delegate { o.DashOpenGeneral(); }, Help = "백업 만들기와 예전 상태로 되돌리기는 기존 설정 창 '일반'에서 해요." });
            list.Add(g8);
            return list;
        }

        // 찾기에서 이 항목으로 오기
        internal void Go(Group g, Item it)
        {
            sel = Groups.IndexOf(g);
            if (it.Detail && !detail) SettingsDraft.Outside(delegate { Store.SetBool("대시보드.설정자세히", true); });
            helpTitle = it.Label; help = it.Help ?? ""; helpIllust = g.Illust;
            Rebuild();
        }

        public override void Shown()
        {
            if (draft == null) { draft = new SettingsDraft(); draft.Reverted = delegate(ICollection<string> keys) { Owner.DashReapply(keys); Rebuild(); }; }
            Rebuild();
        }

        internal void RefreshKeys() { }

        bool Dirty { get { return draft != null && draft.Dirty; } }

        void Commit()
        {
            if (draft == null) return;
            draft.Keep();
            Owner.DashSmartClipFlush();
            Owner.DashReapply(new string[] { "기능.", "화면.", "움직임.", "소리." });
            Toast.Show("설정을 저장했어요.");
            draft.Close(); draft = new SettingsDraft(); draft.Reverted = delegate(ICollection<string> keys) { Owner.DashReapply(keys); Rebuild(); };
            Shell.RefreshAll();
            Rebuild();
        }
        void Revert()
        {
            if (draft == null) return;
            draft.Undo();
            draft.Close(); draft = new SettingsDraft(); draft.Reverted = delegate(ICollection<string> keys) { Owner.DashReapply(keys); Rebuild(); };
            Toast.Show("바꾼 것을 되돌렸어요.");
            Shell.RefreshAll();
            Rebuild();
        }
        // 다른 화면으로 갈 때 저장 안 한 게 있으면 묻기
        internal bool Settle()
        {
            if (!Dirty) return true;
            DialogResult r = MessageBox.Show(Owner, "바꾼 설정을 저장할까요?", "설정", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
            if (r == DialogResult.Cancel) return false;
            if (r == DialogResult.Yes) Commit(); else Revert();
            return true;
        }

        protected override int Build(int w)
        {
            if (draft == null) { draft = new SettingsDraft(); draft.Reverted = delegate(ICollection<string> keys) { Owner.DashReapply(keys); Rebuild(); }; }
            refreshers.Clear();
            int pad = Pad;
            bool panel = Shell.Wide;
            int helpW = panel ? DashPal.S(320) : 0;
            int cw = w - pad * 2 - (panel ? helpW + DashPal.S(20) : 0);
            int y = DashPal.S(24);
            Lbl(Body, "설정", Theme.Bold(18f), DashPal.Ink, pad, y, DashPal.S(200), DashPal.S(34));
            var seg = new DashSegment { Value = detail ? 1 : 0, Location = new Point(pad + cw - DashPal.S(170), y) };
            seg.Changed += delegate { SettingsDraft.Outside(delegate { Store.SetBool("대시보드.설정자세히", seg.Value == 1); }); Rebuild(); };
            Body.Controls.Add(seg);
            y += DashPal.S(36);
            Label sub = Para(Body, "바꾸면 화면에는 바로 보이고, [저장]을 눌러야 남아요. [취소]하면 처음 값으로 돌아가요.", Theme.Font(10f), DashPal.Sub, pad, y, cw);
            y += sub.Height + DashPal.S(14);

            // 묶음 고르기
            int x = pad, rowH = DashPal.S(44);
            for (int i = 0; i < Groups.Count; i++)
            {
                int gi = i;
                var chip = new DashChip(Groups[i].Glyph, Groups[i].Name) { Checkable = true, Checked = i == sel, ShowCheck = false };
                chip.Width = TextRenderer.MeasureText(Groups[i].Name, chip.Font).Width + DashPal.S(50);
                if (x + chip.Width > pad + cw && x > pad) { x = pad; y += rowH; }
                chip.Location = new Point(x, y); x += chip.Width + DashPal.S(10);
                chip.Click += delegate { sel = gi; Group gg = Groups[gi]; helpTitle = gg.Name; help = gg.Blurb; helpIllust = gg.Illust; Rebuild(); };
                Body.Controls.Add(chip);
            }
            y += rowH + DashPal.S(6);

            Group cur = Groups[Math.Min(sel, Groups.Count - 1)];
            if (helpTitle.Length == 0 || helpIllust != cur.Illust) { helpTitle = cur.Name; help = cur.Blurb; helpIllust = cur.Illust; }
            var card = new DashCard();
            Body.Controls.Add(card);
            int p = DashPal.S(18), cy = p;
            Lbl(card, cur.Name, Theme.Bold(12.5f), DashPal.Ink, p, cy, cw - p * 2, DashPal.S(26));
            Lbl(card, cur.Blurb, Theme.Font(10f), DashPal.Sub, p, cy + DashPal.S(26), cw - p * 2, DashPal.S(22));
            cy += DashPal.S(62);
            int shown = 0;
            foreach (Item it in cur.Items)
            {
                if (it.Detail && !detail) continue;
                shown++;
                Item item = it;
                int rh = DashPal.S(52);
                var row = new Panel { Bounds = new Rectangle(p, cy, cw - p * 2, rh), BackColor = DashPal.Card };
                card.Controls.Add(row);
                row.Paint += delegate(object s, PaintEventArgs e) { using (Pen pen = new Pen(DashPal.Line)) e.Graphics.DrawLine(pen, 0, 0, row.Width, 0); };
                Label name = Lbl(row, it.Label, Theme.Font(10.5f), DashPal.Ink, DashPal.S(4), 0, row.Width - DashPal.S(220), rh);
                name.TextAlign = ContentAlignment.MiddleLeft;
                Control editor = MakeEditor(item, row);
                editor.Location = new Point(row.Width - editor.Width - DashPal.S(4), (rh - editor.Height) / 2);
                row.Controls.Add(editor);
                Action show = delegate { helpTitle = item.Label; help = item.Help ?? ""; helpIllust = cur.Illust; if (helpBox != null) UpdateHelp(); };
                row.MouseEnter += delegate { show(); }; name.MouseEnter += delegate { show(); }; editor.GotFocus += delegate { show(); }; editor.MouseEnter += delegate { show(); };
                cy += rh;
            }
            if (shown == 0) { Lbl(card, "'자세히'로 바꾸면 더 많은 설정이 보여요.", Theme.Font(10f), DashPal.Sub, p, cy, cw - p * 2, DashPal.S(24)); cy += DashPal.S(30); }
            cy += DashPal.S(10);
            card.PlaceAt(pad, y, cw, cy + p - DashPal.S(10));
            y += card.Height + DashPal.S(16);

            // 저장 · 취소
            save = new DashButton("저장", true); cancel = new DashButton("취소", false);
            save.FitWidth(DashPal.S(110)); cancel.FitWidth(DashPal.S(110));
            save.Location = new Point(pad, y); cancel.Location = new Point(pad + save.Width + DashPal.S(10), y);
            save.Click += delegate { Commit(); }; cancel.Click += delegate { Revert(); };
            Body.Controls.Add(save); Body.Controls.Add(cancel);
            dirtyNote = Lbl(Body, "", Theme.Font(9.5f), DashPal.Sub, pad + save.Width + cancel.Width + DashPal.S(30), y, cw - save.Width - cancel.Width - DashPal.S(30), save.Height);
            dirtyNote.TextAlign = ContentAlignment.MiddleLeft;
            UpdateButtons();
            y += save.Height + DashPal.S(12);

            helpBox = null;
            if (panel) { BuildHelp(pad + cw + DashPal.S(20), DashPal.S(24), helpW); }
            return Math.Max(y, DashPal.S(560));
        }

        // ── 오른쪽 도움 칸 ──
        DashCard helpBox;
        Label helpHead, helpText;
        DashIllustration art;
        void BuildHelp(int x, int y, int w)
        {
            helpBox = new DashCard { BackColor = DashPal.Card };
            int p = DashPal.S(16);
            art = new DashIllustration { Bounds = new Rectangle(p, p, w - p * 2, DashPal.S(150)) };
            helpHead = Lbl(helpBox, "", Theme.Bold(11.5f), DashPal.Ink, p, p + DashPal.S(164), w - p * 2, DashPal.S(24));
            helpText = Lbl(helpBox, "", Theme.Font(10f), DashPal.Sub, p, p + DashPal.S(194), w - p * 2, DashPal.S(180));
            helpText.AutoEllipsis = false;
            helpBox.Controls.Add(art);
            helpBox.PlaceAt(x, y, w, DashPal.S(400));
            Body.Controls.Add(helpBox);
            UpdateHelp();
        }
        void UpdateHelp()
        {
            if (helpBox == null) return;
            helpHead.Text = helpTitle; helpText.Text = help; art.Kind = helpIllust; art.Invalidate();
        }

        Control MakeEditor(Item it, Control row)
        {
            switch (it.Kind)
            {
                case Kind.Check:
                    {
                        var sw = new DashSwitch { AccessibleName = it.Label };
                        sw.Set(Store.GetBool(it.Key, it.Def == "1"));
                        draft.Default(it.Key, it.Def);
                        sw.CheckedChanged += delegate { draft.Edit(delegate { Store.SetBool(it.Key, sw.Checked); }); UpdateButtons(); ApplyLive(it.Key); };
                        return sw;
                    }
                case Kind.Choice:
                    {
                        string cur = Store.Get(it.Key, it.Def);
                        if (Array.IndexOf(it.Options, cur) < 0) cur = it.Def;
                        draft.Default(it.Key, it.Def);
                        var pick = new DashButton(cur + "  \u25BE", false) { AccessibleName = it.Label };
                        pick.FitWidth(DashPal.S(150));
                        pick.Click += delegate
                        {
                            var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Theme.Font(10f), BackColor = DashPal.Card2, ForeColor = DashPal.Ink, Renderer = new ToolStripProfessionalRenderer(new DashMenuColors()) { RoundedEdges = false } };
                            foreach (string opt in it.Options)
                            {
                                string o2 = opt;
                                var mi = new ToolStripMenuItem((o2 == Store.Get(it.Key, it.Def) ? "\u2713 " : "    ") + o2) { BackColor = DashPal.Card2, ForeColor = DashPal.Ink };
                                mi.Click += delegate
                                {
                                    draft.Edit(delegate { Store.Set(it.Key, o2); });
                                    pick.Text = o2 + "  \u25BE"; pick.Invalidate();
                                    UpdateButtons(); ApplyLive(it.Key);
                                };
                                menu.Items.Add(mi);
                            }
                            menu.Closed += delegate { menu.BeginInvoke((Action)delegate { menu.Dispose(); }); };
                            menu.Show(pick, new Point(0, pick.Height));
                        };
                        return pick;
                    }
                default:
                    {
                        var b = new DashButton(it.ActText ?? "열기", false);
                        b.FitWidth(DashPal.S(110));
                        b.Click += delegate { if (it.Act != null) it.Act(); };
                        return b;
                    }
            }
        }

        // 화면에 바로 보여야 하는 값은 곧바로 적용해요([취소]하면 되돌려요)
        void ApplyLive(string key)
        {
            if (key.StartsWith("기능.", StringComparison.Ordinal)) { Owner.DashApplyFeatures(); Shell.RefreshAll(); }
            else if (key.StartsWith("움직임.", StringComparison.Ordinal)) Motion.Apply();
            else if (key == MainForm.FixedWindowKey) Owner.ApplyFixedWindow();
        }

        void UpdateButtons()
        {
            bool d = Dirty;
            if (save != null) save.Enabled = d;
            if (cancel != null) cancel.Enabled = d;
            if (save != null) { save.Invalidate(); cancel.Invalidate(); }
            if (dirtyNote != null) dirtyNote.Text = d ? "바꾼 것이 있어요. [저장]을 눌러야 남아요." : "바꾼 것이 없어요.";
        }

        internal override void RefreshSwitches() { }
    }
}
