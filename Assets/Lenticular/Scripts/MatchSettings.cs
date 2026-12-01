using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// What a multiplayer match is played with: a base mode (Normal, Challenge, Hardcore or
    /// Hardcore Challenge), Locked or not, maze size, difficulty, shape and dimensions, and
    /// (private lobbies) the player limit.
    /// Stored as lobby data, so everyone in a lobby (and the matchmaking search) sees the same values.
    /// </summary>
    /// <summary>Multiplayer Arcade modes (the silly ones). None = a normal race.</summary>
    /// <remarks>
    /// Party is only ever a lobby's choice: each Party Night round plays one of the others (the lobby
    /// carries <see cref="MatchSettings.party"/>), so a round's <c>arcade</c> is never Party.
    /// </remarks>
    public enum ArcadeMode { None, Infected, Collapse, King, Heist, Coins, Potato, ThinIce, Minotaur, PropHunt, Party, Trails } // (new modes go on the end: lobbies and saves store the number)

    /// <remarks>Arcade modes always play by Normal rules: never Locked, Hardcore or Challenge.</remarks>
    public struct MatchSettings
    {
        public const int MatchmakingPlayers = 8;

        /// <summary>A Multiplayer Arcade mode instead of a race (None for a race).</summary>
        public ArcadeMode arcade;
        public bool IsArcade => arcade != ArcadeMode.None;
        public bool IsInfected => arcade == ArcadeMode.Infected;
        public bool IsCollapse => arcade == ArcadeMode.Collapse;
        public bool IsKing => arcade == ArcadeMode.King;
        public bool IsHeist => arcade == ArcadeMode.Heist;
        public bool IsCoins => arcade == ArcadeMode.Coins;
        public bool IsPotato => arcade == ArcadeMode.Potato;
        public bool IsThinIce => arcade == ArcadeMode.ThinIce;
        public bool IsMinotaur => arcade == ArcadeMode.Minotaur;
        public bool IsPropHunt => arcade == ArcadeMode.PropHunt;
        public bool IsTrails => arcade == ArcadeMode.Trails;
        /// <summary>Party Night: the lobby rotates through the arcade modes with a running scoreboard.</summary>
        public bool party;

        /// <summary>The arcade modes, in the order the MODE menus list them (Party Night last).</summary>
        public static readonly ArcadeMode[] ArcadeModes = { ArcadeMode.Infected, ArcadeMode.Collapse, ArcadeMode.King, ArcadeMode.Heist, ArcadeMode.Coins, ArcadeMode.Potato, ArcadeMode.ThinIce, ArcadeMode.Minotaur, ArcadeMode.PropHunt, ArcadeMode.Trails, ArcadeMode.Party };

        /// <summary>The modes a Party Night rotates through.</summary>
        public static readonly ArcadeMode[] PartyModes = { ArcadeMode.Infected, ArcadeMode.Collapse, ArcadeMode.King, ArcadeMode.Heist, ArcadeMode.Coins, ArcadeMode.Potato, ArcadeMode.ThinIce, ArcadeMode.Minotaur, ArcadeMode.PropHunt, ArcadeMode.Trails };

        /// <summary>An arcade mode's name, in English (it's compared, saved and sent): translated where it's drawn, with Loc.T(name).</summary>
        public static string ArcadeName(ArcadeMode m) => m switch
        {
            ArcadeMode.Infected => Loc.Mark("Infected"),
            ArcadeMode.Collapse => Loc.Mark("Collapse"),
            ArcadeMode.King => Loc.Mark("King of the Dimension"),
            ArcadeMode.Heist => Loc.Mark("Key Heist"),
            ArcadeMode.Coins => Loc.Mark("Coin Rush"),
            ArcadeMode.Potato => Loc.Mark("Hot Potato"),
            ArcadeMode.ThinIce => Loc.Mark("Thin Ice"),
            ArcadeMode.Minotaur => Loc.Mark("The Minotaur"),
            ArcadeMode.PropHunt => Loc.Mark("Prop Hunt"),
            ArcadeMode.Party => Loc.Mark("Party Night"),
            ArcadeMode.Trails => Loc.Mark("Trails"),
            _ => Loc.Mark("Race"),
        };

        /// <summary>Coin Rush: always 9 dimensions, Normal/Hard/Expert, always holes (a fall costs half your coins), Normal rules, Medium or Large; shape random.</summary>
        public static MatchSettings CoinsPool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            var sizes = new[] { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };
            return new MatchSettings
            {
                arcade = ArcadeMode.Coins,
                baseMode = GameMode.Normal,
                size = rng.Next(2) == 0 ? MazeSizeOption.Medium : MazeSizeOption.Large,
                difficulty = ArcadeDifficulty(rng),             // (holes come with Coin Rush whatever the difficulty)
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 9,
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>
        /// Key Heist: always 9 dimensions, Normal rules (arcade modes are never Locked, Hardcore or
        /// Challenge); size and shape random, Normal to Expert.
        /// </summary>
        public static MatchSettings HeistPool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            var sizes = new[] { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };
            return new MatchSettings
            {
                arcade = ArcadeMode.Heist,
                baseMode = GameMode.Normal,
                size = sizes[rng.Next(sizes.Length)],
                difficulty = ArcadeDifficulty(rng),
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 9,
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>
        /// King of the Dimension: a random Medium or Large maze, any shape, always 9 dimensions, Normal to
        /// Expert (never Master: no holes), Normal rules, no goal.
        /// </summary>
        public static MatchSettings KingPool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            return new MatchSettings
            {
                arcade = ArcadeMode.King,
                baseMode = GameMode.Normal,
                size = rng.Next(2) == 0 ? MazeSizeOption.Medium : MazeSizeOption.Large,
                difficulty = ArcadeDifficulty(rng),
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 9,
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>
        /// Collapse: a race to the goal, always 9 dimensions, Normal, Hard or Expert, Large or Huge,
        /// any shape, Normal rules (never Hardcore or Locked).
        /// </summary>
        public static MatchSettings CollapsePool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            return new MatchSettings
            {
                arcade = ArcadeMode.Collapse,
                baseMode = GameMode.Normal,
                size = rng.Next(2) == 0 ? MazeSizeOption.Large : MazeSizeOption.Huge, // (big enough for the collapses to matter)
                difficulty = ArcadeDifficulty(rng),
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 9,
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>Every arcade mode is Normal, Hard or Expert (user's rule).</summary>
        public static MazeDifficulty ArcadeDifficulty(System.Random rng) => MazeDifficulty.Normal + rng.Next(3);

        /// <summary>An arcade mode's fresh map for a round.</summary>
        public static MatchSettings ArcadePool(ArcadeMode m, System.Random rng, int maxPlayers, bool bots) => m switch
        {
            ArcadeMode.Collapse => CollapsePool(rng, maxPlayers, bots),
            ArcadeMode.King => KingPool(rng, maxPlayers, bots),
            ArcadeMode.Heist => HeistPool(rng, maxPlayers, bots),
            ArcadeMode.Coins => CoinsPool(rng, maxPlayers, bots),
            ArcadeMode.Potato => PotatoPool(rng, maxPlayers, bots),
            ArcadeMode.ThinIce => ThinIcePool(rng, maxPlayers, bots),
            ArcadeMode.Minotaur => MinotaurPool(rng, maxPlayers, bots),
            ArcadeMode.PropHunt => PropHuntPool(rng, maxPlayers, bots),
            ArcadeMode.Trails => TrailsPool(rng, maxPlayers, bots),
            _ => InfectedPool(rng, maxPlayers, bots),
        };

        /// <summary>Hot Potato: Small or Medium maps only (user's rule), 3 or 6 dimensions, any shape, Normal to Expert.</summary>
        public static MatchSettings PotatoPool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            return new MatchSettings
            {
                arcade = ArcadeMode.Potato,
                baseMode = GameMode.Normal,
                size = rng.Next(2) == 0 ? MazeSizeOption.Small : MazeSizeOption.Medium,
                difficulty = ArcadeDifficulty(rng),
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 3 * (1 + rng.Next(2)),              // 3 or 6
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>
        /// Thin Ice: an open arena (no walls), Medium, 6 dimensions, any shape. (Difficulty means
        /// nothing without walls; Normal is stored.)
        /// </summary>
        public static MatchSettings ThinIcePool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            return new MatchSettings
            {
                arcade = ArcadeMode.ThinIce,
                baseMode = GameMode.Normal,
                size = MazeSizeOption.Medium,
                difficulty = MazeDifficulty.Normal,
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 6,
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>
        /// Trails: an open arena (no walls), always Large and 9 dimensions (user's rule), any shape.
        /// (Difficulty means nothing without walls; Normal is stored.)
        /// </summary>
        public static MatchSettings TrailsPool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            return new MatchSettings
            {
                arcade = ArcadeMode.Trails,
                baseMode = GameMode.Normal,
                size = MazeSizeOption.Large,
                difficulty = MazeDifficulty.Normal,
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 9,
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>
        /// The Minotaur: always a Ring (the cages in the middle; user's rule), Medium or Large,
        /// 6 dimensions, Normal to Expert. Always The Labyrinth skin (see MultiplayerMinotaur).
        /// </summary>
        public static MatchSettings MinotaurPool(System.Random rng, int maxPlayers, bool bots) => new MatchSettings
        {
            arcade = ArcadeMode.Minotaur,
            baseMode = GameMode.Normal,
            size = rng.Next(2) == 0 ? MazeSizeOption.Medium : MazeSizeOption.Large,
            difficulty = ArcadeDifficulty(rng),
            shape = MazeShape.Ring,
            dimensions = 6,
            maxPlayers = maxPlayers,
            bots = bots,
        };

        /// <summary>Prop Hunt: always Small with 9 dimensions (user's rule), any shape, Normal to Expert. A random skin each round (see MultiplayerPropHunt).</summary>
        public static MatchSettings PropHuntPool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            return new MatchSettings
            {
                arcade = ArcadeMode.PropHunt,
                baseMode = GameMode.Normal,
                size = MazeSizeOption.Small,
                difficulty = ArcadeDifficulty(rng),
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 9,
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>
        /// Infected: a fully random map each round, but only Medium or Large, never Hardcore or Locked
        /// (Normal rules), Normal to Expert (no holes: a fall would send you back to your spawn). Any
        /// shape, always 9 dimensions.
        /// </summary>
        public static MatchSettings InfectedPool(System.Random rng, int maxPlayers, bool bots)
        {
            var shapes = Demo.Shapes;
            return new MatchSettings
            {
                arcade = ArcadeMode.Infected,
                baseMode = GameMode.Normal,
                locked = false,
                size = rng.Next(2) == 0 ? MazeSizeOption.Medium : MazeSizeOption.Large, // (user's rule: Medium or Large)
                difficulty = ArcadeDifficulty(rng),
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = 9,
                maxPlayers = maxPlayers,
                bots = bots,
            };
        }

        /// <summary>The modes offered in multiplayer (Locked is a separate on/off choice).</summary>
        public static readonly GameMode[] BaseModes = { GameMode.Normal, GameMode.Challenge, GameMode.Hardcore, GameMode.HardcoreChallenge };

        public GameMode baseMode;
        public bool locked;
        public MazeSizeOption size;
        public MazeDifficulty difficulty;
        public MazeShape shape;
        public int dimensions;
        public int maxPlayers;
        /// <summary>Matchmaking: a ranked match (ranked and unranked players are matched separately). Private lobbies are always unranked.</summary>
        public bool ranked;
        /// <summary>Unranked matchmaking: you're happy for bots to fill empty places (your own choice, not lobby data).</summary>
        public bool bots;

        public MazeDifficulty Difficulty => difficulty;

        /// <summary>
        /// Seconds added to an online score for each dimension shift over the minimum. Harder mazes
        /// need more shifts, so each extra one costs less.
        /// </summary>
        public static float ShiftPenalty(MazeDifficulty d) => d switch
        {
            MazeDifficulty.Easy => 2.5f,
            MazeDifficulty.Normal => 2f,
            MazeDifficulty.Hard => 1.5f,
            MazeDifficulty.Expert => 1f,
            _ => 0.5f, // Master
        };

        public float ShiftPenalty() => ShiftPenalty(difficulty);

        /// <summary>
        /// Solo runs (personal records, Daily and Monthly challenges, training) score the same way with a quarter of the online
        /// penalty (0.625 s Easy down to 0.125 s Master): solo is where speedrunning is practised, so a
        /// shortcut that costs a shift or two can pay off, and on Master a long perfect boost chain can
        /// even make an extra shift worth it, while shifting back and forth for nothing never is.
        /// </summary>
        public const float SoloPenaltyScale = 0.25f;

        public static float SoloShiftPenalty(MazeDifficulty d) => ShiftPenalty(d) * SoloPenaltyScale;

        /// <summary>A solo score: the time plus the solo penalty for each shift over the fewest.</summary>
        public static float SoloScore(float time, int shifts, int minShifts, MazeDifficulty d) =>
            time + Mathf.Max(0, shifts - minShifts) * SoloShiftPenalty(d);

        // ---------------- Ranked ----------------

        /// <summary>
        /// Ranked matches only choose the difficulty; everything else comes from the ranked pool,
        /// rolled fresh for each race (keeps ranked queues from splitting into thousands of
        /// combinations, and ranked players must handle any maze). Ranked always plays by Challenge
        /// rules (map blacked out until the clock starts, seed hidden, no restart), Locked 1 in 3;
        /// Medium or Large, any shape, 3 to 6 dimensions.
        /// </summary>
        public static MatchSettings RankedPool(MazeDifficulty difficulty, System.Random rng)
        {
            var shapes = Demo.Shapes;
            return new MatchSettings
            {
                ranked = true,
                baseMode = GameMode.Challenge,
                locked = rng.Next(3) == 0,
                size = rng.Next(2) == 0 ? MazeSizeOption.Medium : MazeSizeOption.Large,
                difficulty = difficulty,
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = rng.Next(3, 7),
                maxPlayers = MatchmakingPlayers,
            };
        }

        /// <summary>
        /// Unranked matchmaking works like ranked: you only choose the difficulty, and every race
        /// rolls the rest at random: any mode (Normal, Challenge, Hardcore or Hardcore Challenge),
        /// Locked 1 in 3, Small to Large, any shape, 3 to 6 dimensions. (One queue per difficulty,
        /// so lobbies fill even when few players are online.)
        /// </summary>
        public static MatchSettings UnrankedPool(MazeDifficulty difficulty, System.Random rng)
        {
            var shapes = Demo.Shapes;
            var sizes = new[] { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large };
            return Demo.Limit(new MatchSettings
            {
                ranked = false,
                baseMode = BaseModes[rng.Next(BaseModes.Length)],
                locked = rng.Next(3) == 0,
                size = sizes[rng.Next(sizes.Length)],
                difficulty = difficulty,
                shape = shapes[rng.Next(shapes.Length)],
                dimensions = rng.Next(3, 7),
                maxPlayers = MatchmakingPlayers,
            });
        }

        /// <summary>The race's maze for matchmaking (ranked or unranked), rolled fresh each race.</summary>
        public static MatchSettings Pool(bool ranked, MazeDifficulty difficulty, System.Random rng) =>
            ranked ? RankedPool(difficulty, rng) : UnrankedPool(difficulty, rng);

        /// <summary>What matchmaking must match exactly: Ranked or not, and the difficulty (the maze is rolled per race).</summary>
        public (string key, string value)[] SearchFilters() => party
            ? new[] { (KeyParty, "1"), (KeyRanked, ranked ? "1" : "0") }            // Party Night: any round, ranked or not
            : IsArcade
            ? new[] { (KeyArcade, ((int)arcade).ToString()), (KeyParty, "0") }      // arcade: just the mode (the map is rolled each round)
            : new[] { (KeyArcade, "0"), (KeyRanked, ranked ? "1" : "0"), (KeyDifficulty, ((int)difficulty).ToString()) };

        /// <summary>The lobby window's line for matchmaking: the maze isn't known until the race starts.</summary>
        public string LobbyLine() => party ? (ranked ? Loc.F($"Ranked Party Night  ·  {PartyRounds} rounds of different arcade modes  ·  running scoreboard")
                                                     : Loc.F($"Unranked Party Night  ·  {PartyRounds} rounds of different arcade modes  ·  running scoreboard"))
                                   : IsPotato ? Loc.T("Multiplayer Arcade  ·  Hot Potato  ·  a random Small or Medium maze each round")
                                   : IsThinIce ? Loc.T("Multiplayer Arcade  ·  Thin Ice  ·  a random open arena each round")
                                   : IsTrails ? Loc.T("Multiplayer Arcade  ·  Trails  ·  a Large open arena, 9 dimensions, each round")
                                   : IsMinotaur ? Loc.T("Multiplayer Arcade  ·  The Minotaur  ·  a ring-shaped Labyrinth each round")
                                   : IsPropHunt ? Loc.T("Multiplayer Arcade  ·  Prop Hunt  ·  a random maze and skin each round")
                                   : IsInfected ? Loc.T("Multiplayer Arcade  ·  Infected  ·  a random Medium or Large maze each round")
                                   : IsCollapse ? Loc.T("Multiplayer Arcade  ·  Collapse  ·  a random Large or Huge 9-dimension maze each round")
                                   : IsKing ? Loc.T("Multiplayer Arcade  ·  King of the Dimension  ·  Medium or Large, 9 dimensions, new each round")
                                   : IsHeist ? Loc.T("Multiplayer Arcade  ·  Key Heist  ·  a random 9-dimension maze each round")
                                   : IsCoins ? Loc.T("Multiplayer Arcade  ·  Coin Rush  ·  a random 9-dimension Master maze each round")
                                   : ranked ? Loc.F($"Ranked  ·  {Loc.T(difficulty.ToString())}  ·  Challenge rules  ·  maze picked from the ranked pool each race")
                                            : Loc.F($"Unranked  ·  {Loc.T(difficulty.ToString())}  ·  mode and maze picked at random each race");

        /// <summary>The full game mode: the base mode, made Locked if Locked is on.</summary>
        public GameMode Mode => !locked ? baseMode : baseMode switch
        {
            GameMode.Challenge => GameMode.LockedChallenge,
            GameMode.Hardcore => GameMode.LockedHardcore,
            GameMode.HardcoreChallenge => GameMode.LockedHardcoreChallenge,
            _ => GameMode.Locked,
        };

        /// <summary>Split any game mode into its base mode and Locked flag.</summary>
        public static void Split(GameMode mode, out GameMode baseMode, out bool locked)
        {
            locked = GameModes.HasLockedRules(mode);
            bool challenge = GameModes.HasChallengeRules(mode), hardcore = GameModes.HasHardcoreRules(mode);
            baseMode = challenge && hardcore ? GameMode.HardcoreChallenge : hardcore ? GameMode.Hardcore : challenge ? GameMode.Challenge : GameMode.Normal;
        }

        /// <summary>One line for the lobby screens, e.g. "Locked Hardcore · Medium · Hard · Ring · 6 dimensions".</summary>
        public string Describe() => IsThinIce || IsTrails ? Loc.F($"{Loc.T(ArcadeName(arcade))}  ·  open arena  ·  {Loc.T(size.ToString())}  ·  {Loc.T(shape.ToString())}  ·  {dimensions} dimensions")
            : IsArcade ? Loc.F($"{Loc.T(ArcadeName(arcade))}  ·  {Loc.T(size.ToString())}  ·  {Loc.T(difficulty.ToString())}  ·  {Loc.T(shape.ToString())}  ·  {dimensions} dimensions")
            : ranked ? Loc.F($"Ranked  ·  {Loc.T(GameModes.Label(Mode))}  ·  {Loc.T(size.ToString())}  ·  {Loc.T(difficulty.ToString())}  ·  {Loc.T(shape.ToString())}  ·  {dimensions} dimensions")
            : Loc.F($"{Loc.T(GameModes.Label(Mode))}  ·  {Loc.T(size.ToString())}  ·  {Loc.T(difficulty.ToString())}  ·  {Loc.T(shape.ToString())}  ·  {dimensions} dimensions");

        /// <summary>A private lobby before its first round: Infected's map isn't rolled yet.</summary>
        public string DescribeSetup() => party ? (bots ? Loc.F($"Party Night  ·  {PartyRounds} rounds of different arcade modes  ·  bots fill empty places") : Loc.F($"Party Night  ·  {PartyRounds} rounds of different arcade modes  ·  bots off"))
            : IsPotato ? (bots ? Loc.T("Hot Potato  ·  random Small or Medium maze each round  ·  bots fill empty places") : Loc.T("Hot Potato  ·  random Small or Medium maze each round  ·  bots off"))
            : IsThinIce ? (bots ? Loc.T("Thin Ice  ·  random open arena each round  ·  bots fill empty places") : Loc.T("Thin Ice  ·  random open arena each round  ·  bots off"))
            : IsTrails ? (bots ? Loc.T("Trails  ·  Large open arena, 9 dimensions, each round  ·  bots fill empty places") : Loc.T("Trails  ·  Large open arena, 9 dimensions, each round  ·  bots off"))
            : IsMinotaur ? (bots ? Loc.T("The Minotaur  ·  ring-shaped Labyrinth each round  ·  bots fill empty places") : Loc.T("The Minotaur  ·  ring-shaped Labyrinth each round  ·  bots off"))
            : IsPropHunt ? (bots ? Loc.T("Prop Hunt  ·  random maze and skin each round  ·  bots fill empty places") : Loc.T("Prop Hunt  ·  random maze and skin each round  ·  bots off"))
            : IsInfected ? (bots ? Loc.T("Infected  ·  random Medium or Large maze each round  ·  bots fill empty places") : Loc.T("Infected  ·  random Medium or Large maze each round  ·  bots off"))
            : IsCollapse ? (bots ? Loc.T("Collapse  ·  random Large or Huge 9-dimension maze each round  ·  bots fill empty places") : Loc.T("Collapse  ·  random Large or Huge 9-dimension maze each round  ·  bots off"))
            : IsKing ? (bots ? Loc.T("King of the Dimension  ·  random Medium or Large 9-dimension maze each round  ·  bots fill empty places") : Loc.T("King of the Dimension  ·  random Medium or Large 9-dimension maze each round  ·  bots off"))
            : IsHeist ? (bots ? Loc.T("Key Heist  ·  random 9-dimension maze each round  ·  bots fill empty places") : Loc.T("Key Heist  ·  random 9-dimension maze each round  ·  bots off"))
            : IsCoins ? (bots ? Loc.T("Coin Rush  ·  random 9-dimension Master maze each round  ·  bots fill empty places") : Loc.T("Coin Rush  ·  random 9-dimension Master maze each round  ·  bots off"))
            : bots ? Loc.F($"{Describe()}  ·  bots on") : Loc.F($"{Describe()}  ·  bots off");

        /// <summary>A brand-new seed for these settings (a random maze number).</summary>
        public long NewSeedCode() => SeedCode.Encode(size, Difficulty, dimensions, shape, SeedCode.NewMazeNumber());

        // ---- As lobby data (key/value strings) ----
        public const string KeyMode = "mode", KeyLocked = "locked", KeySize = "size", KeyDifficulty = "diff", KeyShape = "shape", KeyDims = "dims", KeyRanked = "ranked";
        public const string KeyArcade = "arcade", KeyBots = "pbots";   // (pbots: a private lobby's Bots choice)
        public const string KeyParty = "party";

        /// <summary>Rounds in one Party Night.</summary>
        public static int PartyRounds => Demo.PartyRounds;

        public (string key, string value)[] ToLobbyData() => new[]
        {
            (KeyArcade, ((int)arcade).ToString()),
            (KeyParty, party ? "1" : "0"),
            (KeyBots, bots ? "1" : "0"),
            (KeyMode, ((int)baseMode).ToString()),
            (KeyLocked, locked ? "1" : "0"),
            (KeySize, ((int)size).ToString()),
            (KeyDifficulty, ((int)difficulty).ToString()),
            (KeyRanked, ranked ? "1" : "0"),
            (KeyShape, ((int)shape).ToString()),
            (KeyDims, dimensions.ToString()),
        };

        public static MatchSettings FromLobbyData(System.Func<string, string> get, int maxPlayers)
        {
            int Int(string key, int fallback) => int.TryParse(get(key), out int v) ? v : fallback;
            return Demo.Limit(new MatchSettings
            {
                arcade = (ArcadeMode)Mathf.Clamp(Int(KeyArcade, 0), 0, (int)ArcadeMode.Trails),
                party = get(KeyParty) == "1",
                bots = get(KeyBots) == "1",
                baseMode = (GameMode)Int(KeyMode, 0),
                locked = get(KeyLocked) == "1",
                ranked = get(KeyRanked) == "1",
                size = (MazeSizeOption)Int(KeySize, (int)MazeSizeOption.Medium),
                difficulty = (MazeDifficulty)Mathf.Clamp(Int(KeyDifficulty, (int)MazeDifficulty.Normal), 0, (int)MazeDifficulty.Master),
                shape = (MazeShape)Int(KeyShape, 0),
                dimensions = Int(KeyDims, 4),
                maxPlayers = maxPlayers,
            });
        }
    }
}

namespace Lenticular
{
    /// <summary>How finished times and scores are shown: minutes, seconds and thousandths ("1:05.237").</summary>
    public static class TimeFormat
    {
        /// <summary>"1:05.237" (rounded to the millisecond first, so 59.9996 s shows 1:00.000, never 0:60.000).</summary>
        public static string Thousandths(float seconds)
        {
            int ms = Mathf.RoundToInt(Mathf.Max(0f, seconds) * 1000f);
            return $"{ms / 60000}:{ms % 60000 / 1000:00}.{ms % 1000:000}";
        }
    }
}
