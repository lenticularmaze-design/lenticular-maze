using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Lenticular
{
    /// <summary>A rank tier. Bronze to Diamond have divisions III, II, I (I is the highest); Prism has none.</summary>
    public enum RankTier { Bronze, Silver, Gold, Platinum, Diamond, Prism }

    /// <summary>
    /// Ranked rating: multiplayer Elo. Each ranked race counts as one-on-one results against every
    /// other racer (finishing ahead of someone is a win against them). Everyone starts at 1000; the
    /// first 10 ranked races move the rating twice as fast (placement). There is a floor (100) but no
    /// cap: gains shrink as you pull ahead of the players you meet, so ratings level off by themselves.
    ///
    /// Each difficulty (Easy .. Master) has its own rating, race count and best, tracked separately:
    /// ranked matchmaking only pairs players at one difficulty, so a race moves only that rating.
    ///
    /// Saved in a signed file on this PC (an edited file is set aside and the rating starts fresh),
    /// along with podium finishes; both are uploaded to the global Steam leaderboards (GlobalBoards).
    /// </summary>
    public static class RankedRating
    {
        public const int Start = 1000;
        public const int Floor = 100;
        public const float K = 32f;
        public const float PlacementK = 64f;
        public const int PlacementGames = 10;

        /// <summary>Lowest rating of each division, bottom to top (Bronze III .. Diamond I), then Prism.</summary>
        static readonly int[] DivisionStarts =
        {
            Floor, 800, 900,        // Bronze III, II, I
            1000, 1100, 1200,       // Silver III, II, I (everyone starts in Silver III)
            1300, 1400, 1500,       // Gold
            1600, 1700, 1800,       // Platinum
            1900, 2000, 2100,       // Diamond
            2200,                   // Prism (no divisions, no top)
        };

        /// <summary>Every rank from the bottom up: Bronze III, Bronze II, ... Diamond I, Prism.</summary>
        public static int RankCount => DivisionStarts.Length;

        /// <summary>The tier and division (3, 2, 1; 0 for Prism) of rank index r (0 = Bronze III).</summary>
        public static (RankTier tier, int division) RankAt(int r)
        {
            r = Mathf.Clamp(r, 0, RankCount - 1);
            if (r == RankCount - 1) return (RankTier.Prism, 0);
            return ((RankTier)(r / 3), 3 - r % 3);
        }

        /// <summary>The rank index (0 = Bronze III) for a rating.</summary>
        public static int RankIndex(float rating)
        {
            int r = 0;
            for (int i = 0; i < DivisionStarts.Length; i++) if (rating >= DivisionStarts[i]) r = i;
            return r;
        }

        /// <summary>Rating range of rank index r: (low, high); high is -1 for Prism (open-ended).</summary>
        public static (int low, int high) RangeOf(int r) =>
            (r == 0 ? 0 : DivisionStarts[r], r + 1 < DivisionStarts.Length ? DivisionStarts[r + 1] - 1 : -1);

        /// <summary>A rank's name, in English ("Silver III", "Prism"; also names its emblem's texture): translated where it's drawn, with Loc.T.</summary>
        public static string Name(RankTier tier, int division) =>
            tier == RankTier.Prism ? Loc.Mark("Prism") : $"{tier} {Roman(division)}";

        public static string NameOf(float rating) { var (t, d) = RankAt(RankIndex(rating)); return Name(t, d); }

        /// <summary>Every rank's name as <see cref="Name"/> gives it, so they reach the translation table.</summary>
        internal static readonly string[] RankNamesForTable =
        {
            Loc.Mark("Bronze III"), Loc.Mark("Bronze II"), Loc.Mark("Bronze I"),
            Loc.Mark("Silver III"), Loc.Mark("Silver II"), Loc.Mark("Silver I"),
            Loc.Mark("Gold III"), Loc.Mark("Gold II"), Loc.Mark("Gold I"),
            Loc.Mark("Platinum III"), Loc.Mark("Platinum II"), Loc.Mark("Platinum I"),
            Loc.Mark("Diamond III"), Loc.Mark("Diamond II"), Loc.Mark("Diamond I"),
            Loc.Mark("Prism"),
        };

        static string Roman(int d) => d == 1 ? "I" : d == 2 ? "II" : "III";

        // ---------------- The maths ----------------

        /// <summary>Chance that a player rated a beats one rated b.</summary>
        public static float Expected(float a, float b) => 1f / (1f + Mathf.Pow(10f, (b - a) / 400f));

        /// <summary>One racer's result: their rating before, ranked games played, and finishing place (1 = first; equal places tie).</summary>
        public struct Entry
        {
            public float rating;
            public int games;
            public int place;
        }

        /// <summary>
        /// New ratings for everyone in a race. Each pair counts as a one-on-one result (ahead = win,
        /// same place = draw), worth K / (racers - 1) so a big race isn't worth more than a small one.
        /// </summary>
        public static float[] Update(IList<Entry> racers)
        {
            int n = racers.Count;
            var result = new float[n];
            for (int i = 0; i < n; i++)
            {
                result[i] = racers[i].rating;
                if (n < 2) continue;
                float k = (racers[i].games < PlacementGames ? PlacementK : K) / (n - 1);
                float change = 0f;
                for (int j = 0; j < n; j++)
                {
                    if (j == i) continue;
                    float score = racers[i].place < racers[j].place ? 1f : racers[i].place == racers[j].place ? 0.5f : 0f;
                    change += k * (score - Expected(racers[i].rating, racers[j].rating));
                }
                result[i] = Mathf.Max(Floor, racers[i].rating + change);
            }
            return result;
        }

        // ---------------- This player's saved rating ----------------

        [Serializable]
        class FileData
        {
            public int version = 3;
            // Version 1 kept one rating for every difficulty (moved to Normal when loaded).
            public float rating = Start;
            public int games;
            public float peak = Start;
            // Version 2: a separate rating, race count and best for each difficulty (Easy .. Master).
            public float[] ratings;
            public int[] gamesBy;
            public float[] peaks;
            public long lastRound; // the last ranked race applied (lobby id ^ round), so one race is never counted twice
            // Podium finishes in ranked races.
            public int rankedFirsts, rankedSeconds, rankedThirds;
            public long lastPodiumRound;
            // (Old saves also have unranked podium counts; that board was removed and they're ignored.)
            // Version 3: every ranked match played (ranked races and ranked Party Nights), shown on Ranked Podiums.
            public int rankedMatches;
            public long lastPartyMatch;   // the last ranked Party Night counted (so one is never counted twice)
            // A ranked race in progress, saved at GO as a last-place result. The real result replaces
            // it; if the game closes or crashes first, it's applied the next time the file is loaded.
            public long pendingRound;
            public int pendingDifficulty;
            public float pendingRating;
        }

        static FileData _data;
        static string _pathOverride;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => _data = null;

        internal const string FileName = "lenticular_rank.dat";
        static string FilePath => _pathOverride ?? SaveAccount.PathOf(FileName);

        /// <summary>Forget what's loaded (the save account changed).</summary>
        internal static void Reload() => _data = null;

        /// <summary>For tests: use another file (null = the real one).</summary>
        public static void UseFile(string path) { _pathOverride = path; _data = null; }

        /// <summary>Number of difficulties, each with its own rating (Easy .. Master).</summary>
        public const int Difficulties = 5;
        static int D(MazeDifficulty d) => Mathf.Clamp((int)d, 0, Difficulties - 1);

        /// <summary>Your rating at this difficulty (each difficulty is rated separately).</summary>
        public static float Rating(MazeDifficulty d) { Load(); return _data.ratings[D(d)]; }
        /// <summary>Ranked races played at this difficulty.</summary>
        public static int Games(MazeDifficulty d) { Load(); return _data.gamesBy[D(d)]; }
        /// <summary>Your best rating at this difficulty.</summary>
        public static float Peak(MazeDifficulty d) { Load(); return _data.peaks[D(d)]; }
        public static bool InPlacement(MazeDifficulty d) => Games(d) < PlacementGames;

        /// <summary>Ranked races at every difficulty together.</summary>
        public static int TotalRankedGames
        {
            get { Load(); int n = 0; foreach (int g in _data.gamesBy) n += g; return n; }
        }

        /// <summary>Every ranked match played: ranked races and ranked Party Nights (shown on Ranked Podiums).</summary>
        public static int RankedMatches { get { Load(); return Mathf.Max(_data.rankedMatches, TotalRankedGames); } }

        /// <summary>
        /// A ranked Party Night is over: it counts as one ranked match, and your place on its final
        /// scoreboard as one podium (same rules as a race: never last place). Once per party
        /// (partyKey identifies it). True if it was counted.
        /// </summary>
        public static bool RecordPartyMatch(int place, int players, long partyKey)
        {
            Load();
            if (partyKey != 0 && partyKey == _data.lastPartyMatch) return false;
            _data.lastPartyMatch = partyKey;
            _data.rankedMatches++;
            Save();
            RecordPodium(place, players, partyKey);
            return true;
        }

        // ---------------- Podiums ----------------

        /// <summary>Your podium finishes (1sts, 2nds, 3rds) in ranked races.</summary>
        public static (int firsts, int seconds, int thirds) Podiums()
        {
            Load();
            return (_data.rankedFirsts, _data.rankedSeconds, _data.rankedThirds);
        }

        /// <summary>Podium points: 1st = 3, 2nd = 2, 3rd = 1.</summary>
        public static int PodiumPoints(int firsts, int seconds, int thirds) => firsts * 3 + seconds * 2 + thirds;
        public static int PodiumPoints() { var (f, s, t) = Podiums(); return PodiumPoints(f, s, t); }

        /// <summary>
        /// A podium place counts only if it isn't last: in a 2-player race only 1st, in a 3-player
        /// race 1st and 2nd, with 4 or more 1st to 3rd.
        /// </summary>
        public static bool CountsAsPodium(int place, int racers) => place >= 1 && place <= 3 && place < racers;

        /// <summary>Save a ranked podium finish (once per race: raceKey identifies it). True if it counted.</summary>
        public static bool RecordPodium(int place, int racers, long raceKey)
        {
            Load();
            if (!CountsAsPodium(place, racers)) return false;
            if (raceKey != 0 && raceKey == _data.lastPodiumRound) return false;
            _data.lastPodiumRound = raceKey;
            if (place == 1) _data.rankedFirsts++;
            else if (place == 2) _data.rankedSeconds++;
            else _data.rankedThirds++;
            Save();
            return true;
        }

        /// <summary>Save this player's new rating at a difficulty after a ranked race (once per race: raceKey identifies it).</summary>
        public static bool Apply(MazeDifficulty d, float newRating, long raceKey)
        {
            Load();
            if (raceKey != 0 && raceKey == _data.lastRound) return false;
            _data.lastRound = raceKey;
            int i = D(d);
            _data.ratings[i] = Mathf.Max(Floor, newRating);
            _data.gamesBy[i]++;
            _data.rankedMatches++;
            _data.peaks[i] = Mathf.Max(_data.peaks[i], _data.ratings[i]);
            if (_data.pendingRound == raceKey) _data.pendingRound = 0;
            Save();
            return true;
        }

        /// <summary>
        /// At GO of a ranked race: save a last-place result for it. Leaving the game (crash, quit,
        /// unplugging) before the race is scored still costs the rating, the next time the game starts.
        /// </summary>
        public static void SetPending(MazeDifficulty d, float lossRating, long raceKey)
        {
            Load();
            ApplyPending(); // an earlier one that was never resolved
            _data.pendingRound = raceKey;
            _data.pendingDifficulty = D(d);
            _data.pendingRating = lossRating;
            Save();
        }

        /// <summary>Count a pending race that was never scored as the loss saved for it.</summary>
        static void ApplyPending()
        {
            if (_data.pendingRound == 0) return;
            long key = _data.pendingRound;
            _data.pendingRound = 0;
            if (key != _data.lastRound)
            {
                _data.lastRound = key;
                int i = Mathf.Clamp(_data.pendingDifficulty, 0, Difficulties - 1);
                _data.ratings[i] = Mathf.Max(Floor, _data.pendingRating);
                _data.gamesBy[i]++;
                _data.rankedMatches++;
            }
            Save();
        }

        static void Load()
        {
            if (_data != null) return;
            _data = Read();
            Upgrade(_data);
            ApplyPending(); // a ranked race the game closed during counts as last place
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

        /// <summary>
        /// Make sure there's a rating for every difficulty. A version 1 file (one rating for all
        /// difficulties) has that rating moved to Normal; the other difficulties start fresh.
        /// </summary>
        static void Upgrade(FileData f)
        {
            bool old = f.version < 2;
            if (f.ratings == null || f.ratings.Length != Difficulties)
            {
                f.ratings = new float[Difficulties];
                for (int i = 0; i < Difficulties; i++) f.ratings[i] = Start;
            }
            if (f.peaks == null || f.peaks.Length != Difficulties)
            {
                f.peaks = new float[Difficulties];
                for (int i = 0; i < Difficulties; i++) f.peaks[i] = Start;
            }
            if (f.gamesBy == null || f.gamesBy.Length != Difficulties) f.gamesBy = new int[Difficulties];
            if (old)
            {
                int n = D(MazeDifficulty.Normal);
                if (f.games > 0)
                {
                    f.ratings[n] = f.rating;
                    f.gamesBy[n] = f.games;
                    f.peaks[n] = Mathf.Max(f.peak, f.rating);
                }
                f.version = 2;
                if (File.Exists(FilePath)) Save();
            }
            if (f.version < 3)
            {
                // Version 3 counts ranked matches; until now every one was a rated race.
                int races = 0;
                foreach (int g in f.gamesBy) races += g;
                f.rankedMatches = Mathf.Max(f.rankedMatches, races);
                f.version = 3;
                if (File.Exists(FilePath)) { _data = f; Save(); }
            }
        }

        static void Save()
        {
            var body = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonUtility.ToJson(_data)));
            var temp = FilePath + ".tmp";
            File.WriteAllLines(temp, new[] { body, RecordBook.Sign(body) });
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(temp, FilePath);
            SteamAchievements.MarkDirty();
        }
    }
}
