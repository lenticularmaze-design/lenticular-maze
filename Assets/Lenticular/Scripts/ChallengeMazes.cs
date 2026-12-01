#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Globalization;
using System.Text;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    public enum ChallengeKind { Daily, Monthly }

    /// <summary>
    /// One Daily or Monthly challenge maze: its settings and its (secret) maze number. Everyone
    /// gets the same maze for the same day / month and week, worked out from the date and a key
    /// built into the game, so no server is needed. The seed is never shown or saved anywhere.
    /// </summary>
    public class ChallengeMaze
    {
        public ChallengeKind kind;
        public int period;       // Daily: the day number. Monthly: the month number (year * 12 + month - 1).
        public int week;         // Monthly: 0-3 (the maze for each week). Daily: 0.
        public MazeSizeOption size;
        public MazeDifficulty difficulty;
        public int dimensions;
        public MazeShape shape;
        public GameMode mode;
        internal int number;     // the maze number (secret: never shown, logged or saved)

        /// <summary>"Medium · Hard · 5 dimensions · Ring · Locked Challenge", in the language in use.</summary>
        public string Describe() => Loc.F($"{Loc.T(size.ToString())}  ·  {Loc.T(difficulty.ToString())}  ·  {dimensions} dimensions  ·  {Loc.T(shape.ToString())}  ·  {Loc.T(GameModes.Label(mode))}");

        /// <summary>Daily and Monthly score: the time plus the SOLO penalty for each shift over the fewest (like every solo run).</summary>
        public float Score(float time, int shifts, int minShifts) => MatchSettings.SoloScore(time, shifts, minShifts, difficulty);
    }

    /// <summary>The challenge calendar: today's daily maze, this month's four weekly mazes, and the time (UTC).</summary>
    public static class ChallengeMazes
    {
        public const int MonthlyWeeks = 4, MonthlyTries = 3;

        /// <summary>
        /// The time now (UTC). Steam's clock when Steam is running, so changing the PC's clock doesn't
        /// move the calendar; otherwise the PC's clock.
        /// </summary>
        public static DateTime UtcNow
        {
            get
            {
#if !DISABLESTEAMWORKS
                if (SteamService.Ready)
                {
                    try { return DateTimeOffset.FromUnixTimeSeconds(SteamUtils.GetServerRealTime()).UtcDateTime; }
                    catch (Exception) { }
                }
#endif
                return DateTime.UtcNow;
            }
        }

        static readonly DateTime Epoch = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

        public static int DayNumber(DateTime utc) => (int)(utc.Date - Epoch).TotalDays;
        public static int Today => DayNumber(UtcNow);
        public static DateTime DayStart(int day) => Epoch.AddDays(day);

        public static int MonthNumber(DateTime utc) => utc.Year * 12 + utc.Month - 1;
        public static int ThisMonth => MonthNumber(UtcNow);
        public static DateTime MonthStart(int month) => new DateTime(month / 12, month % 12 + 1, 1, 0, 0, 0, DateTimeKind.Utc);
        /// <summary>1-12.</summary>
        public static int CalendarMonth(int month) => month % 12 + 1;

        // ---------------- Dates in words ----------------
        //
        // Months and weekdays are written out from these lists (not by the computer's calendar), so a
        // date reads in the game's language. Each text is English here, the translation table's key,
        // and is translated where the date is made. {0} is the day of the month (or, in the first
        // list, the year) and {1} the year: a translation puts them where its language has them.

        static readonly string[] MonthYearText =
        {
            Loc.Mark("January {0}"), Loc.Mark("February {0}"), Loc.Mark("March {0}"), Loc.Mark("April {0}"),
            Loc.Mark("May {0}"), Loc.Mark("June {0}"), Loc.Mark("July {0}"), Loc.Mark("August {0}"),
            Loc.Mark("September {0}"), Loc.Mark("October {0}"), Loc.Mark("November {0}"), Loc.Mark("December {0}"),
        };
        static readonly string[] DayMonthText =
        {
            Loc.Mark("{0} January"), Loc.Mark("{0} February"), Loc.Mark("{0} March"), Loc.Mark("{0} April"),
            Loc.Mark("{0} May"), Loc.Mark("{0} June"), Loc.Mark("{0} July"), Loc.Mark("{0} August"),
            Loc.Mark("{0} September"), Loc.Mark("{0} October"), Loc.Mark("{0} November"), Loc.Mark("{0} December"),
        };
        static readonly string[] DayMonthYearText =
        {
            Loc.Mark("{0} January {1}"), Loc.Mark("{0} February {1}"), Loc.Mark("{0} March {1}"), Loc.Mark("{0} April {1}"),
            Loc.Mark("{0} May {1}"), Loc.Mark("{0} June {1}"), Loc.Mark("{0} July {1}"), Loc.Mark("{0} August {1}"),
            Loc.Mark("{0} September {1}"), Loc.Mark("{0} October {1}"), Loc.Mark("{0} November {1}"), Loc.Mark("{0} December {1}"),
        };
        // (The short months, then the day. "May" is spelled as in the first list, where {0} is the year: the note after ## keeps its row apart.)
        static readonly string[] ShortMonthDayText =
        {
            Loc.Mark("Jan {0}"), Loc.Mark("Feb {0}"), Loc.Mark("Mar {0}"), Loc.Mark("Apr {0}"),
            Loc.Mark("May {0}##the short month, then the day"), Loc.Mark("Jun {0}"), Loc.Mark("Jul {0}"), Loc.Mark("Aug {0}"),
            Loc.Mark("Sep {0}"), Loc.Mark("Oct {0}"), Loc.Mark("Nov {0}"), Loc.Mark("Dec {0}"),
        };
        static readonly string[] WeekdayText =
        {
            Loc.Mark("Sunday"), Loc.Mark("Monday"), Loc.Mark("Tuesday"), Loc.Mark("Wednesday"), Loc.Mark("Thursday"), Loc.Mark("Friday"), Loc.Mark("Saturday"),
        };

        /// <summary>One of the texts above, translated, with its numbers put in. (A translation with a number's place mistyped: the English.)</summary>
        static string Dated(string english, params object[] numbers)
        {
            try { return string.Format(CultureInfo.InvariantCulture, Loc.T(english), numbers); }
            catch (FormatException) { return string.Format(CultureInfo.InvariantCulture, Loc.Plain(english), numbers); }
        }

        /// <summary>"November 2026", in the language in use.</summary>
        public static string MonthName(int month) => Dated(MonthYearText[month % 12], month / 12);
        /// <summary>"23 November", in the language in use.</summary>
        public static string DayAndMonth(DateTime date) => Dated(DayMonthText[date.Month - 1], date.Day);
        /// <summary>"12 November 2026", in the language in use.</summary>
        public static string FullDate(DateTime date) => Dated(DayMonthYearText[date.Month - 1], date.Day, date.Year);
        /// <summary>"Nov 8", in the language in use.</summary>
        public static string ShortDate(DateTime date) => Dated(ShortMonthDayText[date.Month - 1], date.Day);
        /// <summary>"Monday", in the language in use.</summary>
        public static string Weekday(DateTime date) => Loc.T(WeekdayText[(int)date.DayOfWeek]);

        /// <summary>The day a monthly week's maze opens (the 1st, 8th, 15th and 22nd). It stays open to the month's end.</summary>
        public static DateTime WeekOpens(int month, int week) => MonthStart(month).AddDays(7 * week);
        public static bool WeekOpen(int month, int week) => UtcNow >= WeekOpens(month, week);

        public static ChallengeMaze Daily(int day)
        {
            var r = new Roll("D", day, 0);
            var shapes = MazeShapes.Original;   // (the first six only: newer shapes would change every challenge maze already rolled)
            var sizes = new[] { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };
            // Anything goes: any size, difficulty, shape and Challenge mode, 3 to 9 dimensions.
            return new ChallengeMaze
            {
                kind = ChallengeKind.Daily, period = day,
                size = sizes[r.Next(sizes.Length)],
                difficulty = (MazeDifficulty)r.Next(5),
                dimensions = 3 + r.Next(7),
                shape = shapes[r.Next(shapes.Length)],
                mode = ChallengeModes[r.Next(ChallengeModes.Length)],
                number = r.Number(),
            };
        }

        /// <summary>The first month rolled with the 2026-11-26 weekly rules (December 2026); earlier months keep the mazes they had.</summary>
        public const int WeekRulesFrom = 2026 * 12 + 11;

        /// <summary>
        /// A month's maze for one week (user's rules, from December 2026):
        /// week 1: Small or Medium, Easy or Normal, 3-6 dimensions, Normal mode;
        /// week 2: Medium or Large, Easy or Normal, 3-6 dimensions, Normal or Locked;
        /// week 3: Medium, Normal, 6-9 dimensions, Locked Challenge or Hardcore Challenge;
        /// week 4: any size, difficulty and mode, always 9 dimensions, but never Master with a Hardcore mode.
        /// Every week: one of the six original shapes. (The seed is secret whatever the mode.)
        /// </summary>
        public static ChallengeMaze Monthly(int month, int week)
        {
            if (month < WeekRulesFrom) return MonthlyBefore(month, week);
            var r = new Roll("M", month, week);
            var shapes = MazeShapes.Original;   // (see Daily)
            var m = new ChallengeMaze { kind = ChallengeKind.Monthly, period = month, week = week, shape = shapes[r.Next(shapes.Length)] };
            switch (week)
            {
                case 0:
                    m.size = r.Next(2) == 0 ? MazeSizeOption.Small : MazeSizeOption.Medium;
                    m.difficulty = r.Next(2) == 0 ? MazeDifficulty.Easy : MazeDifficulty.Normal;
                    m.dimensions = 3 + r.Next(4);
                    m.mode = GameMode.Normal;
                    break;
                case 1:
                    m.size = r.Next(2) == 0 ? MazeSizeOption.Medium : MazeSizeOption.Large;
                    m.difficulty = r.Next(2) == 0 ? MazeDifficulty.Easy : MazeDifficulty.Normal;
                    m.dimensions = 3 + r.Next(4);
                    m.mode = r.Next(2) == 0 ? GameMode.Normal : GameMode.Locked;
                    break;
                case 2:
                    m.size = MazeSizeOption.Medium;
                    m.difficulty = MazeDifficulty.Normal;
                    m.dimensions = 6 + r.Next(4);
                    m.mode = r.Next(2) == 0 ? GameMode.LockedChallenge : GameMode.HardcoreChallenge;
                    break;
                default:
                    var sizes = new[] { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };
                    m.size = sizes[r.Next(sizes.Length)];
                    m.difficulty = (MazeDifficulty)r.Next(5);
                    m.dimensions = 9;
                    m.mode = AnyMode[r.Next(AnyMode.Length)];
                    // Never Master with Hardcore rules (user's rule, 2026-11-26): a Master maze gets one of the other four modes.
                    if (m.difficulty == MazeDifficulty.Master && GameModes.HasHardcoreRules(m.mode)) m.mode = NotHardcore[r.Next(NotHardcore.Length)];
                    break;
            }
            m.number = r.Number();
            return m;
        }

        /// <summary>
        /// The weekly rules up to November 2026 (kept so those months' mazes and boards stay as they were):
        /// Medium, then Medium or Large, then Large, with more dimensions and harder difficulties; Hardcore modes from week 2.
        /// </summary>
        static ChallengeMaze MonthlyBefore(int month, int week)
        {
            var r = new Roll("M", month, week);
            var shapes = MazeShapes.Original;   // (see Daily)
            var m = new ChallengeMaze { kind = ChallengeKind.Monthly, period = month, week = week, shape = shapes[r.Next(shapes.Length)] };
            switch (week)
            {
                case 0:
                    m.size = MazeSizeOption.Medium;
                    m.difficulty = r.Next(2) == 0 ? MazeDifficulty.Normal : MazeDifficulty.Hard;
                    m.dimensions = 4 + r.Next(2);
                    m.mode = r.Next(3) == 0 ? GameMode.LockedChallenge : GameMode.Challenge;
                    break;
                case 1:
                    m.size = r.Next(2) == 0 ? MazeSizeOption.Medium : MazeSizeOption.Large;
                    m.difficulty = MazeDifficulty.Hard;
                    m.dimensions = 5 + r.Next(2);
                    m.mode = new[] { GameMode.Challenge, GameMode.LockedChallenge, GameMode.HardcoreChallenge }[r.Next(3)];
                    break;
                case 2:
                    m.size = MazeSizeOption.Large;
                    m.difficulty = r.Next(2) == 0 ? MazeDifficulty.Hard : MazeDifficulty.Expert;
                    m.dimensions = 6 + r.Next(2);
                    m.mode = ChallengeModes[r.Next(ChallengeModes.Length)];
                    break;
                default:
                    m.size = MazeSizeOption.Large;
                    m.difficulty = MazeDifficulty.Expert;
                    m.dimensions = 7 + r.Next(3);
                    m.mode = ChallengeModes[r.Next(ChallengeModes.Length)];
                    break;
            }
            m.number = r.Number();
            return m;
        }

        // Every mode, in a fixed order of its own (so rearranging the Mode menu never changes a maze already rolled).
        static readonly GameMode[] AnyMode =
        {
            GameMode.Normal, GameMode.Challenge, GameMode.Hardcore, GameMode.HardcoreChallenge,
            GameMode.Locked, GameMode.LockedChallenge, GameMode.LockedHardcore, GameMode.LockedHardcoreChallenge,
        };

        static readonly GameMode[] NotHardcore = { GameMode.Normal, GameMode.Challenge, GameMode.Locked, GameMode.LockedChallenge };

        static readonly GameMode[] ChallengeModes = {GameMode.Challenge, GameMode.LockedChallenge, GameMode.HardcoreChallenge, GameMode.LockedHardcoreChallenge };

        /// <summary>"5h 12m" / "3d 4h" until a moment.</summary>
        public static string Until(DateTime when)
        {
            var left = when - UtcNow;
            if (left.TotalSeconds < 0) left = TimeSpan.Zero;
            if (left.TotalDays >= 1) return $"{(int)left.TotalDays}d {left.Hours}h";
            if (left.TotalHours >= 1) return $"{(int)left.TotalHours}h {left.Minutes}m";
            return $"{Mathf.Max(1, left.Minutes)}m";
        }

        public static string Clock(float t) => t < 0f ? "-" : TimeFormat.Thousandths(t);

        // ---------------- The secret dice ----------------

        static byte[] s_key;

        /// <summary>
        /// Random numbers for one challenge maze, from a keyed hash of its date, so everyone gets the
        /// same maze but nobody can work it out ahead of time without the key.
        /// </summary>
        class Roll
        {
            readonly byte[] _bytes;
            int _at;

            public Roll(string kind, int period, int week)
            {
                if (s_key == null)
                {
                    // Stored split and masked, so it isn't one readable string in the game files.
                    byte[] a = { 0x33, 0x22, 0xf7, 0xe7, 0xf5, 0x9d, 0x5c, 0x57, 0xc4, 0xec, 0xd1, 0x61, 0x2d, 0x69, 0x9d, 0xec };
                    byte[] b = { 0xcd, 0xff, 0xa8, 0xdc, 0xc8, 0x80, 0xf8, 0x5e, 0x28, 0x8b, 0x0a, 0x4a, 0xb0, 0xb1, 0xca, 0x3b };
                    var mix = new byte[a.Length];
                    for (int i = 0; i < a.Length; i++) mix[i] = (byte)(a[i] ^ b[(i * 7 + 5) % b.Length] ^ (i * 41));
                    using (var sha = System.Security.Cryptography.SHA256.Create()) s_key = sha.ComputeHash(mix);
                }
                using (var hmac = new System.Security.Cryptography.HMACSHA256(s_key))
                    _bytes = hmac.ComputeHash(Encoding.UTF8.GetBytes($"Lenticular|{kind}|{period}|{week}"));
            }

            uint Take()
            {
                uint v = BitConverter.ToUInt32(_bytes, _at % (_bytes.Length - 3));
                _at += 4;
                return v;
            }

            public int Next(int n) => (int)(Take() % (uint)n);
            public int Number() => 1 + (int)(Take() % (SeedCode.MazeNumberLimit - 1));
        }
    }
}
