// 합계 검산 창(척척 모양). 검사는 SumCheck.cs 의 Checker 가 해요.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using CheokCheok.Hapgye;

namespace CheokCheok
{
    internal sealed class SumCheckForm : Form
    {
        internal const string HowTo = "언제: 엑셀 합계를 내거나 보내기 전에 실수가 없는지 볼 때\n"
            + "어떻게: .xlsx 파일을 이 창에 끌어다 놓거나 [파일 고르기]. 원본은 읽기만 하고, 확인할 칸에 색을 칠한 '검사본'을 옆에 새로 저장해요.";

        [StructLayout(LayoutKind.Sequential)] struct FLASH { public uint Size; public IntPtr Window; public uint Flags, Count, Timeout; }
        [DllImport("user32.dll")] static extern bool FlashWindowEx(ref FLASH f);

        readonly Label summary, memo;
        readonly ListView list;
        readonly Button pick, open, folder, forget;
        string outFile, fileKey;
        bool busy;
        static SumCheckForm current;

        internal static void Open()
        {
            if (current == null || current.IsDisposed) current = new SumCheckForm();
            current.Show(); current.Activate();
        }

        internal SumCheckForm()
        {
            float z = Theme.Zoom;
            Text = "합계 검산"; Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            ClientSize = new Size(760, 520); MinimumSize = new Size(600, 420);
            StartPosition = FormStartPosition.CenterScreen; AllowDrop = true;

            var head = new Label { Text = HowTo, Dock = DockStyle.Top, Height = (int)(66 * z), ForeColor = Theme.Sub, Padding = new Padding(0, 0, 0, 8) };
            summary = new Label { Dock = DockStyle.Top, Height = (int)(52 * z), Font = Theme.Bold(10.5f * z), Text = "아직 검사한 파일이 없어요." };
            memo = new Label { Dock = DockStyle.Top, Height = (int)(24 * z), ForeColor = Theme.Sub, AutoEllipsis = true };
            list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, ShowItemToolTips = true };
            list.Columns.Add("시트", 100); list.Columns.Add("칸", 60); list.Columns.Add("종류", 160); list.Columns.Add("왜", 380);
            list.DoubleClick += delegate { CopyRef(); };

            var bar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = (int)(52 * z), FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Padding = new Padding(0, 12, 0, 0) };
            var close = Ui.SubButton("닫기", new Rectangle(0, 0, 80, 36)); close.Click += delegate { Close(); };
            open = Ui.MainButton("검사본 열기", new Rectangle(0, 0, 120, 36)); open.Click += delegate { Start(outFile, false); };
            folder = Ui.SubButton("폴더 열기", new Rectangle(0, 0, 110, 36)); folder.Click += delegate { Start(outFile, true); };
            forget = Ui.SubButton("기억 지우기", new Rectangle(0, 0, 120, 36)); forget.Click += delegate { Forget(); };
            pick = Ui.SubButton("파일 고르기", new Rectangle(0, 0, 120, 36)); pick.Click += delegate { Pick(); };
            bar.Controls.AddRange(new Control[] { close, open, folder, forget, pick });
            CancelButton = close;

