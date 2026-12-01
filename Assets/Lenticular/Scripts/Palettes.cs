using System;
using UnityEngine;

namespace Lenticular
{
    /// <summary>One colour set for the dimensions, in number order (dimension 1 first; nine colours).</summary>
    public class ColorPalette
    {
        public string name;
        public Color[] colors;
        public string[] colorNames;
        public CastleTuning[] castle; // optional hand-tuned castle colours; otherwise derived
        public Color[] defaultColors; // (Standard only) the built-in colours, for Reset
        public string[] defaultNames;
    }

    /// <summary>Watercolour-castle colours for one universe.</summary>
    [Serializable]
    public class CastleTuning
    {
        public Color stoneA, stoneB, stoneAccent, shadow;
        public Color towerA, towerB, towerAccent;
        public Color floorA, floorB, floorAccent;
        public Color groundA, groundB, groundAccent;
        public Color banner1A, banner1B, banner2A, banner2B;
        public Color ink;
    }

    /// <summary>
    /// The colour palettes players can choose. Everything that's coloured per universe follows
    /// the palette: walls, floors, the grounds outside the maze (in a contrasting colour), the
    /// map, the title glow, and the castle skin (derived from the palette colour, so it always
    /// matches).
    /// </summary>
    public static class Palettes
    {
        static Color C(float r, float g, float b) => new Color(r, g, b);

