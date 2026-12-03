using System.Collections;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Start and goal of the maze. Times the run and counts dimension shifts. Reaching the goal
    /// cell shows a "solved" panel; the Restart key restarts from the start pad (in the starting
    /// dimension). On Master, standing on a hole (by walking onto it or shifting into a dimension
    /// where your spot is a hole) drops you through and back to the start; the clock keeps going.
    /// Also draws the top-right stats panel and spins the goal gem.
    /// </summary>
    public class MazeGoal : MonoBehaviour
    {
        public CardinalMover mover;
        public UniverseManager universes;
        [System.NonSerialized] public MazeWorld world; // set by MazeWorld (for size, difficulty, seed)
        public Vector2Int startCell;
        public Vector2Int endCell;
        public Cardinal startFacing = Cardinal.North;
        public int startUniverse;
        public int minShifts;            // fewest shifts the puzzle needs (from the generator)
        public Transform beaconGem;      // spins and bobs above the goal
        [Tooltip("Seconds the fall-through-a-hole animation takes before returning to the start.")]
        public float fallDuration = 0.6f;

        // ---- Locked modes: a plasma field seals the goal until the key has been picked up ----
        [System.NonSerialized] public bool locked;           // set by MazeWorld for each new maze
        [System.NonSerialized] public bool noGoal;           // arcade modes (Infected): no goal to reach, never "solved"
        [System.NonSerialized] public bool barrierUp;        // Key Heist: the plasma barrier seals the goal tile
        [System.NonSerialized] public bool noFalls;          // knocked out of an arcade game (watching): holes no longer drop you
        [System.NonSerialized] public Vector2Int keyCell;
        [System.NonSerialized] public Transform keyObject;   // floating key (built by MazeWorld)
        [System.NonSerialized] public Transform plasmaField; // field around the goal tile
        [System.NonSerialized] public Material plasmaMaterial;
        [Tooltip("Seconds the plasma field takes to sink away once the key is picked up.")]
        public float fieldDropDuration = 0.8f;

        /// <summary>Locked modes: has the key been picked up (so the field is down)?</summary>
        public bool HasKey { get; private set; }

        bool _timing; // the clock starts on the first step, so players can study the maps first
        // The run clock runs on the runner's own clock (CardinalMover.Clock, which the run's recording
        // uses too), from the exact moment it started, not whole frames: so the time shown, the time
        // saved and the recording's time always agree (a run used to come out unverified when they
        // didn't: e.g. the Daily's clock started by zooming out before the first step, or a slow frame
        // at the start). _clockMark: the runner's clock as far as Elapsed has counted.
        double _clockMark;

        /// <summary>Start the run clock at this moment on the runner's clock (and mark it in the recording).</summary>
        void BeginTiming(double at)
        {
            if (_timing || Solved) return;
            _timing = true;
            _clockMark = at;
            RunRecorder.ClockStart(mover, at);
            RecentSeeds.NoteRun(world);   // (the Load Seed window's Recent Seeds list)
        }
        bool _falling;
        float _lastShiftAt = -10f; // when the last dimension shift happened (Houdini)
        bool _shiftedStill;        // ...and whether it was made standing still
        GUIStyle _big, _body, _statLabel, _statValue, _verdict, _button, _heroButton, _keyCaption;
        TitleScreen _title;

        // Run timer and counters, kept scrambled in memory (anticheat: see GuardedFloat).
        readonly GuardedFloat _elapsed = new GuardedFloat();
        readonly GuardedInt _shifts = new GuardedInt(), _falls = new GuardedInt();
        RunGuard _guard;

        public bool Solved { get; private set; }
        public float Elapsed { get => _elapsed.Value; private set => _elapsed.Value = value; }
        public int Shifts { get => _shifts.Value; private set => _shifts.Value = value; }
        public int Falls { get => _falls.Value; private set => _falls.Value = value; }
        public bool Timing => _timing;
        public bool Falling => _falling;


        // ---- Result of the finished run (anticheat and personal best) ----
        /// <summary>Did the finished run pass every anticheat check?</summary>
        public bool RunVerified { get; private set; }
        /// <summary>Why the finished run isn't trusted (empty when verified).</summary>
        public string UnverifiedReason { get; private set; } = "";
        /// <summary>Was the finished run a new personal best for this seed and mode?</summary>
        public bool NewBest { get; private set; }
        /// <summary>The best time for this seed and mode before this run (null if none).</summary>
        public RecordBook.Entry PreviousBest { get; private set; }

        void Start()
        {
            Speedrun.UseWorld(world != null ? world : FindAnyObjectByType<MazeWorld>()); // SPEEDRUN PROTOTYPE (momentum in every solo run)
            // Count the player's shifts (not the title screen's background showcase).
            universes.Changed += _ =>
            {
                if (!Solved && !TitleScreen.IsOpen) Shifts++;
                // A shift always starts the run, even standing on the start (turning there doesn't;
                // walking does). Online, never before GO.
                bool beforeGo = MultiplayerSession.InMatch && MultiplayerSession.Instance != null && !MultiplayerSession.Instance.RaceStarted;
                if (!Solved && !_timing && !TitleScreen.IsOpen && !beforeGo && !Tutorial.Active) BeginTiming(mover.Clock);
                // (Houdini: was this shift made standing still? See Update.)
                _lastShiftAt = Time.time;
                _shiftedStill = !mover.IsMoving;
            };
            // Locked: the goal tile can't be entered while the plasma field is up.
            mover.cellBlocked = c => ((locked && !HasKey) || barrierUp) && c == endCell;
            mover.passedCentre = SpeedrunPassedCentre; // SPEEDRUN PROTOTYPE
        }

        /// <summary>
        /// SPEEDRUN PROTOTYPE: in a speedrun you needn't stop. Running over the key picks it up, and
        /// running into the goal finishes the moment you reach its centre (and stops you there).
        /// </summary>
        bool SpeedrunPassedCentre(Vector2Int cell)
        {
            if (!Speedrun.Momentum || Solved || _falling || TitleScreen.IsOpen) return false;
            var maze = universes.CurrentUniverse.maze;
            if (maze != null && maze.IsHole(cell)) return false; // (a hole: the usual rules)
            if (locked && !HasKey && cell == keyCell) { PickUpKey(); return false; }
            if (cell == endCell && !noGoal) { FinishRun(); return true; }
            return false;
        }

        void Update()
        {
            if (!Solved)
            {
                // Turning and looking at the map don't start the clock; walking and shifting do (see Start).
                if (!_timing && mover.IsMoving && !TitleScreen.IsOpen) BeginTiming(mover.LastStepStart); // (from the moment the first step began)
                // The clock pauses while the title screen is open (but not while falling).
                // (And stops for good once a match's round is over for everyone: its results are up.)
                if (_timing)
                {
                    double now = mover.Clock;
                    if (!TitleScreen.IsOpen && !MultiplayerSession.RoundOver && now > _clockMark) Elapsed += (float)(now - _clockMark);
                    _clockMark = now;
                }
                if (_timing && TitleScreen.IsOpen) RunRecorder.Interrupt(); // SPEEDRUN PROTOTYPE (left to the title mid-run: the recording can't be replayed exactly)

                // Anticheat: check every move, and compare the game clock with real time while it runs.
                if (_guard != null)
                {
                    _guard.Watch();
                    // (In an online race or under Challenge rules the pause menu doesn't stop the clock.)
                    bool pauseKeepsClock = MultiplayerSession.InMatch || (world != null && world.ChallengeRules);
                    if (_timing && (!TitleScreen.Blocking || (pauseKeepsClock && !TitleScreen.IsOpen))) _guard.ClockTick(Time.deltaTime);
                    else _guard.ClockPaused();
                }

                if (!_falling && !mover.IsMoving)
                {
                    var maze = universes.CurrentUniverse.maze;
                    if (maze != null && maze.IsHole(mover.Cell) && !TitleScreen.IsOpen && !noFalls)
                    {
                        // Houdini: a Master Locked run, key in hand, and a shift made standing still
                        // dropped you straight through a hole in the dimension you shifted into.
                        if (HasKey && _shiftedStill && Time.time - _lastShiftAt < 0.25f && world != null && world.LockedRules
                            && world.CurrentDifficulty == MazeDifficulty.Master && !Tutorial.Active && !MultiplayerSession.InMatch)
                            PlayerStats.RecordHoudini();
                        _shiftedStill = false;
                        StartCoroutine(Fall());
                    }
                    else if (locked && !HasKey && mover.Cell == keyCell && !TitleScreen.IsOpen) PickUpKey();
                    else if (mover.Cell == endCell && !noGoal) FinishRun();
                }
            }

            if (beaconGem != null)
            {
                beaconGem.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
                var p = beaconGem.localPosition;
                p.y = 4.6f + 0.25f * Mathf.Sin(Time.time * 2f);
                beaconGem.localPosition = p;
            }

            // The key spins and bobs; the plasma field crackles (flickering brightness).
            if (keyObject != null && keyObject.gameObject.activeSelf)
            {
                keyObject.Rotate(0f, 120f * Time.deltaTime, 0f, Space.World);
                var k = keyObject.localPosition;
                k.y = 1.5f + 0.2f * Mathf.Sin(Time.time * 2.5f);
                keyObject.localPosition = k;
            }
            if (plasmaMaterial != null)
            {
                float crackle = 0.85f + 0.3f * Mathf.Sin(Time.time * 7f) + 0.25f * (Mathf.PerlinNoise(Time.time * 9f, 0.3f) - 0.5f);
                plasmaMaterial.SetFloat("_Intensity", crackle);
            }

            // No restarting in Challenge modes or online races. The Daily maze is the exception (it has no
            // limit on tries): hold the Restart key 1 s to start it again (a controller's View hold
            // already takes 1 s), so a stray tap never throws a run away.
            bool daily = world != null && world.ActiveChallenge != null && world.ActiveChallenge.kind == ChallengeKind.Daily && !MultiplayerSession.InMatch;
            bool challenge = (world != null && world.ChallengeRules) || MultiplayerSession.InMatch;
            bool can = !TitleScreen.Blocking && !_falling && !Tutorial.Active;
            if (daily)
            {
                bool keys = can && KeyBindings.KeysHeld(GameAction.Restart);
                if (!KeyBindings.KeysHeld(GameAction.Restart)) _restartNeedsRelease = false;
                if (_restartNeedsRelease) keys = false;   // (one restart per hold: let go to do it again)
                if (!keys) _restartKeySince = -1f;
                else if (_restartKeySince < 0f) _restartKeySince = Time.unscaledTime;
                KeyRestartHold = _restartKeySince < 0f ? -1f : Mathf.Clamp01((Time.unscaledTime - _restartKeySince) / PadInput.RestartHoldSeconds);
                bool padDone = PadInput.Held(GameAction.Restart);   // (true on the frame the 1 s View hold completes)
                if (can && (KeyRestartHold >= 1f || padDone))
                {
                    _restartKeySince = -1f; KeyRestartHold = -1f; _restartNeedsRelease = true;
                    ChallengeProgress.StartDaily(world.ActiveChallenge);   // (another run today)
                    ChallengeProgress.ClearResult();
                    Restart();
                }
            }
            else
            {
                KeyRestartHold = -1f;
                if (KeyBindings.WasPressed(GameAction.Restart) && can && !challenge) Restart();
            }
        }

        float _restartKeySince = -1f;
        bool _restartNeedsRelease;
        /// <summary>Daily maze: how far through holding the Restart key (0..1), or -1 when it isn't held (for the hold bar).</summary>
        public static float KeyRestartHold { get; private set; } = -1f;

        /// <summary>Can this run be restarted right now with a hold (the Daily maze), for the hold bar?</summary>
        public bool HoldRestartsDaily => world != null && world.ActiveChallenge != null && world.ActiveChallenge.kind == ChallengeKind.Daily && !MultiplayerSession.InMatch;

        /// <summary>Start the run clock now, if it hasn't started (Challenge: opening the full map does this).</summary>
        public void StartClock()
        {
            if (!Solved) BeginTiming(mover.Clock);
        }

        /// <summary>Drop through the hole, then reappear at the start. The clock keeps running.</summary>
        /// <summary>
        /// Fall through the hole you're on now (Thin Ice: your tile went before you were fully off it).
        /// Doesn't wait for the usual standing check, which a held walk key could skip by stepping on first.
        /// </summary>
        public void FallThroughHere()
        {
            if (_falling || noFalls || TitleScreen.IsOpen) return;
            var maze = universes.CurrentUniverse.maze;
            if (maze == null || !maze.IsHole(mover.Cell)) return;
            StartCoroutine(Fall());
        }

        IEnumerator Fall()
        {
            _falling = true;
            Falls++;
            Fell?.Invoke();
            if (world != null && !TitleScreen.IsOpen && !Tutorial.Active && !MultiplayerSession.InArcade) PlayerStats.RecordFall(); // (arcade modes record nothing)
            mover.inputEnabled = false;


            var from = mover.transform.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / fallDuration)
            {
                // Accelerating drop, shrinking slightly as it falls away.
                float e = t * t;
                mover.transform.position = from + Vector3.down * (6f * e);
                mover.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, e);
                yield return null;
            }

            mover.transform.localScale = Vector3.one;
            universes.SnapTo(startUniverse);
            _guard?.AllowTeleport(); // back to the start is expected, not a cheat
            mover.ResetTo(startCell, startFacing);
            mover.inputEnabled = !TitleScreen.Blocking && (world == null || !world.MenuOpen);
            _falling = false;
        }

        /// <summary>
        /// Collapse: the floor gives way (your dimension collapsed, or you were cut off from the goal):
        /// drop, then reappear at the start in this dimension. The clock keeps running. Not a fall
        /// through a hole, so it doesn't count toward the falls stats.
        /// </summary>
        public void DropToStart(int universe)
        {
            if (_falling || Solved) return;
            StartCoroutine(Drop(universe));
        }

        IEnumerator Drop(int universe)
        {
            _falling = true;
            mover.inputEnabled = false;
            var from = mover.transform.position;
            for (float t = 0f; t < 1f; t += Time.deltaTime / fallDuration)
            {
                float e = t * t;
                mover.transform.position = from + Vector3.down * (6f * e);
                mover.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.6f, e);
                yield return null;
            }
            mover.transform.localScale = Vector3.one;
            universes.SnapTo(universe);
            _guard?.AllowTeleport();
            mover.ResetTo(startCell, startFacing);
            mover.inputEnabled = !TitleScreen.Blocking && (world == null || !world.MenuOpen);
            _falling = false;
        }

        /// <summary>
        /// The goal is reached: run the final anticheat checks, then (if the run is trusted) record it
        /// as a personal best for this seed and mode. Untrusted runs still finish, marked unverified.
        /// </summary>
        void FinishRun()
        {
            Solved = true;
            bool inPlay = world != null && !TitleScreen.IsOpen;
            bool tampered = _elapsed.Tampered || _shifts.Tampered || _falls.Tampered;
            // The time stops the moment the runner reached the goal (its arrival on the runner's clock),
            // not at the end of the frame that noticed: exactly what the recording says.
            if (_timing && !tampered && mover.LastArrival > 0) Elapsed = Mathf.Max(0f, Elapsed + (float)(mover.LastArrival - _clockMark));
            _clockMark = mover.LastArrival;
            float time = Elapsed;
            if (_guard != null)
            {
                _guard.Finish(time, tampered, locked && !HasKey);
                // A real solve walks at least the straight-line distance from start to goal, and
                // shifts at least as often as the maze's shortest solution needs.
                int distance = Mathf.Abs(endCell.x - startCell.x) + Mathf.Abs(endCell.y - startCell.y);
                if (_guard.Steps < distance) _guard.Fail(Loc.T("reached the goal without walking there"));
                if (Shifts < minShifts) _guard.Fail(Loc.T("fewer dimension shifts than the maze needs"));
            }
            // SPEEDRUN PROTOTYPE: replay the run's recording through the maze and the momentum rules.
            // A run whose recording doesn't reproduce itself (speeds it never earned, steps through
            // walls, a runner faster than its own steps) isn't verified.
            LastReplay = null;
            if (Speedrun.Recording && RunRecorder.Current != null && _guard != null)
            {
                RunRecorder.Finish(mover, mover.LastArrival, time);
                var layouts = new MazeLayout[universes.ActiveCount];
                for (int i = 0; i < layouts.Length; i++) layouts[i] = universes.universes[i].maze;
                LastReplay = new RunReplay(RunRecorder.Current, layouts, endCell);
                if (!LastReplay.Ok && !RunRecorder.Current.interrupted) _guard.Fail(Loc.F($"replay doesn't match: {LastReplay.Reason}"));
            }
            RunVerified = _guard != null && _guard.Verified;
            UnverifiedReason = _guard == null ? Loc.T("not watched") : string.Join(", ", _guard.Reasons);
            // (Into the log, so an unexpected unverified run can be looked into afterwards.)
            if (!RunVerified) Debug.Log($"[Lenticular] Unverified run ({time:0.000} s, {Shifts} shifts): {UnverifiedReason}");
            NewBest = false;
            PreviousBest = null;
            if (WebEdition.On) return;   // (the web: nothing about a run is kept: no records, stats or titles)
            if (!inPlay || Tutorial.Active) return; // (the tutorial maze isn't a record)
            if (MultiplayerSession.InArcade) return; // (Multiplayer Arcade: just for fun, nothing is recorded)
            // SPEEDRUN PROTOTYPE: speedruns keep their own best per seed, never the normal records, titles or stats.
            if (Speedrun.Active)
            {
                NewBest = Speedrun.Finish(time, Shifts, minShifts, RunVerified, LastReplay, out var previous);
                if (previous != null) PreviousBest = new RecordBook.Entry { seed = world.CurrentSeedCode, mode = (int)world.CurrentMode, time = previous.time, shifts = previous.shifts, minShifts = minShifts, scored = 1 };
                return;
            }

            // Daily and Monthly challenges: never in the personal records (that would give the seed
            // away). A verified solve counts for the challenge and the lifetime stats (without the seed).
            var challenge = world.ActiveChallenge;
            if (challenge != null)
            {
                ChallengeProgress.ClearResult();
                if (RunVerified)
                {
                    ChallengeProgress.RecordSolve(challenge, time, Shifts, minShifts);
                    PlayerStats.RecordSolve(world.CurrentSeedCode, world.CurrentMode, challenge.Score(time, Shifts, minShifts), Shifts, minShifts, world.MazeSkinIndex, Falls, rememberSeed: false); // (stats and titles go by the challenge score)
                }
                return;
            }

            // The demo keeps records of its own mazes only; a random maze just counts in the stats.
            if (!Demo.KeepsRecords(world.CurrentSeedCode))
            {
                if (RunVerified) PlayerStats.RecordSolve(world.CurrentSeedCode, world.CurrentMode, MatchSettings.SoloScore(time, Shifts, minShifts, world.CurrentDifficulty), Shifts, minShifts, world.MazeSkinIndex, Falls);
                return;
            }

            var best = RecordBook.Best(world.CurrentSeedCode, world.CurrentMode);
            if (best != null) PreviousBest = best.Copy();
            if (RunVerified)
            {
                NewBest = RecordBook.Submit(world.CurrentSeedCode, world.CurrentMode, time, Shifts, minShifts);
                // SPEEDRUN PROTOTYPE: a new record keeps its run as its ghost (none if it couldn't be replayed).
                if (NewBest) RecordBook.SaveGhost(world.CurrentSeedCode, world.CurrentMode, LastReplay != null && LastReplay.Ok ? LastReplay.Log : null);
                if (NewBest) RecordsShare.MarkChanged(); // (your shared records on Steam get the new one)
                PlayerStats.RecordSolve(world.CurrentSeedCode, world.CurrentMode, MatchSettings.SoloScore(time, Shifts, minShifts, world.CurrentDifficulty), Shifts, minShifts, world.MazeSkinIndex, Falls); // (stats and titles go by the solo score)
                if (NewBest && PreviousBest != null) PlayerStats.RecordBeaten(); // beat your own best (not a first time)
            }
        }

        /// <summary>Locked: take the key; the plasma field around the goal sinks away.</summary>
        void PickUpKey()
        {
            HasKey = true;
            if (keyObject != null) keyObject.gameObject.SetActive(false);
            if (plasmaField != null) StartCoroutine(LowerField());
            if (world != null && world.hud != null) world.hud.RefreshMaps(); // the key leaves the map
        }

        /// <summary>The field (its pivot is on the floor) sinks away into the ground, then switches off.</summary>
        IEnumerator LowerField()
        {
            for (float t = 0f; t < 1f; t += Time.deltaTime / fieldDropDuration)
            {
                plasmaField.localScale = new Vector3(1f, 1f - t * t, 1f);
                yield return null;
            }
            plasmaField.gameObject.SetActive(false);
            plasmaField.localScale = Vector3.one;
        }

        /// <summary>Locked: the key back in place and the field up (or both hidden in other modes).</summary>
        void ResetLock()
        {
            bool keyWasTaken = HasKey;
            HasKey = false;
            if (keyWasTaken && world != null && world.hud != null) world.hud.RefreshMaps(); // the key is back on the map
            if (keyObject != null) keyObject.gameObject.SetActive(locked);
            if (plasmaField != null)
            {
                plasmaField.localScale = Vector3.one;
                plasmaField.gameObject.SetActive(locked);
            }
        }

        /// <summary>You fell through a hole (Coin Rush: it costs half your coins).</summary>
        public static event System.Action Fell;

        /// <summary>A run is starting from scratch: a new maze, or restarting this one (not resuming a paused game).</summary>
        public static event System.Action RunStarted;

        public void Restart()
        {
            RunStarted?.Invoke(); // (e.g. the camera starts every run zoomed all the way in)
            StopAllCoroutines();
            ResetLock();
            _falling = false;
            mover.transform.localScale = Vector3.one;
            universes.SnapTo(startUniverse);
            mover.ResetTo(startCell, startFacing);
            Shifts = 0;
            Falls = 0;
            Solved = false;
            _timing = false;
            Elapsed = 0f;
            RunVerified = false;
            UnverifiedReason = "";
            NewBest = false;
            PreviousBest = null;
            LastReplay = null; // SPEEDRUN PROTOTYPE
            _guard = new RunGuard(world, this, mover); // a fresh watch for the new run
        }

        static string Clock(float t) => $"{(int)(t / 60f)}:{t % 60f:00.0}";

        /// <summary>SPEEDRUN PROTOTYPE: the finished run's recording, replayed (null if it wasn't recorded).</summary>
        public RunReplay LastReplay { get; private set; }

        /// <summary>Is this run scored as a solo run (time plus the solo shift penalty)? Not online, not the arcade, not a challenge, not the tutorial.</summary>
        bool SoloScored => world != null && !MultiplayerSession.InMatch && !MultiplayerSession.InArcade && world.CurrentArcade == ArcadeMode.None
                           && !world.SecretSeed && !world.ChallengeRules && !Tutorial.Active && !noGoal;

        float SoloPenalty => world != null ? MatchSettings.SoloShiftPenalty(world.CurrentDifficulty) : 0f;

        /// <summary>This run's solo score so far: the time plus the solo penalty for each shift over the fewest.</summary>
        public float SoloScore => world != null ? MatchSettings.SoloScore(Elapsed, Shifts, minShifts, world.CurrentDifficulty) : Elapsed;

        void OnGUI() => PadNav.Run(this, DrawGui); // (the solved panel's buttons work with a controller too)

        void DrawGui()
        {
            UiScale.Begin();
            if (TitleScreen.IsOpen || MazeHud.HiddenForCapture) return;
            InitStyles();

            // The full map covers the stats panel (it would sit over the top-right map otherwise).
            if (world == null || world.hud == null || !world.hud.FullMapShowing) DrawStats();

            if (!Solved || MultiplayerSession.InMatch || Tutorial.HidesSolvedPanel) return;
            if (world != null && world.hud != null && world.hud.FullMapShowing) return; // (nothing over the full map) // online races and the tutorial show their own
            if (TitleScreen.Paused || (world != null && world.MenuOpen)) return; // (the leave check or the New Maze window is up instead)

            const float PanelW = 740f; // (wide enough for the longest score line: time + extra shifts = score)
            // The anticheat verdict can list several reasons: the panel grows with it, so it's never cut off.
            bool challengeRun = world != null && world.SecretSeed;
            // (The reasons were translated when the run finished: see FinishRun and RunGuard.)
            var verdict = new GUIContent(RunVerified ? Loc.T("VERIFIED RUN")
                : challengeRun ? Loc.F($"UNVERIFIED RUN, not counted: {UnverifiedReason}") : Loc.F($"UNVERIFIED RUN, not saved as a record: {UnverifiedReason}"));
            float verdictH = Mathf.Max(50f, TextFit.Ready(_verdict).CalcHeight(verdict, PanelW - 32f) + 6f);
            if (WebEdition.On) verdictH = -40f;   // (the web: runs aren't checked or kept, so no verdict or best line: the buttons move up into their room)
            float panelH = 390f + (verdictH - 50f);
            var panel = new Rect((UiScale.W - PanelW) / 2f, (UiScale.H - panelH) / 2f, PanelW, panelH);
            UiLook.Window(panel, new Color(0f, 0f, 0f, 0.9f));
            TextFit.Label(new Rect(panel.x, panel.y + 20, panel.width, 60), Loc.T("MAZE SOLVED"), _big);
            // Solo runs are scored: the time plus the solo penalty for each shift over the fewest.
            int extra = Mathf.Max(0, Shifts - minShifts);
            TextFit.Label(new Rect(panel.x + 16, panel.y + 90, panel.width - 32, 30), SoloScored && extra > 0
                ? (extra == 1
                    ? Loc.F($"Time {TimeFormat.Thousandths(Elapsed)}  +  {extra} extra shift × {SoloPenalty:0.###} s  =  Score {TimeFormat.Thousandths(SoloScore)}")
                    : Loc.F($"Time {TimeFormat.Thousandths(Elapsed)}  +  {extra} extra shifts × {SoloPenalty:0.###} s  =  Score {TimeFormat.Thousandths(SoloScore)}"))
                : SoloScored ? Loc.F($"Time {TimeFormat.Thousandths(Elapsed)}  ·  Score {TimeFormat.Thousandths(SoloScore)}") : Loc.F($"Time {TimeFormat.Thousandths(Elapsed)}"), _body);
            TextFit.Label(new Rect(panel.x, panel.y + 122, panel.width, 30), Loc.F($"Dimension shifts {Shifts}  (fewest possible: {minShifts})"), _body);
            if (Falls > 0) TextFit.Label(new Rect(panel.x, panel.y + 152, panel.width, 30), Loc.F($"Falls {Falls}"), _body);

            // Personal best for this seed and mode (only verified runs count); a challenge's own result instead.
            // (SPEEDRUN PROTOTYPE: a training run's best is a "training best".)
            // (ChallengeProgress.LastResult is a message made, and translated, when the run was recorded.)
            string best = challengeRun ? (RunVerified ? ChallengeProgress.LastResult : "")
                : NewBest ? (PreviousBest != null
                    ? (Speedrun.Active ? Loc.F($"NEW TRAINING BEST!  (was {TimeFormat.Thousandths(PreviousBest.Score(minShifts))})") : Loc.F($"NEW PERSONAL BEST!  (was {TimeFormat.Thousandths(PreviousBest.Score(minShifts))})"))
                    : (Speedrun.Active ? Loc.T("NEW TRAINING BEST!") : Loc.T("NEW PERSONAL BEST!")))
                : PreviousBest != null
                    ? (Speedrun.Active ? Loc.F($"Training best {TimeFormat.Thousandths(PreviousBest.Score(minShifts))}") : Loc.F($"Personal best {TimeFormat.Thousandths(PreviousBest.Score(minShifts))}"))
                : "";
            if (RecordBook.TamperedOnLoad && !challengeRun) best = Loc.T("The records file had been edited, so records were reset.");
            if (WebEdition.On) best = "";
            if (best.Length > 0)
            {
                _body.normal.textColor = NewBest || challengeRun ? new Color(1f, 0.86f, 0.3f) : Color.white;
                TextFit.Label(new Rect(panel.x, panel.y + 188, panel.width, 30), best, _body);
            }

            // Anticheat verdict.
            _verdict.normal.textColor = RunVerified ? new Color(0.45f, 1f, 0.55f) : new Color(1f, 0.5f, 0.4f);
            if (!WebEdition.On)             TextFit.Label(new Rect(panel.x + 16, panel.y + 220, panel.width - 32, verdictH), verdict, _verdict);
            _body.normal.textColor = Color.white;
            _button = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
            _heroButton = UiLook.Hero(new GUIStyle(_button));
            _keyCaption = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            _keyCaption.normal.textColor = new Color(0.7f, 0.7f, 0.76f);

            DrawSolvedButtons(panel, panel.y + 232f + verdictH, challengeRun);
        }

        /// <summary>
        /// What next, as buttons (the owner's design, 2026-12-02: a controller moves between them and A presses one).
        /// The keys still work, and each button shows its key under it: R play again, Space a new maze with the
        /// same settings, N the New Maze window, Esc home. A Daily or Monthly run only goes back to the challenges.
        /// </summary>
        void DrawSolvedButtons(Rect panel, float y, bool challengeRun)
        {
            if (_title == null) _title = FindAnyObjectByType<TitleScreen>();
            if (_title == null) return;
            bool challengeRules = world != null && world.ChallengeRules;
            var labels = new System.Collections.Generic.List<string>();
            var keys = new System.Collections.Generic.List<string>();
            var acts = new System.Collections.Generic.List<System.Action>();
            int newMaze = -1;
            void Add(string label, string key, System.Action act) { labels.Add(label); keys.Add(key); acts.Add(act); }
            if (challengeRun) Add(Loc.T("CHALLENGES"), KeyBindings.Hint(GameAction.TitleScreen), _title.GoHome);
            else
            {
                if (!challengeRules) Add(Loc.T("PLAY AGAIN"), KeyBindings.Hint(GameAction.Restart), () => Restart());
                newMaze = labels.Count;
                Add(Loc.T("NEW MAZE"), Loc.T("Space"), _title.NewMazeSameSettings);
                Add(Loc.T("CHANGE SETTINGS"), KeyBindings.Hint(GameAction.NewMaze), () => world.SetMenu(true));
                if (challengeRules) Add(Loc.T("HOME"), KeyBindings.Hint(GameAction.TitleScreen), _title.GoHome);
            }
            PadNav.BeginLayer(); // (a layer, so the controller drives these buttons while the panel is up)
            const float bw = 216f, bh = 58f, gap = 16f;
            float x = panel.center.x - (labels.Count * bw + (labels.Count - 1) * gap) / 2f;
            int hero = challengeRun ? 0 : challengeRules ? 0 : 1; // (NEW MAZE is the main one; CHALLENGES when it's alone)
            bool pad = PadInput.UsingGamepad;
            for (int i = 0; i < labels.Count; i++)
            {
                var r = new Rect(x + i * (bw + gap), y, bw, bh);
                bool was = GUI.enabled;
                if (i == newMaze && !Demo.MazeAllowed) GUI.enabled = false; // (the demo: today's new mazes are used up)
                bool pressed = PadNav.Button(r, labels[i], i == hero ? _heroButton : _button);
                GUI.enabled = was;
                if (pressed) { acts[i](); break; }
                // The key under each button (keyboard only: a controller presses the button itself).
                if (!pad && keys[i].Length > 0) TextFit.Label(new Rect(r.x, r.yMax + 2f, r.width, 24f), keys[i], _keyCaption);
            }
        }

        /// <summary>Top-right panel: time, shifts, minimum shifts, size (and shape), dimensions, difficulty and seed.</summary>
        void DrawStats()
        {
            const float w = 380f, lineH = 40f, pad = 14f;
            if (world == null) world = FindAnyObjectByType<MazeWorld>(); // e.g. after a script reload in Play mode
            var rows = new (string label, string value)[]
            {
                (Loc.T("Time"), Clock(Elapsed)),
                (Loc.T("Shifts"), Shifts.ToString()),
                (Loc.T("Min shifts"), minShifts.ToString()),   // fewest shifts this seed can be solved in
                // (Size, shape and difficulty names: the enums' own, listed for the translation table beside each enum.)
                (Loc.T("Size"), world == null ? "-" : world.CurrentShape != MazeShape.Square
                    ? Loc.F($"{Loc.T(world.CurrentSize.ToString())} {Loc.T(world.CurrentShape.ToString())}##a maze's size, then its shape")
                    : $"{Loc.T(world.CurrentSize.ToString())}  {(int)world.CurrentSize}×{(int)world.CurrentSize}"),
                (Loc.T("Dimensions"), world != null ? world.universes.ActiveCount.ToString() : "-"),
                (Loc.T("Difficulty"), world != null ? Loc.T(world.CurrentDifficulty.ToString()) : "-"),
                (Loc.T("Mode"), world != null ? Loc.T(GameModes.Label(world.CurrentMode)) : "-"),
                // Challenge: the seed stays hidden until the maze is solved. Daily and Monthly: always.
                (Loc.T("Seed"), world == null ? "-" : world.SecretSeed ? Loc.T("Secret")
                    : GameModes.HidesSeed(world.CurrentMode) && !Solved ? Loc.T("Hidden") : world.CurrentSeedCode.ToString()),
            };
            // Arcade mazes can't be rebuilt from a seed (every dimension is its own maze), so no seed row. (Nor in the demo: it has no seeds to load.)
            if (Demo.On || (world != null && world.CurrentArcade != ArcadeMode.None)) System.Array.Resize(ref rows, rows.Length - 1);
            // Solo: once you've shifted more than the fewest, what the extra shifts add to your score.
            int extraShifts = Shifts - minShifts;
            if (SoloScored && extraShifts > 0)
            {
                var withPenalty = new (string label, string value)[rows.Length + 1];
                for (int i = 0, j = 0; i < withPenalty.Length; i++)
                    withPenalty[i] = i == 3 ? (Loc.T("Penalty"), $"+{extraShifts * SoloPenalty:0.0##} s") : rows[j++];
                rows = withPenalty;
            }
            if (locked)
            {
                // Locked: has the key been found yet?
                var withKey = new (string label, string value)[rows.Length + 1];
                rows.CopyTo(withKey, 0);
                withKey[rows.Length] = (Loc.T("Key"), HasKey ? Loc.T("Found") : Loc.T("Find it"));
                rows = withKey;
            }

            var panel = new Rect(UiScale.W - w - 16f, 16f, w, rows.Length * lineH + 2f * pad);
            UiLook.Panel(panel, new Color(0f, 0f, 0f, 0.6f));

            for (int i = 0; i < rows.Length; i++)
            {
                var r = new Rect(panel.x + pad, panel.y + pad + i * lineH, panel.width - 2f * pad, lineH);
                // Before the first step the clock is grey: it hasn't started yet.
                var valueColor = i == 0 && !_timing && !Solved ? new Color(0.6f, 0.6f, 0.65f) : Color.white;
                _statValue.normal.textColor = valueColor;
                TextFit.Label(r, rows[i].label, _statLabel);
                // Long values (e.g. "Locked Hardcore Challenge") shrink to fit beside the label.
                float room = r.width - _statLabel.CalcSize(new GUIContent(rows[i].label)).x - 16f;
                int size = 30;
                _statValue.fontSize = size;
                while (size > 14 && _statValue.CalcSize(new GUIContent(rows[i].value)).x > room) _statValue.fontSize = --size;
                TextFit.Label(r, rows[i].value, _statValue);
                _statValue.fontSize = 30;
            }
        }

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void InitStyles()
        {
            if (_big != null) return;
            _big = new GUIStyle(GUI.skin.label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _big.normal.textColor = new Color(1f, 0.86f, 0.3f);
            _body = new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
            _verdict = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _body.normal.textColor = Color.white;
            // Stats: twice the old 15 px text.
            _statLabel = new GUIStyle(GUI.skin.label) { fontSize = 30, alignment = TextAnchor.MiddleLeft };
            _statLabel.normal.textColor = new Color(0.75f, 0.75f, 0.82f);
            _statValue = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
            _statValue.normal.textColor = Color.white;
        }
    }
}
