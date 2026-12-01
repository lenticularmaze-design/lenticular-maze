using UnityEngine;

namespace Lenticular
{
    // ---------------- Día de los Muertos: materials and textures ----------------
    public partial class MazeWorld
    {
        public bool MuertosStyle => MazeSkinIndex == 19;

        sealed class DdShared
        {
            public Material wall, earth, stone, petals, marigold, clay, wax, iron, wood, bone, photo, bread, leaf;
            public Material spiritGround, bridge, alebrije, alebrije2, alebrije3, cloth, dark, flame, sparks;
            public Material[] towers;
            public Texture2D papel;
        }

        DdShared _dd;

        void CreateMuertosMaterials()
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
            Material Glow(Material m, Color e, Texture2D map = null)
            {
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", e);
                if (map != null) m.SetTexture("_EmissionMap", map);
                return m;
            }

            var petalTex = MakeDdPetalTexture();
            var petals = T("DdPetals", petalTex, Color.white, 0.2f);
            PitchArt.CutOut(petals);
            Glow(petals, new Color(0.35f, 0.14f, 0.02f), petalTex);
            // (The bridges are laid with petals by the metre, so theirs is a carpet that repeats; the path's patch above
            // has a ragged, see-through edge and must not.)
            var carpetTex = MakeDdPetalCarpetTexture();
            var bridge = T("DdPetalBridge", carpetTex, Color.white, 0.2f);
            Glow(bridge, new Color(1.4f, 0.6f, 0.1f), carpetTex);

            // The spirit city's towers: bright painted colours, their windows lit warm.
            var winTex = MakeDdWindowTexture(out var winGlow);
            Color[] towerColours =
            {
                new Color(0.95f, 0.45f, 0.62f), new Color(0.3f, 0.78f, 0.78f), new Color(0.98f, 0.8f, 0.3f),
                new Color(0.6f, 0.42f, 0.86f), new Color(0.98f, 0.58f, 0.3f), new Color(0.42f, 0.7f, 0.95f),
            };
            var towers = new Material[towerColours.Length];
            for (int i = 0; i < towers.Length; i++)
                towers[i] = Glow(T($"DdTower{i}", winTex, towerColours[i], 0.2f), new Color(1.3f, 0.85f, 0.45f), winGlow);

            // The alebrijes' three patterns (body; legs, ears, tail and wings; horns, paws and plumes), so no two parts of one match.
            var aleTex = MakeDdAlebrijeTexture(0);
            var alebrije = Glow(T("DdAlebrije", aleTex, Color.white, 0.35f), new Color(0.45f, 0.45f, 0.45f), aleTex);
            var aleTex2 = MakeDdAlebrijeTexture(1);
            var alebrije2 = Glow(T("DdAlebrije2", aleTex2, Color.white, 0.35f), new Color(0.45f, 0.45f, 0.45f), aleTex2);
            var aleTex3 = MakeDdAlebrijeTexture(2);
            var alebrije3 = Glow(T("DdAlebrije3", aleTex3, Color.white, 0.35f), new Color(0.45f, 0.45f, 0.45f), aleTex3);

