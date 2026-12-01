using System;
using System.IO;
using System.Text;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Lifetime stats that titles are earned from: verified solves counted by size, difficulty,
    /// dimensions, shape and mode, a few special solves, best times, and online races. Saved on
    /// this PC in a signed file (like the records and the rating): an edited or copied file is set
    /// aside and the stats start again. Only verified runs count; the tutorial maze doesn't.
    /// </summary>
    public static class PlayerStats
    {
        [Serializable]
        class FileData
        {
            public int version = 1;
            public int solved;                 // every verified solve
            public int[] bySize = new int[4];  // Small, Medium, Large, Huge
            public int[] byDifficulty = new int[5];
            public int[] byDimensions = new int[MazeWorld.MaxDimensions + 1];
            public int[] byShape = new int[16];          // by shape (room to spare)
            public int[] byMode = new int[8];
            public int hugeMaster9;            // Huge, Master, 9 dimensions
            public int hugeMaster9Hardcore;    // the same in a Hardcore mode
            public int[] byDifficulty9 = new int[5]; // solves with 9 dimensions, by difficulty
            public int[] byMode9 = new int[8];       // solves with 9 dimensions, by mode
            public int unbreakable;                  // Huge, 9 dimensions, Locked Hardcore Challenge, Expert or Master
            public int minimalNormal9;               // Normal, 9 dimensions, no more shifts than the maze's minimum
            public float bestHugeNormal9 = -1f;      // fastest Huge Normal 9-dimension solve (seconds; -1 none)
            public int[] bySize9 = new int[4];       // solves with 9 dimensions, by size
            public long totalShifts;                 // dimension shifts in every verified solve
            public float bestLargeNormal9 = -1f;     // fastest Large Normal 9-dimension solve
            public int perfectHugeExpert9;           // Huge Expert 9 dimensions at the fewest shifts
            public int masterNoFall9;                // Master 9 dimensions without falling
            public int recordsBeaten;                // personal bests beaten (not first times on a seed)
            public int[] byShapeExpert9 = new int[16]; // 9 dimensions, Expert or Master, by shape
            public int[] bySkin9 = new int[32];      // 9 dimensions, by maze skin
            public int[] bySkin = new int[32];       // every solve, by maze skin (Art Collector)
            public int nightSolves;                  // solves between midnight and 4 a.m. (local time)
            public int photoFinishes;                // ranked wins by under 0.1 s
            public int falls;                        // falls through holes in play
            public int houdini;                      // Master Locked, key in hand: shifted straight onto a hole
            public int lastManStanding;              // Infected (Multiplayer Arcade): the only survivor when time ran out
            public int collapseWins;                 // Collapse (Multiplayer Arcade): 1st with 3+ real players, not private
            public int hordeWins;                    // Infected: on the zombies' side when everyone was infected, 3+ real players, not private
            public int coinWins;                     // Coin Rush (Multiplayer Arcade): most points, 3+ real players, not private
            public int heistWins;                    // Key Heist (Multiplayer Arcade): escaped with the key, 3+ real players, not private
            public int kingWins;                     // King of the Dimension (Multiplayer Arcade): 1st with 3+ real players, not private
            public int potatoWins;                   // Hot Potato (Multiplayer Arcade): last one standing, 3+ real players, not private
            public int closeShaves;                  // Hot Potato: passed the bomb with under 1 s left, 3+ real players, not private
            public int iceWins;                      // Thin Ice (Multiplayer Arcade): last one standing, 3+ real players, not private
            public int neverStill;                   // Thin Ice: won without ever getting the MOVE! warning, 3+ real players, not private
            public int partyWins;                    // Party Night: most points after all 5 rounds, 3+ real players, not private
            public int cleanSweeps;                  // Party Night: won all 5 rounds, 3+ real players, not private
            public int theseusWins;                  // The Minotaur: first runner to escape, 3+ real players, not private
            public int beastWins;                    // The Minotaur: as the Minotaur, every runner caged and nobody escaped, 3+ real players, not private
            public int disguiseWins;                 // Prop Hunt: never found, 3+ real players, not private
            public int greatEscapes;                 // The Minotaur: escaped in a game where every runner escaped, 3+ real players, not private
            public int ariadnes;                     // The Minotaur: freed 3 runners in one game, 3+ real players, not private
            public int eagleEyes;                    // Prop Hunt: found 3 hiders in a game without a wrong guess, 3+ real players, not private
            public int trailWins;                    // Trails (Multiplayer Arcade): 1st place, 3+ real players, not private
            public long[] seeds = new long[0];       // seeds solved (for Déjà Vu), most recent last
            public int[] seedSolves = new int[0];    //   and how often each was solved
            public int mostSolvesOfOneSeed;
            public string founderSince = "";         // the day Steam confirmed your Founder item ("yyyy-MM-dd"; "" = not a Founder)
            public int lockedHardcoreChallengeExpert; // Locked Hardcore Challenge on Expert or Master
            public int minimalist;             // 5+ dimensions, no more jumps than dimensions
            public float bestMediumNormal = -1f; // fastest Medium Normal solve (seconds; -1 none)
            public float[] bestBySize = { -1f, -1f, -1f, -1f };
            public int racesFinished;          // online races you finished (verified)
            public int racesWon;               // 1st place in a public race
            public int racesWonVs3;            // 1st place in a public race against 3 or more other players (not bots)
            public long lastRaceKey;
            public string[] revealed = new string[0]; // secret titles discovered (ids)
            public string[] earnedIds = new string[0]; // titles earned (accolades), in the order they were noticed
            public int[] earnedDays = new int[0];      //   and the day each was first seen earned (days since 2026-01-01)
        }

        static FileData _data;
        static string _pathOverride;
        internal const string FileName = "lenticular_stats.dat";
        static string FilePath => _pathOverride ?? SaveAccount.PathOf(FileName);

        /// <summary>Forget what's loaded (the save account changed).</summary>
        internal static void Reload() => _data = null;

        static readonly MazeSizeOption[] Sizes = { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };

        // ---------------- Reading ----------------

        public static int Solved { get { Load(); return _data.solved; } }
        public static int SolvedOfSize(MazeSizeOption s) { Load(); int i = Array.IndexOf(Sizes, s); return i < 0 ? 0 : _data.bySize[i]; }
        public static int SolvedOfDifficulty(MazeDifficulty d) { Load(); return At(_data.byDifficulty, (int)d); }
        public static int SolvedWithDimensions(int dims) { Load(); return At(_data.byDimensions, dims); }
        public static int SolvedOfShape(MazeShape s) { Load(); return At(_data.byShape, (int)s); }
        public static int SolvedInMode(GameMode m) { Load(); return At(_data.byMode, (int)m); }
        public static int HugeMaster9 { get { Load(); return _data.hugeMaster9; } }
        public static int HugeMaster9Hardcore { get { Load(); return _data.hugeMaster9Hardcore; } }
        /// <summary>Solves at exactly this difficulty with 9 dimensions.</summary>
        public static int SolvedNineDimensional(MazeDifficulty d) { Load(); return At(_data.byDifficulty9, (int)d); }

        /// <summary>Is this one of the Hardcore modes (Hardcore, Locked Hardcore, Hardcore Challenge, Locked Hardcore Challenge)?</summary>
        public static bool IsHardcore(GameMode m) =>
            m == GameMode.Hardcore || m == GameMode.LockedHardcore || m == GameMode.HardcoreChallenge || m == GameMode.LockedHardcoreChallenge;
        public static int LockedHardcoreChallengeExpert { get { Load(); return _data.lockedHardcoreChallengeExpert; } }
        public static int Minimalist { get { Load(); return _data.minimalist; } }
        public static float BestMediumNormal { get { Load(); return _data.bestMediumNormal; } }
        public static float BestOfSize(MazeSizeOption s) { Load(); int i = Array.IndexOf(Sizes, s); return i < 0 ? -1f : _data.bestBySize[i]; }
        public static int RacesFinished { get { Load(); return _data.racesFinished; } }
        public static int RacesWon { get { Load(); return _data.racesWon; } }
        public static int RacesWonVs3 { get { Load(); return _data.racesWonVs3; } }

        public static bool IsChallenge(GameMode m) =>
            m == GameMode.Challenge || m == GameMode.LockedChallenge || m == GameMode.HardcoreChallenge || m == GameMode.LockedHardcoreChallenge;
        public static bool IsLocked(GameMode m) =>
            m == GameMode.Locked || m == GameMode.LockedChallenge || m == GameMode.LockedHardcore || m == GameMode.LockedHardcoreChallenge;

        /// <summary>Solves with 9 dimensions in every mode that has a rule set (e.g. all the Locked modes).</summary>
        public static int SolvedNineDimensionalInModes(Func<GameMode, bool> has)
        {
            Load();
            int n = 0;
            for (int i = 0; i < _data.byMode9.Length; i++) if (has((GameMode)i)) n += _data.byMode9[i];
            return n;
        }

        /// <summary>Huge, 9-dimension Locked Hardcore Challenge solves on Expert or Master.</summary>
        public static int Unbreakable { get { Load(); return _data.unbreakable; } }

        /// <summary>Normal, 9-dimension solves using no more shifts than the maze's minimum.</summary>
        public static int MinimalNormal9 { get { Load(); return _data.minimalNormal9; } }

        public static int Huge9 { get { Load(); return _data.bySize9[3]; } }
        public static long TotalShifts { get { Load(); return _data.totalShifts; } }
        public static float BestLargeNormal9 { get { Load(); return _data.bestLargeNormal9; } }
        public static int PerfectHugeExpert9 { get { Load(); return _data.perfectHugeExpert9; } }
        public static int MasterNoFall9 { get { Load(); return _data.masterNoFall9; } }
        public static int RecordsBeaten { get { Load(); return _data.recordsBeaten; } }
        public static int NightSolves { get { Load(); return _data.nightSolves; } }
        public static int PhotoFinishes { get { Load(); return _data.photoFinishes; } }
        public static int Falls { get { Load(); return _data.falls; } }
        public static int Houdini { get { Load(); return _data.houdini; } }
        public static int LastManStanding { get { Load(); return _data.lastManStanding; } }
        public static int CollapseWins { get { Load(); return _data.collapseWins; } }
        public static int KingWins { get { Load(); return _data.kingWins; } }
        public static int HeistWins { get { Load(); return _data.heistWins; } }
        public static int CoinWins { get { Load(); return _data.coinWins; } }
        public static int HordeWins { get { Load(); return _data.hordeWins; } }
        public static int PotatoWins { get { Load(); return _data.potatoWins; } }
        public static int CloseShaves { get { Load(); return _data.closeShaves; } }
        public static int IceWins { get { Load(); return _data.iceWins; } }
        public static int NeverStill { get { Load(); return _data.neverStill; } }
        public static int PartyWins { get { Load(); return _data.partyWins; } }
        public static int CleanSweeps { get { Load(); return _data.cleanSweeps; } }
        public static int TheseusWins { get { Load(); return _data.theseusWins; } }
        public static int BeastWins { get { Load(); return _data.beastWins; } }
        public static int DisguiseWins { get { Load(); return _data.disguiseWins; } }
        public static int EagleEyes { get { Load(); return _data.eagleEyes; } }
        public static int GreatEscapes { get { Load(); return _data.greatEscapes; } }
        public static int Ariadnes { get { Load(); return _data.ariadnes; } }
        public static int TrailWins { get { Load(); return _data.trailWins; } }

        /// <summary>Trails: first place (not shared) in a game that counts (3+ real players, not a private lobby).</summary>
        public static void RecordTrailsWin()
        {
            Load();
            _data.trailWins++;
            Save();
        }

        /// <summary>
        /// The Minotaur, at the end of a round: theseus = the first runner out; beast = as the Minotaur,
        /// everyone caged and nobody out; greatEscape = every runner out, you among them; rescues = runners
        /// you freed (any reveals Ariadne; 3 earns it). Only games that count earn (theseus, beast and
        /// greatEscape are already only true then).
        /// </summary>
        public static void RecordMinotaurRound(bool theseus, bool beast, bool greatEscape, int rescues, bool counts)
        {
            Load();
            bool changed = rescues > 0 && RevealInto("ariadne");
            if (theseus) { _data.theseusWins++; changed = true; }
            if (beast) { _data.beastWins++; changed = true; }
            if (greatEscape) { _data.greatEscapes++; changed = true; }
            if (counts && rescues >= 3) { _data.ariadnes++; changed = true; }
            if (changed) Save();
        }

        /// <summary>
        /// Prop Hunt, at the end of a round: hidden = never found; found2 = you found 2 or more (reveals
        /// Eagle Eye); eagle = 3 or more found without a wrong guess. (hidden and eagle only in games that count.)
        /// </summary>
        public static void RecordPropRound(bool hidden, bool found2, bool eagle)
        {
            Load();
            bool changed = found2 && RevealInto("eagleeye");
            if (hidden) { _data.disguiseWins++; changed = true; }
            if (eagle) { _data.eagleEyes++; changed = true; }
            if (changed) Save();
        }

        /// <summary>Hot Potato: you were the last one standing (3+ real players, not a private lobby).</summary>
        public static void RecordPotatoWin()
        {
            Load();
            _data.potatoWins++;
            Save();
        }

        /// <summary>
        /// Hot Potato: you passed the bomb with this much fuse left. Under 3 s reveals Close Shave;
        /// under 1 s earns it when the game counts (3+ real players, not a private lobby).
        /// </summary>
        public static void RecordBombPass(float fuseLeft, bool counts)
        {
            if (fuseLeft >= 3f) return;
            Load();
            bool changed = RevealInto("closeshave");
            if (fuseLeft < 1f && counts) { _data.closeShaves++; changed = true; }
            if (changed) Save();
        }

        /// <summary>
        /// Thin Ice, at the end of a round: calm = you lasted at least a minute without the MOVE!
        /// warning (reveals Never Still); won = last one standing in a game that counts.
        /// </summary>
        public static void RecordIceRound(bool won, bool calm)
        {
            Load();
            bool changed = calm && RevealInto("neverstill");
            if (won) { _data.iceWins++; if (calm) _data.neverStill++; changed = true; }
            if (changed) Save();
        }

        /// <summary>
        /// Party Night, after each round's scores are in: firsts = rounds you've won this party
        /// (3 reveals Clean Sweep); at the end, won = most points and sweep = all 5 rounds (both
        /// only in games that count: 3+ real players, not a private lobby).
        /// </summary>
        public static void RecordPartyRound(int firsts, bool won, bool sweep)
        {
            Load();
            bool changed = firsts >= 3 && RevealInto("cleansweep");
            if (won) { _data.partyWins++; changed = true; }
            if (sweep) { _data.cleanSweeps++; changed = true; }
            if (changed) Save();
        }

        /// <summary>Infected: the zombies (you among them) infected every survivor (3+ real players, not a private lobby).</summary>
        public static void RecordHordeWin()
        {
            Load();
            _data.hordeWins++;
            Save();
        }

        /// <summary>Coin Rush: you won (3+ real players, not a private lobby).</summary>
        public static void RecordCoinWin()
        {
            Load();
            _data.coinWins++;
            Save();
        }

        /// <summary>Key Heist: you escaped with the key (3+ real players, not a private lobby).</summary>
        public static void RecordHeistWin()
        {
            Load();
            _data.heistWins++;
            Save();
        }

        /// <summary>King of the Dimension: you won (3+ real players, not a private lobby).</summary>
        public static void RecordKingWin()
        {
            Load();
            _data.kingWins++;
            Save();
        }

        /// <summary>Collapse: you finished first (3+ real players, not a private lobby).</summary>
        public static void RecordCollapseWin()
        {
            Load();
            _data.collapseWins++;
            Save();
        }
        public static int MostSolvesOfOneSeed { get { Load(); return _data.mostSolvesOfOneSeed; } }

        /// <summary>Of the six original shapes (Geometer's), how many solved with 9 dimensions on Expert or Master (0-6).</summary>
        public static int ShapesExpert9 { get { Load(); return OriginalShapes(_data.byShapeExpert9); } }

        static int OriginalShapes(int[] byShape)
        {
            int n = 0;
            foreach (var s in MazeShapes.Original) if (At(byShape, (int)s) > 0) n++;
            return n;
        }

        /// <summary>Different maze skins solved in with 9 dimensions, not counting the default (None).</summary>
        public static int SkinsSolved9
        {
            get { Load(); int n = 0; for (int i = 1; i < _data.bySkin9.Length; i++) if (_data.bySkin9[i] > 0) n++; return n; }
        }

        /// <summary>Different maze skins you've solved a maze in (any dimensions), not counting the default (None).</summary>
        public static int SkinsSolved
        {
            get { Load(); int n = 0; for (int i = 1; i < _data.bySkin.Length; i++) if (_data.bySkin[i] > 0) n++; return n; }
        }

        /// <summary>Fastest Huge Normal 9-dimension solve (seconds; -1 if none yet).</summary>
        public static float BestHugeNormal9 { get { Load(); return _data.bestHugeNormal9; } }

        /// <summary>Of the six original shapes (Shapeshifter's), how many you've solved (0-6).</summary>
        public static int ShapesSolved { get { Load(); return OriginalShapes(_data.byShape); } }

        /// <summary>Has this secret title been discovered?</summary>
        public static bool IsRevealed(string id) { Load(); return Array.IndexOf(_data.revealed, id) >= 0; }

        /// <summary>Discover a secret title (it stays discovered). Saves at once.</summary>
        public static void Reveal(string id)
        {
            Load();
            if (RevealInto(id)) Save();
        }

        static bool RevealInto(string id)
        {
            if (Array.IndexOf(_data.revealed, id) >= 0) return false;
            Array.Resize(ref _data.revealed, _data.revealed.Length + 1);
            _data.revealed[_data.revealed.Length - 1] = id;
            return true;
        }

        // ---------------- Accolades (earned titles and when) ----------------

        /// <summary>The day this title was first seen earned (days since 2026-01-01), or -1.</summary>
        public static int EarnedDay(string id)
        {
            Load();
            int i = Array.IndexOf(_data.earnedIds, id);
            return i < 0 ? -1 : _data.earnedDays[i];
        }

        /// <summary>Every accolade recorded: (title id, day earned), in the order they were earned.</summary>
        public static (string id, int day)[] Accolades()
        {
            Load();
            var a = new (string, int)[_data.earnedIds.Length];
            for (int i = 0; i < a.Length; i++) a[i] = (_data.earnedIds[i], _data.earnedDays[i]);
            return a;
        }

        /// <summary>
        /// Note today as the earned day of any title that's now earned but not yet noted (called when
        /// the title screen opens and before accolades are shown). True if anything new was noted.
        /// </summary>
        public static bool NoteEarnedTitles(int today)
        {
            Load();
            bool any = false;
            foreach (var t in PlayerTitles.All)
                if (!t.reserved) any |= NoteEarned(t.id, today);              // (Founder included)
            foreach (var id in ChallengeProgress.RankTitles) any |= NoteEarned(id, today);   // monthly placings
            if (any) Save();
            return any;
        }

        static bool NoteEarned(string id, int today)
        {
            if (Array.IndexOf(_data.earnedIds, id) >= 0 || !PlayerTitles.Earned(id)) return false;
            Array.Resize(ref _data.earnedIds, _data.earnedIds.Length + 1);
            Array.Resize(ref _data.earnedDays, _data.earnedDays.Length + 1);
            _data.earnedIds[_data.earnedIds.Length - 1] = id;
            _data.earnedDays[_data.earnedDays.Length - 1] = today;
            return true;
        }

        /// <summary>Solves at this difficulty or harder.</summary>
        public static int SolvedAtLeast(MazeDifficulty d)
        {
            Load();
            int n = 0;
            for (int i = (int)d; i < _data.byDifficulty.Length; i++) n += _data.byDifficulty[i];
            return n;
        }

        /// <summary>Solves with this many dimensions or more.</summary>
        public static int SolvedWithAtLeast(int dims)
        {
            Load();
            int n = 0;
            for (int i = Mathf.Max(0, dims); i < _data.byDimensions.Length; i++) n += _data.byDimensions[i];
            return n;
        }

        static int At(int[] a, int i) => i >= 0 && i < a.Length ? a[i] : 0;

        // ---------------- Recording ----------------

        /// <summary>
        /// A verified solve of the maze with this seed code, in this mode: its score (time plus the penalty for extra shifts), how many shifts
        /// (jumps) it took and the fewest the maze needs (-1 if unknown).
        /// </summary>
        /// <param name="rememberSeed">False for Daily and Monthly challenges: their seed is never saved (it doesn't count for Déjà Vu).</param>
        public static void RecordSolve(long seedCode, GameMode mode, float time, int jumps, int minJumps = -1, int skin = -1, int falls = 0, bool rememberSeed = true)
        {
            if (!SeedCode.TryDecode(seedCode, out var size, out var diff, out int dims, out var shape, out _)) return;
            Load();
            _data.solved++;
            int si = Array.IndexOf(Sizes, size);
            if (si >= 0)
            {
                _data.bySize[si]++;
                if (_data.bestBySize[si] < 0f || time < _data.bestBySize[si]) _data.bestBySize[si] = time;
            }
            Bump(_data.byDifficulty, (int)diff);
            Bump(_data.byDimensions, dims);
            Bump(_data.byShape, (int)shape);
            Bump(_data.byMode, (int)mode);
            if (skin >= 0) Bump(_data.bySkin, skin);
            if (dims >= 9)
            {
                Bump(_data.byDifficulty9, (int)diff);
                Bump(_data.byMode9, (int)mode);
                if (size == MazeSizeOption.Huge && mode == GameMode.LockedHardcoreChallenge && diff >= MazeDifficulty.Expert) _data.unbreakable++;
                if (diff == MazeDifficulty.Normal && minJumps >= 0 && jumps <= minJumps) _data.minimalNormal9++;
                if (size == MazeSizeOption.Huge && diff == MazeDifficulty.Normal && (_data.bestHugeNormal9 < 0f || time < _data.bestHugeNormal9))
                    _data.bestHugeNormal9 = time;
                if (size == MazeSizeOption.Large && diff == MazeDifficulty.Normal && (_data.bestLargeNormal9 < 0f || time < _data.bestLargeNormal9))
                    _data.bestLargeNormal9 = time;
                if (si >= 0) _data.bySize9[si]++;
                if (size == MazeSizeOption.Huge && diff == MazeDifficulty.Expert && minJumps >= 0 && jumps <= minJumps) _data.perfectHugeExpert9++;
                if (diff == MazeDifficulty.Master && falls == 0) _data.masterNoFall9++;
                if (diff >= MazeDifficulty.Expert) Bump(_data.byShapeExpert9, (int)shape);
                if (skin >= 0) Bump(_data.bySkin9, skin);
            }
            if (size == MazeSizeOption.Huge && diff == MazeDifficulty.Master && dims >= 9)
            {
                _data.hugeMaster9++;
                if (IsHardcore(mode)) _data.hugeMaster9Hardcore++;
            }
            if (mode == GameMode.LockedHardcoreChallenge && diff >= MazeDifficulty.Expert) _data.lockedHardcoreChallengeExpert++;
            if (dims >= 5 && jumps <= dims) _data.minimalist++;
            _data.totalShifts += Mathf.Max(0, jumps);

            // Night Owl: solves between midnight and 4 a.m. on your clock.
            if (DateTime.Now.Hour < 4) { _data.nightSolves++; RevealInto("nightowl"); }

            // Déjà Vu: how often each seed has been solved.
            int s = rememberSeed ? Array.IndexOf(_data.seeds, seedCode) : -2;
            if (s == -1)
            {
                // Keep the 2,000 most recent seeds (enough for any real repeat; the file stays small).
                if (_data.seeds.Length >= 2000)
                {
                    Array.Copy(_data.seeds, 1, _data.seeds, 0, _data.seeds.Length - 1);
                    Array.Copy(_data.seedSolves, 1, _data.seedSolves, 0, _data.seedSolves.Length - 1);
                    s = _data.seeds.Length - 1;
                }
                else
                {
                    Array.Resize(ref _data.seeds, _data.seeds.Length + 1);
                    Array.Resize(ref _data.seedSolves, _data.seedSolves.Length + 1);
                    s = _data.seeds.Length - 1;
                }
                _data.seeds[s] = seedCode;
                _data.seedSolves[s] = 0;
            }
            if (s >= 0)
            {
                _data.seedSolves[s]++;
                _data.mostSolvesOfOneSeed = Mathf.Max(_data.mostSolvesOfOneSeed, _data.seedSolves[s]);
                if (_data.seedSolves[s] >= 2) RevealInto("dejavu");
            }

            // Secret titles discovered by their first step.
            if (shape == MazeShape.Heart) RevealInto("sweetheart");
            if (size == MazeSizeOption.Medium && diff == MazeDifficulty.Normal && (_data.bestMediumNormal < 0f || time < _data.bestMediumNormal))
                _data.bestMediumNormal = time;
            Save();
        }

        /// <summary>
        /// An online race you finished (verified), once per race (raceKey identifies it). place 1 =
        /// you won; humans = the other real players in it (bots don't count); publicRace = not a private lobby.
        /// </summary>
        public static void RecordRace(long raceKey, int place, int humans, bool publicRace)
        {
            Load();
            if (raceKey != 0 && raceKey == _data.lastRaceKey) return;
            _data.lastRaceKey = raceKey;
            _data.racesFinished++;
            if (place == 1 && publicRace)
            {
                _data.racesWon++;
                if (humans >= 3) _data.racesWonVs3++;
            }
            Save();
        }

        /// <summary>The day Steam first confirmed your Founder item ("" if it hasn't).</summary>
        public static string FounderSince { get { Load(); return _data.founderSince ?? ""; } }

        /// <summary>Steam confirmed your Founder item: remember the day (the first time only).</summary>
        public static void RecordFounder()
        {
            Load();
            if (!string.IsNullOrEmpty(_data.founderSince)) return;
            _data.founderSince = DateTime.Now.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            Save();
        }

        /// <summary>You beat one of your own personal bests (not a first time on a seed).</summary>
        public static void RecordBeaten()
        {
            Load();
            _data.recordsBeaten++;
            Save();
        }

        /// <summary>You fell through a hole (in play; holes are only on Master).</summary>
        public static void RecordFall()
        {
            Load();
            _data.falls++;
            RevealInto("butterfingers");
            Save();
        }

        /// <summary>
        /// Houdini: in a Master Locked run with the key already taken, a dimension shift (standing
        /// still) put you straight onto a hole, so you dropped the moment you shifted.
        /// </summary>
        public static void RecordHoudini()
        {
            Load();
            _data.houdini++;
            RevealInto("houdini");
            Save();
        }

        /// <summary>Infected: you survived to the end of a round (reveals Last Man Standing; sole = the only survivor).</summary>
        public static void RecordInfectedSurvival(bool sole)
        {
            Load();
            bool changed = RevealInto("lastmanstanding");
            if (sole) { _data.lastManStanding++; changed = true; }
            if (changed) Save();
        }

        /// <summary>A ranked race you won (once per race), by this many seconds of score over 2nd place.</summary>
        public static void RecordRankedWin(float margin)
        {
            Load();
            if (margin < 1f) RevealInto("photofinish");
            if (margin < 0.1f) _data.photoFinishes++;
            Save();
        }

        static void Bump(int[] a, int i) { if (i >= 0 && i < a.Length) a[i]++; }

        // ---------------- File ----------------

        static void Load()
        {
            if (_data != null) return;
            _data = Read();
            Fix(_data);
        }

        /// <summary>Arrays the right length (an older or partly read file).</summary>
        static void Fix(FileData f)
        {
            int[] Len(int[] a, int n) { if (a != null && a.Length == n) return a; var b = new int[n]; if (a != null) Array.Copy(a, b, Mathf.Min(n, a.Length)); return b; }
            f.bySize = Len(f.bySize, 4);
            f.byDifficulty = Len(f.byDifficulty, 5);
            f.byDifficulty9 = Len(f.byDifficulty9, 5);
            f.byMode9 = Len(f.byMode9, 8);
            f.bySize9 = Len(f.bySize9, 4);
            f.byShapeExpert9 = Len(f.byShapeExpert9, 16);
            f.bySkin9 = Len(f.bySkin9, 32);
            f.bySkin = Len(f.bySkin, 32);
            for (int i = 0; i < 32; i++) f.bySkin[i] = Mathf.Max(f.bySkin[i], f.bySkin9[i]); // (an older file: skins solved with 9 dimensions count)
            if (f.seeds == null || f.seedSolves == null || f.seeds.Length != f.seedSolves.Length) { f.seeds = new long[0]; f.seedSolves = new int[0]; }
            f.byDimensions = Len(f.byDimensions, MazeWorld.MaxDimensions + 1);
            f.byShape = Len(f.byShape, 16);
            f.byMode = Len(f.byMode, 8);
            if (f.revealed == null) f.revealed = new string[0];
            if (f.earnedIds == null || f.earnedDays == null || f.earnedIds.Length != f.earnedDays.Length) { f.earnedIds = new string[0]; f.earnedDays = new int[0]; }
            if (f.bestBySize == null || f.bestBySize.Length != 4) f.bestBySize = new[] { -1f, -1f, -1f, -1f };
        }

        static FileData Read()
        {
            if (!File.Exists(FilePath)) return new FileData();
            try
            {
                var lines = File.ReadAllLines(FilePath);
                if (lines.Length >= 2 && RecordBook.Sign(lines[0]) == lines[1].Trim())
                {
                    var data = JsonUtility.FromJson<FileData>(Encoding.UTF8.GetString(Convert.FromBase64String(lines[0])));
                    if (data != null) return data;
                }
            }
            catch (Exception) { }
            // Edited or copied from another PC: set it aside and start fresh.
            try { File.Copy(FilePath, FilePath + ".tampered", true); File.Delete(FilePath); } catch (Exception) { }
            return new FileData();
        }

        static void Save()
        {
            try
            {
                var body = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(_data)));
                var temp = FilePath + ".tmp";
                File.WriteAllLines(temp, new[] { body, RecordBook.Sign(body) });
                if (File.Exists(FilePath)) File.Delete(FilePath);
                File.Move(temp, FilePath);
            }
            catch (Exception e) { Debug.LogWarning($"[Lenticular] Couldn't save stats: {e.Message}"); }
            SteamAchievements.MarkDirty();
        }

        /// <summary>Tests: use another file (null = the real one) and forget what's loaded.</summary>
        internal static void UseFileForTests(string path) { _pathOverride = path; _data = null; }
    }
}
