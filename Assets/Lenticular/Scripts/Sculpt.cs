using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>How the end of a limb or lathe is closed.</summary>
    internal enum Cap { None, Flat, Round }

    /// <summary>A point on a limb's path: a joint, and a position in that joint's own space.</summary>
    internal struct Jt
    {
        public Transform bone;
        public Vector3 local;
        public Jt(Transform bone, Vector3 local) { this.bone = bone; this.local = local; }
    }

    /// <summary>
    /// A cross-section along a limb or lathe: where it is (u), its half-width (rx) and half-depth
    /// (rz), an offset of its centre (ox sideways, oz forward) and how square it is (n: 2 = an
    /// ellipse, 4 = a rounded square, 1 = a diamond). Giving a material changes the surface's
    /// material from here on. Two keys at the same u make a step (a cuff, a hem, a ledge).
    /// </summary>
    internal struct Key
    {
        public float u, rx, rz, ox, oz, n;
        public Material mat;
        public Key(float u, float rx, float rz, Material mat = null, float ox = 0f, float oz = 0f, float n = 2f)
        { this.u = u; this.rx = rx; this.rz = rz; this.mat = mat; this.ox = ox; this.oz = oz; this.n = n; }
    }

    /// <summary>
    /// Cloth round the hips that the legs push about: from "from" down to "to" (in the limb's u),
    /// each side of the cloth follows the thigh on that side more and more (up to "max" at the hem),
    /// so a striding leg carries its side of a kilt or jacket with it instead of poking through.
    /// </summary>
    internal struct Skirt
    {
        public Transform left, right;
        public float from, to, max;
        public Skirt(Transform left, Transform right, float from, float to, float max = 0.9f)
        { this.left = left; this.right = right; this.from = from; this.to = to; this.max = max; }
    }

    /// <summary>One row of a panel laid on a surface: at u it spans from angle a to angle b (degrees; 0 = front, 90 = the figure's right).</summary>
    internal struct Row
    {
        public float u, a, b;
        public Row(float u, float a, float b) { this.u = u; this.a = a; this.b = b; }
    }

    internal struct Ring
    {
        public Vector3 p, side, fwd, tan;
        public float rx, rz, n, u, len;
        public int b0, b1;
        public float w1;
        public int sub;
    }

    /// <summary>
    /// Builds a runner as ONE skinned mesh instead of a pile of separate primitives. Limbs are
    /// smooth tapered tubes whose skin bends at the joints, bodies are lofted from cross-sections,
    /// clothes are panels laid on those surfaces (so nothing can poke through them), and rigid
    /// things (helmets, weapons, vehicle bodies) are rounded shapes bound to a single joint. Each
    /// material becomes a sub-mesh. The finished mesh is kept and shared, so rebuilding a runner
    /// (which happens often) only makes its joints and one renderer.
    ///
    /// Every shape call must be made the same way on every build: when the mesh is already cached
    /// the calls only note their joints and materials (in order) and skip the geometry.
    /// </summary>
    internal sealed class Sculpt
    {
        static readonly Dictionary<string, Mesh> s_cache = new Dictionary<string, Mesh>();

        public readonly Transform Root;
        /// <summary>True when the geometry is really being made (false: the cached mesh is reused).</summary>
        public readonly bool Fresh;

        readonly string _key;
        readonly List<Transform> _bones = new List<Transform>();
        readonly List<Matrix4x4> _binds = new List<Matrix4x4>();
        readonly Dictionary<Transform, int> _boneIx = new Dictionary<Transform, int>();
        readonly List<Material> _mats = new List<Material>();
        readonly Dictionary<Material, int> _matIx = new Dictionary<Material, int>();
        readonly List<Vector3> _v = new List<Vector3>(), _n = new List<Vector3>();
        readonly List<Vector2> _uv = new List<Vector2>();
        readonly List<BoneWeight> _bw = new List<BoneWeight>();
        readonly List<List<int>> _tris = new List<List<int>>();
        readonly Matrix4x4 _rootInv;
        Matrix4x4 _m = Matrix4x4.identity; // current joint's space -> the runner's space
        int _bone;
        Mesh _mesh;

        Sculpt(Transform root, string key)
        {
            Root = root;
            _key = key;
            Fresh = !(s_cache.TryGetValue(key, out _mesh) && _mesh != null);
            _rootInv = root.worldToLocalMatrix;
            On(root);
        }

        /// <summary>Scenery being sculpted: overlapping boxes' faces are kept off each other's planes (see FaceApart). Runners are left exactly as drawn.</summary>
        public static bool KeepApart;
        readonly FaceApart _apart = KeepApart ? new FaceApart() : null;

        public static Sculpt Begin(Transform root, string key) => new Sculpt(root, key);

        // (Play mode can start without reloading scripts: never carry meshes over from the last run.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_cache.Clear();

        /// <summary>Forget every cached mesh (they're rebuilt on next use).</summary>
        public static void ClearCache() => s_cache.Clear();

        // ---------------- joints, materials, vertices ----------------

        int Bone(Transform t)
        {
            if (_boneIx.TryGetValue(t, out int i)) return i;
            i = _bones.Count;
            _bones.Add(t);
            _binds.Add(t.worldToLocalMatrix * Root.localToWorldMatrix); // (the joint as it stands now is its rest pose)
            _boneIx[t] = i;
            return i;
        }

        int Sub(Material m)
        {
            if (_matIx.TryGetValue(m, out int i)) return i;
            i = _mats.Count;
            _mats.Add(m);
            _tris.Add(new List<int>());
            _matIx[m] = i;
            return i;
        }

        /// <summary>The shapes that follow are fixed to this joint and given in its own space.</summary>
        public Sculpt On(Transform bone)
        {
            _bone = Bone(bone);
            _m = _rootInv * bone.localToWorldMatrix;
            return this;
        }

        int Vert(Vector3 p, Vector3 n, Vector2 uv, int b0, int b1, float w1)
        {
            // (A zero or NaN normal shades as NaN, which bloom spreads into a bright flash: never let one through.)
            if (!(n.sqrMagnitude > 0.25f)) n = n.sqrMagnitude > 1e-30f ? n / n.magnitude : Vector3.up;
            _v.Add(p); _n.Add(n); _uv.Add(uv);
            var w = new BoneWeight();
            if (w1 <= 0.001f || b1 == b0) { w.boneIndex0 = b0; w.weight0 = 1f; }
            else if (w1 > 0.5f) { w.boneIndex0 = b1; w.weight0 = w1; w.boneIndex1 = b0; w.weight1 = 1f - w1; }
            else { w.boneIndex0 = b0; w.weight0 = 1f - w1; w.boneIndex1 = b1; w.weight1 = w1; }
            _bw.Add(w);
            return _v.Count - 1;
        }

        // A triangle, wound to face the way its corners' normals point.
        void Tri(int s, int a, int b, int c)
        {
            var n = Vector3.Cross(_v[b] - _v[a], _v[c] - _v[a]);
            if (n.sqrMagnitude < 1e-16f) return; // (no area: a pole or a closed step)
            var list = _tris[s];
            if (Vector3.Dot(n, _n[a] + _n[b] + _n[c]) >= 0f) { list.Add(a); list.Add(b); list.Add(c); }
            else { list.Add(a); list.Add(c); list.Add(b); }
        }

        void Quad(int s, int a, int b, int c, int d) { Tri(s, a, b, c); Tri(s, a, c, d); }

        static float Pw(float v, float e) => e == 1f ? v : v >= 0f ? Mathf.Pow(v, e) : -Mathf.Pow(-v, e);

        static Vector3 Perp(Vector3 t)
        {
            var p = Vector3.Cross(t, Mathf.Abs(t.y) < 0.9f ? Vector3.up : Vector3.right);
            return p.normalized;
        }

        // ---------------- rounded solids (fixed to the current joint) ----------------

        /// <summary>
        /// An ellipsoid of the given size. sq below 1 squares it off toward a rounded box (0.5 is a
        /// soft pillow). latFrom/latTo keep only a band of it (a dome, a bowl, a cap).
        /// </summary>
        public void Ball(Material mat, Vector3 c, Vector3 size, Quaternion? rot = null, float sq = 1f, int lon = 16, int lat = 10,
            float latFrom = -90f, float latTo = 90f)
        {
            int s = Sub(mat);
            if (!Fresh) return;
            BallAt(s, _m * Matrix4x4.TRS(c, rot ?? Quaternion.identity, Vector3.one), size, sq, lon, lat, latFrom, latTo, _bone, _bone, 0f);
        }

        /// <summary>
        /// A small rounded thing set on a limb's or body's surface at (u, angle), moving with the
        /// skin there: a button, a stud, a badge, an eye. Its z axis points out of the surface.
        /// </summary>
        public void Stud(Surface surf, Material mat, float u, float deg, Vector3 size, float lift = 0f, float sq = 1f, float spin = 0f, Vector3 off = default)
        {
            int s = Sub(mat);
            if (!Fresh || surf == null) return;
            surf.Eval(u, deg, out var p, out var nrm, out int b0, out int b1, out float w1);
            var up = Vector3.up - nrm * Vector3.Dot(Vector3.up, nrm);
            if (up.sqrMagnitude < 1e-6f) up = Vector3.forward;
            var rot = Quaternion.LookRotation(nrm, up.normalized) * Quaternion.Euler(0f, 0f, spin);
            BallAt(s, Matrix4x4.TRS(p + nrm * lift + rot * off, rot, Vector3.one), size, sq, 10, 6, -90f, 90f, b0, b1, w1);
        }

        void BallAt(int s, Matrix4x4 m, Vector3 size, float sq, int lon, int lat, float latFrom, float latTo, int b0, int b1, float w1)
        {
            var h = new Vector3(Mathf.Max(Mathf.Abs(size.x), 1e-4f), Mathf.Max(Mathf.Abs(size.y), 1e-4f), Mathf.Max(Mathf.Abs(size.z), 1e-4f)) * 0.5f;
            float pe = Mathf.Max(0.05f, 2f / sq - 1f);
            int start = _v.Count;
            for (int y = 0; y <= lat; y++)
            {
                float la = Mathf.Lerp(latFrom, latTo, y / (float)lat) * Mathf.Deg2Rad;
                float cl = Pw(Mathf.Max(0f, Mathf.Cos(la)), sq), sl = Pw(Mathf.Sin(la), sq);
                for (int x = 0; x <= lon; x++)
                {
                    float lo = x / (float)lon * Mathf.PI * 2f;
                    var d = new Vector3(cl * Pw(Mathf.Sin(lo), sq), sl, cl * Pw(Mathf.Cos(lo), sq));
                    var g = new Vector3(Pw(d.x, pe) / h.x, Pw(d.y, pe) / h.y, Pw(d.z, pe) / h.z);
                    if (g.sqrMagnitude < 1e-12f) g = d;
                    Vert(m.MultiplyPoint3x4(Vector3.Scale(d, h)), m.MultiplyVector(g).normalized, new Vector2(x / (float)lon, y / (float)lat), b0, b1, w1);
                }
            }
            int cols = lon + 1;
            for (int y = 0; y < lat; y++)
            for (int x = 0; x < lon; x++)
            {
                int i = start + y * cols + x;
                Quad(s, i, i + 1, i + cols + 1, i + cols);
            }
        }

        /// <summary>A box with rounded edges and corners (bevel = the rounding's radius; 0 = sharp).</summary>
        public void Box(Material mat, Vector3 c, Vector3 size, float bevel = 0.008f, Quaternion? rot = null, int seg = 2, float uvPerMetre = 0f)
        {
            int s = Sub(mat);
            if (!Fresh) return;
            var m = _m * Matrix4x4.TRS(c, rot ?? Quaternion.identity, Vector3.one);
            var h = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)) * 0.5f;
            if (_apart != null)
            {
                var shift = Vector3.zero;
                _apart.Place(m, ref shift, ref h);
                if (!shift.Equals(Vector3.zero)) m *= Matrix4x4.Translate(shift);
            }
            float r = Mathf.Min(bevel, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.98f);
            bool round = r > 1e-5f && seg > 0;
            for (int axis = 0; axis < 3; axis++)
            for (int sign = -1; sign <= 1; sign += 2)
            {
                int ua = (axis + 1) % 3, va = (axis + 2) % 3;
                float[] cu = Coords(h[ua], r, round ? seg : 0), cv = Coords(h[va], r, round ? seg : 0);
                int start = _v.Count;
                for (int j = 0; j < cv.Length; j++)
                for (int i = 0; i < cu.Length; i++)
                {
                    var p = Vector3.zero;
                    p[axis] = sign * h[axis]; p[ua] = cu[i]; p[va] = cv[j];
                    Vector3 pos, nrm;
                    if (round)
                    {
                        var inner = new Vector3(Mathf.Clamp(p.x, -(h.x - r), h.x - r), Mathf.Clamp(p.y, -(h.y - r), h.y - r), Mathf.Clamp(p.z, -(h.z - r), h.z - r));
                        nrm = (p - inner).normalized;
                        pos = inner + nrm * r;
                    }
                    else { nrm = Vector3.zero; nrm[axis] = sign; pos = p; }
                    // (Each face spans the texture once; or, for a pattern, the texture repeats per metre.)
                    var uv = uvPerMetre > 0f ? new Vector2((cu[i] + h[ua]) * uvPerMetre, (cv[j] + h[va]) * uvPerMetre)
                        : new Vector2((cu[i] + h[ua]) / (2f * h[ua]), (cv[j] + h[va]) / (2f * h[va]));
                    Vert(m.MultiplyPoint3x4(pos), m.MultiplyVector(nrm).normalized, uv, _bone, _bone, 0f);
                }
                for (int j = 0; j + 1 < cv.Length; j++)
                for (int i = 0; i + 1 < cu.Length; i++)
                {
                    int k = start + j * cu.Length + i;
                    Quad(s, k, k + 1, k + cu.Length + 1, k + cu.Length);
                }
            }
        }

        static float[] Coords(float h, float r, int seg)
        {
            if (seg <= 0) return new[] { -h, h };
            var list = new float[2 * seg + 2];
            float a = h - r;
            for (int i = 0; i < seg; i++)
            {
                float t = r * Mathf.Tan(Mathf.PI * 0.25f * (seg - i) / seg);
                list[i] = -a - t;
                list[2 * seg + 1 - i] = a + t;
            }
            list[seg] = -a; list[seg + 1] = a;
            return list;
        }

        /// <summary>
        /// A gable: the wedge under a pitched roof (a triangular prism with crisp edges). Its foot
        /// is "width" across the local X at c, its ridge "rise" above the middle of that, and it
        /// runs "length" along the local Z. (A roof, a ridge tent, a ramp, a pediment.)
        /// </summary>
        public void Gable(Material mat, Vector3 c, float width, float rise, float length, Quaternion? rot = null, float uvPerMetre = 0f)
        {
            int s = Sub(mat);
            if (!Fresh) return;
            var m = _m * Matrix4x4.TRS(c, rot ?? Quaternion.identity, Vector3.one);
            float hw = Mathf.Abs(width) * 0.5f, hl = Mathf.Abs(length) * 0.5f, slope = Mathf.Sqrt(hw * hw + rise * rise);
            Vector2 Uv(float a, float b, float aMax, float bMax) => uvPerMetre > 0f ? new Vector2(a * uvPerMetre, b * uvPerMetre) : new Vector2(a / aMax, b / bMax);
            int P(float x, float y, float z, Vector3 n, Vector2 uv) => Vert(m.MultiplyPoint3x4(new Vector3(x, y, z)), m.MultiplyVector(n).normalized, uv, _bone, _bone, 0f);
            // The two ends.
            foreach (float e in new[] { -1f, 1f })
            {
                var n = new Vector3(0f, 0f, e);
                Tri(s, P(-hw, 0f, e * hl, n, Uv(0f, 0f, 2f * hw, rise)), P(hw, 0f, e * hl, n, Uv(2f * hw, 0f, 2f * hw, rise)), P(0f, rise, e * hl, n, Uv(hw, rise, 2f * hw, rise)));
            }
            // The two slopes, and the floor.
            foreach (float e in new[] { -1f, 1f })
            {
                var n = new Vector3(e * rise, hw, 0f);
                Quad(s, P(e * hw, 0f, -hl, n, Uv(0f, 0f, 2f * hl, slope)), P(e * hw, 0f, hl, n, Uv(2f * hl, 0f, 2f * hl, slope)),
                    P(0f, rise, hl, n, Uv(2f * hl, slope, 2f * hl, slope)), P(0f, rise, -hl, n, Uv(0f, slope, 2f * hl, slope)));
            }
            Quad(s, P(-hw, 0f, -hl, Vector3.down, Uv(0f, 0f, 2f * hw, 2f * hl)), P(hw, 0f, -hl, Vector3.down, Uv(2f * hw, 0f, 2f * hw, 2f * hl)),
                P(hw, 0f, hl, Vector3.down, Uv(2f * hw, 2f * hl, 2f * hw, 2f * hl)), P(-hw, 0f, hl, Vector3.down, Uv(0f, 2f * hl, 2f * hw, 2f * hl)));
        }

        /// <summary>A ring (doughnut) lying in the local XZ plane of the given rotation: radius R, tube radius r (ry = the tube's height, if different).</summary>
        public void Torus(Material mat, Vector3 c, float R, float r, Quaternion? rot = null, int segs = 20, int tube = 8, float ry = -1f, float squashZ = 1f)
        {
            int s = Sub(mat);
            if (!Fresh) return;
            if (ry < 0f) ry = r;
            var m = _m * Matrix4x4.TRS(c, rot ?? Quaternion.identity, new Vector3(1f, 1f, squashZ));
            int start = _v.Count;
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int j = 0; j <= tube; j++)
                {
                    float b = j / (float)tube * Mathf.PI * 2f;
                    var nrm = dir * Mathf.Cos(b) + Vector3.up * Mathf.Sin(b);
                    var pos = dir * (R + r * Mathf.Cos(b)) + Vector3.up * (ry * Mathf.Sin(b));
                    Vert(m.MultiplyPoint3x4(pos), m.MultiplyVector(nrm).normalized, new Vector2(i / (float)segs, j / (float)tube), _bone, _bone, 0f);
                }
            }
            for (int i = 0; i < segs; i++)
            for (int j = 0; j < tube; j++)
            {
                int k = start + i * (tube + 1) + j;
                Quad(s, k, k + 1, k + tube + 2, k + tube + 1);
            }
        }

        /// <summary>
        /// A flat plate cut to an outline (x, y in the plate's own plane, at the given place and
        /// turn), "half" thick each side, with crisp edges. The outline must be seen whole from its
        /// centre (a blade, a fin, a shield, a leaf).
        /// </summary>
        public void Slab(Material mat, IList<Vector2> outline, float half, Vector3 c, Quaternion? rot = null, Vector2? centre = null)
        {
            int s = Sub(mat);
            if (!Fresh) return;
            var m = _m * Matrix4x4.TRS(c, rot ?? Quaternion.identity, Vector3.one);
            int n = outline.Count;
            Vector2 mid;
            if (centre.HasValue) mid = centre.Value;
            else { mid = Vector2.zero; foreach (var p in outline) mid += p; mid /= n; }
            foreach (float z in new[] { half, -half })
            {
                var nrm = m.MultiplyVector(new Vector3(0f, 0f, Mathf.Sign(z))).normalized;
                int start = _v.Count;
                for (int i = 0; i < n; i++) Vert(m.MultiplyPoint3x4(new Vector3(outline[i].x, outline[i].y, z)), nrm, Vector2.zero, _bone, _bone, 0f); // (uv 0 at the rim: ink shaders outline it)
                int mi = Vert(m.MultiplyPoint3x4(new Vector3(mid.x, mid.y, z)), nrm, new Vector2(0.5f, 0.5f), _bone, _bone, 0f);
                for (int i = 0; i < n; i++) Tri(s, mi, start + i, start + (i + 1) % n);
            }
            for (int i = 0; i < n; i++)
            {
                var a = outline[i]; var b = outline[(i + 1) % n];
                var d = (b - a).normalized;
                var o = new Vector2(d.y, -d.x);
                if (Vector2.Dot(o, (a + b) * 0.5f - mid) < 0f) o = -o;
                var nrm = m.MultiplyVector(new Vector3(o.x, o.y, 0f)).normalized;
                int k = _v.Count;
                Vert(m.MultiplyPoint3x4(new Vector3(a.x, a.y, half)), nrm, Vector2.zero, _bone, _bone, 0f);
                Vert(m.MultiplyPoint3x4(new Vector3(b.x, b.y, half)), nrm, Vector2.zero, _bone, _bone, 0f);
                Vert(m.MultiplyPoint3x4(new Vector3(b.x, b.y, -half)), nrm, Vector2.zero, _bone, _bone, 0f);
                Vert(m.MultiplyPoint3x4(new Vector3(a.x, a.y, -half)), nrm, Vector2.zero, _bone, _bone, 0f);
                Quad(s, k, k + 1, k + 2, k + 3);
            }
        }

        /// <summary>
        /// Any smooth surface from a rule: f(s, t) gives the point for s and t from 0 to 1. wrapS
        /// joins the s edges into a tube. twoSided gives it a back (a cloth, a brim, a fin).
        /// </summary>
        public void Grid(Material mat, int ns, int nt, System.Func<float, float, Vector3> f, bool wrapS = false, bool twoSided = false, bool flip = false)
        {
            int s = Sub(mat);
            if (!Fresh) return;
            var pts = new Vector3[(ns + 1) * (nt + 1)];
            for (int j = 0; j <= nt; j++)
            for (int i = 0; i <= ns; i++)
                pts[j * (ns + 1) + i] = _m.MultiplyPoint3x4(f(i / (float)ns, j / (float)nt));
            var nrm = new Vector3[pts.Length];
            for (int j = 0; j <= nt; j++)
            for (int i = 0; i <= ns; i++)
            {
                int i0 = wrapS ? (i - 1 + ns) % ns : Mathf.Max(i - 1, 0), i1 = wrapS ? (i + 1) % ns : Mathf.Min(i + 1, ns);
                int j0 = Mathf.Max(j - 1, 0), j1 = Mathf.Min(j + 1, nt);
                var n = Vector3.Cross(pts[j * (ns + 1) + i1] - pts[j * (ns + 1) + i0], pts[j1 * (ns + 1) + i] - pts[j0 * (ns + 1) + i]);
                if (n.sqrMagnitude < 1e-24f) n = Vector3.up; else n /= n.magnitude;
                nrm[j * (ns + 1) + i] = flip ? -n : n;
            }
            for (int side = 0; side < (twoSided ? 2 : 1); side++)
            {
                int start = _v.Count;
                for (int k = 0; k < pts.Length; k++)
                    Vert(pts[k], side == 0 ? nrm[k] : -nrm[k], new Vector2((k % (ns + 1)) / (float)ns, (k / (ns + 1)) / (float)nt), _bone, _bone, 0f);
                for (int j = 0; j < nt; j++)
                for (int i = 0; i < ns; i++)
                {
                    int k = start + j * (ns + 1) + i;
                    Quad(s, k, k + 1, k + ns + 2, k + ns + 1);
                }
            }
        }

        /// <summary>Copy an existing mesh in (fixed to the current joint).</summary>
        public void Add(Material mat, Mesh mesh, Vector3 pos, Vector3 scale, Quaternion? rot = null)
        {
            int s = Sub(mat);
            if (!Fresh || mesh == null) return;
            var m = _m * Matrix4x4.TRS(pos, rot ?? Quaternion.identity, scale);
            var nm = m.inverse.transpose;
            var vs = mesh.vertices; var ns = mesh.normals; var uvs = mesh.uv; var tris = mesh.triangles;
            int start = _v.Count;
            for (int i = 0; i < vs.Length; i++)
                Vert(m.MultiplyPoint3x4(vs[i]), ns.Length == vs.Length ? nm.MultiplyVector(ns[i]).normalized : Vector3.up, uvs.Length == vs.Length ? uvs[i] : Vector2.zero, _bone, _bone, 0f);
            bool mirrored = m.determinant < 0f;
            var list = _tris[s];
            for (int i = 0; i + 2 < tris.Length; i += 3)
            {
                list.Add(start + tris[i]);
                list.Add(start + tris[mirrored ? i + 2 : i + 1]);
                list.Add(start + tris[mirrored ? i + 1 : i + 2]);
            }
        }

        // ---------------- lofts: limbs, bodies, lathes ----------------

        struct Sample { public float u, rx, rz, ox, oz, n; public int sub; public bool runStart; }

        // Turn keys into evenly spaced cross-sections: smooth between keys, a break at each step.
        List<Sample> SampleKeys(Key[] keys, System.Func<float, float, List<float>> extra, System.Func<float, float> lenAt, float step, bool smooth)
        {
            var list = new List<Sample>();
            int k0 = 0, cur = -1;
            while (k0 < keys.Length)
            {
                int k1 = k0;
                while (k1 + 1 < keys.Length && keys[k1 + 1].u > keys[k1].u + 1e-6f) k1++;
                float ua = keys[k0].u, ub = keys[k1].u;
                var us = new List<float>();
                for (int k = k0; k <= k1; k++) us.Add(keys[k].u);
                if (extra != null && k1 > k0) us.AddRange(extra(ua, ub));
                us.Sort();
                for (int i = us.Count - 1; i > 0; i--) if (us[i] - us[i - 1] < 1e-4f) us.RemoveAt(i);
                var filled = new List<float>();
                for (int i = 0; i < us.Count; i++)
                {
                    filled.Add(us[i]);
                    if (i + 1 < us.Count)
                    {
                        int extraN = Mathf.CeilToInt((lenAt(us[i + 1]) - lenAt(us[i])) / step) - 1;
                        for (int e = 1; e <= extraN; e++) filled.Add(Mathf.Lerp(us[i], us[i + 1], e / (float)(extraN + 1)));
                    }
                }
                int kk = k0;
                bool first = true;
                foreach (float u in filled)
                {
                    while (kk <= k1 && keys[kk].u <= u + 1e-6f) { if (keys[kk].mat != null) cur = Sub(keys[kk].mat); kk++; }
                    var sm = new Sample { u = u, sub = Mathf.Max(cur, 0), runStart = first && list.Count > 0 };
                    Interp(keys, k0, k1, u, smooth, ref sm);
                    list.Add(sm);
                    first = false;
                }
                k0 = k1 + 1;
            }
            return list;
        }

        static void Interp(Key[] keys, int k0, int k1, float u, bool smooth, ref Sample s)
        {
            if (k0 == k1) { s.rx = keys[k0].rx; s.rz = keys[k0].rz; s.ox = keys[k0].ox; s.oz = keys[k0].oz; s.n = keys[k0].n; return; }
            int k = k0;
            while (k < k1 - 1 && keys[k + 1].u < u) k++;
            float du = keys[k + 1].u - keys[k].u, t = Mathf.Clamp01((u - keys[k].u) / du);
            s.rx = Herm(keys, k0, k1, k, t, du, smooth, 0);
            s.rz = Herm(keys, k0, k1, k, t, du, smooth, 1);
            s.ox = Herm(keys, k0, k1, k, t, du, smooth, 2);
            s.oz = Herm(keys, k0, k1, k, t, du, smooth, 3);
            s.n = Mathf.Lerp(keys[k].n, keys[k + 1].n, t);
        }

        static float Val(Key k, int which) => which == 0 ? k.rx : which == 1 ? k.rz : which == 2 ? k.ox : k.oz;

        // A smooth curve through the keys that never overshoots them (so a bulge peaks at its key).
        static float Slope(Key[] keys, int k0, int k1, int k, int which)
        {
            if (k <= k0 || k >= k1) return 0f;
            float a = (Val(keys[k], which) - Val(keys[k - 1], which)) / (keys[k].u - keys[k - 1].u);
            float b = (Val(keys[k + 1], which) - Val(keys[k], which)) / (keys[k + 1].u - keys[k].u);
            if (a * b <= 0f) return 0f;
            float m = (Val(keys[k + 1], which) - Val(keys[k - 1], which)) / (keys[k + 1].u - keys[k - 1].u);
            float lim = 3f * Mathf.Min(Mathf.Abs(a), Mathf.Abs(b));
            return Mathf.Clamp(m, -lim, lim);
        }

        static float Herm(Key[] keys, int k0, int k1, int k, float t, float du, bool smooth, int which)
        {
            float a = Val(keys[k], which), b = Val(keys[k + 1], which);
            if (!smooth) return Mathf.Lerp(a, b, t);
            float sec = (b - a) / du;
            bool endA = k == k0, endB = k + 1 == k1;
            float ma = endA ? 0f : Slope(keys, k0, k1, k, which), mb = endB ? 0f : Slope(keys, k0, k1, k + 1, which);
            if (endA && endB) ma = mb = sec;
            else if (endA) ma = (3f * sec - mb) * 0.5f;
            else if (endB) mb = (3f * sec - ma) * 0.5f;
            float t2 = t * t, t3 = t2 * t;
            return (2f * t3 - 3f * t2 + 1f) * a + (t3 - 2f * t2 + t) * du * ma + (-2f * t3 + 3f * t2) * b + (t3 - t2) * du * mb;
        }

        /// <summary>
        /// A limb or body: a smooth tube that runs through the path's joints (u = 0 at the first,
        /// 1 at the second...), shaped by the keys. Each stretch moves with the joint it starts at,
        /// and the skin blends across each joint ("blend" metres either side) so it bends there
        /// without a seam. Returns the surface, for laying panels on.
        /// </summary>
        public Surface Chain(Jt[] path, Key[] keys, int segs = 12, Cap capA = Cap.Round, Cap capB = Cap.Round, float blend = 0.05f,
            float step = 0.04f, Skirt? skirt = null, Vector2 uv = default, Vector3? side = null, Vector3? fwd = null, float capLenA = 0f, float capLenB = 0f)
        {
            int n = path.Length;
            var bones = new int[n];
            for (int i = 0; i < n; i++) bones[i] = Bone(path[i].bone);
            foreach (var k in keys) if (k.mat != null) Sub(k.mat);
            int skL = -1, skR = -1;
            if (skirt.HasValue) { skL = Bone(skirt.Value.left); skR = Bone(skirt.Value.right); }
            if (!Fresh) return null;

            var pts = new Vector3[n];
            for (int i = 0; i < n; i++) pts[i] = _rootInv.MultiplyPoint3x4(path[i].bone.TransformPoint(path[i].local));
            var segLen = new float[n - 1]; var dir = new Vector3[n - 1]; var cum = new float[n];
            for (int i = 0; i < n - 1; i++)
            {
                segLen[i] = Mathf.Max(1e-4f, (pts[i + 1] - pts[i]).magnitude);
                dir[i] = (pts[i + 1] - pts[i]) / segLen[i];
                cum[i + 1] = cum[i] + segLen[i];
            }
            float LenAt(float u)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt(u), 0, n - 2);
                return cum[i] + (u - i) * segLen[i];
            }
            List<float> Extra(float ua, float ub)
            {
                var l = new List<float>();
                for (int j = 1; j < n - 1; j++)
                {
                    float bl = blend / segLen[j - 1], br = blend / segLen[j];
                    foreach (float d in new[] { -bl, -bl * 0.5f, 0f, br * 0.5f, br })
                        if (j + d > ua + 1e-4f && j + d < ub - 1e-4f) l.Add(j + d);
                }
                return l;
            }
            var samples = SampleKeys(keys, Extra, LenAt, step, true);
            Vector3 side0 = _rootInv.MultiplyVector(Root.TransformDirection(side ?? Vector3.right)), fwd0 = _rootInv.MultiplyVector(Root.TransformDirection(fwd ?? Vector3.forward));

            var rings = new List<Ring>(samples.Count);
            foreach (var sm in samples)
            {
                int i = Mathf.Clamp(Mathf.FloorToInt(sm.u), 0, n - 2);
                float f = sm.u - i;
                var r = new Ring { u = sm.u, rx = sm.rx, rz = sm.rz, n = sm.n, sub = sm.sub, len = cum[i] + f * segLen[i], b0 = bones[i], b1 = bones[i], w1 = 0f };
                var t = dir[i];
                float ahead = (1f - f) * segLen[i], behind = f * segLen[i];
                if (i < n - 2 && ahead < blend && f <= 1f)
                {
                    float k = Mathf.SmoothStep(0f, 1f, 1f - ahead / blend);
                    t = Vector3.Slerp(dir[i], (dir[i] + dir[i + 1]).normalized, k);
                    r.b1 = bones[i + 1]; r.w1 = 0.5f * k;
                }
                else if (i > 0 && behind < blend && f >= 0f)
                {
                    float k = Mathf.SmoothStep(0f, 1f, 1f - behind / blend);
                    t = Vector3.Slerp(dir[i], (dir[i] + dir[i - 1]).normalized, k);
                    r.b1 = bones[i - 1]; r.w1 = 0.5f * k;
                }
                Frame(t, side0, fwd0, out r.side, out r.fwd);
                r.tan = t;
                r.p = pts[i] + (pts[i + 1] - pts[i]) * f + r.side * sm.ox + r.fwd * sm.oz;
                AddRing(rings, r, sm.runStart);
            }
            return Loft(rings, segs, capA, capB, capLenA, capLenB, uv, skirt, skL, skR);
        }

        /// <summary>
        /// A rigid tube swept along a path of points (in the current joint's space), shaped by keys
        /// with u from 0 (the first point) to 1 (the last). Two points make a lathe: a cylinder, a
        /// cone, a wheel, a hat, anything turned.
        /// </summary>
        public Surface Sweep(Material mat, IList<Vector3> path, Key[] keys, int segs = 12, Cap capA = Cap.Flat, Cap capB = Cap.Flat,
            float step = 0.05f, bool smooth = true, Vector2 uv = default, Vector3? side = null, Vector3? fwd = null, float capLenA = 0f, float capLenB = 0f)
        {
            Sub(mat);
            foreach (var k in keys) if (k.mat != null) Sub(k.mat);
            if (!Fresh) return null;
            if (keys[0].mat == null) keys[0].mat = mat;
            int n = path.Count;
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++) pts[i] = _m.MultiplyPoint3x4(path[i]);
            var cum = new float[n];
            for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + Mathf.Max(1e-5f, (pts[i] - pts[i - 1]).magnitude);
            float total = cum[n - 1];
            var samples = SampleKeys(keys, (ua, ub) =>
            {
                var l = new List<float>();
                for (int i = 1; i < n - 1; i++) { float u = cum[i] / total; if (u > ua + 1e-4f && u < ub - 1e-4f) l.Add(u); }
                return l;
            }, u => u * total, step, smooth);

            Vector3 side0, fwd0;
            var t0 = (pts[n - 1] - pts[0]).normalized;
            if (side.HasValue) side0 = _m.MultiplyVector(side.Value).normalized; else side0 = Perp(t0);
            if (fwd.HasValue) fwd0 = _m.MultiplyVector(fwd.Value).normalized; else fwd0 = Vector3.Cross(side0, t0).normalized;

            var rings = new List<Ring>(samples.Count);
            foreach (var sm in samples)
            {
                float d = Mathf.Clamp(sm.u, 0f, 1f) * total;
                int i = 0;
                while (i < n - 2 && cum[i + 1] < d) i++;
                float f = (d - cum[i]) / (cum[i + 1] - cum[i]);
                // The tube's direction turns smoothly through each corner of the path.
                Vector3 da = i > 0 ? ((pts[i] - pts[i - 1]).normalized + (pts[i + 1] - pts[i]).normalized).normalized : (pts[i + 1] - pts[i]).normalized;
                Vector3 db = i < n - 2 ? ((pts[i + 1] - pts[i]).normalized + (pts[i + 2] - pts[i + 1]).normalized).normalized : (pts[i + 1] - pts[i]).normalized;
                var t = Vector3.Slerp(da, db, f).normalized;
                var r = new Ring { u = sm.u, rx = sm.rx, rz = sm.rz, n = sm.n, sub = sm.sub, len = d, b0 = _bone, b1 = _bone, w1 = 0f, tan = t };
                Frame(t, side0, fwd0, out r.side, out r.fwd);
                r.p = Vector3.Lerp(pts[i], pts[i + 1], f) + (sm.u < 0f || sm.u > 1f ? t * ((sm.u - Mathf.Clamp01(sm.u)) * total) : Vector3.zero) + r.side * sm.ox + r.fwd * sm.oz;
                AddRing(rings, r, sm.runStart);
            }
            return Loft(rings, segs, capA, capB, capLenA, capLenB, uv, null, -1, -1);
        }

        /// <summary>A plain cylinder or cone from a to b (radii ra and rb), flat ended, with an optional bevel on its rims.</summary>
        public void Cyl(Material mat, Vector3 a, Vector3 b, float ra, float rb = -1f, int segs = 14, float bevel = 0f, Cap capA = Cap.Flat, Cap capB = Cap.Flat)
        {
            if (rb < 0f) rb = ra;
            float len = Mathf.Max(1e-4f, (b - a).magnitude);
            if (_apart != null && Fresh && len > 1e-3f)
            {
                // (Its flat ends, like a box's faces: kept off other pieces' planes.)
                Vector3 shift = Vector3.zero, half = new Vector3(Mathf.Max(ra, rb), len / 2f, Mathf.Max(ra, rb));
                var up = (b - a) / len;
                _apart.Place(_m * Matrix4x4.TRS((a + b) / 2f, Quaternion.FromToRotation(Vector3.up, up), Vector3.one), ref shift, ref half, true);
                var mid = (a + b) / 2f + up * shift.y;
                a = mid - up * half.y; b = mid + up * half.y;
            }
            float bu = Mathf.Min(0.45f, bevel / len);
            var keys = bevel > 0f
                ? new[] { new Key(0f, Mathf.Max(0.0005f, ra - bevel), Mathf.Max(0.0005f, ra - bevel)), new Key(bu, ra, ra), new Key(1f - bu, rb, rb), new Key(1f, Mathf.Max(0.0005f, rb - bevel), Mathf.Max(0.0005f, rb - bevel)) }
                : new[] { new Key(0f, ra, ra), new Key(1f, rb, rb) };
            Sweep(mat, new[] { a, b }, keys, segs, capA, capB, 10f, false);
        }

        static void Frame(Vector3 t, Vector3 side0, Vector3 fwd0, out Vector3 side, out Vector3 fwd)
        {
            side = side0 - t * Vector3.Dot(side0, t);
            if (side.sqrMagnitude < 1e-6f) side = Perp(t); else side.Normalize();
            fwd = fwd0 - t * Vector3.Dot(fwd0, t) - side * Vector3.Dot(fwd0, side);
            if (fwd.sqrMagnitude < 1e-6f) fwd = Vector3.Cross(side, t).normalized; else fwd.Normalize();
        }

        // Add a ring; at a step the ledge takes the material of whichever side is wider.
        static void AddRing(List<Ring> rings, Ring r, bool runStart)
        {
            if (runStart && rings.Count > 0)
            {
                var prev = rings[rings.Count - 1];
                if (r.rx + r.rz > prev.rx + prev.rz) { prev.sub = r.sub; rings[rings.Count - 1] = prev; }
            }
            rings.Add(r);
        }

        const int CapSteps = 4;

        Surface Loft(List<Ring> rings, int segs, Cap capA, Cap capB, float capLenA, float capLenB, Vector2 uvScale, Skirt? skirt, int skL, int skR)
        {
            var all = new List<Ring>(rings.Count + 2 * CapSteps);
            if (capA == Cap.Round)
            {
                var b = rings[0];
                float len = capLenA > 0f ? capLenA : Mathf.Min(b.rx, b.rz);
                for (int k = CapSteps; k >= 1; k--)
                {
                    float a = k / (float)CapSteps * Mathf.PI * 0.5f;
                    var r = b; r.rx *= Mathf.Cos(a); r.rz *= Mathf.Cos(a); r.p -= b.tan * (len * Mathf.Sin(a)); r.len -= len * Mathf.Sin(a);
                    all.Add(r);
                }
            }
            all.AddRange(rings);
            if (capB == Cap.Round)
            {
                var b = rings[rings.Count - 1];
                float len = capLenB > 0f ? capLenB : Mathf.Min(b.rx, b.rz);
                for (int k = 1; k <= CapSteps; k++)
                {
                    float a = k / (float)CapSteps * Mathf.PI * 0.5f;
                    var r = b; r.rx *= Mathf.Cos(a); r.rz *= Mathf.Cos(a); r.p += b.tan * (len * Mathf.Sin(a)); r.len += len * Mathf.Sin(a);
                    all.Add(r);
                }
            }

            int cols = segs + 1, rows = all.Count;
            var pts = new Vector3[rows * cols];
            var unitX = new float[cols];
            for (int r = 0; r < rows; r++)
            {
                var ring = all[r];
                float e = 2f / Mathf.Max(0.2f, ring.n);
                for (int j = 0; j < cols; j++)
                {
                    float th = Mathf.PI + 2f * Mathf.PI * (j % segs) / segs; // (the seam runs down the back)
                    float x = Pw(Mathf.Sin(th), e), z = Pw(Mathf.Cos(th), e);
                    if (r == 0) unitX[j] = Mathf.Sin(th);
                    pts[r * cols + j] = ring.p + ring.side * (ring.rx * x) + ring.fwd * (ring.rz * z);
                }
            }
            float len0 = all[0].len, total = Mathf.Max(1e-4f, all[rows - 1].len - len0);
            int start = _v.Count;
            for (int r = 0; r < rows; r++)
            {
                var ring = all[r];
                int r0 = Mathf.Max(r - 1, 0), r1 = Mathf.Min(r + 1, rows - 1);
                for (int j = 0; j < cols; j++)
                {
                    int jj = j % segs, jp = (jj + 1) % segs, jm = (jj - 1 + segs) % segs;
                    var p = pts[r * cols + jj];
                    var nrm = Vector3.Cross(pts[r * cols + jp] - pts[r * cols + jm], pts[r1 * cols + jj] - pts[r0 * cols + jj]);
                    if (nrm.sqrMagnitude < 1e-24f) nrm = r < rows / 2 ? -ring.tan : ring.tan;
                    else
                    {
                        nrm /= nrm.magnitude;   // (not Normalize(): it gives zero below 1e-5, which tiny tips reach)
                        if (Vector3.Dot(nrm, p - ring.p) < 0f) nrm = -nrm;
                    }
                    int b0 = ring.b0, b1 = ring.b1; float w1 = ring.w1;
                    if (skirt.HasValue) ApplySkirt(skirt.Value, skL, skR, ring.u, Pw(unitX[j], 2f / Mathf.Max(0.2f, ring.n)), ref b0, ref b1, ref w1);
                    var uv = new Vector2(j / (float)segs * (uvScale.x > 0f ? uvScale.x : 1f), uvScale.y > 0f ? (ring.len - len0) * uvScale.y : (ring.len - len0) / total);
                    Vert(p, nrm, uv, b0, b1, w1);
                }
            }
            for (int r = 0; r < rows - 1; r++)
            {
                int s = all[r].sub;
                for (int j = 0; j < segs; j++)
                {
                    int k = start + r * cols + j;
                    Quad(s, k, k + 1, k + cols + 1, k + cols);
                }
            }
            if (capA == Cap.Flat) FlatCap(all[0], pts, 0, cols, segs, -1f, skirt, skL, skR);
            if (capB == Cap.Flat) FlatCap(all[rows - 1], pts, (rows - 1) * cols, cols, segs, 1f, skirt, skL, skR);
            return new Surface(rings, skirt, skL, skR);
        }

        void FlatCap(Ring ring, Vector3[] pts, int offset, int cols, int segs, float sign, Skirt? skirt, int skL, int skR)
        {
            var nrm = ring.tan * sign;
            int start = _v.Count;
            float e = 2f / Mathf.Max(0.2f, ring.n);
            for (int j = 0; j < segs; j++)
            {
                int b0 = ring.b0, b1 = ring.b1; float w1 = ring.w1;
                float th = Mathf.PI + 2f * Mathf.PI * j / segs;
                if (skirt.HasValue) ApplySkirt(skirt.Value, skL, skR, ring.u, Pw(Mathf.Sin(th), e), ref b0, ref b1, ref w1);
                Vert(pts[offset + j], nrm, new Vector2(0.5f + 0.5f * Mathf.Sin(th), 0.5f + 0.5f * Mathf.Cos(th)), b0, b1, w1);
            }
            int c = Vert(ring.p, nrm, new Vector2(0.5f, 0.5f), ring.b0, ring.b1, ring.w1);
            for (int j = 0; j < segs; j++) Tri(ring.sub, c, start + j, start + (j + 1) % segs);
        }

        internal static void ApplySkirt(Skirt sk, int skL, int skR, float u, float x, ref int b0, ref int b1, ref float w1)
        {
            float lo = Mathf.Min(sk.from, sk.to), hi = Mathf.Max(sk.from, sk.to);
            if (u < lo && sk.from < sk.to) return;
            if (u > hi && sk.from > sk.to) return;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - sk.from) / (sk.to - sk.from)));
            float w = sk.max * t * Mathf.Clamp01(Mathf.Abs(x) * 4.5f); // (only the strip between the legs is shared)
            if (w <= 0.001f) return;
            if (w1 > 0.5f) b0 = b1; // (keep the joint that mattered most)
            b1 = x < 0f ? skL : skR;
            w1 = w;
        }

        // ---------------- panels laid on a surface ----------------

        /// <summary>
        /// Cloth, trim or plate laid on a limb or body: it follows the surface exactly, "lift"
        /// metres above it, and bends with it. Rows give the span of angle at each u (the edges run
        /// straight between rows), so a panel can be a belt, a collar, a lapel, a stripe, a patch.
        /// </summary>
        public void Panel(Surface surf, Material mat, float lift, Row[] rows, bool rim = true)
        {
            int s = Sub(mat);
            if (!Fresh || surf == null) return;
            float ua = rows[0].u, ub = rows[rows.Length - 1].u;
            var us = new List<float>();
            foreach (var r in rows) us.Add(r.u);
            foreach (float u in surf.RingUs()) if (u > Mathf.Min(ua, ub) + 1e-4f && u < Mathf.Max(ua, ub) - 1e-4f) us.Add(u);
            us.Sort();
            for (int i = us.Count - 1; i > 0; i--) if (us[i] - us[i - 1] < 1e-4f) us.RemoveAt(i);
            bool rising = ub >= ua;

            float span = 0f;
            foreach (var r in rows) span = Mathf.Max(span, Mathf.Abs(r.b - r.a));
            int cols = Mathf.Clamp(Mathf.CeilToInt(span / 7.5f), 1, 64);
            bool full = span >= 359.9f;
            int start = _v.Count;
            var edge = new List<int>(); // the outline, for the rim
            for (int i = 0; i < us.Count; i++)
            {
                float u = us[i], a, b;
                RowAt(rows, u, rising, out a, out b);
                for (int j = 0; j <= cols; j++)
                {
                    float deg = Mathf.Lerp(a, b, j / (float)cols);
                    surf.Eval(u, deg, out var p, out var nrm, out int b0, out int b1, out float w1);
                    Vert(p + nrm * lift, nrm, new Vector2(j / (float)cols, i / (float)(us.Count - 1)), b0, b1, w1);
                }
            }
            for (int i = 0; i + 1 < us.Count; i++)
            for (int j = 0; j < cols; j++)
            {
                int k = start + i * (cols + 1) + j;
                Quad(s, k, k + 1, k + cols + 2, k + cols + 1);
            }
            if (!rim || lift < 0.0015f) return;
            // The rim: the panel's edge turned down into the surface, so it reads as a thickness of cloth.
            for (int j = 0; j <= cols; j++) edge.Add(j);
            if (!full) for (int i = 1; i < us.Count; i++) edge.Add(i * (cols + 1) + cols);
            for (int j = cols; j >= 0; j--) edge.Add((us.Count - 1) * (cols + 1) + j);
            if (!full) for (int i = us.Count - 2; i >= 1; i--) edge.Add(i * (cols + 1));
            int rs = _v.Count;
            foreach (int k in edge)
            {
                int vi = start + k;
                var w = _bw[vi];
                Vert(_v[vi] - _n[vi] * (lift + 0.004f), _n[vi], _uv[vi], w.boneIndex0, w.boneIndex1, w.weight1);
            }
            for (int k = 0; k < edge.Count; k++)
            {
                int k2 = (k + 1) % edge.Count;
                if (full && (k == cols || k == edge.Count - 1)) continue; // (a full band has two separate rims)
                int a0 = start + edge[k], a1 = start + edge[k2], c0 = rs + k, c1 = rs + k2;
                // Wound to face outward from the panel: whichever way shows the wall from outside.
                RimQuad(s, a0, a1, c1, c0);
            }
        }

        void RimQuad(int s, int a, int b, int c, int d)
        {
            // A thin wall: draw both ways round so it shows from either side.
            var list = _tris[s];
            if ((_v[a] - _v[b]).sqrMagnitude < 1e-12f) return;
            list.Add(a); list.Add(b); list.Add(c); list.Add(a); list.Add(c); list.Add(d);
            list.Add(a); list.Add(c); list.Add(b); list.Add(a); list.Add(d); list.Add(c);
        }

        static void RowAt(Row[] rows, float u, bool rising, out float a, out float b)
        {
            int k = 0;
            while (k < rows.Length - 2 && (rising ? rows[k + 1].u < u : rows[k + 1].u > u)) k++;
            float t = Mathf.Abs(rows[k + 1].u - rows[k].u) < 1e-6f ? 0f : Mathf.Clamp01((u - rows[k].u) / (rows[k + 1].u - rows[k].u));
            a = Mathf.Lerp(rows[k].a, rows[k + 1].a, t);
            b = Mathf.Lerp(rows[k].b, rows[k + 1].b, t);
        }

        /// <summary>A point on a surface, in the runner's space (for placing rigid things flush on a body).</summary>
        public Vector3 PointOn(Surface surf, float u, float deg, float lift, out Vector3 normal)
        {
            normal = Vector3.forward;
            if (!Fresh || surf == null) return Vector3.zero;
            surf.Eval(u, deg, out var p, out normal, out _, out _, out _);
            return p + normal * lift;
        }

        // ---------------- finishing ----------------

        /// <summary>Make the renderer. Call it before the animator first poses the joints.</summary>
        public SkinnedMeshRenderer Finish(string name = "Body", bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(Root, false);
            var r = go.AddComponent<SkinnedMeshRenderer>();
            if (Fresh)
            {
                _mesh = new Mesh { name = _key };
                if (_v.Count > 65000) _mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                _mesh.SetVertices(_v);
                _mesh.SetNormals(_n);
                _mesh.SetUVs(0, _uv);
                _mesh.SetUVs(1, _v); // the rest pose, for paint that must stay put on a moving limb (the watercolour)
                _mesh.boneWeights = _bw.ToArray();
                _mesh.bindposes = _binds.ToArray();
                _mesh.subMeshCount = _tris.Count;
                for (int i = 0; i < _tris.Count; i++) _mesh.SetTriangles(_tris[i], i, false);
                _mesh.RecalculateBounds();
                // Room for the figure to move in (arms up, a weapon swung, a hop) without being culled.
                var b = _mesh.bounds;
                b.Expand(new Vector3(1.6f, 1.8f, 1.6f));
                _mesh.bounds = b;
                s_cache[_key] = _mesh;
            }
            else if (_mesh.subMeshCount != _mats.Count || _mesh.bindposes.Length != _bones.Count)
                Debug.LogWarning($"Sculpt '{_key}': the cached mesh doesn't match this build ({_mesh.subMeshCount}/{_mats.Count} materials, {_mesh.bindposes.Length}/{_bones.Count} joints).");
            r.sharedMesh = _mesh;
            r.bones = _bones.ToArray();
            r.rootBone = Root;
            r.sharedMaterials = _mats.ToArray();
            r.localBounds = _mesh.bounds;
            r.updateWhenOffscreen = false;
            r.skinnedMotionVectors = false;
            if (!shadows)
            {
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            return r;
        }

        // ---------------- little helpers for writing models ----------------

        /// <summary>A smooth curve through the given points (n steps between each pair).</summary>
        public static Vector3[] Curve(int n, params Vector3[] p)
        {
            var list = new List<Vector3>();
            for (int i = 0; i < p.Length - 1; i++)
            {
                Vector3 p0 = p[Mathf.Max(i - 1, 0)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(i + 2, p.Length - 1)];
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    list.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (3f * p1 - p0 - 3f * p2 + p3) * t3));
                }
            }
            list.Add(p[p.Length - 1]);
            return list.ToArray();
        }
    }

    /// <summary>A limb's or body's surface, kept so panels can be laid on it.</summary>
    internal sealed class Surface
    {
        readonly List<Ring> _rings;
        readonly Skirt? _skirt;
        readonly int _skL, _skR;

        internal Surface(List<Ring> rings, Skirt? skirt, int skL, int skR) { _rings = rings; _skirt = skirt; _skL = skL; _skR = skR; }

        internal IEnumerable<float> RingUs() { foreach (var r in _rings) yield return r.u; }

        static float Pw(float v, float e) => e == 1f ? v : v >= 0f ? Mathf.Pow(v, e) : -Mathf.Pow(-v, e);

        void At(float u, out Ring ring, out Ring a, out Ring b, out float t)
        {
            int i = 0, last = _rings.Count - 2;
            bool rising = _rings[_rings.Count - 1].u >= _rings[0].u;
            while (i < last && ((rising ? _rings[i + 1].u < u : _rings[i + 1].u > u) || Mathf.Abs(_rings[i + 1].u - _rings[i].u) < 1e-6f)) i++;
            a = _rings[i]; b = _rings[i + 1];
            t = Mathf.Abs(b.u - a.u) < 1e-6f ? 0f : Mathf.Clamp01((u - a.u) / (b.u - a.u));
            ring = a;
            ring.p = Vector3.Lerp(a.p, b.p, t);
            ring.side = Vector3.Lerp(a.side, b.side, t).normalized;
            ring.fwd = Vector3.Lerp(a.fwd, b.fwd, t).normalized;
            ring.rx = Mathf.Lerp(a.rx, b.rx, t); ring.rz = Mathf.Lerp(a.rz, b.rz, t); ring.n = Mathf.Lerp(a.n, b.n, t);
            ring.u = u;
        }

        static Vector3 Point(Ring r, float deg)
        {
            float th = deg * Mathf.Deg2Rad, e = 2f / Mathf.Max(0.2f, r.n);
            return r.p + r.side * (r.rx * Pw(Mathf.Sin(th), e)) + r.fwd * (r.rz * Pw(Mathf.Cos(th), e));
        }

        internal void Eval(float u, float deg, out Vector3 pos, out Vector3 nrm, out int b0, out int b1, out float w1)
        {
            At(u, out var ring, out var a, out var b, out float t);
            pos = Point(ring, deg);
            // The normal, from the surface's slope each way.
            float du = Mathf.Max(1e-3f, Mathf.Abs(b.u - a.u) * 0.25f);
            At(u - du, out var rm, out _, out _, out _);
            At(u + du, out var rp, out _, out _, out _);
            var along = Point(rp, deg) - Point(rm, deg);
            var round = Point(ring, deg + 3f) - Point(ring, deg - 3f);
            nrm = Vector3.Cross(round, along);
            if (nrm.sqrMagnitude < 1e-24f) nrm = pos - ring.p;
            nrm = nrm.sqrMagnitude > 1e-30f ? nrm / nrm.magnitude : ring.tan;
            if (Vector3.Dot(nrm, pos - ring.p) < 0f) nrm = -nrm;

            // Skin weights: the two rings' joints mixed, keeping the strongest two.
            var ids = new int[4]; var ws = new float[4]; int n = 0;
            void AddW(int id, float w)
            {
                if (w <= 0f) return;
                for (int k = 0; k < n; k++) if (ids[k] == id) { ws[k] += w; return; }
                ids[n] = id; ws[n] = w; n++;
            }
            AddW(a.b0, (1f - a.w1) * (1f - t)); AddW(a.b1, a.w1 * (1f - t));
            AddW(b.b0, (1f - b.w1) * t); AddW(b.b1, b.w1 * t);
            int first = 0;
            for (int k = 1; k < n; k++) if (ws[k] > ws[first]) first = k;
            int second = -1;
            for (int k = 0; k < n; k++) if (k != first && (second < 0 || ws[k] > ws[second])) second = k;
            b0 = ids[first];
            if (second < 0) { b1 = b0; w1 = 0f; }
            else { b1 = ids[second]; w1 = ws[second] / (ws[first] + ws[second]); }
            if (_skirt.HasValue)
                Sculpt.ApplySkirt(_skirt.Value, _skL, _skR, u, Pw(Mathf.Sin(deg * Mathf.Deg2Rad), 2f / Mathf.Max(0.2f, ring.n)), ref b0, ref b1, ref w1);
        }
    }
}
