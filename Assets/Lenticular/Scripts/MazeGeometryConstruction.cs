using UnityEngine;

namespace Lenticular
{
    // ---------------- Construction Site ----------------
    public static partial class MazeGeometry
    {
        /// <summary>
        /// Construction Site: the maze laid out across a busy building site on a bright, dusty day.
        /// The floor is packed dirt and gravel. Every wall is site gear, a different kind along each
        /// stretch: temporary chain-link fence panels on concrete feet with a windscreen in the
        /// dimension's colour; rows of water-filled plastic barriers in the dimension's colour with
        /// white reflective strips; concrete jersey barriers with a painted band; plywood hoarding
        /// painted in the dimension's colour with warning signs; striped A-frame barricades with amber
        /// lamps. Caution tape (the dimension's colour with black stripes) is strung along many of
        /// them, and a striped traffic barrel stands wherever walls meet. Around the walls: traffic
        /// cones, pallets, rebar, wheelbarrows, gravel piles, pipes, work lights and "men at work"
        /// signs. Outside: a hoarding fence round the site, a tower crane in the dimension's colour
        /// reaching over the maze, site trailers, portable toilets, steel beams and dirt mounds.
        /// The wall pieces themselves are only colliders; everything seen is batched decor.
        /// </summary>
        public static void BuildConstruction(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.sitePaint, skin.siteDirt, wallHeight, wallThickness, skin.pit, ColliderPieces(), new Vector2(3f, 3f));

            var decor = new GameObject("ConstructionSite").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;

            WorldUVSlab("SiteGround", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.siteDirt, 3f);
            FarGround(decor, maze, skin.siteDirt, 3f);

            // A striped traffic barrel wherever walls meet, end or turn.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                if (!IsPier(maze, vx, vy)) continue;
                Barrel(decor, new Vector3(vx * c - half, 0f, vy * c - half), skin);
            }

            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var foot = center + Vector3.down * (h / 2f);
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                int key = Hash(index * 7 + 6151);
                // Neighbouring stretches of the same run mostly keep the same kind of barrier, so the
                // walls read as long runs of fencing, barriers or hoarding rather than a patchwork.
                int run = Hash(Mathf.RoundToInt((alongX ? center.z : center.x) * 3f) * 31 + Mathf.RoundToInt((alongX ? center.x : center.z) / (c * 3f)) + (alongX ? 17 : 91));
                switch (run % 5)
                {
                    case 0: ChainLinkPanel(decor, foot, along, normal, alongX, c, key, skin); break;
                    case 1: PlasticBarriers(decor, foot, along, normal, alongX, c, key, skin); break;
                    case 2: ConcreteBarriers(decor, foot, along, normal, alongX, c, key, skin); break;
                    case 3: Hoarding(decor, foot, along, normal, alongX, c, key, skin); break;
                    default: Barricades(decor, foot, along, normal, alongX, c, key, skin); break;
                }

