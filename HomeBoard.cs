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
        internal const string HomeNewsId = "home-v1.8.1";   // 이 띠는 v1.8.1 홈 정리 소식 · [닫기] 한 번이면 다시 안 떠요(띠 글을 새로 쓸 때만 번호를 바꿔요)
        internal static readonly string[] HomeGroupIds = { "write", "screen", "repeat" };
        internal static readonly string[] HomeGroupNames = { "글 쓸 때", "화면 볼 때", "반복·시간" };
        static readonly string[] DefaultTop = { "capture", "phrase_pick", "date" };
        static readonly string[] HomeGroupIcons = { "edit", "window", "clock" };
        static readonly Color[] HomeGroupColors = { IconTile.Coral, IconTile.Blue, IconTile.Amber };
        static readonly string[] HomeGroupTips = {
            "산호색 칸: 문서·메신저에 글을 쓰거나 고칠 때 여기서 찾아요",
            "파랑 칸: 화면을 찍거나 설명하거나 창을 다룰 때 여기서 찾아요",
            "노랑 칸: 같은 일을 되풀이하거나 시각에 맞춰 할 일이 있을 때 여기서 찾아요" };
        // 아이콘·칸 색 = 묶음 색(날짜만 민트 · 꺼진 기능은 회색 타일)

        // ───── 12/17 구상안 새 배치(시안 A): 윗줄(인사말+찾기+단추 한 줄) · 한 줄 보기(실행 단추 없는 줄) · 탭을 위로. 설정 › 화면 꾸미기에서 하나씩 끄면 예전 모습 ─────
        internal static bool PlanTopBar { get { return Store.GetBool("화면.구상안.윗줄", true); } }
        internal static bool PlanSlimRows { get { return Store.GetBool("화면.구상안.줄", true); } }
        internal static bool PlanTabsTop { get { return Store.GetBool("화면.구상안.탭위", true); } }
        void ApplyHomePlanNav()
        {
            if (nav == null) return;
            bool top = PlanTabsTop;
            nav.TopEdge = top; nav.Dock = top ? DockStyle.Top : DockStyle.Bottom;
            nav.Invalidate();
        }

        readonly List<HomeRow> homeRows = new List<HomeRow>();
        readonly List<PhoneUi.RoundCard> homeGroups = new List<PhoneUi.RoundCard>();
        Label homeTopLabel;
        PhoneUi.PillButton homeDeadline, homeVersion;
        PhoneUi.RoundCard homeNews;
        FocusStrip homeFocus;   // 12/19 25분 집중 칸(FocusFail.cs)
        HashSet<GuideInfo> homeTopSet = new HashSet<GuideInfo>();   // 12/16: 위 '자주 쓴 기능' 3장은 아래 묶음에서 빼요(찾는 중에는 다시 나와요)

        // 단축키로만 있던 기능도 홈에 한 줄씩(설명은 F1 기능 설명 글을 그대로 써서 두 곳이 어긋나지 않게)
        void AddMoreGuides()
        {
            guides.Add(new GuideInfo("글 정리", "고른 글의 모양·줄 번호·빈칸을 한 번에 정리할 때",
                HowOf("text_tools", "template_fill"), null, null, new string[] { "text_tools", "template_fill" }, PhraseSettings) { Group = "write", Extra = "+ 공문·내역서 틀 넣기" });
            // 12/15 밤 묶음 3건(NightTools.cs)
            guides.Add(new GuideInfo("한/영 잘못 친 글 바로잡기", "한글로 쳐야 하는데 영문으로 쳐서 'dkssud'처럼 나왔을 때(반대도 돼요)",
                "① 잘못 나온 글을 마우스로 끌어 골라요\n② {hangul_fix} → 맞는 글자로 바로 바뀌어요 (dkssud → 안녕 · ㅗ디ㅣㅐ → hello)\n③ 잘못 바뀌었으면 Ctrl+Z로 되돌려요\n영문과 한글이 섞여 있으면 많은 쪽을 고쳐요",
                "연습칸에서 해 보기", delegate { practice.Focus(); practice.Text = "dkssud"; practice.SelectAll(); Toast.Show("연습칸에 dkssud를 적어 두고 골랐어요. 이제 " + Hotkeys.Show(Hotkeys.ById("hangul_fix")) + " 를 눌러 보세요."); },
                new string[] { "hangul_fix" }, PhraseSettings) { Group = "write" });
            guides.Add(new GuideInfo("특수기호 판", "㎡ ℃ ※ ○ 같은 기호가 자판에 없어서 찾기 힘들 때",
                "① 글 쓰던 곳을 누르고 {symbol_pick} → 기호 판이 떠요\n② 기호를 누르면 글 쓰던 곳에 바로 들어가요 (마우스를 올리면 이름이 보여요)\n③ 쓴 기호는 '최근'에 모여요. 붙여 넣기가 안 되는 곳은 '복사만 하기'를 켜세요\n④ 닫기는 [닫기] 또는 {symbol_pick}을 한 번 더",
                "판 열어 보기", delegate { practice.Focus(); SymbolForm.Open(); },
                new string[] { "symbol_pick" }, PhraseSettings) { Group = "write" });
            guides.Add(new GuideInfo("컴퓨터 끄기 예약", "퇴근·내려받기가 끝난 뒤 정한 시각에 컴퓨터를 알아서 끄고 싶을 때",
                "① [예약 창 열기] → '몇 시간 뒤' 또는 '몇 시'를 정하고 [예약하기]\n② 시각이 되면 '곧 꺼져요' 창이 60초 동안 먼저 떠요. [취소]를 누르면 안 꺼요 (10분 미루기도 돼요)\n③ 저장하지 않은 글이 있으면 Windows가 끄기를 막아요. 그래도 끄기 전에 저장해 두세요\n척척이 켜져 있는 동안에만 지켜져요",
                "예약 창 열기", PowerForm.Open, new string[0], AlarmSettings) { Group = "repeat" });
            guides.Add(new GuideInfo("빠른 메모", "통화 중이나 떠오른 걸 바로 적어 둘 때",
                HowOf("quick_memo"), "메모 열기", OpenQuickMemo, new string[] { "quick_memo" }, PhraseSettings) { Group = "write" });
            guides.Add(WindowGuide());
            // 12/7: 따로 있던 합계 검산기 · 화면 꺼짐 방지 · 자동 재실행을 척척 안으로
            guides.Add(new GuideInfo("합계 검산", "엑셀 내역서·집계표를 보내기 전에 합계가 맞는지 볼 때",
                "① [열기]를 눌러 창을 띄워요\n② .xlsx 파일을 끌어다 놓아요(원본은 읽기만 해요)\n③ 확인할 칸이 목록에 나오고, 색을 칠한 '검사본'이 옆에 저장돼요",
                "합계 검산 열기", SumCheckForm.Open, new string[0], null) { Group = "write" });
            guides.Add(new GuideInfo("화면 꺼짐 방지", "긴 내려받기·발표 중에 화면이 꺼지면 곤란할 때",
                "① [켜고 끄기]를 눌러 켜요\n② 다 쓰면 한 번 더 눌러 꺼요(척척을 끝내도 꺼져요)\n마우스를 대신 움직이지 않아요. 회사 보안의 자동 잠금은 못 막을 수 있어요",
                "켜고 끄기", delegate { SetKeepAwake(!KeepAwake.On); }, new string[0], GeneralSettings) { Group = "screen" });
            guides.Add(new GuideInfo("꺼진 프로그램 다시 켜기", "늘 켜 둘 프로그램이 가끔 저절로 꺼질 때",
                "① [열기] → 다시 켤 프로그램(.exe)을 넣어요\n② [감시 시작]을 누르면 꺼졌을 때 다시 켜요\n내가 마우스·키보드를 쓰는 중이면 손을 뗀 뒤에 켜요. 1분에 5번 넘게 꺼지면 멈춰요",
                "다시 켜기 창 열기", ReviveForm.Open, new string[0], GeneralSettings) { Group = "repeat" });
            guides.Add(new GuideInfo("아침 시작 묶음", "출근해서 쓰는 파일·폴더·주소를 함께 열 때",
                "빠른 실행에 적어 둔 항목을 체크하고 [묶음 열기]를 눌러요. 선택만 남기려면 [선택 저장]을 눌러요.",
                "아침 시작 묶음 열기", OpenMorning, new string[0], null) { Group = "repeat" });
        }

        // 12/3 묶음3(굳이 4): 모니터가 1대면 '다음 모니터로'는 쓸 데가 없어서 화면에서만 숨겨요(단축키 동작·저장값은 그대로)
        internal static int? ScreenCountForTest;
        internal static bool SeveralScreens { get { return (ScreenCountForTest ?? Screen.AllScreens.Length) > 1; } }
        internal static bool KeyShownHere(string id) { return id != "win_monitor" || SeveralScreens; }
        bool windowGuideSeveral;
        GuideInfo WindowGuide()
        {
            windowGuideSeveral = SeveralScreens;
            string[] ids = new string[] { "win_top", "win_dim", "win_monitor", "win_layout", "win_side" }.Where(KeyShownHere).ToArray();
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

        bool GuideShown(GuideInfo g) { return Store.GetBool("화면.타일." + g.Title, !g.DefaultOff) && Extras4.HomeAllows(g.Title); }   // 초보자 모드: 핵심만(Extras4.cs)

        // 12/3 묶음3(굳이 1): 흩어져 있던 도움말(기능 설명 · 단축키 모음 · 처음 안내)을 '❓ 도움말' 하나로
        internal const string HomeHelpText = "❓ 도움말";
        // 12/16: 홈 카드(자주 쓴 기능 · 묶음 줄) 버튼 말은 이 둘뿐 — 해 볼 수 있으면 '실행' · 설명만 있으면 '쓰는 법'
        internal const string RunText = "실행", ReadText = "쓰는 법";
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
            m.Items.Add(AppVersion.MenuText, null, delegate { ChangeLogForm.Open(null); });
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
            homeVersion = PhoneUi.PillButton.Soft(AppVersion.Label); homeVersion.Font = Theme.Font(9f * z); homeVersion.Height = (int)(36 * z); homeVersion.Icon = ""; homeVersion.FitText();
            homeVersion.Click += delegate { ChangeLogForm.Open(null); };
            HelpTable.Bind(homeVersion, tips, delegate { return "누르면 바뀐 내용을 보여 줘요"; });
            homeColumn.Controls.Add(homeVersion);
            homeColumn.Controls.Add(homeHello);

            // 12/16: 온 폭 회색 막대(검색 결과처럼 보임) 대신 맨 위 오른쪽의 작은 단추
            homeDeadline = PhoneUi.PillButton.Soft(DeadlineForm.Short()); homeDeadline.Icon = "";
            homeDeadline.Font = Theme.Font(9f * z); homeDeadline.Height = (int)(32 * z);
            Action labelDeadline = delegate
            {
                int before = homeDeadline.Width;
                homeDeadline.Text = DeadlineForm.Short(); homeDeadline.AccessibleName = DeadlineForm.Summary();
                homeDeadline.Width = (int)(60 * z); homeDeadline.FitText();
                if (before != homeDeadline.Width && homeDeadline.Parent != null) LayoutHome();   // 글자 길이가 달라지면 자리도 다시
            };
            labelDeadline();
            homeDeadline.Click += delegate
            {
                using (var editor = new DeadlineForm()) editor.ShowDialog(this);
                labelDeadline();
            };
            HelpTable.Bind(homeDeadline, tips, delegate { return "마감일까지 며칠 남았는지 보여 줘요. 누르면 마감일을 바꿀 수 있어요. " + DeadlineForm.Summary(); });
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
                Label nt = new Label { Text = "✨ 새로 생긴 것 (v1.36.2 · 2026-12-19) · 대시보드 모든 기능 아이콘을 새로 그리고 25분 집중 타이머·돋보기·시각 연출 4종을 맞췄어요.", Font = Theme.Font(10f * z), ForeColor = PhoneUi.Look.Ink, AutoEllipsis = true, UseMnemonic = false };
                PhoneUi.PillButton go = PhoneUi.PillButton.Soft("홈 움직임 고르기"); go.Font = Theme.Bold(9.5f * z); go.Size = new Size((int)(124 * z), (int)(36 * z)); go.FitText();
                PhoneUi.PillButton close = PhoneUi.PillButton.Soft("닫기"); close.Font = Theme.Bold(9.5f * z); close.Size = new Size((int)(70 * z), (int)(36 * z)); close.FitText();
                go.Click += delegate { OpenSettings(SettingsGroup.Look); };
                close.Click += delegate { Store.Set("홈새소식닫음", HomeNewsId); if (homeNews != null) { homeNews.Visible = false; LayoutHome(); } };
                tips.SetToolTip(go, "설정 › 화면 꾸미기의 '움직임 고르기'를 열어요. 홈 카드가 움직이는 방식을 하나씩 켜고 꺼요.");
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

            // 12/19: 25분 집중 칸(남은 시간 + 진행선 · 끝나면 오른쪽 아래 작은 카드)
            homeFocus = new FocusStrip(tips); FocusCard.Hook();
            homeColumn.Controls.Add(homeFocus);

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
            List<GuideInfo> topThree = TopThree();
            homeTopSet = new HashSet<GuideInfo>(topThree);
            foreach (GuideInfo g in topThree)
            {
                PhoneUi.Tile t = new PhoneUi.Tile { Text = ShortTitle(g.Title), Zoom = z, Tag = g, BackColor = PhoneUi.Look.Card };
                t.AccessibleName = g.Title;
                string runText = g.Act != null ? RunText : ReadText;   // 12/16: 카드 버튼 말은 '실행'으로 하나
                PhoneUi.PillButton go = PhoneUi.PillButton.Soft(runText); go.Icon = "";
                go.Font = Theme.Bold(9.5f * z); go.Size = new Size((int)(76 * z), (int)(34 * z)); go.FitText();
                go.AccessibleName = g.Title + " " + runText;
                GuideInfo info = g;
                go.Click += delegate { TryGuide(info); };
                t.Controls.Add(go);
                AddSnipChip(t, g, z);
                tips.SetToolTip(go, g.Act != null ? "바로 실행해요" : "쓰는 법을 보여 줘요");
                int full = go.Width;
                t.TitleRightInset = full + (int)(8 * z);
                t.Resize += delegate
                {
                    // 이름과 버튼 글이 같이 못 들어가면(좁은 화면·큰 배율) 재생 그림만(말풍선·화면 읽기 이름은 그대로)
                    bool tight = t.Width < t.TitleSpan + full;
                    go.Text = tight ? "" : runText; go.Icon = tight ? "play" : "";
                    go.Width = tight ? go.Height : full;
                    t.TitleRightInset = go.Width + (int)(8 * z);
                    go.Location = new Point(t.Width - go.Width - (int)(16 * z), (int)(18 * z));
                };
                t.Click += delegate { TryGuide(info); };   // 12/16: 카드 어디를 눌러도 [실행]과 같아요
                tips.SetToolTip(t, g.When + (g.Act != null ? " · 누르면 실행해요" : ""));
                homeTiles.Add(t);
                Extras4.Hover(t, g.Title, tips, g.When, g.Steps);   // 마우스 올림 시범
                homeColumn.Controls.Add(t);
            }

            // 상황별 세 묶음
            for (int gi = 0; gi < HomeGroupIds.Length; gi++)
            {
                var box = new PhoneUi.RoundCard { Fill = PhoneUi.Look.Card, Border = PhoneUi.Look.Line, Radius = 14 };
                box.Band = HomeGroupColors[gi];
                int hs = (int)(24 * z);
                var mark = new PictureBox { Image = IconTile.Get(HomeGroupIcons[gi], HomeGroupColors[gi], hs), Size = new Size(hs, hs), Location = new Point((int)(14 * z), (int)(15 * z)), BackColor = PhoneUi.Look.Card, AccessibleName = HomeGroupNames[gi] + " 아이콘" };
                var headText = new Label { Text = HomeGroupNames[gi], Font = Theme.Bold(12f * z), ForeColor = PhoneUi.Look.Ink, AutoSize = true, Location = new Point(mark.Right + (int)(8 * z), (int)(15 * z)), Tag = "head" };
                tips.SetToolTip(mark, HomeGroupTips[gi]); tips.SetToolTip(headText, HomeGroupTips[gi]);
                box.Controls.Add(mark); box.Controls.Add(headText);
                box.Tag = HomeGroupIds[gi];
                foreach (GuideInfo g in guides.Where(x => x.Group == HomeGroupIds[gi]))
                {
                    if (!GuideShown(g)) continue;
                    var row = new HomeRow(g, z);
                    GuideInfo info = g;
                    row.Click += delegate { TryGuide(info); };   // 12/16: 줄 어디를 눌러도 [실행]과 같아요(해 볼 게 없으면 쓰는 법만 열려요)
                    row.TryClick += delegate { TryGuide(info); };
                    tips.SetToolTip(row, g.When + (g.Act != null ? " · 누르면 실행해요" : ""));
                    AddSnipChip(row, g, z);
                    homeRows.Add(row);
                    Extras4.Hover(row, g.Title, tips, g.When, g.Steps);   // 마우스 올림 시범
                    box.Controls.Add(row);
                }
                homeGroups.Add(box);
                homeColumn.Controls.Add(box);
            }
            homeEmpty = new Label { Text = "맞는 기능이 없어요. 다른 말로 찾거나, 설정 > 화면 꾸미기에서 보일 기능을 골라 주세요.",
                ForeColor = PhoneUi.Look.Sub, Font = Theme.Font(10f * z), Height = (int)(48 * z), Visible = false };
            homeColumn.Controls.Add(homeEmpty);
            BuildHomeExpand();   // 초보자 모드의 [전체 기능 펼치기]
            BuildHomeFound();

            BuildDetail();
            homeRefresh = delegate
            {
                UpdateHome();
                if (detailInfo != null) FillDetail();
                LayoutHome();   // 12/16: 단축키 글자 길이가 바뀌면 줄 높이(단축키가 아랫줄로 내려가는지)도 달라져요
            };
            UpdateHome();
            homeScroll.ResumeLayout();
            LayoutHome();
            QueueHomeIntro();   // 12/3: 창이 아직 안 보이면 보일 때(레이아웃 확정 뒤) 재생
        }

        // 12/16: Win+Shift+S 칩은 '화면 캡처' 칸(위 3장 또는 아래 줄)에만. 보일지는 LayoutHome 이 정해요
        void AddSnipChip(Control slot, GuideInfo g, float z)
        {
            if (!g.KeyIds.Contains("capture")) return;
            var chip = new SnipKeyChip(z) { Visible = SnipKeyUi.Active };
            chip.Click += delegate { OpenSettings(SettingsGroup.Screen); };
            tips.SetToolTip(chip, "Win+Shift+S를 누르면 척척 캡처가 떠요. 여기를 누르면 끄고 켜는 설정이 열려요.");
            slot.Controls.Add(chip);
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
                bool off = !FeatureSwitch.On(GuideFeature(g.Title));
                t.Accent = off ? IconTile.Gray : IconTile.ColorFor(g.Title);
                t.InkColor = PhoneUi.Look.Ink;
                t.Subtitle = g.When;
                t.KeyText = KeyChip(g);
                t.IconIsTile = true;
                t.Icon = IconTile.For(g.Title, t.IconSize, off);
                t.Invalidate();
            }
            foreach (HomeRow r in homeRows)
            {
                bool off = !FeatureSwitch.On(GuideFeature(r.Info.Title));
                r.Refresh(off, off ? "" : KeyChip(r.Info));
                tips.SetToolTip(r, off ? "회색 아이콘 = 꺼 둔 기능이에요. 누르면 켜는 곳을 알려 줘요" : r.Info.When + (r.Info.Act != null ? " · 누르면 실행해요" : ""));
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
            // 12/17 구상안 윗줄: 창이 넉넉하면 [인사말 · 찾기 칸 · 마감 · 버전 · 도움말]을 한 줄에(좁으면 예전처럼 두 줄)
            bool planBar = PlanTopBar && !detail && w >= (int)(860 * z);
            homeHelp.Location = new Point(w - homeHelp.Width, y + (homeHello.Height - homeHelp.Height) / 2);
            homeVersion.Location = new Point(homeHelp.Left - homeVersion.Width - 8, homeHelp.Top);
            // 12/16 마감일 단추: 자리가 넉넉하면 인사말 줄 오른쪽(버전 왼쪽) · 좁으면 한 줄 아래 오른쪽. 온 폭 막대는 없앴어요.
            int helloNeed = TextRenderer.MeasureText(homeHello.Text, homeHello.Font).Width + 24;
            bool deadlineBeside = planBar || homeVersion.Left - 8 - homeDeadline.Width - 10 >= helloNeed;
            int leftOfHello = homeVersion.Left;
            if (deadlineBeside)
            {
                homeDeadline.Location = new Point(homeVersion.Left - 8 - homeDeadline.Width, homeHelp.Top + (homeHelp.Height - homeDeadline.Height) / 2);
                leftOfHello = homeDeadline.Left;
            }
            if (planBar)
            {
                homeHello.SetBounds(2, y, helloNeed, homeHello.Height);
                int sh = (int)(42 * z), sx = homeHello.Right + 8;
                homeSearchCard.SetBounds(sx, y + (homeHello.Height - sh) / 2, Math.Max((int)(180 * z), leftOfHello - 12 - sx), sh);
                y = homeHello.Bottom + 10;
            }
            else { homeHello.SetBounds(2, y, Math.Max(100, leftOfHello - 10), homeHello.Height); y = homeHello.Bottom + 6; }
            if (!detail && !deadlineBeside)
            {
                homeDeadline.Location = new Point(w - homeDeadline.Width, y);
                y = homeDeadline.Bottom + 6;
            }
            homeSearchCard.Visible = !detail;
            homeDeadline.Visible = !detail;
            // 창이 아직 안 보일 때 Visible 은 늘 false 라, 보일지 여부는 같은 조건으로 따로 계산해요(12/3)
            bool startOn = homeStart != null && !detail && !searching;
            bool newsOn = homeNews != null && !detail && !searching && Store.Get("홈새소식닫음", "") != HomeNewsId;
            if (homeStart != null) homeStart.Visible = startOn;
            if (homeNews != null) homeNews.Visible = newsOn;
            bool focusOn = homeFocus != null && !detail && !searching;
            if (homeFocus != null) homeFocus.Visible = focusOn;
            homeDetail.Visible = detail;
            bool showTop = !detail && !searching && homeTiles.Count > 0;
            homeTopLabel.Visible = showTop;
            foreach (PhoneUi.Tile t in homeTiles) t.Visible = showTop;
            if (detail)
            {
                if (homeExpand != null) homeExpand.Visible = false;
                foreach (PhoneUi.RoundCard box in homeGroups) box.Visible = false;
                homeEmpty.Visible = false;
                homeFound.Visible = false;
                int h = LayoutDetail(Math.Min(w, (int)(860 * z)));
                homeDetail.SetBounds(0, y, Math.Min(w, (int)(860 * z)), h); y = homeDetail.Bottom;
            }
            else
            {
                if (!planBar) { homeSearchCard.SetBounds(0, y, w, (int)(50 * z)); y = homeSearchCard.Bottom + 14; }
                if (newsOn) { homeNews.SetBounds(0, y, w, homeNews.Height); y = homeNews.Bottom + 14; }
                if (focusOn) { homeFocus.SetBounds(0, y, w, homeFocus.Height); y = homeFocus.Bottom + 14; }
                if (startOn) { homeStart.SetBounds(0, y, w, homeStart.Height); y = homeStart.Bottom + 14; }
                if (showTop)
                {
                    homeTopLabel.SetBounds(2, y, w, homeTopLabel.Height); y = homeTopLabel.Bottom + 6;
                    int cols = w >= (int)(720 * z) ? 3 : 1;
                    bool snip = SnipKeyUi.Active;
                    SnipKeyChip mark = homeTiles.SelectMany(t => t.Controls.OfType<SnipKeyChip>()).FirstOrDefault();
                    int extra = snip && mark != null ? mark.Height + (int)(6 * z) : 0;   // 칩 한 줄만큼 세 카드가 같이 커져요
                    int tw = (w - (cols - 1) * gap) / cols, th = homeTiles[0].PreferredHeight + extra;
                    for (int i = 0; i < homeTiles.Count; i++)
                    {
                        PhoneUi.Tile tile = homeTiles[i];
                        SnipKeyChip chip = tile.Controls.OfType<SnipKeyChip>().FirstOrDefault();
                        tile.BottomInset = chip != null ? extra : 0;
                        tile.SetBounds((i % cols) * (tw + gap), y + (i / cols) * (th + gap), tw, th);
                        if (chip == null) continue;
                        chip.Visible = snip;
                        int pad = (int)(16 * z);
                        chip.SetBounds(pad, th - (int)(3 * z) - pad - chip.Height, Math.Min(chip.IdealWidth, tw - pad * 2), chip.Height);
                        tile.Invalidate();
                    }
                    y += ((homeTiles.Count + cols - 1) / cols) * (th + gap) + 4;
                }
                // 묶음: 창 폭 1000 이상이면 세 줄 나란히(높이 맞춤) · 그보다 좁으면 두 줄 · 아주 좁으면 한 줄 (12/16: 좁은 칸에서 단축키·설명이 잘려서)
                int gcols = homeScroll.Width >= (int)(1000 * z) ? 3 : (w >= (int)(560 * z) ? 2 : 1);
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
                if (homeExpand != null)
                {
                    bool showExpand = Extras4.Beginner && !searching;   // 창이 안 보일 때 Visible 은 늘 false 라 따로 계산
                    homeExpand.Visible = showExpand;
                    if (showExpand) { homeExpand.SetBounds(0, y, Math.Min(w, (int)(240 * z)), (int)(40 * z)); y = homeExpand.Bottom + gap; }
                }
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
            bool searching = homeSearch != null && homeSearch.Text.Trim().Length > 0;
            foreach (HomeRow r in box.Controls.OfType<HomeRow>())
            {
                // 12/16: 위 '자주 쓴 기능' 3장에 이미 나온 기능은 여기서 뺌(찾는 중에는 위 3장이 숨으므로 다시 보여 줘요)
                bool match = RowMatches(r.Info) && (searching || !homeTopSet.Contains(r.Info));   // 창이 아직 안 보일 때 r.Visible 은 늘 false 라 따로 계산
                r.Visible = match;
                if (!match) continue;
                int h = r.HeightFor(inner);
                r.SetBounds((int)(8 * z), y, inner, h);
                SnipKeyChip chip = r.Controls.OfType<SnipKeyChip>().FirstOrDefault();
                if (chip != null)
                {
                    chip.Visible = SnipKeyUi.Active;
                    chip.SetBounds((int)(52 * z), h - chip.Height - (int)(8 * z), Math.Min(chip.IdealWidth, inner - (int)(60 * z)), chip.Height);
                }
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
            foreach (Motion.Effect e in Motion.Effects) f.AddCheck(e.Name + " — " + e.When, "움직임." + e.Id, true, e.Tip);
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
                    Color a = IconTile.ColorFor(names[i]);
                    var t = new PhoneUi.Tile { Text = names[i], Subtitle = "올려 보고 눌러 보세요", KeyText = "", Accent = a, IconIsTile = true,
                        CardColor = Soft.Second, InkColor = Theme.Ink, SubColor = Theme.Sub,
                        LineColor = Theme.Line, DimColor = Theme.Back, NoChipRow = true };
                    t.Icon = IconTile.For(names[i], t.IconSize);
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
            readonly bool slim = PlanSlimRows;   // 12/17 구상안: 실행 단추 없이 줄 어디든 누르면 실행 · 단축키는 오른쪽 끝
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
                TryText = g.Act != null ? RunText : ReadText;   // 12/16: 버튼 말은 '실행' 하나로(해 볼 게 없으면 '쓰는 법')
                AccessibleRole = AccessibleRole.PushButton;
                AccessibleName = g.Title;
                AccessibleDescription = g.When + (g.Act != null ? " · Enter 또는 누르기 = 실행" : " · Enter 쓰는 법");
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
            Size BtnSize { get { return slim ? new Size(0, (int)(32 * z)) : new Size((int)(76 * z), (int)(32 * z)); } }
            Rectangle BtnRect { get { if (slim) return Rectangle.Empty; Size b = BtnSize; return new Rectangle(Width - b.Width - (int)(8 * z), (Height - b.Height) / 2, b.Width, b.Height); } }
            int ChipW { get { return chip.Length > 0 ? TextRenderer.MeasureText(chip, SmallFont).Width + 8 : 0; } }

            internal bool Off { get { return off; } }
            internal string Chip { get { return chip; } }

            internal void Refresh(bool isOff, string keyText)
            {
                off = isOff; chip = keyText ?? "";
                accent = off ? IconTile.Gray : IconTile.ColorFor(Info.Title);
                icon = IconTile.For(Info.Title, (int)(32 * z), off);   // 함께 쓰는 저장본이라 여기서 버리지 않아요(버리면 다음 그리기에서 빨간 X)
                BackColor = PhoneUi.Look.Card;
                Invalidate();
            }

            int TextLeft { get { return (int)(52 * z); } }
            int TextWidth(int width) { return Math.Max(40, width - TextLeft - BtnSize.Width - (int)(16 * z)); }
            // 한 줄 보기: 이름 줄만 단축키 자리를 비우고, 설명·'+ 더 있는 것' 줄은 온 폭을 써요
            int TitleWidth(int width) { return slim && chip.Length > 0 ? Math.Max(40, TextWidth(width) - ChipW - 8) : TextWidth(width); }

            internal int HeightFor(int width)
            {
                int tw = TextWidth(width);
                const TextFormatFlags wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
                int h = (int)(10 * z) + TextRenderer.MeasureText("가", TitleFont).Height + 2;
                int line = TextRenderer.MeasureText("가", Font).Height;
                h += slim ? line : Math.Min(line * 2, TextRenderer.MeasureText(Info.When, Font, new Size(tw, 999), wrap).Height);
                if (Info.Extra.Length > 0) h += TextRenderer.MeasureText(Info.Extra, SmallFont, new Size(tw, 999), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
                if (!slim && ChipBelow(width)) h += TextRenderer.MeasureText("가", SmallFont).Height + 2 + 4;   // 12/16: 단축키가 설명 아래 줄로
                SnipKeyChip snip = Controls.OfType<SnipKeyChip>().FirstOrDefault();
                if (snip != null && SnipKeyUi.Active) h += snip.Height + (int)(4 * z);
                return Math.Max(h + (int)(10 * z), BtnSize.Height + (int)(16 * z));
            }

            string TitleShown { get { return ShortTitle(Info.Title) + (off ? " (꺼짐)" : ""); } }
            // 이름 옆에 단축키가 통째로 들어가지 않으면(좁은 묶음) 설명 아래 줄로 내려요 — 잘라서 보여 주지 않아요
            bool ChipBelow(int width)
            {
                if (chip.Length == 0 || slim) return false;
                int tw = TextWidth(width);
                int need = TextRenderer.MeasureText(TitleShown, TitleFont).Width + 6 + TextRenderer.MeasureText(chip, SmallFont).Width + 8;
                return need > tw;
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
                // 채움 아이콘
                if (icon != null) g.DrawImage(icon, (int)(9 * z), (int)(11 * z), icon.Width, icon.Height);
                int x = TextLeft, tw = TextWidth(Width), y = (int)(8 * z);
                string title = TitleShown;
                Size ts = TextRenderer.MeasureText(title, TitleFont);
                const TextFormatFlags one = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
                TextRenderer.DrawText(g, title, TitleFont, new Rectangle(x, y, Math.Min(ts.Width, TitleWidth(Width)), ts.Height), ink, one);
                bool chipBelow = ChipBelow(Width);
                Size cs = chip.Length > 0 ? TextRenderer.MeasureText(chip, SmallFont) : Size.Empty;
                Action<int, int> drawChip = delegate(int cx, int cy)   // 단축키 알약(잘리지 않게 글자 폭 그대로)
                {
                    var r = new Rectangle(cx, cy, Math.Min(cs.Width + 8, tw), cs.Height + 2);
                    using (var path = PhoneUi.Look.Round(r, r.Height / 2))
                    using (var b = new SolidBrush(PhoneUi.Look.Card2))
                    using (var p = new Pen(PhoneUi.Look.Line)) { g.FillPath(b, path); g.DrawPath(p, path); }
                    TextRenderer.DrawText(g, chip, SmallFont, r, sub, one | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                };
                if (slim && chip.Length > 0) drawChip(Width - (int)(8 * z) - cs.Width - 8, y + (ts.Height - cs.Height) / 2 - 1);   // 오른쪽 끝(시안 A)
                else if (chip.Length > 0 && !chipBelow) drawChip(x + ts.Width + 6, y + (ts.Height - cs.Height) / 2 - 1);
                y += ts.Height + 2;
                int line = TextRenderer.MeasureText("가", Font).Height;
                int wh = slim ? line : Math.Min(line * 2, TextRenderer.MeasureText(Info.When, Font, new Size(tw, 999), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height);
                TextRenderer.DrawText(g, Info.When, Font, new Rectangle(x, y, tw, wh), sub, slim ? one : (TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis));
                if (slim && (hover || Focused))   // 단추가 없는 대신, 올리면 누르면 무엇이 되는지 오른쪽 아래에 보여 줘요(설명 끝을 가려요)
                {
                    using (var cover = new SolidBrush(PhoneUi.Look.Mix(accent, card, Theme.Dark ? 0.84 : 0.92)))
                        g.FillRectangle(cover, Width - (int)(8 * z) - (int)(90 * z), y, (int)(90 * z), line);
                    TextRenderer.DrawText(g, (Info.Act != null ? "▷ " : "ⓘ ") + TryText, SmallFont, new Rectangle(Width - (int)(8 * z) - (int)(90 * z), y, (int)(90 * z), line), sub,
                        TextFormatFlags.Right | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter);
                }
                y += wh;
                if (Info.Extra.Length > 0)
                {
                    TextRenderer.DrawText(g, Info.Extra, SmallFont, new Rectangle(x, y, tw, line), sub, one);
                    y += TextRenderer.MeasureText(Info.Extra, SmallFont, new Size(tw, 999), TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine).Height;
                }
                if (chipBelow) drawChip(x, y + 4);
                if (slim) return;
                // [실행] (해 볼 게 없으면 [쓰는 법]) — 줄마다 있는 버튼이라 '주' 색을 쓰지 않고 보통(해 볼 것)·조용(설명)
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
            internal readonly string Id, Name, When, Tip;   // Tip = 마우스를 올리면 뜨는 설명(언제·어떻게·색 뜻·예) · 없으면 null
            internal Effect(string id, string name, string when, string tip = null) { Id = id; Name = name; When = when; Tip = tip; }
        }
        internal static readonly Effect[] Effects =
        {
            new Effect("intro", "차례로 떠오르기", "홈을 열 때 카드가 하나씩 나타나요"),
            new Effect("lift", "살짝 들리기", "마우스를 올리면 카드가 떠올라요"),
            new Effect("press", "눌림 표시", "누르면 카드가 살짝 들어가요"),
            new Effect("pulse", "매크로 막대 숨쉬기", "매크로가 도는 동안 아래 막대가 천천히 밝아졌다 어두워져요"),
            new Effect("sheen", "올림 빛 스침", "마우스를 버튼에 올리면 빛이 한 번 지나가요"),
            new Effect("btnhover", "버튼 올림 효과 4종", "버튼에 마우스를 올리면 물결이 차오르고, 살짝 들리고, 아이콘이 통통 뛰고, 아래 줄이 쓱 그어져요",
                "언제: 설정 창·보조 창의 둥근 버튼(저장·확인·열기 같은 것)에 마우스를 올릴 때. 누를 수 있는 버튼이라는 걸 바로 알 수 있어요.\n어떻게: 마우스를 올린 자리에서 올림 색이 물결처럼 퍼지며 채워지고(0.26초), 버튼이 2칸쯤 떠올라 아래에 그림자가 생기고, 아이콘이 한 번 통통 튀고, 글자 아래에 줄이 왼쪽에서 오른쪽으로 쓱 그어져요. 마우스를 내리면 0.15초에 걸쳐 원래대로 돌아와요. 못 누르는(흐린) 버튼은 움직이지 않아요.\n색: 글자·아이콘 색은 그대로이고 바탕만 올림 색으로 채워져서, 어느 화면 스킨에서도 글자가 읽혀요.\n끄면 예전처럼 마우스를 올릴 때 색만 바뀌고 빛이 한 번 지나가요. 클릭은 막지 않아요."),
            new Effect("smoothscroll", "부드러운 스크롤", "설정·목록에서 마우스 휠을 굴리면 한 번에 점프하지 않고 부드럽게 미끄러져요",
                "언제: 설정 창·대시보드 화면·단축키 모음·스마트 클립보드 목록처럼 길어서 휠로 내려 보는 화면을 볼 때. 한 번에 뚝 튀지 않아 어디까지 내려왔는지 눈으로 따라가기 쉬워요.\n어떻게: 마우스를 올려 둔 화면에서 휠을 한 칸 굴리면 0.2초 동안 부드럽게 미끄러져 내려가요. 연달아 굴리면 이어서 더 멀리 가요. 스크롤 막대를 끌거나 키로 움직이면 미끄러짐은 바로 멈춰요.\n색: 색 변화는 없어요(글자·바탕 그대로라 모든 화면 스킨에서 같아요).\n끄면 같은 거리를 한 번에 옮겨요. 숫자 칸·고르기 칸 위에 마우스가 있어도 값이 바뀌지 않고 화면이 굴러요(목록·글 상자는 안에서 굴러요)."),
            new Effect("done", "끝남 체크", "저장·복사·캡처가 잘 끝나면 알림에 체크가 그려져요"),
            new Effect("open", "나타남·사라짐", "문장 고르기 판과 알림이 스르륵 나타나요"),
            new Effect("slide", "토글 밀기", "설정을 켜고 끌 때 손잡이가 미끄러져요"),
            new Effect("dash", "대시보드 효과 5종", "새 화면의 스위치 탄성 · 카드 들림 · 버튼 물결 · 메뉴 막대 · 키캡 눌림이 한 번 움직여요"),
            new Effect("ring", "녹화 시작 링", "녹화 단축키를 누르면 커서 둘레에 링이 돌고 녹화가 시작돼요",
                "언제: 매크로 녹화를 시작할 때. 어디서부터 녹화되는지 눈으로 알 수 있어요.\n어떻게: 녹화 단축키를 누르면 커서 둘레에 링이 1초 안 되게 한 바퀴 돌고, 링이 닫히면 녹화가 시작돼요. 링은 작은 점이 되어 위쪽 '녹화 중' 표시로 날아가요. 링이 도는 동안 Esc나 녹화 단축키를 한 번 더 누르면 녹화하지 않고 그만둬요.\n색: 링 색은 화면 꾸미기의 대표색(스킨)을 따라가요. 끄면 단축키를 누르자마자 바로 녹화가 시작돼요.\n마우스 클릭은 막지 않고, 녹화·그림 찾기 화면에는 찍히지 않아요."),
            new Effect("find", "글자 찾기 빛·밑줄", "글자를 찾을 때 빛이 훑고, 찾으면 밑줄이 그어지고, 못 찾으면 시계가 보여요",
                "언제: 매크로의 '글자 보이면 클릭' 단계가 화면에서 글자를 찾을 때. 멈춘 건지 기다리는 건지 한눈에 알 수 있어요.\n어떻게: 찾는 동안 옅은 빛줄기가 창을 위에서 아래로 한 번 훑어요. 찾으면 그 글자에 테두리와 밑줄이 그어지고 이름표(찾았어요 · 글자)가 붙고, 누르면 오른쪽 위에 체크가 떠요. 못 찾으면 창 아래쪽에 '못 찾았어요 · 다시 찾는 중 · 남은 몇 초' 시계 이름표가 떠요.\n색: 빛·테두리·밑줄·체크는 화면 꾸미기의 대표색(스킨)을 따라가요. 이름표는 어느 화면에서나 짙은 바탕에 흰 글자예요.\n끄면 예전처럼 누를 자리에 빨간 '여기 누름' 테두리만 잠깐 나와요. 마우스 클릭은 막지 않고, 그림·글자 찾기 화면에는 찍히지 않아요."),
            new Effect("ripple", "재생 물결", "매크로가 돌 때 다음 누를 자리가 보이고, 누르면 물결이 퍼져요",
                "언제: 매크로를 실행할 때. 어디를 누를지, 지금 몇 번째 동작인지 눈으로 따라갈 수 있어요.\n어떻게: 다음에 누를 자리를 빈 동그라미와 점선으로 미리 보여 주고, 누르는 순간 그 자리에 물결이 한 번(0.35초) 퍼져요. 오른쪽 위 '재생' 알약의 점이 동작마다 하나씩 차요(동작이 많으면 10칸으로 줄여 보여 주고 '3/25'처럼 숫자도 적어요). 엉뚱한 자리로 가려 하면 Esc나 멈춤 단축키로 바로 멈출 수 있어요.\n색: 대표색(스킨)을 따라가요. 알약은 어느 화면에서나 흰 바탕이라 글자가 잘 보여요.\n끄면 예전처럼 아무것도 그리지 않아요. 마우스 클릭은 막지 않고, 그림·글자를 찾는 동안과 화면 캡처에는 나타나지 않아요."),
            new Effect("keycap", "단축키 키 모양", "단축키를 정할 때 누른 키가 키 모양으로 하나씩 떨어지고, 안 겹치면 체크가 떠요",
                "언제: 단축키를 바꿀 때(기능의 [바꾸기]·\u0027단축키 바꾸기\u0027 단추). 방금 누른 키가 맞는지, 다른 기능과 겹치는지 한눈에 알 수 있어요.\n어떻게: \u0027단축키 바꾸기\u0027 창에서 키를 누르면 Ctrl · Alt · S 같은 키 모양이 하나씩(0.18초) 툭 떨어져요. 안 겹치면 초록 체크가 뜨고 곧 정해져요. 이미 다른 기능이 쓰는 키면 칸이 주황색으로 깜빡이고 \u0027이미 ○○가 써요\u0027와 [바꿔 쓰기] 단추가 나와요.\n색: 키 모양 테두리는 화면 꾸미기의 대표색(스킨)을 따라가요. 초록·주황 글자는 어느 화면 모드에서도 읽히게 맞춰요.\n끄면 예전처럼 \u0027Ctrl+Alt+S\u0027 글자로만 보여 주고, 안 겹치면 누르자마자 바로 정해져요.\n재생 중에도 키 입력은 막지 않아요."),
            new Effect("corners", "캡처 모서리", "화면 일부를 찍으면 찍힌 곳의 네 모서리가 잠깐 나타났다 사라져요",
                "언제: 영역 캡처(화면 일부 찍기·핀·글자 읽기)를 끝냈을 때. 미리보기가 작아도 어디를 찍었는지 바로 알 수 있어요.\n어떻게: 범위를 고르고 마우스를 떼면 찍힌 곳의 네 모서리에 ㄱ자 표시가 0.5초쯤 나타났다가 짧아지며 사라져요. 화면이 번쩍이지 않고, 미리보기·저장은 그대로예요.\n색: 모서리 색은 화면 꾸미기의 대표색(스킨)을 따라가요. 어느 화면 위에서도 보이게 흰 테두리가 같이 그려져요.\n끄면 예전처럼 아무 표시도 없이 미리보기만 나와요. 마우스 클릭은 막지 않고, 찍힌 그림에는 들어가지 않아요(GIF·긴 화면 녹화에는 쓰지 않아요)."),
            new Effect("rows", "목록 자리 바꿈", "매크로 동작을 끌어다 놓으면 옮긴 줄과 밀린 줄이 자리를 바꾸며 움직여요",
                "언제: 매크로 편집에서 동작 순서를 바꿀 때(줄을 끌어다 놓기 · ↑ ↓ 단추). 어떤 동작이 어디로 갔는지 눈으로 따라갈 수 있어요.\n어떻게: 줄을 놓으면 옮긴 줄(대표색 테두리)이 새 자리로 미끄러지고, 밀려난 줄이 반대로 한 칸씩 움직여요(0.32초). 움직임이 끝나면 새 순서 목록만 남아요.\n색: 옮긴 줄의 테두리는 화면 꾸미기의 대표색(스킨)을 따르고, 글자·바탕은 목록과 같아요.\n끄면 예전처럼 놓자마자 바로 바뀌어요. 클릭은 막지 않고, 목록을 스크롤하거나 창을 닫으면 바로 걷혀요(캡처에는 안 찍혀요)."),
            new Effect("tint", "스킨 색 바꿈", "대표 색을 고르면 미리보기의 버튼과 고른 칸 색이 함께 새 색으로 스며들어요",
                "언제: 설정 › 화면 꾸미기에서 \u0027대표 색\u0027을 고를 때. 지금 고른 색이 어떤 모습인지 바로 알 수 있어요.\n어떻게: \u0027대표 색\u0027 바로 아래 미리보기(고른 칸 + [실행] 버튼)가 고른 색으로 0.4초 동안 스르륵 바뀌어요. 글자와 버튼 자리는 그대로이고 색만 달라져요. 마음에 들면 [저장]을 누르세요(설정 창 전체는 저장할 때 바뀌어요).\n색: 고른 대표 색을 그대로 보여 주고, 글자는 어느 색·어느 화면 모드에서도 읽히게 맞춰요.\n끄면 색이 바로 바뀌어요. 미리보기는 눌러도 아무 일도 없고 클릭을 막지 않아요."),
            new Effect("flag", "재생 끝 깃발", "매크로가 끝까지 잘 끝나면 재생 막대에 작은 깃발이 펴지고 \u0027재생 끝\u0027이 남아요",
                "언제: 매크로 재생이 끝까지 잘 끝났을 때. 잘 끝났는지 소리를 못 들었거나 다른 창을 보고 있을 때도 알 수 있어요.\n어떻게: 재생 막대(화면 위쪽)가 \u0027재생 끝 · 동작 3개를 마쳤어요\u0027로 바뀌고 왼쪽 깃발이 0.48초 동안 펴져요. 1.5초쯤 뒤 막대가 저절로 사라져요.\n색: 막대 색은 그대로이고 흰 깃발·흰 글자예요(모든 화면 스킨에서 읽혀요). 중간에 멈추거나 실패하면 깃발 없이 예전처럼 바로 사라져요.\n끄면 깃발은 처음부터 펴진 채 같은 글자가 바로 보여요. 클릭을 막지 않아요."),
            new Effect("count", "반복 남은 숫자", "반복 재생에서 한 바퀴를 마치면 막대의 남은 횟수 숫자가 위로 밀리며 바뀌어요",
                "언제: 횟수를 정해 반복하는 매크로를 재생할 때(예: 5번 반복). 몇 번 더 남았는지 한눈에 알 수 있어요.\n어떻게: 재생 막대(화면 위쪽) 오른쪽에 \u0027남은 횟수 5 번\u0027이 보이고, 한 바퀴를 마칠 때마다 숫자만 위로 밀리며 4 → 3처럼 바뀌어요(0.32초). 글자와 막대 자리는 그대로예요.\n색: 막대 색 그대로 흰 글자예요(모든 화면 스킨에서 읽혀요). 한 번만 하거나 끝없이 반복·시간으로 정한 매크로에는 숫자가 나오지 않아요.\n끄면 숫자가 바로 바뀌어요. 클릭을 막지 않아요."),
            new Effect("delete", "매크로 삭제 접힘", "매크로를 지우면 지운 줄이 접히며 사라지고, 삭제 안내와 [되살리기] 단추가 바로 보여요",
                "언제: 설정 › 매크로에서 매크로를 삭제하거나 비울 때(오른쪽 클릭 › 삭제, [비우기]). 방금 무엇이 지워졌는지 알 수 있고, 실수했을 때 바로 되살릴 수 있어요.\n어떻게: 지운 줄이 위아래로 접히며 옅어지고(0.40초) 그 자리는 \u0027(비어 있음)\u0027이 돼요. 목록 아래에 \u0027매크로를 삭제했어요\u0027 안내와 [되살리기] 단추가 나와요. [되살리기]는 방금 지운 매크로 하나만 원래 자리로 되돌려요(그 자리가 비어 있어야 해요).\n색: 목록 색 그대로이고 단추는 대표 색이에요(모든 화면 스킨에서 읽혀요).\n끄면 접힘 없이 바로 비지만 삭제 안내와 [되살리기]는 그대로 나와요. 클릭을 막지 않아요."),
            new Effect("filesave", "저장 완료 문서", "캡처를 파일로 저장하면 알림 아래에 문서 아이콘의 접힌 모서리가 펴지고 파일 이름·위치와 [폴더 열기]가 보여요",
                "언제: 캡처를 파일로 저장했을 때(캡처 때 자동 저장 · 핀 창 오른쪽 클릭 › 파일로 저장하기 · 표시한 그림 [저장]). 어디에 저장됐는지 바로 알 수 있어요.\n어떻게: 알림 아래 줄에 작은 문서 아이콘이 나오고 접힌 모서리가 0.44초 동안 펴져요. 옆에 파일 이름과 저장 위치가 보이고, [폴더 열기]를 누르면 그 파일이 있는 폴더가 열려요. 다른 곳을 누르면 알림이 닫혀요.\n색: 알림 색 그대로 흰 글자예요(모든 화면 스킨에서 읽혀요).\n끄면 모서리가 처음부터 펴진 채 같은 줄이 바로 보여요. 알림은 다른 창의 초점을 뺏지 않아요."),
            new Effect("copycheck", "복사 확인 체크", "캡처 편집 창에서 [복사]가 되면 아래 상태 줄 글자 앞에 작은 체크가 그려져요",
                "언제: 캡처 편집 창에서 표시한 그림을 [복사]하거나 Ctrl+C 했을 때. 붙여넣기 전에 복사가 됐는지 바로 알 수 있어요.\n어떻게: 아래 상태 줄의 '복사했어요' 글자 앞에 작은 체크가 0.32초 동안 그려지고, 그 줄 글자가 바뀔 때까지 남아요. 복사가 안 되면 체크 없이 '복사하지 못했어요'만 떠요.\n색: 스킨 대표색이에요(바탕과 어울리지 않으면 글자색 계열로 바뀌어요).\n끄면 체크 없이 글자만 바로 보여요. 마우스는 막지 않아요."),
            new Effect("pause", "녹화 일시정지 두 줄", "녹화 중 ‖(일시정지) 단추를 누르면 경과 시간이 멈추고, 두 줄 표시가 가운데로 모여요",
                "언제: 매크로를 녹화하다가 잠깐 다른 일을 해야 할 때(녹화 막대의 ‖ 단추). 멈춘 동안 한 마우스·키보드 동작은 매크로에 안 들어가요. 다시 누르면(녹화 재개) 이어서 녹화해요.\n어떻게: 빨간 점이 있던 자리에서 두 줄이 양쪽에서 가운데로 0.36초 동안 모여 '일시정지' 표시가 되고, 경과 시간이 멈춰요. 멈춘 시간은 동작 사이 기다림에도 넣지 않아요.\n색: 어두운 막대 위의 밝은 글자색이에요(모든 화면 스킨에서 같아요).\n끄면 두 줄이 처음부터 모인 모습으로 바로 보여요. '일시정지' 글자와 멈춘 시간은 그대로예요."),
            new Effect("pin", "창 고정 핀", "현재 창을 '항상 위'로 고정하면 알림 글 앞에 작은 핀이 아래로 내려앉아요",
                "언제: 단축키(기본 Ctrl+Alt+F6)로 지금 쓰는 창을 항상 맨 위에 고정할 때. 창이 고정됐는지 바로 알 수 있어요.\n어떻게: '현재 창을 항상 위에 표시해요' 알림 글 앞에 작은 핀이 위에서 0.28초 동안 내려앉아요. 같은 단축키를 한 번 더 누르면 고정이 풀리고 핀 없이 '해제했어요' 알림만 떠요.\n색: 알림 색 그대로 흰 핀이에요(모든 화면 스킨에서 읽혀요).\n끄면 핀 없이 글자만 바로 보여요. 알림은 마우스를 막지 않고 다른 창의 초점을 뺏지 않아요."),
            new Effect("namefold", "이름 확정 테두리 접힘", "매크로 새 이름을 확정하면 이름 칸의 테두리가 양쪽으로 접혀 사라져요",
                "언제: 설정 › 매크로에서 매크로 이름을 고쳐 쓰고 Enter를 누르거나 다른 칸으로 넘어갈 때. 이름이 확정됐는지 바로 알 수 있어요(이름은 칠 때마다 이미 저장돼 있어요).\n어떻게: 이름 칸을 두른 테두리가 양쪽 모서리로 0.40초 동안 접히며 사라져요. 목록의 같은 줄에는 새 이름이 바로 보여요. 이름을 안 바꿨으면 아무 일도 없어요.\n색: 스킨 대표색 테두리에 흰 빛을 깔아 어떤 바탕에서도 보여요.\n끄면 테두리 없이 바로 확정돼요. 마우스는 막지 않아요."),
            // ── 8차: 캡처 8 + 매크로 8 ──
            new Effect("shotfull", "전체 화면 캡처 테두리", "화면 전체를 찍으면 흰 테두리 틀이 화면 가장자리에서 안쪽으로 모여요",
                "언제: 캡처 화면에서 Enter로 화면 전체를 찍을 때. 찍힌 범위가 화면 전체라는 걸 알 수 있어요.\n어떻게: 화면 가장자리의 흰 틀이 0.30초 동안 안쪽으로 좁아지며 사라져요. 미리보기·저장은 그대로예요.\n색: 대표색(스킨)에 흰 테두리를 겹쳐 어느 화면 위에서도 보여요. 찍힌 그림에는 들어가지 않아요.\n끄면 예전처럼 아무 표시 없이 미리보기만 나와요. 클릭은 막지 않아요."),
            new Effect("shotwin", "창 하나 캡처 붙기", "캡처 화면에서 W를 누르면 선택 테두리가 마우스 아래 창에 딱 붙어요",
                "언제: 창 하나만 찍고 싶을 때(캡처 화면에서 W). 끌어서 맞추지 않아도 창 크기에 정확히 맞아요.\n어떻게: 마우스를 올린 창에서 W를 누르면 선택 테두리가 화면 전체 크기에서 그 창 크기로 0.28초 동안 줄어들며 딱 붙어요. 그대로 Enter를 누르면 그 창이 찍혀요.\n색: 테두리는 대표색(스킨)을 따라가요.\n끄면 테두리가 바로 창에 맞춰져요."),
            new Effect("delayring", "지연 캡처 숫자 고리", "3초 뒤 캡처의 3·2·1 숫자 둘레의 둥근 선이 숫자마다 한 칸씩 줄어요",
                "언제: 캡처 화면에서 지연 캡처(몇 초 뒤 찍기)를 켰을 때. 남은 시간을 숫자와 선으로 같이 볼 수 있어요.\n어떻게: 작은 알림의 숫자(3·2·1) 둘레 둥근 선이 숫자가 바뀔 때마다 0.30초 동안 한 칸씩 줄어요.\n색: 흰 선이고 글자는 알림 색 그대로예요(모든 화면 스킨에서 읽혀요).\n끄면 선이 숫자에 맞는 길이로 바로 바뀌어요."),
            new Effect("loupe", "범위 고르기 돋보기", "범위를 끌어서 고를 때 커서 옆에 확대 돋보기가 커져요",
                "언제: 캡처 화면에서 범위를 끌어서 고를 때. 모서리를 한 칸 단위로 맞추기 쉬워요.\n어떻게: 끌기 시작하면 커서 옆에 4배 확대 동그라미가 0.24초 동안 커지며 나타나고, 놓으면 사라져요. 화면 가장자리에서는 반대쪽으로 비켜요.\n색: 테두리는 대표색(스킨)에 흰 선을 겹쳐 보여요. 찍힌 그림에는 들어가지 않아요.\n끄면 돋보기는 처음부터 다 커진 모습으로 보여요."),
            new Effect("arrowhead", "화살표 머리 톡", "표시 그림에서 화살표를 그리면 끝에 화살촉이 톡 하고 붙어요",
                "언제: 캡처 편집 창에서 화살표 도구로 그릴 때. 어디가 가리키는 끝인지 눈에 띄어요.\n어떻게: 마우스를 떼는 순간 화살표 끝의 화살촉이 0.32초 동안 작게 시작해 살짝 튀어 올랐다가 제 크기가 돼요. 저장·복사되는 그림은 항상 완성된 모양이에요.\n색: 화살표를 그린 색 그대로예요.\n끄면 화살촉이 바로 완성된 모양으로 그려져요."),
            new Effect("maskfill", "모자이크·가림 덮임", "모자이크나 가림을 확정하면 네모 조각이 왼쪽에서부터 덮여요",
                "언제: 캡처 화면에서 모자이크·가림 영역을 끌어서 확정할 때. 어디가 가려졌는지 확실히 볼 수 있어요.\n어떻게: 영역을 놓으면 네모 조각이 왼쪽부터 0.36초 동안 차례로 덮여요. 저장되는 그림은 항상 다 덮인 모양이에요.\n색: 조각 색은 모자이크 조각 색 그대로이고 대표색 테두리가 같이 보여요.\n끄면 한 번에 다 덮여요."),
            new Effect("shotcancel", "캡처 취소 줄어듦", "캡처를 Esc로 취소하면 고르던 네모가 가운데로 줄어들며 사라져요",
                "언제: 범위를 고르다가 Esc나 오른쪽 클릭으로 취소할 때. 정말 취소됐는지 바로 알 수 있어요.\n어떻게: 고르던 네모 테두리가 0.24초 동안 가운데로 줄어들며 사라져요. 아무것도 저장되지 않아요. 범위를 고르지 않았으면 표시가 없어요.\n색: 대표색(스킨) 테두리에 흰 테두리를 겹쳐 보여요.\n끄면 예전처럼 바로 닫혀요. 클릭은 막지 않아요."),
            new Effect("shotlog", "캡처 기록 새 줄", "새 캡처가 캡처 기록 맨 위에 들어오고 아래 줄이 한 칸씩 밀려요",
                "언제: 설정 › 캡처의 [캡처 기록 보기]를 열어 둔 채 캡처할 때. 방금 찍은 게 맨 위에 쌓이는 걸 볼 수 있어요(이번에 켠 동안 최근 100개).\n어떻게: 새 줄이 맨 위에 0.40초 동안 내려앉고 아래 줄이 한 칸씩 밀려요. 새 줄은 대표색 테두리로 잠깐 표시돼요.\n색: 목록 색 그대로이고 새 줄 테두리만 대표색(스킨)이에요.\n끄면 새 줄이 바로 맨 위에 들어와요."),
            new Effect("clickmark", "클릭 녹화 표시", "녹화 중 클릭하면 그 자리에 번호가 든 동그라미가 모여들어요",
                "언제: 매크로를 녹화하며 클릭할 때. 어디가 몇 번째로 기록됐는지 바로 알 수 있어요.\n어떻게: 클릭한 자리에 큰 동그라미가 0.30초 동안 작아지며 가운데에 번호(1, 2, 3…)가 남아요. 클릭은 그대로 전달돼요.\n색: 대표색(스킨)에 흰 테두리, 번호는 흰 글자예요(모든 화면 스킨에서 읽혀요). 녹화된 그림·매크로에는 들어가지 않아요.\n끄면 표시 없이 클릭만 기록돼요."),
            new Effect("keyslide", "키 입력 기록 미끄럼", "키·글자 입력 단계를 추가하면 목록 맨 아래 줄로 오른쪽에서 미끄러져 들어와요",
                "언제: 매크로 편집에서 키 누르기·글자 입력 동작을 새로 넣을 때. 어디에 들어갔는지 바로 보여요.\n어떻게: 새 줄이 목록 오른쪽에서 0.28초 동안 미끄러져 마지막 줄에 자리 잡아요. 줄 글자는 목록과 같아요.\n색: 대표색(스킨) 테두리예요.\n끄면 줄이 바로 추가돼요."),
            new Effect("keyshake", "단축키 겹침 흔들", "단축키가 다른 기능과 겹치면 키 칸이 좌우로 떨려요",
                "언제: 단축키를 바꾸다가 이미 다른 기능이 쓰는 키를 눌렀을 때. 안 되는 키라는 걸 한눈에 알 수 있어요.\n어떻게: 키 칸이 0.32초 동안 좌우로 두세 번 떨리고 주황 깜빡임과 '이미 ○○가 써요' 글이 그대로 나와요.\n색: 기존 주황 표시 그대로예요.\n끄면 떨림 없이 주황 깜빡임만 나와요."),
            new Effect("countbar", "재생 전 3초 막대", "재생 전 3초 안내에서 막대가 1초마다 한 칸씩 줄어요",
                "언제: 설정 › 매크로의 [미리보기 후 실행]을 켜 두고 매크로를 실행할 때. 시작까지 남은 시간을 눈으로 볼 수 있고 Esc로 취소할 수 있어요.\n어떻게: 안내 창 아래의 3칸 막대가 1초마다 한 칸씩 0.30초 동안 줄어들어요.\n색: 대표색(스킨) 막대와 흰 글자예요(모든 화면 스킨에서 읽혀요).\n끄면 막대가 남은 칸 수로 바로 바뀌어요."),
            new Effect("stopmark", "긴급 멈춤 표시", "Esc로 재생을 멈추면 멈춤 네모가 커지고 몇 번째 동작에서 멈췄는지 보여요",
                "언제: 매크로 재생 중 Esc나 멈춤 단축키로 직접 멈췄을 때. 어디서 멈췄는지 알 수 있어요.\n어떻게: 재생 막대 자리에 멈춤 네모가 0.30초 동안 커지고 '멈췄어요 · ○번째 동작에서'가 약 2초 보여요.\n색: 빨간 멈춤 네모와 흰 글자, 짙은 바탕이에요(모든 화면 스킨에서 읽혀요).\n끄면 표시 없이 예전처럼 막대가 사라져요. 클릭은 막지 않아요."),
            new Effect("resultbars", "재생 결과 막대", "재생이 끝나면 성공·건너뜀·실패 막대가 차올라요",
                "언제: 매크로 재생이 끝났을 때(직접 멈춘 때는 제외). 몇 개가 잘 됐고 건너뛰었고 실패했는지 한눈에 알 수 있어요.\n어떻게: 성공(초록)·건너뜀(노랑)·실패(빨강) 막대가 0.44초 동안 차올라요. 막대 옆에 개수가 적혀요. 약 2.4초 뒤 사라져요.\n색: 막대마다 글자로도 구분돼요(어느 화면 스킨에서도 읽혀요).\n끄면 막대가 바로 다 찬 모습으로 보여요. 클릭은 막지 않아요."),
            new Effect("dupslide", "동작 복제 미끄럼", "동작을 복제하면 복제된 줄이 원래 줄 아래로 미끄러져 나와요",
                "언제: 매크로 편집에서 동작을 복제할 때. 원본과 복제본을 구분해서 볼 수 있어요.\n어떻게: 복제된 줄이 원래 줄 아래에서 0.32초 동안 미끄러져 내려와 자리를 잡고 아래 줄이 한 칸씩 밀려요.\n색: 대표색(스킨) 테두리예요.\n끄면 복제된 줄이 바로 생겨요."),
            new Effect("schedclock", "예약 시각 시계", "예약 시각을 바꾸면 작은 시계 바늘이 고른 시각으로 돌아가요",
                "언제: 매크로 예약 창에서 시각을 고를 때. 몇 시 몇 분인지 시계로도 볼 수 있어요.\n어떻게: 시각 칸 옆의 작은 시계의 시침·분침이 0.40초 동안 돌아 고른 시각을 가리켜요.\n색: 대표색(스킨) 바늘이에요(모든 화면 스킨에서 읽혀요).\n끄면 바늘이 바로 그 시각을 가리켜요."),
            // ── 9차: 캡처 6 + 매크로 6 ──
            new Effect("cropgrip", "자르기 손잡이 딱", "범위를 고르고 마우스를 떼면 네 모서리 손잡이가 바깥에서 모서리로 딱 붙어요",
                "언제: 캡처 화면에서 범위를 고르고 마우스를 뗄 때. 모서리를 끌어 다시 맞출 수 있다는 걸 알 수 있어요.\n어떻게: 네 모서리의 작은 네모 손잡이가 0.30초 동안 바깥에서 모서리로 딱 붙어요. 바로 찍는 때는 찍은 자리 위에 잠깐 나타났다 사라져요.\n색: 손잡이 테두리는 대표색(스킨)이고 안쪽은 흰색이에요. 찍힌 그림에는 들어가지 않아요.\n끄면 손잡이가 처음부터 모서리에 붙어 있어요."),
            new Effect("notetail", "글자 메모 꼬리선", "캡처 편집의 [메모]로 글을 붙이면 메모 상자가 내려앉고 꼬리선이 그 자리를 가리켜요",
                "언제: 캡처 편집 창에서 그림의 한 곳을 글로 설명하고 싶을 때([메모] 도구를 고르고 그 자리를 누르기).\n어떻게: 글을 적으면 메모 상자가 위에서 살짝 내려앉고 꼬리선이 눌렀던 자리까지 0.32초 동안 그어져요. 저장·복사되는 그림은 항상 완성된 모양이에요.\n색: 메모 상자는 연노랑 바탕에 어두운 글자, 선은 빨강이라 어느 화면 스킨에서도 읽혀요.\n끄면 메모 상자와 꼬리선이 바로 완성된 모양으로 붙어요."),
            new Effect("seamglow", "이어붙인 자리 빛", "긴 화면(스크롤) 캡처가 끝나면 장과 장이 이어진 자리마다 가는 선이 한 번 빛나요",
                "언제: 긴 화면 캡처(스크롤하며 이어 찍기)가 끝나 알림 미리보기가 뜰 때. 몇 군데가 이어졌는지 한눈에 알 수 있어요.\n어떻게: 알림의 작은 미리보기 위에 이어붙인 자리마다 얇은 선이 0.40초 동안 한 번 밝아졌다 사라져요. 저장·복사되는 그림에는 들어가지 않아요.\n색: 대표색(스킨) 선에 흰 빛을 겹쳐 어느 그림 위에서도 보여요.\n끄면 선 없이 미리보기만 나와요. 클릭은 막지 않아요."),
            new Effect("spotlight", "강조 조명", "고른 칸만 밝게 남고 바깥은 조금 밝았다가 천천히 어두워져요",
                "언제: 캡처 화면에서 창을 고르거나(W) 모자이크·번호 도장을 쓰려고 고른 칸을 그대로 둘 때. 어디가 고른 칸인지 시선이 모여요.\n어떻게: 고른 칸 바깥이 0.30초 동안 옅게 밝았다가 평소의 어두운 모양으로 돌아와요. 고른 칸은 계속 밝아요.\n색: 원래 화면을 옅게 비추는 것이라 색 선택은 없어요. 찍힌 그림에는 들어가지 않아요.\n끄면 바깥이 처음부터 어두워요."),
            new Effect("gridsnap", "격자 맞춤 줄", "범위를 끌다가 가장자리가 100칸 격자 줄에 맞으면 그 줄이 진해져요",
                "언제: 캡처 화면에서 범위를 끌어 고를 때. 가장자리를 정확한 자리(화면 왼쪽 위에서 100 · 200 · 300…)에 맞추고 싶을 때 도움이 돼요.\n어떻게: 가장자리가 격자 줄에 맞는 순간 그 줄이 0.28초 동안 진해지며 '격자 200' 같은 이름표가 보여요. 맞은 줄은 끌고 있는 동안 옅게 남아요. 범위가 저절로 움직이지는 않아요(보여 주기만 해요).\n색: 대표색(스킨) 줄에 흰 빛을 겹쳐요. 찍힌 그림에는 들어가지 않아요.\n끄면 줄이 보이지 않아요."),
            new Effect("dropspread", "캡처 끌어 놓기 퍼짐", "캡처 기록의 줄을 다른 창으로 끌어다 놓으면 놓은 자리에 테두리가 퍼져요",
                "언제: 설정 › 캡처의 [캡처 기록 보기]에서 줄을 끌어 다른 창(메모장·메일 등)에 놓을 때. 놓은 곳이 맞는지 알 수 있어요.\n어떻게: 놓는 순간 그 자리에 둥근 테두리가 0.34초 동안 퍼지며 '여기에 놓았어요'가 보여요. 파일이 그대로 전달돼요(저장한 파일이 없는 줄은 '저장한 파일이 없어요' 알림만 떠요).\n색: 대표색(스킨) 테두리에 흰 빛을 겹쳐요.\n끄면 표시 없이 놓는 동작만 해요."),
            new Effect("waitbar", "대기 시간 막대", "기다릴 시간을 막대로 끌어 정하면 길이와 초 숫자가 같이 늘어요",
                "언제: 매크로 동작을 편집하며 '시간(ms)'을 정할 때. 얼마나 오래 기다리는지 길이로 볼 수 있어요.\n어떻게: 동작 편집 창의 '시간' 아래 막대를 끌면 0.1초 단위로 숫자 칸이 바뀌고, 숫자를 직접 고치면 막대가 0.30초 동안 따라가요. 막대는 0~10초이고 그보다 길게는 숫자 칸에 직접 쓰세요.\n색: 막대는 대표색(스킨), 글자는 화면 글자색이라 어느 스킨에서도 읽혀요.\n끄면 막대가 바로 값을 가리켜요. 숫자 칸은 그대로 써요."),
            new Effect("branch", "조건 갈림길", "'글자·그림이 보이면 클릭' 편집 창에 보이면/안 보이면 두 갈래 선이 그려져요",
                "언제: '글자 보이면 클릭'·'그림 보이면 클릭' 동작을 만들거나 고칠 때. 못 찾았을 때 어떻게 되는지 눈으로 알 수 있어요.\n어떻게: 가운데 줄기에서 두 갈래 선이 0.40초 동안 뻗어 '보이면 → 그 자리 클릭' · '안 보이면 → 다음 동작/멈춤'에 닿아요. '못 찾으면' 설정을 바꾸면 선이 다시 그어져요. 글은 처음부터 다 보여요.\n색: 초록 계열 선은 대표색, 주황 선은 안 보일 때예요. 글자는 짙은 색이라 어느 스킨에서도 읽혀요.\n끄면 선이 바로 다 그려진 모양이에요."),
            new Effect("starfill", "즐겨찾기 별 채움", "문장·빠른 실행 판에서 ★ 고정을 하면 별 안쪽이 가운데부터 차올라요",
                "언제: 문장 고르기 판에서 자주 쓰는 문장에 ★ 고정을 걸 때. 고정됐는지 바로 알 수 있어요.\n어떻게: 별 테두리 안쪽이 가운데부터 0.26초 동안 채워져요. 고정을 풀 때는 별이 바로 사라져요.\n색: 대표색(스킨) 별이에요(글자와 겹치지 않게 이름 자리는 그대로예요).\n끄면 별이 바로 채워진 채 보여요."),
            new Effect("rowgap", "순서 바꾸기 비켜섬", "동작 줄을 끌어 놓을 자리 아래 줄들이 비켜서 자리를 열어 줘요",
                "언제: 매크로 편집에서 동작 줄을 끌어 순서를 바꿀 때. 놓으면 어디에 들어가는지 미리 볼 수 있어요.\n어떻게: 놓을 자리 아래 줄들이 0.34초 동안 한 칸의 절반쯤 아래로 비켜서 틈을 열고 대표색 막대가 그 틈에 보여요. 놓으면 기존 '목록 자리 바꿈'이 이어지고, 끌기를 그만두면 틈이 닫혀요.\n색: 대표색(스킨) 막대에 흰 빛을 겹쳐요. 줄 글자는 목록과 같아요.\n끄면 예전처럼 가는 선만 보여요."),
            new Effect("stepoff", "단계 끄기", "동작을 끄면 줄이 흐려지고 가운데 줄이 그어져요(재생 때 건너뛰어요)",
                "언제: 지우지 않고 잠깐 빼고 싶은 동작이 있을 때(오른쪽 클릭 › 이 단계 끄기). 다시 켜면 그대로 돌아와요.\n어떻게: 줄이 0.26초 동안 흐려지며 가운데 줄이 왼쪽부터 그어지고, 목록에서는 회색 글자·줄 그은 글씨로 '끔 …'이 보여요. 재생할 때는 그 동작을 건너뛰고 결과 요약에 '건너뜀'으로 세요.\n색: 줄은 대표색(스킨), 글자는 목록 글자색이에요.\n끄면 움직임 없이 바로 회색 줄로 바뀌어요(건너뛰기는 그대로예요)."),
            new Effect("brace", "반복 묶음 괄호", "[횟수 적용]을 하면 고른 줄들 왼쪽에 묶음 괄호가 그어지고 '× 3'이 붙어요",
                "언제: 매크로 편집에서 동작 여러 개의 횟수를 한꺼번에 정할 때([횟수 적용]). 어느 줄들에 적용됐는지 한눈에 알 수 있어요.\n어떻게: 고른 줄들 왼쪽에 괄호가 0.36초 동안 위아래로 그어지고 '× 3'이 붙었다가 1초쯤 뒤 사라져요. 각 줄이 그 횟수만큼 반복돼요(줄마다 '횟수' 칸에 들어가요).\n색: 대표색(스킨) 괄호에 흰 빛을 겹쳐요.\n끄면 표시 없이 횟수만 바뀌어요."),
        };
        internal static readonly string[] Speeds = { "빠름", "보통", "느림" };

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);
        const uint SPI_GETCLIENTAREAANIMATION = 0x1042;

        internal static bool WindowsAllows { get { return PhoneUi.Tile.WindowsAllows; } }   // 카드와 같은 조건(한 곳에서)
        internal const string LightKey = "움직임.가벼운모드";
        internal static bool LightMode { get { return Store.GetBool(LightKey, false); } }
        internal static bool AllOn { get { return !LightMode && Store.GetBool("움직임.전체", true); } }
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
            if (owner.IsDisposed) return;
            if (!Can(id) || Home != 0 && Home != Environment.CurrentManagedThreadId || !IsOnScreen(owner)) { End(step, done); return; }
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
        internal static bool IsOnScreen(Control owner)
        {
            if (!owner.Visible) return false;
            Form window = owner.FindForm();
            return window == null || window.WindowState != FormWindowState.Minimized;
        }
        static void Tick()
        {
            long now = Stopwatch.GetTimestamp();
            foreach (Job j in jobs.ToArray())
            {
                if (!jobs.Contains(j)) continue;
                if (j.Owner.IsDisposed) { jobs.Remove(j); continue; }
                float t = (float)((now - j.Start) * 1000.0 / Stopwatch.Frequency / j.Ms);
                if (t < 1f && Can(j.Id) && IsOnScreen(j.Owner)) { try { j.Step(Ease(t)); continue; } catch { } }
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
