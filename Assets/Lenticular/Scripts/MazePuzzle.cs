using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Builds one maze per universe, each its own maze in its own style (winding, branchy, long
    /// halls, loops, rooms), so that the goal can only be reached by jumping between universes
    /// and every universe feels different.
    ///
    /// How: generate dimension 0's maze and its route from start to goal. Split that route into
    /// stretches and give each stretch an "owner" universe (consecutive owners always differ,
    /// the first is the starting universe); each stretch is carved into its owner's maze and
    /// blocked in every other universe. A few random walls away from the route add variety. Each
    /// universe is checked: if it can still reach the goal on its own, more blocking walls go in
    /// until it can't. Then the best solution is hardened until it needs the difficulty's shifts.
    /// The planned route stays open, so the puzzle is always solvable by switching. A maze is
    /// preferred when a second route (shifting in other places) is within a shift of the best.
    /// </summary>
    public static class MazePuzzle
    {
        /// <summary>
        /// The maze generator's version. Raise it whenever a seed would build a different puzzle maze:
        /// records, ghosts, challenge bests and the shared records board from older mazes are retired.
        /// (1: every dimension a copy of one maze; 2: every dimension its own maze in its own style.)
        /// </summary>
        public const int Generation = 2;

        public class Result
        {
            public MazeLayout[] layouts;
            public Vector2Int start, end;
            public int pathEdges;        // length of the base solution path
            public int[] segmentOwners;  // which universe owns each stretch of that path
            public int minShifts;        // fewest universe switches any solution needs
            public int seedUsed;
            public int otherRouteShifts = -1; // fewest shifts of a route that shifts in other places (-1 none)
            /// <summary>Is there a second way through, within <see cref="OtherRouteSlack"/> shifts of the best?</summary>
            public bool HasChoice => otherRouteShifts >= 0 && otherRouteShifts <= minShifts + OtherRouteSlack;
        }

        /// <summary>
        /// Tries seeds until the puzzle needs at least <paramref name="minShiftsWanted"/> switches;
        /// otherwise returns the hardest one found.
        /// </summary>
        public static Result Generate(int size, float cellSize, int seed, int universeCount, int segments,
            int extraOpenings, int variations, int minShiftsWanted, int attempts = 40, float holeFraction = 0f,
            bool[] shapeMask = null, int rooms = 0, bool separateMazes = false, float arcadeOpenness = 1f,
            int arcadeAreas = ArcadeAreas, int arcadeMinShifts = 0, int arcadeCellsPerArea = 0)
        {
            MinShiftsTarget = minShiftsWanted;
            if (separateMazes)
            {
                // Arcade: open mazes to roam, not a puzzle (see TryGenerateArcade). Collapse asks for a
                // goal that needs shifting (arcadeMinShifts): the hardest found if none reaches it.
                Result bestArcade = null;
                for (int a = 0; a < attempts; a++)
                {
                    var r = TryGenerateArcade(size, cellSize, seed + a * 7919, universeCount, arcadeOpenness, holeFraction, shapeMask, arcadeAreas, hardestGoal: arcadeMinShifts > 0, cellsPerArea: arcadeCellsPerArea);
                    if (r == null) continue;
                    if (bestArcade == null || r.minShifts > bestArcade.minShifts) bestArcade = r;
                    if (r.minShifts >= arcadeMinShifts) return r;
                }
                return bestArcade;
            }
            // Puzzle: the first maze that needs enough shifts AND has a second way through; otherwise
            // the best found (enough shifts first, then a choice, then the most shifts).
            Result best = null;
            int Rank(Result r) => (r.minShifts >= minShiftsWanted ? 2000 : 0) + (r.HasChoice ? 1000 : 0) + r.minShifts;
            for (int a = 0; a < attempts; a++)
            {
                var r = TryGenerate(size, cellSize, seed + a * 7919, universeCount, segments, extraOpenings, variations, holeFraction, shapeMask, rooms);
                if (r == null) continue;
                if (best == null || Rank(r) > Rank(best)) best = r;
                if (r.minShifts >= minShiftsWanted && r.HasChoice) return r;
                // (Some mazes are too small for a second route at their shifts, e.g. Small Master:
                // after a few tries, settle for the best maze that needs enough shifts.)
                if (a + 1 >= ChoiceTries && best.minShifts >= minShiftsWanted) return best;
            }
            return best;
        }

        static Result TryGenerate(int size, float cellSize, int seed, int universeCount, int segments,
            int extraOpenings, int variations, float holeFraction, bool[] shapeMask, int rooms)
        {
            var rng = new System.Random(seed);
            // Every dimension is its own maze, in its own style (see DimensionStyles), so each one
            // looks and plays differently. Dimension 0's maze carries the planned route.
            var styles = DimensionStyles(seed, universeCount);
            var baseMaze = MazeLayout.Generate(size, cellSize, seed, extraOpenings, shapeMask, rooms, styles[0]);
            var start = new Vector2Int(0, 0);
            var end = new Vector2Int(size - 1, size - 1);
            if (baseMaze.IsShaped)
            {
                // Start at the shape's south-west-most cell; the goal is the cell farthest away on foot.
                int bestScore = int.MaxValue;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!baseMaze.IsActive(c)) continue;
                    int score = (x + y) * size + y;
                    if (score < bestScore) { bestScore = score; start = c; }
                }
                end = baseMaze.Farthest(start);
            }
            var path = baseMaze.FindPath(start, end);
            if (path == null) return null;

            int edges = path.Count - 1;
            int segs = Mathf.Clamp(segments, 2, Mathf.Max(2, edges / 3));

            // Owners of each stretch: first is universe 0 (where the player starts), no repeats in a row.
            var owners = new int[segs];
            for (int s = 1; s < segs; s++)
            {
                do owners[s] = rng.Next(universeCount);
                while (owners[s] == owners[s - 1]);
            }

            var layouts = new MazeLayout[universeCount];
            for (int u = 0; u < universeCount; u++)
                layouts[u] = u > 0
                    ? MazeLayout.Generate(size, cellSize, unchecked(seed * 31 + u * 104729), extraOpenings, shapeMask, rooms, styles[u])
                    : baseMaze.Clone();

            var segEdges = new List<int>[segs];
            for (int s = 0; s < segs; s++) segEdges[s] = new List<int>();
            var ownerOfEdge = new Dictionary<long, int>();
            for (int e = 0; e < edges; e++)
            {
                int s = e * segs / edges;
                segEdges[s].Add(e);
                ownerOfEdge[Key(size, path[e], path[e + 1])] = owners[s];
            }

            // Carve each stretch of the planned route into the maze of the dimension that owns it,
            // so the puzzle stays solvable by switching.
            for (int s = 0; s < segs; s++)
                    foreach (int e in segEdges[s]) Open(layouts[owners[s]], path[e], path[e + 1]);

            // Each stretch is blocked in every universe except its owner.
            for (int s = 0; s < segs; s++)
            {
                for (int u = 0; u < universeCount; u++)
                {
                    if (u == owners[s]) continue;
                    int e = segEdges[s][rng.Next(segEdges[s].Count)];
                    Close(layouts[u], path[e], path[e + 1]);
                }
            }

            // Variety: a few extra walls per universe, never on the solution path. (Only adding
            // walls: removing them would open shortcuts around the blocked stretches.)
            for (int u = 0; u < universeCount; u++)
            {
                for (int k = 0; k < variations; k++)
                {
                    var c = new Vector2Int(rng.Next(size), rng.Next(size));
                    var d = (Cardinal)rng.Next(4);
                    var n = c + d.Step();
                    if (!layouts[u].IsActive(c) || !layouts[u].IsActive(n) || ownerOfEdge.ContainsKey(Key(size, c, n))) continue;
                    layouts[u].SetWall(c, d, true);
                }
            }

            // No universe may reach the goal on its own.
            for (int u = 0; u < universeCount; u++)
            {
                for (int guard = 0; guard < 500; guard++)
                {
                    var p = layouts[u].FindPath(start, end);
                    if (p == null) break;

                    var candidates = new List<int>();
                    for (int i = 0; i < p.Count - 1; i++)
                    {
                        // Never block a stretch in the universe that owns it.
                        if (ownerOfEdge.TryGetValue(Key(size, p[i], p[i + 1]), out int o) && o == u) continue;
                        candidates.Add(i);
                    }
                    if (candidates.Count == 0) return null;
                    int pick = candidates[rng.Next(candidates.Count)];
                    Close(layouts[u], p[pick], p[pick + 1]);
                }
                if (layouts[u].FindPath(start, end) != null) return null;
            }

            // Harden: while the best route needs too few jumps, block one of its walking steps in
            // the universe it was walked in (never a stretch in its own owner, so the base path
            // stays open across universes and the puzzle stays solvable).
            var route = new List<(int u, Vector2Int c)>();
            int shifts = SolveRoute(layouts, start, end, 0, route);
            for (int iter = 0; iter < 400 && shifts >= 0 && shifts < MinShiftsTarget; iter++)
            {
                var candidates = new List<int>();
                for (int i = 0; i < route.Count - 1; i++)
                {
                    if (route[i].u != route[i + 1].u || route[i].c == route[i + 1].c) continue; // a jump, not a step
                    if (ownerOfEdge.TryGetValue(Key(size, route[i].c, route[i + 1].c), out int o) && o == route[i].u) continue;
                    candidates.Add(i);
                }
                if (candidates.Count == 0) break;

                // Separate mazes have many more cross-dimension routes to close: block a few
                // steps per pass (still never an owned stretch) so building stays quick.
                int blocks = Mathf.Max(1, candidates.Count / 6);
                for (int b = 0; b < blocks && candidates.Count > 0; b++)
                {
                    int ci = rng.Next(candidates.Count);
                    int pick = candidates[ci];
                    candidates.RemoveAt(ci);
                    Close(layouts[route[pick].u], route[pick].c, route[pick + 1].c);
                }
                route.Clear();
                shifts = SolveRoute(layouts, start, end, 0, route);
            }
            if (shifts < 0) return null;

            // Master: holes in the floor of some universes. Never on the best route's
            // (universe, cell) steps, the start or the goal, so the puzzle stays solvable.
            if (holeFraction > 0f)
            {
                route.Clear();
                SolveRoute(layouts, start, end, 0, route);
                int cells = size * size;
                var protectedStates = new HashSet<int>();
                foreach (var (u, c) in route) protectedStates.Add(u * cells + c.y * size + c.x);

                int perUniverse = Mathf.RoundToInt(cells * holeFraction);
                for (int u = 0; u < universeCount; u++)
                {
                    int placed = 0;
                    for (int guard = 0; placed < perUniverse && guard < cells * 6; guard++)
                    {
                        var c = new Vector2Int(rng.Next(size), rng.Next(size));
                        if (c == start || c == end || !layouts[u].IsActive(c) || layouts[u].IsHole(c)) continue;
                        if (protectedStates.Contains(u * cells + c.y * size + c.x)) continue;
                        layouts[u].SetHole(c, true);
                        placed++;
                    }
                }

                shifts = SolveRoute(layouts, start, end, 0, null);
                if (shifts < 0) return null; // can't happen (route kept clear), but stay safe
            }

            return new Result
            {
                layouts = layouts,
                start = start,
                end = end,
                pathEdges = edges,
                segmentOwners = owners,
                minShifts = shifts,
                seedUsed = seed,
                otherRouteShifts = OtherRouteShifts(layouts, start, end),
            };
        }

        /// <summary>
        /// The five maze styles dealt out to the dimensions, shuffled by the seed: no two dimensions
        /// share a style until every style is used (6+ dimensions repeat some, in different mazes).
        /// </summary>
        public static MazeStyle[] DimensionStyles(int seed, int count)
        {
            var all = (MazeStyle[])System.Enum.GetValues(typeof(MazeStyle));
            var rng = new System.Random(unchecked(seed * 17 + 11));
            var styles = new MazeStyle[count];
            var deck = new List<MazeStyle>();
            for (int u = 0; u < count; u++)
            {
                if (deck.Count == 0)
                {
                    deck.AddRange(all);
                    for (int i = deck.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (deck[i], deck[j]) = (deck[j], deck[i]); }
                }
                styles[u] = deck[deck.Count - 1];
                deck.RemoveAt(deck.Count - 1);
            }
            return styles;
        }

        /// <summary>
        /// Is there more than one way through? Fewest shifts of a solution that never shifts on or next
        /// to a cell where the best solution shifts: a route that changes dimension somewhere else.
        /// -1 if there's none. A puzzle with a real choice has one within a shift of the best.
        /// </summary>
        static int OtherRouteShifts(MazeLayout[] layouts, Vector2Int start, Vector2Int end)
        {
            var route = new List<(int u, Vector2Int c)>();
            if (SolveRoute(layouts, start, end, 0, route) < 0) return -1;
            int size = layouts[0].size;
            var noShift = new bool[size * size];
            for (int i = 0; i + 1 < route.Count; i++)
            {
                if (route[i].u == route[i + 1].u) continue; // a step, not a shift
                var c = route[i].c;
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    var n = new Vector2Int(c.x + dx, c.y + dy);
                    if (layouts[0].InBounds(n)) noShift[n.y * size + n.x] = true;
                }
            }
            return SolveRoute(layouts, start, end, 0, null, noShift);
        }

        /// <summary>A puzzle offers a real choice when another route needs at most this many more shifts than the best.</summary>
        public const int OtherRouteSlack = 1;

        /// <summary>Attempts spent looking for a maze with a second route before settling for one without.</summary>
        const int ChoiceTries = 6;

        /// <summary>
        /// Arcade maps (no finish line to solve towards): every dimension is its own maze, so each one
        /// looks and plays differently, opened up (most dead ends turned into loops, extra gaps) so it
        /// moves smoothly. Each dimension is then cut into <see cref="ArcadeAreas"/> areas of about
        /// equal size, cut differently in every dimension: about a third of the map is walkable from
        /// anywhere without shifting, and a shift leads somewhere new. Everything stays reachable.
        /// <paramref name="openness"/> 0..1: 1 = most open (Normal), lower = more walls kept.
        /// </summary>
        static Result TryGenerateArcade(int size, float cellSize, int seed, int universeCount, float openness,
            float holeFraction, bool[] shapeMask, int areas = ArcadeAreas, bool hardestGoal = false, int cellsPerArea = 0)
        {
            var rng = new System.Random(seed);
            var layouts = new MazeLayout[universeCount];
            for (int u = 0; u < universeCount; u++)
            {
                var m = MazeLayout.Generate(size, cellSize, u == 0 ? seed : unchecked(seed * 31 + u * 104729), 0, shapeMask, 0);
                m.Braid(rng, Mathf.Lerp(0.55f, 0.9f, openness));         // most dead ends become loops
                m.OpenRandom(rng, Mathf.Lerp(0.04f, 0.1f, openness));    // and a few more gaps
                // Then cut it into areas: about a third of the map is walkable from anywhere without
                // shifting. Every dimension is cut differently, so a shift leads somewhere new.
                // (Collapse cuts smaller areas, sized by cells, so the goal takes real shifting to reach.)
                int cut = areas;
                if (cellsPerArea > 0) { int active = 0; for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) if (m.IsActive(new Vector2Int(x, y))) active++; cut = Mathf.Max(ArcadeAreas, active / cellsPerArea); }
                if (!SplitIntoAreas(m, rng, cut)) return null;
                layouts[u] = m;
            }

            // Start and goal (Collapse and Key Heist race to one): as in a puzzle maze.
            var start = new Vector2Int(0, 0);
            var end = new Vector2Int(size - 1, size - 1);
            if (layouts[0].IsShaped)
            {
                int bestScore = int.MaxValue;
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!layouts[0].IsActive(c)) continue;
                    int score = (x + y) * size + y;
                    if (score < bestScore) { bestScore = score; start = c; }
                }
                end = layouts[0].Farthest(start);
            }
            // Every spot in every dimension must be reachable (walking and shifting) from the start.
            if (!AllReachable(layouts, start)) return null;
            // Collapse: the goal goes where the most shifts are needed to reach it (farthest of those).
            if (hardestGoal) end = HardestGoal(layouts, start);

            var route = new List<(int u, Vector2Int c)>();
            if (SolveRoute(layouts, start, end, 0, route) < 0) return null;

            // Holes (Coin Rush): never on the start, the goal, or a best route between them.
            if (holeFraction > 0f)
            {
                int cells = size * size, perUniverse = Mathf.RoundToInt(cells * holeFraction);
                var keep = new HashSet<int>();
                foreach (var (u, c) in route) keep.Add(u * cells + c.y * size + c.x);
                for (int u = 0; u < universeCount; u++)
                {
                    int placed = 0;
                    for (int guard = 0; placed < perUniverse && guard < cells * 6; guard++)
                    {
                        var c = new Vector2Int(rng.Next(size), rng.Next(size));
                        if (!layouts[u].IsActive(c) || layouts[u].IsHole(c) || keep.Contains(u * cells + c.y * size + c.x) || c == start || c == end) continue;
                        layouts[u].SetHole(c, true);
                        placed++;
                    }
                }
            }

            int shifts = SolveRoute(layouts, start, end, 0, null);
            if (shifts < 0) return null;
            return new Result
            {
                layouts = layouts,
                start = start,
                end = end,
                pathEdges = route.Count - 1,
                segmentOwners = new int[0],
                minShifts = shifts,
                seedUsed = seed,
            };
        }

        /// <summary>Areas each arcade dimension is cut into: 3 equal areas = a third walkable without shifting.</summary>
        const int ArcadeAreas = 3;

        /// <summary>
        /// Cuts a connected maze into <paramref name="areas"/> areas of about equal size: they grow from
        /// spread-out seeds along open passages, smallest first, then every passage between two
        /// areas is walled. Each area stays connected inside. False if it couldn't be done evenly.
        /// </summary>
        static bool SplitIntoAreas(MazeLayout m, System.Random rng, int areas)
        {
            int size = m.size;
            var cells = new List<Vector2Int>();
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                if (m.IsActive(new Vector2Int(x, y))) cells.Add(new Vector2Int(x, y));
            if (cells.Count < areas * 4) return true; // too small to cut

            for (int attempt = 0; attempt < 12; attempt++)
            {
                // Seeds: the first at random, each next one the farthest of a few random picks.
                var seeds = new List<Vector2Int> { cells[rng.Next(cells.Count)] };
                while (seeds.Count < areas)
                {
                    Vector2Int best = cells[0];
                    int bestGap = -1;
                    for (int k = 0; k < 12; k++)
                    {
                        var c = cells[rng.Next(cells.Count)];
                        int gap = int.MaxValue;
                        foreach (var s in seeds) gap = Mathf.Min(gap, Mathf.Abs(c.x - s.x) + Mathf.Abs(c.y - s.y));
                        if (gap > bestGap) { bestGap = gap; best = c; }
                    }
                    seeds.Add(best);
                }

                var area = new int[size * size];
                for (int i = 0; i < area.Length; i++) area[i] = -1;
                var frontier = new List<Vector2Int>[areas];
                var count = new int[areas];
                for (int a = 0; a < areas; a++)
                {
                    frontier[a] = new List<Vector2Int> { seeds[a] };
                    area[seeds[a].y * size + seeds[a].x] = a;
                    count[a] = 1;
                }
                var open = new List<Vector2Int>(4);
                while (true)
                {
                    // The smallest area that can still grow takes the next cell.
                    int r = -1;
                    for (int a = 0; a < areas; a++)
                        if (frontier[a].Count > 0 && (r < 0 || count[a] < count[r])) r = a;
                    if (r < 0) break;
                    int fi = rng.Next(frontier[r].Count);
                    var c = frontier[r][fi];
                    open.Clear();
                    for (int d = 0; d < 4; d++)
                    {
                        var dir = (Cardinal)d;
                        var n = c + dir.Step();
                        if (m.CanMove(c, dir) && m.IsActive(n) && area[n.y * size + n.x] < 0) open.Add(n);
                    }
                    if (open.Count == 0) { frontier[r][fi] = frontier[r][frontier[r].Count - 1]; frontier[r].RemoveAt(frontier[r].Count - 1); continue; }
                    var next = open[rng.Next(open.Count)];
                    area[next.y * size + next.x] = r;
                    count[r]++;
                    frontier[r].Add(next);
                }

                // Even enough? (Share of spot pairs that can reach each other: 1/3 when perfectly even.)
                double pairs = 0;
                int total = 0;
                foreach (int n in count) { pairs += (double)n * n; total += n; }
                if (total != cells.Count) return false; // the maze wasn't connected
                double reach = pairs / ((double)total * total);
                if (reach > 1.0 / areas + 0.06 && attempt < 11) continue;

                foreach (var c in cells)
                    foreach (var dir in new[] { Cardinal.North, Cardinal.East })
                    {
                        var n = c + dir.Step();
                        if (m.IsActive(n) && m.CanMove(c, dir) && area[c.y * size + c.x] != area[n.y * size + n.x])
                            m.SetWall(c, dir, true);
                    }
                return true;
            }
            return false;
        }

        /// <summary>Can every spot of every dimension be reached from the start (walking and shifting, no holes yet)?</summary>
        /// <summary>
        /// The spot that needs the most shifts to reach from the start (in any dimension), and of those
        /// the farthest from the start. Never the start itself, nor a hole.
        /// </summary>
        static Vector2Int HardestGoal(MazeLayout[] layouts, Vector2Int start)
        {
            int size = layouts[0].size, cells = size * size, count = layouts.Length;
            var dist = new int[count * cells];
            for (int i = 0; i < dist.Length; i++) dist[i] = int.MaxValue;
            var deque = new LinkedList<int>();
            dist[start.y * size + start.x] = 0;
            deque.AddFirst(start.y * size + start.x);
            while (deque.Count > 0)
            {
                int id = deque.First.Value;
                deque.RemoveFirst();
                int u = id / cells, ci = id % cells, d = dist[id];
                var c = new Vector2Int(ci % size, ci / size);
                for (int k = 0; k < 4; k++)
                {
                    var dir = (Cardinal)k;
                    if (!layouts[u].CanMove(c, dir)) continue;
                    var next = c + dir.Step();
                    if (layouts[u].IsHole(next)) continue;
                    int nid = u * cells + next.y * size + next.x;
                    if (d < dist[nid]) { dist[nid] = d; deque.AddFirst(nid); }
                }
                for (int v = 0; v < count; v++)
                {
                    if (v == u || layouts[v].IsHole(c)) continue;
                    int nid = v * cells + ci;
                    if (d + 1 < dist[nid]) { dist[nid] = d + 1; deque.AddLast(nid); }
                }
            }
            var best = start;
            int bestShifts = -1, bestFar = -1;
            for (int ci = 0; ci < cells; ci++)
            {
                var c = new Vector2Int(ci % size, ci / size);
                if (c == start || !layouts[0].IsActive(c)) continue;
                int shifts = int.MaxValue;
                for (int u = 0; u < count; u++) if (!layouts[u].IsHole(c)) shifts = Mathf.Min(shifts, dist[u * cells + ci]);
                if (shifts == int.MaxValue) continue;
                int far = Mathf.Abs(c.x - start.x) + Mathf.Abs(c.y - start.y);
                if (shifts > bestShifts || (shifts == bestShifts && far > bestFar)) { best = c; bestShifts = shifts; bestFar = far; }
            }
            return best;
        }

        static bool AllReachable(MazeLayout[] layouts, Vector2Int start)
        {
            int size = layouts[0].size, cells = size * size, count = layouts.Length;
            var seen = new bool[count * cells];
            var queue = new Queue<int>();
            seen[start.y * size + start.x] = true;
            queue.Enqueue(start.y * size + start.x);
            int reached = 0;
            while (queue.Count > 0)
            {
                int id = queue.Dequeue();
                reached++;
                int u = id / cells, ci = id % cells;
                var c = new Vector2Int(ci % size, ci / size);
                for (int d = 0; d < 4; d++)
                {
                    var dir = (Cardinal)d;
                    if (!layouts[u].CanMove(c, dir)) continue;
                    var n = c + dir.Step();
                    int nid = u * cells + n.y * size + n.x;
                    if (!seen[nid]) { seen[nid] = true; queue.Enqueue(nid); }
                }
                for (int v = 0; v < count; v++)
                {
                    int nid = v * cells + ci;
                    if (!seen[nid]) { seen[nid] = true; queue.Enqueue(nid); }
                }
            }
            int active = 0;
            for (int i = 0; i < cells; i++) if (layouts[0].IsActive(new Vector2Int(i % size, i / size))) active++;
            return reached == active * count;
        }

        static int MinShiftsTarget = 4;

        /// <summary>
        /// Fewest universe switches needed to walk from start to end, beginning in startUniverse.
        /// Walking is free, switching costs 1 (0-1 breadth-first search). -1 if impossible.
        /// </summary>
        public static int MinShifts(MazeLayout[] layouts, Vector2Int start, Vector2Int end, int startUniverse) =>
            SolveRoute(layouts, start, end, startUniverse, null);

        /// <summary>
        /// Like <see cref="MinShifts"/>, and also fills <paramref name="route"/> (if given) with the
        /// sequence of (universe, cell) states of one best solution.
        /// </summary>
        public static int SolveRoute(MazeLayout[] layouts, Vector2Int start, Vector2Int end, int startUniverse,
            List<(int u, Vector2Int c)> route) => SolveRoute(layouts, start, end, startUniverse, route, null);

        /// <summary>Like the above; <paramref name="noShift"/> (if given) marks cells where shifting isn't allowed.</summary>
        static int SolveRoute(MazeLayout[] layouts, Vector2Int start, Vector2Int end, int startUniverse,
            List<(int u, Vector2Int c)> route, bool[] noShift)
        {
            int size = layouts[0].size;
            int cells = size * size;
            int count = layouts.Length;
            var dist = new int[count * cells];
            var prev = new int[count * cells];
            for (int i = 0; i < dist.Length; i++) { dist[i] = int.MaxValue; prev[i] = -1; }

            int Id(int u, Vector2Int c) => u * cells + c.y * size + c.x;
            var deque = new LinkedList<int>();
            dist[Id(startUniverse, start)] = 0;
            deque.AddFirst(Id(startUniverse, start));

            while (deque.Count > 0)
            {
                int id = deque.First.Value;
                deque.RemoveFirst();
                int u = id / cells;
                int ci = id % cells;
                var c = new Vector2Int(ci % size, ci / size);
                int d = dist[id];
                if (c == end)
                {
                    if (route != null)
                    {
                        route.Clear();
                        for (int s = id; s != -1; s = prev[s])
                            route.Add((s / cells, new Vector2Int(s % cells % size, s % cells / size)));
                        route.Reverse();
                    }
                    return d;
                }

                for (int k = 0; k < 4; k++)
                {
                    var dir = (Cardinal)k;
                    if (!layouts[u].CanMove(c, dir)) continue;
                    var next = c + dir.Step();
                    if (layouts[u].IsHole(next)) continue; // stepping onto a hole = falling
                    int nid = Id(u, next);
                    if (d < dist[nid]) { dist[nid] = d; prev[nid] = id; deque.AddFirst(nid); }
                }
                if (noShift != null && noShift[ci]) continue;
                for (int v = 0; v < count; v++)
                {
                    if (v == u || layouts[v].IsHole(c)) continue; // shifting onto a hole = falling
                    int nid = Id(v, c);
                    if (d + 1 < dist[nid]) { dist[nid] = d + 1; prev[nid] = id; deque.AddLast(nid); }
                }
            }
            return -1;
        }

        // ---------------- Locked modes: the key ----------------

        /// <summary>
        /// Where to put the key for a Locked run. It must be reachable from the start without passing
        /// through the (sealed) goal cell, and it should be a real detour: the chosen cell is far from
        /// both the start and the goal (counting steps and shifts), picked at random among the best few.
        /// Moves are reversible, so the goal is always reachable again from the key.
        /// </summary>
        public static Vector2Int PlaceKey(MazeLayout[] layouts, Vector2Int start, Vector2Int end, int seed)
        {
            int size = layouts[0].size, cells = size * size;
            var fromStart = CellDistances(layouts, new[] { (0, start) }, blocked: end);
            var ends = new List<(int, Vector2Int)>();
            for (int u = 0; u < layouts.Length; u++) if (!layouts[u].IsHole(end)) ends.Add((u, end));
            var fromEnd = CellDistances(layouts, ends.ToArray(), blocked: new Vector2Int(-1, -1));

            // Also keep it visibly away from the start and goal on the map (at least a third of the maze
            // across), when the shape allows; otherwise fall back to any reachable cell.
            int apart = Mathf.Max(2, size / 3);
            int Manhattan(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y);
            int best = -1;
            var score = new int[cells];
            for (int pass = 0; pass < 2 && best < 0; pass++)
            {
                for (int i = 0; i < cells; i++)
                {
                    var c = new Vector2Int(i % size, i / size);
                    score[i] = -1;
                    if (c == start || c == end || fromStart[i] == int.MaxValue || fromEnd[i] == int.MaxValue) continue;
                    if (pass == 0 && (Manhattan(c, end) < apart || Manhattan(c, start) < apart)) continue;
                    score[i] = Mathf.Min(fromStart[i], fromEnd[i]);
                    best = Mathf.Max(best, score[i]);
                }
            }
            if (best < 0) return start; // can't happen in a solvable maze; the key then sits on the start

            var picks = new List<int>();
            for (int i = 0; i < cells; i++) if (score[i] >= best * 0.8f) picks.Add(i);
            int pick = picks[new System.Random(seed).Next(picks.Count)];
            return new Vector2Int(pick % size, pick / size);
        }

        /// <summary>
        /// Fewest steps-plus-shifts (each counts 1) from any of the given (dimension, cell) states to
        /// every cell, in whichever dimension gets there first. Never enters the blocked cell or a hole.
        /// </summary>
        static int[] CellDistances(MazeLayout[] layouts, (int u, Vector2Int c)[] from, Vector2Int blocked)
        {
            int size = layouts[0].size, cells = size * size, count = layouts.Length;
            var dist = new int[count * cells];
            for (int i = 0; i < dist.Length; i++) dist[i] = int.MaxValue;
            var queue = new Queue<int>();
            foreach (var (u, c) in from) { int id = u * cells + c.y * size + c.x; dist[id] = 0; queue.Enqueue(id); }
            while (queue.Count > 0)
            {
                int id = queue.Dequeue(), u = id / cells, ci = id % cells;
                var c = new Vector2Int(ci % size, ci / size);
                void Visit(int v, Vector2Int n)
                {
                    if (n == blocked || layouts[v].IsHole(n)) return;
                    int nid = v * cells + n.y * size + n.x;
                    if (dist[nid] != int.MaxValue) return;
                    dist[nid] = dist[id] + 1;
                    queue.Enqueue(nid);
                }
                for (int k = 0; k < 4; k++)
                    if (layouts[u].CanMove(c, (Cardinal)k)) Visit(u, c + ((Cardinal)k).Step());
                for (int v = 0; v < count; v++) if (v != u) Visit(v, c);
            }
            var best = new int[cells];
            for (int i = 0; i < cells; i++)
            {
                best[i] = int.MaxValue;
                for (int u = 0; u < count; u++) best[i] = Mathf.Min(best[i], dist[u * cells + i]);
            }
            return best;
        }

        /// <summary>
        /// Fewest shifts to reach the end when the end is sealed until the key cell has been visited
        /// (walking is free, shifting costs 1). -1 if impossible.
        /// </summary>
        public static int MinShiftsWithKey(MazeLayout[] layouts, Vector2Int start, Vector2Int key, Vector2Int end, int startUniverse)
        {
            int size = layouts[0].size, cells = size * size, count = layouts.Length, layer = count * cells;
            var dist = new int[2 * layer];
            for (int i = 0; i < dist.Length; i++) dist[i] = int.MaxValue;
            var deque = new LinkedList<int>();
            int startPhase = start == key ? 1 : 0;
            int s0 = startPhase * layer + startUniverse * cells + start.y * size + start.x;
            dist[s0] = 0;
            deque.AddFirst(s0);
            while (deque.Count > 0)
            {
                int id = deque.First.Value;
                deque.RemoveFirst();
                int phase = id / layer, rest = id % layer, u = rest / cells, ci = rest % cells;
                var c = new Vector2Int(ci % size, ci / size);
                int d = dist[id];
                if (phase == 1 && c == end) return d;

                void Relax(int v, Vector2Int n, int cost)
                {
                    if (layouts[v].IsHole(n)) return;
                    if (phase == 0 && n == end) return;          // the field is still up
                    int p = phase == 0 && n == key ? 1 : phase;  // stepping on the key lowers it
                    int nid = p * layer + v * cells + n.y * size + n.x;
                    if (d + cost >= dist[nid]) return;
                    dist[nid] = d + cost;
                    if (cost == 0) deque.AddFirst(nid); else deque.AddLast(nid);
                }
                for (int k = 0; k < 4; k++)
                    if (layouts[u].CanMove(c, (Cardinal)k)) Relax(u, c + ((Cardinal)k).Step(), 0);
                for (int v = 0; v < count; v++) if (v != u) Relax(v, c, 1);
            }
            return -1;
        }

        static void Close(MazeLayout m, Vector2Int a, Vector2Int b) => SetEdge(m, a, b, true);
        static void Open(MazeLayout m, Vector2Int a, Vector2Int b) => SetEdge(m, a, b, false);

        static void SetEdge(MazeLayout m, Vector2Int a, Vector2Int b, bool wall)
        {
            var delta = b - a;
            var dir = delta.y > 0 ? Cardinal.North : delta.y < 0 ? Cardinal.South : delta.x > 0 ? Cardinal.East : Cardinal.West;
            m.SetWall(a, dir, wall);
        }

        static long Key(int size, Vector2Int a, Vector2Int b)
        {
            long ia = a.y * size + a.x;
            long ib = b.y * size + b.x;
            return ia < ib ? ia * 100000 + ib : ib * 100000 + ia;
        }
    }
}
