using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Lenticular.EditorTools
{
    /// <summary>
    /// Keeps the translation table (Resources/Localization/Lenticular.csv) in step with the code.
    ///
    /// Lenticular > Translations > Update table from the code
    ///     reads every script for Loc.T("..."), Loc.F($"...") and Loc.Mark("...") and rewrites the
    ///     table: one row per English text, in the order the scripts use them; every translation
    ///     already there is kept; new text gets a row with empty cells (shown in English until it's
    ///     translated); rows whose text is no longer in the code move to the bottom, noted as unused.
    /// Lenticular > Translations > Check table
    ///     lists empty cells and translations whose {0} places don't match the English.
    ///
    /// For translating in bulk: ExportEnglish writes Tools/Translations/english.tsv (number, text,
    /// note); a translator's file has the same numbers with the translated text; Import puts one
    /// into a language's column.
    /// </summary>
    public static class LocTable
    {
        public const string CsvPath = "Assets/Lenticular/Resources/Localization/Lenticular.csv";
        const string ScriptsDir = "Assets/Lenticular/Scripts";
        public const string WorkDir = "Tools/Translations";
        const string UnusedNote = "(not in the code now)";

        /// <summary>The languages a new table starts with (each column is headed by the language's own name).</summary>
        public static readonly string[] Languages =
        {
            "Français", "Italiano", "Deutsch", "Español", "Português (Brasil)", "Русский", "Polski", "Türkçe", "Українська",
            "简体中文", "繁體中文", "日本語", "한국어",
        };

        // Scripts whose text is never shown to players.
        static readonly string[] SkipFiles = { "TrailerDirector", "Loc.cs" };

        public class Row { public string key, note; public Dictionary<string, string> cells = new Dictionary<string, string>(); }

        // ---------------- Menu ----------------

        [MenuItem("Lenticular/Translations/Update table from the code")]
        static void UpdateMenu() => Debug.Log("[Lenticular] " + UpdateTable());

        [MenuItem("Lenticular/Translations/Check table")]
        static void CheckMenu() => Debug.Log("[Lenticular] " + Check());

        // ---------------- Update ----------------

        public static string UpdateTable()
        {
            var problems = new List<string>();
            var found = Extract(problems);
            ReadTable(out var header, out var old);

            var byKey = new Dictionary<string, Row>(StringComparer.Ordinal);
            foreach (var r in old) byKey[r.key] = r;

            var rows = new List<Row>();
            var used = new HashSet<string>(StringComparer.Ordinal);
            int added = 0;
            foreach (var f in found)
            {
                if (!used.Add(f.key)) continue;
                if (!byKey.TryGetValue(f.key, out var row)) { row = new Row { key = f.key }; added++; }
                row.note = f.note;
                rows.Add(row);
            }
            int unused = 0;
            foreach (var r in old)
            {
                if (used.Contains(r.key)) continue;
                // (An unused row with no translation in it has nothing worth keeping.)
                bool any = false;
                foreach (var c in r.cells.Values) if (!string.IsNullOrEmpty(c)) { any = true; break; }
                if (!any) continue;
                r.note = UnusedNote;
                rows.Add(r);
                unused++;
            }
            WriteTable(header, rows);
            var sb = new StringBuilder();
            sb.Append($"Translation table: {rows.Count - unused} texts ({added} new), {unused} unused kept, {header.Count} languages.");
            if (problems.Count > 0)
            {
                sb.Append($"\n{problems.Count} places need a look:");
                foreach (var p in problems) sb.Append("\n  ").Append(p);
            }
            return sb.ToString();
        }

        // ---------------- Check ----------------

        public static string Check()
        {
            ReadTable(out var header, out var rows);
            var sb = new StringBuilder();
            var holes = new Regex(@"\{(\d+)[^}]*\}");
            foreach (var lang in header)
            {
                int empty = 0;
                var bad = new List<string>();
                foreach (var r in rows)
                {
                    if (r.note == UnusedNote) continue;
                    r.cells.TryGetValue(lang, out string cell);
                    if (string.IsNullOrEmpty(cell)) { empty++; continue; }
                    if (Places(holes, r.key) != Places(holes, cell)) bad.Add(r.key);
                    else
                    {
                        try { string.Format(Loc.Unescape(cell), new object[12]); }
                        catch (FormatException) { if (r.key.IndexOf('{') >= 0) bad.Add(r.key); }
                    }
                }
                sb.Append($"\n{lang}: {empty} empty, {bad.Count} with wrong {{0}} places");
                for (int i = 0; i < bad.Count && i < 40; i++) sb.Append("\n    ").Append(bad[i].Length > 100 ? bad[i].Substring(0, 100) + "…" : bad[i]);
            }
            return $"Translation table: {rows.Count} rows." + sb;
        }

        // The {n} places in a text, as a sorted list ("0,1,1,2"): a translation must use the same ones.
        static string Places(Regex holes, string text)
        {
            var list = new List<string>();
            // ({{ and }} are literal braces, not places.)
            string plain = text.Replace("{{", "").Replace("}}", "");
            foreach (Match m in holes.Matches(plain)) list.Add(m.Value);
            list.Sort(StringComparer.Ordinal);
            return string.Join(",", list);
        }

        // ---------------- For translating in bulk ----------------

        /// <summary>
        /// Writes Tools/Translations/english.tsv: "number TAB text TAB note" for every row in use, in
        /// table order (text as in a cell: \n for a new line). Returns how many.
        /// </summary>
        public static int ExportEnglish()
        {
            ReadTable(out _, out var rows);
            Directory.CreateDirectory(WorkDir);
            var sb = new StringBuilder();
            int n = 0;
            foreach (var r in rows)
            {
                if (r.note == UnusedNote) continue;
                n++;
                sb.Append(n.ToString("0000")).Append('\t').Append(Loc.Escape(r.key)).Append('\t').Append(r.note).Append('\n');
            }
            File.WriteAllText(Path.Combine(WorkDir, "english.tsv"), sb.ToString(), new UTF8Encoding(false));
            return n;
        }

        /// <summary>
        /// Puts a translator's file ("number TAB translated text" lines, the numbers from english.tsv)
        /// into a language's column. Lines whose {0} places don't match the English are left out and
        /// listed. Returns a summary.
        /// </summary>
        public static string Import(string language, string file, bool overwrite = true)
        {
            ReadTable(out var header, out var rows);
            string summary = ImportInto(header, rows, language, file, overwrite);
            WriteTable(header, rows);
            return summary;
        }

        /// <summary>
        /// Every translator's file in Tools/Translations named for a language's code ("fr.tsv",
        /// "fr.part2.tsv"...) into that language's column, for each language given as "code=Name".
        /// </summary>
        public static string ImportAll(params string[] codeAndName)
        {
            ReadTable(out var header, out var rows);
            var sb = new StringBuilder();
            foreach (var pair in codeAndName)
            {
                int eq = pair.IndexOf('=');
                string code = pair.Substring(0, eq), name = pair.Substring(eq + 1);
                var files = new List<string>(Directory.GetFiles(WorkDir, code + ".tsv"));
                files.AddRange(Directory.GetFiles(WorkDir, code + ".*.tsv"));
                files.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (var file in files) sb.Append(ImportInto(header, rows, name, file, true)).Append('\n');
            }
            WriteTable(header, rows);
            return sb.ToString();
        }

        // The translation with the English text's own leading and trailing spaces, whatever was typed.
        static string Conform(string key, string text)
        {
            int lead = 0, trail = key.Length;
            while (lead < key.Length && char.IsWhiteSpace(key[lead])) lead++;
            while (trail > lead && char.IsWhiteSpace(key[trail - 1])) trail--;
            return key.Substring(0, lead) + text.Trim() + key.Substring(trail);
        }

        static int Count(string text, string piece)
        {
            int n = 0;
            for (int at = text.IndexOf(piece, StringComparison.Ordinal); at >= 0; at = text.IndexOf(piece, at + piece.Length, StringComparison.Ordinal)) n++;
            return n;
        }

        static string ImportInto(List<string> header, List<Row> rows, string language, string file, bool overwrite)
        {
            if (!header.Contains(language)) header.Add(language);
            var english = new Dictionary<string, string>();
            foreach (var line in File.ReadAllLines(Path.Combine(WorkDir, "english.tsv"), Encoding.UTF8))
            {
                var parts = line.Split('\t');
                if (parts.Length >= 2) english[parts[0].Trim()] = Loc.Unescape(parts[1]);
            }
            var byKey = new Dictionary<string, Row>(StringComparer.Ordinal);
            foreach (var r in rows) byKey[r.key] = r;
            var holes = new Regex(@"\{(\d+)[^}]*\}");
            int put = 0;
            var bad = new List<string>();
            foreach (var raw in File.ReadAllLines(file, Encoding.UTF8))
            {
                string line = raw.TrimEnd('\r');
                int tab = line.IndexOf('\t');
                if (tab <= 0) continue;
                string id = line.Substring(0, tab).Trim().TrimStart('﻿');
                string text = line.Substring(tab + 1);
                int more = text.IndexOf('\t');
                if (more >= 0) text = text.Substring(0, more);   // (a note after the translation: dropped)
                text = text.Trim();
                if (text.Length == 0 || !english.TryGetValue(id, out string key) || !byKey.TryGetValue(key, out var row)) { if (text.Length > 0) bad.Add(id + " (no such number)"); continue; }
                string cellKey = Loc.Escape(key);
                text = Conform(cellKey, text);
                if (Places(holes, cellKey) != Places(holes, text)) { bad.Add(id + " (places differ)"); continue; }
                if (key.IndexOf('{') >= 0)
                    try { string.Format(Loc.Unescape(text), new object[12]); } catch (FormatException) { bad.Add(id + " (bad braces)"); continue; }
                if (Count(cellKey, "\\n") != Count(text, "\\n")) { bad.Add(id + " (line breaks differ)"); continue; }
                if (cellKey.TrimStart().StartsWith("•", StringComparison.Ordinal) != text.TrimStart().StartsWith("•", StringComparison.Ordinal)) { bad.Add(id + " (bullet differs)"); continue; }
                if (!overwrite && row.cells.TryGetValue(language, out string have) && !string.IsNullOrEmpty(have)) continue;
                row.cells[language] = text;
                put++;
            }
            return $"{language} ({Path.GetFileName(file)}): {put} translations put in" + (bad.Count > 0 ? $"; {bad.Count} left out: {string.Join(", ", bad)}" : "");
        }

        // ---------------- The file ----------------

        public static void ReadTable(out List<string> header, out List<Row> rows)
        {
            header = new List<string>();
            rows = new List<Row>();
            if (File.Exists(CsvPath))
            {
                var cells = Loc.ParseCsv(File.ReadAllText(CsvPath, Encoding.UTF8));
                if (cells.Count > 0)
                {
                    for (int c = 2; c < cells[0].Count; c++) header.Add(cells[0][c].Trim());
                    for (int r = 1; r < cells.Count; r++)
                    {
                        var line = cells[r];
                        if (line.Count == 0 || line[0].Length == 0) continue;
                        var row = new Row { key = Loc.Unescape(line[0]), note = line.Count > 1 ? line[1] : "" };
                        for (int c = 2; c < line.Count && c - 2 < header.Count; c++)
                            if (header[c - 2].Length > 0) row.cells[header[c - 2]] = line[c];
                        rows.Add(row);
                    }
                }
            }
            header.RemoveAll(h => h.Length == 0);
            if (header.Count == 0) header.AddRange(Languages);
        }

        public static void WriteTable(List<string> header, List<Row> rows)
        {
            var sb = new StringBuilder();
            sb.Append("English,Notes");
            foreach (var h in header) sb.Append(',').Append(Cell(h));
            sb.Append("\r\n");
            foreach (var r in rows)
            {
                sb.Append(Cell(Loc.Escape(r.key))).Append(',').Append(Cell(r.note ?? ""));
                foreach (var h in header)
                {
                    r.cells.TryGetValue(h, out string cell);
                    sb.Append(',').Append(Cell(cell ?? ""));
                }
                sb.Append("\r\n");
            }
            Directory.CreateDirectory(Path.GetDirectoryName(CsvPath));
            // (With a byte-order mark, so spreadsheets open it as UTF-8.)
            File.WriteAllText(CsvPath, sb.ToString(), new UTF8Encoding(true));
            AssetDatabase.ImportAsset(CsvPath);
        }

        static string Cell(string text)
        {
            bool quote = text.IndexOf(',') >= 0 || text.IndexOf('"') >= 0 || text.IndexOf('\n') >= 0
                || (text.Length > 0 && (text[0] == ' ' || text[text.Length - 1] == ' ' || text[0] == '=' || text[0] == '+' || text[0] == '-' || text[0] == '@'));
            return quote ? "\"" + text.Replace("\"", "\"\"") + "\"" : text;
        }

        // ---------------- Reading the code ----------------

        public struct Found { public string key, note; }

        static readonly Regex Call = new Regex(@"\bLoc\s*\.\s*(T|F|Mark)\s*\(", RegexOptions.Compiled);

        /// <summary>Every English text the scripts pass to Loc, in order, with the scripts that use it as its note.</summary>
        public static List<Found> Extract(List<string> problems)
        {
            var files = Directory.GetFiles(ScriptsDir, "*.cs", SearchOption.AllDirectories);
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            var where = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var path in files)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                bool skip = false;
                foreach (var s in SkipFiles) if (Path.GetFileName(path).StartsWith(s, StringComparison.Ordinal)) skip = true;
                if (skip) continue;
                string src = File.ReadAllText(path);
                foreach (Match m in Call.Matches(src))
                {
                    if (InComment(src, m.Index)) continue;
                    int i = m.Index + m.Length;
                    var keys = new List<string>();
                    string trouble = ReadArgument(src, ref i, m.Groups[1].Value == "F", keys);
                    if (trouble != null) problems.Add($"{name}.cs:{LineOf(src, m.Index)}  {trouble}");
                    foreach (var key in keys)
                    {
                        if (key.Length == 0) continue;
                        if (!where.TryGetValue(key, out var list)) { where[key] = list = new List<string>(); order.Add(key); }
                        if (!list.Contains(name)) list.Add(name);
                    }
                }
            }
            var found = new List<Found>(order.Count);
            foreach (var key in order)
            {
                var list = where[key];
                string note = list.Count <= 3 ? string.Join(", ", list) : string.Join(", ", list.GetRange(0, 3)) + ", …";
                found.Add(new Found { key = key, note = note });
            }
            return found;
        }

        static int LineOf(string src, int index)
        {
            int line = 1;
            for (int i = 0; i < index && i < src.Length; i++) if (src[i] == '\n') line++;
            return line;
        }

        // Is this place inside a // comment? (Strings on the line are skipped over.)
        static bool InComment(string src, int index)
        {
            int start = src.LastIndexOf('\n', Math.Max(0, index - 1)) + 1;
            bool inString = false;
            for (int i = start; i < index; i++)
            {
                char c = src[i];
                if (inString) { if (c == '\\') i++; else if (c == '"') inString = false; }
                else if (c == '"') inString = true;
                else if (c == '/' && i + 1 < index + 1 && src[i + 1] == '/') return true;
            }
            return false;
        }

        /// <summary>
        /// The call's argument, from just after its "(": the string literals in it become keys. One
        /// literal (or literals joined with +) is one key; with a choice (a ? "x" : "y") each literal
        /// is its own key. A call with no literal (Loc.T(name)) is fine: the name is marked elsewhere.
        /// Returns what's wrong, if anything.
        /// </summary>
        static string ReadArgument(string s, ref int i, bool formatted, List<string> keys)
        {
            int depth = 0;
            StringBuilder joined = null;   // literals joined by +
            bool afterPlus = false, sawOther = false;
            string trouble = null;
            while (i < s.Length)
            {
                SkipSpace(s, ref i);
                if (i >= s.Length) break;
                char c = s[i];
                if (c == ')' && depth == 0) { i++; break; }
                bool dollar = false, at = false;
                int j = i;
                while (j < s.Length && (s[j] == '$' || s[j] == '@')) { if (s[j] == '$') dollar = true; else at = true; j++; }
                if (j < s.Length && s[j] == '"' && (j == i || dollar || at))
                {
                    i = j + 1;
                    string text = dollar ? ReadInterpolated(s, ref i, at) : ReadPlain(s, ref i, at);
                    if (depth == 0)
                    {
                        if (formatted && !dollar && text.IndexOf('{') >= 0) trouble = "Loc.F with a plain string (it needs $\"...\")";
                        if (!formatted && dollar) trouble = "Loc.T with an interpolated string (use Loc.F)";
                        if (afterPlus && joined != null) joined.Append(text);
                        else { Flush(ref joined, keys); joined = new StringBuilder(text); }
                        afterPlus = false;
                    }
                    continue;
                }
                if (c == '\'') { SkipChar(s, ref i); continue; }
                if (c == '+' && depth == 0 && joined != null) { afterPlus = true; i++; continue; }
                if (c == '(' || c == '[' || c == '{') depth++;
                else if (c == ')' || c == ']' || c == '}') depth--;
                if (depth == 0 && c != '?' && c != ':' && !afterPlus) sawOther = true;
                if (afterPlus && depth == 0 && joined != null && formatted == false)
                {
                    // "text" + something that isn't a literal: the sentence is being put together from pieces.
                    trouble = "text joined to a value with + (write it as one Loc.F($\"...\"))";
                }
                afterPlus = false;
                Flush(ref joined, keys);
                i++;
            }
            Flush(ref joined, keys);
            _ = sawOther;
            return trouble;
        }

        static void Flush(ref StringBuilder joined, List<string> keys)
        {
            if (joined == null) return;
            keys.Add(joined.ToString());
            joined = null;
        }

        static void SkipSpace(string s, ref int i)
        {
            while (i < s.Length)
            {
                char c = s[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '*') { int e = s.IndexOf("*/", i + 2, StringComparison.Ordinal); i = e < 0 ? s.Length : e + 2; continue; }
                break;
            }
        }

        static void SkipChar(string s, ref int i)
        {
            i++; // the opening '
            while (i < s.Length && s[i] != '\'') { if (s[i] == '\\') i++; i++; }
            i++;
        }

        /// <summary>A "..." or @"..." literal, from just after its opening quote: its text.</summary>
        static string ReadPlain(string s, ref int i, bool verbatim)
        {
            var sb = new StringBuilder();
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '"')
                {
                    if (verbatim && i + 1 < s.Length && s[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                    i++;
                    break;
                }
                if (c == '\\' && !verbatim) { sb.Append(ReadEscape(s, ref i)); continue; }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        /// <summary>
        /// A $"..." literal, from just after its opening quote: the format string the compiler makes
        /// of it ("{0} to continue"), which is what FormattableString.Format gives at run time.
        /// </summary>
        static string ReadInterpolated(string s, ref int i, bool verbatim)
        {
            var sb = new StringBuilder();
            int hole = 0;
            while (i < s.Length)
            {
                char c = s[i];
                if (c == '"')
                {
                    if (verbatim && i + 1 < s.Length && s[i + 1] == '"') { sb.Append('"'); i += 2; continue; }
                    i++;
                    break;
                }
                if (c == '{')
                {
                    if (i + 1 < s.Length && s[i + 1] == '{') { sb.Append("{{"); i += 2; continue; }
                    i++;
                    int depth = 0, split = -1;
                    while (i < s.Length)
                    {
                        char d = s[i];
                        int j = i;
                        bool dollar = false, at = false;
                        while (j < s.Length && (s[j] == '$' || s[j] == '@')) { if (s[j] == '$') dollar = true; else at = true; j++; }
                        if (j < s.Length && s[j] == '"' && (j == i || dollar || at))
                        {
                            i = j + 1;
                            if (dollar) ReadInterpolated(s, ref i, at); else ReadPlain(s, ref i, at);
                            continue;
                        }
                        if (d == '\'') { SkipChar(s, ref i); continue; }
                        if (d == '(' || d == '[' || d == '{') depth++;
                        else if (d == ')' || d == ']') depth--;
                        else if (d == '}') { if (depth == 0) break; depth--; }
                        else if (depth == 0 && d == ',' && split < 0) split = i;
                        else if (depth == 0 && d == ':' && !(i + 1 < s.Length && s[i + 1] == ':') && !(i > 0 && s[i - 1] == ':'))
                        {
                            if (split < 0) split = i;
                            while (i < s.Length && s[i] != '}') i++;   // (the format: everything up to the closing brace)
                            break;
                        }
                        i++;
                    }
                    string tail = split >= 0 ? s.Substring(split, i - split) : "";
                    sb.Append('{').Append(hole++).Append(tail).Append('}');
                    i++;
                    continue;
                }
                if (c == '}' && i + 1 < s.Length && s[i + 1] == '}') { sb.Append("}}"); i += 2; continue; }
                if (c == '\\' && !verbatim) { sb.Append(ReadEscape(s, ref i)); continue; }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        static string ReadEscape(string s, ref int i)
        {
            i++; // the backslash
            if (i >= s.Length) return "";
            char c = s[i++];
            switch (c)
            {
                case 'n': return "\n";
                case 't': return "\t";
                case 'r': return "\r";
                case '0': return "\0";
                case 'a': return "\a";
                case 'b': return "\b";
                case 'f': return "\f";
                case 'v': return "\v";
                case 'u': { string hex = s.Substring(i, 4); i += 4; return ((char)Convert.ToInt32(hex, 16)).ToString(); }
                case 'U': { string hex = s.Substring(i, 8); i += 8; return char.ConvertFromUtf32(Convert.ToInt32(hex, 16)); }
                case 'x':
                {
                    int n = 0;
                    while (n < 4 && i + n < s.Length && Uri.IsHexDigit(s[i + n])) n++;
                    string hex = s.Substring(i, n); i += n;
                    return ((char)Convert.ToInt32(hex, 16)).ToString();
                }
                default: return c.ToString(); // \\ \" \'
            }
        }
    }
}
