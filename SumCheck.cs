// 합계 검산: 바탕화면 '합계 검산기'(12/1판)를 척척 안으로 옮긴 것. 검사 규칙(Checker)은 원본 그대로, 화면은 척척 모양.
// 원본과 다른 곳: 정상 기억(Memory)은 못 읽으면 안 쓰고, 쓸 때는 임시 파일과 바꿔치기해요.
// 엑셀(.xlsx)은 읽기만 하고 같은 폴더에 '_검사본'을 새로 저장해요. 인터넷·엑셀 필요 없음.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Xml.Linq;

namespace CheokCheok.Hapgye
{
    class Cell
    {
        public string Ref; public int Row, Col;
        public string V, Text, Formula;
        public bool IsNum, IsFormula, IsText, HasSum;
        public double Num;
        public XElement El;
    }

    class Issue
    {
        public string Sheet, Ref, Kind, Reason, Value;
        public Cell Cell; public SheetData SD;
        public int Level = 2; // 1=빨강(거의 확실) 2=노랑(확인 권장)
    }

    class SheetData
    {
        public HashSet<int> HiddenRows = new HashSet<int>();
        public HashSet<int> Excl;
        public string Name, Path;
        public XDocument Doc;
        public Dictionary<long, Cell> Cells = new Dictionary<long, Cell>();
        public Cell Get(int row, int col)
        {
            Cell c; return Cells.TryGetValue(((long)row << 20) | (long)col, out c) ? c : null;
        }
    }

    class Report
    {
        public string Input, Output, Error;
        public List<Issue> Issues = new List<Issue>();
        public int Sheets;
        public int Ignored;   // 정상으로 표시해 둬서 뺀 칸 수
        public int Learned;   // 이번에 검사본의 '무시' 칸에서 새로 기억한 수
        public string FileKey;
        public bool MemoryFailed;   // 정상 기억 파일을 못 읽거나 못 써서 이번에는 그대로 둠
    }