        public static readonly ColorPalette[] All =
        {
            new ColorPalette
            {
                name = Loc.Mark("Standard"), // the default; players can customise its colours
                colors = new[] { C(0.85f, 0.15f, 0.15f), C(0.15f, 0.35f, 0.90f), C(0.15f, 0.70f, 0.25f), C(0.95f, 0.82f, 0.15f),
                                 C(0.95f, 0.50f, 0.10f), C(0.55f, 0.20f, 0.80f), C(0.10f, 0.75f, 0.85f), C(0.95f, 0.45f, 0.70f), C(0.82f, 0.82f, 0.86f) },
                colorNames = new[] { Loc.Mark("Red"), Loc.Mark("Blue"), Loc.Mark("Green"), Loc.Mark("Yellow"), Loc.Mark("Orange"), Loc.Mark("Purple"), Loc.Mark("Cyan"), Loc.Mark("Pink"), Loc.Mark("Silver") },
                castle = ClassicCastle(),
            },
            new ColorPalette
            {
                name = Loc.Mark("Sunset"),
                colors = new[] { C(0.96f, 0.45f, 0.35f), C(0.82f, 0.22f, 0.55f), C(0.98f, 0.68f, 0.18f), C(0.48f, 0.30f, 0.78f),
                                 C(1.00f, 0.78f, 0.58f), C(0.75f, 0.12f, 0.24f), C(0.95f, 0.86f, 0.35f), C(0.46f, 0.16f, 0.42f), C(0.30f, 0.38f, 0.72f) },
                colorNames = new[] { Loc.Mark("Coral"), Loc.Mark("Magenta"), Loc.Mark("Amber"), Loc.Mark("Violet"), Loc.Mark("Peach"), Loc.Mark("Crimson"), Loc.Mark("Gold"), Loc.Mark("Plum"), Loc.Mark("Dusk") },
            },
            new ColorPalette
            {
                name = Loc.Mark("Ocean"),
                colors = new[] { C(0.08f, 0.60f, 0.62f), C(0.14f, 0.24f, 0.62f), C(0.42f, 0.85f, 0.70f), C(0.42f, 0.70f, 0.96f),
                                 C(0.90f, 0.80f, 0.55f), C(0.95f, 0.50f, 0.45f), C(0.30f, 0.55f, 0.25f), C(0.20f, 0.90f, 0.95f), C(0.88f, 0.90f, 0.93f) },
                colorNames = new[] { Loc.Mark("Teal"), Loc.Mark("Navy"), Loc.Mark("Seafoam"), Loc.Mark("Sky"), Loc.Mark("Sand"), Loc.Mark("Coral"), Loc.Mark("Kelp"), Loc.Mark("Aqua"), Loc.Mark("Pearl") },
            },
            new ColorPalette
            {
                name = Loc.Mark("Forest"),
                colors = new[] { C(0.36f, 0.55f, 0.18f), C(0.55f, 0.34f, 0.18f), C(0.25f, 0.74f, 0.38f), C(0.88f, 0.50f, 0.12f),
                                 C(0.70f, 0.15f, 0.35f), C(0.08f, 0.40f, 0.26f), C(0.90f, 0.88f, 0.78f), C(0.66f, 0.76f, 0.45f), C(0.72f, 0.30f, 0.12f) },
                colorNames = new[] { Loc.Mark("Moss"), Loc.Mark("Bark"), Loc.Mark("Fern"), Loc.Mark("Autumn"), Loc.Mark("Berry"), Loc.Mark("Pine"), Loc.Mark("Birch"), Loc.Mark("Lichen"), Loc.Mark("Rust") },
            },
            new ColorPalette
            {
                name = Loc.Mark("Neon"),
                colors = new[] { C(1.00f, 0.18f, 0.62f), C(0.08f, 0.90f, 1.00f), C(0.62f, 1.00f, 0.12f), C(0.62f, 0.24f, 1.00f),
                                 C(1.00f, 0.45f, 0.05f), C(1.00f, 0.95f, 0.10f), C(0.15f, 0.35f, 1.00f), C(1.00f, 0.10f, 0.20f), C(0.20f, 1.00f, 0.65f) },
                colorNames = new[] { Loc.Mark("Pink"), Loc.Mark("Cyan"), Loc.Mark("Lime"), Loc.Mark("Purple"), Loc.Mark("Orange"), Loc.Mark("Yellow"), Loc.Mark("Blue"), Loc.Mark("Red"), Loc.Mark("Mint") },
            },
            new ColorPalette
            {
                name = Loc.Mark("Pastel"),
                colors = new[] { C(0.96f, 0.64f, 0.70f), C(0.64f, 0.70f, 0.96f), C(0.62f, 0.90f, 0.74f), C(0.98f, 0.90f, 0.58f),
                                 C(0.80f, 0.68f, 0.95f), C(1.00f, 0.78f, 0.62f), C(0.62f, 0.92f, 0.92f), C(0.98f, 0.76f, 0.86f), C(0.74f, 0.84f, 0.66f) },
                colorNames = new[] { Loc.Mark("Rose"), Loc.Mark("Periwinkle"), Loc.Mark("Mint"), Loc.Mark("Butter"), Loc.Mark("Lilac"), Loc.Mark("Peach"), Loc.Mark("Aqua"), Loc.Mark("Blush"), Loc.Mark("Sage") },
            },
            new ColorPalette
            {
                name = Loc.Mark("Royal"),
                colors = new[] { C(0.50f, 0.20f, 0.66f), C(0.90f, 0.72f, 0.18f), C(0.08f, 0.55f, 0.40f), C(0.76f, 0.10f, 0.26f),
                                 C(0.10f, 0.25f, 0.70f), C(0.92f, 0.90f, 0.86f), C(0.95f, 0.60f, 0.15f), C(0.40f, 0.72f, 0.52f), C(0.90f, 0.60f, 0.70f) },
                colorNames = new[] { Loc.Mark("Amethyst"), Loc.Mark("Gold"), Loc.Mark("Emerald"), Loc.Mark("Ruby"), Loc.Mark("Sapphire"), Loc.Mark("Pearl"), Loc.Mark("Topaz"), Loc.Mark("Jade"), Loc.Mark("Quartz") },
            },
            new ColorPalette
            {
                name = Loc.Mark("Arctic"),
                colors = new[] { C(0.72f, 0.90f, 0.98f), C(0.30f, 0.56f, 0.84f), C(0.36f, 0.94f, 0.68f), C(0.86f, 0.74f, 0.96f),
                                 C(0.96f, 0.97f, 1.00f), C(0.18f, 0.24f, 0.50f), C(0.95f, 0.50f, 0.80f), C(0.48f, 0.58f, 0.66f), C(0.98f, 0.80f, 0.45f) },
                colorNames = new[] { Loc.Mark("Ice"), Loc.Mark("Glacier"), Loc.Mark("Aurora"), Loc.Mark("Frost"), Loc.Mark("Snow"), Loc.Mark("Polar"), Loc.Mark("Borealis"), Loc.Mark("Slate"), Loc.Mark("Sun") },
            },
        };

