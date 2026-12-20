// 버전은 여기 한 곳에서만 정해요(설치판·공유판이 같은 번호). 새 판: 아래 두 줄을 올리고 척척 폴더의 CHANGELOG.md 맨 위에 같은 번호로 적기.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion(CheokCheok.AppVersion.Number + ".0")]
[assembly: System.Reflection.AssemblyFileVersion(CheokCheok.AppVersion.Number + ".0")]
[assembly: System.Reflection.AssemblyInformationalVersion(CheokCheok.AppVersion.Number + " (" + CheokCheok.AppVersion.Date + ")")]

namespace CheokCheok
{
    internal static class AppVersion
    {
        internal const string Number = "1.42.2";
        internal const string Date = "2026-12-20";
        internal const string Label = "v" + Number + " (" + Date + ")";
        internal const string MenuText = "바뀐 내용";
    }

    // '바뀐 내용' 창: exe 안에 넣어 둔 CHANGELOG.md 를 읽기 좋게 보여 줘요(파일이 따로 없어도 돼요).
    internal sealed class ChangeLogForm : Form
    {
        internal static string Body()
        {
            using (Stream s = typeof(ChangeLogForm).Assembly.GetManifestResourceStream("CHANGELOG.md"))
            using (var r = new StreamReader(s))
                return string.Join("\r\n", r.ReadToEnd().Replace("\r", "").Split('\n').Where(l => !l.StartsWith("# "))
                    .Select(l => l.StartsWith("## ") ? "■ " + l.Substring(3) : l.StartsWith("### ") ? "  [" + l.Substring(4) + "]"
                        : l.StartsWith("- ") ? "    · " + l.Substring(2) : l).ToArray()).Trim();
        }

        ChangeLogForm()
        {
            float z = Theme.Zoom;
            Text = "척척 도우미 · " + AppVersion.MenuText + " · 지금 " + AppVersion.Label;
            Font = Theme.Font(10f * z); BackColor = Theme.Back; ForeColor = Theme.Ink;
            StartPosition = FormStartPosition.CenterScreen; ShowInTaskbar = false; MinimizeBox = false; KeyPreview = true;
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min((int)(640 * z), wa.Width - 40), Math.Min((int)(600 * z), wa.Height - 80));
            Padding = new Padding(14);
            var text = new TextBox { Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None, BackColor = Theme.Panel, ForeColor = Theme.Ink, Text = Body(), AccessibleName = AppVersion.MenuText };
            Controls.Add(text);
            Shown += delegate { text.Select(0, 0); };
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        static ChangeLogForm open;
        // 설정 창 위에서는 대화 창으로, 아니면 하나만 따로 띄움(기능 찾기 판과 같은 방식)
        internal static void Open(Form modalOwner)
        {
            if (HelpKey.Busy) { Toast.Show("매크로가 도는 동안은 바뀐 내용을 열지 않아요."); return; }
            if (modalOwner != null && !modalOwner.IsDisposed) { using (var f = new ChangeLogForm()) f.ShowDialog(modalOwner); return; }
            if (open == null || open.IsDisposed) { open = new ChangeLogForm(); open.Show(); }
            open.Activate();
        }
    }
}
