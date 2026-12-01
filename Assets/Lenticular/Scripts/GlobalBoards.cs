#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>Which board: one ELO board per difficulty (same order as MazeDifficulty), then the ranked podium board.</summary>
    public enum BoardKind { EloEasy, EloNormal, EloHard, EloExpert, EloMaster, RankedPodiums, Monthly }

    /// <summary>One row of a global leaderboard.</summary>
    public class BoardRow
    {
        public int rank;          // global position (1 = top)
        public ulong id;          // Steam ID
        public string name;
        public int score;         // ELO: rating. Podiums: points (1st 3, 2nd 2, 3rd 1).
        public int a, b, c;       // ELO: ranked races, best rating. Podiums: 1sts, 2nds, 3rds.
        public int matches;       // Podiums: ranked matches played (races and ranked Party Nights)
        public bool isMe;
        public bool verified = true; // signed by the game, with possible numbers
    }

    /// <summary>
    /// The global leaderboards, on Steam (no servers of our own): "ELO" (ranked rating; one board
    /// per difficulty, since each difficulty is rated separately), and
    /// "Ranked Podiums" (podium points from ranked matches).
    /// Each entry's details also carry the player's stats and their
    /// Steam name, so lists show names straight away and search can match them (Steam itself has
    /// no search by name: search scans the top 5,000 entries).
    ///
    /// On test App ID 480 these boards are shared space on Valve's test app, so their names carry
    /// a "Lenticular_" prefix and a version. With the game's own App ID, create them in Steamworks
    /// (or keep FindOrCreate) and they work the same.
    /// </summary>
    public static class GlobalBoards
    {
        public const int PageSize = 25;          // top 25, or you / a player with 12 either side
        public const int SearchDepth = 5000;     // how far down the boards a name search looks
        // Entry details (int32s): layout version, three stats, races played, name length, name (32
        // bytes), and a signature over the score and stats. Entries that aren't signed by the game, or
        // whose numbers are impossible, are hidden from the lists (see Verified).
        const int Layout = 2, DetailInts = 15, NameAt = 6, SigAt = 14;
        const int Margin = 35; // extra rows fetched around a page, so hidden entries don't leave it short
        // One ELO board per difficulty ("Lenticular_ELO_Normal_v1"...). (The old single board, "Lenticular_ELO_v1", is no longer used.)
        const string EloPrefix = "Lenticular_ELO_", EloSuffix = "_v1";
        const string RankedPodiumName = "Lenticular_PodiumsRanked_v1";

        /// <summary>The rows being shown (top 25, around you, around a player, or search results).</summary>
        public static readonly List<BoardRow> Rows = new List<BoardRow>();
        public static bool Busy { get; private set; }
        public static string Error { get; private set; } = "";
        public static int TotalEntries { get; private set; } = -1;
        /// <summary>Row to highlight (yours, or the player you searched for); 0 = none.</summary>
        public static int HighlightRank { get; private set; }
        /// <summary>Entries hidden from the current list as unverified (unsigned or impossible numbers).</summary>
        public static int HiddenCount { get; private set; }
        /// <summary>Bumped every time the rows change, so the UI can scroll to the highlight.</summary>
        public static int Version { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Rows.Clear(); Busy = false; Error = ""; TotalEntries = -1; HighlightRank = 0; HiddenCount = 0; Version = 0;
#if !DISABLESTEAMWORKS
            _handles.Clear(); _pending.Clear(); _findCalls.Clear(); _downloadCall = null; _uploadCalls.Clear(); _placingFind = null; _placingDownload = null;
#endif
        }

        // The monthly challenge: a new board each month ("Lenticular_Monthly_2026_11_v2").
        // From November 2026 the board keeps thousandths of a second (a fresh "_v2" board); earlier months stay on their hundredths "_v1" boards.
        const int ThousandthsFromMonth = 2026 * 12 + 10;
        static bool InThousandths(int month) => month >= ThousandthsFromMonth;
        // From the second maze generator (MazePuzzle.Generation 2, November 2026) the mazes are new, so
        // thousandths boards are "_v3" (the "_v2" scores were set on the old mazes).
        static string MonthlyName(int month) => $"Lenticular_Monthly_{month / 12}_{month % 12 + 1:00}_{(InThousandths(month) ? "v3" : "v1")}";
        /// <summary>A monthly board total (its stored units) in seconds.</summary>
        public static float MonthlyTotalSeconds(int total, int month) => total / (InThousandths(month) ? 1000f : 100f);

        static string BoardName(BoardKind k) =>
            IsElo(k) ? EloPrefix + EloDifficulty(k) + EloSuffix : IsMonthly(k) ? MonthlyName(ChallengeMazes.ThisMonth) : RankedPodiumName;

        public static bool IsElo(BoardKind k) => k <= BoardKind.EloMaster;
        public static bool IsPodiums(BoardKind k) => k == BoardKind.RankedPodiums;
        public static bool IsMonthly(BoardKind k) => k == BoardKind.Monthly;

        /// <summary>
        /// Monthly board score: more mazes solved ranks higher, then the lower total score (in
        /// thousandths of a second; hundredths on boards before November 2026). The board sorts highest first, like the others.
        /// </summary>
        public const int MonthlyMazeWeight = 100000000;
        public static int MonthlyScore(int mazes, int total) => mazes * MonthlyMazeWeight - Mathf.Clamp(total, 1, MonthlyMazeWeight - 1);
        /// <summary>The ELO board for a difficulty.</summary>
        public static BoardKind EloBoard(MazeDifficulty d) => (BoardKind)Mathf.Clamp((int)d, 0, (int)BoardKind.EloMaster);
        /// <summary>The difficulty an ELO board is for.</summary>
        public static MazeDifficulty EloDifficulty(BoardKind k) => (MazeDifficulty)Mathf.Clamp((int)k, 0, (int)BoardKind.EloMaster);

        // ---------------- Details: stats, races, name and signature ----------------

        /// <summary>The details for an entry: stats a/b/c, races played, the Steam name, signed for this board, player and score.</summary>
        public static int[] PackDetails(BoardKind k, ulong steamId, int score, int a, int b, int c, int races, string name)
        {
            var d = new int[DetailInts];
            d[0] = Layout; d[1] = a; d[2] = b; d[3] = c; d[4] = races;
            var bytes = Encoding.UTF8.GetBytes(name ?? "");
            int len = bytes.Length;
            if (len > 32)
            {
                // Cut to 32 bytes without splitting a character.
                len = 32;
                while (len > 0 && (bytes[len] & 0xC0) == 0x80) len--;
            }
            d[5] = len;
            for (int i = 0; i < len; i++) d[NameAt + i / 4] |= bytes[i] << (8 * (i % 4));
            d[SigAt] = Signature(k, steamId, score, d);
            return d;
        }

        public static string NameFromDetails(int[] d, int count)
        {
            if (count < NameAt || d[0] != Layout) return "";
            int len = Mathf.Clamp(d[5], 0, Mathf.Min(32, (count - NameAt) * 4));
            var bytes = new byte[len];
            for (int i = 0; i < len; i++) bytes[i] = (byte)((d[NameAt + i / 4] >> (8 * (i % 4))) & 0xFF);
            return Encoding.UTF8.GetString(bytes);
        }

        static byte[] s_sigKey;

        /// <summary>
        /// A 32-bit signature over the board, player, score, stats and races, made with a secret built
        /// into the game. Scores pushed to Steam by other tools don't have it, so they're hidden.
        /// (A determined cheater could still dig the secret out of the game; an IL2CPP build makes
        /// that much harder. Only a server with "trusted" boards removes it entirely.)
        /// </summary>
        static int Signature(BoardKind k, ulong steamId, int score, int[] d)
        {
            if (s_sigKey == null)
            {
                // Stored split and masked, so it isn't one readable string in the game files.
                byte[] a = { 0x45, 0x02, 0x39, 0x11, 0x5c, 0x18, 0x92, 0x5a, 0x03, 0xa8, 0x46, 0x69, 0x56, 0xc2, 0x67, 0xcd };
                byte[] b = { 0xf6, 0xa4, 0x72, 0x39, 0xb9, 0x32, 0x82, 0xde, 0xb4, 0x92, 0xce, 0x50, 0xd1, 0x52, 0x73, 0x04 };
                var mix = new byte[a.Length];
                for (int i = 0; i < a.Length; i++) mix[i] = (byte)(a[i] ^ b[(i * 5 + 3) % b.Length] ^ (i * 29));
                using (var sha = System.Security.Cryptography.SHA256.Create()) s_sigKey = sha.ComputeHash(mix);
            }
            string msg = $"{BoardName(k)}|{steamId}|{score}|{d[1]}|{d[2]}|{d[3]}|{d[4]}";
            using (var hmac = new System.Security.Cryptography.HMACSHA256(s_sigKey))
                return BitConverter.ToInt32(hmac.ComputeHash(Encoding.UTF8.GetBytes(msg)), 0);
        }

        /// <summary>Most rating a player could have moved in this many ranked races (every race won outright).</summary>
        static int MaxRatingSwing(int games) =>
            (int)(RankedRating.PlacementK * Mathf.Min(games, RankedRating.PlacementGames) + RankedRating.K * Mathf.Max(0, games - RankedRating.PlacementGames));

        /// <summary>
        /// Is this entry trustworthy enough to list? Signed by the game, and numbers that are possible:
        /// ELO within reach of 1000 for its number of ranked races, best rating at least the current one;
        /// podium points exactly 3/2/1 per 1st/2nd/3rd, and no more podiums than races.
        /// </summary>
        public static bool Verified(BoardKind k, ulong steamId, int score, int[] d, int count)
        {
            if (count < DetailInts || d[0] != Layout) return false;
            if (d[SigAt] != Signature(k, steamId, score, d)) return false;
            int a = d[1], b = d[2], c = d[3], races = d[4];
            if (races < 1 || a < 0 || b < 0 || c < 0) return false;
            if (IsMonthly(k))
            {
                // a = mazes solved, b = total score (thousandths; hundredths before November 2026), c = the month, races = tries used.
                return a >= 1 && a <= ChallengeMazes.MonthlyWeeks && c == ChallengeMazes.ThisMonth
                    && races >= a && races <= ChallengeMazes.MonthlyWeeks * ChallengeMazes.MonthlyTries
                    && b >= a * (InThousandths(c) ? 10000 : 1000) && score == MonthlyScore(a, b);
            }
            if (IsElo(k))
            {
                int games = a, peak = b, swing = MaxRatingSwing(games);
                if (games != races) return false;
                if (score < RankedRating.Floor || score > RankedRating.Start + swing + 1) return false;
                if (score < RankedRating.Start - swing - 1) return false;
                if (peak < score - 1 || peak < RankedRating.Start || peak > RankedRating.Start + swing + 1) return false;
                return true;
            }
            return score == RankedRating.PodiumPoints(a, b, c) && a + b + c <= races && score > 0;
        }

        /// <summary>Test only: show these rows as if downloaded.</summary>
        public static void TestShow(List<BoardRow> rows, int total, int highlight, int hidden = 0)
        {
            Rows.Clear(); Rows.AddRange(rows);
            TotalEntries = total; HighlightRank = highlight; HiddenCount = hidden; Busy = false; Error = ""; Version++;
        }

        /// <summary>
        /// From a downloaded stretch of the board, the rows to show: the verified ones, up to 25 —
        /// from the top, or centred on one row (12 verified above and below it). Your own row always shows.
        /// </summary>
        static List<BoardRow> PickPage(List<BoardRow> all, int centre)
        {
            var page = new List<BoardRow>();
            if (centre < 0)
            {
                foreach (var r in all) if ((r.verified || r.isMe) && page.Count < PageSize) page.Add(r);
            }
            else
            {
                var above = new List<BoardRow>();
                for (int i = centre - 1; i >= 0 && above.Count < 12; i--) if (all[i].verified || all[i].isMe) above.Insert(0, all[i]);
                page.AddRange(above);
                page.Add(all[centre]);
                for (int i = centre + 1; i < all.Count && page.Count < above.Count + 13; i++) if (all[i].verified || all[i].isMe) page.Add(all[i]);
            }
            // Hidden entries within the stretch shown.
            HiddenCount = 0;
            if (page.Count > 0)
                foreach (var r in all)
                    if (!r.verified && !r.isMe && r.rank > page[0].rank && r.rank < page[page.Count - 1].rank) HiddenCount++;
            return page;
        }

#if DISABLESTEAMWORKS
        public static void ShowTop(BoardKind k) => Unavailable();
        public static void ShowAroundMe(BoardKind k) => Unavailable();
        public static void ShowAround(BoardKind k, int rank, ulong id = 0) => Unavailable();
        public static void Search(BoardKind k, string text) => Unavailable();
        public static void UploadElo(MazeDifficulty d) { }
        public static void UploadPodiums() { }
        public static void UploadMonthly() { }
        public static bool CheckMonthlyPlacing(int month, Action<int, int> done) => false;
        static void Unavailable() { Rows.Clear(); Error = Loc.T("Leaderboards need Steam."); Version++; }
#else
        // (By board name: the monthly board changes name each month.)
        static readonly Dictionary<string, SteamLeaderboard_t> _handles = new Dictionary<string, SteamLeaderboard_t>();
        static readonly Dictionary<string, List<Action<SteamLeaderboard_t>>> _pending = new Dictionary<string, List<Action<SteamLeaderboard_t>>>();
        static readonly Dictionary<string, CallResult<LeaderboardFindResult_t>> _findCalls = new Dictionary<string, CallResult<LeaderboardFindResult_t>>();
        static CallResult<LeaderboardScoresDownloaded_t> _downloadCall;
        static readonly List<CallResult<LeaderboardScoreUploaded_t>> _uploadCalls = new List<CallResult<LeaderboardScoreUploaded_t>>();
        static int _request; // only the latest download's answer is shown

        static bool SteamOk()
        {
            if (SteamService.Ready) return true;
            Rows.Clear(); Busy = false; Error = Loc.T("Leaderboards need Steam running and signed in."); Version++;
            return false;
        }

        /// <summary>Run with the board's handle (finding or creating the board on first use).</summary>
        static void WithBoard(BoardKind k, Action<SteamLeaderboard_t> then)
        {
            string name = BoardName(k);
            if (_handles.TryGetValue(name, out var h)) { then(h); return; }
            if (!_pending.TryGetValue(name, out var list)) _pending[name] = list = new List<Action<SteamLeaderboard_t>>();
            list.Add(then);
            if (list.Count > 1) return; // already looking it up
            var call = CallResult<LeaderboardFindResult_t>.Create((r, io) =>
            {
                var waiting = _pending[name];
                _pending[name] = new List<Action<SteamLeaderboard_t>>();
                if (io || r.m_bLeaderboardFound == 0) { Fail(Loc.T("Couldn't reach the Steam leaderboards.")); return; }
                _handles[name] = r.m_hSteamLeaderboard;
                foreach (var w in waiting) w(r.m_hSteamLeaderboard);
            });
            _findCalls[name] = call;
            call.Set(SteamUserStats.FindOrCreateLeaderboard(name,
                ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric));
        }

        static void Fail(string why) { Busy = false; Error = why; Rows.Clear(); Version++; }

        /// <summary>The top 25 (verified entries; a few extra are fetched in case some are hidden).</summary>
        public static void ShowTop(BoardKind k) =>
            Download(k, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, 1, PageSize + Margin, 0, null);

        /// <summary>You, with 12 above and 12 below (highlighted).</summary>
        public static void ShowAroundMe(BoardKind k) =>
            Download(k, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobalAroundUser, -12 - Margin, 12 + Margin, -1, null);

        /// <summary>A player at this rank, with 12 above and 12 below (highlighted).</summary>
        public static void ShowAround(BoardKind k, int rank, ulong id = 0) =>
            Download(k, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, Mathf.Max(1, rank - 12 - Margin), rank + 12 + Margin, rank, null);

        /// <summary>
        /// Search by Steam name (any part, any case) in the top 5,000. One match jumps to that
        /// player with 12 either side; several are listed (up to 25) to pick from.
        /// </summary>
        public static void Search(BoardKind k, string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            Download(k, ELeaderboardDataRequest.k_ELeaderboardDataRequestGlobal, 1, SearchDepth, 0, rows =>
            {
                var matches = rows.FindAll(r => (r.verified || r.isMe) && r.name.IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0);
                HiddenCount = 0;
                if (matches.Count == 1) { ShowAround(k, matches[0].rank, matches[0].id); return; }
                Rows.Clear();
                for (int i = 0; i < matches.Count && i < PageSize; i++) Rows.Add(matches[i]);
                Busy = false;
                HighlightRank = 0;
                Error = matches.Count == 0 ? Loc.F($"No player called \"{text}\" in the top {SearchDepth:N0}.") : "";
                Version++;
            });
        }

        /// <param name="highlight">Rank to highlight; -1 = your own row; 0 = none.</param>
        /// <param name="then">Instead of showing the rows, hand them to this (search).</param>
        static void Download(BoardKind k, ELeaderboardDataRequest type, int start, int end, int highlight, Action<List<BoardRow>> then)
        {
            if (!SteamOk()) return;
            Busy = true;
            Error = "";
            int request = ++_request;
            WithBoard(k, board =>
            {
                _downloadCall = CallResult<LeaderboardScoresDownloaded_t>.Create((r, io) =>
                {
                    if (request != _request) return; // a newer request replaced this one
                    if (io) { Fail(Loc.T("Couldn't download the leaderboard.")); return; }
                    TotalEntries = SteamUserStats.GetLeaderboardEntryCount(board);
                    var me = SteamUser.GetSteamID();
                    var rows = new List<BoardRow>();
                    var details = new int[DetailInts];
                    for (int i = 0; i < r.m_cEntryCount; i++)
                    {
                        Array.Clear(details, 0, details.Length);
                        if (!SteamUserStats.GetDownloadedLeaderboardEntry(r.m_hSteamLeaderboardEntries, i, out var e, details, DetailInts)) continue;
                        string name = NameFromDetails(details, e.m_cDetails);
                        if (name.Length == 0)
                        {
                            name = SteamFriends.GetFriendPersonaName(e.m_steamIDUser);
                            SteamFriends.RequestUserInformation(e.m_steamIDUser, true); // fills in for next time
                        }
                        rows.Add(new BoardRow
                        {
                            rank = e.m_nGlobalRank, id = e.m_steamIDUser.m_SteamID, name = name, score = e.m_nScore,
                            a = details[1], b = details[2], c = details[3], matches = details[4], isMe = e.m_steamIDUser == me,
                            verified = Verified(k, e.m_steamIDUser.m_SteamID, e.m_nScore, details, e.m_cDetails),
                        });
                    }
                    if (then != null) { then(rows); return; }
                    // Which row the page centres on: you (-1), a given rank, or none (from the top).
                    int centre = highlight == -1 ? rows.FindIndex(x => x.isMe) : highlight > 0 ? rows.FindIndex(x => x.rank == highlight) : -1;
                    Rows.Clear();
                    Rows.AddRange(PickPage(rows, highlight != 0 && centre < 0 ? -1 : centre));
                    Busy = false;
                    HighlightRank = highlight == -1 ? (rows.Find(x => x.isMe)?.rank ?? 0) : highlight;
                    if (highlight == -1 && HighlightRank == 0)
                        Error = IsElo(k) ? Loc.F($"You're not on this board yet: play a ranked match on {Loc.T(EloDifficulty(k).ToString())}.")
                            : IsMonthly(k) ? Loc.T("You're not on this board yet: solve one of this month's challenge mazes.")
                            : Loc.T("You're not on this board yet: finish on the podium in a ranked match.");
                    Version++;
                });
                _downloadCall.Set(SteamUserStats.DownloadLeaderboardEntries(board, type, start, end));
            });
        }

        // ---------------- Uploading your entry ----------------

        /// <summary>Your ranked rating at a difficulty, to that difficulty's board (after at least one ranked race there).</summary>
        public static void UploadElo(MazeDifficulty d)
        {
            int games = RankedRating.Games(d);
            if (!SteamService.Ready || games < 1) return;
            int score = Mathf.RoundToInt(RankedRating.Rating(d));
            var kind = EloBoard(d);
            Upload(kind, score, PackDetails(kind, SteamUser.GetSteamID().m_SteamID, score,
                games, Mathf.RoundToInt(RankedRating.Peak(d)), 0, games, SteamService.PlayerName));
        }

        /// <summary>Your ranked podium points and 1st / 2nd / 3rd counts (after at least one podium).</summary>
        public static void UploadPodiums()
        {
            if (!SteamService.Ready || RankedRating.PodiumPoints() < 1) return;
            var (f, s, t) = RankedRating.Podiums();
            var kind = BoardKind.RankedPodiums;
            int score = RankedRating.PodiumPoints(f, s, t);
            Upload(kind, score, PackDetails(kind, SteamUser.GetSteamID().m_SteamID, score, f, s, t, RankedRating.RankedMatches, SteamService.PlayerName));   // (races = ranked matches played)
        }

        /// <summary>This month's challenge: mazes solved and the total of their best scores (after at least one).</summary>
        public static void UploadMonthly()
        {
            int mazes = ChallengeProgress.MonthSolvedCount;
            if (!SteamService.Ready || mazes < 1) return;
            int total = Mathf.RoundToInt(ChallengeProgress.MonthTotal * (InThousandths(ChallengeMazes.ThisMonth) ? 1000f : 100f));
            var kind = BoardKind.Monthly;
            int score = MonthlyScore(mazes, total);
            Upload(kind, score, PackDetails(kind, SteamUser.GetSteamID().m_SteamID, score,
                mazes, total, ChallengeMazes.ThisMonth, ChallengeProgress.MonthTriesUsed, SteamService.PlayerName));
        }

        static CallResult<LeaderboardFindResult_t> _placingFind;
        static CallResult<LeaderboardScoresDownloaded_t> _placingDownload;

        /// <summary>
        /// Your final place on a finished month's board: done(rank, entries) (rank 0 = not on it).
        /// Nothing is called back if Steam can't be reached (try again later). False if it couldn't start.
        /// </summary>
        public static bool CheckMonthlyPlacing(int month, Action<int, int> done)
        {
            if (!SteamService.Ready) return false;
            _placingFind = CallResult<LeaderboardFindResult_t>.Create((r, io) =>
            {
                if (io) return;
                if (r.m_bLeaderboardFound == 0) { done(0, 0); return; } // no one played that month
                var board = r.m_hSteamLeaderboard;
                _placingDownload = CallResult<LeaderboardScoresDownloaded_t>.Create((d, io2) =>
                {
                    if (io2) return;
                    int total = SteamUserStats.GetLeaderboardEntryCount(board);
                    var details = new int[DetailInts];
                    if (d.m_cEntryCount > 0 && SteamUserStats.GetDownloadedLeaderboardEntry(d.m_hSteamLeaderboardEntries, 0, out var e, details, DetailInts)
                        && e.m_steamIDUser == SteamUser.GetSteamID())
                        done(e.m_nGlobalRank, total);
                    else done(0, total);
                });
                _placingDownload.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(board, new[] { SteamUser.GetSteamID() }, 1));
            });
            _placingFind.Set(SteamUserStats.FindLeaderboard(MonthlyName(month)));
            return true;
        }

        static void Upload(BoardKind k, int score, int[] details)
        {
            if (Demo.On) return; // (the boards are the full game's)
            WithBoard(k, board =>
            {
                var call = CallResult<LeaderboardScoreUploaded_t>.Create((r, io) =>
                {
                    if (io || r.m_bSuccess == 0) Debug.Log($"[Lenticular] Leaderboard upload to {BoardName(k)} failed.");
                });
                _uploadCalls.Add(call);
                if (_uploadCalls.Count > 8) _uploadCalls.RemoveAt(0);
                // Force update: ratings can go down as well as up.
                call.Set(SteamUserStats.UploadLeaderboardScore(board, ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodForceUpdate,
                    score, details, details.Length));
            });
        }
#endif
    }
}