        /// <summary>
        /// Colour-blind colours for the Standard palette (the CUSTOM window's COLOUR-BLIND SAFE button,
        /// and Gameplay Settings > Colour-blind palette). Chosen by simulating protanopia, deuteranopia
        /// and tritanopia (Machado 2009) and pushing the closest pair as far apart as possible in every
        /// one: no two are closer than 36 ΔE under any of them (the other palettes drop to 1-19).
        /// They also differ in lightness.
        /// </summary>
        public static readonly Color[] ColourBlindColors =
        {
            C(0.69f, 0.60f, 0.00f), C(0.26f, 0.56f, 1.00f), C(0.00f, 0.29f, 0.28f), C(0.91f, 1.00f, 0.01f),
            C(0.46f, 0.00f, 1.00f), C(0.52f, 0.20f, 0.03f), C(1.00f, 0.48f, 0.72f), C(0.40f, 1.00f, 0.61f), C(0.41f, 0.10f, 0.54f),
        };

        /// <summary>Are the Standard palette's colours the colour-blind set?</summary>
        public static bool StandardIsColourBlind
        {
            get
            {
                for (int i = 0; i < Standard.colors.Length; i++)
                    if (!Same(Standard.colors[i], ColourBlindColors[i])) return false;
                return true;
            }
        }

        public static ColorPalette Get(int index) => All[Mathf.Clamp(index, 0, All.Length - 1)];

        // ---------------- The Standard palette: customisable ----------------

        /// <summary>The default palette, whose colours players can customise (index 0).</summary>
        public static ColorPalette Standard => All[0];
        const string StandardKey = "Lenticular.StandardColors";

        static Palettes()
        {
            Standard.defaultColors = (Color[])Standard.colors.Clone();
            Standard.defaultNames = (string[])Standard.colorNames.Clone();
        }

        /// <summary>Has the player changed any of the Standard colours?</summary>
        public static bool StandardCustomised
        {
            get
            {
                for (int i = 0; i < Standard.colors.Length; i++)
                    if (!Same(Standard.colors[i], Standard.defaultColors[i])) return true;
                return false;
            }
        }

        static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) < 0.002f && Mathf.Abs(a.g - b.g) < 0.002f && Mathf.Abs(a.b - b.b) < 0.002f;

        /// <summary>Load the player's saved Standard colours (call once at start-up).</summary>
        public static void LoadStandard()
        {
            string saved = PlayerPrefs.GetString(StandardKey, "");
            var parts = saved.Split(';');
            var cols = (Color[])Standard.defaultColors.Clone();
            for (int i = 0; i < cols.Length && i < parts.Length; i++)
                if (ColorUtility.TryParseHtmlString("#" + parts[i], out var c)) cols[i] = c;
            Apply(cols);
        }

        /// <summary>Use these colours for the Standard palette (and save them).</summary>
        public static void SetStandard(Color[] cols)
        {
            Apply(cols);
            var hex = new string[Standard.colors.Length];
            for (int i = 0; i < hex.Length; i++) hex[i] = ColorUtility.ToHtmlStringRGB(Standard.colors[i]);
            if (StandardCustomised) PlayerPrefs.SetString(StandardKey, string.Join(";", hex));
            else PlayerPrefs.DeleteKey(StandardKey);
            PlayerPrefs.Save();
        }

        /// <summary>Back to the built-in Standard colours.</summary>
        public static void ResetStandard() => SetStandard(Standard.defaultColors);

        static void Apply(Color[] cols)
        {
            for (int i = 0; i < Standard.colors.Length && i < cols.Length; i++)
            {
                var c = cols[i]; c.a = 1f;
                Standard.colors[i] = c;
            }
            var names = NamesFor(Standard.colors);
            for (int i = 0; i < names.Length; i++) Standard.colorNames[i] = names[i];
        }

