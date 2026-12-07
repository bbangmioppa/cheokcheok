// 🏠 홈 화면(상황별 묶음판) · 점검 도구 (2026-12-03 대시보드 개편 A+D)
// 점검(/selftest-dash): 켜진 척척·내 설정은 안 건드려요. 임시 설정 폴더에서 본 창을 화면 밖에 지어 그림을 찍고,
// 글자 대비와 '가만히 있을 때' CPU·메모리를 재요. 트레이·전역 단축키·키보드 감시는 켜지 않아요(Quiet).
using System;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CheokCheok
{
    public partial class MainForm
    {
        // 점검일 때 true: 트레이 안 보임 · 전역 단축키 안 잡음 · 뒤 준비(키보드 감시 등) 안 켬
        internal static bool Quiet;

        // ───── 홈: 상황별 묶음판(시안 A) ─────
        // 맨 위 '자주 쓴 3개'(기능사용횟수.txt 재사용 · 기록이 없으면 캡처·문장·날짜) → 글 쓸 때 / 화면 볼 때 / 반복·시간 세 묶음.
        // 기능마다 '언제 쓰나요' 한 줄 + [지금 해보기]. 단축키 글자는 지금 설정값(KeyChip)을 읽어요. 줄을 누르면 예전처럼 쓰는 법·연습칸.
        internal const string HomeNewsId = "home-20261203";
        internal static readonly string[] HomeGroupIds = { "write", "screen", "repeat" };
        internal static readonly string[] HomeGroupNames = { "글 쓸 때", "화면 볼 때", "반복·시간" };
        static readonly string[] DefaultTop = { "capture", "phrase_pick", "date" };

        readonly List<HomeRow> homeRows = new List<HomeRow>();
        readonly List<PhoneUi.RoundCard> homeGroups = new List<PhoneUi.RoundCard>();
        Label homeTopLabel;
        PhoneUi.PillButton homeDeadline;
        PhoneUi.RoundCard homeNews;

        // 단축키로만 있던 기능도 홈에 한 줄씩(설명은 F1 기능 설명 글을 그대로 써서 두 곳이 어긋나지 않게)
        void AddMoreGuides()
        {
            guides.Add(new GuideInfo("글 정리", "고른 글의 모양·줄 번호·빈칸을 한 번에 정리할 때",
                HowOf("text_tools", "template_fill"), null, null, new string[] { "text_tools", "template_fill" }, PhraseSettings) { Group = "write", Extra = "+ 공문·내역서 틀 넣기" });
            guides.Add(new GuideInfo("빠른 메모", "통화 중이나 떠오른 걸 바로 적어 둘 때",
                HowOf("quick_memo"), "메모 열기", OpenQuickMemo, new string[] { "quick_memo" }, PhraseSettings) { Group = "write" });
            guides.Add(WindowGuide());
            // 12/7: 따로 있던 합계 검산기 · 화면 꺼짐 방지 · 자동 재실행을 척척 안으로
            guides.Add(new GuideInfo("합계 검산", "엑셀 내역서·집계표를 보내기 전에 합계가 맞는지 볼 때",
                "① [열기]를 눌러 창을 띄워요\n② .xlsx 파일을 끌어다 놓아요(원본은 읽기만 해요)\n③ 확인할 칸이 목록에 나오고, 색을 칠한 '검사본'이 옆에 저장돼요",
                "합계 검산 열기", SumCheckForm.Open, new string[0], null) { Group = "write", Try = "열기" });
            guides.Add(new GuideInfo("화면 꺼짐 방지", "긴 내려받기·발표 중에 화면이 꺼지면 곤란할 때",
                "① [켜고 끄기]를 눌러 켜요\n② 다 쓰면 한 번 더 눌러 꺼요(척척을 끝내도 꺼져요)\n마우스를 대신 움직이지 않아요. 회사 보안의 자동 잠금은 못 막을 수 있어요",
                "켜고 끄기", delegate { SetKeepAwake(!KeepAwake.On); }, new string[0], GeneralSettings) { Group = "screen", Try = "켜고 끄기" });
            guides.Add(new GuideInfo("꺼진 프로그램 다시 켜기", "늘 켜 둘 프로그램이 가끔 저절로 꺼질 때",
                "① [열기] → 다시 켤 프로그램(.exe)을 넣어요\n② [감시 시작]을 누르면 꺼졌을 때 다시 켜요\n내가 마우스·키보드를 쓰는 중이면 손을 뗀 뒤에 켜요. 1분에 5번 넘게 꺼지면 멈춰요",
                "다시 켜기 창 열기", ReviveForm.Open, new string[0], GeneralSettings) { Group = "repeat", Try = "열기" });
            guides.Add(new GuideInfo("아침 시작 묶음", "출근해서 쓰는 파일·폴더·주소를 함께 열 때",
                "빠른 실행에 적어 둔 항목을 체크하고 [묶음 열기]를 눌러요. 선택만 남기려면 [선택 저장]을 눌러요.",
                "아침 시작 묶음 열기", OpenMorning, new string[0], null) { Group = "repeat", Try = "열기" });
        }

        // 12/3 묶음3(굳이 4): 모니터가 1대면 '다음 모니터로'는 쓸 데가 없어서 화면에서만 숨겨요(단축키 동작·저장값은 그대로)
        internal static int? ScreenCountForTest;
        internal static bool SeveralScreens { get { return (ScreenCountForTest ?? Screen.AllScreens.Length) > 1; } }
        internal static bool KeyShownHere(string id) { return id != "win_monitor" || SeveralScreens; }
        bool windowGuideSeveral;
        GuideInfo WindowGuide()
        {
            windowGuideSeveral = SeveralScreens;
            string[] ids = new string[] { "win_top", "win_dim", "win_monitor", "win_layout" }.Where(KeyShownHere).ToArray();
            return new GuideInfo("창 도구", windowGuideSeveral ? "창을 항상 위·반투명·옆 모니터로, 흩어진 창 배치를 되돌릴 때" : "창을 항상 위·반투명으로, 흩어진 창 배치를 되돌릴 때",
                HowOf(ids), "창 배치 열기", OpenWindowLayouts, ids, GeneralSettings) { Group = "screen", Extra = "+ 창 배치 되돌리기" };
        }
        void SyncMonitorGuide()   // 모니터를 꽂거나 뽑은 뒤 홈을 다시 지을 때 맞춰요
        {
            if (windowGuideSeveral == SeveralScreens) return;
            int i = guides.FindIndex(g => g.Title == "창 도구");
            if (i >= 0) guides[i] = WindowGuide();
        }

        static string HowOf(params string[] ids)
        {
            var parts = new List<string>();
            foreach (string id in ids)
            {
                HelpEntry e = HelpTable.All.FirstOrDefault(x => x.KeyId == id);
                if (e == null) continue;
                parts.Add("· " + e.Name.Split('|')[0] + " — " + e.How.Replace("{datadir}", Store.DataName));   // {단축키} 자리는 남겨 두고 보여 줄 때 채워요
            }
            return string.Join("\n", parts.ToArray());
        }

        bool GuideShown(GuideInfo g) { return Store.GetBool("화면.타일." + g.Title, !g.DefaultOff); }

        // 12/3 묶음3(굳이 1): 흩어져 있던 도움말(기능 설명 · 단축키 모음 · 처음 안내)을 '❓ 도움말' 하나로
        internal const string HomeHelpText = "❓ 도움말";
        ContextMenuStrip homeHelpMenu;
        ContextMenuStrip HelpMenu()
        {
            if (homeHelpMenu != null) homeHelpMenu.Dispose();
            var m = new ContextMenuStrip { Font = Theme.Font(10f) };
            var find = new ToolStripMenuItem("기능 찾기 판", null, delegate { HelpForm.Open(null); });
            if (!HelpKey.Taken()) find.ShortcutKeyDisplayString = "F1";
            m.Items.Add(find);
            m.Items.Add("단축키 한눈에 보기", null, delegate { ShowCheatSheet(); });
            m.Items.Add("처음 안내 다시 보기", null, delegate { ShowWelcome(); });
            return homeHelpMenu = m;
        }
        static string HomeHelpTip() { return (HelpKey.Taken() ? "기능 찾기 판" : "기능 찾기 판(F1)") + " · 단축키 한눈에 보기 · 처음 안내를 여기서 열어요"; }

        // 자주 쓴 3개: 사용 횟수 기록에서 홈 기능으로 이어지는 것 · 모자라면 기본 3개로 채움
        internal List<GuideInfo> TopThree()
        {
            var picked = new List<GuideInfo>();
            Action<string> take = delegate(string id)
            {
                if (picked.Count >= 3) return;
                GuideInfo g = guides.FirstOrDefault(x => x.KeyIds.Contains(id));
                if (g != null && !picked.Contains(g) && GuideShown(g) && FeatureSwitch.On(GuideFeature(g.Title))) picked.Add(g);
            };
            foreach (string id in FeatureCount.Top(20)) take(id);
            foreach (string id in DefaultTop) take(id);
            foreach (GuideInfo g in guides) if (g.Act != null) take(g.KeyIds.Length > 0 ? g.KeyIds[0] : "");
            return picked;
        }

        // [지금 해보기]: 쓰는 법 화면을 열고(연습칸이 있어 안전) 바로 그 기능을 한 번 해 봐요
        void TryGuide(GuideInfo g)
        {
            OpenGuide(g);
            if (detailInfo == g && g.Act != null) g.Act();
        }

        void BuildHomeContent()
        {
            if (homeScroll == null) return;
            SyncMonitorGuide();
            float z = Theme.Zoom;
            homeScroll.SuspendLayout();
            foreach (Control old in homeScroll.Controls.Cast<Control>().ToArray()) { HelpTable.Release(old, tips); old.Dispose(); }   // 치운 칸의 풍선도 같이 치움
            homeTiles.Clear(); homeRows.Clear(); homeGroups.Clear(); detailInfo = null;
            homeColumn = new Panel { BackColor = Theme.Back };
            homeScroll.Controls.Add(homeColumn);

            homeHello = new Label { Text = "무엇을 도와드릴까요?", Font = Theme.Bold(17f * z), ForeColor = PhoneUi.Look.Ink, Height = (int)(42 * z), TextAlign = ContentAlignment.MiddleLeft };
            homeHelp = PhoneUi.PillButton.Soft(HomeHelpText); homeHelp.Font = Theme.Bold(9.5f * z); homeHelp.Size = new Size((int)(140 * z), (int)(36 * z));
            homeHelp.Click += delegate { HelpMenu().Show(homeHelp, new Point(0, homeHelp.Height + 2)); };
            HelpTable.Bind(homeHelp, tips, HomeHelpTip);
            homeColumn.Controls.Add(homeHelp);
            homeColumn.Controls.Add(homeHello);

            homeDeadline = PhoneUi.PillButton.Soft(DeadlineForm.Summary()); homeDeadline.Icon = "";
            homeDeadline.Font = Theme.Bold(10f * z); homeDeadline.Height = (int)(36 * z);
            Action labelDeadline = delegate { homeDeadline.Text = homeDeadline.AccessibleName = DeadlineForm.Summary(); };
            labelDeadline();
            homeDeadline.Click += delegate
            {
                using (var editor = new DeadlineForm()) editor.ShowDialog(this);
                labelDeadline();
            };
            HelpTable.Bind(homeDeadline, tips, delegate { return "누르면 마감일을 바꿀 수 있어요. " + DeadlineForm.Summary(); });
            var deadlineClock = new System.Windows.Forms.Timer { Interval = 60000 };
            deadlineClock.Tick += delegate { labelDeadline(); };
            homeDeadline.VisibleChanged += delegate
            {
                if (homeDeadline.Visible) { labelDeadline(); deadlineClock.Start(); }
                else deadlineClock.Stop();
            };
            homeDeadline.Disposed += delegate { deadlineClock.Dispose(); };
            homeColumn.Controls.Add(homeDeadline);

            // 찾기 칸
            homeSearchCard = new PhoneUi.RoundCard { Fill = PhoneUi.Look.Card, Border = PhoneUi.Look.Line, Radius = 14, Height = (int)(50 * z) };
            homeSearch = new TextBox { BorderStyle = BorderStyle.None, Font = Theme.Font(11f * z), BackColor = PhoneUi.Look.Card, ForeColor = PhoneUi.Look.Ink };
            Ui.SearchCue(homeSearch, "하고 싶은 일 찾기 (예: 날짜, 캡처)");
            homeSearchCard.Controls.Add(homeSearch);
            homeSearchCard.Resize += delegate
            {
                homeSearch.SetBounds(18, (homeSearchCard.Height - homeSearch.Height) / 2, Math.Max(10, homeSearchCard.Width - 36), homeSearch.Height);
            };
            homeSearch.TextChanged += delegate { LayoutHome(); };
            homeSearch.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { homeSearch.Clear(); e.SuppressKeyPress = true; }
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    HomeRow first = homeRows.FirstOrDefault(r => r.Visible);
                    if (first != null) OpenGuide(first.Info);
                    else if (homeFoundList.Count > 0) HelpForm.OpenFor(homeFoundList[0].Name);
                }
            };
            tips.SetToolTip(homeSearch, "낱말·초성(ㅋㅊ)·붙여 쓴 말로 찾아요. 홈에 없는 기능은 아래 '기능 설명에서 찾은 것'에 나와요. Enter는 첫 번째를 열어요.");
            homeColumn.Controls.Add(homeSearchCard);

            // ✨ 새로 생긴 것(한 번 보고 닫으면 다시 안 나옴)
            homeNews = null;
            if (Store.Get("홈새소식닫음", "") != HomeNewsId)
            {
                homeNews = new PhoneUi.RoundCard { Fill = Theme.AccentSoft, Height = (int)(64 * z) };
                Label nt = new Label { Text = "✨ 새로 생긴 것 · 홈이 '언제 쓰나요' 묶음으로 바뀌었어요. 움직임도 하나씩 고를 수 있어요.", Font = Theme.Font(10f * z), ForeColor = PhoneUi.Look.Ink, AutoEllipsis = true, UseMnemonic = false };
                PhoneUi.PillButton go = PhoneUi.PillButton.Soft("움직임 고르기"); go.Font = Theme.Bold(9.5f * z); go.Size = new Size((int)(124 * z), (int)(36 * z)); go.FitText();
                PhoneUi.PillButton close = PhoneUi.PillButton.Soft("닫기"); close.Font = Theme.Bold(9.5f * z); close.Size = new Size((int)(70 * z), (int)(36 * z)); close.FitText();
                go.Click += delegate { OpenSettings(SettingsGroup.Look); };
                close.Click += delegate { Store.Set("홈새소식닫음", HomeNewsId); if (homeNews != null) { homeNews.Visible = false; LayoutHome(); } };
                tips.SetToolTip(close, "이 안내를 닫아요. 다시 나오지 않아요.");
                homeNews.Controls.AddRange(new Control[] { nt, go, close });
                homeNews.Resize += delegate
                {
                    close.Location = new Point(homeNews.Width - close.Width - 14, (homeNews.Height - close.Height) / 2);
                    go.Location = new Point(close.Left - go.Width - 8, close.Top);
                    nt.SetBounds(18, 0, Math.Max(10, go.Left - 28), homeNews.Height);
                    nt.TextAlign = ContentAlignment.MiddleLeft;
                };
                homeColumn.Controls.Add(homeNews);
            }

            // 처음 안내 카드
            homeStart = null;
            if (Store.GetBool("화면.처음카드", false))   // 12/3 묶음3: 처음 안내는 '❓ 도움말'로 합침(설정 > 화면 꾸미기에서 카드를 다시 켤 수 있어요)
            {
                homeStart = new PhoneUi.RoundCard { Fill = Theme.AccentSoft, Height = (int)(88 * z) };
                Label a = new Label { Text = "처음이세요? 3단계면 끝나요", Font = Theme.Bold(11.5f * z), ForeColor = PhoneUi.Look.Ink, AutoSize = true, Location = new Point(20, (int)(16 * z)) };
                Label b = new Label { Text = "기능 하나 고르기 → 쓰는 법 보기 → 연습칸에서 해 보기", Font = Theme.Font(9.5f * z), ForeColor = PhoneUi.Look.Sub, AutoEllipsis = true };
                PhoneUi.PillButton go = PhoneUi.PillButton.Primary("처음 안내 보기");
                go.Font = Theme.Bold(10f * z); go.Size = new Size((int)(140 * z), (int)(44 * z)); go.FitText();
                go.Click += delegate { ShowWelcome(); };
                homeStart.Controls.AddRange(new Control[] { a, b, go });
                homeStart.Resize += delegate
                {
                    go.Location = new Point(homeStart.Width - go.Width - 18, (homeStart.Height - go.Height) / 2);
                    b.SetBounds(20, a.Bottom + 4, Math.Max(10, go.Left - 30), (int)(24 * z));
                };
                homeColumn.Controls.Add(homeStart);
            }

            // 자주 쓴 3개
            homeTopLabel = new Label { Text = "자주 쓴 기능", Font = Theme.Bold(11f * z), ForeColor = PhoneUi.Look.Ink, Height = (int)(28 * z), TextAlign = ContentAlignment.BottomLeft };
            homeColumn.Controls.Add(homeTopLabel);
            foreach (GuideInfo g in TopThree())
            {
                PhoneUi.Tile t = new PhoneUi.Tile { Text = ShortTitle(g.Title), Zoom = z, Tag = g, BackColor = PhoneUi.Look.Card };
                t.AccessibleName = g.Title;
                PhoneUi.PillButton go = PhoneUi.PillButton.Soft("지금 해보기"); go.Icon = "";
                go.Font = Theme.Bold(9.5f * z); go.Size = new Size((int)(104 * z), (int)(34 * z)); go.FitText();
                go.AccessibleName = g.Title + " 지금 해보기";
                GuideInfo info = g;
                go.Click += delegate { TryGuide(info); };
                t.Controls.Add(go);
                tips.SetToolTip(go, "지금 해보기");
                int full = go.Width;
                t.TitleRightInset = full + (int)(8 * z);
                t.Resize += delegate
                {
                    // 이름과 버튼 글이 같이 못 들어가면(좁은 화면·큰 배율) 재생 그림만(말풍선·화면 읽기 이름은 그대로)
                    bool tight = t.Width < t.TitleSpan + full;
                    go.Text = tight ? "" : "지금 해보기"; go.Icon = tight ? "play" : "";
                    go.Width = tight ? go.Height : full;
                    t.TitleRightInset = go.Width + (int)(8 * z);
                    go.Location = new Point(t.Width - go.Width - (int)(16 * z), (int)(18 * z));
                };
                t.Click += delegate { OpenGuide(info); };
                tips.SetToolTip(t, g.When);
                homeTiles.Add(t);
                homeColumn.Controls.Add(t);
            }

            // 상황별 세 묶음
            for (int gi = 0; gi < HomeGroupIds.Length; gi++)
            {
                var box = new PhoneUi.RoundCard { Fill = PhoneUi.Look.Card, Border = PhoneUi.Look.Line, Radius = 14 };
                box.Controls.Add(new Label { Text = HomeGroupNames[gi], Font = Theme.Bold(12f * z), ForeColor = PhoneUi.Look.Ink, AutoSize = true, Location = new Point((int)(18 * z), (int)(14 * z)), Tag = "head" });
                box.Tag = HomeGroupIds[gi];
                foreach (GuideInfo g in guides.Where(x => x.Group == HomeGroupIds[gi]))
                {
                    if (!GuideShown(g)) continue;
                    var row = new HomeRow(g, z);
                    GuideInfo info = g;
                    row.Click += delegate { OpenGuide(info); };
                    row.TryClick += delegate { TryGuide(info); };
                    tips.SetToolTip(row, g.When);
                    homeRows.Add(row);
                    box.Controls.Add(row);
                }
                homeGroups.Add(box);
                homeColumn.Controls.Add(box);
            }
            homeEmpty = new Label { Text = "맞는 기능이 없어요. 다른 말로 찾거나, 설정 > 화면 꾸미기에서 보일 기능을 골라 주세요.",
                ForeColor = PhoneUi.Look.Sub, Font = Theme.Font(10f * z), Height = (int)(48 * z), Visible = false };
            homeColumn.Controls.Add(homeEmpty);
            BuildHomeFound();

            BuildDetail();
            homeRefresh = delegate
            {
                UpdateHome();
                if (detailInfo != null) { FillDetail(); LayoutHome(); }
            };
            UpdateHome();
            homeScroll.ResumeLayout();
            LayoutHome();
            QueueHomeIntro();   // 12/3: 창이 아직 안 보이면 보일 때(레이아웃 확정 뒤) 재생
        }

        // ───── 홈 소개 움직임: 만들 때가 아니라 창이 실제로 보이고 배치가 끝난 뒤에 ─────
        bool homeIntroPending;
        void QueueHomeIntro()
        {
            homeIntroPending = true;
            if (IsHandleCreated && Visible && WindowState != FormWindowState.Minimized) BeginInvoke((Action)PlayHomeIntroNow);
        }
        void PlayHomeIntroNow()
        {
            if (!homeIntroPending || IsDisposed || !Visible || WindowState == FormWindowState.Minimized) return;
            if (homeTiles.Count > 0 && !homeTiles.Any(t => t.Visible)) return;   // 홈 탭이 아닐 때는 기다림(다음에 보일 때)
            homeIntroPending = false;
            LayoutHome();
            PhoneUi.Tile.PlayIntro(homeTiles);
        }
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Visible && homeScroll != null && guides.Count > 0 && windowGuideSeveral != SeveralScreens) BeginInvoke((Action)BuildHomeContent);
            if (Visible && homeIntroPending) BeginInvoke((Action)PlayHomeIntroNow);
        }
        protected override void OnResize(EventArgs e) { base.OnResize(e); if (homeIntroPending && IsHandleCreated && WindowState != FormWindowState.Minimized) BeginInvoke((Action)PlayHomeIntroNow); }

        // Windows '애니메이션 효과'·고대비·글꼴 같은 시스템 설정이 바뀌면: 움직임 다시 맞추고 카드 다시 그림(매크로 막대도 Motion.Changed 로 따라옴)
        void SystemLookChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            if (IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)delegate { Motion.Apply(); foreach (PhoneUi.Tile t in homeTiles) t.Invalidate(); }); } catch { }
        }

        // 켬/끔·단축키가 바뀌면 글자·색을 다시 맞춰요(단축키는 지금 설정값)
        void UpdateHome()
        {
            foreach (PhoneUi.Tile t in homeTiles)
            {
                GuideInfo g = (GuideInfo)t.Tag;
                t.Accent = Theme.Dark ? FeatureAccent.For(g.Title).OnDark : FeatureAccent.For(g.Title).OnLight;
                t.InkColor = PhoneUi.Look.Ink;
                t.Subtitle = g.When;
                t.KeyText = KeyChip(g);
                t.Icon = UiIcon.For(g.Title, t.Accent, (int)(22 * Theme.Zoom));
                t.Invalidate();
            }
            foreach (HomeRow r in homeRows)
            {
                bool off = !FeatureSwitch.On(GuideFeature(r.Info.Title));
                r.Refresh(off, off ? "" : KeyChip(r.Info));
            }
        }

        bool RowMatches(GuideInfo g)
        {
            string q = homeSearch == null ? "" : homeSearch.Text.Trim();
            if (q.Length == 0) return true;
            string all = ShortTitle(g.Title) + " " + g.Title + " " + g.When + " " + g.Extra + " " + Hotkeys.Fill(g.Steps);
            return FindWords.Matches(all, new string[] { ShortTitle(g.Title), g.Title, g.Extra ?? "" }, q);
        }

        // 12/3 검색: 홈 14줄에 없는 기능은 '기능 설명' 목록에서 찾아 아래에 보여 줘요
        const int HomeFoundMax = 8;
        PhoneUi.RoundCard homeFound;
        Label homeFoundHead;
        readonly List<Label> homeFoundRows = new List<Label>();
        List<HelpEntry> homeFoundList = new List<HelpEntry>();

        void BuildHomeFound()
        {
            float z = Theme.Zoom;
            homeFoundRows.Clear(); homeFoundList.Clear();
            homeFound = new PhoneUi.RoundCard { Fill = PhoneUi.Look.Card, Border = PhoneUi.Look.Line, Radius = 14, Visible = false };
            homeFoundHead = new Label { Font = Theme.Bold(11f * z), ForeColor = PhoneUi.Look.Ink, BackColor = PhoneUi.Look.Card, Location = new Point((int)(16 * z), (int)(12 * z)), Height = (int)(26 * z), AutoSize = false };
            homeFound.Controls.Add(homeFoundHead);
            for (int i = 0; i < HomeFoundMax; i++)
            {
                int at = i;
                var l = new Label { Font = Theme.Font(10f * z), ForeColor = PhoneUi.Look.Ink, BackColor = PhoneUi.Look.Card, AutoEllipsis = true, UseMnemonic = false, Cursor = Cursors.Hand, TextAlign = ContentAlignment.MiddleLeft, Visible = false };
                l.Click += delegate { if (at < homeFoundList.Count) HelpForm.OpenFor(homeFoundList[at].Name); };
                homeFoundRows.Add(l);
                homeFound.Controls.Add(l);
            }
            homeColumn.Controls.Add(homeFound);
        }

        // 놓은 높이(보일 것이 없으면 0)
        int LayoutHomeFound(int width, bool on)
        {
            float z = Theme.Zoom;
            string q = homeSearch == null ? "" : homeSearch.Text.Trim();
            var shownTitles = new HashSet<string>(homeRows.Where(r => on && RowMatches(r.Info)).SelectMany(r => new string[] { r.Info.Title, ShortTitle(r.Info.Title) }));
            homeFoundList = !on ? new List<HelpEntry>() : HelpTable.All.Where(e => !shownTitles.Contains(e.Name) && HelpTable.Matches(e, q))
                .OrderByDescending(e => FindWords.Matches(string.Join(" ", e.Names), e.Names, q)).ToList();
            if (homeFoundList.Count == 0) return 0;
            int inner = width - (int)(32 * z), y = (int)(42 * z), line = (int)(30 * z);
            homeFoundHead.Width = inner;
            homeFoundHead.Text = "기능 설명에서 찾은 것 " + homeFoundList.Count + "개" + (homeFoundList.Count > HomeFoundMax ? " (앞 " + HomeFoundMax + "개)" : "") + " · 누르면 설명이 열려요";
            for (int i = 0; i < homeFoundRows.Count; i++)
            {
                Label l = homeFoundRows[i];
                l.Visible = i < homeFoundList.Count;
                if (i >= homeFoundList.Count) continue;
                HelpEntry e = homeFoundList[i];
                l.Text = "›  " + e.Name + "  —  " + e.What;
                tips.SetToolTip(l, e.Tip);
                l.SetBounds((int)(16 * z), y, inner, line);
                y += line;
            }
            return y + (int)(10 * z);
        }

        void LayoutHome()
        {
            if (homeColumn == null || homeScroll == null || homeColumn.IsDisposed || homeDetail == null || homeHello == null) return;
            float z = Theme.Zoom;
            int avail = homeScroll.ClientSize.Width;
            int w = Math.Max(300, Math.Min((int)(1180 * z), avail - 40));
            int y = 18, gap = (int)(12 * z);
            bool detail = detailInfo != null;
            bool searching = homeSearch != null && homeSearch.Text.Trim().Length > 0;
            homeColumn.SuspendLayout();
            homeHelp.Location = new Point(w - homeHelp.Width, y + (homeHello.Height - homeHelp.Height) / 2);
            homeHello.SetBounds(2, y, Math.Max(100, w - homeHelp.Width - 10), homeHello.Height); y = homeHello.Bottom + 6;
            homeSearchCard.Visible = !detail;
            homeDeadline.Visible = !detail && !searching;
            // 창이 아직 안 보일 때 Visible 은 늘 false 라, 보일지 여부는 같은 조건으로 따로 계산해요(12/3)
            bool startOn = homeStart != null && !detail && !searching;
            bool newsOn = homeNews != null && !detail && !searching && Store.Get("홈새소식닫음", "") != HomeNewsId;
            if (homeStart != null) homeStart.Visible = startOn;
            if (homeNews != null) homeNews.Visible = newsOn;
            homeDetail.Visible = detail;
            bool showTop = !detail && !searching && homeTiles.Count > 0;
            homeTopLabel.Visible = showTop;
            foreach (PhoneUi.Tile t in homeTiles) t.Visible = showTop;
            if (detail)
            {
                foreach (PhoneUi.RoundCard box in homeGroups) box.Visible = false;
                homeEmpty.Visible = false;
                homeFound.Visible = false;
                int h = LayoutDetail(Math.Min(w, (int)(860 * z)));
                homeDetail.SetBounds(0, y, Math.Min(w, (int)(860 * z)), h); y = homeDetail.Bottom;
            }
            else
            {
                homeSearchCard.SetBounds(0, y, w, homeSearchCard.Height); y = homeSearchCard.Bottom + 14;
                if (!searching) { homeDeadline.SetBounds(0, y, w, homeDeadline.Height); y = homeDeadline.Bottom + gap; }
                if (newsOn) { homeNews.SetBounds(0, y, w, homeNews.Height); y = homeNews.Bottom + 14; }
                if (startOn) { homeStart.SetBounds(0, y, w, homeStart.Height); y = homeStart.Bottom + 14; }
                if (showTop)
                {
                    homeTopLabel.SetBounds(2, y, w, homeTopLabel.Height); y = homeTopLabel.Bottom + 6;
                    int cols = w >= (int)(720 * z) ? 3 : 1;
                    int tw = (w - (cols - 1) * gap) / cols, th = homeTiles[0].PreferredHeight;
                    for (int i = 0; i < homeTiles.Count; i++)
                        homeTiles[i].SetBounds((i % cols) * (tw + gap), y + (i / cols) * (th + gap), tw, th);
                    y += ((homeTiles.Count + cols - 1) / cols) * (th + gap) + 4;
                }
                // 묶음: 넓으면 세 줄 나란히(높이 맞춤) · 좁으면 두 줄 · 아주 좁으면 한 줄
                int gcols = w >= (int)(840 * z) ? 3 : (w >= (int)(560 * z) ? 2 : 1);
                int gw = (w - (gcols - 1) * gap) / gcols;
                int shown = 0, rowTop = y, rowH = 0, col = 0;
                var line = new List<PhoneUi.RoundCard>();
                foreach (PhoneUi.RoundCard box in homeGroups)
                {
                    int h = LayoutGroup(box, gw);
                    if (h == 0) { box.Visible = false; continue; }
                    box.Visible = true; shown++;
                    box.SetBounds(col * (gw + gap), rowTop, gw, h);
                    line.Add(box); rowH = Math.Max(rowH, h);
                    if (++col == gcols)
                    {
                        foreach (PhoneUi.RoundCard b in line) b.Height = rowH;
                        rowTop += rowH + gap; rowH = 0; col = 0; line.Clear();
                    }
                }
                foreach (PhoneUi.RoundCard b in line) b.Height = rowH;
                y = rowTop + (rowH > 0 ? rowH + gap : 0);
                int fh = LayoutHomeFound(w, searching);
                homeFound.Visible = fh > 0;
                if (fh > 0) { homeFound.SetBounds(0, y, w, fh); y = homeFound.Bottom + gap; }
                homeEmpty.Visible = shown == 0 && fh == 0;
                if (shown == 0 && fh == 0) { homeEmpty.SetBounds(2, y, w, homeEmpty.Height); y = homeEmpty.Bottom; }
            }
            homeColumn.ResumeLayout();
            homeColumn.Size = new Size(w, y + 24);
            int x0 = Math.Max(20, (avail - w) / 2);
            homeColumn.Location = new Point(x0 + homeScroll.AutoScrollPosition.X, homeScroll.AutoScrollPosition.Y);
            homeScroll.AutoScrollMinSize = new Size(0, homeColumn.Height);
        }

        // 묶음 안 줄 놓기 → 묶음 높이(보일 줄이 없으면 0)
        int LayoutGroup(PhoneUi.RoundCard box, int width)
        {
            float z = Theme.Zoom;
            Control head = box.Controls.Cast<Control>().First(c => "head".Equals(c.Tag));
            int y = head.Bottom + (int)(8 * z), any = 0, inner = width - (int)(16 * z);
            foreach (HomeRow r in box.Controls.OfType<HomeRow>())
            {
                bool match = RowMatches(r.Info);   // 창이 아직 안 보일 때 r.Visible 은 늘 false 라 따로 계산
                r.Visible = match;
                if (!match) continue;
                int h = r.HeightFor(inner);
                r.SetBounds((int)(8 * z), y, inner, h);
                y += h + (int)(2 * z); any++;
            }
            return any == 0 ? 0 : y + (int)(10 * z);
        }

        void ShowHomeTiles()
        {
            if (detailInfo == null) return;
            detailInfo = null;
            homeScroll.AutoScrollPosition = Point.Empty;
            LayoutHome();
            PhoneUi.Tile.PlayIntro(homeTiles);
            if (homeSearch != null) homeSearch.Focus();
        }

        // ───── 설정 › 화면 꾸미기 › 움직임 고르기(시안 D) ─────
        void AddMotionSettings(SettingsForm f)
        {
            f.AddHeading("움직임 고르기", "\uE768", "홈의 움직임을 켜고 끄고 빠르기를 정해요", "화면이 어지럽거나 PC가 느릴 때", true);
            f.AddNote("마음에 드는 움직임만 켜요. 아래 미리보기 카드에 마우스를 올리거나 눌러 보세요. 창이 안 보이거나 작게 줄이면 움직임은 멈춰요. "
                + "Windows 설정 › 접근성 › 시각 효과 › '애니메이션 효과'를 끄면 여기도 모두 꺼져요."
                + (Motion.WindowsAllows ? "" : "\n지금은 Windows 애니메이션 효과가 꺼져 있어서 움직임이 나오지 않아요."));
            f.AddCheck("모든 움직임", "움직임.전체", true, "끄면 아래 움직임이 모두 멈춰요. 홈은 처음부터 다 보이고, 카드는 색만 바뀌어요.");
            f.AddChoice("빠르기", "움직임.빠르기", "보통", Motion.Speeds, "빠름 · 보통 · 느림 (미리보기 '다시 보기'로 확인)");
            foreach (Motion.Effect e in Motion.Effects) f.AddCheck(e.Name + " — " + e.When, "움직임." + e.Id, true, null);
            var preview = new MotionPreview(f.Tips);
            f.AddControl(preview);
            f.AddPreview(preview.Refresh);   // 켬/끔·빠르기를 바꾸면 바로 다시 그림
        }

        // 미리보기: 카드 3장(올림·누름을 직접 해 봄) + [다시 보기](차례로 떠오르기)
        sealed class MotionPreview : Panel
        {
            readonly List<PhoneUi.Tile> cards = new List<PhoneUi.Tile>();
            internal MotionPreview(ToolTip tips)
            {
                Size = new Size(620, 196); Margin = new Padding(0, 6, 0, 12);
                BackColor = Theme.Panel;
                string[] names = { "화면 캡처", "문장 넣기", "날짜 넣기" };
                for (int i = 0; i < names.Length; i++)
                {
                    Color a = Theme.Dark ? FeatureAccent.For(names[i]).OnDark : FeatureAccent.For(names[i]).OnLight;
                    var t = new PhoneUi.Tile { Text = names[i], Subtitle = "올려 보고 눌러 보세요", KeyText = "", Accent = a,
                        CardColor = Soft.Second, InkColor = Theme.Ink, SubColor = Theme.Sub,
                        LineColor = Theme.Line, DimColor = Theme.Back, NoChipRow = true };
                    t.Icon = UiIcon.For(names[i], a, 22);
                    t.SetBounds(i * 200, 0, 190, t.PreferredHeight);
                    cards.Add(t); Controls.Add(t);
                }
                var again = Ui.SubButton("▶ 다시 보기", new Rectangle(0, 150, 130, 34));
                Tag = (Action<int>)delegate(int w)   // 설정 카드 폭에 맞춤
                {
                    Width = Math.Min(620, w);
                    int each = (Width - 20) / 3;
                    for (int i = 0; i < cards.Count; i++) cards[i].SetBounds(i * (each + 10), 0, each, cards[i].Height);
                };
                again.Click += delegate { Motion.Apply(); PhoneUi.Tile.PlayIntro(cards); };
                tips.SetToolTip(again, "고른 빠르기로 '차례로 떠오르기'를 다시 보여 줘요.");
                Controls.Add(again);
                VisibleChanged += delegate { if (Visible) { Motion.Apply(); PhoneUi.Tile.PlayIntro(cards); } };
            }
            internal new void Refresh() { Motion.Apply(); foreach (PhoneUi.Tile t in cards) t.Invalidate(); }
        }

        // 묶음 안 한 줄: 아이콘 · 이름 · 단축키 칩 · 언제 쓰나요(두 줄까지) · + 더 있는 것 · [지금 해보기]
        // 움직임 없음(마우스 올리면 바탕색만) → 줄이 많아도 타이머 0개
        internal sealed class HomeRow : Control
        {
            internal readonly GuideInfo Info;
            internal event EventHandler TryClick;   // [지금 해보기]는 따로 창(손잡이)을 만들지 않고 줄 안에 그려요
            internal readonly string TryText;
            readonly float z;
            bool hover, hoverBtn, off;
            string chip = "";
            Bitmap icon;
            Color accent;

            internal HomeRow(GuideInfo g, float zoom)
            {
                Info = g; z = zoom;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
                Fonts(z);
                Font = bodyFont;
                Cursor = Cursors.Hand;
                TabStop = true;
                TryText = g.Try.Length > 0 ? g.Try : g.Act != null ? "지금 해보기" : "쓰는 법";
                AccessibleRole = AccessibleRole.PushButton;
                AccessibleName = g.Title;
                AccessibleDescription = g.When + (g.Act != null ? " · Enter 쓰는 법 · Ctrl+Enter " + TryText : "");
            }

            // 줄마다 글꼴을 만들지 않고 같은 크기끼리 나눠 써요(GDI 아끼기)
            static float fontZoom = -1f;
            static Font bodyFont, titleFont, smallFont, btnFont;
            static void Fonts(float zoom)
            {
                if (zoom == fontZoom) return;
                fontZoom = zoom;
                bodyFont = Theme.Font(9.5f * zoom); titleFont = Theme.Bold(10.5f * zoom);
                smallFont = Theme.Font(9f * zoom); btnFont = Theme.Bold(9f * zoom);
            }
            Font TitleFont { get { return titleFont; } }
            Font SmallFont { get { return smallFont; } }
            Size BtnSize { get { return new Size((int)(96 * z), (int)(32 * z)); } }
            Rectangle BtnRect { get { Size b = BtnSize; return new Rectangle(Width - b.Width - (int)(8 * z), (Height - b.Height) / 2, b.Width, b.Height); } }

            internal bool Off { get { return off; } }
            internal string Chip { get { return chip; } }

            internal void Refresh(bool isOff, string keyText)
            {
                off = isOff; chip = keyText ?? "";
                FeatureAccent fa = FeatureAccent.For(Info.Title);
                accent = Theme.Dark ? fa.OnDark : fa.OnLight;
                icon = UiIcon.For(Info.Title, accent, (int)(20 * z));   // 함께 쓰는 저장본이라 여기서 버리지 않아요(버리면 다음 그리기에서 빨간 X)
                BackColor = PhoneUi.Look.Card;
                Invalidate();
            }

            int TextLeft { get { return (int)(52 * z); } }
            int TextWidth(int width) { return Math.Max(40, width - TextLeft - BtnSize.Width - (int)(16 * z)); }

            internal int HeightFor(int width)
            {
                int tw = TextWidth(width);
                const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
                int h = (int)(10 * z) + TextRenderer.MeasureText("가", TitleFont).Height + 2;
                int line = TextRenderer.MeasureText("가", Font).Height;
                h += Math.Min(line * 2, TextRenderer.MeasureText(Info.When, Font, new Size(tw, 999), wrap).Height);
                if (Info.Extra.Length > 0) h += TextRenderer.MeasureText(Info.Extra, SmallFont, new Size(tw, 999), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
                return Math.Max(h + (int)(10 * z), BtnSize.Height + (int)(16 * z));
            }

            internal void PressTry() { if (TryClick != null) TryClick(this, EventArgs.Empty); }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hover = hoverBtn = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseMove(MouseEventArgs e)
            {
                bool b = BtnRect.Contains(e.Location);
                if (b != hoverBtn) { hoverBtn = b; Invalidate(BtnRect); }
                base.OnMouseMove(e);
            }
            protected override void OnMouseClick(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && BtnRect.Contains(e.Location)) { PressTry(); return; }
                base.OnMouseClick(e);
            }
            protected override void OnClick(EventArgs e)
            {
                MouseEventArgs m = e as MouseEventArgs;
                if (m != null && BtnRect.Contains(m.Location)) return;   // 버튼 자리는 OnMouseClick 이 맡음
                base.OnClick(e);
            }
            protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
            protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
            protected override void OnKeyDown(KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Enter && e.Control) { e.Handled = true; PressTry(); return; }
                if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); return; }
                base.OnKeyDown(e);
            }
            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                Color card = PhoneUi.Look.Card;
                g.Clear(Parent != null ? Parent.BackColor : card);
                if (hover || Focused)
                    using (var path = PhoneUi.Look.Round(new Rectangle(0, 0, Width - 1, Height - 1), (int)(10 * z)))
                    using (var b = new SolidBrush(PhoneUi.Look.Mix(accent, card, Theme.Dark ? 0.84 : 0.92)))
                    {
                        g.FillPath(b, path);
                        if (Focused) using (var p = new Pen(accent, 1.5f)) g.DrawPath(p, path);
                    }
                Color ink = off ? PhoneUi.Look.Sub : PhoneUi.Look.Ink, sub = PhoneUi.Look.Sub;
                // 아이콘 동그라미
                int d = (int)(34 * z), top = (int)(10 * z);
                using (var b = new SolidBrush(PhoneUi.Look.Mix(accent, card, Theme.Dark ? 0.78 : 0.86))) g.FillEllipse(b, (int)(8 * z), top, d, d);
                if (icon != null) g.DrawImage(icon, (int)(8 * z) + (d - icon.Width) / 2, top + (d - icon.Height) / 2);
                int x = TextLeft, tw = TextWidth(Width), y = (int)(8 * z);
                string title = ShortTitle(Info.Title) + (off ? " (꺼짐)" : "");
                Size ts = TextRenderer.MeasureText(title, TitleFont);
                const TextFormatFlags one = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, title, TitleFont, new Rectangle(x, y, Math.Min(ts.Width, tw), ts.Height), ink, one);
                if (chip.Length > 0 && ts.Width + 8 < tw)
                {
                    Size cs = TextRenderer.MeasureText(chip, SmallFont);
                    int cw = Math.Min(cs.Width + 8, tw - ts.Width - 8);
                    if (cw > 24)
                    {
                        var r = new Rectangle(x + ts.Width + 6, y + (ts.Height - cs.Height) / 2 - 1, cw, cs.Height + 2);
                        using (var path = PhoneUi.Look.Round(r, r.Height / 2))
                        using (var b = new SolidBrush(PhoneUi.Look.Card2))
                        using (var p = new Pen(PhoneUi.Look.Line)) { g.FillPath(b, path); g.DrawPath(p, path); }
                        TextRenderer.DrawText(g, chip, SmallFont, r, sub, one | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                    }
                }
                y += ts.Height + 2;
                int line = TextRenderer.MeasureText("가", Font).Height;
                int wh = Math.Min(line * 2, TextRenderer.MeasureText(Info.When, Font, new Size(tw, 999), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height);
                TextRenderer.DrawText(g, Info.When, Font, new Rectangle(x, y, tw, wh), sub, TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                y += wh;
                if (Info.Extra.Length > 0)
                    TextRenderer.DrawText(g, Info.Extra, SmallFont, new Rectangle(x, y, tw, line), sub, one);
                // [지금 해보기] (해 볼 게 없으면 [쓰는 법]) — 줄마다 있는 버튼이라 '주' 색을 쓰지 않고 보통(해 볼 것)·조용(설명)
                Rectangle br = BtnRect;
                Color fill, text, mark;
                PhoneUi.CButton.Tones(Info.Act != null ? PhoneUi.Kind.Normal : PhoneUi.Kind.Quiet, hoverBtn, false, true, out fill, out text, out mark);
                PhoneUi.Look.FillRound(g, fill, br, br.Height / 4f);
                TextRenderer.DrawText(g, TryText, btnFont, br, text,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }

    }
    // 🎞 움직임 고르기(설정 › 화면 꾸미기): 효과별 켬/끔 · 빠르기 · 모두 끄기
    // Windows '애니메이션 효과'(SPI_GETCLIENTAREAANIMATION)·시각 효과·고대비가 꺼져 있으면 모두 꺼요.
    internal static class Motion
    {
        internal sealed class Effect
        {
            internal readonly string Id, Name, When;
            internal Effect(string id, string name, string when) { Id = id; Name = name; When = when; }
        }
        internal static readonly Effect[] Effects =
        {
            new Effect("intro", "차례로 떠오르기", "홈을 열 때 카드가 하나씩 나타나요"),
            new Effect("lift", "살짝 들리기", "마우스를 올리면 카드가 떠올라요"),
            new Effect("press", "눌림 표시", "누르면 카드가 살짝 들어가요"),
            new Effect("pulse", "매크로 막대 숨쉬기", "매크로가 도는 동안 아래 막대가 천천히 밝아졌다 어두워져요"),
            new Effect("sheen", "올림 빛 스침", "마우스를 버튼에 올리면 빛이 한 번 지나가요"),
            new Effect("done", "끝남 체크", "저장·복사·캡처가 잘 끝나면 알림에 체크가 그려져요"),
            new Effect("open", "나타남·사라짐", "문장 고르기 판과 알림이 스르륵 나타나요"),
            new Effect("slide", "토글 밀기", "설정을 켜고 끌 때 손잡이가 미끄러져요"),
        };
        internal static readonly string[] Speeds = { "빠름", "보통", "느림" };

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);
        const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

        internal static bool WindowsAllows { get { return PhoneUi.Tile.WindowsAllows; } }   // 카드와 같은 조건(한 곳에서)
        internal static bool AllOn { get { return Store.GetBool("움직임.전체", true); } }
        internal static bool EffectOn(string id) { return Store.GetBool("움직임." + id, true); }
        internal static bool On(string id) { return AllOn && EffectOn(id) && WindowsAllows; }
        internal static float Speed
        {
            get
            {
                string v = Store.Get("움직임.빠르기", "보통");
                return v == "빠름" ? 0.6f : (v == "느림" ? 1.7f : 1f);
            }
        }
        // 12/3: 카드는 설정값을 그때그때 읽어요(MotionLive·SpeedLive) → 설정·Windows 설정을 바꾸면 다음 그리기부터 바로.
        // Changed: 이미 떠 있는 매크로 막대처럼 타이머를 가진 것들이 다시 맞추라는 알림
        internal static event Action Changed;
        internal static void Apply()
        {
            PhoneUi.Tile.Motion = AllOn && WindowsAllows;
            PhoneUi.Tile.Allow = EffectOn;
            PhoneUi.Tile.Speed = Speed;
            PhoneUi.Tile.MotionLive = delegate { return AllOn && !Anim.IsBusy; };
            if (Anim.Home == 0) Anim.Home = Environment.CurrentManagedThreadId;
            PhoneUi.PillButton.Entered = Anim.Enter;
            PhoneUi.ToggleBox.Flipped = Anim.Flip;
            PhoneUi.Tile.SpeedLive = delegate { return Speed; };
            Action a = Changed; if (a != null) try { a(); } catch { }
        }
    }

    // 짧은 움직임 시계(12/7 C안): 움직일 때만 타이머 1개(24ms)가 돌고 끝나면 없애요(쉴 때 CPU 0).
    // 꺼짐(모두 끄기·그 효과 끔·Windows 애니메이션 끔·고대비·매크로 재생 중)이면 타이머 없이 끝 모양으로 바로.
    // 열쇠 = 컨트롤+효과: 같은 것이 다시 오면 앞의 것을 바꿔요. 일(저장·붙여넣기)은 움직임을 기다리지 않아요.
    internal static class Anim
    {
        sealed class Job { internal Control Owner; internal string Id; internal long Start; internal int Ms; internal Action<float> Step; internal Action Done; }
        static readonly List<Job> jobs = new List<Job>();
        static System.Windows.Forms.Timer clock;
        internal static Func<bool> Busy;                       // 매크로 재생 중인지
        internal static int Home;                              // 화면 일꾼 번호: 다른 일꾼에서 부르면 시계가 안 돌 수 있어 바로 끝 모양
        internal static bool IsBusy { get { return Busy != null && Busy(); } }
        internal static int Active { get { return jobs.Count; } }
        internal static bool Running { get { return clock != null; } }
        internal static bool Can(string id) { return Motion.On(id) && !IsBusy; }
        static float Ease(float t) { float u = 1f - t; return 1f - u * u * u; }

        internal static void Run(Control owner, string id, int ms, Action<float> step, Action done = null)
        {
            jobs.RemoveAll(j => j.Owner == owner && j.Id == id);
            if (!Can(id) || owner.IsDisposed || Home != 0 && Home != Environment.CurrentManagedThreadId) { End(step, done); return; }
            jobs.Add(new Job { Owner = owner, Id = id, Start = Stopwatch.GetTimestamp(),
                Ms = (int)Math.Max(80, Math.Min(400, ms * Motion.Speed)), Step = step, Done = done });
            try { step(0f); } catch { }
            if (clock != null) return;
            clock = new System.Windows.Forms.Timer { Interval = 24 };
            clock.Tick += delegate { Tick(); };
            clock.Start();
        }
        static void End(Action<float> step, Action done)
        {
            try { step(1f); } catch { }
            if (done != null) try { done(); } catch { }
        }
        static void Tick()
        {
            long now = Stopwatch.GetTimestamp();
            foreach (Job j in jobs.ToArray())
            {
                if (!jobs.Contains(j)) continue;
                if (j.Owner.IsDisposed) { jobs.Remove(j); continue; }
                float t = (float)((now - j.Start) * 1000.0 / Stopwatch.Frequency / j.Ms);
                if (t < 1f && Can(j.Id)) { try { j.Step(Ease(t)); continue; } catch { } }
                jobs.Remove(j); End(j.Step, j.Done);
            }
            if (jobs.Count == 0 && clock != null) { clock.Stop(); clock.Dispose(); clock = null; }
        }

        // 올림 빛 스침: 들어올 때 1번. 0.6초 안에 다시 들어오면 안 해요.
        static readonly ConditionalWeakTable<Control, System.Runtime.CompilerServices.StrongBox<long>> entered =
            new ConditionalWeakTable<Control, System.Runtime.CompilerServices.StrongBox<long>>();
        internal static void Sheen(Control c, Action<float> set)
        {
            if (!Can("sheen")) return;
            var last = entered.GetValue(c, k => new System.Runtime.CompilerServices.StrongBox<long>(0));
            long now = Stopwatch.GetTimestamp();
            if (last.Value != 0 && now - last.Value < Stopwatch.Frequency * 6 / 10) return;
            last.Value = now;
            Run(c, "sheen", 240, t => { set(t >= 1f ? -1f : t); c.Invalidate(); });
        }
        internal static void Enter(PhoneUi.PillButton b)
        {
            if (b.Kind == PhoneUi.Kind.Danger || b.Kind == PhoneUi.Kind.On) return;
            Sheen(b, v => b.Sheen = v);
        }
        // 토글 밀기: 손잡이 위치만 0↔1
        internal static void Flip(PhoneUi.ToggleBox box)
        {
            if (!box.IsHandleCreated || !box.Visible) { box.Knob = -1f; return; }
            float from = box.Knob >= 0f ? box.Knob : box.Checked ? 0f : 1f, to = box.Checked ? 1f : 0f;
            Run(box, "slide", 150, t => { box.Knob = t >= 1f ? -1f : from + (to - from) * t; box.Invalidate(); });
        }
        // 체크 두 획을 길이 t 만큼 (16칸 아이콘 자리)
        internal static void DrawCheck(Graphics g, Color color, float x, float y, float side, float t)
        {
            if (t <= 0f) return;
            float s = side / 16f;
            PointF a = new PointF(x + 3 * s, y + 8.5f * s), b = new PointF(x + 6.5f * s, y + 12 * s), c = new PointF(x + 13 * s, y + 4.5f * s);
            float first = 4.95f, all = first + 9.92f, len = Math.Min(1f, t) * all;
            var mode = g.SmoothingMode; g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(color, Math.Max(1.5f, 2f * s)) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round, LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
            {
                float u = Math.Min(1f, len / first);
                PointF mid = new PointF(a.X + (b.X - a.X) * u, a.Y + (b.Y - a.Y) * u);
                if (len <= first) g.DrawLine(pen, a, mid);
                else
                {
                    float v = (len - first) / (all - first);
                    g.DrawLines(pen, new[] { a, b, new PointF(b.X + (c.X - b.X) * v, b.Y + (c.Y - b.Y) * v) });
                }
            }
            g.SmoothingMode = mode;
        }
    }
}
