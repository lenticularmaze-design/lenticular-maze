using UnityEngine;

namespace Lenticular
{
    // ---------------- The Labyrinth (King Minos's maze on Crete, home of the Minotaur) ----------------
    public static partial class MazeGeometry
    {
        /// <summary>
        /// The Labyrinth: the maze Daedalus built under King Minos's palace at Knossos to hold the
        /// Minotaur, at dusk. Plastered stone halls on worn flagstones, a painted dado in the
        /// dimension's colour along the foot of every wall and a Greek-key frieze along the top;
        /// Minoan columns (shafts in the dimension's colour, tapering downward, black cushion
        /// capitals) where walls meet, each crowned with stone horns of consecration. Along the
        /// halls: torches, bull-leaping frescoes, double axes (the labrys the labyrinth is named for),
        /// amphorae, the bones of the Minotaur's victims, Ariadne's red thread, braziers and golden
        /// bull's-head vessels. The outer walls are cyclopean masonry under a parapet of horns, and
        /// outside a paved terrace lies the island itself: the palace, the harbour and its ships,
        /// the town, the sacred bulls, olive groves and mountains (MazeGeometryKnossos.cs).
        /// </summary>
        public static void BuildLabyrinth(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.labWall, skin.labFloor, wallHeight, wallThickness, skin.pit, PanelPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("Labyrinth").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;

            // Dry earth all round (laid by world position), and a paved terrace round the maze.
            WorldUVSlab("Earth", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.labGround, 8f);
            FarGround(decor, maze, skin.labGround, 8f);
            float terrace = half + 5f;
            WorldUVSlab("Terrace", decor, new Vector3(0f, -0.085f, 0f), new Vector3(terrace * 2f, 0.09f, terrace * 2f), skin.labFloor, 3f);

            // Minoan columns where walls meet (and at the outer corners), crowned with horns of consecration.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                if (!HasColumn(maze, vx, vy)) continue;
                MinoanColumn(decor, new Vector3(vx * c - half, 0f, vy * c - half), h + 0.25f, 1f, skin);
                if ((vx + vy) % 2 == 0) // (on every other column, so the wall tops aren't a forest of horns)
                    HornsOfConsecration(decor, new Vector3(vx * c - half, h + 0.45f, vy * c - half), 0.55f, Quaternion.Euler(0f, (vx % 2) * 90f, 0f), skin);
            }

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);    // (textured strips turned, not stretched)
                Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                var mid = center + Vector3.down * (h / 2f);

