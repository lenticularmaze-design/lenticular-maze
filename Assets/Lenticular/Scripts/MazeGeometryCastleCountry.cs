using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The Castle's countryside: four dirt roads running out from the middle of each side of the
    /// castle, peasant villages along them (timber-framed, whitewashed cottages under thatch, a
    /// well, haystacks and a hay cart), horse stables with fenced paddocks and horses, farmland of
    /// wheat, green crops and ploughed soil divided by hedges, windmills, and orchards and woods out
    /// to the edge of the zoomed-out view. All in the castle's watercolour, washed from the palette.
    ///
    /// The countryside is the same in every dimension (only its colours change), so it's combined
    /// once per maze size and each dimension shows the shared meshes with its own materials.
    /// </summary>
    public static partial class MazeGeometry
    {
        const float CountryY = -0.05f; // the top of the painted grounds

        sealed class CastleCountry
        {
            public float half;
            public string gates;   // where the four roads meet the castle (a shaped maze changes it)
            public readonly List<Paddock> paddocks = new List<Paddock>();   // where the horses live (they move, so each dimension gets its own)
            public Skin builtWith;
            public readonly List<(Mesh mesh, Material mat, bool shadows, Vector3 pos, Quaternion rot, Vector3 scale)> parts = new List<(Mesh, Material, bool, Vector3, Quaternion, Vector3)>();
        }

        /// <summary>A stable's paddock: the ground its horses may roam (a rectangle round a centre, turned), and where each starts.</summary>
        struct Paddock
        {
            public Vector3 centre; public Quaternion face; public Vector2 half;
            public Vector2[] spots; public float[] yaws;
        }

        static readonly List<Paddock> s_paddocks = new List<Paddock>();   // (filled as the countryside is built)
        static CastleCountry s_castleCountry;
        static readonly List<Mesh> s_countryTemp = new List<Mesh>(); // road ribbons, freed once combined

        // (Play mode can start without reloading scripts: drop the shared meshes from the last session, which Unity has destroyed.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCastleCountry()
        {
            s_castleCountry = null;
            s_countryTemp.Clear();
            s_paddocks.Clear();
        }

        /// <summary>The countryside's materials, in a fixed order (so one dimension's can be swapped for another's).</summary>
        static Material[] CountryMaterials(Skin s) => new[]
        {
            s.castleThatch, s.castlePlaster, s.castleTimber, s.castleRoad, s.castleWheat, s.castleCrop,
            s.castleSoil, s.castleLeaf, s.castleHorse, s.castleStone, s.castleTower, s.banner1, s.banner2,
            s.castleGold, s.castleIron, s.castleGoldDark, s.castleGuardCloth, s.castleGuardPlume, s.castleSteel, s.castleDoor, s.castleGateStone,
        };

        static bool Alive(CastleCountry cache)
        {
            if (cache == null || cache.builtWith == null || cache.builtWith.castleThatch == null) return false;
            foreach (var (mesh, mat, _, _, _, _) in cache.parts) if (mesh == null || mat == null) return false;
            return true;
        }

        /// <summary>Show the countryside round this dimension's castle (built once per maze size, then shared).</summary>
        public static void AddCastleCountryside(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = s_castleCountry;
                string gates = GateKey(maze) + "#" + FootprintKey(maze);   // (and the outline: the ring road follows it)
                if (!Alive(cache) || !Mathf.Approximately(cache.half, maze.HalfExtent) || cache.gates != gates)
                {
                    if (cache != null) foreach (var p in cache.parts) if (p.mesh != null) Object.Destroy(p.mesh);
                    cache = new CastleCountry { half = maze.HalfExtent, gates = gates, builtWith = skin };
                    var outer = s_batch;
                    s_batch = new DecorBatch();
                    var temp = new GameObject("CastleCountryBuild").transform;
                    temp.SetParent(parent, false);
                    s_paddocks.Clear();
                    try { BuildCastleCountry(temp, maze, skin); }
                    finally
                    {
                        cache.paddocks.AddRange(s_paddocks);
                        s_paddocks.Clear();
                        EndDecorBatch(temp);
                        s_batch = outer;
                        foreach (var m in s_countryTemp) if (m != null) Object.Destroy(m);
                        s_countryTemp.Clear();
                    }
                    foreach (Transform child in temp)
                    {
                        var r = child.GetComponent<MeshRenderer>();
                        if (r == null) continue;
                        var mesh = child.GetComponent<MeshFilter>().sharedMesh;
                        s_meshes.Remove(mesh); // (kept by the cache instead of freed with the maze)
                        cache.parts.Add((mesh, r.sharedMaterial, r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off, child.localPosition, child.localRotation, child.localScale));
                    }
                    Object.Destroy(temp.gameObject);
                    s_castleCountry = cache;
                }

                var from = CountryMaterials(cache.builtWith);
                var to = CountryMaterials(skin);
                Material Recolour(Material m) { int i = System.Array.IndexOf(from, m); return i >= 0 ? to[i] : m; }
                var holder = new GameObject("Countryside") { layer = layer };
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

                // The horses in the paddocks: sculpted, jointed figures that graze and wander (see Creatures.BuildHorse and
                // HorseGrazer). They move, so they live beside the combined scenery, a herd for each dimension.
                var herds = new GameObject("Horses") { layer = layer }.transform;
                herds.SetParent(parent, false);
                int coat = 0;
                foreach (var pad in cache.paddocks)
                {
                    var herd = new HorseGrazer[pad.spots.Length];
                    for (int k = 0; k < herd.Length; k++, coat++)
                    {
                        var horse = new GameObject("Horse").transform;
                        horse.SetParent(herds, false);
                        horse.localScale = Vector3.one * (0.9f + 0.05f * (coat % 4));
                        var h = Creatures.BuildHorse(horse, coat % 3 == 2 ? skin.castleHorseGrey : skin.castleHorse, skin.castleHorseDark, layer);
                        h.centre = pad.centre; h.frame = pad.face; h.half = pad.half;
                        h.Place(pad.spots[k], pad.yaws[k]);
                        herd[k] = h;
                    }
                    foreach (var h in herd) h.herd = herd;
                }
            }
            catch (System.Exception e) { s_castleCountry = null; Debug.LogException(e); }
        }

        // ---------------- The countryside ----------------

        static void BuildCastleCountry(Transform parent, MazeLayout maze, Skin skin)
        {
            float half = maze.HalfExtent, reach = ViewReach(maze) + 10f;
            float clear = half + 5f; // the castle's own margin: only the roads cross it
            var space = new Spacing();
            var rng = new System.Random(1215);
            float R() => (float)rng.NextDouble();

            // ---- Four roads, from a gate on each side of the castle out past the edge of the view ----
            // Each starts where the castle's outer wall really is (a shaped maze can be further in), with
            // a flared mouth against the wall, a door, and a guard either side. The gate is in the middle
            // of its side unless the wall is hollow there (see GateSpot): then gate, mouth, guards and
            // road all move along to where they stand clear of the maze.
            // ---- The ring road, hugging the castle's walls all the way round (the four roads open into it) ----
            var ring = CastleRing(parent, maze, skin.castleRoad);

            var roads = new List<List<Vector3>>();
            var starts = new float[4];
            var gateShapes = MakeGateShapes(skin);   // (the door and the two guards, sculpted once and used at all four gates)
            for (int side = 0; side < 4; side++)
            {
                var dir = Quaternion.Euler(0f, side * 90f, 0f) * Vector3.forward;
                var perp = Vector3.Cross(Vector3.up, dir);
                var (gate, along) = GateSpot(maze, side);
                starts[side] = gate;
                var path = new List<Vector3>();
                for (float d = gate; d <= Mathf.Max(reach, HomeReach(maze)) + 4f; d += 2f)   // (out to where even the home screen's view ends)
                {
                    // Straight out of the castle gate, then wandering gently through the fields.
                    float wander = Mathf.Clamp01((d - gate - 8f) / 14f);
                    path.Add(dir * d + perp * (along + Mathf.Sin(d * 0.045f + side * 1.7f) * 4.5f * wander));
                }
                roads.Add(path);
                RoadPieces(parent, path, RoadWidth, skin.castleRoad);
                RoadMouth(parent, dir, gate, along, skin.castleRoad, ring);
                CastleGate(parent, dir, gate, along, gateShapes);
                for (int i = 0; i < path.Count; i += 2) space.Add(path[i], 2.6f);
                space.Add(dir * (gate + 2f) + perp * along, 5f);   // (the mouth and the guards)
                space.Add(dir * (gate + 5.5f) + perp * along, 3.2f);
            }

            // ---- Villages along each road, with a stable and paddock in each ----
            for (int side = 0; side < 4; side++)
            {
                var path = roads[side];
                for (float d = half + 16f; d < reach - 8f; d += 32f)
                {
                    int at = Mathf.Clamp(Mathf.RoundToInt((d - starts[side]) / 2f), 1, path.Count - 2);
                    Village(parent, path, at, rng, space, skin, side * 31 + (int)d);
                }
            }

            // ---- Farmland: fields of wheat, green crops and ploughed soil, some hedged ----
            int fields = CountForYard(clear + 6f, reach - 6f, 0.3f, 10, 160);
            for (int k = 0; k < fields; k++)
            {
                float len = 12f + R() * 10f, wid = 8f + R() * 7f;
                float radius = Mathf.Sqrt(len * len + wid * wid) / 2f;
                if (!space.InYard(rng, clear + 4f, reach, radius, out var p, gap: 1.2f)) continue;
                Field(parent, p, R() < 0.5f, len, wid, k, rng, skin);
            }

            // ---- Windmills on the farmland ----
            int mills = Mathf.Clamp(Mathf.RoundToInt(reach / 22f), 3, 8);
            for (int k = 0; k < mills; k++)
            {
                if (!space.InYard(rng, clear + 14f, reach - 4f, 3.2f, out var p, gap: 1f)) continue;
                Windmill(parent, p, R() * 360f, R() * 90f, skin);
            }

            // ---- Orchards and woods filling the rest, out to the edge of the view ----
            int trees = CountForYard(clear + 2f, reach, 1.0f, 40, 1100);
            for (int k = 0; k < trees; k++)
            {
                float s = 0.75f + R() * 0.6f;
                if (!space.InYard(rng, clear + 2f, reach, 1.4f * s, out var p, gap: 0.3f)) continue;
                CountryTree(parent, p, s, R() < 0.2f, skin);
            }

            // ---- Past the play view, out to where the home screen's camera sees (high over a big maze): the country
            // carries on, sparser (fields, woods and the odd windmill; no villages, whose horses would walk unseen) ----
            float home = HomeReach(maze);
            if (home > reach + 10f)
            {
                var farRng = new System.Random(1216);   // (its own draw, so the near country stays exactly as it was)
                float F() => (float)farRng.NextDouble();
                int farFields = CountForYard(reach, home, 0.05f, 0, 110);
                for (int k = 0; k < farFields; k++)
                {
                    float len = 12f + F() * 12f, wid = 8f + F() * 8f;
                    if (!space.InYard(farRng, reach + 2f, home, Mathf.Sqrt(len * len + wid * wid) / 2f, out var p, gap: 1.5f)) continue;
                    Field(parent, p, F() < 0.5f, len, wid, 500 + k, farRng, skin);
                }
                int farMills = Mathf.Clamp(Mathf.RoundToInt((home - reach) / 45f), 0, 6);
                for (int k = 0; k < farMills; k++)
                {
                    if (!space.InYard(farRng, reach + 6f, home - 6f, 3.2f, out var p, gap: 1f)) continue;
                    Windmill(parent, p, F() * 360f, F() * 90f, skin);
                }
                int farTrees = CountForYard(reach, home, 0.16f, 0, 650);
                for (int k = 0; k < farTrees; k++)
                {
                    float s = 0.8f + F() * 0.7f;
                    if (!space.InYard(farRng, reach, home, 1.4f * s, out var p, gap: 0.6f)) continue;
                    CountryTree(parent, p, s, F() < 0.15f, skin);
                }
            }
        }

        /// <summary>
        /// A flat dirt road along a path: thin slabs from point to point, overlapping a little at
        /// the bends. Neighbouring slabs differ in height by a millimetre, so where they overlap one
        /// is always cleanly on top (no flicker).
        /// </summary>
        static void RoadPieces(Transform parent, List<Vector3> path, float width, Material mat)
        {
            for (int i = 0; i + 1 < path.Count; i++)
            {
                var a = path[i]; var b = path[i + 1];
                var d = b - a; d.y = 0f;
                float y = CountryY + 0.012f + (i % 2) * 0.001f;
                Prop("Road", parent, PrimitiveType.Cube, (a + b) / 2f + Vector3.up * y, Quaternion.LookRotation(d), new Vector3(width, 0.02f, d.magnitude + 0.45f), mat, false);
            }
        }

        /// <summary>
        /// A village where the road passes: cottages on both sides facing it, a well, haystacks and a
        /// hay cart, and a stable with a fenced paddock and horses set back from the road.
        /// </summary>
        static void Village(Transform parent, List<Vector3> path, int at, System.Random rng, Spacing space, Skin skin, int key)
        {
            float R() => (float)rng.NextDouble();
            Vector3 RoadDir(int i) { var d = path[Mathf.Min(path.Count - 1, i + 1)] - path[Mathf.Max(0, i - 1)]; d.y = 0f; return d.normalized; }

            int houses = 4 + rng.Next(4);
            for (int h = 0; h < houses; h++)
            {
                int i = Mathf.Clamp(at + (h / 2) * 3 - 3 + rng.Next(2), 1, path.Count - 2);
                var fwd = RoadDir(i);
                float s = h % 2 == 0 ? 1f : -1f;
                var perp = Vector3.Cross(Vector3.up, fwd) * s;
                float w = 3.2f + R() * 1.4f, dep = 2.8f + R() * 0.9f;
                var p = path[i] + perp * (4.6f + dep / 2f + R() * 1.6f);
                float r = Mathf.Max(w, dep) / 2f + 0.7f;
                if (!space.IsClear(p, r, 0.4f)) continue;
                space.Add(p, r);
                Cottage(parent, p, Quaternion.LookRotation(-perp), w, dep, 2.1f + R() * 0.5f, (key + h) % 5, skin);
            }

            // The village well, beside the road.
            {
                var fwd = RoadDir(at);
                var p = path[at] + Vector3.Cross(Vector3.up, fwd) * 3.6f + fwd * 1.5f;
                if (space.IsClear(p, 1.1f, 0.3f)) { space.Add(p, 1.1f); Well(parent, p, skin); }
            }

            // Haystacks and a hay cart.
            for (int k = 0; k < 3; k++)
            {
                var fwd = RoadDir(at);
                var p = path[at] + Vector3.Cross(Vector3.up, fwd) * ((k % 2 == 0 ? 1f : -1f) * (8.5f + R() * 3f)) + fwd * (R() * 10f - 5f);
                if (!space.IsClear(p, 1.3f, 0.3f)) continue;
                space.Add(p, 1.3f);
                if (k == 2) HayCart(parent, p, Quaternion.LookRotation(fwd), skin);
                else Haystack(parent, p, 1f + R() * 0.3f, skin);
            }

            // The stable and its paddock, set back from the road on one side.
            {
                var fwd = RoadDir(at);
                float s = (key % 2 == 0) ? 1f : -1f;
                var perp = Vector3.Cross(Vector3.up, fwd) * s;
                for (int tries = 0; tries < 4; tries++)
                {
                    var p = path[at] + perp * (17f + tries * 3f) + fwd * (R() * 8f - 4f);
                    if (!space.IsClear(p, 8.6f, 0.5f)) continue;
                    space.Add(p, 8.6f);
                    StableYard(parent, p, Quaternion.LookRotation(-perp), rng, skin);
                    break;
                }
            }
        }

        /// <summary>
        /// A peasant's cottage: whitewashed walls with dark oak framing (corner posts, a beam round
        /// the middle, braces), a plank door and two small windows facing the road, a steep thatched
        /// roof with its ridge along the front, and a chimney at one end.
        /// </summary>
        static void Cottage(Transform parent, Vector3 p, Quaternion face, float w, float dep, float h, int style, Skin skin)
        {
            Vector3 At(float x, float y, float z) => p + face * new Vector3(x, CountryY + y, z);
            Prop("Cottage", parent, PrimitiveType.Cube, At(0f, h / 2f, 0f), face, new Vector3(w, h, dep), skin.castlePlaster);
            // Framing, standing a hair proud of the walls.
            foreach (float x in new[] { -1f, 1f })
                foreach (float z in new[] { -1f, 1f })
                    Prop("CottagePost", parent, PrimitiveType.Cube, At(x * (w / 2f - 0.06f), h / 2f, z * (dep / 2f - 0.06f)), face, new Vector3(0.16f, h, 0.16f), skin.castleTimber, false);
            // A beam round the walls just above the door and windows (it never crosses them).
            foreach (float z in new[] { -1f, 1f })
                Prop("CottageBeam", parent, PrimitiveType.Cube, At(0f, 1.72f, z * (dep / 2f + 0.015f)), face, new Vector3(w, 0.12f, 0.04f), skin.castleTimber, false);
            // Diagonal braces on the back wall (the front is kept clear for the door and windows).
            if (style % 2 == 0)
                foreach (float x in new[] { -1f, 1f })
                    Prop("CottageBrace", parent, PrimitiveType.Cube, At(x * w * 0.28f, 0.83f, -(dep / 2f + 0.02f)), face * Quaternion.Euler(0f, 0f, x * 38f), new Vector3(0.1f, 1.7f, 0.04f), skin.castleTimber, false);

            // The road side: a plank door, and windows (sill at about 0.95 m) wherever they fit clear of it.
            const float doorW = 0.78f, doorH = 1.56f, winW = 0.56f, winH = 0.5f, winY = 1.2f;
            float doorX = (style % 3) switch { 0 => -w * 0.22f, 1 => w * 0.2f, _ => 0f };
            Prop("CottageDoor", parent, PrimitiveType.Cube, At(doorX, doorH / 2f, dep / 2f + 0.03f), face, new Vector3(doorW, doorH, 0.05f), skin.castleTimber);
            int windows = 0;
            foreach (float x in new[] { -w * 0.32f, 0f, w * 0.32f })
            {
                if (Mathf.Abs(x - doorX) < (doorW + winW) / 2f + 0.25f) continue; // (too close to the door)
                if (Mathf.Abs(x) > w / 2f - winW / 2f - 0.2f) continue;               // (too close to a corner post)
                Prop("CottageWindow", parent, PrimitiveType.Cube, At(x, winY, dep / 2f + 0.03f), face, new Vector3(winW, winH, 0.05f), skin.castleTimber, false);
                windows++;
            }
            // A window in each end wall too, under the gable.
            foreach (float x in new[] { -1f, 1f })
                Prop("CottageWindow", parent, PrimitiveType.Cube, At(x * (w / 2f + 0.03f), winY, 0f), face, new Vector3(0.05f, winH, winW), skin.castleTimber, false);
            // A steep thatched gable roof, its ridge running along the front.
            GableRoof(parent, At(0f, h, 0f), face, w, dep, 0.35f, skin.castleThatch, skin.castlePlaster);
            // The chimney at one end, through the roof.
            float cx = (style % 2 == 0 ? 1f : -1f) * (w / 2f - 0.5f);
            Prop("Chimney", parent, PrimitiveType.Cube, At(cx, dep * 0.38f + 0.3f, -dep * 0.12f) + face * new Vector3(0f, h, 0f), face, new Vector3(0.45f, 1.4f, 0.45f), skin.castleSoil);
        }

        /// <summary>
        /// A pitched (gable) roof on walls whose top is at eaves: the triangular gable ends filling the
        /// space under it (a block turned on its edge, its lower half hidden inside the walls), and two
        /// sloping thatch panels at 45° meeting at the ridge, overhanging the walls all round.
        /// </summary>
        static void GableRoof(Transform parent, Vector3 eaves, Quaternion face, float w, float dep, float overhang, Material thatch, Material gable)
        {
            const float thick = 0.16f;
            float halfSpan = dep / 2f;
            // The gable ends: only the triangle above the eaves shows.
            Prop("Gable", parent, PrimitiveType.Cube, eaves, face * Quaternion.Euler(45f, 0f, 0f), new Vector3(w - 0.02f, dep / 1.4142f, dep / 1.4142f), gable);
            // The two roof panels, each lying on one sloping side of the gable. Each is cut square to the
            // ridge (mitred on the upright plane through it), so the two meet in one clean crease along the
            // ridge. (Plain boxes run past the ridge, and the end of each lay in the plane of the other's top:
            // two surfaces in one place, and their painted edges jittered along the ridge.)
            float slope = halfSpan * 1.4142f;                    // ridge to eaves, along the slope
            float halfW = w / 2f + overhang;
            var apexIn = new Vector3(0f, halfSpan, 0f);
            var apexOut = apexIn + new Vector3(0f, thick * 1.4142f, 0f);   // (where the two outer faces meet, straight above)
            foreach (float s in new[] { 1f, -1f })
            {
                var down = new Vector3(0f, -1f, s).normalized;  // down the slope, toward this side
                var outN = new Vector3(0f, 1f, s).normalized;   // the panel's outer face
                var lowIn = apexIn + down * (slope + overhang);
                var lowOut = lowIn + outN * thick;
                // Its profile (top inside, top outside, foot outside, foot inside), run along the roof's width.
                var profile = new[] { apexIn, apexOut, lowOut, lowIn };
                Prop("Thatch", parent, ThatchPanel(eaves, face, profile, halfW, outN), Vector3.zero, Quaternion.identity, Vector3.one, thatch);
            }
        }

        /// <summary>
        /// A roof panel: a four-sided profile (in the roof's own frame: y up, z across) run from -halfW to
        /// +halfW along x, placed at "at" turned by "face". Like a box, each face has its own whole texture
        /// square, so the watercolour inks every edge; the mitred top is left open (it lies against the
        /// other panel's, inside the roof).
        /// </summary>
        static Mesh ThatchPanel(Vector3 at, Quaternion face, Vector3[] profile, float halfW, Vector3 outN)
        {
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Vector3 P(Vector3 p, float x) => at + face * new Vector3(x, p.y, p.z);
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                // a-b-c-d round the face; uv: the whole square.
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                var n = (face * normal).normalized;
                for (int k = 0; k < 4; k++) norms.Add(n);
                uvs.Add(new Vector2(0f, 0f)); uvs.Add(new Vector2(1f, 0f)); uvs.Add(new Vector2(1f, 1f)); uvs.Add(new Vector2(0f, 1f));
                // (Wound to face along its normal.)
                bool flip = Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0f;
                if (!flip) { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); }
                else { tris.Add(i); tris.Add(i + 2); tris.Add(i + 1); tris.Add(i); tris.Add(i + 3); tris.Add(i + 2); }
            }
            Vector3 inTop = profile[0], outTop = profile[1], outLow = profile[2], inLow = profile[3];
            var downN = (inLow - inTop).normalized;
            Quad(P(outTop, -halfW), P(outTop, halfW), P(outLow, halfW), P(outLow, -halfW), outN);     // the thatch's top
            Quad(P(inTop, -halfW), P(inLow, -halfW), P(inLow, halfW), P(inTop, halfW), -outN);       // its underside
            Quad(P(outLow, -halfW), P(outLow, halfW), P(inLow, halfW), P(inLow, -halfW), downN);     // the eaves edge
            Quad(P(inTop, halfW), P(outTop, halfW), P(outLow, halfW), P(inLow, halfW), Vector3.right);   // the two ends over the gables
            Quad(P(inTop, -halfW), P(inLow, -halfW), P(outLow, -halfW), P(outTop, -halfW), Vector3.left);
            var mesh = new Mesh { name = "Thatch" };
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            s_countryTemp.Add(mesh);
            return mesh;
        }

        /// <summary>A stone well with a little thatched roof on two posts and a bucket.</summary>
        static void Well(Transform parent, Vector3 p, Skin skin)
        {
            Vector3 At(float x, float y, float z) => p + new Vector3(x, CountryY + y, z);
            Prop("Well", parent, LabCyl, At(0f, 0.4f, 0f), Quaternion.identity, new Vector3(1.4f, 0.4f, 1.4f), skin.castleStone);
            Prop("WellWater", parent, LabCyl, At(0f, 0.79f, 0f), Quaternion.identity, new Vector3(1.1f, 0.02f, 1.1f), skin.castleTimber, false);
            foreach (float x in new[] { -0.62f, 0.62f })
                Prop("WellPost", parent, PrimitiveType.Cube, At(x, 1.2f, 0f), Quaternion.identity, new Vector3(0.12f, 1.6f, 0.12f), skin.castleTimber);
            // A little gable roof on the posts (its ridge running between them).
            GableRoof(parent, At(0f, 2.0f, 0f), Quaternion.Euler(0f, 90f, 0f), 1.0f, 1.24f, 0.18f, skin.castleThatch, skin.castleTimber);
            Prop("WellBucket", parent, LabCyl, At(0f, 1.2f, 0f), Quaternion.identity, new Vector3(0.26f, 0.14f, 0.26f), skin.castleTimber, false);
        }

        static void Haystack(Transform parent, Vector3 p, float s, Skin skin)
        {
            Prop("Haystack", parent, LabCyl, p + Vector3.up * (CountryY + 0.5f * s), Quaternion.identity, new Vector3(1.9f, 0.5f, 1.9f) * s, skin.castleWheat);
            Prop("HaystackTop", parent, Cone, p + Vector3.up * (CountryY + 1f * s), Quaternion.identity, new Vector3(0.98f, 1.1f, 0.98f) * s, skin.castleWheat);
        }

        /// <summary>A two-wheeled hay cart, loaded high, its shafts resting on the ground.</summary>
        static void HayCart(Transform parent, Vector3 p, Quaternion face, Skin skin)
        {
            Vector3 At(float x, float y, float z) => p + face * new Vector3(x, CountryY + y, z);
            Prop("CartBed", parent, PrimitiveType.Cube, At(0f, 0.75f, 0f), face, new Vector3(1.5f, 0.12f, 2.4f), skin.castleTimber);
            Prop("CartHay", parent, LabBall, At(0f, 1.15f, 0f), face, new Vector3(1.6f, 0.8f, 2.3f), skin.castleWheat);
            foreach (float x in new[] { -0.82f, 0.82f })
            {
                Prop("CartWheel", parent, LabCyl, At(x, 0.55f, 0f), face * Quaternion.Euler(0f, 0f, 90f), new Vector3(1.1f, 0.05f, 1.1f), skin.castleTimber);
                Prop("CartShaft", parent, PrimitiveType.Cube, At(x * 0.5f, 0.38f, 1.9f), face * Quaternion.Euler(18f, 0f, 0f), new Vector3(0.08f, 0.08f, 1.6f), skin.castleTimber, false);
            }
        }

        /// <summary>
        /// A horse stable: a long thatched building open along the front (posts between the stalls)
        /// facing a fenced paddock, with horses standing about in it.
        /// </summary>
        static void StableYard(Transform parent, Vector3 p, Quaternion face, System.Random rng, Skin skin)
        {
            float R() => (float)rng.NextDouble();
            Vector3 At(float x, float y, float z) => p + face * new Vector3(x, CountryY + y, z);
            // The stable along the back of the yard (local -z), facing the paddock (+z).
            const float sw = 10f, sd = 3.6f, sh = 2.4f, back = -4.6f;
            // (The walls butt against each other rather than overlap, so no two faces share a plane:
            // overlapping faces flicker as the camera moves.)
            Prop("StableBack", parent, PrimitiveType.Cube, At(0f, sh / 2f, back - sd / 2f + 0.15f), face, new Vector3(sw, sh, 0.3f), skin.castlePlaster);
            foreach (float x in new[] { -1f, 1f })
                Prop("StableEnd", parent, PrimitiveType.Cube, At(x * (sw / 2f - 0.15f), (sh - 0.02f) / 2f, back + 0.15f), face, new Vector3(0.28f, sh - 0.02f, sd - 0.3f), skin.castlePlaster);
            for (int k = 0; k <= 5; k++)
            {
                float x = -sw / 2f + 0.42f + k * (sw - 0.84f) / 5f;
                Prop("StablePost", parent, PrimitiveType.Cube, At(x, (sh - 0.05f) / 2f, back + sd / 2f - 0.1f), face, new Vector3(0.18f, sh - 0.05f, 0.18f), skin.castleTimber);
                if (k > 0 && k < 5)
                    Prop("StallWall", parent, PrimitiveType.Cube, At(x, 0.65f, back), face, new Vector3(0.1f, 1.3f, sd - 0.4f), skin.castleTimber, false);
            }
            Prop("StableFloor", parent, PrimitiveType.Cube, At(0f, 0.02f, back), face, new Vector3(sw - 0.4f, 0.04f, sd - 0.3f), skin.castleWheat, false);
            // A lean-to thatched roof, high at the back.
            Prop("StableRoof", parent, PrimitiveType.Cube, At(0f, sh + 0.45f, back), face * Quaternion.Euler(-14f, 0f, 0f), new Vector3(sw + 0.6f, 0.35f, sd + 1.1f), skin.castleThatch);

            // The paddock fence in front: posts and two rails, a gap for the gate facing the road.
            const float pw = 11f, pd = 8f, pz0 = back + sd / 2f + 0.3f;
            float pz1 = pz0 + pd;
            // (Rails along the sides and along the front cross at the corners: the front ones sit a few
            // millimetres higher and a touch thinner, so their faces never share a plane and flicker.)
            void Rail(Vector3 a, Vector3 b, float lift, float th)
            {
                var m = (a + b) / 2f; var d = b - a;
                foreach (float y in new[] { 0.55f, 1.0f })
                    Prop("PaddockRail", parent, PrimitiveType.Cube, m + Vector3.up * (y + lift), Quaternion.LookRotation(d), new Vector3(th, 0.1f - lift, d.magnitude), skin.castleTimber, false);
            }
            var c = new[] { At(-pw / 2f, 0f, pz0), At(-pw / 2f, 0f, pz1), At(pw / 2f, 0f, pz1), At(pw / 2f, 0f, pz0) };
            Rail(c[0], c[1], 0f, 0.07f); Rail(c[2], c[3], 0f, 0.07f);
            Rail(c[1], At(-1.4f, 0f, pz1), 0.006f, 0.062f); Rail(At(1.4f, 0f, pz1), c[2], 0.006f, 0.062f); // (the gate gap)
            for (int side = 0; side < 4; side++)
            {
                var a = side == 0 ? c[0] : side == 1 ? c[1] : side == 2 ? c[2] : c[3];
                var b = side == 0 ? c[1] : side == 1 ? c[2] : side == 2 ? c[3] : c[0];
                if (side == 3) continue; // (the stable closes that side)
                int posts = Mathf.CeilToInt((b - a).magnitude / 2.2f);
                for (int k = 0; k <= posts; k++)
                    Prop("PaddockPost", parent, PrimitiveType.Cube, Vector3.Lerp(a, b, k / (float)posts) + Vector3.up * 0.6f, face, new Vector3(0.14f, 1.2f, 0.14f), skin.castleTimber);
            }
            // The horses: two or three to a paddock. They move, so they aren't built here: the paddock (the ground they may
            // roam, a metre inside its fence) and where each starts are noted, and every dimension gets its own herd.
            int horses = 2 + rng.Next(2);
            float midZ = (pz0 + pz1) / 2f;
            var pad = new Paddock { centre = At(0f, 0.016f, midZ), face = face, half = new Vector2(pw / 2f - 1.1f, pd / 2f - 1.1f), spots = new Vector2[horses], yaws = new float[horses] };
            for (int k = 0; k < horses; k++)
            {
                pad.spots[k] = new Vector2(-pw / 2f + 2f + k * (pw - 4f) / Mathf.Max(1, horses - 1) + R() - 0.5f, pz0 + 2.2f + R() * (pd - 4.4f) - midZ);
                pad.yaws[k] = R() * 360f;
            }
            s_paddocks.Add(pad);
        }

        /// <summary>
        /// A field in rows: wheat (tall golden rows with stooks), green crops, or ploughed furrows;
        /// some hedged round. Laid square to the roads, like farmland.
        /// </summary>
        static void Field(Transform parent, Vector3 p, bool turned, float len, float wid, int key, System.Random rng, Skin skin)
        {
            var face = Quaternion.Euler(0f, turned ? 90f : 0f, 0f);
            Vector3 At(float x, float y, float z) => p + face * new Vector3(x, CountryY + y, z);
            int kind = key % 3;
            Prop("FieldSoil", parent, PrimitiveType.Cube, At(0f, 0.01f, 0f), face, new Vector3(wid, 0.02f, len), skin.castleSoil, false);
            float spacing = kind == 0 ? 1.1f : kind == 1 ? 0.95f : 0.7f;
            int rows = Mathf.Max(2, Mathf.FloorToInt((wid - 0.8f) / spacing));
            for (int r = 0; r < rows; r++)
            {
                float x = -((rows - 1) * spacing) / 2f + r * spacing;
                if (kind == 0) Prop("WheatRow", parent, PrimitiveType.Cube, At(x, 0.27f, 0f), face, new Vector3(0.75f, 0.5f, len - 0.8f), skin.castleWheat);
                else if (kind == 1) Prop("CropRow", parent, PrimitiveType.Cube, At(x, 0.16f, 0f), face, new Vector3(0.55f, 0.28f, len - 0.8f), skin.castleCrop);
                else Prop("Furrow", parent, PrimitiveType.Cube, At(x, 0.07f, 0f), face, new Vector3(0.34f, 0.12f, len - 0.6f), skin.castleSoil, false);
            }
            if (kind == 0)
                for (int k = 0; k < 2; k++) // stooks of cut wheat at the end of the field
                    Prop("Stook", parent, Cone, At(-wid * 0.25f + k * wid * 0.5f, 0.02f, len / 2f + 0.9f), Quaternion.identity, new Vector3(0.45f, 1.1f, 0.45f), skin.castleWheat);
            if (key % 2 == 0)
            {
                // A hedge round it, with a gap at one end.
                foreach (float s in new[] { -1f, 1f })
                {
                    Prop("Hedge", parent, PrimitiveType.Cube, At(s * (wid / 2f + 0.5f), 0.45f, 0f), face, new Vector3(0.7f, 0.9f, len + 1.7f), skin.castleLeaf);
                    // (The end pieces are a little lower and shallower than the sides they meet, so
                    // their faces never share a plane at the corners.)
                    Prop("Hedge", parent, PrimitiveType.Cube, At(s * (wid / 4f + 0.9f), 0.43f, -(len / 2f + 0.49f)), face, new Vector3(wid / 2f - 1.1f, 0.86f, 0.66f), skin.castleLeaf);
                }
            }
        }

        /// <summary>A tower windmill: a whitewashed round tower, a thatched cap, and four lattice sails.</summary>
        static void Windmill(Transform parent, Vector3 p, float yaw, float spin, Skin skin)
        {
            var face = Quaternion.Euler(0f, yaw, 0f);
            Vector3 At(float x, float y, float z) => p + face * new Vector3(x, CountryY + y, z);
            Prop("MillTower", parent, LabCyl, At(0f, 3.2f, 0f), face, new Vector3(3.2f, 3.2f, 3.2f), skin.castlePlaster);
            Prop("MillBase", parent, LabCyl, At(0f, 0.3f, 0f), face, new Vector3(3.6f, 0.3f, 3.6f), skin.castleStone);
            Prop("MillCap", parent, Cone, At(0f, 6.3f, 0f), face, new Vector3(1.85f, 1.8f, 1.85f), skin.castleThatch);
            Prop("MillDoor", parent, PrimitiveType.Cube, At(0f, 0.95f, -1.58f), face, new Vector3(0.8f, 1.5f, 0.1f), skin.castleTimber, false);
            var hub = At(0f, 5.6f, 1.75f);
            Prop("MillHub", parent, LabCyl, hub, face * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.36f, 0.2f, 0.36f), skin.castleTimber);
            for (int k = 0; k < 4; k++)
            {
                var arm = face * Quaternion.Euler(0f, 0f, spin + k * 90f);
                Prop("MillArm", parent, PrimitiveType.Cube, hub + arm * new Vector3(0f, 2.3f, 0.05f), arm, new Vector3(0.14f, 4.6f, 0.1f), skin.castleTimber);
                Prop("MillSail", parent, PrimitiveType.Cube, hub + arm * new Vector3(0.42f, 2.7f, 0.08f), arm, new Vector3(0.72f, 3.4f, 0.04f), skin.castlePlaster);
            }
        }

        /// <summary>A round tree: trunk and a soft crown (an orchard tree is smaller with a fuller crown).</summary>
        static void CountryTree(Transform parent, Vector3 p, float s, bool tall, Skin skin)
        {
            float trunk = (tall ? 1.6f : 1.1f) * s;
            Prop("TreeTrunk", parent, LabCyl, p + Vector3.up * (CountryY + trunk / 2f), Quaternion.identity, new Vector3(0.28f * s, trunk / 2f, 0.28f * s), skin.castleTimber);
            float crown = (tall ? 2.6f : 2.2f) * s;
            Prop("TreeCrown", parent, LabBall, p + Vector3.up * (CountryY + trunk + crown * 0.36f), Quaternion.Euler(0f, s * 97f, 0f), new Vector3(crown, crown * (tall ? 1.15f : 0.85f), crown), skin.castleLeaf);
        }
    }
}
