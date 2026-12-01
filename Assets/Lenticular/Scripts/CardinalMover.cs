using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>
    /// Grid movement locked to the four compass directions, with controls relative to facing.
    /// W / Up walks forward, whichever way you face. D / Right turns right, A / Left turns left,
    /// S / Down turns around; each press is one turn (facing East, S turns you to face West).
    /// Only forward walks: turning while standing still is just a turn. Holding W and tapping A
    /// turns you left and carries on walking in the new direction.
    ///
    /// Turning never pauses walking: a turn takes effect at the next cell centre, where the
    /// walking direction changes at once while the view swings round over the turn time.
    /// Universe shifts (see <see cref="ShiftTo"/>) play the lenticular flip on their own timer
    /// and never interrupt walking or turning.
    /// </summary>
    public class CardinalMover : MonoBehaviour
    {
        public UniverseManager universes;

        [Min(0.1f)] public float moveSpeed = 5f;   // metres per second
        [Min(1f)] public float turnSpeed = 300f;   // degrees per second the view swings, for every turn
        [Min(0.05f)] public float shiftDuration = 0.6f; // seconds the lenticular flip takes; never slows movement

        public Vector2Int startCell;
        public Cardinal startFacing = Cardinal.North;

        // Index = quarter turns clockwise from the current facing (keys come from KeyBindings).
        static readonly GameAction[] Actions =
        {
            GameAction.WalkForward, // forward
            GameAction.TurnRight,   // right
            GameAction.TurnAround,  // back
            GameAction.TurnLeft,    // left
        };

        // Walking (cell to cell) and turning (view swing) run independently.
        bool _moving;
        Vector3 _moveFrom, _moveTo;
        float _moveT, _moveDuration;

        bool _turning;
        float _yaw, _yawFrom, _yawTo, _turnT, _turnDuration;

        // The lenticular flip runs on its own timer, started by a shifting turn.
        bool _shifting;
        float _shiftT, _shiftYawFrom;

        readonly bool[] _wasHeld = new bool[4];
        Cardinal? _pendingTurn; // turn requested mid-step; applied at the next cell centre
        bool _pendingStep;      // a quick tap of forward still owes one step
        float _turnOffset; bool _turnEarly; // SPEEDRUN PROTOTYPE: where the queued turn was pressed (see TileOffset)
        bool _turnJudged;                   // this corner's turn was timed at its press (cleared as each step starts)

        // SPEEDRUN PROTOTYPE: the late window (Speedrun.LateWindow). The runner reached a centre it couldn't go on
        // from (a wall ahead) while wanting to keep going: it stands there, holding its momentum, until
        // _heldFrom + LateWindow × _heldDur on the clock. A turn or shift pressed in it is timed late (_heldTimed),
        // and a step started from it carries on with that speed.
        bool _held, _heldTimed;
        double _heldFrom; float _heldDur;

        /// <summary>Standing at a wall in the late window, still holding momentum (see Speedrun.LateWindow).</summary>
        public bool Holding => _held;

        void BeginHold(float spare)
        {
            _held = true;
            _heldTimed = false;
            _heldFrom = _clock - spare;   // (when it reached the centre)
            _heldDur = _moveDuration;     // (the pace it came in at)
            _turnJudged = false;          // (the corner's timing, if it had one, is spent: a press now is timed afresh)
        }

        void EndHold() { _held = false; _heldTimed = false; }

        /// <summary>
        /// SPEEDRUN PROTOTYPE: how far you are from the nearest tile centre (0 on it, 1 on the edge
        /// between two tiles), and whether that centre is still ahead of you (early) or just behind.
        /// </summary>
        public float TileOffset(out bool early)
        {
            early = _moving && _moveT > 0.5f;
            return _moving ? 2f * Mathf.Min(_moveT, 1f - _moveT) : 0f;
        }

        double _tAt; // SPEEDRUN PROTOTYPE: the real time _moveT was last brought up to date
        // SPEEDRUN PROTOTYPE: the run recording's clock (game time; it stops when the game pauses), the
        // clock when _moveT was last brought up to date, and when a step starting now began.
        double _clock, _tAtClock, _stepStartClock;

        /// <summary>SPEEDRUN PROTOTYPE: the recording clock now.</summary>
        public double Clock => _clock;
        /// <summary>SPEEDRUN PROTOTYPE: when (recording clock) the last step reached its centre.</summary>
        public double LastArrival { get; private set; }
        /// <summary>When (recording clock) the latest step began (the moment it started, inside its frame).</summary>
        public double LastStepStart { get; private set; }

        /// <summary>SPEEDRUN PROTOTYPE: a press's real time on the recording clock (below 0: now).</summary>
        double ClockAt(double realTime) =>
            realTime < 0 ? _tAtClock + (Time.realtimeSinceStartupAsDouble - _tAt) * Time.timeScale
                         : _tAtClock + (realTime - _tAt) * Time.timeScale;

        /// <summary>
        /// SPEEDRUN PROTOTYPE: <see cref="TileOffset"/> at an exact moment (a press's own timestamp,
        /// see SpeedrunInput; below 0 means now), worked out from the step's steady pace, so it
        /// doesn't depend on the frame rate. Either side of a centre counts against that centre.
        /// </summary>
        public float TileOffsetAt(double realTime, out bool early)
        {
            early = false;
            if (_held && !_moving && _heldDur > 0f)
            {
                // The late window: how far past the centre it would have run by then, at the pace it came in at.
                float past = (float)((ClockAt(realTime) - _heldFrom) / _heldDur);
                early = past < 0f;
                return Mathf.Clamp01(Mathf.Abs(past) * 2f);
            }
            if (!_moving || _moveDuration <= 0f) return 0f;
            if (realTime < 0) realTime = Time.realtimeSinceStartupAsDouble;
            float t = _moveT + (float)((realTime - _tAt) * Time.timeScale / _moveDuration);
            float centre = Mathf.Round(t);
            early = t < centre;
            return Mathf.Clamp01(Mathf.Abs(t - centre) * 2f);
        }

        /// <summary>
        /// The cell you're walking to (it changes the moment a step starts). See <see cref="FromCell"/>,
        /// <see cref="StepProgress"/> and <see cref="BodyCell"/> for where you really are.
        /// </summary>
        public Vector2Int Cell { get; private set; }

        /// <summary>The cell the step under way started from (= Cell when standing).</summary>
        public Vector2Int FromCell => _moving ? _fromCell : Cell;
        Vector2Int _fromCell;

        /// <summary>How far through the step under way (0 at the cell left, 1 at <see cref="Cell"/>'s centre; 1 when standing).</summary>
        public float StepProgress => _moving ? Mathf.Clamp01(_moveT) : 1f;

        /// <summary>The tile your body is on: the one you're leaving until you cross the edge halfway, then the one ahead.</summary>
        public Vector2Int BodyCell => _moving && _moveT < 0.5f ? _fromCell : Cell;

        /// <summary>The last tile centre you reached (you're on it, or walking out of it).</summary>
        public Vector2Int LastCentre => FromCell;

        /// <summary>The momentum multiplier of the step under way (1 without momentum).</summary>
        public float SpeedMult { get; private set; } = 1f;

        /// <summary>Walking speed right now, metres a second (0 standing).</summary>
        public float CurrentSpeed => _moving ? Pace(ShownMomentum) : 0f;

        /// <summary>
        /// Smooth momentum: the speed multiplier right now, rising (or falling) steadily through the step
        /// from the step before's to this step's (SpeedMult). Standing: SpeedMult.
        /// </summary>
        public float ShownMomentum => _moving ? Speedrun.StepRamp(_moveT, _stepFromMult, SpeedMult) : SpeedMult;
        float _stepFromMult = 1f;   // the speed this step started at (the step before's, if it chained on)

        /// <summary>
        /// Added to the momentum multiplier (The Minotaur: a higher base and top speed with the same
        /// steps in between, user's rule 2026-11-21). 0 for everyone else.
        /// </summary>
        [System.NonSerialized] public float paceBonus;

        /// <summary>Metres a second at this momentum multiplier.</summary>
        float Pace(float mult) => moveSpeed * (mult + paceBonus);

        /// <summary>
        /// Lose all momentum at once (an arcade catch). The step under way slows to a standing start's
        /// speed from where it's got to.
        /// </summary>
        public void LoseMomentum()
        {
            EndHold();
            float mult = Speedrun.LoseMomentum();
            SpeedMult = mult;
            if (_moving) _moveDuration = universes.CurrentUniverse.maze.cellSize / Pace(mult);
        }
        /// <summary>The direction you walk. Changes the instant a turn starts.</summary>
        public Cardinal Facing { get; private set; }
        public float Yaw => _yaw;
        public bool IsTurning => _turning;
        public bool IsMoving => _moving;

        /// <summary>Fractional cell coordinates of the player (shared by every universe).</summary>
        public Vector2 MapPosition => universes.CurrentUniverse.maze.WorldToMap(transform.position);

        void Start()
        {
            Cell = startCell;
            Facing = startFacing;
            _yaw = Facing.Yaw();
            transform.SetPositionAndRotation(universes.CurrentUniverse.maze.CellCenter(Cell), Quaternion.Euler(0f, _yaw, 0f));
        }

        void Update()
        {
            float dt = Time.deltaTime;
            _clock += dt; // SPEEDRUN PROTOTYPE (the run recording's clock: game time)
            if (_held && _clock - _heldFrom >= Speedrun.LateWindow * _heldDur) EndHold(); // SPEEDRUN PROTOTYPE (too late: the stop has cost it all)
            ReadInput();

            if (_turning) AdvanceTurn(dt);
            if (_shifting) AdvanceShift(dt);

            // Time left over after reaching a cell centre this frame; spent on the next step
            // so walking speed stays constant across cells and turns.
            bool wasMoving = _moving;
            float spare = _moving ? AdvanceMove(dt) : 0f;
            _tAt = Time.realtimeSinceStartupAsDouble; // SPEEDRUN PROTOTYPE (see TileOffsetAt)
            _tAtClock = _clock;
            if (wasMoving && !_moving) LastArrival = _clock - spare; // (when that step reached its centre)
            _stepStartClock = _clock - spare;                          // (a step chained on now began then)
            if (_moving) return;
            bool arrived = wasMoving; // (a step ended this frame: the next one, if any, chains on without a stop)

            // SPEEDRUN PROTOTYPE: reaching a tile centre mid-run (the key, the goal); true stops you here.
            if (arrived && passedCentre != null && passedCentre(Cell))
            {
                _pendingTurn = null;
                _pendingStep = false;
                return;
            }

            // At a cell centre: apply any queued turn, then keep walking if asked.
            int turn = 0; // 0 none, 1 a side turn, 2 a turn right round
            if (_pendingTurn.HasValue)
            {
                var dir = _pendingTurn.Value;
                _pendingTurn = null;
                var before = Facing;
                // (Trails only: no U-turn into your own trail; double-tapping a turn keeps you facing ahead.)
                if (!MultiplayerSession.TrailsBlocksTurn(Cell, dir)) StartTurn(dir);
                if (Facing != before) turn = ((int)Facing - (int)before + 4) % 4 == 2 ? 2 : 1;
            }

            if (ForwardHeld || _pendingStep || AutoRun)
            {
                _pendingStep = false;
                bool fromHold = _held && _heldTimed && !arrived; // SPEEDRUN PROTOTYPE (carrying on from the late window, with what its press earned)
                if (TryStartMove(arrived || fromHold, turn, _turnOffset, _turnEarly, fromHold)) // SPEEDRUN PROTOTYPE (turn timing)
                {
                    EndHold();
                    if (spare > 0f) AdvanceMove(spare);
                }
                else if (arrived && Speedrun.Momentum) BeginHold(spare); // SPEEDRUN PROTOTYPE (a wall ahead: the late window)
            }
        }

        // Only the forward key walks; turn keys never start movement (except in auto-run).
        bool ForwardHeld => _wasHeld[0];

        /// <summary>
        /// Keep walking forward with no key held (Trails: you always run and just steer). Set each
        /// frame by the match; only counts while a Trails race is on.
        /// </summary>
        [System.NonSerialized] public bool autoRun;
        bool AutoRun => autoRun && MultiplayerSession.TrailsAutoRun;

        /// <summary>When a walk or turn key was last pressed (game time; Trails' respawn wait ends on one).</summary>
        public float LastPressAt { get; private set; } = -1f;

        /// <summary>
        /// Test hook: when set (4 entries: forward, right, back, left), these replace the
        /// keyboard, so automated tests can hold keys. Always null in normal play.
        /// </summary>
        internal static bool[] TestHeldKeys;

        // Clear the hook every time Play mode starts. The project skips domain reload on
        // entering Play mode, so without this a hook left set by a test would survive and
        // block the keyboard.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetTestHook() => TestHeldKeys = null;

        /// <summary>When false, keys are ignored (menus, title screen) but animations keep running.</summary>
        [System.NonSerialized] public bool inputEnabled = true;

        void ReadInput()
        {
            if (!inputEnabled || MazeHud.FullMapBlocksMovement) // (a step already under way still finishes)
            {
                for (int k = 0; k < 4; k++) _wasHeld[k] = false;
                _pendingTurn = null;
                _pendingStep = false;
                return;
            }

            for (int k = 0; k < 4; k++)
            {
                bool held = TestHeldKeys != null ? TestHeldKeys[k] : KeyBindings.IsHeld(Actions[k]);

                // Detect presses ourselves (vs. last frame) so none is ever missed.
                bool wasHeld = _wasHeld[k];
                _wasHeld[k] = held;
                if (held && !wasHeld) OnKeyPressed(k);
            }
        }

        /// <param name="quarterTurns">0 forward, 1 right, 2 back, 3 left.</param>
        void OnKeyPressed(int quarterTurns)
        {
            LastPressAt = Time.time;
            if (quarterTurns == 0)
            {
                _pendingStep = true; // forward never changes direction
                return;
            }

            var from = _pendingTurn ?? Facing;
            _pendingTurn = (Cardinal)(((int)from + quarterTurns) % 4);
            double pressed = Speedrun.Momentum ? SpeedrunInput.PressTime(Actions[quarterTurns]) : -1;
            _turnOffset = TileOffsetAt(pressed, out _turnEarly); // SPEEDRUN PROTOTYPE (turn timing, from the press's own time)
            if (!Speedrun.Momentum) return;
            // Timed the moment it's pressed (user's rule, 2026-11-20): the pop-up shows now and the step under
            // way changes speed now, like a shift. One timing per corner (a second press, say a double tap
            // for right round, only changes where you'll face).
            int kind = 0; float judgedSpeed = 0f;
            bool held = _held && !_moving; // (standing at a wall in the late window: timed late, for the step it starts)
            if ((_moving || held) && !_turnJudged)
            {
                int q = ((int)_pendingTurn.Value - (int)Facing + 4) % 4;
                kind = q == 0 ? 0 : q == 2 ? 2 : 1;
                if (kind != 0)
                {
                    judgedSpeed = Speedrun.TurnSpeed(_turnOffset, _turnEarly, kind, held);
                    SpeedMult = judgedSpeed;
                    if (_moving) _moveDuration = universes.CurrentUniverse.maze.cellSize / Pace(judgedSpeed);
                    _turnJudged = true;
                    if (held) _heldTimed = true;
                }
            }
            RunRecorder.TurnPress(this, ClockAt(pressed), _tAtClock, quarterTurns, judgedSpeed > 0f ? kind : 0, judgedSpeed, held && judgedSpeed > 0f); // (the run's recording)
        }

        /// <summary>
        /// Face a new direction: walking direction changes now, the view swings round over
        /// the turn time. Also usable from scripts and tests.
        /// </summary>
        public void StartTurn(Cardinal dir)
        {
            if (dir == Facing) return;

            // A new turn during a swing starts from wherever the view is now.
            float target = _yaw + Mathf.DeltaAngle(_yaw, dir.Yaw());
            if (Mathf.Abs(Mathf.DeltaAngle(_yaw, dir.Yaw())) > 179f)
                target = _yaw + 180f; // a reverse turns right

            float delta = target - _yaw;
            _yawFrom = _yaw;
            _yawTo = target;
            _turnT = 0f;
            Facing = dir;

            // Every turn, shifting or not, takes the same time.
            _turnDuration = Mathf.Max(0.01f, Mathf.Abs(delta) / turnSpeed);
            _turning = true;
        }

        void AdvanceTurn(float dt)
        {
            _turnT += dt / _turnDuration;
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_turnT));
            _yaw = Mathf.Lerp(_yawFrom, _yawTo, eased);
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);

            if (_turnT < 1f) return;

            // Keep yaw in 0..360, shifting the flip's reference by the same amount.
            float wrapped = Mathf.Repeat(_yawTo, 360f);
            _shiftYawFrom += wrapped - _yawTo;
            _yaw = wrapped;
            transform.rotation = Quaternion.Euler(0f, _yaw, 0f);
            _turning = false;
        }

        /// <summary>Take one step forward as soon as possible (as if the walk key were tapped; The Minotaur's blitz).</summary>
        public void StepForward() => _pendingStep = true;

        /// <summary>Put the player back on a cell, standing still, facing a direction.</summary>
        public void ResetTo(Vector2Int cell, Cardinal facing)
        {
            if (_shifting) universes.EndShift();
            _shifting = false;
            _moving = false;
            _turning = false;
            _pendingTurn = null;
            _pendingStep = false;
            EndHold();

            if (Speedrun.Momentum) RunRecorder.Reset(this, _clock, cell, facing, universes.Current); // SPEEDRUN PROTOTYPE (the run's recording)
            Cell = cell;
            Facing = facing;
            _yaw = facing.Yaw();
            transform.SetPositionAndRotation(universes.CurrentUniverse.maze.CellCenter(cell), Quaternion.Euler(0f, _yaw, 0f));
        }

        /// <summary>
        /// Shift into dimension <paramref name="destination"/> (0-based: dimension 1 is 0), with
        /// the lenticular flip. Movement carries on untouched. The flip sweeps in from the right
        /// when moving up to a higher-numbered dimension, from the left when moving down.
        /// </summary>
        public void ShiftTo(int destination) => ShiftTo(destination, false);

        /// <param name="now">Shift straight away, skipping any arcade rule that holds shifts (The Minotaur's slow shift).</param>
        public void ShiftTo(int destination, bool now)
        {
            if (destination < 0 || destination >= universes.ActiveCount || destination == universes.Current) return;
            if (MultiplayerSession.DimensionCollapsed(destination)) return; // (Collapse: that dimension is gone)
            if (!now && MultiplayerSession.HoldShift(destination)) return;   // (The Minotaur: a shift takes 3 s; caged: none)

            if (_shifting) universes.EndShift(); // a new shift replaces one still playing

            int fromDim = universes.Current;
            int sweep = destination > universes.Current ? -1 : 1; // +1 starts at the left edge
            universes.BeginShift(destination, sweep);
            _shifting = true;
            _shiftT = 0f;
            _shiftYawFrom = _yaw;

            // SPEEDRUN PROTOTYPE: a shift mid-walk costs speed by how far from a tile centre it was
            // pressed; the step under way slows at once (from where it's got to).
            if (Speedrun.Momentum)
            {
                double pressed = Speedrun.Momentum ? SpeedrunInput.ShiftPressTime(destination) : -1;
                float speed = 0f;
                bool held = _held && !_moving; // (standing at a wall in the late window: timed late, for the step it lets you start)
                if (_moving || held)
                {
                    float off = TileOffsetAt(pressed, out bool early);
                    speed = Speedrun.ShiftSpeed(off, early, held);
                    SpeedMult = speed;
                    if (_moving) _moveDuration = universes.CurrentUniverse.maze.cellSize / Pace(speed);
                    if (held) _heldTimed = true;
                }
                RunRecorder.Shift(this, _tAtClock, ClockAt(pressed), fromDim, destination, speed, held); // (the run's recording)
            }
        }

        void AdvanceShift(float dt)
        {
            _shiftT += dt / shiftDuration;
            float eased = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_shiftT));

            // Strips stay fixed to the world: offset them by how far the view has panned.
            var cam = universes.viewCamera;
            float hFov = Camera.VerticalToHorizontalFieldOfView(cam.fieldOfView, cam.aspect);
            universes.UpdateShift(eased, (_yaw - _shiftYawFrom) / hFov);

            if (_shiftT < 1f) return;
            universes.EndShift();
            _shifting = false;
        }

        /// <summary>Optional extra block on entering a cell (Locked modes: the goal while its plasma field is up).</summary>
        [System.NonSerialized] public System.Predicate<Vector2Int> cellBlocked;

        /// <summary>SPEEDRUN PROTOTYPE: called the moment a step reaches its tile's centre (before the next one chains on); return true to stop there.</summary>
        [System.NonSerialized] public System.Func<Vector2Int, bool> passedCentre;

        /// <summary>Rooted to the spot: turning and shifting still work, walking doesn't (Prop Hunt hiders).</summary>
        [System.NonSerialized] public bool rooted;

        /// <param name="chained">The step before this one ended this frame (no stop in between).</param>
        /// <param name="turn">A turn applied at this cell centre: 0 none, 1 to a side, 2 right round.</param>
        /// <param name="fromHold">Carrying on from the late window at a wall (it keeps what the press there earned).</param>
        bool TryStartMove(bool chained = false, int turn = 0, float turnOffset = 0f, bool turnEarly = false, bool fromHold = false)
        {
            var maze = universes.CurrentUniverse.maze;
            if (!maze.CanMove(Cell, Facing)) return false;
            if (cellBlocked != null && cellBlocked(Cell + Facing.Step())) return false;
            if (rooted) return false;
            if (!Tutorial.CanEnter(Cell + Facing.Step())) return false; // tutorial: only along the line

            bool judged = _turnJudged; _turnJudged = false; // (a turn timed at its press keeps that speed)
            float mult = Speedrun.StepSpeed(chained, turn, turnOffset, turnEarly, judged); // SPEEDRUN PROTOTYPE (1 outside a speedrun)
            LastStepStart = _stepStartClock;
            if (Speedrun.Momentum) RunRecorder.Step(this, _stepStartClock, Cell, Facing, universes.Current, mult, fromHold); // (the run's recording)
            _stepFromMult = chained ? SpeedMult : mult;   // (smooth momentum: this step ramps from the last one's speed)
            SpeedMult = mult;
            _moveFrom = transform.position;
            _fromCell = Cell;
            Cell += Facing.Step();
            _moveTo = maze.CellCenter(Cell);
            _moveDuration = maze.cellSize / Pace(mult);
            _moveT = 0f;
            _moving = true;
            return true;
        }

        /// <summary>Advances the current step; returns unused time if the step finished.</summary>
        float AdvanceMove(float dt)
        {
            _moveT += dt / _moveDuration;
            if (_moveT < 1f)
            {
                transform.position = Vector3.Lerp(_moveFrom, _moveTo, Speedrun.StepEase(_moveT, _stepFromMult, SpeedMult));   // (smooth momentum)
                return 0f;
            }

            float spare = (_moveT - 1f) * _moveDuration;
            transform.position = _moveTo;
            _moving = false;
            return spare;
        }
    }
}
