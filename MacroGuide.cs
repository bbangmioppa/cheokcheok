// 매크로 그림 설명서: 매크로를 돌릴 때 단계마다 화면을 찍어 "1. 여기 누르기" 같은 순서 설명을 그림과 함께 한 파일(.html)로 남겨요.
// 켜 두었을 때만 일하고, 매크로 동작은 바꾸지 않아요(누르기 직전에 화면 한 장 찍을 뿐이에요).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class MacroGuide
    {
        internal const string SettingKey = "매크로그림설명서";
        internal const string FolderKey = "매크로그림설명서폴더";
        internal const int MaxShots = 40;      // 한 번에 남기는 최대 장수(파일이 너무 커지지 않게)
        const int MaxWidth = 900;              // 그림 가로 크기(넘으면 줄여요)

        sealed class Shot { internal int No; internal string Text; internal byte[] Jpeg; }

        readonly string name;
        readonly List<Shot> shots = new List<Shot>();
        readonly HashSet<int> seen = new HashSet<int>();
        internal bool Full { get; private set; }

        internal MacroGuide(string macroName) { name = macroName ?? ""; }
        internal int Count { get { return shots.Count; } }

        internal static bool On { get { return Store.GetBool(SettingKey, false); } }

        internal static string Folder()
        {
            string d = Store.Get(FolderKey, "");
            return d.Trim().Length > 0 ? d : Path.Combine(Store.Dir, "그림설명서");
        }

        // 설명서에 넣을 만한 동작인가(누름·뗌 같은 짝 동작은 한 번만, 이동은 뺌)
        internal static bool Worth(MacroStep s)
        {
            if (s.Act == "wait") return false;
            if (s.Text != null || s.IsChord || s.IsClick || s.Act == "word" || s.Act == "img") return true;
            if (s.IsKey) return !s.Up;
            return s.Act == "ldown" || s.Act == "rdown" || s.Act == "mdown" || s.Act == "wheel";
        }

        internal static string Sentence(MacroStep s)
        {
            if (s.Text != null) { string t = s.Phrase >= 0 ? "저장해 둔 문장" : s.Text.Replace("\r", " ").Replace("\n", " "); if (t.Length > 40) t = t.Substring(0, 40) + "…"; return "글자 넣기: " + t; }
            if (s.Act == "word") return "‘" + s.Word + "’ 글자가 보이면 그 글자를 누르기";
            if (s.Act == "img") return "그림 ‘" + s.Word + "’이(가) 보이면 그곳을 누르기";
            if (s.IsChord) return "키 누르기: " + s.DescribeAction();
            if (s.IsClick) return s.IsDoubleClick ? "여기 두 번 누르기" + (s.IsRightClick ? "(오른쪽)" : "") : s.IsRightClick ? "여기 오른쪽 누르기" : s.Act == "mclick" ? "여기 가운데 누르기" : "여기 누르기";
            if (s.IsKey) return "키 누르기: " + s.DescribeAction().Replace(" 누름", "");
            if (s.Act == "ldown") return "여기 누르기";
            if (s.Act == "rdown") return "여기 오른쪽 누르기";
            if (s.Act == "mdown") return "여기 가운데 누르기";
            if (s.Act == "wheel") return s.Data > 0 ? "마우스 휠 위로 돌리기" : "마우스 휠 아래로 돌리기";
            return s.DescribeAction();
        }

        // 동작 직전 화면 한 장. 첫 바퀴만(같은 동작 번호는 한 번만) 찍어요. 실패해도 매크로에는 영향 없게 조용히 넘어가요.
        internal void Add(int index, MacroStep step)
        {
            if (Full || !Worth(step) || !seen.Add(index)) return;
            if (shots.Count >= MaxShots) { Full = true; return; }
            try
            {
                bool pointed = step.IsClick || step.Act == "ldown" || step.Act == "rdown" || step.Act == "mdown";
                Point at = pointed ? (step.AtCursor ? Cursor.Position : new Point(step.X, step.Y)) : Point.Empty;
                shots.Add(new Shot { No = shots.Count + 1, Text = Sentence(step), Jpeg = Capture(pointed ? at : (Point?)null, shots.Count + 1) });
            }
            catch (Exception e) { Store.Log("그림 설명서 화면 찍기 실패: " + e.Message); }
        }

        static byte[] Capture(Point? at, int number)
        {
            Screen screen = at != null ? Screen.FromPoint(at.Value) : Screen.PrimaryScreen;
            Rectangle b = screen.Bounds;
            using (var full = new Bitmap(b.Width, b.Height))
            {
                using (Graphics g = Graphics.FromImage(full))
                {
                    g.CopyFromScreen(b.Location, Point.Empty, b.Size);
                    if (at != null)
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        int r = Math.Max(18, b.Width / 70), x = at.Value.X - b.Left, y = at.Value.Y - b.Top;
                        using (var pen = new Pen(Color.FromArgb(230, 40, 40), Math.Max(3, r / 5)))
                        using (var back = new SolidBrush(Color.FromArgb(230, 40, 40)))
                        using (var font = new Font("Malgun Gothic", Math.Max(11, r * 2 / 3), FontStyle.Bold, GraphicsUnit.Pixel))
                        using (var white = new SolidBrush(Color.White))
                        {
                            g.DrawEllipse(pen, x - r, y - r, r * 2, r * 2);
                            int bw = r + 4;
                            var badge = new Rectangle(x + r - 2, y - r - bw + 2, bw, bw);
                            g.FillEllipse(back, badge);
                            var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                            g.DrawString(number.ToString(), font, white, badge, fmt);
                        }
                    }
                }
                int w = Math.Min(MaxWidth, full.Width), h = (int)((long)full.Height * w / full.Width);
                using (var small = new Bitmap(w, h))
                using (var ms = new MemoryStream())
                {
                    using (Graphics g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(full, 0, 0, w, h); }
                    ImageCodecInfo jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);
                    using (var p = new EncoderParameters(1))
                    {
                        p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 72L);
                        small.Save(ms, jpeg, p);
                    }
                    return ms.ToArray();
                }
            }
        }

        internal string Html()
        {
            var sb = new StringBuilder();
            string title = WebUtility.HtmlEncode(name.Length > 0 ? name : "매크로");
            sb.Append("<!DOCTYPE html><html lang=\"ko\"><head><meta charset=\"utf-8\"><title>").Append(title).Append(" · 그림 설명서</title>")
              .Append("<style>body{font-family:'Malgun Gothic',sans-serif;max-width:960px;margin:24px auto;padding:0 16px;color:#222;background:#fafafa}")
              .Append("h1{font-size:24px}.step{background:#fff;border:1px solid #ddd;border-radius:8px;margin:18px 0;padding:14px}")
              .Append(".step h2{font-size:18px;margin:0 0 10px}.step img{max-width:100%;border:1px solid #ccc;border-radius:4px}")
              .Append(".note{color:#666;font-size:13px}</style></head><body>");
            sb.Append("<h1>").Append(title).Append(" · 그림 설명서</h1>");
            sb.Append("<p class=\"note\">만든 때 ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm")).Append(" · 척척 도우미 · 빨간 동그라미가 누르는 자리예요. 화면이 그대로 찍혀 있으니 남에게 주기 전에 훑어보세요.</p>");
            foreach (Shot s in shots)
            {
                sb.Append("<div class=\"step\"><h2>").Append(s.No).Append(". ").Append(WebUtility.HtmlEncode(s.Text)).Append("</h2>")
                  .Append("<img alt=\"").Append(s.No).Append("번 화면\" src=\"data:image/jpeg;base64,").Append(Convert.ToBase64String(s.Jpeg)).Append("\"></div>");
            }
            if (Full) sb.Append("<p class=\"note\">그림은 ").Append(MaxShots).Append("장까지만 남겨요.</p>");
            sb.Append("</body></html>");
            return sb.ToString();
        }

        static string SafeName(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
            s = s.Trim();
            return s.Length == 0 ? "매크로" : (s.Length > 40 ? s.Substring(0, 40) : s);
        }

        // 저장하고 파일 경로를 돌려줘요(찍은 게 없거나 저장 실패면 null)
        internal string Save(string folder)
        {
            if (shots.Count == 0) return null;
            try
            {
                Directory.CreateDirectory(folder);
                string file = Path.Combine(folder, SafeName(name) + "_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".html");
                File.WriteAllText(file, Html(), new UTF8Encoding(true));
                return file;
            }
            catch (Exception e) { Store.Log("그림 설명서 저장 실패: " + e.Message); return null; }
        }
    }
}
