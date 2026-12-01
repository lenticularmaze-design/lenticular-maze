using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Every text label in the game's menus, windows and HUD is drawn through here (and every
    /// button's text through PadNav.Button, which uses the same fitting), so text is never cut off.
    ///
    /// Unity clips a label's text to its box. Text that doesn't fit its box (too wide for one line,
    /// too many wrapped lines, or its letters reaching past the box's top or bottom) is drawn in the
    /// largest smaller size that does fit, down to half its size: a safety net for text nobody
    /// tried, such as a long player name, a message listing several reasons at once, or another
    /// typeface. In the Editor each place where that had to happen is logged once, with the text and
    /// the line of code that drew it, so the layout can be given the room; builds just fit.
    ///
    /// What "fits" means was measured on screen (Unity 6000.6, 2026-11-20): the first line's top is
    /// where GUIStyle.GetCursorPixelPosition says; the baseline is the font's ascent below that;
    /// and Unity clips at the box's top edge and at its bottom edge less the style's bottom padding.
    /// So a line box taller than its box is fine as long as the letters themselves are inside.
    /// </summary>
    public static class TextFit
    {
        /// <summary>Log text that doesn't fit at its own size (the Editor only).</summary>
        public static bool Check = Application.isEditor;

        /// <summary>Every misfit found this session: "file:line  text (needs W×H, box W×H)".</summary>
        public static readonly List<string> Reports = new List<string>();
        static readonly HashSet<string> s_seen = new HashSet<string>();

        /// <summary>
        /// Test hook: note every place that draws text (<see cref="Sites"/>: "File.cs:line &lt; its
        /// caller"), to see which labels and buttons a walk through the menus actually reached.
        /// </summary>
        public static bool Audit;
        public static readonly HashSet<string> Sites = new HashSet<string>();
        static readonly HashSet<long> s_siteIds = new HashSet<long>();

        static readonly GUIContent s_temp = new GUIContent();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Reports.Clear(); s_seen.Clear(); Audit = false; Sites.Clear(); s_siteIds.Clear(); s_fits.Clear(); s_ink.Clear(); s_wide.Clear();
            s_boxNow.Clear(); s_boxNext.Clear(); s_boxFrame = -1; s_quietFrame = -1;
        }

        public static void Label(Rect r, string text) => Label(r, text, GUI.skin.label);
        public static void Label(Rect r, GUIContent content) => Label(r, content, GUI.skin.label);
        public static void Label(Rect r, Texture image) => GUI.Label(r, image);
        public static void Label(Rect r, Texture image, GUIStyle style) => GUI.Label(r, image, style);

        public static void Label(Rect r, string text, GUIStyle style)
        {
            int keep = Shrink(r, ref text, style);
            GUI.Label(r, text, style);
            Restore(style, keep);
        }

        /// <summary>
        /// Text whose colour tags change every frame (animated titles): it is fitted by its plain
        /// letters, which don't change, so it's measured once and not again each frame.
        /// </summary>
        public static void Label(Rect r, string richText, GUIStyle style, string plain)
        {
            string fitAs = plain;
            int keep = Shrink(r, ref fitAs, style);
            GUI.Label(r, richText, style);
            Restore(style, keep);
        }

        public static void Label(Rect r, GUIContent content, GUIStyle style)
        {
            int keep = Shrink(r, ref content, style);
            GUI.Label(r, content, style);
            Restore(style, keep);
        }

        /// <summary>
        /// A style ready to measure with (CalcSize / CalcHeight) before its first label is drawn: bold
        /// text is a little wider in the real bold font than in a thickened regular one.
        /// </summary>
        public static GUIStyle Ready(GUIStyle style) { UiLook.Face(style); return style; }

        // ---------------- Room for longer text (other languages) ----------------

        struct WideKey : IEquatable<WideKey>
        {
            public string text; public int style, size;
            public bool Equals(WideKey o) => style == o.style && size == o.size && string.Equals(text, o.text, StringComparison.Ordinal);
            public override bool Equals(object o) => o is WideKey k && Equals(k);
            public override int GetHashCode() => unchecked((text.GetHashCode() * 397 ^ style) * 397 ^ size);
        }
        static readonly Dictionary<WideKey, float> s_wide = new Dictionary<WideKey, float>(256);

        /// <summary>How wide this text is on one line in this style at its own size (the style's padding included).</summary>
        public static float Width(string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text) || style == null) return 0f;
            UiLook.Face(style);
            var key = new WideKey { text = text, style = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(style), size = style.fontSize };
            if (s_wide.TryGetValue(key, out float w)) return w;
            bool wrap = style.wordWrap;
            style.wordWrap = false;
            s_temp.text = text; s_temp.image = null; s_temp.tooltip = null;
            w = style.CalcSize(s_temp).x;
            style.wordWrap = wrap;
            if (s_wide.Count > 4096) s_wide.Clear();
            s_wide[key] = w;
            return w;
        }

        /// <summary>
        /// The width a box (a button, a menu, a column) should have so this text fits on one line:
        /// <paramref name="atLeast"/> (its width in English) or the text's width plus
        /// <paramref name="extra"/>, whichever is more, up to <paramref name="atMost"/>. Text that still
        /// doesn't fit is wrapped or drawn smaller where it's drawn, as ever.
        /// </summary>
        public static float Wide(float atLeast, string text, GUIStyle style, float extra = 0f, float atMost = float.MaxValue) =>
            Mathf.Min(atMost, Mathf.Max(atLeast, Width(text, style) + extra));

        /// <summary>The same, for the widest of several texts (a menu's items, a row of buttons the same size).</summary>
        public static float Wide(float atLeast, IList<string> texts, GUIStyle style, float extra = 0f, float atMost = float.MaxValue)
        {
            float w = atLeast;
            if (texts != null)
                for (int i = 0; i < texts.Count; i++) w = Mathf.Max(w, Width(texts[i], style) + extra);
            return Mathf.Min(atMost, w);
        }

        /// <summary>
        /// The height a box this wide needs for this text in a style that wraps, never less than
        /// <paramref name="atLeast"/>: for boxes that hold a sentence (a hint, a description).
        /// </summary>
        public static float Tall(float atLeast, string text, GUIStyle style, float width)
        {
            if (string.IsNullOrEmpty(text) || style == null) return atLeast;
            UiLook.Face(style);
            s_temp.text = text; s_temp.image = null; s_temp.tooltip = null;
            bool wrap = style.wordWrap;
            style.wordWrap = true;
            float h = style.CalcHeight(s_temp, width);
            style.wordWrap = wrap;
            return Mathf.Max(atLeast, h + 2f);
        }

        // A box that takes its width from the lines written in it (a HUD banner: a panel with a line or
        // two of text): each line is drawn with Line(box, ...), which notes how wide it is, and the
        // panel asks Grown(box, ...) for its width. The panel is one frame behind its text, which
        // never shows: its lines only get longer when the language changes.
        static readonly Dictionary<string, float> s_boxNow = new Dictionary<string, float>(), s_boxNext = new Dictionary<string, float>();
        static int s_boxFrame = -1;

        static void BoxFrame()
        {
            int frame = Time.frameCount;
            if (frame == s_boxFrame) return;
            s_boxFrame = frame;
            s_boxNow.Clear();
            foreach (var kv in s_boxNext) s_boxNow[kv.Key] = kv.Value;
            s_boxNext.Clear();
        }

        /// <summary>
        /// The width for the box named <paramref name="box"/>: <paramref name="atLeast"/> (its width in
        /// English), or as wide as the lines last drawn in it with <see cref="Line"/> needed, up to
        /// <paramref name="atMost"/>.
        /// </summary>
        public static float Grown(string box, float atLeast, float atMost)
        {
            BoxFrame();
            return s_boxNow.TryGetValue(box, out float w) ? Mathf.Clamp(w, atLeast, Mathf.Max(atLeast, atMost)) : atLeast;
        }

        /// <summary>A label that is one of the lines in a box sized by <see cref="Grown"/> (<paramref name="extra"/>: the room to leave at its sides).</summary>
        public static void Line(string box, Rect r, string text, GUIStyle style, float extra = 40f)
        {
            if (!string.IsNullOrEmpty(text) && style != null)
            {
                BoxFrame();
                float w = Width(text, style) + extra;
                if (!s_boxNext.TryGetValue(box, out float had) || w > had) s_boxNext[box] = w;
            }
            Label(r, text, style);
        }

        /// <summary>The language changed (or the fonts did): everything is measured afresh.</summary>
        public static void Forget() { s_fits.Clear(); s_wide.Clear(); s_ink.Clear(); s_quietFrame = Time.frameCount; }

        // (The frame the language changes, boxes sized by Grown still have the last language's widths:
        // nothing is listed as a misfit until the frame after.)
        static int s_quietFrame = -1;

        // ---------------- Fitting ----------------

        const int NoChange = int.MinValue;
        const int WrapBit = 1 << 20; // (in what Shrink hands back: the style was also switched to wrapping)

        /// <summary>
        /// Before drawing text in a box with this style: if it wouldn't fit, the style's font size is
        /// lowered to the largest that does. Hand the result to <see cref="Restore"/> after drawing.
        /// </summary>
        /// (If even the smallest size won't do, <paramref name="text"/> comes back shortened, ending in "…".)
        public static int Shrink(Rect r, ref string text, GUIStyle style)
        {
            if (string.IsNullOrEmpty(text)) return NoChange;
            s_temp.text = text; s_temp.image = null; s_temp.tooltip = null;
            var fit = Fitted(r, s_temp, style);
            if (fit.text != null) text = fit.text;
            return Apply(style, fit);
        }

        /// (If even the smallest size won't do, <paramref name="content"/> comes back as a shortened copy.)
        public static int Shrink(Rect r, ref GUIContent content, GUIStyle style)
        {
            if (content == null || string.IsNullOrEmpty(content.text)) return NoChange;
            var fit = Fitted(r, content, style);
            if (fit.text != null) { s_short.text = fit.text; s_short.image = content.image; s_short.tooltip = content.tooltip; content = s_short; }
            return Apply(style, fit);
        }

        static readonly GUIContent s_short = new GUIContent(), s_probe = new GUIContent();

        struct Fit { public int size; public string text; public bool changed, wrap; } // (text: null = as it was)

        static int Apply(GUIStyle style, Fit fit)
        {
            if (!fit.changed) return NoChange;
            int size = style.fontSize;
            if (fit.size == size && !fit.wrap) return NoChange;
            style.fontSize = fit.size;
            if (!fit.wrap) return size;
            style.wordWrap = true;
            return size | WrapBit;
        }

        static Fit Fitted(Rect r, GUIContent content, GUIStyle style)
        {
            UiLook.Face(style); // (a style that asks for bold: the typeface's real bold font)
            var ev = Event.current;
            if (ev == null || ev.type != EventType.Repaint || style == null) return default;
            if (Audit) NoteSite();
#if UNITY_EDITOR
            if (Loc.Check && Loc.Unknown(content.text)) Loc.Seen(content.text, Where(out _));
#endif
            if (style.clipping == TextClipping.Overflow || r.width <= 0f || r.height <= 0f) return default; // (never clipped)
            return FitSize(r, content, style, style.fontSize);
        }

        public static void Restore(GUIStyle style, int keep)
        {
            if (keep == NoChange) return;
            if ((keep & WrapBit) != 0) { style.wordWrap = false; keep &= ~WrapBit; }
            style.fontSize = keep;
        }

        struct FitKey : IEquatable<FitKey>
        {
            public string text; public int style, size, w, h, flags;
            public bool Equals(FitKey o) => style == o.style && size == o.size && w == o.w && h == o.h && flags == o.flags && string.Equals(text, o.text, StringComparison.Ordinal);
            public override bool Equals(object o) => o is FitKey k && Equals(k);
            public override int GetHashCode() => unchecked((((text.GetHashCode() * 397) ^ style) * 397 ^ size) * 397 ^ (w * 8191 + h) ^ (flags * 7919));
        }

        // The size each (text, style, box) fits at: worked out once, then looked up. (Clocks make new
        // text all the time, so the table is emptied when it gets big.)
        static readonly Dictionary<FitKey, Fit> s_fits = new Dictionary<FitKey, Fit>(512);

        static Fit FitSize(Rect r, GUIContent content, GUIStyle style, int size)
        {
            var key = new FitKey
            {
                text = content.text,
                style = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(style),
                size = size,
                w = Mathf.RoundToInt(r.width * 4f), h = Mathf.RoundToInt(r.height * 4f),
                flags = (int)style.alignment | (style.wordWrap ? 16 : 0) | ((int)style.fontStyle << 5),
            };
            if (s_fits.TryGetValue(key, out var known)) return known;

            var font = style.font != null ? style.font : GUI.skin.font;
            var ink = InkOf(font);
            // (Size 0 means the font's own size.)
            int real = size > 0 ? size : font != null && font.fontSize > 0 ? font.fontSize : 16;
            var result = new Fit { size = size };
            if (!Fits(r, content, style, real, ink, out Vector2 need))
            {
                // Smaller first: a single line down to about two thirds, wrapped lines down to half.
                bool lines = style.wordWrap && need.y > style.lineHeight * 1.6f + style.padding.vertical;
                int floor = Mathf.Max(9, Mathf.CeilToInt(real * (lines ? 0.5f : 0.64f)));
                int fit = real;
                bool ok = false;
                while (fit > floor && !ok) ok = Fits(r, content, style, --fit, ink, out _);
                // One line that would have to shrink a lot (a longer translation on a button): two lines
                // instead, if the box is tall enough for them at a bigger size than the one line fits at.
                if (!style.wordWrap && (!ok || fit < real * 0.9f) && (content.text.IndexOf(' ') > 0 || content.text.IndexOf('-') > 0) && content.text.IndexOf('\n') < 0)
                {
                    style.wordWrap = true;
                    int two = real + 1, least = ok ? fit + 1 : floor;
                    bool wrapped = false;
                    while (two > least && !wrapped) wrapped = Fits(r, content, style, --two, ink, out _);
                    style.wordWrap = false;
                    if (wrapped) { fit = two; ok = true; result.wrap = true; }
                }
                result.size = fit; result.changed = true;
                // Still too much at the smallest size (a 32-letter name in a narrow list): as much of it as fits, then "…".
                string full = content.text;
                if (!ok && full.Length > 2 && !(style.richText && full.IndexOf('<') >= 0))
                {
                    int lo = 1, hi = full.Length - 1, best = 0;
                    s_probe.image = content.image;
                    while (lo <= hi)
                    {
                        int mid = (lo + hi) / 2;
                        s_probe.text = full.Substring(0, mid).TrimEnd() + "…";
                        if (Fits(r, s_probe, style, fit, ink, out _)) { best = mid; lo = mid + 1; } else hi = mid - 1;
                    }
                    if (best > 0) result.text = full.Substring(0, best).TrimEnd() + "…";
                }
                // (Two lines at the full size is a fit, not a misfit.)
                if (Check && !(result.wrap && fit == real) && Time.frameCount > s_quietFrame) Report(r, content, need, real, fit, result.text, result.wrap);
            }
            style.fontSize = size;
            if (s_fits.Count > 4096) s_fits.Clear();
            // (A misfit on the frame the language changed isn't kept: it's worked out again, and listed, the frame after.)
            if (!(result.changed && Time.frameCount <= s_quietFrame)) s_fits[key] = result;
            return result;
        }

        static bool Fits(Rect r, GUIContent content, GUIStyle style, int size, Ink ink, out Vector2 need)
        {
            style.fontSize = size;
            string text = content.text;
            // Across.
            if (!style.wordWrap)
            {
                need = style.CalcSize(content);
                if (need.x > r.width + 1f) return false;
            }
            else
            {
                need = new Vector2(r.width, style.CalcHeight(content, r.width));
                // One word wider than the box can't wrap: it's cut at the side.
                string word = LongestWord(text);
                if (word.Length >= 8)
                {
                    style.wordWrap = false;
                    string keep = content.text;
                    content.text = word;
                    float wide = style.CalcSize(content).x;
                    content.text = keep;
                    style.wordWrap = true;
                    if (wide > r.width + 1f) { need.x = wide; return false; }
                }
            }
            // Up and down: the first line's tallest letters and the last line's tails, inside what Unity keeps.
            float first = style.GetCursorPixelPosition(r, content, 0).y;
            float last = style.GetCursorPixelPosition(r, content, text.Length).y;
            Marks(text, out bool tails, out bool brackets, out bool accents);
            float rise = accents ? Mathf.Max(ink.tallMark, ink.ascent * 0.92f) : brackets ? ink.tallMark : ink.tall;
            float drop = brackets ? ink.tailMark : tails ? ink.tail : 0f;
            float top = first + (ink.ascent - rise) * size;
            float bottom = last + (ink.ascent + drop) * size;
            const float slack = 1f; // (a soft edge row)
            return top >= r.y - slack && bottom <= r.yMax - style.padding.bottom + slack;
        }

        static string LongestWord(string text)
        {
            int best = 0, bestAt = 0, start = 0;
            for (int i = 0; i <= text.Length; i++)
            {
                // (A line can also end after a hyphen: the hyphen stays with the word before it. Checked on
                // screen 2026-11-23: "aaa-bbb-ccc" wraps like "aaa bbb ccc".)
                bool hyphen = i < text.Length && text[i] == '-' && i > start;
                if (i < text.Length && !hyphen && !char.IsWhiteSpace(text[i]) && !BreaksAnywhere(text[i])) continue;
                int end = hyphen ? i + 1 : i;
                if (end - start > best) { best = end - start; bestAt = start; }
                start = i + 1;
            }
            return best == text.Length ? text : text.Substring(bestAt, best);
        }

        // Chinese and Japanese are written without spaces: a line can end after any of their characters
        // (and their punctuation), so none of them is part of a "word" that can't be broken.
        static bool BreaksAnywhere(char c) =>
            (c >= '⺀' && c <= '鿿') || (c >= '豈' && c <= '﫿') || (c >= '＀' && c <= '￯');

        // What's in the text that reaches furthest: letters with tails (g, y), brackets and bars (taller and
        // deeper than any letter), accented or non-Latin letters (taller, and may have tails).
        static void Marks(string text, out bool tails, out bool brackets, out bool accents)
        {
            tails = brackets = accents = false;
            foreach (char c in text)
            {
                if (c == 'g' || c == 'j' || c == 'p' || c == 'q' || c == 'y' || c == ',' || c == ';' || c == 'Q' || c == '_') tails = true;
                else if (c == '(' || c == ')' || c == '[' || c == ']' || c == '{' || c == '}' || c == '|' || c == '/' || c == '@' || c == '$') brackets = true;
                else if (c > 126 && char.IsLetter(c)) { accents = true; tails = true; }
            }
        }

        // A font's measures per unit of size: line top to baseline; how far the tallest letters rise
        // above the baseline; how far tails drop below it.
        struct Ink { public float ascent, tall, tallMark, tail, tailMark; }
        static readonly Dictionary<Font, Ink> s_ink = new Dictionary<Font, Ink>();
        static readonly Ink TypicalInk = new Ink { ascent = 1f, tall = 0.74f, tallMark = 0.8f, tail = 0.22f, tailMark = 0.26f }; // (if the font can't say)

        static Ink InkOf(Font font)
        {
            if (font == null) return TypicalInk;
            if (s_ink.TryGetValue(font, out var ink)) return ink;
            ink = TypicalInk;
            if (font.dynamic)
            {
                const int probe = 64;
                font.RequestCharactersInTexture("Hldbk(|gjpqy", probe, FontStyle.Normal);
                float tall = 0f, tallMark = 0f, tail = 0f, tailMark = 0f;
                // (A glyph's box in the font texture is a pixel bigger all round than its ink.)
                foreach (char c in "Hldbk(|gjpqy")
                {
                    if (!font.GetCharacterInfo(c, out var ci, probe, FontStyle.Normal)) continue;
                    bool mark = c == '(' || c == '|';
                    if (mark) { tallMark = Mathf.Max(tallMark, ci.maxY - 1); tailMark = Mathf.Max(tailMark, -(ci.minY + 1)); }
                    else { tall = Mathf.Max(tall, ci.maxY - 1); tail = Mathf.Max(tail, -(ci.minY + 1)); }
                }
                if (tall > 0f) ink.tall = tall / probe;
                if (tail > 0f) ink.tail = tail / probe;
                ink.tallMark = Mathf.Max(ink.tall, tallMark / probe);
                ink.tailMark = Mathf.Max(ink.tail, tailMark / probe);
                if (font.fontSize > 0 && font.ascent > 0) ink.ascent = font.ascent / (float)font.fontSize;
            }
            s_ink[font] = ink;
            return ink;
        }

        // ---------------- Reports (the Editor) ----------------

        static void Report(Rect r, GUIContent content, Vector2 need, int size, int fit, string shortened, bool wrapped)
        {
            string where = Where(out _);
            // (Each place once per language: a translation can be the one that doesn't fit.)
            int lang = Loc.Current;
            if (!s_seen.Add(lang == 0 ? where : where + "#" + lang)) return;
            string text = content.text.Replace("\n", " / ");
            if (text.Length > 140) text = text.Substring(0, 140) + "…";
            string report = $"{where}  \"{text}\"  (needs {need.x:0}×{need.y:0}, box {r.width:0}×{r.height:0}, size {size}, drawn at {fit}{(wrapped ? " on two lines" : "")}{(shortened != null ? $", shortened to \"{shortened}\"" : "")})";
            if (lang != 0) report = "[" + Loc.Names[lang] + "] " + report;
            Reports.Add(report);
            // (In English every misfit is a layout to fix, so it's logged. Translations run longer: theirs are only listed.)
            if (lang == 0) Debug.LogWarning("[Lenticular] Text doesn't fit its box (drawn smaller): " + report);
        }

        // The first two places outside this file and PadNav on the way here: "File.cs:12 < File.cs:345".
        static string Where(out long id)
        {
            var trace = new System.Diagnostics.StackTrace(2, true);
            var sb = new System.Text.StringBuilder();
            id = 17; int taken = 0;
            for (int i = 0; i < trace.FrameCount && taken < 2; i++)
            {
                var f = trace.GetFrame(i);
                var m = f.GetMethod();
                if (m == null || m.DeclaringType == typeof(TextFit) || m.DeclaringType == typeof(PadNav)) continue;
                string file = f.GetFileName();
                if (string.IsNullOrEmpty(file)) continue;
                if (taken > 0) sb.Append(" < ");
                sb.Append(System.IO.Path.GetFileName(file)).Append(':').Append(f.GetFileLineNumber());
                taken++;
            }
            return taken == 0 ? "?" : sb.ToString();
        }

        static void NoteSite()
        {
            // Cheap first (no file names): only a place not seen before is looked up in full.
            var trace = new System.Diagnostics.StackTrace(2, false);
            long id = 17; int taken = 0;
            for (int i = 0; i < trace.FrameCount && taken < 2; i++)
            {
                var f = trace.GetFrame(i);
                var m = f.GetMethod();
                if (m == null || m.DeclaringType == typeof(TextFit) || m.DeclaringType == typeof(PadNav)) continue;
                id = unchecked(id * 1000003 + m.MetadataToken * 65599L + f.GetILOffset());
                taken++;
            }
            if (!s_siteIds.Add(id)) return;
            Sites.Add(Where(out _));
        }
    }
}
