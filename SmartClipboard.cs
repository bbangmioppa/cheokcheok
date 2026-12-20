using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using Com = System.Runtime.InteropServices.ComTypes;

namespace CheokCheok
{
    internal enum SmartClipKind { Text, Link, Image, Hidden }

    internal sealed class SmartClip
    {
        internal readonly SmartClipKind Kind;
        internal readonly string Text, Rtf, Html;
        internal readonly byte[] Picture, Thumbnail;
        internal readonly DateTime At = DateTime.Now;
        // 방금 읽은 사진을 용량 때문에 못 넣었는지 · 줄여서 넣었는지(안내용)
        internal static bool LastTooBig, LastShrunk;
        internal const string TooBig = "용량이 커서 기록 못 함 (사진은 줄여도 4MB가 넘으면 못 넣어요)";
        internal const string Shrunk = "사진이 커서 크기를 줄여 기록했어요.";
        const int PicturePixels = 9000000;          // 4K 화면(3840×2160)까지는 원래 크기
        internal static int PictureBytes = 4000000;  // 시험에서만 바꿔요

        internal SmartClip(string text, string rtf, string html)
        {
            if (Sensitive(text)) { Kind = SmartClipKind.Hidden; return; }
            Text = text;
            Rtf = rtf;
            Html = html;
            Uri uri;
            string address = text.Trim();
            if (address.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) address = "https://" + address;
            Kind = Uri.TryCreate(address, UriKind.Absolute, out uri) &&
                   (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                   ? SmartClipKind.Link : SmartClipKind.Text;
        }

        SmartClip(byte[] picture, byte[] thumbnail) { Kind = SmartClipKind.Image; Picture = picture; Thumbnail = thumbnail; }
        SmartClip() { Kind = SmartClipKind.Hidden; }

        internal static bool Sensitive(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            string value = text.Trim();
            if (Regex.IsMatch(value, @"(?i)(?:pass(?:word|wd)?|pwd|secret|api[ _-]?key|access[ _-]?t\x6fken|\uBE44\uBC00\uBC88\uD638|암호|인증[ _-]?번호|계좌(?:번호)?)\s*[:=：]|-{5}BEGIN [^-]*PRIVATE KEY-{5}|\b(?:Bearer\s+\S+|(?:sk[-_]|gh[pousr]_|AKIA)[A-Za-z0-9_-]{12,}|[0-9]{6,12}:[\w-]{25,})")) return true;
            if (Regex.IsMatch(value, @"(?i)^(?:https?://|www\.)(?:[^/\s]+@|.*[?&#](?:key|code|t\x6fken|signature|sig|auth|pass\x77ord)=[^&\s]+)")) return true;
            if (Regex.IsMatch(value, @"^(?:\d[ -]?){10,19}$")) return true;
            if (value.Length < 6 || !Regex.IsMatch(value, @"^[!-~]+$") || Regex.IsMatch(value, @"^https?://", RegexOptions.IgnoreCase)) return false;
            bool letter = Regex.IsMatch(value, "[A-Za-z]"), digit = Regex.IsMatch(value, "[0-9]");
            bool mixedCase = Regex.IsMatch(value, "[a-z]") && Regex.IsMatch(value, "[A-Z]");
            return letter && digit && (mixedCase || Regex.IsMatch(value, @"[^A-Za-z0-9]")) ||
                   value.Length >= 24 && Regex.IsMatch(value, @"^[A-Za-z0-9_+=/-]+$");
        }

        internal static string Initials(string text)
        {
            const string initials = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
            var result = new StringBuilder(text.Length);
            foreach (char ch in text)
                if (ch >= '가' && ch <= '힣') result.Append(initials[(ch - '가') / 588]);
                else if (!char.IsWhiteSpace(ch)) result.Append(ch);
            return result.ToString();
        }

        internal bool Matches(string query)
        {
            if (query.Length == 0) return true;
            if (Text == null) return false;
            if (Text.IndexOf(query, StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            string initials = Initials(query);
            return initials.Length > 0 && Initials(Text).IndexOf(initials, StringComparison.OrdinalIgnoreCase) >= 0 &&
                   query.Any(ch => ch >= 'ㄱ' && ch <= 'ㅎ');
        }

        internal static SmartClip Read(IDataObject data)
        {
            LastTooBig = LastShrunk = false;
            if (data == null) return null;
            if (data.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing", false)) return null;
            if (data.GetDataPresent("CanIncludeInClipboardHistory", false))
            {
                var history = data.GetData("CanIncludeInClipboardHistory", false) as MemoryStream;
                byte[] flag = history == null ? null : history.ToArray();
                if (flag != null && flag.Length == 4 && BitConverter.ToInt32(flag, 0) == 0) return null;
            }
            string text = ReadText(data, DataFormats.UnicodeText, 65536);
            if (!string.IsNullOrWhiteSpace(text))
            {
                if (Sensitive(text)) return new SmartClip();
                return new SmartClip(text, ReadText(data, DataFormats.Rtf, 262144), ReadHtml(data, 262144));
            }
            using (var image = data.GetData(DataFormats.Bitmap) as Image)
            {
                if (image == null) return null;
                byte[] picture = FitPng(image);
                if (picture == null) { LastTooBig = true; return null; }
                double scale = Math.Min(1d, Math.Min(112d / image.Width, 72d / image.Height));
                using (var thumbnail = new Bitmap(image, Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale))))
                using (var small = new MemoryStream())
                {
                    thumbnail.Save(small, ImageFormat.Png);
                    return new SmartClip(picture, small.ToArray());
                }
            }
        }

        // 한도 안의 PNG 로 만들어요. 넘으면 줄여서 다시 만들고, 세 번 줄여도 넘으면 null
        static byte[] FitPng(Image image)
        {
            double scale = Math.Min(1d, Math.Sqrt((double)PicturePixels / ((long)image.Width * image.Height)));
            for (int attempt = 0; attempt < 4; attempt++)
            {
                using (var resized = scale < 1 ? new Bitmap(image, Math.Max(1, (int)(image.Width * scale)), Math.Max(1, (int)(image.Height * scale))) : null)
                using (var bytes = new MemoryStream())
                {
                    (resized ?? image).Save(bytes, ImageFormat.Png);
                    if (bytes.Length <= PictureBytes) { LastShrunk = scale < 1; return bytes.ToArray(); }
                    scale *= Math.Sqrt((double)PictureBytes / bytes.Length) * 0.9;
                }
            }
            return null;
        }

        static string ReadText(IDataObject data, string format, int limit)
        {
            if (!data.GetDataPresent(format, false)) return null;
            string text = data.GetData(format, false) as string;
            return text != null && text.Length <= limit ? text : null;
        }

        // .NET 4.0 방식은 HTML 글을 ANSI(CP949)로 읽고 써서 한글이 깨져요. 원본 UTF-8 바이트를 직접 읽어요.
        static string ReadHtml(IDataObject data, int limit)
        {
            if (!data.GetDataPresent(DataFormats.Html, false)) return null;
            byte[] raw = RawBytes(data, DataFormats.Html);
            if (raw == null) return ReadText(data, DataFormats.Html, limit);
            int length = Array.IndexOf(raw, (byte)0);
            string text = Encoding.UTF8.GetString(raw, 0, length < 0 ? raw.Length : length);
            return text.Length > 0 && text.Length <= limit ? text : null;
        }

        [DllImport("kernel32.dll")] static extern IntPtr GlobalLock(IntPtr memory);
        [DllImport("kernel32.dll")] static extern bool GlobalUnlock(IntPtr memory);
        [DllImport("kernel32.dll")] static extern UIntPtr GlobalSize(IntPtr memory);
        [DllImport("ole32.dll")] static extern void ReleaseStgMedium(ref Com.STGMEDIUM medium);

        static byte[] RawBytes(IDataObject data, string format)
        {
            var source = data as Com.IDataObject;
            if (source == null) return null;
            var wanted = new Com.FORMATETC { cfFormat = unchecked((short)DataFormats.GetFormat(format).Id),
                dwAspect = Com.DVASPECT.DVASPECT_CONTENT, lindex = -1, tymed = Com.TYMED.TYMED_HGLOBAL };
            Com.STGMEDIUM medium;
            try { source.GetData(ref wanted, out medium); }
            catch (COMException) { return null; }
            try
            {
                if (medium.tymed != Com.TYMED.TYMED_HGLOBAL || medium.unionmember == IntPtr.Zero) return null;
                long size = (long)GlobalSize(medium.unionmember).ToUInt64();
                if (size <= 0 || size > 2000000) return null;
                IntPtr start = GlobalLock(medium.unionmember);
                if (start == IntPtr.Zero) return null;
                try { var bytes = new byte[size]; Marshal.Copy(start, bytes, 0, bytes.Length); return bytes; }
                finally { GlobalUnlock(medium.unionmember); }
            }
            finally { ReleaseStgMedium(ref medium); }
        }

        internal string Preview
        {
            get
            {
                if (Kind == SmartClipKind.Hidden) return "민감해 보여서 가렸어요";
                if (Kind == SmartClipKind.Image) return "복사한 이미지";
                string preview = Text.Length > 180 ? Text.Substring(0, 180) + "…" : Text;
                return preview.Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ').Trim();
            }
        }

        internal bool Copy(bool plain)
        {
            return CopyTo(plain, data => Clipboard.SetDataObject(data, true, 3, 40));
        }

        internal bool CopyTo(bool plain, Action<DataObject> write)
        {
            if (Kind == SmartClipKind.Hidden) return false;
            var data = new DataObject();
            data.SetData("ExcludeClipboardContentFromMonitorProcessing", new MemoryStream(new byte[4]));
            data.SetData("CanIncludeInClipboardHistory", new MemoryStream(new byte[4]));
            data.SetData("CanUploadToCloudClipboard", new MemoryStream(new byte[4]));
            try
            {
                if (Picture != null)
                {
                    using (var bytes = new MemoryStream(Picture))
                    using (var bitmap = new Bitmap(bytes))
                    {
                        data.SetImage(bitmap);
                        write(data);
                    }
                }
                else
                {
                    data.SetText(Text);
                    if (!plain && Rtf != null) data.SetData(DataFormats.Rtf, Rtf);
                    if (!plain && Html != null) data.SetData(DataFormats.Html, new MemoryStream(Encoding.UTF8.GetBytes(Html + "\0")));
                    write(data);
                }
                return true;
            }
            catch (ExternalException) { return false; }
        }
    }

    internal sealed class SmartClipQueue
    {
        readonly List<SmartClip> items = new List<SmartClip>();
        internal int Count { get { return items.Count; } }
        internal int Position(SmartClip item) { return items.IndexOf(item) + 1; }

        internal void Toggle(SmartClip item)
        {
            if (item.Kind == SmartClipKind.Hidden) return;
            if (!items.Remove(item)) items.Add(item);
        }

        internal bool Next(Func<SmartClip, bool> paste)
        {
            if (items.Count == 0 || !paste(items[0])) return false;
            items.RemoveAt(0);
            return true;
        }

        internal void Replace(SmartClip before, SmartClip after)
        {
            int index = items.IndexOf(before);
            if (index >= 0) items[index] = after;
        }

        internal void Clear() { items.Clear(); }
    }

    internal sealed class SmartClipboard : NativeWindow, IDisposable
    {
        internal const string RecordKey = "클립보드.기록";
        internal const string PinsFile = "clipboard-phrases.txt";
        internal const string Shortcut = "Ctrl+Alt+Shift+V";
        internal const string StopShortcut = "Ctrl+Alt+Shift+X";
        const int HotkeyId = 0x808, StopHotkeyId = 0x809;
        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int length);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder name, int length);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int command);
        delegate void ForegroundEvent(IntPtr hook, uint type, IntPtr window, int obj, int child, uint thread, uint ticks);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, ForegroundEvent proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

