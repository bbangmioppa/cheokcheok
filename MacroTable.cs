// 12/7 ⑪ 매크로 변수·반복 목록: 엑셀(.xlsx)·CSV·표(탭으로 나뉜 글)를 한 줄씩 읽어 매크로 '글자 입력'에 넣어요.
// 읽기만 해요(원본 파일은 열어서 읽기만 하고 쓰지 않아요). 외부 라이브러리 없이 .NET 안의 zip + xml 만 써요.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;

namespace CheokCheok
{
    internal sealed class MacroTable
    {
        internal const int MaxRows = 20000, MaxCols = 100, MaxCell = 1000;
        internal List<string> Columns = new List<string>();    // 열 이름(첫 줄이 이름이면 그 글, 아니면 A·B·C…)
        internal List<string[]> Rows = new List<string[]>();   // 값 줄(이름 줄은 빠짐)
        internal int FirstDataLine = 1;                         // 파일에서 첫 값 줄의 번호(안내 글에 써요)

        internal static string ColName(int index)   // 0 → A, 25 → Z, 26 → AA
        {
            string s = "";
            index++;
            while (index > 0) { int r = (index - 1) % 26; s = (char)('A' + r) + s; index = (index - 1) / 26; }
            return s;
        }
        internal static int ColIndex(string letters)
        {
            int n = 0;
            foreach (char c in letters.ToUpperInvariant()) { if (c < 'A' || c > 'Z') return -1; n = n * 26 + (c - 'A' + 1); }
            return n - 1;
        }

        // 파일 하나를 읽어 표로 만들어요. 안 되면 null + 쉬운 까닭.
        internal static MacroTable Read(string path, string sheet, bool firstRowIsNames, out string error)
        {
            error = null;
            if (string.IsNullOrWhiteSpace(path)) { error = "목록 파일을 먼저 골라 주세요."; return null; }
            if (!File.Exists(path)) { error = "목록 파일을 찾을 수 없어요: " + Path.GetFileName(path); return null; }
            List<string[]> grid;
            try
            {
                string ext = Path.GetExtension(path).ToLowerInvariant();
                if (ext == ".xlsx" || ext == ".xlsm") grid = XlsxReader.ReadSheet(path, sheet, out error);
                else if (ext == ".xls") { error = "예전 엑셀(.xls)은 못 읽어요. 엑셀에서 '다른 이름으로 저장'으로 .xlsx 나 .csv 로 저장해 주세요."; return null; }
                else grid = CsvReader.ReadFile(path);
            }
            catch (IOException e) { error = "목록 파일을 읽을 수 없어요(다른 곳에서 쓰는 중일 수 있어요): " + e.Message; return null; }
            catch (UnauthorizedAccessException) { error = "목록 파일을 읽을 권한이 없어요."; return null; }
            catch (Exception e) { error = "목록 파일이 올바른 모양이 아니에요: " + e.Message; return null; }
            if (grid == null) return null;
            return FromGrid(grid, firstRowIsNames, out error);
        }

        internal static MacroTable FromGrid(List<string[]> grid, bool firstRowIsNames, out string error)
        {
            error = null;
            int lastUsed = grid.Count - 1;
            while (lastUsed >= 0 && IsBlank(grid[lastUsed])) lastUsed--;   // 맨 아래 빈 줄은 줄 수에 안 셈
            if (lastUsed < 0) { error = "목록에 값이 하나도 없어요."; return null; }
            var t = new MacroTable();
            int width = 0;
            for (int i = 0; i <= lastUsed; i++) width = Math.Max(width, grid[i].Length);
            width = Math.Min(width, MaxCols);
            int start = 0;
            if (firstRowIsNames)
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                string[] head = grid[0];
                for (int c = 0; c < width; c++)
                {
                    string name = c < head.Length ? (head[c] ?? "").Trim() : "";
                    if (name.Length > 40) name = name.Substring(0, 40);
                    name = name.Replace("{", "").Replace("}", "");
                    if (name.Length == 0) name = ColName(c);
                    string unique = name; int k = 2;
                    while (!seen.Add(unique)) unique = name + "_" + (k++);
                    t.Columns.Add(unique);
                }
                start = 1;
            }
            else for (int c = 0; c < width; c++) t.Columns.Add(ColName(c));
            t.FirstDataLine = start + 1;
            for (int r = start; r <= lastUsed && t.Rows.Count < MaxRows; r++)
            {
                string[] src = grid[r];
                string[] row = new string[width];
                for (int c = 0; c < width; c++) row[c] = c < src.Length ? (src[c] ?? "") : "";
                t.Rows.Add(row);
            }
            if (t.Rows.Count == 0) { error = "이름 줄 밑에 값 줄이 없어요."; return null; }
            return t;
        }

