using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    // Neon City's outskirts: the city round the maze, laid out as a street grid.
    public static partial class MazeGeometry
    {
        /// <summary>
        /// The city round the maze: a grid of city blocks separated by streets, the maze sitting in a
        /// plaza in the middle. Each block is a raised sidewalk with one to four buildings on it:
        /// low-rise near the maze (lower than any camera), towers further out that step back as they
        /// climb. Every building has lit windows, a dark roof edged in neon and cluttered with
        /// air-conditioning units and stair huts, lit shopfronts with awnings at street level, and
        /// here and there a glowing billboard on the roof, a blade sign down a wall, neon up its
        /// corners, a mast with a red beacon or a helipad. The streets have dashed centre lines,
        /// zebra crossings at every junction, a lamp hanging over each corner and cars parked at
        /// the kerb with their lights on. It's the same for every dimension, so it's built once
        /// per maze size as a few shared meshes (one per material) and each dimension just shows them.
        /// </summary>
        static void BuildSkyline(Transform parent, MazeLayout maze, Skin skin, MaterialPropertyBlock block)
        {
            var city = NeonCityFor(maze);
            var mats = new[] { skin.neonTower, skin.neonFacade, skin.neonTube, skin.neonCurb, skin.neonLine, skin.neonWindow, skin.neonBeacon, skin.neonSign };
            var holder = new GameObject("NeonCity").transform;
            holder.SetParent(parent, false);
            for (int i = 0; i < city.meshes.Length; i++)
            {
                var mesh = city.meshes[i];
                if (mesh == null || mesh.vertexCount == 0 || mats[i] == null) continue;
                var go = new GameObject(mesh.name);
                go.transform.SetParent(holder, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mats[i];
                r.shadowCastingMode = i == 0 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
        }

        sealed class NeonCity { public float half; public Mesh[] meshes; }
        static NeonCity s_neonCity;

        // (Play mode can start without reloading scripts: drop the shared meshes from the last session, which Unity has destroyed.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetNeonCity() => s_neonCity = null;

        /// <summary>A growing mesh of boxes and flat patches, all square to the street grid.</summary>
        sealed class BoxMesh
        {
            readonly List<Vector3> v = new List<Vector3>();
            readonly List<Vector3> n = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> t = new List<int>();

            /// <summary>
            /// A box. With <paramref name="windows"/> its sides tile the window texture (a window about
            /// every 1.5 m, from the offset given) and it has no top or bottom (a roof covers it).
            /// </summary>
            public void Box(Vector3 c, Vector3 s, bool windows = false, Vector2 off = default)
            {
                var h = s / 2f;
                Face(c + Vector3.forward * h.z, Vector3.forward, Vector3.left, Vector3.up, h.x, h.y, s.x, s.y, windows, off);
                Face(c + Vector3.back * h.z, Vector3.back, Vector3.right, Vector3.up, h.x, h.y, s.x, s.y, windows, off);
                Face(c + Vector3.right * h.x, Vector3.right, Vector3.forward, Vector3.up, h.z, h.y, s.z, s.y, windows, off);
                Face(c + Vector3.left * h.x, Vector3.left, Vector3.back, Vector3.up, h.z, h.y, s.z, s.y, windows, off);
                if (windows) return;
                Face(c + Vector3.up * h.y, Vector3.up, Vector3.right, Vector3.forward, h.x, h.z, s.x, s.z, false, off);
                Face(c + Vector3.down * h.y, Vector3.down, Vector3.left, Vector3.forward, h.x, h.z, s.x, s.z, false, off);
            }

            /// <summary>A flat patch lying on the ground (paint on a street): sx wide along X, sz along Z.</summary>
            public void Patch(Vector3 c, float sx, float sz) => Face(c, Vector3.up, Vector3.right, Vector3.forward, sx / 2f, sz / 2f, sx, sz, false, default);

            void Face(Vector3 c, Vector3 normal, Vector3 right, Vector3 up, float hr, float hu, float wr, float wu, bool windows, Vector2 off)
            {
                int i = v.Count;
                float su = windows ? wr / 12f : 1f, sv = windows ? wu / 12f : 1f;   // (the window texture is 8 x 8 windows: one about every 1.5 m)
                v.Add(c - right * hr - up * hu); uv.Add(off + new Vector2(0f, 0f));
                v.Add(c + right * hr - up * hu); uv.Add(off + new Vector2(su, 0f));
                v.Add(c + right * hr + up * hu); uv.Add(off + new Vector2(su, sv));
                v.Add(c - right * hr + up * hu); uv.Add(off + new Vector2(0f, sv));
                for (int k = 0; k < 4; k++) n.Add(normal);
                // Wound to face along the normal: a triangle a, b, c shows its front where cross(b - a, c - a) points at the eye.
                // (This was the other way round once, which turned every building inside out: you saw its far walls from within.)
                if (Vector3.Dot(Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]), normal) > 0f)
                { t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3); }
                else
                { t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2); }
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
                m.RecalculateBounds();
                return m;
            }
        }

        static NeonCity NeonCityFor(MazeLayout maze)
        {
            var cached = s_neonCity;
            if (cached != null && Mathf.Approximately(cached.half, maze.HalfExtent) && System.Array.TrueForAll(cached.meshes, m => m != null))
                return cached;
            if (cached != null) foreach (var m in cached.meshes) if (m != null) Object.Destroy(m);

            var rng = new System.Random(4242);
            float R() => (float)rng.NextDouble();
            float half = maze.HalfExtent, extent = maze.size * maze.cellSize;
            const float street = 6f, kerb = 0.12f;
            // The plaza round the maze ends at a street (its centre line on the plaza's edge); blocks
            // fill the rest out past where any camera sees, on a grid that fits the plaza exactly.
            float plaza = half + 8f;
            int across = Mathf.Max(2, Mathf.RoundToInt(2f * plaza / 24f));
            float pitch = 2f * plaza / across;              // street centre to street centre
            float blockSize = pitch - street;
            float edge = Mathf.Min(GroundsSize(maze).x / 2f - 4f, Mathf.Max(ViewReach(maze), extent * 1.7f + 40f));
            int reach = Mathf.CeilToInt((edge - plaza) / pitch);
            float lowRiseTo = extent + 18f;                 // (nearer than this, buildings stay lower than any camera)

            // One mesh per material: buildings (lit windows), dark things (roofs, roof clutter, posts, awnings, cars),
            // neon in the dimension's colour, sidewalks, road paint, lit things (shop windows, lamps, headlights),
            // red lights, and glowing signs.
            var buildings = new BoxMesh(); var dark = new BoxMesh(); var neon = new BoxMesh(); var walks = new BoxMesh();
            var paint = new BoxMesh(); var lit = new BoxMesh(); var red = new BoxMesh(); var signs = new BoxMesh();

            // One storey block of a building, with its roof and the neon round the roof's edge. Returns the roof's height.
            float Tier(float x, float z, float w, float d, float from, float height)
            {
                var off = new Vector2(Mathf.Floor(R() * 8f) / 8f, Mathf.Floor(R() * 8f) / 8f);   // (a whole number of windows, so they line up with the edges)
                buildings.Box(new Vector3(x, from + height / 2f, z), new Vector3(w, height, d), true, off);
                float top = from + height;
                dark.Box(new Vector3(x, top + 0.05f, z), new Vector3(w, 0.1f, d));
                neon.Box(new Vector3(x - w / 2f, top + 0.1f, z), new Vector3(0.15f, 0.15f, d + 0.15f));
                neon.Box(new Vector3(x + w / 2f, top + 0.1f, z), new Vector3(0.15f, 0.15f, d + 0.15f));
                neon.Box(new Vector3(x, top + 0.1f, z - d / 2f), new Vector3(w + 0.15f, 0.15f, 0.15f));
                neon.Box(new Vector3(x, top + 0.1f, z + d / 2f), new Vector3(w + 0.15f, 0.15f, 0.15f));
                return top + 0.1f;
            }

            // What sits on a roof: air-conditioning units, a stair hut with a lit door, and sometimes a billboard on
            // posts along the edge that faces the maze.
            void RoofClutter(float x, float z, float w, float d, float roof, bool billboard)
            {
                int units = 1 + (int)(R() * 3f);
                for (int k = 0; k < units && w > 3.4f && d > 3.4f; k++)
                    dark.Box(new Vector3(x + (R() - 0.5f) * (w - 3f), roof + 0.45f, z + (R() - 0.5f) * (d - 3f)), new Vector3(1.3f, 0.9f, 1f));
                if (w > 5.5f && d > 5.5f && R() < 0.6f)
                {
                    float hx = x + (R() - 0.5f) * (w - 4.4f), hz = z + (R() - 0.5f) * (d - 4.6f);
                    dark.Box(new Vector3(hx, roof + 1.1f, hz), new Vector3(2.2f, 2.2f, 2.4f));
                    lit.Box(new Vector3(hx, roof + 0.95f, hz + (hz > 0f ? -1.22f : 1.22f)), new Vector3(0.9f, 1.8f, 0.05f));
                }
                if (!billboard) return;
                // (The edge nearest the maze: the sign faces it.)
                bool alongZ = Mathf.Abs(x) > Mathf.Abs(z);
                float span = (alongZ ? d : w) - 1.2f;
                if (span < 3f) return;
                float wide = Mathf.Min(span, 4f + R() * 4f), tall = 2f + R() * 1.6f;
                float inset = (alongZ ? w : d) / 2f - 0.35f;
                var c = alongZ ? new Vector3(x - Mathf.Sign(x) * inset, roof + 1.3f + tall / 2f, z) : new Vector3(x, roof + 1.3f + tall / 2f, z - Mathf.Sign(z) * inset);
                signs.Box(c, alongZ ? new Vector3(0.16f, tall, wide) : new Vector3(wide, tall, 0.16f));
                dark.Box(c, alongZ ? new Vector3(0.1f, tall + 0.3f, wide + 0.3f) : new Vector3(wide + 0.3f, tall + 0.3f, 0.1f));   // its frame, behind
                foreach (float e in new[] { -1f, 1f })
                    dark.Box(c + (alongZ ? Vector3.forward : Vector3.right) * (e * wide * 0.32f) - Vector3.up * (tall / 2f + 0.65f), new Vector3(0.14f, 1.3f, 0.14f));
            }

            // The street level of one side of a building (out = which way that side faces): lit shop windows, an awning
            // over some, a line of neon above the shops on some, and now and then a blade sign standing out from the wall.
            void StreetFront(float x, float z, float w, float d, Vector3 out3, float height)
            {
                bool faceX = Mathf.Abs(out3.x) > 0.5f;
                float length = faceX ? d : w, depth = (faceX ? w : d) / 2f;
                var along = faceX ? Vector3.forward : Vector3.right;
                var wall = new Vector3(x, 0f, z) + out3 * depth;
                Vector3 Size(float l, float up, float o) => faceX ? new Vector3(o, up, l) : new Vector3(l, up, o);
                int shops = Mathf.Clamp(Mathf.FloorToInt(length / 4.4f), 1, 4);
                float slot = length / shops;
                for (int k = 0; k < shops; k++)
                {
                    if (R() < 0.22f) continue;   // (shut for the night)
                    var at = wall + along * (-length / 2f + (k + 0.5f) * slot);
                    float wide = Mathf.Min(slot - 1.2f, 2.2f + R() * 1.4f);
                    // The lit glass, in a dark frame, divided into panes by two uprights and a rail.
                    var glass = at + Vector3.up * (kerb + 1.25f);
                    lit.Box(glass + out3 * 0.03f, Size(wide, 1.7f, 0.06f));
                    dark.Box(glass + out3 * 0.02f, Size(wide + 0.26f, 1.96f, 0.05f));
                    foreach (float e in new[] { -1f, 1f }) dark.Box(glass + along * (e * wide / 6f) + out3 * 0.07f, Size(0.07f, 1.69f, 0.03f));
                    dark.Box(glass + Vector3.up * 0.42f + out3 * 0.07f, Size(wide - 0.01f, 0.06f, 0.03f));
                    if (R() < 0.4f) dark.Box(at + out3 * 0.5f + Vector3.up * (kerb + 2.42f), Size(wide + 0.5f, 0.09f, 1f));
                }
                if (R() < 0.5f) neon.Box(wall + out3 * 0.05f + Vector3.up * (kerb + 2.95f), Size(length - 0.5f, 0.09f, 0.09f));
                if (height > 7.5f && R() < 0.3f)
                {
                    float tall = Mathf.Min(height - 4.5f, 2.6f + R() * 4f);
                    var at = wall + along * ((R() - 0.5f) * (length - 2f)) + out3 * 0.55f + Vector3.up * (kerb + 3.6f + tall / 2f);
                    signs.Box(at, Size(0.2f, tall, 0.8f));
                    dark.Box(at - out3 * 0.45f, Size(0.08f, 0.1f, 0.3f));   // (the bracket)
                }
            }

            void Building(float x, float z, float w, float d, float near, bool west, bool east, bool south, bool north)
            {
                bool low = near < lowRiseTo;
                float height = low ? Mathf.Lerp(4f, 12f, R()) : Mathf.Lerp(18f, 78f, Mathf.Pow(R(), 1.1f));
                float roof;
                float tw = w, td = d, tx = x, tz = z;   // the top storey block's footprint
                if (low)
                {
                    roof = Tier(x, z, w, d, kerb, height);
                    // (Some have a smaller storey on top, still lower than any camera.)
                    if (height < 9f && w > 6f && d > 6f && R() < 0.3f)
                    {
                        tw = w * (0.45f + R() * 0.2f); td = d * (0.45f + R() * 0.2f);
                        tx = x + (R() - 0.5f) * (w - tw - 1f); tz = z + (R() - 0.5f) * (d - td - 1f);
                        RoofClutter(x, z, w, d, roof, false);
                        roof = Tier(tx, tz, tw, td, roof, 2.6f + R() * 1.2f);
                    }
                }
                else
                {
                    // A tower steps back as it climbs: two or three blocks, each narrower than the one below.
                    int steps = height > 50f ? 3 : height > 28f ? 2 : 1;
                    float from = kerb, left = height, topFrom = kerb;
                    roof = kerb;
                    for (int k = 0; k < steps; k++)
                    {
                        float part = k == steps - 1 ? left : left * (0.45f + R() * 0.2f);
                        topFrom = from;
                        roof = Tier(tx, tz, tw, td, from, part);
                        from = roof; left -= part;
                        if (k < steps - 1) { tw *= 0.66f + R() * 0.16f; td *= 0.66f + R() * 0.16f; }
                    }
                    // Neon up the corners of the top block of some.
                    if (R() < 0.35f)
                        foreach (float ex in new[] { -1f, 1f })
                        foreach (float ez in new[] { -1f, 1f })
                            neon.Box(new Vector3(tx + ex * tw / 2f, (topFrom + roof) / 2f, tz + ez * td / 2f), new Vector3(0.14f, roof - topFrom - 0.2f, 0.14f));
                }

                bool pad = !low && tw > 8.5f && td > 8.5f && R() < 0.12f;
                if (pad)
                {
                    // A helipad: a square outline and an H.
                    float y = roof + 0.02f;
                    foreach (float e in new[] { -1f, 1f })
                    {
                        paint.Patch(new Vector3(tx + e * 2.6f, y, tz), 0.25f, 5.45f);
                        paint.Patch(new Vector3(tx, y, tz + e * 2.6f), 5.45f, 0.25f);
                        paint.Patch(new Vector3(tx + e * 0.8f, y, tz), 0.4f, 2.6f);
                    }
                    paint.Patch(new Vector3(tx, y, tz), 1.6f, 0.4f);
                }
                else RoofClutter(tx, tz, tw, td, roof, R() < (low ? 0.3f : 0.2f));
                if (!low && !pad && height > 34f && R() < 0.6f)
                {
                    // A mast with a red light at its tip.
                    float mast = 5f + R() * 7f;
                    float mx = tx + (R() - 0.5f) * (tw - 1.5f), mz = tz + (R() - 0.5f) * (td - 1.5f);
                    dark.Box(new Vector3(mx, roof + mast / 2f, mz), new Vector3(0.22f, mast, 0.22f));
                    red.Box(new Vector3(mx, roof + mast + 0.25f, mz), Vector3.one * 0.6f);
                }
                else if (height > 44f) red.Box(new Vector3(tx, roof + 0.4f, tz), Vector3.one * 0.6f);

                // Shops along every side that faces a street.
                if (west) StreetFront(x, z, w, d, Vector3.left, height);
                if (east) StreetFront(x, z, w, d, Vector3.right, height);
                if (south) StreetFront(x, z, w, d, Vector3.back, height);
                if (north) StreetFront(x, z, w, d, Vector3.forward, height);
            }

            // A car parked at the kerb, its lights on (alongZ = it's parked on a street that runs along Z).
            void Car(float x, float z, bool alongZ, float heading)
            {
                var body = R() < 0.5f ? dark : walks;
                Vector3 Size(float l, float up, float o) => alongZ ? new Vector3(o, up, l) : new Vector3(l, up, o);
                var fwd = (alongZ ? Vector3.forward : Vector3.right) * heading;
                var side = alongZ ? Vector3.right : Vector3.forward;
                var c = new Vector3(x, 0f, z);
                body.Box(c + Vector3.up * 0.5f, Size(4.2f, 0.7f, 1.8f));
                body.Box(c - fwd * 0.25f + Vector3.up * 1.1f, Size(2.2f, 0.55f, 1.6f));
                foreach (float e in new[] { -1f, 1f })
                {
                    lit.Box(c + fwd * 2.11f + side * (e * 0.6f) + Vector3.up * 0.6f, Size(0.06f, 0.16f, 0.36f));
                    red.Box(c - fwd * 2.11f + side * (e * 0.62f) + Vector3.up * 0.62f, Size(0.06f, 0.13f, 0.32f));
                }
            }

            // Streets run at -plaza + k * pitch (both ways); blocks sit between them.
            for (int bx = -reach; bx < across + reach; bx++)
            for (int bz = -reach; bz < across + reach; bz++)
            {
                float cx = -plaza + (bx + 0.5f) * pitch, cz = -plaza + (bz + 0.5f) * pitch;
                float ring = Mathf.Max(Mathf.Abs(cx), Mathf.Abs(cz));
                if (ring < plaza) continue;                                         // (the plaza: the maze's own)
                if (ring - blockSize / 2f > edge) continue;
                // The sidewalk: the whole block raised a kerb's height.
                walks.Box(new Vector3(cx, kerb / 2f, cz), new Vector3(blockSize, kerb, blockSize));
                // One to four buildings, set back from the kerb.
                float lot = blockSize - 2.4f;
                int split = (int)(R() * 4f);   // 0 one building, 1 two side by side, 2 two front and back, 3 four
                int nx = split == 1 || split == 3 ? 2 : 1, nz = split == 2 || split == 3 ? 2 : 1;
                const float gap = 0.8f;
                float lw = (lot - gap * (nx - 1)) / nx, ld = (lot - gap * (nz - 1)) / nz;
                for (int i = 0; i < nx; i++)
                for (int j = 0; j < nz; j++)
                {
                    float w = lw - R() * 1.2f, d = ld - R() * 1.2f;
                    float x = cx - lot / 2f + lw / 2f + i * (lw + gap), z = cz - lot / 2f + ld / 2f + j * (ld + gap);
                    Building(x, z, w, d, ring - blockSize / 2f, i == 0, i == nx - 1, j == 0, j == nz - 1);
                }
                // Cars parked along the block's kerbs.
                for (int s = 0; s < 4; s++)
                {
                    int cars = R() < 0.55f ? (R() < 0.35f ? 2 : 1) : 0;
                    bool alongZ = s < 2;
                    float outSign = s % 2 == 0 ? -1f : 1f;
                    float last = -999f;
                    for (int k = 0; k < cars; k++)
                    {
                        float at = (R() - 0.5f) * (blockSize - 7f);
                        if (Mathf.Abs(at - last) < 5.2f) continue;
                        last = at;
                        float off = outSign * (blockSize / 2f + 1.15f);
                        Car(alongZ ? cx + off : cx + at, alongZ ? cz + at : cz + off, alongZ, outSign);
                    }
                }
            }

            // The streets' paint: a dashed centre line down every street outside the plaza, and a zebra crossing on each
            // arm of every junction. And a lamp at every junction, on the far corner, hung out over the street.
            for (int k = -reach; k <= across + reach; k++)
            {
                float s = -plaza + k * pitch;
                if (Mathf.Abs(s) > edge) continue;
                for (float a = -plaza - reach * pitch; a < plaza + reach * pitch; a += 4f)
                {
                    float mid = a + 1f;
                    if (Mathf.Abs(mid) > edge) continue;
                    // (A street through the plaza's middle has no line where it crosses the plaza.)
                    if (Mathf.Abs(s) < plaza - 0.01f && Mathf.Abs(mid) < plaza + street / 2f) continue;
                    // (Nor through a junction: the crossings are there.)
                    float toJunction = Mathf.Abs(Mathf.Repeat(mid + plaza + pitch / 2f, pitch) - pitch / 2f);
                    if (toJunction < street / 2f + 3.4f) continue;
                    paint.Patch(new Vector3(s, 0.015f, mid), 0.14f, 2f);
                    paint.Patch(new Vector3(mid, 0.016f, s), 2f, 0.14f);
                }
            }
            for (int i = -reach; i <= across + reach; i++)
            for (int j = -reach; j <= across + reach; j++)
            {
                float x = -plaza + i * pitch, z = -plaza + j * pitch;
                float ring = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
                if (ring > edge || ring < plaza - 0.01f) continue;
                // A zebra crossing on each arm, just clear of the junction (none on an arm that runs into the plaza).
                for (int arm = 0; arm < 4; arm++)
                {
                    var dir = arm == 0 ? Vector3.right : arm == 1 ? Vector3.left : arm == 2 ? Vector3.forward : Vector3.back;
                    var c = new Vector3(x, 0.017f, z) + dir * (street / 2f + 1.5f);
                    if (Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.z)) < plaza - 0.01f || Mathf.Max(Mathf.Abs(c.x), Mathf.Abs(c.z)) > edge) continue;
                    bool armX = arm < 2;
                    for (int bar = -2; bar <= 2; bar++)
                    {
                        var p = c + (armX ? Vector3.forward : Vector3.right) * (bar * 1.05f);
                        if (armX) paint.Patch(p, 2.2f, 0.5f); else paint.Patch(p, 0.5f, 2.2f);
                    }
                }
                // The lamp: a post on the block corner diagonally outward from the junction, an arm reaching back over the street.
                float sx = x >= 0f ? 1f : -1f, sz = z >= 0f ? 1f : -1f;
                float lx = x + sx * (street / 2f + 0.5f), lz = z + sz * (street / 2f + 0.5f);
                dark.Box(new Vector3(lx, kerb + 2.6f, lz), new Vector3(0.16f, 5.2f, 0.16f));
                dark.Box(new Vector3(lx - sx * 0.85f, kerb + 5.15f, lz), new Vector3(1.8f, 0.1f, 0.1f));
                lit.Box(new Vector3(lx - sx * 1.65f, kerb + 5.05f, lz), new Vector3(0.6f, 0.14f, 0.3f));
            }

            var city = new NeonCity
            {
                half = maze.HalfExtent,
                meshes = new[]
                {
                    buildings.ToMesh("CityBuildings"), dark.ToMesh("CityRoofs"), neon.ToMesh("CityNeon"), walks.ToMesh("CitySidewalks"),
                    paint.ToMesh("CityStreetPaint"), lit.ToMesh("CityLights"), red.ToMesh("CityRedLights"), signs.ToMesh("CitySigns"),
                }
            };
            s_neonCity = city;
            return city;
        }
    }
}
