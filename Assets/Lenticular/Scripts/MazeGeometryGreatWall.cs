using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // ---------------- Great Wall (an ancient Chinese palace in the hills, the Great Wall winding round it) ----------------
    public static partial class MazeGeometry
    {
        /// <summary>
        /// Great Wall: the maze as the halls of an ancient Chinese palace on an evening in the hills.
        /// Lacquered walls in the dimension's colour on white marble plinths, painted beams under
        /// little roofs of golden glazed tiles, lacquered pillars where walls meet, each under a tiny
        /// pavilion roof. Along the halls: glowing lanterns in the dimension's colour, lattice
        /// windows, studded palace doors, stone guardian lions, bronze incense burners, calligraphy
        /// scrolls, blossoming plum trees in blue-and-white pots, bamboo, gongs and porcelain vases.
        /// The outer walls are Great Wall brickwork with battlements, banners and gates. Outside, a
        /// marble terrace and a lawn where pandas sit eating bamboo and wander about, then rolling
        /// forested hills with the Great Wall itself winding over them, limestone peaks beyond.
        /// </summary>
        public static void BuildGreatWall(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.gwColor, skin.gwFloor, wallHeight, wallThickness, skin.pit, PanelPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("GreatWall").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;

            // Pillars where walls meet, each under a little pavilion roof with a golden finial.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                if (!HasColumn(maze, vx, vy)) continue;
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                Prop("PillarBase", decor, LabCyl, p + Vector3.up * 0.12f, Quaternion.identity, new Vector3(0.66f, 0.12f, 0.66f), skin.gwMarble);
                // The pillar rises clear above the little wall roofs (their ridge peaks ~0.36 m over the wall),
                // so its pavilion cap sits on top of them instead of cutting through.
                const float capBase = 0.44f;
                float shaft = h + capBase - 0.2f;
                Prop("Pillar", decor, LabCyl, p + Vector3.up * (0.2f + shaft / 2f), Quaternion.identity, new Vector3(0.56f, shaft / 2f, 0.56f), skin.gwColor);
                Prop("PillarBand", decor, LabCyl, p + Vector3.up * (h + capBase - 0.05f), Quaternion.identity, new Vector3(0.6f, 0.05f, 0.6f), skin.gwGold);
                Prop("PavilionRoof", decor, Cone, p + Vector3.up * (h + capBase), Quaternion.Euler(0f, 45f, 0f), new Vector3(0.62f, 0.5f, 0.62f), skin.gwRoof);
                Prop("Finial", decor, Cone, p + Vector3.up * (h + capBase + 0.44f), Quaternion.identity, new Vector3(0.07f, 0.24f, 0.07f), skin.gwGold);
            }

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);    // (textured strips turned, not stretched)
                Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                var mid = center + Vector3.down * (h / 2f);

                bool outerA = FacesOutside(maze, mid + normal * (t / 2f), normal, c);
                bool outerB = FacesOutside(maze, mid - normal * (t / 2f), -normal, c);
                if (outerA || outerB)
                {
                    // The battlements along the top of an outer wall: a brick walkway, merlons on the outside, a low parapet inside.
                    var outN = outerA ? normal : -normal;
                    Prop("Walkway", decor, PrimitiveType.Cube, mid + Vector3.up * (h + 0.05f) + outN * 0.06f, Quaternion.identity, Long(c, 0.1f, t + 0.12f), skin.gwBrick);
                    Prop("Parapet", decor, PrimitiveType.Cube, mid + Vector3.up * (h + 0.2f) - outN * (t / 2f - 0.04f), Quaternion.identity, Long(c, 0.3f, 0.08f), skin.gwBrick);
                    // Which ends of this stretch have a pillar (whose pavilion cap the merlons must stay out from under).
                    bool PillarAt(Vector3 end) => HasColumn(maze, Mathf.RoundToInt((end.x + half) / c), Mathf.RoundToInt((end.z + half) / c));
                    bool pillarLo = PillarAt(mid - along * (c / 2f)), pillarHi = PillarAt(mid + along * (c / 2f));
                    for (int k = 0; k < 4; k++)
                    {
                        float off = (k + 0.5f) / 4f * c - c / 2f;
                        if ((k == 0 && pillarLo) || (k == 3 && pillarHi)) continue; // (would sit under the cap)
                        var mp = mid + along * off + outN * (t / 2f + 0.06f) + Vector3.up * (h + 0.32f);
                        Prop("Merlon", decor, PrimitiveType.Cube, mp, Quaternion.identity, Long(0.42f, 0.55f, 0.16f), skin.gwBrick);
                        Prop("ArrowSlit", decor, PrimitiveType.Cube, mp + outN * 0.081f, Quaternion.identity, Long(0.07f, 0.26f, 0.01f), skin.gwDark, false);
                    }
                }
                else
                {
                    // A little roof of golden glazed tiles over the wall: two slopes and a ridge.
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        var outN = normal * sd;
                        var tilt = Quaternion.AngleAxis(28f, Vector3.Cross(Vector3.up, outN));
                        Prop("Roof", decor, PrimitiveType.Cube, mid + outN * 0.235f + Vector3.up * (h + 0.16f), tilt * turn, new Vector3(c + 0.02f, 0.05f, 0.54f), skin.gwRoof);
                    }
                    Prop("Ridge", decor, LabCyl, mid + Vector3.up * (h + 0.3f), Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.12f, c / 2f, 0.12f), skin.gwRoof);
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    int key = Hash(index * 2 + (side > 0 ? 1 : 0) + 4111);
                    var outN = normal * side;
                    var foot = mid + outN * (t / 2f);
                    if (FacesOutside(maze, foot, outN, c))
                    {
                        GreatWallExterior(decor, maze, center, foot, outN, along, alongX, key, skin, c, h, t);
                        continue;
                    }

                    // A white marble plinth along the foot, the painted beam under the eaves.
                    Prop("Plinth", decor, PrimitiveType.Cube, foot + outN * 0.03f + Vector3.up * 0.16f, Quaternion.identity, Long(c - t, 0.32f, 0.06f), skin.gwMarble);
                    Prop("Beam", decor, PrimitiveType.Cube, foot + outN * 0.012f + Vector3.up * (h - 0.28f), turn, new Vector3(c - t, 0.34f, 0.024f), skin.gwBeam, false);

                    float a = (Rand01(key, 1) - 0.5f) * 0.8f;
                    var spot = foot + along * a;
                    switch (key % 12)
                    {
                        case 0: case 1: WallLantern(decor, spot, outN, skin); break;
                        case 2: LatticeWindow(decor, spot, outN, skin); break;
                        case 3: PalaceDoor(decor, foot, outN, along, alongX, skin); break;
                        case 4: if ((key / 12) % 2 == 0) GuardianLion(decor, spot + outN * 0.5f, Quaternion.LookRotation(outN), 0.9f, skin); else IncenseBurner(decor, spot + outN * 0.55f, skin); break;
                        case 5: IncenseBurner(decor, spot + outN * 0.55f, skin); break;
                        case 6: HangingScroll(decor, spot, outN, along, skin); break;
                        case 7: PlumTree(decor, spot + outN * 0.45f, key, skin); break;
                        case 8: BambooPlanter(decor, spot, outN, along, alongX, key, skin); break;
                        case 9: Gong(decor, spot, outN, along, alongX, skin); break;
                        case 10: Vases(decor, spot, outN, along, key, skin); break;
                        default: break;
                    }
                }
                index++;
            }

            // (The hills, the Great Wall and the rest outside are shared by every dimension: see AddGreatWallSurrounds.)
        }

        /// <summary>A round lantern in the dimension's colour, glowing, hung from a bracket on the wall: gold caps and a tassel.</summary>
        static void WallLantern(Transform parent, Vector3 foot, Vector3 outN, Skin skin)
        {
            var top = foot + Vector3.up * 2.45f;
            Prop("LanternBracket", parent, PrimitiveType.Cube, top + outN * 0.22f, Quaternion.LookRotation(outN), new Vector3(0.05f, 0.05f, 0.44f), skin.gwDark);
            var p = top + outN * 0.4f;
            Prop("LanternCord", parent, PrimitiveType.Cube, p + Vector3.down * 0.1f, Quaternion.identity, new Vector3(0.015f, 0.2f, 0.015f), skin.gwDark, false);
            Lantern(parent, p + Vector3.down * 0.45f, 1f, skin);
        }

        static void Lantern(Transform parent, Vector3 p, float s, Skin skin)
        {
            Prop("LanternCap", parent, LabCyl, p + Vector3.up * (0.24f * s), Quaternion.identity, new Vector3(0.22f, 0.03f, 0.22f) * s, skin.gwGold);
            Prop("Lantern", parent, LabBall, p, Quaternion.identity, new Vector3(0.44f, 0.46f, 0.44f) * s, skin.gwLantern, false);
            Prop("LanternFoot", parent, LabCyl, p - Vector3.up * (0.24f * s), Quaternion.identity, new Vector3(0.2f, 0.03f, 0.2f) * s, skin.gwGold);
            Prop("Tassel", parent, PrimitiveType.Cube, p - Vector3.up * (0.42f * s), Quaternion.identity, new Vector3(0.05f, 0.3f, 0.05f) * s, skin.gwGold, false);
        }

        /// <summary>A lattice window of dark lacquered wood over warm paper, under a little gold lintel.</summary>
        static void LatticeWindow(Transform parent, Vector3 foot, Vector3 outN, Skin skin)
        {
            var face = Quaternion.LookRotation(-outN);
            var b = foot + Vector3.up * 1.55f;
            Prop("WindowFrame", parent, PrimitiveType.Cube, b + outN * 0.02f, face, new Vector3(1.2f, 1.1f, 0.04f), skin.gwDark);
            Prop("Window", parent, PrimitiveType.Cube, b + outN * 0.045f, face, new Vector3(1.04f, 0.94f, 0.01f), skin.gwLattice, false);
            Prop("WindowLintel", parent, PrimitiveType.Cube, b + outN * 0.05f + Vector3.up * 0.6f, face, new Vector3(1.32f, 0.08f, 0.08f), skin.gwGold);
            Prop("WindowSill", parent, PrimitiveType.Cube, b + outN * 0.06f - Vector3.up * 0.58f, face, new Vector3(1.28f, 0.06f, 0.12f), skin.gwDark);
        }

        /// <summary>A pair of palace doors (darker lacquer) studded with gold, with lion-mouth ring knockers, under a gold-edged lintel.</summary>
        static void PalaceDoor(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            Prop("DoorLintel", parent, PrimitiveType.Cube, foot + outN * 0.09f + Vector3.up * 2.3f, Quaternion.identity, Long(1.7f, 0.18f, 0.14f), skin.gwGold);
            foreach (float s in new[] { -1f, 1f })
            {
                Prop("DoorLeaf", parent, PrimitiveType.Cube, foot + along * (s * 0.37f) + outN * 0.095f + Vector3.up * 1.1f, Quaternion.identity, Long(0.72f, 2.2f, 0.06f), skin.gwDoor);
                for (int r = 0; r < 3; r++)
                for (int q = 0; q < 2; q++)
                    Prop("DoorStud", parent, PrimitiveType.Cube, foot + along * (s * (0.2f + q * 0.28f)) + outN * 0.14f + Vector3.up * (0.55f + r * 0.6f), Quaternion.LookRotation(outN) * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.07f, 0.07f, 0.03f), skin.gwGold, false);
                Prop("DoorKnocker", parent, LabCyl, foot + along * (s * 0.1f) + outN * 0.13f + Vector3.up * 1.1f, Quaternion.FromToRotation(Vector3.up, outN), new Vector3(0.14f, 0.01f, 0.14f), skin.gwGold, false);
            }
        }

        /// <summary>A stone guardian lion on a plinth: crouched body, a big curly-maned head, one paw on a ball.</summary>
        static void GuardianLion(Transform parent, Vector3 p, Quaternion face, float s, Skin skin)
        {
            Vector3 At(float x, float y, float z) => p + face * new Vector3(x, y, z) * s;
            Prop("LionPlinth", parent, PrimitiveType.Cube, At(0f, 0.22f, 0f), face, new Vector3(0.62f, 0.44f, 0.72f) * s, skin.gwStone);
            Prop("LionBody", parent, LabBall, At(0f, 0.72f, -0.06f), face, new Vector3(0.46f, 0.56f, 0.56f) * s, skin.gwStone);
            Prop("LionMane", parent, LabBall, At(0f, 1.08f, 0.06f), face, new Vector3(0.52f, 0.5f, 0.4f) * s, skin.gwStone);
            Prop("LionHead", parent, LabBall, At(0f, 1.1f, 0.16f), face, new Vector3(0.4f, 0.4f, 0.36f) * s, skin.gwStone);
            Prop("LionMuzzle", parent, LabBall, At(0f, 1.02f, 0.32f), face, new Vector3(0.22f, 0.15f, 0.12f) * s, skin.gwStone);
            foreach (float x in new[] { -0.12f, 0.12f })
            {

                Prop("LionLeg", parent, LabCyl, At(x * 1.3f, 0.6f, 0.2f), face, new Vector3(0.12f, 0.16f, 0.12f) * s, skin.gwStone);
            }
            Prop("LionBall", parent, LabBall, At(0.2f, 0.56f, 0.3f), face, Vector3.one * 0.2f * s, skin.gwStone);
        }

        /// <summary>A bronze incense burner (a ding): a round pot on three legs, two upright handles and a domed lid.</summary>
        static void IncenseBurner(Transform parent, Vector3 p, Skin skin)
        {
            for (int k = 0; k < 3; k++)
            {
                var d = Quaternion.Euler(0f, k * 120f, 0f) * Vector3.forward;
                Prop("DingLeg", parent, LabCyl, p + d * 0.16f + Vector3.up * 0.15f, Quaternion.identity, new Vector3(0.07f, 0.15f, 0.07f), skin.gwBronze);
            }
            Prop("DingPot", parent, LabBall, p + Vector3.up * 0.45f, Quaternion.identity, new Vector3(0.5f, 0.38f, 0.5f), skin.gwBronze);
            Prop("DingRim", parent, LabCyl, p + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0.46f, 0.03f, 0.46f), skin.gwBronze);
            Prop("DingLid", parent, Cone, p + Vector3.up * 0.62f, Quaternion.identity, new Vector3(0.2f, 0.2f, 0.2f), skin.gwBronze);
            Prop("DingKnob", parent, LabBall, p + Vector3.up * 0.84f, Quaternion.identity, Vector3.one * 0.07f, skin.gwGold);
            foreach (float s in new[] { -1f, 1f })
                Prop("DingHandle", parent, PrimitiveType.Cube, p + Vector3.right * (s * 0.17f) + Vector3.up * 0.72f, Quaternion.identity, new Vector3(0.03f, 0.16f, 0.12f), skin.gwBronze);
        }

        /// <summary>A hanging scroll of calligraphy, rolled on wooden dowels top and bottom.</summary>
        static void HangingScroll(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, Skin skin)
        {
            var face = Quaternion.LookRotation(-outN);
            var b = foot + Vector3.up * 1.55f + outN * 0.02f;
            Prop("Scroll", parent, PrimitiveType.Cube, b, face, new Vector3(0.46f, 1.36f, 0.01f), skin.gwScroll, false);
            foreach (float y in new[] { -0.7f, 0.7f })
                Prop("ScrollRod", parent, LabCyl, b + Vector3.up * y + outN * 0.02f, Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.04f, 0.28f, 0.04f), skin.gwDark);
        }

        /// <summary>A plum tree in blossom in a blue-and-white porcelain pot.</summary>
        static void PlumTree(Transform parent, Vector3 p, int key, Skin skin)
        {
            Prop("Pot", parent, LabCyl, p + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0.5f, 0.25f, 0.5f), skin.gwPorcelain);
            Prop("PotRim", parent, LabCyl, p + Vector3.up * 0.51f, Quaternion.identity, new Vector3(0.54f, 0.03f, 0.54f), skin.gwPorcelain);
            var lean = Quaternion.Euler(Rand01(key, 4) * 20f - 10f, Rand01(key, 5) * 360f, 14f);
            Prop("PlumTrunk", parent, LabCyl, p + Vector3.up * 0.85f, lean, new Vector3(0.08f, 0.38f, 0.08f), skin.gwBark);
            var top = p + Vector3.up * 0.5f + lean * Vector3.up * 0.75f;
            Prop("PlumBranch", parent, LabCyl, top + Vector3.up * 0.1f, lean * Quaternion.Euler(0f, 0f, -50f), new Vector3(0.05f, 0.25f, 0.05f), skin.gwBark);
            for (int k = 0; k < 3; k++)
            {
                var off = Quaternion.Euler(0f, k * 120f + Rand01(key, 6) * 60f, 0f) * new Vector3(0.22f, 0f, 0f);
                Prop("Blossom", parent, LabBall, top + off + Vector3.up * (0.1f + k * 0.06f), Quaternion.identity, new Vector3(0.42f, 0.3f, 0.4f), skin.gwBlossom);
            }
        }

        /// <summary>A wooden planter of bamboo against the wall: a few tall jointed canes with leafy tops.</summary>
        static void BambooPlanter(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, int key, Skin skin)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            var b = foot + outN * 0.3f;
            Prop("Planter", parent, PrimitiveType.Cube, b + Vector3.up * 0.2f, Quaternion.identity, Long(1.0f, 0.4f, 0.42f), skin.gwWood);
            for (int k = 0; k < 4; k++)
            {
                float hgt = 1.8f + Rand01(key, 10 + k) * 0.7f;
                var cp = b + along * ((k - 1.5f) * 0.22f) + outN * ((k % 2) * 0.08f - 0.04f);
                Prop("Cane", parent, LabCyl, cp + Vector3.up * (0.4f + hgt / 2f), Quaternion.Euler(0f, 0f, (k - 1.5f) * 3f), new Vector3(0.05f, hgt / 2f, 0.05f), skin.gwBamboo);
                Prop("CaneLeaves", parent, LabBall, cp + Vector3.up * (0.3f + hgt) + outN * 0.1f, Quaternion.Euler(0f, k * 50f, 0f), new Vector3(0.45f, 0.3f, 0.35f), skin.gwBambooLeaf);
            }
        }

        /// <summary>A bronze gong hung in a dark wooden frame by red cords.</summary>
        static void Gong(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, bool alongX, Skin skin)
        {
            var b = foot + outN * 0.45f;
            foreach (float s in new[] { -1f, 1f })
                Prop("GongPost", parent, PrimitiveType.Cube, b + along * (s * 0.55f) + Vector3.up * 0.85f, Quaternion.identity, new Vector3(0.08f, 1.7f, 0.08f), skin.gwDark);
            Prop("GongBar", parent, PrimitiveType.Cube, b + Vector3.up * 1.72f, Quaternion.LookRotation(along), new Vector3(0.08f, 0.08f, 1.3f), skin.gwDark);
            Prop("Gong", parent, LabCyl, b + Vector3.up * 1.05f, Quaternion.FromToRotation(Vector3.up, outN), new Vector3(0.8f, 0.025f, 0.8f), skin.gwBronze);
            Prop("GongBoss", parent, LabBall, b + Vector3.up * 1.05f + outN * 0.03f, Quaternion.identity, Vector3.one * 0.16f, skin.gwGold);
            foreach (float s in new[] { -1f, 1f })
                Prop("GongCord", parent, PrimitiveType.Cube, b + along * (s * 0.2f) + Vector3.up * 1.55f, Quaternion.identity, new Vector3(0.02f, 0.32f, 0.02f), skin.gwFlag, false);
        }

        /// <summary>A pair of tall blue-and-white porcelain vases.</summary>
        static void Vases(Transform parent, Vector3 foot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            foreach (float s in new[] { -1f, 1f })
            {
                var p = foot + outN * 0.32f + along * (s * 0.32f);
                float sc = 0.9f + Rand01(key, s > 0 ? 3 : 4) * 0.25f;
                Prop("Vase", parent, LabBall, p + Vector3.up * (0.4f * sc), Quaternion.Euler(0f, s * 40f, 0f), new Vector3(0.42f, 0.7f, 0.42f) * sc, skin.gwPorcelain);
                Prop("VaseNeck", parent, LabCyl, p + Vector3.up * (0.84f * sc), Quaternion.identity, new Vector3(0.16f, 0.12f, 0.16f) * sc, skin.gwPorcelain);
                Prop("VaseLip", parent, LabCyl, p + Vector3.up * (0.97f * sc), Quaternion.identity, new Vector3(0.22f, 0.02f, 0.22f) * sc, skin.gwPorcelain);
            }
        }

        /// <summary>
        /// The palace's outer wall on one stretch, built like the Great Wall: weathered grey brick
        /// over a stone footing (battlements along the top come with the wall itself). Most stretches
        /// carry something: a banner in the dimension's colour, a pair of glowing lanterns, a great
        /// studded gate under a name plaque, a war drum, or a pair of guardian lions.
        /// </summary>
        static void GreatWallExterior(Transform parent, MazeLayout maze, Vector3 center, Vector3 foot, Vector3 outN, Vector3 along, bool alongX,
            int key, Skin skin, float c, float h, float t)
        {
            Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
            const float face = 0.12f;
            var (start, end) = FacingSpan(maze, center, outN, alongX, c, t, face, 0.3f);
            float len = end - start;
            var mid = foot + along * ((start + end) / 2f);
            var brick = new ClayKit.BoxStyle { round = 0.02f, wobble = 0f, freq = 1f, spacing = 1.5f, uvTile = new Vector2(3f, 3f), topV = -1f };
            ClayPiece("GwBrickFace", parent, mid + outN * (face / 2f) + Vector3.up * (h / 2f), Long(len, h, face), brick, skin.gwBrick, true);
            Prop("Footing", parent, PrimitiveType.Cube, mid + outN * (face + 0.08f) + Vector3.up * 0.25f, Quaternion.identity, Long(Mathf.Max(0f, len - 0.04f), 0.5f, 0.16f), skin.gwStone);

            float shift = ((key / 7) % 3 - 1) * 0.25f * Mathf.Clamp01((len - 1.6f) / 1f);
            var w = mid + along * shift + outN * face;
            switch (key % 6)
            {
                case 0: // a long banner in the dimension's colour on a pole fixed to the wall, flying above it
                {
                    var p = w + outN * 0.12f;
                    Prop("BannerPole", parent, LabCyl, p + Vector3.up * 2.4f, Quaternion.identity, new Vector3(0.07f, 1.7f, 0.07f), skin.gwDark);
                    Prop("BannerTip", parent, Cone, p + Vector3.up * 4.1f, Quaternion.identity, new Vector3(0.06f, 0.2f, 0.06f), skin.gwGold);
                    Prop("Banner", parent, PrimitiveType.Cube, p + along * 0.4f + Vector3.up * 3.3f, Quaternion.identity, Long(0.75f, 1.3f, 0.02f), skin.gwFlag, false);
                    Prop("BannerEdge", parent, PrimitiveType.Cube, p + along * 0.4f + Vector3.up * 2.62f, Quaternion.identity, Long(0.8f, 0.08f, 0.03f), skin.gwGold, false);
                    break;
                }
                case 1: // a pair of lanterns on brackets
                    foreach (float s in new[] { -0.6f, 0.6f }) WallLantern(parent, w + along * s - outN * face, outN, skin);
                    break;
                case 2: // a great gate: studded doors under a dark arch and a gold-framed name plaque
                {
                    Prop("GateArch", parent, PrimitiveType.Cube, w + outN * 0.02f + Vector3.up * 1.25f, Quaternion.identity, Long(1.9f, 2.5f, 0.02f), skin.gwDark, false);
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Prop("GateLeaf", parent, PrimitiveType.Cube, w + along * (s * 0.42f) + outN * 0.19f + Vector3.up * 1.05f, Quaternion.identity, Long(0.8f, 2.1f, 0.05f), skin.gwDoor);
                        for (int r = 0; r < 3; r++)
                        for (int q = 0; q < 2; q++)
                            Prop("GateStud", parent, PrimitiveType.Cube, w + along * (s * (0.22f + q * 0.3f)) + outN * 0.23f + Vector3.up * (0.5f + r * 0.6f), Quaternion.LookRotation(outN) * Quaternion.Euler(0f, 0f, 45f), new Vector3(0.07f, 0.07f, 0.03f), skin.gwGold, false);
                    }
                    var plaque = w + outN * 0.04f + Vector3.up * 2.75f;
                    Prop("PlaqueFrame", parent, PrimitiveType.Cube, plaque, Quaternion.identity, Long(1.0f, 0.42f, 0.05f), skin.gwGold);
                    Prop("Plaque", parent, PrimitiveType.Cube, plaque + outN * 0.02f, Quaternion.identity, Long(0.88f, 0.32f, 0.03f), skin.gwDoor);
                    break;
                }
                case 3: // a war drum on a wooden stand
                {
                    var p = w + outN * 0.65f;
                    foreach (float s in new[] { -1f, 1f })
                        Prop("DrumLeg", parent, PrimitiveType.Cube, p + along * (s * 0.42f) + Vector3.up * 0.45f, Quaternion.identity, new Vector3(0.08f, 0.9f, 0.08f), skin.gwDark);
                    Prop("Drum", parent, LabCyl, p + Vector3.up * 1.0f, Quaternion.FromToRotation(Vector3.up, outN), new Vector3(0.8f, 0.25f, 0.8f), skin.gwFlag);
                    foreach (float s in new[] { -1f, 1f })
                        Prop("DrumHead", parent, LabCyl, p + Vector3.up * 1.0f + outN * (s * 0.255f), Quaternion.FromToRotation(Vector3.up, outN), new Vector3(0.72f, 0.01f, 0.72f), skin.gwPaper);
                    break;
                }
                case 4: // a pair of guardian lions
                    foreach (float s in new[] { -0.7f, 0.7f }) GuardianLion(parent, w + along * s + outN * 0.45f, Quaternion.LookRotation(outN), 0.85f, skin);
                    break;
                default: break; // bare brick
            }
        }

        // ---------------- Outside: the hills, the Great Wall, the forest and the pandas ----------------

        /// <summary>Where the lawn round the palace ends and the hills begin.</summary>
        static float GwFlat(MazeLayout maze) => maze.HalfExtent + 4f + 14f;

        /// <summary>The lawn round the palace: a little below the marble terrace (whose top is at -0.04), so the terrace stands proud of the grass.</summary>
        const float GwLawnY = -0.2f;
        /// <summary>How far a panda's paws (standing) and rump (sitting) reach below its origin, at size 1.</summary>
        const float PandaFoot = 0.065f;

        /// <summary>The ground height outside: the flat lawn round the palace, then rolling hills that rise toward the horizon. Everything on the ground stands on this (the hills mesh is made from it too).</summary>
        static float GwHeight(MazeLayout maze, float x, float z)
        {
            float d = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)) - GwFlat(maze);
            if (d <= 0f) return GwLawnY;
            float ramp = Mathf.SmoothStep(0f, 1f, d / 26f);
            float hills = Mathf.PerlinNoise(x * 0.017f + 3.1f, z * 0.017f + 7.4f) * 0.75f + Mathf.PerlinNoise(x * 0.05f + 11f, z * 0.05f + 2f) * 0.25f;
            return GwLawnY + ramp * (4.2f + 22f * hills + d * 0.06f);
        }

        // The hills, one mesh per maze size (shared by every dimension and kept across rebuilds).
        static readonly Dictionary<long, Mesh> s_gwHills = new Dictionary<long, Mesh>();

        static Mesh GwHills(MazeLayout maze)
        {
            long key = maze.size * 100000L + Mathf.RoundToInt(maze.cellSize * 100f);
            if (s_gwHills.TryGetValue(key, out var mesh) && mesh != null) return mesh;
            float r = ViewReach(maze) + 140f;
            const float step = 5f;
            int cells = Mathf.CeilToInt(2f * r / step);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            for (int j = 0; j <= cells; j++)
            for (int i = 0; i <= cells; i++)
            {
                float x = -r + i * step, z = -r + j * step;
                float y = GwHeight(maze, x, z);
                v.Add(new Vector3(x, y, z));
                uv.Add(new Vector2(x / 8f, z / 8f));
            }
            for (int j = 0; j < cells; j++)
            for (int i = 0; i < cells; i++)
            {
                int a = j * (cells + 1) + i, b = a + 1, c = a + cells + 1, d = c + 1;
                tri.AddRange(new[] { a, c, d, a, d, b });
            }
            mesh = new Mesh { name = "GwHills", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            s_gwHills[key] = mesh;
            return mesh;
        }

        static void BuildGreatWallOutside(Transform parent, MazeLayout maze, Skin skin)
        {
            float half = maze.HalfExtent, terrace = half + 4f, flat = GwFlat(maze), reach = ViewReach(maze);
            var space = new Spacing();
            var rng = new System.Random(1888);
            float R() => (float)rng.NextDouble();
            Vector3 Ground(Vector3 p) => new Vector3(p.x, GwHeight(maze, p.x, p.z), p.z);

            // The hills (grass), the marble terrace with a balustrade (steps open in the middle of each side).
            Prop("Hills", parent, GwHills(maze), Vector3.zero, Quaternion.identity, Vector3.one, skin.gwGrass, false);
            WorldUVSlab("Terrace", parent, new Vector3(0f, -0.09f, 0f), new Vector3(terrace * 2f, 0.1f, terrace * 2f), skin.gwFloor, 3f);
            for (int sideIdx = 0; sideIdx < 4; sideIdx++)
            {
                var outN = Quaternion.Euler(0f, sideIdx * 90f, 0f) * Vector3.forward;
                var along = Vector3.Cross(Vector3.up, outN);
                int posts = Mathf.RoundToInt(terrace * 2f / 1.6f);
                for (int k = 0; k <= posts; k++)
                {
                    float a = -terrace + k * (terrace * 2f / posts);
                    if (Mathf.Abs(a) < 2.2f) continue; // the steps
                    var p = outN * (terrace - 0.15f) + along * a;
                    Prop("Baluster", parent, PrimitiveType.Cube, p + Vector3.up * 0.4f, Quaternion.identity, new Vector3(0.16f, 0.8f, 0.16f), skin.gwMarble);
                    if (k < posts && Mathf.Abs(a + terrace * 2f / posts) >= 2.2f) // (no rail into the steps)
                        Prop("Rail", parent, PrimitiveType.Cube, p + along * (terrace / posts) + Vector3.up * 0.7f, Quaternion.LookRotation(along), new Vector3(0.1f, 0.1f, terrace * 2f / posts), skin.gwMarble);
                }
                // A pair of big lanterns on posts at the top of each flight of steps.
                foreach (float s in new[] { -2.6f, 2.6f })
                {
                    var p = outN * (terrace - 0.2f) + along * s;
                    Prop("LanternPost", parent, PrimitiveType.Cube, p + Vector3.up * 0.9f, Quaternion.identity, new Vector3(0.18f, 1.8f, 0.18f), skin.gwDark);
                    Lantern(parent, p + Vector3.up * 2.1f, 1.3f, skin);
                    space.Add(p, 0.6f);
                }
            }

            // The Great Wall: a long brick wall with battlements on both sides, winding over the hills
            // all the way round, with square watchtowers along it.
            float ring = (flat * 1.42f + reach) / 2f;
            int segs = Mathf.Max(60, Mathf.RoundToInt(2f * Mathf.PI * ring / 3.2f));
            Vector3 WallAt(int k)
            {
                float a = k / (float)segs * Mathf.PI * 2f;
                float r = ring * (1f + 0.12f * Mathf.Sin(3f * a + 0.7f) + 0.06f * Mathf.Sin(7f * a + 2f));
                return Ground(new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r));
            }
            for (int k = 0; k < segs; k++)
            {
                var p0 = WallAt(k); var p1 = WallAt(k + 1);
                var d = p1 - p0; float len = d.magnitude;
                var flatDir = new Vector3(d.x, 0f, d.z).normalized;
                var side = Vector3.Cross(Vector3.up, flatDir);
                var m = (p0 + p1) / 2f;
                Prop("GreatWall", parent, PrimitiveType.Cube, m + Vector3.up * 1.2f, Quaternion.LookRotation(d), new Vector3(3f, 5f, len + 0.25f), skin.gwBrick);
                Prop("WallWalk", parent, PrimitiveType.Cube, m + Vector3.up * 3.72f, Quaternion.LookRotation(d), new Vector3(2.6f, 0.06f, len + 0.25f), skin.gwStone, false);
                foreach (float s in new[] { -1f, 1f })
                    for (int q = 0; q < 3; q++)
                    {
                        var mp = Vector3.Lerp(p0, p1, (q + 0.5f) / 3f) + side * (s * 1.38f) + Vector3.up * 4.0f;
                        Prop("WallMerlon", parent, PrimitiveType.Cube, mp, Quaternion.LookRotation(flatDir), new Vector3(0.24f, 0.6f, 0.6f), skin.gwBrick);
                    }
                space.Add(m, 2.2f);
                if (k % 14 == 0)
                {
                    // A watchtower: a square brick block over the wall, crenellated, a small tiled lookout hut on top.
                    var tp = p0;
                    var rot = Quaternion.LookRotation(flatDir);
                    Prop("Tower", parent, PrimitiveType.Cube, tp + Vector3.up * 2.4f, rot, new Vector3(5f, 7f, 5f), skin.gwBrick);
                    for (int e = 0; e < 4; e++)
                    {
                        var eo = Quaternion.Euler(0f, e * 90f, 0f) * flatDir;
                        var es = Vector3.Cross(Vector3.up, eo);
                        for (int q = -2; q <= 2; q++)
                            Prop("TowerMerlon", parent, PrimitiveType.Cube, tp + rot * Vector3.zero + eo * 2.35f + es * (q * 0.95f) + Vector3.up * 6.2f, Quaternion.LookRotation(eo), new Vector3(0.6f, 0.6f, 0.3f), skin.gwBrick);
                    }
                    if ((k / 14) % 2 == 0)
                    {
                        Prop("Lookout", parent, PrimitiveType.Cube, tp + Vector3.up * 6.8f, rot, new Vector3(2.2f, 1.6f, 2.2f), skin.gwColor);
                        Prop("LookoutRoof", parent, Cone, tp + Vector3.up * 7.55f, rot * Quaternion.Euler(0f, 45f, 0f), new Vector3(2.2f, 1.1f, 2.2f), skin.gwRoof);
                    }
                    Prop("TowerFlag", parent, PrimitiveType.Cube, tp + Vector3.up * 9.2f + side * 0.5f, rot, new Vector3(0.02f, 0.7f, 1.0f), skin.gwFlag, false);
                    Prop("TowerFlagPole", parent, LabCyl, tp + Vector3.up * 8.6f, Quaternion.identity, new Vector3(0.06f, 1.0f, 0.06f), skin.gwDark);
                    space.Add(tp, 3.8f);
                }
            }

            // On the lawn (the outer part; the roaming pandas walk the inner part): sitting pandas munching bamboo, and bamboo groves.
            float lawnIn = terrace + 8f, lawnOut = flat - 1f;
            int groves = CountForYard(lawnIn, lawnOut, 0.9f, 6, 30);
            for (int k = 0; k < groves; k++)
            {
                if (!space.InYard(rng, lawnIn, lawnOut, 1.0f, out var p, gap: 0.6f)) continue;
                BambooGrove(parent, Ground(p), 5 + k % 3, rng, skin);
            }
            int sitters = Mathf.Clamp(Mathf.RoundToInt(maze.size * 0.6f), 4, 14);
            for (int k = 0; k < sitters; k++)
            {
                if (!space.InYard(rng, lawnIn, lawnOut, 0.8f, out var p, gap: 0.5f)) continue;
                SittingPanda(parent, Ground(p), Quaternion.Euler(0f, R() * 360f, 0f), 0.9f + R() * 0.25f, skin);
            }

            // The forest on the hills: Chinese pines with flat, layered crowns, round broadleaf trees, bamboo and rocks.
            float inner = flat, outer = reach;
            int pines = CountForYard(inner, outer, 0.8f, 10, 360);
            for (int k = 0; k < pines; k++)
            {
                float s = 0.8f + R() * 0.6f;
                if (!space.InYard(rng, inner, outer, 1.6f * s, out var p0, gap: 0.4f)) continue;
                var p = Ground(p0);
                var lean = Quaternion.Euler(R() * 14f - 7f, R() * 360f, R() * 14f - 7f);
                Prop("PineTrunk", parent, LabCyl, p + lean * Vector3.up * (1.6f * s), lean, new Vector3(0.3f, 1.7f, 0.3f) * s, skin.gwBark);
                for (int l = 0; l < 3; l++)
                {
                    var lp = p + lean * Vector3.up * ((1.8f + l * 0.9f) * s) + new Vector3(R() - 0.5f, 0f, R() - 0.5f) * (0.8f * s);
                    float w = (2.8f - l * 0.6f) * s;
                    Prop("PineLayer", parent, LabBall, lp, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(w, 0.55f * s, w * 0.8f), skin.gwPine);
                }
            }
            int broad = CountForYard(inner, outer, 0.65f, 10, 300);
            for (int k = 0; k < broad; k++)
            {
                float s = 0.8f + R() * 0.6f;
                if (!space.InYard(rng, inner, outer, 1.5f * s, out var p0, gap: 0.3f)) continue;
                var p = Ground(p0);
                Prop("TreeTrunk", parent, LabCyl, p + Vector3.up * (0.9f * s), Quaternion.identity, new Vector3(0.28f, 0.9f, 0.28f) * s, skin.gwBark);
                Prop("TreeCrown", parent, LabBall, p + Vector3.up * (2.5f * s), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(3f, 2.4f, 2.8f) * s, skin.gwLeaf);
            }
            int hillGroves = CountForYard(inner, outer, 0.08f, 4, 40);
            for (int k = 0; k < hillGroves; k++)
            {
                if (!space.InYard(rng, inner, outer, 1.0f, out var p0, gap: 0.4f)) continue;
                BambooGrove(parent, Ground(p0), 6, rng, skin);
            }
            int rocks = CountForYard(inner, outer, 0.12f, 6, 60);
            for (int k = 0; k < rocks; k++)
            {
                float s = 0.6f + R() * 1.2f;
                if (!space.InYard(rng, inner, outer, 0.8f * s, out var p0, gap: 0.3f)) continue;
                Prop("Rock", parent, LabBall, Ground(p0) + Vector3.up * (0.2f * s), Quaternion.Euler(R() * 30f, R() * 360f, R() * 30f), new Vector3(1.4f, 1.0f, 1.2f) * s, skin.gwStone);
            }

            // Tall limestone peaks in the misty distance, all the way round.
            for (int k = 0; k < 26; k++)
            {
                float a = (k + R() * 0.7f) / 26f * Mathf.PI * 2f;
                float dist = reach + 70f + R() * 60f;
                var p = new Vector3(Mathf.Cos(a) * dist, 0f, Mathf.Sin(a) * dist);
                float hgt = 40f + R() * 45f, w = 16f + R() * 12f;
                Prop("Peak", parent, LabBall, Ground(p) + Vector3.up * (hgt * 0.35f), Quaternion.Euler(R() * 8f, R() * 360f, R() * 8f), new Vector3(w, hgt, w * 0.9f), skin.gwRock, false);
                Prop("PeakTrees", parent, LabBall, Ground(p) + Vector3.up * (hgt * 0.78f), Quaternion.identity, new Vector3(w * 0.7f, hgt * 0.12f, w * 0.65f), skin.gwPine, false);
            }
        }

        /// <summary>A grove of bamboo: a cluster of tall canes leaning out a little, leafy clumps up top.</summary>
        static void BambooGrove(Transform parent, Vector3 p, int count, System.Random rng, Skin skin)
        {
            for (int k = 0; k < count; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = (float)rng.NextDouble() * 0.6f;
                var cp = p + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                float hgt = 3.5f + (float)rng.NextDouble() * 2.5f;
                var lean = Quaternion.Euler(Mathf.Sin(a) * 6f, 0f, -Mathf.Cos(a) * 6f);
                Prop("Bamboo", parent, LabCyl, cp + lean * Vector3.up * (hgt / 2f), lean, new Vector3(0.09f, hgt / 2f, 0.09f), skin.gwBamboo);
                Prop("BambooTop", parent, LabBall, cp + lean * Vector3.up * hgt, Quaternion.Euler(0f, a * 57f, 0f), new Vector3(1.5f, 1.3f, 1.3f), skin.gwBambooLeaf);
                if (k % 2 == 0) Prop("BambooLeaves", parent, LabBall, cp + lean * Vector3.up * (hgt * 0.72f) + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.35f, Quaternion.Euler(0f, a * 80f, 0f), new Vector3(1.1f, 0.8f, 0.9f), skin.gwBambooLeaf);
            }
        }

        /// <summary>A giant panda sitting up on the grass, chewing a stalk of bamboo held in both paws.</summary>
        static void SittingPanda(Transform parent, Vector3 p, Quaternion face, float s, Skin skin)
        {
            // The same figure as the pandas strolling about, sat down and frozen (two meshes: its white parts and its black).
            var sit = SittingPandaShape(skin);
            s *= 0.9f;
            p += Vector3.up * (PandaFoot * s);   // (its rump and paws down on the grass)
            Vector3 At(Vector3 local) => p + face * local * s;
            if (sit.white != null) Prop("PandaWhite", parent, sit.white, p, face, Vector3.one * s, skin.gwPandaWhite);
            if (sit.black != null) Prop("PandaBlack", parent, sit.black, p, face, Vector3.one * s, skin.gwPandaBlack);
            // The bamboo stalk: up through the paws and across the mouth, its leaves past the far end.
            var low = sit.hold + new Vector3(0.2f, -0.3f, 0.04f);
            var high = sit.mouth + new Vector3(-0.17f, 0.2f, 0.05f);
            var along = high - low;
            Prop("PandaBamboo", parent, LabCyl, At((low + high) * 0.5f), face * Quaternion.FromToRotation(Vector3.up, along.normalized), new Vector3(0.04f, along.magnitude * 0.5f, 0.04f) * s, skin.gwBamboo);
            Prop("PandaBambooLeaves", parent, LabBall, At(high + along.normalized * 0.08f), face, new Vector3(0.28f, 0.16f, 0.2f) * s, skin.gwBambooLeaf);
        }

        /// <summary>
        /// Pandas wandering round the lawn by the palace (beside the batched maze, since they move):
        /// a few per dimension, each strolling its own loop round the terrace and stopping now and then.
        /// </summary>
        public static void AddPandas(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try { AddGreatWallSurrounds(parent, maze, skin, layer); }
            catch (System.Exception e) { s_gwSurrounds = null; Debug.LogException(e); }
            var holder = new GameObject("Pandas").transform;
            holder.SetParent(parent, false);
            float terrace = maze.HalfExtent + 4f;
            int count = maze.size >= 17 ? 4 : 3;
            for (int k = 0; k < count; k++)
            {
                var panda = new GameObject("Panda").transform;
                panda.SetParent(holder, false);
                panda.gameObject.layer = layer;
                panda.localScale = Vector3.one * (0.8f + 0.07f * (k % 3)); // (a little smaller or bigger, each)
                // One sculpted, skinned figure (see Creatures.cs); the walker moves its joints.
                var walk = Creatures.BuildPanda(panda, skin.gwPandaWhite, skin.gwPandaBlack, layer);
                walk.halfSize = terrace + 2.2f + k * 1.4f;
                walk.speed = 0.45f + k * 0.07f;
                walk.offset = k / (float)count + 0.13f;
                walk.direction = k % 2 == 0 ? 1f : -1f;
                walk.ground = GwLawnY + PandaFoot * panda.localScale.y;   // (its paws on the lawn, not floating over it)
            }
        }

        // ---- The surroundings, built once per maze size and shared by every dimension ----

        sealed class GwSurrounds
        {
            public float half;
            public Skin builtWith;
            public readonly List<(Mesh mesh, Material mat, bool shadows, Vector3 pos, Quaternion rot, Vector3 scale)> parts = new List<(Mesh, Material, bool, Vector3, Quaternion, Vector3)>();
        }

        static GwSurrounds s_gwSurrounds;

        // (Play mode can start without reloading scripts: drop the shared meshes from the last session, which Unity has destroyed.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetGreatWallCaches()
        {
            s_gwSurrounds = null;
            s_gwHills.Clear();
            s_sitPanda = null;
        }

        /// <summary>True when every shared mesh and material is still alive (and so can be shown again).</summary>
        static bool Alive(GwSurrounds cache)
        {
            if (cache == null || cache.builtWith == null || cache.builtWith.gwFlag == null) return false;
            foreach (var (mesh, mat, _, _, _, _) in cache.parts) if (mesh == null || mat == null) return false;
            return true;
        }

        /// <summary>
        /// The terrace, hills, Great Wall, forest, bamboo, sitting pandas and peaks round the palace.
        /// They're the same in every dimension apart from a few things in the dimension's colour, so
        /// they're combined once (per maze size) and each dimension shows the shared meshes, with
        /// its own colours swapped in.
        /// </summary>
        static void AddGreatWallSurrounds(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            var cache = s_gwSurrounds;
            if (!Alive(cache) || !Mathf.Approximately(cache.half, maze.HalfExtent))
            {
                if (cache != null) foreach (var p in cache.parts) if (p.mesh != null) Object.Destroy(p.mesh);
                cache = new GwSurrounds { half = maze.HalfExtent, builtWith = skin };
                var outer = s_batch;
                s_batch = new DecorBatch();
                var temp = new GameObject("GwSurroundsBuild").transform;
                temp.SetParent(parent, false);
                try { BuildGreatWallOutside(temp, maze, skin); }
                finally { EndDecorBatch(temp); s_batch = outer; }
                foreach (Transform child in temp)
                {
                    var r = child.GetComponent<MeshRenderer>();
                    if (r == null) continue;
                    var mesh = child.GetComponent<MeshFilter>().sharedMesh;
                    s_meshes.Remove(mesh); // (kept by the cache instead of freed with the maze)
                    cache.parts.Add((mesh, r.sharedMaterial, r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off, child.localPosition, child.localRotation, child.localScale)); // (slabs and pieces keep their own place)
                }
                Object.Destroy(temp.gameObject);
                s_gwSurrounds = cache;
            }
            var b = cache.builtWith;
            Material Recolour(Material m) => m == b.gwFlag ? skin.gwFlag : m == b.gwLantern ? skin.gwLantern : m == b.gwColor ? skin.gwColor : m;
            var holder = new GameObject("Surrounds") { layer = layer };
            holder.transform.SetParent(parent, false);
            foreach (var (mesh, mat, shadows, pos, rot, scale) in cache.parts)
            {
                var go = new GameObject(mesh.name) { layer = layer };
                go.transform.SetParent(holder.transform, false);
                go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = Recolour(mat);
                r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        // ---- The sitting pandas' shape: the walking panda's own figure, sat down with its paws at its mouth, and frozen ----

        sealed class SitPanda
        {
            public Mesh white, black;
            public Vector3 mouth, hold; // where the mouth and the paws are (for the bamboo), in the panda's own space
        }

        static SitPanda s_sitPanda;

        /// <summary>
        /// The sitting panda as two plain meshes (its white parts and its black parts), made once:
        /// a sculpted panda is built, posed sitting with both paws up at its mouth, and its shape
        /// copied, so the sitters match the ones strolling about and can go in the batch.
        /// </summary>
        static SitPanda SittingPandaShape(Skin skin)
        {
            if (s_sitPanda != null && s_sitPanda.white != null && s_sitPanda.black != null) return s_sitPanda;
            var temp = new GameObject("PandaShape").transform;
            var baked = new Mesh();
            var sit = new SitPanda();
            try
            {
                var walk = Creatures.BuildPanda(temp, skin.gwPandaWhite, skin.gwPandaBlack, 0);
                walk.enabled = false;
                walk.Pose(0f, 0f, 1f, 1f, 0f);
                var r = temp.GetComponentInChildren<SkinnedMeshRenderer>();
                r.BakeMesh(baked);
                var mats = r.sharedMaterials;
                for (int i = 0; i < baked.subMeshCount && i < mats.Length; i++)
                {
                    var part = SubMeshOf(baked, i, mats[i] == skin.gwPandaBlack ? "SitPandaBlack" : "SitPandaWhite");
                    if (mats[i] == skin.gwPandaBlack) sit.black = part; else sit.white = part;
                }
                sit.mouth = walk.head.TransformPoint(new Vector3(0f, -0.1f, 0.21f));
                sit.hold = (walk.knees[0].TransformPoint(new Vector3(0f, -0.2f, 0.06f)) + walk.knees[1].TransformPoint(new Vector3(0f, -0.2f, 0.06f))) * 0.5f;
            }
            finally
            {
                Object.Destroy(baked);
                temp.gameObject.SetActive(false);
                Object.Destroy(temp.gameObject);
            }
            s_sitPanda = sit;
            return sit;
        }

        /// <summary>One material's part of a mesh, as a mesh of its own (only the points it uses).</summary>
        static Mesh SubMeshOf(Mesh src, int sub, string name)
        {
            var verts = src.vertices; var norms = src.normals; var tris = src.GetTriangles(sub);
            var map = new Dictionary<int, int>();
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>();
            for (int i = 0; i < tris.Length; i++)
            {
                if (!map.TryGetValue(tris[i], out int k))
                {
                    k = v.Count; map[tris[i]] = k;
                    v.Add(verts[tris[i]]); n.Add(norms[tris[i]]); uv.Add(Vector2.zero);
                }
                tris[i] = k;
            }
            var m = new Mesh { name = name };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tris, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
