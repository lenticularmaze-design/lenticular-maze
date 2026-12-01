using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Party Night (Multiplayer Arcade): the lobby plays five rounds, each a different arcade mode
    /// picked at random, with a running scoreboard. Each round's placings score
    /// 10, 7, 5, 4, 3, 2, 1, 1 points (leaving scores nothing). After the fifth round the scoreboard
    /// becomes the final podium; Play again starts a new party.
    /// The host picks the modes (lobby data: the order and the round reached) and keeps the
    /// scoreboard (lobby data); bots stay the same through a party so their points add up.
    /// Nothing is recorded (leaderboards, ratings, records, race stats).
    /// </summary>
    public partial class MultiplayerSession
    {
        public static readonly int[] PartyPoints = { 10, 7, 5, 4, 3, 2, 1, 1 };

        const string PartyRoundKey = "prnd", PartyOrderKey = "porder", PartyScoreKey = "pscore", PartyScoredKey = "pscored";

        readonly Dictionary<string, string> _partyLocal = new Dictionary<string, string>(); // (a test party with no lobby)
        int _partyScoredRound = -1;
        int _partyNotedRound = -1, _partyFirsts, _partyRoundsSeen;   // (titles: rounds of this party you've seen scored, and won)

        public class PartyEntry
        {
            public ulong id;
            public string name;
            public int points, last;   // total so far, and this round's
        }

        /// <summary>Modes that can't be played alone: Infected, Hot Potato, Thin Ice (last one standing), Party Night.</summary>
        public bool NeedsOthers => Settings.IsInfected || Settings.IsPotato || Settings.IsThinIce || Settings.IsMinotaur || Settings.IsPropHunt || Settings.IsTrails || Settings.party;

        string PartyData(string key) => InSteamLobby ? Data(key) : (_partyLocal.TryGetValue(key, out var v) ? v : "");

        void SetPartyData(string key, string value)
        {
            _partyLocal[key] = value;
            SetData(key, value);
        }

        /// <summary>
        /// The round of the party being played (or just played), 1-5; 0 before the first. During a round
        /// and its results it's the round as it began: the lobby's count moves on as soon as the host
        /// sets up the next round, before anyone's in it, and reading that early made every game think
        /// the party was over going into the last round.
        /// </summary>
        public int PartyRound => (State == SessionState.Racing || State == SessionState.Results) && _partyRoundPlayed >= 0 ? _partyRoundPlayed : PartyRoundData;

        int PartyRoundData { get { int.TryParse(PartyData(PartyRoundKey), out int r); return r; } }

        int _partyRoundPlayed = -1;   // the party round this round is (set as it begins)

        /// <summary>Online Party Night: this game is on a round's results, waiting for the next round to start by itself.</summary>
        bool _partyAwaitingNext;

        /// <summary>The party's last round has been played.</summary>
        public bool PartyFinal => Settings.party && PartyRound >= MatchSettings.PartyRounds;

        /// <summary>Online Party Night between rounds: no Next round button, the next one starts by itself 30 s after everyone's done (with a vote on its mode).</summary>
        public bool PartyAutoNext => Settings.party && !PartyFinal && (InSteamLobby || TestOnlineLayout) && !Solo;

        /// <summary>Test only: a test party (no lobby) shows the online between-rounds layout. Always off in play.</summary>
        internal static bool TestOnlineLayout;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTestOnlineLayout() => TestOnlineLayout = false;

        /// <summary>Seconds between an online Party Night round's results and the next round (user's rule).</summary>
        public const int PartyNextRoundSeconds = 30; // (was 10; 30 s with the vote, user 2026-11-20)

        /// <summary>This party's modes, in order.</summary>
        public List<ArcadeMode> PartyOrder()
        {
            var list = new List<ArcadeMode>();
            foreach (var part in PartyData(PartyOrderKey).Split(','))
                if (int.TryParse(part, out int m) && m > 0 && m != (int)ArcadeMode.Party && m <= (int)ArcadeMode.Trails) list.Add((ArcadeMode)m);
            return list;
        }

        /// <summary>The scoreboard, best first.</summary>
        public List<PartyEntry> PartyTable()
        {
            var list = new List<PartyEntry>();
            foreach (var part in PartyData(PartyScoreKey).Split(','))
            {
                var q = part.Split(':');
                if (q.Length < 4 || !ulong.TryParse(q[0], out ulong id) || !int.TryParse(q[1], out int pts) || !int.TryParse(q[2], out int last)) continue;
                list.Add(new PartyEntry { id = id, points = pts, last = last, name = q[3] });
            }
            list.Sort((a, b) => b.points != a.points ? b.points.CompareTo(a.points) : b.last.CompareTo(a.last));
            return list;
        }

        /// <summary>
        /// Host, starting a round: the party's next mode (a new party, with an empty scoreboard, before
        /// the first round or after the last). Round 1 is a random mode; every later one is the winner of
        /// the vote between rounds (see MultiplayerPartyVote.cs), or a random unplayed mode if there was
        /// no vote (a solo or test party). The modes played so far are kept in order (lobby "porder").
        /// </summary>
        ArcadeMode NextPartyMode(System.Random rng, out bool newParty)
        {
            int played = PartyRound;
            var order = PartyOrder();
            newParty = played <= 0 || played >= MatchSettings.PartyRounds || order.Count != played;
            if (newParty)
            {
                order.Clear();
                SetPartyData(PartyScoreKey, "");
                SetPartyData(PartyScoredKey, "");
                SetPartyData(PartyVoteKey, "");
                played = 0;
            }
            var mode = PartyVoteWinner(played + 1, rng) ?? RandomUnplayed(order, rng);
            order.Add(mode);
            var codes = new List<string>();
            foreach (var m in order) codes.Add(((int)m).ToString());
            SetPartyData(PartyOrderKey, string.Join(",", codes));
            SetPartyData(PartyRoundKey, (played + 1).ToString());
            return mode;
        }

        /// <summary>
        /// Did these two do equally well this round (so they share a place)? By each mode's own
        /// measure: race time, points, coins, key time, how long they lasted, Infected's order.
        /// </summary>
        /// <summary>The place (0 = 1st) of standings[i], sharing it with anyone tied above.</summary>
        public int PlaceAt(List<RacePlayer> standings, int i)
        {
            while (i > 0 && SamePlace(standings[i - 1], standings[i])) i--;
            return i;
        }

        public bool SamePlace(RacePlayer a, RacePlayer b)
        {
            if (a.left || b.left) return a.left && b.left;
            if (Settings.IsInfected) return InfectedSamePlace(a, b);
            if (Settings.IsMinotaur) return MinoSamePlace(a, b);
            if (Settings.IsPropHunt) return PropSamePlace(a, b);
            if (Settings.IsTrails) return TrailsSamePlace(a, b);
            if (Settings.IsKing) return a.kingPoints == b.kingPoints;
            if (Settings.IsCoins) return a.coins == b.coins;
            if (Settings.IsHeist)
            {
                bool wa = _heistWinner != 0 && a.id == _heistWinner, wb = _heistWinner != 0 && b.id == _heistWinner;
                return !wa && !wb && Mathf.Abs(a.keyHeld - b.keyHeld) < 0.05f;
            }
            if (Settings.IsPotato || Settings.IsThinIce)
            {
                bool ia = a.outAt < 0f, ib = b.outAt < 0f;
                if (ia || ib) return ia && ib;
                return Mathf.Abs(a.outAt - b.outAt) < 0.05f;
            }
            // Races (Collapse): finishers by time; everyone who didn't finish shares the place after them.
            if (a.finished != b.finished) return false;
            if (a.finished) return Mathf.Abs(a.score - b.score) < 0.005f;
            return a.dnf == b.dnf;
        }

        /// <summary>A round has started: say which one.</summary>
        void PartyRoundBegins()
        {
            if (!Settings.party) return;
            InfectedFeed.Add((Loc.F($"PARTY NIGHT  ·  ROUND {PartyRound} OF {MatchSettings.PartyRounds}: {Loc.Upper(Loc.T(MatchSettings.ArcadeName(Settings.arcade)))}"),
                new Color(1f, 0.6f, 0.95f), Time.unscaledTime));
        }

        /// <summary>Host, at a round's results: its placings' points onto the scoreboard (once per round).</summary>
        void PartyRoundOver()
        {
            if (!Settings.party || (InSteamLobby && !IsHost) || _partyScoredRound == _round) return;
            _partyScoredRound = _round;
            var table = new Dictionary<ulong, PartyEntry>();
            var order = new List<ulong>();
            foreach (var e in PartyTable()) { e.last = 0; table[e.id] = e; order.Add(e.id); }
            var standings = Standings();
            // The Minotaur (user's rule): its own score out of 10, for the share of runners it kept in the
            // Labyrinth, and the runners placed only against each other. (Placed among them, it lost out
            // whenever runners escaped, however well it hunted.)
            RacePlayer mino = Settings.IsMinotaur ? Players.Find(x => x.id == _minoId) : null;
            if (mino != null) standings.Remove(mino);
            var scored = new List<(RacePlayer p, int pts)>();
            if (mino != null)
            {
                int runners = 0, kept = 0;
                foreach (var r in Players) { if (r == mino || r.left) continue; runners++; if (r.escapedAt < 0f) kept++; }
                scored.Add((mino, mino.left || runners == 0 ? 0 : Mathf.RoundToInt(10f * kept / runners)));
            }
            for (int i = 0; i < standings.Count; i++)
            {
                var p = standings[i];
                // Players who tie share the higher place's points (the next place after them is skipped).
                int place = PlaceAt(standings, i);
                scored.Add((p, p.left ? 0 : PartyPoints[Mathf.Min(place, PartyPoints.Length - 1)]));
            }
            foreach (var (p, pts) in scored)
            {
                if (!table.TryGetValue(p.id, out var e)) { table[p.id] = e = new PartyEntry { id = p.id }; order.Add(p.id); }
                e.name = p.name;
                e.points += pts;
                e.last = pts;
            }
            var parts = new List<string>();
            foreach (var id in order)
            {
                var e = table[id];
                string name = (e.name ?? "").Replace(',', ' ').Replace(':', ' ').Replace('|', ' ');
                parts.Add($"{e.id}:{e.points}:{e.last}:{name}");
            }
            SetPartyData(PartyScoreKey, string.Join(",", parts));
            SetPartyData(PartyScoredKey, PartyRound.ToString());   // (everyone's games: this round's scores are in)
        }

        /// <summary>
        /// Everyone, once a round's scores are in: your round wins this party (Clean Sweep) and, after
        /// the last round, whether you won it (Life of the Party). Both count only with 3 or more real
        /// players, not in a private lobby.
        /// </summary>
        void PartyTitlesUpdate()
        {
            if (!Settings.party || State != SessionState.Results || _partyNotedRound == _round) return;
            int round = PartyRound;
            if (round <= 0 || PartyData(PartyScoredKey) != round.ToString()) return;
            _partyNotedRound = _round;
            if (round == 1) _partyFirsts = _partyRoundsSeen = 0;
            var me = LocalPlayer;
            if (me == null) return;
            var table = PartyTable();
            var mine = table.Find(e => e.id == me.id);
            if (mine == null) return;
            _partyRoundsSeen++;
            if (mine.last == PartyPoints[0]) _partyFirsts++;
            bool final = round >= MatchSettings.PartyRounds, counts = final && CountsForArcadeTitles && !Demo.On; // (the titles are for winning five rounds: the demo has three)
            bool won = counts && !table.Exists(e => e.id != me.id && e.points > mine.points);
            bool sweep = counts && _partyFirsts >= MatchSettings.PartyRounds && _partyRoundsSeen >= MatchSettings.PartyRounds;
            PlayerStats.RecordPartyRound(_partyFirsts, won, sweep);

            // A ranked Party Night (user's rule): the final scoreboard is one ranked match, and your
            // place on it a ranked podium. Only if you played every round of it.
            if (final && Settings.ranked && !IsPrivate && InSteamLobby && _partyRoundsSeen >= MatchSettings.PartyRounds)
            {
                int place = 1;
                foreach (var e in table) if (e.id != me.id && e.points > mine.points) place++;
                if (RankedRating.RecordPartyMatch(place, table.Count, RaceKey())) GlobalBoards.UploadPodiums();
            }
        }

        // ---------------- Testing without a lobby ----------------

        List<BotRacer.Spec> _testPartyBots;
        int _testPartyRound;

        /// <summary>Test only: start a Party Night with bots and no network (round 1).</summary>
        public void TestParty(int bots, int botSeed = 8080)
        {
            LeaveQuietly();
            _partyLocal.Clear();
            _partyScoredRound = _partyNotedRound = -1;
            _testPartyRound = 0;
            _testPartyBots = BotRacer.Make(bots, 2.4f, new System.Random(botSeed), new[] { "Player" });
            Settings = new MatchSettings { arcade = ArcadeMode.Party, party = true, bots = true, maxPlayers = bots + 1 };
            IsPrivate = true;
            TestPartyNext();
        }

        /// <summary>Test only: the next round of the test party (the same bots).</summary>
        public void TestPartyNext()
        {
            ClearRace();
            var rng = new System.Random(unchecked(9001 + _testPartyRound * 7919));
            var mode = NextPartyMode(rng, out _);
            var s = MatchSettings.ArcadePool(mode, rng, _testPartyBots.Count + 1, true);
            s.party = true;
            Settings = s;
            _testPartyRound++;
            BeginRace(_testPartyRound, s.NewSeedCode(), ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, _testPartyBots);
        }

        /// <summary>Test only: end the round being played now (as if its clock had run out).</summary>
        public void TestEndRound()
        {
            _infOver = _kingOver = _heistOver = _coinsOver = _potatoOver = _iceOver = _minoOver = _propOver = _trOver = true;
            if (Settings.IsCollapse) foreach (var p in Players) if (!p.finished) { p.dnf = true; if (p.isLocal) _localFinished = true; }
        }
    }
}
