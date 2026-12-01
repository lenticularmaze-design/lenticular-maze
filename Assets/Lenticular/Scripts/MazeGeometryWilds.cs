using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The living outskirts of the Wisp Woods and the Other Worldly skins.
    //
    // Wisp Woods: an old, dark wood of gnarled trees (twisting trunks on spreading roots, crooked
    // limbs, lights hanging under the leaves), giant glowing toadstools, fallen logs, and glades
    // ringed with toadstools where spirit deer graze; will-o'-the-wisps drift between the trunks.
    //
    // Other Worldly: horned rock spires that lean and hook, stone arches hung with glowing
    // strands, crystal clusters, tentacle trees with glowing bulbs, great open pods, and the
    // umbrella trees; glowing drifters float overhead, and spores wander on the air.
    //
    // The scenery is the same in every dimension, so it is sculpted and combined once per maze
    // size and shared (each dimension shows the same meshes in its own materials); what moves
    // (deer, drifters) is made for each dimension, beside it; wisps and spores are one mesh moved
    // by a shader (Lenticular/Motes).
    public static partial class MazeGeometry
    {
        // ---------------- Scenery shared between dimensions ----------------

        sealed class SharedScenery
        {
            public float half;
            public string variant = "";   // what else the scenery depends on (the Haunted House porches: the maze's outline)
            public Skin builtWith;
            public readonly List<(Mesh mesh, Material mat, bool shadows, Vector3 pos, Quaternion rot, Vector3 scale)> parts = new List<(Mesh, Material, bool, Vector3, Quaternion, Vector3)>();
            public Mesh motes;   // the field of wisps or spores (shared too)
            public Mesh motes2;  // a second field, where the lights come in two colours (the city across the bay from the prison)
            public Mesh smoke;   // billowing smoke (the Battlefield's fires and craters)
            public Mesh waves;   // waves and surf on the sea (round the prison island)
        }

        static readonly Dictionary<string, SharedScenery> s_shared = new Dictionary<string, SharedScenery>();

        // (Play mode can start without reloading scripts: drop the shared meshes from the last session, which Unity has destroyed.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSharedScenery() => s_shared.Clear();

        /// <summary>One skin's materials matched to another's, field by field (so shared scenery can be shown in any dimension's own).</summary>
        static Dictionary<Material, Material> SkinMaterials(Skin from, Skin to)
        {
            var map = new Dictionary<Material, Material>();
            if (from == to || from == null || to == null) return map;
            foreach (var f in typeof(Skin).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
            {
                if (f.FieldType != typeof(Material)) continue;
                var a = f.GetValue(from) as Material; var b = f.GetValue(to) as Material;
                if (a != null && b != null && a != b && !map.ContainsKey(a)) map[a] = b;
            }
            return map;
        }

        /// <summary>
        /// Show scenery that is the same in every dimension: built once per maze size (by "build",
        /// whose Props are combined into one mesh per material) and kept; each dimension then shows
        /// those meshes in its own materials.
        /// </summary>
        static SharedScenery ShowShared(string key, Transform parent, MazeLayout maze, Skin skin, int layer, System.Action<Transform> build, string variant = "")
        {
            s_shared.TryGetValue(key, out var cache);
            bool alive = cache != null && cache.builtWith != null && Mathf.Approximately(cache.half, maze.HalfExtent) && cache.variant == variant;
            if (alive) foreach (var p in cache.parts) if (p.mesh == null || p.mat == null) { alive = false; break; }
            if (!alive)
            {
                if (cache != null)
                {
                    foreach (var p in cache.parts) if (p.mesh != null) Object.Destroy(p.mesh);
                    if (cache.motes != null) Object.Destroy(cache.motes);
                    if (cache.motes2 != null) Object.Destroy(cache.motes2);
                    if (cache.smoke != null) Object.Destroy(cache.smoke);
                    if (cache.waves != null) Object.Destroy(cache.waves);
                }
                cache = new SharedScenery { half = maze.HalfExtent, builtWith = skin, variant = variant };
                var outer = s_batch;
                s_batch = new DecorBatch();
                var temp = new GameObject(key + "Build").transform;
                temp.SetParent(parent, false);
                try { build(temp); }
                finally
                {
                    EndDecorBatch(temp);
                    s_batch = outer;
                    foreach (var m in s_countryTemp) if (m != null) Object.Destroy(m);   // (the sculpted shapes, now combined)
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
                s_shared[key] = cache;
            }
            var own = SkinMaterials(cache.builtWith, skin);
            var holder = new GameObject(key) { layer = layer };
            holder.transform.SetParent(parent, false);
            foreach (var (mesh, mat, shadows, pos, rot, scale) in cache.parts)
            {
                var go = new GameObject(mesh.name) { layer = layer };
                go.transform.SetParent(holder.transform, false);
                go.transform.localPosition = pos; go.transform.localRotation = rot; go.transform.localScale = scale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = own.TryGetValue(mat, out var mine) ? mine : mat;
                r.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return cache;
        }

        /// <summary>Sculpt a shape once and freeze it into plain meshes (one per material), for placing many times over.</summary>
        static List<(Mesh mesh, Material mat)> Frozen(string name, System.Action<Transform> sculpt)
        {
            var shape = SculptAndFreeze(name, sculpt);
            foreach (var (mesh, _) in shape) s_countryTemp.Add(mesh);   // (freed once the scenery is combined)
            return shape;
        }

        static void PlaceShape(List<(Mesh mesh, Material mat)> shape, Transform parent, Vector3 pos, Quaternion rot, Vector3 scale, bool shadows = false)
        {
            foreach (var (mesh, mat) in shape) Prop(mesh.name, parent, mesh, pos, rot, scale, mat, shadows);
        }

        static Key Kr(float u, float r, Material m = null) => new Key(u, r, r, m);
        static Key Ke(float u, float rx, float rz, float n = 2f) => new Key(u, rx, rz, null, 0f, 0f, n);

        /// <summary>
        /// A pitched roof on walls whose top is at "eaves" (the middle of the building, at the
        /// height of the wall tops), its ridge running along the Z of "rot": the gable ends filled
        /// in to the ridge (in "gable"), and two sloping panels (in "roof") that meet at the ridge
        /// and overhang the walls all round, under a ridge cap. "span" is the building's width
        /// across the ridge, "length" along it, "rise" the ridge's height above the eaves.
        /// (Never a block turned on its edge: its lower half shows wherever it is bigger than the walls.)
        /// </summary>
        static void PitchedRoof(Sculpt sk, Material roof, Material gable, Vector3 eaves, Quaternion rot, float span, float length, float rise,
            float overhang = 0.3f, float thick = 0.14f, float gableUv = 0f)
        {
            sk.Gable(gable, eaves, span, rise, length, rot, gableUv);
            float hw = span / 2f, slope = Mathf.Sqrt(hw * hw + rise * rise);
            var ridge = eaves + rot * new Vector3(0f, rise, 0f);
            foreach (float e in new[] { -1f, 1f })
            {
                var down = rot * new Vector3(e * hw, -rise, 0f).normalized;   // down this slope
                var outN = rot * new Vector3(e * rise, hw, 0f).normalized;    // out of it
                // From a little past the ridge (so the two panels close over it) to the overhang beyond the eaves.
                float start = -thick * rise / hw, end = slope + overhang;
                sk.Box(roof, ridge + down * ((start + end) / 2f) + outN * (thick / 2f), new Vector3(length + overhang * 2f, thick, end - start), 0f, Quaternion.LookRotation(down, outN));
            }
            var along = rot * Vector3.forward * (length / 2f + overhang);
            sk.Cyl(roof, ridge - along + Vector3.up * (thick * 0.9f), ridge + along + Vector3.up * (thick * 0.9f), thick * 0.75f, thick * 0.75f, 5);
        }

        // ---------------- Motes (wisps, spores) ----------------

        /// <summary>
        /// A field of motes as one mesh, a little square for each, carrying what the Motes shader
        /// needs to move it (its phase, how fast and how far it wanders, its size).
        /// </summary>
        static Mesh MoteField(List<Vector3> at, int seed, float sizeMin, float sizeMax, float driftMin, float driftMax)
        {
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            var pos = new List<Vector3>(at.Count * 4); var corner = new List<Vector2>(at.Count * 4); var mote = new List<Vector4>(at.Count * 4);
            var tris = new List<int>(at.Count * 6);
            var bounds = new Bounds(at.Count > 0 ? at[0] : Vector3.zero, Vector3.zero);
            foreach (var p in at)
            {
                var m = new Vector4(R(), 0.22f + R() * 0.45f, Mathf.Lerp(driftMin, driftMax, R()), Mathf.Lerp(sizeMin, sizeMax, R() * R()));
                int i = pos.Count;
                for (int c = 0; c < 4; c++)
                {
                    pos.Add(p); mote.Add(m);
                    corner.Add(new Vector2(c == 0 || c == 3 ? -1f : 1f, c < 2 ? -1f : 1f));
                }
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
                bounds.Encapsulate(p);
            }
            var mesh = new Mesh { name = "Motes", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(pos); mesh.SetUVs(0, corner); mesh.SetUVs(1, mote); mesh.SetTriangles(tris, 0, false);
            bounds.Expand(driftMax * 4f + 2f);
            mesh.bounds = bounds;
            return mesh;
        }

        /// <summary>Show a field of motes in this dimension, glowing as one of its materials glows.</summary>
        static void AddMotes(Transform parent, string name, Mesh field, Material glowLike, float strength, int layer)
        {
            var shader = Shader.Find("Lenticular/Motes");
            if (shader == null || field == null || glowLike == null) return;
            var go = new GameObject(name) { layer = layer };
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = field;
            var mat = new Material(shader) { name = name };
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            var follow = go.AddComponent<GlowFollow>();
            follow.motes = mat; follow.source = glowLike; follow.strength = strength;
        }

        // ---------------- Wisp Woods ----------------

        /// <summary>The clearings in the wood where the spirit deer graze: four just outside the maze, and more further out round a big one.</summary>
        static List<(Vector3 centre, float radius)> WoodsGlades(MazeLayout maze)
        {
            var list = new List<(Vector3, float)>();
            float half = maze.HalfExtent, reach = ViewReach(maze);
            var rng = new System.Random(maze.size * 13 + 3);
            int far = reach - half > 55f ? 3 : 0;
            for (int k = 0; k < 4 + far; k++)
            {
                bool near = k < 4;
                float a = ((near ? k * 90f + 22f : k * 120f + 75f) + (float)rng.NextDouble() * 46f) * Mathf.Deg2Rad;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                float edge = half / Mathf.Max(Mathf.Abs(dir.x), Mathf.Abs(dir.z));   // (where that line leaves the maze's square)
                float dist = near ? edge + 10.5f : Mathf.Lerp(edge + 10.5f, reach, 0.55f);
                list.Add((dir * dist, near ? 5.2f : 6f));
            }
            return list;
        }

        /// <summary>The Wisp Woods beyond the maze: the old wood and its glades (shared), the spirit deer and the wisps (this dimension's own).</summary>
        public static void AddWoodsOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "WispWoodsForest";
            // (Scenery only: if it ever fails, log it and carry on, so it can't stop a run from starting.)
            try
            {
                var glades = WoodsGlades(maze);
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildWoodsForest(temp, maze, skin, glades));

                // Will-o'-the-wisps: small sparks everywhere between the trunks, and a few big slow ones.
                if (cache.motes == null)
                {
                    var rng = new System.Random(4127);
                    float R() => (float)rng.NextDouble();
                    float half = maze.HalfExtent, reach = ViewReach(maze);
                    var at = new List<Vector3>();
                    int count = CountFor(half + 2f, reach, 0.9f, 220, 2600);
                    for (int k = 0; k < count; k++)
                    {
                        float a = R() * Mathf.PI * 2f, dist = Mathf.Lerp(half + 2f, reach, Mathf.Sqrt(R()));
                        at.Add(new Vector3(Mathf.Cos(a) * dist, 0.4f + R() * R() * 6f, Mathf.Sin(a) * dist));
                    }
                    // (A few over the maze itself, above the hedges.)
                    for (int k = 0; k < 60; k++) at.Add(new Vector3((R() - 0.5f) * half * 2.2f, 3.8f + R() * 3.5f, (R() - 0.5f) * half * 2.2f));
                    cache.motes = MoteField(at, 91, 0.07f, 0.34f, 0.5f, 2.4f);
                }
                AddMotes(parent, "Wisps", cache.motes, skin.woodsMote, 1.2f, layer);

                // Spirit deer: a stag and a doe to each glade, glowing in the dimension's colour.
                var herds = new GameObject("SpiritDeer") { layer = layer }.transform;
                herds.SetParent(parent, false);
                int g = 0;
                foreach (var (centre, radius) in glades)
                {
                    var herd = new HorseGrazer[2];
                    for (int k = 0; k < 2; k++)
                    {
                        var deer = new GameObject(k == 0 ? "Stag" : "Doe").transform;
                        deer.SetParent(herds, false);
                        deer.localScale = Vector3.one * (k == 0 ? 0.8f : 0.68f);
                        var h = Creatures.BuildHorse(deer, skin.woodsGlow, skin.woodsMote, layer, k == 0 ? 1 : 2, false);
                        // (Round ground, its whole body inside the ring of toadstools round the glade.)
                        h.centre = centre; h.frame = Quaternion.identity; h.round = true; h.half = Vector2.one * (radius - 2.9f);
                        h.walkSpeed = 0.8f;
                        h.Place(new Vector2((k * 2 - 1) * radius * 0.32f, ((g + k) % 2 * 2 - 1) * radius * 0.28f), g * 70f + k * 150f);
                        herd[k] = h;
                    }
                    foreach (var h in herd) h.herd = herd;
                    g++;
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildWoodsForest(Transform parent, MazeLayout maze, Skin skin, List<(Vector3 centre, float radius)> glades)
        {
            var rng = new System.Random(2027);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, reach = ViewReach(maze);
            var space = new Spacing();
            foreach (var (centre, radius) in glades) space.Add(centre, radius);   // (the glades stay clear)

            var trees = new[]
            {
                Frozen("WoodsTree", r => SculptGnarledTree(r, skin, 0)), Frozen("WoodsTree", r => SculptGnarledTree(r, skin, 1)), Frozen("WoodsTree", r => SculptGnarledTree(r, skin, 2)),
            };
            var toadstools = Frozen("Toadstools", r => SculptToadstools(r, skin));

            // The old wood, out to the edge of the furthest zoom: no two trunks close, the crowns just touching.
            int count = CountFor(half + 6f, reach, 0.85f, 40);
            for (int k = 0; k < count; k++)
            {
                if (!space.OnRing(rng, half + 6f, reach, 2.3f, out var p, angle: (k + R() * 0.8f) / count * Mathf.PI * 2f, square: half + 8f)) continue;
                float s = 0.8f + R() * 0.5f;
                PlaceShape(trees[k % 3], parent, p, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.9f + R() * 0.3f), s));
            }

            // Each glade: a ring of toadstools round it, and a fallen log to one side.
            foreach (var (centre, radius) in glades)
            {
                int ring = 7 + rng.Next(3);
                float turn = R() * Mathf.PI * 2f;
                for (int m = 0; m < ring; m++)
                {
                    float a = turn + (m + R() * 0.4f) / ring * Mathf.PI * 2f;
                    var at = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (radius - 0.5f + R() * 0.5f);
                    PlaceShape(toadstools, parent, at, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.45f + R() * 0.5f));
                }
                float la = R() * Mathf.PI * 2f;
                var log = centre + new Vector3(Mathf.Cos(la), 0f, Mathf.Sin(la)) * (radius + 1.1f);
                Prop("FallenLog", parent, PrimitiveType.Cylinder, log + Vector3.up * 0.3f, Quaternion.Euler(0f, -la * Mathf.Rad2Deg + 8f, 90f), new Vector3(0.62f, 1.7f, 0.62f), skin.woodsBark, false);
                space.Add(log, 1.8f);
            }

            // Between the trees: glowing toadstools in clumps, logs, and low undergrowth right up to the maze.
            int clumps = CountFor(half + 2.5f, reach, 0.22f, 24);
            for (int k = 0; k < clumps; k++)
            {
                if (!space.OnRing(rng, half + 2.5f, reach, 0.9f, out var p, gap: 0.3f)) continue;
                PlaceShape(toadstools, parent, p, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * (0.3f + R() * R() * 1.1f));
            }
            int logs = CountFor(half + 4f, reach, 0.05f, 6);
            for (int k = 0; k < logs; k++)
            {
                if (!space.OnRing(rng, half + 4f, reach, 1.7f, out var p, gap: 0.3f)) continue;
                Prop("FallenLog", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.26f, Quaternion.Euler(0f, R() * 360f, 90f + (R() - 0.5f) * 8f), new Vector3(0.5f + R() * 0.2f, 1.2f + R() * 0.8f, 0.55f), skin.woodsBark, false);
            }
            int bushes = CountFor(half + 2f, reach, 0.3f, 30);
            for (int k = 0; k < bushes; k++)
            {
                float r = 0.5f + R() * 0.8f;
                if (!space.OnRing(rng, half + 2f, reach, r, out var p, gap: 0.3f)) continue;
                Prop("Bush", parent, LabBall, p + Vector3.up * (r * 0.25f), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(r * 2f, r * 1.1f, r * 1.7f), skin.woodsCanopy, false);
            }
        }

        /// <summary>
        /// A gnarled old tree: a thick trunk that twists as it climbs from a flare of roots along the
        /// ground, three or four crooked limbs each ending in a clump of leaves, a crown of clumps on
        /// top, and little lights hanging on threads beneath the leaves.
        /// </summary>
        static void SculptGnarledTree(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "WoodsTree" + variant);
            var rng = new System.Random(900 + variant * 37);
            float R() => (float)rng.NextDouble();
            Material bark = skin.woodsBark, leaves = skin.woodsCanopy, glow = skin.woodsGlow;
            float height = 7.2f + variant * 1.5f;
            var lean = new Vector3(R() - 0.5f, 0f, R() - 0.5f) * 2f;
            var trunk = Sculpt.Curve(4, Vector3.zero, new Vector3(0.3f, height * 0.3f, -0.2f) + lean * 0.15f, new Vector3(-0.25f, height * 0.62f, 0.25f) + lean * 0.55f, new Vector3(0f, height, 0f) + lean);
            sk.Sweep(bark, trunk, new[] { Kr(0f, 0.9f), Kr(0.06f, 0.6f), Kr(0.22f, 0.44f), Kr(0.6f, 0.36f), Kr(1f, 0.2f) }, 9, Cap.Flat, Cap.Round, 0.45f, true, new Vector2(2f, 0.3f));
            for (int k = 0; k < 4; k++)
            {
                float a = (k + R() * 0.5f) / 4f * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                sk.Sweep(bark, new[] { dir * 0.3f + Vector3.up * 0.6f, dir * 1f + Vector3.up * 0.16f, dir * (1.6f + R() * 0.5f) + Vector3.down * 0.06f },
                    new[] { Kr(0f, 0.28f), Kr(0.5f, 0.17f), Kr(1f, 0.05f) }, 6, Cap.Flat, Cap.Round, 0.3f, true, new Vector2(1f, 0.3f));
            }
            int limbs = 3 + variant % 2;
            for (int k = 0; k < limbs; k++)
            {
                float a = (k + R() * 0.6f) / limbs * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var from = trunk[Mathf.Clamp(Mathf.RoundToInt((0.5f + 0.13f * k) * (trunk.Length - 1)), 0, trunk.Length - 1)];
                float len = 2.2f + R() * 1.6f;
                var mid = from + dir * (len * 0.55f) + Vector3.up * (0.3f + R() * 0.5f);
                var end = from + dir * len + Vector3.up * (1.3f + R() * 1.2f);
                sk.Sweep(bark, new[] { from, mid, end }, new[] { Kr(0f, 0.23f), Kr(1f, 0.07f) }, 6, Cap.Flat, Cap.Round, 0.4f, true, new Vector2(1f, 0.3f));
                float c = 2.6f + R() * 1.2f;
                sk.Ball(leaves, end + Vector3.up * 0.5f, new Vector3(c, c * 0.68f, c), Quaternion.Euler(0f, R() * 360f, 0f), 1f, 10, 7);
                // Lights on threads under the leaves.
                for (int m = 0; m < 2; m++)
                {
                    var hang = end + new Vector3((R() - 0.5f) * c * 0.6f, -0.1f, (R() - 0.5f) * c * 0.6f);
                    float drop = 0.7f + R() * 1.3f;
                    sk.Cyl(bark, hang, hang + Vector3.down * drop, 0.014f, 0.01f, 4);
                    sk.Ball(glow, hang + Vector3.down * (drop + 0.07f), Vector3.one * (0.15f + R() * 0.08f), null, 1f, 6, 4);
                }
            }
            var top = trunk[trunk.Length - 1];
            for (int k = 0; k < 3; k++)
            {
                float c = 3f + R() * 1.4f;
                sk.Ball(leaves, top + new Vector3((R() - 0.5f) * 2.2f, 0.3f + R() * 0.9f, (R() - 0.5f) * 2.2f), new Vector3(c, c * 0.66f, c), Quaternion.Euler(0f, R() * 360f, 0f), 1f, 10, 7);
            }
            sk.Finish("WoodsTree", false);
        }

        /// <summary>Three giant toadstools together, tall, middling and small: pale stems, glowing caps dotted with brighter spots.</summary>
        static void SculptToadstools(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "WoodsToadstools");
            var spots = new[] { (x: 0f, z: 0f, h: 1.7f, cap: 0.85f), (x: 0.8f, z: 0.35f, h: 1.05f, cap: 0.55f), (x: -0.5f, z: 0.6f, h: 0.6f, cap: 0.36f) };
            int n = 0;
            foreach (var s in spots)
            {
                var foot = new Vector3(s.x, 0f, s.z);
                var top = foot + new Vector3(0.12f * (n - 1), s.h, 0.08f * n);
                sk.Sweep(skin.woodsBark, new[] { foot, (foot + top) / 2f + new Vector3(0.05f, 0f, -0.04f), top }, new[] { Kr(0f, s.cap * 0.26f), Kr(0.3f, s.cap * 0.15f), Kr(1f, s.cap * 0.13f) },
                    7, Cap.Flat, Cap.Flat, 0.3f, true, new Vector2(1f, 0.5f));
                sk.Ball(skin.woodsGlow, top - Vector3.up * 0.02f, new Vector3(s.cap * 2f, s.cap * 1.05f, s.cap * 2f), null, 1f, 12, 5, -4f, 90f);     // the cap
                sk.Ball(skin.woodsBark, top - Vector3.up * 0.03f, new Vector3(s.cap * 1.9f, s.cap * 0.3f, s.cap * 1.9f), null, 1f, 12, 3, -90f, 0f);  // its underside
                for (int k = 0; k < 5; k++)
                {
                    float a = (k + 0.3f * n) / 5f * Mathf.PI * 2f, up = k % 2 == 0 ? 0.3f : 0.42f;
                    float ring = s.cap * Mathf.Sqrt(1f - (up / 0.525f) * (up / 0.525f)) * 0.98f;
                    sk.Ball(skin.woodsMote, top + new Vector3(Mathf.Cos(a) * ring, s.cap * up - 0.02f, Mathf.Sin(a) * ring), Vector3.one * s.cap * 0.2f, null, 1f, 6, 4);
                }
                n++;
            }
            sk.Finish("Toadstools", false);
        }

        // ---------------- Other Worldly ----------------

        /// <summary>The alien wilds beyond the maze (shared), the drifters floating over them and the spores on the air (this dimension's own).</summary>
        public static void AddAlienOutskirts(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            const string key = "AlienWilds";
            try
            {
                var cache = ShowShared(key, parent, maze, skin, layer, temp => BuildAlienWilds(temp, maze, skin));
                float half = maze.HalfExtent, reach = ViewReach(maze);
                var rng = new System.Random(5309);
                float R() => (float)rng.NextDouble();
                if (cache.motes == null)
                {
                    var at = new List<Vector3>();
                    for (int k = 0; k < 90; k++) at.Add(new Vector3((R() - 0.5f) * half * 2.4f, 3.6f + R() * 4f, (R() - 0.5f) * half * 2.4f));   // over the maze
                    int count = CountFor(half + 2f, reach, 0.5f, 160, 1800);
                    for (int k = 0; k < count; k++)
                    {
                        float a = R() * Mathf.PI * 2f, dist = Mathf.Lerp(half + 2f, reach, Mathf.Sqrt(R()));
                        at.Add(new Vector3(Mathf.Cos(a) * dist, 0.6f + R() * 10f, Mathf.Sin(a) * dist));
                    }
                    cache.motes = MoteField(at, 53, 0.08f, 0.26f, 0.6f, 2.6f);
                }
                AddMotes(parent, "Spores", cache.motes, skin.alienGlow, 0.9f, layer);

                // Drifters floating over the wilds (and now and then across the maze, high up).
                var drifters = new GameObject("Drifters") { layer = layer }.transform;
                drifters.SetParent(parent, false);
                var flight = new System.Random(maze.size * 7 + 19);
                float F() => (float)flight.NextDouble();
                for (int k = 0; k < 7; k++)
                {
                    var d = new GameObject("Drifter").transform;
                    d.SetParent(drifters, false);
                    d.localScale = Vector3.one * (1.1f + F() * 1.3f);
                    var f = Creatures.BuildDrifter(d, skin.alienPlant, skin.alienGlow, layer);
                    f.radius = half * 1.2f + 6f + F() * (reach * 0.55f);
                    f.height = 6.5f + F() * 7f;
                    f.speed = (1.1f + F() * 1.2f) / f.radius;      // (about a metre or two a second, whatever its loop)
                    f.phase = F() * Mathf.PI * 2f;
                    f.direction = k % 2 == 0 ? 1f : -1f;
                    f.beat = 1.2f + F() * 0.7f;
                }
            }
            catch (System.Exception e) { s_shared.Remove(key); Debug.LogException(e); }
        }

        static void BuildAlienWilds(Transform parent, MazeLayout maze, Skin skin)
        {
            float half = maze.HalfExtent;
            var rng = new System.Random(2077);
            float R() => (float)rng.NextDouble();
            var ball = ClayKit.Ball;
            var space = new Spacing();
            float reach = ViewReach(maze), near = half * 1.45f;

            var horns = new[] { Frozen("HornSpire", r => SculptHornSpire(r, skin, 0)), Frozen("HornSpire", r => SculptHornSpire(r, skin, 1)) };
            var arch = Frozen("RockArch", r => SculptRockArch(r, skin));
            var crystals = Frozen("Crystals", r => SculptCrystals(r, skin));
            var tentacles = Frozen("TentacleTree", r => SculptTentacleTree(r, skin));
            var pod = Frozen("GreatPod", r => SculptPod(r, skin));

            // The tall things stand well back (they would hide the maze from the far views): horned spires, arches,
            // tentacle trees and the umbrella trees. No two grow through each other.
            int things = CountFor(near + 6f, reach, 0.5f, 44);
            for (int k = 0; k < things; k++)
            {
                int kind = k % 6;
                float footprint = kind == 3 ? 5.2f : kind == 1 ? 2.5f : 3.2f;
                if (!space.OnRing(rng, near + 6f, reach, footprint, out var pos, gap: 0.6f)) continue;
                var turn = Quaternion.Euler(0f, R() * 360f, 0f);
                float s = 0.75f + R() * 0.6f;
                if (kind == 0 || kind == 4) PlaceShape(horns[kind == 0 ? 0 : 1], parent, pos, turn, new Vector3(s, s * (0.85f + R() * 0.4f), s));
                else if (kind == 1) UmbrellaTree(parent, pos, 5f + R() * 6f, Hash(k + 4401), skin, ball, false, 1.6f);
                else if (kind == 2 || kind == 5) PlaceShape(tentacles, parent, pos, turn, Vector3.one * (0.9f + R() * 0.7f));
                else PlaceShape(arch, parent, pos, turn, Vector3.one * (0.8f + R() * 0.5f));
            }

            // Nearer the maze, lower growth right up to its walls: crystal clusters, great pods, and glowing shrubs.
            int low = CountFor(half + 4f, reach, 0.28f, 30);
            for (int k = 0; k < low; k++)
            {
                bool isPod = k % 3 == 2;
                float s = isPod ? 0.6f + R() * 0.6f : 0.5f + R() * 0.8f;
                if (!space.OnRing(rng, half + 4f, reach, isPod ? 1.5f * s : 1.6f * s, out var pos, gap: 0.5f, square: half + 4f + 1.6f * s)) continue;
                PlaceShape(isPod ? pod : crystals, parent, pos, Quaternion.Euler(0f, R() * 360f, 0f), Vector3.one * s);
            }
            int shrubs = CountFor(half + 2.5f, reach, 0.4f, 30);
            for (int k = 0; k < shrubs; k++)
            {
                float r = 0.6f + R() * 0.8f;
                if (!space.OnRing(rng, half + 2.5f, reach, r, out var pos, gap: 0.4f, square: half + 2.5f + r)) continue;
                Prop("AlienShrub", parent, ball, pos + Vector3.up * (r * 0.2f), Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(r * 2f, r * 0.9f, r * 1.7f), skin.alienPlant, false);
                int buds = 3 + k % 3;
                for (int b = 0; b < buds; b++)
                {
                    float a = (b / (float)buds + R() * 0.15f) * Mathf.PI * 2f;
                    Prop("ShrubGlow", parent, ball, pos + new Vector3(Mathf.Cos(a) * r * 0.6f, r * 0.55f, Mathf.Sin(a) * r * 0.5f), Quaternion.identity, Vector3.one * (0.14f + R() * 0.1f), skin.alienGlow, false);
                }
            }

            // On the horizon: the same horns and arches grown to the size of hills.
            for (int k = 0; k < 16; k++)
            {
                float angle = (k + R() * 0.6f) / 16f * Mathf.PI * 2f, dist = Mathf.Max(reach + 18f, half * 1.45f + 55f) + R() * 35f;
                var pos = new Vector3(Mathf.Cos(angle) * dist, -1f, Mathf.Sin(angle) * dist);
                float s = 3.2f + R() * 2.6f;
                PlaceShape(k % 4 == 3 ? arch : horns[k % 2], parent, pos, Quaternion.Euler(0f, R() * 360f, 0f), new Vector3(s, s * (0.9f + R() * 0.5f), s));
            }

            // The sky: a huge ringed planet and two moons.
            var planetPos = new Vector3(-220f, 110f, 320f);
            Prop("RingedPlanet", parent, PrimitiveType.Sphere, planetPos, Quaternion.Euler(10f, 40f, 0f), Vector3.one * 150f, skin.alienPlanet, false);
            // (A flattened torus, so the ring has a gap round the planet rather than slicing through it.)
            Prop("PlanetRing", parent, Torus, planetPos, Quaternion.Euler(18f, 0f, -24f), new Vector3(118f, 6f, 118f), skin.alienRing, false);
            Prop("Moon", parent, PrimitiveType.Sphere, new Vector3(200f, 140f, 280f), Quaternion.identity, Vector3.one * 34f, skin.alienMoon, false);
            Prop("Moon", parent, PrimitiveType.Sphere, new Vector3(120f, 190f, 330f), Quaternion.identity, Vector3.one * 14f, skin.alienMoon, false);
        }

        /// <summary>A faceted crystal shard from a to b, widest a little above its foot, coming to a point.</summary>
        static void Shard(Sculpt sk, Material mat, Vector3 a, Vector3 b, float r)
        {
            sk.Sweep(mat, new[] { a, b }, new[] { Ke(0f, r * 0.7f, r * 0.7f, 1f), Ke(0.25f, r, r, 1f), Ke(0.8f, r * 0.7f, r * 0.7f, 1f), Ke(1f, 0.01f, 0.01f, 1f) }, 4, Cap.Flat, Cap.Round, 10f, false);
        }

        /// <summary>
        /// A horn of rock, ten metres and more: thick at the foot, leaning as it climbs, then hooking
        /// over to a point, with glowing crystals growing out of its flank. The second kind is a pair
        /// of horns from one foot, curving apart.
        /// </summary>
        static void SculptHornSpire(Transform root, Skin skin, int variant)
        {
            var sk = Sculpt.Begin(root, "AlienHorn" + variant);
            var rng = new System.Random(300 + variant * 11);
            float R() => (float)rng.NextDouble();
            void Horn(float h, float girth, float turn, float hook)
            {
                var q = Quaternion.Euler(0f, turn, 0f);
                var path = Sculpt.Curve(4, Vector3.zero, q * new Vector3(0.5f, h * 0.3f, 0.2f), q * new Vector3(1.3f, h * 0.62f, -0.2f), q * new Vector3(1.4f, h * 0.9f, 0.5f),
                    q * new Vector3(0.6f, h * 1.02f, 0.5f + hook * 0.6f), q * new Vector3(-0.2f, h * 0.9f, 0.6f + hook));
                sk.Sweep(skin.alienSpire, path, new[] { Kr(0f, girth * 1.3f), Kr(0.07f, girth), Kr(0.5f, girth * 0.66f), Kr(0.85f, girth * 0.3f), Kr(1f, 0.04f) },
                    7, Cap.Flat, Cap.Round, 0.5f, true, new Vector2(2f, 0.25f));
                for (int k = 0; k < 4; k++)
                {
                    var p = path[Mathf.Clamp(Mathf.RoundToInt((0.12f + 0.16f * k + R() * 0.05f) * (path.Length - 1)), 0, path.Length - 1)];
                    float a = R() * Mathf.PI * 2f;
                    var outward = new Vector3(Mathf.Cos(a), 0.55f + R() * 0.5f, Mathf.Sin(a)).normalized;
                    Shard(sk, skin.alienCrystal, p + outward * (girth * 0.3f), p + outward * (girth * 0.6f + 0.9f + R() * 0.9f), 0.2f + R() * 0.12f);
                }
            }
            if (variant == 0) Horn(11f, 1.15f, 0f, 1.9f);
            else { Horn(9f, 0.95f, 20f, 1.5f); Horn(6.2f, 0.7f, 205f, 1.1f); }
            sk.Finish("HornSpire", false);
        }

        /// <summary>A natural arch of rock, eight metres across, with glowing strands hanging from its underside.</summary>
        static void SculptRockArch(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "AlienArch");
            var rng = new System.Random(417);
            float R() => (float)rng.NextDouble();
            var path = Sculpt.Curve(5, new Vector3(-4f, -0.3f, 0f), new Vector3(-3.5f, 3.4f, 0.3f), new Vector3(-1.6f, 6f, -0.2f), new Vector3(1.2f, 6.3f, 0.3f), new Vector3(3.3f, 3.7f, -0.2f), new Vector3(4.2f, -0.3f, 0.2f));
            sk.Sweep(skin.alienSpire, path, new[] { Kr(0f, 1.25f), Kr(0.14f, 0.8f), Kr(0.5f, 0.58f), Kr(0.86f, 0.8f), Kr(1f, 1.3f) }, 7, Cap.Flat, Cap.Flat, 0.5f, true, new Vector2(2f, 0.25f));
            for (int k = 0; k < 6; k++)
            {
                var p = path[Mathf.Clamp(Mathf.RoundToInt((0.28f + 0.09f * k) * (path.Length - 1)), 0, path.Length - 1)] + new Vector3(0f, -0.5f, (R() - 0.5f) * 0.5f);
                float drop = 1f + R() * 2.2f;
                sk.Cyl(skin.alienStalk, p, p + Vector3.down * drop, 0.03f, 0.018f, 4);
                sk.Ball(skin.alienGlow, p + Vector3.down * (drop + 0.12f), new Vector3(0.24f, 0.32f, 0.24f), null, 1f, 6, 4);
            }
            sk.Finish("RockArch", false);
        }

        /// <summary>A cluster of crystals: one tall shard and five or six lesser ones leaning out round it, from a hump of rock.</summary>
        static void SculptCrystals(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "AlienCrystals");
            var rng = new System.Random(88);
            float R() => (float)rng.NextDouble();
            sk.Ball(skin.alienSpire, new Vector3(0f, 0.05f, 0f), new Vector3(2.2f, 0.8f, 2f), null, 1f, 8, 5);
            Shard(sk, skin.alienCrystal, new Vector3(0f, 0.1f, 0f), new Vector3(0.15f, 3.6f, -0.1f), 0.36f);
            for (int k = 0; k < 6; k++)
            {
                float a = (k + R() * 0.5f) / 6f * Mathf.PI * 2f, tilt = 0.35f + R() * 0.5f, len = 1.2f + R() * 1.5f;
                var dir = new Vector3(Mathf.Cos(a) * tilt, 1f, Mathf.Sin(a) * tilt).normalized;
                var foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (0.3f + R() * 0.35f) + Vector3.up * 0.1f;
                Shard(sk, skin.alienCrystal, foot, foot + dir * len, 0.16f + R() * 0.13f);
            }
            sk.Finish("Crystals", false);
        }

        /// <summary>A tentacle tree: a thick stalk dividing into five arms that reach out and up and curl over at the tip, each holding a glowing bulb.</summary>
        static void SculptTentacleTree(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "AlienTentacleTree");
            var rng = new System.Random(631);
            float R() => (float)rng.NextDouble();
            var top = new Vector3(0.2f, 3.2f, -0.1f);
            sk.Sweep(skin.alienStalk, new[] { Vector3.zero, new Vector3(-0.15f, 1.6f, 0.1f), top }, new[] { Kr(0f, 0.75f), Kr(0.12f, 0.5f), Kr(0.7f, 0.4f), Kr(1f, 0.46f) }, 8, Cap.Flat, Cap.Round, 0.4f, true, new Vector2(2f, 0.25f));
            for (int k = 0; k < 5; k++)
            {
                float a = (k + R() * 0.4f) / 5f * Mathf.PI * 2f, len = 1f + R() * 0.5f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var arm = Sculpt.Curve(4, top, top + dir * (1.2f * len) + Vector3.up * 0.7f, top + dir * (2.2f * len) + Vector3.up * 2f, top + dir * (2.1f * len) + Vector3.up * 3.3f,
                    top + dir * (1.4f * len) + Vector3.up * 3.7f, top + dir * (1.1f * len) + Vector3.up * 3.1f);
                sk.Sweep(skin.alienStalk, arm, new[] { Kr(0f, 0.27f), Kr(0.6f, 0.15f), Kr(1f, 0.06f) }, 6, Cap.Flat, Cap.Round, 0.35f, true, new Vector2(1f, 0.25f));
                sk.Ball(skin.alienGlow, arm[arm.Length - 1] + Vector3.down * 0.22f, new Vector3(0.5f, 0.62f, 0.5f), null, 1f, 8, 5);
                // (Glowing spots down the outside of the arm.)
                for (int m = 1; m <= 3; m++)
                    sk.Ball(skin.alienGlow, arm[Mathf.RoundToInt(m * 0.22f * (arm.Length - 1))] + dir * 0.14f + Vector3.down * 0.05f, Vector3.one * 0.16f, null, 1f, 6, 4);
            }
            sk.Finish("TentacleTree", false);
        }

        /// <summary>A great pod: a fat bulb on a short stalk, split open at the top into five curling petals round a glowing heart.</summary>
        static void SculptPod(Transform root, Skin skin)
        {
            var sk = Sculpt.Begin(root, "AlienPod");
            sk.Sweep(skin.alienStalk, new[] { Vector3.zero, new Vector3(0f, 0.7f, 0f) }, new[] { Kr(0f, 0.5f), Kr(1f, 0.3f) }, 7, Cap.Flat, Cap.Flat, 0.3f, true, new Vector2(1f, 0.25f));
            sk.Ball(skin.alienPlant, new Vector3(0f, 1.45f, 0f), new Vector3(2.1f, 1.9f, 2.1f), null, 1f, 12, 8, -90f, 26f);   // the bulb, open at the top
            sk.Ball(skin.alienGlow, new Vector3(0f, 2.02f, 0f), new Vector3(1.45f, 1.2f, 1.45f), null, 1f, 10, 6);            // the heart
            for (int k = 0; k < 5; k++)
            {
                float a = k / 5f * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                var side = new Vector3(-dir.z, 0f, dir.x);
                var petal = Sculpt.Curve(4, dir * 0.82f + Vector3.up * 1.95f, dir * 1.25f + Vector3.up * 2.7f, dir * 1.75f + Vector3.up * 3.05f, dir * 2.15f + Vector3.up * 2.7f);
                sk.Sweep(skin.alienPlant, petal, new[] { Ke(0f, 0.62f, 0.09f), Ke(0.5f, 0.5f, 0.07f), Ke(1f, 0.04f, 0.03f) }, 6, Cap.Flat, Cap.Round, 0.3f, true, default, side, Vector3.up);
                sk.Ball(skin.alienGlow, petal[petal.Length - 1], Vector3.one * 0.2f, null, 1f, 6, 4);
            }
            sk.Finish("GreatPod", false);
        }
    }
}
