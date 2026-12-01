using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Your Daily and Monthly challenge progress, saved on this PC in three hidden, encrypted copies (see Save):
    /// the daily streak and counts the daily titles are earned from, this month's tries and best
    /// scores, and which months you've finished all four mazes in. No seeds are ever saved here.
    /// </summary>
    public static class ChallengeProgress
    {
        [Serializable]
        class FileData
        {
            public int version = 1;
            public int mazes;                        // the maze generator the bests were set on (MazePuzzle.Generation; missing = 0)
            // Daily.
            public int lastDailyDay = int.MinValue;  // the last day a daily was solved
            public int streak;                       // days in a row (up to lastDailyDay)
            public int bestStreak;
            public int dailiesSolved;                // days solved (each day counts once)
            public int perfectDays;                  // days solved with no more shifts than the fewest
            public int todayDay = int.MinValue;      // the day the "today" numbers are for
            public float todayBest = -1f;            // best score today (time + solo penalty per extra shift)
            public int todayShifts, todayMin;
            public bool todayPerfect;
            public int todayRuns;
            // Monthly (this month only).
            public int month = int.MinValue;
            public int[] tries = new int[ChallengeMazes.MonthlyWeeks];
            public float[] best = { -1f, -1f, -1f, -1f };       // best score per week (-1 none)
            public float[] bestTime = { -1f, -1f, -1f, -1f };
            public int[] bestShifts = new int[ChallengeMazes.MonthlyWeeks];
            public int[] months = new int[0];                  // months with all four mazes solved
            // Monthly placings (given once the month is over).
            public int[] played = new int[0];                  // months you put a score on the board
            public int[] placed = new int[0];                  // months whose final placing has been checked
            public string[] rankTitles = new string[0];        // placing titles earned (ids), oldest first
            // The demo: new random mazes played on a day (see Demo).
            public int demoDay = int.MinValue, demoMazes;
        }

        static FileData _data;

        /// <summary>What the solved panel says about the challenge run just finished ("" for none).</summary>
        public static string LastResult { get; private set; } = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _data = null; LastResult = ""; }

        // ---------------- Daily ----------------

        /// <summary>Your streak as it stands today (0 once a day has been missed).</summary>
        public static int Streak { get { Load(); return _data.lastDailyDay >= ChallengeMazes.Today - 1 ? _data.streak : 0; } }
        public static int BestStreak { get { Load(); return _data.bestStreak; } }
        public static int DailiesSolved { get { Load(); return _data.dailiesSolved; } }
        public static int PerfectDays { get { Load(); return _data.perfectDays; } }
        public static bool SolvedToday { get { Load(); return _data.lastDailyDay == ChallengeMazes.Today; } }
        public static float TodayBest { get { Load(); return _data.todayDay == ChallengeMazes.Today ? _data.todayBest : -1f; } }
        public static int TodayShifts { get { Load(); return _data.todayShifts; } }
        public static int TodayMin { get { Load(); return _data.todayMin; } }
        public static bool TodayPerfect { get { Load(); return _data.todayDay == ChallengeMazes.Today && _data.todayPerfect; } }
        public static int TodayRuns { get { Load(); return _data.todayDay == ChallengeMazes.Today ? _data.todayRuns : 0; } }

        /// <summary>A daily run was started (counted for "runs today").</summary>
        public static void StartDaily(ChallengeMaze m)
        {
            Load();
            NewDay(m.period);
            _data.todayRuns++;
            Save();
        }

        static void NewDay(int day)
        {
            if (_data.todayDay == day) return;
            _data.todayDay = day;
            _data.todayBest = -1f;
            _data.todayShifts = _data.todayMin = 0;
            _data.todayPerfect = false;
            _data.todayRuns = 0;
        }

        static void SolveDaily(ChallengeMaze m, float time, int shifts, int minShifts)
        {
            NewDay(m.period);
            bool perfect = shifts <= minShifts;
            bool firstToday = _data.lastDailyDay != m.period;
            if (firstToday)
            {
                _data.streak = _data.lastDailyDay == m.period - 1 ? _data.streak + 1 : 1;
                _data.bestStreak = Mathf.Max(_data.bestStreak, _data.streak);
                _data.lastDailyDay = m.period;
                _data.dailiesSolved++;
            }
            if (perfect && !_data.todayPerfect) { _data.todayPerfect = true; _data.perfectDays++; }
            // Scored like every solo run: the time plus the solo penalty for each extra shift.
            float score = m.Score(time, shifts, minShifts);
            bool newBest = _data.todayBest < 0f || score < _data.todayBest;
            if (newBest) { _data.todayBest = score; _data.todayShifts = shifts; _data.todayMin = minShifts; }
            // (Translated as it is stored: the solved panel draws it as it is.)
            LastResult = (firstToday ? (_data.streak == 1 ? Loc.F($"DAILY SOLVED!  Score {ChallengeMazes.Clock(score)}  ·  Streak {_data.streak} day")
                                                          : Loc.F($"DAILY SOLVED!  Score {ChallengeMazes.Clock(score)}  ·  Streak {_data.streak} days"))
                          : newBest ? Loc.F($"NEW BEST TODAY!  Score {ChallengeMazes.Clock(score)}") : Loc.F($"Score {ChallengeMazes.Clock(score)}  ·  best today {ChallengeMazes.Clock(_data.todayBest)}"))
                         + (perfect ? "  ·  " + Loc.T("Fewest shifts!") : "");
        }

        // ---------------- The demo's random mazes ----------------

        /// <summary>New random mazes played today (the demo: ten a day). A clock turned back doesn't give them back.</summary>
        public static int DemoMazesToday { get { Load(); return ChallengeMazes.Today <= _data.demoDay ? _data.demoMazes : 0; } }

        public static void CountDemoMaze()
        {
            Load();
            int today = ChallengeMazes.Today;
            if (today > _data.demoDay) { _data.demoDay = today; _data.demoMazes = 0; }
            _data.demoMazes++;
            Save();
        }

        // ---------------- Monthly ----------------

        static void ThisMonth()
        {
            int month = ChallengeMazes.ThisMonth;
            if (_data.month == month) return;
            _data.month = month;
            _data.tries = new int[ChallengeMazes.MonthlyWeeks];
            _data.best = new[] { -1f, -1f, -1f, -1f };
            _data.bestTime = new[] { -1f, -1f, -1f, -1f };
            _data.bestShifts = new int[ChallengeMazes.MonthlyWeeks];
        }

        public static int TriesUsed(int week) { Load(); ThisMonth(); return _data.tries[week]; }
        public static int TriesLeft(int week) => Mathf.Max(0, ChallengeMazes.MonthlyTries - TriesUsed(week));
        public static float BestScore(int week) { Load(); ThisMonth(); return _data.best[week]; }
        public static float BestTime(int week) { Load(); ThisMonth(); return _data.bestTime[week]; }
        public static int BestShifts(int week) { Load(); ThisMonth(); return _data.bestShifts[week]; }

        public static int MonthSolvedCount { get { Load(); ThisMonth(); int n = 0; foreach (var b in _data.best) if (b >= 0f) n++; return n; } }
        public static float MonthTotal { get { Load(); ThisMonth(); float t = 0f; foreach (var b in _data.best) if (b >= 0f) t += b; return t; } }
        public static int MonthTriesUsed { get { Load(); ThisMonth(); int n = 0; foreach (var t in _data.tries) n += t; return n; } }

        /// <summary>Have you finished all four mazes in any month of this calendar month (1-12)?</summary>
        public static bool FinishedMonthOf(int calendarMonth)
        {
            Load();
            foreach (int m in _data.months) if (ChallengeMazes.CalendarMonth(m) == calendarMonth) return true;
            return false;
        }

        /// <summary>Use one of a week's three tries (when its run starts). False if there are none left.</summary>
        public static bool UseTry(ChallengeMaze m)
        {
            Load();
            ThisMonth();
            if (m.period != _data.month || _data.tries[m.week] >= ChallengeMazes.MonthlyTries) return false;
            _data.tries[m.week]++;
            Save();
            return true;
        }

        static void SolveMonthly(ChallengeMaze m, float time, int shifts, int minShifts)
        {
            ThisMonth();
            if (m.period != _data.month) { LastResult = Loc.T("That month's challenge has ended."); return; }
            int w = m.week;
            float score = m.Score(time, shifts, minShifts);
            bool newBest = _data.best[w] < 0f || score < _data.best[w];
            if (newBest) { _data.best[w] = score; _data.bestTime[w] = time; _data.bestShifts[w] = shifts; }
            LastResult = newBest
                ? Loc.F($"WEEK {w + 1} SCORE {ChallengeMazes.Clock(score)}  ·  try {_data.tries[w]} of {ChallengeMazes.MonthlyTries}  ·  NEW BEST!")
                : Loc.F($"WEEK {w + 1} SCORE {ChallengeMazes.Clock(score)}  ·  try {_data.tries[w]} of {ChallengeMazes.MonthlyTries}  ·  best {ChallengeMazes.Clock(_data.best[w])}");
            if (MonthSolvedCountRaw() == ChallengeMazes.MonthlyWeeks && Array.IndexOf(_data.months, _data.month) < 0)
            {
                Array.Resize(ref _data.months, _data.months.Length + 1);
                _data.months[_data.months.Length - 1] = _data.month;
            }
            if (newBest)
            {
                GlobalBoards.UploadMonthly();
                AddTo(ref _data.played, _data.month);
            }
        }

        static void AddTo(ref int[] list, int value)
        {
            if (Array.IndexOf(list, value) >= 0) return;
            Array.Resize(ref list, list.Length + 1);
            list[list.Length - 1] = value;
        }

        // ---------------- Monthly placing titles ----------------

        /// <summary>A finished month you played whose final placing hasn't been checked yet (-1 none).</summary>
        public static int NextPlacingToCheck()
        {
            Load();
            int now = ChallengeMazes.ThisMonth;
            foreach (int m in _data.played)
                if (m < now && Array.IndexOf(_data.placed, m) < 0) return m;
            return -1;
        }

        /// <summary>
        /// The tier for a final placing (only the highest one is given): 4 first place, 3 top 10,
        /// 2 top 10%, 1 top 50%, 0 none.
        /// </summary>
        public static int TierFor(int rank, int total)
        {
            if (rank <= 0 || total <= 0) return 0;
            if (rank == 1) return 4;
            if (rank <= 10) return 3;
            if (rank <= Mathf.Max(1, Mathf.CeilToInt(total * 0.1f))) return 2;
            if (rank <= Mathf.CeilToInt(total * 0.5f)) return 1;
            return 0;
        }

        /// <summary>A month's final placing is in: give its title (if any). Returns the title id, or "".</summary>
        public static string RecordPlacing(int month, int rank, int total)
        {
            Load();
            AddTo(ref _data.placed, month);
            int tier = TierFor(rank, total);
            string id = "";
            if (tier > 0)
            {
                id = PlayerTitles.RankId(tier, month);
                if (Array.IndexOf(_data.rankTitles, id) < 0)
                {
                    Array.Resize(ref _data.rankTitles, _data.rankTitles.Length + 1);
                    _data.rankTitles[_data.rankTitles.Length - 1] = id;
                }
            }
            Save();
            return id;
        }

        public static bool HasRankTitle(string id) { Load(); return Array.IndexOf(_data.rankTitles, id) >= 0; }

        /// <summary>Placing titles you've earned, newest first.</summary>
        public static string[] RankTitles
        {
            get
            {
                Load();
                var a = (string[])_data.rankTitles.Clone();
                int MonthOf(string id) => int.TryParse(id.Length > 4 ? id.Substring(4) : "", out int m) ? m : 0;
                Array.Sort(a, (x, y) => MonthOf(y).CompareTo(MonthOf(x)));
                return a;
            }
        }

        static int MonthSolvedCountRaw() { int n = 0; foreach (var b in _data.best) if (b >= 0f) n++; return n; }

        // ---------------- A solved challenge run ----------------

        /// <summary>A verified solve of a challenge maze.</summary>
        public static void RecordSolve(ChallengeMaze m, float time, int shifts, int minShifts)
        {
            Load();
            if (m.kind == ChallengeKind.Daily) SolveDaily(m, time, shifts, minShifts);
            else SolveMonthly(m, time, shifts, minShifts);
            Save();
        }

        public static void ClearResult() => LastResult = "";

        // ---------------- File ----------------

        // ---------------- Saving: three hidden, encrypted copies ----------------
        //
        // So the monthly tries can't simply be reset by deleting a file, the progress is kept in
        // three places with names that don't give away what they are, each encrypted (no readable
        // text) and signed for the Steam account (or this PC without Steam). On loading, every copy that checks out is merged, keeping
        // the most tries used, the best scores and the furthest daily progress; then all three are
        // written again, so a deleted copy comes back. Only deleting all three resets it.

        // With a Steam account each copy is the account's own (the file in its save folder, which
        // Steam Cloud carries; the other two named after it). Without Steam, the PC's copies.
        static string FileCopy => Path.Combine(SaveAccount.Folder, "gfx", "pso_cache.bin");
        static string CacheCopy => Path.Combine(Application.temporaryCachePath, "ShaderCache", SaveAccount.SteamId == 0 ? "sc_7e41a0.tmp" : $"sc_7e41a0_{SaveAccount.SteamId:x}.tmp");
        static string PrefsCopy => SaveAccount.SteamId == 0 ? DevicePrefsCopy : $"{DevicePrefsCopy}_{SaveAccount.SteamId:x}";
        static string OldFile => Path.Combine(Application.persistentDataPath, "lenticular_challenges.dat"); // (the first version's plain file)

        // The PC's copies (before saves belonged to a Steam account).
        static string DeviceFileCopy => Path.Combine(Application.persistentDataPath, "gfx", "pso_cache.bin");
        static string DeviceCacheCopy => Path.Combine(Application.temporaryCachePath, "ShaderCache", "sc_7e41a0.tmp");
        const string DevicePrefsCopy = "unity.player.gfx_pso_hash";

        /// <summary>Forget what's loaded (the save account changed).</summary>
        internal static void Reload() => _data = null;

        /// <summary>
        /// The first time a Steam account is used on this PC: progress saved for the PC (the old way)
        /// becomes the account's. Skipped if the account already has progress (e.g. from Steam Cloud).
        /// </summary>
        internal static void MigrateFromDevice()
        {
            if (SaveAccount.SteamId == 0 || File.Exists(FileCopy)) return;
            var copies = new System.Collections.Generic.List<FileData>();
            void Add(FileData d) { if (d != null) { Fix(d); copies.Add(d); } }
            string device = SaveAccount.DeviceIdentity;
            Add(FromBlob(ReadFile(DeviceFileCopy), device));
            Add(FromBlob(ReadFile(DeviceCacheCopy), device));
            Add(FromBlob(PlayerPrefs.GetString(DevicePrefsCopy, ""), device));
            if (copies.Count == 0) return;
            _data = Merge(copies);
            Save(); // as the account's copies
            _data = null;
        }

        static void Load()
        {
            if (_data != null) return;
            var copies = new System.Collections.Generic.List<FileData>();
            void Add(FileData d) { if (d != null) { Fix(d); copies.Add(d); } }
            Add(FromBlob(ReadFile(FileCopy)));
            Add(FromBlob(ReadFile(CacheCopy)));
            Add(FromBlob(PlayerPrefs.GetString(PrefsCopy, "")));
            Add(ReadOldFile());
            _data = Merge(copies);
            _data.mazes = MazePuzzle.Generation;
            Save(); // (puts back any copy that was missing)
        }

        static void Fix(FileData d)
        {
            if (d.tries == null || d.tries.Length != 4) d.tries = new int[4];
            if (d.best == null || d.best.Length != 4) d.best = new[] { -1f, -1f, -1f, -1f };
            if (d.bestTime == null || d.bestTime.Length != 4) d.bestTime = new[] { -1f, -1f, -1f, -1f };
            if (d.bestShifts == null || d.bestShifts.Length != 4) d.bestShifts = new int[4];
            if (d.months == null) d.months = new int[0];
            if (d.played == null) d.played = new int[0];
            if (d.placed == null) d.placed = new int[0];
            if (d.rankTitles == null) d.rankTitles = new string[0];
            if (d.mazes != MazePuzzle.Generation)
            {
                // New mazes (every seed builds a new one): today's and this month's bests were set on
                // mazes that are gone, so they go. Streaks, days solved and titles stay.
                d.todayBest = -1f;
                d.todayShifts = d.todayMin = 0;
                d.todayPerfect = false;
                d.best = new[] { -1f, -1f, -1f, -1f };
                d.bestTime = new[] { -1f, -1f, -1f, -1f };
                d.bestShifts = new int[4];
                d.mazes = MazePuzzle.Generation;
            }
        }

        /// <summary>One set of progress from every copy found: the most tries, the best scores, the furthest daily progress.</summary>
        static FileData Merge(System.Collections.Generic.List<FileData> copies)
        {
            if (copies.Count == 0) return new FileData();
            // Daily: the copy that got furthest.
            var far = copies[0];
            foreach (var c in copies)
                if (c.dailiesSolved > far.dailiesSolved || (c.dailiesSolved == far.dailiesSolved &&
                    (c.lastDailyDay > far.lastDailyDay || (c.lastDailyDay == far.lastDailyDay &&
                    (c.todayDay > far.todayDay || (c.todayDay == far.todayDay && c.todayRuns > far.todayRuns))))))
                    far = c;
            var r = JsonUtility.FromJson<FileData>(JsonUtility.ToJson(far));
            Fix(r);
            // Monthly: the latest month any copy has; the most tries and the best scores among the copies for it.
            int month = int.MinValue;
            foreach (var c in copies) month = Mathf.Max(month, c.month);
            r.month = month;
            r.tries = new int[4];
            r.best = new[] { -1f, -1f, -1f, -1f };
            r.bestTime = new[] { -1f, -1f, -1f, -1f };
            r.bestShifts = new int[4];
            var months = new System.Collections.Generic.List<int>();
            var played = new System.Collections.Generic.List<int>();
            var placed = new System.Collections.Generic.List<int>();
            var ranks = new System.Collections.Generic.List<string>();
            foreach (var c in copies)
            {
                if (c.demoDay > r.demoDay) { r.demoDay = c.demoDay; r.demoMazes = c.demoMazes; }
                else if (c.demoDay == r.demoDay) r.demoMazes = Mathf.Max(r.demoMazes, c.demoMazes);
                r.bestStreak = Mathf.Max(r.bestStreak, c.bestStreak);
                r.perfectDays = Mathf.Max(r.perfectDays, c.perfectDays);
                foreach (int m in c.months) if (!months.Contains(m)) months.Add(m);
                foreach (int m in c.played) if (!played.Contains(m)) played.Add(m);
                foreach (int m in c.placed) if (!placed.Contains(m)) placed.Add(m);
                foreach (var id in c.rankTitles) if (!ranks.Contains(id)) ranks.Add(id);
                if (c.month != month) continue;
                for (int w = 0; w < 4; w++)
                {
                    r.tries[w] = Mathf.Max(r.tries[w], c.tries[w]);
                    if (c.best[w] >= 0f && (r.best[w] < 0f || c.best[w] < r.best[w]))
                    {
                        r.best[w] = c.best[w]; r.bestTime[w] = c.bestTime[w]; r.bestShifts[w] = c.bestShifts[w];
                    }
                }
            }
            r.months = months.ToArray();
            r.played = played.ToArray();
            r.placed = placed.ToArray();
            r.rankTitles = ranks.ToArray();
            return r;
        }

        static string ReadFile(string path)
        {
            try { return File.Exists(path) ? File.ReadAllText(path) : ""; } catch (Exception) { return ""; }
        }

        /// <summary>The first version's plain file: read once (if it checks out), then removed.</summary>
        static FileData ReadOldFile()
        {
            if (!File.Exists(OldFile)) return null;
            FileData data = null;
            try
            {
                var lines = File.ReadAllLines(OldFile);
                if (lines.Length >= 2 && RecordBook.SignAs(lines[0], SaveAccount.DeviceIdentity) == lines[1].Trim()) // (always signed for the PC)
                    data = JsonUtility.FromJson<FileData>(Encoding.UTF8.GetString(Convert.FromBase64String(lines[0])));
            }
            catch (Exception) { }
            try { File.Delete(OldFile); } catch (Exception) { }
            return data;
        }

        static void Save()
        {
            string blob;
            try { blob = ToBlob(_data); }
            catch (Exception e) { Debug.LogWarning($"[Lenticular] Couldn't save challenge progress: {e.Message}"); return; }
            WriteFile(FileCopy, blob);
            WriteFile(CacheCopy, blob);
            PlayerPrefs.SetString(PrefsCopy, blob);
            PlayerPrefs.Save();
            SteamAchievements.MarkDirty();
        }

        static void WriteFile(string path, string blob)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var temp = path + ".t";
                File.WriteAllText(temp, blob);
                if (File.Exists(path)) File.Delete(path);
                File.Move(temp, path);
            }
            catch (Exception) { } // (the other copies still hold it)
        }

        // ---- Encryption: AES with a key built into the game, then signed for this PC ----

        static byte[] s_aesKey;

        static byte[] AesKey()
        {
            if (s_aesKey != null) return s_aesKey;
            // Stored split and masked, so it isn't one readable string in the game files.
            byte[] a = { 0xab, 0x01, 0xc4, 0xdc, 0x40, 0x54, 0xb8, 0x93, 0x3d, 0x5a, 0x8a, 0x20, 0xa4, 0x0c, 0x7a, 0xdb };
            byte[] b = { 0x6b, 0xa8, 0x69, 0xbd, 0xf5, 0x63, 0xc0, 0x59, 0xcc, 0xf6, 0xd2, 0xdb, 0x1d, 0xad, 0xa1, 0x53 };
            var mix = new byte[a.Length];
            for (int i = 0; i < a.Length; i++) mix[i] = (byte)(a[i] ^ b[(i * 3 + 1) % b.Length] ^ (i * 53));
            using (var sha = System.Security.Cryptography.SHA256.Create()) s_aesKey = sha.ComputeHash(mix);
            return s_aesKey;
        }

        static string ToBlob(FileData d)
        {
            var plain = Encoding.UTF8.GetBytes(JsonUtility.ToJson(d));
            using (var aes = System.Security.Cryptography.Aes.Create())
            {
                aes.Key = AesKey();
                aes.GenerateIV();
                byte[] cipher;
                using (var enc = aes.CreateEncryptor()) cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
                var all = new byte[aes.IV.Length + cipher.Length];
                aes.IV.CopyTo(all, 0);
                cipher.CopyTo(all, aes.IV.Length);
                string body = Convert.ToBase64String(all);
                return body + "." + RecordBook.Sign(body);
            }
        }

        /// <summary>A copy back into progress; null if it's missing, edited or someone else's (signed for <paramref name="identity"/>, default the current one).</summary>
        static FileData FromBlob(string blob, string identity = null)
        {
            if (string.IsNullOrEmpty(blob)) return null;
            try
            {
                int dot = blob.LastIndexOf('.');
                if (dot <= 0) return null;
                string body = blob.Substring(0, dot);
                string sig = identity == null ? RecordBook.Sign(body) : RecordBook.SignAs(body, identity);
                if (sig != blob.Substring(dot + 1).Trim()) return null;
                var all = Convert.FromBase64String(body);
                using (var aes = System.Security.Cryptography.Aes.Create())
                {
                    aes.Key = AesKey();
                    var iv = new byte[16];
                    Array.Copy(all, iv, 16);
                    aes.IV = iv;
                    byte[] plain;
                    using (var dec = aes.CreateDecryptor()) plain = dec.TransformFinalBlock(all, 16, all.Length - 16);
                    return JsonUtility.FromJson<FileData>(Encoding.UTF8.GetString(plain));
                }
            }
            catch (Exception) { return null; }
        }
    }
}