        // 앞 창 읽기·바꾸기·Ctrl+V 누르기. 시험에서만 바꿔 끼워요(진짜 키보드를 안 건드리려고).
        internal Func<IntPtr> Front = Native.GetForegroundWindow;
        internal Func<IntPtr, bool> Focus = Native.SetForegroundWindow;
        internal Action<IntPtr> SendPaste = delegate
        {
            Native.keybd_event(0x11, 0, 0, UIntPtr.Zero);
            Native.keybd_event(0x56, 0, 0, UIntPtr.Zero);
            Native.keybd_event(0x56, 0, 2, UIntPtr.Zero);
            Native.keybd_event(0x11, 0, 2, UIntPtr.Zero);
        };

        readonly uint ownPid = (uint)Process.GetCurrentProcess().Id;
        readonly Timer retry = new Timer { Interval = 80 };
        readonly Func<bool> busy;
        readonly bool listening;
        readonly ForegroundEvent foreground;   // 필드로 잡아 둬야 윈도우가 부를 때까지 남아요
        readonly IntPtr foregroundHook;
        internal Action<string> Notify = Toast.Show;   // 시험에서만 바꿔 끼워요
        uint sequence, targetPid;
        int retries;
        long nextPaste;
        bool registered, stopRegistered;
        IntPtr target, queueTarget;
        SmartClipboardForm form;
        internal readonly List<SmartClip> History = new List<SmartClip>();
        internal readonly SmartClip[] Pins = new SmartClip[9];
        internal readonly SmartClipQueue Queue = new SmartClipQueue();
        internal bool Recording { get { return listening && Store.GetBool(RecordKey, false); } }
        internal bool Playing { get { return registered; } }
        internal bool CanStopByShortcut { get { return stopRegistered; } }
        internal bool Available { get { return listening; } }