        /// <summary>
        /// Names for a set of Standard colours: unchanged colours keep their names (Red, Blue...);
        /// changed ones are named from their hue ("Teal", "Dark Pink"...), numbered if a name repeats.
        /// </summary>
        public static string[] NamesFor(Color[] cols)
        {
            var names = new string[cols.Length];
            for (int i = 0; i < cols.Length; i++)
                names[i] = i < Standard.defaultColors.Length && Same(cols[i], Standard.defaultColors[i]) ? Standard.defaultNames[i] : NameOf(cols[i]);
            for (int i = 0; i < names.Length; i++)
            {
                int n = 1;
                for (int j = 0; j < i; j++) if (names[j] == names[i] || names[j].StartsWith(names[i] + " ")) n++;
                if (n > 1) names[i] = $"{names[i]} {n}";
            }
            return names;
        }

        /// <summary>A plain colour name for any colour, from its hue, saturation and brightness.</summary>
        public static string NameOf(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            if (v < 0.12f) return Loc.Mark("Black");
            if (s < 0.14f) return v > 0.88f ? Loc.Mark("White") : v > 0.6f ? Loc.Mark("Silver") : v > 0.32f ? Loc.Mark("Grey") : Loc.Mark("Charcoal");
            string[] hues = { Loc.Mark("Red"), Loc.Mark("Orange"), Loc.Mark("Yellow"), Loc.Mark("Lime"), Loc.Mark("Green"), Loc.Mark("Teal"), Loc.Mark("Cyan"), Loc.Mark("Sky"), Loc.Mark("Blue"), Loc.Mark("Indigo"), Loc.Mark("Purple"), Loc.Mark("Magenta"), Loc.Mark("Pink"), Loc.Mark("Red") };
            float[] edges = { 0.03f, 0.10f, 0.18f, 0.25f, 0.42f, 0.48f, 0.54f, 0.60f, 0.69f, 0.75f, 0.83f, 0.90f, 0.965f, 1.01f };
            int k = 0;
            while (k < edges.Length - 1 && h >= edges[k]) k++;
            string name = hues[k];
            if (k == 1 && v < 0.6f) name = Loc.Mark("Brown");
            else if (v < 0.42f) name = "Dark " + name;
            else if (s < 0.38f && v > 0.8f) name = "Pale " + name;
            return name;
        }

        // Every "Dark ..." and "Pale ..." name NameOf can make, whole, so they reach the translation
        // table (the names stay English data and are translated where they're drawn).
        internal static readonly string[] ShadeNamesForTable =
        {
            Loc.Mark("Dark Red"), Loc.Mark("Dark Yellow"), Loc.Mark("Dark Lime"), Loc.Mark("Dark Green"), Loc.Mark("Dark Teal"), Loc.Mark("Dark Cyan"),
            Loc.Mark("Dark Sky"), Loc.Mark("Dark Blue"), Loc.Mark("Dark Indigo"), Loc.Mark("Dark Purple"), Loc.Mark("Dark Magenta"), Loc.Mark("Dark Pink"),
            Loc.Mark("Pale Red"), Loc.Mark("Pale Orange"), Loc.Mark("Pale Yellow"), Loc.Mark("Pale Lime"), Loc.Mark("Pale Green"), Loc.Mark("Pale Teal"), Loc.Mark("Pale Cyan"),
            Loc.Mark("Pale Sky"), Loc.Mark("Pale Blue"), Loc.Mark("Pale Indigo"), Loc.Mark("Pale Purple"), Loc.Mark("Pale Magenta"), Loc.Mark("Pale Pink"),
        };

        /// <summary>
        /// A colour or dimension name in the language in use. Most are in the translation table as
        /// they are; a repeated Standard colour's name carries a number ("Teal 2"), which isn't, so
        /// the name is translated and the number put back after it.
        /// </summary>
        public static string Shown(string name)
        {
            if (string.IsNullOrEmpty(name)) return name;
            int space = name.LastIndexOf(' ');
            if (space > 0 && int.TryParse(name.Substring(space + 1), out int n))
                return Loc.Keep(Loc.T(name.Substring(0, space)) + " " + n);
            return Loc.T(name);
        }

