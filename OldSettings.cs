// 지난 설정 불러오기 (2026-12-17 · v1.13.0)
// 새 판을 다른 폴더에 풀어 처음 켰을 때, 예전 척척(data · data_share 폴더)의 설정값·단축키·문장·빠른 실행·알리미를 이어받아요.
// 예전 파일은 읽기만 하고 지우거나 고치지 않아요. 지금 내용은 data\가져오기전_백업 에 먼저 남겨요.
// 가져오는 것은 '옮기기 파일(.cheokall)'과 같은 허용 목록 + 화면 꾸미기 값뿐이라 키·토큰·경로는 들어오지 않아요.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class OldSettingsSource
    {
        public string Dir;
        public DateTime When;
        public string Version = "";
        public int Count;   // settings.txt 의 값 개수
        public override string ToString()
        {
            return When.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) + (Version.Length > 0 ? " · " + Version : "") + " · " + Dir;
        }
    }

    internal static class OldSettingsFiles
    {
        // 화면 모양은 다시 켜야 바뀌고(화면.모드), 새 배치 켜고 끄기는 지금 판 것을 지키려고 가져오지 않아요.
        static bool LookKey(string key)
        {
            return key.StartsWith("화면.", StringComparison.Ordinal) && key != "화면.모드" && !key.StartsWith("화면.구상안.", StringComparison.Ordinal);
        }

        static string[] ReadFrom(string dir, string name)
        {
            string p = Path.Combine(dir, name);
            try { if (File.Exists(p)) return File.ReadAllLines(p, Encoding.UTF8); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { if (File.Exists(p + ".bak")) return File.ReadAllLines(p + ".bak", Encoding.UTF8); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            return new string[0];
        }

        internal static string[] Lines(string dir, string name) { return ReadFrom(dir, name); }

        static bool IsDataDir(string d)
        {
            return File.Exists(Path.Combine(d, "settings.txt")) || File.Exists(Path.Combine(d, "settings.txt.bak"));
        }

        static string GuessVersion(string dir)
        {
            try
            {
                string exe = Path.Combine(Path.GetDirectoryName(dir) ?? "", "CheokCheok.exe");
                if (!File.Exists(exe)) return "";
                string v = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).FileVersion ?? "";
                if (v.StartsWith("0.") || v.Length == 0) return "옛 판";
                string[] p = v.Split('.');
                return "v" + p[0] + "." + (p.Length > 1 ? p[1] : "0") + "." + (p.Length > 2 ? p[2] : "0");
            }
            catch (IOException) { return ""; }
        }

        internal static List<OldSettingsSource> Find(int msLimit)
        {
            var found = new List<OldSettingsSource>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string mine = Path.GetFullPath(Store.Dir).TrimEnd('\\');
            seen.Add(mine);
            var sw = System.Diagnostics.Stopwatch.StartNew();
            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            string parent = Path.GetDirectoryName(Path.GetDirectoryName(mine) ?? "");
            if (!string.IsNullOrEmpty(parent)) Scan(parent, 2, found, seen, sw, msLimit);
            Scan(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), 4, found, seen, sw, msLimit);
            foreach (string root in new[] { Path.Combine(home, "Downloads"), Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Path.Combine(home, "내 드라이브"), Path.Combine(home, "OneDrive") })
                Scan(root, 3, found, seen, sw, msLimit);
            return found.OrderByDescending(s => s.When).ToList();
        }

        static void Scan(string dir, int depth, List<OldSettingsSource> found, HashSet<string> seen, System.Diagnostics.Stopwatch sw, int msLimit)
        {
            if (sw.ElapsedMilliseconds > msLimit || depth < 0 || string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            string[] subs;
            try { subs = Directory.GetDirectories(dir); } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
            foreach (string d in subs)
            {
                string n = Path.GetFileName(d);
                if (n.StartsWith(".") || n.StartsWith("$") || n == "node_modules" || n == "가져오기전_백업" || n == "캡처" || n == "자동보관") continue;
                try
                {
                    if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) continue;
                    if (n == "data_share" || n == "data")
                    {
                        string full = Path.GetFullPath(d).TrimEnd('\\');
                        if (seen.Add(full) && IsDataDir(full))
                        {
                            string sp = File.Exists(Path.Combine(full, "settings.txt")) ? Path.Combine(full, "settings.txt") : Path.Combine(full, "settings.txt.bak");
                            int count = ReadFrom(full, "settings.txt").Count(l => l.IndexOf('=') > 0);
                            if (count > 0) found.Add(new OldSettingsSource { Dir = full, When = File.GetLastWriteTime(sp), Version = GuessVersion(full), Count = count });
                        }
                        continue;
                    }
                }
                catch (Exception e) { Store.Log("지난 설정 찾기: " + e.GetType().Name); continue; }
                Scan(d, depth - 1, found, seen, sw, msLimit);
                if (sw.ElapsedMilliseconds > msLimit) return;
            }
        }

        // 예전 폴더의 값만 골라 '지금 설정'에 얹을 화면 꾸미기 값 (경로 모양이 든 값은 뺌)
        internal static Dictionary<string, string> LookValues(string dir)
        {
            var values = new Dictionary<string, string>();
            foreach (string line in ReadFrom(dir, "settings.txt"))
            {
                int i = line.IndexOf('=');
                if (i <= 0) continue;
                string key = line.Substring(0, i), value = line.Substring(i + 1);
                if (LookKey(key) && !System.Text.RegularExpressions.Regex.IsMatch(value, @"(?i)[a-z]:[\\/]|\\\\")) values[key] = value;
            }
            return values;
        }
    }

    public partial class MainForm
    {
        internal const string OldSettingsText = "지난 설정 불러오기…";

        // 처음 켰을 때 한 번: 새 폴더라 설정이 비어 있고 예전 설정이 보이면 물어봐요 (아니요를 누르면 다시 묻지 않아요)
        void MaybeAskOldSettings()
        {
            if (PlanConf.Get("예전설정물어봄", "0") == "1") return;
            if (Store.GetBool("첫안내본", false)) { PlanConf.Set("예전설정물어봄", "1"); return; }   // 이미 쓰던 폴더
            var t = new Thread(delegate()
            {
                List<OldSettingsSource> found = null;
                try { found = OldSettingsFiles.Find(4000); } catch (Exception e) { Store.Log("지난 설정 찾기 " + e.Message); }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        PlanConf.Set("예전설정물어봄", "1");
                        if (found == null || found.Count == 0 || quitting) return;
                        AskImportOldSettings(null, found[0], true);
                    });
                }
                catch (InvalidOperationException) { }   // 그 사이 척척이 꺼짐
            });
            t.IsBackground = true; t.Start();
        }

        // 설정 › 일반의 [지난 설정 불러오기…]
        void OldSettingsDialog(SettingsForm owner)
        {
            if (!owner.Settle()) return;
            List<OldSettingsSource> found = null;
            try { Cursor.Current = Cursors.WaitCursor; found = OldSettingsFiles.Find(4000); Cursor.Current = Cursors.Default; } catch (Exception e) { Store.Log("지난 설정 찾기 " + e.Message); }
            if (found == null || found.Count == 0)
            {
                SkinBox.Show(owner, "불러올 지난 설정을 찾지 못했어요.\n예전 척척 폴더 안의 data(또는 data_share) 폴더를 찾아봤어요.\n\n다른 곳에 있으면 예전 PC에서 '옮기기: 내보내기'로 파일을 만든 뒤 '다른 PC에서 불러오기'를 쓰세요.", owner.Text);
                return;
            }
            OldSettingsSource pick = found[0];
            if (found.Count > 1)
            {
                var lines = found.Take(5).Select((s, i) => (i + 1) + ") " + s).ToList();
                string msg = "가장 최근 것부터 " + lines.Count + "곳을 찾았어요. 맨 위(가장 최근) 것을 불러올게요.\n\n" + string.Join("\n", lines.ToArray());
                if (SkinBox.Show(owner, msg, owner.Text, MessageBoxButtons.OKCancel) != DialogResult.OK) return;
            }
            AskImportOldSettings(owner, pick, false);
        }

        void AskImportOldSettings(SettingsForm owner, OldSettingsSource src, bool first)
        {
            if (macro.Recording || macro.Playing || editingMacro) { Toast.Show("매크로 실행이나 편집을 먼저 끝내 주세요."); return; }
            string ask = "지난 척척의 설정을 찾았어요.\n" + src + "\n\n설정값·단축키·자주 쓰는 문장·빠른 실행·알리미를 지금 척척으로 불러올까요?\n"
                + "· 예전 파일은 그대로 둬요(읽기만 해요)\n· 지금 내용은 " + Store.DataName + "\\가져오기전_백업 폴더에 먼저 남겨 둬요\n"
                + "· 키·로그인 정보·개인 경로는 가져오지 않아요\n· 매크로는 바로 다음에 따로 물어봐요"
                + (first ? "\n\n나중에는 설정 › 일반 › '" + OldSettingsText + "'에서 할 수 있어요." : "");
            if (SkinBox.Show((IWin32Window)owner, ask, "척척 도우미 · 지난 설정", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            string tmp = Path.Combine(Path.GetTempPath(), "cheok_old_" + Guid.NewGuid().ToString("N") + ".cheokall");
            try
            {
                LocalPackages.ExportAll(tmp, src.Dir);
                LocalPackages.ImportAll(tmp);
                var look = OldSettingsFiles.LookValues(src.Dir);
                if (look.Count > 0) Store.ApplyPortable(look, k => look.ContainsKey(k));
                LastMacro.Forget();
                Phrases = new PhraseBook(); Phrases.Load(); loadedFeatures.Add("phrases");
                Runs = new RunBook(); Runs.Load(); loadedFeatures.Add("run");
                Alarms.Load(); loadedFeatures.Add("alarms");
                FillPhraseGrid(); FillRunGrid(); FillAlarmGrid();
                showWinGuide = Store.GetBool("윈도우키안내", true);
                if (showWinGuide) EnableWinGuide(); else DisableWinGuide();
                ApplyFeatureStates();
                RefreshLook();
                if (owner != null) owner.Close();
                Toast.Show("지난 설정을 불러왔어요.\n지금 내용은 " + Store.DataName + "\\가져오기전_백업 에 있어요.");
            }
            catch (Exception error) { SkinBox.Show((IWin32Window)owner, error.Message, "지난 설정 불러오기 실패"); return; }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch (IOException) { } }
            if (FeatureSwitch.On("macro") && SkinBox.Show((IWin32Window)null, "예전 매크로도 이어서 불러올까요?\n(예전 파일은 그대로 두고, 지금 있는 매크로는 덮지 않아요)", "척척 도우미 · 예전 매크로", MessageBoxButtons.YesNo) == DialogResult.Yes)
                OpenOldMacros();
            PlanConf.Set("예전매크로물어봄", "1");
        }
    }
}
