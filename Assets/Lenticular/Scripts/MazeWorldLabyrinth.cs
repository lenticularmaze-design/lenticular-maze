using UnityEngine;

namespace Lenticular
{
    // ---------------- The Labyrinth: materials and textures ----------------
    public partial class MazeWorld
    {
        public bool LabyrinthStyle => MazeSkinIndex == 17;

        sealed class LabShared
        {
            public Material wall, floor, outer, ground, dark, stone, fresco, bone, olive, bark, cypress, sea, mountain, thread, gold, sand, hill, sail, hide, sun, sunHalo, snow, iron, steel, leather;
            public Texture2D meander;
        }

        LabShared _lab;

        void CreateLabyrinthMaterials()
        {
            Material L(string name, Color c, float smooth = 0.15f, float metal = 0f)
            {
                var m = new Material(litShader) { name = name };
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                return m;
            }
            Material T(string name, Texture2D tex, Color c, float smooth = 0.12f)
            {
                var m = L(name, c, smooth);
                m.SetTexture("_BaseMap", tex);
                return m;
            }
            var p = new LabShared
            {
                wall = T("LabPlaster", MakeLabPlasterTexture(), Color.white, 0.1f),
                floor = T("LabFlagstones", MakeLabFlagstoneTexture(), Color.white, 0.18f),
                outer = T("LabCyclopean", MakeLabCyclopeanTexture(), Color.white, 0.08f),
                ground = T("LabEarth", MakeLabEarthTexture(), Color.white, 0.05f),
                dark = L("LabBlack", new Color(0.09f, 0.08f, 0.08f), 0.3f),
                stone = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.78f, 0.72f, 0.62f), 0.12f),
                fresco = T("LabFresco", MakeLabFrescoTexture(), Color.white, 0.1f),
                bone = L("LabBone", new Color(0.9f, 0.86f, 0.74f), 0.25f),
                olive = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, new Color(0.62f, 0.72f, 0.56f), 0.15f, new Vector2(2f, 2f)),
                bark = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.52f, 0.44f, 0.36f), 0.1f, new Vector2(1f, 3f)),
                cypress = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, new Color(0.38f, 0.52f, 0.36f), 0.15f, new Vector2(2f, 4f)),
                sea = L("LabSea", new Color(0.4f, 0.4f, 0.62f), 0.6f),   // (the wine-dark sea at dusk: Hydro Race's ripples, tinted; it drifts, see RippleWater)
                mountain = L("LabMountain", new Color(0.36f, 0.3f, 0.36f), 0.05f),
                thread = L("LabThread", new Color(0.78f, 0.08f, 0.1f), 0.3f),
                gold = L("LabGold", new Color(0.86f, 0.66f, 0.26f), 0.7f, 0.9f),
                // (The war axe the Minotaur carries, hung on the walls: as his.)
                iron = L("LabIron", new Color(0.17f, 0.17f, 0.18f), 0.45f, 0.85f),
                steel = L("LabSteel", new Color(0.78f, 0.8f, 0.84f), 0.75f, 1f),
                leather = L("LabLeather", new Color(0.2f, 0.12f, 0.08f), 0.25f),
                meander = MakeLabMeanderTexture(),
            };
            if (_hydroWater != null) p.sea.SetTexture("_BaseMap", _hydroWater.GetTexture("_BaseMap"));
            // The country round the palace: the beach, the dry hills, linen sails, the red bulls' hide, snow on Mount Ida.
            p.sand = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.88f, 0.76f, 0.56f), 0.1f, new Vector2(3f, 3f));
            p.hill = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.62f, 0.54f, 0.38f), 0.06f, new Vector2(6f, 6f));
            p.sail = L("LabSail", new Color(0.92f, 0.87f, 0.76f), 0.08f);
            p.hide = L("LabHide", new Color(0.44f, 0.24f, 0.15f), 0.3f);
            p.snow = L("LabSnow", new Color(0.96f, 0.84f, 0.8f), 0.1f);
            // The setting sun and its glow: the moon's shader (it shines through the haze), in gold.
            var sunShader = Shader.Find("Lenticular/Moon");
            p.sun = sunShader != null ? new Material(sunShader) { name = "LabSun" } : L("LabSun", new Color(1f, 0.8f, 0.45f));
            p.sun.SetColor("_Color", new Color(1.6f, 0.95f, 0.45f));
            p.sun.SetFloat("_Power", 0.25f);
            p.sun.SetFloat("_Seas", 0f);
            p.sunHalo = sunShader != null ? new Material(sunShader) { name = "LabSunHalo" } : L("LabSunHalo", new Color(1f, 0.6f, 0.3f));
            p.sunHalo.SetColor("_Color", new Color(0.7f, 0.3f, 0.14f));
            p.sunHalo.SetFloat("_Power", 5f);
            p.sunHalo.SetFloat("_Seas", 0f);
            _lab = p;
        }

        /// <summary>One dimension's Labyrinth materials: its own coloured paint, and the shared rest.</summary>
        void AssignLabyrinthSkin(MazeGeometry.Skin s, int i)
        {
            var p = _lab;
            var paint = new Material(litShader) { name = $"U{i}_LabPaint" };
            paint.SetFloat("_Smoothness", 0.2f);
            s.labColor = paint;
            var meander = new Material(litShader) { name = $"U{i}_LabMeander" };
            meander.SetTexture("_BaseMap", p.meander);
            meander.SetFloat("_Smoothness", 0.15f);
            s.labMeander = meander;
            s.labWall = p.wall; s.labFloor = p.floor; s.labOuter = p.outer; s.labGround = p.ground; s.labDark = p.dark; s.labStone = p.stone;
            s.labFresco = p.fresco; s.labBone = p.bone; s.labOlive = p.olive; s.labBark = p.bark; s.labCypress = p.cypress; s.labSea = p.sea;
            s.labMountain = p.mountain; s.labThread = p.thread; s.labGold = p.gold;
            s.labIron = p.iron; s.labSteel = p.steel; s.labLeather = p.leather;
            s.labSand = p.sand; s.labHill = p.hill; s.labSail = p.sail; s.labHide = p.hide; s.labSun = p.sun; s.labSunHalo = p.sunHalo; s.labSnow = p.snow;
        }

        /// <summary>The Labyrinth in this dimension's colour: the painted dado, the columns, the Greek-key frieze.</summary>
        static void ApplyLabyrinthPalette(MazeGeometry.Skin s, Color color)
        {
            color.a = 1f;
            // (Earthy: the colour as a Minoan mineral paint, a touch muted.)
            var paint = Color.Lerp(color, new Color(0.55f, 0.45f, 0.38f), 0.18f); paint.a = 1f;
            s.labColor.SetColor("_BaseColor", paint);
            s.labMeander.SetColor("_BaseColor", paint);
        }

        // ---------------- Textures ----------------

        /// <summary>Lime plaster over stone (3 m per repeat): a warm cream wash, soft trowel marks, hairline cracks, and patches where it's fallen away to the blocks beneath.</summary>
        static Texture2D MakeLabPlasterTexture()
        {
            const int s = 128;
            var tex = NewTex("LabPlaster", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float wash = 0.9f + 0.08f * Mathf.PerlinNoise(x * 0.04f, y * 0.04f) + 0.04f * Mathf.PerlinNoise(x * 0.2f + 5f, y * 0.2f);
                var c = new Color(0.93f, 0.86f, 0.72f) * wash;
                // Fallen plaster: the ashlar shows through (blocks with dark joints).
                float patch = Mathf.PerlinNoise(x * 0.035f + 40f, y * 0.035f + 12f);
                if (patch > 0.68f)
                {
                    int row = y / 21, bx = x + (row % 2) * 16;
                    bool joint = y % 21 < 2 || bx % 32 < 2;
                    c = joint ? new Color(0.42f, 0.36f, 0.3f) : new Color(0.76f, 0.68f, 0.56f) * (0.92f + 0.12f * Mathf.PerlinNoise(bx / 32 * 3f, row * 2f));
                    if (patch < 0.71f) c *= 0.75f; // the plaster's broken edge
                }
                // Hairline cracks.
                float crack = Mathf.Abs(Mathf.PerlinNoise(x * 0.09f, y * 0.09f + 30f) - 0.5f);
                if (crack < 0.012f) c *= 0.78f;
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Worn flagstones (3 m per repeat): big slabs of uneven size in staggered rows, dusty joints, a polished hollow down the middle where feet have passed.</summary>
        static Texture2D MakeLabFlagstoneTexture()
        {
            const int s = 128;
            var tex = NewTex("LabFlagstones", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int row = y / 32, shift = (row * 23) % 64, w = row % 2 == 0 ? 64 : 43;
                int bx = (x + shift) % s;
                int col = Mathf.Min(bx / w, s / w - 1), lx = bx - col * w, ly = y % 32;
                bool joint = ly < 2 || lx < 2;
                float tone = 0.86f + 0.14f * ClayKit.Hash01(row * 31 + col * 7 + 3);
                float grain = 0.92f + 0.1f * Mathf.PerlinNoise(x * 0.18f, y * 0.18f);
                var c = new Color(0.74f, 0.68f, 0.58f) * (tone * grain);
                if (joint) c = new Color(0.36f, 0.31f, 0.26f);
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Cyclopean masonry for the outer walls (4 m per repeat): huge irregular boulders fitted together, rough and weathered, deep shadowed joints.</summary>
        static Texture2D MakeLabCyclopeanTexture()
        {
            const int s = 128;
            var tex = NewTex("LabCyclopean", s, s);
            var px = new Color[s * s];
            // Stone centres (wrapping), each pixel takes the nearest: big polygonal stones.
            var rng = new System.Random(1450);
            var pts = new Vector2[18];
            for (int i = 0; i < pts.Length; i++) pts[i] = new Vector2((float)rng.NextDouble() * s, (float)rng.NextDouble() * s);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d1 = 1e9f, d2 = 1e9f; int nearest = 0;
                for (int i = 0; i < pts.Length; i++)
                {
                    float dx = Mathf.Abs(x - pts[i].x), dy = Mathf.Abs(y - pts[i].y);
                    dx = Mathf.Min(dx, s - dx); dy = Mathf.Min(dy, s - dy);
                    float d = dx * dx + dy * dy * 1.4f;
                    if (d < d1) { d2 = d1; d1 = d; nearest = i; }
                    else if (d < d2) d2 = d;
                }
                float edge = Mathf.Sqrt(d2) - Mathf.Sqrt(d1);
                float tone = 0.78f + 0.22f * ClayKit.Hash01(nearest * 13 + 1);
                float rough = 0.85f + 0.2f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                var c = new Color(0.66f, 0.6f, 0.52f) * (tone * rough);
                c *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01(edge / 5f)); // darker toward each joint
                if (edge < 1.3f) c = new Color(0.2f, 0.17f, 0.15f);
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Dry Cretan earth outside the palace: ochre dirt, pale stones and tufts of sunburnt grass.</summary>
        static Texture2D MakeLabEarthTexture()
        {
            const int s = 128;
            var tex = NewTex("LabEarth", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(1700);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.06f, y * 0.06f);
                var c = Color.Lerp(new Color(0.66f, 0.54f, 0.38f), new Color(0.56f, 0.56f, 0.34f), Mathf.Clamp01(Mathf.PerlinNoise(x * 0.03f + 9f, y * 0.03f) * 1.6f - 0.4f));
                c *= 0.9f + 0.18f * n;
                if (rng.NextDouble() < 0.01) c = new Color(0.82f, 0.78f, 0.7f);
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// The Greek key (meander) frieze: a running key pattern in dark lines on a light field
        /// (the field takes the dimension's colour from the material). One key per 32 px.
        /// </summary>
        static Texture2D MakeLabMeanderTexture()
        {
            const int w = 128, h = 32;
            var tex = NewTex("LabMeander", w, h);
            var px = new Color[w * h];
            // One key unit on an 8x8 grid (1 = line), repeated along.
            string[] key =
            {
                "11111111",
                "10000001",
                "10111101",
                "10100101",
                "10100001",
                "10111111",
                "10000000",
                "11111111",
            };
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int gx = (x % 32) / 4, gy = 7 - y / 4;
                bool line = key[gy][gx] == '1';
                float v = line ? 0.12f : 1f;
                px[y * w + x] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// A Minoan bull-leaping fresco: a pale blue ground, a charging red-brown bull with long
        /// horns, an acrobat vaulting over its back, a wavy border of spirals above and below.
        /// </summary>
        static Texture2D MakeLabFrescoTexture()
        {
            const int w = 192, h = 96;
            var tex = NewTex("LabFresco", w, h, false);
            var px = new Color[w * h];
            var sky = new Color(0.62f, 0.78f, 0.86f);
            var bull = new Color(0.55f, 0.22f, 0.14f);
            var skin = new Color(0.8f, 0.42f, 0.28f);
            var border = new Color(0.86f, 0.74f, 0.4f);
            bool In(float x, float y, float cx, float cy, float rx, float ry) => (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) < 1f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = sky * (0.94f + 0.08f * Mathf.PerlinNoise(x * 0.07f, y * 0.07f));
                // The bull: body, head, legs mid-gallop, horns sweeping forward.
                if (In(x, y, 92, 44, 40, 15) || In(x, y, 138, 50, 13, 10) || In(x, y, 150, 46, 7, 6)) c = bull;
                foreach (var (lx, ly) in new[] { (64f, 26f), (76f, 28f), (112f, 28f), (124f, 30f) })
                    if (Mathf.Abs(x - lx - (y - ly) * 0.4f) < 3f && y < 38 && y > 14) c = bull;
                if (y > 56 && y < 60 && x > 140 && x < 168) c = new Color(0.94f, 0.9f, 0.8f);   // a horn
                if (y > 60 && y < 68 && Mathf.Abs(x - 166 - (y - 60) * 0.4f) < 2f) c = new Color(0.94f, 0.9f, 0.8f);
                // The leaper: a slim figure upside down in the air over the bull's back.
                if (In(x, y, 100, 72, 4, 4) || In(x, y, 98, 82, 3, 9) || (Mathf.Abs(x - 92 - (y - 80) * 0.6f) < 1.6f && y > 78 && y < 92)) c = skin;
                // Spiral borders.
                if (y < 8 || y >= h - 8)
                {
                    int by = y < 8 ? y : y - (h - 8);
                    float sx = (x % 16) - 8f, sy = by - 4f;
                    float r = Mathf.Sqrt(sx * sx + sy * sy), a = Mathf.Atan2(sy, sx);
                    bool spiral = Mathf.Abs(Mathf.Repeat(r - a * 0.8f, 3f) - 1.5f) < 0.7f && r < 4.2f;
                    c = spiral ? new Color(0.24f, 0.16f, 0.12f) : border;
                }
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }
    }
}
