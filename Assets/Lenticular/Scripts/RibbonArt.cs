using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The accolade ribbons: a military style service ribbon for every title, painted once into a
    /// texture (woven stripes, fabric shading, metal devices) and cached.
    ///
    /// Devices show how hard a title was: none for first steps, then bronze, silver and gold stars,
    /// gold medallions, and platinum medallions with a laurel wreath (and twinkles) for the hardest.
    /// Series share a ribbon and climb in devices (Wanderer one bronze star, Pathfinder two silver,
    /// Labyrinthine three gold). Some devices say what the title is for: bolts for the speed titles,
    /// a key for Keymaster, a globe for World Traveler, a heart, a moon, a hole...
    ///
    /// Monthly challenge ribbons have a style per month (its colours, its emblem scattered through
    /// the weave and on an enamel medallion: a snowflake for January, a heart for February...), a year
    /// pin on the left and a pin on the right for the award: ALL 4 for finishing the month, or the
    /// placing (TOP 50%, TOP 10%, TOP 10, 1ST) in bronze, silver, gold or platinum.
    /// Founder is its own: precious-metal lenticular bands, a platinum medallion in a gold wreath.
    /// </summary>
    public static class RibbonArt
    {
        public const float W = 240f, H = 64f;   // the design's units (a ribbon is drawn at this aspect)
        const int Px = 2;                       // texture pixels per unit

        static readonly Color Bronze = new Color(0.80f, 0.52f, 0.27f), Silver = new Color(0.80f, 0.82f, 0.87f),
            Gold = new Color(1f, 0.79f, 0.30f), Platinum = new Color(0.78f, 0.83f, 0.90f), RoseGold = new Color(0.96f, 0.66f, 0.60f),
            Pewter = new Color(0.64f, 0.66f, 0.71f), Brass = new Color(0.86f, 0.66f, 0.3f);
        static readonly Color White = new Color(0.95f, 0.95f, 0.92f), Black = new Color(0.07f, 0.07f, 0.09f),
            Navy = new Color(0.10f, 0.14f, 0.36f), Red = new Color(0.72f, 0.10f, 0.12f), FabricGold = new Color(0.92f, 0.72f, 0.26f);
        static readonly Vector2 Light = new Vector2(-0.6f, -0.8f);   // towards the light (up and left; y is down)

        // (English here; a ribbon's pin shows it in the language in use: see Draw.)
        public static readonly string[] TierText = { "4/4", Loc.Mark("TOP 50%"), Loc.Mark("TOP 10%"), Loc.Mark("TOP 10"), Loc.Mark("1ST") };

        struct Label { public Rect rect; public string text; public Color color; public float size; }

        sealed class Art
        {
            public Texture2D tex;
            public readonly List<Label> labels = new List<Label>();
            public int sparkles;   // twinkles drawn over it
            public bool sheen;     // a glint sweeping across
            public bool weaver;    // Dimension Weaver: the lens strips shift as you look (see WeaverShift)
        }

        static readonly Dictionary<string, Art> s_cache = new Dictionary<string, Art>();
        static int s_frame = -1;
        static readonly System.Diagnostics.Stopwatch s_spent = new System.Diagnostics.Stopwatch();
        static Texture2D s_spark, s_sheen;
        static GUIStyle s_text;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            foreach (var a in s_cache.Values) if (a.tex != null) UnityEngine.Object.Destroy(a.tex);
            s_cache.Clear();
            s_spark = null; s_sheen = null; s_text = null; s_frame = -1;
        }

        // ---------------- Drawing ----------------

        /// <summary>Draw the ribbon for a title (day = when it was earned: monthly ribbons show its year).</summary>
        public static void Draw(Rect r, string id, int day)
        {
            var art = Get(id, day);
            var old = GUI.color;
            if (art == null)
            {
                // Still being painted (only a few are made each frame): a plain bar for a moment.
                GUI.color = old * PlayerTitles.ColorOf(id);
                GUI.DrawTexture(r, Texture2D.whiteTexture);
                GUI.color = old;
                return;
            }
            GUI.DrawTexture(r, art.tex, ScaleMode.StretchToFill, true);
            if (art.labels.Count > 0)
            {
                if (s_text == null)
                    s_text = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0), wordWrap = false };
                foreach (var l in art.labels)
                {
                    var lr = new Rect(r.x + l.rect.x / W * r.width, r.y + l.rect.y / H * r.height, l.rect.width / W * r.width, l.rect.height / H * r.height);
                    string text = Loc.T(l.text); // (the placing pin's words, translated; a year or "1/1" comes back as it is)
                    // Shrink to fit inside its pin (the rect is the pin's inside, less a margin).
                    int size = Mathf.Max(6, Mathf.RoundToInt(l.size * r.height / H));
                    s_text.fontSize = size;
                    while (size > 6 && s_text.CalcSize(new GUIContent(text)).x > lr.width) s_text.fontSize = --size;
                    s_text.normal.textColor = new Color(0f, 0f, 0f, 0.7f * old.a);
                    TextFit.Label(new Rect(lr.x + 1f, lr.y + 1f, lr.width, lr.height), text, s_text);
                    s_text.normal.textColor = new Color(l.color.r, l.color.g, l.color.b, old.a);
                    TextFit.Label(lr, text, s_text);
                }
            }
            if (Event.current.type != EventType.Repaint) return;
            if (art.weaver) WeaverShift(r);
            if (art.sheen) Sheen(r, id);
            if (art.sparkles > 0) Sparkles(r, id, art.sparkles);
            GUI.color = old;
        }

        static void Sheen(Rect r, string id)
        {
            if (s_sheen == null)
            {
                s_sheen = new Texture2D(32, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int x = 0; x < 32; x++)
                {
                    float u = (x + 0.5f) / 32f * 2f - 1f;
                    s_sheen.SetPixel(x, 0, new Color(1f, 1f, 1f, Mathf.Pow(1f - u * u, 2f)));
                }
                s_sheen.Apply();
            }
            float t = (Time.unscaledTime * 0.32f + Hash01(id.GetHashCode(), 7, 1)) % 1.8f;   // one pass, then a pause
            if (t > 1.2f) return;
            var old = GUI.color;
            GUI.BeginClip(r);
            GUI.color = new Color(1f, 1f, 1f, 0.32f * old.a);
            float bw = r.width * 0.16f;
            GUI.DrawTexture(new Rect(-bw + t / 1.2f * (r.width + bw), 0f, bw, r.height), s_sheen);
            GUI.EndClip();
            GUI.color = old;
        }

        static void Sparkles(Rect r, string id, int n)
        {
            if (s_spark == null)
            {
                const int S = 32;
                s_spark = new Texture2D(S, S, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = (x + 0.5f) / S * 2f - 1f, v = (y + 0.5f) / S * 2f - 1f;
                        float star = Mathf.Clamp01(1f - Mathf.Abs(u) * Mathf.Abs(v) * 28f - (u * u + v * v) * 0.9f);
                        float glow = Mathf.Clamp01(1f - Mathf.Sqrt(u * u + v * v) * 2.2f) * 0.5f;
                        s_spark.SetPixel(x, y, new Color(1f, 1f, 0.96f, Mathf.Clamp01(star + glow)));
                    }
                s_spark.Apply();
            }
            var old = GUI.color;
            int seed = id.GetHashCode();
            float now = Time.unscaledTime;
            for (int i = 0; i < n; i++)
            {
                float phase = now * 0.7f + Hash01(seed, i, 99);
                int cycle = Mathf.FloorToInt(phase);
                float a = Mathf.Pow(Mathf.Max(0f, Mathf.Sin((phase - cycle) * Mathf.PI)), 3f);
                if (a < 0.02f) continue;
                float x = r.x + r.width * (0.06f + 0.88f * Hash01(seed, i, cycle));
                float y = r.y + r.height * (0.12f + 0.76f * Hash01(seed, i + 31, cycle));
                float s = r.height * (0.26f + 0.16f * Hash01(seed, i + 57, cycle)) * (0.6f + 0.4f * a);
                GUI.color = new Color(1f, 1f, 1f, a * old.a);
                GUI.DrawTexture(new Rect(x - s * 0.5f, y - s * 0.5f, s, s), s_spark);
            }
            GUI.color = old;
        }

        static float Hash01(int a, int b, int c)
        {
            unchecked
            {
                uint h = (uint)a * 0x9E3779B1u ^ (uint)b * 0x85EBCA77u ^ (uint)c * 0xC2B2AE3Du;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        // ---------------- Making ----------------

        static bool MonthlyParts(string id, int day, out int calMonth, out int year, out int tier)
        {
            calMonth = 0; year = 0; tier = 0;
            if (id == null) return false;
            if (id.StartsWith("mr") && PlayerTitles.TryGet(id, out var t) && t.tier > 0 && int.TryParse(id.Substring(4), out int month))
            {
                calMonth = ChallengeMazes.CalendarMonth(month); year = month / 12; tier = t.tier;
                return true;
            }
            if (id.StartsWith("month") && int.TryParse(id.Substring(5), out calMonth) && calMonth >= 1 && calMonth <= 12)
            {
                year = (day >= 0 ? ChallengeMazes.DayStart(day) : ChallengeMazes.UtcNow).Year;
                return true;
            }
            return false;
        }

        static Art Get(string id, int day)
        {
            id = id ?? "";
            string key = MonthlyParts(id, day, out _, out int year, out _) ? id + "|" + year : id;
            if (s_cache.TryGetValue(key, out var art) && art.tex != null) return art;
            // Painting one takes a few milliseconds, so only ~8 ms of them a frame (the rest show plain for a moment).
            if (Time.frameCount != s_frame) { s_frame = Time.frameCount; s_spent.Reset(); }
            if (s_spent.ElapsedMilliseconds >= 8) return null;
            s_spent.Start();
            art = Make(id, day);
            s_spent.Stop();
            s_cache[key] = art;
            return art;
        }

        static Art Make(string id, int day)
        {
            var cv = new Canvas((int)W * Px, (int)H * Px);
            var art = new Art();
            Design(cv, art, id, day);
            var tex = new Texture2D(cv.w, cv.h, TextureFormat.RGBA32, true)
            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 2, hideFlags = HideFlags.HideAndDontSave };
            tex.SetPixels(cv.px);
            tex.Apply(true, true);
            art.tex = tex;
            return art;
        }

        /// <summary>Paint a title's ribbon (or, while making an achievement icon, its medal; see <see cref="AchievementIcon"/>).</summary>
        static void Design(Canvas cv, Art art, string id, int day)
        {
            var t = PlayerTitles.ColorOf(id);
            var c = new Vector2(W * 0.5f, H * 0.5f);
            var navy = Navy;

            if (MonthlyParts(id, day, out int calMonth, out int year, out int tier)) Monthly(cv, art, calMonth, year, tier);
            else switch (id)
            {
                // Solving mazes: one ribbon, more stars as the count climbs.
                case "rookie": Bg(cv, "N12 W3 T45", t, navy); break;
                case "wanderer": Bg(cv, "N12 W3 T45", t, navy); Stars(cv, 1, Bronze); break;
                case "pathfinder": Bg(cv, "N12 W3 T45", t, navy); Stars(cv, 2, Silver); break;
                case "labyrinthine": Bg(cv, "N12 W3 T45", t, navy); Stars(cv, 3, Gold); art.sparkles = 1; break;

                // Dimensions: lenticular bands (five for Shifter, nine for the 9-dimension titles).
                case "shifter": Bg(cv, "D8 W2 T5 L5 T2.5", t, navy); break;
                case "ninefold": Bg(cv, "D8 W2 T4 L4 T4 L4 T2", t, navy); break;
                case "centurion": Bg(cv, "D8 W2 T4 L4 T4 L4 T2", t, navy); Stars(cv, 1, Silver); break;
                case "marathoner": Bg(cv, "D8 W2 T4 L4 T4 L4 T2", t, navy); Stars(cv, 1, Gold); break;
                case "dimensionhopper": Bg(cv, "D8 W2 T4 L4 T4 L4 T2", t, navy); Medal(cv, c, 22f, Gold, Gem.Round, t); break;

                case "giantslayer": Bg(cv, "T8 K4 T8 W2 D38", t, navy); break;

                // Difficulty: a red thread at the edges, climbing to a platinum wreath.
                case "hardened": Bg(cv, "K6 R4 W2 T38", t, navy); Stars(cv, 1, Silver); break;
                case "expert": Bg(cv, "K6 R4 W2 T38", t, navy); Stars(cv, 1, Gold); break;
                case "master": Bg(cv, "K6 R4 W2 T38", t, navy); Stars(cv, 2, Gold); break;
                case "grandmaster": Bg(cv, "K6 R4 W2 T38", t, navy); Medal(cv, c, 22f, Platinum, Gem.Round, t, Gold); art.sparkles = 3; break;

                // Shapes.
                case "shapeshifter": Bg(cv, "K4 T8 W2 L8 W2 D8 W2 T16", t, navy); Stars(cv, 1, Bronze); break;
                case "geometer": Bg(cv, "K4 T8 W2 L8 W2 D8 W2 T16", t, navy); Medal(cv, c, 22f, Gold, Gem.Round, t); break;

                // Maze skins: an ocean edge, the globe for the full set.
                case "globetrotter": Bg(cv, "A10 G2 T14 A4 T20", t, new Color(0.08f, 0.28f, 0.55f)); Stars(cv, 1, Silver); break;
                case "artcollector": Bg(cv, "A10 G2 T14 A4 T20", t, new Color(0.42f, 0.13f, 0.2f)); Stars(cv, 2, RoseGold); break;
                case "worldtraveler": Bg(cv, "A10 G2 T14 A4 T20", t, new Color(0.08f, 0.28f, 0.55f)); Medal(cv, c, 22f, Platinum, Gem.Globe, t, Gold); art.sparkles = 3; break;

                // Modes.
                case "challenger": Bg(cv, "K8 T10 W2 T30", t, navy); Stars(cv, 1, Silver); break;
                case "hardcore": Bg(cv, "K8 R6 K2 T34", t, navy); Stars(cv, 1, Gold); break;
                case "keymaster": Bg(cv, "N8 G2 T40", t, navy); Key(cv, c, Gold); break;
                case "unbreakable": Bg(cv, "K6 W2 N8 T34", t, navy); Medal(cv, c, 22f, Platinum, Gem.Round, t, Platinum); art.sparkles = 3; break;

                // Speed: chequered flag edges and a bolt.
                case "speedrunner": Bg(cv, "Q8 K2 T40", t, navy); Bolt(cv, c, 15f, Bronze); break;
                case "blitz": Bg(cv, "Q8 K2 T40", t, navy); Bolt(cv, c, 15f, Silver); break;
                case "lightning": Bg(cv, "Q8 K2 T40", t, navy); Bolt(cv, c + new Vector2(-13f, 0f), 15f, Gold); Bolt(cv, c + new Vector2(13f, 0f), 15f, Gold); art.sparkles = 1; break;

                // Precision.
                case "minimalist": Bg(cv, "W8 K1 T41", t, navy); Stars(cv, 1, Silver); break;
                case "perfectionist": Bg(cv, "W8 K1 T41", t, navy); Medal(cv, c, 22f, Gold, Gem.Round, t); break;
                case "surefooted": Bg(cv, "D10 W2 T38", t, navy); Stars(cv, 1, Gold); break;
                case "recordbreaker": Bg(cv, "K6 T10 W3 T31", t, navy); Stars(cv, 1, Silver); break;

                // Racing.
                case "racer": Bg(cv, "Q10 W2 T38", t, navy); break;
                case "podiumregular": Bg(cv, "Q10 W2 T38", t, navy); Stars(cv, 1, Silver); break;
                case "champion": Bg(cv, "Q10 W2 T38", t, navy); Stars(cv, 2, Gold); break;
                case "grandchampion": Bg(cv, "Q10 W2 T38", t, navy); Medal(cv, c, 22f, Platinum, Gem.Round, Gold, Gold); art.sparkles = 3; break;
                case "diamond": Bg(cv, "N8 W2 T40", t, navy); Medal(cv, c, 22f, Gold, Gem.Diamond, t); art.sparkles = 1; break;
                case "prismatic": Bg(cv, "K4 W2 S44", t, navy); Medal(cv, c, 22f, Platinum, Gem.Prism, t, Platinum); art.sparkles = 3; break;

                // Daily challenge: gold edges (a challenge ribbon). Streaks, totals, fewest shifts.
                case "onaroll": Bg(cv, "G2 A10 W2 T36", t, new Color(0.12f, 0.2f, 0.42f)); break;
                case "weekwarrior": Bg(cv, "G2 A10 W2 T36", t, new Color(0.12f, 0.2f, 0.42f)); Stars(cv, 1, Bronze); break;
                case "ironwill": Bg(cv, "G2 A10 W2 T36", t, new Color(0.12f, 0.2f, 0.42f)); Stars(cv, 1, Gold); break;
                case "unstoppable": Bg(cv, "G2 A10 W2 T36", t, new Color(0.12f, 0.2f, 0.42f)); Medal(cv, c, 22f, Platinum, Gem.Round, t, Gold); art.sparkles = 3; break;
                case "regular": Bg(cv, "G2 T10 W2 A6 W2 T28", t, new Color(0.35f, 0.2f, 0.08f)); Stars(cv, 1, Bronze); break;
                case "devotee": Bg(cv, "G2 T10 W2 A6 W2 T28", t, new Color(0.35f, 0.08f, 0.3f)); Stars(cv, 1, Silver); break;
                case "dailylegend": Bg(cv, "G2 T10 W2 A6 W2 T28", t, new Color(0.4f, 0.22f, 0.05f)); Medal(cv, c, 22f, Platinum, Gem.Round, Gold, Gold); art.sparkles = 3; break;
                case "precise": Bg(cv, "G2 K4 T14 W2 T28", t, navy); Stars(cv, 1, Bronze); break;
                case "flawless": Bg(cv, "G2 K4 T14 W2 T28", t, navy); Stars(cv, 1, Gold); break;
                case "immaculate": Bg(cv, "G2 K4 T14 W2 T28", new Color(0.86f, 0.9f, 0.96f), navy); Medal(cv, c, 22f, Platinum, Gem.Round, new Color(0.75f, 0.95f, 1f), Platinum); art.sparkles = 3; break;

                // Secrets: each with its own emblem.
                case "sweetheart": Bg(cv, "R8 W2 T40", t, navy); HeartShape(cv, c, 13f, Gold, true); break;
                case "nightowl": Bg(cv, "K8 N10 T32", t, navy); Crescent(cv, c, 13f, Silver); break;
                case "photofinish": Bg(cv, "Q10 K2 T38", t, navy); Starburst(cv, c, 15f, Silver); break;
                case "dejavu": Bg(cv, "N6 W2 T12 L4 T26", t, navy); Rings(cv, c, Silver); break;
                case "houdini": Bg(cv, "G3 K2 V45", t, navy); Medal(cv, c, 20f, Gold, Gem.Keyhole, Black); break;
                case "butterfingers": Bg(cv, "K6 T14 W2 T28", t, navy); Hole(cv, c, 12f, Bronze); break;
                // Infected (the zombies win): hazard tape round blood red and rotten green; the horde shambling across a gold medallion.
                case "thehorde":
                    Bg(cv, "H8 K2 A5 K1 T34", new Color(0.33f, 0.46f, 0.24f), new Color(0.5f, 0.05f, 0.07f));
                    Medal(cv, c, 22f, Gold, Gem.Horde, Black, Gold);
                    art.sparkles = 2;
                    break;
                // Coin Rush: banknote green with gold edges and rows of gold coins; a gold dollar on green enamel.
                case "moneymoneymoney":
                    Bg(cv, "G2 K1 M10 K1 T36", new Color(0.16f, 0.52f, 0.28f), navy);
                    Medal(cv, c, 22f, Gold, Gem.Dollar, new Color(0.1f, 0.42f, 0.2f), Gold);
                    art.sparkles = 3;
                    break;
                // Key Heist: dark iron with brass edges and rows of brass keyholes; crossed keys on a brass medallion.
                case "locksmith":
                    Bg(cv, "G2 K1 Y11 K1 T35", new Color(0.2f, 0.21f, 0.24f), navy);
                    Medal(cv, c, 22f, Brass, Gem.CrossedKeys, new Color(0.16f, 0.15f, 0.17f), Brass);
                    art.sparkles = 3;
                    break;
                // King of the Dimension: royal purple velvet with ermine and gold edges, a crown on purple enamel.
                case "dimensionalroyalty":
                    Bg(cv, "G2 E9 G2 V37", new Color(0.46f, 0.16f, 0.72f), navy);
                    Medal(cv, c, 22f, Gold, Gem.Crown, new Color(0.36f, 0.1f, 0.6f), Gold);
                    art.sparkles = 3;
                    break;
                // Collapse: the nine dimensions falling away into the dark, and one figure on the last ledge.
                case "lastfoothold":
                    Bg(cv, "G2 K1 C26 K2 T21", new Color(0.16f, 0.13f, 0.2f), navy);
                    Medal(cv, c, 22f, Gold, Gem.Foothold, Black, Gold);
                    art.sparkles = 2;
                    break;
                // Hot Potato: charcoal with orange-red edges and a braided fuse running down each side; a lit bomb on red enamel.
                case "bombproof":
                    Bg(cv, "B3 K9 U6 K5 T22", t, default, new Color(0.92f, 0.3f, 0.12f));
                    Medal(cv, c, 22f, Gold, Gem.Bomb, new Color(0.46f, 0.09f, 0.05f), Gold);
                    art.sparkles = 2;
                    break;
                // Thin Ice: glacier blue cracked with white, frosted silver edges; one figure on a cracked ice tile.
                case "featherweight":
                    Bg(cv, "B3 W1 I38", t, default, Silver);
                    Medal(cv, c, 22f, Platinum, Gem.IceTile, new Color(0.1f, 0.26f, 0.52f), Platinum);
                    art.sparkles = 2;
                    break;
                // Trails: night black with thin neon trail-lines in the title's colour and a spectrum edge; a glowing trail turning across a grid.
                case "trailblazer":
                    Bg(cv, "S2 K5 T1 K3 T1 K16", t, default);
                    Medal(cv, c, 22f, Silver, Gem.Trail, new Color(0.03f, 0.11f, 0.11f), Silver);
                    art.sparkles = 2;
                    break;
                // Party Night: midnight purple scattered with confetti in the dimension colours, gold edges; a disco ball.
                case "lifeoftheparty":
                    Bg(cv, "G2 A2 F38", t, new Color(0.16f, 0.06f, 0.3f));
                    Medal(cv, c, 22f, Gold, Gem.DiscoBall, new Color(0.34f, 0.1f, 0.58f), Gold);
                    art.sparkles = 3;
                    break;
                // Close Shave (secret): the fuse braid on black and red; a bomb whose spark is already at the cap.
                case "closeshave":
                    Bg(cv, "B2 K4 U8 K3 R25", t, default, new Color(0.95f, 0.45f, 0.12f));
                    Medal(cv, c, 22f, Silver, Gem.ShortFuse, new Color(0.3f, 0.05f, 0.04f), Silver);
                    art.sparkles = 2;
                    break;
                // Never Still (secret): cracked ice with a navy thread; a runner who never stops.
                case "neverstill":
                    Bg(cv, "B2 W1 I12 N3 I22", t, default, Silver);
                    Medal(cv, c, 22f, Silver, Gem.Runner, new Color(0.12f, 0.34f, 0.6f), Silver);
                    art.sparkles = 2;
                    break;
                // Clean Sweep (secret): gold bands through the confetti; a gold broom in a gold wreath.
                case "cleansweep":
                    Bg(cv, "G3 F14 G2 F22", t, new Color(0.18f, 0.06f, 0.32f));
                    Medal(cv, c, 22f, Gold, Gem.Broom, new Color(0.34f, 0.1f, 0.58f), Gold);
                    art.sparkles = 4; art.sheen = true;
                    break;
                // The Minotaur: terracotta with a gold Greek-key meander (the Labyrinth); Ariadne's thread on a spool.
                case "theseus":
                    Bg(cv, "G2 A3 Z30 A5", t, new Color(0.55f, 0.18f, 0.1f));
                    Medal(cv, c, 22f, Gold, Gem.Spool, new Color(0.42f, 0.1f, 0.08f), Gold);
                    art.sparkles = 3;
                    break;
                // Ariadne (secret): ivory with red thread-stripes and the gold meander; a ball of red yarn, its end trailing.
                case "ariadne":
                    Bg(cv, "G2 W4 R1 W2 R1 Z22 W4", t, new Color(0.93f, 0.9f, 0.82f));
                    Medal(cv, c, 22f, Gold, Gem.Yarn, new Color(0.95f, 0.9f, 0.8f), Gold);
                    art.sparkles = 3;
                    break;
                // The Great Escape: dawn sky blue to gold with the meander; an open door spilling light.
                case "thegreatescape":
                    Bg(cv, "G2 L4 T6 Z24", t, new Color(0.14f, 0.24f, 0.5f));
                    Medal(cv, c, 22f, Silver, Gem.OpenDoor, new Color(0.12f, 0.16f, 0.3f), Silver);
                    art.sparkles = 2;
                    break;
                // Beast of the Labyrinth: blood red and black with the meander; the bull's head.
                case "beastofthelabyrinth":
                    Bg(cv, "K3 R3 Z24 K3 R7", t, new Color(0.3f, 0.04f, 0.04f));
                    Medal(cv, c, 22f, Bronze, Gem.BullHead, new Color(0.12f, 0.08f, 0.07f), Gold);
                    art.sparkles = 2;
                    break;
                // Prop Hunt: theatre teal and plum stripes; a white mask.
                case "masterofdisguise":
                    Bg(cv, "N2 T7 A4 T7 A4 T16", t, new Color(0.36f, 0.14f, 0.42f));
                    Medal(cv, c, 22f, Silver, Gem.Mask, new Color(0.08f, 0.38f, 0.36f), Silver);
                    art.sparkles = 2;
                    break;
                // Eagle Eye (secret): gold and black; an eye with a golden iris.
                case "eagleeye":
                    Bg(cv, "G2 K3 T8 K2 T25", t, navy);
                    Medal(cv, c, 22f, Gold, Gem.Eye, new Color(0.08f, 0.1f, 0.2f), Gold);
                    art.sparkles = 3;
                    break;
                // Infected: hazard-tape edges round the quarantine green, and one figure still standing.
                case "lastmanstanding":
                    Bg(cv, "H9 K2 A5 K1 T33", new Color(0.36f, 0.72f, 0.22f), new Color(0.12f, 0.3f, 0.1f));
                    Medal(cv, c, 22f, Gold, Gem.Figure, Black, Gold);
                    art.sparkles = 2;
                    break;

                case PlayerTitles.FounderId:
                    Bg(cv, "K2 G4 W1 P43", t, navy);
                    Star(cv, new Vector2(c.x - 50f, c.y), 9f, Gold);
                    Star(cv, new Vector2(c.x + 50f, c.y), 9f, Gold);
                    Medal(cv, c, 22f, Platinum, Gem.Star, Gold, Gold);
                    art.sparkles = 5; art.sheen = true;
                    break;

                case PlayerTitles.CreatorId: Weaver(cv, art); break;

                default: Bg(cv, "N10 W2 T38", t, navy); break;
            }
        }

        // ---------------- Dimension Weaver: one of one ----------------

        const float WeaverCardX = 14f, WeaverCardY = 10f;   // the lenticular card's inset from the ribbon's edges

        /// <summary>
        /// The creator's ribbon (one of one): black lacquer between bars of mirror-polished gold; across it a
        /// lenticular card of nine slanted lens strips, one per dimension, each with a tiny maze in it and fine
        /// lens ridges, split by gold threads; a polished gold medallion in the middle with a maze glyph on
        /// black enamel; a gold diamond on the left and a gold "1/1" plate on the right, like a numbered print.
        /// The gold is graded like a real reflection (see PlayerTitles.ReflectiveGold), and the lens strips
        /// shift as you look (WeaverShift).
        /// </summary>
        static void Weaver(Canvas cv, Art art)
        {
            var c = new Vector2(W * 0.5f, H * 0.5f);
            float x0 = WeaverCardX, x1 = W - WeaverCardX, y0 = WeaverCardY, y1 = H - WeaverCardY;
            const float slant = 0.32f;
            float sw = (x1 - x0) / 9f;
            // A piece of gold jewellery in a shape: rounded over a bevel this wide in from its edge (gem: flat
            // facets instead), lit as solid metal; v0..v1 is the piece's top and bottom (its own reflection).
            void Gold(Vector2 at, float half, Func<Vector2, float> sdf, float bevel, float v0, float v1, bool gem = false, bool sunk = false) =>
                cv.Paint(at, half, sdf, (p, d) => Jewel(sdf, p, d, bevel, Mathf.InverseLerp(v0, v1, p.y), gem, sunk));

            // Lacquer.
            cv.Paint(c, W, p => Box(p, c, new Vector2(W * 0.5f, H * 0.5f), 0f), (p, d) => new Color(0.035f, 0.028f, 0.04f));
            // The lens strips: nine, slanted, each a dimension's colour with its little maze and lens ridges.
            cv.Paint(c, W, p => Box(p, c, new Vector2((x1 - x0) * 0.5f, (y1 - y0) * 0.5f), 1.5f), (p, d) =>
            {
                float u = (p.x - x0 + (p.y - c.y) * slant) / sw;          // across the card, slanted, in strips
                int s = Mathf.Clamp(Mathf.FloorToInt(u), 0, 8);
                var dim = PlayerTitles.WeaverDims[s];
                float f = u - Mathf.Floor(u);
                float ridge = 0.86f + 0.14f * Mathf.Sin(f * Mathf.PI * 10f);   // the lens's fine ridges
                float side = Mathf.Lerp(0.5f, 1f, Mathf.Clamp01(Mathf.Min(f, 1f - f) * 8f));
                const float cell = 3.2f;                                      // a maze of 3.2-unit cells: each a wall right or below
                float mx = (p.x + (p.y - c.y) * slant) / cell, my = p.y / cell;
                int ix = Mathf.FloorToInt(mx), iy = Mathf.FloorToInt(my);
                bool right = Hash01(ix, iy, s + 7) < 0.5f;
                bool wall = right ? mx - ix > 0.78f : my - iy > 0.78f;
                float k = (wall ? 0.42f : 1f) * ridge * side;
                float gloss = Mathf.Clamp01(1f - (p.y - y0) / (y1 - y0) * 2.2f) * 0.32f;   // light caught along the top
                return Color.Lerp(Edge(new Color(dim.r * k, dim.g * k, dim.b * k), d, 1.2f), Color.white, gloss);
            });
            // Gold wires between the strips, each casting a little shadow.
            for (int s = 1; s < 9; s++)
            {
                float xs = x0 + s * sw;
                var a = new Vector2(xs - (y0 - c.y) * slant, y0);
                var b = new Vector2(xs - (y1 - c.y) * slant, y1);
                var sh = new Vector2(0.45f, 0.6f);
                cv.Paint((a + b) * 0.5f + sh, H * 0.5f, p => Seg(p, a + sh, b + sh, 0.6f), (p, d) => new Color(0f, 0f, 0f, 0.55f));
                Gold((a + b) * 0.5f, H * 0.5f, p => Seg(p, a, b, 0.6f), 0.6f, y0, y1);
            }
            // The rails of gold, top and bottom, rounded over.
            foreach (float bar in new[] { 0f, H - 8f })
            {
                var bc = new Vector2(c.x, bar + 4f);
                Gold(bc, W, p => Box(p, bc, new Vector2(W * 0.5f + 3f, 4f), 0f), 3.2f, bar, bar + 8f);
            }

            // The medallion: its shadow, a domed gold rim, the gold stepping down into black enamel, and a maze
            // glyph of round gold wire with a gold bead at its heart.
            var ms = c + new Vector2(0.8f, 1.2f);
            cv.Paint(ms, 26f, p => Circle(p, ms, 22f), (p, d) => new Color(0f, 0f, 0f, 0.7f));
            Gold(c, 25f, p => Circle(p, c, 21f), 5.2f, c.y - 21f, c.y + 21f);
            Gold(c, 25f, p => Circle(p, c, 16.6f), 1.4f, c.y - 16.6f, c.y + 16.6f, sunk: true);
            cv.Paint(c, 25f, p => Circle(p, c, 15.4f), (p, d) =>
            {
                float gleam = Mathf.Clamp01(1f - Mathf.Abs(p.y - (c.y - 6f)) / 5f) * 0.08f;   // a soft gleam on the enamel
                return Edge(new Color(0.05f + gleam, 0.04f + gleam, 0.07f + gleam), d, 1.6f);
            });
            void Line(Vector2 a, Vector2 b)
            {
                var sh = new Vector2(0.4f, 0.55f);
                cv.Paint((a + b) * 0.5f + sh, (b - a).magnitude * 0.5f + 2f, p => Seg(p, a + sh, b + sh, 0.85f), (p, d) => new Color(0f, 0f, 0f, 0.6f));
                Gold((a + b) * 0.5f, (b - a).magnitude * 0.5f + 2f, p => Seg(p, a, b, 0.85f), 0.85f, c.y - 13f, c.y + 13f);
            }
            float[] ring = { 4.2f, 8.2f, 12.2f };
            int[] open = { 0, 2, 1 };   // each ring's way in: top, bottom, right (a tiny maze)
            for (int i = 0; i < ring.Length; i++)
            {
                float h = ring[i];
                var corner = new[] { c + new Vector2(-h, -h), c + new Vector2(h, -h), c + new Vector2(h, h), c + new Vector2(-h, h) };
                for (int s = 0; s < 4; s++)
                {
                    var a = corner[s]; var b = corner[(s + 1) % 4];
                    if (s != open[i]) { Line(a, b); continue; }
                    var m = (a + b) * 0.5f; var dir = (b - a).normalized;
                    Line(a, m - dir * 1.9f); Line(m + dir * 1.9f, b);
                }
            }
            Gold(c, 3f, p => Circle(p, c, 1.8f), 1.8f, c.y - 1.8f, c.y + 1.8f);

            // A cut gold gem on the left (four facets); a gold "1/1" plate on the right, raised with a bevel.
            var gem = new Vector2(30f, c.y);
            Func<Vector2, float> gemShape = p => (Mathf.Abs(p.x - gem.x) + Mathf.Abs(p.y - gem.y)) * 0.7071f - 6.5f;
            var gs = new Vector2(0.8f, 1.1f);
            cv.Paint(gem + gs, 12f, p => gemShape(p - gs), (p, d) => new Color(0f, 0f, 0f, 0.65f));
            Gold(gem, 12f, gemShape, 6.5f, gem.y - 9.2f, gem.y + 9.2f, gem: true);
            var plate = new Vector2(W - 31f, c.y);
            var ps = plate + new Vector2(0.8f, 1.1f);
            cv.Paint(ps, 20f, p => Box(p, ps, new Vector2(15f, 9f), 3f), (p, d) => new Color(0f, 0f, 0f, 0.7f));
            Gold(plate, 20f, p => Box(p, plate, new Vector2(14.5f, 8.5f), 3f), 2.4f, plate.y - 8.5f, plate.y + 8.5f);
            art.labels.Add(new Label { rect = new Rect(plate.x - 13f, plate.y - 8f, 26f, 16f), text = "1/1", color = new Color(0.2f, 0.11f, 0.02f), size = 12.5f });

            art.sparkles = 6; art.sheen = true; art.weaver = true;
        }

        /// <summary>
        /// A point of gold jewellery: its surface turns away towards the shape's edge over a bevel (rounded,
        /// steepest at the edge; or a gem's flat facets), lit as solid metal by PlayerTitles.GoldJewel. Sunk:
        /// the surface turns inwards instead (the wall of a recess, as round the medallion's enamel).
        /// </summary>
        static Color Jewel(Func<Vector2, float> sdf, Vector2 p, float d, float bevel, float v, bool gem, bool sunk)
        {
            const float e = 0.12f;
            var g = new Vector2(sdf(p + new Vector2(e, 0f)) - sdf(p - new Vector2(e, 0f)), sdf(p + new Vector2(0f, e)) - sdf(p - new Vector2(0f, e)));
            if (g.sqrMagnitude > 1e-8f) g.Normalize();
            if (sunk) g = -g;
            float t = Mathf.Clamp01(-d / Mathf.Max(0.01f, bevel));               // 0 at the edge, 1 a bevel's width in
            float tilt = gem ? (t < 0.97f ? 0.62f : 0f) : Mathf.Cos(t * Mathf.PI * 0.5f) * 0.88f;
            var n = new Vector3(g.x * tilt, g.y * tilt, 0f);                      // (y down, as on the ribbon)
            n.z = Mathf.Sqrt(Mathf.Max(0.04f, 1f - n.x * n.x - n.y * n.y));
            var col = PlayerTitles.GoldJewel(n, v);
            if (!sunk && t < 0.08f) col = Color.Lerp(new Color(col.r * 0.45f, col.g * 0.45f, col.b * 0.45f), col, t / 0.08f);   // (a fine dark edge)
            return col;
        }

        /// <summary>
        /// Dimension Weaver's ribbon, live: in time with the title, every 3.4 s a band of lens strips sweeps
        /// across the card in the coming dimension's colour (leaving the medallion and plates clear).
        /// </summary>
        static void WeaverShift(Rect r)
        {
            float time = Time.unscaledTime;
            const float Cycle = 3.4f, Sweep = 1.1f;
            int k = Mathf.FloorToInt(time / Cycle);
            float ph = time - k * Cycle;
            if (ph > Sweep || Event.current.type != EventType.Repaint) return;
            var dim = PlayerTitles.WeaverDims[((k % 9) + 9) % 9];
            var card = new Rect(r.x + WeaverCardX / W * r.width, r.y + WeaverCardY / H * r.height, r.width * (1f - 2f * WeaverCardX / W), r.height * (1f - 2f * WeaverCardY / H));
            float medal = 23f / W * r.width;                     // the medallion's half-width, kept clear
            float zw = card.width * 0.3f, sw = Mathf.Max(2f, card.width / 54f);
            float zx = card.x + Mathf.Lerp(-zw, card.width, ph / Sweep);
            var old = GUI.color;
            GUI.BeginClip(card);
            int strips = Mathf.CeilToInt(zw / sw);
            for (int s = 0; s < strips; s += 2)
            {
                float x = zx + s * sw;
                if (Mathf.Abs(x + sw * 0.5f - r.center.x) < medal) continue;
                float strength = Mathf.Clamp01((1f - Mathf.Abs((s + 0.5f) / strips * 2f - 1f)) * 1.6f);
                GUI.color = new Color(Mathf.Lerp(dim.r, 1f, 0.25f), Mathf.Lerp(dim.g, 1f, 0.25f), Mathf.Lerp(dim.b, 1f, 0.25f), 0.5f * strength * old.a);
                GUI.DrawTexture(new Rect(x - card.x, 0f, sw, card.height), Texture2D.whiteTexture);
            }
            GUI.EndClip();
            GUI.color = old;
        }

        // ---------------- Steam achievement icons ----------------
        //
        // A square medal hanging from a short length of the title's ribbon, on a dark tile: the
        // same weave, metals and devices as the title's accolade ribbon. Medals carry the ribbon's
        // own medallion; titles whose ribbons have stars or an emblem get a medal of that metal with
        // the title's colour in enamel and the stars or emblem on it; plain ribbons get a bronze
        // medal with a gem in the title's colour.

        static bool s_icon;          // painting an icon, not a ribbon
        static bool s_iconBacked;    // the icon's medal is painted
        static Color s_iconTitle;    // the title's colour (for the enamel)
        const float IconUnits = 64f; // an icon is 64 units square
        static readonly Vector2 IconMedalAt = new Vector2(32f, 37f);
        const float IconMedalScale = 0.8f; // the ribbon's medallions are a bit big for a square

        /// <summary>
        /// An achievement icon (size × size pixels, bottom row first, ready for Texture2D.SetPixels):
        /// for a title id, or for a monthly placing tier (1-4) when the id is empty.
        /// </summary>
        public static Color[] AchievementIcon(string titleId, int placingTier, int size, bool twinkles = true)
        {
            var cv = new Canvas(size, size);
            var art = new Art();
            float unit = size / IconUnits;
            // The design's medal (drawn at the ribbon's centre) lands at IconMedalAt.
            var ribbonCentre = new Vector2(W * 0.5f, H * 0.5f);
            cv.scale = unit * IconMedalScale;
            cv.origin = ribbonCentre - IconMedalAt / IconMedalScale;
            s_icon = true;
            s_iconBacked = false;
            try
            {
                if (string.IsNullOrEmpty(titleId))
                {
                    // A monthly placing (any month): navy and gold, a star on the medal.
                    s_iconTitle = Gold;
                    var m = TierMetal(placingTier);
                    Bg(cv, "G2 A14 B3 T5 A30", Gold, Navy, FabricGold);
                    Medal(cv, ribbonCentre, 22f, m, Gem.None, default, placingTier >= 3 ? Gold : default);
                    Enamel(cv, ribbonCentre, 15.6f, Navy);
                    Motif(cv, 12, ribbonCentre, 10.5f, Lit(m, 1.2f), 1f);
                    art.sparkles = placingTier + 1;
                }
                else
                {
                    s_iconTitle = PlayerTitles.ColorOf(titleId);
                    Design(cv, art, titleId, -1);
                    if (!s_iconBacked) Medal(cv, ribbonCentre, 22f, Bronze, Gem.Round, s_iconTitle); // a plain ribbon
                }
                if (twinkles) IconTwinkles(cv, unit, Mathf.Min(3, art.sparkles));
            }
            finally { s_icon = false; }
            return cv.px;
        }

        /// <summary>The icon's tile and the ribbon hanging from its top edge to the medal (sampled from the real ribbon).</summary>
        static void IconDrape(Canvas cv, string spec, Color t, Color a, Color b)
        {
            s_icon = false;
            var rib = new Canvas((int)W * Px, (int)H * Px);
            Bg(rib, spec, t, a, b);
            s_icon = true;
            float unit = cv.w / IconUnits;
            float bottom = IconMedalAt.y - 4f;
            for (int y = 0; y < cv.h; y++)
                for (int x = 0; x < cv.w; x++)
                {
                    var u = new Vector2((x + 0.5f) / unit, (y + 0.5f) / unit);
                    // The tile: dark, lit a little from above, a hint of the title's colour, a soft edge.
                    float r = (u - new Vector2(32f, 26f)).magnitude / 46f;
                    var col = Color.Lerp(new Color(0.25f, 0.245f, 0.28f), new Color(0.1f, 0.095f, 0.115f), Mathf.Clamp01(r));
                    col = Color.Lerp(col, new Color(t.r * 0.4f, t.g * 0.4f, t.b * 0.4f), 0.14f);
                    float edge = Mathf.Min(Mathf.Min(u.x, IconUnits - u.x), Mathf.Min(u.y, IconUnits - u.y));
                    if (edge < 1.2f) col *= Mathf.Lerp(0.55f, 1f, edge / 1.2f);
                    // The ribbon: narrowing from the top edge down to the medal.
                    float k = Mathf.Clamp01(u.y / bottom);
                    float hw = Mathf.Lerp(15f, 10.5f, k);
                    float dx = u.x - 32f;
                    // Its shadow on the tile, just right of and below it.
                    float sd = Mathf.Abs(dx - 1.2f) - hw;
                    if (u.y < bottom + 1.5f && sd < 1.6f) col *= Mathf.Lerp(0.62f, 1f, Mathf.Clamp01(sd / 1.6f));
                    if (u.y < bottom && Mathf.Abs(dx) < hw)
                    {
                        int rx = Mathf.Clamp((int)((W * 0.5f + dx / hw * W * 0.5f) * Px), 0, rib.w - 1);
                        int ry = Mathf.Clamp((int)(u.y / bottom * H * Px), 0, rib.h - 1);
                        var f = rib.px[(rib.h - 1 - ry) * rib.w + rx];
                        float side = hw - Mathf.Abs(dx);
                        float shade = (side < 0.8f ? Mathf.Lerp(0.45f, 1f, side / 0.8f) : 1f) * Mathf.Lerp(1.05f, 0.8f, k);
                        // Anti-aliased sides.
                        float cover = Mathf.Clamp01(side * unit);
                        col = Color.Lerp(col, new Color(f.r * shade, f.g * shade, f.b * shade), cover);
                    }
                    cv.px[(cv.h - 1 - y) * cv.w + x] = new Color(col.r, col.g, col.b, 1f);
                }
        }

        /// <summary>A medal of this metal with the title's colour in enamel (for stars and emblems to sit on).</summary>
        static void IconBacking(Canvas cv, Color metal)
        {
            var c = new Vector2(W * 0.5f, H * 0.5f);
            Medal(cv, c, 22f, metal, Gem.None, default);
            Enamel(cv, c, 15.6f, Lit(s_iconTitle, 0.4f));
        }

        /// <summary>Before an emblem (bolt, key, heart...) on an icon: its medal first, and the emblem made to fit inside.</summary>
        static void IconDevice(Canvas cv, Color metal)
        {
            if (!s_icon || s_iconBacked) return;
            IconBacking(cv, metal);
            cv.Zoom(new Vector2(W * 0.5f, H * 0.5f), 0.78f);
        }

        /// <summary>Still twinkles for the grandest titles (the ribbons' sparkles don't move on Steam).</summary>
        static void IconTwinkles(Canvas cv, float unit, int n)
        {
            if (n <= 0) return;
            cv.scale = unit; cv.origin = Vector2.zero; // icon units from here
            var spots = new[] { (new Vector2(51f, 21f), 5.2f), (new Vector2(13f, 50f), 3.8f), (new Vector2(54f, 52f), 3.2f) };
            for (int i = 0; i < n; i++)
            {
                var (c, r) = spots[i];
                var cross = StarPoly(c, r, r * 0.18f, 4);
                cv.Paint(c, r * 1.4f, p => Circle(p, c, r * 0.55f), (p, d) => new Color(1f, 0.97f, 0.85f, 0.35f * Mathf.Clamp01(-d / (r * 0.55f))));
                cv.Paint(c, r + 1f, p => Poly(p, cross), (p, d) => new Color(1f, 1f, 0.94f, 1f));
            }
        }

        /// <summary>The locked look of an icon: grey and dimmed.</summary>
        public static Color[] Locked(Color[] px)
        {
            var o = new Color[px.Length];
            for (int i = 0; i < px.Length; i++)
            {
                var c = px[i];
                float l = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f;
                float v = 0.04f + l * 0.55f;
                o[i] = new Color(v, v, v * 1.03f, 1f);
            }
            return o;
        }

        // ---------------- Monthly ----------------

        /// <summary>Each month's colours: deep (the weave) and light (its emblem).</summary>
        static (Color deep, Color light) MonthColours(int m)
        {
            switch (m)
            {
                case 1: return (new Color(0.12f, 0.25f, 0.50f), new Color(0.86f, 0.95f, 1f));     // Frostbound
                case 2: return (new Color(0.50f, 0.05f, 0.15f), new Color(1f, 0.70f, 0.78f));     // Heartfire
                case 3: return (new Color(0.06f, 0.34f, 0.30f), new Color(0.82f, 1f, 0.90f));     // Windrunner
                case 4: return (new Color(0.10f, 0.18f, 0.45f), new Color(0.66f, 0.82f, 1f));     // Rainwalker
                case 5: return (new Color(0.22f, 0.46f, 0.20f), new Color(1f, 0.82f, 0.90f));     // Bloomkeeper
                case 6: return (new Color(0.80f, 0.38f, 0.05f), new Color(1f, 0.93f, 0.55f));     // Sunchaser
                case 7: return (new Color(0.55f, 0.07f, 0.03f), new Color(1f, 0.74f, 0.25f));     // Firebrand
                case 8: return (new Color(0.15f, 0.10f, 0.36f), new Color(0.90f, 0.88f, 1f));     // Stormcaller
                case 9: return (new Color(0.38f, 0.19f, 0.05f), new Color(1f, 0.74f, 0.38f));     // Harvest Moon
                case 10: return (new Color(0.12f, 0.04f, 0.20f), new Color(0.78f, 0.62f, 1f));    // Nightshade
                case 11: return (new Color(0.34f, 0.10f, 0.03f), new Color(1f, 0.58f, 0.24f));    // Emberfall
                default: return (new Color(0.10f, 0.15f, 0.36f), new Color(0.92f, 0.96f, 1f));    // Starfrost
            }
        }

        static Color TierMetal(int tier) => tier <= 0 ? Pewter : tier == 1 ? Bronze : tier == 2 ? Silver : tier == 3 ? Gold : Platinum;

        static void Monthly(Canvas cv, Art art, int month, int year, int tier)
        {
            var (deep, light) = MonthColours(month);
            var t = PlayerTitles.ColorOf(PlayerTitles.MonthlyId(month));
            var c = new Vector2(W * 0.5f, H * 0.5f);
            Bg(cv, "G2 A14 B3 T5 A30", t, deep, light);
            if (s_icon)
            {
                // The icon: the month's emblem on its enamel, in a medal of the award's metal.
                var m = tier == 0 ? Bronze : TierMetal(tier);
                Medal(cv, c, 22f, m, Gem.None, default, tier >= 3 ? Gold : default);
                Enamel(cv, c, 15.6f, deep);
                Motif(cv, month, c, 10.5f, light, 1f);
                art.sparkles = tier == 0 ? 1 : tier + 1;
                return;
            }

            // The month's emblem woven faintly through the ribbon.
            for (int row = 0; row < 2; row++)
                for (float x = 12f + row * 11f; x < W - 6f; x += 22f)
                    Motif(cv, month, new Vector2(x, row == 0 ? 15f : 49f), 4.6f, light, 0.3f);

            var metal = tier == 0 ? Bronze : TierMetal(tier);   // (finishing the month: both pins bronze, like the year)
            if (tier == 0)
            {
                // Finishing the month: the emblem on its enamel alone (no metal ring), with bronze pins.
                Shadow(cv, c, 21f, p => Circle(p, c, 21f));
                Enamel(cv, c, 21f, deep);
                Motif(cv, month, c, 13f, light, 1f);
            }
            else
            {
                float mr = tier >= 3 ? 24f : 26.5f;   // (smaller inside a laurel wreath, for the top two places)
                Medal(cv, c, mr, metal, Gem.None, default, tier >= 3 ? Gold : default);
                Enamel(cv, c, mr * 0.7f, deep);
                Motif(cv, month, c, 12f, light, 1f);
            }

            // The year pin (left) and the award pin (right).
            var yearMetal = tier == 0 ? Bronze : Gold;
            Pill(cv, new Vector2(56f, c.y), 23f, 10f, yearMetal, Black);
            art.labels.Add(new Label { rect = new Rect(37f, c.y - 10f, 38f, 20f), text = year.ToString(), color = Lit(yearMetal, 1.2f), size = 12.5f });
            Pill(cv, new Vector2(W - 57f, c.y), 27f, 10f, metal, Black);
            string tierText = TierText[Mathf.Clamp(tier, 0, 4)];
            art.labels.Add(new Label { rect = new Rect(W - 79f, c.y - 10f, 44f, 20f), text = tierText, color = tier == 0 ? Lit(yearMetal, 1.2f) : Lit(metal, 1.25f), size = 11.5f });

            art.sparkles = tier == 0 ? 1 : tier + 1;
            art.sheen = tier >= 3;
        }

        /// <summary>A month's emblem (size = its rough radius), in one colour.</summary>
        static void Motif(Canvas cv, int month, Vector2 c, float s, Color col, float alpha)
        {
            Func<Vector2, float, Color> flat = (p, d) => Edge(Lit(col, 1.08f - 0.22f * (p.y - c.y + s) / (2f * s)), d, alpha < 1f ? 0.01f : 0.7f);
            float b = s * 1.6f;
            switch (month)
            {
                case 1: // snowflake
                    cv.Paint(c, b, p =>
                    {
                        float d = 1e9f;
                        for (int k = 0; k < 6; k++)
                        {
                            float a = k * Mathf.PI / 3f - Mathf.PI / 2f;
                            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                            var tip = c + dir * s;
                            d = Mathf.Min(d, Seg(p, c, tip, s * 0.09f));
                            var mid = c + dir * s * 0.58f;
                            for (int sgn = -1; sgn <= 1; sgn += 2)
                            {
                                float a2 = a + sgn * 0.8f;
                                d = Mathf.Min(d, Seg(p, mid, mid + new Vector2(Mathf.Cos(a2), Mathf.Sin(a2)) * s * 0.34f, s * 0.08f));
                            }
                        }
                        return d;
                    }, flat, alpha);
                    break;
                case 2: cv.Paint(c, b, p => Heart(p, c, s), flat, alpha); break;
                case 3: // wind: three gusts curling at the end
                    cv.Paint(c, b, p =>
                    {
                        float w = s * 0.11f;
                        float d = Seg(p, c + new Vector2(-s, -s * 0.45f), c + new Vector2(s * 0.45f, -s * 0.45f), w);
                        d = Mathf.Min(d, Seg(p, c + new Vector2(-s * 0.7f, 0f), c + new Vector2(s * 0.9f, 0f), w));
                        d = Mathf.Min(d, Seg(p, c + new Vector2(-s, s * 0.45f), c + new Vector2(s * 0.3f, s * 0.45f), w));
                        var cc = c + new Vector2(s * 0.45f, -s * 0.75f);
                        d = Mathf.Min(d, Mathf.Max(Mathf.Abs(Circle(p, cc, s * 0.3f)) - w, cc.x - p.x - s * 0.02f));
                        var cc2 = c + new Vector2(s * 0.3f, s * 0.75f);
                        d = Mathf.Min(d, Mathf.Max(Mathf.Abs(Circle(p, cc2, s * 0.3f)) - w, cc2.x - p.x - s * 0.02f));
                        return d;
                    }, flat, alpha);
                    break;
                case 4: { var drop = DropPoly(c + new Vector2(0f, s * 0.1f), s * 0.85f, 1.45f); cv.Paint(c, b, p => Poly(p, drop), flat, alpha); break; }
                case 5: // flower
                    cv.Paint(c, b, p =>
                    {
                        float d = 1e9f;
                        for (int k = 0; k < 5; k++)
                        {
                            float a = k * Mathf.PI * 0.4f - Mathf.PI / 2f;
                            d = Mathf.Min(d, Circle(p, c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * s * 0.55f, s * 0.42f));
                        }
                        return d;
                    }, flat, alpha);
                    if (alpha >= 1f) cv.Paint(c, s, p => Circle(p, c, s * 0.3f), (p, d) => Edge(Gold, d), 1f);
                    break;
                case 6: // sun
                    { var rays = StarPoly(c, s, s * 0.66f, 12); cv.Paint(c, b, p => Poly(p, rays), flat, alpha); }
                    if (alpha >= 1f) cv.Paint(c, s, p => Circle(p, c, s * 0.52f), (p, d) => Edge(Lit(col, 1.15f), d), 1f);
                    break;
                case 7: // flame
                    { var outer = DropPoly(c + new Vector2(0f, s * 0.25f), s * 0.75f, 1.9f); cv.Paint(c, b, p => Poly(p, outer), flat, alpha); }
                    if (alpha >= 1f) { var inner = DropPoly(c + new Vector2(0f, s * 0.45f), s * 0.42f, 1.7f); cv.Paint(c, s, p => Poly(p, inner), (p, d) => Edge(new Color(1f, 0.95f, 0.6f), d), 1f); }
                    break;
                case 8: { var bolt = BoltPoly(c, s); cv.Paint(c, b, p => Poly(p, bolt), flat, alpha); break; }
                case 9: // the harvest moon: a full moon with craters
                    cv.Paint(c, b, p => Circle(p, c, s * 0.9f), flat, alpha);
                    if (alpha >= 1f)
                    {
                        var dim = Lit(col, 0.8f);
                        cv.Paint(c, s, p => Mathf.Min(Circle(p, c + new Vector2(-s * 0.3f, -s * 0.2f), s * 0.2f),
                            Mathf.Min(Circle(p, c + new Vector2(s * 0.3f, s * 0.25f), s * 0.15f), Circle(p, c + new Vector2(-s * 0.1f, s * 0.42f), s * 0.11f))),
                            (p, d) => dim, 1f);
                    }
                    break;
                case 10: // crescent moon and a star
                    cv.Paint(c, b, p => Mathf.Max(Circle(p, c, s * 0.9f), -Circle(p, c + new Vector2(s * 0.42f, -s * 0.22f), s * 0.75f)), flat, alpha);
                    { var st = StarPoly(c + new Vector2(s * 0.5f, -s * 0.05f), s * 0.32f, s * 0.13f, 5); cv.Paint(c, b, p => Poly(p, st), flat, alpha); }
                    break;
                case 11: // a falling leaf
                    cv.Paint(c, b, p => Mathf.Min(Ellipse(p, c, 0.7f, s * 0.95f, s * 0.48f), Seg(p, c + Rot(new Vector2(s * 0.8f, 0f), 0.7f), c + Rot(new Vector2(s * 1.2f, 0f), 0.7f), s * 0.07f)), flat, alpha);
                    if (alpha >= 1f) cv.Paint(c, b, p => Seg(p, c - Rot(new Vector2(s * 0.75f, 0f), 0.7f), c + Rot(new Vector2(s * 0.75f, 0f), 0.7f), s * 0.05f), (p, d) => Lit(col, 0.7f), 1f);
                    break;
                default: // a star
                    { var st = StarPoly(c, s, s * 0.42f, 5); cv.Paint(c, b, p => Poly(p, st), flat, alpha); }
                    break;
            }
        }

        // ---------------- The weave ----------------

        /// <summary>
        /// The ribbon's woven stripes, from the edge in to the middle (mirrored). Each token is a colour
        /// and a width: T title, L light, D dark, W white, K black, N navy, R red, G gold, A/B accents,
        /// Q chequers, S spectrum, P precious-metal bands (Founder), V velvet folds.
        /// </summary>
        static void Bg(Canvas cv, string spec, Color t, Color a, Color b = default)
        {
            if (s_icon) { IconDrape(cv, spec, t, a, b); return; }
            var parts = spec.Split(' ');
            var roles = new char[parts.Length];
            var widths = new float[parts.Length];
            float total = 0f;
            for (int i = 0; i < parts.Length; i++)
            {
                roles[i] = parts[i][0];
                widths[i] = float.Parse(parts[i].Substring(1), System.Globalization.CultureInfo.InvariantCulture);
                total += widths[i];
            }
            var light = Color.Lerp(t, Color.white, 0.5f);
            var dark = new Color(t.r * 0.5f, t.g * 0.5f, t.b * 0.5f, 1f);
            for (int x = 0; x < cv.w; x++)
            {
                float px = (x + 0.5f) / Px;
                float m = px < W * 0.5f ? px : W - px;          // mirrored
                float u = m / (W * 0.5f) * total, run = 0f;
                int k = parts.Length - 1;
                for (int i = 0; i < parts.Length; i++) { run += widths[i]; if (u < run) { k = i; break; } }
                float ribX = 0.95f + 0.05f * Mathf.Sin(x * 2.2f);
                float frac = Mathf.Clamp01((u - (run - widths[k])) / Mathf.Max(0.0001f, widths[k])); // (how far across its stripe)
                for (int y = 0; y < cv.h; y++)
                {
                    float py = (y + 0.5f) / Px;
                    Color col;
                    switch (roles[k])
                    {
                        case 'T': col = t; break;
                        case 'L': col = light; break;
                        case 'D': col = dark; break;
                        case 'W': col = White; break;
                        case 'K': col = Black; break;
                        case 'N': col = Navy; break;
                        case 'R': col = Red; break;
                        case 'G': col = FabricGold; break;
                        case 'A': col = a; break;
                        case 'B': col = b; break;
                        case 'Q': col = ((int)(m / 4f) + (int)(py / 4f)) % 2 == 0 ? Black : White; break;
                        case 'S': col = Color.HSVToRGB(Mathf.Repeat(m / (W * 0.5f) * 0.9f, 1f), 0.5f, 1f); break;
                        case 'P':
                            {
                                int band = (int)(px / 6f) % 3;
                                col = band == 0 ? new Color(0.98f, 0.8f, 0.36f) : band == 1 ? new Color(0.86f, 0.9f, 0.96f) : new Color(0.98f, 0.94f, 0.88f);
                                break;
                            }
                        case 'V': col = Lit(t, 0.62f + 0.42f * (0.5f + 0.5f * Mathf.Sin(px * 0.55f))); break;
                        case 'M':
                            {
                                // Gold coins on dark green, in offset rows, each with a little rim and shine.
                                int row = (int)(py / 9f);
                                float kx = Mathf.Repeat(m + (row % 2) * 4f, 8f) - 4f, ky = Mathf.Repeat(py, 9f) - 4.5f;
                                float r2 = kx * kx + ky * ky;
                                col = r2 < 7.5f ? (r2 > 5f ? new Color(0.78f, 0.55f, 0.12f) : Color.Lerp(new Color(1f, 0.82f, 0.3f), new Color(1f, 0.95f, 0.7f), Mathf.Clamp01(-(kx + ky) * 0.25f)))
                                    : new Color(0.07f, 0.22f, 0.12f);
                                break;
                            }
                        case 'Y':
                            {
                                // Brass keyholes on dark iron, in offset rows.
                                int row = (int)(py / 10f);
                                float kx = Mathf.Repeat(m + (row % 2) * 4f, 8f) - 4f, ky = Mathf.Repeat(py, 10f) - 4.4f;
                                bool hole = kx * kx + ky * ky < 2.6f || (Mathf.Abs(kx) < 0.8f + (ky - 0.6f) * 0.22f && ky > 0.4f && ky < 3.8f);
                                col = hole ? new Color(0.9f, 0.7f, 0.32f) : new Color(0.16f, 0.17f, 0.2f);
                                break;
                            }
                        case 'E':
                            {
                                // Ermine: white fur with rows of little black tails, each row offset.
                                int row = (int)(py / 8f);
                                float mx = Mathf.Repeat(m + (row % 2) * 2.5f, 5f), my = Mathf.Repeat(py, 8f);
                                bool tail = mx > 2f && mx < 3.1f && my > 2f && my < 5.6f;
                                col = tail ? new Color(0.06f, 0.05f, 0.06f) : new Color(0.97f, 0.96f, 0.92f);
                                break;
                            }
                        case 'C':
                            {
                                // Collapse: nine dimension colours, each darker towards the middle, as if falling away.
                                int band = Mathf.Min(8, (int)(frac * 9f));
                                col = Lit(Color.HSVToRGB(band / 9f, 0.62f, 0.95f), Mathf.Lerp(1f, 0.32f, band / 8f));
                                break;
                            }
                        case 'U':
                            {
                                // A braided fuse cord: tan and brown twists, now and then a glowing ember.
                                float tw = Mathf.Repeat(m * 0.8f + py * 0.8f, 3.2f);
                                col = tw < 1.7f ? new Color(0.8f, 0.64f, 0.4f) : new Color(0.42f, 0.29f, 0.16f);
                                if (Hash01((int)(py / 6f), (int)(m / 3f), 41) > 0.93f && tw < 1.7f) col = new Color(1f, 0.55f, 0.15f);
                                break;
                            }
                        case 'I':
                            {
                                // Ice: the title's blue, clouded, crazed with thin white cracks.
                                float cloud = Mathf.PerlinNoise(m * 0.08f, py * 0.08f);
                                col = Color.Lerp(Lit(t, 0.68f), Color.Lerp(t, Color.white, 0.2f), cloud);
                                float c1 = Mathf.Abs(Mathf.Sin(m * 0.33f + Mathf.Sin(py * 0.27f) * 1.7f));
                                float c2 = Mathf.Abs(Mathf.Sin(py * 0.41f - m * 0.13f + Mathf.Sin(m * 0.29f) * 1.3f));
                                if (c1 < 0.07f || c2 < 0.06f) col = Color.Lerp(col, Color.white, 0.9f);
                                break;
                            }
                        case 'F':
                            {
                                // Confetti: little pieces in the dimension colours, each at its own tilt, on a dark ground.
                                col = a;
                                for (int layer = 0; layer < 2; layer++)
                                {
                                    float cell = 5f;
                                    float gx = m + layer * 2.5f, gy = py + layer * 2.5f;
                                    int ix = Mathf.FloorToInt(gx / cell), iy = Mathf.FloorToInt(gy / cell);
                                    if (Hash01(ix, iy, 61 + layer) > 0.62f) continue;
                                    var cc = new Vector2((ix + 0.25f + 0.5f * Hash01(ix, iy, 7)) * cell, (iy + 0.25f + 0.5f * Hash01(ix, iy, 9)) * cell);
                                    var q = Rot(new Vector2(gx, gy) - cc, Hash01(ix, iy, 13) * Mathf.PI);
                                    if (Mathf.Abs(q.x) < 1.3f && Mathf.Abs(q.y) < 0.55f)
                                        col = Color.HSVToRGB(Hash01(ix, iy, 17 + layer), 0.62f, 1f);
                                }
                                break;
                            }
                        case 'Z':
                            {
                                // A Greek-key meander in gold on the accent colour (the Labyrinth's border).
                                int gx = Mathf.FloorToInt(m / 1.6f) % 8, gy = Mathf.FloorToInt((py - 8f) / 1.6f);
                                bool band = py > 8f && py < H - 8f;
                                bool line = band && (gy == 0 || gy == 29 || (gy >= 4 && gy <= 25 && (
                                    (gx == 0 && gy % 7 != 3) || (gy % 7 == 0 && gx < 6) || (gx == 5 && gy % 7 >= 0 && gy % 7 <= 4) ||
                                    (gy % 7 == 4 && gx >= 2 && gx <= 5) || (gx == 2 && gy % 7 >= 2 && gy % 7 <= 4) || (gy % 7 == 2 && gx >= 2 && gx <= 3))));
                                col = line ? new Color(0.95f, 0.76f, 0.3f) : a;
                                break;
                            }
                        case 'H': col = Mathf.FloorToInt((m + py) / 4.5f) % 2 == 0 ? new Color(0.98f, 0.8f, 0.12f) : Black; break; // hazard tape
                        // (H: diagonal stripes, mirrored so they meet in a V at the middle)
                        default: col = t; break;
                    }
                    // Fabric: fine ribs across the weave, threads, a soft roll from light (top) to shade (bottom).
                    float rib = ribX + 0.02f * Mathf.Sin(py * 3.1f);
                    float shade = Mathf.Lerp(1.08f, 0.82f, py / H);
                    float thread = (Hash01(x, y, 3) - 0.5f) * 0.045f;
                    float edge = Mathf.Min(Mathf.Min(px, W - px), Mathf.Min(py, H - py));
                    float rim = edge < 1.4f ? Mathf.Lerp(0.3f, 1f, edge / 1.4f) : 1f;
                    float k2 = rib * shade * rim;
                    cv.px[(cv.h - 1 - y) * cv.w + x] = new Color(col.r * k2 + thread, col.g * k2 + thread, col.b * k2 + thread, 1f);
                }
            }
        }

        // ---------------- Devices ----------------

        enum Gem { None, Round, Globe, Diamond, Prism, Keyhole, Star, Figure, Foothold, Crown, CrossedKeys, Dollar, Horde, Bomb, ShortFuse, IceTile, Runner, DiscoBall, Broom, Spool, BullHead, Mask, Eye, Yarn, OpenDoor, Trail }

        static void Stars(Canvas cv, int n, Color metal, float r = 13.5f, float gap = 30f)
        {
            if (s_icon)
            {
                // The icon: the stars on the medal's enamel (one big, two side by side, three in a triangle).
                var c = new Vector2(W * 0.5f, H * 0.5f);
                IconBacking(cv, metal);
                if (n <= 1) Star(cv, c, 11f, metal);
                else if (n == 2) { Star(cv, c + new Vector2(-7.4f, 0.5f), 7.6f, metal); Star(cv, c + new Vector2(7.4f, 0.5f), 7.6f, metal); }
                else { Star(cv, c + new Vector2(0f, -5.6f), 6.6f, metal); Star(cv, c + new Vector2(-7.2f, 4.6f), 6.6f, metal); Star(cv, c + new Vector2(7.2f, 4.6f), 6.6f, metal); }
                return;
            }
            float x0 = W * 0.5f - (n - 1) * gap * 0.5f;
            for (int i = 0; i < n; i++) Star(cv, new Vector2(x0 + i * gap, H * 0.5f), r, metal);
        }

        /// <summary>A bevelled five-pointed star, each facet catching the light differently.</summary>
        static void Star(Canvas cv, Vector2 c, float r, Color metal, int n = 5, float inner = 0.42f)
        {
            var poly = StarPoly(c, r, r * inner, n);
            Shadow(cv, c, r, p => Poly(p, poly));
            float sector = Mathf.PI / n;
            cv.Paint(c, r + 1f, p => Poly(p, poly), (p, d) =>
            {
                var q = p - c;
                float ang = Mathf.Repeat(Mathf.Atan2(q.y, q.x) + Mathf.PI / 2f, Mathf.PI * 2f);
                int k = Mathf.FloorToInt(ang / sector);
                float mid = (k + 0.5f) * sector - Mathf.PI / 2f;
                float lit = 0.92f + 0.42f * (Mathf.Cos(mid) * Light.x + Mathf.Sin(mid) * Light.y) / Light.magnitude;
                return Edge(Lit(metal, lit), d);
            });
        }

        static void Starburst(Canvas cv, Vector2 c, float r, Color metal) { IconDevice(cv, metal); Star(cv, c, r, metal, 8, 0.45f); }

        /// <summary>A round medallion: a bevelled rim, a groove and a field, with a gem or emblem and an optional laurel wreath.</summary>
        static void Medal(Canvas cv, Vector2 c, float r, Color metal, Gem gem, Color gemColor, Color laurel = default)
        {
            s_iconBacked = true; // (an icon's medal: devices go on it, not on another one)
            if (laurel.a > 0f) Laurel(cv, c, r + 3.5f, laurel);
            Shadow(cv, c, r, p => Circle(p, c, r));
            var ln = Light.normalized;
            cv.Paint(c, r + 1f, p => Circle(p, c, r), (p, d) =>
            {
                var q = (p - c) / r;
                float rr = q.magnitude;
                var n = rr > 1e-4f ? q / rr : Vector2.zero;
                float lit;
                if (rr > 0.8f) lit = 0.95f + 0.45f * Vector2.Dot(n, ln);          // the rim, rounded towards the light
                else if (rr > 0.72f) lit = 0.85f - 0.35f * Vector2.Dot(n, ln);    // a groove inside it
                else lit = 1.02f - 0.2f * q.y - 0.08f * q.x;                       // the field
                return Edge(Lit(metal, lit), d);
            });
            float g = r * 0.42f;
            switch (gem)
            {
                case Gem.Round:
                    Bezel(cv, c, g + 1.6f, metal);
                    cv.Paint(c, g + 1f, p => Circle(p, c, g), (p, d) =>
                    {
                        var q = (p - c) / g;
                        float lit = 1.15f - 0.55f * Mathf.Clamp01(q.magnitude) - 0.25f * q.y;
                        var col = Lit(gemColor, lit);
                        float spec = Mathf.Clamp01(1f - (q - new Vector2(-0.35f, -0.4f)).magnitude / 0.28f);
                        return Edge(Color.Lerp(col, Color.white, spec * 0.9f), d, 0.5f);
                    });
                    break;
                case Gem.Globe:
                    {
                        float gr = r * 0.55f;
                        var sea = new Color(0.18f, 0.45f, 0.85f);
                        var land = new Color(0.35f, 0.7f, 0.32f);
                        cv.Paint(c, gr + 1f, p => Circle(p, c, gr), (p, d) =>
                        {
                            var q = (p - c) / gr;
                            float l = Mathf.Min(Circle(q, new Vector2(-0.35f, -0.3f), 0.38f), Mathf.Min(Circle(q, new Vector2(0.3f, 0.25f), 0.42f), Circle(q, new Vector2(0.45f, -0.45f), 0.2f)));
                            var col = l < 0f ? land : sea;
                            float grid = Mathf.Min(Mathf.Abs(q.y), Mathf.Min(Mathf.Abs(Ellipse(q, Vector2.zero, 0f, 0.45f, 1f)), Mathf.Abs(q.x)));
                            if (grid < 0.045f) col = Color.Lerp(col, Color.white, 0.55f);
                            return Edge(Lit(col, 1.15f - 0.45f * q.magnitude - 0.2f * q.y), d, 0.6f);
                        });
                        break;
                    }
                case Gem.Diamond:
                    {
                        float s = r * 0.5f;
                        var poly = new[] { c + new Vector2(-s, -s * 0.3f), c + new Vector2(-s * 0.55f, -s * 0.78f), c + new Vector2(s * 0.55f, -s * 0.78f), c + new Vector2(s, -s * 0.3f), c + new Vector2(0f, s) };
                        cv.Paint(c, s + 1f, p => Poly(p, poly), (p, d) =>
                        {
                            var q = (p - c) / s;
                            float lit = q.y < -0.3f ? (q.x < -0.2f ? 1.3f : q.x > 0.2f ? 1.05f : 1.4f) : (q.x < 0f ? 1.1f : 0.82f);
                            return Edge(Lit(gemColor, lit), d, 0.5f);
                        });
                        break;
                    }
                case Gem.Prism:
                    {
                        float s = r * 0.55f;
                        var poly = new[] { c + new Vector2(0f, -s), c + new Vector2(s * 0.95f, s * 0.7f), c + new Vector2(-s * 0.95f, s * 0.7f) };
                        cv.Paint(c, s + 1f, p => Poly(p, poly), (p, d) =>
                        {
                            var q = (p - c) / s;
                            var col = Color.HSVToRGB(Mathf.Repeat(q.x * 0.4f + 0.55f, 1f), 0.55f, 1f);
                            return Edge(Lit(col, 1.1f - 0.2f * q.y), d, 0.5f);
                        });
                        break;
                    }
                case Gem.Keyhole:
                    cv.Paint(c, r, p =>
                    {
                        var tr = new[] { c + new Vector2(-2.2f, 0f), c + new Vector2(2.2f, 0f), c + new Vector2(3.6f, 9f), c + new Vector2(-3.6f, 9f) };
                        return Mathf.Min(Circle(p, c + new Vector2(0f, -2.5f), 4.6f), Poly(p, tr));
                    }, (p, d) => gemColor);
                    break;
                case Gem.Star:
                    Star(cv, c, r * 0.55f, gemColor);
                    break;
                case Gem.Horde:
                    {
                        // Three zombies in a shambling line, arms held straight out in front of them.
                        float Zombie(Vector2 p, Vector2 o, float s)
                        {
                            float d = Circle(p, o + new Vector2(0.4f, -8.4f) * s, 2.3f * s);                                   // head, lolling forward
                            d = Mathf.Min(d, Seg(p, o + new Vector2(0f, -5f) * s, o + new Vector2(-0.3f, 2.2f) * s, 1.9f * s));  // body
                            d = Mathf.Min(d, Seg(p, o + new Vector2(0.4f, -4.4f) * s, o + new Vector2(6.2f, -4.8f) * s, 0.95f * s)); // arms out
                            d = Mathf.Min(d, Seg(p, o + new Vector2(-0.3f, 2.2f) * s, o + new Vector2(-2.4f, 10f) * s, 1.1f * s)); // legs mid-stride
                            d = Mathf.Min(d, Seg(p, o + new Vector2(-0.3f, 2.2f) * s, o + new Vector2(2.2f, 10f) * s, 1.1f * s));
                            return d;
                        }
                        cv.Paint(c, r, p => Mathf.Min(Zombie(p, c + new Vector2(-9f, 1.2f), 0.84f), Mathf.Min(Zombie(p, c + new Vector2(-2.2f, 0f), 0.92f), Zombie(p, c + new Vector2(4.6f, 1.2f), 0.84f))),
                            (p, d) => Color.Lerp(gemColor, Lit(metal, 0.45f), Mathf.Clamp01(1f + d / 0.8f) * 0.5f));
                        break;
                    }
                case Gem.Dollar:
                    {
                        // A gold dollar sign on green enamel: two open arcs and a bar through them.
                        Enamel(cv, c, r * 0.66f, gemColor);
                        float s = r * 0.3f, w = s * 0.2f;
                        var up = c + new Vector2(0f, -s * 0.5f);
                        var down = c + new Vector2(0f, s * 0.5f);
                        float Sdf(Vector2 p)
                        {
                            // Upper arc open at its lower right; lower arc open at its upper left; ends joined.
                            float a = Mathf.Max(Mathf.Abs(Circle(p, up, s * 0.5f)) - w, Mathf.Min(p.x - c.x, p.y - up.y));
                            float b = Mathf.Max(Mathf.Abs(Circle(p, down, s * 0.5f)) - w, Mathf.Min(c.x - p.x, down.y - p.y));
                            float bar = Box(p, c, new Vector2(w * 0.7f, s * 1.3f), w * 0.3f);
                            return Mathf.Min(Mathf.Min(a, b), bar);
                        }
                        Shadow(cv, c, r * 0.6f, Sdf);
                        cv.Paint(c, r * 0.7f, Sdf, (p, d) => Edge(Lit(Gold, 1.3f - 0.4f * (p.y - c.y + s) / (2f * s)), d, 0.5f));
                        break;
                    }
                case Gem.CrossedKeys:
                    {
                        // Two keys crossed on the medallion's field, bows at the top, bits at the bottom.
                        float s = r * 0.7f;
                        float KeySdf(Vector2 p, float ang)
                        {
                            var q = Rot(p - c, -ang) / s;                                // the key along +x in its own frame
                            float d = Mathf.Max(Circle(q, new Vector2(-0.72f, 0f), 0.3f), -Circle(q, new Vector2(-0.72f, 0f), 0.13f)); // the bow
                            d = Mathf.Min(d, Box(q, new Vector2(0.12f, 0f), new Vector2(0.58f, 0.075f), 0.03f));                         // the shaft
                            d = Mathf.Min(d, Box(q, new Vector2(0.52f, 0.13f), new Vector2(0.06f, 0.09f), 0.02f));                       // the bits
                            d = Mathf.Min(d, Box(q, new Vector2(0.66f, 0.15f), new Vector2(0.06f, 0.11f), 0.02f));
                            return d * s;
                        }
                        float a1 = 2.3f, a2 = 0.84f;                                       // bows up-right and up-left
                        foreach (float ang in new[] { a1, a2 })
                        {
                            float aa = ang;
                            Shadow(cv, c, r, p => KeySdf(p, aa));
                            cv.Paint(c, r, p => KeySdf(p, aa), (p, d) => Edge(Lit(gemColor, 1.4f - 0.35f * (p.y - c.y + r) / (2f * r)), d, 0.5f));
                        }
                        break;
                    }
                case Gem.Crown:
                    {
                        // A gold crown on a purple enamel field, pearls on its points and a ruby in the band.
                        Enamel(cv, c, r * 0.66f, gemColor);
                        float s = r * 0.5f;
                        var o = c + new Vector2(0f, 0.6f);
                        Vector2 P(float x, float y) => o + new Vector2(x, y) * s;
                        var crown = new[] { P(-1f, 0.55f), P(-1f, -0.35f), P(-0.5f, 0.08f), P(0f, -0.62f), P(0.5f, 0.08f), P(1f, -0.35f), P(1f, 0.55f) };
                        cv.Paint(o, s * 1.4f, p => Poly(p, crown), (p, d) =>
                        {
                            float lit = 1.25f - 0.5f * (p.y - o.y + s) / (2f * s) + 0.12f * Mathf.Sign(Mathf.Sin((p.x - o.x) * 1.4f));
                            return Edge(Lit(Gold, lit), d, 0.6f);
                        });
                        cv.Paint(o, s * 1.4f, p => Box(p, P(0f, 0.38f), new Vector2(s, s * 0.17f), s * 0.05f), (p, d) => Edge(Lit(Gold, 0.82f), d, 0.5f)); // the band
                        foreach (var tip in new[] { P(-1f, -0.42f), P(0f, -0.7f), P(1f, -0.42f) })
                        {
                            var tp = tip;
                            cv.Paint(tp, s * 0.3f, p => Circle(p, tp, s * 0.14f), (p, d) => Edge(Color.Lerp(new Color(0.95f, 0.94f, 0.9f), Color.white, Mathf.Clamp01(1f - (p - tp + new Vector2(0.3f, 0.3f)).magnitude / (s * 0.12f))), d, 0.4f));
                        }
                        var ruby = P(0f, 0.38f);
                        cv.Paint(ruby, s * 0.3f, p => Circle(p, ruby, s * 0.13f), (p, d) => Edge(Lit(new Color(0.85f, 0.08f, 0.15f), 1.1f - 0.3f * (p.y - ruby.y) / (s * 0.13f)), d, 0.4f));
                        break;
                    }
                case Gem.Foothold:
                    // A figure standing on the last ledge, broken pieces of the floor falling away below.
                    cv.Paint(c, r, p =>
                    {
                        var o = c + new Vector2(0f, -3.2f);   // the figure, raised to stand on the ledge
                        float s = 0.78f;
                        float d = Circle(p, o + new Vector2(0f, -8.6f) * s, 2.5f * s);
                        d = Mathf.Min(d, Seg(p, o + new Vector2(0f, -5f) * s, o + new Vector2(0f, 2.2f) * s, 2f * s));
                        d = Mathf.Min(d, Seg(p, o + new Vector2(-1.2f, 2.4f) * s, o + new Vector2(-2.4f, 10f) * s, 1.15f * s));
                        d = Mathf.Min(d, Seg(p, o + new Vector2(1.2f, 2.4f) * s, o + new Vector2(2.4f, 10f) * s, 1.15f * s));
                        d = Mathf.Min(d, Seg(p, o + new Vector2(-1.6f, -4f) * s, o + new Vector2(-6f, -1f) * s, 1f * s));   // arms out for balance
                        d = Mathf.Min(d, Seg(p, o + new Vector2(1.6f, -4f) * s, o + new Vector2(6f, -1f) * s, 1f * s));
                        d = Mathf.Min(d, Box(p, c + new Vector2(0f, 6.4f), new Vector2(4.4f, 1.3f), 0.4f));               // the ledge
                        d = Mathf.Min(d, Box(p, c + new Vector2(-6.4f, 9.6f), new Vector2(1.6f, 1f), 0.3f));              // falling pieces
                        d = Mathf.Min(d, Box(p, c + new Vector2(5.8f, 11.4f), new Vector2(1.2f, 0.8f), 0.3f));
                        d = Mathf.Min(d, Box(p, c + new Vector2(-2.2f, 12.6f), new Vector2(0.9f, 0.6f), 0.2f));
                        return d;
                    }, (p, d) => Color.Lerp(gemColor, Lit(metal, 0.45f), Mathf.Clamp01(1f + d / 0.8f) * 0.5f));
                    break;
                case Gem.Figure:
                    // One person standing (head, body, arms and legs), struck into the field.
                    cv.Paint(c, r, p =>
                    {
                        float d = Circle(p, c + new Vector2(0f, -8.6f), 2.7f);
                        d = Mathf.Min(d, Seg(p, c + new Vector2(0f, -5f), c + new Vector2(0f, 2.2f), 2.2f));   // body
                        d = Mathf.Min(d, Seg(p, c + new Vector2(-1.2f, 2.4f), c + new Vector2(-2.6f, 10f), 1.25f)); // legs
                        d = Mathf.Min(d, Seg(p, c + new Vector2(1.2f, 2.4f), c + new Vector2(2.6f, 10f), 1.25f));
                        d = Mathf.Min(d, Seg(p, c + new Vector2(-1.8f, -4f), c + new Vector2(-5.2f, 2.4f), 1.05f)); // arms
                        d = Mathf.Min(d, Seg(p, c + new Vector2(1.8f, -4f), c + new Vector2(5.2f, 2.4f), 1.05f));
                        return d;
                    }, (p, d) => Color.Lerp(gemColor, Lit(metal, 0.45f), Mathf.Clamp01(1f + d / 0.8f) * 0.5f));
                    break;
                case Gem.Spool: Enamel(cv, c, r * 0.66f, gemColor); SpoolEmblem(cv, c, r); break;
                case Gem.Yarn: Enamel(cv, c, r * 0.66f, gemColor); YarnEmblem(cv, c, r); break;
                case Gem.OpenDoor: Enamel(cv, c, r * 0.66f, gemColor); OpenDoorEmblem(cv, c, r); break;
                case Gem.Trail: Enamel(cv, c, r * 0.66f, gemColor); TrailEmblem(cv, c, r); break;
                case Gem.BullHead: Enamel(cv, c, r * 0.66f, gemColor); BullHeadEmblem(cv, c, r); break;
                case Gem.Mask: Enamel(cv, c, r * 0.66f, gemColor); MaskEmblem(cv, c, r); break;
                case Gem.Eye: Enamel(cv, c, r * 0.66f, gemColor); EyeEmblem(cv, c, r); break;
                case Gem.Bomb:
                case Gem.ShortFuse:
                    Enamel(cv, c, r * 0.66f, gemColor);
                    BombEmblem(cv, c, r, gem == Gem.ShortFuse);
                    break;
                case Gem.IceTile:
                    {
                        // A slab of ice seen from the side, cracked across, with one figure standing on it.
                        Enamel(cv, c, r * 0.66f, gemColor);
                        var top = c + new Vector2(0f, 4.2f);
                        Func<Vector2, float> slab = p => Box(p, top + new Vector2(0f, 2.6f), new Vector2(9.2f, 3.2f), 1f);
                        Shadow(cv, c, r, slab);
                        cv.Paint(c, r, slab, (p, d) =>
                        {
                            float k = (p.y - top.y) / 6.4f;
                            var col = Color.Lerp(new Color(0.9f, 0.97f, 1f), new Color(0.5f, 0.75f, 0.95f), Mathf.Clamp01(k));
                            if (p.y < top.y + 0.9f) col = Color.white;                                      // the frosty top edge
                            float crack = Mathf.Min(Seg(p, top + new Vector2(-2.5f, -0.6f), top + new Vector2(0.4f, 2.6f), 0.28f),
                                Mathf.Min(Seg(p, top + new Vector2(0.4f, 2.6f), top + new Vector2(-0.8f, 5.8f), 0.28f),
                                Seg(p, top + new Vector2(0.4f, 2.6f), top + new Vector2(4.6f, 4f), 0.24f)));
                            if (crack < 0f) col = new Color(0.12f, 0.3f, 0.55f);
                            return Edge(col, d, 0.6f);
                        });
                        // The figure on top, arms out for balance.
                        var o = top + new Vector2(0f, -0.4f);
                        float s = 0.62f;
                        Func<Vector2, float> fig = p =>
                        {
                            float d = Circle(p, o + new Vector2(0f, -15.6f) * s, 2.6f * s);
                            d = Mathf.Min(d, Seg(p, o + new Vector2(0f, -12f) * s, o + new Vector2(0f, -5f) * s, 2f * s));
                            d = Mathf.Min(d, Seg(p, o + new Vector2(-1f, -5f) * s, o + new Vector2(-2.6f, 0f) * s, 1.15f * s));
                            d = Mathf.Min(d, Seg(p, o + new Vector2(1f, -5f) * s, o + new Vector2(2.6f, 0f) * s, 1.15f * s));
                            d = Mathf.Min(d, Seg(p, o + new Vector2(-1.4f, -11f) * s, o + new Vector2(-7f, -9f) * s, 1f * s));
                            d = Mathf.Min(d, Seg(p, o + new Vector2(1.4f, -11f) * s, o + new Vector2(7f, -9f) * s, 1f * s));
                            return d;
                        };
                        Shadow(cv, c, r, fig);
                        cv.Paint(c, r, fig, (p, d) => Edge(Lit(metal, 1.15f - 0.3f * (p.y - c.y + 8f) / 12f), d, 0.5f));
                        break;
                    }
                case Gem.Runner:
                    {
                        // A runner mid-stride, leaning in, with speed lines behind.
                        Enamel(cv, c, r * 0.66f, gemColor);
                        var o = c + new Vector2(1.6f, 0.8f);
                        Func<Vector2, float> run = p =>
                        {
                            float d = Circle(p, o + new Vector2(1.8f, -8.2f), 2.3f);
                            d = Mathf.Min(d, Seg(p, o + new Vector2(1.1f, -5.4f), o + new Vector2(-0.6f, 1f), 1.8f));      // body, leaning forward
                            d = Mathf.Min(d, Seg(p, o + new Vector2(-0.6f, 1f), o + new Vector2(3.4f, 4f), 1.05f));       // front thigh
                            d = Mathf.Min(d, Seg(p, o + new Vector2(3.4f, 4f), o + new Vector2(3f, 8.4f), 1f));            //   and shin
                            d = Mathf.Min(d, Seg(p, o + new Vector2(-0.6f, 1f), o + new Vector2(-3.2f, 4.6f), 1.05f));    // back thigh
                            d = Mathf.Min(d, Seg(p, o + new Vector2(-3.2f, 4.6f), o + new Vector2(-6.6f, 5.4f), 1f));     //   and shin, kicked back
                            d = Mathf.Min(d, Seg(p, o + new Vector2(0.8f, -4.4f), o + new Vector2(4.2f, -2.2f), 0.95f));  // front arm
                            d = Mathf.Min(d, Seg(p, o + new Vector2(4.2f, -2.2f), o + new Vector2(5.6f, -4.8f), 0.9f));
                            d = Mathf.Min(d, Seg(p, o + new Vector2(0.6f, -4.4f), o + new Vector2(-3f, -2f), 0.95f));     // back arm
                            d = Mathf.Min(d, Seg(p, o + new Vector2(-3f, -2f), o + new Vector2(-4.4f, 0.6f), 0.9f));
                            return d;
                        };
                        Func<Vector2, float> lines = p => Mathf.Min(Seg(p, c + new Vector2(-12.4f, -4.4f), c + new Vector2(-6.6f, -4.4f), 0.55f),
                            Mathf.Min(Seg(p, c + new Vector2(-13f, -0.4f), c + new Vector2(-6.2f, -0.4f), 0.55f), Seg(p, c + new Vector2(-12f, 3.6f), c + new Vector2(-7.8f, 3.6f), 0.55f)));
                        cv.Paint(c, r, lines, (p, d) => Edge(Lit(metal, 0.95f), d, 0.4f));
                        Shadow(cv, c, r, run);
                        cv.Paint(c, r, run, (p, d) => Edge(Lit(metal, 1.15f - 0.3f * (p.y - c.y + 8f) / 16f), d, 0.5f));
                        break;
                    }
                case Gem.DiscoBall:
                    {
                        // A mirror ball on its string: square facets, lit from the top left, a few catching party colours.
                        Enamel(cv, c, r * 0.66f, gemColor);
                        float br = r * 0.5f;
                        var bc = c + new Vector2(0f, 2f);
                        cv.Paint(c, r, p => Seg(p, bc + new Vector2(0f, -br), c + new Vector2(0f, -r * 0.66f), 0.35f), (p, d) => Lit(metal, 0.9f));
                        Shadow(cv, bc, br, p => Circle(p, bc, br));
                        cv.Paint(bc, br + 1f, p => Circle(p, bc, br), (p, d) =>
                        {
                            var q = (p - bc) / br;
                            float lat = Mathf.Asin(Mathf.Clamp(q.y, -1f, 1f));
                            float lon = Mathf.Asin(Mathf.Clamp(q.x / Mathf.Max(0.05f, Mathf.Cos(lat)), -1f, 1f));
                            int fi = Mathf.FloorToInt(lon / 0.3f), fj = Mathf.FloorToInt(lat / 0.3f);
                            float fu = Mathf.Repeat(lon / 0.3f, 1f), fv = Mathf.Repeat(lat / 0.3f, 1f);
                            float shade = 1.15f - 0.45f * q.magnitude - 0.3f * q.y - 0.15f * q.x;
                            var col = Lit(new Color(0.78f, 0.8f, 0.86f), shade * (0.8f + 0.35f * Hash01(fi, fj, 3)));
                            if (Hash01(fi, fj, 5) > 0.84f) col = Color.Lerp(col, Color.HSVToRGB(Hash01(fi, fj, 8), 0.6f, 1f), 0.7f);
                            if (fu < 0.1f || fv < 0.1f) col *= 0.55f;                                  // the grout between facets
                            float spec = Mathf.Clamp01(1f - (q - new Vector2(-0.38f, -0.42f)).magnitude / 0.22f);
                            return Edge(Color.Lerp(col, Color.white, spec), d, 0.5f);
                        });
                        break;
                    }
                case Gem.Broom:
                    {
                        // A broom sweeping, laid corner to corner: the handle, a binding and a fan of bristles.
                        Enamel(cv, c, r * 0.66f, gemColor);
                        var a0 = c + new Vector2(8.6f, -9.4f);   // the handle's end, top right
                        var a1 = c + new Vector2(-1.2f, 1.2f);   // where the bristles start
                        var dir = (a1 - a0).normalized;
                        var side = new Vector2(-dir.y, dir.x);
                        var tip = a1 + dir * 8.6f;
                        var fan = new[] { a1 + side * 2f, a1 - side * 2f, tip - side * 5f, tip + side * 5f };
                        Func<Vector2, float> broom = p => Mathf.Min(Seg(p, a0, a1, 1.05f), Poly(p, fan));
                        Shadow(cv, c, r, broom);
                        cv.Paint(c, r, broom, (p, d) =>
                        {
                            var q = p - a1;
                            float along = Vector2.Dot(q, dir), across = Vector2.Dot(q, side);
                            float lit = 1.25f - 0.4f * (p.y - c.y + 10f) / 20f;
                            if (along > 0.5f && Mathf.Repeat(across * 1.4f + along * 0.1f, 1f) < 0.28f) lit *= 0.7f;   // the bristles
                            return Edge(Lit(Gold, lit), d, 0.5f);
                        });
                        cv.Paint(c, r, p => Seg(p, a1 - side * 2.3f, a1 + side * 2.3f, 0.75f), (p, d) => Edge(Lit(new Color(0.75f, 0.2f, 0.25f), 1.05f), d, 0.4f)); // the binding
                        break;
                    }
            }
        }

        /// <summary>Ariadne's thread: a gold spool wound with red thread, a loose end curling away.</summary>
        static void SpoolEmblem(Canvas cv, Vector2 c, float r)
        {
            float s = r * 0.42f;
            Func<Vector2, float> body = p => Mathf.Min(Box(p, c, new Vector2(s * 0.62f, s * 0.78f), s * 0.1f),
                Mathf.Min(Box(p, c + new Vector2(0f, -s * 0.86f), new Vector2(s * 0.95f, s * 0.14f), s * 0.06f), Box(p, c + new Vector2(0f, s * 0.86f), new Vector2(s * 0.95f, s * 0.14f), s * 0.06f)));
            Shadow(cv, c, r, body);
            cv.Paint(c, r, body, (p, d) =>
            {
                bool flange = Mathf.Abs(p.y - c.y) > s * 0.72f;
                var col = flange ? Lit(Gold, 1.2f - 0.4f * (p.x - c.x + s) / (2f * s)) : Lit(new Color(0.8f, 0.1f, 0.1f), 0.85f + 0.3f * Mathf.Abs(Mathf.Sin((p.y - c.y) * 4.5f)));
                return Edge(col, d, 0.5f);
            });
            // The loose end, curling out to the right.
            var a0 = c + new Vector2(s * 0.6f, s * 0.2f);
            var a1 = a0 + new Vector2(s * 0.7f, s * 0.35f);
            var a2 = a1 + new Vector2(s * 0.25f, -s * 0.6f);
            cv.Paint(c, r, p => Mathf.Min(Seg(p, a0, a1, 0.45f), Seg(p, a1, a2, 0.42f)), (p, d) => Edge(new Color(0.85f, 0.12f, 0.12f), d, 0.3f));
        }

        /// <summary>Ariadne's ball of red yarn: wound strands across it, the loose end trailing away in a curl.</summary>
        static void YarnEmblem(Canvas cv, Vector2 c, float r)
        {
            float s = r * 0.4f;
            var o = c + new Vector2(-s * 0.15f, -s * 0.05f);
            Shadow(cv, c, r, p => Circle(p, o, s));
            cv.Paint(o, s + 1f, p => Circle(p, o, s), (p, d) =>
            {
                var q = (p - o) / s;
                // Strands wound at three angles.
                float w1 = Mathf.Abs(Mathf.Sin((q.x * 0.8f + q.y * 0.6f) * 9f)), w2 = Mathf.Abs(Mathf.Sin((q.x * -0.5f + q.y * 0.86f) * 9f)), w3 = Mathf.Abs(Mathf.Sin(q.x * 10f));
                float strand = Mathf.Min(w1, Mathf.Min(w2, w3));
                float lit = 1.15f - 0.45f * q.magnitude - 0.25f * q.y;
                var col = Lit(new Color(0.82f, 0.1f, 0.12f), lit * (strand < 0.2f ? 0.7f : 1f));
                return Edge(col, d, 0.5f);
            });
            var e0 = o + new Vector2(s * 0.85f, s * 0.45f);
            var e1 = e0 + new Vector2(s * 0.55f, s * 0.35f);
            var e2 = e1 + new Vector2(s * 0.35f, -s * 0.45f);
            var e3 = e2 + new Vector2(-s * 0.1f, -s * 0.4f);
            cv.Paint(c, r, p => Mathf.Min(Seg(p, e0, e1, 0.5f), Mathf.Min(Seg(p, e1, e2, 0.45f), Seg(p, e2, e3, 0.4f))), (p, d) => Edge(new Color(0.85f, 0.12f, 0.12f), d, 0.3f));
        }

        /// <summary>
        /// Trails: a glowing trail laid across a faint grid, turning at right angles and brightening
        /// toward its head, a white-hot disc out in front.
        /// </summary>
        static void TrailEmblem(Canvas cv, Vector2 c, float r)
        {
            float s = r / 22f;
            var neon = new Color(0.3f, 1f, 0.85f);
            // The faint grid on the enamel.
            float gr = r * 0.62f;
            cv.Paint(c, gr, p =>
            {
                var q = (p - c) / (3.6f * s);
                float gx = Mathf.Abs(q.x - Mathf.Round(q.x)), gy = Mathf.Abs(q.y - Mathf.Round(q.y));
                float line = Mathf.Min(gx, gy) * 3.6f * s - 0.18f * s;
                return Mathf.Max(line, Circle(p, c, gr));
            }, (p, d) => Edge(new Color(0.2f, 0.5f, 0.48f), d, 0.25f), 0.5f);
            // The trail: tail at the bottom left, two right-angle turns, head top right.
            var pts = new[] { new Vector2(-9.5f, 8f), new Vector2(-9.5f, 2f), new Vector2(-2f, 2f), new Vector2(-2f, -5.5f), new Vector2(6.2f, -5.5f) };
            for (int i = 0; i < pts.Length; i++) pts[i] = c + pts[i] * s;
            float total = 0f;
            for (int i = 1; i < pts.Length; i++) total += (pts[i] - pts[i - 1]).magnitude;
            Func<Vector2, float> path = p =>
            {
                float d = float.MaxValue;
                for (int i = 1; i < pts.Length; i++) d = Mathf.Min(d, Seg(p, pts[i - 1], pts[i], 1.35f * s));
                return d;
            };
            // How far along the trail a point is (0 tail .. 1 head), for the brightening.
            Func<Vector2, float> along = p =>
            {
                float best = float.MaxValue, at = 0f, run = 0f;
                for (int i = 1; i < pts.Length; i++)
                {
                    var a = pts[i - 1]; var b = pts[i];
                    var ab = b - a;
                    float k = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                    float dd = (a + ab * k - p).sqrMagnitude;
                    if (dd < best) { best = dd; at = run + ab.magnitude * k; }
                    run += ab.magnitude;
                }
                return at / total;
            };
            // A soft glow under it, then the trail itself.
            cv.Paint(c, r, p => path(p) - 1.4f * s, (p, d) => Edge(new Color(neon.r, neon.g, neon.b) * 0.55f, d, 1.4f * s), 0.45f);
            Shadow(cv, c, r, path);
            cv.Paint(c, r, path, (p, d) =>
            {
                float k = along(p);
                var col = Color.Lerp(new Color(0.12f, 0.45f, 0.42f), neon, Mathf.Clamp01(k * 1.2f));
                return Edge(Lit(col, 0.9f + 0.4f * k), d, 0.45f);
            });
            // The head: a white-hot disc with a neon rim.
            var head = pts[pts.Length - 1] + new Vector2(2.4f, 0f) * s;
            cv.Paint(head, 3.6f * s, p => Circle(p, head, 2.7f * s), (p, d) =>
            {
                float k = (p - head).magnitude / (2.7f * s);
                return Edge(Color.Lerp(Color.white, neon, Mathf.Clamp01(k * 1.3f - 0.2f)), d, 0.4f);
            });
        }

        /// <summary>An open door: the dark frame, the door swung wide, golden light pouring out across the floor.</summary>
        static void OpenDoorEmblem(Canvas cv, Vector2 c, float r)
        {
            float s = r * 0.42f;
            var o = c + new Vector2(-s * 0.15f, -s * 0.05f);
            // The light: the doorway and a fan of it on the floor.
            var fan = new[] { o + new Vector2(-s * 0.45f, s * 0.95f), o + new Vector2(s * 0.45f, s * 0.95f), o + new Vector2(s * 1.1f, s * 1.35f), o + new Vector2(-s * 1.0f, s * 1.35f) };
            cv.Paint(c, r, p => Poly(p, fan), (p, d) => new Color(1f, 0.85f, 0.45f, 0.75f));
            Func<Vector2, float> doorway = p => Box(p, o, new Vector2(s * 0.45f, s * 0.95f), s * 0.05f);
            cv.Paint(c, r, p => Box(p, o, new Vector2(s * 0.58f, s * 1.05f), s * 0.06f), (p, d) => Edge(Lit(Silver, 0.75f), d, 0.4f));   // the frame
            cv.Paint(c, r, doorway, (p, d) =>
            {
                float k = Mathf.Clamp01((p.y - o.y + s) / (2f * s));
                return Color.Lerp(new Color(1f, 0.96f, 0.75f), new Color(1f, 0.78f, 0.3f), k);
            });
            // The door itself, swung open to the right (seen edge-on, a narrow slab).
            var door = new[] { o + new Vector2(s * 0.45f, -s * 0.95f), o + new Vector2(s * 0.95f, -s * 0.75f), o + new Vector2(s * 0.95f, s * 1.1f), o + new Vector2(s * 0.45f, s * 0.95f) };
            Shadow(cv, c, r, p => Poly(p, door));
            cv.Paint(c, r, p => Poly(p, door), (p, d) => Edge(Lit(new Color(0.45f, 0.28f, 0.15f), 1.05f - 0.25f * (p.y - o.y + s) / (2f * s)), d, 0.4f));
        }

        /// <summary>A bull's head: dark, broad, with sweeping ivory horns and a gold ring through the nose.</summary>
        static void BullHeadEmblem(Canvas cv, Vector2 c, float r)
        {
            float s = r * 0.4f;
            var o = c + new Vector2(0f, s * 0.15f);
            Func<Vector2, float> head = p => Mathf.Min(Ellipse(p, o, 0f, s * 0.62f, s * 0.82f), Ellipse(p, o + new Vector2(0f, s * 0.62f), 0f, s * 0.5f, s * 0.36f));
            Func<Vector2, float> horns = p =>
            {
                float d = 1e9f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var h0 = o + new Vector2(side * s * 0.45f, -s * 0.45f);
                    var h1 = o + new Vector2(side * s * 1.1f, -s * 0.62f);
                    var h2 = o + new Vector2(side * s * 1.35f, -s * 1.2f);
                    d = Mathf.Min(d, Mathf.Min(Seg(p, h0, h1, s * 0.16f), Seg(p, h1, h2, s * 0.1f)));
                }
                return d;
            };
            Shadow(cv, c, r, p => Mathf.Min(head(p), horns(p)));
            cv.Paint(c, r, horns, (p, d) => Edge(Lit(new Color(0.95f, 0.9f, 0.78f), 1.1f - 0.3f * (p.y - o.y + s) / (2f * s)), d, 0.4f));
            cv.Paint(c, r, head, (p, d) =>
            {
                var q = (p - o) / s;
                return Edge(Lit(new Color(0.36f, 0.2f, 0.12f), 1.15f - 0.35f * q.magnitude - 0.15f * q.y), d, 0.5f);
            });
            // Eyes, nostrils and the ring.
            foreach (int side in new[] { -1, 1 })
            {
                var e = o + new Vector2(side * s * 0.3f, -s * 0.12f);
                cv.Paint(e, s * 0.2f, p => Circle(p, e, s * 0.08f), (p, d) => new Color(0.95f, 0.3f, 0.15f));
                var n = o + new Vector2(side * s * 0.17f, s * 0.66f);
                cv.Paint(n, s * 0.2f, p => Circle(p, n, s * 0.07f), (p, d) => new Color(0.05f, 0.03f, 0.03f));
            }
            var ring = o + new Vector2(0f, s * 0.88f);
            cv.Paint(ring, s * 0.5f, p => Mathf.Abs(Circle(p, ring, s * 0.22f)) - s * 0.05f, (p, d) => Edge(Lit(Gold, 1.2f), d, 0.3f));
        }

        /// <summary>A white theatre mask: a smiling face with dark eye holes, a ribbon tie at the side.</summary>
        static void MaskEmblem(Canvas cv, Vector2 c, float r)
        {
            float s = r * 0.44f;
            var o = c + new Vector2(0f, -s * 0.05f);
            Func<Vector2, float> face = p =>
            {
                float d = Ellipse(p, o, 0f, s * 0.82f, s * 0.95f);
                foreach (int side in new[] { -1, 1 }) d = Mathf.Max(d, -Ellipse(p, o + new Vector2(side * s * 0.33f, -s * 0.18f), side * 0.35f, s * 0.22f, s * 0.12f));
                // The smile: a band cut out along an arc.
                var sc = o + new Vector2(0f, s * 0.05f);
                float arc = Mathf.Abs(Circle(p, sc, s * 0.5f)) - s * 0.07f;
                if (p.y > sc.y + s * 0.2f) d = Mathf.Max(d, -arc);
                return d;
            };
            Shadow(cv, c, r, face);
            cv.Paint(c, r, face, (p, d) =>
            {
                var q = (p - o) / s;
                return Edge(Lit(new Color(0.96f, 0.95f, 0.92f), 1.12f - 0.3f * q.magnitude - 0.1f * q.y), d, 0.5f);
            });
            var tie = o + new Vector2(s * 0.9f, -s * 0.1f);
            cv.Paint(c, r, p => Mathf.Min(Seg(p, tie, tie + new Vector2(s * 0.4f, s * 0.45f), 0.5f), Seg(p, tie, tie + new Vector2(s * 0.5f, -s * 0.1f), 0.5f)), (p, d) => Edge(new Color(0.75f, 0.2f, 0.45f), d, 0.3f));
        }

        /// <summary>A watchful eye: a pointed almond of white, a gold iris and a black pupil with a glint.</summary>
        static void EyeEmblem(Canvas cv, Vector2 c, float r)
        {
            float s = r * 0.48f;
            // The almond: where two big circles overlap.
            Func<Vector2, float> almond = p => Mathf.Max(Circle(p, c + new Vector2(0f, s * 0.9f), s * 1.4f), Circle(p, c - new Vector2(0f, s * 0.9f), s * 1.4f));
            Shadow(cv, c, r, almond);
            cv.Paint(c, r, almond, (p, d) => Edge(Lit(new Color(0.97f, 0.96f, 0.93f), 1.05f - 0.15f * Mathf.Abs(p.x - c.x) / s), d, 0.5f));
            cv.Paint(c, s, p => Mathf.Max(Circle(p, c, s * 0.45f), almond(p)), (p, d) =>
            {
                float k = (p - c).magnitude / (s * 0.45f);
                return Edge(Color.Lerp(new Color(1f, 0.82f, 0.3f), new Color(0.7f, 0.42f, 0.1f), k), d, 0.4f);
            });
            cv.Paint(c, s, p => Circle(p, c, s * 0.2f), (p, d) => new Color(0.03f, 0.03f, 0.05f));
            var g = c + new Vector2(-s * 0.13f, -s * 0.13f);
            cv.Paint(g, s * 0.2f, p => Circle(p, g, s * 0.08f), (p, d) => Color.white);
        }

        /// <summary>A round black bomb with a cap and a fuse: lit at its end, or (shortFuse) burnt down to a spark at the cap.</summary>
        static void BombEmblem(Canvas cv, Vector2 c, float r, bool shortFuse)
        {
            float s = r * 0.33f;
            var o = c + new Vector2(-1.2f, 2f);
            var up = Rot(new Vector2(0f, -1f), 0.55f);       // towards the cap (up and right)
            var capC = o + up * (s * 0.98f);
            Func<Vector2, float> body = p => Mathf.Min(Circle(p, o, s), Box(Rot(p - capC, -0.55f), Vector2.zero, new Vector2(s * 0.34f, s * 0.2f), 0.4f));
            Shadow(cv, c, r, body);
            cv.Paint(c, r, body, (p, d) =>
            {
                var q = (p - o) / s;
                float lit = 1.25f - 0.55f * q.magnitude - 0.35f * q.y;
                var col = Lit(new Color(0.16f, 0.16f, 0.19f), Mathf.Max(0.5f, lit));
                float spec = Mathf.Clamp01(1f - (q - new Vector2(-0.4f, -0.42f)).magnitude / 0.26f);
                return Edge(Color.Lerp(col, Color.white, spec * 0.85f), d, 0.5f);
            });
            var f0 = capC + up * (s * 0.18f);
            Vector2 sparkAt;
            if (!shortFuse)
            {
                // The fuse: a short curl up and over to the right.
                var f1 = f0 + new Vector2(1.6f, -2.6f);
                var f2 = f1 + new Vector2(2.8f, -0.6f);
                cv.Paint(c, r, p => Mathf.Min(Seg(p, f0, f1, 0.55f), Seg(p, f1, f2, 0.5f)), (p, d) => Edge(new Color(0.82f, 0.66f, 0.42f), d, 0.3f));
                sparkAt = f2;
            }
            else sparkAt = f0 + up * 0.6f;   // (burnt right down)
            float sr = shortFuse ? 4.4f : 3.4f;
            var spark = StarPoly(sparkAt, sr, sr * 0.36f, 8);
            cv.Paint(sparkAt, sr * 1.8f, p => Circle(p, sparkAt, sr * 1.2f), (p, d) => new Color(1f, 0.6f, 0.15f, 0.4f * Mathf.Clamp01(-d / (sr * 1.2f))));
            cv.Paint(sparkAt, sr + 1f, p => Poly(p, spark), (p, d) => Color.Lerp(new Color(1f, 0.55f, 0.12f), new Color(1f, 0.97f, 0.7f), Mathf.Clamp01(1f - (p - sparkAt).magnitude / sr)));
        }

        static void Bezel(Canvas cv, Vector2 c, float r, Color metal)
        {
            cv.Paint(c, r + 1f, p => Circle(p, c, r), (p, d) =>
            {
                var q = (p - c) / r;
                return Edge(Lit(metal, 0.8f - 0.35f * Vector2.Dot(q, Light.normalized)), d, 0.5f);
            });
        }

        /// <summary>A glossy enamel disc (for the monthly medallions).</summary>
        static void Enamel(Canvas cv, Vector2 c, float r, Color col)
        {
            cv.Paint(c, r + 1f, p => Circle(p, c, r), (p, d) =>
            {
                var q = (p - c) / r;
                float lit = 1.15f - 0.35f * (q.y + 1f) * 0.5f;
                float gloss = Mathf.Clamp01(1f - (q - new Vector2(-0.3f, -0.55f)).magnitude / 0.5f) * 0.25f;
                return Edge(Color.Lerp(Lit(col, lit), Color.white, gloss), d, 1.2f);
            });
        }

        /// <summary>Two branches of laurel leaves climbing either side of a medallion.</summary>
        static void Laurel(Canvas cv, Vector2 c, float R, Color metal)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                // The stem, then the leaves in pairs along it (one outside, one inside), tipped upwards.
                for (int i = 0; i < 9; i++)
                {
                    float a = (90f + side * (18f + i * 16f)) * Mathf.Deg2Rad;        // from the bottom, up each side
                    var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    float along = a + side * Mathf.PI / 2f;                         // the way the branch climbs
                    for (int o = 0; o < 2; o++)
                    {
                        float off = o == 0 ? 2.2f : -1.6f;
                        var pos = c + dir * (R + off);
                        float leaf = along + side * (o == 0 ? 0.55f : -0.45f);
                        float ax = 4.6f - i * 0.15f, ay = 1.9f;
                        int sd = side;
                        cv.Paint(pos, 6f, p => Ellipse(p, pos, leaf, ax, ay), (p, d) =>
                        {
                            var q = Rot(p - pos, -leaf);
                            return Edge(Lit(metal, 1.12f - 0.35f * q.y / ay - 0.12f * sd * q.x / ax), d, 0.6f);
                        });
                    }
                }
            }
        }

        static void Bolt(Canvas cv, Vector2 c, float s, Color metal)
        {
            IconDevice(cv, metal);
            var poly = BoltPoly(c, s);
            Shadow(cv, c, s, p => Poly(p, poly));
            cv.Paint(c, s + 1f, p => Poly(p, poly), (p, d) => Edge(Lit(metal, 1.2f - 0.4f * (p.y - c.y + s) / (2f * s) + 0.1f * (p.x < c.x ? 1f : -1f)), d));
        }

        static void Key(Canvas cv, Vector2 c, Color metal)
        {
            IconDevice(cv, metal);
            Func<Vector2, float> sdf = p =>
            {
                var bow = c + new Vector2(-11f, 0f);
                float d = Mathf.Max(Circle(p, bow, 7f), -Circle(p, bow, 3.2f));
                d = Mathf.Min(d, Box(p, c + new Vector2(4f, 0f), new Vector2(10f, 1.9f), 0.6f));
                d = Mathf.Min(d, Box(p, c + new Vector2(9.5f, 3.6f), new Vector2(1.5f, 2.2f), 0.4f));
                d = Mathf.Min(d, Box(p, c + new Vector2(13.4f, 4f), new Vector2(1.5f, 2.6f), 0.4f));
                return d;
            };
            Shadow(cv, c, 19f, sdf);
            cv.Paint(c, 19f, sdf, (p, d) => Edge(Lit(metal, 1.2f - 0.45f * (p.y - c.y + 7f) / 14f), d));
        }

        static void HeartShape(Canvas cv, Vector2 c, float s, Color metal, bool shine)
        {
            IconDevice(cv, metal);
            Shadow(cv, c, s * 1.3f, p => Heart(p, c, s));
            cv.Paint(c, s * 1.4f, p => Heart(p, c, s), (p, d) =>
            {
                var q = (p - c) / s;
                float lit = 1.2f - 0.4f * (q.y + 1f) * 0.5f;
                float spec = shine ? Mathf.Clamp01(1f - (q - new Vector2(-0.4f, -0.45f)).magnitude / 0.3f) * 0.6f : 0f;
                return Edge(Color.Lerp(Lit(metal, lit), Color.white, spec), d);
            });
        }

        static void Crescent(Canvas cv, Vector2 c, float s, Color metal)
        {
            IconDevice(cv, metal);
            Func<Vector2, float> sdf = p => Mathf.Max(Circle(p, c, s), -Circle(p, c + new Vector2(s * 0.45f, -s * 0.25f), s * 0.82f));
            Shadow(cv, c, s, sdf);
            cv.Paint(c, s + 1f, sdf, (p, d) => Edge(Lit(metal, 1.25f - 0.5f * (p.y - c.y + s) / (2f * s)), d));
            Star(cv, c + new Vector2(s * 0.6f, -s * 0.05f), s * 0.36f, metal);
        }

        static void Rings(Canvas cv, Vector2 c, Color metal)
        {
            IconDevice(cv, metal);
            var a = c + new Vector2(-6.5f, 0f);
            var b = c + new Vector2(6.5f, 0f);
            Func<Vector2, Vector2, float> ring = (p, o) => Mathf.Abs(Circle(p, o, 9f)) - 1.9f;
            Func<Vector2, Vector2, Func<Vector2, float, Color>> shade = (o, _) => (p, d) => Edge(Lit(metal, 1.1f + 0.3f * Vector2.Dot((p - o).normalized, Light.normalized)), d, 0.6f);
            Shadow(cv, c, 18f, p => Mathf.Min(ring(p, a), ring(p, b)));
            cv.Paint(a, 12f, p => ring(p, a), shade(a, a));
            cv.Paint(b, 12f, p => ring(p, b), shade(b, b));
            // Interlocked: the first ring passes back over the second at the top.
            cv.Paint(a, 12f, p => Mathf.Max(ring(p, a), Mathf.Max(p.y - c.y, c.x - p.x)), shade(a, a));
        }

        static void Hole(Canvas cv, Vector2 c, float r, Color metal)
        {
            IconDevice(cv, metal);
            cv.Paint(c, r + 4f, p => Circle(p, c, r + 3f), (p, d) =>
            {
                var q = (p - c) / (r + 3f);
                return Edge(Lit(metal, 0.9f - 0.45f * Vector2.Dot(q, Light.normalized)), d);
            });
            cv.Paint(c, r + 1f, p => Circle(p, c, r), (p, d) =>
            {
                float k = Mathf.Clamp01((p - c).magnitude / r);
                return Color.Lerp(new Color(0.01f, 0.01f, 0.02f), new Color(0.16f, 0.12f, 0.08f), k * k);
            });
        }

        /// <summary>A rounded enamel pin with a metal rim (the monthly year and award pins).</summary>
        static void Pill(Canvas cv, Vector2 c, float hw, float hh, Color metal, Color enamel)
        {
            Func<Vector2, float> outer = p => Box(p, c, new Vector2(hw, hh), hh);
            Shadow(cv, c, hw, outer);
            cv.Paint(c, hw + 1f, outer, (p, d) => Edge(Lit(metal, 1.25f - 0.5f * (p.y - c.y + hh) / (2f * hh)), d));
            cv.Paint(c, hw, p => Box(p, c, new Vector2(hw - 2f, hh - 2f), hh - 2f), (p, d) =>
            {
                float v = (p.y - c.y + hh) / (2f * hh);
                var top = new Color(enamel.r + 0.16f, enamel.g + 0.16f, enamel.b + 0.18f, 1f);
                return Color.Lerp(top, enamel, Mathf.Clamp01(v * 1.6f));
            });
        }

        static void Shadow(Canvas cv, Vector2 c, float r, Func<Vector2, float> sdf)
        {
            var off = new Vector2(0.9f, 1.4f);
            cv.Paint(c + off, r + 2f, p => sdf(p - off) - 0.4f, (p, d) => new Color(0f, 0f, 0f, 0.42f));
        }

        // ---------------- Shading ----------------

        static Color Lit(Color m, float k) => k >= 1f ? Color.Lerp(m, Color.white, Mathf.Clamp01((k - 1f) * 1.3f)) : new Color(m.r * k, m.g * k, m.b * k, 1f);

        /// <summary>Darken just inside a shape's outline (d = its distance, negative inside).</summary>
        static Color Edge(Color c, float d, float w = 0.8f)
        {
            float e = Mathf.Clamp01(-d / w);
            return Color.Lerp(new Color(c.r * 0.35f, c.g * 0.35f, c.b * 0.35f, c.a), c, e);
        }

        // ---------------- Shapes (signed distances, in units) ----------------

        static float Circle(Vector2 p, Vector2 c, float r) => (p - c).magnitude - r;

        static float Box(Vector2 p, Vector2 c, Vector2 half, float round)
        {
            var q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(round, round);
            return new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - round;
        }

        static float Seg(Vector2 p, Vector2 a, Vector2 b, float r)
        {
            var pa = p - a; var ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude - r;
        }

        static Vector2 Rot(Vector2 v, float a) => new Vector2(v.x * Mathf.Cos(a) - v.y * Mathf.Sin(a), v.x * Mathf.Sin(a) + v.y * Mathf.Cos(a));

        static float Ellipse(Vector2 p, Vector2 c, float ang, float ax, float ay)
        {
            var q = Rot(p - c, -ang);
            return (new Vector2(q.x / ax, q.y / ay).magnitude - 1f) * Mathf.Min(ax, ay);
        }

        static float Poly(Vector2 p, Vector2[] v)
        {
            float d = Vector2.Dot(p - v[0], p - v[0]), s = 1f;
            for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
            {
                var e = v[j] - v[i]; var w = p - v[i];
                var b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
                d = Mathf.Min(d, Vector2.Dot(b, b));
                bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
                if ((c1 && c2 && c3) || (!c1 && !c2 && !c3)) s = -s;
            }
            return s * Mathf.Sqrt(d);
        }

        /// <summary>A heart about s across, centred on c.</summary>
        static float Heart(Vector2 p, Vector2 c, float s)
        {
            // (Inigo Quilez's heart: tip at the origin, rising to y = 1; here flipped to y-down and centred.)
            var q = new Vector2(Mathf.Abs(p.x - c.x), -(p.y - c.y)) / (s * 1.6f) + new Vector2(0f, 0.55f);
            float d;
            if (q.y + q.x > 1f) d = (q - new Vector2(0.25f, 0.75f)).magnitude - Mathf.Sqrt(2f) / 4f;
            else
            {
                float m = 0.5f * Mathf.Max(q.x + q.y, 0f);
                d = Mathf.Sqrt(Mathf.Min((q - new Vector2(0f, 1f)).sqrMagnitude, (q - new Vector2(m, m)).sqrMagnitude)) * Mathf.Sign(q.x - q.y);
            }
            return d * s * 1.6f;
        }

        static Vector2[] StarPoly(Vector2 c, float ro, float ri, int n)
        {
            var v = new Vector2[n * 2];
            for (int i = 0; i < v.Length; i++)
            {
                float a = -Mathf.PI / 2f + i * Mathf.PI / n;
                float rad = i % 2 == 0 ? ro : ri;
                v[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
            }
            return v;
        }

        static Vector2[] BoltPoly(Vector2 c, float s)
        {
            Vector2[] u = { new Vector2(0.2f, -1f), new Vector2(-0.5f, 0.12f), new Vector2(-0.04f, 0.12f), new Vector2(-0.25f, 1f), new Vector2(0.5f, -0.18f), new Vector2(0.06f, -0.18f) };
            for (int i = 0; i < u.Length; i++) u[i] = c + u[i] * s;
            return u;
        }

        /// <summary>A drop (rain, or a flame when tall): a round bottom of radius r rising to a point.</summary>
        static Vector2[] DropPoly(Vector2 c, float r, float tip)
        {
            var v = new List<Vector2> { c + new Vector2(0f, -r * tip) };
            for (int i = 0; i <= 16; i++)
            {
                float a = Mathf.Lerp(-35f, 215f, i / 16f) * Mathf.Deg2Rad;
                v.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            return v.ToArray();
        }

        // ---------------- The canvas ----------------

        sealed class Canvas
        {
            public readonly int w, h;
            public readonly Color[] px;
            // Where drawing lands: pixel x shows the design point origin + (x + 0.5) / scale.
            // (Ribbons: Px pixels per unit from the corner. Icons move and shrink the design to fit.)
            public float scale = Px;
            public Vector2 origin;
            public Canvas(int w, int h) { this.w = w; this.h = h; px = new Color[w * h]; }

            /// <summary>From now on, draw k times the size, keeping design point c where it is.</summary>
            public void Zoom(Vector2 c, float k)
            {
                var pix = (c - origin) * scale;
                scale *= k;
                origin = c - pix / scale;
            }

            /// <summary>Paint a shape (anti-aliased by its distance) within a square around c.</summary>
            public void Paint(Vector2 c, float half, Func<Vector2, float> sdf, Func<Vector2, float, Color> col, float alpha = 1f)
            {
                int x0 = Mathf.Max(0, Mathf.FloorToInt((c.x - half - origin.x) * scale) - 1), x1 = Mathf.Min(w - 1, Mathf.CeilToInt((c.x + half - origin.x) * scale) + 1);
                int y0 = Mathf.Max(0, Mathf.FloorToInt((c.y - half - origin.y) * scale) - 1), y1 = Mathf.Min(h - 1, Mathf.CeilToInt((c.y + half - origin.y) * scale) + 1);
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        var p = origin + new Vector2((x + 0.5f) / scale, (y + 0.5f) / scale);
                        float d = sdf(p);
                        float a = Mathf.Clamp01(0.5f - d * scale) * alpha;
                        if (a <= 0f) continue;
                        var c2 = col(p, d);
                        float k = a * c2.a;
                        int i = (h - 1 - y) * w + x;
                        var o = px[i];
                        px[i] = new Color(o.r + (c2.r - o.r) * k, o.g + (c2.g - o.g) * k, o.b + (c2.b - o.b) * k, 1f);
                    }
            }
        }
    }
}
