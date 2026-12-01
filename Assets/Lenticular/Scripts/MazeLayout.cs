using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// A square grid maze with thin walls between cells. Walls only sit on cell edges.
    /// Cell (0,0) is the south-west corner. A shaped maze (circle, heart...) switches off the
    /// cells outside its outline: those are not part of the maze, and a wall always stands
    /// between a maze cell and an outside one, so movement and pathfinding never leave the shape.
    /// </summary>
    [Serializable]
    public class MazeLayout
    {
        public int size;
        public float cellSize;
        public bool[] wallNorth; // wall on the north edge of cell (x,y)
        public bool[] wallEast;  // wall on the east edge of cell (x,y)
        [System.NonSerialized] public bool[] holes; // Master difficulty: cells with a hole in the floor (null = none)
        [System.NonSerialized] public bool[] active; // shaped mazes: cells inside the outline (null = every cell)

        public bool HasHoles => holes != null;
        public bool IsShaped => active != null;

        /// <summary>Is this cell part of the maze (inside the grid and inside the shape)?</summary>
        public bool IsActive(Vector2Int c) => InBounds(c) && (active == null || active[Index(c.x, c.y)]);

        /// <summary>Is there a hole in the floor of this cell?</summary>
        public bool IsHole(Vector2Int c) => holes != null && InBounds(c) && holes[Index(c.x, c.y)];

        public void SetHole(Vector2Int c, bool hole)
        {
            if (!InBounds(c)) return;
            holes ??= new bool[size * size];
            holes[Index(c.x, c.y)] = hole;
        }

        int Index(int x, int y) => y * size + x;

        public float HalfExtent => size * cellSize * 0.5f;

        public bool InBounds(Vector2Int c) => c.x >= 0 && c.y >= 0 && c.x < size && c.y < size;

        /// <summary>
        /// Is there a wall on this side of the cell? Works for any cell, even outside the grid or
        /// the shape: the edge between a maze cell and an outside cell is always a wall; between
        /// two outside cells there is none; between two maze cells it's the maze's own wall.
        /// </summary>
        public bool HasWall(Vector2Int c, Cardinal d)
        {
            bool a = IsActive(c), b = IsActive(c + d.Step());
            if (a != b) return true;
            if (!a) return false;
            return d switch
            {
                Cardinal.North => wallNorth[Index(c.x, c.y)],
                Cardinal.East => wallEast[Index(c.x, c.y)],
                Cardinal.South => wallNorth[Index(c.x, c.y - 1)],
                _ => wallEast[Index(c.x - 1, c.y)],
            };
        }

        public bool CanMove(Vector2Int c, Cardinal d) => !HasWall(c, d);

        public Vector3 CellCenter(Vector2Int c) =>
            new Vector3((c.x + 0.5f) * cellSize - HalfExtent, 0f, (c.y + 0.5f) * cellSize - HalfExtent);

        /// <summary>World position to fractional cell coordinates (0..size on each axis).</summary>
        public Vector2 WorldToMap(Vector3 p) =>
            new Vector2((p.x + HalfExtent) / cellSize, (p.z + HalfExtent) / cellSize);

        /// <summary>Add or remove the wall on one side of a cell. The outer boundary always stays walled.</summary>
        public void SetWall(Vector2Int c, Cardinal d, bool wall)
        {
            if (!InBounds(c) || !InBounds(c + d.Step())) return;
            switch (d)
            {
                case Cardinal.North: wallNorth[Index(c.x, c.y)] = wall; break;
                case Cardinal.East: wallEast[Index(c.x, c.y)] = wall; break;
                case Cardinal.South: wallNorth[Index(c.x, c.y - 1)] = wall; break;
                default: wallEast[Index(c.x - 1, c.y)] = wall; break;
            }
        }

        void Open(Vector2Int c, Cardinal d) => SetWall(c, d, false);

        int WallCount(Vector2Int c)
        {
            int w = 0;
            for (int d = 0; d < 4; d++) if (HasWall(c, (Cardinal)d)) w++;
            return w;
        }

        /// <summary>
        /// Removes dead ends: each dead-end cell (one way in), with chance <paramref name="share"/>,
        /// gets a second opening into a neighbour, preferring one that's a dead end too (so one
        /// opening fixes two). Loops replace back-tracking; the maze stays a maze.
        /// </summary>
        public void Braid(System.Random rng, float share)
        {
            var cells = new List<Vector2Int>();
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                if (IsActive(new Vector2Int(x, y))) cells.Add(new Vector2Int(x, y));
            for (int i = cells.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (cells[i], cells[j]) = (cells[j], cells[i]); }

            var options = new List<Cardinal>(4);
            foreach (var c in cells)
            {
                if (WallCount(c) < 3 || rng.NextDouble() >= share) continue; // not (or no longer) a dead end
                options.Clear();
                bool deadNeighbour = false;
                for (int d = 0; d < 4; d++)
                {
                    var dir = (Cardinal)d;
                    var n = c + dir.Step();
                    if (!HasWall(c, dir) || !IsActive(n)) continue;
                    bool dead = WallCount(n) >= 3;
                    if (dead && !deadNeighbour) { options.Clear(); deadNeighbour = true; }
                    if (dead == deadNeighbour) options.Add(dir);
                }
                if (options.Count > 0) Open(c, options[rng.Next(options.Count)]);
            }
        }

        /// <summary>No inner walls at all (an open arena); the shape's outline stays.</summary>
        public void OpenAll()
        {
            for (int i = 0; i < wallNorth.Length; i++) { wallNorth[i] = false; wallEast[i] = false; }
            // (Edges along the grid's outer border never count as open: HasWall treats outside cells as walled off.)
        }

        /// <summary>Opens a share of the remaining inner walls at random (more loops, shorter detours).</summary>
        public void OpenRandom(System.Random rng, float share)
        {
            var walls = new List<(Vector2Int c, Cardinal d)>();
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var c = new Vector2Int(x, y);
                if (!IsActive(c)) continue;
                if (IsActive(c + Cardinal.North.Step()) && HasWall(c, Cardinal.North)) walls.Add((c, Cardinal.North));
                if (IsActive(c + Cardinal.East.Step()) && HasWall(c, Cardinal.East)) walls.Add((c, Cardinal.East));
            }
            int count = Mathf.RoundToInt(walls.Count * share);
            for (int k = 0; k < count && walls.Count > 0; k++)
            {
                int i = rng.Next(walls.Count);
                Open(walls[i].c, walls[i].d);
                walls[i] = walls[walls.Count - 1];
                walls.RemoveAt(walls.Count - 1);
            }
        }

        public MazeLayout Clone() => new MazeLayout
        {
            size = size,
            cellSize = cellSize,
            wallNorth = (bool[])wallNorth.Clone(),
            wallEast = (bool[])wallEast.Clone(),
            holes = holes != null ? (bool[])holes.Clone() : null,
            active = active != null ? (bool[])active.Clone() : null,
        };

        /// <summary>The maze cell farthest (by walking) from a starting cell.</summary>
        public Vector2Int Farthest(Vector2Int from)
        {
            var dist = new int[size * size];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);
            dist[Index(from.x, from.y)] = 0;
            var best = from;
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                int dc = dist[Index(c.x, c.y)];
                if (dc > dist[Index(best.x, best.y)]) best = c;
                for (int d = 0; d < 4; d++)
                {
                    var dir = (Cardinal)d;
                    if (!CanMove(c, dir)) continue;
                    var n = c + dir.Step();
                    if (dist[Index(n.x, n.y)] >= 0) continue;
                    dist[Index(n.x, n.y)] = dc + 1;
                    queue.Enqueue(n);
                }
            }
            return best;
        }

        /// <summary>Shortest route between two cells (breadth-first), or null if walled off.</summary>
        public List<Vector2Int> FindPath(Vector2Int from, Vector2Int to)
        {
            var prev = new int[size * size];
            for (int i = 0; i < prev.Length; i++) prev[i] = -2;
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(from);
            prev[Index(from.x, from.y)] = -1;

            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                if (c == to)
                {
                    var path = new List<Vector2Int>();
                    for (int i = Index(c.x, c.y); i != -1; i = prev[i]) path.Add(new Vector2Int(i % size, i / size));
                    path.Reverse();
                    return path;
                }

                for (int d = 0; d < 4; d++)
                {
                    var dir = (Cardinal)d;
                    if (!CanMove(c, dir)) continue;
                    var n = c + dir.Step();
                    int ni = Index(n.x, n.y);
                    if (prev[ni] != -2) continue;
                    prev[ni] = Index(c.x, c.y);
                    queue.Enqueue(n);
                }
            }
            return null;
        }

        /// <summary>
        /// Builds a fully connected maze (recursive backtracker), then knocks out a few
        /// extra walls so there is more than one route. Same seed = same maze.
        /// Optional: a shape <paramref name="mask"/> (cells inside the outline; must be connected),
        /// and a number of <paramref name="rooms"/>: small open areas with no walls inside.
        /// </summary>
        public static MazeLayout Generate(int size, float cellSize, int seed, int extraOpenings, bool[] mask = null, int rooms = 0) =>
            Generate(size, cellSize, seed, extraOpenings, mask, rooms, MazeStyle.Winding);

        /// <summary>
        /// Like <see cref="Generate(int,float,int,int,bool[],int)"/>, in a <paramref name="style"/>, so each
        /// dimension of a puzzle can feel like a different maze: Winding (long twisting corridors), Branchy
        /// (short side passages everywhere), Halls (long straight runs), Loops (few dead ends, circuits)
        /// or Rooms (open areas joined by corridors). Winding is the classic maze, unchanged.
        /// </summary>
        public static MazeLayout Generate(int size, float cellSize, int seed, int extraOpenings, bool[] mask, int rooms, MazeStyle style)
        {
            if (style != MazeStyle.Winding) return GenerateStyled(size, cellSize, seed, extraOpenings, mask, rooms, style);
            var m = new MazeLayout
            {
                size = size,
                cellSize = cellSize,
                wallNorth = new bool[size * size],
                wallEast = new bool[size * size],
                active = mask != null ? (bool[])mask.Clone() : null,
            };
            for (int i = 0; i < size * size; i++)
            {
                m.wallNorth[i] = true;
                m.wallEast[i] = true;
            }

            var rng = new System.Random(seed);
            var visited = new bool[size * size];
            var stack = new Stack<Vector2Int>();
            var start = new Vector2Int(rng.Next(size), rng.Next(size));
            for (int guard = 0; !m.IsActive(start) && guard < 10000; guard++) start = new Vector2Int(rng.Next(size), rng.Next(size));
            visited[m.Index(start.x, start.y)] = true;
            stack.Push(start);

            var options = new List<Cardinal>(4);
            while (stack.Count > 0)
            {
                var cur = stack.Peek();
                options.Clear();
                for (int d = 0; d < 4; d++)
                {
                    var n = cur + ((Cardinal)d).Step();
                    if (m.IsActive(n) && !visited[m.Index(n.x, n.y)]) options.Add((Cardinal)d);
                }

                if (options.Count == 0)
                {
                    stack.Pop();
                    continue;
                }

                var dir = options[rng.Next(options.Count)];
                m.Open(cur, dir);
                var next = cur + dir.Step();
                visited[m.Index(next.x, next.y)] = true;
                stack.Push(next);
            }

            for (int guard = 0; extraOpenings > 0 && guard < 1000; guard++)
            {
                var c = new Vector2Int(rng.Next(size), rng.Next(size));
                var d = (Cardinal)rng.Next(4);
                if (!m.IsActive(c) || !m.IsActive(c + d.Step()) || !m.HasWall(c, d)) continue;
                m.Open(c, d);
                extraOpenings--;
            }

            m.CarveRooms(rng, rooms);
            return m;
        }

        /// <summary>
        /// A growing-tree maze: cells join one at a time from a list. Branchy picks from anywhere in the
        /// list (many short side passages); Halls takes the newest and keeps going straight when it can
        /// (long runs). Loops and Rooms start as Winding mazes, then braid or open up rooms.
        /// </summary>
        static MazeLayout GenerateStyled(int size, float cellSize, int seed, int extraOpenings, bool[] mask, int rooms, MazeStyle style)
        {
            if (style == MazeStyle.Loops || style == MazeStyle.Rooms)
            {
                var b = Generate(size, cellSize, seed, extraOpenings, mask, style == MazeStyle.Rooms ? rooms + RoomsStyleExtra(size) : rooms, MazeStyle.Winding);
                if (style == MazeStyle.Loops) b.Braid(new System.Random(unchecked(seed * 7 + 3)), 0.45f);
                return b;
            }

            var m = new MazeLayout
            {
                size = size,
                cellSize = cellSize,
                wallNorth = new bool[size * size],
                wallEast = new bool[size * size],
                active = mask != null ? (bool[])mask.Clone() : null,
            };
            for (int i = 0; i < size * size; i++) { m.wallNorth[i] = true; m.wallEast[i] = true; }

            var rng = new System.Random(seed);
            var visited = new bool[size * size];
            var list = new List<Vector2Int>();
            var lastDir = new Dictionary<int, Cardinal>();
            var start = new Vector2Int(rng.Next(size), rng.Next(size));
            for (int guard = 0; !m.IsActive(start) && guard < 10000; guard++) start = new Vector2Int(rng.Next(size), rng.Next(size));
            visited[m.Index(start.x, start.y)] = true;
            list.Add(start);

            var options = new List<Cardinal>(4);
            while (list.Count > 0)
            {
                int li = style == MazeStyle.Branchy ? rng.Next(list.Count) : list.Count - 1;
                var cur = list[li];
                options.Clear();
                for (int d = 0; d < 4; d++)
                {
                    var n = cur + ((Cardinal)d).Step();
                    if (m.IsActive(n) && !visited[m.Index(n.x, n.y)]) options.Add((Cardinal)d);
                }
                if (options.Count == 0) { list[li] = list[list.Count - 1]; list.RemoveAt(list.Count - 1); continue; }

                var dir = options[rng.Next(options.Count)];
                // Halls: carry on in the same direction most of the time.
                if (style == MazeStyle.Halls && lastDir.TryGetValue(m.Index(cur.x, cur.y), out var keep) && options.Contains(keep) && rng.NextDouble() < 0.8)
                    dir = keep;
                m.Open(cur, dir);
                var next = cur + dir.Step();
                visited[m.Index(next.x, next.y)] = true;
                lastDir[m.Index(next.x, next.y)] = dir;
                list.Add(next);
            }

            for (int guard = 0; extraOpenings > 0 && guard < 1000; guard++)
            {
                var c = new Vector2Int(rng.Next(size), rng.Next(size));
                var d = (Cardinal)rng.Next(4);
                if (!m.IsActive(c) || !m.IsActive(c + d.Step()) || !m.HasWall(c, d)) continue;
                m.Open(c, d);
                extraOpenings--;
            }
            m.CarveRooms(rng, rooms);
            return m;
        }

        /// <summary>Extra rooms a Rooms-style dimension gets (more on bigger mazes).</summary>
        static int RoomsStyleExtra(int size) => size <= 13 ? 3 : size <= 17 ? 4 : size <= 21 ? 6 : 8;

        /// <summary>Rooms: knock out every wall inside a few small rectangles that lie fully inside the shape.</summary>
        void CarveRooms(System.Random rng, int rooms)
        {
            var m = this;
            int maxSide = size >= 17 ? 4 : 3;
            for (int r = 0; r < rooms; r++)
            {
                for (int attempt = 0; attempt < 60; attempt++)
                {
                    int w = 2 + rng.Next(maxSide - 1), h = 2 + rng.Next(maxSide - 1);
                    int x0 = rng.Next(size - w + 1), y0 = rng.Next(size - h + 1);
                    bool fits = true;
                    for (int y = y0; y < y0 + h && fits; y++)
                        for (int x = x0; x < x0 + w && fits; x++)
                            if (!m.IsActive(new Vector2Int(x, y))) fits = false;
                    if (!fits) continue;
                    for (int y = y0; y < y0 + h; y++)
                        for (int x = x0; x < x0 + w; x++)
                        {
                            if (x < x0 + w - 1) m.Open(new Vector2Int(x, y), Cardinal.East);
                            if (y < y0 + h - 1) m.Open(new Vector2Int(x, y), Cardinal.North);
                        }
                    break;
                }
            }
        }
    }

    /// <summary>How a dimension's maze is built (see <see cref="MazeLayout.Generate(int,float,int,int,bool[],int,MazeStyle)"/>).</summary>
    public enum MazeStyle { Winding, Branchy, Halls, Loops, Rooms }
}
