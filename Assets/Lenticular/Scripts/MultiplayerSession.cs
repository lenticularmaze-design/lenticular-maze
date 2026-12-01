#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>One player in a multiplayer race (you included), as this computer knows them.</summary>
    public class RacePlayer
    {
        public ulong id;
        public string name;
        public Color color;
        public bool isLocal;
        public bool isTest;          // a stand-in opponent added for testing (no network)
        public bool isBot;           // a bot filling an empty place (unranked matchmaking); planned on every computer alike
        public BotRacer.Plan botPlan;
        public string title = "";    // PlayerTitles id ("" none; bots wear "bot")
        // Live position (from their messages, about 10 times a second).
        public bool hasState;
        public Vector2Int cell;
        public int dimension;
        public Cardinal facing;
        // Momentum: where in their step they were at their last message (mid-step, how far, metres a second).
        public bool netMoving;
        public float netProgress, netSpeed;
        // A bot this computer runs: its step under way (Time.time) and its momentum multiplier.
        public float stepStart, stepEnd;
        public float botMult = 1f;
        public int runner = -1;      // their runner skin (RunnerLibrary index), from their messages
        public int builtRunner = -1; // the skin their figure here was built with
        // Result (from lobby data once they finish).
        public bool finished;
        public float time;
        public int shifts, extraShifts;
        public float score;
        public bool verified = true;
        public bool left;            // left the lobby before finishing
        public bool disconnected;    // stopped being heard from (crash, lost connection): last place in ranked
        public bool dnf;             // out of the race: forfeited, AFK, shift limit or out of time
        public string dnfReason = "";
        public float lastHeard;      // when their last position message arrived (unscaled time)
        // Ranked: rating and ranked games going into the race, and the rating after it (NaN until worked out).
        public float rating = RankedRating.Start;
        public int games;
        public float newRating = float.NaN;
        // Infected (Multiplayer Arcade).
        public bool infected;        // a zombie
        public float infectedAt = -1f; // race time they were infected
        public bool patientZero;     // the first zombie (or picked when the zombies were all gone)
        public int infections;       // Infected: survivors this zombie caught this round
        public bool seenInfected;    // (their infection is in the feed already)
        public int ownRunner = -1;   // a bot's own runner (shown again after the round)
        public int coins;            // Coin Rush: coins held (a silver coin is 1, a huge coin 10; 5 points each)
        public float keyHeld;        // Key Heist: seconds they've held the key
        public int lives;            // Trails: lives left (3 to start)
        public int takedowns;        // Trails: crashes into their trail (each grows it by 5)
        public int kingPoints, kingClaims; // King of the Dimension: points, and which zones they've scored from (bits)
        public float botPace = 2.5f; // a bot's pace (Collapse: how many times a perfect run it takes)
        public float outAt = -1f;    // Hot Potato / Thin Ice: race time they were knocked out (-1 still in); The Minotaur: escaped
        // The Minotaur.
        public float cagedAt = -1f;  // race time caged (-1 free)
        public float escapedAt = -1f; // race time they escaped (-1 not)
        public int threads, rescues; // threads held; runners freed with a lever
        public int catches;          // times caught this round (each one makes the cage wait longer)
        public float freedAt = -10f, lastCaughtAt = -1f;
        public int freedSide = -1, freedDim; // the lever that freed them (side, dimension)
        public float doorHoldAt = -1f;       // The Minotaur: opening a door since this race time (-1 not), which dimension and side
        public int doorHoldDim, doorHoldSide;
        public ulong freedBy;
        // Prop Hunt.
        public bool seeker;          // a seeker (from the start, or since they were found)
        public int propIndex = -1;   // a hider's disguise (-1 none)
        public float foundAt = -1f;  // race time they were found (-1 never)
        public int finds, wrongGuesses;
        public int wrongCounted;     // Prop Hunt: wrong guesses that cost score time (made while another seeker existed)
        public ulong foundBy;
        // Infected tracking: a survivor too long on one tile or in one dimension shows on the zombies' maps.
        public int trackReason;      // 0 not tracked, 1 stayed on one tile, 2 stayed in one dimension
        public float trackEndsAt = -1f; // race time the tracking ends (-1: until they move / shift)
        public float stillSince, dimSince; // race time they last changed tile / dimension (host)
        public Vector2Int lastCell;
        public int lastDim;
        public Transform ghost;      // their see-through runner in the maze
        public float walkingUntil;   // their figure keeps its walk going until then (no standing pose between steps)
        public Renderer[] runnerParts;  // its visible parts and lights (switched off while it's on your uncollected key)
        public Light[] runnerLights;
        public bool runnerHidden;
    }

    public enum SessionState { Idle, Searching, Lobby, Racing, Results }

    /// <summary>
    /// Online multiplayer over Steam (no servers of our own): Steam lobbies hold the players and the
    /// match settings; the lobby owner acts as host; positions travel player-to-player through Steam's
    /// networking (which also gets through home routers).
    ///
    /// Matchmaking: search for an open lobby with the same settings (up to 8 players), or create one.
    /// With 2+ players ready, a 60 s countdown runs and the race starts when it ends (it stops if the
    /// count drops to 1, and starts again from 60). Private lobbies: the host creates one (2-8 players),
    /// others join with its 6-letter code or a Steam invite, and the host starts the race.
    ///
    /// The race: everyone gets the same seed and starts together after a 3-2-1. Score = finish time
    /// + a penalty per dimension shift over the minimum (2.5 s Easy down to 0.5 s Master; see
    /// MatchSettings.ShiftPenalty). Finished players can spectate the rest. When
    /// everyone is done the leaderboard shows; after 5 s, Leave or Rematch.
    /// </summary>
    public partial class MultiplayerSession : MonoBehaviour
    {
        public static MultiplayerSession Instance { get; private set; }

        /// <summary>In a lobby or searching (the title screen shows the lobby window).</summary>
        public static bool Active => Instance != null && Instance.State != SessionState.Idle;

        /// <summary>Racing or looking at the results of a race.</summary>
        public static bool InMatch => Instance != null && (Instance.State == SessionState.Racing || Instance.State == SessionState.Results);

        /// <summary>
        /// In a match but no longer playing this round yourself: finished, out (knocked out, out of lives,
        /// caged), or the round's results are up. Your own HUD (the momentum gauge) goes, as your runner does.
        /// </summary>
        public static bool LocalOutOfPlay
        {
            get
            {
                var s = Instance;
                if (s == null || !InMatch) return false;
                if (s.State == SessionState.Results || s._localFinished) return true;
                var me = s.LocalPlayer;
                return me != null && (me.outAt >= 0f || me.left || (s.Settings.IsMinotaur && me.cagedAt >= 0f));
            }
        }

        /// <summary>A match's round is over for everyone and its results are up: the match clock stops.</summary>
        public static bool RoundOver => Instance != null && Instance.State == SessionState.Results;

        public const int CountdownSeconds = 60;
        /// <summary>Multiplayer Arcade lobbies (user's rule): the countdown waits for this many players, and drops to ArcadeFullCountdown seconds once the lobby is full.</summary>
        public const int ArcadeMinPlayers = 4, ArcadeFullCountdown = 15;

        /// <summary>
        /// Multiplayer Arcade's countdown (user's rule): when it ends (server seconds), or -1 for no
        /// countdown. Fewer than ArcadeMinPlayers: none. Otherwise 60 s from when it began, cut to
        /// 15 s from now once the lobby is full (never lengthened again if someone then leaves).
        /// <paramref name="running"/> is the end already set (0 when it isn't counting down).
        /// </summary>
        public static long ArcadeCountdownEnd(int ready, int maxPlayers, long running, long now)
        {
            if (ready < ArcadeMinPlayers) return -1;
            long full = now + ArcadeFullCountdown;
            if (running <= 0) return ready >= maxPlayers ? full : now + CountdownSeconds;
            return ready >= maxPlayers && running > full ? full : running;
        }
        public const int RaceLeadInSeconds = 4;      // from "start" to GO (covers network delay, shows 3-2-1)
        public const float ResultsButtonsDelay = 5f;
        const float SendInterval = 0.1f;             // position updates: 10 a second

        /// <summary>Each player's colour (map dots, figures, leaderboard), by their place in the race.</summary>
        public static readonly Color[] PlayerColors =
        {
            new Color(1f, 0.36f, 0.36f), new Color(0.36f, 0.72f, 1f), new Color(0.42f, 1f, 0.45f), new Color(1f, 0.86f, 0.3f),
            new Color(0.85f, 0.45f, 1f), new Color(1f, 0.6f, 0.2f), new Color(0.3f, 1f, 0.9f), new Color(1f, 0.5f, 0.8f),
        };

        // Lobby data keys. "game" + "v" keep our lobbies apart from every other game using test App ID 480.
        // Bump VersionValue whenever match rules change, so players on different versions never meet
        // (2: difficulty is a match setting, with a per-difficulty shift penalty; 3: ranked / unranked;
        //  4: ranked plays by Challenge rules, and the full map stays shut until GO).
        const string GameKey = "game", GameValue = "lenticular", VersionKey = "v", FullVersion = "public40"; // 40: a perfect-timing boost lasts three tiles, fading over the last two (it was one). 39: momentum keeps a late window at a wall (a turn or shift pressed just after a centre you can't go on from is timed late and keeps its speed). 38: The Minotaur: no 3:00 cage lock, longer cage waits for repeat catches (30/45/60 s), 10:00 rounds, free runners rank above the caged. 37: every dimension of a puzzle maze is its own maze in its own style (MazePuzzle.Generation 2). 36: The Minotaur reworked (7 threads, holds at doors and levers, hunt roar, scent, runner shift block, one lever and door per dimension); 35: momentum turns are timed at the press (the step under way changes speed then); 34: voice rules for King, Heist, Coins (all open) and Thin Ice, Trails, Collapse (in with in, out with out); 33: Prop Hunt voice rules; 32: Minotaur voice rules; 31: Hot Potato voice rules (carrier hears nobody; in with in; out with out); 30: Infected voice rules (each side across dimensions, survivors hear zombies in their dimension); 29: arcade lobbies wait for 4 players, 60 s countdown (15 s when full); 28: finishes carry their round (frnd), so a leftover finish from the last party round is never read as a 0.00 finish; 27: Multiplayer Arcade matchmaking is always Party Night, ranked or unranked; 26: Collapse every 15 s from 0:15, triple shift penalty; 25: voice rules by lobby (ranked: only out of the race; unranked: everyone always; arcade: by dimension); 24: Infected score clocks (up while surviving, down as a zombie, +1:00 a catch, first zombie from 3:00); 23: Infected places zombies by time lasted + 1:00 a catch, Trails collapses from 3:00; 22: Collapse placings include the extra-shift penalty; 21: Prop Hunt unlimited guesses, map dot at full glow, smarter seeker bots; 20: Prop Hunt glow instead of rooting and forced shifts, 5 s shift lock; 19: Hot Potato frenzy from 3:00 (1 s passes), its map rules, Infected Medium or Large, online Party Night rounds roll on by themselves; 18: Trails auto-run (always running, edge costs a life after 2 s, respawn wait); 17: Trails takedowns count +20 s for placing; 16: Trails; 15: Collapse mazes (small areas, goal 4-8 shifts away), collapses every 20 s; 13: Hot Potato, Thin Ice, Party Night; 12: dimension voice chat (its own message channel); 5: ratings are per difficulty; 6: finish window, AFK, forfeit, shift limit; 7: no rules in private lobbies (host finish timer), Hardcore shift limit doubled; 8: unranked picks only the difficulty (maze rolled per race), bots; 9: Multiplayer Arcade (Infected), bots in private lobbies, new shapes; 10: arcade mazes are a separate maze per dimension; 11: arcade mazes are open and fully walkable, Infected always 9 dimensions
        /// <summary>(The demo only ever meets the demo.)</summary>
        static string VersionValue => Demo.On ? "demo" + FullVersion : FullVersion;
        const string KindKey = "kind", KindMatch = "match", KindPrivate = "private", CodeKey = "code", OpenKey = "open";
        const string StateKey = "state", CountdownKey = "countdownEnd", SeedKey = "seed", RoundKey = "round", StartKey = "raceStart", RosterKey = "roster";
        const string StateWaiting = "waiting", StateCountdown = "countdown", StateRacing = "racing", StatePartyNext = "partynext"; // (partynext: online Party Night, the next round starts at CountdownKey)
        // Member data keys.
        const string ReadyKey = "ready", FinishedKey = "fin", TimeKey = "time", ShiftsKey = "shifts", ScoreKey = "score", VerifiedKey = "ver";
        /// <summary>The round a member's finish data belongs to: anything they report counts only when it matches this round (a finish left over from the previous round of a party, before their game has started the next one, is not a finish).</summary>
        const string FinRoundKey = "frnd";
        const string RatingKey = "rating", GamesKey = "games";   // member: ranked rating and ranked games played
        const string LobbyRatingKey = "elo";                     // lobby: average rating (ranked search)

        public SessionState State { get; private set; }
        public bool IsPrivate { get; private set; }
        public bool IsHost { get; private set; }
        public string LobbyCode { get; private set; } = "";
        public MatchSettings Settings { get; private set; }
        /// <summary>A short message for the screens ("Searching…", or what went wrong). In the language in use (translated when it's set).</summary>
        public string Status { get; private set; } = "";
        /// <summary>What went wrong, in the language in use (translated by whoever calls Fail).</summary>
        public string LastError { get; private set; } = "";

        /// <summary>Everyone in the current race, you included, in race order (their colour order).</summary>
        public readonly List<RacePlayer> Players = new List<RacePlayer>();

        /// <summary>Lobby members for the lobby window: name, ready to race, is host, ranked rating (-1 unknown), title id.</summary>
        public readonly List<(string name, bool ready, bool host, int rating, string title)> Members = new List<(string, bool, bool, int, string)>();
        /// <summary>The lobby members' Steam IDs, in the same order as <see cref="Members"/> (voice chat: who to mute).</summary>
        public readonly List<ulong> MemberIds = new List<ulong>();
        public int MaxMembers { get; private set; } = MatchSettings.MatchmakingPlayers;

        /// <summary>Matchmaking: seconds until the match starts (-1 when no countdown is running).</summary>
        public int CountdownLeft { get; private set; } = -1;

        /// <summary>Racing: seconds until GO (counts down through 3-2-1; negative once started).</summary>
        public float RaceCountdown { get; private set; }
        public bool RaceStarted => _started;
        public bool LocalFinished => _localFinished;
        public float ResultsShownFor => State == SessionState.Results ? Time.unscaledTime - _resultsAt : 0f;
        public RacePlayer Spectated => _spectate >= 0 && _spectate < Players.Count ? Players[_spectate] : null;

        // The game scene's maze and home screen, found when first needed: this object is made when the
        // first scene loads, which is the splash (Boot) scene in builds, before the game scene exists.
        MazeWorld _worldRef;
        TitleScreen _titleRef;
        MazeWorld _world => _worldRef != null ? _worldRef : (_worldRef = FindAnyObjectByType<MazeWorld>());
        TitleScreen _title => _titleRef != null ? _titleRef : (_titleRef = FindAnyObjectByType<TitleScreen>());
        int _round;              // the last race round this computer took part in
        long _raceStartAt;       // server time (seconds) of GO
        bool _started, _localFinished;
        float _sendTimer, _hopTimer, _resultsAt;
        int _spectate = -1;
        Transform _cameraTarget;  // the camera's own target, put back after spectating
        Material _ghostMaterialBase;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void CreateAtStartup()
        {
            if (Instance != null) return;
            var go = new GameObject("Multiplayer");
            DontDestroyOnLoad(go);
            Instance = go.AddComponent<MultiplayerSession>();
        }

        void Start()
        {
            SetUpSteam();
            MazeGoal.Fell += OnLocalFell; // (Coin Rush: a fall costs half your coins)
        }

        void Fail(string why)
        {
            LastError = why;
            _errorUntil = Time.unscaledTime + 6f;
            Debug.Log("[Lenticular] Multiplayer: " + why);
            LeaveQuietly();
        }

        float _errorUntil;
        public bool ShowError => !string.IsNullOrEmpty(LastError) && Time.unscaledTime < _errorUntil;
        public static bool ShowingError => Instance != null && Instance.ShowError;

        static string NewLobbyCode()
        {
            // No vowels (or 3/4, which read as E/A), so codes can't spell words; no 0/O or 1/I mix-ups.
            // Anything left that still reads badly ("KKK", "FCK", "88"...) is rolled again.
            const string letters = "BCDFGHJKLMNPQRSTVWXYZ256789";
            var chars = new char[6];
            string code;
            int guard = 0;
            do
            {
                for (int i = 0; i < chars.Length; i++) chars[i] = letters[UnityEngine.Random.Range(0, letters.Length)];
                code = new string(chars);
            } while (!ContentFilter.IsClean(code, isCode: true) && ++guard < 200);
            return code;
        }

        /// <summary>Clean up a typed code: letters and digits only, upper case, at most 6.</summary>
        public static string CleanCode(string typed)
        {
            var sb = new System.Text.StringBuilder();
            foreach (char ch in (typed ?? "").ToUpperInvariant())
                if (char.IsLetterOrDigit(ch) && ch < 128 && sb.Length < 6) sb.Append(ch);
            return sb.ToString();
        }

        // ---------------- Shared time (Steam's server clock, so every player counts down together) ----------------

        long _lastServerSecond = -1;
        float _secondStartedAt;

        /// <summary>
        /// Test hook: a clock to run matches by, in place of Steam's or the PC's. The trailer recorder
        /// steps game time one frame at a time however long each frame takes to draw, so it hands
        /// matches that stepped time; otherwise bots and timers would race ahead of the picture.
        /// Always null in normal play.
        /// </summary>
        internal static Func<double> TestClock;

        // (Play mode can start without reloading scripts: never carry a test clock into the next session.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTestClock() => TestClock = null;

        long ServerNow()
        {
            if (TestClock != null) return (long)Math.Floor(TestClock());
#if !DISABLESTEAMWORKS
            if (SteamService.Ready) return SteamUtils.GetServerRealTime();
#endif
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        }

        /// <summary>Server time with a fraction (the server clock only ticks whole seconds).</summary>
        double ServerNowPrecise()
        {
            if (TestClock != null) return TestClock();
            // Solo arcade: nobody to keep in step with, so a smooth local clock that leaves out time paused.
            if (Solo) return _soloClockBase + (Time.realtimeSinceStartup - _soloClockReal) - SoloPausedTotal;
            long s = ServerNow();
            if (s != _lastServerSecond) { _lastServerSecond = s; _secondStartedAt = Time.unscaledTime; }
            double now = s + Math.Min(0.999, Time.unscaledTime - _secondStartedAt);
            return now;
        }

        // ---------------- Race (shared by both lobby kinds) ----------------

        /// <summary>
        /// The real players in this match (never bots or test stand-ins) go to the top of your recent opponents.
        /// What was played is saved in English (it's a file); TitleScreen.RecentModeText takes it apart to
        /// show it in the language in use, so keep the two in step.
        /// </summary>
        void NoteRecentOpponents(IList<ulong> roster, ulong me)
        {
            var who = new List<(ulong, string)>();
            foreach (ulong id in roster) if (id != me && id > uint.MaxValue) who.Add((id, PlayerName(id)));
            if (who.Count == 0) return;
            var s = Settings;
            string kind = IsPrivate ? "Private" : s.ranked ? "Ranked" : "Unranked";
            string mode = s.party ? $"{kind} Party Night · {MatchSettings.ArcadeName(s.arcade)}"
                : s.IsArcade ? $"{kind} {MatchSettings.ArcadeName(s.arcade)}"
                : $"{kind} race · {GameModes.Label(s.Mode)}";
            RecentOpponents.Note(who, mode);
        }

        /// <summary>Everyone in the roster starts this seed together at server time startAt.</summary>
        void BeginRace(int round, long seed, long startAt, IList<ulong> roster, ulong me, List<BotRacer.Spec> bots = null)
        {
            _round = round;
            _partyRoundPlayed = Settings.party ? PartyRoundData : -1;   // (Party Night: which round this is, fixed for the round and its results)
            _partyAwaitingNext = false;
            _raceStartAt = startAt;
            _started = _localFinished = false;
            _sendTimer = 0f;
            _spectate = -1;
            Players.Clear();
            for (int i = 0; i < roster.Count; i++)
            {
                bool local = roster[i] == me;
                Players.Add(new RacePlayer { id = roster[i], name = PlayerName(roster[i]), color = PlayerColors[i % PlayerColors.Length], isLocal = local,
                    rating = local ? RankedRating.Rating(Settings.difficulty) : RankedRating.Start, games = local ? RankedRating.Games(Settings.difficulty) : 0,
                    title = local ? PlayerTitles.CurrentId : "" });
            }
            _rankApplied = false;
            NoteRecentOpponents(roster, me);

            SetMember(ReadyKey, "0");
            SetMember(FinishedKey, "0");
            SetMember(TimeKey, ""); SetMember(ShiftsKey, ""); SetMember(ScoreKey, ""); SetMember(VerifiedKey, ""); SetMember(DnfKey, "");
            SetMember(FinRoundKey, round.ToString());   // (last: from now on what we report is about this round)

            // The Minotaur and Prop Hunt show everyone the same maze skin (whoever owns it); otherwise your own.
            _world.SetMatchSkin(Settings.IsMinotaur ? MinoSkin : Settings.IsPropHunt ? PropSkinFor(seed) : -1);
            _title.BeginMultiplayerRace(seed, Settings.Mode);
            _world.SetControls(false); // until GO
            State = SessionState.Racing;
            if (!Settings.ranked) AddBots(bots); // (planned on the maze just built)
            _world.goal.noFalls = false;
            if (Settings.IsInfected) InfectedBegin(seed);
            else if (Settings.IsCollapse) CollapseBegin(seed);
            else if (Settings.IsKing) KingBegin(seed);
            else if (Settings.IsHeist) HeistBegin(seed);
            else if (Settings.IsCoins) CoinsBegin(seed);
            else if (Settings.IsPotato) PotatoBegin(seed);
            else if (Settings.IsThinIce) ThinIceBegin(seed);
            else if (Settings.IsMinotaur) MinotaurBegin(seed);
            else if (Settings.IsPropHunt) PropHuntBegin(seed);
            else if (Settings.IsTrails) TrailsBegin(seed);
            PartyRoundBegins();
            CreateGhosts();
        }

        void RaceUpdate()
        {
            RaceCountdown = (float)(_raceStartAt - ServerNowPrecise());
            if (!_started)
            {
                if (RaceCountdown <= 0f)
                {
                    _started = true;
                    if (!TitleScreen.Blocking) _world.SetControls(true);
                    _world.goal.StartClock(); // everyone's clock starts at GO
                    RulesStart();
                }
                else _world.SetControls(false);
            }
            if (_started) RulesUpdate(); // finish window, AFK, shift limit, disconnects
            if (Settings.IsInfected) InfectedUpdate();
            else if (Settings.IsCollapse) CollapseUpdate();
            else if (Settings.IsKing) KingUpdate();
            else if (Settings.IsHeist) HeistUpdate();
            else if (Settings.IsCoins) CoinsUpdate();
            else if (Settings.IsPotato) PotatoUpdate();
            else if (Settings.IsThinIce) ThinIceUpdate();
            else if (Settings.IsMinotaur) MinotaurUpdate();
            else if (Settings.IsPropHunt) PropHuntUpdate();
            else if (Settings.IsTrails) TrailsUpdate();
            else BotsUpdate();
            MomentumResetsUpdate(); // (arcade: caught = your momentum's gone)

            _sendTimer -= Time.unscaledDeltaTime;
            if (_sendTimer <= 0f)
            {
                _sendTimer = SendInterval;
                SendState();
            }

            if (_started && !_localFinished && _world.goal.Solved) LocalFinish();
            if (_localFinished) SpectateUpdate();
            // Knocked out (Hot Potato, Thin Ice): your runner leaves the maze while you watch.
            var meNow = LocalPlayer;
            HideLocalRunner(meNow != null && (meNow.outAt >= 0f || (Settings.IsMinotaur && meNow.cagedAt >= 0f) || PropLocalDisguised));
            if (EveryoneDone()) EnterResults();
        }

        /// <summary>You reached the goal: work out the score and tell everyone.</summary>
        void LocalFinish()
        {
            _localFinished = true;
            var g = _world.goal;
            var me = Players.Find(p => p.isLocal);
            if (me != null)
            {
                me.finished = true;
                me.time = g.Elapsed;
                me.shifts = g.Shifts;
                me.extraShifts = Mathf.Max(0, g.Shifts - g.minShifts);
                me.score = Score(me.time, me.extraShifts); // (Collapse too: extra shifts cost time, user's rule)
                me.verified = g.RunVerified;
                SetMember(TimeKey, me.time.ToString("R", CultureInfo.InvariantCulture));
                SetMember(ShiftsKey, me.shifts.ToString());
                SetMember(ScoreKey, me.score.ToString("R", CultureInfo.InvariantCulture));
                SetMember(VerifiedKey, me.verified ? "1" : "0");
                SetMember(FinishedKey, "1");
            }
            _world.SetControls(false);
            CycleSpectate(1);
        }

        /// <summary>A race score: finish time plus the difficulty's penalty for each shift over the minimum.</summary>
        float Score(float time, int extraShifts) => time + extraShifts * ShiftPenaltyNow;

        /// <summary>What each extra shift costs in this match: the difficulty's penalty (tripled in Collapse).</summary>
        public float ShiftPenaltyNow => Settings.ShiftPenalty() * (Settings.IsCollapse ? CollapsePenaltyScale : 1f);

        /// <summary>Extra shifts from a shift count (everyone races the same maze, so the same minimum).</summary>
        int ExtraShifts(int shifts) => Mathf.Max(0, shifts - _world.goal.minShifts);

        bool EveryoneDone()
        {
            if (Players.Count == 0) return false;
            if (Settings.IsInfected) return _infOver;
            if (Settings.IsKing) return _kingOver;
            if (Settings.IsHeist) return _heistOver;
            if (Settings.IsCoins) return _coinsOver;
            if (Settings.IsPotato) return _potatoOver;
            if (Settings.IsThinIce) return _iceOver;
            if (Settings.IsMinotaur) return _minoOver;
            if (Settings.IsPropHunt) return _propOver;
            if (Settings.IsTrails) return _trOver;
            foreach (var p in Players)
            {
                if (p.isLocal) { if (!_localFinished) return false; }
                else if (!p.finished && !p.left && !p.dnf) return false;
            }
            return true;
        }

        void EnterResults()
        {
            StopSpectating();
            HideLocalRunner(false);
            if (Settings.IsInfected) { InfectedResults(); ApplyLocalRole(); } // (no ratings, podiums or race stats)
            else if (Settings.IsCollapse) CollapseResults();
            else if (Settings.IsKing) KingResults();
            else if (Settings.IsHeist) HeistResults();
            else if (Settings.IsCoins) CoinsResults();
            else if (Settings.IsPotato) PotatoResults();
            else if (Settings.IsThinIce) ThinIceResults();
            else if (Settings.IsMinotaur) MinotaurResults();
            else if (Settings.IsPropHunt) PropHuntResults();
            else if (Settings.IsTrails) TrailsResults();
            else
            {
                ApplyRanked(final: true);
                RecordPodium();
            }
            State = SessionState.Results;
            PartyRoundOver();   // (Party Night: this round's points onto the scoreboard)
            _resultsAt = Time.unscaledTime;
            _partyAwaitingNext = PartyAutoNext;
            if (_partyAwaitingNext) SetMember(ReadyKey, "1"); // (online Party Night: you're in the next round unless you leave)
            foreach (var p in Players) if (p.ghost != null) p.ghost.gameObject.SetActive(false);
        }

        bool _rankApplied;

        /// <summary>
        /// Ranked: work out everyone's new rating from the finishing order, and save yours.
        /// Not finishing (DNF), leaving, or an unverified run counts as last. Disconnected players
        /// (a crash or lost connection) are left out of the maths completely: they keep their
        /// rating, and nobody gains or loses against them. final = the race is over; otherwise
        /// you're leaving early: if you haven't finished you're last, and if you have, anyone still
        /// racing whose clock is already past your score counts as behind you (they can't beat it)
        /// and the rest count as a draw.
        /// </summary>
        void ApplyRanked(bool final)
        {
            if (!Settings.ranked || Settings.IsArcade || _rankApplied || Players.Count < 2) return;   // (ranked arcade: no ELO, only the party's podium)
            var me = Players.Find(p => p.isLocal);
            if (me == null) return;
            _rankApplied = true;

            // Everyone is rated: a player who disconnected counts as last, like any other DNF.
            var rated = Players;
            if (me.disconnected)
            {
                // You lost connection: what you saw of the others since then can't be trusted, so
                // it's the loss saved at GO (last behind everyone).
                ApplyLoss(me);
                return;
            }

            float raceTime = (float)(ServerNowPrecise() - _raceStartAt);
            int n = rated.Count;
            var score = new float[n];
            var outOfIt = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var p = rated[i];
                if (p.finished && p.verified) score[i] = p.score;
                else if (!final && !p.isLocal && !p.finished && !p.left && !p.dnf)
                    score[i] = me.finished && me.verified ? Mathf.Max(raceTime, me.score) : raceTime;
                else outOfIt[i] = true;
            }

            var entries = new RankedRating.Entry[n];
            int inCount = 0;
            for (int i = 0; i < n; i++) if (!outOfIt[i]) inCount++;
            for (int i = 0; i < n; i++)
            {
                int place = inCount + 1; // everyone out of it shares last place
                if (!outOfIt[i])
                {
                    place = 1;
                    for (int j = 0; j < n; j++) if (!outOfIt[j] && score[j] < score[i] - 0.0001f) place++;
                }
                entries[i] = new RankedRating.Entry { rating = rated[i].rating, games = rated[i].games, place = place };
            }

            var updated = RankedRating.Update(entries);
            for (int i = 0; i < n; i++) rated[i].newRating = updated[i];
            // Only the rating for this match's difficulty moves.
            if (RankedRating.Apply(Settings.difficulty, me.newRating, RaceKey())) GlobalBoards.UploadElo(Settings.difficulty);
            ShareRating();
        }

        /// <summary>Your rating if you came last behind everyone else in this race.</summary>
        float LossRating(RacePlayer me)
        {
            var entries = new RankedRating.Entry[Players.Count];
            int mine = 0;
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                if (p == me) mine = i;
                entries[i] = new RankedRating.Entry { rating = p.rating, games = p.games, place = p == me ? 2 : 1 };
            }
            return RankedRating.Update(entries)[mine];
        }

        /// <summary>Score this race as last place for you (you lost connection).</summary>
        void ApplyLoss(RacePlayer me)
        {
            me.newRating = LossRating(me);
            if (RankedRating.Apply(Settings.difficulty, me.newRating, RaceKey())) GlobalBoards.UploadElo(Settings.difficulty);
            ShareRating();
        }

        /// <summary>At GO of a ranked race: save a last-place result, so quitting, crashing or unplugging can't dodge a loss.</summary>
        void SavePendingLoss()
        {
            if (!Settings.ranked || Settings.IsArcade || Players.Count < 2) return;
            var me = Players.Find(p => p.isLocal);
            if (me != null) RankedRating.SetPending(Settings.difficulty, LossRating(me), RaceKey());
        }

        /// <summary>
        /// Ranked races only: a verified 1st, 2nd or 3rd counts toward the Ranked Podiums board
        /// (never last place: see RankedRating.CountsAsPodium).
        /// </summary>
        void RecordPodium()
        {
            var me = Players.Find(p => p.isLocal);
            if (me == null || !me.finished || !me.verified) return;
            int place = 1, humans = 0;
            foreach (var p in Players)
            {
                if (!p.isLocal && p.finished && p.verified && p.score < me.score - 0.0001f) place++;
                if (!p.isLocal && !p.isBot) humans++;
            }
            // Title stats: every online race you finish; wins only in public races.
            PlayerStats.RecordRace(RaceKey(), place, humans, !IsPrivate);
            if (IsPrivate || !Settings.ranked) return;
            if (RankedRating.RecordPodium(place, Players.Count, RaceKey()))
            {
                GlobalBoards.UploadPodiums();
                // A win: by how much over the runner-up (Photo Finish).
                if (place == 1)
                {
                    float second = float.MaxValue;
                    foreach (var p in Players)
                        if (!p.isLocal && p.finished && p.verified) second = Mathf.Min(second, p.score);
                    if (second < float.MaxValue) PlayerStats.RecordRankedWin(second - me.score);
                }
            }
        }

        /// <summary>The finishing order: best score first; then players still racing; then DNFs; then those who left.</summary>
        public List<RacePlayer> Standings()
        {
            if (Settings.IsInfected) return InfectedStandings();
            if (Settings.IsKing) return KingStandings();
            if (Settings.IsHeist) return HeistStandings();
            if (Settings.IsCoins) return CoinsStandings();
            if (Settings.IsPotato || Settings.IsThinIce) return OutStandings();
            if (Settings.IsMinotaur) return MinotaurStandings();
            if (Settings.IsPropHunt) return PropStandings();
            if (Settings.IsTrails) return TrailsStandings();
            var list = new List<RacePlayer>(Players);
            list.Sort((a, b) =>
            {
                int ra = a.finished ? 0 : a.left ? 3 : a.dnf ? 2 : 1, rb = b.finished ? 0 : b.left ? 3 : b.dnf ? 2 : 1;
                if (ra != rb) return ra.CompareTo(rb);
                return a.finished ? a.score.CompareTo(b.score) : 0;
            });
            return list;
        }

        /// <summary>After the leaderboard: stay in the lobby and get ready for another race.</summary>
        public void Rematch()
        {
            if (State != SessionState.Results) return;
            if (Solo) { SoloNextRound(); return; } // solo arcade: straight into the next round, same bots
            _partyAwaitingNext = false;
            ClearRace();
            SetMember(ReadyKey, "1");
            State = SessionState.Lobby;
            _title.ReturnFromMatch();
        }

        /// <summary>Leave the lobby (or race) and go back to the title screen.</summary>
        public void Leave()
        {
            if (State == SessionState.Racing) ApplyRanked(final: false); // quitting a ranked race still counts
            bool wasInMatch = InMatch;
            LeaveQuietly();
            if (wasInMatch) _title.ReturnFromMatch();
        }

        void LeaveQuietly()
        {
            Solo = false;
            _partyRoundPlayed = -1; _partyAwaitingNext = false;
            ResetSoloPause();
            LeaveSteamLobby();
            VoiceStop();
            ClearRace();
            if (_world != null && _world.MatchSkin >= 0) _world.SetMatchSkin(-1, rebuild: true);   // (your own skin back)
            Players.Clear();
            Members.Clear();
            MemberIds.Clear();
            State = SessionState.Idle;
            Status = "";
            LobbyCode = "";
            CountdownLeft = -1;
            IsHost = false;
        }

        void ClearRace()
        {
            StopSpectating();
            DestroyGhosts();
            InfectedCleanup();
            CollapseCleanup();
            KingCleanup();
            HeistCleanup();
            CoinsCleanup();
            PotatoCleanup();
            ThinIceCleanup();
            MinotaurCleanup();
            PropHuntCleanup();
            TrailsCleanup();
            if (_world != null && _world.goal != null) _world.goal.noFalls = false;
            HideLocalRunner(false);
            _started = _localFinished = false;
        }

        bool _localRunnerHidden;

        /// <summary>True while you're watching the others: your marker leaves the maps.</summary>
        public static bool Watching
        {
            get
            {
                var s = Instance;
                if (s == null || !InMatch || s.State != SessionState.Racing) return false;
                if (s.MinoLocalCaged) return true;     // (in a cage: you're not in the maze)
                if (!s._localFinished) return false;
                return s.Spectated != null || (s.LocalPlayer != null && s.LocalPlayer.outAt >= 0f);
            }
        }

        /// <summary>Is the match keeping your own runner out of sight (the camera mustn't show it again)?</summary>
        public static bool LocalRunnerHidden => Instance != null && Instance._localRunnerHidden;

        /// <summary>Hide (or show again) your own runner's figure in the maze.</summary>
        void HideLocalRunner(bool hide)
        {
            if (_localRunnerHidden == hide || _world == null || _world.mover == null) return;
            _localRunnerHidden = hide;
            foreach (var r in _world.mover.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = hide;
        }

        // ---------------- Spectating (after you finish) ----------------

        /// <summary>Watch the next (dir = 1) or previous (dir = -1) player still racing.</summary>
        public void CycleSpectate(int dir)
        {
            var racing = new List<int>();
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                if (!p.isLocal && !p.finished && !p.left && !p.dnf && p.outAt < 0f && (p.hasState || p.isBot)) racing.Add(i);
            }
            if (racing.Count == 0) { StopSpectating(); return; }
            int at = racing.IndexOf(_spectate);
            int next = at < 0 ? (dir >= 0 ? 0 : racing.Count - 1) : ((at + dir) % racing.Count + racing.Count) % racing.Count;
            _spectate = racing[next];

            var cam = _title != null ? _title.followCamera : null;
            var ghost = Players[_spectate].ghost;
            if (cam != null && ghost != null)
            {
                if (_cameraTarget == null) _cameraTarget = cam.target;
                cam.target = ghost;
            }
        }

        void SpectateUpdate()
        {
            var p = Spectated;
            if (p == null || p.finished || p.left || p.dnf || p.outAt >= 0f) { CycleSpectate(1); p = Spectated; }
            if (p == null) return;
            if (!TitleScreen.Blocking)
            {
                if (KeyBindings.WasPressed(GameAction.TurnLeft)) CycleSpectate(-1);
                if (KeyBindings.WasPressed(GameAction.TurnRight)) CycleSpectate(1);
            }
            // Show the dimension they're in.
            if (_world.universes.Current != p.dimension) _world.universes.SnapTo(p.dimension);
        }

        void StopSpectating()
        {
            _spectate = -1;
            var cam = _title != null ? _title.followCamera : null;
            if (cam != null && _cameraTarget != null) cam.target = _cameraTarget;
            _cameraTarget = null;
        }

        // ---------------- Opponents' figures in the maze ----------------

        /// <summary>Opponents' figures are this see-through (0 = invisible, 1 = solid).</summary>
        public const float OpponentAlpha = 0.45f;

        /// <summary>Each opponent gets a figure root; their runner is built on it once their skin is known.</summary>
        void CreateGhosts()
        {
            DestroyGhosts();
            foreach (var p in Players)
            {
                if (p.isLocal) continue;
                var go = new GameObject($"Opponent {p.name}");
                go.layer = _world.mover.gameObject.layer;
                var remote = go.AddComponent<RemoteRunner>();
                remote.alpha = OpponentAlpha;
                remote.moveSpeed = _world.mover.moveSpeed;
                go.SetActive(false);
                p.ghost = go.transform;
                p.builtRunner = -1;
            }
        }

        /// <summary>(Re)build an opponent's figure as a see-through copy of a runner (their skin, or the zombie).</summary>
        void BuildOpponentRunner(RacePlayer p, int runner)
        {
            RemoteRunner.DestroyAvatar(p.ghost.Find("Avatar"));
            int skin = RunnerLibrary.Clean(runner);
            var avatar = RunnerLibrary.Build(skin, p.ghost, p.ghost.gameObject.layer, _world.litShader, _world.watercolorShader, _world.auraShader);
            // (Zombies are more solid: easier to spot coming. The Minotaur is fully solid: user's rule.)
            if (!(Settings.IsMinotaur && skin == MinoRunner))
                RemoteRunner.MakeSeeThrough(avatar, _world.litShader, skin == RunnerLibrary.ZombieIndex ? 0.8f : OpponentAlpha);
            p.builtRunner = runner;
            p.runnerParts = avatar.GetComponentsInChildren<Renderer>(true);
            p.runnerLights = avatar.GetComponentsInChildren<Light>(true);
            p.runnerHidden = false;
        }

        /// <summary>
        /// Locked mazes: is this point inside the tile of your key, while you haven't picked it up?
        /// (The key is your own: it stays until you collect it, whatever opponents do.)
        /// </summary>
        bool OverUncollectedKey(Vector3 position, MazeLayout maze)
        {
            var g = _world.goal;
            if (g == null || !g.locked || g.HasKey || g.keyObject == null || !g.keyObject.gameObject.activeInHierarchy) return false;
            var key = maze.CellCenter(g.keyCell);
            float half = maze.cellSize * 0.5f;
            return Mathf.Abs(position.x - key.x) < half && Mathf.Abs(position.z - key.z) < half;
        }

        /// <summary>Hide or show an opponent's runner (parts and glow) while keeping its name tag.</summary>
        static void SetRunnerHidden(RacePlayer p, bool hide)
        {
            if (p.runnerHidden == hide || p.runnerParts == null) return;
            p.runnerHidden = hide;
            foreach (var r in p.runnerParts) if (r != null) r.enabled = !hide;
            if (p.runnerLights != null) foreach (var l in p.runnerLights) if (l != null) l.enabled = !hide;
        }

        void DestroyGhosts()
        {
            foreach (var p in Players)
                if (p.ghost != null)
                {
                    RemoteRunner.DestroyAvatar(p.ghost.Find("Avatar"));
                    Destroy(p.ghost.gameObject);
                    p.ghost = null;
                    p.builtRunner = -1;
                }
        }

        /// <summary>Figures walk to their player's cell, face their way, and show only in the dimension you're in.</summary>
        void UpdateGhosts()
        {
            var maze = _world.universes.universes[0].maze;
            if (maze == null) return;
            foreach (var p in Players)
            {
                if (p.ghost == null) continue;
                int wantRunner = DisplayRunner(p);
                if (wantRunner >= 0 && wantRunner != p.builtRunner) BuildOpponentRunner(p, wantRunner);
                if (MinoGhost(p)) continue;   // (The Minotaur: caged, standing in their cage)
                if (wantRunner >= 0 && wantRunner != p.builtRunner) BuildOpponentRunner(p, wantRunner);
                bool show = State == SessionState.Racing && p.hasState && p.builtRunner >= 0 && !p.left && !p.finished && !p.dnf
                    && p.outAt < 0f && p.dimension == _world.universes.Current;
                var remote = p.ghost.GetComponent<RemoteRunner>();
                if (p.isBot && p.botPlan != null)
                {
                    UpdateBotGhost(p, maze, remote);
                    show = State == SessionState.Racing && p.builtRunner >= 0 && !p.finished && !p.dnf && p.outAt < 0f && p.dimension == _world.universes.Current;
                    if (p.ghost.gameObject.activeSelf != show) p.ghost.gameObject.SetActive(show);
                    SetRunnerHidden(p, OverUncollectedKey(p.ghost.position, maze) || PropHidesTag(p));   // (Prop Hunt: a hider shows only as their prop)
                    continue;
                }
                if (p.ghost.gameObject.activeSelf != show) p.ghost.gameObject.SetActive(show);

                var target = WorldPositionOf(p, maze); // (mid-step: where they really are, not just the tile they're heading for)
                if ((p.ghost.position - target).sqrMagnitude > 36f || !show)
                {
                    p.ghost.SetPositionAndRotation(target, Quaternion.Euler(0f, p.facing.Yaw(), 0f));
                    remote.IsMoving = false;
                }
                else
                {
                    // Walk at the runners' speed: a real player's figure a little faster (to catch up with
                    // network delay), a bot's at exactly its own pace (it steps on the moment it arrives).
                    float speed = FigureSpeedOf(p); // (momentum: their own speed right now)
                    remote.moveSpeed = speed;
                    p.ghost.position = Vector3.MoveTowards(p.ghost.position, target, speed * (p.isBot ? 1f : 1.2f) * Time.deltaTime);
                    // Still walking, or just arrived with the next step a moment away: keep the stride going
                    // rather than dropping into the standing pose for a frame or two between tiles.
                    bool walking = (p.ghost.position - target).sqrMagnitude > 0.0025f;
                    if (walking) p.walkingUntil = Time.time + 0.18f;
                    remote.IsMoving = walking || Time.time < p.walkingUntil;
                    p.ghost.rotation = Quaternion.RotateTowards(p.ghost.rotation, Quaternion.Euler(0f, p.facing.Yaw(), 0f), 540f * Time.deltaTime);
                }
                // Never drawn over your key while it's still there: the runner hides inside its tile
                // (the name tag stays), and reappears once you've picked the key up.
                SetRunnerHidden(p, OverUncollectedKey(p.ghost.position, maze) || PropHidesTag(p));   // (Prop Hunt: a hider shows only as their prop)
            }
        }

        void Update()
        {
            if (State == SessionState.Idle) return;
            if (SoloPaused && !TitleScreen.Paused) SetSoloPaused(false); // (however the pause ended, the clock runs again)
            SteamUpdate();
            if (State == SessionState.Racing) RaceUpdate();
            if (State == SessionState.Racing || State == SessionState.Results) UpdateGhosts();
            PartyTitlesUpdate();
            VoiceUpdate(); // (after the figures have moved: voices are placed by them)
        }

        void OnDestroy()
        {
            MazeGoal.Fell -= OnLocalFell;
            VoiceStop();
            LeaveSteamLobby();
            ReleaseSendBuffer();
            VoiceRelease();
        }

        // ---------------- Testing without a second player ----------------

        /// <summary>
        /// Test only: add a stand-in opponent to the current race (no network). Set its cell,
        /// dimension and finish from the test; it shows on the maps, as a figure, can be spectated
        /// and appears on the leaderboard like a real player.
        /// </summary>
        public RacePlayer AddTestOpponent(string name)
        {
            var p = new RacePlayer { id = (ulong)(1000 + Players.Count), name = name, color = PlayerColors[Players.Count % PlayerColors.Length], isTest = true, hasState = true,
                runner = Players.Count % RunnerLibrary.Names.Length, rating = RankedRating.Start, games = PlacementDone };
            Players.Add(p);
            DestroyGhosts();
            CreateGhosts();
            return p;
        }

        const int PlacementDone = RankedRating.PlacementGames; // test opponents are past placement

        /// <summary>
        /// Test only: start an unranked race on this seed with bots and no network (no Steam
        /// lobby), as if matchmaking had filled it. Bots get paces around lobbyPace.
        /// </summary>
        public void TestBotRace(int bots, float lobbyPace, int botSeed = 12345, MazeDifficulty difficulty = MazeDifficulty.Normal)
        {
            LeaveQuietly();
            var s = MatchSettings.UnrankedPool(difficulty, new System.Random(botSeed));
            Settings = s;
            long seed = s.NewSeedCode();
            IsPrivate = false;
            var specs = BotRacer.Make(bots, lobbyPace, new System.Random(botSeed), new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
        }

        /// <summary>Test only: make the current race count as ranked (for testing ratings without a ranked lobby).</summary>
        public void TestMakeRanked() { var s = Settings; s.ranked = true; Settings = s; }

        /// <summary>Test only: finish a stand-in opponent with a time and shift count.</summary>
        public void FinishTestOpponent(RacePlayer p, float time, int shifts)
        {
            p.finished = true;
            p.time = time;
            p.shifts = shifts;
            p.extraShifts = ExtraShifts(shifts);
            p.score = Score(time, p.extraShifts);
        }
    }
}
