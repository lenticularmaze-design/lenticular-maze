using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Collapse (Multiplayer Arcade): a race to the goal through 9 dimensions while they fall away.
    /// - Always 9 dimensions, Normal, Hard or Expert, Medium or Large, any shape, Normal rules.
    /// - 15 s after GO, and every 15 s after that, one dimension collapses: it's gone from then on
    ///   (you can't shift into it). Its map flashes red for the 5 seconds before.
    /// - Anyone standing in it when it goes, or left with no way to the goal through the dimensions
    ///   that remain, drops back to the start.
    /// - The order is worked out from the seed (so every computer agrees), and only ever takes a
    ///   dimension whose loss still leaves a way from the start to the goal; collapsing stops when
    ///   none can go.
    /// - Placings are by finish time plus three times the difficulty's penalty for each shift over the fewest
    ///   possible, as in a normal race (user's rule: no brute-forcing through). Once someone finishes, the rest have 90 s;
    ///   12 minutes at most.
    /// - Nothing is recorded (leaderboards, ratings, records, race stats). First place against 3 or
    ///   more real players, outside a private lobby, earns the title Last Foothold.
    /// The host runs any bots live (they have to react to the collapses) and sends where they are.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float CollapseFirstAt = 15f, CollapseEvery = 15f, CollapseWarning = 5f;   // (user's rule 2026-11-18: was 20 s)
        /// <summary>Collapse charges three times the difficulty's penalty for each extra shift (user's rule 2026-11-18).</summary>
        public const float CollapsePenaltyScale = 3f;
        public const float CollapseFinishWindow = 90f, CollapseMaxTime = 720f;
        /// <summary>Real players (you included) needed in a Collapse game for its winner to earn Last Foothold.</summary>
        public const int LastFootholdPlayers = 3;

        const string CollapseKey = "col"; // lobby: "<round>|<bot id>:<time>:<1 finished / 2 out>:<shifts>,..."

        readonly List<int> _collapseOrder = new List<int>();
        int _collapsedCount, _collapsedMask;
        string _colPublished = "";

        /// <summary>Is this dimension gone (in the Collapse game being played)?</summary>
        public static bool DimensionCollapsed(int d) =>
            Instance != null && Instance.State == SessionState.Racing && (Instance.Settings.IsCollapse || Instance.Settings.IsTrails) && (Instance._collapsedMask & (1 << d)) != 0;

        /// <summary>In a Multiplayer Arcade game (racing or on its results).</summary>
        public static bool InArcade => InMatch && Instance.Settings.IsArcade;

        /// <summary>For the maps: 0 fine, 1 about to collapse (flashing), 2 collapsed.</summary>
        public static int CollapseStateOfDim(int d)
        {
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !(s.Settings.IsCollapse || s.Settings.IsTrails)) return 0;
            if ((s._collapsedMask & (1 << d)) != 0) return 2;
            return s.NextCollapseDim == d && s.NextCollapseIn <= CollapseWarning ? 1 : 0;
        }

        /// <summary>The next dimension to go (-1 when no more will).</summary>
        public int NextCollapseDim => _collapsedCount < _collapseOrder.Count ? _collapseOrder[_collapsedCount] : -1;

        /// <summary>Seconds until the next collapse (-1 when no more will).</summary>
        public float NextCollapseIn => NextCollapseDim < 0 ? -1f : CollapseTime(_collapsedCount) - RaceTime;

        public int DimensionsLeft => Mathf.Max(1, _world.universes.ActiveCount) - _collapsedCount;

        /// <summary>When the k-th collapse happens (Collapse: from 0:20; Trails: from 3:00), every 20 s.</summary>
        float CollapseTime(int k) => Settings.IsTrails ? TrailsCollapseFrom + k * TrailsCollapseEvery : CollapseFirstAt + k * CollapseEvery;

        /// <summary>Seconds left to finish once someone has (or the 12 minute cap), -1 before.</summary>
        public float CollapseFinishLeft
        {
            get
            {
                float first = FirstFinishTime();
                if (first == float.MaxValue && RaceTime < CollapseMaxTime - 60f) return -1f;
                return Mathf.Max(0f, CollapseDeadline() - RaceTime);
            }
        }

        float FirstFinishTime()
        {
            float first = float.MaxValue;
            foreach (var p in Players) if (p.finished) first = Mathf.Min(first, p.time);
            return first;
        }

        float CollapseDeadline()
        {
            float first = FirstFinishTime();
            return first == float.MaxValue ? CollapseMaxTime : Mathf.Min(first + CollapseFinishWindow, CollapseMaxTime);
        }

        // ---------------- Start ----------------

        void CollapseBegin(long seed)
        {
            _collapseOrder.Clear();
            _collapsedCount = 0;
            _collapsedMask = 0;
            _colPublished = "";
            _infBots.Clear();
            InfectedFeed.Clear();
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 613));
            BuildCollapseOrder(seed);
            var g = _world.goal;
            foreach (var p in Players)
            {
                p.cell = g.startCell;
                p.dimension = g.startUniverse;
            }
        }

        /// <summary>Which dimensions go, in order: each one only if a way from the start to the goal survives it.</summary>
        void BuildCollapseOrder(long seed)
        {
            var rng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ 0xC011));
            int dims = Mathf.Max(1, _world.universes.ActiveCount), mask = 0;
            while (_collapseOrder.Count < dims - 1)
            {
                var candidates = new List<int>();
                for (int d = 0; d < dims; d++) if ((mask & (1 << d)) == 0) candidates.Add(d);
                for (int i = candidates.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (candidates[i], candidates[j]) = (candidates[j], candidates[i]); }
                bool removed = false;
                foreach (int d in candidates)
                {
                    int m = mask | (1 << d);
                    if (!SolvableWithout(m)) continue;
                    mask = m;
                    _collapseOrder.Add(d);
                    removed = true;
                    break;
                }
                if (!removed) break;
            }
        }

        bool SolvableWithout(int mask)
        {
            int open = FirstOpenDim(mask);
            if (open < 0) return false;
            var g = _world.goal;
            return CanReachGoal(g.startCell, open, mask);
        }

        bool CanReachGoal(Vector2Int cell, int dim, int mask)
        {
            var g = _world.goal;
            if (cell == g.endCell && (mask & (1 << dim)) == 0) return true;
            return FirstMoveToward(cell, dim, g.endCell, -1, mask).moves != int.MaxValue;
        }

        int FirstOpenDim(int mask)
        {
            int dims = Mathf.Max(1, _world.universes.ActiveCount);
            int start = _world.goal.startUniverse;
            if (start < dims && (mask & (1 << start)) == 0) return start;
            for (int d = 0; d < dims; d++) if ((mask & (1 << d)) == 0) return d;
            return -1;
        }

        // ---------------- Each frame ----------------

        void CollapseUpdate()
        {
            float t = RaceTime;
            if (_started)
                while (_collapsedCount < _collapseOrder.Count && t >= CollapseTime(_collapsedCount))
                {
                    int d = _collapseOrder[_collapsedCount++];
                    _collapsedMask |= 1 << d;
                    OnCollapse(d);
                }

            var me = LocalPlayer;
            if (me != null) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; }

            bool authority = !InSteamLobby || IsHost;
            if (authority && _started) CollapseBotsUpdate();
            if (authority) PublishCollapse(); else ReadCollapse();

            // Once someone has finished, the rest have 90 s (and 12 minutes at most in all).
            if (_started)
            {
                float deadline = CollapseDeadline();
                if (t >= deadline)
                {
                    if (!_localFinished) LocalDnf(DnfTime);
                    foreach (var p in Players)
                    {
                        if (p.isLocal || p.finished || p.dnf || p.left) continue;
                        if ((p.isBot && authority) || t >= deadline + 3f) { p.dnf = true; p.dnfReason = DnfTime; }
                    }
                }
            }
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        /// <summary>A dimension has gone: say so, and drop anyone in it (or cut off from the goal) back to the start.</summary>
        void OnCollapse(int d)
        {
            var red = new Color(1f, 0.42f, 0.32f);
            InfectedFeed.Add((Loc.F($"Dimension {d + 1} collapsed!"), red, Time.unscaledTime));
            int open = FirstOpenDim(_collapsedMask);

            if (!_localFinished && _world.goal != null && !_world.goal.Solved)
            {
                int cur = _world.universes.Current;
                if (cur == d || !CanReachGoal(_world.mover.Cell, cur, _collapsedMask))
                {
                    _world.goal.DropToStart(open);
                    InfectedFeed.Add((cur == d ? Loc.T("The floor gave way! Back to the start.") : Loc.T("No way left to the goal: back to the start."), red, Time.unscaledTime));
                }
            }

            if (!InSteamLobby || IsHost)
                foreach (var p in Players)
                {
                    if (!p.isBot || p.finished || p.dnf || p.left) continue;
                    if (p.dimension != d && CanReachGoal(p.cell, p.dimension, _collapsedMask)) continue;
                    p.cell = _world.goal.startCell;
                    p.dimension = open;
                    if (_infBots.TryGetValue(p.id, out var b)) { b.moving = false; b.nextThink = Time.time + 0.8f; }
                }
        }

        /// <summary>How much longer than a race's schedule a Collapse bot gives itself (the route is a puzzle across dimensions; user: bots were too good, 2026-11-24).</summary>
        const float CollapseBotRouteSlack = 1.7f;

        /// <summary>Host: bots race to the goal through the dimensions still standing, at a human-like pace.</summary>
        void CollapseBotsUpdate()
        {
            float now = Time.time;
            var g = _world.goal;
            foreach (var p in Players)
            {
                if (!p.isBot || p.left || p.finished || p.dnf) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + 0.3f + (float)_infRng.NextDouble() * 0.8f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (p.cell == g.endCell)
                {
                    p.finished = true;
                    p.time = RaceTime;
                    p.extraShifts = ExtraShifts(p.shifts);
                    p.score = Score(p.time, p.extraShifts);   // (extra shifts cost time, as in a race)
                    p.verified = true;
                    continue;
                }
                if (now < b.nextThink) continue;

                var maze = MazeOf(p.dimension);
                float step = maze.cellSize / BaseSpeed;
                float pace = Mathf.Max(1.2f, p.botPace);
                float Pause() => Hitch(step * (pace - 1f)); // (averages out at the bot's pace)

                // Partway down a wrong passage: on down it a little further first.
                if (DetourStep(p, b, maze, now)) { b.nextThink = b.stepEnds + Pause(); continue; }
                var (shiftTo, dir, movesLeft) = FirstMoveToward(p.cell, p.dimension, g.endCell, -1, _collapsedMask);
                // Pacing (with walking, not standing): measured against the fewest moves from the start, a
                // bot ahead of its pace's schedule goes wrong down a side passage (a slower bot: further).
                if (b.totalMoves <= 0) b.totalMoves = Mathf.Max(1, movesLeft);
                float doneMoves = Mathf.Max(0, b.totalMoves - movesLeft);
                // (The schedule is looser than a race's: a player has to work the route out across the
                // dimensions, which the bot's shortest way already knows.)
                bool ahead = RaceTime < CollapseBotRouteSlack * pace * doneMoves * step / Mathf.Max(1f, Speedrun.MaxSpeed * 0.85f) * 0.95f;
                if (shiftTo >= 0)
                {
                    // A player reads the maps before shifting, and can't see the whole route: now and then
                    // they shift somewhere that turns out to be wrong, look about, and shift again. Each of
                    // those extra shifts costs the bot in the placings, as it does a player.
                    int to = shiftTo;
                    double wrong = Mathf.Clamp(0.2f + 0.1f * (pace - 1.5f), 0.15f, 0.4f) + (ahead ? 0.2 : 0.0);
                    bool wentWrong = false;
                    if (!b.wrongShift && _infRng.NextDouble() < wrong) // (never two wrong in a row: it learns from the last)
                    {
                        var dims = new List<int>();
                        for (int d = 0; d < _world.universes.ActiveCount; d++)
                            if (d != p.dimension && d != shiftTo && (_collapsedMask & (1 << d)) == 0) dims.Add(d);
                        if (dims.Count > 0) { to = dims[_infRng.Next(dims.Count)]; b.detour = 1 + DetourLength(pace) + _infRng.Next(3); wentWrong = true; }
                    }
                    b.wrongShift = wentWrong;
                    p.dimension = to;
                    p.shifts++;
                    b.nextThink = now + 0.4f + 0.8f * (float)_infRng.NextDouble() + Pause();
                }
                else if (dir.HasValue)
                {
                    var go = dir.Value;
                    if (_infRng.NextDouble() < (ahead ? 0.6 : WrongTurnFor(pace, 0.08)))
                    {
                        // Now and then a wrong turn (a slower bot: more often, and further down it).
                        var others = new List<Cardinal>();
                        foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                            if (d != go && maze.CanMove(p.cell, d) && maze.IsActive(p.cell + d.Step())) others.Add(d);
                        if (others.Count > 0) { go = others[_infRng.Next(others.Count)]; b.detour = DetourLength(pace); }
                    }
                    Step(p, b, maze, go, now);
                    b.nextThink = b.stepEnds + Pause();
                }
                else
                {
                    // Cut off (shouldn't happen: collapses always leave a way): back to the start.
                    p.cell = g.startCell;
                    p.dimension = FirstOpenDim(_collapsedMask);
                    b.nextThink = now + 0.8f;
                }
            }
        }

        // ---------------- Bots' results in lobby data ----------------

        void PublishCollapse()
        {
            if (!InSteamLobby) return;
            var sb = new System.Text.StringBuilder().Append(_round).Append('|');
            bool first = true;
            foreach (var p in Players)
            {
                if (!p.isBot || (!p.finished && !p.dnf)) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(p.time.ToString("R", CultureInfo.InvariantCulture)).Append(':').Append(p.finished ? '1' : '2').Append(':').Append(p.shifts);
            }
            string s = sb.ToString();
            if (s == _colPublished) return;
            _colPublished = s;
            SetData(CollapseKey, s);
        }

        void ReadCollapse()
        {
            var f = Data(CollapseKey).Split('|');
            if (f.Length < 2 || f[0] != _round.ToString()) return;
            foreach (var part in f[1].Split(','))
            {
                var q = part.Split(':');
                if (q.Length < 3 || !ulong.TryParse(q[0], out ulong id)) continue;
                var p = Players.Find(x => x.isBot && x.id == id);
                if (p == null || p.finished || p.dnf) continue;
                if (q[2] == "1")
                {
                    float.TryParse(q[1], NumberStyles.Float, CultureInfo.InvariantCulture, out p.time);
                    if (q.Length > 3) int.TryParse(q[3], out p.shifts);
                    p.extraShifts = ExtraShifts(p.shifts);
                    p.score = Score(p.time, p.extraShifts);
                    p.finished = true;
                    p.verified = true;
                }
                else { p.dnf = true; p.dnfReason = DnfTime; }
            }
        }

        // ---------------- The end ----------------

        /// <summary>Last Foothold: you finished first, against 3 or more real players, not in a private lobby.</summary>
        void CollapseResults()
        {
            var me = LocalPlayer;
            if (me == null || !me.finished || IsPrivate) return;
            int humans = 0;
            foreach (var p in Players) if (!p.isBot && !p.isTest) humans++;
            if (humans < LastFootholdPlayers) return;
            foreach (var p in Players) if (!p.isLocal && p.finished && p.time < me.time) return;
            PlayerStats.RecordCollapseWin();
        }

        void CollapseCleanup()
        {
            _collapsedMask = 0;
            _collapsedCount = 0;
            _collapseOrder.Clear();
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a Collapse game with bots and no network (you plus <paramref name="bots"/> bots).</summary>
        public void TestCollapse(int bots, int botSeed = 5151)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.CollapsePool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }

        /// <summary>Test only: the collapse order worked out for this game.</summary>
        public string TestCollapseOrder() => string.Join(",", _collapseOrder.ConvertAll(d => (d + 1).ToString()));
    }
}
