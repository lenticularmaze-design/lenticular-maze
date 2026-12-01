using System.Text;

namespace Lenticular
{
    /// <summary>
    /// Keeps text the game makes up (bot gamertags, private lobby codes) free of slurs, hate symbols
    /// and swearing. It looks for blocked words anywhere in the text, after undoing look-alike digits
    /// (4→a, 3→e, 0→o, 5→s...) and ignoring separators, so "N_4Z1" or "Fu.ck" are still caught.
    /// It errs on the side of blocking: anything flagged is simply generated again.
    /// </summary>
    public static class ContentFilter
    {
        // Blocked anywhere in any text (lower case, letters only).
        static readonly string[] Words =
        {
            // Slurs and hate
            "nigg", "nigga", "niga", "negro", "faggot", "fag", "dyke", "tranny", "retard", "spic", "chink", "gook",
            "kike", "wetback", "coon", "beaner", "raghead", "towelhead", "homo", "kkk", "nazi", "hitler", "heil",
            "sieg", "reich", "ss88", "aryan", "rahowa", "isis", "jihad", "lynch", "genocide", "holocaust",
            // Sexual
            "rape", "rapist", "pedo", "molest", "porn", "sex", "anal", "anus", "penis", "vagina", "pussy", "cock",
            "dick", "cum", "jizz", "semen", "dildo", "orgy", "boob", "tits", "nude", "horny", "milf", "slut", "whore",
            "thot", "twat", "wank", "nsfw", "incest",
            // Swearing and abuse
            "fuck", "fuk", "fuq", "shit", "cunt", "bitch", "bastard", "ass", "piss", "kys", "suicide", "killyourself",
            "wtf", "stfu", "gtfo",
            // Vowel-less forms (what a random code can spell)
            "fck", "fkn", "fkr", "fgt", "fggt", "ngr", "ngg", "nggr", "cnt", "kunt", "sht", "btch", "bch",
            "dck", "cck", "pss", "pssy", "prn", "sxy", "twt", "wnk", "slt", "whr", "pdo",
        };

        // Extra short ones blocked only in codes (they'd wrongly catch names like "Jess" or "Moss").
        static readonly string[] CodeOnly = { "ss", "hh", "fk", "fu", "dk", "kms", "jw" };

        // Number strings with hate or sexual meanings, checked on the raw digits.
        static readonly string[] Numbers = { "88", "69", "666", "420", "1488", "14", "187" };

        /// <summary>Is this generated text safe to show? (isCode: a lobby code, which also blocks very short combinations.)</summary>
        public static bool IsClean(string text, bool isCode = false)
        {
            if (string.IsNullOrEmpty(text)) return true;

            var letters = new StringBuilder(text.Length);
            var digits = new StringBuilder();
            foreach (char raw in text)
            {
                char ch = char.ToLowerInvariant(raw);
                if (ch >= '0' && ch <= '9') digits.Append(ch);
                else if (digits.Length > 0 && digits[digits.Length - 1] != ' ') digits.Append(' ');
                char l = Unleet(ch);
                if (l >= 'a' && l <= 'z') letters.Append(l);
            }

            string s = letters.ToString();
            string collapsed = Collapse(s); // "fuuuck" -> "fuck"
            foreach (var w in Words)
                if (s.Contains(w) || collapsed.Contains(w)) return false;
            if (isCode)
                foreach (var w in CodeOnly)
                    if (s.Contains(w)) return false;

            // Numbers only matter in codes and as whole runs in names ("Otter88", "jake_420"), not inside years.
            string d = digits.ToString();
            foreach (var run in d.Split(' '))
            {
                if (run.Length == 0) continue;
                foreach (var n in Numbers)
                {
                    if (n == "14" || n == "187") { if (run == n) return false; continue; } // too common to block inside other numbers
                    if (run.Contains(n)) return false;
                }
            }
            return true;
        }

        static char Unleet(char ch) => ch switch
        {
            '0' => 'o', '1' => 'i', '2' => 'z', '3' => 'e', '4' => 'a', '5' => 's', '6' => 'g', '7' => 't', '8' => 'b', '9' => 'g',
            '@' => 'a', '$' => 's', '!' => 'i', '|' => 'l', '+' => 't',
            _ => ch,
        };

        static string Collapse(string s)
        {
            var sb = new StringBuilder(s.Length);
            foreach (char c in s)
                if (sb.Length == 0 || sb[sb.Length - 1] != c) sb.Append(c);
            return sb.ToString();
        }
    }
}
