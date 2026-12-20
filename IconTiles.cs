// 채움 아이콘(12/16 item608 · 반반 색): 진한 색 타일 + 흰 그림. 색은 아이콘과 묶음·칸 구분에만 써요.
// 그림은 common-ui\PhoneUi.cs 의 Icons(16칸 격자에 직접 그린 선)를 그대로 써요. 여기는 색 고르기와 타일 굽기만.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class IconTile
    {
        // 색 뜻: 청록=기본 · 파랑=화면·보기 · 산호=글 쓰기 · 민트=날짜·계산 · 노랑=반복·시간 · 빨강=멈춤 · 회색=설정·보조·꺼짐
        internal static readonly Color Teal = Color.FromArgb(35, 144, 154), Blue = Color.FromArgb(74, 111, 192), Coral = Color.FromArgb(189, 109, 74),
            Mint = Color.FromArgb(39, 155, 120), Amber = Color.FromArgb(184, 132, 0), Red = Color.FromArgb(185, 67, 61), Gray = Color.FromArgb(118, 126, 138);
        internal static readonly Color AppBlue = Color.FromArgb(91, 141, 239);   // 앱 아이콘(시안 '파랑 번개')

        sealed class Rule
        {
            internal readonly string[] Words; internal readonly string Name; internal readonly Color Color;
            internal Rule(string words, string name, Color color) { Words = words.Split('|'); Name = name; Color = color; }
        }
        // 기능 이름·메뉴 글 → 그림. 앞에 있는 줄이 먼저예요.
        static readonly Rule[] rules = {
            new Rule("끝내기|닫기", "close", Gray), new Rule("멈춤", "stop", Red), new Rule("다시 켜|다시 열", "restart", Amber), new Rule("재시작", "restart", Gray),
            new Rule("꺼짐 방지|켜 두기", "moon", Blue), new Rule("컴퓨터 끄기", "power", Amber), new Rule("아침", "sun", Amber),
            new Rule("사진 합치기", "camera", Blue), new Rule("블루라이트", "moon", Blue), new Rule("커서 크게", "cursor", Blue), new Rule("새로 생긴", "star", Coral), new Rule("합계", "sum", Mint), new Rule("몇 분 뒤", "clock", Amber), new Rule("캡처|움직임 녹화|뒤 찍기", "camera", Blue),
            new Rule("한/영", "swap", Coral), new Rule("특수기호", "symbol", Coral), new Rule("메모", "memo", Coral), new Rule("글 정리|서식 없이", "tidy", Coral),
            new Rule("문장", "text", Coral), new Rule("날짜", "calendar", Mint), new Rule("금액", "money", Coral), new Rule("빠른 실행", "bolt", Amber), new Rule("퀵 휠", "bolt", Teal),
            new Rule("형광펜", "marker", Blue), new Rule("창 ", "window", Blue), new Rule("자동 누르기", "cursor", Amber), new Rule("현장 기록", "table", Mint),
            new Rule("매크로|녹화|계획", "macro", Amber), new Rule("알리미|알림|예약", "bell", Amber), new Rule("단축키", "keyboard", Gray),
            new Rule("글쓰기", "text", Coral), new Rule("창·화면", "window", Blue), new Rule("실행·자동", "bolt", Amber), new Rule("업무 도구", "table", Mint),
            new Rule("전체 기능|핵심만", "table", Teal), new Rule("바뀐 내용", "info", Gray), new Rule("설정", "gear", Gray), new Rule("도움말|설명|안내|기능 찾기", "question", Gray), new Rule("척척", "bolt", Blue)
        };
        static Rule Find(string label)
        {
            foreach (Rule r in rules)
                foreach (string w in r.Words)
                    if ((label ?? "").IndexOf(w, StringComparison.Ordinal) >= 0) return r;
            return null;
        }
        internal static string NameFor(string label) { Rule r = Find(label); return r == null ? "info" : r.Name; }
        internal static Color ColorFor(string label) { Rule r = Find(label); return r == null ? Gray : r.Color; }

        static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();

        internal static Bitmap For(string label, int size, bool off = false) { return Get(NameFor(label), off ? Gray : ColorFor(label), size); }

        // 함께 쓰는 저장본이라 받은 쪽에서 버리지 않아요
        internal static Bitmap Get(string name, Color color, int size)
        {
            Color fill = color, ink = Color.White;
            if (SystemInformation.HighContrast) { fill = SystemColors.Highlight; ink = SystemColors.HighlightText; }
            string key = name + "|" + fill.ToArgb() + "|" + ink.ToArgb() + "|" + size;
            Bitmap b;
            if (cache.TryGetValue(key, out b)) return b;
            b = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(b))
            {
                PhoneUi.Look.FillRound(g, fill, new RectangleF(0, 0, size, size), size * 0.28f);
                float glyph = size * (size <= 20 ? 0.80f : 0.68f), at = (size - glyph) / 2f;
                PhoneUi.Icons.Draw(g, name, ink, at, at, glyph);
            }
            cache.Add(key, b);
            return b;
        }
    }
}
