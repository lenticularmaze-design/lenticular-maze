using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Keeps box faces off each other's planes. Two overlapping boxes whose faces share a plane (a cap flush with
    /// the wall it sits on, a trim level with its board, two rails crossing at a corner) are drawn at exactly the
    /// same depth, and which one shows changes from pixel to pixel as the camera moves: they flicker. As scenery is
    /// placed, each box's faces are compared with the ones already there; where one lands on another's plane and
    /// overlaps it, the smaller is set <see cref="Step"/> proud (the bigger drawn back), too little to see and plenty
    /// for the depth buffer (32-bit float, reversed). Pieces that share no plane are not touched.
    /// (Used tens of thousands of times as a skin is built: plain arrays and one hash lookup per cell.)
    /// </summary>
    public sealed class FaceApart
    {
        /// <summary>Off only to compare before and after in tests.</summary>
        public static bool Enabled = true;
        public const float Step = 0.0009f;
        const float Same = 0.0006f;        // (closer than this: the same plane)
        const float Near2 = 0.0016f;       // (far out, the plane's own distance from the centre is only good to a millimetre)
        const float PlaneSize = 0.004f, PerPlane = 1f / PlaneSize;
        const float PerCell = 1f / 4f;
        const int BigCells = 16, HugeCells = 3000;

        struct Face { public int n; public float d, area, lx, ly, lz, hx, hy, hz, nx, ny, nz, moved; }

        Face[] _faces = new Face[256];
        int _count;
        // Cells: a hash of (normal, plane, cell) to the newest entry there; entries chain on.
        readonly Dictionary<long, int> _cells;
        int[] _entryFace = new int[512], _entryNext = new int[512];
        int _entries;
        readonly List<int> _big = new List<int>();

        public FaceApart(int expect = 64) => _cells = new Dictionary<long, int>(expect);

        /// <summary>A box (half size h about c, in m's space) about to be placed: h and c, changed where a face would share another's plane.</summary>
        public void Place(in Matrix4x4 m, ref Vector3 c, ref Vector3 h, bool capsOnly = false)
        {
            if (!Enabled) return;
            // (Its three axes and middle, read once: the matrix's own indexers are slow.)
            Vector3 col0 = new Vector3(m.m00, m.m10, m.m20), col1 = new Vector3(m.m01, m.m11, m.m21), col2 = new Vector3(m.m02, m.m12, m.m22);
            for (int axis = capsOnly ? 1 : 0; axis < (capsOnly ? 2 : 3); axis++)
            {
                int ua = axis == 2 ? 0 : axis + 1, va = axis == 0 ? 2 : axis - 1;
                var ex = axis == 0 ? col0 : axis == 1 ? col1 : col2;
                var eu = ua == 0 ? col0 : ua == 1 ? col1 : col2;
                var ev = va == 0 ? col0 : va == 1 ? col1 : col2;
                float hu = ua == 0 ? h.x : ua == 1 ? h.y : h.z, hv = va == 0 ? h.x : va == 1 ? h.y : h.z;
                float exx = ex.x, exy = ex.y, exz = ex.z;
                float ux = eu.x * hu, uy = eu.y * hu, uz = eu.z * hu;
                float vx = ev.x * hv, vy = ev.y * hv, vz = ev.z * hv;
                // The face's normal, from its two sides (so a turned or squashed box is right too).
                float nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
                float len = (float)System.Math.Sqrt(nx * nx + ny * ny + nz * nz);
                if (len * 4f < 6e-4f || h[axis] < 1e-6f) continue;           // (too small to matter)
                float uu = ux * ux + uy * uy + uz * uz, vv = vx * vx + vy * vy + vz * vz;
                if (uu < 1e-6f || vv < 1e-6f) continue;
                nx /= len; ny /= len; nz /= len;
                float along = nx * exx + ny * exy + nz * exz;                 // (how far out the face goes per unit of h)
                if (along < 0f) { nx = -nx; ny = -ny; nz = -nz; along = -along; }
                if (along < 1e-6f) continue;
                float ax = System.Math.Abs(ux) + System.Math.Abs(vx), ay = System.Math.Abs(uy) + System.Math.Abs(vy), az = System.Math.Abs(uz) + System.Math.Abs(vz);
                float ext = exx * nx + exy * ny + exz * nz > 0f ? 1f : -1f;   // (which way the axis runs against the normal)
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    float sx = nx * sign, sy = ny * sign, sz = nz * sign;
                    float reach = sign * ext * h[axis];
                    float px = col0.x * c.x + col1.x * c.y + col2.x * c.z + m.m03 + exx * reach;
                    float py = col0.y * c.x + col1.y * c.y + col2.y * c.z + m.m13 + exy * reach;
                    float pz = col0.z * c.x + col1.z * c.y + col2.z * c.z + m.m23 + exz * reach;
                    if (sy < -0.7f && py < 1.2f) continue;                    // (undersides nobody sees)
                    float d = sx * px + sy * py + sz * pz;
                    var f = new Face
                    {
                        n = Near(sx) | Near(sy) << 8 | Near(sz) << 16, d = d, area = len * 4f, nx = sx, ny = sy, nz = sz,
                        lx = px - ax, ly = py - ay, lz = pz - az, hx = px + ax, hy = py + ay, hz = pz + az,
                    };
                    int way = 0;
                    for (int tries = 0; tries < 8; tries++)
                    {
                        int hit = Clash(f);
                        if (hit < 0) break;
                        if (way == 0) way = f.area > _faces[hit].area * 1.5f ? -1 : 1;
                        f.d += way * Step; f.moved += way * Step;
                    }
                    if (f.moved != 0f)
                    {
                        float local = f.moved / along;
                        if (local > 0f || -local < h[axis] * 0.6f)            // (never thin a sheet away)
                        {
                            h[axis] += local * 0.5f;
                            c[axis] += sign * ext * local * 0.5f;
                        }
                        else { f.d = d; f.moved = 0f; }
                    }
                    Add(f);
                }
            }
        }

        static int Near(float v) => (int)(v * 50f + 100.5f);
        static int Floor(float v) { int i = (int)v; return v < i ? i - 1 : i; }

        static long Hash(int n, int plane, int x, int y, int z)
        {
            unchecked
            {
                ulong k = (ulong)(uint)n * 0x9E3779B97F4A7C15UL ^ (ulong)(uint)plane * 0xC2B2AE3D27D4EB4FUL;
                k = (k ^ k >> 29) * 0xBF58476D1CE4E5B9UL;
                k ^= (ulong)(uint)x * 0x165667B19E3779F9UL ^ (ulong)(uint)y * 0x27D4EB2F165667C5UL ^ (ulong)(uint)z * 0x94D049BB133111EBUL;
                k = (k ^ k >> 31) * 0xD6E8FEB86659FD93UL;
                return (long)(k ^ k >> 32);
            }
        }

        int Clash(in Face f)
        {
            for (int i = 0; i < _big.Count; i++) if (Meets(_big[i], f)) return _big[i];
            int x0 = Floor(f.lx * PerCell), y0 = Floor(f.ly * PerCell), z0 = Floor(f.lz * PerCell);
            int x1 = Floor(f.hx * PerCell), y1 = Floor(f.hy * PerCell), z1 = Floor(f.hz * PerCell);
            long cells = (long)(x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1);
            if (cells > HugeCells)
            {
                for (int i = 0; i < _count; i++) if (Meets(i, f)) return i;
                return -1;
            }
            int p = Floor(f.d * PerPlane);
            float within = f.d - p * PlaneSize;
            int p0 = within < Near2 ? p - 1 : p, p1 = within > PlaneSize - Near2 ? p + 1 : p;
            for (int plane = p0; plane <= p1; plane++)
                for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                    if (_cells.TryGetValue(Hash(f.n, plane, x, y, z), out int e))
                        for (; e >= 0; e = _entryNext[e])
                            if (Meets(_entryFace[e], f)) return _entryFace[e];
            return -1;
        }

        bool Meets(int i, in Face f)
        {
            ref var g = ref _faces[i];
            if (g.n != f.n) return false;
            // (Between the faces themselves, middle to middle: their distances from the world's centre round too coarsely far out.)
            float gap = ((g.lx + g.hx - f.lx - f.hx) * f.nx + (g.ly + g.hy - f.ly - f.hy) * f.ny + (g.lz + g.hz - f.lz - f.hz) * f.nz) * 0.5f + g.moved - f.moved;
            if (gap >= Same || gap <= -Same) return false;
            // Overlap along every direction the faces have some width in (meeting edge to edge is none; across the plane they are flat).
            const float touch = 0.0008f, flat = 0.004f;
            if (f.hx - f.lx > flat && (f.hx - touch <= g.lx || g.hx - touch <= f.lx)) return false;
            if (f.hy - f.ly > flat && (f.hy - touch <= g.ly || g.hy - touch <= f.ly)) return false;
            if (f.hz - f.lz > flat && (f.hz - touch <= g.lz || g.hz - touch <= f.lz)) return false;
            return true;
        }

        void Add(in Face f)
        {
            if (_count == _faces.Length) System.Array.Resize(ref _faces, _count * 2);
            int id = _count++;
            _faces[id] = f;
            int x0 = Floor(f.lx * PerCell), y0 = Floor(f.ly * PerCell), z0 = Floor(f.lz * PerCell);
            int x1 = Floor(f.hx * PerCell), y1 = Floor(f.hy * PerCell), z1 = Floor(f.hz * PerCell);
            if ((long)(x1 - x0 + 1) * (y1 - y0 + 1) * (z1 - z0 + 1) > BigCells) { _big.Add(id); return; }
            int plane = Floor(f.d * PerPlane);
            for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
            for (int z = z0; z <= z1; z++)
            {
                if (_entries == _entryFace.Length) { System.Array.Resize(ref _entryFace, _entries * 2); System.Array.Resize(ref _entryNext, _entries * 2); }
                long key = Hash(f.n, plane, x, y, z);
                _entryFace[_entries] = id;
                _entryNext[_entries] = _cells.TryGetValue(key, out int first) ? first : -1;
                _cells[key] = _entries++;
            }
        }
    }
}