    // '정상' 기억: 파일 이름+시트+칸+종류+(내용 해시)만 작은 글자 파일에 저장 (칸 내용 값은 저장하지 않아요)
    static class Memory
    {
        public static string PathFile()
        {
            return Path.Combine(CheokCheok.Store.Dir, "합계검산_기억.txt");
        }
        static string Clean(string s) { return (s ?? "").Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' '); }
        // 검사본 이름(원본_검사본, _검사본_2)도 원본과 같은 파일로 봐요
        public static string KeyOf(string input)
        {
            string n = Path.GetFileNameWithoutExtension(input);
            string prev;
            do { prev = n; n = Regex.Replace(n, @"_검사본(_\d+)?$", ""); } while (n != prev);
            return n.ToLowerInvariant();
        }
        public static string HashOf(string fileKey, string sheet, string cellRef, Cell c)
        {
            string v = c == null ? "" : (c.Formula ?? "") + "|" + (c.IsText ? c.Text : c.V);
            using (System.Security.Cryptography.SHA1 sha = System.Security.Cryptography.SHA1.Create())
            {
                byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(fileKey + "\n" + sheet + "\n" + cellRef + "\n" + v));
                return BitConverter.ToString(h, 0, 8).Replace("-", "");
            }
        }
        public static string EntryKey(string sheet, string cellRef, string kind) { return Clean(sheet) + "|" + cellRef + "|" + Clean(kind); }

        static List<string[]> ReadAll()
        {
            List<string[]> all = new List<string[]>();
            try
            {
                foreach (string line in File.ReadAllLines(PathFile(), Encoding.UTF8))
                {
                    if (line.Length == 0 || line[0] == '#') continue;
                    string[] f = line.Split('\t');
                    if (f.Length == 5) all.Add(f);
                }
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (Exception e) { CheokCheok.Store.Log("합계 검산 기억 읽기 " + e.Message); return null; }   // 빈 목록으로 덮어쓰지 않게
            return all;
        }
        static bool WriteAll(List<string[]> all)
        {
            try
            {
                string p = PathFile();
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                List<string> lines = new List<string>();
                lines.Add("# 합계 검산 정상 기억 (파일 이름·시트·칸·종류·내용 해시 · 칸 안의 값은 저장하지 않아요)");
                foreach (string[] f in all) lines.Add(string.Join("\t", f));
                string tmp = p + ".tmp";   // 쓰다 끊겨도 원본이 남게
                try
                {
                    File.WriteAllLines(tmp, lines.ToArray(), new UTF8Encoding(true));
                    if (File.Exists(p)) File.Replace(tmp, p, p + ".bak"); else File.Move(tmp, p);
                }
                finally { if (File.Exists(tmp)) File.Delete(tmp); }
                return true;
            }
            catch (Exception e) { CheokCheok.Store.Log("합계 검산 기억 쓰기 " + e.Message); return false; }
        }
        // 이 파일의 기억: 시트|칸|종류 → 해시 (못 읽으면 null)
        public static Dictionary<string, string> Load(string fileKey)
        {
            List<string[]> all = ReadAll();
            if (all == null) return null;
            Dictionary<string, string> d = new Dictionary<string, string>();
            foreach (string[] f in all) if (f[0] == fileKey) d[EntryKey(f[1], f[2], f[3])] = f[4];
            return d;
        }
        public static int Count(string fileKey) { List<string[]> all = ReadAll(); return all == null ? 0 : all.Count(f => f[0] == fileKey); }
        public static bool Merge(string fileKey, Dictionary<string, string[]> add) // 키 → {시트,칸,종류,해시}
        {
            if (add.Count == 0) return true;
            List<string[]> all = ReadAll();
            if (all == null) return false;
            foreach (KeyValuePair<string, string[]> kv in add)
            {
                string[] a = kv.Value;
                string[] ex = all.FirstOrDefault(f => f[0] == fileKey && EntryKey(f[1], f[2], f[3]) == kv.Key);
                if (ex != null) ex[4] = a[3]; else all.Add(new string[] { fileKey, Clean(a[0]), a[1], Clean(a[2]), a[3] });
            }
            return WriteAll(all);
        }
        // 지운 수 (못 읽거나 못 쓰면 -1 · 기억은 그대로)
        public static int Clear(string fileKey)
        {
            List<string[]> all = ReadAll();
            if (all == null) return -1;
            int n = all.RemoveAll(f => f[0] == fileKey);
            return n > 0 && !WriteAll(all) ? -1 : n;
        }
    }

    static class Checker
    {
        static readonly XNamespace NS = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        static readonly XNamespace RNS = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        static readonly XNamespace PNS = "http://schemas.openxmlformats.org/package/2006/relationships";
        static readonly XNamespace CNS = "http://schemas.openxmlformats.org/package/2006/content-types";
        public const string K1 = "합계에서 빠진 칸", K2 = "글자로 된 숫자", K3 = "크기가 튀는 칸", K4 = "손으로 적은 합계", K5 = "소계 두 번 더함", K6 = "숨긴 행 포함";
        public static readonly string[] Kinds = { K1, K2, K4, K5, K3, K6 };
        static readonly Regex HeadRx = new Regex(@"번호|순번|연번|품번|코드|규격|연도|년도|날짜|일자|일시|^\s*(no\.?|code|id|date|year)\s*$", RegexOptions.IgnoreCase);
        static readonly Regex TotalRx = new Regex(@"합\s*계|소\s*계|총\s*계|^\s*계\s*$|^\s*합\s*$|total", RegexOptions.IgnoreCase);

        static readonly Regex RefRx = new Regex(@"^([A-Z]+)(\d+)$");
        static readonly Regex ShiftRx = new Regex(@"(?<![A-Za-z_\d.])(\$?)([A-Z]{1,3})(\$?)(\d+)(?![\d(A-Za-z_])");
        static readonly Regex SumRx = new Regex(@"(?<![A-Z_.])(SUM|SUBTOTAL)\(([^()]*)\)");
        static readonly Regex RangeRx = new Regex(@"^\$?([A-Z]{1,3})\$?(\d+)(?::\$?([A-Z]{1,3})\$?(\d+))?$");
        static readonly Regex NumTextRx = new Regex(@"^[+-]?(\d{1,3}(,\d{3})+|\d+)(\.\d+)?%?$");

        public static int ColNum(string s) { int n = 0; foreach (char ch in s) n = n * 26 + (ch - 'A' + 1); return n; }
        public static string ColName(int n) { string s = ""; while (n > 0) { int m = (n - 1) % 26; s = (char)('A' + m) + s; n = (n - 1) / 26; } return s; }

        static ZipArchiveEntry Find(ZipArchive z, string name)
        {
            name = name.TrimStart('/');
            foreach (ZipArchiveEntry e in z.Entries)
                if (string.Equals(e.FullName, name, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }
        static XDocument ReadXml(ZipArchive z, string name)
        {
            ZipArchiveEntry e = Find(z, name);
            if (e == null) return null;
            using (Stream s = e.Open()) return XDocument.Load(s);
        }
        static string Resolve(string baseDir, string target)
        {
            if (target.StartsWith("/")) return target.TrimStart('/');
            List<string> parts = new List<string>();
            string all = (baseDir.Length > 0 ? baseDir + "/" : "") + target;
            foreach (string p in all.Split('/'))
            {
                if (p == "..") { if (parts.Count > 0) parts.RemoveAt(parts.Count - 1); }
                else if (p != "." && p.Length > 0) parts.Add(p);
            }
            return string.Join("/", parts.ToArray());
        }
        static string DirOf(string p) { int i = p.LastIndexOf('/'); return i < 0 ? "" : p.Substring(0, i); }
        static string NameOf(string p) { int i = p.LastIndexOf('/'); return i < 0 ? p : p.Substring(i + 1); }

        static string ShiftFormula(string f, int dRow, int dCol)
        {
            return ShiftRx.Replace(f, delegate (Match m)
            {
                string c = m.Groups[2].Value; string r = m.Groups[4].Value;
                if (m.Groups[1].Value != "$") c = ColName(Math.Max(1, ColNum(c) + dCol));
                if (m.Groups[3].Value != "$") r = Math.Max(1, int.Parse(r) + dRow).ToString();
                return m.Groups[1].Value + c + m.Groups[3].Value + r;
            });
        }

        static List<string> ReadShared(ZipArchive z, string path)
        {
            List<string> list = new List<string>();
            XDocument d = path == null ? null : ReadXml(z, path);
            if (d == null) return list;
            foreach (XElement si in d.Root.Elements(NS + "si"))
            {
                StringBuilder sb = new StringBuilder();
                foreach (XElement t in si.Descendants(NS + "t"))
                {
                    bool ph = false;
                    foreach (XElement a in t.Ancestors()) if (a.Name == NS + "rPh") { ph = true; break; }
                    if (!ph) sb.Append(t.Value);
                }
                list.Add(sb.ToString());
            }
            return list;
        }

        static void LoadSheet(SheetData sd, List<string> sst)
        {
            foreach (XElement rw in sd.Doc.Descendants(NS + "row"))
            {
                string hd = (string)rw.Attribute("hidden"); int rn;
                if ((hd == "1" || hd == "true") && int.TryParse((string)rw.Attribute("r"), out rn)) sd.HiddenRows.Add(rn);
            }
            Dictionary<string, Cell> masters = new Dictionary<string, Cell>();
            Dictionary<string, string> masterText = new Dictionary<string, string>();
            List<KeyValuePair<Cell, string>> children = new List<KeyValuePair<Cell, string>>();
            foreach (XElement c in sd.Doc.Descendants(NS + "c"))
            {
                string r = (string)c.Attribute("r");
                if (r == null) continue;
                Match m = RefRx.Match(r);
                if (!m.Success) continue;
                Cell cell = new Cell();
                cell.Ref = r; cell.Col = ColNum(m.Groups[1].Value); cell.Row = int.Parse(m.Groups[2].Value); cell.El = c;
                string t = (string)c.Attribute("t");
                XElement v = c.Element(NS + "v"); XElement f = c.Element(NS + "f");
                cell.V = v == null ? null : v.Value;
                if (t == "s")
                {
                    int idx; if (cell.V != null && int.TryParse(cell.V, out idx) && idx >= 0 && idx < sst.Count) { cell.Text = sst[idx]; cell.IsText = true; }
                }
                else if (t == "inlineStr")
                {
                    XElement ise = c.Element(NS + "is");
                    if (ise != null) { cell.Text = string.Concat(ise.Descendants(NS + "t").Select(x => x.Value).ToArray()); cell.IsText = true; }
                }
                else if (t == "str") { cell.Text = cell.V; cell.IsText = true; }
                else if (t == null || t == "n")
                {
                    double d;
                    if (cell.V != null && double.TryParse(cell.V, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) { cell.IsNum = true; cell.Num = d; }
                }
                if (f != null)
                {
                    cell.IsFormula = true;
                    string ft = (string)f.Attribute("t"); string si = (string)f.Attribute("si");
                    if (ft == "shared" && si != null)
                    {
                        if (f.Value.Length > 0) { cell.Formula = f.Value; masters[si] = cell; masterText[si] = f.Value; }
                        else children.Add(new KeyValuePair<Cell, string>(cell, si));
                    }
                    else cell.Formula = f.Value;
                }
                sd.Cells[((long)cell.Row << 20) | (long)cell.Col] = cell;
            }
            foreach (KeyValuePair<Cell, string> kv in children)
            {
                Cell mc;
                if (masters.TryGetValue(kv.Value, out mc))
                    kv.Key.Formula = ShiftFormula(masterText[kv.Value], kv.Key.Row - mc.Row, kv.Key.Col - mc.Col);
            }
            foreach (Cell c in sd.Cells.Values)
                if (c.Formula != null && SumRx.IsMatch(c.Formula.ToUpperInvariant())) c.HasSum = true;
        }

        static bool IsTextNumber(Cell c)
        {
            if (c == null || !c.IsText || c.IsFormula || c.Text == null) return false;
            string s = c.Text.Trim().TrimStart('\'');
            if (!NumTextRx.IsMatch(s)) return false;
            string digits = s.TrimStart('+', '-');
            if (digits.Length > 1 && digits[0] == '0' && digits[1] != '.') return false; // 001 같은 번호는 제외
            return true;
        }
        static bool IsNumberish(Cell c)
        {
            if (c == null || c.HasSum) return false;
            if (c.IsNum) return true;
            if (c.IsFormula && !c.IsText && c.V == null) return true;
            return IsTextNumber(c);
        }

        static void Add(Dictionary<string, Issue> map, SheetData sd, Cell c, string kind, string reason, int level)
        {
            string key = sd.Name + "|" + c.Ref; Issue i;
            if (map.TryGetValue(key, out i))
            {
                if (i.Kind.IndexOf(kind) < 0) i.Kind += " + " + kind;
                i.Reason += " / " + reason;
                if (level < i.Level) i.Level = level;
            }
            else
            {
                i = new Issue(); i.Sheet = sd.Name; i.Ref = c.Ref; i.Kind = kind; i.Reason = reason; i.Cell = c; i.SD = sd; i.Level = level;
                i.Value = c.IsText ? c.Text : c.V;
                map[key] = i;
            }
        }

        // SUM 또는 SUBTOTAL(9/109) 안의 범위들 (c1,r1,c2,r2). 합계가 아닌 SUBTOTAL이면 null
        static List<int[]> ParseSum(Match sm, out bool ignoreHidden)
        {
            ignoreHidden = false;
            string[] args = sm.Groups[2].Value.Split(',');
            int start = 0;
            if (sm.Groups[1].Value == "SUBTOTAL")
            {
                string fn = args[0].Trim();
                if (fn != "9" && fn != "109") return null;
                ignoreHidden = fn == "109"; start = 1;
            }
            List<int[]> ranges = new List<int[]>();
            for (int a = start; a < args.Length; a++)
            {
                Match rm = RangeRx.Match(args[a].Trim());
                if (!rm.Success) continue;
                int c1 = ColNum(rm.Groups[1].Value), r1 = int.Parse(rm.Groups[2].Value);
                int c2 = rm.Groups[3].Success ? ColNum(rm.Groups[3].Value) : c1;
                int r2 = rm.Groups[4].Success ? int.Parse(rm.Groups[4].Value) : r1;
                ranges.Add(new int[] { Math.Min(c1, c2), Math.Min(r1, r2), Math.Max(c1, c2), Math.Max(r1, r2) });
            }
            return ranges;
        }
        static List<int[]> AllRanges(Cell c)
        {
            List<int[]> all = new List<int[]>(); bool ih;
            foreach (Match m in SumRx.Matches(c.Formula.ToUpperInvariant())) { var r = ParseSum(m, out ih); if (r != null) all.AddRange(r); }
            return all;
        }

        static void CheckSums(SheetData sd, Dictionary<string, Issue> map)
        {
            List<Cell> sumCells = sd.Cells.Values.Where(c => c.HasSum).ToList();
            foreach (Cell cell in sumCells)
            {
                foreach (Match sm in SumRx.Matches(cell.Formula.ToUpperInvariant()))
                {
                    bool ignoreHidden; string fname = sm.Groups[1].Value;
                    List<int[]> ranges = ParseSum(sm, out ignoreHidden);
                    if (ranges == null || ranges.Count == 0) continue;
                    // 숨긴 행이 합계 범위에 들어 있는 경우 (SUBTOTAL 109는 숨긴 행을 빼므로 제외)
                    if (!ignoreHidden && sd.HiddenRows.Count > 0)
                    {
                        List<int> hid = sd.HiddenRows.Where(h => h != cell.Row && ranges.Any(x => x[1] < x[3] && h >= x[1] && h <= x[3])).OrderBy(h => h).ToList();
                        if (hid.Count > 0)
                            Add(map, sd, cell, K6, "합계 범위에 숨긴 행 " + hid.Count + "개가 들어 있어요 (행 " + Describe(hid.Select(h => h.ToString()).ToList()) + "). 숨긴 줄도 합계에 더해져요 — 일부러 숨긴 게 맞는지 확인해 주세요", 2);
                    }
                    // 소계를 합계에서 두 번 더한 경우 (SUM 범위 안에 소계 칸과 그 소계가 더한 칸이 같이 있음)
                    if (fname == "SUM")
                    {
                        List<string> dbl = new List<string>();
                        foreach (int[] x in ranges.Where(x => x[0] == cell.Col && x[2] == cell.Col && x[3] < cell.Row))
                            foreach (Cell inner in sumCells)
                            {
                                if (inner == cell || inner.Col != cell.Col || inner.Row < x[1] || inner.Row > x[3]) continue;
                                if (AllRanges(inner).Any(y => y[0] == cell.Col && y[2] == cell.Col && y[3] < inner.Row && y[1] >= x[1]) && !dbl.Contains(inner.Ref)) dbl.Add(inner.Ref);
                            }
                        if (dbl.Count > 0)
                            Add(map, sd, cell, K5, "소계 칸(" + Describe(dbl) + ")이 이미 더한 칸들이 이 합계 범위에도 같이 들어 있어서 두 번 더해져요", 1);
                    }
                    // 세로 합계: 같은 열, 위쪽 범위
                    List<int[]> vr = ranges.Where(x => x[0] == cell.Col && x[2] == cell.Col && x[3] < cell.Row).ToList();
                    if (vr.Count > 0)
                    {
                        List<int> missing = new List<int>();
                        int top = cell.Row;
                        for (int r = cell.Row - 1; r >= 1 && IsNumberish(sd.Get(r, cell.Col)); r--) top = r;
                        for (int r = top; r < cell.Row; r++)
                            if (!vr.Any(x => r >= x[1] && r <= x[3])) missing.Add(r);
                        if (missing.Count > 0)
                            Add(map, sd, cell, K1, "합계 범위가 바로 위 숫자 칸을 다 포함하지 않아요 (빠진 칸: " + Describe(missing.Select(r => ColName(cell.Col) + r).ToList()) + ")", 1);
                    }
                    // 가로 합계: 같은 행, 왼쪽 범위
                    List<int[]> hr = ranges.Where(x => x[1] == cell.Row && x[3] == cell.Row && x[2] < cell.Col).ToList();
                    if (hr.Count > 0)
                    {
                        List<int> missing = new List<int>();
                        int left = cell.Col;
                        for (int c = cell.Col - 1; c >= 1 && IsNumberish(sd.Get(cell.Row, c)) && !Excluded(sd).Contains(c); c--) left = c;
                        for (int c = left; c < cell.Col; c++)
                            if (!hr.Any(x => c >= x[0] && c <= x[2])) missing.Add(c);
                        if (missing.Count > 0)
                            Add(map, sd, cell, K1, "합계 범위가 바로 왼쪽 숫자 칸을 다 포함하지 않아요 (빠진 칸: " + Describe(missing.Select(c => ColName(c) + cell.Row).ToList()) + ")", 1);
                    }
                }
            }
        }

        // 순번·연도·날짜·코드 같은 열은 검사에서 뺀다 (머리글 낱말 또는 1,2,3… 연속 정수)
        static HashSet<int> Excluded(SheetData sd)
        {
            if (sd.Excl != null) return sd.Excl;
            HashSet<int> h = new HashSet<int>();
            foreach (var g in sd.Cells.Values.GroupBy(c => c.Col))
            {
                if (g.Any(c => c.IsText && c.Row <= 6 && c.Text != null && c.Text.Trim().Length <= 12 && !IsTextNumber(c) && HeadRx.IsMatch(c.Text))) { h.Add(g.Key); continue; }
                List<Cell> nums = g.Where(c => c.IsNum && !c.IsFormula).OrderBy(c => c.Row).ToList();
                if (nums.Count >= 4 && nums.All(c => c.Num == Math.Floor(c.Num)))
                {
                    bool seq = true;
                    for (int i = 1; i < nums.Count; i++) if (nums[i].Num != nums[i - 1].Num + 1) { seq = false; break; }
                    if (seq) h.Add(g.Key);
                }
            }
            sd.Excl = h; return h;
        }

        static bool RowHasTotalLabel(SheetData sd, int row, int beforeCol)
        {
            foreach (Cell c in sd.Cells.Values)
                if (c.Row == row && c.Col < beforeCol && c.IsText && c.Text != null && TotalRx.IsMatch(c.Text)) return true;
            return false;
        }

        // 합계 자리인데 수식 없이 손으로 적은 숫자: 바로 위 칸들의 합과 다르면 빨강
        static void CheckHand(SheetData sd, Dictionary<string, Issue> map)
        {
            HashSet<int> ex = Excluded(sd);
            List<Cell> labelCells = sd.Cells.Values.Where(c => c.IsText && c.Text != null && TotalRx.IsMatch(c.Text)).ToList();
            foreach (Cell cell in sd.Cells.Values.Where(c => c.IsNum && !c.IsFormula && !ex.Contains(c.Col)).ToList())
            {
                if (!labelCells.Any(l => l.Row == cell.Row && l.Col < cell.Col)) continue;
                double sum = 0; int n = 0;
                for (int r = cell.Row - 1; r >= 1; r--)
                {
                    Cell u = sd.Get(r, cell.Col);
                    if (u == null || !u.IsNum || u.HasSum || labelCells.Any(l => l.Row == r && l.Col < cell.Col)) break;
                    sum += u.Num; n++;
                }
                if (n < 2) continue;
                if (Math.Abs(sum - cell.Num) > 0.005)
                    Add(map, sd, cell, K4, "합계 자리인데 수식이 아니라 손으로 적은 숫자예요. 바로 위 " + n + "칸의 합은 " + sum.ToString("#,##0.####", CultureInfo.InvariantCulture) + "인데 이 칸은 " + cell.Num.ToString("#,##0.####", CultureInfo.InvariantCulture) + "이에요", 1);
            }
        }
        static string Describe(List<string> l)
        {
            return l.Count <= 4 ? string.Join(", ", l.ToArray()) : string.Join(", ", l.Take(4).ToArray()) + " 외 " + (l.Count - 4) + "칸";
        }

        static void CheckTextNumbers(SheetData sd, Dictionary<string, Issue> map)
        {
            HashSet<int> ex = Excluded(sd);
            foreach (var g in sd.Cells.Values.GroupBy(c => c.Col))
            {
                if (ex.Contains(g.Key)) continue;
                int nums = g.Count(c => c.IsNum && !c.IsFormula);
                List<Cell> txt = g.Where(IsTextNumber).ToList();
                if (nums < 1 || nums < txt.Count) continue; // 열 전체가 글자로 된 번호·코드면 건드리지 않아요
                foreach (Cell c in txt)
                    Add(map, sd, c, K2, "숫자처럼 보이지만 글자로 저장돼 있어 합계에서 빠져요 (값: '" + c.Text.Trim() + "')", 1);
            }
        }

        static int Decimals(Cell c)
        {
            if (c.V == null || c.V.IndexOfAny(new char[] { 'E', 'e' }) >= 0) return -1;
            int i = c.V.IndexOf('.');
            int d = i < 0 ? 0 : c.V.Length - i - 1;
            return d > 10 ? -1 : d;
        }

        static void CheckOutliers(SheetData sd, Dictionary<string, Issue> map)
        {
            HashSet<int> ex = Excluded(sd);
            foreach (var g in sd.Cells.Values.GroupBy(c => c.Col))
            {
                if (ex.Contains(g.Key)) continue;
                List<Cell> vals = g.Where(c => c.IsNum && !c.IsFormula).ToList();
                if (vals.Count < 4) continue;
                List<double> abs = vals.Where(c => c.Num != 0).Select(c => Math.Abs(c.Num)).OrderBy(x => x).ToList();
                if (abs.Count >= 4)
                {
                    double med = abs.Count % 2 == 1 ? abs[abs.Count / 2] : (abs[abs.Count / 2 - 1] + abs[abs.Count / 2]) / 2;
                    foreach (Cell c in vals)
                    {
                        if (c.Num == 0) continue;
                        double ratio = Math.Abs(c.Num) / med;
                        string medS = med.ToString("#,##0.####", CultureInfo.InvariantCulture);
                        if (ratio >= 1000) Add(map, sd, c, K3, "같은 열 다른 칸(보통 약 " + medS + ")보다 약 " + ratio.ToString("#,##0", CultureInfo.InvariantCulture) + "배 커요 — 단위 실수 후보", 2);
                        else if (ratio <= 0.001) Add(map, sd, c, K3, "같은 열 다른 칸(보통 약 " + medS + ")보다 약 " + (1 / ratio).ToString("#,##0", CultureInfo.InvariantCulture) + "배 작아요 — 단위 실수 후보", 2);
                    }
                }
                List<KeyValuePair<Cell, int>> dec = vals.Select(c => new KeyValuePair<Cell, int>(c, Decimals(c))).Where(kv => kv.Value >= 0).ToList();
                if (dec.Count >= 5)
                {
                    var mode = dec.GroupBy(kv => kv.Value).OrderByDescending(x => x.Count()).First();
                    if (mode.Count() >= dec.Count * 0.7)
                        foreach (var kv in dec)
                            if (kv.Value >= mode.Key + 2)
                                Add(map, sd, kv.Key, K3, "같은 열은 소수 " + mode.Key + "자리인데 이 칸은 " + kv.Value + "자리예요 — 단위·자릿수 실수 후보", 2);
                }
            }
        }

        public static string OutPathFor(string input)
        {
            string name = Path.GetFileNameWithoutExtension(input) + "_검사본";
            string dir = Path.GetDirectoryName(Path.GetFullPath(input));
            for (int pass = 0; pass < 2; pass++)
            {
                try
                {
                    if (pass == 1)
                    {
                        dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "합계검산기_검사본");
                        Directory.CreateDirectory(dir);
                    }
                    string p = Path.Combine(dir, name + ".xlsx"); int n = 2;
                    while (File.Exists(p)) p = Path.Combine(dir, name + "_" + (n++) + ".xlsx");
                    using (File.Create(p)) { }
                    return p;
                }
                catch { }
            }
            throw new IOException("검사본을 저장할 곳이 없어요.");
        }

        static XElement Str(string r, string text, int style)
        {
            XElement c = new XElement(NS + "c", new XAttribute("r", r), new XAttribute("t", "inlineStr"));
            if (style > 0) c.SetAttributeValue("s", style);
            XElement t = new XElement(NS + "t", text ?? "");
            t.SetAttributeValue(XNamespace.Xml + "space", "preserve");
            c.Add(new XElement(NS + "is", t));
            return c;
        }

        static byte[] Bytes(XDocument d)
        {
            using (MemoryStream ms = new MemoryStream())
            {
                using (var w = new System.Xml.XmlTextWriter(ms, new UTF8Encoding(false))) { d.Save(w); }
                return ms.ToArray();
            }
        }

        static string TextOf(Cell c) { return c == null ? "" : ((c.IsText ? c.Text : c.V) ?? "").Trim(); }

        // 우리가 만든 '검사결과' 시트인지 (2번째 줄 H칸이 '무시…')
        static bool IsResultSheet(SheetData sd)
        {
            if (sd.Name == null || !sd.Name.StartsWith("검사결과")) return false;
            return TextOf(sd.Get(2, 8)).StartsWith("무시");
        }

        static bool IsMark(string s)
        {
            if (s.Length == 0) return false;
            string l = s.ToLowerInvariant();
            return !(l == "x" || l == "0" || l == "-" || l == "아니" || l == "아니오" || l == "no" || l == "n");
        }

        // 검사결과 시트의 '무시' 칸에 표시된 줄 → 기억할 목록 (해시는 이 파일의 그 칸 지금 내용으로)
        static void Harvest(SheetData rs, List<SheetData> sheets, string fileKey, Dictionary<string, string[]> add)
        {
            int maxRow = rs.Cells.Values.Select(c => c.Row).DefaultIfEmpty(0).Max();
            for (int r = 3; r <= maxRow; r++)
            {
                if (!IsMark(TextOf(rs.Get(r, 8)))) continue;
                string sheet = TextOf(rs.Get(r, 2)), cref = TextOf(rs.Get(r, 3)), kind = TextOf(rs.Get(r, 4));
                if (sheet.Length == 0 || !RefRx.IsMatch(cref)) continue;
                SheetData sd = sheets.FirstOrDefault(s => s.Name == sheet); if (sd == null) continue;
                Match m = RefRx.Match(cref);
                Cell c = sd.Get(int.Parse(m.Groups[2].Value), ColNum(m.Groups[1].Value));
                add[Memory.EntryKey(sheet, cref, kind)] = new string[] { sheet, cref, kind, Memory.HashOf(fileKey, sheet, cref, c) };
            }
        }

        public static Report Run(string input)
        {
            Report rep = new Report(); rep.Input = input;
            try
            {
                using (FileStream fs = new FileStream(input, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (ZipArchive z = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    XDocument rels0 = ReadXml(z, "_rels/.rels");
                    string wbPath = "xl/workbook.xml";
                    if (rels0 != null)
                        foreach (XElement r in rels0.Root.Elements(PNS + "Relationship"))
                            if (((string)r.Attribute("Type") ?? "").EndsWith("/officeDocument")) wbPath = Resolve("", (string)r.Attribute("Target"));
                    XDocument wb = ReadXml(z, wbPath);
                    if (wb == null) { rep.Error = "엑셀 통합 문서(.xlsx)가 아니에요.\r\n엑셀에서 '다른 이름으로 저장 → Excel 통합 문서(.xlsx)'로 저장한 뒤 다시 놓아 주세요."; return rep; }
                    string relPath = DirOf(wbPath) + (DirOf(wbPath).Length > 0 ? "/" : "") + "_rels/" + NameOf(wbPath) + ".rels";
                    XDocument rels = ReadXml(z, relPath);
                    if (rels == null) { rep.Error = "이 파일의 내용을 읽지 못했어요.\r\n엑셀에서 열어 '다른 이름으로 저장 → .xlsx'로 새로 저장한 뒤 다시 놓아 주세요."; return rep; }
                    Dictionary<string, string> relTarget = new Dictionary<string, string>();
                    string sstPath = null;
                    foreach (XElement r in rels.Root.Elements(PNS + "Relationship"))
                    {
                        string type = (string)r.Attribute("Type") ?? "";
                        string tp = Resolve(DirOf(wbPath), (string)r.Attribute("Target"));
                        relTarget[(string)r.Attribute("Id")] = type.EndsWith("/worksheet") ? tp : null;
                        if (type.EndsWith("/sharedStrings")) sstPath = tp;
                    }
                    List<string> sst = ReadShared(z, sstPath);
                    List<SheetData> sheets = new List<SheetData>();
                    List<SheetData> resultSheets = new List<SheetData>();
                    XElement sheetsEl = wb.Root.Element(NS + "sheets");
                    foreach (XElement s in sheetsEl.Elements(NS + "sheet"))
                    {
                        string rid = (string)s.Attribute(RNS + "id"); string tp;
                        if (rid == null || !relTarget.TryGetValue(rid, out tp) || tp == null) continue;
                        XDocument doc = ReadXml(z, tp);
                        if (doc == null) continue;
                        SheetData sd = new SheetData(); sd.Name = (string)s.Attribute("name"); sd.Path = tp; sd.Doc = doc;
                        LoadSheet(sd, sst);
                        if (IsResultSheet(sd)) resultSheets.Add(sd); else sheets.Add(sd);
                    }
                    rep.Sheets = sheets.Count;
                    Dictionary<string, Issue> map = new Dictionary<string, Issue>();
                    foreach (SheetData sd in sheets) { CheckSums(sd, map); CheckHand(sd, map); CheckTextNumbers(sd, map); CheckOutliers(sd, map); }
                    // '정상' 기억: 검사본의 '무시' 칸(O)을 기억에 넣고, 기억된 칸은 결과에서 뺌 (칸 내용이 바뀌었으면 다시 보여 줌)
                    rep.FileKey = Memory.KeyOf(input);
                    if (resultSheets.Count > 0)
                    {
                        Dictionary<string, string[]> add = new Dictionary<string, string[]>();
                        foreach (SheetData rs in resultSheets) Harvest(rs, sheets, rep.FileKey, add);
                        if (Memory.Merge(rep.FileKey, add)) rep.Learned = add.Count; else rep.MemoryFailed = true;
                    }
                    Dictionary<string, string> mem = Memory.Load(rep.FileKey);
                    if (mem == null) rep.MemoryFailed = true;
                    else if (mem.Count > 0)
                        foreach (string key in map.Keys.ToList())
                        {
                            Issue iss = map[key]; string h;
                            if (mem.TryGetValue(Memory.EntryKey(iss.Sheet, iss.Ref, iss.Kind), out h) && h == Memory.HashOf(rep.FileKey, iss.Sheet, iss.Ref, iss.Cell))
                            { map.Remove(key); rep.Ignored++; }
                        }
                    // 시트 순서 → 행 → 열 순으로 정렬
                    Dictionary<SheetData, int> order = new Dictionary<SheetData, int>();
                    for (int i = 0; i < sheets.Count; i++) order[sheets[i]] = i;
                    rep.Issues = map.Values.OrderBy(i => order[i.SD]).ThenBy(i => i.Cell.Row).ThenBy(i => i.Cell.Col).ToList();

                    rep.Output = OutPathFor(input);
                    Write(z, rep, wbPath, relPath, wb, rels, sheets);
                }
            }
            catch (InvalidDataException) { rep.Error = "이 파일은 .xlsx 형식이 아니거나 깨져 있어요.\r\n엑셀에서 파일을 열고 '다른 이름으로 저장 → Excel 통합 문서(.xlsx)'로 저장한 뒤 그 파일을 다시 놓아 주세요."; }
            catch (FileNotFoundException) { rep.Error = "파일을 찾지 못했어요.\r\n파일이 옮겨졌거나 지워졌는지 보고, [파일 고르기]로 다시 골라 주세요."; }
            catch (DirectoryNotFoundException) { rep.Error = "파일이 있는 폴더를 찾지 못했어요.\r\n[파일 고르기]로 다시 골라 주세요."; }
            catch (UnauthorizedAccessException) { rep.Error = "이 파일을 읽거나 저장할 권한이 없어요.\r\n파일을 바탕화면 같은 곳에 복사한 뒤, 그 복사본을 다시 놓아 주세요."; }
            catch (IOException) { rep.Error = "파일이 다른 프로그램에서 열려 있어요.\r\n엑셀에서 파일을 닫고 다시 놓아 주세요."; }
            catch (Exception ex) { rep.Error = "검사하지 못했어요.\r\n파일을 다른 곳에 복사한 뒤 그 복사본을 다시 놓아 보세요. (자세히: " + ex.Message + ")"; }
            return rep;
        }

        // .xlsx가 아닌 파일이면 '다른 이름으로 저장 → .xlsx' 안내 글을, 맞으면 null
        public static string ExtMessage(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext == ".xlsx") return null;
            string how = "엑셀에서 열고 '다른 이름으로 저장 → Excel 통합 문서(.xlsx)'로 저장한 뒤 그 파일을 다시 놓아 주세요.";
            if (ext == ".xls") return "옛날 엑셀 형식(.xls)이에요.\r\n" + how;
            if (ext == ".cell" || ext == ".hcdt") return "한셀 파일(" + ext + ")이에요.\r\n한셀에서 열고 '다른 이름으로 저장'의 파일 형식을 'Excel(*.xlsx)'로 골라 저장한 뒤 그 파일을 다시 놓아 주세요.";
            if (ext == ".xlsm" || ext == ".xlsb" || ext == ".csv" || ext == ".ods") return "'" + ext + "' 형식이에요.\r\n" + how;
            return "엑셀 파일이 아니에요 (" + Path.GetFileName(path) + ").\r\n엑셀 파일을 놓거나, 엑셀·한셀에서 '다른 이름으로 저장 → .xlsx'로 저장한 뒤 놓아 주세요.";
        }

        public static string IgnoredNote(Report rep)
        {
            return "정상으로 표시해 둔 칸 " + rep.Ignored + "개는 뺐어요";
        }

        public static string Summary(Report rep)
        {
            if (rep.Issues.Count == 0) return "확인할 칸이 없어요 ✓ (시트 " + rep.Sheets + "개 검사)";
            int red = rep.Issues.Count(i => i.Level == 1), yel = rep.Issues.Count - red;
            List<string> parts = new List<string>();
            foreach (string k in Kinds) { int n = rep.Issues.Count(i => i.Kind.Contains(k)); if (n > 0) parts.Add(k + " " + n); }
            return "확인할 칸 " + rep.Issues.Count + "개 (빨강 " + red + " · 노랑 " + yel + ") — " + string.Join(" · ", parts.ToArray());
        }

        static void Write(ZipArchive z, Report rep, string wbPath, string relPath, XDocument wb, XDocument rels, List<SheetData> sheets)
        {
            Dictionary<string, byte[]> repl = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            // 1) 노란색 서식
            string stylesPath = null;
            foreach (XElement r in rels.Root.Elements(PNS + "Relationship"))
                if (((string)r.Attribute("Type") ?? "").EndsWith("/styles")) stylesPath = Resolve(DirOf(wbPath), (string)r.Attribute("Target"));
            XDocument st = stylesPath == null ? null : ReadXml(z, stylesPath);
            Dictionary<int, int> yellow = new Dictionary<int, int>();
            if (st != null && rep.Issues.Count > 0)
            {
                XElement fills = st.Root.Element(NS + "fills");
                XElement xfsEl = st.Root.Element(NS + "cellXfs");
                if (fills != null && xfsEl != null)
                {
                    int fillId = fills.Elements(NS + "fill").Count(); // fillId=빨강, fillId+1=노랑
                    foreach (string rgb in new string[] { "FFFF7C80", "FFFFFF00" })
                        fills.Add(new XElement(NS + "fill", new XElement(NS + "patternFill", new XAttribute("patternType", "solid"),
                            new XElement(NS + "fgColor", new XAttribute("rgb", rgb)), new XElement(NS + "bgColor", new XAttribute("indexed", "64")))));
                    fills.SetAttributeValue("count", fillId + 2);
                    List<XElement> xfs = xfsEl.Elements(NS + "xf").ToList();
                    foreach (Issue i in rep.Issues)
                    {
                        int old = 0; string sa = (string)i.Cell.El.Attribute("s");
                        if (sa != null) int.TryParse(sa, out old);
                        int key = old * 2 + (i.Level == 1 ? 0 : 1);
                        if (!yellow.ContainsKey(key))
                        {
                            XElement clone = new XElement(old < xfs.Count ? xfs[old] : xfs[0]);
                            clone.SetAttributeValue("fillId", i.Level == 1 ? fillId : fillId + 1);
                            clone.SetAttributeValue("applyFill", "1");
                            xfsEl.Add(clone);
                            yellow[key] = xfsEl.Elements(NS + "xf").Count() - 1;
                        }
                        i.Cell.El.SetAttributeValue("s", yellow[key]);
                    }
                    xfsEl.SetAttributeValue("count", xfsEl.Elements(NS + "xf").Count());
                    repl[stylesPath] = Bytes(st);
                    foreach (SheetData sd in sheets.Where(s => rep.Issues.Any(i => i.SD == s))) repl[sd.Path] = Bytes(sd.Doc);
                }
            }
            // 2) 검사결과 시트
            string shName = "검사결과"; int k = 2;
            while (sheets.Any(s => s.Name == shName) || wb.Root.Element(NS + "sheets").Elements(NS + "sheet").Any(s => (string)s.Attribute("name") == shName)) shName = "검사결과" + (k++);
            XElement data = new XElement(NS + "sheetData");
            int row = 1;
            string summary = Summary(rep) + (rep.Issues.Count == 0 ? " (원본은 그대로예요)" : " — 빨강=거의 확실 · 노랑=확인 권장 (원본은 그대로예요)")
                + (rep.Ignored > 0 ? " · " + IgnoredNote(rep) : "") + " · 정상인 칸은 H열 '무시'에 O를 적고 저장해서 이 파일을 다시 놓으면 다음부터 안 나와요";
            data.Add(new XElement(NS + "row", new XAttribute("r", row), Str("A" + row, summary, 0)));
            row++;
            data.Add(new XElement(NS + "row", new XAttribute("r", row), Str("A" + row, "번호", 0), Str("B" + row, "시트", 0), Str("C" + row, "칸 (누르면 이동)", 0), Str("D" + row, "종류", 0), Str("E" + row, "단계", 0), Str("F" + row, "왜", 0), Str("G" + row, "칸 안의 값", 0), Str("H" + row, "무시 (정상이면 O)", 0)));
            int n = 1;
            XElement links = new XElement(NS + "hyperlinks");
            foreach (Issue i in rep.Issues)
            {
                row++;
                XElement num = new XElement(NS + "c", new XAttribute("r", "A" + row), new XElement(NS + "v", n));
                data.Add(new XElement(NS + "row", new XAttribute("r", row), num, Str("B" + row, i.Sheet, 0), Str("C" + row, i.Ref, 0), Str("D" + row, i.Kind, 0),
                    Str("E" + row, i.Level == 1 ? "빨강(거의 확실)" : "노랑(확인 권장)", 0), Str("F" + row, i.Reason, 0), Str("G" + row, i.Value, 0)));
                links.Add(new XElement(NS + "hyperlink", new XAttribute("ref", "C" + row), new XAttribute("location", "'" + i.Sheet.Replace("'", "''") + "'!" + i.Ref), new XAttribute("display", i.Ref)));
                n++;
            }
            XDocument sh = new XDocument(new XDeclaration("1.0", "UTF-8", "yes"),
                new XElement(NS + "worksheet",
                    new XElement(NS + "cols",
                        new XElement(NS + "col", new XAttribute("min", 1), new XAttribute("max", 1), new XAttribute("width", 8), new XAttribute("customWidth", 1)),
                        new XElement(NS + "col", new XAttribute("min", 2), new XAttribute("max", 2), new XAttribute("width", 16), new XAttribute("customWidth", 1)),
                        new XElement(NS + "col", new XAttribute("min", 3), new XAttribute("max", 3), new XAttribute("width", 16), new XAttribute("customWidth", 1)),
                        new XElement(NS + "col", new XAttribute("min", 4), new XAttribute("max", 4), new XAttribute("width", 20), new XAttribute("customWidth", 1)),
                        new XElement(NS + "col", new XAttribute("min", 5), new XAttribute("max", 5), new XAttribute("width", 16), new XAttribute("customWidth", 1)),
                        new XElement(NS + "col", new XAttribute("min", 6), new XAttribute("max", 6), new XAttribute("width", 90), new XAttribute("customWidth", 1)),
                        new XElement(NS + "col", new XAttribute("min", 7), new XAttribute("max", 7), new XAttribute("width", 18), new XAttribute("customWidth", 1)),
                        new XElement(NS + "col", new XAttribute("min", 8), new XAttribute("max", 8), new XAttribute("width", 20), new XAttribute("customWidth", 1))),
                    data));
            if (links.HasElements) sh.Root.Add(links);
            string shPath = DirOf(wbPath) + (DirOf(wbPath).Length > 0 ? "/" : "") + "worksheets/sheetCheck.xml";
            repl[shPath] = Bytes(sh);
            // 3) 통합 문서·연결·콘텐츠 형식에 새 시트 등록
            XElement sheetsEl = wb.Root.Element(NS + "sheets");
            int maxId = sheetsEl.Elements(NS + "sheet").Select(s => { int v; return int.TryParse((string)s.Attribute("sheetId"), out v) ? v : 0; }).DefaultIfEmpty(0).Max();
            sheetsEl.Add(new XElement(NS + "sheet", new XAttribute("name", shName), new XAttribute("sheetId", maxId + 1), new XAttribute(RNS + "id", "rIdCheck1")));
            repl[wbPath] = Bytes(wb);
            rels.Root.Add(new XElement(PNS + "Relationship", new XAttribute("Id", "rIdCheck1"),
                new XAttribute("Type", "http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"),
                new XAttribute("Target", "worksheets/sheetCheck.xml")));
            repl[relPath] = Bytes(rels);
            XDocument ct = ReadXml(z, "[Content_Types].xml");
            ct.Root.Add(new XElement(CNS + "Override", new XAttribute("PartName", "/" + shPath),
                new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml")));
            repl["[Content_Types].xml"] = Bytes(ct);
            // 4) 새 파일에 쓰기 (원본은 읽기만)
            using (FileStream os = new FileStream(rep.Output, FileMode.Create, FileAccess.Write))
            using (ZipArchive oz = new ZipArchive(os, ZipArchiveMode.Create))
            {
                foreach (ZipArchiveEntry e in z.Entries)
                {
                    if (e.FullName.EndsWith("/") ) continue;
                    ZipArchiveEntry ne = oz.CreateEntry(e.FullName, CompressionLevel.Optimal);
                    using (Stream ws = ne.Open())
                    {
                        byte[] b;
                        if (repl.TryGetValue(e.FullName, out b)) { ws.Write(b, 0, b.Length); repl.Remove(e.FullName); }
                        else using (Stream rs = e.Open()) rs.CopyTo(ws);
                    }
                }
                foreach (KeyValuePair<string, byte[]> kv in repl)
                {
                    ZipArchiveEntry ne = oz.CreateEntry(kv.Key, CompressionLevel.Optimal);
                    using (Stream ws = ne.Open()) ws.Write(kv.Value, 0, kv.Value.Length);
                }
            }
        }
    }
}