        static bool IsBlank(string[] row)
        {
            foreach (string s in row) if (!string.IsNullOrWhiteSpace(s)) return false;
            return true;
        }

        internal bool IsEmptyRow(int row)
        {
            if (row < 0 || row >= Rows.Count) return true;   // 고침1: 범위 밖은 빈 줄로
            return IsBlank(Rows[row]);
        }

        // 이 줄에서 쓸 수 없는 값이 있으면 까닭(없으면 null): 엑셀 오류 글(#N/A 등)·너무 긴 값
        internal string BadValue(int row, ICollection<int> usedColumns)
        {
            if (row < 0 || row >= Rows.Count) return null;   // 고침1: 범위 밖이면 문제 없음으로(예외 X)
            string[] r = Rows[row];
            foreach (int c in usedColumns)
            {
                if (c < 0 || c >= r.Length) continue;
                string v = r[c] ?? "";
                if (v.Length > MaxCell) return Columns[c] + " 칸이 너무 길어요(" + MaxCell + "자까지)";
                if (v.Length > 1 && v[0] == '#' && ErrorWords.Contains(v.Trim().ToUpperInvariant())) return Columns[c] + " 칸이 엑셀 오류(" + v.Trim() + ")예요";
            }
            return null;
        }
        static readonly HashSet<string> ErrorWords = new HashSet<string> { "#N/A", "#REF!", "#DIV/0!", "#VALUE!", "#NAME?", "#NUM!", "#NULL!", "#SPILL!", "#CALC!" };

        // ── 글 속 {열이름} 바꾸기 ──
        static readonly Regex Token = new Regex(@"\{([^{}\r\n]{1,60})\}", RegexOptions.Compiled);

        // 글에 쓰인 {이름} 가운데 이 표에 없는 것들(없으면 빈 목록). {번호}·{줄수}는 늘 있어요.
        internal List<string> UnknownNames(string text)
        {
            var bad = new List<string>();
            if (string.IsNullOrEmpty(text)) return bad;
            string cleaned = text.Replace("{{", "").Replace("}}", "");
            foreach (Match m in Token.Matches(cleaned))
            {
                string name = m.Groups[1].Value.Trim();
                if (Resolve(name) < -1 && !bad.Contains(name)) bad.Add(name);
            }
            return bad;
        }

        // 이름 → 열 번호. -1 = 번호/줄수(특수), 그 밖의 못 찾음 = -2
        internal int Resolve(string name)
        {
            name = (name ?? "").Trim();
            if (name == "번호" || name == "줄수") return -1;
            for (int i = 0; i < Columns.Count; i++) if (string.Equals(Columns[i], name, StringComparison.OrdinalIgnoreCase)) return i;
            int letter = ColIndex(name);
            if (letter >= 0 && letter < Columns.Count && name.Length <= 3) return letter;
            return -2;
        }

        // 쓰인 열 번호들(검사용)
        internal List<int> UsedColumns(IEnumerable<string> texts)
        {
            var used = new List<int>();
            foreach (string text in texts)
            {
                if (string.IsNullOrEmpty(text)) continue;
                foreach (Match m in Token.Matches(text.Replace("{{", "").Replace("}}", "")))
                {
                    int c = Resolve(m.Groups[1].Value);
                    if (c >= 0 && !used.Contains(c)) used.Add(c);
                }
            }
            return used;
        }

