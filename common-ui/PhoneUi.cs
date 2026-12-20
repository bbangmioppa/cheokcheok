// 폰 앱 느낌 공통 UI 조각 - 척척 도우미와 칸칸 탐색기가 같이 써요.
// 한 곳만 고치면 두 프로그램이 같이 바뀌어요. (C# 5 / .NET Framework 4, 외부 라이브러리 없음)
// 빌드: 각 프로그램 build.bat 이 ..\common-ui\PhoneUi.cs 를 함께 넣어서 만들어요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PhoneUi
{
    // ───── 공통 규칙: 색 · 글자 크기 · 둥근 모서리 ─────
    public static class Look
    {
        public static readonly string[] ColorNames = { "에메랄드", "청록", "남색", "주황", "보라", "초록", "먹색" };
        public static readonly Color[] Colors = {
            Color.FromArgb(16, 185, 129), Color.FromArgb(14, 124, 134), Color.FromArgb(61, 79, 209), Color.FromArgb(217, 98, 43),
            Color.FromArgb(123, 75, 196), Color.FromArgb(46, 139, 87), Color.FromArgb(51, 65, 77) };
        public static readonly string[] SizeNames = { "보통", "크게", "아주 크게" };

        // 밝게/어둡게 모드(11/29): 프로그램이 켜질 때 UseDark 로 한 번 정해요(바꾸면 다시 켜서 적용).
        public static bool Dark;
        public static bool Obsidian;   // 12/19 대시보드 개편: 어두운 모드 + 에메랄드 = 옵시디언풍 바탕(#0d1117·#161b22)
        public static Color Ground = Color.FromArgb(243, 244, 246);   // 연회색 바탕
        public static Color Card = Color.White;
        public static Color Card2 = Color.FromArgb(246, 248, 250);
        public static Color Ink = Color.FromArgb(29, 36, 48);         // 먹색 글자
        public static Color Sub = Color.FromArgb(93, 104, 118);
        public static Color Line = Color.FromArgb(211, 216, 223);
        public static Color Accent = Color.FromArgb(14, 124, 134);    // 주 버튼 바탕(흰 글자) · 프로그램이 고른 대표색으로 바꿔요
        public static Color Mark = Color.FromArgb(14, 124, 134);      // 초점 테두리·켜짐 줄(어두운 모드는 밝은 청록)
        public static Color IconInk = Color.FromArgb(14, 124, 134);   // 보통·조용 버튼 안 아이콘

        public static void UseDark(bool dark)
        {
            Dark = dark;
            if (dark)
            {
                if (Obsidian)
                {
                    Ground = Color.FromArgb(13, 17, 23); Card = Color.FromArgb(22, 27, 34); Card2 = Color.FromArgb(28, 35, 44);
                    Ink = Color.FromArgb(230, 237, 243); Sub = Color.FromArgb(139, 148, 158); Line = Color.FromArgb(48, 54, 61);
                }
                else
                {
                    Ground = Color.FromArgb(22, 25, 30); Card = Color.FromArgb(33, 37, 44); Card2 = Color.FromArgb(41, 46, 54);
                    Ink = Color.FromArgb(234, 238, 243); Sub = Color.FromArgb(163, 173, 185); Line = Color.FromArgb(58, 65, 76);
                }
            }
            else
            {
                Ground = Color.FromArgb(243, 244, 246); Card = Color.White; Card2 = Color.FromArgb(246, 248, 250);
                Ink = Color.FromArgb(29, 36, 48); Sub = Color.FromArgb(93, 104, 118); Line = Color.FromArgb(211, 216, 223);
            }
        }
        public static readonly Color Danger = Color.FromArgb(229, 72, 77);    // 위험한 일만 빨강
        public const int Radius = 18, ButtonRadius = 14;

        public static Color AccentFor(string name, Color fallback)
        {
            int i = Array.IndexOf(ColorNames, name);
            return i >= 0 ? Colors[i] : fallback;
        }

        public static float ScaleFor(string name)
        {
            if (name == "아주 크게") return 1.25f;
            if (name == "크게") return 1.12f;
            return 1f;
        }

        // 색을 바탕색 쪽으로 섞어 연한 색 만들기 (amount 0 = 그대로, 1 = 바탕색)
        public static Color Mix(Color c, Color toward, double amount)
        {
            return Color.FromArgb(
                (int)(c.R + (toward.R - c.R) * amount),
                (int)(c.G + (toward.G - c.G) * amount),
                (int)(c.B + (toward.B - c.B) * amount));
        }
        public static Color Soft(Color accent) { return Mix(accent, Card, Dark ? 0.78 : 0.87); }
        public static Color Darker(Color c) { return Mix(c, Color.Black, 0.15); }

        public static GraphicsPath Round(RectangleF r, float radius)
        {
            GraphicsPath p = new GraphicsPath();
            float d = Math.Max(1f, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void FillRound(Graphics g, Color c, RectangleF r, float radius)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Round(r, radius))
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
        }

        public static void DrawRound(Graphics g, Color c, float width, RectangleF r, float radius)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Round(r, radius))
            using (Pen pen = new Pen(c, width)) g.DrawPath(pen, p);
        }

        public static float TextScale = 1f;   // 평소 1 · 화면 캡처 시험에서만 1.25·1.5 로 바꿔 '배율 125·150%의 글자 크기'를 흉내 냄

        // C안 글자 크기(제목 14 · 묶음 10.5 · 본문 9.5 · 안내 9pt)에 맞추기.
        // 이어지는 값이라 '글자 크게' 설정 배율은 그대로 살고, 9pt보다 작은 글은 쓰지 않아요.
        public static float Pt(float s)
        {
            if (s <= 9f) return 9f;
            if (s <= 10f) return 9f + (s - 9f) * 0.5f;
            if (s <= 14.5f) return s - 0.5f;
            return s <= 16f ? 14f : 14f + (s - 16f) * 0.5f;
        }

        // 한글은 Segoe UI 에 섞이면 위아래가 어긋나 보여서 맑은 고딕 하나로 써요
        public static Font Font(float size, bool bold)
        {
            return new Font("Malgun Gothic", Pt(size) * TextScale, bold ? FontStyle.Bold : FontStyle.Regular);
        }

        // 단축키 칸: 영문·숫자만 있으면 Consolas, 한글이 섞이면 본문 글꼴
        public static Font KeyFont(string text, float size)
        {
            foreach (char c in text ?? "") if (c > 126) return Font(size, false);
            return new Font("Consolas", Pt(size) * TextScale);
        }

        // Windows 기본 아이콘 글꼴 (Segoe MDL2 Assets) 글자 하나를 아이콘처럼 그리기
        public static void Glyph(Graphics g, string glyph, Color color, Rectangle box, float px)
        {
            using (Font f = new Font("Segoe MDL2 Assets", px, GraphicsUnit.Pixel))
                TextRenderer.DrawText(g, glyph, f, box, color,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        }

        public static Color ParentBack(Control c)
        {
            Control p = c.Parent;
            while (p != null && p.BackColor.A < 255) p = p.Parent;
            return p != null ? p.BackColor : SystemColors.Control;
        }
    }

    // ───── 둥근 카드 (안에 다른 컨트롤을 넣을 수 있는 판) ─────
    public class RoundCard : Panel
    {
        public Color Fill = Look.Card;
        public Color Border = Color.Empty;
        public int Radius = Look.Radius;
        public Color Band = Color.Empty;   // 위쪽 색 띠(묶음 구분)

        public RoundCard()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            using (SolidBrush b = new SolidBrush(Look.ParentBack(this))) e.Graphics.FillRectangle(b, ClientRectangle);
            RectangleF r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Look.FillRound(e.Graphics, Fill, r, Radius);
            if (!Band.IsEmpty)
                using (GraphicsPath clip = Look.Round(r, Radius))
                using (SolidBrush b = new SolidBrush(Band))
                {
                    GraphicsState st = e.Graphics.Save();
                    e.Graphics.SetClip(clip);
                    e.Graphics.FillRectangle(b, 0, 0, Width, 4);
                    e.Graphics.Restore(st);
                }
            if (!Border.IsEmpty) Look.DrawRound(e.Graphics, Border, 1.2f, r, Radius);
        }

        // 안에 든 라벨들이 카드 색을 바탕으로 쓰게 해요
        public override Color BackColor { get { return Fill; } set { Fill = value; Invalidate(); } }
    }

    // ───── C안 버튼(12/7): 꽉 찬 둥근 단색 · 테두리/그라데이션 없음 · 모서리 = 높이의 1/4 · 굵은 글자 ─────
    public enum Kind { Normal, Primary, Quiet, Danger, On }

    public static class CButton
    {
        static Color C(int r, int g, int b) { return Color.FromArgb(r, g, b); }

        // 한 상태(쉼·올림·누름·못 누름)의 바탕·글·아이콘 색
        public static void Tones(Kind kind, bool hover, bool down, bool enabled, out Color fill, out Color ink, out Color icon)
        {
            bool dark = Look.Dark;
            if (SystemInformation.HighContrast)
            {
                bool lit = enabled && (hover || down);
                fill = lit ? SystemColors.Highlight : SystemColors.Control;
                ink = !enabled ? SystemColors.GrayText : lit ? SystemColors.HighlightText : SystemColors.ControlText;
                icon = ink; return;
            }
            if (!enabled)
            {
                fill = dark ? C(38, 42, 49) : C(236, 238, 241);
                ink = dark ? C(140, 149, 162) : C(98, 108, 122);   // 못 누르는 이유 글도 읽히게(4.5 이상)
                icon = ink; return;
            }
            switch (kind)
            {
                case Kind.Primary:
                    fill = hover ? Look.Mix(Look.Accent, Color.White, 0.04) : Look.Accent;
                    ink = Color.White; break;
                case Kind.Danger:
                    fill = hover ? C(200, 69, 63) : C(189, 59, 54);
                    ink = Color.White; break;
                case Kind.Quiet:
                    fill = dark ? (hover ? C(53, 60, 71) : C(40, 45, 53)) : (hover ? C(222, 227, 233) : C(235, 238, 242));
                    ink = dark ? Color.White : Look.Ink; break;
                case Kind.On:
                    fill = dark ? (hover ? C(35, 95, 102) : C(29, 82, 88)) : (hover ? C(191, 225, 228) : C(207, 232, 234));
                    ink = dark ? Color.White : Look.Ink; break;
                default:
                    fill = dark ? (hover ? C(65, 73, 86) : C(53, 60, 71)) : (hover ? C(211, 217, 225) : C(224, 229, 235));
                    ink = dark ? Color.White : Look.Ink; break;
            }
            icon = kind == Kind.Primary || kind == Kind.Danger ? Look.Mix(fill, Color.White, 0.72) : Look.IconInk;
            if (down) fill = Look.Mix(fill, Color.Black, 0.16);
        }

        // [아이콘 + 간격 + 글] 을 가운데에. 좁으면 아이콘을 빼고, 그래도 좁으면 보통 굵기, 마지막에 말줄임.
        public static void Draw(Graphics g, Size size, Color back, Color fill, Color ink, Color iconInk, string text, Font font,
            string icon, bool down, bool focused, bool onLine, bool whiteFocus, float sheen = -1f, int sheenAlpha = 40, float iconLift = 0f)
        {
            g.Clear(back);
            var smooth = g.SmoothingMode; var offset = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            float radius = size.Height / 4f;
            using (GraphicsPath p = Look.Round(new RectangleF(0, 0, size.Width, size.Height), radius))
            using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
            // 빛 스침: 20px 흰 띠를 왼쪽 밖에서 오른쪽 밖으로(sheen 0→1). 둥근 모양 그대로 칠해 모서리가 안 깨져요.
            bool band = sheen >= 0f && sheen < 1f && !SystemInformation.HighContrast && size.Width > 0 && size.Height > 0;   // 크기 0이면 붓을 못 만들어요
            float at = -20f + (size.Width + 40f) * sheen;
            if (band)
            {
                float whole = size.Width + 80f;
                using (GraphicsPath p = Look.Round(new RectangleF(0, 0, size.Width, size.Height), radius))
                using (LinearGradientBrush b = new LinearGradientBrush(new RectangleF(-40, 0, whole, size.Height), Color.Transparent, Color.Transparent, 20f))
                {
                    Color none = Color.FromArgb(0, Color.White), lit = Color.FromArgb(sheenAlpha, Color.White);
                    b.InterpolationColors = new ColorBlend
                    {
                        Colors = new[] { none, none, lit, lit, none, none },
                        Positions = new[] { 0f, (at + 30f) / whole, (at + 32f) / whole, (at + 48f) / whole, (at + 50f) / whole, 1f }
                    };
                    g.FillPath(b, p);
                }
            }
            if (SystemInformation.HighContrast)
                Look.DrawRound(g, SystemColors.WindowFrame, 1f, new RectangleF(0.5f, 0.5f, size.Width - 1, size.Height - 1), radius);
            if (focused)
                Look.DrawRound(g, whiteFocus ? Color.White : Look.Mark, 2f, new RectangleF(1, 1, size.Width - 2, size.Height - 2), radius);
            g.SmoothingMode = smooth; g.PixelOffsetMode = offset;

            int shift = down ? 1 : 0;
            const TextFormatFlags measure = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            text = text ?? "";
            using (Font bold = new Font(font, FontStyle.Bold))
            {
                Font use = bold;
                int tw = TextRenderer.MeasureText(g, text, use, Size.Empty, measure).Width;
                int side = Math.Max(12, Math.Min(24, (int)Math.Round(font.Height * 0.85)));
                int gap = text.Length > 0 ? Math.Max(4, side / 2 - 1) : 0;
                bool show = Icons.Has(icon) && (text.Length == 0 || side + gap + tw <= size.Width - 10);
                if (!show && tw > size.Width - 8) { use = font; tw = TextRenderer.MeasureText(g, text, use, Size.Empty, measure).Width; }
                int total = (show ? side + gap : 0) + tw;
                int x = Math.Max(3, (size.Width - total) / 2);
                if (show)
                {
                    Icons.Draw(g, icon, band && Math.Abs(at - (x + side / 2f)) < 10 + side / 2f ? Color.White : iconInk, x, (size.Height - side) / 2f + shift - iconLift, side);
                    x += side + gap;
                }
                if (text.Length > 0)
                    TextRenderer.DrawText(g, text, use, new Rectangle(x, shift, Math.Min(tw + 2, size.Width - x - 1), size.Height), ink,
                        measure | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
            }
            if (onLine)
                using (SolidBrush b = new SolidBrush(SystemInformation.HighContrast ? ink : Look.Mark))
                    g.FillRectangle(b, (size.Width - 14) / 2, size.Height - 4, 14, 2);
        }

        // 아이콘까지 다 보이려면 필요한 폭
        public static int WantWidth(string text, Font font, string icon)
        {
            using (Font bold = new Font(font, FontStyle.Bold))
            {
                int tw = TextRenderer.MeasureText(text ?? "", bold, Size.Empty, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding).Width;
                int side = Math.Max(12, Math.Min(24, (int)Math.Round(font.Height * 0.85)));
                return tw + (Icons.Has(icon) ? side + Math.Max(4, side / 2 - 1) : 0) + 20;
            }
        }
    }

    // ───── C안 선 아이콘: 16칸 · 선 1.5 · 둥근 끝 · 선/네모/동그라미만 (글꼴·그림 파일 없음) ─────
    //  l=이은 선, p=닫힌 선, r=네모(x y 폭 높이), c=동그라미(가운데x y 반지름), d=채운 동그라미, f=채운 네모
    public static class Icons
    {
        static readonly Dictionary<string, string> data = new Dictionary<string, string>
        {
            { "save", "p 2.5 2.5 11 2.5 13.5 5 13.5 13.5 2.5 13.5;r 5 9 6 4.5;l 5.5 2.5 5.5 5.5 9.5 5.5 9.5 2.5" },
            { "cancel", "c 8 8 5.5;l 4.1 4.1 11.9 11.9" },
            { "trash", "l 2.5 4.5 13.5 4.5;l 6 4.5 6 2.5 10 2.5 10 4.5;l 4 4.5 4.5 13.5 11.5 13.5 12 4.5;l 6.5 7 6.5 11;l 9.5 7 9.5 11" },
            { "search", "c 7 7 4.2;l 10.1 10.1 13.5 13.5" },
            { "eye", "p 1.5 8 4.5 4.8 8 3.8 11.5 4.8 14.5 8 11.5 11.2 8 12.2 4.5 11.2;c 8 8 2" },
            { "folder", "l 2 12.5 2 3.5 6 3.5 7.5 5.5 12.5 5.5 12.5 7.5;p 2 13 4.5 7.5 15 7.5 12.5 13" },
            { "copypath", "r 5.5 5.5 8 8.5;l 5.5 11 2.5 11 2.5 2 10.5 2 10.5 5.5;l 10.5 8 8.5 11.5" },
            { "camera", "r 2 4.5 12 9;l 5.5 4.5 6.5 2.5 9.5 2.5 10.5 4.5;c 8 9 2.4" },
            { "record", "c 8 8 5.8;d 8 8 2.6" },
            { "stop", "f 4 4 8 8" },
            { "play", "p 5 3 13 8 5 13" },
            { "gear", "c 8 8 2.2;c 8 8 4.8;l 8 1.2 8 3.2;l 8 12.8 8 14.8;l 1.2 8 3.2 8;l 12.8 8 14.8 8;l 3.2 3.2 4.6 4.6;l 11.4 11.4 12.8 12.8;l 12.8 3.2 11.4 4.6;l 4.6 11.4 3.2 12.8" },
            { "close", "l 4 4 12 12;l 12 4 4 12" },
            { "plus", "l 8 3 8 13;l 3 8 13 8" },
            { "edit", "p 2.5 13.5 3.5 10 10.5 3 13 5.5 6 12.5;l 9 4.5 11.5 7" },
            { "dup", "r 5.5 5.5 8 8;l 3 10.5 2.5 10.5 2.5 2.5 10.5 2.5 10.5 3" },
            { "open", "l 7 3 3 3 3 13 13 13 13 9;l 9.5 2.5 13.5 2.5 13.5 6.5;l 13.5 2.5 8 8" },
            { "undo", "l 5.5 3 2.5 6 5.5 9;l 2.5 6 10.5 6 13 8 13 10.5 10.5 13 7 13" },
            { "check", "l 3 8.5 6.5 12 13 4.5" },
            // 목록 순서 바꾸기·앞 화면용(같은 선 규칙)
            { "up", "l 8 13 8 3.5;l 4 7.5 8 3.5 12 7.5" },
            { "down", "l 8 3 8 12.5;l 4 8.5 8 12.5 12 8.5" },
            { "back", "l 13 8 3.5 8;l 7.5 4 3.5 8 7.5 12" },
            // 12/16 채움 아이콘(IconTiles.cs)용 — 직접 그린 그림
            { "text", "l 3 4 13 4;l 3 8 13 8;l 3 12 9 12" },
            { "calendar", "r 2.5 3.5 11 10;l 2.5 6.8 13.5 6.8;l 5.5 2 5.5 4.5;l 10.5 2 10.5 4.5;f 5 9 3 2.5" },
            { "money", "l 2.5 3.5 5 12.5 8 5 11 12.5 13.5 3.5;l 2 7.5 14 7.5" },
            { "tidy", "l 2.5 4 11 4;l 2.5 8 7.5 8;l 2.5 12 6.5 12;l 8.5 10.5 10.5 12.5 14 8" },
            { "swap", "l 3 5.5 12.5 5.5;l 10 3 12.5 5.5 10 8;l 13 10.5 3.5 10.5;l 6 8 3.5 10.5 6 13" },
            { "symbol", "l 4 4 12 12;l 12 4 4 12;d 8 3 1.2;d 8 13 1.2;d 3 8 1.2;d 13 8 1.2" },
            { "memo", "p 3 2.5 10 2.5 13 5.5 13 13.5 3 13.5;l 5.5 7 10.5 7;l 5.5 10 9 10" },
            { "bolt", "p 9 1.8 3.5 9 7.5 9 7 14.2 12.5 7 8.5 7" },
            { "marker", "p 3 11.5 3.8 9 10.3 2.5 13 5.2 6.5 11.7;l 3 14 13 14" },
            { "window", "r 2 3 12 10;l 2 6 14 6;l 8 6 8 13" },
            { "power", "l 8 2 8 7.5;l 5 4.2 3.5 6 3 8.5 4 11.5 6.2 13.2 9.8 13.2 12 11.5 13 8.5 12.5 6 11 4.2" },
            { "moon", "p 8 2.5 5 3.8 3 6.5 3 9.8 5 12.5 8 13.5 11 12.8 13.2 10.5 10 10.5 7.8 9 6.8 6.5 7 4.5" },
            { "restart", "l 12.5 5.2 11 3.8 8.5 3 5.8 3.8 3.8 5.8 3 8.5 4 11.2 6.2 12.9 9 13.2 11.4 12 13 9.8;l 13.2 2.2 12.8 5.5 9.6 5.2" },
            { "sun", "c 8 8 2.8;l 8 1.5 8 3;l 8 13 8 14.5;l 1.5 8 3 8;l 13 8 14.5 8;l 3.4 3.4 4.5 4.5;l 11.5 11.5 12.6 12.6;l 12.6 3.4 11.5 4.5;l 4.5 11.5 3.4 12.6" },
            { "sum", "l 12 4.5 12 3 4 3 8.5 8 4 13 12 13 12 11.5" },
            { "next", "p 3 3.5 10 8 3 12.5;l 13 3.5 13 12.5" },
            { "bell", "p 3 11.5 4.3 10 4.3 6.5 5.5 4 8 3 10.5 4 11.7 6.5 11.7 10 13 11.5;l 6.8 14 9.2 14;l 8 1.5 8 3" },
            { "cursor", "p 4 2.5 12.5 9 8.8 9.6 10.8 13.2 8.8 14.2 6.8 10.6 4 13" },
            { "table", "r 2 3 12 10;l 2 6.5 14 6.5;l 2 9.8 14 9.8;l 6.5 6.5 6.5 13" },
            { "macro", "l 2.5 4 11 4;l 2.5 8 6.5 8;l 2.5 12 6.5 12;p 9 7.5 14 10.5 9 13.5" },
            { "keyboard", "r 1.5 4 13 8.5;l 4 6.8 4.6 6.8;l 7.7 6.8 8.3 6.8;l 11.4 6.8 12 6.8;l 5 10 11 10" },
            { "question", "l 5.5 5.8 6 4.2 8 3.2 10 4 10.5 5.8 9.6 7.3 8 8.5 8 9.8;d 8 12.8 1.1" },
            { "info", "d 8 3.8 1.3;l 8 7 8 13" },
            { "home", "p 2.5 7.5 8 2.5 13.5 7.5 13.5 13.5 2.5 13.5;l 6.5 13.5 6.5 9.5 9.5 9.5 9.5 13.5" },
            { "list", "d 3.5 4 1.1;d 3.5 8 1.1;d 3.5 12 1.1;l 6.5 4 13.5 4;l 6.5 8 13.5 8;l 6.5 12 13.5 12" },
            { "palette", "c 8 8 6;d 5.6 6 1.1;d 9.8 5.2 1.1;d 11 9 1.1;d 6.5 11 1.1" },
            { "star", "p 8 2 9.8 6 14 6.4 10.8 9.2 11.8 13.5 8 11.2 4.2 13.5 5.2 9.2 2 6.4 6.2 6" },
            { "clock", "c 8 8 6;l 8 4.5 8 8 10.8 9.8" }
        };

        public static bool Has(string id) { return !string.IsNullOrEmpty(id) && data.ContainsKey(id); }

        public static void Draw(Graphics g, string id, Color color, float x, float y, float side)
        {
            if (!Has(id)) return;
            GraphicsState state = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(x, y); g.ScaleTransform(side / 16f, side / 16f);
            using (Pen pen = new Pen(color, 1.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (SolidBrush brush = new SolidBrush(color))
                foreach (string part in data[id].Split(';'))
                {
                    string[] t = part.Split(' ');
                    float[] v = new float[t.Length - 1];
                    for (int i = 0; i < v.Length; i++) v[i] = float.Parse(t[i + 1], System.Globalization.CultureInfo.InvariantCulture);
                    if (t[0] == "l" || t[0] == "p")
                    {
                        PointF[] pts = new PointF[v.Length / 2];
                        for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(v[i * 2], v[i * 2 + 1]);
                        if (t[0] == "p") g.DrawPolygon(pen, pts); else g.DrawLines(pen, pts);
                    }
                    else if (t[0] == "r") g.DrawRectangle(pen, v[0], v[1], v[2], v[3]);
                    else if (t[0] == "f") g.FillRectangle(brush, v[0], v[1], v[2], v[3]);
                    else if (t[0] == "c") g.DrawEllipse(pen, v[0] - v[2], v[1] - v[2], v[2] * 2, v[2] * 2);
                    else g.FillEllipse(brush, v[0] - v[2], v[1] - v[2], v[2] * 2, v[2] * 2);
                }
            g.Restore(state);
        }

        // 버튼 글 → 아이콘 이름("" = 없음). 앞에 있는 줄이 먼저예요.
        static readonly string[][] words =
        {
            new[] { "folder", "폴더" }, new[] { "undo", "되돌리", "되살리" }, new[] { "copypath", "경로 복사" },
            new[] { "dup", "복제", "복사" }, new[] { "trash", "지우", "비우" }, new[] { "stop", "녹화 끝", "멈춤", "멈추", "정지" },
            new[] { "record", "녹화" }, new[] { "gear", "설정", "옵션" }, new[] { "edit", "고치", "편집", "바꾸기" },
            new[] { "eye", "미리 보기", "미리보기" }, new[] { "search", "검색", "찾기" }, new[] { "camera", "캡처", "찍" },
            new[] { "plus", "추가", "새로", "넣기" }, new[] { "play", "실행", "재생" }, new[] { "save", "저장" },
            new[] { "cancel", "취소" }, new[] { "close", "닫기" }, new[] { "open", "열기" },
            new[] { "up", "위로" }, new[] { "down", "아래로" }
        };
        public static string For(string text)
        {
            string t = text ?? "";
            foreach (string[] row in words)
                for (int i = 1; i < row.Length; i++)
                    if (t.IndexOf(row[i], StringComparison.Ordinal) >= 0) return row[0];
            return "";
        }
    }

    // ───── 둥근 버튼 ─────
    public class PillButton : Button
    {
        public Kind Kind = Kind.Normal;
        public string Icon;                     // null = 글에서 고름 · "" = 없음
        public int Radius = Look.ButtonRadius;  // (옛 값 · 지금은 높이의 1/4 로 그려요)
        bool hover, down;
        public float Sheen = -1f;                       // 빛 스침 진행(0~1 · -1 = 없음)
        public static Action<PillButton> Entered;       // 척척이 움직임을 걸 때 씀(칸칸은 비워 둠)

        public PillButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FlatStyle = FlatStyle.Flat; FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand; Height = 40;
            Font = Look.Font(10f, true);
        }

        public static PillButton Primary(string text) { return new PillButton { Text = text, Kind = Kind.Primary }; }
        public static PillButton Soft(string text) { return new PillButton { Text = text }; }
        // 글자가 커진 화면(배율 125·150%)에서 글이 잘리지 않게 폭을 늘려요
        public void FitText() { Width = Math.Max(Width, CButton.WantWidth(Text, Font, Icon ?? Icons.For(Text))); }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); if (Entered != null && Enabled) Entered(this); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Color fill, ink, icon;
            CButton.Tones(Kind, hover, down, Enabled, out fill, out ink, out icon);
            CButton.Draw(e.Graphics, ClientSize, Look.ParentBack(this), fill, ink, icon, Text, Font,
                Icon ?? Icons.For(Text), down && Enabled, Focused && ShowFocusCues, Kind == Kind.On, Kind == Kind.Primary || Kind == Kind.On || Kind == Kind.Danger, Sheen, Kind == Kind.Primary ? 60 : 40);
        }
    }

    // ───── 켜기·끄기 토글(체크 상자와 똑같이 동작 · 글은 왼쪽, 손잡이는 오른쪽) ─────
    public class ToggleBox : CheckBox
    {
        public ToggleBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.Hand;
        }

        int Track { get { return Math.Max(18, Font.Height); } }
        const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        public int HeightFor(int width)
        {
            return Math.Max(Track + 6, TextRenderer.MeasureText(Text, Font, new Size(width - Track * 2 - 16, 0), Wrap).Height + 6);
        }

        // 손잡이 위치 0(끔) ~ 1(켬). 움직임을 켜면 프로그램이 이 값을 잠깐 바꿔요.
        public float Knob = -1f;

        public static Action<ToggleBox> Flipped;        // 켜고 끌 때(척척 움직임)
        protected override void OnCheckedChanged(EventArgs e) { if (Flipped != null) Flipped(this); Invalidate(); base.OnCheckedChanged(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            bool high = SystemInformation.HighContrast;
            g.Clear(high ? SystemColors.Control : Look.ParentBack(this));
            int h = Track, w = h * 2, x = ClientSize.Width - w - 4, y = 3;
            float t = Knob >= 0 ? Knob : Checked ? 1f : 0f;
            Color off = Look.Dark ? Color.FromArgb(70, 78, 92) : Color.FromArgb(176, 184, 194);
            Color track = high ? (Checked ? SystemColors.Highlight : SystemColors.ControlDark) : Look.Mix(off, Look.Accent, t);
            if (!Enabled) track = Look.Mix(track, Look.Ground, 0.55);
            Look.FillRound(g, track, new RectangleF(x, y, w, h), h / 2f);
            using (SolidBrush b = new SolidBrush(high ? SystemColors.HighlightText : Enabled ? Color.White : Look.Sub))
                g.FillEllipse(b, x + 3 + (w - h) * t, y + 3, h - 6, h - 6);
            if (Focused && ShowFocusCues) Look.DrawRound(g, high ? SystemColors.WindowText : Look.Mark, 2f, new RectangleF(x - 3, y - 2, w + 6, h + 4), h / 2f + 2);
            Color ink = high ? SystemColors.ControlText : Enabled ? ForeColor : Look.Sub;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 4, Math.Max(10, x - 12), ClientSize.Height - 4), ink, Wrap);
        }
    }

    // ───── 홈 타일 (아이콘 · 이름 · 설명 · 단축키 칩) ─────
    public class Tile : Control
    {
        public Bitmap Icon;
        public bool IconIsTile;            // 그림 자체가 색 타일(뒤 바탕을 안 칠하고 아이콘 칸 크기로 그려요)
        public Color Accent = Look.Colors[0];
        public string Subtitle = "";
        public string KeyText = "";      // 예: "Ctrl+Alt+D". 비우면 칩 없음
        public bool Dim;                  // 꺼진 기능은 흐리게
        public float Zoom = 1f;
        // 바탕·글자 색(기본 = 밝은 척척 색 · 칸칸은 스킨 색을 넣어요)
        public Color CardColor = Look.Card, InkColor = Look.Ink, SubColor = Look.Sub, LineColor = Look.Line, DimColor = Look.Card2;
        public bool NoChipRow;            // 단축키 줄이 없는 타일(높이에서 뺌)
        public int BottomInset;           // 아래에 다른 컨트롤을 얹을 때 단축키 줄을 그만큼 위로
        bool Dark { get { return CardColor.GetBrightness() < 0.45f; } }
        Color AccentText { get { return Dark ? Look.Mix(Accent, Color.White, 0.45) : Look.Darker(Accent); } }
        bool hover, pressed;

        // ── 움직임: 마우스 올림(떠오름) · 누름(살짝 눌림) · 처음 나타남(아래에서 스르륵) ──
        // 움직이는 동안만 타이머가 돌고 끝나면 멈춰요(쉴 때 CPU 0). Windows '애니메이션 효과'를 끄면 움직임도 꺼져요.
        public static bool Motion = true;
        // 12/3 척척: 설정값을 그때그때 읽는 자리(비워 두면 위 Motion·Speed 값 · 칸칸은 그대로)
        public static Func<bool> MotionLive;
        public static Func<float> SpeedLive;
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref bool value, uint winIni);
        // Windows 설정 › 접근성 › '애니메이션 효과'·고대비를 지금 값으로 읽어요(바꾸면 다음 그리기부터 바로)
        public static bool WindowsAllows
        {
            get
            {
                bool anim = true;
                try { if (!SystemParametersInfo(0x1042, 0, ref anim, 0)) anim = true; } catch { anim = true; }
                return anim && SystemInformation.UIEffectsEnabled && !SystemInformation.HighContrast;
            }
        }
        public static bool MotionOn { get { return (MotionLive != null ? MotionLive() : Motion) && WindowsAllows; } }
        static float Pace { get { return Math.Max(0.2f, SpeedLive != null ? SpeedLive() : Speed); } }
        // 효과별 켬/끔(척척 '움직임 고르기': "intro"·"lift"·"press") · 비워 두면 다 켬(칸칸은 그대로)
        public static Func<string, bool> Allow;
        public static float Speed = 1f;   // 1 = 보통 · 0.6 = 빠름 · 1.7 = 느림
        public int TitleRightInset;       // 이름 오른쪽에 버튼을 얹을 때 비워 둘 너비
        static bool Can(string id) { return MotionOn && (Allow == null || Allow(id)); }
        static bool Shows(string id) { return Can(id); }   // 꺼진 효과(모든 움직임 끔·Windows 끔 포함)는 자리 이동도 안 함
        // 창이 안 보이거나 작게 줄였으면 움직임을 멈춰요(끝 모양으로 바로)
        bool Paused
        {
            get
            {
                if (!Visible) return true;
                Form f = TopLevelControl as Form;
                return f != null && (!f.Visible || f.WindowState == FormWindowState.Minimized);
            }
        }
        readonly Timer anim = new Timer { Interval = 15 };
        float hp, pp, ap = 1f;            // 올림·누름·나타남 진행(0~1)
        DateTime appearAt;
        bool appearing;

        public Tile()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            Cursor = Cursors.Hand; TabStop = true;
            anim.Tick += delegate { Step(); };
        }

        // 타일들을 순서대로 0.04초씩 늦게 나타나게 해요.
        public static void PlayIntro(IEnumerable<Tile> tiles)
        {
            int i = 0;
            foreach (Tile t in tiles)
            {
                if (!t.Visible) continue;
                if (!Can("intro") || t.Paused) { t.ap = 1f; t.appearing = false; t.Invalidate(); continue; }
                t.ap = 0f; t.appearing = true; t.appearAt = DateTime.Now.AddMilliseconds(20 * Pace * Math.Min(i++, 5));
                t.anim.Start(); t.Invalidate();
            }
        }

        static float Toward(float v, float target, float step) { return v < target ? Math.Min(target, v + step) : Math.Max(target, v - step); }

        public bool Animating { get { return anim.Enabled; } }   // 점검용: 지금 움직임 타이머가 도는지

        void Kick()
        {
            if (MotionOn && !Paused && (appearing || Can("lift") || Can("press"))) anim.Start();
            else { hp = hover || Focused ? 1 : 0; pp = pressed ? 1 : 0; ap = 1f; appearing = false; anim.Stop(); }
            Invalidate();
        }

        void Step()
        {
            float hs = hover || Focused ? 1f : 0f, ps = pressed ? 1f : 0f, sp = Pace;
            if (Paused || !MotionOn) { hp = hs; pp = ps; ap = 1f; appearing = false; anim.Stop(); Invalidate(); return; }   // 숨음·움직임 끔 → 끝 모양으로 바로
            hp = Can("lift") ? Toward(hp, hs, 0.16f / sp) : hs;
            pp = Can("press") ? Toward(pp, ps, 0.34f / sp) : ps;
            if (appearing)
            {
                double ms = (DateTime.Now - appearAt).TotalMilliseconds;
                ap = ms <= 0 ? 0f : (float)Math.Min(1.0, ms / (200.0 * sp));
                if (ap >= 1f) appearing = false;
            }
            Invalidate();
            bool still = !appearing && hp == (hover || Focused ? 1f : 0f) && pp == (pressed ? 1f : 0f);
            if (still) anim.Stop();
        }

        protected override void Dispose(bool disposing) { if (disposing) anim.Dispose(); base.Dispose(disposing); }

        // 글자 크기(화면 배율 포함)에 맞춰 높이를 잰다: 아이콘·이름 한 줄 + 설명 두 줄 + 단축키 한 줄
        public int PreferredHeight
        {
            get
            {
                float s = Zoom;
                using (Font sub = Look.Font(9.5f * s, false))
                using (Font chip = Look.KeyFont("K", 9f * s))
                    return Lift + Pad + (int)(2 * s) + IconSize + (int)(12 * s) + sub.Height * 2 + (NoChipRow ? 0 : (int)(12 * s) + chip.Height + 8) + Pad + Lift;
            }
        }
        int Pad { get { return (int)(16 * Zoom); } }
        // 아이콘 + 이름이 다 보이는 데 필요한 폭(오른쪽에 얹는 버튼 자리 빼고)
        public int TitleSpan
        {
            get
            {
                using (Font title = Look.Font(11f * Zoom, true))
                    return Pad * 2 + IconSize + (int)(12 * Zoom) + TextRenderer.MeasureText(Text, title).Width + (int)(12 * Zoom);
            }
        }
        public int IconSize { get { return (int)(38 * Zoom); } }
        int Lift { get { return (int)(3 * Zoom); } }    // 떠오를 자리(위)·그림자 자리(아래)

        Color Fade(Color c, bool dim) { return dim ? Look.Mix(c, DimColor, 0.55) : c; }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Kick(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; pressed = false; Kick(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Kick(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Kick(); base.OnLostFocus(e); }
        protected override void OnMouseDown(MouseEventArgs e) { Focus(); if (e.Button == MouseButtons.Left) { pressed = true; Kick(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Kick(); base.OnMouseUp(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); }
            base.OnKeyDown(e);
        }

        static float Ease(float t) { t = 1 - t; return 1 - t * t * t; }   // 끝에서 부드럽게 멈춤

        // 디자인: 기능마다 제 색 — 위쪽 색 띠 · 아이콘 칸 · 단축키 칩 · 올림 테두리.
        // 글자는 먹색/회색 그대로라 읽기 쉬움. 간격 4·8·12·16, 모서리 14.
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            float s = Zoom;
            Color back = Look.ParentBack(this);
            using (SolidBrush b = new SolidBrush(back)) g.FillRectangle(b, ClientRectangle);
            bool live = !Dim;
            float h = live ? Ease(hp) : 0f, a = Ease(ap);
            float hm = Shows("lift") ? h : 0f, pm = Shows("press") ? pp : 0f;   // 꺼진 효과는 색만 바뀌고 자리는 그대로
            float radius = 14 * s, lift = Lift;
            // 위치: 나타날 때 아래에서 12px 올라옴 · 올리면 3px 떠오름 · 누르면 살짝 내려앉고 작아짐
            float dy = lift + (1 - a) * 12 * s - hm * lift + pm * 1.5f * s;
            float shrink = pm * 2f * s;
            RectangleF r = new RectangleF(0.5f + shrink, dy + shrink, Width - 1.5f - shrink * 2, Height - lift * 2 - 1.5f - shrink * 2);

            // 그림자: 떠오를수록 진하고 아래로
            if (live)
            {
                Color sh = Look.Mix(LineColor, back, 0.6 - 0.3 * h);
                Look.FillRound(g, sh, new RectangleF(r.X + 1, r.Y + 2 + hm * 3 * s, r.Width - 2, r.Height), radius);
            }
            Color fill = Dim ? DimColor : Look.Mix(CardColor, Look.Mix(Accent, CardColor, Dark ? 0.86 : 0.94), h);
            Look.FillRound(g, fill, r, radius);

            // 위쪽 색 띠(기능 색) — 카드 모양 안쪽만
            if (live)
                using (GraphicsPath clip = Look.Round(r, radius))
                {
                    GraphicsState st = g.Save();
                    g.SetClip(clip);
                    using (SolidBrush band = new SolidBrush(Accent))
                        g.FillRectangle(band, r.X, r.Y, r.Width, 4 * s);
                    g.Restore(st);
                }
            Color edge = live ? Look.Mix(LineColor, Accent, 0.12 + 0.55 * h) : LineColor;
            Look.DrawRound(g, edge, 1f + h * 0.6f, r, radius);

            int pad = Pad, icon = IconSize;
            float top = r.Y + pad + 2 * s;
            RectangleF ir = new RectangleF(r.X + pad, top, icon, icon);
            if (!IconIsTile) Look.FillRound(g, Fade(Look.Mix(Accent, CardColor, (Dark ? 0.72 : 0.86) - 0.10 * h), Dim), ir, 11 * s);
            if (Icon != null)
            {
                int iw = Icon.Width, ih = Icon.Height;
                g.DrawImage(Icon, ir.X + (icon - iw) / 2f, ir.Y + (icon - ih) / 2f - hm * 1.5f * s, iw, ih); // 올리면 아이콘이 살짝 톡
            }
            using (Font title = Look.Font(11f * s, true))
            using (Font sub = Look.Font(9.5f * s, false))
            using (Font chip = Look.KeyFont(KeyText, 9f * s))
            {
                int x0 = (int)(r.X + pad), y0 = (int)top;
                int tx = x0 + icon + (int)(12 * s);
                TextRenderer.DrawText(g, Text, title, new Rectangle(tx, y0, Math.Max(10, (int)r.Right - tx - pad - TitleRightInset), icon), Fade(InkColor, Dim),
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
                int w = (int)r.Width - pad * 2;
                int chipTop = (NoChipRow ? (int)r.Bottom - pad + (int)(8 * s) : (int)(r.Bottom - pad - chip.Height - 8)) - BottomInset;
                int y = y0 + icon + (int)(12 * s);
                int subH = Math.Max(sub.Height, Math.Min(sub.Height * 2, chipTop - (int)(8 * s) - y));
                TextRenderer.DrawText(g, Subtitle, sub, new Rectangle(x0, y, w, subH), Fade(SubColor, Dim),
                    TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
                if (KeyText.Length > 0)
                {
                    var parts = new List<string>();
                    foreach (string part in KeyText.Split('+')) { string t = part.Trim(); if (t.Length > 0) parts.Add(t); }
                    string keys = String.Join(" + ", parts.ToArray());
                    Size ts = TextRenderer.MeasureText(g, keys, chip, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                    int cw = Math.Min(w, ts.Width + (int)(18 * s));
                    Rectangle cr = new Rectangle(x0, chipTop, cw, chip.Height + 8);
                    Look.FillRound(g, Fade(Look.Mix(LineColor, CardColor, 0.55), Dim), cr, cr.Height / 2f);
                    TextRenderer.DrawText(g, keys, chip, cr, Fade(InkColor, Dim),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                }
            }
            // 나타나는 중: 바탕색을 덮어 서서히 보이게
            if (a < 1f)
                using (SolidBrush veil = new SolidBrush(Color.FromArgb((int)(255 * (1 - a)), back))) g.FillRectangle(veil, ClientRectangle);
            if (Focused && ShowFocusCues) Look.DrawRound(g, AccentText, 2f, new RectangleF(r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4), radius - 2);
        }
    }

    // ───── 아래 탭 막대 (홈 · 내 목록 · 알림 · 설정) ─────
    public class NavBar : Control
    {
        public readonly List<string[]> Items = new List<string[]>();   // { 아이콘 글자, 이름 }
        public int Selected;
        public Color Accent = Look.Colors[0];
        public event Action<int> ItemClicked;
        public bool TopEdge;                           // 위쪽에 놓을 때: 구분선을 아래쪽에 그려요(척척 홈 새 배치)
        public Func<int, Bitmap> TileOf;               // 있으면 글꼴 그림 대신 이 색 타일을 그려요
        public event Action<int> HoverChanged;         // 칸마다 다른 말풍선을 띄울 때
        int hover = -1;

        public NavBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 64; Dock = DockStyle.Bottom; BackColor = Look.Card; Cursor = Cursors.Hand;
        }

        public void Add(string glyph, string label) { Items.Add(new string[] { glyph, label }); Invalidate(); }

        int At(Point p) { return Items.Count == 0 ? -1 : Math.Min(Items.Count - 1, Math.Max(0, p.X * Items.Count / Math.Max(1, Width))); }
        protected override void OnMouseMove(MouseEventArgs e) { int h = At(e.Location); if (h != hover) { hover = h; Invalidate(); if (HoverChanged != null) HoverChanged(h); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            int i = At(e.Location);
            if (i >= 0 && ItemClicked != null) ItemClicked(i);
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            using (Pen p = new Pen(Look.Line)) g.DrawLine(p, 0, TopEdge ? Height - 1 : 0, Width, TopEdge ? Height - 1 : 0);
            if (Items.Count == 0) return;
            int w = Width / Items.Count;
            using (Font f = Look.Font(9f, false))
            using (Font fb = Look.Font(9f, true))
                for (int i = 0; i < Items.Count; i++)
                {
                    bool on = i == Selected;
                    Color c = on ? Accent : (i == hover ? Look.Ink : Look.Sub);
                    Rectangle cell = new Rectangle(i * w, 0, w, Height);
                    if (on) Look.FillRound(g, Look.Soft(Accent), new RectangleF(cell.X + cell.Width / 2 - 30, 6, 60, 30), 15);
                    Bitmap tile = TileOf == null ? null : TileOf(i);
                    if (tile != null) g.DrawImage(tile, cell.X + (cell.Width - tile.Width) / 2, 6 + (30 - tile.Height) / 2, tile.Width, tile.Height);
                    else Look.Glyph(g, Items[i][0], c, new Rectangle(cell.X, 6, cell.Width, 30), 20);
                    TextRenderer.DrawText(g, Items[i][1], on ? fb : f, new Rectangle(cell.X, 38, cell.Width, 22), c,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                }
        }
    }

    // ───── 고르는 칸 (1칸 · 2칸 처럼 하나만 고르는 버튼 묶음) ─────
    public class Segment : Control
    {
        public string[] Options = new string[0];
        public int Selected;
        public Color Accent = Look.Colors[0];
        public event Action<int> Changed;

        public Segment()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Height = 44; Cursor = Cursors.Hand; Font = Look.Font(10f, true);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (Options.Length == 0) return;
            int i = Math.Min(Options.Length - 1, Math.Max(0, (e.X - 4) * Options.Length / Math.Max(1, Width - 8)));
            if (i != Selected) { Selected = i; Invalidate(); if (Changed != null) Changed(i); }
            base.OnMouseClick(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (SolidBrush b = new SolidBrush(Look.ParentBack(this))) g.FillRectangle(b, ClientRectangle);
            Look.FillRound(g, Look.Card2, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 13);
            Look.DrawRound(g, Look.Line, 1f, new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 13);
            if (Options.Length == 0) return;
            float w = (Width - 8f) / Options.Length;
            for (int i = 0; i < Options.Length; i++)
            {
                RectangleF r = new RectangleF(4 + i * w, 4, w, Height - 8);
                if (i == Selected) Look.FillRound(g, Look.Card, r, 10);
                TextRenderer.DrawText(g, Options[i], Font, Rectangle.Round(r), i == Selected ? Accent : Look.Sub,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
