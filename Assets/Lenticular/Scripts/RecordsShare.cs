#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>Someone's personal records as they shared them on Steam (with each run's recording, where it has one).</summary>
    public class SharedRecords
    {
        public ulong owner;
        public string name = "";
        public string sharedOn = "";
        public readonly List<RecordBook.Entry> entries = new List<RecordBook.Entry>();
        /// <summary>Each record's run (key: seed_mode), for watching it later.</summary>
        public readonly Dictionary<string, RunLog> runs = new Dictionary<string, RunLog>();
        /// <summary>Each record's check against its run (RecordVerify), by the same key.</summary>
        public readonly Dictionary<string, (RecordCheck check, string reason)> checks = new Dictionary<string, (RecordCheck, string)>();
        public static string Key(long seed, int mode) => $"{seed}_{mode}";
    }

    /// <summary>
    /// Personal records shared on Steam, so anyone can look a player up by Steam ID (Steam has no search
    /// by name, and no servers of our own are needed). One leaderboard, "Lenticular_Records_v2": each
    /// player's entry (score = how many records they hold) carries one attached file holding all their
    /// records and each one's run recording. The file is signed for its owner's Steam account, so an
    /// edited one is refused when it's downloaded.
    ///
    /// Uploading: after a new record (and at start-up if your records changed since the last upload),
    /// at most once every 75 s (Steam allows 10 leaderboard uploads per 10 minutes): the file is written
    /// to Steam Cloud, shared (FileShare), your entry is updated, and the file attached to it.
    /// Needs Steam Cloud working for the game (the real App ID with a cloud quota).
    /// </summary>
    public static class RecordsShare
    {
        // "_v2": records on the second maze generator (MazePuzzle.Generation 2). The "_v1" board's
        // records were set on mazes no seed builds any more.
        const string BoardName = "Lenticular_Records_v2";
        const string CloudFile = "lenticular_records_share.dat";
        const int Magic = 0x3153524C; // "LRS1"
        const int MaxRunBytes = 900 * 1024; // the runs stop being included past this (records still are)
        const float UploadGap = 75f;
        const ulong SteamId64Base = 76561197960265728UL; // a Steam ID is this plus the account's friend code

        /// <summary>A lookup is under way.</summary>
        public static bool Busy { get; private set; }
        /// <summary>Why the last lookup found nothing ("" = fine).</summary>
        public static string Error { get; private set; } = "";
        /// <summary>The player being looked at (null = your own records).</summary>
        public static SharedRecords Viewing { get; private set; }
        /// <summary>How your own shared records stand ("" = not shared yet this session).</summary>
        public static string MyStatus { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Busy = false; Error = ""; Viewing = null; MyStatus = "";
            s_dirty = false; s_uploading = false; s_lastUpload = -999f; s_request = 0;
#if !DISABLESTEAMWORKS
            s_haveBoard = false;
#endif
        }

        /// <summary>Show this player's records again (back from watching one of their runs).</summary>
        public static void RestoreViewing(SharedRecords shared) { Viewing = shared; Error = ""; Busy = false; }

        /// <summary>Back to your own records.</summary>
        public static void ClearViewing() { Viewing = null; Error = ""; Busy = false; s_request++; }

        // ---------------- Steam IDs ----------------

        /// <summary>
        /// A Steam ID from what was typed: the 17-digit Steam ID, a profile link (…/profiles/7656…),
        /// or the shorter friend code from Steam's Add a Friend page.
        /// </summary>
        public static bool TryParseId(string text, out ulong id)
        {
            id = 0;
            text = (text ?? "").Trim();
            int p = text.IndexOf("/profiles/", StringComparison.OrdinalIgnoreCase);
            if (p >= 0) text = text.Substring(p + "/profiles/".Length);
            var digits = new StringBuilder();
            foreach (char c in text)
            {
                if (char.IsDigit(c)) digits.Append(c);
                else if (c == '/' || char.IsWhiteSpace(c)) { if (digits.Length > 0) break; }
                else return false;
            }
            if (digits.Length == 0 || !ulong.TryParse(digits.ToString(), out ulong v)) return false;
            if (v > 0 && v <= uint.MaxValue) { id = SteamId64Base + v; return true; } // a friend code
            if (v > SteamId64Base && v <= SteamId64Base + uint.MaxValue) { id = v; return true; }
            return false;
        }

        /// <summary>Your Steam ID ("" without Steam).</summary>
        public static string MyId
        {
            get
            {
#if !DISABLESTEAMWORKS
                if (SteamService.Ready) return SteamUser.GetSteamID().m_SteamID.ToString();
#endif
                return "";
            }
        }

        // ---------------- The shared file ----------------

        static string Identity(ulong owner) => "steam:" + owner; // (as SaveAccount names a Steam account's saves)

        /// <summary>Your records and their runs, packed and signed for your account.</summary>
        public static byte[] BuildFile(ulong owner, string name, List<RecordBook.Entry> records)
        {
            byte[] body;
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, true))
                using (var w = new BinaryWriter(gz))
                {
                    w.Write(Magic);
                    w.Write(owner);
                    w.Write(name ?? "");
                    w.Write(DateTime.UtcNow.ToString("yyyy-MM-dd"));
                    w.Write(records.Count);
                    int budget = MaxRunBytes;
                    foreach (var e in records) // (fastest first, so the best runs keep their recordings)
                    {
                        w.Write(e.seed); w.Write(e.mode); w.Write(e.time); w.Write(e.shifts);
                        w.Write(e.minShifts); w.Write(e.scored); w.Write(e.date ?? "");
                        var log = RecordBook.LoadGhost(e.seed, (GameMode)e.mode);
                        var run = log?.ToBytes();
                        if (run != null && run.Length <= budget) { budget -= run.Length; w.Write(run.Length); w.Write(run); }
                        else w.Write(0);
                    }
                }
                body = ms.ToArray();
            }
            string text = Convert.ToBase64String(body);
            return Encoding.UTF8.GetBytes(text + "\n" + RecordBook.SignAs(text, Identity(owner)));
        }

        /// <summary>A downloaded file, checked: signed for <paramref name="owner"/> and well formed (null and a reason if not).</summary>
        public static SharedRecords ReadFile(byte[] file, ulong owner, out string why)
        {
            why = "";
            try
            {
                var lines = Encoding.UTF8.GetString(file).Split('\n');
                if (lines.Length < 2 || RecordBook.SignAs(lines[0], Identity(owner)) != lines[1].Trim())
                { why = Loc.T("Their shared records failed the game's check (edited or damaged), so they aren't shown."); return null; }
                var shared = new SharedRecords { owner = owner };
                using (var ms = new MemoryStream(Convert.FromBase64String(lines[0])))
                using (var gz = new GZipStream(ms, CompressionMode.Decompress))
                using (var r = new BinaryReader(gz))
                {
                    if (r.ReadInt32() != Magic || r.ReadUInt64() != owner) { why = Loc.T("Their shared records couldn't be read."); return null; }
                    shared.name = r.ReadString();
                    shared.sharedOn = r.ReadString();
                    int n = r.ReadInt32();
                    if (n < 0 || n > 100000) { why = Loc.T("Their shared records couldn't be read."); return null; }
                    for (int i = 0; i < n; i++)
                    {
                        var e = new RecordBook.Entry
                        {
                            seed = r.ReadInt64(), mode = r.ReadInt32(), time = r.ReadSingle(), shifts = r.ReadInt32(),
                            minShifts = r.ReadInt32(), scored = r.ReadInt32(), date = r.ReadString(),
                        };
                        int len = r.ReadInt32();
                        if (len < 0 || len > MaxRunBytes) { why = Loc.T("Their shared records couldn't be read."); return null; }
                        RunLog log = null;
                        if (len > 0) { try { log = RunLog.FromBytes(r.ReadBytes(len)); } catch (Exception) { log = null; } }
                        if (!RecordBook.Keeps((GameMode)e.mode) || !SeedCode.TryDecode(e.seed, out _, out _, out _, out _, out _)) continue;
                        if (!(e.time > 0f) || e.shifts < 0) continue;
                        shared.entries.Add(e);
                        if (log != null) shared.runs[SharedRecords.Key(e.seed, e.mode)] = log;
                    }
                }
                shared.entries.Sort((a, b) => a.ShownScore.CompareTo(b.ShownScore));
                return shared;
            }
            catch (Exception) { why = Loc.T("Their shared records couldn't be read."); return null; }
        }

        /// <summary>What's in your records (to notice they changed since the last upload).</summary>
        static string Fingerprint(List<RecordBook.Entry> records)
        {
            var sb = new StringBuilder();
            foreach (var e in records) sb.Append(e.sig).Append(';');
            return RecordBook.Sign("share|" + sb).Substring(0, 24);
        }

        static string UploadedKey(string id) => "Lenticular.RecordsShare.Uploaded." + id;

        // ---------------- Uploading yours ----------------

        static bool s_dirty, s_uploading;
        static float s_lastUpload = -999f;
        static int s_request;

        /// <summary>A new personal record: upload your shared records soon.</summary>
        public static void MarkChanged()
        {
            if (Demo.On) return;
           
            s_dirty = true;
            RecordsShareDriver.Ensure();
        }

        /// <summary>Steam is ready: upload if your records changed since they were last shared.</summary>
        public static void OnSteamReady()
        {
            string id = MyId;
            if (id.Length == 0 || Demo.On) return;
            var mine = RecordBook.All();
            if (mine.Count > 0 && PlayerPrefs.GetString(UploadedKey(id), "") != Fingerprint(mine)) MarkChanged();
            else if (mine.Count > 0) MyStatus = Loc.T("Your records are shared on Steam.");
        }

        /// <summary>Called every frame by the driver: uploads when it's due.</summary>
        internal static void Tick()
        {
            if (!s_dirty || s_uploading || Time.unscaledTime - s_lastUpload < UploadGap) return;
#if !DISABLESTEAMWORKS
            if (!SteamService.Ready) return;
            s_dirty = false;
            Upload();
#else
            s_dirty = false;
#endif
        }

