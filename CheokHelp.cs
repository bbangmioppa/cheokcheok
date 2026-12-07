// 기능 설명(12/2): F1 '기능 설명' 창과 트레이·설정·버튼 풍선의 일부가 같은 표(HelpTable)를 쓴다.
// (풍선은 버튼 글자가 표의 이름과 같은 곳만 이어져요. 자기 설명이 이미 있는 칸은 그대로.)
// 기능을 새로 만들면 HelpTable 에 Add 한 줄만 더하면 된다. C# 5 문법만 사용.
using System;
using System.Collections.Generic;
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
    internal sealed class HelpEntry
    {
        public string Group, Name, KeyId, What, When, How;
        public string[] Names;      // 메뉴·버튼·설정에 적힌 이름들(첫 번째가 표에 보이는 이름)

        // 지금 정해진 단축키(바꾸면 따라 바뀜). 없거나 꺼졌으면 빈 글자
        public string Keys
        {
            get
            {
                if (KeyId.Length == 0) return "";
                if (!KeyId.StartsWith("=", StringComparison.Ordinal))
                {
                    HotkeyDef d = Hotkeys.ById(KeyId);
                    if (d == null || !d.Enabled || d.Current.Trim().Length == 0) return "";
                    return d.Digits ? d.Current.Trim() + "+숫자" : d.Current.Trim();
                }
                return HelpKey.Taken() ? "" : KeyId.Substring(1);   // "=F1": 못 바꾸는 키. 사용자가 F1 을 다른 데 쓰면 안 보여 줌
            }
        }
        // 툴팁: 첫 줄 '무엇을 해 줘요', 둘째 줄 '언제 · 단축키'
        public string Tip { get { string k = Keys; return What + "\n" + When + (k.Length > 0 ? " · " + k : ""); } }
        public string HowText { get { return Hotkeys.Fill(How).Replace("{datadir}", Store.DataName); } }
    }

    // F1 은 '기능 설명' 키지만, 같은 F1 을 단축키·매크로 실행 키·다음 단계 키로 정해 두었으면 그쪽이 먼저예요.
    internal static class HelpKey
    {
        internal static Func<MacroBook> Book;     // 본 창이 알려 줌
        internal static Func<bool> Playing;       // 매크로가 도는 중인가(본 창이 알려 줌)
        [DllImport("user32.dll")] static extern IntPtr GetMessageExtraInfo();

        internal static bool IsF1(string text)
        {
            uint mods; Keys key;
            return Hotkeys.Parse(text, false, out mods, out key) && mods == 0 && key == Keys.F1;
        }

        internal static bool Taken()
        {
            foreach (HotkeyDef d in Hotkeys.All) if (!d.Digits && d.Enabled && IsF1(d.Current)) return true;
            MacroBook book = Book == null ? null : Book();
            return book != null && FeatureSwitch.On("macro") && book.Items.Any(m => m.Steps.Count > 0 && IsF1(m.Hotkey));
        }

        internal static bool Busy { get { return Playing != null && Playing(); } }

        // 지금 받은 키가 척척 매크로가 보낸 것인가(매크로가 막 끝난 뒤에 도착하는 F1 까지 거름)
        internal static bool FromMacro() { return GetMessageExtraInfo() == Sender.Mark; }

        // 창에서 F1 을 눌렀을 때 기능 설명이 열려도 되나
        internal static bool F1Opens() { return !Taken() && !Busy && !FromMacro(); }

        internal static string ButtonText { get { return Taken() ? "기능 설명" : "기능 설명 (F1)"; } }
        internal static string SettingsStatus { get { return "바꾸면 바로 저장돼요.   " + (Taken() ? "기능 설명은 트레이 메뉴 '❓ 도움말'" : "F1 기능 설명"); } }
    }

    // 12/3 검색: 붙여 쓴 말("화면캡처")·초성("ㅋㅊ")·같은 뜻 말("스킨")까지 찾아요. 홈 찾기 칸과 기능 설명이 같이 써요
    internal static class FindWords
    {
        static readonly Dictionary<string, string[]> Same = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase) {
            { "스킨", new[] { "화면꾸미기" } }, { "테마", new[] { "화면꾸미기" } }, { "다크", new[] { "화면꾸미기" } }, { "어두운", new[] { "화면꾸미기" } }, { "색상", new[] { "화면꾸미기" } },
            { "ocr", new[] { "글자뽑기" } }, { "상용구", new[] { "문장" } }, { "자동입력", new[] { "매크로" } } };

        static string Squash(string s) { return new string((s ?? "").Where(c => !char.IsWhiteSpace(c)).ToArray()); }
        static bool Has(string hay, string w) { return hay.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0; }
        static bool Word(string hay, string[] names, string w)
        {
            if (Has(hay, w) || names.Any(n => Chosung.Match(w, n))) return true;
            string[] other;
            return Same.TryGetValue(w, out other) && other.Any(o => Has(hay, o));
        }

        // 통째로(띄어쓰기 무시) 맞거나, 띄어 쓴 낱말이 모두 맞으면 찾은 것
        internal static bool Matches(string text, string[] names, string query)
        {
            string q = (query ?? "").Trim();
            if (q.Length == 0) return true;
            string hay = Squash(text);
            return Word(hay, names, Squash(q)) || q.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).All(w => Word(hay, names, w));
        }
    }

    internal static class HelpTable
    {
        internal static readonly List<HelpEntry> All = new List<HelpEntry>();
        static string group;

        // 이름("|"로 다른 이름) · 단축키 id("" 없음, "=F1" 고정) · 무엇 · 언제 · 어떻게(2~3줄, {단축키id} 쓸 수 있음)
        static void Add(string names, string keyId, string what, string when, string how)
        {
            string[] list = names.Split('|');
            All.Add(new HelpEntry { Group = group, Name = list[0], Names = list, KeyId = keyId, What = what, When = when, How = how });
        }

        static string Clean(string s) { return (s ?? "").Replace("📋", "").TrimStart('●', '▶', '■', '⌨', '⚙', '+', '←', '✨', '★', ' ').TrimEnd(' ', '→', '…'); }

        internal static HelpEntry Find(string text)
        {
            string t = Clean(text);
            int count = t.LastIndexOf(" (", StringComparison.Ordinal);
            if (t.StartsWith("새로 생긴 것", StringComparison.Ordinal) && count > 0) t = t.Substring(0, count);
            if (t.Length == 0) return null;
            return All.FirstOrDefault(e => e.Names.Any(n => Clean(n) == t));
        }

        // 풍선을 '어느 동작의 설명인지'로 이어 둠. 버튼은 약하게만 가리켜서 붙잡아 두지 않아요.
        sealed class TipLink { internal WeakReference At; internal ToolTip Tips; internal Func<string> Text; }
        static readonly List<TipLink> links = new List<TipLink>();
        static bool Dead(TipLink l) { var c = l.At.Target as Control; return c == null || c.IsDisposed; }
        internal static int LinkCount { get { links.RemoveAll(Dead); return links.Count; } }

        // 단축키 글자가 들어가는 풍선은 이걸로 달아요(키를 바꾸면 RefreshTips 가 다시 씀)
        internal static void Bind(Control c, ToolTip tips, Func<string> text)
        {
            tips.SetToolTip(c, text());
            links.RemoveAll(l => Dead(l) || (l.Tips == tips && l.At.Target == c));
            links.Add(new TipLink { At = new WeakReference(c), Tips = tips, Text = text });
        }

        internal static void Bind(Control c, ToolTip tips, HelpEntry e) { Bind(c, tips, delegate { return e.Tip; }); }

        // 창 안의 버튼·체크 칸 중 표에 이름이 있는 곳에 설명 풍선을 달아요(이미 설명이 있는 칸은 그대로 둠)
        internal static void Attach(Control root, ToolTip tips)
        {
            if (root == null) return;
            if (root is ButtonBase && tips.GetToolTip(root).Length == 0)
            {
                HelpEntry e = Find(root.Text);
                if (e != null) Bind(root, tips, e);
            }
            foreach (Control c in root.Controls) Attach(c, tips);
        }

        // 풍선 묶음(ToolTip)을 치우기 전에: 그 묶음에 이어 둔 것을 지움
        internal static void Forget(ToolTip tips) { links.RemoveAll(l => Dead(l) || l.Tips == tips); }

        // 버튼들을 치우기 전에: 풍선 묶음이 계속 붙잡지 않게 뺌
        internal static void Release(Control root, ToolTip tips)
        {
            tips.SetToolTip(root, null);
            links.RemoveAll(l => Dead(l) || (l.Tips == tips && l.At.Target == root));
            foreach (Control c in root.Controls) Release(c, tips);
        }

        // 단축키가 바뀐 뒤: 이어 둔 풍선 글을 새로 씀
        internal static void RefreshTips()
        {
            links.RemoveAll(Dead);
            foreach (TipLink l in links) l.Tips.SetToolTip((Control)l.At.Target, l.Text());
        }

        internal static bool Matches(HelpEntry e, string query)
        {
            if (string.IsNullOrWhiteSpace(query)) return true;
            string all = e.Group + " " + string.Join(" ", e.Names) + " " + e.What + " " + e.When + " " + e.HowText + " " + e.Keys;
            return FindWords.Matches(all, e.Names, query);
        }

        static HelpTable()
        {
            group = "문장 넣기";
            Add("문장 고르기|판 열어 보기", "phrase_pick", "적어 둔 문장을 골라 넣어요", "번호가 기억 안 날 때",
                "{phrase_pick} → 판에서 숫자 1~0을 눌러요.\n←→ 나 A~D 키로 줄을 바꿔요. 40자리예요.\n글자나 초성을 치면 바로 찾아요. '★ 자주' 줄에는 고정한 것과 자주·최근 쓴 문장이 모여요(오른쪽 클릭 또는 Ctrl+P = ★ 고정/풀기).");
            Add("선택한 글을 문장으로 저장", "phrase_save", "고른 글을 A·B줄에 담아요", "방금 쓴 글을 다시 쓸 것 같을 때",
                "글을 블록으로 고른 뒤 {phrase_save}.\n지금 문장을 보면서 자리를 고르고 '여기에 저장'. 이미 있는 자리는 덮어쓰기 전에 물어봐요.\n숫자 = A줄, Shift+숫자 = B줄.");
            Add("A줄 바로 넣기", "phrase_A", "판 없이 A줄 문장을 넣어요", "자주 쓰는 10개를 칠 때",
                "글 칠 곳을 누른 뒤 단축키 + 숫자.\n문장은 '내 목록 > 자주 쓰는 문장'에서 적어요.");
            Add("B줄 바로 넣기", "phrase_B", "판 없이 B줄 문장을 넣어요", "A줄이 꽉 찼을 때",
                "글 칠 곳을 누른 뒤 단축키 + 숫자.\nC·D줄은 문장 고르는 판에서만 골라요.");
            Add("저장한 문장 찾기", "phrase_search", "적어 둔 문장을 검색해요", "자리를 잊었을 때",
                "낱말을 치고 Enter로 넣어요. ★ 고정한 것과 자주 쓴 것이 위에 보여요. 문장 그룹을 만들면 '그룹' 칸에서 골라 좁혀요.");
            Add("문장 그룹 편집", "", "문장을 묶음 이름으로 나눠요", "검색 결과를 좁힐 때",
                "자리마다 그룹 이름을 적고 '저장'.\n같은 이름은 검색 창의 '그룹' 칸에서 한 묶음이 돼요.");
            Add("문장 넣은 뒤 원래 복사한 글자 되살리기", "", "넣기 전 복사한 글자를 되돌려요", "복사해 둔 글이 있을 때",
                "설정 > 문장 넣기에서 켜고 꺼요. 척척은 붙여넣기 방식으로 문장을 넣어요.\n되돌리는 것은 글자뿐이에요. 복사해 둔 그림·파일은 되돌리지 못해요.");
            Add("문장을 넣을 때 한글·영문 입력 상태 맞추기", "", "한/영 상태를 글에 맞춰요", "넣은 뒤 바로 이어 칠 때",
                "넣는 글을 보고 한글·영문을 맞춰요.\n설정 > 문장 넣기에서 끌 수 있어요.");

            group = "빠른 실행";
            Add("빠른 실행", "run_pick", "자주 여는 것을 골라 열어요", "파일·주소를 바로 열 때",
                "{run_pick} → 숫자를 누르거나 이름·초성을 쳐요.\n자리는 '내 목록 > 빠른 실행'에서 넣어요(40자리).");
            Add("A줄 바로 실행", "run_A", "판 없이 A줄 항목을 열어요", "같은 걸 매일 열 때",
                "처음에는 꺼져 있어요.\n'단축키 모음'에서 키를 정하면 숫자와 함께 써요.");

            Add("아침 시작 묶음", "", "빠른 실행 목록에서 여러 항목을 함께 열어요", "업무 시작에 필요한 문서·사이트를 준비할 때",
                "홈 또는 트레이에서 '아침 시작 묶음'을 열어요. 함께 열 항목에 체크하고 [묶음 열기]를 눌러요.");
            Add("마감 D-day 띠", "", "오늘부터 마감일까지 남은 날을 홈에서 보여 줘요", "마감 날짜를 놓치지 않고 싶을 때",
                "홈의 '마감일 설정'을 누르고 할 일과 날짜를 적어요. 띠를 다시 누르면 고치거나 표시를 끌 수 있어요.");

            group = "화면 도구";
            Add("캡처 모자이크", "", "사진 속 표시한 곳을 모자이크 무늬로 가려요", "이름·연락처를 가리고 화면을 보여 줄 때",
                "캡처에서 [모자이크 (M)] → 캡처 영역 → 가릴 곳 순서로 끌어요. Ctrl+Z는 한 개 취소, Enter로 캡처해요. 저장·복사·고정에서 쓸 수 있어요.");
            Add("화면 캡처 (저장 + 복사)|찍어 보기", "capture", "끌어서 고른 곳을 찍어요", "사진을 남기고 붙일 때",
                "끌면 클립보드에 복사해요. 설정 \"'저장 + 복사'로 찍을 때 파일로도 저장하기\"가\n켜져 있을 때만 캡처 폴더(기본 {datadir}\\캡처)에 파일도 남아요.\n찍는 중 숫자 1~6으로 방식, Enter는 마우스가 있는 모니터 전체, Esc 취소.");
            Add("화면 캡처 (클립보드에만)", "capture_clip", "파일 없이 복사만 해요", "바로 붙이고 말 때",
                "고른 뒤 붙일 곳에서 Ctrl+V.\n캡처 폴더에는 남지 않아요.");
            Add("화면 캡처해서 고정", "capture_pin", "찍은 그림을 화면에 띄워 둬요", "보면서 옮겨 적을 때",
                "끌어서 옮기고 휠로 크기를 바꿔요.\n두 번 클릭하거나 Esc로 닫아요. 오른쪽 클릭에 메뉴가 있어요.");
            Add("캡처해서 글자 뽑기", "capture_ocr", "그림 속 글자를 읽어 복사해요", "복사 안 되는 글을 옮길 때",
                "글자가 있는 곳을 끌면 읽은 글을 복사해요.\nWindows 안의 기능이라 인터넷을 안 써요.");
            Add("움직임 녹화 (ESC로 끝)|움직임 캡처", "", "고른 곳의 움직임을 녹화해요", "쓰는 법을 보여 줄 때",
                "곳을 끌면 시작, Esc로 끝내요. 길이(1~10초)와\n형식(GIF·MP4·AVI)은 설정 > 화면 도구에서 골라요.");
            Add("긴 화면 캡처 (스크롤하며 이어 찍기)", "capture_long", "내려 가며 찍어 한 장으로 붙여요", "한 화면에 안 담길 때",
                "내려갈 곳을 끌어요. 마무리하면 그때까지 찍은 만큼 복사해요(Esc도 취소가 아니에요).\n직접(처음 설정): 마우스를 고른 칸 안에 두고 Enter·Esc 마무리, Space 멈춤/다시. [끝내기] 단추는 안내판이 떴을 때만 있어요.\n자동: Esc나 마우스 오른쪽 클릭으로 마무리해요.");
            Add("번호 도장", "", "클릭한 곳에 차례대로 번호를 붙여요", "설명 순서나 확인 위치를 표시할 때",
                "캡처(저장·복사·고정)에서 ‘번호 도장’(N)을 켜고 영역을 끌어 고른 뒤 클릭해요. Enter로 찍어요.\n형광펜에서도 ‘번호 도장’을 켜고 클릭해요. Ctrl+Z 한 개 취소 · Delete 모두 지우기.");
            Add("3초 뒤 찍기", "capture_delay", "3·2·1을 센 뒤 찍는 화면이 떠요", "메뉴를 펼친 모습처럼 누르고 있어야 보이는 화면을 찍을 때",
                "트레이 '화면 캡처 > 3초 뒤 찍기'를 눌러요(찍는 화면에서는 T). 화면 위쪽에 3·2·1이 보이는 동안 찍고 싶은 모습을 만들어 두면, 그 모습 그대로 멈춘 화면에서 끌어 골라요.\n세는 중에 한 번 더 누르면 취소예요.");
            Add("캡처 편집 창|캡처 뒤 편집 창 열기", "", "찍은 사진에 네모·화살표·번호를 표시해요", "'여기를 보세요'를 표시해 보낼 때",
                "저장·복사로 찍으면 편집 창이 떠요. [네모] [화살표]는 끌고, [번호]는 누르면 1, 2, 3…이 찍혀요.\nCtrl+Z 되돌리기 · Ctrl+C 복사 · Ctrl+S 저장('_표시' 파일) · Esc 닫기. 원본은 찍을 때 이미 복사·저장돼요.\n매크로를 녹화·실행하는 중에는 안 떠요.\n끄기: 설정 > 화면 도구 '캡처 뒤 편집 창 열기'.");
            Add("캡처 보관", "", "오래된 캡처를 휴지통으로 보내요", "캡처가 쌓였을 때",
                "기본은 '계속'(아무것도 안 지움)이에요. 30·90일을 고를 때 지울 파일이 있으면 먼저 물어봐요.\n고른 뒤에는 척척을 켠 직후와 6시간마다 오래된 척척 캡처를 휴지통으로 보내요.");
            Add("Win + Shift + S 를 척척 캡처로 쓰기", "", "Windows 캡처 대신 척척이 떠요", "손에 익은 키를 쓸 때",
                "척척이 켜져 있을 때만 바뀌어요.\n설정 창을 닫으면 적용돼요.");
            Add("형광펜|그어 보기", "highlight", "화면 위에 반투명 줄을 그어요", "설명하며 짚을 때",
                "끌면 그어져요. 1~5 색, 휠 굵기, 오른쪽 클릭 한 줄 지우기.\nEnter 줄 남기고 일하기 · Esc 다 지우고 끝.");

            group = "창 다루기";
            Add("화면 꺼짐 방지", "", "켜 둔 동안 화면이 안 꺼지고 컴퓨터가 안 자요", "긴 내려받기·발표 중에 화면이 꺼지면 곤란할 때",
                "트레이 '켜 두기 > 화면 꺼짐 방지'를 눌러 켜고, 한 번 더 눌러 꺼요. 척척을 끝내면 저절로 꺼져요.\n마우스를 대신 움직이지 않아요. 회사 보안 프로그램의 자동 잠금은 못 막을 수 있어요.");
            Add("꺼진 프로그램 다시 켜기", "", "지켜보다가 꺼지면 다시 켜요", "늘 켜 둘 프로그램이 가끔 저절로 꺼질 때",
                "트레이 '켜 두기 > 꺼진 프로그램 다시 켜기'에서 .exe를 넣고 [감시 시작].\n직접 끈 것도 다시 켜니, 끌 때는 먼저 [감시 중지]. 내가 마우스·키보드를 쓰는 중이면 손을 뗀 뒤에 켜고, 1분에 5번 넘게 꺼지면 그 프로그램은 멈춰요.");
            Add("창 배치|창 배치 저장·관리", "", "창 위치를 이름 붙여 저장해요", "출근 때 창을 늘어놓을 때",
                "창을 놓고 지금 배치를 저장해 둬요.\n되돌리기는 {win_layout}. 안 켜진 프로그램은 건너뛰어요.");
            Add("창 배치 되돌리기", "win_layout", "저장한 자리로 창을 옮겨요", "창이 흩어졌을 때",
                "배치가 하나면 바로, 여러 개면 골라서 되돌려요.\n저장한 게 없으면 관리 창이 열려요.");
            Add("현재 창 항상 위", "win_top", "지금 창을 맨 위에 붙잡아요", "계산기를 보며 일할 때",
                "원하는 창을 누른 뒤 단축키.\n한 번 더 누르면 풀려요.");
            Add("현재 창 반투명", "win_dim", "지금 창을 비치게 만들어요", "뒤 글을 같이 볼 때",
                "한 번 더 누르면 원래대로 돌아와요.\n진하기는 설정 > 화면 도구 '창 불투명도'.");
            Add("현재 창 다음 모니터로", "win_monitor", "지금 창을 옆 모니터로 보내요", "모니터가 2대 이상일 때",
                "옮길 창을 누른 뒤 단축키.\n모니터가 한 대면 알려 주고 그대로 둬요.");
            Add("마우스 좌표 보기·복사|마우스 좌표 단축키", "mouse_coords", "커서 위치 숫자를 복사해요", "매크로 위치를 잡을 때",
                "좌표를 알고 싶은 곳에 커서를 두고 단축키 → X=.., Y=.. 모양으로 복사돼요.\n키는 '매크로 편집' 창이나 단축키 모음에서 바꿔요.");


            group = "날짜·금액·글";
            Add("합계 검산 (엑셀)|합계 검산|합계 검산 열기", "", "엑셀의 합계·수식 실수를 찾아 색을 칠해요", "내역서·집계표를 보내기 전에",
                "창에 .xlsx 파일을 끌어다 놓아요. 원본은 읽기만 하고 '_검사본' 파일을 옆에 새로 저장해요.\n정상인 칸은 검사본 '무시' 칸에 O를 적고 저장해 다시 놓으면 다음부터 빠져요. 인터넷을 안 써요.");
            Add("오늘 날짜 넣기|날짜 넣기", "date", "오늘 날짜를 바로 넣어요", "문서에 날짜를 칠 때",
                "글 칠 곳을 누른 뒤 {date}.\n모양은 설정 > 날짜·금액·계산에서 바꿔요.");
            Add("날짜+시각 넣기", "datetime", "날짜와 지금 시각을 넣어요", "기록에 시간을 남길 때",
                "글 칠 곳을 누른 뒤 {datetime}.\n모양은 설정에서 바꿔요.");
            Add("금액 한글로 바꾸기|숫자 넣는 창 열기", "money", "숫자를 '금○○원'으로 써 줘요", "공문·계약 금액을 쓸 때",
                "숫자를 블록으로 고르고 {money} 하면 바로 바뀌어요.\n안 고르면 숫자 창: Enter 넣기, Ctrl+Enter 복사.");
            Add("선택한 글 바꾸기", "text_tools", "고른 글의 모양을 바꿔요", "대소문자·번호를 손볼 때",
                "글을 블록으로 고른 뒤 {text_tools}.\n대·소문자, 공백·줄바꿈 정리, 번호 붙이기가 돼요.");
            Add("빠른 메모", "quick_memo", "오늘 날짜 메모장을 열어요", "통화 중 받아 적을 때",
                "날짜별로 {datadir}\\메모 에 저장돼요.\n창을 닫아도 저장해요.");
            Add("전화 메모 카드", "", "누가 전화했는지, 내용과 다음 할 일을 날짜별 메모로 남겨요", "통화 중에 회신할 내용을 적어 둘 때",
                "빠른 메모에서 [전화 메모 카드]를 눌러 필요한 칸을 적은 뒤 [메모에 추가]를 누르세요.");
            Add("숫자 단위 바꾸기", "unit_convert", "전력·전선·금액 단위를 바꿔요", "kW·sq·만원을 바꿔 적을 때",
                "kW↔W, mm²↔sq, 원↔만원↔억원이 돼요.\n{unit_convert} → 값과 방향을 고르고 복사하거나 바꿔 넣어요.");
            Add("날짜 계산기 열기", "date_calc", "며칠 뒤·며칠 사이를 세 줘요", "기한을 따질 때",
                "근무일 계산은 토·일을 빼요.\n등록한 공휴일도 뺄 수 있어요(설정).");
            Add("공휴일 목록 편집", "", "근무일에서 뺄 날을 적어요", "연휴가 새로 생겼을 때",
                "날짜를 적고 저장해요.\n'근무일 계산에서 등록한 공휴일 빼기'가 켜져 있어야 빠져요.");
            Add("공문·내역서 틀 넣기", "template_fill", "빈칸만 채워 글을 만들어요", "같은 모양 공문을 쓸 때",
                "{template_fill} → 틀을 고르고 빈칸을 채워요.\n틀은 '공문·내역서 틀 편집'에서 고쳐요.");
            Add("공문·내역서 틀 편집", "", "자주 쓰는 글 틀을 고쳐요", "문구가 바뀌었을 때",
                "틀을 고르고 내용을 고친 뒤 저장해요.\n저장은 {datadir} 폴더에만 돼요.");

            group = "매크로";
            Add("매크로 녹화 시작·끝|이 자리에 녹화", "macro_rec", "친 키와 클릭을 기억해요", "같은 일을 되풀이할 때",
                "'내 목록 > 매크로'에서 자리를 고르고 녹화해요. 끝낼 때 {macro_rec} 또는 '녹화 끝'.\n클릭은 왼쪽·오른쪽·가운데 버튼만 담겨요. 마우스 이동·휠은 안 담겨요.");
            Add("녹화 중 누른 자리에 번호 점 보이기|클릭 위치 보기", "", "누른 자리에 번호 점을 보여 줘요", "녹화가 잘 되는지, 어디를 누르는 매크로인지 볼 때",
                "녹화하는 동안 누른 자리마다 점과 번호가 떠요(번호 = 매크로 칸 동작 목록 번호). 녹화를 끝내면 사라져요.\n파랑 동그라미 = 왼쪽 클릭 · 주황 네모 = 오른쪽 클릭 · 겹 테두리 = 두 번 클릭.\n저장한 매크로는 매크로 칸의 '클릭 위치 보기'로 20초 동안 봐요. 점은 마우스가 그대로 통과하고 캡처·그림 찾기에 안 찍혀요.\n끄기: 설정 > 매크로 > '녹화 중 누른 자리에 번호 점 보이기'.");
            Add("매크로 실행|실행", "macro_pick", "기억한 동작을 다시 해요", "반복 작업을 맡길 때",
                "{macro_pick} → 숫자로 골라요.\n멈출 때는 Esc 또는 {macro_stop}.");
            Add("매크로 바로 실행", "macro_run", "판 없이 번호로 실행해요", "자주 돌리는 매크로가 있을 때",
                "처음에는 꺼져 있어요.\n'단축키 모음'에서 키를 정하면 숫자와 함께 써요.");
            Add("매크로 멈춤", "macro_stop", "도는 매크로를 바로 세워요", "엉뚱하게 움직일 때",
                "도는 매크로는 Esc나 {macro_stop} 로 멈춰요.\n녹화는 Esc로 안 끝나요. {macro_stop}, {macro_rec} 또는 '녹화 끝'을 써요.");
            Add("매크로 다음 단계|다음 단계 단축키", "macro_next", "한 동작씩 넘겨 가며 해요", "처음 시험해 볼 때",
                "설정 > 매크로의 '한 단계씩 실행하기'를 켜요. 전체 수동 매크로에 적용돼요\n(자동 실행 조건으로 도는 것은 빼요). 실행한 뒤 이 키로 한 동작씩 넘겨요.\n키는 '매크로 편집' 창이나 단축키 모음에서 바꿔요.");
            Add("마지막 매크로 한 번 더", "macro_again", "방금 돌린 매크로를 또 돌려요", "같은 매크로를 몇 번 이어서 돌릴 때",
                "{macro_again} → 목록을 열지 않고 방금 직접 돌린 매크로를 한 번 더 해요(척척을 끄면 잊어요).\n목록·▶·개별 단축키·마우스 버튼으로 돌린 것을 기억해요(자동 실행 조건으로 돈 것·누르는 동안 반복은 빼요). 매크로 설정(사람 우선·반복)은 그대로예요.\n지웠거나 이름을 바꿨거나 동작을 고쳤거나 다시 녹화·가져오기를 했으면 안내만 해요. 키 바꾸기·끄기는 설정 > 매크로.");
            Add("매크로 편집", "", "녹화한 동작을 손봐요", "순서·시간을 고칠 때",
                "동작 추가·고치기·순서 바꾸기·지우기를 해요.\n단축키·마우스 버튼·앱 이름·반복 방식도 여기서 정해요.");
            Add("복사해서 새로", "", "매크로를 빈 자리에 복사해요", "조금만 다른 걸 만들 때",
                "단축키·마우스 버튼은 겹치지 않게 비워 둬요.\n빈 자리가 있어야 해요.");
            Add("고른 동작 지우기", "", "목록에서 고른 동작을 빼요", "잘못 녹화된 줄이 있을 때",
                "녹화된 동작 목록에서 여러 줄을 고를 수 있어요.\n누르면 바로 지워지니 확인하고 눌러요.");
            Add("매크로 비우기", "", "이 자리 매크로를 통째로 지워요", "자리를 새로 쓸 때",
                "한 번 더 물어본 뒤 지워요.\n되돌리기는 없어요. 필요하면 먼저 내보내 둬요.");
            Add("시간 바꾸기", "", "여러 동작의 대기 시간을 바꿔요", "전체를 느리게 할 때",
                "매크로 편집 창에서 써요.\n바꾼 뒤 '저장'을 눌러야 남아요.");
            Add("실행 기록 보기", "", "매크로가 돈 기록을 보여요", "언제 돌았는지 볼 때",
                "설정 > 매크로에 있어요.\n설정 > 일반 '오래된 기록 자동 정리'가 켜져 있으면, 기록이 커졌을 때 켜면서 최근 2,000줄만 남겨요.");
            Add("매크로 한 파일로 내보내기", "", "매크로를 파일 하나로 담아요", "다른 PC에 옮길 때",
                "저장할 곳을 고르면 .cheokmacro 파일이 생겨요.\n받는 쪽은 '가져오기'를 써요.");
            Add("매크로 한 파일에서 가져오기", "", "내보낸 매크로를 불러와요", "옮겨 온 파일이 있을 때",
                ".cheokmacro 파일을 고르면 먼저 물어봐요.\n'예'를 누르면 매크로 자리 10개가 파일 내용으로 바뀌어요.");
            Add("조건에 맞으면 매크로 자동 실행", "", "정한 때에 매크로를 돌려요", "자리를 비워도 돌릴 때",
                "'자동 실행 조건 편집'에서 조건을 정해요.\n실행 중 앞 창이 바뀌면 멈춰요.");
            Add("자동 실행 조건 편집", "", "언제 자동으로 돌릴지 정해요", "자동 실행을 쓸 때",
                "위의 '자동 실행' 칸을 켜야 움직여요.\n척척이 켜져 있어야 해요.");

            group = "알리미";
            Add("알림 추가|알리미 칸 가기", "", "정한 시각에 알려 줘요", "회의·전화를 잊기 쉬울 때",
                "'알림' 화면에서 시각과 내용을 적어요.\n매일·평일(토·일만 제외)·한번 중에 골라요.");
            Add("알림 미리 보기", "", "알림 창 모양을 보여 줘요", "어떻게 뜨는지 볼 때",
                "누르면 지금 바로 알림이 한 번 떠요.\n저장한 알림은 바뀌지 않아요.");
            Add("고른 알림 지우기", "", "표에서 고른 알림을 지워요", "끝난 일정을 치울 때",
                "줄을 고르고 누르면 한 번 더 물어봐요.\n잠깐 끄려면 '켜기' 칸만 풀어요.");
            Add("알림 소리", "", "알림과 함께 소리를 내요", "화면을 안 보고 있을 때",
                "설정 > 알리미에서 소리를 골라요. 소리 없이 알림을 받으려면 '끄기'를 골라요.");
            Add("매크로 도는 동안 알림 잠깐 쉬기", "", "알림이 클릭을 안 가로채게 해요", "긴 매크로를 돌릴 때",
                "이 칸이 켜져 있으면 매크로를 돌리거나 녹화하는 동안 알림을 미루고 30초마다 다시 봐요.\n끝난 뒤에 떠요(알림이 켜져 있고 척척이 계속 켜져 있을 때). 설정 > 알리미.");
            Add("매크로 예약|예약 알림", "", "정한 시각에 매크로 시작 알림을 띄워요", "같은 작업을 정해진 시간에 할 때",
                "척척 알림 아이콘 → 매크로 예약에서 매크로와 시각을 골라 저장하세요. 그 시각에 오른쪽 아래 알림이 뜨면 실행할 창을 앞에 두고 [▶ 지금 시작]을 누르세요. 누르지 않으면 실행하지 않아요.");
            Add("조건 자동 누르기|버튼 자동 누르기|자동 클릭|글자 자동 클릭|단어 클릭", "", "원하는 버튼·글자가 나타나면 대신 눌러요", "‘확인’·‘다음’이 뜰 때까지 기다려야 할 때",
                "척척 알림 아이콘 → 조건 자동 누르기에서 ‘버튼 가리켜 추가’(버튼을 한 번 클릭해 등록) 또는 ‘단어로 추가’(‘다음’ 같은 글자)를 고르세요. ‘아니면’에서 정한 초(3~30초) 안에 안 보이면 다른 단어를 누르거나 알림만 하게 할 수 있어요. 새 조건은 🧪 시험 모드라 누를 뻔한 곳만 빨간 테두리로 보여 주고 기록해요. 한 주쯤 지켜본 뒤 고치기에서 시험 모드를 끄세요. 결제·로그인·약관·삭제·보안 창은 늘 안 누르고, 급하면 ⛔ 모두 멈춤(Ctrl+Alt+F10). 매크로 편집기의 ‘추가 → 글자 보이면 클릭’ 단계도 같은 규칙이에요.");

            group = "설정·도우미";
            Add("서식 없이 붙여넣기|글자 끌기", "", "복사한 글에서 글자만 옮겨요", "색이나 글꼴 없이 옮길 때",
                "트레이의 ❓ 도움말 → 서식 없이 붙여넣기에서 [복사한 글 읽기]를 눌러요. [글자 끌기]를 끌어 원하는 입력 칸에 놓으세요. 끌어놓기를 지원하는 칸에서 쓸 수 있어요.");
            Add("기능 찾기 판|기능 설명|기능 설명 찾기", "=F1", "기능 이름과 여는 방법을 알려 줘요", "메뉴 위치나 단축키를 찾을 때",
                "본 창이나 설정 창에서 F1, 또는 홈·트레이의 '❓ 도움말'. 검색 칸에서 Esc는 검색어부터 지워요.\nF1을 단축키·매크로 실행 키·다음 단계 키로 정해 두면 F1은 그쪽이 먼저예요.\n매크로가 도는 동안에는 열지 않아요.");
            Add("척척 도우미 열기|척척 도우미 창 열기", "open", "본 창을 다시 보여 줘요", "창을 닫아 둔 뒤",
                "트레이 아이콘을 두 번 눌러도 열려요.\n창을 닫아도 척척은 켜져 있어요.");
            Add("설정", "", "모든 설정을 한곳에서 바꿔요", "내 입맛에 맞출 때",
                "왼쪽 '설정 찾기'에 낱말을 치면 위치를 알려 줘요.\n바꾸면 바로 저장돼요.");
            Add("단축키 한눈에 보기|단축키 모음 보기", "help", "단축키를 한 장에 모아 보여요", "키가 기억 안 날 때",
                "{help} 로 띄워요. Ctrl·Alt·Shift만 누르고 있으면 그대로 있고,\n다른 키를 누르거나 클릭하거나 다른 창으로 가면 닫혀요.");
            Add("단축키 모음|단축키 바꾸기", "", "단축키를 원하는 키로 바꿔요", "다른 프로그램과 겹칠 때",
                "설정 > 일반 > '단축키 모음'에서 줄을 골라 바꿔요. 겹치면 알려 줘요.\n'단축키가 겹치면 빈 키 추천'이 켜져 있고 후보를 찾으면 빈 키도 권해요.");
            Add("처음 안내 다시 보기|처음 안내 보기", "", "처음 켤 때 안내를 다시 봐요", "기본을 다시 익힐 때",
                "다섯 쪽짜리 안내예요.\n언제든 닫아도 돼요.");
            Add("사용할 기능 고르기", "", "안 쓰는 기능을 꺼 둬요", "단축키를 줄이고 싶을 때",
                "끈 기능은 단축키도 쉬어요.\n홈 타일은 회색으로 보여요.");
            Add("컴퓨터를 켜면 자동으로 켜기", "", "로그인하면 척척이 켜져요", "매일 쓰는 PC일 때",
                "창 없이 트레이에만 떠요.\n설정 > 일반에서 끌 수 있어요.");
            Add("Windows 키를 길게 눌러 단축키 보기", "", "Windows 키로 안내를 띄워요", "키를 슬쩍 확인할 때",
                "0.45초쯤 누르고 있으면 떠요.\n손을 떼면 닫혀요.");
            Add("다른 PC로 옮기기: 내보내기", "", "설정·문장·알림을 담아 줘요", "PC를 바꿀 때",
                ".cheokall 파일 하나에 설정·문장·그룹·빠른 실행·알림.\n매크로는 따로 내보내요.");
            Add("다른 PC에서 불러오기", "", "옮겨 온 파일을 적용해요", "새 PC를 꾸밀 때",
                ".cheokall 파일을 골라요.\n지금 내용은 {datadir}\\가져오기전_백업 에 먼저 남겨요.\n예전 .cheokset 파일을 열면 설정만 적용해요.");
            Add("설정·문장·매크로 자동 보관", "", "바뀌면 알아서 남겨 둬요", "실수로 바꿨을 때를 대비할 때",
                "저장할 때와 켜 둔 날 하루 한 번, 설정 폴더 속 ‘자동보관’에 남겨요.\n설정 > 일반에서 최근 변경 30개와 날짜별 14일의 기본값을 바꿀 수 있어요.");
            Add("자동 보관에서 되돌리기", "", "예전 설정·문장·매크로로 돌아가요", "문장을 지우거나 덮어썼을 때",
                "때를 고르고 '이 때로 되돌리기'를 눌러요.\n설정·문장·매크로와 알림·빠른 실행·틀을 되돌려요. 직전 자료도 보관하고 다시 켜져요.");
            Add("일일 사용 기록 보기", "", "단축키를 얼마나 썼는지 봐요", "아낀 시간을 볼 때",
                "아낀 시간은 한 번에 5초로 어림한 값이에요.\n기록은 {datadir} 폴더에만 있어요.");
            Add("화면 꾸미기", "", "밝기·대표 색·글자 크기를 골라요", "눈이 편한 모양을 찾을 때",
                "설정 > 화면 꾸미기에서 골라요.\n밝기(밝게↔어둡게)가 실제로 바뀔 때만 설정 창을 닫을 때 척척이 다시 켜져요.");
            Add("내 설정 폴더 열기", "", "설정이 든 폴더를 보여 줘요", "파일을 챙길 때",
                "{datadir} 폴더가 열려요. 설정·문장·매크로·메모가 여기 있어요.\n캡처 폴더를 따로 정했다면 그 사진은 이 폴더 밖에 있어요.");
            Add("종료 후 재시작", "", "척척을 껐다가 다시 켜요", "뭔가 이상할 때",
                "설정 > 일반에 있어요. 저장한 내용은 그대로예요.\n매크로 녹화·실행 중이면 먼저 멈춰야 해요.");
            Add("끝내기|척척 도우미 끝내기", "", "척척을 완전히 꺼요", "단축키를 놓아줄 때",
                "창 닫기(X)는 숨기기만 해요.\n끄면 알림도 울리지 않아요.");
        }
    }

    // 검색 칸 + 표(묶음은 표 안의 굵은 줄) + '어떻게' 칸. 열은 칸칸과 같게 '기능 · 하는 일 · 단축키'. 색은 지금 스킨(Theme)을 그대로 써요.
    internal sealed class PlainTextDropForm : WorkToolForm
    {
        static PlainTextDropForm current;
        readonly TextBox preview;
        readonly Button load, drag;
        Rectangle dragStart;

        internal static void Open()
        {
            if (current == null || current.IsDisposed)
            {
                current = new PlainTextDropForm(delegate { return Clipboard.GetText(TextDataFormat.UnicodeText); });
                current.Show();
            }
            else current.Activate();
        }

        internal PlainTextDropForm(Func<string> readText) : base("서식 없이 붙여넣기", 370)
        {
            TopMost = true;
            var guide = new Label { Text = "색이나 글꼴 없이 옮길 때 써요. 글을 복사한 뒤 [복사한 글 읽기]를 누르고, [글자 끌기]에서 원하는 입력 칸까지 마우스로 끌어 놓으세요.", Height = 70 };
            AddField("쓰는 법", guide, 76);
            preview = new TextBox { Multiline = true, ReadOnly = true, ShortcutsEnabled = false,
                Height = 105, ScrollBars = ScrollBars.Vertical };
            AddField("글자 미리보기", preview, 112);
            load = AddAction("복사한 글 읽기", 125, delegate
            {
                preview.Clear();
                drag.Enabled = false;
                try { preview.Text = readText() ?? ""; }
                catch (ExternalException)
                {
                    result.Text = "복사한 글을 읽지 못했어요. 다시 눌러 주세요.";
                    return;
                }
                drag.Enabled = preview.TextLength > 0;
                result.Text = drag.Enabled ? "[글자 끌기]를 누른 채 원하는 칸으로 옮기세요." : "복사함에 글자가 없어요.";
            }, true);
            drag = AddAction("글자 끌기", 104, delegate { result.Text = "버튼을 누른 채 원하는 입력 칸으로 끌어 놓으세요."; }, false);
            drag.Enabled = false;
            drag.MouseDown += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                Size size = SystemInformation.DragSize;
                dragStart = new Rectangle(e.X - size.Width / 2, e.Y - size.Height / 2, size.Width, size.Height);
            };
            drag.MouseUp += delegate { dragStart = Rectangle.Empty; };
            drag.MouseMove += delegate(object sender, MouseEventArgs e)
            {
                if (e.Button != MouseButtons.Left || dragStart.IsEmpty || dragStart.Contains(e.Location)) return;
                dragStart = Rectangle.Empty;
                DragDropEffects effect = drag.DoDragDrop(DragData(), DragDropEffects.Copy);
                result.Text = effect == DragDropEffects.Copy ? "받는 앱에서 옮겨진 글을 확인하세요." : "옮기지 않았어요. 끌어놓기를 지원하는 칸에서 쓸 수 있어요.";
            };
            result.Text = "끌어놓기를 지원하는 입력 칸에서 쓸 수 있어요.";
        }

        DataObject DragData()
        {
            var data = new DataObject();
            data.SetData(DataFormats.UnicodeText, false, preview.Text);
            return data;
        }
    }

    internal sealed class HelpForm : Form
    {
        readonly TextBox search;
        readonly DataGridView grid;
        readonly Label title, tip, howHead, how, count;
        readonly ToolTip tips = new ToolTip();
        readonly Font groupFont;
        readonly Panel detail;
        readonly int detailBase;
        List<HelpEntry> shown = new List<HelpEntry>();

        internal HelpForm()
        {
            float z = Theme.Zoom;
            Text = "척척 도우미 · 기능 찾기 판";
            Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            StartPosition = FormStartPosition.CenterScreen; ShowInTaskbar = false; KeyPreview = true; MinimizeBox = false;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min((int)(920 * z), wa.Width - 40), Math.Min((int)(680 * z), wa.Height - 80));
            MinimumSize = new Size(620, 480);

            var head = new Panel { Dock = DockStyle.Top, Height = (int)(108 * z), BackColor = Theme.Header, Padding = new Padding(16, 10, 16, 10) };
            var name = new Label { Text = "기능 찾기 판", Dock = DockStyle.Top, Height = (int)(32 * z), ForeColor = Color.White, Font = Theme.Bold(14f * z), BackColor = Theme.Header };
            search = new TextBox { Dock = DockStyle.Bottom, Font = Theme.Font(11f * z), BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Panel, ForeColor = Theme.Ink, AccessibleName = "기능 찾기" };
            count = new Label { Dock = DockStyle.Right, Width = (int)(330 * z), ForeColor = Color.FromArgb(190, 198, 210), TextAlign = ContentAlignment.MiddleRight, BackColor = Theme.Header, Font = Theme.Font(9f * z) };
            name.Controls.Add(count);
            var hint = new Label { Text = "기능을 검색하면 언제 쓰는지, 어디서 여는지 보여요.",
                Dock = DockStyle.Fill, ForeColor = Color.White, BackColor = Theme.Header, Font = Theme.Font(9f * z) };
            head.Controls.Add(hint); head.Controls.Add(name); head.Controls.Add(search);

            groupFont = Theme.Bold(10f * z);
            grid = Ui.Grid();
            grid.ReadOnly = true; grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = false;
            grid.Columns.Add("n", "기능"); grid.Columns.Add("w", "하는 일"); grid.Columns.Add("k", "설정 단축키");
            grid.Columns[0].Width = (int)(330 * z); grid.Columns[2].Width = (int)(190 * z);
            grid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.SelectionChanged += delegate { ShowDetail(); };

            detailBase = (int)(210 * z);
            detail = new Panel { Dock = DockStyle.Bottom, Height = detailBase, BackColor = Theme.Panel, Padding = new Padding(18, 10, 18, 10) };
            how = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Ink, BackColor = Theme.Panel, UseMnemonic = false };
            howHead = new Label { Dock = DockStyle.Top, Height = (int)(22 * z), ForeColor = Theme.Ink, BackColor = Theme.Panel, Font = Theme.Bold(10f * z), UseMnemonic = false };
            tip = new Label { Dock = DockStyle.Top, Height = (int)(44 * z), ForeColor = Theme.Sub, BackColor = Theme.Panel, UseMnemonic = false };
            title = new Label { Dock = DockStyle.Top, Height = (int)(28 * z), ForeColor = Theme.AccentText, BackColor = Theme.Panel, Font = Theme.Bold(11.5f * z), UseMnemonic = false };
            detail.Controls.Add(how); detail.Controls.Add(howHead); detail.Controls.Add(tip); detail.Controls.Add(title);

            Controls.Add(grid); Controls.Add(detail); Controls.Add(head);

            search.TextChanged += delegate { Fill(); };
            tips.SetToolTip(search, "낱말이나 초성으로 찾아요\n예: 캡처, ㅁㅋㄹ · Esc로 지워요");
            Resize += delegate { FitDetail(); };
            Disposed += delegate { tips.Dispose(); groupFont.Dispose(); };
            Shown += delegate { search.Focus(); };
            Fill();
        }

        internal void Query(string text) { search.Text = text; }

        void Fill()
        {
            shown = HelpTable.All.Where(e => HelpTable.Matches(e, search.Text)).ToList();
            grid.Rows.Clear();
            string last = null;
            int first = -1;
            foreach (HelpEntry e in shown)
            {
                if (e.Group != last) { last = e.Group; AddGroupRow(last); }
                int i = grid.Rows.Add(e.Name, e.What, e.Keys);
                grid.Rows[i].Tag = e;
                if (first < 0) first = i;
            }
            if (first >= 0) grid.CurrentCell = grid.Rows[first].Cells[0];
            count.Text = shown.Count == 0 ? "맞는 기능이 없어요" : "기능 " + shown.Count + "개 · Esc " + (search.Text.Length > 0 ? "검색어 지우기" : "닫기");
            ShowDetail();
        }

        // 묶음 이름 줄: 굵은 글자 + 연한 띠. 고를 수 없는 줄(Tag 없음)
        void AddGroupRow(string group)
        {
            int i = grid.Rows.Add(group, "", "");
            DataGridViewCellStyle st = grid.Rows[i].DefaultCellStyle;
            st.Font = groupFont;
            st.BackColor = st.SelectionBackColor = Soft.Second;
            st.ForeColor = st.SelectionForeColor = Theme.Ink;
        }

        void ShowDetail()
        {
            HelpEntry e = grid.CurrentRow == null ? null : grid.CurrentRow.Tag as HelpEntry;
            if (e == null)
            {
                if (shown.Count == 0) title.Text = tip.Text = howHead.Text = how.Text = "";
                return;   // 묶음 줄을 누른 것: 아래 칸은 그대로
            }
            title.Text = e.Name + (e.Keys.Length > 0 ? "   ·   " + e.Keys : "");
            tip.Text = e.What + "\n" + e.When;
            howHead.Text = "어떻게";
            how.Text = e.HowText;
            FitDetail();
        }

        // 설명이 길거나 글자를 크게 했거나 창이 좁으면 아래 칸을 그만큼 키움(글이 잘리지 않게)
        void FitDetail()
        {
            if (detail == null || how.Text.Length == 0) return;
            int width = Math.Max(100, ClientSize.Width - detail.Padding.Horizontal);
            int text = TextRenderer.MeasureText(how.Text, how.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl).Height;
            int need = Math.Max(detailBase, title.Height + tip.Height + howHead.Height + detail.Padding.Vertical + text + 8);
            if (detail.Height != need) detail.Height = need;
        }

        // 위·아래 키: 묶음 줄은 건너뜀
        void StepRow(int step)
        {
            if (grid.CurrentRow == null) return;
            for (int i = grid.CurrentRow.Index + step; i >= 0 && i < grid.Rows.Count; i += step)
                if (grid.Rows[i].Tag != null)
                {
                    grid.CurrentCell = grid.Rows[i].Cells[0];
                    if (i > 0 && grid.Rows[i - 1].Tag == null && grid.FirstDisplayedScrollingRowIndex >= i) grid.FirstDisplayedScrollingRowIndex = i - 1;
                    return;
                }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.Enter) return true;
            if (keyData == Keys.Escape) { if (search.Text.Length > 0) search.Clear(); else Close(); return true; }
            if ((search.Focused || grid.ContainsFocus) && (keyData == Keys.Down || keyData == Keys.Up)) { StepRow(keyData == Keys.Down ? 1 : -1); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        static IntPtr activeGuide;

        protected override void OnActivated(EventArgs e)
        {
            System.Threading.Interlocked.Exchange(ref activeGuide, Handle);
            base.OnActivated(e);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            System.Threading.Interlocked.CompareExchange(ref activeGuide, IntPtr.Zero, Handle);
            base.OnDeactivate(e);
        }

        internal static bool ConsumesEnter(int key)
        {
            if (key != (int)Keys.Enter) return false;
            IntPtr active = System.Threading.Interlocked.CompareExchange(ref activeGuide, IntPtr.Zero, IntPtr.Zero);
            return active != IntPtr.Zero && active == Native.GetForegroundWindow();
        }

        static HelpForm open;
        // 홈 찾기 결과에서 눌렀을 때: 그 이름을 검색한 채로 열어요
        internal static void OpenFor(string query) { Open(null); if (open != null && !open.IsDisposed) open.Query(query); }
        // owner 가 있으면(설정 창 위) 그 위에 대화 창으로, 없으면 따로 하나만 띄움
        internal static void Open(Form modalOwner)
        {
            if (HelpKey.Busy) { Toast.Show("매크로가 도는 동안은 기능 설명을 열지 않아요."); return; }
            if (modalOwner != null) { using (var f = new HelpForm()) f.ShowDialog(modalOwner); return; }
            if (open == null || open.IsDisposed) { open = new HelpForm(); open.Show(); }
            open.Activate();
        }
    }

}
