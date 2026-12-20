// 2026-12-20 서식 떼고 붙여넣기: 웹·엑셀·메일에서 복사한 글의 글꼴·색·표 서식을 떼고 '순수 글자'만 붙여요.
// 복사함에서 유니코드 글자 형식만 꺼내고 HTML·RTF 형식은 쓰지 않아요. 개인 정보·파일·인터넷을 쓰지 않고, 설정은 척척 설정 파일(Store)에만 남겨요.
using System;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace CheokCheok
{
    internal static class PasteClean
    {
        internal const string TidyKey = "서식떼기.줄바꿈정리";
        internal const string HowTo = "웹·엑셀·메일에서 복사한 글의 글꼴·색·표 서식을 떼고 글자만 붙여요. 글을 복사한 뒤 붙일 곳을 눌러 커서를 두고 단축키를 누르세요(또는 '서식 떼고 붙여넣기 창'의 [붙여넣기]).\n'줄바꿈 정리'를 켜면 빈 줄 여러 개가 빈 줄 하나로 줄고 줄 끝 공백이 지워져요. 끄면 줄바꿈을 그대로 둬요. 붙인 뒤 원래 복사했던 글은 '문장 넣은 뒤 원래 복사한 글자 되살리기' 설정을 따라 되돌려요(글자만 되살려요).";

        // 설정 파일이 없어도(처음 켠 때도) 기본은 '켜짐'
        internal static Func<string> Reader;      // 시험용: 복사함 읽기를 가짜로
        internal static Action<string> Sink;      // 시험용: 진짜 Ctrl+V 대신 받은 글을 기록
        internal static bool Tidy { get { return Store.GetBool(TidyKey, true); } }

        // 줄바꿈 정리: 줄 끝 공백 지우기 + 빈 줄 여러 개 → 하나 + 맨 앞뒤 빈 줄 지우기. 줄바꿈은 윈도우 방식(\r\n)으로 맞춰요.
        internal static string TidyLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return text ?? "";
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var sb = new StringBuilder();
            bool blank = false, any = false;
            foreach (string raw in lines)
            {
                string line = raw.TrimEnd(' ', '\t', ' ', '　');
                if (line.Length == 0) { blank = any; continue; }   // 맨 앞 빈 줄은 건너뛰고, 중간 빈 줄은 기억만 해요
                if (any) sb.Append(blank ? "\r\n\r\n" : "\r\n");
                sb.Append(line);
                blank = false; any = true;
            }
            return sb.ToString();
        }

        // 복사함 안의 여러 형식 중 유니코드 글자만 꺼내요. HTML·RTF·그림 형식은 보지 않아요. 글자 형식이 없으면 null.
        internal static string PlainOf(IDataObject data)
        {
            if (data == null) return null;
            try
            {
                if (!data.GetDataPresent(DataFormats.UnicodeText, false)) return null;
                return data.GetData(DataFormats.UnicodeText, false) as string;
            }
            catch { return null; }
        }

        internal static string Prepare(string raw, bool tidy)
        {
            if (raw == null) return "";
            return tidy ? TidyLines(raw) : raw;
        }

        // 복사함을 읽어요(다른 프로그램이 쓰는 중이면 잠깐 다시 해 봐요). 글자가 없으면 null.
        internal static string ReadClipboard()
        {
            for (int i = 0; i < 5; i++)
            {
                try { return PlainOf(Clipboard.GetDataObject()); }
                catch { System.Threading.Thread.Sleep(40); }
            }
            return null;
        }

        // 단축키·[붙여넣기] 공통: 지금 활성 창(=사용자의 입력 창)에 그대로 붙여요. 이 함수는 창을 옮기거나 열지 않아요.
        internal static bool Run()
        {
            if (!FeatureSwitch.On("text")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return false; }
            string raw = (Reader != null ? Reader() : ReadClipboard());
            string text = Prepare(raw, Tidy);
            if (string.IsNullOrEmpty(text)) { Toast.Show("붙일 글자가 없어요. 글을 먼저 복사해 주세요(그림·파일은 붙이지 못해요)."); return false; }
            if (Sink != null) Sink(text); else Typer.Paste(text);
            return true;
        }
    }

    // 눌러도 쓰던 창에서 커서가 옮겨 가지 않는 '작은 도우미 창'(활성화되지 않는 창)
    internal sealed class PasteCleanForm : WorkToolForm
    {
        static PasteCleanForm current;
        readonly TextBox preview;
        readonly CheckBox tidy;

        internal static void Open()
        {
            if (current == null || current.IsDisposed)
            {
                current = new PasteCleanForm();
                current.Show();
            }
            else current.Show();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x08000000 | 0x00000080;   // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return cp;
            }
        }

        internal PasteCleanForm() : base("서식 떼고 붙여넣기", 400)
        {
            TopMost = true;
            string key = Hotkeys.Show(Hotkeys.ById("paste_plain"));
            var guide = new Label { Text = "웹·엑셀·메일에서 복사한 글을 글꼴·색·표 서식 없이 글자만 붙여요.\n① 글을 복사 ② 붙일 곳을 눌러 커서 두기 ③ 단축키 " + key + " 또는 [붙여넣기]\n이 창은 눌러도 쓰던 창에서 커서가 안 바뀌어요.", Height = 90 };
            AddField("쓰는 법", guide, 96);
            tidy = new CheckBox { Text = "줄바꿈 정리", Checked = PasteClean.Tidy, AutoSize = false, Height = 26 };
            tidy.CheckedChanged += delegate { Store.SetBool(PasteClean.TidyKey, tidy.Checked); Refresh2(); };
            AddField("줄바꿈", tidy, 30);
            var meaning = new Label { Text = "켜면: 빈 줄 여러 개는 한 줄로, 줄 끝 공백은 지워요.\n끄면: 줄바꿈을 그대로 둬요.", Height = 44 };
            AddField("뜻", meaning, 48);
            preview = new TextBox { Multiline = true, ReadOnly = true, ShortcutsEnabled = false, Height = 90, ScrollBars = ScrollBars.Vertical };
            AddField("붙을 글자", preview, 96);
            AddAction("붙여넣기", 104, delegate
            {
                result.Text = PasteClean.Run() ? "붙였어요. 서식은 빠지고 글자만 들어가요." : "붙일 글자가 없어요.";
            }, true);
            AddAction("미리 보기", 104, Refresh2, false);
            result.Text = "글을 복사한 뒤 [미리 보기]로 붙을 글자를 확인해요.";
        }

        void Refresh2()
        {
            string raw = PasteClean.ReadClipboard();
            preview.Text = raw == null ? "" : PasteClean.Prepare(raw, tidy.Checked);
            result.Text = raw == null ? "복사함에 글자가 없어요." : "붙을 글자를 보여 드렸어요.";
        }
    }
}