#if DISABLESTEAMWORKS
        public static void Search(ulong id) { Error = Loc.T("Looking up records needs Steam."); }
#else
        static SteamLeaderboard_t s_board;
        static bool s_haveBoard;
        static CallResult<LeaderboardFindResult_t> s_find;
        static readonly List<Action<SteamLeaderboard_t>> s_waiting = new List<Action<SteamLeaderboard_t>>();
        static CallResult<RemoteStorageFileShareResult_t> s_share;
        static CallResult<LeaderboardScoreUploaded_t> s_upload;
        static CallResult<LeaderboardUGCSet_t> s_attach;
        static CallResult<LeaderboardScoresDownloaded_t> s_download;
        static CallResult<RemoteStorageDownloadUGCResult_t> s_ugc;

        /// <summary>Run with the board's handle (finding or creating it on first use); fail() if Steam can't be reached.</summary>
        static void WithBoard(Action<SteamLeaderboard_t> then, Action fail)
        {
            if (s_haveBoard) { then(s_board); return; }
            s_waiting.Add(then);
            if (s_waiting.Count > 1) return;
            s_find = CallResult<LeaderboardFindResult_t>.Create((r, io) =>
            {
                var waiting = new List<Action<SteamLeaderboard_t>>(s_waiting);
                s_waiting.Clear();
                if (io || r.m_bLeaderboardFound == 0) { fail(); return; }
                s_board = r.m_hSteamLeaderboard;
                s_haveBoard = true;
                foreach (var w in waiting) w(s_board);
            });
            s_find.Set(SteamUserStats.FindOrCreateLeaderboard(BoardName,
                ELeaderboardSortMethod.k_ELeaderboardSortMethodDescending, ELeaderboardDisplayType.k_ELeaderboardDisplayTypeNumeric));
        }

        static void Upload()
        {
            var mine = RecordBook.All();
            if (mine.Count == 0) return;
            string id = MyId;
            string print = Fingerprint(mine);
            byte[] file;
            try { file = BuildFile(SteamUser.GetSteamID().m_SteamID, SteamService.PlayerName, mine); }
            catch (Exception e) { UploadFailed(Loc.F($"Couldn't pack your records: {e.Message}")); return; }

            s_uploading = true;
            s_lastUpload = Time.unscaledTime;
            if (!SteamRemoteStorage.FileWrite(CloudFile, file, file.Length)) { UploadFailed(Loc.T("Steam Cloud wouldn't take the file (is Steam Cloud on for the game?).")); return; }
            s_share = CallResult<RemoteStorageFileShareResult_t>.Create((sr, io) =>
            {
                if (io || sr.m_eResult != EResult.k_EResultOK) { UploadFailed(Loc.F($"Steam couldn't share the file ({sr.m_eResult}).")); return; }
                var handle = sr.m_hFile;
                WithBoard(board =>
                {
                    s_upload = CallResult<LeaderboardScoreUploaded_t>.Create((ur, io2) =>
                    {
                        if (io2 || ur.m_bSuccess == 0) { UploadFailed(Loc.T("The records board didn't take your entry.")); return; }
                        s_attach = CallResult<LeaderboardUGCSet_t>.Create((ar, io3) =>
                        {
                            if (io3 || ar.m_eResult != EResult.k_EResultOK) { UploadFailed(Loc.F($"Steam couldn't attach your records ({ar.m_eResult}).")); return; }
                            s_uploading = false;
                            PlayerPrefs.SetString(UploadedKey(id), print);
                            PlayerPrefs.Save();
                            MyStatus = Loc.T("Your records are shared on Steam.");
                            Debug.Log($"[Lenticular] Records shared ({mine.Count}, {file.Length / 1024f:0.0} KB).");
                        });
                        s_attach.Set(SteamUserStats.AttachLeaderboardUGC(board, handle));
                    });
                    // Score = how many records you hold; details: the layout version.
                    var details = new[] { 1 };
                    s_upload.Set(SteamUserStats.UploadLeaderboardScore(board, ELeaderboardUploadScoreMethod.k_ELeaderboardUploadScoreMethodForceUpdate,
                        mine.Count, details, details.Length));
                }, () => UploadFailed(Loc.T("Couldn't reach the records board.")));
            });
            s_share.Set(SteamRemoteStorage.FileShare(CloudFile));
        }

        /// <summary>why: the reason, already translated (it is shown on the records page).</summary>
        static void UploadFailed(string why)
        {
            s_uploading = false;
            s_dirty = true; // (try again after the gap)
            MyStatus = Loc.F($"Not shared yet: {why}");
            Debug.Log("[Lenticular] Sharing records failed: " + why);
        }

        // ---------------- Looking someone up ----------------

        /// <summary>Download a player's shared records (by Steam ID) and show them (Viewing), or say why not (Error).</summary>
        public static void Search(ulong id)
        {
            int request = ++s_request;
            Viewing = null;
            if (!SteamService.Ready) { Error = Loc.T("Looking up records needs Steam running and signed in."); Busy = false; return; }
            Busy = true;
            Error = "";
            var who = new CSteamID(id);
            SteamFriends.RequestUserInformation(who, true); // (their name, in case the file has none)
            void Fail(string why) { if (request != s_request) return; Busy = false; Error = why; }

            WithBoard(board =>
            {
                s_download = CallResult<LeaderboardScoresDownloaded_t>.Create((r, io) =>
                {
                    if (request != s_request) return;
                    if (io) { Fail(Loc.T("Couldn't reach the records board.")); return; }
                    var details = new int[4];
                    if (r.m_cEntryCount < 1 || !SteamUserStats.GetDownloadedLeaderboardEntry(r.m_hSteamLeaderboardEntries, 0, out var e, details, details.Length))
                    { Fail(Loc.T("That player hasn't shared any records yet.")); return; }
                    if (e.m_hUGC == UGCHandle_t.Invalid) { Fail(Loc.T("That player's records haven't finished uploading.")); return; }
                    s_ugc = CallResult<RemoteStorageDownloadUGCResult_t>.Create((d, io2) =>
                    {
                        if (request != s_request) return;
                        if (io2 || d.m_eResult != EResult.k_EResultOK || d.m_nSizeInBytes <= 0) { Fail(Loc.T("Couldn't download their records.")); return; }
                        var buf = new byte[d.m_nSizeInBytes];
                        int got = SteamRemoteStorage.UGCRead(d.m_hFile, buf, buf.Length, 0, EUGCReadAction.k_EUGCRead_ContinueReadingUntilFinished);
                        if (got != buf.Length) { Fail(Loc.T("Couldn't download their records.")); return; }
                        var shared = ReadFile(buf, id, out string why);
                        if (shared == null) { Fail(why); return; }
                        if (string.IsNullOrEmpty(shared.name)) shared.name = SteamFriends.GetFriendPersonaName(who);
                        Viewing = shared;
                        RecordVerify.CheckAll(shared);   // (every record replayed on this computer, one a frame)
                        Busy = false;
                        Error = shared.entries.Count == 0 ? Loc.T("That player has no Normal or Locked records shared.") : "";
                    });
                    s_ugc.Set(SteamRemoteStorage.UGCDownload(e.m_hUGC, 0));
                });
                s_download.Set(SteamUserStats.DownloadLeaderboardEntriesForUsers(board, new[] { who }, 1));
            }, () => Fail(Loc.T("Couldn't reach the records board.")));
        }
#endif
    }

    /// <summary>Keeps the records upload ticking (made when first needed; lives for the whole game).</summary>
    public class RecordsShareDriver : MonoBehaviour
    {
        static RecordsShareDriver s_instance;

        public static void Ensure()
        {
            if (s_instance != null || !Application.isPlaying) return;
            var go = new GameObject("Records share");
            DontDestroyOnLoad(go);
            go.hideFlags = HideFlags.HideInHierarchy;
            s_instance = go.AddComponent<RecordsShareDriver>();
        }

        void Update() { RecordsShare.Tick(); RecordVerify.Tick(); }
    }
}
