using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The Castle's ring road (user's design, 2026-11-26): a band of the same dirt as the roads all the
    // way round the castle, hugging the foot of the outer walls whatever the maze's shape, with an
    // even, smooth outside edge (not stepped like the wall's tiles). The four roads' flared mouths
    // open into it, so where a road meets the castle it meets the ring road, never the bare wall.
    public static partial class MazeGeometry
    {
        const float RingGrid = 0.4f;       // the band's grid (metres)
        const float RingFill = 10f;        // the steps of the wall's tiles are filled in as if by a disc this wide (a "closing")
        const float RingSmooth = 1.2f;     // and what's left of them blurred out of the outside edge (metres)
        const float RingTuck = 0.12f;      // the inside edge: this far in under the wall, so no gap shows at its foot
        static float RingOuter => GateWallThickness / 2f + RoadWidth;   // the outside edge, out from the cells' edge (the wall's face plus a road's width)
        static float RingY => CountryY + 0.0245f;   // over the roads' slabs (they reach +0.023), under the mouths (+0.026): never level with either

        /// <summary>A key for the maze's outline (which cells are part of it), so the countryside is rebuilt when the shape changes.</summary>
        static string FootprintKey(MazeLayout maze)
        {
            unchecked
            {
                int h = maze.size * 7919;
                for (int y = 0; y < maze.size; y++)
                for (int x = 0; x < maze.size; x++)
                    h = h * 31 + (maze.IsActive(new Vector2Int(x, y)) ? 1 : 0);
                return h.ToString("X");
            }
        }

        /// <summary>
        /// The ring road round the castle, worked out on a grid round the maze:
        /// the maze's outline (its cells), with the notches between the steps of its tiles filled in
        /// (dilated, then eroded, by <see cref="RingFill"/>: big hollows like a cross's arms or a heart's
        /// cleft stay, small steps go); the distance out from that, lightly blurred; and the band from a
        /// tuck in under the walls out to a road's width from the filled outline is cut out of the grid,
        /// its edges placed exactly on those lines. One flat mesh in the roads' dirt, its outside edge
        /// painted like a road's edge.
        /// </summary>
        /// <summary>The ring road's distance field, for fitting the roads' mouths to its edge: how far out from the filled outline a point is (metres).</summary>
        sealed class RingField
        {
            public int g; public float x0, z0; public float[] blur;
            public float Out(Vector3 p)
            {
                float fx = Mathf.Clamp((p.x - x0) / RingGrid, 0f, g - 1.001f), fz = Mathf.Clamp((p.z - z0) / RingGrid, 0f, g - 1.001f);
                int i = (int)fx, j = (int)fz; float tx = fx - i, tz = fz - j;
                float a = Mathf.Lerp(blur[j * g + i], blur[j * g + i + 1], tx), b = Mathf.Lerp(blur[(j + 1) * g + i], blur[(j + 1) * g + i + 1], tx);
                return Mathf.Lerp(a, b, tz);
            }
            public bool Inside(Vector3 p, float margin = 0f) => Out(p) <= RingOuter - margin;
        }

        static RingField CastleRing(Transform parent, MazeLayout maze, Material mat)
        {
            float cs = maze.cellSize, hc = cs / 2f, outer = RingOuter;
            float extent = maze.HalfExtent + RingFill + outer + 3f * RingSmooth + 2f;
            int g = Mathf.CeilToInt(2f * extent / RingGrid) + 1;
            float x0 = -extent, z0 = -extent;
            var first = maze.CellCenter(Vector2Int.zero);
            Vector2Int CellAt(float px, float pz) => new Vector2Int(Mathf.RoundToInt((px - first.x) / cs), Mathf.RoundToInt((pz - first.z) / cs));

            // The outline on the grid, and the exact signed distance to it near the walls (for the tuck).
            var inF = new bool[g * g];
            var near = new float[g * g];
            for (int j = 0; j < g; j++)
            for (int i = 0; i < g; i++)
            {
                float px = x0 + i * RingGrid, pz = z0 + j * RingGrid;
                var c = CellAt(px, pz);
                bool inside = maze.IsActive(c);
                inF[j * g + i] = inside;
                float best = cs;
                for (int b = c.y - 1; b <= c.y + 1; b++)
                for (int a = c.x - 1; a <= c.x + 1; a++)
                {
                    if (maze.IsActive(new Vector2Int(a, b)) == inside) continue;
                    float dx = Mathf.Max(Mathf.Abs(px - (first.x + a * cs)) - hc, 0f);
                    float dz = Mathf.Max(Mathf.Abs(pz - (first.z + b * cs)) - hc, 0f);
                    best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
                }
                near[j * g + i] = inside ? -best : best;
            }

            // Closing: grow the outline by RingFill, then shrink it back (what was filled stays filled).
            var dOut = DistanceTo(inF, g);                         // (grid steps)
            var grown = new bool[g * g];
            float fill = RingFill / RingGrid;
            for (int k = 0; k < grown.Length; k++) grown[k] = dOut[k] <= fill;
            var notGrown = new bool[g * g];
            for (int k = 0; k < g * g; k++) notGrown[k] = !grown[k];
            var dIn = DistanceTo(notGrown, g);
            var closed = new bool[g * g];
            for (int k = 0; k < closed.Length; k++) closed[k] = inF[k] || dIn[k] > fill;

            // The distance out from the filled outline (metres), blurred a little.
            var dClosed = DistanceTo(closed, g);
            for (int k = 0; k < dClosed.Length; k++) dClosed[k] *= RingGrid;
            var blur = Blur(dClosed, g, RingSmooth / RingGrid);

            // Inside the band: under a road's width out from the filled outline, and no deeper than the tuck under the walls.
            float F(int k) => Mathf.Max(blur[k] - outer, -(near[k] + RingTuck));

            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            var corner = new Dictionary<int, int>();
            var edge = new Dictionary<long, int>();
            // (Paint: the middle of the texture square across the band, its rim (1) at the outside edge,
            // like a road's own edges; the watercolour paints the wash by place.)
            Vector2 Uv(float b) => new Vector2(0.5f + 0.5f * Mathf.Clamp01(b / outer), 0.5f);
            Vector3 At(float i, float j) => new Vector3(x0 + i * RingGrid, RingY, z0 + j * RingGrid);
            int Corner(int i, int j)
            {
                int k = j * g + i;
                if (corner.TryGetValue(k, out int v)) return v;
                v = verts.Count; corner[k] = v;
                verts.Add(At(i, j)); uvs.Add(Uv(blur[k]));
                return v;
            }
            int Cross(int i0, int j0, int i1, int j1)
            {
                int ka = j0 * g + i0, kb = j1 * g + i1;
                long key = (long)Mathf.Min(ka, kb) * g * g + Mathf.Max(ka, kb);
                if (edge.TryGetValue(key, out int v)) return v;
                float fa = F(ka), fb = F(kb), t = Mathf.Clamp01(fa / (fa - fb));
                v = verts.Count; edge[key] = v;
                verts.Add(At(Mathf.Lerp(i0, i1, t), Mathf.Lerp(j0, j1, t)));
                uvs.Add(Uv(Mathf.Lerp(blur[ka], blur[kb], t)));
                return v;
            }

            var poly = new List<int>(8);
            var ci = new int[4]; var cj = new int[4];
            for (int j = 0; j + 1 < g; j++)
            for (int i = 0; i + 1 < g; i++)
            {
                // The square's corners in order round it; keep the part inside the band (a clipped polygon).
                ci[0] = i; cj[0] = j; ci[1] = i + 1; cj[1] = j; ci[2] = i + 1; cj[2] = j + 1; ci[3] = i; cj[3] = j + 1;
                bool any = false, all = true;
                for (int c = 0; c < 4; c++) { bool inBand = F(cj[c] * g + ci[c]) <= 0f; any |= inBand; all &= inBand; }
                if (!any) continue;
                poly.Clear();
                for (int c = 0; c < 4; c++)
                {
                    int d = (c + 1) % 4;
                    bool a = F(cj[c] * g + ci[c]) <= 0f, b = F(cj[d] * g + ci[d]) <= 0f;
                    if (a) poly.Add(Corner(ci[c], cj[c]));
                    if (!all && a != b) poly.Add(Cross(ci[c], cj[c], ci[d], cj[d]));
                }
                for (int t = 1; t + 1 < poly.Count; t++)
                {
                    int p0 = poly[0], p1 = poly[t], p2 = poly[t + 1];
                    // (Wound to face up: as RoadMouth, a triangle a, b, c faces up when Cross(b - a, c - a) points up.)
                    if (Vector3.Cross(verts[p1] - verts[p0], verts[p2] - verts[p0]).y > 0f) { tris.Add(p0); tris.Add(p1); tris.Add(p2); }
                    else { tris.Add(p0); tris.Add(p2); tris.Add(p1); }
                }
            }
            var field = new RingField { g = g, x0 = x0, z0 = z0, blur = blur };
            if (tris.Count == 0) return field;

            var mesh = new Mesh { name = "RingRoad" };
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            var normals = new Vector3[verts.Count];
            for (int k = 0; k < normals.Length; k++) normals[k] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            s_countryTemp.Add(mesh);
            Prop("RingRoad", parent, mesh, Vector3.zero, Quaternion.identity, Vector3.one, mat, false);
            return field;
        }

        /// <summary>
        /// For every point of a square grid, the distance (in grid steps) to the nearest point that is
        /// set (0 on one). Exact Euclidean distances (Felzenszwalb and Huttenlocher's transform: down
        /// the columns, then along the rows).
        /// </summary>
        static float[] DistanceTo(bool[] set, int g)
        {
            const float Far = 1e12f;
            var sq = new float[g * g];
            var f = new float[g]; var d = new float[g];
            var v = new int[g]; var z = new float[g + 1];
            for (int i = 0; i < g; i++)
            {
                for (int j = 0; j < g; j++) f[j] = set[j * g + i] ? 0f : Far;
                Lower(f, d, v, z, g);
                for (int j = 0; j < g; j++) sq[j * g + i] = d[j];
            }
            var result = new float[g * g];
            for (int j = 0; j < g; j++)
            {
                for (int i = 0; i < g; i++) f[i] = sq[j * g + i];
                Lower(f, d, v, z, g);
                for (int i = 0; i < g; i++) result[j * g + i] = Mathf.Sqrt(d[i]);
            }
            return result;
        }

        /// <summary>One line of the distance transform: the lower envelope of parabolas at each point (squared distances).</summary>
        static void Lower(float[] f, float[] d, int[] v, float[] z, int n)
        {
            int k = 0;
            v[0] = 0; z[0] = float.NegativeInfinity; z[1] = float.PositiveInfinity;
            for (int q = 1; q < n; q++)
            {
                float s;
                while (true)
                {
                    int p = v[k];
                    s = ((f[q] + q * q) - (f[p] + p * p)) / (2f * q - 2f * p);
                    if (s > z[k] || k == 0) break;
                    k--;
                }
                k++; v[k] = q; z[k] = s; z[k + 1] = float.PositiveInfinity;
            }
            k = 0;
            for (int q = 0; q < n; q++)
            {
                while (z[k + 1] < q) k++;
                float dq = q - v[k];
                d[q] = dq * dq + f[v[k]];
            }
        }

        /// <summary>A square grid of values blurred with a Gaussian of this many grid steps (sigma), across then down.</summary>
        static float[] Blur(float[] src, int g, float sigma)
        {
            int r = Mathf.CeilToInt(sigma * 3f);
            var w = new float[2 * r + 1];
            float sum = 0f;
            for (int k = -r; k <= r; k++) { w[k + r] = Mathf.Exp(-k * k / (2f * sigma * sigma)); sum += w[k + r]; }
            for (int k = 0; k < w.Length; k++) w[k] /= sum;
            var mid = new float[src.Length];
            var dst = new float[src.Length];
            for (int j = 0; j < g; j++)
            for (int i = 0; i < g; i++)
            {
                float s = 0f;
                for (int k = -r; k <= r; k++) s += w[k + r] * src[j * g + Mathf.Clamp(i + k, 0, g - 1)];
                mid[j * g + i] = s;
            }
            for (int j = 0; j < g; j++)
            for (int i = 0; i < g; i++)
            {
                float s = 0f;
                for (int k = -r; k <= r; k++) s += w[k + r] * mid[Mathf.Clamp(j + k, 0, g - 1) * g + i];
                dst[j * g + i] = s;
            }
            return dst;
        }
    }
}
