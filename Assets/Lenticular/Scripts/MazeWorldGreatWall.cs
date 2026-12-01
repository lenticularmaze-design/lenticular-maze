using UnityEngine;

namespace Lenticular
{
    // ---------------- Great Wall: materials and textures ----------------
    public partial class MazeWorld
    {
        public bool GreatWallStyle => MazeSkinIndex == 18;

        sealed class GwShared
        {
            public Material floor, marble, roof, beam, brick, stone, gold, dark, wood, lattice, scroll, porcelain, bronze;
            public Material grass, pine, leaf, bamboo, bambooLeaf, bark, blossom, rock, pandaWhite, pandaBlack, paper;
            public Texture2D wall;
        }

        GwShared _gw;

        void CreateGreatWallMaterials()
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
            _gw = new GwShared
            {
                floor = T("GwPaving", MakeGwPavingTexture(), Color.white, 0.15f),
                marble = L("GwMarble", new Color(0.9f, 0.89f, 0.85f), 0.35f),
                roof = T("GwRoofTiles", MakeGwRoofTexture(), Color.white, 0.55f),
                beam = T("GwBeam", MakeGwBeamTexture(), Color.white, 0.25f),
                brick = T("GwBrick", MakeGwBrickTexture(), Color.white, 0.06f),
                stone = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.7f, 0.69f, 0.66f), 0.12f),
                gold = L("GwGold", new Color(0.9f, 0.7f, 0.28f), 0.7f, 0.9f),
                dark = L("GwDark", new Color(0.1f, 0.07f, 0.06f), 0.3f),
                wood = L("GwWood", new Color(0.36f, 0.2f, 0.12f), 0.35f),
                lattice = T("GwLattice", MakeGwLatticeTexture(), Color.white, 0.2f),
                scroll = T("GwScroll", MakeGwScrollTexture(), Color.white, 0.1f),
                porcelain = T("GwPorcelain", MakeGwPorcelainTexture(), Color.white, 0.7f),
                bronze = L("GwBronze", new Color(0.42f, 0.36f, 0.24f), 0.5f, 0.8f),
                grass = T("GwGrass", MakeGwGrassTexture(), Color.white, 0.05f),
                pine = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, new Color(0.3f, 0.46f, 0.34f), 0.15f, new Vector2(2f, 2f)),
                leaf = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, new Color(0.46f, 0.64f, 0.36f), 0.15f, new Vector2(2f, 2f)),
                bamboo = L("GwBamboo", new Color(0.52f, 0.68f, 0.3f), 0.4f),
                bambooLeaf = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, new Color(0.64f, 0.84f, 0.42f), 0.15f, new Vector2(2f, 2f)),
                bark = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.42f, 0.34f, 0.28f), 0.1f, new Vector2(1f, 3f)),
                blossom = L("GwBlossom", new Color(0.98f, 0.72f, 0.8f), 0.2f),
                rock = L("GwKarst", new Color(0.5f, 0.58f, 0.6f), 0.05f),
                pandaWhite = L("GwPandaWhite", new Color(0.94f, 0.93f, 0.9f), 0.2f),
                pandaBlack = L("GwPandaBlack", new Color(0.08f, 0.08f, 0.09f), 0.2f),
                paper = L("GwPaper", new Color(0.97f, 0.92f, 0.8f), 0.1f),
                wall = MakeGwWallTexture(),
            };
        }

        /// <summary>One dimension's Great Wall materials: its lacquered walls, doors, glowing lanterns and flags, and the shared rest.</summary>
        void AssignGreatWallSkin(MazeGeometry.Skin s, int i)
        {
            var p = _gw;
            var wall = new Material(litShader) { name = $"U{i}_GwLacquer" };
            wall.SetTexture("_BaseMap", p.wall);
            wall.SetFloat("_Smoothness", 0.3f);
            s.gwColor = wall;
            var door = new Material(litShader) { name = $"U{i}_GwDoor" };
            door.SetFloat("_Smoothness", 0.45f);
            s.gwDoor = door;
            var lantern = new Material(litShader) { name = $"U{i}_GwLantern" };
            lantern.SetFloat("_Smoothness", 0.2f);
            lantern.EnableKeyword("_EMISSION");
            lantern.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            s.gwLantern = lantern;
            var flag = new Material(litShader) { name = $"U{i}_GwFlag" };
            flag.SetFloat("_Smoothness", 0.1f);
            s.gwFlag = flag;
            s.gwFloor = p.floor; s.gwMarble = p.marble; s.gwRoof = p.roof; s.gwBeam = p.beam; s.gwBrick = p.brick; s.gwStone = p.stone;
            s.gwGold = p.gold; s.gwDark = p.dark; s.gwWood = p.wood; s.gwLattice = p.lattice; s.gwScroll = p.scroll; s.gwPorcelain = p.porcelain;
            s.gwBronze = p.bronze; s.gwGrass = p.grass; s.gwPine = p.pine; s.gwLeaf = p.leaf; s.gwBamboo = p.bamboo; s.gwBambooLeaf = p.bambooLeaf;
            s.gwBark = p.bark; s.gwBlossom = p.blossom; s.gwRock = p.rock; s.gwPandaWhite = p.pandaWhite; s.gwPandaBlack = p.pandaBlack; s.gwPaper = p.paper;
        }

        /// <summary>The Great Wall palace in this dimension's colour: lacquered walls and pillars, doors, lanterns and flags.</summary>
        static void ApplyGreatWallPalette(MazeGeometry.Skin s, Color color)
        {
            color.a = 1f;
            var lacquer = Color.Lerp(color, new Color(0.3f, 0.12f, 0.1f), 0.12f); lacquer.a = 1f;
            s.gwColor.SetColor("_BaseColor", lacquer);
            var door = Color.Lerp(color, Color.black, 0.35f); door.a = 1f;
            s.gwDoor.SetColor("_BaseColor", door);
            var glow = Color.Lerp(color, Color.white, 0.15f); glow.a = 1f;
            s.gwLantern.SetColor("_BaseColor", glow);
            s.gwLantern.SetColor("_EmissionColor", glow * 1.4f);
            s.gwFlag.SetColor("_BaseColor", color);
        }

        // ---------------- Textures ----------------

        /// <summary>Lacquered plaster (3 m per repeat), near white so the dimension's colour shows through: a soft wash, faint vertical brush streaks, a little wear.</summary>
        static Texture2D MakeGwWallTexture()
        {
            const int s = 128;
            var tex = NewTex("GwWall", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float wash = 0.9f + 0.07f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                float streak = 0.04f * Mathf.PerlinNoise(x * 0.6f, y * 0.02f + 7f);
                float wear = Mathf.PerlinNoise(x * 0.08f + 20f, y * 0.08f) > 0.78f ? 0.88f : 1f;
                float v = (wash + streak) * wear;
                px[y * s + x] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Palace courtyard paving (3 m per repeat): grey bricks laid in staggered rows, each a slightly different tone, with fine joints.</summary>
        static Texture2D MakeGwPavingTexture()
        {
            const int s = 128;
            var tex = NewTex("GwPaving", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int row = y / 16, bx = (x + (row % 2) * 16) % s, col = bx / 32;
                bool joint = y % 16 < 1 || bx % 32 < 1;
                float tone = 0.84f + 0.16f * ClayKit.Hash01(row * 17 + col * 5 + 2);
                float grain = 0.94f + 0.08f * Mathf.PerlinNoise(x * 0.25f, y * 0.25f);
                var c = joint ? new Color(0.36f, 0.35f, 0.34f) : new Color(0.62f, 0.61f, 0.59f) * (tone * grain);
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Glazed golden roof tiles (one repeat = 1 m): rows of rounded channel tiles running down the slope, each with a round end tile.</summary>
        static Texture2D MakeGwRoofTexture()
        {
            const int s = 64;
            var tex = NewTex("GwRoofTiles", s, s);
            var px = new Color[s * s];
            var glaze = new Color(0.95f, 0.72f, 0.18f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                // Channels: a rounded ridge every 8 px across, shading from lit crest to dark gully.
                float u = (x % 8) / 8f;
                float shade = 0.55f + 0.5f * Mathf.Sin(u * Mathf.PI);
                // A tile end every 16 px down the slope.
                float v = (y % 16) / 16f;
                if (v < 0.12f) shade *= 0.7f;
                var c = glaze * shade;
                if (u < 0.08f) c = new Color(0.4f, 0.26f, 0.06f);
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// A painted palace beam (caihua): teal and blue bands framed in gold, with round "whirl"
        /// flower medallions and gold outlines, repeating along the beam (256 x 32, 3 m per repeat).
        /// </summary>
        static Texture2D MakeGwBeamTexture()
        {
            const int w = 256, h = 32;
            var tex = NewTex("GwBeam", w, h);
            var px = new Color[w * h];
            var teal = new Color(0.1f, 0.5f, 0.46f);
            var blue = new Color(0.12f, 0.24f, 0.58f);
            var gold = new Color(0.94f, 0.76f, 0.3f);
            var white = new Color(0.95f, 0.94f, 0.9f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int seg = x / 64, lx = x % 64;
                var c = seg % 2 == 0 ? teal : blue;
                // Bands of the other colour top and bottom, and gold rules between.
                if (y < 6 || y >= h - 6) c = seg % 2 == 0 ? blue : teal;
                if (y == 6 || y == h - 7 || y == 7 || y == h - 8) c = gold;
                // A whirl medallion in the middle of each panel: rings of white, gold and red.
                float dx = lx - 32f, dy = y - 15.5f, r = Mathf.Sqrt(dx * dx + dy * dy);
                if (r < 8f) c = r < 2.5f ? new Color(0.8f, 0.16f, 0.12f) : r < 4.5f ? gold : r < 6.5f ? white : gold;
                // Chevrons pointing to the medallion at each end of a panel.
                if (lx < 10 && Mathf.Abs(y - 15.5f) < 8f - lx * 0.6f && Mathf.Abs(y - 15.5f) > 6f - lx * 0.6f) c = gold;
                if (lx < 1) c = new Color(0.1f, 0.08f, 0.06f);
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Great Wall brickwork (3 m per repeat): weathered grey bricks in a running bond, patches of lichen and darker damp.</summary>
        static Texture2D MakeGwBrickTexture()
        {
            const int s = 128;
            var tex = NewTex("GwBrick", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int row = y / 8, bx = (x + (row % 2) * 8) % s, col = bx / 16;
                bool joint = y % 8 < 1 || bx % 16 < 1;
                float tone = 0.8f + 0.2f * ClayKit.Hash01(row * 29 + col * 3 + 11);
                float damp = 0.85f + 0.15f * Mathf.PerlinNoise(x * 0.04f, y * 0.04f + 3f);
                var c = joint ? new Color(0.52f, 0.5f, 0.46f) : new Color(0.6f, 0.58f, 0.55f) * (tone * damp);
                if (Mathf.PerlinNoise(x * 0.07f + 50f, y * 0.07f) > 0.72f) c = Color.Lerp(c, new Color(0.5f, 0.56f, 0.4f), 0.35f); // lichen
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>A lattice window: dark lacquered wood in an interlocking pattern over warm paper.</summary>
        static Texture2D MakeGwLatticeTexture()
        {
            const int s = 64;
            var tex = NewTex("GwLattice", s, s, false);
            var px = new Color[s * s];
            var wood = new Color(0.24f, 0.12f, 0.08f);
            var paper = new Color(0.98f, 0.88f, 0.66f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool frame = x < 4 || y < 4 || x >= s - 4 || y >= s - 4;
                int gx = x % 12, gy = y % 12;
                bool grid = gx < 2 || gy < 2;
                // Little cross-pieces in alternate squares make the pattern interlock.
                bool cross = ((x / 12 + y / 12) % 2 == 0) && (Mathf.Abs(gx - 6) < 1 && gy > 3 && gy < 9 || Mathf.Abs(gy - 6) < 1 && gx > 3 && gx < 9);
                var c = frame || grid || cross ? wood : paper * (0.92f + 0.08f * Mathf.PerlinNoise(x * 0.2f, y * 0.2f));
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>A hanging scroll: cream paper in a silk border, a column of brushed characters and a red seal.</summary>
        static Texture2D MakeGwScrollTexture()
        {
            const int w = 32, h = 96;
            var tex = NewTex("GwScroll", w, h, false);
            var px = new Color[w * h];
            var rng = new System.Random(88);
            var ink = new Color(0.08f, 0.07f, 0.06f);
            var marks = new bool[w * h];
            // Five characters down the middle, each a few brush strokes.
            for (int ch = 0; ch < 5; ch++)
            {
                int cy = h - 18 - ch * 14, cx = 16;
                for (int st = 0; st < 4; st++)
                {
                    bool horizontal = rng.Next(3) > 0 && st % 2 == 0;
                    int len = 4 + rng.Next(5), ox = cx - 5 + rng.Next(6), oy = cy - 5 + rng.Next(8);
                    for (int k = 0; k < len; k++)
                    {
                        int xx = horizontal ? ox + k : ox + (k / 4) * (st == 3 ? 1 : 0), yy = horizontal ? oy - k / 5 : oy - k;
                        for (int t = 0; t < 2; t++)
                        {
                            int px2 = Mathf.Clamp(xx + (horizontal ? 0 : t), 0, w - 1), py2 = Mathf.Clamp(yy + (horizontal ? t : 0), 0, h - 1);
                            marks[py2 * w + px2] = true;
                        }
                    }
                }
            }
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool border = x < 4 || x >= w - 4 || y < 10 || y >= h - 10;
                var c = border ? new Color(0.36f, 0.5f, 0.46f) : new Color(0.95f, 0.9f, 0.78f) * (0.94f + 0.06f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f));
                if (!border && marks[y * w + x]) c = ink;
                if (!border && x >= 19 && x < 24 && y >= 14 && y < 19) c = new Color(0.78f, 0.12f, 0.1f); // the seal
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }

        /// <summary>Blue-and-white porcelain: cobalt bands round the rim and foot, scrolling flowers between (wraps round a jar or vase).</summary>
        static Texture2D MakeGwPorcelainTexture()
        {
            const int w = 128, h = 64;
            var tex = NewTex("GwPorcelain", w, h);
            var px = new Color[w * h];
            var cobalt = new Color(0.1f, 0.2f, 0.56f);
            var white = new Color(0.96f, 0.96f, 0.94f);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                var c = white;
                if (y < 6 || (y > 8 && y < 11) || y > h - 7 || (y < h - 9 && y > h - 12)) c = cobalt;
                else if (y > 12 && y < h - 13)
                {
                    // Scrolling vine with round blossoms.
                    float vine = 32f + 10f * Mathf.Sin(x / (float)w * Mathf.PI * 6f);
                    if (Mathf.Abs(y - vine) < 1.3f) c = cobalt;
                    float bx = (x % 32) - 16f, by = y - (32f + 10f * Mathf.Sin(((x / 32) * 32 + 16) / (float)w * Mathf.PI * 6f) + 7f);
                    float r = Mathf.Sqrt(bx * bx + by * by);
                    if (r < 5.5f && (r < 2f || Mathf.Repeat(Mathf.Atan2(by, bx) * 5f / Mathf.PI, 2f) < 1.1f)) c = cobalt;
                }
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Hillside grass (8 m per repeat): fresh greens with darker clumps and the odd patch of moss and earth.</summary>
        static Texture2D MakeGwGrassTexture()
        {
            const int s = 128;
            var tex = NewTex("GwGrass", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(518);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float n = Mathf.PerlinNoise(x * 0.07f, y * 0.07f), m = Mathf.PerlinNoise(x * 0.025f + 13f, y * 0.025f);
                var c = Color.Lerp(new Color(0.36f, 0.56f, 0.28f), new Color(0.48f, 0.64f, 0.32f), m);
                c *= 0.86f + 0.22f * n;
                if (Mathf.PerlinNoise(x * 0.05f + 70f, y * 0.05f) > 0.8f) c = Color.Lerp(c, new Color(0.5f, 0.42f, 0.3f), 0.5f);
                if (rng.NextDouble() < 0.02) c *= 0.75f;
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }
    }
}