            var tips = new ToolTip { AutoPopDelay = 20000 };
            tips.SetToolTip(pick, "검사할 엑셀(.xlsx)을 골라요. 창에 끌어다 놓아도 돼요.");
            tips.SetToolTip(open, "색을 칠한 검사본을 열어요(Enter). '검사결과' 시트에 이유가 적혀 있어요.");
            tips.SetToolTip(folder, "검사본이 저장된 폴더를 열어요.");
            tips.SetToolTip(forget, "이 파일에서 '정상'으로 기억해 둔 칸을 잊어요. 검사본 '무시' 칸에 O를 적고 저장해 다시 놓으면 기억해요.");
            tips.SetToolTip(list, "줄을 두 번 누르면 '시트!칸'이 복사돼요. 줄에 올리면 이유 전체가 보여요.");
            Disposed += delegate { tips.Dispose(); };

            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16) };
            body.Controls.Add(list); body.Controls.Add(memo); body.Controls.Add(summary); body.Controls.Add(head); body.Controls.Add(bar);
            Controls.Add(body);
            DragEnter += OnEnter; DragDrop += OnDrop;
            list.AllowDrop = true; list.DragEnter += OnEnter; list.DragDrop += OnDrop;
            SetResult(false);
        }

        static void Start(string file, bool showInFolder)
        {
            if (file == null) return;
            try { if (showInFolder) Process.Start("explorer.exe", "/select,\"" + file + "\""); else Process.Start(file); }
            catch (Exception e) { Store.Log("합계 검산 열기 " + e.Message); Toast.Show("열지 못했어요: " + e.Message); }
        }

        void SetResult(bool on)
        {
            open.Enabled = folder.Enabled = on;
            AcceptButton = on ? open : null;
        }

        void OnEnter(object s, DragEventArgs e)
        {
            e.Effect = !busy && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        }
        void OnDrop(object s, DragEventArgs e)
        {
            var files = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (files != null && files.Length > 0) Check(files[0]);
        }
        void Pick()
        {
            using (var d = new OpenFileDialog { Filter = "엑셀 파일 (*.xlsx)|*.xlsx|모든 파일|*.*" })
                if (d.ShowDialog(this) == DialogResult.OK) Check(d.FileName);
        }

        bool Prepare(string path)
        {
            list.Items.Clear(); outFile = null; fileKey = null; memo.Text = ""; forget.Enabled = false; SetResult(false);
            string msg = Checker.ExtMessage(path);
            if (msg == null) return true;
            summary.ForeColor = Theme.Tone(Color.FromArgb(185, 35, 35)); summary.Text = msg;
            return false;
        }

        // 뒤에서 검사해요(창은 안 멈춤)
        internal void Check(string path)
        {
            if (busy || !Prepare(path)) return;
            busy = true; pick.Enabled = false; UseWaitCursor = true;
            summary.ForeColor = Theme.Ink; summary.Text = "검사 중이에요… " + Path.GetFileName(path);
            System.Threading.Tasks.Task.Factory.StartNew(() => Checker.Run(path)).ContinueWith(t =>
            {
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        busy = false; pick.Enabled = true; UseWaitCursor = false;
                        ShowReport(t.Result);
                        if (t.Result.Error == null && ActiveForm != this)
                        {   // 작업 표시줄만 깜빡(초점은 안 가져와요)
                            var f = new FLASH { Window = Handle, Flags = 2 | 12, Count = 5 };
                            f.Size = (uint)Marshal.SizeOf(typeof(FLASH));
                            FlashWindowEx(ref f);
                        }
                    });
                }
                catch (InvalidOperationException) { }   // 검사 중에 창을 닫은 경우
            });
        }

        // 시험용: 기다리지 않고 바로
        internal void CheckNow(string path) { if (Prepare(path)) ShowReport(Checker.Run(path)); }

        void ShowReport(Report r)
        {
            Color red = Theme.Tone(Color.FromArgb(185, 35, 35)), amber = Theme.Tone(Color.FromArgb(170, 110, 0));
            if (r.Error != null) { summary.ForeColor = red; summary.Text = r.Error; return; }
            summary.ForeColor = r.Issues.Count == 0 ? Theme.Tone(Color.FromArgb(30, 120, 60)) : r.Issues.Any(i => i.Level == 1) ? red : amber;
            summary.Text = Checker.Summary(r);
            fileKey = r.FileKey; ShowMemo(r.Ignored, r.Learned);
            if (r.MemoryFailed) memo.Text = "정상 기억 파일을 지금 쓸 수 없어 기억은 그대로 뒀어요. 잠시 뒤 같은 파일을 다시 놓아 주세요.";
            foreach (Issue i in r.Issues)
            {
                var item = new ListViewItem(new[] { i.Sheet, i.Ref, (i.Level == 1 ? "빨강 · " : "노랑 · ") + i.Kind, i.Reason }) { Tag = i };
                item.ToolTipText = i.Reason + (string.IsNullOrEmpty(i.Value) ? "" : "\n칸 안의 값: " + i.Value) + "\n(두 번 누르면 '" + RefOf(i) + "' 복사)";
                list.Items.Add(item);
            }
            outFile = r.Output; SetResult(true);
        }

        void ShowMemo(int ignored, int learned)
        {
            int total = fileKey == null ? 0 : Memory.Count(fileKey);
            forget.Enabled = total > 0;
            string t = ignored > 0 ? "정상으로 표시해 둔 칸 " + ignored + "개는 뺐어요" : "";
            if (learned > 0) t += (t.Length > 0 ? " · " : "") + "이번에 정상으로 기억한 칸 " + learned + "개";
            if (t.Length == 0) t = total > 0 ? "정상으로 기억해 둔 칸 " + total + "개" : "검사본 '무시' 칸에 O를 적고 저장해 다시 놓으면, 그 칸은 다음부터 안 나와요.";
            memo.Text = t;
        }

        void Forget()
        {
            if (fileKey == null) return;
            if (SkinBox.Show(this, "이 파일에서 '정상'으로 기억해 둔 칸을 모두 지울까요?\n(다시 놓으면 전부 다시 나와요)", "기억 지우기",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            int n = Memory.Clear(fileKey);
            if (n < 0) { memo.Text = "정상 기억 파일을 지금 쓸 수 없어 지우지 않았어요. 잠시 뒤 다시 눌러 주세요."; return; }
            ShowMemo(0, 0);
            memo.Text = "정상 기억 " + n + "개를 지웠어요. 파일을 다시 놓으면 전부 다시 검사해요.";
        }

        static string RefOf(Issue i)
        {
            bool plain = System.Text.RegularExpressions.Regex.IsMatch(i.Sheet, @"^[\w가-힣]+$");
            return (plain ? i.Sheet : "'" + i.Sheet.Replace("'", "''") + "'") + "!" + i.Ref;
        }

        void CopyRef()
        {
            if (list.SelectedItems.Count == 0) return;
            string r = RefOf((Issue)list.SelectedItems[0].Tag);
            try { Clipboard.SetText(r); memo.Text = "복사했어요: " + r + " (엑셀 이름 상자나 Ctrl+G에 붙여 넣어요)"; }
            catch (Exception e) { Store.Log("합계 검산 복사 " + e.Message); memo.Text = "복사하지 못했어요. 잠시 뒤 다시 두 번 눌러 주세요."; }
        }
    }
}
