// 척항 대시보드 전면 개편(후보판 20261219_dash) · 새 본 창 틀
// 위 44px 검색 줄(Ctrl+K) · 왼쪽 200px 메뉴 · 아래 28px 상태 줄 · 가운데 보기들(홈 · 기능 · 화면 효과 · 단축키 · 설정).
// 기존 '문장·빠른 실행·알리미·매크로' 목록 화면(tabs)은 그대로 가운데에 끼워 써요. 설정 › 화면 꾸미기에서 '새 대시보드'를 끄면 예전 화면이에요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    // 기능 하나(홈 카드 · 더 있는 기능 칩 · 기능 화면)
    internal sealed class DashFeature
    {
        internal string Id, Title, Glyph, When, Steps, RunText = "눌러 보기", SwitchHint;
        internal string[] KeyIds = new string[0];
        internal Func<bool> IsOn;            // null = 켜고 끄는 스위치 없음
        internal Action<bool> SetOn;
        internal Action Run, Settings;
        internal int Page = -1;              // 왼쪽 메뉴에서 이 기능이 있는 쪽(없으면 -1)
        internal bool HasSwitch { get { return IsOn != null && SetOn != null; } }
        internal bool On { get { return IsOn == null || IsOn(); } }
    }

    // 찾기 결과 한 줄
    internal sealed class DashHit
    {
        internal string Title, Sub, Kind, Glyph;
        internal Action Open;
        internal int Score;
    }

    public partial class MainForm
    {
        DashShell dash;
        internal static bool DashOn { get { return Store.GetBool("화면.대시보드", true); } }
        internal static readonly string[] DashDefaultCards = { "capture", "ocr", "clipboard", "wheel", "macro", "pin" };
        readonly List<DashFeature> dashFeatures = new List<DashFeature>();

        internal List<DashFeature> DashAll { get { if (dashFeatures.Count == 0) BuildDashFeatures(); return dashFeatures; } }
        internal DashFeature DashFeatureOf(string id) { return DashAll.FirstOrDefault(f => f.Id == id); }

        static readonly string[] DashCatalogGuideSkip = { "화면 캡처", "원형 퀵 휠", "클립보드", "형광펜 선", "빠른 실행", "알리미", "매크로 (반복 실행)", "자주 쓰는 문장 넣기", "빠른 메모", "창 도구", "글 정리", "단축키가 기억 안 날 때" };

        GuideInfo DashGuide(string title) { return guides.FirstOrDefault(g => g.Title == title); }

        DashFeature DashSwitchFeature(string id, string title, string glyph, string when, string featureId, string guideTitle, string[] keys, Action run, Action settings, string runText, int page)
        {
            GuideInfo g = guideTitle == null ? null : DashGuide(guideTitle);
            var f = new DashFeature
            {
                Id = id, Title = title, Glyph = glyph, When = when, KeyIds = keys, Run = run, Settings = settings ?? (g == null ? null : g.Settings),
                Steps = g != null ? g.Steps : HowOf(keys), Page = page
            };
            if (runText != null) f.RunText = runText; else if (g != null && g.BtnText != null) f.RunText = g.BtnText;
            if (featureId != null)
            {
                string fid = featureId;
                f.IsOn = delegate { return FeatureSwitch.On(fid); };
                f.SetOn = delegate(bool v) { DashSetFeature(fid, v); };
            }
            return f;
        }

        void BuildDashFeatures()
        {
            dashFeatures.Clear();
            var list = dashFeatures;
            list.Add(DashSwitchFeature("capture", "화면 캡처", "capture", "고른 영역을 찍어 저장·복사하고 번호·도형을 그려요", "screen", "화면 캡처", new[] { "capture" }, MakeAction("capture"), CaptureSettings, "찍어 보기", 1));
            list.Add(DashSwitchFeature("ocr", "글자 뽑기", "ocr", "그림 속 글자를 읽어서 바로 복사해요", "ocr", null, new[] { "capture_ocr" }, MakeAction("capture_ocr"), CaptureSettings, "글자 뽑아 보기", 1));
            var mag = DashSwitchFeature("magnifier", "돋보기 2배", "magnifier", "단축키를 누르고 있는 동안 커서 옆을 2배로 확대해요", "screen", null, new[] { "magnifier" }, MakeAction("magnifier"), CaptureSettings, "돋보기 써 보기", 1);
            mag.Steps = "· {magnifier}을 누르고 있는 동안 커서 오른쪽 아래에 2배 확대창이 떠요. 키를 떼면 바로 닫혀요.\n· 클릭은 아래 창으로 그대로 통과하고 캡처에는 찍히지 않아요.";
            list.Add(mag);
            var clip = DashSwitchFeature("clipboard", "스마트 클립보드", "clipboard", "복사한 것을 골라 붙이고 한 줄씩 붙여넣어요", null, "클립보드", new[] { "smart_clip" }, OpenSmartClipboard, null, "클립보드 열기", 2);
            clip.IsOn = delegate { return smartClipboard != null && smartClipboard.Recording; };
            clip.SetOn = delegate(bool v) { if (smartClipboard != null) smartClipboard.SetRecording(v); };
            clip.SwitchHint = "복사 기록은 이 PC 안에서만 쓰고, 암호처럼 보이는 글은 남기지 않아요. 여러 줄 복사 뒤 [복사한 글 한 줄씩] → Ctrl+Alt+Shift+V로 한 줄씩 붙여요.";
            list.Add(clip);
            list.Add(DashSwitchFeature("wheel", "원형 퀵 휠", "wheel", "자주 쓰는 기능을 마우스 둘레에 동그랗게 띄워요", "wheel", "원형 퀵 휠", new[] { "quick_wheel" }, ToggleQuickWheel, null, "퀵 휠 열어 보기", 3));
            list.Add(DashSwitchFeature("macro", "매크로", "macro", "내 동작을 녹화해 한 번에 다시 실행해요", "macro", "매크로 (반복 실행)", new[] { "macro_pick" }, MakeAction("macro_pick"), MacroSettings, "매크로 판 열기", 4));
            list.Add(DashSwitchFeature("pin", "압정 고정", "pin", "창이나 캡처 그림을 화면 맨 위에 고정해요", "pin", null, new[] { "capture_pin" }, MakeAction("capture_pin"), CaptureSettings, "찍어서 고정해 보기", 3));
            list.Add(ComfortSwitch("night", Comfort.NightTitle, Comfort.Night, "밤에 화면이 눈부실 때 주황빛으로", Comfort.NightHow));
            list.Add(ComfortSwitch("bigcursor", Comfort.CursorTitle, Comfort.BigCursor, "커서를 놓쳤을 때 좌우로 흔들면 2배로", Comfort.CursorHow));
            list.Add(ComfortSwitch("altfade", Comfort.FadeTitle, Comfort.AltFade, "Alt 누르고 휠로 창을 비치게", Comfort.FadeHow));
            var merge = DashSwitchFeature("imagemerge", Comfort.MergeTitle, "imagemerge", "사진 2~3장을 가로·세로로 한 장에", null, null, new string[0], MergeForm.Open, null, "사진 고르러 가기", -1);
            merge.Steps = Comfort.MergeHow;
            list.Add(merge);
            list.Add(DashSwitchFeature("highlight", "형광펜 선", "highlight", "화면을 보여 주며 설명할 때 중요한 곳에 줄 긋기", "highlight", "형광펜 선", new[] { "highlight" }, MakeAction("highlight"), HighlightSettings, "줄 그어 보기", -1));
            list.Add(DashSwitchFeature("phrases", "자주 쓰는 문장", "phrases", "인사말·기관 이름 같은 글을 한 번에", "phrases", "자주 쓰는 문장 넣기", new[] { "phrase_pick", "phrase_A" }, delegate { OpenPhrasePicker(); }, PhraseSettings, null, 5));
            list.Add(DashSwitchFeature("run", "빠른 실행", "run", "자주 여는 파일·폴더·주소를 바로", "run", "빠른 실행", new[] { "run_pick" }, delegate { OpenRunPicker(); }, RunSettings, null, 5));
            list.Add(DashSwitchFeature("windows", "창 정리", "windows", "창을 항상 위·반투명으로, 흩어진 창 배치를 되돌리기", "windows", "창 도구", new[] { "win_top", "win_dim", "win_layout", "win_side" }, delegate { OpenWindowLayouts(); }, GeneralSettings, "창 배치 열기", 6));
            list.Add(DashSwitchFeature("memo", "빠른 메모", "memo", "통화 중이나 떠오른 걸 바로 적어 두기", "memo", "빠른 메모", new[] { "quick_memo" }, MakeAction("quick_memo"), PhraseSettings, "메모 열기", -1));
            list.Add(DashSwitchFeature("text", "글 정리", "text", "한영 오타 고치기 · 산술식 계산 · 줄 번호·빈칸 정리", "text", "글 정리", new[] { "text_tools" }, MakeAction("text_tools"), PhraseSettings, null, -1));
            list.Add(DashSwitchFeature("alarms", "알리미", "alarms", "정한 시각에 알려 주기", "alarms", "알리미", new string[0], delegate { ShowList(3); }, AlarmSettings, "알리미 열기", -1));
            foreach (GuideInfo g in guides)
            {
                if (DashCatalogGuideSkip.Contains(g.Title) || !GuideShown(g)) continue;
                GuideInfo gg = g;
                list.Add(new DashFeature
                {
                    Id = "guide:" + g.Title, Title = g.Title, Glyph = DashIcons.ForGuide(g.Title), When = g.When, Steps = g.Steps, KeyIds = g.KeyIds ?? new string[0],
                    Run = g.Act, Settings = g.Settings, RunText = g.BtnText ?? "열어 보기"
                });
            }
        }

        DashFeature ComfortSwitch(string id, string title, string key, string when, string how)
        {
            var f = DashSwitchFeature(id, title, id, when, null, null, new string[0], delegate { Comfort.Toggle(key); if (dash != null) dash.RefreshAll(); }, null, "켜기 / 끄기", -1);
            f.IsOn = delegate { return Comfort.On(key); };
            f.SetOn = delegate(bool v) { Comfort.Set(key, v); if (dash != null) dash.RefreshAll(); };
            f.Steps = how;
            return f;
        }

        // 홈 카드·기능 화면의 스위치(켜면 바로 쓰고, 끄면 그 단축키도 같이 쉬어요)
        void DashSetFeature(string fid, bool on)
        {
            SettingsDraft.Outside(delegate
            {
                Store.SetBool("기능." + fid, on);
                if (on && (fid == "ocr" || fid == "pin")) Store.SetBool("기능.screen", true);   // 글자 뽑기·압정은 캡처 기능 안에 있어요
            });
            ApplyFeatureStates();
            if (dash != null) dash.RefreshAll();
        }

        internal bool DashFeatureEffective(DashFeature f) { return f.On && (f.Id != "ocr" && f.Id != "pin" || FeatureSwitch.On("screen")); }
        internal int DashOnCount { get { return DashAll.Count(f => f.HasSwitch && DashFeatureEffective(f)); } }
        internal int DashKeyProblems { get { return hotkeyFailed.Count; } }
        internal void DashOpenKeys() { OpenKeySettings(); }
        internal void DashOpenGeneral() { GeneralSettings(); }
        internal void DashOpenSettings(SettingsGroup g) { OpenSettings(g); }
        internal void DashOpenPlan() { OpenPlanForm(-1); }
        internal bool DashMacroBusy { get { return macro.Playing || macro.Recording; } }
        bool dashQuiet;
        internal void DashSelectTabQuiet(int tab)
        {
            if (tabs == null || tab < 0 || tab >= tabs.TabPages.Count) return;
            if (tab == 0 && tabs.SelectedIndex < 0) return;
            dashQuiet = true;
            try
            {
                if (tabs.SelectedIndex != tab) tabs.SelectedIndex = tab;
                if (tab > 0) PopulatePage(tabs.TabPages[tab]);   // 숨겨진 탭을 처음 열 때도 즉시 채워 빈 화면을 막아요
            }
            finally { dashQuiet = false; }
        }
        internal void DashSyncListStrip()
        {
            if (tabs == null || listStrip == null || listStripHost == null) return;
            int t = tabs.SelectedIndex;
            int li = Array.IndexOf(ListPages, t);
            if (li >= 0) { lastListPage = t; listStrip.Selected = li; listStrip.Invalidate(); }
            listStripHost.Visible = li >= 0;
        }
        internal void DashApplyFeatures() { ApplyFeatureStates(); }
        internal bool DashKeyFailed(string id) { return hotkeyFailed.Contains(id); }
        internal void DashOpenClipboard() { OpenSmartClipboard(); }
        internal void DashOpenWidgetSettings() { OpenWidgetSettings(this); }
        internal void DashShowTab(int tab) { ShowList(tab); }
        internal Control DashTabs { get { return tabs; } }
        internal Control DashListStrip { get { return listStripHost; } }
        internal string DashVersion { get { return AppVersion.Label; } }
        internal void DashSmartClipFlush() { if (smartClipboard != null && !Store.GetBool(SmartClipboard.RecordKey, false)) smartClipboard.SetRecording(false); }
        internal void DashReapply(ICollection<string> keys) { ReapplySettings(keys); RefreshLook(); RefreshWidget(); }

        // 새 대시보드 틀을 짓고 기존 화면(tabs)을 가운데에 끼워 넣어요
        void BuildDash()
        {
            dash = new DashShell(this);
            dash.Dock = DockStyle.Fill;
            Controls.Add(dash);
            dash.Attach();
            var old = homeRefresh;
            homeRefresh = delegate { if (old != null) old(); if (dash != null) dash.RefreshAll(); };
            MinimumSize = new Size(Math.Min(MinimumSize.Width, 760), Math.Min(MinimumSize.Height, 520));
        }
    }

    // 마우스 휠로 안쪽을 굴리는 판(포커스는 옮기지 않아요)
    internal class ScrollBody : Panel
    {
        internal ScrollBody()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            AutoScroll = true; BackColor = DashPal.Bg; DoubleBuffered = true;
            SmoothScroll.Attach(this, DashPal.S(64));   // 휠은 마우스가 올라 있는 판을 부드럽게(SmoothScroll.cs)
        }
        protected override void OnPaintBackground(PaintEventArgs e) { e.Graphics.Clear(BackColor); }
        internal void Wheel(int delta)
        {
            SmoothScroll.By(this, (int)Math.Round(-delta / 120.0 * DashPal.S(64)));   // 한 칸 = 같은 거리를 부드럽게(다시 그리기는 SmoothScroll 이 필요한 만큼만)
        }
    }

    // 알약 모양 칩(더 있는 기능 · 카드 고르기)
    internal sealed class DashChip : Control
    {
        internal string Glyph;
        internal bool Checkable, Checked, ShowCheck = true;
        bool hover;
        internal DashChip(string glyph, string text)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Glyph = glyph; Text = text; Font = Theme.Font(10f); Cursor = Cursors.Hand; TabStop = true;
            Height = DashPal.S(34);
            Width = TextRenderer.MeasureText("\u2713 " + text, Font).Width + DashPal.S(glyph == null ? 28 : 52);
            AccessibleRole = AccessibleRole.PushButton;
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyUp(KeyEventArgs e) { if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { OnClick(EventArgs.Empty); e.Handled = true; } base.OnKeyUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PhoneUi.Look.ParentBack(this));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            bool on = Checkable && Checked;
            PhoneUi.Look.FillRound(g, on ? DashPal.AccentSoft : DashPal.Card, r, Height / 2f);
            PhoneUi.Look.DrawRound(g, on || hover ? DashPal.Accent : DashPal.Line, 1f, r, Height / 2f);
            int x = DashPal.S(14);
            if (Glyph != null) { DashIcons.Draw(g, Glyph, DashPal.AccentInk, new Rectangle(x - 2, 0, DashPal.S(22), Height), DashPal.S(16)); x += DashPal.S(26); }
            TextRenderer.DrawText(g, (on && ShowCheck ? "✓ " : "") + Text, Font, new Rectangle(x, 0, Width - x - DashPal.S(10), Height), on ? DashPal.AccentInk : DashPal.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues) PhoneUi.Look.DrawRound(g, DashPal.AccentInk, 1.5f, new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f), Height / 2f);
        }
    }

    // 찾기 결과 목록(창 안에 겹쳐 그려요 · 새 창이 아니라서 초점을 안 가져가요)
    internal sealed class DashResults : Control
    {
        internal readonly List<DashHit> Hits = new List<DashHit>();
        internal int Sel;
        internal string Query = "";
        internal event Action<DashHit> Chosen;
        internal DashResults()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Visible = false; Font = Theme.Font(10f);
            AccessibleRole = AccessibleRole.List; AccessibleName = "찾은 결과";
        }
        internal int RowH { get { return DashPal.S(44); } }
        internal void SetHits(IEnumerable<DashHit> hits, string query)
        {
            Hits.Clear(); Hits.AddRange(hits.Take(8)); Sel = 0; Query = query;
            Height = Math.Max(DashPal.S(56), Hits.Count * RowH + DashPal.S(10));
            Invalidate();
        }
        internal void Move(int d) { if (Hits.Count == 0) return; Sel = (Sel + d + Hits.Count) % Hits.Count; Invalidate(); }
        internal void Choose() { if (Sel >= 0 && Sel < Hits.Count && Chosen != null) Chosen(Hits[Sel]); }
        protected override void OnMouseMove(MouseEventArgs e) { int i = (e.Y - DashPal.S(5)) / RowH; if (i >= 0 && i < Hits.Count && i != Sel) { Sel = i; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            int i = (e.Y - DashPal.S(5)) / RowH;
            if (i >= 0 && i < Hits.Count) { Sel = i; Choose(); }
            base.OnMouseDown(e);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(DashPal.Card);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(DashPal.Accent)) g.DrawRectangle(p, 0, 0, Width - 1, Height - 1);
            if (Hits.Count == 0)
            {
                TextRenderer.DrawText(g, "'" + Query + "' 에 맞는 것이 없어요 · 다른 낱말이나 초성(ㅋㅊ)으로 찾아 보세요", Font, new Rectangle(DashPal.S(16), 0, Width - DashPal.S(32), Height), DashPal.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                return;
            }
            for (int i = 0; i < Hits.Count; i++)
            {
                Rectangle r = new Rectangle(DashPal.S(5), DashPal.S(5) + i * RowH, Width - DashPal.S(10), RowH);
                if (i == Sel) PhoneUi.Look.FillRound(g, DashPal.AccentSoft, r, DashPal.S(8));
                DashIcons.Draw(g, Hits[i].Glyph, DashPal.AccentInk, new Rectangle(r.X + DashPal.S(8), r.Y, DashPal.S(30), r.Height), DashPal.S(17));
                using (Font b = Theme.Bold(10f))
                    TextRenderer.DrawText(g, Hits[i].Title, b, new Rectangle(r.X + DashPal.S(46), r.Y + DashPal.S(4), r.Width - DashPal.S(130), r.Height / 2), DashPal.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                using (Font s = Theme.Font(9f))
                    TextRenderer.DrawText(g, Hits[i].Sub, s, new Rectangle(r.X + DashPal.S(46), r.Y + r.Height / 2 - DashPal.S(2), r.Width - DashPal.S(130), r.Height / 2), DashPal.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                using (Font s = Theme.Font(9f))
                    TextRenderer.DrawText(g, Hits[i].Kind, s, new Rectangle(r.Right - DashPal.S(76), r.Y, DashPal.S(68), r.Height), DashPal.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Right | TextFormatFlags.NoPrefix);
            }
        }
    }

    // 본 창 틀
    internal sealed class DashShell : Panel
    {
        internal readonly MainForm Owner;
        internal Panel TopBar, Content, StatusBar;
        internal DashMenu Menu;
        internal TextBox Search;
        Panel searchHost;
        DashResults results;
        Control focusBefore;
        internal DashHome Home;
        internal DashFeaturePage FeaturePage;
        internal DashEffects Effects;
        internal DashShortcuts Shortcuts;
        internal DashSettingsView Settings;
        internal Control Current;        // 지금 보이는 보기(null이면 기존 목록 화면)
        string status = "";

        // 왼쪽 메뉴 순서(번호는 ShowPage 와 같아요)
        internal static readonly string[] PageNames = { "홈", "캡처 · 글자 뽑기", "스마트 클립보드", "퀵 휠 · 압정", "매크로", "글 놓기 · 바꾸기", "창 정리", "화면 효과", "단축키 모음", "설정" };
        static readonly string[] PageGlyphs = { "home", "capture", "clipboard", "wheel", "macro", "text", "windows", "effects", "keys", "settings" };
        internal const int PHome = 0, PCapture = 1, PClip = 2, PWheel = 3, PMacro = 4, PText = 5, PWindow = 6, PEffects = 7, PKeys = 8, PSettings = 9;

        internal DashShell(MainForm owner)
        {
            Owner = owner;
            BackColor = DashPal.Bg; DoubleBuffered = true;
            Content = new Panel { Dock = DockStyle.Fill, BackColor = DashPal.Bg };
            Menu = new DashMenu { Dock = DockStyle.Left };
            for (int i = 0; i < PageNames.Length; i++) Menu.Items.Add(new DashMenu.Entry { Text = PageNames[i], Glyph = PageGlyphs[i], Gap = i == PSettings });
            Menu.ItemClicked += delegate(int i) { ShowPage(i); };
            Menu.PaintFooter = PaintHelp;
            Menu.MouseClick += HelpClick;
            TopBar = new Panel { Dock = DockStyle.Top, Height = DashPal.S(44), BackColor = DashPal.Bg };
            TopBar.Paint += PaintTop;
            TopBar.MouseMove += TopBarMove;
            TopBar.MouseClick += TopBarClick;
            StatusBar = new Panel { Dock = DockStyle.Bottom, Height = DashPal.S(28), BackColor = DashPal.Bg };
            StatusBar.Paint += PaintStatus;
            BuildSearch();
            Controls.Add(Content); Controls.Add(Menu); Controls.Add(TopBar); Controls.Add(StatusBar);
            TopBar.Resize += delegate { LayoutTop(); };
            Resize += delegate { ApplyWidth(); };
        }

        // 기존 목록 화면을 가운데에 끼우고 보기들을 만들어요
        internal void Attach()
        {
            Control strip = Owner.DashListStrip, tabs = Owner.DashTabs;
            Content.Controls.Add(tabs);
            strip.Dock = DockStyle.Top;
            Content.Controls.Add(strip);
            Home = new DashHome(this) { Dock = DockStyle.Fill, Visible = false };
            Content.Controls.Add(Home);
            FeaturePage = new DashFeaturePage(this) { Dock = DockStyle.Fill, Visible = false };
            Content.Controls.Add(FeaturePage);
            Effects = new DashEffects(this) { Dock = DockStyle.Fill, Visible = false };
            Content.Controls.Add(Effects);
            Shortcuts = new DashShortcuts(this) { Dock = DockStyle.Fill, Visible = false };
            Content.Controls.Add(Shortcuts);
            Settings = new DashSettingsView(this) { Dock = DockStyle.Fill, Visible = false };
            Content.Controls.Add(Settings);
            LayoutTop();
            ApplyWidth();
            SyncFromTabs();
            RefreshAll();
        }

        // ── 폭에 맞추기: 1366px 아래면 오른쪽 도움 칸을 접고 홈 카드는 2열 ──
        internal const int WideAt = 1366;
        internal bool Wide { get { return Width >= DashPal.S(WideAt); } }
        void ApplyWidth()
        {
            if (Home == null) return;
            LayoutTop();
            // 보기들은 폭이 멈춘 뒤(0.06초) 스스로 다시 짜요(DashPage) — 창을 끄는 동안은 가볍게
            Menu.Relayout();
        }

        // ── 보기 바꾸기 ──
        internal void ShowView(Control v, int menu)
        {
            if (Current == Settings && v != Settings && !Settings.Settle()) return;   // 저장 안 한 설정이 있으면 먼저 물어요
            foreach (Control c in new Control[] { Home, FeaturePage, Effects, Shortcuts, Settings })
                if (c != v) c.Visible = false;
            Owner.DashTabs.Visible = false; Owner.DashListStrip.Visible = false;
            Current = v;
            v.Visible = true; v.BringToFront();
            Menu.Selected = menu;
            if (v is IDashView) ((IDashView)v).Shown();
            CloseResults();
        }

        // 기존 목록(문장·빠른 실행·알리미·매크로) 화면
        internal void ShowTabs(int menu)
        {
            if (Current == Settings && !Settings.Settle()) return;
            foreach (Control c in new Control[] { Home, FeaturePage, Effects, Shortcuts, Settings }) c.Visible = false;
            Current = null;
            Owner.DashTabs.Visible = true;
            Owner.DashSyncListStrip();
            Owner.DashTabs.BringToFront();
            Menu.Selected = menu;
            CloseResults();
        }

        internal void ShowPage(int i)
        {
            switch (i)
            {
                case PHome: ShowView(Home, PHome); Owner.DashSelectTabQuiet(0); break;
                case PCapture: FeaturePage.Show(i, "캡처 · 글자 뽑기", "화면을 찍고, 그림 속 글자를 뽑고, 커서 옆을 2배로 확대해요", "capture", "ocr", "magnifier", "imagemerge"); break;
                case PClip: FeaturePage.Show(i, "스마트 클립보드", "복사한 것을 모아 두고 골라 붙여요", "clipboard"); break;
                case PWheel: FeaturePage.Show(i, "퀵 휠 · 압정", "자주 쓰는 기능을 마우스 둘레에 동그랗게 띄워요", "wheel", "pin"); break;
                case PWindow: FeaturePage.Show(i, "창 정리", "창 배치·투명도, 눈 편한 색, 커서 찾기", "windows", "altfade", "night", "bigcursor"); break;
                case PMacro: if (!FeatureSwitch.On("macro")) { FeaturePage.Show(i, "매크로", "내 동작을 녹화해 한 번에 다시 돌려요", "macro"); break; } Owner.DashSelectTabQuiet(4); ShowTabs(PMacro); break;
                case PText: if (!FeatureSwitch.On("phrases")) { FeaturePage.Show(i, "글 놓기 · 바꾸기", "자주 쓰는 글을 넣고, 고른 글을 바꿔요", "phrases", "text"); break; } Owner.DashSelectTabQuiet(1); ShowTabs(PText); break;
                case PEffects: ShowView(Effects, PEffects); break;
                case PKeys: ShowView(Shortcuts, PKeys); break;
                case PSettings: ShowView(Settings, PSettings); break;
            }
                    }

        internal void ShowFeature(DashFeature f)
        {
            FeaturePage.ShowOne(f);
        }

        // 기존 코드가 tabs 를 직접 바꿨을 때(ShowList · 설정 닫힘 등) 따라가요
        internal void SyncFromTabs()
        {
            int t = Owner.DashTabs is TabControl ? ((TabControl)Owner.DashTabs).SelectedIndex : 0;
            if (t <= 0) { if (Current == null) ShowPage(PHome); return; }
            int menu = t == 4 ? PMacro : (t == 1 || t == 2) ? PText : -1;
            if (Current != null) { foreach (Control c in new Control[] { Home, FeaturePage, Effects, Shortcuts, Settings }) c.Visible = false; Current = null; }
            Owner.DashTabs.Visible = true; Owner.DashTabs.BringToFront();
            Menu.Selected = menu;
        }

        // ── 위 줄: 이름 · 찾기 ──
        void BuildSearch()
        {
            searchHost = new Panel { BackColor = DashPal.Card };
            searchHost.Paint += delegate(object s, PaintEventArgs e)
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                bool focus = Search != null && Search.Focused;
                PhoneUi.Look.FillRound(e.Graphics, DashPal.Card, new RectangleF(0, 0, searchHost.Width, searchHost.Height), searchHost.Height / 2f);
                PhoneUi.Look.DrawRound(e.Graphics, focus ? DashPal.Accent : DashPal.Line, focus ? 1.5f : 1f, new RectangleF(0.5f, 0.5f, searchHost.Width - 1f, searchHost.Height - 1f), searchHost.Height / 2f);
                DashIcons.Draw(e.Graphics, "search", DashPal.Sub, new Rectangle(DashPal.S(10), 0, DashPal.S(24), searchHost.Height), DashPal.S(15));
            };
            Search = new TextBox { BorderStyle = BorderStyle.None, BackColor = DashPal.Card, ForeColor = DashPal.Ink, Font = Theme.Font(10f), AccessibleName = "기능이나 설정 찾기 (Ctrl+K)" };
            searchHost.Controls.Add(Search);
            Ui.SearchCue(Search, "기능이나 설정 찾기 (예: 캡처, 매크로 멈춤)");
            Search.GotFocus += delegate { searchHost.Invalidate(); };
            Search.LostFocus += delegate { searchHost.Invalidate(); BeginInvoke((Action)delegate { if (!Search.Focused && results != null && !results.Capture) CloseResults(); }); };
            Search.TextChanged += delegate { RunSearch(); };
            Search.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Down) { results.Move(1); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Up) { results.Move(-1); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Enter) { if (results.Visible) results.Choose(); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Escape)
                {
                    e.SuppressKeyPress = true;
                    if (Search.Text.Length > 0) Search.Clear();
                    CloseResults();
                    if (focusBefore != null && !focusBefore.IsDisposed && focusBefore.CanFocus) focusBefore.Focus();
                    focusBefore = null;
                }
            };
            TopBar.Controls.Add(searchHost);
            keyCaps = new KeyCap[] { new KeyCap("Ctrl"), new KeyCap("K") };
            foreach (KeyCap k in keyCaps) searchHost.Controls.Add(k);
            results = new DashResults();
            results.Chosen += delegate(DashHit h) { Search.Clear(); CloseResults(); if (h.Open != null) h.Open(); };
            results.MouseEnter += delegate { results.Capture = false; };
            Controls.Add(results);
            results.BringToFront();
        }
        KeyCap[] keyCaps;

        void LayoutTop()
        {
            if (searchHost == null) return;
            int h = TopBar.Height, brand = DashPal.S(12) + DashPal.S(30) + DashPal.S(10) + TextRenderer.MeasureText("척척 도우미", Theme.Bold(11.5f)).Width + DashPal.S(10) + TextRenderer.MeasureText(Owner.DashVersion, Theme.Font(9f)).Width;
            int sw = Math.Min(DashPal.S(520), Math.Max(DashPal.S(180), TopBar.Width - brand - DashPal.S(40)));
            int sh = DashPal.S(32);
            int sx = Math.Max(brand + DashPal.S(16), (TopBar.Width - sw) / 2);
            if (sx + sw > TopBar.Width - DashPal.S(12)) sw = Math.Max(DashPal.S(120), TopBar.Width - DashPal.S(12) - sx);
            searchHost.SetBounds(sx, (h - sh) / 2, sw, sh);
            int right = sw - DashPal.S(10);
            for (int i = keyCaps.Length - 1; i >= 0; i--) { keyCaps[i].Location = new Point(right - keyCaps[i].Width, (sh - (keyCaps[i].Height - DashPal.S(3))) / 2 - 1); right -= keyCaps[i].Width + DashPal.S(4); }
            bool caps = sw > DashPal.S(300);
            foreach (KeyCap k in keyCaps) k.Visible = caps;
            int tx = DashPal.S(38);
            Search.SetBounds(tx, (sh - Search.Height) / 2, Math.Max(40, (caps ? right : sw - DashPal.S(14)) - tx), Search.Height);
            results.Width = sw + DashPal.S(40);
            results.Left = Math.Max(DashPal.S(8), sx - DashPal.S(20));
            results.Top = TopBar.Bottom - DashPal.S(4);
            TopBar.Invalidate();
        }

        Rectangle versionBox;
        void TopBarMove(object s, MouseEventArgs e)
        {
            TopBar.Cursor = !versionBox.IsEmpty && versionBox.Contains(e.Location) ? Cursors.Hand : Cursors.Default;
        }
        void TopBarClick(object s, MouseEventArgs e)
        {
            if (!versionBox.IsEmpty && versionBox.Contains(e.Location)) ChangeLogForm.Open(Owner);
        }

        void PaintTop(object s, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int x = DashPal.S(12), tile = DashPal.S(30);
            PhoneUi.Look.FillRound(g, DashPal.Accent, new RectangleF(x, (TopBar.Height - tile) / 2f, tile, tile), DashPal.S(8));
            TextRenderer.DrawText(g, "척", Theme.Bold(11f), new Rectangle(x, (TopBar.Height - tile) / 2, tile, tile), DashPal.OnAccent, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            x += tile + DashPal.S(10);
            using (Font b = Theme.Bold(11.5f))
            {
                TextRenderer.DrawText(g, "척척 도우미", b, new Rectangle(x, 0, DashPal.S(200), TopBar.Height), DashPal.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                x += TextRenderer.MeasureText("척척 도우미", b).Width + DashPal.S(10);
            }
            using (Font f = Theme.Font(9f))
            {
                int vw = TextRenderer.MeasureText(Owner.DashVersion, f).Width + DashPal.S(14);
                int vh = DashPal.S(22);
                versionBox = new Rectangle(x, (TopBar.Height - vh) / 2, vw, vh);
                PhoneUi.Look.FillRound(g, DashPal.Card, versionBox, vh / 2f);
                PhoneUi.Look.DrawRound(g, DashPal.Line, 1f, versionBox, vh / 2f);
                TextRenderer.DrawText(g, Owner.DashVersion, f, versionBox, DashPal.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            using (Pen p = new Pen(DashPal.Line)) g.DrawLine(p, 0, TopBar.Height - 1, TopBar.Width, TopBar.Height - 1);
        }

        // 대표 색·모드가 바뀌었을 때 틀의 바탕색을 다시 맞춰요
        internal void ApplyTheme()
        {
            BackColor = DashPal.Bg; Content.BackColor = DashPal.Bg; TopBar.BackColor = DashPal.Bg; StatusBar.BackColor = DashPal.Bg;
            searchHost.BackColor = DashPal.Card; Search.BackColor = DashPal.Card; Search.ForeColor = DashPal.Ink;
            Owner.DashListStrip.BackColor = DashPal.Bg;
            Menu.BackColor = DashPal.Bg;
            LayoutTop();
            foreach (Control c in new Control[] { Home, FeaturePage, Effects, Shortcuts, Settings }) { c.BackColor = DashPal.Bg; if (c.Visible) ((DashPage)c).Rebuild(); }
            Invalidate(true);
        }

        // ── 아래 줄 ──
        internal void RefreshAll()
        {
            int on = Owner.DashOnCount, bad = Owner.DashKeyProblems;
            status = "켜진 기능 " + on + "개 · " + (bad == 0 ? "겹치는 키 없음" : "못 잡은 단축키 " + bad + "개") + " · 매크로는 Esc로 언제든 멈춰요";
            StatusBar.Invalidate(); Menu.Invalidate();
            if (Home != null) Home.RefreshSwitches();
            if (FeaturePage != null) FeaturePage.RefreshSwitches();
            if (Settings != null && Settings.Visible) Settings.RefreshKeys();
        }
        void PaintStatus(object s, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(DashPal.Line)) g.DrawLine(p, 0, 0, StatusBar.Width, 0);
            bool bad = Owner.DashKeyProblems > 0;
            Color dot = bad ? Theme.Tone(Color.FromArgb(217, 119, 6)) : DashPal.Accent;
            using (SolidBrush b = new SolidBrush(dot)) g.FillEllipse(b, DashPal.S(14), (StatusBar.Height - DashPal.S(8)) / 2, DashPal.S(8), DashPal.S(8));
            using (Font f = Theme.Font(9f))
                TextRenderer.DrawText(g, status, f, new Rectangle(DashPal.S(30), 0, StatusBar.Width - DashPal.S(40), StatusBar.Height), DashPal.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
        internal string StatusText { get { return status; } }

        // ── 왼쪽 메뉴 아래 도움 칸 ──
        Rectangle helpBox, helpLink;
        bool PaintHelp(Rectangle all, Graphics g)
        {
            int w = all.Width - DashPal.S(24), h = DashPal.S(86);
            helpBox = new Rectangle(DashPal.S(12), all.Height - h - DashPal.S(12), w, h);
            if (helpBox.Top < Menu.RectOf(Menu.Items.Count - 1).Bottom + DashPal.S(8)) { helpBox = Rectangle.Empty; return false; }
            PhoneUi.Look.FillRound(g, DashPal.Card, helpBox, DashPal.S(10));
            PhoneUi.Look.DrawRound(g, DashPal.Line, 1f, helpBox, DashPal.S(10));
            int x = helpBox.X + DashPal.S(12);
            using (Font b = Theme.Bold(9.5f)) TextRenderer.DrawText(g, "도움이 필요하면", b, new Point(x, helpBox.Y + DashPal.S(10)), DashPal.Ink, TextFormatFlags.NoPadding);
            helpLink = new Rectangle(x, helpBox.Y + DashPal.S(32), w - DashPal.S(24), DashPal.S(20));
            using (Font f = Theme.Bold(9.5f)) TextRenderer.DrawText(g, "1분 둘러보기 다시 보기", f, helpLink, DashPal.AccentInk, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter);
            HotkeyDef hk = Hotkeys.ById("help");
            string keys = hk == null ? "" : hk.Current;
            using (Font f = Theme.Font(9f))
                TextRenderer.DrawText(g, "단축키 한눈에  " + (keys.Length == 0 ? "(꺼짐)" : keys), f, new Rectangle(x, helpBox.Y + DashPal.S(56), w - DashPal.S(24), DashPal.S(20)), DashPal.Sub, TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            return true;
        }
        void HelpClick(object s, MouseEventArgs e)
        {
            if (!helpBox.IsEmpty && helpBox.Contains(e.Location)) { Home.ReopenBanner(); ShowPage(PHome); }
        }

        // ── 찾기 ──
        internal List<DashHit> Index()
        {
            var list = new List<DashHit>();
            for (int i = 0; i < PageNames.Length; i++) { int p = i; list.Add(new DashHit { Title = PageNames[i], Sub = "왼쪽 메뉴", Kind = "화면", Glyph = PageGlyphs[i], Open = delegate { ShowPage(p); } }); }
            foreach (DashFeature f in Owner.DashAll)
            {
                DashFeature ff = f;
                string keys = f.KeyIds.Length == 0 ? "" : " · " + string.Join(" / ", f.KeyIds.Select(id => { HotkeyDef d = Hotkeys.ById(id); return d == null ? "" : Hotkeys.Show(d); }).Where(x => x.Length > 0).Take(2).ToArray());
                list.Add(new DashHit { Title = f.Title, Sub = f.When + keys, Kind = "기능", Glyph = f.Glyph, Open = delegate { ShowFeature(ff); } });
            }
            foreach (DashSettingsView.Group gr in Settings.Groups)
                foreach (DashSettingsView.Item it in gr.Items)
                {
                    DashSettingsView.Group g2 = gr; DashSettingsView.Item i2 = it;
                    list.Add(new DashHit { Title = it.Label, Sub = "설정 › " + gr.Name + (it.Detail ? " · 자세히" : ""), Kind = "설정", Glyph = "settings", Open = delegate { ShowPage(PSettings); Settings.Go(g2, i2); } });
                }
            foreach (HotkeyDef d in Hotkeys.All)
            {
                if (d.Digits) continue;
                HotkeyDef dd = d;
                list.Add(new DashHit { Title = ShortcutName(d), Sub = Hotkeys.Show(d), Kind = "단축키", Glyph = "keys", Open = delegate { ShowPage(PKeys); Shortcuts.Select(dd.Id); } });
            }
            return list;
        }
        internal static string ShortcutName(HotkeyDef d) { return d.Label.Split('|')[0]; }

        void RunSearch()
        {
            string q = Search.Text.Trim();
            if (q.Length == 0) { CloseResults(); return; }
            string low = q.ToLowerInvariant();
            var hits = new List<DashHit>();
            foreach (DashHit h in Index())
            {
                string t = h.Title.ToLowerInvariant(), s = (h.Sub ?? "").ToLowerInvariant();
                if (t.StartsWith(low)) h.Score = 0;
                else if (t.Contains(low)) h.Score = 1;
                else if (s.Contains(low)) h.Score = 3;
                else if (Chosung.Match(q, h.Title)) h.Score = 2;
                else continue;
                hits.Add(h);
            }
            results.SetHits(hits.OrderBy(h => h.Score).ThenBy(h => h.Kind == "화면" ? 0 : h.Kind == "기능" ? 1 : h.Kind == "설정" ? 2 : 3), q);
            results.Visible = true; results.BringToFront();
            LayoutTop();
        }
        internal void CloseResults() { if (results != null) results.Visible = false; }
        internal DashResults ResultsBox { get { return results; } }

        // Ctrl+K: 이 창 안에서만 찾기 칸으로(다른 창으로 가거나 창을 앞으로 끌어오지 않아요)
        internal bool HandleKey(Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.K))
            {
                if (!Search.Focused) { focusBefore = FindForm() == null ? null : FindForm().ActiveControl; Search.Focus(); }
                Search.SelectAll();
                return true;
            }
            return false;
        }

        // 단축키가 눌리면 화면에 보이는 그 키캡이 한 번 눌려요
        internal void PressKey(string id)
        {
            foreach (Control v in new Control[] { Home, FeaturePage, Shortcuts, Settings, Current })
            {
                IDashView dv = v as IDashView;
                if (v != null && v.Visible && dv != null) dv.PressKey(id);
            }
        }

    }

    internal interface IDashView
    {
        void Shown();
        void PressKey(string id);
    }
}
