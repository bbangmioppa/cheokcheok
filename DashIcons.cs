// 척척 대시보드 전용 벡터 아이콘(24x24 기준선) — 기능마다 어울리는 고유 그림을 직접 그려요.
// 모든 스킨(밝게·어둡게 × 7색)에서 DashPal 색을 그대로 써서 글자·아이콘 대비를 지켜요.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;

namespace CheokCheok
{
    internal static class DashIcons
    {
        internal static bool IsNamed(string key)
        {
            if (string.IsNullOrEmpty(key) || key.Length == 1) return false;
            return key[0] >= 'a' && key[0] <= 'z';
        }

        // 가이드 제목에서 알맞은 아이콘 이름을 골라요(모든 추가 기능에 고유 아이콘 부여)
        internal static string ForGuide(string title)
        {
            string t = title ?? "";
            if (t.IndexOf("날짜", StringComparison.Ordinal) >= 0) return "date";
            if (t.IndexOf("금액", StringComparison.Ordinal) >= 0) return "money";
            if (t.IndexOf("한/영", StringComparison.Ordinal) >= 0 || t.IndexOf("오타", StringComparison.Ordinal) >= 0) return "hangul";
            if (t.IndexOf("특수기호", StringComparison.Ordinal) >= 0) return "symbol";
            if (t.IndexOf("컴퓨터 끄기", StringComparison.Ordinal) >= 0) return "power";
            if (t.IndexOf("합계", StringComparison.Ordinal) >= 0) return "sum";
            if (t.IndexOf("꺼짐 방지", StringComparison.Ordinal) >= 0) return "keepawake";
            if (t.IndexOf("꺼진 프로그램", StringComparison.Ordinal) >= 0) return "keeprun";
            if (t.IndexOf("아침", StringComparison.Ordinal) >= 0) return "morning";
            if (t.IndexOf("돋보기", StringComparison.Ordinal) >= 0) return "magnifier";
            if (t.IndexOf("집중", StringComparison.Ordinal) >= 0) return "focus";
            if (t.IndexOf("캡처", StringComparison.Ordinal) >= 0) return "capture";
            if (t.IndexOf("글자 뽑기", StringComparison.Ordinal) >= 0) return "ocr";
            if (t.IndexOf("클립보드", StringComparison.Ordinal) >= 0) return "clipboard";
            if (t.IndexOf("퀵 휠", StringComparison.Ordinal) >= 0) return "wheel";
            if (t.IndexOf("매크로", StringComparison.Ordinal) >= 0) return "macro";
            if (t.IndexOf("압정", StringComparison.Ordinal) >= 0) return "pin";
            if (t.IndexOf("형광펜", StringComparison.Ordinal) >= 0) return "highlight";
            if (t.IndexOf("문장", StringComparison.Ordinal) >= 0) return "phrases";
            if (t.IndexOf("빠른 실행", StringComparison.Ordinal) >= 0) return "run";
            if (t.IndexOf("창", StringComparison.Ordinal) >= 0) return "windows";
            if (t.IndexOf("메모", StringComparison.Ordinal) >= 0) return "memo";
            if (t.IndexOf("글 정리", StringComparison.Ordinal) >= 0) return "text";
            if (t.IndexOf("알리미", StringComparison.Ordinal) >= 0 || t.IndexOf("알림", StringComparison.Ordinal) >= 0) return "alarms";
            if (t.IndexOf("단축키", StringComparison.Ordinal) >= 0) return "keys";
            return "start";
        }

        // 이름이 있으면 전용 벡터 아이콘을, 1글자 MDL2 기호면 기존 폰트 글리프를 그려요.
        internal static void Draw(Graphics g, string key, Color color, Rectangle box, int sizePx)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!IsNamed(key)) { PhoneUi.Look.Glyph(g, key, color, box, sizePx); return; }

