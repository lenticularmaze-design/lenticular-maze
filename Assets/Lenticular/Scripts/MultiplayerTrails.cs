using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Trails (Multiplayer Arcade). A Large open arena (no walls), 9 dimensions, any shape.
    /// - Everyone starts on a random tile, spread out. As you move you leave a trail behind you, in
    ///   the dimension you left it in: the last 10 tiles you've been on, plus 5 for every takedown.
    /// - 3 lives. Running into anyone's trail (yours too), or into another runner, costs a life;
    ///   so does shifting into a dimension where a trail covers your tile. Losing a life to someone
    ///   else's trail is a takedown for them (their trail grows by 5). After every lost life your
    ///   trail is gone and you're put back on a safe tile with room to move every way.
    /// - From 3:00 (user's rule) a dimension collapses every 20 seconds, as in Collapse (its map flashes red for
    ///   the 5 seconds before). Caught in it: a life lost, and back on a safe tile in another.
    /// - Out of lives, you're out and watch. Last one with lives left wins; 10 minutes at most.
    ///   Places: still in first (more takedowns, then more lives, first), then by how long each
    ///   lasted, every takedown counting as 20 s longer.
    /// Every computer builds everyone's trail from where they're seen to be. Each player's own game
    /// decides their crashes (it knows exactly where they went) and tells everyone (member data:
    /// lives left, when they went out, and who caused each crash); the host does the same for the
    /// bots (lobby data) and calls the end.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const int TrailsStartTail = 10, TrailsPerTakedown = 5, TrailsLives = 3;
        public const float TrailsCollapseFrom = 180f, TrailsCollapseEvery = 20f, TrailsMaxTime = 600f;   // (Trails keeps 20 s between collapses)
        /// <summary>Each takedown counts as lasting this many seconds longer, for placing.</summary>
        public const float TrailsTakedownCredit = 20f;

        const string TrailsKey = "trl";      // lobby: "<round>|<over>|<bot id>:<lives>:<out at>:<killer;killer...>,..."
        const string TrailsMeKey = "trlme";  // member: "<round>|<lives>|<out at>|<killer;killer...>"

        bool _trOver;
        int _trSize, _trPer;
        // Each player's trail: tiles (dimension * per + y * size + x), oldest first.
        readonly Dictionary<ulong, LinkedList<int>> _trTrail = new Dictionary<ulong, LinkedList<int>>();
        readonly Dictionary<int, ulong> _trOwner = new Dictionary<int, ulong>();   // tile -> whose trail it is
        readonly Dictionary<ulong, int> _trHead = new Dictionary<ulong, int>();    // where each runner was last seen
        readonly Dictionary<ulong, float> _trSkill = new Dictionary<ulong, float>(); // each bot's skill this round (host)
        readonly HashSet<ulong> _trMoved = new HashSet<ulong>();                     // runners whose tile changed this frame
        // Who caused each of a player's crashes (0: nobody, e.g. a collapse or running into a runner).
        readonly Dictionary<ulong, List<ulong>> _trDeaths = new Dictionary<ulong, List<ulong>>();
        string _trPublished = "", _trMePublished = "";
        float _trPublishedAt;
        System.Random _trRng;

        Transform _trRoot;
        // The light walls: one piece per joined pair of trail tiles (key: from tile, to tile), and one
        // per runner from their newest trail tile to where they are now (it follows them as they move).
        readonly Dictionary<long, Transform> _trSegs = new Dictionary<long, Transform>();
        readonly Dictionary<ulong, Transform> _trHeadSegs = new Dictionary<ulong, Transform>();
        readonly Dictionary<ulong, Transform> _trNeckSegs = new Dictionary<ulong, Transform>(); // (newest trail tile to the head)
        readonly Dictionary<ulong, (Material wall, Material edge)> _trMats = new Dictionary<ulong, (Material, Material)>();

        /// <summary>Seconds you can be stopped against the arena edge (in total, turning included) before it costs a life (room for a laggy connection).</summary>
        public const float TrailsEdgeGrace = 2f;
        /// <summary>After a lost life you stand still on your safe tile until you steer, or this many seconds pass.</summary>
        public const float TrailsRespawnWait = 2f;

        float _trEdgeTime;          // how long you've been stopped against the edge (resets once you take a step)
        float _trRespawnAt = -1f;   // when you last started again (unscaled), while still waiting to go; -1 running

        public float TrailsEdgeTime => _trEdgeTime;
        /// <summary>Waiting on your safe tile after a lost life: seconds until you set off anyway, or -1.</summary>
        public float TrailsWaitLeft => _trRespawnAt < 0f ? -1f : Mathf.Max(0f, TrailsRespawnWait - (Time.time - _trRespawnAt));

        /// <summary>A Trails race is on: runners never stop (see <see cref="CardinalMover.autoRun"/>).</summary>
        public static bool TrailsAutoRun
        {
            get
            {
                var s = Instance;
                return s != null && s.State == SessionState.Racing && s.Settings.IsTrails && s._trPer != 0 && s._started && !s._trOver;
            }
        }

        public bool TrailsOver => _trOver;
        /// <summary>How long this player's trail is (10, plus 5 per takedown).</summary>
        public static int TailLength(RacePlayer p) => TrailsStartTail + TrailsPerTakedown * Mathf.Max(0, p.takedowns);
        public float TrailsCollapseIn => Mathf.Max(0f, TrailsCollapseFrom - RaceTime);
        public float TrailsTimeLeft => Mathf.Max(0f, TrailsMaxTime - RaceTime);

        int TrKey(int dim, Vector2Int c) => dim * _trPer + c.y * _trSize + c.x;
        int TrDim(int key) => key / _trPer;
        Vector2Int TrCell(int key) { int i = key % _trPer; return new Vector2Int(i % _trSize, i / _trSize); }

        /// <summary>
        /// Trails' anti-U-turn: true if turning to face this way would point you straight back into
        /// your own trail (the tile you just came from, in this dimension). Only in Trails; any other
        /// mode always allows the turn.
        /// </summary>
        public static bool TrailsBlocksTurn(Vector2Int cell, Cardinal dir)
        {
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !s.Settings.IsTrails || s._trPer == 0) return false;
            var me = s.LocalPlayer;
            if (me == null || !StillIn(me) || !s._trTrail.TryGetValue(me.id, out var list)) return false;
            var ahead = cell + dir.Step();
            if (ahead.x < 0 || ahead.y < 0 || ahead.x >= s._trSize || ahead.y >= s._trSize) return false;
            int key = s.TrKey(s._world.universes.Current, ahead);
            // (The tile you've just come from may not have joined your trail yet this frame: it's still your head.)
            return (list.Count > 0 && list.Last.Value == key) || (s._trHead.TryGetValue(me.id, out int head) && head == key);
        }

        /// <summary>For the maps: every trail tile in this dimension, in its owner's colour.</summary>
        public static void TrailsOnMap(int dim, List<(Vector2Int cell, Color color)> into)
        {
            into.Clear();
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !s.Settings.IsTrails || s._trPer == 0) return;
            foreach (var kv in s._trOwner)
            {
                if (s.TrDim(kv.Key) != dim) continue;
                var p = s.Players.Find(x => x.id == kv.Value);
                if (p != null) into.Add((s.TrCell(kv.Key), p.color));
            }
        }

        // ---------------- Start ----------------

        void TrailsBegin(long seed)
        {
            TrailsCleanupObjects();
            _trOver = false;
            _trTrail.Clear(); _trOwner.Clear(); _trHead.Clear(); _trDeaths.Clear(); _trSkill.Clear();
            _trPublished = _trMePublished = "";
            _trPublishedAt = 0f;
            _trEdgeTime = 0f;
            _trRespawnAt = -1f;
            _outSeen.Clear();
            _infBots.Clear();
            InfectedFeed.Clear();
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 977));
            _trRng = new System.Random(unchecked((int)seed * 31 + _round));
            SetMember(TrailsMeKey, "");

            var u = _world.universes;
            var maze = u.universes[0].maze;
            _trSize = maze.size;
            _trPer = _trSize * _trSize;
            int dims = Mathf.Max(1, u.ActiveCount);

            // The collapse order (from the seed, so every computer agrees): all but one dimension.
            _collapseOrder.Clear();
            _collapsedCount = 0;
            _collapsedMask = 0;
            var order = new List<int>();
            for (int d = 0; d < dims; d++) order.Add(d);
            var crng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ 0x7A11));
            for (int i = order.Count - 1; i > 0; i--) { int j = crng.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            for (int i = 0; i < dims - 1; i++) _collapseOrder.Add(order[i]);

            var spots = Spawns(maze, Players.Count, dims, seed);
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.cell = spots[i].cell;
                p.dimension = spots[i].dim;
                p.facing = MazeWorld.ArcadeStartFacing(MazeOf(p.dimension), p.cell); // (everyone runs from GO: face open space)
                p.outAt = -1f;
                p.lives = TrailsLives;
                p.takedowns = 0;
                _trDeaths[p.id] = new List<ulong>();
                _trTrail[p.id] = new LinkedList<int>();
                if (p.isLocal) _world.UseArcadeStart(p.cell, p.dimension);
            }
        }

        // ---------------- Each frame ----------------

        void TrailsUpdate()
        {
            var me = LocalPlayer;
            if (me != null && StillIn(me)) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; me.facing = _world.mover.Facing; }
            bool authority = !InSteamLobby || IsHost;
            float t = RaceTime;

            // Collapses, from 3:00.
            if (_started)
                while (_collapsedCount < _collapseOrder.Count && t >= CollapseTime(_collapsedCount))
                {
                    int d = _collapseOrder[_collapsedCount++];
                    _collapsedMask |= 1 << d;
                    TrailsOnCollapse(d);
                }

            // Crashes reported by the others (their games), and by the host for the bots.
            ReadTrailsMembers();
            if (!authority) ReadTrails();

            // Everyone's trail, from where they are now.
            if (_started && !_trOver)
            {
                _trMoved.Clear();
                foreach (var p in Players)
                {
                    if (StillIn(p)) TrackHead(p);
                    else ClearTrail(p);
                }

                // Your own crash: your game decides it.
                if (me != null && StillIn(me) && !_localFinished && _trMoved.Contains(me.id))
                {
                    var hit = Crash(me);
                    if (hit.HasValue) LocalLoseLife(hit.Value);
                }
                // The bots' crashes (the host's game decides them): the same rule as yours, checked as each
                // reaches a tile centre. (Without this a bot could run on through a tile that became a trail
                // as it stepped in: the one a runner was walking out of.)
                if (authority)
                    foreach (var p in Players)
                    {
                        if (!p.isBot || !StillIn(p) || !_trMoved.Contains(p.id)) continue;
                        var hit = Crash(p);
                        if (hit.HasValue) BotLoseLife(p, hit.Value);
                    }
                AutoRunAndEdge(me);
                if (authority) TrailsBotsUpdate(t);
            }

            // Takedowns: whose trail caused each crash.
            foreach (var p in Players) p.takedowns = 0;
            foreach (var kv in _trDeaths)
                foreach (ulong k in kv.Value)
                {
                    if (k == 0 || k == kv.Key) continue;
                    var killer = Players.Find(x => x.id == k);
                    if (killer != null) killer.takedowns++;
                }
            foreach (var p in Players) TrimTrail(p);

            if (authority && _started && !_trOver && ((Players.Count >= 2 && PlayersStillIn <= 1) || PlayersStillIn == 0 || t >= TrailsMaxTime)) _trOver = true;
            if (InSteamLobby && t >= TrailsMaxTime + 3f) _trOver = true;
            if (authority) PublishTrails();
            PublishMyTrails();

            NoteTrailsOuts();
            if (me != null && me.outAt >= 0f && !_localFinished) LocalOut();
            if (_localFinished && _world.mover.inputEnabled) _world.SetControls(false);

            UpdateTrailObjects();
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        /// <summary>
        /// You always run: the runner walks on by itself and you steer. After a lost life you wait on
        /// your safe tile until you steer (or 2 s). Stopped against the arena edge, a clock runs; it
        /// keeps counting through turns (turning back and forth in a corner doesn't reset it) and only
        /// resets once you take a step. At 2 s it costs a life.
        /// </summary>
        void AutoRunAndEdge(RacePlayer me)
        {
            var mover = _world.mover;
            bool running = me != null && StillIn(me) && !_localFinished;
            if (_trRespawnAt >= 0f && (Time.time - _trRespawnAt >= TrailsRespawnWait || mover.LastPressAt > _trRespawnAt))
                _trRespawnAt = -1f;
            mover.autoRun = running && _trRespawnAt < 0f;

            if (!mover.autoRun || mover.IsMoving) { _trEdgeTime = 0f; return; }
            _trEdgeTime += Time.deltaTime;
            if (_trEdgeTime >= TrailsEdgeGrace) LocalLoseLife(0, edge: true);
        }

        /// <summary>
        /// This runner's tile now: if it changed, the tile they left joins their trail (in the dimension
        /// they left it in). A jump of a few tiles in a straight line (a late message) fills the tiles
        /// between; anything else (a respawn) starts afresh.
        /// </summary>
        void TrackHead(RacePlayer p)
        {
            if (!_trTrail.ContainsKey(p.id)) _trTrail[p.id] = new LinkedList<int>();
            // Momentum: the head is the last tile CENTRE the runner reached, not the tile they're stepping
            // towards. A tile is theirs from when they get through its centre; it joins their trail once
            // they reach the next one. So between two runners crossing one tile, whoever got through its
            // centre first owns it, and the other runs into them when they reach it.
            var at = LastCentreOf(p);
            if (at.x < 0 || at.y < 0 || at.x >= _trSize || at.y >= _trSize) return;
            int now = TrKey(p.dimension, at);
            if (!_trHead.TryGetValue(p.id, out int was)) { _trHead[p.id] = now; return; }
            if (was == now) return;
            _trMoved.Add(p.id);
            _trHead[p.id] = now;
            int wd = TrDim(was);
            var wc = TrCell(was);
            if (wd == p.dimension)
            {
                int dx = at.x - wc.x, dy = at.y - wc.y, n = Mathf.Abs(dx) + Mathf.Abs(dy);
                if (n > 1 && (dx == 0 || dy == 0) && n <= 4)
                {
                    // Missed a tile or two (a late message): they went through the ones between.
                    var step = new Vector2Int(System.Math.Sign(dx), System.Math.Sign(dy));
                    for (var c = wc; c != at; c += step) AddTrail(p, TrKey(wd, c));
                    return;
                }
                if (n > 1) return; // (a respawn, or too far to guess: start afresh)
            }
            AddTrail(p, was);
        }

        void AddTrail(RacePlayer p, int key)
        {
            if (_collapsedMask != 0 && (_collapsedMask & (1 << TrDim(key))) != 0) return;
            _trTrail[p.id].AddLast(key);
            _trOwner[key] = p.id;
            TrimTrail(p);
        }

        void TrimTrail(RacePlayer p)
        {
            if (!_trTrail.TryGetValue(p.id, out var list)) return;
            int max = TailLength(p);
            while (list.Count > max)
            {
                int k = list.First.Value;
                list.RemoveFirst();
                if (_trOwner.TryGetValue(k, out ulong o) && o == p.id) _trOwner.Remove(k);
            }
        }

        void ClearTrail(RacePlayer p)
        {
            if (_trTrail.TryGetValue(p.id, out var list))
            {
                foreach (int k in list) if (_trOwner.TryGetValue(k, out ulong o) && o == p.id) _trOwner.Remove(k);
                list.Clear();
            }
            _trHead.Remove(p.id);
        }

        /// <summary>
        /// Has this runner just run into something (checked as they reach a tile centre)? The trail's
        /// owner, or null. Reaching a centre another runner got through first (they're on it, or walking
        /// out of it) is running into them: their takedown, like hitting their trail.
        /// </summary>
        ulong? Crash(RacePlayer p)
        {
            if (!_trHead.TryGetValue(p.id, out int head)) return null;
            if (_trOwner.TryGetValue(head, out ulong owner)) return owner;
            foreach (var o in Players)
            {
                if (o == p || !StillIn(o) || !_trHead.TryGetValue(o.id, out int oh) || oh != head) continue;
                // Two through one centre: whoever got there last (us, this frame) ran into the other.
                return o.id;
            }
            return null;
        }

        /// <summary>A tile nobody can be on: off the arena, in a collapsed dimension, a trail or a runner.</summary>
        bool TrBlocked(int dim, Vector2Int c, RacePlayer self)
        {
            if (c.x < 0 || c.y < 0 || c.x >= _trSize || c.y >= _trSize || !MazeOf(dim).IsActive(c)) return true;
            if ((_collapsedMask & (1 << dim)) != 0) return true;
            int k = TrKey(dim, c);
            if (_trOwner.ContainsKey(k)) return true;
            foreach (var o in Players)
            {
                if (o == self || !StillIn(o)) continue;
                if (o.dimension == dim && o.cell == c) return true;
                // (The tile a runner is walking out of: it joins their trail as they reach the next centre.)
                if (_trHead.TryGetValue(o.id, out int oh) && oh == k) return true;
            }
            return false;
        }

        /// <summary>
        /// Somewhere safe to start again: an open tile in a dimension still standing, as far as
        /// possible from every trail and runner there, with room to move every way (picked at random
        /// among the best few).
        /// </summary>
        (Vector2Int cell, int dim, Cardinal facing) SafeSpot(RacePlayer self)
        {
            int dims = Mathf.Max(1, _world.universes.ActiveCount);
            var best = new List<(Vector2Int c, int d, int score)>();
            for (int d = 0; d < dims; d++)
            {
                if ((_collapsedMask & (1 << d)) != 0) continue;
                // (The near dimension's trails and runners, once.)
                var near = new List<Vector2Int>();
                foreach (var kv in _trOwner) if (TrDim(kv.Key) == d) near.Add(TrCell(kv.Key));
                foreach (var o in Players) if (o != self && StillIn(o) && o.dimension == d) near.Add(o.cell);
                var maze = MazeOf(d);
                for (int y = 0; y < _trSize; y++)
                for (int x = 0; x < _trSize; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (!maze.IsActive(c) || TrBlocked(d, c, self)) continue;
                    // Room every way: the 4 tiles round it open.
                    bool room = true;
                    foreach (var dir in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                        if (TrBlocked(d, c + dir.Step(), self)) { room = false; break; }
                    if (!room) continue;
                    int dist = 12;
                    foreach (var q in near) dist = Mathf.Min(dist, Mathf.Abs(q.x - c.x) + Mathf.Abs(q.y - c.y));
                    best.Add((c, d, dist * 10 + _trRng.Next(10)));
                }
            }
            if (best.Count == 0)
            {
                // Nowhere with room (shouldn't happen): any open tile.
                for (int d = 0; d < dims; d++)
                    if ((_collapsedMask & (1 << d)) == 0)
                        for (int i = 0; i < _trPer; i++) { var c = new Vector2Int(i % _trSize, i / _trSize); if (!TrBlocked(d, c, self)) return (c, d, Cardinal.North); }
                return (self.cell, self.dimension, Cardinal.North);
            }
            best.Sort((a, b) => b.score.CompareTo(a.score));
            var pick = best[_trRng.Next(Mathf.Min(6, best.Count))];
            // Facing the longest open run.
            Cardinal face = Cardinal.North;
            int longest = -1;
            foreach (var dir in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
            {
                int n = 0;
                for (var c = pick.c + dir.Step(); n < 30 && !TrBlocked(pick.d, c, self); c += dir.Step()) n++;
                if (n > longest) { longest = n; face = dir; }
            }
            return (pick.c, pick.d, face);
        }

        /// <summary>You crashed: a life gone (out at none left), your trail gone, back on a safe tile.</summary>
        void LocalLoseLife(ulong killer, bool edge = false)
        {
            var me = LocalPlayer;
            if (me == null || !StillIn(me)) return;
            float t = RaceTime;
            _trEdgeTime = 0f;
            me.lives--;
            if (!_trDeaths.TryGetValue(me.id, out var list)) _trDeaths[me.id] = list = new List<ulong>();
            list.Add(killer);
            ClearTrail(me);
            var red = new Color(1f, 0.45f, 0.35f);
            var by = killer != 0 && killer != me.id ? Players.Find(x => x.id == killer) : null;
            ArcadeSfx.Play(ArcadeSfx.Sound.Smash, 0.8f, 1.1f);
            if (me.lives <= 0)
            {
                me.outAt = t;
                InfectedFeed.Add((by != null ? Loc.F($"You hit {by.name}'s trail. You're out!") : edge ? Loc.T("You ran into the edge. You're out!") : Loc.T("You crashed. You're out!"), red, Time.unscaledTime));
                PublishMyTrails();
                return;
            }
            // (Each case a whole line, with one life left or several.)
            bool one = me.lives == 1;
            InfectedFeed.Add((by != null ? (one ? Loc.F($"You hit {by.name}'s trail!  {me.lives} life left") : Loc.F($"You hit {by.name}'s trail!  {me.lives} lives left"))
                : killer == me.id ? (one ? Loc.F($"You hit your own trail!  {me.lives} life left") : Loc.F($"You hit your own trail!  {me.lives} lives left"))
                : edge ? (one ? Loc.F($"You ran into the edge!  {me.lives} life left") : Loc.F($"You ran into the edge!  {me.lives} lives left"))
                : (one ? Loc.F($"You crashed!  {me.lives} life left") : Loc.F($"You crashed!  {me.lives} lives left")), red, Time.unscaledTime));
            var (cell, dim, face) = SafeSpot(me);
            if (_world.universes.Current != dim) _world.universes.SnapTo(dim);
            _world.mover.ResetTo(cell, face);
            me.cell = cell; me.dimension = dim; me.facing = face;
            _trHead[me.id] = TrKey(dim, cell);
            _trRespawnAt = Time.time; // (stand still here until you steer, or 2 s)
            _world.mover.autoRun = false;
            PublishMyTrails();
        }

        /// <summary>A dimension has gone: anyone in it loses a life and starts again somewhere safe.</summary>
        void TrailsOnCollapse(int d)
        {
            var red = new Color(1f, 0.42f, 0.32f);
            InfectedFeed.Add((Loc.F($"Dimension {d + 1} collapsed!"), red, Time.unscaledTime));
            // Its trails go with it.
            var gone = new List<int>();
            foreach (var kv in _trOwner) if (TrDim(kv.Key) == d) gone.Add(kv.Key);
            foreach (int k in gone) _trOwner.Remove(k);
            foreach (var kv in _trTrail) { var n = kv.Value.First; while (n != null) { var next = n.Next; if (TrDim(n.Value) == d) kv.Value.Remove(n); n = next; } }

            var me = LocalPlayer;
            if (_started && !_trOver && me != null && StillIn(me) && _world.universes.Current == d) LocalLoseLife(0);
            if (!InSteamLobby || IsHost)
                foreach (var p in Players)
                    if (p.isBot && StillIn(p) && p.dimension == d) BotLoseLife(p, 0);
        }

        void NoteTrailsOuts()
        {
            foreach (var p in Players)
            {
                if (p.outAt < 0f || !_outSeen.Add(p.id) || p.isLocal) continue;
                InfectedFeed.Add((Loc.F($"{p.name} is out of lives!"), new Color(1f, 0.6f, 0.4f), Time.unscaledTime));
            }
        }

        // ---------------- What you see ----------------

        // The light wall's shape, as parts of a tile: tall and thin, with a brighter edge along the top.
        const float TrWallHeight = 0.55f, TrWallThick = 0.07f, TrEdgeThick = 0.085f, TrEdgeHeight = 0.04f;

        /// <summary>
        /// Every trail as a solid wall of light in its owner's colour: see-through and glowing, with a
        /// bright edge along the top, running unbroken through the middle of its tiles (each piece
        /// reaches a little past its ends, so corners join with no gaps), and on from the newest tile
        /// to the runner's back as they move. Each is seen only in its own dimension. (The maps still
        /// show the tiles.)
        /// </summary>
        void UpdateTrailObjects()
        {
            if (_trRoot == null) _trRoot = new GameObject("Trails").transform;
            var want = new HashSet<long>();
            foreach (var p in Players)
            {
                if (!_trTrail.TryGetValue(p.id, out var list) || list.Count == 0) continue;
                int prev = -1;
                for (var n = list.First; n != null; n = n.Next)
                {
                    int k = n.Value;
                    // Joined to the one before (same dimension, next door), or a short post on its own.
                    bool joined = prev >= 0 && TrDim(prev) == TrDim(k) && Adjacent(TrCell(prev), TrCell(k));
                    bool joinsNext = n.Next != null && TrDim(n.Next.Value) == TrDim(k) && Adjacent(TrCell(n.Next.Value), TrCell(k));
                    if (joined) Seg(p, ((long)prev << 32) | (uint)k, prev, k, want);
                    else if (!joinsNext) Seg(p, ((long)k << 32) | (uint)k, k, k, want);
                    prev = k;
                }
            }
            var stale = new List<long>();
            foreach (var kv in _trSegs) if (!want.Contains(kv.Key)) stale.Add(kv.Key);
            foreach (long key in stale) { if (_trSegs[key] != null) Object.Destroy(_trSegs[key].gameObject); _trSegs.Remove(key); }

            // From each runner's newest trail tile to the last centre they reached (their head: not trail
            // yet), and from there to their back, following them smoothly.
            foreach (var p in Players)
            {
                _trHeadSegs.TryGetValue(p.id, out var hs);
                _trNeckSegs.TryGetValue(p.id, out var neck);
                Vector3 at = default;
                _trTrail.TryGetValue(p.id, out var list);
                int last = list != null && list.Count > 0 ? list.Last.Value : -1;
                int head = _trHead.TryGetValue(p.id, out int h) ? h : last;
                int dimNow = p.isLocal ? _world.universes.Current : p.dimension;
                bool show = StillIn(p) && head >= 0 && TrDim(head) == dimNow && RunnerFloorPosition(p, out at);
                if (show)
                {
                    var from = MazeOf(TrDim(head)).CellCenter(TrCell(head));
                    float gap = new Vector2(at.x - from.x, at.z - from.z).magnitude;
                    show = gap <= MazeOf(TrDim(head)).cellSize * 1.6f;   // (next door: a respawn or shift breaks it)
                }
                bool showNeck = show && last >= 0 && last != head && TrDim(last) == TrDim(head) && Adjacent(TrCell(last), TrCell(head));
                if (!showNeck) { if (neck != null) neck.gameObject.SetActive(false); }
                else
                {
                    if (neck == null) { neck = NewWall(p, TrDim(head)); _trNeckSegs[p.id] = neck; }
                    neck.gameObject.SetActive(true);
                    SetLayer(neck, _world.universes.universes[TrDim(head)].layer);
                    var maze = MazeOf(TrDim(head));
                    PlaceWall(neck, maze.CellCenter(TrCell(last)), maze.CellCenter(TrCell(head)), maze.cellSize);
                }
                if (!show) { if (hs != null) hs.gameObject.SetActive(false); continue; }
                if (hs == null) { hs = NewWall(p, TrDim(head)); _trHeadSegs[p.id] = hs; }
                hs.gameObject.SetActive(true);
                SetLayer(hs, _world.universes.universes[TrDim(head)].layer);
                PlaceWall(hs, MazeOf(TrDim(head)).CellCenter(TrCell(head)), at, MazeOf(TrDim(head)).cellSize);
            }
        }

        static bool Adjacent(Vector2Int a, Vector2Int b) => Mathf.Abs(a.x - b.x) + Mathf.Abs(a.y - b.y) == 1;

        /// <summary>Where a runner stands now, on the floor (you: your runner; others: their figure).</summary>
        bool RunnerFloorPosition(RacePlayer p, out Vector3 at)
        {
            at = default;
            Transform t = p.isLocal ? _world.mover.transform : p.ghost;
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            at = t.position;
            return true;
        }

        /// <summary>A light wall between two trail tiles (built once, kept while both stay in the trail).</summary>
        void Seg(RacePlayer p, long key, int a, int b, HashSet<long> want)
        {
            want.Add(key);
            if (_trSegs.TryGetValue(key, out var have) && have != null) return;
            int dim = TrDim(a);
            var maze = MazeOf(dim);
            var wall = NewWall(p, dim);
            PlaceWall(wall, maze.CellCenter(TrCell(a)), maze.CellCenter(TrCell(b)), maze.cellSize);
            _trSegs[key] = wall;
        }

        /// <summary>A wall of light: the glowing see-through body and the bright edge on top.</summary>
        Transform NewWall(RacePlayer p, int dim)
        {
            if (!_trMats.TryGetValue(p.id, out var mats) || mats.wall == null)
            {
                var wallMat = new Material(_world.litShader);
                var c = p.color;
                wallMat.SetColor("_BaseColor", new Color(c.r, c.g, c.b, 0.38f));
                wallMat.SetFloat("_Smoothness", 0.9f);
                wallMat.EnableKeyword("_EMISSION");
                wallMat.SetColor("_EmissionColor", c * 0.7f);
                wallMat.SetFloat("_Surface", 1f);
                wallMat.SetFloat("_Blend", 0f);
                wallMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                wallMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                wallMat.SetFloat("_ZWrite", 0f);
                wallMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                wallMat.SetOverrideTag("RenderType", "Transparent");
                wallMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
                var edgeMat = new Material(_world.litShader);
                var bright = Color.Lerp(c, Color.white, 0.12f);
                edgeMat.SetColor("_BaseColor", bright);
                edgeMat.EnableKeyword("_EMISSION");
                edgeMat.SetColor("_EmissionColor", c * 1.5f);
                mats = (wallMat, edgeMat);
                _trMats[p.id] = mats;
            }
            var root = new GameObject(p.id.ToString()).transform;
            root.SetParent(_trRoot, false);
            foreach (var (name, mat) in new[] { ("Wall", mats.wall), ("Edge", mats.edge) })
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.Destroy(go.GetComponent<Collider>());
                go.name = name;
                go.transform.SetParent(root, false);
                var r = go.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
            SetLayer(root, _world.universes.universes[dim].layer);
            return root;
        }

        static void SetLayer(Transform t, int layer)
        {
            if (t.gameObject.layer == layer) return;
            t.gameObject.layer = layer;
            foreach (Transform c in t) c.gameObject.layer = layer;
        }

        /// <summary>Stretch a wall from a to b (on the floor), reaching its own thickness past each end so pieces join.</summary>
        static void PlaceWall(Transform wall, Vector3 a, Vector3 b, float cell)
        {
            a.y = b.y = 0f;
            var d = b - a;
            float len = d.magnitude;
            float thick = cell * TrWallThick, h = cell * TrWallHeight;
            wall.position = (a + b) * 0.5f;
            wall.rotation = len > 0.001f ? Quaternion.LookRotation(d / len, Vector3.up) : Quaternion.identity;
            wall.localScale = Vector3.one;
            var body = wall.GetChild(0);
            body.localPosition = new Vector3(0f, h * 0.5f, 0f);
            body.localScale = new Vector3(thick, h, len + thick);
            var edge = wall.GetChild(1);
            edge.localPosition = new Vector3(0f, h, 0f);
            edge.localScale = new Vector3(cell * TrEdgeThick, cell * TrEdgeHeight, len + cell * TrEdgeThick);
        }

        // ---------------- Lobby data ----------------

        static string Killers(List<ulong> list)
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < list.Count; i++) { if (i > 0) sb.Append(';'); sb.Append(list[i]); }
            return sb.ToString();
        }

        static List<ulong> ParseKillers(string s)
        {
            var list = new List<ulong>();
            if (string.IsNullOrEmpty(s)) return list;
            foreach (var part in s.Split(';')) if (ulong.TryParse(part, out ulong id)) list.Add(id);
            return list;
        }

        /// <summary>Your lives, when you went out and who caused each crash (member data).</summary>
        void PublishMyTrails()
        {
            var me = LocalPlayer;
            if (me == null || !InSteamLobby) return;
            _trDeaths.TryGetValue(me.id, out var list);
            string s = $"{_round}|{me.lives}|{me.outAt.ToString("0.##", CultureInfo.InvariantCulture)}|{Killers(list ?? new List<ulong>())}";
            if (s == _trMePublished) return;
            _trMePublished = s;
            SetMember(TrailsMeKey, s);
        }

        /// <summary>The other players' lives and crashes; a crash clears their trail (they've started again).</summary>
        void ReadTrailsMembers()
        {
            if (!InSteamLobby) return;
            foreach (var p in Players)
            {
                if (p.isLocal || p.isBot || p.left) continue;
                var f = MemberValue(p.id, TrailsMeKey).Split('|');
                if (f.Length < 4 || f[0] != _round.ToString()) continue;
                ApplyTrailsState(p, f[1], f[2], f[3]);
            }
        }

        void ApplyTrailsState(RacePlayer p, string lives, string outAt, string killers)
        {
            if (!int.TryParse(lives, out int l)) return;
            var list = ParseKillers(killers);
            _trDeaths.TryGetValue(p.id, out var had);
            if (had == null || list.Count > had.Count) { ClearTrail(p); _trDeaths[p.id] = list; }
            p.lives = l;
            if (float.TryParse(outAt, NumberStyles.Float, CultureInfo.InvariantCulture, out float o) && o >= 0f && p.outAt < 0f) p.outAt = o;
        }

        /// <summary>Host: the bots' lives and crashes, and whether it's over (lobby data).</summary>
        void PublishTrails()
        {
            if (!InSteamLobby) return;
            if (Time.unscaledTime - _trPublishedAt < 0.2f && !_trOver) return;
            var sb = new System.Text.StringBuilder().Append(_round).Append('|').Append(_trOver ? '1' : '0').Append('|');
            bool first = true;
            foreach (var p in Players)
            {
                if (!p.isBot) continue;
                if (!first) sb.Append(',');
                first = false;
                _trDeaths.TryGetValue(p.id, out var list);
                sb.Append(p.id).Append(':').Append(p.lives).Append(':').Append(p.outAt.ToString("0.##", CultureInfo.InvariantCulture)).Append(':').Append(Killers(list ?? new List<ulong>()));
            }
            string s = sb.ToString();
            if (s == _trPublished) return;
            _trPublished = s;
            _trPublishedAt = Time.unscaledTime;
            SetData(TrailsKey, s);
        }

        void ReadTrails()
        {
            var f = Data(TrailsKey).Split('|');
            if (f.Length < 3 || f[0] != _round.ToString()) return;
            if (f[1] == "1") _trOver = true;
            foreach (var part in f[2].Split(','))
            {
                var q = part.Split(':');
                if (q.Length != 4 || !ulong.TryParse(q[0], out ulong id)) continue;
                var p = Players.Find(x => x.isBot && x.id == id);
                if (p != null) ApplyTrailsState(p, q[1], q[2], q[3]);
            }
        }

        // ---------------- Bots (run by the host) ----------------

        /// <summary>Host: a bot crashed. Same as you: a life, its trail, and back somewhere safe (or out).</summary>
        void BotLoseLife(RacePlayer p, ulong killer)
        {
            if (!StillIn(p)) return;
            p.lives--;
            if (!_trDeaths.TryGetValue(p.id, out var list)) _trDeaths[p.id] = list = new List<ulong>();
            list.Add(killer);
            ClearTrail(p);
            if (_infBots.TryGetValue(p.id, out var b)) { b.moving = false; b.nextThink = Time.time + 0.8f + (float)_infRng.NextDouble() * 0.8f; } // (it waits on its safe tile a moment, as you do)
            if (p.lives <= 0) { p.outAt = RaceTime; return; }
            var (cell, dim, face) = SafeSpot(p);
            p.cell = cell; p.dimension = dim; p.facing = face;
            _trHead[p.id] = TrKey(dim, cell);
            var by = killer != 0 && killer != p.id ? Players.Find(x => x.id == killer) : null;
            if (by != null && by.isLocal) InfectedFeed.Add((Loc.F($"Takedown! {p.name} hit your trail."), new Color(0.5f, 1f, 0.6f), Time.unscaledTime));
        }

        /// <summary>How many open tiles a runner could reach from here in a few steps (room to keep moving).</summary>
        int TrRoom(int dim, Vector2Int from, RacePlayer self, int limit = 24)
        {
            var seen = new HashSet<Vector2Int> { from };
            var q = new Queue<Vector2Int>();
            q.Enqueue(from);
            while (q.Count > 0 && seen.Count < limit)
            {
                var c = q.Dequeue();
                foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                {
                    var n = c + d.Step();
                    if (seen.Contains(n) || TrBlocked(dim, n, self)) continue;
                    seen.Add(n);
                    q.Enqueue(n);
                }
            }
            return seen.Count;
        }

        /// <summary>
        /// Bots keep moving, heading for open space and away from trails; when boxed in they shift
        /// to a dimension with room here (and out of one about to collapse). Now and then one misjudges.
        /// </summary>
        void TrailsBotsUpdate(float t)
        {
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p.isBot || !StillIn(p)) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + (float)_infRng.NextDouble() * 0.15f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;

                // Each bot plays like a person of its own skill (0.35 sloppy .. 0.95 sharp). The more
                // takedowns it has, the cockier and sloppier it gets, so a runaway leader stays rare.
                if (!_trSkill.TryGetValue(p.id, out float skill)) _trSkill[p.id] = skill = 0.35f + 0.6f * (float)_infRng.NextDouble();
                float sloppy = (1f - skill) + 0.08f * Mathf.Max(0, p.takedowns);

                bool collapsing = NextCollapseDim == p.dimension && NextCollapseIn >= 0f && NextCollapseIn < 3f;
                // How far ahead it looks this step: sharp bots further, and now and then anyone glances too short.
                int look = _infRng.NextDouble() < 0.12 + 0.15 * sloppy ? 4 : Mathf.RoundToInt(6f + 18f * skill);
                // Hunting (cutting in front of the nearest runner): only some of the time, less when ahead.
                bool hunting = _infRng.NextDouble() < 0.6 * skill / (1f + 0.25f * Mathf.Max(0, p.takedowns));
                var options = new List<(Cardinal d, int score)>();
                foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                {
                    var n = p.cell + d.Step();
                    if (TrBlocked(p.dimension, n, p)) continue;
                    // Room to keep moving, a liking for straight lines, and (hunting) a pull toward cutting in
                    // front of the nearest runner in this dimension.
                    int hunt = 0;
                    if (hunting)
                    {
                        RacePlayer prey = null;
                        int preyDist = 9;
                        foreach (var o in Players)
                        {
                            if (o == p || !StillIn(o) || o.dimension != p.dimension) continue;
                            int dd = Mathf.Abs(o.cell.x - p.cell.x) + Mathf.Abs(o.cell.y - p.cell.y);
                            if (dd < preyDist) { preyDist = dd; prey = o; }
                        }
                        if (prey != null)
                        {
                            var ahead = prey.cell + prey.facing.Step() * 2;   // (just in front of them)
                            int before = Mathf.Abs(ahead.x - p.cell.x) + Mathf.Abs(ahead.y - p.cell.y);
                            int after = Mathf.Abs(ahead.x - n.x) + Mathf.Abs(ahead.y - n.y);
                            if (after < before) hunt = 10;
                        }
                    }
                    options.Add((d, TrRoom(p.dimension, n, p, look) * 4 + (d == p.facing ? 6 : 0) + hunt + _infRng.Next(14)));
                }
                options.Sort((x, y) => y.score.CompareTo(x.score));

                // A late reaction: it has to turn (a trail, a runner or the edge right ahead) and doesn't
                // in time, running straight into it, like a person who looked away for a moment.
                var straight = p.cell + p.facing.Step();
                if (TrBlocked(p.dimension, straight, p) && options.Count > 0 &&
                    _infRng.NextDouble() < Mathf.Min(0.12f, 0.006f + 0.025f * sloppy))
                {
                    ulong into = _trOwner.TryGetValue(TrKey(p.dimension, straight), out ulong owner) ? owner : 0;
                    BotLoseLife(p, into);
                    continue;
                }

                // Boxed in, or its dimension about to go: shift to one with room here (if it spots one in time).
                int roomAhead = options.Count > 0 ? TrRoom(p.dimension, p.cell + options[0].d.Step(), p, 8) : 0;
                if (collapsing || options.Count == 0 || roomAhead < 7)
                {
                    int bestDim = -1, bestRoom = options.Count > 0 && !collapsing ? roomAhead : -1;
                    bool spots = _infRng.NextDouble() > 0.3 * sloppy;
                    for (int d = 0; d < Mathf.Max(1, _world.universes.ActiveCount) && spots; d++)
                    {
                        if (d == p.dimension || TrBlocked(d, p.cell, p)) continue;
                        if (NextCollapseDim == d && NextCollapseIn >= 0f && NextCollapseIn < 6f) continue;
                        int room = TrRoom(d, p.cell, p, 8);
                        if (room > bestRoom) { bestRoom = room; bestDim = d; }
                    }
                    if (bestDim >= 0)
                    {
                        p.dimension = bestDim;
                        b.nextThink = now; // (shifting never stops it: it carries on from there next frame)
                        continue;
                    }
                }
                // Nowhere to go and nowhere to shift: it has to move, and crashes (into a trail if there's one).
                // And now and then a bot misjudges a turn and clips a trail beside it.
                if (options.Count == 0 || _infRng.NextDouble() < 0.006 + 0.02 * sloppy)
                {
                    // (Someone else's trail beside it if there is one: that's who it ran into. A blunder is
                    // only ever into someone else's trail; boxed in, it may be its own.)
                    ulong into = 0;
                    bool othersNear = false;
                    foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                        if (_trOwner.TryGetValue(TrKey(p.dimension, p.cell + d.Step()), out ulong o))
                        {
                            if (o != p.id) { into = o; othersNear = true; break; }
                            into = o;
                        }
                    if (options.Count == 0 || othersNear) { BotLoseLife(p, into); continue; }
                }
                var pick = options[0].d;
                // A misjudgement now and then: the second-best way.
                if (options.Count > 1 && _infRng.NextDouble() < 0.06 + 0.12 * sloppy) pick = options[1].d;
                var maze = MazeOf(p.dimension);
                float seconds = BotStepSeconds(p, pick, now, maze); // (momentum, like a player)
                p.cell += pick.Step();
                p.facing = pick;
                b.moving = true;
                b.stepEnds = now + seconds;
                b.nextThink = b.stepEnds; // (like you, a bot never stops: the next step follows straight on)
            }
        }

        // ---------------- The end ----------------

        /// <summary>
        /// How long someone lasted for placing (Trails): when they went out, plus 20 s for every
        /// takedown (as the Minotaur's rescues count for escaping sooner).
        /// </summary>
        public static float TrailsScore(RacePlayer p) => p.outAt + TrailsTakedownCredit * Mathf.Max(0, p.takedowns);

        /// <summary>
        /// Still in first (more takedowns, then more lives); then everyone who went out, longest-lasting first,
        /// each takedown counting as 20 s longer (<see cref="TrailsScore"/>); anyone who left last.
        /// </summary>
        List<RacePlayer> TrailsStandings()
        {
            var list = new List<RacePlayer>(Players);
            list.Sort((a, b) =>
            {
                if (a.left != b.left) return a.left ? 1 : -1;
                bool ia = a.outAt < 0f, ib = b.outAt < 0f;
                if (ia != ib) return ia ? -1 : 1;
                if (ia) return a.takedowns != b.takedowns ? b.takedowns.CompareTo(a.takedowns) : b.lives.CompareTo(a.lives);
                float sa = TrailsScore(a), sb = TrailsScore(b);
                return Mathf.Abs(sa - sb) >= 0.05f ? sb.CompareTo(sa) : 0;
            });
            return list;
        }

        bool TrailsSamePlace(RacePlayer a, RacePlayer b)
        {
            bool ia = a.outAt < 0f, ib = b.outAt < 0f;
            if (ia != ib) return false;
            return ia ? a.takedowns == b.takedowns && a.lives == b.lives : Mathf.Abs(TrailsScore(a) - TrailsScore(b)) < 0.05f;
        }

        /// <summary>Trailblazer: first place (not shared), against 3 or more real players, not in a private lobby.</summary>
        void TrailsResults()
        {
            SetMember(FinishedKey, "1");
            var me = LocalPlayer;
            if (me == null || !CountsForArcadeTitles) return;
            var list = TrailsStandings();
            if (list.Count > 0 && list[0] == me && (list.Count < 2 || !TrailsSamePlace(list[0], list[1]))) PlayerStats.RecordTrailsWin();
        }

        void TrailsCleanupObjects()
        {
            _trSegs.Clear();
            _trHeadSegs.Clear();
            _trNeckSegs.Clear();
            if (_trRoot != null) Object.Destroy(_trRoot.gameObject);   // (the walls are all under it)
            _trRoot = null;
            foreach (var kv in _trMats) { if (kv.Value.wall != null) Object.Destroy(kv.Value.wall); if (kv.Value.edge != null) Object.Destroy(kv.Value.edge); }
            _trMats.Clear();
        }

        void TrailsCleanup()
        {
            TrailsCleanupObjects();
            _trOver = false;
            _trTrail.Clear(); _trOwner.Clear(); _trHead.Clear(); _trDeaths.Clear();
            _trPer = 0;
            _trEdgeTime = 0f;
            _trRespawnAt = -1f;
            if (_world != null && _world.mover != null) _world.mover.autoRun = false;
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a Trails game with bots and no network.</summary>
        public void TestTrails(int bots, int botSeed = 4747)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.TrailsPool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }

        /// <summary>Test only: jump the clock (seconds since GO) to just before the given time.</summary>
        public void TestTrailsSkipTo(float seconds) => _raceStartAt -= (long)Mathf.Max(0f, seconds - RaceTime);
    }
}
