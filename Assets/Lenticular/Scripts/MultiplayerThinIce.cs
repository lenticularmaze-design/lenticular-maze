using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Thin Ice (Multiplayer Arcade). An open arena (no walls) where the floor falls away behind you.
    /// - Medium, 6 dimensions, any shape. Everyone spawns spread out.
    /// - Leave a tile (walk fully off it, past its edge, or shift out of its dimension) and it drops a second later, in
    ///   that dimension only. Stand on one tile for 3 seconds and it cracks and drops under you too.
    /// - Fall (step or shift onto a missing tile, or stay on one as it goes) and you're out: you watch
    ///   the rest. Shift to a dimension that still has floor under you to escape a dead end.
    /// - From 3:00 the ice melts from the edge inwards, a ring every 4 seconds, in every dimension.
    ///   Last runner standing wins.
    /// Nothing is recorded (leaderboards, ratings, records, race or fall stats).
    /// The host decides which tiles drop and when (lobby data: the tiles gone, and those about to go)
    /// and who's out; each player reports their own fall. The host also runs any bots, which keep
    /// to tiles with floor around them and shift when they're boxed in, with the odd slip.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float IceDropDelay = 1f, IceStandLimit = 3f, IceMeltAt = 180f, IceMeltEvery = 4f, IceMaxTime = 420f;

        const string IceKey = "ice";       // lobby: "<round>|<over>|<gone tiles, base64 bits>|<tile>:<drops at>;...|<id>:<out at>,..."
        const string IceOutKey = "iceout"; // member: "<round>" once you've fallen

        int _iceSize, _icePer, _iceDims, _iceRings, _iceMelted;
        float[] _iceDropAt;                // host: race time each (dimension, tile) drops (-1 not yet)
        bool[] _iceGone;                   // every computer: tiles gone
        readonly Dictionary<int, float> _icePending = new Dictionary<int, float>(); // tiles about to drop (for the cracks)
        int[] _iceRing;                    // each tile's ring from the edge (0 = outermost)
        readonly Dictionary<ulong, (Vector2Int cell, int dim, float since)> _iceOn = new Dictionary<ulong, (Vector2Int, int, float)>();
        bool _iceOver, _iceMapDirty;
        bool _iceWarned;   // you got the MOVE! warning this round (Never Still)
        string _icePublished = "";
        float _icePublishedAt, _iceMapAt;
        Vector2Int _iceLastCell;
        int _iceLastDim;
        bool _iceWasMoving;

        Transform _iceRoot;
        Material _icePitMat, _iceCrackMat, _iceChunkMat;
        readonly Dictionary<int, Transform> _icePits = new Dictionary<int, Transform>(), _iceCracks = new Dictionary<int, Transform>();
        readonly List<(Transform t, float at)> _iceChunks = new List<(Transform, float)>();

        public bool IceOver => _iceOver;
        public float IceMeltIn => Mathf.Max(0f, IceMeltAt - RaceTime);
        public bool IceMelting => _started && RaceTime >= IceMeltAt;
        /// <summary>The tile you're standing on is about to drop.</summary>
        public bool IceUnderYouCracking => _iceGone != null && !_world.mover.IsMoving && IceCracking(_world.universes.Current, _world.mover.Cell);

        int IceKeyOf(int dim, Vector2Int c) => dim * _icePer + c.y * _iceSize + c.x;
        bool IceGone(int dim, Vector2Int c) => _iceGone != null && dim >= 0 && dim < _iceDims && c.x >= 0 && c.y >= 0 && c.x < _iceSize && c.y < _iceSize && _iceGone[IceKeyOf(dim, c)];
        bool IceCracking(int dim, Vector2Int c) => _icePending.ContainsKey(IceKeyOf(dim, c));

        // ---------------- Start ----------------

        void ThinIceBegin(long seed)
        {
            ThinIceCleanupObjects();
            _iceOver = _iceMapDirty = false;
            _icePublished = "";
            _icePublishedAt = _iceMapAt = 0f;
            _iceMelted = 0;
            _iceWarned = false;
            _iceOn.Clear();
            _icePending.Clear();
            _outSeen.Clear();
            _infBots.Clear();
            InfectedFeed.Clear();
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 811));
            SetMember(IceOutKey, "");

            var u = _world.universes;
            var maze = u.universes[0].maze;
            _iceSize = maze.size;
            _icePer = _iceSize * _iceSize;
            _iceDims = Mathf.Max(1, u.ActiveCount);
            _iceDropAt = new float[_icePer * _iceDims];
            for (int i = 0; i < _iceDropAt.Length; i++) _iceDropAt[i] = -1f;
            _iceGone = new bool[_icePer * _iceDims];

            // Rings from the edge (for the melt): how many steps to the nearest tile outside the arena.
            _iceRing = new int[_icePer];
            _iceRings = 0;
            for (int y = 0; y < _iceSize; y++)
            for (int x = 0; x < _iceSize; x++)
            {
                var c = new Vector2Int(x, y);
                if (!maze.IsActive(c)) { _iceRing[y * _iceSize + x] = -1; continue; }
                int ring = int.MaxValue;
                for (int r = 0; r < _iceSize && ring == int.MaxValue; r++)
                    for (int dx = -r - 1; dx <= r + 1 && ring == int.MaxValue; dx++)
                        for (int dy = -r - 1; dy <= r + 1; dy++)
                        {
                            if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r + 1) continue;
                            if (!maze.IsActive(c + new Vector2Int(dx, dy))) { ring = r; break; }
                        }
                _iceRing[y * _iceSize + x] = ring;
                _iceRings = Mathf.Max(_iceRings, ring + 1);
            }

            var spots = Spawns(maze, Players.Count, _iceDims, seed);
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.cell = spots[i].cell;
                p.dimension = spots[i].dim;
                p.outAt = -1f;
                _iceOn[p.id] = (p.cell, p.dimension, 0f);
                if (p.isLocal) _world.UseArcadeStart(p.cell, p.dimension);
            }
            _iceLastCell = _world.mover.Cell;
            _iceLastDim = _world.universes.Current;
            _iceWasMoving = false;
        }

        // ---------------- Each frame ----------------

        void ThinIceUpdate()
        {
            var me = LocalPlayer;
            bool falling = _world.goal.Falling;
            if (me != null && StillIn(me) && !falling) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; me.facing = _world.mover.Facing; }
            bool authority = !InSteamLobby || IsHost;
            float t = RaceTime;

            if (authority && _started && !_iceOver)
            {
                ReadRemoteIceOuts(t);
                IceBotsUpdate(t);
                foreach (var p in Players)
                {
                    if (!StillIn(p)) continue;
                    if (p.isLocal && falling) continue;
                    // Momentum: the tile under their body (they're on the one they're leaving until they cross
                    // its edge halfway), not the tile they're stepping towards.
                    var body = BodyCellOf(p);
                    if (!_iceOn.TryGetValue(p.id, out var on)) on = (body, p.dimension, t);
                    if (on.cell != body || on.dim != p.dimension)
                    {
                        ScheduleDrop(on.dim, on.cell, t + IceDropDelay);   // left it (fully): it goes a second later
                        _iceOn[p.id] = (body, p.dimension, t);
                    }
                    else if (t - on.since >= IceStandLimit) ScheduleDrop(on.dim, on.cell, t + IceDropDelay); // stood too long: it cracks
                    else _iceOn[p.id] = on;
                    // A bot whose tile has gone from under it falls.
                    if (p.isBot && IceGone(p.dimension, body)) p.outAt = t;
                }
                // The melt: from 3:00, a ring from the edge every 4 seconds, in every dimension.
                while (t >= IceMeltAt + _iceMelted * IceMeltEvery && _iceMelted < _iceRings)
                {
                    for (int i = 0; i < _icePer; i++)
                        if (_iceRing[i] == _iceMelted)
                            for (int d = 0; d < _iceDims; d++) ScheduleDrop(d, new Vector2Int(i % _iceSize, i / _iceSize), t + IceDropDelay);
                    _iceMelted++;
                }
                // Drops due now.
                for (int k = 0; k < _iceDropAt.Length; k++)
                    if (_iceDropAt[k] >= 0f && _iceDropAt[k] <= t && !_iceGone[k]) SetGone(k, true);
                _icePending.Clear();
                for (int k = 0; k < _iceDropAt.Length; k++)
                    if (_iceDropAt[k] > t && !_iceGone[k]) _icePending[k] = _iceDropAt[k];

                if (PlayersStillIn <= 1 || t >= IceMaxTime) _iceOver = true;
            }
            if (authority) PublishIce(); else ReadIce();

            CheckWalkedOverHole();
            NoteIceOuts();
            if (_started && !_iceOver && me != null && StillIn(me) && !falling && IceUnderYouCracking) _iceWarned = true;
            if (me != null && me.outAt >= 0f && !_localFinished && !falling) LocalOut();
            if (_localFinished && _world.mover.inputEnabled) _world.SetControls(false);

            UpdateIceObjects();
            // The maps show the missing tiles (rebuilt at most twice a second).
            if (_iceMapDirty && Time.unscaledTime - _iceMapAt > 0.5f && _world.hud != null)
            {
                _iceMapDirty = false;
                _iceMapAt = Time.unscaledTime;
                _world.hud.RefreshMaps();
            }
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        void ScheduleDrop(int dim, Vector2Int c, float at)
        {
            if (dim < 0 || dim >= _iceDims || !MazeOf(0).IsActive(c)) return;
            int k = IceKeyOf(dim, c);
            if (_iceGone[k] || (_iceDropAt[k] >= 0f && _iceDropAt[k] <= at)) return;
            _iceDropAt[k] = at;
        }

        /// <summary>A tile goes: a hole in that dimension's maze (falls, routes and the maps see it), and a slab drops away.</summary>
        void SetGone(int k, bool showFall)
        {
            if (_iceGone[k]) return;
            _iceGone[k] = true;
            int dim = k / _icePer, i = k % _icePer;
            var c = new Vector2Int(i % _iceSize, i / _iceSize);
            MazeOf(dim).SetHole(c, true);
            _iceMapDirty = true;
            MakePit(k, dim, c);
            if (showFall) MakeChunk(dim, c);
        }

        /// <summary>
        /// Mid-step, the tile under your body is gone: you fall through it. That's the tile you're
        /// leaving until you've crossed its edge (halfway), so a tile that drops before you're fully off
        /// takes you with it; and stepping onto a missing tile drops you as you cross onto it.
        /// (Standing on a missing tile: the goal's own fall check.)
        /// </summary>
        void CheckWalkedOverHole()
        {
            var m = _world.mover;
            int dim = _world.universes.Current;
            bool moving = m.IsMoving;
            if (!_localFinished && _started && !_world.goal.Falling && moving && IceGone(dim, m.BodyCell))
            {
                // Onto the missing tile, standing: the fall takes it from there.
                m.ResetTo(m.BodyCell, m.Facing);
                _world.goal.FallThroughHere(); // (now: a held walk key would otherwise step on before the fall check)
            }
            _iceLastCell = m.Cell;
            _iceLastDim = dim;
            _iceWasMoving = moving;
        }

        /// <summary>Your fall (Thin Ice): you're out. The host marks it; anyone else tells the host.</summary>
        void IceLocalFell()
        {
            var me = LocalPlayer;
            if (me == null || me.outAt >= 0f) return;
            me.outAt = RaceTime;
            _world.goal.noFalls = true;   // (one fall: back at the start, the tile there may be gone too)
            SetMember(IceOutKey, _round.ToString());
        }

        /// <summary>Host: falls reported by the other players' games.</summary>
        void ReadRemoteIceOuts(float t)
        {
            foreach (var p in Players)
            {
                if (p.isLocal || p.isBot || p.outAt >= 0f || p.left) continue;
                if (MemberValue(p.id, IceOutKey) == _round.ToString()) p.outAt = t;
            }
        }

        void NoteIceOuts()
        {
            foreach (var p in Players)
            {
                if (p.outAt < 0f || !_outSeen.Add(p.id)) continue;
                InfectedFeed.Add((p.isLocal ? Loc.T("You fell through the ice! You're out.") : Loc.F($"{p.name} fell through the ice!"), new Color(0.6f, 0.85f, 1f), Time.unscaledTime));
            }
        }

        // ---------------- What you see ----------------

        void EnsureIceMaterials()
        {
            if (_iceRoot == null) _iceRoot = new GameObject("ThinIce").transform;
            if (_icePitMat != null) return;
            _icePitMat = new Material(_world.litShader);
            _icePitMat.SetColor("_BaseColor", new Color(0.01f, 0.015f, 0.03f));
            _icePitMat.SetFloat("_Smoothness", 0f);
            _iceCrackMat = Glow(new Color(0.45f, 0.72f, 0.95f), 0.35f);
            _iceChunkMat = Glow(new Color(0.7f, 0.88f, 1f), 0.4f);
        }

        Transform IceTile(string name, int dim, Vector2Int c, float y, float scale, float thick, Material mat)
        {
            EnsureIceMaterials();
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.Destroy(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(_iceRoot, false);
            var maze = MazeOf(dim);
            go.transform.position = maze.CellCenter(c) + Vector3.up * y;
            go.transform.localScale = new Vector3(maze.cellSize * scale, thick, maze.cellSize * scale);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.layer = _world.universes.universes[dim].layer;   // (seen only in its own dimension)
            return go.transform;
        }

        // How high the missing-tile and cracking squares sit (their centres; each is 2 cm thick). Clear
        // of every skin's floor decoration (the Día de los Muertos petal paths reach 2.2 cm, where the
        // old 1.2 cm pit's top fought them and flickered), and the crack a little above the pit.
        const float IcePitLift = 0.035f, IceCrackLift = 0.042f;

        /// <summary>A missing tile: a black square over the floor.</summary>
        void MakePit(int k, int dim, Vector2Int c)
        {
            if (_icePits.ContainsKey(k)) return;
            _icePits[k] = IceTile("Gone", dim, c, IcePitLift, 1.002f, 0.02f, _icePitMat);
            if (_iceCracks.TryGetValue(k, out var crack)) { Object.Destroy(crack.gameObject); _iceCracks.Remove(k); }
        }

        /// <summary>The tile falling away (a pale slab tumbling down for a second).</summary>
        void MakeChunk(int dim, Vector2Int c)
        {
            if (dim != _world.universes.Current) return; // (only where you can see it)
            _iceChunks.Add((IceTile("Falling", dim, c, -0.05f, 0.92f, 0.12f, _iceChunkMat), Time.time));
        }

        /// <summary>Tiles about to drop flash pale blue; falling slabs drop away and go.</summary>
        void UpdateIceObjects()
        {
            float flash = GameSettings.Blink(14f);
            // Cracks: one per tile about to drop (made and removed as the list changes).
            var stale = new List<int>();
            foreach (var kv in _iceCracks) if (!_icePending.ContainsKey(kv.Key) || _iceGone[kv.Key]) stale.Add(kv.Key);
            foreach (int k in stale) { Object.Destroy(_iceCracks[k].gameObject); _iceCracks.Remove(k); }
            foreach (var kv in _icePending)
            {
                if (_iceGone[kv.Key] || _iceCracks.ContainsKey(kv.Key)) continue;
                int dim = kv.Key / _icePer, i = kv.Key % _icePer;
                _iceCracks[kv.Key] = IceTile("Cracking", dim, new Vector2Int(i % _iceSize, i / _iceSize), IceCrackLift, 0.9f, 0.02f, _iceCrackMat);
            }
            float s = 0.45f + 0.3f * flash;
            foreach (var kv in _iceCracks)
            {
                var sc = kv.Value.localScale;
                float c = MazeOf(kv.Key / _icePer).cellSize * s;
                kv.Value.localScale = new Vector3(c, sc.y, c);
            }
            for (int i = _iceChunks.Count - 1; i >= 0; i--)
            {
                var (tr, at) = _iceChunks[i];
                float a = Time.time - at;
                if (tr == null || a > 1f) { if (tr != null) Object.Destroy(tr.gameObject); _iceChunks.RemoveAt(i); continue; }
                tr.position += Vector3.down * (9f * a * Time.deltaTime + 0.5f * Time.deltaTime);
                tr.Rotate(70f * Time.deltaTime, 0f, 45f * Time.deltaTime);
            }
        }

        // ---------------- Lobby data ----------------

        void PublishIce()
        {
            if (!InSteamLobby) return;
            // (At most 5 times a second: drops are a second apart anyway.)
            if (Time.unscaledTime - _icePublishedAt < 0.2f && !_iceOver) return;
            var bits = new byte[(_iceGone.Length + 7) / 8];
            for (int k = 0; k < _iceGone.Length; k++) if (_iceGone[k]) bits[k >> 3] |= (byte)(1 << (k & 7));
            var sb = new System.Text.StringBuilder();
            sb.Append(_round).Append('|').Append(_iceOver ? '1' : '0').Append('|').Append(System.Convert.ToBase64String(bits)).Append('|');
            bool first = true;
            foreach (var kv in _icePending)
            {
                if (!first) sb.Append(';');
                first = false;
                sb.Append(kv.Key).Append(':').Append(kv.Value.ToString("0.#", CultureInfo.InvariantCulture));
            }
            sb.Append('|');
            AppendOuts(sb);
            string s = sb.ToString();
            if (s == _icePublished) return;
            _icePublished = s;
            _icePublishedAt = Time.unscaledTime;
            SetData(IceKey, s);
        }

        void ReadIce()
        {
            var f = Data(IceKey).Split('|');
            if (f.Length < 5 || f[0] != _round.ToString() || _iceGone == null) return;
            _iceOver = f[1] == "1";
            try
            {
                var bits = System.Convert.FromBase64String(f[2]);
                for (int k = 0; k < _iceGone.Length && (k >> 3) < bits.Length; k++)
                    if ((bits[k >> 3] & (1 << (k & 7))) != 0 && !_iceGone[k]) SetGone(k, true);
            }
            catch (System.FormatException) { }
            _icePending.Clear();
            foreach (var part in f[3].Split(';'))
            {
                var q = part.Split(':');
                if (q.Length == 2 && int.TryParse(q[0], out int k) && k >= 0 && k < _iceGone.Length
                    && float.TryParse(q[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float at))
                    _icePending[k] = at;
            }
            ReadOuts(f[4]);
            if (_started && RaceTime >= IceMaxTime + 3f) _iceOver = true;
        }

        // ---------------- Bots (run by the host) ----------------

        /// <summary>Safe to stand on (here, in this dimension): there, not gone and not about to go.</summary>
        bool IceSafe(int dim, Vector2Int c) => MazeOf(dim).IsActive(c) && !IceGone(dim, c) && !IceCracking(dim, c);

        int IceSafeNeighbours(int dim, Vector2Int c)
        {
            int n = 0;
            foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                if (IceSafe(dim, c + d.Step())) n++;
            return n;
        }

        /// <summary>
        /// Bots keep moving onto tiles with the most safe floor around them, avoid where others are
        /// standing, and shift (after a moment's thought) when boxed in. Now and then one slips.
        /// </summary>
        void IceBotsUpdate(float t)
        {
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p.isBot || !StillIn(p)) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + 0.2f + (float)_infRng.NextDouble() * 0.6f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;

                var options = new List<(Cardinal d, int score)>();
                foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                {
                    var n = p.cell + d.Step();
                    if (!IceSafe(p.dimension, n)) continue;
                    bool taken = false;
                    foreach (var o in Players) if (o != p && StillIn(o) && o.dimension == p.dimension && o.cell == n) taken = true;
                    options.Add((d, IceSafeNeighbours(p.dimension, n) * 10 + _infRng.Next(8) - (taken ? 30 : 0)));
                }
                // Boxed in (or nearly): shift to a dimension with floor here and room around it.
                if (options.Count == 0 || (options.Count == 1 && options[0].score < 10 && _infRng.NextDouble() < 0.5))
                {
                    int bestDim = -1, bestRoom = -1;
                    for (int d = 0; d < _iceDims; d++)
                    {
                        if (d == p.dimension || !IceSafe(d, p.cell)) continue;
                        int room = IceSafeNeighbours(d, p.cell) * 10 + _infRng.Next(10);
                        if (room > bestRoom) { bestRoom = room; bestDim = d; }
                    }
                    if (bestDim >= 0)
                    {
                        p.dimension = bestDim;   // (the host sees the move next frame and drops the tile left behind)
                        b.nextThink = now + 0.35f + (float)_infRng.NextDouble() * 0.5f;
                        continue;
                    }
                }
                if (options.Count == 0) { b.nextThink = now + 0.3f; continue; } // nowhere to go: hope
                options.Sort((x, y) => y.score.CompareTo(x.score));
                var pick = options[0].d;
                // A slip now and then: any open way, safe or not.
                if (_infRng.NextDouble() < 0.04)
                {
                    var any = new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West }[_infRng.Next(4)];
                    if (MazeOf(p.dimension).IsActive(p.cell + any.Step())) pick = any;
                }
                var maze = MazeOf(p.dimension);
                float seconds = BotStepSeconds(p, pick, now, maze); // (momentum, like a player)
                p.cell += pick.Step();
                p.facing = pick;
                b.moving = true;
                b.stepEnds = now + seconds;
                b.nextThink = b.stepEnds + Hitch(maze.cellSize / SpeedOf(p) * 0.125f);
            }
        }

        // ---------------- The end ----------------

        /// <summary>
        /// Featherweight: the last one standing, against 3 or more real players, not in a private lobby.
        /// Never Still: that without ever getting the MOVE! warning (revealed by lasting a minute without it).
        /// </summary>
        void ThinIceResults()
        {
            SetMember(FinishedKey, "1");
            var me = LocalPlayer;
            if (me == null) return;
            bool won = LastStanding == me && CountsForArcadeTitles;
            float lasted = me.outAt >= 0f ? me.outAt : RaceTime;
            bool calm = !_iceWarned && (won || lasted >= 60f);
            PlayerStats.RecordIceRound(won, calm);
        }

        void ThinIceCleanupObjects()
        {
            foreach (var kv in _icePits) if (kv.Value != null) Object.Destroy(kv.Value.gameObject);
            foreach (var kv in _iceCracks) if (kv.Value != null) Object.Destroy(kv.Value.gameObject);
            foreach (var (tr, _) in _iceChunks) if (tr != null) Object.Destroy(tr.gameObject);
            _icePits.Clear();
            _iceCracks.Clear();
            _iceChunks.Clear();
            if (_iceRoot != null) Object.Destroy(_iceRoot.gameObject);
            _iceRoot = null;
            if (_icePitMat != null) Object.Destroy(_icePitMat);
            if (_iceCrackMat != null) Object.Destroy(_iceCrackMat);
            if (_iceChunkMat != null) Object.Destroy(_iceChunkMat);
            _icePitMat = _iceCrackMat = _iceChunkMat = null;
        }

        void ThinIceCleanup()
        {
            ThinIceCleanupObjects();
            _iceOver = false;
            _iceGone = null;
            _iceDropAt = null;
            _icePending.Clear();
            _iceOn.Clear();
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a Thin Ice game with bots and no network.</summary>
        public void TestThinIce(int bots, int botSeed = 6262)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.ThinIcePool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }
    }
}
