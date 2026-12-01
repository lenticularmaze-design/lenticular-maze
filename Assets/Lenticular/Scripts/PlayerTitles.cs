using System.Text;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Titles: a short word shown with a player's name (lobby list, name tags, race list, results).
    ///
    /// Each title has an id (what's saved and sent to other players), the text shown, a colour,
    /// an optional animated effect and what earns it. Players can wear only titles that are in the
    /// list, not reserved and unlocked. "BOT" is reserved for bots: a player can never wear it, and
    /// a player who claims it over the network is shown without a title.
    ///
    /// Secret titles (hidden = true) show only as "???" in the All Titles window until they're
    /// discovered: <see cref="PlayerStats.Reveal"/> marks one found (and it stays found), or earning
    /// it reveals it. Each secret's discovery is triggered in PlayerStats where its first step
    /// happens (Sweetheart: the first Heart maze; Night Owl: the first solve after midnight; Déjà Vu:
    /// solving a seed a second time; Butterfingers: the first fall; Photo Finish: a ranked win by
    /// under a second).
    ///
    /// To add a title: add a row to <see cref="All"/> and give <see cref="Progress"/> its count
    /// (from <see cref="PlayerStats"/>); it's earned when the count reaches the title's goal.
    /// </summary>
    public static class PlayerTitles
    {
        /// <summary>How a title's text is animated.</summary>
        public enum Effect
        {
            None,
            Prism,      // magenta / cyan lenticular flip, like the Prism emblem (Founder)
            Pulse,      // beats pink to magenta like a heart (Sweetheart)
            Shimmer,    // a metal sheen in the title's colour with a sweeping glint (Unbreakable, Champion...)
            Rainbow,    // the whole spectrum flowing through the letters (Prismatic)
            Moonlight,  // dim blue slowly brightening and fading, like moonlight (Night Owl)
            Flash,      // a quick white camera flash now and then (Photo Finish)
            Echo,       // a faint flickering double image (Déjà Vu)
            Wobble,     // now and then a letter slips down and bounces back (Butterfingers)
            Radiant,    // the rarest: precious metals (gold, platinum, pearl) flipping lenticular-style, letters riding a slow wave, a glowing halo and twinkling sparkles (Founder)
            Velvet,     // a rippling red velvet stage curtain; every 10 s the word drops through a hole, gone 2 s, then fades back (Houdini)
            Ranked,     // monthly challenge placings: the month's colour with Founder-style sparkles, grander by tier (see RankedLabel)
            Glitter,    // glitter in the title's colour: each letter catches the light at its own moments, tiny sparkles twinkle across (Dimensional Royalty, Locksmith)
            Confetti,   // Glitter in party colours: each letter its own colour, drifting through the dimension colours, confetti sparkles (Life of the Party)
            Weaver,     // one of one (Dimension Weaver, the game's creator): reflective gold that shifts through the nine dimensions, lens strips and all, with a 1/1 seal
        }

        public struct Title
        {
            public string id;
            public string text;
            public Color color;
            public Effect effect;
            public bool reserved; // given by the game, never worn by a player (BOT)
            public bool hidden;   // a secret: "???" until discovered
            public string how;    // how it's earned
            public int goal;      // the count that earns it (Progress >= goal)
            public bool counter;  // show the count ("12 / 25") in the All Titles window
            public bool exclusive; // not an achievement: never listed in All Titles, only in the picker of those who have it (Founder)
            public int tier;       // monthly placing titles: 1 top 50%, 2 top 10%, 3 top 10, 4 first place
        }

        // ---------------- Monthly placing titles ----------------
        //
        // Given when a month ends, for where you finished on that month's board (only your highest
        // tier): "[month title] [tier] '[year]", e.g. "Emberfall Elite '26", in the month title's
        // colour with sparkles. One per month and year, so their ids carry both: "mr2_24322" =
        // tier 2 for month number 24322 (year * 12 + month - 1).

        public static readonly string[] RankWords = { "", "Contender", "Elite", "Vanguard", "Sovereign" };

        public static string RankId(int tier, int month) => $"mr{tier}_{month}";

        /// <summary>
        /// What earned a placing title, in the language in use (a whole sentence for each tier). Unlike
        /// the listed titles' descriptions it has a month and year in it, so it can't be English data
        /// looked up in the table: it is made already translated, and Loc.T(how) hands it back as it is.
        /// </summary>
        static string RankHow(int tier, int month)
        {
            string name = ChallengeMazes.MonthName(month);
            switch (tier)
            {
                case 1: return Loc.F($"Finished the {name} monthly challenge in the top 50%");
                case 2: return Loc.F($"Finished the {name} monthly challenge in the top 10%");
                case 3: return Loc.F($"Finished the {name} monthly challenge in the top 10");
                default: return Loc.F($"Finished the {name} monthly challenge in 1st place");
            }
        }

        static bool TryRank(string id, out Title title)
        {
            title = default;
            if (id == null || !id.StartsWith("mr") || id.Length < 5 || id[3] != '_') return false;
            int tier = id[2] - '0';
            if (tier < 1 || tier > 4 || !int.TryParse(id.Substring(4), out int month) || month < 2026 * 12 || month > 2200 * 12) return false;
            if (!TryGetListed(MonthlyId(ChallengeMazes.CalendarMonth(month)), out var monthTitle)) return false;
            title = new Title
            {
                id = id, tier = tier, color = monthTitle.color, effect = Effect.Ranked, exclusive = true, goal = 1,
                text = $"{monthTitle.text} {RankWords[tier]} '{month / 12 % 100:00}",
                how = RankHow(tier, month),
            };
            return true;
        }

        public const string BotId = "bot";

        /// <summary>
        /// Founder: for the first ~2,500 buyers, granted as a Steam Inventory item (see <see cref="SteamFounder"/>).
        /// Other players show it only once Steam has confirmed the wearer's proof of the item.
        /// </summary>
        public const string FounderId = "founder";

        /// <summary>
        /// Dimension Weaver: one of one, for the game's creator alone (user's design, 2026-11-23). Not an
        /// achievement; only the creator's Steam account can wear it (whatever the testing switch says),
        /// and other players' games show it only when it comes from that account (Steam vouches for
        /// who is in a lobby), so it can't be copied.
        /// </summary>
        public const string CreatorId = "dimensionweaver";
        public const ulong CreatorSteamId = 1UL;

        /// <summary>Is the game's creator signed in?</summary>
        public static bool IsCreator => SaveAccount.SteamId == CreatorSteamId;

        /// <summary>Are you a Founder (Steam confirmed the item, now or on an earlier day)?</summary>
        public static bool IsFounder => SteamFounder.Owned || PlayerStats.FounderSince.Length > 0;

        /// <summary>When you became a Founder, for the picker ("Founder since November 2026", in the language in use), or "".</summary>
        public static string FounderNote
        {
            get
            {
                if (!System.DateTime.TryParseExact(PlayerStats.FounderSince, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None, out var since))
                    return UnlockAllForTesting ? Loc.T("Unlocked for testing") : "";
                return Loc.F($"Founder since {ChallengeMazes.MonthName(ChallengeMazes.MonthNumber(since))}");
            }
        }
        const string PrefKey = "PlayerTitle";

        /// <summary>
        /// TESTING: every title is unlocked in the Editor and the friends test build (TestBuild.On) so they can all be tried. Release builds
        /// always need titles earned; nothing to switch before building.
        /// </summary>
        public static bool UnlockAllForTesting => Application.isEditor || TestBuild.On; // (Editor and the friends test build: everything to try; release builds: earned only)

        public static readonly Title Bot = new Title { id = BotId, text = "BOT", color = new Color(0.62f, 0.78f, 0.95f), reserved = true };

        /// <summary>Every title in the game, in the order the picker lists them.</summary>
        public static readonly Title[] All =
        {
            Bot,
            new Title { id = "rookie", text = "Rookie", color = new Color(0.8f, 0.82f, 0.86f), how = Loc.Mark("Solve your first maze"), goal = 1 },
            new Title { id = "wanderer", text = "Wanderer", color = new Color(0.55f, 0.88f, 0.6f), how = Loc.Mark("Solve 25 mazes"), goal = 25, counter = true },
            new Title { id = "pathfinder", text = "Pathfinder", color = new Color(0.45f, 0.74f, 1f), how = Loc.Mark("Solve 100 mazes"), goal = 100, counter = true },
            new Title { id = "labyrinthine", text = "Labyrinthine", color = new Color(0.8f, 0.56f, 1f), how = Loc.Mark("Solve 500 mazes"), goal = 500, counter = true },
            new Title { id = "centurion", text = "Centurion", color = new Color(0.95f, 0.42f, 0.32f), how = Loc.Mark("Solve 100 mazes with 9 dimensions"), goal = 100, counter = true },
            new Title { id = "marathoner", text = "Marathoner", color = new Color(0.4f, 0.8f, 0.55f), how = Loc.Mark("Solve 25 Huge mazes with 9 dimensions"), goal = 25, counter = true },
            new Title { id = "dimensionhopper", text = "Dimension Hopper", color = new Color(0.48f, 0.52f, 1f), how = Loc.Mark("Make 10,000 dimension shifts in solved mazes"), goal = 10000, counter = true },
            new Title { id = "giantslayer", text = "Giant Slayer", color = new Color(0.4f, 0.86f, 0.95f), how = Loc.Mark("Solve a Huge maze"), goal = 1 },
            new Title { id = "hardened", text = "Hardened", color = new Color(0.55f, 0.68f, 1f), how = Loc.Mark("Solve 10 Hard mazes with 9 dimensions"), goal = 10, counter = true },
            new Title { id = "expert", text = "Expert", color = new Color(0.72f, 0.5f, 1f), how = Loc.Mark("Solve 10 Expert mazes with 9 dimensions"), goal = 10, counter = true },
            new Title { id = "master", text = "Master", color = new Color(0.95f, 0.45f, 0.85f), how = Loc.Mark("Solve 10 Master mazes with 9 dimensions"), goal = 10, counter = true },
            new Title { id = "grandmaster", text = "Grandmaster", color = new Color(1f, 0.8f, 0.3f), how = Loc.Mark("Solve a Huge Master maze with 9 dimensions in a Hardcore mode"), goal = 1 },
            new Title { id = "shifter", text = "Shifter", color = new Color(0.5f, 1f, 0.8f), how = Loc.Mark("Solve a maze with 5 or more dimensions"), goal = 1 },
            new Title { id = "ninefold", text = "Ninefold", color = new Color(1f, 0.62f, 0.35f), how = Loc.Mark("Solve a maze with 9 dimensions"), goal = 1 },
            new Title { id = "shapeshifter", text = "Shapeshifter", color = new Color(0.75f, 1f, 0.4f), how = Loc.Mark("Solve a maze of every shape: Square, Circle, Diamond, Cross, Ring and Heart"), goal = 6, counter = true },
            new Title { id = "geometer", text = "Geometer", color = new Color(0.5f, 0.95f, 0.3f), effect = Effect.Shimmer, how = Loc.Mark("Solve every shape with 9 dimensions on Expert or Master"), goal = 6, counter = true },
            new Title { id = "globetrotter", text = "Globetrotter", color = new Color(0.3f, 0.75f, 0.95f), how = Loc.Mark("Solve mazes with 9 dimensions in 5 different maze skins (not the default)"), goal = 5, counter = true },
            new Title { id = "artcollector", text = "Art Collector", color = new Color(0.96f, 0.64f, 0.58f), effect = Effect.Shimmer, how = Loc.Mark("Solve a maze in 10 different maze skins (not the default)"), goal = 10, counter = true }, // (rose gold)
            new Title { id = "worldtraveler", text = "World Traveler", color = new Color(1f, 0.82f, 0.3f), effect = Effect.Shimmer, how = Loc.Mark("Solve a maze in every maze skin (not the default)"), goal = MazeWorld.MazeSkinNames.Length - 1, counter = true }, // (the goal grows as skins are added)
            new Title { id = "challenger", text = "Challenger", color = new Color(1f, 0.52f, 0.42f), how = Loc.Mark("Solve 10 mazes in a Challenge mode with 9 dimensions"), goal = 10, counter = true },
            new Title { id = "hardcore", text = "Hardcore", color = new Color(0.95f, 0.24f, 0.26f), how = Loc.Mark("Solve 10 mazes in a Hardcore mode with 9 dimensions"), goal = 10, counter = true },
            new Title { id = "keymaster", text = "Keymaster", color = new Color(0.88f, 0.64f, 0.36f), how = Loc.Mark("Solve 25 mazes in a Locked mode with 9 dimensions"), goal = 25, counter = true },
            new Title { id = "unbreakable", text = "Unbreakable", color = new Color(0.7f, 0.84f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Solve a Huge Locked Hardcore Challenge maze on Expert or Master with 9 dimensions"), goal = 1 },
            new Title { id = "speedrunner", text = "Speedrunner", color = new Color(1f, 0.74f, 0.22f), how = Loc.Mark("Solve a Medium Normal maze with a score under 1 minute (time + extra-shift penalty)"), goal = 1 },
            new Title { id = "blitz", text = "Blitz", color = new Color(1f, 0.55f, 0.1f), how = Loc.Mark("Solve a Large Normal maze with 9 dimensions with a score under 2 minutes (time + extra-shift penalty)"), goal = 1 },
            new Title { id = "lightning", text = "Lightning", color = new Color(1f, 0.98f, 0.45f), how = Loc.Mark("Solve a Huge Normal maze with 9 dimensions with a score under 3 minutes (time + extra-shift penalty)"), goal = 1 },
            new Title { id = "minimalist", text = "Minimalist", color = new Color(0.95f, 0.84f, 0.68f), how = Loc.Mark("Solve a Normal maze with 9 dimensions using no more than the fewest shifts it needs"), goal = 1 },
            new Title { id = "perfectionist", text = "Perfectionist", color = new Color(0.6f, 1f, 0.95f), effect = Effect.Shimmer, how = Loc.Mark("Solve a Huge Expert maze with 9 dimensions using no more than the fewest shifts it needs"), goal = 1 },
            new Title { id = "surefooted", text = "Sure-Footed", color = new Color(0.78f, 0.6f, 0.42f), how = Loc.Mark("Solve 10 Master mazes with 9 dimensions without falling through a hole"), goal = 10, counter = true },
            new Title { id = "recordbreaker", text = "Record Breaker", color = new Color(0.95f, 0.3f, 0.55f), how = Loc.Mark("Beat one of your own personal bests 25 times"), goal = 25, counter = true },
            new Title { id = "racer", text = "Racer", color = new Color(0.35f, 1f, 0.6f), how = Loc.Mark("Finish 10 online races"), goal = 10, counter = true },
            new Title { id = "podiumregular", text = "Podium Regular", color = new Color(0.65f, 0.8f, 0.58f), how = Loc.Mark("Finish in the top 3 in 50 ranked online races"), goal = 50, counter = true },
            new Title { id = "champion", text = "Champion", color = new Color(0.66f, 0.38f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Place first in 25 ranked online races"), goal = 25, counter = true },
            new Title { id = "grandchampion", text = "Grand Champion", color = new Color(1f, 0.78f, 0.25f), effect = Effect.Shimmer, how = Loc.Mark("Place first in 100 ranked online races"), goal = 100, counter = true },
            new Title { id = "thehorde", text = "The Horde", color = new Color(0.52f, 0.86f, 0.32f), effect = Effect.Shimmer, how = Loc.Mark("Win an Infected game as a zombie by infecting every survivor (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "moneymoneymoney", text = "Money Money Money", color = new Color(1f, 0.8f, 0.24f), effect = Effect.Glitter, how = Loc.Mark("Win a Coin Rush game with 3 or more real players (not in a private lobby)"), goal = 1 },
            new Title { id = "locksmith", text = "Locksmith", color = new Color(0.86f, 0.66f, 0.28f), effect = Effect.Glitter, how = Loc.Mark("Win a Key Heist game with 3 or more real players (not in a private lobby)"), goal = 1 },
            new Title { id = "dimensionalroyalty", text = "Dimensional Royalty", color = new Color(0.72f, 0.4f, 1f), effect = Effect.Glitter, how = Loc.Mark("Win a King of the Dimension game with 3 or more real players (not in a private lobby)"), goal = 1 },
            new Title { id = "bombproof", text = "Bombproof", color = new Color(1f, 0.5f, 0.2f), effect = Effect.Shimmer, how = Loc.Mark("Win a Hot Potato game with 3 or more real players (not in a private lobby)"), goal = 1 },
            new Title { id = "featherweight", text = "Featherweight", color = new Color(0.62f, 0.86f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Win a Thin Ice game with 3 or more real players (not in a private lobby)"), goal = 1 },
            new Title { id = "lifeoftheparty", text = "Life of the Party", color = new Color(1f, 0.5f, 0.9f), effect = Effect.Confetti, how = Loc.Mark("Win a Party Night (most points after all 5 rounds) with 3 or more real players (not in a private lobby)"), goal = 1 },
            new Title { id = "theseus", text = "Theseus", color = new Color(1f, 0.76f, 0.32f), effect = Effect.Shimmer, how = Loc.Mark("Be the first runner to escape in The Minotaur (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "beastofthelabyrinth", text = "Beast of the Labyrinth", color = new Color(0.88f, 0.26f, 0.18f), effect = Effect.Shimmer, how = Loc.Mark("As the Minotaur, cage every runner with nobody escaping (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "thegreatescape", text = "The Great Escape", color = new Color(0.55f, 0.85f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Escape in a game of The Minotaur where every runner escapes (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "masterofdisguise", text = "Master of Disguise", color = new Color(0.45f, 0.95f, 0.85f), effect = Effect.Echo, how = Loc.Mark("Never be found in a Prop Hunt game (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "trailblazer", text = "Trailblazer", color = new Color(0.3f, 1f, 0.85f), effect = Effect.Shimmer, how = Loc.Mark("Win a Trails game with 3 or more real players (not in a private lobby)"), goal = 1 },
            new Title { id = "lastfoothold", text = "Last Foothold", color = new Color(1f, 0.58f, 0.28f), effect = Effect.Shimmer, how = Loc.Mark("Finish first in a Collapse game with 3 or more real players (not in a private lobby)"), goal = 1 },
            new Title { id = "diamond", text = "Diamond", color = new Color(0.45f, 0.9f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Reach a Diamond rank at any difficulty"), goal = 1 },
            new Title { id = "prismatic", text = "Prismatic", color = new Color(1f, 0.72f, 0.95f), effect = Effect.Prism, how = Loc.Mark("Reach Prism rank at any difficulty"), goal = 1 },
            // Daily challenge (progress shown on the Challenges page).
            new Title { id = "onaroll", text = "On a Roll", color = new Color(0.55f, 0.9f, 1f), how = Loc.Mark("Solve the daily challenge 3 days in a row"), goal = 3, counter = true },
            new Title { id = "weekwarrior", text = "Week Warrior", color = new Color(0.5f, 1f, 0.62f), how = Loc.Mark("Solve the daily challenge 7 days in a row"), goal = 7, counter = true },
            new Title { id = "ironwill", text = "Iron Will", color = new Color(0.72f, 0.78f, 0.9f), effect = Effect.Shimmer, how = Loc.Mark("Solve the daily challenge 30 days in a row"), goal = 30, counter = true },
            new Title { id = "unstoppable", text = "Unstoppable", color = new Color(1f, 0.42f, 0.3f), effect = Effect.Shimmer, how = Loc.Mark("Solve the daily challenge 100 days in a row"), goal = 100, counter = true },
            new Title { id = "regular", text = "Regular", color = new Color(0.9f, 0.82f, 0.62f), how = Loc.Mark("Solve 10 daily challenges"), goal = 10, counter = true },
            new Title { id = "devotee", text = "Devotee", color = new Color(0.95f, 0.6f, 0.85f), how = Loc.Mark("Solve 50 daily challenges"), goal = 50, counter = true },
            new Title { id = "dailylegend", text = "Daily Legend", color = new Color(1f, 0.86f, 0.4f), effect = Effect.Shimmer, how = Loc.Mark("Solve 365 daily challenges"), goal = 365, counter = true },
            new Title { id = "precise", text = "Precise", color = new Color(0.6f, 0.9f, 0.85f), how = Loc.Mark("Solve 5 daily challenges using no more than the fewest shifts"), goal = 5, counter = true },
            new Title { id = "flawless", text = "Flawless", color = new Color(0.45f, 0.95f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Solve 25 daily challenges using no more than the fewest shifts"), goal = 25, counter = true },
            new Title { id = "immaculate", text = "Immaculate", color = new Color(0.95f, 0.97f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Solve 100 daily challenges using no more than the fewest shifts"), goal = 100, counter = true },
            // Monthly challenge: one title per calendar month, for solving all four of that month's mazes.
            new Title { id = "month1", text = "Frostbound", color = new Color(0.7f, 0.88f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a January"), goal = 1 },
            new Title { id = "month2", text = "Heartfire", color = new Color(1f, 0.45f, 0.6f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a February"), goal = 1 },
            new Title { id = "month3", text = "Windrunner", color = new Color(0.6f, 0.95f, 0.75f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a March"), goal = 1 },
            new Title { id = "month4", text = "Rainwalker", color = new Color(0.5f, 0.7f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in an April"), goal = 1 },
            new Title { id = "month5", text = "Bloomkeeper", color = new Color(1f, 0.7f, 0.85f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a May"), goal = 1 },
            new Title { id = "month6", text = "Sunchaser", color = new Color(1f, 0.85f, 0.35f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a June"), goal = 1 },
            new Title { id = "month7", text = "Firebrand", color = new Color(1f, 0.5f, 0.25f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a July"), goal = 1 },
            new Title { id = "month8", text = "Stormcaller", color = new Color(0.65f, 0.6f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in an August"), goal = 1 },
            new Title { id = "month9", text = "Harvest Moon", color = new Color(1f, 0.7f, 0.35f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a September"), goal = 1 },
            new Title { id = "month10", text = "Nightshade", color = new Color(0.72f, 0.48f, 0.95f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in an October"), goal = 1 },
            new Title { id = "month11", text = "Emberfall", color = new Color(0.95f, 0.55f, 0.3f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a November"), goal = 1 },
            new Title { id = "month12", text = "Starfrost", color = new Color(0.82f, 0.9f, 1f), effect = Effect.Shimmer, how = Loc.Mark("Solve all 4 monthly challenge mazes in a December"), goal = 1 },
            // Secrets.
            new Title { id = "sweetheart", text = "Sweetheart", color = new Color(1f, 0.45f, 0.75f), effect = Effect.Pulse, hidden = true, how = Loc.Mark("Solve 25 Heart mazes"), goal = 25, counter = true },
            new Title { id = "nightowl", text = "Night Owl", color = new Color(0.55f, 0.65f, 1f), effect = Effect.Moonlight, hidden = true, how = Loc.Mark("Solve 10 mazes between midnight and 4 a.m."), goal = 10, counter = true },
            new Title { id = "photofinish", text = "Photo Finish", color = new Color(1f, 0.62f, 0.55f), effect = Effect.Flash, hidden = true, how = Loc.Mark("Win a ranked online race by less than 0.1 seconds"), goal = 1 },
            new Title { id = "dejavu", text = "Déjà Vu", color = new Color(0.75f, 0.7f, 1f), effect = Effect.Echo, hidden = true, how = Loc.Mark("Solve the same maze seed 10 times"), goal = 10, counter = true },
            new Title { id = "houdini", text = "Houdini", color = new Color(0.82f, 0.08f, 0.14f), effect = Effect.Velvet, hidden = true, how = Loc.Mark("In a Master Locked run with the key already taken, shift dimensions while standing still, straight onto a hole"), goal = 1 },
            new Title { id = "closeshave", text = "Close Shave", color = new Color(1f, 0.36f, 0.24f), effect = Effect.Flash, hidden = true, how = Loc.Mark("Pass the bomb in Hot Potato with under 1 second left on the fuse (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "neverstill", text = "Never Still", color = new Color(0.78f, 0.94f, 1f), effect = Effect.Shimmer, hidden = true, how = Loc.Mark("Win a Thin Ice game without ever getting the MOVE! warning (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "cleansweep", text = "Clean Sweep", color = new Color(1f, 0.82f, 0.3f), effect = Effect.Confetti, hidden = true, how = Loc.Mark("Win all 5 rounds of a Party Night (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "ariadne", text = "Ariadne", color = new Color(1f, 0.42f, 0.42f), effect = Effect.Glitter, hidden = true, how = Loc.Mark("Free 3 runners in one game of The Minotaur (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "eagleeye", text = "Eagle Eye", color = new Color(1f, 0.86f, 0.42f), effect = Effect.Flash, hidden = true, how = Loc.Mark("Find 3 hiders in one Prop Hunt game without a wrong guess (3 or more real players, not in a private lobby)"), goal = 1 },
            new Title { id = "lastmanstanding", text = "Last Man Standing", color = new Color(0.62f, 0.95f, 0.38f), effect = Effect.Shimmer, hidden = true, how = Loc.Mark("Be the only survivor left when an Infected round's time runs out (3 or more players, not in a private lobby)"), goal = 1 },
            new Title { id = "butterfingers", text = "Butterfingers", color = new Color(1f, 0.85f, 0.45f), effect = Effect.Wobble, hidden = true, how = Loc.Mark("Fall through holes 100 times"), goal = 100, counter = true },
            new Title { id = FounderId, text = "Founder", color = new Color(1f, 0.84f, 0.5f), effect = Effect.Radiant, exclusive = true, how = Loc.Mark("Given to the first 2,500 players to buy the game on Steam"), goal = 1 },
            new Title { id = CreatorId, text = "Dimension Weaver", color = new Color(1f, 0.8f, 0.32f), effect = Effect.Weaver, exclusive = true, how = Loc.Mark("The creator of Lenticular. One of one: no one else can ever wear it"), goal = 1 },
        };

        /// <summary>The daily challenge titles, in the order the Challenges page shows them.</summary>
        public static readonly string[] DailyIds = { "onaroll", "weekwarrior", "ironwill", "unstoppable", "regular", "devotee", "dailylegend", "precise", "flawless", "immaculate" };

        /// <summary>The title for finishing a month's four mazes (month 1-12).</summary>
        public static string MonthlyId(int calendarMonth) => "month" + calendarMonth;

        /// <summary>The title with this id, or false if there's no such title.</summary>
        public static bool TryGet(string id, out Title title) => TryGetListed(id, out title) || TryRank(id, out title);

        static bool TryGetListed(string id, out Title title)
        {
            foreach (var t in All)
                if (t.id == id) { title = t; return true; }
            title = default;
            return false;
        }

        /// <summary>This player's count toward the title (earned at the title's goal).</summary>
        public static int Progress(string id)
        {
            switch (id)
            {
                case "rookie":
                case "wanderer":
                case "pathfinder":
                case "labyrinthine": return PlayerStats.Solved;
                case "centurion": return PlayerStats.SolvedWithDimensions(9);
                case "marathoner": return PlayerStats.Huge9;
                case "dimensionhopper": return (int)System.Math.Min(int.MaxValue, PlayerStats.TotalShifts);
                case "giantslayer": return PlayerStats.SolvedOfSize(MazeSizeOption.Huge);
                case "hardened": return PlayerStats.SolvedNineDimensional(MazeDifficulty.Hard);
                case "expert": return PlayerStats.SolvedNineDimensional(MazeDifficulty.Expert);
                case "master": return PlayerStats.SolvedNineDimensional(MazeDifficulty.Master);
                case "grandmaster": return PlayerStats.HugeMaster9Hardcore;
                case "shifter": return PlayerStats.SolvedWithAtLeast(5);
                case "ninefold": return PlayerStats.SolvedWithDimensions(9);
                case "shapeshifter": return PlayerStats.ShapesSolved;
                case "geometer": return PlayerStats.ShapesExpert9;
                case "globetrotter": return PlayerStats.SkinsSolved9;
                case "artcollector": return PlayerStats.SkinsSolved;
                case "worldtraveler": return PlayerStats.SkinsSolved;
                case "challenger": return PlayerStats.SolvedNineDimensionalInModes(PlayerStats.IsChallenge);
                case "hardcore": return PlayerStats.SolvedNineDimensionalInModes(PlayerStats.IsHardcore);
                case "keymaster": return PlayerStats.SolvedNineDimensionalInModes(PlayerStats.IsLocked);
                case "unbreakable": return PlayerStats.Unbreakable;
                case "speedrunner": return Beat(PlayerStats.BestMediumNormal, 60f);
                case "blitz": return Beat(PlayerStats.BestLargeNormal9, 120f);
                case "lightning": return Beat(PlayerStats.BestHugeNormal9, 180f);
                case "minimalist": return PlayerStats.MinimalNormal9;
                case "perfectionist": return PlayerStats.PerfectHugeExpert9;
                case "surefooted": return PlayerStats.MasterNoFall9;
                case "recordbreaker": return PlayerStats.RecordsBeaten;
                case "racer": return PlayerStats.RacesFinished;
                case "podiumregular": { var (f, s, t) = RankedRating.Podiums(); return f + s + t; }
                case "champion":
                case "grandchampion": return RankedRating.Podiums().firsts; // ranked 1st places (saved with your rating)
                case "diamond": return PeakTier() >= RankTier.Diamond ? 1 : 0;
                case "prismatic": return PeakTier() >= RankTier.Prism ? 1 : 0;
                case "sweetheart": return PlayerStats.SolvedOfShape(MazeShape.Heart);
                case "nightowl": return PlayerStats.NightSolves;
                case "photofinish": return PlayerStats.PhotoFinishes;
                case "dejavu": return PlayerStats.MostSolvesOfOneSeed;
                case "butterfingers": return PlayerStats.Falls;
                case "houdini": return PlayerStats.Houdini;
                case "lastmanstanding": return PlayerStats.LastManStanding;
                case "lastfoothold": return PlayerStats.CollapseWins;
                case "dimensionalroyalty": return PlayerStats.KingWins;
                case "locksmith": return PlayerStats.HeistWins;
                case "moneymoneymoney": return PlayerStats.CoinWins;
                case "thehorde": return PlayerStats.HordeWins;
                case "bombproof": return PlayerStats.PotatoWins;
                case "featherweight": return PlayerStats.IceWins;
                case "lifeoftheparty": return PlayerStats.PartyWins;
                case "closeshave": return PlayerStats.CloseShaves;
                case "neverstill": return PlayerStats.NeverStill;
                case "cleansweep": return PlayerStats.CleanSweeps;
                case "theseus": return PlayerStats.TheseusWins;
                case "masterofdisguise": return PlayerStats.DisguiseWins;
                case "beastofthelabyrinth": return PlayerStats.BeastWins;
                case "eagleeye": return PlayerStats.EagleEyes;
                case "thegreatescape": return PlayerStats.GreatEscapes;
                case "ariadne": return PlayerStats.Ariadnes;
                case "trailblazer": return PlayerStats.TrailWins;
                case FounderId: return IsFounder ? 1 : 0; // the Steam Founder item (the first ~2,500 buyers)
                case CreatorId: return IsCreator ? 1 : 0;   // the game's creator's Steam account only
                case "onaroll":
                case "weekwarrior":
                case "ironwill":
                case "unstoppable": return ChallengeProgress.BestStreak;
                case "regular":
                case "devotee":
                case "dailylegend": return ChallengeProgress.DailiesSolved;
                case "precise":
                case "flawless":
                case "immaculate": return ChallengeProgress.PerfectDays;
                default:
                    if (TryRank(id, out _)) return ChallengeProgress.HasRankTitle(id) ? 1 : 0;
                    if (id != null && id.StartsWith("month") && int.TryParse(id.Substring(5), out int month))
                        return ChallengeProgress.FinishedMonthOf(month) ? 1 : 0;
                    return 0;
            }
        }

        /// <summary>The highest rank tier you've ever reached, at any difficulty.</summary>
        static RankTier PeakTier()
        {
            var best = RankTier.Bronze;
            foreach (MazeDifficulty d in System.Enum.GetValues(typeof(MazeDifficulty)))
            {
                var (tier, _) = RankedRating.RankAt(RankedRating.RankIndex(RankedRating.Peak(d)));
                if (tier > best) best = tier;
            }
            return best;
        }

        /// <summary>1 if a best time (seconds, -1 = none yet) is under the limit, else 0.</summary>
        static int Beat(float best, float limit) => best >= 0f && best < limit ? 1 : 0;

        /// <summary>For the timed titles: your best score so far ("Best score 1:12.400", in the language in use), or "" (other titles, or none yet).</summary>
        public static string BestTimeNote(string id)
        {
            float best = id == "speedrunner" ? PlayerStats.BestMediumNormal
                : id == "blitz" ? PlayerStats.BestLargeNormal9
                : id == "lightning" ? PlayerStats.BestHugeNormal9 : -1f;
            return best < 0f ? "" : Loc.F($"Best score {TimeFormat.Thousandths(best)}");
        }

        /// <summary>Has this player earned the title (by its rule, whatever the testing switch says)?</summary>
        public static bool Earned(string id) => TryGet(id, out var t) && !t.reserved && t.goal > 0 && Progress(id) >= t.goal;

        /// <summary>Can this player wear the title?</summary>
        public static bool IsUnlocked(string id) => TryGet(id, out var t) && !t.reserved && (t.id == CreatorId ? Earned(id) : UnlockAllForTesting || Earned(id)); // (Dimension Weaver: the creator alone, even when testing)

        /// <summary>Can the player see what this title is (not a secret, or a secret they've discovered or earned)?</summary>
        public static bool IsRevealed(string id) => TryGet(id, out var t) && (!t.hidden || PlayerStats.IsRevealed(id) || Earned(id));

        /// <summary>The title you're wearing ("" for none).</summary>
        public static string CurrentId
        {
            get
            {
                if (Demo.On) return ""; // (titles are the full game's)
                string id = PlayerPrefs.GetString(PrefKey, "");
                return IsUnlocked(id) ? id : "";
            }
        }

        /// <summary>Wear a title you've unlocked ("" takes it off).</summary>
        public static void Wear(string id)
        {
            PlayerPrefs.SetString(PrefKey, id == "" || IsUnlocked(id) ? id : "");
            PlayerPrefs.Save();
        }

        /// <summary>
        /// A title another player sent: kept only if it's a real, wearable title (never BOT). A
        /// Founder title also needs their Steam proof to check out (proof = their lobby's Founder
        /// proof; see <see cref="SteamFounder.IsVerified"/>); until it does, they're shown without it.
        /// An earned title needs their Steam achievement for it (<see cref="SteamTitleCheck"/>).
        /// </summary>
        public static string FromNetwork(string id, ulong steamId = 0, string proof = "")
        {
            if (!TryGet(id ?? "", out var t) || t.reserved) return "";
            if (t.id == FounderId && !SteamFounder.IsVerified(steamId, proof)) return "";
            if (t.id == CreatorId && steamId != CreatorSteamId) return "";   // (one of one: only from the creator's own account)
            if (SteamTitleCheck.Check(steamId, t.id) != SteamTitleCheck.Verdict.Yes) return "";   // (an earned title: their Steam achievement must say so)
            return t.id;
        }

        /// <summary>The text to show for a title id ("" for none).</summary>
        public static string Text(string id) => TryGet(id ?? "", out var t) ? t.text : "";

        public static Color ColorOf(string id) => TryGet(id ?? "", out var t) ? t.color : Color.white;

        // ---------------- Drawing ----------------

        /// <summary>
        /// Draw a title's text in its colour, with its effect. The style's text colour, rich-text
        /// setting and alignment are left as they were.
        /// </summary>
        public static void Draw(Rect r, string id, GUIStyle style)
        {
            if (!TryGet(id ?? "", out var t)) return;
            Loc.Keep(t.text); // (a title's name is never translated: every label below draws it as it is)
            var oldColor = style.normal.textColor;
            bool oldRich = style.richText;
            float time = Time.unscaledTime;
            switch (t.effect)
            {
                case Effect.Prism:
                case Effect.Shimmer:
                case Effect.Rainbow:
                    style.richText = true;
                    style.normal.textColor = Color.white;
                    TextFit.Label(r, t.effect == Effect.Prism ? PrismText(t.text, time)
                        : t.effect == Effect.Shimmer ? ShimmerText(t.text, t.color, time)
                        : RainbowText(t.text, time), style, t.text);
                    break;
                case Effect.Echo:
                {
                    // The double image: a faint copy a few pixels off, flickering, behind the title.
                    float flicker = Mathf.PerlinNoise(time * 6f, 0.5f);
                    float jump = Mathf.Repeat(time, 2.7f) < 0.12f ? 2.5f : 0f;   // now and then it jumps further
                    var ghost = t.color; ghost.a = 0.18f + 0.4f * flicker;
                    style.normal.textColor = ghost;
                    TextFit.Label(new Rect(r.x + 3f + jump, r.y - 2f, r.width, r.height), t.text, style);
                    style.normal.textColor = t.color;
                    TextFit.Label(r, t.text, style);
                    break;
                }
                case Effect.Wobble:
                    style.normal.textColor = t.color;
                    WobbleLabel(r, t.text, style, time);
                    break;
                case Effect.Radiant:
                    RadiantLabel(r, t.text, style, time);
                    break;
                case Effect.Weaver:
                    WeaverLabel(r, t.text, style, time);
                    break;
                case Effect.Ranked:
                    RankedLabel(r, t, style, time);
                    break;
                case Effect.Velvet:
                    VelvetLabel(r, t.text, style, time);
                    break;
                case Effect.Glitter:
                case Effect.Confetti:
                    GlitterLabel(r, t, style, time);
                    break;
                default:
                    style.normal.textColor = ColourAt(t, time);
                    TextFit.Label(r, t.text, style);
                    break;
            }
            style.normal.textColor = oldColor;
            style.richText = oldRich;
        }

        /// <summary>The single colour of a title at this moment (for the effects that colour the whole word).</summary>
        static Color ColourAt(Title t, float time)
        {
            switch (t.effect)
            {
                case Effect.Pulse: return PulseColor(time);
                case Effect.Moonlight:
                {
                    // Dim blue, slowly brightening to pale moonlight and fading back (about 5 s round).
                    float glow = 0.5f + 0.5f * Mathf.Sin(time * 1.25f);
                    return Color.Lerp(new Color(0.3f, 0.38f, 0.68f), new Color(0.82f, 0.88f, 1f), glow * glow);
                }
                case Effect.Flash:
                {
                    // Every 3.2 s a camera flash: straight to white, fading back over a quarter second.
                    if (GameSettings.ReduceFlashing) return Color.Lerp(t.color, Color.white, 0.15f); // (Reduce flashing: no flash)
                    float since = Mathf.Repeat(time, 3.2f);
                    return Color.Lerp(t.color, Color.white, Mathf.Exp(-since * 14f));
                }
                default: return t.color;
            }
        }

        /// <summary>
        /// Lay a word out letter by letter where the style would put it (following its alignment),
        /// and call draw(i, rect) for each letter: rect is that letter's label rect, drawn with the
        /// style set to left alignment on the same line. The style is restored afterwards.
        /// </summary>
        static void PerLetter(Rect r, string text, GUIStyle style, System.Action<int, Rect> draw)
        {
            var oldAlign = style.alignment;
            var oldClip = style.clipping;
            float total = style.CalcSize(new GUIContent(text)).x - style.padding.horizontal;
            float x0;
            switch (oldAlign)
            {
                case TextAnchor.UpperCenter: case TextAnchor.MiddleCenter: case TextAnchor.LowerCenter: x0 = r.center.x - total / 2f; break;
                case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: x0 = r.xMax - style.padding.right - total; break;
                default: x0 = r.x + style.padding.left; break;
            }
            style.alignment = oldAlign == TextAnchor.UpperLeft || oldAlign == TextAnchor.UpperCenter || oldAlign == TextAnchor.UpperRight ? TextAnchor.UpperLeft
                : oldAlign == TextAnchor.LowerLeft || oldAlign == TextAnchor.LowerCenter || oldAlign == TextAnchor.LowerRight ? TextAnchor.LowerLeft
                : TextAnchor.MiddleLeft;
            style.clipping = TextClipping.Overflow;
            for (int i = 0; i < text.Length; i++)
            {
                float before = i == 0 ? 0f : style.CalcSize(new GUIContent(text.Substring(0, i))).x - style.padding.horizontal;
                float w = style.CalcSize(new GUIContent(text[i].ToString())).x;
                draw(i, new Rect(x0 + before - style.padding.left, r.y, w + 4f, r.height));
            }
            style.alignment = oldAlign;
            style.clipping = oldClip;
        }

        /// <summary>
        /// Butterfingers: the word drawn letter by letter; every 2.5 s one letter slips down and
        /// bounces back up.
        /// </summary>
        static void WobbleLabel(Rect r, string text, GUIStyle style, float time)
        {
            int cycle = Mathf.FloorToInt(time / 2.5f);
            int slipping = (int)(ClayKit.Hash01(cycle * 31 + 7) * text.Length) % Mathf.Max(1, text.Length);
            float ph = time - cycle * 2.5f;                  // seconds into this cycle
            float drop = ph < 0.6f ? Mathf.Sin(ph / 0.6f * Mathf.PI) * Mathf.Max(3f, style.fontSize * 0.28f) * (1f - ph / 0.6f * 0.4f) : 0f;
            float tilt = ph < 0.6f ? Mathf.Sin(ph / 0.6f * Mathf.PI * 2f) * 0.15f : 0f;
            PerLetter(r, text, style, (i, lr) =>
            {
                if (i == slipping) { lr.y += drop; lr.x += tilt * (lr.width - 4f); }
                TextFit.Label(lr, text[i].ToString(), style);
            });
        }

        // Founder's precious metals, each with a deeper and a brighter tone for a metallic sheen.
        static readonly Color[] MetalDeep =
        {
            new Color(0.86f, 0.6f, 0.16f),   // gold
            new Color(0.6f, 0.68f, 0.8f),    // platinum
            new Color(0.88f, 0.8f, 0.8f),    // pearl
        };
        static readonly Color[] MetalBright =
        {
            new Color(1f, 0.9f, 0.5f),
            new Color(0.9f, 0.95f, 1f),
            new Color(1f, 0.98f, 0.95f),
        };
        const float MetalHold = 2f, MetalFlip = 0.7f;   // each metal shows for 2 s, then the flip to the next takes 0.7 s

        /// <summary>
        /// One letter's colour: the metal it's showing, with a sheen across the word. Between holds
        /// the word flips to the next metal like a lenticular card being tilted: the flip travels
        /// across the word and neighbouring letters (ridges) flip at slightly different moments,
        /// each catching a glint as it turns (glint: 0-1, brightest mid-turn).
        /// </summary>
        static Color MetalColour(int i, int count, float time, out float glint)
        {
            float u = count > 1 ? i / (float)(count - 1) : 0f;
            float cycle = MetalHold + MetalFlip;
            int k = Mathf.FloorToInt(time / cycle);
            float ph = time - k * cycle;
            int from = ((k % 3) + 3) % 3, to = (from + 1) % 3;
            float shown = 0f;
            glint = 0f;
            if (ph > MetalHold)
            {
                float p = (ph - MetalHold) / MetalFlip;                   // 0..1 through the flip
                float local = Mathf.Clamp01(p * 1.7f - u * 0.7f);         // the flip sweeps across the word
                float ridge = i % 2 == 0 ? 0.4f : 0.6f;                   // neighbouring letters turn at different tilts
                shown = Mathf.Clamp01((local - ridge) * 6f + 0.5f);
                glint = 1f - Mathf.Abs(shown * 2f - 1f);                  // brightest mid-turn
            }
            float sheen = 0.5f + 0.5f * Mathf.Sin(u * 4f - time * 1.3f);
            var a = Color.Lerp(MetalDeep[from], MetalBright[from], sheen);
            var b = Color.Lerp(MetalDeep[to], MetalBright[to], sheen);
            return Color.Lerp(Color.Lerp(a, b, shown), Color.white, 0.55f * glint);
        }

        /// <summary>
        /// Founder, unlike any other title: precious metals (gold, platinum, pearl) that hold for 2 s
        /// and then flip to the next like a lenticular card; each letter rides a slow wave over a soft
        /// breathing halo in the same metal, and four-pointed sparkles twinkle into being around it.
        /// </summary>
        static void RadiantLabel(Rect r, string text, GUIStyle style, float time)
        {
            float size = style.fontSize > 0 ? style.fontSize : 14f;
            float amp = Mathf.Max(1.5f, size * 0.12f);
            int n = Mathf.Max(1, text.Length - 1);
            float halo = 0.22f + 0.14f * Mathf.Sin(time * 2f);
            float hx0 = float.MaxValue, hx1 = float.MinValue;   // the word's extent, for the sparkles

            // The halo: each letter drawn soft and wide behind the word, in its own colour.
            PerLetter(r, text, style, (i, lr) =>
            {
                lr.y += Mathf.Sin(time * 2.4f - i * 0.55f) * amp;
                var c = MetalColour(i, text.Length, time, out _); c.a = halo;
                style.normal.textColor = c;
                float o = Mathf.Max(1.2f, size * 0.07f);
                TextFit.Label(new Rect(lr.x - o, lr.y, lr.width, lr.height), text[i].ToString(), style);
                TextFit.Label(new Rect(lr.x + o, lr.y, lr.width, lr.height), text[i].ToString(), style);
                TextFit.Label(new Rect(lr.x, lr.y - o, lr.width, lr.height), text[i].ToString(), style);
                TextFit.Label(new Rect(lr.x, lr.y + o, lr.width, lr.height), text[i].ToString(), style);
                hx0 = Mathf.Min(hx0, lr.x); hx1 = Mathf.Max(hx1, lr.xMax - 4f);
            });
            // The letters themselves.
            PerLetter(r, text, style, (i, lr) =>
            {
                lr.y += Mathf.Sin(time * 2.4f - i * 0.55f) * amp;
                style.normal.textColor = MetalColour(i, text.Length, time, out _);
                TextFit.Label(lr, text[i].ToString(), style);
            });

            // Sparkles: three at a time, each twinkling in and out at its own spot around the word.
            if (Event.current.type != EventType.Repaint || hx1 <= hx0) return;
            float textH = style.CalcSize(new GUIContent(text)).y;
            float cy = style.alignment == TextAnchor.UpperLeft || style.alignment == TextAnchor.UpperCenter || style.alignment == TextAnchor.UpperRight ? r.y + textH / 2f
                : style.alignment == TextAnchor.LowerLeft || style.alignment == TextAnchor.LowerCenter || style.alignment == TextAnchor.LowerRight ? r.yMax - textH / 2f
                : r.center.y;
            var old = GUI.color;
            for (int k = 0; k < 3; k++)
            {
                float life = 1.3f, t = time + k * life / 3f;
                int which = Mathf.FloorToInt(t / life);
                float ph = (t - which * life) / life;                       // 0..1 through this sparkle's life
                float twinkle = Mathf.Sin(ph * Mathf.PI);
                float sx = Mathf.Lerp(hx0 - size * 0.2f, hx1 + size * 0.2f, ClayKit.Hash01(which * 17 + k * 101));
                float sy = cy + (ClayKit.Hash01(which * 29 + k * 7 + 3) - 0.5f) * textH * 1.15f;
                float len = size * (0.22f + 0.18f * ClayKit.Hash01(which * 13 + k)) * twinkle;
                float thick = Mathf.Max(1f, size * 0.05f) * Mathf.Max(0.4f, twinkle);
                var sc = Color.Lerp(Color.white, MetalColour(0, 1, time, out _), 0.35f); sc.a = twinkle;
                GUI.color = sc;
                GUI.DrawTexture(new Rect(sx - len, sy - thick / 2f, len * 2f, thick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(sx - thick / 2f, sy - len, thick, len * 2f), Texture2D.whiteTexture);
                // A bright core.
                GUI.DrawTexture(new Rect(sx - thick, sy - thick, thick * 2f, thick * 2f), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        /// <summary>
        /// Glitter in the title's colour (Dimensional Royalty purple, Locksmith brass): a deep-to-bright
        /// sheen rolling across the word; every letter is full of flakes that catch the light at their
        /// own random moments (a quick flare towards white), and small sparkles keep twinkling in and out over and around it.
        /// </summary>
        static void GlitterLabel(Rect r, Title t, GUIStyle style, float time)
        {
            string text = t.text;
            float size = style.fontSize > 0 ? style.fontSize : 14f;
            var deep = new Color(t.color.r * 0.62f, t.color.g * 0.55f, t.color.b * 0.7f);
            var bright = Color.Lerp(t.color, Color.white, 0.45f);
            var flash = Color.Lerp(t.color, Color.white, 0.85f);           // a flake catching the light
            var sparkle = Color.Lerp(Color.white, t.color, 0.2f);
            int n = Mathf.Max(1, text.Length - 1);
            bool confetti = t.effect == Effect.Confetti;

            // A faint purple halo.
            PerLetter(r, text, style, (i, lr) =>
            {
                var c = t.color; c.a = 0.16f + 0.06f * Mathf.Sin(time * 3f + i);
                style.normal.textColor = c;
                float o = Mathf.Max(1f, size * 0.06f);
                TextFit.Label(new Rect(lr.x - o, lr.y, lr.width, lr.height), text[i].ToString(), style);
                TextFit.Label(new Rect(lr.x + o, lr.y, lr.width, lr.height), text[i].ToString(), style);
            });
            // The letters: the sheen, plus each letter's own glitter flares.
            PerLetter(r, text, style, (i, lr) =>
            {
                float u = i / (float)n;
                if (confetti)
                {
                    // Confetti: each letter its own party colour, drifting along to the next.
                    var pc = ConfettiColour(i * 0.62f + time * 0.55f);
                    deep = new Color(pc.r * 0.7f, pc.g * 0.7f, pc.b * 0.7f);
                    bright = Color.Lerp(pc, Color.white, 0.3f);
                    flash = Color.Lerp(pc, Color.white, 0.85f);
                }
                var c = Color.Lerp(deep, bright, 0.5f + 0.5f * Mathf.Sin(u * 5f - time * 1.6f));
                // Several flakes per letter, each flaring for a moment on its own clock.
                float flare = 0f;
                for (int f = 0; f < 3; f++)
                {
                    float period = 0.7f + 0.9f * ClayKit.Hash01(i * 7 + f * 31);
                    float ph = Mathf.Repeat(time / period + ClayKit.Hash01(i * 13 + f * 5), 1f);
                    flare = Mathf.Max(flare, Mathf.Clamp01(1f - ph * 9f));   // a sharp flash at the start of each cycle
                }
                if (GameSettings.ReduceFlashing) flare *= 0.3f; // (a softer glint)
                style.normal.textColor = Color.Lerp(c, flash, 0.75f * flare);
                TextFit.Label(lr, text[i].ToString(), style);
            });

            // Sparkles: lots of small quick ones.
            if (Event.current.type != EventType.Repaint) return;
            Extent(r, text, style, out float hx0, out float hx1, out float cy, out float textH);
            var old = GUI.color;
            for (int k = 0; k < 6; k++)
            {
                float life = 0.75f, tt = time + k * life / 6f;
                int which = Mathf.FloorToInt(tt / life);
                float ph = (tt - which * life) / life;
                float twinkle = Mathf.Sin(ph * Mathf.PI);
                float sx = Mathf.Lerp(hx0 - size * 0.1f, hx1 + size * 0.1f, ClayKit.Hash01(which * 19 + k * 97 + 5));
                float sy = cy + (ClayKit.Hash01(which * 23 + k * 11 + 1) - 0.5f) * textH * 1.05f;
                float len = size * (0.12f + 0.12f * ClayKit.Hash01(which * 7 + k)) * twinkle;
                float thick = Mathf.Max(1f, size * 0.04f) * Mathf.Max(0.4f, twinkle);
                if (confetti) sparkle = Color.Lerp(Color.white, ConfettiColour(which * 1.7f + k), 0.55f);
                GUI.color = new Color(sparkle.r, sparkle.g, sparkle.b, twinkle);
                GUI.DrawTexture(new Rect(sx - len, sy - thick / 2f, len * 2f, thick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(sx - thick / 2f, sy - len, thick, len * 2f), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        static readonly Color[] ConfettiColours =
        {
            new Color(1f, 0.36f, 0.62f), new Color(1f, 0.78f, 0.25f), new Color(0.4f, 0.9f, 0.5f),
            new Color(0.35f, 0.75f, 1f), new Color(0.75f, 0.5f, 1f), new Color(1f, 0.55f, 0.3f),
        };

        /// <summary>Party colours in a loop: a whole number is one colour, in between blends to the next.</summary>
        static Color ConfettiColour(float at)
        {
            int k = Mathf.FloorToInt(at);
            float f = at - k;
            int n = ConfettiColours.Length;
            var a = ConfettiColours[((k % n) + n) % n];
            var b = ConfettiColours[(((k + 1) % n) + n) % n];
            return Color.Lerp(a, b, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((f - 0.6f) / 0.4f))); // (holds, then blends)
        }

        /// <summary>
        /// Monthly placing titles, in the month title's colour with Founder-style sparkles, grander by tier:
        /// 1 (top 50%) the plain colour, a sparkle now and then; 2 (top 10%) a shimmer sweep and two
        /// sparkles; 3 (top 10) the shimmer, three sparkles and a soft glowing halo; 4 (first place)
        /// Founder's treatment in the month's colour: letters riding a slow wave with a rolling sheen,
        /// a breathing halo and constant sparkles.
        /// </summary>
        static void RankedLabel(Rect r, Title t, GUIStyle style, float time)
        {
            string text = t.text;
            float size = style.fontSize > 0 ? style.fontSize : 14f;
            bool wave = t.tier >= 4;
            float amp = wave ? Mathf.Max(1.5f, size * 0.12f) : 0f;
            var deep = new Color(t.color.r * 0.72f, t.color.g * 0.72f, t.color.b * 0.76f);
            var bright = Color.Lerp(t.color, Color.white, 0.5f);
            int n = Mathf.Max(1, text.Length - 1);

            // The halo: each letter drawn soft and wide behind the word (top 10 and first place).
            if (t.tier >= 3)
            {
                float halo = (wave ? 0.24f : 0.16f) + 0.12f * Mathf.Sin(time * 2f);
                PerLetter(r, text, style, (i, lr) =>
                {
                    lr.y += Mathf.Sin(time * 2.4f - i * 0.55f) * amp;
                    var c = t.color; c.a = halo;
                    style.normal.textColor = c;
                    float o = Mathf.Max(1.2f, size * 0.07f);
                    TextFit.Label(new Rect(lr.x - o, lr.y, lr.width, lr.height), text[i].ToString(), style);
                    TextFit.Label(new Rect(lr.x + o, lr.y, lr.width, lr.height), text[i].ToString(), style);
                    TextFit.Label(new Rect(lr.x, lr.y - o, lr.width, lr.height), text[i].ToString(), style);
                    TextFit.Label(new Rect(lr.x, lr.y + o, lr.width, lr.height), text[i].ToString(), style);
                });
            }

            // The letters.
            if (t.tier <= 1)
            {
                style.normal.textColor = t.color;
                TextFit.Label(r, text, style);
            }
            else if (!wave)
            {
                style.richText = true;
                style.normal.textColor = Color.white;
                TextFit.Label(r, ShimmerText(text, t.color, time), style, text);
                style.richText = false;
            }
            else
            {
                float glintAt = Mathf.Lerp(-0.3f, 1.3f, Mathf.Repeat(time, 2.4f) / 0.8f);
                PerLetter(r, text, style, (i, lr) =>
                {
                    lr.y += Mathf.Sin(time * 2.4f - i * 0.55f) * amp;
                    float u = i / (float)n;
                    var c = Color.Lerp(deep, bright, 0.5f + 0.5f * Mathf.Sin(u * 4f - time * 1.3f));
                    float d = u - glintAt;
                    c = Color.Lerp(c, Color.white, 0.8f * Mathf.Exp(-d * d / 0.012f));
                    style.normal.textColor = c;
                    TextFit.Label(lr, text[i].ToString(), style);
                });
            }

            // Sparkles: more, and more often, with each tier.
            if (Event.current.type != EventType.Repaint) return;
            int count = t.tier;
            float life = t.tier == 1 ? 2.6f : t.tier == 2 ? 1.8f : t.tier == 3 ? 1.4f : 1.2f;
            float duty = t.tier == 1 ? 0.45f : t.tier == 2 ? 0.7f : 1f; // share of each cycle a sparkle shows
            Extent(r, text, style, out float hx0, out float hx1, out float cy, out float textH);
            var sparkleColour = Color.Lerp(Color.white, t.color, 0.35f);
            var old = GUI.color;
            for (int k = 0; k < count; k++)
            {
                float tt = time + k * life / count;
                int which = Mathf.FloorToInt(tt / life);
                float ph = (tt - which * life) / life;
                if (ph > duty) continue;
                float twinkle = Mathf.Sin(ph / duty * Mathf.PI);
                float sx = Mathf.Lerp(hx0 - size * 0.2f, hx1 + size * 0.2f, ClayKit.Hash01(which * 17 + k * 101 + t.tier * 7));
                float sy = cy + (ClayKit.Hash01(which * 29 + k * 7 + 3) - 0.5f) * textH * 1.15f;
                float len = size * (0.22f + 0.18f * ClayKit.Hash01(which * 13 + k)) * twinkle;
                float thick = Mathf.Max(1f, size * 0.05f) * Mathf.Max(0.4f, twinkle);
                sparkleColour.a = twinkle;
                GUI.color = sparkleColour;
                GUI.DrawTexture(new Rect(sx - len, sy - thick / 2f, len * 2f, thick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(sx - thick / 2f, sy - len, thick, len * 2f), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(sx - thick, sy - thick, thick * 2f, thick * 2f), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        // Houdini's 10-second act: fade in, stand, a hole opens, the letters drop through it, 2 s gone.
        const float VelvetCycle = 10f, VelvetFadeIn = 0.6f, VelvetHoleOpens = 6.7f, VelvetDrop = 7f, VelvetGone = 8f;

        static Texture2D s_hole;

        /// <summary>A soft black ellipse with a dark red rim (the trapdoor the word drops through).</summary>
        static Texture2D HoleTexture()
        {
            if (s_hole != null) return s_hole;
            const int w = 64, h = 32;
            s_hole = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "HoudiniHole" };
            var px = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float dx = (x + 0.5f) / w * 2f - 1f, dy = (y + 0.5f) / h * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01((1f - d) * 10f);
                    float rim = Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) * 9f);
                    var c = Color.Lerp(new Color(0.02f, 0.01f, 0.02f), new Color(0.35f, 0.03f, 0.06f), rim);
                    px[y * w + x] = new Color(c.r, c.g, c.b, a);
                }
            s_hole.SetPixels32(px);
            s_hole.Apply();
            return s_hole;
        }

        /// <summary>
        /// Houdini: a red velvet stage curtain, its folds rippling slowly through the letters (deep
        /// crimson in the creases, a soft sheen on the folds) and the word swaying gently like hanging
        /// cloth. Every 10 seconds a trapdoor opens under it and the letters drop through one after
        /// another; it stays gone for 2 seconds, then fades back into existence.
        /// </summary>
        static void VelvetLabel(Rect r, string text, GUIStyle style, float time)
        {
            float size = style.fontSize > 0 ? style.fontSize : 14f;
            float ph = Mathf.Repeat(time, VelvetCycle);
            if (ph >= VelvetGone) return; // vanished (2 s)
            float alpha = Mathf.SmoothStep(0f, 1f, ph / VelvetFadeIn);
            Extent(r, text, style, out float hx0, out float hx1, out float cy, out float textH);
            int n = Mathf.Max(1, text.Length - 1);

            // The trapdoor: opens under the word, closes once the last letter has gone.
            float open = ph < VelvetHoleOpens ? 0f
                : ph < VelvetDrop ? Mathf.SmoothStep(0f, 1f, (ph - VelvetHoleOpens) / (VelvetDrop - VelvetHoleOpens))
                : 1f - Mathf.SmoothStep(0f, 1f, (ph - (VelvetGone - 0.25f)) / 0.25f);
            float holeY = cy + textH * 0.42f;
            if (open > 0.01f && Event.current.type == EventType.Repaint)
            {
                float hw = (hx1 - hx0 + size * 0.6f) * open, hh = textH * 0.34f * open;
                GUI.DrawTexture(new Rect((hx0 + hx1) / 2f - hw / 2f, holeY - hh / 2f, hw, hh), HoleTexture());
            }

            // The letters, cut off at the trapdoor's middle so they disappear into it as they drop.
            var clip = new Rect(hx0 - size * 2f, cy - textH * 2f, hx1 - hx0 + size * 4f, holeY - (cy - textH * 2f));
            GUI.BeginClip(clip);
            PerLetter(r, text, style, (i, lr) =>
            {
                float u = i / (float)n;
                // Folds: a slow ripple running across the curtain, wandering a little as it goes.
                float fold = 0.5f + 0.5f * Mathf.Sin(u * 7.5f - time * 1.1f + 0.9f * Mathf.Sin(time * 0.6f + u * 2.3f));
                var c = Color.Lerp(new Color(0.58f, 0.04f, 0.09f), new Color(0.98f, 0.22f, 0.26f), Mathf.Pow(fold, 1.5f));
                c = Color.Lerp(c, new Color(1f, 0.75f, 0.75f), 0.18f * Mathf.Pow(fold, 6f));
                c.a = alpha;
                style.normal.textColor = c;
                lr.y += Mathf.Sin(time * 1.8f - i * 0.8f) * size * 0.035f; // hanging cloth, swaying
                // The drop: each letter in turn (from the middle out) falls, faster and faster.
                float order = Mathf.Abs(u - 0.5f) * 2f;
                float start = VelvetDrop + order * 0.3f;
                if (ph > start)
                {
                    float dt = (ph - start) / 0.45f;
                    lr.y += dt * dt * textH * 1.6f;
                }
                TextFit.Label(new Rect(lr.x - clip.x, lr.y - clip.y, lr.width, lr.height), text[i].ToString(), style);
            });
            GUI.EndClip();
        }

        /// <summary>Where a word sits when drawn in this rect and style: its left and right edges, middle line and height.</summary>
        // ---------------- Dimension Weaver: one of one ----------------

        /// <summary>The nine dimension colours (the Standard palette as it ships), for the Weaver title and ribbon.</summary>
        public static readonly Color[] WeaverDims =
        {
            new Color(0.85f, 0.15f, 0.15f), new Color(0.15f, 0.35f, 0.90f), new Color(0.15f, 0.70f, 0.25f),
            new Color(0.95f, 0.82f, 0.15f), new Color(0.95f, 0.50f, 0.10f), new Color(0.55f, 0.20f, 0.80f),
            new Color(0.10f, 0.75f, 0.85f), new Color(0.95f, 0.45f, 0.70f), new Color(0.82f, 0.82f, 0.86f),
        };

        /// <summary>
        /// Polished gold as a mirror-bright surface shows it, top to bottom (v 0..1): the sky's reflection at
        /// the top, warm gold down to a dark horizon line just below the middle, then the ground's brighter
        /// reflection rising to the bottom edge. With a tint, the metal takes on that colour (keeping its
        /// light and dark): the same polish in another dimension's colour.
        /// </summary>
        public static Color ReflectiveGold(float v, Color tint = default, float tintAmount = 0f)
        {
            v = Mathf.Clamp01(v);
            Color sky = new Color(1f, 0.98f, 0.86f), light = new Color(1f, 0.87f, 0.44f), mid = new Color(0.9f, 0.62f, 0.16f),
                horizon = new Color(0.34f, 0.19f, 0.04f), deep = new Color(0.66f, 0.42f, 0.1f), ground = new Color(1f, 0.85f, 0.48f);
            Color c = v < 0.12f ? Color.Lerp(sky, light, v / 0.12f)
                : v < 0.47f ? Color.Lerp(light, mid, (v - 0.12f) / 0.35f)
                : v < 0.53f ? Color.Lerp(mid, horizon, (v - 0.47f) / 0.06f)
                : v < 0.63f ? Color.Lerp(horizon, deep, (v - 0.53f) / 0.10f)
                : Color.Lerp(deep, ground, (v - 0.63f) / 0.37f);
            if (tintAmount > 0f)
            {
                float lum = c.r * 0.3f + c.g * 0.55f + c.b * 0.15f;                           // the metal's light and dark, kept
                var tinted = new Color(Mathf.Min(1f, tint.r * lum * 1.45f), Mathf.Min(1f, tint.g * lum * 1.45f), Mathf.Min(1f, tint.b * lum * 1.45f));
                tinted = Color.Lerp(tinted, Color.white, Mathf.Clamp01((lum - 0.78f) * 2.5f)); // (its brightest highlights still go white)
                c = Color.Lerp(c, tinted, Mathf.Clamp01(tintAmount));
            }
            return c;
        }

        /// <summary>
        /// Gold as a solid piece of jewellery: the surface's facing (n: x right, y down, z towards you, unit
        /// length) picks what it reflects (faces turned up catch the bright sky, faces turned down the dark
        /// horizon and the ground), lit from the upper left with a hot white highlight where the surface turns
        /// to the light. v is where on the piece the point is, top to bottom (the flat face's own reflection).
        /// </summary>
        public static Color GoldJewel(Vector3 n, float v)
        {
            var c = ReflectiveGold(Mathf.Clamp01(v + n.y * 0.75f - n.x * 0.15f));
            var light = new Vector3(-0.45f, -0.65f, 0.62f).normalized;
            float diffuse = Mathf.Clamp(0.62f + 0.48f * Vector3.Dot(n, light), 0.35f, 1.15f);
            c = new Color(Mathf.Min(1f, c.r * diffuse), Mathf.Min(1f, c.g * diffuse), Mathf.Min(1f, c.b * diffuse));
            var half = (light + Vector3.forward).normalized;
            float spec = Mathf.Pow(Mathf.Max(0f, Vector3.Dot(n, half)), 48f);
            return Color.Lerp(c, new Color(1f, 0.99f, 0.93f), Mathf.Clamp01(spec * 0.95f));
        }

        static Texture2D s_coin;

        /// <summary>
        /// The 1/1 seal's coin, made once: a domed rim of gold jewellery round a recessed disc of black enamel
        /// (one picture, so the two always share a centre).
        /// </summary>
        static Texture2D Coin()
        {
            if (s_coin != null) return s_coin;
            const int S = 128;
            s_coin = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float dx = (x + 0.5f) / S * 2f - 1f, dy = 1f - (y + 0.5f) / S * 2f;   // dy: down is positive (as on screen)
                    float rr = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01((0.97f - rr) * S * 0.5f);
                    if (alpha <= 0f) { px[y * S + x] = Color.clear; continue; }
                    var dir = rr > 1e-4f ? new Vector2(dx, dy) / rr : Vector2.zero;
                    Color col;
                    const float inner = 0.66f, lip = 0.72f;
                    if (rr > lip)
                    {
                        // The rim: domed, highest in the middle of the ring.
                        float t = Mathf.Clamp((rr - (lip + 0.97f) * 0.5f) / ((0.97f - lip) * 0.5f), -1f, 1f);
                        var n = new Vector3(dir.x * t * 0.85f, dir.y * t * 0.85f, 0f);
                        n.z = Mathf.Sqrt(Mathf.Max(0.05f, 1f - n.x * n.x - n.y * n.y));
                        col = GoldJewel(n, (dy + 1f) * 0.5f);
                    }
                    else if (rr > inner)
                    {
                        // The step down into the enamel: a bevel facing in, in shadow below and catching light above.
                        var n = new Vector3(-dir.x * 0.75f, -dir.y * 0.75f, 0f); n.z = Mathf.Sqrt(1f - 0.75f * 0.75f);
                        col = Color.Lerp(GoldJewel(n, (dy + 1f) * 0.5f), Color.black, 0.25f);
                    }
                    else
                    {
                        // Black enamel, a soft gleam across its upper half.
                        float gleam = Mathf.Clamp01(1f - Mathf.Abs(dy + 0.3f) * 3f) * 0.12f;
                        col = new Color(0.05f + gleam, 0.035f + gleam * 0.9f, 0.03f + gleam * 0.7f);
                    }
                    col.a = alpha;
                    px[y * S + x] = col;
                }
            s_coin.SetPixels(px);
            s_coin.Apply(true, true);
            return s_coin;
        }

        const float WeaverCycle = 3.4f, WeaverSweep = 1.1f;   // a shift every 3.4 s; its lens strips cross the word in 1.1 s
        static GUIStyle s_seal;

        /// <summary>The word in one colour, only where it falls inside clip (screen rect).</summary>
        static void Slice(Rect clip, Rect r, string text, GUIStyle style, Color c)
        {
            if (clip.width <= 0.01f || clip.height <= 0.01f) return;
            style.normal.textColor = c;
            GUI.BeginClip(clip);
            TextFit.Label(new Rect(r.x - clip.x, r.y - clip.y, r.width, r.height), text, style);
            GUI.EndClip();
        }

        /// <summary>
        /// Dimension Weaver, the creator's one of one: the word in mirror-polished gold (graded like a real
        /// reflection, with a bright streak gliding across), outlined dark and haloed in a dimension's colour.
        /// Every 3.4 s the game's shift crosses it: slanted lens strips sweep over the word showing it in the
        /// next dimension's colour, still polished metal, and the halo moves on to that dimension, through all
        /// nine in turn. A small gold "1/1" seal follows the word, and sparkles twinkle in the dimension colours.
        /// </summary>
        static void WeaverLabel(Rect r, string text, GUIStyle style, float time)
        {
            float size = style.fontSize > 0 ? style.fontSize : 14f;
            Extent(r, text, style, out float hx0, out float hx1, out float cy, out float textH);
            int k = Mathf.FloorToInt(time / WeaverCycle);
            float ph = time - k * WeaverCycle;
            Color Dim(int i) => WeaverDims[((i % 9) + 9) % 9];
            var shifting = Dim(k);                                         // this cycle's shift brings this dimension
            var halo = ph < WeaverSweep * 0.55f ? Dim(k - 1) : shifting;   // (the halo moves on as the strips pass the middle)
            bool calm = GameSettings.ReduceFlashing;

            // Small text (a lobby row, a name tag) has only a few pixels of height: the full mirror grading turns
            // muddy there, so it's gentler (the dark horizon lifted towards bright gold) and the keyline lighter.
            float big = Mathf.InverseLerp(12f, 26f, size);
            Color Gold(float v, Color tint = default, float tintAmount = 0f) =>
                Color.Lerp(new Color(1f, 0.84f, 0.4f), ReflectiveGold(v, tint, tintAmount), Mathf.Lerp(0.45f, 1f, big));

            // A soft halo in the dimension's colour, then a thin dark keyline so the gold reads on anything.
            float o1 = Mathf.Max(0.7f, size * 0.05f), o2 = Mathf.Max(1.5f, size * 0.13f);
            style.normal.textColor = new Color(halo.r, halo.g, halo.b, 0.32f + 0.12f * Mathf.Sin(time * 2.2f));
            for (int a = 0; a < 8; a++) { float ang = a * Mathf.PI / 4f; TextFit.Label(new Rect(r.x + Mathf.Cos(ang) * o2, r.y + Mathf.Sin(ang) * o2, r.width, r.height), text, style); }
            style.normal.textColor = new Color(0.06f, 0.035f, 0.01f, Mathf.Lerp(0.4f, 0.6f, big));
            for (int a = 0; a < 8; a++) { float ang = a * Mathf.PI / 4f; TextFit.Label(new Rect(r.x + Mathf.Cos(ang) * o1, r.y + Mathf.Sin(ang) * o1, r.width, r.height), text, style); }

            // Raised like stamped gold jewellery: a shadow cast down and right, the letters' lower-right bevel in
            // deep shadowed gold and their upper-left bevel catching the light (the polished face goes on top).
            float e = Mathf.Max(0.8f, size * 0.075f);
            style.normal.textColor = new Color(0.08f, 0.04f, 0.01f, 0.75f);
            TextFit.Label(new Rect(r.x + e * 1.3f, r.y + e * 1.6f, r.width, r.height), text, style);
            style.normal.textColor = Color.Lerp(new Color(0.42f, 0.24f, 0.05f), new Color(0.75f, 0.52f, 0.16f), 1f - big);
            TextFit.Label(new Rect(r.x + e * 0.6f, r.y + e * 0.75f, r.width, r.height), text, style);
            style.normal.textColor = new Color(1f, 0.97f, 0.84f);
            TextFit.Label(new Rect(r.x - e * 0.55f, r.y - e * 0.65f, r.width, r.height), text, style);

            // The letters in polished gold, a thin band at a time down the glyphs (about the middle 60% of the line).
            float top = cy - textH * 0.3f, bottom = cy + textH * 0.32f;
            var wide = new Rect(Mathf.Min(r.x, hx0) - size, r.y - size, Mathf.Max(r.width, hx1 - hx0) + size * 4f, r.height + size * 2f);
            int bands = Mathf.Clamp(Mathf.RoundToInt((bottom - top) / 1.5f), 4, 12);
            Slice(new Rect(wide.x, wide.y, wide.width, top - wide.y + 0.5f), r, text, style, Gold(0f));
            for (int b = 0; b < bands; b++)
            {
                float y0 = Mathf.Lerp(top, bottom, b / (float)bands), y1 = Mathf.Lerp(top, bottom, (b + 1) / (float)bands);
                Slice(new Rect(wide.x, y0, wide.width, y1 - y0 + 0.5f), r, text, style, Gold((b + 0.5f) / bands));
            }
            Slice(new Rect(wide.x, bottom, wide.width, wide.yMax - bottom), r, text, style, Gold(1f));

            // The reflection: a slanted bright streak (and a thin one behind it) gliding across the gold.
            {
                float gp = Mathf.Repeat(time, 2.6f) / 2.6f;
                float gx = Mathf.Lerp(hx0 - size, hx1 + size * 0.5f, gp), gw = size * 0.32f, a = calm ? 0.28f : 0.6f;
                const int Rows = 5;
                for (int row = 0; row < Rows; row++)
                {
                    float y0 = Mathf.Lerp(wide.y, wide.yMax, row / (float)Rows), y1 = Mathf.Lerp(wide.y, wide.yMax, (row + 1) / (float)Rows);
                    float slant = ((y0 + y1) * 0.5f - cy) * -0.5f;
                    Slice(new Rect(gx + slant, y0, gw, y1 - y0 + 0.5f), r, text, style, new Color(1f, 1f, 0.94f, a));
                    Slice(new Rect(gx + slant - gw * 1.4f, y0, gw * 0.35f, y1 - y0 + 0.5f), r, text, style, new Color(1f, 1f, 0.94f, a * 0.55f));
                }
            }

            // The shift: slanted lens strips sweep across, every other one showing the word in the coming
            // dimension's colour (polished, like the gold), strongest in the middle of the sweep.
            if (ph < WeaverSweep)
            {
                float p = ph / WeaverSweep;
                float zw = size * 2.4f, sw = Mathf.Max(2f, size * 0.16f);
                float zx = Mathf.Lerp(hx0 - zw, hx1 + size * 0.2f, p);
                int strips = Mathf.CeilToInt(zw / sw);
                const int Rows = 4;
                for (int s = 0; s < strips; s += 2)
                {
                    float strength = Mathf.Clamp01((1f - Mathf.Abs((s + 0.5f) / strips * 2f - 1f)) * 1.8f);
                    for (int row = 0; row < Rows; row++)
                    {
                        float y0 = row == 0 ? wide.y : Mathf.Lerp(top, bottom, row / (float)Rows);
                        float y1 = row == Rows - 1 ? wide.yMax : Mathf.Lerp(top, bottom, (row + 1) / (float)Rows);
                        float slant = ((y0 + y1) * 0.5f - cy) * -0.45f;
                        float v = row == 0 ? 0.1f : row == Rows - 1 ? 0.9f : (row + 0.5f) / Rows;
                        Slice(new Rect(zx + s * sw + slant, y0, sw, y1 - y0 + 0.5f), r, text, style, Gold(v, shifting, 0.9f * strength));
                    }
                }
            }

            if (Event.current.type != EventType.Repaint) return;
            var old = GUI.color;

            // The seal: a little coin of gold jewellery after the word (domed rim, black enamel centre, one
            // picture so they share a centre), "1/1" struck on it in gold.
            float d = Mathf.Max(11f, Mathf.Round(size * 1.15f));
            var coin = new Rect(Mathf.Round(hx1 + size * 0.3f), Mathf.Round(cy - d / 2f), d, d);
            GUI.color = new Color(0.05f, 0.03f, 0.01f, 0.6f * old.a);
            GUI.DrawTexture(new Rect(coin.x + d * 0.06f, coin.y + d * 0.09f, d, d), Coin());   // (its shadow)
            GUI.color = old;
            GUI.DrawTexture(coin, Coin());
            if (s_seal == null) s_seal = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow, wordWrap = false, padding = new RectOffset(0, 0, 0, 0), margin = new RectOffset(0, 0, 0, 0) };
            s_seal.font = style.font;
            s_seal.fontSize = Mathf.Max(6, Mathf.RoundToInt(d * 0.34f));
            var label = new Rect(coin.x - d, coin.y, coin.width + 2f * d, coin.height);
            s_seal.normal.textColor = new Color(0f, 0f, 0f, 0.8f * old.a);
            GUI.Label(new Rect(label.x + 0.6f, label.y + 0.7f, label.width, label.height), "1/1", s_seal);
            s_seal.normal.textColor = ReflectiveGold(0.22f);
            GUI.Label(label, "1/1", s_seal);

            // Sparkles in the dimension colours (the one coming in most), twinkling round the word.
            for (int s = 0; s < 4; s++)
            {
                float life = 1.1f, tt = time + s * life / 4f;
                int which = Mathf.FloorToInt(tt / life);
                float tw = Mathf.Sin((tt - which * life) / life * Mathf.PI);
                if (calm) tw *= 0.5f;
                float sx = Mathf.Lerp(hx0 - size * 0.2f, coin.xMax, ClayKit.Hash01(which * 17 + s * 101));
                float sy = cy + (ClayKit.Hash01(which * 29 + s * 7 + 3) - 0.5f) * textH * 1.2f;
                float len = size * (0.2f + 0.15f * ClayKit.Hash01(which * 13 + s)) * tw;
                float thick = Mathf.Max(1f, size * 0.05f) * Mathf.Max(0.4f, tw);
                var sc = Color.Lerp(Color.white, s % 2 == 0 ? halo : Dim(which + s), 0.45f); sc.a = tw * old.a;
                GUI.color = sc;
                GUI.DrawTexture(new Rect(sx - len, sy - thick / 2f, len * 2f, thick), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(sx - thick / 2f, sy - len, thick, len * 2f), Texture2D.whiteTexture);
            }
            GUI.color = old;
        }

        static void Extent(Rect r, string text, GUIStyle style, out float x0, out float x1, out float cy, out float h)
        {
            var size = style.CalcSize(new GUIContent(text));
            float w = size.x - style.padding.horizontal;
            h = size.y;
            switch (style.alignment)
            {
                case TextAnchor.UpperCenter: case TextAnchor.MiddleCenter: case TextAnchor.LowerCenter: x0 = r.center.x - w / 2f; break;
                case TextAnchor.UpperRight: case TextAnchor.MiddleRight: case TextAnchor.LowerRight: x0 = r.xMax - style.padding.right - w; break;
                default: x0 = r.x + style.padding.left; break;
            }
            x1 = x0 + w;
            cy = style.alignment == TextAnchor.UpperLeft || style.alignment == TextAnchor.UpperCenter || style.alignment == TextAnchor.UpperRight ? r.y + h / 2f
               : style.alignment == TextAnchor.LowerLeft || style.alignment == TextAnchor.LowerCenter || style.alignment == TextAnchor.LowerRight ? r.yMax - h / 2f
               : r.center.y;
        }

        /// <summary>
        /// A shimmering metal (Unbreakable's platinum, Champion's purple, Grand Champion's gold...):
        /// letters graded from a deeper to a paler shade of the title's colour (the sheen slowly
        /// rolling along), with a bright white glint sweeping across every 2.4 seconds, like the
        /// Diamond emblem's.
        /// </summary>
        public static string ShimmerText(string text, Color color, float time)
        {
            var deep = new Color(color.r * 0.78f, color.g * 0.78f, color.b * 0.82f);
            var light = Color.Lerp(color, Color.white, 0.45f);
            var sb = new StringBuilder(text.Length * 24);
            int n = Mathf.Max(1, text.Length - 1);
            float ph = Mathf.Repeat(time, 2.4f) / 0.8f;                 // the glint crosses in 0.8 s, then rests
            float glintAt = Mathf.Lerp(-0.3f, 1.3f, ph);
            for (int i = 0; i < text.Length; i++)
            {
                float u = i / (float)n;
                var c = Color.Lerp(deep, light, 0.5f + 0.5f * Mathf.Sin(u * 5f - time * 1.6f));
                if (ph <= 1f)
                {
                    float d = u - glintAt;
                    c = Color.Lerp(c, Color.white, Mathf.Exp(-d * d / 0.012f));
                }
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(c)).Append('>').Append(text[i]).Append("</color>");
            }
            return sb.ToString();
        }

        /// <summary>Prismatic: the whole spectrum flowing through the letters, with a soft sheen riding along it.</summary>
        public static string RainbowText(string text, float time)
        {
            var sb = new StringBuilder(text.Length * 24);
            int n = Mathf.Max(1, text.Length - 1);
            float sheenAt = Mathf.Repeat(time * 0.45f, 1.6f) - 0.3f;
            for (int i = 0; i < text.Length; i++)
            {
                float u = i / (float)n;
                var c = Color.HSVToRGB(Mathf.Repeat(u * 0.75f - time * 0.22f, 1f), 0.62f, 1f);
                float d = u - sheenAt;
                c = Color.Lerp(c, Color.white, 0.5f * Mathf.Exp(-d * d / 0.015f));
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(c)).Append('>').Append(text[i]).Append("</color>");
            }
            return sb.ToString();
        }

        static readonly Color PulsePink = new Color(1f, 0.62f, 0.82f);
        static readonly Color PulseMagenta = new Color(0.95f, 0.12f, 0.72f);

        /// <summary>A heartbeat: pink, beating to magenta twice (lub-dub) every 1.1 seconds.</summary>
        public static Color PulseColor(float time)
        {
            float ph = Mathf.Repeat(time, 1.1f);
            float beat = Mathf.Exp(-(ph - 0.12f) * (ph - 0.12f) / 0.006f) + 0.75f * Mathf.Exp(-(ph - 0.36f) * (ph - 0.36f) / 0.006f);
            return Color.Lerp(PulsePink, PulseMagenta, Mathf.Clamp01(beat));
        }

        static readonly Color PrismA = new Color(1f, 0.38f, 0.86f);  // magenta (the Prism emblem's first image)
        static readonly Color PrismB = new Color(0.3f, 0.92f, 1f);   // cyan (its second image)

        /// <summary>
        /// The lenticular flip in text: every letter is a "ridge" that shows magenta or cyan by the
        /// card's tilt. The flip travels across the word and back (the same timing as the Prism
        /// emblem), with a sheen running along it.
        /// </summary>
        public static string PrismText(string text, float time)
        {
            var sb = new StringBuilder(text.Length * 24);
            int n = Mathf.Max(1, text.Length - 1);
            float sheenAt = 0.5f + 0.6f * Mathf.Cos(time * 1.4f);
            for (int i = 0; i < text.Length; i++)
            {
                char ch = text[i];
                float u = i / (float)n;
                float wave = Mathf.Sin(time * 1.4f - u * 2.2f);
                float edge = Mathf.Clamp01(0.5f + 0.85f * wave);          // share of each ridge showing magenta
                float ridge = i % 2 == 0 ? 0.3f : 0.7f;                    // neighbouring letters flip at different tilts
                float w = Mathf.Clamp01((edge - ridge) * 3f + 0.5f);
                var c = Color.Lerp(PrismB, PrismA, w);
                float sheen = Mathf.Exp(-(u - sheenAt) * (u - sheenAt) / 0.03f);
                c = Color.Lerp(c, Color.white, 0.45f * sheen);
                sb.Append("<color=#").Append(ColorUtility.ToHtmlStringRGB(c)).Append('>');
                sb.Append(ch);
                sb.Append("</color>");
            }
            return sb.ToString();
        }
    }
}
