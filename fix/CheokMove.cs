// 지난 설정 그대로 불러오기 · 파일 하나로 다른 PC에 옮기기 (v1.42.9용 추가 모듈 · 2026-12-22)
// 원래 척척의 옮기기는 매크로·퀵휠·화면 설정을 빼놓아요. 여기서는 그것까지 모두 옮겨요.
//  · 새 폴더에서 처음 켤 때: 예전 척척 폴더를 찾아 '그대로 가져올까요?'를 한 번 물어요(복사만, 예전 폴더는 그대로).
//  · 옮기기 파일(.cheokall): 원래 모양 그대로 + '척척전부|' 줄을 더 넣어요. 이 모듈이 없는 척척은 그 줄을 건너뛰고 읽어요.
//  · 바꾸기 전 자료는 척척의 '자동 보관 › 되돌리기 직전'에 먼저 남겨요. C# 5.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace CheokFix
{
    internal static class MoveFix
    {
        const string Mark = "척척전부|", Pic = "그림|"; const int MaxBytes = 7 * 1024 * 1024;
        internal static Func<string, bool> TestYes; internal static Action TestRestart;   // 시험용
        static readonly UTF8Encoding Utf = new UTF8Encoding(true);

        static string Dir { get { return (string)R.Get(R.T("Store"), "Dir"); } }
        static string PicDir { get { return (string)R.Get(R.T("ImageFind"), "Dir"); } }
        static string[] Files { get { return ((string[])R.Get(R.T("AutoKeep"), "Names")).Where(n => !n.EndsWith(".bak", StringComparison.Ordinal)).ToArray(); } }
        // 이 PC에만 맞는 값은 옮기지 않아요
        static bool Mine(string key) { return key.StartsWith("창자리", StringComparison.Ordinal) || new[] { "자동실행.선택함", "설정모음.자동시작", "마지막화면", "첫안내본", "새소식본", "캡처.긴화면위치" }.Contains(key); }

        // ───── 묶음 만들기 ─────
        internal static Dictionary<string, byte[]> FromFolder(string dir)
        {
            var pack = new Dictionary<string, byte[]>();
            foreach (string n in Files)
            {
                string p = Path.Combine(dir, n); if (!File.Exists(p)) p += ".bak";
                if (File.Exists(p)) pack[n] = File.ReadAllBytes(p);
            }
            // '그림 보이면 클릭' 매크로가 쓰는 그림
            string rel = PicDir.StartsWith(Dir + "\\", StringComparison.OrdinalIgnoreCase) ? PicDir.Substring(Dir.Length + 1) : null, pics = rel == null ? PicDir : Path.Combine(dir, rel);
            if (Directory.Exists(pics)) foreach (string p in Directory.GetFiles(pics, "*.png")) pack[Pic + Path.GetFileName(p)] = File.ReadAllBytes(p);
            return pack;
        }
        internal static void Save(string file)
        {
            R.Call(R.T("LocalPackages"), "ExportAll", file, null);
            var lines = File.ReadAllLines(file, Encoding.UTF8).ToList(); int at = lines.IndexOf("@@설정"); if (at < 0) throw new IOException("옮기기 파일을 만들지 못했어요.");
            long size = new FileInfo(file).Length; bool left = false;
            foreach (var f in FromFolder(Dir).OrderBy(x => x.Key.StartsWith(Pic) ? 1 : 0))
            {
                byte[] b = f.Key == "settings.txt" ? Utf.GetBytes(string.Join("\r\n", Split(f.Value).Where(l => !Mine(KeyOf(l))).ToArray())) : f.Value;
                string line = Mark + f.Key + "=" + Convert.ToBase64String(Zip(b, true));
                if (size + line.Length > MaxBytes) { if (!f.Key.StartsWith(Pic)) { File.Delete(file); throw new IOException("담을 내용이 너무 많아요. 안 쓰는 매크로를 지운 뒤 다시 해 주세요."); } left = true; continue; }
                size += line.Length + 2; lines.Insert(++at, line);
            }
            File.WriteAllLines(file, lines, Utf); if (left) R.Say("그림이 너무 커서 매크로가 찾는 그림 몇 개는 담지 못했어요.");
        }
        // 이 모듈이 넣은 줄이 없으면(원래 척척이 만든 파일) null
        internal static Dictionary<string, byte[]> Load(string file)
        {
            if (new FileInfo(file).Length > 8 * 1024 * 1024) throw new FormatException("파일이 8MB보다 커요.");
            string[] lines = File.ReadAllLines(file, Encoding.UTF8); if (lines.Length == 0 || lines[0] != "CHEOK-ALL-1") throw new FormatException("척척 도우미 옮기기 파일이 아니에요.");
            var pack = new Dictionary<string, byte[]>(); string[] ok = Files; long all = 0;
            foreach (string l in lines.Where(x => x.StartsWith(Mark, StringComparison.Ordinal)))
            {
                int eq = l.IndexOf('='); string name = eq < 0 ? "" : l.Substring(Mark.Length, eq - Mark.Length); bool pic = name.StartsWith(Pic, StringComparison.Ordinal);
                if (pic ? !Regex.IsMatch(name.Substring(Pic.Length), @"^[^\\/:*?""<>|\x00-\x1f]{1,120}\.png$") || name.Contains("..") : !ok.Contains(name)) throw new FormatException("모르는 내용이 들어 있어요.");
                byte[] b = Zip(Convert.FromBase64String(l.Substring(eq + 1)), false); all += b.Length; if (all > 64 * 1024 * 1024) throw new FormatException("파일 내용이 너무 커요."); pack[name] = b;
            }
            return pack.Count == 0 ? null : pack;
        }
        static byte[] Zip(byte[] b, bool pack)
        {
            var o = new MemoryStream();
            if (pack) { using (var z = new GZipStream(o, CompressionMode.Compress, true)) z.Write(b, 0, b.Length); return o.ToArray(); }
            using (var z = new GZipStream(new MemoryStream(b), CompressionMode.Decompress)) { var buf = new byte[65536]; int n; while ((n = z.Read(buf, 0, buf.Length)) > 0) { o.Write(buf, 0, n); if (o.Length > 64 * 1024 * 1024) throw new FormatException("파일 내용이 너무 커요."); } }
            return o.ToArray();
        }
        static string[] Split(byte[] b) { return Encoding.UTF8.GetString(b).TrimStart('\uFEFF').Replace("\r", "").Split('\n').Where(x => x.Length > 0).ToArray(); }
        static string KeyOf(string line) { int i = line.IndexOf('='); return i <= 0 || line[0] == '#' ? "" : line.Substring(0, i).Trim(); }

        // 가져온 설정으로 바꾸되, 이 PC에만 맞는 값과 여기 없는 폴더는 지금 것을 지켜요
        internal static byte[] Merge(byte[] now, byte[] from)
        {
            var mine = new Dictionary<string, string>(); foreach (string l in Split(now ?? new byte[0])) if (KeyOf(l) != "") mine[KeyOf(l)] = l.Substring(l.IndexOf('=') + 1);
            var v = mine.Where(x => Mine(x.Key)).ToDictionary(x => x.Key, x => x.Value);
            foreach (string l in Split(from))
            {
                string k = KeyOf(l), s = l.Substring(l.IndexOf('=') + 1); if (k == "" || Mine(k)) continue;
                if (Regex.IsMatch(s, @"^([A-Za-z]:\\|\\\\)") && !Directory.Exists(s) && !File.Exists(s)) { if (!mine.TryGetValue(k, out s)) continue; }
                v[k] = s;
            }
            return Utf.GetPreamble().Concat(Utf.GetBytes("# 척척 도우미 설정 (프로그램 안 '설정'에서 바꾸는 걸 추천해요)\r\n" + string.Concat(v.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + "=" + x.Value + "\r\n").ToArray()))).ToArray();
        }

        // ───── 바꿔 넣기 ─────
        internal static void Apply(Dictionary<string, byte[]> pack)
        {
            Type keep = R.T("AutoKeep"); string dir = Dir;
            lock (R.Get(keep, "Gate"))
            {
                var now = (Dictionary<string, byte[]>)R.Call(keep, "Read", dir); byte[] set; now.TryGetValue("settings.txt", out set);
                var next = pack.Where(x => !x.Key.StartsWith(Pic)).ToDictionary(x => x.Key, x => x.Value);
                if (next.ContainsKey("settings.txt")) next["settings.txt"] = Merge(set, next["settings.txt"]); else if (set != null) next["settings.txt"] = set;
                string before = (string)R.Call(keep, "SaveSnapshot", DateTime.Now, now, (string)R.Get(keep, "Before"));
                foreach (var p in pack.Where(x => x.Key.StartsWith(Pic))) { string to = Path.Combine(PicDir, p.Key.Substring(Pic.Length)); if (File.Exists(to)) continue; Directory.CreateDirectory(PicDir); File.WriteAllBytes(to, p.Value); }
                R.Call(keep, "Apply", next, now, before);
                R.Call(R.T("Store"), "Init");
            }
        }
        internal static string Summary(Dictionary<string, byte[]> pack)
        {
            Func<string, string[]> lines = n => pack.ContainsKey(n) ? Split(pack[n]).Where(l => KeyOf(l) != "").ToArray() : new string[0];
            int phr = lines("문장.txt").Count(l => l.Substring(l.IndexOf('=') + 1).Trim().Length > 0), mac = pack.Count(f => f.Key.StartsWith("매크로\\") && Split(f.Value).Length > 0);
            string[] set = lines("settings.txt"); bool wheel = set.Any(l => l.StartsWith("퀵휠.배치="));
            return "문구 " + phr + "개, 매크로 " + mac + "개" + (wheel ? ", 퀵휠 배치" : "") + ", 바꾼 설정 " + set.Count(l => !Mine(KeyOf(l)) && !l.StartsWith("퀵휠.")) + "개";
        }

        // ───── 설정 화면 단추 ─────
        static bool Ready()
        {
            object dash = R.Get(R.Main, "dash"), view = dash == null ? null : R.Get(dash, "Settings"); if (view != null && !(bool)R.Call(view, "Settle")) return false;
            if ((bool)R.Call(R.Main, "CanRestore")) return true;
            R.Say("매크로 실행이나 편집을 먼저 끝내 주세요."); return false;
        }
        static bool Yes(string text) { return TestYes != null ? TestYes(text) : MessageBox.Show(R.Main, text, "척척 도우미", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes; }
        static void Again()
        {
            if (TestRestart != null) { TestRestart(); return; }
            foreach (string n in new[] { "workTool", "highlight" }) try { var f = R.Get(R.Main, n) as Form; if (f != null && !f.IsDisposed) f.Close(); } catch { }
            R.Call(R.T("LastMacro"), "Forget"); R.Call(R.Main, "Restart");
        }
        // 못 하면 까닭을 그대로 알려 줘요
        internal static void Tell(Action a)
        {
            try { a(); }
            catch (Exception e) { R.Log("옮기기 " + e); R.Say(e is FormatException || e is IOException ? "하지 못했어요. " + e.Message : "하지 못했어요. 지금 내용은 그대로예요."); }
        }
        internal static void AskSave()
        {
            if (!Ready()) return;
            using (var d = new SaveFileDialog { Filter = "척척 도우미 옮기기 파일 (*.cheokall)|*.cheokall", FileName = "척척옮기기_" + DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture) + ".cheokall" })
                if (d.ShowDialog(R.Main) == DialogResult.OK) Tell(delegate { Save(d.FileName); R.Say("파일 하나로 저장했어요.\n다른 PC의 척척에서 '다른 PC에서 불러오기'로 열면 돼요."); });
        }
        internal static void AskLoad()
        {
            if (!Ready()) return;
            using (var d = new OpenFileDialog { Filter = "척척 도우미 파일 (*.cheokall, *.cheokset)|*.cheokall;*.cheokset" }) if (d.ShowDialog(R.Main) == DialogResult.OK) Tell(delegate { LoadFile(d.FileName); });
        }
        internal static void LoadFile(string file)
        {
            bool old = file.EndsWith(".cheokset", StringComparison.OrdinalIgnoreCase); var pack = old ? null : Load(file);
            string what = pack != null ? Summary(pack) : old ? "예전 방식 파일이라 설정만 들어 있어요" : "예전 방식 파일이라 매크로와 퀵휠 배치는 들어 있지 않아요";
            if (!Yes("이 파일의 내용으로 바꿀까요?\n\n" + what + "\n\n지금 내용은 먼저 보관해 둬요. 바꾼 뒤 척척이 다시 켜져요.")) return;
            if (pack != null) Apply(pack);
            else { lock (R.Get(R.T("AutoKeep"), "Gate")) R.Call(R.T("AutoKeep"), "SaveSnapshot", DateTime.Now, R.Call(R.T("AutoKeep"), "Read", Dir), (string)R.Get(R.T("AutoKeep"), "Before")); R.Call(R.T("LocalPackages"), old ? "ImportSettings" : "ImportAll", file); }
            Again();
        }
        internal sealed class Old { internal string Dir, Text; }
        internal static List<Old> Olds()
        {
            var list = new List<Old>(); string me = Path.GetFullPath(Dir).TrimEnd('\\');
            foreach (object s in ((IEnumerable)R.Call(R.T("OldSettingsFiles"), "Find", 3000)).Cast<object>())
            {
                string d = R.Str(s, "Dir").TrimEnd('\\'); if (string.Equals(d, me, StringComparison.OrdinalIgnoreCase)) continue;
                string ver = R.Str(s, "Version"); list.Add(new Old { Dir = d, Text = ((DateTime)R.Get(s, "When")).ToString("M월 d일 HH:mm") + (ver.Length > 0 ? " · " + ver : "") + " · " + Path.GetFileName(Path.GetDirectoryName(d)) });
            }
            return list;
        }
        internal static void LoadFolder(string dir)
        {
            if (!Ready()) return;
            if (!File.Exists(Path.Combine(dir, "settings.txt"))) { string sub = new[] { "data_share", "data" }.Select(x => Path.Combine(dir, x)).FirstOrDefault(x => File.Exists(Path.Combine(x, "settings.txt"))); if (sub == null) { R.Say("이 폴더에는 척척 설정이 없어요. 예전 척척 폴더를 골라 주세요."); return; } dir = sub; }
            var pack = FromFolder(dir);
            if (!Yes("이때 쓰던 그대로 바꿀까요?\n\n" + dir + "\n" + Summary(pack) + "\n\n예전 폴더는 그대로 두고, 지금 내용도 먼저 보관해 둬요. 바꾼 뒤 척척이 다시 켜져요.")) return;
            Apply(pack); Again();
        }

        // ───── 새 폴더에서 처음 켤 때 (척척이 설정을 읽기 전에 불려요) ─────
        internal static void FirstRun()
        {
            string app = AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); string[] args = Environment.GetCommandLineArgs();
            if (!File.Exists(Path.Combine(app, "CheokCheok.exe")) || args.Length > 1) return;   // 로그인 때 저절로 켜진 것·점검은 묻지 않아요
            string data = Path.Combine(app, "data_share"); if (Used(data)) return;
            Mutex m; if (Mutex.TryOpenExisting("CheokCheokShare_OneOnly", out m)) { m.Dispose(); return; }   // 다른 척척이 켜져 있으면 그 창만 앞으로 와요
            string from = Newest(Roots(app), app); if (from == null) return;
            string text = "예전에 쓰던 척척을 찾았어요.\n\n" + Path.GetDirectoryName(from) + "\n마지막으로 바꾼 때: " + File.GetLastWriteTime(Path.Combine(from, "settings.txt")).ToString("yyyy년 M월 d일 HH:mm") + "\n\n그때의 설정, 문구, 매크로, 퀵휠 배치를 그대로 가져올까요?\n예전 폴더는 그대로 두고 복사만 해요.";
            if (MessageBoxW(IntPtr.Zero, text, "척척 도우미", 0x4 | 0x20 | 0x10000 | 0x40000) != 6)
            {
                Directory.CreateDirectory(data); File.WriteAllText(Path.Combine(data, "settings.txt"), "옮기기.물어봄=1\r\n", Utf); return;   // 척척의 원래 물음(매크로·퀵휠은 빼고 가져옴)이 또 뜨지 않게
            }
            Copy(from, data); BootHere(Path.Combine(app, "CheokCheok.exe"));
        }
        internal static bool Used(string data) { return File.Exists(Path.Combine(data, "settings.txt")) || File.Exists(Path.Combine(data, "settings.txt.bak")); }
        static IEnumerable<string> Roots(string app)
        {
            yield return Path.GetDirectoryName(app); yield return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); yield return Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }
        // 가까운 폴더(두 단계)에서 가장 최근에 쓴 척척 자료 폴더. 백업 폴더는 다른 것이 없을 때만
        internal static string Newest(IEnumerable<string> roots, string self)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase); var clock = System.Diagnostics.Stopwatch.StartNew();
            Action<string, int> look = null;
            look = delegate(string dir, int deep)
            {
                if (clock.ElapsedMilliseconds > 2500) return; string[] subs; try { subs = Directory.GetDirectories(dir); } catch { return; }
                foreach (string s in subs)
                {
                    if (string.Equals(s.TrimEnd('\\'), self, StringComparison.OrdinalIgnoreCase)) continue;
                    string n = Path.GetFileName(s); if (n.StartsWith(".") || n == "node_modules") continue;
                    if (n == "data_share" && File.Exists(Path.Combine(s, "settings.txt"))) found.Add(s); else if (deep > 0) look(s, deep - 1);
                }
            };
            foreach (string r in roots.Where(x => !string.IsNullOrEmpty(x) && Directory.Exists(x)).Distinct(StringComparer.OrdinalIgnoreCase)) look(r, 2);
            return found.OrderBy(x => x.Contains("백업") ? 1 : 0).ThenByDescending(x => File.GetLastWriteTimeUtc(Path.Combine(x, "settings.txt"))).FirstOrDefault();
        }
        // 설정·문구·매크로·메모·사용 기록을 복사해요(캡처 그림·자동 보관·오류 기록은 빼고). 도중에 막히면 처음 상태로
        internal static void Copy(string from, string to)
        {
            string temp = to + ".가져오는중"; if (Directory.Exists(temp)) Directory.Delete(temp, true);
            string[] skip = { "자동보관", "가져오기전_백업", "캡처" }, files = Directory.GetFiles(from, "*", SearchOption.AllDirectories).Where(f =>
            {
                string rel = f.Substring(from.TrimEnd('\\').Length + 1), top = rel.Split('\\')[0]; string e = Path.GetExtension(f).ToLowerInvariant();
                return !skip.Contains(top) && !rel.Contains("\\backup_") && (e == ".txt" || e == ".bak" || e == ".png" || e == ".json") && new FileInfo(f).Length < 20 * 1024 * 1024;
            }).ToArray();
            try
            {
                Directory.CreateDirectory(temp);
                foreach (string f in files) { string t = Path.Combine(temp, f.Substring(from.TrimEnd('\\').Length + 1)); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(f, t); }
                if (Directory.Exists(to)) foreach (string f in Directory.GetFiles(temp, "*", SearchOption.AllDirectories)) { string t = Path.Combine(to, f.Substring(temp.Length + 1)); if (File.Exists(t)) continue; Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Move(f, t); }
                else Directory.Move(temp, to);
            }
            finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
        }
        // 로그인할 때 저절로 켜지게 해 둔 것이 예전 폴더를 가리키면 새 폴더로
        static void BootHere(string exe)
        {
            try { using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true)) if (k != null && k.GetValue("CheokCheokShare") != null) k.SetValue("CheokCheokShare", "\"" + exe + "\" /tray"); } catch { }
        }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int MessageBoxW(IntPtr h, string text, string title, int type);
    }
}