        /// <summary>Castle colours for a dimension: the hand-tuned set while that colour is unchanged, otherwise derived.</summary>
        public static CastleTuning CastleFor(ColorPalette p, int universe) =>
            p.castle != null && universe < p.castle.Length && (p.defaultColors == null || Same(p.colors[universe], p.defaultColors[universe]))
                ? p.castle[universe] : DeriveCastle(p.colors[universe]);

        static float Luminance(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        static Color Hsv(float h, float s, float v) => Color.HSVToRGB(Mathf.Repeat(h, 1f), Mathf.Clamp01(s), Mathf.Clamp01(v));

        /// <summary>
        /// Colour for the grounds outside a plain maze: the wall's complementary hue, darkened
        /// for light walls and lightened for dark walls so the maze edge always stands out.
        /// </summary>
        public static Color PlainGrounds(Color wall)
        {
            Color.RGBToHSV(wall, out float h, out float s, out _);
            bool lightWall = Luminance(wall) > 0.5f;
            return Hsv(h + 0.5f, Mathf.Max(0.25f, s * 0.45f), lightWall ? 0.26f : 0.66f);
        }

        /// <summary>A full watercolour castle colour set built from one palette colour.</summary>
        public static CastleTuning DeriveCastle(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out float v);
            float ch = h + 0.5f; // complementary hue for the grounds and banners
            float groundV = Luminance(c) > 0.55f ? 0.45f : 0.84f;
            s = Mathf.Max(s, 0.25f);

            return new CastleTuning
            {
                stoneA = Hsv(h + 0.02f, s * 0.72f, Mathf.Max(v, 0.75f) * 1.05f),
                stoneB = Hsv(h - 0.025f, s * 0.95f, v * 0.7f),
                stoneAccent = Hsv(h + 0.08f, 0.7f, 0.96f),
                shadow = Hsv(0.74f, 0.6f, 0.46f),
                towerA = Hsv(h + 0.03f, s * 0.6f, 0.95f),
                towerB = Hsv(h - 0.02f, s * 0.85f, v * 0.78f),
                towerAccent = Hsv(h + 0.1f, 0.6f, 0.98f),
                floorA = Hsv(h + 0.01f, s * 0.7f, v * 0.92f),
                floorB = Hsv(h - 0.02f, s * 0.85f, v * 0.55f),
                floorAccent = Hsv(h + 0.06f, 0.7f, 0.92f),
                groundA = Hsv(ch + 0.06f, 0.55f, groundV),
                groundB = Hsv(ch - 0.06f, 0.65f, groundV * 0.6f),
                groundAccent = Hsv(ch + 0.15f, 0.6f, groundV * 0.95f),
                banner1A = Hsv(ch, 0.75f, 0.75f),
                banner1B = Hsv(ch, 0.85f, 0.45f),
                banner2A = Hsv(h + 0.12f, 0.75f, 0.97f),
                banner2B = Hsv(h + 0.08f, 0.8f, 0.8f),
                ink = Hsv(h, 0.6f, 0.15f),
            };
        }

