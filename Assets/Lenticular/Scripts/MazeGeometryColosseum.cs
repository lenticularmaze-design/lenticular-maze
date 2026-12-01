using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    // ---------------- Colosseum (a Roman amphitheatre) ----------------
    public static partial class MazeGeometry
    {
        /// <summary>
        /// Colosseum: the maze stands on the arena sand in the middle of a Roman amphitheatre on a
        /// sunny afternoon. The maze walls are travertine blocks with a marble coping, a marble
        /// column (flying a pennant in the dimension's colour) wherever walls meet, and along them
        /// banners and painted shields in the dimension's colour, weapon racks, braziers, torches,
        /// amphorae and inscribed tablets. All round, the stands rise in an ellipse: a marble podium
        /// wall hung with banners, tier on tier of seats packed with cheering fans (see AddCrowd),
        /// walkways with painted bands and dark vomitoria, a high arcaded back wall, an awning
        /// striped in the dimension's colour, the emperor's box under its canopy, and a great gate
        /// at each end of the arena.
        /// </summary>
        public static void BuildColosseum(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.arenaWall, skin.arenaSand, wallHeight, wallThickness, skin.pit, PanelPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("Colosseum").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;

            // The arena sand runs on under everything (same world-placed texture as the maze floor: no seam).
            WorldUVSlab("ArenaSand", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.arenaSand, 3f);
            FarGround(decor, maze, skin.arenaSand, 3f);

            // Marble columns where three or more walls meet (and at the outer corners), each flying a pennant.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                int degree = 0;
                if (vx > 0 && HEdge(maze, vx - 1, vy)) degree++;
                if (vx < n && HEdge(maze, vx, vy)) degree++;
                if (vy > 0 && VEdge(maze, vx, vy - 1)) degree++;
                if (vy < n && VEdge(maze, vx, vy)) degree++;
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n) && degree >= 2;
                if (degree < 3 && !corner) continue;
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                int key = Hash(vx * 977 + vy * 131 + 4111);
                Prop("ColumnBase", decor, PrimitiveType.Cube, p + Vector3.up * 0.12f, Quaternion.identity, new Vector3(0.62f, 0.24f, 0.62f), skin.arenaMarble);
                Prop("Column", decor, PrimitiveType.Cylinder, p + Vector3.up * ((h + 0.45f) / 2f + 0.12f), Quaternion.identity, new Vector3(0.44f, (h + 0.45f) / 2f, 0.44f), skin.arenaMarble);
                Prop("ColumnCapital", decor, PrimitiveType.Cube, p + Vector3.up * (h + 0.66f), Quaternion.identity, new Vector3(0.62f, 0.18f, 0.62f), skin.arenaMarble);
                Prop("ColumnRing", decor, PrimitiveType.Cylinder, p + Vector3.up * (h + 0.5f), Quaternion.identity, new Vector3(0.47f, 0.04f, 0.47f), skin.arenaBronze, false);
                // A pennant on a short bronze pole.
                var yaw = Quaternion.Euler(0f, Rand01(key, 1) * 360f, 0f);
                Prop("PennantPole", decor, PrimitiveType.Cylinder, p + Vector3.up * (h + 1.25f), Quaternion.identity, new Vector3(0.05f, 0.5f, 0.05f), skin.arenaBronze);
                Prop("Pennant", decor, PrimitiveType.Cube, p + Vector3.up * (h + 1.5f) + yaw * new Vector3(0.3f, 0f, 0f), yaw, new Vector3(0.56f, 0.32f, 0.02f), skin.arenaBanner, false);
                Prop("PennantTip", decor, PrimitiveType.Sphere, p + Vector3.up * (h + 1.78f), Quaternion.identity, Vector3.one * 0.09f, skin.arenaBronze);
            }

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                var mid = center + Vector3.down * (h / 2f);

                // A marble coping along the top and a plinth along the foot. (Walls along Z sit a hair
                // higher, so where two meet at a corner one is cleanly on top: no flicker.)
                float lift = alongX ? 0f : 0.012f;
                Prop("Coping", decor, PrimitiveType.Cube, mid + Vector3.up * (h + 0.07f + lift), Quaternion.identity, Long(c, 0.14f, t + 0.14f), skin.arenaMarble);
                Prop("Plinth", decor, PrimitiveType.Cube, mid + Vector3.up * (0.13f + lift), Quaternion.identity, Long(c, 0.26f, t + 0.1f), skin.arenaMarble);

                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 9203);
                    var outN = normal * side;
                    var foot = mid + outN * (t / 2f);
                    float a = (Rand01(key, 1) - 0.5f) * 0.8f;
                    var spot = foot + along * a;
                    switch (key % 12)
                    {
                        case 0:
                        case 1: WallBanner(decor, spot, outN, along, alongX, h, skin); break;
                        case 2: ShieldDisplay(decor, spot, outN, along, alongX, skin); break;
                        case 3: WeaponRack(decor, spot, outN, along, alongX, key, skin); break;
                        case 4: Brazier(decor, spot + outN * 0.55f, 1f, skin); break;
                        case 5: Amphorae(decor, spot, outN, along, key, skin); break;
                        case 6: Torch(decor, spot, outN, along, alongX, skin); break;
                        case 7: Scutum(decor, spot, outN, along, alongX, skin); break;
                        case 8: Tablet(decor, spot, outN, along, alongX, key, skin); break;
                        default: break;
                    }
                }
                index++;
            }
            // (The stands, crowd and awning are the same in every dimension: see AddArena.)
        }

        /// <summary>A banner in the dimension's colour hanging down the wall from a bronze rod, with a gold wreath and fringe.</summary>
        static void WallBanner(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, float h, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var face = foot + outN * 0.035f;
            Prop("BannerRod", parent, PrimitiveType.Cylinder, face + outN * 0.02f + Vector3.up * (h - 0.12f), Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.05f, 0.55f, 0.05f), skin.arenaBronze);
            Prop("Banner", parent, PrimitiveType.Cube, face + Vector3.up * (h - 0.95f), Quaternion.identity, Long(0.9f, 1.6f, 0.025f), skin.arenaBanner, false);
            Prop("BannerFringe", parent, PrimitiveType.Cube, face + outN * 0.005f + Vector3.up * (h - 1.77f), Quaternion.identity, Long(0.9f, 0.06f, 0.03f), skin.arenaBronze, false);
            Prop("BannerWreath", parent, Torus, face + outN * 0.025f + Vector3.up * (h - 0.85f), Quaternion.FromToRotation(Vector3.up, outN), Vector3.one * 0.24f, skin.arenaBronze, false);
            Prop("BannerStripe", parent, PrimitiveType.Cube, face + outN * 0.008f + Vector3.up * (h - 1.5f), Quaternion.identity, Long(0.9f, 0.05f, 0.03f), skin.arenaBronze, false);
        }

        /// <summary>Two round shields painted in the dimension's colour, bronze rims and bosses, over a pair of crossed spears.</summary>
        static void ShieldDisplay(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            var face = Quaternion.FromToRotation(Vector3.up, outN);
            // Crossed spears behind.
            foreach (float s in new[] { -1f, 1f })
            {
                var dir = (Vector3.up + along * (s * 0.75f)).normalized;
                var mid = foot + outN * 0.06f + Vector3.up * 1.75f;
                Prop("Spear", parent, PrimitiveType.Cylinder, mid, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(0.04f, 1.05f, 0.04f), skin.arenaWood);
                Prop("SpearTip", parent, Cone, mid + dir * 1.02f, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(0.06f, 0.22f, 0.06f), skin.arenaIron);
            }
            foreach (float s in new[] { -0.42f, 0.42f })
            {
                var p = foot + along * s + outN * 0.1f + Vector3.up * 1.7f;
                Prop("Shield", parent, PrimitiveType.Cylinder, p, face, new Vector3(0.66f, 0.025f, 0.66f), skin.arenaPaint);
                Prop("ShieldRim", parent, Torus, p + outN * 0.02f, face, Vector3.one * 0.32f, skin.arenaBronze, false);
                Prop("ShieldBoss", parent, PrimitiveType.Sphere, p + outN * 0.03f, Quaternion.identity, Vector3.one * 0.16f, skin.arenaBronze);
            }
        }

        /// <summary>A wooden rack against the wall with spears and swords standing in it.</summary>
        static void WeaponRack(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, int key, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var b = foot + outN * 0.28f;
            foreach (float s in new[] { -0.65f, 0.65f })
                Prop("RackPost", parent, PrimitiveType.Cube, b + along * s + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0.08f, 1.3f, 0.08f), skin.arenaWood);
            foreach (float y in new[] { 0.35f, 1.15f })
                Prop("RackRail", parent, PrimitiveType.Cube, b + Vector3.up * y, Quaternion.identity, Long(1.4f, 0.07f, 0.07f), skin.arenaWood);
            for (int k = 0; k < 5; k++)
            {
                var p = b + along * ((k - 2f) * 0.26f) - outN * 0.06f;
                var lean = Quaternion.AngleAxis(alongX ? 6f : -6f, alongX ? along : along) * Quaternion.identity;
                if (k % 2 == 0) // a spear
                {
                    // The shaft leans about its middle, so the head sits on the leaning shaft's top (sunk 2 cm, no seam).
                    var shaftMid = p + Vector3.up * 1.0f;
                    Prop("RackSpear", parent, PrimitiveType.Cylinder, shaftMid, lean, new Vector3(0.035f, 1.0f, 0.035f), skin.arenaWood);
                    Prop("RackSpearTip", parent, Cone, shaftMid + lean * Vector3.up * 0.98f, lean, new Vector3(0.05f, 0.2f, 0.05f), skin.arenaIron);
                }
                else // a gladius, point down
                {
                    Prop("RackBlade", parent, PrimitiveType.Cube, p + Vector3.up * 0.55f, lean, new Vector3(0.06f, 0.65f, 0.015f), skin.arenaIron);
                    Prop("RackGuard", parent, PrimitiveType.Cube, p + Vector3.up * 0.9f, lean, Long(0.16f, 0.04f, 0.06f), skin.arenaBronze);
                    Prop("RackGrip", parent, PrimitiveType.Cylinder, p + Vector3.up * 1.0f, lean, new Vector3(0.035f, 0.07f, 0.035f), skin.arenaWood);
                    Prop("RackPommel", parent, PrimitiveType.Sphere, p + Vector3.up * 1.09f, Quaternion.identity, Vector3.one * 0.06f, skin.arenaBronze);
                }
            }
        }

        /// <summary>A bronze brazier on three legs, a bed of coals and a flame.</summary>
        static void Brazier(Transform parent, Vector3 p, float size, Skin skin)
        {
            for (int k = 0; k < 3; k++)
            {
                var dir = Quaternion.Euler(0f, k * 120f, 0f) * Vector3.forward;
                Prop("BrazierLeg", parent, PrimitiveType.Cylinder, p + dir * (0.17f * size) + Vector3.up * (0.42f * size), Quaternion.AngleAxis(-12f, Vector3.Cross(Vector3.up, dir)),
                    new Vector3(0.045f, 0.43f, 0.045f) * size, skin.arenaBronze);
            }
            Prop("BrazierBowl", parent, PrimitiveType.Sphere, p + Vector3.up * (0.86f * size), Quaternion.identity, new Vector3(0.62f, 0.28f, 0.62f) * size, skin.arenaBronze);
            Prop("BrazierRim", parent, Torus, p + Vector3.up * (0.94f * size), Quaternion.identity, Vector3.one * (0.31f * size), skin.arenaBronze, false);
            Prop("Coals", parent, PrimitiveType.Sphere, p + Vector3.up * (0.95f * size), Quaternion.identity, new Vector3(0.48f, 0.1f, 0.48f) * size, skin.arenaDark, false);
            // A big fire in the middle and two smaller tongues of flame beside it.
            Fire(parent, p + Vector3.up * (0.9f * size), 0.42f * size, 0.95f * size, skin);
            Fire(parent, p + Vector3.up * (0.9f * size) + new Vector3(0.12f, 0f, 0.07f) * size, 0.24f * size, 0.6f * size, skin);
            Fire(parent, p + Vector3.up * (0.9f * size) + new Vector3(-0.1f, 0f, -0.09f) * size, 0.22f * size, 0.55f * size, skin);
        }

        /// <summary>Two or three terracotta amphorae standing against the wall.</summary>
        static void Amphorae(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            int count = 2 + key / 12 % 2;
            for (int k = 0; k < count; k++)
            {
                var p = foot + outN * 0.3f + along * ((k - (count - 1) / 2f) * 0.42f + (Rand01(key, 10 + k) - 0.5f) * 0.1f);
                float s = 0.85f + Rand01(key, 20 + k) * 0.3f;
                Prop("Amphora", parent, ClayKit.Ball, p + Vector3.up * (0.42f * s), Quaternion.identity, new Vector3(0.36f, 0.62f, 0.36f) * s, skin.arenaClay);
                Prop("AmphoraNeck", parent, PrimitiveType.Cylinder, p + Vector3.up * (0.8f * s), Quaternion.identity, new Vector3(0.12f, 0.1f, 0.12f) * s, skin.arenaClay);
                Prop("AmphoraLip", parent, PrimitiveType.Cylinder, p + Vector3.up * (0.9f * s), Quaternion.identity, new Vector3(0.16f, 0.02f, 0.16f) * s, skin.arenaClay);
                foreach (float hs in new[] { -1f, 1f })
                    Prop("AmphoraHandle", parent, Torus, p + along * (hs * 0.09f * s) + Vector3.up * (0.76f * s), Quaternion.AngleAxis(90f, outN), new Vector3(0.06f, 0.06f, 0.06f) * s, skin.arenaClay);
            }
        }

        /// <summary>A flaming torch in a bronze bracket on the wall.</summary>
        static void Torch(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var b = foot + Vector3.up * 2.0f;
            Prop("TorchPlate", parent, PrimitiveType.Cube, b + outN * 0.02f, Quaternion.identity, Long(0.16f, 0.3f, 0.03f), skin.arenaBronze);
            Prop("TorchArm", parent, PrimitiveType.Cube, b + outN * 0.12f, Quaternion.identity, new Vector3(0.05f, 0.05f, 0.05f) + outN.Abs() * 0.15f, skin.arenaBronze);
            var lean = Quaternion.AngleAxis(alongX ? (outN.z > 0 ? 18f : -18f) : (outN.x > 0 ? -18f : 18f), alongX ? Vector3.right : Vector3.forward);
            var tp = b + outN * 0.22f + Vector3.up * 0.1f;
            Prop("TorchStick", parent, PrimitiveType.Cylinder, tp, lean, new Vector3(0.06f, 0.28f, 0.06f), skin.arenaWood);
            var top = tp + lean * Vector3.up * 0.3f;
            Prop("TorchHead", parent, PrimitiveType.Cylinder, top, lean, new Vector3(0.1f, 0.06f, 0.1f), skin.arenaDark);
            Fire(parent, top, 0.2f, 0.5f, skin);
        }

        /// <summary>A big curved legionary shield (in the dimension's colour, bronze boss and trim) leaning on the wall, a crested helmet beside it.</summary>
        static void Scutum(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            var tilt = Quaternion.AngleAxis(alongX ? (outN.z > 0 ? -12f : 12f) : (outN.x > 0 ? 12f : -12f), alongX ? Vector3.right : Vector3.forward);
            var b = foot + outN * 0.2f + Vector3.up * 0.58f;
            var face = Quaternion.LookRotation(outN);
            // Three panels, the side ones turned in a little: the curve of a scutum.
            Prop("Scutum", parent, PrimitiveType.Cube, b, tilt * face, new Vector3(0.36f, 1.1f, 0.05f), skin.arenaPaint);
            foreach (float s in new[] { -1f, 1f })
                Prop("ScutumSide", parent, PrimitiveType.Cube, b + tilt * (along * (s * 0.27f) - outN * 0.04f), tilt * face * Quaternion.Euler(0f, s * 24f, 0f), new Vector3(0.2f, 1.1f, 0.05f), skin.arenaPaint);
            Prop("ScutumBoss", parent, PrimitiveType.Sphere, b + tilt * (outN * 0.04f), Quaternion.identity, new Vector3(0.18f, 0.18f, 0.18f), skin.arenaBronze);
            foreach (float y in new[] { -0.53f, 0.53f })
                Prop("ScutumTrim", parent, PrimitiveType.Cube, b + tilt * (Vector3.up * y + outN * 0.01f), tilt * face, new Vector3(0.38f, 0.05f, 0.06f), skin.arenaBronze, false);
            Prop("ScutumBar", parent, PrimitiveType.Cube, b + tilt * (outN * 0.03f), tilt * face, new Vector3(0.05f, 1.0f, 0.03f), skin.arenaBronze, false);
            // A crested helmet on the sand beside it.
            var hp = foot + outN * 0.45f + along * 0.7f;
            Prop("Helmet", parent, PrimitiveType.Sphere, hp + Vector3.up * 0.16f, Quaternion.identity, new Vector3(0.3f, 0.28f, 0.32f), skin.arenaBronze);
            Prop("HelmetBrim", parent, PrimitiveType.Cylinder, hp + Vector3.up * 0.06f, Quaternion.identity, new Vector3(0.42f, 0.015f, 0.44f), skin.arenaBronze);
            Prop("HelmetCrest", parent, PrimitiveType.Cube, hp + Vector3.up * 0.33f, Quaternion.LookRotation(along), new Vector3(0.05f, 0.12f, 0.34f), skin.arenaPaint);
        }

        /// <summary>A marble tablet on the wall carved with a line of lettering.</summary>
        static void Tablet(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, int key, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var b = foot + Vector3.up * 1.85f;
            Prop("Tablet", parent, PrimitiveType.Cube, b + outN * 0.025f, Quaternion.identity, Long(1.1f, 0.55f, 0.05f), skin.arenaMarble);
            Prop("TabletFrame", parent, PrimitiveType.Cube, b + outN * 0.04f, Quaternion.identity, Long(1.0f, 0.45f, 0.03f), skin.arenaPaint, false);
            Prop("TabletFace", parent, PrimitiveType.Cube, b + outN * 0.05f, Quaternion.identity, Long(0.92f, 0.37f, 0.03f), skin.arenaMarble, false);
            // "SPQR"-style letters: short dark strokes in a row.
            int letters = 4 + key / 12 % 3;
            for (int k = 0; k < letters; k++)
            {
                var p = b + outN * 0.066f + along * ((k - (letters - 1) / 2f) * 0.16f);
                Prop("Letter", parent, PrimitiveType.Cube, p, Quaternion.identity, Long(0.03f, 0.2f, 0.005f), skin.arenaDark, false);
                if ((key >> k) % 2 == 0)
                    Prop("Letter", parent, PrimitiveType.Cube, p + along * 0.04f + Vector3.up * 0.07f, Quaternion.identity, Long(0.08f, 0.03f, 0.005f), skin.arenaDark, false);
            }
        }

        /// <summary>
        /// A fire: a wide orange flame with a smaller, hotter core inside it, standing on p (its base),
        /// w wide and h tall. The flame shader sways and flickers them, each in its own time.
        /// </summary>
        static void Fire(Transform parent, Vector3 p, float w, float h, Skin skin)
        {
            Prop("Flame", parent, FlameMesh, p, Quaternion.identity, new Vector3(w, h, w), skin.arenaFire, false);
            Prop("FlameCore", parent, FlameMesh, p + Vector3.up * (h * 0.02f), Quaternion.Euler(0f, 40f, 0f), new Vector3(w * 0.55f, h * 0.62f, w * 0.55f), skin.arenaFireCore, false);
        }

        // A teardrop (round at the base, drawn up to a point; radius 0.5 at its widest, 1 tall), built once.
        // UV.y runs from the base (0) to the tip (1), for the flame shader.
        static Mesh s_flameMesh;
        static Mesh FlameMesh
        {
            get
            {
                if (s_flameMesh != null) return s_flameMesh;
                const int sides = 10, rings = 12;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                float Radius(float y) => y < 0.22f ? 0.5f * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(1f - y / 0.22f, 2f))) : 0.5f * Mathf.Pow(Mathf.Max(0f, 1f - (y - 0.22f) / 0.78f), 1.4f); // (clamped: a hair below 0 at the tip would be NaN)
                for (int r = 0; r <= rings; r++)
                {
                    float y = r / (float)rings;
                    float rad = Radius(y);
                    float slope = (Radius(Mathf.Min(1f, y + 0.02f)) - Radius(Mathf.Max(0f, y - 0.02f))) / 0.04f;
                    for (int s = 0; s <= sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                        v.Add(d * rad + Vector3.up * y);
                        n.Add((d - Vector3.up * slope).normalized);
                        uv.Add(new Vector2(s / (float)sides, y));
                    }
                }
                for (int r = 0; r < rings; r++)
                for (int s = 0; s < sides; s++)
                {
                    int a = r * (sides + 1) + s, b = a + sides + 1;
                    t.Add(a); t.Add(b); t.Add(a + 1);
                    t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
                s_flameMesh = new Mesh { name = "Flame" };
                s_flameMesh.SetVertices(v); s_flameMesh.SetNormals(n); s_flameMesh.SetUVs(0, uv); s_flameMesh.SetTriangles(t, 0);
                s_flameMesh.RecalculateBounds();
                return s_flameMesh;
            }
        }

        static Vector3 Abs(this Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        // ---------------- The amphitheatre ----------------

        /// <summary>The ellipse of stands round the arena, worked out from the maze's size.</summary>
        struct Arena
        {
            public float a, b;                 // the arena's half-lengths (x, z) at the foot of the podium
            public int segs;                   // pieces round the ellipse (a multiple of 8)
            public float[] d, y, tread, riser; // per tier: how far out from the podium face it starts, its top, depth and step up
            public float backD, topY;          // the arcaded back wall, and its top
            public float Step => Mathf.PI * 2f / segs;
        }

        const float PodiumH = 4.2f, PodiumD = 1.2f;
        const int Tiers = 15;
        static bool WalkwayTier(int k) => k == 5 || k == 10;  // a wide walkway (no seats)
        static bool BalteusTier(int k) => k == 6 || k == 11;  // the tall wall at the back of a walkway, with doorways

        static Arena ArenaFor(MazeLayout maze)
        {
            float half = maze.HalfExtent;
            var ar = new Arena
            {
                a = half * 1.6f + 4.5f, b = half * 1.34f + 4.5f,
                d = new float[Tiers], y = new float[Tiers], tread = new float[Tiers], riser = new float[Tiers],
            };
            float d = PodiumD, top = PodiumH;
            for (int k = 0; k < Tiers; k++)
            {
                ar.riser[k] = BalteusTier(k) ? 1.8f : 0.62f;
                ar.tread[k] = WalkwayTier(k) ? 2.0f : 1.0f;
                top += ar.riser[k];
                ar.d[k] = d;
                ar.y[k] = top;
                d += ar.tread[k];
            }
            ar.backD = d;
            ar.topY = top + 5.5f;
            float mid = (ar.a + ar.b) / 2f + d / 2f;
            ar.segs = Mathf.Clamp(Mathf.RoundToInt(2f * Mathf.PI * mid / 2.4f / 8f) * 8, 72, 192);
            return ar;
        }

        /// <summary>The point at angle th round the ellipse, d metres out from the podium face, at height y.</summary>
        static Vector3 Ell(in Arena ar, float th, float d, float y = 0f) => new Vector3((ar.a + d) * Mathf.Cos(th), y, (ar.b + d) * Mathf.Sin(th));

        /// <summary>Piece j of the ring at distance d: the middle of its chord, the way along it, outward (away from the arena) and its length.</summary>
        static void Seg(in Arena ar, int j, float d, out Vector3 mid, out Vector3 along, out Vector3 outward, out float chord)
        {
            float step = ar.Step;
            var p0 = Ell(ar, j * step, d);
            var p1 = Ell(ar, (j + 1) * step, d);
            mid = (p0 + p1) / 2f;
            chord = Vector3.Distance(p0, p1);
            along = (p1 - p0) / chord;
            outward = Vector3.Cross(Vector3.up, along);
        }

        /// <summary>
        /// A box filling piece j of the ring from d0 to d1 out and y0 to y1 up. (Odd pieces are a hair
        /// taller, so where neighbours overlap at the inner edge one top is cleanly above the other.)
        /// </summary>
        static void RingBox(string name, Transform parent, in Arena ar, int j, float d0, float d1, float y0, float y1, Material mat,
            bool shadows = true, float fraction = 1f)
        {
            Seg(ar, j, (d0 + d1) / 2f, out var mid, out _, out var outward, out float chord);
            y1 += (j % 2) * 0.012f;
            mid.y = (y0 + y1) / 2f;
            Prop(name, parent, PrimitiveType.Cube, mid, Quaternion.LookRotation(outward), new Vector3(chord * fraction, y1 - y0, d1 - d0), mat, shadows);
        }

        static bool GateSeg(in Arena ar, int j) { int s = ar.segs; return j == s - 1 || j == 0 || j == s / 2 - 1 || j == s / 2; }
        static bool BoxSeg(in Arena ar, int j) { int q = ar.segs / 4; return j >= q - 2 && j <= q + 1; }
        static bool AisleSeg(in Arena ar, int j) => j % 8 == 4 && !BoxSeg(ar, j);

        static void BuildColosseumStands(Transform parent, MazeLayout maze, Skin skin)
        {
            var ar = ArenaFor(maze);
            int S = ar.segs;
            float step = ar.Step, last = ar.y[Tiers - 1];
            float outerD = ar.backD + 0.7f;

            for (int j = 0; j < S; j++)
            {
                bool gate = GateSeg(ar, j), box = BoxSeg(ar, j), aisle = AisleSeg(ar, j);

                // ---- The podium: the marble wall round the arena, with a painted band and a cornice ----
                if (!gate)
                {
                    RingBox("Podium", parent, ar, j, 0f, PodiumD, -0.1f, PodiumH, skin.arenaMarble);
                    RingBox("PodiumBase", parent, ar, j, -0.08f, 0.2f, -0.1f, 0.4f, skin.arenaStone);
                    RingBox("PodiumBand", parent, ar, j, -0.03f, 0.1f, PodiumH - 0.75f, PodiumH - 0.5f, skin.arenaPaint, false);
                }
                else
                {
                    // A great gate: a dark passage under a marble lintel, closed by bronze-bound bars.
                    RingBox("GatePassage", parent, ar, j, 0.3f, PodiumD, -0.1f, 3.25f, skin.arenaDark, false);
                    RingBox("GateLintel", parent, ar, j, 0f, PodiumD, 3.2f, PodiumH, skin.arenaMarble);
                    RingBox("GateTrim", parent, ar, j, -0.06f, 0.04f, 3.1f, 3.3f, skin.arenaBronze, false);
                    Seg(ar, j, 0.18f, out var gm, out var ga, out var go, out float gc);
                    for (int b = 0; b < 6; b++)
                        Prop("GateBar", parent, PrimitiveType.Cylinder, gm + ga * ((b - 2.5f) / 6f * gc) + Vector3.up * 1.6f, Quaternion.identity, new Vector3(0.07f, 1.6f, 0.07f), skin.arenaIron);
                    foreach (float y in new[] { 0.7f, 2.2f })
                        Prop("GateRail", parent, PrimitiveType.Cube, gm + Vector3.up * y, Quaternion.LookRotation(go), new Vector3(gc, 0.09f, 0.07f), skin.arenaBronze);
                }
                RingBox("PodiumCornice", parent, ar, j, -0.18f, 0.35f, PodiumH - 0.18f, PodiumH + 0.04f, skin.arenaMarble);
                if (!box) RingBox("PodiumParapet", parent, ar, j, 0f, 0.28f, PodiumH + 0.04f, PodiumH + 0.95f, skin.arenaMarble);

                // Banners down the podium face, and painted shields between them.
                if (!gate && !box)
                {
                    Seg(ar, j, 0f, out var m, out var al, out var ou, out _);
                    var rot = Quaternion.LookRotation(ou);
                    if (j % 3 == 1)
                    {
                        Prop("PodiumBannerRod", parent, PrimitiveType.Cylinder, m - ou * 0.1f + Vector3.up * (PodiumH - 0.3f), Quaternion.FromToRotation(Vector3.up, al), new Vector3(0.06f, 0.75f, 0.06f), skin.arenaBronze);
                        Prop("PodiumBanner", parent, PrimitiveType.Cube, m - ou * 0.07f + Vector3.up * (PodiumH - 1.6f), rot, new Vector3(1.3f, 2.5f, 0.03f), skin.arenaBanner, false);
                        Prop("PodiumBannerFringe", parent, PrimitiveType.Cube, m - ou * 0.08f + Vector3.up * (PodiumH - 2.86f), rot, new Vector3(1.3f, 0.08f, 0.035f), skin.arenaBronze, false);
                        Prop("PodiumBannerWreath", parent, Torus, m - ou * 0.1f + Vector3.up * (PodiumH - 1.35f), Quaternion.FromToRotation(Vector3.up, -ou), Vector3.one * 0.3f, skin.arenaBronze, false);
                    }
                    else if (j % 3 == 2)
                    {
                        var sp = m - ou * 0.04f + Vector3.up * 1.9f;
                        var face = Quaternion.FromToRotation(Vector3.up, -ou);
                        Prop("PodiumShield", parent, PrimitiveType.Cylinder, sp, face, new Vector3(0.8f, 0.03f, 0.8f), skin.arenaPaint);
                        Prop("PodiumShieldRim", parent, Torus, sp - ou * 0.03f, face, Vector3.one * 0.39f, skin.arenaBronze, false);
                        Prop("PodiumShieldBoss", parent, PrimitiveType.Sphere, sp - ou * 0.04f, Quaternion.identity, Vector3.one * 0.2f, skin.arenaBronze);
                    }
                }

                // ---- The seating: tier on tier of stone benches ----
                for (int k = 0; k < Tiers; k++)
                {
                    float d0 = ar.d[k], d1 = d0 + ar.tread[k], top = ar.y[k], foot = top - ar.riser[k];
                    bool walk = WalkwayTier(k), balteus = BalteusTier(k);
                    var mat = k < 5 ? skin.arenaMarble : skin.arenaSeat; // (the front rows, for senators, are marble)
                    if (aisle && !walk) mat = skin.arenaStone;
                    RingBox("Tier", parent, ar, j, d0, d1, foot - 0.8f, top, mat);
                    if (aisle && !walk && !balteus) // a stair up the aisle: a half step on each riser
                        RingBox("Step", parent, ar, j, d0 - 0.5f, d0, foot, foot + ar.riser[k] / 2f, skin.arenaStone, true, 0.45f);
                    if (balteus)
                    {
                        RingBox("BalteusBand", parent, ar, j, d0 - 0.03f, d0 + 0.05f, top - 0.42f, top - 0.2f, skin.arenaPaint, false);
                        if (aisle) // a vomitorium: a doorway out onto the walkway
                        {
                            RingBox("Vomitorium", parent, ar, j, d0 - 0.02f, d0 + 0.3f, foot, foot + 1.35f, skin.arenaDark, false, 0.42f);
                            RingBox("VomitoriumLintel", parent, ar, j, d0 - 0.06f, d0 + 0.05f, foot + 1.35f, foot + 1.5f, skin.arenaMarble, true, 0.56f);
                        }
                    }
                }

                // ---- The back wall: arches between pilasters, a painted band and a cornice ----
                RingBox("BackWall", parent, ar, j, ar.backD, ar.backD + 1.4f, last - 1.5f, ar.topY, skin.arenaSeat);
                RingBox("Arch", parent, ar, j, ar.backD - 0.03f, ar.backD + 0.4f, last + 0.4f, last + 3.2f, skin.arenaDark, false, 0.5f);
                RingBox("ArchHead", parent, ar, j, ar.backD - 0.08f, ar.backD + 0.05f, last + 3.2f, last + 3.45f, skin.arenaMarble, true, 0.62f);
                RingBox("BackBand", parent, ar, j, ar.backD - 0.03f, ar.backD + 0.05f, ar.topY - 1.0f, ar.topY - 0.7f, skin.arenaPaint, false);
                RingBox("BackCornice", parent, ar, j, ar.backD - 0.3f, ar.backD + 1.6f, ar.topY - 0.35f, ar.topY + 0.05f, skin.arenaMarble);
                Prop("Pilaster", parent, PrimitiveType.Cylinder, Ell(ar, j * step, ar.backD - 0.18f, last + 2.2f), Quaternion.identity, new Vector3(0.4f, 2.2f, 0.4f), skin.arenaMarble);

                // Masts for the awning, and the ropes from them down to its inner edge.
                if (j % 2 == 0)
                {
                    var mastFoot = Ell(ar, j * step, outerD, ar.topY);
                    Prop("Mast", parent, PrimitiveType.Cylinder, mastFoot + Vector3.up * 2.6f, Quaternion.identity, new Vector3(0.24f, 2.6f, 0.24f), skin.arenaWood);
                    Prop("MastTop", parent, PrimitiveType.Sphere, mastFoot + Vector3.up * 5.25f, Quaternion.identity, Vector3.one * 0.32f, skin.arenaBronze);
                }
                var r0 = VelariumInner(ar, j * step);
                var r1 = VelariumInner(ar, (j + 1) * step);
                Rope(parent, r0, r1, 0.06f, skin.arenaWood);
                if (j % 4 == 0) Rope(parent, Ell(ar, j * step, outerD, ar.topY + 5.1f), r0, 0.04f, skin.arenaWood);

                // ---- The emperor's box: a marble balcony out over the arena, under a canopy ----
                if (box)
                {
                    RingBox("BoxFloor", parent, ar, j, -1.7f, 2.2f, PodiumH - 0.1f, PodiumH + 0.68f, skin.arenaMarble);
                    RingBox("BoxRail", parent, ar, j, -1.7f, -1.45f, PodiumH + 0.68f, PodiumH + 1.55f, skin.arenaMarble);
                    RingBox("BoxRailBand", parent, ar, j, -1.74f, -1.6f, PodiumH + 0.95f, PodiumH + 1.18f, skin.arenaPaint, false);
                    RingBox("BoxCanopy", parent, ar, j, -2.0f, 2.5f, PodiumH + 4.1f, PodiumH + 4.35f, skin.arenaBanner);
                    RingBox("BoxCanopyTrim", parent, ar, j, -2.06f, -1.92f, PodiumH + 3.85f, PodiumH + 4.4f, skin.arenaBronze, false);
                    RingBox("BoxBackDrape", parent, ar, j, 2.2f, 2.45f, PodiumH + 0.68f, PodiumH + 4.1f, skin.arenaBanner, false);
                }
            }

            // The emperor's box: columns, a gilded throne, and a great banner hanging below it.
            int q = S / 4;
            foreach (int jb in new[] { q - 2, q, q + 2 })
            {
                var cp = Ell(ar, jb * step, -1.56f, PodiumH + 0.68f);
                Prop("BoxColumn", parent, PrimitiveType.Cylinder, cp + Vector3.up * 1.6f, Quaternion.identity, new Vector3(0.3f, 1.6f, 0.3f), skin.arenaMarble);
                Prop("BoxCapital", parent, PrimitiveType.Cube, cp + Vector3.up * 3.3f, Quaternion.identity, new Vector3(0.44f, 0.18f, 0.44f), skin.arenaBronze);
            }
            {
                Seg(ar, q, 0.9f, out var tm, out _, out var tout, out _);
                var tp = Ell(ar, q * step, 0.9f, PodiumH + 0.68f);
                var faceIn = Quaternion.LookRotation(-tout);
                Prop("Throne", parent, PrimitiveType.Cube, tp + Vector3.up * 0.25f, faceIn, new Vector3(0.8f, 0.5f, 0.7f), skin.arenaBronze);
                Prop("ThroneBack", parent, PrimitiveType.Cube, tp + Vector3.up * 0.85f + tout * 0.32f, faceIn, new Vector3(0.8f, 1.2f, 0.12f), skin.arenaBronze);
                Prop("ThroneCushion", parent, PrimitiveType.Cube, tp + Vector3.up * 0.53f, faceIn, new Vector3(0.7f, 0.08f, 0.6f), skin.arenaBanner);
                var bp = Ell(ar, q * step, -1.76f, PodiumH - 1.5f);
                Prop("BoxBanner", parent, PrimitiveType.Cube, bp, faceIn, new Vector3(2.4f, 2.8f, 0.03f), skin.arenaBanner, false);
                Prop("BoxBannerWreath", parent, Torus, bp - tout * 0.03f + Vector3.up * 0.3f, Quaternion.FromToRotation(Vector3.up, -tout), Vector3.one * 0.5f, skin.arenaBronze, false);
                Prop("BoxBannerFringe", parent, PrimitiveType.Cube, bp - tout * 0.01f + Vector3.down * 1.42f, faceIn, new Vector3(2.4f, 0.1f, 0.04f), skin.arenaBronze, false);
            }

            // Braziers either side of each gate, out on the sand.
            foreach (float th in new[] { 0f, Mathf.PI })
                foreach (float s in new[] { -1f, 1f })
                    Brazier(parent, Ell(ar, th + s * step * 1.6f, -0.9f), 1.5f, skin);
        }

        /// <summary>Where the awning's inner edge (over the upper seats) is, at angle th.</summary>
        static Vector3 VelariumInner(in Arena ar, float th) => Ell(ar, th, ar.backD - 15f, ar.topY - 1.2f);

        static void Rope(Transform parent, Vector3 a, Vector3 b, float width, Material mat)
        {
            var dir = b - a;
            Prop("Rope", parent, PrimitiveType.Cylinder, (a + b) / 2f, Quaternion.FromToRotation(Vector3.up, dir), new Vector3(width, dir.magnitude / 2f, width), mat, false);
        }

        // ---------------- The crowd and the awning (moving or shared, so built after the batch) ----------------

        /// <summary>
        /// The amphitheatre's meshes, built once per maze build and shared by every dimension (the
        /// mazes differ, but the stands, crowd and awning don't; only the dimension-coloured parts
        /// swap material).
        /// </summary>
        sealed class CrowdCache
        {
            public float half;
            public Mesh[] groups;
            public Vector3[] pivots;
            public float[] angles;
            public Mesh velarium;
            public List<(Mesh mesh, Material mat, bool shadows)> stands;
            public Skin standsSkin; // the dimension the stands were built with (to swap its colours for another's)
            public readonly List<Mesh> owned = new List<Mesh>(); // freed when a maze of another size needs new ones
        }

        static CrowdCache s_crowd;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetArenaCache()
        {
            s_crowd = null;
            s_flameMesh = null;
        }

        const int CrowdSectors = 24, CrowdSets = 3, MaxFans = 5200;

        /// <summary>
        /// Colosseum: the stands round the arena, the cheering crowd in them and the striped awning
        /// over them. The fans are split into groups (sectors round the ellipse, three interleaved
        /// sets in each) that <see cref="CrowdCheer"/> bounces up and down, so the stands jump and cheer
        /// and now and then send a wave round. All of it is made once and shared by every dimension;
        /// each dimension's banners, bands, flags and stripes take its own colour from the materials.
        /// They depend only on the maze's size, so they're kept between rebuilds (switching skins or
        /// starting a new maze of the same size costs almost nothing).
        /// </summary>
        public static void AddArena(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            if (s_crowd == null || !Mathf.Approximately(s_crowd.half, maze.HalfExtent) || s_crowd.standsSkin == null || s_crowd.standsSkin.arenaBanner == null)
            {
                if (s_crowd != null)
                    foreach (var m in s_crowd.owned) if (m != null) Object.Destroy(m);
                s_crowd = BuildCrowd(maze);
                // The stands, as combined meshes (one per material), built through a batch of their own.
                var outer = s_batch;
                s_batch = new DecorBatch();
                var temp = new GameObject("StandsBuild").transform;
                temp.SetParent(parent, false);
                BuildColosseumStands(temp, maze, skin);
                EndDecorBatch(temp);
                temp.gameObject.SetActive(false); // (only its meshes are kept)
                s_batch = outer;
                s_crowd.stands = new List<(Mesh, Material, bool)>();
                foreach (Transform child in temp)
                {
                    var r = child.GetComponent<MeshRenderer>();
                    if (r == null) continue;
                    var mesh = child.GetComponent<MeshFilter>().sharedMesh;
                    s_meshes.Remove(mesh); // (kept by the cache instead of freed with the maze)
                    s_crowd.owned.Add(mesh);
                    s_crowd.stands.Add((mesh, r.sharedMaterial, r.shadowCastingMode != ShadowCastingMode.Off));
                }
                Object.Destroy(temp.gameObject);
                s_crowd.standsSkin = skin;
            }

            var stands = new GameObject("Stands") { layer = layer };
            stands.transform.SetParent(parent, false);
            foreach (var (mesh, mat, shadows) in s_crowd.stands)
            {
                // This dimension's own colour for the coloured parts.
                var m = mat == s_crowd.standsSkin.arenaBanner ? skin.arenaBanner : mat == s_crowd.standsSkin.arenaPaint ? skin.arenaPaint : mat;
                var go = new GameObject(mesh.name) { layer = layer };
                go.transform.SetParent(stands.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }

            // The crowd, cheering; its flags in this dimension's colour.
            PlaceFanGroups(parent, s_crowd.groups, s_crowd.pivots, skin.arenaCrowd, skin.arenaBanner, layer);

            var vel = new GameObject("Velarium") { layer = layer };
            vel.transform.SetParent(parent, false);
            vel.AddComponent<MeshFilter>().sharedMesh = s_crowd.velarium;
            vel.AddComponent<MeshRenderer>().sharedMaterials = new[] { skin.arenaBanner, skin.arenaCanvas };
        }

        static CrowdCache BuildCrowd(MazeLayout maze)
        {
            var ar = ArenaFor(maze);
            int S = ar.segs;
            float step = ar.Step;
            int groupCount = CrowdSectors * CrowdSets;

            // Seat spacing: as close as a packed crowd, but never more than MaxFans in all.
            float seatLength = 0f;
            for (int k = 0; k < Tiers; k++)
                if (!WalkwayTier(k))
                {
                    float ra = ar.a + ar.d[k], rb = ar.b + ar.d[k];
                    seatLength += 2f * Mathf.PI * Mathf.Sqrt((ra * ra + rb * rb) / 2f);
                }
            float spacing = Mathf.Max(0.62f, seatLength / MaxFans);

            var fans = new List<FanSpec>();
            var sum = new Vector3[groupCount];
            var count = new int[groupCount];
            var hasFlag = new bool[groupCount];
            for (int k = 0; k < Tiers; k++)
            {
                if (WalkwayTier(k)) continue;
                for (int j = 0; j < S; j++)
                {
                    if (AisleSeg(ar, j) || (BoxSeg(ar, j) && k < 4)) continue;
                    Seg(ar, j, ar.d[k] + 0.42f, out var mid, out var along, out var outward, out float chord);
                    int m = Mathf.Max(1, Mathf.FloorToInt(chord / spacing));
                    for (int f = 0; f < m; f++)
                    {
                        int key = Hash(k * 40961 + j * 613 + f * 7 + 17);
                        if (Rand01(key, 3) < 0.05f) continue; // an empty seat here and there
                        float u = ((f + 0.5f) / m - 0.5f) * chord + (Rand01(key, 1) - 0.5f) * 0.3f * spacing;
                        var p = mid + along * u + outward * ((Rand01(key, 2) - 0.5f) * 0.18f);
                        p.y = ar.y[k];
                        int sector = Mathf.Min(CrowdSectors - 1, (int)((j + 0.5f) / S * CrowdSectors));
                        int g = sector * CrowdSets + key % CrowdSets;
                        bool flag = Rand01(key, 6) < 0.07f || !hasFlag[g];
                        hasFlag[g] |= flag;
                        var rot = Quaternion.LookRotation(-outward) * Quaternion.Euler(0f, (Rand01(key, 4) - 0.5f) * 40f, 0f);
                        // Each Roman: a tunic (some with a toga's skirt in another colour), bare arms, hair or a
                        // veil; and their own way of cheering (a flag, or calm, clapping, a fist, both arms up).
                        float how = Rand01(key, 11);
                        int tunic = key / 7 % 8;
                        bool toga = Rand01(key, 13) < 0.3f;
                        fans.Add(new FanSpec
                        {
                            group = g,
                            shape = key / 5 % 3 + (Rand01(key, 12) < 0.4f ? 3 : 0),
                            cheer = flag ? CheerFlag : how < 0.4f ? CheerCalm : how < 0.6f ? CheerClap : how < 0.8f ? CheerFist : CheerArmsUp,
                            pos = p,
                            rot = rot,
                            scale = 0.86f * (1.0f + Rand01(key, 5) * 0.16f),
                            phase = Rand01(key, 14),
                            variety = Rand01(key, 15),
                            flag = flag,
                            shirt = tunic,
                            sleeve = tunic,
                            legs = toga ? key / 17 % 2 : tunic, // (a white or cream skirt under a coloured top)
                            skin = 8 + key / 11 % 3,
                            hair = 11 + key / 13 % 2,
                            extra = flag ? 13 : tunic,          // the flag's pole; otherwise the colour of a veil, if worn
                        });
                        sum[g] += p;
                        count[g]++;
                    }
                }
            }

            var cache = new CrowdCache { half = maze.HalfExtent, pivots = new Vector3[groupCount], angles = new float[groupCount] };
            for (int g = 0; g < groupCount; g++)
            {
                cache.pivots[g] = count[g] > 0 ? sum[g] / count[g] : Vector3.zero;
                cache.angles[g] = ((g / CrowdSets) + 0.5f) / CrowdSectors * Mathf.PI * 2f;
            }
            // The fans written into one mesh per group, each fan with what the crowd shader needs to move them (see MazeGeometryFans.cs).
            cache.groups = BuildFanGroups(fans, cache.pivots, true);
            foreach (var mesh in cache.groups) cache.owned.Add(mesh);

            cache.velarium = VelariumMesh(ar);
            cache.owned.Add(cache.velarium);
            return cache;
        }

        /// <summary>
        /// The awning: a sloping ring of canvas from the masts on the back wall down over the upper
        /// seats, one strip per piece of the ring, alternately in the dimension's colour (sub-mesh 0)
        /// and plain canvas (sub-mesh 1). Strips are wedges, so they meet edge to edge; both faces are built.
        /// </summary>
        static Mesh VelariumMesh(in Arena ar)
        {
            var v = new List<Vector3>();
            var nrm = new List<Vector3>();
            var tris = new[] { new List<int>(), new List<int>() };
            float step = ar.Step, outerD = ar.backD + 0.7f;
            for (int j = 0; j < ar.segs; j++)
            {
                var o0 = Ell(ar, j * step, outerD, ar.topY + 4.6f);
                var o1 = Ell(ar, (j + 1) * step, outerD, ar.topY + 4.6f);
                var i0 = VelariumInner(ar, j * step);
                var i1 = VelariumInner(ar, (j + 1) * step);
                var up = Vector3.Cross(o1 - o0, i0 - o0).normalized;
                if (up.y < 0f) up = -up;
                var list = tris[j % 2];
                foreach (float s in new[] { 1f, -1f })
                {
                    int b = v.Count;
                    v.Add(o0); v.Add(o1); v.Add(i1); v.Add(i0);
                    for (int k = 0; k < 4; k++) nrm.Add(up * s);
                    // Wind each face toward its own normal.
                    bool flip = Vector3.Dot(Vector3.Cross(o1 - o0, i1 - o0), up * s) < 0f;
                    if (!flip) { list.Add(b); list.Add(b + 1); list.Add(b + 2); list.Add(b); list.Add(b + 2); list.Add(b + 3); }
                    else { list.Add(b); list.Add(b + 2); list.Add(b + 1); list.Add(b); list.Add(b + 3); list.Add(b + 2); }
                }
            }
            var mesh = new Mesh { name = "Velarium", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(v);
            mesh.SetNormals(nrm);
            mesh.subMeshCount = 2;
            mesh.SetTriangles(tris[0], 0);
            mesh.SetTriangles(tris[1], 1);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---- Fans: every part of a fan is coloured from one small swatch texture (the figures themselves are in MazeGeometryFans.cs) ----

        /// <summary>
        /// The crowd's swatch texture: a 4x4 grid of colours that every fan's parts point at.
        /// 0-7 tunics, 8-10 skin tones, 11-12 hair, 13 a wooden flag pole.
        /// </summary>
        public static Texture2D CrowdSwatches()
        {
            Color[] c =
            {
                new Color(0.94f, 0.92f, 0.86f), new Color(0.86f, 0.8f, 0.66f), new Color(0.72f, 0.14f, 0.1f), new Color(0.82f, 0.62f, 0.22f),
                new Color(0.36f, 0.44f, 0.58f), new Color(0.42f, 0.5f, 0.28f), new Color(0.48f, 0.32f, 0.2f), new Color(0.46f, 0.22f, 0.44f),
                new Color(0.95f, 0.78f, 0.64f), new Color(0.78f, 0.56f, 0.4f), new Color(0.48f, 0.32f, 0.22f), new Color(0.12f, 0.09f, 0.07f),
                new Color(0.36f, 0.24f, 0.14f), new Color(0.5f, 0.36f, 0.22f), new Color(0.6f, 0.6f, 0.6f), new Color(0.9f, 0.72f, 0.3f),
            };
            var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { name = "CrowdSwatches", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels(c);
            tex.Apply();
            return tex;
        }

        static Vector2 Swatch(int i) => new Vector2((i % 4 + 0.5f) / 4f, (i / 4 + 0.5f) / 4f);

    }
}
