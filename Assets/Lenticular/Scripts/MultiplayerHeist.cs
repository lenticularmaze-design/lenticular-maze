using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Key Heist (Multiplayer Arcade). One key, one way out.
    /// - Always 9 dimensions and Normal rules; size, difficulty and shape random.
    /// - Everyone spawns spread out; the key lies on a tile (in every dimension) and is on the maps
    ///   from the start. The goal is hidden until 3:00 has passed.
    /// - Step on the key to take it. Catch the holder (same dimension, their tile or the next with no
    ///   wall between) to steal it. Whoever has just taken it is safe for 5 seconds: it can't be
    ///   stolen, and the goal's plasma barrier is up so they can't win in that time either.
    /// - Once the goal is open, the holder wins by reaching it. If nobody has after 10 minutes, no one does.
    /// - If the holder leaves, the key drops where they were and shows on the maps again.
    /// - The holder shows on everyone's map (on the map of their dimension) with the key icon.
    /// Nothing is recorded (leaderboards, ratings, records, race stats); escaping with the key
    /// against 3 or more real players, outside a private lobby, earns Locksmith.
    /// The host decides who has the key (lobby data) and runs any bots: a holder bot keeps away from
    /// the others (and heads for the goal once it can win); the rest hunt the key or its holder, on
    /// an out-of-date idea of where they are, with wrong turns and pauses.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float HeistGoalAt = 180f, HeistSafeSeconds = 5f, HeistMaxTime = 600f;
        /// <summary>Real players (you included) needed for the winner to earn Locksmith.</summary>
        public const int LocksmithPlayers = 3;

        const string HeistKey = "heist"; // lobby: "<round>|<over>|<holder id or 0>|<x>,<y>|<safe until>|<winner id or 0>|<id>:<seconds held>,..."

        ulong _keyHolder, _heistWinner, _lastHolderSeen;
        Vector2Int _keyCell;
        float _keySafeUntil = -1f;
        bool _heistOver, _goalAnnounced;
        string _heistPublished = "";
        Transform _heistKey;
        readonly List<Material> _heistMats = new List<Material>();

        public RacePlayer KeyHolder => _keyHolder == 0 ? null : Players.Find(p => p.id == _keyHolder);
        public bool HeistGoalOpen => _started && RaceTime >= HeistGoalAt;
        public float HeistGoalOpensIn => Mathf.Max(0f, HeistGoalAt - RaceTime);
        public float KeySafeLeft => Mathf.Max(0f, _keySafeUntil - RaceTime);
        public bool KeySafe => _keyHolder != 0 && RaceTime < _keySafeUntil;
        public RacePlayer HeistWinner => _heistWinner == 0 ? null : Players.Find(p => p.id == _heistWinner);
        public bool HeistOver => _heistOver;
        public Vector2Int LooseKeyCell => _keyCell;

        /// <summary>For the maps: the key on the ground (every map), or with its holder (their dimension's map).</summary>
        public static bool HeistKeyOnMap(int dim, out Vector2Int cell)
        {
            cell = default;
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !s.Settings.IsHeist || s._heistOver) return false;
            var h = s.KeyHolder;
            if (h == null) { cell = s._keyCell; return true; }
            int hDim = h.isLocal ? s._world.universes.Current : h.dimension;
            cell = h.isLocal ? s._world.mover.Cell : h.cell;
            return hDim == dim;
        }

        /// <summary>For the maps: show the goal (once it's open).</summary>
        public static bool HeistGoalShown => Instance != null && Instance.State == SessionState.Racing && Instance.Settings.IsHeist && Instance.HeistGoalOpen;

        // ---------------- Start ----------------

        void HeistBegin(long seed)
        {
            _keyHolder = _heistWinner = _lastHolderSeen = 0;
            _keySafeUntil = -1f;
            _heistOver = _goalAnnounced = false;
            _heistPublished = "";
            _infBots.Clear();
            InfectedFeed.Clear();
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 911));
            var g = _world.goal;
            var u = _world.universes;
            // Everyone's spawn, and the key's tile (the last of the spread-out spots; never the goal).
            var spots = Spawns(u.universes[0].maze, Players.Count + 1, Mathf.Max(1, u.ActiveCount), seed);
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                var (cell, dim) = OffHoles(spots[i].cell, spots[i].dim);   // (Master mazes: never spawn on a hole)
                p.cell = cell;
                p.dimension = dim;
                p.keyHeld = 0f;
                if (p.isLocal) _world.UseArcadeStart(cell, dim);
            }
            _keyCell = spots[Players.Count].cell;
            if (_keyCell == g.endCell) _keyCell = spots[0].cell == g.endCell ? g.startCell : spots[(Players.Count + 1) / 2].cell;
            if (g.plasmaField != null)
            {
                g.plasmaField.position = u.universes[0].maze.CellCenter(g.endCell);
                g.plasmaField.gameObject.SetActive(false);
            }
            _world.ShowArcadeGoal(false);
            BuildHeistKey();
        }

        /// <summary>The key: a brass bow, shaft and bits, glowing a little.</summary>
        void BuildHeistKey()
        {
            HeistCleanupKey();
            var brass = Glow(new Color(0.95f, 0.72f, 0.3f), 0.9f);
            _heistMats.Add(brass);
            var root = new GameObject("HeistKey").transform;
            var body = new GameObject("Body").transform;
            body.SetParent(root, false);
            body.localRotation = Quaternion.Euler(0f, 0f, 90f);                    // standing up, bow on top
            Prim(PrimitiveType.Cylinder, body, new Vector3(0.42f, 0f, 0f), new Vector3(0.42f, 0.05f, 0.42f), brass);   // bow
            body.GetChild(0).localRotation = Quaternion.Euler(90f, 0f, 0f);
            Prim(PrimitiveType.Cube, body, new Vector3(-0.08f, 0f, 0f), new Vector3(0.62f, 0.09f, 0.09f), brass);      // shaft
            Prim(PrimitiveType.Cube, body, new Vector3(-0.26f, -0.1f, 0f), new Vector3(0.08f, 0.14f, 0.08f), brass);   // bits
            Prim(PrimitiveType.Cube, body, new Vector3(-0.38f, -0.12f, 0f), new Vector3(0.08f, 0.18f, 0.08f), brass);
            var light = new GameObject("Glow").AddComponent<Light>();
            light.transform.SetParent(root, false);
            light.type = LightType.Point; light.range = 4f; light.intensity = 1.6f; light.color = new Color(1f, 0.8f, 0.4f);
            light.shadows = LightShadows.None;
            _heistKey = root;
        }

        // ---------------- Each frame ----------------

        void HeistUpdate()
        {
            var me = LocalPlayer;
            if (me != null) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; me.facing = _world.mover.Facing; }
            bool authority = !InSteamLobby || IsHost;
            float t = RaceTime;

            if (authority && _started && !_heistOver)
            {
                var holder = KeyHolder;
                // The holder left: the key drops where they were.
                if (holder != null && holder.left) { _keyCell = holder.cell; _keyHolder = 0; holder = null; NoteHolderChange(); }

                HeistBotsUpdate();

                if (holder == null)
                {
                    foreach (var p in Players)
                        if (!p.left && p.cell == _keyCell) { TakeKey(p, t); break; }
                }
                else
                {
                    holder.keyHeld += Time.deltaTime;
                    if (t >= _keySafeUntil)
                        foreach (var p in Players)
                            if (p != holder && !p.left && Caught(p, holder)) { TakeKey(p, t); holder = p; break; }
                    // Out through the goal (open, and not in the safe 5 seconds).
                    if (HeistGoalOpen && t >= _keySafeUntil && holder.cell == _world.goal.endCell)
                    {
                        _heistWinner = holder.id;
                        _heistOver = true;
                    }
                }
                if (t >= HeistMaxTime) _heistOver = true;
            }
            if (authority) PublishHeist(); else ReadHeist();

            NoteHolderChange();
            if (HeistGoalOpen && !_goalAnnounced)
            {
                _goalAnnounced = true;
                InfectedFeed.Add((Loc.T("The goal is open! Get the key there."), new Color(0.55f, 1f, 0.55f), Time.unscaledTime));
            }

            // The goal: hidden until 3:00; its barrier is up while the key is newly taken.
            var g = _world.goal;
            _world.ShowArcadeGoal(HeistGoalOpen);
            bool barrier = HeistGoalOpen && KeySafe && !_heistOver;
            g.barrierUp = barrier;
            if (g.plasmaField != null && g.plasmaField.gameObject.activeSelf != barrier) g.plasmaField.gameObject.SetActive(barrier);

            UpdateHeistKey();
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        void TakeKey(RacePlayer p, float t)
        {
            _keyHolder = p.id;
            _keySafeUntil = t + HeistSafeSeconds;
            // The barrier goes up at once (not next frame), so a step into the goal can't slip through.
            if (HeistGoalOpen) _world.goal.barrierUp = true;
        }

        /// <summary>Who took the key from whom (or that it dropped), into the feed.</summary>
        void NoteHolderChange()
        {
            if (_keyHolder == _lastHolderSeen) return;
            var before = _lastHolderSeen == 0 ? null : Players.Find(p => p.id == _lastHolderSeen);
            var now = KeyHolder;
            _lastHolderSeen = _keyHolder;
            var brass = new Color(1f, 0.78f, 0.38f);
            // (Translated as it goes into the feed; each case a whole sentence.)
            if (now == null)
                InfectedFeed.Add((before != null ? Loc.F($"{before.name} left: the key dropped!") : Loc.T("The holder left: the key dropped!"), brass, Time.unscaledTime));
            else if (before == null)
                InfectedFeed.Add((now.isLocal ? Loc.T("You grabbed the key!") : Loc.F($"{now.name} grabbed the key!"), brass, Time.unscaledTime));
            else
                InfectedFeed.Add((before.isLocal ? Loc.F($"{now.name} stole the key from you!")
                    : now.isLocal ? Loc.F($"You stole the key from {before.name}!") : Loc.F($"{now.name} stole the key from {before.name}!"), brass, Time.unscaledTime));
        }

        /// <summary>The key bobs on its tile, or floats over its holder's head (hidden if you can't see them).</summary>
        void UpdateHeistKey()
        {
            if (_heistKey == null) return;
            var holder = KeyHolder;
            bool show = State == SessionState.Racing && !_heistOver;
            Vector3 pos = default;
            if (show)
            {
                if (holder == null) pos = MazeOf(0).CellCenter(_keyCell) + Vector3.up * (1.4f + 0.2f * Mathf.Sin(Time.time * 2.5f));
                else if (holder.isLocal) pos = _world.mover.transform.position + Vector3.up * 2.75f;
                else if (holder.ghost != null && holder.ghost.gameObject.activeInHierarchy) pos = holder.ghost.position + Vector3.up * 2.75f;
                else show = false;
            }
            if (_heistKey.gameObject.activeSelf != show) _heistKey.gameObject.SetActive(show);
            if (!show) return;
            _heistKey.position = pos;
            _heistKey.rotation = Quaternion.Euler(0f, Time.time * 120f, 0f);
            _heistKey.localScale = Vector3.one * (holder == null ? 1.2f : 0.8f);
        }

        // ---------------- Lobby data ----------------

        void PublishHeist()
        {
            if (!InSteamLobby) return;
            var sb = new System.Text.StringBuilder();
            sb.Append(_round).Append('|').Append(_heistOver ? '1' : '0').Append('|').Append(_keyHolder).Append('|')
              .Append(_keyCell.x).Append(',').Append(_keyCell.y).Append('|')
              .Append(_keySafeUntil.ToString("0.##", CultureInfo.InvariantCulture)).Append('|').Append(_heistWinner).Append('|');
            bool first = true;
            foreach (var p in Players)
            {
                if (p.keyHeld <= 0f) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(Mathf.FloorToInt(p.keyHeld));   // (whole seconds: the data only changes once a second)
            }
            string s = sb.ToString();
            if (s == _heistPublished) return;
            _heistPublished = s;
            SetData(HeistKey, s);
        }

        void ReadHeist()
        {
            var f = Data(HeistKey).Split('|');
            if (f.Length < 7 || f[0] != _round.ToString()) return;
            _heistOver = f[1] == "1";
            ulong.TryParse(f[2], out _keyHolder);
            var xy = f[3].Split(',');
            if (xy.Length == 2 && int.TryParse(xy[0], out int x) && int.TryParse(xy[1], out int y)) _keyCell = new Vector2Int(x, y);
            float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out _keySafeUntil);
            ulong.TryParse(f[5], out _heistWinner);
            foreach (var part in f[6].Split(','))
            {
                var q = part.Split(':');
                if (q.Length != 2 || !ulong.TryParse(q[0], out ulong id) || !int.TryParse(q[1], out int secs)) continue;
                var p = Players.Find(z => z.id == id);
                if (p != null) p.keyHeld = secs;
            }
            // (A host that's gone quiet doesn't hold the game up forever.)
            if (_started && RaceTime >= HeistMaxTime + 3f) _heistOver = true;
        }

        // ---------------- Bots (run by the host) ----------------

        /// <summary>
        /// Holder bots keep away from the others (running, or now and then slipping into another
        /// dimension) and head for the goal once it's open and they're out of the safe 5 seconds.
        /// The rest go for a loose key, or chase the holder on where they last "saw" them (refreshed
        /// every couple of seconds). All of them hesitate, take wrong turns and notice changes late.
        /// </summary>
        void HeistBotsUpdate()
        {
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p.isBot || p.left) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + 0.3f + (float)_infRng.NextDouble() * 0.8f, nextShift = now + 2f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;
                if (_keyHolder == p.id) ThinkHolder(p, b, now);
                else ThinkHunter(p, b, now);
            }
        }

        float BotPause(RacePlayer p, MazeLayout maze) => Hitch(maze.cellSize / BaseSpeed * (Mathf.Max(1.2f, p.botPace) - 1f) * 0.3f);

        /// <summary>A step along the way, sometimes the wrong way, then a short hesitation.</summary>
        void ImperfectStep(RacePlayer p, InfBot b, Cardinal dir, float now, double wrongTurn)
        {
            var maze = MazeOf(p.dimension);
            // Partway down a wrong passage: on down it a little further first.
            if (DetourStep(p, b, maze, now)) { b.nextThink = b.stepEnds + BotPause(p, maze); return; }
            float pace = Mathf.Max(1.2f, p.botPace);
            if (_infRng.NextDouble() < WrongTurnFor(pace, wrongTurn))
            {
                var others = new List<Cardinal>();
                foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                    if (d != dir && maze.CanMove(p.cell, d) && maze.IsActive(p.cell + d.Step())) others.Add(d);
                if (others.Count > 0) { dir = others[_infRng.Next(others.Count)]; b.detour = DetourLength(pace) / 2; } // (a slower bot strays further)
            }
            // (Never into the goal tile while its barrier is up.)
            if (KeySafe && HeistGoalOpen && p.cell + dir.Step() == _world.goal.endCell) { b.nextThink = now + 0.3f; return; }
            Step(p, b, maze, dir, now);
            b.nextThink = b.stepEnds + BotPause(p, maze);
        }

        /// <summary>Follow a route (walking and shifting); false if there's no way.</summary>
        bool RouteTo(RacePlayer p, InfBot b, Vector2Int cell, int dim, float now, double wrongTurn)
        {
            var (shiftTo, dir, _) = FirstMoveToward(p.cell, p.dimension, cell, dim);
            if (shiftTo >= 0 && !BotMayShift(p, now))
            {
                // (The Minotaur: a runner waits between shifts; head for the same spot in this dimension meanwhile.)
                (_, dir, _) = FirstMoveToward(p.cell, p.dimension, cell, p.dimension);
                if (!dir.HasValue) { b.nextThink = now + 0.3f; return true; }
                ImperfectStep(p, b, dir.Value, now, wrongTurn);
                return true;
            }
            if (shiftTo >= 0)
            {
                NoteBotShift(p, now);
                p.dimension = shiftTo;
                b.wander = new Vector2Int(-1, -1);
                b.nextThink = now + 0.4f + BotPause(p, MazeOf(shiftTo));
                return true;
            }
            if (!dir.HasValue) return false;
            ImperfectStep(p, b, dir.Value, now, wrongTurn);
            return true;
        }

        void ThinkHolder(RacePlayer p, InfBot b, float now)
        {
            var maze = MazeOf(p.dimension);
            // The nearest hunter close by in this dimension.
            var dist = Distances(maze, p.cell, 6);
            RacePlayer threat = null;
            int best = int.MaxValue;
            foreach (var o in Players)
            {
                if (o == p || o.left || o.dimension != p.dimension) continue;
                int d = dist[o.cell.y * maze.size + o.cell.x];
                if (d >= 0 && d < best) { best = d; threat = o; }
            }
            bool canWin = HeistGoalOpen && !KeySafe;
            if (threat != null && !(canWin && best > 3))
            {
                if (now >= b.nextShift && _world.universes.ActiveCount > 1 && _infRng.NextDouble() < 0.45)
                {
                    ShiftBot(p, b, now);
                    b.nextShift = now + 3f + (float)_infRng.NextDouble() * 3f;
                    return;
                }
                // Run: the open way furthest from them.
                var fromThreat = Distances(maze, threat.cell, 30);
                Cardinal? runDir = null;
                int far = fromThreat[p.cell.y * maze.size + p.cell.x];
                foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                {
                    if (!maze.CanMove(p.cell, d) || !maze.IsActive(p.cell + d.Step())) continue;
                    var n = p.cell + d.Step();
                    int dd = fromThreat[n.y * maze.size + n.x];
                    if (dd > far) { far = dd; runDir = d; }
                }
                if (runDir.HasValue) { ImperfectStep(p, b, runDir.Value, now, 0.1); return; }
            }
            if (HeistGoalOpen && RouteTo(p, b, _world.goal.endCell, -1, now, 0.12)) return;
            Wander(p, b, maze, now, pauseChance: 0.1f);
        }

        void ThinkHunter(RacePlayer p, InfBot b, float now)
        {
            var holder = KeyHolder;
            // Something changed (the key was taken or stolen): noticed after a moment.
            if (b.chaseId != _keyHolder + 1)
            {
                b.chaseId = _keyHolder + 1;
                b.chaseStarted = now + 0.6f + (float)_infRng.NextDouble() * 1.4f;
                b.pingAt = -99f;
            }
            if (now < b.chaseStarted) { Wander(p, b, MazeOf(p.dimension), now, pauseChance: 0.2f); return; }

            if (holder == null)
            {
                if (RouteTo(p, b, _keyCell, -1, now, 0.12)) return;
            }
            else
            {
                if (now - b.pingAt >= 2.2f) { b.pingAt = now; b.pingCell = holder.cell; b.pingDim = holder.dimension; }
                // Close by in the same dimension: after them directly. Otherwise to where they were last seen.
                var maze = MazeOf(p.dimension);
                bool near = holder.dimension == p.dimension && Mathf.Abs(holder.cell.x - p.cell.x) + Mathf.Abs(holder.cell.y - p.cell.y) <= 4;
                if (near && StepToward(p, b, maze, holder.cell, now)) { b.nextThink = b.stepEnds + BotPause(p, maze); return; }
                if (p.cell != b.pingCell || p.dimension != b.pingDim)
                    if (RouteTo(p, b, b.pingCell, b.pingDim, now, 0.15)) return;
            }
            Wander(p, b, MazeOf(p.dimension), now, pauseChance: 0.1f);
        }

        // ---------------- The end ----------------

        /// <summary>Locksmith: you escaped with the key, against 3 or more real players, not in a private lobby.</summary>
        void HeistResults()
        {
            SetMember(FinishedKey, "1"); // (so the host reopens the lobby for the next round)
            var me = LocalPlayer;
            if (me == null || IsPrivate || _heistWinner != me.id) return;
            int humans = 0;
            foreach (var p in Players) if (!p.isBot && !p.isTest) humans++;
            if (humans >= LocksmithPlayers) PlayerStats.RecordHeistWin();
        }

        /// <summary>The winner first, then by how long each held the key; anyone who left at the bottom.</summary>
        List<RacePlayer> HeistStandings()
        {
            var list = new List<RacePlayer>(Players);
            list.Sort((a, b) =>
            {
                if (a.left != b.left) return a.left ? 1 : -1;
                bool wa = a.id == _heistWinner && _heistWinner != 0, wb = b.id == _heistWinner && _heistWinner != 0;
                if (wa != wb) return wa ? -1 : 1;
                return b.keyHeld.CompareTo(a.keyHeld);
            });
            return list;
        }

        void HeistCleanupKey()
        {
            if (_heistKey != null) Object.Destroy(_heistKey.gameObject);
            _heistKey = null;
            foreach (var m in _heistMats) if (m != null) Object.Destroy(m);
            _heistMats.Clear();
        }

        void HeistCleanup()
        {
            HeistCleanupKey();
            if (_world != null && _world.goal != null)
            {
                _world.goal.barrierUp = false;
                if (_world.goal.plasmaField != null && Settings.IsHeist) _world.goal.plasmaField.gameObject.SetActive(false);
            }
            _heistOver = false;
            _keyHolder = 0;
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a Key Heist game with bots and no network.</summary>
        public void TestHeist(int bots, int botSeed = 7373)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.HeistPool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }

        /// <summary>Test only: move the game clock on (seconds), e.g. to open the goal.</summary>
        public void TestSkip(float seconds) => _raceStartAt -= (long)seconds;
    }
}
