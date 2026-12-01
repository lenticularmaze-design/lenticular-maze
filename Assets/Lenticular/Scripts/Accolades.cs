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
    /// <summary>
    /// Accolades: the titles a player has earned and the day each was earned, shown as ribbons in
    /// the Leaderboards' Accolades window. Your own come from this PC (see PlayerStats.NoteEarnedTitles);
    /// so other players can look them up by Steam ID without a server of our own, each player's list
    /// is also kept on a Steam leaderboard ("Lenticular_Accolades_v1"): the entry's score is how many
    /// they have, and its details carry each accolade (a 16-bit code for the title and the day), with
    /// a signature from the game so a list pushed by other tools isn't shown.
    /// </summary>
    public static class Accolades
    {
        public const int MaxAccolades = 60;        // details: layout, count, 60 accolades, signature (64 ints, Steam's limit)
        const int Layout = 2, DetailInts = 64, SigAt = 63;   // (2: monthly placings and Founder included)
        const string BoardName = "Lenticular_Accolades_v1";

        public struct Entry { public string id; public int day; }

        /// <summary>The accolades being shown (yours, or a player you looked up).</summary>
        public static readonly List<Entry> Shown = new List<Entry>();
        public static string ShownName { get; private set; } = "";
        public static bool ShowingMine { get; private set; } = true;
        public static bool Busy { get; private set; }
        public static string Note { get; private set; } = "";

        // A player looked up: what their board entry claims, and who it's from. Only the ribbons their
        // Steam achievements back up are shown (SteamTitleCheck), redone as Steam's answers arrive.
        static readonly List<Entry> _claimed = new List<Entry>();
        static ulong _claimedBy;
        static int _checkedAt = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Shown.Clear(); ShownName = ""; ShowingMine = true; Busy = false; Note = "";
            _claimed.Clear(); _claimedBy = 0; _checkedAt = -1;
#if !DISABLESTEAMWORKS
            _board = default; _haveBoard = false; _find = null; _download = null; _upload = null;
#endif
        }

        /// <summary>Note any titles newly earned (today), and put yours on Steam if anything changed.</summary>
        public static void Refresh()
        {
            if (Demo.On) return; // (titles and ribbons are the full game's)
            if (PlayerStats.NoteEarnedTitles(ChallengeMazes.Today)) Upload();
        }

        /// <summary>Show your own accolades (and make sure Steam has the latest copy).</summary>
        public static void ShowMine()
        {
            PlayerStats.NoteEarnedTitles(ChallengeMazes.Today);
            Shown.Clear();
            _claimed.Clear(); _claimedBy = 0;
            if (ShowAllForTesting) AddAllForTesting();
            else
                foreach (var (id, day) in PlayerStats.Accolades())
                    if (PlayerTitles.TryGet(id, out _)) Shown.Add(new Entry { id = id, day = day });
            Order(Shown);
            ShowingMine = true;
            ShownName = SteamService.Ready ? SteamService.PlayerName : Loc.T("You");
            Busy = false;
            Note = Shown.Count == 0 ? Loc.T("No accolades yet: earn titles to collect ribbons.") : "";
            Upload();   // (always your real list, never the testing one)
        }

        /// <summary>
        /// TESTING: your Accolades window shows every ribbon (all titles, Founder, every month's title
        /// and all four placings for one month) so their looks can be checked. Only what's shown
        /// changes: what's saved and put on Steam is still your real list. Editor and the friends test build only: release builds always
        /// show just what you've earned.
        /// </summary>
        public static bool ShowAllForTesting => Application.isEditor || TestBuild.On; // (Editor and the friends test build; release builds show what you've earned)

        /// <summary>A looked-up player's ribbons: those Steam backs up (the rest wait for Steam, or aren't shown).</summary>
        static void ShowChecked()
        {
            _checkedAt = SteamTitleCheck.Version;
            Shown.Clear();
            bool waiting = false;
            foreach (var e in _claimed)
            {
                var v = SteamTitleCheck.Check(_claimedBy, e.id);
                if (v == SteamTitleCheck.Verdict.Yes) Shown.Add(e);
                else if (v == SteamTitleCheck.Verdict.Pending) waiting = true;
            }
            Order(Shown);
            Note = waiting ? Loc.T("Checking their ribbons with Steam…") : Shown.Count == 0 ? Loc.T("No accolades yet.") : "";
        }

        /// <summary>Each frame with Steam: a looked-up player's ribbons, again once Steam has answered.</summary>
        internal static void Tick()
        {
            if (_claimedBy != 0 && !ShowingMine && !Busy && _checkedAt != SteamTitleCheck.Version) ShowChecked();
        }

        const int TestMonth = 2026 * 12 + 9;   // October 2026 (Nightshade) for the four placing ribbons

        static void AddAllForTesting()
        {
            int today = ChallengeMazes.Today;   // (all the same day, so the challenge ones keep the title list's order)
            foreach (var t in PlayerTitles.All)
                if (!t.reserved && (t.id != PlayerTitles.CreatorId || PlayerTitles.IsCreator)) Shown.Add(new Entry { id = t.id, day = today });   // (never the one of one, unless it's yours)
            for (int tier = 1; tier <= 4; tier++)
                Shown.Add(new Entry { id = PlayerTitles.RankId(tier, TestMonth), day = ChallengeMazes.DayNumber(ChallengeMazes.MonthStart(TestMonth + 1)) });
        }

        /// <summary>The day number as a date ("12 November 2026"), in the language in use.</summary>
        public static string DateOf(int day) => day < 0 ? Loc.T("an unknown day")
            : ChallengeMazes.FullDate(ChallengeMazes.DayStart(day));

        // ---------------- Packing ----------------

        // ---------------- Order ----------------

        /// <summary>
        /// The order ribbons are shown in: Founder first, then the challenge ones (daily and monthly
        /// titles and monthly placings) in the order they were earned, then the rest in the order of
        /// the title list.
        /// </summary>
        public static void Order(List<Entry> list)
        {
            int Group(string id) => id == PlayerTitles.CreatorId ? -1 : id == PlayerTitles.FounderId ? 0 : IsChallenge(id) ? 1 : 2;   // (Dimension Weaver before everything)
            int ListIndex(string id)
            {
                for (int i = 0; i < PlayerTitles.All.Length; i++) if (PlayerTitles.All[i].id == id) return i;
                return int.MaxValue;
            }
            var orig = new List<Entry>(list);
            list.Sort((a, b) =>
            {
                int ga = Group(a.id), gb = Group(b.id);
                if (ga != gb) return ga.CompareTo(gb);
                if (ga == 1 && a.day != b.day) return a.day.CompareTo(b.day);
                if (ga == 2) return ListIndex(a.id).CompareTo(ListIndex(b.id));
                return orig.IndexOf(a).CompareTo(orig.IndexOf(b));     // (same day: as recorded)
            });
        }

        /// <summary>A daily or monthly challenge title, or a monthly placing.</summary>
        public static bool IsChallenge(string id) =>
            Array.IndexOf(PlayerTitles.DailyIds, id) >= 0 || (id.StartsWith("month") && PlayerTitles.TryGet(id, out _))
            || (id.StartsWith("mr") && PlayerTitles.TryGet(id, out _));

        // ---------------- Packing ----------------

        /// <summary>
        /// A title's 16-bit code: for listed titles a hash of the id (so codes never shift when titles
        /// are added) below 0xF000; monthly placings are 0xF000 + tier and month (they aren't listed).
        /// </summary>
        static int Code(string id)
        {
            if (id.StartsWith("mr") && PlayerTitles.TryGet(id, out var rank) && rank.tier > 0 && int.TryParse(id.Substring(4), out int month))
                return 0xF000 | ((rank.tier - 1) << 10) | Mathf.Clamp(month - 2026 * 12, 0, 1023);
            uint h = 2166136261;
            foreach (char c in id) { h ^= c; h *= 16777619; }
            return (int)((h ^ (h >> 16)) % 0xF000);
        }

        static string FromCode(int code)
        {
            if (code >= 0xF000) return PlayerTitles.RankId(((code >> 10) & 3) + 1, 2026 * 12 + (code & 1023));
            foreach (var t in PlayerTitles.All) if (!t.reserved && Code(t.id) == code) return t.id;
            return null;
        }

        static int[] Pack(ulong steamId, List<(string id, int day)> list)
        {
            // In the order they're shown (so if there were ever more than fit, the special ones are kept).
            var ordered = new List<Entry>();
            foreach (var (id, day) in list) ordered.Add(new Entry { id = id, day = day });
            Order(ordered);
            list = new List<(string id, int day)>();
            foreach (var e in ordered) list.Add((e.id, e.day));
            var d = new int[DetailInts];
            d[0] = Layout;
            int n = Mathf.Min(list.Count, MaxAccolades);
            d[1] = n;
            for (int i = 0; i < n; i++) d[2 + i] = (Code(list[i].id) << 16) | (Mathf.Clamp(list[i].day, 0, 0xFFFF) & 0xFFFF);
            d[SigAt] = Signature(steamId, d);
            return d;
        }

        static bool Unpack(ulong steamId, int[] d, int count, List<Entry> into)
        {
            into.Clear();
            if (count < DetailInts || d[0] != Layout || d[SigAt] != Signature(steamId, d)) return false;
            int n = Mathf.Clamp(d[1], 0, MaxAccolades);
            for (int i = 0; i < n; i++)
            {
                string id = FromCode((d[2 + i] >> 16) & 0xFFFF);
                if (id == PlayerTitles.CreatorId && steamId != PlayerTitles.CreatorSteamId) continue;   // (one of one: only on the creator's own board entry)
                if (id != null) into.Add(new Entry { id = id, day = d[2 + i] & 0xFFFF });
            }
            return true;
        }

        static byte[] s_key;

        static int Signature(ulong steamId, int[] d)
        {
            if (s_key == null)
            {
                // Stored split and masked, so it isn't one readable string in the game files.
                byte[] a = { 0x3a, 0xbf, 0xbf, 0x2a, 0xde, 0xd1, 0xca, 0xbd, 0x58, 0x41, 0x54, 0x0a, 0x47, 0x38, 0xef, 0xf8 };
                byte[] b = { 0x63, 0x71, 0x30, 0x2c, 0x87, 0x92, 0x2f, 0xb2, 0xf6, 0xc9, 0x4f, 0x1d, 0xed, 0x0a, 0x37, 0xe5 };
                var mix = new byte[a.Length];
                for (int i = 0; i < a.Length; i++) mix[i] = (byte)(a[i] ^ b[(i * 9 + 2) % b.Length] ^ (i * 37));
                using (var sha = System.Security.Cryptography.SHA256.Create()) s_key = sha.ComputeHash(mix);
            }
            var sb = new StringBuilder(BoardName).Append('|').Append(steamId);
            for (int i = 0; i < SigAt; i++) sb.Append('|').Append(d[i]);
            using (var hmac = new System.Security.Cryptography.HMACSHA256(s_key))
                return BitConverter.ToInt32(hmac.ComputeHash(Encoding.UTF8.GetBytes(sb.ToString())), 0);
        }

        // ---------------- Steam ----------------

