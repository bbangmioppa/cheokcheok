// ⟳ 마지막 매크로 한 번 더 (2026-12-02). 방금 돌린 매크로를 목록을 열지 않고 단축키 한 번으로 다시 돌려요.
// 기억은 '그 매크로 객체의 고유 번호(Uid)'와 이름뿐, 메모리에만. 실행은 척척의 원래 매크로 실행(PlayMacro)을 그대로 불러요 — 새 실행 방식 없음.
// 2차(12/3 검토 반영): 같은 매크로(고유 번호)이고 이름도 그때와 같을 때만 실행. 이름으로 다른 매크로를 찾아 돌리지 않아요.
//  · 직접 돌린 매크로가 실제로 시작된 때만 기억(자동 실행 조건·누르는 동안 반복은 빼요).
//  · 12/3 마무리: 개별 단축키·마우스 버튼으로 시작한 '한 번/정해진 횟수'도 기억(누르는 동안 반복만 빼요).
//    그 매크로의 동작을 고치거나 지우거나 저장하면 그 매크로 기억만 비워요(ForgetIf).
//    12/3 마무리 2차: 실행 조건(반복 방식·횟수·빠르기·쉬는 시간·대상 앱)이 바뀐 저장도 비워요(ForgetIfChanged).
//  · 지우기·다시 녹화·가져오기 때는 기억을 비워요(Forget).
using System;

namespace CheokCheok
{
    internal static class LastMacro
    {
        static string name;     // 화면에 보이는 이름(이름이 없으면 '매크로 N')
        static long uid;        // 그 매크로 객체의 고유 번호(척척이 켜져 있는 동안만 쓰는 번호)
        static int slot = -1;   // 그때의 자리(먼저 보는 곳)

        internal static string Name { get { return name; } }
        internal static void Forget() { name = null; uid = 0; slot = -1; }
        // 그 매크로(고유 번호)를 기억하고 있을 때만 비움(다른 매크로를 고친 건 상관없음)
        internal static void ForgetIf(Macro m) { if (m != null && name != null && m.Uid == uid) Forget(); }
        // 어떻게 도는지를 정하는 값. 단축키·마우스 버튼(시작 방법)은 빼고, 이름은 Same 에서 따로 봐요
        internal static string Conditions(Macro m)
        {
            return m == null ? "" : (int)m.Mode + "\t" + m.Repeat + "\t" + m.Speed + "\t" + m.Gap + "\t" + m.AppName + "\t" + m.RepeatSeconds + "\t" + m.UntilMinute + "\t" + (m.ControlSeparate ? "1" : "0");
        }
        internal static void ForgetIfChanged(Macro m, string before) { if (Conditions(m) != before) ForgetIf(m); }
        // '한 번 더'로 기억할 실행인지: 누르고 있는 동안만 도는 실행(누르는 동안 반복)만 빼요
        internal static bool Remembers(Macro m, bool pressed, bool stepMode)
        {
            return m != null && !(pressed && !stepMode && m.Mode == MacroRepeatMode.WhileHeld);
        }

        internal static string Shown(Macro m, int i)
        {
            string n = m == null ? "" : (m.Name ?? "").Trim();
            return n.Length > 0 ? n : "매크로 " + Slots.Nums[i];
        }

        internal static void Remember(Macro m, int i, string shown)
        {
            if (m == null || string.IsNullOrEmpty(shown)) return;
            name = shown; uid = m.Uid; slot = i;
        }

        // 다시 돌릴 자리. 없으면 -1 과 쉬운 안내
        internal static int Find(Macro[] items, out string said)
        {
            said = null;
            if (name == null) { said = "아직 돌린 매크로가 없어요. 매크로를 한 번 돌린 뒤에 눌러요."; return -1; }
            if (items != null)
            {
                if (Same(items, slot)) return slot;
                for (int i = 0; i < items.Length; i++) if (Same(items, i)) return i;   // 같은 매크로(고유 번호)가 다른 자리로 옮긴 때만
            }
            said = "'" + name + "' 매크로를 찾지 못했어요. 지웠거나 이름을 바꿨거나 다시 녹화했으면 목록에서 골라 한 번 돌려 주세요.";
            return -1;
        }

        static bool Same(Macro[] items, int i)
        {
            if (i < 0 || i >= items.Length) return false;
            Macro m = items[i];
            return m != null && m.Uid == uid && m.Steps.Count > 0 && Shown(m, i) == name;
        }

        // 단축키를 눌렀을 때. busy(매크로가 돌거나 시작 준비·녹화·편집 중)면 조용히 무시. play 는 원래 실행 함수
        internal static bool Replay(Macro[] items, bool busy, Action<int> play, out string said)
        {
            said = null;
            if (busy || play == null) return false;
            int i = Find(items, out said);
            if (i < 0) return false;
            play(i);
            return true;
        }
    }
}