            _dd = new DdShared
            {
                wall = T("DdWhitewash", MakeDdWallTexture(), Color.white, 0.08f),
                earth = T("DdEarth", MakeDdEarthTexture(), Color.white, 0.05f),
                stone = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.66f, 0.64f, 0.62f), 0.12f),
                petals = petals,
                marigold = Glow(ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, new Color(1f, 0.56f, 0.08f), 0.2f, new Vector2(3f, 3f)), new Color(0.3f, 0.1f, 0.0f)),
                clay = L("DdTerracotta", new Color(0.72f, 0.38f, 0.22f), 0.2f),
                wax = Glow(L("DdWax", new Color(0.98f, 0.94f, 0.82f), 0.3f), new Color(0.25f, 0.2f, 0.12f)),
                iron = L("DdIron", new Color(0.08f, 0.08f, 0.09f), 0.45f, 0.6f),
                wood = L("DdWood", new Color(0.42f, 0.27f, 0.16f), 0.2f),
                bone = L("DdSugar", new Color(0.97f, 0.95f, 0.9f), 0.45f),
                photo = T("DdPhoto", MakeDdPhotoTexture(), Color.white, 0.4f),
                bread = L("DdBread", new Color(0.74f, 0.46f, 0.2f), 0.3f),
                leaf = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, new Color(0.34f, 0.5f, 0.28f), 0.15f, new Vector2(2f, 2f)),
                spiritGround = Glow(T("DdSpiritGround", MakeDdSpiritGroundTexture(), Color.white, 0.2f), new Color(0.35f, 0.3f, 0.5f), null),
                bridge = bridge,
                alebrije = alebrije,
                alebrije2 = alebrije2,
                alebrije3 = alebrije3,
                cloth = L("DdLace", new Color(0.97f, 0.95f, 0.92f), 0.1f),
                dark = L("DdDark", new Color(0.05f, 0.04f, 0.06f), 0.2f),
                flame = Glow(L("DdFlame", new Color(1f, 0.8f, 0.4f), 0.1f), new Color(3f, 1.7f, 0.5f)),
                towers = towers,
                papel = MakeDdPapelTexture(),
            };
            // The sparks falling from under the bridges: drawn and moved by their own shader (see MazeGeometry.SparkCurtain).
            var sparkShader = Shader.Find("Lenticular/Sparks");
            if (sparkShader != null) _dd.sparks = new Material(sparkShader) { name = "DdSparks" };
            _dd.spiritGround.SetTexture("_EmissionMap", _dd.spiritGround.GetTexture("_BaseMap"));
        }

        /// <summary>One dimension's Día de los Muertos materials: painted tombs and sugar-skull icing, papel picado and a glow in its colour.</summary>
        void AssignMuertosSkin(MazeGeometry.Skin s, int i)
        {
            var p = _dd;
            var paint = new Material(litShader) { name = $"U{i}_DdPaint" };
            paint.SetFloat("_Smoothness", 0.25f);
            s.ddColor = paint;
            var papel = new Material(litShader) { name = $"U{i}_DdPapel" };
            papel.SetTexture("_BaseMap", p.papel);
            papel.SetFloat("_Smoothness", 0.1f);
            PitchArt.CutOut(papel);
            s.ddPapel = papel;
            var glow = new Material(litShader) { name = $"U{i}_DdGlow" };
            glow.EnableKeyword("_EMISSION");
            glow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            s.ddGlow = glow;
            s.ddWall = p.wall; s.ddEarth = p.earth; s.ddStone = p.stone; s.ddPetals = p.petals; s.ddMarigold = p.marigold; s.ddClay = p.clay;
            s.ddWax = p.wax; s.ddIron = p.iron; s.ddWood = p.wood; s.ddBone = p.bone; s.ddPhoto = p.photo; s.ddBread = p.bread; s.ddLeaf = p.leaf;
            s.ddSpiritGround = p.spiritGround; s.ddBridge = p.bridge; s.ddAlebrije = p.alebrije; s.ddAlebrije2 = p.alebrije2; s.ddAlebrije3 = p.alebrije3; s.ddCloth = p.cloth; s.ddDark = p.dark; s.ddFlame = p.flame; s.ddSparks = p.sparks; s.ddTowers = p.towers;
        }

        /// <summary>Día de los Muertos in this dimension's colour: painted tombs, sugar-skull icing, flowers, papel picado and a soft glow. (The marigold path stays orange.)</summary>
        static void ApplyMuertosPalette(MazeGeometry.Skin s, Color color)
        {
            color.a = 1f;
            s.ddColor.SetColor("_BaseColor", color);
            s.ddPapel.SetColor("_BaseColor", Color.Lerp(color, Color.white, 0.1f));
            var g = Color.Lerp(color, Color.white, 0.2f); g.a = 1f;
            s.ddGlow.SetColor("_BaseColor", g);
            s.ddGlow.SetColor("_EmissionColor", g * 1.2f);
        }

        // ---------------- Textures ----------------

        /// <summary>Old whitewash over adobe (3 m per repeat): chalky white, streaks of grime from the top, patches flaked off to the brown mud brick beneath.</summary>
        static Texture2D MakeDdWallTexture()
        {
            const int s = 128;
            var tex = NewTex("DdWhitewash", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                var c = new Color(0.93f, 0.91f, 0.86f) * (0.92f + 0.08f * Mathf.PerlinNoise(x * 0.06f, y * 0.06f));
                // Grime running down from the top.
                float grime = Mathf.PerlinNoise(x * 0.3f, 3f) * Mathf.Clamp01((y - s * 0.4f) / (s * 0.6f));
                c *= 1f - 0.18f * grime;
                // Flaked patches showing the adobe bricks.
                float flake = Mathf.PerlinNoise(x * 0.04f + 30f, y * 0.04f + 9f);
                if (flake > 0.7f)
                {
                    int row = y / 12, bx = x + (row % 2) * 12;
                    bool joint = y % 12 < 2 || bx % 24 < 2;
                    c = joint ? new Color(0.5f, 0.4f, 0.3f) : new Color(0.66f, 0.5f, 0.36f) * (0.9f + 0.15f * Mathf.PerlinNoise(bx / 24 * 2f, row * 3f));
                    if (flake < 0.72f) c *= 0.8f;
                }
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Graveyard earth (3 m per repeat): dusty brown soil, small stones and sparse tufts of dry grass.</summary>
        static Texture2D MakeDdEarthTexture()
        {
            const int s = 128;
            var tex = NewTex("DdEarth", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(1102);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                var c = Color.Lerp(new Color(0.6f, 0.47f, 0.34f), new Color(0.7f, 0.56f, 0.4f), n);
                if (Mathf.PerlinNoise(x * 0.05f + 40f, y * 0.05f) > 0.72f) c = Color.Lerp(c, new Color(0.4f, 0.46f, 0.26f), 0.5f);
                if (rng.NextDouble() < 0.012) c = new Color(0.66f, 0.62f, 0.56f);
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// A carpet of cempasúchil (marigold) petals: hundreds of small orange and gold petals,
        /// dense in the middle and ragged at the edges (the edges are see-through).
        /// </summary>
        static Texture2D MakeDdPetalTexture()
        {
            const int s = 128;
            var tex = NewTex("DdPetals", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(2011);
            // A solid carpet (so it stays solid when seen from far off), its edge ragged where the petals thin out.
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float edge = Mathf.Min(Mathf.Min(x, s - 1 - x), Mathf.Min(y, s - 1 - y));
                float rag = 6f + 9f * Mathf.PerlinNoise(x * 0.09f + 3f, y * 0.09f + 11f);
                bool inside = edge > rag;
                var c = Color.Lerp(new Color(0.95f, 0.42f, 0.03f), new Color(1f, 0.62f, 0.08f), Mathf.PerlinNoise(x * 0.12f, y * 0.12f));
                c.a = inside ? 1f : 0f;
                px[y * s + x] = c;
            }
            // Individual petals on top, spilling out past the edge here and there.
            for (int k = 0; k < 2200; k++)
            {
                float cx = (float)rng.NextDouble() * s, cy = (float)rng.NextDouble() * s;
                float r = 2f + (float)rng.NextDouble() * 2.5f, ang = (float)rng.NextDouble() * Mathf.PI;
                var col = Color.Lerp(new Color(1f, 0.44f, 0.03f), new Color(1f, 0.74f, 0.12f), (float)rng.NextDouble()) * (0.82f + 0.25f * (float)rng.NextDouble());
                for (int dy = -5; dy <= 5; dy++)
                for (int dx = -5; dx <= 5; dx++)
                {
                    float u = dx * Mathf.Cos(ang) + dy * Mathf.Sin(ang), v = -dx * Mathf.Sin(ang) + dy * Mathf.Cos(ang);
                    if (u * u / (r * r) + v * v / (r * r * 0.35f) > 1f) continue;
                    int px2 = Mathf.RoundToInt(cx) + dx, py2 = Mathf.RoundToInt(cy) + dy;
                    if (px2 < 0 || py2 < 0 || px2 >= s || py2 >= s) continue;
                    float edge = Mathf.Min(Mathf.Min(px2, s - 1 - px2), Mathf.Min(py2, s - 1 - py2));
                    if (edge < 2f) continue;                                        // (a clear border, so tiles never show a hard edge)
                    var c = col * (0.86f + 0.14f * (1f - Mathf.Abs(v) / r)); c.a = 1f;
                    px[py2 * s + px2] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        /// <summary>
        /// The same petals as a carpet with no edge, for the bridges: solid all over, and it
        /// repeats in both directions without a seam (a petal that falls off one side comes back
        /// on the other), so it can be laid by the metre over any length and width.
        /// </summary>
        static Texture2D MakeDdPetalCarpetTexture()
        {
            const int s = 128;
            var tex = NewTex("DdPetalCarpet", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(2012);
            const float turn = Mathf.PI * 2f / s;
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                // (A drift of tone under the petals that repeats too.)
                float tone = 0.5f + 0.25f * Mathf.Sin(x * turn * 2f + 1f) * Mathf.Cos(y * turn) + 0.25f * Mathf.Sin(y * turn * 3f + x * turn);
                var c = Color.Lerp(new Color(0.95f, 0.42f, 0.03f), new Color(1f, 0.62f, 0.08f), tone);
                c.a = 1f;
                px[y * s + x] = c;
            }
            for (int k = 0; k < 2600; k++)
            {
                int cx = rng.Next(s), cy = rng.Next(s);
                float r = 2f + (float)rng.NextDouble() * 2.5f, ang = (float)rng.NextDouble() * Mathf.PI;
                var col = Color.Lerp(new Color(1f, 0.44f, 0.03f), new Color(1f, 0.74f, 0.12f), (float)rng.NextDouble()) * (0.82f + 0.25f * (float)rng.NextDouble());
                for (int dy = -5; dy <= 5; dy++)
                for (int dx = -5; dx <= 5; dx++)
                {
                    float u = dx * Mathf.Cos(ang) + dy * Mathf.Sin(ang), v = -dx * Mathf.Sin(ang) + dy * Mathf.Cos(ang);
                    if (u * u / (r * r) + v * v / (r * r * 0.35f) > 1f) continue;
                    var c = col * (0.86f + 0.14f * (1f - Mathf.Abs(v) / r)); c.a = 1f;
                    px[((cy + dy + s) % s) * s + (cx + dx + s) % s] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Papel picado: a sheet of tissue paper with a pattern cut out (see-through holes): a
        /// scalloped bottom edge, a border of little diamonds, and a skull with flowers in the middle.
        /// White here; the material colours it.
        /// </summary>
        static Texture2D MakeDdPapelTexture()
        {
            const int w = 64, h = 80;
            var tex = NewTex("DdPapel", w, h, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color[w * h];
            bool In(float x, float y, float cx, float cy, float rx, float ry) => (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) < 1f;
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool paper = true;
                // Scalloped bottom edge.
                float sc = 6f + 4f * Mathf.Abs(Mathf.Sin(x / (float)w * Mathf.PI * 4f));
                if (y < sc) paper = false;
                // A row of little diamonds near the top and bottom.
                foreach (int ry in new[] { 14, h - 10 })
                    if (Mathf.Abs((x % 10) - 5) + Mathf.Abs(y - ry) < 3) paper = false;
                // The skull: a round head, two eye holes and a nose, with teeth as a row of slits.
                float cx = w / 2f, cy = h * 0.55f;
                bool head = In(x, y, cx, cy, 15, 15) || In(x, y, cx, cy - 13, 9, 6);
                if (head)
                {
                    bool hole = In(x, y, cx - 6, cy + 2, 4.5f, 5f) || In(x, y, cx + 6, cy + 2, 4.5f, 5f) || (Mathf.Abs(x - cx) < 1.6f && y < cy - 3 && y > cy - 8)
                                || (y < cy - 12 && y > cy - 17 && Mathf.Abs(x - cx) < 7 && (x % 3) == 0);
                    paper = !hole;
                    // The cut around the head outline.
                    if (!In(x, y, cx, cy, 13.5f, 13.5f) && !In(x, y, cx, cy - 13, 7.5f, 4.5f)) paper = false;
                }
                // Petal flowers in the corners.
                foreach (var (fx, fy) in new[] { (10f, 30f), (w - 10f, 30f), (10f, h - 24f), (w - 10f, h - 24f) })
                {
                    float dx = x - fx, dy = y - fy, r = Mathf.Sqrt(dx * dx + dy * dy), a = Mathf.Atan2(dy, dx);
                    if (r < 6f && Mathf.Repeat(a * 5f / Mathf.PI, 2f) < 0.9f && r > 1.5f) paper = false;
                }
                // A thin fold along the top where it hangs over the string.
                var c = paper ? new Color(1f, 1f, 1f, 1f) : new Color(1f, 1f, 1f, 0f);
                if (paper && y > h - 4) c = new Color(0.85f, 0.85f, 0.85f, 1f);
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>An old sepia photograph in a dark frame, for the ofrendas.</summary>
        static Texture2D MakeDdPhotoTexture()
        {
            const int w = 32, h = 40;
            var tex = NewTex("DdPhoto", w, h, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = new Color(0.86f, 0.74f, 0.56f) * (0.9f + 0.1f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f));
                float dx = x - w / 2f, dyh = y - h * 0.6f, dyb = y - h * 0.2f;
                if (dx * dx / 36f + dyh * dyh / 49f < 1f) c = new Color(0.42f, 0.3f, 0.2f);   // a face
                if (dx * dx / 120f + dyb * dyb / 64f < 1f) c = new Color(0.3f, 0.22f, 0.16f);  // shoulders
                if (x < 3 || y < 3 || x >= w - 3 || y >= h - 3) c = new Color(0.16f, 0.1f, 0.06f);
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>The spirit city's walls: pale plaster in rows of windows, most of them lit (the emission map lights only the windows).</summary>
        static Texture2D MakeDdWindowTexture(out Texture2D glow)
        {
            const int s = 64;
            var tex = NewTex("DdTowerWall", s, s);
            glow = NewTex("DdTowerGlow", s, s);
            var px = new Color[s * s]; var gx = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int wx = x % 16, wy = y % 16, id = (x / 16) * 7 + (y / 16) * 13;
                bool window = wx > 4 && wx < 12 && wy > 3 && wy < 13;
                bool lit = window && ClayKit.Hash01(id + 5) > 0.25f;
                var c = window ? (lit ? new Color(1f, 0.88f, 0.55f) : new Color(0.2f, 0.16f, 0.24f)) : new Color(0.92f, 0.9f, 0.88f) * (0.9f + 0.1f * Mathf.PerlinNoise(x * 0.2f, y * 0.2f));
                c.a = 1f;
                px[y * s + x] = c;
                gx[y * s + x] = lit ? Color.white : Color.black;
            }
            tex.SetPixels(px); tex.Apply(true);
            glow.SetPixels(gx); glow.Apply(true);
            return tex;
        }

        /// <summary>The ground of the land of the dead: deep violet stone with drifts of glowing marigold dust and sparkles.</summary>
        static Texture2D MakeDdSpiritGroundTexture()
        {
            const int s = 128;
            var tex = NewTex("DdSpiritGround", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(3301);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                var c = Color.Lerp(new Color(0.12f, 0.08f, 0.2f), new Color(0.2f, 0.12f, 0.3f), n);
                if (Mathf.PerlinNoise(x * 0.03f + 60f, y * 0.03f) > 0.74f) c = Color.Lerp(c, new Color(0.6f, 0.26f, 0.08f), 0.4f);
                if (rng.NextDouble() < 0.006) c = new Color(1f, 0.7f, 0.3f);
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Alebrije patterns: bands of hot pink, turquoise, yellow, orange, purple and green. Three
        /// variants: 0 bands crossed with zigzags and spotted with dots; 1 broader bands of other
        /// colours filled with little diamonds; 2 fine stripes with a row of dots on every other one.
        /// </summary>
        static Texture2D MakeDdAlebrijeTexture(int variant = 0)
        {
            const int s = 64;
            var tex = NewTex("DdAlebrije" + variant, s, s);
            var px = new Color[s * s];
            Color[] cols =
            {
                new Color(1f, 0.2f, 0.6f), new Color(0.1f, 0.85f, 0.8f), new Color(1f, 0.85f, 0.15f),
                new Color(1f, 0.5f, 0.1f), new Color(0.55f, 0.25f, 0.95f), new Color(0.3f, 0.9f, 0.3f),
            };
            var ink = new Color(0.08f, 0.04f, 0.1f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                Color c;
                if (variant == 1)
                {
                    // Broad bands (16 px), each filled with diamonds of another colour.
                    int band = y / 16, ly = y % 16;
                    c = cols[(band * 2 + 1) % cols.Length];
                    float dx = Mathf.Abs((x % 16) - 8f), dy = Mathf.Abs(ly - 8f);
                    if (dx + dy < 5f) c = cols[(band * 2 + 4) % cols.Length];
                    if (dx + dy < 2f) c = cols[(band * 2 + 2) % cols.Length];
                    if (ly == 15 || ly == 0) c = ink;
                }
                else if (variant == 2)
                {
                    // Fine stripes (4 px), dots on every other one.
                    int band = y / 4, ly = y % 4;
                    c = cols[(band + 4) % cols.Length];
                    if (band % 2 == 0 && ly >= 1 && ly <= 2 && x % 8 >= 3 && x % 8 <= 4) c = cols[(band + 1) % cols.Length];
                    if (ly == 3) c = ink;
                }
                else
                {
                    int band = y / 8;
                    c = cols[band % cols.Length];
                    // A zigzag between bands, and dots of the next colour.
                    int ly = y % 8;
                    float zig = Mathf.Abs((x % 8) - 4f);
                    if (ly < 2 && ly < zig * 0.5f) c = cols[(band + 3) % cols.Length];
                    float dx = (x % 8) - 4f, dy = ly - 4.5f;
                    if (dx * dx + dy * dy < 2.2f) c = cols[(band + 2) % cols.Length];
                    if (ly == 7) c = ink;
                }
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }
}
