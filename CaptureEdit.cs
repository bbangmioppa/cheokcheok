// 캡처 뒤 편집 창(빨간 네모·화살표·번호) 과 '3초 뒤 찍기'.
// 편집 창이 뜨기 전에 원본은 이미 예전처럼 복사·저장돼 있어요. 편집한 그림은 [복사] [저장]을 눌렀을 때만 따로 나가요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class CaptureEditForm : Form
    {
        internal const string HowTo = "언제: 찍은 사진에서 '여기를 보세요'를 표시해 보낼 때\n"
            + "어떻게: 네모·화살표는 끌고, 번호는 누르면 1, 2, 3… 이 찍혀요. Ctrl+Z 되돌리기 · Ctrl+C 복사 · Ctrl+S 저장 · Esc 닫기.";
        internal static Func<bool> MacroBusy;   // 매크로 녹화·실행 중에는 창을 안 띄워요(다음 클릭이 어긋나지 않게)
        internal static bool Wanted { get { return Store.GetBool("캡처뒤편집", true) && (MacroBusy == null || !MacroBusy()); } }
        internal enum Tool { Box, Arrow, Number }
        struct Mark { public Tool Tool; public Point A, B; }

        readonly Bitmap image;
        readonly List<Mark> marks = new List<Mark>();
        readonly Panel canvas;
        readonly Label status;
        readonly Button[] tools = new Button[3];
        Tool tool = Tool.Box;
        Mark pending; bool dragging, unsaved;

        // 그림은 이 창이 갖고 닫힐 때 치워요
        internal CaptureEditForm(Bitmap source, string done)
        {
            image = source;
            float z = Theme.Zoom;
            Text = "캡처 편집"; Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            StartPosition = FormStartPosition.CenterScreen; KeyPreview = true;

            var tips = new ToolTip { AutoPopDelay = 20000 };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = (int)(52 * z), WrapContents = false, Padding = new Padding(8, 8, 8, 4) };
            string[] names = { "네모", "화살표", "번호" };
            string[] hints = { "둘러싸고 싶은 곳을 끌면 빨간 네모가 생겨요.", "시작한 곳에서 가리킬 곳까지 끌어요.", "누르는 곳마다 1, 2, 3… 동그라미 번호가 찍혀요. 설명 순서를 보여 줄 때." };
            for (int i = 0; i < 3; i++)
            {
                Tool t = (Tool)i;
                tools[i] = Ui.SubButton(names[i], new Rectangle(0, 0, 80, 36));
                tools[i].Click += delegate { Pick(t); };
                tips.SetToolTip(tools[i], hints[i]);
                bar.Controls.Add(tools[i]);
            }
            bar.Controls.Add(Button("되돌리기", 110, false, Undo, tips, "마지막에 표시한 것 하나를 지워요(Ctrl+Z)."));
            bar.Controls.Add(Button("복사", 80, true, () => CopyEdited(), tips, "표시한 그림을 복사해요. 붙일 곳에서 Ctrl+V(Ctrl+C)."));
            var save = Button("저장", 80, false, () => SaveEdited(), tips, "표시한 그림을 캡처 폴더에 '_표시' 파일로 새로 저장해요. 원본은 그대로(Ctrl+S).");
            Soft.Set((Button)save, PhoneUi.Kind.Normal, "save");   // 강조 단추는 창마다 하나(복사)
            bar.Controls.Add(save);
            var close = Button("닫기", 70, false, Close, tips, "창을 닫아요(Esc). 처음 찍은 원본은 이미 복사돼 있어요.");
            bar.Controls.Add(close);

            status = new Label { Dock = DockStyle.Bottom, Height = (int)(46 * z), ForeColor = Theme.Sub, Padding = new Padding(10, 4, 10, 4), AutoEllipsis = true, Text = done };
            tips.SetToolTip(status, HowTo);
            canvas = new CanvasPanel { Dock = DockStyle.Fill, Cursor = Cursors.Cross };
            canvas.Paint += delegate(object s, PaintEventArgs e) { PaintCanvas(e.Graphics); };
            canvas.Resize += delegate { canvas.Invalidate(); };
            canvas.MouseDown += delegate(object s, MouseEventArgs e) { Down(e); };
            canvas.MouseMove += delegate(object s, MouseEventArgs e) { Move_(e.Location); };
            canvas.MouseUp += delegate(object s, MouseEventArgs e) { Up(e); };
            Controls.Add(canvas); Controls.Add(bar); Controls.Add(status);
            Disposed += delegate { tips.Dispose(); image.Dispose(); };

            Rectangle wa = Screen.FromPoint(Cursor.Position).WorkingArea;
            int minW = Math.Min(wa.Width, (int)(680 * z)), minH = Math.Min(wa.Height, (int)(380 * z));
            MinimumSize = new Size(minW, minH);
            ClientSize = new Size(Math.Max(minW, Math.Min(wa.Width * 85 / 100, image.Width + 24)),
                Math.Max(minH, Math.Min(wa.Height * 85 / 100, image.Height + bar.Height + status.Height + 24)));
            Pick(Tool.Box);
        }

        sealed class CanvasPanel : Panel { public CanvasPanel() { DoubleBuffered = true; ResizeRedraw = true; } }

        static Button Button(string text, int width, bool primary, Action click, ToolTip tips, string hint)
        {
            var b = primary ? Ui.MainButton(text, new Rectangle(0, 0, width, 36)) : Ui.SubButton(text, new Rectangle(0, 0, width, 36));
            b.Click += delegate { click(); };
            tips.SetToolTip(b, hint);
            return b;
        }

        internal void Pick(Tool t)
        {
            tool = t;
            for (int i = 0; i < 3; i++) Soft.Set(tools[i], i == (int)t ? PhoneUi.Kind.On : PhoneUi.Kind.Normal, "");
        }

        // 그림이 그려지는 자리(작은 창이면 줄여서, 키우지는 않음)
        internal Rectangle View()
        {
            float scale = Math.Min(1f, Math.Min((canvas.ClientSize.Width - 16f) / image.Width, (canvas.ClientSize.Height - 16f) / image.Height));
            if (scale <= 0) scale = 0.01f;
            int w = Math.Max(1, (int)(image.Width * scale)), h = Math.Max(1, (int)(image.Height * scale));
            return new Rectangle((canvas.ClientSize.Width - w) / 2, (canvas.ClientSize.Height - h) / 2, w, h);
        }
        Point ToImage(Point p)
        {
            Rectangle v = View();
            return new Point(Math.Max(0, Math.Min(image.Width - 1, (int)Math.Round((p.X - v.X) * (double)image.Width / v.Width))),
                Math.Max(0, Math.Min(image.Height - 1, (int)Math.Round((p.Y - v.Y) * (double)image.Height / v.Height))));
        }

        void Down(MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !View().Contains(e.Location)) return;
            Point p = ToImage(e.Location);
            if (tool == Tool.Number) { Add(Tool.Number, p, p); return; }
            pending = new Mark { Tool = tool, A = p, B = p }; dragging = true;
        }
        void Move_(Point at) { if (dragging) { pending.B = ToImage(at); canvas.Invalidate(); } }
        void Up(MouseEventArgs e)
        {
            if (!dragging || e.Button != MouseButtons.Left) return;
            dragging = false;
            pending.B = ToImage(e.Location);
            if (Math.Abs(pending.B.X - pending.A.X) + Math.Abs(pending.B.Y - pending.A.Y) >= 6) Add(pending.Tool, pending.A, pending.B);
            else canvas.Invalidate();
        }

        // 좌표는 원본 그림 기준
        internal void Add(Tool t, Point a, Point b)
        {
            marks.Add(new Mark { Tool = t, A = a, B = b });
            unsaved = true; canvas.Invalidate();
        }

        internal void Undo()
        {
            if (marks.Count == 0) return;
            marks.RemoveAt(marks.Count - 1);
            unsaved = marks.Count > 0; canvas.Invalidate();
        }

        static void Draw(Graphics g, Mark m)
        {
            if (m.Tool == Tool.Number) return;
            using (var halo = new Pen(Color.White, 7) { LineJoin = LineJoin.Round })
            using (var red = new Pen(Color.FromArgb(224, 36, 36), 4) { LineJoin = LineJoin.Round })
            {
                if (m.Tool == Tool.Box)
                {
                    var r = Rectangle.FromLTRB(Math.Min(m.A.X, m.B.X), Math.Min(m.A.Y, m.B.Y), Math.Max(m.A.X, m.B.X), Math.Max(m.A.Y, m.B.Y));
                    g.DrawRectangle(halo, r); g.DrawRectangle(red, r);
                }
                else
                {
                    using (var tip = new AdjustableArrowCap(4, 4))
                    using (var tipHalo = new AdjustableArrowCap(3, 3))
                    {
                        halo.CustomEndCap = tipHalo; red.CustomEndCap = tip;
                        g.DrawLine(halo, m.A, m.B); g.DrawLine(red, m.A, m.B);
                    }
                }
            }
        }

        // 표시를 원본 좌표에 그려요(화면 보기와 내보내기가 같은 함수)
        void DrawMarks(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var numbers = new NumberStamps();
            foreach (Mark m in marks) { if (m.Tool == Tool.Number) numbers.Add(m.A); else Draw(g, m); }
            if (dragging) Draw(g, pending);
            numbers.Draw(g);
        }

        void PaintCanvas(Graphics g)
        {
            Rectangle v = View();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(image, v);
            var state = g.Save();
            g.SetClip(v);
            g.TranslateTransform(v.X, v.Y);
            g.ScaleTransform(v.Width / (float)image.Width, v.Height / (float)image.Height);
            DrawMarks(g);
            g.Restore(state);
        }

        internal Bitmap Render()
        {
            var result = new Bitmap(image.Width, image.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(result))
            {
                g.DrawImage(image, new Rectangle(0, 0, image.Width, image.Height));
                DrawMarks(g);
            }
            return result;
        }

        internal bool CopyEdited()
        {
            using (Bitmap b = Render())
            {
                bool ok = CaptureForm.Copy(b);
                if (ok) { unsaved = false; status.Text = "복사했어요. 붙일 곳에서 Ctrl+V 하세요."; Toast.Done("복사했어요"); }
                else status.Text = "복사하지 못했어요. 잠시 뒤 [복사]를 다시 눌러 주세요.";
                return ok;
            }
        }

        internal string SaveEdited()
        {
            using (Bitmap b = Render())
            {
                string file = CaptureForm.SaveFile(b, "_표시");
                if (file != null) { unsaved = false; status.Text = "저장했어요: " + file; Toast.Done("저장했어요"); }
                else status.Text = "저장하지 못했어요. 설정의 '저장할 폴더'를 확인해 주세요.";
                return file;
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyData == (Keys.Control | Keys.Z)) Undo();
            else if (e.KeyData == (Keys.Control | Keys.C)) CopyEdited();
            else if (e.KeyData == (Keys.Control | Keys.S)) SaveEdited();
            else if (e.KeyData == Keys.Escape) Close();
            else { base.OnKeyDown(e); return; }
            e.Handled = e.SuppressKeyPress = true;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing && unsaved &&
                SkinBox.Show(this, "표시한 그림을 아직 복사·저장하지 않았어요.\n표시를 지우고 닫을까요?", "캡처 편집",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                e.Cancel = true;
            base.OnFormClosing(e);
        }
    }

    // 3초 뒤 찍기: 화면 위쪽 가장자리에 3·2·1 만 보여 주고(초점을 안 가져가서 열어 둔 메뉴가 안 닫힘) 표시를 치운 뒤 찍어요.
    internal sealed class DelayShot : Form
    {
        internal const int Seconds = 3;
        static DelayShot current;
        readonly Timer timer = new Timer { Interval = 1000 };
        readonly Action shoot;
        internal int Left_ = Seconds;

        internal static DelayShot Current { get { return current != null && !current.IsDisposed ? current : null; } }

        // 세는 중에 한 번 더 부르면 취소
        internal static bool Toggle(Action shoot)
        {
            if (Current != null) { Current.Close(); return false; }
            current = new DelayShot(shoot);
            current.Show(); current.timer.Start();
            return true;
        }

        DelayShot(Action shoot)
        {
            this.shoot = shoot;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual; BackColor = Theme.Header;
            Size = new Size(176, 52);
            Rectangle screen = Screen.FromPoint(Cursor.Position).Bounds;
            Location = new Point(screen.X + (screen.Width - Width) / 2, screen.Y);
            timer.Tick += delegate { Step(); };
            Disposed += delegate { timer.Dispose(); };
        }

        internal void Step()
        {
            if (--Left_ > 0) { Invalidate(); return; }
            timer.Stop(); Close();
            // 표시가 화면에서 다 사라진 뒤 찍어요
            var go = new Timer { Interval = 150 };
            go.Tick += delegate { go.Stop(); go.Dispose(); shoot(); };
            go.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE | 0x20 /* 클릭 통과 */ | 0x80000 /* layered */;
                return cp;
            }
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Opacity = 0.92; }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var line = new SolidBrush(Theme.Accent)) e.Graphics.FillRectangle(line, 0, Height - 4, Width, 4);
            using (Font big = Theme.Bold(20f))
            using (Font small = Theme.Font(9f))
            {
                TextRenderer.DrawText(e.Graphics, Left_.ToString(), big, new Rectangle(6, 0, 46, Height - 4), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                TextRenderer.DrawText(e.Graphics, "초 뒤 찍어요", small, new Rectangle(52, 0, Width - 56, Height - 4), Color.White, TextFormatFlags.VerticalCenter);
            }
        }
    }
}