        internal SmartClipboard(Func<bool> busy)
        {
            this.busy = busy;
            LoadPins();
            retry.Tick += delegate { retry.Stop(); Read(); };
            CreateHandle(new CreateParams { Parent = (IntPtr)(-3) });
            listening = AddClipboardFormatListener(Handle);
            // 앞 창이 바뀌는 순간을 윈도우가 알려 줘요. 1초·150ms 살피기 사이에 잠깐 거친 창도 놓치지 않아요.
            foreground = delegate(IntPtr hook, uint type, IntPtr window, int obj, int child, uint thread, uint ticks) { if (obj == 0 && child == 0) Track(window); };
            foregroundHook = SetWinEventHook(3, 3, IntPtr.Zero, foreground, 0, 0, 2);
        }

        void LoadPins()
        {
            string[] lines = Store.ReadLines(PinsFile);
            for (int slot = 0; slot < Math.Min(lines.Length, Pins.Length); slot++)
            {
                try
                {
                    string text = Encoding.UTF8.GetString(Convert.FromBase64String(lines[slot]));
                    if (CanPin(text)) Pins[slot] = new SmartClip(text, null, null);
                }
                catch (FormatException) { }
            }
        }

        internal static bool CanPin(string text)
        {
            return !string.IsNullOrWhiteSpace(text) && text.Length <= 2000 && !SmartClip.Sensitive(text);
        }

