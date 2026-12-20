// 2026-12-20 단축키 모음 · 단축키 바꾸기 화면 개편 (시안 ①② 반영)
// 기존 단축키 등록·겹침 검사·저장 파일 형식·기본값은 그대로 두고, 화면 배치와 안내 문구만 보기 쉽게 바꿉니다.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Printing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    // ───────────────────────── 공통 색·그리기·움직임 도우미 ─────────────────────────
    internal static class ShortcutUiUtil
    {
        // 움직임 끄기 설정(설정 > 화면 꾸미기 > 움직임)이 꺼져 있으면 강조·애니메이션을 끕니다.
        internal static bool AnimationsEnabled()
        {
            return Motion.AllOn && Motion.WindowsAllows;
        }

        // 흰 글자가 4.6:1 이상 잘 보이도록 진하게 맞춘 채움 색
        internal static Color SolidFill(Color baseColor)
        {
            Color c = baseColor;
            for (int i = 0; i < 30 && Theme.Ratio(c, Color.White) < 4.6; i++)
                c = PhoneUi.Look.Mix(c, Color.Black, 0.05);
            return c;
        }

        // 카드·배지용 연한 바탕 색 (밝게/어둡게 모드 자동 맞춤)
        internal static Color SoftTint(Color baseColor, Color surface, double lightMix = 0.10, double darkMix = 0.22)
        {
            return PhoneUi.Look.Mix(surface, baseColor, Theme.Dark ? darkMix : lightMix);
        }

        internal static Color SidebarBack()
        {
            return Theme.Dark ? PhoneUi.Look.Mix(Theme.Back, Theme.Panel, 0.35) : Color.FromArgb(247, 248, 250);
        }

        internal static Color StatusGreenText(params Color[] backs)
        {
            return Theme.Readable(Color.FromArgb(22, 138, 76), 4.6, backs.Length > 0 ? backs : new[] { Theme.Panel, Theme.Back });
        }

        internal static Color StatusRedText(params Color[] backs)
        {
            return Theme.Readable(Color.FromArgb(204, 48, 44), 4.6, backs.Length > 0 ? backs : new[] { Theme.Panel, Theme.Back });
        }

        internal static Color StatusAmberText(params Color[] backs)
        {
            return Theme.Readable(Color.FromArgb(182, 108, 12), 4.6, backs.Length > 0 ? backs : new[] { Theme.Panel, Theme.Back });
        }

        internal static Color StatusGreenFill() { return SolidFill(Color.FromArgb(22, 152, 86)); }
        internal static Color StatusRedFill() { return SolidFill(Color.FromArgb(214, 62, 54)); }
        internal static Color StatusAmberFill() { return SolidFill(Color.FromArgb(204, 122, 16)); }

        internal static Color KeycapBack()
        {
            return Theme.Dark ? Color.FromArgb(46, 52, 62) : Color.White;
        }

        internal static Color KeycapBorder()
        {
            return Theme.Dark ? Color.FromArgb(88, 98, 114) : Color.FromArgb(206, 213, 224);
        }

        internal static Color KeycapShadow()
        {
            return Theme.Dark ? Color.FromArgb(24, 28, 34) : Color.FromArgb(218, 224, 234);
        }

        internal static GraphicsPath RoundPath(RectangleF r, float rad)
        {
            float d = Math.Max(1f, Math.Min(rad * 2f, Math.Min(r.Width, r.Height)));
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // 단축키 문자열("Ctrl+Alt+S", "Ctrl+Alt" + digits)을 개별 키캡 글자 목록으로 나눔
        internal static List<string> SplitKeys(string combo, bool digits)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(combo)) return list;
            foreach (string raw in combo.Replace(" + ", "+").Split('+'))
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                if (t == "숫자") t = "1~0";
                list.Add(t);
            }
            if (digits && list.Count > 0 && list[list.Count - 1] != "1~0" && list[list.Count - 1] != "…")
                list.Add("1~0");
            return list;
        }

        // 3D 느낌의 둥근 키캡 하나 그리기
        internal static int MeasureKeycapWidth(Graphics g, string token, Font font, int padX, int minW)
        {
            Size sz = TextRenderer.MeasureText(g, token, font, new Size(int.MaxValue, int.MaxValue), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            return Math.Max(minW, sz.Width + padX * 2);
        }

        internal static int MeasureComboWidth(Graphics g, List<string> keyParts, Font font, int padX, int minW, int plusW)
        {
            if (keyParts == null || keyParts.Count == 0) return 0;
            int total = 0;
            for (int i = 0; i < keyParts.Count; i++)
            {
                if (i > 0) total += plusW;
                total += MeasureKeycapWidth(g, keyParts[i], font, padX, minW);
            }
            return total;
        }

        internal static void DrawKeycap(Graphics g, Rectangle rect, string token, Font font, Color back, Color border, Color shadow, Color ink, float radius)
        {
            var sh = new RectangleF(rect.X + 0.5f, rect.Y + 2f, rect.Width - 1f, rect.Height - 1f);
            PhoneUi.Look.FillRound(g, shadow, sh, radius);
            var rc = new RectangleF(rect.X + 0.5f, rect.Y + 0.5f, rect.Width - 1f, rect.Height - 2f);
            PhoneUi.Look.FillRound(g, back, rc, radius);
            PhoneUi.Look.DrawRound(g, border, 1f, rc, radius);
            var textRc = new Rectangle(rect.X, rect.Y, rect.Width, rect.Height - 1);
            TextRenderer.DrawText(g, token, font, textRc, ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }

        internal static void DrawCombo(Graphics g, List<string> keyParts, int x, int y, int capH, Font font, Font plusFont,
            int padX, int minW, int plusW, Color back, Color border, Color shadow, Color ink, Color plusInk, float radius)
        {
            int cur = x;
            for (int i = 0; i < keyParts.Count; i++)
            {
                if (i > 0)
                {
                    TextRenderer.DrawText(g, "+", plusFont, new Rectangle(cur, y, plusW, capH - 1), plusInk,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    cur += plusW;
                }
                int w = MeasureKeycapWidth(g, keyParts[i], font, padX, minW);
                DrawKeycap(g, new Rectangle(cur, y, w, capH), keyParts[i], font, back, border, shadow, ink, radius);
                cur += w;
            }
        }

        // 묶음별 둥근 정사각형 벡터 아이콘 (깨지는 이모지 없이 모든 Windows에서 선명하게)
        internal static void DrawGroupBadge(Graphics g, Rectangle rc, string groupId, Color accent)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color fill = SolidFill(accent);
            var rf = new RectangleF(rc.X, rc.Y, rc.Width, rc.Height);
            PhoneUi.Look.FillRound(g, fill, rf, Math.Max(5f, rc.Width * 0.25f));
            float cx = rc.X + rc.Width / 2f;
            float cy = rc.Y + rc.Height / 2f;
            float s = rc.Width * 0.28f;
            using (var pen = new Pen(Color.White, Math.Max(1.6f, rc.Width * 0.08f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var br = new SolidBrush(Color.White))
            {
                switch (groupId)
                {
                    case "all":
                        using (var f = Theme.Bold(Math.Max(8f, rc.Width * 0.42f)))
                            TextRenderer.DrawText(g, "전", f, rc, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                        break;
                    case "title":
                        using (var f = Theme.Bold(Math.Max(8f, rc.Width * 0.42f)))
                            TextRenderer.DrawText(g, "키", f, rc, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                        break;
                    case "capture":
                        // 캡처 네 모서리 틀
                        float x0 = cx - s, x1 = cx + s, y0 = cy - s, y1 = cy + s, leg = s * 0.65f;
                        g.DrawLines(pen, new[] { new PointF(x0, y0 + leg), new PointF(x0, y0), new PointF(x0 + leg, y0) });
                        g.DrawLines(pen, new[] { new PointF(x1 - leg, y0), new PointF(x1, y0), new PointF(x1, y0 + leg) });
                        g.DrawLines(pen, new[] { new PointF(x0, y1 - leg), new PointF(x0, y1), new PointF(x0 + leg, y1) });
                        g.DrawLines(pen, new[] { new PointF(x1 - leg, y1), new PointF(x1, y1), new PointF(x1, y1 - leg) });
                        g.FillEllipse(br, cx - 1.8f, cy - 1.8f, 3.6f, 3.6f);
                        break;
                    case "macro":
                        // 반복 화살표 고리
                        var arcRc = new RectangleF(cx - s, cy - s, s * 2, s * 2);
                        g.DrawArc(pen, arcRc, -50, 260);
                        g.DrawLine(pen, cx + s * 0.4f, cy - s * 0.9f, cx + s * 0.95f, cy - s * 0.65f);
                        g.DrawLine(pen, cx + s * 0.95f, cy - s * 0.65f, cx + s * 0.65f, cy - s * 0.1f);
                        break;
                    case "text":
                        // 문서 + 글자 줄
                        var doc = new RectangleF(cx - s * 0.85f, cy - s, s * 1.7f, s * 2f);
                        g.DrawRectangle(pen, doc.X, doc.Y, doc.Width, doc.Height);
                        g.DrawLine(pen, doc.X + s * 0.35f, cy - s * 0.3f, doc.Right - s * 0.35f, cy - s * 0.3f);
                        g.DrawLine(pen, doc.X + s * 0.35f, cy + s * 0.25f, doc.Right - s * 0.55f, cy + s * 0.25f);
                        break;
                    case "paste":
                        using (var f = Theme.Bold(Math.Max(8f, rc.Width * 0.42f)))
                            TextRenderer.DrawText(g, "가", f, rc, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                        break;
                    case "window":
                        // 창 모양(제목줄 + 본문)
                        var win = new RectangleF(cx - s, cy - s * 0.85f, s * 2f, s * 1.7f);
                        g.DrawRectangle(pen, win.X, win.Y, win.Width, win.Height);
                        g.DrawLine(pen, win.X, win.Y + s * 0.55f, win.Right, win.Y + s * 0.55f);
                        break;
                    default:
                        g.FillEllipse(br, cx - s * 0.5f, cy - s * 0.5f, s, s);
                        break;
                }
            }
        }
    }

    // ───────────────────────── 단축키 5개 묶음 · 쉬운 설명 ─────────────────────────
    internal static class ShortcutCatalog
    {
        internal sealed class GroupDef
        {
            internal readonly string Id, Name;
            internal readonly Color Color;
            internal GroupDef(string id, string name, Color color) { Id = id; Name = name; Color = color; }
        }

        // 시안 ①의 5개 묶음 (순서·이름·색 시안 일치)
        internal static readonly GroupDef[] Groups =
        {
            new GroupDef("capture", "화면 캡처", Color.FromArgb(52, 128, 240)),
            new GroupDef("macro",   "매크로 · 자동", Color.FromArgb(234, 108, 36)),
            new GroupDef("text",    "글씨뽑기 · 글 바꾸기", Color.FromArgb(28, 154, 92)),
            new GroupDef("paste",   "붙여넣기 · 문장", Color.FromArgb(212, 146, 18)),
            new GroupDef("window",  "창 정리", Color.FromArgb(124, 88, 224)),
        };

        internal static GroupDef GroupById(string groupId)
        {
            foreach (var g in Groups) if (g.Id == groupId) return g;
            return Groups[Groups.Length - 1];
        }

        internal static string GroupIdOf(string hotkeyId)
        {
            switch (hotkeyId)
            {
                case "capture":
                case "capture_clip":
                case "capture_pin":
                case "capture_long":
                case "capture_delay":
                case "highlight":
                case "mouse_coords":
                    return "capture";

                case "macro_pick":
                case "macro_rec":
                case "macro_stop":
                case "macro_next":
                case "macro_again":
                case "macro_run":
                    return "macro";

                case "capture_ocr":
                case "money":
                case "unit_convert":
                case "text_tools":
                case "hangul_fix":
                case "date_calc":
                case "symbol_pick":
                    return "text";

                case "phrase_pick":
                case "phrase_A":
                case "phrase_B":
                case "phrase_search":
                case "phrase_save":
                case "paste_plain":
                case "smart_clip":
                case "date":
                case "datetime":
                case "template_fill":
                case "quick_memo":
                case "run_pick":
                case "run_A":
                    return "paste";

                default:
                    return "window";
            }
        }

        internal static GroupDef GroupOf(HotkeyDef d)
        {
            return GroupById(d == null ? "window" : GroupIdOf(d.Id));
        }

        // 카드 안에 보일 깔끔한 기능 이름 (시안 문구 + 기존 의미 유지)
        internal static string TitleOf(HotkeyDef d)
        {
            if (d == null) return "";
            switch (d.Id)
            {
                case "capture": return "화면 캡처 (저장+복사)";
                case "capture_clip": return "캡처해서 클립보드에만";
                case "capture_pin": return "캡처해서 화면에 고정";
                case "capture_long": return "긴 화면 캡처";
                case "capture_delay": return "3초 뒤 찍기";
                case "highlight": return "형광펜 선 긋기";
                case "mouse_coords": return "마우스 좌표 보기·복사";
                case "macro_pick": return "매크로 판 열기";
                case "macro_rec": return "매크로 녹화 시작 / 끝";
                case "macro_stop": return "매크로 멈춤";
                case "macro_next": return "매크로 다음 단계";
                case "macro_again": return "마지막 매크로 한 번 더";
                case "macro_run": return "매크로 바로 실행";
                case "capture_ocr": return "글자 뽑기 (OCR)";
                case "money": return "금액을 한글로";
                case "unit_convert": return "숫자 단위 바꾸기";
                case "text_tools": return "선택한 글 바꾸기";
                case "hangul_fix": return "한/영 잘못 친 글 바로잡기";
                case "date_calc": return "날짜 계산기 열기";
                case "symbol_pick": return "특수기호 판 열기·닫기";
                case "phrase_pick": return "문장 고르는 판";
                case "phrase_A": return "A줄 문장 바로 넣기";
                case "phrase_B": return "B줄 문장 바로 넣기";
                case "phrase_search": return "저장한 문장 찾기";
                case "phrase_save": return "선택한 글을 문장으로 저장";
                case "paste_plain": return "서식 떼고 붙여넣기";
                case "smart_clip": return "스마트 클립보드 열기";
                case "date": return "오늘 날짜 넣기";
                case "datetime": return "날짜+시각 넣기";
                case "template_fill": return "공문·내역서 틀 넣기";
                case "quick_memo": return "빠른 메모";
                case "run_pick": return "빠른 실행 판 열기";
                case "run_A": return "A줄 바로 실행";
                case "win_top": return "현재 창 항상 위";
                case "win_dim": return "현재 창 반투명";
                case "win_monitor": return "현재 창 다음 모니터로";
                case "win_layout": return "창 배치 되돌리기";
                case "win_side": return "두 창 나란히 놓기";
                case "open": return "척척 도우미 창 열기";
                case "help": return "단축키 한눈에 보기";
                default: return d.Label;
            }
        }

        // 카드 제목 아래 1줄 쉬운 한국어 설명
        internal static string DescOf(HotkeyDef d)
        {
            if (d == null) return "";
            switch (d.Id)
            {
                case "capture": return "고른 부분을 파일로 저장하고 바로 붙여넣을 수 있게 복사";
                case "capture_clip": return "파일은 안 남기고 붙여넣기용으로만 복사";
                case "capture_pin": return "찍은 그림을 화면 위에 띄워 두고 보며 작업";
                case "capture_long": return "스크롤하며 아래까지 이어 찍기";
                case "capture_delay": return "3초 기다린 뒤 메뉴·팝업까지 그대로 찍기";
                case "highlight": return "화면 위에 잠깐 선을 그어 강조";
                case "mouse_coords": return "커서 위치(X, Y)를 보고 바로 복사";
                case "macro_pick": return "저장한 매크로를 숫자로 골라 실행";
                case "macro_rec": return "내 마우스·키보드 동작을 그대로 기록";
                case "macro_stop": return "돌고 있는 매크로를 바로 멈춤 (Esc도 돼요)";
                case "macro_next": return "한 동작씩 넘겨 가며 시험";
                case "macro_again": return "방금 돌린 매크로를 목록 없이 다시";
                case "macro_run": return "숫자 1~0으로 저장한 매크로를 바로 실행";
                case "capture_ocr": return "그림 속 글자를 복사할 수 있는 글로 뽑기";
                case "money": return "고른 숫자 1500000 → 일금 일백오십만원";
                case "unit_convert": return "mm↔m, ㎡↔평 같은 단위를 바꿔 놓기";
                case "text_tools": return "띄어쓰기 정리·대소문자 등 한 번에";
                case "hangul_fix": return "영어로 잘못 친 한글(dkssud→안녕)을 바로 고치기";
                case "date_calc": return "며칠 뒤·영업일·D-day를 바로 계산";
                case "symbol_pick": return "※·○·℃ 같은 특수기호를 골라 바로 입력";
                case "phrase_pick": return "자주 쓰는 문장을 골라 놓기";
                case "phrase_A": return "숫자 1~0으로 A줄 문장을 바로";
                case "phrase_B": return "숫자 1~0으로 B줄 문장을 바로";
                case "phrase_search": return "저장해 둔 문장에서 글자로 찾아 바로 넣기";
                case "phrase_save": return "드래그해 고른 글을 자주 쓰는 문장으로 바로 저장";
                case "paste_plain": return "글꼴·배경색 서식을 떼고 글자만 깔끔하게 붙여넣기";
                case "smart_clip": return "복사해 둔 글을 골라 붙이는 클립보드 판 열기";
                case "date": return "2026-12-19 처럼 바로 입력";
                case "datetime": return "오늘 날짜와 지금 시각을 함께 입력";
                case "template_fill": return "정해 둔 틀을 커서 자리에 넣기";
                case "quick_memo": return "떠오른 메모를 작은 창에 바로 적어 두기";
                case "run_pick": return "자주 여는 파일·폴더·웹을 숫자로 바로 실행";
                case "run_A": return "숫자 1~0으로 A줄 빠른 실행을 바로";
                case "win_top": return "이 창이 다른 창에 안 가려지게";
                case "win_dim": return "뒤 화면을 비춰 보며 옮겨 적기";
                case "win_monitor": return "지금 창을 옆 모니터로 한 번에 보내기";
                case "win_layout": return "저장해 둔 창 위치·크기로 한 번에 되돌리기";
                case "win_side": return "두 창을 화면 왼쪽·오른쪽에 나란히 배치";
                case "open": return "척척 도우미 홈 창을 앞으로 꺼내기";
                case "help": return "단축키 모음 창을 언제든 바로 열기";
                default:
                    HelpEntry e = HelpTable.All.FirstOrDefault(x => x.KeyId == d.Id);
                    return e != null ? e.What : d.Label;
            }
        }

        // 마우스 올림 설명 (언제 · 어떻게 · 색 뜻)
        internal static string TooltipOf(HotkeyDef d, string clashText)
        {
            HelpEntry e = HelpTable.All.FirstOrDefault(x => x.KeyId == d.Id);
            var sb = new StringBuilder();
            sb.AppendLine(TitleOf(d));
            sb.AppendLine("언제: " + (e != null && !string.IsNullOrEmpty(e.When) ? e.When : DescOf(d)));
            sb.AppendLine("어떻게: " + (d.Digits ? "정한 키를 누른 채 숫자 1~0을 눌러요." : "정한 키를 누르면 바로 실행돼요.") + " 키캡이나 [바꾸기]를 누르면 바로 바꿀 수 있어요.");
            sb.Append("색 뜻: 빨강=다른 기능과 겹침 · 흐림=꺼진 기능 · 테두리 강조=방금 바꾼 줄");
            if (!string.IsNullOrEmpty(clashText))
                sb.Append("\n⚠ 지금 '" + clashText + "'와(과) 겹치고 있어요.");
            return sb.ToString();
        }
    }

    // ───────────────────────── 저장 후 되돌리기 기록 ─────────────────────────
    internal sealed class ShortcutChangeRecord
    {
        internal sealed class TurnedOffItem
        {
            internal string Id;
            internal string OldRaw;
        }
        internal string Id;
        internal string Title;
        internal string OldRaw;
        internal string NewRaw;
        internal string OldShown;
        internal string NewShown;
        internal List<TurnedOffItem> TurnedOff = new List<TurnedOffItem>();
    }

    // ───────────────────────── 둥근 알약·토글·사이드바 버튼 ─────────────────────────
    internal sealed class ShortcutPillButton : Button
    {
        internal enum StyleKind { Primary, Secondary, Green, Ghost, Chip, DangerLink }
        internal StyleKind Kind;
        internal Color DotColor;
        internal bool HasDot;
        internal bool Active;
        bool hover, down;

        internal ShortcutPillButton(string text, StyleKind kind)
        {
            Text = text;
            AccessibleName = text;
            Kind = kind;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = (kind == StyleKind.Primary || kind == StyleKind.Green || kind == StyleKind.Chip) ? Theme.Bold(9.5f) : Theme.Font(9.5f);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Soft.Keep(this);
            SyncPalette();
        }

        internal void SyncPalette()
        {
            if (Kind == StyleKind.Primary)
            {
                BackColor = Enabled ? Theme.Accent : (Theme.Dark ? Color.FromArgb(62, 68, 78) : Color.FromArgb(228, 232, 238));
                ForeColor = Enabled ? Color.White : Theme.Readable(Theme.Sub, 4.5, BackColor);
            }
            else if (Kind == StyleKind.Green)
            {
                BackColor = Enabled ? ShortcutUiUtil.StatusGreenFill() : (Theme.Dark ? Color.FromArgb(52, 62, 58) : Color.FromArgb(215, 226, 220));
                ForeColor = Enabled ? Color.White : Theme.Readable(Theme.Sub, 4.5, BackColor);
            }
            else if (Kind == StyleKind.Chip)
            {
                if (Active)
                {
                    BackColor = Theme.Dark ? Theme.Accent : Color.FromArgb(28, 34, 44);
                    ForeColor = Color.White;
                }
                else
                {
                    BackColor = Theme.Panel;
                    ForeColor = Theme.Ink;
                }
            }
            else if (Kind == StyleKind.Ghost)
            {
                BackColor = Theme.Panel;
                ForeColor = Theme.AccentText;
            }
            else if (Kind == StyleKind.DangerLink)
            {
                BackColor = Theme.Panel;
                ForeColor = Theme.Ink;
            }
            else
            {
                BackColor = Active ? Theme.Accent : Theme.Panel;
                ForeColor = Active ? Color.White : Theme.Ink;
            }
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); SyncPalette(); }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(PhoneUi.Look.ParentBack(this));
            bool high = SystemInformation.HighContrast;
            Color fill = high ? SystemColors.Control : BackColor;
            Color ink = high ? (Enabled ? SystemColors.ControlText : SystemColors.GrayText) : ForeColor;

            if (!high && Enabled && (hover || down))
            {
                bool filled = Kind == StyleKind.Primary || Kind == StyleKind.Green || Active;
                fill = PhoneUi.Look.Mix(fill, filled ? Color.Black : Theme.Ink, down ? 0.16 : 0.08);
            }
            float radius = (Kind == StyleKind.Chip || Kind == StyleKind.Secondary) ? (Height - 2) / 2f : 8f;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            if (Kind != StyleKind.Ghost && Kind != StyleKind.DangerLink)
            {
                PhoneUi.Look.FillRound(g, fill, rect, radius);
                bool needBorder = (Kind == StyleKind.Secondary && !Active) || (Kind == StyleKind.Chip && !Active);
                if (needBorder) PhoneUi.Look.DrawRound(g, Theme.Line, 1f, rect, radius);
            }
            else if (hover || down)
            {
                PhoneUi.Look.FillRound(g, Theme.AccentSoft, rect, 6f);
            }

            if (Focused && ShowFocusCues)
                PhoneUi.Look.DrawRound(g, (Kind == StyleKind.Primary || Kind == StyleKind.Green || Active) ? Color.White : Theme.AccentText, 2f, rect, radius);

            if (HasDot && !Active)
            {
                int dotSize = 8;
                Size txt = TextRenderer.MeasureText(g, Text, Font, new Size(Width, Height), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                int total = dotSize + 6 + txt.Width;
                int x0 = Math.Max(10, (Width - total) / 2);
                using (var br = new SolidBrush(DotColor))
                    g.FillEllipse(br, x0, (Height - dotSize) / 2, dotSize, dotSize);
                TextRenderer.DrawText(g, Text, Font, new Rectangle(x0 + dotSize + 6, 0, Width - (x0 + dotSize + 8), Height), ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
            else
            {
                TextRenderer.DrawText(g, Text, Font, ClientRectangle, ink,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }

    // "켜진 기능만 보기" 둥근 알약 토글
    internal sealed class ShortcutTogglePill : Button
    {
        bool isOn = true;
        bool hover;
        internal bool Checked
        {
            get { return isOn; }
            set { if (isOn == value) return; isOn = value; Invalidate(); if (Toggled != null) Toggled(this, EventArgs.Empty); }
        }
        internal event EventHandler Toggled;

        internal ShortcutTogglePill(string text, bool initial)
        {
            Text = text;
            AccessibleName = text;
            isOn = initial;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            Font = Theme.Font(9.5f);
            BackColor = Theme.Panel;
            ForeColor = Theme.Ink;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Soft.Keep(this);
        }

        protected override void OnClick(EventArgs e)
        {
            Checked = !Checked;
            base.OnClick(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(PhoneUi.Look.ParentBack(this));
            Color fill = hover ? PhoneUi.Look.Mix(Theme.Panel, Theme.Ink, 0.04) : Theme.Panel;
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float rad = (Height - 2) / 2f;
            PhoneUi.Look.FillRound(g, fill, rect, rad);
            PhoneUi.Look.DrawRound(g, Theme.Line, 1f, rect, rad);

            // 왼쪽 스위치 트랙 + 둥근 손잡이
            int tw = 32, th = 18;
            int tx = 9, ty = (Height - th) / 2;
            Color track = isOn ? Theme.Accent : (Theme.Dark ? Color.FromArgb(74, 82, 96) : Color.FromArgb(198, 205, 216));
            PhoneUi.Look.FillRound(g, track, new RectangleF(tx, ty, tw, th), th / 2f);
            int knob = th - 4;
            int kx = isOn ? tx + tw - knob - 2 : tx + 2;
            using (var br = new SolidBrush(Color.White))
                g.FillEllipse(br, kx, ty + 2, knob, knob);

            TextRenderer.DrawText(g, Text, Font, new Rectangle(tx + tw + 7, 0, Width - (tx + tw + 11), Height), Theme.Ink,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // 왼쪽 사이드바 묶음/상태 항목
    internal sealed class SidebarFilterItem : Control
    {
        internal readonly string Key;
        internal readonly string GroupIconId;
        internal readonly Color IconColor;
        internal readonly bool IsStatusItem;
        internal bool Selected;
        internal int Count;
        internal bool IsConflictBadge;
        bool hover;

        internal SidebarFilterItem(string key, string text, string groupIconId, Color iconColor, bool isStatusItem)
        {
            Key = key;
            Text = text;
            AccessibleName = text;
            GroupIconId = groupIconId;
            IconColor = iconColor;
            IsStatusItem = isStatusItem;
            Height = 32;
            Cursor = Cursors.Hand;
            Font = Theme.Font(9f);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Soft.Keep(this);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color parentBack = PhoneUi.Look.ParentBack(this);
            g.Clear(parentBack);

            Color fill = parentBack;
            if (Selected) fill = ShortcutUiUtil.SoftTint(Theme.Accent, Theme.Panel, 0.14, 0.28);
            else if (hover) fill = PhoneUi.Look.Mix(parentBack, Theme.Ink, 0.05);

            var rect = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
            if (Selected || hover) PhoneUi.Look.FillRound(g, fill, rect, 8f);

            int textX = 8;
            if (!IsStatusItem)
            {
                int bsz = 18;
                ShortcutUiUtil.DrawGroupBadge(g, new Rectangle(8, (Height - bsz) / 2, bsz, bsz), GroupIconId, IconColor);
                textX = 32;
            }

            // 오른쪽 개수 배지
            string cntText = Count.ToString();
            Font cntFont = Theme.Bold(8f);
            Size cntSz = TextRenderer.MeasureText(g, cntText, cntFont, new Size(60, 22), TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
            int bw = Math.Max(20, cntSz.Width + 10);
            int bh = 18;
            var badgeRc = new Rectangle(Width - bw - 6, (Height - bh) / 2, bw, bh);
            Color badgeFill;
            Color badgeInk;
            if (IsConflictBadge)
            {
                if (Count > 0)
                {
                    badgeFill = ShortcutUiUtil.SoftTint(Color.FromArgb(214, 62, 54), Theme.Panel, 0.16, 0.30);
                    badgeInk = ShortcutUiUtil.StatusRedText(badgeFill);
                }
                else
                {
                    badgeFill = ShortcutUiUtil.SoftTint(Color.FromArgb(22, 152, 86), Theme.Panel, 0.15, 0.28);
                    badgeInk = ShortcutUiUtil.StatusGreenText(badgeFill);
                }
            }
            else if (Selected)
            {
                badgeFill = Theme.Panel;
                badgeInk = Theme.Readable(Theme.AccentText, 4.6, badgeFill);
            }
            else
            {
                badgeFill = Theme.Dark ? Color.FromArgb(48, 54, 64) : Color.FromArgb(236, 239, 244);
                badgeInk = Theme.Readable(Theme.Sub, 4.6, badgeFill);
            }
            PhoneUi.Look.FillRound(g, badgeFill, new RectangleF(badgeRc.X, badgeRc.Y, badgeRc.Width, badgeRc.Height), bh / 2f);
            TextRenderer.DrawText(g, cntText, cntFont, badgeRc, badgeInk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);

            Font labelFont = Selected ? Theme.Bold(9f) : Theme.Font(9f);
            Color labelInk = Selected ? Theme.Readable(Theme.AccentText, 4.6, fill) : Theme.Readable(Theme.Ink, 4.6, fill);
            TextRenderer.DrawText(g, Text, labelFont, new Rectangle(textX, 0, Math.Max(20, badgeRc.Left - textX - 4), Height), labelInk,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }
    }

    // ───────────────────────── 단축키 카드 한 줄 (키캡 + 바꾸기 / + 키 정하기) ─────────────────────────
    internal sealed class ShortcutRowControl : Control
    {
        internal readonly HotkeyDef Def;
        internal readonly KeyStatus Status;
        internal readonly List<string> Clashes;
        internal readonly bool IsDisabled;
        internal readonly bool IsEmpty;
        internal bool IsSelected;
        internal bool IsLast;
        internal float HighlightAlpha; // 0..1 (저장 후 3초 강조, 움직임 꺼짐이면 0)
        bool hover;
        bool hoverAction;
        Rectangle actionRect;
        Rectangle keyRect;
        internal Action<HotkeyDef> OnChangeClick;
        internal Action<HotkeyDef> OnSelectRow;

        internal ShortcutRowControl(HotkeyDef def, KeyStatus status, List<string> clashes)
        {
            Def = def;
            Status = status;
            Clashes = clashes ?? new List<string>();
            IsDisabled = !def.Enabled;
            IsEmpty = string.IsNullOrWhiteSpace(def.Current);
            Height = Clashes.Count > 0 ? 64 : 54;
            Cursor = Cursors.Hand;
            Text = ShortcutCatalog.TitleOf(def);
            AccessibleName = ShortcutCatalog.TitleOf(def) + " " + (IsEmpty ? "키 안 정함" : Hotkeys.Show(def));
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Soft.Keep(this);
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = hoverAction = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            bool ha = actionRect.Contains(e.Location) || keyRect.Contains(e.Location);
            if (ha != hoverAction) { hoverAction = ha; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) { base.OnMouseClick(e); return; }
            if (OnSelectRow != null) OnSelectRow(Def);
            if (actionRect.Contains(e.Location) || keyRect.Contains(e.Location) || IsEmpty)
            {
                if (OnChangeClick != null) OnChangeClick(Def);
            }
            base.OnMouseClick(e);
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            if (OnChangeClick != null) OnChangeClick(Def);
            base.OnDoubleClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Color panel = Theme.Panel;
            bool clash = Clashes.Count > 0;
            bool activeLook = hover || IsSelected;
            Color bg = panel;
            if (HighlightAlpha > 0.01f)
                bg = PhoneUi.Look.Mix(panel, Theme.Accent, (Theme.Dark ? 0.30 : 0.16) * HighlightAlpha);
            else if (clash)
                bg = ShortcutUiUtil.SoftTint(Color.FromArgb(214, 62, 54), panel, 0.08, 0.18);
            else if (activeLook)
                bg = ShortcutUiUtil.SoftTint(Theme.Accent, panel, 0.09, 0.20);

            g.Clear(panel);
            if (bg != panel)
            {
                var r = new RectangleF(4f, 2f, Width - 8f, Height - 4f);
                PhoneUi.Look.FillRound(g, bg, r, 8f);
                if (HighlightAlpha > 0.05f)
                    PhoneUi.Look.DrawRound(g, Theme.Accent, 2f, r, 8f);
            }

            if (!IsLast && HighlightAlpha <= 0.01f && !activeLook)
            {
                using (var pen = new Pen(PhoneUi.Look.Mix(Theme.Line, panel, 0.45)))
                    g.DrawLine(pen, 12, Height - 1, Width - 12, Height - 1);
            }

            int rightEdge = Width - 12;
            int capH = 26;
            int midY = (Height - capH) / 2;

            using (var titleFont = Theme.Bold(9.5f))
            using (var descFont = Theme.Font(8.5f))
            using (var keyFont = Theme.Bold(8.5f))
            using (var plusFont = Theme.Font(8.5f))
            using (var btnFont = Theme.Bold(8.5f))
            {
                actionRect = Rectangle.Empty;
                keyRect = Rectangle.Empty;

                if (IsEmpty)
                {
                    int bw = 88;
                    actionRect = new Rectangle(rightEdge - bw, midY, bw, capH);
                    Color btnBg = hoverAction ? Theme.AccentSoft : panel;
                    Color btnBorder = hoverAction ? Theme.Accent : Theme.Line;
                    Color btnInk = hoverAction ? Theme.Readable(Theme.AccentText, 4.6, btnBg) : Theme.Readable(Theme.Sub, 4.6, btnBg);
                    PhoneUi.Look.FillRound(g, btnBg, new RectangleF(actionRect.X, actionRect.Y, actionRect.Width, actionRect.Height), 6f);
                    PhoneUi.Look.DrawRound(g, btnBorder, 1f, new RectangleF(actionRect.X, actionRect.Y, actionRect.Width, actionRect.Height), 6f);
                    TextRenderer.DrawText(g, "+ 키 정하기", btnFont, actionRect, btnInk,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    rightEdge = actionRect.Left - 8;
                }
                else
                {
                    // 선택·호버·겹침 줄에서는 [바꾸기] 버튼 표시 (시안 ①과 동일)
                    if (activeLook || clash)
                    {
                        int bw = 54;
                        actionRect = new Rectangle(rightEdge - bw, midY, bw, capH);
                        Color btnBg = clash ? ShortcutUiUtil.StatusRedFill() : Theme.Accent;
                        PhoneUi.Look.FillRound(g, btnBg, new RectangleF(actionRect.X, actionRect.Y, actionRect.Width, actionRect.Height), 6f);
                        TextRenderer.DrawText(g, "바꾸기", btnFont, actionRect, Color.White,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                        rightEdge = actionRect.Left - 8;
                    }

                    List<string> keyParts = ShortcutUiUtil.SplitKeys(Def.Current, Def.Digits);
                    int cw = ShortcutUiUtil.MeasureComboWidth(g, keyParts, keyFont, 8, 26, 13);
                    int kx = Math.Max(140, rightEdge - cw);
                    keyRect = new Rectangle(kx, midY, cw, capH);
                    Color kBack = ShortcutUiUtil.KeycapBack();
                    Color kBorder = clash ? ShortcutUiUtil.StatusRedText(kBack) : (hoverAction ? Theme.Accent : ShortcutUiUtil.KeycapBorder());
                    Color kInk = clash ? ShortcutUiUtil.StatusRedText(kBack) : Theme.Readable(Theme.Ink, 4.6, kBack);
                    Color pInk = Theme.Readable(Theme.Sub, 4.6, bg);
                    ShortcutUiUtil.DrawCombo(g, keyParts, kx, midY, capH, keyFont, plusFont, 8, 26, 13,
                        kBack, kBorder, ShortcutUiUtil.KeycapShadow(), kInk, pInk, 5f);
                    rightEdge = kx - 10;
                }

                // 왼쪽: 기능 이름 + (꺼짐 배지) + 1줄 쉬운 설명 (+ 겹침 알림)
                int textW = Math.Max(80, rightEdge - 14);
                string title = ShortcutCatalog.TitleOf(Def);
                Color titleInk = IsDisabled ? Theme.Readable(Theme.Sub, 4.6, bg) : Theme.Readable(Theme.Ink, 4.6, bg);
                Color descInk = Theme.Readable(Theme.Sub, 4.6, bg);

                int yTitle = clash ? 7 : 9;
                int drawTitleW = textW;
                if (IsDisabled)
                {
                    int badgeW = 42;
                    Size ts = TextRenderer.MeasureText(g, title, titleFont, new Size(Math.Max(40, textW - badgeW - 6), 20), TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    int bx = Math.Min(14 + ts.Width + 6, 14 + textW - badgeW);
                    var offRc = new Rectangle(bx, yTitle + 1, badgeW, 18);
                    Color offBg = Theme.Dark ? Color.FromArgb(52, 58, 68) : Color.FromArgb(234, 237, 242);
                    PhoneUi.Look.FillRound(g, offBg, new RectangleF(offRc.X, offRc.Y, offRc.Width, offRc.Height), 9f);
                    TextRenderer.DrawText(g, "꺼짐", Theme.Bold(7.5f), offRc, Theme.Readable(Theme.Sub, 4.6, offBg),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                    drawTitleW = Math.Max(40, bx - 16);
                }

                TextRenderer.DrawText(g, title, titleFont, new Rectangle(14, yTitle, drawTitleW, 20), titleInk,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                TextRenderer.DrawText(g, ShortcutCatalog.DescOf(Def), descFont, new Rectangle(14, yTitle + 20, textW, 18), descInk,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);

                if (clash)
                {
                    string clashLine = "⚠ '" + string.Join("', '", Clashes.ToArray()) + "'와(과) 겹쳐요";
                    TextRenderer.DrawText(g, clashLine, Theme.Bold(8f), new Rectangle(14, yTitle + 38, textW, 18), ShortcutUiUtil.StatusRedText(bg),
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }

    // ───────────────────────── 묶음 카드 (왼쪽 4px 색 띠 + 머리줄 + 행 목록) ─────────────────────────
    internal sealed class ShortcutGroupCard : Panel
    {
        internal readonly ShortcutCatalog.GroupDef Group;
        internal readonly int ItemCount;
        const int HeaderH = 44;

        internal ShortcutGroupCard(ShortcutCatalog.GroupDef group, List<ShortcutRowControl> rows)
        {
            Group = group;
            ItemCount = rows.Count;
            BackColor = Theme.Panel;
            Padding = new Padding(6, HeaderH, 4, 8);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Soft.Keep(this);

            int y = HeaderH;
            for (int i = 0; i < rows.Count; i++)
            {
                var r = rows[i];
                r.IsLast = (i == rows.Count - 1);
                r.Location = new Point(6, y);
                r.Width = Math.Max(300, Width - 10);
                r.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
                Controls.Add(r);
                y += r.Height;
            }
            Height = y + 8;
        }

        protected override void OnLayout(LayoutEventArgs levent)
        {
            base.OnLayout(levent);
            int w = Math.Max(220, Width - 10);
            foreach (Control c in Controls)
            {
                if (c.Width != w) c.Width = w;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(PhoneUi.Look.ParentBack(this));

            var cardRc = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            PhoneUi.Look.FillRound(g, Theme.Panel, cardRc, 12f);

            // 왼쪽 4px 색 띠 (카드 둥근 모서리 안에 깔끔하게 클리핑)
            using (var path = ShortcutUiUtil.RoundPath(new RectangleF(1f, 1f, Width - 2f, Height - 2f), 11f))
            {
                var prev = g.Clip;
                g.SetClip(path, CombineMode.Intersect);
                using (var br = new SolidBrush(Group.Color))
                    g.FillRectangle(br, 0, 0, 5, Height);
                g.Clip = prev;
            }
            PhoneUi.Look.DrawRound(g, Theme.Line, 1f, cardRc, 12f);

            // 카드 머리줄: 아이콘 + 묶음 이름 + "N개"
            ShortcutUiUtil.DrawGroupBadge(g, new Rectangle(16, 11, 22, 22), Group.Id, Group.Color);
            using (var hf = Theme.Bold(10.5f))
            using (var cf = Theme.Font(9f))
            {
                TextRenderer.DrawText(g, Group.Name, hf, new Rectangle(46, 0, Width - 100, HeaderH), Theme.Ink,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                TextRenderer.DrawText(g, ItemCount + "개", cf, new Rectangle(Width - 64, 0, 48, HeaderH), Theme.Sub,
                    TextFormatFlags.Right | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
        }
    }

    // ───────────────────────── ① 단축키 모음 본판 (설정 안 & 단독 창 공용) ─────────────────────────
    internal sealed class ShortcutBoardPanel : Panel
    {
        readonly Func<HotkeyDef, KeyStatus> statusOf;
        readonly Action<HotkeyDef> onRequestChange;
        readonly Action onRequestResetAll;
        readonly Action<ShortcutChangeRecord> onRequestUndo;
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 12000, InitialDelay = 250 };

        readonly Panel sidebar, topBar, footerBar, undoBar, cardsScroll, cardsCanvas;
        readonly TextBox searchBox;
        readonly Label searchPlaceholder;
        readonly Button searchClearBtn;
        readonly ShortcutPillButton keyFindBtn;
        readonly ShortcutTogglePill onlyEnabledToggle;
        readonly FlowLayoutPanel chipFlow;
        readonly Label footerSummary, undoLabel;
        readonly ShortcutPillButton undoBtn, printBtn, resetBtn;
        readonly Label onboardingTitle, onboardingBody;
        readonly Panel onboardingBox;

        readonly Dictionary<string, SidebarFilterItem> sideItems = new Dictionary<string, SidebarFilterItem>();
        readonly Dictionary<string, ShortcutPillButton> chipItems = new Dictionary<string, ShortcutPillButton>();
        readonly List<ShortcutRowControl> visibleRows = new List<ShortcutRowControl>();

        string activeFilter = "all"; // "all", "capture", "macro", "text", "paste", "window", "disabled", "empty", "conflict"
        string selectedId;
        bool keyFindMode;
        ShortcutChangeRecord lastChange;

        // 3초 강조 타이머 (움직임 꺼짐이면 돌지 않음)
        readonly Timer highlightTimer = new Timer { Interval = 40 };
        string highlightedId;
        long highlightStartMs;
        const int HighlightDurationMs = 3000;

        // 시험·접근용 프로퍼티
        internal TextBox SearchBox { get { return searchBox; } }
        internal bool OnlyEnabled { get { return onlyEnabledToggle.Checked; } set { onlyEnabledToggle.Checked = value; } }
        internal string ActiveFilter { get { return activeFilter; } }
        internal int VisibleCount { get { return visibleRows.Count; } }
        internal bool HasUndo { get { return lastChange != null && undoBar.Visible; } }
        internal string HighlightedId { get { return highlightedId; } }
        internal bool HighlightAnimating { get { return highlightTimer.Enabled; } }
        internal bool KeyFindMode { get { return keyFindMode; } }
        internal int TotalCount { get; private set; }
        internal int DisabledCount { get; private set; }
        internal int UnassignedCount { get; private set; }
        internal int ConflictCount { get; private set; }
        internal readonly Dictionary<string, int> GroupCounts = new Dictionary<string, int>();

        internal ShortcutBoardPanel(
            Func<HotkeyDef, KeyStatus> statusOf,
            Action<HotkeyDef> onRequestChange,
            Action onRequestResetAll,
            Action<ShortcutChangeRecord> onRequestUndo)
        {
            this.statusOf = statusOf;
            this.onRequestChange = onRequestChange;
            this.onRequestResetAll = onRequestResetAll;
            this.onRequestUndo = onRequestUndo;

            Dock = DockStyle.Fill;
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            SetStyle(ControlStyles.OptimizedDoubleBuffer, true);
            Soft.Keep(this);

            // ── 1. 왼쪽 사이드바 ("묶음" + 상태 필터 + 처음이면? 박스) ──
            sidebar = new Panel { Dock = DockStyle.Left, Width = 216, BackColor = ShortcutUiUtil.SidebarBack(), Padding = new Padding(8, 10, 8, 10) };
            Soft.Keep(sidebar);
            sidebar.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (var pen = new Pen(Theme.Line))
                    pe.Graphics.DrawLine(pen, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            };

            var sideHead = new Label { Text = "묶음", Dock = DockStyle.Top, Height = 22, Font = Theme.Bold(8.5f), ForeColor = Theme.Sub, BackColor = sidebar.BackColor, Padding = new Padding(6, 0, 0, 0) };
            Soft.Keep(sideHead);

            var sideList = new Panel { Dock = DockStyle.Fill, BackColor = sidebar.BackColor, AutoScroll = true };
            Soft.Keep(sideList);
            Soft.DarkBar(sideList);

            int sy = 2;
            Action<string, string, string, Color, bool, bool> addSide = delegate(string key, string label, string iconId, Color col, bool isStatus, bool isConflict)
            {
                var item = new SidebarFilterItem(key, label, iconId, col, isStatus)
                {
                    IsConflictBadge = isConflict,
                    Location = new Point(0, sy),
                    Width = 198,
                    Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
                };
                item.Click += delegate { SelectFilter(key); };
                tips.SetToolTip(item, SideTip(key, label));
                sideList.Controls.Add(item);
                sideItems[key] = item;
                sy += 33;
            };

            addSide("all", "전체", "all", Theme.Accent, false, false);
            foreach (var g in ShortcutCatalog.Groups)
                addSide(g.Id, g.Name, g.Id, g.Color, false, false);

            var sideDiv = new Panel { Location = new Point(4, sy + 4), Size = new Size(190, 1), BackColor = Theme.Line, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            Soft.Keep(sideDiv);
            sideList.Controls.Add(sideDiv);
            sy += 11;

            addSide("disabled", "꺼진 기능", "", Theme.Sub, true, false);
            addSide("empty", "키 안 정한 것", "", Theme.Sub, true, false);
            addSide("conflict", "겹치는 키", "", Color.FromArgb(22, 152, 86), true, true);

            // 처음이면? 안내 박스 (시안 ① 왼쪽 아래)
            Color obBack = ShortcutUiUtil.SoftTint(Theme.Accent, Theme.Panel, 0.11, 0.22);
            onboardingBox = new Panel { Dock = DockStyle.Bottom, Height = 76, BackColor = obBack, Padding = new Padding(10, 7, 10, 7) };
            Soft.Keep(onboardingBox);
            onboardingBox.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                pe.Graphics.Clear(sidebar.BackColor);
                var rc = new RectangleF(0.5f, 0.5f, onboardingBox.Width - 1.5f, onboardingBox.Height - 1.5f);
                PhoneUi.Look.FillRound(pe.Graphics, obBack, rc, 10f);
                PhoneUi.Look.DrawRound(pe.Graphics, PhoneUi.Look.Mix(Theme.Accent, Theme.Line, 0.55), 1f, rc, 10f);
            };
            onboardingTitle = new Label
            {
                Text = "처음이면?",
                Dock = DockStyle.Top,
                Height = 20,
                Font = Theme.Bold(9.5f),
                ForeColor = Theme.Readable(Theme.AccentText, 4.6, obBack),
                BackColor = obBack
            };
            Soft.Keep(onboardingTitle);
            onboardingBody = new Label
            {
                Text = "키캡을 누르면 바로 바꿔요.\nCtrl+Alt+/ 로 언제든 열어요",
                Dock = DockStyle.Fill,
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Readable(Theme.Ink, 4.6, obBack),
                BackColor = obBack
            };
            Soft.Keep(onboardingBody);
            onboardingBox.Controls.Add(onboardingBody);
            onboardingBox.Controls.Add(onboardingTitle);

            sidebar.Controls.Add(sideList);
            sidebar.Controls.Add(sideHead);
            sidebar.Controls.Add(onboardingBox);

            // ── 2. 오른쪽 주 영역 (위 검색·칩 + 되돌리기 띠 + 카드 목록 + 아래 요약 줄) ──
            var rightArea = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back };
            Soft.Keep(rightArea);

            // 위쪽 검색·토글·칩 영역
            topBar = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = Theme.Back, Padding = new Padding(14, 10, 14, 4) };
            Soft.Keep(topBar);

            var searchRow = new Panel { Dock = DockStyle.Top, Height = 40, BackColor = Theme.Back };
            Soft.Keep(searchRow);

            // 둥근 검색 상자
            var searchWrap = new Panel { Location = new Point(0, 2), Size = new Size(420, 36), BackColor = Theme.Panel };
            Soft.Keep(searchWrap);
            searchWrap.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                pe.Graphics.Clear(Theme.Back);
                var rc = new RectangleF(0.5f, 0.5f, searchWrap.Width - 1.5f, searchWrap.Height - 1.5f);
                PhoneUi.Look.FillRound(pe.Graphics, Theme.Panel, rc, 18f);
                PhoneUi.Look.DrawRound(pe.Graphics, searchBox != null && searchBox.Focused ? Theme.Accent : Theme.Line, searchBox != null && searchBox.Focused ? 1.5f : 1f, rc, 18f);
                // 돋보기 아이콘
                using (var pen = new Pen(Theme.Sub, 1.6f))
                {
                    pe.Graphics.DrawEllipse(pen, 14, 10, 11, 11);
                    pe.Graphics.DrawLine(pen, 23, 19, 27, 23);
                }
            };

            searchBox = new TextBox
            {
                BorderStyle = BorderStyle.None,
                Font = Theme.Font(10f),
                BackColor = Theme.Panel,
                ForeColor = Theme.Ink,
                Location = new Point(36, 9),
                Width = 350,
                AccessibleName = "단축키 검색"
            };
            Soft.Keep(searchBox);

            searchPlaceholder = new Label
            {
                Text = "무엇을 하고 싶나요? 예) 캡처, 날짜, Ctrl+Alt+S",
                Font = Theme.Font(9f),
                ForeColor = Theme.Readable(Theme.Sub, 4.6, Theme.Panel),
                BackColor = Theme.Panel,
                Location = new Point(36, 9),
                Size = new Size(340, 20),
                AutoSize = false,
                AutoEllipsis = true,
                Cursor = Cursors.IBeam
            };
            Soft.Keep(searchPlaceholder);
            searchPlaceholder.Click += delegate { searchBox.Focus(); };

            searchClearBtn = new Button
            {
                Text = "×",
                Font = Theme.Bold(10f),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(24, 24),
                Location = new Point(390, 6),
                BackColor = Theme.Panel,
                ForeColor = Theme.Sub,
                Visible = false,
                Cursor = Cursors.Hand,
                TabStop = false,
                AccessibleName = "검색어 지우기"
            };
            searchClearBtn.FlatAppearance.BorderSize = 0;
            Soft.Keep(searchClearBtn);
            searchClearBtn.Click += delegate { searchBox.Text = ""; searchBox.Focus(); };

            searchBox.TextChanged += delegate
            {
                bool empty = string.IsNullOrEmpty(searchBox.Text);
                searchPlaceholder.Visible = empty;
                searchClearBtn.Visible = !empty;
                RefreshCards();
            };
            searchBox.GotFocus += delegate { searchWrap.Invalidate(); };
            searchBox.LostFocus += delegate { searchWrap.Invalidate(); };
            tips.SetToolTip(searchBox, "기능 이름·설명·단축키 글자 일부를 치면 맞는 항목만 남아요.\n예: 캡처, 날짜, Ctrl+Alt+S");

            searchWrap.Controls.Add(searchPlaceholder);
            searchWrap.Controls.Add(searchBox);
            searchWrap.Controls.Add(searchClearBtn);
            searchPlaceholder.BringToFront();

            keyFindBtn = new ShortcutPillButton("키를 눌러 찾기", ShortcutPillButton.StyleKind.Secondary) { Size = new Size(128, 36), TabStop = false };
            keyFindBtn.Click += delegate { ToggleKeyFindMode(!keyFindMode); };
            tips.SetToolTip(keyFindBtn, "언제: 어떤 키가 무슨 기능인지 바로 찾고 싶을 때.\n어떻게: 누른 뒤 궁금한 단축키를 키보드로 누르면 그 키를 쓰는 기능만 보여 줘요. Esc로 그만둬요.");

            onlyEnabledToggle = new ShortcutTogglePill("켜진 기능만 보기", true) { Size = new Size(178, 36), TabStop = false };
            onlyEnabledToggle.Toggled += delegate { RefreshData(); };
            tips.SetToolTip(onlyEnabledToggle, "언제: 지금 쓰고 있는 기능의 단축키만 깔끔하게 보고 싶을 때.\n어떻게: 켜면 꺼진 기능을 숨기고, 끄면 꺼진 기능도 함께 보여 줘요.");

            searchRow.Controls.AddRange(new Control[] { searchWrap, keyFindBtn, onlyEnabledToggle });
            searchRow.Resize += delegate
            {
                int w = searchRow.ClientSize.Width;
                onlyEnabledToggle.Location = new Point(Math.Max(200, w - onlyEnabledToggle.Width), 2);
                keyFindBtn.Location = new Point(Math.Max(150, onlyEnabledToggle.Left - keyFindBtn.Width - 8), 2);
                int sw = Math.Max(140, keyFindBtn.Left - 8);
                searchWrap.Bounds = new Rectangle(0, 2, sw, 36);
                searchClearBtn.Location = new Point(Math.Max(40, sw - 28), 6);
                int innerW = Math.Max(60, sw - 66);
                searchBox.Width = innerW;
                searchPlaceholder.Size = new Size(innerW, 20);
            };

            // 칩 필터 줄 (좁은 창에서는 두 줄로 자연스럽게 내려가 글자가 안 잘리게)
            chipFlow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 34, BackColor = Theme.Back, WrapContents = true, AutoScroll = false, Padding = new Padding(0, 4, 0, 0) };
            Soft.Keep(chipFlow);

            Action<string, string, bool, Color> addChip = delegate(string key, string label, bool hasDot, Color dotCol)
            {
                var chip = new ShortcutPillButton(label, ShortcutPillButton.StyleKind.Chip)
                {
                    HasDot = hasDot,
                    DotColor = dotCol,
                    Font = Theme.Bold(8.5f),
                    Height = 26,
                    Margin = new Padding(0, 0, 5, 4),
                    TabStop = false
                };
                int tw = TextRenderer.MeasureText(label, chip.Font).Width;
                chip.Width = tw + (hasDot ? 32 : 20);
                chip.Click += delegate { SelectFilter(key); };
                chipFlow.Controls.Add(chip);
                chipItems[key] = chip;
            };

            addChip("all", "전체", false, Theme.Accent);
            foreach (var g in ShortcutCatalog.Groups)
                addChip(g.Id, g.Name, true, g.Color);

            topBar.Controls.Add(chipFlow);
            topBar.Controls.Add(searchRow);
            topBar.Resize += delegate
            {
                int avail = Math.Max(160, topBar.ClientSize.Width - topBar.Padding.Horizontal);
                int rowW = 0, rows = 1;
                foreach (Control c in chipFlow.Controls)
                {
                    int need = c.Width + c.Margin.Horizontal;
                    if (rowW > 0 && rowW + need > avail) { rows++; rowW = need; }
                    else rowW += need;
                }
                int chipH = rows * 30 + 4;
                if (chipFlow.Height != chipH) chipFlow.Height = chipH;
                int topH = 40 + chipH + topBar.Padding.Vertical;
                if (topBar.Height != topH) topBar.Height = topH;
            };

            // ── 저장 후 "바꿨어요 · 되돌리기" 알림 띠 ──
            Color undoBg = Theme.Dark ? Color.FromArgb(40, 48, 60) : Color.FromArgb(30, 36, 46);
            undoBar = new Panel { Dock = DockStyle.Bottom, Height = 44, BackColor = Theme.Back, Padding = new Padding(14, 4, 14, 4), Visible = false };
            Soft.Keep(undoBar);
            var undoInner = new Panel { Dock = DockStyle.Fill, BackColor = undoBg };
            Soft.Keep(undoInner);
            undoInner.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                pe.Graphics.Clear(Theme.Back);
                PhoneUi.Look.FillRound(pe.Graphics, undoBg, new RectangleF(0.5f, 0.5f, undoInner.Width - 1.5f, undoInner.Height - 1.5f), 8f);
            };
            undoLabel = new Label
            {
                Dock = DockStyle.Fill,
                Font = Theme.Bold(9.5f),
                ForeColor = Color.White,
                BackColor = undoBg,
                TextAlign = ContentAlignment.MiddleLeft,
                Padding = new Padding(12, 0, 8, 0),
                UseMnemonic = false
            };
            Soft.Keep(undoLabel);
            undoBtn = new ShortcutPillButton("바꿨어요 · 되돌리기", ShortcutPillButton.StyleKind.Primary)
            {
                Dock = DockStyle.Right,
                Width = 152,
                TabStop = false
            };
            undoBtn.Click += delegate { UndoLastChange(); };
            tips.SetToolTip(undoBtn, "방금 바꾼 단축키를 바꾸기 전 키로 바로 되돌려요.");
            var undoClose = new Button
            {
                Text = "×",
                Dock = DockStyle.Right,
                Width = 32,
                FlatStyle = FlatStyle.Flat,
                BackColor = undoBg,
                ForeColor = Color.White,
                Font = Theme.Bold(10f),
                Cursor = Cursors.Hand,
                TabStop = false
            };
            undoClose.FlatAppearance.BorderSize = 0;
            Soft.Keep(undoClose);
            undoClose.Click += delegate { undoBar.Visible = false; };
            undoInner.Controls.Add(undoLabel);
            undoInner.Controls.Add(undoBtn);
            undoInner.Controls.Add(undoClose);
            undoBar.Controls.Add(undoInner);

            // ── 카드 스크롤 영역 ──
            cardsScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Back, Padding = new Padding(14, 6, 14, 10) };
            SmoothScroll.Attach(cardsScroll);
            Soft.Keep(cardsScroll);
            Soft.DarkBar(cardsScroll);

            cardsCanvas = new Panel { Location = new Point(14, 6), BackColor = Theme.Back };
            Soft.Keep(cardsCanvas);
            cardsScroll.Controls.Add(cardsCanvas);
            cardsScroll.Resize += delegate { LayoutCards(); };

            // ── 아래쪽 요약 + 인쇄/PDF + 기본값 되돌리기 줄 ──
            footerBar = new Panel { Dock = DockStyle.Bottom, Height = 44, BackColor = Theme.Panel, Padding = new Padding(14, 0, 14, 0) };
            Soft.Keep(footerBar);
            footerBar.Paint += delegate(object s, PaintEventArgs pe)
            {
                using (var pen = new Pen(Theme.Line))
                    pe.Graphics.DrawLine(pen, 0, 0, footerBar.Width, 0);
                Color dotCol = ConflictCount > 0 ? ShortcutUiUtil.StatusRedFill() : ShortcutUiUtil.StatusGreenFill();
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var br = new SolidBrush(dotCol))
                    pe.Graphics.FillEllipse(br, 16, (footerBar.Height - 10) / 2, 10, 10);
            };

            footerSummary = new Label
            {
                AutoSize = false,
                AutoEllipsis = true,
                Location = new Point(30, 0),
                Size = new Size(460, 44),
                TextAlign = ContentAlignment.MiddleLeft,
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Ink,
                BackColor = Theme.Panel,
                UseMnemonic = false
            };
            Soft.Keep(footerSummary);

            printBtn = new ShortcutPillButton("종이로 인쇄 / PDF", ShortcutPillButton.StyleKind.Ghost)
            {
                Size = new Size(116, 30),
                Font = Theme.Font(8.5f),
                TabStop = false
            };
            printBtn.Click += delegate { PrintOrSavePdf(); };
            tips.SetToolTip(printBtn, "언제: 단축키 표를 종이로 뽑거나 PDF로 저장해 두고 싶을 때.\n어떻게: 누르면 인쇄 창이 열려요. 프린터에서 'Microsoft Print to PDF'를 고르면 PDF로 저장돼요.");

            resetBtn = new ShortcutPillButton("모두 기본값으로 되돌리기", ShortcutPillButton.StyleKind.DangerLink)
            {
                Size = new Size(148, 30),
                Font = Theme.Font(8.5f),
                TabStop = false
            };
            resetBtn.Click += delegate { AskResetAll(); };
            tips.SetToolTip(resetBtn, "언제: 바꾼 단축키를 처음 값으로 한꺼번에 돌리고 싶을 때.\n어떻게: 누르면 한 번 더 물어본 뒤 모든 단축키가 기본값으로 돌아가요.");

            footerBar.Controls.AddRange(new Control[] { footerSummary, printBtn, resetBtn });
            footerBar.Resize += delegate
            {
                int w = footerBar.ClientSize.Width;
                resetBtn.Location = new Point(Math.Max(260, w - resetBtn.Width - 10), 7);
                printBtn.Location = new Point(Math.Max(140, resetBtn.Left - printBtn.Width - 6), 7);
                footerSummary.Width = Math.Max(120, printBtn.Left - 38);
            };

            rightArea.Controls.Add(cardsScroll);
            rightArea.Controls.Add(undoBar);
            rightArea.Controls.Add(topBar);
            rightArea.Controls.Add(footerBar);

            Controls.Add(rightArea);
            Controls.Add(sidebar);

            highlightTimer.Tick += delegate { TickHighlight(); };
            RefreshData();
        }

        static string SideTip(string key, string label)
        {
            switch (key)
            {
                case "all": return "모든 묶음의 단축키를 한꺼번에 봐요.";
                case "disabled": return "설정에서 꺼 둔 기능의 단축키만 모아 봐요.";
                case "empty": return "아직 단축키를 정하지 않은 기능만 모아 봐요. [+ 키 정하기]로 바로 넣을 수 있어요.";
                case "conflict": return "같은 키를 두 기능 이상에 정해 겹친 항목만 모아 봐요. 0이면 겹침이 없어요.";
                default: return "'" + label + "' 묶음에 들어 있는 단축키만 모아 봐요.";
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                highlightTimer.Stop();
                highlightTimer.Dispose();
                tips.Dispose();
            }
            base.Dispose(disposing);
        }

        // 키를 눌러 찾기 모드 켜기/끄기
        internal void ToggleKeyFindMode(bool on)
        {
            keyFindMode = on;
            keyFindBtn.Active = on;
            keyFindBtn.Text = on ? "키를 누르세요… (Esc)" : "키를 눌러 찾기";
            keyFindBtn.SyncPalette();
            if (on) Focus();
        }

        // 외부(시험 또는 키 입력)에서 키 조합으로 바로 검색
        internal void FindByKeyCombo(string combo)
        {
            ToggleKeyFindMode(false);
            if (string.IsNullOrWhiteSpace(combo)) return;
            activeFilter = "all";
            UpdateFilterSelection();
            searchBox.Text = combo;
            RefreshData();
        }

        internal bool HandleEscape()
        {
            if (keyFindMode) { ToggleKeyFindMode(false); return true; }
            if (!string.IsNullOrEmpty(searchBox.Text)) { searchBox.Text = ""; return true; }
            return false;
        }

        // "키를 눌러 찾기"가 켜져 있을 때 키보드 조합을 잡아 검색창에 넣음
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyFindMode)
            {
                Keys k = keyData & Keys.KeyCode;
                if (k == Keys.Escape) { ToggleKeyFindMode(false); return true; }
                uint mods = 0;
                if ((keyData & Keys.Control) != 0) mods |= Native.MOD_CONTROL;
                if ((keyData & Keys.Alt) != 0) mods |= Native.MOD_ALT;
                if ((keyData & Keys.Shift) != 0) mods |= Native.MOD_SHIFT;
                if (Native.Down(0x5B) || Native.Down(0x5C)) mods |= Native.MOD_WIN;
                bool isMod = k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin;
                if (isMod)
                {
                    keyFindBtn.Text = Hotkeys.Format(mods, Keys.None) + " + …";
                    return true;
                }
                FindByKeyCombo(Hotkeys.Format(mods, k));
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        internal void SelectFilter(string key)
        {
            activeFilter = string.IsNullOrEmpty(key) ? "all" : key;
            UpdateFilterSelection();
            RefreshCards();
        }

        void UpdateFilterSelection()
        {
            foreach (var kv in sideItems)
            {
                kv.Value.Selected = (kv.Key == activeFilter);
                kv.Value.Invalidate();
            }
            foreach (var kv in chipItems)
            {
                kv.Value.Active = (kv.Key == activeFilter);
                kv.Value.SyncPalette();
            }
        }

        // 전체 통계(묶음별 개수 · 꺼진 기능 · 키 안 정한 것 · 겹치는 키) 다시 계산 + 카드 다시 그림
        internal void RefreshData()
        {
            int total = 0, disabled = 0, empty = 0, conflicts = 0;
            GroupCounts.Clear();
            foreach (var g in ShortcutCatalog.Groups) GroupCounts[g.Id] = 0;

            foreach (HotkeyDef d in Hotkeys.All)
            {
                bool en = d.Enabled;
                bool isEmpty = string.IsNullOrWhiteSpace(d.Current);
                if (!en) disabled++;
                if (isEmpty) empty++;
                if (en && !isEmpty && KeyCheck.Inside(d, d.Current).Count > 0) conflicts++;

                if (!onlyEnabledToggle.Checked || en)
                {
                    total++;
                    string gid = ShortcutCatalog.GroupIdOf(d.Id);
                    GroupCounts[gid] = GroupCounts[gid] + 1;
                }
            }

            TotalCount = total;
            DisabledCount = disabled;
            UnassignedCount = empty;
            ConflictCount = conflicts;

            sideItems["all"].Count = total;
            foreach (var g in ShortcutCatalog.Groups) sideItems[g.Id].Count = GroupCounts[g.Id];
            sideItems["disabled"].Count = disabled;
            sideItems["empty"].Count = empty;
            sideItems["conflict"].Count = conflicts;
            foreach (var item in sideItems.Values) item.Invalidate();

            string conflictPart = conflicts > 0 ? ("겹치는 키 " + conflicts + "개") : "겹치는 키 없음";
            footerSummary.Text = total + "개 단축키 · " + conflictPart + " · 꺼진 기능 " + disabled + "개";
            footerSummary.ForeColor = conflicts > 0 ? ShortcutUiUtil.StatusRedText(Theme.Panel) : Theme.Ink;
            footerBar.Invalidate();

            UpdateFilterSelection();
            RefreshCards();
        }

        void RefreshCards()
        {
            string q = (searchBox.Text ?? "").Trim().ToLowerInvariant().Replace(" ", "");
            visibleRows.Clear();

            var byGroup = new Dictionary<string, List<ShortcutRowControl>>();
            foreach (var g in ShortcutCatalog.Groups) byGroup[g.Id] = new List<ShortcutRowControl>();

            foreach (HotkeyDef d in Hotkeys.All)
            {
                bool en = d.Enabled;
                bool isEmpty = string.IsNullOrWhiteSpace(d.Current);
                KeyStatus st = statusOf != null ? statusOf(d) : KeyStatus.Of(d, false, "");
                List<string> clashes = (!en || isEmpty) ? new List<string>() : KeyCheck.Inside(d, d.Current);

                // 왼쪽 묶음/상태 필터 적용
                if (activeFilter == "disabled") { if (en) continue; }
                else if (activeFilter == "empty") { if (!isEmpty) continue; }
                else if (activeFilter == "conflict") { if (clashes.Count == 0) continue; }
                else
                {
                    if (onlyEnabledToggle.Checked && !en) continue;
                    if (activeFilter != "all" && ShortcutCatalog.GroupIdOf(d.Id) != activeFilter) continue;
                }

                string gid = ShortcutCatalog.GroupIdOf(d.Id);
                string gname = ShortcutCatalog.GroupById(gid).Name;
                string title = ShortcutCatalog.TitleOf(d);
                string desc = ShortcutCatalog.DescOf(d);
                string keyStr = isEmpty ? "" : Hotkeys.Show(d);

                if (q.Length > 0)
                {
                    string hay = (title + "|" + d.Label + "|" + desc + "|" + keyStr + "|" + d.Current + "|" + gname + (clashes.Count > 0 ? "|겹침|충돌" : "")).ToLowerInvariant().Replace(" ", "");
                    if (hay.IndexOf(q, StringComparison.Ordinal) < 0) continue;
                }

                var row = new ShortcutRowControl(d, st, clashes);
                row.IsSelected = (d.Id == selectedId);
                if (d.Id == highlightedId && highlightTimer.Enabled)
                    row.HighlightAlpha = CurrentHighlightAlpha();
                row.OnSelectRow = SelectRow;
                row.OnChangeClick = delegate(HotkeyDef target) { if (onRequestChange != null) onRequestChange(target); };
                tips.SetToolTip(row, ShortcutCatalog.TooltipOf(d, string.Join("', '", clashes.ToArray())));
                byGroup[gid].Add(row);
                visibleRows.Add(row);
            }

            // 첫 번째 카드의 맨 첫 줄을 기본 선택으로 두어 시안 ①처럼 바로 [바꾸기]가 한눈에 보이게
            if (visibleRows.Count > 0 && visibleRows.All(r => !r.IsSelected))
            {
                ShortcutRowControl firstRow = null;
                foreach (var g in ShortcutCatalog.Groups)
                {
                    if (byGroup[g.Id].Count > 0) { firstRow = byGroup[g.Id][0]; break; }
                }
                if (firstRow == null) firstRow = visibleRows[0];
                selectedId = firstRow.Def.Id;
                firstRow.IsSelected = true;
            }

            cardsCanvas.SuspendLayout();
            try
            {
                foreach (Control old in cardsCanvas.Controls.Cast<Control>().ToArray()) old.Dispose();
                cardsCanvas.Controls.Clear();

                bool any = false;
                foreach (var g in ShortcutCatalog.Groups)
                {
                    if (byGroup[g.Id].Count == 0) continue;
                    any = true;
                    var card = new ShortcutGroupCard(g, byGroup[g.Id]);
                    cardsCanvas.Controls.Add(card);
                }

                if (!any)
                {
                    var emptyPanel = new Panel { Size = new Size(420, 120), BackColor = Theme.Panel };
                    Soft.Keep(emptyPanel);
                    emptyPanel.Paint += delegate(object s, PaintEventArgs pe)
                    {
                        pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                        pe.Graphics.Clear(Theme.Back);
                        var rc = new RectangleF(0.5f, 0.5f, emptyPanel.Width - 1.5f, emptyPanel.Height - 1.5f);
                        PhoneUi.Look.FillRound(pe.Graphics, Theme.Panel, rc, 12f);
                        PhoneUi.Look.DrawRound(pe.Graphics, Theme.Line, 1f, rc, 12f);
                    };
                    var msg = new Label
                    {
                        Text = "조건에 맞는 단축키가 없어요.",
                        Dock = DockStyle.Top,
                        Height = 56,
                        TextAlign = ContentAlignment.MiddleCenter,
                        Font = Theme.Bold(10.5f),
                        ForeColor = Theme.Sub,
                        BackColor = Theme.Panel
                    };
                    Soft.Keep(msg);
                    var clearBtn = new ShortcutPillButton("필터 모두 풀기", ShortcutPillButton.StyleKind.Secondary)
                    {
                        Size = new Size(134, 34),
                        Location = new Point(143, 66)
                    };
                    clearBtn.Click += delegate { searchBox.Text = ""; activeFilter = "all"; onlyEnabledToggle.Checked = false; RefreshData(); };
                    emptyPanel.Controls.Add(clearBtn);
                    emptyPanel.Controls.Add(msg);
                    cardsCanvas.Controls.Add(emptyPanel);
                }
            }
            finally
            {
                cardsCanvas.ResumeLayout(true);
            }
            LayoutCards();
        }

        void SelectRow(HotkeyDef d)
        {
            selectedId = d == null ? null : d.Id;
            foreach (var r in visibleRows)
            {
                bool s = (r.Def.Id == selectedId);
                if (r.IsSelected != s) { r.IsSelected = s; r.Invalidate(); }
            }
        }

        // 반응형 2단(충분히 넓을 때) / 1단(좁을 때) 카드 배치
        void LayoutCards()
        {
            if (cardsScroll.IsDisposed || cardsCanvas.IsDisposed) return;
            int availW = Math.Max(320, cardsScroll.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 28);
            const int gap = 14;
            int cols = (cardsCanvas.Controls.Count > 1 && availW >= 740) ? 2 : 1;
            int colW = cols == 2 ? (availW - gap) / 2 : availW;
            int[] colY = new int[cols];

            foreach (Control c in cardsCanvas.Controls)
            {
                int pick = 0;
                if (cols == 2 && colY[1] < colY[0]) pick = 1;
                c.Location = new Point(pick * (colW + gap), colY[pick]);
                c.Width = colW;
                colY[pick] += c.Height + gap;
            }
            int totalH = cols == 2 ? Math.Max(colY[0], colY[1]) : colY[0];
            cardsCanvas.Size = new Size(availW, Math.Max(140, totalH + 10));
        }

        // 저장 완료 후: 3초 강조(움직임 켜짐일 때) + "바꿨어요 · 되돌리기" 표시
        internal void NotifySaved(ShortcutChangeRecord rec)
        {
            if (rec == null) return;
            lastChange = rec;
            selectedId = rec.Id;
            undoLabel.Text = "✓ " + rec.Title + "  →  " + rec.NewShown + " 로 바꿨어요";
            undoBar.Visible = true;

            if (ShortcutUiUtil.AnimationsEnabled())
            {
                highlightedId = rec.Id;
                highlightStartMs = Environment.TickCount;
                highlightTimer.Start();
            }
            else
            {
                highlightedId = null;
                highlightTimer.Stop();
            }

            RefreshData();
            ScrollToId(rec.Id);
        }

        void ScrollToId(string id)
        {
            var row = visibleRows.FirstOrDefault(r => r.Def.Id == id);
            if (row != null && row.Parent != null)
            {
                try { cardsScroll.ScrollControlIntoView(row.Parent); } catch { }
            }
        }

        float CurrentHighlightAlpha()
        {
            if (string.IsNullOrEmpty(highlightedId)) return 0f;
            int elapsed = unchecked(Environment.TickCount - (int)highlightStartMs);
            if (elapsed < 0 || elapsed >= HighlightDurationMs) return 0f;
            if (elapsed < 1800) return 1f;
            return Math.Max(0f, 1f - (elapsed - 1800f) / (HighlightDurationMs - 1800f));
        }

        void TickHighlight()
        {
            if (!ShortcutUiUtil.AnimationsEnabled())
            {
                highlightedId = null;
                highlightTimer.Stop();
                foreach (var r in visibleRows) if (r.HighlightAlpha > 0f) { r.HighlightAlpha = 0f; r.Invalidate(); }
                return;
            }
            float a = CurrentHighlightAlpha();
            bool any = false;
            foreach (var r in visibleRows)
            {
                if (r.Def.Id == highlightedId)
                {
                    r.HighlightAlpha = a;
                    r.Invalidate();
                    any = true;
                }
            }
            if (a <= 0f || !any)
            {
                highlightedId = null;
                highlightTimer.Stop();
            }
        }

        internal void UndoLastChange()
        {
            if (lastChange == null) return;
            ShortcutChangeRecord rec = lastChange;
            lastChange = null;
            undoBar.Visible = false;
            if (onRequestUndo != null) onRequestUndo(rec);
            RefreshData();
        }

        void AskResetAll()
        {
            Form owner = FindForm();
            if (SkinBox.Show(owner, "모든 단축키를 기본값으로 되돌릴까요?", "척척 도우미",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            lastChange = null;
            undoBar.Visible = false;
            if (onRequestResetAll != null) onRequestResetAll();
            RefreshData();
        }

        // 인쇄 / PDF 출력용 줄 목록 (시험에서도 검증 가능)
        internal List<string> BuildPrintLines()
        {
            var lines = new List<string>();
            foreach (var g in ShortcutCatalog.Groups)
            {
                var items = Hotkeys.All.Where(d => ShortcutCatalog.GroupIdOf(d.Id) == g.Id).ToList();
                if (items.Count == 0) continue;
                lines.Add("[" + g.Name + "]");
                foreach (var d in items)
                {
                    string key = string.IsNullOrWhiteSpace(d.Current) ? "(안 정함)" : Hotkeys.Show(d);
                    string off = d.Enabled ? "" : " [꺼짐]";
                    lines.Add("  " + ShortcutCatalog.TitleOf(d) + off + "\t" + key + "\t" + ShortcutCatalog.DescOf(d));
                }
            }
            return lines;
        }

        internal PrintDocument CreatePrintDocument()
        {
            var lines = BuildPrintLines();
            int idx = 0;
            var doc = new PrintDocument { DocumentName = "척척 도우미 단축키 모음" };
            doc.PrintPage += delegate(object s, PrintPageEventArgs pe)
            {
                Graphics g = pe.Graphics;
                Rectangle margin = pe.MarginBounds;
                int y = margin.Top;
                using (var titleF = new Font("맑은 고딕", 14f, FontStyle.Bold))
                using (var grpF = new Font("맑은 고딕", 10.5f, FontStyle.Bold))
                using (var bodyF = new Font("맑은 고딕", 9.5f))
                using (var keyF = new Font("맑은 고딕", 9.5f, FontStyle.Bold))
                using (var subF = new Font("맑은 고딕", 8.5f))
                {
                    if (idx == 0)
                    {
                        g.DrawString("척척 도우미 · 단축키 모음", titleF, Brushes.Black, margin.Left, y);
                        y += 28;
                        g.DrawString(DateTime.Now.ToString("yyyy-MM-dd") + " · " + footerSummary.Text, subF, Brushes.DimGray, margin.Left, y);
                        y += 22;
                        g.DrawLine(Pens.Gray, margin.Left, y, margin.Right, y);
                        y += 10;
                    }
                    while (idx < lines.Count)
                    {
                        string line = lines[idx];
                        if (line.StartsWith("[", StringComparison.Ordinal))
                        {
                            if (y + 38 > margin.Bottom) { pe.HasMorePages = true; return; }
                            y += 8;
                            g.DrawString(line, grpF, Brushes.Black, margin.Left, y);
                            y += 22;
                        }
                        else
                        {
                            if (y + 34 > margin.Bottom) { pe.HasMorePages = true; return; }
                            string[] parts = line.Trim().Split('\t');
                            string name = parts.Length > 0 ? parts[0] : "";
                            string key = parts.Length > 1 ? parts[1] : "";
                            string desc = parts.Length > 2 ? parts[2] : "";
                            g.DrawString(name, bodyF, Brushes.Black, margin.Left + 8, y);
                            SizeF ks = g.MeasureString(key, keyF);
                            g.DrawString(key, keyF, Brushes.Black, margin.Right - ks.Width, y);
                            y += 16;
                            g.DrawString(desc, subF, Brushes.DimGray, margin.Left + 14, y);
                            y += 16;
                        }
                        idx++;
                    }
                    pe.HasMorePages = false;
                }
            };
            return doc;
        }

        void PrintOrSavePdf()
        {
            try
            {
                using (var doc = CreatePrintDocument())
                using (var dlg = new PrintDialog { Document = doc, UseEXDialog = true })
                {
                    if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                        doc.Print();
                }
            }
            catch (Exception ex)
            {
                Store.Log("단축키 인쇄 " + ex.Message);
                SkinBox.Show(FindForm(), "인쇄 창을 열지 못했어요.\n프린터나 'Microsoft Print to PDF' 설정을 확인해 주세요.", "척척 도우미");
            }
        }
    }

    // ───────────────────────── 단독 단축키 모음 창 (Ctrl+Alt+/) ─────────────────────────
    public class CheatSheetForm : Form
    {
        // 기존 대비 시험·참조 호환용 상수 유지
        internal static readonly Color Dim = Color.FromArgb(206, 212, 226), KeyBack = Color.FromArgb(72, 80, 98), KeyInk = Color.FromArgb(255, 214, 186), GroupInk = Color.FromArgb(150, 218, 226);

        internal readonly ShortcutBoardPanel Board;
        readonly Action openSettings;
        readonly Action<HotkeyDef, Form, ShortcutBoardPanel> changeKey;
        readonly Action resetAll;

        public CheatSheetForm() : this(null, null, null, null) { }
        public CheatSheetForm(Action openSettings) : this(openSettings, null, null, null) { }

        internal CheatSheetForm(Action openSettings, Action<HotkeyDef, Form, ShortcutBoardPanel> changeKey, Action resetAll, Func<HotkeyDef, KeyStatus> statusOf)
        {
            this.openSettings = openSettings;
            this.changeKey = changeKey;
            this.resetAll = resetAll;

            Text = "척척 · 단축키 모음";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(1160, 740);
            MinimumSize = new Size(820, 540);
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            Font = Theme.Font(10f);
            KeyPreview = true;

            Board = new ShortcutBoardPanel(
                statusOf,
                delegate(HotkeyDef d)
                {
                    if (this.changeKey != null) { this.changeKey(d, this, Board); return; }
                    if (this.openSettings != null) { Close(); this.openSettings(); return; }
                    // 독립 호출 시 직접 KeyCaptureForm 열기
                    using (var f = new KeyCaptureForm(d))
                    {
                        f.ShowDialog(this);
                        if (f.Result != null)
                        {
                            var rec = CaptureRecordAndApply(d, f.Result, f.TurnOff);
                            Board.NotifySaved(rec);
                        }
                    }
                },
                delegate
                {
                    if (this.resetAll != null) this.resetAll();
                    else Hotkeys.ResetAll();
                },
                delegate(ShortcutChangeRecord rec)
                {
                    RestoreRecord(rec);
                });

            Controls.Add(Board);
            Shown += delegate { ActiveControl = Board; };
        }

        internal static ShortcutChangeRecord CaptureRecordAndApply(HotkeyDef d, string newVal, List<string> turnOff)
        {
            var rec = new ShortcutChangeRecord
            {
                Id = d.Id,
                Title = ShortcutCatalog.TitleOf(d),
                OldRaw = Store.Get("단축키." + d.Id, null),
                NewRaw = newVal,
                OldShown = string.IsNullOrWhiteSpace(d.Current) ? "(안 정함)" : Hotkeys.Show(d),
                NewShown = string.IsNullOrWhiteSpace(newVal) ? "(안 정함)" : (d.Digits ? newVal + " + 숫자" : newVal)
            };
            if (turnOff != null)
            {
                foreach (string oid in turnOff)
                {
                    rec.TurnedOff.Add(new ShortcutChangeRecord.TurnedOffItem
                    {
                        Id = oid,
                        OldRaw = Store.Get("단축키." + oid, null)
                    });
                    Store.Set("단축키." + oid, "");
                }
            }
            Store.Set("단축키." + d.Id, newVal);
            return rec;
        }

        internal static void RestoreRecord(ShortcutChangeRecord rec)
        {
            if (rec == null) return;
            if (rec.OldRaw == null) Store.Remove("단축키." + rec.Id);
            else Store.Set("단축키." + rec.Id, rec.OldRaw);
            foreach (var o in rec.TurnedOff)
            {
                if (o.OldRaw == null) Store.Remove("단축키." + o.Id);
                else Store.Set("단축키." + o.Id, o.OldRaw);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if ((keyData & Keys.KeyCode) == Keys.Escape)
            {
                if (Board.HandleEscape()) return true;
                Close();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    // ───────────────────────── ② 단축키 바꾸기 창 키 입력 무대 (3단계 상태) ─────────────────────────
    internal enum CaptureStageState { Waiting, Typing, Available, Conflict, Info }

    internal sealed class KeyStageControl : Control
    {
        internal CaptureStageState Stage = CaptureStageState.Waiting;
        internal List<string> KeyParts = new List<string>();
        internal uint ActiveMods;
        internal bool IsDigits;
        internal string HeaderText = "";

        internal KeyStageControl()
        {
            Height = 148;
            BackColor = Theme.Panel;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Soft.Keep(this);
        }

        internal void UpdateStage(CaptureStageState stage, string combo, bool digits, uint mods, string header)
        {
            Stage = stage;
            IsDigits = digits;
            ActiveMods = mods;
            HeaderText = header ?? "";
            KeyParts = ShortcutUiUtil.SplitKeys(combo, digits && stage != CaptureStageState.Typing);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.Clear(PhoneUi.Look.ParentBack(this));

            Color fill = Theme.Panel;
            Color border = Theme.Line;
            float borderW = 1.6f;

            if (Stage == CaptureStageState.Available)
            {
                border = ShortcutUiUtil.StatusGreenFill();
                borderW = 2f;
            }
            else if (Stage == CaptureStageState.Conflict)
            {
                border = ShortcutUiUtil.StatusRedFill();
                borderW = 2f;
            }
            else if (Stage == CaptureStageState.Info)
            {
                border = ShortcutUiUtil.StatusAmberFill();
                borderW = 2f;
            }
            else if (Stage == CaptureStageState.Typing)
            {
                border = Theme.Accent;
                borderW = 2f;
            }

            var rc = new RectangleF(1f, 1f, Width - 2f, Height - 2f);
            PhoneUi.Look.FillRound(g, fill, rc, 12f);
            PhoneUi.Look.DrawRound(g, border, borderW, rc, 12f);

            // 위쪽 상태 글 (예: "● 입력 중 · 손을 떼면 정해져요" / 초록 체크 ✓)
            if (!string.IsNullOrEmpty(HeaderText))
            {
                Color dotCol = Stage == CaptureStageState.Conflict ? ShortcutUiUtil.StatusRedFill()
                             : Stage == CaptureStageState.Available ? ShortcutUiUtil.StatusGreenFill()
                             : Stage == CaptureStageState.Info ? ShortcutUiUtil.StatusAmberFill()
                             : Theme.Accent;
                Color headInk = Stage == CaptureStageState.Conflict ? ShortcutUiUtil.StatusRedText(fill)
                              : Stage == CaptureStageState.Available ? ShortcutUiUtil.StatusGreenText(fill)
                              : Stage == CaptureStageState.Info ? ShortcutUiUtil.StatusAmberText(fill)
                              : Theme.Readable(Theme.AccentText, 4.6, fill);
                using (var br = new SolidBrush(dotCol))
                    g.FillEllipse(br, 16, 15, 9, 9);
                TextRenderer.DrawText(g, HeaderText, Theme.Bold(9f), new Rectangle(30, 10, Width - 74, 20), headInk,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            }

            // 쓸 수 있는 키 상태: 오른쪽 위 초록 체크 배지 ✓ (시안 ② 상태②)
            if (Stage == CaptureStageState.Available)
            {
                int bsz = 26;
                var brc = new Rectangle(Width - bsz - 14, 12, bsz, bsz);
                using (var br = new SolidBrush(ShortcutUiUtil.StatusGreenFill()))
                    g.FillEllipse(br, brc);
                using (var pen = new Pen(Color.White, 2.4f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                    g.DrawLines(pen, new[] { new Point(brc.X + 7, brc.Y + 13), new Point(brc.X + 11, brc.Y + 18), new Point(brc.X + 19, brc.Y + 9) });
            }

            // 가운데 큰 키캡 또는 "아무 키나 눌러 보세요"
            if (Stage == CaptureStageState.Waiting || KeyParts.Count == 0)
            {
                TextRenderer.DrawText(g, "아무 키나 눌러 보세요", Theme.Bold(12.5f), new Rectangle(12, 34, Width - 24, 58),
                    Theme.Readable(Theme.Sub, 4.6, fill), TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            }
            else
            {
                using (var capFont = Theme.Bold(14f))
                using (var plusFont = Theme.Font(13f))
                {
                    int capH = 44;
                    int cw = ShortcutUiUtil.MeasureComboWidth(g, KeyParts, capFont, 16, 46, 22);
                    int x0 = Math.Max(14, (Width - cw) / 2);
                    int y0 = 42;
                    Color kBack = ShortcutUiUtil.KeycapBack();
                    Color kBorder = Stage == CaptureStageState.Conflict ? ShortcutUiUtil.StatusRedFill()
                                  : Stage == CaptureStageState.Available ? ShortcutUiUtil.StatusGreenFill()
                                  : ShortcutUiUtil.KeycapBorder();
                    Color kInk = Theme.Readable(Theme.Ink, 4.6, kBack);
                    ShortcutUiUtil.DrawCombo(g, KeyParts, x0, y0, capH, capFont, plusFont, 16, 46, 22,
                        kBack, kBorder, ShortcutUiUtil.KeycapShadow(), kInk, Theme.Readable(Theme.Sub, 4.6, fill), 8f);
                }
            }

            // 아래 Ctrl / Alt / Shift / Win 4개 조합키 칩 (시안 ②)
            string[] modNames = { "Ctrl", "Alt", "Shift", "Win" };
            uint[] modFlags = { Native.MOD_CONTROL, Native.MOD_ALT, Native.MOD_SHIFT, Native.MOD_WIN };
            int chipW = 54, chipH = 24, chipGap = 10;
            int totalChipW = modNames.Length * chipW + (modNames.Length - 1) * chipGap;
            int cx = (Width - totalChipW) / 2;
            int cy = Height - chipH - 14;
            using (var mf = Theme.Bold(8.5f))
            {
                for (int i = 0; i < modNames.Length; i++)
                {
                    bool on = (ActiveMods & modFlags[i]) != 0;
                    var mrc = new Rectangle(cx + i * (chipW + chipGap), cy, chipW, chipH);
                    Color mFill;
                    Color mInk;
                    if (on)
                    {
                        mFill = Stage == CaptureStageState.Conflict ? ShortcutUiUtil.StatusRedFill()
                              : Stage == CaptureStageState.Available ? ShortcutUiUtil.StatusGreenFill()
                              : Theme.Accent;
                        mInk = Color.White;
                    }
                    else
                    {
                        mFill = Theme.Dark ? Color.FromArgb(44, 50, 60) : Color.FromArgb(236, 240, 246);
                        mInk = Theme.Readable(Theme.Sub, 4.6, mFill);
                    }
                    PhoneUi.Look.FillRound(g, mFill, new RectangleF(mrc.X, mrc.Y, mrc.Width, mrc.Height), chipH / 2f);
                    TextRenderer.DrawText(g, modNames[i], mf, mrc, mInk, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
            }
        }
    }

    // ───────────────────────── ② 단축키 바꾸기 창 (시안 ② 개편) ─────────────────────────
    public class KeyCaptureForm : Form
    {
        public string Result;                               // null = 취소, "" = 키 비우기
        public List<string> TurnOff = new List<string>();   // 겹쳐서 끌 다른 기능 Id
        public bool AutoApply;                              // true면 겹침 없는 키를 누르는 순간 바로 적용(기존 시험 호환)

        readonly HotkeyDef def;
        readonly KeyStageControl stage;
        readonly Panel conflictBox;
        readonly Label conflictTitle;
        readonly Label status;                              // 기존 시험(t_new_winkey, t_new_freekeys 등)이 참조하는 이름 유지
        readonly ShortcutPillButton suggest;                // "빈 키 추천 Ctrl+Alt+Q 로 쓰기" (초록)
        readonly ShortcutPillButton takeOverBtn;            // "저쪽 키를 비우고 여기 쓰기"
        readonly ShortcutPillButton freeBtn;                // "비어 있는 키 목록 보기" (기존 시험 호환)
        readonly ShortcutPillButton defaultBtn;             // "기본값으로 (...)"
        readonly ShortcutPillButton clearBtn;               // "키 비우기"
        readonly ShortcutPillButton cancelBtn;              // "취소 Esc"
        readonly ShortcutPillButton save;                   // "저장 Enter"
        readonly Label saveHint;                            // "겹침을 풀면 켜져요"
        readonly ToolTip tip = new ToolTip { AutoPopDelay = 12000, InitialDelay = 250 };

        string pending;
        bool clean;
        string suggestion;

        public KeyCaptureForm(HotkeyDef def)
        {
            this.def = def;
            Text = "단축키 바꾸기";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Panel;
            ForeColor = Theme.Ink;
            Font = Theme.Font(10f);
            KeyPreview = true;
            ClientSize = new Size(560, 586);
            Soft.Keep(this);

            int pad = 22;
            int contentW = ClientSize.Width - pad * 2;

            // 1. 제목
            var head = new Label
            {
                Text = "단축키 바꾸기",
                Font = Theme.Bold(13.5f),
                ForeColor = Theme.Ink,
                BackColor = Theme.Panel,
                Bounds = new Rectangle(pad, 14, contentW, 30),
                UseMnemonic = false
            };
            Soft.Keep(head);

            // 2. 기능 소개 카드 (묶음 색 아이콘 + 기능명 + 1줄 설명)
            var grp = ShortcutCatalog.GroupOf(def);
            Color infoBg = ShortcutUiUtil.SoftTint(grp.Color, Theme.Panel, 0.09, 0.20);
            var infoCard = new Panel { Bounds = new Rectangle(pad, 50, contentW, 64), BackColor = infoBg };
            Soft.Keep(infoCard);
            infoCard.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                pe.Graphics.Clear(Theme.Panel);
                PhoneUi.Look.FillRound(pe.Graphics, infoBg, new RectangleF(0.5f, 0.5f, infoCard.Width - 1.5f, infoCard.Height - 1.5f), 10f);
                ShortcutUiUtil.DrawGroupBadge(pe.Graphics, new Rectangle(12, 14, 36, 36), grp.Id, grp.Color);
            };
            var featTitle = new Label
            {
                Text = ShortcutCatalog.TitleOf(def),
                Font = Theme.Bold(10.5f),
                ForeColor = Theme.Readable(Theme.Ink, 4.6, infoBg),
                BackColor = infoBg,
                Bounds = new Rectangle(58, 10, contentW - 70, 24),
                UseMnemonic = false
            };
            Soft.Keep(featTitle);
            var featDesc = new Label
            {
                Text = ShortcutCatalog.DescOf(def),
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Readable(Theme.Sub, 4.6, infoBg),
                BackColor = infoBg,
                Bounds = new Rectangle(58, 34, contentW - 70, 22),
                UseMnemonic = false
            };
            Soft.Keep(featDesc);
            infoCard.Controls.AddRange(new Control[] { featTitle, featDesc });

            // 3. 지금 키 줄
            var curRow = new Panel { Bounds = new Rectangle(pad, 124, contentW, 28), BackColor = Theme.Panel };
            Soft.Keep(curRow);
            curRow.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                pe.Graphics.Clear(Theme.Panel);
                TextRenderer.DrawText(pe.Graphics, "지금 키", Theme.Font(9f), new Rectangle(0, 0, 56, 28), Theme.Sub,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                var curTokens = ShortcutUiUtil.SplitKeys(def.Current, def.Digits);
                if (curTokens.Count == 0)
                {
                    TextRenderer.DrawText(pe.Graphics, "(안 정함)", Theme.Font(9f), new Rectangle(62, 0, 120, 28), Theme.Sub,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
                else
                {
                    using (var kf = Theme.Bold(8.5f))
                    using (var pf = Theme.Font(8.5f))
                        ShortcutUiUtil.DrawCombo(pe.Graphics, curTokens, 62, 2, 24, kf, pf, 7, 22, 12,
                            ShortcutUiUtil.KeycapBack(), ShortcutUiUtil.KeycapBorder(), ShortcutUiUtil.KeycapShadow(),
                            Theme.Readable(Theme.Ink, 4.6, ShortcutUiUtil.KeycapBack()), Theme.Sub, 5f);
                }
            };

            // 4. 새 키 안내
            var promptLbl = new Label
            {
                Text = def.Digits ? "새 키 — Ctrl·Alt·Shift 중 누른 채 숫자를 눌러 보세요" : "새 키 — 쓰고 싶은 키를 그대로 눌러 보세요",
                Font = Theme.Font(9f),
                ForeColor = Theme.Sub,
                BackColor = Theme.Panel,
                Bounds = new Rectangle(pad, 156, contentW, 22),
                UseMnemonic = false
            };
            Soft.Keep(promptLbl);

            // 5. 3단계 키 입력 무대
            stage = new KeyStageControl { Bounds = new Rectangle(pad, 182, contentW, 148) };
            tip.SetToolTip(stage, "눌린 키가 큰 키캡으로 바로 떠요.\n초록 테두리+체크=쓸 수 있는 키 · 빨강=이미 쓰고 있는 키 · 주황=주의 안내");

            // 6. 충돌/상태 영역 (충돌 시 빨간 카드 + 빈 키 추천 + 저쪽 키 비우기, 평상시 안내 문구)
            Color conflictBg = ShortcutUiUtil.SoftTint(Color.FromArgb(214, 62, 54), Theme.Panel, 0.08, 0.20);
            conflictBox = new Panel { Bounds = new Rectangle(pad, 340, contentW, 108), BackColor = Theme.Panel };
            Soft.Keep(conflictBox);
            conflictBox.Paint += delegate(object s, PaintEventArgs pe)
            {
                pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                pe.Graphics.Clear(Theme.Panel);
                if (stage.Stage == CaptureStageState.Conflict)
                {
                    var rc = new RectangleF(0.5f, 0.5f, conflictBox.Width - 1.5f, conflictBox.Height - 1.5f);
                    PhoneUi.Look.FillRound(pe.Graphics, conflictBg, rc, 10f);
                    PhoneUi.Look.DrawRound(pe.Graphics, PhoneUi.Look.Mix(ShortcutUiUtil.StatusRedFill(), Theme.Line, 0.4), 1f, rc, 10f);
                    // 빨간 ! 동그라미
                    using (var br = new SolidBrush(ShortcutUiUtil.StatusRedFill()))
                        pe.Graphics.FillEllipse(br, 14, 12, 22, 22);
                    TextRenderer.DrawText(pe.Graphics, "!", Theme.Bold(11f), new Rectangle(14, 12, 22, 22), Color.White,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                }
            };

            conflictTitle = new Label
            {
                Text = "이 키는 이미 쓰고 있어요",
                Font = Theme.Bold(10f),
                ForeColor = ShortcutUiUtil.StatusRedText(conflictBg),
                BackColor = conflictBg,
                Bounds = new Rectangle(44, 11, contentW - 56, 22),
                Visible = false,
                UseMnemonic = false
            };
            Soft.Keep(conflictTitle);

            status = new Label
            {
                Text = "눌린 키가 여기 큰 키캡으로 바로 떠요.",
                Font = Theme.Font(9f),
                ForeColor = Theme.Sub,
                BackColor = Theme.Panel,
                Bounds = new Rectangle(4, 6, contentW - 8, 56),
                UseMnemonic = false
            };
            Soft.Keep(status);

            suggest = new ShortcutPillButton("", ShortcutPillButton.StyleKind.Green)
            {
                Bounds = new Rectangle(14, 66, (contentW - 38) / 2, 34),
                Visible = false,
                TabStop = false
            };
            suggest.Click += delegate { if (suggestion != null) Check(suggestion); };
            tip.SetToolTip(suggest, "겹치지 않는 빈 키로 바로 채워 넣어요.");

            takeOverBtn = new ShortcutPillButton("저쪽 키를 비우고 여기 쓰기", ShortcutPillButton.StyleKind.Secondary)
            {
                Bounds = new Rectangle(14 + (contentW - 38) / 2 + 10, 66, (contentW - 38) / 2, 34),
                Visible = false,
                TabStop = false
            };
            takeOverBtn.Click += delegate
            {
                if (pending != null && TurnOff.Count > 0)
                {
                    Result = pending;
                    Close();
                }
            };
            tip.SetToolTip(takeOverBtn, "겹치는 다른 기능의 단축키를 비우고, 지금 기능에 이 키를 바로 저장해요.");

            conflictBox.Controls.AddRange(new Control[] { conflictTitle, status, suggest, takeOverBtn });

            // 7. 아래 도움말 2줄 + [비어 있는 키 목록 보기]
            var helperLbl = new Label
            {
                Text = "· 다른 프로그램(엑셀·한글)에서 자주 쓰는 키면 함께 알려 줘요\n· Ctrl·Alt·Shift·Win 중 하나 이상 + 글자/숫자/F키를 같이 눌러요 (Win 키 조합도 돼요)",
                Font = Theme.Font(8.5f),
                ForeColor = Theme.Sub,
                BackColor = Theme.Panel,
                Bounds = new Rectangle(pad, 452, contentW - 154, 54),
                UseMnemonic = false
            };
            Soft.Keep(helperLbl);

            freeBtn = new ShortcutPillButton("비어 있는 키 목록 보기", ShortcutPillButton.StyleKind.Secondary)
            {
                Bounds = new Rectangle(ClientSize.Width - pad - 150, 458, 150, 34),
                TabStop = false
            };
            freeBtn.Click += delegate
            {
                using (var l = new FreeKeyListForm(def, Handle))
                    if (l.ShowDialog(this) == DialogResult.OK) Check(l.Picked);
            };
            tip.SetToolTip(freeBtn, "지금 안 쓰고 비어 있는 단축키 목록을 한꺼번에 보고 고를 수 있어요.");

            // 8. 구분선 + 겹침 안내 + 하단 버튼 줄
            var bottomDiv = new Panel { Bounds = new Rectangle(pad, 510, contentW, 1), BackColor = Theme.Line };
            Soft.Keep(bottomDiv);

            saveHint = new Label
            {
                Text = "겹침을 풀면 켜져요",
                Font = Theme.Font(8.5f),
                ForeColor = ShortcutUiUtil.StatusRedText(Theme.Panel),
                BackColor = Theme.Panel,
                TextAlign = ContentAlignment.MiddleRight,
                Bounds = new Rectangle(ClientSize.Width - pad - 160, 513, 160, 18),
                Visible = false,
                UseMnemonic = false
            };
            Soft.Keep(saveHint);

            string defText = string.IsNullOrWhiteSpace(def.Default) ? "비어 있음" : def.Default;
            defaultBtn = new ShortcutPillButton("기본값으로 (" + defText + ")", ShortcutPillButton.StyleKind.Ghost)
            {
                Bounds = new Rectangle(pad, 534, 174, 36),
                TabStop = false
            };
            defaultBtn.Click += delegate
            {
                if (string.IsNullOrWhiteSpace(def.Default)) { Result = ""; TurnOff.Clear(); Close(); }
                else Check(def.Default);
            };
            tip.SetToolTip(defaultBtn, "이 기능의 처음 기본 단축키(" + defText + ")로 바로 맞춰요.");

            clearBtn = new ShortcutPillButton("키 비우기", ShortcutPillButton.StyleKind.DangerLink)
            {
                Bounds = new Rectangle(pad + 178, 534, 82, 36),
                TabStop = false
            };
            clearBtn.Click += delegate { Result = ""; TurnOff.Clear(); Close(); };
            tip.SetToolTip(clearBtn, "단축키를 비워서 꺼 둬요. 기능 자체는 사라지지 않아요.");

            cancelBtn = new ShortcutPillButton("취소 Esc", ShortcutPillButton.StyleKind.Secondary)
            {
                Bounds = new Rectangle(ClientSize.Width - pad - 210, 534, 96, 36),
                TabStop = false
            };
            cancelBtn.Click += delegate { Result = null; Close(); };

            save = new ShortcutPillButton("저장 Enter", ShortcutPillButton.StyleKind.Primary)
            {
                Bounds = new Rectangle(ClientSize.Width - pad - 106, 534, 106, 36),
                Enabled = false,
                TabStop = false
            };
            save.Click += delegate { if (pending != null && save.Enabled) { Result = pending; Close(); } };

            Controls.AddRange(new Control[]
            {
                head, infoCard, curRow, promptLbl, stage, conflictBox,
                helperLbl, freeBtn, bottomDiv, saveHint,
                defaultBtn, clearBtn, cancelBtn, save
            });
        }

        // 키 입력 판정 (기존 KeyCheck 로직 100% 그대로 사용)
        void Check(string value)
        {
            pending = value;
            clean = false;
            TurnOff.Clear();
            suggestion = null;

            uint mods; Keys key;
            Hotkeys.Parse(value, def.Digits, out mods, out key);

            uint stepMods; Keys stepKey;
            if (def.Id == "macro_next" && !MacroTriggers.StepKey(value, out stepMods, out stepKey))
            {
                pending = null;
                ApplyConflictUi(mods, value, "이 기능에는 못 쓰는 키예요", MacroEngine.StepKeyBad, false);
                return;
            }

            List<string> inside = KeyCheck.Inside(def, value);
            List<string> outside = KeyCheck.Outside(Handle, value, def.Digits);
            List<string> common = KeyCheck.Common(value, def.Digits);

            if (outside.Count > 0 || inside.Count > 0)
            {
                foreach (HotkeyDef d in Hotkeys.All) if (inside.Contains(d.Label)) TurnOff.Add(d.Id);
                suggestion = Store.GetBool("빈키추천", true) ? FreeKey(value) : null;

                var sb = new StringBuilder();
                if (outside.Count > 0)
                    sb.Append(string.Equals(value, "Win+V", StringComparison.OrdinalIgnoreCase) ? "Win+V는 윈도우 기본 기능과 겹쳐 쓸 수 없어요. 다른 키를 골라 주세요" : value + " → Windows나 다른 프로그램이 이미 쓰는 키예요");
                if (inside.Count > 0)
                {
                    if (sb.Length > 0) sb.Append(" · ");
                    sb.Append(value + " → '" + string.Join("', '", inside.ToArray()) + "'와(과) 겹쳐요");
                }
                ApplyConflictUi(mods, value, "이 키는 이미 쓰고 있어요", sb.ToString(), outside.Count == 0 && inside.Count > 0);
                return;
            }

            // 겹침 없음 → 쓸 수 있는 키 (또는 엑셀·Windows 주의 안내)
            var notes = new List<string>();
            if (common.Count > 0)
                notes.Add("다른 프로그램에서 원래 기능이 가려질 수 있어요: " + string.Join(" / ", common.ToArray()));
            if (KeyCheck.Expand(value, def.Digits).Any(x => KeyCheck.WindowsOwned(x.Mods, x.Key)))
                notes.Add(FreeKeyListForm.WindowsNote + ". 정한 뒤 한 번 눌러 확인해 주세요.");

            bool hasInfo = notes.Count > 0;
            clean = !hasInfo;

            Color panelBg = Theme.Panel;
            conflictBox.BackColor = panelBg;
            conflictTitle.Visible = false;
            suggest.Visible = false;
            takeOverBtn.Visible = false;
            saveHint.Visible = false;
            status.Bounds = new Rectangle(4, 8, conflictBox.Width - 8, 92);
            status.BackColor = panelBg;

            if (hasInfo)
            {
                stage.UpdateStage(CaptureStageState.Info, value, def.Digits, mods, "쓸 수 있어요 · 아래 안내를 읽어 보세요");
                status.Text = "ℹ " + string.Join("\n", notes.ToArray());
                status.ForeColor = ShortcutUiUtil.StatusAmberText(panelBg);
            }
            else
            {
                stage.UpdateStage(CaptureStageState.Available, value, def.Digits, mods, "쓸 수 있어요");
                status.Text = "✓ 겹치는 곳이 없어요. [저장 Enter]를 누르면 바로 적용돼요.";
                status.ForeColor = ShortcutUiUtil.StatusGreenText(panelBg);
            }
            conflictBox.Invalidate();
            save.Enabled = true;
            save.SyncPalette();
        }

        void ApplyConflictUi(uint mods, string value, string titleText, string detailText, bool canTakeOver)
        {
            Color conflictBg = ShortcutUiUtil.SoftTint(Color.FromArgb(214, 62, 54), Theme.Panel, 0.08, 0.20);
            conflictBox.BackColor = conflictBg;
            stage.UpdateStage(CaptureStageState.Conflict, value, def.Digits, mods, "입력 중 · 손을 떼면 정해져요");

            conflictTitle.Text = titleText;
            conflictTitle.BackColor = conflictBg;
            conflictTitle.ForeColor = ShortcutUiUtil.StatusRedText(conflictBg);
            conflictTitle.Visible = true;

            status.Text = detailText;
            status.BackColor = conflictBg;
            status.ForeColor = ShortcutUiUtil.StatusRedText(conflictBg);
            status.Bounds = new Rectangle(44, 34, conflictBox.Width - 56, 30);

            suggest.Visible = suggestion != null;
            if (suggestion != null)
                suggest.Text = "빈 키 추천 " + (def.Digits ? suggestion + "+숫자" : suggestion) + " 로 쓰기";

            takeOverBtn.Visible = canTakeOver;
            int contentW = conflictBox.Width - 28;
            if (suggest.Visible && takeOverBtn.Visible)
            {
                int half = (contentW - 10) / 2;
                suggest.Bounds = new Rectangle(14, 66, half, 34);
                takeOverBtn.Bounds = new Rectangle(14 + half + 10, 66, contentW - half - 10, 34);
            }
            else if (suggest.Visible)
            {
                suggest.Bounds = new Rectangle(14, 66, contentW, 34);
            }
            else if (takeOverBtn.Visible)
            {
                takeOverBtn.Bounds = new Rectangle(14, 66, contentW, 34);
            }

            save.Enabled = false;
            save.SyncPalette();
            saveHint.Visible = true;
            conflictBox.Invalidate();
        }

        // 같은 조합키(없으면 Ctrl+Alt)로 안 겹치는 빈 키 찾기
        string FreeKey(string value)
        {
            uint mods; Keys key;
            Hotkeys.Parse(value, def.Digits, out mods, out key);
            var modSets = new List<uint>();
            if (mods != 0 && mods != Native.MOD_SHIFT) modSets.Add(mods);
            foreach (uint mset in new uint[] { Native.MOD_CONTROL | Native.MOD_ALT, Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_SHIFT, Native.MOD_CONTROL | Native.MOD_WIN })
                if (!modSets.Contains(mset)) modSets.Add(mset);
            foreach (uint mset in modSets)
            {
                if (def.Digits)
                {
                    string c = Hotkeys.Format(mset, Keys.None);
                    if (KeyCheck.Inside(def, c).Count == 0 && KeyCheck.Outside(Handle, c, true).Count == 0) return c;
                    continue;
                }
                var keys = new List<Keys>();
                for (Keys x = Keys.A; x <= Keys.Z; x++) keys.Add(x);
                for (Keys x = Keys.F1; x <= Keys.F12; x++) keys.Add(x);
                foreach (Keys x in keys)
                {
                    string c = Hotkeys.Format(mset, x);
                    if (c == value) continue;
                    if (KeyCheck.Inside(def, c).Count == 0 && KeyCheck.Common(c, false).Count == 0 && KeyCheck.Outside(Handle, c, false).Count == 0) return c;
                }
            }
            return null;
        }

        // Win 조합 저수준 키 후크 (기존 동작 100% 그대로)
        Hook.Proc winProc; IntPtr winHook; bool winHeld; int winUsed;
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            winProc = WinKeys;
            winHook = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, winProc, Hook.GetModuleHandle(null), 0);
        }
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            tip.Dispose();
            if (winHook != IntPtr.Zero) Hook.UnhookWindowsHookEx(winHook);
            winHook = IntPtr.Zero;
            base.OnFormClosed(e);
        }
        protected override void OnDeactivate(EventArgs e) { winHeld = false; winUsed = 0; base.OnDeactivate(e); }

        IntPtr WinKeys(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && Form.ActiveForm == this && (Marshal.ReadInt32(l, 8) & Hook.LLKHF_INJECTED) == 0)
            {
                int message = w.ToInt32();
                if (TakeWinKey((Keys)Marshal.ReadInt32(l), message == 0x100 || message == 0x104)) return new IntPtr(1);
            }
            return Hook.CallNextHookEx(winHook, code, w, l);
        }

        bool TakeWinKey(Keys k, bool down)
        {
            if (k == Keys.LWin || k == Keys.RWin)
            {
                winHeld = down;
                if (down && winUsed == 0)
                    stage.UpdateStage(CaptureStageState.Typing, "Win+…", def.Digits, Native.MOD_WIN, "입력 중 · 손을 떼면 정해져요");
                return true;
            }
            if (!down && winUsed == (int)k) { winUsed = 0; return true; }
            bool isMod = k >= Keys.LShiftKey && k <= Keys.RMenu;
            if (!winHeld || isMod) return false;
            if (down && winUsed != (int)k)
            {
                winUsed = (int)k;
                uint mods = Native.MOD_WIN;
                if (Native.Down(0x11)) mods |= Native.MOD_CONTROL;
                if (Native.Down(0x12)) mods |= Native.MOD_ALT;
                if (Native.Down(0x10)) mods |= Native.MOD_SHIFT;
                string value = def.Digits ? Hotkeys.Format(mods, Keys.None) : Hotkeys.Format(mods, k);
                BeginInvoke((Action)delegate { if (!IsDisposed) Check(value); });
            }
            return true;
        }

        static bool Alone(Keys k) { return (k >= Keys.F1 && k <= Keys.F24) || k == Keys.PrintScreen || k == Keys.Pause || k == Keys.Scroll; }

        protected override void OnKeyUp(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.PrintScreen)
            {
                Message none = new Message();
                ProcessCmdKey(ref none, e.KeyData);
                e.Handled = true;
            }
            base.OnKeyUp(e);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Escape && (keyData & Keys.Modifiers) == 0) { Result = null; Close(); return true; }
            if (k == Keys.Enter && (keyData & Keys.Modifiers) == 0 && save.Enabled) { save.PerformClick(); return true; }

            uint mods = 0;
            if ((keyData & Keys.Control) != 0) mods |= Native.MOD_CONTROL;
            if ((keyData & Keys.Alt) != 0) mods |= Native.MOD_ALT;
            if ((keyData & Keys.Shift) != 0) mods |= Native.MOD_SHIFT;
            if (Native.Down(0x5B) || Native.Down(0x5C)) mods |= Native.MOD_WIN;

            bool isMod = k == Keys.ControlKey || k == Keys.ShiftKey || k == Keys.Menu || k == Keys.LWin || k == Keys.RWin;
            if (isMod)
            {
                stage.UpdateStage(CaptureStageState.Typing, Hotkeys.Format(mods, Keys.None) + "+…", def.Digits, mods, "입력 중 · 손을 떼면 정해져요");
                return true;
            }
            if ((mods & ~Native.MOD_SHIFT) == 0 && !Alone(k))
            {
                conflictTitle.Visible = false;
                suggest.Visible = false;
                takeOverBtn.Visible = false;
                saveHint.Visible = false;
                stage.UpdateStage(CaptureStageState.Waiting, "", def.Digits, mods, "");
                status.Bounds = new Rectangle(4, 8, conflictBox.Width - 8, 60);
                status.BackColor = Theme.Panel;
                status.Text = "Ctrl이나 Alt를 같이 눌러 주세요.\n(F1~F12 · PrintScreen · Pause · Scroll Lock 은 혼자 써도 돼요)";
                status.ForeColor = Theme.Sub;
                conflictBox.Invalidate();
                return true;
            }
            if (def.Digits && (mods & ~Native.MOD_SHIFT) == 0)
            {
                conflictTitle.Visible = false;
                suggest.Visible = false;
                takeOverBtn.Visible = false;
                saveHint.Visible = false;
                stage.UpdateStage(CaptureStageState.Waiting, "", def.Digits, mods, "");
                status.Bounds = new Rectangle(4, 8, conflictBox.Width - 8, 60);
                status.BackColor = Theme.Panel;
                status.Text = "숫자 줄은 Ctrl이나 Alt가 꼭 들어가야 해요.";
                status.ForeColor = Theme.Sub;
                conflictBox.Invalidate();
                return true;
            }

            string chosen = def.Digits ? Hotkeys.Format(mods, Keys.None) : Hotkeys.Format(mods, k);
            Check(chosen);
            if (AutoApply && clean && pending != null)
            {
                Result = pending;
                Close();
            }
            return true;
        }
    }
}
