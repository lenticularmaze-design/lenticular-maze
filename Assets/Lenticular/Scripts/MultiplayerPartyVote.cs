using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Party Night's vote for the next round (user's rules, 2026-11-20). Between rounds (30 s, see
    /// <see cref="PartyNextRoundSeconds"/>) two arcade modes not yet played this party are put up at
    /// random; everyone clicks one, and can change their mind by clicking the other until the vote
    /// ends. The mode with more votes is played next; a tie goes to whichever reached the tied number
    /// of votes first; no votes at all, either one at random. Bots don't vote. Round 1 is still random.
    ///
    /// The host puts the two modes up (lobby data "pvote": next round, the two modes, when it ends) as
    /// the next-round countdown starts, and counts the votes when it starts that round. Each player's
    /// vote is member data ("pv": next round, choice, server time of the vote in ms).
    /// </summary>
    public partial class MultiplayerSession
    {
        const string PartyVoteKey = "pvote", PartyMyVoteKey = "pv";

        // (A test party with no lobby: votes kept here instead of member data.)
        readonly Dictionary<ulong, string> _partyLocalVotes = new Dictionary<ulong, string>();

        public struct PartyVoteInfo
        {
            public int round;          // the round being voted for
            public ArcadeMode a, b;
            public double endsAt;      // server time (s)
        }

        /// <summary>The vote put up for the next round (round 0 if none).</summary>
        public PartyVoteInfo PartyVote
        {
            get
            {
                var v = new PartyVoteInfo();
                var q = PartyData(PartyVoteKey).Split('|');
                if (q.Length < 4 || !int.TryParse(q[0], out v.round) || !int.TryParse(q[1], out int a) || !int.TryParse(q[2], out int b)
                    || !double.TryParse(q[3], NumberStyles.Float, CultureInfo.InvariantCulture, out v.endsAt)) return default;
                v.a = (ArcadeMode)a; v.b = (ArcadeMode)b;
                return v;
            }
        }

        /// <summary>The vote for the next round is open: show the two buttons and the timer.</summary>
        public bool PartyVoteOpen
        {
            get
            {
                if (!Settings.party || State != SessionState.Results || PartyFinal) return false;
                var v = PartyVote;
                return v.round > 0 && v.round == PartyRound + 1 && ServerNowPrecise() < v.endsAt + 0.5;
            }
        }

        /// <summary>Seconds left in the vote (0 when it's over).</summary>
        public float PartyVoteLeft => Mathf.Max(0f, (float)(PartyVote.endsAt - ServerNowPrecise()));

        /// <summary>Your vote this time: 0 the first mode, 1 the second, -1 none yet.</summary>
        public int MyPartyVote
        {
            get
            {
                var me = LocalPlayer;
                return me != null && ParseVote(VoteOf(me.id), PartyVote.round, out int c, out _) ? c : -1;
            }
        }

        /// <summary>Vote (or change your vote) for the next round: 0 the first mode, 1 the second.</summary>
        public void CastPartyVote(int choice)
        {
            if (!PartyVoteOpen || PartyVoteLeft <= 0f || (choice != 0 && choice != 1) || MyPartyVote == choice) return;
            var me = LocalPlayer;
            if (me == null) return;
            long ms = (long)(ServerNowPrecise() * 1000.0);
            string value = $"{PartyVote.round}|{choice}|{ms}";
            if (InSteamLobby) SetMember(PartyMyVoteKey, value);
            else _partyLocalVotes[me.id] = value;
        }

        /// <summary>How many votes each mode has so far.</summary>
        public (int a, int b) PartyVoteCounts()
        {
            int a = 0, b = 0, round = PartyVote.round;
            foreach (var p in Players)
            {
                if (p.isBot || p.isTest || p.left || !ParseVote(VoteOf(p.id), round, out int c, out _)) continue;
                if (c == 0) a++; else b++;
            }
            return (a, b);
        }

        string VoteOf(ulong id) => InSteamLobby ? MemberValue(id, PartyMyVoteKey) : (_partyLocalVotes.TryGetValue(id, out var v) ? v : "");

        static bool ParseVote(string s, int round, out int choice, out long at)
        {
            choice = -1; at = 0;
            var q = (s ?? "").Split('|');
            return q.Length >= 3 && int.TryParse(q[0], out int r) && r == round && round > 0
                && int.TryParse(q[1], out choice) && (choice == 0 || choice == 1) && long.TryParse(q[2], out at);
        }

        /// <summary>
        /// Host, as the next-round countdown starts: two modes not yet played this party, at random,
        /// put up to vote on until <paramref name="endsAt"/> (server time).
        /// </summary>
        void OpenPartyVote(double endsAt, System.Random rng)
        {
            int next = PartyRound + 1;
            var played = PartyOrder();
            var left = new List<ArcadeMode>();
            foreach (var m in Demo.PartyModes) if (!played.Contains(m)) left.Add(m);
            if (left.Count < 2) return; // (can't happen: 10 modes, 5 rounds; the demo 4 modes, 3 rounds)
            int i = rng.Next(left.Count), j = rng.Next(left.Count - 1);
            if (j >= i) j++;
            _partyLocalVotes.Clear();
            SetPartyData(PartyVoteKey, $"{next}|{(int)left[i]}|{(int)left[j]}|{endsAt.ToString("R", CultureInfo.InvariantCulture)}");
        }

        /// <summary>
        /// Host, starting round <paramref name="round"/>: the mode that won its vote (null if there was no
        /// vote for it). More votes wins; a tie goes to the mode that reached the tied count first; no
        /// votes, either at random.
        /// </summary>
        ArcadeMode? PartyVoteWinner(int round, System.Random rng)
        {
            var v = PartyVote;
            if (v.round != round || round <= 1) return null;
            var times = new[] { new List<long>(), new List<long>() };
            foreach (var p in Players)
            {
                if (p.isBot || p.isTest || p.left || !ParseVote(VoteOf(p.id), round, out int c, out long at)) continue;
                times[c].Add(at);
            }
            int na = times[0].Count, nb = times[1].Count;
            int pick;
            if (na != nb) pick = na > nb ? 0 : 1;
            else if (na == 0) pick = rng.Next(2);
            else
            {
                // Tied: whichever got its last (tying) vote in first reached that number first.
                times[0].Sort(); times[1].Sort();
                pick = times[0][na - 1] <= times[1][nb - 1] ? 0 : 1;
            }
            return pick == 0 ? v.a : v.b;
        }

        /// <summary>A mode not yet played this party, at random.</summary>
        static ArcadeMode RandomUnplayed(List<ArcadeMode> played, System.Random rng)
        {
            var left = new List<ArcadeMode>();
            foreach (var m in Demo.PartyModes) if (!played.Contains(m)) left.Add(m);
            if (left.Count == 0) left.AddRange(Demo.PartyModes);
            return left[rng.Next(left.Count)];
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: put the next round's vote up now (as the host would between rounds), for <paramref name="seconds"/>.</summary>
        public void TestOpenPartyVote(float seconds = PartyNextRoundSeconds) => OpenPartyVote(ServerNowPrecise() + seconds, new System.Random());

        /// <summary>Test only: a vote from another player (0 or 1), as if cast <paramref name="secondsAgo"/> ago.</summary>
        public void TestVoteFor(ulong id, int choice, float secondsAgo = 0f) =>
            _partyLocalVotes[id] = $"{PartyVote.round}|{choice}|{(long)((ServerNowPrecise() - secondsAgo) * 1000.0)}";
    }
}
