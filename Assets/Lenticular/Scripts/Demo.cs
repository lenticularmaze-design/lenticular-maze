using System;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The demo (its build script adds the LENTICULAR_DEMO define; see Docs/DemoPlan.md). Every limit is
    /// decided here and asked for where it applies, so without the define the full game plays exactly as it
    /// always has.
    ///
    /// In the demo: six fixed mazes with records, ten new random mazes a day (Normal or Locked, Square or Circle),
    /// the Daily, unranked online play, private lobbies, four arcade modes and a three-round Party Night, and
    /// four maze skins with their runners. Nothing else. LENTICULAR_DEMO_RELEASED as well, once the full game
    /// is out: no online play, and nothing played from then on carries over (see <see cref="DemoCarryOver"/>).
    /// </summary>
    public static class Demo
    {
#if LENTICULAR_DEMO
        /// <summary>Is this the demo?</summary>
        public static bool On => true;
#elif UNITY_EDITOR
        /// <summary>Is this the demo? (In the Editor: Lenticular > Play As Demo, for the next time Play starts.)</summary>
        public static bool On => s_on;
        static bool s_on;
        public const string EditorKey = "Lenticular.PlayAsDemo";
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ReadEditorChoice() { s_on = UnityEditor.SessionState.GetBool(EditorKey, false); TestReleased = false; }
#else
        /// <summary>Is this the demo?</summary>
        public static bool On => false;
#endif

#if LENTICULAR_DEMO_RELEASED
        /// <summary>The demo after the full game's release: no online play, nothing carries over.</summary>
        public static bool Released => On;
#elif UNITY_EDITOR && !LENTICULAR_DEMO
        /// <summary>The demo after the full game's release (Editor tests set this).</summary>
        public static bool Released => On && TestReleased;
        internal static bool TestReleased;
#else
        public static bool Released => false;
#endif

        // ---------------- What's in ----------------

        /// <summary>Skins and runners in the demo: the first few of each list (None, Castle, Wisp Woods, Neon City; Classic, Knight, Wisp, Suit).</summary>
        const int Looks = 4;
        public static bool HasSkin(int index) => !On || index < Looks;
        public static bool HasRunner(int index) => !On || index < Looks;
        public static int Skin(int index) => HasSkin(index) ? index : 0;
        public static int Runner(int index) => HasRunner(index) ? index : 0;
        /// <summary>How many runners random picks (bots) choose from.</summary>
        public static int RunnerCount => On ? Looks : RunnerLibrary.Names.Length;

        static readonly MazeShape[] DemoShapes = { MazeShape.Square, MazeShape.Circle };
        static readonly MazeShape[] AllShapes = (MazeShape[])Enum.GetValues(typeof(MazeShape));
        /// <summary>The shapes random mazes are rolled from.</summary>
        public static MazeShape[] Shapes => On ? DemoShapes : AllShapes;
        public static bool Has(MazeShape s) => !On || Array.IndexOf(DemoShapes, s) >= 0;

        /// <summary>Solo modes (the owner's choice, 2026-11-30: Normal and Locked). Online play is Normal only: see Limit.</summary>
        public static bool Has(GameMode m) => !On || m == GameMode.Normal || m == GameMode.Locked;

        static readonly ArcadeMode[] DemoPartyModes = { ArcadeMode.Infected, ArcadeMode.PropHunt, ArcadeMode.Potato, ArcadeMode.King };
        /// <summary>The modes a Party Night rotates through.</summary>
        public static ArcadeMode[] PartyModes => On ? DemoPartyModes : MatchSettings.PartyModes;
        public static bool Has(ArcadeMode m) => !On || m == ArcadeMode.None || m == ArcadeMode.Party || Array.IndexOf(DemoPartyModes, m) >= 0;
        /// <summary>Rounds in one Party Night (four modes can fill three rounds, with a vote before the second and third).</summary>
        public static int PartyRounds => On ? 3 : 5;

        /// <summary>A match's settings with anything the demo hasn't got put back to what it has.</summary>
        public static MatchSettings Limit(MatchSettings s)
        {
            if (!On) return s;
            s.ranked = false;
            s.locked = false;
            s.baseMode = GameMode.Normal;
            if (!Has(s.arcade)) { s.arcade = ArcadeMode.None; s.party = false; }
            if (!Has(s.shape)) s.shape = MazeShape.Square;
            return s;
        }

        // ---------------- Random mazes: ten new ones a day ----------------

        public const int MazesADay = 10;

        /// <summary>New random mazes left today.</summary>
        public static int MazesLeft => Mathf.Max(0, MazesADay - ChallengeProgress.DemoMazesToday);

        /// <summary>Can a new random maze be built? (Always in the full game.)</summary>
        public static bool MazeAllowed => !On || MazesLeft > 0;

        /// <summary>A new random maze was built: one of today's is used.</summary>
        public static void CountMaze() { if (On) ChallengeProgress.CountDemoMaze(); }

        /// <summary>How long until tomorrow's mazes, in the language in use.</summary>
        public static string UntilMore => ChallengeMazes.Until(ChallengeMazes.DayStart(ChallengeMazes.Today + 1));

        /// <summary>"7 of 10 new random mazes left today", or that they're used up.</summary>
        public static string MazesLine => MazesLeft > 0
            ? Loc.F($"{MazesLeft} of {MazesADay} new random mazes left today")
            : Loc.F($"No new random mazes left today  ·  {MazesADay} more in {UntilMore}");

        // ---------------- The fixed mazes ----------------

        public struct Maze
        {
            public string name;
            public MazeSizeOption size;
            public MazeDifficulty difficulty;
            public int dimensions;
            public MazeShape shape;
            public int number;
            public long Seed => SeedCode.Encode(size, difficulty, dimensions, shape, number);
        }

        /// <summary>The demo's own mazes, the same for everyone: the ones it keeps records of. (Names in English: translated where drawn.)</summary>
        public static readonly Maze[] Mazes =
        {
            new Maze { name = Loc.Mark("First Light"), size = MazeSizeOption.Small, difficulty = MazeDifficulty.Easy, dimensions = 3, shape = MazeShape.Square, number = 204117 },
            new Maze { name = Loc.Mark("Roundabout"), size = MazeSizeOption.Small, difficulty = MazeDifficulty.Normal, dimensions = 4, shape = MazeShape.Circle, number = 381920 },
            new Maze { name = Loc.Mark("Crosswinds"), size = MazeSizeOption.Medium, difficulty = MazeDifficulty.Normal, dimensions = 5, shape = MazeShape.Square, number = 560243 },
            new Maze { name = Loc.Mark("Clockwork"), size = MazeSizeOption.Medium, difficulty = MazeDifficulty.Hard, dimensions = 6, shape = MazeShape.Circle, number = 718355 },
            new Maze { name = Loc.Mark("The Long Way"), size = MazeSizeOption.Large, difficulty = MazeDifficulty.Hard, dimensions = 7, shape = MazeShape.Square, number = 835601 },
            new Maze { name = Loc.Mark("Nine Doors"), size = MazeSizeOption.Huge, difficulty = MazeDifficulty.Expert, dimensions = 9, shape = MazeShape.Circle, number = 942778 },
        };

        /// <summary>Are records kept for this maze? (The demo: only its own six.)</summary>
        public static bool KeepsRecords(long seed)
        {
            if (!On) return true;
            foreach (var m in Mazes) if (m.Seed == seed) return true;
            return false;
        }

        // ---------------- The full game ----------------

        /// <summary>Open the full game's store page. (The test App ID's until the game has its own: set the full game's here when it does.)</summary>
        public static void OpenStore() => SteamService.OpenStorePage();

        /// <summary>The button that opens it: WISHLIST, or GET THE FULL GAME once it's out.</summary>
        public static string StoreLabel => Released ? Loc.T("GET THE FULL GAME") : Loc.T("WISHLIST");
    }
}