                // Site clutter at the foot of the wall, on either side.
                for (int side = -1; side <= 1; side += 2)
                {
                    int sk = Hash(key + (side > 0 ? 1 : 2) * 7919);
                    var outN = normal * side;
                    var spot = foot + outN * (t / 2f + 0.25f) + along * ((Rand01(sk, 1) - 0.5f) * 1.2f);
                    switch (sk % 13)
                    {
                        case 0:
                        case 1: Cones(decor, spot, outN, along, sk, skin); break;
                        case 2: Pallets(decor, spot + outN * 0.35f, along, sk, skin); break;
                        case 3: Rebar(decor, spot + outN * 0.15f, along, sk, skin); break;
                        case 4: Wheelbarrow(decor, spot + outN * 0.35f, along, sk, skin); break;
                        case 5: GravelPile(decor, spot + outN * 0.45f, sk, skin); break;
                        case 6: Pipes(decor, spot + outN * 0.25f, along, sk, skin); break;
                        case 7: WorkLight(decor, spot + outN * 0.3f, outN, skin); break;
                        case 8: WorkSign(decor, spot + outN * 0.35f, outN, along, skin); break;
                        default: break;
                    }
                }
                index++;
            }

            BuildSiteOutside(decor, maze, skin);
        }

        static Vector3 SiteLong(bool alongX, float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);

        /// <summary>
        /// Caution tape strung from a to b, sagging a little in the middle (two straight halves).
        /// The tape faces sideways, so its stripes show from both sides.
        /// </summary>
        static void Tape(Transform parent, Vector3 a, Vector3 b, float sag, Skin skin)
        {
            var m = (a + b) / 2f + Vector3.down * sag;
            foreach (var (p, q) in new[] { (a, m), (m, b) })
            {
                var d = q - p;
                Prop("CautionTape", parent, PrimitiveType.Cube, (p + q) / 2f, Quaternion.LookRotation(d, Vector3.up), new Vector3(0.006f, 0.075f, d.magnitude + 0.02f), skin.siteTape, false);
            }
        }

        /// <summary>A traffic barrel: a drum in the dimension's colour with two white reflective bands on a black rubber base.</summary>
        static void Barrel(Transform parent, Vector3 p, Skin skin)
        {
            Prop("BarrelBase", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.04f, Quaternion.identity, new Vector3(0.72f, 0.04f, 0.72f), skin.siteRubber);
            Prop("Barrel", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.5f, Quaternion.identity, new Vector3(0.56f, 0.42f, 0.56f), skin.siteColor);
            foreach (float y in new[] { 0.42f, 0.7f })
                Prop("BarrelBand", parent, PrimitiveType.Cylinder, p + Vector3.up * y, Quaternion.identity, new Vector3(0.575f, 0.05f, 0.575f), skin.siteWhite, false);
            Prop("BarrelTop", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.95f, Quaternion.identity, new Vector3(0.46f, 0.03f, 0.46f), skin.siteColor);
        }

        /// <summary>A temporary chain-link fence panel on concrete feet, with a windscreen in the dimension's colour on its lower half.</summary>
        static void ChainLinkPanel(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, int key, Skin skin)
        {
            const float fh = 2.1f;
            var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
            foreach (float s in new[] { -0.5f, 0f, 0.5f })
            {
                var p = foot + along * (s * (c - 0.5f));
                if (s != 0f) Prop("FenceFoot", parent, PrimitiveType.Cube, p + Vector3.up * 0.08f, Quaternion.identity, SiteLong(alongX, 0.62f, 0.16f, 0.24f), skin.siteConcrete);
                Prop("FencePost", parent, PrimitiveType.Cylinder, p + Vector3.up * (fh / 2f + 0.1f), Quaternion.identity, new Vector3(0.045f, fh / 2f, 0.045f), skin.siteSteel);
            }
            Prop("FenceMesh", parent, PrimitiveType.Cube, foot + Vector3.up * (fh / 2f + 0.12f), turn, new Vector3(c - 0.4f, fh - 0.1f, 0.02f), skin.siteFence, false);
            foreach (float y in new[] { 0.18f, fh + 0.08f })
                Prop("FenceRail", parent, PrimitiveType.Cylinder, foot + Vector3.up * y, Quaternion.AngleAxis(90f, alongX ? Vector3.forward : Vector3.right),
                    new Vector3(0.035f, (c - 0.45f) / 2f, 0.035f), skin.siteSteel, false);
            // The windscreen, tied to the mesh, on the lower half.
            Prop("Windscreen", parent, PrimitiveType.Cube, foot + Vector3.up * 0.75f, turn, new Vector3(c - 0.5f, 1.05f, 0.03f), skin.sitePaint, false);
            if (key % 3 == 0)
                Prop("WindscreenLogo", parent, PrimitiveType.Cube, foot + Vector3.up * 0.8f, turn, new Vector3(0.9f, 0.32f, 0.04f), skin.siteWhite, false);
        }

        /// <summary>Two water-filled plastic barriers in the dimension's colour, with white reflective strips, caution tape above.</summary>
        static void PlasticBarriers(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, int key, Skin skin)
        {
            float unit = (c - 0.5f) / 2f;
            foreach (float s in new[] { -0.5f, 0.5f })
            {
                var p = foot + along * (s * unit);
                Prop("PlasticBarrier", parent, PrimitiveType.Cube, p + Vector3.up * 0.28f, Quaternion.identity, SiteLong(alongX, unit - 0.04f, 0.56f, 0.46f), skin.siteColor);
                Prop("PlasticBarrierTop", parent, PrimitiveType.Cube, p + Vector3.up * 0.74f, Quaternion.identity, SiteLong(alongX, unit - 0.04f, 0.38f, 0.26f), skin.siteColor);
                Prop("Reflector", parent, PrimitiveType.Cube, p + Vector3.up * 0.82f, Quaternion.identity, SiteLong(alongX, unit - 0.1f, 0.08f, 0.275f), skin.siteWhite, false);
                Prop("FillCap", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.95f, Quaternion.identity, new Vector3(0.1f, 0.02f, 0.1f), skin.siteWhite);
            }
            // Delineator posts at the ends, with tape strung between them.
            var a = foot - along * (c / 2f - 0.35f);
            var b = foot + along * (c / 2f - 0.35f);
            foreach (var p in new[] { a, b })
            {
                Prop("Delineator", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.65f, Quaternion.identity, new Vector3(0.07f, 0.65f, 0.07f), skin.siteColor);
                Prop("DelineatorBand", parent, PrimitiveType.Cylinder, p + Vector3.up * 1.1f, Quaternion.identity, new Vector3(0.075f, 0.05f, 0.075f), skin.siteWhite, false);
            }
            Tape(parent, a + Vector3.up * 1.22f, b + Vector3.up * 1.22f, 0.07f, skin);
        }

        /// <summary>Grey concrete jersey barriers with a painted band in the dimension's colour; stakes and sagging tape along the top.</summary>
        static void ConcreteBarriers(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, int key, Skin skin)
        {
            float len = c - 0.5f;
            Prop("JerseyBase", parent, PrimitiveType.Cube, foot + Vector3.up * 0.17f, Quaternion.identity, SiteLong(alongX, len, 0.34f, 0.6f), skin.siteConcrete);
            Prop("JerseyMid", parent, PrimitiveType.Cube, foot + Vector3.up * 0.55f, Quaternion.identity, SiteLong(alongX, len, 0.44f, 0.34f), skin.siteConcrete);
            Prop("JerseyTop", parent, PrimitiveType.Cube, foot + Vector3.up * 0.84f, Quaternion.identity, SiteLong(alongX, len, 0.14f, 0.22f), skin.siteConcrete);
            Prop("JerseyBand", parent, PrimitiveType.Cube, foot + Vector3.up * 0.58f, Quaternion.identity, SiteLong(alongX, len, 0.14f, 0.355f), skin.sitePaint, false);
            if (key % 2 == 0)
            {
                // Rebar stakes with safety caps in the dimension's colour, and tape tied between them.
                var a = foot - along * (len / 2f - 0.2f) + normal * 0.05f;
                var b = foot + along * (len / 2f - 0.2f) + normal * 0.05f;
                foreach (var p in new[] { a, b })
                {
                    Prop("Stake", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.6f, Quaternion.identity, new Vector3(0.025f, 0.6f, 0.025f), skin.siteRust);
                    Prop("StakeCap", parent, SmallBall, p + Vector3.up * 1.22f, Quaternion.identity, Vector3.one * 0.09f, skin.siteColor);
                }
                Tape(parent, a + Vector3.up * 1.12f, b + Vector3.up * 1.12f, 0.12f, skin);
            }
        }

        /// <summary>Plywood hoarding painted in the dimension's colour, with a white top board, timber posts and warning signs on both faces.</summary>
        static void Hoarding(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, int key, Skin skin)
        {
            const float hh = 2.3f;
            Prop("Hoarding", parent, PrimitiveType.Cube, foot + Vector3.up * (hh / 2f), Quaternion.identity, SiteLong(alongX, c, hh, 0.06f), skin.sitePaint);
            Prop("HoardingCap", parent, PrimitiveType.Cube, foot + Vector3.up * (hh - 0.06f), Quaternion.identity, SiteLong(alongX, c, 0.12f, 0.075f), skin.siteWhite);
            Prop("HoardingSkirt", parent, PrimitiveType.Cube, foot + Vector3.up * 0.08f, Quaternion.identity, SiteLong(alongX, c, 0.16f, 0.075f), skin.siteWood);
            foreach (float s in new[] { -0.33f, 0.33f })
                Prop("HoardingPost", parent, PrimitiveType.Cube, foot + along * (s * c) + Vector3.up * (hh / 2f), Quaternion.identity, SiteLong(alongX, 0.1f, hh, 0.1f), skin.siteWood);
            for (int side = -1; side <= 1; side += 2)
            {
                if ((key >> (side > 0 ? 1 : 2)) % 2 == 0) continue;
                // (A quad shows its back to the way it faces: turned like this, its printed side faces out from this face.)
                Prop("Sign", parent, PrimitiveType.Quad, foot + normal * (side * 0.04f) + along * ((key % 3 - 1) * 0.6f) + Vector3.up * 1.4f,
                    Quaternion.LookRotation(-normal * side), new Vector3(0.7f, 0.5f, 1f), skin.siteSign, false);
            }
        }

        /// <summary>Two striped A-frame barricades (boards in the dimension's colour with white chevrons) with amber lamps, tape between them.</summary>
        static void Barricades(Transform parent, Vector3 foot, Vector3 along, Vector3 normal, bool alongX, float c, int key, Skin skin)
        {
            float unit = (c - 0.6f) / 2f;
            foreach (float s in new[] { -0.5f, 0.5f })
            {
                var p = foot + along * (s * unit);
                // Legs: an A-frame at each end.
                foreach (float e in new[] { -0.45f, 0.45f })
                    foreach (float f in new[] { -1f, 1f })
                        Prop("BarricadeLeg", parent, PrimitiveType.Cube, p + along * (e * unit) + normal * (f * 0.18f) + Vector3.up * 0.55f,
                            Quaternion.AngleAxis(f * 14f, alongX ? Vector3.right : Vector3.back) * (alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f)),
                            new Vector3(0.06f, 1.12f, 0.04f), skin.siteWood);
                foreach (float y in new[] { 1.0f, 0.55f })
                {
                    Prop("BarricadeBoard", parent, PrimitiveType.Cube, p + Vector3.up * y, Quaternion.identity, SiteLong(alongX, unit - 0.05f, 0.2f, 0.05f), skin.siteColor);
                    // White chevrons across the board.
                    for (int k = -2; k <= 2; k++)
                    {
                        var roll = Quaternion.AngleAxis(45f, normal) * (alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f));
                        Prop("Chevron", parent, PrimitiveType.Cube, p + along * (k * (unit - 0.1f) / 5f) + Vector3.up * y, roll, new Vector3(0.05f, 0.24f, 0.055f), skin.siteWhite, false);
                    }
                }
                Prop("LampPost", parent, PrimitiveType.Cylinder, p + Vector3.up * 1.17f, Quaternion.identity, new Vector3(0.025f, 0.07f, 0.025f), skin.siteRubber);
                Prop("Lamp", parent, SmallBall, p + Vector3.up * 1.27f, Quaternion.identity, new Vector3(0.14f, 0.12f, 0.14f), skin.siteLamp, false);
            }
            Tape(parent, foot - along * (c / 2f - 0.25f) + Vector3.up * 1.1f, foot + along * (c / 2f - 0.25f) + Vector3.up * 1.1f, 0.15f, skin);
        }

        /// <summary>Two or three traffic cones (the dimension's colour, a white band, a black base).</summary>
        static void Cones(Transform parent, Vector3 spot, Vector3 outN, Vector3 along, int key, Skin skin)
        {
            int count = 2 + key / 13 % 2;
            for (int k = 0; k < count; k++)
            {
                var p = spot + along * ((k - (count - 1) / 2f) * 0.5f) + outN * (Rand01(key, 20 + k) * 0.25f);
                bool fallen = Rand01(key, 30 + k) < 0.15f;
                var rot = fallen ? Quaternion.LookRotation(along) * Quaternion.Euler(80f, 0f, 0f) : Quaternion.identity;
                var up = rot * Vector3.up;
                var b = p + (fallen ? Vector3.up * 0.15f : Vector3.zero);
                Prop("ConeBase", parent, PrimitiveType.Cube, b + up * 0.015f, rot, new Vector3(0.36f, 0.03f, 0.36f), skin.siteRubber);
                Prop("Cone", parent, Cone, b + up * 0.03f, rot, new Vector3(0.15f, 0.68f, 0.15f), skin.siteColor);
                Prop("ConeBand", parent, PrimitiveType.Cylinder, b + up * 0.38f, rot, new Vector3(0.155f, 0.045f, 0.155f), skin.siteWhite, false);
            }
        }

        /// <summary>A small stack of wooden pallets.</summary>
        static void Pallets(Transform parent, Vector3 p, Vector3 along, int key, Skin skin)
        {
            int count = 1 + key / 13 % 4;
            var rot = Quaternion.LookRotation(along) * Quaternion.Euler(0f, (Rand01(key, 3) - 0.5f) * 20f, 0f);
            for (int k = 0; k < count; k++)
            {
                var b = p + Vector3.up * (k * 0.15f);
                Prop("PalletDeck", parent, PrimitiveType.Cube, b + Vector3.up * 0.12f, rot, new Vector3(0.8f, 0.03f, 1.0f), skin.siteWood);
                foreach (float x in new[] { -0.34f, 0f, 0.34f })
                    Prop("PalletBlock", parent, PrimitiveType.Cube, b + rot * new Vector3(x, 0.05f, 0f), rot, new Vector3(0.1f, 0.1f, 1.0f), skin.siteWood);
            }
        }

        /// <summary>A bundle of rusty rebar lying on timber bearers, with safety caps on the ends.</summary>
        static void Rebar(Transform parent, Vector3 p, Vector3 along, int key, Skin skin)
        {
            var lie = Quaternion.FromToRotation(Vector3.up, along);
            foreach (float s in new[] { -0.6f, 0.6f })
                Prop("Bearer", parent, PrimitiveType.Cube, p + along * s + Vector3.up * 0.04f, Quaternion.LookRotation(along), new Vector3(0.45f, 0.08f, 0.08f), skin.siteWood);
            for (int k = 0; k < 7; k++)
            {
                var b = p + Vector3.Cross(along, Vector3.up) * ((k % 4 - 1.5f) * 0.05f) + Vector3.up * (0.1f + (k / 4) * 0.04f);
                Prop("Rebar", parent, PrimitiveType.Cylinder, b, lie, new Vector3(0.022f, 0.9f, 0.022f), skin.siteRust, false);
                if (k % 2 == 0) Prop("RebarCap", parent, SmallBall, b + along * 0.9f, Quaternion.identity, Vector3.one * 0.05f, skin.siteColor, false);
            }
        }

        /// <summary>A wheelbarrow: a steel tray in the dimension's colour on one wheel, with two handles.</summary>
        static void Wheelbarrow(Transform parent, Vector3 p, Vector3 along, int key, Skin skin)
        {
            var rot = Quaternion.LookRotation(along) * Quaternion.Euler(0f, (Rand01(key, 4) - 0.5f) * 50f, 0f);
            Prop("BarrowTray", parent, PrimitiveType.Cube, p + rot * new Vector3(0f, 0.42f, 0f), rot * Quaternion.Euler(-6f, 0f, 0f), new Vector3(0.6f, 0.25f, 0.75f), skin.sitePaint);
            Prop("BarrowLoad", parent, SmallBall, p + rot * new Vector3(0f, 0.55f, 0f), rot, new Vector3(0.5f, 0.12f, 0.6f), skin.siteGravel, false);
            Prop("BarrowWheel", parent, PrimitiveType.Cylinder, p + rot * new Vector3(0f, 0.16f, 0.45f), rot * Quaternion.Euler(0f, 0f, 90f), new Vector3(0.3f, 0.05f, 0.3f), skin.siteRubber);
            foreach (float x in new[] { -0.24f, 0.24f })
            {
                Prop("BarrowHandle", parent, PrimitiveType.Cylinder, p + rot * new Vector3(x, 0.4f, -0.45f), rot * Quaternion.Euler(80f, 0f, 0f), new Vector3(0.035f, 0.42f, 0.035f), skin.siteSteel);
                Prop("BarrowLeg", parent, PrimitiveType.Cylinder, p + rot * new Vector3(x, 0.15f, -0.2f), Quaternion.identity, new Vector3(0.03f, 0.15f, 0.03f), skin.siteSteel);
            }
        }

        /// <summary>A heap of gravel.</summary>
        static void GravelPile(Transform parent, Vector3 p, int key, Skin skin)
        {
            float r = 0.45f + Rand01(key, 5) * 0.25f;
            Prop("Gravel", parent, Cone, p, Quaternion.Euler(0f, Rand01(key, 6) * 360f, 0f), new Vector3(r, r * 0.8f, r * 0.9f), skin.siteGravel);
            Prop("GravelSpill", parent, SmallBall, p + Vector3.up * 0.02f, Quaternion.identity, new Vector3(r * 2.4f, 0.06f, r * 2.2f), skin.siteGravel, false);
        }

        /// <summary>A short stack of plastic drainage pipes on the ground.</summary>
        static void Pipes(Transform parent, Vector3 p, Vector3 along, int key, Skin skin)
        {
            var lie = Quaternion.FromToRotation(Vector3.up, along);
            var across = Vector3.Cross(along, Vector3.up);
            int count = 3 + key / 13 % 3;
            for (int k = 0; k < count; k++)
            {
                int row = k < 3 ? 0 : 1;
                float x = row == 0 ? (k - 1) * 0.22f : (k - 3.5f) * 0.22f;
                Prop("Pipe", parent, PrimitiveType.Cylinder, p + across * x + Vector3.up * (0.11f + row * 0.19f), lie, new Vector3(0.21f, 0.75f, 0.21f), skin.sitePipe);
                Prop("PipeEnd", parent, PrimitiveType.Cylinder, p + across * x + along * 0.75f + Vector3.up * (0.11f + row * 0.19f), lie, new Vector3(0.15f, 0.01f, 0.15f), skin.siteRubber, false);
            }
        }

        /// <summary>A work light on a tripod, its lamp panel glowing.</summary>
        static void WorkLight(Transform parent, Vector3 p, Vector3 outN, Skin skin)
        {
            for (int k = 0; k < 3; k++)
            {
                var dir = Quaternion.Euler(0f, k * 120f, 0f) * Vector3.forward;
                Prop("TripodLeg", parent, PrimitiveType.Cylinder, p + dir * 0.18f + Vector3.up * 0.55f, Quaternion.AngleAxis(-15f, Vector3.Cross(Vector3.up, dir)), new Vector3(0.03f, 0.57f, 0.03f), skin.siteSteel);
            }
            Prop("LightMast", parent, PrimitiveType.Cylinder, p + Vector3.up * 1.4f, Quaternion.identity, new Vector3(0.04f, 0.35f, 0.04f), skin.siteSteel);
            var face = Quaternion.LookRotation(-outN) * Quaternion.Euler(15f, 0f, 0f);
            Prop("LightHousing", parent, PrimitiveType.Cube, p + Vector3.up * 1.8f, face, new Vector3(0.42f, 0.32f, 0.12f), skin.sitePaint);
            Prop("LightPanel", parent, PrimitiveType.Cube, p + Vector3.up * 1.8f + face * new Vector3(0f, 0f, 0.065f), face, new Vector3(0.36f, 0.26f, 0.01f), skin.siteLamp, false);
        }

        /// <summary>A folding "men at work" sign standing on the ground.</summary>
        static void WorkSign(Transform parent, Vector3 p, Vector3 outN, Vector3 along, Skin skin)
        {
            var face = Quaternion.LookRotation(-outN);
            Prop("SignBoard", parent, PrimitiveType.Quad, p + Vector3.up * 0.75f + outN * 0.12f, face * Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.6f, 0.6f, 1f), skin.siteSign, false);
            Prop("SignBack", parent, PrimitiveType.Cube, p + Vector3.up * 0.72f, face * Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.62f, 0.65f, 0.03f), skin.siteSteel);
            Prop("SignLeg", parent, PrimitiveType.Cube, p + Vector3.up * 0.45f - outN * 0.2f, face * Quaternion.Euler(20f, 0f, 0f), new Vector3(0.05f, 0.9f, 0.03f), skin.siteSteel);
        }

        /// <summary>Round the maze: a hoarding fence round the site, a tower crane, site trailers, portable toilets, beams and mounds.</summary>
        static void BuildSiteOutside(Transform parent, MazeLayout maze, Skin skin)
        {
            float half = maze.HalfExtent, ring = PerimeterRing(maze);
            const float fh = 2.6f;
            // The site hoarding, all the way round.
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward;
                float length = ring * 2f;
                Prop("SiteHoarding", parent, PrimitiveType.Cube, outward * ring + Vector3.up * (fh / 2f), rot, new Vector3(length, fh, 0.1f), skin.sitePaint, false);
                Prop("SiteHoardingCap", parent, PrimitiveType.Cube, outward * ring + Vector3.up * (fh - 0.07f), rot, new Vector3(length, 0.14f, 0.12f), skin.siteWhite, false);
                for (int k = -3; k <= 3; k++)
                    Prop("SiteSign", parent, PrimitiveType.Quad, outward * (ring - 0.07f) + rot * Vector3.right * (k * length / 7.5f) + Vector3.up * 1.5f,
                        Quaternion.LookRotation(outward), new Vector3(1.1f, 0.8f, 1f), skin.siteSign, false);
            }

            // Tower crane: a lattice mast at one corner, the jib reaching out over the maze.
            var cBase = new Vector3(half + 6f, 0f, half + 6f);
            const float mastH = 26f, mastW = 1.6f, bay = 2f;
            Prop("CraneFooting", parent, PrimitiveType.Cube, cBase + Vector3.up * 0.4f, Quaternion.identity, new Vector3(4f, 0.8f, 4f), skin.siteConcrete);
            for (int cx = -1; cx <= 1; cx += 2)
            for (int cz = -1; cz <= 1; cz += 2)
                Prop("MastChord", parent, PrimitiveType.Cylinder, cBase + new Vector3(cx * mastW / 2f, mastH / 2f, cz * mastW / 2f), Quaternion.identity, new Vector3(0.14f, mastH / 2f, 0.14f), skin.siteColor);
            for (int b = 0; b < Mathf.RoundToInt(mastH / bay); b++)
                for (int f = 0; f < 4; f++)
                {
                    var faceRot = Quaternion.Euler(0f, f * 90f, 0f);
                    var faceOut = faceRot * Vector3.forward * (mastW / 2f);
                    var a = cBase + faceOut + faceRot * Vector3.right * (-mastW / 2f) + Vector3.up * (b * bay);
                    var d = cBase + faceOut + faceRot * Vector3.right * (mastW / 2f) + Vector3.up * ((b + 1) * bay);
                    Strut(parent, a, d, 0.07f, skin.siteColor);
                    Strut(parent, a, a + faceRot * Vector3.right * mastW, 0.06f, skin.siteColor);
                }
            // Slewing unit, cab, the jib (over the maze) and the counter-jib with its weights.
            var top = cBase + Vector3.up * mastH;
            var jibDir = (-cBase).normalized; jibDir.y = 0f; jibDir.Normalize();
            var jibRot = Quaternion.LookRotation(jibDir);
            Prop("Slew", parent, PrimitiveType.Cylinder, top + Vector3.up * 0.3f, Quaternion.identity, new Vector3(2f, 0.3f, 2f), skin.siteSteel);
            Prop("CraneCab", parent, PrimitiveType.Cube, top + Vector3.up * 1.2f + jibRot * new Vector3(1.1f, 0f, 0.9f), jibRot, new Vector3(1.2f, 1.4f, 1.4f), skin.siteWhite);
            Prop("CraneCabGlass", parent, PrimitiveType.Cube, top + Vector3.up * 1.3f + jibRot * new Vector3(1.1f, 0f, 1.62f), jibRot, new Vector3(1.0f, 0.8f, 0.04f), skin.siteGlass, false);
            Prop("CraneTower", parent, Cone, top + Vector3.up * 0.6f, jibRot, new Vector3(0.9f, 6f, 0.9f), skin.siteColor);
            float jibLen = Mathf.Min(34f, half * 1.9f + 6f), cjLen = 12f;
            var jibBase = top + Vector3.up * 1.2f;
            for (int side = -1; side <= 1; side += 2)
            {
                var off = jibRot * Vector3.right * (side * 0.6f);
                Strut(parent, jibBase + off, jibBase + off + jibDir * jibLen, 0.1f, skin.siteColor);           // bottom chords
                Strut(parent, jibBase + off, jibBase + off - jibDir * cjLen, 0.1f, skin.siteColor);           // counter-jib rails
            }
            var apex = jibBase + Vector3.up * 1.2f;
            Strut(parent, apex, apex + jibDir * jibLen, 0.09f, skin.siteColor);                                   // top chord
            int bays = Mathf.RoundToInt(jibLen / 1.6f);
            for (int b = 0; b < bays; b++)
            {
                float z0 = b * jibLen / bays, z1 = (b + 1) * jibLen / bays;
                for (int side = -1; side <= 1; side += 2)
                {
                    var off = jibRot * Vector3.right * (side * 0.6f);
                    Strut(parent, jibBase + off + jibDir * z0, apex + jibDir * z1, 0.05f, skin.siteColor);
                }
            }
            Strut(parent, top + Vector3.up * 6.6f, apex + jibDir * (jibLen * 0.7f), 0.04f, skin.siteSteel);       // pendant ties
            Strut(parent, top + Vector3.up * 6.6f, jibBase - jibDir * cjLen, 0.04f, skin.siteSteel);
            for (int k = 0; k < 4; k++)
                Prop("Counterweight", parent, PrimitiveType.Cube, jibBase - jibDir * (cjLen - 1.2f - k * 0.9f) + Vector3.down * 0.9f, jibRot, new Vector3(2f, 1.6f, 0.8f), skin.siteConcrete);
            // The trolley and hook hanging partway out along the jib.
            var trolley = jibBase + jibDir * (jibLen * 0.55f);
            Prop("Trolley", parent, PrimitiveType.Cube, trolley + Vector3.down * 0.2f, jibRot, new Vector3(1.0f, 0.3f, 0.8f), skin.siteSteel);
            Strut(parent, trolley + Vector3.down * 0.3f, trolley + Vector3.down * 14f, 0.03f, skin.siteRubber);
            Prop("HookBlock", parent, PrimitiveType.Cube, trolley + Vector3.down * 14.4f, jibRot, new Vector3(0.5f, 0.7f, 0.3f), skin.siteColor);
            Prop("Hook", parent, Torus, trolley + Vector3.down * 15f, Quaternion.Euler(90f, 0f, 0f) * jibRot, Vector3.one * 0.2f, skin.siteSteel);

            // Site trailers, portable toilets, a stack of steel beams and dirt mounds outside the maze.
            var rng = new System.Random(4471);
            float R() => (float)rng.NextDouble();
            for (int k = 0; k < 2; k++)
            {
                var p = new Vector3(-half - 7f, 0f, (k - 0.5f) * 9f);
                Prop("Trailer", parent, PrimitiveType.Cube, p + Vector3.up * 1.6f, Quaternion.Euler(0f, 90f, 0f), new Vector3(7f, 2.6f, 3f), skin.siteWhite);
                Prop("TrailerStripe", parent, PrimitiveType.Cube, p + Vector3.up * 2.3f, Quaternion.Euler(0f, 90f, 0f), new Vector3(7.05f, 0.25f, 3.05f), skin.sitePaint, false);
                Prop("TrailerSkirt", parent, PrimitiveType.Cube, p + Vector3.up * 0.15f, Quaternion.Euler(0f, 90f, 0f), new Vector3(6.6f, 0.3f, 2.8f), skin.siteRubber);
                for (int w = -1; w <= 1; w += 2)
                    Prop("TrailerWindow", parent, PrimitiveType.Cube, p + new Vector3(1.53f, 1.8f, w * 1.6f), Quaternion.identity, new Vector3(0.04f, 0.8f, 1.2f), skin.siteGlass, false);
                Prop("TrailerDoor", parent, PrimitiveType.Cube, p + new Vector3(1.53f, 1.35f, 0f), Quaternion.identity, new Vector3(0.05f, 2f, 0.9f), skin.siteSteel, false);
                Prop("TrailerSteps", parent, PrimitiveType.Cube, p + new Vector3(2.0f, 0.2f, 0f), Quaternion.identity, new Vector3(0.9f, 0.4f, 1f), skin.siteSteel);
            }
            for (int k = 0; k < 3; k++)
            {
                var p = new Vector3((k - 1) * 1.6f, 0f, -half - 6.5f);
                Prop("Toilet", parent, PrimitiveType.Cube, p + Vector3.up * 1.15f, Quaternion.identity, new Vector3(1.2f, 2.3f, 1.2f), skin.sitePaint);
                Prop("ToiletRoof", parent, PrimitiveType.Cube, p + Vector3.up * 2.35f, Quaternion.identity, new Vector3(1.3f, 0.12f, 1.3f), skin.siteWhite);
                Prop("ToiletDoor", parent, PrimitiveType.Cube, p + new Vector3(0f, 1.1f, 0.61f), Quaternion.identity, new Vector3(0.9f, 1.9f, 0.03f), skin.siteWhite, false);
            }
            var beams = new Vector3(half + 7f, 0f, -half + 2f);
            for (int k = 0; k < 6; k++)
                Prop("SteelBeam", parent, PrimitiveType.Cube, beams + new Vector3((k % 3 - 1) * 0.5f, 0.2f + (k / 3) * 0.35f, 0f), Quaternion.identity, new Vector3(0.3f, 0.3f, 7f), skin.siteRust);
            // Dirt mounds: clear of the crane, trailers, toilets, beams, floodlights and each other.
            var space = new Spacing();
            space.Add(cBase, 3f);
            for (int k = 0; k < 2; k++)
                for (int e = -1; e <= 1; e += 2) space.Add(new Vector3(-half - 7f, 0f, (k - 0.5f) * 9f + e * 2f), 2.6f);
            space.Add(new Vector3(0f, 0f, -half - 6.5f), 2.8f);
            for (int e = -1; e <= 1; e++) space.Add(beams + new Vector3(0f, 0f, e * 2.5f), 1.5f);
            for (int s = 1; s < 4; s++)
            {
                var dir = Quaternion.Euler(0f, 45f + s * 90f, 0f) * Vector3.forward;
                space.Add(new Vector3(Mathf.Sign(dir.x), 0f, Mathf.Sign(dir.z)) * (ring - 2.5f), 1.6f);
            }
            // The whole yard inside the hoarding is used (more of everything round a bigger maze).
            float inner = half + 3f, outer = ring - 1f;
            // A dump truck parked out of the way, when there's room: cab, tipper body, six wheels.
            if (space.InYard(rng, inner + 2f, outer, 4.2f, out var truck, gap: 1f))
            {
                var rot = Quaternion.Euler(0f, Mathf.Abs(truck.x) > Mathf.Abs(truck.z) ? 0f : 90f, 0f) * Quaternion.Euler(0f, R() < 0.5f ? 0f : 180f, 0f);
                Prop("TruckChassis", parent, PrimitiveType.Cube, truck + Vector3.up * 0.75f, rot, new Vector3(2.3f, 0.4f, 7f), skin.siteSteel);
                Prop("TruckCab", parent, PrimitiveType.Cube, truck + rot * new Vector3(0f, 1.9f, 2.6f), rot, new Vector3(2.3f, 1.9f, 1.8f), skin.siteColor);
                Prop("TruckGlass", parent, PrimitiveType.Cube, truck + rot * new Vector3(0f, 2.3f, 3.51f), rot, new Vector3(2.0f, 0.8f, 0.02f), skin.siteGlass, false);
                Prop("TruckTipper", parent, PrimitiveType.Cube, truck + rot * new Vector3(0f, 1.9f, -1.0f), rot * Quaternion.Euler(-8f, 0f, 0f), new Vector3(2.4f, 1.5f, 4.6f), skin.siteColor);
                Prop("TruckLoad", parent, SmallBall, truck + rot * new Vector3(0f, 2.75f, -1.1f), rot, new Vector3(2.1f, 0.6f, 4.1f), skin.siteGravel, false);
                foreach (float s in new[] { -1f, 1f })
                    foreach (float z in new[] { -2.5f, -1.3f, 2.4f })
                        Prop("TruckWheel", parent, PrimitiveType.Cylinder, truck + rot * new Vector3(s * 1.05f, 0.55f, z), rot * Quaternion.Euler(0f, 0f, 90f), new Vector3(1.1f, 0.2f, 1.1f), skin.siteRubber);
            }
            // Skip bins: open steel boxes, sloped ends, full of rubble.
            int skips = CountForYard(inner, outer, 0.04f, 2);
            for (int k = 0; k < skips; k++)
            {
                if (!space.InYard(rng, inner, outer, 2.2f, out var p, gap: 0.8f)) continue;
                var rot = Quaternion.Euler(0f, R() * 180f, 0f);
                Prop("Skip", parent, PrimitiveType.Cube, p + Vector3.up * 0.65f, rot, new Vector3(1.9f, 1.3f, 3.6f), skin.sitePaint);
                Prop("SkipLoad", parent, SmallBall, p + Vector3.up * 1.3f, rot, new Vector3(1.6f, 0.5f, 3.1f), skin.siteGravel, false);
            }
            // Big material stacks: pallets of concrete blocks, and big concrete pipes lying side by side.
            int stacks = CountForYard(inner, outer, 0.12f, 4);
            for (int k = 0; k < stacks; k++)
            {
                if (!space.InYard(rng, inner, outer, 2.4f, out var p, gap: 0.8f)) continue;
                var rot = Quaternion.Euler(0f, R() < 0.5f ? 0f : 90f, 0f) * Quaternion.Euler(0f, (R() - 0.5f) * 10f, 0f);
                if (k % 2 == 0)
                {
                    int cubes = 2 + k % 3;
                    for (int c = 0; c < cubes; c++)
                    {
                        var b = p + rot * new Vector3((c % 2 - 0.5f) * 1.4f, 0f, (c / 2 - 0.5f) * 1.4f);
                        float tall = 0.8f + R() * 0.5f;
                        Prop("BlockPallet", parent, PrimitiveType.Cube, b + Vector3.up * 0.07f, rot, new Vector3(1.25f, 0.14f, 1.25f), skin.siteWood);
                        Prop("BlockStack", parent, PrimitiveType.Cube, b + Vector3.up * (0.14f + tall / 2f), rot, new Vector3(1.15f, tall, 1.15f), skin.siteConcrete);
                        Prop("BlockWrap", parent, PrimitiveType.Cube, b + Vector3.up * (0.14f + tall * 0.6f), rot, new Vector3(1.17f, 0.06f, 1.17f), skin.siteColor, false);
                    }
                }
                else
                {
                    var lie = rot * Quaternion.Euler(90f, 0f, 0f);
                    for (int c = 0; c < 3; c++)
                        Prop("ConcretePipe", parent, PrimitiveType.Cylinder, p + rot * new Vector3((c - 1) * 1.05f, 0.5f, 0f), lie, new Vector3(1f, 1.6f, 1f), skin.siteConcrete);
                    Prop("ConcretePipe", parent, PrimitiveType.Cylinder, p + rot * new Vector3(0.52f, 1.38f, 0f), lie, new Vector3(1f, 1.6f, 1f), skin.siteConcrete);
                }
            }
            // Dirt and gravel mounds.
            int mounds = CountForYard(inner, outer, 0.18f, 7);
            for (int k = 0; k < mounds; k++)
            {
                float r = 1.5f + R() * 2f;
                if (!space.InYard(rng, inner, outer, r, out var p, y: -0.1f, gap: 0.5f)) continue;
                Prop("Mound", parent, Cone, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(r, r * 0.6f, r * 0.8f), k % 2 == 0 ? skin.siteDirt : skin.siteGravel);
            }
            // Stacks of materials and small gear: pallets, rebar, pipes, gravel, wheelbarrows, cones, work lights.
            int gear = CountForYard(inner, outer, 0.45f, 10);
            for (int k = 0; k < gear; k++)
            {
                if (!space.InYard(rng, inner, outer, 1.0f, out var p, gap: 0.6f)) continue;
                int key = Hash(k + 8300);
                var along = Quaternion.Euler(0f, R() * 360f, 0f) * Vector3.forward;
                switch (k % 7)
                {
                    case 0: Pallets(parent, p, along, key, skin); break;
                    case 1: Rebar(parent, p, along, key, skin); break;
                    case 2: Pipes(parent, p, along, key, skin); break;
                    case 3: GravelPile(parent, p, key, skin); break;
                    case 4: Wheelbarrow(parent, p, along, key, skin); break;
                    case 5: Cones(parent, p, Vector3.Cross(along, Vector3.up), along, key, skin); break;
                    default: WorkLight(parent, p, new Vector3(p.x, 0f, p.z).normalized, skin); break; // (lamp faces the maze)
                }
            }
            // Floodlight towers at the corners of the site.
            for (int s = 0; s < 4; s++)
            {
                if (s == 0) continue; // (the crane has that corner)
                var dir = Quaternion.Euler(0f, 45f + s * 90f, 0f) * Vector3.forward;
                var b = new Vector3(Mathf.Sign(dir.x), 0f, Mathf.Sign(dir.z)) * (ring - 2.5f);
                Prop("LightTowerBase", parent, PrimitiveType.Cube, b + Vector3.up * 0.5f, Quaternion.identity, new Vector3(1.6f, 1f, 2.4f), skin.sitePaint);
                Prop("LightTowerMast", parent, PrimitiveType.Cylinder, b + Vector3.up * 4.5f, Quaternion.identity, new Vector3(0.2f, 3.5f, 0.2f), skin.siteSteel);
                Prop("LightTowerHead", parent, PrimitiveType.Cube, b + Vector3.up * 8.2f, Quaternion.LookRotation(-new Vector3(b.x, 0f, b.z)) * Quaternion.Euler(25f, 0f, 0f), new Vector3(1.8f, 0.8f, 0.3f), skin.siteSteel);
            }
        }

        /// <summary>A straight bar from a to b (a lattice member, a rope).</summary>
        static void Strut(Transform parent, Vector3 a, Vector3 b, float width, Material mat)
        {
            var d = b - a;
            Prop("Strut", parent, PrimitiveType.Cylinder, (a + b) / 2f, Quaternion.FromToRotation(Vector3.up, d), new Vector3(width, d.magnitude / 2f, width), mat, false);
        }
    }
}
