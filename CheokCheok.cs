// 척척 도우미 (CheokCheok Helper) - Windows 작업 도우미
// 자주 쓰는 문장 넣기, 빠른 실행, 화면 캡처, 형광펜 선, 날짜 넣기, 금액 한글 표시, 알리미
// 외부 라이브러리 없이 Windows 기본 기능(.NET Framework 4)만 사용합니다.
// 빌드: build.bat (Windows에 기본으로 들어 있는 csc.exe 사용, C# 5 문법만 씀)
// 개인 설정은 모두 data 폴더에만 저장합니다.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("CheokCheok Helper")]
[assembly: System.Reflection.AssemblyProduct("CheokCheok Helper")]

namespace CheokCheok
{
    // ───────────────────────── Windows 연결부 ─────────────────────────
    public static class Native
    {
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int idx);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int idx, int val);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);

        [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; public PT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SZ { public int W, H; public SZ(int w, int h) { W = w; H = h; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLEND { public byte Op, Flags, Alpha, Format; }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref PT pos, ref SZ size, IntPtr src, ref PT srcPos, int key, ref BLEND blend, int flags);

        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x08000000;

        public static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }
    }

    // ───────────────────────── 기록·저장 ─────────────────────────
    public static class Store
    {
        public static string AppDir = Path.GetDirectoryName(Application.ExecutablePath);
        public const string DataName = "data_share";   // 공유판은 개인판과 같은 폴더에 둬도 설정·문장이 섞이지 않게 따로(12/2)
        public static string Dir = Path.Combine(AppDir, DataName);
        static Dictionary<string, string> settings = new Dictionary<string, string>();

        public static void Init()
        {
            Directory.CreateDirectory(Dir);
            settings.Clear();
            SettingsDraft.ForgetAll();
            foreach (string line in ReadLines("settings.txt"))
            {
                int i = line.IndexOf('=');
                if (i > 0) settings[line.Substring(0, i).Trim()] = line.Substring(i + 1);
            }
        }

        internal static void MigrateSavedAlarmSound()
        {
            if (MigrateAlarmSound(settings)) SaveSettings();
        }

        internal static bool MigrateAlarmSound(IDictionary<string, string> values)
        {
            string enabled;
            if (!values.TryGetValue("알림소리", out enabled)) return false;
            if (enabled != "1") values["소리.알림"] = "끄기";
            values.Remove("알림소리");
            return true;
        }

        public static string[] ReadLines(string name)
        {
            string p = Path.Combine(Dir, name);
            try { if (File.Exists(p)) return File.ReadAllLines(p, Encoding.UTF8); } catch (Exception e) { Log("읽기 실패 " + name + ": " + e.Message); }
            try { if (File.Exists(p + ".bak")) return File.ReadAllLines(p + ".bak", Encoding.UTF8); } catch { }
            return new string[0];
        }

        // 안전하게 저장: 새 파일에 먼저 쓰고, 기존 파일은 .bak 으로 남김
        public static void WriteLines(string name, IEnumerable<string> lines)
        {
            lock (AutoKeep.Gate) WriteLinesCore(name, lines);
        }

        static void WriteLinesCore(string name, IEnumerable<string> lines)
        {
            string p = Path.Combine(Dir, name);
            try
            {
                Directory.CreateDirectory(Dir);
                string tmp = p + ".tmp";
                File.WriteAllLines(tmp, lines.ToArray(), new UTF8Encoding(true));
                if (File.Exists(p)) { File.Copy(p, p + ".bak", true); File.Delete(p); }
                File.Move(tmp, p);
                AutoKeep.Notify(name);
            }
            catch (Exception e) { Log("저장 실패 " + name + ": " + e.Message); }
        }


        internal static void WriteStrict(string name, IEnumerable<string> lines)
        {
            lock (AutoKeep.Gate)
            {
                WriteStrictCore(name, lines);
                AutoKeep.Notify(name);
            }
        }

        static void WriteStrictCore(string name, IEnumerable<string> lines)
        {
            string path = Path.Combine(Dir, name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(temp, lines, new UTF8Encoding(true));
                if (File.Exists(path)) File.Replace(temp, path, path + ".bak");
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal static void ApplyPortable(IDictionary<string, string> values, Func<string,bool> allowed)
        {
            var updated = settings.Where(kv => !allowed(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
            foreach (var value in values) updated[value.Key] = value.Value;
            WriteStrict("settings.txt", updated.OrderBy(kv => kv.Key).Select(kv => kv.Key + "=" + kv.Value));
            settings = updated;
            SettingsDraft.ForgetAll();
        }

        internal static void ApplyFileSet(IDictionary<string, IEnumerable<string>> files)
        {
            lock (AutoKeep.Gate) ApplyFileSetCore(files);
        }

        static void ApplyFileSetCore(IDictionary<string, IEnumerable<string>> files)
        {
            var previous = files.Keys.ToDictionary(name => name, name =>
            {
                string path = Path.Combine(Dir, name);
                return File.Exists(path) ? File.ReadAllBytes(path) : null;
            });
            var changed = new List<string>();
            try
            {
                foreach (var file in files) { WriteStrictCore(file.Key, file.Value); changed.Add(file.Key); }
            }
            catch
            {
                foreach (string name in changed)
                {
                    string path = Path.Combine(Dir, name);
                    try { if (previous[name] == null) File.Delete(path); else File.WriteAllBytes(path, previous[name]); }
                    catch (Exception e) { Log("매크로 가져오기 원본 복구 " + e.Message); }
                }
                throw;
            }
            if (files.Count > 0) AutoKeep.Notify(files.Keys.First());
        }

        public static string Get(string key, string def)
        {
            string v;
            // 공유판 기본값: 늘 켜져 있는 키보드 감시(Win 키 안내)는 처음엔 꺼 둠 — 설정에서 켤 수 있어요
            if (!settings.ContainsKey(key) && key == "윈도우키안내") return "0";
            return settings.TryGetValue(key, out v) ? v : def;
        }
        public static bool GetBool(string key, bool def) { return Get(key, def ? "1" : "0") == "1"; }
        public static void Set(string key, string val) { Noting(key); settings[key] = val ?? ""; SaveSettings(); }
        public static void SetBool(string key, bool val) { Set(key, val ? "1" : "0"); }
        // 여러 값을 한 번에 저장(자동 보관본도 한 개만 생겨요)
        internal static void SetMany(IDictionary<string, string> values) { foreach (var v in values) { Noting(v.Key); settings[v.Key] = v.Value; } SaveSettings(); }
        // 저장된 값을 지워 '처음 값'으로 돌림(나중에 생긴 단축키는 빈 키일 때만 기본값을 쓰므로 값을 적어 두지 않아요)
        public static void Remove(string key) { if (!settings.ContainsKey(key)) return; Noting(key); settings.Remove(key); SaveSettings(); }
        static void Noting(string key) { string now; SettingsDraft.Note(key, settings.TryGetValue(key, out now) ? now : null); }
        // 설정 창의 [저장]·[취소]용: 파일에 지금 상태 쓰기 / 값 되돌리기(null = 없던 값)
        internal static void Flush() { SaveSettings(); }
        internal static void Restore(string key, string value) { if (value == null) settings.Remove(key); else settings[key] = value; }
        // [저장] 안 한 값은 빼고 봄(파일을 지우는 정리에 써요)
        internal static string Saved(string key, string def) { string v; return SettingsDraft.OnDisk(settings).TryGetValue(key, out v) ? v : def; }
        public static bool Has(string key) { return settings.ContainsKey(key); }
        static void SaveSettings()
        {
            List<string> lines = new List<string>();
            lines.Add("# 척척 도우미 설정 (프로그램 안 '설정'에서 바꾸는 걸 추천해요)");
            foreach (KeyValuePair<string, string> kv in SettingsDraft.OnDisk(settings).OrderBy(k => k.Key)) lines.Add(kv.Key + "=" + kv.Value);
            WriteLines("settings.txt", lines);
        }

        public static void Log(string s)
        {
            try { File.AppendAllText(Path.Combine(Dir, "error.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss ") + s + Environment.NewLine, Encoding.UTF8); } catch { }
        }

        public static string Escape(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\\n").Replace("\t", "\\t");
        }
        public static string Unescape(string s)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    if (n == 'n') sb.Append("\r\n"); else if (n == 't') sb.Append('\t'); else sb.Append(n);
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }

    // ───────────────────────── 40칸 목록 (문장 / 실행) ─────────────────────────
    // 자리 이름: A1 ~ A0, B1 ~ B0, C1 ~ C0, D1 ~ D0  (숫자 1~9, 0 순서)
    public static class Slots
    {
        public static readonly string[] Groups = { "A", "B", "C", "D" };
        public static readonly string[] Nums = { "1", "2", "3", "4", "5", "6", "7", "8", "9", "0" };
        public static string Name(int idx) { return Groups[idx / 10] + Nums[idx % 10]; }
        public static int Index(string name)
        {
            if (name == null || name.Length != 2) return -1;
            int g = Array.IndexOf(Groups, name.Substring(0, 1).ToUpper());
            int n = Array.IndexOf(Nums, name.Substring(1, 1));
            return (g < 0 || n < 0) ? -1 : g * 10 + n;
        }
    }

    // ───────────────────────── 초성 검색 ─────────────────────────
    // "ㅋㄹ" → 크롬, "메모" → 메모장, "chr" → Chrome. 치는 중인 글자(예: "클")도 "크롬"에 맞춰 줘요.
    public static class Chosung
    {
        const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
        const string Jong = "\0ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";
        static readonly Dictionary<char, string> Split = new Dictionary<char, string> {
            {'ㄳ',"ㄱㅅ"},{'ㄵ',"ㄴㅈ"},{'ㄶ',"ㄴㅎ"},{'ㄺ',"ㄹㄱ"},{'ㄻ',"ㄹㅁ"},{'ㄼ',"ㄹㅂ"},
            {'ㄽ',"ㄹㅅ"},{'ㄾ',"ㄹㅌ"},{'ㄿ',"ㄹㅍ"},{'ㅀ',"ㄹㅎ"},{'ㅄ',"ㅂㅅ"} };

        static bool Syllable(char c) { return c >= '가' && c <= '힣'; }
        static char ChoOf(char c) { return Syllable(c) ? Cho[(c - 0xAC00) / 588] : c; }

        static string Clean(string s, bool query)
        {
            var sb = new StringBuilder();
            foreach (char c in s ?? "")
            {
                if (char.IsWhiteSpace(c)) continue;
                string parts;
                if (query && Split.TryGetValue(c, out parts)) sb.Append(parts);
                else sb.Append(char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        static bool Same(char q, char t, bool last, char next)
        {
            if (q == t) return true;
            if (Cho.IndexOf(q) >= 0) return Syllable(t) && ChoOf(t) == q;
            if (!Syllable(q) || !last || !Syllable(t)) return false;
            int qi = q - 0xAC00, ti = t - 0xAC00;
            if (qi / 28 != ti / 28) return false;                 // 첫소리·가운뎃소리가 달라요
            int qj = qi % 28;
            if (qj == 0) return true;                             // "크" 를 치는 중 → "큰", "클" 도 맞아요
            char jong = Jong[qj];
            return ti % 28 == 0 && Cho.IndexOf(jong) >= 0 && Syllable(next) && ChoOf(next) == jong; // "클" → "크롬"
        }

        // 색인용: 미리 다듬어 둔 글로 맞춰 봐요 (문장이 많아도 칠 때마다 다시 다듬지 않음)
        public static string Prepare(string text) { return Clean(text, false); }
        public static bool MatchPrepared(string query, string prepared)
        {
            string q = Clean(query, true), t = prepared;
            if (q.Length == 0) return true;
            for (int start = 0; start + q.Length <= t.Length; start++)
            {
                int j = 0;
                for (; j < q.Length; j++)
                {
                    int at = start + j;
                    char next = at + 1 < t.Length ? t[at + 1] : '\0';
                    if (!Same(q[j], t[at], j == q.Length - 1, next)) break;
                }
                if (j == q.Length) return true;
            }
            return false;
        }

        public static bool Match(string query, string text)
        {
            string q = Clean(query, true), t = Clean(text, false);
            if (q.Length == 0) return true;
            for (int start = 0; start + q.Length <= t.Length; start++)
            {
                int j = 0;
                for (; j < q.Length; j++)
                {
                    int at = start + j;
                    char next = at + 1 < t.Length ? t[at + 1] : '\0';
                    if (!Same(q[j], t[at], j == q.Length - 1, next)) break;
                }
                if (j == q.Length) return true;
            }
            return false;
        }
    }

    public class PhraseBook
    {
        public string[] Items = new string[40];
        public PhraseBook() { for (int i = 0; i < 40; i++) Items[i] = ""; }
        public void Load()
        {
            foreach (string line in Store.ReadLines("문장.txt"))
            {
                if (line.StartsWith("#")) continue;
                int i = line.IndexOf('=');
                if (i < 0) continue;
                int idx = Slots.Index(line.Substring(0, i).Trim());
                if (idx >= 0) Items[idx] = Store.Unescape(line.Substring(i + 1));
            }
        }
        public void Save() { Store.WriteLines("문장.txt", Lines()); }
        internal void SaveStrict() { Store.WriteStrict("문장.txt", Lines()); }   // 실패를 알아야 할 때
        List<string> Lines()
        {
            List<string> lines = new List<string>();
            lines.Add("# 자주 쓰는 문장 (자리=문장). 줄바꿈은 \\n 으로 적혀요.");
            for (int i = 0; i < 40; i++) lines.Add(Slots.Name(i) + "=" + Store.Escape(Items[i]));
            return lines;
        }
    }

    // 12/3 자주·최근 쓴 문장과 ★ 고정 (data\문장사용.txt · 문장 글은 안 적고 자리 번호·점수만)
    public static class PhraseUse
    {
        const string File = "문장사용.txt";
        sealed class Item { public double Score; public int Day; public bool Pin; }
        static int Today { get { return (int)(DateTime.Today - new DateTime(2020, 1, 1)).TotalDays; } }
        static double Now(Item it) { return it.Score * Math.Pow(0.5, Math.Max(0, Today - it.Day) / 14.0); }   // 2주 지나면 점수 절반
        static Dictionary<int, Item> Read()
        {
            var map = new Dictionary<int, Item>();
            foreach (string line in Store.ReadLines(File))
            {
                string[] p = line.Split('\t');
                double score; int day;
                if (p.Length != 4) continue;
                int i = Slots.Index(p[0]);
                if (i >= 0 && double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out score) && int.TryParse(p[2], out day))
                    map[i] = new Item { Score = score, Day = day, Pin = p[3] == "1" };
            }
            return map;
        }
        static void Write(Dictionary<int, Item> map)
        {
            Store.WriteLines(File, map.OrderBy(x => x.Key).Select(x => Slots.Name(x.Key) + "\t" + x.Value.Score.ToString("0.###", CultureInfo.InvariantCulture) + "\t" + x.Value.Day + "\t" + (x.Value.Pin ? "1" : "0")).ToList());
        }
        static Item Of(Dictionary<int, Item> map, int slot) { Item it; if (!map.TryGetValue(slot, out it)) map[slot] = it = new Item { Day = Today }; return it; }
        public static void Used(int slot)
        {
            try { var map = Read(); Item it = Of(map, slot); it.Score = Now(it) + 1; it.Day = Today; Write(map); }
            catch (Exception e) { Store.Log("문장 사용 기록 " + e.Message); }   // 기록을 못 해도 문장 넣기는 계속
        }
        public static bool TogglePin(int slot)
        {
            var map = Read(); Item it = Of(map, slot); it.Pin = !it.Pin; Write(map); return it.Pin;
        }
        public static HashSet<int> Pinned() { return new HashSet<int>(Read().Where(x => x.Value.Pin).Select(x => x.Key)); }
        // 보일 순서: ★ 고정(자리 순) → 자주·최근 쓴 것. 빈 자리는 뺌
        public static List<int> Top(string[] items)
        {
            var map = Read();
            return map.Where(x => x.Key < items.Length && !String.IsNullOrWhiteSpace(items[x.Key]) && (x.Value.Pin || x.Value.Score > 0))
                .OrderByDescending(x => x.Value.Pin).ThenByDescending(x => x.Value.Pin ? 0 : Now(x.Value)).ThenBy(x => x.Key)
                .Select(x => x.Key).ToList();
        }
    }

    public class RunItem { public string Title = ""; public string Target = ""; }

    public class RunBook
    {
        public RunItem[] Items = new RunItem[40];
        public RunBook() { for (int i = 0; i < 40; i++) Items[i] = new RunItem(); }
        public void Load()
        {
            foreach (string line in Store.ReadLines("실행목록.txt"))
            {
                if (line.StartsWith("#")) continue;
                int i = line.IndexOf('=');
                if (i < 0) continue;
                int idx = Slots.Index(line.Substring(0, i).Trim());
                if (idx < 0) continue;
                string[] p = line.Substring(i + 1).Split('\t');
                Items[idx].Title = p.Length > 1 ? Store.Unescape(p[0]) : "";
                Items[idx].Target = Store.Unescape(p.Length > 1 ? p[1] : p[0]);
            }
        }
        public void Save()
        {
            List<string> lines = new List<string>();
            lines.Add("# 빠른 실행 목록 (자리=이름<탭>경로). 경로에는 파일·폴더·프로그램·인터넷 주소 모두 돼요.");
            for (int i = 0; i < 40; i++) lines.Add(Slots.Name(i) + "=" + Store.Escape(Items[i].Title) + "\t" + Store.Escape(Items[i].Target));
            Store.WriteLines("실행목록.txt", lines);
        }
        public static string Display(RunItem it)
        {
            if (it.Title.Trim().Length > 0) return it.Title;
            if (it.Target.Trim().Length == 0) return "";
            try
            {
                string t = it.Target.Trim().TrimEnd('\\');
                string n = Path.GetFileNameWithoutExtension(t);
                return n.Length > 0 ? n : t;
            }
            catch { return it.Target; }
        }
        public static void Run(RunItem it)
        {
            string t = it.Target.Trim().Trim('"');
            if (t.Length == 0) { Toast.Show("이 자리는 비어 있어요. '내 목록 > 빠른 실행'에서 넣어 주세요."); FailShake.Raise("단축키가 안 됐어요 · 빈 자리예요"); return; }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo(t);
                psi.UseShellExecute = true;
                try { if (File.Exists(t)) psi.WorkingDirectory = Path.GetDirectoryName(t); } catch { }
                Process.Start(psi);
            }
            catch (Exception e)
            {
                Toast.Show("열지 못했어요: " + RunBook.Display(it) + "\n(" + e.Message + ")");
                FailShake.Raise("단축키가 안 됐어요 · 열지 못했어요");
            }
        }
    }

    // ───────────────────────── 알리미 ─────────────────────────
    public class Alarm
    {
        public bool On = true;
        public string Time = "09:00";
        public string Repeat = "매일";   // 매일 / 평일 / 한번
        public string Message = "";
    }

    public class AlarmBook
    {
        public List<Alarm> Items = new List<Alarm>();
        public static readonly string[] Repeats = { "매일", "평일", "한번" };
        public void Load()
        {
            Items.Clear();
            foreach (string line in Store.ReadLines("알리미.txt"))
            {
                if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                string[] p = line.Split('\t');
                if (p.Length < 4) continue;
                Alarm a = new Alarm();
                a.On = p[0] == "1"; a.Time = p[1]; a.Repeat = p[2]; a.Message = Store.Unescape(p[3]);
                Items.Add(a);
            }
        }
        internal bool Held;   // 설정 창에서 고치는 중: [저장] 전에는 파일에 안 써요
        public void Save() { if (!Held) WriteNow(); }
        internal void WriteNow() { Store.WriteLines("알리미.txt", Lines()); }
        internal List<string> Lines()
        {
            List<string> lines = new List<string>();
            lines.Add("# 알리미 (켜기<탭>시각<탭>반복<탭>내용)");
            foreach (Alarm a in Items) lines.Add((a.On ? "1" : "0") + "\t" + a.Time + "\t" + a.Repeat + "\t" + Store.Escape(a.Message));
            return lines;
        }
        public static bool TryTime(string s, out int h, out int m)
        {
            h = m = 0;
            if (s == null) return false;
            s = s.Trim().Replace("시", ":").Replace("분", "").Replace(" ", "");
            string[] p = s.Split(':');
            if (p.Length == 1 && p[0].Length == 4) p = new string[] { p[0].Substring(0, 2), p[0].Substring(2) };
            if (p.Length == 1) p = new string[] { p[0], "0" };
            if (p.Length != 2 || p[1].Length == 0) { if (p.Length == 2 && p[1].Length == 0) p[1] = "0"; else return false; }
            return int.TryParse(p[0], out h) && int.TryParse(p[1], out m) && h >= 0 && h < 24 && m >= 0 && m < 60;
        }
    }

    // ───────────────────────── 단축키 ─────────────────────────
    public class HotkeyDef
    {
        public string Id, Label, Default;
        public bool Digits;  // true면 '바꿀 키(Ctrl/Alt/Shift/Win)'만 정하고 숫자 1~0과 함께 씀
        public HotkeyDef(string id, string label, string def, bool digits) { Id = id; Label = label; Default = def; Digits = digits; }
        public string Current
        {
            get
            {
                if (!Late) return Store.Get("단축키." + Id, Default);
                // 나중에 생긴 키라서: 직접 정한 적이 없고 그 키를 이미 다른 데 쓰고 있으면 비켜섬
                return Store.Get("단축키." + Id, null) ?? (DefaultTaken() ? "" : Default);
            }
        }
        // 나중에 생긴 단축키(사용자가 이미 그 키를 다른 데 쓰고 있으면 양보)
        internal bool Late
        {
            get
            {
                return Id == "macro_again" || Id == "phrase_save" || Id == "hangul_fix" || Id == "symbol_pick" || Id == "win_side" || Id == "paste_plain" || Id == "quick_wheel" || Id == "magnifier";
            }
        }
        // 양보 계산 없이 본 값(서로를 보다가 끝없이 도는 것 막기)
        string Plain { get { return Store.Get("단축키." + Id, Default); } }
        bool DefaultTaken()
        {
            var mine = KeyCheck.Expand(Default, false);
            if (Hotkeys.All.Any(d => d != this && KeyCheck.Expand(d.Late ? d.Plain : d.Current, d.Digits).Intersect(mine).Any())) return true;
            MacroBook book = HelpKey.Book == null ? null : HelpKey.Book();
            return book != null && book.Items.Any(m => m.Steps.Count > 0 && KeyCheck.Expand(m.Hotkey, false).Intersect(mine).Any());
        }
        internal bool Enabled { get { return FeatureSwitch.On(FeatureSwitch.ForKey(Id)) && (WorkToolSetting == null || Store.GetBool(WorkToolSetting, true)); } }
        internal string WorkToolSetting
        {
            get
            {
                switch (Id)
                {
                    case "unit_convert": return "숫자단위사용";
                    case "date_calc": return "날짜계산사용";
                    case "template_fill": return "공문내역서틀사용";
                    default: return null;
                }
            }
        }
    }

    public static class Hotkeys
    {
        public static readonly HotkeyDef[] All = {
            new HotkeyDef("phrase_pick", "문장 고르는 판 열기", "Ctrl+Alt+Space", false),
            new HotkeyDef("phrase_A", "A줄 문장 바로 넣기 (+숫자 1~0)", "Ctrl+Alt", true),
            new HotkeyDef("phrase_B", "B줄 문장 바로 넣기 (+숫자 1~0)", "Ctrl+Alt+Shift", true),
            new HotkeyDef("run_pick", "빠른 실행 판 열기", "Ctrl+Alt+R", false),
            new HotkeyDef("run_A", "A줄 바로 실행 (+숫자 1~0)", "", true),
            new HotkeyDef("capture", "화면 캡처 (저장 + 복사)", "Ctrl+Alt+S", false),
            new HotkeyDef("capture_clip", "화면 캡처 (클립보드에만)", "Ctrl+Alt+C", false),
            new HotkeyDef("capture_pin", "화면 캡처해서 화면에 고정", "Ctrl+Alt+P", false),
            new HotkeyDef("capture_ocr", "화면 캡처해서 글자 뽑기 (OCR)", "Ctrl+Alt+O", false),
            new HotkeyDef("capture_long", "긴 화면 캡처 (스크롤하며 이어 찍기)", "", false),
            new HotkeyDef("capture_delay", "3초 뒤 찍기", "", false),
            new HotkeyDef("highlight", "형광펜 선 긋기", "Ctrl+Alt+H", false),
            new HotkeyDef("date", "오늘 날짜 넣기", "Ctrl+Alt+D", false),
            new HotkeyDef("datetime", "날짜+시각 넣기", "Ctrl+Alt+T", false),
            new HotkeyDef("money", "고른 숫자를 금액 한글로 바꾸기", "Ctrl+Alt+G", false),
            new HotkeyDef("open", "척척 도우미 창 열기", "", false),
            new HotkeyDef("help", "단축키 한눈에 보기", "Ctrl+Alt+/", false),
            new HotkeyDef("macro_pick", "매크로 판 열기 (숫자로 실행)", "Ctrl+Alt+M", false),
            new HotkeyDef("macro_rec", "매크로 녹화 시작 / 끝", "Ctrl+Alt+F9", false),
            new HotkeyDef("macro_stop", "매크로 멈춤 (Esc로도 멈춰요)", "Ctrl+Alt+F10", false),
            new HotkeyDef("macro_run", "매크로 바로 실행 (+숫자 1~0)", "", true),
            new HotkeyDef("macro_next", "매크로 다음 단계", "Ctrl+Alt+F8", false),
            new HotkeyDef("win_top", "현재 창 항상 위", "Ctrl+Alt+F6", false),
            new HotkeyDef("win_dim", "현재 창 반투명", "Ctrl+Alt+F7", false),
            new HotkeyDef("win_monitor", "현재 창 다음 모니터로", "Ctrl+Alt+F11", false),
            new HotkeyDef("win_layout", "창 배치 되돌리기", "Ctrl+Alt+L", false),
            new HotkeyDef("win_side", "두 창 나란히 놓기", "Ctrl+Alt+W", false),
            new HotkeyDef("quick_memo", "빠른 메모", "Ctrl+Alt+N", false),
            new HotkeyDef("text_tools", "선택한 글 바꾸기", "Ctrl+Alt+E", false),
            new HotkeyDef("phrase_search", "저장한 문장 찾기", "Ctrl+Alt+F", false),
            new HotkeyDef("phrase_save", "선택한 글을 문장으로 저장", "Ctrl+Alt+Shift+S", false),
            new HotkeyDef("mouse_coords", "마우스 좌표 보기·복사", "Ctrl+Alt+X", false),
            new HotkeyDef("unit_convert", "숫자 단위 바꾸기", "Ctrl+Alt+U", false),
            new HotkeyDef("date_calc", "날짜 계산기 열기", "Ctrl+Alt+Y", false),
            new HotkeyDef("template_fill", "공문·내역서 틀 넣기", "Ctrl+Alt+J", false),
            new HotkeyDef("hangul_fix", "한/영 잘못 친 글 바로잡기", "Ctrl+Alt+K", false),
            new HotkeyDef("symbol_pick", "특수기호 판 열기·닫기", "Ctrl+Alt+Q", false),
            new HotkeyDef("paste_plain", "서식 떼고 붙여넣기", "Ctrl+Alt+Shift+V", false),
            new HotkeyDef("macro_again", "마지막 매크로 한 번 더", "Ctrl+Alt+Shift+M", false),
            new HotkeyDef("quick_wheel", "원형 퀵 휠 열기", "Ctrl+Alt+Z", false),
            new HotkeyDef("smart_clip", "스마트 클립보드 열기", "Win+V", false),
            new HotkeyDef("magnifier", "돋보기 (누르는 동안 2배)", "Ctrl+Alt+B", false),
        };
        public static HotkeyDef ById(string id) { foreach (HotkeyDef d in All) if (d.Id == id) return d; return null; }
        // 단축키 모음에서 기능별로 묶어 보여 줄 때의 칸 이름(순서도 이 순서)
        public static readonly string[] GroupNames = { "문장 · 빠른 실행", "화면 캡처 · 표시", "글 넣기 · 계산", "매크로", "창 다루기", "도우미" };
        public static string GroupOf(string id)
        {
            switch (id)
            {
                case "phrase_pick": case "phrase_A": case "phrase_B": case "phrase_search": case "run_pick": case "run_A": return GroupNames[0];
                case "capture": case "capture_clip": case "capture_pin": case "capture_ocr": case "capture_long": case "highlight": case "mouse_coords": case "magnifier": return GroupNames[1];
                case "date": case "datetime": case "money": case "paste_plain": case "smart_clip": case "text_tools": case "unit_convert": case "date_calc": case "template_fill": case "quick_memo": return GroupNames[2];
                case "win_top": case "win_dim": case "win_monitor": case "win_layout": case "win_side": return GroupNames[4];
                default: return id.StartsWith("macro_", StringComparison.Ordinal) ? GroupNames[3] : GroupNames[5];
            }
        }
        // 처음 값으로: 보통 키는 기본값을 적고, 나중에 생긴 키는 적힌 값을 지워요(그래야 다른 데 쓰는 키에 양보해요)
        public static void ResetOne(HotkeyDef d)
        {
            if (d == null) return;
            if (d.Late) Store.Remove("단축키." + d.Id); else Store.Set("단축키." + d.Id, d.Default);
        }
        public static void ResetAll() { foreach (HotkeyDef d in All) ResetOne(d); }
        // "{capture}" 같은 자리에 지금 단축키를 넣어 줌
        public static string Fill(string template) { return Fill(template, Show); }
        // 같은 일인데 글자를 다르게 넣을 때(상세 화면은 등록 상태까지 붙여요)
        internal static string Fill(string template, Func<HotkeyDef, string> show)
        {
            foreach (HotkeyDef d in All)
            {
                string slot = "{" + d.Id + "}";
                if (template.Contains(slot)) template = template.Replace(slot, show(d));
            }
            return template;
        }

        public static bool Parse(string s, bool digits, out uint mods, out Keys key)
        {
            mods = 0; key = Keys.None;
            if (s == null || s.Trim().Length == 0) return false;
            foreach (string raw in s.Split('+'))
            {
                string t = raw.Trim();
                if (t.Length == 0) continue;
                string u = t.ToLower();
                if (u == "ctrl" || u == "control") mods |= Native.MOD_CONTROL;
                else if (u == "alt") mods |= Native.MOD_ALT;
                else if (u == "shift") mods |= Native.MOD_SHIFT;
                else if (u == "win") mods |= Native.MOD_WIN;
                else if (t.Length == 1 && char.IsDigit(t[0])) key = Keys.D0 + (t[0] - '0');
                else if (t == "/") key = Keys.OemQuestion;
                else if (u == "esc") key = Keys.Escape;
                else
                {
                    try { key = (Keys)Enum.Parse(typeof(Keys), t, true); } catch { return false; }
                }
            }
            if (digits) return mods != 0;
            return key != Keys.None;
        }

        public static string Format(uint mods, Keys key)
        {
            List<string> p = new List<string>();
            if ((mods & Native.MOD_CONTROL) != 0) p.Add("Ctrl");
            if ((mods & Native.MOD_ALT) != 0) p.Add("Alt");
            if ((mods & Native.MOD_SHIFT) != 0) p.Add("Shift");
            if ((mods & Native.MOD_WIN) != 0) p.Add("Win");
            if (key != Keys.None)
            {
                if (key >= Keys.D0 && key <= Keys.D9) p.Add(((int)(key - Keys.D0)).ToString());
                else if (key == Keys.OemQuestion) p.Add("/");
                else p.Add(key.ToString());
            }
            return string.Join("+", p.ToArray());
        }

        public static string Show(HotkeyDef d)
        {
            string c = d.Current;
            if (c.Trim().Length == 0) return "(꺼짐)";
            return d.Digits ? c + " + 숫자" : c;
        }
    }

    // ───────────────────────── 단축키 상태 ─────────────────────────
    internal enum KeyState { Off, Disabled, Bad, Failed, Ok }

    // 단축키 하나의 지금 상태. 홈 칩·상세 화면·단축키 목록·알림이 모두 여기서 계산한 것만 보여 줘요(서로 다른 말을 하지 않게)
    internal sealed class KeyStatus
    {
        internal readonly KeyState State;
        internal readonly string FailedDigits;   // 숫자 조합에서 못 잡은 숫자 "3·5" (모두 못 잡았거나 숫자 조합이 아니면 빈 글자)
        readonly string value;
        readonly bool digits;

        KeyStatus(KeyState state, string value, bool digits, string failedDigits)
        {
            State = state; this.value = value; this.digits = digits; FailedDigits = state == KeyState.Failed ? failedDigits : "";
        }

        // failed = Windows 등록에 실패한 키인지, failedDigits = 그중 못 잡은 숫자
        internal static KeyStatus Of(HotkeyDef d, bool failed, string failedDigits)
        {
            string c = d.Current ?? "";
            uint mods; Keys key;
            KeyState s = c.Length == 0 ? KeyState.Off      // 빈 값 = 일부러 끈 키('끄기'가 빈 값을 적고, 처음부터 꺼 둔 키도 빈 값)
                : !d.Enabled ? KeyState.Disabled
                : !Hotkeys.Parse(c, d.Digits, out mods, out key) ? KeyState.Bad   // 빈칸뿐이거나 읽을 수 없는 옛 설정값
                : failed ? KeyState.Failed : KeyState.Ok;
            return new KeyStatus(s, c.Trim(), d.Digits, failedDigits ?? "");
        }

        internal bool Broken { get { return State == KeyState.Bad || State == KeyState.Failed; } }
        // 설정에 적힌 키 글자
        internal string Shown
        {
            get
            {
                if (State == KeyState.Off) return "(꺼짐)";
                if (value.Length == 0) return "(키 글자 오류)";
                return digits ? value + " + 숫자" : value;
            }
        }
        // 홈 키 칩(좁아서 짧게)
        internal string Chip
        {
            get
            {
                if (State == KeyState.Off) return "";
                if (State == KeyState.Disabled) return "키 꺼짐";
                if (value.Length == 0) return "키 글자 오류";
                if (FailedDigits.Length > 0) return "숫자 " + FailedDigits + " 안 됨 (" + value + ")";
                return (digits ? value + "+1~0" : value) + (Broken ? " 안 됨" : "");
            }
        }
        // 상세 화면의 단축키 줄·쓰는 순서에 넣는 글
        internal string Text
        {
            get
            {
                if (State == KeyState.Disabled) return Shown + " (키 꺼짐)";
                if (!Broken) return Shown;
                return Shown + (FailedDigits.Length > 0 ? " ⚠ 숫자 " + FailedDigits + " 안 됨" : " ⚠ 안 됨");
            }
        }
        // 단축키 목록의 상태 칸
        internal string Note
        {
            get
            {
                switch (State)
                {
                    case KeyState.Bad: return "⚠ 키 글자를 읽을 수 없어요 · 다시 정해 주세요";
                    case KeyState.Failed: return "⚠ " + (FailedDigits.Length > 0 ? "숫자 " + FailedDigits + " 은(는) " : "") + "다른 프로그램이 먼저 쓰고 있어요";
                    case KeyState.Ok: return "✓ 쓰는 중";
                    default: return "꺼짐";
                }
            }
        }
    }

    // ───────────────────────── 글자 넣기 (클립보드 + Ctrl+V) ─────────────────────────
    public static class Typer
    {
        const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B, VK_RWIN = 0x5C;

        // 사용자가 누르고 있는 Ctrl·Alt 등을 뗄 때까지 잠깐 기다림 (안 기다리면 Ctrl+Alt+V가 눌려 버림)
        public static void WaitKeysUp()
        {
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 2000)
            {
                if (!Native.Down(VK_SHIFT) && !Native.Down(VK_CONTROL) && !Native.Down(VK_MENU) && !Native.Down(VK_LWIN) && !Native.Down(VK_RWIN)) break;
                Thread.Sleep(10);
            }
            Thread.Sleep(30);
        }

        static void Combo(byte vk)
        {
            Native.keybd_event(VK_CONTROL, 0, 0, UIntPtr.Zero);
            Native.keybd_event(vk, 0, 0, UIntPtr.Zero);
            Native.keybd_event(vk, 0, 2, UIntPtr.Zero);
            Native.keybd_event(VK_CONTROL, 0, 2, UIntPtr.Zero);
        }

        static bool SetClip(string s)
        {
            for (int i = 0; i < 10; i++)
            {
                try { Clipboard.SetDataObject(s, true, 3, 50); return true; } catch { Thread.Sleep(50); }
            }
            Toast.Show("클립보드를 다른 프로그램이 쓰고 있어서 넣지 못했어요. 다시 눌러 주세요.");
            FailShake.Raise("단축키가 안 됐어요 · 클립보드가 바빠요");
            return false;
        }

        static string GetClipText()
        {
            for (int i = 0; i < 5; i++)
            {
                try { return Clipboard.ContainsText() ? Clipboard.GetText() : null; } catch { Thread.Sleep(40); }
            }
            return null;
        }

        static System.Windows.Forms.Timer restoreTimer;
        static string pendingOld;   // 되돌릴 차례를 기다리는 '처음 클립보드' (연달아 붙여 넣을 때 지키려고)

        public static void Paste(string text)
        {
            if (string.IsNullOrEmpty(text)) { Toast.Show("이 자리는 비어 있어요. 설정 > 자주 쓰는 문장에서 넣어 주세요."); FailShake.Raise("단축키가 안 됐어요 · 빈 자리예요"); return; }
            WaitKeysUp();
            bool restore = Store.GetBool("클립보드되돌리기", true);
            string old = restoreTimer != null ? pendingOld : (restore ? GetClipText() : null);
            pendingOld = old;
            if (!SetClip(text)) return;
            Combo(0x56); // V
            if (old != null)
            {
                if (restoreTimer != null) restoreTimer.Dispose();
                restoreTimer = new System.Windows.Forms.Timer();
                restoreTimer.Interval = 700;
                restoreTimer.Tick += delegate
                {
                    restoreTimer.Stop(); restoreTimer.Dispose(); restoreTimer = null;
                    try { Clipboard.SetDataObject(old, true, 3, 50); } catch { }
                };
                restoreTimer.Start();
            }
        }

        internal static bool Copy(string text) { return SetClip(text); }

        // 클립보드를 비우지 않고 복사의 발생 여부를 확인해요.
        internal static void ReadSelection(Action<string> completed)
        {
            WaitKeysUp();
            string original = GetClipText();
            uint before = Native.GetClipboardSequenceNumber();
            Combo(0x43);
            var watch = Stopwatch.StartNew();
            var read = new System.Windows.Forms.Timer { Interval = 25 };
            read.Tick += delegate
            {
                bool copied = Native.GetClipboardSequenceNumber() != before;
                if (!copied && watch.ElapsedMilliseconds < 600) return;
                read.Stop(); read.Dispose();
                string selected = copied ? GetClipText() : null;
                if (copied && original != null && selected != original) SetClip(original);
                completed(selected);
            };
            read.Start();
        }

        // 지금 고른(블록 잡은) 글자 가져오기. 못 가져오면 null
        public static string GetSelection()
        {
            WaitKeysUp();
            string old = GetClipText();
            try { Clipboard.Clear(); } catch { }
            Combo(0x43); // C
            Stopwatch sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < 700)
            {
                Application.DoEvents();
                string t = GetClipText();
                if (!string.IsNullOrEmpty(t)) return t;
                Thread.Sleep(20);
            }
            if (old != null) SetClip(old);
            return null;
        }
    }

    // ───────────────────────── 금액 한글 ─────────────────────────
    public static class Money
    {
        static readonly string[] D = { "", "일", "이", "삼", "사", "오", "육", "칠", "팔", "구" };
        static readonly string[] U = { "", "십", "백", "천" };
        static readonly string[] Big = { "", "만", "억", "조", "경" };

        public static string Hangul(long n, bool withIl)
        {
            if (n == 0) return "영";
            List<string> parts = new List<string>();
            int g = 0;
            while (n > 0)
            {
                int chunk = (int)(n % 10000);
                n /= 10000;
                if (chunk > 0)
                {
                    StringBuilder s = new StringBuilder();
                    int[] pow = { 1, 10, 100, 1000 };
                    for (int i = 3; i >= 0; i--)
                    {
                        int dig = (chunk / pow[i]) % 10;
                        if (dig == 0) continue;
                        if (dig == 1 && i > 0 && !withIl) s.Append(U[i]);
                        else s.Append(D[dig]).Append(U[i]);
                    }
                    parts.Insert(0, s.ToString() + Big[g]);
                }
                g++;
            }
            return string.Join("", parts.ToArray());
        }

        // "45648646", "45,648,646원" 같은 글자에서 숫자만 뽑음
        public static bool TryParse(string s, out long n)
        {
            n = 0;
            if (s == null) return false;
            string t = s.Trim();
            int dot = t.IndexOf('.');
            if (dot >= 0) t = t.Substring(0, dot);
            StringBuilder sb = new StringBuilder();
            foreach (char c in t) if (c >= '0' && c <= '9') sb.Append(c);
            if (sb.Length == 0 || sb.Length > 18) return false;
            return long.TryParse(sb.ToString(), out n);
        }

        public static string Make(long n)
        {
            return Make(n, Store.GetBool("금액일붙이기", false));
        }

        public static string Make(long n, bool withIl)
        {
            string fmt = Store.Get("금액모양", "금{숫자}원(금{한글}원)");
            string h = Hangul(n, withIl);
            return fmt.Replace("{숫자}", n.ToString("#,0", CultureInfo.InvariantCulture)).Replace("{한글}", h);
        }

        // 금액 넣기(숫자를 골라 바꾸거나 숫자 넣는 창)에서 '일백·일천·일원'처럼 '일'을 자동으로 붙일지 (처음엔 켜짐)
        public static bool AutoIl { get { return Store.GetBool("금액넣기일자동", true); } }

        // 금액 넣기 전용: 자동 켜짐이면 '일'을 붙이고, 꺼졌으면 예전처럼 '금액일붙이기' 설정을 따름
        public static string MakeForInput(long n)
        {
            return AutoIl ? Make(n, true) : Make(n);
        }
    }

    // ───────────────────────── 알림 말풍선 ─────────────────────────
    public class Toast : Form
    {
        static Toast current;
        string text;
        System.Windows.Forms.Timer life = new System.Windows.Forms.Timer();
        Action onClick;
        Image thumb;
        Rectangle thumbRect;

        // 캡처 미리보기: 찍은 그림을 작게 보여 줌 (그림은 토스트가 닫힐 때 정리)
        public static void ShowImage(string text, Image img, Action onClick, bool done = true, string file = null)
        {
            try
            {
                Retire();
                current = new Toast(text, onClick, img, done, file);
                current.Show();
            }
            catch (Exception e) { Store.Log("toast " + e.Message); }
        }

        // 효과 X: 캡처를 파일로 저장했을 때 · 알림 아래에 파일 이름·위치·[폴더 열기]가 있는 줄(문서 아이콘 모서리가 펴짐)
        public static void Saved(string text, string file, Image img = null, Action onClick = null)
        {
            try
            {
                Retire();
                current = new Toast(text, onClick, img, true, file);
                current.Show();
            }
            catch (Exception e) { Store.Log("toast " + e.Message); }
        }
        internal static Toast Current { get { return current != null && !current.IsDisposed ? current : null; } }   // 점검용
        internal static Action<string> OpenForTest;   // 시험이 진짜 탐색기를 열지 않게

        // 항목 822 · 말풍선 퐁: 처음 뜰 때만 96%→103%→100% + 투명→불투명(0.15초) · 기준점은 꼬리 쪽(아래 오른쪽 모서리)
        // 이미 말풍선이 떠 있는 중에 새 글이 오면(연달아·같은 말풍선 다시) 퐁 없이 글만 바뀐 새 말풍선이 바로 보여요
        internal const int PongMs = 150;
        internal const float PongMax = 1.03f;
        internal static float PongScale(float t)
        {
            if (t <= 0f) return 0.96f;
            if (t >= 1f) return 1f;
            const float peak = 0.6f;   // 0.09초에 103%
            if (t < peak) { float u = t / peak; return 0.96f + (PongMax - 0.96f) * (float)Math.Sin(u * Math.PI / 2); }
            float v = (t - peak) / (1f - peak);
            return PongMax - (PongMax - 1f) * (0.5f - 0.5f * (float)Math.Cos(v * Math.PI));
        }
        internal static float PongAlpha(float t) { return t <= 0f ? 0f : t >= 1f ? 1f : t; }
        static bool followNext;   // 방금 닫은 말풍선이 떠 있었으면 다음 말풍선은 퐁 없이
        static void Retire()
        {
            followNext = current != null && !current.IsDisposed && current.Visible;
            if (current != null && !current.IsDisposed) current.Close();
        }
        Size fullSize; int homeX; bool pongOn; long pongT0; System.Windows.Forms.Timer pongTick;
        internal bool HadPong { get { return pongOn; } }
        internal bool PongRunning { get { return pongTick != null && pongTick.Enabled; } }
        internal Size FullSize { get { return fullSize; } }
        void ApplyPong(float t)
        {
            float s = PongScale(t);
            int w = (int)Math.Floor(fullSize.Width * s + 0.0001f), h = (int)Math.Floor(fullSize.Height * s + 0.0001f);
            int right = homeX + fullSize.Width, bottom = home + fullSize.Height;
            SetBounds(right - w, bottom - h, w, h);
            Opacity = 0.995 * PongAlpha(t);
        }
        void StartPong()
        {
            pongT0 = Stopwatch.GetTimestamp();
            pongTick = new System.Windows.Forms.Timer { Interval = 12 };
            pongTick.Tick += delegate
            {
                double ms = (Stopwatch.GetTimestamp() - pongT0) * 1000.0 / Stopwatch.Frequency;
                if (IsDisposed) { pongTick.Stop(); return; }
                if (ms >= PongMs) { pongTick.Stop(); ApplyPong(1f); Invalidate(); return; }
                ApplyPong((float)(ms / PongMs)); Invalidate();
            };
            pongTick.Start();
        }

        // 효과 S: 창을 '항상 위'로 고정했을 때 · 글 앞에 작은 핀이 위에서 내려앉아요(끄면·못 쓰면 평범한 알림)
        public static void Pinned(string text)
        {
            try
            {
                Retire();
                if (IslandToastFx.TryShow(text, null, false, true)) return;
                current = new Toast(text, null, null, false, null, Anim.Can("pin"));
                current.Show();
            }
            catch (Exception e) { Store.Log("toast " + e.Message); }
        }
        internal float Pin { get { return pin; } }   // 점검용

        public static void Show(string text) { Show(text, null); }
        // 저장·복사·캡처가 잘 끝났을 때: 글 앞에 체크가 그려지는 알림
        public static void Done(string text, Action onClick = null) { Show(text, onClick, true); }
        public static void Show(string text, Action onClick) { Show(text, onClick, false); }
        static void Show(string text, Action onClick, bool done)
        {
            try
            {
                Retire();
                if (IslandToastFx.TryShow(text, onClick, done, false)) return;
                current = new Toast(text, onClick, null, done, null);
                current.Show();
            }
            catch (Exception e) { Store.Log("toast " + e.Message); }
        }

        float check = -1f;     // 체크 진행(-1 = 체크 없는 알림)
        float pin = -1f;       // 효과 S 핀 진행(-1 = 핀 없는 알림)
        int side, home;        // 체크 한 변 · 다 올라온 위치
        string savedFile; Rectangle fileRow, openRect; float fold = 1f;   // 효과 X
        System.Windows.Forms.Timer foldTick; long foldT0; int foldTotal; ToolTip fileTip;
        internal string SavedFile { get { return savedFile; } }
        internal Rectangle OpenRect { get { return openRect; } }
        internal Rectangle FileRow { get { return fileRow; } }
        internal float Fold { get { return fold; } }
        internal bool FoldTimerOn { get { return foldTick != null && foldTick.Enabled; } }
        int[] seams; int seamH; float seamT = 1f;   // 9차 · 이어붙인 자리 빛(긴 화면 캡처 미리보기에만)
        internal float SeamProgress { get { return seamT; } }
        internal int SeamCount { get { return seams == null ? 0 : seams.Length; } }
        Toast(string text, Action click, Image img, bool done, string file, bool pinned = false)
        {
            this.text = text; onClick = click; thumb = img; check = done ? 0f : -1f; savedFile = file; pin = pinned ? 0f : -1f;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual; BackColor = Theme.Header; DoubleBuffered = true;
            Font = Theme.Font(10f);
            Size sz;
            using (Graphics g = CreateGraphics()) sz = TextRenderer.MeasureText(g, text, Font, new Size(420, 400), TextFormatFlags.WordBreak);
            side = done || pinned ? Math.Max(16, Font.Height) : 0;
            Size = new Size(Math.Max(220, sz.Width + 40 + (done || pinned ? side + 8 : 0)), sz.Height + 30);
            if (thumb != null)
            {
                float sc = Math.Min(1f, Math.Min(260f / thumb.Width, 160f / thumb.Height));
                int tw = Math.Max(1, (int)(thumb.Width * sc)), th = Math.Max(1, (int)(thumb.Height * sc));
                thumbRect = new Rectangle(18, 14, tw, th);
                Size = new Size(Math.Max(Width, tw + 36), th + sz.Height + 44);
                if (SeamGlow.PendingSeams != null && SeamGlow.PendingHeight == thumb.Height) { seams = SeamGlow.PendingSeams; seamH = thumb.Height; }
                SeamGlow.PendingSeams = null;
            }
            if (savedFile != null)
            {
                int rowH = 54;
                Size = new Size(Math.Max(Width, 420), Height + rowH + 12);
                fileRow = new Rectangle(14, Height - rowH - 10, Width - 28, rowH);
                openRect = new Rectangle(fileRow.Right - 104, fileRow.Y + (rowH - 30) / 2, 94, 30);
            }
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            home = wa.Bottom - Height - 16;
            Location = new Point(wa.Right - Width - 16, home);
            fullSize = Size; homeX = Left;
            pongOn = !followNext && Anim.Can("open"); followNext = false;   // 항목 822 · 연달아 뜨는 말풍선은 퐁 없이 바로
            if (pongOn) { Opacity = 0; ApplyPong(0f); }
            life.Interval = savedFile != null ? 7000 : thumb != null ? 4500 : (onClick != null ? 6000 : 2800);
            // 1 로 두면 겹친 창 모양이 바뀌며 깜빡일 수 있어 0.995 까지만
            life.Tick += delegate { life.Stop(); Anim.Run(this, "open", 150, t => { if (Anim.Can("open")) { Opacity = 0.995 * (1 - t); Top = home + (int)(6 * t); } }, Close); };
            life.Start();
            MouseClick += delegate(object s, MouseEventArgs me) { ClickAt(me.Location); };
            Cursor = onClick != null ? Cursors.Hand : Cursors.Default;
            if (savedFile != null)
            {
                MouseMove += delegate(object s, MouseEventArgs me) { Cursor = openRect.Contains(me.Location) || onClick != null ? Cursors.Hand : Cursors.Default; };
                fileTip = new ToolTip();
                fileTip.SetToolTip(this, "저장한 파일: " + file + "\n오른쪽 [폴더 열기]를 누르면 그 파일이 있는 폴더가 열려요. 다른 곳을 누르면 알림이 닫혀요.");
            }
        }

        // 효과 X: [폴더 열기]를 누르면 저장한 파일이 있는 폴더를 열고, 다른 곳을 누르면 예전처럼 알림만 닫아요(true = 폴더 열기)
        internal bool ClickAt(Point p)
        {
            if (savedFile != null && openRect.Contains(p)) { string f = savedFile; Close(); OpenFolder(f); return true; }
            Close(); if (onClick != null) onClick();
            return false;
        }
        static void OpenFolder(string file)
        {
            if (OpenForTest != null) { OpenForTest(file); return; }
            try { Process.Start("explorer.exe", "/select,\"" + file + "\""); } catch (Exception ex) { Store.Log("폴더 열기 " + ex.Message); }
        }
        void StartFold()
        {
            if (!Anim.Can("filesave")) { fold = 1f; return; }   // 끄면 모서리는 처음부터 펴진 채
            fold = 0f; foldTotal = Fx.Ms(FileFoldFx.Ms); foldT0 = Stopwatch.GetTimestamp();
            foldTick = new System.Windows.Forms.Timer { Interval = 16 };
            foldTick.Tick += delegate
            {
                double e = (Stopwatch.GetTimestamp() - foldT0) * 1000.0 / Stopwatch.Frequency;
                if (e >= foldTotal || !Motion.On("filesave") || IsDisposed) { fold = 1f; foldTick.Stop(); }
                else fold = Fx.Ease((float)(e / foldTotal));
                Invalidate(fileRow);
            };
            foldTick.Start();
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (pongOn) StartPong();
            if (check >= 0f) Anim.Run(this, "done", 240, t => { check = t; Invalidate(); });
            if (pin >= 0f) Anim.Run(this, "pin", PinFx.Ms, t => { pin = t; Invalidate(); });
            if (savedFile != null) StartFold();
            if (seams != null) { seamT = 0f; Anim.Run(this, "seamglow", SeamGlow.Ms, t => { seamT = t; Invalidate(thumbRect); }); }   // 9차 · 이어붙인 자리에 가는 선이 한 번 빛나요
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE; return cp; }
        }
        void DrawFile(Graphics g)
        {
            Color rowBack = PhoneUi.Look.Mix(Theme.Header, Color.White, 0.14);
            PhoneUi.Look.FillRound(g, rowBack, fileRow, 10);
            FileFoldFx.Draw(g, new RectangleF(fileRow.X + 14, fileRow.Y + (fileRow.Height - 30) / 2f, 22, 30), fold, Color.White);
            int tx = fileRow.X + 48, tw = openRect.Left - tx - 8;
            using (Font bold = Theme.Bold(9.5f), small = Theme.Font(8.5f))
            {
                TextRenderer.DrawText(g, Path.GetFileName(savedFile), bold, new Rectangle(tx, fileRow.Y + 7, tw, 20), Color.White,
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
                TextRenderer.DrawText(g, Path.GetDirectoryName(savedFile), small, new Rectangle(tx, fileRow.Y + 28, tw, 18), Color.FromArgb(222, 232, 238),
                    TextFormatFlags.PathEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.Left);
            }
            PhoneUi.Look.FillRound(g, Color.White, openRect, 8);
            using (Font bold = Theme.Bold(9.5f))
                TextRenderer.DrawText(g, "폴더 열기", bold, openRect, Theme.Header, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            if (pongOn && (Width != fullSize.Width || Height != fullSize.Height))   // 퐁 도중: 완성 그림을 만들어 지금 크기로 줄여·늘려 그려요(글이 잘리지 않게)
            {
                using (var bmp = new Bitmap(Math.Max(1, fullSize.Width), Math.Max(1, fullSize.Height)))
                {
                    using (Graphics bg = Graphics.FromImage(bmp)) { bg.Clear(BackColor); PaintAll(bg); }
                    e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    using (var ia = new System.Drawing.Imaging.ImageAttributes())
                    {
                        ia.SetWrapMode(WrapMode.TileFlipXY);
                        e.Graphics.DrawImage(bmp, new Rectangle(0, 0, Width, Height), 0, 0, bmp.Width, bmp.Height, GraphicsUnit.Pixel, ia);
                    }
                }
                return;
            }
            PaintAll(e.Graphics);
        }
        void PaintAll(Graphics g)
        {
            int Width = fullSize.Width, Height = fullSize.Height;
            using (var accent = new SolidBrush(Theme.Accent)) g.FillRectangle(accent, 0, 0, 5, Height);   // 효과 S 점검: 프레임마다 새 붓이 쌓이지 않게 바로 치워요
            int ty = 15;
            if (thumb != null)
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(thumb, thumbRect);
                using (Pen p = new Pen(Color.FromArgb(90, 255, 255, 255))) g.DrawRectangle(p, thumbRect);
                if (seams != null && seamT < 1f) SeamGlow.Draw(g, thumbRect, seams, seamH, seamT);   // 9차 · 이어붙인 자리 빛(미리보기에만 · 저장 그림엔 없음)
                ty = thumbRect.Bottom + 10;
            }
            int tx = 18;
            if (check >= 0f) { Anim.DrawCheck(g, Color.White, 16, ty, side, check); tx = 16 + side + 8; }
            else if (pin >= 0f) { PinFx.Draw(g, Color.White, 16, ty, side, pin); tx = 16 + side + 8; }
            TextRenderer.DrawText(g, text, Font, new Rectangle(tx, ty, Width - tx - 12, (savedFile != null ? fileRow.Y : Height) - ty - 5), Color.White, TextFormatFlags.WordBreak);
            if (savedFile != null) DrawFile(g);
        }
        protected override void Dispose(bool d) { if (d) { life.Dispose(); if (pongTick != null) pongTick.Dispose(); if (foldTick != null) foldTick.Dispose(); if (fileTip != null) fileTip.Dispose(); if (thumb != null) thumb.Dispose(); } base.Dispose(d); }
    }

    // ───────────────────────── '복사됨' 작은 표시 ─────────────────────────
    // 누른 자리 바로 옆에 1초쯤 떴다가 사라져요. 창을 가리지 않고 포커스도 뺏지 않아요.
    public class CopiedBadge : Form
    {
        static CopiedBadge current;
        System.Windows.Forms.Timer life = new System.Windows.Forms.Timer { Interval = 1140 };   // 그리기 240 + 머묾 900
        string text;
        float check = -1f;
        public static void ShowAt(Point screen, string text)
        {
            try
            {
                if (current != null && !current.IsDisposed) current.Close();
                current = new CopiedBadge(screen, text ?? "✓ 복사됨");
                current.Show();
            }
            catch (Exception e) { Store.Log("badge " + e.Message); }
        }
        CopiedBadge(Point at, string text)
        {
            if (text.StartsWith("✓ ")) { check = 0f; text = text.Substring(2); }
            this.text = text;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual; BackColor = Theme.Accent; DoubleBuffered = true;
            Font = Theme.Bold(9.5f);
            Size sz = TextRenderer.MeasureText(text, Font);
            Size = new Size(sz.Width + 20 + (check >= 0f ? sz.Height + 4 : 0), sz.Height + 10);
            Rectangle wa = Screen.FromPoint(at).WorkingArea;
            Location = new Point(Math.Min(at.X + 14, wa.Right - Width), Math.Max(wa.Top, at.Y - Height - 6));
            life.Tick += delegate { life.Stop(); Close(); };
            life.Start();
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE; return cp; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            int lead = 0;
            if (check >= 0f) { lead = Height - 6; Anim.DrawCheck(e.Graphics, Color.White, 8, (Height - (lead - 4)) / 2f, lead - 4, check); }
            TextRenderer.DrawText(e.Graphics, text, Font, new Rectangle(lead, 0, Width - lead, Height), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (check >= 0f) Anim.Run(this, "done", 240, t => { check = t; Invalidate(); });
        }
        protected override void Dispose(bool d) { if (d) life.Dispose(); base.Dispose(d); }
    }

    // ───────── 부드럽게 ─────────
    // 목록 화면을 만든 뒤 한 번 훑어서: 버튼은 C안 둥근 단색 · 입력칸·목록은 바탕에 녹는 색 · 표 머리와 표 안 버튼도 둥글고 연하게.
    // 밝게/어둡게 모드 둘 다 같은 규칙(Theme 색)을 써요.
    public static class Soft
    {
        public static Color Field { get { return Theme.Dark ? Color.FromArgb(40, 45, 53) : Color.White; } }
        public static Color Second { get { return Theme.Dark ? Color.FromArgb(47, 53, 62) : Color.FromArgb(232, 237, 241); } }
        static readonly HashSet<Control> done = new HashSet<Control>();

        static readonly HashSet<Form> seen = new HashSet<Form>();
        // 설명 풍선은 창마다 따로 만들고, 창이 닫히거나 없어지면 치워요(하나를 같이 쓰면 닫은 창의 버튼이 계속 붙잡혀 쌓였음)
        internal static readonly Dictionary<Form, ToolTip> windowTips = new Dictionary<Form, ToolTip>();
        internal static void AddWindowTips(Form f)
        {
            if (f == null || f.IsDisposed || windowTips.ContainsKey(f)) return;
            var tips = new ToolTip { AutoPopDelay = 15000, InitialDelay = 400 };
            HelpTable.Attach(f, tips);
            windowTips[f] = tips;
            f.Disposed += delegate { DropWindowTips(f); };
            f.FormClosed += delegate { DropWindowTips(f); };
        }
        internal static void DropWindowTips(Form f)
        {
            ToolTip tips;
            if (!windowTips.TryGetValue(f, out tips)) return;
            windowTips.Remove(f);
            HelpTable.Forget(tips);
            tips.Dispose();
        }
        static System.Windows.Forms.Timer watch;
        // 열린 창을 0.4초마다 살펴 새 창이면 한 번 부드럽게 칠해요(창 몇 개뿐이라 가벼움).
        public static void Watch()
        {
            if (watch != null) return;
            watch = new System.Windows.Forms.Timer { Interval = 400 };
            watch.Tick += delegate
            {
                foreach (Form f in Application.OpenForms)
                {
                    if (f.Visible) Skin(f);
                }
            };
            watch.Start();
        }

        // 자기 모양을 직접 그리는 컨트롤(한 가족 틀 단추)은 덧칠하지 않아요
        internal static void Keep(Control c) { if (done.Add(c)) c.Disposed += delegate { done.Remove(c); }; }

        // 창 하나에 한 번 스킨 입히기
        public static void Skin(Form f)
        {
            if (seen.Contains(f)) return;
            seen.Add(f);
            f.FormClosed += delegate { seen.Remove(f); };
            if (f is PickerForm || f is SettingsForm || f.FormBorderStyle == FormBorderStyle.None) return;   // 설정 창은 자기 어두운 디자인 그대로(11/29 사이드바 흰 글자 사고) · 녹화 띠·실행 막대·캡처 같은 떠 있는 창은 원래 디자인 그대로
            // 12/3: 바탕색을 안 정한 창(일일 기록·실행 조건·그룹 편집·현장 기록·사용할 기능)은 바탕까지. 예전엔 글자색만 바뀌어 어두운 모드에서 안 보였음
            bool plain = f.BackColor == SystemColors.Control;
            if (plain) { f.BackColor = Theme.Back; if (f.ForeColor == SystemColors.ControlText) f.ForeColor = Theme.Ink; }
            Apply(f, plain);
            if (!(f is MainForm)) AddWindowTips(f);
            WidenForRows(f);
            f.Invalidate(true);
        }

        // 아이콘을 넣어 넓어진 버튼 줄이 창 밖으로 잘리면 창을 그만큼 넓힘(화면 폭 안에서)
        static void WidenForRows(Form f)
        {
            if (f.FormBorderStyle != FormBorderStyle.Sizable && f.FormBorderStyle != FormBorderStyle.SizableToolWindow) return;
            int over = 0;
            var stack = new Stack<Control>(); stack.Push(f);
            while (stack.Count > 0)
            {
                Control c = stack.Pop();
                var flow = c as FlowLayoutPanel;
                if (flow != null && !flow.WrapContents && flow.Visible) over = Math.Max(over, flow.PreferredSize.Width - flow.ClientSize.Width);
                foreach (Control k in c.Controls) stack.Push(k);
            }
            if (over <= 0) return;
            int max = Screen.FromControl(f).WorkingArea.Width - 20;
            f.Width = Math.Min(max, f.Width + over + 12);
        }
        public static void Apply(Control root) { Apply(root, true); }
        // panels=false: 판 바탕색은 그대로 둠(창마다 자기 색 디자인이 있어서 · 버튼·입력칸·표만 부드럽게)
        public static void Apply(Control root, bool panels)
        {
            if (root == null || SystemInformation.HighContrast || root is PhoneUi.RoundCard || root is PhoneUi.Tile) return;   // 홈 카드 안은 이미 자기 디자인
            One(root, panels);
            foreach (Control c in root.Controls.Cast<Control>().ToArray()) Apply(c, panels);
        }

        static bool Near(Color a, Color b) { return Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B) < 40; }
        static bool Plain(Color c) { return c == SystemColors.Control || c == SystemColors.Window || c == Color.White || c == Theme.Panel; }

        [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)] static extern int SetWindowTheme(IntPtr window, string app, string ids);
        // 어두운 모드에서 Windows 스크롤 막대만 흰색으로 남던 것(스크롤이 생기는 칸에만)
        internal static void DarkBar(Control c)
        {
            if (!Theme.Dark || SystemInformation.HighContrast) return;
            EventHandler on = delegate { try { SetWindowTheme(c.Handle, "DarkMode_Explorer", null); } catch { } };
            if (c.IsHandleCreated) on(c, EventArgs.Empty);
            c.HandleCreated += on;
        }
        static void One(Control c, bool panels)
        {
            if (done.Contains(c)) return;
            var area = c as ScrollableControl;
            var text = c as TextBox;
            if ((area != null && area.AutoScroll) || c is ScrollBar || c is ListBox || (text != null && text.Multiline)) DarkBar(c);
            if (c is PhoneUi.PillButton || c is PhoneUi.Tile || c is PhoneUi.RoundCard) return;
            if (c is Button && !(c is ShortcutChip)) { Style((Button)c); return; }
            done.Add(c);
            c.Disposed += delegate { done.Remove(c); };
            if (c is ShortcutChip) return;
            var lv = c as ListView;
            if (lv != null) { SoftList(lv); return; }
            if (c is TextBoxBase || c is ListBox || c is ComboBox || c is NumericUpDown)
            {
                c.BackColor = Field; c.ForeColor = Theme.Ink;
                var single = c as TextBox;
                // 숫자 칸 속 글자 칸(UpDownEdit)은 감싸지 않음 — 판 속에 판이 생겨 안쪽 테두리·숫자 잘림이 났던 원인(11/29 3차)
                bool wrap = !(c.Parent is DataGridView) && !(c.Parent is RoundField) && !(c.Parent is UpDownBase) &&
                    ((single != null && !single.Multiline) || c is NumericUpDown);   // 숫자 칸: 판을 넓혀 원래 숫자 자리 그대로 + 직접 그린 ▲▼
                if (wrap)
                {
                    if (single != null) single.BorderStyle = BorderStyle.None;
                    var nud = c as NumericUpDown;
                    if (nud != null) { nud.BorderStyle = BorderStyle.None; nud.TextAlign = HorizontalAlignment.Left; }   // 좁은 칸에서도 숫자가 보이게 왼쪽 정렬
                }
                var tb = c as TextBoxBase;
                if (tb != null && tb.BorderStyle == BorderStyle.Fixed3D) tb.BorderStyle = BorderStyle.FixedSingle;
                var lb = c as ListBox;
                if (lb != null && lb.BorderStyle == BorderStyle.Fixed3D) lb.BorderStyle = BorderStyle.FixedSingle;
                var cb = c as ComboBox;
                if (cb != null && cb.DrawMode == DrawMode.Normal)
                {
                    cb.FlatStyle = FlatStyle.Flat;
                    cb.DrawMode = DrawMode.OwnerDrawFixed;
                    cb.DrawItem += delegate(object s, DrawItemEventArgs e)
                    {
                        bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                        using (var b = new SolidBrush(sel ? Theme.AccentSoft : Field)) e.Graphics.FillRectangle(b, e.Bounds);
                        if (e.Index >= 0)
                            TextRenderer.DrawText(e.Graphics, cb.GetItemText(cb.Items[e.Index]), cb.Font, new Rectangle(e.Bounds.X + 3, e.Bounds.Y, e.Bounds.Width - 4, e.Bounds.Height),
                                sel && !Theme.Dark ? Theme.Ink : Theme.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    };
                }
                if (cb != null && cb.DropDownStyle == ComboBoxStyle.DropDownList) ComboPainter.Attach(cb);   // 고르기 칸은 덮어 그리기
                if (wrap) RoundField.Wrap(c);
                return;
            }
            if (c is Label || c is CheckBox || c is RadioButton)
            {
                if (Theme.Dark && c.ForeColor.GetBrightness() < 0.5f) c.ForeColor = Theme.Ink;
                if (c.BackColor == SystemColors.Control) c.BackColor = Color.Transparent;
                return;
            }
            if (panels && (c is Panel || c is TableLayoutPanel || c is FlowLayoutPanel || c is GroupBox) && (c.BackColor == SystemColors.Control || (Theme.Dark && c.BackColor == Color.White)))
                c.BackColor = Theme.Back;
        }

        // 표(목록) — 테두리 없이, 머리는 연한 띠 + 회색 굵은 글자
        static void SoftList(ListView lv)
        {
            lv.BackColor = Field; lv.ForeColor = Theme.Ink; lv.BorderStyle = BorderStyle.None;
            if (lv.View != View.Details) return;
            lv.OwnerDraw = true;
            lv.DrawColumnHeader += delegate(object s, DrawListViewColumnHeaderEventArgs e)
            {
                using (var b = new SolidBrush(Second)) e.Graphics.FillRectangle(b, e.Bounds);
                using (var f = Theme.Bold(9f * Theme.Zoom))
                    TextRenderer.DrawText(e.Graphics, e.Header.Text, f, new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 8, e.Bounds.Height), Theme.Sub,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
            lv.DrawItem += delegate(object s, DrawListViewItemEventArgs e) { e.DrawDefault = !e.Item.Selected; };   // 고른 줄은 아래 칸 그리기에서 연한 띠로
            // 마지막 열이 남은 폭을 채워 머리 오른쪽에 흰 빈칸이 안 생기게
            EventHandler fit = delegate { if (lv.Columns.Count > 0 && lv.IsHandleCreated) lv.Columns[lv.Columns.Count - 1].Width = -2; };
            lv.Resize += fit; lv.HandleCreated += fit; fit(null, EventArgs.Empty);
            lv.DrawSubItem += delegate(object s, DrawListViewSubItemEventArgs e)
            {
                if (!e.Item.Selected) { e.DrawDefault = true; return; }
                Color fill = lv.Focused ? PhoneUi.Look.Mix(Theme.Accent, Field, Theme.Dark ? 0.55 : 0.75) : Second;
                using (var b = new SolidBrush(fill)) e.Graphics.FillRectangle(b, e.Bounds);
                TextRenderer.DrawText(e.Graphics, e.SubItem.Text, lv.Font, new Rectangle(e.Bounds.X + 4, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height), e.Item.UseItemStyleForSubItems ? Theme.Ink : e.SubItem.ForeColor,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            };
        }

        // 표 안 버튼 칸(복사·찾기·열어 보기)도 둥근 알약으로
        public static void SoftGrid(DataGridView g)
        {
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersDefaultCellStyle.BackColor = Second;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Second;
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Sub;
            g.CellPainting += delegate(object s, DataGridViewCellPaintingEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex < 0 || !(g.Columns[e.ColumnIndex] is DataGridViewButtonColumn)) return;
                e.PaintBackground(e.CellBounds, false);
                Rectangle r = Rectangle.Inflate(e.CellBounds, -5, -5);
                if (r.Width < 8 || r.Height < 8) return;
                bool hot = g.RectangleToScreen(e.CellBounds).Contains(Control.MousePosition);
                Color fill, ink, icon;
                PhoneUi.CButton.Tones(PhoneUi.Kind.Quiet, hot, false, true, out fill, out ink, out icon);
                PhoneUi.Look.FillRound(e.Graphics, fill, r, r.Height / 4f);
                string text = Convert.ToString(e.FormattedValue);
                using (var f = Theme.Bold(9f * Theme.Zoom))
                    TextRenderer.DrawText(e.Graphics, text, f, r, ink,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                e.Handled = true;
            };
            // 12/3: 표 안 고르기 칸이 어두운 모드에서 흰 칸으로 남던 것
            g.ColumnAdded += delegate(object s, DataGridViewColumnEventArgs e)
            {
                var combo = e.Column as DataGridViewComboBoxColumn;
                if (combo == null) return;
                combo.FlatStyle = FlatStyle.Flat;
                combo.DefaultCellStyle.BackColor = Field; combo.DefaultCellStyle.ForeColor = Theme.Ink;
            };
            g.EditingControlShowing += delegate(object s, DataGridViewEditingControlShowingEventArgs e)
            {
                var box = e.Control as ComboBox;
                if (box != null) { box.BackColor = Field; box.ForeColor = Theme.Ink; }
            };
            g.CellMouseEnter += delegate(object s, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0) g.InvalidateCell(e.ColumnIndex, e.RowIndex); };
            g.CellMouseLeave += delegate(object s, DataGridViewCellEventArgs e) { if (e.RowIndex >= 0) g.InvalidateCell(e.ColumnIndex, e.RowIndex); };
        }

        // 버튼 종류(12/7 C안): 주 = 창에 하나 · 위험 = 지우기·덮어쓰기 · 조용 = 곁가지 · 나머지 보통. 색 가짓수를 줄임.
        internal sealed class Spec { public PhoneUi.Kind? Kind; public string Icon; }   // Icon: null = 글에서 고름 · "" = 없음
        static readonly ConditionalWeakTable<Button, Spec> specs = new ConditionalWeakTable<Button, Spec>();
        internal static Spec SpecOf(Button b) { return specs.GetValue(b, k => new Spec()); }
        internal static void Set(Button b, PhoneUi.Kind? kind, string icon = null) { var s = SpecOf(b); s.Kind = kind; s.Icon = icon; Style(b); b.Invalidate(); }

        // 글과 원래 바탕색으로 종류를 정함. null = 자기 색을 가진 버튼(녹화 띠 등)은 색을 그대로 둠
        static PhoneUi.Kind? KindOf(string text, Color baseColor, Color back)
        {
            string t = (text ?? "").Replace(" ", "");
            bool main = baseColor.ToArgb() == Theme.Accent.ToArgb();
            if (!main && !Plain(baseColor) && !Near(baseColor, back) && !Near(baseColor, Second)) return null;
            if (t.Contains("삭제") || t.Contains("지우기") || t.Contains("비우기") || t.Contains("덮어")) return PhoneUi.Kind.Danger;
            if (main || t == "저장" || t == "확인") return PhoneUi.Kind.Primary;
            if (t.StartsWith("기본값")) return PhoneUi.Kind.Quiet;
            return PhoneUi.Kind.Normal;
        }

        internal struct ButtonLook { public Color Fill, Ink, IconInk; public PhoneUi.Kind? Kind; }

        // 둥근 버튼 한 상태(쉼·올림·누름·꺼짐)의 바탕색과 글자색
        internal static ButtonLook LookOf(string text, Color baseColor, Color foreColor, Color back, bool hover, bool down, bool enabled, PhoneUi.Kind? chosen = null)
        {
            PhoneUi.Kind? kind = chosen ?? KindOf(text, baseColor, back);
            Color fill, ink, icon;
            if (kind == null && enabled && !SystemInformation.HighContrast)
            {
                fill = down ? Theme.Pushed(baseColor, foreColor) : hover ? Theme.Hovered(baseColor, foreColor) : baseColor;
                ink = foreColor; icon = foreColor;
            }
            else PhoneUi.CButton.Tones(kind ?? PhoneUi.Kind.Normal, hover, down, enabled, out fill, out ink, out icon);
            return new ButtonLook { Fill = fill, Ink = ink, IconInk = icon, Kind = kind };
        }

        static string IconOf(Button b) { return SpecOf(b).Icon ?? PhoneUi.Icons.For(b.Text); }

        // 줄 세우는 판 안·자동 크기 버튼은 아이콘+굵은 글이 다 보이게 넓힘
        static void Fit(Button b)
        {
            if (!(b.Parent is FlowLayoutPanel) && !b.AutoSize) return;
            int need = PhoneUi.CButton.WantWidth(b.Text, b.Font, IconOf(b));
            if (b.Width < need) { b.AutoSize = false; b.MinimumSize = new Size(need, b.MinimumSize.Height); b.Width = need; }
        }

        // 버튼 하나에 C안 모양 입히기(한 번만). Ui.MainButton/SubButton 은 만들 때 바로, 그 밖에는 창을 훑을 때.
        internal static void Style(Button b)
        {
            if (!done.Add(b)) { Fit(b); return; }
            b.Disposed += delegate { done.Remove(b); };
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            bool hover = false, down = false;
            float sheen = -1f;
            BtnFx fx = new BtnFx();   // 12/19 올림 효과 4종(물결·들림·아이콘 통통·아래 줄)
            b.MouseEnter += delegate
            {
                hover = true; b.Invalidate();
                if (b.Enabled && BtnFx.Usable(b)) { fx.Enter(b); return; }   // 올림 효과가 켜져 있으면 빛 스침은 쓰지 않아요
                PhoneUi.Kind? k = LookOf(b.Text, b.BackColor, b.ForeColor, PhoneUi.Look.ParentBack(b), false, false, true, SpecOf(b).Kind).Kind;
                if (b.Enabled && (k == PhoneUi.Kind.Primary || k == PhoneUi.Kind.Normal || k == PhoneUi.Kind.Quiet)) Anim.Sheen(b, v => sheen = v);
            };
            b.MouseLeave += delegate { hover = false; down = false; b.Invalidate(); if (fx.Any) fx.Leave(b); };
            b.MouseDown += delegate { down = true; b.Invalidate(); };
            b.MouseUp += delegate { down = false; b.Invalidate(); };
            b.TextChanged += delegate { b.Invalidate(); };
            b.ParentChanged += delegate { Fit(b); };
            Fit(b);
            b.Paint += delegate(object s, PaintEventArgs e)
            {
                Color back = PhoneUi.Look.ParentBack(b);
                ButtonLook look = LookOf(b.Text, b.BackColor, b.ForeColor, back, hover, down, b.Enabled, SpecOf(b).Kind);
                bool on = look.Kind == PhoneUi.Kind.On;
                bool white = look.Kind != PhoneUi.Kind.Normal && look.Kind != PhoneUi.Kind.Quiet;
                if (BtnFx.Usable(b))
                {
                    ButtonLook lit = LookOf(b.Text, b.BackColor, b.ForeColor, back, true, down, b.Enabled, SpecOf(b).Kind);
                    fx.Paint(e.Graphics, b, look, lit, back, IconOf(b), down && b.Enabled, on, white);
                    return;
                }
                if (fx.Any) fx.Reset();
                PhoneUi.CButton.Draw(e.Graphics, b.ClientSize, back, look.Fill, look.Ink, look.IconInk, b.Text, b.Font,
                    IconOf(b), down && b.Enabled, b.Focused, on, white, sheen, look.Kind == PhoneUi.Kind.Primary ? 60 : 40);
            };
        }
    }

    // ───────── 둥근 입력칸 ─────────
    // 글 칸 · 숫자 칸 · 고르기 칸을 둥근 판에 넣고, Windows 기본 테두리·화살표는 가리고 직접 그린 ▲▼ / ⌄ 를 씀.
    // 원래 칸(컨트롤)은 그대로 안에 있어 값 읽기·이벤트는 예전 코드 그대로 동작.
    public class RoundField : Panel
    {
        readonly Control inner;
        readonly Panel clip = new Panel();
        readonly NumericUpDown number;
        readonly ComboBox combo;
        int hot = -1;   // 0=위 1=아래 2=펼치기
        int natural;    // 숫자 칸의 원래 폭
        int native = 16; // Windows ▲▼ 폭(숨김)

        int Arrows { get { return number != null ? (int)(12 * Theme.Zoom) : combo != null ? (int)(20 * Theme.Zoom) : 0; } }

        public RoundField(Control c)
        {
            inner = c;
            number = c as NumericUpDown;
            combo = c as ComboBox;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Soft.Field;
            Cursor = Cursors.IBeam;
            clip.BackColor = Soft.Field;
            Controls.Add(clip);
            c.Enter += delegate { Invalidate(); };
            c.Leave += delegate { Invalidate(); };
            c.EnabledChanged += delegate { Invalidate(); };
            if (combo != null) Cursor = Cursors.Hand;
            if (number != null || combo != null) Cursor = Cursors.Default;
        }

        // 원래 칸 자리에 끼워 넣기
        public static void Wrap(Control c)
        {
            Control parent = c.Parent;
            if (parent == null || c.Parent is RoundField || c.Parent is Panel && c.Parent.Parent is RoundField) return;
            var box = new RoundField(c);
            int index = parent.Controls.GetChildIndex(c);
            box.Bounds = c.Bounds; box.Dock = c.Dock; box.Anchor = c.Anchor; box.Margin = c.Margin;
            var nud = c as NumericUpDown;
            if (nud != null)
            {
                // Windows ▲▼(오른쪽 약 16px)를 숨기고, 그만큼 숫자 자리는 그대로 둔 채 판에 직접 그린 ▲▼를 붙임
                int native = nud.Controls.Count > 0 ? nud.Controls[0].Width : 16;
                if (nud.Controls.Count > 0) nud.Controls[0].Visible = false;
                box.native = native;
                box.natural = nud.Width;
                box.Width = nud.Width - native + 8 + 8 + 1 + box.Arrows;   // 숫자 칸을 8px 넓혀 숫자가 끝까지 보이게
            }
            box.Visible = c.Visible; box.TabIndex = c.TabIndex;
            if (box.Height < 26) box.Height = 26;
            var table = parent as TableLayoutPanel;
            TableLayoutPanelCellPosition cell = table != null ? table.GetCellPosition(c) : default(TableLayoutPanelCellPosition);
            int span = table != null ? table.GetColumnSpan(c) : 1;
            parent.SuspendLayout();
            parent.Controls.Add(box);
            parent.Controls.SetChildIndex(box, index);
            if (table != null) { table.SetCellPosition(box, cell); table.SetColumnSpan(box, span); }
            // 예전 코드가 칸을 숨기거나 보이면 둥근 판도 같이 (부모가 숨어도 칸 자신의 '보이기' 값만 봄)
            var getState = typeof(Control).GetMethod("GetState", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            c.VisibleChanged += delegate { try { box.Visible = (bool)getState.Invoke(c, new object[] { 2 }); } catch { } };
            box.clip.Controls.Add(c);
            c.Dock = DockStyle.None; c.Anchor = AnchorStyles.Left | AnchorStyles.Top;
            c.Margin = Padding.Empty;
            parent.ResumeLayout();
            box.LayoutInner();
            box.Resize += delegate { box.LayoutInner(); };
        }

        void LayoutInner()
        {
            int padX = number != null ? 8 : 8, arrows = Arrows;
            clip.SetBounds(padX, 2, Math.Max(4, Width - padX - (number != null ? 1 : 2) - arrows), Math.Max(4, Height - 4));
            if (combo != null) { int want = Math.Max(combo.Font.Height + 2, clip.Height - 2); if (combo.ItemHeight != want) combo.ItemHeight = want; }   // 고르기 칸을 판보다 살짝 크게 → 테두리가 잘려 안 보임
            if (number != null && number.Controls.Count > 0 && number.Controls[0].Visible) number.Controls[0].Visible = false;   // Windows ▲▼ 숨김(직접 그린 ▲▼ 사용)
            int h = inner.Height;
            int y = (clip.Height - h) / 2;   // 칸이 판보다 크면 위아래 테두리가 잘려 나가게 가운데
            // 숫자 칸·고르기 칸은 Windows 화살표가 판 밖으로 잘려 나가게 더 넓게
            int extra = combo != null ? SystemInformation.VerticalScrollBarWidth + 10 : 0;
            int left = combo != null ? -3 : -1;   // 고르기 칸의 왼쪽 테두리도 가림
            // 숫자 칸: 숨긴 Windows ▲▼ 자리까지 판 밖으로 밀어내 안쪽 이음매 줄이 안 보이게(11/29 3차)
            inner.SetBounds(left, y, number != null ? clip.Width - left + native + 4 : clip.Width + extra - left, h);
            // 숫자 칸: 안쪽 글자 칸(Edit)만 보이게 맞춤 → Windows가 칠한 옅은 안쪽 테두리가 판 밖으로
            Control edit = number != null && number.Controls.Count > 1 ? number.Controls[1] : null;
            if (edit != null && edit.Height > 4)
            {
                int eh = Math.Min(Math.Min(edit.Height, number.Font.Height + 1), Height - 4);   // 글자 높이만큼만 → 숫자가 세로 가운데
                clip.SetBounds(padX, (Height - eh) / 2, clip.Width, eh);
                inner.SetBounds(-edit.Left, -edit.Top, clip.Width + edit.Left + native + 4, h);
            }
        }

        Rectangle UpRect { get { int a = Arrows; return new Rectangle(Width - a - 1, 3, a, (Height - 6) / 2); } }
        Rectangle DownRect { get { int a = Arrows; return new Rectangle(Width - a - 1, 3 + (Height - 6) / 2, a, (Height - 6) - (Height - 6) / 2); } }
        Rectangle DropRect { get { int a = Arrows; return new Rectangle(Width - a - 2, 2, a, Height - 4); } }

        int HitPart(Point p)
        {
            if (number != null) { if (UpRect.Contains(p)) return 0; if (DownRect.Contains(p)) return 1; }
            if (combo != null && DropRect.Contains(p)) return 2;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e) { int h = HitPart(e.Location); if (h != hot) { hot = h; Invalidate(); } base.OnMouseMove(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = -1; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!inner.Enabled) return;
            int part = HitPart(e.Location);
            inner.Focus();
            if (part == 0) number.UpButton();
            else if (part == 1) number.DownButton();
            else if (part == 2 || combo != null) combo.DroppedDown = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            using (var b = new SolidBrush(PhoneUi.Look.ParentBack(this))) g.FillRectangle(b, ClientRectangle);
            bool focus = inner.ContainsFocus, on = inner.Enabled;
            float r = Math.Min(9f, Height / 2f);
            var rect = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            Color fill = on ? Soft.Field : PhoneUi.Look.Mix(Soft.Field, PhoneUi.Look.ParentBack(this), 0.5);
            PhoneUi.Look.FillRound(g, fill, rect, r);
            if (inner.BackColor != fill) { inner.BackColor = fill; clip.BackColor = fill; }   // 꺼진 칸도 안쪽 네모가 안 튀게 같은 색
            Color edge = focus ? Theme.Accent : PhoneUi.Look.Mix(Theme.Line, Soft.Field, Theme.Dark ? 0.2 : 0.0);
            PhoneUi.Look.DrawRound(g, edge, focus ? 1.6f : 1f, rect, r);
            if (Arrows == 0) return;
            Color ink = on ? Theme.AccentText : Theme.Sub;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (number != null)
            {
                foreach (int part in new[] { 0, 1 })
                {
                    Rectangle a = part == 0 ? UpRect : DownRect;
                    if (hot == part && on) PhoneUi.Look.FillRound(g, Theme.AccentSoft, new RectangleF(a.X + 2, a.Y + 1, a.Width - 4, a.Height - 2), 4);
                    Chevron(g, ink, a, part == 0);
                }
            }
            else
            {
                Rectangle a = DropRect;
                if (hot == 2 && on) PhoneUi.Look.FillRound(g, Theme.AccentSoft, new RectangleF(a.X + 2, a.Y + 3, a.Width - 4, a.Height - 6), 5);
                Chevron(g, ink, a, false);
            }
        }

        static void Chevron(Graphics g, Color c, Rectangle a, bool up)
        {
            float cx = a.X + a.Width / 2f, cy = a.Y + a.Height / 2f, w = Math.Min(5f, a.Width / 4f), h = Math.Min(3f, a.Height / 4f);
            using (var pen = new Pen(c, 1.6f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                g.DrawLines(pen, up ? new[] { new PointF(cx - w, cy + h), new PointF(cx, cy - h), new PointF(cx + w, cy + h) }
                                    : new[] { new PointF(cx - w, cy - h), new PointF(cx, cy + h), new PointF(cx + w, cy - h) });
        }
    }

    // 고르기 칸(ComboBox)을 전 화면 일괄로 대시보드 스타일 둥근 선택 버튼 + 어두운/밝은 메뉴로 통일(12/19 개편)
    internal sealed class ComboPainter : NativeWindow
    {
        readonly ComboBox box;
        bool hot, menuOpen;
        ComboPainter(ComboBox c)
        {
            box = c;
            if (c.IsHandleCreated) AssignHandle(c.Handle);
            c.HandleCreated += delegate { AssignHandle(c.Handle); };
            c.HandleDestroyed += delegate { ReleaseHandle(); };
            c.MouseEnter += delegate { hot = true; c.Invalidate(); };
            c.MouseLeave += delegate { hot = false; c.Invalidate(); };
            c.GotFocus += delegate { c.Invalidate(); };
            c.LostFocus += delegate { c.Invalidate(); };
            c.SelectedIndexChanged += delegate { c.Invalidate(); };
            c.DropDownClosed += delegate { c.Invalidate(); };
            c.EnabledChanged += delegate { c.Invalidate(); };
        }
        public static void Attach(ComboBox c)
        {
            if (c == null || c.Tag is ComboPainter) return;
            var p = new ComboPainter(c);
            if (c.Tag == null) c.Tag = p;
        }

        void ShowModernMenu()
        {
            if (!box.Enabled || box.Items.Count == 0 || menuOpen) return;
            menuOpen = true;
            box.Focus();
            box.Invalidate();
            var menu = new ContextMenuStrip
            {
                ShowImageMargin = false,
                Font = box.Font,
                BackColor = DashPal.Card2,
                ForeColor = DashPal.Ink,
                Renderer = new ToolStripProfessionalRenderer(new DashMenuColors()) { RoundedEdges = false }
            };
            int cur = box.SelectedIndex;
            for (int i = 0; i < box.Items.Count; i++)
            {
                int idx = i;
                string label = box.GetItemText(box.Items[i]);
                var mi = new ToolStripMenuItem((idx == cur ? "\u2713 " : "    ") + label)
                {
                    BackColor = DashPal.Card2,
                    ForeColor = idx == cur ? DashPal.AccentInk : DashPal.Ink
                };
                mi.Click += delegate { if (!box.IsDisposed && idx < box.Items.Count) box.SelectedIndex = idx; };
                menu.Items.Add(mi);
            }
            menu.Closed += delegate
            {
                menuOpen = false;
                if (!box.IsDisposed) box.Invalidate();
                menu.BeginInvoke((Action)delegate { menu.Dispose(); });
            };
            menu.Show(box, new Point(0, box.Height + 2));
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0201 && box.DropDownStyle == ComboBoxStyle.DropDownList && !(box.Parent is DataGridView))
            {
                ShowModernMenu();
                return;
            }
            if (m.Msg == 0x0317 || m.Msg == 0x0318)   // WM_PRINT / WM_PRINTCLIENT (캡처·DrawToBitmap에서도 통일 디자인 유지)
            {
                if (m.WParam != IntPtr.Zero)
                {
                    using (Graphics g = Graphics.FromHdc(m.WParam)) PaintFace(g);
                    m.Result = (IntPtr)1;
                    return;
                }
            }
            base.WndProc(ref m);
            if (m.Msg == 0x000F || m.Msg == 0x0085) Repaint();   // WM_PAINT · WM_NCPAINT 뒤에 덮어 그림
        }

        void Repaint()
        {
            if (box.IsDisposed || !box.IsHandleCreated) return;
            using (Graphics g = Graphics.FromHwnd(box.Handle)) PaintFace(g);
        }

        void PaintFace(Graphics g)
        {
            Rectangle all = new Rectangle(0, 0, box.Width, box.Height);
            Color back = PhoneUi.Look.ParentBack(box);
            using (var b = new SolidBrush(back)) g.FillRectangle(b, all);
            bool on = box.Enabled, focus = box.Focused || box.DroppedDown || menuOpen;
            Color baseFill = DashPal.Card;
            Color fill = !on ? PhoneUi.Look.Mix(baseFill, back, 0.55) : (hot || menuOpen) ? PhoneUi.Look.Mix(baseFill, DashPal.Accent, DashPal.Dark ? 0.14 : 0.08) : baseFill;
            float r = Math.Min(DashPal.S(9), (box.Height - 2) / 2f);
            var rect = new RectangleF(0.5f, 0.5f, box.Width - 1.5f, box.Height - 1.5f);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            PhoneUi.Look.FillRound(g, fill, rect, r);
            PhoneUi.Look.DrawRound(g, (focus || hot) && on ? DashPal.Accent : DashPal.Line, focus ? 1.5f : 1f, rect, r);
            int arrow = DashPal.S(24);
            string text = box.SelectedIndex >= 0 && box.SelectedIndex < box.Items.Count ? box.GetItemText(box.Items[box.SelectedIndex]) : box.Text;
            TextRenderer.DrawText(g, text, box.Font, new Rectangle(DashPal.S(10), 0, Math.Max(4, box.Width - arrow - DashPal.S(12)), box.Height),
                on ? DashPal.Ink : DashPal.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            Color ink = !on ? DashPal.Sub : (hot || focus) ? DashPal.AccentInk : DashPal.Sub;
            float cx = box.Width - arrow / 2f - 2f, cy = box.Height / 2f;
            using (var pen = new Pen(ink, 1.6f) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                g.DrawLines(pen, new[] { new PointF(cx - 4f, cy - 1.8f), new PointF(cx, cy + 2.2f), new PointF(cx + 4f, cy - 1.8f) });
        }
    }

    // 탭 머리를 숨긴 판: Windows가 그리는 흰 테두리 없이 안쪽 화면이 판 전체를 채워요(어두운 모드에서 흰 테두리 방지)
    public class BorderlessTabs : TabControl
    {
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x1328 && !DesignMode) { m.Result = (IntPtr)1; return; }   // TCM_ADJUSTRECT
            base.WndProc(ref m);
        }
    }

    // ───────────────────────── 색·글꼴 ─────────────────────────
    public static class Theme
    {
        public static Color Back = Color.FromArgb(243, 244, 246);
        public static Color Panel = Color.White;
        public static Color Ink = Color.FromArgb(29, 36, 48);
        public static Color Sub = Color.FromArgb(93, 104, 118);
        public static Color Header = Color.FromArgb(24, 43, 53);       // 흰 글자를 얹는 진한 머리 띠(어두운 모드에서도 진하게)
        public static Color Bad = Color.FromArgb(255, 225, 225);       // 잘못 넣은 칸 바탕
        // 화면 모드: 밝게 · 어둡게 · Windows 따라 (설정 > 화면 꾸미기 · 바꾸면 다시 켜서 적용)
        public static readonly string[] ModeNames = { "밝게", "어둡게", "Windows 따라" };
        public const string DefaultMode = "어둡게", DefaultColor = "에메랄드";   // 12/19 대시보드 개편: 기본 테마 = 옵시디언 에메랄드 다크
        public static bool Dark;
        static bool applied;
        public static bool WantDark()
        {
            string mode = Store.Get("화면.모드", Theme.DefaultMode);
            if (mode == "어둡게") return true;
            if (mode != "Windows 따라") return false;
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object v = k == null ? null : k.GetValue("AppsUseLightTheme");
                    return v is int && (int)v == 0;
                }
            }
            catch { return false; }
        }
        static void ApplyMode(bool dark)
        {
            Dark = dark;
            PhoneUi.Look.Obsidian = dark && Store.Get("화면.색", DefaultColor) == "에메랄드";
            PhoneUi.Look.UseDark(dark);
            if (!dark) return;
            if (PhoneUi.Look.Obsidian)
            {
                Back = Color.FromArgb(13, 17, 23); Panel = Color.FromArgb(22, 27, 34);
                Ink = Color.FromArgb(230, 237, 243); Sub = Color.FromArgb(139, 148, 158);
                Line = Color.FromArgb(48, 54, 61); Header = Color.FromArgb(1, 4, 9); Bad = Color.FromArgb(92, 40, 44);
                return;
            }
            Back = Color.FromArgb(22, 25, 30); Panel = Color.FromArgb(33, 37, 44);
            Ink = Color.FromArgb(234, 238, 243); Sub = Color.FromArgb(163, 173, 185);
            Line = Color.FromArgb(58, 65, 76); Header = Color.FromArgb(14, 17, 21); Bad = Color.FromArgb(92, 40, 44);
        }
        public static Color Accent = Color.FromArgb(14, 100, 112);       // 화면 꾸미기 설정에서 바뀌어요
        public static Color AccentSoft = Color.FromArgb(227, 242, 245);
        public static float Zoom = 1f;                                   // 글자 크기 (보통 1 · 크게 · 아주 크게)
        public static void Load()
        {
            Accent = PhoneUi.Look.AccentFor(Store.Get("화면.색", Theme.DefaultColor), Color.FromArgb(14, 100, 112));
            AccentSoft = PhoneUi.Look.Soft(Accent);
            Zoom = PhoneUi.Look.ScaleFor(Store.Get("화면.글자", "보통"));
            if (!applied) { applied = true; ApplyMode(WantDark()); }
            // 12/2 스킨별 가독성: 흰 글자를 얹는 대표색은 4.5:1 이 될 때까지만 진하게(주황·초록만 해당)
            while (Ratio(Accent, Color.White) < 4.6) Accent = PhoneUi.Look.Mix(Accent, Color.Black, 0.03);
            AccentSoft = PhoneUi.Look.Soft(Accent);
            // 대표색을 '글자'로 쓸 때: 지금 모드의 바탕들 위에서 4.5:1 이 되게(어두운 모드는 밝게)
            AccentText = Readable(Accent, 4.6, Back, Panel, AccentSoft, Soft.Field, Soft.Second, PhoneUi.Look.Card2);
            for (int i = 0; i < 10 && Ratio(AccentText, PhoneUi.Look.Soft(AccentText)) < 4.6; i++)   // 아래 탭의 고른 칸(글자색을 연하게 푼 바탕)
                AccentText = PhoneUi.Look.Mix(AccentText, Dark ? Color.White : Color.Black, 0.05);
            // C안: 대표색 6가지는 강조색과 고른 바탕만 바꿈. 기본(청록)은 시안 값 그대로
            if (Store.Get("화면.색", Theme.DefaultColor) == "청록")
            {
                if (Dark) AccentText = Color.FromArgb(79, 192, 201);
                AccentSoft = Dark ? Color.FromArgb(33, 56, 61) : Color.FromArgb(227, 241, 242);
            }
            else if (Store.Get("화면.색", DefaultColor) == "에메랄드")   // 12/19 옵시디언 에메랄드: 어두운 바탕 위 강조 글자는 #10b981 그대로
            {
                if (Dark) { AccentText = Color.FromArgb(16, 185, 129); AccentSoft = Color.FromArgb(18, 52, 48); }
                else AccentSoft = Color.FromArgb(222, 244, 236);
            }
            PhoneUi.Look.Accent = Accent;
            PhoneUi.Look.Mark = AccentText;
            if (!SystemInformation.HighContrast) ToolStripManager.Renderer = new FamilyMenuRenderer();   // 오른쪽 클릭 메뉴도 카드 색
            PhoneUi.Look.IconInk = !Dark ? AccentText : Store.Get("화면.색", Theme.DefaultColor) == "청록"
                ? Color.FromArgb(116, 211, 218) : PhoneUi.Look.Mix(AccentText, Color.White, 0.2);
        }
        public static Color AccentText = Color.FromArgb(14, 100, 112);
        static double Channel(int v) { double c = v / 255.0; return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        static double Lum(Color c) { return 0.2126 * Channel(c.R) + 0.7152 * Channel(c.G) + 0.0722 * Channel(c.B); }
        // 글자색과 바탕색의 대비(1~21) · WCAG 식
        public static double Ratio(Color a, Color b) { double x = Lum(a), y = Lum(b); return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05); }
        // 색 느낌은 두고, 모든 바탕에서 min 이상이 될 때까지만 밝게(어두운 바탕) 또는 진하게(밝은 바탕)
        public static Color Readable(Color c, double min, params Color[] backs)
        {
            Color toward = Lum(backs[0]) < 0.18 ? Color.White : Color.Black;
            for (int i = 0; i < 40 && backs.Any(b => Ratio(c, b) < min); i++) c = PhoneUi.Look.Mix(c, toward, 0.05);
            return c;
        }
        // 마우스 올림·누름 바탕: 보통은 올리면 살짝 밝게·누르면 진하게. 그러면 글자가 흐려지는 색(흰 글자 버튼 등)은 반대로
        static Color Clearer(Color ink, Color first, Color other) { return Ratio(ink, first) >= 4.5 || Ratio(ink, first) >= Ratio(ink, other) ? first : other; }
        public static Color Hovered(Color rest, Color ink) { return Clearer(ink, PhoneUi.Look.Mix(rest, Color.White, 0.12), PhoneUi.Look.Mix(rest, Color.Black, 0.10)); }
        public static Color Pushed(Color rest, Color ink) { return Clearer(ink, PhoneUi.Look.Mix(rest, Color.Black, 0.20), PhoneUi.Look.Mix(rest, Color.White, 0.06)); }
        // 평면 버튼에 올림·누름 색을 정해 둠(Windows 기본값에 맡기지 않음). 바탕색을 바꾸면 따라 바뀜
        internal static void FlatStates(Button b)
        {
            EventHandler set = delegate { b.FlatAppearance.MouseOverBackColor = Hovered(b.BackColor, b.ForeColor); b.FlatAppearance.MouseDownBackColor = Pushed(b.BackColor, b.ForeColor); };
            b.BackColorChanged += set; set(b, EventArgs.Empty);
        }

        // 상태 글자(초록·빨강·주황)를 지금 모드에서 읽히게
        public static Color Tone(Color c) { return Readable(c, 4.6, Back, Panel, Soft.Field); }
        public static Color Line = Color.FromArgb(211, 216, 223);
        public static Font Font(float size) { return PhoneUi.Look.Font(size, false); }
        public static Font Bold(float size) { return PhoneUi.Look.Font(size, true); }
    }

    // ───────────────────────── 고르는 판 (문장 / 실행) ─────────────────────────
    public class PickerForm : Form
    {
        int group;
        int sel;
        Func<int, string> label;
        Action<int> pick;
        string title;
        int groups = 4;
        public PickerForm(string title, Func<int, string> label, Action<int> pick, int groups) : this(title, label, pick) { this.groups = groups; }
        public PickerForm(string title, Func<int, string> label, Action<int> pick)
        {
            this.title = title; this.label = label; this.pick = pick;
            group = 0; sel = 0;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; KeyPreview = true;
            StartPosition = FormStartPosition.Manual; DoubleBuffered = true; BackColor = Theme.Panel;
            Font = Theme.Font(10.5f);
            Size = new Size(460, 46 + 34 + 10 * 34 + 34);
            Point c = Cursor.Position;
            Rectangle wa = Screen.FromPoint(c).WorkingArea;
            int x = Math.Min(Math.Max(wa.Left, c.X - 40), wa.Right - Width);
            int y = Math.Min(Math.Max(wa.Top, c.Y + 16), wa.Bottom - Height);
            Location = new Point(x, y);
            Deactivate += delegate { Close(); };
            if (Anim.Can("open")) Opacity = 0;
            Shown += delegate { if (Opacity < 0.995) Anim.Run(this, "open", 150, t => Opacity = 0.995 * t); };
        }

        // ── 초성 검색 (빠른 실행 판에서 켜요) ──
        TextBox box;
        bool rowKeys;       // 문장 판: 칸이 비었을 때 A~D 로 줄 바꾸기를 그대로 둠
        bool typing;        // 찾기 칸을 직접 눌렀으면 숫자도 글자로 들어가요
        Func<int, string> searchText;
        List<int> hits = new List<int>();
        int top;
        bool Searching { get { return box != null && box.Text.Trim().Length > 0; } }

        public void EnableSearch(Func<int, string> text) { EnableSearch(text, false, "이름 일부나 초성으로 찾기 (예: ㅋㄹ → 크롬)"); }
        public void EnableSearch(Func<int, string> text, bool keepRowKeys, string cue)
        {
            rowKeys = keepRowKeys;
            searchText = text; top = 40;
            Height += top;
            int y = Location.Y;
            Rectangle wa = Screen.FromPoint(Location).WorkingArea;
            if (y + Height > wa.Bottom) Location = new Point(Location.X, Math.Max(wa.Top, wa.Bottom - Height));
            box = new TextBox { Font = Theme.Font(10.5f), BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Back, ForeColor = Theme.Ink };
            box.SetBounds(14, 44, Width - 28, 28);
            Controls.Add(box);
            Ui.SearchCue(box, cue);
            box.MouseDown += delegate { typing = true; Invalidate(); };
            box.TextChanged += delegate
            {
                hits.Clear();
                if (Searching)
                    for (int i = 0; i < groups * 10 && hits.Count < 10; i++)
                        if (Chosung.Match(box.Text, searchText(i))) hits.Add(i);
                sel = 0; Invalidate();
            };
            ActiveControl = box;
            Shown += delegate { box.Focus(); };
        }

        // ★ 자주·최근 줄(문장 판) = group -1. 고정한 것이 있으면 이 줄부터, 없으면 예전처럼 A줄부터
        Func<List<int>> favorites;
        Func<HashSet<int>> pinned;
        Action<int> togglePin;
        List<int> favs = new List<int>();
        HashSet<int> pins = new HashSet<int>();
        public void EnableFavorites(Func<List<int>> list, Func<HashSet<int>> pinList, Action<int> toggle)
        {
            favorites = list; pinned = pinList; togglePin = toggle;
            Width += 20; LoadFavorites();
            if (pins.Count > 0) group = -1;
        }
        void LoadFavorites() { favs = favorites().Take(10).ToList(); pins = pinned(); }
        int First { get { return favorites == null ? 0 : -1; } }
        void Turn(int step) { int n = groups - First; group = (group - First + step + n) % n + First; sel = 0; Invalidate(); }

        int SlotAt(int i) { return Searching ? (i < hits.Count ? hits[i] : -1) : group < 0 ? (i < favs.Count ? favs[i] : -1) : group * 10 + i; }
        void ChooseRow(int i) { if (SlotAt(i) >= 0) Choose(SlotAt(i)); }
        void PinRow(int i)
        {
            int slot = SlotAt(i);
            if (togglePin == null || slot < 0 || String.IsNullOrWhiteSpace(label(slot))) return;
            bool was = pins.Contains(slot);
            togglePin(slot); LoadFavorites();
            if (!was && pins.Contains(slot)) StartStar(slot);   // 9차 · 새로 ★ 고정이 되면 별 안쪽이 차올라요(풀 때는 바로 사라져요)
            else if (was && slot == starSlot) starSlot = -1;
            Invalidate();
        }

        // 9차 · 즐겨찾기 별: 고정한 줄의 별이 테두리만 있다가 가운데부터 채워져요(고정 상태는 바로 바뀌고 그림만 움직여요)
        int starSlot = -1; float starT = 1f;
        internal float StarProgress { get { return starSlot < 0 ? 1f : starT; } }
        void StartStar(int slot)
        {
            starSlot = slot; starT = 0f;
            Anim.Run(this, "starfill", StarFx.Ms, delegate(float t) { starT = t; if (t >= 1f) starSlot = -1; Invalidate(); });
        }
        bool StarFilling(int slot) { return slot == starSlot && starT < 1f; }
        // 글자 오른쪽 맞춤 이름표 앞의 ★ 자리에 채워지는 별을 그려요(이름 글자는 제자리)
        void DrawStar(Graphics g, Rectangle tagRect, string name)
        {
            using (Font f = Theme.Font(8.5f))
            {
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
                int wName = TextRenderer.MeasureText(g, name, f, Size.Empty, flags).Width, wAll = TextRenderer.MeasureText(g, "★ " + name, f, Size.Empty, flags).Width;
                float cx = tagRect.Right - 3 - wAll + (wAll - wName) / 2f - 2f, cy = tagRect.Y + tagRect.Height / 2f;
                StarFx.Draw(g, new PointF(cx, cy), 6.5f, starT, Theme.Sub);
            }
        }

        Rectangle TabRect(int g) { return new Rectangle(14 + (g - First) * 52 + (favorites != null && g >= 0 ? 14 : 0), 46 + top, g < 0 ? 62 : 48, 28); }
        Rectangle RowRect(int i) { return new Rectangle(8, 82 + top + i * 34, Width - 16, 32); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Theme.Accent, 2)) g.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
            using (Font b = Theme.Bold(11f)) TextRenderer.DrawText(g, title, b, new Point(14, 12), Theme.Ink);
            TextRenderer.DrawText(g, typing || Searching ? "지금은 찾기 · Ctrl+숫자로 고르기" : groups < 2 ? "숫자 누르기 · Esc 닫기" : box != null && !rowKeys ? "숫자 누르기 · ←→ 줄 바꾸기 · Esc 닫기" : "숫자 누르기 · ←→·A~D 줄 바꾸기 · Esc 닫기", Theme.Font(8.5f), new Rectangle(0, 14, Width - 14, 20), Theme.Sub, TextFormatFlags.Right);
            if (Searching)
            {
                TextRenderer.DrawText(g, hits.Count == 0 ? "맞는 이름이 없어요 · Esc로 지워요" : "찾은 것 " + hits.Count + "개 · Enter나 Ctrl+숫자",
                    Theme.Bold(9.5f), new Rectangle(14, 46 + top, Width - 28, 28), Theme.AccentText, TextFormatFlags.VerticalCenter);
                for (int i = 0; i < 10; i++)
                {
                    if (i >= hits.Count) break;
                    Rectangle r = RowRect(i);
                    string s = (label(hits[i]) ?? "").Replace("\r\n", " ⏎ ").Replace("\n", " ⏎ ");
                    if (i == sel) using (SolidBrush br = new SolidBrush(Theme.AccentSoft)) g.FillRectangle(br, r);
                    TextRenderer.DrawText(g, Slots.Nums[i], Theme.Bold(10.5f), new Rectangle(r.X + 6, r.Y, 26, r.Height), Theme.AccentText, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                    TextRenderer.DrawText(g, s, Font, new Rectangle(r.X + 38, r.Y, r.Width - 106, r.Height), Theme.Ink,
                        TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                    TextRenderer.DrawText(g, (pins.Contains(hits[i]) && !StarFilling(hits[i]) ? "★ " : "") + Slots.Name(hits[i]), Theme.Font(8.5f), new Rectangle(r.Right - 66, r.Y, 60, r.Height), Theme.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
                    if (StarFilling(hits[i])) DrawStar(g, new Rectangle(r.Right - 66, r.Y, 60, r.Height), Slots.Name(hits[i]));
                }
                TextRenderer.DrawText(g, (title == "자주 쓰는 문장" ? "Enter 넣기" : "Enter 열기") + " · ↑↓ 고르기 · 마우스로 눌러도 돼요", Theme.Font(8.5f), new Rectangle(0, Height - 30, Width, 22), Theme.Sub, TextFormatFlags.HorizontalCenter);
                return;
            }
            for (int k = First; k < groups && groups > 1; k++)
            {
                Rectangle r = TabRect(k);
                bool on = k == group;
                using (SolidBrush br = new SolidBrush(on ? Theme.Accent : Theme.AccentSoft)) g.FillRectangle(br, r);
                TextRenderer.DrawText(g, k < 0 ? "★ 자주" : Slots.Groups[k] + "줄", Theme.Bold(9.5f), r, on ? Color.White : Theme.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
            if (group < 0 && favs.Count == 0)
                TextRenderer.DrawText(g, "아직 없어요.\n문장을 넣으면 자주·최근 쓴 것이 여기 모여요.\n줄에서 마우스 오른쪽 클릭(또는 Ctrl+P) = ★ 고정", Theme.Font(9.5f),
                    new Rectangle(14, 92 + top, Width - 28, 110), Theme.Sub, TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak);
            for (int i = 0; i < 10; i++)
            {
                Rectangle r = RowRect(i);
                int idx = SlotAt(i);
                if (idx < 0) continue;
                string s = label(idx) ?? "";
                s = s.Replace("\r\n", " ⏎ ").Replace("\n", " ⏎ ");
                string tag = favorites == null ? "" : (pins.Contains(idx) ? "★ " : "") + (group < 0 ? Slots.Name(idx) : "");
                if (i == sel) using (SolidBrush br = new SolidBrush(Theme.AccentSoft)) g.FillRectangle(br, r);
                TextRenderer.DrawText(g, Slots.Nums[i], Theme.Bold(10.5f), new Rectangle(r.X + 6, r.Y, 26, r.Height), Theme.AccentText, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                TextRenderer.DrawText(g, s.Length == 0 ? "(비어 있음)" : s, Font, new Rectangle(r.X + 38, r.Y, r.Width - (tag.Length > 0 ? 106 : 44), r.Height),
                    s.Length == 0 ? Theme.Sub : Theme.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                if (tag.Length > 0)
                {
                    bool filling = StarFilling(idx) && tag.StartsWith("★ ");   // 9차 · 별이 채워지는 동안은 ★ 글자를 빼고 그 자리에 채워지는 별을 그려요
                    Rectangle tr = new Rectangle(r.Right - 66, r.Y, 60, r.Height);
                    TextRenderer.DrawText(g, filling ? tag.Substring(2) : tag, Theme.Font(8.5f), tr, Theme.Sub, TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
                    if (filling) DrawStar(g, tr, tag.Substring(2));
                }
            }
            TextRenderer.DrawText(g, (title == "자주 쓰는 문장" ? "Enter 넣기" : "Enter 실행") + (favorites == null ? " · ↑↓ 고르기 · 마우스로 눌러도 돼요" : " · ↑↓ 고르기 · 오른쪽 클릭 = ★ 고정/풀기"), Theme.Font(8.5f), new Rectangle(0, Height - 30, Width, 22), Theme.Sub, TextFormatFlags.HorizontalCenter);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            for (int i = 0; i < 10; i++) if (RowRect(i).Contains(e.Location) && sel != i) { sel = i; Invalidate(); }
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            if (!Searching) for (int k = First; k < groups; k++) if (TabRect(k).Contains(e.Location)) { group = k; sel = 0; Invalidate(); return; }
            for (int i = 0; i < 10; i++) if (RowRect(i).Contains(e.Location)) { if (e.Button == MouseButtons.Right && togglePin != null) PinRow(i); else ChooseRow(i); return; }
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            Keys k = e.KeyCode;
            if (k == Keys.P && e.Control && togglePin != null) { PinRow(sel); e.Handled = true; e.SuppressKeyPress = true; return; }
            if (box != null && SearchKey(e)) return;
            if (k == Keys.Escape) Close();
            else if (k >= Keys.D0 && k <= Keys.D9) ChooseRow(k == Keys.D0 ? 9 : k - Keys.D1);
            else if (k >= Keys.NumPad0 && k <= Keys.NumPad9) ChooseRow(k == Keys.NumPad0 ? 9 : k - Keys.NumPad1);
            else if (k == Keys.Right || k == Keys.Tab) Turn(1);
            else if (k == Keys.Left) Turn(-1);
            else if ((k == Keys.A || k == Keys.B || k == Keys.C || k == Keys.D) && k - Keys.A < groups) { group = k - Keys.A; sel = 0; Invalidate(); }
            else if (k == Keys.Down) { sel = (sel + 1) % 10; Invalidate(); }
            else if (k == Keys.Up) { sel = (sel + 9) % 10; Invalidate(); }
            else if (k == Keys.Enter) ChooseRow(sel);
            e.Handled = true; e.SuppressKeyPress = true;
        }
        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Tab || keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down)
            { OnKeyDown(new KeyEventArgs(keyData)); return true; }
            return base.ProcessDialogKey(keyData);
        }
        // 검색 칸이 있을 때: 글자는 칸으로 보내고, 검색 중이면 숫자·Enter·↑↓는 찾은 목록에 써요.
        // 검색 칸이 비어 있으면 예전과 똑같이 움직여요 (숫자·A~D·←→).
        bool SearchKey(KeyEventArgs e)
        {
            Keys k = e.KeyCode;
            bool handled = true;
            bool digit = (k >= Keys.D0 && k <= Keys.D9 && !e.Shift) || (k >= Keys.NumPad0 && k <= Keys.NumPad9);
            if (!Searching)
            {
                // 칸이 완전히 비었고 칸을 누르지 않았을 때만 숫자로 바로 고르기. 그 밖의 글자는 칸에 들어가요
                bool text = typing || box.Text.Length > 0;
                bool old = k == Keys.Escape || (digit && !text && !e.Control)
                    || k == Keys.Left || k == Keys.Right || k == Keys.Tab || k == Keys.Up || k == Keys.Down || k == Keys.Enter
                    || (rowKeys && !text && (k == Keys.A || k == Keys.B || k == Keys.C || k == Keys.D) && !e.Control && !e.Alt);
                if (k == Keys.Escape && box.Text.Length > 0) { box.Clear(); e.Handled = true; e.SuppressKeyPress = true; return true; }
                return !old;
            }
            int n = -1;
            if (digit && e.Control) n = k >= Keys.NumPad0 ? (k == Keys.NumPad0 ? 9 : k - Keys.NumPad1) : (k == Keys.D0 ? 9 : k - Keys.D1);
            if (n >= 0) { if (n < hits.Count) Choose(hits[n]); }
            else if (k == Keys.Escape) box.Clear();
            else if (k == Keys.Enter) { if (sel < hits.Count) Choose(hits[sel]); }
            else if (k == Keys.Down) { if (hits.Count > 0) { sel = (sel + 1) % hits.Count; Invalidate(); } }
            else if (k == Keys.Up) { if (hits.Count > 0) { sel = (sel + hits.Count - 1) % hits.Count; Invalidate(); } }
            else if (k == Keys.Tab || k == Keys.Left || k == Keys.Right) { }
            else handled = false;
            if (handled) { e.Handled = true; e.SuppressKeyPress = true; }
            return true;
        }

        bool chosen;
        void Choose(int idx)
        {
            if (chosen) return;
            chosen = true;
            Close();
            pick(idx);
        }
    }

    // ───────────────────────── 화면 캡처 ─────────────────────────
    internal sealed class NumberStamps
    {
        readonly List<Point> points = new List<Point>();
        readonly Rectangle[] buttons = new Rectangle[3];
        internal bool Active { get; private set; }

        internal void Add(Point point) { if (points.Count < 99) points.Add(point); }
        internal void Undo() { if (points.Count > 0) points.RemoveAt(points.Count - 1); }
        internal void Clear() { points.Clear(); }

        internal bool Key(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.N && e.Modifiers == Keys.None) { Active = !Active; return true; }
            if (!Active) return false;
            if (e.KeyCode == Keys.Z && e.Control) { Undo(); return true; }
            if (e.KeyCode == Keys.Delete) { Clear(); return true; }
            return false;
        }

        internal bool ButtonAt(Point location)
        {
            if (buttons[0].Contains(location)) { Active = !Active; return true; }
            if (Active && buttons[1].Contains(location)) { Undo(); return true; }
            if (Active && buttons[2].Contains(location)) { Clear(); return true; }
            return false;
        }

        internal void DrawTools(Graphics g, Rectangle screen, int y, string explanation)
        {
            const int height = 34;
            int width = Math.Min(700, screen.Width - 16);
            var bar = new Rectangle(screen.Left + (screen.Width - width) / 2, y, width, height);
            if (bar.Width < 325) { Array.Clear(buttons, 0, buttons.Length); return; }
            using (var bg = new SolidBrush(Color.FromArgb(245, Theme.Header)))
            using (var font = Theme.Bold(9f))
            using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var line = new StringFormat { LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap })
            {
                g.FillRectangle(bg, bar);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                string[] labels = { "① 번호 도장 (N)", "한 개 취소", "모두 지우기" };
                int[] widths = { 126, 91, 91 };
                int x = bar.Left + 5;
                for (int i = 0; i < buttons.Length; i++)
                {
                    buttons[i] = i == 0 || Active ? new Rectangle(x, y + 3, widths[i], height - 6) : Rectangle.Empty;
                    if (!buttons[i].IsEmpty)
                    {
                        using (var fill = new SolidBrush(i == 0 && Active ? Color.FromArgb(166, 26, 82) : Color.FromArgb(62, 68, 82)))
                            g.FillRectangle(fill, buttons[i]);
                        g.DrawString(labels[i], font, Brushes.White, buttons[i], center);
                        x += widths[i] + 5;
                    }
                }
                if (bar.Right > x + 4)
                    g.DrawString(Active ? explanation : "클릭한 곳에 순서대로 번호를 붙여요.",
                        font, Brushes.White, new Rectangle(x, y, bar.Right - x - 4, height), line);
            }
        }

        internal void Draw(Graphics g)
        {
            if (points.Count == 0) return;
            var state = g.Save();
            try
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                using (var fill = new SolidBrush(Color.FromArgb(181, 28, 93)))
                using (var font = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    for (int i = 0; i < points.Count; i++)
                    {
                        Point p = points[i];
                        var badge = new Rectangle(p.X - 16, p.Y - 16, 32, 32);
                        g.FillEllipse(Brushes.Black, badge);
                        badge.Inflate(-1, -1); g.FillEllipse(Brushes.White, badge);
                        badge.Inflate(-2, -2); g.FillEllipse(fill, badge);
                        g.DrawString((i + 1).ToString(CultureInfo.InvariantCulture), font, Brushes.White, badge, center);
                    }
                }
            }
            finally { g.Restore(state); }
        }
    }

    public enum CapMode { SaveCopy = 0, ClipOnly = 1, Pin = 2, Ocr = 3, Gif = 4, LongShot = 5, Edit = 6, Document = 7 }

    public class CaptureForm : Form
    {
        Bitmap shot, dim;
        Rectangle vs;
        Point start, mouse; Rectangle selRect; bool dragging;
        CapMode mode;
        static readonly string[] ModeNames = { "저장 + 복사", "클립보드에만", "화면에 고정", "글자 뽑기", "움직임 녹화", "긴 화면", "편집", "문서 인식" };
        Rectangle[] chips = new Rectangle[8];
        readonly NumberStamps stamps = new NumberStamps();
        readonly List<Rectangle> mosaicMasks = new List<Rectangle>();
        Rectangle mosaicButton, delayButton, pendingMask;
        Point maskStart;
        bool mosaicMode, masking;
        // 8차 효과: 창 하나 붙기(shotwin) · 돋보기(loupe) · 가림 덮임(maskfill) — t 가 1 이면 효과 없음(끝 모양)
        float winT = 1f, loupeT = 1f, maskT = 1f; int maskNew = -1; bool winPicked;
        // 9차 효과: 자르기 손잡이(cropgrip) · 강조 조명(spotlight) · 격자 맞춤(gridsnap) — t 가 1 이면 효과 없음(끝 모양)
        float gripT = 1f, spotT = 1f, gridT = 1f; int selGen;
        HashSet<string> gridOn = new HashSet<string>(), gridFresh = new HashSet<string>();

        bool ChooseCaptureMode(CapMode next)
        {
            if ((int)next > (int)CapMode.Pin && next != CapMode.Edit && (mosaicMode || mosaicMasks.Count != 0)) return false;
            mode = next;
            if (next == CapMode.Ocr || next == CapMode.Document) OcrHybridUia.WarmUpAsync();
            Invalidate();
            return true;
        }

        // final = 저장·복사할 그림(항상 다 덮인 모양) · 아니면 화면 미리보기(가림 덮임 효과가 켜져 있으면 끌 때 점선, 놓으면 왼쪽부터 덮임)
        void DrawMosaic(Graphics g, Rectangle preview, bool final = false)
        {
            var state = g.Save();
            try
            {
                g.SetClip(preview, CombineMode.Intersect);
                bool fx = !final && Anim.Can("maskfill");
                int idx = 0;
                using (var light = new SolidBrush(Color.FromArgb(90, 100, 117)))
                using (var dark = new SolidBrush(Color.FromArgb(44, 51, 64)))
                {
                    foreach (Rectangle area in mosaicMasks.Concat(new[] { pendingMask }))
                    {
                        Rectangle r = Rectangle.Intersect(area, preview);
                        bool pending = idx++ == mosaicMasks.Count;
                        if (fx && pending) { MaskFillFx.DrawPending(g, r); continue; }
                        bool playing = fx && idx - 1 == maskNew && maskT < 1f;
                        for (int y = r.Top; y < r.Bottom; y += 12)
                            for (int x = r.Left; x < r.Right; x += 12)
                            {
                                if (playing && !MaskFillFx.Shown(x, r.Left, r.Width, maskT)) continue;
                                g.FillRectangle(((x - r.Left + y - r.Top) / 12) % 2 == 0 ? dark : light,
                                    x, y, Math.Min(12, r.Right - x), Math.Min(12, r.Bottom - y));
                            }
                    }
                }
            }
            finally { g.Restore(state); }
        }

        void UndoMask()
        {
            if (mosaicMasks.Count > 0) mosaicMasks.RemoveAt(mosaicMasks.Count - 1);
            maskNew = -1; maskT = 1f;
            Invalidate();
        }
        static bool MosaicOn { get { return Store.GetBool("캡처.모자이크단추", true); } }
        static bool DelayOn { get { return Store.GetBool("캡처.지연단추", true); } }
        bool CanStamp { get { return !pickMine && ((int)mode <= (int)CapMode.Pin || mode == CapMode.Edit); } }

        // 고른 곳을 사진으로 받아 가는 한 번짜리 연결(없으면 평소대로)
        internal static Action<Bitmap> PickOnce;
        internal static Action PickClosed;
        bool pickMine;

        public CaptureForm(CapMode mode) : this(mode, null) { }
        internal static Bitmap SourceForTest;   // 숨은 시험 화면은 찍을 수 없어 만든 그림으로

        internal CaptureForm(CapMode mode, Bitmap source)
        {
            this.mode = mode;
            if (PickOnce != null)
            {
                pickMine = true;
                FormClosed += delegate { PickOnce = null; Action a = PickClosed; PickClosed = null; if (a != null) a(); };
            }
            vs = source == null ? SystemInformation.VirtualScreen : new Rectangle(Point.Empty, source.Size);
            shot = source ?? new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppPArgb);
            if (source == null)
                using (ClickDots.Out())
                using (Graphics g = Graphics.FromImage(shot)) g.CopyFromScreen(vs.Location, Point.Empty, vs.Size);
            dim = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppPArgb);
            using (Graphics g = Graphics.FromImage(dim))
            {
                g.DrawImageUnscaled(shot, 0, 0);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(165, 10, 12, 20))) g.FillRectangle(b, 0, 0, vs.Width, vs.Height);
            }
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; KeyPreview = true;
            StartPosition = FormStartPosition.Manual; Bounds = vs; DoubleBuffered = true; Cursor = Cursors.Cross;
            mouse = PointToClientSafe(Cursor.Position);
        }

        Point PointToClientSafe(Point screen) { return new Point(screen.X - vs.X, screen.Y - vs.Y); }

        protected override void OnShown(EventArgs e) { base.OnShown(e); Bounds = vs; Activate(); try { Native.SetForegroundWindow(Handle); } catch { } }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.DrawImageUnscaled(dim, 0, 0);
            bool hasSel = selRect.Width > 0 && selRect.Height > 0;
            if (hasSel && spotT < 1f) SpotFx.Draw(g, shot, selRect, ClientSize, spotT);   // 9차 · 강조 조명: 바깥이 옅게 밝았다가 어두워지는 중
            if (hasSel)
            {
                // 고른 곳은 밝게(원래 화면 그대로), 테두리는 굵은 주황 + 흰 안쪽선
                g.DrawImage(shot, selRect, selRect, GraphicsUnit.Pixel);
                if (CanStamp)
                {
                    var state = g.Save();
                    g.SetClip(selRect, CombineMode.Intersect);
                    DrawMosaic(g, selRect);
                    stamps.Draw(g);
                    g.Restore(state);
                }
                Rectangle o = selRect; o.Inflate(2, 2);
                using (Pen p = new Pen(Theme.Accent, 3)) g.DrawRectangle(p, o);
                using (Pen p = new Pen(Color.White, 1)) g.DrawRectangle(p, selRect.X, selRect.Y, selRect.Width - 1, selRect.Height - 1);
                if (winT < 1f) WinSnapFx.Draw(g, selRect, winT);   // 창 하나 캡처: 테두리가 창에 착 붙는 중
                if (gripT < 1f) CropGripFx.DrawHandles(g, o, gripT, 1.0, 1f);   // 9차 · 자르기 손잡이: 바깥에서 모서리로 딱 붙는 중
                else
                using (SolidBrush hb = new SolidBrush(Color.White))
                using (Pen hp = new Pen(Theme.Accent, 2))
                {
                    foreach (Point c in new Point[] { new Point(o.Left, o.Top), new Point(o.Right, o.Top), new Point(o.Left, o.Bottom), new Point(o.Right, o.Bottom) })
                    { g.FillRectangle(hb, c.X - 5, c.Y - 5, 10, 10); g.DrawRectangle(hp, c.X - 5, c.Y - 5, 10, 10); }
                }
                string sz = "  " + selRect.Width + " × " + selRect.Height + "  ";
                using (Font f = Theme.Bold(10.5f))
                {
                    Size ts = TextRenderer.MeasureText(sz, f);
                    int ly = selRect.Y - ts.Height - 10;
                    if (ly < 0) ly = selRect.Y + 8;
                    Rectangle lr = new Rectangle(selRect.X, ly, ts.Width, ts.Height + 4);
                    using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, lr);
                    TextRenderer.DrawText(g, sz, f, lr, Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
            }
            if (!dragging && Store.GetBool("캡처십자선", true))
            {
                using (Pen p = new Pen(Color.FromArgb(200, Theme.Accent), 1) { DashStyle = DashStyle.Dash })
                {
                    g.DrawLine(p, 0, mouse.Y, Width, mouse.Y);
                    g.DrawLine(p, mouse.X, 0, mouse.X, Height);
                }
            }
            if (dragging && hasSel && (gridOn.Count > 0 || gridFresh.Count > 0) && Fx.On("gridsnap"))
            {
                try { GridSnapFx.Draw(g, ClientSize, gridOn, gridFresh, gridT); }   // 9차 · 격자 맞춤: 가장자리가 100칸 줄에 맞으면 그 줄이 진해져요
                catch (Exception ex) { Store.Log("격자 " + ex.Message); }
            }
            if (dragging || masking)
            {
                // 범위를 끌어 고르는 동안 커서 옆 확대 돋보기(8차 · 끄면 처음부터 다 커진 모습)
                try { LoupeFx.Draw(g, shot, mouse, new Rectangle(Point.Empty, ClientSize), (float)MultiMon.ScaleAt(Cursor.Position), loupeT); }
                catch (Exception ex) { Store.Log("돋보기 " + ex.Message); }
            }
            DrawBar(g);
        }

        void DrawBar(Graphics g)
        {
            Rectangle pr = Screen.FromPoint(Cursor.Position).Bounds;
            pr.Offset(-vs.X, -vs.Y);
            using (Font f = Theme.Bold(10.5f))
            using (Font sf = Theme.Font(9.5f))
            {
                string tail = "끌어서 고르기 · W 창 하나 · Enter 화면 전체 · Esc/오른쪽 클릭 취소";
                int chipW = 122, gap = 8;
                Size tsz = TextRenderer.MeasureText(tail, sf);
                int n = chips.Length;
                int total = n * chipW + (n - 1) * gap + 48 + tsz.Width;
                if (total > pr.Width - 20)
                {
                    tail = "Esc 취소"; tsz = TextRenderer.MeasureText(tail, sf);
                    chipW = Math.Min(chipW, (pr.Width - 20 - (n - 1) * gap - 48 - tsz.Width) / n);
                    total = n * chipW + (n - 1) * gap + 48 + tsz.Width;
                }
                Rectangle bar = new Rectangle(pr.X + (pr.Width - total) / 2, pr.Y + 16, total, 44);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(240, Theme.Header))) g.FillRectangle(b, bar);
                for (int i = 0; i < n; i++)
                {
                    chips[i] = new Rectangle(bar.X + 10 + i * (chipW + gap), bar.Y + 7, chipW, 30);
                    bool on = (int)mode == i;
                    using (SolidBrush b = new SolidBrush(on ? Theme.Accent : Color.FromArgb(62, 68, 82))) g.FillRectangle(b, chips[i]);
                    TextRenderer.DrawText(g, (i + 1) + "  " + ModeNames[i], f, chips[i], Color.White, TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
                }
                Rectangle tr = new Rectangle(chips[n - 1].Right + 14, bar.Y, tsz.Width + 10, bar.Height);
                TextRenderer.DrawText(g, tail, sf, tr, Color.FromArgb(210, 214, 222), TextFormatFlags.VerticalCenter);
                mosaicButton = delayButton = Rectangle.Empty;
                if (CanStamp)
                {
                    Rectangle screen = Rectangle.Intersect(pr, new Rectangle(Point.Empty, ClientSize));
                    stamps.DrawTools(g, screen, bar.Bottom + 5, selRect.IsEmpty ? "먼저 영역을 끌어 고르세요." : "영역 안 클릭 · Enter로 캡처");
                    // 12/8: 단추에 '언제 쓰는지'를 적고, 마우스를 올리면 아래에 쓰는 법 · 설정에서 단추를 숨길 수 있어요
                    bool useMosaic = MosaicOn, useDelay = DelayOn;
                    int mosaicW = useMosaic ? 250 : 0, delayW = useDelay ? 270 : 0;
                    int toolWidth = mosaicW + delayW + (useMosaic && useDelay ? 16 : 10);
                    if ((useMosaic || useDelay) && screen.Width - 16 >= toolWidth)
                    {
                        var strip = new Rectangle(screen.Left + (screen.Width - toolWidth) / 2, bar.Bottom + 43, toolWidth, 34);
                        using (var bg = new SolidBrush(Theme.Header)) g.FillRectangle(bg, strip);
                        if (useMosaic)
                        {
                            mosaicButton = new Rectangle(strip.X + 5, strip.Y + 3, mosaicW, 28);
                            using (var fill = new SolidBrush(mosaicMode ? Theme.Accent : Color.FromArgb(62, 68, 82))) g.FillRectangle(fill, mosaicButton);
                            TextRenderer.DrawText(g, "이름·번호 가리기 = 모자이크 (M)", sf, mosaicButton, Color.White,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                        }
                        if (useDelay)
                        {
                            delayButton = new Rectangle(strip.Right - delayW - 5, strip.Y + 3, delayW, 28);
                            using (var fill = new SolidBrush(Color.FromArgb(62, 68, 82))) g.FillRectangle(fill, delayButton);
                            TextRenderer.DrawText(g, "펼친 메뉴 찍기 = 3초 뒤 찍기 (T)", sf, delayButton, Color.White,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
                        }
                        string hint = mosaicMode
                            ? (selRect.IsEmpty ? "캡처 영역을 먼저 끌어 고르세요." : "가릴 곳을 끌기 · Ctrl+Z 취소 · Enter로 캡처")
                            : mosaicButton.Contains(mouse) ? "사진 속 이름·전화번호를 가리고 보낼 때 · 누른 뒤 → 찍을 곳 끌기 → 가릴 곳 끌기 → Enter"
                            : delayButton.Contains(mouse) ? "마우스를 대야 펼쳐지는 메뉴를 찍을 때 · 누르면 3초 동안 메뉴를 펼쳐 두면 돼요"
                            : null;
                        if (hint != null)
                        {
                            Size hs = TextRenderer.MeasureText(hint, sf);
                            var line = new Rectangle(screen.Left + (screen.Width - hs.Width - 20) / 2, strip.Bottom + 4, hs.Width + 20, 28);
                            using (var bg = new SolidBrush(Theme.Header)) g.FillRectangle(bg, line);
                            TextRenderer.DrawText(g, hint, sf, line, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
                        }
                    }
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Right) { CancelShot(); return; }
            if (e.Button != MouseButtons.Left) return;
            for (int i = 0; i < chips.Length; i++) if (chips[i].Contains(e.Location)) { ChooseCaptureMode((CapMode)i); return; }
            if (CanStamp && mosaicButton.Contains(e.Location)) { mosaicMode = !mosaicMode; Invalidate(); return; }
            if (CanStamp && delayButton.Contains(e.Location)) { ShootLater(); return; }
            if (CanStamp && mosaicMode && !selRect.IsEmpty)
            {
                if (selRect.Contains(e.Location)) { maskStart = e.Location; masking = true; StartLoupe(); }
                return;
            }
            if (CanStamp && stamps.ButtonAt(e.Location)) { Invalidate(); return; }
            if (CanStamp && stamps.Active && selRect.Contains(e.Location))
            {
                stamps.Add(e.Location);
                Invalidate();
                return;
            }
            if (mosaicMasks.Count != 0) return;
            dragging = true; start = e.Location; selRect = Rectangle.Empty; stamps.Clear(); winPicked = false; winT = 1f; selGen++; gripT = spotT = 1f; ClearGrid(); StartLoupe(); Invalidate();
        }

        // 8차 · 돋보기: 끌기를 시작하면 커서 옆에서 커져요(효과가 꺼져 있으면 바로 다 커진 모습)
        void StartLoupe()
        {
            loupeT = 0f;
            Anim.Run(this, "loupe", LoupeFx.Ms, delegate(float t) { loupeT = t; Invalidate(); });
        }

        // 9차 · 자르기 손잡이: 고른 칸을 그대로 두는 때(모자이크·번호 도장·창 고르기) 네 모서리 손잡이가 바깥에서 딱 붙어요
        void StartGrip()
        {
            int gen = selGen; gripT = 0f;
            Anim.Run(this, "cropgrip", CropGripFx.Ms, delegate(float t) { if (gen == selGen) { gripT = t; Invalidate(); } });
        }

        // 9차 · 강조 조명: 고른 칸을 그대로 두는 때 바깥만 옅게 밝았다가 평소 어둡기로 돌아와요(고른 칸은 계속 밝아요)
        void StartSpot()
        {
            int gen = selGen; spotT = 0f;
            Anim.Run(this, "spotlight", SpotFx.Ms, delegate(float t) { if (gen == selGen) { spotT = t; Invalidate(); } });
        }

        // 8차 · 캡처 취소(Esc·오른쪽 클릭): 고르던 네모가 있었으면 가운데로 오므라드는 표시를 남겨요
        void CancelShot()
        {
            Rectangle sel = selRect;
            Rectangle onScreen = new Rectangle(sel.X + vs.X, sel.Y + vs.Y, sel.Width, sel.Height);
            Close();
            if (!pickMine) ShotCancelFx.Play(onScreen);
        }

        // 8차 · 창 하나 캡처(W): 마우스 아래 창을 고르면 선택 테두리가 그 창에 착 붙어요 · Enter 로 찍어요
        void PickWindow()
        {
            Rectangle? w = WinPick.RectAt(Cursor.Position, Handle);
            if (w == null) return;
            Rectangle sel = Rectangle.Intersect(new Rectangle(w.Value.X - vs.X, w.Value.Y - vs.Y, w.Value.Width, w.Value.Height), new Rectangle(Point.Empty, ClientSize));
            if (sel.Width < 4 || sel.Height < 4) return;
            dragging = false; selRect = sel; stamps.Clear(); winPicked = true; winT = 0f; selGen++;
            Anim.Run(this, "shotwin", WinSnapFx.Ms, delegate(float t) { winT = t; Invalidate(); });
            StartGrip(); StartSpot();
            Invalidate();
        }
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            base.OnMouseCaptureChanged(e);
            if (masking && (Control.MouseButtons & MouseButtons.Left) == 0) CommitMask();
        }

        void CommitMask()
        {
            bool added = pendingMask.Width > 0 && pendingMask.Height > 0;
            if (added) mosaicMasks.Add(pendingMask);
            masking = false;
            pendingMask = Rectangle.Empty;
            if (added)
            {
                // 8차 · 가림 덮임: 놓으면 네모 조각이 왼쪽부터 덮여요(효과가 꺼져 있으면 바로 다 덮임)
                maskNew = mosaicMasks.Count - 1; maskT = 0f;
                Anim.Run(this, "maskfill", MaskFillFx.Ms, delegate(float t) { maskT = t; Invalidate(); });
            }
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            mouse = e.Location;
            if (masking)
                pendingMask = Rectangle.Intersect(selRect, Rectangle.FromLTRB(
                    Math.Min(maskStart.X, mouse.X), Math.Min(maskStart.Y, mouse.Y),
                    Math.Max(maskStart.X, mouse.X) + 1, Math.Max(maskStart.Y, mouse.Y) + 1));
            else if (dragging)
            {
                selRect = Rectangle.FromLTRB(Math.Min(start.X, e.X), Math.Min(start.Y, e.Y), Math.Max(start.X, e.X) + 1, Math.Max(start.Y, e.Y) + 1);
                TrackGrid();
            }
            Invalidate();
        }

        // 9차 · 격자 맞춤: 끄는 동안 가장자리가 100칸 격자 줄에 새로 맞으면 그 줄을 진하게 한 번 보여요(범위는 저절로 움직이지 않아요)
        void TrackGrid()
        {
            if (!Fx.On("gridsnap")) { gridOn.Clear(); gridFresh.Clear(); return; }
            var now = new HashSet<string>(GridSnapFx.Lines(selRect));
            var fresh = new HashSet<string>(now.Where(s => !gridOn.Contains(s)));
            gridOn = now;
            if (fresh.Count == 0) return;
            gridFresh = fresh; gridT = 0f;
            Anim.Run(this, "gridsnap", GridSnapFx.Ms, delegate(float t) { gridT = t; Invalidate(); });
        }
        void ClearGrid() { gridOn.Clear(); gridFresh.Clear(); gridT = 1f; }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (masking && e.Button == MouseButtons.Left)
            {
                OnMouseMove(e);
                CommitMask();
                return;
            }
            if (!dragging || e.Button != MouseButtons.Left) return;
            dragging = false; ClearGrid();
            if (selRect.Width < 4 || selRect.Height < 4)
            {
                selRect = Rectangle.Empty;
                // 글자 뽑기 + 설정 '글씨뽑기자동범위': 끌지 않고 클릭만 하면 마우스 아래 창을 알아서 골라 바로 읽어요
                if (mode == CapMode.Ocr && !pickMine && Store.GetBool("글씨뽑기자동범위", false))
                {
                    PickWindow();
                    if (winPicked && !selRect.IsEmpty) { Finish(selRect); return; }
                }
                Invalidate(); return;
            }
            if (CanStamp && (stamps.Active || mosaicMode)) { StartGrip(); StartSpot(); Invalidate(); return; }
            Rectangle picked = new Rectangle(selRect.X + vs.X, selRect.Y + vs.Y, selRect.Width, selRect.Height);
            bool still = !pickMine && mode != CapMode.Gif && mode != CapMode.LongShot;   // 움직임 녹화·긴 화면에는 표시가 찍힐 수 있어 제외
            Finish(selRect);
            if (still) CropGripFx.Play(picked);   // 9차 · 자르기 손잡이: 찍은 자리 네 모서리에 손잡이가 딱 붙어요
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            Keys k = e.KeyCode;
            if (masking && k != Keys.Escape) return;
            if (CanStamp && MosaicOn && k == Keys.M && e.Modifiers == Keys.None) { mosaicMode = true; Invalidate(); return; }
            if (CanStamp && DelayOn && k == Keys.T && e.Modifiers == Keys.None) { ShootLater(); return; }
            if (CanStamp && mosaicMode && k == Keys.Z && e.Control) { UndoMask(); return; }
            if (k == Keys.W && e.Modifiers == Keys.None && !mosaicMode && mosaicMasks.Count == 0 && !stamps.Active) { PickWindow(); return; }
            if (CanStamp && stamps.Key(e)) { Invalidate(); return; }
            if (k == Keys.Escape) CancelShot();
            else if (k == Keys.D1 || k == Keys.NumPad1) ChooseCaptureMode(CapMode.SaveCopy);
            else if (k == Keys.D2 || k == Keys.NumPad2) ChooseCaptureMode(CapMode.ClipOnly);
            else if (k == Keys.D3 || k == Keys.NumPad3) ChooseCaptureMode(CapMode.Pin);
            else if (k == Keys.D4 || k == Keys.NumPad4) ChooseCaptureMode(CapMode.Ocr);
            else if (k == Keys.D5 || k == Keys.NumPad5) ChooseCaptureMode(CapMode.Gif);
            else if (k == Keys.D6 || k == Keys.NumPad6) ChooseCaptureMode(CapMode.LongShot);
            else if (k == Keys.D7 || k == Keys.NumPad7) ChooseCaptureMode(CapMode.Edit);
            else if (k == Keys.D8 || k == Keys.NumPad8) ChooseCaptureMode(CapMode.Document);
            else if (k == Keys.Enter)
            {
                if (mosaicMode && mosaicMasks.Count == 0) return;
                if ((CanStamp || winPicked) && !selRect.IsEmpty) { Finish(selRect); return; }
                Rectangle mon = Screen.FromPoint(Cursor.Position).Bounds;
                Rectangle r = mon;
                r.Offset(-vs.X, -vs.Y);
                bool still = !pickMine && mode != CapMode.Gif && mode != CapMode.LongShot;   // 움직임 녹화·긴 화면에는 표시가 찍힐 수 있어 제외
                Finish(r);
                if (still) ShotFullFx.Play(mon);   // 8차 · 전체 화면 캡처: 가장자리 테두리가 안쪽으로 모여요
            }
        }

        // 이 화면을 닫고, 3초 뒤 같은 방식으로 다시 찍어요(그 사이에 메뉴를 열어 둘 수 있게)
        void ShootLater()
        {
            CapMode keep = mode;
            Close();
            DelayShot.Toggle(delegate { new CaptureForm(keep).Show(); });
        }

        Bitmap Crop(Rectangle r)
        {
            Bitmap part = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(part))
            {
                g.DrawImage(shot, new Rectangle(0, 0, r.Width, r.Height), r, GraphicsUnit.Pixel);
                if (CanStamp)
                {
                    g.TranslateTransform(-r.X, -r.Y);
                    DrawMosaic(g, r, true);
                    stamps.Draw(g);
                }
            }
            return part;
        }

        void Finish(Rectangle r)
        {
            r.Intersect(new Rectangle(0, 0, shot.Width, shot.Height));
            Hide();
            try
            {
                Bitmap part = Crop(r);
                Point screenPos = new Point(r.X + vs.X, r.Y + vs.Y);
                if (pickMine && PickOnce != null)
                {
                    Action<Bitmap> cb = PickOnce; PickOnce = null;
                    cb(part);
                }
                else if (mode == CapMode.Gif)
                {
                    part.Dispose();
                    Rectangle area = new Rectangle(screenPos, r.Size);
                    // 고르는 화면이 다 사라진 뒤 녹화 시작
                    var go = new System.Windows.Forms.Timer { Interval = 250 };
                    go.Tick += delegate { go.Stop(); go.Dispose(); GifRecorder.Record(area); };
                    go.Start();
                }
                else if (mode == CapMode.LongShot)
                {
                    part.Dispose();
                    Rectangle area = new Rectangle(screenPos, r.Size);
                    var go = new System.Windows.Forms.Timer { Interval = 250 };
                    go.Tick += delegate { go.Stop(); go.Dispose(); LongCapture.Start(area); };
                    go.Start();
                }
                else if (mode == CapMode.Pin)
                {
                    PinForm pf = new PinForm(part, screenPos);
                    pf.Show();
                    CornerFx.Show(new Rectangle(screenPos, r.Size));
                }
                else if (mode == CapMode.Document) { OcrTools.ReadDocument(part, new Rectangle(screenPos, r.Size)); }
                else if (mode == CapMode.Ocr) { OcrTools.ReadToClipboard(part, new Rectangle(screenPos, r.Size), Store.GetBool("글씨뽑기방식안내", true)); CornerFx.Show(new Rectangle(screenPos, r.Size)); }
                else
                {
                    CornerFx.Show(new Rectangle(screenPos, r.Size));
                    bool copied = Copy(part);
                    string saved = null;
                    if (mode != CapMode.ClipOnly && Store.GetBool("캡처파일저장", true)) saved = SaveFile(part);
                    CaptureLog.Add(ModeNames[(int)mode], r.Size, saved);   // 8차 · 캡처 기록(이번에 켠 동안 최근 100개)
                    string msg = mode == CapMode.ClipOnly ? "클립보드에 넣었어요. 붙일 곳에서 Ctrl+V 하세요." :
                        (saved != null ? "복사하고 파일로도 저장했어요.\n(아래 [폴더 열기]로 위치 확인)" : "복사했어요. 붙일 곳에서 Ctrl+V 하세요.");
                    Action open = null;
                    if (mode == CapMode.Edit ? CaptureEditForm.Allowed : CaptureEditForm.Wanted)   // 7번 = 이번만 편집
                        new CaptureEditForm(part, saved != null ? "원본은 복사·저장했어요. 표시한 그림은 [복사]나 [저장]을 눌러야 나가요."
                            : copied ? "원본은 복사했어요. 표시한 그림은 [복사]나 [저장]을 눌러야 나가요."
                            : "복사하지 못했어요. [복사]를 눌러 주세요.").Show();
                    else if (VisualFx.CaptureCardOn) { CaptureCardFx.Show(part, msg, saved, copied); }
                    else if (Store.GetBool("캡처미리보기", true)) Toast.ShowImage(msg, part, open, copied || saved != null, saved);
                    else { if (saved != null) Toast.Saved(msg, saved, null, open); else if (copied) Toast.Done(msg, open); else Toast.Show(msg, open); part.Dispose(); }
                }
            }
            catch (Exception ex) { Store.Log("캡처 " + ex.Message); Toast.Show("캡처하다가 문제가 생겼어요."); }
            Sounds.Play("소리.캡처", "끄기");
            Close();
        }

        internal static Func<Image, bool> CopyForTest;   // 시험이 내 클립보드를 건드리지 않게
        public static bool Copy(Image img)
        {
            if (CopyForTest != null) return CopyForTest(img);
            for (int i = 0; i < 5; i++)
            {
                try { Clipboard.SetImage(img); return true; } catch (Exception ex) { if (i == 4) Store.Log("캡처 복사 " + ex.Message); Thread.Sleep(60); }
            }
            return false;
        }

        public static string SaveFile(Image img, string suffix = "")
        {
            try
            {
                string dir = CaptureDir();
                Directory.CreateDirectory(dir);
                bool jpg = Store.Get("캡처파일형식", "PNG") == "JPG";
                string file = Path.Combine(dir, "캡처_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + suffix + (jpg ? ".jpg" : ".png"));
                img.Save(file, jpg ? ImageFormat.Jpeg : ImageFormat.Png);
                return file;
            }
            catch (Exception ex) { Store.Log("캡처 저장 " + ex.Message); Toast.Show("파일로 저장하지 못했어요: " + ex.Message); return null; }
        }

        public static string CaptureDir()
        {
            string d = Store.Get("캡처폴더", "");
            return d.Trim().Length > 0 ? d : Path.Combine(Store.Dir, "캡처");
        }

        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr process, IntPtr min, IntPtr max);

        protected override void Dispose(bool d)
        {
            if (d) { if (shot != null) shot.Dispose(); if (dim != null) dim.Dispose(); shot = dim = null; }
            base.Dispose(d);
            if (d && Store.GetBool("캡처메모리비우기", true))
            {
                // 화면 전체 그림(모니터 크기 × 2장)을 쓰고 나면 바로 돌려줘요
                GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
                try { SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, new IntPtr(-1), new IntPtr(-1)); } catch { }
            }
        }
    }


    // ───────────────────────── 긴 화면(스크롤) 캡처 ─────────────────────────
    // 고른 곳을 찍고 → 마우스 휠로 조금 내리고 → 또 찍고 … 앞 장과 겹친 줄을 찾아 아래로 이어 붙여요.
    // 끝: 더 안 내려감(같은 화면) · Esc 또는 오른쪽 클릭 · 최대 길이. 위·아래에 붙박이(머리줄·바닥줄)가 있으면 한 번만 넣어요.
    // 인터넷·외부 프로그램 없음. 웹 페이지·한글·엑셀·PDF 등 휠로 내려가는 화면이면 돼요.
    internal static class LongCapture
    {
        [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, int data, UIntPtr extra);
        const uint WHEEL = 0x0800;
        const int MaxHeight = 150000, MaxFrames = 150, Skip = 22;   // 오른쪽 22px(스크롤 막대)는 비교에서 뺌

        static System.Windows.Forms.Timer timer;
        static Rectangle area;
        static List<Bitmap> strips;
        static Bitmap prev;
        static long[] prevSig; static bool[] prevFlat; static byte[][] prevLum;
        static int top, bottom, total, frames, notches, expected, wheel, backs, lost; static bool backing, manual; static Form[] frame;
        static Hook.Proc wheelProc; static IntPtr wheelHook; static volatile int pending; static int slow, still; static bool fed, movedSinceFeed; static volatile bool autoRun; static int sinceFeed;
        static int dirSent, sentSinceMatch; static double pxPerSlice;   // 내가 보낸 방향·횟수 · 한 번에 가장 많이 움직인 px → 이 범위 안에서만 이어지는 곳 찾기(비슷한 줄이 되풀이되는 표에서 엉뚱한 곳에 붙지 않게)
        static long[] pendSig;
        static double speedFrac = 0.2; static bool fastMode; static int recovers;
        static IntPtr target, scrollWnd; static bool usePost; static int way; static object uiaScroll;   // 마우스를 안 움직이고 그 창에 신호만 보냄 · way: 0 휠 신호 → 1 큰 창에 휠 신호 → 2 스크롤 막대 신호 → 3 UI Automation 스크롤 → 4 진짜 마우스 휠(커서가 칸 안일 때만)
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int f);
        [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr h);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int n);
        static string ClassOf(IntPtr h) { var s = new System.Text.StringBuilder(128); try { GetClassName(h, s, 128); } catch { } return s.ToString(); }
        static readonly string[] wayNames = { "휠 신호", "큰 창에 휠 신호", "스크롤 막대 신호", "UI Automation 스크롤", "마우스 휠" };
        // 마우스 없이 내리는 방법을 하나씩 바꿔 봄(처음 한 장도 못 내려갔을 때만)
        static void NextWay()
        {
            while (way < 4)
            {
                way++;
                if (way == 1) { IntPtr r = GetAncestor(target, 2); if (r == IntPtr.Zero || r == target) continue; }
                if (way == 2) { scrollWnd = IntPtr.Zero; for (IntPtr h = target; h != IntPtr.Zero; h = GetParent(h)) if ((GetWindowLong(h, -16) & 0x200000) != 0) { scrollWnd = h; break; } if (scrollWnd == IntPtr.Zero) scrollWnd = target; }
                if (way == 3) { uiaScroll = FindUiaScroll(); if (uiaScroll == null) continue; }
                break;
            }
            if (way >= 4) { way = 4; usePost = false; BotBannerKit.BotControl.Begin("척척 긴 화면 캡처", "휠을 굴리며 찍는 중"); }   // 🤖 마우스 없이 안 내려가서 진짜 휠로 바꿈 → 표시 켬
            Store.Log("긴 화면: 안 내려가서 바꿈 → " + wayNames[way] + " (창 " + ClassOf(target) + ")");
        }
        static object FindUiaScroll()
        {
            try
            {
                Point p = Center;
                var el = System.Windows.Automation.AutomationElement.FromPoint(new System.Windows.Point(p.X, p.Y));
                var walker = System.Windows.Automation.TreeWalker.ControlViewWalker;
                for (int i = 0; el != null && i < 25; i++)
                {
                    object pat;
                    if (el.TryGetCurrentPattern(System.Windows.Automation.ScrollPattern.Pattern, out pat))
                    { var sp = (System.Windows.Automation.ScrollPattern)pat; if (sp.Current.VerticallyScrollable) return sp; }
                    el = walker.GetParent(el);
                }
            }
            catch (Exception ex) { Store.Log("긴 화면 UIA 못 찾음: " + ex.Message); }
            return null;
        }
        static volatile bool uiaBusy;
        static void SendBg(int send)
        {
            Point p = Center; bool down = send < 0;
            IntPtr lp = (IntPtr)(((p.Y & 0xFFFF) << 16) | (p.X & 0xFFFF));
            if (way == 0) PostMessage(target, 0x020A, (IntPtr)(send << 16), lp);
            else if (way == 1) PostMessage(GetAncestor(target, 2), 0x020A, (IntPtr)(send << 16), lp);
            else if (way == 2) { int n = Math.Max(1, Math.Abs(send) / 40); for (int i = 0; i < n; i++) PostMessage(scrollWnd, 0x0115, (IntPtr)(down ? 1 : 0), IntPtr.Zero); PostMessage(scrollWnd, 0x0115, (IntPtr)8, IntPtr.Zero); }   // WM_VSCROLL 한 줄씩 + 끝
            else if (way == 3)
            {
                var sp = uiaScroll as System.Windows.Automation.ScrollPattern; if (sp == null || uiaBusy) return;
                int n = Math.Max(1, Math.Abs(send) / 120);
                uiaBusy = true;
                System.Threading.ThreadPool.QueueUserWorkItem(delegate { try { for (int i = 0; i < n; i++) sp.Scroll(System.Windows.Automation.ScrollAmount.NoAmount, down ? System.Windows.Automation.ScrollAmount.SmallIncrement : System.Windows.Automation.ScrollAmount.SmallDecrement); } catch { } finally { uiaBusy = false; } });
            }
        }
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; }
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PT p);
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        static Point Center { get { return new Point(area.X + area.Width / 2, area.Y + area.Height / 2); } }
        static bool CursorIn { get { try { return area.Contains(Cursor.Position); } catch { return false; } } }

        // ── 📏 위치 방식 ──────────────────────
        // 엣지·크롬은 UI Automation으로 '지금 몇 % 위치 · 한 화면이 전체의 몇 %'를 알려 줌 → 그림 맞추기 대신 숫자로 정확히 붙임.
        // 내리기도 SetScrollPercent(마우스·키보드 안 씀). 그림 맞추기는 ±12px 안에서 조금 고치기만.
        static bool posMode; static System.Windows.Automation.AutomationElement posEl; static System.Windows.Automation.ScrollPattern posSp;
        static System.Threading.Thread posThread; static volatile bool posDone, posStop; static string posWhy; static double posFrac = 0.7;
        static bool TryStartPos()
        {
            try
            {
                IntPtr root = GetAncestor(target, 2);
                if (ClassOf(root) != "Chrome_WidgetWin_1") return false;   // 엣지·크롬·웨일 등 크로뮴 창만(다른 프로그램은 % 와 px가 딱 맞지 않을 수 있어서 옛 방식)
                Point p = Center;
                var el = System.Windows.Automation.AutomationElement.FromPoint(new System.Windows.Point(p.X, p.Y));
                var walker = System.Windows.Automation.TreeWalker.ControlViewWalker;
                for (int i = 0; el != null && i < 40; i++)
                {
                    object pat;
                    if (el.TryGetCurrentPattern(System.Windows.Automation.ScrollPattern.Pattern, out pat))
                    {
                        var sp = (System.Windows.Automation.ScrollPattern)pat;
                        double vs = sp.Current.VerticalViewSize;
                        System.Windows.Rect r = el.Current.BoundingRectangle;
                        if (sp.Current.VerticallyScrollable && vs > 0 && vs < 100 && r.Height >= area.Height * 0.5)
                        { posEl = el; posSp = sp; Store.Log("긴 화면: 위치 방식 · 한 화면 " + vs.ToString("0.####") + "% · 위치 " + sp.Current.VerticalScrollPercent.ToString("0.####") + "% · 문서 높이 " + (int)r.Height); return true; }
                    }
                    el = walker.GetParent(el);
                }
            }
            catch (Exception ex) { Store.Log("긴 화면 위치 방식 못 씀: " + ex.Message); }
            return false;
        }
        // 지금 위치(px · 문서 맨 위에서 화면 맨 위까지) · T=전체 높이 · Hd=보이는 높이
        static double PosRead(out double T, out double Hd, out double pct)
        {
            System.Windows.Rect r = posEl.Current.BoundingRectangle; Hd = r.Height;
            double vs = posSp.Current.VerticalViewSize; pct = posSp.Current.VerticalScrollPercent;
            if (vs <= 0 || vs >= 100 || pct < 0) { T = Hd; pct = 100; return 0; }
            T = Hd * 100.0 / vs; return pct / 100.0 * (T - Hd);
        }
        static void PosSet(double pct)
        {
            try { posSp.SetScrollPercent(-1, Math.Max(0, Math.Min(100, pct))); } catch (Exception ex) { Store.Log("긴 화면 위치 옮기기 실패: " + ex.Message); }
        }
        // 숫자·화면이 둘 다 멈출 때까지 기다렸다 찍음(그림 불러오는 중·움직이는 중 장은 안 씀 · 최대 약 4초)
        static double PosStable(out Bitmap cur, out long[] cs, out bool[] cf, out byte[][] cl, out double T, out double Hd, out double pct)
        {
            cur = null; cs = null; cf = null; cl = null; double lq = double.NaN; T = Hd = pct = 0; int ok = 0;
            for (int i = 0; i < 45 && !posStop; i++)
            {
                System.Threading.Thread.Sleep(i == 0 ? 60 : 45);   // 11/30 '너무 오래 걸려' → 기다림 줄임(120/90 → 60/45)
                double t, h, pc; double q = PosRead(out t, out h, out pc);
                Bitmap b = Grab(); long[] s; bool[] f; byte[][] l; Sig(b, out s, out f, out l);
                bool same = false;
                if (cs != null && Math.Abs(q - lq) < 0.5) { int eq = 0; for (int y = 0; y < s.Length; y++) if (s[y] == cs[y]) eq++; same = eq >= s.Length * 97 / 100; }
                if (cur != null) cur.Dispose();
                cur = b; cs = s; cf = f; cl = l; lq = q; T = t; Hd = h; pct = pc;
                if (same) { if (++ok >= 1) break; } else ok = 0;
            }
            return lq;
        }
        // UIA 숫자로 낸 이동량 근처(±12px)에서 밝기가 가장 잘 맞는 곳 · 흰 여백뿐이면 숫자 그대로
        static int PosRefine(byte[][] pl, bool[] pf, byte[][] cl, bool[] cf, double draw, int Ha)
        {
            int d0 = (int)Math.Round(draw), best = d0; double bestS = double.MaxValue, s0 = double.MaxValue;
            for (int dd = d0 - 3; dd <= d0 + 3; dd++)   // 엣지 숫자는 정확(시험에서 늘 맞음) → 아주 조금만 고침(±12면 되풀이 무늬에 속아 12px 틀림 · 11/30)
            {
                if (dd < 1 || dd > Ha - 30) continue;
                long sum = 0; long n = 0;
                for (int y = 0; y + dd < Ha; y += 2)
                {
                    if (pf[y + dd] && cf[y]) continue;
                    byte[] a = pl[y + dd], b = cl[y]; int w = Math.Min(a.Length, b.Length);
                    for (int k = 0; k < w; k += 2) sum += Math.Abs(a[k] - b[k]);
                    n += (w + 1) / 2;
                }
                if (n < 300) continue;
                double sc = sum / (double)n;
                if (dd == d0) s0 = sc;
                if (sc < bestS) { bestS = sc; best = dd; }
            }
            if (bestS == double.MaxValue || s0 <= bestS * 1.6 + 0.3) return d0;   // 확실히 더 잘 맞을 때만 바꿈
            return best;
        }
        static void PosRun()
        {
            string why = "끝까지 왔어요"; bool dbg = Environment.GetEnvironmentVariable("CHEOK_TEST_LONG") != null;
            Bitmap pf = null; long[] ps = null; bool[] pfl = null; byte[][] pl = null;
            try
            {
                int Ha = area.Height; double T, Hd, pct;
                double qaPrev = PosStable(out pf, out ps, out pfl, out pl, out T, out Hd, out pct);
                double qr = 0, appendedEnd = -1; int noMove = 0, gaps = 0;
                while (!posStop)
                {
                    if (!autoRun) { System.Threading.Thread.Sleep(150); continue; }
                    if (total >= MaxHeight) { why = "최대 길이까지 찍었어요"; break; }
                    double maxQ = T - Hd;
                    if (maxQ <= 0 || pct >= 99.995 || qaPrev >= maxQ - 0.5) break;
                    double tq = Math.Min(maxQ, qaPrev + Ha * posFrac);
                    PosSet(tq / maxQ * 100.0);
                    Bitmap cur; long[] cs; bool[] cf; byte[][] cl;
                    double qa = PosStable(out cur, out cs, out cf, out cl, out T, out Hd, out pct);
                    if (posStop || cur == null) { if (cur != null) cur.Dispose(); break; }
                    double draw = qa - qaPrev;
                    if (draw < 0.5) { cur.Dispose(); if (++noMove >= 3) break; continue; }   // 3번 보내도 안 움직임 = 끝
                    noMove = 0;
                    int d = PosRefine(pl, pfl, cl, cf, draw, Ha);
                    int tf = 0; while (tf < Ha / 3 && cs[tf] == ps[tf]) tf++;                       // 위 붙박이 줄(사이트 머리띠)
                    int bf = 0; while (bf < Ha / 3 && cs[Ha - 1 - bf] == ps[Ha - 1 - bf]) bf++;     // 아래 붙박이 줄
                    if (appendedEnd < 0) { AddStrip(pf, 0, Ha - bf); appendedEnd = Ha - bf; }      // 첫 장(아래 붙박이 줄은 마지막에 한 번만)
                    double qrNew = qr + d;
                    int s = (int)Math.Round(appendedEnd - qrNew);
                    if (dbg) Store.Log("긴화면 위치 " + qa.ToString("0.0") + " 숫자 " + draw.ToString("0.0") + " 맞춤 " + d + " 위 " + tf + " 아래 " + bf + " 시작줄 " + s + " 합 " + total + " 전체 " + (int)T);
                    if (s < tf || s < 0)   // 너무 많이 내려가 빈 곳이 생김 → 앞 자리로 돌아가 더 조금씩
                    {
                        cur.Dispose(); posFrac = Math.Max(0.25, posFrac * 0.6);
                        if (++gaps > 6) { why = "이어 붙일 곳을 못 찾아 멈췄어요"; break; }
                        PosSet(qaPrev / Math.Max(1, maxQ) * 100.0);
                        Bitmap tmp; long[] a1; bool[] a2; byte[][] a3; double t2, h2, p2;
                        qaPrev = PosStable(out tmp, out a1, out a2, out a3, out t2, out h2, out p2);
                        if (tmp != null) { pf.Dispose(); pf = tmp; ps = a1; pfl = a2; pl = a3; }   // 같은 자리로 돌아왔으니 qr 그대로
                        continue;
                    }
                    AddStrip(cur, s, Ha - bf);
                    appendedEnd = Math.Max(appendedEnd, qrNew + Ha - bf); qr = qrNew; qaPrev = qa; frames++;
                    pf.Dispose(); pf = cur; ps = cs; pfl = cf; pl = cl;
                    badgeDirty = true;
                }
                if (posStop && why == "끝까지 왔어요") why = null;
                if (pf != null)
                {
                    if (appendedEnd < 0) AddStrip(pf, 0, Ha);
                    else AddStrip(pf, (int)Math.Round(appendedEnd - qr), Ha);   // 마지막 장 남은 아래쪽(+아래 붙박이 줄)
                }
            }
            catch (Exception ex) { Store.Log("긴 화면 위치 방식 " + ex.Message); why = "문제가 생겨 여기까지 찍었어요"; }
            finally
            {
                if (pf != null) { if (prev != null) prev.Dispose(); prev = pf; }
                posWhy = why; posDone = true;
            }
        }
        static void PosTick()
        {
            if (CursorIn && Native.Down(0x1B)) reqStop = "멈췄어요";
            if (reqStop != null && !posStop) { stopWhy = reqStop; posStop = true; }
            if (badgeDirty) { badgeDirty = false; UpdateBadge(); }
            if (posDone || posStop)
            {
                if (posThread != null) { posThread.Join(5000); posThread = null; }
                if (stopWhy == null) stopWhy = posWhy;
                posMode = false; bottom = -1;
                Finish();
            }
        }
        static Hook.Proc keyProc; static IntPtr keyHook; static volatile string reqStop;   // 직접 모드 키(Enter 끝·Esc 멈춤·Space 자동 내리기 멈춤/다시)는 뒤 창으로 안 보냄   // 직접 모드: 고른 곳 위에서 굴린 휠을 잘게 나눠 내림
        static Point oldCursor;
        static Form badge; static Label badgeText;
        static string stopWhy;

        public static bool Busy { get { return timer != null; } }
        static int ReadInt(string key, int def) { int v; return int.TryParse(Store.Get(key, def.ToString()), out v) ? v : def; }

        public static void Start(Rectangle a)
        {
            if (timer != null) return;
            area = a; strips = new List<Bitmap>(); top = bottom = -1; total = 0; frames = 1; stopWhy = null; retries = 0; backs = 0; backing = false; lost = 0;
            string how = Store.Get("캡처.긴화면방식", "부드럽게");
            manual = how != "자동";   // 직접 = 사용자가 휠로 내리는 대로 따라 찍기
            smooth = false; if (how == "부드럽게") manual = true;   // 부드럽게(연속 내리기)는 애니메이션 중 번짐이 있어 직접 방식을 작게 자주 찍어 위·아래로 맞춤
            prev = Grab(); Sig(prev, out prevSig, out prevFlat, out prevLum);
            float scale = 1f; try { scale = (float)MultiMon.ScaleAt(new Point(a.X + a.Width / 2, a.Y + a.Height / 2)); } catch { }   // 고른 곳이 있는 모니터 배율(화면 전체 DC 아님)
            int step = (int)(100 * scale);                               // 휠 한 칸 ≈ 100px(웹 기준)
            notches = Math.Max(1, Math.Min(6, (int)(area.Height * 0.55 / Math.Max(1, step))));
            expected = notches * step; wheel = 40;   // 처음엔 조금만(엣지는 한 칸에 화면 대부분을 내려서) → 얼마나 내려갔는지 보고 맞춤
            oldCursor = Cursor.Position;
            ShowBadge(); ShowFrame();
            string spd = Store.Get("캡처.긴화면속도", "보통"); fastMode = spd != "보통";   // 한 번에 고른 높이의 몇 %를 내릴지(겹치는 부분이 줄면 이어 붙일 곳 찾기가 어려워짐)
            speedFrac = spd == "아주 빠름" ? 0.6 : spd == "빠름" ? 0.4 : 0.2;   // 보통 = 한 번에 고른 높이의 20%(조금씩 자주 · 겹침이 넉넉해 잘 안 잃음)
            smFrac = spd == "아주 빠름" ? 0.14 : spd == "빠름" ? 0.09 : 0.05;
            pos = 0; smLost = 0; sentUnits = 0; pxPerUnit = 0; lastAbsShift = 0; noMove = 0; deadRun = 0; lastUserWheel = Environment.TickCount - 10000;
            timer = new System.Windows.Forms.Timer { Interval = smooth ? 100 : manual ? 120 :Math.Max(250, Math.Min(2000, ReadInt("캡처.스크롤간격", 450))) };
            timer.Tick += delegate { Tick(); };
            if (!manual) Scroll();
            else { pending = 0; slow = 40; still = 0; recovers = 0; lastSig = null; waitStable = 0; predict = -1; lastM = 0; dirSent = 0; sentSinceMatch = 0; pxPerSlice = 0; fed = false; pendSig = null; reqStop = null; autoRun = Store.GetBool("캡처.긴화면자동내리기", true);
                PT pc; pc.X = Center.X; pc.Y = Center.Y; target = WindowFromPoint(pc); usePost = target != IntPtr.Zero && Store.GetBool("캡처.긴화면마우스자유", true); way = usePost ? 0 : 4; uiaScroll = null; Store.Log("긴 화면 시작: 창 " + ClassOf(target) + (usePost ? " · 마우스 자유" : ""));
                posMode = false; posDone = posStop = false; posWhy = null;
                if (usePost && Store.GetBool("캡처.긴화면위치", true) && TryStartPos())
                {
                    posMode = true; posFrac = spd == "아주 빠름" ? 0.93 : spd == "빠름" ? 0.9 : 0.88;   // 위치 방식은 숫자로 붙여서 겹침이 조금만 있어도 됨(11/30 '너무 오래 걸려' 0.7 → 0.88) bottom = -1; badgeDirty = true;
                    posThread = new System.Threading.Thread(PosRun) { IsBackground = true, Name = "긴화면위치" }; posThread.Start();
                }
                StartHooks();  }
            // 🤖 12/1 척척이 직접 휠을 굴리는 방식(자동·마우스 휠)일 때만 '봇 조작 중' 표시 · 위치 방식·창에 신호 보내기는 마우스를 안 써서 표시 안 함
            if (!manual || !usePost) BotBannerKit.BotControl.Begin("척척 긴 화면 캡처", "휠을 굴리며 찍는 중");
            timer.Start();
        }

        // 사람이 굴린 휠(아래쪽)만 붙잡아 한 칸씩 쌓아 두고, Tick 마다 조금씩 대신 굴림(엣지는 한 칸에 화면 대부분이 내려가 이어 붙일 곳이 없어져서)
        static IntPtr WheelProc(int code, IntPtr w, IntPtr l)
        {
            int msg = w.ToInt32();
            if (posMode) return Hook.CallNextHookEx(wheelHook, code, w, l);   // 위치 방식: 휠·클릭은 그대로 페이지로(척척이 숫자로 따라감)
            if (code >= 0 && (msg == 0x0201 || msg == 0x0202))   // 고른 곳 안을 누르면 = 여기까지(누른 것은 뒤 창으로 안 보냄)
            {
                Hook.MS m = (Hook.MS)Marshal.PtrToStructure(l, typeof(Hook.MS));
                if (m.extra != (IntPtr)0xC4EC && area.Contains(m.x, m.y) && !usePost) { if (msg == 0x0201) reqStop = "끝"; return (IntPtr)1; }   // 마우스 자유 모드에선 칸 안 클릭이 그대로 페이지로 전달 → 끝은 아래 표 [끝내기]·Enter
            }
            if (code >= 0 && msg == 0x020A)
            {
                Hook.MS m = (Hook.MS)Marshal.PtrToStructure(l, typeof(Hook.MS));
                if (Environment.GetEnvironmentVariable("CHEOK_TEST_LONG") != null) Store.Log("긴화면 휠 " + m.x + "," + m.y + " data " + ((short)((m.data >> 16) & 0xFFFF)) + " extra " + m.extra + " 안 " + area.Contains(m.x, m.y) + " 쌓임 " + pending);
                if (smooth)   // 부드럽게: 사용자 휠은 그대로 페이지로(올리든 내리든 화면을 보고 맞춤) · 그동안 자동 내리기는 잠깐 쉼
                {
                    if (m.extra != (IntPtr)0xC4EC && area.Contains(m.x, m.y)) lastUserWheel = Environment.TickCount;
                    return Hook.CallNextHookEx(wheelHook, code, w, l);
                }
                if (m.extra != (IntPtr)0xC4EC && area.Contains(m.x, m.y))   // 내가 보낸 것(표시 0xC4EC)만 통과
                {
                    int delta = (short)((m.data >> 16) & 0xFFFF);
                    int units = Math.Max(1, Math.Abs(delta) / 40);          // 휠 한 칸 = 40씩 3번(보통 빠르기 그대로, 잘게만 나눔)
                    if (delta < 0) pending = Math.Min(90, Math.Max(0, pending) + units);
                    else { pending = Math.Max(-90, Math.Min(0, pending) - units); if (autoRun) { autoRun = false; badgeDirty = true; } }   // 위로 = 너무 내려간 만큼 잘라내기 + 자동 내리기 멈춤
                    return (IntPtr)1;
                }
            }
            return Hook.CallNextHookEx(wheelHook, code, w, l);
        }
        static void Feed()
        {
            if (fed && sinceFeed < 2) return;                          // 앞에 보낸 것이 그려질 틈(0.24초)
            if (fed && !movedSinceFeed) { if (sinceFeed < 4) return; if (++still >= 2 && slow < 120) { slow = 120; pxPerSlice = 0; } if (still >= 4 && usePost && strips.Count == 0) { NextWay(); still = 2; badgeDirty = true; } }   // 조금씩 보내도 안 움직이는 프로그램(메모장 등) → 한 칸씩
            int send = 0;
            int k = (pxPerSlice > 0 && lastM > 0) ? Math.Max(1, Math.Min(12, (int)Math.Round(lastM * speedFrac / pxPerSlice))) : 1;   // 얼마나 내려가는지 알면 한 번에 고른 높이의 40~75%(설정 '캡처.긴화면속도')
            if (pending > 0) { send = -slow * k; pending = Math.Max(0, pending - k * slow / 40); }
            else if (pending < 0) { send = slow; pending = Math.Min(0, pending + slow / 40); k = 1; }
            else if (autoRun) send = -slow * k;
            if (send == 0) return;
            if (send > 0 && sinceFeed < 2) return;
            if (!usePost && !CursorIn) { if (badgeText != null) badgeText.Text = "이 프로그램은 마우스로만 내려가요 → 마우스를 빨간 칸 안에 올려 두세요 · Enter = 여기까지"; return; }
            int dir = send < 0 ? 1 : -1;
            if (dir != dirSent) { dirSent = dir; sentSinceMatch = 0; }
            sentSinceMatch += k;
            if (send < 0) { fed = true; movedSinceFeed = false; }
            sinceFeed = 0;
            try
            {
                if (usePost)
                {
                    SendBg(send);   // 마우스는 그대로
                }
                else mouse_event(WHEEL, 0, 0, send, (UIntPtr)0xC4EC);
            }
            catch { }
        }

        static bool spaceHeld; static volatile bool badgeDirty;
        static System.Threading.Thread hookThread; static uint hookThreadId;
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint id, int msg, IntPtr w, IntPtr l);
        // 휠·클릭·키 받기는 따로 일꾼(스레드)에서: 화면 비교 계산이 길어져도 Windows가 받기를 끊지 않게
        static void StartHooks()
        {
            keyProc = KeyProc; wheelProc = WheelProc;
            var ready = new System.Threading.ManualResetEvent(false);
            hookThread = new System.Threading.Thread(delegate ()
            {
                hookThreadId = GetCurrentThreadId();
                IntPtr mod = Hook.GetModuleHandle(null);
                keyHook = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, keyProc, mod, 0);
                wheelHook = Hook.SetWindowsHookEx(Hook.WH_MOUSE_LL, wheelProc, mod, 0);
                ready.Set();
                Application.Run();
                if (wheelHook != IntPtr.Zero) Hook.UnhookWindowsHookEx(wheelHook);
                if (keyHook != IntPtr.Zero) Hook.UnhookWindowsHookEx(keyHook);
                wheelHook = keyHook = IntPtr.Zero;
            }) { IsBackground = true, Name = "긴화면받기" };
            hookThread.SetApartmentState(System.Threading.ApartmentState.STA);
            hookThread.Start();
            ready.WaitOne(2000);
        }
        static void StopHooks()
        {
            if (hookThread == null) return;
            PostThreadMessage(hookThreadId, 0x0012, IntPtr.Zero, IntPtr.Zero);   // WM_QUIT
            hookThread.Join(1000); hookThread = null;
        }
        static IntPtr KeyProc(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                Hook.KBD k = (Hook.KBD)Marshal.PtrToStructure(l, typeof(Hook.KBD));
                int m = w.ToInt32(); bool down = m == 0x100 || m == 0x104;
                if ((k.flags & Hook.LLKHF_INJECTED) == 0 && (k.vk == 0x0D || k.vk == 0x1B || k.vk == 0x20) && (CursorIn || (k.vk == 0x20 && spaceHeld)))
                {
                    if (k.vk == 0x0D && down) reqStop = "끝";
                    else if (k.vk == 0x1B && down) reqStop = "멈췄어요";
                    else if (k.vk == 0x20) { if (down && !spaceHeld) { autoRun = !autoRun; badgeDirty = true; } spaceHeld = down; }
                    return (IntPtr)1;   // 뒤 창(엑셀·브라우저)에는 안 보냄
                }
            }
            return Hook.CallNextHookEx(keyHook, code, w, l);
        }

        // 위로 올린 만큼 끝에서 잘라내기 · 처음 장보다 더 위로는 못 자름(false)
        static bool Trim(int n, int firstLen)
        {
            if (total - n < firstLen) return false;
            while (n > 0 && strips.Count > 0)
            {
                int last = strips.Count - 1; Bitmap s = strips[last];
                if (s.Height <= n) { n -= s.Height; total -= s.Height; s.Dispose(); strips.RemoveAt(last); }
                else { Bitmap t = s.Clone(new Rectangle(0, 0, s.Width, s.Height - n), s.PixelFormat); total -= n; n = 0; s.Dispose(); strips[last] = t; }
            }
            return true;
        }

        // 안내판 글(직접 안내판은 글 자리 760px · 자동은 440px 안에 들어가야 해요)
        internal static string BadgeText(bool byHand, bool pos, bool running, bool post, int count, int height)
        {
            if (pos) return "📏 위치 방식 · " + (running ? "내리는 중" : "멈춤") + " · " + height + "px · [끝내기]·칸 위 Enter · Space 멈춤/다시 · 칸만 안 가리면 OK";
            if (!byHand) return "긴 화면 찍는 중 · " + count + "장 · " + height + "px · Esc·오른쪽 클릭 마무리";
            return (running ? "내리는 중" : "멈춤") + " · " + height + "px · " + (post ? "[끝내기]·칸 위 Enter" : "칸 안 클릭 = 여기까지")
                + " · Space " + (running ? "멈춤" : "다시") + " · 휠 위 = 잘라내기" + (post ? " · 칸만 안 가리면 다른 일 OK" : "");
        }

        static void UpdateBadge()
        {
            if (badgeText == null) return;
            int px = strips.Count == 0 ? area.Height : total + Math.Max(0, bottom);
            if (smooth) { badgeText.Text = (UserWheeling ? "직접 움직이는 중" : autoRun ? "부드럽게 내리는 중" : "멈춤") + " · " + Math.Max(total, area.Height) + "px · [끝내기]·Enter · Space 멈춤/다시 · 휠로 올리거나 내려도 알아서 이어 붙여요"; return; }
            badgeText.Text = BadgeText(manual, posMode, autoRun, usePost, frames, posMode ? Math.Max(total, area.Height) : manual ? px : total);
        }

        static void Scroll()        {
            try { Cursor.Position = new Point(area.X + area.Width / 2, area.Y + area.Height / 2); mouse_event(WHEEL, 0, 0, -wheel, UIntPtr.Zero); } catch { }
        }
        static void ScrollBack()   // 너무 많이 내려가 겹치는 곳이 없을 때 같은 만큼 다시 올림
        {
            try { Cursor.Position = new Point(area.X + area.Width / 2, area.Y + area.Height / 2); mouse_event(WHEEL, 0, 0, wheel, UIntPtr.Zero); } catch { }
        }

        static Bitmap Grab()
        {
            Bitmap b = new Bitmap(area.Width, area.Height, PixelFormat.Format32bppArgb);
            using (ClickDots.Out())
            using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(area.Location, Point.Empty, area.Size);
            return b;
        }

        // 줄마다 지문(해시) + 한 가지 색만 있는 줄인지 + 밝기 요약(4칸마다 1개 · 웹은 소수점만큼 내려가 글자가 살짝 달라져서 '거의 같음' 비교용)
        static void Sig(Bitmap b, out long[] sig, out bool[] flat) { byte[][] lum; Sig(b, out sig, out flat, out lum); }
        static void Sig(Bitmap b, out long[] sig, out bool[] flat, out byte[][] lum)
        {
            int w = b.Width, h = b.Height, use = Math.Max(1, w - Skip);
            sig = new long[h]; flat = new bool[h]; lum = new byte[h][];
            int lw = Math.Max(1, use / 4);
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                int[] row = new int[w];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, w);
                    unchecked
                    {
                        long hsh = (long)14695981039346656037UL; bool same = true; int f0 = row[0];
                        for (int x = 0; x < use; x++) { int p = row[x] & 0xFFFFFF; hsh = (hsh ^ p) * 1099511628211L; if (p != (f0 & 0xFFFFFF)) same = false; }
                        sig[y] = hsh; flat[y] = same;
                    }
                    byte[] l = new byte[lw];
                    for (int k = 0; k < lw; k++)
                    {
                        int s = 0;
                        for (int x = k * 4; x < k * 4 + 4 && x < use; x++) { int p = row[x]; s += ((p >> 16) & 255) * 3 + ((p >> 8) & 255) * 6 + (p & 255); }
                        l[k] = (byte)(s / 40);
                    }
                    lum[y] = l;
                }
            }
            finally { b.UnlockBits(d); }
        }

        static void Tick()
        {
            BotBannerKit.BotControl.Tick();   // 🤖 표시 켜져 있으면 살아 있다고 알림(안 켜져 있으면 아무 일 없음)
            if (posMode) { PosTick(); return; }
            if (smooth) { SmoothTick(); return; }
            if ((!manual && (Native.Down(0x1B) || Native.Down(0x02))) || (manual && CursorIn && Native.Down(0x1B))) { stopWhy = "멈췄어요"; Finish(); return; }   // 직접 모드: 오른쪽 클릭은 페이지로(끝·멈춤은 [끝내기]·Esc만)   // Esc · 오른쪽 버튼(직접 모드는 빨간 칸 안에서만)
            if (manual && reqStop != null) { stopWhy = reqStop; Finish(); return; }
            if (manual) sinceFeed++;
            if (badgeDirty) { badgeDirty = false; UpdateBadge(); }                 // 클릭·Enter = 여기까지 · Esc = 멈춤
            Bitmap cur = Grab(); long[] cs; bool[] cf; byte[][] cl; Sig(cur, out cs, out cf, out cl);
            int H = cs.Length;
            if (manual)   // 화면이 멈춘 장(앞 장과 97% 넘게 같음)만 씀: 내려가는 중·그림 불러오는 중에 찍으면 틀리게 붙어서
            {
                int eq = 0;
                if (lastSig != null && lastSig.Length == H) for (int i = 0; i < H; i++) if (cs[i] == lastSig[i]) eq++;
                bool stable = lastSig != null && eq >= H * 97 / 100;
                lastSig = cs;
                if (!stable && waitStable < 6) { waitStable++; cur.Dispose(); return; }
                waitStable = 0;
            }
            if (backing)   // 되돌려 올린 뒤: 앞 장과 같아졌으면 더 조금씩 내려가기
            {
                bool same = true; for (int i = 0; i < H; i++) if (cs[i] != prevSig[i]) { same = false; break; }
                if (!same && retries < 2) { retries++; cur.Dispose(); return; }
                backing = false; retries = 0;
                if (same) { cur.Dispose(); Scroll(); return; }
            }
            if (top < 0)
            {
                int t = 0; while (t < H && cs[t] == prevSig[t]) t++;
                if (t >= H && manual) { cur.Dispose(); Feed(); return; }   // 아직 안 내림 → 기다리기
                if (t >= H && retries < 2) { retries++; cur.Dispose(); return; }   // 아직 안 내려갔을 수 있어 한 박자 더
                if (t >= H && wheel < 120 * notches) { wheel = 120 * notches; retries = 0; cur.Dispose(); Scroll(); return; }   // 메모장 등은 조금 돌리면 안 움직임 → 보통 칸 수로
                if (t >= H) { cur.Dispose(); stopWhy = strips.Count == 0 ? "안 내려가요 (스크롤되는 곳 안쪽을 골라 주세요)" : "끝까지 왔어요"; Finish(); return; }
                int b = 0; while (b < H - t && cs[H - 1 - b] == prevSig[H - 1 - b]) b++;
                top = Math.Min(t, H / 3); bottom = Math.Min(b, H / 3);
            }
            int M = H - top - bottom; lastM = M;
            int limit = (manual && pxPerSlice > 0) ? (int)(pxPerSlice * (sentSinceMatch + 1) * 2) + 40 : int.MaxValue;
            predict = (manual && pxPerSlice > 0 && sentSinceMatch > 0) ? pxPerSlice * sentSinceMatch : -1;   // 보낸 만큼이면 이쯤 내려갔을 것
            int dy = (manual && dirSent < 0) ? -1 : FindShift(cs, cf, cl, M, false, limit);
            if (manual && Environment.GetEnvironmentVariable("CHEOK_TEST_LONG") != null) Store.Log("긴화면 점검 dy " + dy + " 점수 " + lastScore.ToString("0.00") + " 후보 " + lastBest + " 위 " + top + " 아래 " + bottom);
            if (manual && dy < 0 && strips.Count == 0 && sentSinceMatch == 0)   // 아직 아무것도 안 보냈는데 화면이 바뀜(늦게 그려짐·창 이동) → 지금 화면을 시작으로
            {
                prev.Dispose(); prev = cur; prevSig = cs; prevFlat = cf; prevLum = cl; top = bottom = -1; lost = 0; Feed(); return;
            }
            if (manual && dy < 0)   // 아래로는 안 맞음 → 위로 올렸는지 보기(올린 만큼 잘라내기)
            {
                int up = dirSent < 0 ? FindShift(cs, cf, cl, M, true, limit) : -1;
                if (Environment.GetEnvironmentVariable("CHEOK_TEST_LONG") != null) Store.Log("긴화면 위로 " + up + " 점수 " + lastScore.ToString("0.00") + " 보냄 " + sentSinceMatch + " 범위 " + limit + " 합 " + total);
                if (up > 0) sentSinceMatch = 0;
                if (up > 0)
                {
                    if (strips.Count == 0) { prev.Dispose(); prev = cur; prevSig = cs; prevFlat = cf; prevLum = cl; }   // 아직 하나도 안 붙였으면 시작 위치를 위로
                    else if (Trim(up, H - bottom)) { prev.Dispose(); prev = cur; prevSig = cs; prevFlat = cf; prevLum = cl; }
                    else { foreach (Bitmap s in strips) s.Dispose(); strips.Clear(); total = 0; prev.Dispose(); prev = cur; prevSig = cs; prevFlat = cf; prevLum = cl; }   // 처음보다 더 위 = 거기서 새로 시작
                    lost = 0; UpdateBadge(); Feed(); return;
                }
            }
            if (manual && dy <= 0)   // 직접 모드: 안 움직였거나(0) 위로 올렸거나 너무 빨리 내렸으면(-1) 이어지는 곳이 다시 보일 때까지 기다림
            {
                if (lost == 7 && Environment.GetEnvironmentVariable("CHEOK_TEST_LONG") != null)
                    try { prev.Save(Path.Combine(Store.Dir, "long_prev.png")); cur.Save(Path.Combine(Store.Dir, "long_cur.png")); } catch { }
                cur.Dispose();
                if (dy < 0) lost++; else lost = 0;
                if (recovers < 3 && dy < 0 && lost >= 6 && autoRun && pending == 0 && dirSent > 0 && sentSinceMatch > 0 && sinceFeed >= 2 && (usePost || CursorIn))   // 너무 많이 내려가 이어지는 곳을 잃음 → 보낸 것의 절반만큼 되올리고 빠르기를 낮춤(11/30 '더 빨리' 뒤 생긴 일)
                {
                    int m = Math.Max(1, sentSinceMatch / 2);
                    try { if (usePost) SendBg(slow * m); else mouse_event(WHEEL, 0, 0, slow * m, (UIntPtr)0xC4EC); } catch { }
                    sentSinceMatch = Math.Max(0, sentSinceMatch - m); sinceFeed = 0; lost = 0; waitStable = 0;
                    speedFrac = Math.Max(0.1, speedFrac * 0.75);
                    recovers++; Store.Log("긴 화면: 이어지는 곳을 잃어 " + m + "칸 되올림 · 빠르기 " + speedFrac.ToString("0.00"));
                    if (sentSinceMatch == 0) { predict = -1; }
                }
                if (badgeText != null && lost == 8) badgeText.Text = "이어지는 곳을 잃었어요 · 휠을 조금 위로 · [끝내기]로 여기까지";
                if (dy == 0 && autoRun && pending == 0 && slow >= 120 && (!usePost || strips.Count > 0) && still >= (usePost ? 15 : 6)) { stopWhy = "끝까지 왔어요"; Finish(); return; }   // 자동 내리기가 더는 안 내려감
                if (dy == 0) Feed();   // 멈춰 있을 때만 다음 조금
                return;
            }
            lost = 0; still = 0; movedSinceFeed = true; recovers = 0;
            if (manual && sentSinceMatch > 0) { double v = dy / (double)sentSinceMatch; pxPerSlice = pxPerSlice <= 0 ? v : pxPerSlice * 0.7 + v * 0.3; }   // 멈춘 장끼리라 거의 일정
            if (manual) sentSinceMatch = 0;
            if (dy == 0) { cur.Dispose(); stopWhy = "끝까지 왔어요"; Finish(); return; }
            if (dy < 0 && retries < 2) { retries++; cur.Dispose(); return; }   // 아직 내려가는 중(부드러운 스크롤)일 수 있어 한 박자 쉬고 다시 찍기
            if (dy < 0 && wheel > 12 && backs < 4)   // 한 번에 너무 많이 내려감(엣지 등) → 올리고 1/3씩
            {
                cur.Dispose(); ScrollBack(); wheel = Math.Max(10, wheel / 3); backs++; backing = true; retries = 0; return;
            }
            if (dy < 0)
            {
                Store.Log("긴 화면 이어짐 못 찾음 · 점수 " + lastScore.ToString("0.00") + " dy " + lastBest + " 위 " + top + " 아래 " + bottom + " 높이 " + H + " 기대 " + expected + " 휠 " + wheel);
                if (Environment.GetEnvironmentVariable("CHEOK_TEST_LONG") != null)
                    try { prev.Save(Path.Combine(Store.Dir, "long_prev.png")); cur.Save(Path.Combine(Store.Dir, "long_cur.png")); } catch { }
                cur.Dispose(); stopWhy = "앞 장과 이어지는 곳을 못 찾아서 여기까지 붙였어요"; Finish(); return;
            }
            if (strips.Count == 0) AddStrip(prev, 0, H - bottom);              // 첫 장(아래 붙박이 줄은 마지막에 한 번)
            AddStrip(cur, H - bottom - dy, H - bottom);                         // 새로 보인 줄만
            // 직접 모드는 늘 40씩(엣지 한 칸의 1/3 · 메모장은 3번 모이면 한 칸) — 움직이는 도중 찍힌 장으로 크기를 바꾸면 너무 많이 내려가서 고정
            if (!manual && dy > M * 0.8) wheel = Math.Max(10, (int)((long)wheel * (M * 0.6) / dy));   // 겹침이 너무 좁으면 다음엔 덜 내림
            else if (!manual && dy < M * 0.45 && wheel < 120 * notches) wheel = Math.Min(120 * notches, (int)((long)wheel * (M * 0.55) / Math.Max(1, dy)));   // 너무 조금씩이면 더 내림
            backs = 0;
            prev.Dispose(); prev = cur; prevSig = cs; prevFlat = cf; prevLum = cl; frames++; retries = 0;
            UpdateBadge();
            if (total >= MaxHeight || (!manual && frames >= MaxFrames)) { stopWhy = "최대 길이까지 찍었어요"; Finish(); return; }
            if (!manual) Scroll(); else Feed();
        }

        // 겹침 찾기: 앞 장의 (dy만큼 아래) 줄 = 지금 장의 줄 · 한 가지 색 줄은 빼고 셈 · 0 = 안 움직임 · -1 = 못 찾음
        // 겹침 찾기 = 앞 장을 dy만큼 올렸을 때 지금 장과 줄마다 밝기 차이 평균이 가장 작은 dy
        // (메모장처럼 딱 맞으면 0 · 웹처럼 소수점만큼 내려가면 조금 남음 → 6 이하면 같은 곳으로 봄)
        static int FindShift(long[] cs, bool[] cf, byte[][] cl, int M) { return FindShift(cs, cf, cl, M, false, int.MaxValue); }
        static int FindShift(long[] cs, bool[] cf, byte[][] cl, int M, bool up, int limit)   // up = 화면이 위로 올라감(내용이 아래로 밀림)
        {
            bool moved = false;
            for (int i = 0; i < M; i++) if (cs[top + i] != prevSig[top + i]) { moved = true; break; }
            if (!moved) return 0;
            int best = -1; double bestAvg = double.MaxValue; int bestGap = int.MaxValue; double bestCost = double.MaxValue;
            bool usePred = !up && predict > 0;
            for (int dy = 1; dy <= Math.Min(M - 12, limit); dy++)
            {
                int n = M - dy, cnt = 0; long sum = 0;
                for (int i = 0; i < n; i += 2)
                {
                    int pi = up ? top + i : top + i + dy, ci = up ? top + i + dy : top + i;
                    if (cf[ci] && prevFlat[pi]) continue;     // 둘 다 한 가지 색 줄이면 아무 데나 맞아서 뺌
                    byte[] a = prevLum[pi], b = cl[ci];
                    int d = 0;
                    for (int k = 0; k < b.Length; k++) { int v = a[k] - b[k]; d += v < 0 ? -v : v; }
                    sum += d * 100 / Math.Max(1, b.Length); cnt++;
                    if (cnt > 60 && sum / cnt > bestAvg * 100 * 1.5 + 300) break;   // 빨리 포기하기(위쪽 몇 줄은 그림자 등으로 다를 수 있어 넉넉히 본 뒤)   // 이미 많이 다르면 그만
                }
                if (cnt < 6 || n < 24) continue;                             // 겹친 곳이 너무 좁으면 믿지 않음
                double avg = sum / 100.0 / cnt;
                if (usePred)   // 흰 여백처럼 여러 곳이 비슷하면 '보낸 만큼 내려갔을 곳'에 가까운 쪽
                {
                    double cost = avg + 4.0 * Math.Abs(dy - predict) / Math.Max(20.0, predict);
                    if (cost < bestCost) { bestCost = cost; bestAvg = avg; best = dy; }
                    continue;
                }
                int gap = Math.Abs(dy - expected);
                double tol = manual ? 0.02 : 0.3;   // 직접 모드 첫 장(얼마나 내려가는지 아직 모름): 되풀이 무늬에 속지 않게 가장 비슷한 곳 그대로
                if (avg < bestAvg - tol) { bestAvg = avg; best = dy; bestGap = gap; }
                else if (avg <= bestAvg + tol && gap < bestGap) { bestAvg = Math.Min(avg, bestAvg); best = dy; bestGap = gap; }   // 거의 같으면 예상 거리에 가까운 쪽
            }
            if (best < 0 && usePred && predict >= 1 && predict <= M - 12) { best = (int)Math.Round(predict); bestAvg = 0; }   // 거의 다 한 가지 색(빈 여백) → 보낸 만큼으로
            lastScore = bestAvg; lastBest = best;
            if (bestAvg > (limit < int.MaxValue ? 7.0 : 6.0)) return -1;   // 찾는 범위를 좁혔을 땐 조금 너그럽게
            // 마우스를 올려 색만 바뀐 경우 등: 안 움직였다고 봐도 그만큼 비슷하면 '안 움직임'
            long s0 = 0; int c0 = 0;
            for (int i = 0; i < M; i += 2)
            {
                byte[] a = prevLum[top + i], b = cl[top + i]; int d = 0;
                for (int k = 0; k < b.Length; k++) { int v = a[k] - b[k]; d += v < 0 ? -v : v; }
                s0 += d * 100 / Math.Max(1, b.Length); c0++;
            }
            if (c0 > 0 && s0 / 100.0 / c0 <= bestAvg + 0.5) return 0;
            return best;
        }
        static double lastScore, predict = -1; static int lastBest, retries, lastM, waitStable; static long[] lastSig;

        // ===== 부드럽게(11/30): 조금씩 계속 내리고, 장마다 앞 장과 위·아래 어느 쪽으로 얼마나 움직였는지 맞춰 '지금 위치(pos)'를 따라감 =====
        // 그림(canvas) 줄 c = 화면 줄 (c - pos). 아래쪽 1/3은 그림이 늦게 뜰 수 있어 위로 올라온 뒤에 붙임. 위로 올렸다 내려도 이미 붙인 곳은 다시 안 붙임.
        static bool smooth; static int pos, smLost, sentUnits, lastAbsShift, noMove, deadRun, lastUserWheel; static double pxPerUnit, smFrac;
        static bool UserWheeling { get { return Environment.TickCount - lastUserWheel < 1500; } }
        static int MatchSigned(long[] cs, bool[] cf, byte[][] cl, int M, int L)
        {
            predict = (!UserWheeling && pxPerUnit > 0 && sentUnits > 0) ? pxPerUnit * sentUnits : -1;
            int d = FindShift(cs, cf, cl, M, false, L); double sd = lastScore;
            if (d == 0) return 0;
            predict = -1;
            int u = FindShift(cs, cf, cl, M, true, L); double su = lastScore;
            if (u == 0) return 0;
            if (d > 0 && (u <= 0 || sd <= su)) return d;
            if (u > 0) return -u;
            return int.MinValue;
        }
        static void Commit(Bitmap frame, int H, int M)
        {
            int margin = M / 3;
            int end = pos + top + M - margin;            // 여기까지는 화면에 충분히 머문 줄
            if (end <= total) return;
            int from = total - pos;                      // 아직 안 붙인 첫 줄의 화면 위치
            if (from < 0) from = 0;
            AddStrip(frame, from, end - pos);
            frames++;
        }
        static void SmoothFeed()
        {
            if (!autoRun || smLost > 0 || UserWheeling) return;
            if (!usePost && !CursorIn) { if (badgeText != null) badgeText.Text = "이 프로그램은 마우스로만 내려가요 → 마우스를 빨간 칸 안에 올려 두세요 · [끝내기]"; return; }
            int M = lastM > 0 ? lastM : area.Height;
            int units = pxPerUnit > 0 ? (int)Math.Round(M * smFrac / pxPerUnit) : 40;
            units = Math.Max(10, Math.Min(240, units));
            try { if (usePost) SendBg(-units); else mouse_event(WHEEL, 0, 0, -units, (UIntPtr)0xC4EC); } catch { }
            sentUnits += units;
        }
        static void SmoothTick()
        {
            if (CursorIn && (Native.Down(0x1B) || Native.Down(0x02))) { stopWhy = "멈췄어요"; Finish(); return; }
            if (reqStop != null) { stopWhy = reqStop; Finish(); return; }
            if (badgeDirty) { badgeDirty = false; UpdateBadge(); }
            Bitmap cur = Grab(); long[] cs; bool[] cf; byte[][] cl; Sig(cur, out cs, out cf, out cl);
            int H = cs.Length;
            int eq = 0; if (lastSig != null && lastSig.Length == H) for (int i = 0; i < H; i++) if (cs[i] == lastSig[i]) eq++;
            bool stableNow = lastSig != null && eq >= H * 97 / 100; lastSig = cs;
            bool dbg = Environment.GetEnvironmentVariable("CHEOK_TEST_LONG") != null;
            if (top < 0)   // 처음 움직일 때 위·아래 붙박이 줄(메뉴 등)을 찾음
            {
                int t = 0; while (t < H && cs[t] == prevSig[t]) t++;
                if (t >= H)
                {
                    cur.Dispose();
                    if (++noMove % 10 == 0 && usePost && way < 4 && !UserWheeling) { NextWay(); badgeDirty = true; }   // 1초 넘게 안 움직이면 다른 내리는 방법
                    SmoothFeed(); return;
                }
                int b = 0; while (b < H - t && cs[H - 1 - b] == prevSig[H - 1 - b]) b++;
                top = Math.Min(t, H / 3); bottom = Math.Min(b, H / 3);
                pos = 0; Commit(prev, H, H - top - bottom);
            }
            int M = H - top - bottom; lastM = M;
            int L = Math.Min(M - 12, Math.Max(120, lastAbsShift * 3 + 60));
            int sh = MatchSigned(cs, cf, cl, M, L);
            if (sh == int.MinValue && L < M - 12) sh = MatchSigned(cs, cf, cl, M, M - 12);   // 크게 움직였으면(사용자 휠) 끝까지 찾아봄
            if (sh == int.MinValue)
            {
                // 둘 다 거의 한 가지 색(긴 흰 여백): 보낸 만큼 내려갔다고 봄(최대 4000px까지만 · 그 넘게 흰 화면이면 끝으로 봄)
                bool allFlat = true; for (int i = 0; i < M && allFlat; i++) if (!cf[top + i] || !prevFlat[top + i]) allFlat = false;
                if (allFlat && pxPerUnit > 0 && sentUnits > 0 && !UserWheeling && deadRun < 4000) sh = (int)Math.Round(pxPerUnit * sentUnits);
            }
            if (dbg) Store.Log("부드럽게 sh " + (sh == int.MinValue ? "잃음" : sh.ToString()) + " 점수 " + lastScore.ToString("0.00") + " pos " + pos + " 합 " + total + " 보냄 " + sentUnits + " ppu " + pxPerUnit.ToString("0.00") + " 멈춘장 " + stableNow);
            if (sh == int.MinValue)
            {
                smLost++; cur.Dispose();
                if (smLost == 8 && badgeText != null) badgeText.Text = "이어지는 곳을 잃었어요 · 휠로 조금 위로 올려 주세요 · [끝내기]";
                if (smLost == 8) Store.Log("긴 화면(부드럽게): 이어지는 곳을 잃음 · " + total + "px");
                return;   // 잃은 동안엔 더 안 내림(앞 장과 다시 겹치길 기다림)
            }
            if (smLost >= 8) badgeDirty = true;
            smLost = 0;
            if (sh != 0)
            {
                if (sh > 0 && sentUnits > 0 && !UserWheeling) { double v = sh / (double)sentUnits; if (v > 0.05 && v < 30) pxPerUnit = pxPerUnit <= 0 ? v : pxPerUnit * 0.8 + v * 0.2; }
                bool flatNow = true; for (int i = 0; i < M && flatNow; i++) if (!cf[top + i]) flatNow = false;
                deadRun = flatNow ? deadRun + Math.Abs(sh) : 0;
                pos += sh; sentUnits = 0; still = 0; lastAbsShift = Math.Abs(sh);
            }
            else if (stableNow && sentUnits > 0) still++;
            prev.Dispose(); prev = cur; prevSig = cs; prevFlat = cf; prevLum = cl;
            Commit(cur, H, M);
            if (total >= MaxHeight) { stopWhy = "최대 길이까지 찍었어요"; Finish(); return; }
            UpdateBadge();
            if (autoRun && !UserWheeling && (still >= 30 || deadRun >= 4000)) { stopWhy = "끝까지 왔어요"; Finish(); return; }   // 3초 넘게 보내도 안 움직임 = 끝
            SmoothFeed();
        }

        static void AddStrip(Bitmap src, int y0, int y1)
        {
            y0 = Math.Max(0, y0); y1 = Math.Min(src.Height, y1);
            if (y1 <= y0) return;
            Bitmap s = new Bitmap(src.Width, y1 - y0, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(s)) g.DrawImage(src, new Rectangle(0, 0, s.Width, s.Height), new Rectangle(0, y0, src.Width, y1 - y0), GraphicsUnit.Pixel);
            strips.Add(s); total += s.Height;
        }

        static void Finish()
        {
            if (timer != null) { timer.Stop(); timer.Dispose(); timer = null; }
            if (!manual) try { Cursor.Position = oldCursor; } catch { }
            HideFrame();
            StopHooks();
            BotBannerKit.BotControl.End();   // 🤖 표시 끔
            if (manual && pending > 0) pending = 0;
            if (badge != null) { try { badge.Close(); badge.Dispose(); } catch { } badge = null; badgeText = null; }
            try
            {
                if (smooth && top >= 0) AddStrip(prev, Math.Max(0, total - pos), prev.Height);   // 부드럽게: 마지막 장에서 아직 안 붙인 아래쪽(+붙박이 줄)
                else if (strips.Count == 0) AddStrip(prev, 0, prev.Height);           // 한 장뿐이면 그대로
                else if (bottom > 0) AddStrip(prev, prev.Height - bottom, prev.Height);
                // 그림 한 장은 65535px까지만 만들어져서(GDI+) 6만 px마다 나눠 _1·_2… 파일로 저장 · 복사·미리보기는 첫 장
                const int PartMax = 60000;
                int parts = Math.Max(1, (total + PartMax - 1) / PartMax);
                bool saveOn = parts > 1 || Store.GetBool("캡처파일저장", true);
                Bitmap all = null; string saved = null; int si = 0, sy = 0;
                for (int p = 0; p < parts; p++)
                {
                    int h = Math.Max(1, Math.Min(PartMax, total - p * PartMax));
                    Bitmap part = new Bitmap(area.Width, h, PixelFormat.Format32bppArgb);
                    using (Graphics g = Graphics.FromImage(part))
                    {
                        int y = 0;
                        while (y < h && si < strips.Count)
                        {
                            Bitmap s = strips[si]; int take = Math.Min(s.Height - sy, h - y);
                            g.DrawImage(s, new Rectangle(0, y, s.Width, take), new Rectangle(0, sy, s.Width, take), GraphicsUnit.Pixel);
                            y += take; sy += take; if (sy >= s.Height) { si++; sy = 0; }
                        }
                    }
                    string f = saveOn ? CaptureForm.SaveFile(part, parts > 1 ? "_" + (p + 1) : "") : null;
                    if (p == 0) { all = part; saved = f; } else part.Dispose();
                }
                bool copied = CaptureForm.Copy(all);
                // 9차 · 이어붙인 자리(장과 장 사이)의 세로 위치를 알림 미리보기에 알려 줘요
                var seamAt = new List<int>(); int acc = 0;
                for (int i = 0; i < strips.Count - 1; i++) { acc += strips[i].Height; if (acc < all.Height) seamAt.Add(acc); }
                string msg = "긴 화면 " + frames + "장 → " + total + "px" + (parts > 1 ? " (" + parts + "개 파일로 나눔)" : "") + " · " + (stopWhy ?? "끝") + "\n" +
                    (saved != null ? (parts > 1 ? "첫 장을 복사하고 모두 파일로 저장했어요 (아래 [폴더 열기])" : "복사하고 파일로도 저장했어요 (아래 [폴더 열기])") : "복사했어요. 붙일 곳에서 Ctrl+V 하세요.");
                Action open = null;
                if (VisualFx.CaptureCardOn)
                {
                    CaptureCardFx.Show(all, msg, saved, copied);
                }
                else if (Store.GetBool("캡처미리보기", true))
                {
                    SeamGlow.PendingSeams = seamAt.Count > 0 ? seamAt.ToArray() : null; SeamGlow.PendingHeight = all.Height;
                    Toast.ShowImage(msg, all, open, copied || saved != null, saved);
                    SeamGlow.PendingSeams = null;
                }
                else { if (saved != null) Toast.Saved(msg, saved, null, open); else if (copied) Toast.Done(msg, open); else Toast.Show(msg, open); all.Dispose(); }
                Store.Log("긴 화면 캡처 " + frames + "장 " + total + "px " + (stopWhy ?? ""));
            }
            catch (Exception ex) { Store.Log("긴 화면 캡처 " + ex.Message); Toast.Show("긴 화면을 붙이다가 문제가 생겼어요."); }
            finally
            {
                foreach (Bitmap s in strips) s.Dispose();
                strips.Clear(); if (prev != null) { prev.Dispose(); prev = null; }
                Sounds.Play("소리.캡처", "끄기");
                GC.Collect();
            }
        }

        // 안내판 자리가 없을 때 알림: 마무리 키가 방식마다 달라요([끝내기] 단추는 없음)
        internal static string NoBadgeText(bool byHand)
        {
            return byHand ? "긴 화면 찍는 중 · 마우스를 고른 칸 안에 두고 Enter(또는 Esc)를 누르면 마무리 · Space 멈춤/다시"
                          : "긴 화면 자동으로 찍는 중 · Esc나 마우스 오른쪽 클릭을 누르면 마무리해요";
        }

        // 찍는 곳 바깥(아래 → 위)에 작은 안내판 · 찍는 곳을 가리면 안 보여 줌(안내판이 같이 찍히지 않게)
        static void ShowBadge()
        {
            Rectangle scr = Screen.FromPoint(new Point(area.X + area.Width / 2, area.Y + area.Height / 2)).WorkingArea;
            int w = manual ? 760 : 440, h = 30;
            Point at = new Point(area.X + (area.Width - w) / 2, area.Bottom + 6);
            if (at.Y + h > scr.Bottom) at = new Point(at.X, area.Y - h - 6);
            if (at.Y < scr.Top) { Toast.Show(NoBadgeText(manual)); return; }
            at.X = Math.Max(scr.Left, Math.Min(scr.Right - w, at.X));
            badge = new Form { FormBorderStyle = FormBorderStyle.None, ShowInTaskbar = false, TopMost = true, StartPosition = FormStartPosition.Manual,
                               Bounds = new Rectangle(at, new Size(w, h)), BackColor = Theme.Header };
            badgeText = new Label { Dock = DockStyle.Fill, ForeColor = Color.White, Font = Theme.Bold(10f), TextAlign = ContentAlignment.MiddleCenter,
                                    Text = "" };
            var endBtn = new Button { Text = "끝내기", Dock = DockStyle.Right, Width = 70, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(200, 60, 60), Font = Theme.Bold(10f), TabStop = false };
            endBtn.FlatAppearance.BorderSize = 0; Theme.FlatStates(endBtn); endBtn.Click += delegate { reqStop = "끝"; };
            var runBtn = new Button { Text = "멈춤/다시", Dock = DockStyle.Right, Width = 80, FlatStyle = FlatStyle.Flat, ForeColor = Color.White, BackColor = Color.FromArgb(70, 90, 120), Font = Theme.Bold(9f), TabStop = false };
            runBtn.FlatAppearance.BorderSize = 0; Theme.FlatStates(runBtn); runBtn.Click += delegate { autoRun = !autoRun; badgeDirty = true; };
            UpdateBadge();
            badge.Controls.Add(badgeText);
            if (manual) { badge.Controls.Add(runBtn); badge.Controls.Add(endBtn); badge.Width += 150; badge.Left = Math.Max(scr.Left, badge.Left - 75); }
            badge.Show();
        }

        // 찍는 곳 바로 바깥에 얇은 테두리(안쪽은 안 가려서 같이 찍히지 않음) · 12/3: 움직임 녹화와 같은 2px 테두리(좁게 골라도 안 굵어짐)
        static void ShowFrame()
        {
            frame = new Form[] { new RecordingFrame(area) };
            frame[0].Show();
        }
        static void HideFrame()
        {
            if (frame == null) return;
            foreach (Form x in frame) try { x.Close(); x.Dispose(); } catch { }
            frame = null;
        }
    }


    // 12/3: Windows 기본 알림창 대신 척척 스킨 알림창(쓰는 법은 MessageBox.Show 와 같음)
    internal static class SkinBox
    {
        internal static DialogResult Show(string text, string caption) { return Show(null, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1); }
        internal static DialogResult Show(IWin32Window owner, string text, string caption) { return Show(owner, text, caption, MessageBoxButtons.OK, MessageBoxIcon.None, MessageBoxDefaultButton.Button1); }
        internal static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons) { return Show(owner, text, caption, buttons, MessageBoxIcon.None, MessageBoxDefaultButton.Button1); }
        internal static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon) { return Show(owner, text, caption, buttons, icon, MessageBoxDefaultButton.Button1); }
        internal static DialogResult Show(IWin32Window owner, string text, string caption, MessageBoxButtons buttons, MessageBoxIcon icon, MessageBoxDefaultButton def)
        {
            using (Form f = Build(text, caption, buttons, def))
            {
                var over = owner as Control;
                bool has = over != null && !over.IsDisposed && over.Visible;
                f.StartPosition = has ? FormStartPosition.CenterParent : FormStartPosition.CenterScreen;
                f.ShowInTaskbar = !has; f.TopMost = !has;
                return has ? f.ShowDialog(owner) : f.ShowDialog();
            }
        }

        internal static Form Build(string text, string caption, MessageBoxButtons buttons, MessageBoxDefaultButton def)
        {
            float z = Theme.Zoom;
            var f = new Form { Text = caption, Font = Theme.Font(10f * z), BackColor = Theme.Back, ForeColor = Theme.Ink,
                FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false, KeyPreview = true };
            var set = buttons == MessageBoxButtons.YesNo ? new[] { DialogResult.Yes, DialogResult.No }
                : buttons == MessageBoxButtons.YesNoCancel ? new[] { DialogResult.Yes, DialogResult.No, DialogResult.Cancel }
                : buttons == MessageBoxButtons.OKCancel ? new[] { DialogResult.OK, DialogResult.Cancel }
                : new[] { DialogResult.OK };
            int bw = (int)(96 * z), bh = (int)(36 * z), pad = (int)(16 * z);
            Size want = TextRenderer.MeasureText(text, f.Font, new Size((int)(430 * z), 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix);
            int w = Math.Max(want.Width + pad * 2 + 8, set.Length * (bw + 8) + pad * 2);
            var body = new Label { Text = text, UseMnemonic = false, ForeColor = Theme.Ink, BackColor = Theme.Back, Bounds = new Rectangle(pad, pad, w - pad * 2, want.Height + 6) };
            f.Controls.Add(body);
            int y = body.Bottom + pad;
            int chosen = Math.Min(set.Length - 1, def == MessageBoxDefaultButton.Button1 ? 0 : def == MessageBoxDefaultButton.Button2 ? 1 : 2);
            // C안: 아래 버튼이 가로를 꽉 채움. 왼쪽 = 그만두는 쪽, 오른쪽 = 하는 쪽, Enter·처음 초점인 쪽이 2배 폭
            // 지우기·덮어쓰기를 묻는 글이면 부르는 곳이 '예'를 기본으로 줘도 안전한 쪽(아니요·취소)이 Enter
            bool risky = set.Length > 1 && (text.Contains("지울까") || text.Contains("비울까") || text.Contains("버릴까")
                || text.Contains("덮어쓸까") || text.Contains("바꿀까") || text.Contains("휴지통으로 갑니다"));
            if (risky) chosen = set.Length - 1;
            int gap = (int)(8 * z), unit = (w - pad * 2 - gap * (set.Length - 1)) / (set.Length == 1 ? 1 : set.Length + 1), x = pad;
            for (int i = set.Length - 1; i >= 0; i--)
            {
                DialogResult r = set[i];
                string name = r == DialogResult.Yes ? "예" : r == DialogResult.No ? "아니요" : r == DialogResult.OK ? "확인" : "취소";
                int width = set.Length == 1 ? unit : i == chosen ? unit * 2 : unit;
                if (i == 0) width = w - pad - x;
                var rect = new Rectangle(x, y, width, bh);
                x += width + gap;
                Button b = i == chosen ? Ui.MainButton(name, rect) : Ui.SubButton(name, rect);
                Soft.Set(b, risky && r == DialogResult.Yes || risky && r == DialogResult.OK ? PhoneUi.Kind.Danger : !risky && i == chosen ? PhoneUi.Kind.Primary : PhoneUi.Kind.Normal, "");
                b.DialogResult = r; b.TabIndex = i;
                f.Controls.Add(b);
                if (i == chosen) { f.AcceptButton = b; f.ActiveControl = b; }
                if (r == DialogResult.Cancel || r == DialogResult.No || set.Length == 1) { if (f.CancelButton == null || r == DialogResult.Cancel) f.CancelButton = b; }
            }
            f.ClientSize = new Size(w, y + bh + pad);
            // Windows 알림창처럼 Y·N 키로도 고름
            f.KeyDown += delegate(object s, KeyEventArgs e)
            {
                DialogResult r = e.KeyCode == Keys.Y ? DialogResult.Yes : e.KeyCode == Keys.N ? DialogResult.No : DialogResult.None;
                if (r != DialogResult.None && Array.IndexOf(set, r) >= 0) { e.SuppressKeyPress = true; f.DialogResult = r; if (!f.Modal) f.Close(); }
            };
            return f;
        }
    }

    internal static class Sounds
    {
        internal static readonly string[] Names = { "끄기", "별표", "느낌표", "경고", "물음", "삑" };
        internal static void Play(string key, string fallback)
        {
            try
            {
                switch (Store.Get(key, fallback))
                {
                    case "별표": System.Media.SystemSounds.Asterisk.Play(); break;
                    case "느낌표": System.Media.SystemSounds.Exclamation.Play(); break;
                    case "경고": System.Media.SystemSounds.Hand.Play(); break;
                    case "물음": System.Media.SystemSounds.Question.Play(); break;
                    case "삑": System.Media.SystemSounds.Beep.Play(); break;
                }
            }
            catch { }
        }
    }

    // ───────────────────────── 캡처 글자 뽑기 (Windows 내장 OCR · 인터넷 X) ─────────────────────────
    // Windows.Media.Ocr 를 C#에서 바로 불러요 (PowerShell·임시 파일 없음 · 그림은 메모리에서만 읽음)
    internal static class OcrTools
    {
        static bool busy;
        internal const string LangHelp = "Windows 설정 > 시간 및 언어 > 언어 및 지역 > 한국어 > 언어 옵션에서 '광학 문자 인식'(또는 기본 입력 언어 팩)을 받아 주세요.";

        // 끝났다는 신호를 기다려요 (5ms마다 확인하던 것보다 바로 깨어나요)
        static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op)
        {
            using (var done = new ManualResetEventSlim(false))
            {
                op.Completed = delegate { try { done.Set(); } catch { } };
                if (!done.Wait(20000)) { try { op.Cancel(); } catch { } throw new TimeoutException("시간이 너무 오래 걸렸어요"); }
            }
            if (op.Status != Windows.Foundation.AsyncStatus.Completed) throw op.ErrorCode ?? new Exception(op.Status.ToString());
            return op.GetResults();
        }

        // 글자 읽기 엔진은 한 번 만든 걸 계속 써요 (매번 언어 찾고 만들던 시간 절약)
        static readonly object engLock = new object();
        static Windows.Media.Ocr.OcrEngine cachedEng;
        static bool cachedKorean;
        static Windows.Media.Ocr.OcrEngine GetEngine(out bool korean)
        {
            lock (engLock)
            {
                if (cachedEng == null)
                {
                    Windows.Media.Ocr.OcrEngine eng = null; bool ko = false;
                    foreach (var l in Windows.Media.Ocr.OcrEngine.AvailableRecognizerLanguages)
                        if (l.LanguageTag.StartsWith("ko", StringComparison.OrdinalIgnoreCase)) { eng = Windows.Media.Ocr.OcrEngine.TryCreateFromLanguage(l); ko = eng != null; break; }
                    if (eng == null) eng = Windows.Media.Ocr.OcrEngine.TryCreateFromUserProfileLanguages();
                    cachedEng = eng; cachedKorean = ko;
                }
                korean = cachedKorean;
                return cachedEng;
            }
        }

        // 준비한 그림 (PNG로 압축했다 풀지 않고 점 값 그대로 넘겨요)
        internal sealed class Pixels { internal byte[] Data; internal int W, H, SrcW, SrcH, Scale; }

        // 결과: 읽은 글 (언어가 없으면 null)
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static string RecognizePixels(Pixels px, out bool korean)
        {
            var eng = GetEngine(out korean);
            if (eng == null) { korean = false; return null; }
            using (var w = new Windows.Storage.Streams.DataWriter())
            {
                w.WriteBytes(px.Data);
                var buf = w.DetachBuffer();
                using (var bmp = Windows.Graphics.Imaging.SoftwareBitmap.CreateCopyFromBuffer(buf, Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, px.W, px.H, Windows.Graphics.Imaging.BitmapAlphaMode.Premultiplied))
                {
                    var r = Wait(eng.RecognizeAsync(bmp));
                    var lines = new List<string>();
                    foreach (var ln in r.Lines) lines.Add(ln.Text);
                    return string.Join("\r\n", lines.ToArray()).Trim();
                }
            }
        }

        // 호환용: PNG 바이트 배열로 직접 시험할 때 (단일 Recognize 이름 유지)
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        internal static string Recognize(byte[] png, out bool korean)
        {
            using (var ms = new MemoryStream(png))
            using (var bmp = new Bitmap(ms))
                return OcrEnsemble.RecognizeBest(bmp, out korean);
        }

        // 글자 크기·영역 크기에 맞춰 자동 확대 배율을 정해요 (여러 줄 문단도 3배까지 키워 ㅊ·ㅍ·ㅋ·ㅌ 획이 뭉개지지 않게)
        internal static int ScaleFor(int width, int height)
        {
            if (width <= 0 || height <= 0) return 1;
            long area = (long)width * height;
            int s = 3;
            if (area > 3500000) s = 1;
            else if (area > 1200000) s = 2;
            while (s > 1 && (width * s > 3600 || height * s > 3600)) s--;
            return s;
        }

        // 어떻게 뽑는지 알려 주는 짧은 글 (보여 주기만 해요 · 읽는 결과와 설정은 바꾸지 않아요)
        internal static string AreaText(int w, int h) { return "영역 " + w + "×" + h + "칸"; }
        internal static string PreviewLine(int w, int h)
        {
            int sc = ScaleFor(w, h);
            return "방식: Windows 내장 글자 읽기(인터넷 안 써요) · " + AreaText(w, h) + (sc > 1 ? " · " + sc + "배로 키워 읽어요" : "");
        }
        internal static string ResultLine(int w, int h, bool korean)
        {
            int sc = ScaleFor(w, h);
            return "뽑은 방식: Windows 내장 · " + (korean ? "한국어" : "다른 언어") + " · " + AreaText(w, h) + (sc > 1 ? " · " + sc + "배 확대" : "");
        }
        internal static string ResultLineUia(int w, int h)
        {
            return "뽑은 방식: 화면 원본 글자 바로 추출(100%) · " + AreaText(w, h);
        }

        static byte[] CopyBgra(Bitmap bmp)
        {
            int w = bmp.Width, h = bmp.Height;
            var bd = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
            try
            {
                byte[] data = new byte[w * 4 * h];
                if (bd.Stride == w * 4) System.Runtime.InteropServices.Marshal.Copy(bd.Scan0, data, 0, data.Length);
                else for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), data, y * w * 4, w * 4);
                return data;
            }
            finally { bmp.UnlockBits(bd); }
        }

        static int OtsuThreshold(byte[] lum, out int minV, out int maxV)
        {
            int n = lum.Length;
            int[] hist = new int[256];
            minV = 255; maxV = 0;
            for (int i = 0; i < n; i++) { byte v = lum[i]; hist[v]++; if (v < minV) minV = v; if (v > maxV) maxV = v; }
            double sumAll = 0; for (int i = 0; i < 256; i++) sumAll += (double)i * hist[i];
            double sumB = 0; int wB = 0; double maxVar = -1; int thresh = 128;
            for (int t = 0; t < 256; t++)
            {
                wB += hist[t]; if (wB == 0) continue;
                int wF = n - wB; if (wF == 0) break;
                sumB += (double)t * hist[t];
                double mB = sumB / wB, mF = (sumAll - sumB) / wF;
                double var = (double)wB * wF * (mB - mF) * (mB - mF);
                if (var > maxVar) { maxVar = var; thresh = t; }
            }
            return thresh;
        }

        // 확대 전에 흑백 변환 + 어두운 배경 자동 반전(중앙값 밝기 < 128) → ClearType 색 번짐과 다크 테마 획 손실을 줄여요
        static Bitmap PrepareGraySource(Bitmap src, out bool lowContrast)
        {
            int w = src.Width, h = src.Height;
            byte[] raw = CopyBgra(src);
            int n = w * h;
            byte[] lum = new byte[n];
            int[] hist = new int[256];
            int minV = 255, maxV = 0;
            for (int i = 0, o = 0; i < n; i++, o += 4)
            {
                int v = (raw[o + 2] * 77 + raw[o + 1] * 150 + raw[o] * 29) >> 8;
                lum[i] = (byte)v;
                hist[v]++;
                if (v < minV) minV = v;
                if (v > maxV) maxV = v;
            }
            lowContrast = (maxV - minV) < 25;
            int half = n / 2, acc = 0, median = 255;
            for (int i = 0; i < 256; i++) { acc += hist[i]; if (acc >= half) { median = i; break; } }
            if (!lowContrast && median < 128)
                for (int i = 0; i < n; i++) lum[i] = (byte)(255 - lum[i]);
            for (int i = 0, o = 0; i < n; i++, o += 4)
            {
                byte v = lum[i];
                raw[o] = v; raw[o + 1] = v; raw[o + 2] = v; raw[o + 3] = 255;
            }
            Bitmap dst = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var bd = dst.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            try
            {
                if (bd.Stride == w * 4) System.Runtime.InteropServices.Marshal.Copy(raw, 0, bd.Scan0, raw.Length);
                else for (int y = 0; y < h; y++) System.Runtime.InteropServices.Marshal.Copy(raw, y * w * 4, new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), w * 4);
            }
            finally { dst.UnlockBits(bd); }
            return dst;
        }

        internal static Pixels Prepare(Bitmap part)
        {
            int scale = ScaleFor(part.Width, part.Height);
            int pad = scale > 1 ? 16 : 8;
            bool lowContrast;
            byte[] data;
            int w, h;
            using (Bitmap gray = PrepareGraySource(part, out lowContrast))
            {
                int sw = Math.Min(gray.Width * scale, 9000);
                int sh = Math.Min(gray.Height * scale, 9000);
                w = Math.Min(sw + pad * 2, 9000);
                h = Math.Min(sh + pad * 2, 9000);
                int drawW = Math.Max(1, Math.Min(sw, w - pad));
                int drawH = Math.Max(1, Math.Min(sh, h - pad));
                using (Bitmap big = new Bitmap(w, h, PixelFormat.Format32bppPArgb))
                {
                    using (Graphics g = Graphics.FromImage(big))
                    {
                        g.Clear(Color.White);
                        g.InterpolationMode = scale > 1 ? InterpolationMode.HighQualityBicubic : InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.DrawImage(gray, new Rectangle(pad, pad, drawW, drawH));
                    }
                    data = CopyBgra(big);
                }
            }
            // 부드러운 Otsu 대비 보정(Δ+10, ±20): 한글 ㅊ·ㅍ·ㅋ·ㅌ의 얇은 획을 또렷하게 살리면서 바탕 잡음은 하얗게 정리해요
            if (!lowContrast)
            {
                int n = w * h;
                byte[] lum = new byte[n];
                for (int i = 0, o = 0; i < n; i++, o += 4) lum[i] = data[o];
                int minV, maxV;
                int t = OtsuThreshold(lum, out minV, out maxV);
                if (maxV - minV >= 25)
                {
                    int center = Math.Max(16, Math.Min(245, t + 10));
                    int lo = Math.Max(0, center - 20), hi = Math.Min(255, center + 20);
                    int span = Math.Max(1, hi - lo);
                    byte[] map = new byte[256];
                    for (int i = 0; i < 256; i++)
                        map[i] = i <= lo ? (byte)0 : i >= hi ? (byte)255 : (byte)((i - lo) * 255 / span);
                    for (int i = 0, o = 0; i < n; i++, o += 4)
                    {
                        byte v = map[lum[i]];
                        data[o] = v; data[o + 1] = v; data[o + 2] = v; data[o + 3] = 255;
                    }
                }
            }
            return new Pixels { Data = data, W = w, H = h, SrcW = part.Width, SrcH = part.Height, Scale = scale };
        }

        // 시험용: 그림 한 장 → 글 (실제 흐름과 같은 길)
        internal static string Run(Bitmap part, out bool korean) { return OcrEnsemble.RecognizeBest(part, out korean); }

        internal static void ReadToClipboard(Bitmap part) { Read(part, Rectangle.Empty, false, false); }

        internal static void ReadToClipboard(Bitmap part, object areaOrNote)
        {
            if (areaOrNote is bool) Read(part, Rectangle.Empty, false, (bool)areaOrNote);
            else if (areaOrNote is Rectangle) Read(part, (Rectangle)areaOrNote, false, false);
            else Read(part, Rectangle.Empty, false, false);
        }

        internal static void ReadToClipboard(Bitmap part, Rectangle area, bool note) { Read(part, area, false, note); }

        internal static void ReadDocument(Bitmap part, Rectangle area) { Read(part, area, true, false); }

        static void Read(Bitmap part, Rectangle area, bool document, bool note)
        {
            if (busy) { part.Dispose(); Toast.Show("앞의 글자 뽑기가 아직 끝나지 않았어요."); return; }
            int srcW = part.Width, srcH = part.Height;
            string[] fields = document ? DocumentCards.ConfiguredFields() : null;
            string how = !document && note ? ResultLine(srcW, srcH, true) : null;
            string howOther = !document && note ? ResultLine(srcW, srcH, false) : null;
            busy = true;
            if (!document && note) Toast.Show("글자 뽑는 중…\n" + PreviewLine(srcW, srcH));
            OcrLaserFx.Start(area);
            SynchronizationContext ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            Thread th = new Thread(delegate()
            {
                string text = null, error = null; bool korean = false; bool usedUia = false;
                int count = 0;
                string saveError = null;
                try
                {
                    using (part)
                    {
                        string uiaText; int uiaMs;
                        if (!area.IsEmpty && OcrHybridUia.TryExtract(area, out uiaText, out uiaMs))
                        {
                            text = uiaText; korean = true; usedUia = true;
                        }
                        else
                        {
                            text = OcrEnsemble.RecognizeBest(part, out korean);
                        }
                    }
                    if (document && !string.IsNullOrEmpty(text))
                    {
                        var values = DocumentCards.Extract(text, fields);
                        count = values.Count;
                        if (count > 0)
                        {
                            try { DocumentCards.Save(values); }
                            catch (IOException) { saveError = "명함함에 저장하지 못했어요. 다시 시도해 주세요."; }
                            catch (UnauthorizedAccessException) { saveError = "명함함에 저장할 권한이 없어요."; }
                        }
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                ui.Post(delegate
                {
                    busy = false;
                    OcrLaserFx.Finish();
                    string finalHow = usedUia ? (!document && note ? ResultLineUia(srcW, srcH) : null) : (korean ? how : howOther);
                    if (!document || error != null || string.IsNullOrEmpty(text)) Deliver(text, korean, error, finalHow);
                    else if (saveError != null) Toast.Show(saveError);
                    else if (count == 0) Toast.Show("정한 항목을 찾지 못했어요. 항목 이름과 값이 함께 나오도록 찍어 보세요.");
                    else Toast.Done("항목 " + count + "개를 명함함에 저장했어요.");
                }, null);
            });
            th.IsBackground = true;
            th.SetApartmentState(ApartmentState.MTA);
            th.Start();
        }

        internal static void Deliver(string text, bool korean, string error, string howLine = null)
        {
            if (error != null) { Store.Log("OCR " + error); Toast.Show("글자를 읽지 못했어요: " + error); return; }
            if (text == null) { Toast.Show("이 PC에 글자 읽기 언어가 없어요.\n" + LangHelp); return; }
            if (text.Length == 0) { Toast.Show("고른 곳에서 글자를 찾지 못했어요. 조금 더 넓게 골라 보세요." + (howLine != null ? "\n" + howLine : "")); return; }
            for (int i = 0; i < 5; i++)
            {
                try { Clipboard.SetText(text); break; }
                catch (Exception ex) { if (i == 4) { Store.Log("OCR 복사 " + ex.Message); Toast.Show("복사하지 못했어요."); return; } Thread.Sleep(60); }
            }
            string preview = text.Length > 60 ? text.Substring(0, 60) + "…" : text;
            Toast.Done("글자 " + text.Length + "자를 복사했어요. Ctrl+V 로 붙이세요.\n" + preview +
                (howLine != null ? "\n" + howLine : "") +
                (korean ? "" : "\n(한국어 글자 읽기가 없어 다른 언어로 읽었어요. " + LangHelp + ")"));
        }
    }

    // ───────────────────────── 창 배치 저장·되돌리기 ─────────────────────────
    internal static class WindowLayouts
    {
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref Placement p);
        [DllImport("user32.dll")] static extern bool SetWindowPlacement(IntPtr h, ref Placement p);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [StructLayout(LayoutKind.Sequential)] struct Rect { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct Placement { public int Length, Flags, ShowCmd; public Point Min, Max; public Rect Normal; }

        internal sealed class Entry { internal string Process = "", Title = ""; internal int Show = 1; internal Rectangle Bounds; internal IntPtr Handle; }
        internal sealed class Layout { internal string Name = ""; internal List<Entry> Windows = new List<Entry>(); }
        const string FileName = "창배치.txt";

        internal static List<Layout> Load()
        {
            var list = new List<Layout>();
            Layout cur = null;
            foreach (string line in Store.ReadLines(FileName))
            {
                if (line.StartsWith("[") && line.EndsWith("]")) { cur = new Layout { Name = line.Substring(1, line.Length - 2) }; list.Add(cur); continue; }
                string[] p = line.Split('\t');
                if (cur == null || p.Length < 4) continue;
                string[] b = p[2].Split(',');
                int show, x, y, w, h;
                if (b.Length != 4 || !int.TryParse(p[1], out show) || !int.TryParse(b[0], out x) || !int.TryParse(b[1], out y)
                    || !int.TryParse(b[2], out w) || !int.TryParse(b[3], out h)) continue;
                cur.Windows.Add(new Entry { Process = p[0], Show = show, Bounds = new Rectangle(x, y, w, h), Title = p[3] });
            }
            return list;
        }

        internal static void Save(List<Layout> list)
        {
            var lines = new List<string>();
            foreach (Layout l in list)
            {
                lines.Add("[" + l.Name + "]");
                foreach (Entry e in l.Windows)
                    lines.Add(e.Process + "\t" + e.Show + "\t" + e.Bounds.X + "," + e.Bounds.Y + "," + e.Bounds.Width + "," + e.Bounds.Height + "\t" + e.Title);
            }
            Store.WriteLines(FileName, lines);
        }

        // 지금 화면에 보이는 보통 창들 (작업 표시줄에 뜨는 창)
        internal static List<Entry> Current()
        {
            var found = new List<Entry>();
            uint self = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            var names = new Dictionary<uint, string>();
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                try
                {
                    if (!IsWindowVisible(h) || GetWindow(h, 4) != IntPtr.Zero) return true;
                    if ((Native.GetWindowLong(h, Native.GWL_EXSTYLE) & 0x80) != 0) return true;   // 도구 창
                    int cloaked;
                    if (DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return true;   // 숨은 앱 창
                    var sb = new StringBuilder(512);
                    GetWindowText(h, sb, sb.Capacity);
                    string title = sb.ToString().Replace('\t', ' ').Trim();
                    if (title.Length == 0 || title == "Program Manager") return true;
                    uint pid; GetWindowThreadProcessId(h, out pid);
                    if (pid == self || pid == 0) return true;
                    string name;
                    if (!names.TryGetValue(pid, out name))
                    {
                        try { name = System.Diagnostics.Process.GetProcessById((int)pid).ProcessName; } catch { name = ""; }
                        names[pid] = name;
                    }
                    if (name.Length == 0) return true;
                    var p = new Placement { Length = Marshal.SizeOf(typeof(Placement)) };
                    if (!GetWindowPlacement(h, ref p)) return true;
                    found.Add(new Entry { Process = name, Title = title, Show = p.ShowCmd, Handle = h,
                        Bounds = Rectangle.FromLTRB(p.Normal.L, p.Normal.T, p.Normal.R, p.Normal.B) });
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        internal static Layout Capture(string name)
        {
            var l = new Layout { Name = name };
            l.Windows.AddRange(Current());
            return l;
        }

        static int Score(Entry saved, Entry now)
        {
            if (now.Title == saved.Title) return 3;
            if (now.Title.Contains(saved.Title) || saved.Title.Contains(now.Title)) return 2;
            return 1;
        }

        // 되돌리기: 같은 프로그램 창에 저장한 위치·크기를 다시 줘요. 없는 프로그램은 건너뛰어요.
        internal static string Restore(Layout layout, out int moved)
        {
            moved = 0;
            List<Entry> now = Current();
            var used = new HashSet<IntPtr>();
            var missing = new List<string>();
            int failed = 0, offScreen = 0;
            MultiMon.Mon[] mons = MultiMon.Current();
            foreach (Entry saved in layout.Windows.OrderByDescending(e => now.Any(n => n.Title == e.Title) ? 1 : 0))
            {
                Entry best = null; int bestScore = 0;
                foreach (Entry n in now)
                {
                    if (used.Contains(n.Handle) || !string.Equals(n.Process, saved.Process, StringComparison.OrdinalIgnoreCase)) continue;
                    int sc = Score(saved, n);
                    if (sc > bestScore) { best = n; bestScore = sc; }
                }
                if (best == null) { if (!missing.Contains(saved.Process)) missing.Add(saved.Process); continue; }
                used.Add(best.Handle);
                var p = new Placement { Length = Marshal.SizeOf(typeof(Placement)) };
                if (!GetWindowPlacement(best.Handle, ref p)) { failed++; continue; }
                p.Flags = 0;
                p.ShowCmd = saved.Show == 3 ? 3 : saved.Show == 2 ? 6 : 1;   // 최대화 / 최소화 / 보통
                Rectangle want = MultiMon.EnsureVisible(saved.Bounds, mons);   // 저장할 때 있던 모니터가 지금 없으면 주 모니터로
                if (want != saved.Bounds) offScreen++;
                p.Normal = new Rect { L = want.Left, T = want.Top, R = want.Right, B = want.Bottom };
                if (SetWindowPlacement(best.Handle, ref p)) moved++; else failed++;
            }
            string msg = "'" + layout.Name + "' 배치로 창 " + moved + "개를 옮겼어요.";
            if (missing.Count > 0) msg += "\n안 켜져 있어 건너뜀: " + string.Join(", ", missing.Take(6).ToArray()) + (missing.Count > 6 ? " 외 " + (missing.Count - 6) + "개" : "");
            if (failed > 0) msg += "\n옮기지 못한 창 " + failed + "개 (관리자 권한 창일 수 있어요)";
            if (offScreen > 0) msg += "\n저장 때 모니터가 지금 없어서 주 모니터로 옮긴 창 " + offScreen + "개";
            return msg;
        }
    }

    internal sealed class WindowLayoutForm : WorkToolForm
    {
        readonly ListBox list = new ListBox { IntegralHeight = false };
        readonly TextBox name = new TextBox();
        List<WindowLayouts.Layout> layouts;

        internal WindowLayoutForm() : base("창 배치", 380)
        {
            layouts = WindowLayouts.Load();
            name.Text = "출근 모드";
            AddField("새 이름", name);
            AddField("저장한 배치", list, 170);
            AddAction("되돌리기", 92, RestoreSelected, true);
            AddAction("지우기", 74, DeleteSelected, false);
            AddAction("지금 배치 저장", 124, SaveNow, false);
            list.DoubleClick += delegate { RestoreSelected(); };
            Fill(0);
            result.Text = "지금 열린 창들의 위치·크기를 이름 붙여 저장해요.";
        }

        void Fill(int select)
        {
            list.Items.Clear();
            foreach (var l in layouts) list.Items.Add(l.Name + "  (창 " + l.Windows.Count + "개)");
            if (list.Items.Count > 0) list.SelectedIndex = Math.Max(0, Math.Min(select, list.Items.Count - 1));
        }

        void SaveNow()
        {
            string n = name.Text.Replace('[', '(').Replace(']', ')').Trim();
            if (n.Length == 0) { result.Text = "이름을 적어 주세요."; return; }
            var l = WindowLayouts.Capture(n);
            if (l.Windows.Count == 0) { result.Text = "저장할 창이 없어요."; return; }
            int at = layouts.FindIndex(x => x.Name == n);
            if (at >= 0) layouts[at] = l; else { layouts.Add(l); at = layouts.Count - 1; }
            WindowLayouts.Save(layouts);
            Fill(at);
            result.Text = "'" + n + "' 저장 · 창 " + l.Windows.Count + "개";
        }

        void DeleteSelected()
        {
            int i = list.SelectedIndex;
            if (i < 0) return;
            string n = layouts[i].Name;
            layouts.RemoveAt(i);
            WindowLayouts.Save(layouts);
            Fill(i);
            result.Text = "'" + n + "' 지웠어요.";
        }

        void RestoreSelected()
        {
            int i = list.SelectedIndex;
            if (i < 0) { result.Text = "되돌릴 배치를 골라 주세요."; return; }
            int moved;
            string msg = WindowLayouts.Restore(layouts[i], out moved);
            result.Text = msg.Split('\n')[0];
            Toast.Show(msg);
        }
    }

    // ───────────────────────── 화면에 고정된 캡처 창 ─────────────────────────
    public class PinForm : Form
    {
        Bitmap img;
        float zoom = 1f;
        bool faded;
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        public PinForm(Bitmap img, Point screenPos)
        {
            this.img = img;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; KeyPreview = true;
            StartPosition = FormStartPosition.Manual; DoubleBuffered = true; Cursor = Cursors.SizeAll;
            Rectangle wa = Screen.FromPoint(screenPos).WorkingArea;
            float fit = Math.Min(1f, Math.Min((wa.Width * 0.9f) / img.Width, (wa.Height * 0.9f) / img.Height));
            zoom = fit;
            ApplySize();
            Location = new Point(screenPos.X - 3, screenPos.Y - 3);
            ContextMenuStrip m = new ContextMenuStrip { Font = Theme.Font(10f) };
            m.Items.Add("복사하기", null, delegate { if (CaptureForm.Copy(this.img)) Toast.Done("복사했어요."); else Toast.Show("복사하지 못했어요."); });
            m.Items.Add("파일로 저장하기", null, delegate { string f = CaptureForm.SaveFile(this.img); if (f != null) Toast.Saved("저장했어요.", f); });
            m.Items.Add("원래 크기로", null, delegate { zoom = 1f; ApplySize(); });
            m.Items.Add("반투명 켜기/끄기", null, delegate { faded = !faded; Opacity = faded ? 0.55 : 1.0; });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("닫기 (Esc · 두 번 클릭)", null, delegate { Close(); });
            ContextMenuStrip = m;
            var pinTip = new ToolTip();
            pinTip.SetToolTip(this, "끌어서 옮기기 · 휠로 크기 · 오른쪽 클릭 메뉴 · 두 번 클릭 닫기");
            Disposed += delegate { pinTip.Dispose(); };
        }

        void ApplySize()
        {
            Size = new Size((int)(img.Width * zoom) + 6, (int)(img.Height * zoom) + 6);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.InterpolationMode = zoom == 1f ? InterpolationMode.NearestNeighbor : InterpolationMode.HighQualityBicubic;
            g.DrawImage(img, new Rectangle(3, 3, Width - 6, Height - 6));
            using (Pen p = new Pen(Theme.Accent, 3)) g.DrawRectangle(p, 1, 1, Width - 3, Height - 3);
            if (zoom != 1f)
                TextRenderer.DrawText(g, " " + (int)Math.Round(zoom * 100) + "% ", Theme.Bold(8.5f), new Point(6, 6), Color.White, Theme.Accent);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && e.Clicks == 1) { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
        }
        protected override void OnMouseDoubleClick(MouseEventArgs e) { if (e.Button == MouseButtons.Left) Close(); }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            zoom = Math.Max(0.1f, Math.Min(4f, zoom * (e.Delta > 0 ? 1.1f : 1f / 1.1f)));
            ApplySize();
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) Close();
            else if (e.Control && e.KeyCode == Keys.C) { if (CaptureForm.Copy(img)) Toast.Done("복사했어요."); else Toast.Show("복사하지 못했어요."); }
        }
        protected override void Dispose(bool d) { if (d && img != null) img.Dispose(); base.Dispose(d); }
    }

    // ───────────────────────── 형광펜 선 ─────────────────────────
    // 화면 위에 반투명 선을 긋는 투명 창 (화면을 멈추지 않고 그 위에 그림)
    public class HighlightForm : Form
    {
        class Stroke { public Point A, B; public Color C; public int W; }
        List<Stroke> strokes = new List<Stroke>();
        readonly NumberStamps stamps = new NumberStamps();
        Stroke live;
        Rectangle vs;
        bool passMode;   // true면 선은 남기고 마우스는 아래 창으로 통과
        bool dirty = true;
        System.Windows.Forms.Timer render = new System.Windows.Forms.Timer();
        internal static readonly Color[] Colors = {
            Color.FromArgb(255, 230, 0), Color.FromArgb(90, 230, 90), Color.FromArgb(255, 105, 180),
            Color.FromArgb(70, 180, 255), Color.FromArgb(255, 60, 60) };
        static readonly string[] ColorNames = { "노랑", "연두", "분홍", "하늘", "빨강" };
        int colorIdx, width;
        readonly int openColor, openWidth;   // 열 때 값(닫을 때 달라진 것만 저장)

        public bool PassMode { get { return passMode; } }

        public HighlightForm()
        {
            vs = SystemInformation.VirtualScreen;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; KeyPreview = true;
            StartPosition = FormStartPosition.Manual; Bounds = vs; Cursor = Cursors.Cross;
            int.TryParse(Store.Get("형광펜색", "0"), out colorIdx);
            if (colorIdx < 0 || colorIdx >= Colors.Length) colorIdx = 0;
            if (!int.TryParse(Store.Get("형광펜굵기", "18"), out width)) width = 18;
            openColor = colorIdx; openWidth = width;
            render.Interval = 16;
            render.Tick += delegate { if (dirty) { dirty = false; Render(); } };
            render.Start();
        }

        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST; return cp; }
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); Bounds = vs; Render(); Activate(); Native.SetForegroundWindow(Handle); }

        public void SetPass(bool on)
        {
            passMode = on;
            int ex = Native.GetWindowLong(Handle, Native.GWL_EXSTYLE);
            ex = on ? (ex | Native.WS_EX_TRANSPARENT) : (ex & ~Native.WS_EX_TRANSPARENT);
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, ex);
            dirty = true;
            if (!on) { Activate(); Native.SetForegroundWindow(Handle); }
            else Toast.Show("선과 번호를 남겨 두고 작업할 수 있어요.\n형광펜 단축키를 다시 누르면 이어서 표시해요. 그다음 Esc를 누르면 지워져요.");
        }

        void Render()
        {
            if (!IsHandleCreated) return;
            using (Bitmap bmp = new Bitmap(vs.Width, vs.Height, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp)) RenderLayer(g);
                Push(bmp);
            }
        }

        void RenderLayer(Graphics g)
        {
            // 그리는 중에는 마우스를 받을 수 있도록 거의 투명하게 채워요.
            g.Clear(Color.FromArgb(passMode ? 0 : 1, 0, 0, 0));
            g.SmoothingMode = SmoothingMode.AntiAlias;
            foreach (Stroke s in strokes) DrawStroke(g, s);
            if (live != null) DrawStroke(g, live);
            stamps.Draw(g);
            if (!passMode) DrawHint(g);
        }

        internal static int Alpha()
        {
            int pct;
            if (!int.TryParse(Store.Get("형광펜진하기", "41"), out pct)) pct = 41;
            return Math.Max(20, Math.Min(240, pct * 255 / 100));
        }

        static void DrawStroke(Graphics g, Stroke s)
        {
            using (Pen p = new Pen(Color.FromArgb(Alpha(), s.C), s.W))
            {
                p.StartCap = LineCap.Flat; p.EndCap = LineCap.Flat;
                if (s.A == s.B) g.FillRectangle(new SolidBrush(Color.FromArgb(Alpha(), s.C)), s.A.X, s.A.Y - s.W / 2, 2, s.W);
                else g.DrawLine(p, s.A, s.B);
            }
        }

        void DrawHint(Graphics g)
        {
            Rectangle pr = Screen.PrimaryScreen.Bounds;
            pr.Offset(-vs.X, -vs.Y);
            string hint = "  형광펜 · 끌어서 긋기(Shift 누르면 자유 각도)  ·  1~5 색: " + ColorNames[colorIdx] + "  ·  휠 굵기: " + width +
                "  ·  오른쪽 클릭 한 줄 지우기  ·  Enter 선 남기고 작업  ·  Esc 다 지우고 끝  ";
            using (Font f = Theme.Bold(10f))
            {
                Size s = TextRenderer.MeasureText(hint, f);
                Rectangle r = new Rectangle(pr.X + (pr.Width - s.Width) / 2, pr.Y + 14, s.Width, s.Height + 10);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(225, Theme.Header))) g.FillRectangle(b, r);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(255, Colors[colorIdx]))) g.FillRectangle(b, r.X, r.Bottom - 4, r.Width, 4);
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                using (StringFormat sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(hint, f, Brushes.White, r, sf);
                stamps.DrawTools(g, Rectangle.Intersect(pr, new Rectangle(Point.Empty, vs.Size)), r.Bottom + 5, "클릭해 번호 찍기 · Enter로 표시 유지");
            }
        }

        void Push(Bitmap bmp)
        {
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = IntPtr.Zero, oldBmp = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                oldBmp = Native.SelectObject(memDc, hBmp);
                Native.PT pos = new Native.PT(vs.X, vs.Y);
                Native.SZ size = new Native.SZ(bmp.Width, bmp.Height);
                Native.PT src = new Native.PT(0, 0);
                Native.BLEND bl = new Native.BLEND { Op = 0, Flags = 0, Alpha = 255, Format = 1 };
                Native.UpdateLayeredWindow(Handle, screenDc, ref pos, ref size, memDc, ref src, 0, ref bl, 2);
            }
            finally
            {
                Native.ReleaseDC(IntPtr.Zero, screenDc);
                if (hBmp != IntPtr.Zero) { Native.SelectObject(memDc, oldBmp); Native.DeleteObject(hBmp); }
                Native.DeleteDC(memDc);
            }
        }

        Point Snap(Point a, Point b)
        {
            if ((ModifierKeys & Keys.Shift) != 0) return b;
            int dx = b.X - a.X, dy = b.Y - a.Y;
            if (Math.Abs(dy) <= Math.Abs(dx) * 0.15) return new Point(b.X, a.Y);      // 거의 가로면 반듯한 가로줄
            if (Math.Abs(dx) <= Math.Abs(dy) * 0.15) return new Point(a.X, b.Y);      // 거의 세로면 반듯한 세로줄
            return b;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (passMode) return;
            if (e.Button == MouseButtons.Left && stamps.ButtonAt(e.Location)) { dirty = true; return; }
            if (stamps.Active)
            {
                if (e.Button == MouseButtons.Left) stamps.Add(e.Location);
                else if (e.Button == MouseButtons.Right) stamps.Undo();
                dirty = true;
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                if (strokes.Count > 0) strokes.RemoveAt(strokes.Count - 1);
                dirty = true; return;
            }
            if (e.Button == MouseButtons.Left)
            {
                live = new Stroke { A = e.Location, B = e.Location, C = Colors[colorIdx], W = width };
                dirty = true;
            }
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (live == null) return;
            live.B = Snap(live.A, e.Location);
            dirty = true;
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (live == null) return;
            live.B = Snap(live.A, e.Location);
            strokes.Add(live); live = null; dirty = true;
        }
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            width = Math.Max(4, Math.Min(60, width + (e.Delta > 0 ? 2 : -2)));
            dirty = true;
        }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            Keys k = e.KeyCode;
            if (k == Keys.Escape) Close();
            else if (stamps.Key(e)) dirty = true;
            else if (k == Keys.Enter) SetPass(true);
            else if (k >= Keys.D1 && k <= Keys.D5) { colorIdx = k - Keys.D1; dirty = true; }
            else if (k >= Keys.NumPad1 && k <= Keys.NumPad5) { colorIdx = k - Keys.NumPad1; dirty = true; }
            else if (k == Keys.Z && e.Control) { if (strokes.Count > 0) strokes.RemoveAt(strokes.Count - 1); dirty = true; }
            else if (k == Keys.Delete) { strokes.Clear(); dirty = true; }
        }
        // 휠·숫자키마다 저장하면 자동 보관본이 그만큼 생겨 예전 것이 밀려나요 → 닫을 때 한 번만
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            var changed = new Dictionary<string, string>();
            if (colorIdx != openColor) changed["형광펜색"] = colorIdx.ToString();
            if (width != openWidth) changed["형광펜굵기"] = width.ToString();
            if (changed.Count > 0) SettingsDraft.Outside(delegate { Store.SetMany(changed); });
            base.OnFormClosed(e);
        }
        protected override void Dispose(bool d) { if (d) render.Dispose(); base.Dispose(d); }
    }

    // ───────────────────────── 알림 창 ─────────────────────────
    public class AlarmPopup : Form
    {
        public AlarmPopup(string msg, string time, Action<int> snooze)
        {
            // 12/17 다듬기: 글자 크기(배율)를 따라 커지고, 메시지 길이만큼 창 높이를 맞춰요. 아래에 '다시 알려 줘' 설명 한 줄.
            float z = Theme.Zoom;
            Text = "척척 알리미"; FormBorderStyle = FormBorderStyle.FixedToolWindow; TopMost = true; ShowInTaskbar = true;
            StartPosition = FormStartPosition.CenterScreen; BackColor = Theme.Back; Font = Theme.Font(11f * z);
            int w = (int)(440 * z), pad = (int)(20 * z), inner = w - pad * 2;
            Font msgFont = Theme.Bold(15f * z);
            int msgH = TextRenderer.MeasureText(msg, msgFont, new Size(inner, int.MaxValue), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 6;
            msgH = Math.Max((int)(48 * z), Math.Min(msgH, (int)(220 * z)));
            Label t = new Label { Text = "⏰ " + time, Font = Theme.Bold(12f * z), ForeColor = Theme.AccentText, AutoSize = false, Bounds = new Rectangle(pad, (int)(16 * z), inner, (int)(30 * z)) };
            Label m = new Label { Text = msg, Font = msgFont, ForeColor = Theme.Ink, AutoSize = false, UseMnemonic = false, Bounds = new Rectangle(pad, t.Bottom + (int)(6 * z), inner, msgH) };
            int snoozeMin;
            if (!int.TryParse(Store.Get("다시알림분", "5"), out snoozeMin) || snoozeMin < 1) snoozeMin = 5;
            int bw = (inner - (int)(12 * z)) / 2, bh = (int)(40 * z), by = m.Bottom + (int)(18 * z);
            Button ok = Ui.MainButton("확인", new Rectangle(pad, by, bw, bh));
            Button later = Ui.SubButton(snoozeMin + "분 뒤 다시 알려 줘", new Rectangle(pad + bw + (int)(12 * z), by, bw, bh));
            Label hint = new Label { Text = "[확인] 창만 닫아요 · [다시 알려 줘] " + snoozeMin + "분 뒤에 또 떠요 (설정 › 알리미에서 분 바꾸기)", Font = Theme.Font(9f * z),
                ForeColor = Theme.Sub, AutoSize = false, UseMnemonic = false, Bounds = new Rectangle(pad, by + bh + (int)(10 * z), inner, (int)(36 * z)) };
            ClientSize = new Size(w, hint.Bottom + (int)(10 * z));
            ok.Click += delegate { Close(); };
            later.Click += delegate { snooze(snoozeMin); Close(); };
            Controls.AddRange(new Control[] { t, m, ok, later, hint });
            AcceptButton = ok; CancelButton = ok;   // Enter·Esc = 확인
        }
    }

    sealed class FeatureAccent
    {
        public readonly Color OnLight;
        public readonly Color OnDark;

        FeatureAccent(int light, int dark)
        {
            OnLight = Color.FromArgb(unchecked((int)0xFF000000) | light);
            OnDark = Color.FromArgb(unchecked((int)0xFF000000) | dark);
        }

        static readonly FeatureAccent Phrases = new FeatureAccent(0x2458A5, 0xA9CAFF);
        static readonly FeatureAccent Launch = new FeatureAccent(0x21674A, 0x9DE4BB);
        static readonly FeatureAccent Capture = new FeatureAccent(0x0E6470, 0x91DDE5);
        static readonly FeatureAccent Highlight = new FeatureAccent(0x855419, 0xF4CC85);
        static readonly FeatureAccent Date = new FeatureAccent(0x593794, 0xD1BEFF);
        static readonly FeatureAccent Money = new FeatureAccent(0x754515, 0xFFD6A6);
        static readonly FeatureAccent Reminders = new FeatureAccent(0x943F24, 0xFFB699);
        static readonly FeatureAccent Macros = new FeatureAccent(0x8F3656, 0xF7ADCA);
        static readonly FeatureAccent Help = new FeatureAccent(0x435872, 0xC3D1E6);

        public static FeatureAccent For(string label, FeatureAccent fallback = null)
        {
            if (label.Contains("문장")) return Phrases;
            if (label.Contains("빠른 실행")) return Launch;
            if (label.Contains("캡처") || label.Contains("화면 도구")) return Capture;
            if (label.Contains("형광펜")) return Highlight;
            if (label.Contains("날짜")) return Date;
            if (label.Contains("금액")) return Money;
            if (label.Contains("알리미") || label.Contains("알림")) return Reminders;
            if (label.Contains("매크로") || label.Contains("녹화")) return Macros;
            if (label.Contains("단축키") || label.Contains("설정") || label.Contains("도우미")) return Help;
            return fallback ?? Help;
        }
    }


    public static class Ui
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, string l);

        internal static void SearchCue(TextBox box, string cue)
        {
            box.AccessibleName = cue;
            Action apply = delegate { SendMessage(box.Handle, 0x1501, new IntPtr(1), cue); };
            box.HandleCreated += delegate { apply(); };
            if (box.IsHandleCreated) apply();
        }

        public static Button MainButton(string text, Rectangle r)
        {
            Button b = new Button { Text = text, Bounds = r, FlatStyle = FlatStyle.Flat, BackColor = Theme.Accent, ForeColor = Color.White, Font = Theme.Bold(10f), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderSize = 0;
            Theme.FlatStates(b);
            Tidy(b);
            Soft.Style(b);
            return b;
        }
        public static Button SubButton(string text, Rectangle r)
        {
            Button b = new Button { Text = text, Bounds = r, FlatStyle = FlatStyle.Flat, BackColor = Theme.Panel, ForeColor = Theme.Ink, Font = Theme.Font(10f), Cursor = Cursors.Hand };
            b.FlatAppearance.BorderColor = Theme.Line;
            b.FlatAppearance.MouseOverBackColor = Theme.AccentSoft;
            b.FlatAppearance.MouseDownBackColor = PhoneUi.Look.Mix(Theme.AccentSoft, Theme.Accent, 0.15);
            Tidy(b);
            Soft.Style(b);
            return b;
        }

        // 글 앞뒤의 글자 기호(● ▶ ← →)는 떼요. 아이콘은 C안 선 아이콘을 그릴 때 글에서 골라요.
        public static void Tidy(Button button)
        {
            button.Text = button.Text.TrimStart('●', '▶', '■', '⌨', '⚙', '+', '←', ' ').TrimEnd(' ', '→');
            button.AccessibleName = button.Text;
        }

        public static DataGridView Grid()
        {
            DataGridView g = new DataGridView();
            g.Dock = DockStyle.Fill; g.BackgroundColor = Theme.Panel; g.BorderStyle = BorderStyle.None;
            g.AllowUserToAddRows = false; g.AllowUserToDeleteRows = false; g.AllowUserToResizeRows = false;
            g.RowHeadersVisible = false; g.SelectionMode = DataGridViewSelectionMode.CellSelect; g.MultiSelect = false;
            g.Font = Theme.Font(10f * Theme.Zoom); g.GridColor = Theme.Line;
            g.ColumnHeadersDefaultCellStyle.Font = Theme.Bold(9.5f * Theme.Zoom);
            g.ColumnHeadersDefaultCellStyle.BackColor = Theme.AccentSoft;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = (int)(32 * Theme.Zoom);
            g.RowTemplate.Height = (int)(32 * Theme.Zoom);
            g.DefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            g.DefaultCellStyle.SelectionForeColor = Theme.Ink;
            g.DefaultCellStyle.BackColor = Theme.Panel; g.DefaultCellStyle.ForeColor = Theme.Ink;   // 어두운 모드에서도 칸이 하얗지 않게
            g.ColumnHeadersDefaultCellStyle.ForeColor = Theme.Ink; g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Theme.AccentSoft;
            g.EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2;
            Soft.SoftGrid(g);
            return g;
        }
    }

    // 단축키 겹침 검사
    public static class KeyCheck
    {
        public struct Combo { public uint Mods; public Keys Key; public Combo(uint m, Keys k) { Mods = m; Key = k; } }

        // 한 기능이 실제로 차지하는 키 조합들 (숫자 줄은 숫자 1~0 열 개)
        public static List<Combo> Expand(string value, bool digits)
        {
            List<Combo> list = new List<Combo>();
            uint mods; Keys key;
            if (!Hotkeys.Parse(value, digits, out mods, out key)) return list;
            if (digits) for (int i = 0; i <= 9; i++) list.Add(new Combo(mods, Keys.D0 + i));
            else list.Add(new Combo(mods, key));
            return list;
        }

        // 척척 도우미 안에서 겹치는 다른 기능 이름들
        public static List<string> Inside(HotkeyDef self, string value)
        {
            List<string> hits = new List<string>();
            List<Combo> mine = Expand(value, self.Digits);
            if (mine.Count == 0) return hits;
            foreach (HotkeyDef d in Hotkeys.All)
            {
                if (d.Id == self.Id) continue;
                List<Combo> other = Expand(d.Current, d.Digits);
                bool clash = false;
                foreach (Combo a in mine) { foreach (Combo b in other) if (a.Mods == b.Mods && a.Key == b.Key) { clash = true; break; } if (clash) break; }
                if (clash) hits.Add(d.Label);
            }
            return hits;
        }

        // Windows나 다른 프로그램이 이미 잡고 있는지 실제로 등록해 보고 확인
        public static List<string> Outside(IntPtr handle, string value, bool digits)
        {
            List<string> busy = new List<string>();
            foreach (Combo c in Expand(value, digits))
            {
                try
                {
                    if (Native.RegisterHotKey(handle, 0xBF00, c.Mods, (uint)c.Key)) Native.UnregisterHotKey(handle, 0xBF00);
                    else busy.Add(Hotkeys.Format(c.Mods, c.Key));
                }
                catch { }
            }
            return busy;
        }

        // 많이 알려진 키 (등록은 되지만 그 프로그램 안에서 원래 기능이 안 먹게 됨)
        static readonly string[,] Known = {
            {"Ctrl+C", "거의 모든 프로그램의 '복사'"}, {"Ctrl+V", "거의 모든 프로그램의 '붙여넣기'"}, {"Ctrl+X", "'잘라내기'"},
            {"Ctrl+Z", "'되돌리기'"}, {"Ctrl+Y", "'다시 하기'"}, {"Ctrl+A", "'모두 고르기'"}, {"Ctrl+S", "'저장'"},
            {"Ctrl+P", "'인쇄'"}, {"Ctrl+F", "'찾기'"}, {"Ctrl+N", "'새로 만들기'"}, {"Ctrl+O", "'열기'"}, {"Ctrl+W", "'창·탭 닫기'"},
            {"Ctrl+T", "인터넷 창의 '새 탭'"}, {"Ctrl+Shift+T", "인터넷 창의 '닫은 탭 다시 열기'"}, {"Ctrl+Space", "많은 프로그램의 입력 전환"},
            {"Alt+Tab", "Windows '창 바꾸기'"}, {"Alt+F4", "Windows '창 닫기'"}, {"Ctrl+Shift+Esc", "Windows '작업 관리자'"},
            {"Win+Shift+S", "Windows '캡처 도구'"}, {"Win+D", "Windows '바탕화면 보기'"}, {"Win+E", "Windows '파일 탐색기'"},
            {"Win+L", "Windows '화면 잠금'"}, {"Win+R", "Windows '실행'"}, {"Win+V", "Windows '클립보드 기록'"},
            {"Ctrl+Shift+1", "엑셀 '숫자 서식'"}, {"Ctrl+Shift+4", "엑셀 '통화 서식'"}, {"Ctrl+Shift+5", "엑셀 '백분율 서식'"},
        };

        public static List<string> Common(string value, bool digits)
        {
            List<string> hits = new List<string>();
            foreach (Combo c in Expand(value, digits))
            {
                string f = Hotkeys.Format(c.Mods, c.Key);
                for (int i = 0; i < Known.GetLength(0); i++)
                    if (string.Equals(Known[i, 0], f, StringComparison.OrdinalIgnoreCase)) hits.Add(f + " = " + Known[i, 1]);
            }
            return hits;
        }

        // 12/16 '비어 있는 키' 판단 기준
        //  빼는 것: 척척이 쓰는 키(이 기능의 지금 키 · 다른 기능 · 저장한 매크로 키) · 널리 알려진 프로그램 키(Known) ·
        //           지금 등록이 안 되는 키(Windows 나 켜져 있는 프로그램이 잡고 있음)
        //  따로 표시: Win 이 들어간 조합(Microsoft 안내: Win 키 조합은 운영체제 몫) · F12(Windows 디버거 예약) · PrintScreen(Windows 캡처)
        //  알 수 없는 것: 다른 프로그램 '안에서만' 쓰는 단축키 → 화면에 한 줄로 알림
        public static bool WindowsOwned(uint mods, Keys key) { return (mods & Native.MOD_WIN) != 0 || key == Keys.F12 || key == Keys.PrintScreen; }

        // modSets x keys 중 비어 있는 것. 숫자 줄(self.Digits)은 keys 를 안 보고 숫자 10개가 모두 비어야 해요.
        public static List<string> Free(IntPtr handle, HotkeyDef self, uint[] modSets, Keys[] keys)
        {
            var used = new List<Combo>();
            foreach (HotkeyDef d in Hotkeys.All) used.AddRange(Expand(d.Current, d.Digits));
            MacroBook book = HelpKey.Book == null ? null : HelpKey.Book();
            if (book != null) foreach (Macro m in book.Items) if (m.Steps.Count > 0) used.AddRange(Expand(m.Hotkey, false));
            var free = new List<string>();
            foreach (uint mods in modSets)
                foreach (Keys key in self.Digits ? new[] { Keys.None } : keys)
                {
                    string value = Hotkeys.Format(mods, key);
                    uint stepMods; Keys stepKey;
                    if (self.Id == "macro_next" && !MacroTriggers.StepKey(value, out stepMods, out stepKey)) continue;
                    if (Expand(value, self.Digits).Intersect(used).Any() || Common(value, self.Digits).Count > 0) continue;
                    if (Outside(handle, value, self.Digits).Count == 0) free.Add(value);
                }
            return free;
        }
    }

    // ───────────────────────── 비어 있는 키 목록 ─────────────────────────
    public class FreeKeyListForm : Form
    {
        internal const string OtherPrograms = "ℹ 다른 프로그램 안에서만 쓰는 단축키는 알 수 없어요. 정하면 그 프로그램의 원래 기능이 가려질 수 있어요.";
        internal const string WindowsNote = "Windows가 쓰는 키라 안 될 수 있음";
        public string Picked;   // null = 안 고름
        readonly List<string>[] pages;
        readonly Button[] tabs;
        readonly ListBox list;
        readonly Button pick;

        public FreeKeyListForm(HotkeyDef def, IntPtr handle)
        {
            Text = "비어 있는 단축키"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent; BackColor = Theme.Back; ForeColor = Theme.Ink; Font = Theme.Font(10f);
            ClientSize = new Size(480, 500);

            uint c = Native.MOD_CONTROL, a = Native.MOD_ALT, s = Native.MOD_SHIFT, w = Native.MOD_WIN;
            var keys = new List<Keys>();
            for (Keys k = Keys.A; k <= Keys.Z; k++) keys.Add(k);
            for (Keys k = Keys.D0; k <= Keys.D9; k++) keys.Add(k);
            for (Keys k = Keys.F1; k <= Keys.F12; k++) keys.Add(k);
            var alone = new List<Keys> { Keys.Pause, Keys.Scroll, Keys.PrintScreen };
            for (Keys k = Keys.F1; k <= Keys.F12; k++) alone.Add(k);
            var all = keys.ToArray();

            string[] names = def.Digits ? new[] { "비어 있는 조합" } : new[] { "Ctrl", "Ctrl+Alt", "Ctrl+Shift", "F키 등", "Windows" };
            pages = new List<string>[names.Length];
            if (def.Digits)
                pages[0] = KeyCheck.Free(handle, def, new[] { c, c | a, c | s, c | a | s, a | s, w, c | w }, null);
            else
            {
                pages[0] = KeyCheck.Free(handle, def, new[] { c }, all);
                pages[1] = KeyCheck.Free(handle, def, new[] { c | a, c | a | s }, all);
                pages[2] = KeyCheck.Free(handle, def, new[] { c | s }, all);
                pages[3] = KeyCheck.Free(handle, def, new uint[] { 0 }, alone.ToArray());
                // Windows 가 쓰는 키는 다른 칸에서 빼서 마지막 칸에 모아요
                var owned = new List<string>();
                for (int i = 0; i < 4; i++) { owned.AddRange(pages[i].Where(IsOwned)); pages[i].RemoveAll(IsOwned); }
                pages[4] = KeyCheck.Free(handle, def, new[] { w, c | w }, all).Concat(owned).ToList();
            }

            Label how = new Label { Text = def.Label + "\n줄을 두 번 누르거나 [이 키 고르기]를 눌러요.", ForeColor = Theme.Ink, UseMnemonic = false, Bounds = new Rectangle(20, 14, 440, 44) };
            Controls.Add(how);
            list = new ListBox { Bounds = new Rectangle(20, 106, 440, 276), BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Panel, ForeColor = Theme.Ink, Font = Theme.Font(11f), IntegralHeight = false };
            tabs = new Button[names.Length];
            for (int i = 0; i < names.Length; i++)
            {
                int page = i, width = (440 - 6 * (names.Length - 1)) / names.Length;
                tabs[i] = Ui.SubButton(names[i], new Rectangle(20 + i * (width + 6), 64, width, 34));
                tabs[i].Click += delegate { ShowPage(page); };
                Controls.Add(tabs[i]);
            }
            Label note = new Label { Text = OtherPrograms, ForeColor = Theme.Sub, Bounds = new Rectangle(20, 390, 440, 44) };
            pick = Ui.MainButton("이 키 고르기", new Rectangle(20, 444, 300, 40));
            Button close = Ui.SubButton("닫기 (Esc)", new Rectangle(332, 444, 128, 40));
            close.DialogResult = DialogResult.Cancel; CancelButton = close; AcceptButton = pick;
            pick.Click += delegate { Pick(); };
            list.DoubleClick += delegate { Pick(); };
            list.SelectedIndexChanged += delegate { pick.Enabled = Selected != null; };
            Controls.AddRange(new Control[] { list, note, pick, close });
            ShowPage(0);
        }

        static bool IsOwned(string value)
        {
            uint mods; Keys key;
            return Hotkeys.Parse(value, false, out mods, out key) && KeyCheck.WindowsOwned(mods, key);
        }

        string Selected
        {
            get
            {
                string row = list.SelectedItem as string;
                return row == null || row.StartsWith("(") ? null : row.Split(' ')[0];
            }
        }

        void ShowPage(int page)
        {
            for (int i = 0; i < tabs.Length; i++) Soft.Set(tabs[i], i == page ? PhoneUi.Kind.Primary : PhoneUi.Kind.Normal, "");
            list.BeginUpdate();
            list.Items.Clear();
            bool windows = page == 4;
            foreach (string value in pages[page])
            {
                uint mods; Keys key;
                Hotkeys.Parse(value, false, out mods, out key);
                bool mark = windows || (mods & Native.MOD_WIN) != 0;   // 숫자 줄은 한 칸이라 여기서 표시
                list.Items.Add(mark ? value + "   —  " + WindowsNote : value);
            }
            if (list.Items.Count == 0) list.Items.Add("(여기에는 비어 있는 키가 없어요. 다른 칸을 눌러 보세요.)");
            list.EndUpdate();
            list.SelectedIndex = -1;
            pick.Enabled = false;
        }

        void Pick()
        {
            if (Selected == null) return;
            Picked = Selected;
            DialogResult = DialogResult.OK;
            if (!Modal) Close();
        }
    }

    // ───────────────────────── 단축키 바꾸기 창 (ShortcutUi.cs로 이전) ─────────────────────────

    // ───────────────────────── 매크로 (녹화 → 다시 실행) ─────────────────────────
    public class MacroStep
    {
        public int Wait;          // 앞 동작 뒤 기다린 시간(ms)
        public bool IsKey;
        public string Text;
        public string Word;       // 12/6 '글자 보이면 클릭' 단계(Act="word"): 찾을 글자 · Data = 최대 기다릴 초
        public int Phrase = -1;   // 0 이상 = '글자 입력'이 그 자리의 저장 문장을 넣음(Text 는 빈 글)
        // 12/7 새 칸(옛 파일엔 없어서 기본값으로 열려요)
        public int Repeat = 1;          // 이 동작을 연달아 몇 번 할지(1 = 한 번 · 클릭·글자 입력·키 누르기·기다리기·글자/그림 보이면 클릭에만)
        public int Acc = 90;            // '그림 보이면 클릭'(Act="img"): 닮은 정도 기준(70~99%) · Word = 그림 이름 · Data = 최대 기다릴 초(0 = 한 번만 보기)
        public string Area = "front";   // 그림·글자 찾는 범위: front(맨 앞 창) · screen(화면 전체 · 그림만) · r:x,y,w,h(내가 고른 영역)
        public int Miss;                // 끝내 못 찾으면: 0 = 건너뛰고 계속 · 1 = 매크로 멈춤
        public bool Off;                // 9차 단계 끄기: true 면 지우지 않고 재생 때만 건너뜀(줄 맨 끝에 "\t!" 로만 덧붙여요 · 켜 두면 옛 파일 모양 그대로)
        public bool CanRepeat { get { return Text != null || Act == "wait" || Act == "word" || Act == "img" || IsChord || IsClick; } }
        bool HasPickedArea { get { return Area != null && Area.StartsWith("r:"); } }
        public bool IsChord;
        public uint Modifiers;
        public bool AtCursor { get { return Data == 1; } set { Data = value ? 1 : 0; } }
        public bool IsDoubleClick { get { return Act == "double" || Act == "rdouble"; } }
        public bool IsRightClick { get { return Act == "rclick" || Act == "rdouble"; } }
        public bool IsClick { get { return Act == "lclick" || Act == "rclick" || Act == "mclick" || IsDoubleClick; } }
        public bool IsLegacyMovement { get { return Text == null && !IsKey && !IsChord && (Act == "move" || Act == "wheel"); } }

        public string Kind
        {
            get
            {
                if (Text != null) return "글자 입력";
                if (Act == "wait") return "기다리기";
                if (Act == "word") return "글자 보이면 클릭";
                if (Act == "img") return "그림 보이면 클릭";
                if (IsChord) return "키 누르기";
                if (IsClick) return IsDoubleClick ? "더블클릭" : "클릭";
                return IsKey ? "키보드" : "마우스";
            }
        }

        public MacroStep Copy() { return (MacroStep)MemberwiseClone(); }
        public int Vk, Scan, Flags; public bool Up;          // 키보드
        public int X, Y, Data; public string Act = "move";  // 마우스: move, ldown, lup, rdown, rup, mdown, mup, wheel

        // 12/7 반복 횟수는 줄 맨 끝에 "\t*N" 으로만 덧붙여요(1이면 안 붙임 → 옛 파일 모양 그대로 · 옛 프로그램도 열어요)
        public string Save()
        {
            string line = SaveCore();
            if (Repeat > 1 && CanRepeat) line += "\t*" + Math.Min(Repeat, MaxRepeat);
            return Off ? line + "\t!" : line;
        }
        public const int MaxRepeat = 9999;
        string SaveCore()
        {
            if (Act == "img") return Wait + "\tI\t" + Store.Escape(Word ?? "") + "\t" + Data + "\t" + Acc + "\t" + (Area ?? "front") + "\t" + Miss;
            if (Text != null && Phrase >= 0) return Wait + "\tP\t" + Slots.Name(Phrase);
            if (Text != null) return Wait + "\tT\t" + Store.Escape(Text);
            if (Act == "wait") return Wait + "\tW\t0";
            if (Act == "word") return Wait + "\tF\t" + Store.Escape(Word ?? "") + "\t" + Data + (HasPickedArea ? "\t" + Area : "");   // 영역은 고른 때만(옛 줄 모양 그대로)
            if (IsChord) return Wait + "\tC\t" + Vk + "\t" + Modifiers;
            return IsKey ? Wait + "\tK\t" + Vk + "\t" + Scan + "\t" + Flags + "\t" + (Up ? "up" : "down")
                         : Wait + "\tM\t" + X + "\t" + Y + "\t" + Act + "\t" + Data;
        }
        public static MacroStep Load(string line)
        {
            string[] p = line.Split('\t');
            if (p.Length < 3) return null;
            MacroStep s = new MacroStep();
            try
            {
                // 12/7 맨 끝 "*N" = 반복 횟수(그 종류의 정해진 칸 수보다 하나 더 있을 때만 · 옛 파일엔 없음)
                int fixedCount = p[1] == "T" || p[1] == "P" || p[1] == "W" ? 3 : p[1] == "F" && p.Length > 4 && p[4].StartsWith("r:") ? 5 : p[1] == "F" || p[1] == "C" ? 4 : p[1] == "I" ? 7 : p[1] == "K" || p[1] == "M" ? 6 : -1;
                int rep;
                bool off = false;   // 9차 · 맨 끝 "!" = 꺼 둔 단계(그 종류의 정해진 칸 수보다 많을 때만)
                if (fixedCount > 0 && p.Length > fixedCount && p[p.Length - 1] == "!") { off = true; Array.Resize(ref p, p.Length - 1); }
                s.Off = off;
                if (fixedCount > 0 && p.Length == fixedCount + 1 && p[p.Length - 1].StartsWith("*") && int.TryParse(p[p.Length - 1].Substring(1), out rep) && rep >= 1)
                {
                    s.Repeat = Math.Min(rep, MaxRepeat);
                    Array.Resize(ref p, p.Length - 1);
                }
                s.Wait = int.Parse(p[0]);
                if (p[1] == "I")
                {
                    if (p.Length < 7) return null;
                    s.Act = "img"; s.Word = Store.Unescape(p[2]).Trim();
                    int sec, acc, miss;
                    s.Data = int.TryParse(p[3], out sec) ? Math.Max(0, Math.Min(600, sec)) : 10;
                    s.Acc = int.TryParse(p[4], out acc) ? Math.Max(70, Math.Min(99, acc)) : 90;
                    s.Area = p[5] == "screen" || p[5].StartsWith("r:") ? p[5] : "front";
                    s.Miss = int.TryParse(p[6], out miss) && miss == 1 ? 1 : 0;
                    return s.Word.Length > 0 && s.Word.Length <= 40 ? s : null;
                }
                if (p[1] == "T") { s.Text = Store.Unescape(p[2]); return s; }
                if (p[1] == "P") { s.Phrase = Slots.Index(p[2].Trim()); s.Text = ""; return s.Phrase >= 0 ? s : null; }
                if (p[1] == "W") { s.Act = "wait"; return s; }
                if (p[1] == "F")
                {
                    if (p.Length < 4) return null;
                    s.Act = "word"; s.Word = Store.Unescape(p[2]).Trim();
                    int sec; s.Data = int.TryParse(p[3], out sec) ? Math.Max(1, Math.Min(60, sec)) : 10;
                    if (p.Length > 4 && p[4].StartsWith("r:")) s.Area = p[4];   // 못 읽는 값이면 실행할 때 안 눌러요(몰래 넓혀 찾지 않음)
                    return s.Word.Length > 0 && s.Word.Length <= 40 ? s : null;
                }
                if (p[1] == "C")
                {
                    s.IsChord = true;
                    s.Vk = int.Parse(p[2]);
                    s.Modifiers = uint.Parse(p[3]);
                    return s.Vk > 0 && s.Vk < 255 && s.Modifiers <= 15 ? s : null;
                }
                if (p.Length < 6) return null;
                if (p[1] == "K") { s.IsKey = true; s.Vk = int.Parse(p[2]); s.Scan = int.Parse(p[3]); s.Flags = int.Parse(p[4]); s.Up = p[5] == "up"; }
                else { s.X = int.Parse(p[2]); s.Y = int.Parse(p[3]); s.Act = p[4]; s.Data = int.Parse(p[5]); }
                return s;
            }
            catch { return null; }
        }
        public string Describe() { string d = DescribeOn(); return Off ? "(끔) " + d : d; }   // 9차 · 꺼 둔 단계는 앞에 (끔)
        string DescribeOn()
        {
            if (Act == "wait") return DescribeAction() + RepeatNote();
            if (Act == "word" || Act == "img") return (Wait >= 50 ? (Wait / 1000.0).ToString("0.##") + "초 뒤 · " : "") + DescribeAction() + RepeatNote();
            string w = Wait >= 50 ? (Wait / 1000.0).ToString("0.##") + "초 뒤 · " : "";
            if (Text != null) return w + "글자 입력: " + DescribeAction() + RepeatNote();
            if (IsChord) return w + Kind + ": " + DescribeAction() + RepeatNote();
            return w + DescribeAction() + RepeatNote();
        }
        public string RepeatNote() { return Repeat > 1 && CanRepeat ? "  ×" + Repeat + "번" : ""; }
        public string DescribeAction()
        {
            if (Text != null && Phrase >= 0) return "저장 문장 " + Slots.Name(Phrase);
            if (Text != null) return Text;
            if (Act == "wait") return Wait + " ms 기다리기";
            if (Act == "word") return "‘" + Word + "’ 보이면 클릭 (" + (HasPickedArea ? ImageFind.AreaLabel(Area) + " · " : "") + "최대 " + Data + "초)";
            if (Act == "img") return "그림 ‘" + Word + "’ 보이면 클릭 (" + ImageFind.AreaLabel(Area) + " · 정확도 " + Acc + "% · " + (Data <= 0 ? "한 번만 보고" : "최대 " + Data + "초") + (Miss == 1 ? " · 못 찾으면 멈춤" : "") + ")";
            if (IsChord) return Hotkeys.Format(Modifiers, (Keys)Vk).Replace("Escape", "Esc");
            if (IsClick)
            {
                string button = IsRightClick ? "오른쪽" : Act == "mclick" ? "가운데" : "왼쪽";
                return button + " " + Kind + " " + (AtCursor ? "(현재 위치)" : "(" + X + ", " + Y + ")");
            }
            if (IsKey) return KeyName(Vk) + (Up ? " 뗌" : " 누름");
            switch (Act)
            {
                case "move": return "마우스 이동 (" + X + ", " + Y + ")";
                case "ldown": return "왼쪽 버튼 누름 (" + X + ", " + Y + ")";
                case "lup": return "왼쪽 버튼 뗌";
                case "rdown": return "오른쪽 버튼 누름 (" + X + ", " + Y + ")";
                case "rup": return "오른쪽 버튼 뗌";
                case "mdown": return "가운데 버튼 누름";
                case "mup": return "가운데 버튼 뗌";
                case "wheel": return "휠 " + (Data > 0 ? "위로" : "아래로");
            }
            return Act;
        }
        public static string KeyName(int vk)
        {
            Keys k = (Keys)vk;
            if (k >= Keys.D0 && k <= Keys.D9) return ((int)(k - Keys.D0)).ToString();
            switch (k)
            {
                case Keys.LControlKey: case Keys.RControlKey: case Keys.ControlKey: return "Ctrl";
                case Keys.LMenu: case Keys.RMenu: case Keys.Menu: return "Alt";
                case Keys.LShiftKey: case Keys.RShiftKey: case Keys.ShiftKey: return "Shift";
                case Keys.Return: return "Enter";
                case Keys.HanguelMode: return "한/영";
                case Keys.HanjaMode: return "한자";
                case Keys.Back: return "Backspace";
                case Keys.Escape: return "Esc";
            }
            return k.ToString();
        }
    }

    // 12/13 녹화된 '누름' + 바로 뒤 '뗌'을 '클릭' 하나로. 자리가 크게 다르거나(끌기) 오래 누른 것은 그대로 둬요.
    internal static class ClickMerge
    {
        internal const int Near = 2;        // 이 픽셀 안이면 같은 자리(Windows가 끌기로 보지 않는 거리)
        internal const int ShortMs = 300;   // 누르고 있던 시간이 이보다 길면 '길게 누르기'라 그대로 둠
        internal const string Skip = "끌기(누른 자리와 뗀 자리가 다름)와 0.3초 넘게 길게 누른 것은 그대로 둬요.";

        static bool IsPair(MacroStep down, MacroStep up)
        {
            if (down.Text != null || down.IsKey || down.IsChord || up.Text != null || up.IsKey || up.IsChord) return false;
            if (down.Act != "ldown" && down.Act != "rdown" && down.Act != "mdown") return false;
            return up.Act == down.Act.Substring(0, 1) + "up"
                && Math.Abs(down.X - up.X) <= Near && Math.Abs(down.Y - up.Y) <= Near && up.Wait <= ShortMs;
        }

        // 바꿀 수 있는 쌍의 '누름' 줄 번호. only 를 주면 그 줄(누름이든 뗌이든)이 든 쌍만
        internal static List<int> Find(IList<MacroStep> steps, ICollection<int> only = null)
        {
            var found = new List<int>();
            for (int i = 0; i + 1 < steps.Count; i++)
            {
                if (!IsPair(steps[i], steps[i + 1])) continue;
                if (only == null || only.Contains(i) || only.Contains(i + 1)) found.Add(i);
                i++;
            }
            return found;
        }

        internal const string SettingKey = "녹화클릭합치기";   // 켜면 새 녹화의 왼쪽 누름+뗌을 바로 합쳐요

        // 왼쪽 버튼 쌍만
        internal static List<int> Left(IList<MacroStep> steps) { return Find(steps).Where(i => steps[i].Act == "ldown").ToList(); }

        // 새 목록을 만들어요(원본은 그대로). made = 새 목록에서 '클릭'이 된 줄 번호
        internal static List<MacroStep> Apply(IList<MacroStep> steps, ICollection<int> pairs, List<int> made = null)
        {
            var result = new List<MacroStep>();
            int held = 0;   // 누르고 있던 시간은 다음 동작 앞으로 옮겨 전체 박자를 지켜요
            for (int i = 0; i < steps.Count; i++)
            {
                MacroStep s = steps[i].Copy();
                s.Wait += held; held = 0;
                if (pairs.Contains(i) && i + 1 < steps.Count)
                {
                    s.Act = s.Act.Substring(0, 1) + "click"; s.Data = 0; s.Repeat = 1;
                    held = steps[i + 1].Wait; i++;
                    if (made != null) made.Add(result.Count);
                }
                result.Add(s);
            }
            return result;
        }

        internal static string Ask(int pairs)
        {
            return "누름·뗌 " + pairs + "쌍을 '클릭' 하나씩으로 바꿀까요?\n자리와 버튼은 그대로예요. " + Skip;
        }
    }

    public enum MacroRepeatMode { Once, WhileHeld, Toggle, Count, Duration, Until }

    public class Macro
    {
        public const string MovementNote = "마우스 이동은 이제 저장하지 않아요 (옛 기록에서 뺐어요)";
        public bool HasRemovedMovement;
        static long nextUid;
        // 척척이 켜져 있는 동안만 쓰는 고유 번호(파일에 안 씀). '마지막 매크로 한 번 더'가 같은 매크로인지 볼 때 써요.
        internal readonly long Uid = System.Threading.Interlocked.Increment(ref nextUid);
        public string Name = "";
        public string Hotkey = "", AppName = "";
        public int MouseButton;
        public MacroRepeatMode Mode;
        public int Repeat = 1;        // 0 = 멈출 때까지
        public int RepeatSeconds = 600;     // 12/9 '시간 동안' 반복할 길이(초)
        public int UntilMinute = 18 * 60;   // 12/9 '시각까지' 끝낼 때(0시부터 몇 분)
        public bool ControlSeparate;        // 12/19 통제 분리 모드(기본 꺼짐): 배경 입력 → 마우스 멈춤 0.05초 찍기 → 둘 다 불가 시 멈춤
        public string Speed = "1";    // 0.5, 1, 2, 4, 0(기다림 없이)
        public int Gap = 500;         // 반복 사이 쉬는 시간
        // 12/13 없어진 '표 연결'의 옛 저장 칸 4개. 글은 안 쓰고 그대로 다시 저장하며, {열이름} 글자가 남은 매크로가 그대로 입력되지 않게 막을 때 봐요
        public string OldList = "";
        internal static bool HasBlank(string text) { return text != null && System.Text.RegularExpressions.Regex.IsMatch(text, @"\{[^{}]+\}"); }
        public List<MacroStep> Steps = new List<MacroStep>();

        public int PlaybackCount(bool triggered)
        {
            switch (Mode)
            {
                case MacroRepeatMode.Count: return Repeat;
                case MacroRepeatMode.Toggle: return 0;
                case MacroRepeatMode.WhileHeld: return triggered ? 0 : 1;
                case MacroRepeatMode.Duration:
                case MacroRepeatMode.Until: return 0;   // 횟수 없이 돌다가 때가 되면 끝나요(MacroTimeLimit)
                default: return 1;
            }
        }

        public string RepeatLabel
        {
            get
            {
                if (Mode == MacroRepeatMode.Duration) return MacroTimeLimit.Span(RepeatSeconds) + " 동안";
                if (Mode == MacroRepeatMode.Until) return MacroTimeLimit.Clock(UntilMinute) + "까지";
                return Mode == MacroRepeatMode.Count ? (Repeat == 0 ? "계속" : Repeat + "번") : ModeNames[(int)Mode];
            }
        }

        public static readonly string[] ModeNames = { "한 번", "누르는 동안 반복", "켜기·끄기", "정해진 횟수", "시간 동안", "시각까지" };
        public static string ProcessKey(string name)
        {
            name = name.Trim();
            return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name.Substring(0, name.Length - 4) : name;
        }
    }

    // 매크로마다 고르는 작은 표시 (설정에만 저장 · 매크로 파일 모양은 그대로)
    internal static class MacroIcons
    {
        internal static readonly string[] Names = { "없음", "★", "●", "▲", "■", "◆", "♥", "♪", "✉", "☎", "✔", "⚡" };
        internal static int Index(int slot)
        {
            int n;
            return int.TryParse(Store.Get("매크로아이콘." + slot, "0"), out n) && n >= 0 && n < Names.Length ? n : 0;
        }
        internal static string Prefix(int slot)
        {
            if (!Store.GetBool("매크로아이콘보이기", true)) return "";
            int n = Index(slot);
            return n == 0 ? "" : Names[n] + " ";
        }
    }

    public class MacroBook
    {
        public Macro[] Items = new Macro[10];
        public MacroBook() { for (int i = 0; i < 10; i++) Items[i] = new Macro(); }
        static string StepFile(int i) { return Path.Combine("매크로", "M" + Slots.Nums[i] + ".txt"); }
        public void Load()
        {
            foreach (string line in Store.ReadLines("매크로.txt"))
            {
                if (line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq < 2) continue;
                int i = Array.IndexOf(Slots.Nums, line.Substring(1, eq - 1));
                if (i < 0) continue;
                string[] p = line.Substring(eq + 1).Split('\t');
                Macro m = Items[i];
                m.Name = Store.Unescape(p[0]);
                if (p.Length > 1) int.TryParse(p[1], out m.Repeat);
                if (p.Length > 2) m.Speed = p[2];
                if (p.Length > 3) int.TryParse(p[3], out m.Gap);
                // 예전 파일의 반복 횟수(0 = 계속)도 그대로 적용해요.
                m.Mode = m.Repeat == 1 ? MacroRepeatMode.Once : MacroRepeatMode.Count;
                if (p.Length > 4) m.Hotkey = Store.Unescape(p[4]);
                int value;
                if (p.Length > 5 && int.TryParse(p[5], out value) && value >= 0 && value <= 2) m.MouseButton = value;
                if (p.Length > 6 && int.TryParse(p[6], out value) && value >= 0 && value <= 5) m.Mode = (MacroRepeatMode)value;
                if (p.Length > 7) m.AppName = Store.Unescape(p[7]);
                m.OldList = p.Length > 11 && p[8].Length > 0 ? p[8] + "\t" + p[9] + "\t" + p[10] + "\t" + p[11] : "";
                // 12/9 '시간 동안'·'시각까지' 값(옛 파일엔 없음 → 기본 10분 · 18:00)
                m.RepeatSeconds = p.Length > 12 && int.TryParse(p[12], out value) && value >= 1 && value <= 360000 ? value : 600;
                m.UntilMinute = p.Length > 13 && int.TryParse(p[13], out value) && value >= 0 && value < 1440 ? value : 18 * 60;
                MacroControl.LoadMeta(m, p);
            }
            for (int i = 0; i < 10; i++)
            {
                Macro macro = Items[i];
                macro.Steps.Clear();
                macro.HasRemovedMovement = false;
                long elapsed = 0;
                foreach (string line in Store.ReadLines(StepFile(i)))
                {
                    MacroStep step = MacroStep.Load(line);
                    if (step == null) continue;
                    if (step.IsLegacyMovement)
                    {
                        macro.HasRemovedMovement = true;
                        elapsed += Math.Max(0, step.Wait);
                        continue;
                    }
                    if (elapsed > 0) step.Wait = (int)Math.Min(int.MaxValue / 2, elapsed + Math.Max(0, step.Wait));
                    elapsed = 0;
                    macro.Steps.Add(step);
                }
            }
        }
        List<string> MetaLines()
        {
            List<string> lines = new List<string>();
            lines.Add("# 매크로 목록 (자리=이름<탭>반복<탭>속도<탭>반복 사이 쉼ms<탭>단축키<탭>마우스 버튼<탭>반복 방식<탭>앱 이름). 동작은 매크로 폴더에 있어요.");
            for (int i = 0; i < 10; i++) { Macro m = Items[i]; bool timed = m.Mode == MacroRepeatMode.Duration || m.Mode == MacroRepeatMode.Until || m.RepeatSeconds != 600 || m.UntilMinute != 18 * 60 || m.ControlSeparate; lines.Add("M" + Slots.Nums[i] + "=" + Store.Escape(m.Name) + "\t" + m.Repeat + "\t" + m.Speed + "\t" + m.Gap + "\t" + Store.Escape(m.Hotkey) + "\t" + m.MouseButton + "\t" + (int)m.Mode + "\t" + Store.Escape(m.AppName)
                + (m.OldList.Length > 0 || timed ? "\t" + (m.OldList.Length > 0 ? m.OldList : "\t\t1\t0") : "")
                + (timed ? "\t" + m.RepeatSeconds + "\t" + m.UntilMinute : "")
                + MacroControl.MetaSuffix(m)); }   // 시간 반복·통제 분리를 안 쓰면 옛 모양 그대로(9~12번째 칸은 옛 '표 연결' 자리)
            return lines;
        }
        public void SaveMeta() { Store.WriteLines("매크로.txt", MetaLines()); }
        internal void ImportFrom(MacroBook source)
        {
            var files = new Dictionary<string, IEnumerable<string>>();
            files["매크로.txt"] = source.MetaLines();
            for (int i = 0; i < source.Items.Length; i++)
                files[StepFile(i)] = source.Items[i].Steps.Select(step => step.Save());
            Store.ApplyFileSet(files);
            Items = source.Items;
        }
        // 한 자리를 통째로 바꿔 저장(목록 파일 + 동작 파일 함께). 실패하면 파일·메모리 모두 그대로 두고 예외
        internal void Replace(int i, Macro next)
        {
            Macro old = Items[i];
            Items[i] = next;
            try
            {
                var files = new Dictionary<string, IEnumerable<string>>();
                files["매크로.txt"] = MetaLines();
                files[StepFile(i)] = next.Steps.Select(s => s.Save()).ToArray();
                Directory.CreateDirectory(Path.Combine(Store.Dir, "매크로"));
                Store.ApplyFileSet(files);
            }
            catch { Items[i] = old; throw; }
            LastMacro.ForgetIf(old);
        }
        public void SaveSteps(int i)
        {
            LastMacro.ForgetIf(Items[i]);   // 동작이 바뀌면 '한 번 더' 기억은 비워요(바뀐 동작이 몰래 다시 돌지 않게)
            Directory.CreateDirectory(Path.Combine(Store.Dir, "매크로"));
            Store.WriteLines(StepFile(i), Items[i].Steps.Select(s => s.Save()));
        }
        public void SaveEditedSteps(int i, List<MacroStep> steps)
        {
            lock (AutoKeep.Gate)
            {
                SaveEditedStepsCore(i, steps);
                AutoKeep.Notify(StepFile(i));
            }
        }

        void SaveEditedStepsCore(int i, List<MacroStep> steps)
        {
            string path = Path.Combine(Store.Dir, StepFile(i));
            string dir = Path.GetDirectoryName(path);
            Directory.CreateDirectory(dir);
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(temp, steps.Select(step => step.Save()), new UTF8Encoding(true));
                bool hasOriginal = File.Exists(path);
                string source = hasOriginal ? path : path + ".bak";
                if (File.Exists(source))
                {
                    string backup = Path.Combine(dir, "backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss_fffffff"));
                    Directory.CreateDirectory(backup);
                    File.Copy(source, Path.Combine(backup, Path.GetFileName(path)));
                }
                if (hasOriginal) File.Replace(temp, path, null);
                else File.Move(temp, path);
                LastMacro.ForgetIf(Items[i]);   // 새 동작이 저장된 뒤에만 '한 번 더' 기억을 비워요(저장에 실패하면 옛 동작 그대로라 기억도 유지)
                Items[i].Steps = steps;
                Items[i].HasRemovedMovement = false;
            }
            finally
            {
                if (File.Exists(temp)) File.Delete(temp);
            }
        }

        public static string Display(Macro m, int i)
        {
            if (m.Steps.Count == 0) return "";
            return MacroIcons.Prefix(i) + (m.Name.Trim().Length > 0 ? m.Name : "매크로 " + Slots.Nums[i]) + "  · 동작 " + m.Steps.Count + "개 · " + m.RepeatLabel;
        }
    }

    public class MacroEditForm : Form
    {
        readonly StepList list;
        readonly ToolTip tips;
        NumericUpDown quickWait, quickRepeat;
        Button quickWaitApply, quickRepeatApply, undoButton;
        readonly FamilyCard stepsCard;
        readonly Label keysNow = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        internal readonly ContextMenuStrip More = new ContextMenuStrip();   // ⋯ 더보기
        // 12/9 칸에 적어 두고 아직 동작에 안 넣은 값('적용'을 안 눌러도 버려지지 않게)
        bool waitTyped, repeatTyped, settingQuick;
        int[] typedRows = new int[0];
        // 12/7 ② 되돌리기: 목록이 바뀔 때마다 직전 모양을 쌓아요(RefreshList 가 한 곳에서 지켜봄)
        readonly List<List<MacroStep>> undo = new List<List<MacroStep>>();
        List<MacroStep> known; string knownSig;
        int dragRow = -1, dropBoundary = -1;
        // 12/9 ③ 복사해 둔 동작(척척 안에서만 · 다른 매크로 편집 창에도 붙여넣을 수 있고, 척척을 끄면 사라져요)
        internal static readonly List<MacroStep> Copied = new List<MacroStep>();
        public readonly List<MacroStep> Steps;
        public readonly TextBox TriggerKey, AppName;
        public readonly ComboBox IconPick;
        public readonly ComboBox MouseButton;
        internal readonly RepeatPicker Repeats;
        internal readonly MacroControlUi ControlUi;
        internal Action<HotkeyDef> ChangeShortcut;   // ⋯ 더보기의 '단축키 바꾸기' 두 줄(본 창이 단축키 바꾸기 창을 띄워 줘요)
        internal readonly SettingsDraft Draft = new SettingsDraft();   // '단축키 바꾸기'도 [저장] 때 남겨요
        string opened;

        string State()
        {
            FlushQuick();   // '저장할까요?'가 방금 적은 시간·횟수도 보게
            return string.Join("\n", Steps.Select(s => s.Save()).ToArray()) + "\u0001" + TriggerKey.Text.Trim() + "\u0001" + MouseButton.SelectedIndex
                + "\u0001" + AppName.Text.Trim() + "\u0001" + IconPick.SelectedIndex + "\u0001" + Repeats.State() + "\u0001" + ControlUi.State();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !Draft.Closed) { Draft.Undo(); Draft.Close(); }
            if (disposing && offFont != null) { offFont.Dispose(); offFont = null; }
            base.Dispose(disposing);
        }

        public MacroEditForm(Macro macro, int slot)
        {
            Text = "매크로 편집 · " + (string.IsNullOrWhiteSpace(macro.Name) ? "매크로 " + Slots.Nums[slot] : macro.Name);
            Font = Theme.Font(10f);
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(720, 720);
            MinimumSize = new Size(700, 620);
            Steps = macro.Steps.Select(s => s.Copy()).ToList();

            list = new StepList { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            list.Columns.Add("#", 45);
            list.Columns.Add("동작", 100);
            list.Columns.Add("글자 / 키", 320);
            list.AllowDrop = true;
            list.ItemDrag += delegate(object sender, ItemDragEventArgs e)
            {
                if (e.Button != MouseButtons.Left) return;
                dragRow = ((ListViewItem)e.Item).Index;
                try { list.DoDragDrop("매크로 동작", DragDropEffects.Move); }
                finally { dragRow = -1; dropBoundary = -1; list.ShowDropLine(-1); RowGapFx.Hide(); }
            };
            list.DragOver += UpdateDropLine;
            list.DragLeave += delegate { dropBoundary = -1; list.ShowDropLine(-1); RowGapFx.Hide(); };
            list.DragDrop += delegate(object sender, DragEventArgs e)
            {
                UpdateDropLine(sender, e);
                RowGapFx.Hide();   // 9차 · 놓으면 비켜섬 틈을 걷고 아래 '목록 자리 바꿈'이 이어져요
                if (dropBoundary >= 0) MoveRow(dragRow, dropBoundary);
            };
            using (var head = Theme.Bold(9f * Theme.Zoom)) list.Columns.Add("시간 (ms)", Math.Max(85, TextRenderer.MeasureText("시간 (ms)", head).Width + 16));
            list.Columns.Add("횟수", 55);
            tips = new ToolTip { AutoPopDelay = 20000, InitialDelay = 350 };
            Disposed += delegate { tips.Dispose(); };

            TriggerKey = new TextBox { Width = 120, Text = macro.Hotkey, AccessibleName = "단축키" };
            MouseButton = new ComboBox { Width = 100, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "마우스 버튼" };
            MouseButton.Items.AddRange(new[] { "없음", "옆 버튼1", "옆 버튼2" });
            MouseButton.SelectedIndex = macro.MouseButton;
            AppName = new TextBox { Width = 120, Text = macro.AppName, AccessibleName = "앱 이름" };
            IconPick = new ComboBox { Width = 70, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "아이콘" };
            IconPick.Items.AddRange(MacroIcons.Names);
            IconPick.SelectedIndex = MacroIcons.Index(slot);
            Repeats = new RepeatPicker();
            Repeats.LoadFrom(macro);
            tips.SetToolTip(Repeats.Kind, "이 매크로를 몇 번, 언제까지 되풀이할지 골라요. 매크로 화면의 '반복'에서 바꿔도 같아요.");
            tips.SetToolTip(TriggerKey, "이 매크로를 바로 돌리는 키예요. 예: Ctrl+Alt+K");
            tips.SetToolTip(AppName, "이 프로그램을 쓰고 있을 때만 단축키가 돌아요. 예: chrome.exe (비우면 어디서나)");
            Repeats.Hint.AutoSize = true; Repeats.Hint.MaximumSize = new Size(360, 0); Repeats.Hint.ForeColor = Theme.Sub;
            Repeats.Hint.Font = Theme.Font(9f);

            var startCard = new FamilyCard("시작 방법") { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            var grid = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 4 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 74));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            AddField(grid, "단축키", TriggerKey, 0, 0);
            AddField(grid, "마우스 버튼", MouseButton, 2, 0);
            AddField(grid, "앱 이름", AppName, 0, 1);
            AddField(grid, "아이콘", IconPick, 2, 1);
            AddField(grid, "반복 방식", Repeats, 0, 2);
            grid.SetColumnSpan(Repeats, 3);
            Repeats.Anchor = AnchorStyles.Left;
            // 줄바꿈을 켜 두면 표가 두 줄 높이로 잡아 빈칸이 남아요(긴 안내는 글이 스스로 줄을 바꿔요)
            var notes = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Margin = Padding.Empty, WrapContents = macro.HasRemovedMovement };
            notes.Controls.Add(Repeats.Hint);
            notes.Controls.Add(new Label { Text = "예: Ctrl+Alt+K / chrome.exe", AutoSize = true, ForeColor = Theme.Sub, Font = Theme.Font(9f) });
            if (macro.HasRemovedMovement)
                notes.Controls.Add(new Label { Text = Macro.MovementNote, AutoSize = true, ForeColor = Theme.Sub, Font = Theme.Font(9f), MaximumSize = new Size(560, 0) });
            grid.Controls.Add(notes, 1, 3);
            grid.SetColumnSpan(notes, 3);
            ControlUi = new MacroControlUi(macro, tips);
            ControlUi.AddTo(grid, 4);
            startCard.Controls.Add(grid);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false, Padding = new Padding(0, 0, 0, 8) };
            var types = new ContextMenuStrip { Font = Theme.Font(10f) };
            types.Items.Add("클릭", null, delegate { ChangeStep("클릭", -1); });
            types.Items.Add("단어 입력", null, delegate { ChangeStep("글자 입력", -1); });
            types.Items.Add("키 입력", null, delegate { ChangeStep("키 누르기", -1); });
            types.Items.Add("글자 보이면 클릭", null, delegate { ChangeStep("글자 보이면 클릭", -1); });
            types.Items.Add("그림 보이면 클릭", null, delegate { ChangeStep("그림 보이면 클릭", -1); });
            types.Items.Add(new ToolStripSeparator());
            types.Items.Add("기다리기", null, delegate { ChangeStep("기다리기", -1); });
            Disposed += delegate { types.Dispose(); };
            Button add = AddButton(actions, "＋ 동작 추가", null, FamilyKind.Primary);
            add.Click += delegate { types.Show(add, new Point(0, add.Height)); };
            tips.SetToolTip(add, "새 동작을 목록 맨 끝에 넣어요. 클릭·글자·키·글자/그림 보이면 클릭·기다리기 중에 골라요.");
            tips.SetToolTip(AddButton(actions, "고치기", EditSelected), "고른 동작 하나의 내용을 바꿔요. 목록에서 두 번 눌러도 돼요.");
            list.DoubleClick += delegate { EditSelected(); };
            tips.SetToolTip(AddButton(actions, "복제", delegate
            {
                int[] selected = Selection();
                for (int i = 0; i < selected.Length; i++) Steps.Insert(selected[i] + i + 1, Steps[selected[i] + i].Copy());
                RefreshList(selected.Select((index, i) => index + i + 1));
                // 8차 · 복제된 줄이 원래 줄 아래로 미끄러져 나와요(끄면 바로 생겨요)
                RowInFx.Play(list, "dupslide", selected.Select((index, i) => index + i + 1).ToArray(), selected.Select((index, i) => index + i).ToArray(), RowInFx.Mode.Below);
            }), "고른 동작을 똑같이 하나 더 만들어 바로 뒤에 넣어요.");
            Button up = AddButton(actions, "↑", delegate { MoveSteps(-1); }), downStep = AddButton(actions, "↓", delegate { MoveSteps(1); });
            up.AccessibleName = "위로"; downStep.AccessibleName = "아래로";
            tips.SetToolTip(up, "위로: 고른 동작을 한 칸 앞으로 옮겨요. 앞에 있을수록 먼저 실행돼요. (마우스로 끌어도 돼요)");
            tips.SetToolTip(downStep, "아래로: 고른 동작을 한 칸 뒤로 옮겨요.");
            tips.SetToolTip(AddButton(actions, "지우기", delegate
            {
                int[] selected = Selection();
                for (int i = selected.Length - 1; i >= 0; i--) Steps.RemoveAt(selected[i]);
                RefreshList(new int[0]);
            }, FamilyKind.Danger), "고른 동작을 지워요. 잘못 지웠으면 '되돌리기'(Ctrl+Z)를 눌러요.");
            undoButton = AddButton(actions, "되돌리기", Undo);
            tips.SetToolTip(undoButton, "방금 한 편집(지우기·옮기기·바꾸기)을 하나씩 취소해요. 단축키 Ctrl+Z. 창을 닫으면 쌓인 기록은 사라져요.");
            Button more = AddButton(actions, "⋯ 더보기", null);
            more.Click += delegate { More.Show(more, new Point(0, more.Height)); };
            tips.SetToolTip(more, "전체 선택 · 복사 · 붙여넣기 · 글 넣기 · 클릭 설정 · 시간 한꺼번에 · 단축키 바꾸기. 줄을 오른쪽 클릭해도 있어요.");

            // 12/13 동작 줄 오른쪽 클릭: 수정·삭제·복사·붙여넣기·단순 클릭으로 바꾸기
            var rowMenu = new ContextMenuStrip { Font = Theme.Font(10f) };
            var miEdit = MenuItem(rowMenu, "수정", EditSelected, "고른 동작 하나의 내용을 바꿔요. 두 번 눌러도 돼요.");
            var miDelete = MenuItem(rowMenu, "삭제", DeleteSteps, "고른 동작을 지워요. 먼저 한 번 물어보고, '되돌리기'(Ctrl+Z)로 살릴 수 있어요.");
            var miCopy = MenuItem(rowMenu, "복사", CopySteps, "고른 동작을 담아 둬요(Ctrl+C). 다른 매크로에도 붙여넣을 수 있어요.");
            var miPaste = MenuItem(rowMenu, "붙여넣기", PasteSteps, "담아 둔 동작을 고른 줄 뒤에 넣어요(Ctrl+V).");
            rowMenu.Items.Add(new ToolStripSeparator());
            var miClick = MenuItem(rowMenu, "단순 클릭으로 바꾸기", delegate { ToClicks(false); }, "'버튼 누름 + 뗌' 두 줄을 골라(한 줄만 골라도 돼요) 클릭 한 줄로 합쳐요. " + ClickMerge.Skip);
            var miClickAll = MenuItem(rowMenu, "전체를 단순 클릭으로 바꾸기", delegate { ToClicks(true); }, "이 매크로의 누름·뗌을 한 번에 클릭으로 합쳐요. " + ClickMerge.Skip);
            rowMenu.Opening += delegate
            {
                int[] sel = list.SelectedIndices.Cast<int>().ToArray();
                miEdit.Enabled = sel.Length == 1;
                miDelete.Enabled = miCopy.Enabled = sel.Length > 0;
                miPaste.Enabled = Copied.Count > 0;
                miClick.Enabled = sel.Length > 0 && ClickMerge.Find(Steps, sel).Count > 0;
                miClickAll.Enabled = ClickMerge.Find(Steps).Count > 0;
            };
            list.ContextMenuStrip = rowMenu;
            Disposed += delegate { rowMenu.Dispose(); };

            // 12/16 자주 안 쓰는 일은 ⋯ 더보기와 줄 오른쪽 클릭 메뉴에
            More.Font = Theme.Font(10f);
            AddSelectAll(More);
            SetKey(MenuItem(More, "동작 복사", CopySteps, "다른 매크로에 같은 동작을 넣고 싶을 때 써요. 줄을 고르고 누른 뒤, 이 창을 닫고 다른 매크로의 '매크로 편집'에서 '붙여넣기'를 눌러요."), "Ctrl+C");
            SetKey(MenuItem(More, "붙여넣기", PasteSteps, "'동작 복사'로 담아 둔 동작을 고른 줄 뒤에(안 골랐으면 맨 끝에) 넣어요. 척척을 끄면 담아 둔 것은 사라져요."), "Ctrl+V");
            AddExtraItems(More);
            SetKey(miCopy, "Ctrl+C"); SetKey(miPaste, "Ctrl+V");
            rowMenu.Items.Add(new ToolStripSeparator());
            AddSelectAll(rowMenu);
            AddExtraItems(rowMenu);
            Disposed += delegate { More.Dispose(); };

            // 12/7 ② 고른 동작의 시간·횟수를 표에서 바로 고쳐요(여러 개를 골랐으면 모두에게)
            var quick = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, WrapContents = false, Padding = new Padding(0, 8, 0, 0) };
            quick.Controls.Add(new Label { Text = "고른 줄", AutoSize = true, ForeColor = Theme.Sub, Margin = new Padding(0, 8, 6, 0) });
            quickWait = new NumericUpDown { Maximum = int.MaxValue / 2, Width = 90, AccessibleName = "고른 동작의 시간 (ms)", Enabled = false };
            quick.Controls.Add(quickWait);
            quick.Controls.Add(new Label { Text = "ms", AutoSize = true, ForeColor = Theme.Sub, Margin = new Padding(2, 8, 6, 0) });
            quickWaitApply = AddButton(quick, "시간 적용", delegate
            {
                int[] sel = Selection(); if (sel.Length == 0) return;
                SetDelay((int)quickWait.Value, false, sel);
            });
            quickRepeat = new NumericUpDown { Minimum = 1, Maximum = MacroStep.MaxRepeat, Width = 70, AccessibleName = "고른 동작을 연달아 할 횟수", Enabled = false };
            quickRepeat.Margin = new Padding(12, 3, 3, 3);
            quick.Controls.Add(quickRepeat);
            quick.Controls.Add(new Label { Text = "번", AutoSize = true, ForeColor = Theme.Sub, Margin = new Padding(2, 8, 6, 0) });
            quickRepeatApply = AddButton(quick, "횟수 적용", delegate
            {
                int[] sel = Selection(); if (sel.Length == 0) return;
                int skipped = 0;
                foreach (int i in sel) { if (Steps[i].CanRepeat) Steps[i].Repeat = (int)quickRepeat.Value; else skipped++; }
                RefreshList(sel);
                BraceFx.Play(list, sel.Where(i => Steps[i].CanRepeat).ToArray(), (int)quickRepeat.Value);   // 9차 · 반복 묶음 괄호
                if (skipped > 0) Toast.Show("마우스를 누르고 떼는 동작은 횟수를 못 바꿔요. (" + skipped + "개는 그대로 뒀어요)");
            });
            quickWaitApply.Enabled = quickRepeatApply.Enabled = false;
            quickWait.TextChanged += delegate { if (!settingQuick) { waitTyped = true; typedRows = list.SelectedIndices.Cast<int>().ToArray(); } };
            quickRepeat.TextChanged += delegate { if (!settingQuick) { repeatTyped = true; typedRows = list.SelectedIndices.Cast<int>().ToArray(); } };
            foreach (NumericUpDown box in new[] { quickWait, quickRepeat })
            {
                box.Leave += delegate { FlushQuick(); };
                box.KeyDown += delegate(object sender, KeyEventArgs e) { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; FlushQuick(); } };
            }
            tips.SetToolTip(quickWait, "고른 동작을 하기 전에 기다릴 시간이에요. 1000이 1초예요. '기다리기' 동작은 기다릴 시간 자체예요.\n숫자를 적고 다른 곳을 누르거나 [저장]하면 고른 동작에 바로 들어가요.");
            tips.SetToolTip(quickWaitApply, "위 시간을 고른 동작 모두에 넣어요.");
            tips.SetToolTip(quickRepeat, "고른 동작을 연달아 몇 번 할지 정해요. 1이면 한 번이에요. 클릭·글자 입력·키·기다리기·글자/그림 찾기에만 써요.");
            tips.SetToolTip(quickRepeatApply, "위 횟수를 고른 동작에 넣어요. 같은 일을 여러 번 할 때 동작을 복사하지 않아도 돼요.");
            list.SelectedIndexChanged += delegate { SyncQuick(); };

            var footer = new FamilyFoot();
            Button cancel = footer.Add("취소", FamilyKind.Normal, delegate { DialogResult = DialogResult.Cancel; });
            CancelButton = cancel;
            Button save = footer.Add("저장", FamilyKind.Primary, null);
            save.DialogResult = DialogResult.OK;
            save.Click += delegate { FlushQuick(); };
            // 12/3 묶음3: 설정 > 매크로에 있던 두 단축키. 바꾸기는 ⋯ 더보기에, 지금 키는 아래 줄 왼쪽에
            footer.Controls.Remove(footer.Status);
            keysNow.ForeColor = Theme.Sub; keysNow.Font = Theme.Font(9f);
            footer.Controls.Add(keysNow); keysNow.BringToFront();
            RefreshKeys();
            stepsCard = new FamilyCard("동작 목록") { Dock = DockStyle.Fill };
            stepsCard.Controls.Add(list); stepsCard.Controls.Add(quick); stepsCard.Controls.Add(actions);
            list.BringToFront();
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 10) };
            body.Controls.Add(stepsCard);
            body.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            body.Controls.Add(startCard);
            Controls.Add(body); Controls.Add(footer);
            Controls.Add(new FamilyHead("매크로 고치기 · " + (string.IsNullOrWhiteSpace(macro.Name) ? "매크로 " + Slots.Nums[slot] : macro.Name),
                "동작을 순서대로 쌓아요. 줄을 오른쪽 클릭하면 더 많은 일을 할 수 있어요."));
            KeyPreview = true;
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.Control && e.KeyCode == Keys.Z && !(ActiveControl is TextBoxBase) && !(ActiveControl is NumericUpDown)) { e.SuppressKeyPress = true; Undo(); }
                else if (e.Control && e.KeyCode == Keys.C && ActiveControl == list) { e.SuppressKeyPress = true; CopySteps(); }
                else if (e.Control && e.KeyCode == Keys.V && ActiveControl == list) { e.SuppressKeyPress = true; PasteSteps(); }
                else if (e.Control && e.KeyCode == Keys.A && ActiveControl == list) { e.SuppressKeyPress = true; SelectAllSteps(); }
            };
            BackColor = Theme.Back;
            ForeColor = Theme.Ink;
            RefreshList(new int[0]);
            tips.SetToolTip(save, "바꾼 내용을 남기고 창을 닫아요.");
            tips.SetToolTip(cancel, "바꾼 것을 버리고 닫아요.");
            foreach (string id in new[] { "macro_next", "mouse_coords" }) Draft.Default("단축키." + id, Hotkeys.ById(id).Default);
            opened = State();
            SaveAsk.Attach(this, cancel, delegate { return State() != opened || Draft.Dirty; },
                delegate { DialogResult = DialogResult.OK; return true; }, delegate { Draft.Undo(); });
        }

        void ChangeKey(string id)
        {
            if (ChangeShortcut != null) ChangeShortcut(Hotkeys.ById(id));
            RefreshKeys();
        }

        void RefreshKeys()
        {
            keysNow.Text = "다음 단계 " + Hotkeys.Show(Hotkeys.ById("macro_next")) + " · 좌표 " + Hotkeys.Show(Hotkeys.ById("mouse_coords"));
        }

        void SelectAllSteps()
        {
            foreach (ListViewItem item in list.Items) item.Selected = true;
            list.Focus();
        }

        static void SetKey(ToolStripMenuItem item, string key) { item.ShortcutKeyDisplayString = key; }

        void AddSelectAll(ContextMenuStrip menu) { SetKey(MenuItem(menu, "전체 선택", SelectAllSteps, "모든 동작 줄을 골라요."), "Ctrl+A"); }

        // ⋯ 더보기와 줄 오른쪽 클릭 메뉴에 똑같이 넣는 것
        void AddExtraItems(ContextMenuStrip menu)
        {
            menu.Items.Add(new ToolStripSeparator());
            // 9차 · 단계 끄기: 지우지 않고 잠깐 빼요(줄이 흐려지고 가운데 줄이 그어져요 · 재생 때 건너뛰어요)
            var off = MenuItem(menu, "이 단계 끄기", ToggleOff, "고른 동작을 지우지 않고 잠깐 빼요. 목록에서 회색 줄 그은 글씨로 보이고, 재생할 때 건너뛰어요. 다시 누르면 켜져요(Ctrl+Z로 되돌릴 수도 있어요).");
            menu.Opening += delegate { off.Text = AllOff() ? "이 단계 켜기" : "이 단계 끄기"; off.Enabled = list.SelectedIndices.Count > 0; };
            MenuItem(menu, "글 넣기 (앞 · 뒤 · 끝)…", ShowInsertText, "적은 글을 고른 동작 앞이나 뒤, 또는 맨 끝에 '글자 입력'으로 넣어요.");
            var click = new ToolStripMenuItem("클릭 설정") { ToolTipText = "화면을 눌러 클릭할 자리를 정해 맨 끝에 넣어요." };
            string[] clickNames = { "왼쪽 클릭", "오른쪽 클릭", "왼쪽 더블클릭", "오른쪽 더블클릭" };
            string[] clickActions = { "lclick", "rclick", "double", "rdouble" };
            for (int i = 0; i < clickNames.Length; i++)
            {
                string action = clickActions[i];
                click.DropDownItems.Add(clickNames[i], null, delegate { CaptureClick(action); });
            }
            menu.Items.Add(click);
            MenuItem(menu, "시간 한꺼번에 바꾸기…", ChangeTimes, "여러 동작의 기다리는 시간을 한꺼번에 바꿔요. (더하거나 빼기도 돼요)");
            menu.Items.Add(new ToolStripSeparator());
            MenuItem(menu, "다음 단계 단축키 바꾸기…", delegate { ChangeKey("macro_next"); }, "'한 단계씩 실행'에서 다음 동작으로 넘기는 키를 바꿔요.");
            MenuItem(menu, "마우스 좌표 단축키 바꾸기…", delegate { ChangeKey("mouse_coords"); }, "커서 위치 숫자를 복사하는 키를 바꿔요.");
        }

        // 9차 · 단계 끄기: 고른 줄이 모두 꺼져 있으면 켜고, 아니면 끔(끌 때만 줄이 흐려지며 가운데 줄이 그어져요)
        bool AllOff() { int[] sel = list.SelectedIndices.Cast<int>().ToArray(); return sel.Length > 0 && sel.All(i => i < Steps.Count && Steps[i].Off); }
        internal void ToggleOff()
        {
            FlushQuick();
            int[] sel = Selection(); if (sel.Length == 0) return;
            bool turnOff = !AllOff();
            foreach (int i in sel) Steps[i].Off = turnOff;
            RefreshList(sel);
            if (turnOff) StepOffFx.Play(list, sel[0]);
        }
        Font offFont;
        static string ActionText(MacroStep s) { return (s.Off ? "(끔) " : "") + s.DescribeAction(); }

        void ShowInsertText()
        {
            using (var f = new InsertTextForm(InsertText)) { Soft.Skin(f); f.ShowDialog(this); }
        }

        void EditSelected()
        {
            int[] selected = Selection();
            if (selected.Length == 1) ChangeStep(Steps[selected[0]].Kind, selected[0]);
            else if (selected.Length > 1) Toast.Show("고칠 동작을 하나만 골라 주세요.");
        }

        void ChangeStep(string kind, int index)
        {
            using (var editor = new MacroStepForm(kind, index < 0 ? null : Steps[index]))
            {
                if (editor.ShowDialog(this) != DialogResult.OK) return;
                if (index < 0)
                {
                    index = Steps.Count;
                    Steps.Add(editor.Step);
                    RefreshList(new[] { index });
                    // 8차 · 키 누르기·글자 입력 줄은 오른쪽에서 미끄러져 마지막 줄에 들어와요(끄면 바로 생겨요)
                    if (editor.Step.Kind == "키 누르기" || editor.Step.Kind == "글자 입력") RowInFx.Play(list, "keyslide", new[] { index }, null, RowInFx.Mode.Right);
                    return;
                }
                else Steps[index] = editor.Step;
                RefreshList(new[] { index });
            }
        }

        static void AddField(TableLayoutPanel grid, string label, Control field, int column, int row)
        {
            grid.Controls.Add(new Label { Text = label, AutoSize = true, ForeColor = Theme.Sub, Margin = new Padding(0, 8, 3, 3) }, column, row);
            field.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            grid.Controls.Add(field, column + 1, row);
        }

        static Button AddButton(FlowLayoutPanel row, string text, Action click, FamilyKind kind = FamilyKind.Normal)
        {
            var b = new FamilyButton(text, kind);
            if (click != null) b.Click += delegate { click(); };
            row.Controls.Add(b);
            return b;
        }

        int[] Selection()
        {
            int[] selected = list.SelectedIndices.Cast<int>().ToArray();
            if (selected.Length == 0) Toast.Show("동작을 먼저 골라 주세요.");
            return selected;
        }

        // 목록이 바뀌었으면 바뀌기 전 모양을 되돌리기 칸에 쌓아요
        void Track()
        {
            string sig = string.Join("\n", Steps.Select(s => s.Save()).ToArray());
            if (knownSig != null && sig != knownSig)
            {
                undo.Add(known);
                if (undo.Count > 50) undo.RemoveAt(0);
            }
            known = Steps.Select(s => s.Copy()).ToList();
            knownSig = sig;
            ShowCount();
        }

        // 카드 오른쪽: 동작 수와 기다리는 시간 합(실행 속도에 따라 달라 '약')
        void ShowCount()
        {
            long ms = Steps.Sum(s => (long)s.Wait * (s.CanRepeat ? s.Repeat : 1));
            stepsCard.Info.Text = Steps.Count + "개 · 기다림 약 " + (ms / 1000.0).ToString("0.#", CultureInfo.InvariantCulture) + "초";
        }

        void Undo()
        {
            if (undo.Count == 0) { Toast.Show("되돌릴 편집이 없어요."); return; }
            List<MacroStep> before = undo[undo.Count - 1];
            undo.RemoveAt(undo.Count - 1);
            Steps.Clear();
            Steps.AddRange(before.Select(s => s.Copy()));
            known = before.Select(s => s.Copy()).ToList();
            knownSig = string.Join("\n", Steps.Select(s => s.Save()).ToArray());
            RefreshList(new int[0]);
            ShowCount();
        }

        // 12/9 적어 둔 시간·횟수를 적을 때 골라 둔 동작에 넣어요('고른 동작' 칸)
        void FlushQuick()
        {
            if (settingQuick || (!waitTyped && !repeatTyped)) return;
            decimal wait = 0, times = 0;   // 숫자 칸과 같은 규칙으로 읽어요(1,000 처럼 적어도 같은 값)
            bool hasWait = waitTyped && decimal.TryParse(quickWait.Text, out wait);
            bool hasTimes = repeatTyped && decimal.TryParse(quickRepeat.Text, out times);
            waitTyped = repeatTyped = false;
            foreach (int i in typedRows)
            {
                if (i >= Steps.Count || i >= list.Items.Count) continue;
                if (hasWait)
                {
                    Steps[i].Wait = (int)Math.Round(Math.Max(0, Math.Min(quickWait.Maximum, wait)), MidpointRounding.AwayFromZero);
                    list.Items[i].SubItems[2].Text = ActionText(Steps[i]);   // '기다리기' 줄은 설명에도 시간이 있어요
                    list.Items[i].SubItems[3].Text = Steps[i].Wait.ToString();
                }
                if (hasTimes && Steps[i].CanRepeat)
                {
                    Steps[i].Repeat = (int)Math.Round(Math.Max(1, Math.Min(MacroStep.MaxRepeat, times)), MidpointRounding.AwayFromZero);
                    list.Items[i].SubItems[4].Text = Steps[i].Repeat.ToString();
                }
            }
            SettleQuick();
            Track();
            if (undoButton != null) undoButton.Enabled = undo.Count > 0;
        }

        // 숫자 칸이 '치는 중' 상태면 다음에 넣는 값을 옛 글로 덮어써서, 먼저 확정해 둬요(Value 를 읽으면 확정)
        void SettleQuick()
        {
            settingQuick = true;
            try { decimal settled = quickWait.Value + quickRepeat.Value; }
            finally { settingQuick = false; }
        }

        // 고른 동작의 시간·횟수를 아래 칸에 보여줘요
        void SyncQuick()
        {
            FlushQuick();
            int[] sel = list.SelectedIndices.Cast<int>().ToArray();
            bool any = sel.Length > 0;
            quickWait.Enabled = quickWaitApply.Enabled = any;
            quickRepeat.Enabled = quickRepeatApply.Enabled = any && sel.Any(i => Steps[i].CanRepeat);
            if (!any) return;
            SettleQuick();
            settingQuick = true;
            quickWait.Value = Math.Max(0, Math.Min(quickWait.Maximum, Steps[sel[0]].Wait));
            MacroStep r = sel.Select(i => Steps[i]).FirstOrDefault(s => s.CanRepeat);
            quickRepeat.Value = r == null ? 1 : Math.Max(1, Math.Min(MacroStep.MaxRepeat, r.Repeat));
            settingQuick = false;
        }

        void RefreshList(IEnumerable<int> selection)
        {
            waitTyped = repeatTyped = false;   // 목록이 새로 짜이면 자리 번호가 달라져요(넣을 건 그 전에 이미 들어갔어요)
            Track();
            if (undoButton != null) undoButton.Enabled = undo.Count > 0;
            list.BeginUpdate();
            list.Items.Clear();
            for (int i = 0; i < Steps.Count; i++)
            {
                MacroStep step = Steps[i];
                var item = new ListViewItem(new string[] {
                    (i + 1).ToString(), step.Kind,
                    ActionText(step), step.Wait.ToString(), step.CanRepeat ? step.Repeat.ToString() : "-"
                });
                if (step.Off)   // 9차 · 꺼 둔 단계: 회색 + 줄 그은 글씨(어느 화면 스킨에서도 읽히는 회색)
                {
                    if (offFont == null) offFont = new Font(list.Font, FontStyle.Strikeout);
                    item.ForeColor = Theme.Readable(Theme.Sub, 4.6, list.BackColor); item.Font = offFont;
                }
                list.Items.Add(item);
            }
            int first = -1;
            foreach (int i in selection)
            {
                list.Items[i].Selected = true;
                if (first < 0) first = i;
            }
            list.EndUpdate();
            if (first >= 0) list.EnsureVisible(first);
        }

        // Details 보기에서는 기본 InsertionMark가 표시되지 않아요.
        sealed class StepList : ListView
        {
            int dropY = -1;
            public void ShowDropLine(int y)
            {
                if (dropY == y) return;
                dropY = y;
                Invalidate();
            }

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg != 0x000F || dropY < 0) return; // WM_PAINT
                using (Graphics graphics = CreateGraphics())
                using (var pen = new Pen(Theme.Accent, 2))
                    graphics.DrawLine(pen, 1, dropY, ClientSize.Width - 2, dropY);
            }
        }

        void UpdateDropLine(object sender, DragEventArgs e)
        {
            e.Effect = DragDropEffects.None;
            dropBoundary = -1;
            Point point = list.PointToClient(new Point(e.X, e.Y));
            if (dragRow < 0 || !list.ClientRectangle.Contains(point) || list.TopItem == null)
            {
                list.ShowDropLine(-1);
                RowGapFx.Hide();
                return;
            }

            int top = list.TopItem.Index;
            Rectangle bounds = list.Items[top].Bounds;
            if (point.Y < bounds.Top + 5 && top > 0) list.Items[top - 1].EnsureVisible();
            int index = list.TopItem.Index;
            for (; index < list.Items.Count - 1; index++)
            {
                bounds = list.Items[index].Bounds;
                if (point.Y < bounds.Bottom || bounds.Bottom >= list.ClientSize.Height) break;
            }
            bounds = list.Items[index].Bounds;
            if (point.Y >= list.ClientSize.Height - 8 && index + 1 < list.Items.Count)
            {
                list.Items[index + 1].EnsureVisible();
                bounds = list.Items[index].Bounds;
            }
            bool after = point.Y >= bounds.Top + bounds.Height / 2;
            dropBoundary = index + (after ? 1 : 0);
            list.ShowDropLine(Math.Min(list.ClientSize.Height - 1, after ? bounds.Bottom : bounds.Top));
            e.Effect = DragDropEffects.Move;
            // 9차 · 순서 바꾸기 비켜섬: 놓으면 줄이 실제로 움직이는 자리에서만, 놓을 자리 아래 줄들이 비켜서 틈을 열어요
            if ((dropBoundary > dragRow ? dropBoundary - 1 : dropBoundary) != dragRow) RowGapFx.Show(list, dropBoundary); else RowGapFx.Hide();
        }

        static ToolStripMenuItem MenuItem(ContextMenuStrip menu, string text, Action click, string tip)
        {
            var item = new ToolStripMenuItem(text, null, delegate { click(); }) { ToolTipText = tip };
            menu.Items.Add(item);
            return item;
        }

        void DeleteSteps()
        {
            FlushQuick();
            int[] selected = Selection();
            if (selected.Length == 0) return;
            if (SkinBox.Show(this, "고른 동작 " + selected.Length + "개를 지울까요?", "척척 도우미", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            for (int i = selected.Length - 1; i >= 0; i--) Steps.RemoveAt(selected[i]);
            RefreshList(new int[0]);
        }

        // 누름·뗌 → 클릭. '되돌리기'(Ctrl+Z)로 살릴 수 있고, [저장]해야 남아요
        void ToClicks(bool all)
        {
            FlushQuick();
            int[] sel = list.SelectedIndices.Cast<int>().ToArray();
            List<int> pairs = ClickMerge.Find(Steps, all ? null : sel);
            if (pairs.Count == 0) { Toast.Show("바꿀 수 있는 누름·뗌 짝이 없어요. " + ClickMerge.Skip); return; }
            if (SkinBox.Show(this, ClickMerge.Ask(pairs.Count), "척척 도우미", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            var made = new List<int>();
            List<MacroStep> result = ClickMerge.Apply(Steps, pairs, made);
            Steps.Clear();
            Steps.AddRange(result);
            RefreshList(made);
        }

        void CopySteps()
        {
            FlushQuick();
            int[] selected = Selection();
            if (selected.Length == 0) return;
            Copied.Clear();
            Copied.AddRange(selected.Select(i => Steps[i].Copy()));
            Toast.Show("동작 " + Copied.Count + "개를 복사했어요.\n다른 매크로의 '매크로 편집'에서 '⋯ 더보기 > 붙여넣기'(Ctrl+V)를 누르면 들어가요.");
        }

        void PasteSteps()
        {
            FlushQuick();
            if (Copied.Count == 0) { Toast.Show("붙여넣을 동작이 없어요. 먼저 줄을 고르고 '⋯ 더보기 > 동작 복사'(Ctrl+C)를 눌러 주세요."); return; }
            int[] selected = list.SelectedIndices.Cast<int>().ToArray();
            int at = selected.Length > 0 ? selected.Max() + 1 : Steps.Count;
            Steps.InsertRange(at, Copied.Select(s => s.Copy()));
            RefreshList(Enumerable.Range(at, Copied.Count).ToArray());
        }

        void MoveRow(int from, int boundary)
        {
            int to = boundary > from ? boundary - 1 : boundary;
            if (from == to) return;
            MacroStep[] before = Steps.Count <= 600 && Fx.On("rows") ? Steps.ToArray() : null;   // 줄이 너무 많으면 효과 없이 바로
            MacroStep step = Steps[from];
            Steps.RemoveAt(from);
            Steps.Insert(to, step);
            RefreshList(new[] { to });
            if (before != null) RowSwapFx.Play(list, OldIndexes(before));   // 옮긴 줄과 밀린 줄이 자리를 바꾸며 미끄러짐
        }

        // 새 번호마다 그 동작이 옮기기 전에 있던 번호(같은 동작 개체로 찾아요)
        int[] OldIndexes(MacroStep[] before)
        {
            var map = new int[Steps.Count];
            for (int i = 0; i < map.Length; i++) { map[i] = -1; for (int o = 0; o < before.Length; o++) if (object.ReferenceEquals(before[o], Steps[i])) { map[i] = o; break; } }
            return map;
        }

        void MoveSteps(int direction)
        {
            int[] selected = Selection();
            MacroStep[] before = Steps.Count <= 600 && Fx.On("rows") ? Steps.ToArray() : null;   // 줄이 너무 많으면 효과 없이 바로
            if (direction > 0) Array.Reverse(selected);
            var occupied = new HashSet<int>(selected);
            foreach (int i in selected)
            {
                int next = i + direction;
                if (next < 0 || next >= Steps.Count || occupied.Contains(next)) continue;
                MacroStep other = Steps[next];
                Steps[next] = Steps[i];
                Steps[i] = other;
                occupied.Remove(i);
                occupied.Add(next);
            }
            RefreshList(occupied.OrderBy(i => i));
            if (before != null) RowSwapFx.Play(list, OldIndexes(before));
        }

        void CaptureClick(string action)
        {
            Point? point = MacroClickCapture.Pick(this);
            if (!point.HasValue) return;
            AddCapturedClick(action, point.Value);
        }

        void AddCapturedClick(string action, Point point)
        {
            Steps.Add(new MacroStep { Act = action, X = point.X, Y = point.Y });
            RefreshList(new[] { Steps.Count - 1 });
        }

        void ChangeTimes()
        {
            if (Steps.Count == 0) { Toast.Show("시간을 바꿀 동작이 없어요."); return; }
            int[] selected = list.SelectedIndices.Cast<int>().ToArray();
            using (var dialog = new MacroTimeForm(selected.Length > 0))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                SetDelay(dialog.Delay, dialog.Relative, dialog.All ? Enumerable.Range(0, Steps.Count).ToArray() : selected);
            }
        }

        void SetDelay(int delay, bool relative, int[] indexes)
        {
            foreach (int i in indexes)
                Steps[i].Wait = relative ? (int)Math.Max(0, Math.Min(int.MaxValue / 2, (long)Steps[i].Wait + delay)) : delay;
            RefreshList(indexes);
        }

        void InsertText(string text, int position)
        {
            if (string.IsNullOrEmpty(text)) { Toast.Show("넣을 글을 적어 주세요."); return; }
            if (position == 0)
            {
                Steps.Add(new MacroStep { Text = text });
                RefreshList(new int[] { Steps.Count - 1 });
                RowInFx.Play(list, "keyslide", new[] { Steps.Count - 1 }, null, RowInFx.Mode.Right);   // 8차 · 새 글자 입력 줄이 오른쪽에서 미끄러져 들어와요
                return;
            }
            int[] selected = Selection();
            for (int i = 0; i < selected.Length; i++)
            {
                int index = selected[i] + i;
                Steps.Insert(position < 0 ? index : index + 1, new MacroStep { Text = text });
                selected[i] = position < 0 ? index + 1 : index;
            }
            RefreshList(selected);
        }
    }

    public sealed class MacroStepForm : Form
    {
        readonly NumericUpDown delay;
        internal WaitBar waitBar;                // 9차 · 대기 시간 막대
        internal BranchView branchView;          // 9차 · 조건 갈림길
        readonly TextBox value;
        readonly ComboBox button, position, source;
        readonly CheckBox doubleClick;
        readonly NumericUpDown wordSec;
        TextBox escBox;   // '키 누르기' 칸: Esc 도 넣을 수 있는 키라 창 닫기보다 먼저 받아요
        Label error;
        Point? target;
        // 12/7 ③ 그림 보이면 클릭
        ComboBox imgName, imgArea, imgMiss;
        NumericUpDown imgAcc, imgSec;
        PictureBox imgThumb;
        Label imgResult;
        string areaText = "front";
        ComboBox wordArea;
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 25000, InitialDelay = 350 };
        public MacroStep Step { get; private set; }

        // 이 앱의 창을 잠깐 투명하게 해서(화면 찍기·찾아보기에 안 비치게) 일을 시키고 되돌려요
        static T WhileHidden<T>(Func<T> job)
        {
            var hidden = new List<Form>();
            foreach (Form f in Application.OpenForms) if (f.Visible && f.Opacity > 0) { hidden.Add(f); f.Opacity = 0; }
            try { Application.DoEvents(); Thread.Sleep(220); return job(); }
            finally { foreach (Form f in hidden) { try { f.Opacity = 1; } catch { } } }
        }

        void BuildImagePart(FlowLayoutPanel fields)
        {
            fields.Controls.Add(new Label { AutoSize = true, Text = "화면에서 이 그림이 보이면 그 자리를 클릭해요 (예: 확인 버튼 모양)" });
            var pickRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            imgName = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, AccessibleName = "찾을 그림" };
            foreach (string n in ImageFind.Names()) imgName.Items.Add(n);
            if (Step.Act == "img" && !string.IsNullOrEmpty(Step.Word))
            {
                if (!imgName.Items.Contains(Step.Word)) imgName.Items.Add(Step.Word);
                imgName.SelectedItem = Step.Word;
            }
            else if (imgName.Items.Count > 0) imgName.SelectedIndex = 0;
            imgThumb = new PictureBox { Width = 64, Height = 40, SizeMode = PictureBoxSizeMode.Zoom, BorderStyle = BorderStyle.FixedSingle };
            Button shoot = new Button { Text = "화면에서 새로 찍기", AutoSize = true };
            shoot.Click += delegate
            {
                Bitmap crop = null;
                Rectangle got = WhileHidden<Rectangle>(delegate { return RegionPickForm.Pick(null, "찾을 그림을 끌어서 고르세요 (버튼·아이콘만 작게) · Esc 취소", out crop); });
                if (got.IsEmpty || crop == null) return;
                string why;
                using (crop)
                {
                    string saved = ImageFind.Save(crop, "그림_" + DateTime.Now.ToString("MMdd_HHmmss"), out why);
                    if (saved == null) { error.Text = why; return; }
                    error.Text = "";
                    if (!imgName.Items.Contains(saved)) imgName.Items.Add(saved);
                    imgName.SelectedItem = saved;
                }
                TryImage("등록했어요. ");   // 12/9 등록하자마자 그 자리와 점수를 보여 줘요
            };
            pickRow.Controls.Add(imgName); pickRow.Controls.Add(shoot);
            fields.Controls.Add(pickRow);
            fields.Controls.Add(imgThumb);
            imgName.SelectedIndexChanged += delegate
            {
                Image old = imgThumb.Image; imgThumb.Image = null; if (old != null) old.Dispose();
                if (imgName.SelectedItem != null) imgThumb.Image = ImageFind.LoadBitmap((string)imgName.SelectedItem);
            };
            Disposed += delegate { if (imgThumb.Image != null) imgThumb.Image.Dispose(); tips.Dispose(); };
            if (imgName.SelectedItem != null) imgThumb.Image = ImageFind.LoadBitmap((string)imgName.SelectedItem);

            var accRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            imgAcc = new NumericUpDown { Minimum = 70, Maximum = 99, Width = 60, Value = Step.Act == "img" ? Math.Max(70, Math.Min(99, Step.Acc)) : 90, AccessibleName = "닮은 정도 기준 (%)" };
            accRow.Controls.Add(new Label { Text = "닮은 정도 기준 (%)", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            accRow.Controls.Add(imgAcc);
            fields.Controls.Add(accRow);
            tips.SetToolTip(imgName, "화면에서 찾을 그림이에요. 옆 '화면에서 새로 찍기'로 새로 만들 수 있어요. 작고 특징이 뚜렷한 그림(버튼 모양)일수록 잘 찾아요.");
            tips.SetToolTip(imgAcc, "높을수록 똑같은 모양만 찾아요(엉뚱한 곳을 누를 일이 줄어요). 낮추면 조금 달라진 그림도 찾지만 틀릴 수 있어요. 처음엔 90을 권해요.");

            var areaRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            imgArea = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, AccessibleName = "찾는 범위" };
            imgArea.Items.AddRange(new object[] { "맨 앞 창 안에서", "화면 전체에서", "내가 고른 영역에서" });
            areaText = Step.Act == "img" && !string.IsNullOrEmpty(Step.Area) ? Step.Area : "front";
            imgArea.SelectedIndex = areaText == "screen" ? 1 : areaText.StartsWith("r:") ? 2 : 0;
            Button pickArea = new Button { Text = "영역 고르기", AutoSize = true };
            pickArea.Click += delegate { PickArea(imgArea, 2); };
            imgArea.SelectedIndexChanged += delegate
            {
                if (imgArea.SelectedIndex == 0) areaText = "front"; else if (imgArea.SelectedIndex == 1) areaText = "screen";
                else if (!areaText.StartsWith("r:")) areaText = "";
            };
            areaRow.Controls.Add(new Label { Text = "찾는 범위", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            areaRow.Controls.Add(imgArea); areaRow.Controls.Add(pickArea);
            fields.Controls.Add(areaRow);
            tips.SetToolTip(imgArea, "좁게 정할수록 빠르고 CPU를 덜 써요. '맨 앞 창'은 실행할 때 맨 앞에 있는 창 안만 봐요.");
            tips.SetToolTip(pickArea, "화면을 얼려 놓고 찾을 범위를 끌어서 골라요.");
            tips.SetToolTip(shoot, "화면이 잠깐 멈추면 찾을 버튼·아이콘을 작게 끌어서 골라요. 글자나 모양이 들어 있어야 해요.");

            var secRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            imgSec = new NumericUpDown { Minimum = 0, Maximum = 600, Width = 70, Value = Step.Act == "img" ? Math.Max(0, Math.Min(600, Step.Data)) : 10, AccessibleName = "최대 기다릴 초" };
            secRow.Controls.Add(new Label { Text = "최대 기다릴 초 (0 = 지금 한 번만 보기)", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            secRow.Controls.Add(imgSec);
            fields.Controls.Add(secRow);
            tips.SetToolTip(imgSec, "그림이 나타날 때까지 이 시간만큼 기다려요. 0이면 기다리지 않고 한 번만 보고 넘어가요. 매크로 속도를 바꿔도 이 시간은 그대로예요.");

            var missRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            imgMiss = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 230, AccessibleName = "못 찾으면" };
            imgMiss.Items.AddRange(new object[] { "건너뛰고 다음 동작으로", "매크로를 멈추기" });
            imgMiss.SelectedIndex = Step.Act == "img" && Step.Miss == 1 ? 1 : 0;
            missRow.Controls.Add(new Label { Text = "끝내 못 찾으면", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            missRow.Controls.Add(imgMiss);
            fields.Controls.Add(missRow);
            tips.SetToolTip(imgMiss, "정해 둔 시간 안에 그림이 안 나타났을 때 어떻게 할지예요. 중요한 단계면 '멈추기'를 권해요.");
            // 9차 · 조건 갈림길: 보이면 / 안 보이면 두 갈래 선(못 찾으면 설정을 바꾸면 다시 그어져요)
            branchView = new BranchView(delegate { return "이 그림이 화면에 보이나요?"; }, delegate { return imgMiss.SelectedIndex == 1 ? "매크로 멈춤" : "다음 동작"; });
            tips.SetToolTip(branchView, "언제: 그림을 못 찾았을 때 어떻게 되는지 확인할 때. 어떻게: 실행하면 그림이 보일 때와 안 보일 때 어디로 가는지 두 갈래로 보여 줘요. '끝내 못 찾으면'을 바꾸면 선이 다시 그어져요.");
            fields.Controls.Add(branchView);
            imgMiss.SelectedIndexChanged += delegate { branchView.Replay(); };
            Shown += delegate { branchView.Replay(); };

            Button now = new Button { Text = "지금 찾아보기", AutoSize = true };
            imgResult = new Label { AutoSize = true, MaximumSize = new Size(350, 0), ForeColor = Theme.Sub };
            now.Click += delegate { TryImage(""); };
            fields.Controls.Add(now);
            fields.Controls.Add(imgResult);
            tips.SetToolTip(now, "지금 화면에서 이 그림이 찾아지는지 한 번 확인해요. 찾으면 그 자리를 빨간 테두리와 점수로 보여 주고, 못 찾으면 가장 닮은 곳(주황)과 까닭을 알려 줘요. 누르지는 않아요.");
            fields.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(350, 0), ForeColor = Theme.Sub,
                Text = "내 화면에 보이는 그림만 이 PC 안에서 비교해요(밖으로 안 보내요). 결제·로그인·약관·삭제·보안 창에서는 늘 안 눌러요." });
        }

        // 화면을 얼려 놓고 끌어서 고른 영역을 areaText 에 담고, 고르기 상자의 at 번째를 골라 크기를 보여 줘요(그림·글자 공용)
        void PickArea(ComboBox box, int at)
        {
            Bitmap crop = null;
            Rectangle got = WhileHidden<Rectangle>(delegate { return RegionPickForm.Pick(null, "찾을 범위를 끌어서 고르세요 · Esc 취소", out crop); });
            if (crop != null) crop.Dispose();
            if (got.IsEmpty) return;
            areaText = ImageFind.RectText(got);
            box.SelectedIndex = at;
            box.Items[at] = PickedLabel(got);
            box.SelectedIndex = at;
        }
        static string PickedLabel(Rectangle r) { return "내가 고른 영역 (" + r.Width + "×" + r.Height + ")"; }

        void BuildWordArea(FlowLayoutPanel fields)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            wordArea = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 190, AccessibleName = "글자 찾는 범위" };
            wordArea.Items.AddRange(new object[] { "맨 앞 창 전체에서", "내가 고른 영역에서" });
            areaText = Step.Act == "word" && Step.Area != null && Step.Area.StartsWith("r:") ? Step.Area : "front";
            Rectangle had;
            if (areaText.StartsWith("r:") && ImageFind.TryRect(areaText.Substring(2), out had)) wordArea.Items[1] = PickedLabel(had);
            wordArea.SelectedIndex = areaText == "front" ? 0 : 1;
            wordArea.SelectedIndexChanged += delegate
            {
                if (wordArea.SelectedIndex == 0) areaText = "front"; else if (!areaText.StartsWith("r:")) areaText = "";
            };
            var pick = new Button { Text = "영역 고르기", AutoSize = true };
            pick.Click += delegate { PickArea(wordArea, 1); };
            row.Controls.Add(new Label { Text = "찾는 범위", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            row.Controls.Add(wordArea); row.Controls.Add(pick);
            fields.Controls.Add(row);
            fields.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(350, 0), ForeColor = Theme.Sub,
                Text = "같은 글자가 여러 곳에 있으면 [영역 고르기]로 누를 곳 둘레를 끌어 주세요. 그 안의 글자만 눌러요." });
            tips.SetToolTip(wordArea, "보통은 '맨 앞 창 전체'면 돼요. 영역은 실행할 때 맨 앞 창과 겹치는 부분만 봐요. 창 위치가 바뀌면 다시 골라 주세요.");
            tips.SetToolTip(pick, "화면을 얼려 놓고 찾을 범위를 끌어서 골라요. Esc 를 누르면 취소돼요.");
        }

        void TryImage(string before)
        {
            if (imgResult == null) return;
            if (imgName.SelectedItem == null) { imgResult.Text = "먼저 그림을 골라 주세요."; return; }
            string area = areaText == "front" ? "screen" : areaText;
            if (area.Length == 0) { imgResult.Text = "찾을 영역을 먼저 골라 주세요."; return; }
            Rectangle spot = Rectangle.Empty, other = Rectangle.Empty; string said = null; int score = 0, otherScore = 0;
            string pickedName = (string)imgName.SelectedItem; int acc = (int)imgAcc.Value;
            AutoPressSpot.Clear();
            WhileHidden<bool>(delegate { said = ImageFind.TryOnce(pickedName, acc, area, out spot, out score, out other, out otherScore); return true; });
            imgResult.Text = before + said + (areaText == "front" ? "\n(찾아보기는 이 창 뒤의 화면 전체에서 찾아요. 실행할 땐 그때 맨 앞 창 안만 봐요.)" : "");
            AutoPressSpot.Add(spot, AutoPressSpot.Red, "찾음 " + score + "%");
            AutoPressSpot.Add(other, AutoPressSpot.Orange, "닮음 " + otherScore + "%");
        }

        // 12/9 '글자 보이면 클릭'의 '지금 찾아보기': 이 창 뒤 화면 전체를 한 번 읽어 어디서 읽히는지 보여 줘요(누르지 않음)
        // 결과가 늘어 창이 길어지면 화면 안으로 올려요(아래 [확인] 단추가 안 잘리게)
        void KeepOnScreen()
        {
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            if (Visible && Bottom > wa.Bottom && Top > wa.Top) Top = Math.Max(wa.Top, wa.Bottom - Height);
        }

        // 👀 위치만 보기: 실행할 때와 똑같은 방법으로 찾아 누를 자리만 보여 줘요(누르지 않음)
        void LookWord(Label result)
        {
            string word = value.Text.Trim();
            if (word.Length == 0) { result.Text = "찾을 글자를 먼저 적어 주세요."; return; }
            Rectangle picked = Rectangle.Empty;
            if (areaText.Length == 0 || (areaText != "front" && !ImageFind.TryRect(areaText.Substring(2), out picked))) { result.Text = "찾을 영역을 먼저 골라 주세요."; return; }
            var spots = new List<Rectangle>(); string said = "", title = "";
            AutoPressSpot.Clear();
            WhileHidden<bool>(delegate
            {
                IntPtr behind = AutoPress.Behind(picked);
                title = AutoPress.TitleFor(behind);
                said = AutoPress.MacroWordRun(word, 1, delegate { return false; }, delegate { return false; }, areaText, delegate(Rectangle r) { spots.Add(r); }, true, delegate { return behind; });
                return true;
            });
            bool found = said.StartsWith("👀");
            foreach (Rectangle r in spots)
                if (found) AutoPressSpot.Press(r, word, 2500); else AutoPressSpot.Add(r, AutoPressSpot.Orange, "후보 · 안 누름");
            result.Text = (title.Length == 0 ? "" : "‘" + (title.Length > 24 ? title.Substring(0, 24) + "…" : title) + "’ 창에서: ") + said
                + (found ? "\n실행하면 빨간 테두리의 점 자리를 눌러요. 지금은 누르지 않았어요." : "\n지금은 누르지 않았어요.");
        }

        void TryWord(Label result, Label readTitle, TextBox readList)
        {
            readTitle.Visible = readList.Visible = false;
            string word = value.Text.Trim();
            if (word.Length == 0) { result.Text = "찾을 글자를 먼저 적어 주세요."; return; }
            Rectangle area = SystemInformation.VirtualScreen;
            Rectangle picked = Rectangle.Empty;   // 고른 영역(찍은 화면 안 좌표) · 없으면 전체
            if (areaText.Length == 0 || (areaText != "front" && !ImageFind.TryRect(areaText.Substring(2), out picked))) { result.Text = "찾을 영역을 먼저 골라 주세요."; return; }
            if (!picked.IsEmpty) picked.Offset(-area.X, -area.Y);
            string where = picked.IsEmpty ? "" : "고른 영역 안에서 ";
            List<KeyValuePair<RectangleF, string>> hits = null; AutoPressOcr.Page page = null; string problem = null;
            var seen = new List<AutoPressOcr.Page>();
            AutoPressSpot.Clear();
            WhileHidden<bool>(delegate
            {
                try
                {
                    using (Bitmap shot = ImageFind.Grab(area))
                    {
                        hits = AutoPressOcr.Find(shot, word, out page, picked, seen);
                        if (seen.Count == 1) seen.Add(AutoPressOcr.ReadBig(shot));   // 바로 찾았으면 목록용으로 한 번 더 읽어요
                    }
                }
                catch (Exception e) { problem = e.Message; }
                return true;
            });
            if (problem != null) { result.Text = "화면 글자를 읽지 못했어요: " + problem; return; }
            if (hits == null) { result.Text = "이 PC에 글자 읽기(한국어) 언어가 없어요. '그림 보이면 클릭'을 써 주세요."; return; }
            var lines = AutoPressOcr.ReadLines(seen.Where(p => p != null).ToList(), picked);
            readTitle.Text = "읽은 글자 " + lines.Count + "줄" + (picked.IsEmpty ? " (화면 전체)" : " (고른 영역)");
            readList.Text = lines.Count == 0 ? "(읽힌 글자가 없어요)" : string.Join("\r\n", lines.ToArray());
            readTitle.Visible = readList.Visible = true;
            Func<RectangleF, Rectangle> at = delegate(RectangleF b) { return new Rectangle(area.X + (int)b.X, area.Y + (int)b.Y, Math.Max(2, (int)b.Width), Math.Max(2, (int)b.Height)); };
            foreach (var h in hits.Take(5)) AutoPressSpot.Add(at(h.Key), AutoPressSpot.Red, "읽음 100%");
            if (hits.Count == 1) result.Text = "찾았어요! " + where + "빨간 테두리 자리에서 똑같이 읽혔어요(100%). 눌러 보지는 않았어요.";
            else if (hits.Count > 1) result.Text = "⚠ " + where + hits.Count + "곳에서 읽혀요(빨간 테두리). 실행할 때 맨 앞 창에 두 개 이상이면 안 눌러요. " + (picked.IsEmpty ? "[영역 고르기]로 좁히거나, " : "영역을 더 좁게 고르거나, ") + "더 긴 글자를 적거나 '그림 보이면 클릭'을 써 주세요.";
            else
            {
                string read; RectangleF box;
                int percent = AutoPressOcr.Closest(AutoPressOcr.Only(page, picked), word, out read, out box);
                if (percent >= 40) AutoPressSpot.Add(at(box), AutoPressSpot.Orange, "‘" + read + "’ " + percent + "%");
                result.Text = "못 찾았어요. " + (picked.IsEmpty ? "" : "(고른 영역 안만 봤어요) ") + (percent >= 40 ? "가장 비슷하게 읽힌 것은 ‘" + read + "’ " + percent + "%(주황 테두리)예요." : "비슷한 글자도 못 읽었어요.")
                    + "\n글자를 화면에 보이는 그대로 적었는지, 가려지지 않았는지 확인해 주세요. 작거나 색 위의 글자는 잘 안 읽혀요 → '그림 보이면 클릭'으로 다시 찍는 게 좋아요."
                    + "\n(실행할 땐 맨 앞 창의 단추 이름으로도 먼저 찾아요.)";
            }
        }

        public MacroStepForm(string kind, MacroStep original)
        {
            Text = kind == "글자 입력" ? "단어 입력" : kind == "키 누르기" ? "키 입력" : kind;
            Font = Theme.Font(10f);
            ForeColor = Theme.Ink;
            BackColor = Theme.Back;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MaximizeBox = MinimizeBox = false;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            AutoSize = true;
            Padding = new Padding(12);
            var fields = new FlowLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown,
                Dock = DockStyle.Fill, WrapContents = false, MinimumSize = new Size(360, 0)
            };

            Step = original == null ? new MacroStep() : original.Copy();
            switch (kind)
            {
                case "글자 입력":
                case "키 누르기":
                    value = new TextBox { Width = 350, AccessibleName = kind };
                    value.Text = kind == "글자 입력" ? (Step.Text ?? "") : Step.IsChord ? Step.DescribeAction() : "";
                    fields.Controls.Add(new Label { AutoSize = true, Text = kind == "글자 입력" ? "입력할 글" : "예: Enter, Ctrl+C, Tab, Esc" });
                    fields.Controls.Add(value);
                    if (kind == "키 누르기")
                    {
                        escBox = value;
                        fields.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(350, 0), ForeColor = Theme.Sub,
                            Text = "이 칸에서 Esc 키를 누르면 'Esc'가 적혀요. 한 번 더 누르면 창이 닫혀요. 실행 중 비상 멈춤은 그대로 키보드 Esc예요." });
                    }
                    if (kind == "글자 입력")
                    {
                        var book = new PhraseBook(); book.Load();
                        fields.Controls.Add(new Label { AutoSize = true, Text = "넣을 것" });
                        source = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 350, AccessibleName = "넣을 것" };
                        source.Items.Add("위 칸에 적은 글");
                        for (int i = 0; i < book.Items.Length; i++)
                        {
                            string t = (book.Items[i] ?? "").Replace("\r", "").Replace("\n", " ");
                            source.Items.Add("저장 문장 " + Slots.Name(i) + " · " + (t.Length == 0 ? "(비어 있음)" : t.Length > 22 ? t.Substring(0, 22) + "…" : t));
                        }
                        source.SelectedIndexChanged += delegate { value.Enabled = source.SelectedIndex == 0; };
                        source.SelectedIndex = Step.Phrase + 1;
                        fields.Controls.Add(source);
                        fields.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(350, 0), ForeColor = Theme.Sub,
                            Text = "저장 문장을 고르면 실행할 때 그 자리의 '지금' 글을 넣어요. 그 자리가 비어 있으면 매크로를 시작하지 않고 알려 줘요." });
                    }
                    break;
                case "클릭":
                case "더블클릭":
                    button = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, AccessibleName = "마우스 버튼" };
                    button.Items.AddRange(new[] { "왼쪽", "오른쪽" });
                    if (Step.Act == "mclick") button.Items.Add("가운데 (기존 동작)");
                    button.SelectedIndex = Step.IsRightClick ? 1 : Step.Act == "mclick" ? 2 : 0;
                    fields.Controls.Add(button);
                    doubleClick = new CheckBox { Text = "더블클릭", AutoSize = true, Checked = kind == "더블클릭" };
                    fields.Controls.Add(doubleClick);
                    position = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200, AccessibleName = "클릭 위치" };
                    if (original != null && !original.AtCursor) target = new Point(original.X, original.Y);
                    position.Items.AddRange(new[] { "현재 커서 위치", TargetText() });
                    position.SelectedIndex = target.HasValue ? 1 : 0;
                    fields.Controls.Add(position);
                    var pick = new Button { Text = "클릭 설정", AutoSize = true };
                    pick.Click += delegate
                    {
                        Point? picked = MacroClickCapture.Pick(this);
                        if (!picked.HasValue) return;
                        target = picked;
                        position.Items[1] = TargetText();
                        position.SelectedIndex = 1;
                    };
                    fields.Controls.Add(pick);
                    break;
                case "기다리기":
                    Step.Act = "wait";
                    break;
                case "글자 보이면 클릭":
                    value = new TextBox { Width = 200, AccessibleName = "찾을 글자", Text = Step.Act == "word" ? (Step.Word ?? "") : "다음" };
                    fields.Controls.Add(new Label { AutoSize = true, Text = "화면에 이 글자가 보이면 클릭 (예: 다음, 확인)" });
                    fields.Controls.Add(value);
                    wordSec = new NumericUpDown { Minimum = 1, Maximum = 60, Width = 70, AccessibleName = "최대 기다릴 초", Value = Step.Act == "word" ? Math.Max(1, Math.Min(60, Step.Data)) : 10 };
                    var secRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
                    secRow.Controls.Add(new Label { Text = "최대 기다릴 초", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
                    secRow.Controls.Add(wordSec);
                    fields.Controls.Add(secRow);
                    BuildWordArea(fields);
                    // 9차 · 조건 갈림길: 글자가 보이면 클릭, 안 보이면 누르지 않고 다음 동작(글을 고치면 이름도 따라 바뀌어요)
                    branchView = new BranchView(delegate { return "글자 ‘" + value.Text.Trim() + "’ 이(가) 보이나요?"; }, delegate { return "그냥 다음 동작"; });
                    tips.SetToolTip(branchView, "언제: 글자가 안 보일 때 어떻게 되는지 확인할 때. 어떻게: 실행하면 글자가 보일 때와 안 보일 때 어디로 가는지 두 갈래로 보여 줘요. 글자를 못 찾으면 누르지 않고 다음 동작으로 넘어가요.");
                    fields.Controls.Add(branchView);
                    value.TextChanged += delegate { branchView.Invalidate(); };
                    Shown += delegate { branchView.Replay(); };
                    fields.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(350, 0), ForeColor = Theme.Sub,
                        Text = "맨 앞 창에서 글자를 찾아요(UI 이름 → 없으면 Windows 글자 인식, 밖으로 안 보내요). 안 보이거나 두 개 이상이면 누르지 않고 다음 동작으로 넘어가요. 결제·로그인·약관·삭제·보안 창과 글자는 늘 안 눌러요." });
                    fields.Controls.Add(new Label { AutoSize = true, MaximumSize = new Size(350, 0),
                        Text = "언제: 단추 자리가 바뀌어도 글자를 보고 누르고 싶을 때.\n쓰는 법: [지금 찾아보기]로 읽히는지 → [위치만 보기]로 누를 자리 확인 → [확인]. 실행하면 누를 자리를 빨간 테두리와 점으로 잠깐 보여 줘요." });
                    var tryWord = new Button { Text = "지금 찾아보기", AutoSize = true };
                    var lookWord = new Button { Text = "위치만 보기", AutoSize = true };
                    var wordResult = new Label { AutoSize = true, MaximumSize = new Size(350, 0), ForeColor = Theme.Sub, AccessibleName = "찾아보기 결과" };
                    var readTitle = new Label { AutoSize = true, Visible = false };
                    var readList = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Width = 350, Height = (int)(Font.GetHeight(DeviceDpi) * 4) + 8, Visible = false, AccessibleName = "읽은 글자" };
                    tryWord.Click += delegate { TryWord(wordResult, readTitle, readList); KeepOnScreen(); };
                    lookWord.Click += delegate { LookWord(wordResult); readTitle.Visible = readList.Visible = false; KeepOnScreen(); };
                    tips.SetToolTip(tryWord, "글자가 읽히는지 볼 때: 지금 화면 전체(또는 고른 영역)를 읽어 찾은 자리와 '읽은 글자' 목록을 보여 줘요. 누르지는 않아요.");
                    tips.SetToolTip(lookWord, "어디를 누를지 볼 때: 척척 바로 뒤에 있던 창에서 실행할 때와 똑같이 찾아 누를 자리만 보여 줘요. 누르지는 않아요.");
                    Disposed += delegate { tips.Dispose(); };
                    var tryRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
                    tryRow.Controls.Add(tryWord); tryRow.Controls.Add(lookWord);
                    fields.Controls.Add(tryRow);
                    fields.Controls.Add(wordResult);
                    fields.Controls.Add(readTitle);
                    fields.Controls.Add(readList);
                    break;
                case "그림 보이면 클릭":
                    error = new Label { AutoSize = true, ForeColor = Color.Firebrick };   // 아래에서 한 번 더 만들지 않게 먼저 만들어 둠
                    BuildImagePart(fields);
                    break;
                default:
                    fields.Controls.Add(new Label { Text = Step.DescribeAction(), AutoSize = true });
                    break;
            }

            delay = new NumericUpDown
            {
                Maximum = int.MaxValue / 2, Width = 130,
                Value = original == null && kind == "기다리기" ? 500 : Math.Max(0, Math.Min(int.MaxValue / 2, Step.Wait)),
                AccessibleName = "시간 (ms)"
            };
            var timing = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            timing.Controls.Add(new Label { Text = kind == "기다리기" ? "기다릴 시간 (ms)" : "동작 전 대기 (ms)", AutoSize = true, Margin = new Padding(3, 7, 3, 0) });
            timing.Controls.Add(delay);
            if (original != null || kind == "기다리기")
            {
                fields.Controls.Add(timing);
                // 9차 · 대기 시간 막대: 같은 값을 막대를 끌어서도 정해요(길이와 초 숫자가 같이 늘어요)
                waitBar = new WaitBar(delay);
                tips.SetToolTip(waitBar, "언제: 얼마나 기다릴지 눈으로 보고 정할 때. 어떻게: 막대를 끌면 0.1초 단위로 위 시간 칸이 바뀌어요(0~10초). 더 길게는 시간 칸에 직접 적으세요.");
                fields.Controls.Add(waitBar);
            }

            if (error == null) error = new Label { AutoSize = true, ForeColor = Color.Firebrick };
            fields.Controls.Add(error);
            var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var save = new Button { Text = "확인", AutoSize = true };
            save.Click += delegate { if (SaveStep(kind)) DialogResult = DialogResult.OK; };
            var cancel = new Button { Text = "취소", AutoSize = true, DialogResult = DialogResult.Cancel };
            buttons.Controls.AddRange(new[] { save, cancel });
            fields.Controls.Add(buttons);
            Controls.Add(fields);
            AcceptButton = save;
            CancelButton = cancel;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (escBox != null && (msg.HWnd == escBox.Handle || ActiveControl == escBox))
                if ((keyData & Keys.KeyCode) == Keys.Escape && !escBox.Text.TrimEnd().EndsWith("Esc", StringComparison.OrdinalIgnoreCase))
                {
                    uint mods = 0;
                    if ((keyData & Keys.Control) != 0) mods |= Native.MOD_CONTROL;
                    if ((keyData & Keys.Alt) != 0) mods |= Native.MOD_ALT;
                    if ((keyData & Keys.Shift) != 0) mods |= Native.MOD_SHIFT;
                    escBox.Text = Hotkeys.Format(mods, Keys.Escape).Replace("Escape", "Esc");
                    escBox.SelectionStart = escBox.Text.Length;
                    return true;
                }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        string TargetText()
        {
            return target.HasValue ? "찍은 위치 (" + target.Value.X + ", " + target.Value.Y + ")" : "찍은 위치";
        }

        bool SaveStep(string kind)
        {
            switch (kind)
            {
                case "글자 입력":
                    if (source.SelectedIndex > 0) { Step.Phrase = source.SelectedIndex - 1; Step.Text = ""; break; }
                    if (value.Text.Length == 0) { error.Text = "입력할 글을 적어 주세요."; return false; }
                    Step.Phrase = -1; Step.Text = value.Text;
                    break;
                case "키 누르기":
                    uint mods; Keys key;
                    if (!Hotkeys.Parse(value.Text, false, out mods, out key) || (int)key <= 0 || (int)key >= 255)
                    {
                        error.Text = "키를 확인해 주세요. 예: Ctrl+C";
                        return false;
                    }
                    Step.IsChord = true; Step.Modifiers = mods; Step.Vk = (int)key;
                    break;
                case "클릭":
                case "더블클릭":
                    if (position.SelectedIndex == 1 && !target.HasValue)
                    {
                        error.Text = "'클릭 설정'을 눌러 위치를 정해 주세요.";
                        return false;
                    }
                    Step.Act = doubleClick.Checked ? (button.SelectedIndex == 1 ? "rdouble" : "double") :
                        button.SelectedIndex == 1 ? "rclick" : button.SelectedIndex == 2 ? "mclick" : "lclick";
                    Step.AtCursor = position.SelectedIndex == 0;
                    if (target.HasValue) { Step.X = target.Value.X; Step.Y = target.Value.Y; }
                    break;
                case "글자 보이면 클릭":
                    string wd = value.Text.Trim();
                    if (wd.Length == 0 || wd.Length > 40) { error.Text = "찾을 글자를 1~40자로 적어 주세요."; return false; }
                    string bad = AutoPressSafety.Danger(wd);
                    if (bad != null) { error.Text = "‘" + bad + "’ 낱말은 자동으로 누르지 않아요."; return false; }
                    if (areaText.Length == 0) { error.Text = "찾을 영역을 '영역 고르기'로 정해 주세요."; return false; }
                    Step.Act = "word"; Step.Word = wd; Step.Data = (int)wordSec.Value; Step.Text = null; Step.Area = areaText;
                    break;
                case "그림 보이면 클릭":
                    if (imgName.SelectedItem == null) { error.Text = "찾을 그림을 골라 주세요. '화면에서 새로 찍기'로 버튼 모양을 찍으면 돼요."; return false; }
                    Rectangle ignore;
                    if (areaText.Length == 0 || (areaText.StartsWith("r:") && !ImageFind.TryRect(areaText.Substring(2), out ignore))) { error.Text = "찾을 영역을 '영역 고르기'로 정해 주세요."; return false; }
                    Step.Act = "img"; Step.Word = (string)imgName.SelectedItem; Step.Acc = (int)imgAcc.Value; Step.Area = areaText;
                    Step.Data = (int)imgSec.Value; Step.Miss = imgMiss.SelectedIndex == 1 ? 1 : 0; Step.Text = null;
                    break;
            }
            Step.Wait = (int)delay.Value;
            return true;
        }
    }

    public sealed class MacroTimeForm : Form
    {
        readonly ComboBox scope, mode;
        readonly NumericUpDown delay;
        public bool All { get { return scope.SelectedIndex == 1; } }
        public bool Relative { get { return mode.SelectedIndex == 1; } }
        public int Delay { get { return (int)delay.Value; } }

        public MacroTimeForm(bool hasSelection)
        {
            Text = "시간 바꾸기";
            Font = Theme.Font(10f);
            ForeColor = Theme.Ink; BackColor = Theme.Back;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ShowInTaskbar = false; MinimizeBox = MaximizeBox = false;
            ClientSize = new Size(355, 180);
            scope = new ComboBox { Bounds = new Rectangle(115, 16, 216, 27), DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "바꿀 범위" };
            scope.Items.AddRange(new[] { "선택한 동작만", "전체 동작" });
            if (!hasSelection) { scope.Items.RemoveAt(0); scope.Items.Insert(0, "선택한 동작 없음"); }
            scope.SelectedIndex = hasSelection ? 0 : 1;
            mode = new ComboBox { Bounds = new Rectangle(115, 54, 216, 27), DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "변경 방식" };
            mode.Items.AddRange(new[] { "지정한 값으로 설정", "+/- 더하거나 빼기" });
            mode.SelectedIndex = 0;
            delay = new NumericUpDown { Bounds = new Rectangle(115, 93, 135, 27), Maximum = int.MaxValue / 2, AccessibleName = "시간 (ms)" };
            var apply = new Button { Text = "적용", Bounds = new Rectangle(173, 137, 74, 29), DialogResult = DialogResult.OK };
            var cancel = new Button { Text = "취소", Bounds = new Rectangle(256, 137, 74, 29), DialogResult = DialogResult.Cancel };
            scope.SelectedIndexChanged += delegate { apply.Enabled = hasSelection || All; };
            mode.SelectedIndexChanged += delegate { delay.Minimum = Relative ? -int.MaxValue / 2 : 0; };
            Controls.AddRange(new Control[] {
                new Label { Text = "바꿀 범위", AutoSize = true, Location = new Point(16, 20) }, scope,
                new Label { Text = "변경 방식", AutoSize = true, Location = new Point(16, 58) }, mode,
                new Label { Text = "시간 (ms)", AutoSize = true, Location = new Point(16, 97) }, delay, apply, cancel
            });
            AcceptButton = apply; CancelButton = cancel;
        }
    }

    public sealed class MacroClickCapture : Form
    {
        readonly Hook.Proc mouseProc, keyProc;
        IntPtr mouseHook, keyHook;
        Point position;
        int buttonUp;
        bool ending;
        readonly Label hint;
        public Point CapturedPosition { get { return position; } }

        public MacroClickCapture()
        {
            mouseProc = MouseInput;
            keyProc = KeyInput;
            Text = "클릭 위치 설정";
            Font = Theme.Font(10f);
            ForeColor = Theme.Ink; BackColor = Theme.Back;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = false;
            TopMost = true;
            ClientSize = new Size(360, 52);
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(work.Right - Width - 12, work.Bottom - Height - 12);
            hint = new Label { Text = "찍을 곳을 클릭하세요 · Esc 취소", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter };
            Controls.Add(hint);
        }

        public static Point? Pick(IWin32Window owner)
        {
            using (var capture = new MacroClickCapture())
                return capture.ShowDialog(owner) == DialogResult.OK ? (Point?)capture.CapturedPosition : null;
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            IntPtr module = Hook.GetModuleHandle(null);
            keyHook = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, keyProc, module, 0);
            mouseHook = Hook.SetWindowsHookEx(Hook.WH_MOUSE_LL, mouseProc, module, 0);
            if (keyHook != IntPtr.Zero && mouseHook != IntPtr.Zero)
            {
                Application.ApplicationExit += AppExit;
                return;
            }
            ReleaseHooks();
            SkinBox.Show(this, "클릭을 감지할 수 없어요. 다시 시도해 주세요.", "클릭 위치 설정");
            DialogResult = DialogResult.Cancel;
        }

        void AppExit(object sender, EventArgs e) { ReleaseHooks(); }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            ReleaseHooks();
            base.OnFormClosed(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) ReleaseHooks();
            base.Dispose(disposing);
        }

        void ReleaseHooks()
        {
            Application.ApplicationExit -= AppExit;
            if (mouseHook != IntPtr.Zero) Hook.UnhookWindowsHookEx(mouseHook);
            if (keyHook != IntPtr.Zero) Hook.UnhookWindowsHookEx(keyHook);
            mouseHook = keyHook = IntPtr.Zero;
        }

        void Finish(DialogResult result)
        {
            if (ending) return;
            ending = true;
            BeginInvoke((Action)delegate
            {
                ReleaseHooks();
                DialogResult = result;
            });
        }

        IntPtr MouseInput(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int msg = w.ToInt32();
                if (msg == buttonUp && buttonUp != 0)
                {
                    if ((Marshal.ReadInt32(l, 12) & Hook.LLMHF_INJECTED) == 0)
                    {
                        Finish(DialogResult.OK);
                        return new IntPtr(1);
                    }
                }
                if (!ending && buttonUp == 0 && (msg == 0x201 || msg == 0x204 || msg == 0x207) &&
                    (Marshal.ReadInt32(l, 12) & Hook.LLMHF_INJECTED) == 0)
                {
                    position = new Point(Marshal.ReadInt32(l), Marshal.ReadInt32(l, 4));
                    buttonUp = msg + 1;
                    return new IntPtr(1);
                }
            }
            return Hook.CallNextHookEx(mouseHook, code, w, l);
        }

        IntPtr KeyInput(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && (w.ToInt32() == 0x100 || w.ToInt32() == 0x104) &&
                Marshal.ReadInt32(l) == (int)Keys.Escape && (Marshal.ReadInt32(l, 8) & Hook.LLKHF_INJECTED) == 0)
            {
                Finish(DialogResult.Cancel);
                return new IntPtr(1);
            }
            return Hook.CallNextHookEx(keyHook, code, w, l);
        }
    }

    public static class Hook
    {
        public delegate IntPtr Proc(int code, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, Proc fn, IntPtr mod, uint thread);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [StructLayout(LayoutKind.Sequential)] public struct KBD { public int vk, scan, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] public struct MS { public int x, y, data, flags, time; public IntPtr extra; }
        public const int WH_KEYBOARD_LL = 13, WH_MOUSE_LL = 14;
        public const int LLKHF_INJECTED = 0x10, LLMHF_INJECTED = 0x1;
    }

    public static class Sender
    {
        internal static readonly IntPtr Mark = new IntPtr(0x43484B31);   // 척척 매크로가 보낸 키라는 표시(F1 기능 설명이 안 열리게)
        [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint data, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort vk, scan; public uint flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Explicit)] struct UNION { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public UNION u; }
        [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);

        public static void Key(MacroStep s)
        {
            INPUT i = new INPUT { type = 1 };
            i.u.ki.vk = (ushort)s.Vk; i.u.ki.scan = (ushort)s.Scan; i.u.ki.extra = Mark;
            i.u.ki.flags = (uint)((s.Flags & 1) != 0 ? 0x1 : 0) | (s.Up ? 0x2u : 0u);
            SendChecked(new[] { i });
        }

        internal static Action<char> TextTest;   // 시험 전용(평소 null): 숨은 화면에선 SendInput 이 거절돼 글자를 가짜 입력창으로 받음

        public static void Text(string text, Func<bool> cancelled)
        {
            if (TextTest != null)
            {
                foreach (char tc in text) { if (cancelled()) return; TextTest(tc); }
                return;
            }
            var inputs = new INPUT[2];
            inputs[0].type = inputs[1].type = 1;
            inputs[0].u.ki.flags = 0x04;  // KEYEVENTF_UNICODE
            inputs[1].u.ki.flags = 0x06;  // KEYEVENTF_UNICODE | KEYEVENTF_KEYUP
            foreach (char c in text)
            {
                if (cancelled()) return;
                inputs[0].u.ki.scan = inputs[1].u.ki.scan = c;
                if (SendInput(2, inputs, Marshal.SizeOf(typeof(INPUT))) != 2)
                    throw new InvalidOperationException("글자 입력에 실패했어요.");
            }
        }

        public static void Chord(MacroStep s)
        {
            var keys = new List<int>();
            if ((s.Modifiers & Native.MOD_CONTROL) != 0) keys.Add((int)Keys.ControlKey);
            if ((s.Modifiers & Native.MOD_ALT) != 0) keys.Add((int)Keys.Menu);
            if ((s.Modifiers & Native.MOD_SHIFT) != 0) keys.Add((int)Keys.ShiftKey);
            if ((s.Modifiers & Native.MOD_WIN) != 0) keys.Add((int)Keys.LWin);
            keys.Add(s.Vk);

            var events = new INPUT[keys.Count * 2];
            for (int i = 0; i < keys.Count; i++)
            {
                int vk = keys[i];
                uint extended = (vk >= (int)Keys.Prior && vk <= (int)Keys.Down) ||
                    vk == (int)Keys.Insert || vk == (int)Keys.Delete || vk == (int)Keys.LWin || vk == (int)Keys.RWin ||
                    vk == (int)Keys.Divide || vk == (int)Keys.RControlKey || vk == (int)Keys.RMenu ? 1u : 0u;
                events[i].type = 1;
                events[i].u.ki.vk = (ushort)vk;
                events[i].u.ki.flags = extended;
                events[i].u.ki.extra = Mark;
                int release = events.Length - 1 - i;
                events[release] = events[i];
                events[release].u.ki.flags |= 2;
            }
            SendChecked(events);
        }

        public static void Click(MacroStep s)
        {
            uint down = s.IsRightClick ? 0x0008u : s.Act == "mclick" ? 0x0020u : 0x0002u;
            var events = new INPUT[s.IsDoubleClick ? 4 : 2];
            for (int i = 0; i < events.Length; i++) events[i].u.mi.flags = (i % 2 == 0 ? down : down << 1);
            if (!s.AtCursor)
            {
                Point abs = MultiMon.ToAbsolute(new Point(s.X, s.Y), SystemInformation.VirtualScreen);   // 모든 모니터(음수 좌표 포함)
                events[0].u.mi.dx = abs.X;
                events[0].u.mi.dy = abs.Y;
                events[0].u.mi.flags |= 0x0001 | 0x8000 | 0x4000;
            }
            SendChecked(events);
        }

        public static void Mouse(MacroStep s)
        {
            Point abs = MultiMon.ToAbsolute(new Point(s.X, s.Y), SystemInformation.VirtualScreen);   // Click 과 같은 공식(예전엔 두 곳이 달랐음)
            INPUT i = new INPUT { type = 0 };
            i.u.mi.dx = abs.X;
            i.u.mi.dy = abs.Y;
            uint f = 0x0001 | 0x8000 | 0x4000;   // MOVE | ABSOLUTE | VIRTUALDESK
            switch (s.Act)
            {
                case "ldown": f |= 0x0002; break; case "lup": f |= 0x0004; break;
                case "rdown": f |= 0x0008; break; case "rup": f |= 0x0010; break;
                case "mdown": f |= 0x0020; break; case "mup": f |= 0x0040; break;
                case "wheel": f |= 0x0800; i.u.mi.data = (uint)s.Data; break;
            }
            i.u.mi.flags = f;
            SendChecked(new[] { i });
        }
        internal static Action<uint, int, int> MouseTest;   // 시험용: 진짜 입력 대신 (신호, x, y)만 받아요
        static void SendChecked(INPUT[] inputs)
        {
            if (MouseTest != null) { foreach (INPUT i in inputs) MouseTest(i.u.mi.flags, i.u.mi.dx, i.u.mi.dy); return; }
            if (SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT))) != inputs.Length)
                throw new InvalidOperationException("Windows에서 키보드 또는 마우스 입력을 받지 못했어요.");
        }
    }

    // 녹화·실행 중에 화면 위에 뜨는 작은 상태 줄
    public sealed class MacroTriggers : IDisposable
    {
        public sealed class Press
        {
            public volatile bool Released;
        }

        sealed class Binding
        {
            public int Slot;
            public int Code;
            public uint Mods;
            public string App;
        }

        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, uint flags, StringBuilder buffer, ref int size);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
        volatile Binding[] bindings = new Binding[0];
        readonly Dictionary<int, Press> down = new Dictionary<int, Press>();
        readonly Control ui;
        readonly Func<int, bool> canRun;
        readonly Action<int, Press> run;
        readonly Action stop;
        internal Func<bool> StepWaiting;
        internal Action StepForward;
        internal Action Changed;   // 매크로 키를 다시 읽은 뒤 (화면 안내 갱신용)
        readonly HashSet<int> physicalDown = new HashSet<int>();
        Binding stepBinding;
        int swallowedStep;
        internal volatile uint PhysicalModifiers;
        readonly Hook.Proc keyboardProc, mouseProc;
        IntPtr keyboard, mouse;
        Thread listener;
        internal volatile Action<int, bool> KeyObserver;   // 다른 기능이 같은 감시를 같이 씀 (키, 눌림)
        internal bool Installed { get { lock (lifetime) return listener != null; } }
        Control messageWindow;
        readonly object lifetime = new object();

        public MacroTriggers(Control ui, Func<int, bool> canRun, Action<int, Press> run, Action stop)
        {
            this.ui = ui;
            this.canRun = canRun;
            this.run = run;
            this.stop = stop;
            keyboardProc = Keyboard;
            mouseProc = Mouse;
        }

        public void Install()
        {
            lock (lifetime)
            {
                if (listener != null) return;
                listener = new Thread(Listen) { IsBackground = true };
                listener.SetApartmentState(ApartmentState.STA);
                listener.Start();
            }
        }

        void Listen()
        {
            using (var dispatch = new Control())
            {
                IntPtr handle = dispatch.Handle;
                lock (lifetime)
                {
                    if (listener != Thread.CurrentThread) return;
                    messageWindow = dispatch;
                }
                try
                {
                    IntPtr module = Hook.GetModuleHandle(null);
                    keyboard = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, keyboardProc, module, 0);
                    mouse = Hook.SetWindowsHookEx(Hook.WH_MOUSE_LL, mouseProc, module, 0);
                    if (keyboard == IntPtr.Zero || mouse == IntPtr.Zero) Store.Log("매크로 입력 훅 설치 실패");
                    Application.Run();
                }
                finally
                {
                    if (keyboard != IntPtr.Zero) Hook.UnhookWindowsHookEx(keyboard);
                    if (mouse != IntPtr.Zero) Hook.UnhookWindowsHookEx(mouse);
                    keyboard = mouse = IntPtr.Zero;
                    foreach (Press press in down.Values) if (press != null) press.Released = true;
                    down.Clear();
                    lock (lifetime)
                    {
                        if (messageWindow == dispatch) messageWindow = null;
                        if (listener == Thread.CurrentThread) listener = null;
                    }
                }
            }
        }

        public void Dispose()
        {
            Thread previous;
            lock (lifetime)
            {
                previous = listener;
                listener = null;
                if (messageWindow != null) messageWindow.BeginInvoke((Action)Application.ExitThread);
            }
            if (previous != null) previous.Join();
        }

        public static bool Reserved(uint mods, Keys key)
        {
            if (mods == (Native.MOD_CONTROL | Native.MOD_ALT) && key == Keys.F10) return true;
            foreach (HotkeyDef builtin in Hotkeys.All)
            {
                uint usedMods; Keys usedKey;
                if (!Hotkeys.Parse(builtin.Current, builtin.Digits, out usedMods, out usedKey) || mods != usedMods) continue;
                if (builtin.Digits ? key >= Keys.D0 && key <= Keys.D9 : key == usedKey) return true;
            }
            return false;
        }

        public static bool ParseKey(string text, out uint mods, out Keys key)
        {
            if (!Hotkeys.Parse(text, false, out mods, out key)) return false;
            return (int)key > 0 && (int)key < 255 && key != Keys.Escape &&
                key != Keys.ShiftKey && key != Keys.ControlKey && key != Keys.Menu &&
                !(key >= Keys.LShiftKey && key <= Keys.RMenu) && key != Keys.LWin && key != Keys.RWin &&
                !Reserved(mods, key);
        }

        // '다음 단계' 키를 키 감시가 실제로 받을 수 있는 키로 읽어요. 연결(Refresh)과 시작 전 검사(Play)가 같은 판정을 써요.
        // (조합키만·Esc 는 거절 — Ctrl 같은 건 눌러도 안 맞고, Esc 를 넘기면 '멈춤'이 사라져요)
        // 저장 창(KeyCaptureForm.Check)도 같은 판정을 써요 — 저장·연결·시작이 한 기준
        public static bool StepKey(string text, out uint mods, out Keys key)
        {
            return Hotkeys.Parse(text, false, out mods, out key) &&
                (mods & ~(Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_SHIFT | Native.MOD_WIN)) == 0 &&
                key != Keys.Escape && KeyboardKey(key);
        }

        // 키보드 감시(LL 훅)로 실제로 들어오는 키인지: 이름 있는 키보드 키만.
        // 마우스 단추(LButton 등)·숫자로 쓴 미정의 값·조합키만·입력기용 가짜 키(Packet·ProcessKey)는 훅으로 못 받아요
        internal static bool KeyboardKey(Keys key)
        {
            int v = (int)key;
            if (v <= 0 || v >= 255 || !Enum.IsDefined(typeof(Keys), key)) return false;
            switch (key)
            {
                case Keys.LButton: case Keys.RButton: case Keys.MButton: case Keys.XButton1: case Keys.XButton2:
                case Keys.ShiftKey: case Keys.ControlKey: case Keys.Menu: case Keys.LWin: case Keys.RWin:
                case Keys.LShiftKey: case Keys.RShiftKey: case Keys.LControlKey: case Keys.RControlKey: case Keys.LMenu: case Keys.RMenu:
                case Keys.Packet: case Keys.ProcessKey:
                    return false;
            }
            return true;
        }

        public void Refresh(MacroBook book)
        {
            uint stepMods; Keys stepKey;
            stepBinding = StepKey(Hotkeys.ById("macro_next").Current, out stepMods, out stepKey)
                ? new Binding { Code = (int)stepKey, Mods = stepMods } : null;
            var updated = new List<Binding>();
            for (int slot = 0; slot < book.Items.Length; slot++)
            {
                Macro m = book.Items[slot];
                if (m.Steps.Count == 0) continue;
                string app = Macro.ProcessKey(m.AppName);
                uint mods; Keys key;
                if (ParseKey(m.Hotkey, out mods, out key))
                    updated.Add(new Binding { Slot = slot, Code = (int)key, Mods = mods, App = app });
                if (m.MouseButton != 0)
                    updated.Add(new Binding { Slot = slot, Code = -m.MouseButton, App = app });
            }
            bindings = updated.ToArray();
            if (Changed != null) Changed();
            if (ShareWant && book.Items.Any(x => x.Steps.Count > 0)) Install();   // 공유판: 첫 매크로가 생기면 그때 감시를 켬
        }
        internal bool ShareWant;   // 공유판: 매크로 기능은 켜져 있지만, 매크로가 하나도 없으면 키보드·마우스 감시를 안 켬

        public int Match(int code, uint mods, Func<string> foreground)
        {
            int fallback = -1;
            string process = null;
            foreach (Binding binding in bindings)
            {
                if (binding.Code != code || binding.Mods != mods) continue;
                if (binding.App.Length == 0)
                {
                    if (fallback < 0) fallback = binding.Slot;
                    continue;
                }
                if (process == null) process = Macro.ProcessKey(foreground() ?? "");
                if (string.Equals(process, binding.App, StringComparison.OrdinalIgnoreCase)) return binding.Slot;
            }
            return fallback;
        }

        static string ForegroundProcess()
        {
            uint pid;
            GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
            if (pid == 0) return "";
            IntPtr process = OpenProcess(0x1000, false, pid); // PROCESS_QUERY_LIMITED_INFORMATION
            if (process == IntPtr.Zero) return "";
            try
            {
                var path = new StringBuilder(32768);
                int size = path.Capacity;
                return QueryFullProcessImageName(process, 0, path, ref size) ? Path.GetFileName(path.ToString()) : "";
            }
            finally { CloseHandle(process); }
        }

        static uint Modifiers()
        {
            uint mods = 0;
            if (Native.Down((int)Keys.ControlKey)) mods |= Native.MOD_CONTROL;
            if (Native.Down((int)Keys.Menu)) mods |= Native.MOD_ALT;
            if (Native.Down((int)Keys.ShiftKey)) mods |= Native.MOD_SHIFT;
            if (Native.Down((int)Keys.LWin) || Native.Down((int)Keys.RWin)) mods |= Native.MOD_WIN;
            return mods;
        }

        bool Handle(int code, bool up)
        {
            Press press;
            if (down.TryGetValue(code, out press))
            {
                if (up)
                {
                    if (press != null) press.Released = true;
                    down.Remove(code);
                }
                return press != null;
            }
            if (up || !Array.Exists(bindings, b => b.Code == code)) return false;
            int slot = Match(code, code < 0 ? 0 : Modifiers(), ForegroundProcess);
            if (slot < 0 || !canRun(slot))
            {
                down[code] = null;
                return false;
            }
            press = new Press();
            Press started = press;
            try { ui.BeginInvoke((Action)delegate { run(slot, started); }); }
            catch (InvalidOperationException) { return false; }
            down[code] = press;
            return true;
        }

        IntPtr Keyboard(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && (Marshal.ReadInt32(l, 8) & Hook.LLKHF_INJECTED) == 0)
            {
                int key = Marshal.ReadInt32(l);
                int msg = w.ToInt32();
                bool up = msg == 0x101 || msg == 0x105;
                Action<int, bool> observer = KeyObserver;
                if (observer != null && (up || msg == 0x100 || msg == 0x104)) { try { observer(key, !up); } catch { } }
                bool pressed = false;
                if (up) physicalDown.Remove(key);
                else pressed = physicalDown.Add(key);
                if (key >= (int)Keys.LShiftKey && key <= (int)Keys.RMenu || key == (int)Keys.LWin || key == (int)Keys.RWin)
                {
                    uint mods = 0;
                    if (physicalDown.Contains((int)Keys.LShiftKey) || physicalDown.Contains((int)Keys.RShiftKey)) mods |= Native.MOD_SHIFT;
                    if (physicalDown.Contains((int)Keys.LControlKey) || physicalDown.Contains((int)Keys.RControlKey)) mods |= Native.MOD_CONTROL;
                    if (physicalDown.Contains((int)Keys.LMenu) || physicalDown.Contains((int)Keys.RMenu)) mods |= Native.MOD_ALT;
                    if (physicalDown.Contains((int)Keys.LWin) || physicalDown.Contains((int)Keys.RWin)) mods |= Native.MOD_WIN;
                    PhysicalModifiers = mods;
                }
                if (swallowedStep != 0 && key == swallowedStep)
                {
                    if (up) swallowedStep = 0;
                    return new IntPtr(1);
                }
                if (!up && HelpForm.ConsumesEnter(key))
                {
                    if (!down.ContainsKey(key)) down[key] = null;
                    return Hook.CallNextHookEx(keyboard, code, w, l);
                }
                Binding step = stepBinding;
                if (pressed && step != null && key == step.Code && PhysicalModifiers == step.Mods && StepWaiting != null && StepWaiting())
                {
                    swallowedStep = key;
                    StepForward();
                    return new IntPtr(1);
                }
                if (!up && (key == (int)Keys.Escape ||
                    (key == (int)Keys.F10 && Modifiers() == (Native.MOD_CONTROL | Native.MOD_ALT)))) stop();
                if (Handle(key, up)) return new IntPtr(1);
            }
            return Hook.CallNextHookEx(keyboard, code, w, l);
        }

        IntPtr Mouse(int code, IntPtr w, IntPtr l)
        {
            const int XDown = 0x20B, XUp = 0x20C;
            if (code >= 0 && (w.ToInt32() == XDown || w.ToInt32() == XUp) &&
                (Marshal.ReadInt32(l, 12) & Hook.LLMHF_INJECTED) == 0)
            {
                int button = (Marshal.ReadInt32(l, 8) >> 16) & 0xffff;
                if ((button == 1 || button == 2) && Handle(-button, w.ToInt32() == XUp)) return new IntPtr(1);
            }
            return Hook.CallNextHookEx(mouse, code, w, l);
        }
    }

    public class MacroBar : Form
    {
        Label status, text;
        public Button StopButton;
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint flags);
        readonly bool playback;
        readonly System.Windows.Forms.Timer pulse;
        double phase;

        public MacroBar(Color back, bool playback = false, bool visibleStop = false)
        {
            this.playback = playback && !visibleStop;
            // WinForms TopMost can activate the window when its handle is created.
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = !playback || visibleStop; StartPosition = FormStartPosition.Manual;
            BackColor = back; Size = new Size(560, playback ? 56 : 46);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + 8);
            status = new Label { ForeColor = Color.White, Font = Theme.Bold(12f), Bounds = new Rectangle(14, 0, 220, Height), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            text = new Label { ForeColor = Color.White, Font = Theme.Font(10f), Bounds = new Rectangle(236, 0, 212, Height), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            StopButton = Ui.MainButton("멈춤", new Rectangle(454, (Height - 32) / 2, 96, 32));
            if (playback && !visibleStop)
            {
                Opacity = 0.98;
                status.SetBounds(14, 4, 532, 26);
                status.AutoEllipsis = true;
                text.SetBounds(14, 30, 532, 20);
                // 12/3: 숨쉬기 타이머는 '보이고 + 움직임 허용'일 때만 돌아요. 설정·Windows 설정이 바뀌거나 숨으면 바로 다시 맞춤(SyncPulse)
                pulse = new System.Windows.Forms.Timer { Interval = 100 };
                pulse.Tick += delegate { if (!Visible || !PulseAllowed()) { SyncPulse(); return; } phase += Math.PI / 15 / Motion.Speed; Opacity = 0.96 + 0.02 * Math.Cos(phase); };
                motionChanged = delegate { if (IsHandleCreated && !IsDisposed) try { BeginInvoke((Action)SyncPulse); } catch { } };
                Motion.Changed += motionChanged;
                VisibleChanged += delegate { SyncPulse(); };
                StopButton.Dispose();
            }
            else
            {
                Controls.Add(StopButton);
            }
            Controls.Add(status);
            Controls.Add(text);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
                if (playback) cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }
        Action motionChanged;
        internal bool Pulsing { get { return pulse != null && pulse.Enabled; } }   // 점검용
        internal static bool PulseAllowed()
        {
            int clientAnimation = 0, menuAnimation = 0;
            return SystemParametersInfo(0x1042, 0, ref clientAnimation, 0) && clientAnimation != 0 &&
                SystemParametersInfo(0x1002, 0, ref menuAnimation, 0) && menuAnimation != 0 && Motion.On("pulse");   // 설정 › 움직임 고르기
        }
        internal void SyncPulse()
        {
            if (pulse == null || IsDisposed) return;
            if (Visible && PulseAllowed()) { if (!pulse.Enabled) pulse.Start(); }
            else { if (pulse.Enabled) pulse.Stop(); if (playback && Opacity != 0.98) Opacity = 0.98; }
        }
        protected override void Dispose(bool disposing)
        {
            if (motionChanged != null) { Motion.Changed -= motionChanged; motionChanged = null; }
            if (disposing && pulse != null) pulse.Dispose();
            base.Dispose(disposing);
        }
        public void Say(string state, string detail, Color back)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                BeginInvoke((Action)delegate { Say(state, detail, back); });
                return;
            }
            status.Text = state;
            text.Text = detail;
            BackColor = back;
            if (!playback) StopButton.ForeColor = back;
        }
        internal void Detail(string line) { if (!IsDisposed && text.Text != line) text.Text = line; }
        // 효과 O: 반복 재생 막대 오른쪽 위 "남은 횟수 N 번"(숫자만 위로 밀리며 바뀜). 이름 줄은 그만큼 줄여요
        CountSlide countSlide;
        internal CountSlide CountView { get { return countSlide; } }
        public void Count(int remaining)
        {
            if (IsDisposed || !playback) return;
            if (InvokeRequired) { try { BeginInvoke((Action)delegate { Count(remaining); }); } catch (InvalidOperationException) { } return; }
            if (countSlide == null)
            {
                countSlide = new CountSlide(remaining) { Location = new Point(Width - 14 - 118, 4) };
                status.SetBounds(status.Left, status.Top, status.Width - 124, status.Height);
                Controls.Add(countSlide);
                return;
            }
            countSlide.Set(remaining);
        }
        // 효과 M: 끝까지 잘 끝난 재생 막대 → "재생 끝" 글자 + 깃발 자리(왼쪽)를 만들어요. 멈춤 단추는 숨겨요
        internal void ShowDone(string state, string detail, Control flag)
        {
            Say(state, detail, BackColor);
            if (pulse != null) pulse.Stop();
            if (StopButton != null && !StopButton.IsDisposed) StopButton.Visible = false;
            if (countSlide != null) countSlide.Visible = false;   // 효과 O: 끝나면 남은 횟수는 숨김
            int shift = 40;
            status.SetBounds(status.Left + shift, status.Top, Math.Max(40, status.Width - shift), status.Height);
            text.SetBounds(text.Left + shift, text.Top, Math.Max(40, text.Width - shift), text.Height);
            flag.Location = new Point(8, Math.Max(0, (Height - flag.Height) / 2));
            Controls.Add(flag); flag.BringToFront();
            Opacity = 0.98;
        }
    }


    // 12/16 녹화 중 표시(디자인 시안): 작은 어두운 알약 — 깜빡이는 빨간 점 · 지난 시간 · 잡은 동작 수 · [■ 녹화 끝]
    // 모든 화면 모드에서 같은 어두운 색이에요(작업 화면 위에 뜨는 표시라 화면 모드를 따르지 않아요)
    internal sealed class RecordingBar : MacroBar
    {
        static readonly Color Pill = Color.FromArgb(0x21, 0x25, 0x2c), Rim = Color.FromArgb(0x3a, 0x41, 0x4c), Raised = Color.FromArgb(0x28, 0x2d, 0x35),
            Words = Color.FromArgb(0xea, 0xee, 0xf3), Dim = Color.FromArgb(0xa3, 0xad, 0xb9);
        internal static readonly Color Red = Color.FromArgb(0xe5, 0x53, 0x4b);
        readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer { Interval = 500 };
        readonly DateTime started = DateTime.Now;
        readonly Func<int> count;
        readonly Font bold = Theme.Bold(10.5f), plain = Theme.Font(10f);
        readonly ToolTip tips = new ToolTip();
        readonly int unit, dotX, nameX, timeX, lineX, countX;
        bool faded; Button hoverButton;
        // 효과 R: 일시정지 — 멈춘 동안은 시간이 안 늘고, 두 줄 표시가 가운데로 모여요
        readonly Action<bool> onPause; readonly Button pauseButton;
        bool paused; DateTime pausedAt; TimeSpan pausedTotal; float gather = 1f;
        internal bool Paused { get { return paused; } }
        internal float Gather { get { return gather; } }
        internal Button PauseButton { get { return pauseButton; } }

        internal string TimeText { get { TimeSpan t = (paused ? pausedAt : DateTime.Now) - started - pausedTotal; return t.TotalHours >= 1 ? (int)t.TotalHours + t.ToString("\\:mm\\:ss") : t.ToString("mm\\:ss"); } }
        internal string CountText { get { return "동작 " + count() + "개"; } }
        internal Point DotCenter { get { return new Point(Left + dotX + unit / 2, Top + Height / 2); } }   // 빨간 점 가운데(효과 A: 링이 날아와 앉는 자리)

        internal RecordingBar(Func<int> stepCount) : this(stepCount, null) { }
        internal RecordingBar(Func<int> stepCount, Action<bool> onPause) : base(Pill)
        {
            count = stepCount; this.onPause = onPause;
            Controls.Clear(); StopButton.Dispose();
            float k; using (var g = Graphics.FromHwnd(IntPtr.Zero)) k = g.DpiX / 96f;
            unit = (int)Math.Round(10 * k);
            Func<string, Font, int> wide = delegate(string text, Font font) { return TextRenderer.MeasureText(text, font, Size.Empty, TextFormatFlags.NoPadding).Width; };
            dotX = unit * 16 / 10;
            nameX = dotX + unit * 2;
            timeX = nameX + Math.Max(wide("녹화 중", bold), wide("일시정지", bold)) + unit * 8 / 10;
            lineX = timeX + wide("00:00", plain) + unit * 12 / 10;
            countX = lineX + unit * 11 / 10;
            int pauseX = countX + wide("동작 999개", plain) + unit;
            int pauseW = unit * 36 / 10;   // 알약이 작게 남도록 글자 없이 그림(‖ ⇄ ▶)만 · 글자는 마우스를 올리면 뜨는 설명과 왼쪽 '일시정지' 표시로
            int buttonX = pauseX + pauseW + unit * 6 / 10;
            int height = unit * 4, buttonHeight = unit * 3;
            var button = new Button { Text = "녹화 끝", AccessibleName = "녹화 끝", TabStop = false, FlatStyle = FlatStyle.Flat, BackColor = Pill, ForeColor = Words, Font = bold, Cursor = Cursors.Hand,
                Bounds = new Rectangle(buttonX, (height - buttonHeight) / 2, wide("녹화 끝", bold) + unit * 42 / 10, buttonHeight) };
            button.FlatAppearance.BorderSize = 0;
            button.Paint += PaintButton;
            button.MouseEnter += delegate { hoverButton = button; button.Invalidate(); };
            button.MouseLeave += delegate { hoverButton = null; button.Invalidate(); };
            tips.SetToolTip(button, "녹화를 끝내요. 이 단추를 누른 것은 동작 목록에 안 들어가요.");
            StopButton = button;
            Controls.Add(button);
            pauseButton = new Button { Text = "일시정지", AccessibleName = "녹화 일시정지", TabStop = false, FlatStyle = FlatStyle.Flat, BackColor = Pill, ForeColor = Words, Font = bold, Cursor = Cursors.Hand,
                Bounds = new Rectangle(pauseX, (height - buttonHeight) / 2, pauseW, buttonHeight) };
            pauseButton.FlatAppearance.BorderSize = 0;
            pauseButton.Paint += PaintButton;
            pauseButton.MouseEnter += delegate { hoverButton = pauseButton; pauseButton.Invalidate(); };
            pauseButton.MouseLeave += delegate { hoverButton = null; pauseButton.Invalidate(); };
            pauseButton.Click += delegate { TogglePause(); };
            tips.SetToolTip(pauseButton, "녹화를 잠깐 멈춰요. 멈춘 동안 한 마우스·키보드 동작은 기록하지 않고, 다시 누르면 이어서 녹화해요. 이 단추를 누른 것은 동작 목록에 안 들어가요.");
            Controls.Add(pauseButton);
            Size = new Size(button.Right + (height - buttonHeight) / 2, height);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.X + (wa.Width - Width) / 2, wa.Y + unit);
            using (var path = Round(new Rectangle(0, 0, Width, Height))) Region = new Region(path);
            DoubleBuffered = true;
            // 설정 › 움직임이나 Windows 애니메이션이 꺼져 있으면 점이 깜빡이지 않아요(시간·개수는 계속 늘어요)
            tick.Tick += delegate { faded = !faded && !paused && PulseAllowed(); Invalidate(); };
            tick.Start();
        }

        // 일시정지 ⇄ 재개 (단추·점검용). 멈춘 시간은 경과 시간에서 빠져요
        internal void TogglePause()
        {
            paused = !paused;
            if (paused) pausedAt = DateTime.Now; else pausedTotal += DateTime.Now - pausedAt;
            pauseButton.Text = paused ? "녹화 재개" : "일시정지";
            tips.SetToolTip(pauseButton, paused ? "녹화를 이어서 해요(녹화 재개). 멈춘 시간은 동작 사이 기다림에 안 들어가요. 이 단추를 누른 것은 동작 목록에 안 들어가요."
                : "녹화를 잠깐 멈춰요(일시정지). 멈춘 동안 한 마우스·키보드 동작은 기록하지 않아요. 이 단추를 누른 것은 동작 목록에 안 들어가요.");
            if (onPause != null) onPause(paused);
            if (paused) { gather = 0f; Anim.Run(this, "pause", PauseFx.Ms, t => { gather = t; Invalidate(); }); }   // 끄면 바로 1(두 줄이 모인 모습)
            else gather = 1f;
            Invalidate(); pauseButton.Invalidate();
        }

        static System.Drawing.Drawing2D.GraphicsPath Round(Rectangle r)
        {
            var path = new System.Drawing.Drawing2D.GraphicsPath();
            int d = r.Height;
            path.AddArc(r.Left, r.Top, d, d, 90, 180);
            path.AddArc(r.Right - d, r.Top, d, d, 270, 180);
            path.CloseFigure();
            return path;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.Clear(Pill);
            using (var path = Round(new Rectangle(0, 0, Width - 1, Height - 1))) using (var pen = new Pen(Rim)) g.DrawPath(pen, path);
            if (paused) PauseFx.Draw(g, new RectangleF(dotX, (Height - unit * 12 / 10f) / 2f, unit, unit * 12 / 10f), gather, Words);
            else using (var b = new SolidBrush(Color.FromArgb(faded ? 110 : 255, Red))) g.FillEllipse(b, dotX, (Height - unit) / 2, unit, unit);
            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(g, paused ? "일시정지" : "녹화 중", bold, new Rectangle(nameX, 0, timeX - nameX, Height), Words, flags);
            TextRenderer.DrawText(g, TimeText, plain, new Rectangle(timeX, 0, lineX - timeX, Height), Words, flags);
            using (var pen = new Pen(Rim)) g.DrawLine(pen, lineX, unit, lineX, Height - unit);
            TextRenderer.DrawText(g, CountText, plain, new Rectangle(countX, 0, StopButton.Left - countX, Height), Dim, flags);
        }

        void PaintButton(object sender, PaintEventArgs e)
        {
            var button = (Button)sender;
            Graphics g = e.Graphics;
            g.Clear(Pill);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var path = Round(new Rectangle(0, 0, button.Width - 1, button.Height - 1)))
            using (var b = new SolidBrush(hoverButton == button ? Rim : Raised)) using (var pen = new Pen(Rim)) { g.FillPath(b, path); g.DrawPath(pen, path); }
            if (button == pauseButton)
            {   // 글자(Text)는 단추 이름·설명용 · 그림만 그려요
                RectangleF icon = new RectangleF((button.Width - unit * 9 / 10f) / 2f, (button.Height - unit * 9 / 10f) / 2f, unit * 9 / 10f, unit * 9 / 10f);
                using (var b = new SolidBrush(Words))
                    if (paused) g.FillPolygon(b, new[] { new PointF(icon.Left, icon.Top), new PointF(icon.Right, icon.Top + icon.Height / 2), new PointF(icon.Left, icon.Bottom) });   // 다시 시작 ▶
                    else { g.FillRectangle(b, icon.Left, icon.Top, icon.Width * 0.36f, icon.Height); g.FillRectangle(b, icon.Right - icon.Width * 0.36f, icon.Top, icon.Width * 0.36f, icon.Height); }
            }
            else using (var b = new SolidBrush(Red)) g.FillRectangle(b, unit * 13 / 10, (button.Height - unit * 9 / 10) / 2, unit * 9 / 10, unit * 9 / 10);
            if (button != pauseButton) TextRenderer.DrawText(g, button.Text, bold, new Rectangle(unit * 29 / 10, 0, button.Width - unit * 29 / 10, button.Height), Words,
                TextFormatFlags.NoPadding | TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine);
        }

        protected override void Dispose(bool disposing) { if (disposing) { tick.Dispose(); tips.Dispose(); bold.Dispose(); plain.Dispose(); } base.Dispose(disposing); }
    }

    internal static class MacroRunLog
    {
        internal const string FileName = "매크로실행기록.txt";
        static readonly object Sync = new object();
        internal static void Append(DateTime start, string name, long count, string status)
        {
            try
            {
                lock (Sync) File.AppendAllText(Path.Combine(Store.Dir, FileName),
                    start.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + Store.Escape(name) + "\t" +
                    count.ToString(CultureInfo.InvariantCulture) + "\t" + Store.Escape(status) + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception e) { Store.Log("매크로 실행 기록 " + e.Message); }
        }

        internal static Form CreateViewer()
        {
            var form = new Form { Text = "매크로 실행 기록", ClientSize = new Size(760, 420),
                MinimumSize = new Size(620, 320), StartPosition = FormStartPosition.CenterParent, Font = Theme.Font(10f), BackColor = Theme.Back };
            var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable };
            list.Columns.Add("시작 시각", 160); list.Columns.Add("매크로", 190); list.Columns.Add("완료 횟수", 95); list.Columns.Add("결과", 290);
            string path = Path.Combine(Store.Dir, FileName);
            try
            {
                if (File.Exists(path))
                {
                    var recent = new Queue<string>();
                    lock (Sync) foreach (string line in File.ReadLines(path, Encoding.UTF8))
                    {
                        if (recent.Count == 500) recent.Dequeue();
                        recent.Enqueue(line);
                    }
                    foreach (string line in recent.Reverse())
                    {
                        var data = line.Split('\t');
                        if (data.Length == 4) list.Items.Add(new ListViewItem(data.Select(Store.Unescape).ToArray()));
                    }
                }
            }
            catch (Exception e) { Store.Log("매크로 실행 기록 읽기 " + e.Message); }
            var head = new Label { Text = list.Items.Count == 0 ? "아직 실행 기록이 없어요." : "최근 실행 기록 · 최대 500건",
                Dock = DockStyle.Top, Height = 39, BackColor = Theme.Header, ForeColor = Color.White, Padding = new Padding(12, 8, 0, 0) };
            form.Controls.Add(list); form.Controls.Add(head);
            return form;
        }
    }

    internal sealed class MacroPreviewForm : Form
    {
        internal MacroPreviewForm(string name, IList<MacroStep> steps, Action stop = null)
        {
            Text = "매크로 실행 미리 보기";
            ShowInTaskbar = false; TopMost = true; FormBorderStyle = FormBorderStyle.FixedToolWindow;
            StartPosition = FormStartPosition.Manual; ClientSize = new Size(470, 268); Font = Theme.Font(10f);
            Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
            Location = new Point(area.Right - Width - 20, area.Top + 22);
            Func<int, string> headText = delegate(int left) { return name + " · " + (left > 0 ? left + "초 뒤 실행" : "곧 실행") + " · Esc 취소"; };
            var heading = new Label { Text = headText(3), Dock = DockStyle.Top,
                Height = 46, BackColor = Theme.Header, ForeColor = Color.White, Padding = new Padding(12, 12, 0, 0),
                Font = Theme.Bold(10f), AutoEllipsis = true };
            var list = new ListBox { Dock = DockStyle.Fill, IntegralHeight = false };
            list.Items.AddRange(steps.Select((step, index) => (index + 1) + ". " + step.Describe()).ToArray());
            Controls.Add(list);
            if (stop != null)
            {
                var button = Ui.MainButton("멈춤", new Rectangle(0, 0, 80, 34)); button.Dock = DockStyle.Bottom;
                button.Click += delegate { stop(); };
                Controls.Add(button);
            }
            // 8차 · 3초 막대: 1초마다 한 칸씩 줄고 안내 글의 남은 초도 같이 바뀌어요(끄면 칸이 바로 줄어요)
            var countBar = new CountBar(3) { Dock = DockStyle.Bottom };
            Controls.Add(countBar);
            Controls.Add(heading);
            int secondsLeft = 3;
            var second = new System.Windows.Forms.Timer { Interval = 1000 };
            second.Tick += delegate
            {
                if (secondsLeft > 0) secondsLeft--;
                heading.Text = headText(secondsLeft); countBar.SetLeft(secondsLeft);
                if (secondsLeft <= 0) second.Stop();
            };
            Shown += delegate { second.Start(); };
            Disposed += delegate { second.Dispose(); };
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_NOACTIVATE; return cp; }
        }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            base.OnFormClosing(e);
        }
    }


    // 🙋 사람 우선: 매크로가 도는 동안 사용자가 직접(가짜 입력 아님) 마우스·키보드를 쓰면 그 시각을 적어 둠 → 매크로가 잠깐 기다림
    internal static class HumanInput
    {
        static System.Threading.Thread th; static uint thId; static IntPtr kh, mh; static Hook.Proc kp, mp;
        static int lastTick = int.MinValue / 2; static Point lastPos;
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool PostThreadMessage(uint id, int msg, IntPtr w, IntPtr l);
        public static int IdleMs { get { int v = unchecked(Environment.TickCount - lastTick); return v < 0 ? int.MaxValue : v; } }
        public static bool Running { get { return th != null && kh != IntPtr.Zero && mh != IntPtr.Zero; } }
        static int refs;                       // 여러 기능이 같이 써서 몇 곳이 켰는지 셈(마지막 하나가 끌 때만 끔)
        public static void Start()
        {
            refs++;
            if (th != null) return;
            lastTick = int.MinValue / 2; lastPos = Cursor.Position;
            kp = delegate (int code, IntPtr w, IntPtr l)
            {
                if (code >= 0 && (Marshal.ReadInt32(l, 8) & Hook.LLKHF_INJECTED) == 0) lastTick = Environment.TickCount;
                return Hook.CallNextHookEx(kh, code, w, l);
            };
            mp = delegate (int code, IntPtr w, IntPtr l)
            {
                if (code >= 0 && (Marshal.ReadInt32(l, 12) & Hook.LLMHF_INJECTED) == 0)
                {
                    int x = Marshal.ReadInt32(l), y = Marshal.ReadInt32(l, 4);
                    if (w.ToInt32() != 0x200 || Math.Abs(x - lastPos.X) + Math.Abs(y - lastPos.Y) > 3) lastTick = Environment.TickCount;   // 손 떨림 정도는 무시
                    lastPos = new Point(x, y);
                }
                return Hook.CallNextHookEx(mh, code, w, l);
            };
            var ready = new System.Threading.ManualResetEvent(false);
            th = new System.Threading.Thread(delegate ()
            {
                thId = GetCurrentThreadId();
                IntPtr mod = Hook.GetModuleHandle(null);
                kh = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, kp, mod, 0);
                mh = Hook.SetWindowsHookEx(Hook.WH_MOUSE_LL, mp, mod, 0);
                ready.Set();
                Application.Run();
                if (kh != IntPtr.Zero) Hook.UnhookWindowsHookEx(kh);
                if (mh != IntPtr.Zero) Hook.UnhookWindowsHookEx(mh);
                kh = mh = IntPtr.Zero;
            }) { IsBackground = true, Name = "사람우선" };
            th.SetApartmentState(System.Threading.ApartmentState.STA);
            th.Start(); ready.WaitOne(2000);
        }
        public static void Stop()
        {
            if (refs > 0) refs--;
            if (refs > 0 || th == null) return;
            PostThreadMessage(thId, 0x0012, IntPtr.Zero, IntPtr.Zero);
            th.Join(1000); th = null;
        }
    }

    public class MacroEngine    {
        public volatile bool Recording, Playing;
        List<MacroStep> rec;
        List<RecordingEdge> recordingEdges;
        int lastTick;
        IntPtr kHook, mHook;
        Hook.Proc kProc, mProc;
        MacroBar bar;
        Action<List<MacroStep>> onRecorded;
        int pauseCarry;                       // 효과 R: 멈추기 직전까지 기다린 시간(ms) — 재개 뒤 첫 동작의 기다림에 더해요
        volatile bool stop, recPaused;        // recPaused: 효과 R 녹화 일시정지(멈춘 동안은 동작을 기록하지 않아요)
        volatile int doneSteps, doneRounds;   // 효과 M: 끝까지 잘 끝났을 때만 동작 수(>0)와 바퀴 수
        // 8차 효과: 끝난 뒤 보여 줄 결과(성공·건너뜀·실패 동작 수) · 직접 멈춘 곳 · 막대 아래에 결과를 보여 줄 재생인지
        volatile int resOk, resSkip, resFail, lastStepNo;
        volatile bool userStopped, resShow;
        internal int ResultOk { get { return resOk; } }
        internal int ResultSkip { get { return resSkip; } }
        internal int ResultFail { get { return resFail; } }
        internal int LastStepNo { get { return lastStepNo; } }
        internal bool UserStopped { get { return userStopped; } }
        Thread player;
        MacroPreviewForm preview;
        // 몇 분 뒤 실행·남은 시간 창(MacroPlan.cs)이 읽어요
        public Action Resting;   // 반복 사이를 3초 넘게 쉬기 시작할 때(화면 스레드)
        long restUntil;          // 쉬기가 끝나는 시각(Ticks) · 0 = 쉬는 중 아님
        internal int RestRemainMs { get { long t = Interlocked.Read(ref restUntil); return !Playing || t == 0 ? 0 : (int)Math.Max(0, (t - DateTime.Now.Ticks) / 10000); } }
        internal bool StopAsked { get { return stop; } }
        internal void ShowRest(string line) { if (bar != null && !bar.IsDisposed) bar.Detail(line); }
        internal MacroBar PlayBar { get { return bar; } }   // 점검용(효과 O 남은 횟수)
        readonly object stepLock = new object();
        AutoResetEvent nextStep;
        public volatile Macro ActiveMacro;
        ClickDots.Overlay dots;            // 녹화 중 클릭 번호 점(한 창)
        ClickDots.LiveCounter live;        // 점 번호 = 녹화 끝난 뒤 목록 번호

        // ───── 녹화 ─────
        internal Point? RecordingDot { get { var b = bar as RecordingBar; return b == null || b.IsDisposed ? (Point?)null : b.DotCenter; } }   // 효과 A: 링이 점이 되어 날아갈 곳
        public void StartRecording(Action<List<MacroStep>> done)
        {
            if (Recording || Playing) return;
            onRecorded = done;
            rec = new List<MacroStep>();
            lastTick = Environment.TickCount;
            kProc = KeyProc; mProc = MouseProc;
            IntPtr mod = Hook.GetModuleHandle(null);
            kHook = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, kProc, mod, 0);
            mHook = Hook.SetWindowsHookEx(Hook.WH_MOUSE_LL, mProc, mod, 0);
            Recording = true; recPaused = false;
            live = new ClickDots.LiveCounter();
            ClickDots.CloseAll();   // '클릭 위치 보기'가 떠 있으면 닫음
            if (ClickDots.Enabled)
            {
                try { dots = new ClickDots.Overlay(); IntPtr made = dots.Handle; }
                catch (Exception e) { Store.Log("클릭 번호 점 " + e.Message); dots = null; }
            }
            if (Store.GetBool("녹화빨간테두리", true))
            {
                recordingEdges = RecordingEdge.Create().ToList();
                foreach (var edge in recordingEdges) edge.Show();
            }
            bar = new RecordingBar(delegate { return rec.Count; }, SetRecPaused);
            bar.StopButton.Click += delegate { StopRecording(true); };
            bar.Show();
        }

        // 효과 R: 일시정지 단추. 멈추는 순간 [일시정지] 단추를 누른 동작은 목록에서 빼고, 다시 시작하면 멈춘 시간은 동작 사이 기다림에 넣지 않아요
        internal bool RecPaused { get { return recPaused; } }
        void SetRecPaused(bool pause)
        {
            if (!Recording || recPaused == pause) return;
            if (pause)
            {
                // 1) [일시정지] 단추를 누른 클릭을 목록에서 빼요(사이에 키가 끼어도 · 빼는 클릭의 기다림은 아래 carry 로 넘겨요)
                Rectangle br = bar != null ? bar.Bounds : Rectangle.Empty;
                int carry = 0, scanned = 0;
                for (int i = rec.Count - 1; i >= 0 && scanned < 8; i--)
                {
                    MacroStep s = rec[i];
                    if (s.IsKey) { scanned++; continue; }
                    if (!(s.Act == "ldown" || s.Act == "lup") || !br.Contains(s.X, s.Y)) break;
                    carry += s.Wait; rec.RemoveAt(i); scanned++;
                    if (s.Act == "ldown") break;
                }
                pauseCarry = carry;
                // 2) 멈추는 순간 누르고 있던 키·마우스는 뗀 것으로 적어 둬요(멈춘 동안의 뗌은 기록되지 않아서, 안 적으면 재생 때 계속 눌려 있어요)
                var downs = new Dictionary<int, MacroStep>();
                bool l = false, r = false, m = false; Point at = Point.Empty;
                foreach (MacroStep s in rec)
                {
                    if (s.IsKey) { if (s.Up) downs.Remove(s.Vk); else downs[s.Vk] = s; continue; }
                    at = new Point(s.X, s.Y);
                    switch (s.Act) { case "ldown": l = true; break; case "lup": l = false; break; case "rdown": r = true; break; case "rup": r = false; break; case "mdown": m = true; break; case "mup": m = false; break; }
                }
                foreach (var d in downs.Values) rec.Add(new MacroStep { IsKey = true, Vk = d.Vk, Scan = d.Scan, Flags = d.Flags, Up = true });
                if (l) rec.Add(new MacroStep { X = at.X, Y = at.Y, Act = "lup" });
                if (r) rec.Add(new MacroStep { X = at.X, Y = at.Y, Act = "rup" });
                if (m) rec.Add(new MacroStep { X = at.X, Y = at.Y, Act = "mup" });
            }
            else lastTick = Environment.TickCount - pauseCarry;   // 멈추기 전에 기다린 시간은 살리고, 멈춘 시간만 빼요
            recPaused = pause;
        }

        public void StopRecording(bool fromBar)
        {
            if (!Recording) return;
            Recording = false;
            if (dots != null) { dots.Close(); dots.Dispose(); dots = null; }   // 녹화가 끝나면 점도 사라져요
            if (recordingEdges != null)
            {
                foreach (var edge in recordingEdges) edge.Dispose();
                recordingEdges = null;
            }
            if (kHook != IntPtr.Zero) Hook.UnhookWindowsHookEx(kHook);
            if (mHook != IntPtr.Zero) Hook.UnhookWindowsHookEx(mHook);
            kHook = mHook = IntPtr.Zero;
            Rectangle barRect = bar != null ? bar.Bounds : Rectangle.Empty;
            if (recPaused) fromBar = false;   // 효과 R: 일시정지 중엔 [녹화 끝] 클릭이 기록되지 않았어요(진짜 마지막 클릭을 지우지 않게)
            if (bar != null) { bar.Close(); bar = null; }
            // 끝낼 때 누른 단축키·'녹화 끝' 버튼 누른 동작은 빼기
            while (rec.Count > 0)
            {
                MacroStep s = rec[rec.Count - 1];
                bool trailing = s.IsKey ? IsModOrF(s.Vk) : (fromBar && (s.Act == "move" || barRect.Contains(s.X, s.Y) || s.Act == "lup" || s.Act == "ldown"));
                if (!trailing) break;
                rec.RemoveAt(rec.Count - 1);
                if (fromBar && !s.IsKey && s.Act == "ldown") break;
            }
            // 키를 누른 채로 끝나지 않게, 눌렀는데 안 뗀 키는 끝에서 떼 줌
            HashSet<int> down = new HashSet<int>();
            foreach (MacroStep s in rec) if (s.IsKey) { if (s.Up) down.Remove(s.Vk); else down.Add(s.Vk); }
            foreach (int vk in down) rec.Add(new MacroStep { IsKey = true, Vk = vk, Up = true });
            // 시작 단축키를 떼는 동작(누름 없이 뗌만 있는 것)은 앞에서 빼기
            HashSet<int> seenDown = new HashSet<int>();
            rec.RemoveAll(delegate(MacroStep s2)
            {
                if (!s2.IsKey) return false;
                if (!s2.Up) { seenDown.Add(s2.Vk); return false; }
                return !seenDown.Contains(s2.Vk);
            });
            if (rec.Count > 0) rec[0].Wait = 0;
            if (onRecorded != null) onRecorded(rec);
        }

        static bool IsModOrF(int vk)
        {
            Keys k = (Keys)vk;
            return k == Keys.LControlKey || k == Keys.RControlKey || k == Keys.LMenu || k == Keys.RMenu || k == Keys.LShiftKey || k == Keys.RShiftKey
                || k == Keys.LWin || k == Keys.RWin || (k >= Keys.F1 && k <= Keys.F24) || HotkeyKeys.Contains(vk);
        }
        public static HashSet<int> HotkeyKeys = new HashSet<int>();

        int Elapsed() { int now = Environment.TickCount; int w = now - lastTick; lastTick = now; return Math.Max(0, Math.Min(w, 600000)); }

        IntPtr KeyProc(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && Recording && !recPaused)
            {
                Hook.KBD k = (Hook.KBD)Marshal.PtrToStructure(l, typeof(Hook.KBD));
                if ((k.flags & Hook.LLKHF_INJECTED) == 0)
                {
                    int msg = w.ToInt32();
                    bool up = msg == 0x101 || msg == 0x105;
                    // 같은 키를 누르고 있을 때 반복되는 '누름'은 한 번만
                    MacroStep last = rec.Count > 0 ? rec[rec.Count - 1] : null;
                    if (!(last != null && last.IsKey && !last.Up && !up && last.Vk == k.vk))
                    {
                        rec.Add(new MacroStep { Wait = Elapsed(), IsKey = true, Vk = k.vk, Scan = k.scan, Flags = k.flags & 1, Up = up });
                        if (live != null) live.Key(k.vk, up);
                    }
                }
            }
            return Hook.CallNextHookEx(kHook, code, w, l);
        }

        IntPtr MouseProc(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0 && Recording && !recPaused && w.ToInt32() != 0x200)
            {
                Hook.MS m = (Hook.MS)Marshal.PtrToStructure(l, typeof(Hook.MS));
                if ((m.flags & Hook.LLMHF_INJECTED) == 0)
                {
                    string act = null;
                    switch (w.ToInt32())
                    {
                        case 0x201: act = "ldown"; break; case 0x202: act = "lup"; break;
                        case 0x204: act = "rdown"; break; case 0x205: act = "rup"; break;
                        case 0x207: act = "mdown"; break; case 0x208: act = "mup"; break;
                    }
                    if (act != null)
                    {
                        rec.Add(new MacroStep { Wait = Elapsed(), X = m.x, Y = m.y, Act = act });
                        ClickDots.Overlay o = dots;
                        if (o != null && live != null && act.EndsWith("down", StringComparison.Ordinal))
                        {
                            int num = live.NumberOf(rec.Count), time = m.time;
                            Point p = new Point(m.x, m.y);
                            MacroBar b = bar;
                            // 그리기는 훅이 끝난 뒤(훅을 오래 붙잡지 않게) · '녹화 끝' 막대 위 클릭은 점 안 찍음(끝낼 때 목록에서 빠짐)
                            if (b == null || !b.Bounds.Contains(p))
                                try { o.BeginInvoke((Action)delegate { if (!o.IsDisposed) { o.AddPress(p, num, act, time); ClickMarkFx.Play(p, num, MultiMon.ScaleAt(p)); } }); } catch { }
                        }
                    }
                }
            }
            return Hook.CallNextHookEx(mHook, code, w, l);
        }

        // 한 단계씩 실행을 시작해도 되는지: 못 넘기는 키면 시작·'한 번 더' 기억 전에 까닭을 알려요
        internal static string StepProblem(string current)
        {
            uint mods; Keys key;
            if (current == null || current.Trim().Length == 0) return "다음 단계 단축키가 비어 있어서 시작하지 않았어요.\n" + StepKeyPlace + "에서 먼저 정해 주세요.";
            if (!MacroTriggers.StepKey(current, out mods, out key)) return "다음 단계 단축키(" + current.Trim() + ")를 읽을 수 없어서 시작하지 않았어요.\n키보드 키만 돼요(Esc·마우스 단추·키보드에 없는 키는 안 돼요).\n" + StepKeyPlace + "에서 다시 정해 주세요.";
            return null;
        }
        internal const string StepKeyBad = "⚠ '다음 단계' 키로는 못 써요.\n   Esc(멈춤 키)가 들어간 조합·마우스 단추·키보드에 없는 키는 매크로 키 감시가 받지 못해요.\n   다른 키를 눌러 보세요.";
        internal const string StepKeyPlace = "'매크로' 화면의 '매크로 편집' 창";

        // ───── 실행 ─────
        public void Play(Macro m, string name, Control ui, MacroTriggers.Press press = null, Func<bool> physicalModifiers = null, IntPtr automaticTarget = default(IntPtr), Action onStarted = null)
        {
            if (Recording) return;
            if (Playing) { Stop(); return; }
            if (m.Steps.Count == 0) { Toast.Show("이 매크로는 비어 있어요. 매크로 칸에서 먼저 녹화해 주세요."); return; }
            string appKey = Store.GetBool("매크로창없으면멈춤", true) ? Macro.ProcessKey(m.AppName) : "";
            string appLabel = m.AppName.Trim();
            if (appKey.Length > 0 && !AppHasWindow(appKey)) { Toast.Show("'" + appLabel + "' 창이 없어서 매크로를 시작하지 않았어요.\n그 프로그램을 먼저 켜 주세요."); return; }
            bool automatic = automaticTarget != IntPtr.Zero;
            bool stepMode = !automatic && Store.GetBool("매크로단계실행", false);
            MacroTriggers.Press hold = !stepMode && m.Mode == MacroRepeatMode.WhileHeld ? press : null;
            if (hold != null && hold.Released) return;
            // 못 넘기는 '다음 단계' 키면 Playing·점 닫기보다 먼저 막아요(아무것도 안 바뀐 채 안내만)
            HotkeyDef next = Hotkeys.ById("macro_next");
            string stepProblem = stepMode ? StepProblem(next.Current) : null;
            if (stepProblem != null) { Toast.Show(stepProblem); return; }
            // 저장 문장 단계: 시작할 때 지금 문장을 읽어 두고, 빈 자리가 있으면 아무것도 누르기 전에 멈춤
            var phrases = new PhraseBook();
            if (m.Steps.Any(s => s.Phrase >= 0))
            {
                phrases.Load();
                for (int i = 0; i < m.Steps.Count; i++)
                {
                    int slot = m.Steps[i].Phrase;
                    if (slot >= 0 && String.IsNullOrEmpty(phrases.Items[slot]))
                    { Toast.Show("저장 문장 " + Slots.Name(slot) + " 자리가 비어 있어서 매크로를 시작하지 않았어요. (" + (i + 1) + "번째 동작)\n'자주 쓰는 문장'에서 그 자리를 채우거나 동작을 고쳐 주세요."); return; }
                }
            }
            // 12/13 예전에 표를 연결했던 매크로: {열이름}이 글자 그대로 입력되지 않게 아무것도 누르기 전에 멈춤
            if (m.OldList.Length > 0 && m.Steps.Any(s => Macro.HasBlank(s.Phrase >= 0 ? phrases.Items[s.Phrase] : s.Text) || s.Act == "word" && Macro.HasBlank(s.Word)))
            { Toast.Show("이 매크로는 예전 '목록(표)'의 {열이름} 글자를 써요. 그 기능이 없어져서 시작하지 않았어요.\n'매크로 편집'에서 {…} 글자를 지우거나 고쳐 주세요."); return; }
            // 12/9 '시간 동안'·'시각까지': 시각이 이미 지났으면 아무것도 누르기 전에 안내하고 끝
            DateTime? endAt = null;
            if (!stepMode && !automatic)
            {
                string timeWhy;
                if (!MacroTimeLimit.End(m, DateTime.Now, out endAt, out timeWhy)) { Toast.Show(timeWhy); return; }
            }
            int forSeconds = m.Mode == MacroRepeatMode.Duration ? Math.Max(1, m.RepeatSeconds) : 0;
            stop = false; Interlocked.Exchange(ref restUntil, 0); Playing = true; ActiveMacro = m;
            FindFx.Attach(ui);   // 효과 C(글자 찾기 빛·밑줄)가 화면 스레드로 그릴 수 있게
            ClickDots.CloseAll();   // '클릭 위치 보기' 점이 그림 찾기·클릭에 끼지 않게
            Color runningColor = Theme.Header;   // 흰 글자를 얹는 진한 막대(어두운 모드에서 Ink는 밝아져 글자가 안 보였음)
            string stopKey = Hotkeys.Show(Hotkeys.ById("macro_stop"));
            if (onStarted != null) { try { onStarted(); } catch { } }   // 여기부터는 실제로 시작해요
            string nextKey = Hotkeys.Show(next);
            bool controlSeparate = m.ControlSeparate;
            string hint = (stepMode ? nextKey + " 다음 단계 · Esc 멈춤" : "Esc 또는 " + stopKey + "로 멈춰요") + (controlSeparate ? " · 통제 분리" : "");
            var steps = m.Steps.Select(step => step.Copy()).ToList();
            foreach (MacroStep s in steps) if (s.Phrase >= 0) s.Text = phrases.Items[s.Phrase];
            MacroGuide guide = MacroGuide.On ? new MacroGuide(name) : null;   // 그림 설명서(켜 둔 때만) · 매크로 동작은 그대로
            bool showPreview = Store.GetBool("매크로미리보기", false);
            if (showPreview)
            {
                preview = new MacroPreviewForm(name, steps, automatic ? (Action)Stop : null);
                preview.Show();
            }
            FlagFx.CloseLingering();   // 효과 M: 앞 재생의 "재생 끝" 막대가 남아 있으면 바로 걷음
            doneSteps = 0; doneRounds = 0;
            resOk = resSkip = resFail = lastStepNo = 0; userStopped = false; resShow = !automatic && !stepMode;   // 8차 효과 M8-5·M8-6
            bar = new MacroBar(runningColor, true, automatic);
            if (automatic) bar.StopButton.Click += delegate { Stop(); };
            MacroBar badge = bar;
            badge.Say(name + " · 0 / " + steps.Count, hint, runningColor);
            if (!showPreview) badge.Show();
            double speed;
            if (!double.TryParse(m.Speed, NumberStyles.Float, CultureInfo.InvariantCulture, out speed)) speed = 1;
            int repeat = stepMode || automatic ? 1 : m.PlaybackCount(press != null), gap = m.Gap;
            if (repeat > 1) badge.Count(repeat);   // 효과 O: 반복 횟수를 정한 매크로는 막대에 남은 횟수
            int speedFloor = MacroSpeed.Floor;
            int minPause = ReadPause("매크로최소쉼", 300), maxPause = ReadPause("매크로최대쉼", 800);
            bool randomPause = Store.GetBool("매크로무작위쉼", false);
            AutoResetEvent advance = stepMode ? new AutoResetEvent(false) : null;
            lock (stepLock) nextStep = advance;
            DateTime started = DateTime.Now;
            bool humanFirst = hold == null && !stepMode && Store.GetBool("매크로사람우선", true);   // 누르고 있는 동안 도는 매크로·한 단계씩은 사용자 손이 원래 닿아 있어서 뺌
            bool watchHuman = humanFirst || controlSeparate;
            int humanWait = Math.Max(500, ReadPause("매크로사람우선대기", 1500));
            Func<bool> cancelled = delegate { return stop || (hold != null && hold.Released) || (automatic && Native.GetForegroundWindow() != automaticTarget); };
            MacroControlSession control = controlSeparate ? new MacroControlSession(m, name, automaticTarget, badge, ui, cancelled) : null;
            PlayFx.Begin(ui, steps.Count);   // 효과 B(재생 물결): 누를 자리 미리 보기 · 물결 · 몇 번째인지 점
            MacroNeonFx.Begin(ui, name);     // 연출 4(매크로 테두리 네온 + 클릭 물결 · 기본 꺼짐)

            player = new Thread(delegate()
            {
                var held = new HashSet<int>();
                var mouseHeld = new Dictionary<string, MacroStep>();
                long completed = 0;
                string status = "완료";
                string missNote = null;   // 12/9 못 찾아 건너뛴 첫 동작 — 끝날 때 한 번 까닭을 알려요
                bool bannerOn = false;   // 🤖 12/1 '봇 조작 중' 테두리·띠를 켰나(진짜 입력을 하는 동안만)
                try
                {
                    if (showPreview)
                    {
                        SleepUntilStop(3000, cancelled);
                        if (cancelled()) return;
                        ui.BeginInvoke((Action)delegate
                        {
                            ClosePreview();
                            if (!stop && !badge.IsDisposed) badge.Show();
                        });
                    }
                    if (Store.GetBool("매크로정밀타이머", true)) fineTimer = timeBeginPeriod(1) == 0;
                    if (watchHuman) { ui.Invoke((Action)delegate { HumanInput.Start(); }); Thread.Sleep(400); }   // 시작 단축키 떼는 손은 빼려고 잠깐 뒤부터
                    int minGap = ReadPause("매크로최소간격", 0);
                    if (hold == null && !stepMode) WaitForModifiers(cancelled);
                    bannerOn = hold == null && !stepMode;   // 누르고 있는 동안 도는·한 단계씩 매크로는 사용자 손이 원래 닿아 있어서 표시 안 함(위 humanFirst 와 같은 이유)
                    if (bannerOn) BotBannerKit.BotControl.Begin("척척 매크로", name, 60);
                    var random = randomPause ? new Random() : null;
                    Stopwatch progress = Stopwatch.StartNew();
                    if (endAt != null && forSeconds > 0) endAt = DateTime.Now.AddSeconds(forSeconds);   // 길이는 실제로 돌기 시작한 때부터
                    Func<bool> timeUp = delegate { return endAt != null && DateTime.Now >= endAt.Value; };
                    while (!cancelled() && (repeat == 0 || completed < repeat) && !(completed > 0 && timeUp()))
                    {
                        for (int i = 0; i < steps.Count; i++)
                        {
                            if (cancelled()) return;
                            MacroStep step = steps[i];
                            if (step.Off) { resSkip++; continue; }   // 9차 · 꺼 둔 단계는 건너뛰어요('건너뜀'으로 세요)
                            int times = step.CanRepeat ? Math.Max(1, step.Repeat) : 1;   // 12/7 ② 이 동작을 연달아 몇 번
                            for (int rep = 0; rep < times; rep++)
                            {
                            if (cancelled()) return;
                            lastStepNo = i + 1; bool stepSkipped = false;   // 8차 효과: 멈췄을 때 '몇 번째 동작'인지 · 건너뛴 동작 세기
                            // 12/7 ⑫ 빠르기: 대기시간에만 배율(빠르게는 하한 · '기다리기'는 느리게 할 때만 늘림) · 그림·글자 찾는 한도 시간은 안 곱함
                            int wait = step.Act == "wait" && (stepMode || speed <= 0 || speed >= 1) ? step.Wait : stepMode ? 0 :
                                speed <= 0 ? (step.IsKey || step.IsChord || step.Text != null ? 0 : 15) : MacroSpeed.Scale(step.Wait, step.Act == "wait", speed, speedFloor);
                            // 느린 PC: 앞 동작이 먹을 틈을 줘서 순서가 꼬이지 않게
                            if (minGap > 0 && !stepMode && step.Act != "wait" && !(completed == 0 && i == 0)) wait = Math.Max(wait, minGap);
                            if (stepMode || (completed == 0 && i == 0 && rep == 0) || wait >= 80 || progress.ElapsedMilliseconds >= 80)
                            {
                                badge.Say(name + " · " + (i + 1) + " / " + steps.Count + (times > 1 ? " (" + (rep + 1) + "/" + times + "번)" : ""), stepMode ? hint + " · " + step.Describe() : hint, runningColor);
                                progress.Restart();
                            }
                            // 효과 B: 몇 번째 동작인지 · 다음에 누를 자리 미리 보기(그림·글자를 찾는 동안엔 모두 걷음)
                            Point? spotAt = PlayFx.Spot(step);
                            if (step.Act == "img" || step.Act == "word") { PlayFx.Pause(); MacroNeonFx.Pause(); }
                            else { PlayFx.Step(i); MacroNeonFx.Resume(); if (spotAt != null && !(step.IsClick && step.AtCursor) && (stepMode || wait >= 100)) PlayFx.Preview(spotAt.Value, Cursor.Position); }
                            if (stepMode && rep == 0)
                            {
                                advance.WaitOne();
                                if (cancelled()) return;
                                if (physicalModifiers != null)
                                {
                                    var keysReleased = Stopwatch.StartNew();
                                    while (!cancelled() && physicalModifiers() && keysReleased.ElapsedMilliseconds < 2000)
                                        Thread.Sleep(15);
                                }
                            }
                            if (bannerOn && wait >= 5000) BotBannerKit.BotControl.End();   // 5초 넘게 쉬는 동안엔 조작이 아니라서 표시 끔(다시 입력할 때 켬)
                            SleepUntilStop(wait, cancelled);
                            if (cancelled()) return;
                            if (humanFirst && !controlSeparate && HumanInput.IdleMs < humanWait)   // 🙋 사용자가 마우스·키보드를 쓰는 중 → 손 뗄 때까지 기다림
                            {
                                PlayFx.HidePreview();
                                badge.Say(name + " · 잠깐 멈춤", "직접 쓰시는 중이라 기다려요 · 손 떼고 " + (humanWait / 1000.0).ToString("0.#") + "초 뒤 이어서", Color.FromArgb(120, 110, 40));
                                while (!cancelled() && HumanInput.IdleMs < humanWait) Thread.Sleep(50);
                                if (cancelled()) return;
                                if (bannerOn) BotBannerKit.BotControl.Begin("척척 매크로", name, 60);   // 손 뗀 걸 확인했으니 다시 표시
                                badge.Say(name + " · " + (i + 1) + " / " + steps.Count, hint, runningColor);
                                if (spotAt != null && !(step.IsClick && step.AtCursor)) PlayFx.Preview(spotAt.Value, Cursor.Position);
                            }
                            if (bannerOn) { if (!BotBannerKit.BotControl.IsOn) BotBannerKit.BotControl.Begin("척척 매크로", name, 60); else BotBannerKit.BotControl.Tick(); }
                            if (appKey.Length > 0 && (step.IsClick || step.Act == "img" || step.Act == "ldown" || step.Act == "rdown" || step.Act == "mdown") && !AppHasWindow(appKey))
                            {
                                status = "멈춤: '" + appLabel + "' 창이 없어요";
                                try { ui.BeginInvoke((Action)delegate { Toast.Show("'" + appLabel + "' 창이 사라져서 매크로를 멈췄어요. (" + (i + 1) + "번째 동작)"); }); } catch { }
                                return;
                            }
                            if (guide != null && completed == 0 && rep == 0) guide.Add(i, step);   // 누르기 직전 화면 한 장(첫 바퀴만)
                            if (control != null && step.Act != "word" && step.Act != "img" && step.Act != "wait")
                            {
                                if (!control.ExecuteStep(step, held, mouseHeld, ref status)) return;
                            }
                            else if (step.Text != null) Sender.Text(step.Text, cancelled);
                            else if (step.IsKey) { Sender.Key(step); if (step.Up) held.Remove(step.Vk); else held.Add(step.Vk); }
                            else if (step.IsChord) Sender.Chord(step);
                            else if (step.IsClick) { Point? hit = PlayFx.Spot(step); if (hit != null) { PlayFx.Ripple(hit.Value); MacroNeonFx.ClickRipple(hit.Value); } Sender.Click(step); }
                            else if (step.Act == "word")
                            {
                                // 12/6 '글자 보이면 클릭': 맨 앞 창에서 찾아 배경 누르기 → 안 되면 그 자리 왼쪽 클릭 · 못 찾으면 건너뛰고 이어감
                                // 12/16 (596) 누르기 전에 누를 자리를 잠깐 표시(마우스 통과 · 1.5초)
                                string word = step.Word;
                                string said = AutoPress.MacroWordRun(word, step.Data, cancelled, delegate(Point at)
                                {
                                    if (cancelled()) return false;
                                    if (control != null) return control.ClickPoint(at, ref status);
                                    MacroNeonFx.ClickRipple(at);
                                    Sender.Click(new MacroStep { Act = "lclick", X = at.X, Y = at.Y });
                                    return true;
                                }, step.Area, delegate(Rectangle r) { try { ui.BeginInvoke((Action)delegate { if (!FindFx.Found(r, word)) AutoPressSpot.Press(r, word); }); } catch { } }, false);
                                if (cancelled() || (control != null && control.Aborted)) return;
                                if (!said.StartsWith("✅"))
                                {
                                    stepSkipped = true;
                                    badge.Say(name + " · " + (i + 1) + " / " + steps.Count, said.Split('\n')[0], Color.FromArgb(120, 110, 40));
                                    Store.Log("매크로 '" + name + "' 글자 단계: " + said.Replace("\n", " "));
                                    if (said.StartsWith("⏱") && missNote == null) missNote = (i + 1) + "번째 동작: " + said;
                                }
                            }
                            else if (step.Act == "img")
                            {
                                // 12/7 ③ '그림 보이면 클릭': 등록한 작은 그림을 정한 범위에서 찾아 그 자리를 클릭 · 못 찾으면 건너뛰거나(기본) 멈춤 · 멈춤 키에 바로 반응
                                bool missed;
                                if (AutoPressSpot.Marks.Count > 0) { try { ui.BeginInvoke((Action)AutoPressSpot.Clear); } catch { } Thread.Sleep(60); }   // 누를 자리 표시가 그림 찾기에 안 비치게
                                string said = ImageFind.Run(step, cancelled,
                                    delegate { return !humanFirst || controlSeparate || HumanInput.IdleMs >= humanWait; },
                                    delegate(Point at) { if (control != null) { control.ClickPoint(at, ref status); return; } MacroNeonFx.ClickRipple(at); Sender.Click(new MacroStep { Act = "lclick", X = at.X, Y = at.Y }); }, out missed);
                                if (cancelled() || (control != null && control.Aborted)) return;
                                if (!said.StartsWith("✅"))
                                {
                                    stepSkipped = missed && step.Miss != 1;
                                    badge.Say(name + " · " + (i + 1) + " / " + steps.Count, said.Split('\n')[0], Color.FromArgb(120, 110, 40));
                                    Store.Log("매크로 '" + name + "' 그림 단계: " + said.Replace("\n", " "));
                                    if (missed && step.Miss != 1 && missNote == null) missNote = (i + 1) + "번째 동작: " + said;
                                }
                                if (missed && step.Miss == 1)
                                {
                                    status = "멈춤: 그림 ‘" + step.Word + "’을(를) 못 찾았어요 (" + (i + 1) + "번째 동작)";
                                    string msg = said;
                                    try { ui.BeginInvoke((Action)delegate { Toast.Show("그림을 못 찾아서 매크로를 멈췄어요. (" + (i + 1) + "번째 동작)\n" + msg); }); } catch { }
                                    return;
                                }
                            }
                            else if (step.Act != "wait")
                            {
                                if (step.Act == "ldown" || step.Act == "rdown" || step.Act == "mdown") { PlayFx.Ripple(new Point(step.X, step.Y)); MacroNeonFx.ClickRipple(new Point(step.X, step.Y)); }
                                Sender.Mouse(step);
                                if (step.Act == "ldown" || step.Act == "rdown" || step.Act == "mdown") mouseHeld[step.Act.Substring(0, 1)] = step;
                                if (step.Act == "lup" || step.Act == "rup" || step.Act == "mup") mouseHeld.Remove(step.Act.Substring(0, 1));
                            }
                            if (cancelled()) return;
                            if (stepSkipped) resSkip++; else resOk++;   // 8차 효과 M8-6: 잘 한 것 · 건너뛴 것
                            }   // 반복 횟수(rep)
                        }
                        completed++;
                        if (repeat > 1 && completed < repeat) { int left = repeat - (int)completed; try { ui.BeginInvoke((Action)delegate { badge.Count(left); }); } catch (InvalidOperationException) { } }   // 효과 O(화면 스레드에서만 숫자를 바꿔요)
                        if (repeat == 0 || completed < repeat)
                        {
                            int pause = randomPause ? ChoosePause(random, minPause, maxPause) : gap;
                            if (bannerOn && pause >= 5000) BotBannerKit.BotControl.End();
                            if (pause >= 3000)
                            {
                                DateTime until = DateTime.Now.AddMilliseconds(pause);
                                if (endAt != null && endAt.Value < until) until = endAt.Value;
                                Interlocked.Exchange(ref restUntil, until.Ticks);
                                if (Resting != null) try { ui.BeginInvoke(Resting); } catch (InvalidOperationException) { }
                            }
                            SleepUntilStop(pause, delegate { return cancelled() || timeUp(); });
                            Interlocked.Exchange(ref restUntil, 0);
                        }
                    }
                }
                catch (Exception e) { status = "실패: " + e.Message; Store.Log("매크로 " + e); }
                finally
                {
                    try
                    {
                        if (control != null) control.ReleaseHeld(held, mouseHeld);
                        else
                        {
                            foreach (int vk in held) Sender.Key(new MacroStep { IsKey = true, Vk = vk, Up = true });
                            foreach (var item in mouseHeld)
                            {
                                Point point = Cursor.Position;
                                Sender.Mouse(new MacroStep { X = point.X, Y = point.Y, Act = item.Key + "up" });
                            }
                        }
                    }
                    catch (Exception e) { status = "실패: " + e.Message; Store.Log("매크로 입력 정리 " + e); }
                    if (guide != null && guide.Count > 0)   // 그림 설명서 저장(끝·멈춤 어느 쪽이든 찍은 데까지)
                    {
                        string saved = guide.Save(MacroGuide.Folder());
                        try { ui.BeginInvoke((Action)delegate { Toast.Show(saved != null ? "그림 설명서를 저장했어요 (" + guide.Count + "장).\n" + saved : "그림 설명서를 저장하지 못했어요."); }); } catch { }
                    }
                    if (bannerOn) BotBannerKit.BotControl.End();   // 🤖 끝·멈춤·실패 어느 쪽이든 표시 끔
                    PlayFx.End();   // 효과 B 걷기
                    MacroNeonFx.End();   // 연출 4 걷기
                    if (missNote != null) { string told = missNote; try { ui.BeginInvoke((Action)delegate { Toast.Show(told); }); } catch { } }
                    if (fineTimer) { timeEndPeriod(1); fineTimer = false; }
                    if (watchHuman) try { ui.BeginInvoke((Action)delegate { HumanInput.Stop(); }); } catch { }
                    if (status == "완료" && cancelled() && (repeat == 0 || completed < repeat)) status = "중지";
                    userStopped = status == "중지" && stop;                                   // 8차 효과 M8-5: 직접 멈춘 것(Esc·멈춤 단축키)
                    if (status.StartsWith("멈춤") || status.StartsWith("실패")) resFail = 1;   // 8차 효과 M8-6: 중간에 멈추거나 실패한 동작 1개
                    if (resFail == 1 && !automatic) FailShake.Raise("매크로를 못 끝냈어요" + (lastStepNo > 0 ? " · " + lastStepNo + "번째 단계에서 멈춤" : ""));   // 12/19 실패 도리도리(직접 시작한 매크로만)
                    MacroRunLog.Append(started, name, completed, status);
                    doneRounds = (int)completed; doneSteps = status == "완료" && !automatic && completed > 0 && steps.Count > 0 ? steps.Count : 0;   // 효과 M
                    lock (stepLock)
                    {
                        nextStep = null;
                        if (advance != null) advance.Dispose();
                    }
                    try { ui.BeginInvoke((Action)Finished); } catch (InvalidOperationException) { }
                }
            });
            player.IsBackground = true;
            player.Start();
        }

        [DllImport("winmm.dll")] static extern uint timeBeginPeriod(uint ms);
        [DllImport("winmm.dll")] static extern uint timeEndPeriod(uint ms);
        volatile bool fineTimer;   // 실행 중에만 Windows 타이머를 1ms로 (끝나면 되돌림)

        // 그 프로그램의 보이는 창이 하나라도 있는지 (0.5초 동안 기억)
        static string appCacheKey; static bool appCacheHas; static long appCacheAt = -10000;
        internal static bool AppHasWindow(string processName)
        {
            long now = Environment.TickCount;
            if (processName == appCacheKey && now - appCacheAt < 500) return appCacheHas;
            bool has = false;
            foreach (Process p in Process.GetProcessesByName(processName))
            {
                try { if (!has && p.MainWindowHandle != IntPtr.Zero) has = true; } catch { }
                p.Dispose();
            }
            appCacheKey = processName; appCacheHas = has; appCacheAt = now;
            return has;
        }

        internal static int ReadPause(string key, int fallback)
        {
            int value;
            return int.TryParse(Store.Get(key, ""), out value) ? Math.Max(0, Math.Min(60000, value)) : fallback;
        }

        internal static int ChoosePause(Random random, int minimum, int maximum)
        {
            return random.Next(Math.Min(minimum, maximum), Math.Max(minimum, maximum) + 1);
        }

        public bool AwaitingStep { get { lock (stepLock) return nextStep != null && preview == null && !stop; } }

        public void NextStep()
        {
            lock (stepLock) { if (nextStep != null && preview == null) nextStep.Set(); }
        }

        void ClosePreview()
        {
            if (preview == null) return;
            preview.Dispose();
            preview = null;
        }

        void WaitForModifiers(Func<bool> cancelled)
        {
            Stopwatch elapsed = Stopwatch.StartNew();
            while (!cancelled() && elapsed.ElapsedMilliseconds < 2000 &&
                (Native.Down((int)Keys.ControlKey) || Native.Down((int)Keys.Menu) || Native.Down((int)Keys.ShiftKey) ||
                Native.Down((int)Keys.LWin) || Native.Down((int)Keys.RWin))) Thread.Sleep(10);
            SleepUntilStop(30, cancelled);
        }

        void SleepUntilStop(int ms, Func<bool> cancelled)
        {
            if (ms <= 0) return;
            Stopwatch elapsed = Stopwatch.StartNew();
            long remaining;
            while (!cancelled() && (remaining = ms - elapsed.ElapsedMilliseconds) > 0) Thread.Sleep((int)Math.Min(15, remaining));
        }

        public void Stop()
        {
            stop = true;
            lock (stepLock) { if (nextStep != null) nextStep.Set(); }
        }

        public void ShutDown()
        {
            Stop();
            if (Recording)
            {
                onRecorded = null;
                StopRecording(false);
            }
            if (player != null) player.Join(250);
            ClosePreview();
            if (bar != null) { bar.Close(); bar = null; }
        }

        void Finished()
        {
            ClosePreview();
            if (bar != null)
            {
                MacroBar done = bar; bar = null;
                Rectangle barBounds = Rectangle.Empty;
                try { if (!done.IsDisposed) barBounds = done.Bounds; } catch { }
                if (doneSteps > 0 && !done.IsDisposed) FlagFx.Finish(done, doneSteps, doneRounds);   // 효과 M: 잘 끝났을 때만 "재생 끝" 깃발
                else done.Close();
                // 8차 효과: 직접 멈췄으면 멈춤 표시(M8-5) · 끝났으면 성공·건너뜀·실패 막대(M8-6) — 둘 다 마우스를 막지 않고 곧 사라져요
                if (resShow && !barBounds.IsEmpty)
                {
                    if (userStopped) StopMarkFx.Play(barBounds, lastStepNo);
                    else ResultBarsFx.Play(barBounds, resOk, resSkip, resFail);
                }
            }
            ActiveMacro = null;
            Playing = false;
            Sounds.Play("소리.매크로끝", "끄기");
        }
    }

    // ───────────────────────── 금액 숫자 넣는 창 ─────────────────────────
    public class MoneyInputForm : Form
    {
        TextBox box;
        Label preview, hangul;
        Action<string, bool> done;
        bool finished;
        public MoneyInputForm(string start, Action<string, bool> done)
        {
            this.done = done;
            Text = "금액 한글로 바꾸기"; FormBorderStyle = FormBorderStyle.FixedToolWindow; TopMost = true; ShowInTaskbar = false; KeyPreview = true;
            StartPosition = FormStartPosition.Manual; BackColor = Theme.Back; Font = Theme.Font(10.5f);
            ClientSize = new Size(530, 280);
            Point c = Cursor.Position;
            Rectangle wa = Screen.FromPoint(c).WorkingArea;
            Location = new Point(Math.Min(Math.Max(wa.Left, c.X - 60), wa.Right - Width), Math.Min(Math.Max(wa.Top, c.Y + 18), wa.Bottom - Height));

            Label step1 = new Label { Text = "① 아래 입력칸에 금액 숫자를 넣어 주세요", Font = Theme.Bold(11f), ForeColor = Theme.Ink, Bounds = new Rectangle(18, 14, 460, 24) };
            Label sub = new Label { Text = "숫자만 넣으면 돼요. 쉼표는 있어도 괜찮아요. 예: 1500000 또는 1,500,000", ForeColor = Theme.Sub, Font = Theme.Font(9f), Bounds = new Rectangle(18, 38, 460, 18) };
            Panel frame = new Panel { Bounds = new Rectangle(18, 60, 464, 48), BackColor = Theme.Accent, Padding = new Padding(3) };
            box = new TextBox { Dock = DockStyle.Fill, Font = Theme.Bold(18f), BorderStyle = BorderStyle.None, TextAlign = HorizontalAlignment.Right, Text = start ?? "" };
            Panel inner = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Panel, Padding = new Padding(10, 8, 10, 4) };
            inner.Controls.Add(box); frame.Controls.Add(inner);
            Label step2 = new Label { Text = "② 이렇게 바뀌어요", Font = Theme.Bold(11f), ForeColor = Theme.Ink, Bounds = new Rectangle(18, 118, 460, 24) };
            preview = new Label { Font = Theme.Bold(12f), ForeColor = Theme.AccentText, Bounds = new Rectangle(18, 144, 464, 50), BackColor = Theme.Panel, Padding = new Padding(8, 6, 8, 6) };
            hangul = new Label { ForeColor = Theme.Sub, Font = Theme.Font(9f), Bounds = new Rectangle(18, 196, 464, 18) };
            new ToolTip().SetToolTip(preview, "금액을 한글로 적을 때 써요. 숫자를 넣으면 '일백·일천·일원'처럼 '일'을 붙여 바꿔 줘요. (설정 › 날짜·금액·계산 › 금액 한글에서 끌 수 있어요)");
            Button paste = Ui.MainButton("③ 글 쓰던 곳에 넣기 (Enter)", new Rectangle(18, 224, 240, 42));
            Button copy = Ui.SubButton("복사만 하기", new Rectangle(264, 224, 128, 42));
            Button close = Ui.SubButton("닫기 (Esc)", new Rectangle(398, 224, 114, 42));
            paste.Click += delegate { Finish(true); };
            copy.Click += delegate { Finish(false); };
            close.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            close.Click += delegate { Close(); };
            box.TextChanged += delegate { Update2(); };
            box.KeyPress += delegate(object s, KeyPressEventArgs e)
            {
                char ch = e.KeyChar;
                if (!(char.IsDigit(ch) || ch == ',' || ch == '\b' || char.IsControl(ch))) e.Handled = true;   // 숫자만 받음
            };
            Controls.AddRange(new Control[] { step1, sub, frame, step2, preview, hangul, paste, copy, close });
            Shown += delegate { box.Focus(); box.SelectAll(); };
            Update2();
        }

        string Result()
        {
            long n;
            return Money.TryParse(box.Text, out n) ? Money.MakeForInput(n) : null;
        }

        void Update2()
        {
            string r = Result();
            preview.Text = r ?? "(숫자를 넣으면 여기에 바로 보여요)";
            preview.ForeColor = r != null ? Theme.AccentText : Theme.Sub;
            long n;
            hangul.Text = Money.TryParse(box.Text, out n) ? "읽는 법: " + Money.Hangul(n, Money.AutoIl) + " 원" : "";
        }

        void Finish(bool paste)
        {
            string r = Result();
            if (r == null) { box.Focus(); preview.Text = "숫자를 먼저 넣어 주세요"; preview.ForeColor = Theme.Tone(Color.FromArgb(200, 50, 40)); return; }
            if (finished) return;
            finished = true;
            Close();
            done(r, paste);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Enter) { Finish(true); return true; }
            if (keyData == (Keys.Control | Keys.Enter)) { Finish(false); return true; }
            if (keyData == Keys.Escape) { Close(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }





    internal static class LocalPackages
    {
        const string SettingsMarker = "CHEOK-SETTINGS-1", MacroMarker = "CHEOK-MACROS-1";
        static string[] ReadChecked(string file, string marker)
        {
            if (new FileInfo(file).Length > 8 * 1024 * 1024) throw new FormatException("파일이 8MB보다 커요.");
            string[] lines = File.ReadAllLines(file, Encoding.UTF8);
            if (lines.Length == 0 || lines[0] != marker) throw new FormatException("척척 도우미 파일 형식을 확인해 주세요.");
            return lines.Skip(1).ToArray();
        }
        static bool Portable(string value)
        {
            return !System.Text.RegularExpressions.Regex.IsMatch(value, @"(?i)[a-z]:[\\/]|\\\\|(?:file:/{2,}|%[A-Z_]+%[\\/])");
        }
        static bool Allowed(string key)
        {
            if (key.StartsWith("단축키.", StringComparison.Ordinal)) return Hotkeys.ById(key.Substring(4)) != null;
            if (key.StartsWith("기능.", StringComparison.Ordinal)) return FeatureSwitch.Items.Any(item => key == "기능." + item.Id);
            return new[] { "클립보드되돌리기","문장입력상태맞춤","녹화빨간테두리","녹화클릭합치기","매크로클릭번호","매크로미리보기","매크로단계실행","매크로무작위쉼",
                "매크로최소쉼","매크로최대쉼","캡처뒤편집","캡처.모자이크단추","캡처.지연단추","꺼짐방지.화면","캡처파일형식","캡처파일저장","캡처미리보기","캡처십자선","형광펜색","형광펜굵기","형광펜진하기",
                "날짜모양","날짜시각모양","금액모양","금액일붙이기","금액넣기일자동","숫자단위사용","날짜계산사용","공문내역서틀사용","등록공휴일제외",
                "알림소리","소리.알림","다시알림분","윈도우키안내","창불투명도","일일사용기록" }.Contains(key);
        }
        internal static void ImportSettings(string file)
        {
            var values = new Dictionary<string, string>();
            foreach (string line in ReadChecked(file, SettingsMarker))
            {
                int separator = line.IndexOf('=');
                if (separator <= 0 || !Allowed(line.Substring(0, separator)) || !Portable(line.Substring(separator + 1)))
                    throw new FormatException("지원하지 않는 항목이나 경로가 들어 있어요.");
                values.Add(line.Substring(0, separator), line.Substring(separator + 1));
            }
            ApplySettings(values);
        }

        static void ApplySettings(Dictionary<string, string> values)
        {
            string enabled, sound;
            if (values.TryGetValue("알림소리", out enabled) && enabled == "1" &&
                (!values.TryGetValue("소리.알림", out sound) || sound == "끄기"))
                values["소리.알림"] = "별표";
            Store.MigrateAlarmSound(values);
            // 두 항목이 모두 없는 예전 백업에서는 지금 고른 소리를 유지해요.
            Store.ApplyPortable(values, key => Allowed(key) && (key != "소리.알림" || values.ContainsKey(key)));
        }

        // ── 설정 + 문장·실행목록·알리미를 파일 하나로 (다른 PC로 옮기기) ──
        const string AllMarker = "CHEOK-ALL-1", FileTag = "@@파일 ", SettingsTag = "@@설정";
        internal static readonly string[] AllFiles = { "문장.txt", "문장그룹.txt", "실행목록.txt", "알리미.txt" };

        // srcDir 가 있으면 지금 폴더 대신 그 폴더(예전 척척의 data)를 읽어요 — 읽기만 해요(12/17 지난 설정 불러오기)
        internal static void ExportAll(string file, string srcDir = null)
        {
            Func<string, string[]> read = srcDir == null ? (Func<string, string[]>)Store.ReadLines : (n => OldSettingsFiles.Lines(srcDir, n));
            var lines = new List<string> { AllMarker, SettingsTag };
            lines.AddRange(read("settings.txt").Where(line =>
            {
                int separator = line.IndexOf('=');
                if (separator <= 0) return false;
                string key = line.Substring(0, separator);
                return key != "알림소리" && key != "소리.알림" && Allowed(key) && Portable(line.Substring(separator + 1));
            }));
            string sound = Store.Get("소리.알림", "별표");
            if (srcDir != null)
            {
                var old = read("settings.txt").Where(l => l.IndexOf('=') > 0).ToDictionary(l => l.Substring(0, l.IndexOf('=')), l => l.Substring(l.IndexOf('=') + 1), StringComparer.Ordinal);
                string v;
                sound = old.TryGetValue("소리.알림", out v) ? v : (old.TryGetValue("알림소리", out v) && v != "1" ? "끄기" : "별표");
            }
            if (!Sounds.Names.Contains(sound)) sound = "끄기";
            // 같은 파일을 읽는 이전 버전은 켜짐 체크로 무음을 적용해요.
            lines.Add("소리.알림=" + sound);
            lines.Add("알림소리=" + (sound == "끄기" ? "0" : "1"));
            foreach (string name in AllFiles)
            {
                if (!File.Exists(Path.Combine(srcDir ?? Store.Dir, name))) continue;
                lines.Add(FileTag + name);
                lines.AddRange(read(name).Where(l => !l.StartsWith("@@", StringComparison.Ordinal)));
            }
            File.WriteAllLines(file, lines, new UTF8Encoding(true));
        }

        // 가져오기 전에 지금 것을 data\가져오기전_백업\ 에 같은 모양으로 남겨요. 돌아가는 길 = 그 파일을 다시 불러오기.
        internal static string ImportAll(string file)
        {
            var values = new Dictionary<string, string>();
            var files = new Dictionary<string, IEnumerable<string>>();
            List<string> current = null;
            bool inSettings = false;
            foreach (string line in ReadChecked(file, AllMarker))
            {
                if (line == SettingsTag) { inSettings = true; current = null; continue; }
                if (line.StartsWith(FileTag, StringComparison.Ordinal))
                {
                    string name = line.Substring(FileTag.Length);
                    if (!AllFiles.Contains(name) || files.ContainsKey(name)) throw new FormatException("모르는 파일 이름이 들어 있어요: " + name);
                    current = new List<string>(); files.Add(name, current); inSettings = false; continue;
                }
                if (current != null) { current.Add(line); continue; }
                if (!inSettings) throw new FormatException("척척 도우미 파일 형식을 확인해 주세요.");
                int separator = line.IndexOf('=');
                if (separator <= 0) continue;
                string key = line.Substring(0, separator), value = line.Substring(separator + 1);
                if (Allowed(key) && Portable(value)) values[key] = value;   // 이 PC에 없는 항목은 조용히 건너뛰어요
            }
            if (files.Count == 0 && values.Count == 0) throw new FormatException("가져올 내용이 없어요.");
            string backupDir = Path.Combine(Store.Dir, "가져오기전_백업");
            Directory.CreateDirectory(backupDir);
            string backup = Path.Combine(backupDir, DateTime.Now.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".cheokall");
            ExportAll(backup);
            Store.ApplyFileSet(files);
            ApplySettings(values);
            return backup;
        }

        internal static void ExportMacros(string file, MacroBook book)
        {
            var lines = new List<string> { MacroMarker };
            for (int i = 0; i < book.Items.Length; i++)
            {
                Macro m = book.Items[i];
                lines.Add(String.Join("\t", "M", i.ToString(), Store.Escape(m.Name), m.Repeat.ToString(), m.Speed,
                    m.Gap.ToString(), Store.Escape(m.Hotkey), m.MouseButton.ToString(), ((int)m.Mode).ToString(), Store.Escape(m.AppName))
                    + (m.Mode == MacroRepeatMode.Duration || m.Mode == MacroRepeatMode.Until || m.ControlSeparate ? "\t" + m.RepeatSeconds + "\t" + m.UntilMinute : "")
                    + MacroControl.ExportSuffix(m));
                foreach (MacroStep step in m.Steps) lines.Add("S\t" + step.Save());
            }
            File.WriteAllLines(file, lines, new UTF8Encoding(true));
        }
        internal static MacroBook ReadMacros(string file)
        {
            var book = new MacroBook();
            var used = new HashSet<int>();
            Macro current = null;
            foreach (string line in ReadChecked(file, MacroMarker))
            {
                if (line.StartsWith("M\t"))
                {
                    string[] p = line.Split('\t');
                    int slot, repeat, gap, mouse, mode, seconds = 600, until = 18 * 60;
                    bool separate = false;
                    if ((p.Length != 10 && p.Length != 12 && p.Length != 13) || (p.Length >= 12 && (!Int32.TryParse(p[10], out seconds) || seconds < 1 || seconds > 360000
                            || !Int32.TryParse(p[11], out until) || until < 0 || until >= 1440))
                        || (p.Length == 13 && p[12] != "0" && p[12] != "1")
                        || !Int32.TryParse(p[1], out slot) || slot < 0 || slot >= 10 || !used.Add(slot)
                        || !Int32.TryParse(p[3], out repeat) || repeat < 0 || repeat > 100000 || !new[] {"0","0.5","1","2","4","8"}.Contains(p[4])
                        || !Int32.TryParse(p[5], out gap) || gap < 0 || !Int32.TryParse(p[7], out mouse) || mouse < 0 || mouse > 2
                        || !Int32.TryParse(p[8], out mode) || mode < 0 || mode > 5) throw new FormatException("매크로 자리 정보를 확인해 주세요.");
                    separate = p.Length == 13 && p[12] == "1";
                    current = new Macro { Name = Store.Unescape(p[2]), Repeat = repeat, Speed = p[4], Gap = gap, Hotkey = Store.Unescape(p[6]),
                        MouseButton = mouse, Mode = (MacroRepeatMode)mode, AppName = Store.Unescape(p[9]), RepeatSeconds = seconds, UntilMinute = until, ControlSeparate = separate };
                    book.Items[slot] = current;
                }
                else if (line.StartsWith("S\t") && current != null)
                {
                    if (line.Length < 5 || current.Steps.Count >= 20000) throw new FormatException("매크로 동작 수가 너무 많아요.");
                    MacroStep step = MacroStep.Load(line.Substring(2));
                    if (step == null || step.Wait < 0 || (step.IsKey && (step.Vk < 1 || step.Vk > 254))
                        || (!step.IsKey && !step.IsChord && step.Text == null && !step.IsClick
                            && !new[] {"wait","word","img","ldown","lup","rdown","rup","mdown","mup","wheel"}.Contains(step.Act)))
                        throw new FormatException("지원하지 않는 매크로 동작이 있어요.");
                    current.Steps.Add(step);
                }
                else throw new FormatException("매크로 파일 형식을 확인해 주세요.");
            }
            if (used.Count != 10) throw new FormatException("매크로 자리 열 개가 모두 있어야 해요.");
            return book;
        }
    }

    // ───────────────────────── 🔎 사진 맞추기 · 창 제목 목록 ('조건 자동 누르기'가 씀) ─────────────────────────
    // 사진을 5가지 크기로 화면에 맞춰 보고 닮은 정도(TM_CCOEFF_NORMED와 같은 식)가 기준 이상이면 찾은 것으로 봐요. 무늬 없는 사진은 안 써요.
    internal static class PicMatch
    {
        internal sealed class Pic { public string Name; public byte[] Px; public int W, H; internal Dictionary<double, byte[]> Cache = new Dictionary<double, byte[]>(); }
        [StructLayout(LayoutKind.Sequential)] struct WRect { public int L, T, R, B; }
        delegate bool EnumProc(IntPtr h, IntPtr l);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc cb, IntPtr l);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out WRect r);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int val, int size);

        internal static readonly double[] Scales = { 1.0, 0.9, 1.1, 0.8, 1.25 };
        internal const double MinStd = 8.0;             // 무늬가 거의 없는 사진은 아무 데나 눌러서 뺌

        // 규칙에서 창을 고를 수 있게: 지금 보이는 다른 프로그램 창 제목
        internal static List<string> OpenWindowTitles()
        {
            var res = new List<string>();
            uint me = (uint)System.Diagnostics.Process.GetCurrentProcess().Id;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                uint pid; int cloaked = 0; WRect r;
                GetWindowThreadProcessId(h, out pid);
                if (pid == me || !IsWindowVisible(h)) return true;
                try { DwmGetWindowAttribute(h, 14, out cloaked, 4); } catch { }
                if (cloaked != 0 || !GetWindowRect(h, out r) || (!IsIconic(h) && (r.R - r.L < 200 || r.B - r.T < 150))) return true;
                var sb = new StringBuilder(256);
                if (GetWindowText(h, sb, 256) <= 0) return true;
                string t = sb.ToString().Trim();
                if (t.Length > 0 && t != "Program Manager" && !res.Contains(t)) res.Add(t);
                return res.Count < 25;
            }, IntPtr.Zero);
            return res;
        }

        internal static bool IsUsable(byte[] gray) { return Std(gray) >= MinStd; }

        // ── 그림 계산 (OpenCV 없이: 회색 변환 · 크기 맞추기 · 닮은 정도(TM_CCOEFF_NORMED와 같은 식)) ──
        internal static byte[] ToGray(Bitmap b, out int w, out int h)
        {
            w = b.Width; h = b.Height;
            byte[] g = new byte[w * h];
            BitmapData d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                byte[] row = new byte[w * 4];
                for (int y = 0; y < h; y++)
                {
                    Marshal.Copy(new IntPtr(d.Scan0.ToInt64() + (long)y * d.Stride), row, 0, w * 4);
                    int o = y * w;
                    for (int x = 0; x < w; x++) { int i = x * 4; g[o + x] = (byte)((row[i + 2] * 77 + row[i + 1] * 150 + row[i] * 29) >> 8); }
                }
            }
            finally { b.UnlockBits(d); }
            return g;
        }

        internal static double Std(byte[] g)
        {
            if (g.Length == 0) return 0;
            double s = 0, q = 0;
            for (int i = 0; i < g.Length; i++) { s += g[i]; q += (double)g[i] * g[i]; }
            double m = s / g.Length;
            return Math.Sqrt(Math.Max(0, q / g.Length - m * m));
        }

        static byte[] Resize(byte[] s, int w, int h, int nw, int nh)
        {
            byte[] d = new byte[nw * nh];
            double fx = (double)w / nw, fy = (double)h / nh;
            for (int y = 0; y < nh; y++)
            {
                double sy = (y + 0.5) * fy - 0.5; int y0 = (int)Math.Floor(sy); double wy = sy - y0;
                int ya = Math.Max(0, Math.Min(h - 1, y0)), yb = Math.Max(0, Math.Min(h - 1, y0 + 1));
                for (int x = 0; x < nw; x++)
                {
                    double sx = (x + 0.5) * fx - 0.5; int x0 = (int)Math.Floor(sx); double wx = sx - x0;
                    int xa = Math.Max(0, Math.Min(w - 1, x0)), xb = Math.Max(0, Math.Min(w - 1, x0 + 1));
                    double v = (s[ya * w + xa] * (1 - wx) + s[ya * w + xb] * wx) * (1 - wy) + (s[yb * w + xa] * (1 - wx) + s[yb * w + xb] * wx) * wy;
                    d[y * nw + x] = (byte)Math.Max(0, Math.Min(255, (int)(v + 0.5)));
                }
            }
            return d;
        }

        static byte[] Down(byte[] s, int w, int h, int f, out int dw, out int dh)
        {
            dw = w / f; dh = h / f;
            byte[] d = new byte[dw * dh]; int div = f * f;
            for (int y = 0; y < dh; y++)
                for (int x = 0; x < dw; x++)
                {
                    int sum = 0;
                    for (int j = 0; j < f; j++) { int o = (y * f + j) * w + x * f; for (int i = 0; i < f; i++) sum += s[o + i]; }
                    d[y * dw + x] = (byte)(sum / div);
                }
            return d;
        }

        static double[] ZeroMean(byte[] t, out double norm)
        {
            double m = 0; for (int i = 0; i < t.Length; i++) m += t[i];
            m /= t.Length;
            double[] z = new double[t.Length]; norm = 0;
            for (int i = 0; i < t.Length; i++) { z[i] = t[i] - m; norm += z[i] * z[i]; }
            return z;
        }

        static double NccAt(byte[] s, int sw, double[] tz, double tnorm, int tw, int th, int x, int y)
        {
            double S = 0, Q = 0, D = 0;
            for (int j = 0; j < th; j++)
            {
                int o = (y + j) * sw + x, to = j * tw;
                for (int i = 0; i < tw; i++) { double v = s[o + i]; S += v; Q += v * v; D += v * tz[to + i]; }
            }
            double n = tw * th, var = Q - S * S / n;
            if (var <= 1e-6 || tnorm <= 1e-6) return 0;
            return D / Math.Sqrt(var * tnorm);
        }

        // 한 크기의 사진을 화면에서 찾아 가장 닮은 곳(왼쪽 위)과 점수를 돌려줌 · 작게 줄여 대충 찾고 → 후보만 원래 크기로 정밀 확인
        static double MatchOne(byte[] scr, int sw, int sh, byte[] t, int tw, int th, out int bx, out int by)
        {
            bx = 0; by = 0;
            if (tw > sw || th > sh || tw < 8 || th < 8) return 0;
            int f = Math.Max(1, Math.Min(4, Math.Min(tw, th) / 8));
            double tnorm; double[] tz = ZeroMean(t, out tnorm);
            if (f == 1)
            {
                double bs = 0; int px = 0, py = 0;
                for (int y = 0; y + th <= sh; y++) for (int x = 0; x + tw <= sw; x++) { double sc = NccAt(scr, sw, tz, tnorm, tw, th, x, y); if (sc > bs) { bs = sc; px = x; py = y; } }
                bx = px; by = py; return bs;
            }
            var cand = new List<int[]>(); var candScore = new List<double>();
            int dw, dh, ctw, cth;
            byte[] ds = Down(scr, sw, sh, f, out dw, out dh);
            byte[] dt = Down(t, tw, th, f, out ctw, out cth);
            double cn; double[] cz = ZeroMean(dt, out cn);
            int W1 = dw + 1;
            long[] I = new long[W1 * (dh + 1)], I2 = new long[W1 * (dh + 1)];
            for (int y = 0; y < dh; y++)
            {
                long rs = 0, rq = 0;
                for (int x = 0; x < dw; x++)
                {
                    int v = ds[y * dw + x]; rs += v; rq += (long)v * v;
                    I[(y + 1) * W1 + x + 1] = I[y * W1 + x + 1] + rs; I2[(y + 1) * W1 + x + 1] = I2[y * W1 + x + 1] + rq;
                }
            }
            double cnn = ctw * cth; double thr = 0.55;
            for (int y = 0; y + cth <= dh; y++)
                for (int x = 0; x + ctw <= dw; x++)
                {
                    double S = I[(y + cth) * W1 + x + ctw] - I[y * W1 + x + ctw] - I[(y + cth) * W1 + x] + I[y * W1 + x];
                    double Q = I2[(y + cth) * W1 + x + ctw] - I2[y * W1 + x + ctw] - I2[(y + cth) * W1 + x] + I2[y * W1 + x];
                    double var = Q - S * S / cnn;
                    if (var <= 1e-6) continue;
                    double D = 0;
                    for (int j = 0; j < cth; j++) { int o = (y + j) * dw + x, to = j * ctw; for (int i = 0; i < ctw; i++) D += ds[o + i] * cz[to + i]; }
                    double sc = D / Math.Sqrt(var * cn);
                    if (sc < thr) continue;
                    int near = -1;
                    for (int k = 0; k < cand.Count; k++) if (Math.Abs(cand[k][0] - x) <= 2 && Math.Abs(cand[k][1] - y) <= 2) { near = k; break; }
                    if (near >= 0) { if (sc > candScore[near]) { cand[near] = new[] { x, y }; candScore[near] = sc; } continue; }
                    cand.Add(new[] { x, y }); candScore.Add(sc);
                    if (cand.Count > 6) { int mi = 0; for (int k = 1; k < cand.Count; k++) if (candScore[k] < candScore[mi]) mi = k; cand.RemoveAt(mi); candScore.RemoveAt(mi); }
                }
            double best = 0;
            for (int k = 0; k < cand.Count; k++)
            {
                int cx = cand[k][0] * f, cy = cand[k][1] * f;
                for (int dy = -f - 1; dy <= f + 1; dy++)
                    for (int dx = -f - 1; dx <= f + 1; dx++)
                    {
                        int x = cx + dx, y = cy + dy;
                        if (x < 0 || y < 0 || x + tw > sw || y + th > sh) continue;
                        double sc = NccAt(scr, sw, tz, tnorm, tw, th, x, y);
                        if (sc > best) { best = sc; bx = x; by = y; }
                    }
            }
            return best;
        }

        // 🔎 판정: 화면(회색)에서 사진을 5가지 크기로 찾아 가장 닮은 정도가 need 이상이면 true + 가운데 좌표
        internal static bool Judge(byte[] scr, int sw, int sh, Pic p, double need, out double score, out Point center)
        {
            score = 0; center = Point.Empty; bool any = false;
            foreach (double s in Scales)
            {
                int tw = s == 1.0 ? p.W : (int)Math.Round(p.W * s), th = s == 1.0 ? p.H : (int)Math.Round(p.H * s);
                byte[] t;
                if (s == 1.0) t = p.Px;
                else if (!p.Cache.TryGetValue(s, out t)) { t = Resize(p.Px, p.W, p.H, tw, th); p.Cache[s] = t; }
                int bx, by;
                double sc = MatchOne(scr, sw, sh, t, tw, th, out bx, out by);
                if (sc > score) { score = sc; center = new Point(bx + tw / 2, by + th / 2); any = true; }
            }
            return any && score >= need;
        }
    }

    internal static class FeatureSwitch
    {
        internal sealed class Item
        {
            internal readonly string Id, Label;
            internal Item(string id, string label) { Id = id; Label = label; }
        }
        internal static readonly Item[] Items = {
            new Item("phrases","문장 넣기·검색"), new Item("memo","빠른 메모"), new Item("text","글 정리·줄 번호"),
            new Item("run","빠른 실행"), new Item("screen","캡처"), new Item("highlight","형광펜"),
            new Item("windows","창 도구"), new Item("format","날짜·금액·계산"), new Item("alarms","알리미"), new Item("macro","매크로"),
            new Item("ocr","글자 뽑기"), new Item("pin","화면에 고정(압정)"), new Item("wheel","원형 퀵 휠")
        };
        internal static bool On(string id) { return id == null || Store.GetBool("기능." + id, true); }
        internal static string ForKey(string key)
        {
            if (key == "quick_memo") return "memo";
            if (key == "text_tools" || key == "hangul_fix" || key == "symbol_pick" || key == "paste_plain") return "text";
            if (key == "highlight") return "highlight";
            if (key == "capture_ocr") return "ocr";   // 12/19 대시보드 카드: 글자 뽑기·압정·퀵 휠도 따로 켜고 꺼요
            if (key == "capture_pin") return "pin";
            if (key == "quick_wheel") return "wheel";
            if (key == "mouse_coords") return "macro";
            if (key.StartsWith("phrase_")) return "phrases";
            if (key.StartsWith("run_")) return "run";
            if (key.StartsWith("capture") || key == "magnifier") return "screen";
            if (key.StartsWith("win_")) return "windows";
            if (key.StartsWith("macro_")) return "macro";
            if (key == "date" || key == "datetime" || key == "date_calc" || key == "money" || key == "unit_convert" || key == "template_fill") return "format";
            return null;
        }
    }

    // 기능별 사용 횟수 (트레이 '자주 쓰는 기능'에 써요 · 기능 이름과 횟수만 남겨요)
    internal static class FeatureCount
    {
        const string FileName = "기능사용횟수.txt";
        static Dictionary<string, int> counts;
        static void Load()
        {
            if (counts != null) return;
            counts = new Dictionary<string, int>();
            foreach (string line in Store.ReadLines(FileName))
            {
                int i = line.IndexOf('='), n;
                if (i > 0 && int.TryParse(line.Substring(i + 1), out n)) counts[line.Substring(0, i)] = n;
            }
        }
        internal static void Add(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            Load();
            int n; counts.TryGetValue(id, out n); counts[id] = n + 1;
            Store.WriteLines(FileName, counts.Select(x => x.Key + "=" + x.Value));
        }
        internal static IEnumerable<string> Top(int n)
        {
            Load();
            return counts.Where(x => x.Value > 0).OrderByDescending(x => x.Value).Take(n).Select(x => x.Key).ToList();
        }
    }

    // 기록 파일이 커지면 오래된 것부터 줄여요 (켤 때 한 번 · 기록 파일만 건드림)
    internal static class LogTrim
    {
        internal static void Run()
        {
            try
            {
                Keep(MacroRunLog.FileName, 2000, null);
                Keep("error.log", 1000, null);
                string cutoff = DateTime.Today.AddDays(-730).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
                Keep(DailyUsage.FileName, 200000, line => string.CompareOrdinal(line, cutoff) >= 0);
            }
            catch (Exception e) { Store.Log("기록 정리 " + e.Message); }
        }

        static void Keep(string name, int maxLines, Func<string, bool> keep)
        {
            string path = Path.Combine(Store.Dir, name);
            var info = new FileInfo(path);
            if (!info.Exists || info.Length < 64 * 1024) return;   // 작으면 손대지 않아요
            string[] lines = File.ReadAllLines(path, Encoding.UTF8);
            IEnumerable<string> left = keep == null ? lines : lines.Where(keep);
            string[] result = left.Skip(Math.Max(0, left.Count() - maxLines)).ToArray();
            if (result.Length == lines.Length) return;
            string tmp = path + ".tmp";
            File.WriteAllLines(tmp, result, new UTF8Encoding(false));
            File.Copy(tmp, path, true); File.Delete(tmp);
        }
    }

    internal static class DailyUsage
    {
        internal const string FileName = "일일사용.txt";
        internal static void Add()
        {
            if (!Store.GetBool("일일사용기록", true)) return;
            try
            {
                File.AppendAllText(Path.Combine(Store.Dir, FileName), DateTime.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    + Environment.NewLine, Encoding.UTF8);
            }
            catch (Exception e) { Store.Log("일일 사용 기록 " + e.Message); }
        }
        internal static Form CreateViewer()
        {
            var form = new Form { Text = "일일 사용 기록", ClientSize = new Size(560, 420), StartPosition = FormStartPosition.CenterParent, Font = Theme.Font(10f) };
            var rows = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true };
            rows.Columns.Add("날짜", 130); rows.Columns.Add("단축키 사용 횟수", 170); rows.Columns.Add("예상 절약 시간", 195);
            foreach (var day in Store.ReadLines(FileName).Where(x => x.Length == 10).GroupBy(x => x).OrderByDescending(x => x.Key))
                rows.Items.Add(new ListViewItem(new[] { day.Key, day.Count() + "회", TimeSpan.FromSeconds(day.Count() * 5L).ToString() }));
            var label = new Label { Text = "기능 단축키 1회당 5초로 추정해요. 날짜만 기록합니다.",
                Dock = DockStyle.Top, Height = 40, BackColor = Theme.Header, ForeColor = Color.White, Padding = new Padding(10) };
            form.Controls.Add(rows); form.Controls.Add(label);
            return form;
        }
    }




    internal sealed class MacroCondition
    {
        internal int Slot;
        internal bool On;
        internal string Kind, Value;
        internal const string Window = "창 제목", Time = "정해진 시각", FileName = "매크로조건.txt";

        internal static List<MacroCondition> Load()
        {
            var rules = new List<MacroCondition>();
            foreach (var line in Store.ReadLines(FileName))
            {
                string[] parts = line.Split('\t');
                int slot;
                if (parts.Length == 4 && int.TryParse(parts[0], out slot) && slot >= 0 && slot < 10 && rules.All(r => r.Slot != slot))
                    rules.Add(new MacroCondition {Slot = slot, On = parts[1] == "1", Kind = parts[2], Value = Store.Unescape(parts[3])});
            }
            return rules;
        }
        internal static void Save(IEnumerable<MacroCondition> rules)
        {
            Store.WriteLines(FileName, rules.Select(r => String.Join("\t", r.Slot.ToString(), r.On ? "1" : "0", r.Kind, Store.Escape(r.Value))));
        }
        internal static Form Edit(MacroBook book, Action updated)
        {
            var form = new Form { Text = "매크로 자동 실행 조건", ClientSize = new Size(720, 469), Font = Theme.Font(10f),
                StartPosition = FormStartPosition.CenterParent };
            var grid = Ui.Grid();
            grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "사용", Width = 65 });
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "매크로", Width = 155, ReadOnly = true });
            var kind = new DataGridViewComboBoxColumn { HeaderText = "조건", Width = 145 };
            kind.Items.AddRange(Window, Time);
            grid.Columns.Add(kind);
            grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "제목에 들어갈 글자 또는 HH:mm", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
            var current = Load();
            for (int i = 0; i < 10; i++)
            {
                var r = current.FirstOrDefault(rule => rule.Slot == i);
                grid.Rows.Add(r != null && r.On, "M" + Slots.Nums[i] + "  " + book.Items[i].Name,
                    r != null && r.Kind == Time ? Time : Window, r == null ? "" : r.Value);
            }
            var info = new Label { Text = "지정한 제목의 창이 앞으로 오거나 시간이 되면 한 번 실행해요. 실행 중 멈춤 버튼과 Esc를 쓸 수 있어요.",
                Dock = DockStyle.Top, Height = 45, Padding = new Padding(8, 5, 5, 0) };
            var save = Ui.MainButton("저장", new Rectangle(0, 0, 80, 38)); save.Dock = DockStyle.Bottom;
            Func<bool> keep = delegate
            {
                if (!grid.EndEdit()) return false;
                var rules = new List<MacroCondition>();
                for (int i = 0; i < 10; i++)
                {
                    var row = grid.Rows[i];
                    var r = new MacroCondition { Slot = i, On = (bool)row.Cells[0].Value, Kind = (string)row.Cells[2].Value,
                        Value = System.Convert.ToString(row.Cells[3].Value).Trim() };
                    int h, m;
                    if (r.On && (r.Value.Length == 0 || (r.Kind == Time && !AlarmBook.TryTime(r.Value, out h, out m))))
                    { info.Text = "M" + Slots.Nums[i] + "의 창 제목 또는 시각(HH:mm)을 확인해 주세요."; return false; }
                    rules.Add(r);
                }
                Save(rules); updated(); return true;
            };
            save.Click += delegate { if (keep()) { form.DialogResult = DialogResult.OK; form.Close(); } };
            Func<string> cells = delegate
            {
                grid.EndEdit();
                return string.Join("\n", grid.Rows.Cast<DataGridViewRow>()
                    .Select(row => row.Cells[0].Value + "|" + row.Cells[2].Value + "|" + System.Convert.ToString(row.Cells[3].Value).Trim()).ToArray());
            };
            string opened = cells();
            form.Controls.Add(grid);
            Button cancel = SaveAsk.Footer(form, save);
            form.Controls.Add(info);
            SaveAsk.Attach(form, cancel, delegate { return cells() != opened; }, keep);
            return form;
        }
    }

    internal sealed class MacroConditionScheduler : IDisposable
    {
        delegate void EventHook(IntPtr handle, uint evt, IntPtr window, int obj, int child, uint thread, uint ticks);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr dll,EventHook hook,uint process,uint thread,uint flags);
        [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr handle);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr handle, StringBuilder text, int length);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle,out uint process);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr handle);
        readonly List<MacroCondition> rules;
        readonly EventHook hook;
        readonly Action<int,IntPtr> run;
        readonly System.Windows.Forms.Timer timer;
        readonly Dictionary<int,IntPtr> lastWindow = new Dictionary<int,IntPtr>();
        IntPtr foregroundHook, showHook;
        readonly uint ownProcess;

        internal MacroConditionScheduler(Action<int,IntPtr> run)
        {
            this.run = run;
            ownProcess = (uint)Process.GetCurrentProcess().Id;
            rules = MacroCondition.Load().Where(r => r.On && !String.IsNullOrWhiteSpace(r.Value) && (r.Kind == MacroCondition.Window || r.Kind == MacroCondition.Time)).ToList();
            if (rules.Any(r => r.Kind == MacroCondition.Window))
            {
                hook = ObserveWindow;
                foregroundHook = SetWinEventHook(3,3,IntPtr.Zero,hook,0,0,2);
                showHook = SetWinEventHook(0x8002,0x8002,IntPtr.Zero,hook,0,0,2);
            }
            if (rules.Any(r => r.Kind == MacroCondition.Time))
            {
                timer = new System.Windows.Forms.Timer();
                timer.Tick += delegate { Tick(); };
                Rearm();
            }
        }
        internal static bool Matches(string title, string value)
        {
            return !String.IsNullOrWhiteSpace(value) && title.IndexOf(value, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }
        bool Usable(IntPtr target)
        {
            uint pid;
            return target != IntPtr.Zero && GetWindowThreadProcessId(target,out pid) != 0 && pid != ownProcess;
        }
        void ObserveWindow(IntPtr hookHandle, uint evt, IntPtr target, int obj, int child, uint thread, uint ticks)
        {
            if (obj != 0 || child != 0 || !Usable(target) || target != WindowTools.Target()) return;
            var title = new StringBuilder(1024);
            GetWindowText(target,title,title.Capacity);
            string caption = title.ToString();
            foreach (var rule in rules.Where(r => r.Kind == MacroCondition.Window && Matches(caption,r.Value)))
            {
                IntPtr previous;
                if (lastWindow.TryGetValue(rule.Slot,out previous) && previous == target && IsWindow(previous)) continue;
                lastWindow[rule.Slot] = target;
                run(rule.Slot,target);
                break;
            }
        }
        internal static DateTime? NextTime(DateTime now, string value, string last)
        {
            int h,m;
            if (!AlarmBook.TryTime(value,out h,out m)) return null;
            var due = now.Date.AddHours(h).AddMinutes(m);
            return due.AddMinutes(1) <= now || last == Stamp(due) ? due.AddDays(1) : due;
        }
        static string Stamp(DateTime date) { return date.ToString("yyyyMMdd HH:mm",CultureInfo.InvariantCulture); }
        internal void Rearm()
        {
            if (timer == null) return;
            timer.Stop();
            var now = DateTime.Now;
            var due = rules.Where(r => r.Kind == MacroCondition.Time)
                .Select(r => NextTime(now,r.Value,Store.Get("조건실행." + r.Slot,""))).Min();
            if (!due.HasValue) return;
            timer.Interval = (int)Math.Max(30,(due.Value - now).TotalMilliseconds + 20);
            timer.Start();
        }
        void Tick()
        {
            timer.Stop();
            var now = DateTime.Now;
            bool started = false;
            foreach (var rule in rules.Where(r => r.Kind == MacroCondition.Time))
            {
                string key = "조건실행." + rule.Slot;
                var due = NextTime(now,rule.Value,Store.Get(key,""));
                if (!due.HasValue || due.Value > now) continue;
                SettingsDraft.Outside(delegate { Store.Set(key,Stamp(due.Value)); });
                IntPtr target = WindowTools.Target();
                if (!started && Usable(target)) { started = true; run(rule.Slot,target); }
            }
            Rearm();
        }
        public void Dispose()
        {
            if (foregroundHook != IntPtr.Zero) UnhookWinEvent(foregroundHook);
            if (showHook != IntPtr.Zero) UnhookWinEvent(showHook);
            foregroundHook = showHook = IntPtr.Zero;
            if (timer != null) timer.Dispose();
        }
    }


    internal static class WindowTools
    {
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr handle, IntPtr order, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr handle, out WindowRect r);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr handle, int action);
        [DllImport("user32.dll")] static extern bool IsZoomed(IntPtr handle);
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr handle);
        [DllImport("user32.dll")] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr handle, out uint process);
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr handle, uint key, byte alpha, uint flags);
        [DllImport("user32.dll")] static extern bool GetLayeredWindowAttributes(IntPtr handle, out uint key, out byte alpha, out uint flags);
        [StructLayout(LayoutKind.Sequential)] struct WindowRect { internal int Left, Top, Right, Bottom; }
        const uint NoMove = 2, NoSize = 1, NoZOrder = 4, NoActivate = 16;
        const int Topmost = 8;
        sealed class Layer
        {
            internal uint Process, Key, Flags;
            internal byte Alpha;
            internal bool WasLayered;
        }
        static Dictionary<IntPtr, Layer> previous;

        internal static IntPtr Target()
        {
            IntPtr target = Native.GetForegroundWindow();
            return target == GetShellWindow() ? IntPtr.Zero : target;
        }

        internal static bool ToggleTopmost(IntPtr target, out bool on)
        {
            on = target != IntPtr.Zero && (Native.GetWindowLong(target, Native.GWL_EXSTYLE) & Topmost) == 0;
            return target != IntPtr.Zero && SetWindowPos(target, new IntPtr(on ? -1 : -2), 0, 0, 0, 0, NoMove | NoSize | NoActivate);
        }

        internal static bool ToggleTranslucent(IntPtr target, int opacity, out bool on)
        {
            on = false;
            uint process;
            GetWindowThreadProcessId(target, out process);
            if (target == IntPtr.Zero || process == 0) return false;
            if (previous == null) previous = new Dictionary<IntPtr, Layer>();
            foreach (IntPtr stale in previous.Keys.Where(h => !IsWindow(h)).ToArray()) previous.Remove(stale);
            int style = Native.GetWindowLong(target, Native.GWL_EXSTYLE);
            Layer original;
            if (previous.TryGetValue(target, out original) && original.Process == process && (style & Native.WS_EX_LAYERED) != 0)
            {
                if (original.WasLayered)
                {
                    if (!SetLayeredWindowAttributes(target, original.Key, original.Alpha, original.Flags)) return false;
                }
                else
                {
                    Native.SetWindowLong(target, Native.GWL_EXSTYLE, style & ~Native.WS_EX_LAYERED);
                    if ((Native.GetWindowLong(target, Native.GWL_EXSTYLE) & Native.WS_EX_LAYERED) != 0) return false;
                }
                previous.Remove(target);
                return true;
            }
            original = new Layer { Process = process, WasLayered = (style & Native.WS_EX_LAYERED) != 0 };
            if (original.WasLayered && !GetLayeredWindowAttributes(target, out original.Key, out original.Alpha, out original.Flags)) return false;
            if (!original.WasLayered) Native.SetWindowLong(target, Native.GWL_EXSTYLE, style | Native.WS_EX_LAYERED);
            if (!SetLayeredWindowAttributes(target, original.Key, (byte)Math.Round(opacity * 2.55), original.Flags | 2))
            {
                if (!original.WasLayered) Native.SetWindowLong(target, Native.GWL_EXSTYLE, style);
                return false;
            }
            previous[target] = original;
            on = true;
            return true;
        }

        // Alt+휠: 투명도를 step % 바꿈(30~100). 100이면 원래 상태로 되돌림. 반환 = 지금 %, 못 바꾸면 -1
        internal static int Fade(IntPtr target, int step)
        {
            uint process, key = 0, flags = 0;
            byte alpha = 255;
            if (!IsWindow(target)) return -1;
            GetWindowThreadProcessId(target, out process);
            bool layered = (Native.GetWindowLong(target, Native.GWL_EXSTYLE) & Native.WS_EX_LAYERED) != 0;
            if (layered && !GetLayeredWindowAttributes(target, out key, out alpha, out flags)) return -1;   // 스스로 그리는 창은 건드리지 않음
            int now = layered && (flags & 2) != 0 ? (int)Math.Round(alpha / 2.55) : 100;
            int next = Math.Max(30, Math.Min(100, now + step));
            if (next == now) return now;
            Layer original = null;
            bool tracked = layered && previous != null && previous.TryGetValue(target, out original) && original.Process == process;
            bool on;
            if (!tracked || next == 100)
            {
                if (ToggleTranslucent(target, next, out on)) return next;   // 처음 = 원래 값 기억 · 100 = 원래대로
                return -1;
            }
            return SetLayeredWindowAttributes(target, original.Key, (byte)Math.Round(next * 2.55), original.Flags | 2) ? next : -1;
        }

        internal static Rectangle MoveBounds(Rectangle bounds, Rectangle source, Rectangle destination)
        {
            int width = Math.Min(bounds.Width, destination.Width), height = Math.Min(bounds.Height, destination.Height);
            int left = Math.Max(0, Math.Min(destination.Width - width, bounds.Left - source.Left));
            int top = Math.Max(0, Math.Min(destination.Height - height, bounds.Top - source.Top));
            return new Rectangle(destination.Left + left, destination.Top + top, width, height);
        }

        internal static bool MoveToNext(IntPtr target)
        {
            var screens = Screen.AllScreens.OrderBy(x => x.Bounds.Left).ThenBy(x => x.Bounds.Top).ToArray();
            if (target == IntPtr.Zero || screens.Length < 2) return false;
            var source = Screen.FromHandle(target);
            int index = Array.FindIndex(screens, x => x.DeviceName == source.DeviceName);
            if (index < 0) return false;
            bool maximized = IsZoomed(target);
            if (maximized) ShowWindow(target, 9);
            try
            {
                WindowRect r;
                if (!GetWindowRect(target, out r)) return false;
                var next = screens[(index + 1) % screens.Length];
                Rectangle bounds = MoveBounds(Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom), source.WorkingArea, next.WorkingArea);
                return SetWindowPos(target, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, NoZOrder | NoActivate);
            }
            finally { if (maximized) ShowWindow(target, 3); }
        }

        // ── 두 창 나란히: 지금 창(왼쪽 절반) + 바로 앞에 쓰던 창(오른쪽 절반) ──
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr handle, int attr, out WindowRect r, int size);

        // 화면 위에서 아래(앞에서 뒤) 순서의 창 목록에서 접힌 창을 빼고 앞의 두 개를 골라요(없으면 null)
        internal static List<WindowLayouts.Entry> PickPair(IEnumerable<WindowLayouts.Entry> zOrder)
        {
            var two = zOrder.Where(e => e.Show != 2 && e.Show != 6 && e.Show != 7).Take(2).ToList();   // 2·6·7 = 작업 표시줄로 접힌 창
            return two.Count == 2 ? two : null;
        }

        internal static Rectangle HalfOf(Rectangle area, bool left)
        {
            int half = area.Width / 2;
            return left ? new Rectangle(area.Left, area.Top, half, area.Height) : new Rectangle(area.Left + half, area.Top, area.Width - half, area.Height);
        }

        // 한 창을 칸(보이는 테두리 기준)에 맞춰요. 창 둘레의 보이지 않는 그림자 폭은 빼서 두 창이 딱 붙게 해요.
        internal static bool PlaceIn(IntPtr window, Rectangle cell)
        {
            if (IsZoomed(window)) ShowWindow(window, 9);
            WindowRect outer, inner;
            int dl = 0, dt = 0, dr = 0, db = 0;
            if (GetWindowRect(window, out outer) && DwmGetWindowAttribute(window, 9, out inner, Marshal.SizeOf(typeof(WindowRect))) == 0)
            { dl = inner.Left - outer.Left; dt = inner.Top - outer.Top; dr = outer.Right - inner.Right; db = outer.Bottom - inner.Bottom; }
            return SetWindowPos(window, IntPtr.Zero, cell.Left - dl, cell.Top - dt, cell.Width + dl + dr, cell.Height + dt + db, NoZOrder | NoActivate);
        }

        internal static bool Arrange(IntPtr current, IntPtr before)
        {
            Rectangle area = Screen.FromHandle(current).WorkingArea;
            bool a = PlaceIn(current, HalfOf(area, true)), b = PlaceIn(before, HalfOf(area, false));
            return a && b;
        }

        internal static string SideBySide()
        {
            var pair = PickPair(WindowLayouts.Current());
            if (pair == null) return "나란히 놓을 창이 두 개 필요해요.\n지금 창과 바로 앞에 쓰던 창이 모두 열려 있어야 해요.";
            return Arrange(pair[0].Handle, pair[1].Handle)
                ? "지금 창은 왼쪽, 바로 앞에 쓰던 창은 오른쪽에 놓았어요."
                : "창을 다 옮기지 못했어요. 크기를 바꿀 수 없는 창일 수 있어요.";
        }
    }

    internal static class TextTools
    {
        // 맨 위 = 한영 오타 고치기(오른쪽 보조 글 'dkssud → 안녕')
        internal const int TypoMode = 0;
        internal const int ArithmeticMode = 8;
        internal const string TypoSub = "dkssud → 안녕";
        internal static readonly string[] Names = { "한영 오타 고치기          " + TypoSub, "대문자로", "소문자로", "공백 정리", "줄바꿈 없애기", "1. 2. 3.", "① ② ③", "가. 나. 다.", "산술식 계산" };
        // 0번(한영 오타 고치기)은 고칠 오타가 없으면 null · 나머지는 예전 순서 그대로
        internal static string Convert(string text, int mode)
        {
            if (mode == TypoMode) { string how; return HangulFix.Fix(text, out how); }
            if (mode == ArithmeticMode) return Arithmetic.Result(text.Trim());
            mode--;
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            switch (mode)
            {
                case 0: return text.ToUpper(CultureInfo.CurrentCulture);
                case 1: return text.ToLower(CultureInfo.CurrentCulture);
                case 2: return String.Join(Environment.NewLine, lines.Select(line => System.Text.RegularExpressions.Regex.Replace(line.Trim(), @"[^\S\r\n]+", " ")));
                case 3: return System.Text.RegularExpressions.Regex.Replace(text, @"\s*[\r\n]+\s*", " ").Trim();
            }
            int number = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                if (String.IsNullOrWhiteSpace(lines[i])) continue;
                int n = number++;
                string label = mode == 4 ? (n + 1) + "." : mode == 5 ? (n < 20 ? ((char)('①' + n)).ToString() : "(" + (n + 1) + ")") : KoreanNumber(n) + ".";
                lines[i] = label + " " + lines[i];
            }
            return String.Join(Environment.NewLine, lines);
        }
        static string KoreanNumber(int n)
        {
            const string labels = "가나다라마바사아자차카타파하";
            return n < labels.Length ? labels[n].ToString() : KoreanNumber(n / labels.Length - 1) + labels[n % labels.Length];
        }
    }

    internal static class PhraseGroups
    {
        const string FileName = "문장그룹.txt";
        internal static string[] Load()
        {
            var names = new string[40];
            foreach (string line in Store.ReadLines(FileName))
            {
                int split = line.IndexOf('=');
                if (split < 0) continue;
                int i = Slots.Index(line.Substring(0, split));
                if (i >= 0) names[i] = Store.Unescape(line.Substring(split + 1));
            }
            return names;
        }
        internal static void Save(string[] names)
        {
            Store.WriteLines(FileName, names.Select((name, i) => Slots.Name(i) + "=" + Store.Escape(name ?? "")));
        }
        internal static Form Edit(PhraseBook book)
        {
            var form = new Form { Text = "문장 그룹 편집", ClientSize = new Size(650, 480), StartPosition = FormStartPosition.CenterParent, Font = Theme.Font(10f) };
            var grid = Ui.Grid();
            grid.Columns.Add("slot", "자리"); grid.Columns[0].ReadOnly = true; grid.Columns[0].Width = 55;
            grid.Columns.Add("group", "그룹 이름"); grid.Columns[1].Width = 155;
            grid.Columns.Add("sentence", "저장한 문장"); grid.Columns[2].ReadOnly = true;
            grid.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            var names = Load();
            for (int i = 0; i < names.Length; i++) grid.Rows.Add(Slots.Name(i), names[i] ?? "", book.Items[i]);
            var save = Ui.MainButton("저장", new Rectangle(0, 0, 80, 38)); save.Dock = DockStyle.Bottom;
            Func<bool> keep = delegate
            {
                if (!grid.EndEdit()) return false;
                for (int i = 0; i < names.Length; i++) names[i] = System.Convert.ToString(grid.Rows[i].Cells[1].Value).Trim();
                Save(names); return true;
            };
            save.Click += delegate { if (keep()) { form.DialogResult = DialogResult.OK; form.Close(); } };
            form.Controls.Add(grid);
            Button cancel = SaveAsk.Footer(form, save);
            SaveAsk.Attach(form, cancel, delegate
            {
                grid.EndEdit();
                for (int i = 0; i < names.Length; i++)
                    if (System.Convert.ToString(grid.Rows[i].Cells[1].Value).Trim() != (names[i] ?? "").Trim()) return true;
                return false;
            }, keep);
            form.Controls.Add(new Label { Text = "같은 이름을 적은 문장은 검색 창에서 한 탭에 모여요.", Dock = DockStyle.Top, Height = 34, Padding = new Padding(8, 6, 0, 0) });
            return form;
        }
    }

    // 12/3: 글을 고른 뒤 단축키 → 지금 문장을 보며 A·B줄 자리를 골라 저장(이미 있으면 덮어쓰기 전에 물어봄)
    // A complete snapshot contains exact primary and .bak files, including their absence.
    internal static class AutoKeep
    {
        const string Stamp = "yyyyMMdd_HHmmss";
        const string Daily = ".daily", Change = ".keep", Before = ".before", OrderPrefix = "order=";
        const string Deleting = ".deleting_";
        static readonly string[] Kinds = { Daily, Change, Before };
        static readonly Encoding ManifestEncoding = new UTF8Encoding(true, true);

        sealed class Snapshot
        {
            internal string Folder, Kind;
            internal long Order;
            internal string[] Manifest;
        }
        static readonly string[] Tracked = new[] { "settings.txt", "문장.txt", "문장사용.txt", "문장그룹.txt", "실행목록.txt", "알리미.txt", "매크로.txt", "매크로조건.txt", "공휴일.txt", "공문내역서틀.txt" }
            .Concat(Slots.Nums.Take(10).Select(n => Path.Combine("매크로", "M" + n + ".txt"))).ToArray();
        static readonly string[] Names = Tracked.SelectMany(name => new[] { name, name + ".bak" }).ToArray();
        internal static readonly object Gate = new object();

        internal static string Root { get { return Path.Combine(Store.Dir, "자동보관"); } }

        static FileAttributes? Attributes(string path)
        {
            try { return File.GetAttributes(path); }
            catch (FileNotFoundException) { return null; }
            catch (DirectoryNotFoundException) { return null; }
        }

        const uint NameSurrogate = 0x20000000, CloudFamilyMask = 0xffff0fff, Cloud = 0x9000001a;
        internal static Func<string, uint?> TagForTest;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct FindData
        {
            internal uint Attributes;
            internal System.Runtime.InteropServices.ComTypes.FILETIME Created, Accessed, Written;
            internal uint SizeHigh, SizeLow, ReparseTag, Reserved;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] internal string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 14)] internal string AlternateName;
        }

        [DllImport("kernel32.dll", EntryPoint = "FindFirstFileW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern IntPtr FindFirstFile(string path, out FindData data);

        [DllImport("kernel32.dll")]
        static extern bool FindClose(IntPtr handle);

        static uint? ReparseTag(string path, FileAttributes attributes)
        {
            try
            {
                if (TagForTest != null) return TagForTest(path);
                if ((attributes & FileAttributes.ReparsePoint) == 0) return 0;
                // FindFirstFile reports the entry's tag without following a symbolic link.
                FindData data;
                IntPtr handle = FindFirstFile(path, out data);
                if (handle == new IntPtr(-1)) return null;
                try { return data.ReparseTag != 0 && (data.Attributes & (uint)FileAttributes.ReparsePoint) != 0 ? (uint?)data.ReparseTag : null; }
                finally { FindClose(handle); }
            }
            catch (Exception) { return null; }
        }

        static bool Exists(string path, bool directory) { return Exists(path, directory, false); }

        static bool Exists(string path, bool directory, bool forMutation)
        {
            var attributes = Attributes(path);
            if (!attributes.HasValue) return false;
            uint? tag = ReparseTag(path, attributes.Value);
            uint value = tag.GetValueOrDefault();
            bool knownLocal = tag.HasValue && (value == 0 || (value & CloudFamilyMask) == Cloud);
            if ((value & NameSurrogate) != 0 || (forMutation && !knownLocal) ||
                ((attributes.Value & FileAttributes.Directory) != 0) != directory)
                throw new IOException("자동 보관 경로를 확인해 주세요.");
            return true;
        }

        static bool CanPruneRoot()
        {
            try { return Exists(Store.Dir, true, true) && Exists(Root, true, true); }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        static bool TryTime(string dir, out DateTime time)
        {
            string name = Path.GetFileName(dir);
            time = DateTime.MinValue;
            return name.Length >= Stamp.Length && Version(name) > 0 &&
                DateTime.TryParseExact(name.Substring(0, Stamp.Length), Stamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out time);
        }

        static int Version(string name)
        {
            if (name.Length == Stamp.Length) return 1;
            int version;
            return name.Length > Stamp.Length + 1 && name[Stamp.Length] == '_' &&
                int.TryParse(name.Substring(Stamp.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out version) && version >= 2 ? version : 0;
        }

        static string Kind(string folder)
        {
            var matches = Kinds.Where(name => Exists(Path.Combine(folder, name), false)).ToArray();
            return matches.Length == 1 ? matches[0] : null;
        }

        static List<Snapshot> Catalog()
        {
            var entries = new List<Snapshot>();
            if (!Exists(Store.Dir, true) || !Exists(Root, true)) return entries;
            foreach (string folder in Directory.GetDirectories(Root))
            {
                DateTime displayTime;
                if (!TryTime(folder, out displayTime)) continue;
                try
                {
                    if (!Exists(folder, true)) continue;
                    string kind = Kind(folder);
                    if (kind == null) continue;
                    string path = Path.Combine(folder, kind);
                    long order;
                    string[] lines = ReadManifest(path, out order);
                    if (lines != null) entries.Add(new Snapshot { Folder = folder, Kind = kind, Order = order, Manifest = lines });
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (DecoderFallbackException) { }
                catch (FormatException) { }
            }
            return entries.OrderByDescending(entry => entry.Order)
                .ThenByDescending(entry => Version(Path.GetFileName(entry.Folder))).ToList();
        }

        static string[] ReadManifest(string path, out long order)
        {
            order = 0;
            if (!Exists(path, false)) return null;
            var marker = new FileInfo(path);
            if (marker.Length == 0 || marker.Length > 8192) return null;
            string[] lines = File.ReadAllLines(path, ManifestEncoding);
            order = marker.CreationTimeUtc.Ticks;
            if (lines.Length > 0 && lines[0].StartsWith(OrderPrefix, StringComparison.Ordinal))
            {
                if (!long.TryParse(lines[0].Substring(OrderPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out order) ||
                    order <= 0 || order >= DateTime.MaxValue.Ticks) return null;
                lines = lines.Skip(1).ToArray();
            }
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in lines)
            {
                int tab = line.IndexOf('\t');
                if (tab <= 0 || line.Length != tab + 45) return null;
                string name = line.Substring(0, tab);
                if (!Names.Contains(name, StringComparer.Ordinal) || !seen.Add(name) ||
                    Convert.FromBase64String(line.Substring(tab + 1)).Length != 32) return null;
            }
            return lines;
        }

        internal static List<string> List()
        {
            lock (Gate) return Catalog().Select(entry => entry.Folder).ToList();
        }

        static Dictionary<string, byte[]> Read(string folder)
        {
            var files = new Dictionary<string, byte[]>();
            if (!Exists(folder, true)) return files;
            Exists(Path.Combine(folder, "매크로"), true);
            foreach (string name in Names)
            {
                string path = Path.Combine(folder, name);
                if (Exists(path, false)) files.Add(name, File.ReadAllBytes(path));
            }
            return files;
        }

        static IEnumerable<string> Manifest(Dictionary<string, byte[]> files)
        {
            using (var hash = System.Security.Cryptography.SHA256.Create())
                return files.OrderBy(f => f.Key, StringComparer.Ordinal)
                    .Select(f => f.Key + "\t" + Convert.ToBase64String(hash.ComputeHash(f.Value))).ToArray();
        }

        static Dictionary<string, byte[]> ReadVerified(Snapshot entry)
        {
            var files = Read(entry.Folder);
            if (!Manifest(files).SequenceEqual(entry.Manifest))
                throw new IOException("선택한 보관의 파일이 달라졌어요. 다른 날짜를 골라 주세요.");
            return files;
        }

        static bool SameBytes(byte[] a, byte[] b)
        {
            return a == b || (a != null && b != null && a.SequenceEqual(b));
        }

        static byte[] Bytes(Dictionary<string, byte[]> files, string name)
        {
            byte[] bytes;
            return files.TryGetValue(name, out bytes) ? bytes : null;
        }

        internal static void Notify(string name)
        {
            if (!Tracked.Contains(name, StringComparer.OrdinalIgnoreCase)) return;
            try
            {
                if (Store.Saved("자동보관", "1") == "1") Save(DateTime.Now);
            }
            catch (Exception e) { System.Diagnostics.Trace.TraceWarning("자동 보관: " + e.GetType().Name); }
        }

        internal static string Save(DateTime now)
        {
            lock (Gate)
            {
                var latest = Catalog().FirstOrDefault();
                var current = Read(Store.Dir);
                Dictionary<string, byte[]> previous = null;
                if (latest != null)
                {
                    try { previous = ReadVerified(latest); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                string saved = previous != null && Names.All(name => SameBytes(Bytes(current, name), Bytes(previous, name)))
                    ? latest.Folder : SaveSnapshot(now, current, Change);
                Prune(created: saved);
                return saved;
            }
        }

        internal static void Checkpoint(DateTime now)
        {
            lock (Gate)
            {
                if (Store.Saved("자동보관", "1") != "1") return;
                string day = now.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
                if (Catalog().Any(e => e.Kind == Daily && Path.GetFileName(e.Folder).StartsWith(day, StringComparison.Ordinal))) return;
                string saved = SaveSnapshot(now, Read(Store.Dir), Daily);
                Prune(created: saved);
            }
        }

        static string SaveSnapshot(DateTime now, Dictionary<string, byte[]> current, string kind)
        {
            // Preserve creation order even when Windows moves the wall clock backwards.
            long order = Math.Max(DateTime.UtcNow.Ticks, Catalog().Select(entry => entry.Order).DefaultIfEmpty(0).Max()) + 1;
            string stamp = now.ToString(Stamp, CultureInfo.InvariantCulture);
            int version = 1;
            if (Directory.Exists(Root))
                version = 1 + Directory.GetFileSystemEntries(Root, stamp + "*").Select(Path.GetFileName)
                    .Where(n => n.StartsWith(stamp, StringComparison.Ordinal)).Select(Version).DefaultIfEmpty(0).Max();
            string dir = Path.Combine(Root, version == 1 ? stamp : stamp + "_" + version.ToString(CultureInfo.InvariantCulture));

            string temp = Path.Combine(Root, ".stage-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try
            {
                foreach (var file in current)
                {
                    string path = Path.Combine(temp, file.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllBytes(path, file.Value);
                }
                var header = new[] { OrderPrefix + order.ToString(CultureInfo.InvariantCulture) };
                File.WriteAllLines(Path.Combine(temp, kind), header.Concat(Manifest(current)), ManifestEncoding);
                Directory.Move(temp, dir);
                return dir;
            }
            finally { if (Directory.Exists(temp) && CanPruneRoot()) Discard(temp); }
        }

        // Remove only files created by this feature inside a recognized snapshot.
        static void Discard(string folder)
        {
            if (!Exists(folder, true, true)) return;
            string macro = Path.Combine(folder, "매크로");
            bool hasMacro = Exists(macro, true, true);
            foreach (string name in Names.Concat(Kinds))
            {
                string path = Path.Combine(folder, name);
                if (Exists(path, false, true)) File.Delete(path);
            }
            if (hasMacro) Directory.Delete(macro);
            Directory.Delete(folder);
        }

        static int Limit(string key, int defaultValue, int max)
        {
            int n;
            return int.TryParse(Store.Saved(key, ""), out n) ? Math.Max(1, Math.Min(max, n)) : defaultValue;
        }

        const uint DeleteAccess = 0x00010000, OpenExisting = 3, OpenDirectory = 0x02000000;
        [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern Microsoft.Win32.SafeHandles.SafeFileHandle OpenDirectoryHandle(string path, uint access, uint share,
            IntPtr security, uint creation, uint flags, IntPtr template);

        static bool CanDeleteDirectory(string path)
        {
            if ((File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) return false;
            using (var handle = OpenDirectoryHandle(path, DeleteAccess, 0, IntPtr.Zero, OpenExisting, OpenDirectory, IntPtr.Zero))
                return !handle.IsInvalid;
        }

        static bool CanDiscard(string folder, HashSet<string> expected, bool pending)
        {
            if (!Exists(folder, true, true)) return false;
            string macro = Path.Combine(folder, "매크로");
            var actual = Directory.GetFileSystemEntries(folder).Select(Path.GetFileName).Where(name => name != "매크로");
            if (Exists(macro, true, true))
            {
                var children = Directory.GetFileSystemEntries(macro);
                if ((!pending && children.Length == 0) || !CanDeleteDirectory(macro)) return false;
                actual = actual.Concat(children.Select(path => Path.Combine("매크로", Path.GetFileName(path))));
            }
            if (!expected.SetEquals(actual) || !CanDeleteDirectory(folder)) return false;
            foreach (string name in expected)
            {
                string path = Path.Combine(folder, name);
                if (!Exists(path, false, true) || (File.GetAttributes(path) & FileAttributes.ReadOnly) != 0) return false;
                var rights = System.Security.AccessControl.FileSystemRights.Read | System.Security.AccessControl.FileSystemRights.Delete;
                using (new FileStream(path, FileMode.Open, rights, FileShare.None, 4096, FileOptions.None)) { }
            }
            return true;
        }

        static void FinishDiscard(string receipt)
        {
            string kind = Path.GetExtension(receipt);
            string name = Path.GetFileNameWithoutExtension(receipt);
            Guid id;
            if (!Kinds.Contains(kind) || !name.StartsWith(Deleting, StringComparison.Ordinal) ||
                !Guid.TryParseExact(name.Substring(Deleting.Length), "N", out id)) return;

            // Keep the manifest outside the renamed folder so a partial deletion remains retryable.
            long order;
            if (!Exists(receipt, false, true)) return;
            string[] manifest = ReadManifest(receipt, out order);
            if (manifest == null) return;
            string folder = Path.Combine(Root, name);
            if (Exists(folder, true, true))
            {
                var files = Read(folder);
                if (Manifest(files).Except(manifest, StringComparer.Ordinal).Any()) return;
                var expected = new HashSet<string>(files.Keys, StringComparer.Ordinal);
                string marker = Path.Combine(folder, kind);
                if (Exists(marker, false))
                {
                    if (new FileInfo(marker).Length > 8192 || !File.ReadAllBytes(marker).SequenceEqual(File.ReadAllBytes(receipt))) return;
                    expected.Add(kind);
                }
                if (!CanDiscard(folder, expected, true)) return;
                Discard(folder);
            }
            File.Delete(receipt);
        }

        static void BeginDiscard(Snapshot entry)
        {
            var files = ReadVerified(entry);
            var expected = new HashSet<string>(files.Keys, StringComparer.Ordinal) { entry.Kind };
            if (!CanDiscard(entry.Folder, expected, false)) return;
            string folder = Path.Combine(Root, Deleting + Guid.NewGuid().ToString("N"));
            string receipt = folder + entry.Kind;
            File.Copy(Path.Combine(entry.Folder, entry.Kind), receipt);
            Directory.Move(entry.Folder, folder);
            FinishDiscard(receipt);
        }

        static void Prune(string selection = null, string created = null)
        {
            if (!CanPruneRoot()) return;
            var list = Catalog();
            if (Directory.Exists(Root))
            {
                foreach (string receipt in Directory.GetFiles(Root, Deleting + "*"))
                {
                    try { FinishDiscard(receipt); }
                    catch (Exception e) { System.Diagnostics.Trace.TraceWarning("자동 보관 정리 재시도: " + e.GetType().Name); }
                }
            }
            Func<Snapshot, bool> protectedNow = entry => entry.Folder == selection || entry.Folder == created;
            // Restore may change the limits. Keep both the selected copy and this restore's undo point.
            var daily = new HashSet<Snapshot>(list.Where(e => e.Kind == Daily).OrderByDescending(protectedNow)
                .Take(Limit("자동보관.날짜", 14, 90)));
            var undo = list.FirstOrDefault(e => e.Kind == Before && e.Folder == created) ??
                list.FirstOrDefault(e => e.Kind == Before);
            var recent = new HashSet<Snapshot>(list.Where(e => e != undo && e.Kind != Daily).OrderByDescending(protectedNow)
                .Take(Limit("자동보관.최근", 30, 100)));
            foreach (var entry in list)
            {
                if (protectedNow(entry) || entry == undo || daily.Contains(entry) || recent.Contains(entry)) continue;
                try { BeginDiscard(entry); }
                catch (Exception e) { System.Diagnostics.Trace.TraceWarning("자동 보관 정리: " + e.GetType().Name); }
            }
        }

        internal static string Describe(string dir)
        {
            DateTime time;
            TryTime(dir, out time);
            string kind = Kind(dir);
            int version = Version(Path.GetFileName(dir));
            return time.ToString("yyyy.MM.dd (ddd) HH:mm:ss", CultureInfo.GetCultureInfo("ko-KR")) +
                (version > 1 ? " #" + version : "") + " · " +
                (kind == Daily ? "날짜별" : kind == Before ? "되돌리기 직전" : "변경 보관");
        }

        internal static string Changed(string dir, string older)
        {
            if (older == null) return "";
            var files = Read(dir);
            var prior = Read(older);
            var changed = Tracked.Where(n => !SameBytes(Bytes(files, n), Bytes(prior, n)) ||
                !SameBytes(Bytes(files, n + ".bak"), Bytes(prior, n + ".bak")))
                .Select(n => n == "settings.txt" ? "설정" : n.StartsWith("문장", StringComparison.Ordinal) ? "문장" : n.StartsWith("매크로", StringComparison.Ordinal) ? "매크로" : n == "알리미.txt" || n == "공휴일.txt" ? "알림" : "목록·틀")
                .Distinct().ToArray();
            return String.Join("·", changed);
        }

        internal static void Restore(string dir)
        {
            lock (Gate)
            {
                var selected = Catalog().FirstOrDefault(e => String.Equals(e.Folder, dir, StringComparison.OrdinalIgnoreCase));
                if (selected == null)
                    throw new IOException("선택한 보관이 목록에 없어요.");
                var target = ReadVerified(selected);
                var original = Read(Store.Dir);
                string before = SaveSnapshot(DateTime.Now, original, Before);
                try
                {
                    Apply(target, original, before);
                    Store.Init();
                }
                finally
                {
                    try { Prune(selected.Folder, before); }
                    catch (Exception e) { System.Diagnostics.Trace.TraceWarning("자동 보관 정리: " + e.GetType().Name); }
                }
            }
        }

        static void Apply(Dictionary<string, byte[]> target, Dictionary<string, byte[]> original, string before)
        {
            string[] changes = Names.Where(n => !SameBytes(Bytes(original, n), Bytes(target, n))).ToArray();
            var applied = new List<string>();
            var staged = new Dictionary<string, string>();
            var rollback = new Dictionary<string, string>();
            string macroDir = Path.Combine(Store.Dir, "매크로");
            Exists(Store.Dir, true, true);
            bool hadMacro = Exists(macroDir, true, true);
            try
            {
                foreach (string name in changes)
                {
                    string path = Path.Combine(Store.Dir, name);
                    Exists(path, false, true);
                    if (original.ContainsKey(name))
                    {
                        // Check every existing file before changing any file.
                        using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) { }
                        string copy = path + "." + Guid.NewGuid().ToString("N") + ".undo.tmp";
                        rollback.Add(name, copy);
                        File.Copy(Path.Combine(before, name), copy);
                    }
                    byte[] bytes = Bytes(target, name);
                    if (bytes == null) continue;
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    string temp = path + "." + Guid.NewGuid().ToString("N") + ".keep.tmp";
                    staged.Add(name, temp);
                    File.WriteAllBytes(temp, bytes);
                }
                foreach (string name in changes)
                {
                    string path = Path.Combine(Store.Dir, name);
                    string temp;
                    if (!staged.TryGetValue(name, out temp)) File.Delete(path);
                    else if (original.ContainsKey(name)) File.Replace(temp, path, null);
                    else File.Move(temp, path);
                    applied.Add(name);
                }
            }
            catch (Exception failure)
            {
                var errors = new List<Exception> { failure };
                applied.Reverse();
                foreach (string name in applied)
                {
                    string path = Path.Combine(Store.Dir, name);
                    try
                    {
                        if (!original.ContainsKey(name)) File.Delete(path);
                        else
                        {
                            if (File.Exists(path)) File.Replace(rollback[name], path, null);
                            else File.Move(rollback[name], path);
                        }
                    }
                    catch (Exception e) { errors.Add(e); }
                }
                if (errors.Count > 1)
                    throw new IOException("원상 복구를 마치지 못했어요. ‘되돌리기 직전’ 보관을 확인해 주세요.", new AggregateException(errors));
                throw;
            }
            finally
            {
                foreach (string temp in staged.Values.Concat(rollback.Values))
                {
                    try { File.Delete(temp); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                try { if (!hadMacro && Directory.Exists(macroDir)) Directory.Delete(macroDir); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }

    internal sealed class AutoKeepForm : WorkToolForm
    {
        internal Func<string, bool> Confirm;
        internal AutoKeepForm(Action restored) : this(restored, null) { }
        internal AutoKeepForm(Action restored, Func<bool> prepareRestore) : base("자동 보관에서 되돌리기", 440)
        {
            var help = new Label { Text = "잘못 바꾼 자료는 날짜와 시각을 골라 되돌려요.\n직전 자료도 먼저 남기고 척척이 다시 켜져요.\n설정 폴더 안 ‘자동보관’에 저장돼요.", Height = 68 };
            var list = new ListBox { Height = 190, IntegralHeight = false };
            AddField("설명", help, 74);
            AddField("보관한 때", list, 198);
            var folders = new List<string>();
            Action fill = delegate
            {
                list.Items.Clear();
                try
                {
                    folders = AutoKeep.List();
                    foreach (string folder in folders) list.Items.Add(AutoKeep.Describe(folder));
                }
                catch (Exception)
                {
                    result.Text = "보관 목록을 열 수 없어요. 설정 폴더를 확인해 주세요.";
                    return;
                }
                if (list.Items.Count > 0) list.SelectedIndex = 0;
                else result.Text = "아직 보관한 것이 없어요. '지금 보관'을 눌러 보세요.";
            };
            list.SelectedIndexChanged += delegate
            {
                int i = list.SelectedIndex;
                if (i < 0) return;
                try
                {
                    string changed = AutoKeep.Changed(folders[i], i + 1 < folders.Count ? folders[i + 1] : null);
                    result.Text = changed == "" ? "이때의 자료를 되돌릴 수 있어요." : "앞선 보관과 달라진 자료 · " + changed;
                }
                catch (Exception) { result.Text = "선택한 보관을 읽을 수 없어요."; }
            };
            Confirm = question => SkinBox.Show(this, question, "되돌리기", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            var restore = AddAction("이 때로 되돌리기", 150, delegate
            {
                int i = list.SelectedIndex;
                if (i < 0) return;
                if (!Confirm((string)list.Items[i] + "\n\n이때의 설정·문장·매크로·알림·실행 목록으로 바꿀까요?\n지금 것도 먼저 보관하고, 척척이 다시 켜져요.")) return;
                if (prepareRestore != null && !prepareRestore()) { result.Text = "매크로 실행이나 편집을 먼저 끝내 주세요."; return; }
                try { AutoKeep.Restore(folders[i]); }
                catch (Exception e) { Store.Log("자동 보관 되돌리기 " + e.ToString()); result.Text = "되돌리기를 끝내지 못했어요. 기존 자료와 직전 보관을 확인해 주세요."; return; }
                Close(); restored();
            }, true);
            var save = AddAction("지금 보관", 96, delegate
            {
                try { AutoKeep.Save(DateTime.Now); fill(); }
                catch (Exception e) { Store.Log("자동 보관 " + e.Message); result.Text = "보관하지 못했어요. 잠시 뒤 다시 해 주세요."; }
            }, false);
            var tips = new ToolTip();
            Disposed += delegate { tips.Dispose(); };
            HelpTable.Bind(list, tips, delegate { return "되돌리고 싶은 날짜와 시각을 골라요."; });
            HelpTable.Bind(restore, tips, delegate { return "지금 쓰는 자료를 먼저 보관한 뒤 고른 때로 돌아가요."; });
            HelpTable.Bind(save, tips, delegate { return "지금 쓰는 설정·문장·매크로를 바로 보관해요."; });
            fill();
        }
    }

    internal sealed class PhraseSaveForm : WorkToolForm
    {
        internal Func<string, bool> Confirm;
        internal PhraseSaveForm(PhraseBook book, string text, Action<int> saved) : base("선택한 글을 문장으로 저장", 480)
        {
            Func<string, string> lines = t => (t ?? "").Replace("\r\n", "\n").Replace("\n", "\r\n");
            var incoming = new TextBox { Text = lines(text), Multiline = true, ReadOnly = true, Height = 62, ScrollBars = ScrollBars.Vertical };
            var slots = new ListBox { Height = 180, IntegralHeight = false };
            var current = new TextBox { Multiline = true, ReadOnly = true, Height = 62, ScrollBars = ScrollBars.Vertical };
            AddField("저장할 글", incoming, 70);
            AddField("자리 고르기", slots, 188);
            AddField("지금 있는 글", current, 70);
            for (int i = 0; i < 20; i++)
                slots.Items.Add(Slots.Name(i) + "  " + (String.IsNullOrEmpty(book.Items[i]) ? "(비어 있음)" : book.Items[i].Replace("\r", "").Replace("\n", " ")));
            Confirm = question => SkinBox.Show(this, question, "문장 덮어쓰기", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
            slots.SelectedIndexChanged += delegate
            {
                if (slots.SelectedIndex < 0) return;
                string old = book.Items[slots.SelectedIndex];
                current.Text = String.IsNullOrEmpty(old) ? "(비어 있음)" : lines(old);
                result.Text = "숫자 = A줄 · Shift+숫자 = B줄 · Enter = 저장 · ⚠ 암호·카드번호 같은 글은 저장하지 마세요";
            };
            Action save = delegate
            {
                int i = slots.SelectedIndex;
                if (i < 0) return;
                string old = book.Items[i];
                if (old == text) { Close(); saved(i); return; }   // 같은 문장을 다시 쓰면 이전 .bak만 사라져요
                if (!String.IsNullOrEmpty(old))
                {
                    Func<string, string> cut = t => t.Length > 120 ? t.Substring(0, 120) + "…" : t;
                    if (!Confirm(Slots.Name(i) + " 자리에 이미 문장이 있어요.\n\n지금: " + cut(old) + "\n\n새 글: " + cut(text) + "\n\n덮어쓸까요?")) return;
                }
                book.Items[i] = text;
                try { book.SaveStrict(); }
                catch (Exception e) { book.Items[i] = old; Store.Log("문장 저장 " + e.Message); result.Text = "저장하지 못했어요. 잠시 뒤 다시 해 주세요."; return; }
                Close(); saved(i);
            };
            AcceptButton = AddAction("여기에 저장", 128, save, true);
            slots.DoubleClick += delegate { save(); };
            KeyPreview = true;
            KeyDown += delegate(object s, KeyEventArgs e)
            {
                int n = e.KeyCode >= Keys.D0 && e.KeyCode <= Keys.D9 ? e.KeyCode - Keys.D0 : e.KeyCode >= Keys.NumPad0 && e.KeyCode <= Keys.NumPad9 ? e.KeyCode - Keys.NumPad0 : -1;
                if (n < 0 || e.Control || e.Alt) return;
                slots.SelectedIndex = (e.Shift ? 10 : 0) + (n == 0 ? 9 : n - 1);
                e.Handled = e.SuppressKeyPress = true;
            };
            int empty = Array.FindIndex(book.Items, 0, 20, t => String.IsNullOrEmpty(t));
            slots.SelectedIndex = Math.Max(0, empty);
            ActiveControl = slots;
            Shown += delegate { slots.Focus(); };
        }
    }

    internal sealed class PhraseSearchForm : WorkToolForm
    {
        internal PhraseSearchForm(PhraseBook book, Action<string> insert) : base("저장한 문장 찾기", 430)
        {
            var names = PhraseGroups.Load();
            // 12/3: 탭(스킨이 안 입혀지는 Windows 기본 모양) 대신 고르기 칸
            var groups = Choice(new object[] { "전체" }.Concat(names.Where(n => !String.IsNullOrWhiteSpace(n)).Distinct(StringComparer.CurrentCultureIgnoreCase).Cast<object>()).ToArray(), 0);
            var search = new TextBox();
            var choices = new ListBox { Height = 144, IntegralHeight = false };
            AddField("검색어", search);
            AddField("그룹", groups, 40);
            AddField("검색 결과", choices, 153);
            var indexes = new List<int>();
            // 색인: 창을 열 때 한 번만 만들어요
            bool useIndex = Store.GetBool("문장검색색인", true);
            var prepared = new string[book.Items.Length];
            var shown = new string[book.Items.Length];
            for (int i = 0; i < book.Items.Length; i++)
            {
                string t = book.Items[i] ?? "";
                prepared[i] = useIndex ? Chosung.Prepare(t) : null;
                shown[i] = Slots.Name(i) + "  " + t.Replace("\r", "").Replace("\n", " ");
            }
            // ★ 고정 → 자주·최근 쓴 것 → 나머지 순
            var order = new List<int>();
            var pins = new HashSet<int>();
            Action sort = delegate
            {
                pins = PhraseUse.Pinned(); order = PhraseUse.Top(book.Items);
                order.AddRange(Enumerable.Range(0, book.Items.Length).Except(order).ToList());
            };
            sort();
            Action choose = delegate
            {
                if (choices.SelectedIndex < 0) return;
                int slot = indexes[choices.SelectedIndex];
                Close(); PhraseUse.Used(slot); insert(book.Items[slot]);
            };
            AcceptButton = AddAction("넣기", 100, choose, true);
            Action update = null;
            AddAction("★ 고정/풀기", 128, delegate
            {
                if (choices.SelectedIndex < 0) return;
                int slot = indexes[choices.SelectedIndex];
                PhraseUse.TogglePin(slot); sort(); update(); choices.SelectedIndex = indexes.IndexOf(slot);
            }, false);
            choices.DoubleClick += delegate { choose(); };
            update = delegate
            {
                string group = groups.SelectedIndex <= 0 ? null : (string)groups.SelectedItem;
                string term = search.Text.Trim();
                indexes.Clear();
                choices.BeginUpdate();
                choices.Items.Clear();
                foreach (int i in order)
                {
                    string text = book.Items[i];
                    if (String.IsNullOrWhiteSpace(text) || (group != null && !String.Equals(group, names[i], StringComparison.CurrentCultureIgnoreCase))) continue;
                    bool hit = useIndex ? Chosung.MatchPrepared(term, prepared[i]) || CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, term, CompareOptions.IgnoreCase) >= 0
                        : CultureInfo.CurrentCulture.CompareInfo.IndexOf(text, term, CompareOptions.IgnoreCase) >= 0;
                    if (!hit) continue;
                    indexes.Add(i); choices.Items.Add((pins.Contains(i) ? "★ " : "") + shown[i]);
                }
                choices.EndUpdate();
                if (indexes.Count > 0) choices.SelectedIndex = 0;
                result.Text = indexes.Count == 0 ? "찾은 문장이 없어요." : indexes.Count + "개 · ★·자주 쓴 것이 위 · Enter로 넣어요.";
            };
            search.TextChanged += delegate { update(); };
            groups.SelectedIndexChanged += delegate { update(); };
            update();
        }
    }

    internal sealed class QuickMemoForm : WorkToolForm
    {
        internal static string MemoFile(DateTime date) { return Path.Combine("메모", date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + ".txt"); }
        internal QuickMemoForm(DateTime date) : base("빠른 메모", 396)
        {
            string file = MemoFile(date);
            var memo = new TextBox { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
                Height = 185, Text = String.Join(Environment.NewLine, Store.ReadLines(file)) };
            AddField(date.ToString("yyyy-MM-dd"), memo, 193);
            string original = memo.Text;
            Func<string, bool> save = delegate(string text)
            {
                if (text == original) return true;
                try
                {
                    Store.WriteStrict(file, System.Text.RegularExpressions.Regex.Split(text, "\r\n|\r|\n"));
                    original = text;
                    result.Text = "저장했어요.";
                    return true;
                }
                catch (Exception ex)
                {
                    Store.Log("빠른 메모 저장 실패: " + ex.GetType().Name);
                    result.Text = "메모를 저장하지 못했어요. 입력을 그대로 두었으니 다시 저장해 주세요.";
                    return false;
                }
            };
            AddAction("저장", 90, delegate { save(memo.Text); }, true);
            AddAction("전화 메모 카드", 135, delegate
            {
                using (var card = new PhoneMemoForm(DateTime.Now, delegate(string text)
                {
                    string next = memo.TextLength == 0 ? text : memo.Text + Environment.NewLine + Environment.NewLine + text;
                    if (!save(next)) return false;
                    memo.Text = next;
                    memo.SelectionStart = memo.TextLength;
                    memo.ScrollToCaret();
                    return true;
                }))
                    card.ShowDialog(this);
            }, false);
            FormClosing += delegate(object sender, FormClosingEventArgs e)
            {
                if (!save(memo.Text) && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
            };
            result.Text = "날짜별로 저장돼요.";
        }
    }

    internal sealed class MorningForm : WorkToolForm
    {
        const string Setting = "아침시작묶음";
        sealed class Entry
        {
            internal int Index;
            internal RunItem Item;
            public override string ToString() { return Slots.Name(Index) + "  " + RunBook.Display(Item); }
        }

        readonly CheckedListBox items;
        readonly Action<RunItem[]> open;

        internal MorningForm(RunBook book, Action<RunItem[]> open) : base("아침 시작 묶음", 430, "업무를 시작할 때 파일·폴더·주소를 골라 한꺼번에 열어요.", "함께 열 항목")
        {
            this.open = open;
            var previous = new HashSet<string>(Store.Get(Setting, "").Split(','));
            items = new CheckedListBox { CheckOnClick = true, Height = 190, IntegralHeight = false,
                HorizontalScrollbar = true, BackColor = Theme.Panel, ForeColor = Theme.Ink };
            for (int i = 0; i < book.Items.Length; i++)
            {
                RunItem item = book.Items[i];
                if (String.IsNullOrWhiteSpace(item.Target)) continue;
                var entry = new Entry { Index = i, Item = new RunItem { Title = item.Title, Target = item.Target } };
                items.Items.Add(entry, previous.Contains(i.ToString(CultureInfo.InvariantCulture)));
            }
            var path = new TextBox { ReadOnly = true, Multiline = true, Height = 48, ScrollBars = ScrollBars.Vertical,
                BackColor = Theme.Panel, ForeColor = Theme.Ink };
            items.SelectedIndexChanged += delegate { var item = items.SelectedItem as Entry; path.Text = item == null ? "" : item.Item.Target; };
            if (items.Items.Count > 0) items.SelectedIndex = 0;
            AddField("함께 열 항목", items, 198);
            AddField("선택 경로", path, 52);
            result.Text = items.Items.Count == 0
                ? "'내 목록 > 빠른 실행'에 열어 둘 파일이나 주소를 먼저 적어 주세요."
                : "열 항목을 체크하고 ‘묶음 열기’를 눌러요.";
            AddAction("선택 저장", 105, delegate { SaveSelection(Selected()); result.Text = "다음에 다시 열면 같은 자리가 선택돼요."; }, false);
            AddAction("묶음 열기", 105, OpenChecked, true);
        }

        Entry[] Selected() { return items.CheckedItems.Cast<Entry>().ToArray(); }

        static void SaveSelection(Entry[] entries)
        {
            Store.Set(Setting, String.Join(",", entries.Select(e => e.Index.ToString(CultureInfo.InvariantCulture)).ToArray()));
        }

        void OpenChecked()
        {
            Entry[] entries = Selected();
            if (entries.Length == 0) { result.Text = "열 항목을 하나 이상 체크해 주세요."; return; }
            SaveSelection(entries);
            Close();
            open(entries.Select(e => e.Item).ToArray());
        }
    }

    internal sealed class PhoneMemoForm : WorkToolForm
    {
        internal PhoneMemoForm(DateTime time, Func<string, bool> add) : base("전화 메모 카드", 395)
        {
            var caller = new TextBox { MaxLength = 80 };
            var phone = new TextBox { MaxLength = 60 };
            var contents = new TextBox { MaxLength = 2000, Multiline = true, AcceptsReturn = true, Height = 75, ScrollBars = ScrollBars.Vertical };
            var next = new TextBox { MaxLength = 150 };
            AddField("누가", caller);
            AddField("연락처", phone);
            AddField("통화 내용", contents, 81);
            AddField("다음 할 일", next);
            result.Text = "통화 중 필요한 칸만 적으면 빠른 메모 아래에 카드가 붙어요.";
            AddAction("메모에 추가", 132, delegate
            {
                if (new[] { caller.Text, phone.Text, contents.Text, next.Text }.All(String.IsNullOrWhiteSpace))
                { result.Text = "기억할 내용을 한 칸 이상 적어 주세요."; return; }
                if (!add(Card(time, caller.Text, phone.Text, contents.Text, next.Text)))
                { result.Text = "카드를 저장하지 못했어요. 내용을 그대로 두었으니 다시 눌러 주세요."; return; }
                Close();
            }, true);
        }

        internal static string Card(DateTime time, string caller, string phone, string contents, string next)
        {
            return String.Join(Environment.NewLine, new[] {
                "☎ 전화 메모 · " + time.ToString("HH:mm", CultureInfo.InvariantCulture),
                "누가: " + caller.Trim(), "연락처: " + phone.Trim(),
                "통화 내용: " + contents.Trim(), "다음 할 일: " + next.Trim()
            });
        }
    }

    internal sealed class DeadlineForm : WorkToolForm
    {
        const string Setting = "홈마감일";

        internal DeadlineForm() : base("마감 D-day", 272)
        {
            DateTime due;
            string title;
            bool saved = Read(out due, out title);
            var date = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "yyyy-MM-dd",
                Value = saved ? due : DateTime.Today };
            var name = new TextBox { Text = saved ? title : "", MaxLength = 80 };
            AddField("할 일", name);
            AddField("마감 날짜", date);
            result.Text = "홈에서 오늘 기준으로 마감일까지 며칠 남았는지 보여 줘요.";
            Func<bool> keep = delegate
            {
                Store.Set(Setting, date.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "|" + name.Text.Replace('\r', ' ').Replace('\n', ' ').Trim());
                return true;
            };
            AddAction("저장", 90, delegate { keep(); DialogResult = DialogResult.OK; Close(); }, true);
            if (saved) AddAction("표시 해제", 100, delegate { Store.Set(Setting, ""); DialogResult = DialogResult.OK; Close(); }, false);
            string openedName = name.Text;
            DateTime openedDate = date.Value.Date;
            SaveOrCancel(delegate { return name.Text != openedName || date.Value.Date != openedDate; }, keep);
        }

        static bool Read(out DateTime due, out string title)
        {
            string[] parts = Store.Get(Setting, "").Split(new[] { '|' }, 2);
            title = parts.Length > 1 ? parts[1] : "";
            return DateTime.TryParseExact(parts[0], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out due)
                && due >= DateTimePicker.MinimumDateTime && due <= DateTimePicker.MaximumDateTime;
        }

        internal static string Caption(DateTime due, DateTime today)
        {
            int remaining = (due.Date - today.Date).Days;
            if (remaining == 0) return "D-day";
            return remaining > 0 ? "D-" + remaining : "D+" + (-remaining);
        }

        internal static string Summary()
        {
            DateTime due;
            string title;
            if (!Read(out due, out title)) return "마감일 설정 · 남은 날짜 보기";
            if (title.Length == 0) title = "마감";
            return Caption(due, DateTime.Today) + "  ·  " + title + "  ·  " + due.ToString("yyyy. M. d.", CultureInfo.InvariantCulture);
        }

        // 12/16 홈 맨 위 작은 단추용 짧은 글(마감일이 없으면 '마감일 설정' · 있으면 'D-15 · 이름')
        internal static string Short()
        {
            DateTime due;
            string title;
            if (!Read(out due, out title)) return "마감일 설정";
            if (title.Length == 0) title = "마감";
            if (title.Length > 10) title = title.Substring(0, 10) + "…";
            return Caption(due, DateTime.Today) + " · " + title;
        }
    }

    internal sealed class TextPickerForm : WorkToolForm
    {
        internal TextPickerForm(string text, Action<string, bool> output) : base("선택한 글 바꾸기", 245)
        {
            var choice = Choice(TextTools.Names, 1);
            var sample = new TextBox { ReadOnly = true, Multiline = true, Height = 43 };
            AddField("바꾸는 방법", choice);
            AddField("결과", sample, 48);
            int previous = 1;                       // 되돌리기(Ctrl+Z)용: 바로 앞에 고른 방법
            bool undoing = false;
            bool noTypo = false;                    // 한영 오타가 없을 때 '바꿀 오타가 없어요'를 1.5초 보여 줘요
            const string basic = "대소문자·공백·번호를 바꿔요. 한영 오타 고치기는 영문으로 잘못 친 한글(dkssud → 안녕)과 그 반대를 고쳐요.";
            var flash = new System.Windows.Forms.Timer { Interval = 1500 };
            var replace = AddAction("선택 바꾸기", 130, delegate { if (!noTypo) Submit(sample.Text, true, output); }, true);
            var copy = AddAction("복사", 85, delegate { if (!noTypo) Submit(sample.Text, false, output); }, false);
            flash.Tick += delegate { flash.Stop(); noTypo = false; result.Text = basic; };
            Disposed += delegate { flash.Dispose(); };
            Action update = delegate
            {
                string converted = TextTools.Convert(text, choice.SelectedIndex);
                flash.Stop(); noTypo = false;
                bool arithmetic = choice.SelectedIndex == TextTools.ArithmeticMode;
                replace.Enabled = !arithmetic;
                copy.Enabled = !arithmetic || converted != null;
                AcceptButton = arithmetic ? copy : replace;
                if (arithmetic)
                {
                    sample.Text = converted ?? "";
                    result.Text = converted == null ? "계산할 수 없는 식이에요. 예 (12 + 3) × 2" : "계산한 값을 [복사]로 복사해요.";
                    return;
                }
                if (choice.SelectedIndex == TextTools.TypoMode)
                {
                    if (converted == null) { noTypo = true; sample.Text = text; result.Text = "바꿀 오타가 없어요"; flash.Start(); return; }
                    sample.Text = converted;
                    result.Text = "미리 보기예요. 맞으면 [선택 바꾸기], 틀리면 Ctrl+Z로 되돌려요.";
                    return;
                }
                sample.Text = converted;
                result.Text = basic;
            };
            choice.SelectedIndexChanged += delegate
            {
                if (!undoing && choice.SelectedIndex != previous) previousPick = previous;
                previous = choice.SelectedIndex;
                update();
            };
            Action undo = delegate
            {
                if (previousPick < 0 || previousPick == choice.SelectedIndex) return;
                undoing = true; int back = previousPick; previousPick = -1; choice.SelectedIndex = back; undoing = false;
            };
            undoKey = undo;
            result.Text = basic;
            update();
        }
        int previousPick = -1;
        Action undoKey;
        // 되돌리기 Ctrl+Z: 한영 오타 고치기 결과가 틀리면 바로 앞에 고른 방법(결과)으로 돌아가요
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.Z) && undoKey != null) { undoKey(); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }

    internal static class SentenceInput
    {
        [StructLayout(LayoutKind.Sequential)]
        struct GuiInfo { internal int Size, Flags; internal IntPtr Active, Focus, Capture, Menu, Move, Caret; internal Rectangle Rect; }
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint id, ref GuiInfo info);
        [DllImport("imm32.dll")] static extern IntPtr ImmGetDefaultIMEWnd(IntPtr window);
        [DllImport("user32.dll")] static extern IntPtr SendMessageTimeout(IntPtr h, uint msg, IntPtr w, IntPtr l, uint flags, uint timeout, out IntPtr result);
        internal static bool? Korean(string text)
        {
            foreach (char c in text)
            {
                if ((c >= '\uac00' && c <= '\ud7a3') || (c >= '\u3130' && c <= '\u318f') || (c >= '\u1100' && c <= '\u11ff')) return true;
                if ((c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z')) return false;
            }
            return null;
        }
        internal static void Match(string text)
        {
            bool? korean = Korean(text);
            if (!korean.HasValue) return;
            var gui = new GuiInfo { Size = Marshal.SizeOf(typeof(GuiInfo)) };
            if (!GetGUIThreadInfo(0, ref gui) || gui.Focus == IntPtr.Zero) return;
            IntPtr ime = ImmGetDefaultIMEWnd(gui.Focus), value;
            if (ime == IntPtr.Zero || SendMessageTimeout(ime, 0x283, new IntPtr(1), IntPtr.Zero, 2, 80, out value) == IntPtr.Zero) return;
            long mode = korean.Value ? value.ToInt64() | 1 : value.ToInt64() & ~1;
            SendMessageTimeout(ime, 0x283, new IntPtr(2), new IntPtr(mode), 2, 80, out value);
        }
    }

    // Win+Shift+S 를 척척 캡처로 (설정 > 화면 도구 '캡처' · 기본 꺼짐)
    // 키보드 감시로 Win+Shift+S 를 가로채 Windows 캡처 도구 대신 척척 캡처를 열어요. 척척을 끄면 원래대로 Windows 캡처가 떠요.
    internal sealed class SnipKeyOverride : IDisposable
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        readonly Hook.Proc proc;
        readonly Action fire;
        IntPtr hook;
        bool swallowUp;
        // 12/8: 감시는 전용 스레드에서. 화면 스레드가 잠깐 바빠도(키 뗄 때까지 기다리기 등) Windows가 감시를 몰래 끊지 않게.
        // 그래도 끊길 수 있어(절전·화면 잠금 뒤 등) 1분마다 새로 걸어요.
        readonly Thread worker;
        Control pump;

        internal SnipKeyOverride(Action fire)
        {
            this.fire = fire;
            proc = OnKey;
            using (ManualResetEvent ready = new ManualResetEvent(false))
            {
                worker = new Thread(delegate()
                {
                    using (Control own = new Control())
                    using (System.Windows.Forms.Timer again = new System.Windows.Forms.Timer { Interval = 60000 })
                    {
                        IntPtr made = own.Handle;
                        pump = own;
                        Install();
                        again.Tick += delegate { Install(); };
                        again.Start();
                        ready.Set();
                        Application.Run();
                        if (hook != IntPtr.Zero) Hook.UnhookWindowsHookEx(hook);
                        hook = IntPtr.Zero;
                    }
                }) { IsBackground = true, Name = "snipkey", Priority = ThreadPriority.AboveNormal };
                worker.SetApartmentState(ApartmentState.STA);
                worker.Start();
                ready.WaitOne(3000);
            }
        }

        void Install()
        {
            IntPtr fresh = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, proc, Hook.GetModuleHandle(null), 0);
            if (fresh == IntPtr.Zero) return;
            if (hook != IntPtr.Zero) Hook.UnhookWindowsHookEx(hook);
            hook = fresh;
        }

        static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int vk = Marshal.ReadInt32(l), flags = Marshal.ReadInt32(l, 8), msg = w.ToInt32();
                bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
                if (vk == 0x53 && (flags & Hook.LLKHF_INJECTED) == 0)
                {
                    if (down && (Down(0x5B) || Down(0x5C)) && Down(0x10) && !Down(0x11) && !Down(0x12))
                    {
                        // Win 키를 뗄 때 시작 메뉴가 열리지 않게 '빈 키'를 하나 끼워 넣음
                        keybd_event(0xE8, 0, 0, UIntPtr.Zero); keybd_event(0xE8, 0, 2, UIntPtr.Zero);
                        swallowUp = true;
                        try { fire(); } catch (Exception ex) { Store.Log("Win+Shift+S " + ex.Message); }
                        return (IntPtr)1;
                    }
                    if (up && swallowUp) { swallowUp = false; return (IntPtr)1; }
                }
            }
            return Hook.CallNextHookEx(hook, code, w, l);
        }

        public void Dispose()
        {
            if (!worker.IsAlive || pump == null) return;
            try { pump.BeginInvoke((Action)Application.ExitThread); } catch (InvalidOperationException) { }
            worker.Join(1000);
        }
    }

    // 12/16 Win+N 을 눌렀을 때 (설정 > 알리미): 척척이 받기(기본 · '알리미' 칸) / 윈도우 알림 창 그대로 / 무시.
    // 받는 방식은 위 SnipKeyOverride 와 같아요: 전용 스레드의 키보드 감시 · 1분마다 새로 걸기 · 척척을 끝내면 원래대로
    internal sealed class NotifyKeyOverride : IDisposable
    {
        internal const string Key = "알림.WinN", Title = "Win + N 을 눌렀을 때";
        internal const string Mine = "척척", AsWindows = "윈도우", Ignore = "무시";   // 저장되는 값
        internal static string Mode { get { string v = Store.Get(Key, Mine); return v == AsWindows || v == Ignore ? v : Mine; } }
        // 키를 가로챌 때: 무시는 언제나 · 척척이 받기는 '알리미' 기능이 켜져 있을 때만
        internal static bool Active { get { return Mode == Ignore || Mode == Mine && FeatureSwitch.On("alarms"); } }

        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        readonly Hook.Proc proc;
        readonly Action fire;
        IntPtr hook;
        bool swallowUp;
        readonly Thread worker;
        Control pump;

        internal NotifyKeyOverride(Action fire)
        {
            this.fire = fire;
            proc = OnKey;
            using (ManualResetEvent ready = new ManualResetEvent(false))
            {
                worker = new Thread(delegate()
                {
                    using (Control own = new Control())
                    using (System.Windows.Forms.Timer again = new System.Windows.Forms.Timer { Interval = 60000 })
                    {
                        IntPtr made = own.Handle;
                        pump = own;
                        Install();
                        again.Tick += delegate { Install(); };
                        again.Start();
                        ready.Set();
                        Application.Run();
                        if (hook != IntPtr.Zero) Hook.UnhookWindowsHookEx(hook);
                        hook = IntPtr.Zero;
                    }
                }) { IsBackground = true, Name = "notifykey", Priority = ThreadPriority.AboveNormal };
                worker.SetApartmentState(ApartmentState.STA);
                worker.Start();
                ready.WaitOne(3000);
            }
        }

        void Install()
        {
            IntPtr fresh = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, proc, Hook.GetModuleHandle(null), 0);
            if (fresh == IntPtr.Zero) return;
            if (hook != IntPtr.Zero) Hook.UnhookWindowsHookEx(hook);
            hook = fresh;
        }

        static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        // Win+N 만 받아요(Shift·Ctrl·Alt 가 같이 눌린 조합과 프로그램이 만든 키는 그대로 통과)
        internal static bool Wanted(int vk, int flags, bool win, bool shift, bool ctrl, bool alt)
        {
            return vk == 0x4E && (flags & Hook.LLKHF_INJECTED) == 0 && win && !shift && !ctrl && !alt;
        }

        IntPtr OnKey(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int vk = Marshal.ReadInt32(l), flags = Marshal.ReadInt32(l, 8), msg = w.ToInt32();
                bool down = msg == 0x100 || msg == 0x104, up = msg == 0x101 || msg == 0x105;
                if (vk == 0x4E && (flags & Hook.LLKHF_INJECTED) == 0)
                {
                    if (down && Wanted(vk, flags, Down(0x5B) || Down(0x5C), Down(0x10), Down(0x11), Down(0x12)))
                    {
                        // Win 키를 뗄 때 시작 메뉴가 열리지 않게 '빈 키'를 하나 끼워 넣음
                        keybd_event(0xE8, 0, 0, UIntPtr.Zero); keybd_event(0xE8, 0, 2, UIntPtr.Zero);
                        swallowUp = true;
                        try { fire(); } catch (Exception ex) { Store.Log("Win+N " + ex.Message); }
                        return (IntPtr)1;
                    }
                    if (up && swallowUp) { swallowUp = false; return (IntPtr)1; }
                }
            }
            return Hook.CallNextHookEx(hook, code, w, l);
        }

        public void Dispose()
        {
            if (!worker.IsAlive || pump == null) return;
            try { pump.BeginInvoke((Action)Application.ExitThread); } catch (InvalidOperationException) { }
            worker.Join(1000);
        }
    }

    // 12/16 'Win+Shift+S 를 척척 캡처로'를 잘 보이게: 설정 카드 · 홈 칩 · 처음 한 번 알림 (키를 받는 일은 위 SnipKeyOverride)
    internal static class SnipKeyUi
    {
        internal const string Key = "캡처.WinShiftS", SeenKey = "캡처.WinShiftS.안내봄";
        internal const bool DefaultOn = true;   // 12/18 처음 켠 사람도 Win+Shift+S 가 척척 캡처로 (끈 사람 값은 그대로)
        internal const string Title = "Win + Shift + S 를 척척 캡처로 쓰기";
        internal static bool Active { get { return Store.GetBool(Key, DefaultOn) && FeatureSwitch.On("screen"); } }

        // 키 모양 칸 하나를 그리고 그 폭을 돌려줘요
        internal static int CapWidth(string text, Font font) { return TextRenderer.MeasureText(text, font).Width + font.Height / 2; }
        internal static int DrawCap(Graphics g, string text, Font font, int x, int middle)
        {
            var r = new Rectangle(x, middle - (font.Height + 6) / 2, CapWidth(text, font), font.Height + 6);
            PhoneUi.Look.FillRound(g, Soft.Second, r, 5f);
            PhoneUi.Look.DrawRound(g, Theme.Line, 1f, r, 5f);
            TextRenderer.DrawText(g, text, font, r, Theme.Ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            return r.Width;
        }
    }

    // 설정 › 화면 도구 › 캡처 맨 위 카드 = 스위치(누르면 바로 저장·적용)
    internal sealed class SnipKeyCard : CheckBox
    {
        readonly Font head = Theme.Bold(10.5f), body = Theme.Font(9f), cap = Theme.Bold(9f);
        const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;

        internal SnipKeyCard(bool on)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Text = SnipKeyUi.Title; Checked = on; AutoSize = false; Cursor = Cursors.Hand;
            BackColor = Theme.Back; ForeColor = Theme.Ink; Margin = new Padding(0, 4, 0, 8);
            Tag = (Action<int>)delegate(int w) { int width = Math.Min(w, 800); Size = new Size(width, HeightFor(width)); };
            Soft.Keep(this);
        }

        internal string Headline { get { return HeadlineFor(Checked); } }
        internal string Explain { get { return ExplainFor(Checked); } }
        static string HeadlineFor(bool on) { return on ? "척척 캡처로 열기" : "Windows 캡처 도구 (원래대로)"; }
        static string ExplainFor(bool on)
        {
            if (!FeatureSwitch.On("screen")) return "'화면 도구' 기능이 꺼져 있어 지금은 Windows 캡처 도구가 열려요.";
            return on ? "Windows 캡처 도구 대신 척척 캡처(저장 + 복사)가 떠요. 척척을 끄면 원래대로예요."
                : "손에 익은 이 키로 척척 캡처를 쓰고 싶을 때 켜세요. 누르면 바로 적용돼요.";
        }
        internal string State { get { return Checked ? "켜짐" : "꺼짐"; } }

        int Pad { get { return Math.Max(12, head.Height * 2 / 3); } }
        int Track { get { return head.Height + 2; } }
        int KeysWidth { get { return SnipKeyUi.CapWidth("Win", cap) + SnipKeyUi.CapWidth("Shift", cap) + SnipKeyUi.CapWidth("S", cap) + TextRenderer.MeasureText("+", body).Width * 2 + TextRenderer.MeasureText("→", head).Width + 8; } }
        int SideWidth { get { return Track * 2 + 4; } }
        // 넓으면 [키] [설명] [스위치] 한 줄 · 좁으면 키와 스위치가 윗줄, 설명이 아랫줄
        bool Stacked(int width) { return width - Pad * 3 - KeysWidth - SideWidth < body.Height * 13; }
        int TextWidth(int width) { return Math.Max(40, Stacked(width) ? width - Pad * 2 : width - Pad * 4 - KeysWidth - SideWidth); }
        // 켜짐·꺼짐 중 긴 쪽에 맞춰요: 누를 때 높이가 바뀌면 아래 줄과 겹쳐요
        int TextHeight(int width)
        {
            var area = new Size(TextWidth(width), 999);
            return new[] { true, false }.Max(on => TextRenderer.MeasureText(HeadlineFor(on), head, area, Wrap).Height + 2 + TextRenderer.MeasureText(ExplainFor(on), body, area, Wrap).Height);
        }
        int SideHeight { get { return Track + 2 + body.Height; } }
        internal int HeightFor(int width)
        {
            return Stacked(width) ? Pad * 2 + SideHeight + 6 + TextHeight(width) : Pad * 2 + Math.Max(SideHeight, TextHeight(width));
        }

        protected override void OnCheckedChanged(EventArgs e) { base.OnCheckedChanged(e); Invalidate(); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Theme.Back);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            bool found = BackColor.ToArgb() == Theme.Accent.ToArgb();   // '설정 찾기'가 이 줄을 표시할 때
            var frame = new RectangleF(1, 1, Width - 3, Height - 3);
            PhoneUi.Look.FillRound(g, Theme.Panel, frame, 10);
            PhoneUi.Look.DrawRound(g, Checked || found ? Theme.AccentText : Theme.Line, found || Focused && ShowFocusCues ? 2.5f : Checked ? 1.6f : 1f, frame, 10);

            bool stacked = Stacked(Width);
            int sideTop = stacked ? Pad : (Height - SideHeight) / 2, middle = sideTop + SideHeight / 2;
            int x = Pad;
            string[] keys = { "Win", "Shift", "S" };
            for (int i = 0; i < keys.Length; i++)
            {
                if (i > 0) x += Join(g, "+", body, x, middle);
                x += SnipKeyUi.DrawCap(g, keys[i], cap, x, middle);
            }
            Join(g, "→", head, x + 8, middle);

            int tw = TextWidth(Width), tx = stacked ? Pad : Pad * 2 + KeysWidth;
            int headHeight = TextRenderer.MeasureText(Headline, head, new Size(tw, 999), Wrap).Height;
            int ty = stacked ? Pad + SideHeight + 6 : (Height - headHeight - 2 - TextRenderer.MeasureText(Explain, body, new Size(tw, 999), Wrap).Height) / 2;
            TextRenderer.DrawText(g, Headline, head, new Rectangle(tx, ty, tw, headHeight), Theme.Ink, Wrap);
            TextRenderer.DrawText(g, Explain, body, new Rectangle(tx, ty + headHeight + 2, tw, Height - ty - headHeight - 2), Theme.Sub, Wrap);

            int w = Track * 2, sx = Width - Pad - w;
            Color off = Theme.Dark ? Color.FromArgb(70, 78, 92) : Color.FromArgb(176, 184, 194);
            PhoneUi.Look.FillRound(g, Checked ? PhoneUi.Look.Accent : off, new RectangleF(sx, sideTop, w, Track), Track / 2f);
            using (var knob = new SolidBrush(Color.White)) g.FillEllipse(knob, sx + 3 + (Checked ? w - Track : 0), sideTop + 3, Track - 6, Track - 6);
            TextRenderer.DrawText(g, State, body, new Rectangle(sx - 4, sideTop + Track + 2, w + 8, body.Height), Checked ? Theme.AccentText : Theme.Sub,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
        }

        static int Join(Graphics g, string text, Font font, int x, int middle)
        {
            Size s = TextRenderer.MeasureText(text, font);
            TextRenderer.DrawText(g, text, font, new Point(x, middle - s.Height / 2), Theme.Sub);
            return s.Width;
        }

        protected override void Dispose(bool disposing) { if (disposing) { head.Dispose(); body.Dispose(); cap.Dispose(); } base.Dispose(disposing); }
    }

    // 홈 '화면 캡처' 칸의 작은 칩 — 켜져 있을 때만 보이고, 누르면 설정의 카드로 가요
    internal sealed class SnipKeyChip : Control
    {
        const string Keys_ = "Win+Shift+S", Words = "척척 캡처";
        readonly Font cap, word;
        bool hover;

        internal SnipKeyChip(float zoom)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            cap = Theme.Bold(9f * zoom); word = Theme.Font(9f * zoom);
            Text = Keys_ + " " + Words; AccessibleName = Keys_ + " 는 " + Words + " · 설정 열기"; AccessibleRole = AccessibleRole.PushButton;
            Cursor = Cursors.Hand; TabStop = true; Height = cap.Height + 12;
        }

        int Dot { get { return Height / 4; } }
        int ShortWidth { get { return Dot * 2 + 8 + SnipKeyUi.CapWidth(Keys_, cap) + Dot; } }
        internal int IdealWidth { get { return ShortWidth + TextRenderer.MeasureText(Words, word).Width + 4; } }
        internal bool ShowsWords { get { return Width >= IdealWidth; } }

        // 알약 밖 모서리는 칸 밖으로(카드 위에 네모 자국이 남지 않게)
        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Width < 1 || Height < 1) return;
            using (var path = PhoneUi.Look.Round(new RectangleF(0, 0, Width, Height), Height / 2f)) Region = new Region(path);
        }
        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Enter || k == Keys.Space || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) { e.Handled = true; OnClick(EventArgs.Empty); }
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PhoneUi.Look.Card);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var frame = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            PhoneUi.Look.FillRound(g, hover ? Theme.AccentSoft : PhoneUi.Look.Card2, frame, Height / 2f);
            PhoneUi.Look.DrawRound(g, Focused ? Theme.AccentText : Theme.Line, Focused ? 2f : 1f, frame, Height / 2f);
            using (var on = new SolidBrush(Theme.Tone(Color.FromArgb(46, 160, 100)))) g.FillEllipse(on, Dot, (Height - Dot) / 2, Dot, Dot);
            int x = Dot * 2 + 6;
            x += SnipKeyUi.DrawCap(g, Keys_, cap, x, Height / 2) + 4;
            if (ShowsWords) TextRenderer.DrawText(g, Words, word, new Rectangle(x, 0, Width - x, Height), Theme.Ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPrefix);
        }

        protected override void Dispose(bool disposing) { if (disposing) { cap.Dispose(); word.Dispose(); } base.Dispose(disposing); }
    }

    // Win+Shift+S 를 처음 눌렀을 때 한 번만 뜨는 안내. 초점을 뺏지 않아요.
    internal sealed class SnipKeyNotice : Form
    {
        internal readonly Button Off, Ok;

        internal SnipKeyNotice(Action turnOff)
        {
            Font = Theme.Font(10f); BackColor = Theme.Panel; ForeColor = Theme.Ink;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true; StartPosition = FormStartPosition.Manual;
            Text = "척척 캡처 안내";
            int unit = TextRenderer.MeasureText("가", Font).Height, pad = unit, inner = unit * 19;
            var title = new Label { Text = "척척 캡처가 열렸어요", Font = Theme.Bold(11f), AutoSize = true, MaximumSize = new Size(inner, 0), Location = new Point(pad, pad), ForeColor = Theme.Ink };
            var body = new Label { Text = "Win+Shift+S를 척척이 대신 받고 있어요. 원래 Windows 캡처 도구로 돌리려면 [끄기]를 누르세요. 나중에는 설정 > 화면 도구 맨 위 스위치로 바꿔요.",
                AutoSize = true, MaximumSize = new Size(inner, 0), ForeColor = Theme.Sub };
            Controls.AddRange(new Control[] { title, body });
            body.Location = new Point(pad, pad + title.PreferredSize.Height + unit / 2);
            int y = body.Top + body.PreferredSize.Height + unit, h = unit * 2;
            int okWidth = unit * 7, offWidth = unit * 5;
            Ok = Ui.MainButton("알겠어요", new Rectangle(pad + inner - okWidth, y, okWidth, h));
            Off = Ui.SubButton("끄기", new Rectangle(Ok.Left - offWidth - unit / 2, y, offWidth, h));
            Ok.Click += delegate { Close(); };
            Off.Click += delegate { Close(); turnOff(); };
            Controls.AddRange(new Control[] { Off, Ok });
            ClientSize = new Size(inner + pad * 2, y + h + pad);
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 16, wa.Top + 16);   // 오른쪽 아래는 캡처 미리보기 자리라 위에 띄워요
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE; return cp; }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (var pen = new Pen(Theme.AccentText)) e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    // 🎬 움직임 녹화: 고른 곳을 찍어 GIF로 저장하고, 파일을 복사해 Ctrl+V로 붙일 수 있게
    // 11/30 2차: 최대 10초 · ESC 누르면 바로 끝 · 끝나면 편집 창에서 어디서부터 어디까지 넣을지 자르기
    internal static class GifRecorder
    {
        static bool busy;

        // 녹화를 끝낼 때인지: 프레임이 다 찼거나, 안내한 최대 시간이 지났거나, ESC 를 눌렀거나. 화면 찍기가 계속 실패해도 끝나요
        internal static bool Ends(int frames, int total, double elapsed, int seconds, bool escHit)
        {
            return frames >= total || elapsed >= seconds || escHit;
        }

        // 끝낼 때면 정리(release)부터 하고, 장면이 2장 미만이면 저장하지 않고 버려요. 끝냈으면 true
        internal static bool Step(List<Bitmap> frames, int total, double elapsed, int seconds, bool escHit, Action release, Action keep, Action<string> say)
        {
            if (!Ends(frames.Count, total, elapsed, seconds, escHit)) return false;
            release();
            if (frames.Count >= 2) { keep(); return true; }
            foreach (Bitmap b in frames) b.Dispose();
            frames.Clear(); busy = false;
            say("녹화한 장면이 모자라서 저장하지 않았어요. 너무 빨리 끝냈거나 화면이 잠겨 있었는지 보고 다시 녹화해 주세요.");
            return true;
        }

        internal static void Record(Rectangle area)
        {
            if (busy) { Toast.Show("이미 녹화하고 있어요."); return; }
            int seconds = 10;
            int.TryParse(Store.Get("캡처.녹화초", "10"), out seconds);
            seconds = Math.Max(1, Math.Min(10, seconds));
            const int fps = 10;
            int total = seconds * fps;
            // 큰 곳은 줄여서 찍음(가로 최대 900) — 파일 크기·메모리 아끼기
            double scale = Math.Min(1.0, 900.0 / Math.Max(1, area.Width));
            Size outSize = new Size(Math.Max(1, (int)(area.Width * scale)), Math.Max(1, (int)(area.Height * scale)));
            var frames = new List<Bitmap>();
            busy = true;
            // 녹화하는 곳 바깥에 빨간 테두리(찍히지 않게 3px 바깥) · 마우스는 통과
            // 창 하나로 네모 테두리(속은 투명) — 막대 4개는 Windows 최소 크기 때문에 두껍게 보였음
            var edges = new List<Form>();
            System.Windows.Forms.Timer timer = null;
            Bitmap full = null;
            IDisposable dotsOut = null;
            // 타이머·비트맵·테두리·점 숨김을 한 번에 정리(끝·버림·시작 실패가 모두 이 길)
            Action release = delegate
            {
                if (timer != null) { timer.Stop(); timer.Dispose(); timer = null; }
                if (full != null) { full.Dispose(); full = null; }
                if (dotsOut != null) { dotsOut.Dispose(); dotsOut = null; }
                foreach (var f in edges) { try { f.Close(); f.Dispose(); } catch { } }
                edges.Clear();
            };
            bool escWas;
            try
            {
                var frameForm = new RecordingFrame(area); edges.Add(frameForm); frameForm.Show();
                Toast.Show("● 녹화 중… 최대 " + seconds + "초 · ESC 누르면 바로 끝나요");
                escWas = (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0;   // 이미 눌려 있던 ESC(캡처 고르기 취소 등)는 무시
                full = new Bitmap(area.Width, area.Height, PixelFormat.Format24bppRgb);
                dotsOut = ClickDots.Out(true);   // 12/3: 클릭 번호 점은 녹화 구간 내내 숨김(프레임마다 기다리지 않게)
                timer = new System.Windows.Forms.Timer { Interval = 1000 / fps };
            }
            catch (Exception ex) { release(); busy = false; Store.Log("녹화 시작 " + ex.Message); Toast.Show("녹화를 시작하지 못했어요."); return; }
            var clock = System.Diagnostics.Stopwatch.StartNew();
            timer.Tick += delegate
            {
                if (full == null) return;
                try
                {
                    using (Graphics g = Graphics.FromImage(full))
                    {
                        g.CopyFromScreen(area.Location, Point.Empty, area.Size);
                        Point c = Cursor.Position;   // 마우스 화살표도 같이(사용법 녹화용)
                        if (area.Contains(c)) Cursors.Default.Draw(g, new Rectangle(c.X - area.X, c.Y - area.Y, 32, 32));
                    }
                    var fr = new Bitmap(outSize.Width, outSize.Height, PixelFormat.Format24bppRgb);
                    using (Graphics g = Graphics.FromImage(fr))
                    {
                        g.InterpolationMode = scale < 1 ? InterpolationMode.HighQualityBilinear : InterpolationMode.NearestNeighbor;
                        g.DrawImage(full, new Rectangle(Point.Empty, outSize));
                    }
                    frames.Add(fr);
                }
                catch (Exception ex) { Store.Log("녹화 " + ex.Message); }
                bool escNow = (Native.GetAsyncKeyState(0x1B) & 0x8000) != 0;
                bool escHit = escNow && !escWas; escWas = escNow;   // 새로 누른 순간만
                Step(frames, total, clock.Elapsed.TotalSeconds, seconds, escHit, release, delegate
                {
                    try
                    {
                        if (!Store.GetBool("캡처.녹화편집", true)) { Finish(frames, 100 / fps, Store.Get("캡처.녹화형식", "GIF")); return; }
                        var ed = new GifEditForm(frames, 100 / fps);
                        ed.Saved += delegate (int a, int b, string fmt)
                        {
                            var kept = frames.GetRange(a, b - a + 1);
                            for (int i = 0; i < frames.Count; i++) if (i < a || i > b) frames[i].Dispose();
                            Finish(kept, 100 / fps, fmt);
                        };
                        ed.Dropped += delegate { foreach (var b2 in frames) b2.Dispose(); busy = false; Toast.Show("녹화를 버렸어요."); };
                        ed.Show();
                    }
                    catch (Exception ex) { foreach (var b2 in frames) b2.Dispose(); busy = false; Store.Log("녹화 마무리 " + ex.Message); Toast.Show("녹화를 저장하지 못했어요."); }
                }, Toast.Show);
            };
            timer.Start();
        }

        static void Finish(List<Bitmap> frames, int delayCs, string fmt)
        {
            fmt = (fmt ?? "GIF").ToUpperInvariant();
            if (fmt != "MP4" && fmt != "AVI") fmt = "GIF";
            Toast.Show("녹화 끝 · " + fmt + " 만드는 중…");
            var ui = SynchronizationContext.Current;
            var th = new Thread(delegate ()
            {
                string file = null, note = ""; Bitmap preview = null;
                try
                {
                    string dir = CaptureForm.CaptureDir();
                    Directory.CreateDirectory(dir);
                    string stem = Path.Combine(dir, "녹화_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                    file = stem + "." + fmt.ToLowerInvariant();
                    if (fmt == "MP4")
                    {
                        try { VideoWriter.WriteMp4(frames, delayCs, file); }
                        catch (Exception ex)
                        {   // MP4 만드는 부품이 없는 PC(일부 회사·N 버전 Windows) → AVI로 대신
                            Store.Log("MP4 저장 실패 → AVI " + ex.Message);
                            try { File.Delete(file); } catch { }
                            file = stem + ".avi"; VideoWriter.WriteAvi(frames, delayCs, file); note = "\n(이 PC는 MP4를 못 만들어서 AVI로 저장했어요)";
                        }
                    }
                    else if (fmt == "AVI") VideoWriter.WriteAvi(frames, delayCs, file);
                    else WriteGif(frames, delayCs, file);
                    preview = new Bitmap(frames[frames.Count / 2]);
                }
                catch (Exception ex) { Store.Log("녹화 저장 " + ex.Message); file = null; }
                finally { foreach (var b in frames) b.Dispose(); busy = false; }
                string f2 = file, n2 = note; Bitmap pv = preview;
                ui.Post(delegate
                {
                    if (f2 == null) { Toast.Show(fmt + "로 저장하지 못했어요."); return; }
                    CopyFile(f2);
                    Action open = delegate { try { Process.Start("explorer.exe", "/select,\"" + f2 + "\""); } catch { } };
                    string kb = (new FileInfo(f2).Length / 1024).ToString("N0");
                    string ext = Path.GetExtension(f2).TrimStart('.').ToUpperInvariant();
                    string msg = "움직이는 캡처를 복사했어요 (" + ext + " · " + kb + "KB).\n메신저·메일·폴더에 Ctrl+V 하면 " + ext + " 파일이 붙어요." + n2;
                    if (pv != null && Store.GetBool("캡처미리보기", true)) Toast.ShowImage(msg, pv, open); else Toast.Done(msg, open);
                    Sounds.Play("소리.캡처", "끄기");
                }, null);
            });
            th.IsBackground = true; th.Start();
        }

        // 파일 자체를 클립보드에 — 붙이는 곳에서 GIF 파일로 들어감(그림으로 넣으면 첫 장만 붙음)
        static void CopyFile(string file)
        {
            var list = new System.Collections.Specialized.StringCollection();
            list.Add(file);
            for (int i = 0; i < 5; i++)
            {
                try { var d = new DataObject(); d.SetFileDropList(list); Clipboard.SetDataObject(d, true); return; }
                catch (Exception ex) { if (i == 4) Store.Log("녹화 복사 " + ex.Message); Thread.Sleep(60); }
            }
        }

        // Windows 기본 GIF 저장(한 장짜리)을 이어 붙여 움직이는 GIF로 — 추가 프로그램 없이
        internal static void WriteGif(List<Bitmap> frames, int delayCs, string file)
        {
            using (var fs = new FileStream(file, FileMode.Create, FileAccess.Write))
            {
                bool first = true;
                foreach (Bitmap frame in frames)
                {
                    byte[] b;
                    using (var ms = new MemoryStream()) { frame.Save(ms, ImageFormat.Gif); b = ms.ToArray(); }
                    int p = 6;
                    int w = b[p] | (b[p + 1] << 8), h = b[p + 2] | (b[p + 3] << 8);
                    byte packed = b[p + 4]; p += 7;
                    bool gct = (packed & 0x80) != 0;
                    int gsz = gct ? 3 * (1 << ((packed & 7) + 1)) : 0, gpos = p;
                    p += gsz;
                    if (first)
                    {
                        byte[] head = Encoding.ASCII.GetBytes("GIF89a");
                        fs.Write(head, 0, 6);
                        fs.Write(new byte[] { (byte)w, (byte)(w >> 8), (byte)h, (byte)(h >> 8), 0x70, 0, 0 }, 0, 7);
                        byte[] loop = { 0x21, 0xFF, 0x0B, (byte)'N', (byte)'E', (byte)'T', (byte)'S', (byte)'C', (byte)'A', (byte)'P', (byte)'E',
                                        (byte)'2', (byte)'.', (byte)'0', 3, 1, 0, 0, 0 };   // 계속 되풀이
                        fs.Write(loop, 0, loop.Length);
                        first = false;
                    }
                    while (p < b.Length && b[p] == 0x21) { p += 2; while (b[p] != 0) p += b[p] + 1; p++; }   // 원래 붙은 확장 블록은 건너뜀
                    if (p >= b.Length || b[p] != 0x2C) throw new InvalidDataException("GIF 장면을 읽지 못했어요");
                    fs.Write(new byte[] { 0x21, 0xF9, 4, 0x04, (byte)delayCs, (byte)(delayCs >> 8), 0, 0 }, 0, 8);   // 장면 사이 시간
                    byte[] desc = new byte[10]; Array.Copy(b, p, desc, 0, 10); p += 10;
                    byte dp = desc[9];
                    if ((dp & 0x80) == 0 && gct)
                    {   // 전체 색표를 이 장면의 색표로 옮김(장면마다 색이 달라도 되게)
                        desc[9] = (byte)(0x80 | (dp & 0x40) | (packed & 7));
                        fs.Write(desc, 0, 10); fs.Write(b, gpos, gsz);
                    }
                    else
                    {
                        fs.Write(desc, 0, 10);
                        if ((dp & 0x80) != 0) { int lsz = 3 * (1 << ((dp & 7) + 1)); fs.Write(b, p, lsz); p += lsz; }
                    }
                    int s = p; p++;
                    while (b[p] != 0) p += b[p] + 1;
                    p++;
                    fs.Write(b, s, p - s);
                }
                fs.WriteByte(0x3B);
            }
        }
    }

    // 🎞 MP4·AVI 저장 — 설치·인터넷 없이 Windows 안에 든 것만 씀
    internal static class VideoWriter
    {
        // AVI(MJPEG): 장면마다 JPG 한 장 — Windows 기본 플레이어로 열림
        internal static void WriteAvi(List<Bitmap> frames, int delayCs, string file)
        {
            int w = frames[0].Width, h = frames[0].Height, n = frames.Count;
            ImageCodecInfo jpg = null;
            foreach (var c in ImageCodecInfo.GetImageEncoders()) if (c.FormatID == ImageFormat.Jpeg.Guid) jpg = c;
            var ep = new EncoderParameters(1); ep.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 88L);
            var sizes = new List<int>(); var offs = new List<int>(); int maxSz = 0;
            using (var fs = new FileStream(file, FileMode.Create, FileAccess.ReadWrite))
            using (var bw = new BinaryWriter(fs))
            {
                Action<string> F = delegate (string s) { bw.Write(Encoding.ASCII.GetBytes(s)); };
                F("RIFF"); bw.Write(0); F("AVI ");
                F("LIST"); bw.Write(192); F("hdrl");
                F("avih"); bw.Write(56); long avih = fs.Position;
                bw.Write(delayCs * 10000); bw.Write(0); bw.Write(0); bw.Write(0x10); bw.Write(n); bw.Write(0); bw.Write(1); bw.Write(0);
                bw.Write(w); bw.Write(h); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
                F("LIST"); bw.Write(116); F("strl");
                F("strh"); bw.Write(56); F("vids"); F("MJPG"); bw.Write(0); bw.Write((short)0); bw.Write((short)0); bw.Write(0);
                bw.Write(delayCs); bw.Write(100); bw.Write(0); bw.Write(n); long strhBuf = fs.Position; bw.Write(0); bw.Write(-1); bw.Write(0);
                bw.Write((short)0); bw.Write((short)0); bw.Write((short)w); bw.Write((short)h);
                F("strf"); bw.Write(40); bw.Write(40); bw.Write(w); bw.Write(h); bw.Write((short)1); bw.Write((short)24); F("MJPG");
                bw.Write(w * h * 3); bw.Write(0); bw.Write(0); bw.Write(0); bw.Write(0);
                F("LIST"); long moviSize = fs.Position; bw.Write(0); long movi = fs.Position; F("movi");
                foreach (Bitmap fr in frames)
                {
                    byte[] b; using (var ms = new MemoryStream()) { fr.Save(ms, jpg, ep); b = ms.ToArray(); }
                    offs.Add((int)(fs.Position - movi)); sizes.Add(b.Length); maxSz = Math.Max(maxSz, b.Length);
                    F("00dc"); bw.Write(b.Length); bw.Write(b); if ((b.Length & 1) == 1) bw.Write((byte)0);
                }
                long end = fs.Position;
                F("idx1"); bw.Write(16 * n);
                for (int i = 0; i < n; i++) { F("00dc"); bw.Write(0x10); bw.Write(offs[i]); bw.Write(sizes[i]); }
                long total = fs.Position;
                bw.Flush();
                fs.Position = 4; bw.Write((int)(total - 8));
                fs.Position = moviSize; bw.Write((int)(end - movi));
                fs.Position = avih + 4; bw.Write((int)((long)maxSz * 100 / Math.Max(1, delayCs)));
                fs.Position = avih + 28; bw.Write(maxSz);
                fs.Position = strhBuf; bw.Write(maxSz);
                bw.Flush();
            }
        }

        // MP4(H.264): Windows 미디어 파운데이션(윈도우에 기본으로 들어 있음)으로
        internal static void WriteMp4(List<Bitmap> frames, int delayCs, string file)
        {
            int w = frames[0].Width & ~1, h = frames[0].Height & ~1;   // H.264는 가로·세로가 짝수여야 함
            if (w < 2 || h < 2) throw new InvalidDataException("녹화가 너무 작아요");
            Check(MFStartup(0x20070, 0));
            IMFSinkWriter wr = null;
            try
            {
                Check(MFCreateSinkWriterFromURL(file, IntPtr.Zero, IntPtr.Zero, out wr));
                long size = ((long)w << 32) | (uint)h, rate = (100L << 32) | (uint)delayCs, par = (1L << 32) | 1;
                IMFMediaType o, i; Check(MFCreateMediaType(out o)); Check(MFCreateMediaType(out i));
                foreach (var m in new[] { o, i })
                {
                    Guid k = MT_MAJOR, v = MT_VIDEO; m.SetGUID(ref k, ref v);
                    k = MT_INTERLACE; m.SetUINT32(ref k, 2);
                    k = MT_SIZE; m.SetUINT64(ref k, size);
                    k = MT_RATE; m.SetUINT64(ref k, rate);
                    k = MT_PAR; m.SetUINT64(ref k, par);
                }
                Guid kk = MT_SUBTYPE, vv = FMT_H264; o.SetGUID(ref kk, ref vv);
                kk = MT_BITRATE; o.SetUINT32(ref kk, Math.Max(1000000, Math.Min(8000000, (int)((long)w * h * 30 / Math.Max(1, delayCs)))));
                kk = MT_SUBTYPE; vv = FMT_RGB32; i.SetGUID(ref kk, ref vv);
                kk = MT_STRIDE; i.SetUINT32(ref kk, w * 4);   // 위에서 아래로(뒤집히지 않게)
                int idx; wr.AddStream(o, out idx);
                wr.SetInputMediaType(idx, i, IntPtr.Zero);
                Marshal.ReleaseComObject(o); Marshal.ReleaseComObject(i);
                wr.BeginWriting();
                long dur = delayCs * 100000L, t = 0;
                int len = w * h * 4;
                foreach (Bitmap fr in frames)
                {
                    IMFMediaBuffer buf; Check(MFCreateMemoryBuffer(len, out buf));
                    IntPtr ptr; int mx, cur; buf.Lock(out ptr, out mx, out cur);
                    var bd = fr.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
                    try
                    {
                        byte[] row = new byte[w * 4];
                        for (int y = 0; y < h; y++)
                        {
                            Marshal.Copy(new IntPtr(bd.Scan0.ToInt64() + (long)y * bd.Stride), row, 0, row.Length);
                            Marshal.Copy(row, 0, new IntPtr(ptr.ToInt64() + (long)y * w * 4), row.Length);
                        }
                    }
                    finally { fr.UnlockBits(bd); buf.Unlock(); }
                    buf.SetCurrentLength(len);
                    IMFSample s; Check(MFCreateSample(out s));
                    s.AddBuffer(buf); s.SetSampleTime(t); s.SetSampleDuration(dur);
                    wr.WriteSample(idx, s);
                    Marshal.ReleaseComObject(s); Marshal.ReleaseComObject(buf);
                    t += dur;
                }
                wr.DoFinalize();
            }
            finally
            {
                if (wr != null) Marshal.ReleaseComObject(wr);
                MFShutdown();
            }
        }

        static void Check(int hr) { if (hr < 0) Marshal.ThrowExceptionForHR(hr); }
        static readonly Guid MT_MAJOR = new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f"), MT_VIDEO = new Guid("73646976-0000-0010-8000-00AA00389B71"),
            MT_SUBTYPE = new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5"), FMT_H264 = new Guid("34363248-0000-0010-8000-00AA00389B71"),
            FMT_RGB32 = new Guid("00000016-0000-0010-8000-00AA00389B71"), MT_BITRATE = new Guid("20332624-fb0d-4d9e-bd0d-cbf6786c102e"),
            MT_INTERLACE = new Guid("e2724bb8-e676-4806-b4b2-a8d6efb44ccd"), MT_SIZE = new Guid("1652c33d-d6b2-4012-b834-72030849a37d"),
            MT_RATE = new Guid("c459a2e8-3d2c-4e44-b132-fee5156c7bb0"), MT_PAR = new Guid("c6376a1e-8d0a-4027-be45-98caa4a7e8bb"),
            MT_STRIDE = new Guid("644b4e48-1e02-4516-b0eb-c01ca9d49ac6");

        [DllImport("mfplat.dll")] static extern int MFStartup(int version, int flags);
        [DllImport("mfplat.dll")] static extern int MFShutdown();
        [DllImport("mfplat.dll")] static extern int MFCreateMediaType(out IMFMediaType t);
        [DllImport("mfplat.dll")] static extern int MFCreateSample(out IMFSample s);
        [DllImport("mfplat.dll")] static extern int MFCreateMemoryBuffer(int max, out IMFMediaBuffer b);
        [DllImport("mfreadwrite.dll", CharSet = CharSet.Unicode)] static extern int MFCreateSinkWriterFromURL(string url, IntPtr stream, IntPtr attrs, out IMFSinkWriter w);

        // 칸 순서(vtable)만 맞추면 되는 COM 선언 — 안 쓰는 칸은 _숫자
        [ComImport, Guid("44ae0fa8-ea31-4109-8d2e-4cae4997c555"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaType
        {
            void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9();
            void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17();
            void SetUINT32([In] ref Guid key, int value);
            void SetUINT64([In] ref Guid key, long value);
            void _20();
            void SetGUID([In] ref Guid key, [In] ref Guid value);
        }

        [ComImport, Guid("c40a00f2-b93a-4d80-ae8c-5a1c634f58e4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSample
        {
            void _0(); void _1(); void _2(); void _3(); void _4(); void _5(); void _6(); void _7(); void _8(); void _9();
            void _10(); void _11(); void _12(); void _13(); void _14(); void _15(); void _16(); void _17(); void _18(); void _19();
            void _20(); void _21(); void _22(); void _23(); void _24(); void _25(); void _26(); void _27(); void _28(); void _29();
            void _30(); void _31(); void _32();
            void SetSampleTime(long t);
            void _34();
            void SetSampleDuration(long d);
            void _36(); void _37(); void _38();
            void AddBuffer(IMFMediaBuffer b);
        }

        [ComImport, Guid("045FA593-8799-42b8-BC8D-8968C6453507"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFMediaBuffer
        {
            void Lock(out IntPtr buf, out int max, out int cur);
            void Unlock();
            void _2();
            void SetCurrentLength(int len);
        }

        [ComImport, Guid("3137f1cd-fe5e-4805-a5d8-fb477448cb3d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IMFSinkWriter
        {
            void AddStream(IMFMediaType t, out int index);
            void SetInputMediaType(int index, IMFMediaType t, IntPtr encParams);
            void BeginWriting();
            void WriteSample(int index, IMFSample s);
            void _4(); void _5(); void _6(); void _7();
            void DoFinalize();
        }
    }

    // ✂ 녹화 편집: 앞뒤를 잘라 원하는 부분만 GIF로
    internal sealed class GifEditForm : Form
    {
        internal event Action<int, int, string> Saved;
        string fmt = "GIF"; readonly List<Button> fmtBtns = new List<Button>();
        internal event Action Dropped;
        readonly List<Bitmap> frames; readonly int delayCs;
        int cur, from, to; bool done;
        readonly PictureBox view = new PictureBox();
        readonly Panel strip = new Panel();
        readonly Label info = new Label();
        readonly Button playBtn;
        readonly System.Windows.Forms.Timer play = new System.Windows.Forms.Timer();
        static readonly Color Back = Color.FromArgb(32, 34, 40), Bar = Color.FromArgb(70, 74, 84), Pick = Color.FromArgb(46, 160, 140), Now = Color.FromArgb(255, 196, 0);

        internal GifEditForm(List<Bitmap> frames, int delayCs)
        {
            this.frames = frames; this.delayCs = Math.Max(2, delayCs);
            from = 0; to = frames.Count - 1;
            Text = "✂ 녹화 자르기 — 넣을 부분만 골라요"; TopMost = true; StartPosition = FormStartPosition.CenterScreen;
            BackColor = Back; ForeColor = Color.White; Font = new Font("Malgun Gothic", 10f); KeyPreview = true;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false; ShowInTaskbar = true;
            Size fs = frames[0].Size;
            double k = Math.Min(1.0, Math.Min(720.0 / fs.Width, 440.0 / fs.Height));
            int vw = Math.Max(360, (int)(fs.Width * k)), vh = Math.Max(120, (int)(fs.Height * k));
            ClientSize = new Size(vw + 24, vh + 256);
            view.SetBounds(12, 12, vw, vh); view.SizeMode = PictureBoxSizeMode.Zoom; view.BackColor = Color.Black; Controls.Add(view);
            strip.SetBounds(12, vh + 22, vw, 30); strip.Cursor = Cursors.Hand; Controls.Add(strip);
            typeof(Panel).GetProperty("DoubleBuffered", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(strip, true, null);
            strip.Paint += PaintStrip;
            MouseEventHandler seek = delegate (object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Go(IndexAt(e.X)); };
            strip.MouseDown += seek; strip.MouseMove += seek;
            info.SetBounds(12, vh + 58, vw, 24); info.ForeColor = Color.FromArgb(200, 205, 215); Controls.Add(info);
            int y = vh + 88, x = 12;
            Func<string, int, EventHandler, Button> mk = delegate (string txt, int w, EventHandler h)
            {
                var b = new Button { Text = txt, FlatStyle = FlatStyle.Flat, BackColor = Bar, ForeColor = Color.White, Cursor = Cursors.Hand };
                Theme.FlatStates(b); b.FlatAppearance.BorderSize = 0; b.SetBounds(x, y, w, 34); b.Click += h; Controls.Add(b); x += w + 6; return b;
            };
            mk("◀", 40, delegate { Go(cur - 1); });
            playBtn = mk("▶ 재생", 84, delegate { Toggle(); });
            mk("▶|", 40, delegate { Go(cur + 1); });
            mk("[ 여기서 시작", 112, delegate { from = cur; if (to < from) to = frames.Count - 1; Upd(); });
            mk("여기서 끝 ]", 104, delegate { to = cur; if (from > to) from = 0; Upd(); });
            x = 12; y += 42;
            var save = mk("✂ 이 부분만 저장·복사", 190, delegate { Save(); }); save.BackColor = Pick;
            mk("처음부터 끝까지", 130, delegate { from = 0; to = frames.Count - 1; Upd(); });
            mk("버리기", 80, delegate { if (SkinBox.Show(this, "녹화한 것을 버릴까요?", "척척 도우미", MessageBoxButtons.YesNo) == DialogResult.Yes) { done = true; Close(); if (Dropped != null) Dropped(); } });
            x = 12; y += 42;
            // 🎞 파일 형식(GIF·MP4·AVI) — 고른 것은 다음에도 기억
            fmt = Store.Get("캡처.녹화형식", "GIF").ToUpperInvariant();
            var fl = new Label { Text = "파일 형식", ForeColor = Color.FromArgb(200, 205, 215), AutoSize = true, Location = new Point(x, y + 8) };
            Controls.Add(fl); x += 80;
            foreach (string f in new[] { "GIF", "MP4", "AVI" })
            {
                string ff = f;
                var fb = mk(f, 70, delegate { fmt = ff; Store.Set("캡처.녹화형식", ff); PaintFmt(); });
                fb.Tag = f; fmtBtns.Add(fb);
            }
            var fh = new Label { Text = "GIF 바로 보임 · MP4 작고 선명 · AVI 어디서나 열림", ForeColor = Color.FromArgb(140, 146, 158), AutoSize = true, Location = new Point(x + 4, y + 8) };
            Controls.Add(fh);
            PaintFmt();
            var tip = new Label { Text = "Space 재생 · ←→ 한 장씩 · S 시작 · E 끝 · Enter 저장", ForeColor = Color.FromArgb(140, 146, 158), AutoSize = true };
            tip.Location = new Point(12, y + 42); Controls.Add(tip);
            play.Interval = this.delayCs * 10;
            play.Tick += delegate { int n = cur + 1; if (n > to || n < from) n = from; Go(n); };
            KeyDown += OnKey;
            FormClosing += delegate { play.Stop(); if (!done) { done = true; if (Dropped != null) Dropped(); } };
            Go(0);
        }

        void PaintFmt()
        {
            if (fmt != "MP4" && fmt != "AVI") fmt = "GIF";
            foreach (var b in fmtBtns) b.BackColor = (string)b.Tag == fmt ? Pick : Bar;
        }

        int IndexAt(int px) { return Math.Max(0, Math.Min(frames.Count - 1, (int)Math.Round(px * (frames.Count - 1) / (double)Math.Max(1, strip.Width - 1)))); }
        int PxOf(int i) { return frames.Count < 2 ? 0 : (int)(i * (strip.Width - 1) / (double)(frames.Count - 1)); }

        void PaintStrip(object s, PaintEventArgs e)
        {
            var g = e.Graphics; int h = strip.Height;
            g.Clear(Back);
            using (var b = new SolidBrush(Bar)) g.FillRectangle(b, 0, 8, strip.Width, h - 16);
            using (var b = new SolidBrush(Pick)) g.FillRectangle(b, PxOf(from), 6, Math.Max(3, PxOf(to) - PxOf(from) + 1), h - 12);
            using (var p = new Pen(Now, 3)) g.DrawLine(p, PxOf(cur), 0, PxOf(cur), h);
        }

        void Go(int i)
        {
            cur = Math.Max(0, Math.Min(frames.Count - 1, i));
            view.Image = frames[cur]; Upd();
        }

        void Upd()
        {
            double sec = delayCs / 100.0;
            info.Text = string.Format("지금 {0:0.0}초   ·   넣을 부분 {1:0.0}초 ~ {2:0.0}초 (길이 {3:0.0}초 · {4}장)",
                cur * sec, from * sec, (to + 1) * sec, (to - from + 1) * sec, to - from + 1);
            strip.Invalidate();
        }

        void Toggle()
        {
            if (play.Enabled) { play.Stop(); playBtn.Text = "▶ 재생"; }
            else { if (cur >= to || cur < from) Go(from); play.Start(); playBtn.Text = "⏸ 멈춤"; }
        }

        void Save()
        {
            if (done) return;
            done = true; play.Stop(); int a = from, b = to;
            view.Image = null; Close();
            if (Saved != null) Saved(a, b, fmt);
        }

        void OnKey(object s, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space) { Toggle(); e.Handled = true; e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Left) { Go(cur - 1); e.Handled = true; }
            else if (e.KeyCode == Keys.Right) { Go(cur + 1); e.Handled = true; }
            else if (e.KeyCode == Keys.S) { from = cur; if (to < from) to = frames.Count - 1; Upd(); }
            else if (e.KeyCode == Keys.E) { to = cur; if (from > to) from = 0; Upd(); }
            else if (e.KeyCode == Keys.Enter) { Save(); e.Handled = true; }
            // ESC는 아무것도 안 함(녹화를 ESC로 끝낸 손이 그대로 눌려도 녹화가 사라지지 않게)
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Space || keyData == Keys.Enter) { OnKey(this, new KeyEventArgs(keyData)); return true; }
            return base.ProcessDialogKey(keyData);
        }
    }

    internal sealed class RecordingFrame : Form
    {
        const int Gap = 2, Line = 2;        // 범위 빨간 테두리 두께 2px
        readonly Rectangle wanted;
        internal RecordingFrame(Rectangle area)
        {
            Rectangle o = area; o.Inflate(Gap + Line, Gap + Line);   // 녹화되는 곳 바깥에만 그림
            wanted = o;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            StartPosition = FormStartPosition.Manual; MinimumSize = new Size(1, 1); Bounds = o;
            BackColor = Color.Magenta; TransparencyKey = Color.Magenta;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT; return cp; }
        }
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x0024) { Marshal.WriteInt32(m.LParam, 24, 1); Marshal.WriteInt32(m.LParam, 28, 1); }
        }
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            if (!wanted.IsEmpty) { x = wanted.X; y = wanted.Y; width = wanted.Width; height = wanted.Height; }
            base.SetBoundsCore(x, y, width, height, specified);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            using (var b = new SolidBrush(Color.FromArgb(230, 43, 57)))
            {
                int w = ClientSize.Width, h = ClientSize.Height;
                e.Graphics.FillRectangle(b, 0, 0, w, Line); e.Graphics.FillRectangle(b, 0, h - Line, w, Line);
                e.Graphics.FillRectangle(b, 0, 0, Line, h); e.Graphics.FillRectangle(b, w - Line, 0, Line, h);
            }
        }
    }

    internal sealed class RecordingEdge : Form
    {
        internal RecordingEdge(Rectangle bounds)
        {
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
            wanted = bounds; MinimumSize = new Size(1, 1);
            StartPosition = FormStartPosition.Manual; Bounds = bounds; BackColor = RecordingBar.Red;
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= Native.WS_EX_NOACTIVATE | Native.WS_EX_TRANSPARENT | Native.WS_EX_LAYERED; return cp; }
        }
        [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, int key, byte alpha, int flags);
        readonly Rectangle wanted;
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); SetLayeredWindowAttributes(Handle, 0, 255, 2); Bounds = wanted; }
        // Windows가 창 최소 크기(가로 136·세로 37쯤)로 늘려 버려 테두리가 두껍게 보이던 문제 → 최소 크기를 1로
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == 0x0024) { Marshal.WriteInt32(m.LParam, 24, 1); Marshal.WriteInt32(m.LParam, 28, 1); }   // WM_GETMINMAXINFO · ptMinTrackSize
        }
        protected override void SetBoundsCore(int x, int y, int width, int height, BoundsSpecified specified)
        {
            if (!wanted.IsEmpty) { x = wanted.X; y = wanted.Y; width = wanted.Width; height = wanted.Height; }
            base.SetBoundsCore(x, y, width, height, specified);
        }
        internal static IEnumerable<RecordingEdge> Create()
        {
            // 화면을 덜 가리게 네 모서리 ㄱ자만 (44px · 3px)
            const int line = 3, arm = 44;
            foreach (var screen in Screen.AllScreens)
            {
                var b = screen.Bounds;
                foreach (bool right in new[] { false, true })
                    foreach (bool bottom in new[] { false, true })
                    {
                        yield return new RecordingEdge(new Rectangle(right ? b.Right - arm : b.Left, bottom ? b.Bottom - line : b.Top, arm, line));
                        yield return new RecordingEdge(new Rectangle(right ? b.Right - line : b.Left, bottom ? b.Bottom - arm : b.Top + line, line, arm - line));
                    }
            }
        }
    }

    internal static class WorkCalculations
    {
        internal static readonly string[] Conversions = {
            "kW → W", "W → kW", "mm² → sq", "sq → mm²",
            "원 → 만원", "만원 → 원", "원 → 억원", "억원 → 원", "만원 → 억원", "억원 → 만원"
        };
        static readonly decimal[] Factors = { 1000m, 0.001m, 1m, 1m, 0.0001m, 10000m, 0.00000001m, 100000000m, 0.0001m, 10000m };
        static readonly string[] Units = { "W", "kW", "sq", "mm²", "만원", "원", "억원", "원", "억원", "만원" };
        static readonly System.Text.RegularExpressions.Regex Number = new System.Text.RegularExpressions.Regex(
            @"\A\s*(?<number>[+-]?(?:[0-9]{1,3}(?:,[0-9]{3})+|[0-9]+)(?:\.[0-9]+)?|[+-]?\.[0-9]+)\s*(?:kw|w|mm[²2]|sq|억원|억|만원|만|원)?\s*\z",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        internal static bool TryConvert(string text, int conversion, out string result)
        {
            result = null;
            if (text == null || text.Length > 100 || conversion < 0 || conversion >= Factors.Length) return false;
            var match = Number.Match(text);
            decimal value;
            if (!match.Success || !decimal.TryParse(match.Groups["number"].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out value))
                return false;
            try
            {
                result = (value * Factors[conversion]).ToString("#,0.############################", CultureInfo.InvariantCulture) + " " + Units[conversion];
                return true;
            }
            catch (OverflowException) { return false; }
        }

        internal static int SuggestConversion(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) return 0;
            string value = text.Trim().ToLowerInvariant();
            if (value.EndsWith("kw")) return 0;
            if (value.EndsWith("w")) return 1;
            if (value.EndsWith("mm²") || value.EndsWith("mm2")) return 2;
            if (value.EndsWith("sq")) return 3;
            if (value.EndsWith("만원") || value.EndsWith("만")) return 5;
            if (value.EndsWith("억원") || value.EndsWith("억")) return 7;
            return value.EndsWith("원") ? 4 : 0;
        }

        internal static DateTime FromToday(DateTime today, int days) { return today.Date.AddDays(days); }
        internal static int DaysBetween(DateTime first, DateTime last) { return (last.Date - first.Date).Days; }
        internal static int WorkingDays(DateTime first, DateTime last, IEnumerable<DateTime> holidays)
        {
            first = first.Date; last = last.Date;
            int duration = DaysBetween(first, last) + 1;
            if (duration < 1) return 0;
            int count = duration / 7 * 5;
            for (int i = 0; i < duration % 7; i++)
                if (IsWeekday(first.AddDays(i))) count++;
            return count - holidays.Select(d => d.Date).Distinct().Count(d => d >= first && d <= last && IsWeekday(d));
        }
        static bool IsWeekday(DateTime date) { return date.DayOfWeek != DayOfWeek.Saturday && date.DayOfWeek != DayOfWeek.Sunday; }

        internal const string HolidayFile = "공휴일.txt";
        internal static bool TryHoliday(string line, out DateTime date)
        {
            return DateTime.TryParseExact(line.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }
        internal static HashSet<DateTime> Holidays()
        {
            var dates = new HashSet<DateTime>();
            foreach (string line in Store.ReadLines(HolidayFile))
            {
                DateTime date;
                if (TryHoliday(line, out date)) dates.Add(date);
            }
            return dates;
        }
    }

    internal class WorkTemplate
    {
        internal const string FileName = "공문내역서틀.txt";
        internal static readonly System.Text.RegularExpressions.Regex Field = new System.Text.RegularExpressions.Regex(
            @"\{(?<name>[\p{L}\p{N}_][\p{L}\p{N}_ ]{0,29})\}");
        internal readonly string Name, Body;
        internal WorkTemplate(string name, string body) { Name = name; Body = body; }
        public override string ToString() { return Name; }

        internal string[] Fields()
        {
            return Field.Matches(Body).Cast<System.Text.RegularExpressions.Match>()
                .Select(m => m.Groups["name"].Value.Trim()).Distinct().ToArray();
        }
        internal string Fill(IDictionary<string, string> values)
        {
            return Field.Replace(Body, delegate(System.Text.RegularExpressions.Match m)
            {
                string value;
                return values.TryGetValue(m.Groups["name"].Value.Trim(), out value) ? value : m.Value;
            });
        }
        internal static List<WorkTemplate> Load()
        {
            var lines = Store.ReadLines(FileName);
            if (lines.Length == 0) return new List<WorkTemplate> {
                new WorkTemplate("공문", "수신: {수신}\r\n제목: {제목}\r\n\r\n{내용}\r\n\r\n{날짜}"),
                new WorkTemplate("내역서", "내역서\r\n제목: {제목}\r\n작성일: {날짜}\r\n\r\n품목: {품목}\r\n금액: {금액}\r\n비고: {비고}")
            };
            var templates = new List<WorkTemplate>();
            foreach (string line in lines)
            {
                if (line.StartsWith("#")) continue;
                int tab = line.IndexOf('\t');
                if (tab > 0) templates.Add(new WorkTemplate(Store.Unescape(line.Substring(0, tab)), Store.Unescape(line.Substring(tab + 1))));
            }
            return templates;
        }
        internal static void Save(IEnumerable<WorkTemplate> templates)
        {
            Store.WriteLines(FileName, new[] { "# 이름<Tab>본문 (줄바꿈은 \\n)" }.Concat(
                templates.Select(t => Store.Escape(t.Name) + "\t" + Store.Escape(t.Body))));
        }
    }

    internal class WorkToolForm : Form
    {
        protected readonly TableLayoutPanel rows;
        protected readonly Label result;
        protected readonly FlowLayoutPanel buttons;
        // desc 를 주면 '한 가족 틀'(머리줄 · 카드 · 아래 단추줄). cardTitle 이 없으면 본문(Body)을 창이 직접 채워요
        protected readonly Panel Body;
        readonly FamilyFoot foot;

        protected WorkToolForm(string title, int height, string desc = null, string cardTitle = null)
        {
            Text = title; Font = Theme.Font(10f); BackColor = Theme.Back; ForeColor = Theme.Ink;
            bool family = desc != null;
            ClientSize = new Size(family ? 600 : 490, height); MinimumSize = new Size(family ? 560 : 440, height + 40);
            StartPosition = FormStartPosition.CenterScreen; ShowInTaskbar = false;
            MaximizeBox = false; MinimizeBox = false;
            rows = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, AutoScroll = true };
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));
            rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            if (family)
            {
                foot = new FamilyFoot(); result = foot.Status; buttons = foot.Buttons;
                Body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 12) };
                if (cardTitle != null)
                {
                    var card = new FamilyCard(cardTitle) { Dock = DockStyle.Fill };
                    card.Controls.Add(rows);
                    rows.BringToFront();
                    Body.Controls.Add(card);
                }
                CancelButton = closeButton = AddAction("닫기", 74, delegate { dropping = true; Close(); dropping = false; }, false);
                Controls.Add(Body); Controls.Add(foot); Controls.Add(new FamilyHead(title, desc));
                return;
            }
            var head = new Label { Text = title, Dock = DockStyle.Top, Height = 54, BackColor = Theme.Header,
                ForeColor = Color.White, Font = Theme.Bold(15f), Padding = new Padding(18, 13, 0, 0) };
            var body = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 12, 16, 8) };
            result = new Label { Dock = DockStyle.Bottom, Height = 47, BackColor = Theme.AccentSoft,
                ForeColor = Theme.Ink, Font = Theme.Bold(10f), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(9, 0, 0, 0) };
            buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft,
                Height = 51, Padding = new Padding(0, 8, 0, 0), WrapContents = false };
            CancelButton = closeButton = AddAction("닫기", 74, delegate { dropping = true; Close(); dropping = false; }, false);
            body.Controls.Add(rows); body.Controls.Add(result); body.Controls.Add(buttons);
            Controls.Add(body); Controls.Add(head);
        }

        readonly Button closeButton;
        bool dropping;   // [취소]를 누른 닫기(묻지 않고 버림)

        // 값을 바꾸는 창: '닫기' → '취소', X·Esc 는 바꾼 게 있으면 "저장할까요?"
        protected void SaveOrCancel(Func<bool> dirty, Func<bool> save, Action discard = null)
        {
            closeButton.Text = "취소";
            var tips = new ToolTip();
            tips.SetToolTip(closeButton, "바꾼 것을 버리고 닫아요.");
            Disposed += delegate { tips.Dispose(); };
            SaveAsk.Attach(this, null, delegate { return !dropping && dirty(); }, save, discard);
        }

        protected void AddField(string name, Control control, int height = 39)
        {
            int row = rows.RowCount++;
            rows.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            var label = new Label { Text = name, Dock = DockStyle.Fill, TextAlign = ContentAlignment.TopLeft,
                Padding = new Padding(0, 7, 0, 0), AutoEllipsis = true };
            control.AccessibleName = name;
            control.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            rows.Controls.Add(label, 0, row);
            rows.Controls.Add(control, 1, row);
        }

        // 12/3: 칸이 창보다 크면 창을 그만큼 키움(예전엔 흰 스크롤 막대가 생기고 아래 칸이 가려졌음)
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            PerformLayout();   // 머리줄 높이(설명 줄 수)가 정해진 뒤에 재요
            int need = 0;
            foreach (RowStyle style in rows.RowStyles) need += (int)Math.Ceiling(style.Height);
            int more = need + 8 - rows.ClientSize.Height;
            if (more <= 0) return;
            more = Math.Min(more, Screen.FromControl(this).WorkingArea.Height - 40 - Height);
            if (more > 0) { Height += more; if (TopLevel) Top = Math.Max(0, Top - more / 2); }
        }

        protected Button AddAction(string text, int width, Action click, bool primary)
        {
            if (foot != null)
                return foot.Add(text, primary ? FamilyKind.Primary : text.Contains("지우기") || text.Contains("멈춤") ? FamilyKind.Danger : FamilyKind.Normal, click);
            var button = primary ? Ui.MainButton(text, new Rectangle(0, 0, width, 35))
                : Ui.SubButton(text, new Rectangle(0, 0, width, 35));
            button.Click += delegate { click(); };
            buttons.Controls.Add(button);
            return button;
        }

        protected static ComboBox Choice(object[] choices, int selected)
        {
            var list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            list.Items.AddRange(choices);
            list.SelectedIndex = selected;
            return list;
        }

        protected void Submit(string text, bool paste, Action<string, bool> deliver)
        {
            if (String.IsNullOrWhiteSpace(text)) return;
            if (paste) Close();
            deliver(text, paste);
        }
    }

    internal sealed class UnitConverterForm : WorkToolForm
    {
        internal UnitConverterForm(string selection, bool canReplace, Action<string, bool> deliver)
            : base("숫자 단위 바꾸기", 250)
        {
            var input = new TextBox { Text = selection != null && selection.Length <= 100 ? selection.Trim() : "", MaxLength = 100 };
            var type = Choice(WorkCalculations.Conversions, WorkCalculations.SuggestConversion(input.Text));
            AddField("숫자", input);
            AddField("변환 방향", type);
            string converted = null;
            var copy = AddAction("복사", 78, delegate { Submit(converted, false, deliver); }, false);
            Button replace = canReplace ? AddAction("선택 바꾸기", 136, delegate { Submit(converted, true, deliver); }, true) : null;
            AcceptButton = replace ?? copy;
            Action refresh = delegate
            {
                bool ok = WorkCalculations.TryConvert(input.Text, type.SelectedIndex, out converted);
                result.Text = ok ? converted : "숫자를 입력해 주세요. 예 1,500.5";
                copy.Enabled = ok;
                if (replace != null) replace.Enabled = ok;
            };
            input.TextChanged += delegate { refresh(); };
            type.SelectedIndexChanged += delegate { refresh(); };
            refresh();
        }
    }

    internal sealed class DateCalculatorForm : WorkToolForm
    {
        internal DateCalculatorForm(bool excludeHolidays, Action<string, bool> deliver)
            : base("날짜 계산기", 330)
        {
            var mode = Choice(new[] { "오늘 + N일", "두 날짜 사이", "근무일 수" }, 0);
            var offset = new NumericUpDown { Minimum = -365000, Maximum = 365000 };
            var first = new DateTimePicker { Format = DateTimePickerFormat.Short };
            var last = new DateTimePicker { Format = DateTimePickerFormat.Short };
            var holidays = excludeHolidays ? WorkCalculations.Holidays() : new HashSet<DateTime>();
            AddField("계산 방법", mode);
            AddField("더할 일수", offset);
            AddField("시작일", first);
            AddField("종료일", last);
            string calculated = null;
            var copy = AddAction("결과 복사", 110, delegate { Submit(calculated, false, deliver); }, true);
            AcceptButton = copy;
            Action refresh = delegate
            {
                bool fromToday = mode.SelectedIndex == 0;
                foreach (Control control in rows.Controls)
                {
                    int row = rows.GetRow(control);
                    bool visible = row == 0 || (fromToday ? row == 1 : row >= 2);
                    control.Visible = visible;
                    rows.RowStyles[row].Height = visible ? 39 : 0;
                }
                calculated = null;
                if (fromToday)
                {
                    try { calculated = WorkCalculations.FromToday(DateTime.Today, (int)offset.Value).ToString("yyyy-MM-dd (ddd)", new CultureInfo("ko-KR")); }
                    catch (ArgumentOutOfRangeException) { }
                    result.Text = calculated ?? "계산 가능한 날짜 범위를 벗어났어요.";
                }
                else if (first.Value.Date > last.Value.Date) result.Text = "종료일을 시작일 이후로 골라 주세요.";
                else if (mode.SelectedIndex == 1)
                {
                    calculated = WorkCalculations.DaysBetween(first.Value, last.Value) + "일";
                    result.Text = calculated + " · 종료일에서 시작일을 뺀 값";
                }
                else
                {
                    calculated = WorkCalculations.WorkingDays(first.Value, last.Value, holidays) + "일";
                    result.Text = calculated + " · 시작일·종료일 포함, 주말" + (excludeHolidays ? "·등록 공휴일" : "") + " 제외";
                }
                copy.Enabled = calculated != null;
            };
            mode.SelectedIndexChanged += delegate { refresh(); };
            offset.ValueChanged += delegate { refresh(); };
            first.ValueChanged += delegate { refresh(); };
            last.ValueChanged += delegate { refresh(); };
            refresh();
        }
    }

    internal sealed class TemplateFillForm : WorkToolForm
    {
        internal TemplateFillForm(string today, bool canInsert, Action<string, bool> deliver)
            : base("공문·내역서 틀 넣기", 405)
        {
            var templates = WorkTemplate.Load();
            var template = Choice(templates.ToArray(), templates.Count == 0 ? -1 : 0);
            AddField("틀 고르기", template);
            var fields = new Dictionary<string, TextBox>();
            Func<string> filled = delegate
            {
                var selected = template.SelectedItem as WorkTemplate;
                return selected == null ? null : selected.Fill(fields.ToDictionary(pair => pair.Key, pair => pair.Value.Text));
            };
            var copy = AddAction("복사", 78, delegate { Submit(filled(), false, deliver); }, false);
            Button insert = canInsert ? AddAction("넣기", 88, delegate { Submit(filled(), true, deliver); }, true) : null;
            AcceptButton = insert ?? copy;
            Action refresh = delegate
            {
                rows.SuspendLayout();
                try
                {
                    foreach (Control control in rows.Controls.Cast<Control>().Where(c => rows.GetRow(c) > 0).ToArray()) control.Dispose();
                    while (rows.RowStyles.Count > 1) rows.RowStyles.RemoveAt(rows.RowStyles.Count - 1);
                    rows.RowCount = 1; fields.Clear();
                    var selected = template.SelectedItem as WorkTemplate;
                    if (selected != null)
                    {
                        foreach (string field in selected.Fields())
                        {
                            var input = new TextBox { Text = field == "날짜" ? today : "", Multiline = field == "내용", AcceptsReturn = field == "내용" };
                            if (input.Multiline) input.Height = 69;
                            fields.Add(field, input);
                            AddField(field, input, input.Multiline ? 79 : 39);
                        }
                    }
                    copy.Enabled = selected != null;
                    if (insert != null) insert.Enabled = selected != null;
                    result.Text = selected == null ? "설정에서 사용할 틀을 먼저 만들어 주세요." : "빈칸을 채운 뒤 복사하거나 문서에 넣어요.";
                }
                finally { rows.ResumeLayout(true); }
            };
            template.SelectedIndexChanged += delegate { refresh(); };
            refresh();
        }
    }

    internal sealed class TemplateEditForm : WorkToolForm
    {
        internal TemplateEditForm() : base("공문·내역서 틀 편집", 475)
        {
            var templates = WorkTemplate.Load();
            var list = Choice(templates.ToArray(), templates.Count == 0 ? -1 : 0);
            var name = new TextBox { MaxLength = 80 };
            var body = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, AcceptsReturn = true, Height = 188 };
            AddField("저장된 틀", list);
            AddField("이름", name);
            AddField("본문", body, 197);
            result.Text = "채울 칸은 {제목}, {수신}, {날짜}처럼 적어요.";
            Action refresh = delegate
            {
                var item = list.SelectedItem as WorkTemplate;
                name.Text = item == null ? "" : item.Name;
                body.Text = item == null ? "" : item.Body;
            };
            Action<int> reload = delegate(int index)
            {
                list.Items.Clear(); list.Items.AddRange(templates.ToArray());
                list.SelectedIndex = index;
                refresh();
            };
            list.SelectedIndexChanged += delegate { refresh(); };
            Func<bool> keep = delegate
            {
                if (String.IsNullOrWhiteSpace(name.Text) || String.IsNullOrWhiteSpace(body.Text))
                {
                    result.Text = "이름과 본문을 입력해 주세요.";
                    return false;
                }
                int index = list.SelectedIndex;
                var entry = new WorkTemplate(name.Text.Trim(), body.Text);
                if (index < 0) { index = templates.Count; templates.Add(entry); }
                else templates[index] = entry;
                WorkTemplate.Save(templates);
                reload(index);
                result.Text = "틀을 저장했어요.";
                return true;
            };
            AddAction("저장", 78, delegate { keep(); }, true);
            AddAction("새 틀", 82, delegate { list.SelectedIndex = -1; refresh(); name.Focus(); }, false);
            AddAction("지우기", 74, delegate
            {
                int index = list.SelectedIndex;
                if (index < 0 || SkinBox.Show(this, "선택한 틀을 지울까요?", Text, MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                templates.RemoveAt(index); WorkTemplate.Save(templates);
                reload(Math.Min(index, templates.Count - 1));
            }, false);
            refresh();
            SaveOrCancel(delegate
            {
                var item = list.SelectedItem as WorkTemplate;
                return name.Text != (item == null ? "" : item.Name) || body.Text != (item == null ? "" : item.Body);
            }, keep);
        }
    }

    internal sealed class HolidayEditForm : WorkToolForm
    {
        internal HolidayEditForm() : base("공휴일 목록", 375)
        {
            var input = new TextBox { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical,
                Height = 185, Lines = Store.ReadLines(WorkCalculations.HolidayFile) };
            AddField("날짜 목록", input, 195);
            result.Text = "날짜를 한 줄에 하나씩 적어요. 예 2026-12-25";
            Func<bool> keep = delegate
            {
                var dates = new SortedSet<DateTime>();
                foreach (string line in input.Lines)
                {
                    if (String.IsNullOrWhiteSpace(line) || line.TrimStart().StartsWith("#")) continue;
                    DateTime date;
                    if (!WorkCalculations.TryHoliday(line, out date))
                    {
                        result.Text = "날짜를 YYYY-MM-DD 형식으로 적어 주세요.";
                        return false;
                    }
                    dates.Add(date);
                }
                Store.WriteLines(WorkCalculations.HolidayFile, dates.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
                return true;
            };
            AddAction("저장", 80, delegate { if (keep()) { DialogResult = DialogResult.OK; Close(); } }, true);
            string opened = input.Text;
            SaveOrCancel(delegate { return input.Text != opened; }, keep);
        }
    }


    internal enum SettingsGroup { Phrase, Macro, Screen, Format, Alarm, General, Look }

    // 설정 추가: BuildSettingsPage의 해당 그룹에서 AddCheck/AddText/AddChoice/AddNumber를 호출하세요.
    // 각 항목의 기본값을 함께 넘기면 그룹의 초기화 버튼에서 자동으로 되돌립니다.
    // 파일이나 Windows 설정은 AddReset에 초기화 동작과 확인 문구를 등록하세요.
    internal class SettingsForm : Form
    {
        // 12/3: 설정창도 고른 스킨(밝게/어둡게·대표 색)을 따라가요(예전엔 늘 남색 어두움)
        static Color Surface { get { return Theme.Back; } }
        static Color Field { get { return Soft.Field; } }
        static Color Light { get { return Theme.Ink; } }
        static Color Muted { get { return Theme.Sub; } }
        static Color Rail { get { return Theme.Dark ? Color.FromArgb(27, 31, 37) : Color.FromArgb(233, 236, 240); } }
        static readonly string[] Groups = { "문장 넣기", "매크로", "화면 도구", "날짜·금액·계산", "알리미", "일반", "화면 꾸미기" };
        internal const int WholeFrom = 5;   // 651: 이 번호(일반)부터는 척척 전체에 관한 묶음 → 왼쪽 목록에 구분선
        static readonly string[] GroupIcons ={ "text", "macro", "camera", "calendar", "bell", "gear", "palette" };
        static readonly Color[] GroupColors = { IconTile.Coral, IconTile.Amber, IconTile.Blue, IconTile.Mint, IconTile.Amber, IconTile.Gray, IconTile.Teal };
        static readonly string[] GroupWhen = { "자주 치는 글이나 바로 열기를 고칠 때", "같은 클릭·입력을 되풀이시키는 방법을 바꿀 때", "캡처·형광펜·창 다루기를 바꿀 때",
            "날짜·금액이 들어가는 모양을 바꿀 때", "알림이 오는 소리·방식을 바꿀 때", "켜기·보관·옮기기처럼 척척 전체를 손볼 때", "밝기·색·글자 크기·홈 모양을 바꿀 때" };
        static readonly string[] GroupAbout = { "자주 쓰는 글과 바로 열기를 다뤄요", "반복하는 클릭·입력을 녹화해서 대신 해요", "화면을 찍고, 표시하고, 창을 다뤄요",
            "날짜·금액을 넣고 계산해요", "정한 때에 알려 줘요", "켜기·보관·옮기기처럼 척척 전체에 관한 것", "밝기·색·글자 크기와 홈 모양을 골라요" };
        CardBoard board;
        SettingsCard card;
        SettingsDetails details;
        Label about;

        readonly Action<SettingsForm, SettingsGroup> build;
        readonly ListBox navigation;
        readonly TextBox search;
        readonly Dictionary<int, string> groupText = new Dictionary<int, string>();
        string query = "";
        readonly Label heading;
        readonly Panel workspace;
        readonly Button reset;
        readonly List<Action> defaults = new List<Action>();
        readonly ToolTip tips = new ToolTip { AutoPopDelay = 15000, InitialDelay = 300 };
        FlowLayoutPanel flow;
        TabPage preferredEditor;
        TabPage editorPage;
        Panel editorHost;
        Control[] editorControls;
        readonly List<Control> pausedEditorActions = new List<Control>();
        string resetDetail;
        bool resetting;
        readonly List<Action> previews = new List<Action>();
        internal const string MainScreenAction = "main-screen-action";
        internal readonly SettingsDraft Draft = new SettingsDraft();   // [저장] 전까지는 파일에 연 때 값 그대로

        internal SettingsForm(SettingsGroup group, Action<SettingsForm, SettingsGroup> build, Size workArea)
        {
            this.build = build;
            Text = "척척 도우미 설정";
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Surface; ForeColor = Light; Font = Theme.Font(10f);
            ShowInTaskbar = false; MinimizeBox = false;
            ClientSize = new Size(Math.Min(1060, workArea.Width - 40), Math.Min(690, workArea.Height - 70));
            MinimumSize = new Size(Math.Min(890, Width), Math.Min(530, Height));
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var rail = new Panel { Dock = DockStyle.Left, Width = 184, BackColor = Rail, Padding = new Padding(8, 0, 8, 0) };
            var title = new Label { Text = "설정", Dock = DockStyle.Top, Height = 64, Font = Theme.Bold(16f), Padding = new Padding(8, 16, 0, 0) };
            navigation = new ListBox { Dock = DockStyle.Fill, BackColor = Rail, ForeColor = Light,
                BorderStyle = BorderStyle.None, IntegralHeight = false, ItemHeight = 42, DrawMode = DrawMode.OwnerDrawFixed, AccessibleName = "설정 그룹" };
            navigation.Items.AddRange(Groups);
            navigation.DrawItem += DrawGroup;
            int tipAt = -1;
            navigation.MouseMove += delegate(object o, MouseEventArgs m)
            {
                int i = navigation.IndexFromPoint(m.Location);
                if (i == tipAt) return;
                tipAt = i;
                tips.SetToolTip(navigation, i >= 0 && i < GroupWhen.Length ? GroupWhen[i] : "");
            };
            navigation.SelectedIndexChanged += delegate { if (navigation.SelectedIndex >= 0) ShowPage(null); };
            search = new TextBox { Dock = DockStyle.Top, BackColor = Field, ForeColor = Light, BorderStyle = BorderStyle.FixedSingle,
                Font = Theme.Font(10.5f), AccessibleName = "설정 찾기" };
            var searchLabel = new Label { Text = "설정 찾기", Dock = DockStyle.Top, Height = Math.Max(24, Font.Height + 8), ForeColor = Muted, Padding = new Padding(2, 4, 0, 0) };
            var searchGap = new Panel { Dock = DockStyle.Top, Height = 10 };
            var searchTimer = new System.Windows.Forms.Timer { Interval = 250 };
            search.TextChanged += delegate { searchTimer.Stop(); searchTimer.Start(); };
            searchTimer.Tick += delegate { searchTimer.Stop(); RunSearch(); };
            search.KeyDown += delegate(object o, KeyEventArgs k) { if (k.KeyCode == Keys.Escape && search.Text.Length > 0) { search.Clear(); k.SuppressKeyPress = true; } };
            Disposed += delegate { searchTimer.Dispose(); };
            Ui.SearchCue(search, "예: 소리, 단축키, 캡처");
            tips.SetToolTip(search, "'소리', '단축키', '캡처'처럼 적으면 그 설정이 있는 묶음과 줄을 표시해요");
            rail.Controls.Add(navigation); rail.Controls.Add(searchGap); rail.Controls.Add(search); rail.Controls.Add(searchLabel); rail.Controls.Add(title);

            var page = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 16, 24, 0) };
            heading = new Label { Dock = DockStyle.Top, Height = 40, Font = Theme.Bold(16f), TextAlign = ContentAlignment.MiddleLeft };
            status = new Label { Text = HelpKey.SettingsStatus, ForeColor = Muted, Dock = DockStyle.Top, Height = 27 };
            about = new Label { ForeColor = Muted, Dock = DockStyle.Top, Height = 23, AutoEllipsis = true };
            workspace = new Panel { Dock = DockStyle.Fill };
            var bottom = new Panel { Dock = DockStyle.Bottom, Height = 60 };
            reset = DarkButton("기본값으로 되돌리기", 174); reset.Width = Math.Max(174, PhoneUi.CButton.WantWidth(reset.Text, Font, "undo"));
            reset.Location = new Point(0, 10);
            reset.Click += delegate { ResetGroup(); };
            var cancel = Ui.SubButton("취소", new Rectangle(0, 10, 90, 36));
            var save = Ui.MainButton("저장", new Rectangle(0, 10, 110, 36));
            cancel.Anchor = save.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            bottom.Controls.AddRange(new Control[] { reset, save, cancel });
            bottom.SizeChanged += delegate { cancel.Left = bottom.ClientSize.Width - cancel.Width; save.Left = cancel.Left - save.Width - 8; };
            tips.SetToolTip(save, "바꾼 설정을 남기고 창을 닫아요.");
            tips.SetToolTip(cancel, "바꾼 것을 버리고, 창을 열기 전 설정으로 돌아가요.");
            tips.SetToolTip(reset, "이 묶음을 처음 값으로 바꿔요. [저장]을 눌러야 남아요.");
            cancel.DialogResult = DialogResult.Cancel;
            save.Click += delegate { EndEdits(this); Draft.Keep(); DialogResult = DialogResult.OK; Close(); };
            SaveAsk.Attach(this, cancel, delegate { EndEdits(this); return Draft.Dirty; }, delegate { Draft.Keep(); return true; }, delegate { Draft.Undo(); });
            FormClosed += delegate { Draft.Close(); };
            foreach (HotkeyDef d in Hotkeys.All) Draft.Default("단축키." + d.Id, d.Default);
            foreach (var item in FeatureSwitch.Items) Draft.Default("기능." + item.Id, "1");
            Soft.Apply(bottom, false);
            page.Controls.Add(workspace); page.Controls.Add(bottom); page.Controls.Add(status); page.Controls.Add(about); page.Controls.Add(heading);
            Controls.Add(page); Controls.Add(rail);
            navigation.SelectedIndex = (int)group;
        }

        Label status;
        internal void RefreshHelpStatus() { if (status != null) status.Text = HelpKey.SettingsStatus; }

        void DrawGroup(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (var brush = new SolidBrush(Rail))
                e.Graphics.FillRectangle(brush, e.Bounds);
            if (e.Index == WholeFrom)   // 651: 위는 기능별 묶음, 아래(일반·화면 꾸미기)는 척척 전체 — 가는 선으로 나눠요
                using (var pen = new Pen(Theme.Line))
                    e.Graphics.DrawLine(pen, e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Right - 6, e.Bounds.Y);
            if (selected) PhoneUi.Look.FillRound(e.Graphics, Theme.AccentSoft, new RectangleF(e.Bounds.X, e.Bounds.Y + 2, e.Bounds.Width, e.Bounds.Height - 4), 8f);
            var label = new Rectangle(e.Bounds.X + 34, e.Bounds.Y, e.Bounds.Width - 34, e.Bounds.Height);
            bool hit = query.Length > 0 && Matches(e.Index);
            Color ink = selected ? Theme.Ink : query.Length > 0 && !hit ? Muted : Light;
            e.Graphics.DrawImageUnscaled(IconTile.Get(GroupIcons[e.Index], GroupColors[e.Index], 22), e.Bounds.X + 6, e.Bounds.Y + (e.Bounds.Height - 22) / 2);
            TextRenderer.DrawText(e.Graphics, Groups[e.Index], Font, label, ink,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (hit)
            {
                // 찾은 곳 수를 오른쪽에 알약으로(12/17): 어느 묶음에 몇 줄 있는지 한눈에
                string n = HitCount(e.Index).ToString();
                Size ns = TextRenderer.MeasureText(n, Font);
                var pill = new RectangleF(e.Bounds.Right - ns.Width - 18, e.Bounds.Y + (e.Bounds.Height - ns.Height - 2) / 2f, ns.Width + 10, ns.Height + 2);
                PhoneUi.Look.FillRound(e.Graphics, Theme.Accent, pill, pill.Height / 2f);
                TextRenderer.DrawText(e.Graphics, n, Font, Rectangle.Round(pill), Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
            e.DrawFocusRectangle();
        }

        static Button DarkButton(string text, int width)
        {
            var b = new Button { Text = text, Width = width, Height = 36, FlatStyle = FlatStyle.Flat,
                BackColor = Theme.Panel, ForeColor = Light, Cursor = Cursors.Hand };   // 바탕색 = 판 색 → Soft 가 홈·목록과 같은 알약 단추로
            b.FlatAppearance.BorderColor = Theme.Line;
            Theme.FlatStates(b);
            return b;
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F1 && HelpKey.F1Opens()) { HelpForm.Open(this); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void ShowPage(TabPage requestedEditor)
        {
            DetachEditor();
            foreach (Control c in workspace.Controls.Cast<Control>().ToArray()) c.Dispose();
            defaults.Clear();
            previews.Clear();
            editorHost = null;
            resetDetail = null;
            heading.Text = Groups[navigation.SelectedIndex];
            about.Text = GroupAbout[navigation.SelectedIndex];
            board = null; card = null; details = null;
            flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
            workspace.Controls.Add(flow);
            SmoothScroll.Attach(flow);   // 휠: 마우스가 올라 있는 설정 판을 부드럽게(SmoothScroll.cs)
            Soft.DarkBar(flow);
            preferredEditor = requestedEditor;
            build(this, (SettingsGroup)navigation.SelectedIndex);
            preferredEditor = null;
            reset.Enabled = defaults.Count > 0;
            Soft.Apply(flow, false);   // 단추·입력칸을 홈·목록 화면과 같은 모양으로
            if (board != null)
            {
                var page = flow; var cards = board;
                Action arrange = delegate { cards.Arrange(page.Width - SystemInformation.VerticalScrollBarWidth - 4); };
                page.SizeChanged += delegate
                {
                    arrange();
                    // 좁힐 때 옛 폭으로 계산한 가로 스크롤이 남지 않게 한 번 더 맞춰요
                    if (page.IsHandleCreated) page.BeginInvoke((Action)delegate { if (!page.IsDisposed) page.PerformLayout(); });
                };
                arrange();
            }
            groupText[navigation.SelectedIndex] = Harvest(flow);
            HighlightMatches();
        }

        static string Harvest(Control root)
        {
            var sb = new StringBuilder();
            foreach (Control c in root.Controls)
            {
                if (c is TextBoxBase || c is DataGridView || c is ListBox) continue;   // 적어 둔 내용(문장 등)은 찾지 않아요
                if (!string.IsNullOrEmpty(c.Text)) sb.Append(c.Text).Append('\n');
                if (c.HasChildren) sb.Append(Harvest(c));
            }
            return sb.ToString();
        }

        bool Matches(int group)
        {
            string text;
            if (SettingHit(Groups[group])) return true;
            return groupText.TryGetValue(group, out text) && text.Split('\n').Any(SettingHit);
        }

        // 묶음 안에서 찾는 말에 맞는 짧은 줄(제목·항목 이름) 수. 긴 설명 줄은 세지 않아요.
        int HitCount(int group)
        {
            string text;
            if (!groupText.TryGetValue(group, out text)) return SettingHit(Groups[group]) ? 1 : 0;
            int n = text.Split('\n').Where(l => l.Length > 0 && l.Length <= 40).Count(SettingHit);
            return n > 0 ? n : 1;
        }

        // 12/3 검색: 설정 찾기도 붙여 쓴 말·초성·같은 뜻 말로. 긴 설명 글은 초성으로는 안 맞춰요(너무 많이 칠해져서)
        bool SettingHit(string line)
        {
            return FindWords.Matches(line, line.Length <= 30 ? new string[] { line } : new string[0], query);
        }

        void RunSearch()
        {
            string before = query;
            query = search.Text.Trim();
            if (query.Length > 0 && groupText.Count < Groups.Length)
            {
                // 처음 찾을 때 한 번만 모든 묶음의 글을 모아 둬요
                int keep = navigation.SelectedIndex;
                workspace.Visible = false;
                string q = query; query = "";
                try { for (int i = 0; i < Groups.Length; i++) if (!groupText.ContainsKey(i)) navigation.SelectedIndex = i; }
                finally { query = q; if (navigation.SelectedIndex != keep) navigation.SelectedIndex = keep; workspace.Visible = true; }
            }
            navigation.Invalidate();
            if (query.Length > 0 && !Matches(navigation.SelectedIndex))
            {
                for (int i = 0; i < Groups.Length; i++) if (Matches(i)) { navigation.SelectedIndex = i; return; }
                heading.Text = Groups[navigation.SelectedIndex] + "  ·  '" + query + "' 없음";
                about.Text = "어느 묶음에도 맞는 설정이 없어요. 다른 말로 찾아 보세요 (예: 소리, 단축키, 캡처). 칸을 지우면 전부 돌아와요.";
                return;
            }
            if (before.Length > 0 || query.Length > 0) ShowPage(editorPage);
        }

        void HighlightMatches()
        {
            if (query.Length == 0 || flow == null) return;
            Control first = null;
            Mark(flow, ref first);
            if (first != null && board != null) ArrangeCards();
            heading.Text = Groups[navigation.SelectedIndex] + (first != null ? "  ·  '" + query + "' 찾음" : "");
            // 다른 묶음에서도 찾은 곳을 그룹 제목으로 알려 줘요(왼쪽 목록의 숫자와 같은 내용)
            var others = new List<string>();
            for (int i = 0; i < Groups.Length; i++) if (i != navigation.SelectedIndex && Matches(i)) others.Add(Groups[i]);
            if (others.Count > 0) about.Text = "다른 묶음에도 있어요: " + string.Join(" · ", others.ToArray());
            if (first != null) flow.ScrollControlIntoView(first);
        }

        void Mark(Control root, ref Control first)
        {
            foreach (Control c in root.Controls)
            {
                if (c is TextBoxBase || c is DataGridView || c is ListBox) continue;
                if ((c is Label || c is CheckBox || c is ButtonBase) && c.Text.Length > 0 && SettingHit(c.Text))
                {
                    c.BackColor = Theme.Accent; c.ForeColor = Color.White;
                    var folded = c.Parent;
                    while (folded != null && !(folded is SettingsDetails)) folded = folded.Parent;
                    if (folded != null && c != ((SettingsDetails)folded).Toggle) ((SettingsDetails)folded).Open = true;
                    if (first == null) first = c;
                }
                if (c.HasChildren) Mark(c, ref first);
            }
        }

        // 가져오기·되돌리기·다시 켜기 같은 일 전에: 안 저장한 게 있으면 먼저 정해요. false = 그만두기
        internal bool Settle()
        {
            EndEdits(this);
            if (!Draft.Dirty) return true;
            DialogResult answer = SaveAsk.Answer(this);
            if (answer == DialogResult.Yes) { Draft.Keep(); return true; }
            if (answer != DialogResult.No) return false;
            Draft.Undo();
            ShowPage(editorPage);
            return true;
        }

        void ResetGroup()
        {
            if (SkinBox.Show(this, heading.Text + " 설정을 기본값으로 되돌릴까요?" +
                (resetDetail == null ? "" : "\n\n" + resetDetail) + "\n\n[저장]을 눌러야 남아요.", Text,
                MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            resetting = true;
            try { Draft.Edit(delegate { foreach (Action restore in defaults) restore(); }); }
            finally { resetting = false; }
            ShowPage(editorPage);
        }

        internal void AddReset(Action restore, string detail = null)
        {
            if (restore != null) defaults.Add(restore);
            if (detail != null) resetDetail = detail;
        }

        static void Pick(Button b, bool on) { Soft.Set(b, on ? PhoneUi.Kind.On : PhoneUi.Kind.Quiet, ""); }

        internal void AddEditors(TabPage first, TabPage second = null, bool selectSecond = false)
        {
            int height = flow.Controls.Cast<Control>().Sum(c => c.Height + c.Margin.Vertical);
            flow.Dock = DockStyle.Top;
            flow.Height = height == 0 ? 0 : height + 6;
            editorHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back,
                ForeColor = Theme.Ink, Padding = new Padding(12, 10, 12, 8) };
            workspace.Controls.Add(editorHost);
            editorHost.BringToFront();
            if (second != null)
            {
                var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 46, WrapContents = false };
                var firstButton = DarkButton(first.Text, 148);
                var secondButton = DarkButton(second.Text, 148);
                Action<TabPage> select = delegate(TabPage page)
                {
                    ShowEditor(page);
                    Pick(firstButton, page == first);
                    Pick(secondButton, page == second);
                };
                firstButton.Click += delegate { select(first); };
                secondButton.Click += delegate { select(second); };
                bar.Controls.AddRange(new Control[] { firstButton, secondButton });
                Soft.Apply(bar, false);
                workspace.Controls.Add(bar);
                workspace.Controls.SetChildIndex(bar, 1);
                select(preferredEditor == second || selectSecond ? second : first);
            }
            else ShowEditor(first);
        }

        internal void AddEditorView(Func<TabPage> getPage, string editorLabel = "매크로 자리 편집", bool openEditor = false,
            Func<TabPage> getOtherPage = null, string otherEditorLabel = null)
        {
            editorHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Back, ForeColor = Theme.Ink,
                Padding = new Padding(12, 10, 12, 8), Visible = false };
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 47, WrapContents = false };
            var options = DarkButton(editorLabel == "매크로 자리 편집" ? "실행 옵션" : "설정 옵션", 132);
            var editor = DarkButton(editorLabel, 152);
            Button other = getOtherPage == null ? null : DarkButton(otherEditorLabel, 152);
            Action<Button, Func<TabPage>> select = delegate(Button button, Func<TabPage> page)
            {
                if (page != null) ShowEditor(page());
                flow.Visible = page == null;
                editorHost.Visible = page != null;
                foreach (Button item in bar.Controls) Pick(item, item == button);
            };
            options.Click += delegate { select(options, null); };
            editor.Click += delegate { select(editor, getPage); };
            bar.Controls.AddRange(new Control[] { options, editor });
            if (other != null)
            {
                other.Click += delegate { select(other, getOtherPage); };
                bar.Controls.Add(other);
            }
            workspace.Controls.Add(editorHost);
            workspace.Controls.Add(bar);
            workspace.Controls.SetChildIndex(bar, workspace.Controls.Count - 1);
            Soft.Apply(bar, false);
            if (openEditor) select(editor, getPage); else select(options, null);
        }

        void ShowEditor(TabPage page)
        {
            if (editorPage == page) return;
            DetachEditor();
            editorPage = page;
            editorControls = page.Controls.Cast<Control>().ToArray();
            editorHost.SuspendLayout();
            try
            {
                foreach (Control c in editorControls)
                {
                    editorHost.Controls.Add(c);
                    PauseMainScreenActions(c);
                }
            }
            finally { editorHost.ResumeLayout(true); }
            Soft.Apply(editorHost, false);   // 표·단추도 같은 꾸밈(어두운 모드에서 단축키 표가 흰 바탕에 흰 글자였던 것)
        }

        void PauseMainScreenActions(Control control)
        {
            if (control.Enabled && Object.Equals(control.Tag, MainScreenAction))
            {
                control.Enabled = false;
                pausedEditorActions.Add(control);
            }
            foreach (Control child in control.Controls) PauseMainScreenActions(child);
        }

        static void EndEdits(Control control)
        {
            var grid = control as DataGridView;
            if (grid != null && grid.IsCurrentCellInEditMode) grid.EndEdit();
            foreach (Control child in control.Controls) EndEdits(child);
        }

        void DetachEditor()
        {
            if (editorPage == null) return;
            EndEdits(editorHost);
            editorPage.SuspendLayout();
            try
            {
                foreach (Control c in editorControls) editorPage.Controls.Add(c);
                foreach (Control c in pausedEditorActions) c.Enabled = true;
            }
            finally
            {
                editorPage.ResumeLayout(true);
                pausedEditorActions.Clear();
                editorPage = null;
                editorControls = null;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { DetachEditor(); if (!Draft.Closed) { Draft.Undo(); Draft.Close(); } HelpTable.Forget(tips); tips.Dispose(); }
            base.Dispose(disposing);
        }

        void Grow(Control c)
        {
            if (details != null) details.Add(c);
            else if (card != null) card.Add(c);
            else flow.Controls.Add(c);
            HelpTable.Attach(c, tips);
        }

        void ArrangeCards()
        {
            board.Arrange(flow.Width - SystemInformation.VerticalScrollBarWidth - 4);
            flow.PerformLayout();
        }

        internal void BeginDetails(string name, string caption = null)
        {
            details = new SettingsDetails(name, ArrangeCards, caption);
            card.Add(details);
            tips.SetToolTip(details.Toggle, "가끔 바꾸는 설정을 열거나 접어요.");
        }
        internal void EndDetails() { details = null; }
        internal void AddControl(Control c) { Grow(c); }
        internal void AddPreview(Action refresh) { if (refresh != null) previews.Add(refresh); }
        internal ToolTip Tips { get { return tips; } }

        Panel Row(string label, int height)
        {
            Panel p = new Panel { Width = 565, Height = height, Margin = new Padding(0, 0, 0, 6) };
            if (label != null)
            {
                Label name = new Label { Text = label, Font = Theme.Bold(10f), Bounds = new Rectangle(0, 6, 170, 24) };
                // 긴 항목 이름은 두 줄로(잘리지 않게)
                if (TextRenderer.MeasureText(label, name.Font).Width > 168) { name.Bounds = new Rectangle(0, 0, 170, 44); p.Height = Math.Max(height, 46); }
                p.Controls.Add(name);
            }
            p.Tag = RowFit(p);
            return p;
        }

        // 카드 폭에 맞추기: 넓으면 예전 자리(이름 | 칸), 좁으면 이름 한 줄 아래에 칸·설명
        static Action<int> RowFit(Panel p)
        {
            var home = new Dictionary<Control, Rectangle>();
            return delegate(int w)
            {
                foreach (Control c in p.Controls) if (!home.ContainsKey(c)) home[c] = c.Bounds;
                bool narrow = w < 520;
                int lift = 0, bottom = 0;
                Control name = p.Controls.Cast<Control>().FirstOrDefault(c => home[c].X == 0);
                if (narrow && name != null)
                    lift = Math.Max(22, TextRenderer.MeasureText(name.Text, name.Font, new Size(w, 0), TextFormatFlags.WordBreak).Height + 3) + 2;
                p.AutoSize = false;
                foreach (Control c in p.Controls)
                {
                    Rectangle r = home[c];
                    if (narrow && c == name) r = new Rectangle(0, 0, w, lift - 2);
                    else if (narrow) { r.X = Math.Max(0, r.X - 175); r.Y += lift; }
                    var text = c as Label;
                    if (text != null && text.AutoSize) { text.MaximumSize = new Size(Math.Max(60, w - r.X), 0); text.Location = r.Location; text.Size = text.PreferredSize; }
                    else c.SetBounds(r.X, r.Y, Math.Min(r.Width, w - r.X), r.Height);
                    bottom = Math.Max(bottom, c.Bottom);
                }
                // 큰 배율: 둥근 칸이 설명 자리까지 내려오면 설명을 칸 아래로
                int field = p.Controls.Cast<Control>().Where(c => !(c is Label)).Select(c => Math.Max(c.Bottom, c.Top + c.Font.Height + 8)).DefaultIfEmpty(0).Max();   // 칸 높이는 화면에 붙은 뒤 글꼴만큼 커져요
                foreach (Label t in p.Controls.OfType<Label>())
                    if (t != name && t.AutoSize && t.Top < field + 2) { t.Top = field + 2; bottom = Math.Max(bottom, t.Bottom); }
                p.Size = new Size(w, bottom + 2);
            };
        }

        internal static void Fit(Control c, int w)
        {
            var own = c.Tag as Action<int>;
            if (own != null) { own(w); return; }
            var toggle = c as PhoneUi.ToggleBox;
            if (toggle != null) { int width = Math.Min(w, 640); toggle.Size = new Size(width, toggle.HeightFor(width)); return; }
            var check = c as CheckBox;
            if (check != null)
            {
                int h = TextRenderer.MeasureText(check.Text, check.Font, new Size(w - 24, 0), TextFormatFlags.WordBreak).Height;
                check.AutoSize = false; check.CheckAlign = check.TextAlign = ContentAlignment.TopLeft;
                check.Size = new Size(w, Math.Max(22, h + 5));
                return;
            }
            var label = c as Label;
            if (label != null) { label.MaximumSize = new Size(w, 0); label.Size = label.PreferredSize; return; }
            var line = c as FlowLayoutPanel;
            if (line != null) { line.MaximumSize = new Size(w, 0); line.Size = line.GetPreferredSize(new Size(w, 0)); return; }
            if (c.Width > w) c.Width = w;
        }

        public void AddCheck(string text, string key, bool def, string tip)
        {
            Draft.Default(key, def ? "1" : "0");
            AddToggle(text, Store.GetBool(key, def), delegate(bool value) { Store.SetBool(key, value); }, tip);
            AddReset(delegate { Store.SetBool(key, def); }, null);
        }

        internal void AddToggle(string text, bool current, Action<bool> save, string tip = null)
        {
            CheckBox c = new PhoneUi.ToggleBox { Text = text, Checked = current, AutoSize = false, Size = new Size(620, 28), Margin = new Padding(0, 4, 0, 8), ForeColor = Theme.Ink };
            c.CheckedChanged += delegate
            {
                if (resetting) return;
                Draft.Edit(delegate { save(c.Checked); });
                foreach (Action refresh in previews) refresh();
            };
            if (tip != null) tips.SetToolTip(c, tip);
            Grow(c);
        }

        public void AddText(string label, string key, string def, Func<string, string> preview)
        {
            Panel p = Row(label, 58);
            TextBox t = new TextBox { Text = Store.Get(key, def), BackColor = Field, ForeColor = Light, BorderStyle = BorderStyle.FixedSingle, Bounds = new Rectangle(175, 3, 330, 26) };
            Label ex = new Label { ForeColor = Muted, Bounds = new Rectangle(175, 32, 335, 22) };
            Action show = delegate { try { ex.Text = preview != null ? preview(t.Text) : ""; } catch { ex.Text = "모양을 다시 확인해 주세요"; } };
            Draft.Default(key, def);
            t.TextChanged += delegate { if (!resetting) Draft.Edit(delegate { Store.Set(key, t.Text); }); show(); };
            AddReset(delegate { Store.Set(key, def); }, null);
            previews.Add(show);
            show();
            p.Controls.Add(t); p.Controls.Add(ex);
            Grow(p);
        }

        public void AddChoice(string label, string key, string def, string[] values, string tip) { AddChoice(label, key, def, values, tip, null); }
        public void AddChoice(string label, string key, string def, string[] values, string tip, string[] names)
        {
            Panel p = Row(label, tip != null ? 56 : 36);
            ComboBox cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = Light, Bounds = new Rectangle(175, 3, 180, 26) };
            cb.Items.AddRange(names ?? values);
            int idx = Array.IndexOf(values, Store.Get(key, def));
            cb.SelectedIndex = idx >= 0 ? idx : 0;
            Draft.Default(key, def);
            cb.SelectedIndexChanged += delegate { if (!resetting && cb.SelectedIndex >= 0) { Draft.Edit(delegate { Store.Set(key, values[cb.SelectedIndex]); }); foreach (Action refresh in previews) refresh(); } };
            AddReset(delegate { Store.Set(key, def); }, null);
            p.Controls.Add(cb);
            if (tip != null) AddRowTip(p, tip);
            Grow(p);
        }

        // Win+N 동작 셋 중 하나: 항목마다 옆에(좁으면 아래에) 설명 한 줄. [저장]·[취소]·기본값으로는 다른 설정과 같아요
        internal void AddNotifyKeyChoice()
        {
            const string key = NotifyKeyOverride.Key;
            string[] values = { NotifyKeyOverride.Mine, NotifyKeyOverride.AsWindows, NotifyKeyOverride.Ignore };
            string[] names = { "척척이 받기", "윈도우 알림 창 그대로 열기", "아무것도 안 하기 (무시)" };
            string[] notes = {
                FeatureSwitch.On("alarms") ? "Windows 알림 창 대신 척척 '알리미' 칸이 열려요." : "'알리미' 기능이 꺼져 있어 지금은 Windows 알림 창이 열려요.",
                "원래대로 Windows 알림 센터와 달력이 열려요.",
                "눌러도 아무 창도 안 떠요. 자꾸 잘못 눌릴 때 써요."
            };
            var row = new Panel();
            var title = new Label { Text = NotifyKeyOverride.Title, Font = Theme.Bold(10f), AutoSize = true, ForeColor = Theme.Ink };
            var foot = new Label { Text = "척척이 켜져 있을 때만 바뀌고, [저장] 뒤 설정 창을 닫으면 적용돼요.", Font = Theme.Font(9f), ForeColor = Muted, AutoSize = true };
            var picks = new RadioButton[values.Length];
            var captions = new Label[values.Length];
            string now = NotifyKeyOverride.Mode;
            Draft.Default(key, values[0]);
            for (int i = 0; i < values.Length; i++)
            {
                int index = i;
                picks[i] = new RadioButton { Text = names[i], Font = Theme.Font(10f), Checked = values[i] == now, AutoSize = true, ForeColor = Theme.Ink, Cursor = Cursors.Hand };
                captions[i] = new Label { Text = notes[i], Font = Theme.Font(9f), ForeColor = Muted, AutoSize = true };
                picks[i].CheckedChanged += delegate { if (!resetting && picks[index].Checked) Draft.Edit(delegate { Store.Set(key, values[index]); }); };
                row.Controls.AddRange(new Control[] { picks[i], captions[i] });
            }
            row.Controls.Add(title); row.Controls.Add(foot);
            row.Tag = (Action<int>)delegate(int w)
            {
                int column = picks.Max(p => p.PreferredSize.Width) + 12;
                bool beside = w >= column + captions.Max(c => c.PreferredWidth);
                int y = title.PreferredHeight + 4;
                for (int i = 0; i < picks.Length; i++)
                {
                    int high = picks[i].PreferredSize.Height;
                    picks[i].Location = new Point(0, y);
                    captions[i].MaximumSize = new Size(beside ? w - column : w - 20, 0);
                    captions[i].Location = beside ? new Point(column, y + Math.Max(0, (high - captions[i].PreferredHeight) / 2)) : new Point(20, y + high);
                    y += (beside ? Math.Max(high, captions[i].PreferredHeight) : high + captions[i].PreferredHeight) + 6;
                }
                foot.MaximumSize = new Size(w, 0);
                foot.Location = new Point(0, y + 2);
                row.Size = new Size(w, y + 2 + foot.PreferredHeight + 4);
            };
            AddReset(delegate { Store.Set(key, values[0]); });
            Grow(row);
            ((Action<int>)row.Tag)(620);   // 카드 없는 화면(알리미)은 폭 맞추기가 안 불려서 여기서 한 번 배치해요
        }

        internal void AddFormatButtons(string label, string key, string[] values, string[] reasons)
        {
            var row = new Panel();
            var title = new Label { Text = label, Font = Theme.Bold(10f), AutoSize = true };
            row.Controls.Add(title);
            var buttons = new Button[values.Length];
            var captions = new Label[values.Length];
            int selected = Math.Max(0, Array.IndexOf(values, Store.Get(key, values[0])));
            Action repaint = delegate
            {
                for (int i = 0; i < buttons.Length; i++)
                {
                    Pick(buttons[i], i == selected);
                    buttons[i].AccessibleDescription = reasons[i] + (i == selected ? " · 선택됨" : "");
                }
            };
            for (int i = 0; i < values.Length; i++)
            {
                int index = i;
                buttons[i] = DarkButton(values[i], 110);
                captions[i] = new Label { Text = reasons[i], Font = Theme.Font(9f), ForeColor = Muted,
                    AutoEllipsis = true, TextAlign = ContentAlignment.MiddleCenter };
                tips.SetToolTip(buttons[i], reasons[i]);
                buttons[i].Click += delegate { Draft.Edit(delegate { Store.Set(key, values[index]); }); selected = index; repaint(); };
                row.Controls.AddRange(new Control[] { buttons[i], captions[i] });
            }
            row.Tag = (Action<int>)delegate(int w)
            {
                const int gap = 4;
                bool inline = values.Length == 2 && w >= 520;
                int left = inline ? 175 : 0;
                int cell = Math.Min(126, (w - left - gap * (buttons.Length - 1)) / buttons.Length);
                title.Top = inline ? 4 : 0;
                int y = inline ? 0 : title.Bottom + 3;
                for (int i = 0; i < buttons.Length; i++)
                {
                    int x = left + i * (cell + gap);
                    buttons[i].SetBounds(x, y, cell, 26);
                    captions[i].SetBounds(x, y + 27, cell, 20);
                }
                row.Size = new Size(w, y + 47);
            };
            repaint();
            Draft.Default(key, values[0]);
            AddReset(delegate { Store.Set(key, values[0]); });
            Grow(row);
        }

        // 캡처 보관 기간: 계속(기본·아무것도 안 지움) / 30일 / 90일 + 지금 캡처 용량·장수 · 고를 때 '몇 장·몇 MB가 휴지통으로' 미리 알림
        internal void AddKeepChoice()
        {
            const string key = "캡처보관";
            Panel p = Row("캡처 보관", 92);
            ComboBox cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Field, ForeColor = Light, Bounds = new Rectangle(175, 3, 180, 26) };
            cb.Items.AddRange(CaptureKeep.Names);
            int idx = Array.IndexOf(CaptureKeep.Names, Store.Get(key, "계속"));
            cb.SelectedIndex = idx >= 0 ? idx : 0;
            p.AutoSize = true;
            Label info = new Label { ForeColor = Muted, Font = Theme.Font(9f), AutoSize = true, MaximumSize = new Size(380, 0), Location = new Point(175, 32) };
            string lastDir = null;
            Action refresh = delegate
            {
                string dir = CaptureForm.CaptureDir();
                info.Text = "지금 " + CaptureKeep.SizeText(CaptureKeep.All(dir));
                tips.SetToolTip(info, dir);
                lastDir = dir;
            };
            refresh();
            previews.Add(delegate { if (CaptureForm.CaptureDir() != lastDir) refresh(); });
            tips.SetToolTip(cb, "'계속'은 그대로 두고, 30일·90일은 그보다 오래된 척척 캡처를 휴지통으로 보내요.");
            int prev = cb.SelectedIndex;
            bool reverting = false;
            cb.SelectedIndexChanged += delegate
            {
                if (resetting || reverting || cb.SelectedIndex < 0) return;
                string v = CaptureKeep.Names[cb.SelectedIndex];
                int days = CaptureKeep.DaysOf(v);
                if (days > 0)
                {
                    string dir = CaptureForm.CaptureDir();
                    var old = CaptureKeep.Old(dir, days, DateTime.Now);
                    if (old.Count > 0 && SkinBox.Show(this, old.Count + "장 · " + CaptureKeep.SizeText(old).Split('·')[1].Trim() + "가 휴지통으로 갑니다.\n(" + days + "일보다 오래된 척척 캡처만 · 완전 삭제가 아니라 휴지통이라 되돌릴 수 있어요)\n[저장]을 누를 때 보내요.\n\n이렇게 할까요?",
                        "캡처 보관 " + v, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    { reverting = true; cb.SelectedIndex = prev; reverting = false; return; }
                    Draft.Edit(delegate { Store.Set(key, v); });
                    Draft.Later("sweep", old.Count > 0 ? (Action)delegate { CaptureKeep.Sweep(dir, days, DateTime.Now); } : null);
                }
                else { Draft.Edit(delegate { Store.Set(key, v); }); Draft.Later("sweep", null); }
                prev = cb.SelectedIndex;
                refresh();
            };
            Draft.Default(key, "계속");
            AddReset(delegate { Store.Set(key, "계속"); Draft.Later("sweep", null); }, null);
            p.Controls.Add(cb);
            p.Controls.Add(info);
            Grow(p);
        }

        // 12/3: 줄 아래 설명은 길이만큼 여러 줄(예전엔 한 줄 칸이라 뒤가 잘렸음)
        static void AddRowTip(Panel row, string tip)
        {
            row.AutoSize = true;
            row.Controls.Add(new Label { Text = tip, UseMnemonic = false, ForeColor = Muted, Font = Theme.Font(9f), AutoSize = true, MaximumSize = new Size(380, 0), Location = new Point(175, 32) });
        }

        public void AddNumber(string label, string key, int def, int min, int max, string tip)
        {
            Panel p = Row(label, tip != null ? 56 : 36);
            int v;
            if (!int.TryParse(Store.Get(key, def.ToString()), out v)) v = def;
            NumericUpDown n = new NumericUpDown { Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, v)), BackColor = Field, ForeColor = Light, Bounds = new Rectangle(175, 3, 90, 26) };
            n.ValueChanged += delegate
            {
                if (resetting) return;
                Draft.Edit(delegate { Store.Set(key, ((int)n.Value).ToString()); });
                foreach (Action refresh in previews) refresh();
            };
            Draft.Default(key, def.ToString());
            AddReset(delegate { Store.Set(key, def.ToString()); }, null);
            p.Controls.Add(n);
            if (tip != null) AddRowTip(p, tip);
            Grow(p);
        }

        public void AddFolder(string label, string key, Func<string> current, string defaultLabel, string pickTip = "캡처를 저장할 폴더를 골라요.", string openTip = "캡처가 저장된 폴더를 열어요.")
        {
            Panel p = Row(label, 36);
            Label t = new Label { Text = Store.Get(key, "").Trim().Length == 0 ? defaultLabel : "고른 폴더",
                ForeColor = Muted, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, Bounds = new Rectangle(175, 3, 127, 26) };
            Button pick = DarkButton("바꾸기", 60);
            Button open = DarkButton("열기", 56);
            pick.SetBounds(306, 1, 60, 30);
            open.SetBounds(370, 1, 56, 30);
            tips.SetToolTip(t, current());
            tips.SetToolTip(pick, pickTip);
            tips.SetToolTip(open, openTip);
            pick.Click += delegate
            {
                using (FolderBrowserDialog d = new FolderBrowserDialog { Description = label, SelectedPath = current() })
                    if (d.ShowDialog(this) == DialogResult.OK)
                    {
                        Draft.Edit(delegate { Store.Set(key, d.SelectedPath); });
                        t.Text = "고른 폴더";
                        tips.SetToolTip(t, d.SelectedPath);
                        foreach (Action refresh in previews) refresh();
                    }
            };
            open.Click += delegate { try { string folder = current(); Directory.CreateDirectory(folder); Process.Start("explorer.exe", "\"" + folder + "\""); } catch { } };
            Draft.Default(key, "");
            AddReset(delegate { Store.Set(key, ""); }, null);
            p.Controls.AddRange(new Control[] { t, pick, open });
            Grow(p);
        }

        // 제목 하나 = 묶음 하나(제목 · 한 줄 설명 · 언제는 말풍선). glyph·wide 는 옛 카드 모양 때 값
        internal void AddHeading(string text, string glyph, string what, string when, bool wide = false, bool compact = false)
        {
            if (board == null) { board = new CardBoard { Margin = new Padding(0, 2, 0, 6) }; flow.Controls.Add(board); }
            card = new SettingsCard(text, what, when, tips) { Wide = wide, Compact = compact };
            board.Add(card);
            HelpTable.Attach(card, tips);
        }

        public void AddNote(string text)
        {
            Label l = new Label { Text = text, ForeColor = Muted, Font = Theme.Font(9f), MaximumSize = new Size(650, 0), AutoSize = true, Margin = new Padding(0, 4, 0, 8) };
            Grow(l);
        }

        internal void AddToolShortcut(HotkeyDef key, Action change, string label = "단축키")
        {
            var row = Row(label, 36);
            var button = DarkButton("", 210);
            button.SetBounds(175, 0, 210, 32);
            Action refresh = delegate
            {
                button.Text = Hotkeys.Show(key) + "   ·   바꾸기";
                button.AccessibleName = key.Label + " 단축키 바꾸기";
            };
            button.Click += delegate { change(); refresh(); };
            refresh();
            row.Controls.Add(button);
            Grow(row);
        }

        internal void AddChipShortcut(HotkeyDef key, Action change, string label, bool escape = false, bool changeButton = false)
        {
            int height = Math.Max(card.Compact ? 21 : 24, Font.Height + 4);   // 배율이 커도 이름 글이 통째로 사라지지 않게
            var line = new Panel();
            var name = new Label { Text = label, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
            var chip = new ShortcutChip { Name = key.Id };
            var edit = changeButton ? DarkButton("바꾸기", 62) : null;
            if (edit != null) edit.AccessibleName = label + " 단축키 바꾸기";
            Action refresh = delegate
            {
                string current = key.Current.Trim();
                chip.SetKeys(current, escape);
                chip.AccessibleName = key.Label + " 단축키 · " + chip.Text;
                tips.SetToolTip(chip, chip.Text + " · 누르면 단축키를 바꿔요.");
            };
            Action<int> fit = delegate(int w)
            {
                int labelWidth = TextRenderer.MeasureText(label, name.Font).Width;
                int editSpace = edit == null ? 0 : edit.Width + 6;
                bool stacked = edit != null && labelWidth + chip.NeededWidth + editSpace + 8 > w;
                int nameWidth = Math.Min(labelWidth, edit == null ? w / 2 : w);
                int chipWidth = Math.Min(chip.NeededWidth, w - editSpace - (stacked ? 0 : nameWidth + 8));
                int y = stacked ? height + 3 : 0;
                chip.SetBounds(w - editSpace - chipWidth, y, chipWidth, height);
                if (edit != null) edit.SetBounds(w - edit.Width, y, edit.Width, height);
                name.SetBounds(0, 0, nameWidth, height);
                line.Size = new Size(w, y + height);
            };
            line.Controls.AddRange(new Control[] { name, chip });
            if (edit != null) line.Controls.Add(edit);
            line.Tag = fit;
            line.Paint += delegate(object sender, PaintEventArgs e)
            {
                using (var pen = new Pen(Theme.Line) { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot })
                    if (chip.Top == 0) e.Graphics.DrawLine(pen, name.Right + 3, height / 2 + 1, chip.Left - 3, height / 2 + 1);
            };
            EventHandler apply = delegate
            {
                change();
                // 충돌하는 키를 끄는 선택도 이 카드의 모든 칩에 즉시 반영해요.
                foreach (Action update in previews) update();
                ArrangeCards();
            };
            chip.Click += apply;
            if (edit != null) edit.Click += apply;
            refresh();
            previews.Add(refresh);
            Grow(line);
        }

        internal void AddDiagram(SettingsDiagram diagram, string tip, int extraHeight = 0)
        {
            diagram.Height = (card.Compact ? 38 : diagram.Height) + extraHeight;
            tips.SetToolTip(diagram, tip);
            diagram.AccessibleDescription = tip;
            Grow(diagram);
        }

        internal void AddEditorButton(string text, Action edit, int width = 200, bool primary = false)
        {
            var button = primary ? Ui.MainButton(text, new Rectangle(0, 0, width, 36)) : DarkButton(text, width);
            button.Margin = new Padding(0, 2, 0, 10);
            button.Click += delegate { edit(); };
            Grow(button);
        }

        internal void AddGeneralActions(Action welcome, Action openFolder, Action restart, Action quit)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 4, 0, 8) };
            var guide = DarkButton("처음 안내 다시 보기", 160);
            var folder = DarkButton("내 설정 폴더 열기", 153);
            var again = DarkButton("종료 후 재시작", 140);   // 12/3 묶음3: 트레이에서 여기로
            var exit = DarkButton("척척 도우미 끝내기", 164);
            again.Click += delegate { restart(); };
            guide.Click += delegate { welcome(); };
            folder.Click += delegate { openFolder(); };
            exit.Click += delegate { quit(); };
            row.WrapContents = true; row.MaximumSize = new Size(620, 0);
            row.Controls.AddRange(new Control[] { guide, folder, again, exit });
            Grow(row);
        }
    }

    internal sealed class SettingsDetails : Panel
    {
        internal readonly Button Toggle;
        readonly Panel rows = new Panel();

        readonly string caption;

        internal SettingsDetails(string name, Action arrange, string caption)
        {
            this.caption = caption;
            Toggle = new Button { Name = name, FlatStyle = FlatStyle.Flat, BackColor = Theme.Panel,
                ForeColor = Theme.Ink, Font = Theme.Bold(9f), Cursor = Cursors.Hand };
            Toggle.Click += delegate { Open = !Open; arrange(); };
            Controls.AddRange(new Control[] { Toggle, rows });
            Open = false;
            Tag = (Action<int>)FitRows;
        }

        bool open;
        internal bool Open
        {
            get { return open; }
            set
            {
                open = value;
                rows.Visible = open;
                Toggle.Text = (open ? "▾" : "▸") + " " + (caption ?? ("더 자세히 " + rows.Controls.Count + "개"));
                Toggle.AccessibleDescription = open ? "펼쳐짐" : "접힘";
            }
        }

        internal void Add(Control c) { rows.Controls.Add(c); Open = open; }

        void FitRows(int width)
        {
            Toggle.SetBounds(0, 0, Math.Min(width, Math.Max(150, TextRenderer.MeasureText(Toggle.Text, Toggle.Font).Width + 16)), 28);
            int y = 0;
            if (Open)
            {
                foreach (Control row in rows.Controls)
                {
                    SettingsForm.Fit(row, width);
                    row.Location = new Point(0, y);
                    y = row.Bottom + Math.Max(4, row.Margin.Bottom);
                }
            }
            rows.SetBounds(0, Toggle.Bottom + 4, width, y);
            Size = new Size(width, Open ? rows.Bottom : Toggle.Bottom);
        }
    }

    internal sealed class ShortcutChip : Button
    {
        string[] keys = new string[0];
        bool escape, hovering;
        static Font keyFont;
        Font FontFor(string text)
        {
            foreach (char ch in text) if (ch > 126) return Font;
            return keyFont ?? (keyFont = PhoneUi.Look.KeyFont("K", 9f));
        }
        int PlusWidth { get { return TextRenderer.MeasureText("+", Font).Width; } }
        int KeyWidth(string key) { return TextRenderer.MeasureText(key, FontFor(key)).Width + 8; }
        internal int NeededWidth
        {
            get
            {
                if (keys.Length == 0 && !escape) return KeyWidth(Text);
                int width = keys.Sum(key => KeyWidth(key)) + Math.Max(0, keys.Length - 1) * PlusWidth;
                if (escape) width += KeyWidth("Esc") + (keys.Length == 0 ? 0 : TextRenderer.MeasureText(" / ", Font).Width);
                return width;
            }
        }

        internal ShortcutChip()
        {
            Font = Theme.Font(9f);
            FlatStyle = FlatStyle.Flat;
            BackColor = Theme.Panel;
            ForeColor = Theme.Ink;
            Cursor = Cursors.Hand;
            MouseEnter += delegate { hovering = true; Invalidate(); };
            MouseLeave += delegate { hovering = false; Invalidate(); };
        }

        internal void SetKeys(string current, bool escape)
        {
            keys = current.Split(new char[] { '+' }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).ToArray();
            this.escape = escape;
            Text = current.Length == 0 ? (escape ? "Esc" : "단축키 정하기") : current + (escape ? " / Esc" : "");
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            int x = 0;
            if (keys.Length == 0 || NeededWidth > Width)
                DrawKey(g, Text, ref x, keys.Length == 0 && !escape, Width);
            else
            {
                for (int i = 0; i < keys.Length; i++)
                {
                    if (i > 0) DrawJoin(g, "+", ref x, PlusWidth);
                    DrawKey(g, keys[i], ref x, false, KeyWidth(keys[i]));
                }
                if (escape)
                {
                    DrawJoin(g, " / ", ref x, TextRenderer.MeasureText(" / ", Font).Width);
                    DrawKey(g, "Esc", ref x, false, KeyWidth("Esc"));
                }
            }
            if (Focused) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
        }
        void DrawJoin(Graphics g, string text, ref int x, int w)
        {
            TextRenderer.DrawText(g, text, Font, new Rectangle(x, 0, w, Height), ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            x += w;
        }
        void DrawKey(Graphics g, string text, ref int x, bool empty, int w)
        {
            if (w < 4) return;
            var r = new Rectangle(x + 1, 2, w - 3, Height - 5);
            Color fill = hovering ? Theme.AccentSoft : empty ? Theme.Panel : Soft.Field;
            using (var brush = new SolidBrush(fill)) g.FillRectangle(brush, r);
            using (var pen = new Pen(empty ? Theme.Sub : Theme.Line))
            {
                if (empty) pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                g.DrawRectangle(pen, r);
            }
            TextRenderer.DrawText(g, text, FontFor(text), r, Theme.Ink, TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            x += w;
        }
    }

    internal sealed class SettingsDiagram : Panel
    {
        readonly string[] steps, icons;
        readonly int kind;
        internal SettingsDiagram(string[] steps, string[] icons) : this(0)
        {
            this.steps = steps; this.icons = icons;
            AccessibleName = string.Join(" → ", steps);
        }
        internal SettingsDiagram(int kind)
        {
            this.kind = kind;
            DoubleBuffered = true; ResizeRedraw = true;
            BackColor = Theme.Panel;
            Height = kind == 2 ? 40 : 49;
            Font = Theme.Font(9f);
            Tag = (Action<int>)delegate(int w) { Width = w; };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            var frame = new RectangleF(0.5f, 0.5f, Width - 2, Height - 2);
            PhoneUi.Look.FillRound(g, Soft.Field, frame, 6);
            PhoneUi.Look.DrawRound(g, Theme.Line, 1, frame, 6);
            if (kind == 2) DrawHighlight(g);
            else if (kind == 1) DrawDots(g);
            else DrawSteps(g);
        }

        void DrawSteps(Graphics g)
        {
            using (var pen = new Pen(Theme.AccentText, 1.6f))
            {
                for (int i = 0; i < steps.Length; i++)
                {
                    int cell = Width / steps.Length;
                    var state = g.Save();
                    g.TranslateTransform(i * cell + cell / 2 - 9, 4);
                    g.ScaleTransform(0.75f, 0.75f);
                    DrawIcon(g, pen, icons[i]);
                    g.Restore(state);
                    Center(g, steps[i], new Rectangle(i * cell + 3, 20, cell - 6, Height - 22), Theme.Ink);
                    if (i == steps.Length - 1) continue;
                    int x = (i + 1) * cell;
                    g.DrawLine(pen, x - 6, 15, x + 5, 15);
                    g.DrawLines(pen, new Point[] { new Point(x + 1, 11), new Point(x + 5, 15), new Point(x + 1, 19) });
                }
            }
        }
        static void DrawIcon(Graphics g, Pen p, string icon)
        {
            switch (icon)
            {
                case "area":
                    g.DrawRectangle(p, 4, 4, 16, 16); g.DrawLine(p, 8, 12, 16, 12); g.DrawLine(p, 12, 8, 12, 16); break;
                case "camera":
                    g.DrawRectangle(p, 4, 6, 16, 12); g.DrawEllipse(p, 9, 9, 6, 6); g.DrawLine(p, 8, 4, 11, 4); break;
                case "box":
                    g.DrawRectangle(p, 4, 8, 16, 12); g.DrawLines(p, new Point[] { new Point(4, 8), new Point(12, 4), new Point(20, 8) });
                    g.DrawLine(p, 12, 11, 12, 17); break;
                case "record":
                    g.DrawRectangle(p, 3, 6, 13, 12);
                    g.DrawLines(p, new Point[] { new Point(16, 10), new Point(21, 7), new Point(21, 17), new Point(16, 14) }); break;
                case "list":
                    for (int y = 7; y <= 17; y += 5) { g.DrawEllipse(p, 4, y - 1, 2, 2); g.DrawLine(p, 9, y, 20, y); } break;
                case "play":
                    g.DrawPolygon(p, new Point[] { new Point(7, 5), new Point(19, 12), new Point(7, 19) }); break;
                case "mouse":
                    g.DrawEllipse(p, 6, 2, 12, 20); g.DrawLine(p, 12, 5, 12, 10); break;
                case "clock":
                    g.DrawEllipse(p, 4, 4, 16, 16); g.DrawLines(p, new Point[] { new Point(12, 7), new Point(12, 12), new Point(15, 14) }); break;
            }
        }
        void DrawDots(Graphics g)
        {
            string[] names = { "왼쪽", "오른쪽", "두 번 클릭" };
            int cell = (Width - 12) / names.Length;
            for (int i = 0; i < names.Length; i++)
            {
                var dot = new Rectangle(12 + i * cell, (Height - 22) / 2, 22, 22);
                var color = i == 1 ? Color.FromArgb(240, 140, 46) : Color.FromArgb(59, 130, 246);
                using (var brush = new SolidBrush(color))
                {
                    if (i == 1) g.FillRectangle(brush, dot);
                    else g.FillEllipse(brush, dot);
                }
                if (i == 2)
                {
                    var outer = dot; outer.Inflate(4, 4);
                    using (var pen = new Pen(color, 2)) g.DrawEllipse(pen, outer);
                }
                Center(g, (i + 1).ToString(), dot, Theme.Readable(Color.White, 4.6, color));
                TextRenderer.DrawText(g, names[i], Font, new Rectangle(dot.Right + 5, 0, cell - 28, Height), Theme.Ink,
                    TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
        }
        void DrawHighlight(Graphics g)
        {
            const string label = "형광펜 미리보기";
            int labelWidth = TextRenderer.MeasureText(label, Font).Width;
            int lineStart = labelWidth + 30;
            int color, width;
            if (!int.TryParse(Store.Get("형광펜색", "0"), out color) || color < 0 || color >= HighlightForm.Colors.Length) color = 0;
            if (!int.TryParse(Store.Get("형광펜굵기", "18"), out width)) width = 18;
            using (var pen = new Pen(Color.FromArgb(HighlightForm.Alpha(), HighlightForm.Colors[color]), Math.Max(4, Math.Min(60, width)) * 0.5f))
            {
                pen.StartCap = pen.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                g.DrawLine(pen, lineStart, Height / 2, Math.Min(Width - 22, lineStart + 210), Height / 2);
            }
            Center(g, label, new Rectangle(10, 0, labelWidth + 4, Height), Theme.Ink);
        }
        void Center(Graphics g, string text, Rectangle rect, Color ink)
        {
            TextRenderer.DrawText(g, text, Font, rect, ink, TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // 설정 묶음(C안 12/7): 가는 선 → 묶음 제목 → 한 줄 설명 → 설정 줄. 카드 상자·큰 아이콘은 홈에서만 써요.
    // '언제 쓰나'는 제목·설명에 마우스를 올리면 뜨는 말풍선과 F1 설명에 있어요.
    internal sealed class SettingsCard : Panel
    {
        internal bool Wide, Compact;
        readonly Label title, what;
        readonly List<Control> body = new List<Control>();

        internal SettingsCard(string name, string desc, string use, ToolTip tips)
        {
            DoubleBuffered = true; BackColor = Theme.Back; ForeColor = Theme.Ink; Margin = Padding.Empty; ResizeRedraw = true;
            title = new Label { Text = name, AutoSize = true, Font = Theme.Bold(11f), UseMnemonic = false };
            what = new Label { Text = desc, AutoSize = true, Font = Theme.Font(9f), ForeColor = Theme.Sub, UseMnemonic = false };
            string tip = "언제 쓰나요: " + use;
            tips.SetToolTip(title, tip); tips.SetToolTip(what, tip);
            title.AccessibleDescription = tip;
            Controls.AddRange(new Control[] { title, what });
        }

        internal void Add(Control c) { body.Add(c); Controls.Add(c); }

        internal int Arrange(int width)
        {
            int y = Compact ? 8 : 12;
            foreach (Label text in new Label[] { title, what }) { text.MaximumSize = new Size(width, 0); text.Location = new Point(0, y); text.Size = text.PreferredSize; y = text.Bottom + (Compact ? 0 : 4); }
            y += Compact ? 4 : 8;
            foreach (Control c in body)
            {
                SettingsForm.Fit(c, width - 8);
                c.Location = new Point(0, y);
                y = c.Bottom + (Compact ? 4 : 8);
            }
            Size = new Size(width, y);
            return Height;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Back);
            using (var pen = new Pen(Theme.Line)) e.Graphics.DrawLine(pen, 0, 0, Width, 0);
        }
    }

    // 묶음 늘어놓기: 한 줄로 위에서 아래로
    internal sealed class CardBoard : Panel
    {
        readonly List<SettingsCard> cards = new List<SettingsCard>();
        internal void Add(SettingsCard c) { cards.Add(c); Controls.Add(c); }

        internal void Arrange(int width)
        {
            if (width < 200) return;
            int y = 0;
            var scrolled = AutoScrollPosition;
            foreach (SettingsCard c in cards)
            {
                int h = c.Arrange(width);
                c.Location = new Point(0, y);
                y += h + 8;
            }
            Size = new Size(width, y);
        }
    }

    // ───────────────────────── 처음 안내 (4쪽) ─────────────────────────
    public class WelcomeForm : Form
    {
        int page;
        Button prev, next;
        static readonly string[] Titles = {
            "1. 문장 넣기", "2. 빠른 실행", "3. 화면 캡처", "4. 날짜·금액·계산", "5. 알리미", "6. 추천 설정" };
        static readonly string[] Bodies = {
            "'자주 쓰는 문장'에 인사말처럼 자주 입력하는 글을 저장해요.\n\n{phrase_search}로 한두 글자를 검색해 넣거나, {phrase_pick}에서 숫자로 골라요.\n\n창을 닫으면 시계 옆 작은 아이콘에 남아요.",
            "'빠른 실행'에 자주 쓰는 파일, 폴더, 앱을 끌어다 놓아요.\n\n{run_pick}를 누른 뒤 저장한 자리의 숫자를 눌러 열어요.",
            "{capture}를 누르고 찍을 영역을 끌어 고르세요.\n\n찍은 사진은 원하는 문서나 대화에 Ctrl+V로 붙여요.",
            "{date}로 오늘 날짜를 넣고 {money}로 선택한 숫자를 한글 금액으로 바꿔요.\n\n{date_calc}로 날짜 차이와 근무일을 계산해요.",
            "'알리미'에서 시각, 반복 방식, 내용을 적어 두면 화면 가운데 알려 줘요.\n\n이 안내는 설정 > 일반에서 다시 볼 수 있어요.",
            "" };

        // 12/7 ⑩ 추천 설정: 이름 · 저장 키 · 한 줄 까닭 · 처음 체크 여부. 눌러 켜는 것만 바꾸고 끄지는 않아요(설정 창에서 언제든 바꿀 수 있어요).
        static readonly string[][] Recommended = {
            new[] { "매크로사람우선", "내가 쓰는 동안엔 매크로가 기다려요", "내가 마우스·키보드를 쓰는 중에 매크로가 끼어들어 엉뚱한 곳을 누르는 일을 막아 줘요.", "1" },
            new[] { "매크로창없으면멈춤", "앱 창이 없으면 매크로를 멈춰요", "앱 이름을 정한 매크로가 그 창이 없을 때 다른 곳을 누르지 않게 해 줘요.", "1" },
            new[] { "클립보드되돌리기", "문장을 넣은 뒤 복사해 둔 글 되살리기", "문장을 넣으려고 잠깐 바뀐 복사 내용을 원래대로 돌려 놓아서, 복사해 둔 글이 사라지지 않아요.", "1" },
            new[] { "문장입력상태맞춤", "문장 넣을 때 한글·영문 상태 맞추기", "넣는 글에 맞춰 한/영 상태를 바꿔서 글자가 이상하게 들어가는 일을 줄여 줘요.", "1" },
            new[] { "기록자동정리", "오래된 기록 자동 정리", "매크로 실행 기록 같은 오래된 기록을 정리해서 파일이 계속 커지지 않게 해요(다음에 켤 때부터).", "1" },
            new[] { "매크로미리보기", "매크로 실행 전 동작 목록을 3초 보여 주기", "처음 쓰는 매크로가 무엇을 할지 먼저 눈으로 확인할 수 있어요. 대신 시작이 3초 늦어서 처음엔 꺼 두었어요.", "0" } };
        readonly List<CheckBox> recChecks = new List<CheckBox>();
        Panel recPanel;
        Button skipButton;
        const int RecPage = 5;

        public WelcomeForm()
        {
            Text = "척척 도우미 처음 안내"; FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false; MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent; BackColor = Theme.Panel; Font = Theme.Font(11f); KeyPreview = true;
            ClientSize = new Size(620, 470); DoubleBuffered = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            prev = Ui.SubButton("← 이전", new Rectangle(24, 410, 120, 42));
            Soft.Set(prev, null, "back");
            next = Ui.MainButton("다음 →", new Rectangle(476, 410, 120, 42));
            Button skip = new Button { Text = "건너뛰기", Bounds = new Rectangle(160, 416, 90, 30), FlatStyle = FlatStyle.Flat, ForeColor = Theme.Sub, BackColor = Theme.Panel };
            skip.FlatAppearance.BorderSize = 0; Theme.FlatStates(skip);
            skipButton = skip;
            prev.Click += delegate { if (page > 0) { page--; Refresh2(); } };
            next.Click += delegate
            {
                if (page < RecPage) { page++; Refresh2(); }
                else { ApplyRecommended(); Close(); }
            };
            skip.Click += delegate { Close(); };
            // 추천 설정 쪽: 체크 목록(각 줄에 까닭 한 줄)
            recPanel = new Panel { Bounds = new Rectangle(24, 116, ClientSize.Width - 48, 274), BackColor = Theme.Panel, Visible = false, AutoScroll = true };
            var tips = new ToolTip { AutoPopDelay = 20000, InitialDelay = 300 };
            Disposed += delegate { tips.Dispose(); };
            int ry = 0;
            foreach (string[] r in Recommended)
            {
                var cb = new CheckBox { Text = r[1] + (Store.GetBool(r[0], r[3] == "1") && r[3] == "1" ? "  (켜져 있음)" : ""), AutoSize = false, Bounds = new Rectangle(0, ry, recPanel.Width - 24, 22),
                    Checked = r[3] == "1" || Store.GetBool(r[0], false), Font = Theme.Bold(10.5f), ForeColor = Theme.Ink, Tag = r[0] };
                cb.Height = Math.Max(22, cb.Font.Height + 2);
                tips.SetToolTip(cb, r[2]);
                var why = new Label { Text = r[2], Bounds = new Rectangle(22, ry + cb.Height, recPanel.Width - 46, 20), ForeColor = Theme.Sub, Font = Theme.Font(9f), AutoEllipsis = true };
                why.Height = Math.Max(20, why.Font.Height);
                tips.SetToolTip(why, r[2]);
                recPanel.Controls.Add(cb); recPanel.Controls.Add(why); recChecks.Add(cb);
                ry += cb.Height + why.Height;
            }
            Controls.AddRange(new Control[] { prev, next, skip, recPanel });
            Refresh2();
        }

        // 체크한 것만 켜요(끄지는 않아요). 바꾼 설정은 바로 쓰이고 설정 창에서 언제든 다시 바꿀 수 있어요.
        void ApplyRecommended()
        {
            int changed = 0;
            foreach (CheckBox cb in recChecks)
            {
                if (!cb.Checked) continue;
                string key = (string)cb.Tag;
                bool fallback = false;
                foreach (string[] r in Recommended) if (r[0] == key) fallback = r[3] == "1";
                if (!Store.GetBool(key, fallback)) changed++;
                Store.SetBool(key, true);
            }
            Toast.Show(changed > 0 ? "추천 설정 " + changed + "개를 켰어요. 바꾸고 싶으면 설정 창에서 언제든 끌 수 있어요." : "추천 설정은 이미 모두 켜져 있었어요.");
        }

        void Refresh2()
        {
            prev.Visible = page > 0;
            bool rec = page == RecPage;
            recPanel.Visible = rec;
            next.Text = rec ? "추천대로 켜기 ✓" : "다음 →";
            skipButton.Text = rec ? "나중에" : "건너뛰기";
            next.Width = rec ? 160 : 120; next.Left = ClientSize.Width - 24 - next.Width;
            Invalidate();
            next.Focus();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Right || e.KeyCode == Keys.Enter) next.PerformClick();
            else if (e.KeyCode == Keys.Left && page > 0) prev.PerformClick();
            else if (e.KeyCode == Keys.Escape) Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush b = new SolidBrush(Theme.Header)) g.FillRectangle(b, 0, 0, Width, 86);
            using (SolidBrush b = new SolidBrush(Theme.Accent)) g.FillRectangle(b, 0, 86, Width, 4);
            TextRenderer.DrawText(g, (page + 1) + " / " + Titles.Length, Theme.Font(9.5f), new Point(26, 14), Color.FromArgb(200, 205, 215));
            using (Font f = Theme.Bold(16f)) TextRenderer.DrawText(g, Titles[page], f, new Point(24, 38), Color.White);
            string body = Hotkeys.Fill(Bodies[page]);
            if (page == RecPage) body = "";
            int y = 110;
            using (Font kf = Theme.Bold(12.5f))
            {
                foreach (string line in body.Split('\n'))
                {
                    bool isKey = line.StartsWith("Ctrl") || line.StartsWith("Alt") || line.StartsWith("Win") || line.StartsWith("Shift");
                    Font f = isKey ? kf : Font;
                    Size sz = TextRenderer.MeasureText(g, line.Length == 0 ? " " : line, f, new Size(ClientSize.Width - 60, 400), TextFormatFlags.WordBreak);
                    TextRenderer.DrawText(g, line, f, new Rectangle(30, y, ClientSize.Width - 60, sz.Height), isKey ? Theme.AccentText : Theme.Ink, TextFormatFlags.WordBreak);
                    y += line.Length == 0 ? sz.Height / 2 + 2 : sz.Height + 2;
                }
            }
            // 쪽 표시 점
            for (int i = 0; i < Titles.Length; i++)
            {
                using (SolidBrush b = new SolidBrush(i == page ? Theme.Accent : Theme.Line))
                    g.FillEllipse(b, ClientSize.Width / 2 - Titles.Length * 10 + i * 20 + 4, 392, 10, 10);
            }
            if (page == RecPage)
                TextRenderer.DrawText(g, "아래 목록에서 켤 것을 고르세요 (끄는 것은 없어요)", Theme.Font(9.5f), new Point(30, 94), Theme.Sub);
        }
    }

    // ───────────────────────── 단축키 모음 창 (ShortcutUi.cs로 이전) ─────────────────────────

    // ───────────────────────── 본 창 (설정 + 트레이) ─────────────────────────
    internal sealed class WinHoldGesture
    {
        private long pressedAt = -1;
        private bool blocked;

        public bool ShouldShow(bool held, bool otherKeyDown, long milliseconds)
        {
            if (!held) { pressedAt = -1; blocked = false; return false; }
            if (pressedAt < 0) pressedAt = milliseconds;
            if (otherKeyDown) blocked = true;
            return !blocked && milliseconds - pressedAt >= 450;
        }
    }

    internal sealed class WinShortcutGuide : Form
    {
        private static readonly string[] Groups = { "자주 쓰는 문장", "빠른 실행", "화면 도구", "날짜·금액·계산", "매크로", "도우미" };
        private static readonly string[][] KeysByGroup = {
            new[] { "phrase_pick", "phrase_A", "phrase_B" }, new[] { "run_pick", "run_A" },
            new[] { "capture", "capture_clip", "capture_pin", "capture_ocr", "highlight", "win_layout" }, new[] { "date", "datetime", "money", "unit_convert", "date_calc", "template_fill" },
            new[] { "macro_pick", "macro_rec", "macro_stop", "macro_run", "macro_next", "mouse_coords" },
            new[] { "open", "help" }
        };
        private static readonly string[][] NameByGroup = {
            new[] { "문장 목록 열기", "A줄 바로 넣기", "B줄 바로 넣기" },
            new[] { "빠른 실행 목록", "A줄 바로 실행" },
            new[] { "캡처 저장·복사", "캡처만 복사", "캡처 화면 고정", "캡처 글자 뽑기", "형광펜", "창 배치 되돌리기" },
            new[] { "오늘 날짜", "날짜와 시각", "금액 한글 변환", "숫자 단위 변환", "날짜 계산기", "공문·내역서 틀" },
            new[] { "매크로 목록", "녹화 시작·끝", "매크로 멈춤", "숫자로 바로 실행", "다음 단계", "마우스 좌표 복사" },
            new[] { "도우미 열기", "전체 단축키" }
        };
        private readonly int columns;
        private readonly int cardHeight;
        private readonly int rowHeight;
        private readonly Font heading = Theme.Bold(15f);
        private readonly Font section = Theme.Bold(10f);
        private readonly Font body = Theme.Font(8.8f);
        private readonly Font keys = Theme.Bold(8.5f);
        private readonly Font hint = Theme.Font(8.8f);

        public WinShortcutGuide(Rectangle area)
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false; TopMost = true; DoubleBuffered = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(23, 29, 41);
            columns = area.Width >= 990 ? 3 : 2;
            bool compact = area.Height < 600;
            rowHeight = compact ? 22 : 28;
            cardHeight = 36 + rowHeight * KeysByGroup.Max(group => group.Length);
            int rows = (Groups.Length + columns - 1) / columns;
            Size = new Size(Math.Min(1120, area.Width - 32), 92 + rows * (cardHeight + 10));
            Location = new Point(area.Left + (area.Width - Width) / 2, area.Top + 12);
            Text = "Windows 키 단축키 안내";
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x80; // WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW
                return p;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == 0x0084) { message.Result = new IntPtr(-1); return; } // HTTRANSPARENT
            base.WndProc(ref message);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            Color ink = Color.FromArgb(242, 245, 252), muted = Color.FromArgb(177, 188, 208);
            Color card = Color.FromArgb(34, 42, 56), badge = Color.FromArgb(46, 59, 80);
            bool highContrast = SystemInformation.HighContrast;
            if (highContrast)
            {
                ink = muted = SystemColors.WindowText;
                card = badge = SystemColors.Window;
                g.Clear(SystemColors.Window);
            }
            TextRenderer.DrawText(g, "척척 도우미 단축키", heading, new Point(17, 13), ink);
            TextRenderer.DrawText(g, "Windows 키에서 손을 떼면 닫혀요", hint, new Point(20, 48), muted);
            int width = (ClientSize.Width - 32 - (columns - 1) * 10) / columns;
            TextFormatFlags left = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            using (var cardBrush = new SolidBrush(card))
            using (var chip = new SolidBrush(badge))
            {
                for (int group = 0; group < Groups.Length; group++)
                {
                    int x = 16 + (group % columns) * (width + 10);
                    int y = 72 + (group / columns) * (cardHeight + 10);
                    g.FillRectangle(cardBrush, x, y, width, cardHeight);
                    FeatureAccent groupAccent = FeatureAccent.For(Groups[group]);
                    Color groupColor = highContrast ? ink : groupAccent.OnDark;
                    using (SolidBrush rail = new SolidBrush(groupColor))
                        g.FillRectangle(rail, x, y, 3, cardHeight);
                    TextRenderer.DrawText(g, Groups[group], section, new Point(x + 10, y + 8), groupColor);
                    for (int row = 0; row < KeysByGroup[group].Length; row++)
                    {
                        HotkeyDef key = Hotkeys.ById(KeysByGroup[group][row]);
                        string assigned = !key.Enabled ? "꺼짐" : key.Current.Trim().Length == 0 ? "미지정" : Hotkeys.Show(key);
                        if (key.Id == "macro_stop") assigned = key.Current.Trim().Length == 0 ? "Esc" : "Esc / " + assigned;
                        int top = y + 33 + row * rowHeight;
                        int keyWidth = Math.Min(width / 2, TextRenderer.MeasureText(assigned, keys).Width + 12);
                        Rectangle keyRect = new Rectangle(x + width - keyWidth - 8, top + 2, keyWidth, rowHeight - 4);
                        g.FillRectangle(chip, keyRect);
                        Color keyColor = highContrast ? ink : FeatureAccent.For(NameByGroup[group][row], groupAccent).OnDark;
                        TextRenderer.DrawText(g, assigned, keys, keyRect, assigned == "미지정" ? muted : keyColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
                        TextRenderer.DrawText(g, NameByGroup[group][row], body,
                            new Rectangle(x + 9, top, Math.Max(1, width - keyWidth - 20), rowHeight), ink, left);
                    }
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { heading.Dispose(); section.Dispose(); body.Dispose(); keys.Dispose(); hint.Dispose(); }
            base.Dispose(disposing);
        }
    }

    public partial class MainForm : Form
    {
        public PhraseBook Phrases = new PhraseBook();
        public RunBook Runs = new RunBook();
        public AlarmBook Alarms = new AlarmBook();
        public MacroBook Macros = new MacroBook();
        MacroEngine macro = new MacroEngine();
        MacroTriggers macroTriggers;
        volatile bool editingMacro;
        NotifyIcon tray;
        bool allowShow;
        volatile bool quitting;
        Dictionary<int, Action> hotkeyActions = new Dictionary<int, Action>();
        readonly Dictionary<int, string> hotkeyIds = new Dictionary<int, string>();
        readonly HashSet<int> usageHotkeys = new HashSet<int>();
        List<string> hotkeyFailed = new List<string>();
        readonly Dictionary<string, string> hotkeyFailedDigits = new Dictionary<string, string>();   // 숫자 조합에서 일부만 못 잡았을 때 그 숫자("3·5")
        internal KeyStatus StatusOf(HotkeyDef d)
        {
            string digits; hotkeyFailedDigits.TryGetValue(d.Id, out digits);
            return KeyStatus.Of(d, hotkeyFailed.Contains(d.Id), digits);
        }
        HighlightForm highlight;
        System.Windows.Forms.Timer alarmTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer winGuideTimer = new System.Windows.Forms.Timer { Interval = 40 };
        private readonly System.Diagnostics.Stopwatch winHoldClock = System.Diagnostics.Stopwatch.StartNew();
        private readonly WinHoldGesture winGesture = new WinHoldGesture();
        private WinShortcutGuide winGuide;
        private bool showWinGuide;
        private bool winLeftHeld, winRightHeld;
        private IntPtr winGuideHook;
        private Hook.Proc winGuideProc;

        bool SharedKeyWatch { get { return Store.GetBool("키보드감시통합", true) && macroTriggers != null && macroTriggers.Installed; } }

        void SharedWinGuideKey(int key, bool down)
        {
            long now = winHoldClock.ElapsedMilliseconds;
            try { if (IsHandleCreated && !quitting) BeginInvoke((Action)delegate { TrackWinGuideKey(key, down, now); }); } catch { }
        }

        SnipKeyOverride snipKey;
        // 설정 '캡처.WinShiftS' 에 맞춰 Win+Shift+S 가로채기를 켜고 끔
        void SyncSnipKey()
        {
            bool want = SnipKeyUi.Active;
            if (want && snipKey == null)
                snipKey = new SnipKeyOverride(delegate { try { BeginInvoke((Action)SnipKeyPressed); } catch (InvalidOperationException) { } });
            else if (!want && snipKey != null) { snipKey.Dispose(); snipKey = null; }
            LayoutHome();   // 홈의 칩도 같이 보이거나 숨어요
        }

        NotifyKeyOverride notifyKey;
        // 설정 '알림.WinN' 에 맞춰 Win+N 가로채기를 켜고 끔
        void SyncNotifyKey()
        {
            bool want = NotifyKeyOverride.Active;
            if (want && notifyKey == null)
                notifyKey = new NotifyKeyOverride(delegate { try { BeginInvoke((Action)NotifyKeyPressed); } catch (InvalidOperationException) { } });
            else if (!want && notifyKey != null) { notifyKey.Dispose(); notifyKey = null; }
        }

        // Windows 알림 창 대신 척척의 '알리미' 칸을 열어요(무시면 아무것도 안 함). 설정 창이 떠 있으면 그 창만 앞으로
        void NotifyKeyPressed()
        {
            if (NotifyKeyOverride.Mode == NotifyKeyOverride.Ignore) return;
            if (settingsWindow != null) { settingsWindow.Activate(); return; }
            ShowList(3);
        }

        SnipKeyCard snipCard;
        SnipKeyNotice snipNotice;
        void SnipKeyPressed() { StartCapture(CapMode.SaveCopy, ShowSnipNoticeOnce); }

        // 처음 한 번만: 찍는 화면이 닫힌 뒤에 띄워 캡처에 안 섞여요
        void ShowSnipNoticeOnce()
        {
            if (quitting || Store.GetBool(SnipKeyUi.SeenKey, false)) return;
            SettingsDraft.Outside(delegate { Store.SetBool(SnipKeyUi.SeenKey, true); });
            snipNotice = new SnipKeyNotice(TurnOffSnipKey);
            snipNotice.Show();
        }

        void TurnOffSnipKey()
        {
            SettingsDraft.Outside(delegate { Store.SetBool(SnipKeyUi.Key, false); });
            SyncSnipKey();
            if (snipCard != null && !snipCard.IsDisposed) snipCard.Checked = false;
            Toast.Show("원래 Windows 캡처 도구로 돌렸어요.\n다시 켜려면 설정 > 화면 도구 맨 위 스위치를 켜세요.");
        }

        void AddSnipKeyCard(SettingsForm f)
        {
            SnipKeyCard card = snipCard = new SnipKeyCard(Store.GetBool(SnipKeyUi.Key, SnipKeyUi.DefaultOn));
            f.Draft.Default(SnipKeyUi.Key, SnipKeyUi.DefaultOn ? "1" : "0");
            card.CheckedChanged += delegate
            {
                if (card.Checked == Store.GetBool(SnipKeyUi.Key, SnipKeyUi.DefaultOn)) return;
                SettingsDraft.Outside(delegate { Store.SetBool(SnipKeyUi.Key, card.Checked); });   // [저장]을 기다리지 않고 바로
                SyncSnipKey();
            };
            f.AddReset(delegate { Store.SetBool(SnipKeyUi.Key, SnipKeyUi.DefaultOn); SyncSnipKey(); }, null);
            f.Tips.SetToolTip(card, "언제: 손에 익은 Win+Shift+S로 척척 캡처를 쓰고 싶을 때.\n어떻게: 누르면 [저장] 없이 바로 저장·적용돼요. 척척이 켜져 있을 때만 바뀌어요.");
            f.AddControl(card);
        }

        private void EnableWinGuide()
        {
            if (SharedKeyWatch)
            {
                // 매크로 감시에 얹어 가요 → 키보드 감시가 하나만 돌아요
                if (winGuideHook != IntPtr.Zero) { Hook.UnhookWindowsHookEx(winGuideHook); winGuideHook = IntPtr.Zero; winGuideProc = null; }
                macroTriggers.KeyObserver = SharedWinGuideKey;
                return;
            }
            if (macroTriggers != null) macroTriggers.KeyObserver = null;
            if (winGuideHook == IntPtr.Zero)
            {
                winGuideProc = ObserveWinGuideKey;
                winGuideHook = Hook.SetWindowsHookEx(Hook.WH_KEYBOARD_LL, winGuideProc, Hook.GetModuleHandle(null), 0);
            }
        }

        private void DisableWinGuide()
        {
            if (macroTriggers != null) macroTriggers.KeyObserver = null;
            winGuideTimer.Stop();
            if (winGuideHook != IntPtr.Zero) Hook.UnhookWindowsHookEx(winGuideHook);
            winGuideHook = IntPtr.Zero;
            winGuideProc = null;
            winLeftHeld = winRightHeld = false;
            winGesture.ShouldShow(false, false, 0);
            CloseWinGuide();
        }

        private IntPtr ObserveWinGuideKey(int code, IntPtr w, IntPtr l)
        {
            if (code >= 0)
            {
                int message = w.ToInt32();
                bool down = message == 0x100 || message == 0x104;
                bool up = message == 0x101 || message == 0x105;
                if ((down || up) && (Marshal.ReadInt32(l, 8) & Hook.LLKHF_INJECTED) == 0)
                    TrackWinGuideKey(Marshal.ReadInt32(l), down, winHoldClock.ElapsedMilliseconds);
            }
            return Hook.CallNextHookEx(winGuideHook, code, w, l);
        }

        internal void TrackWinGuideKey(int key, bool down, long now)
        {
            bool wasHeld = winLeftHeld || winRightHeld;
            if (key == (int)Keys.LWin) winLeftHeld = down;
            else if (key == (int)Keys.RWin) winRightHeld = down;
            else
            {
                if (down && wasHeld)
                {
                    winGesture.ShouldShow(true, true, now);
                    winGuideTimer.Stop();
                    CloseWinGuide();
                }
                return;
            }
            bool held = winLeftHeld || winRightHeld;
            winGesture.ShouldShow(held, false, now);
            if (!wasHeld && held) winGuideTimer.Start();
            if (!held) { winGuideTimer.Stop(); CloseWinGuide(); }
        }
        HashSet<string> firedToday = new HashSet<string>();
        List<KeyValuePair<DateTime, Alarm>> snoozes = new List<KeyValuePair<DateTime, Alarm>>();
        DataGridView phraseGrid, runGrid, alarmGrid;
        ListView keyList;
        bool loadingGrid;
        TabControl tabs;
        ToolTip tips = new ToolTip { AutoPopDelay = 15000, InitialDelay = 400, ReshowDelay = 100 };

        public MainForm(bool startHidden)
        {
            Anim.Busy = delegate { return macro.Playing; };
            allowShow = !startHidden;
            Text = "척척 도우미  " + AppVersion.Label;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(900, 640); MinimumSize = new Size(760, 520);
            ApplyFixedWindow();
            BackColor = Theme.Back; Font = Theme.Font(10f);

            LoadEnabledBooks();
            macroTriggers = new MacroTriggers(this, CanRunMacroTrigger, RunMacroTrigger, macro.Stop)
            {
                StepWaiting = delegate { return macro.AwaitingStep; },
                StepForward = macro.NextStep,
                Changed = RefreshHelpHints
            };
            HelpKey.Book = delegate { return Macros; };
            HelpKey.Playing = delegate { return macro.Playing; };
            showWinGuide = Store.GetBool("윈도우키안내", true);
            macro.Resting = OnMacroResting;
            BuildTray();
            FormClosed += delegate { if (desktopWidget != null && !desktopWidget.IsDisposed) desktopWidget.Dispose(); };
            InitMacroSchedule();   // 매크로 예약 = 시작 알림만 (MacroSchedule.cs)
            Revive.Busy = CaptureEditForm.MacroBusy = delegate { return macro.Recording || macro.Playing; };
            if (!Quiet && Store.GetBool("다시켜기.자동", false)) Revive.Start();
            if (!Quiet) PowerPlan.Load();   // 남은 컴퓨터 끄기 예약 이어받기(NightTools.cs)
            if (!Quiet) Comfort.Apply();    // 켜 둔 야간 필터·커서 크게·휠 투명도(Comfort.cs)
            // 켠 뒤 잠시 뒤: 업데이트 뒤 처음이면 '새로 생긴 것' 카드 · 캡처 보관(30/90일일 때만) 정리 · 이후 6시간마다
            var lateTimer = new System.Windows.Forms.Timer { Interval = 6000 };
            lateTimer.Tick += delegate
            {
                if (lateTimer.Interval == 6000)
                {
                    lateTimer.Interval = 6 * 3600 * 1000;
                }
                CaptureKeep.SweepIfOn();
            };
            lateTimer.Start();

            alarmTimer.Tick += delegate { CheckAlarms(); };
            ScheduleAlarm();
            Microsoft.Win32.SystemEvents.TimeChanged += AlarmClockChanged;
            Microsoft.Win32.SystemEvents.PowerModeChanged += AlarmPowerChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += SystemLookChanged;   // 12/3: Windows 애니메이션 끔 등 바로 반영
            winGuideTimer.Tick += delegate { UpdateWinGuide(); };
            if (showWinGuide) EnableWinGuide();
            SyncSnipKey();
            FormClosed += delegate { if (snipKey != null) snipKey.Dispose(); };
            SyncNotifyKey();
            FormClosed += delegate { if (notifyKey != null) notifyKey.Dispose(); };
            // 점검용(평소엔 안 씀): CHEOK_TEST_GIF=x,y,w,h 면 켠 뒤 그 곳을 바로 녹화
            string testGif = Environment.GetEnvironmentVariable("CHEOK_TEST_GIF");
            if (!string.IsNullOrEmpty(testGif))
            {
                string[] q = testGif.Split(',');
                var tg = new System.Windows.Forms.Timer { Interval = 2500 };
                tg.Tick += delegate { tg.Stop(); GifRecorder.Record(new Rectangle(int.Parse(q[0]), int.Parse(q[1]), int.Parse(q[2]), int.Parse(q[3]))); };
                tg.Start();
            }
            // 점검용(평소엔 안 씀): CHEOK_TEST_LONG=x,y,w,h 면 켠 뒤 그 곳을 긴 화면 캡처
            string testLong = Environment.GetEnvironmentVariable("CHEOK_TEST_LONG");
            if (!string.IsNullOrEmpty(testLong))
            {
                string[] q = testLong.Split(',');
                var tl = new System.Windows.Forms.Timer { Interval = 2500 };
                tl.Tick += delegate { tl.Stop(); LongCapture.Start(new Rectangle(int.Parse(q[0]), int.Parse(q[1]), int.Parse(q[2]), int.Parse(q[3]))); };
                tl.Start();
            }
            // 점검용(평소엔 안 씀): CHEOK_TEST_MACRO=1 이면 기다리기만 하는 매크로(10단계 · 0.2초씩)를 돌려 봄(사람 우선이 스스로 멈추지 않는지)
            if (Environment.GetEnvironmentVariable("CHEOK_TEST_MACRO") != null)
            {
                var tm = new System.Windows.Forms.Timer { Interval = 2500 };
                tm.Tick += delegate
                {
                    tm.Stop();
                    var m = new Macro { Name = "사람우선시험" };
                    for (int i = 0; i < 10; i++) m.Steps.Add(new MacroStep { Act = "wait", Wait = 200 });
                    macro.Play(m, "사람우선시험", this);
                };
                tm.Start();
            }
            // 점검용(평소엔 안 씀): CHEOK_TEST_OPEN=macro|edit|alarm|settings 이면 켠 뒤 그 화면을 엶
            string testOpen = Environment.GetEnvironmentVariable("CHEOK_TEST_OPEN");
            if (!string.IsNullOrEmpty(testOpen))
            {
                var testTimer = new System.Windows.Forms.Timer { Interval = 2500 };
                testTimer.Tick += delegate
                {
                    testTimer.Stop();
                    if (tabs == null) return;
                    if (testOpen == "settings") { GeneralSettings(); return; }
                    if (testOpen == "alarm") { tabs.SelectedIndex = 3; SyncNav(); return; }
                    tabs.SelectedIndex = 4; SyncNav();
                    if (testOpen == "edit") BeginInvoke((Action)EditMacro);
                };
                testTimer.Start();
            }
        }

        private void UpdateWinGuide()
        {
            if (!winGesture.ShouldShow(winLeftHeld || winRightHeld, macro.Recording || macro.Playing, winHoldClock.ElapsedMilliseconds)) return;
            winGuideTimer.Stop();
            if (winGuide == null)
            {
                winGuide = new WinShortcutGuide(Screen.FromPoint(Cursor.Position).WorkingArea);
                winGuide.Show();
            }
        }

        private void CloseWinGuide()
        {
            if (winGuide == null) return;
            winGuide.Dispose();
            winGuide = null;
        }

        protected override void SetVisibleCore(bool value)
        {
            if (!allowShow) { value = false; if (!IsHandleCreated) CreateHandle(); }
            if (value) EnsureMainUi();
            base.SetVisibleCore(value);
        }

        void EnsureMainUi() { if (tabs == null) BuildUi(); }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            RegisterAll();
            if (Quiet) return;   // 점검일 때는 키보드 감시·창 지켜보기 같은 뒤 준비를 안 켬
            BeginInvoke((Action)RefreshWidget);
            if (!allowShow && Store.GetBool("시작가볍게", true))
            {
                // PC 켤 때(숨김 시작): 단축키만 먼저 잡고, 무거운 준비는 2초 뒤에
                var later = new System.Windows.Forms.Timer { Interval = 2000 };
                later.Tick += delegate { later.Stop(); later.Dispose(); if (!quitting && IsHandleCreated) StartBackgroundParts(); };
                later.Start();
            }
            else StartBackgroundParts();
        }

        void InstallTriggers()
        {
            macroTriggers.ShareWant = true;
            if (!Macros.Items.Any(x => x.Steps.Count > 0)) return;   // 공유판: 매크로가 없으면 늘 켜진 키보드·마우스 감시를 안 켬
            macroTriggers.Install();
        }

        void StartBackgroundParts()
        {
            if (macroTriggers != null && FeatureSwitch.On("macro")) InstallTriggers();
            if (showWinGuide) EnableWinGuide();
            RefreshConditional();
            if (PlanConf.Get("예전설정물어봄", "0") != "1" && !Store.GetBool("첫안내본", false)) MaybeAskOldSettings();   // 12/17: 새 폴더 첫 실행이면 지난 설정부터(끝에 매크로도 물어봐요)
            else MaybeAskOldMacros();
            if (Store.GetBool("기록자동정리", true)) { var t = new Thread(LogTrim.Run) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; t.Start(); }
            if (keepTimer == null)
            {
                keepTimer = new System.Windows.Forms.Timer { Interval = 60 * 1000 };
                keepTimer.Tick += delegate { KeepNow(); };
                keepTimer.Start();
                KeepNow();
            }
        }

        System.Windows.Forms.Timer keepTimer;

        // 화면 스레드에서 해서 척척이 저장하는 도중의 반쪽 파일을 읽지 않아요(작은 글 파일 20개)
        void KeepNow()
        {
            if (!Store.GetBool("자동보관", true)) return;
            try { AutoKeep.Checkpoint(DateTime.Now); } catch (Exception e) { System.Diagnostics.Trace.TraceWarning("날짜별 보관: " + e.GetType().Name); }
        }

        void OpenAutoKeep(IWin32Window owner)
        {
            if (!CanRestore()) { Toast.Show("매크로 실행이나 편집을 먼저 끝내 주세요."); return; }
            using (var form = new AutoKeepForm(delegate { LastMacro.Forget(); Restart(); }, delegate
            {
                if (!CanRestore()) return false;
                AutoPress.Shutdown();
                if (autoPressForm != null && !autoPressForm.IsDisposed) autoPressForm.Close();
                if (workTool != null) workTool.Close();
                if (highlight != null) highlight.Close();   // 되돌리기 전에 저장을 끝내야 되돌린 설정을 안 덮어요
                return CanRestore();
            }))
            {
                Soft.Skin(form);
                form.ShowDialog(owner);
            }
        }

        bool CanRestore() { return !macro.Recording && !macro.Playing && !editingMacro; }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            if (macroTriggers != null) macroTriggers.Dispose();
            if (conditional != null) { conditional.Dispose(); conditional = null; }
            AutoPress.Shutdown();
            base.OnHandleDestroyed(e);
        }

        public void ShowMain()
        {
            allowShow = true;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            Activate();
            Native.SetForegroundWindow(Handle);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (!Quiet && !Store.GetBool("첫안내본", false))
                BeginInvoke((Action)ShowFirstSetup);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SavePlace();
            if (!quitting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                if (!Store.GetBool("트레이안내함", false))
                {
                    tray.ShowBalloonTip(4000, "척척 도우미", "창은 닫았지만 계속 켜져 있어요. 오른쪽 아래 아이콘에서 다시 열 수 있어요.", ToolTipIcon.Info);
                    Store.SetBool("트레이안내함", true);
                }
                return;
            }
            DisableWinGuide(); winGuideTimer.Dispose();
            alarmTimer.Dispose();
            DisposeMacroSchedule();
            if (planRunner != null) planRunner.Dispose();
            Microsoft.Win32.SystemEvents.TimeChanged -= AlarmClockChanged;
            Microsoft.Win32.SystemEvents.PowerModeChanged -= AlarmPowerChanged;
            Microsoft.Win32.SystemEvents.UserPreferenceChanged -= SystemLookChanged;
            macroTriggers.Dispose();
            macro.ShutDown();
            if (keepTimer != null) keepTimer.Dispose();
            Revive.Stop();
            PowerPlan.Stop();
            if (KeepAwake.On) KeepAwake.Set(false);
            if (workTool != null) workTool.Close();
            UnregisterAll();
            CloseClickView(); if (clickViewTimer != null) { clickViewTimer.Dispose(); clickViewTimer = null; }
            ClickDots.CloseAll();
            CloseQuickWheel();
            if (desktopWidget != null && !desktopWidget.IsDisposed) desktopWidget.Dispose();
            Comfort.StopAll();
            tray.Visible = false;
            base.OnFormClosing(e);
        }

        public bool RestartRequested { get; private set; }

        void Restart()
        {
            if (macro.Recording || macro.Playing)
            {
                Toast.Show("매크로 녹화나 실행을 먼저 멈춘 뒤 다시 시작해 주세요.");
                return;
            }

            RestartRequested = true;
            Quit();
        }

        void Quit() { CloseQuickWheel(); VisualFx.StopAll(); SaveAsk.Quitting = true; quitting = true; Close(); Application.Exit(); }

        // 트레이 메뉴 맨 위: '척척 도우미 열기' 바로 아래에 가장 많이 쓴 기능 3개 (설정 > 일반에서 끄기)
        // 단축키로 쓴 것도, 메뉴로 누른 것도 같이 세요(BuildTray 의 Use)
        void FillTrayFavorites(ContextMenuStrip m)
        {
            foreach (ToolStripItem old in m.Items.Cast<ToolStripItem>().Where(x => "fav".Equals(x.Tag)).ToArray()) { m.Items.Remove(old); old.Dispose(); }
            if (!Store.GetBool("트레이자주쓰는", true)) return;
            var top = FeatureCount.Top(12).Where(id => { var d = Hotkeys.ById(id); return d != null && !d.Digits && d.Enabled && id != "open" && MakeAction(id) != null; }).Take(3).ToList();
            if (top.Count == 0) return;
            int at = 0;
            for (int i = 0; i < m.Items.Count; i++) if ("open".Equals(m.Items[i].Tag)) { at = i + 1; break; }
            foreach (string id in top)
            {
                string fid = id;
                var item = new ToolStripMenuItem("★ " + Hotkeys.ById(id).Label, null, delegate { Action act = MakeAction(fid); if (act != null) { act(); FeatureCount.Add(fid); } }) { Tag = "fav" };
                item.Font = Theme.Bold(10f);
                m.Items.Insert(at++, item);
            }
        }

        // ───── 트레이 ─────
        // ✨ 새로 생긴 것: auto=켤 때(안 본 것만, 본 걸로 기록) · false=트레이 메뉴(전부, 기록 안 바꿈)

        // 트레이 아래 메뉴(화면 캡처 · 도움말)까지 그림·설명 풍선을 달아요
        internal static IEnumerable<ToolStripMenuItem> AllMenuItems(ToolStripItemCollection items)
        {
            foreach (ToolStripMenuItem item in items.OfType<ToolStripMenuItem>())
            {
                yield return item;
                if (item.HasDropDownItems) foreach (ToolStripMenuItem sub in AllMenuItems(item.DropDownItems)) yield return sub;
            }
        }

        void BuildTray()
        {
            tray = new NotifyIcon();
            tray.Icon = Icon;
            tray.Text = "척척 도우미";
            ContextMenuStrip m = new ContextMenuStrip();
            m.Font = Theme.Font(10f);
            // 12/18 item 566: 맨 위 = [척척 도우미 열기] + ★ 자주 쓰는 3개 → 묶음 6개 → ⏹ 멈춤 2줄. 아래쪽(새로 생긴 것·설정·도움말·재시작·끝내기)은 그대로
            // 메뉴로 누른 것도 단축키와 같이 '자주 쓰는 기능' 횟수에 세요(단축키와 같은 일을 하는 줄만)
            Func<string, Action, EventHandler> Use = (id, act) => delegate { act(); if (Counted(id)) FeatureCount.Add(id); };
            var openItem = new ToolStripMenuItem("척척 도우미 열기", null, delegate { ShowMain(); }) { Tag = "open" };
            openItem.Font = Theme.Bold(10f);
            m.Items.Add(openItem);
            m.Items.Add(new ToolStripSeparator());

            var writing = new ToolStripMenuItem("글쓰기") { ToolTipText = "문장·금액·기호처럼 글을 넣을 때 써요.\n누르면 아래로 펼쳐지고, 줄마다 올려 두면 설명이 나와요." };
            writing.DropDownItems.Add("문장 고르기", null, Use("phrase_pick", delegate { OpenPhrasePicker(); }));
            writing.DropDownItems.Add("금액 한글로 바꾸기", null, delegate { OpenMoneyInput(IntPtr.Zero, null); });
            writing.DropDownItems.Add("특수기호 판", null, Use("symbol_pick", delegate { OpenSymbolBoard(); }));
            m.Items.Add(writing);

            var shots = new ToolStripMenuItem("화면 캡처") { ToolTipText = "화면을 찍거나 녹화할 때 써요.\n누르면 아래로 펼쳐지고, 줄마다 올려 두면 설명이 나와요." };   // 12/3 묶음3: 캡처 여섯 줄을 한 줄(아래 메뉴)로
            shots.DropDownItems.Add("화면 캡처 (저장 + 복사)", null, Use("capture", delegate { StartCapture(CapMode.SaveCopy); }));
            shots.DropDownItems.Add("화면 캡처 (클립보드에만)", null, Use("capture_clip", delegate { StartCapture(CapMode.ClipOnly); }));
            shots.DropDownItems.Add("화면 캡처해서 고정", null, Use("capture_pin", delegate { StartCapture(CapMode.Pin); }));
            shots.DropDownItems.Add("캡처해서 글자 뽑기", null, Use("capture_ocr", delegate { StartCapture(CapMode.Ocr); }));
            shots.DropDownItems.Add("계약서·견적서 항목 인식", null, delegate { StartCapture(CapMode.Document); });
            shots.DropDownItems.Add("명함함 열기", null, delegate { DocumentCards.Open(); });
            shots.DropDownItems.Add("움직임 녹화 (ESC로 끝)", null, delegate { StartCapture(CapMode.Gif); });
            shots.DropDownItems.Add("긴 화면 캡처 (스크롤하며 이어 찍기)", null, Use("capture_long", delegate { StartCapture(CapMode.LongShot); }));
            shots.DropDownItems.Add("3초 뒤 찍기", null, Use("capture_delay", delegate { DelayCapture(); }));
            shots.DropDownItems.Add(new ToolStripMenuItem(Comfort.MergeTitle, null, delegate { MergeForm.Open(); }) { ToolTipText = Comfort.MergeHow.Replace("· ", "") });
            m.Items.Add(shots);

            var screen = new ToolStripMenuItem("창·화면") { ToolTipText = "열어 둔 창을 늘어놓거나 화면에 줄을 그어 짚을 때 써요.\n누르면 아래로 펼쳐지고, 줄마다 올려 두면 설명이 나와요." };
            screen.DropDownItems.Add("창 배치", null, delegate { OpenWindowLayouts(); });
            screen.DropDownItems.Add("형광펜", null, Use("highlight", delegate { ToggleHighlight(); }));
            var comfort = new[] {
                new { Key = Comfort.Night, Item = new ToolStripMenuItem(Comfort.NightTitle) { ToolTipText = Comfort.NightHow.Replace("· ", "") } },
                new { Key = Comfort.BigCursor, Item = new ToolStripMenuItem(Comfort.CursorTitle) { ToolTipText = Comfort.CursorHow.Replace("· ", "") } },
                new { Key = Comfort.AltFade, Item = new ToolStripMenuItem(Comfort.FadeTitle) { ToolTipText = Comfort.FadeHow.Replace("· ", "") } } };
            foreach (var c in comfort) { string key = c.Key; c.Item.Click += delegate { Comfort.Toggle(key); if (dash != null) dash.RefreshAll(); }; screen.DropDownItems.Add(c.Item); }
            screen.DropDownOpening += delegate { foreach (var c in comfort) c.Item.Checked = Comfort.On(c.Key); };
            m.Items.Add(screen);

            var runGroup = new ToolStripMenuItem("실행·자동") { ToolTipText = "자주 여는 것을 열거나 매크로·자동 누르기를 돌릴 때 써요.\n누르면 아래로 펼쳐지고, 줄마다 올려 두면 설명이 나와요." };
            runGroup.DropDownItems.Add("빠른 실행", null, Use("run_pick", delegate { OpenRunPicker(); }));
            if (FeatureSwitch.On("run")) runGroup.DropDownItems.Add("아침 시작 묶음", null, delegate { OpenMorning(); });
            runGroup.DropDownItems.Add("매크로 실행", null, Use("macro_pick", delegate { OpenMacroPicker(); }));
            runGroup.DropDownItems.Add("매크로 예약…", null, delegate { OpenMacroSchedule(); });
            runGroup.DropDownItems.Add(PlanMenuText, null, delegate { OpenPlanForm(-1); });
            runGroup.DropDownItems.Add(OldMacroMenuText, null, delegate { OpenOldMacros(); });
            runGroup.DropDownItems.Add("조건 자동 누르기…", null, delegate { OpenAutoPress(); });
            m.Items.Add(runGroup);

            var keepGroup = new ToolStripMenuItem("켜 두기") { ToolTipText = "자리를 비워도 컴퓨터가 꺼지거나 잠기지 않게 할 때 써요.\n누르면 아래로 펼쳐지고, 줄마다 올려 두면 설명이 나와요." };
            var awakeItem = new ToolStripMenuItem("화면 꺼짐 방지", null, delegate { SetKeepAwake(!KeepAwake.On); });
            keepGroup.DropDownItems.Add(awakeItem);
            keepGroup.DropDownItems.Add("꺼진 프로그램 다시 켜기", null, delegate { ReviveForm.Open(); });
            keepGroup.DropDownItems.Add("컴퓨터 끄기 예약…", null, delegate { PowerForm.Open(); });
            m.Items.Add(keepGroup);

            m.Items.Add("합계 검산 (엑셀)", null, delegate { SumCheckForm.Open(); });   // 공유판은 업무 도구가 이 한 줄뿐이라 묶음 없이 한 줄

            m.Items.Add("⏹ 매크로 멈춤", null, delegate { macro.Stop(); });
            m.Items.Add("⏹ 자동 누르기 모두 멈춤", null, delegate { StopAutoPress(); });
            m.Items.Add(new ToolStripSeparator());
            m.Items.Add("설정", null, delegate { ShowMain(); GeneralSettings(); });
            var helpGroup = new ToolStripMenuItem("❓ 도움말");   // 12/3 묶음3: 도움말 셋을 한 줄로
            helpGroup.DropDownItems.Add("기능 찾기 판", null, delegate { HelpForm.Open((Form)settingsWindow); });
            helpGroup.DropDownItems.Add("서식 없이 붙여넣기", null, delegate { PlainTextDropForm.Open(); });
            helpGroup.DropDownItems.Add("서식 떼고 붙여넣기 창", null, delegate { PasteCleanForm.Open(); });
            helpGroup.DropDownItems.Add("단축키 한눈에 보기", null, delegate { ShowCheatSheet(); });
            helpGroup.DropDownItems.Add("처음 안내 다시 보기", null, delegate { ShowMain(); ShowWelcome(); });
            helpGroup.DropDownItems.Add(AppVersion.MenuText + " (v" + AppVersion.Number + ")", null, delegate { ChangeLogForm.Open((Form)settingsWindow); });
            m.Items.Add(helpGroup);
            m.Items.Add(new ToolStripSeparator());
            // 설정 창에 안 저장한 값이 있으면 먼저 물어봐요(설정 > 일반의 같은 단추와 똑같이)
            m.Items.Add("종료 후 재시작", null, delegate { if (settingsWindow == null || settingsWindow.IsDisposed || settingsWindow.Settle()) Restart(); });
            m.Items.Add("끝내기", null, delegate { Quit(); });
            bool iconsReady = false;
            m.Opening += delegate
            {
                if (!iconsReady)
                {
                    iconsReady = true;   // 그림은 메뉴를 처음 열 때 한 번만 그려요 (켤 때 가볍게)
                    foreach (ToolStripMenuItem item in AllMenuItems(m.Items).Where(x => !"fav".Equals(x.Tag)))
                        item.Image = IconTile.For(item.Text, 16);
                }
                awakeItem.Checked = KeepAwake.On;
                FillTrayFavorites(m);
                foreach (ToolStripMenuItem item in AllMenuItems(m.Items))
                {
                    HelpEntry help = HelpTable.Find(item.Text);
                    if (help != null) item.ToolTipText = help.Tip;   // 단축키를 바꾸면 풍선도 따라 바뀜
                }
            };
            AttachExtras4(m);   // 편의 4종: 창별 도구·초보자 모드·시범 (Extras4.cs)
            tray.ContextMenuStrip = m;
            tray.DoubleClick += delegate { ShowMain(); };
            tray.Visible = !Quiet;   // 점검(화면 밖 시험)일 때는 트레이에 안 보임
        }

        // ───── 단축키 등록 ─────
        void UnregisterAll()
        {
            foreach (int id in hotkeyActions.Keys.ToList()) Native.UnregisterHotKey(Handle, id);
            hotkeyActions.Clear(); usageHotkeys.Clear();
        }

        public void RegisterAll()
        {
            if (Quiet) return;   // 점검(화면 밖 시험)일 때는 전역 단축키를 안 잡음
            UnregisterAll();
            RegisterKeys((id, mods, key) => Native.RegisterHotKey(Handle, id, mods | Native.MOD_NOREPEAT, key));
            if (shortcutBoard != null && !shortcutBoard.IsDisposed) shortcutBoard.RefreshData();
            if (cheat != null && !cheat.IsDisposed) cheat.Board.RefreshData();
            RefreshHints();   // 설명 글·홈 키 칩·상세 화면까지 한 번에(homeRefresh 는 이 안에서 불러요)
            lateKeysRegistered = LateKeysState();
            if (macroTriggers != null) macroTriggers.Refresh(Macros);
            MacroEngine.HotkeyKeys.Clear();
            foreach (string hid in new string[] { "macro_rec", "macro_stop" })
            {
                uint mm; Keys kk;
                if (Hotkeys.Parse(Hotkeys.ById(hid).Current, false, out mm, out kk)) MacroEngine.HotkeyKeys.Add((int)kk);
            }
            if (smartClipNotice != null)
            {
                string note = smartClipNotice; smartClipNotice = null;
                if (tray != null) tray.ShowBalloonTip(6000, "척척 도우미 · 스마트 클립보드 단축키", note, ToolTipIcon.Info);
                else Toast.Show(note);
            }
            if (hotkeyFailed.Count > 0 && tray != null)
            {
                List<string> names = new List<string>();
                foreach (HotkeyDef d in Hotkeys.All) if (hotkeyFailed.Contains(d.Id)) names.Add(d.Label + " (" + StatusOf(d).Text + ")");
                tray.ShowBalloonTip(6000, "척척 도우미 · 안 되는 단축키", string.Join("\n", names.ToArray()) + "\n다른 프로그램이 먼저 쓰고 있거나 키 글자를 읽을 수 없어요. 설정 > 일반 > '단축키 모음'에서 바꿔 주세요.", ToolTipIcon.Warning);
            }
        }

        // 단축키를 하나씩 등록하고 못 잡은 것을 적어요. register(번호, 조합, 키) = 성공 여부 (시험에서는 가짜를 넣어요)
        void RegisterKeys(Func<int, uint, uint, bool> register)
        {
            hotkeyFailed.Clear(); hotkeyFailedDigits.Clear(); smartClipNotice = null;
            int nextId = 1;
            foreach (HotkeyDef d in Hotkeys.All)
            {
                uint mods; Keys key;
                if (d.Id == "macro_next" || !d.Enabled) continue;
                if (!Hotkeys.Parse(d.Current, d.Digits, out mods, out key))
                {
                    if (d.Current.Length > 0) hotkeyFailed.Add(d.Id);   // 빈 값은 끈 키, 그 밖에 못 읽는 값은 실패
                    continue;
                }
                if (d.Digits)
                {
                    var missed = new List<string>();
                    for (int i = 0; i < 10; i++)
                    {
                        Keys dk = i == 9 ? Keys.D0 : Keys.D1 + i;
                        int slot = i;
                        Action act = MakeDigitAction(d.Id, slot);
                        if (register(nextId, mods, (uint)dk)) { hotkeyActions[nextId] = act; usageHotkeys.Add(nextId); }
                        else missed.Add(((i + 1) % 10).ToString());
                        nextId++;
                    }
                    if (missed.Count > 0) hotkeyFailed.Add(d.Id);
                    if (missed.Count > 0 && missed.Count < 10) hotkeyFailedDigits[d.Id] = string.Join("·", missed.ToArray());
                }
                else
                {
                    Action act = MakeAction(d.Id);
                    if (act == null) continue;
                    if (register(nextId, mods, (uint)key)) { hotkeyActions[nextId] = act; hotkeyIds[nextId] = d.Id; if (FeatureSwitch.ForKey(d.Id) != null) usageHotkeys.Add(nextId); }
                    else if (d.Id == "smart_clip" && SmartClipFallback(d, nextId, register)) { hotkeyActions[nextId] = act; hotkeyIds[nextId] = d.Id; }
                    else hotkeyFailed.Add(d.Id);
                    nextId++;
                }
            }
        }

        // 스마트 클립보드 열기: Win+V 는 Windows 클립보드 기록이 먼저 잡고 있어 등록이 안 돼요(등록 오류 1409).
        // 조용히 실패하지 않고 쉬운 말로 알리고, 이전엔 열기 키가 없었으니 비어 있는 Ctrl+Alt+V 로 대신 정해 둬요. Windows 설정은 건드리지 않아요.
        internal const string SmartClipWinVNotice = "Win+V는 윈도우 기본 기능과 겹쳐 쓸 수 없어요. 다른 키를 골라 주세요";
        internal const string SmartClipFallbackKey = "Ctrl+Alt+V";
        string smartClipNotice;
        bool SmartClipFallback(HotkeyDef d, int id, Func<int, uint, uint, bool> register)
        {
            string now = d.Current;
            uint wm; Keys wk; uint fm; Keys fk;
            if (!Hotkeys.Parse(now, false, out wm, out wk) || (wm & Native.MOD_WIN) == 0) return false;   // Win 조합이 아니면 평소처럼 실패로 알려요
            bool plainWinV = wk == Keys.V && (wm & ~Native.MOD_WIN) == 0;
            if (!Hotkeys.Parse(SmartClipFallbackKey, false, out fm, out fk) || KeyCheck.Inside(d, SmartClipFallbackKey).Count > 0) return false;
            if (!register(id, fm, (uint)fk)) return false;
            SettingsDraft.Outside(delegate { Store.Set("단축키." + d.Id, SmartClipFallbackKey); });
            smartClipNotice = (plainWinV ? SmartClipWinVNotice : now + "는 윈도우 기본 기능과 겹쳐 쓸 수 없어요. 다른 키를 골라 주세요")
                + "\n지금은 " + SmartClipFallbackKey + "로 열려요. 설정 > 일반 > '단축키 모음'에서 바꿀 수 있어요.";
            return true;
        }

        Action MakeDigitAction(string id, int slot)
        {
            if (id == "phrase_A") return delegate { MarkPhrase(slot); PasteSentence(Phrases.Items[slot]); };
            if (id == "phrase_B") return delegate { MarkPhrase(10 + slot); PasteSentence(Phrases.Items[10 + slot]); };
            if (id == "run_A") return delegate { RunBook.Run(Runs.Items[slot]); };
            if (id == "macro_run") return delegate { PlayMacro(slot); };
            return delegate { };
        }

        Action MakeAction(string id)
        {
            switch (id)
            {
                case "phrase_pick": return OpenPhrasePicker;
                case "quick_memo": return OpenQuickMemo;
                case "text_tools": return OpenTextTools;
                case "hangul_fix": return HangulFix.Run;
                case "paste_plain": return delegate { PasteClean.Run(); };
                case "symbol_pick": return OpenSymbolBoard;
                case "phrase_search": return OpenPhraseSearch;
                case "phrase_save": return OpenPhraseSave;
                case "run_pick": return OpenRunPicker;
                case "win_top": return ToggleWindowTop;
                case "win_dim": return ToggleWindowDim;
                case "win_monitor": return MoveWindowMonitor;
                case "win_side": return SideBySideWindows;
                case "capture": return delegate { StartCapture(CapMode.SaveCopy); };
                case "capture_clip": return delegate { StartCapture(CapMode.ClipOnly); };
                case "capture_pin": return delegate { StartCapture(CapMode.Pin); };
                case "capture_ocr": return delegate { StartCapture(CapMode.Ocr); };
                case "capture_long": return delegate { StartCapture(CapMode.LongShot); };
                case "capture_delay": return delegate { DelayCapture(); };
                case "win_layout": return QuickWindowLayout;
                case "highlight": return ToggleHighlight;
                case "date": return delegate { Typer.Paste(SafeDate(Store.Get("날짜모양", "yyyy. M. d."))); };
                case "datetime": return delegate { Typer.Paste(SafeDate(Store.Get("날짜시각모양", "yyyy. M. d. HH:mm"))); };
                case "money": return MoneyToHangul;
                case "unit_convert": return OpenUnitConverter;
                case "date_calc": return OpenDateCalculator;
                case "template_fill": return OpenTemplateFiller;
                case "open": return ShowMain;
                case "macro_again": return ReplayLastMacro;
                case "help": return ShowCheatSheet;
                case "macro_pick": return OpenMacroPicker;
                case "macro_rec": return ToggleMacroRecord;
                case "mouse_coords": return ShowMouseCoordinates;
                case "quick_wheel": return ToggleQuickWheel;
                case "smart_clip": return OpenSmartClipboard;
                case "magnifier": return HoldMagnifier;
                case "macro_stop": return delegate { if (RecRing.Active) { RecRing.Cancel(); Toast.Show("녹화 준비를 취소했어요."); } if (macro.Recording) macro.StopRecording(false); else macro.Stop(); StopAutoPress(); };
            }
            return null;
        }

        static bool Counted(string id) { return true; }

        // ⟳ 마지막 매크로 한 번 더: 기존 PlayMacro 그대로(사람 우선·반복 설정 모두 같음)
        void ReplayLastMacro()
        {
            if (!FeatureSwitch.On("macro")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            string said;
            LastMacro.Replay(Macros.Items, macro.Playing || macroStarting || macro.Recording || editingMacro || HelpKey.FromMacro(), delegate(int i) { PlayMacro(i); }, out said);
            if (said != null) Toast.Show(said);
        }

        // 매크로의 키·자리가 바뀐 뒤: 매크로 키 감시를 새로 하고, 매크로 키에 양보하던 단축키(마지막 매크로)의
        // 실제 값이 달라졌으면 Windows 등록도 다시 해요(화면 표시와 실제 등록이 어긋나지 않게).
        void MacrosChanged()
        {
            if (macroTriggers != null) macroTriggers.Refresh(Macros);
            if (LateKeysState() != lateKeysRegistered) RegisterAll();
        }
        string lateKeysRegistered;
        static string LateKeysState()
        {
            return string.Join("|", Hotkeys.All.Where(d => d.Late).Select(d => d.Id + "=" + (d.Enabled ? d.Current : "")).ToArray());
        }

        static string SafeDate(string fmt)
        {
            try { return DateTime.Now.ToString(fmt, new CultureInfo("ko-KR")); } catch { return DateTime.Now.ToString("yyyy. M. d."); }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                int key = (int)((m.LParam.ToInt64() >> 16) & 0xffff);
                if (HelpForm.ConsumesEnter(key)) return;
                Action a;
                if (hotkeyActions.TryGetValue(m.WParam.ToInt32(), out a))
                {
                    try { string pressed; if (dash != null && hotkeyIds.TryGetValue(m.WParam.ToInt32(), out pressed)) dash.PressKey(pressed); a(); if (usageHotkeys.Contains(m.WParam.ToInt32())) DailyUsage.Add(); string used; if (hotkeyIds.TryGetValue(m.WParam.ToInt32(), out used) && Counted(used)) FeatureCount.Add(used); } catch (Exception e) { Store.Log("단축키 " + e); Toast.Show("문제가 생겼어요: " + e.Message); }
                }
                return;
            }
            base.WndProc(ref m);
        }

        // ───── 기능 ─────
        void MarkPhrase(int slot) { if (!String.IsNullOrEmpty(Phrases.Items[slot])) PhraseUse.Used(slot); }

        static void PasteSentence(string text)
        {
            if (!String.IsNullOrEmpty(text) && Store.GetBool("문장입력상태맞춤", true)) SentenceInput.Match(text);
            Typer.Paste(text);
        }

        void OpenPhrasePicker()
        {
            if (!FeatureSwitch.On("phrases")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            IntPtr prev = Native.GetForegroundWindow();
            PickerForm p = new PickerForm("자주 쓰는 문장", delegate(int i) { return Phrases.Items[i]; },
                delegate(int i) { MarkPhrase(i); DeliverWorkText(prev, Phrases.Items[i], true, PasteSentence); });
            p.EnableSearch(delegate(int i) { return Phrases.Items[i]; }, true, "문장 일부나 초성으로 찾기 (예: ㄱㅅ → 감사)");
            p.EnableFavorites(delegate { return PhraseUse.Top(Phrases.Items); }, PhraseUse.Pinned, delegate(int i) { PhraseUse.TogglePin(i); });
            p.Show(); p.Activate(); Native.SetForegroundWindow(p.Handle);
        }

        void OpenQuickMemo()
        {
            if (!FeatureSwitch.On("memo")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (!TryFocusWorkTool()) ShowWorkTool(new QuickMemoForm(DateTime.Today));
        }

        void OpenPhraseSearch()
        {
            if (!FeatureSwitch.On("phrases")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (TryFocusWorkTool()) return;
            IntPtr target = Native.GetForegroundWindow();
            ShowWorkTool(new PhraseSearchForm(Phrases, delegate(string text) { DeliverWorkText(target, text, true, PasteSentence); }));
        }

        void OpenPhraseSave()
        {
            if (!FeatureSwitch.On("phrases")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (TryFocusWorkTool()) return;
            IntPtr target = Native.GetForegroundWindow();
            readingWorkSelection = true;
            Typer.ReadSelection(delegate(string selection)
            {
                readingWorkSelection = false;
                if (quitting || IsDisposed) return;
                if (String.IsNullOrWhiteSpace(selection) || target != Native.GetForegroundWindow())
                { Toast.Show("문장으로 저장할 글을 먼저 블록으로 고른 뒤 단축키를 눌러 주세요."); return; }
                ShowWorkTool(new PhraseSaveForm(Phrases, selection, delegate(int slot) { FillPhraseGrid(); Toast.Show(Slots.Name(slot) + " 자리에 문장을 저장했어요."); }));
            });
        }

        void OpenSymbolBoard()
        {
            if (!FeatureSwitch.On("text")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            SymbolForm.Open();
        }

        void OpenTextTools()
        {
            if (!FeatureSwitch.On("text")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (TryFocusWorkTool()) return;
            IntPtr target = Native.GetForegroundWindow();
            readingWorkSelection = true;
            Typer.ReadSelection(delegate(string selection)
            {
                readingWorkSelection = false;
                if (quitting || IsDisposed) return;
                if (String.IsNullOrEmpty(selection) || target != Native.GetForegroundWindow())
                { Toast.Show("바꿀 글을 먼저 선택한 뒤 단축키를 눌러 주세요."); return; }
                ShowWorkTool(new TextPickerForm(selection, delegate(string text, bool paste) { DeliverWorkText(target, text, paste); }));
            });
        }

        // 검색에 쓰는 글: 보일 이름 + 파일 이름 (빈 자리는 빼요)
        static string RunSearchText(RunItem it)
        {
            if (it.Target.Trim().Length == 0) return "";
            string file = "";
            try { file = Path.GetFileNameWithoutExtension(it.Target.Trim().Trim('"').TrimEnd('\\')); } catch { }
            return RunBook.Display(it) + "\u0001" + file;
        }

        void OpenMorning()
        {
            if (!FeatureSwitch.On("run") || TryFocusWorkTool()) return;
            ShowWorkTool(new MorningForm(Runs, delegate(RunItem[] items)
            {
                foreach (RunItem item in items) RunBook.Run(item);
            }));
        }

        void OpenRunPicker()
        {
            if (!FeatureSwitch.On("run")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            PickerForm p = new PickerForm("빠른 실행", delegate(int i) { return RunBook.Display(Runs.Items[i]); }, delegate(int i) { RunBook.Run(Runs.Items[i]); });
            p.EnableSearch(delegate(int i) { return RunSearchText(Runs.Items[i]); });
            p.Show(); p.Activate(); Native.SetForegroundWindow(p.Handle);
        }

        void ToggleWindowTop()
        {
            if (!FeatureSwitch.On("windows")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            bool on;
            bool changed = WindowTools.ToggleTopmost(WindowTools.Target(), out on);
            string say = changed ? (on ? "현재 창을 항상 위에 표시해요." : "현재 창의 항상 위 표시를 해제했어요.") : "현재 창의 위치를 바꾸지 못했어요.";
            if (changed && on) Toast.Pinned(say); else Toast.Show(say);   // 효과 S: 켰을 때만 핀이 내려앉아요
        }

        void ToggleWindowDim()
        {
            if (!FeatureSwitch.On("windows")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            int percent;
            if (!int.TryParse(Store.Get("창불투명도", "75"), out percent)) percent = 75;
            bool on;
            Toast.Show(WindowTools.ToggleTranslucent(WindowTools.Target(), Math.Max(35, Math.Min(95, percent)), out on) ?
                (on ? "현재 창을 반투명하게 표시해요." : "현재 창의 투명도를 되돌렸어요.") : "현재 창의 투명도를 바꾸지 못했어요.");
        }

        void MoveWindowMonitor()
        {
            if (!FeatureSwitch.On("windows")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (Screen.AllScreens.Length < 2) { Toast.Show("연결된 모니터가 한 대예요."); return; }
            Toast.Show(WindowTools.MoveToNext(WindowTools.Target()) ? "다음 모니터로 옮겼어요." : "현재 창을 옮기지 못했어요.");
        }

        void SideBySideWindows()
        {
            if (!FeatureSwitch.On("windows")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            Toast.Show(WindowTools.SideBySide());
        }

        void OpenWindowLayouts()
        {
            if (!FeatureSwitch.On("windows")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            using (var w = new WindowLayoutForm()) w.ShowDialog();
        }

        // 단축키: 배치가 하나면 바로 되돌리고, 여럿이면 고르는 메뉴를 띄워요
        void QuickWindowLayout()
        {
            if (!FeatureSwitch.On("windows")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            var all = WindowLayouts.Load();
            if (all.Count == 0) { OpenWindowLayouts(); return; }
            int moved;
            if (all.Count == 1) { Toast.Show(WindowLayouts.Restore(all[0], out moved)); return; }
            var menu = new ContextMenuStrip { Font = Theme.Font(10f) };
            foreach (var l in all) { var one = l; menu.Items.Add(one.Name, null, delegate { int m2; Toast.Show(WindowLayouts.Restore(one, out m2)); }); }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("창 배치 저장·관리…", null, delegate { OpenWindowLayouts(); });
            menu.Closed += delegate { BeginInvoke((Action)menu.Dispose); };
            Native.SetForegroundWindow(Handle);
            menu.Show(Cursor.Position);
        }

        void StartCapture(CapMode mode, Action closed = null)
        {
            if (!FeatureSwitch.On("screen")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (mode == CapMode.Ocr || mode == CapMode.Document) OcrHybridUia.WarmUpAsync();
            Typer.WaitKeysUp();
            // 메뉴나 버튼이 사라질 틈을 조금 주고 화면을 찍음
            System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 150 };
            t.Tick += delegate
            {
                t.Stop(); t.Dispose();
                var shot = new CaptureForm(mode, CaptureForm.SourceForTest);
                if (closed != null) shot.FormClosed += delegate { closed(); };
                shot.Show();
            };
            t.Start();
        }

        // 세는 중에 한 번 더 부르면 취소
        void DelayCapture()
        {
            if (!FeatureSwitch.On("screen")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (!DelayShot.Toggle(delegate { new CaptureForm(CapMode.SaveCopy).Show(); })) Toast.Show("3초 뒤 찍기를 취소했어요.");
        }

        void SetKeepAwake(bool on)
        {
            if (!KeepAwake.Set(on)) { Toast.Show("화면 꺼짐 방지를 바꾸지 못했어요."); return; }
            tray.Text = on ? "척척 도우미 · 화면 꺼짐 방지 중" : "척척 도우미";
            Toast.Show(on ? "화면 꺼짐 방지를 켰어요.\n끄려면 트레이 '켜 두기'에서 한 번 더 눌러요." : "화면 꺼짐 방지를 껐어요.");
        }

        void ToggleHighlight()
        {
            if (!FeatureSwitch.On("highlight")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (highlight != null && !highlight.IsDisposed)
            {
                if (highlight.PassMode) highlight.SetPass(false);
                else highlight.Close();
                return;
            }
            highlight = new HighlightForm();
            highlight.FormClosed += delegate { highlight = null; };
            highlight.Show();
        }

        void MoneyToHangul()
        {
            IntPtr prev = Native.GetForegroundWindow();
            string s = Typer.GetSelection();
            long n;
            if (s != null && Money.TryParse(s, out n) && s.Trim().Length <= 40)
            {
                Typer.Paste(Money.MakeForInput(n));   // 고른 숫자가 바로 바뀜
                return;
            }
            // 고른 숫자가 없으면: 숫자를 넣는 작은 창을 띄워서 어디에 넣는지 분명히 보여 줌
            OpenMoneyInput(prev, null);
        }

        void OpenMoneyInput(IntPtr prev, string start)
        {
            if (!FeatureSwitch.On("format")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (start == null) { try { if (Clipboard.ContainsText()) { long c; string t = Clipboard.GetText(); if (t.Trim().Length <= 30 && Money.TryParse(t, out c)) start = c.ToString(); } } catch { } }
            MoneyInputForm f = new MoneyInputForm(start, delegate(string result, bool paste)
            {
                if (!paste) { try { Clipboard.SetDataObject(result, true, 3, 50); } catch { } Toast.Show("복사했어요. 붙일 곳에서 Ctrl+V 하세요.\n" + result); return; }
                if (prev != IntPtr.Zero) Native.SetForegroundWindow(prev);
                System.Windows.Forms.Timer t2 = new System.Windows.Forms.Timer { Interval = 150 };
                t2.Tick += delegate { t2.Stop(); t2.Dispose(); Typer.Paste(result); };
                t2.Start();
            });
            f.Show(); f.Activate(); try { Native.SetForegroundWindow(f.Handle); } catch { }
        }

        Form workTool;
        bool readingWorkSelection;
        bool TryFocusWorkTool()
        {
            if (workTool == null) return readingWorkSelection;
            workTool.Activate();
            return true;
        }

        void ShowWorkTool(Form form)
        {
            workTool = form;
            form.Disposed += delegate { workTool = null; };
            form.Show();
            form.Activate();
        }

        void OpenUnitConverter()
        {
            if (!FeatureSwitch.On("format")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (TryFocusWorkTool()) return;
            IntPtr target = Native.GetForegroundWindow();
            readingWorkSelection = true;
            Typer.ReadSelection(delegate(string selection)
            {
                readingWorkSelection = false;
                if (quitting || IsDisposed) return;
                string ignored;
                bool canReplace = target != IntPtr.Zero && Native.GetForegroundWindow() == target
                    && WorkCalculations.TryConvert(selection, WorkCalculations.SuggestConversion(selection), out ignored);
                ShowWorkTool(new UnitConverterForm(selection, canReplace,
                    delegate(string text, bool paste) { DeliverWorkText(target, text, paste); }));
            });
        }

        void OpenDateCalculator()
        {
            if (!FeatureSwitch.On("format")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (TryFocusWorkTool()) return;
            ShowWorkTool(new DateCalculatorForm(Store.GetBool("등록공휴일제외", true),
                delegate(string text, bool paste) { DeliverWorkText(IntPtr.Zero, text, false); }));
        }

        void OpenTemplateFiller()
        {
            if (!FeatureSwitch.On("format")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (TryFocusWorkTool()) return;
            IntPtr target = Native.GetForegroundWindow();
            ShowWorkTool(new TemplateFillForm(SafeDate(Store.Get("날짜모양", "yyyy. M. d.")), target != IntPtr.Zero,
                delegate(string text, bool paste) { DeliverWorkText(target, text, paste); }));
        }

        static void DeliverWorkText(IntPtr target, string text, bool paste, Action<string> put = null)
        {
            if (paste && target != IntPtr.Zero)
            {
                Native.SetForegroundWindow(target);
                System.Windows.Forms.Timer delay = new System.Windows.Forms.Timer { Interval = 130 };
                delay.Tick += delegate
                {
                    delay.Stop(); delay.Dispose();
                    if (Native.GetForegroundWindow() == target) (put ?? Typer.Paste)(text);
                    else if (Typer.Copy(text)) Toast.Show("원래 창을 찾지 못해 복사했어요. 붙일 곳에서 Ctrl+V를 누르세요.");
                };
                delay.Start();
            }
            else if (Typer.Copy(text)) Toast.Show("복사했어요.");
        }

        // ───── 매크로 ─────
        int macroSlot;   // 매크로 칸에서 고른 자리 (녹화 단축키도 이 자리에 녹화)
        ListView macroList;
        ListBox macroSteps;
        Label macroMovementNote;
        Button macroDeleteStep;
        TextBox macroName;
        RepeatPicker macroRepeat;
        NumericUpDown macroHours, macroMinutes, macroSeconds;
        TrackBar macroSpeed; Label macroSpeedLabel;
        bool macroLoading;

        void OpenMacroPicker()
        {
            if (!FeatureSwitch.On("macro")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            PickerForm p = new PickerForm("매크로 실행", delegate(int i) { return i < 10 ? MacroBook.Display(Macros.Items[i], i) : ""; },
                delegate(int i) { if (i < 10) PlayMacro(i); }, 1);
            p.Show(); p.Activate(); try { Native.SetForegroundWindow(p.Handle); } catch { }
        }

        bool CanRunMacroTrigger(int slot)
        {
            Macro m = Macros.Items[slot];
            return FeatureSwitch.On("macro") && !quitting && !editingMacro && !macroStarting && !macro.Recording &&
                (!macro.Playing || (macro.ActiveMacro == m && m.Mode == MacroRepeatMode.Toggle));
        }

        void RunMacroTrigger(int slot, MacroTriggers.Press press)
        {
            if (!CanRunMacroTrigger(slot)) return;
            PlayMacro(slot, press);
        }

        void ShowMouseCoordinates()
        {
            string text = MouseCoordinates(Cursor.Position);
            if (Typer.Copy(text)) Toast.Show("마우스 좌표를 복사했어요.\n" + text);
        }

        internal static string MouseCoordinates(Point point) { return "X=" + point.X + ", Y=" + point.Y; }

        void DuplicateMacro(int from)
        {
            Macro src = Macros.Items[from];
            if (src.Steps.Count == 0) { Toast.Show("빈 매크로는 복사할 게 없어요."); return; }
            int to = FirstEmptyMacro();
            if (to < 0) { Toast.Show("빈 자리가 없어요. 안 쓰는 매크로를 먼저 비워 주세요."); return; }
            if (!PlaceMacro(CloneMacro(src, ShownName(src, from) + " 복사"), MacroIcons.Index(from), to)) return;
            Toast.Show("M" + Slots.Nums[to] + " 자리에 복사했어요.");
        }

        static string ShownName(Macro m, int slot) { return m.Name.Trim().Length > 0 ? m.Name : "매크로 " + Slots.Nums[slot]; }

        // 단축키·마우스 버튼은 겹치지 않게 비워 둠
        static Macro CloneMacro(Macro src, string name)
        {
            return new Macro
            {
                Name = name,
                OldList = src.OldList, AppName = src.AppName, Mode = src.Mode, Repeat = src.Repeat, Speed = src.Speed, Gap = src.Gap, RepeatSeconds = src.RepeatSeconds, UntilMinute = src.UntilMinute, ControlSeparate = src.ControlSeparate,
                Steps = src.Steps.Select(x => x.Copy()).ToList()
            };
        }

        int FirstEmptyMacro()
        {
            for (int i = 0; i < Macros.Items.Length; i++) if (Macros.Items[i].Steps.Count == 0) return i;
            return -1;
        }

        // 이름을 바꾼 까닭: 회사PC v1.9.0 의 CheokPlus.dll 이 남아 있으면 'PutMacro' 를 못 찾아 스스로 빠져요(메뉴·안내 창이 두 번 생기지 않게). 예전 이름으로 되돌리지 마세요.
        bool PlaceMacro(Macro copy, int icon, int to)
        {
            if (!ReplaceMacro(to, copy)) return false;
            Store.Set("매크로아이콘." + to, icon.ToString());
            MacrosChanged();
            macroSlot = to; FillMacroList();
            return true;
        }

        void ClearMacro(int slot)
        {
            if (MacroBusy() || RecRing.Active) return;   // 녹화 준비·녹화·실행 중에는 그 자리를 비우지 않아요(끝날 때 되살아나거나 덮어써지지 않게)
            Macro gone = Macros.Items[slot];
            string[] cells = null;
            if (gone.Steps.Count > 0 && macroList != null && macroList.IsHandleCreated)
            {
                ListViewItem it = macroList.Items[slot]; cells = new string[it.SubItems.Count];
                for (int c = 0; c < cells.Length; c++) cells[c] = it.SubItems[c].Text;
            }
            if (!ReplaceMacro(slot, new Macro())) return;
            LastMacro.Forget(); MacrosChanged(); FillMacroList();
            if (gone.Steps.Count > 0) { RememberDeleted(gone, slot, ShownName(gone, slot)); DeleteFx.Play(macroList, slot, cells); }   // 효과 W
        }

        // ───── 효과 W: 방금 지운 매크로 하나를 되살리기 ─────
        Macro undoMacro; int undoSlot;
        Panel undoBar; Label undoText; Button undoButton;
        internal Panel UndoBar { get { return undoBar; } }   // 점검용
        void RememberDeleted(Macro gone, int slot, string name)
        {
            undoMacro = gone; undoSlot = slot;
            if (undoBar == null) return;
            undoText.Text = "‘" + name + "’ 매크로를 삭제했어요. 방금 지운 것만 되살릴 수 있어요.";
            undoBar.Visible = true;
        }
        void HideUndo() { undoMacro = null; if (undoBar != null) undoBar.Visible = false; }
        void RestoreMacro()
        {
            if (undoMacro == null || MacroBusy()) return;
            if (RecRing.Active) { Toast.Show("녹화 준비가 끝난 뒤에 되살려 주세요."); return; }
            int to = undoSlot;   // 예약·단축키가 자리 번호를 기억하므로 꼭 원래 자리로만 되살려요
            if (Macros.Items[to].Steps.Count != 0) { Toast.Show("원래 자리(M" + Slots.Nums[to] + ")에 다른 매크로가 있어요. 그 자리를 비운 뒤 [되살리기]를 눌러 주세요."); return; }
            Macro back = undoMacro;
            if (!ReplaceMacro(to, back)) return;
            MacrosChanged(); macroSlot = to; FillMacroList(); HideUndo();
            Toast.Show("‘" + ShownName(back, to) + "’ 매크로를 M" + Slots.Nums[to] + " 자리에 되살렸어요.");
        }

        bool ReplaceMacro(int slot, Macro next)
        {
            try { Macros.Replace(slot, next); return true; }
            catch (Exception e) { Store.Log("매크로 저장 실패: " + e.Message); Toast.Show("저장하지 못해서 아무것도 바꾸지 않았어요. 다시 시도해 주세요."); return false; }
        }

        // ───── 12/13 매크로 목록 오른쪽 클릭 ─────
        Macro copiedMacro;   // 척척이 켜져 있는 동안만 담아 둬요
        int copiedIcon;
        long clickUndoUid = -1;   // '단순 클릭으로 바꾸기'를 한 번 되돌릴 수 있게(바꾼 그 매크로에만)
        List<MacroStep> clickUndoSteps;
        string clickUndoAfter;

        static string StepsText(Macro m) { return string.Join("\n", m.Steps.Select(s => s.Save()).ToArray()); }

        bool MacroBusy()
        {
            if (!macro.Recording && !macro.Playing) return false;
            Toast.Show("녹화나 실행을 먼저 멈춰 주세요.");
            return true;
        }

        void CopyMacro()
        {
            Macro src = Macros.Items[macroSlot];
            if (src.Steps.Count == 0) { Toast.Show("빈 매크로는 복사할 게 없어요."); return; }
            copiedMacro = CloneMacro(src, ShownName(src, macroSlot));
            copiedIcon = MacroIcons.Index(macroSlot);
            Toast.Show("‘" + copiedMacro.Name + "’ 매크로를 복사했어요.\n목록에서 오른쪽 클릭 → '붙여넣기'를 누르면 「" + copiedMacro.Name + " (복사)」로 생겨요.");
        }

        // 고른 자리가 비어 있으면 거기에, 아니면 첫 빈 자리에
        void PasteMacro()
        {
            if (copiedMacro == null || MacroBusy()) return;
            int to = Macros.Items[macroSlot].Steps.Count == 0 ? macroSlot : FirstEmptyMacro();
            if (to < 0) { Toast.Show("빈 자리가 없어요. 안 쓰는 매크로를 먼저 지워 주세요."); return; }
            string name = copiedMacro.Name + " (복사)";
            if (!PlaceMacro(CloneMacro(copiedMacro, name), copiedIcon, to)) return;
            Toast.Show("M" + Slots.Nums[to] + " 자리에 「" + name + "」로 붙여넣었어요.");
        }

        void DeleteMacro()
        {
            if (MacroBusy()) return;
            int slot = macroSlot;
            if (SkinBox.Show((Form)settingsWindow ?? this, "‘" + ShownName(Macros.Items[slot], slot) + "’ 매크로를 지울까요?\n지운 뒤 바로 [되살리기]로 한 번 되돌릴 수 있어요.", "척척 도우미", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            ClearMacro(slot);
        }

        void MacroToClicks()
        {
            if (MacroBusy()) return;
            int slot = macroSlot;
            Macro m = Macros.Items[slot];
            List<int> pairs = ClickMerge.Find(m.Steps);
            if (pairs.Count == 0) { Toast.Show("바꿀 수 있는 누름·뗌 짝이 없어요. " + ClickMerge.Skip); return; }
            if (SkinBox.Show((Form)settingsWindow ?? this, ClickMerge.Ask(pairs.Count), "척척 도우미", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            List<MacroStep> before = m.Steps.Select(s => s.Copy()).ToList();
            if (!SaveClickSteps(slot, ClickMerge.Apply(m.Steps, pairs))) return;
            clickUndoUid = Macros.Items[slot].Uid; clickUndoSteps = before; clickUndoAfter = StepsText(Macros.Items[slot]);
            Toast.Show("클릭 " + pairs.Count + "개로 바꿨어요. 되돌리려면 목록에서 오른쪽 클릭 → '클릭 바꾸기 되돌리기'.");
        }

        bool SaveClickSteps(int slot, List<MacroStep> steps)
        {
            try { Macros.SaveEditedSteps(slot, steps); }
            catch (Exception e) { Store.Log("클릭 바꾸기 저장 실패: " + e.Message); Toast.Show("저장하지 못했어요. 다시 시도해 주세요."); return false; }
            MacrosChanged(); ShowMacro(); UpdateMacroRow(slot);
            return true;
        }

        // 바꾼 뒤에 동작이 또 달라졌으면(편집·녹화) 덮어쓰지 않아요
        bool CanUndoClicks(int slot) { return clickUndoUid == Macros.Items[slot].Uid && clickUndoSteps != null && StepsText(Macros.Items[slot]) == clickUndoAfter; }

        void UndoClicks()
        {
            if (MacroBusy() || !CanUndoClicks(macroSlot)) return;
            if (!SaveClickSteps(macroSlot, clickUndoSteps)) return;
            clickUndoSteps = null;
            Toast.Show("누름·뗌으로 되돌렸어요.");
        }

        // 설정을 켜고 [저장]했을 때: 이미 만든 매크로도 합칠지 한 번 물어봐요
        void OfferLeftClicks()
        {
            if (MacroBusy()) return;
            int slots = 0, pairs = 0;
            foreach (Macro m in Macros.Items) { int n = ClickMerge.Left(m.Steps).Count; if (n > 0) { slots++; pairs += n; } }
            if (pairs == 0) return;
            if (SkinBox.Show((Form)settingsWindow ?? this, "이미 만든 매크로 " + slots + "개에 왼쪽 누름·뗌이 " + pairs + "쌍 있어요.\n이것도 '클릭' 한 줄로 바꿀까요?\n" + ClickMerge.Skip + " 바꾸기 전 동작은 '매크로' 폴더에 따로 남겨요.",
                "척척 도우미", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            int done = MergeSavedLeftClicks();
            Toast.Show("매크로 " + done + "개를 클릭 한 줄로 바꿨어요.");
        }

        // 바꾼 매크로 수. 저장하면서 원래 파일은 매크로\backup_날짜 에 남아요
        int MergeSavedLeftClicks()
        {
            int done = 0;
            for (int i = 0; i < Macros.Items.Length; i++)
            {
                List<int> pairs = ClickMerge.Left(Macros.Items[i].Steps);
                if (pairs.Count > 0 && SaveClickSteps(i, ClickMerge.Apply(Macros.Items[i].Steps, pairs))) done++;
            }
            return done;
        }

        ContextMenuStrip BuildMacroMenu()
        {
            var menu = new ContextMenuStrip { Font = Theme.Font(10f) };
            Func<string, Action, string, ToolStripMenuItem> add = delegate(string text, Action click, string tip)
            {
                var item = new ToolStripMenuItem(text, null, delegate { click(); }) { ToolTipText = tip };
                menu.Items.Add(item);
                return item;
            };
            add("수정", EditMacro, "이 매크로의 동작·단축키를 고쳐요('매크로 편집' 창).");
            var del = add("삭제", DeleteMacro, "이 자리 매크로를 통째로 지워요. 먼저 한 번 물어봐요.");
            var copy = add("복사", CopyMacro, "이 매크로를 담아 둬요. 그다음 '붙여넣기'로 빈 자리에 만들어요.");
            var paste = add("붙여넣기", PasteMacro, "담아 둔 매크로를 「이름 (복사)」로 만들어요. 고른 자리가 비었으면 거기에, 아니면 첫 빈 자리에 넣어요.");
            menu.Items.Add(new ToolStripSeparator());
            var click1 = add("단순 클릭으로 바꾸기", MacroToClicks, "'버튼 누름 + 뗌'으로 녹화된 것을 모두 '클릭' 하나로 합쳐요. " + ClickMerge.Skip);
            var back = add("클릭 바꾸기 되돌리기", UndoClicks, "방금 '단순 클릭으로 바꾸기'를 취소해요.");
            menu.Items.Add(new ToolStripSeparator());
            add("매크로 복제", delegate { DuplicateMacro(macroSlot); }, "바로 빈 자리에 똑같이 만들어요.");
            menu.Items.Add(new ToolStripSeparator());
            add(PlanMenuText, delegate { OpenPlanForm(macroSlot); }, "고른 매크로를 몇 분 뒤에 시작하고, 몇 분 뒤에 저절로 멈추게 해요.");
            add(OldMacroMenuText, delegate { OpenOldMacros(); }, "예전 척척 폴더(data_share)에 저장한 매크로를 빈 자리로 가져와요.");
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e)
            {
                if (macroList.IsHandleCreated && macroList.SelectedIndices.Count == 0) { e.Cancel = true; return; }   // 빈 곳에서는 안 띄움
                Macro m = Macros.Items[macroSlot];
                del.Enabled = m.Steps.Count > 0 || m.Name.Length > 0;
                copy.Enabled = m.Steps.Count > 0;
                paste.Enabled = copiedMacro != null;
                click1.Enabled = ClickMerge.Find(m.Steps).Count > 0;
                back.Enabled = CanUndoClicks(macroSlot);
            };
            return menu;
        }

        void PlayMacro(int i, MacroTriggers.Press press = null)
        {
            if (!FeatureSwitch.On("macro")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (macroStarting) return;   // 시작 준비 중(무한 반복 안내창이 떠 있는 동안)에 또 누른 건 무시
            Macro m = Macros.Items[i];
            if (!Store.GetBool("매크로단계실행", false) && press == null && m.PlaybackCount(false) == 0 && m.Mode != MacroRepeatMode.Duration && m.Mode != MacroRepeatMode.Until && !macro.Playing && !Store.GetBool("무한반복안내본", false))
            {
                Store.SetBool("무한반복안내본", true);
                macroStarting = true;
                try { SkinBox.Show("이 매크로는 멈출 때까지 계속 되풀이해요.\n멈추려면 Esc 또는 " + Hotkeys.Show(Hotkeys.ById("macro_stop")) + " 를 누르세요.", "척척 도우미"); }
                finally { macroStarting = false; }
                if (Macros.Items[i] != m || quitting) return;   // 안내창이 떠 있는 동안 매크로가 바뀌었으면 시작하지 않음
            }
            string shown = LastMacro.Shown(m, i);
            // 직접 돌린 것이 실제로 시작된 때만 '한 번 더'로 기억(목록·▶·개별 단축키·마우스 버튼 모두 · 누르고 있는 동안 도는 실행·빈 매크로·멈춤 요청은 빼요)
            bool remember = LastMacro.Remembers(m, press != null, Store.GetBool("매크로단계실행", false));
            macro.Play(m, m.Name.Trim().Length > 0 ? m.Name : "매크로 " + Slots.Nums[i], this, press,
                delegate { return macroTriggers.PhysicalModifiers != 0; }, default(IntPtr),
                remember ? (Action)delegate { LastMacro.Remember(m, i, shown); } : null);
        }
        bool macroStarting;

        void EditMacro()
        {
            if (macro.Recording || macro.Playing) { Toast.Show("녹화나 실행을 먼저 멈춰 주세요."); return; }
            int slot = macroSlot;
            Macro current = Macros.Items[slot];
            var original = current.Steps.Select(step => step.Save()).ToArray();
            editingMacro = true;
            try
            {
                using (var editor = new MacroEditForm(current, slot))
                {
                    editor.ChangeShortcut = delegate(HotkeyDef d) { ChangeKey(d, editor); };
                    editor.Draft.Reverted = delegate { RegisterAll(); };
                    while (editor.ShowDialog((Form)settingsWindow ?? this) == DialogResult.OK)
                    {
                        if (macro.Recording || macro.Playing || Macros.Items[slot] != current ||
                            !original.SequenceEqual(current.Steps.Select(step => step.Save())))
                        {
                            Toast.Show("매크로 상태가 바뀌었어요. 편집 창을 다시 열어 주세요.");
                            return;
                        }
                        string hotkey = editor.TriggerKey.Text.Trim();
                        uint mods; Keys key;
                        if (hotkey.Length > 0 && !MacroTriggers.ParseKey(hotkey, out mods, out key))
                        {
                            Toast.Show("단축키를 확인해 주세요. 예: Ctrl+Alt+K. 기존 단축키와 Esc는 쓸 수 없어요.");
                            continue;
                        }
                        try
                        {
                            if (current.HasRemovedMovement || !original.SequenceEqual(editor.Steps.Select(step => step.Save())))
                                Macros.SaveEditedSteps(slot, editor.Steps);
                        }
                        catch (Exception e)
                        {
                            Store.Log("매크로 편집 저장 실패: " + e.Message);
                            Toast.Show("저장하지 못했어요. 다시 시도해 주세요.");
                            continue;
                        }
                        string ranAs = LastMacro.Conditions(current);
                        current.Hotkey = hotkey;
                        current.MouseButton = editor.MouseButton.SelectedIndex;
                        editor.Repeats.Apply(current);
                        editor.ControlUi.Apply(current);
                        current.AppName = editor.AppName.Text.Trim();
                        LastMacro.ForgetIfChanged(current, ranAs);   // 반복 방식·대상 앱이 바뀌면 '한 번 더' 기억은 비워요
                        Store.Set("매크로아이콘." + slot, editor.IconPick.SelectedIndex.ToString());
                        Macros.SaveMeta();
                        editor.Draft.Keep();
                        MacrosChanged();
                        ShowMacro();
                        UpdateMacroRow(slot);
                        Toast.Show("매크로를 저장했어요.");
                        return;
                    }
                }
            }
            finally { editingMacro = false; }
        }

        // 저장한 매크로의 클릭 자리 보기(20초 · 다시 누르면 닫기 · 실행·녹화를 시작하면 닫힘)
        ClickDots.Overlay clickView;
        System.Windows.Forms.Timer clickViewTimer;
        // 창·타이머를 함께 정리하는 한 길(다시 누름·20초·그리기 오류·종료)
        void CloseClickView()
        {
            if (clickViewTimer != null) clickViewTimer.Stop();
            ClickDots.Overlay v = clickView; clickView = null;
            if (v != null && !v.IsDisposed) { try { v.Close(); v.Dispose(); } catch { } }
        }
        void ShowClickDots(int slot)
        {
            if (clickView != null && !clickView.IsDisposed) { CloseClickView(); return; }
            if (macro.Recording || macro.Playing) return;
            List<ClickDots.Dot> list;
            try { list = ClickDots.FromSteps(Macros.Items[slot].Steps, MultiMon.ScaleAt); }
            catch (Exception e) { Store.Log("클릭 위치 계산 " + e.Message); CloseClickView(); Toast.Show("클릭 자리를 그리지 못했어요."); return; }
            if (list.Count == 0) { Toast.Show("이 매크로에는 정해진 자리를 누르는 동작이 없어요."); return; }
            ClickDots.CloseAll();
            CloseClickView();
            var view = new ClickDots.Overlay();
            view.Disposed += delegate { if (clickView == view) { clickView = null; if (clickViewTimer != null) clickViewTimer.Stop(); } };   // 실행 시작(CloseAll)·종료로 닫혀도 타이머 같이 멈춤
            clickView = view;
            try { view.SetDots(list); }
            catch (Exception e) { Store.Log("클릭 위치 보기 " + e.Message); CloseClickView(); Toast.Show("클릭 자리를 그리지 못했어요."); return; }
            if (clickViewTimer == null)
            {
                clickViewTimer = new System.Windows.Forms.Timer { Interval = 20000 };
                clickViewTimer.Tick += delegate { CloseClickView(); };
            }
            clickViewTimer.Stop(); clickViewTimer.Start();
            Toast.Show("클릭 자리 " + list.Count + "곳을 20초 보여 줘요. 번호 = 동작 번호예요.");
        }

        void ToggleMacroRecord() { ToggleMacroRecord(false); }
        void ToggleMacroRecord(bool here)
        {
            if (!FeatureSwitch.On("macro")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (macro.Playing || editingMacro) return;
            if (macro.Recording) { macro.StopRecording(false); return; }
            if (RecRing.Active) { RecRing.Cancel(); Toast.Show("녹화 준비를 취소했어요."); return; }   // 효과 A: 링이 도는 동안 한 번 더 누르면 취소
            int slot = macroSlot;
            if (!here && Macros.Items[slot].Steps.Count > 0)
            {
                // 단축키로 녹화할 때는 이미 있는 매크로를 덮지 않게 빈 자리를 찾음
                int empty = Enumerable.Range(0, 10).FirstOrDefault(i => Macros.Items[i].Steps.Count == 0);
                if (Macros.Items[empty].Steps.Count == 0) slot = empty;
                else { Toast.Show("빈 매크로 자리가 없어요. '매크로' 칸에서 하나를 비우거나 자리를 골라 녹화해 주세요."); return; }
            }
            Typer.WaitKeysUp();
            if (Visible && WindowState != FormWindowState.Minimized) WindowState = FormWindowState.Minimized;
            Action<List<MacroStep>> recorded = delegate(List<MacroStep> steps)
            {
                if (steps.Count == 0) { Toast.Show("녹화된 동작이 없어서 그대로 뒀어요."); return; }
                if (Store.GetBool(ClickMerge.SettingKey, false)) steps = ClickMerge.Apply(steps, ClickMerge.Left(steps));
                Macro m = Macros.Items[slot];
                m.Steps = steps;
                m.HasRemovedMovement = false;
                if (m.Name.Trim().Length == 0) m.Name = "매크로 " + Slots.Nums[slot];
                Macros.SaveSteps(slot); Macros.SaveMeta();
                LastMacro.Forget();   // 다시 녹화하면 '한 번 더' 기억은 비워요
                MacrosChanged();
                FillMacroList();
                Toast.Show("'" + m.Name + "'에 동작 " + steps.Count + "개를 녹화했어요.\n" + Hotkeys.Show(Hotkeys.ById("macro_pick")) + " → " + Slots.Nums[slot] + " 을 누르면 실행돼요.");
            };
            // 효과 A(설정 › 움직임 › 녹화 시작 링): 켜져 있으면 커서 둘레 링이 닫힌 뒤에 녹화를 시작해요. 꺼져 있으면 예전처럼 바로 시작.
            if (!RecRing.Start(delegate
            {
                // 링이 도는 사이 매크로가 돌기 시작했거나 편집창이 열렸으면 그 위에서 녹화하지 않고 알려요
                if (macro.Playing || macro.Recording || editingMacro) { Toast.Show("다른 매크로 작업이 시작돼서 녹화를 시작하지 않았어요."); return; }
                macro.StartRecording(recorded);
            }, delegate { return macro.RecordingDot; }))
                macro.StartRecording(recorded);
        }

        TabPage MacroPage()
        {
            TabPage p = Page("매크로");
            macroList = new ListView { Dock = DockStyle.Left, Width = 350, View = View.Details, FullRowSelect = true, MultiSelect = false, HideSelection = false, Font = Theme.Font(10f), HeaderStyle = ColumnHeaderStyle.Nonclickable };
            macroList.Columns.Add("자리", 50); macroList.Columns.Add("이름", 110); macroList.Columns.Add("동작", 50); macroList.Columns.Add("반복", 64); macroList.Columns.Add("예약", 62);
            macroList.SelectedIndexChanged += delegate { if (macroList.SelectedIndices.Count > 0) { macroSlot = macroList.SelectedIndices[0]; ShowMacro(); } };

            Panel right = new Panel { Dock = DockStyle.Fill, Padding = new Padding(16, 0, 0, 0) };
            TableLayoutPanel form = new TableLayoutPanel { Dock = DockStyle.Top, Height = 216, ColumnCount = 2, RowCount = 5 };
            form.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150)); form.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            macroName = new TextBox { Width = 260 };
            macroRepeat = new RepeatPicker();
            tips.SetToolTip(macroRepeat.Kind, "▶ 실행이나 단축키로 돌릴 때 몇 번, 언제까지 되풀이할지 골라요. 고르면 바로 저장돼요.");
            // 12/7 ⑫ 빠르기 슬라이더: 왼쪽 = 느리게(기다림 길게) · 오른쪽 = 빠르게 · 매크로마다 저장 · 그림/글자 찾는 한도 시간은 안 바뀜
            macroSpeed = new TrackBar { Minimum = 0, Maximum = MacroSpeed.Values.Length - 1, TickFrequency = 1, LargeChange = 1, Width = 180, Height = 36, Value = 2, AccessibleName = "매크로 빠르기" };
            macroSpeedLabel = new Label { AutoSize = true, ForeColor = Theme.Sub, Font = Theme.Font(9f), Padding = new Padding(4, 8, 0, 0) };
            macroSpeed.ValueChanged += delegate { macroSpeedLabel.Text = MacroSpeed.Labels[macroSpeed.Value]; };
            tips.SetToolTip(macroSpeed, "왼쪽으로 밀면 동작 사이를 더 오래 기다려요(느린 PC·화면이 늦게 뜨는 곳에 좋아요). 오른쪽으로 밀면 더 빨리 해요. '그림·글자 찾기'의 기다리는 한도 시간은 바뀌지 않아요. 이 매크로에만 저장돼요.");
            FlowLayoutPanel gapFields = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            macroHours = new NumericUpDown { Maximum = 595, Width = 46, AccessibleName = "쉬는 시간 (시간)" };
            macroMinutes = new NumericUpDown { Maximum = 59, Width = 40, AccessibleName = "쉬는 시간 (분)" };
            macroSeconds = new NumericUpDown { Maximum = 59.999m, DecimalPlaces = 3, Width = 62, AccessibleName = "쉬는 시간 (초)" };
            gapFields.Controls.AddRange(new Control[] {
                macroHours, new Label { Text = "시간", AutoSize = true, Margin = new Padding(0, 7, 4, 0) },
                macroMinutes, new Label { Text = "분", AutoSize = true, Margin = new Padding(0, 7, 4, 0) },
                macroSeconds, new Label { Text = "초", AutoSize = true, Margin = new Padding(0, 7, 0, 0) }
            });
            int rowNo = 0;
            Action<string, Control, string> row = delegate(string label, Control c, string tip)
            {
                form.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
                form.Controls.Add(new Label { Text = label, Font = Theme.Bold(10f), Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft }, 0, rowNo);
                FlowLayoutPanel f = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };
                f.Controls.Add(c);
                if (tip != null) f.Controls.Add(new Label { Text = tip, AutoSize = true, ForeColor = Theme.Sub, Font = Theme.Font(9f), Padding = new Padding(4, 6, 0, 0) });
                form.Controls.Add(f, 1, rowNo);
                rowNo++;
            };
            row("이름", macroName, null);
            row("반복", macroRepeat, null);
            // 12/9 방식마다 쓰는 법·멈추는 법 한 줄
            form.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
            macroRepeat.Hint.Dock = DockStyle.Fill; macroRepeat.Hint.ForeColor = Theme.Sub; macroRepeat.Hint.Font = Theme.Font(9f);
            form.Controls.Add(macroRepeat.Hint, 1, rowNo);
            rowNo++;
            row("빠르기", macroSpeed, null);
            ((FlowLayoutPanel)macroSpeed.Parent).Controls.Add(macroSpeedLabel);
            row("반복 사이 쉬기", gapFields, null);
            EventHandler save = delegate
            {
                if (macroLoading) return;
                Macro m = Macros.Items[macroSlot];
                string ranAs = LastMacro.Conditions(m);
                m.Name = macroName.Text; macroRepeat.Apply(m); m.Gap = (int)((macroHours.Value * 3600 + macroMinutes.Value * 60 + macroSeconds.Value) * 1000);
                m.Speed = MacroSpeed.Values[macroSpeed.Value];
                LastMacro.ForgetIfChanged(m, ranAs);   // 반복 횟수·빠르기·쉬는 시간이 바뀌면 '한 번 더' 기억은 비워요
                Macros.SaveMeta(); UpdateMacroRow(macroSlot);
            };
            // 효과 T: 새 이름을 확정(Enter · 다른 칸으로 넘어감)하면 이름 칸 테두리가 양쪽으로 접혀요 · 이름은 글자를 칠 때마다 이미 저장돼 있어요
            string nameAtFocus = null;
            macroName.Enter += delegate { nameAtFocus = macroName.Text; };
            Action confirmName = delegate
            {
                if (macroLoading || nameAtFocus == null || macroName.Text == nameAtFocus || macroName.Text.Trim().Length == 0) return;
                nameAtFocus = macroName.Text; NameFoldFx.Play(macroName);
            };
            macroName.TextChanged += delegate { if (macroLoading && nameAtFocus != null) nameAtFocus = macroName.Text; };   // 다른 매크로를 불러오느라 바뀐 글자는 '고친 이름'이 아니에요
            macroName.Leave += delegate { confirmName(); nameAtFocus = null; };
            macroName.KeyDown += delegate(object s, KeyEventArgs ke) { if (ke.KeyCode == Keys.Enter) confirmName(); };
            macroName.TextChanged += save; macroRepeat.Changed += save; macroSpeed.ValueChanged += save; macroHours.ValueChanged += save; macroMinutes.ValueChanged += save; macroSeconds.ValueChanged += save;

            FlowLayoutPanel btns = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = true, Padding = new Padding(0, 4, 0, 7) };
            Button rec = Ui.MainButton("이 자리에 녹화", new Rectangle(0, 0, 156, 38));
            Button play = Ui.SubButton("▶ 실행", new Rectangle(0, 0, 84, 38));
            Button delStep = Ui.SubButton("고른 동작 지우기", new Rectangle(0, 0, 158, 38));
            Button clear = Ui.SubButton("매크로 비우기", new Rectangle(0, 0, 136, 38));
            Button dup = Ui.SubButton("매크로 복제", new Rectangle(0, 0, 136, 38));
            dup.Click += delegate { DuplicateMacro(macroSlot); };
            tips.SetToolTip(dup, "조금만 다른 매크로를 만들 때 써요. 고른 매크로를 통째로 빈 자리에 똑같이 만들어요(목록에서 오른쪽 클릭해도 돼요). 단축키·마우스 버튼은 겹치지 않게 비워 둬요.");
            Button later = Ui.SubButton("몇 분 뒤 실행", new Rectangle(0, 0, 146, 38));
            later.Click += delegate { OpenPlanForm(macroSlot); };
            tips.SetToolTip(later, "고른 매크로를 몇 분 뒤에 시작하고, 몇 분 뒤에 저절로 멈추게 해요. 끝나면 쉬었다가 다시 실행할 수도 있어요.");
            Button old = Ui.SubButton("예전 매크로 불러오기", new Rectangle(0, 0, 196, 38));
            old.Click += delegate { OpenOldMacros(); };
            tips.SetToolTip(old, "예전 척척 폴더(data_share)에 저장한 매크로를 빈 자리로 가져와요. 예전 파일은 바꾸지 않아요.");
            var listMenu = BuildMacroMenu();
            macroList.ContextMenuStrip = listMenu;
            macroList.Disposed += delegate { listMenu.Dispose(); };
            rec.Click += delegate
            {
                if (Macros.Items[macroSlot].Steps.Count > 0 &&
                    SkinBox.Show(this, "이 자리에 있던 매크로를 새로 녹화한 걸로 바꿀까요?", "척척 도우미", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                ToggleMacroRecord(true);
            };
            play.Click += delegate { WindowState = FormWindowState.Minimized; PlayMacro(macroSlot); };
            macroDeleteStep = delStep;
            delStep.Click += delegate
            {
                Macro m = Macros.Items[macroSlot];
                List<int> idx = macroSteps.SelectedIndices.Cast<int>().OrderByDescending(x => x).ToList();
                foreach (int i in idx) if (i < m.Steps.Count) m.Steps.RemoveAt(i);
                Macros.SaveSteps(macroSlot); MacrosChanged(); ShowMacro(); UpdateMacroRow(macroSlot);
            };
            clear.Click += delegate
            {
                if (SkinBox.Show((Form)settingsWindow ?? this, "이 매크로를 비울까요?", "척척 도우미", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
                ClearMacro(macroSlot);
            };
            HelpTable.Bind(rec, tips, delegate { return "누르면 창이 내려가고 녹화가 시작돼요. 끝낼 땐 화면 위 작은 알약의 '녹화 끝' 또는 " + Hotkeys.Show(Hotkeys.ById("macro_rec")); });
            HelpTable.Bind(play, tips, delegate { return "멈추려면 Esc 또는 " + Hotkeys.Show(Hotkeys.ById("macro_stop")); });
            rec.Tag = SettingsForm.MainScreenAction;
            play.Tag = SettingsForm.MainScreenAction;
            Button edit = Ui.SubButton("매크로 편집", new Rectangle(0, 0, 156, 38));
            edit.Click += delegate { EditMacro(); };
            Button where = Ui.SubButton("클릭 위치 보기", new Rectangle(0, 0, 146, 38));
            where.Click += delegate { ShowClickDots(macroSlot); };
            HelpTable.Bind(where, tips, delegate { return "이 매크로가 누르는 자리를 번호 점으로 20초 보여 줘요(번호 = 아래 동작 번호).\n파랑 동그라미 왼쪽 · 주황 네모 오른쪽 · 겹 테두리 두 번 클릭. 한 번 더 누르면 닫혀요."; });
            btns.Controls.AddRange(new Control[] { rec, play, delStep, clear, dup, edit, where, later, old });

            Label stepsHead = new Label { Text = "녹화된 동작 · 왼쪽 매크로를 오른쪽 클릭하면 수정·삭제·복사·붙여넣기", Dock = DockStyle.Top, Height = 26, Font = Theme.Bold(9.5f), ForeColor = Theme.Sub };
            macroSteps = new ListBox { Dock = DockStyle.Fill, SelectionMode = SelectionMode.MultiExtended, Font = Theme.Font(9.5f), IntegralHeight = false };
            macroMovementNote = new Label { Text = Macro.MovementNote, Dock = DockStyle.Top, Height = 25, ForeColor = Theme.Sub };
            right.Controls.Add(macroSteps); right.Controls.Add(stepsHead); right.Controls.Add(btns); right.Controls.Add(form); right.Controls.Add(macroMovementNote);

            FillMacroList();
            p.Controls.Add(right);
            p.Controls.Add(macroList);
            macroScheduleStatus = new Label { Dock = DockStyle.Top, Height = 25, ForeColor = Theme.Sub,
                Font = Theme.Font(9.5f), Text = ScheduleLine() };
            p.Controls.Add(macroScheduleStatus);
            undoBar = new Panel { Dock = DockStyle.Bottom, Height = 46, Visible = false, BackColor = Theme.AccentSoft, Padding = new Padding(12, 6, 8, 6) };
            undoButton = Ui.MainButton("되살리기", new Rectangle(0, 0, 110, 32)); undoButton.Dock = DockStyle.Right; undoButton.Click += delegate { RestoreMacro(); };
            undoText = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Ink, Font = Theme.Font(10f), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
            undoBar.Controls.Add(undoText); undoBar.Controls.Add(undoButton);
            tips.SetToolTip(undoButton, "방금 지운 매크로를 원래 자리로 되돌려요(그 자리가 비어 있어야 해요). 다른 걸 지우면 앞에 지운 건 되살릴 수 없어요.");
            p.Controls.Add(undoBar);
            p.Controls.Add(Hint("녹화: {macro_rec}  ·  실행 판: {macro_pick}  ·  멈춤: Esc 또는 {macro_stop}.  친 키와 왼쪽·오른쪽·가운데 클릭을 기억해 다시 해 줘요(마우스 이동·휠은 안 담겨요).",
                new Label { Dock = DockStyle.Top, Height = 40, ForeColor = Theme.Sub, Font = Theme.Font(9.5f) }));
            return p;
        }

        void FillMacroList()
        {
            if (macroList == null) return;
            macroList.Items.Clear();
            for (int i = 0; i < 10; i++)
            {
                Macro m = Macros.Items[i];
                macroList.Items.Add(new ListViewItem(new string[] { "M" + Slots.Nums[i], m.Steps.Count == 0 ? "(비어 있음)" : MacroIcons.Prefix(i) + m.Name, m.Steps.Count.ToString(), m.RepeatLabel, ScheduleCell(i) }));
            }
            macroList.Items[macroSlot].Selected = true;
            ShowMacro();
        }

        void UpdateMacroRow(int i)
        {
            if (macroList == null) return;
            Macro m = Macros.Items[i];
            ListViewItem it = macroList.Items[i];
            it.SubItems[1].Text = m.Steps.Count == 0 ? "(비어 있음)" : m.Name;
            it.SubItems[2].Text = m.Steps.Count.ToString();
            it.SubItems[3].Text = m.RepeatLabel;
        }

        void ShowMacro()
        {
            if (macroSteps == null) return;
            macroLoading = true;
            Macro m = Macros.Items[macroSlot];
            macroMovementNote.Visible = m.HasRemovedMovement;
            macroDeleteStep.Enabled = !m.HasRemovedMovement;
            macroName.Text = m.Name;
            macroRepeat.LoadFrom(m);
            macroSpeed.Value = MacroSpeed.StopOf(m.Speed);
            macroSpeedLabel.Text = MacroSpeed.Labels[macroSpeed.Value];
            int gap = Math.Max(0, Math.Min(2145599999, m.Gap));
            macroHours.Value = gap / 3600000;
            macroMinutes.Value = gap / 60000 % 60;
            macroSeconds.Value = gap % 60000 / 1000m;
            macroSteps.BeginUpdate();
            macroSteps.Items.Clear();
            for (int i = 0; i < m.Steps.Count; i++) macroSteps.Items.Add((i + 1) + ".  " + m.Steps[i].Describe());
            if (m.Steps.Count == 0) macroSteps.Items.Add("아직 녹화한 동작이 없어요. 위의 '● 이 자리에 녹화'를 눌러 보세요.");
            macroSteps.EndUpdate();
            macroLoading = false;
        }

        // ───── 알리미 ─────
        MacroConditionScheduler conditional;
        readonly HashSet<string> loadedFeatures = new HashSet<string>();
        void LoadEnabledBooks()
        {
            if (FeatureSwitch.On("phrases") && loadedFeatures.Add("phrases")) Phrases.Load();
            if (FeatureSwitch.On("run") && loadedFeatures.Add("run")) Runs.Load();
            if (FeatureSwitch.On("alarms") && loadedFeatures.Add("alarms")) Alarms.Load();
            if (FeatureSwitch.On("macro") && loadedFeatures.Add("macro")) Macros.Load();
        }
        void RefreshConditional()
        {
            if (conditional != null) { conditional.Dispose(); conditional = null; }
            if (!quitting && FeatureSwitch.On("macro") && Store.GetBool("매크로조건사용", false))
                conditional = new MacroConditionScheduler(RunConditional);
            RefreshAutoPress();
        }

        // ───── 🎯 조건 자동 누르기 (AutoPress.cs) ─────
        bool autoPressWired;
        AutoPressForm autoPressForm;
        void RefreshAutoPress()
        {
            if (!autoPressWired)
            {
                autoPressWired = true;
                AutoPress.Busy = delegate { return macro.Playing || macro.Recording || editingMacro; };
                AutoPress.RunMacro = RunAutoPressMacro;
                AutoPress.Notify = delegate(string text) { if (!quitting && IsHandleCreated) BeginInvoke((Action)delegate { Toast.Show(text); }); };
                AutoPress.Changed = delegate { if (!quitting && IsHandleCreated) BeginInvoke((Action)delegate { RefreshAutoPress(); if (autoPressForm != null && !autoPressForm.IsDisposed) autoPressForm.Fill(); }); };
                AutoPress.ShowSpot = delegate(Rectangle r) { if (!quitting && IsHandleCreated) BeginInvoke((Action)delegate { try { AutoPressSpot.Flash(r); } catch { } }); };
            }
            AutoPress.Apply(!quitting && FeatureSwitch.On("macro"));
        }

        // 누른 뒤 매크로: '조건 맞으면 자동 실행'과 같은 길(그 창이 맨 앞일 때만 · 다른 매크로가 돌면 건너뜀)
        string RunAutoPressMacro(int slot, IntPtr target)
        {
            if (!IsHandleCreated) return "척척 창이 준비되지 않았어요";
            try
            {
                return (string)Invoke((Func<string>)delegate
                {
                    if (quitting || editingMacro || macro.Recording || macro.Playing) return "다른 매크로가 도는 중이에요";
                    if (!FeatureSwitch.On("macro")) return "매크로 기능이 꺼져 있어요";
                    if (Native.GetForegroundWindow() != target) return "그 창이 맨 앞에 있지 않아요";
                    Macro m = Macros.Items[slot];
                    if (m.Steps.Count == 0) return "M" + Slots.Nums[slot] + " 자리에 녹화한 동작이 없어요";
                    macro.Play(m, m.Name.Trim().Length > 0 ? m.Name : "매크로 " + Slots.Nums[slot], this, automaticTarget: target);
                    return null;
                });
            }
            catch (Exception e) { return e.Message; }
        }

        // ⛔ 비상 중지: 트레이 메뉴 · '매크로 멈춤' 단축키(Ctrl+Alt+F10) · 목록 창의 '모두 멈춤'
        void StopAutoPress()
        {
            int n = AutoPress.StopAll("⛔ 비상 중지로 껐어요");
            if (n > 0) Toast.Show("조건 자동 누르기 " + n + "개를 모두 껐어요. 다시 쓰려면 목록에서 켜 주세요.");
        }

        void OpenAutoPress()
        {
            if (!FeatureSwitch.On("macro")) { Toast.Show("조건 자동 누르기는 매크로 기능 안에 있어요. 설정 → 기능 켜고 끄기에서 매크로를 켜 주세요."); return; }
            if (autoPressForm != null && !autoPressForm.IsDisposed) { autoPressForm.Activate(); return; }
            autoPressForm = new AutoPressForm(delegate { return Enumerable.Range(0, 10).Select(i => Macros.Items[i].Name).ToArray(); });
            Soft.Skin(autoPressForm);
            autoPressForm.FormClosed += delegate { autoPressForm = null; };
            autoPressForm.Show();
        }
        void RunConditional(int slot, IntPtr target)
        {
            if (quitting || editingMacro || macro.Recording || macro.Playing || Native.GetForegroundWindow() != target) return;
            Macro candidate = Macros.Items[slot];
            if (candidate.Steps.Count == 0) return;
            macro.Play(candidate, candidate.Name.Trim().Length > 0 ? candidate.Name : "매크로 " + Slots.Nums[slot],
                this, automaticTarget: target);
        }
        void ApplyFeatureStates()
        {
            if (!FeatureSwitch.On("phrases") && loadedFeatures.Remove("phrases")) Phrases = new PhraseBook();
            if (!FeatureSwitch.On("run") && loadedFeatures.Remove("run")) Runs = new RunBook();
            if (!FeatureSwitch.On("alarms"))
            {
                if (loadedFeatures.Remove("alarms")) Alarms = new AlarmBook();
                snoozes.Clear();
            }
            if (FeatureSwitch.On("macro")) InstallTriggers();
            else
            {
                macroTriggers.ShareWant = false;
                macro.Stop();
                macroTriggers.Dispose();
                if (loadedFeatures.Remove("macro")) Macros = new MacroBook();
            }
            if (showWinGuide) EnableWinGuide();
            LoadEnabledBooks();
            if (tabs != null && !FeatureSwitch.On(EditorFeature(tabs.SelectedTab))) tabs.SelectedIndex = 0;
            if (!FeatureSwitch.On("highlight") && highlight != null) highlight.Close();
            RegisterAll(); ScheduleAlarm(); RefreshConditional();
            FillPhraseGrid(); FillRunGrid(); FillAlarmGrid(); FillMacroList();
        }

        void AlarmClockChanged(object sender, EventArgs e)
        {
            if (!quitting && IsHandleCreated)
                try { BeginInvoke((Action)delegate { CheckAlarms(); if (conditional != null) conditional.Rearm(); }); } catch (InvalidOperationException) { }
        }

        void AlarmPowerChanged(object sender, Microsoft.Win32.PowerModeChangedEventArgs e)
        {
            if (e.Mode == Microsoft.Win32.PowerModes.Resume) AlarmClockChanged(sender, e);
        }

        int NextAlarmDelay(DateTime now)
        {
            DateTime? next = snoozes.Count == 0 ? (DateTime?)null : snoozes.Min(item => item.Key);
            for (int i = 0; FeatureSwitch.On("alarms") && i < Alarms.Items.Count; i++)
            {
                Alarm alarm = Alarms.Items[i];
                int hour, minute;
                if (!alarm.On || !AlarmBook.TryTime(alarm.Time, out hour, out minute)) continue;
                DateTime due = now.Date.AddHours(hour).AddMinutes(minute);
                if (due.AddMinutes(1) <= now || firedToday.Contains(AlarmKey(due, i, alarm))) due = due.AddDays(1);
                while (alarm.Repeat == "평일" && (due.DayOfWeek == DayOfWeek.Saturday || due.DayOfWeek == DayOfWeek.Sunday))
                    due = due.AddDays(1);
                if (!next.HasValue || due < next.Value) next = due;
            }
            return next.HasValue ? (int)Math.Max(20, Math.Min(int.MaxValue, (next.Value - now).TotalMilliseconds + 20)) : 0;
        }

        static string AlarmKey(DateTime date, int index, Alarm alarm)
        {
            return date.ToString("yyyyMMdd") + "|" + index + "|" + alarm.Time + "|" + alarm.Message;
        }

        void ScheduleAlarm()
        {
            alarmTimer.Stop();
            int delay = NextAlarmDelay(DateTime.Now);
            if (delay == 0) return;
            alarmTimer.Interval = delay;
            alarmTimer.Start();
        }

        void CheckAlarms()
        {
            if (quitting) return;
            alarmTimer.Stop();
            if (!FeatureSwitch.On("alarms")) return;
            DateTime now = DateTime.Now;
            string today = now.ToString("yyyyMMdd");
            firedToday.RemoveWhere(k => !k.StartsWith(today));
            bool changed = false;
            for (int i = 0; FeatureSwitch.On("alarms") && i < Alarms.Items.Count; i++)
            {
                Alarm a = Alarms.Items[i];
                int h, m;
                if (!a.On || !AlarmBook.TryTime(a.Time, out h, out m)) continue;
                if (now.Hour != h || now.Minute != m) continue;
                if (a.Repeat == "평일" && (now.DayOfWeek == DayOfWeek.Saturday || now.DayOfWeek == DayOfWeek.Sunday)) continue;
                string key = AlarmKey(now, i, a);
                if (firedToday.Contains(key)) continue;
                firedToday.Add(key);
                if (a.Repeat == "한번") { a.On = false; changed = true; if (Alarms.Held) OnceFiredOnDisk(a); }
                FireAlarm(a);
            }
            for (int i = snoozes.Count - 1; i >= 0; i--)
            {
                if (snoozes[i].Key <= now) { Alarm a = snoozes[i].Value; snoozes.RemoveAt(i); FireAlarm(a); }
            }
            if (changed) { Alarms.Save(); FillAlarmGrid(); }
            ScheduleAlarm();
        }

        void FireAlarm(Alarm a)
        {
            if (!FeatureSwitch.On("alarms")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if ((macro.Playing || macro.Recording) && Store.GetBool("매크로중부가쉬기", true))
            {
                // 알림 창이 매크로 클릭을 가로채지 않게 30초 뒤에 다시 봐요
                snoozes.Add(new KeyValuePair<DateTime, Alarm>(DateTime.Now.AddSeconds(30), a));
                ScheduleAlarm();
                return;
            }
            Sounds.Play("소리.알림", "별표");
            AlarmPopup p = new AlarmPopup(a.Message.Length > 0 ? a.Message : "알림 시간이에요", DateTime.Now.ToString("HH:mm"),
                delegate(int min) { snoozes.Add(new KeyValuePair<DateTime, Alarm>(DateTime.Now.AddMinutes(min), a)); ScheduleAlarm(); });
            p.Show(); p.Activate();
        }

        // ───── 화면 만들기 ─────
        // ───── 화면 만들기 (폰 앱처럼: 위는 내용, 아래는 탭 4개) ─────
        PhoneUi.NavBar nav;
        PhoneUi.Segment listStrip;
        Panel listStripHost;
        static readonly int[] ListPages = { 1, 2, 4 };   // 내 목록 = 문장 · 빠른 실행 · 매크로
        int lastListPage = 1;

        void BuildUi()
        {
            Theme.Load();
            Motion.Apply();
            // 탭 머리는 숨기고 아래 탭 막대로 고르게 해요
            tabs = new BorderlessTabs { Dock = DockStyle.Fill, Appearance = TabAppearance.FlatButtons, ItemSize = new Size(0, 1), SizeMode = TabSizeMode.Fixed };
            tabs.TabPages.Add(HomePage());
            AddLazyPage("자주 쓰는 문장", PhrasePage);
            AddLazyPage("빠른 실행", RunPage);
            AddLazyPage("알리미", AlarmPage);
            AddLazyPage("매크로", MacroPage);
            tabs.Selecting += delegate(object sender, TabControlCancelEventArgs e)
            {
                if (!FeatureSwitch.On(EditorFeature(e.TabPage))) { e.Cancel = true; Toast.Show("설정에서 이 기능을 켜 주세요."); }
            };
            tabs.SelectedIndexChanged += delegate { PopulatePage(tabs.SelectedTab); SyncNav(); };

            listStrip = new PhoneUi.Segment { Dock = DockStyle.Fill, Options = new string[] { "자주 쓰는 문장", "빠른 실행", "매크로" }, Accent = Theme.AccentText };
            listStrip.Changed += delegate(int i) { tabs.SelectedIndex = ListPages[i]; SyncNav(); };
            listStripHost = new Panel { Dock = DockStyle.Top, Height = 62, Padding = new Padding(18, 12, 18, 6), BackColor = Theme.Back, Visible = false };
            listStripHost.Controls.Add(listStrip);

            nav = new PhoneUi.NavBar { Accent = Theme.AccentText };
            nav.Add("", "홈"); nav.Add("", "내 목록"); nav.Add("", "알림"); nav.Add("", "설정");
            nav.ItemClicked += delegate(int i)
            {
                if (i == 0) { tabs.SelectedIndex = 0; ShowHomeTiles(); }
                else if (i == 1) tabs.SelectedIndex = lastListPage;
                else if (i == 2) tabs.SelectedIndex = 3;
                else GeneralSettings();
                SyncNav();
            };
            string[] navIcons = { "home", "list", "bell", "gear" };
            Color[] navColors = { IconTile.Teal, IconTile.Coral, IconTile.Amber, IconTile.Gray };
            string[] navWhen = { "홈: 무엇을 할지 고를 때", "내 목록: 저장한 문장·빠른 실행·매크로를 고칠 때", "알림: 잊으면 안 되는 시각을 적어 둘 때", "설정: 척척이 움직이는 방식을 바꿀 때" };
            nav.TileOf = i => IconTile.Get(navIcons[i], navColors[i], 26);
            nav.HoverChanged += i => tips.SetToolTip(nav, i >= 0 && i < navWhen.Length ? navWhen[i] : "");
            tips.SetToolTip(nav, navWhen[0]);

            ApplyHomePlanNav();
            if (DashOn) BuildDash();   // 12/19 새 대시보드 틀(설정 > 화면 꾸미기에서 끌 수 있어요)
            else { Controls.Add(tabs); Controls.Add(listStripHost); Controls.Add(nav); }
            SyncNav();
            // 716: 켜자마자 마지막에 쓴 화면(문장·빠른 실행·알림·매크로)을 보여줘요. 설정에서 끌 수 있어요.
            if (Store.GetBool("마지막화면열기", true))
            {
                int lastTab;
                if (int.TryParse(Store.Get("마지막화면", "0"), out lastTab) && lastTab > 0 && lastTab < tabs.TabPages.Count)
                {
                    // 탭 손잡이가 아직 없을 땐 '고른 탭 바뀜' 알림이 안 오므로 직접 채우고 막대도 맞춰요
                    try { tabs.SelectedIndex = lastTab; PopulatePage(tabs.SelectedTab); } catch { }
                    SyncNav();
                }
            }
        }

        void SyncNav()
        {
            if (nav == null || tabs == null) return;
            if (dash != null && !dashQuiet) dash.SyncFromTabs();
            int t = tabs.SelectedIndex;
            int li = Array.IndexOf(ListPages, t);
            if (li >= 0) { lastListPage = t; listStrip.Selected = li; listStrip.Invalidate(); }
            listStripHost.Visible = li >= 0;
            nav.Selected = t <= 0 ? 0 : (li >= 0 ? 1 : 2);
            nav.Invalidate();
            if (t >= 0 && Store.Get("마지막화면", "0") != t.ToString()) Store.Set("마지막화면", t.ToString());   // 716: 다음에 켤 때 이 화면부터
        }

        // 화면 꾸미기 설정을 바로 적용해요
        void RefreshLook()
        {
            if (tabs == null) return;
            Theme.Load();
            Motion.Apply();
            if (Theme.WantDark() != Theme.Dark) { Toast.Show(Theme.WantDark() ? "어두운 모드로 다시 켤게요" : "밝은 모드로 다시 켤게요"); Restart(); return; }
            nav.Accent = Theme.AccentText; listStrip.Accent = Theme.AccentText;
            if (dash != null) dash.ApplyTheme();
            ApplyHomePlanNav();
            nav.Invalidate(); listStrip.Invalidate();
            BuildHomeContent();
        }


        void AddLazyPage(string name, Func<TabPage> create)
        {
            var page = Page(name);
            page.Tag = create;
            tabs.TabPages.Add(page);
        }

        static string EditorFeature(TabPage page)
        {
            if (page == null) return null;
            switch (page.Name)
            {
                case "자주 쓰는 문장": return "phrases";
                case "빠른 실행": return "run";
                case "알리미": return "alarms";
                case "매크로": return "macro";
                default: return null;
            }
        }

        void PopulatePage(TabPage page)
        {
            var create = page == null ? null : page.Tag as Func<TabPage>;
            if (create == null) return;
            page.Tag = null;
            using (var built = create())
                page.Controls.AddRange(built.Controls.Cast<Control>().ToArray());
            Soft.Apply(page);
            HelpTable.Attach(page, tips);
        }

        static TabPage Page(string title) { return new TabPage(title) { Name = title, BackColor = Theme.Back, Padding = new Padding(14) }; }

        static Label Tip(string text)
        {
            return new Label { Text = text, Dock = DockStyle.Top, Height = 46, ForeColor = Theme.Sub, Font = Theme.Font(9.5f), Padding = new Padding(2, 4, 2, 8) };
        }

        string SlotHint(int idx, string groupHotkeyA, string groupHotkeyB)
        {
            string name = Slots.Name(idx);
            string hk = idx < 10 ? groupHotkeyA : (idx < 20 ? groupHotkeyB : "");
            return hk.Length > 0 ? name + "   (" + hk + "+" + Slots.Nums[idx % 10] + ")" : name + "   (고르는 판)";
        }

        TabPage PhrasePage()
        {
            TabPage p = Page("자주 쓰는 문장");
            phraseGrid = Ui.Grid();
            phraseGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "자리 · 바로 넣는 키", ReadOnly = true, Width = 230, SortMode = DataGridViewColumnSortMode.NotSortable });
            DataGridViewTextBoxColumn txt = new DataGridViewTextBoxColumn { HeaderText = "문장 (칸을 눌러 바로 고쳐요 · 줄바꿈은 Shift+Enter)", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable };
            txt.DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            phraseGrid.Columns.Add(txt);
            phraseGrid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Text = "복사", UseColumnTextForButtonValue = true, Width = 64, FlatStyle = FlatStyle.Flat, ToolTipText = "이 문장을 복사해요. 붙일 곳에서 Ctrl+V" });
            phraseGrid.CellContentClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 2) return;
                string text = Phrases.Items[e.RowIndex];
                if (String.IsNullOrEmpty(text)) { CopiedBadge.ShowAt(Cursor.Position, "비어 있는 자리예요"); return; }
                if (Typer.Copy(text)) CopiedBadge.ShowAt(Cursor.Position, "✓ 복사됨");
            };
            phraseGrid.Columns[0].DefaultCellStyle.ForeColor = Theme.Sub;
            phraseGrid.Columns[0].ToolTipText = "이 자리의 문장을 바로 넣는 단축키예요. C·D줄은 문장 판에서 골라요.";
            phraseGrid.Columns[1].ToolTipText = "칸을 누르고 글을 적으면 바로 저장돼요. 여러 줄은 Shift+Enter.";
            phraseGrid.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            phraseGrid.CellEndEdit += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (loadingGrid || e.ColumnIndex != 1) return;
                object v = phraseGrid.Rows[e.RowIndex].Cells[1].Value;
                Phrases.Items[e.RowIndex] = v == null ? "" : v.ToString();
                Phrases.Save();
            };
            FillPhraseGrid();
            p.Controls.Add(phraseGrid);
            Label phraseTip = Tip("A줄은 " + Hotkeys.Show(Hotkeys.All[1]) + ", B줄은 " + Hotkeys.Show(Hotkeys.All[2]) + "로 바로 넣고, 모든 줄은 " +
                Hotkeys.Show(Hotkeys.All[0]) + " 판에서 숫자로 골라 넣어요. 고친 내용은 바로 저장돼요.\n⚠ 암호·카드번호·계좌번호처럼 남이 보면 안 되는 글은 저장하지 마세요(저장 파일에 그대로 적혀요). 인사말·기관 이름 같은 글만 적어요.");
            phraseTip.Height = (int)(104 * Theme.Zoom);   // 안내가 두 문단이라 한 줄짜리보다 높게
            p.Controls.Add(phraseTip);
            return p;
        }

        void FillPhraseGrid()
        {
            if (phraseGrid == null) return;
            loadingGrid = true;
            phraseGrid.Rows.Clear();
            string a = Hotkeys.All[1].Current, b = Hotkeys.All[2].Current;
            for (int i = 0; i < 40; i++) phraseGrid.Rows.Add(SlotHint(i, a, b), Phrases.Items[i]);
            loadingGrid = false;
        }

        TabPage RunPage()
        {
            TabPage p = Page("빠른 실행");
            runGrid = Ui.Grid();
            runGrid.AllowDrop = true;
            runGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "자리", ReadOnly = true, Width = 70, SortMode = DataGridViewColumnSortMode.NotSortable });
            runGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "보일 이름", Width = 180, SortMode = DataGridViewColumnSortMode.NotSortable });
            runGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "열 것 (파일·폴더·프로그램·인터넷 주소)", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable });
            runGrid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Text = "찾기", UseColumnTextForButtonValue = true, Width = 60, FlatStyle = FlatStyle.Flat });
            runGrid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Text = "열어 보기", UseColumnTextForButtonValue = true, Width = 80, FlatStyle = FlatStyle.Flat });
            runGrid.Columns[0].DefaultCellStyle.ForeColor = Theme.Sub;
            runGrid.Columns[1].ToolTipText = "판에 보일 이름이에요. 비워 두면 파일 이름을 써요.";
            runGrid.Columns[2].ToolTipText = "파일·폴더 경로, notepad 같은 프로그램 이름, https:// 인터넷 주소 모두 돼요.";
            runGrid.Columns[3].ToolTipText = "파일을 골라서 넣어요";
            runGrid.Columns[4].ToolTipText = "제대로 열리는지 바로 확인해요";
            runGrid.CellEndEdit += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (loadingGrid) return;
                ReadRunRow(e.RowIndex);
                Runs.Save();
            };
            runGrid.CellContentClick += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0) return;
                if (e.ColumnIndex == 3)
                {
                    using (OpenFileDialog d = new OpenFileDialog { Title = "열 파일이나 프로그램 고르기", Filter = "모든 파일|*.*" })
                    {
                        if (d.ShowDialog((Form)settingsWindow ?? this) == DialogResult.OK) SetRunRow(e.RowIndex, d.FileName);
                    }
                }
                else if (e.ColumnIndex == 4) RunBook.Run(Runs.Items[e.RowIndex]);
            };
            runGrid.DragEnter += delegate(object s, DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Copy; };
            runGrid.DragDrop += delegate(object s, DragEventArgs e)
            {
                string[] files = e.Data.GetData(DataFormats.FileDrop) as string[];
                if (files == null || files.Length == 0) return;
                Point pt = runGrid.PointToClient(new Point(e.X, e.Y));
                DataGridView.HitTestInfo hit = runGrid.HitTest(pt.X, pt.Y);
                int row = hit.RowIndex;
                if (row < 0) row = Enumerable.Range(0, 40).FirstOrDefault(i => Runs.Items[i].Target.Trim().Length == 0);
                foreach (string f in files)
                {
                    if (row < 0 || row >= 40) break;
                    SetRunRow(row, f);
                    row++;
                }
            };
            FillRunGrid();
            p.Controls.Add(runGrid);
            p.Controls.Add(Tip("파일이나 폴더를 이 표 위로 끌어다 놓으면 바로 들어가요. " + Hotkeys.Show(Hotkeys.All[3]) + " 판에서 숫자로 열어요."));
            return p;
        }

        void SetRunRow(int row, string path)
        {
            Runs.Items[row].Target = path;
            string name = "";
            try { name = Path.GetFileNameWithoutExtension(path.TrimEnd('\\')); } catch { }
            if (Runs.Items[row].Title.Trim().Length == 0 || Runs.Items[row].Title == runGrid.Rows[row].Cells[1].Value as string) Runs.Items[row].Title = name;
            Runs.Save();
            FillRunGrid();
        }

        void ReadRunRow(int r)
        {
            object t = runGrid.Rows[r].Cells[1].Value, g = runGrid.Rows[r].Cells[2].Value;
            Runs.Items[r].Title = t == null ? "" : t.ToString();
            Runs.Items[r].Target = g == null ? "" : g.ToString();
        }

        void FillRunGrid()
        {
            if (runGrid == null) return;
            loadingGrid = true;
            int first = runGrid.FirstDisplayedScrollingRowIndex;
            runGrid.Rows.Clear();
            for (int i = 0; i < 40; i++) runGrid.Rows.Add(Slots.Name(i), Runs.Items[i].Title, Runs.Items[i].Target);
            if (first >= 0 && first < 40) runGrid.FirstDisplayedScrollingRowIndex = first;
            loadingGrid = false;
        }

        // ───── 시작하기 (처음 쓰는 사람용 안내 + 연습칸) ─────
        TextBox practice;
        List<KeyValuePair<Label, string>> liveHints = new List<KeyValuePair<Label, string>>();

        Label Hint(string template, Label l)
        {
            l.Text = Hotkeys.Fill(template);
            liveHints.Add(new KeyValuePair<Label, string>(l, template));
            return l;
        }

        void RefreshHints()
        {
            foreach (KeyValuePair<Label, string> kv in liveHints) kv.Key.Text = Hotkeys.Fill(kv.Value);
            if (homeRefresh != null) homeRefresh();
            RefreshHelpHints();
            RefreshQuickWheelIfOpen();
        }

        // 단축키·매크로 키가 바뀌면: 열린 설명 풍선 글과 'F1' 안내를 지금 것에 맞춤
        void RefreshHelpHints()
        {
            if (settingsWindow != null && !settingsWindow.IsDisposed) settingsWindow.RefreshHelpStatus();
            HelpTable.RefreshTips();
        }

        // ───── 홈 (처음 쓰는 사람용: 큰 타일 → 누르면 쓰는 법 + 연습칸) ─────
        internal sealed class GuideInfo
        {
            internal readonly string Title, When, Steps, BtnText;
            internal readonly Action Act, Settings;
            internal readonly string[] KeyIds;
            internal string Group = "", Extra = "";   // 홈 묶음(write·screen·repeat) · '+ 같이 있는 것' 한 줄
            internal bool DefaultOff;   // 홈에 처음에는 안 보임(설정 > 화면 꾸미기 > 홈에 보일 기능에서 켜요)
            internal GuideInfo(string title, string when, string steps, string btnText, Action act, string[] keyIds, Action settings)
            {
                Title = title; When = when; Steps = steps; BtnText = btnText; Act = act; KeyIds = keyIds; Settings = settings;
            }
        }

        readonly List<GuideInfo> guides = new List<GuideInfo>();
        readonly List<PhoneUi.Tile> homeTiles = new List<PhoneUi.Tile>();
        Action homeRefresh;
        Panel homeScroll, homeColumn;
        Label homeHello, homeEmpty;
        PhoneUi.PillButton homeHelp;
        PhoneUi.RoundCard homeSearchCard, homeStart, homeDetail, dPracticeCard;
        TextBox homeSearch;
        GuideInfo detailInfo;
        PictureBox dIcon;
        Label dTitle, dWhen, dKeys, dSteps, dPracticeLabel;
        PhoneUi.PillButton dBack, dDo, dKey, dSet, dClear;

        TabPage HomePage()
        {
            TabPage p = Page("시작하기");
            p.Padding = Padding.Empty;
            guides.Clear();
                        guides.Add(new GuideInfo("자주 쓰는 문장 넣기", "인사말·기관 이름·특수기호처럼 자꾸 치는 글을 한 번에",
                "① '자주 쓰는 문장' 칸에 미리 적어 둬요 (40개까지)\n② 글 쓰는 곳에서 {phrase_A}  (B줄은 {phrase_B})\n③ 번호가 기억 안 나면 {phrase_pick} → 판에서 숫자로 고르거나 글자·초성으로 찾아요\n④ 이미 적은 글은 블록으로 고른 뒤 {phrase_save} → A·B줄 자리에 저장\n⚠ 단축키를 누를 때만 넣어요. 암호·카드번호·계좌번호처럼 남이 보면 안 되는 글은 저장하지 마세요(저장 파일에 그대로 적혀요).",
                "판 열어 보기", delegate { practice.Focus(); OpenPhrasePicker(); },
                new string[] { "phrase_pick", "phrase_A", "phrase_B", "phrase_search", "phrase_save" }, PhraseSettings) { Group = "write", Extra = "+ 저장한 문장 찾기 · 선택한 글 저장" });
            guides.Add(new GuideInfo("클립보드", "복사한 글·링크·이미지를 다시 쓰거나 자주 쓰는 문장을 바로 넣어요.",
                "기록을 켠 뒤 복사해요. 어디서든 {smart_clip}으로 열어서 초성으로 찾거나, 순서를 골라 연속으로 붙이고, 자주 쓰는 문장을 고정해요.",
                "클립보드 열기", OpenSmartClipboard, new string[] { "smart_clip" }, null) { Group = "write" });
            guides.Add(new GuideInfo("빠른 실행", "자주 여는 파일·폴더·프로그램·인터넷 주소를 바로",
                "① '빠른 실행' 칸 표 위로 파일이나 폴더를 끌어다 놓아요\n② 어디서든 {run_pick} → 숫자를 누르면 열려요\n③ 판 없이 바로 열고 싶으면 'A줄 바로 실행' 단축키를 켜요 (지금: {run_A})",
                "판 열어 보기", OpenRunPicker,
                new string[] { "run_pick", "run_A" }, RunSettings) { Group = "repeat", Extra = "+ A줄 바로 실행" });
            guides.Add(new GuideInfo("원형 퀵 휠", "마우스 둘레에 원형 메뉴를 띄워 자주 쓰는 단축키·매크로를 바로 실행해요",
                "① 어디서든 {quick_wheel}을 누르면 마우스 둘레에 원형 메뉴가 떠요\n② 휠 위에서 마우스 휠을 굴리면 다음 쪽이 나오고, 아래에 쪽 번호와 묶음 이름이 보여요\n③ 가운데는 클립보드 기록을 열어요. 설정 › 일반 › 원형 퀵 휠에서 기능을 가운데나 원하는 칸에 끌어 놓을 수 있어요",
                "퀵 휠 열어 보기", ToggleQuickWheel,
                new string[] { "quick_wheel" }, GeneralSettings) { Group = "repeat", Extra = "+ 즐겨찾기 · 쪽 넘기기 · 가운데 바꾸기" });
            guides.Add(new GuideInfo("화면 캡처", "보이는 화면 일부를 사진으로 찍어 메신저·한글에 붙이기",
                "① 저장+복사 {capture}  ·  클립보드에만 {capture_clip}  ·  화면에 고정 {capture_pin}\n② 화면이 어두워지면 찍을 곳을 끌어요. 고른 곳은 밝게, 테두리로 보여요\n③ 찍는 중에도 숫자 1~7로 방식을 바꿔요(7 = 찍고 편집) (Enter = 마우스가 있는 모니터 전체)\n④ 고정 창은 끌어서 옮기고, 휠로 크기, 두 번 클릭하면 닫혀요",
                "찍어 보기", delegate { StartCapture(CapMode.SaveCopy); },
                new string[] { "capture", "capture_clip", "capture_pin", "capture_ocr", "capture_long", "capture_delay" }, CaptureSettings) { Group = "screen", Extra = "+ 클립보드만 · 화면에 고정 · 글자 뽑기 · 긴 화면 · 움직임 녹화 · 3초 뒤 · 편집" });
            guides.Add(new GuideInfo("형광펜 선", "화면을 보여 주며 설명할 때 중요한 곳에 줄 긋기",
                "① {highlight}  → 마우스로 끌면 반투명 줄이 그어져요 (가로는 반듯하게 맞춰 줘요)\n② 숫자 1~5 색 바꾸기 · 휠 굵기 · 오른쪽 클릭 한 줄 지우기\n③ Enter = 줄 남기고 하던 일 계속 · Esc = 다 지우고 끝",
                "그어 보기", ToggleHighlight,
                new string[] { "highlight" }, HighlightSettings) { Group = "screen" });
            guides.Add(new GuideInfo("날짜 넣기", "문서에 오늘 날짜를 손으로 치지 않고",
                "① 글자 칠 곳을 누른 뒤 {date}  → 오늘 날짜가 들어가요\n② 시각까지는 {datetime}\n③ '2026. 11. 26.' 같은 모양은 ⚙ 설정에서 바꿔요",
                "연습칸에 넣어 보기", delegate { practice.Focus(); Typer.Paste(SafeDate(Store.Get("날짜모양", "yyyy. M. d."))); },
                new string[] { "date", "datetime", "date_calc" }, DateSettings) { Group = "write", Extra = "+ 날짜+시각 · 날짜 계산기" });
            guides.Add(new GuideInfo("금액 한글로 바꾸기", "공문서·계약서 금액을 '금○○원(금○○원)' 모양으로",
                "방법 1) 글 속 숫자를 마우스로 골라(블록) {money} → 그 자리에서 바로 바뀌어요\n방법 2) 아무것도 고르지 않고 {money} → 숫자 넣는 창이 떠요. 입력칸에 숫자만 넣고 Enter\n   예: 45648646 → " + Money.MakeForInput(45648646),
                "숫자 넣는 창 열기", delegate { practice.Focus(); OpenMoneyInput(Handle, null); },
                new string[] { "money", "unit_convert" }, MoneySettings) { Group = "write", Extra = "+ 숫자 단위 바꾸기" });
            guides.Add(new GuideInfo("알리미", "회의·전화·점심처럼 정한 시각에 잊지 않게",
                "① '알리미' 칸에서 '+ 알림 추가'\n② 시각(예: 11:50)과 내용을 적으면 끝. 매일 / 평일 / 한번 중에 골라요\n③ 그 시각에 화면 가운데에 알림이 떠요 ('몇 분 뒤 다시'도 돼요)",
                "알리미 칸 가기", delegate { tabs.SelectedIndex = 3; },
                new string[0], AlarmSettings) { Group = "repeat" });
            guides.Add(new GuideInfo("매크로 (반복 실행)", "같은 클릭·타자를 여러 번 되풀이해야 할 때",
                "① '매크로' 칸에서 자리를 고르고 '● 녹화' (또는 {macro_rec})\n② 평소처럼 클릭하고 타자 치기 → 다 하면 {macro_rec} 또는 '녹화 끝'\n③ {macro_pick} → 숫자로 실행. 몇 번 반복할지·빠르기도 정할 수 있어요\n④ 멈추고 싶으면 언제든 Esc 또는 {macro_stop}",
                "매크로 칸 가기", delegate { tabs.SelectedIndex = 4; },
                new string[] { "macro_pick", "macro_rec", "macro_stop", "macro_run", "macro_again", "mouse_coords" }, MacroSettings) { Group = "repeat", Extra = "+ 녹화 · 멈춤 · 마지막 매크로 한 번 더 · 마우스 좌표" });
            guides.Add(new GuideInfo("단축키가 기억 안 날 때", "모든 단축키를 한 장에 모아 보여 줘요",
                "① 어디서든 {help}\n② Ctrl·Alt·Shift 말고 아무 키나 누르면 닫혀요. 처음 안내는 아래 버튼으로 다시 볼 수 있어요",
                "단축키 모음 보기", ShowCheatSheet,
                new string[] { "help", "open" }, GeneralSettings) { Group = "screen", Extra = "+ 기능 찾기 판 (F1)", DefaultOff = true });   // 12/3 묶음3: 홈 오른쪽 위 '❓ 도움말'에 합침
            AddMoreGuides();   // 12/3: 홈 묶음판에 단축키로만 있던 기능도 한 줄씩(HomeBoard.cs)
            homeScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Back };
            SmoothScroll.Attach(homeScroll);
            homeScroll.Resize += delegate { LayoutHome(); };
            p.Controls.Add(homeScroll);
            BuildHomeContent();
            return p;
        }

        static string GuideFeature(string title)
        {
            if (title == "아침 시작 묶음") return "run";
            if (title.Contains("글 정리") || title.Contains("바로잡기") || title.Contains("특수기호")) return "text";
            if (title.Contains("빠른 메모")) return "memo";
            if (title.Contains("창 도구")) return "windows";
            if (title.Contains("문장")) return "phrases";
            if (title.Contains("빠른 실행")) return "run";
            if (title.Contains("캡처")) return "screen";
            if (title.Contains("형광펜")) return "highlight";
            if (title.Contains("날짜") || title.Contains("금액")) return "format";
            if (title.Contains("알리미")) return "alarms";
            if (title.Contains("매크로")) return "macro";
            return null;
        }

        static string ShortTitle(string title)
        {
            if (title.Contains("문장")) return "문장 넣기";
            if (title.Contains("형광펜")) return "형광펜";
            if (title.Contains("금액")) return "금액 한글로";
            if (title.Contains("매크로")) return "매크로";
            if (title.Contains("단축키")) return "단축키 모음";
            return title;
        }

        // 홈 키 칩(12/3): 대표 키(꺼 두지 않은 첫 키)의 지금 상태. 기능을 끄면 '꺼짐', 키만 끄면 '키 꺼짐', 못 잡았거나 못 읽으면 '… 안 됨'
        // (뒤의 다른 키가 되더라도 대표 키의 실패를 가리지 않아요)
        string KeyChip(GuideInfo g)
        {
            if (!Store.GetBool("화면.단축키칩", true)) return "";
            string feature = GuideFeature(g.Title);
            if (feature != null && !FeatureSwitch.On(feature)) return "꺼짐";
            string fallback = "";
            foreach (string id in g.KeyIds)
            {
                HotkeyDef d = Hotkeys.ById(id);
                if (d == null) continue;
                KeyStatus k = StatusOf(d);
                if (k.State == KeyState.Off) continue;
                if (k.State == KeyState.Disabled) { fallback = k.Chip; continue; }
                return k.Chip;
            }
            return fallback;
        }

        void BuildDetail()
        {
            float z = Theme.Zoom;
            homeDetail = new PhoneUi.RoundCard { Fill = PhoneUi.Look.Card, Visible = false };
            dBack = PhoneUi.PillButton.Soft("홈으로"); dBack.Icon = "back"; dBack.Font = Theme.Bold(10f * z);
            dBack.Click += delegate { ShowHomeTiles(); };
            dIcon = new PictureBox();
            dIcon.Paint += delegate(object s, PaintEventArgs e)
            {
                if (detailInfo == null) return;
                Bitmap icon = IconTile.For(detailInfo.Title, Math.Max(16, dIcon.Width));
                e.Graphics.DrawImage(icon, 0, 0, dIcon.Width, dIcon.Height);
            };
            dTitle = new Label { Font = Theme.Bold(16f * z), ForeColor = PhoneUi.Look.Ink, AutoEllipsis = true };
            dWhen = new Label { Font = Theme.Font(10f * z), ForeColor = PhoneUi.Look.Sub, AutoEllipsis = true };
            dKeys = new Label { Font = Theme.Bold(10f * z), ForeColor = Theme.AccentText };
            dSteps = new Label { Font = Theme.Font(11f * z), ForeColor = PhoneUi.Look.Ink, UseMnemonic = false };

            dPracticeCard = new PhoneUi.RoundCard { Fill = PhoneUi.Look.Card2, Radius = 14 };
            dPracticeLabel = new Label { Text = "연습칸 · 여기를 누르고 단축키를 눌러 보세요. 무엇을 눌러도 안전해요.", Font = Theme.Font(9.5f * z), ForeColor = PhoneUi.Look.Sub, AutoEllipsis = true };
            practice = new TextBox { Multiline = true, ScrollBars = ScrollBars.Vertical, BorderStyle = BorderStyle.None, BackColor = PhoneUi.Look.Card2, Font = Theme.Font(11f * z) };
            practice.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape && practice.TextLength == 0) ShowHomeTiles(); };
            dPracticeCard.Controls.AddRange(new Control[] { dPracticeLabel, practice });
            dPracticeCard.Resize += delegate
            {
                dPracticeLabel.SetBounds(14, 10, Math.Max(10, dPracticeCard.Width - 28), (int)(22 * z));
                practice.SetBounds(14, dPracticeLabel.Bottom + 6, Math.Max(10, dPracticeCard.Width - 28), Math.Max(10, dPracticeCard.Height - dPracticeLabel.Bottom - 16));
            };

            dDo = PhoneUi.PillButton.Primary("지금 해보기");
            dKey = PhoneUi.PillButton.Soft("단축키 바꾸기");
            dSet = PhoneUi.PillButton.Soft("이 기능 설정");
            dClear = PhoneUi.PillButton.Soft("연습칸 지우기");
            foreach (PhoneUi.PillButton b in new PhoneUi.PillButton[] { dDo, dKey, dSet, dClear }) b.Font = Theme.Bold(10f * z);
            dDo.Click += delegate { if (detailInfo != null && detailInfo.Act != null) detailInfo.Act(); };
            dKey.Click += delegate
            {
                if (detailInfo == null || detailInfo.KeyIds.Length == 0) return;
                if (detailInfo.KeyIds.Length == 1) { ChangeKey(Hotkeys.ById(detailInfo.KeyIds[0])); return; }
                ContextMenuStrip m = new ContextMenuStrip { Font = Theme.Font(10f * Theme.Zoom) };
                foreach (string id in detailInfo.KeyIds)
                {
                    HotkeyDef d = Hotkeys.ById(id);
                    if (d == null) continue;
                    m.Items.Add(d.Label + "   [" + StatusOf(d).Text + "]", null, delegate { ChangeKey(d); });
                }
                m.Show(dKey, new Point(0, dKey.Height));
            };
            dSet.Click += delegate { if (detailInfo != null && detailInfo.Settings != null) detailInfo.Settings(); };
            dClear.Click += delegate { practice.Clear(); practice.Focus(); };
            homeDetail.Controls.AddRange(new Control[] { dBack, dIcon, dTitle, dWhen, dKeys, dSteps, dPracticeCard, dDo, dKey, dSet, dClear });
            homeColumn.Controls.Add(homeDetail);
        }

        void FillDetail()
        {
            GuideInfo g = detailInfo;
            if (g == null) return;
            dTitle.Text = g.Title;
            dWhen.Text = "이럴 때: " + g.When;
            tips.SetToolTip(dIcon, g.When);
            List<string> keys = new List<string>();
            foreach (string id in g.KeyIds)
            {
                HotkeyDef d = Hotkeys.ById(id);
                if (d != null) keys.Add(d.Label + " " + StatusOf(d).Text);
            }
            dKeys.Text = keys.Count > 0 ? "단축키 · " + string.Join("  ·  ", keys.ToArray()) : "";
            dSteps.Text = Hotkeys.Fill(g.Steps, h => StatusOf(h).Text);
            dDo.Text = g.BtnText ?? "지금 해보기";
            dDo.Visible = g.Act != null;
            dKey.Visible = g.KeyIds.Length > 0;
            dSet.Visible = g.Settings != null;
            dIcon.Invalidate();
        }

        int LayoutDetail(int w)
        {
            float z = Theme.Zoom;
            int pad = (int)(22 * z), x = pad, y = pad, iw = Math.Max(100, w - pad * 2);
            dBack.SetBounds(x, y, (int)(120 * z), (int)(40 * z)); y = dBack.Bottom + 16;
            int ic = (int)(54 * z);
            dIcon.SetBounds(x, y, ic, ic);
            dTitle.SetBounds(x + ic + 14, y, iw - ic - 14, (int)(32 * z));
            dWhen.SetBounds(dTitle.Left, dTitle.Bottom, dTitle.Width, (int)(24 * z));
            y = Math.Max(dIcon.Bottom, dWhen.Bottom) + 14;
            dKeys.Visible = dKeys.Text.Length > 0;
            if (dKeys.Visible)
            {
                int kh = TextRenderer.MeasureText(dKeys.Text, dKeys.Font, new Size(iw, 0), TextFormatFlags.WordBreak).Height + 4;
                dKeys.SetBounds(x, y, iw, kh); y = dKeys.Bottom + 8;
            }
            int sh = TextRenderer.MeasureText(dSteps.Text, dSteps.Font, new Size(iw, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 6;
            dSteps.SetBounds(x, y, iw, sh); y = dSteps.Bottom + 14;
            dPracticeCard.SetBounds(x, y, iw, (int)(110 * z)); y = dPracticeCard.Bottom + 16;
            int bx = x, bh = (int)(46 * z), rowTop = y;
            foreach (PhoneUi.PillButton b in new PhoneUi.PillButton[] { dDo, dKey, dSet, dClear })
            {
                if (!b.Visible) continue;
                int bw = TextRenderer.MeasureText(b.Text, b.Font).Width + ((b.Icon ?? PhoneUi.Icons.For(b.Text)).Length > 0 ? 64 : 44);
                if (bx > x && bx + bw > x + iw) { bx = x; rowTop += bh + 10; }
                b.SetBounds(bx, rowTop, bw, bh);
                bx += bw + 10;
            }
            return rowTop + bh + pad;
        }

        void OpenGuide(GuideInfo g)
        {
            if (!FeatureSwitch.On(GuideFeature(g.Title)))
            {
                Toast.Show("이 기능은 꺼져 있어요. 설정 > 일반 > '사용할 기능 고르기'에서 켜요.");
                GeneralSettings();
                return;
            }
            detailInfo = g;
            FillDetail();
            homeScroll.AutoScrollPosition = Point.Empty;
            LayoutHome();
            practice.Focus();
        }

        Control Guide(string title, string when, string stepsTemplate, string btnText, Action act, string[] keyIds, Action settings)
        {
            Panel c = new Panel { Width = 830, Height = 134, BackColor = Theme.Panel, Margin = Padding.Empty };
            Bitmap icon = IconTile.For(title, 22);
            c.Paint += delegate(object sender, PaintEventArgs e)
            {
                e.Graphics.DrawImageUnscaled(icon, 14, 15);
                using (Pen line = new Pen(Theme.Line))
                    e.Graphics.DrawLine(line, 14, c.Height - 1, c.Width - 14, c.Height - 1);
            };
            Label t = new Label { Text = title, Font = Theme.Bold(11.5f), ForeColor = Theme.Ink, Bounds = new Rectangle(44, 12, 602, 26), TextAlign = ContentAlignment.MiddleLeft };
            Label w = new Label { Text = when, ForeColor = Theme.Sub, Font = Theme.Font(9.5f), Bounds = new Rectangle(44, 40, 602, 20) };
            Label st = Hint(stepsTemplate, new Label { ForeColor = Theme.Ink, Bounds = new Rectangle(44, 65, 602, 62) });
            c.Controls.AddRange(new Control[] { t, w, st });
            Action fitText = delegate
            {
                int textWidth = Math.Max(1, c.Width - 228);
                t.Width = w.Width = st.Width = textWidth;
                TextFormatFlags format = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix;
                w.Height = TextRenderer.MeasureText(w.Text, w.Font, new Size(textWidth, 0), format).Height;
                st.Top = w.Bottom + 7;
                st.Height = TextRenderer.MeasureText(st.Text, st.Font, new Size(textWidth, 0), format).Height;
                c.Height = Math.Max(104, st.Bottom + 15);
                c.Invalidate();
            };
            c.Resize += delegate { fitText(); };
            st.TextChanged += delegate { fitText(); };
            if (act != null)
            {
                Button b = Ui.SubButton(btnText, new Rectangle(668, 14, 148, 36));
                b.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                Ui.Tidy(b);
                b.Click += delegate { act(); };
                tips.SetToolTip(b, "눌러서 바로 해 볼 수 있어요");
                c.Controls.Add(b);
            }
            if (keyIds.Length > 0)
            {
                Button kb = Ui.SubButton("⌨ 단축키", new Rectangle(668, 56, settings != null ? 72 : 148, 32));
                kb.Anchor = AnchorStyles.Top | AnchorStyles.Right; kb.Font = Theme.Font(9f);
                kb.Click += delegate
                {
                    if (keyIds.Length == 1) { ChangeKey(Hotkeys.ById(keyIds[0])); return; }
                    ContextMenuStrip m = new ContextMenuStrip { Font = Theme.Font(10f) };
                    foreach (string id in keyIds)
                    {
                        HotkeyDef d = Hotkeys.ById(id);
                        m.Items.Add(d.Label + "   [" + StatusOf(d).Text + "]", null, delegate { ChangeKey(d); });
                    }
                    m.Show(kb, new Point(0, kb.Height));
                };
                tips.SetToolTip(kb, "이 기능의 단축키를 원하는 키로 바꿔요. 겹치면 바로 알려 줘요.");
                c.Controls.Add(kb);
            }
            if (settings != null)
            {
                Button sb = Ui.SubButton("⚙ 설정", new Rectangle(keyIds.Length > 0 ? 744 : 668, 56, keyIds.Length > 0 ? 72 : 148, 32));
                sb.Anchor = AnchorStyles.Top | AnchorStyles.Right; sb.Font = Theme.Font(9f);
                sb.Click += delegate { settings(); };
                tips.SetToolTip(sb, "이 기능만의 설정을 바꿔요");
                c.Controls.Add(sb);
            }
            fitText();
            return c;
        }

        TabPage keySettingsPage;
        SettingsForm settingsWindow;

        internal void OpenSettings(SettingsGroup group, bool quickRun = false)
        {
            if (settingsWindow != null) { settingsWindow.Activate(); return; }
            bool savedNow = false;
            using (var f = new SettingsForm(group,
                delegate(SettingsForm window, SettingsGroup selected)
                {
                    BuildSettingsPage(window, selected, quickRun);
                    quickRun = false;
                }, Screen.FromControl(this).WorkingArea.Size))
            {
                settingsWindow = f;
                f.Draft.Reverted = ReapplySettings;
                f.FormClosing += delegate(object s, FormClosingEventArgs e) { if (e.Cancel) listAfterSettings = 0; };
                try { f.ShowDialog(this); }
                finally { settingsWindow = null; }
                savedNow = f.Draft.Kept;
            }
            if (quitting) return;
            if (savedNow) Toast.Show("설정을 저장했어요.");   // 730: [저장] 뒤에 눈에 보이는 안내
            if (showWinGuide) EnableWinGuide();
            SyncSnipKey();
            SyncNotifyKey();
            RefreshLook();
            if (keySettingsPage != null)
            {
                keySettingsPage.Dispose();
                keySettingsPage = null;
                keyList = null; keyFilter = null; keyInfo = null; keyWarn = null; shortcutBoard = null;
            }
            if (listAfterSettings > 0) { int tab = listAfterSettings; listAfterSettings = 0; ShowList(tab); }
        }

        // [취소]로 값을 되돌린 뒤, 화면·단축키·감시에도 다시 적용
        void ReapplySettings(ICollection<string> keys)
        {
            ApplyFixedWindow();
            if (quitting) return;
            showWinGuide = Store.GetBool("윈도우키안내", true);
            winGesture.ShouldShow(false, false, 0);
            if (showWinGuide) EnableWinGuide(); else { DisableWinGuide(); CloseWinGuide(); }
            if (keys.Any(k => k.StartsWith("기능.", StringComparison.Ordinal))) ApplyFeatureStates();
            RegisterAll();
            RefreshConditional();
            if (KeepAwake.On) KeepAwake.Set(true);
            if (shortcutBoard != null && !shortcutBoard.IsDisposed) shortcutBoard.RefreshData();
            if (cheat != null && !cheat.IsDisposed) cheat.Board.RefreshData();
            FillPhraseGrid();
            FillRunGrid();
        }

        void PhraseSettings() { OpenSettings(SettingsGroup.Phrase); }
        void RunSettings() { OpenSettings(SettingsGroup.Phrase, true); }
        void MacroSettings() { OpenSettings(SettingsGroup.Macro); }
        void CaptureSettings() { OpenSettings(SettingsGroup.Screen); }
        void HighlightSettings() { OpenSettings(SettingsGroup.Screen); }
        void DateSettings() { OpenSettings(SettingsGroup.Format); }
        void MoneySettings() { OpenSettings(SettingsGroup.Format); }
        void AlarmSettings() { OpenSettings(SettingsGroup.Alarm); }
        void GeneralSettings() { OpenSettings(SettingsGroup.General); }

        int listAfterSettings;   // 설정 창을 닫은 뒤 보여 줄 '내 목록' 칸(0 = 없음)
        void AddListLink(SettingsForm f, string feature, string name, int tab)
        {
            if (!FeatureSwitch.On(feature)) return;
            f.AddEditorButton("'내 목록'에서 " + name + " 고치기", delegate { if (!f.Settle()) return; listAfterSettings = tab; f.Close(); }, 300, feature == "macro");
        }
        void ShowList(int tab)
        {
            if (quitting) return;
            EnsureMainUi();
            if (!Quiet) ShowMain();
            tabs.SelectedIndex = tab; SyncNav();
        }

        TabPage SettingsEditor(string name)
        {
            EnsureMainUi();
            TabPage page = tabs.TabPages[name];
            PopulatePage(page);
            return page;
        }

        void BuildSettingsPage(SettingsForm f, SettingsGroup group, bool quickRun)
        {
            switch (group)
            {
                case SettingsGroup.Phrase:
                    f.AddHeading("내 목록", "\uE8FD", "저장한 문장과 빠른 실행 목록을 고쳐요", "새 문장이나 바로가기를 더할 때", true);
                    // 12/3 묶음3(굳이 6): 목록 고치기는 '내 목록' 한 곳에서. 여기에는 가는 단추만
                    if (quickRun) { AddListLink(f, "run", "빠른 실행", 2); AddListLink(f, "phrases", "자주 쓰는 문장", 1); }
                    else { AddListLink(f, "phrases", "자주 쓰는 문장", 1); AddListLink(f, "run", "빠른 실행", 2); }
                    if (FeatureSwitch.On("phrases"))
                        f.AddEditorButton("문장 그룹 편집", delegate { using (var editor = PhraseGroups.Edit(Phrases)) editor.ShowDialog(f); });
                    f.AddHeading("문장 넣을 때", "\uE8D2", "고른 문장을 지금 쓰는 곳에 넣어요", "인사말·자주 쓰는 답을 넣을 때");
                    f.AddCheck("문장 넣은 뒤 원래 복사한 글자 되살리기", "클립보드되돌리기", true,
                        "문장을 넣을 때 잠깐 복사 기능을 빌려 써요.");
                    f.AddCheck("문장을 넣을 때 한글·영문 입력 상태 맞추기", "문장입력상태맞춤", true, null);
                    AddShortcutSetting(f, "phrase_save", "선택한 글 저장");
                    f.AddNote("글을 드래그해 선택한 뒤 위 단축키를 눌러요. 이미 문장이 있는 자리는 바꾸기 전에 물어봐요.\n⚠ 암호·카드번호·계좌번호처럼 남이 보면 안 되는 글은 저장하지 마세요(저장 파일에 그대로 적혀요).");
                    f.AddHeading("문장 찾기", "\uE721", "저장한 문장을 글자나 초성으로 찾아요", "자리 번호가 기억나지 않을 때");
                    AddShortcutSetting(f, "phrase_search", "문장 검색");
                    f.AddHeading("메모·글 정리", "\uE70B", "바로 적어 두거나 고른 글을 정리해요", "받아 적거나 목록에 번호를 붙일 때");
                    AddShortcutSetting(f, "quick_memo", "빠른 메모");
                    AddShortcutSetting(f, "text_tools", "글 정리·줄 번호");
                    AddShortcutSetting(f, "hangul_fix", "한/영 잘못 친 글 바로잡기");
                    f.AddNote(HangulFix.HowTo);
                    AddShortcutSetting(f, "smart_clip", "스마트 클립보드 열기");
                    f.AddNote("언제: 복사해 둔 글 중에서 골라 붙이고 싶을 때 · 어떻게: 이 키를 누르면 클립보드 판이 떠요. Win+V는 윈도우 기본 기능과 겹쳐 쓸 수 없는 PC가 많아서, 안 되면 Ctrl+Alt+V로 대신 정해져요.");
                    AddShortcutSetting(f, "paste_plain", "서식 떼고 붙여넣기");
                    f.AddCheck("붙일 때 줄바꿈 정리 (빈 줄 여러 개는 한 줄로, 줄 끝 공백 지우기)", PasteClean.TidyKey, true, "끄면 줄바꿈을 그대로 둬요.");
                    f.AddNote(PasteClean.HowTo);
                    f.AddEditorButton("서식 떼고 붙여넣기 창 열기", PasteCleanForm.Open, 260);
                    AddShortcutSetting(f, "symbol_pick", "특수기호 판");
                    f.AddNote(SymbolForm.HowTo);
                    f.AddReset(RegisterAll, "저장한 문장, 그룹, 빠른 실행 목록과 메모는 그대로 두어요.");
                    break;
                case SettingsGroup.Macro:
                    f.AddHeading("매크로 목록", "\uE8FD", "녹화한 매크로를 고치고 실행해요", "같은 클릭·입력을 날마다 되풀이할 때", true);
                    AddCardShortcut(f, "macro_pick", "판 열기");
                    AddCardShortcut(f, "macro_rec", "녹화 시작·끝");
                    AddCardShortcut(f, "macro_stop", "멈춤", true);
                    f.AddDiagram(new SettingsDiagram(new[] { "녹화", "동작 목록", "실행" }, new[] { "record", "list", "play" }),
                        "평소처럼 클릭하고 입력한 뒤, 동작 목록을 확인하고 같은 작업을 다시 실행해요.");
                    AddListLink(f, "macro", "매크로", 4);
                    f.AddNote("마우스 이동은 녹화하지 않아요. 실행 중에는 화면 위에 진행 표시가 떠요.");
                    f.AddNote("반복 방식은 매크로 화면의 '반복'에서 바로 골라요. 실행 단축키, 마우스 버튼, 사용할 앱은 매크로 편집에서 정해요.");
                    f.AddHeading("녹화할 때 보이는 것", "\uE7C8", "잘 녹화되는지 화면에서 바로 봐요", "녹화가 제대로 되는지 걱정될 때");
                    f.AddDiagram(new SettingsDiagram(1) { AccessibleName = "녹화 번호 점 견본" },
                        "파란 동그라미는 왼쪽 클릭, 주황 네모는 오른쪽 클릭, 겹 테두리는 두 번 클릭이에요.");
                    f.AddCheck("녹화 중 화면에 빨간 테두리 표시", "녹화빨간테두리", true, null);
                    f.AddCheck("녹화 중 누른 자리에 번호 점 보이기", ClickDots.SettingKey, true,
                        "언제: 녹화가 잘 되고 있는지 바로 볼 때. 번호 = 동작 목록 번호 · 파랑 동그라미 왼쪽 · 주황 네모 오른쪽 · 겹 테두리 두 번 클릭. 녹화를 끝내면 사라지고, 캡처에는 안 찍혀요.");
                    f.Draft.Default(ClickMerge.SettingKey, "0");
                    f.AddToggle("왼쪽 누름+뗌을 클릭 한 줄로 합치기", Store.GetBool(ClickMerge.SettingKey, false), delegate(bool v)
                    {
                        Store.SetBool(ClickMerge.SettingKey, v);
                        f.Draft.Later("leftclick", v ? (Action)delegate { BeginInvoke((Action)OfferLeftClicks); } : null);
                    }, ClickMerge.Skip);
                    f.AddReset(delegate { Store.SetBool(ClickMerge.SettingKey, false); f.Draft.Later("leftclick", null); }, null);
                    f.AddNote("언제: 동작 목록이 '누름'·'뗌' 두 줄씩이라 길 때. 켜면 새 녹화가 클릭 한 줄로 저장되고, [저장]할 때 이미 만든 매크로도 바꿀지 물어봐요. " + ClickMerge.Skip);
                    f.AddHeading("실행 전·실행 중", "\uE768", "천천히, 하나씩 확인하며 돌려요", "처음 만든 매크로를 시험할 때");
                    f.AddCheck("실행 전 동작 목록을 3초 보여 주기", "매크로미리보기", false, null);
                    f.AddCheck("한 단계씩 실행하기", "매크로단계실행", false, "전체 수동 매크로에 적용돼요. 실행을 시작한 뒤 다음 단계 키를 누를 때마다 한 동작씩 실행해요.");
                    f.AddNote("'다음 단계'·'마우스 좌표' 단축키는 " + MacroEngine.StepKeyPlace + "에서 바꿔요.");
                    AddCardShortcut(f, "macro_again", "마지막 매크로 한 번 더", changeButton: true);
                    f.AddHeading("사람 우선", "\uE962", "내가 마우스·키보드를 쓰면 잠깐 멈췄다 이어서 해요", "매크로가 도는 중에 다른 일을 할 때");
                    f.AddDiagram(new SettingsDiagram(new[] { "내가 움직임", "잠깐 멈춤", "이어서" }, new[] { "mouse", "clock", "play" }),
                        "내가 입력을 멈추고 1.5초 쉬면 매크로가 이어서 실행돼요.");
                    f.AddCheck("사람 우선 켜기", "매크로사람우선", true, "매크로와 내 손이 부딪히지 않게 해요. 내가 움직이는 동안은 기다렸다가 1.5초 쉬면 이어서 해요. (누르고 있는 동안 도는 매크로·한 단계씩 실행은 빼요)");
                    f.AddHeading("그림 설명서", "", "돌릴 때 단계마다 화면을 찍어 순서 설명서로 남겨요", "다른 사람에게 매크로 하는 일을 보여 주거나 직접 확인할 때");
                    f.AddCheck("매크로를 돌릴 때 그림 설명서 만들기", MacroGuide.SettingKey, false,
                        "켜 두면 매크로를 한 번 돌릴 때마다 단계별 화면(누른 자리는 빨간 동그라미)과 \"1. 여기 누르기\" 같은 글을 한 파일(.html)로 저장해요. 파일은 더블클릭하면 인터넷 창에서 열려요. 첫 바퀴만, 40장까지 남겨요. 화면이 그대로 찍히니 남에게 주기 전에 확인하세요.");
                    f.AddFolder("저장할 폴더", MacroGuide.FolderKey, MacroGuide.Folder, "기본 폴더(data\\그림설명서)", "그림 설명서를 저장할 폴더를 골라요.", "그림 설명서가 저장된 폴더를 열어요.");
                    f.AddNote("언제: 매크로가 어떤 순서로 무엇을 누르는지 눈으로 남기고 싶을 때. 어떻게: 위 칸을 켜고 매크로를 평소처럼 돌리면 끝나고 저장된 곳을 알려 줘요. 매크로 동작은 그대로예요.");
                    f.AddHeading("쉬는 시간·속도","\uE823", "동작 사이를 얼마나 쉴지 정해요", "느린 PC에서 순서가 꼬일 때");
                    f.AddCheck("반복 사이에 무작위로 쉬기", "매크로무작위쉼", false, null);
                    f.AddNumber("최소 쉬는 시간 (ms)", "매크로최소쉼", 300, 0, 60000, null);
                    f.AddNumber("최대 쉬는 시간 (ms)", "매크로최대쉼", 800, 0, 60000, "두 값 사이에서 고르고, 자리별 쉬는 시간 대신 사용해요.");
                    f.AddNumber("동작 사이 최소 간격 (ms)", "매크로최소간격", 0, 0, 1000, "느린 PC에서 클릭·입력 순서가 꼬이면 50~150으로 올려 보세요. 0이면 녹화한 그대로예요.");
                    f.AddHeading("안전하게", "\uEA18", "엉뚱한 창에 누르지 않게 막고, 끝나면 알려요", "정해 둔 프로그램에서만 돌릴 때");
                    f.AddCheck("앱 이름을 정한 매크로: 그 창이 없으면 멈추고 알리기", "매크로창없으면멈춤", true, "시작할 때와 클릭하기 직전에 확인해요.");
                    f.AddChoice("매크로 끝 소리", "소리.매크로끝", "끄기", Sounds.Names, null);
                    f.AddHeading("조건 맞으면 자동 실행", "\uE73E", "정한 조건이 되면 매크로가 혼자 시작해요", "같은 창이 뜰 때마다 같은 일을 할 때");
                    f.Draft.Default("매크로조건사용", "0");
                    f.AddToggle("조건에 맞으면 매크로 자동 실행", Store.GetBool("매크로조건사용", false), delegate(bool on)
                    { Store.SetBool("매크로조건사용", on); RefreshConditional(); });
                    f.AddReset(delegate { Store.SetBool("매크로조건사용", false); RefreshConditional(); });
                    f.AddEditorButton("자동 실행 조건 편집", delegate
                    {
                        using (var editor = MacroCondition.Edit(PackageMacros(), RefreshConditional)) editor.ShowDialog(f);
                    });
                    f.AddEditorButton("화면에 나타나면 자동 누르기 (조건 자동 누르기)", delegate { OpenAutoPress(); });
                    f.AddNote("조건 자동 누르기: 정한 창에 정한 버튼·글자가 보이면 척척이 대신 눌러요(아니면 다른 글자도). 새 규칙은 ‘시험 모드’로 시작해요. 위의 켜기 칸과 따로 켜고 꺼요.");
                    f.AddHeading("기록·옮기기", "\uE81C", "실행 기록을 보고, 매크로를 다른 PC로 옮겨요", "잘 돌았는지 확인하거나 PC를 바꿀 때");
                    f.AddCheck("매크로 목록에 아이콘 보이기", "매크로아이콘보이기", true, "아이콘은 매크로 편집의 '아이콘'에서 골라요.");
                    f.AddEditorButton("실행 기록 보기", delegate { using (var log = MacroRunLog.CreateViewer()) log.ShowDialog(f); });
                    f.AddEditorButton("매크로 한 파일로 내보내기", delegate { PackageDialog(f, false); });
                    f.AddEditorButton("매크로 한 파일에서 가져오기", delegate { PackageDialog(f, true); });
                    f.AddReset(delegate { ResetMacroPolishShortcuts(); });
                    f.AddReset(delegate { f.Draft.Later("macro-options", ResetMacroOptions); }, "모든 자리의 반복·속도·실행 조건을 초기화해요. 이름과 녹화한 동작은 그대로 두어요.");
                    break;
                case SettingsGroup.Screen:
                    f.AddHeading("캡처", "\uE722", "화면 일부를 찍어 저장하고 바로 붙여 넣어요", "보고서·메신저에 화면을 넣을 때", compact: true);
                    AddSnipKeyCard(f);
                    AddCardShortcut(f, "capture", "저장 + 복사");
                    AddCardShortcut(f, "capture_clip", "복사만");
                    AddCardShortcut(f, "capture_pin", "화면에 고정");
                    f.AddDiagram(new SettingsDiagram(new[] { "곳 고르기", "찍기", "저장·복사" }, new[] { "area", "camera", "box" }),
                        "찍을 곳을 끌어서 고른 뒤 문서나 메신저에서 Ctrl+V를 눌러 붙여 넣어요.", extraHeight: 8);
                    f.AddFolder("저장할 폴더", "캡처폴더", CaptureForm.CaptureDir, "기본 폴더");
                    f.AddFormatButtons("파일 형식", "캡처파일형식", new[] { "PNG", "JPG" }, new[] { "글자 선명", "파일 작게" });
                    f.AddCheck("찍은 뒤 작은 미리보기 보여 주기", "캡처미리보기", true, "찍은 그림을 바로 확인할 수 있게 화면에 작게 띄워요.");
                    f.AddCheck("'저장 + 복사'로 찍을 때 파일로도 저장하기", "캡처파일저장", true, "끄면 복사만 해요. Ctrl+V로 붙여 넣을 수 있어요.");
                    f.AddCheck("캡처 뒤 편집 창 열기 (빨간 네모·화살표·번호)", "캡처뒤편집", false,
                        "평소에는 끄고, 표시하고 싶을 때만 찍는 화면에서 7번(편집)을 누르세요. 켜면 1·2번으로 찍어도 항상 편집 창이 떠요. 원본은 먼저 복사·저장돼요.");
                    f.AddCheck("찍는 화면에 '모자이크' 단추 보이기 (이름·번호 가릴 때)", "캡처.모자이크단추", true,
                        "예: 명단이나 전화번호가 들어간 화면을 보낼 때 그 부분만 가려요. 안 쓰면 끄세요(M 키도 같이 꺼져요).");
                    f.AddCheck("찍는 화면에 '3초 뒤 찍기' 단추 보이기 (펼친 메뉴 찍을 때)", "캡처.지연단추", true,
                        "예: 오른쪽 클릭 메뉴처럼 손을 떼면 사라지는 화면을 찍을 때. 안 쓰면 끄세요(T 키도 같이 꺼져요).");
                    AddCardShortcut(f, "capture_delay", "3초 뒤 찍기");
                    f.AddNote("3초 뒤 찍기 — 언제: 메뉴를 펼친 모습처럼 누르고 있어야 보이는 화면을 찍을 때. 어떻게: 트레이 '화면 캡처 > 3초 뒤 찍기'(또는 찍는 화면에서 T) → 3·2·1 동안 화면을 준비하면 찍는 화면이 떠요.");
                    f.AddNote("창 하나만 찍기 — 언제: 한 프로그램 창만 깔끔하게 찍을 때. 어떻게: 찍는 화면에서 마우스를 그 창 위에 두고 W를 누르면 선택 테두리가 창에 딱 붙어요 → Enter.");
                    f.AddEditorButton("캡처 기록 보기", delegate { CaptureHistoryForm.OpenOrFocus(); });
                    f.AddNote("캡처 기록 — 언제: 방금 찍은 캡처가 어디 저장됐는지 볼 때. 어떻게: [캡처 기록 보기]를 열어 두고 캡처하면 새 줄이 맨 위에 들어와요(척척을 켠 동안 최근 100개).");
                    f.BeginDetails("captureDetails");
                    f.AddCheck("찍을 곳을 고를 때 십자선 보여 주기", "캡처십자선", true, "찍을 범위를 맞추기 쉽게 마우스에 가로·세로 선을 표시해요.");
                    f.AddChoice("캡처 소리", "소리.캡처", "끄기", Sounds.Names, null);
                    f.AddKeepChoice();
                    f.EndDetails();
                    f.AddHeading("화면에 고정한 캡처", "\uE718", "고정한 그림은 이렇게 다뤄요", "자료를 띄워 놓고 따라 할 때");
                    f.AddNote("캡처를 화면에 고정하면 드래그로 옮기고, 휠로 크기를 바꾸고, 두 번 눌러 닫아요.");
                    f.AddHeading("긴 화면 캡처", "\uE74B", "내려가며 찍어서 한 장으로 이어 붙여요", "긴 웹 페이지·표를 통째로 남길 때");
                    AddCardShortcut(f, "capture_long", "긴 화면 캡처");
                    f.AddReset(delegate { Hotkeys.ResetOne(Hotkeys.ById("capture_long")); });
                    f.AddChoice("긴 화면: 내리는 방식", "캡처.긴화면방식", "직접", new string[] { "직접", "자동" },
                        "직접 = 넓이를 고르면 천천히 내려가며 찍어요(아래 '바로 알아서 내리기'를 끄면 휠·Space로 시작). 안내판의 [끝내기](안내판 자리가 없으면 안 떠요)나 Enter·Esc로 마무리 · Space 멈춤/다시. Enter·Space·Esc는 마우스가 고른 칸 안에 있을 때 통해요. 휠 아래 = 더 빨리 · 휠 위 = 잘라내기(Edge·Chrome 위치 방식에서는 휠이 페이지를 그냥 움직여요). 자동 = 끝까지 알아서 내리고 혼자 끝나요(중간에 Esc·오른쪽 클릭으로 마무리).");
                    f.AddCheck("긴 화면(직접): 시작하면 바로 알아서 내리기 (끄면 휠·Space로 시작)", "캡처.긴화면자동내리기", true, null);
                    f.AddChoice("긴 화면(직접): 내려가는 빠르기", "캡처.긴화면속도", "보통", new string[] { "보통", "빠름", "아주 빠름" },
                        "빠를수록 금방 끝나지만, 앞 장과 겹치는 부분이 줄어서 비슷한 줄이 되풀이되는 표·흰 여백이 많은 곳은 가끔 어긋날 수 있어요. 그러면 '보통'으로 바꿔 주세요.");
                    f.AddChoice("긴 화면(자동): 한 번 내리고 기다리는 시간(밀리초)", "캡처.스크롤간격", "450", new string[] { "300", "450", "700", "1000" },
                        "캡처 화면에서 6번(긴 화면)을 고르고 내려갈 곳을 끌면, 휠로 조금씩 내리며 찍어 한 장으로 이어 붙여요. 화면이 느리게 그려지면 더 길게 해 주세요. Esc 또는 오른쪽 클릭으로 멈춰요.");
                    f.AddHeading("움직임 녹화", "\uE714", "화면 움직임을 짧은 영상으로 찍어요", "쓰는 법을 보여 주거나 오류 순간을 남길 때");
                    f.AddChoice("움직임 녹화 최대 길이(초)", "캡처.녹화초", "10", new string[] { "1", "2", "3", "4", "5", "6", "7", "8", "9", "10" },
                        "캡처 화면에서 5번(움직임 녹화)을 고르면 최대 이만큼 찍어요. 중간에 ESC를 누르면 바로 끝나요. Ctrl+V 하면 녹화 파일이 붙어요.");
                    f.AddFormatButtons("움직임 녹화 파일 형식", "캡처.녹화형식", new[] { "GIF", "MP4", "AVI" },
                        new[] { "메신저에서 움직임", "작고 선명", "어느 PC나" });
                    f.AddCheck("녹화 끝나면 자르기 창 보여 주기", "캡처.녹화편집", true, "어디서부터 어디까지 넣을지 고른 뒤 저장·복사해요. 끄면 찍은 그대로 바로 저장해요.");
                    f.AddHeading("글자 뽑기", "\uE8D2", "고른 곳의 글자를 읽어서 복사해요", "그림·PDF 속 글자를 옮겨 적을 때");
                    AddCardShortcut(f, "capture_ocr", "글자 뽑기", changeButton: true);
                    f.AddReset(delegate { Hotkeys.ResetOne(Hotkeys.ById("capture_ocr")); });
                    f.AddCheck("글자 뽑을 때 방식·영역 알려 주기", "글씨뽑기방식안내", true, "언제: 글자를 뽑을 때 어떻게 뽑는지 궁금할 때 켜 두세요. 어떻게: 뽑는 동안 '방식·영역'을, 끝나면 '뽑은 방식(언어·영역·확대)' 한 줄을 알림에 같이 보여 줘요. 끄면 예전처럼 글자 수와 앞부분만 보여요. 복사되는 글자와 다른 설정은 바뀌지 않아요.");
                    f.AddCheck("글자 뽑기: 클릭만 하면 창을 알아서 고르기", "글씨뽑기자동범위", false, "언제: 화면 속 창 하나의 글자를 통째로 뽑을 때. 어떻게: 글자 뽑기 화면에서 끌지 않고 한 번 클릭하면 마우스 아래 창이 자동으로 골라져 바로 읽어요(캡처 화면에서 W 키를 누른 것과 같아요). 일부만 뽑고 싶으면 평소처럼 끌어서 고르세요. 끄면 예전처럼 클릭만 해서는 아무 일도 안 일어나요.");
                    f.BeginDetails("ocrKoreanHelp", "한국어가 안 읽힐 때");
                    f.AddNote(OcrTools.LangHelp);
                    f.EndDetails();
                    f.AddHeading("형광펜", "\uE7E6", "화면 위에 반투명 선을 그어요", "화면을 함께 보며 중요한 곳을 짚을 때");
                    f.AddNote("번호 도장 (N)을 켜고 클릭하면 설명할 순서를 화면 위에 표시해요.");
                    var highlightSample = new SettingsDiagram(2) { AccessibleName = "형광펜 미리보기" };
                    f.AddDiagram(highlightSample, "아래에서 색·굵기·진하기를 바꾸면 이 선에 바로 보여요.");
                    f.AddPreview(highlightSample.Invalidate);
                    f.AddChoice("처음 색", "형광펜색", "0", new string[] { "0", "1", "2", "3", "4" },
                        null, new string[] { "노랑", "연두", "분홍", "하늘", "빨강" });
                    f.AddNumber("굵기", "형광펜굵기", 18, 4, 60, "그을 때 마우스 휠로도 바꿀 수 있어요.");
                    f.AddNumber("진하기 (%)", "형광펜진하기", 41, 15, 90, null);
                    f.AddHeading("지금 창 다루기", "\uE8A7", "쓰고 있는 창을 위에 두거나 비치게 해요", "두 창을 겹쳐 보며 옮겨 적을 때");
                    AddShortcutSetting(f, "win_top", "항상 위");
                    AddShortcutSetting(f, "win_dim", "반투명");
                    if (SeveralScreens) AddShortcutSetting(f, "win_monitor", "다음 모니터");
                    AddShortcutSetting(f, "win_layout", "창 배치 되돌리기");
                    AddShortcutSetting(f, "win_side", "두 창 나란히");
                    f.AddNote("두 창 나란히: 언제 — 문서를 보며 다른 창에 옮겨 적을 때. 어떻게 — 나란히 놓을 두 창 중 하나를 앞에 두고 단축키를 누르면, 지금 창은 왼쪽 절반·바로 앞에 쓰던 창은 오른쪽 절반으로 맞춰져요. 창이 하나뿐이면 안내만 해요.");
                    f.AddEditorButton("창 배치 저장·관리", delegate { using (var w = new WindowLayoutForm()) w.ShowDialog(f); });
                    f.AddNumber("창 불투명도 (%)", "창불투명도", 75, 35, 95, null);
                    break;
                case SettingsGroup.Format:
                    f.AddHeading("합계 검산", "\uE8EF", "엑셀 합계가 맞는지 대신 살펴봐요", "내역서·집계표를 보내기 전에");
                    f.AddEditorButton("합계 검산 열기", SumCheckForm.Open);
                    f.AddNote(SumCheckForm.HowTo);
                    f.AddHeading("날짜와 시각", "\uE787", "날짜를 원하는 모양으로 넣어요", "문서에 오늘 날짜를 넣을 때");
                    f.AddText("날짜 모양", "날짜모양", "yyyy. M. d.", delegate(string v) { return "예: " + SafeDate(v); });
                    f.AddText("날짜와 시각 모양", "날짜시각모양", "yyyy. M. d. HH:mm", delegate(string v) { return "예: " + SafeDate(v); });
                    f.AddNote("yyyy 연도 · M 월 · d 일 · MM/dd 두 자리 · ddd 요일 · HH 시 · mm 분 · tt 오전/오후");
                    AddWorkToolSettings(f, "date_calc");   // 651: 날짜 넣기 바로 아래에 날짜 계산(날짜끼리 한데)
                    f.AddCheck("근무일 계산에서 등록한 공휴일 빼기", "등록공휴일제외", true, null);
                    f.AddEditorButton("공휴일 목록 편집", delegate { using (var editor = new HolidayEditForm()) editor.ShowDialog(f); });
                    f.AddHeading("금액 한글", "\uE8C7", "숫자를 한글 금액으로 바꿔요", "계약서·품의에 금액을 적을 때");
                    f.AddCheck("금액 넣기 때 '일' 자동 붙이기 (일백·일천·일원)", "금액넣기일자동", true, null);
                    f.AddNote("금액을 한글로 적을 때 켜 두면 금액 넣기를 쓸 때마다 '일백만', '일원'처럼 '일'이 붙어요. 끄면 바로 아래 설정을 따라요.");
                    f.AddCheck("'일백', '일천'처럼 '일' 붙이기", "금액일붙이기", false, null);
                    f.AddText("금액 모양", "금액모양", "금{숫자}원(금{한글}원)", delegate(string v) { return "예: " + Money.Make(1500000); });
                    f.AddNote("{숫자}에는 1,500,000 같은 숫자, {한글}에는 백오십만 같은 한글이 들어가요.");
                    AddWorkToolSettings(f, "unit_convert");
                    f.AddNote("전력, 전선 단면적, 원·만원·억원 단위를 바꿔요.");
                    AddWorkToolSettings(f, "template_fill");
                    f.AddEditorButton("공문·내역서 틀 편집", delegate { using (var editor = new TemplateEditForm()) editor.ShowDialog(f); });
                    f.AddReset(RegisterAll, "저장한 공휴일과 공문·내역서 틀은 그대로 두어요.");
                    break;
                case SettingsGroup.Alarm:
                    f.AddNotifyKeyChoice();
                    f.AddChoice("알림 소리", "소리.알림", "별표", Sounds.Names, "소리 없이 알림을 받으려면 ‘끄기’를 골라요.");
                    f.AddCheck("매크로 도는 동안 알림 잠깐 쉬기", "매크로중부가쉬기", true, "알림 창이 매크로 클릭을 가로채지 않게, 매크로를 돌리거나 녹화하는 동안은 30초마다 다시 보고 끝난 뒤에 띄워요.");
                    f.AddNumber("'다시 알려 줘' 간격 (분)", "다시알림분", 5, 1, 60, null);
                    f.AddEditorButton("컴퓨터 끄기 예약 열기", PowerForm.Open);
                    f.AddNote(PowerPlan.HowTo);
                    f.AddReset(null, "등록한 알림 일정은 그대로 두어요.");
                    if (FeatureSwitch.On("alarms")) f.AddEditors(SettingsEditor("알리미"));
                    break;
                case SettingsGroup.General:
                    f.AddHeading("켜기·끄기", "\uE7E8", "척척을 켜고 끄는 것", "PC를 켤 때마다 알아서 켜지게 하고 싶을 때", true);
                    // 자동 시작(Windows 등록)은 [저장] 때 바꿔요
                    f.AddToggle("컴퓨터를 켜면 자동으로 켜기", Boot.IsOn() != f.Draft.Waiting("boot"),
                        delegate(bool v) { f.Draft.Later("boot", v == Boot.IsOn() ? null : (Action)delegate { Boot.Set(v); }); }, "윈도우를 켤 때마다 척척이 알아서 켜져요. 켜 두면 창은 띄우지 않고 알림 영역(작업표시줄 오른쪽)에서 조용히 시작해요. 바꾼 뒤 [저장]을 눌러야 적용돼요.");
                    f.AddEditorButton("위젯 설정 열기", delegate { OpenWidgetSettings(f); });
                    f.AddCheck("켤 때 마지막에 쓴 화면 바로 열기", "마지막화면열기", true, "끄면 켤 때 항상 홈 화면부터 보여요. 켜 두면 문장·빠른 실행·알림·매크로 중 마지막에 보던 화면이 바로 열려요.");
                    f.Draft.Default("윈도우키안내", "0");
                    f.Draft.Default("첫안내본", "0");
                    f.Draft.Default("트레이안내함", "0");
                    f.AddToggle("Windows 키를 길게 눌러 단축키 보기", showWinGuide, SetWinGuide);
                    f.AddReset(ResetGeneralOptions, "자동 시작을 끄고 단축키를 처음 값으로 되돌려요. 끈 기능은 모두 다시 켜져요.");
                    f.AddGeneralActions(delegate { if (f.Settle()) ShowWelcome(); },
                        delegate { Process.Start("explorer.exe", "\"" + Store.Dir + "\""); },
                        delegate { if (f.Settle()) Restart(); }, delegate { if (f.Settle()) Quit(); });
                    f.AddHeading("켜 두기", "\uE7E8", "화면과 프로그램이 꺼지지 않게 해요", "긴 작업을 걸어 두고 자리를 비울 때");
                    f.Draft.Default("꺼짐방지.화면", "1");
                    f.AddToggle("화면 꺼짐 방지 (지금 켜기)", KeepAwake.On, SetKeepAwake, KeepAwake.HowTo);
                    f.AddToggle("꺼짐 방지 중에 화면도 켜 두기", KeepAwake.KeepDisplay, delegate(bool v) { Store.SetBool("꺼짐방지.화면", v); if (KeepAwake.On) KeepAwake.Set(true); },
                        "끄면 컴퓨터는 안 자고 화면만 꺼져요.");
                    f.AddNote(KeepAwake.HowTo);
                    f.AddEditorButton("꺼진 프로그램 다시 켜기", ReviveForm.Open, 240);
                    f.AddNote(Revive.HowTo);
                    f.AddHeading("기능·트레이·단축키", "\uE71D", "쓸 기능을 고르고 시계 옆 메뉴·단축키 도움을 정해요", "안 쓰는 기능을 치우거나 단축키가 겹칠 때");   // 651: 단축키 줄도 있어 이름에 넣었어요
                    f.AddEditorButton("사용할 기능 고르기", delegate { if (f.Settle()) ShowFeatureSwitch(f); });
                    f.AddCheck("트레이 메뉴 맨 위에 자주 쓰는 기능 3개", "트레이자주쓰는", true, "단축키로 많이 쓴 기능이 ★로 맨 위에 와요.");
                    f.AddCheck("단축키가 겹치면 빈 키 추천", "빈키추천", true, "단축키 바꾸기 창에서 안 겹치는 키를 바로 골라 줘요.");
                    AddExtras4Settings(f);
                    AddQuickWheelSettings(f);
                    f.AddHeading("자동 보관·되돌리기", "\uE81C", "설정·문장·매크로를 알아서 남겨 둬요", "실수로 지우거나 바꿨을 때");
                    f.AddCheck("설정·문장·매크로 자동 보관", "자동보관", true, "저장할 때마다, 그리고 척척이 켜진 날 하루 한 번씩 설정 폴더의 ‘자동보관’에 남겨요.");
                    f.AddEditorButton("자동 보관에서 되돌리기", delegate { if (f.Settle()) OpenAutoKeep(f); });
                    f.AddNumber("최근 변경 보관 (개)", "자동보관.최근", 30, 1, 100, "최근에 바꾼 설정·문장·매크로를 이 개수만큼 남겨요. 마지막 되돌리기 직전 자료는 한 개 더 남겨요.");
                    f.AddNumber("날짜별 보관 (일)", "자동보관.날짜", 14, 1, 90, "척척을 켠 날마다 한 번씩 보관해요. 날짜별 보관은 최근 변경 보관과 따로 세어요.");
                    f.AddNote("날짜를 골라 되돌리면 척척이 다시 켜져요. 바꾸기 직전 자료도 보관해요.");
                    f.AddHeading("파일로 옮기기·백업", "\uE8B7", "파일 하나로 저장하고 다시 불러와요", "PC를 바꾸거나 따로 챙겨 둘 때");
                    f.AddEditorButton("다른 PC로 옮기기: 내보내기", delegate { MoveDialog(f, false); });
                    f.AddEditorButton("다른 PC에서 불러오기", delegate { MoveDialog(f, true); });
                    f.AddEditorButton(OldSettingsText, delegate { OldSettingsDialog(f); });
                    f.AddNote("새 판을 다른 폴더에 풀어 처음 켰을 때 쓰세요. 예전 척척 폴더(data)의 설정·단축키·문장·빠른 실행·알리미를 복사해 와요. 예전 파일은 그대로 두고, 지금 내용은 먼저 백업해요.");

                    f.AddNote("예전에 만든 .cheokset 설정 파일도 여기서 열 수 있어요.");
                    f.AddHeading("사용 기록", "\uE9D2", "얼마나 썼는지 남기고 오래된 것은 정리해요", "자주 쓰는 기능이 궁금할 때");
                    f.AddCheck("일일 단축키 사용 기록 남기기", "일일사용기록", true, null);
                    f.AddCheck("오래된 기록 자동 정리 (켤 때)", "기록자동정리", true, "매크로 실행 기록 2,000줄 · 오류 기록 1,000줄 · 일일 사용 기록 2년치만 남겨요.");
                    f.AddEditorButton("일일 사용 기록 보기", delegate { using (var log = DailyUsage.CreateViewer()) log.ShowDialog(f); });
                    f.AddReset(delegate { foreach (var item in FeatureSwitch.Items) Store.SetBool("기능." + item.Id, true); ApplyFeatureStates(); });
                    f.AddEditorView(delegate { return keySettingsPage ?? (keySettingsPage = KeyPage()); }, "단축키 모음", TakeOpenKeys());
                    break;
                case SettingsGroup.Look:
                    f.AddHeading("화면 모양", "\uE790", "밝기·색·글자 크기를 골라요", "눈이 편한 모양을 찾을 때");
                    f.AddNote("척척과 칸칸이 같은 규칙(색·둥근 모서리·큰 버튼)을 써요. [저장]을 누르면 바로 바뀌어요.");
                    f.AddCheck("새 대시보드 화면 쓰기 (왼쪽 메뉴 · 큰 카드 홈 · 찾기 칸)", "화면.대시보드", true, "끄면 예전 화면(시작하기 · 문장 · 빠른 실행 · 알림 · 매크로 탭)으로 돌아가요. 다음에 척척을 켤 때부터 바뀌어요.");
                    f.AddChoice("화면 모드", "화면.모드", Theme.DefaultMode, Theme.ModeNames, "밝게 · 어둡게 · Windows 설정 따라 — 실제 밝기가 바뀌면 [저장]할 때 척척이 다시 켜져요.");
                    f.AddChoice("대표 색", "화면.색", Theme.DefaultColor, PhoneUi.Look.ColorNames, "아래 탭·버튼·고른 칸 색이 바뀌어요.");
                    var skinSample = new SkinSample(f.Tips);   // 12/18 효과 H: 고른 색이 버튼·고른 칸에 바로 스며들어요
                    f.AddControl(skinSample);
                    f.AddPreview(skinSample.Refresh);
                    f.AddChoice("글자 크기", "화면.글자", "보통", PhoneUi.Look.SizeNames, "홈 타일과 목록 표 글자가 같이 커져요.");
                    f.AddHeading("홈 새 배치", "\uE80F", "홈 화면 모양을 새 배치로 보거나 예전 모습으로 돌려요", "홈이 답답하거나 예전이 편할 때");
                    f.AddCheck("윗줄 한 줄로 (인사말 · 찾기 · 마감일 · 도움말)", "화면.구상안.윗줄", true, "끄면 인사말·찾기 칸이 두 줄로 나뉘어요. 창이 좁으면 저절로 두 줄이 돼요.");
                    f.AddCheck("기능 줄을 한 줄로 (단추 없이 눌러 실행)", "화면.구상안.줄", true, "끄면 줄마다 [실행] 단추가 있고 설명이 두 줄까지 보여요. 켜면 줄 어디든 누르면 실행되고 단축키는 오른쪽 끝에 보여요.");
                    f.AddCheck("홈·내 목록·알림·설정 탭을 위쪽에", "화면.구상안.탭위", true, "끄면 탭이 예전처럼 창 아래쪽에 있어요.");
                    f.AddNote("바꾼 뒤 [저장]을 누르면 바로 적용돼요. 기능·단축키·저장한 값은 그대로예요.");
                    f.AddHeading("홈에 보일 기능", "\uE80F", "홈에 어떤 칸을 보일지 골라요", "홈을 단순하게 쓰고 싶을 때");
                    // 651: 홈에 무엇을 보일지 정하는 줄은 이 칸에 모아요(예전엔 화면 모양·홈 새 배치 칸에 흩어져 있었어요)
                    f.AddCheck("홈에 단축키 보이기", "화면.단축키칩", true, "홈 기능 줄 옆에 그 기능의 단축키를 작게 보여 줘요. 다 외웠으면 꺼도 돼요.");
                    f.AddCheck("홈에 '처음이세요?' 안내 카드 보이기", "화면.처음카드", false, "처음 안내는 홈 오른쪽 위 '❓ 도움말'에도 있어요.");
                    EnsureMainUi();
                    foreach (GuideInfo info in guides) f.AddCheck(info.Title, "화면.타일." + info.Title, !info.DefaultOff, null);
                    AddVisualFxSettings(f);   // 12/19: 시각 연출 4종(VisualFx.cs)
                    AddMotionSettings(f);   // 12/3: 움직임 고르기(HomeBoard.cs)
                    break;
            }
        }


        void ShowFeatureSwitch(SettingsForm owner)
        {
            using (var form = new Form { Text = "사용할 기능", ClientSize = new Size(395, 560), Font = Theme.Font(10f), StartPosition = FormStartPosition.CenterParent })
            {
                var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false,
                    AutoScroll = true, Padding = new Padding(13) };
                var values = new Dictionary<string, CheckBox>();
                // 651: 설정 왼쪽 목록과 같은 묶음 이름으로 나눠 보여요(무엇이 어디 설정인지 바로 알게)
                flow.Controls.Add(new Label { Text = "끈 기능은 홈·트레이·단축키에서 빠져요. 저장한 문장·매크로는 그대로 남고, 다시 켜면 돌아와요.",
                    AutoSize = true, MaximumSize = new Size(350, 0), ForeColor = Theme.Sub, Font = Theme.Font(9f), Margin = new Padding(3, 0, 3, 6) });
                var sections = new[] {
                    new { Name = "문장 넣기", Ids = new[] { "phrases", "memo", "text", "run" } },
                    new { Name = "매크로", Ids = new[] { "macro" } },
                    new { Name = "화면 도구", Ids = new[] { "screen", "highlight", "windows" } },
                    new { Name = "날짜·금액·계산", Ids = new[] { "format" } },
                    new { Name = "알리미", Ids = new[] { "alarms" } } };
                Action<FeatureSwitch.Item> addBox = delegate(FeatureSwitch.Item feature)
                {
                    var box = new CheckBox { Text = feature.Label, AutoSize = true, Checked = FeatureSwitch.On(feature.Id), Margin = new Padding(14, 2, 3, 2) };
                    values.Add(feature.Id, box); flow.Controls.Add(box);
                };
                foreach (var section in sections)
                {
                    flow.Controls.Add(new Label { Text = section.Name, AutoSize = true, Font = Theme.Bold(10f), ForeColor = Theme.Ink, Margin = new Padding(3, 10, 3, 2) });
                    foreach (string id in section.Ids)
                        foreach (var feature in FeatureSwitch.Items) if (feature.Id == id) addBox(feature);
                }
                foreach (var feature in FeatureSwitch.Items) if (!values.ContainsKey(feature.Id)) addBox(feature);   // 묶음에 없는 새 기능도 빠지지 않게
                var save = Ui.MainButton("저장", new Rectangle(0, 0, 90, 38)); save.Dock = DockStyle.Bottom;
                Func<bool> apply = delegate
                {
                    foreach (var item in values)
                        if (FeatureSwitch.On(item.Key) != item.Value.Checked) Store.SetBool("기능." + item.Key, item.Value.Checked);
                    ApplyFeatureStates(); return true;
                };
                save.Click += delegate { apply(); form.DialogResult = DialogResult.OK; form.Close(); };
                form.Controls.Add(flow);
                Button cancel = SaveAsk.Footer(form, save);
                SaveAsk.Attach(form, cancel, delegate { return values.Any(item => FeatureSwitch.On(item.Key) != item.Value.Checked); }, apply);
                Soft.Skin(form);   // 651: 어두운 모드에서도 묶음 제목·설명이 보이게 바탕까지 스킨
                form.ShowDialog(owner);
            }
        }

        MacroBook PackageMacros()
        {
            if (loadedFeatures.Contains("macro")) return Macros;
            var copy = new MacroBook(); copy.Load(); return copy;
        }

        void PackageDialog(SettingsForm owner, bool read)
        {
            if (!owner.Settle()) return;
            if (read && (macro.Recording || macro.Playing || editingMacro))
            { Toast.Show("매크로 실행이나 편집을 먼저 끝내 주세요."); return; }
            using (FileDialog dialog = read ? (FileDialog)new OpenFileDialog() : new SaveFileDialog())
            {
                dialog.Filter = "척척 도우미 매크로 (*.cheokmacro)|*.cheokmacro";
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                if (read && SkinBox.Show(owner, "매크로 자리 열 개를 가져온 내용으로 바꿀까요?",
                    owner.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                try
                {
                    string root = Path.GetPathRoot(Path.GetFullPath(dialog.FileName));
                    if (root.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(root).DriveType == DriveType.Network)
                        throw new IOException("컴퓨터에 연결된 로컬 드라이브의 파일을 골라 주세요.");
                    if (!read) LocalPackages.ExportMacros(dialog.FileName, PackageMacros());
                    else
                    {
                        var destination = FeatureSwitch.On("macro") ? Macros : new MacroBook();
                        destination.ImportFrom(LocalPackages.ReadMacros(dialog.FileName));
                        LastMacro.Forget();   // 가져오면 '한 번 더' 기억은 비워요
                        if (FeatureSwitch.On("macro")) { loadedFeatures.Add("macro"); MacrosChanged(); FillMacroList(); }
                    }
                    Toast.Show(read ? "가져왔어요." : "파일로 저장했어요.");
                }
                catch (Exception error) { SkinBox.Show(owner, error.Message, "파일 처리 실패"); }
            }
        }

        // 설정 + 자주 쓰는 문장(그룹 포함)·빠른 실행 목록·알리미를 .cheokall 파일 하나로 옮겨요.
        void MoveDialog(SettingsForm owner, bool read)
        {
            if (!owner.Settle()) return;
            using (FileDialog dialog = read ? (FileDialog)new OpenFileDialog() : new SaveFileDialog())
            {
                dialog.Filter = "척척 도우미 옮기기 파일 (*.cheokall)|*.cheokall";
                if (read) dialog.Filter = "척척 도우미 파일 (*.cheokall, *.cheokset)|*.cheokall;*.cheokset";
                else dialog.FileName = "척척옮기기_" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".cheokall";
                if (dialog.ShowDialog(owner) != DialogResult.OK) return;
                bool legacy = read && String.Equals(Path.GetExtension(dialog.FileName), ".cheokset", StringComparison.OrdinalIgnoreCase);
                if (legacy && (macro.Recording || macro.Playing || editingMacro))
                { Toast.Show("매크로 실행이나 편집을 먼저 끝내 주세요."); return; }
                if (read && SkinBox.Show(owner, legacy ? "이 파일의 설정을 적용할까요?" : "설정, 자주 쓰는 문장, 빠른 실행 목록, 알리미를 이 파일 내용으로 바꿀까요?\n\n지금 내용은 " + Store.DataName + "\\가져오기전_백업 폴더에 먼저 남겨 둬요.",
                    owner.Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
                try
                {
                    if (!read)
                    {
                        LocalPackages.ExportAll(dialog.FileName);
                        Toast.Show("파일 하나로 저장했어요.\n이 파일을 다른 PC에서 '다른 PC에서 불러오기'로 열면 돼요.");
                        return;
                    }
                    if (legacy)
                    {
                        string root = Path.GetPathRoot(Path.GetFullPath(dialog.FileName));
                        if (root.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(root).DriveType == DriveType.Network)
                            throw new IOException("컴퓨터에 연결된 로컬 드라이브의 파일을 골라 주세요.");
                        LocalPackages.ImportSettings(dialog.FileName);
                    }
                    else
                    {
                        LocalPackages.ImportAll(dialog.FileName);
                        LastMacro.Forget();
                        Phrases = new PhraseBook(); Phrases.Load(); loadedFeatures.Add("phrases");
                        Runs = new RunBook(); Runs.Load(); loadedFeatures.Add("run");
                        Alarms.Load(); loadedFeatures.Add("alarms");
                        FillPhraseGrid(); FillRunGrid(); FillAlarmGrid();
                    }
                    showWinGuide = Store.GetBool("윈도우키안내", true);
                    if (showWinGuide) EnableWinGuide(); else DisableWinGuide();
                    ApplyFeatureStates();
                    owner.Close();
                    Toast.Show(legacy ? "설정을 불러왔어요." : "불러왔어요. 예전 내용은 " + Store.DataName + "\\가져오기전_백업 에 있어요.");
                }
                catch (Exception error) { SkinBox.Show(owner, error.Message, "파일 처리 실패"); }
            }
        }

        void AddShortcutSetting(SettingsForm form, string id, string label)
        {
            HotkeyDef key = Hotkeys.ById(id);
            form.AddToolShortcut(key, delegate { ChangeKey(key); }, label);
            form.AddReset(delegate { Hotkeys.ResetOne(key); });
        }

        void AddCardShortcut(SettingsForm form, string id, string label, bool escape = false, bool changeButton = false)
        {
            HotkeyDef key = Hotkeys.ById(id);
            form.AddChipShortcut(key, delegate { ChangeKey(key, form); }, label, escape, changeButton);
        }

        void AddWorkToolSettings(SettingsForm form, string id)
        {
            HotkeyDef key = Hotkeys.ById(id);
            if (id == "unit_convert") form.AddHeading(key.Label, "\uE8EF", "전력·전선 단면적·원 단위를 바꿔요", "도면·내역서의 숫자를 바꿔 적을 때");
            else if (id == "date_calc") form.AddHeading(key.Label, "\uE823", "날짜 차이와 근무일을 세요", "기한·공사 일수를 셀 때");
            else form.AddHeading(key.Label, "\uE8A5", "정해 둔 틀의 빈칸을 채워 넣어요", "공문·내역서를 되풀이해 만들 때");
            form.AddToggle(key.Label + " 사용", key.Enabled, delegate(bool enabled)
            {
                Store.SetBool(key.WorkToolSetting, enabled);
                RegisterAll();
            });
            form.AddToolShortcut(key, delegate { ChangeKey(key); });
            form.AddReset(delegate
            {
                Store.SetBool(key.WorkToolSetting, true);
                Store.Set("단축키." + id, key.Default);
            });
        }

        void SetWinGuide(bool enabled)
        {
            showWinGuide = enabled;
            Store.SetBool("윈도우키안내", enabled);
            winGesture.ShouldShow(false, false, 0);
            if (enabled) EnableWinGuide();
            else { DisableWinGuide(); CloseWinGuide(); }
        }

        void ResetGeneralOptions()
        {
            if (settingsWindow != null) settingsWindow.Draft.Later("boot", Boot.IsOn() ? (Action)delegate { Boot.Set(false); } : null);
            else if (Boot.IsOn()) Boot.Set(false);
            SetWinGuide(true);
            Store.SetBool("첫안내본", false);
            Store.SetBool("트레이안내함", false);
            ResetHotkeys();
        }

        void ResetHotkeys()
        {
            Hotkeys.ResetAll();
            RegisterAll();
            FillPhraseGrid();
            FillRunGrid();
        }

        void ResetMacroPolishShortcuts()
        {
            foreach (string id in new[] { "macro_next", "mouse_coords", "macro_again" }) Hotkeys.ResetOne(Hotkeys.ById(id));
            RegisterAll();
        }

        void ResetMacroOptions()
        {
            if (macro.Recording || macro.Playing)
            {
                SkinBox.Show(settingsWindow, "녹화나 실행을 먼저 멈춰 주세요.", "매크로 설정");
                return;
            }
            var book = PackageMacros();
            var initial = new Macro();
            foreach (Macro m in book.Items)
            {
                string ranAs = LastMacro.Conditions(m);
                m.Mode = initial.Mode; m.Repeat = initial.Repeat; m.Speed = initial.Speed; m.Gap = initial.Gap;
                m.RepeatSeconds = initial.RepeatSeconds; m.UntilMinute = initial.UntilMinute; m.ControlSeparate = initial.ControlSeparate;
                m.Hotkey = initial.Hotkey; m.MouseButton = initial.MouseButton; m.AppName = initial.AppName;
                m.OldList = initial.OldList;
                LastMacro.ForgetIfChanged(m, ranAs);
            }
            Store.SetBool("무한반복안내본", false);
            book.SaveMeta();
            MacrosChanged();
            FillMacroList();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (dash != null && dash.HandleKey(keyData)) return true;   // Ctrl+K = 찾기 칸(이 창 안에서만)
            if (keyData == Keys.F1 && HelpKey.F1Opens()) { HelpForm.Open(null); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // ───── 처음 안내 / 단축키 모음 ─────
        WidgetWindow desktopWidget;

        internal void RefreshWidget()
        {
            if (desktopWidget == null && Store.GetBool(WidgetOptions.Enabled, false))
                desktopWidget = new WidgetWindow(RunWidgetItem, WidgetShortcut, false);
            else if (desktopWidget != null && !desktopWidget.IsDisposed)
                desktopWidget.Reload();
        }

        internal void OpenWidgetSettings(IWin32Window owner = null)
        {
            using (var widget = new WidgetSettings(RefreshWidget))
                widget.ShowDialog(owner ?? (Form)settingsWindow ?? this);
        }

        static string WidgetShortcut(string id)
        {
            HotkeyDef key = Hotkeys.ById(id);
            return key == null ? "" : Hotkeys.Show(key);
        }

        void RunWidgetItem(string id)
        {
            if (id == "off") { Store.SetBool(WidgetOptions.Enabled, false); RefreshWidget(); return; }
            if (id == "tools")
            {
                ShowMain();
                if (dash != null) { dash.ShowPage(DashShell.PHome); return; }
                if (tabs != null) { tabs.SelectedIndex = 0; ShowHomeTiles(); SyncNav(); }
                return;
            }
            if (id == "capture" || id == "capture_ocr")
            {
                if (!FeatureSwitch.On("screen")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
                if (desktopWidget != null && !desktopWidget.IsDisposed) desktopWidget.Suppress(true);
                StartCapture(id == "capture" ? CapMode.SaveCopy : CapMode.Ocr,
                    delegate { if (desktopWidget != null && !desktopWidget.IsDisposed) desktopWidget.Suppress(false); });
                return;
            }
            Action action = MakeAction(id);
            if (action != null) action();
        }

        void ShowFirstSetup()
        {
            DialogResult result;
            using (var card = new FirstSetupCard()) result = card.ShowDialog(this);
            if (result == DialogResult.OK) Store.SetBool("첫안내본", true);
            if (result == DialogResult.Retry) OpenSettings(SettingsGroup.General);
        }

        public void ShowWelcome()
        {
            using (WelcomeForm f = new WelcomeForm()) f.ShowDialog((Form)settingsWindow ?? this);
            Store.SetBool("첫안내본", true);
            if (tabs != null) tabs.SelectedIndex = 0;
            if (practice != null) practice.Focus();
        }

        bool openKeysNext;
        bool TakeOpenKeys() { bool v = openKeysNext; openKeysNext = false; return v; }
        // 단축키 모음 판의 '✎ 바꾸기' → 설정 > 일반 > 단축키 모음 쪽을 바로 열어요
        void OpenKeySettings()
        {
            openKeysNext = true;
            ShowMain();
            OpenSettings(SettingsGroup.General);
            openKeysNext = false;
        }

        CheatSheetForm cheat;
        void ShowCheatSheet()
        {
            if (cheat != null && !cheat.IsDisposed) { cheat.Close(); return; }
            Typer.WaitKeysUp();
            cheat = new CheatSheetForm(OpenKeySettings, ChangeKeyOnBoard, ResetHotkeys, StatusOf);
            cheat.Show(); cheat.Activate(); Native.SetForegroundWindow(cheat.Handle);
        }

        TabPage AlarmPage()
        {
            TabPage p = Page("알리미");
            alarmGrid = Ui.Grid();
            alarmGrid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "켜기", Width = 60 });
            alarmGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "시각 (예: 11:50)", Width = 140, SortMode = DataGridViewColumnSortMode.NotSortable });
            DataGridViewComboBoxColumn rep = new DataGridViewComboBoxColumn { HeaderText = "반복", Width = 100, FlatStyle = FlatStyle.Flat };
            rep.Items.AddRange(AlarmBook.Repeats);
            alarmGrid.Columns.Add(rep);
            alarmGrid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "알려 줄 내용", AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, SortMode = DataGridViewColumnSortMode.NotSortable });
            alarmGrid.CurrentCellDirtyStateChanged += delegate { if (alarmGrid.IsCurrentCellDirty && !(alarmGrid.CurrentCell is DataGridViewTextBoxCell)) alarmGrid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            alarmGrid.CellValueChanged += delegate(object s, DataGridViewCellEventArgs e) { if (!loadingGrid && e.RowIndex >= 0) ReadAlarms(); };
            alarmGrid.DataError += delegate(object s, DataGridViewDataErrorEventArgs e) { e.ThrowException = false; };

            Panel bar = new Panel { Dock = DockStyle.Bottom, Height = 54 };
            Button add = Ui.MainButton("+ 알림 추가", new Rectangle(0, 10, 140, 38));
            Button del = Ui.SubButton("고른 알림 지우기", new Rectangle(150, 10, 160, 38));
            Button test = Ui.SubButton("알림 미리 보기", new Rectangle(320, 10, 140, 38));
            add.Click += delegate
            {
                Alarm a = new Alarm { Time = DateTime.Now.AddMinutes(5).ToString("HH:mm"), Message = "" };
                HoldAlarms();
                Alarms.Items.Add(a); Alarms.Save(); FillAlarmGrid(); ScheduleAlarm();
                alarmGrid.CurrentCell = alarmGrid.Rows[alarmGrid.Rows.Count - 1].Cells[3];
                alarmGrid.BeginEdit(true);
            };
            del.Click += delegate
            {
                if (alarmGrid.CurrentCell == null) return;
                int r = alarmGrid.CurrentCell.RowIndex;
                if (r < 0 || r >= Alarms.Items.Count) return;
                Alarm a = Alarms.Items[r];
                if (SkinBox.Show(this, "'" + a.Time + " " + a.Message + "' 알림을 지울까요?", "척척 도우미", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                HoldAlarms();
                Alarms.Items.RemoveAt(r); Alarms.Save(); FillAlarmGrid(); ScheduleAlarm();
            };
            test.Click += delegate { FireAlarm(new Alarm { Message = "알림은 이렇게 떠요!" }); };
            tips.SetToolTip(add, "5분 뒤 알림이 하나 생겨요. 시각과 내용을 고쳐 쓰세요.");
            tips.SetToolTip(del, "표에서 고른 줄의 알림을 지워요 (한 번 더 물어봐요)");
            tips.SetToolTip(test, "알림이 어떻게 뜨는지 지금 보여 줘요");
            bar.Controls.AddRange(new Control[] { add, del, test });

            FillAlarmGrid();
            p.Controls.Add(alarmGrid);
            p.Controls.Add(bar);
            p.Controls.Add(Tip("정한 시각이 되면 화면 가운데에 알림이 떠요. '평일'은 토·일요일에는 쉬고, '한번'은 한 번 울리면 꺼져요. 척척 도우미가 켜져 있어야 울려요."));
            return p;
        }

        void FillAlarmGrid()
        {
            if (alarmGrid == null) return;
            loadingGrid = true;
            alarmGrid.Rows.Clear();
            foreach (Alarm a in Alarms.Items)
            {
                string rep = Array.IndexOf(AlarmBook.Repeats, a.Repeat) >= 0 ? a.Repeat : "매일";
                int r = alarmGrid.Rows.Add(a.On, a.Time, rep, a.Message);
                MarkTime(r);
            }
            loadingGrid = false;
        }

        void MarkTime(int r)
        {
            int h, m;
            object v = alarmGrid.Rows[r].Cells[1].Value;
            bool ok = AlarmBook.TryTime(v == null ? "" : v.ToString(), out h, out m);
            alarmGrid.Rows[r].Cells[1].ErrorText = ok ? "" : "시각을 11:50 처럼 적어 주세요";
            alarmGrid.Rows[r].Cells[1].Style.BackColor = ok ? Theme.Panel : Theme.Bad;
        }

        // 설정 창이 열려 있으면 알림 목록 변경은 [저장] 때 파일에 써요
        void HoldAlarms()
        {
            if (settingsWindow == null || settingsWindow.Draft.Holds("alarms")) return;
            AlarmBook book = Alarms;
            book.Held = true;
            settingsWindow.Draft.Hold("alarms",
                delegate { var disk = new AlarmBook(); disk.Load(); return !disk.Lines().SequenceEqual(book.Lines()); },
                book.WriteNow,
                delegate { book.Load(); FillAlarmGrid(); ScheduleAlarm(); },
                delegate { book.Held = false; });
        }

        // 고치는 중에 '한번' 알림이 울리면 파일에도 꺼짐으로 남겨요(취소해도 다시 안 울리게)
        static void OnceFiredOnDisk(Alarm fired)
        {
            var disk = new AlarmBook();
            disk.Load();
            Alarm same = disk.Items.FirstOrDefault(x => x.On && x.Repeat == "한번" && x.Time == fired.Time && x.Message == fired.Message);
            if (same != null) { same.On = false; disk.WriteNow(); }
        }

        void ReadAlarms()
        {
            HoldAlarms();
            for (int r = 0; r < alarmGrid.Rows.Count && r < Alarms.Items.Count; r++)
            {
                DataGridViewRow row = alarmGrid.Rows[r];
                Alarm a = Alarms.Items[r];
                a.On = row.Cells[0].Value is bool && (bool)row.Cells[0].Value;
                string t = row.Cells[1].Value == null ? "" : row.Cells[1].Value.ToString();
                int h, m;
                if (AlarmBook.TryTime(t, out h, out m)) t = h.ToString("00") + ":" + m.ToString("00");
                a.Time = t;
                a.Repeat = row.Cells[2].Value == null ? "매일" : row.Cells[2].Value.ToString();
                a.Message = row.Cells[3].Value == null ? "" : row.Cells[3].Value.ToString();
                MarkTime(r);
            }
            Alarms.Save();
            ScheduleAlarm();
        }

        // ───── 단축키 모음 쪽 (2026-12-20 시안 ①② 개편 · ShortcutUi.cs) ─────
        ShortcutBoardPanel shortcutBoard;
        TextBox keyFilter;
        Label keyInfo, keyWarn;

        TabPage KeyPage()
        {
            TabPage p = Page("단축키");
            p.Padding = new Padding(0);
            shortcutBoard = new ShortcutBoardPanel(
                StatusOf,
                delegate(HotkeyDef d) { ChangeKeyOnBoard(d, (Form)settingsWindow ?? this, shortcutBoard); },
                delegate
                {
                    if (settingsWindow != null) settingsWindow.Draft.Edit(ResetHotkeys);
                    else ResetHotkeys();
                },
                delegate(ShortcutChangeRecord rec)
                {
                    Action undo = delegate { CheatSheetForm.RestoreRecord(rec); };
                    if (settingsWindow != null) settingsWindow.Draft.Edit(undo);
                    else undo();
                    RegisterAll();
                    FillPhraseGrid();
                    FillRunGrid();
                });
            keyFilter = shortcutBoard.SearchBox;
            p.Controls.Add(shortcutBoard);
            return p;
        }

        void FillKeyList()
        {
            if (shortcutBoard != null && !shortcutBoard.IsDisposed) shortcutBoard.RefreshData();
            if (cheat != null && !cheat.IsDisposed) cheat.Board.RefreshData();
        }

        void ChangeKey(HotkeyDef d) { ChangeKey(d, (Form)settingsWindow ?? this); }

        void ChangeKey(HotkeyDef d, Form owner)
        {
            ChangeKeyOnBoard(d, owner, shortcutBoard);
        }

        void ChangeKeyOnBoard(HotkeyDef d, Form owner, ShortcutBoardPanel board)
        {
            if (d == null) return;
            UnregisterAll();   // 바꾸는 동안 기존 단축키가 먼저 잡아채지 않게
            ShortcutChangeRecord rec = null;
            using (KeyCaptureForm f = new KeyCaptureForm(d))
            {
                f.ShowDialog(owner);
                if (f.Result != null)
                {
                    Action write = delegate { rec = CheatSheetForm.CaptureRecordAndApply(d, f.Result, f.TurnOff); };
                    var settings = owner as SettingsForm;
                    var editor = owner as MacroEditForm;
                    if (settings != null) settings.Draft.Edit(write);
                    else if (editor != null) editor.Draft.Edit(write);
                    else write();
                }
            }
            RegisterAll();
            FillPhraseGrid();
            FillRunGrid();
            if (rec != null && board != null && !board.IsDisposed) board.NotifySaved(rec);
        }

    }

    public static class Boot
    {
        internal static string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";   // 시험 때만 다른 자리로 바꿈
        internal const string Name = "CheokCheokShare";     // 공유판은 따로: 개인판의 로그인 실행 등록을 덮어쓰거나 지우지 않게(12/2)
        const string OldName = "CheokCheokHelper";
        // 예전 공유판은 개인판과 같은 이름을 썼어요. 그 값이 '바로 이 파일'을 가리킬 때만 새 이름으로 옮기고, 아니면 손대지 않아요.
        internal static void AdoptOld(string exe)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    string old = k.GetValue(OldName) as string;
                    if (old == null || !old.StartsWith("\"" + exe + "\"", StringComparison.OrdinalIgnoreCase)) return;
                    k.SetValue(Name, old);
                    k.DeleteValue(OldName);
                }
            }
            catch (Exception e) { Store.Log("자동 시작 옮기기 " + e.Message); }
        }
        public static bool IsOn()
        {
            try { using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue(Name) != null; }
            catch { return false; }
        }
        internal static void ApplyFirstDefault()
        {
            if (Store.Get("자동실행.선택함", null) != null ||
                Store.ReadLines("settings.txt").Any(line => line.IndexOf('=') > 0)) return;
            if (IsOn()) Store.SetBool("자동실행.선택함", true);
            else Set(true);
        }

        public static void Set(bool on)
        {
            try
            {
                using (Microsoft.Win32.RegistryKey k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (on) k.SetValue(Name, "\"" + Application.ExecutablePath + "\" /tray");
                    else if (k.GetValue(Name) != null) k.DeleteValue(Name);
                }
                Store.SetBool("자동실행.선택함", true);
            }
            catch (Exception e) { Store.Log("자동 시작 " + e.Message); SkinBox.Show("자동 시작을 바꾸지 못했어요.\n" + e.Message, "척척 도우미"); }
        }
    }

    // ───────────────────────── 🗂 캡처 보관 기간 (2026-12-01 · 기본 '계속' = 아무것도 안 지움) ─────────────────────────
    // 30일/90일을 고른 경우에만, 캡처 폴더 '바로 안'의 척척이 만든 파일(캡처_… · 녹화_…)이 그보다 오래됐으면 휴지통으로 보내요(완전 삭제 X).
    // 폴더 밖·하위 폴더·다른 이름의 파일·이동식/네트워크 드라이브는 절대 안 건드려요.
    internal static class CaptureKeep
    {
        internal static readonly string[] Names = { "계속", "30일", "90일" };
        internal static int DaysOf(string v) { return v == "30일" ? 30 : v == "90일" ? 90 : 0; }
        internal static int Days() { return DaysOf(Store.Saved("캡처보관", "계속")); }

        static bool SafeDir(string dir)
        {
            try
            {
                if (string.IsNullOrEmpty(dir)) return false;
                string full = Path.GetFullPath(dir).TrimEnd('\\');
                string root = Path.GetPathRoot(full) ?? "";
                if (full.Length <= root.TrimEnd('\\').Length) return false;   // 드라이브 맨 위는 안 됨
                string low = full.ToLowerInvariant();
                if (root.StartsWith("\\\\")) return false;                      // 네트워크 폴더는 휴지통이 없어 완전 삭제될 수 있음
                return new DriveInfo(root).DriveType == DriveType.Fixed;
            }
            catch { return false; }
        }

        static bool Mine(FileInfo f)
        {
            string e = f.Extension.ToLowerInvariant();
            return (f.Name.StartsWith("캡처_", StringComparison.Ordinal) || f.Name.StartsWith("녹화_", StringComparison.Ordinal))
                && (e == ".png" || e == ".jpg" || e == ".jpeg" || e == ".gif" || e == ".mp4" || e == ".avi");
        }

        internal static List<FileInfo> All(string dir)
        {
            var list = new List<FileInfo>();
            try { if (SafeDir(dir) && Directory.Exists(dir)) foreach (FileInfo f in new DirectoryInfo(dir).GetFiles()) if (Mine(f)) list.Add(f); }
            catch (Exception e) { Store.Log("캡처 보관 목록 " + e.Message); }
            return list;
        }

        // 판정: days 일보다 더 오래 전에 마지막으로 바뀐 파일 (days <= 0 이면 없음)
        internal static List<FileInfo> Old(string dir, int days, DateTime now)
        {
            if (days <= 0) return new List<FileInfo>();
            DateTime cutoff = now.AddDays(-days);
            return All(dir).Where(f => f.LastWriteTime < cutoff).ToList();
        }

        internal static string SizeText(IEnumerable<FileInfo> files)
        {
            long total = 0; int n = 0;
            foreach (FileInfo f in files) { total += f.Length; n++; }
            return n + "장 · " + (total / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        }

        // 휴지통으로 보내고 보낸 장수를 돌려줘요 (파일 하나가 안 돼도 나머지는 계속)
        internal static int Sweep(string dir, int days, DateTime now)
        {
            int moved = 0;
            foreach (FileInfo f in Old(dir, days, now))
            {
                try
                {
                    Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(f.FullName, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs,
                        Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin, Microsoft.VisualBasic.FileIO.UICancelOption.DoNothing);
                    moved++;
                }
                catch (Exception e) { Store.Log("캡처 보관 휴지통 " + f.Name + " " + e.Message); }
            }
            return moved;
        }

        // 켠 뒤 잠시 뒤와 6시간마다 한 번 (보관이 '계속'이면 아무것도 안 해요)
        internal static void SweepIfOn()
        {
            int days = Days();
            if (days <= 0 || Store.Get("캡처폴더", "") != Store.Saved("캡처폴더", "")) return;   // 아직 [저장] 안 한 폴더는 안 건드림
            ThreadPool.QueueUserWorkItem(delegate
            {
                try { int n = Sweep(CaptureForm.CaptureDir(), days, DateTime.Now); if (n > 0) Store.Log("캡처 보관 " + days + "일: " + n + "장을 휴지통으로 보냈어요"); }
                catch (Exception e) { Store.Log("캡처 보관 " + e.Message); }
            });
        }

        internal static string Selftest(string dir, int days, bool doIt)
        {
            var sb = new StringBuilder();
            DateTime now = DateTime.Now;
            sb.AppendLine("폴더 " + dir + " · 안전 " + SafeDir(dir));
            sb.AppendLine("전체 " + SizeText(All(dir)));
            foreach (int d in new[] { 0, 30, 90 }) sb.AppendLine(d + "일: 지울 것 " + SizeText(Old(dir, d, now)) + " → " + string.Join(", ", Old(dir, d, now).Select(f => f.Name).ToArray()));
            if (doIt) sb.AppendLine("휴지통으로 보냄(" + days + "일): " + Sweep(dir, days, now) + "장 · 남음 " + SizeText(All(dir)));
            return sb.ToString();
        }
    }

    // 업데이트 뒤 처음 켤 때 작은 카드로 보여 주고(포커스 안 뺏음 · 20초 뒤 접힘), 트레이 '✨ 새로 생긴 것'에서 언제든 다시 봐요.

    // ───────────────────────── 🖥 모니터 2~3대 공통 (2026-12-01) ─────────────────────────
    // 좌표는 모두 '진짜 픽셀'(Per-Monitor V2) · 왼쪽·위쪽 모니터는 음수 좌표 · 전체 = 가상 화면(SystemInformation.VirtualScreen)
    // 캡처·창 배치·매크로 클릭·화면 찾기가 같이 쓰는 함수 모음. 순수 계산 함수는 가짜 모니터로 시험(/selftest-multimon).
    public static class MultiMon
    {
        public struct Mon { public Rectangle Bounds, Work; public double Scale; public bool Primary; }

        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("shcore.dll")] static extern int SetProcessDpiAwareness(int value);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr hm, int type, out uint x, out uint y);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Native.PT pt, uint flags);

        public static string DpiMode = "";

        // 창을 하나도 만들기 전에 한 번: 모니터별 V2 → 모니터별 → 예전(시스템) 순으로, 되는 것
        public static void InitDpi(bool perMonitor)
        {
            if (perMonitor)
            {
                try { if (SetProcessDpiAwarenessContext(new IntPtr(-4))) { DpiMode = "모니터별 V2"; return; } } catch { }
                try { if (SetProcessDpiAwareness(2) == 0) { DpiMode = "모니터별"; return; } } catch { }
            }
            try { Native.SetProcessDPIAware(); DpiMode = "시스템"; } catch { DpiMode = "기본"; }
        }

        // 그 점이 있는 모니터의 배율(1.0 = 100%) · 알 수 없으면 1.0
        public static double ScaleAt(Point p)
        {
            try
            {
                uint dx, dy;
                IntPtr hm = MonitorFromPoint(new Native.PT(p.X, p.Y), 2);
                if (hm != IntPtr.Zero && GetDpiForMonitor(hm, 0, out dx, out dy) == 0 && dx >= 48) return dx / 96.0;
            }
            catch { }
            return 1.0;
        }

        // 지금 연결된 모니터들
        public static Mon[] Current()
        {
            return Screen.AllScreens.Select(s => new Mon
            {
                Bounds = s.Bounds, Work = s.WorkingArea, Primary = s.Primary,
                Scale = ScaleAt(new Point(s.Bounds.X + s.Bounds.Width / 2, s.Bounds.Y + s.Bounds.Height / 2))
            }).ToArray();
        }

        // ── 순수 계산(가짜 모니터로 시험) ──
        public static Rectangle Virtual(Mon[] ms)
        {
            if (ms == null || ms.Length == 0) return Rectangle.Empty;
            Rectangle r = ms[0].Bounds;
            foreach (Mon m in ms) r = Rectangle.Union(r, m.Bounds);
            return r;
        }

        // 그 점이 들어 있는 모니터 번호(없으면 가장 가까운 것)
        public static int IndexAt(Mon[] ms, Point p)
        {
            int best = -1; long bestD = long.MaxValue;
            for (int i = 0; i < ms.Length; i++)
            {
                Rectangle b = ms[i].Bounds;
                if (b.Contains(p)) return i;
                long dx = p.X < b.Left ? b.Left - p.X : p.X >= b.Right ? p.X - b.Right + 1 : 0;
                long dy = p.Y < b.Top ? b.Top - p.Y : p.Y >= b.Bottom ? p.Y - b.Bottom + 1 : 0;
                if (dx * dx + dy * dy < bestD) { bestD = dx * dx + dy * dy; best = i; }
            }
            return best;
        }

        public static int PrimaryIndex(Mon[] ms)
        {
            for (int i = 0; i < ms.Length; i++) if (ms[i].Primary) return i;
            return ms.Length > 0 ? 0 : -1;
        }

        // SendInput 절대 좌표(0~65535, 가상 화면 기준 · MOUSEEVENTF_VIRTUALDESK 와 같이 씀) · 화면 밖은 가장자리로
        public static Point ToAbsolute(Point p, Rectangle vs)
        {
            int x = Math.Max(0, Math.Min(vs.Width - 1, p.X - vs.X));
            int y = Math.Max(0, Math.Min(vs.Height - 1, p.Y - vs.Y));
            // 올림 공식: Windows 가 되돌릴 때(내림) 정확히 같은 픽셀이 됨
            return new Point(Math.Min(65535, (int)Math.Ceiling(x * 65536.0 / Math.Max(1, vs.Width))), Math.Min(65535, (int)Math.Ceiling(y * 65536.0 / Math.Max(1, vs.Height))));
        }

        public static Point FromAbsolute(Point a, Rectangle vs)
        {
            return new Point(vs.X + (int)Math.Floor(a.X * (double)vs.Width / 65536.0), vs.Y + (int)Math.Floor(a.Y * (double)vs.Height / 65536.0));
        }

        // 가상 화면 전체 캡처 그림 안 위치 ↔ 화면 좌표
        public static Point ImageToScreen(Point img, Rectangle vs) { return new Point(img.X + vs.X, img.Y + vs.Y); }
        public static Point ScreenToImage(Point scr, Rectangle vs) { return new Point(scr.X - vs.X, scr.Y - vs.Y); }

        // 진짜 픽셀 ↔ 그 모니터 안 '배율 적용 전' 좌표(모니터 왼쪽 위 기준) — 배율 모르는 프로그램 좌표와 맞출 때
        public static Point ToLogicalInMonitor(Point p, Mon m)
        {
            double s = m.Scale > 0 ? m.Scale : 1.0;
            return new Point((int)Math.Round((p.X - m.Bounds.X) / s), (int)Math.Round((p.Y - m.Bounds.Y) / s));
        }
        public static Point FromLogicalInMonitor(Point lp, Mon m)
        {
            double s = m.Scale > 0 ? m.Scale : 1.0;
            return new Point(m.Bounds.X + (int)Math.Round(lp.X * s), m.Bounds.Y + (int)Math.Round(lp.Y * s));
        }

        // 창이 어느 모니터 작업 영역에도 조금(가로 40·세로 20 또는 창 크기만큼)도 안 보이면 주 모니터 가운데로(크기는 작업 영역 안으로 줄임) — 일부라도 보이면 그대로 둠
        public static Rectangle EnsureVisible(Rectangle r, Mon[] ms)
        {
            if (ms == null || ms.Length == 0 || r.Width <= 0 || r.Height <= 0) return r;
            int needW = Math.Min(r.Width, 40), needH = Math.Min(r.Height, 20);
            foreach (Mon m in ms)
            {
                Rectangle i = Rectangle.Intersect(r, m.Work);
                if (i.Width >= needW && i.Height >= needH) return r;
            }
            Rectangle w = ms[PrimaryIndex(ms)].Work;
            int nw = Math.Min(r.Width, w.Width), nh = Math.Min(r.Height, w.Height);
            return new Rectangle(w.X + (w.Width - nw) / 2, w.Y + (w.Height - nh) / 2, nw, nh);
        }

        // ── 화면 쓰기 ──
        // 모든 모니터를 한 장으로(vs = 그림 (0,0)이 화면 어디인지)
        public static Bitmap CaptureVirtual(out Rectangle vs)
        {
            vs = SystemInformation.VirtualScreen;
            return Capture(vs);
        }

        public static Bitmap Capture(Rectangle r)
        {
            Bitmap b = new Bitmap(Math.Max(1, r.Width), Math.Max(1, r.Height), PixelFormat.Format32bppArgb);
            try
            {
                // 점 숨김을 확인 못 하면(UI 가 바쁨 · Out() 안에서 이미 한 번 더 확인함 · 전체 약 1.5초) 이 장면을 건너뜀(예외 · 부르는 쪽이 기록 후 넘어감)
                using (ClickDots.ShootScope s = ClickDots.Out())
                {
                    if (!s.Confirmed) throw new ClickDots.NotHiddenException();
                    using (Graphics g = Graphics.FromImage(b)) g.CopyFromScreen(r.Location, Point.Empty, b.Size);
                }
            }
            catch { b.Dispose(); throw; }   // 캡처가 실패(모니터 뽑힘·잠금 화면 등)해도 비트맵을 바로 반납
            return b;
        }

        // 모니터 연결이 바뀐 뒤: 화면 밖에 남은 척척 창을 주 모니터로
        public static void KeepFormsOnScreen()
        {
            try
            {
                Mon[] ms = Current();
                foreach (Form f in Application.OpenForms.Cast<Form>().ToArray())
                {
                    if (!f.Visible || f.WindowState != FormWindowState.Normal) continue;
                    Rectangle nb = EnsureVisible(f.Bounds, ms);
                    if (nb != f.Bounds) { Store.Log("모니터 바뀜: '" + f.Text + "' 창을 주 모니터로 옮겼어요"); f.Bounds = nb; }
                }
            }
            catch (Exception e) { Store.Log("모니터 바뀜 " + e.Message); }
        }

        // 가짜 모니터 3대(왼쪽 -1920,0 125% · 주 0,0 100% · 오른쪽 위 2560,-300 150%)로 시험표
        public static string SelfTest()
        {
            Func<int, int, int, int, int, double, bool, Mon> mk = (x, y, w, h, bar, s, pri) =>
                new Mon { Bounds = new Rectangle(x, y, w, h), Work = new Rectangle(x, y, w, h - bar), Scale = s, Primary = pri };
            Mon[] ms = { mk(-1920, 0, 1920, 1080, 60, 1.25, false), mk(0, 0, 2560, 1440, 48, 1.0, true), mk(2560, -300, 3840, 2160, 72, 1.5, false) };
            Mon[] onlyMain = { ms[1] };
            Rectangle vs = Virtual(ms);
            var sb = new StringBuilder();
            int pass = 0, fail = 0;
            Action<string, string, string> row = (name, want, got) =>
            {
                bool ok = want == got; if (ok) pass++; else fail++;
                sb.AppendLine((ok ? "PASS" : "FAIL") + " | " + name + " | 기대 " + want + " | 결과 " + got);
            };
            Func<Point, string> P = p => p.X + "," + p.Y;
            Func<Rectangle, string> R = r => r.X + "," + r.Y + "," + r.Width + "," + r.Height;
            sb.AppendLine("척척 다중 모니터 시험 (가짜 모니터: 왼쪽 -1920,0 1920x1080 125% / 주 0,0 2560x1440 100% / 오른쪽 위 2560,-300 3840x2160 150%)");
            sb.AppendLine("지금 이 PC의 배율 방식: " + DpiMode + " · 실제 모니터 " + Screen.AllScreens.Length + "대");
            row("가상 화면 = 세 모니터 합", "-1920,-300,8320,2160", R(vs));
            row("왼쪽 모니터 점(-100,500) → 모니터", "0", IndexAt(ms, new Point(-100, 500)).ToString());
            row("주 모니터 점(100,100) → 모니터", "1", IndexAt(ms, new Point(100, 100)).ToString());
            row("오른쪽 위 점(3000,-200) → 모니터", "2", IndexAt(ms, new Point(3000, -200)).ToString());
            row("빈 곳 점(-500,-200) → 가장 가까운 왼쪽", "0", IndexAt(ms, new Point(-500, -200)).ToString());
            row("절대좌표: 가상 화면 왼쪽 위", "0,0", P(ToAbsolute(new Point(-1920, -300), vs)));
            row("절대좌표: 가상 화면 오른쪽 아래(6399,1859)", "65529,65506", P(ToAbsolute(new Point(6399, 1859), vs)));
            foreach (Point p in new[] { new Point(-1920, 0), new Point(-1, 700), new Point(0, 0), new Point(2559, 1439), new Point(2560, -300), new Point(6000, 1500), new Point(6399, 1859) })
                row("절대좌표 왕복 " + P(p) + " (같은 픽셀)", P(p), P(FromAbsolute(ToAbsolute(p, vs), vs)));
            row("화면 밖 점(9000,5000) → 오른쪽 아래 가장자리", "6399,1859", P(FromAbsolute(ToAbsolute(new Point(9000, 5000), vs), vs)));
            row("화면 밖 점(-5000,-900) → 왼쪽 위 가장자리", "-1920,-300", P(FromAbsolute(ToAbsolute(new Point(-5000, -900), vs), vs)));
            row("캡처 그림(0,0) → 화면", "-1920,-300", P(ImageToScreen(Point.Empty, vs)));
            row("화면(0,0)=주 모니터 왼쪽 위 → 캡처 그림", "1920,300", P(ScreenToImage(Point.Empty, vs)));
            row("오른쪽 150% 진짜(2860,-150) → 모니터 안 배율 전", "200,100", P(ToLogicalInMonitor(new Point(2860, -150), ms[2])));
            row("왼쪽 125% 배율 전(100,40) → 진짜", "-1795,50", P(FromLogicalInMonitor(new Point(100, 40), ms[0])));
            row("창(-1800,100) · 세 대 다 있음 → 그대로", "-1800,100,800,600", R(EnsureVisible(new Rectangle(-1800, 100, 800, 600), ms)));
            row("창(-1800,100) · 왼쪽 모니터 뽑음 → 주 가운데", "880,396,800,600", R(EnsureVisible(new Rectangle(-1800, 100, 800, 600), onlyMain)));
            row("창(3000,-200) · 오른쪽 뽑음 → 주 가운데", "880,396,800,600", R(EnsureVisible(new Rectangle(3000, -200, 800, 600), onlyMain)));
            row("창(2400,500) 일부만 주 모니터(160px) → 그대로", "2400,500,800,600", R(EnsureVisible(new Rectangle(2400, 500, 800, 600), onlyMain)));
            row("창(2500,1000) 60px 보임(40x20 이상) → 그대로", "2500,1000,800,600", R(EnsureVisible(new Rectangle(2500, 1000, 800, 600), onlyMain)));
            row("창(2530,1000) 30px만 보임(40 미만) → 주 가운데", "880,396,800,600", R(EnsureVisible(new Rectangle(2530, 1000, 800, 600), onlyMain)));
            row("큰 창(-3000,0,5000,3000) 왼쪽 뽑음·안 보임X(겹침) → 그대로", "-3000,0,5000,3000", R(EnsureVisible(new Rectangle(-3000, 0, 5000, 3000), onlyMain)));
            row("아주 큰 창이 완전히 밖(-9000,0,4000,3000) → 주 작업 영역 크기로", "0,0,2560,1392", R(EnsureVisible(new Rectangle(-9000, 0, 4000, 3000), onlyMain)));
            row("위로 사라진 창(100,-900,600,400) → 주 가운데", "980,496,600,400", R(EnsureVisible(new Rectangle(100, -900, 600, 400), onlyMain)));
            sb.AppendLine("합계: PASS " + pass + " · FAIL " + fail);
            return sb.ToString();
        }
    }

    // ───────────────────────── 시작 ─────────────────────────
    public static class Program
    {
        // 바탕화면 정리 규칙: 프로그램 폴더가 바탕화면에 바로 있으면 숨겨서 아이콘(바로가기)만 보이게 함
        static void HideFolderOnDesktop()
        {
            try
            {
                string desk = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory).TrimEnd('\\');
                string parent = Path.GetDirectoryName(Store.AppDir.TrimEnd('\\'));
                if (!string.Equals(parent, desk, StringComparison.OrdinalIgnoreCase)) return;
                DirectoryInfo di = new DirectoryInfo(Store.AppDir);
                FileAttributes want = FileAttributes.Hidden | FileAttributes.System;
                if ((di.Attributes & want) != want) di.Attributes |= want;
            }
            catch (Exception e) { Store.Log("폴더 숨기기 " + e.Message); }
        }

        [STAThread]
        public static void Main(string[] args)
        {
            Store.Init();   // 파일만 읽어요(창 안 만듦) → 아래 배율 방식을 설정으로 고를 수 있게 먼저
            MultiMon.InitDpi(Store.GetBool("화면.모니터별배율", true));   // 모니터마다 배율이 달라도 캡처·클릭 좌표가 맞게(끄면 예전 방식)
            if (args.Any(a => a == "/selftest-multimon"))   // 점검용: 가짜 모니터 3대로 좌표 변환·화면 밖 복구 시험표만 쓰고 끝(화면 안 건드림)
            {
                try { File.WriteAllText(Path.Combine(Store.AppDir, "multimon_selftest.txt"), MultiMon.SelfTest(), new UTF8Encoding(true)); } catch { }
                return;
            }
            if (args.Length >= 3 && args[0] == "/selftest-keep")   // 점검용: /selftest-keep 폴더 일수 지우기(0/1) · 화면 안 씀
            {
                string r = CaptureKeep.Selftest(args[1], int.Parse(args[2]), args.Length > 3 && args[3] == "1");
                try { File.WriteAllText(Path.Combine(Store.AppDir, "keep_selftest.txt"), r, new UTF8Encoding(true)); } catch { }
                return;
            }
            Theme.Load();
            const string OneOnly = "CheokCheokShare_OneOnly", ShowName = "CheokCheokShare_Show";   // 공유판: 폴더를 숨기지 않고, 원래 척척과 따로 켜짐
            bool created;
            bool restartRequested;
            using (Mutex mx = new Mutex(true, OneOnly, out created))
            using (EventWaitHandle showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowName))
            {
                if (!created) { showSignal.Set(); return; }   // 이미 켜져 있으면 그 창을 앞으로
                Store.MigrateSavedAlarmSound();
                Boot.AdoptOld(Application.ExecutablePath);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e)
                {
                    Store.Log(e.Exception.ToString());
                    MessageBox.Show("문제가 생겼지만 계속 쓸 수 있어요.\n(기록: " + Store.DataName + "\\error.log)\n\n" + e.Exception.Message, "척척 도우미");
                };
                Boot.ApplyFirstDefault();
                QuickWheel.MigrateCenter();
                bool hidden = args.Any(a => a.ToLower() == "/tray");
                MainForm main = new MainForm(hidden);
                Thread waiter = new Thread(delegate()
                {
                    while (true)
                    {
                        showSignal.WaitOne();
                        try { main.BeginInvoke((Action)main.ShowMain); } catch { return; }
                    }
                });
                waiter.IsBackground = true;
                waiter.Start();
                Soft.Watch();
                // 모니터를 뽑거나 꽂거나 배율을 바꾸면: 그 구성에서 기억한 자리로, 그래도 척척 창이 화면 밖에 남았으면 주 모니터로
                EventHandler displayChanged = delegate { try { main.BeginInvoke((Action)delegate { main.RestorePlace(); MultiMon.KeepFormsOnScreen(); }); } catch { } };
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += displayChanged;
                Application.Run(main);
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= displayChanged;
                restartRequested = main.RestartRequested;
                mx.ReleaseMutex();
            }

            if (restartRequested)
            {
                try { Process.Start(Application.ExecutablePath); }
                catch (Exception e)
                {
                    Store.Log("재시작 " + e);
                    MessageBox.Show("다시 시작하지 못했어요. 바탕화면 아이콘으로 열어 주세요.", "척척 도우미");
                }
            }
        }
    }
}
