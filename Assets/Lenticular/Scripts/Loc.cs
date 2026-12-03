using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The game's languages. Every piece of text the player reads is written in the code in English
    /// and passed through here; the English text itself is what a translation is looked up by.
    ///
    ///   Loc.T("CONTINUE")                    plain text
    ///   Loc.F($"{key} to continue")          text with values in it: the table holds "{0} to continue",
    ///                                        so a translation can put the value wherever it reads best
    ///   Loc.Mark("Borderless")               text kept in a list in English and translated where it's
    ///                                        drawn, with Loc.T(name): this only marks it for the table
    ///   Loc.Upper(text)                      capitals that are right in the language (Turkish i / İ)
    ///
    /// The table is Resources/Localization/Lenticular.csv: the first column is the English text, the
    /// second a note on where it's used, and each column after that is one language, headed by the
    /// language's own name (which is what the language menu shows). Adding a column adds a language.
    /// A cell left empty shows the English. In a cell, \n is a new line. The table is rebuilt from
    /// the code (keeping every translation) by the editor menu Lenticular > Translations.
    ///
    /// Never translated: the game's name, player names, titles' names, seed and lobby codes.
    /// </summary>
    public static class Loc
    {
        public const string TablePath = "Localization/Lenticular";
        const string PrefKey = "Lenticular.Language";

        /// <summary>The languages on offer, in their own names: English first, then the table's columns.</summary>
        public static string[] Names { get { Load(); return s_names; } }

        /// <summary>The language in use (an index into <see cref="Names"/>; 0 is English).</summary>
        public static int Current { get { Load(); return s_current; } }

        /// <summary>Goes up each time the language changes (for anything that keeps text it has built).</summary>
        public static int Version { get; private set; }

        /// <summary>The language changed.</summary>
        public static event Action Changed;

        /// <summary>The language's code ("en", "fr", "zh-CN"...), or "" for a column the game doesn't know.</summary>
        public static string Code { get { Load(); return s_codes[s_current]; } }

        static string[] s_names, s_codes;
        static Dictionary<string, string>[] s_tables;   // per language (null for English): English text to translation
        static Dictionary<string, string> s_table;      // the current language's (null = English)
        static int s_current;
        static bool s_loaded;

        // What the game knows about a language, by the name heading its column: its code, the name Steam
        // gives it, Unity's name for it, and the computer's fonts that have its letters (for scripts the
        // game's own typeface doesn't cover), best first.
        struct Known { public string name, code, steam; public SystemLanguage[] system; public string[] fonts; }

        static readonly string[] HanS = { "Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC", "Noto Sans SC", "Source Han Sans SC", "PingFang SC", "WenQuanYi Micro Hei", "SimHei" };
        static readonly string[] HanT = { "Microsoft JhengHei UI", "Microsoft JhengHei", "Noto Sans CJK TC", "Noto Sans TC", "Source Han Sans TC", "PingFang TC", "Microsoft YaHei UI" };
        static readonly string[] Kana = { "Yu Gothic UI", "Yu Gothic", "Meiryo UI", "Meiryo", "Noto Sans CJK JP", "Noto Sans JP", "Source Han Sans JP", "Hiragino Sans", "MS Gothic" };
        static readonly string[] Hangul = { "Malgun Gothic", "Noto Sans CJK KR", "Noto Sans KR", "Source Han Sans KR", "Apple SD Gothic Neo", "Gulim" };

        static readonly Known[] KnownLanguages =
        {
            new Known { name = "Français", code = "fr", steam = "french", system = new[] { SystemLanguage.French } },
            new Known { name = "Italiano", code = "it", steam = "italian", system = new[] { SystemLanguage.Italian } },
            new Known { name = "Deutsch", code = "de", steam = "german", system = new[] { SystemLanguage.German } },
            new Known { name = "Español", code = "es", steam = "spanish,latam", system = new[] { SystemLanguage.Spanish } },
            new Known { name = "Português (Brasil)", code = "pt-BR", steam = "brazilian,portuguese", system = new[] { SystemLanguage.Portuguese } },
            new Known { name = "Русский", code = "ru", steam = "russian", system = new[] { SystemLanguage.Russian, SystemLanguage.Belarusian } },
            new Known { name = "Polski", code = "pl", steam = "polish", system = new[] { SystemLanguage.Polish } },
            new Known { name = "Türkçe", code = "tr", steam = "turkish", system = new[] { SystemLanguage.Turkish } },
            new Known { name = "Українська", code = "uk", steam = "ukrainian", system = new[] { SystemLanguage.Ukrainian } },
            new Known { name = "简体中文", code = "zh-CN", steam = "schinese", system = new[] { SystemLanguage.ChineseSimplified, SystemLanguage.Chinese }, fonts = HanS },
            new Known { name = "繁體中文", code = "zh-TW", steam = "tchinese", system = new[] { SystemLanguage.ChineseTraditional }, fonts = HanT },
            new Known { name = "日本語", code = "ja", steam = "japanese", system = new[] { SystemLanguage.Japanese }, fonts = Kana },
            new Known { name = "한국어", code = "ko", steam = "koreana", system = new[] { SystemLanguage.Korean }, fonts = Hangul },
        };

        // (Play mode can start without reloading scripts: the table is read afresh, so an edited file shows.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_loaded = false; s_names = null; s_codes = null; s_tables = null; s_table = null; s_current = 0;
            Changed = null;
            s_done.Clear(); Untranslated.Clear(); s_untranslatedSeen.Clear(); MissingRows.Clear(); s_allKeys = null; Check = false;
        }

        // ---------------- Text ----------------

        /// <summary>
        /// This English text in the language in use (the English itself if the table has nothing for it).
        /// One English word with two meanings gets two rows by adding a note after "##", which is never
        /// shown: Loc.T("BACK") is the button that goes back, Loc.T("BACK##the backspace key") the key.
        /// </summary>
        public static string T(string english)
        {
            if (!s_loaded) Load();
            if (string.IsNullOrEmpty(english)) return english;
            string text;
            if (s_table == null || !s_table.TryGetValue(english, out text)) text = Plain(english);
#if UNITY_EDITOR
            if (Check) Note(english, text);
#endif
            return text;
        }

        /// <summary>
        /// English text without its "##note" (see <see cref="T"/>). The note is at the end: a ## with a
        /// brace after it is part of a number's format ({0:0.###}), not a note.
        /// </summary>
        public static string Plain(string english)
        {
            int note = english.LastIndexOf("##", StringComparison.Ordinal);
            if (note < 0 || english.IndexOf('}', note) >= 0) return english;
            return english.Substring(0, note);
        }

        /// <summary>
        /// Text with values in it, written as an interpolated string: the sentence is translated with
        /// the values' places kept ({0}, {1}...), then the values are put in.
        /// </summary>
        public static string F(FormattableString text)
        {
            if (!s_loaded) Load();
            string format = text.Format;
            if (s_table != null && s_table.TryGetValue(format, out string translated))
            {
                try
                {
                    string made = string.Format(translated, text.GetArguments());
#if UNITY_EDITOR
                    if (Check) Note(format, made);
#endif
                    return made;
                }
                catch (FormatException)
                {
                    // (A translation with a value's place mistyped: the English, never an error on screen.)
#if UNITY_EDITOR
                    Debug.LogWarning($"[Lenticular] Translation with a bad {{0}} place ({Names[s_current]}): \"{format}\"");
#endif
                }
            }
            // (A format with a "##note" on it: the note is never shown.)
            string plain = format.IndexOf("##", StringComparison.Ordinal) < 0 ? format : Plain(format);
            string english = ReferenceEquals(plain, format) ? text.ToString() : string.Format(plain, text.GetArguments());
#if UNITY_EDITOR
            if (Check) Note(format, english);
#endif
            return english;
        }

        /// <summary>
        /// Marks English text for the translation table and hands it back unchanged: for names kept in
        /// lists (and compared, saved or sent as they are), which are translated where they're drawn
        /// with <see cref="T"/>.
        /// </summary>
        public static string Mark(string english) => english;

        /// <summary>
        /// Text that is meant to stay as it is (a player's name, a title, a code): handed back
        /// unchanged. In the Editor's check it isn't listed as untranslated.
        /// </summary>
        public static string Keep(string text)
        {
#if UNITY_EDITOR
            if (Check && !string.IsNullOrEmpty(text)) Done(text);
#endif
            return text;
        }

        /// <summary>The text in capitals, as the language in use writes them (Turkish: i becomes İ, ı becomes I).</summary>
        public static string Upper(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (!s_loaded) Load();
            string upper;
            if (s_codes[s_current] == "tr" && (text.IndexOf('i') >= 0 || text.IndexOf('ı') >= 0))
                upper = text.Replace('i', 'İ').Replace('ı', 'I').ToUpperInvariant();
            else upper = text.ToUpperInvariant();
#if UNITY_EDITOR
            if (Check && (s_done.Contains(text) || !Unknown(text))) Done(upper);
#endif
            return upper;
        }

        // ---------------- Choosing the language ----------------

        /// <summary>Switch to a language (an index into <see cref="Names"/>) and remember the choice.</summary>
        public static void Set(int index)
        {
            Load();
            index = Mathf.Clamp(index, 0, s_names.Length - 1);
            PlayerPrefs.SetString(PrefKey, s_names[index]);
            PlayerPrefs.Save();
            Use(index);
        }

        /// <summary>Test hook: switch to a language for this session without remembering the choice.</summary>
        public static void Try(int index)
        {
            Load();
            Use(Mathf.Clamp(index, 0, s_names.Length - 1));
        }

        static void Use(int index)
        {
            bool changed = index != s_current;
            s_current = index;
            s_table = s_tables[index];
            UiLook.UseScript(FontsFor(s_names[index]));
            if (!changed) return;
            Version++;
            TextFit.Forget();
            try { Changed?.Invoke(); } catch (Exception e) { Debug.LogException(e); }
        }

        // The language's own fonts first, then every other script's: the language menu shows each
        // language in its own letters whatever language is in use.
        static string[] FontsFor(string name)
        {
            var list = new List<string>();
            foreach (var k in KnownLanguages) if (k.name == name && k.fonts != null) list.AddRange(k.fonts);
            foreach (var set in new[] { HanS, Kana, Hangul, HanT })
                foreach (var font in set) if (!list.Contains(font)) list.Add(font);
            return list.ToArray();
        }

        /// <summary>
        /// The language to start in: the one picked in the menu; failing that the one Steam is set to
        /// for this game; failing that the computer's. English if the table doesn't have it.
        /// </summary>
        static int StartLanguage()
        {
            if (WebEdition.On) return 0;   // (the web edition is in English only: no language menu there)
            string saved = PlayerPrefs.GetString(PrefKey, "");
            if (saved.Length > 0)
            {
                int at = Array.IndexOf(s_names, saved);
                return at >= 0 ? at : 0;
            }
            string steam = null;
            try { steam = SteamService.GameLanguage; } catch (Exception) { /* (Steam not there: the computer's language) */ }
            if (!string.IsNullOrEmpty(steam))
            {
                if (steam == "english") return 0;
                foreach (var k in KnownLanguages)
                    if (Array.IndexOf(k.steam.Split(','), steam) >= 0) { int at = Array.IndexOf(s_names, k.name); return at >= 0 ? at : 0; }
                return 0; // (a language the game doesn't have)
            }
            var sys = Application.systemLanguage;
            foreach (var k in KnownLanguages)
                if (Array.IndexOf(k.system, sys) >= 0) { int at = Array.IndexOf(s_names, k.name); return at >= 0 ? at : 0; }
            return 0;
        }

        /// <summary>
        /// Steam has just connected: if the player has never picked a language, follow the one Steam
        /// is set to for this game (it may differ from the computer's).
        /// </summary>
        public static void SteamReady()
        {
            if (!s_loaded || PlayerPrefs.GetString(PrefKey, "").Length > 0) return;
            int at = StartLanguage();
            if (at != s_current) Use(at);
        }

        // ---------------- The table ----------------

        static void Load()
        {
            if (s_loaded) return;
            s_loaded = true;
            var names = new List<string> { "English" };
            var tables = new List<Dictionary<string, string>> { null };
            try
            {
                var asset = Resources.Load<TextAsset>(TablePath);
                if (asset != null)
                {
                    var rows = ParseCsv(asset.text);
                    if (rows.Count > 0)
                    {
                        var head = rows[0];
                        for (int c = 2; c < head.Count; c++)
                        {
                            string name = head[c].Trim();
                            if (name.Length == 0) { names.Add(null); tables.Add(null); continue; } // (a column with no heading: skipped)
                            names.Add(name);
                            tables.Add(new Dictionary<string, string>(rows.Count, StringComparer.Ordinal));
                        }
                        for (int r = 1; r < rows.Count; r++)
                        {
                            var row = rows[r];
                            if (row.Count == 0 || row[0].Length == 0) continue;
                            string key = Unescape(row[0]);
                            for (int c = 2; c < row.Count && c - 1 < tables.Count; c++)
                            {
                                var table = tables[c - 1];
                                if (table == null || row[c].Length == 0) continue;
                                table[key] = Unescape(row[c]);
                            }
                        }
                        // (Columns with no heading drop out.)
                        for (int i = names.Count - 1; i >= 1; i--)
                            if (names[i] == null) { names.RemoveAt(i); tables.RemoveAt(i); }
                    }
                }
            }
            catch (Exception e) { Debug.LogException(e); }
            s_names = names.ToArray();
            s_tables = tables.ToArray();
            s_codes = new string[s_names.Length];
            s_codes[0] = "en";
            for (int i = 1; i < s_names.Length; i++)
            {
                s_codes[i] = "";
                foreach (var k in KnownLanguages) if (k.name == s_names[i]) s_codes[i] = k.code;
            }
            s_current = 0;
            s_table = null;
            int start = StartLanguage();
            s_current = start;
            s_table = s_tables[start];
            UiLook.UseScript(FontsFor(s_names[start]));
        }

        /// <summary>In a cell: \n is a new line, \\ a backslash.</summary>
        public static string Unescape(string cell)
        {
            if (cell.IndexOf('\\') < 0) return cell;
            var sb = new StringBuilder(cell.Length);
            for (int i = 0; i < cell.Length; i++)
            {
                char c = cell[i];
                if (c == '\\' && i + 1 < cell.Length)
                {
                    char n = cell[i + 1];
                    if (n == 'n') { sb.Append('\n'); i++; continue; }
                    if (n == '\\') { sb.Append('\\'); i++; continue; }
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>The other way: text as it is written in a cell.</summary>
        public static string Escape(string text) => text.Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n");

        /// <summary>A CSV file as rows of cells (commas, "quoted, cells", "" for a quote inside one).</summary>
        public static List<List<string>> ParseCsv(string text)
        {
            var rows = new List<List<string>>();
            var row = new List<string>();
            var cell = new StringBuilder();
            bool quoted = false, any = false;
            int i = 0;
            if (text.Length > 0 && text[0] == '﻿') i = 1; // (the byte-order mark spreadsheets write)
            for (; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                        else quoted = false;
                    }
                    else if (c != '\r') cell.Append(c);
                    continue;
                }
                if (c == '"') { quoted = true; any = true; }
                else if (c == ',') { row.Add(cell.ToString()); cell.Length = 0; any = true; }
                else if (c == '\n')
                {
                    if (any || cell.Length > 0) { row.Add(cell.ToString()); rows.Add(row); }
                    row = new List<string>(); cell.Length = 0; any = false;
                }
                else if (c != '\r') cell.Append(c);
            }
            if (any || cell.Length > 0) { row.Add(cell.ToString()); rows.Add(row); }
            return rows;
        }

        // ---------------- The Editor's check ----------------
        // With Check on, every label and button drawn is looked at (TextFit and PadNav call Seen):
        // text that didn't come out of T, F or Keep is English written straight into the code, and
        // is listed with the line that drew it. Text asked for that the table has no row for is
        // listed too. Builds carry none of this.

        /// <summary>Test hook (the Editor only): list text that reaches the screen untranslated.</summary>
        public static bool Check;

        /// <summary>"File.cs:line  text": drawn without going through Loc.</summary>
        public static readonly List<string> Untranslated = new List<string>();

        /// <summary>English text passed to T or F that the table has no row for.</summary>
        public static readonly HashSet<string> MissingRows = new HashSet<string>();

        static readonly HashSet<string> s_done = new HashSet<string>();
        static readonly HashSet<string> s_untranslatedSeen = new HashSet<string>();
        static HashSet<string> s_allKeys;

        static void Done(string text)
        {
            if (s_done.Count > 60000) s_done.Clear();
            if (!s_done.Add(text)) return;
            // (Without the spaces round it, and each of its lines, are known too: text is often joined up
            // from several pieces before it's drawn.)
            string trimmed = text.Trim();
            if (trimmed.Length != text.Length) s_done.Add(trimmed);
            if (text.IndexOf('\n') < 0) return;
            foreach (var line in text.Split('\n'))
            {
                string l = line.Trim();
                if (l.Length > 0) s_done.Add(l);
            }
        }

        static void Note(string key, string made)
        {
            if (string.IsNullOrEmpty(made)) return;
            Done(made);
            if (s_allKeys == null)
            {
                s_allKeys = new HashSet<string>(StringComparer.Ordinal);
                var asset = Resources.Load<TextAsset>(TablePath);
                if (asset != null)
                {
                    var rows = ParseCsv(asset.text);
                    for (int r = 1; r < rows.Count; r++) if (rows[r].Count > 0) s_allKeys.Add(Unescape(rows[r][0]));
                }
            }
            if (!s_allKeys.Contains(key) && HasWord(key)) MissingRows.Add(key);
        }

        /// <summary>
        /// For every label and button drawn while <see cref="Check"/> is on: is this text one to list
        /// (not from T, F or Keep, with words in it, and not listed already)? Then call <see cref="Seen"/>
        /// with the place that drew it.
        /// </summary>
        public static bool Unknown(string text)
        {
            if (string.IsNullOrEmpty(text) || s_done.Contains(text) || s_untranslatedSeen.Contains(text) || !HasWord(text)) return false;
            // Text put together from translated pieces (lines, "a  ·  b", "name (colour)", a tagged
            // word before a label) is fine if every piece of it is known.
            if (s_gaps == null)
            {
                s_gaps = new System.Text.RegularExpressions.Regex(@"\s{2,}|\s·\s|</?[a-zA-Z][^>]*>");
                s_marks = new System.Text.RegularExpressions.Regex(@"[()\[\]:/,""“”▲▼◀▶]|\s[-–—+×]\s");
            }
            foreach (var line in text.Split('\n'))
            {
                if (KnownPiece(line)) continue;
                foreach (var piece in s_gaps.Split(line))
                {
                    if (KnownPiece(piece)) continue;
                    foreach (var bit in s_marks.Split(piece))
                        if (!KnownPiece(bit)) return true;
                }
            }
            Done(text);
            return false;
        }

        static System.Text.RegularExpressions.Regex s_gaps, s_marks;

        static bool KnownPiece(string piece)
        {
            piece = piece.Trim();
            return piece.Length == 0 || !HasWord(piece) || s_done.Contains(piece);
        }

        public static void Seen(string text, string where)
        {
            if (s_untranslatedSeen.Count > 20000) s_untranslatedSeen.Clear();
            if (!s_untranslatedSeen.Add(text)) return;
            string shown = text.Length > 120 ? text.Substring(0, 120) + "…" : text;
            Untranslated.Add(where + "  " + shown.Replace("\n", " / "));
        }

        /// <summary>Does the text have a word in it (two letters together)? Numbers, clocks and symbols have nothing to translate.</summary>
        public static bool HasWord(string text)
        {
            int run = 0;
            bool tag = false;
            foreach (char c in text)
            {
                if (c == '<') { tag = true; run = 0; continue; }
                if (c == '>') { tag = false; continue; }
                if (tag) continue;
                if (char.IsLetter(c)) { if (++run >= 2) return true; }
                else run = 0;
            }
            return false;
        }
    }
}
