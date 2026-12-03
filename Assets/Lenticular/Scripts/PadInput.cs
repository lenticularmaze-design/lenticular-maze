using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>The controller families the game names its buttons for.</summary>
    public enum PadKind { Xbox, PlayStation, SteamDeck }

    /// <summary>The controls a controller layout names (see <see cref="PadInput.Name"/>).</summary>
    public enum PadControl { A, B, X, Y, LB, RB, LT, RT, View, Menu, LeftStick, RightStick, L3, R3, DPad }

    /// <summary>
    /// Controller play (fixed layout; not remappable yet). Read once a frame and fed into
    /// <see cref="KeyBindings"/>, so everything that asks for an action works with a controller:
    ///
    ///   Left stick / D-pad  walk forward (up), turn left / right, turn around (down)
    ///   RT (hold)           walk forward
    ///   Right stick flick   shift to the dimension in that direction on the map (keypad layout);
    ///                       click it for dimension 5
    ///   LB / RB             previous / next dimension
    ///   LT (hold)           peek at the full map while held
    ///   Y                   full map on/off        X  first-person view
    ///   A                   new maze menu          View (hold 1 s)  restart
    ///   Menu                pause                  B  zoom (in play: in, mid, out, in...);
    ///                                              back / close in menus and the full map
    ///
    /// In menus (see <see cref="PadNav"/>) the D-pad / left stick move between controls, A selects,
    /// B goes back and the right stick scrolls; the game's own actions are off meanwhile.
    ///
    /// Sticks use hysteresis (a push counts past 60%, lets go under 35%) so a wobbly stick never
    /// turns twice; a flick shifts the moment it passes 70% and needs the stick back near the
    /// centre before the next.
    /// </summary>
    public static class PadInput
    {
        /// <summary>Was a controller the last thing used (rather than keyboard or mouse)? Prompts and the cursor follow it.</summary>
        public static bool UsingGamepad { get; internal set; }

        /// <summary>The kind of controller in use (for button names).</summary>
        public static PadKind Kind { get; internal set; } = PadKind.Xbox;

        /// <summary>Menus are being driven by the controller (gameplay actions are off).</summary>
        public static bool NavActive { get; internal set; }

        const float Press = 0.6f, Release = 0.35f;            // stick hysteresis
        const float FlickCommit = 0.7f, FlickRearm = 0.3f, FlickPreview = 0.35f;
        public const float RestartHoldSeconds = 1f;

        static int _frame = -1;
        static bool _lsUp, _lsDown, _lsLeft, _lsRight;
        static bool _a, _b, _x, _y, _start, _lb, _rb, _r3, _l3, _view, _rt, _lt;
        static bool _aWas, _bWas, _xWas, _yWas, _startWas, _lbWas, _rbWas, _r3Was;
        static bool _dUp, _dDown, _dLeft, _dRight;
        static bool _flickArmed = true;
        static Vector2 _flick, _preview;
        static float _viewSince = -1f;
        static bool _restartFired;
        static int _restartFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _frame = -1; UsingGamepad = false; NavActive = false; _flickArmed = true; _viewSince = -1f;
            _lsUp = _lsDown = _lsLeft = _lsRight = false;
        }

        public static Gamepad Pad => Gamepad.current;

        /// <summary>Read the controller (once a frame; anything asking calls this).</summary>
        public static void Refresh()
        {
            if (Time.frameCount == _frame) return;
            _frame = Time.frameCount;
            _aWas = _a; _bWas = _b; _xWas = _x; _yWas = _y; _startWas = _start; _lbWas = _lb; _rbWas = _rb; _r3Was = _r3;
            _flick = Vector2.zero;
            _preview = Vector2.zero;

            var pad = Pad;
            if (pad == null)
            {
                _a = _b = _x = _y = _start = _lb = _rb = _r3 = _l3 = _view = _rt = _lt = false;
                _dUp = _dDown = _dLeft = _dRight = false;
                _lsUp = _lsDown = _lsLeft = _lsRight = false;
                _viewSince = -1f;
                for (int i = 0; i < InCount; i++) s_held[i] = s_heldWas[i] = s_pressed[i] = false;
                CaptureUpdate();
                return;
            }

            _a = pad.buttonSouth.isPressed; _b = pad.buttonEast.isPressed;
            _x = pad.buttonWest.isPressed; _y = pad.buttonNorth.isPressed;
            _start = pad.startButton.isPressed; _view = pad.selectButton.isPressed;
            _lb = pad.leftShoulder.isPressed; _rb = pad.rightShoulder.isPressed;
            _r3 = pad.rightStickButton.isPressed;
            _l3 = pad.leftStickButton.isPressed;
            _rt = pad.rightTrigger.ReadValue() > 0.5f; _lt = pad.leftTrigger.ReadValue() > 0.5f;
            _dUp = pad.dpad.up.isPressed; _dDown = pad.dpad.down.isPressed;
            _dLeft = pad.dpad.left.isPressed; _dRight = pad.dpad.right.isPressed;

            // Left stick, with hysteresis: a direction starts past 60% (and only along the stronger
            // axis), and ends under 35%.
            var ls = pad.leftStick.ReadValue();
            _lsUp = Hyst(_lsUp, ls.y, ls.y >= Mathf.Abs(ls.x));
            _lsDown = Hyst(_lsDown, -ls.y, -ls.y >= Mathf.Abs(ls.x));
            _lsRight = Hyst(_lsRight, ls.x, ls.x >= Mathf.Abs(ls.y));
            _lsLeft = Hyst(_lsLeft, -ls.x, -ls.x >= Mathf.Abs(ls.y));

            // Right stick flick: commit on the way out, re-arm once back near the centre.
            var rs = pad.rightStick.ReadValue();
            float m = rs.magnitude;
            if (m < FlickRearm) _flickArmed = true;
            else if (_flickArmed)
            {
                if (m >= FlickCommit) { _flick = rs; _flickArmed = false; }
                else if (m >= FlickPreview) _preview = rs;
            }

            // Every mappable control: held now, and pressed this frame (see PadMap).
            ReadMappable(pad, rs, m);

            // The restart control held: restart after a second (once per hold).
            if (HeldIn(PadMap.Get(PadAction.Restart)))
            {
                if (_viewSince < 0f) { _viewSince = Time.unscaledTime; _restartFired = false; }
                if (!_restartFired && Time.unscaledTime - _viewSince >= RestartHoldSeconds) { _restartFired = true; _restartFrame = _frame; }
            }
            else _viewSince = -1f;

            if (MenusUp) _menusSeenFrame = _frame;
            CaptureUpdate();
        }

        // ---------------- Mappable controls (see PadMap) ----------------

        static readonly int InCount = System.Enum.GetValues(typeof(PadIn)).Length;
        static readonly bool[] s_held = new bool[InCount], s_heldWas = new bool[InCount], s_pressed = new bool[InCount];

        static void ReadMappable(Gamepad pad, Vector2 rs, float rsMag)
        {
            for (int i = 0; i < InCount; i++) { s_heldWas[i] = s_held[i]; s_held[i] = false; s_pressed[i] = false; }
            void H(PadIn i, bool v) => s_held[(int)i] = v;
            H(PadIn.A, _a); H(PadIn.B, _b); H(PadIn.X, _x); H(PadIn.Y, _y);
            H(PadIn.LB, _lb); H(PadIn.RB, _rb); H(PadIn.LT, _lt); H(PadIn.RT, _rt);
            H(PadIn.View, _view); H(PadIn.Menu, _start); H(PadIn.L3, _l3); H(PadIn.R3, _r3);
            H(PadIn.DUp, _dUp); H(PadIn.DDown, _dDown); H(PadIn.DLeft, _dLeft); H(PadIn.DRight, _dRight);
            H(PadIn.LsUp, _lsUp); H(PadIn.LsDown, _lsDown); H(PadIn.LsLeft, _lsLeft); H(PadIn.LsRight, _lsRight);
            // Right stick: a direction is held while the stick is pushed (past 60%) that way; it's
            // pressed the moment a flick commits (once per flick, as the shifts always were).
            if (rsMag >= Press) H(PadMap.FlickAt(Sector(rs)), true);
            for (int i = 1; i < InCount; i++) s_pressed[i] = s_held[i] && !s_heldWas[i];
            for (int i = (int)PadIn.RsUp; i <= (int)PadIn.RsUpLeft; i++) s_pressed[i] = false;
            if (_flick != Vector2.zero) s_pressed[(int)PadMap.FlickAt(Sector(_flick))] = true;
        }

        static int Sector(Vector2 dir)
        {
            int sector = Mathf.RoundToInt(Mathf.Atan2(dir.y, dir.x) / (Mathf.PI / 4f));
            return ((sector % 8) + 8) % 8;
        }

        static bool HeldIn(PadIn i) => i != PadIn.None && s_held[(int)i];
        static bool PressedIn(PadIn i) => i != PadIn.None && s_pressed[(int)i];

        /// <summary>
        /// Is the control mapped to this function held? A D-pad direction mapped to nothing does what
        /// the same left-stick direction does.
        /// </summary>
        static bool HeldAction(PadAction a)
        {
            var i = PadMap.Get(a);
            if (HeldIn(i)) return true;
            var d = i switch { PadIn.LsUp => PadIn.DUp, PadIn.LsDown => PadIn.DDown, PadIn.LsLeft => PadIn.DLeft, PadIn.LsRight => PadIn.DRight, _ => PadIn.None };
            return d != PadIn.None && HeldIn(d) && !PadMap.IsMapped(Kind, d);
        }

        static bool PressedAction(PadAction a) => PressedIn(PadMap.Get(a));

        // ---------------- Mapping a control (the MAP CONTROLLER window) ----------------

        /// <summary>Waiting for a control to map (menus ignore the controller meanwhile, and until it's let go).</summary>
        public static bool Capturing => s_capture != null || s_captureRelease;
        static System.Action<PadIn> s_capture;
        static bool s_captureArmed, s_captureRelease;
        static float s_captureUntil;
        public const float CaptureSeconds = 5f;

        /// <summary>Seconds left to press something (0 when not waiting).</summary>
        public static float CaptureLeft => s_capture == null ? 0f : Mathf.Max(0f, s_captureUntil - Time.unscaledTime);

        /// <summary>
        /// Wait for the next control pressed on the controller (once everything's been let go first, so
        /// the A that chose the box doesn't count), and hand it back. Nothing in 5 s: cancelled (null-free: <paramref name="done"/> isn't called).
        /// </summary>
        public static void Capture(System.Action<PadIn> done)
        {
            s_capture = done;
            s_captureArmed = false;
            s_captureRelease = false;
            s_captureUntil = Time.unscaledTime + CaptureSeconds;
        }

        public static void CancelCapture() { s_capture = null; s_captureRelease = true; }

        static bool AnyHeld()
        {
            for (int i = 1; i < InCount; i++) if (s_held[i]) return true;
            return Pad != null && Pad.rightStick.ReadValue().magnitude >= FlickRearm;
        }

        static void CaptureUpdate()
        {
            if (s_captureRelease) { if (!AnyHeld()) s_captureRelease = false; return; }
            if (s_capture == null) return;
            if (Time.unscaledTime > s_captureUntil) { CancelCapture(); return; }
            if (!s_captureArmed) { if (!AnyHeld()) { s_captureArmed = true; _flickArmed = true; } return; }
            for (int i = 1; i < InCount; i++)
            {
                if (!s_pressed[i]) continue;
                var cb = s_capture;
                s_capture = null;
                s_captureRelease = true;   // (the menus wait until it's let go)
                cb((PadIn)i);
                return;
            }
        }

        static int _menusSeenFrame = -10;

        static bool Hyst(bool on, float v, bool dominant) => on ? v > Release : v > Press && dominant;

        // ---------------- Gameplay ----------------

        static bool MenusUp
        {
            get
            {
                var w = PadHost.World;
                return NavActive || TitleScreen.Blocking || (w != null && (w.MenuOpen || (w.hud != null && w.hud.FullMapOpen)));
            }
        }

        /// <summary>
        /// The walk-hold control (RT by default) is held without the walk-forward one (the stick up): in the
        /// whole-maze view the stick steers by the screen, but RT still just walks on the way you face.
        /// </summary>
        public static bool WalkHoldOnly
        {
            get
            {
                Refresh();
                if (Pad == null || Capturing || NavActive) return false;
                return HeldAction(PadAction.WalkHold) && !HeldAction(PadAction.WalkForward);
            }
        }

        /// <summary>Is the controller holding this action right now? (Off while the controller drives a menu.)</summary>
        public static bool Held(GameAction a)
        {
            Refresh();
            if (Pad == null) return false;
            if (Capturing) return false; // (mapping a control: nothing else happens)
            if (a == GameAction.TitleScreen)
                return !OnScreenKeyboard.BlocksB(_b) && // (B closes the on-screen keyboard, not the menu under it; B is always back in menus)
                    ((HeldAction(PadAction.Pause) && !TitleScreen.IsOpen) || (_b && MenusUp));
            if (a == GameAction.PushToTalk) return HeldAction(PadAction.PushToTalk); // (voice chat: works in the lobby's menus too)
            if (NavActive) return false;
            // In play, everything goes by the controller map (PadMap).
            switch (a)
            {
                case GameAction.WalkForward: return HeldAction(PadAction.WalkForward) || HeldAction(PadAction.WalkHold);
                case GameAction.TurnLeft: return HeldAction(PadAction.TurnLeft);
                case GameAction.TurnRight: return HeldAction(PadAction.TurnRight);
                case GameAction.TurnAround: return HeldAction(PadAction.TurnAround);
                case GameAction.Map: return HeldAction(PadAction.Map);
                case GameAction.FirstPerson: return HeldAction(PadAction.FirstPerson);
                case GameAction.NewMaze: return HeldAction(PadAction.NewMaze);
                case GameAction.Restart: return _restartFrame == _frame;
                case GameAction.Action: return HeldAction(PadAction.NewMaze) && MultiplayerSession.InMatch;   // (the New Maze menu is off in matches)
                default: return false;
            }
        }

        /// <summary>The peek-at-the-full-map control held (in play).</summary>
        public static bool PeekHeld { get { Refresh(); return Pad != null && !Capturing && HeldAction(PadAction.PeekMap); } }

        /// <summary>
        /// B tapped in play (no menu or full map up, this frame or last): step the camera to the next
        /// zoom view (in, mid, out, then back in). B stays "back" whenever a menu is up, so closing
        /// the map or a window with B never zooms too.
        /// </summary>
        public static bool ZoomCycle
        {
            get
            {
                Refresh();
                return Pad != null && !Capturing && !ReplayViewer.Active && PressedAction(PadAction.Zoom) && !MenusUp && _frame - _menusSeenFrame > 1;
            }
        }

        /// <summary>How far through the hold-to-restart the View button is (0..1), or -1 when it isn't held.</summary>
        public static float RestartHold
        {
            get
            {
                Refresh();
                if (_viewSince < 0f || _restartFired || NavActive) return -1f;
                return Mathf.Clamp01((Time.unscaledTime - _viewSince) / RestartHoldSeconds);
            }
        }

        /// <summary>
        /// The dimension the controller asks to shift to this frame (0-based), or -1: a right-stick
        /// flick (the map tile in that direction), a right-stick click (dimension 5), or LB / RB
        /// (the previous / next dimension, going round). <paramref name="usable"/> says which dimensions can be entered.
        /// </summary>
        public static int ShiftRequest(int count, int current, System.Predicate<int> usable)
        {
            Refresh();
            if (Pad == null || NavActive || Capturing || count < 2) return -1;
            // The controls mapped to each dimension (by default the right-stick flicks, keypad style, and its click for 5).
            for (int d = 0; d < count && d < 9; d++)
                if (PressedAction(PadAction.Dimension1 + d)) return usable(d) ? d : -1;
            int step = (PressedAction(PadAction.NextDimension) ? 1 : 0) - (PressedAction(PadAction.PrevDimension) ? 1 : 0);
            if (step != 0)
                for (int k = 1; k < count; k++)
                {
                    int d = ((current + step * k) % count + count) % count;
                    if (usable(d)) return d;
                }
            return -1;
        }

        /// <summary>While the right stick is on its way to a flick: the dimension it would shift to, or -1.</summary>
        public static int PreviewDimension(int count)
        {
            Refresh();
            if (_preview == Vector2.zero || NavActive || Capturing || count < 2) return -1;
            // The dimension mapped to the flick the stick is heading for.
            var flick = PadMap.FlickAt(Sector(_preview));
            for (int d = 0; d < count && d < 9; d++) if (PadMap.Get(PadAction.Dimension1 + d) == flick) return d;
            return -1;
        }

        /// <summary>
        /// The dimension a right-stick flick points at, always on a number pad's layout whatever the
        /// number of dimensions (user's rule, as on the controller diagram): up-left 7, up 8, up-right 9,
        /// left 4, right 6, down-left 1, down 2, down-right 3; 5 is the stick click. The flick picks the
        /// nearest of the 8 directions; -1 if that dimension isn't in this maze.
        /// </summary>
        public static int DimensionToward(Vector2 dir, int count)
        {
            if (dir.sqrMagnitude < 0.0001f) return -1;
            // 0 = right, then every 45° anticlockwise.
            int sector = Mathf.RoundToInt(Mathf.Atan2(dir.y, dir.x) / (Mathf.PI / 4f));
            sector = ((sector % 8) + 8) % 8;
            int[] keypad = { 6, 9, 8, 7, 4, 1, 2, 3 };
            int d = keypad[sector] - 1;
            return d < count ? d : -1;
        }

        /// <summary>
        /// How to reach a dimension with the right stick, for prompts: "flick the right stick up-left",
        /// or "click the right stick" for dimension 5 (the number pad layout, whatever the count).
        /// In the language in use: callers put it in their sentence as it is.
        /// </summary>
        public static string FlickHint(int dimension, int count)
        {
            // A custom controller map: name the control mapped to that dimension.
            var mapped = dimension >= 0 && dimension < 9 ? PadMap.Get(PadAction.Dimension1 + dimension) : PadIn.None;
            if (mapped != PadMap.Default(PadAction.Dimension1 + Mathf.Clamp(dimension, 0, 8)))
                return mapped == PadIn.None ? Loc.T("(no control mapped)") : PadMap.IsFlick(mapped) ? FlickPhrase(mapped) : Loc.F($"press {PadMap.Name(mapped)}");
            int x = dimension % 3 - 1, y = dimension / 3 - 1;   // (dimension 1 is bottom-left)
            if (x == 0 && y == 0) return Loc.T("click the right stick");
            return FlickPhrase(PadMap.FlickAt(Sector(new Vector2(x, y))));
        }

        // (One whole phrase per direction, so each can be translated as it reads best.)
        static string FlickPhrase(PadIn flick) => flick switch
        {
            PadIn.RsUp => Loc.T("flick the right stick up"),
            PadIn.RsUpRight => Loc.T("flick the right stick up-right"),
            PadIn.RsRight => Loc.T("flick the right stick right"),
            PadIn.RsDownRight => Loc.T("flick the right stick down-right"),
            PadIn.RsDown => Loc.T("flick the right stick down"),
            PadIn.RsDownLeft => Loc.T("flick the right stick down-left"),
            PadIn.RsLeft => Loc.T("flick the right stick left"),
            _ => Loc.T("flick the right stick up-left"),
        };

        // ---------------- Menus (PadNav reads these) ----------------

        internal static bool APressed { get { Refresh(); return _a && !_aWas && !Capturing; } }
        // (The on-screen keyboard: X backspace, Y space, B close.)
        internal static bool XPressed { get { Refresh(); return _x && !_xWas && !Capturing; } }
        internal static bool YPressed { get { Refresh(); return _y && !_yWas && !Capturing; } }
        internal static bool BPressed { get { Refresh(); return _b && !_bWas && !Capturing; } }
        internal static Vector2 NavStick { get { var p = Pad; return p == null || Capturing ? Vector2.zero : p.leftStick.ReadValue(); } }
        internal static Vector2 ScrollStick { get { var p = Pad; return p == null || Capturing ? Vector2.zero : p.rightStick.ReadValue(); } }
        internal static bool DUp => _dUp && !Capturing;
        internal static bool DDown => _dDown && !Capturing;
        internal static bool DLeft => _dLeft && !Capturing;
        internal static bool DRight => _dRight && !Capturing;

        // ---------------- Names ----------------

        /// <summary>
        /// What a control is called on this kind of controller, in the language in use (drawn as it
        /// is, not translated again). Names that are words are translated; letters and LB, RT, L1,
        /// R3 and the like are the same in every language.
        /// </summary>
        public static string Name(PadControl c, PadKind k)
        {
            bool ps = k == PadKind.PlayStation, xbox = k == PadKind.Xbox;
            switch (c)
            {
                case PadControl.A: return ps ? Loc.T("Cross") : "A";
                case PadControl.B: return ps ? Loc.T("Circle") : "B";
                case PadControl.X: return ps ? Loc.T("Square") : "X";
                case PadControl.Y: return ps ? Loc.T("Triangle") : "Y";
                case PadControl.LB: return xbox ? Loc.Keep("LB") : "L1";
                case PadControl.RB: return xbox ? Loc.Keep("RB") : "R1";
                case PadControl.LT: return xbox ? Loc.Keep("LT") : "L2";
                case PadControl.RT: return xbox ? Loc.Keep("RT") : "R2";
                case PadControl.View: return ps ? Loc.T("Create") : Loc.T("View");
                case PadControl.Menu: return ps ? Loc.T("Options") : Loc.T("Menu");
                case PadControl.LeftStick: return Loc.T("Left stick");
                case PadControl.RightStick: return Loc.T("Right stick");
                case PadControl.L3: return xbox ? Loc.T("Left stick click") : "L3";
                case PadControl.R3: return xbox ? Loc.T("Right stick click") : "R3";
                default: return Loc.T("D-pad");
            }
        }

        public static string Name(PadControl c) => Name(c, Kind);

        /// <summary>A controller prompt for an action, from the controller map ("Y", "Hold View", "Left stick up / RT"...), or "" if it has none.</summary>
        public static string Hint(GameAction a)
        {
            string N(PadAction p) => PadMap.Name(PadMap.Get(p));
            string Both(string x, string y) => x.Length > 0 && y.Length > 0 ? $"{x} / {y}" : x + y;
            switch (a)
            {
                case GameAction.WalkForward: return Both(N(PadAction.WalkForward), N(PadAction.WalkHold));
                case GameAction.TurnLeft: return N(PadAction.TurnLeft);
                case GameAction.TurnRight: return N(PadAction.TurnRight);
                case GameAction.TurnAround: return N(PadAction.TurnAround);
                case GameAction.Map: return N(PadAction.Map);
                case GameAction.FirstPerson: return N(PadAction.FirstPerson);
                case GameAction.NewMaze: return N(PadAction.NewMaze);
                case GameAction.Restart: return N(PadAction.Restart).Length > 0 ? Loc.F($"Hold {N(PadAction.Restart)}") : "";
                case GameAction.TitleScreen: return MenusUp ? Name(PadControl.B) : N(PadAction.Pause);
                case GameAction.PushToTalk: return N(PadAction.PushToTalk).Length > 0 ? Loc.F($"Hold {N(PadAction.PushToTalk)}") : "";
                case GameAction.Action: return N(PadAction.NewMaze);
                case GameAction.ZoomIn:
                case GameAction.ZoomOut: return N(PadAction.Zoom).Length > 0 ? Loc.F($"{N(PadAction.Zoom)} (cycles the 3 views)") : "";
                default:
                    int d = KeyBindings.DimensionOf(a);
                    return d >= 0 ? N(PadAction.Dimension1 + d) : "";
            }
        }
    }
}
