using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Infected (Multiplayer Arcade). One player starts as a zombie; a zombie infects a survivor by
    /// reaching their tile (or the next tile, with no wall between) while both are in the same
    /// dimension. Everyone infected becomes a zombie too.
    /// - The map: a random Medium or Large maze, Normal rules, no goal. Everyone spawns on a random
    ///   tile in a random dimension, spread apart (worked out from the seed, so every computer agrees).
    /// - Zombies wear the zombie runner and move 25% faster.
    /// - The round lasts 3 minutes, plus 30 seconds for each player infected. Survivors win if any
    ///   are left when time runs out; the zombies win if everyone is infected.
    /// - If no zombie is left in the round (the only zombie left), a survivor is picked at random to
    ///   be the new one.
    /// - Nothing is recorded: no leaderboards, ratings, records or race stats. Being the only survivor
    ///   when time runs out (3 or more players) earns the secret title Last Man Standing.
    /// You only see other players in your own dimension, and the map shows only those close by in
    /// your dimension, so shifting is how you hide.
    ///
    /// The lobby's host decides who's infected and runs the bots (they chase and flee as the round
    /// goes, so they can't be planned in advance like race bots); the state travels in lobby data
    /// (so a new host picks up if the host leaves) and bot positions in messages.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float InfectedRoundSeconds = 180f, InfectedBonusSeconds = 30f, ZombieSpeed = 1.25f;
        /// <summary>Real players (you included) needed for the zombies to earn The Horde.</summary>
        public const int HordePlayers = 3;
        /// <summary>Infected: how near (in tiles) a player in your dimension must be to show on your map.</summary>
        public const int MapRadarCells = 8;
        /// <summary>The fewest players (bots included) for a sole survivor to earn Last Man Standing.</summary>
        public const int LastManStandingPlayers = 3;

        /// <summary>
        /// Tracking: a survivor who stays on one tile, or in one dimension, for this long shows on the
        /// zombies' maps (a flashing red dot with a halo, in the dimension they're in, wherever they go).
        /// Moving (if they stayed on one tile) or shifting (if they stayed in one dimension) starts a
        /// countdown; TrackedTailSeconds later they drop off the maps.
        /// </summary>
        public const float TrackAfterSeconds = 10f, TrackedTailSeconds = 5f;

        const string InfectedKey = "inf"; // lobby: "<round>|<over 0/1>|<survivors won 0/1>|<end server time>|<id>:<at>:<zero>,..."

        double _infEnd;
        float _infEndedAt = -1f;   // race time the round ended (-1 while it runs): where the score clocks stop
        bool _infOver, _infSurvivorsWon, _wasAuthority;
        string _infPublished = "";
        float _baseMoveSpeed = -1f;
        System.Random _infRng = new System.Random();

        /// <summary>Infected: what's happened lately (shown for a few seconds under the timer).</summary>
        public readonly List<(string text, Color color, float at)> InfectedFeed = new List<(string, Color, float)>();

        /// <summary>This race is an Infected round.</summary>
        public bool InfectedRound => Settings.IsInfected && (State == SessionState.Racing || State == SessionState.Results);

        /// <summary>Seconds left in the round (the full 5 minutes until GO).</summary>
        public float InfectedTimeLeft => !_started ? InfectedRoundSeconds : Mathf.Max(0f, (float)(_infEnd - ServerNowPrecise()));
        public bool InfectedOver => _infOver;
        public bool SurvivorsWon => _infSurvivorsWon;

        public int SurvivorCount { get { int n = 0; foreach (var p in Players) if (!p.left && !p.infected) n++; return n; } }

        public RacePlayer LocalPlayer => Players.Find(p => p.isLocal);

        /// <summary>Who decides: the lobby's host (or this computer, in a test round with no lobby).</summary>
        bool InfectedAuthority => !InSteamLobby || IsHost;

        float BaseSpeed => _baseMoveSpeed > 0f ? _baseMoveSpeed : _world.mover.moveSpeed;

        /// <summary>How fast a player's figure moves (zombies faster).</summary>
        float SpeedOf(RacePlayer p) => BaseSpeed * (Settings.IsInfected && p.infected ? ZombieSpeed
            : Settings.IsPotato && p.id == _bombHolder && _bombHolder != 0 ? PotatoSpeed
            : Settings.IsMinotaur && p.id == _minoId ? (MinoBlitzing ? MinoBlitzSpeed : 1f)   // (its speed edge is MinoPaceBonus, on top of momentum)
            : Settings.IsPropHunt && !p.seeker ? PropHiderSpeed : 1f);

        /// <summary>The runner a player's figure should show (Infected: zombies as the zombie).</summary>
        int DisplayRunner(RacePlayer p)
        {
            if (Settings.IsInfected && p.infected) return RunnerLibrary.ZombieIndex;
            if (Settings.IsMinotaur) return p.id == _minoId ? MinoRunner : MinoRunnerSkin;   // (every runner a gladiator: user's rule)
            return p.isBot && p.ownRunner >= 0 ? p.ownRunner : p.runner;
        }

        /// <summary>Infected: is this survivor being tracked (on the zombies' maps)?</summary>
        public bool IsTracked(RacePlayer p) => Settings.IsInfected && p != null && !p.infected && !p.left && p.trackReason != 0;

        /// <summary>Your map shows this player as tracked: you're a zombie and they're tracked.</summary>
        public bool ShowTrackedOnMap(RacePlayer o)
        {
            var me = LocalPlayer;
            return me != null && me.infected && IsTracked(o) && State == SessionState.Racing;
        }

        /// <summary>Survivors being tracked right now.</summary>
        public List<RacePlayer> TrackedPlayers() => Players.FindAll(IsTracked);

        /// <summary>Seconds of tracking left once the countdown has started (-1 while it hasn't).</summary>
        public float TrackedTimeLeft(RacePlayer p) => p.trackEndsAt < 0f ? -1f : Mathf.Max(0f, p.trackEndsAt - RaceTime);

        /// <summary>Host: tracking. Too long on one tile or in one dimension, and the zombies see you until you move / shift (and 5 s after).</summary>
        void UpdateTracking()
        {
            float now = RaceTime;
            foreach (var p in Players)
            {
                if (p.left || p.infected) { p.trackReason = 0; p.trackEndsAt = -1f; continue; }
                if (p.cell != p.lastCell)
                {
                    p.lastCell = p.cell;
                    p.stillSince = now;
                    if (p.trackReason == 1 && p.trackEndsAt < 0f) p.trackEndsAt = now + TrackedTailSeconds;
                }
                if (p.dimension != p.lastDim)
                {
                    p.lastDim = p.dimension;
                    p.dimSince = now;
                    if (p.trackReason == 2 && p.trackEndsAt < 0f) p.trackEndsAt = now + TrackedTailSeconds;
                }
                if (p.trackReason != 0)
                {
                    if (p.trackEndsAt >= 0f && now >= p.trackEndsAt) { p.trackReason = 0; p.trackEndsAt = -1f; }
                }
                else if (now - p.stillSince >= TrackAfterSeconds) p.trackReason = 1;      // (sitting still counts first)
                else if (now - p.dimSince >= TrackAfterSeconds) p.trackReason = 2;
            }
        }

        static int Quadrant(Vector2Int c, int size) => (c.x >= size / 2 ? 1 : 0) + (c.y >= size / 2 ? 2 : 0);

        /// <summary>The map: in Infected, only players close by in your own dimension.</summary>
        public bool ShowsOnMap(RacePlayer o)
        {
            if (Settings.IsCoins || Settings.IsPropHunt) return false;   // (Coin Rush, Prop Hunt: other players never show on the maps)
            if (Settings.IsMinotaur)
            {
                // The Minotaur sees every free runner in its dimension; runners see only themselves.
                // (and, for a moment after its hunt roar, every free runner in every dimension).
                return LocalIsMinotaur && MinoFree(o) && (o.dimension == _world.universes.Current || MinoHuntShowing);
            }
            if (o.outAt >= 0f) return false;         // (knocked out: watching, not playing)
            if (Settings.IsPotato) return PotatoShowsOnMap(o);
            if (!Settings.IsInfected) return true;
            var c = _world.mover.Cell;
            return o.dimension == _world.universes.Current && Mathf.Abs(o.cell.x - c.x) + Mathf.Abs(o.cell.y - c.y) <= MapRadarCells;
        }

        // ---------------- Start ----------------

        /// <summary>After the maze is built and everyone's in Players: spawns, the first zombie, your role.</summary>
        void InfectedBegin(long seed)
        {
            _infOver = _infSurvivorsWon = false;
            _infEndedAt = -1f;
            _infEnd = _raceStartAt + (double)InfectedRoundSeconds; // (double: server time is too big for a float)
            _infPublished = "";
            _infBots.Clear();
            InfectedFeed.Clear();
            _wasAuthority = InfectedAuthority;
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 977));
            if (_baseMoveSpeed < 0f) _baseMoveSpeed = _world.mover.moveSpeed;

            // Everyone's spawn (the same list on every computer: same maze, same seed, same order).
            var u = _world.universes;
            var spawns = Spawns(u.universes[0].maze, Players.Count, Mathf.Max(1, u.ActiveCount), seed);
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.infected = false; p.infectedAt = -1f; p.patientZero = false; p.seenInfected = false; p.infections = 0;
                p.cell = spawns[i].cell;
                p.dimension = spawns[i].dim;
                p.trackReason = 0; p.trackEndsAt = -1f; p.stillSince = p.dimSince = 0f; // (race time 0 = GO)
                p.lastCell = p.cell; p.lastDim = p.dimension;
                if (p.isLocal) _world.UseArcadeStart(spawns[i].cell, spawns[i].dim);
            }

            // The first zombie: from the host's lobby data, or picked here (a test round, or no data yet).
            if (!ReadInfected() && InfectedAuthority) PickZombie(patientZero: true);
            ApplyLocalRole();
        }

        /// <summary>Spread-out spawn tiles (and a dimension each) for count players.</summary>
        static List<(Vector2Int cell, int dim)> Spawns(MazeLayout maze, int count, int dims, long seed)
        {
            var rng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ 0x51ED));
            var cells = new List<Vector2Int>();
            for (int y = 0; y < maze.size; y++)
                for (int x = 0; x < maze.size; x++)
                    if (maze.IsActive(new Vector2Int(x, y))) cells.Add(new Vector2Int(x, y));
            for (int i = cells.Count - 1; i > 0; i--) { int j = rng.Next(i + 1); (cells[i], cells[j]) = (cells[j], cells[i]); }

            var picked = new List<Vector2Int>();
            // As far apart as possible: start wanting a third of the maze between spawns, relax if it won't fit.
            for (int gap = Mathf.Max(4, maze.size / 3); picked.Count < count && gap >= 0; gap--)
                foreach (var c in cells)
                {
                    if (picked.Count >= count) break;
                    bool ok = !picked.Contains(c);
                    foreach (var q in picked) if (Mathf.Abs(q.x - c.x) + Mathf.Abs(q.y - c.y) < gap) { ok = false; break; }
                    if (ok) picked.Add(c);
                }
            var list = new List<(Vector2Int, int)>();
            for (int i = 0; i < count; i++) list.Add((picked[i % Mathf.Max(1, picked.Count)], rng.Next(dims)));
            return list;
        }

        /// <summary>Host: a random player still in the round (not infected) becomes a zombie.</summary>
        void PickZombie(bool patientZero)
        {
            var choices = Players.FindAll(p => !p.left && !p.infected);
            if (choices.Count == 0) return;
            var z = choices[_infRng.Next(choices.Count)];
            z.infected = true;
            z.patientZero = true;
            z.infectedAt = RaceTime;
        }

        // ---------------- Each frame ----------------

        void InfectedUpdate()
        {
            var me = LocalPlayer;
            if (me != null)
            {
                me.cell = _world.mover.Cell;
                me.dimension = _world.universes.Current;
                me.facing = _world.mover.Facing;
            }

            if (!InfectedAuthority) { ReadInfected(); _wasAuthority = false; }
            else if (_started && !_infOver)
            {
                // No zombie left in the round (the only one left): a new one, picked at random.
                bool anyZombie = false;
                int active = 0;
                foreach (var p in Players) if (!p.left) { active++; if (p.infected) anyZombie = true; }
                if (!anyZombie && active >= 2) PickZombie(patientZero: true);

                // Just became the host (the old one left): the idle clocks start from now.
                if (!_wasAuthority)
                    foreach (var p in Players) { p.stillSince = p.dimSince = RaceTime; p.lastCell = p.cell; p.lastDim = p.dimension; }
                _wasAuthority = true;
                UpdateTracking();
                InfectedBotsUpdate();

                // Catches.
                foreach (var z in Players)
                {
                    if (z.left || !z.infected) continue;
                    foreach (var s in Players)
                    {
                        if (s.left || s.infected || !Caught(z, s)) continue;
                        s.infected = true;
                        s.infectedAt = RaceTime;
                        z.infections++;
                        _infEnd += InfectedBonusSeconds;
                    }
                }

                int survivors = SurvivorCount;
                if (survivors == 0 || active < 2) EndInfected(survivors > 0);
                else if (ServerNowPrecise() >= _infEnd) EndInfected(true);
            }
            if (InfectedAuthority) PublishInfected();

            NoteNewInfections();
            ApplyLocalRole();
        }

        /// <summary>Has zombie z caught survivor s: same dimension, same tile or the next tile with no wall between?</summary>
        bool Caught(RacePlayer z, RacePlayer s)
        {
            if (z.dimension != s.dimension) return false;
            if (z.cell == s.cell) return true;
            var d = s.cell - z.cell;
            if (Mathf.Abs(d.x) + Mathf.Abs(d.y) != 1) return false;
            int dim = Mathf.Clamp(z.dimension, 0, _world.universes.ActiveCount - 1);
            var maze = _world.universes.universes[dim].maze;
            var dir = d.x > 0 ? Cardinal.East : d.x < 0 ? Cardinal.West : d.y > 0 ? Cardinal.North : Cardinal.South;
            return maze != null && maze.CanMove(z.cell, dir);
        }

        void EndInfected(bool survivorsWon)
        {
            _infOver = true;
            _infEndedAt = RaceTime;
            _infSurvivorsWon = survivorsWon;
        }

        /// <summary>You: a zombie wears the zombie and walks 25% faster.</summary>
        void ApplyLocalRole()
        {
            var me = LocalPlayer;
            if (me == null) return;
            bool zombie = me.infected && !_infOver;
            _world.SetRunnerOverride(zombie ? RunnerLibrary.ZombieIndex : -1);
            _world.mover.moveSpeed = BaseSpeed * (zombie ? ZombieSpeed : 1f);
        }

        /// <summary>A newly infected player goes in the feed (and the first zombie is announced).</summary>
        void NoteNewInfections()
        {
            foreach (var p in Players)
            {
                if (!p.infected || p.seenInfected) continue;
                p.seenInfected = true;
                string who = p.isLocal ? "You" : p.name;
                if (p.patientZero)
                    InfectedFeed.Add((p.isLocal ? Loc.T("You're the zombie! Catch the survivors.") : Loc.F($"{p.name} is the zombie!"), new Color(0.55f, 1f, 0.4f), Time.unscaledTime));
                else
                    InfectedFeed.Add((p.isLocal ? Loc.T("You've been infected!  +30 s") : Loc.F($"{who} was infected!  +30 s"), new Color(0.55f, 1f, 0.4f), Time.unscaledTime));
            }
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        /// <summary>Put things back after an Infected round: your own runner and speed.</summary>
        void InfectedCleanup()
        {
            if (_world == null) return;
            _world.SetRunnerOverride(-1);
            if (_baseMoveSpeed > 0f) _world.mover.moveSpeed = _baseMoveSpeed;
            _baseMoveSpeed = -1f;
            _infBots.Clear();
            InfectedFeed.Clear();
        }

        /// <summary>The round is over: tell the lobby you're done, and note a survival (Last Man Standing).</summary>
        void InfectedResults()
        {
            SetMember(FinishedKey, "1"); // (so the host reopens the lobby for the next round)
            var me = LocalPlayer;
            if (me == null) return;
            // The Horde: the zombies infected everyone, and you're one of them (3+ real players, not private).
            if (me.infected && !_infSurvivorsWon && !IsPrivate)
            {
                int humans = 0;
                foreach (var p in Players) if (!p.isBot && !p.isTest) humans++;
                if (humans >= HordePlayers && SurvivorCount == 0) PlayerStats.RecordHordeWin();
            }
            if (me.infected || !_infSurvivorsWon) return;
            int survivors = SurvivorCount;
            // (Last Man Standing never counts in a private lobby.)
            PlayerStats.RecordInfectedSurvival(sole: survivors == 1 && Players.Count >= LastManStandingPlayers && !IsPrivate);
        }

        /// <summary>
        /// Infected standings (user's rule): survivors share 1st; then zombies by their score clock
        /// (see <see cref="InfectedScore"/>); anyone who left at the bottom.
        /// </summary>
        List<RacePlayer> InfectedStandings()
        {
            var list = new List<RacePlayer>(Players);
            list.Sort(InfectedOrder);
            return list;
        }

        /// <summary>Seconds each catch counts for, and the first zombie's starting score (user's rules).</summary>
        public const float InfectedCatchCredit = 60f, InfectedFirstZombieBase = 180f;

        /// <summary>The moment the score clocks read: now while the round runs, the end once it's over.</summary>
        public float InfectedNow => _infOver && _infEndedAt >= 0f ? _infEndedAt : RaceTime;

        /// <summary>
        /// A player's score clock (user's rules). A survivor's counts up from 0. Once infected it
        /// stops and counts back down for as long as they're a zombie, and every catch adds 1:00. The
        /// first zombie starts at 3:00 and counts down from the start (one picked later because no
        /// zombie was left starts from whichever is more: 3:00 or the time they'd lasted). It can go
        /// below zero. Survivors always place above zombies whatever the clocks say.
        /// </summary>
        public float InfectedScore(RacePlayer p)
        {
            float now = InfectedNow;
            if (!p.infected) return now;
            float at = Mathf.Clamp(p.infectedAt, 0f, now);
            float start = p.patientZero ? Mathf.Max(InfectedFirstZombieBase, at) : at;
            return start - (now - at) + InfectedCatchCredit * p.infections;
        }

        static int InfectedRank(RacePlayer p) => p.left ? 2 : p.infected ? 1 : 0;

        int InfectedOrder(RacePlayer a, RacePlayer b)
        {
            int ra = InfectedRank(a), rb = InfectedRank(b);
            if (ra != rb) return ra.CompareTo(rb);
            if (ra != 1) return a.id.CompareTo(b.id);                        // (equal: a fixed order)
            float sa = InfectedScore(a), sb = InfectedScore(b);
            if (Mathf.Abs(sa - sb) >= 0.05f) return sb.CompareTo(sa);
            return a.id.CompareTo(b.id);
        }

        /// <summary>Infected: do these two share a place (survivors; or zombies whose score clocks read the same)?</summary>
        bool InfectedSamePlace(RacePlayer a, RacePlayer b)
        {
            int ra = InfectedRank(a);
            if (ra != InfectedRank(b)) return false;
            if (ra != 1) return true;
            return Mathf.Abs(InfectedScore(a) - InfectedScore(b)) < 0.05f;
        }

        // ---------------- Lobby data ----------------

        string SerializeInfected()
        {
            var sb = new System.Text.StringBuilder();
            sb.Append(_round).Append('|').Append(_infOver ? '1' : '0').Append('|').Append(_infSurvivorsWon ? '1' : '0').Append('|')
              .Append(_infEnd.ToString("R", CultureInfo.InvariantCulture)).Append('|');
            bool first = true;
            foreach (var p in Players)
            {
                if (!p.infected) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(p.infectedAt.ToString("0.##", CultureInfo.InvariantCulture)).Append(':').Append(p.patientZero ? '1' : '0');
            }
            // Catches: id:count for every player who has caught someone.
            sb.Append('|');
            first = true;
            foreach (var p in Players)
            {
                if (p.infections <= 0) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(p.infections);
            }
            // Tracked survivors: id:reason:countdown end (-1 until they move / shift).
            sb.Append('|');
            first = true;
            foreach (var p in Players)
            {
                if (p.trackReason == 0) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(p.trackReason).Append(':').Append(p.trackEndsAt.ToString("0.##", CultureInfo.InvariantCulture));
            }
            // When the round ended (race time; -1 while it runs), so every score clock stops at the same moment.
            sb.Append('|').Append(_infEndedAt.ToString("0.##", CultureInfo.InvariantCulture));
            return sb.ToString();
        }

        void PublishInfected()
        {
            if (!InSteamLobby) return;
            string s = SerializeInfected();
            if (s == _infPublished) return;
            _infPublished = s;
            SetData(InfectedKey, s);
        }

        /// <summary>Take the host's state from lobby data. False if there's none for this round yet.</summary>
        bool ReadInfected()
        {
            string v = Data(InfectedKey);
            if (string.IsNullOrEmpty(v)) return false;
            var f = v.Split('|');
            if (f.Length < 6 || f[0] != _round.ToString()) return false;
            _infOver = f[1] == "1";
            _infSurvivorsWon = f[2] == "1";
            if (double.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out double end)) _infEnd = end;
            float endedAt = -1f;
            if (f.Length > 7) float.TryParse(f[7], NumberStyles.Float, CultureInfo.InvariantCulture, out endedAt);
            _infEndedAt = !_infOver ? -1f : endedAt >= 0f ? endedAt : _infEndedAt >= 0f ? _infEndedAt : RaceTime;
            var infected = new Dictionary<ulong, (float at, bool zero)>();
            foreach (var part in f[4].Split(','))
            {
                var q = part.Split(':');
                if (q.Length != 3 || !ulong.TryParse(q[0], out ulong id)) continue;
                float.TryParse(q[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float at);
                infected[id] = (at, q[2] == "1");
            }
            var tracked = new Dictionary<ulong, (int reason, float ends)>();
            if (f.Length > 6)
                foreach (var part in f[6].Split(','))
                {
                    var q = part.Split(':');
                    if (q.Length != 3 || !ulong.TryParse(q[0], out ulong id) || !int.TryParse(q[1], out int reason)) continue;
                    float.TryParse(q[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float ends);
                    tracked[id] = (reason, ends);
                }
            foreach (var p in Players)
            {
                bool now = infected.TryGetValue(p.id, out var info);
                p.infected = now;
                p.infectedAt = now ? info.at : -1f;
                p.patientZero = now && info.zero;
                bool t = tracked.TryGetValue(p.id, out var tr);
                p.trackReason = t ? tr.reason : 0;
                p.trackEndsAt = t ? tr.ends : -1f;
            }
            // Catches.
            foreach (var p in Players) p.infections = 0;
            foreach (var part in f[5].Split(','))
            {
                var q = part.Split(':');
                if (q.Length != 2 || !ulong.TryParse(q[0], out ulong id) || !int.TryParse(q[1], out int n)) continue;
                var p = Players.Find(z => z.id == id);
                if (p != null) p.infections = n;
            }
            return true;
        }

        /// <summary>Host, starting a round: the first zombie, picked from everyone (bots too), into lobby data.</summary>
        string FirstInfectedData(int round, long startAt, List<string> roster, int bots)
        {
            var ids = new List<string>(roster);
            for (int i = 0; i < bots; i++) ids.Add((BotIdBase + (ulong)i).ToString());
            var rng = new System.Random(unchecked((int)startAt ^ round * 31337));
            string zero = ids[rng.Next(ids.Count)];
            return $"{round}|0|0|{(startAt + (double)InfectedRoundSeconds).ToString("R", CultureInfo.InvariantCulture)}|{zero}:0:1||";
        }

        // ---------------- Bots (run by the host) ----------------

        class InfBot
        {
            public bool moving;
            public int detour; // steps still to take down a wrong passage
            public int totalMoves; // Collapse: the fewest moves from its start (its pace is measured against it)
            public bool wrongShift; // Collapse: its last shift was a wrong one (the next goes where it should)
            public float stepEnds, nextThink, nextShift, threatSince = -1f;
            public float pingSeen = -99f; // The Minotaur: the last thread ping it noticed
            public Vector2Int wander = new Vector2Int(-1, -1);
            // Chasing a tracked survivor.
            public ulong chaseId, ignoreId;
            public float chaseStarted, pingAt = -99f, ignoreUntil;
            public Vector2Int pingCell;
            public int pingDim;
        }

        readonly Dictionary<ulong, InfBot> _infBots = new Dictionary<ulong, InfBot>();

        MazeLayout MazeOf(int dim) => _world.universes.universes[Mathf.Clamp(dim, 0, _world.universes.ActiveCount - 1)].maze;

        /// <summary>
        /// Host: every bot thinks at each tile. Zombies chase the nearest survivor they can reach in
        /// their dimension, or shift around hunting. Survivors wander, and when a zombie comes near in
        /// their dimension they run (or, after a moment's reaction, sometimes shift away).
        /// </summary>
        void InfectedBotsUpdate()
        {
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p.isBot || p.left) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + (float)_infRng.NextDouble() * 0.5f, nextShift = now + 2f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;
                if (p.infected) ThinkZombie(p, b, now);
                else ThinkSurvivor(p, b, now);
            }
        }

        // ---- Keeping zombie bots beatable ----
        // A real player who reacts to being tracked should usually get away from a bot. So a bot:
        // notices a tracked survivor only after a human-like delay; heads for where its map last
        // pinged them (refreshed every few seconds), not where they are this instant; stops to think
        // before each shift; now and then takes a wrong turn; ignores tracked survivors whose route is
        // long; and gives up after a while, leaving that survivor alone for a bit. Without a map ping
        // it only "sees" survivors a few steps away in its own dimension.
        const float BotNoticeMin = 1.2f, BotNoticeMax = 2.4f;  // seconds before it reacts to a new tracked survivor
        const float BotPingEvery = 2.5f;                       // how often its idea of where they are updates
        const float BotShiftPause = 0.9f;                      // thinking time after each shift while chasing
        const float BotWrongTurn = 0.15f;                      // chance a step goes the wrong way
        const int BotChaseMaxMoves = 28;                       // longer than this (steps + shifts): not worth it
        const float BotGiveUpAfter = 14f, BotIgnoreFor = 8f;   // chase this long, then leave them be this long
        const int BotSightSteps = 10;                          // without a ping: how far along passages it notices survivors

        static void GiveUp(InfBot b, float now) { b.ignoreId = b.chaseId; b.ignoreUntil = now + BotIgnoreFor; b.chaseId = 0; }

        /// <summary>Chase a tracked survivor (true if this think did something toward it).</summary>
        bool ChaseTracked(RacePlayer p, InfBot b, RacePlayer target, float now)
        {
            if (b.chaseId != target.id)
            {
                b.chaseId = target.id;
                b.chaseStarted = now + BotNoticeMin + (float)_infRng.NextDouble() * (BotNoticeMax - BotNoticeMin);
                b.pingAt = -99f;
            }
            if (now < b.chaseStarted) return false;               // hasn't noticed yet: carries on as before
            if (now - b.chaseStarted > BotGiveUpAfter) { GiveUp(b, now); return false; }
            if (now - b.pingAt >= BotPingEvery)
            {
                b.pingAt = now;
                b.pingCell = target.cell;
                b.pingDim = target.dimension;
            }
            // At the ping and they're gone: look around normally (they may still be in sight).
            if (p.cell == b.pingCell && p.dimension == b.pingDim) return false;

            var (shiftTo, dir, moves) = FirstMoveToward(p.cell, p.dimension, b.pingCell, b.pingDim);
            if (moves > BotChaseMaxMoves || (shiftTo < 0 && !dir.HasValue)) { GiveUp(b, now); return false; }
            if (shiftTo >= 0)
            {
                p.dimension = shiftTo;
                b.wander = new Vector2Int(-1, -1);
                b.nextThink = now + BotShiftPause;
                return true;
            }
            var maze = MazeOf(p.dimension);
            var step = dir.Value;
            if (_infRng.NextDouble() < BotWrongTurn)
            {
                // A wrong turn: any other open way.
                var others = new List<Cardinal>();
                foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                    if (d != step && maze.CanMove(p.cell, d) && maze.IsActive(p.cell + d.Step())) others.Add(d);
                if (others.Count > 0) step = others[_infRng.Next(others.Count)];
            }
            Step(p, b, maze, step, now);
            return true;
        }

        void ThinkZombie(RacePlayer p, InfBot b, float now)
        {
            // A tracked survivor in this bot's quarter of the map: go to their dimension and after them.
            int size = MazeOf(p.dimension).size, quarter = Quadrant(p.cell, size);
            RacePlayer tracked = null;
            int nearest = int.MaxValue;
            foreach (var s in Players)
            {
                if (!IsTracked(s) || Quadrant(s.cell, size) != quarter) continue;
                int d = Mathf.Abs(s.cell.x - p.cell.x) + Mathf.Abs(s.cell.y - p.cell.y);
                if (d < nearest) { nearest = d; tracked = s; }
            }
            if (tracked != null && now < b.ignoreUntil && b.ignoreId == tracked.id) tracked = null; // (gave up on this one for now)
            if (tracked != null && ChaseTracked(p, b, tracked, now)) return;
            if (tracked == null) b.chaseId = 0;

            var maze = MazeOf(p.dimension);
            var dist = Distances(maze, p.cell, BotSightSteps);
            RacePlayer target = null;
            int best = int.MaxValue;
            foreach (var s in Players)
            {
                if (s.left || s.infected || s.dimension != p.dimension) continue;
                int d = dist[s.cell.y * maze.size + s.cell.x];
                if (d >= 0 && d < best) { best = d; target = s; }
            }
            if (target != null) { StepToward(p, b, maze, target.cell, now); return; }

            // Nobody here: hunt in another dimension now and then, else roam.
            if (now >= b.nextShift && _world.universes.ActiveCount > 1)
            {
                ShiftBot(p, b, now);
                b.nextShift = now + 2.5f + (float)_infRng.NextDouble() * 3.5f;
                return;
            }
            Wander(p, b, maze, now, pauseChance: 0.05f);
        }

        void ThinkSurvivor(RacePlayer p, InfBot b, float now)
        {
            var maze = MazeOf(p.dimension);
            var dist = Distances(maze, p.cell, 7);
            RacePlayer threat = null;
            int best = int.MaxValue;
            foreach (var z in Players)
            {
                if (z.left || !z.infected || z.dimension != p.dimension) continue;
                int d = dist[z.cell.y * maze.size + z.cell.x];
                if (d >= 0 && d < best) { best = d; threat = z; }
            }
            if (threat == null)
            {
                b.threatSince = -1f;
                // Tracked for staying in one dimension: shift out (after a moment). For standing still: get moving.
                if (p.trackReason == 2 && p.trackEndsAt < 0f && _world.universes.ActiveCount > 1 && now >= b.nextShift)
                {
                    ShiftBot(p, b, now);
                    b.nextShift = now + 2f;
                    return;
                }
                Wander(p, b, maze, now, pauseChance: p.trackReason != 0 ? 0f : 0.3f);
                return;
            }

            if (b.threatSince < 0f) b.threatSince = now;
            // A moment to react; then, every so often, slip into another dimension.
            if (now - b.threatSince > 0.45f && now >= b.nextShift && _world.universes.ActiveCount > 1 && _infRng.NextDouble() < 0.55)
            {
                ShiftBot(p, b, now);
                b.nextShift = now + 3.5f + (float)_infRng.NextDouble() * 3f;
                b.threatSince = -1f;
                return;
            }
            // Otherwise run: the open neighbour furthest from the zombie.
            var fromThreat = Distances(maze, threat.cell, 30);
            Cardinal? bestDir = null;
            int far = fromThreat[p.cell.y * maze.size + p.cell.x];
            foreach (var dir in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
            {
                if (!maze.CanMove(p.cell, dir)) continue;
                var n = p.cell + dir.Step();
                if (!maze.IsActive(n)) continue;
                int d = fromThreat[n.y * maze.size + n.x];
                if (d > far || (d == far && bestDir == null && _infRng.NextDouble() < 0.3)) { far = d; bestDir = dir; }
            }
            if (bestDir.HasValue) Step(p, b, maze, bestDir.Value, now);
            else b.nextThink = now + 0.2f; // cornered
        }

        void Wander(RacePlayer p, InfBot b, MazeLayout maze, float now, float pauseChance)
        {
            if (b.wander.x < 0 || b.wander == p.cell || !maze.IsActive(b.wander))
            {
                if (_infRng.NextDouble() < pauseChance * 0.6) { b.nextThink = now + 0.3f + (float)_infRng.NextDouble() * 0.9f; b.wander = new Vector2Int(-1, -1); return; } // (a look round: brief, now and then)
                // Somewhere this dimension's passages actually reach (each dimension's maze is in
                // pockets: the rest is only reached by shifting). A tiny pocket: shift out of it.
                var dist = Distances(maze, p.cell, 40);
                var reach = new List<Vector2Int>();
                for (int i = 0; i < dist.Length; i++) if (dist[i] >= 3) reach.Add(new Vector2Int(i % maze.size, i / maze.size));
                if (reach.Count == 0)
                {
                    if (_world.universes.ActiveCount > 1 && now >= b.nextShift) { ShiftBot(p, b, now); b.nextShift = now + 1.5f; }
                    else b.nextThink = now + 0.4f;
                    return;
                }
                b.wander = reach[_infRng.Next(reach.Count)];
                // Now and then wander off through another dimension instead.
                if (_world.universes.ActiveCount > 1 && now >= b.nextShift && _infRng.NextDouble() < 0.25)
                {
                    ShiftBot(p, b, now);
                    b.nextShift = now + 4f + (float)_infRng.NextDouble() * 4f;
                    return;
                }
            }
            if (!StepToward(p, b, maze, b.wander, now)) { b.wander = new Vector2Int(-1, -1); b.nextThink = now + 0.3f; }
        }

        bool StepToward(RacePlayer p, InfBot b, MazeLayout maze, Vector2Int goal, float now)
        {
            var path = maze.FindPath(p.cell, goal);
            if (path == null || path.Count < 2) return false;
            var d = path[1] - p.cell;
            var dir = d.x > 0 ? Cardinal.East : d.x < 0 ? Cardinal.West : d.y > 0 ? Cardinal.North : Cardinal.South;
            Step(p, b, maze, dir, now);
            return true;
        }

        /// <summary>
        /// A bot's hesitation after a step, about <paramref name="average"/> seconds over many steps,
        /// shaped like a player's: most steps flow straight on, now and then a short hesitation
        /// (0.15-0.6 s), rarely a look at the map (0.9-1.8 s); never longer. The average is capped
        /// (<see cref="MaxHitchAverage"/>): standing about isn't how real players are slow, so slower
        /// bots lose their time to wrong turns instead (see <see cref="WrongTurnFor"/>, <see cref="DetourStep"/>).
        /// </summary>
        float Hitch(float average)
        {
            average = Mathf.Min(average, MaxHitchAverage);
            if (average <= 0f) return 0f;
            float look = Mathf.Min(0.01f, average * 0.25f / 1.35f); // map checks: about one every 40 s of walking
            float brief = Mathf.Max(0f, average - look * 1.35f) / 0.375f;
            double r = _infRng.NextDouble();
            if (r < look) return 0.9f + 0.9f * (float)_infRng.NextDouble();
            if (r < look + brief) return 0.15f + 0.45f * (float)_infRng.NextDouble();
            return 0f;
        }

        const float MaxHitchAverage = 0.1f;

        /// <summary>How often a bot of this pace takes a wrong turn at a step (slower bots: more often).</summary>
        static double WrongTurnFor(float pace, double atBest) => Mathf.Min(0.3f, (float)atBest + 0.07f * Mathf.Max(0f, pace - 1.35f));

        /// <summary>
        /// A bot partway down a wrong passage (after a wrong turn) carries on down it for a few steps
        /// (more for a slower bot) before its route brings it back. Returns true if it stepped.
        /// </summary>
        bool DetourStep(RacePlayer p, InfBot b, MazeLayout maze, float now)
        {
            if (b.detour <= 0) return false;
            b.detour--;
            var back = (Cardinal)(((int)p.facing + 2) % 4);
            var ways = new List<Cardinal>();
            foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                if (d != back && maze.CanMove(p.cell, d) && maze.IsActive(p.cell + d.Step()) && !maze.IsHole(p.cell + d.Step())
                    && !(Settings.IsHeist && p.cell + d.Step() == _world.goal.endCell)) ways.Add(d); // (never wander into the Heist goal)
            if (ways.Count == 0) { b.detour = 0; return false; } // a dead end: back the way it came (its route)
            Step(p, b, maze, ways[_infRng.Next(ways.Count)], now);
            return true;
        }

        /// <summary>A wrong turn just taken: how far down it a bot of this pace goes before turning back.</summary>
        int DetourLength(float pace) => _infRng.Next(0, 1 + Mathf.RoundToInt(Mathf.Max(0f, pace - 1.2f) * 2f));

        void Step(RacePlayer p, InfBot b, MazeLayout maze, Cardinal dir, float now)
        {
            // A hole: in Coin Rush the bot drops through it (like anyone would); otherwise it holds back.
            if (maze.IsHole(p.cell + dir.Step()))
            {
                if (Settings.IsCoins) BotFell(p, b, now);
                else { b.wander = new Vector2Int(-1, -1); b.nextThink = now + 0.3f; }
                return;
            }
            float seconds = BotStepSeconds(p, dir, now, maze); // (momentum, like a player)
            p.cell += dir.Step();
            p.facing = dir;
            b.moving = true;
            b.stepEnds = now + seconds;
            b.nextThink = b.stepEnds;
        }

        void ShiftBot(RacePlayer p, InfBot b, float now)
        {
            if (!BotMayShift(p, now)) { b.nextThink = now + 0.3f; return; } // (The Minotaur: runners wait between shifts)
            int n = _world.universes.ActiveCount;
            int d = _infRng.Next(n - 1);
            if (d >= p.dimension) d++;
            NoteBotShift(p, now);
            p.dimension = d;
            b.wander = new Vector2Int(-1, -1);
            b.nextThink = now + 0.35f;
        }

        /// <summary>
        /// The first move on the shortest way from (cell, dim) to (goal, goalDim), walking and shifting
        /// (a shift costs about as much as a step): a dimension to shift to, or a direction to walk.
        /// (-1, null) if there's no way, or already there.
        /// </summary>
        (int shiftTo, Cardinal? dir, int moves) FirstMoveToward(Vector2Int cell, int dim, Vector2Int goal, int goalDim, int blockedDims = 0)
        {
            // goalDim -1: the goal tile in any dimension. blockedDims: a bit per dimension that can't be used (Collapse).
            var u = _world.universes;
            int dims = Mathf.Max(1, u.ActiveCount), size = MazeOf(0).size, per = size * size;
            int Key(Vector2Int c, int d) => d * per + c.y * size + c.x;
            int start = Key(cell, dim), target = -1;
            bool IsGoal(int k) => goalDim >= 0 ? k == Key(goal, goalDim) : k % per == goal.y * size + goal.x && (blockedDims & (1 << (k / per))) == 0;
            if (IsGoal(start)) return (-1, null, 0);
            var first = new int[per * dims];       // the first move that reached each state: 0-3 walk, 4+ shift to (n - 4)
            var depth = new int[per * dims];
            for (int i = 0; i < first.Length; i++) first[i] = -1;
            first[start] = -2;
            var queue = new Queue<int>();
            queue.Enqueue(start);
            var dirs = new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West };
            while (queue.Count > 0)
            {
                int k = queue.Dequeue();
                int d = k / per, rest = k % per;
                var c = new Vector2Int(rest % size, rest / size);
                var maze = u.universes[d].maze;
                for (int i = 0; i < 4; i++)
                {
                    if (!maze.CanMove(c, dirs[i])) continue;
                    var n = c + dirs[i].Step();
                    if (!maze.IsActive(n) || maze.IsHole(n)) continue;   // (routes never cross a hole)
                    int nk = Key(n, d);
                    if (first[nk] != -1) continue;
                    first[nk] = first[k] == -2 ? i : first[k];
                    depth[nk] = depth[k] + 1;
                    if (IsGoal(nk)) { target = nk; goto Found; }
                    queue.Enqueue(nk);
                }
                for (int nd = 0; nd < dims; nd++)
                {
                    if (nd == d || (blockedDims & (1 << nd)) != 0) continue;
                    int nk = Key(c, nd);
                    if (first[nk] != -1) continue;
                    first[nk] = first[k] == -2 ? 4 + nd : first[k];
                    depth[nk] = depth[k] + 1;
                    if (IsGoal(nk)) { target = nk; goto Found; }
                    queue.Enqueue(nk);
                }
            }
            return (-1, null, int.MaxValue);
        Found:
            int move = first[target];
            return move >= 4 ? (move - 4, (Cardinal?)null, depth[target]) : (-1, dirs[move], depth[target]);
        }

        /// <summary>Steps from a tile to every tile within maxDepth in one dimension (-1 = not reached).</summary>
        static int[] Distances(MazeLayout maze, Vector2Int from, int maxDepth)
        {
            var dist = new int[maze.size * maze.size];
            for (int i = 0; i < dist.Length; i++) dist[i] = -1;
            if (!maze.InBounds(from)) return dist;
            var queue = new Queue<Vector2Int>();
            dist[from.y * maze.size + from.x] = 0;
            queue.Enqueue(from);
            while (queue.Count > 0)
            {
                var c = queue.Dequeue();
                int d = dist[c.y * maze.size + c.x];
                if (d >= maxDepth) continue;
                foreach (var dir in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                {
                    if (!maze.CanMove(c, dir)) continue;
                    var n = c + dir.Step();
                    if (!maze.IsActive(n) || dist[n.y * maze.size + n.x] >= 0) continue;
                    dist[n.y * maze.size + n.x] = d + 1;
                    queue.Enqueue(n);
                }
            }
            return dist;
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: an Infected round with bots and no network (you plus <paramref name="bots"/> bots).</summary>
        public void TestInfected(int bots, int botSeed = 4242)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.InfectedPool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.5f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }

        /// <summary>Test only: make this player the only zombie (everyone else a survivor).</summary>
        public void TestMakeZombie(RacePlayer who)
        {
            foreach (var p in Players) { p.infected = false; p.patientZero = false; p.seenInfected = false; }
            who.infected = true;
            who.patientZero = true;
            who.infectedAt = RaceTime;
        }
    }
}
