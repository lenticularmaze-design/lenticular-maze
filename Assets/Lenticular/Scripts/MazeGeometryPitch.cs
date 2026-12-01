using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    // ---------------- The Pitch (a football stadium, cel-shaded) ----------------
    public static partial class MazeGeometry
    {
        const float PitchMargin = 1.5f;                 // the maze's edge to the touchline
        const float GoalHeight = 2.0f, GoalDepth = 1.8f;

        /// <summary>The touchlines and goal lines: half the side of the square pitch round the maze.</summary>
        static float PitchB(MazeLayout maze) => maze.HalfExtent + PitchMargin;
        /// <summary>Metres per real-pitch metre (a real pitch is 105 m long), for the markings.</summary>
        static float PitchScale(MazeLayout maze) => 2f * PitchB(maze) / 105f;
        /// <summary>The ring of LED ad boards round the pitch.</summary>
        static float PitchBoardRing(MazeLayout maze) => PitchB(maze) + 3.5f;
        /// <summary>The front of the stands.</summary>
        static float PitchStandsFront(MazeLayout maze) => PitchBoardRing(maze) + 3f;
        static float PitchGoalWidth(MazeLayout maze) => 7.32f * Mathf.Max(PitchScale(maze), 0.62f);

        /// <summary>
        /// The Pitch: the maze is laid out on the turf of a football stadium on a sunny match day,
        /// everything cel-shaded with ink outlines. The grass is mown in stripes and painted with a
        /// full set of markings (touchlines, halfway line, centre circle, penalty boxes and arcs,
        /// corner arcs), running on under the walls. Each wall is either an LED ad board glowing in
        /// the dimension's colour under a tall white ball-stop net, or a full-height net with a
        /// row of free-kick mannequins in the dimension's colour; white posts stand at the corners
        /// and junctions, flying pennants in the colour. Along the walls lie training gear (cones,
        /// balls, a ball bag, bottles, an agility ladder, slalom poles, kit bags), and every dead end
        /// holds a training goal. The stadium round it (boards, goals, dugouts, photographers,
        /// stands, the cheering crowd, roof, floodlights, big screens and the plaza outside) is the
        /// same in every dimension: see AddPitchStadium.
        /// </summary>
        public static void BuildPitch(Transform parent, MazeLayout maze, Skin skin, float wallHeight, float wallThickness)
        {
            BuildWalls(parent, maze, skin.pitchPost, skin.pitchGrass, wallHeight, wallThickness, skin.pit, PitchPieces(), new Vector2(12f, 12f));

            var decor = new GameObject("Pitch").transform;
            decor.SetParent(parent, false);
            float h = wallHeight, t = wallThickness, c = maze.cellSize;
            int n = maze.size;
            float half = maze.HalfExtent;

            // Turf all round, mown in the same stripes as the maze floor (laid by world position: no seam).
            WorldUVSlab("Turf", decor, new Vector3(0f, -0.15f, 0f), GroundsSize(maze), skin.pitchGrass, 12f);
            FarGround(decor, maze, skin.pitchGrass, 12f);

            PitchMarkings(decor, maze, skin, t);

            // Dead ends: each holds a training goal against its end wall.
            var deadEnds = new Dictionary<Vector2Int, Cardinal>();
            var dirs = new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West };
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                var cell = new Vector2Int(x, y);
                if (!maze.IsActive(cell) || maze.IsHole(cell)) continue;
                int walls = 0;
                var open = Cardinal.North;
                foreach (var d in dirs) { if (maze.HasWall(cell, d)) walls++; else open = d; }
                if (walls != 3) continue;
                var back = (Cardinal)(((int)open + 2) % 4);
                deadEnds[cell] = back;
                var step = back.Step();
                var backDir = new Vector3(step.x, 0f, step.y);
                var line = maze.CellCenter(cell) + backDir * (c / 2f - t / 2f - 0.95f);
                Goal(decor, line, -backDir, 2.1f, 1.35f, 0.8f, skin);
            }

            // White posts at every corner, junction and wall end; pennants in the dimension's colour where walls meet.
            for (int vy = 0; vy <= n; vy++)
            for (int vx = 0; vx <= n; vx++)
            {
                if (!IsPier(maze, vx, vy)) continue;
                var p = new Vector3(vx * c - half, 0f, vy * c - half);
                Prop("NetPost", decor, PrimitiveType.Cylinder, p + Vector3.up * ((h + 0.35f) / 2f), Quaternion.identity, new Vector3(0.13f, (h + 0.35f) / 2f, 0.13f), skin.pitchPost);
                // (A touch taller and wider than the boards, so their faces never share a surface.)
                Prop("BoardEnd", decor, PrimitiveType.Cube, p + Vector3.up * 0.525f, Quaternion.identity, new Vector3(t + 0.14f, 1.05f, t + 0.14f), skin.pitchBoard);
                int degree = JoinDegree(maze, vx, vy);
                bool corner = (vx == 0 || vx == n) && (vy == 0 || vy == n);
                if (degree >= 3 || corner)
                {
                    int key = Hash(vx * 811 + vy * 97 + 5101);
                    var yaw = Quaternion.Euler(0f, Rand01(key, 1) * 360f, 0f);
                    Prop("PennantPole", decor, PrimitiveType.Cylinder, p + Vector3.up * (h + 0.75f), Quaternion.identity, new Vector3(0.05f, 0.42f, 0.05f), skin.pitchPost);
                    Prop("Pennant", decor, PrimitiveType.Cube, p + Vector3.up * (h + 0.98f) + yaw * new Vector3(0.27f, 0f, 0f), yaw, new Vector3(0.52f, 0.32f, 0.02f), skin.pitchColor);
                }
            }

            // The walls.
            int index = 0;
            foreach (var (center, alongX) in WallSegments(maze, h))
            {
                var normal = alongX ? Vector3.forward : Vector3.right;
                var along = alongX ? Vector3.right : Vector3.forward;
                var turn = alongX ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f); // (textured pieces turned, not stretched)
                Vector3 Long(float length, float height, float depth) => alongX ? new Vector3(length, height, depth) : new Vector3(depth, height, length);
                var foot = center + Vector3.down * (h / 2f);
                int key = Hash(index * 3 + 7717);
                bool board = key % 4 != 0;
                int dummySide = (key / 4) % 2 == 0 ? 1 : -1;

                float netFoot = board ? 1.05f : 0f;
                if (board)
                {
                    // An LED ad board: a dark body, glowing panels on both faces, a white trim along the top.
                    Prop("Board", decor, PrimitiveType.Cube, foot + Vector3.up * 0.5f, Quaternion.identity, Long(c, 1.0f, t + 0.06f), skin.pitchBoard);
                    for (int s = -1; s <= 1; s += 2)
                        Prop("Led", decor, PrimitiveType.Cube, foot + normal * (s * (t / 2f + 0.04f)) + Vector3.up * 0.52f, turn, new Vector3(c - t - 0.1f, 0.78f, 0.02f), skin.pitchLed, false);
                    Prop("BoardTrim", decor, PrimitiveType.Cube, foot + Vector3.up * 1.02f, Quaternion.identity, Long(c, 0.05f, t + 0.1f), skin.pitchPost, false);
                }
                // The ball-stop net above (or the whole height), and a rail along its top.
                Prop("Net", decor, PrimitiveType.Cube, foot + Vector3.up * ((netFoot + h + 0.3f) / 2f), turn, new Vector3(c, h + 0.3f - netFoot, 0.02f), skin.pitchNet, false);
                Prop("NetRail", decor, PrimitiveType.Cylinder, foot + Vector3.up * (h + 0.3f), Quaternion.AngleAxis(90f, alongX ? Vector3.forward : Vector3.right),
                    new Vector3(0.05f, c / 2f, 0.05f), skin.pitchPost, false);

                for (int side = -1; side <= 1; side += 2)
                {
                    var outN = normal * side;
                    var face = foot + outN * (t / 2f);
                    // (The outside of the maze is the pitch-side: the boards' glowing faces are for the stands.)
                    if (FacesOutside(maze, face, outN, c)) continue;
                    var beside = maze.WorldToMap(face + outN * (c * 0.4f));
                    var cell = new Vector2Int(Mathf.FloorToInt(beside.x), Mathf.FloorToInt(beside.y));
                    if (!maze.IsActive(cell) || maze.IsHole(cell) || deadEnds.ContainsKey(cell)) continue;
                    if (!board && side == dummySide) { MannequinWall(decor, face, outN, along, skin); continue; }
                    int k2 = Hash(key + side * 31 + 9);
                    var spot = face + along * ((Rand01(k2, 1) - 0.5f) * 0.9f);
                    TrainingGear(decor, spot, outN, along, k2, c, skin);
                }
                index++;
            }
        }

        /// <summary>Floor pieces: mown turf laid by world position (12 m stripes); the walls and piers are colliders only.</summary>
        static PieceMaker PitchPieces()
        {
            return (name, parent, pos, size, mat, shadows) =>
            {
                if (name.StartsWith("Pit")) { Box(name, parent, pos, size, mat, shadows); return; }
                if (!name.StartsWith("Floor")) return; // walls and piers: drawn as decoration (colliders: see RecordWallBoxes)
                var style = new ClayKit.BoxStyle { round = 0.02f, wobble = 0f, freq = 1f, spacing = 1.5f, uvTile = new Vector2(12f, 12f), topV = -1f };
                ClayPiece(name, parent, pos, size, style, mat, false);
            };
        }

        // ---------------- Markings ----------------

        /// <summary>
        /// The top of the ground at a point: the maze floor (0), or the turf outside it (-0.05).
        /// False over a hole (no paint there).
        /// </summary>
        static bool PitchGroundY(MazeLayout maze, Vector3 p, float t, out float y)
        {
            float half = maze.HalfExtent, c = maze.cellSize;
            y = -0.05f;
            if (Mathf.Abs(p.x) > half + t || Mathf.Abs(p.z) > half + t) return true;   // outside the maze
            int n = maze.size;
            var cell = new Vector2Int(Mathf.Clamp(Mathf.FloorToInt((p.x + half) / c), 0, n - 1), Mathf.Clamp(Mathf.FloorToInt((p.z + half) / c), 0, n - 1));
            bool inside = Mathf.Abs(p.x) < half && Mathf.Abs(p.z) < half;
            if (!maze.IsActive(cell)) return true;                                      // outside the shape: the turf shows
            if (maze.IsHole(cell)) return !inside;                                      // a hole: nothing to paint on
            y = 0f;
            return true;
        }

        // The Footballer's ball (the owner: "the soccer balls on the maze skin need to look like the one the footballer has
        // since it is the actual soccer ball"): the same classic ball, 12 black pentagons and 20 white hexagons (a truncated
        // icosahedron rounded onto a sphere), with grey seams between them and her ball's colours. Her own model is a
        // close-up one (4,500 points); a Huge maze has some 500 balls along its walls, so the maze's are built lighter
        // (about 500 points each, as the plain spheres they replace were). Made once, kept for the session.
        static Mesh s_ballWhite, s_ballBlack, s_ballSeam;
        const float BallRadius = 0.11f;   // (a real size-5 ball)

        static void MakeBall()
        {
            // The icosahedron: the pentagons sit on its corners, the hexagons on its faces.
            float phi = (1f + Mathf.Sqrt(5f)) / 2f;
            var ico = new List<Vector3>();
            foreach (float s1 in new[] { -1f, 1f })
            foreach (float s2 in new[] { -1f, 1f })
            {
                ico.Add(new Vector3(0f, s1, s2 * phi)); ico.Add(new Vector3(s1, s2 * phi, 0f)); ico.Add(new Vector3(s2 * phi, 0f, s1));
            }
            // The truncated corners: a third of the way along every edge from each end (60 of them).
            var corners = new List<Vector3>();
            for (int a = 0; a < ico.Count; a++)
            for (int b = 0; b < ico.Count; b++)
                if (a != b && Mathf.Abs((ico[a] - ico[b]).magnitude - 2f) < 0.01f) corners.Add((ico[a] + (ico[b] - ico[a]) / 3f).normalized);
            var hexCentres = new List<Vector3>();
            for (int a = 0; a < ico.Count; a++)
            for (int b = a + 1; b < ico.Count; b++)
            for (int c = b + 1; c < ico.Count; c++)
                if (Mathf.Abs((ico[a] - ico[b]).magnitude - 2f) < 0.01f && Mathf.Abs((ico[b] - ico[c]).magnitude - 2f) < 0.01f && Mathf.Abs((ico[a] - ico[c]).magnitude - 2f) < 0.01f)
                    hexCentres.Add((ico[a] + ico[b] + ico[c]).normalized);

            Mesh Patches(List<Vector3> centres, int sides, string name)
            {
                var v = new List<Vector3>(); var n = new List<Vector3>(); var tris = new List<int>();
                foreach (var c in centres)
                {
                    // Its corners: the nearest truncated corners round its middle, in order.
                    var ring = new List<Vector3>(corners);
                    ring.Sort((p, q) => Vector3.Dot(q, c).CompareTo(Vector3.Dot(p, c)));
                    ring = ring.GetRange(0, sides);
                    var right = Vector3.Cross(c, Mathf.Abs(c.y) < 0.9f ? Vector3.up : Vector3.right).normalized; var up = Vector3.Cross(right, c);
                    ring.Sort((p, q) => Mathf.Atan2(Vector3.Dot(p, up), Vector3.Dot(p, right)).CompareTo(Mathf.Atan2(Vector3.Dot(q, up), Vector3.Dot(q, right))));
                    // Inset a little (the seam shows between patches), each edge split once so the patch curves with the ball.
                    int b0 = v.Count;
                    v.Add(c * BallRadius); n.Add(c);
                    for (int k = 0; k < sides; k++)
                    {
                        var p = Vector3.Slerp(c, ring[k], 0.94f).normalized; var q = Vector3.Slerp(c, ring[(k + 1) % sides], 0.94f).normalized;
                        var m = (p + q).normalized;
                        v.Add(p * BallRadius); n.Add(p); v.Add(m * BallRadius); n.Add(m);
                    }
                    int count = sides * 2;
                    for (int k = 0; k < count; k++)
                    {
                        int i0 = b0 + 1 + k, i1 = b0 + 1 + (k + 1) % count;
                        // (Wound to face out.)
                        if (Vector3.Dot(Vector3.Cross(v[i0] - v[b0], v[i1] - v[b0]), c) > 0f) { tris.Add(b0); tris.Add(i0); tris.Add(i1); }
                        else { tris.Add(b0); tris.Add(i1); tris.Add(i0); }
                    }
                }
                var mesh = new Mesh { name = name };
                mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetTriangles(tris, 0);
                mesh.SetUVs(0, new Vector2[v.Count]);
                mesh.RecalculateBounds();
                return mesh;
            }
            var pentCentres = new List<Vector3>(); foreach (var p in ico) pentCentres.Add(p.normalized);
            s_ballBlack = Patches(pentCentres, 5, "PitchBallBlack");
            s_ballWhite = Patches(hexCentres, 6, "PitchBallWhite");

            // The seams: a darker ball just inside, showing in the gaps.
            {
                const int lon = 12, lat = 8;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var tris = new List<int>();
                for (int j = 0; j <= lat; j++)
                for (int i = 0; i <= lon; i++)
                {
                    float th = Mathf.PI * j / lat, ph = Mathf.PI * 2f * i / lon;
                    var d = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                    v.Add(d * (BallRadius * 0.975f)); n.Add(d);   // (deeper than the flat patches' middles sit below the sphere)
                }
                for (int j = 0; j < lat; j++)
                for (int i = 0; i < lon; i++)
                {
                    int a = j * (lon + 1) + i, b = a + 1, c2 = a + lon + 1, d2 = c2 + 1;
                    tris.AddRange(new[] { a, b, c2, b, d2, c2 });
                }
                s_ballSeam = new Mesh { name = "PitchBallSeam" };
                s_ballSeam.SetVertices(v); s_ballSeam.SetNormals(n); s_ballSeam.SetTriangles(tris, 0);
                s_ballSeam.SetUVs(0, new Vector2[v.Count]);
                s_ballSeam.RecalculateBounds();
            }
        }

        /// <summary>A football lying with its middle at "centre", turned by "rot": the Footballer's ball.</summary>
        static void Ball(Transform parent, Vector3 centre, Quaternion rot, Skin skin)
        {
            if (s_ballWhite == null || s_ballBlack == null || s_ballSeam == null) MakeBall();
            Prop("Ball", parent, s_ballWhite, centre, rot, Vector3.one, skin.pitchBall);
            if (skin.pitchBallBlack != null) Prop("Ball", parent, s_ballBlack, centre, rot, Vector3.one, skin.pitchBallBlack);
            if (skin.pitchBallSeam != null) Prop("Ball", parent, s_ballSeam, centre, rot, Vector3.one, skin.pitchBallSeam, false);
        }

        /// <summary>A painted line from a to b on the ground, in pieces that follow the floor and the turf.</summary>
        static void PaintLine(Transform parent, MazeLayout maze, Skin skin, float t, Vector3 a, Vector3 b, float width = 0.12f)
        {
            a.y = b.y = 0f;
            float len = Vector3.Distance(a, b);
            if (len < 0.02f) return;
            var ts = new List<float> { 0f, 1f };
            int steps = Mathf.CeilToInt(len / 1.2f);
            for (int k = 1; k < steps; k++) ts.Add(k / (float)steps);
            // Break at the maze's edges, so no piece hangs half on the floor and half on the turf.
            float half = maze.HalfExtent;
            foreach (float e in new[] { half, half + t, -half, -half - t })
            {
                if ((a.x - e) * (b.x - e) < 0f) ts.Add((e - a.x) / (b.x - a.x));
                if ((a.z - e) * (b.z - e) < 0f) ts.Add((e - a.z) / (b.z - a.z));
            }
            ts.Sort();
            var rot = Quaternion.LookRotation((b - a) / len);
            for (int i = 0; i < ts.Count - 1; i++)
            {
                float l = (ts[i + 1] - ts[i]) * len;
                if (l < 0.01f) continue;
                var mid = Vector3.Lerp(a, b, (ts[i] + ts[i + 1]) / 2f);
                if (!PitchGroundY(maze, mid, t, out float y)) continue;
                Prop("Line", parent, PrimitiveType.Cube, new Vector3(mid.x, y + 0.006f, mid.z), rot, new Vector3(width, 0.012f, l + 0.012f), skin.pitchLine, false);
            }
        }

        static void PitchMarkings(Transform parent, MazeLayout maze, Skin skin, float t)
        {
            float B = PitchB(maze), k = PitchScale(maze);
            void L(float x0, float z0, float x1, float z1) => PaintLine(parent, maze, skin, t, new Vector3(x0, 0f, z0), new Vector3(x1, 0f, z1));
            void Arc(Vector3 c, float r, float a0, float a1)
            {
                int segs = Mathf.Max(4, Mathf.CeilToInt(r * Mathf.Abs(a1 - a0) / 0.8f));
                for (int i = 0; i < segs; i++)
                {
                    float u0 = Mathf.Lerp(a0, a1, i / (float)segs), u1 = Mathf.Lerp(a0, a1, (i + 1) / (float)segs);
                    PaintLine(parent, maze, skin, t, c + new Vector3(Mathf.Cos(u0), 0f, Mathf.Sin(u0)) * r, c + new Vector3(Mathf.Cos(u1), 0f, Mathf.Sin(u1)) * r);
                }
            }
            void Spot(Vector3 p, float r)
            {
                if (!PitchGroundY(maze, p, t, out float y)) return;
                Prop("Spot", parent, PrimitiveType.Cylinder, new Vector3(p.x, y + 0.004f, p.z), Quaternion.identity, new Vector3(r * 2f, 0.006f, r * 2f), skin.pitchLine, false);
            }

            // Touchlines and goal lines; the halfway line; the centre circle and spot.
            L(-B, -B, B, -B); L(B, -B, B, B); L(B, B, -B, B); L(-B, B, -B, -B);
            L(-B, 0f, B, 0f);
            Arc(Vector3.zero, 9.15f * k, 0f, Mathf.PI * 2f);
            Spot(Vector3.zero, 0.2f);
            // Each end: the penalty box, the six-yard box, the penalty spot and the arc outside the box.
            foreach (float s in new[] { -1f, 1f })
            {
                float gl = s * B, pa = 16.5f * k, pw = 20.16f * k, ga = 5.5f * k, gw = 9.16f * k;
                L(-pw, gl, -pw, gl - s * pa); L(pw, gl, pw, gl - s * pa); L(-pw, gl - s * pa, pw, gl - s * pa);
                L(-gw, gl, -gw, gl - s * ga); L(gw, gl, gw, gl - s * ga); L(-gw, gl - s * ga, gw, gl - s * ga);
                var spot = new Vector3(0f, 0f, gl - s * 11f * k);
                Spot(spot, 0.15f);
                float th = Mathf.Acos(Mathf.Clamp01(5.5f / 9.15f));
                float toCentre = s > 0f ? -Mathf.PI / 2f : Mathf.PI / 2f;
                Arc(spot, 9.15f * k, toCentre - th, toCentre + th);
            }
            // Corner arcs.
            float cr = Mathf.Max(1f * k, 0.9f);
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    float a0 = Mathf.Atan2(0f, -sx), a1 = Mathf.Atan2(-sz, 0f);
                    if (a1 - a0 > Mathf.PI) a1 -= Mathf.PI * 2f;
                    if (a0 - a1 > Mathf.PI) a1 += Mathf.PI * 2f;
                    Arc(new Vector3(sx * B, 0f, sz * B), cr, a0, a1);
                }
        }

        // ---------------- Things on the pitch ----------------

        /// <summary>
        /// A goal: white posts and crossbar on the line, the net running back to two stanchions and
        /// down the sides. inward = the way it faces (toward the pitch).
        /// </summary>
        static void Goal(Transform parent, Vector3 line, Vector3 inward, float width, float height, float depth, Skin skin)
        {
            var rot = Quaternion.LookRotation(inward);
            var side = rot * Vector3.right;
            float r = Mathf.Max(0.06f, width * 0.012f);
            foreach (float s in new[] { -1f, 1f })
            {
                Prop("GoalPost", parent, PrimitiveType.Cylinder, line + side * (s * width / 2f) + Vector3.up * (height / 2f), Quaternion.identity, new Vector3(r * 2f, height / 2f, r * 2f), skin.pitchPost);
                Prop("GoalStanchion", parent, PrimitiveType.Cylinder, line - inward * depth + side * (s * width / 2f) + Vector3.up * (height * 0.375f), Quaternion.identity,
                    new Vector3(r, height * 0.375f, r), skin.pitchPost, false);
            }
            Prop("Crossbar", parent, PrimitiveType.Cylinder, line + Vector3.up * height, Quaternion.FromToRotation(Vector3.up, side), new Vector3(r * 2f, width / 2f + r, r * 2f), skin.pitchPost);
            // The net: the back, the two sides (their tops sloping down from the crossbar to the back), and the
            // roof. Real cords, not a cut-out texture: the texture's thin cord faded away to nothing a few metres off.
            float drop = height * 0.25f, back = height - drop, slope = Mathf.Sqrt(depth * depth + drop * drop);
            float cord = Mathf.Max(0.018f, width * 0.006f);
            int nx = Mathf.Max(6, Mathf.RoundToInt(width / 0.25f)), ny = Mathf.Max(4, Mathf.RoundToInt(back / 0.25f)), nz = Mathf.Max(3, Mathf.RoundToInt(depth / 0.25f));
            var tilt = rot * Quaternion.Euler(-Mathf.Atan2(drop, depth) * Mathf.Rad2Deg, 0f, 0f);
            void Cord(Vector3 at, Quaternion turn, Vector3 size) => Prop("GoalNetCord", parent, PrimitiveType.Cube, line + rot * at, turn, size, skin.pitchCord, false);
            for (int i = 0; i <= nx; i++)
            {
                float x = Mathf.Lerp(-width / 2f, width / 2f, i / (float)nx);
                Cord(new Vector3(x, back / 2f, -depth), rot, new Vector3(cord, back, cord));
                Cord(new Vector3(x, height - drop / 2f, -depth / 2f), tilt, new Vector3(cord, cord, slope));
            }
            for (int j = 0; j <= ny; j++) Cord(new Vector3(0f, Mathf.Max(0.06f, back * j / ny), -depth), rot, new Vector3(width, cord, cord));
            for (int k = 1; k < nz; k++) Cord(new Vector3(0f, height - drop * k / nz, -depth * k / nz), rot, new Vector3(width, cord, cord));
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * width / 2f;
                for (int k = 1; k < nz; k++)
                {
                    float top = height - drop * k / nz;
                    Cord(new Vector3(x, top / 2f, -depth * k / nz), rot, new Vector3(cord, top, cord));
                }
                for (float y = back / ny; y < height - 0.05f; y += back / ny)
                {
                    float reach = Mathf.Min(1f, (height - y) / drop) * depth;   // (above the back net, only as far as the sloping top)
                    Cord(new Vector3(x, y, -reach / 2f), rot, new Vector3(cord, cord, reach));
                }
            }
        }

        /// <summary>A row of free-kick mannequins in the dimension's colour, standing shoulder to shoulder beside the net.</summary>
        static void MannequinWall(Transform parent, Vector3 face, Vector3 outN, Vector3 along, Skin skin)
        {
            var rot = Quaternion.LookRotation(outN);
            for (int k = 0; k < 4; k++)
            {
                var p = face + outN * 0.32f + along * ((k - 1.5f) * 0.66f);
                Prop("DummyBase", parent, PrimitiveType.Cube, p + Vector3.up * 0.04f, rot, new Vector3(0.5f, 0.08f, 0.36f), skin.pitchBoard);
                Prop("DummyLegs", parent, PrimitiveType.Cube, p + Vector3.up * 0.5f, rot, new Vector3(0.34f, 0.84f, 0.14f), skin.pitchColor);
                Prop("DummyBody", parent, PrimitiveType.Capsule, p + Vector3.up * 1.22f, rot, new Vector3(0.5f, 0.38f, 0.2f), skin.pitchColor);
                Prop("DummyHead", parent, PrimitiveType.Sphere, p + Vector3.up * 1.72f, Quaternion.identity, Vector3.one * 0.26f, skin.pitchColor);
            }
        }

        /// <summary>Training gear against a wall (kept within a metre of it, out of the runner's way).</summary>
        static void TrainingGear(Transform parent, Vector3 spot, Vector3 outN, Vector3 along, int key, float c, Skin skin)
        {
            var rot = Quaternion.LookRotation(outN);
            switch (key % 10)
            {
                case 0:
                case 1: // a row of cones
                    for (int k = -1; k <= 1; k++)
                        Prop("Cone", parent, Cone, spot + outN * 0.4f + along * (k * 0.45f), Quaternion.identity, new Vector3(0.12f, 0.24f, 0.12f), skin.pitchColor);
                    break;
                case 2: // a ball by a cone
                    Ball(parent, spot + outN * 0.45f + Vector3.up * 0.11f, Quaternion.Euler(0f, key % 360, 30f), skin);
                    Prop("Cone", parent, Cone, spot + outN * 0.35f + along * 0.5f, Quaternion.identity, new Vector3(0.12f, 0.24f, 0.12f), skin.pitchColor);
                    break;
                case 3: // a mesh bag of balls slumped against the wall, and a couple that rolled out
                    for (int k = 0; k < 6; k++)
                        Ball(parent, spot + outN * (0.22f + (k % 2) * 0.18f) + along * ((k / 2 - 1) * 0.2f) + Vector3.up * (0.11f + (k % 3 == 2 ? 0.17f : 0f)),
                            Quaternion.Euler(k * 40f, k * 70f, 0f), skin);
                    Prop("BagNet", parent, PrimitiveType.Sphere, spot + outN * 0.31f + Vector3.up * 0.18f, rot, new Vector3(0.7f, 0.42f, 0.46f), skin.pitchGoalNet, false);
                    Ball(parent, spot + outN * 0.7f + along * 0.55f + Vector3.up * 0.11f, Quaternion.Euler(20f, 50f, 0f), skin);
                    break;
                case 4: // a bottle carrier: a crate with water bottles, caps in the dimension's colour
                    Prop("Crate", parent, PrimitiveType.Cube, spot + outN * 0.3f + Vector3.up * 0.13f, rot, new Vector3(0.5f, 0.26f, 0.34f), skin.pitchBoard);
                    for (int k = 0; k < 6; k++)
                    {
                        var bp = spot + outN * (0.22f + (k / 3) * 0.16f) + along * ((k % 3 - 1) * 0.15f);
                        Prop("Bottle", parent, PrimitiveType.Cylinder, bp + Vector3.up * 0.38f, Quaternion.identity, new Vector3(0.07f, 0.12f, 0.07f), skin.pitchPost);
                        Prop("BottleCap", parent, PrimitiveType.Cylinder, bp + Vector3.up * 0.52f, Quaternion.identity, new Vector3(0.04f, 0.02f, 0.04f), skin.pitchColor, false);
                    }
                    break;
                case 5: // an agility ladder flat on the grass, rungs in the dimension's colour
                {
                    var p = spot + outN * 0.55f;
                    foreach (float s in new[] { -0.2f, 0.2f })
                        Prop("LadderRail", parent, PrimitiveType.Cube, p + outN * s + Vector3.up * 0.018f, Quaternion.LookRotation(along), new Vector3(0.03f, 0.012f, 2.2f), skin.pitchBoard, false);
                    for (int k = 0; k < 5; k++)
                        Prop("LadderRung", parent, PrimitiveType.Cube, p + along * ((k - 2f) * 0.48f) + Vector3.up * 0.022f, Quaternion.LookRotation(along), new Vector3(0.44f, 0.012f, 0.04f), skin.pitchColor, false);
                    break;
                }
                case 6: // slalom poles in the dimension's colour
                    for (int k = -1; k <= 1; k++)
                    {
                        var p = spot + outN * 0.45f + along * (k * 0.5f);
                        Prop("PoleBase", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.02f, Quaternion.identity, new Vector3(0.24f, 0.02f, 0.24f), skin.pitchBoard);
                        Prop("SlalomPole", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.85f, Quaternion.identity, new Vector3(0.05f, 0.85f, 0.05f), skin.pitchColor);
                    }
                    break;
                case 7: // a kit bag lying by the wall, a stripe in the dimension's colour
                    Prop("KitBag", parent, PrimitiveType.Capsule, spot + outN * 0.32f + Vector3.up * 0.2f, Quaternion.LookRotation(outN) * Quaternion.Euler(0f, 90f, 90f), new Vector3(0.38f, 0.42f, 0.38f), skin.pitchDark);
                    Prop("KitBagStripe", parent, PrimitiveType.Cylinder, spot + outN * 0.32f + Vector3.up * 0.2f, Quaternion.FromToRotation(Vector3.up, along), new Vector3(0.4f, 0.06f, 0.4f), skin.pitchColor, false);
                    break;
                default: break; // bare turf
            }
        }

        // ---------------- The stadium (shared by every dimension) ----------------

        const int LowerRows = 13, UpperRows = 11;
        const float LowerTread = 0.8f, LowerRise = 0.42f, UpperTread = 0.85f, UpperRise = 0.58f;
        const float StandWallTop = 1.6f, BoxBand = 2.6f;

        /// <summary>The stands' profile: each row's distance out from the front, and its top.</summary>
        static void StandRow(int row, out float u0, out float u1, out float top)
        {
            if (row < LowerRows)
            {
                u0 = 0.5f + row * LowerTread; u1 = u0 + LowerTread;
                top = StandWallTop + (row + 1) * LowerRise;
                return;
            }
            int k = row - LowerRows;
            float lowerEnd = 0.5f + LowerRows * LowerTread + 1.4f;                     // + the boxes' walkway
            float lowerTop = StandWallTop + LowerRows * LowerRise + BoxBand;
            u0 = lowerEnd + k * UpperTread; u1 = u0 + UpperTread;
            top = lowerTop + (k + 1) * UpperRise;
        }

        static float StandDepth => 0.5f + LowerRows * LowerTread + 1.4f + UpperRows * UpperTread + 1.2f;
        static float StandTop => StandWallTop + LowerRows * LowerRise + BoxBand + UpperRows * UpperRise;

        /// <summary>A box in stand s (0 +Z, 1 +X, 2 -Z, 3 -X): from a0 to a1 along it, u0 to u1 out from its front at d0, y0 to y1 up.</summary>
        /// (No shadows by default: the stands are tall, and their shadows across the pitch made a long,
        /// low-detail edge that flickered with the cel-shading.)
        static void StandBox(string name, Transform parent, int s, float d0, float a0, float a1, float u0, float u1, float y0, float y1, Material mat, bool shadows = false)
        {
            var rot = Quaternion.Euler(0f, s * 90f, 0f);
            var outward = rot * Vector3.forward;
            var side = rot * Vector3.right;
            var pos = outward * (d0 + (u0 + u1) / 2f) + side * ((a0 + a1) / 2f) + Vector3.up * ((y0 + y1) / 2f);
            Prop(name, parent, PrimitiveType.Cube, pos, rot, new Vector3(a1 - a0, y1 - y0, u1 - u0), mat, shadows);
        }

        /// <summary>
        /// The Pitch's stadium, round every dimension: the ring of LED ad boards, the two big goals,
        /// corner flags, the dugouts and the photographers and TV cameras; four stands (a lower
        /// tier, a band of glass-fronted boxes with an LED ribbon, an upper tier, a roof with
        /// floodlights along its edge, a band of seats in the dimension's colour), floodlight
        /// pylons and two big screens in the corners, and the plaza outside with trees, flags and
        /// kiosks. Made once per maze size and shared; the cheering crowd stands in the stands.
        /// </summary>
        public static void AddPitchStadium(Transform parent, MazeLayout maze, Skin skin, int layer)
        {
            var cache = Stadium("pitch", parent, maze, skin, temp => BuildPitchSurrounds(temp, maze, skin), () =>
            {
                float d0 = PitchStandsFront(maze), L = d0;
                var seats = new List<Seat>();
                for (int s = 0; s < 4; s++)
                {
                    var rot = Quaternion.Euler(0f, s * 90f, 0f);
                    var outward = rot * Vector3.forward;
                    var side = rot * Vector3.right;
                    var face = Quaternion.LookRotation(-outward);
                    for (int row = 0; row < LowerRows + UpperRows; row++)
                    {
                        StandRow(row, out float u0, out float u1, out float top);
                        int m = Mathf.FloorToInt((2f * L - 2f) / 0.62f);
                        for (int f = 0; f < m; f++)
                        {
                            float a = -L + 1f + (f + 0.5f) * (2f * L - 2f) / m;
                            if (Mathf.Abs(Mathf.Repeat(a + L, 10f) - 5f) < 0.55f) continue;   // the aisles
                            seats.Add(new Seat { pos = outward * (d0 + u0 + 0.5f) + side * a + Vector3.up * top, rot = face });
                        }
                    }
                }
                return BuildModernCrowd(seats, 6500, 0.55f, 0.06f, 8803);
            });
            PlaceStands(parent, cache, layer, m => m == cache.standsSkin.pitchColor ? skin.pitchColor : m == cache.standsSkin.pitchLed ? skin.pitchLed : m);
            PlaceCrowd(parent, cache.crowd, skin.pitchCrowd, skin.pitchColor, layer);
        }

        static void BuildPitchSurrounds(Transform parent, MazeLayout maze, Skin skin)
        {
            float B = PitchB(maze), R = PitchBoardRing(maze), d0 = PitchStandsFront(maze), L = d0;
            float depth = StandDepth, top = StandTop, dBack = d0 + depth;
            var space = new Spacing();

            // ---- The big goals at each end, and the corner flags ----
            float gw = PitchGoalWidth(maze);
            foreach (float s in new[] { -1f, 1f })
            {
                Goal(parent, new Vector3(0f, -0.05f, s * B), new Vector3(0f, 0f, -s), gw, GoalHeight, GoalDepth, skin);
                space.Add(new Vector3(0f, 0f, s * (B + GoalDepth / 2f)), gw / 2f + 0.6f);
            }
            foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                {
                    var p = new Vector3(sx * B, -0.05f, sz * B);
                    Prop("CornerFlagPole", parent, PrimitiveType.Cylinder, p + Vector3.up * 0.75f, Quaternion.identity, new Vector3(0.05f, 0.75f, 0.05f), skin.pitchPost);
                    var flagRot = Quaternion.LookRotation(new Vector3(sx, 0f, sz));
                    Prop("CornerFlag", parent, PrimitiveType.Cube, p + Vector3.up * 1.36f + flagRot * new Vector3(0f, 0f, 0.2f), flagRot * Quaternion.Euler(0f, 90f, 0f), new Vector3(0.4f, 0.28f, 0.015f), skin.pitchColor);
                    space.Add(p, 0.8f);
                }

            // ---- The ring of LED ad boards round the pitch, glowing toward it ----
            for (int s = 0; s < 4; s++)
            {
                var rot = Quaternion.Euler(0f, s * 90f, 0f);
                var outward = rot * Vector3.forward;
                var side = rot * Vector3.right;
                // (The sides along X stop short of the corners, so the boards never overlap there.)
                float span = s % 2 == 0 ? R + 0.15f : R - 0.15f;
                int pieces = Mathf.CeilToInt(2f * span / 3f);
                float len = 2f * span / pieces;
                for (int k = 0; k < pieces; k++)
                {
                    float a = -span + (k + 0.5f) * len;
                    var p = outward * R + side * a + Vector3.up * 0.45f;
                    Prop("RingBoard", parent, PrimitiveType.Cube, p, rot, new Vector3(len, 1.0f, 0.24f), skin.pitchBoard);
                    Prop("RingLed", parent, PrimitiveType.Cube, p - outward * 0.13f + Vector3.up * 0.02f, rot, new Vector3(len - 0.08f, 0.78f, 0.02f), skin.pitchLed, false);
                }
            }

            // ---- Dugouts on the east touchline ----
            foreach (float zc in new[] { -5.5f, 5.5f })
            {
                if (Mathf.Abs(zc) + 2.4f > B) continue;
                float x0 = B + 0.9f, x1 = B + 2.9f;
                var c = new Vector3((x0 + x1) / 2f, -0.05f, zc);
                Prop("DugoutFloor", parent, PrimitiveType.Cube, c + Vector3.up * 0.04f, Quaternion.identity, new Vector3(2f, 0.08f, 4.4f), skin.pitchConcrete);
                Prop("DugoutBack", parent, PrimitiveType.Cube, new Vector3(x1 - 0.1f, -0.05f + 1.05f, zc), Quaternion.identity, new Vector3(0.2f, 2.1f, 4.4f), skin.pitchBoard);
                Prop("DugoutRoof", parent, PrimitiveType.Cube, new Vector3((x0 + x1) / 2f - 0.1f, -0.05f + 2.05f, zc), Quaternion.Euler(0f, 0f, -6f), new Vector3(2.3f, 0.08f, 4.6f), skin.pitchGlass);
                foreach (float s in new[] { -1f, 1f })
                    Prop("DugoutSide", parent, PrimitiveType.Cube, new Vector3((x0 + x1) / 2f, -0.05f + 1f, zc + s * 2.2f), Quaternion.identity, new Vector3(2f, 1.95f, 0.06f), skin.pitchGlass);
                for (int k = 0; k < 6; k++)
                {
                    float z = zc - 1.75f + k * 0.7f;
                    Prop("DugoutSeat", parent, PrimitiveType.Cube, new Vector3(x1 - 0.55f, -0.05f + 0.45f, z), Quaternion.identity, new Vector3(0.48f, 0.12f, 0.5f), skin.pitchColor);
                    Prop("DugoutSeatBack", parent, PrimitiveType.Cube, new Vector3(x1 - 0.3f, -0.05f + 0.75f, z), Quaternion.identity, new Vector3(0.08f, 0.55f, 0.5f), skin.pitchColor);
                }
                space.Add(c, 2.6f);
            }

            // ---- Photographers behind the goal lines, TV cameras on the west touchline ----
            var rng = new System.Random(1966);
            foreach (float s in new[] { -1f, 1f })
                for (float x = -B + 2.2f; x <= B - 2.2f; x += 1.7f)
                {
                    if (Mathf.Abs(x) < gw / 2f + 1.2f || rng.NextDouble() < 0.45) continue;
                    var p = new Vector3(x + (float)(rng.NextDouble() - 0.5) * 0.5f, -0.05f, s * (B + 1.1f));
                    if (!space.IsClear(p, 0.5f, 0.2f)) continue;
                    space.Add(p, 0.5f);
                    Photographer(parent, p, new Vector3(0f, 0f, -s), skin);
                }
            for (float z = -B + 4f; z <= B - 4f; z += 8f)
            {
                var p = new Vector3(-(B + 1.7f), -0.05f, z);
                if (!space.IsClear(p, 0.9f, 0.2f)) continue;
                space.Add(p, 0.9f);
                TvCamera(parent, p, Vector3.right, skin);
            }

            // ---- The stands ----
            const int rows = LowerRows + UpperRows;
            float lowerTopY = StandWallTop + LowerRows * LowerRise;
            for (int s = 0; s < 4; s++)
            {
                // The front wall, with a band in the dimension's colour.
                StandBox("StandWall", parent, s, d0, -L, L, 0f, 0.5f, -0.1f, StandWallTop, skin.pitchConcrete);
                StandBox("StandWallBand", parent, s, d0, -L, L, -0.03f, 0.02f, StandWallTop - 0.55f, StandWallTop - 0.25f, skin.pitchColor, false);
                for (int row = 0; row < rows; row++)
                {
                    StandRow(row, out float u0, out float u1, out float rt);
                    float rise = row < LowerRows ? LowerRise : UpperRise;
                    StandBox("Step", parent, s, d0, -L, L, u0, u1, rt - rise - 0.6f, rt, skin.pitchConcrete);
                    // A row of seats along the front of each step: a band of rows in the dimension's colour.
                    bool band = row == 5 || row == 6 || row == LowerRows + 4 || row == LowerRows + 5;
                    StandBox("Seats", parent, s, d0, -L + 0.3f, L - 0.3f, u0 + 0.05f, u0 + 0.42f, rt, rt + 0.16f, band ? skin.pitchColor : skin.pitchSeat, false);
                    StandBox("SeatBacks", parent, s, d0, -L + 0.3f, L - 0.3f, u0 + 0.38f, u0 + 0.46f, rt, rt + 0.42f, band ? skin.pitchColor : skin.pitchSeat, false);
                }
                // Aisle stairs every 10 m.
                for (float a = -L + 5f; a < L - 1f; a += 10f)
                    for (int row = 0; row < rows; row++)
                    {
                        StandRow(row, out float u0, out float u1, out float rt);
                        float rise = row < LowerRows ? LowerRise : UpperRise;
                        StandBox("AisleStep", parent, s, d0, a - 0.5f, a + 0.5f, u0 - 0.02f, u0 + 0.4f, rt - rise, rt - rise / 2f + 0.01f, skin.pitchConcrete);
                    }
                // The boxes: a walkway, a glass front, an LED ribbon round the stadium above it.
                float bu0 = 0.5f + LowerRows * LowerTread;
                StandBox("Walkway", parent, s, d0, -L, L, bu0, bu0 + 1.4f, lowerTopY - 0.6f, lowerTopY, skin.pitchConcrete);
                StandBox("BoxGlass", parent, s, d0, -L, L, bu0 + 1.1f, bu0 + 1.4f, lowerTopY, lowerTopY + BoxBand - 0.75f, skin.pitchGlass);
                StandBox("LedRibbon", parent, s, d0, -L, L, bu0 + 1.05f, bu0 + 1.45f, lowerTopY + BoxBand - 0.75f, lowerTopY + BoxBand, skin.pitchLed, false);
                // The back wall and the roof cantilevered out over the upper tier.
                StandBox("BackWall", parent, s, d0, -L, L, depth - 1.2f, depth, -0.1f, top + 2.2f, skin.pitchConcrete);
                float roofY = top + 3.4f, reach = (UpperRows * UpperTread) * 0.7f + 1.2f;
                StandBox("Roof", parent, s, d0, -L - 1f, L + 1f, depth - reach, depth + 0.4f, roofY, roofY + 0.35f, skin.pitchRoof);
                StandBox("RoofFascia", parent, s, d0, -L - 1f, L + 1f, depth - reach - 0.15f, depth - reach + 0.1f, roofY - 0.5f, roofY + 0.45f, skin.pitchColor);
                StandBox("RoofLights", parent, s, d0, -L, L, depth - reach + 0.15f, depth - reach + 0.55f, roofY - 0.28f, roofY, skin.pitchLight, false);
                for (float a = -L; a <= L + 0.01f; a += 9f)
                {
                    StandBox("RoofTruss", parent, s, d0, a - 0.2f, a + 0.2f, depth - reach, depth + 0.3f, roofY + 0.35f, roofY + 1.3f, skin.pitchSteel);
                    StandBox("RoofColumn", parent, s, d0, a - 0.25f, a + 0.25f, depth - 0.9f, depth - 0.4f, top + 2.2f, roofY, skin.pitchSteel);
                }
                // The ends of each stand: a low wall stepping up with the rows (so the tiers' profile
                // shows at the corners), and the back wall's end.
                foreach (float e in new[] { -1f, 1f })
                {
                    float a0 = e > 0 ? L - 0.35f : -L, a1 = e > 0 ? L : -L + 0.35f;
                    for (int row = 0; row < rows; row++)
                    {
                        StandRow(row, out float u0, out float u1, out float rt);
                        StandBox("StandEndWall", parent, s, d0, a0, a1, u0, u1 + 0.01f, rt - 0.5f, rt + 0.9f, skin.pitchConcrete);
                    }
                    StandBox("StandEndBoxes", parent, s, d0, a0, a1, bu0, bu0 + 1.45f, lowerTopY - 0.6f, lowerTopY + BoxBand, skin.pitchConcrete);
                }
            }

            // ---- The corners: a floodlight pylon in each, a big screen in two ----
            for (int q = 0; q < 4; q++)
            {
                float sx = q % 2 == 0 ? 1f : -1f, sz = q < 2 ? 1f : -1f;
                var diag = new Vector3(sx, 0f, sz).normalized;
                var pylon = new Vector3(sx, 0f, sz) * (d0 + depth * 0.62f);
                FloodlightPylon(parent, pylon, -diag, top + 15f, skin);
                if (q == 0 || q == 3)
                {
                    var sp = new Vector3(sx, 0f, sz) * (d0 + 5.5f); // (clear of the stands' ends either side)
                    BigScreen(parent, sp, -diag, skin);
                }
            }

            // ---- The plaza outside (and in the open corners), with trees, flags and kiosks ----
            float far = ViewReach(maze) + 25f;
            Prop("PlazaN", parent, PrimitiveType.Cube, new Vector3(0f, -0.07f, (d0 + far) / 2f), Quaternion.identity, new Vector3(2f * far, 0.05f, far - d0), skin.pitchPlaza, false);
            Prop("PlazaS", parent, PrimitiveType.Cube, new Vector3(0f, -0.07f, -(d0 + far) / 2f), Quaternion.identity, new Vector3(2f * far, 0.05f, far - d0), skin.pitchPlaza, false);
            Prop("PlazaE", parent, PrimitiveType.Cube, new Vector3((d0 + far) / 2f, -0.07f, 0f), Quaternion.identity, new Vector3(far - d0, 0.05f, 2f * d0), skin.pitchPlaza, false);
            Prop("PlazaW", parent, PrimitiveType.Cube, new Vector3(-(d0 + far) / 2f, -0.07f, 0f), Quaternion.identity, new Vector3(far - d0, 0.05f, 2f * d0), skin.pitchPlaza, false);

            var orng = new System.Random(2210);
            float Rnd() => (float)orng.NextDouble();
            float inner = dBack + 2.5f, outer = ViewReach(maze) + 8f;
            int kiosks = CountForYard(inner, outer, 0.012f, 4, 60);
            for (int k = 0; k < kiosks; k++)
            {
                if (!space.InYard(orng, inner, outer, 2.2f, out var p, gap: 1.5f)) continue;
                Kiosk(parent, p, Quaternion.LookRotation(-new Vector3(p.x, 0f, p.z)), skin);
            }
            int flags = CountForYard(inner, outer, 0.02f, 8, 90);
            for (int k = 0; k < flags; k++)
            {
                if (!space.InYard(orng, inner, outer, 0.5f, out var p, gap: 2.5f)) continue;
                Prop("FlagPole", parent, PrimitiveType.Cylinder, p + Vector3.up * 3f, Quaternion.identity, new Vector3(0.12f, 3f, 0.12f), skin.pitchPost);
                var yaw = Quaternion.Euler(0f, Rnd() * 360f, 0f);
                Prop("Flag", parent, PrimitiveType.Cube, p + Vector3.up * 5.3f + yaw * new Vector3(0.75f, 0f, 0f), yaw, new Vector3(1.4f, 0.9f, 0.03f), skin.pitchColor);
            }
            int trees = CountForYard(inner, outer, 0.05f, 12, 220);
            for (int k = 0; k < trees; k++)
            {
                float size = 0.8f + Rnd() * 0.6f;
                if (!space.InYard(orng, inner, outer, 1.6f * size, out var p, gap: 0.6f)) continue;
                Prop("TreeTrunk", parent, PrimitiveType.Cylinder, p + Vector3.up * (1.2f * size), Quaternion.identity, new Vector3(0.3f * size, 1.2f * size, 0.3f * size), skin.pitchBark);
                Prop("TreeTop", parent, ClayKit.Ball, p + Vector3.up * (3.1f * size), Quaternion.Euler(0f, Rnd() * 360f, 0f), new Vector3(2.8f, 2.4f, 2.8f) * size, skin.pitchLeaf);
                Prop("TreeTop2", parent, ClayKit.Ball, p + Vector3.up * (3.9f * size) + new Vector3(0.4f, 0f, -0.3f) * size, Quaternion.identity, new Vector3(1.8f, 1.6f, 1.8f) * size, skin.pitchLeaf);
            }
        }

        /// <summary>A photographer kneeling behind the goal line in a bib of the dimension's colour, a long lens pointed at the pitch.</summary>
        static void Photographer(Transform parent, Vector3 p, Vector3 facing, Skin skin)
        {
            var rot = Quaternion.LookRotation(facing);
            Prop("PhotoLegs", parent, PrimitiveType.Cube, p + rot * new Vector3(0f, 0.2f, -0.15f), rot, new Vector3(0.36f, 0.4f, 0.5f), skin.pitchDark);
            Prop("PhotoBody", parent, PrimitiveType.Capsule, p + rot * new Vector3(0f, 0.72f, 0f), rot, new Vector3(0.42f, 0.32f, 0.3f), skin.pitchDark);
            Prop("PhotoBib", parent, PrimitiveType.Capsule, p + rot * new Vector3(0f, 0.74f, 0f), rot, new Vector3(0.45f, 0.26f, 0.33f), skin.pitchColor);
            Prop("PhotoHead", parent, PrimitiveType.Sphere, p + rot * new Vector3(0f, 1.15f, 0.02f), Quaternion.identity, Vector3.one * 0.24f, skin.pitchSkinTone);
            Prop("Camera", parent, PrimitiveType.Cube, p + rot * new Vector3(0f, 1.1f, 0.25f), rot, new Vector3(0.16f, 0.14f, 0.12f), skin.pitchDark);
            Prop("Lens", parent, PrimitiveType.Cylinder, p + rot * new Vector3(0f, 1.1f, 0.5f), rot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.11f, 0.2f, 0.11f), skin.pitchPost);
        }

        /// <summary>A TV camera on a tripod with its operator, looking out over the pitch.</summary>
        static void TvCamera(Transform parent, Vector3 p, Vector3 facing, Skin skin)
        {
            var rot = Quaternion.LookRotation(facing);
            for (int k = 0; k < 3; k++)
            {
                var leg = Quaternion.Euler(0f, k * 120f, 0f) * new Vector3(0f, 0f, 0.35f);
                var foot = p + leg;
                var head = p + Vector3.up * 1.3f;
                Prop("TripodLeg", parent, PrimitiveType.Cylinder, (foot + head) / 2f, Quaternion.FromToRotation(Vector3.up, head - foot), new Vector3(0.04f, (head - foot).magnitude / 2f, 0.04f), skin.pitchDark);
            }
            Prop("TvCameraBody", parent, PrimitiveType.Cube, p + Vector3.up * 1.48f, rot, new Vector3(0.28f, 0.32f, 0.6f), skin.pitchDark);
            Prop("TvLens", parent, PrimitiveType.Cylinder, p + Vector3.up * 1.48f + facing * 0.42f, rot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0.2f, 0.12f, 0.2f), skin.pitchDark);
            Prop("TvCameraStripe", parent, PrimitiveType.Cube, p + Vector3.up * 1.66f, rot, new Vector3(0.29f, 0.04f, 0.61f), skin.pitchColor, false);
            var op = p - facing * 0.75f;
            Prop("OperatorLegs", parent, PrimitiveType.Cube, op + Vector3.up * 0.45f, rot, new Vector3(0.34f, 0.9f, 0.2f), skin.pitchDark);
            Prop("OperatorBody", parent, PrimitiveType.Capsule, op + Vector3.up * 1.25f, rot, new Vector3(0.46f, 0.36f, 0.28f), skin.pitchColor);
            Prop("OperatorHead", parent, PrimitiveType.Sphere, op + Vector3.up * 1.72f, Quaternion.identity, Vector3.one * 0.25f, skin.pitchSkinTone);
        }

        /// <summary>A lattice floodlight pylon with a bank of lights at the top, angled down at the pitch.</summary>
        static void FloodlightPylon(Transform parent, Vector3 p, Vector3 facing, float height, Skin skin)
        {
            float baseW = 2.4f, topW = 1.0f;
            foreach (var (x, z) in new[] { (-1f, -1f), (1f, -1f), (-1f, 1f), (1f, 1f) })
            {
                var foot = p + new Vector3(x, 0f, z) * baseW / 2f;
                var head = p + new Vector3(x, 0f, z) * topW / 2f + Vector3.up * height;
                Prop("PylonLeg", parent, PrimitiveType.Cube, (foot + head) / 2f, Quaternion.FromToRotation(Vector3.up, head - foot), new Vector3(0.2f, (head - foot).magnitude, 0.2f), skin.pitchSteel, false);
            }
            for (float y = 4f; y < height - 2f; y += 4f)
            {
                float w = Mathf.Lerp(baseW, topW, y / height);
                foreach (var dir in new[] { Vector3.right, Vector3.forward })
                    foreach (float s in new[] { -1f, 1f })
                    {
                        var other = dir == Vector3.right ? Vector3.forward : Vector3.right;
                        Prop("PylonBrace", parent, PrimitiveType.Cube, p + other * (s * w / 2f) + Vector3.up * y, Quaternion.LookRotation(dir), new Vector3(0.1f, 0.1f, w), skin.pitchSteel, false);
                    }
            }
            var rot = Quaternion.LookRotation(facing) * Quaternion.Euler(25f, 0f, 0f);
            var headPos = p + Vector3.up * (height + 1.6f);
            Prop("LightFrame", parent, PrimitiveType.Cube, headPos, rot, new Vector3(5.4f, 3.4f, 0.4f), skin.pitchSteel, false);
            for (int i = 0; i < 4; i++)
                for (int j = 0; j < 3; j++)
                    Prop("Lamp", parent, PrimitiveType.Cube, headPos + rot * new Vector3((i - 1.5f) * 1.25f, (j - 1f) * 1.0f, 0.24f), rot, new Vector3(1.0f, 0.8f, 0.1f), skin.pitchLight, false);
        }

        /// <summary>A big screen on a steel frame, facing the pitch, showing the score.</summary>
        static void BigScreen(Transform parent, Vector3 p, Vector3 facing, Skin skin)
        {
            var rot = Quaternion.LookRotation(facing);
            float bottom = StandTop * 0.55f, w = 12f, hgt = 6f;
            foreach (float s in new[] { -1f, 1f })
                Prop("ScreenLeg", parent, PrimitiveType.Cube, p + rot * new Vector3(s * w * 0.35f, 0f, -0.8f) + Vector3.up * (bottom / 2f), rot, new Vector3(0.5f, bottom, 0.5f), skin.pitchSteel, false);
            var c = p + Vector3.up * (bottom + hgt / 2f);
            Prop("ScreenFrame", parent, PrimitiveType.Cube, c - facing * 0.5f, rot, new Vector3(w + 0.6f, hgt + 0.6f, 0.7f), skin.pitchBoard, false);
            Prop("Screen", parent, PrimitiveType.Cube, c, rot, new Vector3(w, hgt, 0.1f), skin.pitchScreen, false);
            Prop("ScreenTop", parent, PrimitiveType.Cube, c + Vector3.up * (hgt / 2f + 0.45f) - facing * 0.5f, rot, new Vector3(w + 0.6f, 0.3f, 0.75f), skin.pitchColor, false);
        }

        /// <summary>A food kiosk: a little hut with a counter and a striped canopy in the dimension's colour and white.</summary>
        static void Kiosk(Transform parent, Vector3 p, Quaternion rot, Skin skin)
        {
            Prop("Kiosk", parent, PrimitiveType.Cube, p + Vector3.up * 1.3f, rot, new Vector3(3f, 2.6f, 2.2f), skin.pitchRoof);
            Prop("KioskCounter", parent, PrimitiveType.Cube, p + rot * new Vector3(0f, 1.05f, 1.15f), rot, new Vector3(2.8f, 0.12f, 0.4f), skin.pitchBoard);
            for (int k = 0; k < 5; k++)
                Prop("KioskStripe", parent, PrimitiveType.Cube, p + rot * new Vector3((k - 2f) * 0.62f, 2.65f, 1.45f), rot * Quaternion.Euler(-22f, 0f, 0f),
                    new Vector3(0.62f, 0.06f, 1.0f), k % 2 == 0 ? skin.pitchColor : skin.pitchPost);
            Prop("KioskRoof", parent, PrimitiveType.Cube, p + Vector3.up * 2.68f, rot, new Vector3(3.2f, 0.16f, 2.4f), skin.pitchColor);
        }
    }
}