        /// <summary>The original hand-tuned castle colours for the Classic palette.</summary>
        static CastleTuning[] ClassicCastle() => new[]
        {
            new CastleTuning // Red
            {
                stoneA = C(0.90f, 0.42f, 0.36f), stoneB = C(0.60f, 0.13f, 0.20f), stoneAccent = C(0.96f, 0.62f, 0.28f), shadow = C(0.33f, 0.17f, 0.46f),
                towerA = C(0.95f, 0.52f, 0.40f), towerB = C(0.66f, 0.18f, 0.22f), towerAccent = C(0.98f, 0.75f, 0.35f),
                floorA = C(0.82f, 0.38f, 0.28f), floorB = C(0.48f, 0.12f, 0.18f), floorAccent = C(0.92f, 0.58f, 0.24f),
                groundA = C(0.88f, 0.70f, 0.32f), groundB = C(0.16f, 0.44f, 0.44f), groundAccent = C(0.52f, 0.62f, 0.22f),
                banner1A = C(0.58f, 0.30f, 0.72f), banner1B = C(0.32f, 0.12f, 0.48f),
                banner2A = C(0.98f, 0.80f, 0.32f), banner2B = C(0.86f, 0.46f, 0.16f),
                ink = C(0.17f, 0.07f, 0.13f),
            },
            new CastleTuning // Blue
            {
                stoneA = C(0.46f, 0.60f, 0.92f), stoneB = C(0.14f, 0.24f, 0.62f), stoneAccent = C(0.55f, 0.85f, 0.90f), shadow = C(0.30f, 0.16f, 0.50f),
                towerA = C(0.56f, 0.68f, 0.95f), towerB = C(0.20f, 0.30f, 0.70f), towerAccent = C(0.70f, 0.90f, 0.95f),
                floorA = C(0.40f, 0.52f, 0.84f), floorB = C(0.12f, 0.18f, 0.50f), floorAccent = C(0.55f, 0.76f, 0.88f),
                groundA = C(0.95f, 0.62f, 0.28f), groundB = C(0.68f, 0.28f, 0.16f), groundAccent = C(0.92f, 0.80f, 0.40f),
                banner1A = C(0.88f, 0.26f, 0.26f), banner1B = C(0.55f, 0.10f, 0.16f),
                banner2A = C(0.98f, 0.80f, 0.32f), banner2B = C(0.86f, 0.46f, 0.16f),
                ink = C(0.08f, 0.08f, 0.20f),
            },
            new CastleTuning // Green
            {
                stoneA = C(0.52f, 0.80f, 0.45f), stoneB = C(0.12f, 0.45f, 0.22f), stoneAccent = C(0.86f, 0.86f, 0.36f), shadow = C(0.22f, 0.20f, 0.46f),
                towerA = C(0.60f, 0.85f, 0.50f), towerB = C(0.18f, 0.52f, 0.28f), towerAccent = C(0.90f, 0.88f, 0.45f),
                floorA = C(0.46f, 0.70f, 0.38f), floorB = C(0.10f, 0.35f, 0.18f), floorAccent = C(0.76f, 0.76f, 0.35f),
                groundA = C(0.80f, 0.46f, 0.72f), groundB = C(0.42f, 0.18f, 0.52f), groundAccent = C(0.94f, 0.56f, 0.56f),
                banner1A = C(0.88f, 0.26f, 0.26f), banner1B = C(0.55f, 0.10f, 0.16f),
                banner2A = C(0.98f, 0.80f, 0.32f), banner2B = C(0.86f, 0.46f, 0.16f),
                ink = C(0.07f, 0.14f, 0.09f),
            },
            new CastleTuning // Yellow
            {
                stoneA = C(0.98f, 0.86f, 0.42f), stoneB = C(0.82f, 0.58f, 0.12f), stoneAccent = C(0.98f, 0.60f, 0.30f), shadow = C(0.42f, 0.26f, 0.52f),
                towerA = C(1.00f, 0.90f, 0.52f), towerB = C(0.86f, 0.64f, 0.18f), towerAccent = C(0.98f, 0.70f, 0.36f),
                floorA = C(0.92f, 0.76f, 0.36f), floorB = C(0.66f, 0.44f, 0.10f), floorAccent = C(0.95f, 0.58f, 0.28f),
                groundA = C(0.46f, 0.50f, 0.86f), groundB = C(0.26f, 0.20f, 0.56f), groundAccent = C(0.30f, 0.66f, 0.70f),
                banner1A = C(0.58f, 0.30f, 0.72f), banner1B = C(0.32f, 0.12f, 0.48f),
                banner2A = C(0.24f, 0.60f, 0.62f), banner2B = C(0.10f, 0.34f, 0.40f),
                ink = C(0.20f, 0.12f, 0.06f),
            },
        };
    }
}
