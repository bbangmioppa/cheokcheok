// 예전 버전 척척(data_share · data)에 저장한 매크로를 지금 척척의 빈 자리로 불러오기
// 회사PC v1.9.0 의 CheokPlus.dll 에 있던 기능을 v1.10.0 에서 척척 안으로 옮겼어요. 예전 파일은 읽기만 해요.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CheokCheok
{
    internal sealed class OldMacro
    {
        public int Slot;          // 예전 자리 (0=1번 … 9=0번)
        public string Name = "", Hotkey = "", AppName = "", Speed = "1", OldList = "";
        public int Repeat = 1, Gap = 500, MouseButton, Mode = -1, RepeatSeconds = 600, UntilMinute = 1080, Icon;
        public List<string> StepLines = new List<string>();
        public string Label { get { return Name.Trim().Length > 0 ? Name.Trim() : "매크로 " + Slots.Nums[Slot]; } }
    }

    internal sealed class OldSource
    {
        public string Dir;        // data_share 폴더
        public DateTime When;
        public List<OldMacro> Macros = new List<OldMacro>();
        public string Version = "";
        public override string ToString()
        {
            return Version + (Version.Length > 0 ? " · " : "") + Macros.Count + "개 · " + When.ToString("yyyy-MM-dd HH:mm") + " · " + Dir;
        }
    }

    internal static class OldMacroFiles
    {
        static string[] ReadText(string path)
        {
            var bytes = File.ReadAllBytes(path);
            string s;
            try { s = new UTF8Encoding(false, true).GetString(bytes); }
            catch (DecoderFallbackException) { s = Encoding.GetEncoding(949).GetString(bytes); }   // 아주 옛 파일이 ANSI로 저장됐을 때
            return s.TrimStart('﻿').Replace("\r\n", "\n").Split('\n');
        }
        static string[] ReadMaybe(string path)
        {
            foreach (string p in new[] { path, path + ".bak" })
                if (File.Exists(p)) { try { return ReadText(p); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            return null;
        }

        // data_share 폴더(또는 그 위·아래 폴더)를 받아 예전 매크로를 읽어요
        internal static OldSource Read(string dir)
        {
            dir = Normalize(dir);
            if (dir == null) return null;
            var src = new OldSource { Dir = dir };
            var nums = Slots.Nums;
            var byKey = new Dictionary<int, OldMacro>();
            foreach (var line in ReadMaybe(Path.Combine(dir, "매크로.txt")) ?? new string[0])
            {
                if (line.StartsWith("#")) continue;
                int eq = line.IndexOf('='); if (eq < 2) continue;
                int slot = Array.IndexOf(nums, line.Substring(1, eq - 1)); if (slot < 0) continue;
                var c = line.Substring(eq + 1).Split('\t');
                var m = new OldMacro { Slot = slot, Name = Store.Unescape(c[0]) };
                int v;
                if (c.Length > 1) int.TryParse(c[1], out m.Repeat);
                if (c.Length > 2 && c[2].Length > 0) m.Speed = c[2];
                if (c.Length > 3) int.TryParse(c[3], out m.Gap);
                if (c.Length > 4) m.Hotkey = Store.Unescape(c[4]);
                if (c.Length > 5 && int.TryParse(c[5], out v) && v >= 0 && v <= 2) m.MouseButton = v;
                if (c.Length > 6 && int.TryParse(c[6], out v) && v >= 0 && v <= 5) m.Mode = v;
                if (c.Length > 7) m.AppName = Store.Unescape(c[7]);
                if (c.Length > 11 && c[8].Length > 0) m.OldList = c[8] + "\t" + c[9] + "\t" + c[10] + "\t" + c[11];
                if (c.Length > 12 && int.TryParse(c[12], out v) && v >= 1 && v <= 360000) m.RepeatSeconds = v;
                if (c.Length > 13 && int.TryParse(c[13], out v) && v >= 0 && v < 1440) m.UntilMinute = v;
                byKey[slot] = m;
            }
            // 동작 파일: 매크로\M1.txt … (목록 줄이 없어도 동작 파일만 있으면 가져와요)
            string stepDir = Path.Combine(dir, "매크로");
            for (int i = 0; i < nums.Length; i++)
            {
                var lines = ReadMaybe(Path.Combine(stepDir, "M" + nums[i] + ".txt"));
                if (lines == null) continue;
                var steps = lines.Where(l => l.Trim().Length > 0).ToList();
                if (steps.Count == 0) continue;
                OldMacro m;
                if (!byKey.TryGetValue(i, out m)) { m = new OldMacro { Slot = i }; byKey[i] = m; }
                m.StepLines = steps;
            }
            foreach (var l in ReadMaybe(Path.Combine(dir, "settings.txt")) ?? new string[0])
            {
                if (!l.StartsWith("매크로아이콘.")) continue;
                int eq = l.IndexOf('='), s, ic;
                if (eq > 7 && int.TryParse(l.Substring(7, eq - 7), out s) && int.TryParse(l.Substring(eq + 1), out ic) && byKey.ContainsKey(s)) byKey[s].Icon = ic;
            }
            src.Macros = byKey.Values.Where(m => m.StepLines.Count > 0).OrderBy(m => m.Slot).ToList();
            var stamp = new[] { Path.Combine(dir, "매크로.txt"), stepDir }.Where(p => File.Exists(p) || Directory.Exists(p)).Select(p => File.GetLastWriteTime(p)).ToList();
            src.When = stamp.Count > 0 ? stamp.Max() : Directory.GetLastWriteTime(dir);
            src.Version = GuessVersion(Path.GetDirectoryName(dir));
            return src;
        }

        static string GuessVersion(string appDir)
        {
            try
            {
                if (appDir == null) return "";
                var exe = Path.Combine(appDir, "CheokCheok.exe");
                if (!File.Exists(exe)) return "";
                var v = System.Diagnostics.FileVersionInfo.GetVersionInfo(exe).FileVersion ?? "";
                if (v.StartsWith("0.") || v.Length == 0) return "옛 판 (" + File.GetLastWriteTime(exe).ToString("MM-dd") + ")";
                var p = v.Split('.'); return "v" + p[0] + "." + (p.Length > 1 ? p[1] : "0") + "." + (p.Length > 2 ? p[2] : "0");
            }
            catch (IOException) { return ""; }
        }

        // 고른 폴더가 척척 폴더·data_share·매크로 폴더 어느 것이든 data_share를 찾아요
        internal static string Normalize(string dir)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
            Func<string, bool> has = d => File.Exists(Path.Combine(d, "매크로.txt")) || File.Exists(Path.Combine(d, "매크로.txt.bak")) || Directory.Exists(Path.Combine(d, "매크로"));
            if (Path.GetFileName(dir) == "매크로" && Directory.GetFiles(dir, "M*.txt").Length > 0) dir = Path.GetDirectoryName(dir);
            if (has(dir)) return dir;
            foreach (var name in new[] { "data_share", "data" })
            {
                var d = Path.Combine(dir, name);
                if (Directory.Exists(d) && has(d)) return d;
            }
            return null;
        }

        internal static bool Same(string a, string b)
        {
            return Path.GetFullPath(a).TrimEnd('\\').Equals(Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
        }

        internal static List<OldSource> Find(int msLimit)
        {
            var found = new List<OldSource>();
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

        static void Scan(string dir, int depth, List<OldSource> found, HashSet<string> seen, System.Diagnostics.Stopwatch sw, int msLimit)
        {
            if (sw.ElapsedMilliseconds > msLimit || depth < 0 || string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            string[] subs;
            try { subs = Directory.GetDirectories(dir); } catch (IOException) { return; } catch (UnauthorizedAccessException) { return; }
            foreach (var d in subs)
            {
                string n = Path.GetFileName(d);
                if (n.StartsWith(".") || n.StartsWith("$") || n == "node_modules" || n == "가져오기전_백업" || n == "캡처") continue;
                try
                {
                    if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) continue;
                    if (n == "data_share" || n == "data")
                    {
                        string full = Path.GetFullPath(d).TrimEnd('\\');
                        if (seen.Add(full) && Normalize(full) == full)
                        {
                            var s = Read(full);
                            if (s != null && s.Macros.Count > 0) found.Add(s);
                        }
                        continue;
                    }
                }
                catch (Exception e) { Store.Log("예전 매크로 찾기: " + e.GetType().Name); continue; }
                Scan(d, depth - 1, found, seen, sw, msLimit);
                if (sw.ElapsedMilliseconds > msLimit) return;
            }
        }
    }

    public partial class MainForm
    {
        internal const string OldMacroMenuText = "예전 버전 매크로 불러오기…";

        // 처음 켰을 때 한 번: 매크로가 하나도 없고 예전 매크로가 보이면 물어봐요
        void MaybeAskOldMacros()
        {
            if (!FeatureSwitch.On("macro") || PlanConf.Get("예전매크로물어봄", "0") == "1") return;
            if (Macros.Items.Any(x => x.Steps.Count > 0)) { PlanConf.Set("예전매크로물어봄", "1"); return; }
            var t = new Thread(delegate()
            {
                List<OldSource> found = null;
                try { found = OldMacroFiles.Find(4000); } catch (Exception e) { Store.Log("예전 매크로 찾기 " + e.Message); }
                try
                {
                    BeginInvoke((Action)delegate
                    {
                        PlanConf.Set("예전매크로물어봄", "1");
                        if (found == null || found.Count == 0 || quitting) return;
                        var best = found[0];
                        if (SkinBox.Show((IWin32Window)null, "예전 척척에 저장한 매크로 " + best.Macros.Count + "개를 찾았어요.\n" + best.Dir + "\n\n지금 척척으로 불러올까요? (예전 파일은 그대로 둬요)\n나중에는 트레이 메뉴 '" + OldMacroMenuText + "'에서 할 수 있어요.", "척척 도우미 · 예전 매크로", MessageBoxButtons.YesNo) == DialogResult.Yes)
                            OpenOldMacros(found);
                    });
                }
                catch (InvalidOperationException) { }   // 그 사이 척척이 꺼짐
            });
            t.IsBackground = true; t.Start();
        }

        internal void OpenOldMacros(List<OldSource> preset = null)
        {
            if (!FeatureSwitch.On("macro")) { Toast.Show("설정에서 이 기능을 켜 주세요."); return; }
            if (MacroBusy() || TryFocusWorkTool()) return;
            ShowWorkTool(new OldMacroForm(preset, delegate(List<OldMacro> picked) { return MacroBusy() ? null : BringOldMacros(picked); }, ExistingStepKeys, EmptyMacroCount));
        }

        static string StepKey(IEnumerable<string> lines) { return string.Join("\n", lines.Select(s => s.Trim()).ToArray()); }
        internal HashSet<string> ExistingStepKeys() { return new HashSet<string>(Macros.Items.Where(m => m.Steps.Count > 0).Select(m => StepKey(m.Steps.Select(s => s.Save())))); }
        int EmptyMacroCount() { return Macros.Items.Count(m => m.Steps.Count == 0); }

        // 예전 줄을 지금 척척의 매크로로 바꿔 빈 자리에 넣어요. 지금 있는 매크로는 덮지 않아요.
        internal string BringOldMacros(List<OldMacro> picked)
        {
            int added = 0, dup = 0, noRoom = 0, keyCleared = 0, badLines = 0;
            var names = new List<string>();
            foreach (var om in picked)
            {
                var existing = ExistingStepKeys();
                Macro next = BuildOldMacro(om, ref badLines);
                if (next.Steps.Count == 0) continue;
                if (existing.Contains(StepKey(next.Steps.Select(s => s.Save()))) || existing.Contains(StepKey(om.StepLines))) { dup++; continue; }
                int to = FirstEmptyMacro();
                if (to < 0) { noRoom++; continue; }
                if (ClearConflicts(next)) keyCleared++;
                if (PlaceMacro(next, om.Icon, to)) { added++; names.Add(Slots.Nums[to] + "번 " + om.Label); }
            }
            var sb = new StringBuilder();
            sb.Append(added > 0 ? added + "개를 불러왔어요." : "새로 불러온 매크로가 없어요.");
            if (names.Count > 0) sb.Append("\n" + string.Join(", ", names.ToArray()));
            if (dup > 0) sb.Append("\n같은 매크로가 이미 있어서 " + dup + "개는 건너뛰었어요.");
            if (noRoom > 0) sb.Append("\n빈 자리가 없어서 " + noRoom + "개는 못 넣었어요. 안 쓰는 매크로를 지우고 다시 해 주세요.");
            if (keyCleared > 0) sb.Append("\n지금 매크로와 겹치는 단축키·마우스 버튼은 비워 뒀어요(" + keyCleared + "개). 매크로 화면에서 새로 정해 주세요.");
            if (badLines > 0) sb.Append("\n읽지 못한 동작 줄 " + badLines + "개는 뺐어요.");
            return sb.ToString();
        }

        static Macro BuildOldMacro(OldMacro om, ref int badLines)
        {
            int repeat = om.Repeat < 1 ? 1 : om.Repeat;
            var m = new Macro
            {
                Name = om.Name.Trim().Length > 0 ? om.Name : "가져온 매크로 " + Slots.Nums[om.Slot],
                Repeat = repeat, Speed = om.Speed, Gap = om.Gap,
                Mode = (MacroRepeatMode)(om.Mode >= 0 ? om.Mode : (om.Repeat != 1 ? 3 : 0)),
                Hotkey = om.Hotkey, MouseButton = om.MouseButton, AppName = om.AppName, OldList = om.OldList,
                RepeatSeconds = om.RepeatSeconds, UntilMinute = om.UntilMinute
            };
            long carry = 0;
            foreach (var line in om.StepLines)
            {
                MacroStep step = null;
                try { step = MacroStep.Load(line); } catch (Exception e) { Store.Log("예전 동작 줄 " + e.GetType().Name); }
                if (step == null) { badLines++; continue; }
                int w = Math.Max(0, step.Wait);
                if (step.IsLegacyMovement) { m.HasRemovedMovement = true; carry += w; continue; }   // 옛 마우스 이동 줄: 시간만 다음 줄에 더해요
                if (carry > 0) { step.Wait = (int)Math.Min(1073741823L, carry + w); carry = 0; }
                m.Steps.Add(step);
            }
            return m;
        }

        // 지금 매크로와 단축키·마우스 버튼이 겹치면 비워요
        bool ClearConflicts(Macro next)
        {
            bool changed = false;
            foreach (var m in Macros.Items.Where(x => x.Steps.Count > 0))
            {
                if (next.Hotkey.Trim().Length > 0 && string.Equals(m.Hotkey.Trim(), next.Hotkey.Trim(), StringComparison.OrdinalIgnoreCase)) { next.Hotkey = ""; changed = true; }
                if (next.MouseButton != 0 && m.MouseButton == next.MouseButton) { next.MouseButton = 0; changed = true; }
            }
            return changed;
        }
    }

    internal sealed class OldMacroForm : WorkToolForm
    {
        internal readonly ComboBox Where;
        internal readonly ListView List;
        internal readonly Button Ok;
        List<OldSource> sources = new List<OldSource>();

        // bring: 고른 것을 넣고 결과 글(못 넣으면 null) · existing: 지금 있는 동작 묶음 · empty: 빈 자리 수
        internal OldMacroForm(List<OldSource> preset, Func<List<OldMacro>, string> bring, Func<HashSet<string>> existing, Func<int> empty)
            : base("예전 버전 매크로 불러오기", 440, "예전 척척 폴더의 data_share에 저장한 매크로를 지금 척척의 빈 자리로 가져와요. 예전 파일은 바꾸지 않아요. 지금 있는 매크로는 덮어쓰지 않고, 같은 매크로가 이미 있으면 건너뛰어요.")
        {
            ClientSize = new Size(680, 470);
            var top = new Panel { Dock = DockStyle.Top, Height = 40 };
            Where = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, AccessibleName = "찾은 곳" };
            var browse = new FamilyButton("폴더 고르기…", FamilyKind.Normal) { Dock = DockStyle.Right, Width = 118 };
            var label = new Label { Text = "찾은 곳", Dock = DockStyle.Left, Width = 64, Font = Theme.Bold(10f), Padding = new Padding(0, 4, 0, 0) };
            top.Controls.Add(Where); top.Controls.Add(label); top.Controls.Add(browse);
            List = new ListView { Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true, HeaderStyle = ColumnHeaderStyle.Nonclickable, AccessibleName = "예전 매크로" };
            List.Columns.Add("예전 자리", 86); List.Columns.Add("이름", 220); List.Columns.Add("동작", 70); List.Columns.Add("단축키", 110); List.Columns.Add("알림", 120);
            Body.Controls.Add(List); Body.Controls.Add(top);

            Action<OldSource> fill = delegate(OldSource s)
            {
                List.Items.Clear();
                var have = existing();
                foreach (var m in s.Macros)
                {
                    bool dup = have.Contains(string.Join("\n", m.StepLines.Select(x => x.Trim()).ToArray()));
                    var it = new ListViewItem(new[] { Slots.Nums[m.Slot] + "번", m.Label, m.StepLines.Count + "줄", m.Hotkey, dup ? "이미 있어요" : "" }) { Tag = m, Checked = !dup };
                    if (dup) it.ForeColor = Theme.Sub;
                    List.Items.Add(it);
                }
                result.Text = "지금 빈 자리 " + empty() + "개 · 앞쪽 빈 자리부터 넣어요.";
                Ok.Enabled = s.Macros.Count > 0;
            };
            Action<List<OldSource>> setSources = delegate(List<OldSource> l)
            {
                sources = l; Where.Items.Clear();
                foreach (var s in l) Where.Items.Add(s.ToString());
                if (l.Count > 0) Where.SelectedIndex = 0;
                else { result.Text = "찾지 못했어요. [폴더 고르기…]로 예전 척척 폴더를 골라 주세요."; Ok.Enabled = false; }
            };
            Where.SelectedIndexChanged += delegate { if (Where.SelectedIndex >= 0) fill(sources[Where.SelectedIndex]); };

            browse.Click += delegate
            {
                using (var d = new FolderBrowserDialog { Description = "예전 척척 폴더(CheokCheok.exe가 있던 곳)나 그 안의 data_share 폴더를 골라 주세요.", ShowNewFolderButton = false })
                {
                    if (d.ShowDialog(this) != DialogResult.OK) return;
                    var s = OldMacroFiles.Read(d.SelectedPath);
                    if (s == null) { SkinBox.Show(this, "이 폴더에서 매크로 저장 파일(data_share\\매크로.txt · 매크로\\M1.txt …)을 찾지 못했어요.", "척척 도우미", MessageBoxButtons.OK); return; }
                    if (OldMacroFiles.Same(s.Dir, Store.Dir)) { SkinBox.Show(this, "지금 쓰는 척척의 폴더예요. 예전 버전 폴더를 골라 주세요.", "척척 도우미", MessageBoxButtons.OK); return; }
                    if (s.Macros.Count == 0) { SkinBox.Show(this, "이 폴더에는 저장한 매크로가 없어요.", "척척 도우미", MessageBoxButtons.OK); return; }
                    var l = new List<OldSource> { s }; l.AddRange(sources.Where(x => !OldMacroFiles.Same(x.Dir, s.Dir)));
                    setSources(l);
                }
            };

            Ok = AddAction("고른 것 불러오기", 140, delegate
            {
                if (Where.SelectedIndex < 0) return;
                var picked = List.Items.Cast<ListViewItem>().Where(i => i.Checked).Select(i => (OldMacro)i.Tag).ToList();
                if (picked.Count == 0) { result.Text = "불러올 매크로에 체크해 주세요."; return; }
                string report = bring(picked);
                if (report == null) return;
                fill(sources[Where.SelectedIndex]);
                SkinBox.Show(this, report, "척척 도우미 · 예전 매크로", MessageBoxButtons.OK);
            }, true);
            Ok.Enabled = false;

            Shown += delegate
            {
                if (preset != null) { setSources(preset); return; }
                result.Text = "찾는 중이에요…";
                var t = new Thread(delegate()
                {
                    List<OldSource> l;
                    try { l = OldMacroFiles.Find(6000); } catch (Exception e) { Store.Log("예전 매크로 찾기 " + e.Message); l = new List<OldSource>(); }
                    try { BeginInvoke((Action)delegate { if (!IsDisposed) setSources(l); }); } catch (InvalidOperationException) { }
                });
                t.IsBackground = true; t.Start();
            };
        }
    }
}
