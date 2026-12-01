using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The Minotaur (Multiplayer Arcade): one player is the Minotaur, everyone else a runner trying
    /// to collect 5 threads and escape the Labyrinth. User's rules:
    /// - Always a Ring maze with the cages in the empty middle (the pen), always The Labyrinth skin
    ///   for everyone, owned or not.
    /// - Each runner has their own 5 threads, seen only by them: one at a time, shown on their map;
    ///   picking it up brings the next. With all 5, a runner escapes through a dimension's exit door.
    ///   Every dimension has a door on each outer side (north, east, south, west); in each dimension
    ///   only one opens, and it glows gold in the maze. Doors never show on the maps.
    /// - Caught runners go into a cage in the pen and drop half their threads (rounded down) where
    ///   they were caught (only they can see them, and can pick them up again).
    /// - Four levers on the pen's walls, one on each side. In each dimension only one works, glowing
    ///   gold (never on the map). A lever frees only the runner who's been caged longest, and only
    ///   after their wait is up (a countdown shows over their head): 30 s the first time they're caught,
    ///   45 s the second, 60 s from the third on. Anyone caged can be freed at any point in the round.
    /// - Every runner is a Gladiator; the Minotaur is solid to everyone (not see-through). It takes
    ///   1 s to shift (user's rule; a roar warns the dimension it's coming to).
    /// - The Action button (E) pulls levers and opens the exit door; for the Minotaur it charges
    ///   through the wall it's facing: a 1 s wind-up (pawing, head down, trembling: everyone sees it
    ///   and hears the snort), then the wall smashes and he blitzes through to the other side (user's
    ///   rule), then 8 s to recharge. Broken walls are rebuilt after 20 s (user's rule).
    /// - Sounds (ArcadeSfx): the roar when he shifts (loud for runners in that dimension), snort,
    ///   smash, stone grinding back, lever clank, cage clang, thread chime, the exit door.
    /// - The Minotaur sees every runner in its own dimension on its map; runners see only themselves.
    /// My picks: the Minotaur runs 20% faster and waits 10 s at the start; a freed runner comes out at the lever and can't be
    /// caught for 3 s; the round ends when no runner is left free, or at 10:00.
    /// Scoring: runners who escaped (first out first, each rescue counting as 20 s sooner), then the
    /// Minotaur, then runners still free at the end, then the caged; free and caged each by threads,
    /// rescues, then how long they stayed free. A rescue also earns
    /// the rescuer a thread (both so runners have a reason to free each other).
    /// The host decides catches, cages, releases, escapes and walls (lobby key "mino"); each player
    /// reports their threads and their lever / door / wall requests (member key "minoin").
    /// </summary>
    public partial class MultiplayerSession
    {
        public const int MinoSkin = 17;                     // The Labyrinth (MazeWorld.MazeSkinNames)
        public const int MinoRunner = 17;                   // the Minotaur (RunnerLibrary.Names)
        public const int MinoRunnerSkin = 14;               // every runner is a Gladiator (user's rule)
        public const int MinoThreadsToEscape = 7;           // (user's rule 2026-11-21, was 5)
        /// <summary>Each thread lands at least this many tiles (straight-line steps) from where you are (user's rule).</summary>
        public const int MinoThreadMinDistance = 10;
        /// <summary>
        /// The Minotaur has momentum like everyone, starting higher with the same steps (user's rule
        /// 2026-11-21): this is added to its momentum multiplier (0.9 to 1.6 for a runner), so it walks
        /// from 1.1 to 1.8. Its shift takes half a second, still with the roar.
        /// </summary>
        public const float MinoPaceBonus = 0.2f, MinoShiftTime = 0.5f, MinoWakeAt = 10f;
        /// <summary>A runner can't shift again for this long after shifting (user's rule).</summary>
        public const float MinoRunnerShiftBlock = 7f;
        /// <summary>Hold the Action button this long at the door to escape, or at the lever to free someone (user's rule).</summary>
        public const float MinoDoorHold = 7f, MinoLeverHold = 3f;
        /// <summary>The Minotaur's hunt roar (hold the Action button): shows every free runner in every dimension on its map for MinoHuntShow seconds, then recharges.</summary>
        public const float MinoHuntShow = 3f, MinoHuntCooldown = 30f, MinoHuntHold = 0.35f;
        /// <summary>The first hunt roar is ready at this race time (not straight away at waking: the runners get a start).</summary>
        public const float MinoFirstHunt = 40f;
        /// <summary>Runner bots react to the Minotaur this many steps away in their dimension.</summary>
        const int MinoBotThreatSteps = 10;
        /// <summary>
        /// A runner bot with all its threads (heading out) only runs from the Minotaur this close, keeps clear
        /// of a door (or lever) the Minotaur is within this many steps of, steers clear of a door it was run
        /// off for this long, and detours this far at most for a rescue.
        /// </summary>
        const int MinoBotEscapeThreatSteps = 6, MinoBotGuardSteps = 8, MinoBotEscapeRescueMoves = 8;
        const float MinoBotAvoidSeconds = 10f;

        /// <summary>The Minotaur's fastest time per tile (top momentum and its edge): a door-holding bot lets go only if it could get there in time.</summary>
        float MinoBotStepSeconds => MazeOf(0).cellSize / Mathf.Max(0.01f, BaseSpeed * (Speedrun.MaxSpeed + MinoPaceBonus));

        /// <summary>Is the Minotaur in this dimension within MinoBotGuardSteps (on foot) of this cell?</summary>
        bool MinoGuards(int dim, Vector2Int cell)
        {
            var m = Minotaur;
            if (m == null || m.left || m.dimension != dim || RaceTime < MinoWakeAt) return false;
            var maze = MazeOf(dim);
            var dist = Distances(maze, cell, MinoBotGuardSteps);
            return dist[m.cell.y * maze.size + m.cell.x] >= 0;
        }
        /// <summary>A runner picking up a thread pings on the Minotaur's map this long (user's rule: 2 s).</summary>
        public const float MinoThreadPing = 2f;
        /// <summary>The scent trail the Minotaur sees behind each runner: their last this-many tiles in its dimension.</summary>
        public const int MinoScentTiles = 8;
        public const float MinoBreakWindup = 1f, MinoBreakCooldown = 8f, MinoWallRegrow = 20f;
        /// <summary>The round's limit: 10:00 (user's rule, 2026-11-24; was 7:00). It ends sooner once no runner is free.</summary>
        public const float MinoMaxTime = 600f, MinoSafeAfterRelease = 3f;
        /// <summary>
        /// A caged runner stays caged this long before a lever can free them: 30 s the first time they're
        /// caught, 15 s longer for each catch after, up to 60 s (user's rule, 2026-11-24). Anyone caged can be
        /// freed once their wait is up, at any time in the round (the old 3:00 lock, after which catches were
        /// for good, is gone).
        /// </summary>
        public const float MinoCageWait = 30f, MinoCageWaitStep = 15f, MinoCageWaitMax = 60f;
        public static float MinoCageWaitFor(int catches) => Mathf.Min(MinoCageWaitMax, MinoCageWait + MinoCageWaitStep * Mathf.Max(0, catches - 1));
        /// <summary>A rescue (freeing a caged runner with a lever) earns the rescuer a thread, and counts as escaping this many seconds sooner when places are decided.</summary>
        public const float MinoRescueCredit = 20f;

        /// <summary>An escaped runner's time for placing: their escape time, 20 s sooner for each rescue.</summary>
        public static float MinoEscapeScore(RacePlayer p) => p.escapedAt - MinoRescueCredit * p.rescues;
        /// <summary>The blitz through a broken wall: this many times the Minotaur's speed, for the step through.</summary>
        public const float MinoBlitzSpeed = 3f, MinoBlitzTime = 0.6f;

        /// <summary>Is the Minotaur in its blitz (just through a wall) at this race time?</summary>
        public bool MinoBlitzing => RaceTime >= _minoWindupUntil && RaceTime < _minoWindupUntil + MinoBlitzTime;

        const string MinoKey = "mino", MinoInKey = "minoin";
        static readonly Cardinal[] MinoSides = { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West };
        static readonly string[] MinoSideNames = { Loc.Mark("north"), Loc.Mark("east"), Loc.Mark("south"), Loc.Mark("west") };

        ulong _minoId;
        bool _minoOver;
        string _minoPublished = "";
        // The pen, levers and doors (the same in every dimension: the maze shape is the same).
        readonly Vector2Int[] _leverCell = new Vector2Int[4], _exitCell = new Vector2Int[4];
        int[] _leverSide = new int[0], _exitSide = new int[0];     // the working lever / door in each dimension
        readonly List<Vector3> _cageSlots = new List<Vector3>();
        // Broken walls: "dim:x:y:d" (d North or East) → race time it's rebuilt.
        readonly Dictionary<string, float> _broken = new Dictionary<string, float>();
        readonly HashSet<string> _brokenApplied = new HashSet<string>();
        // The Minotaur's shift in progress (everyone sees the roar): dimension and race time it started.
        int _minoShiftDim = -1;
        float _minoShiftAt, _minoNextBreak;
        // Host: the last request numbers seen from each player.
        readonly Dictionary<ulong, (int esc, int lever, int brk)> _minoSeen = new Dictionary<ulong, (int, int, int)>();
        // You: your threads (only you see them), requests, wind-up, the thread and piles.
        int _myThreadsIndex, _escSeq, _leverSeq, _breakSeq;
        string _leverReq = "", _breakReq = "";
        Vector2Int _threadCell = new Vector2Int(-1, -1);
        int _threadDim = -1;
        readonly List<(Vector2Int cell, int dim, int count)> _piles = new List<(Vector2Int, int, int)>();
        float _breakWindupUntil = -1f;
        // The charge everyone sees: the race time the Minotaur's wind-up ends (it blitzes through then).
        float _minoWindupUntil = -10f, _windupSeen = -10f;
        // You (the Minotaur): the wall you're charging, waiting for it to break; then the blitz.
        string _dashKey = "";
        float _dashWaitUntil = -1f, _dashUntil = -1f;
        int _shiftSeen = -1;
        Vector2Int _breakCell; Cardinal _breakDir; int _breakDim;
        bool _wasCaged;
        float _lastFreedSeen = -10f;
        bool _minoWokeSaid;
        // Feed bookkeeping.
        readonly HashSet<ulong> _cagedSeen = new HashSet<ulong>(), _escapedSeen = new HashSet<ulong>();
        // Host: bots' threads and piles.
        class MinoBotThreads { public int index; public Vector2Int cell = new Vector2Int(-1, -1); public int dim = -1; public readonly List<(Vector2Int cell, int dim, int count)> piles = new List<(Vector2Int, int, int)>(); public bool helper;
            public int escDim = -1, avoidDim = -1; public float avoidUntil;   // escaping: the door it's making for, and one the Minotaur ran it off (until then)
        }
        readonly Dictionary<ulong, MinoBotThreads> _minoBotThreads = new Dictionary<ulong, MinoBotThreads>();
        // What you see.
        Transform _minoRoot, _myThreadObj, _cageFigure;
        readonly List<Transform> _pileObjs = new List<Transform>();
        readonly List<(Transform lever, int dim, int side, Renderer glow, Light light)> _levers = new List<(Transform, int, int, Renderer, Light)>();
        readonly List<(Transform door, int dim, int side)> _doors = new List<(Transform, int, int)>();
        Material _minoGold, _minoIron, _minoWood, _minoBronze, _minoThreadMat;
        readonly List<Material> _minoMats = new List<Material>();
        float _leverPulledAt = -10f; int _leverPulledDim = -1, _leverPulledSide = -1;
        // You (a runner): when you last shifted (MinoRunnerShiftBlock between shifts), and the Action button
        // held at a lever (1) or door (2): since when (race time), where.
        float _myShiftAt = -99f, _shiftBlockedSaidAt = -99f;
        int _holdKind, _holdSide, _holdDim;
        bool _holdNeedsRelease;   // a hold just finished: the Action button must be let go before the next
        float _holdFrom;
        Vector2Int _holdCell;
        // The Minotaur's hunt roar: when it last roared (race time; everyone is told), and your Action press
        // as the Minotaur (a tap charges, a hold roars).
        float _minoHuntAt = -99f, _huntSeen = -99f, _actionDownAt = -1f;
        bool _actionRoared;
        // The Minotaur's map extras: thread pings (where, which dimension, race time), and each runner's
        // scent (their last tiles), and what it saw last (to spot new threads and new tiles).
        readonly List<(Vector2Int cell, int dim, float at)> _threadPings = new List<(Vector2Int, int, float)>();
        readonly Dictionary<ulong, (int threads, int rescues)> _threadsSeen = new Dictionary<ulong, (int, int)>();
        readonly Dictionary<ulong, List<(Vector2Int cell, int dim)>> _scent = new Dictionary<ulong, List<(Vector2Int, int)>>();
        readonly List<Transform> _scentObjs = new List<Transform>();
        Material _scentMat;
        readonly HashSet<ulong> _hornSeen = new HashSet<ulong>();
        // Host: bots holding the Action button at a lever or door (kind, since).
        readonly Dictionary<ulong, (int kind, float from)> _botHold = new Dictionary<ulong, (int, float)>();

        // Host: when each bot last shifted (Time.time), for the runners' shift block.
        readonly Dictionary<ulong, float> _botShiftAt = new Dictionary<ulong, float>();

        /// <summary>Can this bot shift now? (The Minotaur: a runner waits MinoRunnerShiftBlock between shifts; every other mode, always.)</summary>
        bool BotMayShift(RacePlayer p, float now)
            => !(Settings.IsMinotaur && p.id != _minoId && _botShiftAt.TryGetValue(p.id, out float at) && now - at < MinoRunnerShiftBlock);

        void NoteBotShift(RacePlayer p, float now) { if (Settings.IsMinotaur) _botShiftAt[p.id] = now; }

        /// <summary>The Minotaur's speed edge on top of momentum (0 for runners).</summary>
        float PaceBonusOf(RacePlayer p) => Settings.IsMinotaur && p.id == _minoId ? MinoPaceBonus : 0f;
        /// <summary>The Minotaur's hunt roar is showing every runner right now.</summary>
        public bool MinoHuntShowing => _started && RaceTime - _minoHuntAt < MinoHuntShow;
        public float MinoHuntReadyIn => Mathf.Max(0f, Mathf.Max(_minoHuntAt + MinoHuntCooldown, MinoFirstHunt) - RaceTime);
        /// <summary>You (a runner): seconds until you can shift again (0 now).</summary>
        public float MinoShiftBlockLeft => Mathf.Max(0f, _myShiftAt + MinoRunnerShiftBlock - RaceTime);
        /// <summary>You: the Action button held at a lever or door: 0..1 done, or -1.</summary>
        public float MinoHoldProgress => _holdKind == 0 ? -1f : Mathf.Clamp01((RaceTime - _holdFrom) / (_holdKind == 2 ? MinoDoorHold : MinoLeverHold));
        public bool MinoHoldingDoor => _holdKind == 2;

        public bool MinoOver => _minoOver;
        public RacePlayer Minotaur => _minoId == 0 ? null : Players.Find(p => p.id == _minoId);
        public bool LocalIsMinotaur { get { var me = LocalPlayer; return me != null && me.id == _minoId && Settings.IsMinotaur; } }
        public bool MinoLocalCaged { get { var me = LocalPlayer; return Settings.IsMinotaur && me != null && me.cagedAt >= 0f; } }
        public int MyThreads { get { var me = LocalPlayer; return me == null ? 0 : me.threads; } }
        public bool MinoAwake => _started && RaceTime >= MinoWakeAt;
        public float MinoWakeIn => Mathf.Max(0f, MinoWakeAt - RaceTime);
        /// <summary>Can anyone caged still be freed? (Always, now the cages never lock.)</summary>
        public bool MinoReleasesOpen => true;
        /// <summary>This caged player's whole wait (longer for each time they've been caught).</summary>
        public float MinoCageWaitOf(RacePlayer p) => MinoCageWaitFor(p.catches);
        /// <summary>A caged player's wait before they can be freed (0 once they can).</summary>
        public float MinoCageWaitLeft(RacePlayer p) => p.cagedAt < 0f ? 0f : Mathf.Max(0f, p.cagedAt + MinoCageWaitOf(p) - RaceTime);
        /// <summary>Can a lever free this caged player at race time t?</summary>
        bool MinoFreeable(RacePlayer p, float t) => p.cagedAt >= 0f && !p.left && t - p.cagedAt >= MinoCageWaitOf(p);
        /// <summary>The player caged longest (the one a lever would free), or null.</summary>
        RacePlayer MinoLongestCaged { get { RacePlayer l = null; foreach (var p in Players) if (p.cagedAt >= 0f && !p.left && (l == null || p.cagedAt < l.cagedAt)) l = p; return l; } }

        /// <summary>
        /// Who a lever frees if it's pulled at race time t: of the caged runners who can be freed then, the one
        /// caged longest (null: nobody). A lever isn't tied to anyone (user's rule 2026-11-23): whoever is next
        /// when a pull finishes goes free, so two runners pulling at once free two.
        /// </summary>
        RacePlayer MinoNextToFree(float t) { RacePlayer l = null; foreach (var p in Players) if (MinoFreeable(p, t) && (l == null || p.cagedAt < l.cagedAt)) l = p; return l; }

        /// <summary>The caged runner who can be freed soonest, or null.</summary>
        RacePlayer MinoSoonestFreeable { get { RacePlayer l = null; foreach (var p in Players) if (p.cagedAt >= 0f && !p.left && (l == null || MinoCageWaitLeft(p) < MinoCageWaitLeft(l))) l = p; return l; } }
        /// <summary>Where a caged player's countdown shows: above their head in their cage.</summary>
        public Vector3 MinoCageTagPoint(RacePlayer p) => CageSlotOf(p) + Vector3.up * 3f;
        public float MinoTimeLeft => Mathf.Max(0f, MinoMaxTime - RaceTime);
        public float MinoBreakReadyIn => Mathf.Max(0f, _minoNextBreak - RaceTime);
        public bool MinoWindingUp => _breakWindupUntil > Time.time;
        /// <summary>The Minotaur is shifting into this dimension right now (the roar), or -1.</summary>
        public int MinoShiftingTo => _minoShiftDim;
        public float MinoShiftProgress => _minoShiftDim < 0 ? 0f : Mathf.Clamp01((RaceTime - _minoShiftAt) / MinoShiftTime);
        public int MinoCagedCount { get { int n = 0; foreach (var p in Players) if (p.cagedAt >= 0f && !p.left) n++; return n; } }
        public int MinoEscapedCount { get { int n = 0; foreach (var p in Players) if (p.escapedAt >= 0f) n++; return n; } }
        public int MinoFreeCount { get { int n = 0; foreach (var p in Players) if (MinoFree(p)) n++; return n; } }

        /// <summary>Should this shift wait (The Minotaur's slow shift; caged runners; seekers while hiders hide)? Called by CardinalMover.ShiftTo.</summary>
        public static bool HoldShift(int dest)
        {
            var s = Instance;
            if (s == null || s.State != SessionState.Racing) return false;
            if (s.Settings.IsMinotaur) return s.MinoHoldShift(dest);
            if (s.Settings.IsPropHunt) return s.PropHoldShift(dest);
            return false;
        }

        bool MinoFree(RacePlayer p) => p.id != _minoId && !p.left && p.cagedAt < 0f && p.escapedAt < 0f;

        /// <summary>What the Action button would do where you stand (for the HUD prompt): "" for nothing.</summary>
        public string MinoActionHint { get; private set; } = "";

        // ---------------- Start ----------------

        void MinotaurBegin(long seed)
        {
            MinotaurCleanupObjects();
            _minoOver = false;
            _minoPublished = "";
            _broken.Clear(); _brokenApplied.Clear(); _minoSeen.Clear(); _minoBotThreads.Clear();
            _cagedSeen.Clear(); _escapedSeen.Clear(); _piles.Clear(); _outSeen.Clear();
            _minoShiftDim = -1; _minoNextBreak = MinoWakeAt; _breakWindupUntil = -1f;
            _minoWindupUntil = _windupSeen = -10f; _dashKey = ""; _dashWaitUntil = _dashUntil = -1f; _shiftSeen = -1;
            _myThreadsIndex = 0; _escSeq = _leverSeq = _breakSeq = 0; _leverReq = _breakReq = "";
            _threadCell = new Vector2Int(-1, -1); _threadDim = -1;
            _wasCaged = false; _lastFreedSeen = -10f; _minoWokeSaid = false;
            _myShiftAt = _shiftBlockedSaidAt = -99f; _holdKind = 0; _holdNeedsRelease = false;
            _minoHuntAt = _huntSeen = -99f; _actionDownAt = -1f; _actionRoared = false;
            _threadPings.Clear(); _threadsSeen.Clear(); _scent.Clear(); _botHold.Clear(); _hornSeen.Clear(); _botShiftAt.Clear();
            _infBots.Clear();
            InfectedFeed.Clear();
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 1301));
            if (_baseMoveSpeed < 0f) _baseMoveSpeed = _world.mover.moveSpeed;

            // The Minotaur: picked from everyone (bots too) by the seed, the same on every computer.
            var pick = new System.Random(unchecked((int)seed ^ 0x3A11));
            _minoId = Players.Count > 0 ? Players[pick.Next(Players.Count)].id : 0;

            var u = _world.universes;
            int dims = Mathf.Max(1, u.ActiveCount);
            var maze = u.universes[0].maze;
            FindPenLeversAndDoors(maze);
            // The working lever and door in each dimension (from the seed).
            var sides = new System.Random(unchecked((int)seed ^ 0x51DE));
            _leverSide = new int[dims]; _exitSide = new int[dims];
            for (int d = 0; d < dims; d++) { _leverSide[d] = sides.Next(4); _exitSide[d] = sides.Next(4); }

            var spots = Spawns(maze, Players.Count, dims, seed);
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.cell = spots[i].cell;
                p.dimension = spots[i].dim;
                p.outAt = -1f;
                p.doorHoldAt = -1f;
                if (p.isLocal) _world.UseArcadeStart(p.cell, p.dimension);
                if (p.isBot && p.id != _minoId) _minoBotThreads[p.id] = new MinoBotThreads { helper = _infRng.NextDouble() < 0.6 };
            }
            BuildMinotaurObjects(dims);
            ApplyMinoRole();
        }

        /// <summary>The pen (the ring's hole), and the cell and facing of each lever and exit door.</summary>
        void FindPenLeversAndDoors(MazeLayout maze)
        {
            int n = maze.size;
            var centre = new Vector2Int(n / 2, n / 2);
            for (int s = 0; s < 4; s++)
            {
                var step = MinoSides[s].Step();
                // Lever: the first maze tile out from the middle (its wall faces the pen).
                var c = centre;
                for (int k = 0; k < n && !maze.IsActive(c); k++) c += step;
                _leverCell[s] = c;
                // Exit: the last maze tile before the outside.
                var e = centre;
                for (int k = n; k >= 0; k--) { var t = centre + step * k; if (maze.InBounds(t) && maze.IsActive(t)) { e = t; break; } }
                _exitCell[s] = e;
            }
            // Cage slots: the pen's tiles (inactive and not joined to the outside), nearest the middle first.
            var outside = new bool[n * n];
            var queue = new Queue<Vector2Int>();
            for (int i = 0; i < n; i++)
                foreach (var b in new[] { new Vector2Int(i, 0), new Vector2Int(i, n - 1), new Vector2Int(0, i), new Vector2Int(n - 1, i) })
                    if (!maze.IsActive(b) && !outside[b.y * n + b.x]) { outside[b.y * n + b.x] = true; queue.Enqueue(b); }
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                foreach (var d in MinoSides)
                {
                    var m = c + d.Step();
                    if (!maze.InBounds(m) || maze.IsActive(m) || outside[m.y * n + m.x]) continue;
                    outside[m.y * n + m.x] = true; queue.Enqueue(m);
                }
            }
            var pen = new List<Vector2Int>();
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                { var c = new Vector2Int(x, y); if (!maze.IsActive(c) && !outside[y * n + x]) pen.Add(c); }
            pen.Sort((a, b) => ((a - centre).sqrMagnitude).CompareTo((b - centre).sqrMagnitude));
            _cageSlots.Clear();
            foreach (var c in pen) _cageSlots.Add(maze.CellCenter(c));
            if (_cageSlots.Count == 0) _cageSlots.Add(maze.CellCenter(centre));
        }

        /// <summary>You: wear the Minotaur and its speed, or your own runner.</summary>
        void ApplyMinoRole()
        {
            bool mino = LocalIsMinotaur && !_minoOver;
            _world.SetRunnerOverride(Settings.IsMinotaur && !_minoOver ? (mino ? MinoRunner : MinoRunnerSkin) : -1);
            _world.mover.moveSpeed = BaseSpeed;
            _world.mover.paceBonus = mino ? MinoPaceBonus : 0f;
        }

        // ---------------- Each frame ----------------

        void MinotaurUpdate()
        {
            var me = LocalPlayer;
            bool caged = me != null && me.cagedAt >= 0f;
            if (me != null && !caged && me.escapedAt < 0f) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; me.facing = _world.mover.Facing; }
            bool authority = !InSteamLobby || IsHost;
            float t = RaceTime;

            if (authority && _started && !_minoOver)
            {
                ReadMinoRequests(t);
                MinoBotsUpdate(t);
                var mino = Minotaur;
                if (mino == null || mino.left) { _minoOver = true; }
                else
                {
                    // Catches.
                    if (t >= MinoWakeAt)
                        foreach (var p in Players)
                        {
                            if (!MinoFree(p) || t - p.freedAt < MinoSafeAfterRelease || !Caught(mino, p)) continue;
                            p.cagedAt = t;
                            p.catches++;   // (each catch makes the next cage wait longer)
                            p.doorHoldAt = -1f; _botHold.Remove(p.id);
                            p.lastCaughtAt = t;
                            if (p.isBot && _minoBotThreads.TryGetValue(p.id, out var bt))
                            {
                                int drop = p.threads / 2;
                                if (drop > 0) { p.threads -= drop; bt.piles.Add((p.cell, p.dimension, drop)); }
                            }
                        }
                    // Walls grow back.
                    var regrow = new List<string>();
                    foreach (var kv in _broken) if (t >= kv.Value) regrow.Add(kv.Key);
                    foreach (var k in regrow) _broken.Remove(k);
                    if (MinoFreeCount == 0 || t >= MinoMaxTime) _minoOver = true;
                }
            }
            if (authority) PublishMino(); else ReadMino();

            ApplyBrokenWalls();
            MinoLocalUpdate(me, t);
            MinoEffects(me, t);
            MinoWatchRunners(t);
            NoteMinoEvents();
            UpdateMinoObjects(t);
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        /// <summary>You, each frame: threads, cage, release, the slow shift, the Action button.</summary>
        void MinoLocalUpdate(RacePlayer me, float t)
        {
            MinoActionHint = "";
            if (me == null) return;
            bool mino = me.id == _minoId;

            // Escaped, caged or the round over: no hold carries on (its bar would stay on screen).
            if (_holdKind != 0 && (me.escapedAt >= 0f || me.cagedAt >= 0f || !_started || _minoOver)) MinoCancelHold(me);

            // Escaped: watch the rest.
            if (me.escapedAt >= 0f) { if (!_localFinished) { ArcadeSfx.Play(ArcadeSfx.Sound.Door); LocalOut(); } return; }

            // Caged / freed.
            bool caged = me.cagedAt >= 0f;
            if (caged && !_wasCaged) EnterCage(me);
            else if (!caged && _wasCaged && me.freedAt > _lastFreedSeen) LeaveCage(me);
            _wasCaged = caged;
            if (caged) { if (_world.mover.inputEnabled) _world.SetControls(false); return; }

            if (!_started || _minoOver) return;
            // The Minotaur waits at the start; then its wind-up holds it still.
            if (mino)
            {
                // (Still while the charge winds up, and until the wall breaks; then the blitz carries you through.)
                if (_dashKey != "" && Time.time >= _dashWaitUntil) _dashKey = "";
                bool hold = t < MinoWakeAt || MinoWindingUp || _dashKey != "";
                _world.mover.moveSpeed = BaseSpeed * (Time.time < _dashUntil ? MinoBlitzSpeed : 1f);
                if (hold && _world.mover.inputEnabled) _world.SetControls(false);
                else if (!hold && !_world.mover.inputEnabled && !TitleScreen.Blocking) _world.SetControls(true);
                if (_breakWindupUntil > 0f && Time.time >= _breakWindupUntil)
                {
                    _breakWindupUntil = -1f;
                    _breakSeq++;
                    _breakReq = $"{_breakDim}:{_breakCell.x}:{_breakCell.y}:{(int)_breakDir}";
                    _dashKey = WallKey(_breakDim, _breakCell, _breakDir);
                    _dashWaitUntil = Time.time + 1.5f;
                    if (!InSteamLobby || IsHost) HostBreakWall(me, _breakDim, _breakCell, _breakDir, t);
                }
                // The slow shift finishing.
                if (_minoShiftDim >= 0 && t - _minoShiftAt >= MinoShiftTime)
                {
                    int to = _minoShiftDim;
                    _minoShiftDim = -1;
                    _world.mover.ShiftTo(to, true);
                }
            }
            else MinoThreadsUpdate(me);

            // The Action button.
            MinoActionHint = mino ? MinoBreakHint(me, t) : MinoRunnerHint(me, t);
            if (mino) MinotaurAction(me, t);
            else MinoRunnerHold(me, t);
            ReportMinoInput(me);
        }

        // ---- Threads (yours alone) ----

        void MinoThreadsUpdate(RacePlayer me)
        {
            var c = _world.mover.Cell;
            int dim = _world.universes.Current;
            // A pile you dropped.
            for (int i = _piles.Count - 1; i >= 0; i--)
                if (_piles[i].cell == c && _piles[i].dim == dim && !_world.mover.IsMoving)
                {
                    me.threads = Mathf.Min(MinoThreadsToEscape, me.threads + _piles[i].count);
                    ArcadeSfx.Play(ArcadeSfx.Sound.Chime, 0.6f);
                    InfectedFeed.Add((Loc.F($"You picked your threads back up  ·  {me.threads} / {MinoThreadsToEscape}"), MinoThreadColor, Time.unscaledTime));
                    _piles.RemoveAt(i);
                }
            if (me.threads >= MinoThreadsToEscape) { _threadDim = -1; return; }
            if (_threadDim < 0) { (_threadCell, _threadDim) = ThreadSpot(me.id, _myThreadsIndex++, c, dim); }
            if (c == _threadCell && dim == _threadDim)
            {
                me.threads++;
                _threadDim = -1;
                ArcadeSfx.Play(ArcadeSfx.Sound.Chime, 0.6f, me.threads >= MinoThreadsToEscape ? 1.25f : 1f);
                InfectedFeed.Add((me.threads >= MinoThreadsToEscape ? Loc.F($"All {MinoThreadsToEscape} threads! Find a glowing exit door.") : Loc.F($"Thread {me.threads} of {MinoThreadsToEscape}!"), MinoThreadColor, Time.unscaledTime));
            }
        }

        public static readonly Color MinoThreadColor = new Color(1f, 0.82f, 0.3f);

        /// <summary>Somewhere for a runner's next thread: a random tile in a random dimension, not too close.</summary>
        (Vector2Int, int) ThreadSpot(ulong id, int k, Vector2Int near, int nearDim)
        {
            var rng = new System.Random(unchecked((int)id * 7919 ^ k * 104729 ^ _round * 31 ^ (int)(_raceStartAt & 0xffff)));
            var u = _world.universes;
            int dims = Mathf.Max(1, u.ActiveCount);
            var maze = MazeOf(0);
            for (int tries = 0; tries < 60; tries++)
            {
                var c = new Vector2Int(rng.Next(maze.size), rng.Next(maze.size));
                int d = rng.Next(dims);
                if (!maze.IsActive(c)) continue;
                if (Mathf.Abs(c.x - near.x) + Mathf.Abs(c.y - near.y) < MinoThreadMinDistance && tries < 50) continue;
                bool special = false;
                for (int s = 0; s < 4; s++) if (c == _leverCell[s] || c == _exitCell[s]) special = true;
                if (special && tries < 55) continue;
                return (c, d);
            }
            return (near, nearDim == 0 ? Mathf.Min(1, dims - 1) : 0);
        }

        // ---- Cage ----

        void EnterCage(RacePlayer me)
        {
            MinoCancelHold(me);
            // Drop half your threads (rounded down) where you were caught.
            int drop = me.threads / 2;
            if (drop > 0)
            {
                me.threads -= drop;
                _piles.Add((_world.mover.Cell, _world.universes.Current, drop));
            }
            _world.SetControls(false);
            _breakWindupUntil = -1f;
            ArcadeSfx.Play(ArcadeSfx.Sound.Clang);
            // Your figure in your cage, and the camera on it.
            if (_cageFigure != null) { RunnerLibrary.ReleaseOwned(_cageFigure); Object.Destroy(_cageFigure.gameObject); }
            _cageFigure = new GameObject("YouCaged").transform;
            _cageFigure.position = CageSlotOf(me);
            RunnerLibrary.Build(_world.ShownRunner, _cageFigure, _world.mover.gameObject.layer, _world.litShader, _world.watercolorShader, _world.auraShader);
            // It stands still in there. (A figure with no player to follow runs on the spot by
            // default, for the home screen's showcase; every animator with that switch gets it off.)
            foreach (var c in _cageFigure.GetComponentsInChildren<MonoBehaviour>(true))
            {
                var f = c.GetType().GetField("runWithoutPlayer");
                if (f != null && f.FieldType == typeof(bool)) f.SetValue(c, false);
            }
            var cam = _title != null ? _title.followCamera : null;
            if (cam != null) { if (_cameraTarget == null) _cameraTarget = cam.target; cam.target = _cageFigure; }
        }

        void LeaveCage(RacePlayer me)
        {
            _lastFreedSeen = me.freedAt;
            if (_cageFigure != null) { RunnerLibrary.ReleaseOwned(_cageFigure); Object.Destroy(_cageFigure.gameObject); _cageFigure = null; }
            var cam = _title != null ? _title.followCamera : null;
            if (cam != null && _cameraTarget != null) { cam.target = _cameraTarget; _cameraTarget = null; }
            // Out at the lever that freed you, facing away from the pen.
            int side = Mathf.Clamp(me.freedSide, 0, 3), dim = Mathf.Clamp(me.freedDim, 0, _world.universes.ActiveCount - 1);
            if (_world.universes.Current != dim) _world.universes.SnapTo(dim);
            _world.mover.ResetTo(_leverCell[side], MinoSides[side]);
            if (!TitleScreen.Blocking) _world.SetControls(true);
            InfectedFeed.Add((Loc.T("You're free! Run!"), new Color(0.55f, 1f, 0.6f), Time.unscaledTime));
            ArcadeSfx.Play(ArcadeSfx.Sound.Clang, 0.7f, 1.2f);
        }

        Vector3 CageSlotOf(RacePlayer p)
        {
            int i = 0, k = 0;
            foreach (var o in Players) { if (o.id == _minoId) continue; if (o == p) { i = k; break; } k++; }
            return _cageSlots[i % _cageSlots.Count];
        }

        // ---- The Action button ----

        /// <summary>What you're facing: this dimension's lever (1) or door (2), and its side; 0 for neither.</summary>
        int MinoFacingFixture(out int side)
        {
            var c = _world.mover.Cell; var f = _world.mover.Facing; int dim = _world.universes.Current;
            side = -1;
            if (dim < 0 || dim >= _leverSide.Length) return 0;
            int ls = _leverSide[dim], es = _exitSide[dim];
            if (c == _leverCell[ls] && f == Opposite(MinoSides[ls])) { side = ls; return 1; }
            if (c == _exitCell[es] && f == MinoSides[es]) { side = es; return 2; }
            return 0;
        }

        string MinoRunnerHint(RacePlayer me, float t)
        {
            string hold = KeyBindings.Hint(GameAction.Action);
            switch (MinoFacingFixture(out _))
            {
                case 1:
                {
                    if (_holdKind == 1) return Loc.F($"Pulling the lever…  keep holding {hold}  (frees whoever is next when it's done)");
                    var longest = MinoLongestCaged;
                    if (longest == null) return Loc.T("Nobody is caged");
                    // (The pull can start once someone will be free to go by the time it's done.)
                    var next = MinoNextToFree(t + MinoLeverHold);
                    if (next != null) return next.isLocal ? Loc.F($"Hold {hold} for {MinoLeverHold:0} s: pull the lever (frees you)") : Loc.F($"Hold {hold} for {MinoLeverHold:0} s: pull the lever (frees {next.name})");
                    var soonest = MinoSoonestFreeable;
                    if (soonest == null) return Loc.T("Nobody is caged");
                    return Loc.F($"{soonest.name} can be freed in {Mathf.CeilToInt(MinoCageWaitLeft(soonest))} s");
                }
                case 2:
                    if (me.threads < MinoThreadsToEscape) return Loc.F($"The door needs all {MinoThreadsToEscape} threads ({me.threads} / {MinoThreadsToEscape})");
                    return _holdKind == 2 ? Loc.F($"Opening the door…  keep holding {hold}  ·  the Minotaur can hear it!") : Loc.F($"Hold {hold} for {MinoDoorHold:0} s: open the door and escape");
            }
            return "";
        }

        /// <summary>
        /// A runner's Action button (user's rule 2026-11-21): held, standing still, facing this dimension's
        /// lever (3 s) or door (7 s). Moving, letting go or being caught cancels it. While a door is being
        /// opened the Minotaur hears a horn and sees the door on its map.
        /// </summary>
        void MinoRunnerHold(RacePlayer me, float t)
        {
            int dim = _world.universes.Current;
            int kind = MinoFacingFixture(out int side);
            // A lever pull goes on while someone will be free to go when it's done (not one person in particular:
            // whoever is next then is freed, so another rescuer finishing first doesn't stop this pull).
            float pullEnds = (_holdKind == 1 ? _holdFrom : t) + MinoLeverHold;
            bool can = kind == 1 ? MinoNextToFree(pullEnds) != null : kind == 2 && me.threads >= MinoThreadsToEscape;
            bool held = KeyBindings.IsHeld(GameAction.Action) && !TitleScreen.Blocking;
            bool still = !_world.mover.IsMoving;
            if (_holdKind != 0 && (!held || !can || !still || kind != _holdKind || side != _holdSide || dim != _holdDim || _world.mover.Cell != _holdCell))
                MinoCancelHold(me);
            // A finished hold needs the button let go before another can start: the lever or door has done
            // its job, and until the host's answer arrives it would only start (and show) a new hold.
            if (_holdNeedsRelease) { if (held) return; _holdNeedsRelease = false; }
            if (_holdKind == 0)
            {
                if (!(held && can && still)) return;
                _holdKind = kind; _holdSide = side; _holdDim = dim; _holdFrom = t; _holdCell = _world.mover.Cell;
                if (kind == 2) { me.doorHoldAt = t; me.doorHoldDim = dim; me.doorHoldSide = side; ArcadeSfx.Play(ArcadeSfx.Sound.Creak, 0.8f, 0.7f); }
                return;
            }
            if (t - _holdFrom < (_holdKind == 2 ? MinoDoorHold : MinoLeverHold)) return;
            // Done.
            int doneKind = _holdKind;
            MinoCancelHold(me);
            _holdNeedsRelease = true;
            if (doneKind == 1)
            {
                _leverSeq++;
                _leverReq = $"{dim}:{side}";
                if (!InSteamLobby || IsHost) HostLever(me, dim, side, t);
            }
            else
            {
                _escSeq++;
                if (!InSteamLobby || IsHost) HostEscape(me, t);
            }
        }

        void MinoCancelHold(RacePlayer me)
        {
            _holdKind = 0;
            if (me != null) me.doorHoldAt = -1f;
        }

        /// <summary>
        /// The Minotaur's Action button: a tap charges the wall you face; held for MinoHuntHold it's the
        /// hunt roar instead (every free runner, every dimension, on your map for MinoHuntShow seconds).
        /// </summary>
        void MinotaurAction(RacePlayer me, float t)
        {
            bool blocked = TitleScreen.Blocking;
            if (KeyBindings.WasPressed(GameAction.Action) && !blocked) { _actionDownAt = Time.unscaledTime; _actionRoared = false; }
            if (_actionDownAt < 0f) return;
            if (KeyBindings.IsHeld(GameAction.Action) && !blocked)
            {
                if (!_actionRoared && Time.unscaledTime - _actionDownAt >= MinoHuntHold) { _actionRoared = true; MinoTryHunt(me, t); }
                return;
            }
            if (!_actionRoared) MinoTryBreak(me, t);
            _actionDownAt = -1f;
        }

        void MinoTryHunt(RacePlayer me, float t)
        {
            if (t < MinoWakeAt || MinoHuntReadyIn > 0f) { ArcadeSfx.Play(ArcadeSfx.Sound.Buzz, 0.4f); return; }
            _minoHuntAt = t;
        }

        static Cardinal Opposite(Cardinal d) => (Cardinal)(((int)d + 2) % 4);

        /// <summary>Is the wall on this side of this tile one the Minotaur can break (between two maze tiles)?</summary>
        bool Breakable(int dim, Vector2Int c, Cardinal d)
        {
            var maze = MazeOf(dim);
            return maze.IsActive(c) && maze.IsActive(c + d.Step()) && maze.HasWall(c, d);
        }

        string MinoBreakHint(RacePlayer me, float t)
        {
            if (t < MinoWakeAt) return "";
            if (MinoWindingUp) return Loc.T("CHARGING…");
            if (!Breakable(_world.universes.Current, _world.mover.Cell, _world.mover.Facing)) return "";
            return t < _minoNextBreak ? Loc.F($"Charge ready in {Mathf.CeilToInt(_minoNextBreak - t)} s") : Loc.F($"Tap {KeyBindings.Hint(GameAction.Action)}: charge through this wall");
        }

        void MinoTryBreak(RacePlayer me, float t)
        {
            if (t < MinoWakeAt || MinoWindingUp || t < _minoNextBreak) return;
            int dim = _world.universes.Current;
            var c = _world.mover.Cell; var d = _world.mover.Facing;
            if (_world.mover.IsMoving || !Breakable(dim, c, d)) return;
            _breakWindupUntil = Time.time + MinoBreakWindup;
            _minoWindupUntil = t + MinoBreakWindup;
            _breakCell = c; _breakDir = d; _breakDim = dim;
            _world.SetControls(false);
        }

        /// <summary>Shifts: the Minotaur's take a second (a roar warns that dimension); caged runners can't.</summary>
        bool MinoHoldShift(int dest)
        {
            var me = LocalPlayer;
            if (me == null || !_started) return false;
            if (me.cagedAt >= 0f) return true;
            if (me.id != _minoId)
            {
                // Runners wait MinoRunnerShiftBlock between shifts (user's rule).
                if (MinoShiftBlockLeft > 0f)
                {
                    if (Time.unscaledTime - _shiftBlockedSaidAt > 0.6f)
                    {
                        _shiftBlockedSaidAt = Time.unscaledTime;
                        ArcadeSfx.Play(ArcadeSfx.Sound.Buzz, 0.4f);
                    }
                    return true;
                }
                _myShiftAt = RaceTime;
                return false;
            }
            if (RaceTime < MinoWakeAt || MinoWindingUp) return true;
            if (_minoShiftDim == dest) return true;
            _minoShiftDim = dest;
            _minoShiftAt = RaceTime;
            return true;
        }

        void ReportMinoInput(RacePlayer me)
        {
            if (!InSteamLobby || IsHost) return;
            string shift = me.id == _minoId && _minoShiftDim >= 0 ? $"{_minoShiftDim}:{_minoShiftAt.ToString("0.##", CultureInfo.InvariantCulture)}" : "";
            string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            string hunt = me.id == _minoId ? F(_minoHuntAt) : "";
            string door = me.doorHoldAt >= 0f ? $"{me.doorHoldDim}:{me.doorHoldSide}:{F(me.doorHoldAt)}" : "";
            SetMember(MinoInKey, $"{_round}|{me.threads}|{_escSeq}|{_leverSeq}|{_leverReq}|{_breakSeq}|{_breakReq}|{shift}|{F(_minoWindupUntil)}|{hunt}|{door}");
        }

        // ---- Host: requests ----

        void ReadMinoRequests(float t)
        {
            foreach (var p in Players)
            {
                if (p.isLocal || p.isBot || p.left) continue;
                var f = MemberValue(p.id, MinoInKey).Split('|');
                if (f.Length < 8 || f[0] != _round.ToString()) continue;
                int.TryParse(f[1], out int threads);
                int.TryParse(f[2], out int esc); int.TryParse(f[3], out int lever); int.TryParse(f[5], out int brk);
                if (p.cagedAt < 0f) p.threads = Mathf.Clamp(threads, 0, MinoThreadsToEscape);
                _minoSeen.TryGetValue(p.id, out var seen);
                if (esc > seen.esc) HostEscape(p, t);
                if (lever > seen.lever)
                {
                    var q = f[4].Split(':');
                    if (q.Length == 2 && int.TryParse(q[0], out int ld) && int.TryParse(q[1], out int ls)) HostLever(p, ld, ls, t);
                }
                if (brk > seen.brk)
                {
                    var q = f[6].Split(':');
                    if (q.Length == 4 && int.TryParse(q[0], out int bd) && int.TryParse(q[1], out int bx) && int.TryParse(q[2], out int by) && int.TryParse(q[3], out int bc))
                        HostBreakWall(p, bd, new Vector2Int(bx, by), (Cardinal)bc, t);
                }
                _minoSeen[p.id] = (Mathf.Max(esc, seen.esc), Mathf.Max(lever, seen.lever), Mathf.Max(brk, seen.brk));
                // The Minotaur's slow shift (for everyone's roar).
                if (p.id == _minoId)
                {
                    var q = f[7].Split(':');
                    if (q.Length == 2 && int.TryParse(q[0], out int sd) && float.TryParse(q[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float sa)) { _minoShiftDim = sd; _minoShiftAt = sa; }
                    else _minoShiftDim = -1;
                    if (f.Length > 8 && float.TryParse(f[8], NumberStyles.Float, CultureInfo.InvariantCulture, out float wu)) _minoWindupUntil = wu;
                    if (f.Length > 9 && float.TryParse(f[9], NumberStyles.Float, CultureInfo.InvariantCulture, out float hu)) _minoHuntAt = hu;
                }
                // A runner opening a door (for the Minotaur's horn and map).
                if (p.cagedAt < 0f && p.escapedAt < 0f && f.Length > 10)
                {
                    var q = f[10].Split(':');
                    if (q.Length == 3 && int.TryParse(q[0], out int dd) && int.TryParse(q[1], out int ds) && float.TryParse(q[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float da))
                    { p.doorHoldAt = da; p.doorHoldDim = dd; p.doorHoldSide = ds; }
                    else p.doorHoldAt = -1f;
                }
            }
        }

        void HostEscape(RacePlayer p, float t)
        {
            if (!MinoFree(p) || p.threads < MinoThreadsToEscape) return;
            p.escapedAt = t;
            p.outAt = t;      // (out of the maze: hidden, and watching the rest)
        }

        void HostLever(RacePlayer puller, int dim, int side, float t)
        {
            if (!MinoFree(puller) || dim < 0 || dim >= _leverSide.Length || _leverSide[dim] != side) return;
            // Whoever is next: of the runners whose cage wait is up, the one caged longest.
            var longest = MinoNextToFree(t);
            if (longest == null) return;
            longest.cagedAt = -1f;
            longest.freedAt = t;
            longest.freedSide = side;
            longest.freedDim = dim;
            longest.freedBy = puller.id;
            puller.rescues++;
            // The rescuer's reward: a thread (a bot's here; a player's own game adds theirs, since threads are theirs to count).
            if (puller.isBot) puller.threads = Mathf.Min(MinoThreadsToEscape, puller.threads + 1);
            if (longest.isBot) { longest.cell = _leverCell[side]; longest.dimension = dim; if (_infBots.TryGetValue(longest.id, out var b)) { b.moving = false; b.nextThink = Time.time + 0.5f; } }
        }

        void HostBreakWall(RacePlayer p, int dim, Vector2Int c, Cardinal d, float t)
        {
            if (p.id != _minoId || t < _minoNextBreak || dim < 0 || dim >= _world.universes.ActiveCount || !Breakable(dim, c, d)) return;
            _broken[WallKey(dim, c, d)] = t + MinoWallRegrow;
            _minoNextBreak = t + MinoBreakCooldown;
        }

        /// <summary>A wall's key, the same from either side: "dim:x:y:d" with d North or East.</summary>
        static string WallKey(int dim, Vector2Int c, Cardinal d)
        {
            if (d == Cardinal.South || d == Cardinal.West) { c += d.Step(); d = Opposite(d); }
            return $"{dim}:{c.x}:{c.y}:{(int)d}";
        }

        /// <summary>Everyone: make the maze match the broken-wall list (open new gaps, rebuild healed ones), then redraw.</summary>
        void ApplyBrokenWalls()
        {
            var dirty = new HashSet<int>();
            var opened = new List<string>();
            foreach (var k in _broken.Keys)
                if (!_brokenApplied.Contains(k) && ParseWall(k, out int dim, out var c, out var d))
                {
                    MazeOf(dim).SetWall(c, d, false); _brokenApplied.Add(k); dirty.Add(dim); MinoWallBurst(dim, c, d); opened.Add(k);
                    if (dim == _world.universes.Current) ArcadeSfx.PlayAt(ArcadeSfx.Sound.Smash, WallPoint(dim, c, d));
                }
            var healed = new List<string>();
            foreach (var k in _brokenApplied) if (!_broken.ContainsKey(k)) healed.Add(k);
            foreach (var k in healed)
                if (ParseWall(k, out int dim, out var c, out var d))
                {
                    MazeOf(dim).SetWall(c, d, true); _brokenApplied.Remove(k); dirty.Add(dim);
                    if (dim == _world.universes.Current) ArcadeSfx.PlayAt(ArcadeSfx.Sound.Grind, WallPoint(dim, c, d), 0.7f);
                }
            // Your charge broke through: blitz to the other side.
            if (_dashKey != "" && opened.Contains(_dashKey))
            {
                _dashKey = "";
                _dashUntil = Time.time + MinoBlitzTime;
                _world.mover.moveSpeed = BaseSpeed * MinoBlitzSpeed;
                if (!TitleScreen.Blocking) _world.SetControls(true);
                _world.mover.StepForward();
            }
            if (dirty.Count == 0) return;
            foreach (int dim in dirty) _world.RebuildDimension(dim);
            if (_world.hud != null) _world.hud.RefreshMaps();
        }

        Vector3 WallPoint(int dim, Vector2Int c, Cardinal d) { var m = MazeOf(dim); return (m.CellCenter(c) + m.CellCenter(c + d.Step())) / 2f + Vector3.up; }

        /// <summary>Everyone: the charge (seen and heard), the roar of a shift, as they happen.</summary>
        void MinoEffects(RacePlayer me, float t)
        {
            var mino = Minotaur;
            if (mino == null || me == null) return;
            bool mine = mino == me;
            int myDim = _world.universes.Current;
            Transform figure = mine ? _world.mover.transform : mino.ghost;
            // A new charge: the wind-up animation, and a snort if you're in its dimension.
            if (_minoWindupUntil != _windupSeen)
            {
                _windupSeen = _minoWindupUntil;
                float left = _minoWindupUntil - t;
                if (left > 0f && figure != null)
                {
                    var anim = figure.GetComponentInChildren<MinotaurAnimator>();
                    if (anim != null) anim.Charge(left);
                    if (mine || mino.dimension == myDim) ArcadeSfx.PlayAt(ArcadeSfx.Sound.Snort, figure.position + Vector3.up * 1.5f);
                }
            }
            // The hunt roar: the Minotaur sees every runner for a moment (and every runner is told).
            if (_minoHuntAt != _huntSeen)
            {
                _huntSeen = _minoHuntAt;
                if (t - _minoHuntAt >= 0f && t - _minoHuntAt < 1.5f)
                {
                    var red = new Color(1f, 0.45f, 0.35f);
                    if (mine)
                    {
                        ArcadeSfx.Play(ArcadeSfx.Sound.Roar, 0.8f, 0.85f);
                        InfectedFeed.Add((Loc.F($"HUNT ROAR! Every runner is on your map for {MinoHuntShow:0} s"), red, Time.unscaledTime));
                    }
                    else if (me.cagedAt < 0f && me.escapedAt < 0f)
                    {
                        ArcadeSfx.Play(ArcadeSfx.Sound.Roar, 0.7f, 0.85f);
                        InfectedFeed.Add((Loc.F($"The Minotaur smelled you! It sees where you are for {MinoHuntShow:0} s"), red, Time.unscaledTime));
                    }
                }
            }
            // A runner starting to open a door: a horn (loud for the Minotaur).
            foreach (var p in Players)
            {
                bool opening = p.doorHoldAt >= 0f && p.cagedAt < 0f && p.escapedAt < 0f && p.id != _minoId;
                if (!opening) { _hornSeen.Remove(p.id); continue; }
                if (!_hornSeen.Add(p.id)) continue;
                if (mine)
                {
                    ArcadeSfx.Play(ArcadeSfx.Sound.Horn, 1f);
                    string side = Loc.T(MinoSideNames[Mathf.Clamp(p.doorHoldSide, 0, 3)]);
                    InfectedFeed.Add((Loc.F($"{p.name} is opening the {side} door in dimension {p.doorHoldDim + 1}!"), new Color(1f, 0.45f, 0.35f), Time.unscaledTime));
                }
                else if (!p.isLocal) ArcadeSfx.Play(ArcadeSfx.Sound.Horn, 0.45f);
                else ArcadeSfx.Play(ArcadeSfx.Sound.Horn, 0.6f);
            }
            // A shift starting: the roar, loud for runners in the dimension it's coming to.
            if (_minoShiftDim != _shiftSeen)
            {
                _shiftSeen = _minoShiftDim;
                if (_minoShiftDim >= 0)
                {
                    if (mine) ArcadeSfx.Play(ArcadeSfx.Sound.Roar, 0.55f);
                    else if (me.cagedAt < 0f && me.escapedAt < 0f && myDim == _minoShiftDim) ArcadeSfx.Play(ArcadeSfx.Sound.Roar, 1f);
                    else if (mino.dimension == myDim && figure != null) ArcadeSfx.PlayAt(ArcadeSfx.Sound.Roar, figure.position, 0.8f);
                }
            }
        }

        static bool ParseWall(string k, out int dim, out Vector2Int c, out Cardinal d)
        {
            var q = k.Split(':');
            dim = 0; c = default; d = Cardinal.North;
            if (q.Length != 4 || !int.TryParse(q[0], out dim) || !int.TryParse(q[1], out int x) || !int.TryParse(q[2], out int y) || !int.TryParse(q[3], out int dd)) return false;
            c = new Vector2Int(x, y); d = (Cardinal)dd;
            return true;
        }

        // ---------------- What the Minotaur learns ----------------

        /// <summary>
        /// Every computer, each frame: a ping where a runner picks up a thread (their count goes up without
        /// a rescue), and each free runner's scent (their last MinoScentTiles tiles). Shown only to the
        /// Minotaur (its map, and faint marks on the floor); a bot Minotaur on the host uses them too.
        /// </summary>
        void MinoWatchRunners(float t)
        {
            foreach (var p in Players)
            {
                if (p.id == _minoId) continue;
                bool free = MinoFree(p);
                if (_threadsSeen.TryGetValue(p.id, out var seen) && free && p.threads > seen.threads && p.rescues == seen.rescues)
                    _threadPings.Add((p.cell, p.dimension, t));
                _threadsSeen[p.id] = (p.threads, p.rescues);

                if (!_scent.TryGetValue(p.id, out var trail)) _scent[p.id] = trail = new List<(Vector2Int, int)>();
                if (!free) { trail.Clear(); continue; }
                if (trail.Count == 0 || trail[trail.Count - 1].cell != p.cell || trail[trail.Count - 1].dim != p.dimension)
                {
                    trail.Add((p.cell, p.dimension));
                    if (trail.Count > MinoScentTiles) trail.RemoveAt(0);
                }
            }
            _threadPings.RemoveAll(x => t - x.at > MinoThreadPing || t < x.at);
            MinoDrawScent();
        }

        /// <summary>The Minotaur's own view: faint red marks on the last tiles each runner crossed in its dimension (newest biggest).</summary>
        void MinoDrawScent()
        {
            int used = 0;
            if (LocalIsMinotaur && _minoRoot != null && !_minoOver)
            {
                if (_scentMat == null) { _scentMat = Glow(new Color(0.85f, 0.22f, 0.12f), 0.9f); _minoMats.Add(_scentMat); }
                int dim = _world.universes.Current;
                var maze = MazeOf(dim);
                int layer = _world.universes.universes[dim].layer;
                foreach (var kv in _scent)
                {
                    var trail = kv.Value;
                    for (int i = 0; i < trail.Count; i++)
                    {
                        if (trail[i].dim != dim) continue;
                        while (_scentObjs.Count <= used)
                        {
                            var mark = MPart(PrimitiveType.Cylinder, _minoRoot, Vector3.zero, Vector3.one, _scentMat);
                            mark.name = "Scent";
                            _scentObjs.Add(mark);
                        }
                        var o = _scentObjs[used++];
                        float k = (i + 1f) / trail.Count;     // (1 the newest)
                        float size = Mathf.Lerp(0.25f, 0.75f, k);
                        o.position = maze.CellCenter(trail[i].cell) + Vector3.up * 0.03f;
                        o.localScale = new Vector3(size, 0.008f, size);
                        if (o.gameObject.layer != layer) o.gameObject.layer = layer;
                        if (!o.gameObject.activeSelf) o.gameObject.SetActive(true);
                    }
                }
            }
            for (int i = used; i < _scentObjs.Count; i++)
                if (_scentObjs[i] != null && _scentObjs[i].gameObject.activeSelf) _scentObjs[i].gameObject.SetActive(false);
        }

        /// <summary>
        /// For the maps (the Minotaur only): runners' thread pings (kind 0, age 0..1 over MinoThreadPing)
        /// and doors being opened (kind 1), on this dimension's map.
        /// </summary>
        public static void MinoPingsOnMap(int dim, List<(Vector2Int cell, int kind, float age)> into)
        {
            into.Clear();
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !s.Settings.IsMinotaur || !s.LocalIsMinotaur) return;
            float t = s.RaceTime;
            foreach (var pg in s._threadPings) if (pg.dim == dim) into.Add((pg.cell, 0, Mathf.Clamp01((t - pg.at) / MinoThreadPing)));
            foreach (var p in s.Players)
                if (p.doorHoldAt >= 0f && p.doorHoldDim == dim && p.cagedAt < 0f && p.escapedAt < 0f && p.id != s._minoId)
                    into.Add((s._exitCell[Mathf.Clamp(p.doorHoldSide, 0, 3)], 1, Mathf.Clamp01((t - p.doorHoldAt) / MinoDoorHold)));
        }

        // ---------------- Lobby data ----------------

        void PublishMino()
        {
            if (!InSteamLobby) return;
            string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            var sb = new System.Text.StringBuilder();
            sb.Append(_round).Append('|').Append(_minoOver ? '1' : '0').Append('|').Append(_minoShiftDim).Append(':').Append(F(_minoShiftAt)).Append(':').Append(F(_minoNextBreak)).Append(':').Append(F(_minoWindupUntil)).Append(':').Append(F(_minoHuntAt)).Append('|');
            bool first = true;
            foreach (var p in Players)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(F(p.cagedAt)).Append(':').Append(F(p.escapedAt)).Append(':').Append(p.threads).Append(':').Append(p.rescues)
                  .Append(':').Append(F(p.freedAt)).Append(':').Append(p.freedSide).Append(':').Append(p.freedDim).Append(':').Append(p.freedBy).Append(':').Append(F(p.lastCaughtAt))
                  .Append(':').Append(F(p.doorHoldAt)).Append(':').Append(p.doorHoldDim).Append(':').Append(p.doorHoldSide).Append(':').Append(p.catches);
            }
            sb.Append('|');
            first = true;
            foreach (var kv in _broken) { if (!first) sb.Append(','); first = false; sb.Append(kv.Key).Append('@').Append(F(kv.Value)); }
            string s = sb.ToString();
            if (s == _minoPublished) return;
            _minoPublished = s;
            SetData(MinoKey, s);
        }

        void ReadMino()
        {
            var f = Data(MinoKey).Split('|');
            if (f.Length < 5 || f[0] != _round.ToString()) return;
            float P(string v) => float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out float x) ? x : -1f;
            _minoOver = f[1] == "1";
            var sh = f[2].Split(':');
            if (sh.Length >= 3)
            {
                int.TryParse(sh[0], out int sd);
                // (Your own slow shift and charge are yours to run; everyone else's come from the host.)
                if (!LocalIsMinotaur) { _minoShiftDim = sd; _minoShiftAt = P(sh[1]); if (sh.Length >= 4) _minoWindupUntil = P(sh[3]); if (sh.Length >= 5) _minoHuntAt = P(sh[4]); }
                _minoNextBreak = P(sh[2]);
            }
            foreach (var part in f[3].Split(','))
            {
                var q = part.Split(':');
                if (q.Length != 14 || !ulong.TryParse(q[0], out ulong id)) continue;
                var p = Players.Find(z => z.id == id);
                if (p == null) continue;
                p.cagedAt = P(q[1]);
                float esc = P(q[2]);
                if (esc >= 0f && p.escapedAt < 0f) { p.escapedAt = esc; p.outAt = esc; }
                if (!p.isLocal) int.TryParse(q[3], out p.threads);
                int.TryParse(q[4], out p.rescues);
                p.freedAt = P(q[5]);
                int.TryParse(q[6], out p.freedSide);
                int.TryParse(q[7], out p.freedDim);
                ulong.TryParse(q[8], out p.freedBy);
                p.lastCaughtAt = P(q[9]);
                if (!p.isLocal) { p.doorHoldAt = P(q[10]); int.TryParse(q[11], out p.doorHoldDim); int.TryParse(q[12], out p.doorHoldSide); }
                int.TryParse(q[13], out p.catches);
            }
            _broken.Clear();
            foreach (var part in f[4].Split(','))
            {
                var q = part.Split('@');
                if (q.Length == 2) _broken[q[0]] = P(q[1]);
            }
            if (_started && RaceTime >= MinoMaxTime + 3f) _minoOver = true;
        }

        // ---------------- The feed ----------------

        void NoteMinoEvents()
        {
            var red = new Color(1f, 0.45f, 0.35f);
            foreach (var p in Players)
            {
                if (p.cagedAt >= 0f && _cagedSeen.Add(p.id))
                    InfectedFeed.Add((p.isLocal ? Loc.T("The Minotaur caught you! You're in a cage.") : Loc.F($"The Minotaur caught {p.name}!"), red, Time.unscaledTime));
                if (p.cagedAt < 0f && _cagedSeen.Remove(p.id) && p.freedBy != 0)
                {
                    var by = Players.Find(z => z.id == p.freedBy);
                    if (!p.isLocal) InfectedFeed.Add((by == null ? Loc.F($"Someone freed {p.name}!") : by.isLocal ? Loc.F($"You freed {p.name}!") : Loc.F($"{by.name} freed {p.name}!"), new Color(0.55f, 1f, 0.6f), Time.unscaledTime));
                    // You freed them: a thread for the rescue (and 20 s off your escape time).
                    if (by != null && by.isLocal && !by.isBot && by.escapedAt < 0f)
                    {
                        bool full = by.threads >= MinoThreadsToEscape;
                        by.threads = Mathf.Min(MinoThreadsToEscape, by.threads + 1);
                        InfectedFeed.Add((full ? Loc.F($"Rescue! (You already had all {MinoThreadsToEscape} threads: it still counts 20 s off your escape.)") : Loc.F($"Rescue! +1 thread  ·  {by.threads} / {MinoThreadsToEscape}"), MinoThreadColor, Time.unscaledTime));
                        ArcadeSfx.Play(ArcadeSfx.Sound.Chime, 0.7f, 1.15f);
                    }
                    _leverPulledAt = Time.time; _leverPulledDim = p.freedDim; _leverPulledSide = p.freedSide;
                    if (p.freedDim == _world.universes.Current) ArcadeSfx.PlayAt(ArcadeSfx.Sound.Clank, MazeOf(p.freedDim).CellCenter(_leverCell[Mathf.Clamp(p.freedSide, 0, 3)]) + Vector3.up * 1.3f);
                }
                if (p.escapedAt >= 0f && _escapedSeen.Add(p.id))
                    InfectedFeed.Add((p.isLocal ? Loc.T("You escaped the Labyrinth!") : Loc.F($"{p.name} escaped the Labyrinth!"), MinoThreadColor, Time.unscaledTime));
            }
            if (_started && !_minoWokeSaid && RaceTime >= MinoWakeAt)
            {
                _minoWokeSaid = true;
                InfectedFeed.Add((LocalIsMinotaur ? Loc.T("You're awake. Hunt them down!") : Loc.T("The Minotaur is awake!"), red, Time.unscaledTime));
            }
        }

        // ---------------- Bots (run by the host) ----------------

        void MinoBotsUpdate(float t)
        {
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p.isBot || p.left || p.cagedAt >= 0f || p.escapedAt >= 0f) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + 0.3f + (float)_infRng.NextDouble() * 0.6f, nextShift = now + 2f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;
                if (p.id == _minoId) ThinkMinotaur(p, b, now, t);
                else ThinkRunner(p, b, now, t);
            }
        }

        /// <summary>The Minotaur bot: after the nearest runner it can see in its dimension (charging walls in the way), else shifting to hunt.</summary>
        void ThinkMinotaur(RacePlayer p, InfBot b, float now, float t)
        {
            if (t < MinoWakeAt) { b.nextThink = now + 0.3f; return; }
            // A shift under way.
            if (b.pingDim >= 0 && b.pingAt > 0f)
            {
                if (t - _minoShiftAt < MinoShiftTime) { b.nextThink = now + 0.1f; return; }
                p.dimension = _minoShiftDim; _minoShiftDim = -1; b.pingAt = -99f; b.wander = new Vector2Int(-1, -1);
            }
            // A charge under way.
            if (b.chaseStarted > 0f)
            {
                if (now < b.chaseStarted) return;
                b.chaseStarted = 0f;
                var through = (Cardinal)b.ignoreId;
                HostBreakWall(p, p.dimension, b.pingCell, through, t);
                // The blitz: straight through the gap to the other side.
                Step(p, b, MazeOf(p.dimension), through, now);
                return;
            }
            var maze = MazeOf(p.dimension);
            var dist = Distances(maze, p.cell, 60);
            RacePlayer target = null; int best = int.MaxValue; RacePlayer seen = null; int seenD = int.MaxValue;
            foreach (var r in Players)
            {
                if (!MinoFree(r) || r.dimension != p.dimension) continue;
                int d = dist[r.cell.y * maze.size + r.cell.x];
                if (d >= 0 && d < best) { best = d; target = r; }
                int m = Mathf.Abs(r.cell.x - p.cell.x) + Mathf.Abs(r.cell.y - p.cell.y);
                if (m < seenD) { seenD = m; seen = r; }
            }
            // A runner close but cut off (or a long way round): charge the wall towards them.
            var aim = seen;
            if (aim != null && t >= _minoNextBreak && (target == null || best > seenD + 6))
            {
                foreach (var d in MinoSides)
                {
                    var n = p.cell + d.Step();
                    int before = Mathf.Abs(aim.cell.x - p.cell.x) + Mathf.Abs(aim.cell.y - p.cell.y);
                    int after = Mathf.Abs(aim.cell.x - n.x) + Mathf.Abs(aim.cell.y - n.y);
                    if (after < before && Breakable(p.dimension, p.cell, d))
                    {
                        p.facing = d;
                        b.chaseStarted = now + MinoBreakWindup;
                        _minoWindupUntil = t + MinoBreakWindup;
                        b.pingCell = p.cell; b.ignoreId = (ulong)(int)d;
                        b.nextThink = b.chaseStarted;
                        return;
                    }
                }
            }
            // A door being opened (the horn): straight there, whatever else.
            RacePlayer opener = null;
            foreach (var r in Players) if (MinoFree(r) && r.doorHoldAt >= 0f && (opener == null || r.doorHoldAt < opener.doorHoldAt)) opener = r;
            if (opener != null)
            {
                if (opener.doorHoldDim != p.dimension) { BotMinoShift(p, b, opener.doorHoldDim, now, t); return; }
                var door = _exitCell[Mathf.Clamp(opener.doorHoldSide, 0, 3)];
                if (door != p.cell && StepToward(p, b, maze, door, now)) { b.nextThink = b.stepEnds; return; }
            }
            if (target != null)
            {
                b.threatSince = now; // (when it last had someone to chase)
                if (StepToward(p, b, maze, target.cell, now)) { b.nextThink = b.stepEnds + BotPause(p, maze) * 0.5f; return; }
            }
            // Nobody to see here for a few seconds (like a player looking round first): the hunt roar when
            // it's ready, then off to the dimension of the nearest runner.
            if (_world.universes.ActiveCount > 1 && target == null && MinoHuntReadyIn <= 0f && now - b.threatSince > 4f)
            {
                _minoHuntAt = t;
                RacePlayer near = null; int nearD = int.MaxValue;
                foreach (var r in Players)
                {
                    if (!MinoFree(r)) continue;
                    int m = Mathf.Abs(r.cell.x - p.cell.x) + Mathf.Abs(r.cell.y - p.cell.y);
                    if (m < nearD) { nearD = m; near = r; }
                }
                if (near != null && near.dimension != p.dimension) { BotMinoShift(p, b, near.dimension, now, t); return; }
            }
            // A thread just picked up somewhere: now and then, go and look (a player doesn't catch every ping).
            if (target == null && _threadPings.Count > 0 && _threadPings[_threadPings.Count - 1].at > b.pingSeen)
            {
                var pg = _threadPings[_threadPings.Count - 1];
                b.pingSeen = pg.at;
                if (_infRng.NextDouble() < 0.5) { Wander(p, b, maze, now, pauseChance: 0.05f); return; }
                if (pg.dim != p.dimension && now >= b.nextShift) { BotMinoShift(p, b, pg.dim, now, t); return; }
                if (pg.dim == p.dimension) b.wander = pg.cell;
            }
            // Else shift (slowly) to hunt elsewhere, now and then; or roam.
            if (now >= b.nextShift && _world.universes.ActiveCount > 1 && (target == null || _infRng.NextDouble() < 0.2))
            {
                int dims = _world.universes.ActiveCount, to = _infRng.Next(dims - 1);
                if (to >= p.dimension) to++;
                BotMinoShift(p, b, to, now, t);
                b.nextShift = now + MinoShiftTime + 5f + (float)_infRng.NextDouble() * 5f;
                return;
            }
            Wander(p, b, maze, now, pauseChance: 0.05f);
        }

        /// <summary>The Minotaur bot starts its (half-second, roaring) shift.</summary>
        void BotMinoShift(RacePlayer p, InfBot b, int to, float now, float t)
        {
            _minoShiftDim = to; _minoShiftAt = t;
            b.pingDim = to; b.pingAt = now;
            b.nextShift = now + MinoShiftTime + 3f;
            b.nextThink = now + 0.1f;
        }

        // A bot's hold at a lever or door this think (else it's let go).
        bool _botHoldTouched;

        /// <summary>A bot holds the Action button (standing still): true once it's held long enough.</summary>
        bool BotHold(RacePlayer p, InfBot b, int kind, int dim, int side, float now, float t)
        {
            _botHoldTouched = true;
            if (!_botHold.TryGetValue(p.id, out var h) || h.kind != kind)
            {
                h = (kind, t);
                _botHold[p.id] = h;
                if (kind == 2) { p.doorHoldAt = t; p.doorHoldDim = dim; p.doorHoldSide = side; }
            }
            b.nextThink = now + 0.15f;
            return t - h.from >= (kind == 2 ? MinoDoorHold : MinoLeverHold);
        }

        void BotLetGo(RacePlayer p) { _botHold.Remove(p.id); p.doorHoldAt = -1f; }

        void ThinkRunner(RacePlayer p, InfBot b, float now, float t)
        {
            _botHoldTouched = false;
            ThinkRunnerMove(p, b, now, t);
            if (!_botHoldTouched && _botHold.ContainsKey(p.id)) BotLetGo(p);
        }

        /// <summary>A runner bot: flee the Minotaur if it's close in this dimension; else escape (all its threads), free someone, or fetch its next thread.</summary>
        void ThinkRunnerMove(RacePlayer p, InfBot b, float now, float t)
        {
            var maze = MazeOf(p.dimension);
            _minoBotThreads.TryGetValue(p.id, out var bt);
            var mino = Minotaur;
            // All its threads: it's heading out (user's rule 2026-11-23: no more dawdling by the door).
            bool escaping = bt != null && p.threads >= MinoThreadsToEscape;
            bool atDoor = escaping && p.dimension < _exitSide.Length && p.cell == _exitCell[_exitSide[p.dimension]];
            if (mino != null && t >= MinoWakeAt && mino.dimension == p.dimension && !mino.left)
            {
                var dist = Distances(maze, p.cell, atDoor ? 40 : escaping ? MinoBotEscapeThreatSteps : MinoBotThreatSteps);
                int d = dist[mino.cell.y * maze.size + mino.cell.x];
                if (atDoor && d >= 0)
                {
                    // Holding the door: it only lets go if the Minotaur could get there before the door opens
                    // (then this door is off the list for a while, and it runs).
                    float held = _botHold.TryGetValue(p.id, out var h) && h.kind == 2 ? t - h.from : 0f;
                    if (d * MinoBotStepSeconds > MinoDoorHold - held + 0.3f) d = -1;
                    else { bt.avoidDim = p.dimension; bt.avoidUntil = now + MinoBotAvoidSeconds; bt.escDim = -1; }
                }
                if (d >= 0)
                {
                    if (b.threatSince < 0f) b.threatSince = now;
                    if (now - b.threatSince > 0.5f && now >= b.nextShift && _world.universes.ActiveCount > 1 && _infRng.NextDouble() < 0.5)
                    {
                        ShiftBot(p, b, now); b.nextShift = now + MinoRunnerShiftBlock + (float)_infRng.NextDouble() * 2f; b.threatSince = -1f; return;
                    }
                    var from = Distances(maze, mino.cell, 30);
                    Cardinal? run = null; int far = from[p.cell.y * maze.size + p.cell.x];
                    foreach (var dir in MinoSides)
                    {
                        if (!maze.CanMove(p.cell, dir) || !maze.IsActive(p.cell + dir.Step())) continue;
                        var n = p.cell + dir.Step();
                        int dd = from[n.y * maze.size + n.x];
                        if (dd > far) { far = dd; run = dir; }
                    }
                    if (run.HasValue) { ImperfectStep(p, b, run.Value, now, 0.12); return; }
                }
            }
            b.threatSince = -1f;
            if (bt == null) { Wander(p, b, maze, now, 0.2f); return; }

            // Picked up something here?
            for (int i = bt.piles.Count - 1; i >= 0; i--)
                if (bt.piles[i].cell == p.cell && bt.piles[i].dim == p.dimension) { p.threads = Mathf.Min(MinoThreadsToEscape, p.threads + bt.piles[i].count); bt.piles.RemoveAt(i); }
            if (bt.dim >= 0 && bt.cell == p.cell && bt.dim == p.dimension) { p.threads++; bt.dim = -1; }

            // Rescues pay (a thread, and time off the escape): a bot goes for the lever in its dimension when
            // someone's about ready to be freed and it's near enough (helpful bots go further). With all its
            // threads it still will, but only when someone can be freed now (or very soon), the lever is
            // close, and the Minotaur isn't by it.
            var waiting = MinoSoonestFreeable;
            if (waiting != null && MinoCageWaitLeft(waiting) < (escaping ? 2f : 8f) && p.dimension < _leverSide.Length)
            {
                var lever = _leverCell[_leverSide[p.dimension]];
                // (As for players: it pulls while someone will be free to go when the pull is done.)
                float pullEnds = (_botHold.TryGetValue(p.id, out var ph) && ph.kind == 1 ? ph.from : t) + MinoLeverHold;
                if (lever == p.cell && MinoNextToFree(pullEnds) != null)
                {
                    if (BotHold(p, b, 1, p.dimension, _leverSide[p.dimension], now, t)) { BotLetGo(p); HostLever(p, p.dimension, _leverSide[p.dimension], t); b.nextThink = now + 0.8f; }
                    return;
                }
                if (lever == p.cell) { b.nextThink = now + 0.3f; return; } // (waiting by the lever for the cage timer)
                var (_, _, moves) = FirstMoveToward(p.cell, p.dimension, lever, p.dimension);
                int reach = escaping ? MinoBotEscapeRescueMoves : bt.helper ? 26 : 14;
                if (moves <= reach && !(escaping && MinoGuards(p.dimension, lever)) && RouteTo(p, b, lever, p.dimension, now, escaping ? 0.0 : 0.1)) return;
            }
            // All its threads: out through a door (held 7 s). It keeps to one door rather than changing its mind
            // every step, and picks another when the Minotaur is near that one (or ran it off it lately).
            if (escaping)
            {
                if (atDoor) { if (BotHold(p, b, 2, p.dimension, _exitSide[p.dimension], now, t)) { BotLetGo(p); HostEscape(p, t); } return; }
                bool avoid(int d) => d == bt.avoidDim && now < bt.avoidUntil;
                if (bt.escDim < 0 || bt.escDim >= _exitSide.Length || avoid(bt.escDim) || MinoGuards(bt.escDim, _exitCell[_exitSide[bt.escDim]]))
                {
                    int bestMoves = int.MaxValue, bestDim = -1;
                    for (int pass = 0; pass < 2 && bestDim < 0; pass++)
                        for (int d = 0; d < _exitSide.Length; d++)
                        {
                            var exit = _exitCell[_exitSide[d]];
                            if (pass == 0 && (avoid(d) || MinoGuards(d, exit))) continue; // (any door at all on the second pass)
                            var (_, _, moves) = FirstMoveToward(p.cell, p.dimension, exit, d);
                            if (moves < bestMoves) { bestMoves = moves; bestDim = d; }
                        }
                    bt.escDim = bestDim;
                }
                if (bt.escDim >= 0)
                {
                    var exit = _exitCell[_exitSide[bt.escDim]];
                    var (_, _, left) = FirstMoveToward(p.cell, p.dimension, exit, bt.escDim);
                    // (No wrong turns once the door is close: a player who knows the way just goes.)
                    if (RouteTo(p, b, exit, bt.escDim, now, left <= 10 ? 0.0 : 0.05)) return;
                }
            }
            // A pile of its own dropped threads, then its next thread.
            if (bt.piles.Count > 0 && RouteTo(p, b, bt.piles[0].cell, bt.piles[0].dim, now, 0.12)) return;
            if (p.threads < MinoThreadsToEscape)
            {
                if (bt.dim < 0) (bt.cell, bt.dim) = ThreadSpot(p.id, bt.index++, p.cell, p.dimension);
                if (RouteTo(p, b, bt.cell, bt.dim, now, 0.12)) return;
            }
            Wander(p, b, maze, now, 0.2f);
        }

        // ---------------- What you see ----------------

        void EnsureMinoMaterials()
        {
            if (_minoGold != null) return;
            _minoGold = Glow(new Color(1f, 0.78f, 0.3f), 2.2f);
            _minoThreadMat = Glow(new Color(1f, 0.85f, 0.4f), 1.6f);
            _minoIron = new Material(_world.litShader); _minoIron.SetColor("_BaseColor", new Color(0.16f, 0.16f, 0.18f)); _minoIron.SetFloat("_Smoothness", 0.55f);
            _minoWood = new Material(_world.litShader); _minoWood.SetColor("_BaseColor", new Color(0.36f, 0.22f, 0.12f)); _minoWood.SetFloat("_Smoothness", 0.2f);
            _minoBronze = new Material(_world.litShader); _minoBronze.SetColor("_BaseColor", new Color(0.55f, 0.38f, 0.2f)); _minoBronze.SetFloat("_Smoothness", 0.6f);
            _minoMats.AddRange(new[] { _minoGold, _minoThreadMat, _minoIron, _minoWood, _minoBronze });
        }

        static Transform MPart(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, Quaternion? rot = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go.transform;
        }

        static void SetLayerAll(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerAll(c.gameObject, layer);
        }

        void BuildMinotaurObjects(int dims)
        {
            EnsureMinoMaterials();
            _minoRoot = new GameObject("TheMinotaur").transform;
            var maze = MazeOf(0);
            float cs = maze.cellSize, half = cs / 2f - _world.wallThickness / 2f - 0.03f;

            // A cage in the pen for each runner (seen in every dimension): a base, bars and an open
            // ring on top, so whoever's inside can be seen from above.
            int cages = Mathf.Min(_cageSlots.Count, Mathf.Max(1, Players.Count - 1));
            for (int i = 0; i < cages; i++)
            {
                var cage = new GameObject("Cage").transform;
                cage.SetParent(_minoRoot, false);
                cage.position = _cageSlots[i];
                MPart(PrimitiveType.Cylinder, cage, new Vector3(0f, 0.04f, 0f), new Vector3(1.9f, 0.04f, 1.9f), _minoIron);
                for (int k = 0; k < 12; k++)
                {
                    float a = k * Mathf.PI * 2f / 12f, a2 = (k + 0.5f) * Mathf.PI * 2f / 12f;
                    MPart(PrimitiveType.Cylinder, cage, new Vector3(Mathf.Cos(a) * 0.9f, 1.3f, Mathf.Sin(a) * 0.9f), new Vector3(0.07f, 1.25f, 0.07f), _minoIron);
                    // The top ring, in short pieces round the circle.
                    MPart(PrimitiveType.Cube, cage, new Vector3(Mathf.Cos(a2) * 0.9f, 2.55f, Mathf.Sin(a2) * 0.9f), new Vector3(0.1f, 0.1f, 0.5f), _minoIron, Quaternion.Euler(0f, -a2 * Mathf.Rad2Deg, 0f));
                }
            }

            // Each dimension has one lever (on a pen wall) and one door (in an outer wall), on sides picked
            // from the seed, the same for everyone; the other sides have none (user's rule 2026-11-21: easy to
            // find and remember, to plan round).
            for (int d = 0; d < dims; d++)
            {
                int layer = _world.universes.universes[d].layer;
                for (int s = 0; s < 4; s++)
                {
                    if (_leverSide[d] == s)
                    {
                    // Lever: a bronze plate on the pen wall, the handle up, glowing gold while anyone can be freed.
                    var toPen = (maze.CellCenter(_leverCell[s] + Opposite(MinoSides[s]).Step()) - maze.CellCenter(_leverCell[s])).normalized;
                    var lever = new GameObject($"Lever{d}{s}").transform;
                    lever.SetParent(_minoRoot, false);
                    lever.position = maze.CellCenter(_leverCell[s]) + toPen * half + Vector3.up * 1.3f;
                    lever.rotation = Quaternion.LookRotation(-toPen, Vector3.up);
                    bool works = _leverSide[d] == s;
                    var plate = MPart(PrimitiveType.Cube, lever, new Vector3(0f, 0f, -0.03f), new Vector3(0.5f, 0.7f, 0.06f), works ? _minoGold : _minoBronze);
                    var arm = new GameObject("Arm").transform; arm.SetParent(lever, false); arm.localPosition = new Vector3(0f, -0.1f, 0.05f);
                    arm.localRotation = Quaternion.Euler(-30f, 0f, 0f);
                    MPart(PrimitiveType.Cylinder, arm, new Vector3(0f, 0.32f, 0f), new Vector3(0.07f, 0.32f, 0.07f), _minoIron);
                    MPart(PrimitiveType.Sphere, arm, new Vector3(0f, 0.66f, 0f), Vector3.one * 0.16f, works ? _minoGold : _minoWood);
                    Light light = null;
                    if (works)
                    {
                        light = new GameObject("Glow").AddComponent<Light>();
                        light.transform.SetParent(lever, false); light.transform.localPosition = new Vector3(0f, 0.2f, 0.6f);
                        light.type = LightType.Point; light.range = 3.2f; light.intensity = 2.2f; light.color = new Color(1f, 0.8f, 0.35f); light.shadows = LightShadows.None;
                    }
                    SetLayerAll(lever.gameObject, layer);
                    _levers.Add((lever, d, s, plate.GetComponent<Renderer>(), light));
                    }
                    if (_exitSide[d] != s) continue;

                    // Door: a heavy wooden door in the outer wall, with a glowing gold frame.
                    var outward = (maze.CellCenter(_exitCell[s] + MinoSides[s].Step()) - maze.CellCenter(_exitCell[s])).normalized;
                    var door = new GameObject($"Door{d}{s}").transform;
                    door.SetParent(_minoRoot, false);
                    door.position = maze.CellCenter(_exitCell[s]) + outward * half;
                    door.rotation = Quaternion.LookRotation(-outward, Vector3.up);
                    bool open = _exitSide[d] == s;
                    MPart(PrimitiveType.Cube, door, new Vector3(0f, 1.15f, -0.02f), new Vector3(1.5f, 2.3f, 0.08f), _minoWood);
                    for (int k = -1; k <= 1; k++) MPart(PrimitiveType.Cube, door, new Vector3(0f, 1.15f + k * 0.7f, 0.03f), new Vector3(1.5f, 0.1f, 0.03f), _minoIron);
                    var frame = open ? _minoGold : _minoBronze;
                    MPart(PrimitiveType.Cube, door, new Vector3(-0.8f, 1.2f, 0f), new Vector3(0.12f, 2.45f, 0.14f), frame);
                    MPart(PrimitiveType.Cube, door, new Vector3(0.8f, 1.2f, 0f), new Vector3(0.12f, 2.45f, 0.14f), frame);
                    MPart(PrimitiveType.Cube, door, new Vector3(0f, 2.4f, 0f), new Vector3(1.72f, 0.12f, 0.14f), frame);
                    if (open)
                    {
                        var dl = new GameObject("Glow").AddComponent<Light>();
                        dl.transform.SetParent(door, false); dl.transform.localPosition = new Vector3(0f, 1.3f, 0.7f);
                        dl.type = LightType.Point; dl.range = 4f; dl.intensity = 2.4f; dl.color = new Color(1f, 0.8f, 0.35f); dl.shadows = LightShadows.None;
                    }
                    SetLayerAll(door.gameObject, layer);
                    _doors.Add((door, d, s));
                }
            }
        }

        /// <summary>A burst of rubble where a wall breaks (in its dimension).</summary>
        void MinoWallBurst(int dim, Vector2Int c, Cardinal d)
        {
            if (_minoRoot == null) return;
            var maze = MazeOf(dim);
            var at = (maze.CellCenter(c) + maze.CellCenter(c + d.Step())) / 2f;
            var burst = new GameObject("Rubble").transform;
            burst.SetParent(_minoRoot, false);
            burst.position = at;
            for (int k = 0; k < 10; k++)
                MPart(PrimitiveType.Cube, burst, new Vector3(((float)_infRng.NextDouble() - 0.5f) * 1.6f, 0.08f + (float)_infRng.NextDouble() * 0.12f, ((float)_infRng.NextDouble() - 0.5f) * 1.6f),
                    Vector3.one * (0.15f + (float)_infRng.NextDouble() * 0.25f), _minoBronze, Quaternion.Euler(_infRng.Next(360), _infRng.Next(360), 0f));
            SetLayerAll(burst.gameObject, _world.universes.universes[dim].layer);
            Object.Destroy(burst.gameObject, MinoWallRegrow);
        }

        void UpdateMinoObjects(float t)
        {
            if (_minoRoot == null) return;
            // Levers stop glowing once nobody can be freed any more; the one just pulled swings down for a moment.
            bool open = MinoReleasesOpen;
            foreach (var (lever, d, s, glow, light) in _levers)
            {
                if (lever == null) continue;
                bool works = _leverSide.Length > d && _leverSide[d] == s;
                if (works && glow != null) glow.sharedMaterial = open ? _minoGold : _minoBronze;
                if (light != null) light.enabled = open;
                var arm = lever.Find("Arm");
                if (arm != null)
                {
                    float since = Time.time - _leverPulledAt;
                    bool pulled = d == _leverPulledDim && s == _leverPulledSide && since < 1.5f;
                    arm.localRotation = Quaternion.Euler(pulled ? 30f : -30f, 0f, 0f);
                }
            }
            // Your thread (only yours, only in its dimension) and your dropped piles.
            var me = LocalPlayer;
            bool runner = me != null && me.id != _minoId && me.cagedAt < 0f && me.escapedAt < 0f;
            if (runner && _threadDim >= 0)
            {
                if (_myThreadObj == null)
                {
                    _myThreadObj = new GameObject("YourThread").transform;
                    _myThreadObj.SetParent(_minoRoot, false);
                    MPart(PrimitiveType.Cylinder, _myThreadObj, Vector3.zero, new Vector3(0.34f, 0.18f, 0.34f), _minoThreadMat);
                    MPart(PrimitiveType.Cylinder, _myThreadObj, new Vector3(0f, 0.19f, 0f), new Vector3(0.48f, 0.02f, 0.48f), _minoWood);
                    MPart(PrimitiveType.Cylinder, _myThreadObj, new Vector3(0f, -0.19f, 0f), new Vector3(0.48f, 0.02f, 0.48f), _minoWood);
                    var l = new GameObject("Glow").AddComponent<Light>();
                    l.transform.SetParent(_myThreadObj, false); l.type = LightType.Point; l.range = 3f; l.intensity = 2f; l.color = MinoThreadColor; l.shadows = LightShadows.None;
                }
                SetLayerAll(_myThreadObj.gameObject, _world.universes.universes[_threadDim].layer);
                _myThreadObj.position = MazeOf(_threadDim).CellCenter(_threadCell) + Vector3.up * (0.9f + 0.12f * Mathf.Sin(Time.time * 2.5f));
                _myThreadObj.rotation = Quaternion.Euler(20f, Time.time * 80f, 0f);
                if (!_myThreadObj.gameObject.activeSelf) _myThreadObj.gameObject.SetActive(true);
            }
            else if (_myThreadObj != null && _myThreadObj.gameObject.activeSelf) _myThreadObj.gameObject.SetActive(false);

            while (_pileObjs.Count < _piles.Count)
            {
                var pile = new GameObject("YourDroppedThreads").transform;
                pile.SetParent(_minoRoot, false);
                for (int k = 0; k < 3; k++) MPart(PrimitiveType.Cylinder, pile, new Vector3((k - 1) * 0.3f, 0.12f, (k % 2) * 0.2f), new Vector3(0.24f, 0.12f, 0.24f), _minoThreadMat, Quaternion.Euler(90f, k * 50f, 0f));
                _pileObjs.Add(pile);
            }
            for (int i = 0; i < _pileObjs.Count; i++)
            {
                bool show = i < _piles.Count && runner;
                if (_pileObjs[i].gameObject.activeSelf != show) _pileObjs[i].gameObject.SetActive(show);
                if (!show) continue;
                SetLayerAll(_pileObjs[i].gameObject, _world.universes.universes[_piles[i].dim].layer);
                _pileObjs[i].position = MazeOf(_piles[i].dim).CellCenter(_piles[i].cell);
            }
        }

        /// <summary>A caged player's figure stands in their cage (seen from every dimension). True if handled.</summary>
        bool MinoGhost(RacePlayer p)
        {
            if (!Settings.IsMinotaur || p.cagedAt < 0f || p.left || p.ghost == null) return false;
            if (!p.ghost.gameObject.activeSelf) p.ghost.gameObject.SetActive(true);
            p.ghost.SetPositionAndRotation(CageSlotOf(p), Quaternion.Euler(0f, 180f, 0f));
            var remote = p.ghost.GetComponent<RemoteRunner>();
            if (remote != null) remote.IsMoving = false;
            return true;
        }

        /// <summary>For the maps: your thread and dropped piles on this dimension's map.</summary>
        public static void ThreadsOnMap(int dim, List<(Vector2Int cell, bool pile)> into)
        {
            into.Clear();
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !s.Settings.IsMinotaur) return;
            var me = s.LocalPlayer;
            if (me == null || me.id == s._minoId || me.cagedAt >= 0f || me.escapedAt >= 0f) return;
            if (s._threadDim == dim) into.Add((s._threadCell, false));
            foreach (var pl in s._piles) if (pl.dim == dim) into.Add((pl.cell, true));
        }

        // ---------------- The end ----------------

        /// <summary>
        /// Theseus (first runner out), Beast of the Labyrinth (every runner caged, nobody out), The Great
        /// Escape (every runner out, you among them) and Ariadne (3 rescues in a game), all with 3+ real
        /// players, not private.
        /// </summary>
        void MinotaurResults()
        {
            SetMember(FinishedKey, "1");
            var me = LocalPlayer;
            if (me == null) return;
            bool counts = CountsForArcadeTitles;
            float first = float.MaxValue;
            foreach (var p in Players) if (p.escapedAt >= 0f) first = Mathf.Min(first, p.escapedAt);
            bool theseus = counts && me.escapedAt >= 0f && me.escapedAt <= first;
            bool mino = me.id == _minoId;
            bool beast = counts && mino && MinoEscapedCount == 0 && MinoFreeCount == 0 && MinoCagedCount > 0;
            int runners = 0;
            foreach (var p in Players) if (p.id != _minoId && !p.left) runners++;
            bool greatEscape = counts && me.escapedAt >= 0f && runners > 0 && MinoEscapedCount >= runners;
            PlayerStats.RecordMinotaurRound(theseus, beast, greatEscape, me.rescues, counts);
        }

        /// <summary>0 escaped, 1 the Minotaur, 2 still free at the end (not out, not caged), 3 caged, 4 left (user's rule, 2026-11-24).</summary>
        static int MinoRank(RacePlayer p, ulong mino) => p.left ? 4 : p.escapedAt >= 0f ? 0 : p.id == mino ? 1 : p.cagedAt >= 0f ? 3 : 2;

        float MinoTimeFree(RacePlayer p) => p.cagedAt >= 0f ? p.lastCaughtAt : Mathf.Min(RaceTime, MinoMaxTime);

        /// <summary>Escaped (first out first, each rescue counting 20 s sooner), the Minotaur, runners still free, then the caged; free and caged each by threads, rescues, then how long they stayed free.</summary>
        List<RacePlayer> MinotaurStandings()
        {
            var list = new List<RacePlayer>(Players);
            list.Sort((a, b) =>
            {
                int ra = MinoRank(a, _minoId), rb = MinoRank(b, _minoId);
                if (ra != rb) return ra.CompareTo(rb);
                if (ra == 0) { int e = MinoEscapeScore(a).CompareTo(MinoEscapeScore(b)); if (e != 0) return e; }
                if (ra == 2 || ra == 3)
                {
                    if (a.threads != b.threads) return b.threads.CompareTo(a.threads);
                    if (a.rescues != b.rescues) return b.rescues.CompareTo(a.rescues);
                    int c = MinoTimeFree(b).CompareTo(MinoTimeFree(a));
                    if (c != 0) return c;
                }
                return a.id.CompareTo(b.id);
            });
            return list;
        }

        bool MinoSamePlace(RacePlayer a, RacePlayer b)
        {
            int ra = MinoRank(a, _minoId);
            if (ra != MinoRank(b, _minoId)) return false;
            if (ra == 0) return Mathf.Abs(MinoEscapeScore(a) - MinoEscapeScore(b)) < 0.05f;
            if (ra == 1) return false;
            if (ra == 4) return true;
            return a.threads == b.threads && a.rescues == b.rescues && Mathf.Abs(MinoTimeFree(a) - MinoTimeFree(b)) < 0.05f;
        }

        void MinotaurCleanupObjects()
        {
            if (_minoRoot != null) Object.Destroy(_minoRoot.gameObject);
            _minoRoot = null; _myThreadObj = null;
            _pileObjs.Clear(); _levers.Clear(); _doors.Clear(); _scentObjs.Clear();
            if (_cageFigure != null) { RunnerLibrary.ReleaseOwned(_cageFigure); Object.Destroy(_cageFigure.gameObject); _cageFigure = null; }
            var cam = _title != null ? _title.followCamera : null;
            if (_wasCaged && cam != null && _cameraTarget != null) { cam.target = _cameraTarget; _cameraTarget = null; }
            _wasCaged = false;
        }

        void MinotaurCleanup()
        {
            MinotaurCleanupObjects();
            foreach (var m in _minoMats) if (m != null) Object.Destroy(m);
            _minoMats.Clear();
            _minoGold = _minoIron = _minoWood = _minoBronze = _minoThreadMat = null;
            _minoOver = false;
            _minoId = 0;
            _broken.Clear(); _brokenApplied.Clear();
            _minoShiftDim = -1;
            MinoActionHint = "";
            if (_world != null) _world.mover.paceBonus = 0f;
            _holdKind = 0;
            _threadPings.Clear(); _scent.Clear(); _botHold.Clear();
            _scentMat = null; // (destroyed with the other materials above)
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a game of The Minotaur with bots and no network. youAreMinotaur: -1 as the seed picks, 0 a runner, 1 the Minotaur.</summary>
        public void TestMinotaur(int bots, int botSeed = 6161, int youAreMinotaur = -1)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.MinotaurPool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
            if (youAreMinotaur == 1) { _minoId = 99; ApplyMinoRole(); }
            else if (youAreMinotaur == 0 && _minoId == 99) { var b = Players.Find(p => p.isBot); if (b != null) { _minoId = b.id; ApplyMinoRole(); } }
        }

        /// <summary>Test only: put this player in a cage now.</summary>
        public void TestCage(RacePlayer p) { if (MinoFree(p)) { p.cagedAt = RaceTime; p.lastCaughtAt = RaceTime; p.catches++; } }

        /// <summary>Test only: give yourself threads.</summary>
        public void TestThreads(int n) { var me = LocalPlayer; if (me != null) me.threads = Mathf.Clamp(n, 0, MinoThreadsToEscape); }

        /// <summary>Test only: the cells of the levers and doors, and which work in each dimension.</summary>
        public string TestMinoLayout()
        {
            var sb = new System.Text.StringBuilder();
            for (int s = 0; s < 4; s++) sb.Append($"{MinoSideNames[s]}: lever {_leverCell[s]} exit {_exitCell[s]}\n");
            for (int d = 0; d < _leverSide.Length; d++) sb.Append($"dim{d + 1}: lever {MinoSideNames[_leverSide[d]]}, door {MinoSideNames[_exitSide[d]]}\n");
            sb.Append($"cage slots {_cageSlots.Count}");
            return sb.ToString();
        }
    }
}
