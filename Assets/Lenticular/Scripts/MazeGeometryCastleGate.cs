using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // The castle's gates: where each road meets the outer wall it opens out into a flared mouth
    // before a round-headed double door of dark oak, banded and studded with iron, in a dressed
    // stone arch; a knight in gold armour stands guard either side with a halberd. The door and
    // the guards are sculpted like the runners (see Sculpt), then frozen: posed once, copied as
    // plain meshes and combined with the rest of the countryside (shared by every dimension).
    public static partial class MazeGeometry
    {
        // ---------------- Freezing a sculpted figure into scenery ----------------

        /// <summary>
        /// A sculpted figure as it stands (every skinned mesh under root, in its current pose), as
        /// plain meshes in root's own space, one per material. They keep the sculpt's texture
        /// coordinates, so ink outlines fall where they do on the living figure.
        /// </summary>
        static List<(Mesh mesh, Material mat)> Freeze(Transform root, string name)
        {
            var build = new Dictionary<Material, (List<Vector3> v, List<Vector3> n, List<Vector2> uv, List<int> t)>();
            var order = new List<Material>();
            var baked = new Mesh();
            var map = new Dictionary<int, int>();
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (r.sharedMesh == null) continue;
                r.BakeMesh(baked);
                var toRoot = root.worldToLocalMatrix * r.transform.localToWorldMatrix;
                var verts = baked.vertices; var norms = baked.normals; var uvs = r.sharedMesh.uv;
                var mats = r.sharedMaterials;
                for (int s = 0; s < baked.subMeshCount && s < mats.Length; s++)
                {
                    if (mats[s] == null) continue;
                    if (!build.TryGetValue(mats[s], out var b))
                    {
                        b = (new List<Vector3>(), new List<Vector3>(), new List<Vector2>(), new List<int>());
                        build[mats[s]] = b; order.Add(mats[s]);
                    }
                    map.Clear();
                    foreach (int i in baked.GetTriangles(s))
                    {
                        if (!map.TryGetValue(i, out int k))
                        {
                            k = b.v.Count; map[i] = k;
                            b.v.Add(toRoot.MultiplyPoint3x4(verts[i]));
                            b.n.Add(toRoot.MultiplyVector(norms[i]).normalized);
                            b.uv.Add(i < uvs.Length ? uvs[i] : Vector2.zero);
                        }
                        b.t.Add(k);
                    }
                }
            }
            Object.Destroy(baked);
            var parts = new List<(Mesh, Material)>();
            foreach (var mat in order)
            {
                var b = build[mat];
                var m = new Mesh { name = name };
                if (b.v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(b.v); m.SetNormals(b.n); m.SetUVs(0, b.uv); m.SetTriangles(b.t, 0);
                m.RecalculateBounds();
                parts.Add((m, mat));
            }
            return parts;
        }

        /// <summary>Sculpt something on a throwaway object, freeze it and clear the object away.</summary>
        static List<(Mesh mesh, Material mat)> SculptAndFreeze(string name, System.Action<Transform> sculpt)
        {
            var temp = new GameObject(name + "Shape").transform;
            try
            {
                Sculpt.KeepApart = true;   // (scenery: its boxes' faces never share a plane)
                sculpt(temp);
                return Freeze(temp, name);
            }
            finally
            {
                Sculpt.KeepApart = false;
                temp.gameObject.SetActive(false);
                Object.Destroy(temp.gameObject);
            }
        }

        // ---------------- The gates ----------------

        const float GateWallThickness = 0.3f;   // (MazeWorld.wallThickness: the door sits on the wall's outer face)
        const float GateHalfWidth = 0.9f;       // the doorway: 1.8 m wide (it fits between the towers a cell apart),
        const float GateSpring = 1.75f;         // straight-sided to here, then a round arch: 2.65 m to its crown
        const float MouthWidth = 8.6f, MouthLength = 7.5f, RoadWidth = 3.2f;

        /// <summary>
        /// Where a side's gate stands (side 0 north, 1 east, 2 south, 3 west): how far out from the
        /// middle the wall's outer face is there, and how far along the wall from the side's centre
        /// line (metres, along Cross(up, the side's direction)). It is the middle of the side whenever
        /// the wall there is flat or stands proud of the cells either side. On a shaped maze the
        /// middle can lie in a hollow (the cleft of a heart, the waist of an hourglass, the slope
        /// of a triangle): the wall either side then comes further out and would swallow the
        /// guards and the road's mouth, so the gate moves along to the nearest stretch three
        /// cells wide that is flat (failing that, the nearest that stands proud).
        /// </summary>
        static (float distance, float along) GateSpot(MazeLayout maze, int side)
        {
            int n = maze.size;
            var mid = new Vector2Int(n / 2, n / 2);
            var outC = new Vector2Int(side == 1 ? 1 : side == 3 ? -1 : 0, side == 0 ? 1 : side == 2 ? -1 : 0);
            var alongC = new Vector2Int(side == 0 ? 1 : side == 2 ? -1 : 0, side == 3 ? 1 : side == 1 ? -1 : 0);
            const int None = -1000;
            // The maze's outermost cell on the line j cells along from the centre line: how many cells out from the middle.
            int Outer(int j)
            {
                for (int k = n; k >= -n; k--)
                    if (maze.IsActive(mid + outC * k + alongC * j)) return k;
                return None;
            }
            // 2: flat (the cells either side end level with it). 1: proud (neither comes further out). 0: in a hollow. -1: no maze on that line.
            int Rank(int j)
            {
                int k = Outer(j);
                if (k == None) return -1;
                int a = Outer(j - 1), b = Outer(j + 1);
                return a == k && b == k ? 2 : a <= k && b <= k ? 1 : 0;
            }
            int best = 0;
            if (Rank(0) < 1)
            {
                int bestRank = 0;
                for (int step = 1; step <= n && bestRank < 2; step++)
                {
                    int j = step % 2 == 1 ? (step + 1) / 2 : -step / 2;
                    int rank = Rank(j);
                    if (rank > bestRank) { bestRank = rank; best = j; }
                }
            }
            int at = Outer(best);
            if (at == None) at = 0;
            return ((at + 0.5f) * maze.cellSize + GateWallThickness / 2f, best * maze.cellSize);
        }

        static string GateKey(MazeLayout maze)
        {
            var key = new System.Text.StringBuilder();
            for (int side = 0; side < 4; side++)
            {
                var (distance, along) = GateSpot(maze, side);
                key.Append($"{distance:0.##}/{along:0.##}|");
            }
            return key.ToString();
        }

        /// <summary>The frozen shapes every gate is made from (made once for a countryside, used at all four gates).</summary>
        sealed class GateShapes
        {
            public List<(Mesh mesh, Material mat)> door, guardRight, guardLeft;
        }

        static GateShapes MakeGateShapes(Skin skin)
        {
            var paint = new RunnerLibrary.KnightPaint
            {
                plate = skin.castleGold, joints = skin.castleGoldDark, tabard = skin.castleGuardCloth, trim = skin.castleGold,
                leather = skin.castleDoor, plume = skin.castleGuardPlume, visor = skin.castleIron,
            };
            var shapes = new GateShapes
            {
                door = SculptAndFreeze("CastleGate", root => SculptGate(root, skin)),
                guardRight = SculptAndFreeze("GateGuard", root => RunnerLibrary.BuildGateGuard(root, paint, skin.castleTimber, skin.castleIron, skin.castleSteel, false)),
                guardLeft = SculptAndFreeze("GateGuard", root => RunnerLibrary.BuildGateGuard(root, paint, skin.castleTimber, skin.castleIron, skin.castleSteel, true)),
            };
            // (Freed with the other one-off meshes once the countryside is combined.)
            foreach (var list in new[] { shapes.door, shapes.guardRight, shapes.guardLeft })
                foreach (var (mesh, _) in list) s_countryTemp.Add(mesh);
            return shapes;
        }

        /// <summary>
        /// The gate, sculpted: x along the wall, y up, z out of the wall (0 = the wall's outer face).
        /// Two leaves of upright oak planks under a round head; three iron straps a leaf, each with
        /// a spear-point end, a hinge knuckle and a row of domed studs, more studs along the foot,
        /// and a ring pull on each leaf; a surround of dressed stone (long and short jamb stones,
        /// impost blocks, an arch of wedge stones with a proud keystone) and a stone threshold.
        /// </summary>
        static void SculptGate(Transform root, Skin skin)
        {
            Material wood = skin.castleDoor, iron = skin.castleIron, stone = skin.castleGateStone;
            const float w = GateHalfWidth, spring = GateSpring;
            float Head(float x) => spring + Mathf.Sqrt(Mathf.Max(0f, w * w - x * x));   // the doorway's top above x
            var sk = Sculpt.Begin(root, "CastleGate");

            // The dark of the doorway behind the planks (it shows in the gaps between them).
            var opening = new List<Vector2> { new Vector2(-w, 0f), new Vector2(w, 0f) };
            for (int a = 0; a <= 180; a += 15) opening.Add(new Vector2(Mathf.Cos(a * Mathf.Deg2Rad) * w, spring + Mathf.Sin(a * Mathf.Deg2Rad) * w));
            sk.Slab(iron, opening, 0.01f, new Vector3(0f, 0f, 0.02f), null, new Vector2(0f, 1.2f));

            // The planks: four to a leaf, each cut to the curve of the head, a finger's gap between them.
            const float seam = 0.014f, gap = 0.009f, plankFront = 0.075f;
            float plank = (w - seam - 0.012f) / 4f;
            foreach (float s in new[] { -1f, 1f })
                for (int k = 0; k < 4; k++)
                {
                    float xa = seam + k * plank, xb = xa + plank - gap, xm = (xa + xb) / 2f;
                    sk.Slab(wood, new[]
                    {
                        new Vector2(s * xa, 0.02f), new Vector2(s * xb, 0.02f), new Vector2(s * xb, Head(xb) - 0.016f),
                        new Vector2(s * xm, Head(xm) - 0.016f), new Vector2(s * xa, Head(xa) - 0.016f),
                    }, 0.02f, new Vector3(0f, 0f, plankFront - 0.02f), null, new Vector2(s * xm, 1f));
                }

            // The ironwork on each leaf.
            float ironZ = plankFront + 0.006f;
            foreach (float s in new[] { -1f, 1f })
            {
                foreach (float y in new[] { 0.42f, 1.02f, 1.62f })
                {
                    // A strap from the hinge side almost to the meeting edge, ending in a spear point.
                    sk.Slab(iron, new[]
                    {
                        new Vector2(s * 0.85f, y - 0.042f), new Vector2(s * 0.85f, y + 0.042f), new Vector2(s * 0.27f, y + 0.042f), new Vector2(s * 0.22f, y + 0.078f),
                        new Vector2(s * 0.07f, y), new Vector2(s * 0.22f, y - 0.078f), new Vector2(s * 0.27f, y - 0.042f),
                    }, 0.006f, new Vector3(0f, 0f, ironZ), null, new Vector2(s * 0.245f, y));   // (fanned from inside the barb, so no two of its triangles overlap)
                    sk.Cyl(iron, new Vector3(s * 0.865f, y - 0.075f, ironZ + 0.006f), new Vector3(s * 0.865f, y + 0.075f, ironZ + 0.006f), 0.021f, -1f, 8);   // the hinge
                    for (int k = 0; k < 4; k++)
                        sk.Ball(iron, new Vector3(s * (0.32f + k * 0.15f), y, ironZ + 0.006f), new Vector3(0.048f, 0.048f, 0.034f), null, 1f, 8, 4);
                }
                // Studs along the foot of the leaf, and up its meeting edge between the straps.
                for (int k = 0; k < 5; k++)
                    sk.Ball(iron, new Vector3(s * (0.1f + k * 0.17f), 0.13f, plankFront), new Vector3(0.042f, 0.042f, 0.03f), null, 1f, 8, 4);
                foreach (float y in new[] { 0.72f, 1.92f, 2.2f })
                    sk.Ball(iron, new Vector3(s * 0.1f, y, plankFront), new Vector3(0.042f, 0.042f, 0.03f), null, 1f, 8, 4);
                // The ring pull, on a square plate set on its corner.
                sk.Box(iron, new Vector3(s * 0.2f, 1.32f, plankFront + 0.004f), new Vector3(0.1f, 0.1f, 0.012f), 0.003f, Quaternion.Euler(0f, 0f, 45f), 1);
                sk.Ball(iron, new Vector3(s * 0.2f, 1.32f, plankFront + 0.012f), new Vector3(0.04f, 0.04f, 0.03f), null, 1f, 8, 4);
                sk.Torus(iron, new Vector3(s * 0.2f, 1.25f, plankFront + 0.022f), 0.062f, 0.0095f, Quaternion.Euler(90f, 0f, 0f), 16, 6);
            }

            // The stone surround. Jambs: long and short stones alternating up each side, an impost block on top.
            float stoneZ = 0.06f;
            foreach (float s in new[] { -1f, 1f })
            {
                const int courses = 5;
                float h = spring / courses;
                for (int k = 0; k < courses; k++)
                {
                    float width = k % 2 == 0 ? 0.3f : 0.22f;
                    sk.Box(stone, new Vector3(s * (w + width / 2f - 0.015f), (k + 0.5f) * h, stoneZ), new Vector3(width, h - 0.012f, 0.2f), 0.014f, null, 1);
                }
                sk.Box(stone, new Vector3(s * (w + 0.14f), spring + 0.01f, stoneZ + 0.015f), new Vector3(0.36f, 0.11f, 0.25f), 0.016f, null, 1);
            }
            // The arch: nine wedge stones, the keystone taller and prouder than the rest.
            const int stones = 9;
            for (int i = 0; i < stones; i++)
            {
                bool key = i == stones / 2;
                float a0 = (i * 180f / stones + 0.5f) * Mathf.Deg2Rad, a1 = ((i + 1) * 180f / stones - 0.5f) * Mathf.Deg2Rad, am = (a0 + a1) / 2f;
                float inner = w - 0.005f, outer = w + (key ? 0.36f : 0.28f);
                Vector2 At(float a, float r) => new Vector2(Mathf.Cos(a) * r, spring + 0.06f + Mathf.Sin(a) * r);
                sk.Slab(stone, new[] { At(a0, inner), At(am, inner), At(a1, inner), At(a1, outer), At(am, outer), At(a0, outer) },
                    key ? 0.125f : 0.1f, new Vector3(0f, 0f, stoneZ + (key ? 0.025f : 0f)), null, At(am, (inner + outer) / 2f));
            }
            // The threshold stone.
            sk.Box(stone, new Vector3(0f, 0.01f, 0.3f), new Vector3(2.5f, 0.12f, 0.66f), 0.02f, null, 1);
            sk.Finish("CastleGate", true);
        }

        /// <summary>
        /// The road's flared mouth where it meets the ring road round the castle: the road widens in a
        /// smooth curve, like the bell of a horn, into the ring road's outside edge (it starts a little
        /// inside it, so the two join without a seam). The gate and its guards stand on the ring road.
        /// </summary>
        static void RoadMouth(Transform parent, Vector3 dir, float gate, float along, Material mat, RingField ring)
        {
            const int steps = 16;
            var perp = Vector3.Cross(Vector3.up, dir);
            // It starts as far out as its whole width is still on the ring road (where the ring road's edge runs
            // slantwise across, a sloping side, one side reaches it later than the other), so it never pokes out past it.
            float start = gate + 0.5f, length = MouthLength - 2f;
            for (float d = 0.5f; d < 12f; d += 0.1f)
            {
                var row = dir * (gate + d) + perp * along;
                if (ring != null && ring.Inside(row - perp * MouthWidth / 2f, 0.3f) && ring.Inside(row + perp * MouthWidth / 2f, 0.3f)) start = gate + d;
                else break;
            }
            var verts = new Vector3[(steps + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[steps * 6];
            float y = CountryY + 0.026f;   // (just over the tops of the road's slabs, so the mouth is one clean surface and never flickers with them)
            for (int i = 0; i <= steps; i++)
            {
                float f = i / (float)steps;
                // (Widest at the wall, sweeping in quickly at first and easing into the road's own width.)
                float w = RoadWidth + (MouthWidth - RoadWidth) * Mathf.Pow(1f - f, 2.4f);
                var mid = dir * (start + f * length) + perp * along + Vector3.up * y;
                verts[i * 2] = mid - perp * w / 2f;
                verts[i * 2 + 1] = mid + perp * w / 2f;
                // The watercolour shader inks whatever lies outside 0..1 of the texture square solid black (it reads the
                // square's rim as the edge of the thing), and the wash itself is painted by place, not by these numbers.
                // So: 0 and 1 at the mouth's two curved edges (the paint pools there, as along the road's own edges),
                // and the middle of the square all the way along (no edge where it joins the ring road or the road).
                // While an edge is still on the ring road it has no rim either (dirt on dirt), so the edges appear where it leaves.
                float RimAt(Vector3 p) => i == 0 || (ring != null && ring.Inside(p, 0.15f)) ? 0.5f : 0f;
                uvs[i * 2] = new Vector2(RimAt(verts[i * 2]), 0.5f);
                uvs[i * 2 + 1] = new Vector2(1f - RimAt(verts[i * 2 + 1]), 0.5f);
                if (i == steps) continue;
                int t = i * 6, v = i * 2;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 1; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
            }
            // (Wound so the top faces up whichever way the road runs.)
            if (Vector3.Dot(Vector3.Cross(verts[2] - verts[0], verts[1] - verts[0]), Vector3.up) < 0f)
                for (int t = 0; t < tris.Length; t += 3) (tris[t + 1], tris[t + 2]) = (tris[t + 2], tris[t + 1]);
            var mesh = new Mesh { name = "RoadMouth", vertices = verts, uv = uvs, triangles = tris };
            var normals = new Vector3[verts.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            mesh.normals = normals;
            mesh.RecalculateBounds();
            s_countryTemp.Add(mesh);
            Prop("RoadMouth", parent, mesh, Vector3.zero, Quaternion.identity, Vector3.one, mat, false);
        }

        /// <summary>A gate where a road meets the wall: the door in its arch, and a guard either side with his halberd in his outer hand.</summary>
        static void CastleGate(Transform parent, Vector3 dir, float gate, float along, GateShapes shapes)
        {
            var perp = Vector3.Cross(Vector3.up, dir);
            var face = Quaternion.LookRotation(dir);   // (looking out of the castle; its right is perp)
            var at = dir * gate + perp * along;
            foreach (var (mesh, mat) in shapes.door) Prop("Gate", parent, mesh, at, face, Vector3.one, mat);
            // The guards stand on the road's apron, a stride out from the wall, clear of the towers.
            float ground = CountryY + 0.027f;   // (on the road's mouth)
            foreach (float s in new[] { -1f, 1f })
            {
                var foot = at + perp * (s * 1.78f) + dir * 0.98f + Vector3.up * ground;
                foreach (var (mesh, mat) in s > 0f ? shapes.guardRight : shapes.guardLeft) Prop("GateGuard", parent, mesh, foot, face, Vector3.one, mat);
            }
        }
    }
}
