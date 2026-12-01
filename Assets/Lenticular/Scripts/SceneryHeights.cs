using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// How tall the still scenery stands, all over a dimension's outskirts: a map of the highest point in each
    /// 2 m square, taken from every still thing there (not the movers). Fliers (ghosts, bats, drifters, birds) rise
    /// over whatever is ahead of them with it, so nothing out there passes through anything else (user's rule,
    /// 2026-11-26). Fliers crossing each other's way are kept apart in height too (<see cref="Separate"/>).
    /// Made the first time a flier asks, for its dimension's root, and kept until the maze is rebuilt.
    /// </summary>
    public sealed class SceneryHeights
    {
        const float Cell = 2f;

        static readonly Dictionary<Transform, SceneryHeights> s_maps = new Dictionary<Transform, SceneryHeights>();
        static UniverseManager s_universes;
        MazeLayout _maze;   // (the maze it was made for: a new maze, a new map)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_maps.Clear(); s_grids.Clear(); s_fliers.Clear(); s_sleepers.Clear(); FlierLift.Forget(); s_universes = null; }

        // ---------------- Asleep while their dimension is out of sight ----------------
        // Every dimension has its own copy of everything that moves out there. Nine dimensions of bats all steering
        // round things cost 11 ms a frame on the processor (the owner: hitching on the Haunted House, 2026-11-29), so
        // the ones nobody can see sleep, and are put where they should be the moment their dimension is shown. (Where
        // they are comes from the clock, and how high from their twin in the dimension just left: a shift moves nothing.)

        /// <summary>A mover that sleeps while its dimension is hidden.</summary>
        public interface ISleeper { GameObject gameObject { get; } void WakeUp(); }
        static readonly List<ISleeper> s_sleepers = new List<ISleeper>();

        public static void Register(ISleeper s)
        {
            s_sleepers.Add(s);
            Universes();
        }
        public static void Unregister(ISleeper s) => s_sleepers.Remove(s);

        static UniverseManager Universes()
        {
            if (s_universes == null)
            {
                s_universes = Object.FindAnyObjectByType<UniverseManager>();
                if (s_universes != null) s_universes.Shown += WakeShown;
            }
            return s_universes;
        }

        static void WakeShown(int dimension)
        {
            if (s_universes == null || dimension < 0 || dimension >= s_universes.universes.Length) return;
            int layer = s_universes.universes[dimension].layer;
            for (int i = s_sleepers.Count - 1; i >= 0; i--)
                if (s_sleepers[i] is Behaviour b && b != null && b.isActiveAndEnabled && b.gameObject.layer == layer) s_sleepers[i].WakeUp();
        }

        /// <summary>Is this thing's dimension out of sight now (so it can sleep)?</summary>
        public static bool Asleep(GameObject g)
        {
            var u = Universes();
            return u != null && u.Hidden(g.layer);
        }

        /// <summary>The map for the dimension this flier lives in.</summary>
        public static SceneryHeights For(Transform flier)
        {
            HandBack();
            var root = RootOf(flier, out var maze);
            if (root == null) return null;
            if (!s_maps.TryGetValue(root, out var map) || map == null || map._maze != maze)
            {
                // (A new maze: the grids made for the last one go; this one's are made as they're first asked for.)
                if (map != null && map._maze != maze) s_grids.Clear();
                map = new SceneryHeights(root, maze, Shown(root)) { _maze = maze };
                s_maps[root] = map;
            }
            // (Shifted into a dimension whose map is still being made in the background: finish it now.)
            else if (map._grid.task != null && !map._grid.task.IsCompleted && Shown(root)) map._grid.task.Wait();
            return map;
        }

        /// <summary>The root of the dimension a thing is in (found by its layer: each dimension has its own), and that dimension's maze.</summary>
        static Transform RootOf(Transform t, out MazeLayout maze)
        {
            maze = null;
            Universes();
            if (s_universes != null)
                foreach (var u in s_universes.universes)
                    if (u != null && u.root != null && u.layer == t.gameObject.layer) { maze = u.maze; return u.root.transform; }
            var r = t;
            while (r.parent != null && r.parent.parent != null) r = r.parent;
            return r;
        }
        static Transform RootOf(Transform t) => RootOf(t, out _);

        /// <summary>Is this thing in the dimension on show now?</summary>
        public static bool Shown(Transform t)
        {
            Universes();
            if (s_universes == null || s_universes.Current < 0 || s_universes.Current >= s_universes.universes.Length) return true;
            var u = s_universes.universes[s_universes.Current];
            return u != null && u.layer == t.gameObject.layer;
        }

        static readonly System.Type[] MoverTypes =
        {
            typeof(PathLoop), typeof(OrbitDrift), typeof(BatFlyer), typeof(DrifterFloat), typeof(AlebrijeMover),
            typeof(HorseGrazer), typeof(PandaWalker), typeof(TumbleweedRoller), typeof(RaceBoatDriver), typeof(TrafficDriver),
        };

        /// <summary>Everything under the root that moves (found once, so each mesh's check is a walk up its parents).</summary>
        static HashSet<Transform> Movers(Transform root)
        {
            var set = new HashSet<Transform>();
            foreach (var type in MoverTypes)
                foreach (var c in root.GetComponentsInChildren(type, true)) set.Add(c.transform);
            return set;
        }

        static bool IsMover(Transform t, Transform root, HashSet<Transform> movers)
        {
            for (var u = t; u != null && u != root; u = u.parent)
                if (movers.Contains(u)) return true;   // (a wake rides under its boat, and is light besides)
            return false;
        }

        /// <summary>Glow and air, not solid: motes, sparks, smoke, wakes, fog, auras, and the moon up in the sky.</summary>
        internal static bool IsLight(Renderer r)
        {
            var mat = r.sharedMaterial;
            if (mat == null || mat.shader == null) return false;
            switch (mat.shader.name)
            {
                case "Lenticular/Motes": case "Lenticular/Sparks": case "Lenticular/Smoke": case "Lenticular/Wake": case "Lenticular/Waves":
                case "Lenticular/GhostFog": case "Lenticular/WispAura": case "Lenticular/Moon": return true;
            }
            return false;
        }

        /// <summary>
        /// The squares themselves, in the dimension root's own space (x, z, and heights above the root). Every dimension
        /// shows the same outskirts (the shared scenery, the same meshes in the same places), so one grid serves them all:
        /// it's made once a maze, not once a dimension (a map takes a moment to make; nine of them would be a hitch).
        /// </summary>
        sealed class Grid
        {
            public float x0, z0;
            public int nx, nz;
            public float[] top, bottom;
            public volatile bool ready;
            public bool holding;   // (still holding the meshes' data for the worker)
            public System.Threading.Tasks.Task task;
            public Mesh.MeshDataArray data;
            public int Ix(float x) => Mathf.Clamp(Mathf.FloorToInt((x - x0) / Cell), 0, nx - 1);
            public int Iz(float z) => Mathf.Clamp(Mathf.FloorToInt((z - z0) / Cell), 0, nz - 1);
        }
        static readonly Dictionary<long, Grid> s_grids = new Dictionary<long, Grid>();

        /// <summary>
        /// Grids whose worker still has (or had) the meshes' data. It is handed back here as each is done, whoever looks:
        /// the fliers of a dimension nobody can see sleep, and a maze may be gone before its maps are finished, so waiting
        /// for a grid's own fliers to ask left the data of nearly every hidden dimension in memory for good (79 MB a maze
        /// on The Labyrinth, 43 MB on Hydro Race).
        /// </summary>
        static readonly List<Grid> s_holding = new List<Grid>();

        static void HandBack()
        {
            for (int i = s_holding.Count - 1; i >= 0; i--)
            {
                var g = s_holding[i];
                if (g.holding && (g.task == null || !g.task.IsCompleted)) continue;
                s_holding.RemoveAt(i);
                Release(g);
            }
        }

        /// <summary>The worker is done: give the meshes' data back (on the main thread), and stand an empty grid in if it failed.</summary>
        static void Release(Grid g)
        {
            if (!g.holding) return;
            g.holding = false;
            g.data.Dispose();
            if (g.task.IsFaulted) { Debug.LogException(g.task.Exception); g.top = new float[g.nx * g.nz]; g.bottom = new float[g.nx * g.nz]; for (int i = 0; i < g.top.Length; i++) { g.top[i] = float.MinValue; g.bottom[i] = float.MaxValue; } g.ready = true; }
        }

        /// <summary>The still things that count: what's out in the outskirts (not the maze itself, nor movers, nor glow).</summary>
        static List<MeshFilter> Scenery(Transform root, MazeLayout maze, out long signature)
        {
            var list = new List<MeshFilter>();
            float inside = maze != null ? maze.HalfExtent - 0.5f : -1f;
            long sig = 17;
            var movers = Movers(root);
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled || IsMover(mf.transform, root, movers) || IsLight(r)) continue;
                // (The maze's own walls and floor stand inside its square: only the outskirts matter here.)
                var b = r.bounds;
                Vector3 lo = root.InverseTransformPoint(b.min), hi = root.InverseTransformPoint(b.max);
                if (Mathf.Max(Mathf.Abs(lo.x), Mathf.Abs(hi.x)) < inside && Mathf.Max(Mathf.Abs(lo.z), Mathf.Abs(hi.z)) < inside) continue;
                list.Add(mf);
                var at = root.InverseTransformPoint(mf.transform.position);
                // (By its shape, not which mesh it is: a dimension's own copy in its own colours has the same shape.)
                var mb = mesh.bounds;
                sig = sig * 1000003L + mesh.vertexCount * 2654435761L + Mathf.RoundToInt((mb.size.x + mb.size.y * 3f + mb.size.z * 7f + mb.center.y * 11f) * 100f);
                sig = sig * 1000003L + Mathf.RoundToInt(at.x * 10f) * 73856093L + Mathf.RoundToInt(at.y * 10f) * 19349663L + Mathf.RoundToInt(at.z * 10f) * 83492791L;
            }
            signature = sig;
            return list;
        }

        /// <summary>
        /// Starts making a grid from these meshes. The meshes are read here (cheaply: Unity hands over their data as it
        /// is), and the squares are worked out on a worker thread (two million triangles take a third of a second: not
        /// something to do in the middle of a frame). The grid says when it's ready; till then it knows nothing.
        /// </summary>
        static Grid Build(Transform root, List<MeshFilter> filters, bool now)
        {
            var g = new Grid();
            bool any = false;
            var bounds = new Bounds();
            var toRoot = root.worldToLocalMatrix;
            var meshes = new List<Mesh>(filters.Count);
            var matrices = new Matrix4x4[filters.Count];
            for (int f = 0; f < filters.Count; f++)
            {
                var mf = filters[f];
                var b = mf.GetComponent<MeshRenderer>().bounds;
                Vector3 lo = toRoot.MultiplyPoint3x4(b.min), hi = toRoot.MultiplyPoint3x4(b.max);
                var lb = new Bounds((lo + hi) / 2f, new Vector3(Mathf.Abs(hi.x - lo.x), Mathf.Abs(hi.y - lo.y), Mathf.Abs(hi.z - lo.z)));
                if (!any) { bounds = lb; any = true; } else bounds.Encapsulate(lb);
                meshes.Add(mf.sharedMesh);
                matrices[f] = toRoot * mf.transform.localToWorldMatrix;
            }
            g.x0 = bounds.min.x; g.z0 = bounds.min.z;
            g.nx = Mathf.Clamp(Mathf.CeilToInt(bounds.size.x / Cell) + 1, 1, 1200);
            g.nz = Mathf.Clamp(Mathf.CeilToInt(bounds.size.z / Cell) + 1, 1, 1200);
            if (meshes.Count == 0) { g.top = new float[g.nx * g.nz]; g.bottom = new float[g.nx * g.nz]; for (int i = 0; i < g.top.Length; i++) { g.top[i] = float.MinValue; g.bottom[i] = float.MaxValue; } g.ready = true; return g; }
            g.data = Mesh.AcquireReadOnlyMeshData(meshes);
            g.holding = true;
            var data = g.data;
            System.Action work = () =>
            {
                var top = new float[g.nx * g.nz];
                var bottom = new float[g.nx * g.nz];
                for (int i = 0; i < top.Length; i++) { top[i] = float.MinValue; bottom[i] = float.MaxValue; }
                for (int f = 0; f < data.Length; f++)
                {
                    var md = data[f];
                    var m = matrices[f];
                    var verts = new Unity.Collections.NativeArray<Vector3>(md.vertexCount, Unity.Collections.Allocator.Persistent, Unity.Collections.NativeArrayOptions.UninitializedMemory);
                    try
                    {
                        md.GetVertices(verts);
                        // (Into the root's space once per vertex, not once per corner of every triangle.)
                        var at = new Vector3[verts.Length];
                        for (int v = 0; v < at.Length; v++) at[v] = m.MultiplyPoint3x4(verts[v]);
                        for (int s = 0; s < md.subMeshCount; s++)
                        {
                            var sub = md.GetSubMesh(s);
                            if (sub.topology != MeshTopology.Triangles) continue;
                            var tris = new Unity.Collections.NativeArray<int>(sub.indexCount, Unity.Collections.Allocator.Persistent, Unity.Collections.NativeArrayOptions.UninitializedMemory);
                            try
                            {
                                md.GetIndices(tris, s);
                                for (int i = 0; i + 2 < tris.Length; i += 3)
                                {
                                    // Each triangle marks every square under it with its highest corner (enough for a flier to clear).
                                    Vector3 a = at[tris[i]], b = at[tris[i + 1]], c = at[tris[i + 2]];
                                    float hiY = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                                    if (hiY <= 0.15f) continue;   // (the ground itself, a rug or a puddle on it: nothing to go over or round)
                                    float loY = Mathf.Min(a.y, Mathf.Min(b.y, c.y));
                                    int ix0 = g.Ix(Mathf.Min(a.x, Mathf.Min(b.x, c.x))), ix1 = g.Ix(Mathf.Max(a.x, Mathf.Max(b.x, c.x)));
                                    int iz0 = g.Iz(Mathf.Min(a.z, Mathf.Min(b.z, c.z))), iz1 = g.Iz(Mathf.Max(a.z, Mathf.Max(b.z, c.z)));
                                    // (A huge flat triangle, like the ground, only matters where it is: don't let the far corners of a sheet mark everything.)
                                    if ((ix1 - ix0) * (iz1 - iz0) > 400 && hiY - loY < 1f) continue;
                                    for (int z = iz0; z <= iz1; z++)
                                    for (int x = ix0; x <= ix1; x++)
                                    {
                                        int k = z * g.nx + x;
                                        if (hiY > top[k]) top[k] = hiY;
                                        if (loY < bottom[k]) bottom[k] = loY;
                                    }
                                }
                            }
                            finally { tris.Dispose(); }
                        }
                    }
                    finally { verts.Dispose(); }
                }
                g.top = top; g.bottom = bottom;
                g.ready = true;
            };
            // (The dimension on show is made at once, as the maze loads: its fliers and runners must never pass through
            // anything, even for a moment. The others, out of sight, are made in the background.)
            if (now) { work(); g.holding = false; g.data.Dispose(); }
            else { g.task = System.Threading.Tasks.Task.Run(work); s_holding.Add(g); }
            return g;
        }

        /// <summary>Whether this dimension's map is made yet (it's made in the background, a moment after the maze is).</summary>
        public bool Ready
        {
            get
            {
                var g = _grid;
                if (g.holding && g.task != null && g.task.IsCompleted) Release(g);   // (handed back here, on the main thread)
                return g.ready && !g.holding;
            }
        }

        Grid _grid;
        Matrix4x4 _toRoot;   // (the root never moves: kept, so a worker thread can use it)
        float _rootY;

        SceneryHeights(Transform root, MazeLayout maze, bool now)
        {
            _toRoot = root.worldToLocalMatrix; _rootY = root.position.y;
            var filters = Scenery(root, maze, out long sig);
            if (!s_grids.TryGetValue(sig, out _grid))
            {
                if (s_grids.Count > 24) s_grids.Clear();   // (never more than a few mazes' worth kept)
                _grid = Build(root, filters, now); s_grids[sig] = _grid;
            }
            else if (now && _grid.task != null && !_grid.task.IsCompleted) _grid.task.Wait();   // (on show now, and its twin still being made: finish it)
        }

        /// <summary>The highest still thing within "radius" of a point (world x, z); very low if nothing.</summary>
        public float TopNear(Vector3 world, float radius)
        {
            return Ready ? TopNearNow(world, radius) : float.MinValue;
        }

        /// <summary>TopNear, for a worker thread that has already seen the map is ready (it touches no Unity objects).</summary>
        internal float TopNearNow(Vector3 world, float radius)
        {
            var g = _grid; var p = _toRoot.MultiplyPoint3x4(world);
            int ix0 = g.Ix(p.x - radius), ix1 = g.Ix(p.x + radius), iz0 = g.Iz(p.z - radius), iz1 = g.Iz(p.z + radius);
            float top = float.MinValue;
            for (int z = iz0; z <= iz1; z++)
            for (int x = ix0; x <= ix1; x++) top = Mathf.Max(top, g.top[z * g.nx + x]);
            return top == float.MinValue ? top : top + _rootY;
        }

        /// <summary>How high the open space over the ground reaches within "radius" of a point: the underside of the lowest thing standing there (an arch overhead: its underside; a wall: the ground). Very high if nothing stands there.</summary>
        public float ClearUnder(Vector3 world, float radius)
        {
            return Ready ? ClearUnderNow(world, radius) : float.MaxValue;
        }

        /// <summary>ClearUnder, for a worker thread that has already seen the map is ready.</summary>
        internal float ClearUnderNow(Vector3 world, float radius)
        {
            var g = _grid; var p = _toRoot.MultiplyPoint3x4(world);
            int ix0 = g.Ix(p.x - radius), ix1 = g.Ix(p.x + radius), iz0 = g.Iz(p.z - radius), iz1 = g.Iz(p.z + radius);
            float low = float.MaxValue;
            for (int z = iz0; z <= iz1; z++)
            for (int x = ix0; x <= ix1; x++) low = Mathf.Min(low, g.bottom[z * g.nx + x]);
            return low == float.MaxValue ? low : low + _rootY;
        }

        // ---------------- Fliers keeping out of each other's way ----------------

        static readonly List<(int layer, Transform t, float radius, Vector3 at)> s_fliers = new List<(int, Transform, float, Vector3)>();
        static int s_fliersFrame = -1;

        /// <summary>
        /// A flier about to be placed at "world" (its body this wide round its middle): if another flier in its
        /// dimension is already where it's going, it keeps 2.5 m above it (the one moved later goes over). Returns the
        /// height to fly at.
        /// </summary>
        public static float Separate(Transform me, Vector3 world, float radius)
        {
            int layer = me.gameObject.layer;
            float y = world.y;
            // (This frame's fliers only: the ones already placed. Plain loops: this runs for every flier, every frame.)
            if (s_fliersFrame != Time.frameCount) { s_fliersFrame = Time.frameCount; s_fliers.Clear(); }
            int mine = -1;
            // (Twice round: going up over one may put it in another's way.)
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < s_fliers.Count; i++)
                {
                    var f = s_fliers[i];
                    if (f.layer != layer) continue;
                    if (ReferenceEquals(f.t, me)) { mine = i; continue; }
                    float dx = f.at.x - world.x, dz = f.at.z - world.z, reach = radius + f.radius + 0.5f;
                    if (dx * dx + dz * dz > reach * reach) continue;
                    float apart = 2.5f + (radius + f.radius) * 0.3f;
                    if (Mathf.Abs(f.at.y - y) < apart) y = Mathf.Max(y, f.at.y + apart);
                }
            var now = (layer, me, radius, new Vector3(world.x, y, world.z));
            if (mine >= 0) s_fliers[mine] = now; else s_fliers.Add(now);
            return y;
        }
    }

    /// <summary>
    /// Smoothly lifts a flier over the scenery ahead of it: rises in time to clear whatever is coming (a tree, a
    /// crypt, a crane), and eases back down after. One per flier; the mover asks it each frame.
    /// </summary>
    public sealed class FlierLift
    {
        float _lift;
        /// <summary>Which flier this is, the same for its twin in every dimension (0: none): they share one height, worked out once a frame.</summary>
        public long twin;
        bool _mapAsked;
        static readonly Dictionary<long, (float lift, int frame)> s_twins = new Dictionary<long, (float, int)>();
        internal static void Forget() => s_twins.Clear();
        public static long Twin(int kind, float a, float b, float c) => unchecked(((kind * 397L ^ a.GetHashCode()) * 1000003L ^ b.GetHashCode()) * 1000003L ^ c.GetHashCode());
        public float clearance = 1f;
        /// <summary>How fast it climbs (metres a second).</summary>
        public float climb = 6f;

        /// <summary>The height to fly at: at least "clearance" over everything within "radius" of the points it will pass (now and ahead).</summary>
        public float Height(Transform flier, Vector3 worldNow, Vector3[] worldAhead, float radius, float wantY, float dt)
        {
            // (Asked for once by every copy, before anything is shared: that is what has a hidden dimension's map made in
            // the background as the maze loads, rather than on the spot at the first shift into it.)
            if (!_mapAsked) { _mapAsked = true; SceneryHeights.For(flier); }
            if (twin != 0 && s_twins.TryGetValue(twin, out var shared))
            {
                _lift = shared.lift;
                if (shared.frame == Time.frameCount) return wantY + _lift;   // (its twin has worked it out this frame)
            }
            var map = SceneryHeights.For(flier);
            if (map == null) return wantY;
            float need = map.TopNear(worldNow, radius);
            for (int i = 0; i < worldAhead.Length; i++) need = Mathf.Max(need, map.TopNear(worldAhead[i], radius));
            float lift = Mathf.Max(0f, need + clearance - wantY);
            // (Up quickly, so it's over in time; down slowly, so it doesn't bob between trees.)
            _lift = lift > _lift ? Mathf.MoveTowards(_lift, lift, dt * climb) : Mathf.MoveTowards(_lift, lift, dt * 1.5f);
            if (twin != 0)
            {
                if (s_twins.Count > 4000) s_twins.Clear();
                s_twins[twin] = (_lift, Time.frameCount);
            }
            return wantY + _lift;
        }
    }
}
