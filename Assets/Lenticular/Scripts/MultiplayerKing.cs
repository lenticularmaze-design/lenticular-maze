using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// King of the Dimension (Multiplayer Arcade). A 5 minute game on a random maze with no goal.
    /// A zone (one tile, in one dimension) appears and stays 30 seconds, then moves: 10 zones in all.
    /// Reach it, in its dimension, to score once from it (each player can score from each zone once):
    ///   in its first 10 seconds:  100 + (seconds left - 20)   (110 down to 101)
    ///   in its next 10 seconds:    50 + (seconds left - 10)   (60 down to 51)
    ///   in its last 10 seconds:    25 + seconds left          (35 down to 26)
    /// Most points at the end wins. Everyone starts at the maze's start. The zone's dimension is
    /// shown on screen and on its map. In its own dimension a glowing ground circle, a solid beam and
    /// a crown mark the tile; every other dimension shows a broken beam there, its gaps slowly rising
    /// (user's design, 2026-11-26), so you can see where it is but not that it's yours to take yet.
    /// Nothing is recorded (leaderboards, ratings, records, race stats); winning against 3 or more
    /// real players, outside a private lobby, earns Dimensional Royalty.
    /// The zones come from the seed (every computer agrees); the host does the scoring (state in
    /// lobby data) and runs any bots, which aren't tile perfect: they notice a new zone late, take
    /// wrong turns and pauses, and once they've scored they wander and shift about guessing where
    /// the next zone will be.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float KingRoundSeconds = 300f, KingSpotSeconds = 30f;
        public const int KingSpots = 10;
        /// <summary>Real players (you included) needed for the winner to earn Dimensional Royalty.</summary>
        public const int KingRoyaltyPlayers = 3;

        const string KingKey = "king"; // lobby: "<round>|<over 0/1>|<id>:<points>:<zones scored, bits>,..."

        readonly List<(Vector2Int cell, int dim)> _kingSpots = new List<(Vector2Int, int)>();
        bool _kingOver;
        string _kingPublished = "";
        Transform _kingZone, _kingCrown, _kingBeam;
        Material _kingPadMat, _kingBeamMat;
        int _kingZoneShown = -1;

        /// <summary>The zone now (index 0-9; -1 before GO or after the end).</summary>
        public int KingSpotIndex => !_started || _kingOver ? -1 : Mathf.Clamp(Mathf.FloorToInt(RaceTime / KingSpotSeconds), 0, KingSpots - 1);
        public (Vector2Int cell, int dim) KingSpot => KingSpotIndex >= 0 && KingSpotIndex < _kingSpots.Count ? _kingSpots[KingSpotIndex] : (new Vector2Int(-1, -1), -1);
        public float KingSpotLeft => KingSpotIndex < 0 ? 0f : (KingSpotIndex + 1) * KingSpotSeconds - RaceTime;
        public float KingTimeLeft => !_started ? KingRoundSeconds : Mathf.Max(0f, KingRoundSeconds - RaceTime);
        public bool KingOver => _kingOver;

        /// <summary>What reaching the zone is worth with this many seconds left on it.</summary>
        public static int KingValue(float secondsLeft)
        {
            int s = Mathf.Clamp(Mathf.CeilToInt(secondsLeft), 0, (int)KingSpotSeconds);
            return s > 20 ? 100 + (s - 20) : s > 10 ? 50 + (s - 10) : 25 + s;
        }

        public bool ScoredHere(RacePlayer p) => KingSpotIndex >= 0 && (p.kingClaims & (1 << KingSpotIndex)) != 0;

        /// <summary>For the maps: is the zone in this dimension (and where)?</summary>
        public static bool KingZoneOnMap(int dim, out Vector2Int cell, out bool scored)
        {
            cell = default; scored = false;
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !s.Settings.IsKing) return false;
            var spot = s.KingSpot;
            if (spot.dim != dim) return false;
            cell = spot.cell;
            var me = s.LocalPlayer;
            scored = me != null && s.ScoredHere(me);
            return true;
        }

        // ---------------- Start ----------------

        void KingBegin(long seed)
        {
            _kingOver = false;
            _kingPublished = "";
            _kingZoneShown = -1;
            _infBots.Clear();
            InfectedFeed.Clear();
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 389));
            var g = _world.goal;
            _world.UseArcadeStart(g.startCell, 0);      // (no goal; everyone at the start)
            foreach (var p in Players)
            {
                p.kingPoints = 0; p.kingClaims = 0;
                p.cell = g.startCell; p.dimension = 0;
            }
            BuildKingSpots(seed);
            BuildKingZone();
        }

        /// <summary>The 10 zones: spread out (a third of the maze from the last), each reachable from the last.</summary>
        void BuildKingSpots(long seed)
        {
            _kingSpots.Clear();
            var rng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ 0x4B1));
            var maze = MazeOf(0);
            int dims = Mathf.Max(1, _world.universes.ActiveCount);
            var cells = new List<Vector2Int>();
            for (int y = 0; y < maze.size; y++) for (int x = 0; x < maze.size; x++) if (maze.IsActive(new Vector2Int(x, y))) cells.Add(new Vector2Int(x, y));
            var prev = _world.goal.startCell;
            int prevDim = 0;
            for (int k = 0; k < KingSpots; k++)
            {
                (Vector2Int, int) pick = (cells[rng.Next(cells.Count)], rng.Next(dims));
                for (int tries = 0; tries < 80; tries++)
                {
                    var c = cells[rng.Next(cells.Count)];
                    int d = rng.Next(dims);
                    bool far = Mathf.Abs(c.x - prev.x) + Mathf.Abs(c.y - prev.y) >= maze.size / 3;
                    if (!far && tries < 60) continue;
                    if (FirstMoveToward(prev, prevDim, c, d).moves == int.MaxValue) continue;
                    pick = (c, d);
                    break;
                }
                _kingSpots.Add(pick);
                prev = pick.Item1; prevDim = pick.Item2;
            }
        }

        /// <summary>The zone in the maze: a glowing pad and a beam in its dimension's colour, a spinning crown above.</summary>
        void BuildKingZone()
        {
            KingCleanupZone();
            var root = new GameObject("KingZone").transform;
            _kingPadMat = Glow(new Color(0.6f, 0.3f, 1f), 1.6f);
            _kingBeamMat = Glow(new Color(0.75f, 0.55f, 1f), 2.2f);
            var gold = _kingGoldMat = Glow(new Color(1f, 0.8f, 0.3f), 1.2f);
            Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 0.03f, 0f), new Vector3(2.6f, 0.02f, 2.6f), _kingPadMat);
            _kingBeam = new GameObject("Beam").transform;
            _kingBeam.SetParent(root, false);
            Prim(PrimitiveType.Cylinder, _kingBeam, new Vector3(0f, 5f, 0f), new Vector3(0.22f, 5f, 0.22f), _kingBeamMat);
            _kingCrown = new GameObject("Crown").transform;
            _kingCrown.SetParent(root, false);
            _kingCrown.localPosition = new Vector3(0f, 3f, 0f);
            Prim(PrimitiveType.Cylinder, _kingCrown, Vector3.zero, new Vector3(0.6f, 0.1f, 0.6f), gold);
            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                Prim(PrimitiveType.Cube, _kingCrown, new Vector3(Mathf.Cos(a) * 0.26f, 0.18f, Mathf.Sin(a) * 0.26f), new Vector3(0.09f, 0.24f, 0.09f), gold);
            }
            _kingZone = root;
            root.gameObject.SetActive(false);

            // The other dimensions' sign: a broken beam (one per dimension, on its own layer).
            _kingGhostMat = Glow(new Color(0.75f, 0.55f, 1f), 1.3f);
            _kingGhosts.Clear();
            int dims = _world.universes.ActiveCount;
            for (int d = 0; d < dims; d++)
            {
                var g = new GameObject($"KingGhostBeam{d + 1}").transform;
                var segs = new Transform[KingGhostSegments];
                for (int i = 0; i < segs.Length; i++)
                {
                    var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.Destroy(go.GetComponent<Collider>());
                    go.transform.SetParent(g, false);
                    var r = go.GetComponent<Renderer>();
                    r.sharedMaterial = _kingGhostMat;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    segs[i] = go.transform;
                }
                SetLayerDeep(g, _world.universes.universes[d].layer);   // (seen only in that dimension)
                g.gameObject.SetActive(false);
                _kingGhosts.Add((g, segs));
            }
        }

        // The broken beam: segments 0.9 tall with 0.6 gaps, drifting up 0.45 units a second, up to the solid beam's height.
        const int KingGhostSegments = 8;
        const float KingBeamHeight = 10f, KingGhostDash = 0.9f, KingGhostGap = 0.6f, KingGhostRise = 0.45f, KingGhostWidth = 0.18f;
        readonly List<(Transform root, Transform[] segs)> _kingGhosts = new List<(Transform, Transform[])>();
        Material _kingGhostMat;
        Material _kingGoldMat;   // (the crown)

        static void SetLayerDeep(Transform t, int layer)
        {
            t.gameObject.layer = layer;
            for (int i = 0; i < t.childCount; i++) SetLayerDeep(t.GetChild(i), layer);
        }

        /// <summary>The broken beams' dashes this frame: each rises, cut off at the floor and at the top.</summary>
        void UpdateKingGhosts(bool show, int realDim, Vector3 at, bool near, float pulse)
        {
            float period = KingGhostDash + KingGhostGap;
            float offset = Time.time * KingGhostRise % period;
            for (int d = 0; d < _kingGhosts.Count; d++)
            {
                var (root, segs) = _kingGhosts[d];
                if (root == null) continue;
                bool on = show && d != realDim && !near && d < _world.universes.ActiveCount;
                if (root.gameObject.activeSelf != on) root.gameObject.SetActive(on);
                if (!on) continue;
                root.position = at;
                for (int i = 0; i < segs.Length; i++)
                {
                    float a = offset + (i - 1) * period, b = a + KingGhostDash;
                    a = Mathf.Max(0f, a); b = Mathf.Min(KingBeamHeight, b);
                    bool vis = b - a > 0.02f;
                    if (segs[i].gameObject.activeSelf != vis) segs[i].gameObject.SetActive(vis);
                    if (!vis) continue;
                    segs[i].localPosition = new Vector3(0f, (a + b) / 2f, 0f);
                    segs[i].localScale = new Vector3(KingGhostWidth, (b - a) / 2f, KingGhostWidth);   // (a cylinder is 2 tall)
                }
            }
            var gc = _kingGhostMat.GetColor("_BaseColor");
            _kingGhostMat.SetColor("_EmissionColor", gc * (1.3f * pulse));
        }

        Material Glow(Color c, float intensity)
        {
            var m = new Material(_world.litShader);
            m.SetColor("_BaseColor", c);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            return m;
        }

        static void Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // ---------------- Each frame ----------------

        void KingUpdate()
        {
            var me = LocalPlayer;
            if (me != null) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; me.facing = _world.mover.Facing; }
            bool authority = !InSteamLobby || IsHost;

            if (authority && _started && !_kingOver)
            {
                if (RaceTime >= KingRoundSeconds) _kingOver = true;
                else
                {
                    KingBotsUpdate();
                    int k = KingSpotIndex;
                    var spot = KingSpot;
                    foreach (var p in Players)
                    {
                        if (p.left || (p.kingClaims & (1 << k)) != 0 || p.cell != spot.cell || p.dimension != spot.dim) continue;
                        int gained = KingValue(KingSpotLeft);
                        p.kingClaims |= 1 << k;
                        p.kingPoints += gained;
                        NoteKingScore(p, gained);
                    }
                }
            }
            if (authority) PublishKing(); else ReadKing();
            UpdateKingZone();
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        void NoteKingScore(RacePlayer p, int gained)
        {
            var purple = new Color(0.82f, 0.62f, 1f);
            InfectedFeed.Add((p.isLocal ? Loc.F($"+{gained}!  You took the zone.") : Loc.F($"{p.name} took the zone  +{gained}"), p.isLocal ? Gold : purple, Time.unscaledTime));
        }

        static readonly Color Gold = new Color(1f, 0.86f, 0.3f);

        /// <summary>The beam goes to the current zone (in its dimension's colour); the crown spins and bobs.</summary>
        void UpdateKingZone()
        {
            if (_kingZone == null) return;
            int k = KingSpotIndex;
            bool show = k >= 0 && State == SessionState.Racing;
            if (_kingZone.gameObject.activeSelf != show) _kingZone.gameObject.SetActive(show);
            if (!show) { UpdateKingGhosts(false, -1, Vector3.zero, false, 1f); return; }
            var spot = KingSpot;
            if (k != _kingZoneShown)
            {
                _kingZoneShown = k;
                _kingZone.position = MazeOf(spot.dim).CellCenter(spot.cell);
                // The pad, the solid beam and the crown: only in the zone's own dimension (the others get the broken beam).
                SetLayerDeep(_kingZone, _world.universes.universes[Mathf.Clamp(spot.dim, 0, _world.universes.ActiveCount - 1)].layer);
                var u = _world.universes.universes[Mathf.Clamp(spot.dim, 0, _world.universes.ActiveCount - 1)];
                var col = Color.Lerp(u.color, new Color(0.7f, 0.4f, 1f), 0.35f);
                _kingPadMat.SetColor("_BaseColor", col); _kingPadMat.SetColor("_EmissionColor", col * 1.6f);
                var beam = Color.Lerp(col, Color.white, 0.3f);
                _kingBeamMat.SetColor("_BaseColor", beam); _kingBeamMat.SetColor("_EmissionColor", beam * 2.2f);
                _kingGhostMat.SetColor("_BaseColor", beam); _kingGhostMat.SetColor("_EmissionColor", beam * 1.3f);
                if (_started && k > 0) InfectedFeed.Add((Loc.F($"The zone moved to dimension {spot.dim + 1}!"), new Color(0.82f, 0.62f, 1f), Time.unscaledTime));
            }
            _kingCrown.localRotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            _kingCrown.localPosition = new Vector3(0f, 3f + 0.2f * Mathf.Sin(Time.time * 2f), 0f);
            // On it or next to it, the beam and crown get out of the way (they'd hide you from the camera).
            var me = LocalPlayer;
            bool near = me != null && Mathf.Abs(me.cell.x - spot.cell.x) + Mathf.Abs(me.cell.y - spot.cell.y) <= 1;
            if (_kingBeam.gameObject.activeSelf == near) { _kingBeam.gameObject.SetActive(!near); _kingCrown.gameObject.SetActive(!near); }
            // Faded once you've scored from it.
            float pulse = me != null && ScoredHere(me) ? 0.35f : 0.8f + 0.35f * Mathf.Sin(Time.time * 4f);
            var bc = _kingBeamMat.GetColor("_BaseColor");
            _kingBeamMat.SetColor("_EmissionColor", bc * (2.2f * pulse));
            UpdateKingGhosts(true, spot.dim, _kingZone.position, near, pulse);
        }

        // ---------------- Lobby data ----------------

        void PublishKing()
        {
            if (!InSteamLobby) return;
            var sb = new System.Text.StringBuilder().Append(_round).Append('|').Append(_kingOver ? '1' : '0').Append('|');
            bool first = true;
            foreach (var p in Players)
            {
                if (p.kingPoints == 0 && p.kingClaims == 0) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(p.kingPoints).Append(':').Append(p.kingClaims);
            }
            string s = sb.ToString();
            if (s == _kingPublished) return;
            _kingPublished = s;
            SetData(KingKey, s);
        }

        void ReadKing()
        {
            var f = Data(KingKey).Split('|');
            if (f.Length < 3 || f[0] != _round.ToString()) return;
            if (f[1] == "1") _kingOver = true;
            foreach (var part in f[2].Split(','))
            {
                var q = part.Split(':');
                if (q.Length != 3 || !ulong.TryParse(q[0], out ulong id) || !int.TryParse(q[1], out int pts) || !int.TryParse(q[2], out int claims)) continue;
                var p = Players.Find(x => x.id == id);
                if (p == null) continue;
                if (pts > p.kingPoints) NoteKingScore(p, pts - p.kingPoints);
                p.kingPoints = pts;
                p.kingClaims = claims;
            }
            // (The host's clock decides, but don't wait on a host that's gone quiet.)
            if (_started && RaceTime >= KingRoundSeconds + 3f) _kingOver = true;
        }

        // ---------------- Bots (run by the host) ----------------

        /// <summary>
        /// Bots go for the zone, but not perfectly: they notice a new zone a moment late (sometimes
        /// wandering first), pause now and then at their own pace and take the odd wrong turn. Once
        /// they've scored from a zone they wander and shift dimensions, guessing where the next one
        /// will be.
        /// </summary>
        void KingBotsUpdate()
        {
            float now = Time.time;
            int k = KingSpotIndex;
            var spot = KingSpot;
            foreach (var p in Players)
            {
                if (!p.isBot || p.left) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + 0.3f + (float)_infRng.NextDouble() * 0.8f, nextShift = now + 2f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;

                var maze = MazeOf(p.dimension);
                float step = maze.cellSize / BaseSpeed;
                float pace = Mathf.Max(1.2f, p.botPace);

                // A new zone: noticed after a moment (longer if this bot is off guessing elsewhere).
                if (b.chaseId != (ulong)(k + 1))
                {
                    b.chaseId = (ulong)(k + 1);
                    b.chaseStarted = now + 0.6f + (float)_infRng.NextDouble() * 2.6f;
                }
                bool scored = (p.kingClaims & (1 << k)) != 0;
                if (scored || now < b.chaseStarted)
                {
                    // Guessing: wander, now and then jumping to another dimension.
                    Wander(p, b, maze, now, pauseChance: 0.15f);
                    if (!b.moving && b.nextThink <= now) b.nextThink = now + 0.3f;
                    continue;
                }

                var (shiftTo, dir, _) = FirstMoveToward(p.cell, p.dimension, spot.cell, spot.dim);
                float pause = Hitch(step * (pace - 1f) * 0.25f); // (an occasional hesitation, not a crawl)
                if (shiftTo >= 0)
                {
                    p.dimension = shiftTo;
                    b.wander = new Vector2Int(-1, -1);
                    b.nextThink = now + 0.35f + pause;
                }
                else if (dir.HasValue)
                {
                    var go = dir.Value;
                    if (_infRng.NextDouble() < 0.15)
                    {
                        var others = new List<Cardinal>();
                        foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                            if (d != go && maze.CanMove(p.cell, d) && maze.IsActive(p.cell + d.Step())) others.Add(d);
                        if (others.Count > 0) go = others[_infRng.Next(others.Count)];
                    }
                    Step(p, b, maze, go, now);
                    b.nextThink = b.stepEnds + pause;
                }
                else Wander(p, b, maze, now, pauseChance: 0f);
            }
        }

        // ---------------- The end ----------------

        /// <summary>Dimensional Royalty: most points (none higher), against 3 or more real players, not in a private lobby.</summary>
        void KingResults()
        {
            SetMember(FinishedKey, "1"); // (so the host reopens the lobby for the next round)
            var me = LocalPlayer;
            if (me == null || IsPrivate || me.kingPoints <= 0) return;
            int humans = 0;
            foreach (var p in Players) if (!p.isBot && !p.isTest) humans++;
            if (humans < KingRoyaltyPlayers) return;
            foreach (var p in Players) if (!p.isLocal && p.kingPoints > me.kingPoints) return;
            PlayerStats.RecordKingWin();
        }

        /// <summary>Points first; anyone who left at the bottom.</summary>
        List<RacePlayer> KingStandings()
        {
            var list = new List<RacePlayer>(Players);
            list.Sort((a, b) => a.left != b.left ? (a.left ? 1 : -1) : b.kingPoints.CompareTo(a.kingPoints));
            return list;
        }

        void KingCleanupZone()
        {
            if (_kingZone != null) Object.Destroy(_kingZone.gameObject);
            _kingZone = null; _kingCrown = null; _kingBeam = null;
            if (_kingPadMat != null) Object.Destroy(_kingPadMat);
            if (_kingBeamMat != null) Object.Destroy(_kingBeamMat);
            _kingPadMat = _kingBeamMat = null;
            foreach (var (root, _) in _kingGhosts) if (root != null) Object.Destroy(root.gameObject);
            _kingGhosts.Clear();
            if (_kingGoldMat != null) Object.Destroy(_kingGoldMat);
            _kingGoldMat = null;
            if (_kingGhostMat != null) Object.Destroy(_kingGhostMat);
            _kingGhostMat = null;
        }

        void KingCleanup()
        {
            KingCleanupZone();
            _kingSpots.Clear();
            _kingOver = false;
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a King of the Dimension game with bots and no network.</summary>
        public void TestKing(int bots, int botSeed = 6262)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.KingPool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }

        public string TestKingSpots() => string.Join(" ", _kingSpots.ConvertAll(s => $"{s.cell}d{s.dim + 1}"));
    }
}
