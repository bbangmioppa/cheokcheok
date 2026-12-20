// 원형 퀵 휠 · 즐겨찾기 · 압정 고정 (후보판 20261219_quickwheel)
// 단축키(기본 Ctrl+Alt+Z)로 마우스 둘레에 원형 메뉴를 띄우고, 항목을 고르면 바로 실행해요.
// 오른쪽 아래 압정을 누르면 화면에 고정돼서 계속 띄워 두고 쓸 수 있어요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace CheokCheok
{
    internal enum QuickWheelKind { Shortcut, Macro }

    internal sealed class QuickWheelItem
    {
        internal readonly string Id;
        internal readonly QuickWheelKind Kind;
        internal readonly string Title;
        internal readonly string ShortTitle;
        internal readonly string Hint;
        internal readonly string HotkeyText;
        internal readonly string IconName;

        internal QuickWheelItem(string id, QuickWheelKind kind, string title, string shortTitle, string hint, string hotkeyText, string iconName)
        {
            Id = id ?? "";
            Kind = kind;
            Title = title ?? "";
            ShortTitle = shortTitle ?? "";
            Hint = hint ?? "";
            HotkeyText = hotkeyText ?? "";
            IconName = string.IsNullOrEmpty(iconName) ? "bolt" : iconName;
        }

        internal string KindBadge { get { return Kind == QuickWheelKind.Macro ? "매크로" : "단축키"; } }

        internal string ListDisplay
        {
            get
            {
                string key = string.IsNullOrEmpty(HotkeyText) ? "" : " · " + HotkeyText;
                return "[" + KindBadge + "] " + Title + key;
            }
        }
    }

    internal static class QuickWheel
    {
        internal const string KeyItems = "퀵휠.즐겨찾기";
        internal const int MinItems = 1;
        internal const int PageSize = 8;     // 휠 한 쪽에 놓이는 칸 수(마우스 휠을 굴리면 다음 쪽)
        internal const int MaxItems = 24;    // 3쪽까지
        internal const string KeyCenter = "퀵휠.가운데";
        internal const string DefaultCenter = "key:smart_clip";

        // 처음 켤 때 바로 써 볼 수 있도록 자주 쓰는 6개를 기본으로 올려 둬요.
        internal static readonly string[] DefaultIds = new string[]
        {
            "key:capture",
            "key:phrase_pick",
            "key:date",
            "key:paste_plain",
            "key:quick_memo",
            "key:macro_pick"
        };

        internal static readonly string DefaultSerialized = string.Join("|", DefaultIds);

        // 숨은 창 시험에서 실제 캡처·매크로 대신 실행 호출만 확인할 때 써요.
        internal static Action<string> TestRunner;

        internal static bool IsValidId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            if (id.StartsWith("key:", StringComparison.Ordinal))
            {
                string keyId = id.Substring(4);
                HotkeyDef def = Hotkeys.ById(keyId);
                return IsAllowedShortcut(def);
            }
            if (id.StartsWith("macro:", StringComparison.Ordinal))
            {
                int slot;
                return int.TryParse(id.Substring(6), out slot) && slot >= 0 && slot < 10;
            }
            return false;
        }

        internal static bool IsAllowedShortcut(HotkeyDef d)
        {
            if (d == null) return false;
            if (d.Digits) return false;
            if (d.Id == "quick_wheel" || d.Id == "macro_next") return false;
            return true;
        }

        internal static List<string> ParseIds(string raw)
        {
            var result = new List<string>();
            if (!string.IsNullOrEmpty(raw))
            {
                foreach (string part in raw.Split('|'))
                {
                    string id = part == null ? "" : part.Trim();
                    if (id.Length == 0 || result.Contains(id) || !IsValidId(id)) continue;
                    result.Add(id);
                    if (result.Count >= MaxItems) break;
                }
            }
            if (result.Count == 0) result.AddRange(DefaultIds);
            return result;
        }

        internal static List<string> LoadIds()
        {
            return ParseIds(Store.Get(KeyItems, ""));
        }

        internal static string Serialize(IEnumerable<string> ids)
        {
            var clean = new List<string>();
            if (ids != null)
            {
                foreach (string part in ids)
                {
                    string id = part == null ? "" : part.Trim();
                    if (id.Length == 0 || clean.Contains(id) || !IsValidId(id)) continue;
                    clean.Add(id);
                    if (clean.Count >= MaxItems) break;
                }
            }
            if (clean.Count == 0) clean.AddRange(DefaultIds);
            return string.Join("|", clean.ToArray());
        }

        internal static int PageCountOf(int count) { return Math.Max(1, (count + PageSize - 1) / PageSize); }

        // 처음 쓰거나 저장값이 잘못됐으면 클립보드를 열어요.
        internal static string LoadCenter()
        {
            string id = Store.Get(KeyCenter, DefaultCenter).Trim();
            return IsValidId(id) ? id : DefaultCenter;
        }

        internal static void MigrateCenter()
        {
            // 예전에는 빈 값이 압정이었어요. 새 기본값을 저장하면 다시 옮기지 않아요.
            if (Store.Get(KeyCenter, DefaultCenter).Trim().Length == 0)
                Store.Set(KeyCenter, DefaultCenter);
        }

        // id 를 index 자리에 놓아요. 이미 있으면 그 자리로 옮기고(나머지는 밀려요), 없으면 끼워 넣어요(꽉 차면 막아요). 끝보다 큰 자리는 맨 뒤.
        internal static List<string> PlaceAt(IList<string> current, string id, int index, out string message)
        {
            var list = new List<string>(current ?? new List<string>());
            if (!IsValidId(id)) { message = "추가할 수 없는 항목이에요."; return list; }
            bool had = list.Remove(id);
            if (!had && list.Count >= MaxItems) { message = "퀵 휠에는 최대 " + MaxItems + "개까지 올릴 수 있어요."; return new List<string>(current ?? new List<string>()); }
            list.Insert(Math.Max(0, Math.Min(index, list.Count)), id);
            message = had ? "자리를 옮겼어요." : "즐겨찾기에 놓았어요.";
            return list;
        }

        internal static void SaveIds(IEnumerable<string> ids)
        {
            Store.Set(KeyItems, Serialize(ids));
        }

        internal static List<string> AddId(IList<string> current, string id, out string message)
        {
            var list = new List<string>(current ?? new List<string>());
            if (!IsValidId(id)) { message = "추가할 수 없는 항목이에요."; return list; }
            if (list.Contains(id)) { message = "이미 즐겨찾기에 들어 있어요."; return list; }
            if (list.Count >= MaxItems) { message = "퀵 휠에는 최대 " + MaxItems + "개까지 올릴 수 있어요."; return list; }
            list.Add(id);
            message = "즐겨찾기에 추가했어요.";
            return list;
        }

        internal static List<string> MoveId(IList<string> current, int index, int delta, out int newIndex)
        {
            var list = new List<string>(current ?? new List<string>());
            newIndex = index;
            int target = index + delta;
            if (index < 0 || index >= list.Count || target < 0 || target >= list.Count) return list;
            string item = list[index];
            list[index] = list[target];
            list[target] = item;
            newIndex = target;
            return list;
        }

        internal static List<string> RemoveAt(IList<string> current, int index, out string message)
        {
            var list = new List<string>(current ?? new List<string>());
            if (index < 0 || index >= list.Count) { message = "먼저 뺄 항목을 골라 주세요."; return list; }
            if (list.Count <= MinItems) { message = "최소 1개는 남겨 두어야 해요."; return list; }
            list.RemoveAt(index);
            message = "즐겨찾기에서 뺐어요.";
            return list;
        }

        internal static string ShortLabelFor(string hotkeyId, string fullLabel)
        {
            switch (hotkeyId)
            {
                case "capture": return "화면 캡처";
                case "capture_clip": return "캡처 복사";
                case "capture_pin": return "캡처 고정";
                case "capture_ocr": return "글자 뽑기";
                case "capture_long": return "긴 캡처";
                case "capture_delay": return "3초 캡처";
                case "phrase_pick": return "문장 고르기";
                case "phrase_search": return "문장 찾기";
                case "phrase_save": return "문장 저장";
                case "run_pick": return "빠른 실행";
                case "highlight": return "형광펜";
                case "date": return "오늘 날짜";
                case "datetime": return "날짜·시각";
                case "money": return "금액 한글";
                case "open": return "척척 열기";
                case "help": return "단축키 보기";
                case "macro_pick": return "매크로 열기";
                case "macro_rec": return "매크로 녹화";
                case "macro_stop": return "매크로 멈춤";
                case "macro_again": return "마지막 매크로";
                case "win_top": return "창 항상 위";
                case "win_dim": return "창 반투명";
                case "win_monitor": return "다음 모니터";
                case "win_layout": return "창 배치";
                case "win_side": return "두 창 나란히";
                case "quick_memo": return "빠른 메모";
                case "text_tools": return "글 바꾸기";
                case "mouse_coords": return "마우스 좌표";
                case "unit_convert": return "단위 바꾸기";
                case "date_calc": return "날짜 계산";
                case "template_fill": return "공문 틀";
                case "hangul_fix": return "한/영 고침";
                case "symbol_pick": return "특수기호";
                case "paste_plain": return "서식 떼기";
                case "smart_clip": return "클립보드";
            }
            return TrimShort(fullLabel, 7);
        }

        internal static string TrimShort(string text, int maxChars)
        {
            string s = (text ?? "").Trim();
            if (s.Length <= maxChars) return s;
            return s.Substring(0, Math.Max(1, maxChars - 1)) + "…";
        }

        internal static string HintFor(string hotkeyId, string fullLabel)
        {
            switch (hotkeyId)
            {
                case "capture": return "화면을 끌어 찍고 저장과 복사를 한 번에 해요.";
                case "capture_clip": return "파일로 남기지 않고 바로 붙여넣게 복사만 해요.";
                case "capture_pin": return "찍은 화면을 다른 창 위에 띄워 두고 보면서 작업해요.";
                case "capture_ocr": return "그림이나 PDF 속 글자를 읽어 클립보드에 복사해요.";
                case "capture_long": return "긴 표·웹 페이지를 내리며 한 장으로 이어 찍어요.";
                case "capture_delay": return "메뉴를 열어 둘 수 있게 3초 뒤 화면을 찍어요.";
                case "phrase_pick": return "자주 쓰는 문장을 번호나 초성으로 골라 바로 넣어요.";
                case "phrase_search": return "저장해 둔 문장을 글자나 초성으로 빨리 찾아요.";
                case "phrase_save": return "블록으로 고른 글을 자주 쓰는 문장에 저장해요.";
                case "run_pick": return "자주 여는 파일·폴더·프로그램을 골라 바로 열어요.";
                case "highlight": return "화면에 반투명 형광펜 선을 그어 중요한 곳을 짚어요.";
                case "date": return "커서가 있는 자리에 오늘 날짜를 바로 넣어요.";
                case "datetime": return "커서가 있는 자리에 오늘 날짜와 시각을 바로 넣어요.";
                case "money": return "고른 숫자를 '금○○원(금○○원)' 한글 금액으로 바꿔요.";
                case "open": return "척척 도우미 홈 창을 화면에 열어요.";
                case "help": return "모든 단축키를 한눈에 보는 안내 창을 열어요.";
                case "macro_pick": return "저장한 매크로를 골라 숫자로 바로 실행해요.";
                case "macro_rec": return "반복할 클릭과 키 입력을 녹화하거나 끝내요.";
                case "macro_stop": return "지금 돌고 있는 매크로나 자동 누르기를 바로 멈춰요.";
                case "macro_again": return "방금 실행했던 매크로를 같은 설정으로 한 번 더 돌려요.";
                case "win_top": return "지금 쓰는 창을 다른 창보다 항상 위에 고정해요.";
                case "win_dim": return "지금 쓰는 창을 반투명하게 만들어 뒤 창을 함께 봐요.";
                case "win_monitor": return "지금 쓰는 창을 다른 모니터로 한 번에 옮겨요.";
                case "win_layout": return "저장해 둔 창 위치로 빠르게 되돌려요.";
                case "win_side": return "지금 창과 바로 앞 창을 화면 왼쪽·오른쪽에 나란히 놔요.";
                case "quick_memo": return "오늘 날짜 메모장을 열어 통화 내용 등을 바로 적어요.";
                case "text_tools": return "고른 글의 공백·줄바꿈·번호를 한 번에 정리해요.";
                case "mouse_coords": return "지금 마우스 자리의 좌표를 보고 복사해요.";
                case "unit_convert": return "전력·전선·금액 단위를 바꿔 복사하거나 넣어요.";
                case "date_calc": return "며칠 뒤 날짜나 근무일 수를 계산해요.";
                case "template_fill": return "공문·내역서 틀의 빈칸을 채워 글을 만들어요.";
                case "hangul_fix": return "한/영 키를 잘못 눌러 친 글을 원래 글자로 고쳐요.";
                case "symbol_pick": return "자판에 없는 특수기호를 눌러 바로 넣어요.";
                case "paste_plain": return "복사한 글의 글꼴·색을 떼고 글자만 붙여넣어요.";
                case "smart_clip": return "복사해 둔 글을 골라 붙이는 클립보드 판을 열어요.";
            }
            try
            {
                HelpEntry e = HelpTable.Find(fullLabel);
                if (e != null && !string.IsNullOrEmpty(e.What)) return e.What;
            }
            catch { }
            return "누르면 이 기능을 바로 실행해요.";
        }
    }

    public partial class MainForm
    {
        QuickWheelForm quickWheel;

        internal QuickWheelForm ActiveQuickWheel
        {
            get { return quickWheel != null && !quickWheel.IsDisposed ? quickWheel : null; }
        }

        internal QuickWheelItem ResolveQuickWheelItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id.StartsWith("key:", StringComparison.Ordinal))
            {
                string keyId = id.Substring(4);
                HotkeyDef d = Hotkeys.ById(keyId);
                if (!QuickWheel.IsAllowedShortcut(d) || MakeAction(keyId) == null) return null;
                string keyText = Hotkeys.Show(d);
                if (keyText == "사용 안 함") keyText = "";
                return new QuickWheelItem(
                    id,
                    QuickWheelKind.Shortcut,
                    d.Label,
                    QuickWheel.ShortLabelFor(d.Id, d.Label),
                    QuickWheel.HintFor(d.Id, d.Label),
                    keyText,
                    d.Id == "smart_clip" ? "dup" : IconTile.NameFor(d.Label));
            }
            if (id.StartsWith("macro:", StringComparison.Ordinal))
            {
                int slot;
                if (!int.TryParse(id.Substring(6), out slot) || slot < 0 || slot >= Macros.Items.Length) return null;
                Macro m = Macros.Items[slot];
                string slotLabel = "M" + Slots.Nums[slot];
                string name = (m != null && !string.IsNullOrWhiteSpace(m.Name)) ? m.Name.Trim() : ("매크로 " + Slots.Nums[slot]);
                int steps = m == null ? 0 : m.Steps.Count;
                string hint = steps > 0
                    ? ("저장한 매크로(" + slotLabel + " · 동작 " + steps + "개)를 바로 실행해요.")
                    : ("매크로 " + slotLabel + " 자리에 아직 녹화한 동작이 없어요.");
                string keyText = (m != null && !string.IsNullOrWhiteSpace(m.Hotkey)) ? m.Hotkey.Trim() : slotLabel;
                return new QuickWheelItem(
                    id,
                    QuickWheelKind.Macro,
                    name,
                    QuickWheel.TrimShort(name, 7),
                    hint,
                    keyText,
                    "macro");
            }
            return null;
        }

        internal List<QuickWheelItem> QuickWheelFavorites()
        {
            var items = new List<QuickWheelItem>();
            foreach (string id in QuickWheel.LoadIds())
            {
                QuickWheelItem item = ResolveQuickWheelItem(id);
                if (item != null) items.Add(item);
            }
            if (items.Count == 0)
            {
                foreach (string id in QuickWheel.DefaultIds)
                {
                    QuickWheelItem item = ResolveQuickWheelItem(id);
                    if (item != null) items.Add(item);
                }
            }
            return items;
        }

        // 가운데 버튼에 올린 기능(없으면 null = 압정)
        internal QuickWheelItem QuickWheelCenterItem()
        {
            return ResolveQuickWheelItem(QuickWheel.LoadCenter()) ?? ResolveQuickWheelItem(QuickWheel.DefaultCenter);
        }

        internal List<QuickWheelItem> QuickWheelCatalog()
        {
            var list = new List<QuickWheelItem>();
            foreach (HotkeyDef d in Hotkeys.All)
            {
                if (!QuickWheel.IsAllowedShortcut(d) || MakeAction(d.Id) == null) continue;
                QuickWheelItem item = ResolveQuickWheelItem("key:" + d.Id);
                if (item != null) list.Add(item);
            }
            for (int i = 0; i < Macros.Items.Length; i++)
            {
                Macro m = Macros.Items[i];
                bool hasContent = m != null && (m.Steps.Count > 0 || !string.IsNullOrWhiteSpace(m.Name));
                if (!hasContent) continue;
                QuickWheelItem item = ResolveQuickWheelItem("macro:" + i);
                if (item != null) list.Add(item);
            }
            return list;
        }

        // 휠을 굴리면 보여 줄 '즐겨찾기 밖' 기능: 녹화해 둔 매크로 먼저, 그다음 켜 둔 단축키 기능 (최대 2쪽)
        internal List<QuickWheelItem> QuickWheelExtras(IList<QuickWheelItem> favorites, QuickWheelItem center)
        {
            var used = new List<string>();
            foreach (QuickWheelItem item in favorites) used.Add(item.Id);
            if (center != null) used.Add(center.Id);
            var macros = new List<QuickWheelItem>();
            var keys = new List<QuickWheelItem>();
            foreach (QuickWheelItem item in QuickWheelCatalog())
            {
                if (used.Contains(item.Id)) continue;
                if (item.Kind == QuickWheelKind.Macro)
                {
                    if (FeatureSwitch.On("macro") && Macros.Items[int.Parse(item.Id.Substring(6))].Steps.Count > 0) macros.Add(item);
                }
                else
                {
                    HotkeyDef d = Hotkeys.ById(item.Id.Substring(4));
                    if (d != null && d.Enabled) keys.Add(item);
                }
            }
            macros.AddRange(keys);
            if (macros.Count > QuickWheel.PageSize * 2) macros.RemoveRange(QuickWheel.PageSize * 2, macros.Count - QuickWheel.PageSize * 2);
            return macros;
        }

        // 열린(또는 막 만든) 퀵 휠에 즐겨찾기 · 가운데 · 다른 기능을 한 번에 채워요
        void FillQuickWheel()
        {
            List<QuickWheelItem> favorites = QuickWheelFavorites();
            QuickWheelItem center = QuickWheelCenterItem();
            quickWheel.SetItems(favorites);
            quickWheel.SetCenter(center);
            quickWheel.SetExtras(QuickWheelExtras(favorites, center));
        }

        internal void ExecuteQuickWheelItem(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (QuickWheel.TestRunner != null)
            {
                QuickWheel.TestRunner(id);
                return;
            }
            if (id.StartsWith("key:", StringComparison.Ordinal))
            {
                string keyId = id.Substring(4);
                HotkeyDef d = Hotkeys.ById(keyId);
                if (d == null) return;
                if (!d.Enabled)
                {
                    Toast.Show("설정에서 꺼 둔 기능이에요. 설정 › 일반 › 사용할 기능 고르기에서 켜 주세요.");
                    return;
                }
                Action act = MakeAction(keyId);
                if (act == null) return;
                act();
                if (Counted(keyId)) FeatureCount.Add(keyId);
                return;
            }
            if (id.StartsWith("macro:", StringComparison.Ordinal))
            {
                int slot;
                if (!int.TryParse(id.Substring(6), out slot) || slot < 0 || slot >= Macros.Items.Length) return;
                if (!FeatureSwitch.On("macro"))
                {
                    Toast.Show("설정에서 매크로 기능을 켜 주세요.");
                    return;
                }
                if (Macros.Items[slot].Steps.Count == 0)
                {
                    Toast.Show("이 매크로 자리에 저장된 동작이 없어요.");
                    return;
                }
                PlayMacro(slot);
            }
        }

        internal void ToggleQuickWheel()
        {
            OpenQuickWheelAt(Cursor.Position, false);
        }

        internal void OpenQuickWheelAt(Point screenPt, bool forceOpen)
        {
            if (quitting) return;
            if (quickWheel != null && !quickWheel.IsDisposed && quickWheel.Visible)
            {
                if (!forceOpen && !quickWheel.Pinned)
                {
                    quickWheel.Dismiss();
                    return;
                }
                FillQuickWheel();
                quickWheel.PlaceAround(screenPt);
                return;
            }
            if (quickWheel != null && !quickWheel.IsDisposed)
            {
                try { quickWheel.Dispose(); } catch { }
            }
            List<QuickWheelItem> items = QuickWheelFavorites();
            if (items.Count == 0)
            {
                Toast.Show("퀵 휠에 올린 즐겨찾기가 없어요. 설정 › 일반 › 원형 퀵 휠에서 추가해 주세요.");
                return;
            }
            quickWheel = new QuickWheelForm(items, ExecuteQuickWheelItem);
            FillQuickWheel();
            quickWheel.FormClosed += delegate
            {
                if (quickWheel != null && quickWheel.IsDisposed) quickWheel = null;
            };
            quickWheel.PlaceAround(screenPt);
            quickWheel.Show();
        }

        internal void RefreshQuickWheelIfOpen()
        {
            if (quickWheel != null && !quickWheel.IsDisposed)
            {
                FillQuickWheel();
                quickWheel.RefreshTheme();
            }
        }

        internal void CloseQuickWheel()
        {
            if (quickWheel != null && !quickWheel.IsDisposed)
            {
                try { quickWheel.Dismiss(); } catch { }
            }
            quickWheel = null;
        }
    }
}
