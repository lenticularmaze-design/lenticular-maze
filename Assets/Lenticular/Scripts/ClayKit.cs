using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    /// <summary>
    /// Claymation helpers for the Haunted House maze and the Ghost runner: lumpy, soft-edged clay
    /// meshes, and textures painted in code (thumbprint normal maps, floorboards, wallpaper, a
    /// button-eyed portrait, a cobweb). Shared textures are made on first use.
    /// </summary>
    public static class ClayKit
    {
        // ---------------- Noise ----------------

        /// <summary>Smooth 3D noise, roughly -0.4..0.4.</summary>
        public static float Noise3(Vector3 p)
        {
            float a = Mathf.PerlinNoise(p.x + 0.31f, p.y + 0.17f);
            float b = Mathf.PerlinNoise(p.y + 31.7f, p.z + 5.3f);
            float c = Mathf.PerlinNoise(p.z + 57.3f, p.x + 11.1f);
            return (a + b + c) * (2f / 3f) - 1f;
        }

        public static float Hash01(int x)
        {
            unchecked
            {
                uint v = (uint)x * 2654435761u;
                v ^= v >> 15;
                v *= 2246822519u;
                v ^= v >> 13;
                return (v & 0xffffff) / (float)0x1000000;
            }
        }

        /// <summary>Perlin noise that wraps every w x h pixels, so textures tile without seams.</summary>
        static float Tileable(float x, float y, int w, int h, float scale, float seed)
        {
            float P(float px, float py) => Mathf.PerlinNoise(px * scale + seed, py * scale + seed * 0.61f);
            float fx = x / w, fy = y / h;
            return Mathf.Lerp(Mathf.Lerp(P(x, y), P(x - w, y), fx), Mathf.Lerp(P(x, y - h), P(x - w, y - h), fx), fy);
        }

        static int Wrap(int v, int m) => ((v % m) + m) % m;

        // ---------------- Materials ----------------

        /// <summary>A matte clay material (URP Lit) with a base texture, a thumbprint normal map and a tint.</summary>
        public static Material Clay(Shader lit, Texture2D albedo, Texture2D normal, Color tint, float smoothness, Vector2? tiling = null)
        {
            var m = new Material(lit);
            if (albedo != null) m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            if (normal != null)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", 1f);
                m.EnableKeyword("_NORMALMAP");
            }
            if (tiling.HasValue) m.SetTextureScale("_BaseMap", tiling.Value);
            return m;
        }

        /// <summary>Double-sided cut-out material (for the cobwebs).</summary>
        public static Material Cutout(Shader lit, Texture2D albedo, Color tint)
        {
            var m = new Material(lit);
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", 0.2f);
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.4f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
            m.renderQueue = (int)RenderQueue.AlphaTest;
            return m;
        }

        // ---------------- Meshes ----------------

        /// <summary>How a clay box is shaped and textured.</summary>
        public struct BoxStyle
        {
            public float round;     // edge radius (metres)
            public float wobble;    // how far hand-made lumps push the surface (metres)
            public float freq;      // lump frequency (per metre)
            public Vector2 uvTile;  // metres per texture repeat: (across, up)
            public float topV;      // >= 0: the top face samples this texture row (a trim colour)
            public Vector3 lean;    // the top is shifted by this much (crooked walls)
            public bool bottom;     // include the bottom face
            public float spacing;   // grid spacing (metres)
        }

        /// <summary>
        /// A soft-edged, slightly lumpy box (centred on its origin), like a slab of clay.
        /// UVs are projected from world position (worldCentre + vertex), so textures line up
        /// across neighbouring pieces and keep their real-world size.
        /// </summary>
        public static Mesh Box(Vector3 size, Vector3 worldCentre, BoxStyle s)
        {
            var mesh = new Mesh { name = "ClayBox" };
            if (s_pending != null)
            {
                // Deferred: the shape is worked out later, on all CPU cores at once (see EndDeferred).
                s_pending.Add(new BoxJob { mesh = mesh, size = size, centre = worldCentre, style = s });
                s_pendingMeshes.Add(mesh);
                return mesh;
            }
            Apply(mesh, BoxData(size, worldCentre, s));
            return mesh;
        }

        // ---------------- Deferred, parallel building ----------------
        // Building a maze makes hundreds of clay boxes per dimension (walls, piers, floors). One at a
        // time on one core that took over a second when switching skins. Between BeginDeferred and
        // EndDeferred, Box hands back an empty mesh at once and only records the job; EndDeferred
        // then computes every shape in parallel and fills the meshes in.

        sealed class BoxJob
        {
            public Mesh mesh;
            public Vector3 size, centre;
            public BoxStyle style;
            public MeshArrays data;
        }

        internal sealed class MeshArrays
        {
            public Vector3[] verts, norms;
            public Vector4[] tangents;
            public Vector2[] uvs;
            public int[] tris;
            public byte[] faces; // per vertex: which face it's on (axis * 2 + 1 for the + side)
        }

        // ---------------- Cached shapes (maze walls) ----------------
        // A maze has hundreds of wall pieces per dimension, and working out a fresh lumpy shape for
        // each one made skin changes slow. Wall lumps instead come from noise that repeats every
        // ShapePeriod metres across the ground, so a piece's shape depends only on its size, its style
        // and where it sits within that repeat: the same few hundred shapes cover every maze, and are
        // kept between builds. Joins still match exactly (neighbours sample the same noise field), and
        // textures still line up: the period is a whole number of texture repeats, so a shape built
        // one period away has the same UVs as far as the (repeating) texture is concerned.

        /// <summary>A clay box shape, built once and reused (see <see cref="ShapeFor"/>).</summary>
        public sealed class Shape
        {
            public Mesh mesh;       // centred on its origin; filled in by BuildQueuedShapes
            internal Vector3 centre, size;
            internal BoxStyle style;
            internal MeshArrays data;
            internal int used;      // the last maze it was used in
        }

        /// <summary>Metres after which the wall lumps repeat (set from the maze's cell size: eight cells).</summary>
        public static float ShapePeriod = 24f;

        static readonly Dictionary<string, Shape> s_shapes = new Dictionary<string, Shape>();
        static readonly List<Shape> s_shapesToBuild = new List<Shape>();

        /// <summary>
        /// A maze is about to be built (every dimension already cleared). Shapes are kept from maze to maze, since most come
        /// round again; but each maze has some of its own, and kept for good they grew without end (a few hundred a maze on
        /// the Enchanted Forest). Past this many, the ones no maze has used lately go.
        /// </summary>
        public static void NewMaze()
        {
            s_maze++;
            if (s_shapes.Count < KeepShapes) return;
            List<string> gone = null;
            foreach (var kv in s_shapes)
            {
                if (s_maze - kv.Value.used <= KeepMazes) continue;
                (gone ??= new List<string>()).Add(kv.Key);
                if (kv.Value.mesh != null) Object.Destroy(kv.Value.mesh);
            }
            if (gone != null) foreach (var k in gone) s_shapes.Remove(k);
        }
        const int KeepShapes = 1500, KeepMazes = 2;
        static int s_maze;

        static bool Whole(float v) => Mathf.Abs(v - Mathf.Round(v)) < 0.001f;

        /// <summary>
        /// The shape for a clay box at a world centre (place its mesh there): from the cache, or
        /// queued to be built by <see cref="BuildQueuedShapes"/> (call that before using the mesh).
        /// </summary>
        public static Shape ShapeFor(Vector3 size, Vector3 worldCentre, BoxStyle s)
        {
            float p = ShapePeriod;
            var tile = s.uvTile == Vector2.zero ? Vector2.one : s.uvTile;
            // (Shared across the repeat only when it's a whole number of texture repeats; otherwise each spot is its own.)
            bool share = p > 0f && Whole(p / tile.x) && Whole(p / tile.y);
            float Wrap(float v)
            {
                if (!share) return Mathf.Round(v * 1000f) / 1000f;
                float w = Mathf.Round(Mathf.Repeat(v, p) * 1000f) / 1000f;
                return w >= p - 0.0005f ? 0f : w;
            }
            var centre = new Vector3(Wrap(worldCentre.x), Mathf.Round(worldCentre.y * 1000f) / 1000f, Wrap(worldCentre.z));
            int Q(float v) => Mathf.RoundToInt(v * 1000f);
            string key = string.Concat(Q(size.x), ",", Q(size.y), ",", Q(size.z), "|", Q(centre.x), ",", Q(centre.y), ",", Q(centre.z), "|",
                Q(s.round), ",", Q(s.wobble), ",", Q(s.freq), ",", Q(s.uvTile.x), ",", Q(s.uvTile.y), ",", Q(s.topV), ",",
                Q(s.lean.x), ",", Q(s.lean.z), ",", s.bottom ? "b" : "", ",", Q(s.spacing), ",", Q(p));
            if (s_shapes.TryGetValue(key, out var shape) && shape.mesh != null) { shape.used = s_maze; return shape; }
            shape = new Shape { used = s_maze, centre = centre, size = size, style = s, mesh = new Mesh { name = "ClayShape" } };
            s_shapes[key] = shape;
            s_shapesToBuild.Add(shape);
            return shape;
        }

        /// <summary>Build every shape asked for since the last call (shapes in parallel, meshes filled on the main thread).</summary>
        public static void BuildQueuedShapes()
        {
            if (s_shapesToBuild.Count == 0) return;
            var list = s_shapesToBuild.ToArray();
            s_shapesToBuild.Clear();
            float p = ShapePeriod;
            System.Threading.Tasks.Parallel.For(0, list.Length, i => list[i].data = BoxData(list[i].size, list[i].centre, list[i].style, p));
            foreach (var shape in list)
            {
                Apply(shape.mesh, shape.data);
                shape.data = null;
            }
        }

        /// <summary>Noise3 that repeats every <paramref name="period"/> along X and Z (four samples blended, variance kept).</summary>
        static float NoiseRepeating(Vector3 q, float period)
        {
            float x = Mathf.Repeat(q.x, period), z = Mathf.Repeat(q.z, period);
            float fx = x / period, fz = z / period;
            var a = new Vector3(x, q.y, z);
            float w00 = (1f - fx) * (1f - fz), w10 = fx * (1f - fz), w01 = (1f - fx) * fz, w11 = fx * fz;
            float n = w00 * Noise3(a) + w10 * Noise3(a - new Vector3(period, 0f, 0f))
                    + w01 * Noise3(a - new Vector3(0f, 0f, period)) + w11 * Noise3(a - new Vector3(period, 0f, period));
            return n / Mathf.Sqrt(w00 * w00 + w10 * w10 + w01 * w01 + w11 * w11);
        }

        static List<BoxJob> s_pending;
        static readonly HashSet<Mesh> s_pendingMeshes = new HashSet<Mesh>();

        /// <summary>From now on, clay boxes are built later, in parallel (call EndDeferred to finish them).</summary>
        public static void BeginDeferred() => s_pending = new List<BoxJob>();

        /// <summary>Is this mesh a clay box still waiting to be built?</summary>
        public static bool IsPending(Mesh m) => m != null && s_pendingMeshes.Contains(m);

        /// <summary>Build every deferred clay box (shapes in parallel; meshes filled on the main thread).</summary>
        public static void EndDeferred()
        {
            var jobs = s_pending;
            s_pending = null;
            s_pendingMeshes.Clear();
            if (jobs == null || jobs.Count == 0) return;
            System.Threading.Tasks.Parallel.For(0, jobs.Count, i => jobs[i].data = BoxData(jobs[i].size, jobs[i].centre, jobs[i].style));
            foreach (var j in jobs) Apply(j.mesh, j.data);
        }

        static void Apply(Mesh mesh, MeshArrays d)
        {
            if (d.verts.Length > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(d.verts);
            mesh.SetNormals(d.norms);
            mesh.SetTangents(d.tangents);
            mesh.SetUVs(0, d.uvs);
            mesh.SetTriangles(d.tris, 0);
            mesh.RecalculateBounds();
        }

        /// <summary>The clay box's vertices, normals, tangents, UVs and triangles (pure maths: safe off the main thread).</summary>
        static MeshArrays BoxData(Vector3 size, Vector3 worldCentre, BoxStyle s, float period = 0f)
        {
            var half = size * 0.5f;
            float r = Mathf.Max(0.002f, Mathf.Min(s.round, Mathf.Min(half.x, Mathf.Min(half.y, half.z)) * 0.9f));
            float spacing = s.spacing > 0f ? s.spacing : 0.6f;
            var uvTile = s.uvTile == Vector2.zero ? Vector2.one : s.uvTile;
            var axes = new[] { Axis(half.x, r, spacing), Axis(half.y, r, spacing), Axis(half.z, r, spacing) };

            // Count first, then fill plain arrays (no growing lists: much faster, especially on many threads at once).
            int vCount = 0, tCount = 0;
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (axis == 1 && sign < 0 && !s.bottom) continue;
                int cu0 = axes[(axis + 1) % 3].Length, cv0 = axes[(axis + 2) % 3].Length;
                vCount += cu0 * cv0;
                tCount += (cu0 - 1) * (cv0 - 1) * 6;
            }
            var verts = new Vector3[vCount];
            var norms = new Vector3[vCount];
            var tangents = new Vector4[vCount];
            var uvs = new Vector2[vCount];
            var faces = new byte[vCount];
            var tris = new int[tCount];
            int vi = 0, ti = 0;

            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                if (axis == 1 && sign < 0 && !s.bottom) continue;
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                var lu = axes[ua];
                var lv = axes[va];
                int start = vi;
                var faceNormal = Vector3.zero;
                faceNormal[axis] = sign;
                // Tangents straight from the UV projection (the box faces make this exact):
                // U runs along world Z on X faces and along world X otherwise; V along Y (Z on the top).
                var uDir = axis == 0 ? Vector3.forward : Vector3.right;
                var vDir = axis == 1 ? Vector3.forward : Vector3.up;
                float w = Vector3.Dot(Vector3.Cross(faceNormal, uDir), vDir) >= 0f ? 1f : -1f;
                var faceTangent = new Vector4(uDir.x, uDir.y, uDir.z, w);

                for (int j = 0; j < lv.Length; j++)
                for (int i = 0; i < lu.Length; i++)
                {
                    var p = Vector3.zero;
                    p[axis] = sign * half[axis];
                    p[ua] = lu[i];
                    p[va] = lv[j];

                    // Round the edges: pull the point onto a rounded box.
                    var inner = new Vector3(
                        Mathf.Clamp(p.x, -half.x + r, half.x - r),
                        Mathf.Clamp(p.y, -half.y + r, half.y - r),
                        Mathf.Clamp(p.z, -half.z + r, half.z - r));
                    var d = p - inner;
                    Vector3 n;
                    if (d.sqrMagnitude > 1e-10f) { n = d.normalized; p = inner + n * r; }
                    else n = faceNormal;

                    // World-projected UVs (before the crooked lean and lumps, so patterns stay put).
                    var wp = p + worldCentre;
                    Vector2 uv = axis == 0 ? new Vector2(wp.z, wp.y) : axis == 2 ? new Vector2(wp.x, wp.y) : new Vector2(wp.x, wp.z);
                    uv = new Vector2(uv.x / uvTile.x, uv.y / uvTile.y);
                    if (axis == 1 && sign > 0 && s.topV >= 0f) uv.y = s.topV;

                    p += s.lean * ((p.y + half.y) / Mathf.Max(0.001f, size.y));
                    if (s.wobble > 0f) p += n * (s.wobble * (period > 0f ? NoiseRepeating(wp * s.freq, period * s.freq) : Noise3(wp * s.freq)));

                    verts[vi] = p;
                    norms[vi] = n;
                    tangents[vi] = faceTangent;
                    uvs[vi] = uv;
                    faces[vi] = (byte)(axis * 2 + (sign > 0 ? 1 : 0));
                    vi++;
                }

                int cu = lu.Length;
                for (int j = 0; j < lv.Length - 1; j++)
                for (int i = 0; i < cu - 1; i++)
                {
                    int a = start + j * cu + i, b = a + 1, c = a + cu, e = c + 1;
                    if (sign > 0) { tris[ti++] = a; tris[ti++] = b; tris[ti++] = c; tris[ti++] = b; tris[ti++] = e; tris[ti++] = c; }
                    else { tris[ti++] = a; tris[ti++] = c; tris[ti++] = b; tris[ti++] = b; tris[ti++] = c; tris[ti++] = e; }
                }
            }

            return new MeshArrays { verts = verts, norms = norms, tangents = tangents, uvs = uvs, tris = tris, faces = faces };
        }

        /// <summary>Grid lines along one box axis: a couple close to each edge (for the rounding), even spacing between.</summary>
        static float[] Axis(float half, float r, float spacing)
        {
            float inner = half - r;
            int segs = Mathf.Max(1, Mathf.CeilToInt(2f * inner / spacing));
            var l = new float[segs + 5];
            l[0] = -half;
            l[1] = -half + r * 0.5f;
            for (int i = 0; i <= segs; i++) l[2 + i] = -inner + 2f * inner * i / segs;
            l[segs + 3] = half - r * 0.5f;
            l[segs + 4] = half;
            return l;
        }

        static Mesh s_ball;

        /// <summary>A lumpy clay ball, diameter 1 (shared; scale it per use).</summary>
        public static Mesh Ball => s_ball != null ? s_ball : (s_ball = MakeBall(16, 10, 0.035f));

        static Mesh MakeBall(int lon, int lat, float lump)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (int j = 0; j <= lat; j++)
            for (int i = 0; i <= lon; i++)
            {
                float phi = Mathf.PI * j / lat, theta = Mathf.PI * 2f * (i % lon) / lon;
                var n = new Vector3(Mathf.Sin(phi) * Mathf.Cos(theta), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(theta));
                verts.Add(n * (0.5f + lump * Noise3(n * 1.7f + Vector3.one * 3f)));
                uvs.Add(new Vector2((float)i / lon, 1f - (float)j / lat));
            }
            int cols = lon + 1;
            for (int j = 0; j < lat; j++)
            for (int i = 0; i < lon; i++)
            {
                int a = j * cols + i, b = a + 1, c = a + cols, d = c + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
            var mesh = new Mesh { name = "ClayBall" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            var normals = mesh.normals;
            for (int j = 0; j <= lat; j++)
            {
                // Smooth across the UV seam, and point the poles straight out.
                int a = j * cols, b = j * cols + lon;
                var avg = (normals[a] + normals[b]).normalized;
                if (j == 0) avg = Vector3.up;
                if (j == lat) avg = Vector3.down;
                normals[a] = normals[b] = avg;
                if (j == 0 || j == lat) for (int i = 0; i <= lon; i++) normals[j * cols + i] = avg;
            }
            mesh.normals = normals;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------- Shared textures ----------------

        static Texture2D s_clayNormal, s_mottle, s_floorAlbedo, s_floorNormal, s_wallNormal, s_woodAlbedo, s_woodNormal, s_portrait, s_cobweb;

        public static Texture2D ClayNormal => s_clayNormal != null ? s_clayNormal : (s_clayNormal = MakeClayNormal());
        public static Texture2D Mottle => s_mottle != null ? s_mottle : (s_mottle = MakeMottle());
        public static Texture2D FloorAlbedo => s_floorAlbedo != null ? s_floorAlbedo : (s_floorAlbedo = MakeFloor(false));
        public static Texture2D FloorNormal => s_floorNormal != null ? s_floorNormal : (s_floorNormal = MakeFloor(true));
        public static Texture2D WallNormal => s_wallNormal != null ? s_wallNormal : (s_wallNormal = MakeWallNormal());
        public static Texture2D WoodAlbedo => s_woodAlbedo != null ? s_woodAlbedo : (s_woodAlbedo = MakeWood(false));
        public static Texture2D WoodNormal => s_woodNormal != null ? s_woodNormal : (s_woodNormal = MakeWood(true));
        public static Texture2D Portrait => s_portrait != null ? s_portrait : (s_portrait = MakePortrait());
        public static Texture2D Cobweb => s_cobweb != null ? s_cobweb : (s_cobweb = MakeCobweb());

        static Texture2D s_foliageAlbedo, s_foliageNormal, s_mossAlbedo, s_mossNormal;

        public static Texture2D FoliageAlbedo { get { if (s_foliageAlbedo == null) MakeFoliage(); return s_foliageAlbedo; } }
        public static Texture2D FoliageNormal { get { if (s_foliageNormal == null) MakeFoliage(); return s_foliageNormal; } }
        public static Texture2D MossAlbedo { get { if (s_mossAlbedo == null) MakeMoss(); return s_mossAlbedo; } }
        public static Texture2D MossNormal { get { if (s_mossNormal == null) MakeMoss(); return s_mossNormal; } }

        static Texture2D NewTexture(int w, int h, string name, bool linear, bool mips = true)
        {
            return new Texture2D(w, h, TextureFormat.RGBA32, mips, linear)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear,
                anisoLevel = 4,
            };
        }

        static Texture2D ToAlbedo(Color[] px, int w, int h, string name)
        {
            var tex = NewTexture(w, h, name, false);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Height field (wrapping) to a tangent-space normal map.</summary>
        static Texture2D ToNormalMap(float[] hgt, int w, int h, float strength, string name)
        {
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float dx = hgt[y * w + Wrap(x + 1, w)] - hgt[y * w + Wrap(x - 1, w)];
                float dy = hgt[Wrap(y + 1, h) * w + x] - hgt[Wrap(y - 1, h) * w + x];
                var n = new Vector3(-dx * strength, -dy * strength, 1f).normalized;
                px[y * w + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255f), (byte)((n.y * 0.5f + 0.5f) * 255f), (byte)((n.z * 0.5f + 0.5f) * 255f), 255);
            }
            var tex = NewTexture(w, h, name, true);
            tex.SetPixels32(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Press thumbprints into a height field: a shallow dent with faint whorl ridges.</summary>
        static void AddFingerprints(float[] hgt, int w, int h, int count, float rMin, float rMax, float amp, int seed)
        {
            var rng = new System.Random(seed);
            for (int k = 0; k < count; k++)
            {
                float cx = (float)rng.NextDouble() * w, cy = (float)rng.NextDouble() * h;
                float rx = Mathf.Lerp(rMin, rMax, (float)rng.NextDouble());
                float ry = rx * Mathf.Lerp(1.15f, 1.45f, (float)rng.NextDouble());
                float ang = (float)rng.NextDouble() * Mathf.PI;
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                float rings = Mathf.Lerp(4f, 6f, (float)rng.NextDouble());
                int ext = Mathf.CeilToInt(ry) + 1;
                for (int dy = -ext; dy <= ext; dy++)
                for (int dx = -ext; dx <= ext; dx++)
                {
                    float lx = (dx * ca + dy * sa) / rx, ly = (-dx * sa + dy * ca) / ry;
                    float d = Mathf.Sqrt(lx * lx + ly * ly);
                    if (d >= 1f) continue;
                    float mask = 1f - d * d;
                    mask *= mask;
                    float ridge = Mathf.Sin((d + lx * 0.15f) * rings * Mathf.PI * 2f);
                    int x = Wrap((int)cx + dx, w), y = Wrap((int)cy + dy, h);
                    hgt[y * w + x] += amp * (0.09f * ridge * mask - 0.6f * mask);
                }
            }
        }

        static Texture2D MakeClayNormal()
        {
            const int N = 256;
            var hgt = new float[N * N];
            var rng = new System.Random(5);
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
                hgt[y * N + x] = Tileable(x, y, N, N, 0.025f, 50f) * 3f + Tileable(x, y, N, N, 0.08f, 90f) * 0.8f
                               + (float)rng.NextDouble() * 0.05f;
            AddFingerprints(hgt, N, N, 26, 9f, 18f, 0.9f, 11);
            return ToNormalMap(hgt, N, N, 1.6f, "ClayNormal");
        }

        static Texture2D MakeMottle()
        {
            const int N = 256;
            var px = new Color[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float v = 0.84f + 0.13f * Tileable(x, y, N, N, 0.03f, 60f) + 0.05f * Tileable(x, y, N, N, 0.15f, 120f);
                px[y * N + x] = new Color(v, v, v, 1f);
            }
            return ToAlbedo(px, N, N, "ClayMottle");
        }

        // ---- Wall: baseboard, wood wainscot panels, chair rail, striped wallpaper, crown moulding ----
        // 256 x 512 covers 1.5 m along the wall by the full 3 m height (bottom row = floor level).

        const int WallW = 256, WallH = 512;
        const int WallBase = 24, WallWainTop = 162, WallRailTop = 180, WallCrown = 486;

        static bool WallPanel(int x, int y, out float edge)
        {
            int lx = x % 128;
            edge = Mathf.Min(Mathf.Min(lx - 14, 113 - lx), Mathf.Min(y - (WallBase + 16), (WallWainTop - 17) - y));
            return edge >= 0f;
        }

        static bool WallMotif(int x, int y)
        {
            int dx = x % 64 - 16;                     // centred in the wide stripe (stripe 0 of each pair)
            int my = Wrap(y - WallRailTop, 64) - 32;
            float outer = Mathf.Abs(dx) / 9f + Mathf.Abs(my) / 15f;
            float hole = Mathf.Abs(dx) / 5f + Mathf.Abs(my) / 9f;
            return (outer < 1f && hole > 1f) || Mathf.Abs(dx) + Mathf.Abs(my) < 3;
        }

        /// <summary>The wallpapered wall for one dimension, its paper in that dimension's colour (dusty and old).</summary>
        public static Texture2D MakeWallpaper(Color color)
        {
            var paper = Color.Lerp(color, new Color(0.40f, 0.36f, 0.44f), 0.45f) * 0.85f;
            var paperB = paper * 0.78f;
            var motif = Color.Lerp(paper, new Color(0.88f, 0.82f, 0.70f), 0.35f);
            var wood = new Color(0.34f, 0.21f, 0.14f);
            var woodDark = new Color(0.21f, 0.12f, 0.085f);
            var px = new Color[WallW * WallH];
            for (int y = 0; y < WallH; y++)
            for (int x = 0; x < WallW; x++)
            {
                Color c;
                if (y < WallBase) c = woodDark;
                else if (y < WallWainTop)
                {
                    c = WallPanel(x, y, out _) ? wood * 0.88f : wood;
                    c *= 0.93f + 0.07f * Mathf.Sin(y * 0.7f + 5f * Tileable(x, y, WallW, WallH, 0.02f, 30f));
                }
                else if (y < WallRailTop) c = woodDark * 1.1f;
                else if (y < WallCrown)
                {
                    int stripe = (x / 32) % 2;
                    c = stripe == 0 ? paper : paperB;
                    if (stripe == 0 && WallMotif(x, y)) c = motif;
                    if (x % 32 == 0) c = paperB * 0.8f;
                    // Damp stains seeping down from the top, like an old, neglected house.
                    float topness = (y - WallRailTop) / (float)(WallCrown - WallRailTop);
                    float stain = Mathf.SmoothStep(0.55f, 0.7f, Tileable(x, y, WallW, WallH, 0.012f, 40f) + topness * 0.12f);
                    c = Color.Lerp(c, c * 0.7f, stain * 0.8f);
                }
                else c = woodDark;

                c *= 0.9f + 0.14f * Tileable(x, y, WallW, WallH, 0.04f, 70f);
                c.a = 1f;
                px[y * WallW + x] = c;
            }
            return ToAlbedo(px, WallW, WallH, "Wallpaper");
        }

        static Texture2D MakeWallNormal()
        {
            var hgt = new float[WallW * WallH];
            for (int y = 0; y < WallH; y++)
            for (int x = 0; x < WallW; x++)
            {
                float v;
                if (y < WallBase) v = 1.0f - Mathf.Max(0, y - (WallBase - 5)) * 0.15f;
                else if (y < WallWainTop) v = WallPanel(x, y, out float e) ? 0.1f + 0.35f * Mathf.Clamp01(e / 8f) : 0.6f;
                else if (y < WallRailTop) v = 0.6f + 0.7f * Mathf.Sin(Mathf.PI * (y - WallWainTop) / (WallRailTop - WallWainTop));
                else if (y < WallCrown) v = (WallMotif(x, y) && (x / 32) % 2 == 0 ? 0.15f : 0f) - (x % 32 == 0 ? 0.1f : 0f);
                else v = 0.8f + 0.5f * Mathf.Sin(Mathf.PI * (y - WallCrown) / (WallH - WallCrown));
                hgt[y * WallW + x] = v + Tileable(x, y, WallW, WallH, 0.02f, 80f) * 2f;
            }
            AddFingerprints(hgt, WallW, WallH, 40, 7f, 13f, 0.8f, 21);
            return ToNormalMap(hgt, WallW, WallH, 1.4f, "WallNormal");
        }

        // ---- Floorboards: 256 x 256 covers 2 x 2 m; planks 0.25 m wide run along X ----

        static Texture2D MakeFloor(bool normal)
        {
            const int N = 256, Row = 32;
            var px = normal ? null : new Color[N * N];
            var hgt = normal ? new float[N * N] : null;
            var wood = new Color(0.42f, 0.27f, 0.17f);
            var groove = new Color(0.16f, 0.10f, 0.07f);
            var nail = new Color(0.16f, 0.15f, 0.16f);

            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                int row = y / Row, ly = y % Row;
                int jointA = (row * 97 + 23) % N;
                bool two = row % 4 == 2; // mostly long 2 m planks, the odd row of 1 m ones
                int dA = Mathf.Min(Wrap(x - jointA, N), Wrap(jointA - x, N));
                int jointB = (jointA + N / 2) % N;
                int dB = two ? Mathf.Min(Wrap(x - jointB, N), Wrap(jointB - x, N)) : 999;
                int dJoint = Mathf.Min(dA, dB);
                int seg = two && Wrap(x - jointA, N) >= N / 2 ? 1 : 0;
                int dGroove = Mathf.Min(ly, Row - 1 - ly);
                float edge = Mathf.Min(dJoint, dGroove);
                bool isGroove = edge < 1.5f;

                // Two nails at the end of each plank.
                bool isNail = false;
                foreach (int jx in two ? new[] { jointA, jointB } : new[] { jointA })
                for (int sgn = -1; sgn <= 1; sgn += 2)
                {
                    int nx = Wrap(jx + sgn * 5, N);
                    float ddx = Mathf.Min(Wrap(x - nx, N), Wrap(nx - x, N));
                    if (ddx * ddx + (ly - 9) * (ly - 9) < 3f || ddx * ddx + (ly - 22) * (ly - 22) < 3f) isNail = true;
                }

                float grain = Mathf.Sin(ly * 0.8f + 4f * Tileable(x, y, N, N, 0.02f, 30f));
                if (normal)
                {
                    float v = isGroove ? -1f : 0.3f * Mathf.Clamp01(edge / 3f) + grain * 0.05f;
                    if (isNail) v -= 0.2f;
                    hgt[y * N + x] = v + Tileable(x, y, N, N, 0.025f, 55f) * 1.0f;
                }
                else
                {
                    float tint = 0.85f + 0.25f * Hash01(row * 7 + seg * 131);
                    Color c = isGroove ? groove : isNail ? nail : wood * tint * (0.92f + 0.08f * grain);
                    c *= 0.9f + 0.14f * Tileable(x, y, N, N, 0.04f, 75f);
                    c.a = 1f;
                    px[y * N + x] = c;
                }
            }

            if (!normal) return ToAlbedo(px, N, N, "Floorboards");
            AddFingerprints(hgt, N, N, 30, 7f, 13f, 0.7f, 31);
            return ToNormalMap(hgt, N, N, 1.4f, "FloorNormal");
        }

        // ---- Dark wood with vertical grain (newel posts) ----

        static Texture2D MakeWood(bool normal)
        {
            const int W = 128, H = 256;
            var px = normal ? null : new Color[W * H];
            var hgt = normal ? new float[W * H] : null;
            var wood = new Color(0.36f, 0.22f, 0.15f);
            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                float grain = Mathf.Sin(x * 0.55f + 5f * Tileable(x, y, W, H, 0.03f, 33f));
                if (normal) hgt[y * W + x] = grain * 0.1f + Tileable(x, y, W, H, 0.03f, 44f) * 1.5f;
                else
                {
                    var c = wood * (0.88f + 0.1f * grain) * (0.9f + 0.14f * Tileable(x, y, W, H, 0.05f, 66f));
                    c.a = 1f;
                    px[y * W + x] = c;
                }
            }
            if (!normal) return ToAlbedo(px, W, H, "Wood");
            AddFingerprints(hgt, W, H, 16, 6f, 12f, 0.7f, 41);
            return ToNormalMap(hgt, W, H, 1.4f, "WoodNormal");
        }

        // ---- A portrait of a pale lady with black button eyes ----

        static Texture2D MakePortrait()
        {
            const int W = 128, H = 160;
            var px = new Color[W * H];
            var bg = new Color(0.20f, 0.30f, 0.30f);
            var dress = new Color(0.20f, 0.10f, 0.20f);
            var skin = new Color(0.86f, 0.80f, 0.72f);
            var hair = new Color(0.12f, 0.07f, 0.07f);
            var button = new Color(0.04f, 0.04f, 0.05f);
            var lip = new Color(0.35f, 0.12f, 0.14f);

            bool In(float x, float y, float cx, float cy, float rx, float ry) => (x - cx) * (x - cx) / (rx * rx) + (y - cy) * (y - cy) / (ry * ry) < 1f;

            for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
            {
                // Background darkening toward the edges.
                float vx = (x - W / 2f) / (W / 2f), vy = (y - H / 2f) / (H / 2f);
                Color c = bg * (1f - 0.45f * Mathf.Clamp01(vx * vx + vy * vy - 0.2f));
                if (In(x, y, 64, 8, 52, 40)) c = dress;
                if (In(x, y, 64, 52, 9, 16)) c = skin * 0.9f;          // neck
                if (In(x, y, 64, 100, 31, 38)) c = hair;
                if (In(x, y, 64, 92, 24, 30)) c = skin;
                if (In(x, y, 64, 74, 7, 2.2f)) c = lip;

                // Button eyes: black discs with a rim and four thread holes.
                foreach (int ex in new[] { 54, 74 })
                {
                    float dx = x - ex, dy = y - 96;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < 6.5f)
                    {
                        c = d > 5f ? button * 3f : button;
                        if ((Mathf.Abs(Mathf.Abs(dx) - 1.8f) < 0.9f) && (Mathf.Abs(Mathf.Abs(dy) - 1.8f) < 0.9f)) c = new Color(0.3f, 0.3f, 0.32f);
                    }
                }

                c *= 0.88f + 0.16f * Tileable(x, y, W, H, 0.06f, 77f);
                c.a = 1f;
                px[y * W + x] = c;
            }
            var tex = ToAlbedo(px, W, H, "Portrait");
            tex.wrapMode = TextureWrapMode.Clamp;
            return tex;
        }

        // ---- Wisp Woods: dense leaves (hedges, canopies) and a mossy forest floor ----

        /// <summary>Overlapping leaves with dark gaps between; later leaves sit on top. Tiles (wraps).</summary>
        static void MakeFoliage()
        {
            const int N = 256, count = 900;
            var rng = new System.Random(77);
            var px = new Color[N * N];
            var hgt = new float[N * N];
            var gap = new Color(0.02f, 0.05f, 0.04f);
            for (int i = 0; i < px.Length; i++) { px[i] = gap; hgt[i] = -0.6f; }

            for (int k = 0; k < count; k++)
            {
                float cx = (float)rng.NextDouble() * N, cy = (float)rng.NextDouble() * N;
                float rx = Mathf.Lerp(5f, 9f, (float)rng.NextDouble());
                float ry = rx * Mathf.Lerp(0.45f, 0.6f, (float)rng.NextDouble());
                float ang = (float)rng.NextDouble() * Mathf.PI;
                float ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                var shade = Color.Lerp(new Color(0.10f, 0.30f, 0.16f), new Color(0.26f, 0.52f, 0.26f), (float)rng.NextDouble());
                shade = Color.Lerp(shade, new Color(0.10f, 0.32f, 0.30f), (float)rng.NextDouble() * 0.4f); // some blue-green
                float layer = k / (float)count;
                int ext = Mathf.CeilToInt(rx) + 1;
                for (int dy = -ext; dy <= ext; dy++)
                for (int dx = -ext; dx <= ext; dx++)
                {
                    float lx = (dx * ca + dy * sa) / rx, ly = (-dx * sa + dy * ca) / ry;
                    float d2 = lx * lx + ly * ly;
                    if (d2 >= 1f) continue;
                    int idx = Wrap((int)cy + dy, N) * N + Wrap((int)cx + dx, N);
                    float h = layer * 0.6f + (1f - d2) * 0.5f;
                    if (h <= hgt[idx]) continue;
                    hgt[idx] = h;
                    float vein = Mathf.Abs(ly) < 0.08f ? 0.82f : 1f;
                    var c = shade * (0.7f + 0.4f * (1f - d2)) * vein;
                    c.a = 1f;
                    px[idx] = c;
                }
            }
            s_foliageAlbedo = ToAlbedo(px, N, N, "Foliage");
            s_foliageNormal = ToNormalMap(hgt, N, N, 2.2f, "FoliageNormal");
        }

        /// <summary>Dark soil with mossy patches, pebbles and a few fallen leaves. Tiles (wraps).</summary>
        static void MakeMoss()
        {
            const int N = 256;
            var rng = new System.Random(91);
            var px = new Color[N * N];
            var hgt = new float[N * N];
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float n1 = Tileable(x, y, N, N, 0.03f, 20f), n2 = Tileable(x, y, N, N, 0.12f, 45f);
                float moss = Mathf.SmoothStep(0.42f, 0.55f, n1 + (n2 - 0.5f) * 0.3f);
                var soil = new Color(0.17f, 0.13f, 0.09f) * (0.8f + 0.4f * n2);
                var green = new Color(0.15f, 0.32f, 0.15f) * (0.75f + 0.5f * n2);
                var c = Color.Lerp(soil, green, moss);
                c.a = 1f;
                px[y * N + x] = c;
                hgt[y * N + x] = moss * 0.6f + n2 * 0.8f + (float)rng.NextDouble() * 0.08f * moss;
            }

            void Blob(int count, float rMin, float rMax, Color a, Color b, float height)
            {
                for (int k = 0; k < count; k++)
                {
                    float cx = (float)rng.NextDouble() * N, cy = (float)rng.NextDouble() * N;
                    float rx = Mathf.Lerp(rMin, rMax, (float)rng.NextDouble()), ry = rx * Mathf.Lerp(0.5f, 0.9f, (float)rng.NextDouble());
                    float ang = (float)rng.NextDouble() * Mathf.PI, ca = Mathf.Cos(ang), sa = Mathf.Sin(ang);
                    var col = Color.Lerp(a, b, (float)rng.NextDouble());
                    int ext = Mathf.CeilToInt(rx) + 1;
                    for (int dy = -ext; dy <= ext; dy++)
                    for (int dx = -ext; dx <= ext; dx++)
                    {
                        float lx = (dx * ca + dy * sa) / rx, ly = (-dx * sa + dy * ca) / ry;
                        float d2 = lx * lx + ly * ly;
                        if (d2 >= 1f) continue;
                        int idx = Wrap((int)cy + dy, N) * N + Wrap((int)cx + dx, N);
                        var cc = col * (0.75f + 0.35f * (1f - d2));
                        cc.a = 1f;
                        px[idx] = cc;
                        hgt[idx] += height * (1f - d2);
                    }
                }
            }
            Blob(45, 2f, 5f, new Color(0.26f, 0.26f, 0.28f), new Color(0.38f, 0.37f, 0.36f), 0.8f);   // pebbles
            Blob(25, 4f, 7f, new Color(0.30f, 0.16f, 0.08f), new Color(0.42f, 0.26f, 0.10f), 0.3f);   // fallen leaves

            s_mossAlbedo = ToAlbedo(px, N, N, "Moss");
            s_mossNormal = ToNormalMap(hgt, N, N, 1.6f, "MossNormal");
        }

        // ---- Cobweb anchored in the top-left corner (alpha cut-out) ----

        static Texture2D MakeCobweb()
        {
            const int N = 128;
            var px = new Color[N * N];
            const int spokes = 7;
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = x, dy = N - 1 - y;          // distance right and down from the corner
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float theta = Mathf.Atan2(dy, dx);    // 0 = along the top edge, pi/2 = down the side
                float a = 0f;

                // Spokes radiating from the corner.
                if (r < 122f)
                    for (int k = 0; k < spokes; k++)
                    {
                        float tk = (k + 0.5f) / spokes * Mathf.PI * 0.5f;
                        float dist = r * Mathf.Abs(Mathf.Sin(theta - tk));
                        if (Mathf.Cos(theta - tk) > 0f) a = Mathf.Max(a, 1.4f - dist);
                    }

                // Sagging rings between the spokes.
                float f = theta / (Mathf.PI * 0.5f) * spokes - 0.5f;
                float between = f - Mathf.Floor(f);
                for (int m = 0; m < 6; m++)
                {
                    float ringR = 16f + 17f * m + 5f * Mathf.Sin(Mathf.PI * between);
                    if (r < 112f && theta > 0.08f && theta < Mathf.PI * 0.5f - 0.08f)
                        a = Mathf.Max(a, 1.3f - Mathf.Abs(r - ringR));
                }

                px[y * N + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
            var tex = NewTexture(N, N, "Cobweb", false, mips: false);
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels(px);
            tex.Apply(false);
            return tex;
        }
    }
}
