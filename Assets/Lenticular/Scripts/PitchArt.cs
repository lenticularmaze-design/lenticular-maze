using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Art shared by The Pitch (maze skin) and the Footballer (runner): cel-shaded ("toon")
    /// materials and the textures drawn in code (mown grass, netting, LED ad boards, the stadium
    /// scoreboard, the ball).
    /// </summary>
    public static class PitchArt
    {
        static Shader s_toon;
        static Texture2D s_ball;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_toon = null; s_ball = null; }

        /// <summary>The cel-shading shader (Resources/Toon.shader), or null if it's missing.</summary>
        public static Shader ToonShader
        {
            get
            {
                if (s_toon == null) s_toon = Shader.Find("Lenticular/Toon");
                return s_toon != null && s_toon.isSupported ? s_toon : null;
            }
        }

        /// <summary>
        /// A cel-shaded material (plain URP Lit if the toon shader isn't there). outline: the ink
        /// outline round it (off for flat ground, paint and tiny things far away).
        /// </summary>
        public static Material Toon(string name, Color color, Shader fallback, bool outline = true, float spec = 0.3f, float rim = 0.25f)
        {
            var shader = ToonShader;
            var m = new Material(shader != null ? shader : fallback) { name = name };
            m.SetColor("_BaseColor", color);
            if (shader != null)
            {
                m.SetFloat("_SpecStrength", spec);
                m.SetFloat("_RimStrength", rim);
                if (!outline) m.SetShaderPassEnabled("SRPDefaultUnlit", false);
            }
            else m.SetFloat("_Smoothness", 0.25f);
            return m;
        }

        /// <summary>Make a toon material glow (its texture's pattern glows, if it has one).</summary>
        public static void Glow(Material m, Color emission)
        {
            m.SetColor("_EmissionColor", emission);
            if (m.shader != ToonShader)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
        }

        /// <summary>See-through where the texture is clear (nets): alpha clip, both sides drawn.</summary>
        public static void CutOut(Material m)
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
        }

        static Texture2D NewTex(string name, int w, int h, bool mips = true) =>
            new Texture2D(w, h, TextureFormat.RGBA32, mips) { name = name, wrapMode = TextureWrapMode.Repeat };

        /// <summary>
        /// Mown pitch grass, 12 m per repeat (laid by world position): a light stripe and a dark
        /// stripe, 6 m each, with fine mower streaks and a little unevenness.
        /// </summary>
        public static Texture2D Grass()
        {
            const int s = 128;
            var tex = NewTex("PitchGrass", s, s);
            var px = new Color[s * s];
            var light = new Color(0.4f, 0.72f, 0.28f);
            var dark = new Color(0.31f, 0.6f, 0.22f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                var c = x < s / 2 ? light : dark;
                float streak = 0.97f + 0.05f * Mathf.PerlinNoise(x * 0.9f, y * 0.04f);
                float patch = 0.96f + 0.06f * Mathf.PerlinNoise(x * 0.07f + 13f, y * 0.07f);
                c *= streak * patch;
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Netting: a square mesh of white cord (see-through between).</summary>
        public static Texture2D Net()
        {
            const int s = 32;
            var tex = NewTex("PitchNet", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool cord = x < 2 || y < 2; // (one square per repeat: thin cord, wide gaps)
                px[y * s + x] = cord ? new Color(0.96f, 0.96f, 0.97f, 1f) : new Color(1f, 1f, 1f, 0f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// An LED ad board (its glow follows this, in the dimension's colour): a bright field with
        /// chunky dark "lettering" (two made-up brand names) and a row of chevrons between them.
        /// </summary>
        public static Texture2D LedAds()
        {
            const int w = 256, h = 64;
            var tex = NewTex("PitchLedAds", w, h);
            var px = new Color[w * h];
            var rng = new System.Random(2026);
            // Letters: blocks of a few columns with gaps, at two "words".
            var ink = new bool[w * h];
            void Word(int x0, int letters)
            {
                int x = x0;
                for (int l = 0; l < letters; l++)
                {
                    int lw = 10 + rng.Next(5);
                    int shape = rng.Next(4);
                    for (int i = 0; i < lw; i++)
                    for (int j = 18; j < 46; j++)
                    {
                        bool stroke = i < 3 || i >= lw - 3;                                     // two uprights
                        if (shape == 1) stroke |= j < 21 || j >= 43;                            // a box
                        else if (shape == 2) stroke = i < 3 || j < 21 || (j >= 30 && j < 33);  // an E / F
                        else if (shape == 3) stroke = j < 21 || (i >= lw / 2 - 1 && i <= lw / 2 + 1); // a T
                        if (stroke) ink[j * w + x + i] = true;
                    }
                    x += lw + 4;
                }
            }
            Word(12, 6);
            Word(150, 5);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = 1f;
                if (ink[y * w + x]) v = 0.12f;
                // Chevrons between the words.
                int cx = x - 112;
                if (cx >= 0 && cx < 30 && Mathf.Abs((cx % 10) - Mathf.Abs(y - 32) * 0.3f) < 2.2f) v = 0.12f;
                // A thin dark rule along the top and bottom (the board's edge).
                if (y < 3 || y >= h - 3) v = 0.25f;
                // LED pixels: a faint grid.
                if (x % 4 == 0 || y % 4 == 0) v *= 0.9f;
                px[y * w + x] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // 3x5 pixel glyphs for the scoreboard.
        static readonly string[] Glyphs =
        {
            "111101101101111", // 0
            "010110010010111", // 1
            "111001111100111", // 2
            "111001111001111", // 3
            "101101111001001", // 4
            "111100111001111", // 5
            "111100111101111", // 6
            "111001001001001", // 7
            "111101111101111", // 8
            "111101111001111", // 9
            "000000111000000", // -
            "000010000010000", // :
        };

        /// <summary>The big screen: a dark panel with a bright header bar, the score (2 - 1) and the clock (89:59).</summary>
        public static Texture2D Scoreboard()
        {
            const int w = 256, h = 128;
            var tex = NewTex("PitchScoreboard", w, h, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.04f, 0.05f, 0.1f, 1f);
            void Fill(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) if (x >= 0 && x < w && y >= 0 && y < h) px[y * w + x] = c; }
            void Glyph(int g, int x0, int y0, int scale, Color c)
            {
                for (int gy = 0; gy < 5; gy++)
                for (int gx = 0; gx < 3; gx++)
                    if (Glyphs[g][gy * 3 + gx] == '1') Fill(x0 + gx * scale, y0 + (4 - gy) * scale, x0 + (gx + 1) * scale, y0 + (5 - gy) * scale, c);
            }
            var white = new Color(1f, 1f, 1f, 1f);
            var gold = new Color(1f, 0.82f, 0.25f, 1f);
            Fill(0, h - 22, w, h, new Color(0.85f, 0.88f, 0.95f, 1f));       // header bar
            Fill(8, h - 18, 60, h - 6, new Color(0.15f, 0.2f, 0.45f, 1f));   // (team badge blocks in the bar)
            Fill(w - 60, h - 18, w - 8, h - 6, new Color(0.6f, 0.12f, 0.12f, 1f));
            // Score: 2 - 1, big.
            Glyph(2, 52, 38, 9, white);
            Glyph(10, 110, 38, 9, white);
            Glyph(1, 170, 38, 9, white);
            // Clock: 89:59, small, in gold.
            int cx = 92;
            foreach (int g in new[] { 8, 9, 11, 5, 9 }) { Glyph(g, cx, 10, 4, gold); cx += 16; }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>The match ball: white panels with dark pentagon patches (wrapped round a ball's UVs).</summary>
        public static Texture2D Ball()
        {
            if (s_ball != null) return s_ball;
            const int w = 64, h = 32;
            s_ball = NewTex("MatchBall", w, h);
            var px = new Color[w * h];
            // Patch centres (u, v) spread round the ball.
            var spots = new[] { new Vector2(0.1f, 0.5f), new Vector2(0.35f, 0.5f), new Vector2(0.6f, 0.5f), new Vector2(0.85f, 0.5f),
                                new Vector2(0.22f, 0.18f), new Vector2(0.72f, 0.18f), new Vector2(0.47f, 0.82f), new Vector2(0.97f, 0.82f),
                                new Vector2(0.5f, 0.0f), new Vector2(0.5f, 1.0f) };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = x / (float)w, v = y / (float)h;
                var c = new Color(0.97f, 0.97f, 0.96f, 1f);
                foreach (var s in spots)
                {
                    float du = Mathf.Abs(u - s.x); du = Mathf.Min(du, 1f - du);
                    float dv = (v - s.y) * 0.5f;
                    if (du * du + dv * dv < 0.0042f) { c = new Color(0.1f, 0.1f, 0.12f, 1f); break; }
                }
                px[y * w + x] = c;
            }
            s_ball.SetPixels(px);
            s_ball.Apply(true);
            return s_ball;
        }
    }
}