                // A stone coping along the top (walls along Z a hair higher, so where two meet one is cleanly on top).
                float lift = alongX ? 0f : 0.012f;
                Prop("Coping", decor, PrimitiveType.Cube, mid + Vector3.up * (h + 0.06f + lift), Quaternion.identity, Long(c, 0.12f, t + 0.12f), skin.labStone);

                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 7331);
                    var outN = normal * side;
                    var foot = mid + outN * (t / 2f);
                    // A face looking out of the labyrinth is its outer wall.
                    if (FacesOutside(maze, foot, outN, c))
                    {
                        LabyrinthExterior(decor, maze, center, foot, outN, along, alongX, key, skin, c, h, t);
                        continue;
                    }

                    // The painted dado, a dark line above it, and the Greek-key frieze up high.
                    Prop("Dado", decor, PrimitiveType.Cube, foot + outN * 0.008f + Vector3.up * 0.45f, Quaternion.identity, Long(c - t, 0.9f, 0.016f), skin.labColor, false);
                    Prop("DadoLine", decor, PrimitiveType.Cube, foot + outN * 0.012f + Vector3.up * 0.92f, Quaternion.identity, Long(c - t, 0.05f, 0.02f), skin.labDark, false);
                    Prop("Frieze", decor, PrimitiveType.Cube, foot + outN * 0.01f + Vector3.up * (h - 0.32f), turn, new Vector3(c - t, 0.3f, 0.02f), skin.labMeander, false);

                    float a = (Rand01(key, 1) - 0.5f) * 0.9f;
                    var spot = foot + along * a;
                    switch (key % 11)
                    {
                        case 0: LabTorch(decor, spot, outN, along, alongX, skin); break;
                        case 1: Pithoi(decor, spot, outN, along, key, skin); break;
                        case 2: Fresco(decor, spot, outN, alongX, skin); break;
                        case 3: WallLabrys(decor, spot, outN, along, alongX, skin); break;
                        case 4: Pithoi(decor, spot, outN, along, key, skin); break;
                        case 5: Bones(decor, spot, outN, along, key, skin); break;
                        case 6: AriadneThread(decor, spot, outN, along, key, skin); break;
                        case 7: LabBrazier(decor, spot + outN * 0.55f, 0.85f, skin); break;
                        case 8: BullRhyton(decor, spot, outN, along, alongX, skin); break;
                        default: break;
                    }
                }
                index++;
            }

            BuildLabyrinthOutside(decor, maze, skin);
        }

        // A light cylinder (10 sides, 44 vertices against the built-in one's 88), the same size as
        // Unity's: diameter 1, height 2 (y -1 to 1). The Labyrinth uses hundreds per dimension.
        static Mesh s_labCyl;
        static Mesh LabCyl
        {
            get
            {
                if (s_labCyl != null) return s_labCyl;
                const int sides = 10;
                var v = new System.Collections.Generic.List<Vector3>(); var nm = new System.Collections.Generic.List<Vector3>();
                var uv = new System.Collections.Generic.List<Vector2>(); var tri = new System.Collections.Generic.List<int>();
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    v.Add(d * 0.5f + Vector3.down); nm.Add(d); uv.Add(new Vector2(s / (float)sides, 0f));
                    v.Add(d * 0.5f + Vector3.up); nm.Add(d); uv.Add(new Vector2(s / (float)sides, 1f));
                }
                for (int s = 0; s < sides; s++)
                {
                    int i = s * 2;
                    tri.AddRange(new[] { i, i + 1, i + 3, i, i + 3, i + 2 });
                }
                foreach (float y in new[] { -1f, 1f })
                {
                    int c0 = v.Count;
                    v.Add(new Vector3(0f, y, 0f)); nm.Add(Vector3.up * y); uv.Add(new Vector2(0.5f, 0.5f));
                    for (int s = 0; s < sides; s++)
                    {
                        float a = s / (float)sides * Mathf.PI * 2f;
                        v.Add(new Vector3(Mathf.Cos(a) * 0.5f, y, Mathf.Sin(a) * 0.5f)); nm.Add(Vector3.up * y);
                        uv.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                    }
                    for (int s = 0; s < sides; s++)
                    {
                        int a0 = c0 + 1 + s, a1 = c0 + 1 + (s + 1) % sides;
                        if (y > 0f) tri.AddRange(new[] { c0, a1, a0 }); else tri.AddRange(new[] { c0, a0, a1 });
                    }
                }
                s_labCyl = new Mesh { name = "LabCylinder" };
                s_labCyl.SetVertices(v); s_labCyl.SetNormals(nm); s_labCyl.SetUVs(0, uv); s_labCyl.SetTriangles(tri, 0);
                s_labCyl.RecalculateBounds();
                return s_labCyl;
            }
        }

        // A lighter ball still (54 vertices), diameter 1: for small round things there are thousands of (marigolds, sugar skulls, flowers).
        static Mesh s_labBallLow;
        static Mesh LabBallLow => s_labBallLow != null ? s_labBallLow : (s_labBallLow = MakeLightBall(8, 5, "LabBallLow"));

        // A light ball (88 vertices against the clay ball's 187), diameter 1: jars, skulls, crowns, boulders.
        static Mesh s_labBall;
        static Mesh LabBall => s_labBall != null ? s_labBall : (s_labBall = MakeLightBall(10, 7, "LabBall"));

        static Mesh MakeLightBall(int lon, int lat, string name)
        {
            var v = new System.Collections.Generic.List<Vector3>(); var uv = new System.Collections.Generic.List<Vector2>();
            var tri = new System.Collections.Generic.List<int>();
            for (int y = 0; y <= lat; y++)
            for (int x = 0; x <= lon; x++)
            {
                float th = y / (float)lat * Mathf.PI, ph = x / (float)lon * Mathf.PI * 2f;
                v.Add(new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph)) * 0.5f);
                uv.Add(new Vector2(x / (float)lon, 1f - y / (float)lat));
            }
            for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i = y * (lon + 1) + x, j = i + lon + 1;
                tri.AddRange(new[] { i, i + 1, j + 1, i, j + 1, j });
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// A Minoan column: a black base, a shaft in the dimension's colour that widens toward the
        /// top (the Minoan way, the opposite of a Greek column), a black cushion capital and a square abacus.
        /// </summary>
        static void MinoanColumn(Transform parent, Vector3 p, float height, float scale, Skin skin)
        {
            float s = scale;
            Prop("ColumnBase", parent, LabCyl, p + Vector3.up * (0.07f * s), Quaternion.identity, new Vector3(0.62f, 0.07f, 0.62f) * s, skin.labDark);
            float shaftTop = height - 0.36f * s, shaftBottom = 0.14f * s;
            float sh = shaftTop - shaftBottom;
            Prop("ColumnShaft", parent, LabCyl, p + Vector3.up * (shaftBottom + sh / 2f), Quaternion.identity, new Vector3(0.5f * s, sh / 2f + 0.01f, 0.5f * s), skin.labColor);
            Prop("ColumnNeck", parent, LabCyl, p + Vector3.up * (shaftTop - 0.04f * s), Quaternion.identity, new Vector3(0.58f * s, 0.05f * s, 0.58f * s), skin.labColor);
            Prop("ColumnCapital", parent, LabCyl, p + Vector3.up * (shaftTop + 0.12f * s), Quaternion.identity, new Vector3(0.8f, 0.12f, 0.8f) * s, skin.labDark);
            Prop("ColumnAbacus", parent, PrimitiveType.Cube, p + Vector3.up * (height - 0.08f * s), Quaternion.identity, new Vector3(0.74f, 0.16f, 0.74f) * s, skin.labDark);
        }

        /// <summary>Horns of consecration: a stone block with two horns rising from it, the sacred sign of the bull.</summary>
        static void HornsOfConsecration(Transform parent, Vector3 p, float size, Quaternion rot, Skin skin)
        {
            Prop("HornsBase", parent, PrimitiveType.Cube, p + Vector3.up * (0.12f * size), rot, new Vector3(1.0f, 0.24f, 0.32f) * size, skin.labStone);
            foreach (float s in new[] { -1f, 1f })
            {
                var lean = rot * Quaternion.Euler(0f, 0f, -s * 14f);
                Prop("Horn", parent, LabCyl, p + rot * new Vector3(s * 0.36f * size, 0.5f * size, 0f), lean, new Vector3(0.18f, 0.28f, 0.2f) * size, skin.labStone);
                Prop("HornTip", parent, Cone, p + rot * new Vector3(s * 0.43f * size, 0.76f * size, 0f), lean, new Vector3(0.09f, 0.3f, 0.1f) * size, skin.labStone);
            }
        }

        /// <summary>A flaming torch in a bronze bracket on the wall (light shapes; the fire is the arena's).</summary>
        static void LabTorch(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var b = foot + Vector3.up * 2.0f;
            Prop("TorchPlate", parent, PrimitiveType.Cube, b + outN * 0.02f, Quaternion.identity, Long(0.16f, 0.3f, 0.03f), skin.arenaBronze);
            Prop("TorchArm", parent, PrimitiveType.Cube, b + outN * 0.12f, Quaternion.identity, new Vector3(0.05f, 0.05f, 0.05f) + outN.Abs() * 0.15f, skin.arenaBronze);
            var lean = Quaternion.AngleAxis(alongX ? (outN.z > 0 ? 18f : -18f) : (outN.x > 0 ? -18f : 18f), alongX ? Vector3.right : Vector3.forward);
            var tp = b + outN * 0.22f + Vector3.up * 0.1f;
            Prop("TorchStick", parent, LabCyl, tp, lean, new Vector3(0.06f, 0.28f, 0.06f), skin.arenaWood);
            var top = tp + lean * Vector3.up * 0.3f;
            Prop("TorchHead", parent, LabCyl, top, lean, new Vector3(0.1f, 0.06f, 0.1f), skin.arenaDark);
            Fire(parent, top, 0.2f, 0.5f, skin);
        }

        /// <summary>A bronze brazier on three legs, its fire burning (light shapes).</summary>
        static void LabBrazier(Transform parent, Vector3 p, float size, Skin skin)
        {
            for (int k = 0; k < 3; k++)
            {
                var dir = Quaternion.Euler(0f, k * 120f, 0f) * Vector3.forward;
                Prop("BrazierLeg", parent, PrimitiveType.Cube, p + dir * (0.17f * size) + Vector3.up * (0.42f * size), Quaternion.AngleAxis(-12f, Vector3.Cross(Vector3.up, dir)),
                    new Vector3(0.06f, 0.86f, 0.06f) * size, skin.arenaBronze);
            }
            Prop("BrazierBowl", parent, LabBall, p + Vector3.up * (0.86f * size), Quaternion.identity, new Vector3(0.62f, 0.28f, 0.62f) * size, skin.arenaBronze);
            Prop("Coals", parent, LabCyl, p + Vector3.up * (0.95f * size), Quaternion.identity, new Vector3(0.5f, 0.02f, 0.5f) * size, skin.arenaDark, false);
            Fire(parent, p + Vector3.up * (0.9f * size), 0.42f * size, 0.95f * size, skin);
            Fire(parent, p + Vector3.up * (0.9f * size) + new Vector3(0.12f, 0f, 0.07f) * size, 0.24f * size, 0.6f * size, skin);
        }

        /// <summary>Two or three pithoi (the great storage jars of Knossos) against the wall, a band painted round each.</summary>
        static void Pithoi(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            int count = 2 + key / 12 % 2;
            for (int k = 0; k < count; k++)
            {
                var p = foot + outN * 0.32f + along * ((k - (count - 1) / 2f) * 0.46f + (Rand01(key, 10 + k) - 0.5f) * 0.1f);
                float s = 0.8f + Rand01(key, 20 + k) * 0.4f;
                Prop("Pithos", parent, LabBall, p + Vector3.up * (0.42f * s), Quaternion.Euler(0f, k * 70f, 0f), new Vector3(0.4f, 0.8f, 0.4f) * s, skin.arenaClay);
                Prop("PithosBand", parent, LabCyl, p + Vector3.up * (0.56f * s), Quaternion.identity, new Vector3(0.37f, 0.03f, 0.37f) * s, skin.labDark, false);
                Prop("PithosLip", parent, LabCyl, p + Vector3.up * (0.83f * s), Quaternion.identity, new Vector3(0.2f, 0.04f, 0.2f) * s, skin.arenaClay);
            }
        }

        /// <summary>A bull-leaping fresco on the wall in a dark painted frame.</summary>
        static void Fresco(Transform parent, Vector3 foot, Vector3 outN, bool alongX, Skin skin)
        {
            var turn = Quaternion.LookRotation(-outN); // (faces out of the wall, the picture the right way round)
            var b = foot + Vector3.up * 1.7f;
            Prop("FrescoFrame", parent, PrimitiveType.Cube, b + outN * 0.012f, turn, new Vector3(1.42f, 0.78f, 0.02f), skin.labDark, false);
            Prop("Fresco", parent, PrimitiveType.Cube, b + outN * 0.024f, turn, new Vector3(1.3f, 0.66f, 0.01f), skin.labFresco, false);
        }

        /// <summary>
        /// A labrys (the double axe) hung on the wall: the very war axe the Minotaur carries
        /// (Tools/Blender/minotaur_study.py, build_axe), a little bigger as it's seen from further off. A long
        /// haft with a leather-wrapped grip, two iron bands and an iron pommel; an iron socket with a steel spike
        /// on top; and the two dark iron crescent blades, bright steel along their edges, an etched band inside.
        /// It hangs on two pegs, the blades along the wall, their face toward the corridor.
        /// </summary>
        static void WallLabrys(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            const float k = 1.2f;                                  // (his axe's size, a fifth bigger)
            var head = foot + outN * 0.06f + Vector3.up * 1.95f;   // the middle of the blades, where the haft runs through the socket (its spike tip under the frieze, at 2.36 m)
            Vector3 Up(float z) => head + Vector3.up * (z * k);   // (a point up the haft: z as in his axe, from the blades' middle)
            void Rod(string name, float z0, float z1, float radius, Material m, bool shadows = true) =>
                Prop(name, parent, LabCyl, Up((z0 + z1) / 2f), Quaternion.identity, new Vector3(radius * 2f * k, (z1 - z0) / 2f * k, radius * 2f * k), m, shadows);
            Rod("LabrysHaft", -0.98f, 0.16f, 0.026f, skin.arenaWood);
            Rod("LabrysGrip", -0.80f, -0.36f, 0.031f, skin.labLeather, false);
            foreach (float z in new[] { -0.34f, -0.18f }) Rod("LabrysBand", z - 0.008f, z + 0.008f, 0.033f, skin.labIron, false);
            Prop("LabrysPommel", parent, LabBall, Up(-1.0f), Quaternion.identity, new Vector3(0.08f, 0.09f, 0.08f) * k, skin.labIron, false);
            Rod("LabrysSocket", -0.12f, 0.12f, 0.045f, skin.labIron);
            Prop("LabrysSpike", parent, Cone, Up(0.11f), Quaternion.identity, new Vector3(0.05f, 0.23f, 0.05f) * k, skin.labSteel, false);   // (the cone stands on its base: from the socket's top up)
            // Two pegs it hangs on, under the socket and by the foot of the grip.
            foreach (float z in new[] { -0.2f, -0.86f })
                Prop("LabrysPeg", parent, LabCyl, foot + outN * 0.03f + Vector3.up * (1.95f + z * k), Quaternion.FromToRotation(Vector3.up, outN), new Vector3(0.035f, 0.035f, 0.035f), skin.labIron, false);
            // The head is laid out with the haft along its Z and the blades along X, facing +Y:
            // stand it up the haft, blades along the wall, its face toward the corridor.
            var rot = Quaternion.LookRotation(Vector3.up, outN);
            Prop("LabrysBlades", parent, RunnerLibrary.WarAxeBlades, head, rot, Vector3.one * k, skin.labIron, false);
            Prop("LabrysEdge", parent, RunnerLibrary.WarAxeEdge, head, rot, Vector3.one * k, skin.labSteel, false);
            Prop("LabrysEtch", parent, RunnerLibrary.WarAxeEtch, head, rot, Vector3.one * k, skin.labSteel, false);
        }

        /// <summary>The bones of one of the Minotaur's victims, scattered by the wall: a skull, a jaw and long bones.</summary>
        static void Bones(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            var p = foot + outN * 0.42f;
            var face = Quaternion.LookRotation(Quaternion.Euler(0f, Rand01(key, 3) * 120f - 60f, 0f) * outN);
            Prop("Skull", parent, LabBall, p + Vector3.up * 0.11f, face, new Vector3(0.2f, 0.18f, 0.24f), skin.labBone);
            Prop("Jaw", parent, PrimitiveType.Cube, p + face * new Vector3(0f, 0.04f, 0.08f), face, new Vector3(0.13f, 0.04f, 0.1f), skin.labBone);
            foreach (float s in new[] { -1f, 1f })
                Prop("EyeSocket", parent, LabBall, p + face * new Vector3(s * 0.045f, 0.13f, 0.11f), Quaternion.identity, Vector3.one * 0.05f, skin.labDark, false);
            for (int k = 0; k < 4; k++)
            {
                float yaw = Rand01(key, 10 + k) * 180f;
                var bp = p + along * ((k - 1.5f) * 0.22f) + outN * (Rand01(key, 20 + k) * 0.3f - 0.1f) + Vector3.up * 0.03f;
                Prop("Bone", parent, LabCyl, bp, Quaternion.Euler(90f, yaw, 0f), new Vector3(0.05f, 0.22f, 0.05f), skin.labBone);
            }
        }

        /// <summary>Ariadne's thread: a ball of red yarn on the floor, its thread running along the foot of the wall.</summary>
        static void AriadneThread(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            var p = foot + outN * 0.35f;
            Prop("ThreadBall", parent, LabBall, p + Vector3.up * 0.1f, Quaternion.Euler(0f, key % 360, 30f), Vector3.one * 0.2f, skin.labThread);
            float dir = (key / 11) % 2 == 0 ? 1f : -1f;
            Prop("Thread", parent, PrimitiveType.Cube, p + along * (dir * 0.75f) + Vector3.up * 0.012f - outN * 0.1f, Quaternion.LookRotation(along), new Vector3(0.015f, 0.015f, 1.4f), skin.labThread, false);
        }

        /// <summary>A golden bull's-head vessel (a rhyton) on a stone ledge on the wall.</summary>
        static void BullRhyton(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var b = foot + Vector3.up * 1.3f;
            Prop("Ledge", parent, PrimitiveType.Cube, b + outN * 0.17f, Quaternion.identity, Long(0.6f, 0.08f, 0.34f), skin.labStone);
            var hp = b + outN * 0.2f + Vector3.up * 0.2f;
            var face = Quaternion.LookRotation(outN);
            Prop("RhytonHead", parent, LabBall, hp, face, new Vector3(0.24f, 0.26f, 0.3f), skin.labGold);
            Prop("RhytonMuzzle", parent, LabBall, hp + outN * 0.13f + Vector3.down * 0.06f, face, new Vector3(0.16f, 0.13f, 0.14f), skin.labGold);
            foreach (float s in new[] { -1f, 1f })
                Prop("RhytonHorn", parent, Cone, hp + along * (s * 0.12f) + Vector3.up * 0.08f, Quaternion.FromToRotation(Vector3.up, (along * s + Vector3.up * 0.8f).normalized), new Vector3(0.04f, 0.2f, 0.04f), skin.labGold);
        }

        /// <summary>
        /// The labyrinth's outer wall on one stretch: cyclopean masonry (huge fitted boulders) over a
        /// stepped plinth, a Greek-key band under a parapet crowned with horns of consecration. Most
        /// stretches carry something: a great bronze-studded double door (sealed), a carved bull's
        /// head, a painted labrys in the dimension's colour, a torch, or a weathered stele.
        /// </summary>
        static void LabyrinthExterior(Transform parent, MazeLayout maze, Vector3 center, Vector3 foot, Vector3 outN, Vector3 along, bool alongX,
            int key, Skin skin, float c, float h, float t)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            const float face = 0.12f;
            var (start, end) = FacingSpan(maze, center, outN, alongX, c, t, face, 0.3f);
            float len = end - start;
            var mid = foot + along * ((start + end) / 2f);
            float inset = Mathf.Max(0f, len - 0.1f);

            // The cyclopean facing (flat, so cached and shared; 4 m texture repeats divide 24 m).
            var stone = new ClayKit.BoxStyle { round = 0.03f, wobble = 0f, freq = 1f, spacing = 1.5f, uvTile = new Vector2(4f, 4f), topV = -1f };
            ClayPiece("Cyclopean", parent, mid + outN * (face / 2f) + Vector3.up * (h / 2f), Long(len, h, face), stone, skin.labOuter, true);
            // A stepped plinth, the key band under a parapet, and horns of consecration along the top.
            Prop("Plinth", parent, PrimitiveType.Cube, mid + outN * (face + 0.1f) + Vector3.up * 0.18f, Quaternion.identity, Long(inset, 0.36f, 0.2f), skin.labStone);
            Prop("PlinthStep", parent, PrimitiveType.Cube, mid + outN * (face + 0.05f) + Vector3.up * 0.48f, Quaternion.identity, Long(inset, 0.24f, 0.1f), skin.labStone);
            Prop("KeyBand", parent, PrimitiveType.Cube, mid + outN * (face + 0.012f) + Vector3.up * (h - 0.48f), turn, new Vector3(inset, 0.26f, 0.02f), skin.labMeander, false);
            Prop("Parapet", parent, PrimitiveType.Cube, mid + outN * (face / 2f + 0.03f) + Vector3.up * (h - 0.12f), Quaternion.identity, Long(len, 0.24f, face + 0.18f), skin.labStone);
            int horns = Mathf.Max(1, Mathf.RoundToInt(len / 2f));
            for (int k = 0; k < horns; k++)
                HornsOfConsecration(parent, mid + along * ((k + 0.5f) / horns * len - len / 2f) + outN * (face / 2f) + Vector3.up * h, 0.42f, alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f), skin);

            float shift = ((key / 7) % 3 - 1) * 0.25f * Mathf.Clamp01((len - 1.6f) / 1f);
            var w = mid + along * shift + outN * face;
            switch (key % 7)
            {
                case 0: // a great sealed double door of dark wood, studded with bronze, under a stone lintel
                {
                    Prop("DoorLintel", parent, PrimitiveType.Cube, w + outN * 0.08f + Vector3.up * 2.2f, Quaternion.identity, Long(1.6f, 0.22f, 0.18f), skin.labStone);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Prop("DoorPost", parent, PrimitiveType.Cube, w + along * (s * 0.72f) + outN * 0.06f + Vector3.up * 1.05f, Quaternion.identity, Long(0.16f, 2.1f, 0.14f), skin.labStone);
                        Prop("DoorLeaf", parent, PrimitiveType.Cube, w + along * (s * 0.32f) + outN * 0.03f + Vector3.up * 1.0f, Quaternion.identity, Long(0.6f, 2.0f, 0.06f), skin.arenaWood);
                        for (int r = 0; r < 4; r++)
                            for (int q = 0; q < 2; q++)
                                Prop("DoorStud", parent, LabBall, w + along * (s * (0.16f + q * 0.3f)) + outN * 0.065f + Vector3.up * (0.4f + r * 0.45f), Quaternion.identity, Vector3.one * 0.06f, skin.arenaBronze, false);
                        Prop("DoorRing", parent, Torus, w + along * (s * 0.1f) + outN * 0.08f + Vector3.up * 1.05f, Quaternion.FromToRotation(Vector3.up, outN), Vector3.one * 0.09f, skin.arenaBronze, false);
                    }
                    break;
                }
                case 1: // a bull's head carved in the stone, horns sweeping out
                {
                    var p = w + outN * 0.12f + Vector3.up * 1.7f;
                    var faceRot = Quaternion.LookRotation(outN);
                    Prop("BullHead", parent, LabBall, p, faceRot, new Vector3(0.5f, 0.58f, 0.36f), skin.labStone);
                    Prop("BullMuzzle", parent, LabBall, p + outN * 0.16f + Vector3.down * 0.18f, faceRot, new Vector3(0.34f, 0.24f, 0.24f), skin.labStone);
                    foreach (float s in new[] { -1f, 1f })
                        Prop("BullHorn", parent, Cone, p + along * (s * 0.24f) + Vector3.up * 0.2f, Quaternion.FromToRotation(Vector3.up, (along * s + Vector3.up * 0.7f).normalized), new Vector3(0.09f, 0.48f, 0.09f), skin.labBone);
                    break;
                }
                case 2: // a great labrys painted on the wall in the dimension's colour: the Minotaur's own war axe, flat
                {
                    const float k = 1.8f;                                 // (the blades about a metre and a third across, the spike under the key band)
                    var head = w + outN * 0.014f + Vector3.up * 1.72f;   // the middle of the blades
                    var rot = Quaternion.LookRotation(Vector3.up, outN);
                    // The haft from the pommel to the socket, the socket, and the spike on top, as flat paint.
                    Prop("PaintedHaft", parent, PrimitiveType.Cube, head + Vector3.up * (-0.22f * k), Quaternion.identity, Long(0.06f * k, 0.76f * k, 0.01f), skin.labColor, false);   // (its foot just above the plinth)
                    Prop("PaintedSocket", parent, PrimitiveType.Cube, head + outN * 0.002f, Quaternion.identity, Long(0.1f * k, 0.26f * k, 0.01f), skin.labColor, false);
                    Prop("PaintedSpike", parent, PrimitiveType.Cube, head + Vector3.up * (0.17f * k) + outN * 0.002f, Quaternion.LookRotation(outN) * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.07f * k, 0.07f * k, 0.01f), skin.labColor, false);
                    Prop("PaintedPommel", parent, PrimitiveType.Cube, head + Vector3.up * (-0.62f * k) + outN * 0.002f, Quaternion.LookRotation(outN) * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.06f * k, 0.06f * k, 0.01f), skin.labColor, false);
                    // The two crescent blades, their outline exactly his (flattened onto the wall).
                    Prop("PaintedBlades", parent, RunnerLibrary.WarAxeBlades, head + outN * 0.003f, rot, new Vector3(k, 0.05f, k), skin.labColor, false);
                    break;
                }
                case 3: // a torch in a bronze bracket
                    LabTorch(parent, w - outN * face + outN * 0.02f, outN, along, alongX, skin);
                    break;
                case 4: // a weathered stele standing against the wall
                {
                    var p = w + outN * 0.18f;
                    Prop("Stele", parent, PrimitiveType.Cube, p + Vector3.up * 0.75f, Quaternion.LookRotation(outN), new Vector3(0.6f, 1.5f, 0.18f), skin.labStone);
                    Prop("SteleTop", parent, LabCyl, p + Vector3.up * 1.5f, Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.6f, 0.09f, 0.6f), skin.labStone);
                    Prop("SteleBand", parent, PrimitiveType.Cube, p + outN * 0.095f + Vector3.up * 1.1f, Quaternion.LookRotation(outN), new Vector3(0.5f, 0.12f, 0.01f), skin.labColor, false);
                    break;
                }
                default: break; // bare stone
            }
        }

        /// <summary>
        /// Outside the labyrinth: great horns of consecration at the corners of its terrace. (The
        /// island beyond the terrace, shared by every dimension, is in MazeGeometryKnossos.cs.)
        /// </summary>
        static void BuildLabyrinthOutside(Transform parent, MazeLayout maze, Skin skin)
        {
            float terrace = maze.HalfExtent + 5f;
            foreach (var (sx, sz) in new[] { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) })
            {
                var p = new Vector3(sx * (terrace - 1.6f), -0.04f, sz * (terrace - 1.6f));
                HornsOfConsecration(parent, p, 2.6f, Quaternion.LookRotation(-new Vector3(sx, 0f, sz)), skin);
            }
        }
    }
}