            float s = Math.Max(12f, Math.Min(sizePx, Math.Min(box.Width, box.Height)));
            float ox = box.X + (box.Width - s) / 2f;
            float oy = box.Y + (box.Height - s) / 2f;
            float u = s / 24f;
            float stroke = Math.Max(1.35f, s * 0.085f);

            GraphicsState st = g.Save();
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.TranslateTransform(ox, oy);

            using (Pen p = new Pen(color, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (Pen thin = new Pen(color, Math.Max(1.1f, stroke * 0.78f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (SolidBrush br = new SolidBrush(color))
            {
                switch (key)
                {
                    case "home":
                        g.DrawLines(p, new PointF[] { Pt(3, 11, u), Pt(12, 3.5f, u), Pt(21, 11, u) });
                        g.DrawLines(p, new PointF[] { Pt(5.5f, 10, u), Pt(5.5f, 20, u), Pt(18.5f, 20, u), Pt(18.5f, 10, u) });
                        g.DrawLines(thin, new PointF[] { Pt(10, 20, u), Pt(10, 14, u), Pt(14, 14, u), Pt(14, 20, u) });
                        break;

                    case "capture":
                        // 네 모서리 프레임 + 가운데 촬영 원
                        g.DrawLines(p, new PointF[] { Pt(3.5f, 8.5f, u), Pt(3.5f, 4, u), Pt(8.5f, 4, u) });
                        g.DrawLines(p, new PointF[] { Pt(15.5f, 4, u), Pt(20.5f, 4, u), Pt(20.5f, 8.5f, u) });
                        g.DrawLines(p, new PointF[] { Pt(20.5f, 15.5f, u), Pt(20.5f, 20, u), Pt(15.5f, 20, u) });
                        g.DrawLines(p, new PointF[] { Pt(8.5f, 20, u), Pt(3.5f, 20, u), Pt(3.5f, 15.5f, u) });
                        g.DrawEllipse(p, 8.5f * u, 8.5f * u, 7f * u, 7f * u);
                        g.FillEllipse(br, 10.8f * u, 10.8f * u, 2.4f * u, 2.4f * u);
                        break;

                    case "ocr":
                        // 스캔 모서리 + T(글자) + 가운데 스캔선
                        g.DrawLines(p, new PointF[] { Pt(3.5f, 8, u), Pt(3.5f, 4, u), Pt(7.5f, 4, u) });
                        g.DrawLines(p, new PointF[] { Pt(16.5f, 4, u), Pt(20.5f, 4, u), Pt(20.5f, 8, u) });
                        g.DrawLines(p, new PointF[] { Pt(20.5f, 16, u), Pt(20.5f, 20, u), Pt(16.5f, 20, u) });
                        g.DrawLines(p, new PointF[] { Pt(7.5f, 20, u), Pt(3.5f, 20, u), Pt(3.5f, 16, u) });
                        g.DrawLine(p, Pt(8, 8.2f, u), Pt(16, 8.2f, u));
                        g.DrawLine(p, Pt(12, 8.2f, u), Pt(12, 16.5f, u));
                        g.DrawLine(thin, Pt(5.5f, 12.5f, u), Pt(18.5f, 12.5f, u));
                        break;

                    case "magnifier":
                        // 돋보기 원 + 손잡이 + 안쪽 십자
                        g.DrawEllipse(p, 4f * u, 4f * u, 12.5f * u, 12.5f * u);
                        g.DrawLine(p, Pt(14.8f, 14.8f, u), Pt(20.2f, 20.2f, u));
                        g.DrawLine(thin, Pt(10.25f, 7.6f, u), Pt(10.25f, 12.9f, u));
                        g.DrawLine(thin, Pt(7.6f, 10.25f, u), Pt(12.9f, 10.25f, u));
                        break;

                    case "clipboard":
                        // 클립보드 판 + 위 클립 + 내용 줄 3개
                        DrawRoundRect(g, p, 5 * u, 5.5f * u, 14 * u, 15.5f * u, 2.5f * u);
                        DrawRoundRect(g, thin, 8.5f * u, 3 * u, 7 * u, 4 * u, 1.5f * u);
                        g.DrawLine(thin, Pt(8.5f, 11.2f, u), Pt(15.5f, 11.2f, u));
                        g.DrawLine(thin, Pt(8.5f, 14.4f, u), Pt(15.5f, 14.4f, u));
                        g.DrawLine(thin, Pt(8.5f, 17.6f, u), Pt(13f, 17.6f, u));
                        break;

                    case "wheel":
                        // 원형 퀵 휠: 바깥 원 + 가운데 축 + 6갈래 스포크 점
                        g.DrawEllipse(p, 3.2f * u, 3.2f * u, 17.6f * u, 17.6f * u);
                        g.DrawEllipse(thin, 9.4f * u, 9.4f * u, 5.2f * u, 5.2f * u);
                        for (int i = 0; i < 6; i++)
                        {
                            double a = i * Math.PI / 3.0 - Math.PI / 2.0;
                            float x1 = 12f + (float)Math.Cos(a) * 3.1f, y1 = 12f + (float)Math.Sin(a) * 3.1f;
                            float x2 = 12f + (float)Math.Cos(a) * 6.4f, y2 = 12f + (float)Math.Sin(a) * 6.4f;
                            g.DrawLine(thin, Pt(x1, y1, u), Pt(x2, y2, u));
                            g.FillEllipse(br, (x2 - 1.15f) * u, (y2 - 1.15f) * u, 2.3f * u, 2.3f * u);
                        }
                        break;

                    case "pin":
                        // 비스듬한 압정(머리 + 몸통 + 바늘)
                        g.DrawLine(p, Pt(13.5f, 4.5f, u), Pt(19.5f, 10.5f, u));
                        g.DrawLine(p, Pt(14.5f, 6.5f, u), Pt(10.5f, 10.5f, u));
                        g.DrawLine(p, Pt(17.5f, 9.5f, u), Pt(13.5f, 13.5f, u));
                        g.DrawLine(p, Pt(8.2f, 9.2f, u), Pt(14.8f, 15.8f, u));
                        g.DrawLine(p, Pt(10.8f, 13.2f, u), Pt(4.5f, 19.5f, u));
                        break;

                    case "macro":
                        // 반복 화살표 고리 + 가운데 재생 삼각형
                        g.DrawArc(p, 3.5f * u, 3.5f * u, 17f * u, 17f * u, -60, 295);
                        g.DrawLines(p, new PointF[] { Pt(15.2f, 3.3f, u), Pt(17.8f, 5.2f, u), Pt(15.0f, 7.2f, u) });
                        g.FillPolygon(br, new PointF[] { Pt(10.2f, 8.8f, u), Pt(15.8f, 12f, u), Pt(10.2f, 15.2f, u) });
                        break;

                    case "phrases":
                        // 말풍선 + 문장 줄 2개
                        DrawRoundRect(g, p, 3.5f * u, 4.5f * u, 17f * u, 12.5f * u, 3f * u);
                        g.DrawLines(p, new PointF[] { Pt(7.5f, 17f, u), Pt(6.5f, 20.5f, u), Pt(11.5f, 17f, u) });
                        g.DrawLine(thin, Pt(7.5f, 9.2f, u), Pt(16.5f, 9.2f, u));
                        g.DrawLine(thin, Pt(7.5f, 12.8f, u), Pt(14f, 12.8f, u));
                        break;

                    case "run":
                        // 번개(빠른 실행)
                        g.DrawPolygon(p, new PointF[] {
                            Pt(13.5f, 3f, u), Pt(6.2f, 13.2f, u), Pt(11.6f, 13.2f, u),
                            Pt(10.5f, 21f, u), Pt(17.8f, 10.8f, u), Pt(12.4f, 10.8f, u)
                        });
                        break;

                    case "text":
                        // 글 정리(가지런한 줄 + 작은 별/체크)
                        g.DrawLine(p, Pt(4, 6.5f, u), Pt(16.5f, 6.5f, u));
                        g.DrawLine(p, Pt(4, 11.5f, u), Pt(13.5f, 11.5f, u));
                        g.DrawLine(p, Pt(4, 16.5f, u), Pt(11, 16.5f, u));
                        g.DrawLines(p, new PointF[] { Pt(14.5f, 16.5f, u), Pt(16.8f, 19f, u), Pt(20.5f, 13.5f, u) });
                        break;

                    case "windows":
                        // 창 정리: 제목줄 + 좌우 두 칸 분할 창
                        DrawRoundRect(g, p, 3.5f * u, 4.5f * u, 17f * u, 15f * u, 2.5f * u);
                        g.DrawLine(thin, Pt(3.5f, 9f, u), Pt(20.5f, 9f, u));
                        g.DrawLine(thin, Pt(12f, 9f, u), Pt(12f, 19.5f, u));
                        break;

                    case "effects":
                        // 화면 효과: 네 갈래 반짝이 별 + 작은 별 2개
                        DrawSparkle(g, br, 11f * u, 12f * u, 6.8f * u);
                        DrawSparkle(g, br, 18.2f * u, 6.2f * u, 3.0f * u);
                        DrawSparkle(g, br, 17.8f * u, 17.8f * u, 2.4f * u);
                        break;

                    case "keys":
                        // 단축키 키캡(입체 키 모양)
                        DrawRoundRect(g, p, 3.5f * u, 5f * u, 17f * u, 14f * u, 3f * u);
                        g.DrawLine(thin, Pt(5.5f, 15.8f, u), Pt(18.5f, 15.8f, u));
                        g.FillEllipse(br, 7.2f * u, 9.2f * u, 2.2f * u, 2.2f * u);
                        g.FillEllipse(br, 10.9f * u, 9.2f * u, 2.2f * u, 2.2f * u);
                        g.FillEllipse(br, 14.6f * u, 9.2f * u, 2.2f * u, 2.2f * u);
                        break;

                    case "settings":
                        // 톱니바퀴
                        g.DrawEllipse(p, 8.2f * u, 8.2f * u, 7.6f * u, 7.6f * u);
                        g.DrawEllipse(thin, 5.6f * u, 5.6f * u, 12.8f * u, 12.8f * u);
                        for (int i = 0; i < 8; i++)
                        {
                            double a = i * Math.PI / 4.0;
                            g.DrawLine(p,
                                Pt(12f + (float)Math.Cos(a) * 6.8f, 12f + (float)Math.Sin(a) * 6.8f, u),
                                Pt(12f + (float)Math.Cos(a) * 9.2f, 12f + (float)Math.Sin(a) * 9.2f, u));
                        }
                        break;

                    case "highlight":
                        // 형광펜 펜촉 + 형광 밑줄
                        g.DrawPolygon(p, new PointF[] { Pt(14.5f, 4f, u), Pt(19.5f, 9f, u), Pt(10.5f, 18f, u), Pt(6.5f, 18f, u), Pt(6.5f, 14f, u) });
                        g.DrawLine(p, Pt(4.5f, 20.2f, u), Pt(19.5f, 20.2f, u));
                        break;

                    case "memo":
                        // 접힌 귀퉁이가 있는 포스트잇 메모
                        g.DrawLines(p, new PointF[] { Pt(14.5f, 19.5f, u), Pt(4.5f, 19.5f, u), Pt(4.5f, 4.5f, u), Pt(19.5f, 4.5f, u), Pt(19.5f, 14.5f, u), Pt(14.5f, 19.5f, u) });
                        g.DrawLines(thin, new PointF[] { Pt(14.5f, 19.5f, u), Pt(14.5f, 14.5f, u), Pt(19.5f, 14.5f, u) });
                        g.DrawLine(thin, Pt(8f, 9f, u), Pt(16f, 9f, u));
                        g.DrawLine(thin, Pt(8f, 12.8f, u), Pt(13f, 12.8f, u));
                        break;

                    case "night":
                        // 초승달
                        g.DrawArc(p, 4.5f * u, 4.5f * u, 15f * u, 15f * u, 40, 250);
                        g.DrawBezier(p, Pt(14.6f, 5f, u), Pt(8.5f, 8f, u), Pt(10f, 19f, u), Pt(18f, 16.8f, u));
                        break;

                    case "bigcursor":
                        // 큰 화살표 커서와 흔들림 줄
                        g.DrawPolygon(p, new PointF[] { Pt(8f, 4f, u), Pt(8f, 18f, u), Pt(11.2f, 15f, u), Pt(13.4f, 20f, u), Pt(16f, 18.8f, u), Pt(13.8f, 14f, u), Pt(18f, 13.6f, u) });
                        g.DrawLine(thin, Pt(3f, 8f, u), Pt(5.5f, 9.5f, u));
                        g.DrawLine(thin, Pt(3f, 13f, u), Pt(5.5f, 13f, u));
                        break;

                    case "altfade":
                        // 겹친 창 두 장(뒤 창이 비쳐 보임)
                        DrawRoundRect(g, thin, 4f * u, 4f * u, 11.5f * u, 10.5f * u, 2f * u);
                        DrawRoundRect(g, p, 8.5f * u, 9.5f * u, 11.5f * u, 10.5f * u, 2f * u);
                        break;

                    case "imagemerge":
                        // 옆으로 붙인 사진 두 장
                        DrawRoundRect(g, p, 3.5f * u, 6f * u, 17f * u, 12f * u, 2f * u);
                        g.DrawLine(thin, Pt(12f, 6f, u), Pt(12f, 18f, u));
                        g.DrawLines(thin, new PointF[] { Pt(5f, 15.5f, u), Pt(7.5f, 12f, u), Pt(10.5f, 15.5f, u) });
                        g.DrawLines(thin, new PointF[] { Pt(13.5f, 15.5f, u), Pt(16f, 12f, u), Pt(19f, 15.5f, u) });
                        break;

                    case "alarms":
                        // 종 모양 알리미
                        g.DrawArc(p, 6.5f * u, 4.5f * u, 11f * u, 11f * u, 180, 180);
                        g.DrawLine(p, Pt(6.5f, 10f, u), Pt(5.2f, 16.5f, u));
                        g.DrawLine(p, Pt(17.5f, 10f, u), Pt(18.8f, 16.5f, u));
                        g.DrawLine(p, Pt(4.2f, 16.5f, u), Pt(19.8f, 16.5f, u));
                        g.FillEllipse(br, 10.6f * u, 18.2f * u, 2.8f * u, 2.8f * u);
                        break;

                    case "focus":
                        // 25분 집중 타이머(스톱워치)
                        g.DrawLine(p, Pt(9.5f, 3.2f, u), Pt(14.5f, 3.2f, u));
                        g.DrawLine(thin, Pt(12f, 3.2f, u), Pt(12f, 5.5f, u));
                        g.DrawEllipse(p, 4.5f * u, 5.8f * u, 15f * u, 15f * u);
                        g.DrawLine(p, Pt(12f, 13.3f, u), Pt(12f, 9.2f, u));
                        g.DrawLine(p, Pt(12f, 13.3f, u), Pt(15.5f, 14.8f, u));
                        break;

                    case "date":
                        // 달력(날짜 넣기)
                        DrawRoundRect(g, p, 4f * u, 5.5f * u, 16f * u, 14.5f * u, 2.5f * u);
                        g.DrawLine(p, Pt(8.5f, 3.5f, u), Pt(8.5f, 7f, u));
                        g.DrawLine(p, Pt(15.5f, 3.5f, u), Pt(15.5f, 7f, u));
                        g.DrawLine(thin, Pt(4f, 10.2f, u), Pt(20f, 10.2f, u));
                        g.FillEllipse(br, 7.5f * u, 13f * u, 2.2f * u, 2.2f * u);
                        g.FillEllipse(br, 11f * u, 13f * u, 2.2f * u, 2.2f * u);
                        g.FillEllipse(br, 14.5f * u, 13f * u, 2.2f * u, 2.2f * u);
                        g.FillEllipse(br, 7.5f * u, 16.2f * u, 2.2f * u, 2.2f * u);
                        break;

                    case "money":
                        // 원화 ₩ 기호
                        g.DrawLines(p, new PointF[] { Pt(4.5f, 6f, u), Pt(7.8f, 18.5f, u), Pt(12f, 9f, u), Pt(16.2f, 18.5f, u), Pt(19.5f, 6f, u) });
                        g.DrawLine(thin, Pt(4f, 11.2f, u), Pt(20f, 11.2f, u));
                        g.DrawLine(thin, Pt(4.5f, 14.6f, u), Pt(19.5f, 14.6f, u));
                        break;

                    case "hangul":
                        // 한/영 바꾸기 양방향 화살표
                        g.DrawLine(p, Pt(5f, 8.5f, u), Pt(18.5f, 8.5f, u));
                        g.DrawLines(p, new PointF[] { Pt(15.2f, 5.2f, u), Pt(18.8f, 8.5f, u), Pt(15.2f, 11.8f, u) });
                        g.DrawLine(p, Pt(19f, 15.5f, u), Pt(5.5f, 15.5f, u));
                        g.DrawLines(p, new PointF[] { Pt(8.8f, 12.2f, u), Pt(5.2f, 15.5f, u), Pt(8.8f, 18.8f, u) });
                        break;

                    case "symbol":
                        // 특수기호 4종 모음(★ · ◆ · + · ○)
                        DrawSparkle(g, br, 8f * u, 8f * u, 3.2f * u);
                        g.DrawPolygon(thin, new PointF[] { Pt(16.5f, 5.2f, u), Pt(19.3f, 8f, u), Pt(16.5f, 10.8f, u), Pt(13.7f, 8f, u) });
                        g.DrawLine(p, Pt(5.5f, 16.5f, u), Pt(10.5f, 16.5f, u));
                        g.DrawLine(p, Pt(8f, 14f, u), Pt(8f, 19f, u));
                        g.DrawEllipse(thin, 13.8f * u, 13.8f * u, 5.4f * u, 5.4f * u);
                        break;

                    case "power":
                        // 전원 버튼(컴퓨터 끄기 예약)
                        g.DrawArc(p, 4.8f * u, 5.2f * u, 14.4f * u, 14.4f * u, -55, 290);
                        g.DrawLine(p, Pt(12f, 3.5f, u), Pt(12f, 11.5f, u));
                        break;

                    case "sum":
                        // 합계 검산 Σ
                        g.DrawLines(p, new PointF[] { Pt(18f, 5.5f, u), Pt(6.5f, 5.5f, u), Pt(13.5f, 12f, u), Pt(6.5f, 18.5f, u), Pt(18f, 18.5f, u) });
                        break;

                    case "keepawake":
                        // 화면 꺼짐 방지(모니터 + 켜진 빛)
                        DrawRoundRect(g, p, 3.5f * u, 5f * u, 17f * u, 11.5f * u, 2f * u);
                        g.DrawLine(p, Pt(8.5f, 19.5f, u), Pt(15.5f, 19.5f, u));
                        g.DrawLine(thin, Pt(12f, 16.5f, u), Pt(12f, 19.5f, u));
                        DrawSparkle(g, br, 12f * u, 10.7f * u, 3.2f * u);
                        break;

                    case "keeprun":
                        // 꺼진 프로그램 다시 켜기(순환 화살표 + 점)
                        g.DrawArc(p, 4f * u, 4f * u, 16f * u, 16f * u, 25, 300);
                        g.DrawLines(p, new PointF[] { Pt(16.5f, 4.5f, u), Pt(19.5f, 7.2f, u), Pt(15.8f, 8.5f, u) });
                        g.FillEllipse(br, 10.2f * u, 10.2f * u, 3.6f * u, 3.6f * u);
                        break;

                    case "morning":
                        // 아침 시작 묶음(떠오르는 해 + 수평선)
                        g.DrawLine(p, Pt(3.5f, 17.5f, u), Pt(20.5f, 17.5f, u));
                        g.DrawArc(p, 7f * u, 11f * u, 10f * u, 10f * u, 180, 180);
                        g.DrawLine(thin, Pt(12f, 5.5f, u), Pt(12f, 8.2f, u));
                        g.DrawLine(thin, Pt(6.2f, 8.2f, u), Pt(8f, 10f, u));
                        g.DrawLine(thin, Pt(17.8f, 8.2f, u), Pt(16f, 10f, u));
                        break;

                    case "backup":
                        // 백업 · 되돌리기(보관함 + 화살표)
                        DrawRoundRect(g, p, 4f * u, 5f * u, 16f * u, 14f * u, 2.5f * u);
                        g.DrawLine(thin, Pt(4f, 9.5f, u), Pt(20f, 9.5f, u));
                        g.DrawArc(thin, 8.5f * u, 11.2f * u, 7f * u, 5.5f * u, 0, 240);
                        break;

                    case "all":
                        // 모두 보기(2x2 격자)
                        DrawRoundRect(g, p, 4.2f * u, 4.2f * u, 6.4f * u, 6.4f * u, 1.5f * u);
                        DrawRoundRect(g, p, 13.4f * u, 4.2f * u, 6.4f * u, 6.4f * u, 1.5f * u);
                        DrawRoundRect(g, p, 4.2f * u, 13.4f * u, 6.4f * u, 6.4f * u, 1.5f * u);
                        DrawRoundRect(g, p, 13.4f * u, 13.4f * u, 6.4f * u, 6.4f * u, 1.5f * u);
                        break;

                    case "pick":
                        // 카드 고르기(슬라이더 조절 3줄)
                        g.DrawLine(thin, Pt(4.5f, 7.5f, u), Pt(19.5f, 7.5f, u));
                        g.DrawLine(thin, Pt(4.5f, 12f, u), Pt(19.5f, 12f, u));
                        g.DrawLine(thin, Pt(4.5f, 16.5f, u), Pt(19.5f, 16.5f, u));
                        g.FillEllipse(br, 7.5f * u, 5.7f * u, 3.6f * u, 3.6f * u);
                        g.FillEllipse(br, 13.5f * u, 10.2f * u, 3.6f * u, 3.6f * u);
                        g.FillEllipse(br, 9.5f * u, 14.7f * u, 3.6f * u, 3.6f * u);
                        break;

                    case "search":
                        g.DrawEllipse(p, 4.5f * u, 4.5f * u, 11.5f * u, 11.5f * u);
                        g.DrawLine(p, Pt(14.5f, 14.5f, u), Pt(19.8f, 19.8f, u));
                        break;

                    default: // "start"
                        DrawSparkle(g, br, 12f * u, 12f * u, 7.5f * u);
                        break;
                }
            }
            g.Restore(st);
        }

        static PointF Pt(float x, float y, float u) { return new PointF(x * u, y * u); }

        static void DrawRoundRect(Graphics g, Pen pen, float x, float y, float w, float h, float r)
        {
            using (GraphicsPath gp = PhoneUi.Look.Round(new RectangleF(x, y, w, h), r)) g.DrawPath(pen, gp);
        }

        static void DrawSparkle(Graphics g, Brush br, float cx, float cy, float r)
        {
            float m = r * 0.28f;
            g.FillPolygon(br, new PointF[] {
                new PointF(cx, cy - r), new PointF(cx + m, cy - m),
                new PointF(cx + r, cy), new PointF(cx + m, cy + m),
                new PointF(cx, cy + r), new PointF(cx - m, cy + m),
                new PointF(cx - r, cy), new PointF(cx - m, cy - m)
            });
        }
    }
}