        internal void Pin(int slot, SmartClip item)
        {
            if (item != null && !CanPin(item.Text)) return;
            var next = (SmartClip[])Pins.Clone();
            next[slot] = item == null ? null : new SmartClip(item.Text, null, null);
            Store.WriteStrict(PinsFile, next.Select(pin => pin == null ? "" : Convert.ToBase64String(Encoding.UTF8.GetBytes(pin.Text))));
            Pins[slot] = next[slot];
        }

        internal bool EditItem(SmartClip original, int slot, string text)
        {
            if (Playing || string.IsNullOrWhiteSpace(text) || text.Length > 32000 ||
                (slot >= 0 && !CanPin(text))) return false;
            var updated = new SmartClip(text, null, null);
            if (updated.Kind == SmartClipKind.Hidden) return false;
            if (slot >= 0)
            {
                if (Pins[slot] != original) return false;
                Pin(slot, updated);
                return true;
            }
            int index = History.IndexOf(original);
            if (index < 0) return false;
            History[index] = updated;
            Queue.Replace(original, updated);
            return true;
        }

        internal void SetRecording(bool value)
        {
            SettingsDraft.Outside(delegate { Store.SetBool(RecordKey, value); });
            if (!value) { retry.Stop(); History.Clear(); Stop(); }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x031D && Recording)
            {
                sequence = GetClipboardSequenceNumber();
                retries = 2;
                Read();
            }
            if (m.Msg == 0x0312 && m.WParam.ToInt32() == HotkeyId && Playing && Stopwatch.GetTimestamp() >= nextPaste)
            {
                IntPtr front = Front();
                if (External(front) == 0 || (queueTarget != IntPtr.Zero && front != queueTarget))
                    Toast.Show("연속 붙여넣기를 시작한 창에서 다시 눌러 주세요.");
                else if (Queue.Next(item => Paste(item, front)))
                {
                    queueTarget = front;
                    nextPaste = Stopwatch.GetTimestamp() + Stopwatch.Frequency / 4;
                    if (Queue.Count == 0) { Stop(); Toast.Show("고른 항목을 모두 붙였어요."); }
                    else Toast.Show("앞 항목을 붙였어요. 남은 항목 " + Queue.Count + "개");
                    RefreshForm();
                }
            }
            if (m.Msg == 0x0312 && m.WParam.ToInt32() == StopHotkeyId && Playing)
            {
                Stop();
                RefreshForm();
                Toast.Show("연속 붙여넣기를 중단했어요.");
            }
            base.WndProc(ref m);
        }

        void Read()
        {
            retry.Stop();
            if (!Recording || busy() || sequence != GetClipboardSequenceNumber()) return;
            uint owner;
            GetWindowThreadProcessId(GetClipboardOwner(), out owner);
            if (owner == ownPid) return;
            try
            {
                SmartClip item = SmartClip.Read(Clipboard.GetDataObject());
                if (sequence != GetClipboardSequenceNumber()) return;
                if (item == null) { if (SmartClip.LastTooBig) Notify(SmartClip.TooBig); return; }
                Remember(item);
                if (SmartClip.LastShrunk) Notify(SmartClip.Shrunk);
            }
            catch (ExternalException) { if (retries-- > 0) retry.Start(); }
            catch (ArgumentException) { }  // 깨진 이미지 형식
            catch (InvalidOperationException) { if (retries-- > 0) retry.Start(); }
        }

        internal bool ImportCurrent()
        {
            if (busy()) return false;
            try
            {
                uint before = GetClipboardSequenceNumber();
                SmartClip item = SmartClip.Read(Clipboard.GetDataObject());
                if (item == null || before != GetClipboardSequenceNumber()) return false;
                Remember(item);
                return true;
            }
            catch (ExternalException) { return false; }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        internal void Remember(SmartClip item)
        {
            // 한 번 복사해도 알림이 두 번 오는 프로그램이 있어요. 바로 앞과 같으면(사진 포함) 다시 넣지 않아요.
            if (History.Count > 0 && History[0].Kind == item.Kind &&
                (item.Kind == SmartClipKind.Image ? History[0].Picture.SequenceEqual(item.Picture)
                    : History[0].Text == item.Text && History[0].Rtf == item.Rtf && History[0].Html == item.Html)) return;
            History.Insert(0, item);
            if (History.Count > 30)
            {
                SmartClip expired = History[30];
                if (!Playing && Queue.Position(expired) > 0) Queue.Toggle(expired);
                History.RemoveAt(30);
            }
            RefreshForm();
        }

        uint External(IntPtr window)
        {
            if (window == IntPtr.Zero) return 0;
            uint pid;
            GetWindowThreadProcessId(window, out pid);
            if (pid == ownPid || pid == 0) return 0;
            var name = new StringBuilder(64);
            GetClassName(window, name, name.Capacity);
            switch (name.ToString())
            {
                case "#32768": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd":
                case "Progman": case "WorkerW": case "NotifyIconOverflowWindow":
                // Alt+Tab·작업 보기 화면은 붙일 창이 아니에요
                case "XamlExplorerHostIslandWindow": case "MultitaskingViewFrame": case "TaskSwitcherWnd": case "ForegroundStaging":
                    return 0;
                default: return pid;
            }
        }

        internal void TrackTarget() { Track(Front()); }

        void Track(IntPtr window)
        {
            uint pid = External(window);
            if (pid == 0) return;
            target = window;
            targetPid = pid;
        }

        internal string TargetName()
        {
            if (target == IntPtr.Zero || External(target) != targetPid) return "";
            var title = new StringBuilder(128);
            GetWindowText(target, title, title.Capacity);
            return title.Length == 0 ? "(제목 없는 창)" : title.ToString();
        }

        // 이 창을 열기 전에 쓰던 창으로 돌아가 바로 붙여넣기
        internal bool PasteNow(SmartClip item)
        {
            if (item == null || item.Kind == SmartClipKind.Hidden || target == IntPtr.Zero || External(target) != targetPid || busy()) return false;
            IntPtr to = target;   // 창을 바꾸는 동안 알림이 와도 붙일 곳은 그대로
            if (IsIconic(to)) ShowWindow(to, 9);
            if (!Focus(to)) return false;
            // 창이 바뀌는 데 잠깐 걸릴 수 있어요
            var wait = Stopwatch.StartNew();
            while (Front() != to && wait.ElapsedMilliseconds < 400) System.Threading.Thread.Sleep(10);
            return Front() == to && Paste(item, to);
        }

        bool Paste(SmartClip item, IntPtr destination)
        {
            if (busy()) return false;
            Typer.WaitKeysUp();
            if (new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(Native.Down) ||
                Front() != destination) return false;
            if (!item.Copy(false) || Front() != destination) return false;
            SendPaste(destination);
            return true;
        }

        internal bool Start()
        {
            return Queue.Count > 0 && RegisterSequence();
        }

        internal static SmartClip[] SplitLines(SmartClip item)
        {
            if (item == null || item.Text == null) return null;
            string[] lines = item.Text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            string[] content = lines.Where(line => !string.IsNullOrWhiteSpace(line)).Take(501).ToArray();
            if (content.Length < 2 || content.Length > 500) return null;
            SmartClip[] clips = content.Select(line => new SmartClip(line, null, null)).ToArray();
            return clips.Any(clip => clip.Kind == SmartClipKind.Hidden) ? null : clips;
        }

        internal string StartLines()
        {
            if (Playing || busy()) return "지금 실행 중인 작업을 먼저 끝내 주세요.";
            SmartClip[] lines;
            try { lines = SplitLines(SmartClip.Read(Clipboard.GetDataObject())); }
            catch (ExternalException) { return "복사함을 읽지 못했어요. 다시 시도해 주세요."; }
            catch (ArgumentException) { return "일반 글을 복사해 주세요."; }
            catch (InvalidOperationException) { return "복사함을 읽지 못했어요. 다시 시도해 주세요."; }
            if (lines == null) return "보호된 내용이 없는 일반 글 2~500줄을 복사해 주세요. 빈 줄은 건너뛰어요.";
            if (!RegisterSequence()) return "붙여넣기 단축키를 다른 기능에서 쓰고 있어요.";
            Queue.Clear();
            foreach (SmartClip line in lines) Queue.Toggle(line);
            return null;
        }

        bool RegisterSequence()
        {
            if (registered) return false;
            registered = Native.RegisterHotKey(Handle, HotkeyId, 0x4007, 0x56);
            if (registered) stopRegistered = Native.RegisterHotKey(Handle, StopHotkeyId, 0x4007, 0x58);
            return registered;
        }

        internal void Stop()
        {
            if (registered) Native.UnregisterHotKey(Handle, HotkeyId);
            if (stopRegistered) Native.UnregisterHotKey(Handle, StopHotkeyId);
            registered = false;
            stopRegistered = false;
            queueTarget = IntPtr.Zero;
            nextPaste = 0;
            Queue.Clear();
        }

        internal void Open()
        {
            TrackTarget();   // 단축키로 연 바로 그때 쓰던 창을 붙일 곳으로
            if (form == null || form.IsDisposed) form = new SmartClipboardForm(this);
            form.Show();
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
            form.FocusSearch();
        }

        void RefreshForm()
        {
            if (form != null && !form.IsDisposed) form.Render();
        }

        public void Dispose()
        {
            Stop();
            if (foregroundHook != IntPtr.Zero) UnhookWinEvent(foregroundHook);
            if (form != null && !form.IsDisposed) form.Dispose();
            retry.Dispose();
            if (listening && Handle != IntPtr.Zero) RemoveClipboardFormatListener(Handle);
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }
}