#if DISABLESTEAMWORKS
        static void Upload() { }
        public static void Search(string text) { Note = Loc.T("Looking up players needs Steam."); }
#else
        static SteamLeaderboard_t _board;
        static bool _haveBoard;
        static CallResult<LeaderboardFindResult_t> _find;
        static CallResult<LeaderboardScoresDownloaded_t> _download;
        static CallResult<LeaderboardScoreUploaded_t> _upload;

        static void WithBoard(Action then, Action failed)
        {
            if (_haveBoard) { then(); return; }
            if (!SteamService.Ready) { failed(); return; }
            _find = CallResult<LeaderboardFindResult_t>.Create((r, io) =>
            {
                if (io || r.m_bLeaderboardFound == 0) { failed(); return; }
                _board = r.m_hSteamLeaderboard; _haveBoard = true;
                then();
            });
            _find.Set(SteamUserStats.FindOrCreateLeaderboard(BoardName, ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric));
        }

        /// <summary>Put your accolades on Steam (so others can look you up).</summary>
        static void Upload()
        {
            if (!SteamService.Ready) return;
            var list = new List<(string, int)>(PlayerStats.Accolades());
            if (list.Count == 0) return;
            ulong me = SteamUser.GetSteamID().m_SteamID;
            var details = Pack(me, list);
            WithBoard(() =>
            {
                _upload = CallResult<LeaderboardScoreUploaded_t>.Create((r, io) =>
                {
                    if (io || r.m_bSuccess == 0) Debug.Log("[Lenticular] Accolades upload failed.");
                });
                _upload.Set(SteamUserStats.UploadLeaderboardScore(_board, ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodForceUpdate,
                    details[1], details, details.Length));
            }, () => { });
        }

        /// <summary>Look up another player's accolades by their Steam ID (the 17-digit number).</summary>
        public static void Search(string text)
        {
            text = (text ?? "").Trim();
            if (!ulong.TryParse(text, out ulong id) || id < 76561197960265728UL)
            {
                Note = Loc.T("That isn't a Steam ID: it's the 17-digit number on their Steam profile.");
                return;
            }
            if (!SteamService.Ready) { Note = Loc.T("Looking up players needs Steam running and signed in."); return; }
            if (SteamUser.GetSteamID().m_SteamID == id) { ShowMine(); return; }
            Busy = true;
            Note = Loc.T("Looking them up…");
            Shown.Clear();
            _claimed.Clear(); _claimedBy = 0;
            ShowingMine = false;
            var user = new CSteamID(id);
            SteamFriends.RequestUserInformation(user, true);
            ShownName = SteamFriends.GetFriendPersonaName(user);
            if (string.IsNullOrEmpty(ShownName) || ShownName == "[unknown]") ShownName = text;
            WithBoard(() =>
            {
                _download = CallResult<LeaderboardScoresDownloaded_t>.Create((r, io) =>
                {
                    Busy = false;
                    if (io) { Note = Loc.T("Couldn't reach Steam. Try again in a moment."); return; }
                    var details = new int[DetailInts];
                    if (r.m_cEntryCount < 1 || !SteamUserStats.GetDownloadedLeaderboardEntry(r.m_hSteamLeaderboardEntries, 0, out var e, details, DetailInts))
                    {
                        Note = Loc.T("No accolades found for that player (they may not have played since accolades arrived).");
                        return;
                    }
                    string name = SteamFriends.GetFriendPersonaName(user);
                    if (!string.IsNullOrEmpty(name) && name != "[unknown]") ShownName = name;
                    if (!Unpack(id, details, e.m_cDetails, _claimed)) { Note = Loc.T("That player's accolades couldn't be verified."); return; }
                    _claimedBy = id;
                    ShowChecked();
                });
                _download.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(_board, new[] { user }, 1));
            }, () => { Busy = false; Note = Loc.T("Couldn't reach the Steam leaderboards."); });
        }
#endif
    }
}
