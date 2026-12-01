using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // ---------------- Día de los Muertos: the land of the dead round the graveyard ----------------
    public static partial class MazeGeometry
    {
        sealed class DdRealm
        {
            public float half;
            public Skin builtWith;
            public readonly List<(Mesh mesh, Material mat, bool shadows, Vector3 pos, Quaternion rot, Vector3 scale)> parts = new List<(Mesh, Material, bool, Vector3, Quaternion, Vector3)>();
        }

        static DdRealm s_ddRealm;

        // (Play mode can start without reloading scripts: drop the shared meshes from the last session, which Unity has destroyed.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetMuertosCaches() => s_ddRealm = null;

        static bool Alive(DdRealm cache)
        {
            if (cache == null || cache.builtWith == null || cache.builtWith.ddColor == null) return false;
            foreach (var (mesh, mat, _, _, _, _) in cache.parts) if (mesh == null || mat == null) return false;
            return true;
        }

        /// <summary>
        /// The land of the dead round the graveyard, and the alebrijes that roam it. The scenery is
        /// the same in every dimension, so it's combined once (per maze size) and shared; the
        /// alebrijes move, so each dimension gets its own few (beside the batched maze).
        /// </summary>
        public static void AddSpiritRealm(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var cache = s_ddRealm;
                if (!Alive(cache) || !Mathf.Approximately(cache.half, maze.HalfExtent))
                {
                    if (cache != null) foreach (var p in cache.parts) if (p.mesh != null) Object.Destroy(p.mesh);
                    cache = new DdRealm { half = maze.HalfExtent, builtWith = skin };
                    var outer = s_batch;
                    s_batch = new DecorBatch();
                    var temp = new GameObject("DdRealmBuild").transform;
                    temp.SetParent(parent, false);
                    try { BuildSpiritRealm(temp, maze, skin); }
                    finally
                    {
                        EndDecorBatch(temp); s_batch = outer;
                        foreach (var m in s_countryTemp) if (m != null) Object.Destroy(m);   // (the bridge decks, now combined)
                        s_countryTemp.Clear();
                    }
                    foreach (Transform child in temp)
                    {
                        var r = child.GetComponent<MeshRenderer>();
                        if (r == null) continue;
                        var mesh = child.GetComponent<MeshFilter>().sharedMesh;
                        s_meshes.Remove(mesh); // (kept by the cache instead of freed with the maze)
                        cache.parts.Add((mesh, r.sharedMaterial, r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off, child.localPosition, child.localRotation, child.localScale)); // (slabs and pieces keep their own place)
                    }
                    Object.Destroy(temp.gameObject);
                    s_ddRealm = cache;
                }
                var b = cache.builtWith;
                Material Recolour(Material m) => m == b.ddColor ? skin.ddColor : m == b.ddPapel ? skin.ddPapel : m == b.ddGlow ? skin.ddGlow : m;
                var holder = new GameObject("SpiritRealm") { layer = layer };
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
            catch (System.Exception e) { s_ddRealm = null; Debug.LogException(e); }

            AddAlebrijes(parent, maze, skin, layer);
        }

        /// <summary>
        /// The land of the dead: the graveyard on a patch of earth ringed by marigolds; beyond it,
        /// violet ground dusted with glowing marigold, four glowing bridges of petals arching up and
        /// away to a city of towering, brightly painted buildings stacked on one another with their
        /// windows lit, and spirit lights drifting in the air.
        /// </summary>
        static void BuildSpiritRealm(Transform parent, MazeLayout maze, Skin skin)
        {
            float half = maze.HalfExtent, terrace = half + 4f, reach = ViewReach(maze);
            var space = new Spacing();
            var rng = new System.Random(1102);
            float R() => (float)rng.NextDouble();

            WorldUVSlab("GraveyardEarth", parent, new Vector3(0f, -0.085f, 0f), new Vector3(terrace * 2f, 0.1f, terrace * 2f), skin.ddEarth, 3f);
            float ground = reach * 2f + 500f;
            WorldUVSlab("SpiritGround", parent, new Vector3(0f, -0.16f, 0f), new Vector3(ground, 0.1f, ground), skin.ddSpiritGround, 10f);

            // A low adobe edge round the path of graveyard earth that runs round the maze, marigolds banked against it.
            // It opens in the middle of each side, where a bridge lands on the path: a pier either side of the gap, a
            // candle flame on each.
            float gapHalf = BridgeMouth / 2f + 0.2f;
            for (int s = 0; s < 4; s++)
            {
                var outN = Quaternion.Euler(0f, s * 90f, 0f) * Vector3.forward;
                var along = Vector3.Cross(Vector3.up, outN);
                foreach (float e in new[] { -1f, 1f })
                {
                    Prop("Kerb", parent, PrimitiveType.Cube, outN * (terrace - 0.15f) + along * (e * (terrace + gapHalf) / 2f) + Vector3.up * 0.12f,
                        Quaternion.LookRotation(along), new Vector3(0.3f, 0.3f, terrace - gapHalf), skin.ddWall);
                    var pier = outN * (terrace - 0.15f) + along * (e * (gapHalf + 0.22f));
                    Prop("BridgePier", parent, PrimitiveType.Cube, pier + Vector3.up * 0.42f, Quaternion.LookRotation(along), new Vector3(0.5f, 0.9f, 0.5f), skin.ddWall);
                    Prop("BridgePierCap", parent, PrimitiveType.Cube, pier + Vector3.up * 0.9f, Quaternion.LookRotation(along), new Vector3(0.62f, 0.1f, 0.62f), skin.ddClay, false);
                    Prop("BridgePierFlame", parent, LabBall, pier + Vector3.up * 1.12f, Quaternion.identity, new Vector3(0.3f, 0.38f, 0.3f), skin.ddFlame, false);
                }
            }
            // (The bridges' low ends, kept clear of the marigold beds.)
            for (int s = 0; s < 4; s++)
            {
                var outN = Quaternion.Euler(0f, s * 90f, 0f) * Vector3.forward;
                for (float d = terrace - 1f; d < terrace + BridgeFlare + 4f; d += 1.5f) space.Add(outN * d, BridgeMouth / 2f + 0.6f);
            }
            int beds = CountForYard(terrace + 0.4f, terrace + 7f, 3f, 30, 220);
            for (int k = 0; k < beds; k++)
            {
                float s = 0.6f + R() * 0.7f;
                if (!space.InYard(rng, terrace + 0.3f, terrace + 7f, 0.4f * s, out var p, gap: 0.05f)) continue;
                Prop("MarigoldBed", parent, LabBall, p + Vector3.up * (0.12f * s), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(0.9f, 0.45f, 0.8f) * s, skin.ddMarigold);
            }

            // Four bridges of glowing petals, one straight out from the middle of each side of the maze
            // (square to it). Each lands on the path round the maze through the gap in its kerb, its
            // end flaring wide like the mouth of a horn; it rises in one arch over the land of the dead
            // (thin at the crown, deep at the haunches, open underneath) and comes down into the city,
            // flaring again. Low walls of petals run along both sides with lamps on them, and from
            // under the arch falls a curtain of sparks (see SparkCurtain).
            BridgeSpan(maze, out float near, out float far, out float height);
            var sparkBridges = new List<(Vector3 dir, float near, float far, float height)>();
            for (int s = 0; s < 4; s++)
            {
                var outN = Quaternion.Euler(0f, s * 90f, 0f) * Vector3.forward;
                var side = Vector3.Cross(Vector3.up, outN);
                BridgeDeck(parent, outN, near, far, height, skin.ddBridge, skin.ddMarigold);
                sparkBridges.Add((outN, near, far, height));
                // Lamps on both walls, every few metres.
                float length = far - near;
                int lamps = Mathf.Max(6, Mathf.RoundToInt(length / 3.6f));
                for (int k = 1; k < lamps; k++)
                {
                    float u = k / (float)lamps;
                    var p = outN * Mathf.Lerp(near, far, u) + Vector3.up * (BridgeTop(u, height) + BridgeWall(u, length) + 0.13f);
                    float w = BridgeWidth(u, length);
                    foreach (float e in new[] { -1f, 1f })
                        Prop("BridgeGlow", parent, LabBall, p + side * (e * (w / 2f - BridgeWallThick / 2f)), Quaternion.identity, Vector3.one * 0.34f, skin.ddFlame, false);
                }
            }
            // The sparks are one mesh of their own (the spark shader moves them), kept out of the combined scenery.
            if (skin.ddSparks != null)
            {
                var sparks = new GameObject("BridgeSparks");
                sparks.transform.SetParent(parent, false);
                sparks.AddComponent<MeshFilter>().sharedMesh = SparkCurtain(sparkBridges);
                var sr = sparks.AddComponent<MeshRenderer>();
                sr.sharedMaterial = skin.ddSparks;
                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                sr.receiveShadows = false;
            }

            // The city of the dead: towers of brightly painted buildings stacked on each other, windows lit.
            var towers = skin.ddTowers;
            int clusters = Mathf.Clamp(Mathf.RoundToInt(reach * 0.45f), 24, 60);
            for (int k = 0; k < clusters; k++)
            {
                float ang = (k + R() * 0.7f) / clusters * Mathf.PI * 2f;
                float dist = reach * 0.9f + R() * 70f;
                var basePos = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                float wid0 = 9f + 8f;   // (the widest a tower can start)
                // (No tower standing on a bridge's landing: push it back beyond the bridge's end.)
                if (Mathf.Min(Mathf.Abs(basePos.x), Mathf.Abs(basePos.z)) < 3.5f + wid0 * 0.75f && dist < far + 4f + wid0 * 0.75f)
                    basePos = basePos.normalized * (far + 4f + wid0 * 0.75f + R() * 20f);
                int floors = 3 + (int)(R() * 5f);
                float w = 9f + R() * 8f, y = 0f;
                var off = Vector3.zero;
                for (int f = 0; f < floors; f++)
                {
                    float fh = 5f + R() * 7f;
                    var rot = Quaternion.Euler(0f, R() * 40f - 20f + ang * Mathf.Rad2Deg, 0f);
                    Prop("SpiritBuilding", parent, PrimitiveType.Cube, basePos + off + Vector3.up * (y + fh / 2f), rot, new Vector3(w, fh, w * (0.7f + R() * 0.5f)), towers[(k * 3 + f) % towers.Length], false);
                    if (R() < 0.35f)
                        Prop("SpiritRoof", parent, Cone, basePos + off + Vector3.up * (y + fh), rot * Quaternion.Euler(0f, 45f, 0f), new Vector3(w * 0.4f, 3f, w * 0.4f), skin.ddClay, false);
                    y += fh;
                    w *= 0.72f + R() * 0.2f;
                    off += new Vector3(R() - 0.5f, 0f, R() - 0.5f) * (w * 0.5f);
                }
                // A glowing light on top of many towers.
                Prop("TowerLight", parent, LabBall, basePos + off + Vector3.up * (y + 1.2f), Quaternion.identity, Vector3.one * 1.4f, skin.ddFlame, false);
            }

            // Spirit lights drifting in the air over the land of the dead.
            int lights = Mathf.Clamp(Mathf.RoundToInt(reach * 1.6f), 80, 220);
            for (int k = 0; k < lights; k++)
            {
                float ang = R() * Mathf.PI * 2f, dist = terrace + 8f + R() * (reach + 40f);
                Prop("SpiritLight", parent, LabBall, new Vector3(Mathf.Cos(ang) * dist, 3f + R() * 24f, Mathf.Sin(ang) * dist), Quaternion.identity, Vector3.one * (0.25f + R() * 0.35f), skin.ddFlame, false);
            }
        }

        // ---------------- The bridges ----------------

        const float BridgeMid = 3.6f;         // the bridge's width along its span
        const float BridgeMouth = 8.4f;       // ... and at each flared end
        const float BridgeFlare = 10f;        // how far from each end the flare starts (metres)
        const float BridgeWallThick = 0.34f;  // the low walls along its sides
        const float BridgeCrown = 0.85f;      // how deep the bridge is at the top of its arch

        /// <summary>
        /// The height of the bridge's walkway (u 0 where it lands by the maze, 1 in the city): one
        /// smooth hump, level where it lands at each end and level over the top.
        /// </summary>
        static float BridgeTop(float u, float height)
        {
            float s = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
            return height * s * s;
        }

        /// <summary>
        /// The height of the bridge's underside: an arch of its own, springing from the ground a
        /// little way in from each end, so the bridge is solid at its ends, deep at the haunches
        /// and thin at the crown, open underneath.
        /// </summary>
        static float BridgeUnder(float u, float height)
        {
            float v = (u - 0.1f) / 0.8f;
            if (v <= 0f || v >= 1f) return -0.3f;   // (the ends: down into the ground)
            float s = Mathf.Sin(v * Mathf.PI);
            return (height - BridgeCrown) * Mathf.Pow(s, 1.7f) - 0.3f * (1f - s);
        }

        /// <summary>Where the four petal bridges start and end (metres out from the middle, along each), and how high their arch rises.</summary>
        static void BridgeSpan(MazeLayout maze, out float near, out float far, out float height)
        {
            near = maze.HalfExtent + 4f - 0.3f; far = ViewReach(maze) * 0.9f;
            height = Mathf.Clamp((far - near) * 0.21f, 9f, 20f);
        }

        /// <summary>The bridge's width: flaring out at each end like the mouth of a horn.</summary>
        static float BridgeWidth(float u, float length)
        {
            float fromEnd = Mathf.Min(u, 1f - u) * length;
            float f = Mathf.Clamp01(1f - fromEnd / BridgeFlare);
            return BridgeMid + (BridgeMouth - BridgeMid) * Mathf.Pow(f, 2.2f);
        }

        /// <summary>How high the side walls stand above the walkway: they sink away to nothing where the bridge lands.</summary>
        static float BridgeWall(float u, float length)
        {
            float fromEnd = Mathf.Min(u, 1f - u) * length;
            return 0.55f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((fromEnd - 0.4f) / 3f));
        }

        /// <summary>
        /// A bridge as one mesh: the walkway, a low wall along each side, the bridge's two faces
        /// (deep at the haunches) and the arch underneath. Each surface is a strip of its own, so
        /// the edges between them stay crisp while each curves smoothly along the span.
        /// </summary>
        static void BridgeDeck(Transform parent, Vector3 dir, float near, float far, float height, Material mat, Material trim)
        {
            const int segs = 120;
            var side = Vector3.Cross(Vector3.up, dir);
            float length = far - near;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // A strip between two edges (each a point for every u), wound to face the way "facing" points. The petals are
            // laid by the metre (across the bridge or up its faces, and along it), so they never stretch where it flares.
            void Strip(System.Func<float, Vector3> a, System.Func<float, Vector3> b, Vector3 facing)
            {
                int start = verts.Count;
                for (int i = 0; i <= segs; i++)
                {
                    float u = i / (float)segs;
                    var pa = a(u); var pb = b(u);
                    verts.Add(pa); verts.Add(pb);
                    float v = u * length / 2.4f;
                    uvs.Add(new Vector2((Vector3.Dot(pa, side) + pa.y) / 2.4f, v)); uvs.Add(new Vector2((Vector3.Dot(pb, side) + pb.y) / 2.4f, v));
                }
                int mid = start + (segs / 2) * 2;
                bool flip = Vector3.Dot(Vector3.Cross(verts[mid + 2] - verts[mid], verts[mid + 1] - verts[mid]), facing) < 0f;
                for (int i = 0; i < segs; i++)
                {
                    int k = start + i * 2;
                    if (flip) { tris.Add(k); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 1); tris.Add(k + 3); tris.Add(k + 2); }
                    else { tris.Add(k); tris.Add(k + 2); tris.Add(k + 1); tris.Add(k + 1); tris.Add(k + 2); tris.Add(k + 3); }
                }
            }

            Vector3 Centre(float u) => dir * Mathf.Lerp(near, far, u);
            float Half(float u) => BridgeWidth(u, length) / 2f;
            float Top(float u) => BridgeTop(u, height) + 0.03f;
            float Under(float u) => Mathf.Min(BridgeUnder(u, height), Top(u) - 0.25f);
            float WallTop(float u) => Top(u) + BridgeWall(u, length);
            const float t = BridgeWallThick;

            // The walkway, between the walls.
            Strip(u => Centre(u) - side * (Half(u) - t) + Vector3.up * Top(u), u => Centre(u) + side * (Half(u) - t) + Vector3.up * Top(u), Vector3.up);
            foreach (float e in new[] { -1f, 1f })
            {
                // A wall: its inner face, its top, and the bridge's outer face from the arch right up to the wall's top.
                Strip(u => Centre(u) + side * (e * (Half(u) - t)) + Vector3.up * Top(u), u => Centre(u) + side * (e * (Half(u) - t)) + Vector3.up * WallTop(u), -side * e);
                Strip(u => Centre(u) + side * (e * (Half(u) - t)) + Vector3.up * WallTop(u), u => Centre(u) + side * (e * Half(u)) + Vector3.up * WallTop(u), Vector3.up);
                Strip(u => Centre(u) + side * (e * Half(u)) + Vector3.up * WallTop(u), u => Centre(u) + side * (e * Half(u)) + Vector3.up * Under(u), side * e);
            }
            // The arch underneath.
            Strip(u => Centre(u) - side * Half(u) + Vector3.up * Under(u), u => Centre(u) + side * Half(u) + Vector3.up * Under(u), Vector3.down);
            Finish("PetalBridge", mat);

            // The trim, in deeper marigold, which draws the bridge's lines: a coping along the top of each wall, and a ring
            // along the edge of the arch on each face (standing a little proud of it).
            const float proud = 0.07f;
            float RingTop(float u) => Mathf.Min(Under(u) + 0.42f, WallTop(u));
            foreach (float e in new[] { -1f, 1f })
            {
                Vector3 In(float u) => Centre(u) + side * (e * (Half(u) - t - 0.05f));
                Vector3 Out(float u) => Centre(u) + side * (e * (Half(u) + proud));
                // (The coping always stands a little proud of the petals under it, thinning to a low kerb where the walls sink
                // away at the landings: never level with them, where the two would flicker through each other.)
                float Cope(float u) => 0.03f + 0.06f * Mathf.Clamp01(BridgeWall(u, length) / 0.3f);
                Strip(u => In(u) + Vector3.up * (WallTop(u) + Cope(u)), u => Out(u) + Vector3.up * (WallTop(u) + Cope(u)), Vector3.up);
                Strip(u => In(u) + Vector3.up * (WallTop(u) + Cope(u)), u => In(u) + Vector3.up * (WallTop(u) - 0.02f), -side * e);
                Strip(u => Out(u) + Vector3.up * (WallTop(u) + Cope(u)), u => Out(u) + Vector3.up * (WallTop(u) - 0.05f), side * e);
                Strip(u => Out(u) + Vector3.up * (WallTop(u) - 0.05f), u => Centre(u) + side * (e * Half(u)) + Vector3.up * (WallTop(u) - 0.05f), Vector3.down);
                Strip(u => Out(u) + Vector3.up * RingTop(u), u => Out(u) + Vector3.up * Under(u), side * e);
                Strip(u => Centre(u) + side * (e * Half(u)) + Vector3.up * RingTop(u), u => Out(u) + Vector3.up * RingTop(u), Vector3.up);
                Strip(u => Centre(u) + side * (e * Half(u)) + Vector3.up * Under(u), u => Out(u) + Vector3.up * Under(u), Vector3.down);
            }
            Finish("PetalBridgeTrim", trim);

            void Finish(string name, Material material)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(verts); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                s_countryTemp.Add(mesh);
                Prop(name, parent, mesh, Vector3.zero, Quaternion.identity, Vector3.one, material, false);
                verts.Clear(); uvs.Clear(); tris.Clear();
            }
        }

        /// <summary>
        /// The fireworks waterfall under the bridges: thousands of sparks falling in a curtain from
        /// the edges of each arch (and a few from between them), each burning out in a second or so,
        /// well before the ground. One mesh for all four bridges, a little square for every spark;
        /// the spark shader (Lenticular/Sparks) does the falling, the trail, the flicker and the
        /// dying away, so they cost nothing to run. Each corner of a spark's square carries where it
        /// starts (the position), which corner it is (UV0), its place in the cycle, how long it
        /// burns, how fast it falls and its size (UV1), and its sideways push, flicker rate and
        /// starting speed (UV2).
        /// </summary>
        static Mesh SparkCurtain(List<(Vector3 dir, float near, float far, float height)> bridges)
        {
            var rng = new System.Random(2511);
            float R() => (float)rng.NextDouble();
            const float fallLimit = 6.5f, drag = 2.2f;   // (the shader's own: metres a second, and how quickly a spark reaches it)
            var pos = new List<Vector3>(); var corner = new List<Vector2>(); var life = new List<Vector4>(); var motion = new List<Vector4>();
            var tris = new List<int>();
            var bounds = new Bounds();
            bool any = false;
            foreach (var (dir, near, far, height) in bridges)
            {
                var side = Vector3.Cross(Vector3.up, dir);
                float length = far - near;
                int count = Mathf.Clamp(Mathf.RoundToInt(length * 52f), 1400, 3600);
                for (int k = 0; k < count; k++)
                {
                    // From under the open part of the arch, more of them toward its crown.
                    float u = 0.5f + (R() - 0.5f) * 0.72f;
                    float under = BridgeUnder(u, height);
                    if (under < 2.2f) continue;
                    float half = BridgeWidth(u, length) / 2f;
                    // Most fall from the two edges of the arch; some from across its underside.
                    float across = R() < 0.72f ? (R() < 0.5f ? -1f : 1f) * (half - 0.04f - R() * 0.1f) : (R() * 2f - 1f) * (half - 0.2f);
                    var p = dir * Mathf.Lerp(near, far, u) + side * across + Vector3.up * (under - 0.03f);
                    float speed = 0.75f + R() * 0.55f;
                    float burn = 0.75f + R() * R() * 1.25f;
                    // (Burnt out before the ground: no longer than it takes to fall most of the way down.)
                    burn = Mathf.Min(burn, (under - 0.6f) / (fallLimit * speed) + 0.8f / drag);
                    var l = new Vector4(R(), Mathf.Max(0.35f, burn), speed, 0.03f + R() * 0.035f);
                    var m = new Vector4((R() - 0.5f) * 1.5f, (R() - 0.5f) * 1.5f, 18f + R() * 30f, R() * 1.6f);
                    int i = pos.Count;
                    for (int c = 0; c < 4; c++)
                    {
                        pos.Add(p); life.Add(l); motion.Add(m);
                        corner.Add(new Vector2(c == 0 || c == 3 ? -1f : 1f, c < 2 ? -1f : 1f));
                    }
                    tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
                    if (!any) { bounds = new Bounds(p, Vector3.zero); any = true; } else bounds.Encapsulate(p);
                }
            }
            var mesh = new Mesh { name = "BridgeSparks", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pos); mesh.SetUVs(0, corner); mesh.SetUVs(1, life); mesh.SetUVs(2, motion);
            mesh.SetTriangles(tris, 0, false);
            // (Room for the fall and the drift, so the curtain is never culled while part of it shows.)
            bounds.Encapsulate(new Vector3(bounds.center.x, 0f, bounds.center.z));
            bounds.Expand(new Vector3(6f, 2f, 6f));
            mesh.bounds = bounds;
            return mesh;
        }

        // ---------------- Alebrijes ----------------

        /// <summary>
        /// Alebrijes, the brightly patterned spirit creatures: three running round the land of the
        /// dead (a horned jaguar, an antlered spirit dog and a bounding rabbit), three flying overhead
        /// on great feathered wings. Each is one sculpted, jointed model (see Creatures.BuildAlebrije).
        /// </summary>
        static void AddAlebrijes(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            var holder = new GameObject("Alebrijes").transform;
            holder.SetParent(parent, false);
            float terrace = maze.HalfExtent + 4f, reach = ViewReach(maze);
            var rng = new System.Random(maze.size * 31 + 5);
            float R() => (float)rng.NextDouble();
            // The runners' rings cross all four bridges, so they keep to where the arches stand high enough to run under
            // (with a horned jaguar's head and a little to spare), each on a ring of its own, far enough apart that weaving
            // round things never brings two together. (User's rule: nothing out there passes through anything else.)
            BridgeSpan(maze, out float near, out float far, out float archHeight);
            const float headroom = 6.5f;
            float uLo = 0.4f, uHi = 0.6f;
            for (float uu = 0.1f; uu < 0.5f; uu += 0.005f) if (BridgeUnder(uu, archHeight) >= headroom) { uLo = uu; break; }
            for (float uu = 0.9f; uu > 0.5f; uu -= 0.005f) if (BridgeUnder(uu, archHeight) >= headroom) { uHi = uu; break; }
            float inner = Mathf.Lerp(near, far, uLo), outer = Mathf.Lerp(near, far, uHi), rings = (outer - inner) / 2f;
            for (int k = 0; k < 6; k++)
            {
                bool flying = k >= 3;
                var root = new GameObject(flying ? "FlyingAlebrije" : "Alebrije").transform;
                root.SetParent(holder, false);
                root.gameObject.layer = layer;
                var mover = root.gameObject.AddComponent<AlebrijeMover>();
                mover.flying = flying;
                mover.radius = flying ? terrace + 6f + R() * (reach * 0.6f) : inner + 1f + k * (rings - 1f);
                mover.weaveRoom = Mathf.Clamp((rings - 4f) / 2f, 1.5f, 5f);
                if (k == 0) mover.weaveIn = 8f;                                              // (nobody inside the first ring)
                if (k == 2) mover.weaveOut = Mathf.Clamp(reach - 5f - mover.radius, 0f, 8f);   // (nor outside the last, short of the edge of the view)
                mover.height = flying ? 7f + R() * 10f : 0f;
                mover.speed = flying ? 0.08f + R() * 0.05f : 0.07f + R() * 0.04f;
                mover.phase = R() * Mathf.PI * 2f;
                mover.direction = k % 2 == 0 ? 1f : -1f;
                float scale = flying ? 1.6f + R() * 0.8f : 1.4f + R() * 0.6f;
                // (Each kind wears the three patterns in a different order.)
                Material a = k % 3 == 0 ? skin.ddAlebrije : k % 3 == 1 ? skin.ddAlebrije2 : skin.ddAlebrije3;
                Material b = k % 3 == 0 ? skin.ddAlebrije2 : k % 3 == 1 ? skin.ddAlebrije3 : skin.ddAlebrije;
                Material c = k % 3 == 0 ? skin.ddAlebrije3 : k % 3 == 1 ? skin.ddAlebrije : skin.ddAlebrije2;
                Creatures.BuildAlebrije(root, k, flying, scale, a, b, c, skin.ddFlame, layer);
            }
        }
    }

}