        // {열이름} → 그 줄의 값. 못 찾는 이름은 그대로 둬요(시작 전에 UnknownNames 로 막아요). {{ }} 는 { } 글자 그대로.
        internal string Apply(string text, int row, int shownNumber)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('{') < 0 && text.IndexOf('}') < 0) return text;
            if (row < 0 || row >= Rows.Count) return text;   // 고침1: 범위 밖이면 원문 그대로
            string work = text.Replace("{{", "\u0001").Replace("}}", "\u0002");
            work = Token.Replace(work, delegate(Match m)
            {
                int c = Resolve(m.Groups[1].Value);
                if (c == -1) return m.Groups[1].Value.Trim() == "번호" ? shownNumber.ToString(CultureInfo.InvariantCulture) : Rows.Count.ToString(CultureInfo.InvariantCulture);
                if (c < 0) return m.Value;
                string[] r = Rows[row];
                return c < r.Length ? CleanValue(r[c]) : "";
            });
            return work.Replace("\u0001", "{").Replace("\u0002", "}");
        }

        // 값 앞뒤 빈칸과 보이지 않는 제어 문자를 빼요(줄바꿈은 남겨 두어 여러 줄 칸도 그대로 들어가요)
        internal static string CleanValue(string v)
        {
            if (string.IsNullOrEmpty(v)) return "";
            var sb = new StringBuilder(v.Length);
            foreach (char ch in v.Trim())
                if (ch >= ' ' || ch == '\n' || ch == '\r' || ch == '\t') sb.Append(ch);
            return sb.ToString();
        }

        // 설정 창 미리보기용: 앞 몇 줄을 한 줄 글로
        internal string Preview(int rows)
        {
            var sb = new StringBuilder();
            sb.Append("열: ").Append(string.Join(" · ", Columns.Take(12).Select(c => "{" + c + "}").ToArray()));
            if (Columns.Count > 12) sb.Append(" …");
            for (int r = 0; r < Math.Min(rows, Rows.Count); r++)
                sb.Append("\n").Append(r + 1).Append("번째: ").Append(string.Join(" | ", Rows[r].Take(6).Select(v => Shorten(v)).ToArray()));
            sb.Append("\n모두 ").Append(Rows.Count).Append("줄");
            return sb.ToString();
        }
        static string Shorten(string s) { s = (s ?? "").Replace("\r", " ").Replace("\n", " "); return s.Length > 14 ? s.Substring(0, 14) + "…" : s; }
    }

    // ─────────── CSV · 탭 글 ───────────
    internal static class CsvReader
    {
        internal static List<string[]> ReadFile(string path)
        {
            byte[] bytes;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (fs.Length > 50L * 1024 * 1024) throw new InvalidDataException("파일이 너무 커요(50MB 넘음).");
                bytes = new byte[fs.Length];
                int got = 0;
                while (got < bytes.Length) { int n = fs.Read(bytes, got, bytes.Length - got); if (n <= 0) break; got += n; }
            }
            return Parse(Decode(bytes));
        }

        // 글자 모양: BOM 이 있으면 그대로, 없으면 UTF-8 로 먼저 읽어 보고 깨지면 한국어 엑셀 CSV(CP949)로
        internal static string Decode(byte[] b)
        {
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) return new UTF8Encoding(false).GetString(b, 3, b.Length - 3);
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) return Encoding.Unicode.GetString(b, 2, b.Length - 2);
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) return Encoding.BigEndianUnicode.GetString(b, 2, b.Length - 2);
            try { return new UTF8Encoding(false, true).GetString(b); }
            catch (DecoderFallbackException)
            {
                try { return Encoding.GetEncoding(949).GetString(b); }
                catch { return Encoding.Default.GetString(b); }
            }
        }

        internal static char Guess(string text)
        {
            // 따옴표 밖 첫 줄에서 가장 많이 나온 구분 글자
            int[] counts = new int[4]; char[] cand = { ',', '\t', ';', '|' };
            bool q = false;
            foreach (char c in text)
            {
                if (c == '"') q = !q;
                else if (!q && (c == '\n' || c == '\r')) break;
                else if (!q) for (int i = 0; i < cand.Length; i++) if (c == cand[i]) counts[i]++;
            }
            int best = 0;
            for (int i = 1; i < counts.Length; i++) if (counts[i] > counts[best]) best = i;
            return counts[best] == 0 ? ',' : cand[best];
        }

        internal static List<string[]> Parse(string text)
        {
            var rows = new List<string[]>();
            char sep = Guess(text);
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false, any = false;
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i += 2; continue; }
                        quoted = false; i++; continue;
                    }
                    cell.Append(c); i++; continue;
                }
                if (c == '"' && cell.Length == 0) { quoted = true; any = true; i++; continue; }
                if (c == sep) { row.Add(cell.ToString()); cell.Length = 0; any = true; i++; continue; }
                if (c == '\r' || c == '\n')
                {
                    if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                    i++;
                    if (any || cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row.ToArray()); }
                    else rows.Add(new string[0]);   // 완전히 빈 줄도 한 줄로 셈(줄 번호가 엑셀과 같게)
                    row.Clear(); cell.Length = 0; any = false;
                    if (rows.Count > MacroTable.MaxRows + 5) break;
                    continue;
                }
                cell.Append(c); i++;
            }
            if (any || cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row.ToArray()); }
            return rows;
        }
    }

    // ─────────── 엑셀(.xlsx) — zip + xml 만 써서 첫 시트(또는 이름 고른 시트)를 읽어요 ───────────
    internal static class XlsxReader
    {
        static string LocalAttr(XmlReader r, string name) { return r.GetAttribute(name); }

        internal static List<string[]> ReadSheet(string path, string sheetName, out string error)
        {
            error = null;
            using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))   // 엑셀에서 열어 둔 채여도 읽기만 해요
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                ZipArchiveEntry wb = Entry(zip, "xl/workbook.xml");
                if (wb == null) { error = "엑셀 파일 모양이 아니에요(workbook 없음)."; return null; }
                string relId = null; var names = new List<string>();
                using (var s = wb.Open())
                using (var r = XmlReader.Create(s, Settings()))
                {
                    while (r.Read())
                    {
                        if (r.NodeType != XmlNodeType.Element || r.LocalName != "sheet") continue;
                        string name = r.GetAttribute("name") ?? "";
                        string id = r.GetAttribute("id", "http://schemas.openxmlformats.org/officeDocument/2006/relationships");
                        names.Add(name);
                        if (relId == null && (string.IsNullOrWhiteSpace(sheetName) || string.Equals(name, sheetName.Trim(), StringComparison.OrdinalIgnoreCase))) relId = id;
                    }
                }
                if (relId == null)
                {
                    error = names.Count == 0 ? "엑셀 파일에 시트가 없어요." : "‘" + sheetName + "’ 시트를 찾을 수 없어요. 있는 시트: " + string.Join(", ", names.ToArray());
                    return null;
                }
                string target = null;
                ZipArchiveEntry rels = Entry(zip, "xl/_rels/workbook.xml.rels");
                if (rels != null)
                    using (var s = rels.Open())
                    using (var r = XmlReader.Create(s, Settings()))
                        while (r.Read())
                            if (r.NodeType == XmlNodeType.Element && r.LocalName == "Relationship" && r.GetAttribute("Id") == relId) { target = r.GetAttribute("Target"); break; }
                if (target == null) { error = "시트 위치를 찾을 수 없어요."; return null; }
                target = target.TrimStart('/');
                string sheetPath = target.StartsWith("xl/", StringComparison.OrdinalIgnoreCase) ? target : "xl/" + target;
                ZipArchiveEntry sheetEntry = Entry(zip, sheetPath);
                if (sheetEntry == null) { error = "시트 파일을 찾을 수 없어요."; return null; }

                List<string> shared = ReadShared(zip);
                bool[] dateStyle = ReadDateStyles(zip);
                return ReadCells(sheetEntry, shared, dateStyle);
            }
        }

        // 시트 이름 목록(설정 창에서 고를 때)
        internal static List<string> SheetNames(string path)
        {
            var names = new List<string>();
            try
            {
                using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read))
                {
                    ZipArchiveEntry wb = Entry(zip, "xl/workbook.xml");
                    if (wb == null) return names;
                    using (var s = wb.Open())
                    using (var r = XmlReader.Create(s, Settings()))
                        while (r.Read()) if (r.NodeType == XmlNodeType.Element && r.LocalName == "sheet") names.Add(r.GetAttribute("name") ?? "");
                }
            }
            catch { }
            return names;
        }

        static XmlReaderSettings Settings() { return new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreWhitespace = false }; }

        static ZipArchiveEntry Entry(ZipArchive zip, string name)
        {
            foreach (ZipArchiveEntry e in zip.Entries) if (string.Equals(e.FullName, name, StringComparison.OrdinalIgnoreCase)) return e;
            return null;
        }

        static List<string> ReadShared(ZipArchive zip)
        {
            var list = new List<string>();
            ZipArchiveEntry e = Entry(zip, "xl/sharedStrings.xml");
            if (e == null) return list;
            using (var s = e.Open())
            using (var r = XmlReader.Create(s, Settings()))
            {
                StringBuilder cur = null; bool inT = false; int phonetic = 0;
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        if (r.LocalName == "si") { cur = new StringBuilder(); if (r.IsEmptyElement) { list.Add(""); cur = null; } }
                        else if (r.LocalName == "rPh") phonetic++;
                        else if (r.LocalName == "t" && cur != null && phonetic == 0) inT = !r.IsEmptyElement;
                    }
                    else if ((r.NodeType == XmlNodeType.Text || r.NodeType == XmlNodeType.SignificantWhitespace || r.NodeType == XmlNodeType.Whitespace) && inT && cur != null) cur.Append(r.Value);
                    else if (r.NodeType == XmlNodeType.EndElement)
                    {
                        if (r.LocalName == "t") inT = false;
                        else if (r.LocalName == "rPh") phonetic--;
                        else if (r.LocalName == "si" && cur != null) { list.Add(cur.ToString()); cur = null; }
                    }
                }
            }
            return list;
        }

        // 서식 번호별로 '날짜 서식인가'
        static bool[] ReadDateStyles(ZipArchive zip)
        {
            ZipArchiveEntry e = Entry(zip, "xl/styles.xml");
            if (e == null) return new bool[0];
            var custom = new Dictionary<int, string>();
            var xfs = new List<int>();
            using (var s = e.Open())
            using (var r = XmlReader.Create(s, Settings()))
            {
                bool inXfs = false;
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        if (r.LocalName == "numFmt") { int id; if (int.TryParse(r.GetAttribute("numFmtId"), out id)) custom[id] = r.GetAttribute("formatCode") ?? ""; }
                        else if (r.LocalName == "cellXfs") inXfs = true;
                        else if (r.LocalName == "xf" && inXfs) { int id; xfs.Add(int.TryParse(r.GetAttribute("numFmtId"), out id) ? id : 0); }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement && r.LocalName == "cellXfs") inXfs = false;
                }
            }
            var result = new bool[xfs.Count];
            for (int i = 0; i < xfs.Count; i++)
            {
                int id = xfs[i];
                string code;
                if (custom.TryGetValue(id, out code)) result[i] = LooksLikeDate(code);
                else result[i] = (id >= 14 && id <= 22) || (id >= 27 && id <= 36) || (id >= 45 && id <= 47) || (id >= 50 && id <= 58);
            }
            return result;
        }

        static bool LooksLikeDate(string code)
        {
            bool quote = false, bracket = false;
            foreach (char ch in code)
            {
                if (ch == '"') quote = !quote;
                else if (ch == '[') bracket = true;
                else if (ch == ']') bracket = false;
                else if (!quote && !bracket && "ymdhsYMDHS".IndexOf(ch) >= 0) return true;
            }
            return false;
        }

        static List<string[]> ReadCells(ZipArchiveEntry sheet, List<string> shared, bool[] dateStyle)
        {
            var rows = new List<string[]>();
            using (var s = sheet.Open())
            using (var r = XmlReader.Create(s, Settings()))
            {
                int rowNo = 0;
                List<string> cells = null;
                while (r.Read())
                {
                    if (r.NodeType == XmlNodeType.Element && r.LocalName == "row")
                    {
                        int n;
                        rowNo = int.TryParse(r.GetAttribute("r"), out n) ? n : rowNo + 1;
                        if (rowNo > MacroTable.MaxRows + 2) break;
                        while (rows.Count < rowNo - 1) rows.Add(new string[0]);   // 건너뛴 빈 줄
                        cells = new List<string>();
                        if (r.IsEmptyElement) { rows.Add(new string[0]); cells = null; }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement && r.LocalName == "row" && cells != null)
                    {
                        rows.Add(cells.ToArray()); cells = null;
                    }
                    else if (r.NodeType == XmlNodeType.Element && r.LocalName == "c" && cells != null)
                    {
                        string reference = r.GetAttribute("r") ?? "", type = r.GetAttribute("t") ?? "";
                        int style; int.TryParse(r.GetAttribute("s"), out style);
                        int col = cells.Count;
                        if (reference.Length > 0)
                        {
                            int k = 0; while (k < reference.Length && char.IsLetter(reference[k])) k++;
                            int ci = ColIndexSafe(reference.Substring(0, k)); if (ci >= 0) col = ci;
                        }
                        if (col >= MacroTable.MaxCols + 5) { if (!r.IsEmptyElement) r.Skip(); continue; }
                        while (cells.Count < col) cells.Add("");
                        string value = "";
                        if (!r.IsEmptyElement)
                        {
                            int depth = r.Depth; string v = null; var inline = new StringBuilder(); bool hasInline = false;
                            while (r.Read() && r.Depth > depth)
                            {
                                if (r.NodeType != XmlNodeType.Element) continue;
                                if (r.LocalName == "v") v = r.ReadElementContentAsString();
                                else if (r.LocalName == "is") { hasInline = true; inline.Append(ReadInline(r)); }
                                if (r.Depth <= depth) break;
                            }
                            value = CellText(type, v, hasInline ? inline.ToString() : null, style, shared, dateStyle);
                        }
                        if (col < cells.Count) cells[col] = value; else cells.Add(value);
                    }
                }
            }
            return rows;
        }

        static int ColIndexSafe(string letters) { return letters.Length == 0 || letters.Length > 3 ? -1 : MacroTable.ColIndex(letters); }

        static string ReadInline(XmlReader r)
        {
            var sb = new StringBuilder();
            int depth = r.Depth; int phonetic = 0;
            if (r.IsEmptyElement) return "";
            while (r.Read() && r.Depth > depth)
            {
                if (r.NodeType == XmlNodeType.Element && r.LocalName == "rPh") phonetic++;
                else if (r.NodeType == XmlNodeType.EndElement && r.LocalName == "rPh") phonetic--;
                else if (r.NodeType == XmlNodeType.Text && phonetic == 0) sb.Append(r.Value);
            }
            return sb.ToString();
        }

        static string CellText(string type, string v, string inline, int style, List<string> shared, bool[] dateStyle)
        {
            if (inline != null) return inline;
            if (v == null) return "";
            switch (type)
            {
                case "s": { int i; return int.TryParse(v, out i) && i >= 0 && i < shared.Count ? shared[i] : ""; }
                case "str": case "inlineStr": return v;
                case "b": return v == "1" ? "TRUE" : "FALSE";
                case "e": return v;                      // #N/A 같은 오류 글 — 나중에 '잘못된 값'으로 걸러요
                case "d": return v;                      // ISO 날짜 글
            }
            double d;
            if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return v;
            if (style >= 0 && style < dateStyle.Length && dateStyle[style])
            {
                try
                {
                    DateTime dt = DateTime.FromOADate(d);
                    if (d < 1) return dt.ToString("HH:mm", CultureInfo.InvariantCulture);
                    return dt.TimeOfDay == TimeSpan.Zero ? dt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : dt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
                }
                catch { return v; }
            }
            if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
            return d.ToString("0.###############", CultureInfo.InvariantCulture);
        }
    }

    // 목록 매크로가 어느 줄까지 했는지(이어하기)를 data\매크로진행.txt 에 적어 둬요
    internal static class MacroListProgress
    {
        const string FileName = "매크로진행.txt";

        internal static int Next(int slot)
        {
            foreach (string line in Store.ReadLines(FileName))
            {
                int eq = line.IndexOf('=');
                if (eq < 1 || line.StartsWith("#")) continue;
                int s, n;
                if (int.TryParse(line.Substring(0, eq), out s) && s == slot && int.TryParse(line.Substring(eq + 1), out n) && n >= 1) return n;
            }
            return 1;
        }

        internal static void Save(int slot, int next)
        {
            var map = new SortedDictionary<int, int>();
            foreach (string line in Store.ReadLines(FileName))
            {
                int eq = line.IndexOf('=');
                if (eq < 1 || line.StartsWith("#")) continue;
                int s, n;
                if (int.TryParse(line.Substring(0, eq), out s) && int.TryParse(line.Substring(eq + 1), out n) && n >= 1) map[s] = n;
            }
            if (next <= 1) map.Remove(slot); else map[slot] = next;
            var lines = new List<string> { "# 목록 매크로가 다음에 시작할 줄 (자리=줄 번호). 처음부터 하려면 매크로 화면의 '처음부터'를 눌러요." };
            foreach (var kv in map) lines.Add(kv.Key + "=" + kv.Value);
            Store.WriteLines(FileName, lines);
        }
    }
}
