using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Coin Rush (Multiplayer Arcade). 3 minutes of collecting coins on a 9-dimension Master maze.
    /// - Always 9 dimensions and Master (holes), Normal rules; size and shape random.
    /// - At GO and every 15 s after, 5 silver coins appear in every dimension (5 points each).
    ///   Every 30 s a huge gold coin appears in one random dimension (50 points: counts as 10 coins).
    ///   Coins stay until someone takes them, and show only in their own dimension (and on its map).
    /// - Walk over a coin in its dimension to take it. Fall through a hole and you lose half your
    ///   coins (rounded down) and go back to your spawn.
    /// - Most points when time runs out wins.
    /// Nothing is recorded (leaderboards, ratings, records, race or fall stats); winning against 3
    /// or more real players, outside a private lobby, earns Money Money Money.
    /// Coins come from the seed (every computer agrees where and when); the host decides who took
    /// what (lobby data) and runs any bots, which go for coins worth their while with the usual
    /// hesitations and wrong turns (a wrong turn onto a hole costs them too).
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float CoinsRoundSeconds = 180f, CoinWaveEvery = 15f, BigCoinEvery = 30f;
        public const int CoinsPerDimension = 5, CoinPoints = 5, BigCoinCoins = 10;
        /// <summary>Real players (you included) needed for the winner to earn Money Money Money.</summary>
        public const int MoneyPlayers = 3;

        const string CoinsKey = "coins";  // lobby: "<round>|<over>|<taken coin bits, base64>|<id>:<coins>,..."
        const string FallsKey = "cfalls"; // member: "<round>:<falls this round>" (a fall costs half your coins)

        sealed class Coin
        {
            public int id;
            public Vector2Int cell;
            public int dim;
            public bool big;
            public float at;      // race time it appears
            public bool taken;
            public Transform obj;
        }

        readonly List<Coin> _coins = new List<Coin>();
        readonly Dictionary<int, List<Coin>> _coinsAt = new Dictionary<int, List<Coin>>();
        readonly Dictionary<ulong, int> _fallsSeen = new Dictionary<ulong, int>();
        readonly Dictionary<ulong, (Vector2Int cell, int dim)> _coinSpawn = new Dictionary<ulong, (Vector2Int, int)>();
        Material _silverMat, _goldMat;
        bool _coinsOver;
        string _coinsPublished = "";
        int _myFalls;
        Transform _coinRoot;

        public bool CoinsOver => _coinsOver;
        public float CoinsTimeLeft => !_started ? CoinsRoundSeconds : Mathf.Max(0f, CoinsRoundSeconds - RaceTime);
        public static int PointsOf(RacePlayer p) => p.coins * CoinPoints;
        public float NextWaveIn => CoinWaveEvery - Mathf.Repeat(RaceTime, CoinWaveEvery);
        public float NextBigCoinIn => BigCoinEvery - Mathf.Repeat(RaceTime, BigCoinEvery);

        /// <summary>The huge coin out now (the newest not yet taken), or null.</summary>
        public (Vector2Int cell, int dim)? BigCoinOut
        {
            get
            {
                float t = RaceTime;
                for (int i = _coins.Count - 1; i >= 0; i--)
                    if (_coins[i].big && !_coins[i].taken && _coins[i].at <= t) return (_coins[i].cell, _coins[i].dim);
                return null;
            }
        }

        int CoinKey(Vector2Int c, int dim) => (dim * 64 + c.y) * 64 + c.x;

        /// <summary>For the maps: the huge coin, if it's out in this dimension (silver coins never show on the maps).</summary>
        public static void CoinsOnMap(int dim, List<(Vector2Int cell, bool big)> into)
        {
            into.Clear();
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !s.Settings.IsCoins || !s._started) return;
            float t = s.RaceTime;
            foreach (var c in s._coins) if (c.big && c.dim == dim && !c.taken && c.at <= t) into.Add((c.cell, true));
        }

        // ---------------- Start ----------------

        void CoinsBegin(long seed)
        {
            CoinsCleanup();
            _coinsOver = false;
            _coinsPublished = "";
            _myFalls = 0;
            _fallsSeen.Clear();
            _infBots.Clear();
            InfectedFeed.Clear();
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 433));
            var u = _world.universes;
            var spots = Spawns(u.universes[0].maze, Players.Count, Mathf.Max(1, u.ActiveCount), seed);
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                var (cell, dim) = OffHoles(spots[i].cell, spots[i].dim);
                p.cell = cell; p.dimension = dim; p.coins = 0;
                _coinSpawn[p.id] = (cell, dim);
                if (p.isLocal) _world.UseArcadeStart(cell, dim);
            }
            BuildCoins(seed);
        }

        /// <summary>A spawn that isn't on a hole: the same tile in another dimension, or a nearby tile.</summary>
        (Vector2Int, int) OffHoles(Vector2Int cell, int dim)
        {
            var u = _world.universes;
            int dims = Mathf.Max(1, u.ActiveCount);
            for (int k = 0; k < dims; k++)
            {
                int d = (dim + k) % dims;
                if (!u.universes[d].maze.IsHole(cell)) return (cell, d);
            }
            var maze = u.universes[dim].maze;
            for (int r = 1; r < maze.size; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        var c = cell + new Vector2Int(dx, dy);
                        if (maze.IsActive(c) && !maze.IsHole(c)) return (c, dim);
                    }
            return (cell, dim);
        }

        /// <summary>Every coin of the game, from the seed: where, in which dimension, and when it appears.</summary>
        void BuildCoins(long seed)
        {
            var rng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ 0xC0145));
            var u = _world.universes;
            int dims = Mathf.Max(1, u.ActiveCount);
            var free = new List<Vector2Int>[dims];
            for (int d = 0; d < dims; d++)
            {
                free[d] = new List<Vector2Int>();
                var maze = u.universes[d].maze;
                for (int y = 0; y < maze.size; y++) for (int x = 0; x < maze.size; x++)
                {
                    var c = new Vector2Int(x, y);
                    if (maze.IsActive(c) && !maze.IsHole(c)) free[d].Add(c);
                }
            }
            var used = new HashSet<int>();
            Vector2Int Pick(int d)
            {
                // A tile without a coin yet (tiles get reused only if a dimension runs out).
                for (int tries = 0; tries < 40; tries++)
                {
                    var c = free[d][rng.Next(free[d].Count)];
                    if (used.Add(CoinKey(c, d))) return c;
                }
                return free[d][rng.Next(free[d].Count)];
            }
            int waves = Mathf.CeilToInt(CoinsRoundSeconds / CoinWaveEvery);
            for (int w = 0; w < waves; w++)
            {
                float at = w * CoinWaveEvery;
                for (int d = 0; d < dims; d++)
                {
                    if (free[d].Count == 0) continue;
                    for (int k = 0; k < CoinsPerDimension; k++) AddCoin(Pick(d), d, false, at);
                }
                if (w > 0 && at % BigCoinEvery < 0.01f && at < CoinsRoundSeconds)
                {
                    int d = rng.Next(dims);
                    if (free[d].Count > 0) AddCoin(Pick(d), d, true, at);
                }
            }
        }

        void AddCoin(Vector2Int cell, int dim, bool big, float at)
        {
            var coin = new Coin { id = _coins.Count, cell = cell, dim = dim, big = big, at = at };
            _coins.Add(coin);
            int key = CoinKey(cell, dim);
            if (!_coinsAt.TryGetValue(key, out var list)) _coinsAt[key] = list = new List<Coin>();
            list.Add(coin);
        }

        /// <summary>A coin in the maze: a spinning disc standing on its edge, in its dimension only.</summary>
        Transform MakeCoinObject(Coin c)
        {
            if (_coinRoot == null) _coinRoot = new GameObject("Coins").transform;
            if (_silverMat == null)
            {
                _silverMat = Metal(new Color(0.9f, 0.92f, 0.97f), 0.42f);
                _goldMat = Metal(new Color(1f, 0.8f, 0.26f), 0.6f);
            }
            var root = new GameObject(c.big ? "HugeCoin" : "Coin").transform;
            root.SetParent(_coinRoot, false);
            var maze = MazeOf(c.dim);
            root.position = maze.CellCenter(c.cell);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.Destroy(disc.GetComponent<Collider>());
            disc.transform.SetParent(root, false);
            disc.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            disc.transform.localScale = c.big ? new Vector3(1.6f, 0.1f, 1.6f) : new Vector3(0.82f, 0.06f, 0.82f);
            var r = disc.GetComponent<Renderer>();
            r.sharedMaterial = c.big ? _goldMat : _silverMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            int layer = _world.universes.universes[c.dim].layer;
            disc.layer = layer;
            root.gameObject.layer = layer;
            if (c.big)
            {
                var light = new GameObject("Glow").AddComponent<Light>();
                light.transform.SetParent(root, false);
                light.transform.localPosition = Vector3.up * 0.5f;
                light.type = LightType.Point; light.range = 5f; light.intensity = 2f; light.color = new Color(1f, 0.8f, 0.35f);
                light.cullingMask = 1 << layer;
                light.shadows = LightShadows.None;
                light.gameObject.layer = layer;
            }
            return root;
        }

        Material Metal(Color c, float glow)
        {
            var m = new Material(_world.litShader);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", 0.9f);
            m.SetFloat("_Smoothness", 0.85f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * glow);
            return m;
        }

        // ---------------- Each frame ----------------

        void CoinsUpdate()
        {
            var me = LocalPlayer;
            if (me != null) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; me.facing = _world.mover.Facing; }
            bool authority = !InSteamLobby || IsHost;
            float t = RaceTime;

            if (authority && _started && !_coinsOver)
            {
                if (t >= CoinsRoundSeconds) _coinsOver = true;
                else
                {
                    ReadRemoteFalls();
                    CoinBotsUpdate();
                    foreach (var p in Players)
                    {
                        if (p.left || !_coinsAt.TryGetValue(CoinKey(p.cell, p.dimension), out var here)) continue;
                        if (p.isLocal && _world.goal.Falling) continue;
                        foreach (var c in here)
                        {
                            if (c.taken || c.at > t) continue;
                            c.taken = true;
                            p.coins += c.big ? BigCoinCoins : 1;
                            if (c.big) InfectedFeed.Add((p.isLocal ? Loc.F($"+{BigCoinCoins * CoinPoints}!  You took the huge coin!") : Loc.F($"{p.name} took the huge coin!  +{BigCoinCoins * CoinPoints}"), Gold, Time.unscaledTime));
                        }
                    }
                }
            }
            if (authority) PublishCoins(); else ReadCoins();

            // A huge coin just appeared: say where.
            if (_started)
                foreach (var c in _coins)
                    if (c.big && !c.taken && c.at <= t && c.at > t - Time.deltaTime - 0.001f)
                        InfectedFeed.Add((Loc.F($"A HUGE COIN appeared in dimension {c.dim + 1}!"), Gold, Time.unscaledTime));

            UpdateCoinObjects(t);
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        /// <summary>Show the coins that are out (spinning, bobbing), take away those taken.</summary>
        void UpdateCoinObjects(float t)
        {
            bool racing = State == SessionState.Racing && _started && !_coinsOver;
            var me = LocalPlayer;
            foreach (var c in _coins)
            {
                // (Your own pickups vanish at once; the host's word follows a moment later.)
                bool mine = me != null && !c.taken && c.at <= t && me.cell == c.cell && me.dimension == c.dim && !_world.goal.Falling;
                bool show = racing && !c.taken && !mine && c.at <= t;
                if (!show) { if (c.obj != null && c.obj.gameObject.activeSelf) c.obj.gameObject.SetActive(false); continue; }
                if (c.obj == null) c.obj = MakeCoinObject(c);
                if (!c.obj.gameObject.activeSelf) c.obj.gameObject.SetActive(true);
                var basePos = MazeOf(c.dim).CellCenter(c.cell);
                float phase = c.id * 0.37f;
                c.obj.position = basePos + Vector3.up * ((c.big ? 1.6f : 1f) + (c.big ? 0.25f : 0.15f) * Mathf.Sin(Time.time * 2.2f + phase));
                c.obj.rotation = Quaternion.Euler(0f, Time.time * (c.big ? 90f : 150f) + phase * 57f, 0f);
            }
        }

        // ---------------- Falls ----------------

        void OnLocalFell()
        {
            if (State == SessionState.Racing && Settings.IsThinIce && _started && !_iceOver) { IceLocalFell(); return; }
            if (State != SessionState.Racing || !Settings.IsCoins || !_started || _coinsOver) return;
            if (!InSteamLobby || IsHost) ApplyFall(LocalPlayer);
            else
            {
                _myFalls++;
                SetMember(FallsKey, $"{_round}:{_myFalls}");
            }
        }

        /// <summary>Host: a fall reported by another player's game (each one costs them half their coins).</summary>
        void ReadRemoteFalls()
        {
            foreach (var p in Players)
            {
                if (p.isLocal || p.isBot || p.left) continue;
                var v = MemberValue(p.id, FallsKey).Split(':');
                if (v.Length != 2 || v[0] != _round.ToString() || !int.TryParse(v[1], out int n)) continue;
                _fallsSeen.TryGetValue(p.id, out int seen);
                for (; seen < n; seen++) ApplyFall(p);
                _fallsSeen[p.id] = n;
            }
        }

        void ApplyFall(RacePlayer p)
        {
            if (p == null) return;
            int lost = p.coins / 2;
            p.coins -= lost;
            var red = new Color(1f, 0.5f, 0.42f);
            if (lost > 0)
                InfectedFeed.Add((p.isLocal ? Loc.F($"You fell! Lost {lost * CoinPoints} points.") : Loc.F($"{p.name} fell and lost {lost * CoinPoints} points!"), red, Time.unscaledTime));
        }

        // ---------------- Lobby data ----------------

        void PublishCoins()
        {
            if (!InSteamLobby) return;
            var bits = new byte[(_coins.Count + 7) / 8];
            foreach (var c in _coins) if (c.taken) bits[c.id >> 3] |= (byte)(1 << (c.id & 7));
            var sb = new System.Text.StringBuilder();
            sb.Append(_round).Append('|').Append(_coinsOver ? '1' : '0').Append('|').Append(System.Convert.ToBase64String(bits)).Append('|');
            bool first = true;
            foreach (var p in Players)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(p.coins);
            }
            string s = sb.ToString();
            if (s == _coinsPublished) return;
            _coinsPublished = s;
            SetData(CoinsKey, s);
        }

        void ReadCoins()
        {
            var f = Data(CoinsKey).Split('|');
            if (f.Length < 4 || f[0] != _round.ToString()) return;
            _coinsOver = f[1] == "1";
            try
            {
                var bits = System.Convert.FromBase64String(f[2]);
                foreach (var c in _coins)
                {
                    int i = c.id >> 3;
                    bool taken = i < bits.Length && (bits[i] & (1 << (c.id & 7))) != 0;
                    if (taken && !c.taken && c.big) InfectedFeed.Add((Loc.T("The huge coin was taken!"), Gold, Time.unscaledTime));
                    c.taken = taken;
                }
            }
            catch (System.FormatException) { }
            var red = new Color(1f, 0.5f, 0.42f);
            foreach (var part in f[3].Split(','))
            {
                var q = part.Split(':');
                if (q.Length != 2 || !ulong.TryParse(q[0], out ulong id) || !int.TryParse(q[1], out int coins)) continue;
                var p = Players.Find(x => x.id == id);
                if (p == null) continue;
                // A drop of about half means a fall.
                if (coins < p.coins && p.coins - coins >= p.coins / 2 && p.coins > 1)
                    InfectedFeed.Add((p.isLocal ? Loc.F($"You fell! Lost {(p.coins - coins) * CoinPoints} points.") : Loc.F($"{p.name} fell and lost {(p.coins - coins) * CoinPoints} points!"), red, Time.unscaledTime));
                p.coins = coins;
            }
            if (_started && RaceTime >= CoinsRoundSeconds + 3f) _coinsOver = true;
        }

        // ---------------- Bots (run by the host) ----------------

        /// <summary>
        /// Bots go for the coin worth most for the walk (value over distance) in their dimension,
        /// shift about when there's nothing near, and go after a huge coin now and then. They pause,
        /// take wrong turns, and a wrong turn onto a hole drops them like anyone else.
        /// </summary>
        void CoinBotsUpdate()
        {
            float now = Time.time, t = RaceTime;
            foreach (var p in Players)
            {
                if (!p.isBot || p.left) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + 0.3f + (float)_infRng.NextDouble() * 0.8f, nextShift = now + 2f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;

                var maze = MazeOf(p.dimension);
                // A huge coin out: some bots go for it (a decision held for a while).
                var big = BigCoinOut;
                if (big.HasValue && b.chaseId != (ulong)(big.Value.dim * 10000 + big.Value.cell.y * 100 + big.Value.cell.x + 1))
                {
                    b.chaseId = (ulong)(big.Value.dim * 10000 + big.Value.cell.y * 100 + big.Value.cell.x + 1);
                    b.chaseStarted = _infRng.NextDouble() < 0.5 ? now + 0.8f + (float)_infRng.NextDouble() * 2f : float.MaxValue; // (half of them try)
                }
                if (big.HasValue && now >= b.chaseStarted)
                {
                    var (shiftTo, dir, moves) = FirstMoveToward(p.cell, p.dimension, big.Value.cell, big.Value.dim);
                    if (moves < 40 && (shiftTo >= 0 || dir.HasValue))
                    {
                        if (shiftTo >= 0) { p.dimension = shiftTo; b.nextThink = now + 0.4f + BotPause(p, MazeOf(shiftTo)); }
                        else ImperfectStep(p, b, dir.Value, now, 0.12);
                        continue;
                    }
                }

                // The best coin nearby in this dimension: value over walking distance.
                var dist = Distances(maze, p.cell, 16);
                Coin best = null;
                float bestScore = 0f;
                foreach (var c in _coins)
                {
                    if (c.taken || c.at > t || c.dim != p.dimension) continue;
                    int d = dist[c.cell.y * maze.size + c.cell.x];
                    if (d < 0) continue;
                    float score = (c.big ? BigCoinCoins : 1f) / (d + 2f);
                    if (score > bestScore) { bestScore = score; best = c; }
                }
                if (best != null && RouteTo(p, b, best.cell, best.dim, now, 0.12)) continue;

                // Nothing worth it here: try another dimension.
                if (_world.universes.ActiveCount > 1 && now >= b.nextShift)
                {
                    ShiftBot(p, b, now);
                    b.nextShift = now + 1.5f + (float)_infRng.NextDouble() * 2f;
                    continue;
                }
                Wander(p, b, maze, now, pauseChance: 0.1f);
            }
        }

        /// <summary>A bot stepped onto a hole: half its coins gone, back to its spawn.</summary>
        void BotFell(RacePlayer p, InfBot b, float now)
        {
            ApplyFall(p);
            if (_coinSpawn.TryGetValue(p.id, out var spawn)) { p.cell = spawn.cell; p.dimension = spawn.dim; }
            b.moving = false;
            b.wander = new Vector2Int(-1, -1);
            b.nextThink = now + 1.2f;
        }

        // ---------------- The end ----------------

        /// <summary>Money Money Money: most points (none higher), against 3 or more real players, not in a private lobby.</summary>
        void CoinsResults()
        {
            SetMember(FinishedKey, "1"); // (so the host reopens the lobby for the next round)
            var me = LocalPlayer;
            if (me == null || IsPrivate || me.coins <= 0) return;
            int humans = 0;
            foreach (var p in Players) if (!p.isBot && !p.isTest) humans++;
            if (humans < MoneyPlayers) return;
            foreach (var p in Players) if (!p.isLocal && p.coins > me.coins) return;
            PlayerStats.RecordCoinWin();
        }

        List<RacePlayer> CoinsStandings()
        {
            var list = new List<RacePlayer>(Players);
            list.Sort((a, b) => a.left != b.left ? (a.left ? 1 : -1) : b.coins.CompareTo(a.coins));
            return list;
        }

        void CoinsCleanup()
        {
            if (_coinRoot != null) Object.Destroy(_coinRoot.gameObject);
            _coinRoot = null;
            if (_silverMat != null) Object.Destroy(_silverMat);
            if (_goldMat != null) Object.Destroy(_goldMat);
            _silverMat = _goldMat = null;
            _coins.Clear();
            _coinsAt.Clear();
            _coinSpawn.Clear();
            _coinsOver = false;
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a Coin Rush game with bots and no network.</summary>
        public void TestCoins(int bots, int botSeed = 8484)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.CoinsPool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }

        public int TestCoinCount => _coins.Count;
    }
}
