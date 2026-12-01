using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Hot Potato (Multiplayer Arcade). One bomb, a 20 second fuse, last runner standing wins.
    /// - Small or Medium maps only (user's rule), 3 or 6 dimensions, any shape, Normal rules.
    /// - At GO a random runner has the bomb. Pass it by catching someone (same dimension, their tile
    ///   or the next with no wall between). A pass resets the fuse to 20 s.
    /// - It can't be passed straight back: whoever just passed it to you is off limits to you for
    ///   10 seconds (user's rule). Anyone else can be caught at once.
    /// - At most one pass every 0.5 s (user's rule). From 3:00 (one pass per 1 s then) a pass no longer resets the fuse and
    ///   the no-pass-back rule is off (user's rule), so rounds always wind up.
    /// - The bomb carrier runs 25% faster (user's rule).
    /// - When the fuse runs out the carrier is out (they watch the rest). 3 seconds later a random
    ///   runner still in gets a fresh bomb. The last one in wins.
    /// Nothing is recorded (leaderboards, ratings, records, race stats).
    /// The host decides who has the bomb and who's out (lobby data) and runs any bots: a carrier
    /// bot chases the nearest runner it may pass to (on a slightly out-of-date idea of where they
    /// are); the rest keep away from the carrier when it's near, now and then slipping into
    /// another dimension.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float PotatoFuse = 20f, PotatoNoPassBack = 10f, PotatoSpeed = 1.25f, PotatoNewBombDelay = 3f, PotatoMaxTime = 600f;
        /// <summary>From 3:00 (user's rule) a pass no longer resets the fuse and can go to anyone, even straight back; passes slow to one a second.</summary>
        public const float PotatoFrenzyAt = 180f;
        /// <summary>At most one pass every half second (user's rule), so it can't flick between runners in a huddle.</summary>
        public const float PotatoPassGap = 0.5f, PotatoFrenzyPassGap = 1f; // (from 3:00: one a second, user's rule)

        const string PotatoKey = "pot"; // lobby: "<round>|<over>|<carrier>|<fuse end>|<passed from>|<no pass back until>|<next bomb at>|<id>:<out at>,..."

        ulong _bombHolder, _bombFrom, _lastBombSeen;
        float _fuseEnd = -1f, _noPassBackUntil = -1f, _nextBombAt, _lastPassAt = -10f;
        bool _frenzySeen;
        float _myFuseSeen = -1f;   // the fuse left last frame while you held the bomb (Close Shave)

        /// <summary>The arcade titles need this many real players (not bots) in the game, and never a private lobby.</summary>
        public const int ArcadeTitlePlayers = 3;

        /// <summary>Does this game count for the arcade titles (3+ real players, not a private lobby)?</summary>
        bool CountsForArcadeTitles
        {
            get
            {
                if (IsPrivate) return false;
                int humans = 0;
                foreach (var p in Players) if (!p.isBot && !p.isTest) humans++;
                return humans >= ArcadeTitlePlayers;
            }
        }
        bool _potatoOver;
        string _potatoPublished = "";
        readonly HashSet<ulong> _outSeen = new HashSet<ulong>();
        Transform _bomb, _bombSpark, _boom;
        Light _bombLight;
        float _boomAt = -10f;
        readonly List<Material> _potatoMats = new List<Material>();

        public RacePlayer BombHolder => _bombHolder == 0 ? null : Players.Find(p => p.id == _bombHolder);
        public float FuseLeft => _bombHolder == 0 ? 0f : Mathf.Max(0f, _fuseEnd - RaceTime);
        public bool PotatoOver => _potatoOver;
        /// <summary>Who passed the bomb to its carrier (0 none), and how long the carrier can't pass it back to them.</summary>
        public RacePlayer BombPassedFrom => _bombFrom == 0 ? null : Players.Find(p => p.id == _bombFrom);
        public float NoPassBackLeft => Mathf.Max(0f, _noPassBackUntil - RaceTime);
        public float NextBombIn => _bombHolder != 0 ? 0f : Mathf.Max(0f, _nextBombAt - RaceTime);
        /// <summary>Past 3:00: passes keep the fuse burning and have no pass-back rule.</summary>
        public bool PotatoFrenzy => _started && RaceTime >= PotatoFrenzyAt;

        /// <summary>Still in the game (Hot Potato / Thin Ice): not knocked out, not gone.</summary>
        static bool StillIn(RacePlayer p) => !p.left && p.outAt < 0f;

        public int PlayersStillIn { get { int n = 0; foreach (var p in Players) if (StillIn(p)) n++; return n; } }

        /// <summary>The last one in once it's over (null if nobody, or not over).</summary>
        public RacePlayer LastStanding
        {
            get
            {
                if (!(Settings.IsPotato ? _potatoOver : _iceOver)) return null;
                RacePlayer w = null;
                foreach (var p in Players) if (StillIn(p)) { if (w != null) return null; w = p; }
                return w;
            }
        }

        /// <summary>For the maps: the bomb carrier's tile, on the map of the dimension they're in.</summary>
        public static bool PotatoBombOnMap(int dim, out Vector2Int cell)
        {
            cell = default;
            var s = Instance;
            if (s == null || s.State != SessionState.Racing || !s.Settings.IsPotato || s._potatoOver) return false;
            var h = s.BombHolder;
            if (h == null) return false;
            int hDim = h.isLocal ? s._world.universes.Current : h.dimension;
            cell = h.isLocal ? s._world.mover.Cell : h.cell;
            // (A runner sees the carrier only while in the same dimension; once you're out you see it all.)
            if (!h.isLocal && !s.PotatoSeesAll && hDim != s._world.universes.Current) return false;
            return hDim == dim;
        }

        /// <summary>
        /// Hot Potato maps (user's rule): the carrier sees every runner, wherever they are; everyone else
        /// sees only the runners in their own dimension (the carrier too). Once you're out you see everyone.
        /// </summary>
        bool PotatoSeesAll
        {
            get
            {
                var me = LocalPlayer;
                return me == null || me.outAt >= 0f || _bombHolder == me.id;
            }
        }

        bool PotatoShowsOnMap(RacePlayer o) => PotatoSeesAll || o.dimension == _world.universes.Current;

        // ---------------- Start ----------------

        void PotatoBegin(long seed)
        {
            _passFeed = null;
            _bombHolder = _bombFrom = _lastBombSeen = 0;
            _fuseEnd = _noPassBackUntil = -1f;
            _nextBombAt = 0f;
            _lastPassAt = -10f;
            _frenzySeen = false;
            _myFuseSeen = -1f;
            _potatoOver = false;
            _potatoPublished = "";
            _outSeen.Clear();
            _infBots.Clear();
            InfectedFeed.Clear();
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 523));
            if (_baseMoveSpeed < 0f) _baseMoveSpeed = _world.mover.moveSpeed;
            var u = _world.universes;
            var spots = Spawns(u.universes[0].maze, Players.Count, Mathf.Max(1, u.ActiveCount), seed);
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.cell = spots[i].cell;
                p.dimension = spots[i].dim;
                p.outAt = -1f;
                if (p.isLocal) _world.UseArcadeStart(p.cell, p.dimension);
            }
            BuildBomb();
        }

        /// <summary>The bomb: a black ball with a short fuse and a spark, and a red glow that pulses faster as time runs out.</summary>
        void BuildBomb()
        {
            PotatoCleanupBomb();
            var black = new Material(_world.litShader);
            black.SetColor("_BaseColor", new Color(0.08f, 0.08f, 0.1f));
            black.SetFloat("_Smoothness", 0.8f);
            var fuse = Glow(new Color(0.6f, 0.45f, 0.3f), 0.2f);
            var spark = Glow(new Color(1f, 0.7f, 0.2f), 4f);
            var flash = Glow(new Color(1f, 0.55f, 0.2f), 3f);
            _potatoMats.AddRange(new[] { black, fuse, spark, flash });

            var root = new GameObject("HotPotatoBomb").transform;
            Prim(PrimitiveType.Sphere, root, Vector3.zero, Vector3.one * 0.62f, black);
            Prim(PrimitiveType.Cylinder, root, new Vector3(0f, 0.36f, 0f), new Vector3(0.18f, 0.05f, 0.18f), black);   // cap
            Prim(PrimitiveType.Cylinder, root, new Vector3(0.05f, 0.47f, 0f), new Vector3(0.04f, 0.09f, 0.04f), fuse);
            root.GetChild(2).localRotation = Quaternion.Euler(0f, 0f, -25f);
            Prim(PrimitiveType.Sphere, root, new Vector3(0.1f, 0.58f, 0f), Vector3.one * 0.12f, spark);
            _bombSpark = root.GetChild(3);
            _bombLight = new GameObject("Glow").AddComponent<Light>();
            _bombLight.transform.SetParent(root, false);
            _bombLight.type = LightType.Point; _bombLight.range = 5f; _bombLight.color = new Color(1f, 0.25f, 0.15f);
            _bombLight.shadows = LightShadows.None;
            _bomb = root;

            // The explosion: an orange ball that swells and fades.
            var boom = new GameObject("HotPotatoBoom").transform;
            Prim(PrimitiveType.Sphere, boom, Vector3.zero, Vector3.one, flash);
            var bl = new GameObject("Flash").AddComponent<Light>();
            bl.transform.SetParent(boom, false);
            bl.type = LightType.Point; bl.range = 12f; bl.intensity = 6f; bl.color = new Color(1f, 0.6f, 0.25f);
            bl.shadows = LightShadows.None;
            boom.gameObject.SetActive(false);
            _boom = boom;
        }

        // ---------------- Each frame ----------------

        void PotatoUpdate()
        {
            var me = LocalPlayer;
            if (me != null && StillIn(me)) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; me.facing = _world.mover.Facing; }
            bool authority = !InSteamLobby || IsHost;
            float t = RaceTime;

            if (authority && _started && !_potatoOver)
            {
                var holder = BombHolder;
                // The carrier left: a new bomb goes to someone else straight away.
                if (holder != null && !StillIn(holder)) { _bombHolder = _bombFrom = 0; holder = null; _nextBombAt = t; }

                PotatoBotsUpdate();

                if (holder == null)
                {
                    if (t >= _nextBombAt) GiveBomb(t);
                }
                else if (t >= _fuseEnd)
                {
                    // BOOM: the carrier is out; a fresh bomb in a moment.
                    holder.outAt = t;
                    _bombHolder = _bombFrom = 0;
                    _noPassBackUntil = -1f;
                    _nextBombAt = t + PotatoNewBombDelay;
                }
                else if (t - _lastPassAt >= (t >= PotatoFrenzyAt ? PotatoFrenzyPassGap : PotatoPassGap))
                {
                    bool frenzy = t >= PotatoFrenzyAt;
                    if (frenzy) _noPassBackUntil = -1f;
                    foreach (var p in Players)
                    {
                        if (p == holder || !StillIn(p)) continue;
                        if (p.id == _bombFrom && t < _noPassBackUntil) continue; // (no passing straight back)
                        if (!Caught(holder, p)) continue;
                        _bombFrom = holder.id;
                        _noPassBackUntil = t + PotatoNoPassBack;
                        _bombHolder = p.id;
                        _lastPassAt = t;
                        if (!frenzy) _fuseEnd = t + PotatoFuse;   // a pass resets the fuse (until 3:00)
                        else _noPassBackUntil = -1f;
                        break;
                    }
                }
                if (PlayersStillIn <= 1 || t >= PotatoMaxTime) _potatoOver = true;
            }
            if (authority) PublishPotato(); else ReadPotato();

            NotePotatoEvents();
            if (me != null && me.outAt >= 0f && !_localFinished) LocalOut();
            if (_localFinished && _world.mover.inputEnabled) _world.SetControls(false);
            // The carrier runs 25% faster.
            bool carrying = me != null && _bombHolder == me.id && !_potatoOver;
            _world.mover.moveSpeed = BaseSpeed * (carrying ? PotatoSpeed : 1f);

            UpdateBomb();
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        /// <summary>Host: a fresh bomb to a random runner still in.</summary>
        void GiveBomb(float t)
        {
            var choices = Players.FindAll(StillIn);
            if (choices.Count < 2) return;
            _bombHolder = choices[_infRng.Next(choices.Count)].id;
            _bombFrom = 0;
            _noPassBackUntil = -1f;
            _fuseEnd = t + PotatoFuse;
        }

        /// <summary>You're out (Hot Potato / Thin Ice): no more moving; watch whoever's still in.</summary>
        void LocalOut()
        {
            if (_localFinished) return;
            _localFinished = true;   // (voice: you're heard by the others watching, not the runners)
            _world.SetControls(false);
            _world.goal.noFalls = true;
            CycleSpectate(1);
        }

        /// <summary>Passes and explosions, into the feed (and the explosion where you can see it).</summary>
        void NotePotatoEvents()
        {
            var orange = new Color(1f, 0.62f, 0.3f);
            if (PotatoFrenzy && !_potatoOver && !_frenzySeen)
            {
                _frenzySeen = true;
                InfectedFeed.Add((Loc.T("3:00! The fuse no longer resets, anyone can be passed to, one pass a second."), new Color(1f, 0.45f, 0.35f), Time.unscaledTime));
            }
            string Who(RacePlayer p) => p.isLocal ? "You" : p.name;
            foreach (var p in Players)
            {
                if (p.outAt < 0f || !_outSeen.Add(p.id)) continue;
                InfectedFeed.Add((p.isLocal ? Loc.T("BOOM! You're out.") : Loc.F($"BOOM! {p.name} is out."), new Color(1f, 0.45f, 0.35f), Time.unscaledTime));
                // The explosion, if it happened where you're looking.
                bool here = p.isLocal || (p.ghost != null && p.dimension == _world.universes.Current);
                if (here && _boom != null)
                {
                    _boom.position = (p.isLocal ? _world.mover.transform.position : p.ghost.position) + Vector3.up * 1.2f;
                    _boomAt = Time.time;
                }
            }
            var meNow = LocalPlayer;
            float myFuse = _myFuseSeen;
            _myFuseSeen = meNow != null && _bombHolder == meNow.id && !_potatoOver ? FuseLeft : -1f;
            if (_bombHolder == _lastBombSeen) return;
            var before = _lastBombSeen == 0 ? null : Players.Find(p => p.id == _lastBombSeen);
            var now = BombHolder;
            _lastBombSeen = _bombHolder;
            if (now == null) return;
            // You passed it on (not blown up): Close Shave if the fuse was nearly gone.
            if (before != null && before.isLocal && StillIn(before) && myFuse >= 0f) PlayerStats.RecordBombPass(myFuse, CountsForArcadeTitles);
            string text = before == null || before.outAt >= 0f || before.left
                ? (now.isLocal ? Loc.T("You have the bomb! Pass it on!") : Loc.F($"{now.name} has the bomb!"))
                : (now.isLocal ? Loc.F($"{before.name} passed you the bomb!") : before.isLocal ? Loc.F($"You passed the bomb to {now.name}!") : Loc.F($"{Who(before)} passed the bomb to {now.name}!"));
            // Only the latest pass shows (user's rule): it replaces the last one, and fades out 3 s after
            // the last pass. (The feed fades lines over their 5th second, so it's dated 2 s early.)
            if (_passFeed != null) InfectedFeed.RemoveAll(f => f.text == _passFeed);
            _passFeed = text;
            InfectedFeed.Add((text, orange, Time.unscaledTime - (5f - PotatoPassNoteSeconds)));
        }

        string _passFeed;
        /// <summary>How long a "passed the bomb" line stays up after the last pass (user's rule).</summary>
        const float PotatoPassNoteSeconds = 3f;

        /// <summary>The bomb floats over its carrier's head (hidden if you can't see them), glowing faster as the fuse burns down.</summary>
        void UpdateBomb()
        {
            if (_boom != null)
            {
                float a = (Time.time - _boomAt) / 0.6f;
                bool show = a >= 0f && a < 1f;
                if (_boom.gameObject.activeSelf != show) _boom.gameObject.SetActive(show);
                if (show) _boom.localScale = Vector3.one * Mathf.Lerp(0.6f, 4.5f, Mathf.Sqrt(a));
            }
            if (_bomb == null) return;
            var holder = BombHolder;
            bool on = State == SessionState.Racing && !_potatoOver && holder != null;
            Vector3 pos = default;
            if (on)
            {
                if (holder.isLocal) pos = _world.mover.transform.position + Vector3.up * 2.75f;
                else if (holder.ghost != null && holder.ghost.gameObject.activeInHierarchy) pos = holder.ghost.position + Vector3.up * 3.6f; // (above their name tag)
                else on = false;
            }
            if (_bomb.gameObject.activeSelf != on) _bomb.gameObject.SetActive(on);
            if (!on) return;
            _bomb.position = pos;
            _bomb.rotation = Quaternion.Euler(0f, Time.time * 90f, 0f);
            // Faster and brighter as the fuse runs down.
            float left = FuseLeft, rate = Mathf.Lerp(14f, 2f, left / PotatoFuse);
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * rate);
            _bombLight.intensity = 0.8f + 2.6f * beat;
            if (_bombSpark != null) _bombSpark.localScale = Vector3.one * (0.1f + 0.06f * beat);
        }

        // ---------------- Lobby data ----------------

        void PublishPotato()
        {
            if (!InSteamLobby) return;
            var sb = new System.Text.StringBuilder();
            string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            sb.Append(_round).Append('|').Append(_potatoOver ? '1' : '0').Append('|').Append(_bombHolder).Append('|')
              .Append(F(_fuseEnd)).Append('|').Append(_bombFrom).Append('|').Append(F(_noPassBackUntil)).Append('|').Append(F(_nextBombAt)).Append('|');
            AppendOuts(sb);
            string s = sb.ToString();
            if (s == _potatoPublished) return;
            _potatoPublished = s;
            SetData(PotatoKey, s);
        }

        void ReadPotato()
        {
            var f = Data(PotatoKey).Split('|');
            if (f.Length < 8 || f[0] != _round.ToString()) return;
            _potatoOver = f[1] == "1";
            ulong.TryParse(f[2], out _bombHolder);
            float.TryParse(f[3], NumberStyles.Float, CultureInfo.InvariantCulture, out _fuseEnd);
            ulong.TryParse(f[4], out _bombFrom);
            float.TryParse(f[5], NumberStyles.Float, CultureInfo.InvariantCulture, out _noPassBackUntil);
            float.TryParse(f[6], NumberStyles.Float, CultureInfo.InvariantCulture, out _nextBombAt);
            ReadOuts(f[7]);
            // (A host that's gone quiet doesn't hold the game up forever.)
            if (_started && RaceTime >= PotatoMaxTime + 3f) _potatoOver = true;
        }

        /// <summary>"id:out at,..." for everyone knocked out.</summary>
        void AppendOuts(System.Text.StringBuilder sb)
        {
            bool first = true;
            foreach (var p in Players)
            {
                if (p.outAt < 0f) continue;
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(p.outAt.ToString("0.##", CultureInfo.InvariantCulture));
            }
        }

        /// <summary>Knock-outs from the host (never puts anyone back in).</summary>
        void ReadOuts(string list)
        {
            foreach (var part in list.Split(','))
            {
                var q = part.Split(':');
                if (q.Length != 2 || !ulong.TryParse(q[0], out ulong id)) continue;
                if (!float.TryParse(q[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float at)) continue;
                var p = Players.Find(z => z.id == id);
                if (p != null && p.outAt < 0f) p.outAt = at;
            }
        }

        // ---------------- Bots (run by the host) ----------------

        void PotatoBotsUpdate()
        {
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p.isBot || !StillIn(p)) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + 0.3f + (float)_infRng.NextDouble() * 0.6f, nextShift = now + 2f };
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;
                if (_bombHolder == p.id) ThinkBomber(p, b, now);
                else ThinkDodger(p, b, now);
            }
        }

        /// <summary>Carrier bot: after the nearest runner it may pass to, on where it last "saw" them.</summary>
        void ThinkBomber(RacePlayer p, InfBot b, float now)
        {
            float t = RaceTime;
            RacePlayer target = null;
            int best = int.MaxValue;
            foreach (var o in Players)
            {
                if (o == p || !StillIn(o) || (o.id == _bombFrom && t < _noPassBackUntil)) continue;
                int d = Mathf.Abs(o.cell.x - p.cell.x) + Mathf.Abs(o.cell.y - p.cell.y) + (o.dimension == p.dimension ? 0 : 3);
                if (d < best) { best = d; target = o; }
            }
            if (target == null) { Wander(p, b, MazeOf(p.dimension), now, pauseChance: 0f); return; }
            // A new target, or the bomb just arrived: noticed after a moment.
            if (b.chaseId != target.id)
            {
                b.chaseId = target.id;
                b.chaseStarted = now + 0.3f + (float)_infRng.NextDouble() * 0.6f;
                b.pingAt = -99f;
            }
            if (now < b.chaseStarted) { b.nextThink = now + 0.15f; return; }
            if (now - b.pingAt >= 1.6f) { b.pingAt = now; b.pingCell = target.cell; b.pingDim = target.dimension; }
            var maze = MazeOf(p.dimension);
            bool near = target.dimension == p.dimension && Mathf.Abs(target.cell.x - p.cell.x) + Mathf.Abs(target.cell.y - p.cell.y) <= 4;
            if (near && StepToward(p, b, maze, target.cell, now)) { b.nextThink = b.stepEnds + BotPause(p, maze) * 0.5f; return; }
            if ((p.cell != b.pingCell || p.dimension != b.pingDim) && RouteTo(p, b, b.pingCell, b.pingDim, now, 0.12)) return;
            Wander(p, b, maze, now, pauseChance: 0f);
        }

        /// <summary>The rest: keep away from the carrier when it's close in this dimension (or slip into another one).</summary>
        void ThinkDodger(RacePlayer p, InfBot b, float now)
        {
            var maze = MazeOf(p.dimension);
            var holder = BombHolder;
            int far = -1;
            if (holder != null && holder.dimension == p.dimension)
            {
                var dist = Distances(maze, p.cell, 7);
                far = dist[holder.cell.y * maze.size + holder.cell.x];
            }
            if (far < 0) { b.threatSince = -1f; Wander(p, b, maze, now, pauseChance: 0.25f); return; }
            // Well away from it: keep roaming (a player doesn't stand in the far corner waiting for it).
            if (far >= 5) { b.threatSince = -1f; Wander(p, b, maze, now, pauseChance: 0.1f); return; }

            if (b.threatSince < 0f) b.threatSince = now;
            if (now - b.threatSince > 0.5f && now >= b.nextShift && _world.universes.ActiveCount > 1 && _infRng.NextDouble() < 0.4)
            {
                ShiftBot(p, b, now);
                b.nextShift = now + 3f + (float)_infRng.NextDouble() * 3f;
                b.threatSince = -1f;
                return;
            }
            // Run: the open way furthest from the carrier.
            var fromThreat = Distances(maze, holder.cell, 30);
            Cardinal? runDir = null;
            int best = fromThreat[p.cell.y * maze.size + p.cell.x];
            foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
            {
                if (!maze.CanMove(p.cell, d) || !maze.IsActive(p.cell + d.Step())) continue;
                var n = p.cell + d.Step();
                int dd = fromThreat[n.y * maze.size + n.x];
                if (dd > best || (dd == best && runDir == null && _infRng.NextDouble() < 0.3)) { best = dd; runDir = d; }
            }
            if (runDir.HasValue) ImperfectStep(p, b, runDir.Value, now, 0.12);
            else if (_world.universes.ActiveCount > 1 && _infRng.NextDouble() < 0.5) { ShiftBot(p, b, now); b.nextShift = now + 3f; b.threatSince = -1f; } // cornered: slip away
            else b.nextThink = now + 0.25f; // cornered
        }

        // ---------------- The end ----------------

        /// <summary>Bombproof: the last one standing, against 3 or more real players, not in a private lobby.</summary>
        void PotatoResults()
        {
            SetMember(FinishedKey, "1"); // (so the host reopens the lobby for the next round)
            var me = LocalPlayer;
            if (me != null && LastStanding == me && CountsForArcadeTitles) PlayerStats.RecordPotatoWin();
        }

        /// <summary>The last one in first, then whoever lasted longest; anyone who left at the bottom.</summary>
        List<RacePlayer> OutStandings()
        {
            var list = new List<RacePlayer>(Players);
            list.Sort((a, b) =>
            {
                if (a.left != b.left) return a.left ? 1 : -1;
                bool ia = a.outAt < 0f, ib = b.outAt < 0f;
                if (ia != ib) return ia ? -1 : 1;
                return b.outAt.CompareTo(a.outAt);
            });
            return list;
        }

        void PotatoCleanupBomb()
        {
            if (_bomb != null) Object.Destroy(_bomb.gameObject);
            if (_boom != null) Object.Destroy(_boom.gameObject);
            _bomb = _boom = _bombSpark = null;
            _bombLight = null;
            foreach (var m in _potatoMats) if (m != null) Object.Destroy(m);
            _potatoMats.Clear();
        }

        void PotatoCleanup()
        {
            PotatoCleanupBomb();
            _potatoOver = false;
            _bombHolder = _bombFrom = 0;
            _outSeen.Clear();
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a Hot Potato game with bots and no network.</summary>
        public void TestPotato(int bots, int botSeed = 5151)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.PotatoPool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }

        /// <summary>Test only: give the bomb to this player now (fuse reset).</summary>
        public void TestGiveBomb(RacePlayer p)
        {
            _bombHolder = p.id;
            _bombFrom = 0;
            _noPassBackUntil = -1f;
            _fuseEnd = RaceTime + PotatoFuse;
        }
    }
}
