using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // ---------------- Día de los Muertos (a Mexican graveyard on the night of the dead, the land of the dead all round) ----------------
    public static partial class MazeGeometry
    {
        /// <summary>
        /// Día de los Muertos: the maze as a Mexican panteón on the night of the dead. Old
        /// whitewashed adobe walls with a painted band in the dimension's colour and terracotta
        /// copings; pillars topped with pots of marigolds. A path of orange cempasúchil petals runs
        /// down the middle of every passage (always orange: the marigolds guide the spirits home),
        /// and strings of papel picado in the dimension's colour hang across the corridors. Along
        /// the walls: ofrendas under arches of marigolds (photographs, sugar skulls, pan de muerto,
        /// candles), little painted mausoleums, graves with headstones, iron and wooden crosses,
        /// clusters of candles, skull niches and pots of flowers. The outer walls are rows of burial
        /// niches, iron gates and marigold garlands. Outside lies the land of the dead (shared by every
        /// dimension: see AddSpiritRealm).
        /// </summary>
        public static void BuildMuertos(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.ddWall, skin.ddEarth, wallHeight, wallThickness, skin.pit, PanelPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("Muertos").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;

            // Square whitewashed pillars where walls meet, a terracotta cap and a pot of marigolds on each.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                if (!HasColumn(maze, vx, vy)) continue;
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                Prop("Pillar", decor, PrimitiveType.Cube, p + Vector3.up * ((h + 0.2f) / 2f), Quaternion.identity, new Vector3(0.5f, h + 0.2f, 0.5f), skin.ddWall);
                Prop("PillarCap", decor, PrimitiveType.Cube, p + Vector3.up * (h + 0.26f), Quaternion.identity, new Vector3(0.62f, 0.12f, 0.62f), skin.ddClay);
                Prop("PillarMarigolds", decor, LabBallLow, p + Vector3.up * (h + 0.44f), Quaternion.Euler(0f, (vx * 37 + vy * 11) % 360, 0f), new Vector3(0.46f, 0.32f, 0.46f), skin.ddMarigold);
            }

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                var mid = center + Vector3.down * (h / 2f);

                // A terracotta coping (walls along Z a hair higher, so where two meet one is cleanly on top).
                float lift = alongX ? 0f : 0.012f;
                Prop("Coping", decor, PrimitiveType.Cube, mid + Vector3.up * (h + 0.05f + lift), Quaternion.identity, Long(c, 0.1f, t + 0.1f), skin.ddClay);

                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 5309);
                    var outN = normal * side;
                    var foot = mid + outN * (t / 2f);
                    if (FacesOutside(maze, foot, outN, c))
                    {
                        MuertosExterior(decor, maze, center, foot, outN, along, alongX, key, skin, c, h, t);
                        continue;
                    }

                    // A painted band along the foot of the wall.
                    Prop("Band", decor, PrimitiveType.Cube, foot + outN * 0.008f + Vector3.up * 0.3f, Quaternion.identity, Long(c - t, 0.6f, 0.016f), skin.ddColor, false);

                    float a = (Rand01(key, 1) - 0.5f) * 0.6f;
                    var spot = foot + along * a;
                    switch (key % 12)
                    {
                        case 0: Ofrenda(decor, foot, outN, along, alongX, key, skin); break;
                        case 1: case 8: Mausoleum(decor, foot, outN, along, alongX, skin); break;
                        case 2: case 10: Grave(decor, spot, outN, along, alongX, key, skin); break;
                        case 3: IronCross(decor, spot, outN, along, key, skin); break;
                        case 4: CandleCluster(decor, spot, outN, along, key, skin); break;
                        case 5: WoodCross(decor, spot, outN, along, alongX, key, skin); break;
                        case 6: SkullNiche(decor, spot, outN, along, alongX, skin); break;
                        case 7: FlowerPots(decor, spot, outN, along, key, skin); break;
                        default: break;
                    }
                }
                index++;
            }

            PetalPath(decor, maze, skin);
            PapelPicado(decor, maze, skin, h, t);
        }

        // ---- The path of marigold petals ----

        /// <summary>
        /// Cempasúchil petals strewn down the middle of every passage: a patch in each cell and
        /// one on each open edge between cells, overlapping into an unbroken path (the patches sit
        /// at slightly different heights so they never fight over one surface).
        /// </summary>
        static void PetalPath(Transform parent, MazeLayout maze, Skin skin)
        {
            int n = maze.size;
            const float size = 1.25f, wide = 1.15f, longer = 1.95f; // (a strip down the middle, earth either side)
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!maze.IsActive(cell) || maze.IsHole(cell)) continue;
                var p = maze.CellCenter(cell);
                int r = (x * 7 + y * 13) % 4;
                Prop("Petals", parent, PrimitiveType.Cube, p + Vector3.up * 0.012f, Quaternion.Euler(0f, r * 90f, 0f), new Vector3(size, 0.004f, size), skin.ddPetals, false);
                foreach (var d in new[] { Cardinal.North, Cardinal.East })
                {
                    var next = cell + d.Step();
                    if (maze.HasWall(cell, d) || !maze.IsActive(next) || maze.IsHole(next)) continue;
                    var q = (p + maze.CellCenter(next)) / 2f;
                    float lift = d == Cardinal.North ? 0.02f : 0.016f;
                    Prop("Petals", parent, PrimitiveType.Cube, q + Vector3.up * lift, Quaternion.Euler(0f, ((r + 1) % 2) * 180f, 0f), d == Cardinal.North ? new Vector3(wide, 0.004f, longer) : new Vector3(longer, 0.004f, wide), skin.ddPetals, false);
                }
            }
        }

        /// <summary>Strings of papel picado across some corridors: a cord from wall to wall with cut-paper flags in the dimension's colour.</summary>
        static void PapelPicado(Transform parent, MazeLayout maze, Skin skin, float h, float t)
        {
            int n = maze.size;
            float c = maze.cellSize;
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!maze.IsActive(cell)) continue;
                int key = Hash(x * 101 + y * 37 + 919);
                if (key % 5 > 1) continue; // (about two corridors in five)
                bool acrossX = maze.HasWall(cell, Cardinal.East) && maze.HasWall(cell, Cardinal.West);
                bool acrossZ = maze.HasWall(cell, Cardinal.North) && maze.HasWall(cell, Cardinal.South);
                if (!acrossX && !acrossZ) continue;
                var p = maze.CellCenter(cell) + Vector3.up * 2.55f;
                var across = acrossX ? Vector3.right : Vector3.forward;
                float span = c - t;
                Prop("PapelCord", parent, PrimitiveType.Cube, p, Quaternion.LookRotation(across), new Vector3(0.012f, 0.012f, span), skin.ddDark, false);
                var face = acrossX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
                const int flags = 5;
                for (int k = 0; k < flags; k++)
                {
                    float a = ((k + 0.5f) / flags - 0.5f) * span;
                    float sag = 0.05f * (1f - 4f * (a / span) * (a / span));
                    var fp = p + across * a + Vector3.down * (0.27f + sag);
                    Prop("Papel", parent, PrimitiveType.Cube, fp, face * Quaternion.Euler(Rand01(key, k) * 10f - 5f, 0f, Rand01(key, k + 9) * 6f - 3f), new Vector3(0.4f, 0.5f, 0.004f), skin.ddPapel, false);
                }
            }
        }

        // ---- Things along the walls ----

        /// <summary>A candle: a white wax pillar with a small glowing flame.</summary>
        static void Candle(Transform parent, Vector3 p, float height, float width, Skin skin)
        {
            Prop("Candle", parent, PrimitiveType.Cube, p + Vector3.up * (height / 2f), Quaternion.Euler(0f, 45f, 0f), new Vector3(width * 0.85f, height, width * 0.85f), skin.ddWax, false);
            Prop("CandleFlame", parent, PrimitiveType.Cube, p + Vector3.up * (height + width * 0.45f), Quaternion.Euler(0f, 45f, 45f), new Vector3(width * 0.45f, width * 0.45f, width * 0.45f), skin.ddFlame, false);
        }

        /// <summary>A sugar skull: white icing, eye sockets and a forehead flower in the dimension's colour.</summary>
        static void SugarSkull(Transform parent, Vector3 p, Quaternion face, float s, Skin skin)
        {
            Prop("SugarSkull", parent, LabBallLow, p, face, new Vector3(0.17f, 0.16f, 0.18f) * s, skin.ddBone);
            Prop("SugarJaw", parent, PrimitiveType.Cube, p + face * new Vector3(0f, -0.07f, 0.04f) * s, face, new Vector3(0.1f, 0.05f, 0.08f) * s, skin.ddBone);
            foreach (float x in new[] { -1f, 1f })
                Prop("SugarEye", parent, PrimitiveType.Cube, p + face * new Vector3(x * 0.04f, 0.0f, 0.078f) * s, face * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.042f, 0.042f, 0.02f) * s, skin.ddColor, false);
            Prop("SugarFlower", parent, PrimitiveType.Cube, p + face * new Vector3(0f, 0.062f, 0.07f) * s, face * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.035f, 0.035f, 0.02f) * s, skin.ddColor, false);
        }

        /// <summary>
        /// An ofrenda: a three-tier altar (white lace, a cloth in the dimension's colour), under an
        /// arch of marigolds; old photographs, sugar skulls, pan de muerto, pots of marigolds and candles.
        /// </summary>
        static void Ofrenda(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, int key, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var face = Quaternion.LookRotation(outN);
            Prop("AltarBase", parent, PrimitiveType.Cube, foot + outN * 0.33f + Vector3.up * 0.18f, Quaternion.identity, Long(1.5f, 0.36f, 0.66f), skin.ddCloth);
            Prop("AltarMid", parent, PrimitiveType.Cube, foot + outN * 0.22f + Vector3.up * 0.5f, Quaternion.identity, Long(1.2f, 0.3f, 0.44f), skin.ddColor);
            Prop("AltarTop", parent, PrimitiveType.Cube, foot + outN * 0.12f + Vector3.up * 0.79f, Quaternion.identity, Long(0.9f, 0.28f, 0.24f), skin.ddCloth);
            // The arch of marigolds over it.
            for (int k = 0; k <= 6; k++)
            {
                float ang = k / 6f * Mathf.PI;
                var ap = foot + outN * 0.42f + along * (Mathf.Cos(ang) * 0.78f) + Vector3.up * (0.4f + Mathf.Sin(ang) * 1.25f);
                Prop("ArchMarigold", parent, LabBallLow, ap, Quaternion.Euler(0f, k * 40f, 0f), Vector3.one * 0.27f, skin.ddMarigold);
            }
            // Photographs on the top tier.
            foreach (float s in new[] { -0.22f, 0.2f })
                Prop("Photo", parent, PrimitiveType.Cube, foot + outN * 0.1f + along * s + Vector3.up * 1.06f, Quaternion.LookRotation(-outN) * Quaternion.Euler(-8f, 0f, 0f), new Vector3(0.18f, 0.24f, 0.02f), skin.ddPhoto);
            // Sugar skulls and pan de muerto on the middle tier.
            for (int k = 0; k < 3; k++)
                SugarSkull(parent, foot + outN * 0.34f + along * ((k - 1) * 0.34f) + Vector3.up * 0.73f, face, 1f, skin);
            var bread = foot + outN * 0.5f + along * 0.5f + Vector3.up * 0.42f;
            Prop("PanDeMuerto", parent, LabBallLow, bread, Quaternion.identity, new Vector3(0.24f, 0.13f, 0.24f), skin.ddBread);
            Prop("PanBones", parent, PrimitiveType.Cube, bread + Vector3.up * 0.06f, Quaternion.Euler(0f, 45f, 0f), new Vector3(0.2f, 0.03f, 0.04f), skin.ddBread);
            Prop("PanBones", parent, PrimitiveType.Cube, bread + Vector3.up * 0.06f, Quaternion.Euler(0f, -45f, 0f), new Vector3(0.2f, 0.03f, 0.04f), skin.ddBread);
            // Pots of marigolds at the ends, candles along the front.
            foreach (float s in new[] { -0.62f, 0.62f })
            {
                var pp = foot + outN * 0.42f + along * s + Vector3.up * 0.36f;
                Prop("Vase", parent, LabCyl, pp + Vector3.up * 0.1f, Quaternion.identity, new Vector3(0.14f, 0.1f, 0.14f), skin.ddClay);
                Prop("VaseMarigolds", parent, LabBallLow, pp + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0.26f, 0.22f, 0.26f), skin.ddMarigold);
            }
            for (int k = 0; k < 3; k++)
                Candle(parent, foot + outN * 0.6f + along * ((k - 1f) * 0.36f) + Vector3.up * 0.36f, 0.12f + 0.08f * Rand01(key, 20 + k), 0.06f, skin);
        }

        /// <summary>A little family mausoleum, painted in the dimension's colour: white pilasters, a cornice and pediment, a cross on top, an iron-gated door, candles in front.</summary>
        static void Mausoleum(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            const float depth = 0.6f;
            Prop("TombBody", parent, PrimitiveType.Cube, foot + outN * (depth / 2f) + Vector3.up * 1.0f, Quaternion.identity, Long(1.6f, 2.0f, depth), skin.ddColor);
            Prop("TombStep", parent, PrimitiveType.Cube, foot + outN * (depth / 2f + 0.04f) + Vector3.up * 0.06f, Quaternion.identity, Long(1.75f, 0.12f, depth + 0.08f), skin.ddStone);
            foreach (float s in new[] { -1f, 1f })
                Prop("Pilaster", parent, PrimitiveType.Cube, foot + outN * (depth / 2f + 0.02f) + along * (s * 0.76f) + Vector3.up * 1.0f, Quaternion.identity, Long(0.14f, 2.0f, depth + 0.04f), skin.ddBone);
            Prop("Cornice", parent, PrimitiveType.Cube, foot + outN * (depth / 2f + 0.02f) + Vector3.up * 2.06f, Quaternion.identity, Long(1.76f, 0.12f, depth + 0.08f), skin.ddBone);
            foreach (float s in new[] { -1f, 1f })
                Prop("Pediment", parent, PrimitiveType.Cube, foot + outN * (depth / 2f + 0.02f) + along * (s * 0.42f) + Vector3.up * 2.32f, Quaternion.AngleAxis(-s * 24f, outN), Long(0.96f, 0.1f, depth + 0.04f), skin.ddBone);
            var cross = foot + outN * (depth / 2f) + Vector3.up * 2.75f;
            Prop("TombCross", parent, PrimitiveType.Cube, cross, Quaternion.identity, Long(0.06f, 0.5f, 0.06f), skin.ddBone);
            Prop("TombCross", parent, PrimitiveType.Cube, cross + Vector3.up * 0.08f, Quaternion.identity, Long(0.3f, 0.06f, 0.06f), skin.ddBone);
            // The door: a dark opening behind iron bars, a stone plaque above.
            var door = foot + outN * (depth + 0.006f) + Vector3.up * 0.8f;
            Prop("TombDoor", parent, PrimitiveType.Cube, door, Quaternion.identity, Long(0.68f, 1.3f, 0.01f), skin.ddDark, false);
            for (int k = -2; k <= 2; k++)
                Prop("TombBar", parent, PrimitiveType.Cube, door + outN * 0.015f + along * (k * 0.13f), Quaternion.identity, Long(0.025f, 1.3f, 0.025f), skin.ddIron, false);
            Prop("TombPlaque", parent, PrimitiveType.Cube, foot + outN * (depth + 0.01f) + Vector3.up * 1.68f, Quaternion.identity, Long(0.6f, 0.22f, 0.02f), skin.ddStone, false);
            foreach (float s in new[] { -0.55f, 0.55f })
                Candle(parent, foot + outN * (depth + 0.12f) + along * s, 0.22f, 0.07f, skin);
        }

        /// <summary>A grave: a rounded headstone against the wall, a mound in front heaped with marigolds, a sugar skull and candles.</summary>
        static void Grave(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, int key, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var stone = foot + outN * 0.1f;
            Prop("Headstone", parent, PrimitiveType.Cube, stone + Vector3.up * 0.4f, Quaternion.identity, Long(0.6f, 0.8f, 0.12f), skin.ddStone);
            Prop("HeadstoneTop", parent, LabCyl, stone + Vector3.up * 0.8f, Quaternion.FromToRotation(Vector3.up, outN), new Vector3(0.6f, 0.06f, 0.6f), skin.ddStone);
            Prop("HeadstoneBand", parent, PrimitiveType.Cube, stone + outN * 0.062f + Vector3.up * 0.55f, Quaternion.identity, Long(0.4f, 0.06f, 0.005f), skin.ddColor, false);
            Prop("Mound", parent, LabBallLow, foot + outN * 0.48f + Vector3.up * 0.04f, Quaternion.identity, Long(0.7f, 0.22f, 0.66f), skin.ddEarth);
            for (int k = 0; k < 3; k++)
                Prop("GraveMarigolds", parent, LabBallLow, foot + outN * (0.32f + k * 0.14f) + along * ((k - 1) * 0.18f) + Vector3.up * 0.14f, Quaternion.Euler(0f, k * 70f, 0f), new Vector3(0.24f, 0.16f, 0.24f), skin.ddMarigold);
            SugarSkull(parent, foot + outN * 0.3f + along * 0.18f + Vector3.up * 0.2f, Quaternion.LookRotation(outN), 0.9f, skin);
            Candle(parent, foot + outN * 0.18f + along * 0.42f, 0.16f + 0.08f * Rand01(key, 5), 0.06f, skin);
        }

        /// <summary>A wrought-iron cross on a stone base, hung with a wreath of marigolds, candles at its foot.</summary>
        static void IronCross(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            var b = foot + outN * 0.3f;
            Prop("CrossBase", parent, PrimitiveType.Cube, b + Vector3.up * 0.15f, Quaternion.LookRotation(outN), new Vector3(0.5f, 0.3f, 0.36f), skin.ddStone);
            Prop("IronCross", parent, PrimitiveType.Cube, b + Vector3.up * 1.0f, Quaternion.LookRotation(outN), new Vector3(0.07f, 1.4f, 0.07f), skin.ddIron);
            Prop("IronCross", parent, PrimitiveType.Cube, b + Vector3.up * 1.3f, Quaternion.LookRotation(outN), new Vector3(0.6f, 0.07f, 0.07f), skin.ddIron);
            Prop("Wreath", parent, Torus, b + outN * 0.06f + Vector3.up * 1.22f, Quaternion.FromToRotation(Vector3.up, outN), Vector3.one * 0.2f, skin.ddMarigold);
            Candle(parent, b + outN * 0.22f + along * 0.3f, 0.14f + 0.1f * Rand01(key, 7), 0.06f, skin);
        }

        /// <summary>A cluster of candles of all heights at the foot of the wall, with pots of marigolds.</summary>
        static void CandleCluster(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            for (int k = 0; k < 4; k++)
            {
                var p = foot + outN * (0.15f + Rand01(key, 30 + k) * 0.45f) + along * ((Rand01(key, 40 + k) - 0.5f) * 1.2f);
                Candle(parent, p, 0.1f + Rand01(key, 50 + k) * 0.35f, 0.06f + Rand01(key, 60 + k) * 0.04f, skin);
            }
            foreach (float s in new[] { -0.7f, 0.7f })
            {
                var p = foot + outN * 0.22f + along * s;
                Prop("Pot", parent, LabCyl, p + Vector3.up * 0.13f, Quaternion.identity, new Vector3(0.26f, 0.13f, 0.26f), skin.ddClay);
                Prop("PotMarigolds", parent, LabBallLow, p + Vector3.up * 0.36f, Quaternion.identity, new Vector3(0.4f, 0.3f, 0.4f), skin.ddMarigold);
            }
        }

        /// <summary>A simple wooden cross painted in the dimension's colour, with a name board and pots of flowers.</summary>
        static void WoodCross(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, int key, Skin skin)
        {
            var b = foot + outN * 0.25f;
            var face = Quaternion.LookRotation(outN);
            Prop("WoodCross", parent, PrimitiveType.Cube, b + Vector3.up * 0.75f, face, new Vector3(0.1f, 1.5f, 0.06f), skin.ddColor);
            Prop("WoodCross", parent, PrimitiveType.Cube, b + Vector3.up * 1.15f, face, new Vector3(0.62f, 0.1f, 0.06f), skin.ddColor);
            Prop("NameBoard", parent, PrimitiveType.Cube, b + outN * 0.04f + Vector3.up * 0.8f, face, new Vector3(0.36f, 0.16f, 0.02f), skin.ddCloth);
            FlowerPots(parent, foot + along * 0.05f, outN, along, key, skin);
        }

        /// <summary>A niche in the wall: a white arch round a dark recess, a big sugar skull inside, candles on its sill.</summary>
        static void SkullNiche(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var b = foot + Vector3.up * 1.45f;
            Prop("NicheBack", parent, PrimitiveType.Cube, b + outN * 0.01f, Quaternion.identity, Long(0.7f, 0.8f, 0.02f), skin.ddDark, false);
            foreach (float s in new[] { -1f, 1f })
                Prop("NicheSide", parent, PrimitiveType.Cube, b + outN * 0.08f + along * (s * 0.38f), Quaternion.identity, Long(0.08f, 0.86f, 0.16f), skin.ddBone);
            Prop("NicheTop", parent, PrimitiveType.Cube, b + outN * 0.08f + Vector3.up * 0.46f, Quaternion.identity, Long(0.9f, 0.12f, 0.18f), skin.ddBone);
            Prop("NicheCrest", parent, PrimitiveType.Cube, b + outN * 0.08f + Vector3.up * 0.58f, Quaternion.AngleAxis(45f, outN), Long(0.16f, 0.16f, 0.1f), skin.ddColor);
            Prop("NicheSill", parent, PrimitiveType.Cube, b + outN * 0.12f - Vector3.up * 0.44f, Quaternion.identity, Long(0.84f, 0.08f, 0.24f), skin.ddBone);
            SugarSkull(parent, b + outN * 0.15f - Vector3.up * 0.1f, Quaternion.LookRotation(outN), 2.2f, skin);
            foreach (float s in new[] { -0.26f, 0.26f })
                Candle(parent, b + outN * 0.16f + along * s - Vector3.up * 0.4f, 0.14f, 0.05f, skin);
        }

        /// <summary>Clay pots of leafy plants in flower (the flowers in the dimension's colour).</summary>
        static void FlowerPots(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            int count = 2 + key / 12 % 2;
            for (int k = 0; k < count; k++)
            {
                var p = foot + outN * 0.3f + along * ((k - (count - 1) / 2f) * 0.5f);
                float s = 0.85f + Rand01(key, 70 + k) * 0.3f;
                Prop("Pot", parent, LabCyl, p + Vector3.up * (0.18f * s), Quaternion.identity, new Vector3(0.3f, 0.18f, 0.3f) * s, skin.ddClay);
                Prop("Bush", parent, LabBallLow, p + Vector3.up * (0.5f * s), Quaternion.Euler(0f, k * 60f, 0f), new Vector3(0.48f, 0.42f, 0.48f) * s, skin.ddLeaf);
                for (int f = 0; f < 2; f++)
                {
                    var fo = Quaternion.Euler(0f, f * 180f + k * 40f, 0f) * new Vector3(0.17f, 0f, 0f);
                    Prop("Flowers", parent, LabBallLow, p + fo * s + Vector3.up * (0.6f * s), Quaternion.identity, new Vector3(0.18f, 0.14f, 0.18f) * s, skin.ddColor);
                }
            }
        }

        /// <summary>
        /// The graveyard's outer wall on one stretch: whitewashed adobe over a stone footing. Most
        /// stretches carry something: rows of burial niches (stone plaques with flowers and candles
        /// before them), a wrought-iron gate under a painted name board, a great skull with a
        /// marigold garland swagged across the wall, or just the garland.
        /// </summary>
        static void MuertosExterior(Transform parent, MazeLayout maze, Vector3 center, Vector3 foot, Vector3 outN, Vector3 along, bool alongX,
            int key, Skin skin, float c, float h, float t)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            const float face = 0.12f;
            var (start, end) = FacingSpan(maze, center, outN, alongX, c, t, face, 0.3f);
            float len = end - start;
            var mid = foot + along * ((start + end) / 2f);
            var plaster = new ClayKit.BoxStyle { round = 0.02f, wobble = 0f, freq = 1f, spacing = 1.5f, uvTile = new Vector2(3f, 3f), topV = -1f };
            ClayPiece("DdOuterWall", parent, mid + outN * (face / 2f) + Vector3.up * (h / 2f), Long(len, h, face), plaster, skin.ddWall, true);
            Prop("Footing", parent, PrimitiveType.Cube, mid + outN * (face + 0.06f) + Vector3.up * 0.2f, Quaternion.identity, Long(Mathf.Max(0f, len - 0.04f), 0.4f, 0.12f), skin.ddStone);

            var w = mid + outN * face;
            void Garland()
            {
                for (int k = 0; k <= 8; k++)
                {
                    float u = k / 8f;
                    var gp = w + outN * 0.08f + along * ((u - 0.5f) * Mathf.Min(len, 2.6f)) + Vector3.up * (2.6f - 0.45f * Mathf.Sin(u * Mathf.PI));
                    Prop("Garland", parent, LabBallLow, gp, Quaternion.Euler(0f, k * 47f, 0f), Vector3.one * 0.17f, skin.ddMarigold);
                }
            }
            switch (key % 5)
            {
                case 0: case 1: // rows of burial niches
                {
                    for (int r = 0; r < 2; r++)
                    for (int q = 0; q < 3; q++)
                    {
                        var np = w + along * ((q - 1) * 0.72f) + Vector3.up * (1.0f + r * 0.85f);
                        Prop("Nicho", parent, PrimitiveType.Cube, np + outN * 0.02f, Quaternion.identity, Long(0.6f, 0.68f, 0.04f), skin.ddStone);
                        Prop("NichoLedge", parent, PrimitiveType.Cube, np + outN * 0.07f - Vector3.up * 0.37f, Quaternion.identity, Long(0.62f, 0.05f, 0.12f), skin.ddStone);
                        int pick = Hash(key + r * 3 + q) % 3;
                        if (pick == 0) Prop("NichoMarigolds", parent, LabBallLow, np + outN * 0.1f - Vector3.up * 0.28f, Quaternion.identity, new Vector3(0.2f, 0.16f, 0.12f), skin.ddMarigold);
                        else if (pick == 1) Candle(parent, np + outN * 0.09f - Vector3.up * 0.345f, 0.12f, 0.05f, skin);
                        else Prop("NichoFlower", parent, LabBallLow, np + outN * 0.1f - Vector3.up * 0.28f, Quaternion.identity, new Vector3(0.16f, 0.14f, 0.1f), skin.ddColor);
                    }
                    break;
                }
                case 2: // a wrought-iron gate under a painted name board
                {
                    Prop("GateDark", parent, PrimitiveType.Cube, w + outN * 0.01f + Vector3.up * 1.2f, Quaternion.identity, Long(1.6f, 2.4f, 0.01f), skin.ddDark, false);
                    for (int k = -5; k <= 5; k++)
                        Prop("GateBar", parent, PrimitiveType.Cube, w + outN * 0.21f + along * (k * 0.14f) + Vector3.up * 1.1f, Quaternion.identity, Long(0.03f, 2.2f, 0.03f), skin.ddIron);
                    foreach (float y in new[] { 0.3f, 1.2f, 2.15f })
                        Prop("GateRail", parent, PrimitiveType.Cube, w + outN * 0.21f + Vector3.up * y, Quaternion.identity, Long(1.56f, 0.05f, 0.04f), skin.ddIron);
                    Prop("NameBoard", parent, PrimitiveType.Cube, w + outN * 0.05f + Vector3.up * 2.6f, Quaternion.identity, Long(1.5f, 0.36f, 0.06f), skin.ddColor);
                    Prop("NameTrim", parent, PrimitiveType.Cube, w + outN * 0.04f + Vector3.up * 2.6f, Quaternion.identity, Long(1.6f, 0.44f, 0.04f), skin.ddBone);
                    break;
                }
                case 3: // a great skull painted on the wall, under a garland
                {
                    var sp = w + outN * 0.05f + Vector3.up * 1.5f;
                    SugarSkull(parent, sp, Quaternion.LookRotation(outN), 4.2f, skin);
                    Garland();
                    break;
                }
                default: Garland(); break;
            }
        }
    }
}
