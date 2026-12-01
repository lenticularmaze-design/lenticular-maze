using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Preview images for the maze skin tiles, painted in code from the current palette.
    /// Each preview is split into four quadrants, one per universe (N top-left, E top-right,
    /// S bottom-left, W bottom-right), so you see the whole palette in that skin.
    /// </summary>
    public static class SkinPreviews
    {
        const int Size = 192;

        public static Texture2D Make(int mazeSkin, ColorPalette palette)
        {
            var tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = $"Preview_{mazeSkin}_{palette.name}",
            };
            var px = new Color[Size * Size];
            int half = Size / 2;
            for (int q = 0; q < 4; q++)
            {
                int ox = (q % 2) * half;
                int oy = (q < 2) ? half : 0; // top row = N, E (texture y goes up)
                var color = palette.colors[q % palette.colors.Length];
                if (mazeSkin == 1) PaintCastle(px, ox, oy, half, Palettes.CastleFor(palette, q % palette.colors.Length), q);
                else if (mazeSkin == 2) PaintWoods(px, ox, oy, half, color, q);
                else if (mazeSkin == 3) PaintNeon(px, ox, oy, half, color, q);
                else if (mazeSkin == 4) PaintHaunted(px, ox, oy, half, color, q);
                else if (mazeSkin == 5) PaintEnchanted(px, ox, oy, half, color, q);
                else if (mazeSkin == 6) PaintWestern(px, ox, oy, half, color, q);
                else if (mazeSkin == 7) PaintSpace(px, ox, oy, half, color, q);
                else if (mazeSkin == 8) PaintVampiric(px, ox, oy, half, color, q);
                else if (mazeSkin == 9) PaintRaceway(px, ox, oy, half, color, q);
                else if (mazeSkin == 10) PaintPrison(px, ox, oy, half, color, q);
                else if (mazeSkin == 11) PaintAlien(px, ox, oy, half, color, q);
                else if (mazeSkin == 12) PaintBattle(px, ox, oy, half, color, q);
                else if (mazeSkin == 13) PaintHydro(px, ox, oy, half, color, q);
                else if (mazeSkin == 14) PaintColosseum(px, ox, oy, half, color, q);
                else if (mazeSkin == 15) PaintConstruction(px, ox, oy, half, color, q);
                else if (mazeSkin == 16) PaintPitch(px, ox, oy, half, color, q);
                else if (mazeSkin == 17) PaintLabyrinth(px, ox, oy, half, color, q);
                else if (mazeSkin == 18) PaintGreatWall(px, ox, oy, half, color, q);
                else if (mazeSkin == 19) PaintMuertos(px, ox, oy, half, color, q);
                else PaintPlain(px, ox, oy, half, color, q);
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        // Plain skin: a tiny top-down maze in the wall colour on its dark floor, framed by the
        // contrasting grounds colour.
        static void PaintPlain(Color[] px, int ox, int oy, int n, Color wall, int seed)
        {
            var grounds = Palettes.PlainGrounds(wall);
            var floor = wall * 0.4f; floor.a = 1f;
            var maze = MazeLayout.Generate(5, 1f, 100 + seed, 2);
            const int margin = 10;
            int inner = n - 2 * margin;
            float cell = inner / 5f;

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                int ix = x - margin, iy = y - margin;
                if (ix < 0 || iy < 0 || ix >= inner || iy >= inner) c = grounds;
                else
                {
                    c = floor;
                    int cx = Mathf.Min(4, (int)(ix / cell)), cy = Mathf.Min(4, (int)(iy / cell));
                    float fx = ix - cx * cell, fy = iy - cy * cell;
                    const float t = 2.2f;
                    var cc = new Vector2Int(cx, cy);
                    if ((fy < t && maze.HasWall(cc, Cardinal.South)) || (fy > cell - t && maze.HasWall(cc, Cardinal.North)) ||
                        (fx < t && maze.HasWall(cc, Cardinal.West)) || (fx > cell - t && maze.HasWall(cc, Cardinal.East)))
                        c = wall;
                }
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Neon City: a night street — dark sky with distant lit towers, a dark facade with a neon
        // tube in the palette colour, a glowing blade sign, lit windows, and wet asphalt reflecting it all.
        static void PaintNeon(Color[] px, int ox, int oy, int n, Color neon, int seed)
        {
            Color.RGBToHSV(neon, out float h, out float s, out _);
            var sign = Color.HSVToRGB(Mathf.Repeat(h + 0.5f, 1f), Mathf.Max(0.6f, s), 1f);
            var sky = new Color(0.03f, 0.02f, 0.09f);
            var facade = Color.Lerp(new Color(0.07f, 0.07f, 0.09f), neon, 0.12f);
            var warm = new Color(1f, 0.82f, 0.55f);
            int street = n / 4, facadeTop = n * 3 / 4, tubeY = facadeTop - 4;
            var rng = new System.Random(seed * 31 + 7);

            // Distant tower silhouettes, each with a few lit windows.
            var skyline = new int[n];
            for (int x = 0; x < n; )
            {
                int w = 6 + rng.Next(10), top = facadeTop + 6 + rng.Next(n - facadeTop - 6);
                for (int i = 0; i < w && x < n; i++, x++) skyline[x] = top;
            }

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y >= facadeTop)
                {
                    c = y < skyline[x] ? new Color(0.06f, 0.06f, 0.1f) : sky;
                    if (y < skyline[x] && x % 4 == 1 && y % 5 == 2 && ((x * 7 + y * 3 + seed) % 5 == 0)) c = warm * 0.8f;
                }
                else if (y >= street)
                {
                    c = facade;
                    // Lit shop window and small windows.
                    if (x > n / 8 && x < n / 2 && y > street + 4 && y < street + n / 4) c = warm;
                    if (x > n * 5 / 8 && x < n * 7 / 8 && y > street + n / 3 && y < street + n / 3 + 8 && (x / 6) % 2 == 0) c = warm * 0.9f;
                }
                else
                {
                    // Wet asphalt with a soft reflection of the neon.
                    c = new Color(0.05f, 0.05f, 0.07f);
                    float refl = Mathf.Exp(-Mathf.Abs(y - street + 3) * 0.25f) * 0.35f;
                    c += neon * refl * (0.6f + 0.4f * Mathf.PerlinNoise(x * 0.2f, y * 0.6f + seed));
                }

                // Neon tube with glow, and a vertical blade sign in the complementary colour.
                float dTube = Mathf.Abs(y - tubeY);
                if (y >= street && y < facadeTop + 4) c += neon * Mathf.Exp(-dTube * 0.6f) * 1.2f;
                int signX = n * 3 / 4;
                if (y > street + n / 6 && y < facadeTop - 8)
                {
                    float dSign = Mathf.Abs(x - signX);
                    c += sign * Mathf.Exp(-dSign * 0.5f) * (dSign < 3 ? 1.2f : 0.6f);
                }

                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Wisp Woods: a misty night forest — dark tree trunks against a teal sky, a bushy hedge,
        // mossy ground, and glowing mushrooms and motes in the palette colour.
        static void PaintWoods(Color[] px, int ox, int oy, int n, Color glow, int seed)
        {
            var sky = new Color(0.04f, 0.08f, 0.11f);
            var trunk = new Color(0.07f, 0.06f, 0.07f);
            var leaf = new Color(0.08f, 0.19f, 0.14f);
            var moss = new Color(0.09f, 0.16f, 0.10f);
            int ground = n / 5, hedgeTop = n * 62 / 100;
            float s = seed * 23.1f;
            var rng = new System.Random(seed * 7 + 3);
            var trunks = new[] { n * 0.14f + rng.Next(6), n * 0.52f + rng.Next(8), n * 0.86f - rng.Next(6) };
            var shrooms = new[] { new Vector2(n * 0.2f, ground + 1), new Vector2(n * 0.3f, ground - 2), new Vector2(n * 0.7f, ground), new Vector2(n * 0.78f, ground - 3) };
            var motes = new Vector2[6];
            for (int i = 0; i < motes.Length; i++) motes[i] = new Vector2(rng.Next(n), ground + 8 + rng.Next(n - ground - 14));

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = Color.Lerp(sky, sky * 1.8f, (float)y / n);
                foreach (float tx in trunks)
                    if (Mathf.Abs(x - tx - Mathf.Sin(y * 0.08f + tx) * 1.5f) < 3.5f + (n - y) * 0.02f) c = trunk;
                // Bushy hedge with a lumpy top edge.
                float top = hedgeTop + 6f * Mathf.PerlinNoise(x * 0.12f + s, 0.5f) - 3f;
                if (y >= ground && y < top)
                {
                    float lumps = Mathf.PerlinNoise(x * 0.3f + s, y * 0.3f);
                    c = leaf * (0.6f + 0.8f * lumps);
                }
                if (y < ground) c = moss * (0.7f + 0.6f * Mathf.PerlinNoise(x * 0.2f + s, y * 0.4f));

                // Glowing mushroom caps (domes) on short stems, with a soft halo.
                foreach (var m in shrooms)
                {
                    float dx = x - m.x, dy = y - m.y;
                    if (Mathf.Abs(dx) < 1.2f && dy < 0f && dy > -5f) c = new Color(0.75f, 0.74f, 0.68f);
                    if (dy >= 0f && dy < 4f && dx * dx / 25f + dy * dy / 16f < 1f) c = glow * 1.1f;
                    c += glow * Mathf.Exp(-(dx * dx + dy * dy) * 0.02f) * 0.35f;
                }
                foreach (var m in motes)
                {
                    float d2 = (x - m.x) * (x - m.x) + (y - m.y) * (y - m.y);
                    if (d2 < 2.5f) c = Color.Lerp(glow, Color.white, 0.4f);
                    else c += glow * Mathf.Exp(-d2 * 0.08f) * 0.5f;
                }

                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Enchanted Forest: a golden-dusk sky, dark fir trees, an evergreen hedge, a mossy path, and
        // flowers and spotted toadstools in the palette colour, with a few fireflies.
        static void PaintEnchanted(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            var skyLow = new Color(0.98f, 0.76f, 0.58f);
            var skyHigh = new Color(0.46f, 0.36f, 0.62f);
            var firA = Color.Lerp(new Color(0.10f, 0.30f, 0.20f), color, 0.15f);
            var hedge = Color.Lerp(new Color(0.16f, 0.40f, 0.22f), color, 0.08f);
            var moss = new Color(0.36f, 0.50f, 0.22f);
            var trunk = new Color(0.30f, 0.20f, 0.15f);
            var firefly = new Color(1f, 0.9f, 0.45f);
            int ground = n / 5, hedgeTop = n / 2;
            float s = seed * 19.7f;
            var rng = new System.Random(seed * 11 + 5);
            // Firs: centre x, base y, height, half-width.
            var firs = new[]
            {
                new Vector4(n * 0.18f + rng.Next(6), hedgeTop - 4, n * 0.42f, n * 0.13f),
                new Vector4(n * 0.55f + rng.Next(8), hedgeTop - 4, n * 0.5f, n * 0.15f),
                new Vector4(n * 0.88f - rng.Next(6), hedgeTop - 4, n * 0.38f, n * 0.12f),
            };
            var flowers = new[] { new Vector2(n * 0.12f, ground + 2), new Vector2(n * 0.27f, ground - 4), new Vector2(n * 0.62f, ground + 1), new Vector2(n * 0.9f, ground - 3) };
            var shroom = new Vector2(n * 0.45f, ground - 1);
            var flies = new Vector2[5];
            for (int i = 0; i < flies.Length; i++) flies[i] = new Vector2(rng.Next(n), ground + 10 + rng.Next(n - ground - 16));

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = Color.Lerp(skyLow, skyHigh, Mathf.SmoothStep(0.35f, 1f, (float)y / n));
                // Fir silhouettes: stacked triangles (tiers) on a short trunk.
                foreach (var f in firs)
                {
                    float rel = (y - f.y) / f.z;
                    if (rel < 0f || rel > 1f) continue;
                    float tier = Mathf.Repeat(rel * 4f, 1f);
                    float halfW = f.w * (1f - rel * 0.8f) * (1f - tier * 0.55f);
                    if (Mathf.Abs(x - f.x) < halfW) c = firA * (0.75f + 0.35f * Mathf.PerlinNoise(x * 0.3f + s, y * 0.3f)) * (0.85f + 0.3f * tier);
                    else if (rel < 0.08f && Mathf.Abs(x - f.x) < 2.5f) c = trunk;
                }
                // Hedge with a lumpy top.
                float top = hedgeTop + 5f * Mathf.PerlinNoise(x * 0.14f + s, 0.5f) - 2f;
                if (y >= ground && y < top) c = hedge * (0.65f + 0.7f * Mathf.PerlinNoise(x * 0.32f + s, y * 0.32f));
                if (y < ground) c = moss * (0.75f + 0.5f * Mathf.PerlinNoise(x * 0.2f + s, y * 0.4f));

                // Flowers: a green stem and a five-dot blossom in the palette colour with a gold heart.
                foreach (var f in flowers)
                {
                    float dx = x - f.x, dy = y - f.y;
                    if (Mathf.Abs(dx) < 0.8f && dy < 0f && dy > -7f) c = new Color(0.25f, 0.52f, 0.22f);
                    float d2 = dx * dx + dy * dy;
                    for (int p = 0; p < 5; p++)
                    {
                        float a = p / 5f * Mathf.PI * 2f + 0.3f;
                        float px2 = dx - Mathf.Cos(a) * 3f, py2 = dy - Mathf.Sin(a) * 3f;
                        if (px2 * px2 + py2 * py2 < 4.5f) c = color;
                    }
                    if (d2 < 2.2f) c = new Color(1f, 0.85f, 0.3f);
                }
                // A spotted toadstool.
                {
                    float dx = x - shroom.x, dy = y - shroom.y;
                    if (Mathf.Abs(dx) < 2.2f && dy < 0f && dy > -8f) c = new Color(0.95f, 0.9f, 0.78f);
                    if (dy >= 0f && dx * dx / 64f + dy * dy / 36f < 1f)
                    {
                        c = color * (0.85f + 0.25f * dy / 6f);
                        foreach (var sp in new[] { new Vector2(-3f, 2.5f), new Vector2(2.5f, 3.5f), new Vector2(0f, 5f) })
                            if ((dx - sp.x) * (dx - sp.x) + (dy - sp.y) * (dy - sp.y) < 1.6f) c = new Color(0.98f, 0.96f, 0.92f);
                    }
                }
                foreach (var m in flies)
                {
                    float d2 = (x - m.x) * (x - m.x) + (y - m.y) * (y - m.y);
                    if (d2 < 2f) c = firefly;
                    else c += firefly * Mathf.Exp(-d2 * 0.1f) * 0.45f;
                }

                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Wild West: a hot orange sky over a banded butte, sand, a saguaro and a barrel cactus
        // whose flowers are in the palette colour, and a tumbleweed.
        static void PaintWestern(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            var skyLow = new Color(1f, 0.78f, 0.5f);
            var skyHigh = new Color(0.55f, 0.72f, 0.92f);
            var sand = new Color(0.93f, 0.76f, 0.52f);
            var cactus = new Color(0.30f, 0.52f, 0.26f);
            var tumble = new Color(0.66f, 0.52f, 0.34f);
            Color[] rock = { new Color(0.80f, 0.42f, 0.28f), new Color(0.90f, 0.62f, 0.40f), new Color(0.68f, 0.33f, 0.23f), new Color(0.92f, 0.74f, 0.54f) };
            int ground = n / 4;
            float s = seed * 11.3f;
            var rng = new System.Random(seed * 13 + 1);
            float butteL = n * (0.05f + 0.1f * (float)rng.NextDouble()), butteR = butteL + n * 0.45f, butteTop = n * 0.66f;
            float sagX = n * (0.68f + 0.1f * (float)rng.NextDouble());
            var barrel = new Vector2(n * 0.25f, ground - 2);
            var tw = new Vector2(n * 0.48f, ground - 6);

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c = Color.Lerp(skyLow, skyHigh, Mathf.SmoothStep(0.3f, 1f, (float)y / n));
                // The butte: a flat top, steep sides and a sloping skirt, in bands of rock.
                float slope = Mathf.Max(0f, (ground + n * 0.12f - y)) * 0.8f;
                if (y >= ground && y < butteTop && x > butteL - slope && x < butteR + slope)
                    c = rock[((y + (int)(2f * Mathf.Sin(x * 0.2f))) / 7) % rock.Length] * (0.9f + 0.15f * Mathf.PerlinNoise(x * 0.2f + s, y * 0.2f));
                if (y < ground) c = sand * (0.88f + 0.2f * Mathf.PerlinNoise(x * 0.15f + s, y * 0.5f));

                // Saguaro: trunk plus one arm, flowers on top in the palette colour.
                float dx = x - sagX;
                bool trunk = Mathf.Abs(dx) < 3.2f && y > ground - 4 && y < ground + n * 0.5f;
                bool armOut = y > ground + n * 0.22f && y < ground + n * 0.22f + 5 && dx > 0 && dx < 11;
                bool armUp = dx > 6 && dx < 12 && y > ground + n * 0.22f && y < ground + n * 0.38f;
                if (trunk || armOut || armUp) c = cactus * (0.8f + 0.3f * Mathf.Abs(Mathf.Sin(x * 1.3f)));
                foreach (var f in new[] { new Vector2(sagX, ground + n * 0.5f + 1), new Vector2(sagX + 9, ground + n * 0.38f + 1) })
                    if ((x - f.x) * (x - f.x) + (y - f.y) * (y - f.y) < 7f) c = color;

                // Barrel cactus with a crown of flowers.
                float bx = x - barrel.x, by = y - barrel.y;
                if (bx * bx / 49f + by * by / 64f < 1f && by < 8f) c = cactus * (0.8f + 0.3f * Mathf.Abs(Mathf.Sin(x * 1.1f)));
                for (int k = -1; k <= 1; k++)
                    if ((x - barrel.x - k * 4f) * (x - barrel.x - k * 4f) + (y - barrel.y - 8f) * (y - barrel.y - 8f) < 4f) c = color;

                // Tumbleweed: a loose tangle.
                float tx = x - tw.x, ty = y - tw.y, tr = Mathf.Sqrt(tx * tx + ty * ty);
                if (tr < 7f && Mathf.PerlinNoise(x * 0.9f + s, y * 0.9f) > 0.55f) c = tumble;

                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Space Station: a corridor of white hull panels with a light strip in the palette colour,
        // and a big window onto stars and a planet.
        static void PaintSpace(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            var rng = new System.Random(seed * 17 + 4);
            int floorTop = n / 5, winL = n / 6, winR = n - n / 6, winB = n * 2 / 5, winT = n - n / 8;
            var planetC = new Vector2(n * (0.3f + 0.3f * (float)rng.NextDouble()), winB - n * 0.05f);
            float planetR = n * 0.32f;
            var planetCol = Color.Lerp(new Color(0.55f, 0.65f, 0.85f), color, 0.45f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y < floorTop)
                {
                    // Grating.
                    c = (x % 6 > 1 && y % 4 > 1) ? new Color(0.12f, 0.13f, 0.15f) : new Color(0.38f, 0.4f, 0.44f);
                }
                else if (x > winL && x < winR && y > winB && y < winT)
                {
                    // Space through the window: stars and the curve of a planet.
                    c = new Color(0.01f, 0.01f, 0.03f);
                    if (((x * 73856093) ^ (y * 19349663) ^ seed) % 37 == 0) c = Color.white * (0.5f + 0.5f * ((x + y) % 3) / 2f);
                    float dx = x - planetC.x, dy = y - planetC.y, d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < planetR)
                    {
                        float light = Mathf.Clamp01(0.35f + 0.65f * (dx + dy) / planetR);
                        c = planetCol * (0.25f + 0.85f * light) * (0.85f + 0.3f * Mathf.PerlinNoise(x * 0.12f, y * 0.25f));
                    }
                    else if (d < planetR + 2.5f) c = Color.Lerp(planetCol, Color.white, 0.5f) * 0.8f; // thin atmosphere
                }
                else
                {
                    // Hull panels with seams.
                    float v = 0.88f - 0.05f * Mathf.PerlinNoise(x * 0.08f, y * 0.08f);
                    if (x % 24 == 0 || (y - floorTop) % 24 == 0) v = 0.45f;
                    c = new Color(v, v, v * 1.02f);
                    // Window frame.
                    if (x >= winL - 3 && x <= winR + 3 && y >= winB - 3 && y <= winT + 3) c = new Color(0.25f, 0.27f, 0.3f);
                }
                // Light strips in the palette colour: one under the window, one at the floor.
                if (Mathf.Abs(y - (winB - 8)) < 1.5f || Mathf.Abs(y - (floorTop + 3)) < 1.2f) c = Color.Lerp(color, Color.white, 0.3f);
                else
                {
                    float glow = Mathf.Exp(-Mathf.Abs(y - (winB - 8)) * 0.35f) + Mathf.Exp(-Mathf.Abs(y - (floorTop + 3)) * 0.4f);
                    if (y >= floorTop) c += color * glow * 0.35f;
                }
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Vampiric: a castle hallway at night: dark stone above wood panelling, a candle sconce
        // glowing, a red velvet drape, and a runner rug in the palette colour down the floor.
        static void PaintVampiric(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int floorTop = n * 2 / 5, wainTop = n * 58 / 100;
            var stone = new Color(0.26f, 0.25f, 0.29f);
            var wood = new Color(0.27f, 0.15f, 0.11f);
            var floor = new Color(0.20f, 0.14f, 0.13f);
            var velvet = new Color(0.45f, 0.03f, 0.07f);
            var flame = new Color(1f, 0.6f, 0.2f);
            var sconce = new Vector2(n * (0.55f + 0.1f * (seed % 2)), n * 0.68f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y < floorTop)
                {
                    // Floorboards seen in perspective, and the rug narrowing toward the back.
                    c = floor * (0.85f + 0.2f * Mathf.PerlinNoise(x * 0.1f, y * 0.6f));
                    if (y % 6 == 0) c *= 0.6f;
                    // A thin runner receding down the hall (narrower toward the back).
                    float rugHalf = n * 0.035f + (floorTop - y) * 0.16f, dx = Mathf.Abs(x - n * 0.5f);
                    if (dx < rugHalf)
                    {
                        c = color * 0.8f;
                        if (dx > rugHalf - 1.5f) c = color * 0.45f;          // dark edge
                        else if (dx > rugHalf - 3f) c = Color.Lerp(color, Color.white, 0.4f); // pale border
                        else if (((int)(x * 0.5f) + y) % 6 == 0) c = Color.Lerp(color, Color.white, 0.3f);
                    }
                }
                else if (y < wainTop)
                {
                    c = wood * (((x / 24) % 2 == 0) ? 1f : 0.85f);
                    if (y > wainTop - 3) c = wood * 1.3f;
                }
                else
                {
                    int row = (y - wainTop) / 10, bx = x + (row % 2) * 10;
                    c = stone * (0.8f + 0.3f * Mathf.PerlinNoise(bx / 20 * 2.3f + seed, row * 1.7f));
                    if ((y - wainTop) % 10 == 0 || bx % 20 == 0) c = stone * 0.4f;
                }
                // Velvet drape on the left.
                if (x < n * 0.18f && y > floorTop) c = velvet * (0.7f + 0.4f * Mathf.Abs(Mathf.Sin(x * 0.5f)));
                // Candle sconce and its warm glow.
                float sx = x - sconce.x, sy = y - sconce.y;
                if (Mathf.Abs(sx) < 1.5f && sy < 0 && sy > -9f) c = new Color(0.92f, 0.88f, 0.78f);
                if (sx * sx / 4f + (sy - 3f) * (sy - 3f) / 9f < 1f) c = flame;
                c += flame * Mathf.Exp(-(sx * sx + sy * sy) * 0.004f) * 0.35f;
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Raceway: blue sky over a grandstand full of fans, a chain-link catch fence above a safety
        // barrier in the palette colour, red-and-white kerbs and the asphalt track.
        static void PaintRaceway(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int track = n / 4, kerbTop = track + 4, barrierTop = track + n / 6, standTop = n * 82 / 100;
            var rng = new System.Random(seed * 23 + 2);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y < track) c = new Color(0.22f, 0.22f, 0.24f) * (0.9f + 0.15f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f));
                else if (y < kerbTop) c = ((x / 8) % 2 == 0) ? new Color(0.85f, 0.08f, 0.08f) : new Color(0.95f, 0.95f, 0.95f);
                else if (y < barrierTop) c = y > barrierTop - 4 ? new Color(0.97f, 0.97f, 0.97f) : color * (0.85f + 0.1f * ((y / 3) % 2));
                else if (y < standTop)
                {
                    // Grandstand: rows of fans (coloured dots with heads) behind the fence.
                    int row = (y - barrierTop) / 6, col = (x + row * 3) / 4;
                    var rr = new System.Random(row * 977 + col * 31 + seed);
                    Color[] shirts = { new Color(0.9f, 0.1f, 0.1f), new Color(0.95f, 0.85f, 0.2f), new Color(0.15f, 0.35f, 0.85f), new Color(0.95f, 0.95f, 0.95f), new Color(0.1f, 0.6f, 0.3f) };
                    c = ((y - barrierTop) % 6) < 3 ? shirts[rr.Next(shirts.Length)] : new Color(0.9f, 0.74f, 0.6f);
                    if ((x + row * 3) % 4 == 0) c = new Color(0.35f, 0.35f, 0.37f);
                }
                else if (y < standTop + 3) c = new Color(0.85f, 0.86f, 0.9f); // the roof edge
                else c = Color.Lerp(new Color(0.6f, 0.78f, 0.98f), new Color(0.35f, 0.58f, 0.92f), (float)(y - standTop) / (n - standTop));
                // The chain-link fence over everything above the barrier.
                if (y >= barrierTop && y < standTop - 2 && (((x + y) % 7 == 0) || ((x - y + 700) % 7 == 0))) c = Color.Lerp(c, new Color(0.85f, 0.86f, 0.9f), 0.7f);
                if (y >= barrierTop && x % 32 == 2) c = new Color(0.55f, 0.57f, 0.6f); // fence posts
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Hydro Race: a sunny lake. Blue sky, a green far shore, rippling water with a lane rope of
        // buoys in the palette colour and white, a race pylon, and a white wake trailing across.
        static void PaintHydro(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int shore = n * 62 / 100, ropeY = n * 40 / 100;
            float pylonX = n * (0.25f + 0.5f * (seed % 2));
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y > shore + 6) c = Color.Lerp(new Color(0.62f, 0.8f, 0.98f), new Color(0.32f, 0.58f, 0.95f), (y - shore) / (float)(n - shore));
                else if (y > shore) c = new Color(0.3f, 0.55f, 0.3f) * (0.85f + 0.2f * Mathf.PerlinNoise(x * 0.1f, seed));
                else
                {
                    // Water: deeper toward the bottom, with ripples and glints.
                    float rip = Mathf.PerlinNoise(x * 0.09f + seed * 5f, y * 0.25f);
                    c = Color.Lerp(new Color(0.1f, 0.5f, 0.62f), new Color(0.05f, 0.3f, 0.48f), 1f - y / (float)shore) * (0.85f + 0.3f * rip);
                    if (rip > 0.72f) c = Color.Lerp(c, Color.white, 0.4f);
                    // A V-shaped wake fanning back from the right.
                    float wx = x - n * 0.85f, wy = y - n * 0.18f;
                    if (wx < 0 && Mathf.Abs(Mathf.Abs(wy) - (-wx) * 0.22f) < 1.6f) c = Color.Lerp(c, Color.white, 0.75f);
                }
                // The lane rope: buoys alternating the palette colour and white.
                float bx = x % 14 - 7f, by = y - ropeY;
                if (bx * bx / 30f + by * by / 14f < 1f) c = ((x / 14) % 2 == 0 ? color : Color.white) * (1f - Mathf.Clamp01(by / 6f) * 0.25f);
                else if (Mathf.Abs(by) < 0.8f) c = new Color(0.15f, 0.17f, 0.2f);
                // A race pylon: a column in the palette colour with a white band and a pointed top.
                float px2 = Mathf.Abs(x - pylonX), py2 = y - ropeY;
                if (py2 >= 0 && py2 < n * 0.36f && px2 < 9f - (py2 > n * 0.3f ? (py2 - n * 0.3f) * 1.5f : 0f)) c = (py2 > n * 0.2f && py2 < n * 0.24f) ? Color.white : color * (0.8f + 0.25f * (1f - px2 / 9f));
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Construction Site: a pale sky with a crane in the palette colour, a chain-link fence with a
        // windscreen in the palette colour, caution tape (palette colour and black) across it, plastic
        // barriers in front, and dusty dirt with a traffic cone.
        static void PaintConstruction(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int dirtTop = n * 26 / 100, barrierTop = n * 42 / 100, fenceTop = n * 74 / 100, tapeY = n * 55 / 100;
            float coneX = n * (0.22f + 0.55f * (seed % 2));
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var c = Color.Lerp(new Color(0.78f, 0.86f, 0.95f), new Color(0.52f, 0.7f, 0.92f), y / (float)n);    // sky
                // The crane: a lattice mast and a jib across the top, in the palette colour.
                int mastX = (int)(n * (0.7f - 0.4f * (seed % 2)));
                if ((Mathf.Abs(x - mastX) < 3 && y > fenceTop - 4) || (y > n * 0.86f && y < n * 0.9f)) c = color * 0.95f;
                if (y > n * 0.86f && y < n * 0.9f && (x / 4) % 2 == 0) c = color * 0.7f;
                if (y >= dirtTop && y < fenceTop)
                {
                    // Chain-link: a diamond mesh over the sky, a windscreen in the palette colour on its lower half.
                    bool wire = ((x + y) % 7 == 0) || ((x - y + 700) % 7 == 0);
                    if (wire) c = new Color(0.75f, 0.77f, 0.8f);
                    if (y < (dirtTop + fenceTop) / 2) c = color * (0.85f + 0.1f * Mathf.Sin(x * 0.2f));
                    if (x % 40 == 3) c = new Color(0.6f, 0.62f, 0.65f); // posts
                }
                // Caution tape: palette colour and black diagonal stripes.
                if (Mathf.Abs(y - tapeY) < 3) c = ((x + y) / 5) % 2 == 0 ? new Color(0.05f, 0.05f, 0.05f) : color;
                // Plastic barriers along the bottom of the fence, with a white strip.
                if (y >= dirtTop && y < barrierTop)
                {
                    c = color * (0.8f + 0.2f * (1f - (y - dirtTop) / (float)(barrierTop - dirtTop)));
                    if (y > barrierTop - 6 && y < barrierTop - 3) c = Color.white;
                    if (x % 48 == 0) c *= 0.6f;
                }
                if (y < dirtTop)
                {
                    c = Color.Lerp(new Color(0.72f, 0.62f, 0.48f), new Color(0.56f, 0.47f, 0.36f), Mathf.PerlinNoise(x * 0.09f + seed, y * 0.09f));
                    if ((x * 7 + y * 13) % 29 == 0) c = new Color(0.62f, 0.62f, 0.6f);
                }
                // A traffic cone on the dirt.
                float cy = y - n * 0.06f, halfW = 8f - cy * 0.32f;
                if (cy >= 0 && cy < 24 && Mathf.Abs(x - coneX) < halfW) c = (cy > 9 && cy < 13) ? Color.white : color;
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // The Pitch (cel-shaded, flat colours with dark outlines): a blue sky, a white roof edge with a
        // band in the palette colour, packed stands of fans (many in the palette colour), a glowing LED
        // board in the colour, and the striped turf with a white penalty-box corner and a ball.
        static void PaintPitch(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int grassTop = n * 40 / 100, boardTop = n * 50 / 100, standsTop = n * 82 / 100, roofTop = n * 88 / 100;
            var ink = new Color(0.07f, 0.06f, 0.1f);
            Color[] shirts = { new Color(0.95f, 0.95f, 0.95f), new Color(0.12f, 0.12f, 0.14f), new Color(0.82f, 0.16f, 0.14f), new Color(0.16f, 0.32f, 0.78f), new Color(0.98f, 0.82f, 0.18f) };
            float bx = n * (0.3f + 0.35f * (seed % 2)), by = n * 0.16f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y >= roofTop) c = Color.Lerp(new Color(0.6f, 0.8f, 0.98f), new Color(0.36f, 0.6f, 0.95f), (y - roofTop) / (float)(n - roofTop));
                else if (y >= standsTop)
                {
                    c = y >= standsTop + 3 ? new Color(0.95f, 0.96f, 0.98f) : color;                                  // the roof, a band in the colour
                    if (y == standsTop + 3 || y == roofTop - 1) c = ink;
                }
                else if (y >= boardTop)
                {
                    // Rows of fans: heads above shirts, half of them in the colour.
                    int row = (y - boardTop) / 5, ry = (y - boardTop) % 5;
                    int fx = (x + row * 2) % 4;
                    c = new Color(0.36f, 0.42f, 0.56f);
                    if (fx < 3)
                    {
                        int k = (x / 4 * 7 + row * 5 + seed) % 10;
                        c = ry >= 3 ? new Color(0.94f, 0.76f, 0.62f) : k < 5 ? color : shirts[k % shirts.Length];
                        if (ry == 4 && fx == 1) c = new Color(0.12f, 0.09f, 0.07f);
                    }
                }
                else if (y >= grassTop)
                {
                    // The LED board: glowing in the colour, chunky dark "letters", an ink edge.
                    c = Color.Lerp(color, Color.white, 0.25f);
                    int ly = y - grassTop, lx = (x + seed * 11) % 24;
                    if (ly > 3 && ly < boardTop - grassTop - 3 && lx < 14 && (lx < 3 || lx > 10 || ly == 4 || ly == boardTop - grassTop - 4)) c *= 0.25f;
                    if (y == grassTop || y == boardTop - 1) c = ink;
                }
                else
                {
                    // Mown stripes, a white penalty-box corner and a ball.
                    bool light = ((x + y / 2) / 16) % 2 == 0;
                    c = light ? new Color(0.4f, 0.72f, 0.28f) : new Color(0.31f, 0.6f, 0.22f);
                    int lineY = n * 26 / 100, lineX = n * (seed % 2 == 0 ? 70 : 30) / 100;
                    if ((Mathf.Abs(y - lineY) <= 1 && x >= Mathf.Min(lineX, n / 2) && x <= Mathf.Max(lineX, n / 2)) || (Mathf.Abs(x - lineX) <= 1 && y <= lineY)) c = new Color(0.97f, 0.97f, 0.95f);
                    float d = Mathf.Sqrt((x - bx) * (x - bx) + (y - by) * (y - by));
                    if (d < 7f) c = d > 5.6f ? ink : ((Mathf.FloorToInt(x - bx + 7) / 4 + Mathf.FloorToInt(y - by + 7) / 4) % 3 == 0 ? new Color(0.12f, 0.12f, 0.14f) : Color.white);
                }
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Día de los Muertos: a violet night sky strung with papel picado in the palette colour, a
        // whitewashed graveyard wall with a painted band, a sugar skull, candles, and the path of
        // orange marigold petals.
        static void PaintMuertos(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int pathTop = n * 22 / 100, bandTop = n * 34 / 100, wallTop = n * 66 / 100, cord = n * 86 / 100;
            var white = new Color(0.93f, 0.91f, 0.86f);
            var orange = new Color(1f, 0.55f, 0.08f);
            float sx = n * (seed % 2 == 0 ? 0.62f : 0.38f), sy = n * 0.5f;
            var rng = new System.Random(seed * 17 + 3);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y >= wallTop)
                {
                    c = Color.Lerp(new Color(0.24f, 0.1f, 0.34f), new Color(0.08f, 0.04f, 0.16f), (y - wallTop) / (float)(n - wallTop));
                    if (((x * 7 + y * 13) % 97) == 0) c = new Color(1f, 0.8f, 0.5f);                                       // spirit lights
                    // Papel picado hanging from the cord: flags in the palette colour with cut holes.
                    int fx = (x + seed * 3) % 14;
                    float sag = 2f * Mathf.Sin(x / (float)n * Mathf.PI);
                    if (Mathf.Abs(y - (cord - sag)) < 0.8f) c = new Color(0.1f, 0.08f, 0.1f);
                    else if (fx < 11 && y < cord - sag && y > cord - sag - 12)
                    {
                        int ly = (int)(cord - sag) - y;
                        bool hole = (fx + ly) % 4 == 0 && ly > 2 && ly < 10;
                        if (!hole) c = Color.Lerp(color, Color.white, 0.1f);
                    }
                }
                else if (y >= bandTop) c = white * (0.92f + 0.08f * Mathf.PerlinNoise(x * 0.15f + seed, y * 0.15f));
                else if (y >= pathTop) c = y >= bandTop - 2 ? white * 0.8f : color * 0.9f;                                 // painted band
                else
                {
                    c = new Color(0.4f, 0.31f, 0.24f) * (0.9f + 0.15f * Mathf.PerlinNoise(x * 0.2f, y * 0.2f));
                    float centre = n * 0.5f + Mathf.Sin(y * 0.2f) * 2f;
                    if (Mathf.Abs(x - centre) < n * 0.3f && ((x * 31 + y * 17 + seed) % 5) != 0) c = orange * (0.85f + 0.2f * (((x + y * 3) % 7) / 7f));
                }
                // The sugar skull on the wall: white, eye sockets and a flower in the palette colour.
                float dx = (x - sx) / 11f, dy = (y - sy) / 12f;
                if (dx * dx + dy * dy < 1f || (Mathf.Abs(x - sx) < 6f && y < sy - 8 && y > sy - 15))
                {
                    c = new Color(0.97f, 0.95f, 0.9f);
                    float ex = Mathf.Abs(x - sx) - 4.5f, ey = y - sy + 1f;
                    if (ex * ex + ey * ey < 9f) c = color;
                    if (Mathf.Abs(x - sx) < 1.2f && y > sy + 5 && y < sy + 9) c = color;
                    if (y < sy - 9 && y > sy - 13 && (int)(x - sx + 20) % 2 == 0) c = new Color(0.2f, 0.15f, 0.15f);
                }
                // Candles along the foot of the wall.
                int cxp = (x + seed * 5) % 12;
                if (y >= pathTop && y < pathTop + 9 && cxp >= 5 && cxp <= 6) c = new Color(0.98f, 0.94f, 0.82f);
                if (y >= pathTop + 9 && y < pathTop + 12 && cxp >= 5 && cxp <= 6) c = new Color(1f, 0.82f, 0.3f);
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Great Wall: an evening sky over green hills with the Great Wall's battlements running along
        // the ridge, a roof of golden glazed tiles over a painted beam, a lacquered wall in the palette
        // colour with a glowing lantern, and grey palace paving.
        static void PaintGreatWall(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int pavingTop = n * 20 / 100, beamBottom = n * 58 / 100, roofBottom = n * 66 / 100, roofTop = n * 74 / 100;
            var lacquer = Color.Lerp(color, new Color(0.3f, 0.12f, 0.1f), 0.12f);
            var gold = new Color(0.95f, 0.72f, 0.18f);
            var brick = new Color(0.58f, 0.56f, 0.52f);
            float lx = n * (seed % 2 == 0 ? 0.68f : 0.32f), ly = n * 0.4f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                // The far hills and the Great Wall along their ridge.
                float ridge = roofTop + 6 + 7f * Mathf.Sin(x * 0.11f + seed) + 4f * Mathf.Sin(x * 0.27f + seed * 2f);
                if (y >= roofTop)
                {
                    c = Color.Lerp(new Color(0.98f, 0.8f, 0.6f), new Color(0.56f, 0.66f, 0.82f), (y - roofTop) / (float)(n - roofTop));
                    if (y < ridge) c = Color.Lerp(new Color(0.3f, 0.48f, 0.34f), new Color(0.46f, 0.6f, 0.5f), (y - roofTop) / 12f);
                    else if (y < ridge + 3) c = brick;                                                        // the wall
                    else if (y < ridge + 5 && (x / 2) % 2 == 0) c = brick;                                    // its battlements
                }
                else if (y >= roofBottom)
                {
                    // Golden roof tiles: rounded channels, an eave line along the bottom.
                    float u = (x % 6) / 6f;
                    c = gold * (0.6f + 0.45f * Mathf.Sin(u * Mathf.PI));
                    if (y < roofBottom + 2) c = gold * 0.55f;
                }
                else if (y >= beamBottom)
                {
                    // The painted beam: teal and blue panels framed in gold.
                    int seg = x / 16;
                    c = seg % 2 == 0 ? new Color(0.1f, 0.5f, 0.46f) : new Color(0.12f, 0.24f, 0.58f);
                    if (y == beamBottom || y == roofBottom - 1 || x % 16 == 0) c = gold;
                }
                else if (y >= pavingTop)
                {
                    c = lacquer * (0.92f + 0.08f * Mathf.PerlinNoise(x * 0.2f + seed, y * 0.05f));
                    if (y < pavingTop + 4) c = new Color(0.9f, 0.89f, 0.85f);                                 // the marble plinth
                    // A glowing lantern on a cord.
                    float dx = (x - lx) / 7f, dy = (y - ly) / 8f, r = dx * dx + dy * dy;
                    if (Mathf.Abs(x - lx) < 1f && y > ly + 7 && y < beamBottom) c = new Color(0.1f, 0.08f, 0.06f);
                    if (r < 1f) c = Color.Lerp(Color.Lerp(color, Color.white, 0.55f), Color.Lerp(color, Color.white, 0.15f), r);
                    else if (r < 2.2f) c = Color.Lerp(c, Color.Lerp(color, Color.white, 0.4f), (2.2f - r) * 0.25f); // its glow
                    if ((Mathf.Abs(y - (ly + 8)) < 1f || Mathf.Abs(y - (ly - 8)) < 1f) && Mathf.Abs(x - lx) < 4f) c = gold;
                    if (Mathf.Abs(x - lx) < 1f && y < ly - 8 && y > ly - 14) c = gold;                         // tassel
                }
                else
                {
                    int row = y / 6, bx = (x + (row % 2) * 6) % n;
                    c = (y % 6 == 0 || bx % 12 == 0) ? new Color(0.36f, 0.35f, 0.34f) : new Color(0.62f, 0.61f, 0.59f) * (0.88f + 0.12f * ((row * 5 + bx / 12) % 3) / 2f);
                }
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // The Labyrinth: a rose-and-violet dusk sky over a cream plastered wall with a Greek-key frieze,
        // a painted dado in the palette colour, a Minoan column (shaft in the colour, widening upward,
        // black cushion capital) topped with horns, and worn flagstones with Ariadne's red thread.
        static void PaintLabyrinth(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int floorTop = n * 22 / 100, dadoTop = n * 38 / 100, friezeBottom = n * 68 / 100, wallTop = n * 78 / 100;
            var paint = Color.Lerp(color, new Color(0.55f, 0.45f, 0.38f), 0.18f);
            var ink = new Color(0.12f, 0.08f, 0.07f);
            var plaster = new Color(0.9f, 0.82f, 0.68f);
            var stone = new Color(0.78f, 0.7f, 0.58f);
            float colX = n * (seed % 2 == 0 ? 0.72f : 0.28f);
            float threadY = n * 0.1f;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                float dx = Mathf.Abs(x - colX);
                if (y >= wallTop + 10) c = Color.Lerp(new Color(0.96f, 0.66f, 0.5f), new Color(0.42f, 0.3f, 0.5f), (y - wallTop - 10) / (float)(n - wallTop - 10));
                else if (y >= wallTop)
                {
                    // Horns of consecration along the wall top, against the sky.
                    int hx = (x + seed * 5) % 16, hy = y - wallTop;
                    bool horn = hy < 3 || ((hx == 3 || hx == 4 || hx == 11 || hx == 12) && hy < 9);
                    c = horn ? stone : Color.Lerp(new Color(0.96f, 0.66f, 0.5f), new Color(0.88f, 0.58f, 0.5f), hy / 10f);
                }
                else if (y >= friezeBottom)
                {
                    // The Greek-key frieze: a dark key on a light band.
                    int fy = y - friezeBottom, fh = wallTop - friezeBottom;
                    int k = (x + seed * 3) % 12;
                    bool line = fy == 1 || fy == fh - 2 || (k == 0 && fy > 1) || (k < 9 && fy == fh - 5) || (k == 8 && fy > 3 && fy < fh - 4) || (k > 3 && k < 9 && fy == 4) || (k == 4 && fy >= 4 && fy < fh - 5);
                    c = line ? ink : new Color(0.95f, 0.9f, 0.8f);
                }
                else if (y >= dadoTop) c = plaster * (0.94f + 0.06f * Mathf.PerlinNoise(x * 0.15f + seed, y * 0.15f));
                else if (y >= floorTop) c = y >= dadoTop - 2 ? ink : paint;
                else
                {
                    // Flagstones: rows of slabs with dark joints, and the red thread across them.
                    int row = y / 8, sx = (x + row * 9) % 20;
                    c = (y % 8 == 0 || sx == 0) ? stone * 0.7f : stone * (0.9f + 0.1f * ((row * 7 + (x + row * 9) / 20) % 3) / 2f);
                    if (Mathf.Abs(y - (threadY + Mathf.Sin(x * 0.12f) * 3f)) < 1f) c = new Color(0.78f, 0.1f, 0.08f);
                }
                // The Minoan column in front, from the floor to the wall top.
                if (y >= floorTop - 4 && y < wallTop + 2)
                {
                    float t = (y - floorTop) / (float)(wallTop - floorTop);
                    float r = Mathf.Lerp(6f, 9f, t);
                    if (y >= wallTop - 7) { if (dx < 12f) c = y >= wallTop - 2 ? ink * 1.3f : ink; }  // the cushion capital and abacus
                    else if (y < floorTop) { if (dx < 9f) c = ink; }                                   // the base
                    else if (dx < r) c = paint * (1.05f - 0.35f * (dx / r) * (dx / r));                 // the shaft, shaded round
                }
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Colosseum: blue sky over a striped awning in the palette colour and white, tiers of stands
        // dotted with fans, a marble podium wall hung with a banner in the palette colour, and the
        // arena sand with a travertine maze wall in front.
        static void PaintColosseum(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int sandTop = n * 18 / 100, wallTop = n * 34 / 100, podiumTop = n * 46 / 100, standsTop = n * 80 / 100;
            float bannerX = n * (0.3f + 0.4f * (seed % 2));
            var rng = new System.Random(seed * 13 + 5);
            Color[] tunics = { new Color(0.94f, 0.92f, 0.86f), new Color(0.72f, 0.14f, 0.1f), new Color(0.82f, 0.62f, 0.22f), new Color(0.36f, 0.44f, 0.58f), new Color(0.48f, 0.32f, 0.2f) };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y >= standsTop + 8) c = Color.Lerp(new Color(0.62f, 0.78f, 0.96f), new Color(0.38f, 0.6f, 0.92f), (y - standsTop) / (float)(n - standsTop));
                else if (y >= standsTop) c = ((x + y) / 12) % 2 == 0 ? color * 0.95f : new Color(0.94f, 0.9f, 0.8f);            // the awning's stripes
                else if (y >= podiumTop)
                {
                    // Tiers of seats, each row with fans' heads and tunics.
                    int row = (y - podiumTop) / 6, ry = (y - podiumTop) % 6;
                    c = new Color(0.86f, 0.78f, 0.64f) * (ry == 0 ? 0.7f : 1f);
                    int fx = (x + row * 3) % 5;
                    if (ry >= 1 && fx < 3 && ((x / 5 + row) % 7 != 0))
                        c = ry >= 4 ? new Color(0.84f, 0.62f, 0.46f) : tunics[(x / 5 * 7 + row * 3) % tunics.Length];
                    if (x % 32 == 16) c = new Color(0.62f, 0.56f, 0.48f); // an aisle
                }
                else if (y >= wallTop)
                {
                    c = new Color(0.93f, 0.91f, 0.86f) * (y >= podiumTop - 3 ? 1.05f : 0.95f);                                  // marble podium
                    if (y >= podiumTop - 9 && y < podiumTop - 6) c = color;                                                          // painted band
                    if (Mathf.Abs(x - bannerX) < 9 && y < podiumTop - 9 && y > wallTop + 4) c = color * (0.9f + 0.1f * Mathf.Sin(x * 0.5f));
                }
                else if (y >= sandTop)
                {
                    // A travertine maze wall in blocks, with a marble coping.
                    int row = (y - sandTop) / 7, bx = x + (row % 2) * 10;
                    c = new Color(0.9f, 0.83f, 0.7f) * (0.92f + 0.08f * Mathf.PerlinNoise(bx / 20 * 3.1f, row * 1.7f));
                    if ((y - sandTop) % 7 == 0 || bx % 20 == 0) c = new Color(0.62f, 0.56f, 0.47f);
                    if (y >= wallTop - 3) c = new Color(0.95f, 0.93f, 0.88f);
                }
                else c = Color.Lerp(new Color(0.9f, 0.78f, 0.56f), new Color(0.78f, 0.64f, 0.44f), Mathf.PerlinNoise(x * 0.1f + seed, y * 0.1f)) * (0.94f + 0.1f * (float)rng.NextDouble());
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Battlefield: a smoky grey sky with a column of smoke, a sandbag wall topped with razor wire,
        // a post flying a flag in the palette colour, and rutted mud with a puddle in front.
        static void PaintBattle(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int mudTop = n * 30 / 100, bagRows = 5, bagH = n * 7 / 100, wallTop = mudTop + bagRows * bagH;
            float postX = n * (0.2f + 0.55f * (seed % 2));
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                // Sky: overcast, darker toward the top, with a drifting column of smoke.
                var c = Color.Lerp(new Color(0.62f, 0.6f, 0.56f), new Color(0.38f, 0.37f, 0.35f), (y - wallTop) / (float)(n - wallTop));
                float smokeX = n * (0.75f - 0.5f * (seed % 2)) + (y - wallTop) * 0.25f;
                float sw = 6f + (y - wallTop) * 0.25f;
                if (y > wallTop && Mathf.Abs(x - smokeX) < sw * (0.7f + 0.3f * Mathf.PerlinNoise(x * 0.1f, y * 0.1f))) c = Color.Lerp(c, new Color(0.25f, 0.24f, 0.23f), 0.7f);
                // Sandbag wall: rows of rounded bags, offset like brickwork.
                if (y >= mudTop && y < wallTop)
                {
                    int row = (y - mudTop) / bagH, bagW = n / 5;
                    int bx = x + (row % 2) * bagW / 2;
                    float u = (bx % bagW) / (float)bagW - 0.5f, v = ((y - mudTop) % bagH) / (float)bagH - 0.5f;
                    float round = 1f - (u * u * 2.2f + v * v * 2.6f);
                    c = new Color(0.66f, 0.58f, 0.42f) * (0.55f + 0.5f * Mathf.Clamp01(round));
                }
                // Razor wire coils along the top.
                float wy = y - (wallTop + 7);
                float wx = (x % 12) - 6f;
                if (Mathf.Abs(Mathf.Sqrt(wx * wx + wy * wy) - 6f) < 0.8f) c = new Color(0.7f, 0.7f, 0.72f);
                // Mud: brown, with tread ruts and a puddle.
                if (y < mudTop)
                {
                    c = Color.Lerp(new Color(0.38f, 0.29f, 0.2f), new Color(0.22f, 0.17f, 0.12f), Mathf.PerlinNoise(x * 0.08f + seed, y * 0.08f));
                    if (y % 9 < 2 && (x / 20) % 3 == 1) c *= 0.7f;
                    float px2 = (x - n * 0.55f) / (n * 0.22f), py2 = (y - mudTop * 0.4f) / (n * 0.06f);
                    if (px2 * px2 + py2 * py2 < 1f) c = Color.Lerp(new Color(0.18f, 0.17f, 0.15f), new Color(0.55f, 0.54f, 0.5f), Mathf.Clamp01(1f - py2 * py2) * 0.35f);
                }
                // A wooden post with a flag in the palette colour.
                if (Mathf.Abs(x - postX) < 2.5f && y >= mudTop - 4 && y < n * 0.9f) c = new Color(0.36f, 0.27f, 0.18f);
                if (x > postX + 2 && x < postX + n * 0.22f && y > n * 0.72f && y < n * 0.88f) c = color * (0.85f + 0.15f * Mathf.Sin(x * 0.3f));
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Other Worldly: a violet alien sky with a ringed planet, a ridge of violet rock, and glowing
        // alien plants (bulb stalks, a crystal, an umbrella tree) in the palette colour on dusky soil.
        static void PaintAlien(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int soilTop = n * 24 / 100, rockTop = n * 50 / 100;
            var planet = new Vector2(n * (0.3f + 0.35f * (seed % 2)), n * 0.8f);
            float pr = n * 0.14f;
            var glow = Color.Lerp(color, Color.white, 0.35f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                // Sky: violet fading to deep purple, with a ringed planet.
                c = Color.Lerp(new Color(0.42f, 0.26f, 0.5f), new Color(0.12f, 0.06f, 0.22f), (y - rockTop) / (float)(n - rockTop));
                float dx = x - planet.x, dy = y - planet.y;
                if (dx * dx + dy * dy < pr * pr) c = Color.Lerp(new Color(0.9f, 0.7f, 0.85f), new Color(0.6f, 0.45f, 0.7f), (dy + pr) / (2f * pr));
                float ringR = Mathf.Sqrt(dx * dx + (dy * 3.2f) * (dy * 3.2f));
                if (ringR > pr * 1.25f && ringR < pr * 1.7f && !(dy > 0 && dx * dx + dy * dy < pr * pr)) c = new Color(0.82f, 0.78f, 0.92f);
                // A jagged ridge of violet rock.
                float ridge = rockTop + Mathf.PerlinNoise(x * 0.06f + seed * 3f, 0.5f) * n * 0.12f;
                if (y < ridge) c = Color.Lerp(new Color(0.46f, 0.4f, 0.56f), color, 0.15f) * (0.75f + 0.3f * Mathf.PerlinNoise(x * 0.12f, y * 0.12f));
                // Dusky soil.
                if (y < soilTop) c = new Color(0.3f, 0.28f, 0.38f) * (0.85f + 0.25f * Mathf.PerlinNoise(x * 0.2f + seed, y * 0.2f));
                // Bulb stalks with glowing bulbs, and a crystal.
                for (int k = 0; k < 4; k++)
                {
                    float sx = n * (0.12f + k * 0.11f), top = soilTop + n * (0.16f + 0.07f * ((k + seed) % 3));
                    if (Mathf.Abs(x - sx) < 1.3f && y >= soilTop - 4 && y < top) c = color * 0.7f;
                    float bx = x - sx, by = y - top;
                    if (bx * bx + by * by * 0.6f < 30f) c = glow;
                    c += color * Mathf.Exp(-(bx * bx + by * by) * 0.01f) * 0.25f;
                }
                float cx = x - n * 0.62f, cy = y - soilTop;
                if (cy > -4 && Mathf.Abs(cx + cy * 0.25f) < (n * 0.32f - cy) * 0.14f && cy < n * 0.3f) c = Color.Lerp(glow, color, 0.4f);
                // An umbrella tree on the right: a trunk and a wide glowing-spotted cap.
                float tx = x - n * 0.84f, ty = y - soilTop;
                if (Mathf.Abs(tx) < 3f && ty > -4 && ty < n * 0.5f) c = new Color(0.36f, 0.3f, 0.46f);
                float capY = y - (soilTop + n * 0.5f);
                if (tx * tx / (n * n * 0.03f) + capY * capY / (n * n * 0.005f) < 1f) c = ((int)(tx + 40) / 6 % 3 == 0 && capY < 0) ? glow : color * 0.75f;
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Prison Break: a cell-block wall at night: steel tread-plate floor with a painted stripe in the
        // palette colour, a dark two-tone band, cinder blocks, a barred cell door in the palette colour
        // with the dark cell behind it, and a caged lamp casting a cold glow.
        static void PaintPrison(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            int floorTop = n * 22 / 100, bandTop = n * 42 / 100;
            float doorL = n * (0.36f + 0.06f * (seed % 2)), doorR = doorL + n * 0.42f, doorTop = n * 0.8f;
            var lamp = new Vector2(n * 0.16f, n * 0.86f);
            var block = new Color(0.78f, 0.78f, 0.74f);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y < floorTop)
                {
                    // Diamond tread plate, and the painted stripe running along the wall's foot.
                    int cx = x / 8, cy = y / 6;
                    float u = (x % 8) / 8f - 0.5f, v = (y % 6) / 6f - 0.5f;
                    bool lean = (cx + cy) % 2 == 0;
                    float a = lean ? u + v : u - v, b = lean ? u - v : u + v;
                    c = new Color(0.42f, 0.44f, 0.47f) * (Mathf.Abs(a) < 0.34f && Mathf.Abs(b) < 0.1f ? 1.45f : 1f);
                    if (y > floorTop - 9 && y < floorTop - 4) c = color;
                }
                else if (y < bandTop) c = y > bandTop - 3 ? color : new Color(0.22f, 0.25f, 0.27f);
                else
                {
                    int row = (y - bandTop) / 8, bx = x + (row % 2) * 8;
                    c = block * (0.9f + 0.12f * Mathf.PerlinNoise(bx / 16 * 2.1f + seed, row * 1.9f));
                    if ((y - bandTop) % 8 == 0 || bx % 16 == 0) c = block * 0.62f;
                }
                // The cell door: the dark cell, a frame and bars in the palette colour.
                if (x >= doorL && x < doorR && y >= floorTop && y < doorTop)
                {
                    c = new Color(0.04f, 0.04f, 0.05f);
                    float lx = x - doorL;
                    bool bar = (int)lx % 11 < 3, band = Mathf.Abs(y - (floorTop + 4)) < 2 || Mathf.Abs(y - n * 0.5f) < 2 || y > doorTop - 5;
                    bool post = lx < 4 || x > doorR - 5;
                    if (bar || band || post) c = color * (0.75f + 0.35f * Mathf.Clamp01(1f - Mathf.Abs(((int)lx % 11) - 1f) / 2f));
                }
                // Caged lamp and its cold glow.
                float sx = x - lamp.x, sy = y - lamp.y;
                if (Mathf.Abs(sx) < 12f && Mathf.Abs(sy) < 4f) c = new Color(0.92f, 0.97f, 1f);
                c += new Color(0.75f, 0.88f, 1f) * Mathf.Exp(-(sx * sx + sy * sy) * 0.0016f) * 0.35f;
                // Night: a gentle vignette.
                float vx = (x - n / 2f) / (n / 2f), vy = (y - n / 2f) / (n / 2f);
                c *= 1f - 0.3f * Mathf.Clamp01(vx * vx + vy * vy - 0.35f);
                c.r = Mathf.Clamp01(c.r); c.g = Mathf.Clamp01(c.g); c.b = Mathf.Clamp01(c.b); c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Haunted House: a clay room at dusk — floorboards, wood wainscoting, striped wallpaper in
        // the palette colour, a crooked gilt portrait with button eyes, and a cobweb in the corner.
        static void PaintHaunted(Color[] px, int ox, int oy, int n, Color color, int seed)
        {
            var paper = Color.Lerp(color, new Color(0.40f, 0.36f, 0.44f), 0.45f) * 0.85f;
            var paperB = paper * 0.78f;
            var motif = Color.Lerp(paper, new Color(0.88f, 0.82f, 0.70f), 0.35f);
            var wood = new Color(0.34f, 0.21f, 0.14f);
            var woodDark = new Color(0.20f, 0.12f, 0.08f);
            var boards = new Color(0.42f, 0.27f, 0.17f);
            var gilt = new Color(0.62f, 0.46f, 0.22f);
            var canvas = new Color(0.20f, 0.30f, 0.30f);
            var skin = new Color(0.86f, 0.80f, 0.72f);
            var hair = new Color(0.12f, 0.07f, 0.07f);
            int floorTop = n * 18 / 100, wainTop = n * 42 / 100, railTop = wainTop + 3, crown = n - 6;
            float pcx = n * 0.55f, pcy = n * 0.69f, pw = n * 0.17f, ph = n * 0.21f;
            float ang = (seed % 2 == 0 ? 1f : -1f) * 0.12f, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
            float s = seed * 17.3f;

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color c;
                if (y < floorTop)
                {
                    int row = y / 6;
                    c = boards * (0.85f + 0.2f * Mathf.PerlinNoise(row * 3.1f + s, (x + row * 29) / 40 * 1.7f));
                    if (y % 6 == 0 || (x + row * 29) % 40 == 0) c = woodDark * 0.6f;
                }
                else if (y < wainTop)
                {
                    int lx = x % (n / 2);
                    bool frame = lx < 5 || lx > n / 2 - 6 || y < floorTop + 6 || y > wainTop - 5;
                    c = frame ? wood : wood * 0.85f;
                    if (y < floorTop + 3) c = woodDark;
                }
                else if (y < railTop) c = woodDark;
                else if (y < crown)
                {
                    int stripe = (x / 8) % 2;
                    c = stripe == 0 ? paper : paperB;
                    int mx = x % 16 - 4, my = (y - railTop) % 16 - 8;
                    if (stripe == 0 && Mathf.Abs(mx) / 3f + Mathf.Abs(my) / 5f < 1f) c = motif;
                }
                else c = woodDark;

                // Crooked portrait.
                float dx = x - pcx, dy = y - pcy;
                float rx = dx * ca + dy * sa, ry = -dx * sa + dy * ca;
                if (Mathf.Abs(rx) < pw && Mathf.Abs(ry) < ph)
                {
                    if (Mathf.Abs(rx) > pw - 4 || Mathf.Abs(ry) > ph - 4) c = gilt;
                    else
                    {
                        c = canvas;
                        float hx = rx / (pw * 0.62f), hy = (ry - ph * 0.12f) / (ph * 0.62f);
                        if (hx * hx + hy * hy < 1f) c = hair;
                        float fx = rx / (pw * 0.48f), fy = (ry - ph * 0.02f) / (ph * 0.5f);
                        if (fx * fx + fy * fy < 1f) c = skin;
                        foreach (float ex in new[] { -pw * 0.2f, pw * 0.2f })
                            if ((rx - ex) * (rx - ex) + (ry - ph * 0.08f) * (ry - ph * 0.08f) < 5f) c = new Color(0.04f, 0.04f, 0.05f);
                    }
                }

                // Cobweb in the top-left corner.
                float wx = x, wy = n - 1 - y, wr = Mathf.Sqrt(wx * wx + wy * wy);
                if (wr < 28f && wr > 1f)
                {
                    float th = Mathf.Atan2(wy, wx);
                    bool spoke = false;
                    for (int k = 0; k < 4; k++)
                        if (wr * Mathf.Abs(Mathf.Sin(th - (k + 0.5f) / 4f * Mathf.PI * 0.5f)) < 0.7f) spoke = true;
                    bool ring = Mathf.Abs(wr - 10f) < 0.6f || Mathf.Abs(wr - 19f) < 0.6f;
                    if (spoke || ring) c = Color.Lerp(c, new Color(0.86f, 0.85f, 0.92f), 0.8f);
                }

                // Clay mottle and a dusky vignette.
                c *= 0.9f + 0.14f * Mathf.PerlinNoise(x * 0.12f + s, y * 0.12f);
                float vx = (x - n / 2f) / (n / 2f), vy = (y - n / 2f) / (n / 2f);
                c *= 1f - 0.35f * Mathf.Clamp01(vx * vx + vy * vy - 0.3f);
                c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }

        // Castle skin: a stretch of battlemented watercolour wall with ink-drawn stones,
        // standing on its painted grounds.
        static void PaintCastle(Color[] px, int ox, int oy, int n, CastleTuning t, int seed)
        {
            int groundH = n / 4, wallTop = n - n / 6, merlonH = n / 9;
            float s = seed * 13.7f;

            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float wash = Mathf.PerlinNoise(x * 0.045f + s, y * 0.045f + s);
                float grain = Mathf.PerlinNoise(x * 0.5f + s, y * 0.5f) - 0.5f;
                Color c;

                bool inMerlon = y >= wallTop && y < wallTop + merlonH && (x / (n / 6)) % 2 == 0;
                if (y < groundH)
                {
                    c = Color.Lerp(t.groundA, t.groundB, Mathf.SmoothStep(0.3f, 0.75f, wash));
                    c = Color.Lerp(c, t.groundAccent, Mathf.SmoothStep(0.65f, 0.85f, Mathf.PerlinNoise(x * 0.08f, y * 0.08f + s)) * 0.5f);
                }
                else if (y < wallTop || inMerlon)
                {
                    // Bricks: offset rows, each stone its own tint, ink mortar.
                    int bh = n / 10, bw = n / 5;
                    int row = (y - groundH) / bh;
                    int bx = x + (row % 2) * bw / 2;
                    int col = bx / bw;
                    float stone = Mathf.PerlinNoise(col * 3.1f + s, row * 2.7f);
                    c = Color.Lerp(t.stoneA, t.stoneB, Mathf.SmoothStep(0.3f, 0.75f, wash)) * (0.85f + 0.3f * stone);
                    if (stone > 0.8f) c = Color.Lerp(c, t.stoneAccent, 0.35f);
                    // Painted shading: lower part of the wall glazed with the shadow colour.
                    c = Color.Lerp(c, t.shadow, Mathf.Clamp01((groundH + bh * 1.5f - y) / (bh * 3f)) * 0.5f);
                    bool mortar = ((y - groundH) % bh) < 1 || (bx % bw) < 1;
                    bool edge = y == wallTop - 1 || (inMerlon && (y == wallTop + merlonH - 1 || x % (n / 6) == 0 || x % (n / 6) == n / 6 - 1));
                    if (mortar && Mathf.PerlinNoise(x * 0.3f, y * 0.3f + s) > 0.3f) c = Color.Lerp(c, t.ink, 0.8f);
                    if (edge) c = t.ink;
                }
                else
                {
                    // Paper-coloured sky.
                    c = Color.Lerp(new Color(0.97f, 0.93f, 0.85f), t.groundA, 0.15f + 0.15f * wash);
                }

                c *= 1f + grain * 0.12f;
                c.a = 1f;
                px[(oy + y) * Size + ox + x] = c;
            }
        }
    }
}
