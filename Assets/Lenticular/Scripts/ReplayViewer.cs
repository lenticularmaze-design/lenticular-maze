using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>
    /// The replay viewer (user's design, 2026-11-20): watch a record's run in its own maze, played back
    /// from its recording. Play / pause is one button (it shows what it will do), rewind and fast
    /// forward scan while held, and the playback speed steps through 0.1×, 0.25×, 0.5×, 1×, 1.5× and 2×.
    /// A bar shows where you are; click or drag it to jump. The camera follows the runner, switching
    /// dimension with them; the maps and zoom work as in play (the runner can't be moved).
    ///
    /// Controls: controller A play / pause, LB rewind, RB fast forward, right stick drags the bar,
    /// D-pad up / down faster / slower, B leave (with a confirmation). Keyboard: Enter (or numpad Enter)
    /// or Space play / pause, Left, Right, Up, Down, Esc. Or click the buttons.
    /// </summary>
    public class ReplayViewer : MonoBehaviour
    {
        public static ReplayViewer Instance { get; private set; }
        public static bool Active => Instance != null;

        static readonly float[] Speeds = { 0.1f, 0.25f, 0.5f, 1f, 1.5f, 2f };
        static readonly string[] SpeedNames = { "0.1×", "0.25×", "0.5×", "1×", "1.5×", "2×" };
        const int NormalSpeed = 3;
        /// <summary>How fast rewind and fast forward scan (times real time).</summary>
        const float ScanSpeed = 4f;
        /// <summary>The right stick's drag of the bar: its deadzone, and how long a full push takes to cross the whole run.</summary>
        const float StickDeadzone = 0.15f, StickSweepSeconds = 4f;

        MazeWorld _world;
        RunReplay _replay;
        RecordBook.Entry _entry;
        string _who, _status;
        bool _verified;
        System.Action _onExit;

        Transform _figure;
        RemoteRunner _runner;
        Transform _cameraWas;
        ThirdPersonCamera _cam;

        float _t;
        bool _playing;
        int _speed = NormalSpeed;
        bool _confirmExit;
        bool _mouseRewind, _mouseForward, _scrubbing;
        bool _dUpWas, _dDownWas, _bWas = true, _aWas = true;
        Rect _rewindRect, _forwardRect, _barRect;
        GUIStyle _btn, _btnBig, _label, _small, _title, _tally;
        int[] _counts; // perfect, early, late, boosts (the run's timed turns and shifts)

        // For the momentum ring (MomentumBar), which follows the watched runner and shows the run's momentum.
        public RunReplay Replay => _replay;
        public Transform Figure => _figure;
        public float RunTime => _t;
        public bool Confirming => _confirmExit;
        /// <summary>The control panel's height (UI units, from the bottom), for things kept above it.</summary>
        public const float PanelHeight = 210f + 24f;

        /// <summary>A timing's colour: cyan a boost, gold perfect, red → yellow by how much speed it kept.</summary>
        public static Color TimingColor(RunReplay.TimingMark m)
            => m.boost > 0f ? new Color(0.45f, 1f, 0.95f) : m.Perfect ? new Color(1f, 0.86f, 0.25f)
             : MomentumBar.SpeedColor(Mathf.Lerp(Speedrun.BaseSpeed, 1f, m.keep));

        /// <summary>Start watching (the maze already built for the record's seed and mode).</summary>
        public static void Begin(MazeWorld world, ThirdPersonCamera cam, RunReplay replay, RecordBook.Entry entry, string who, bool verified, string status, System.Action onExit)
        {
            if (Instance != null) Instance.Finish(false);
            var v = new GameObject("Replay viewer").AddComponent<ReplayViewer>();
            Instance = v;
            v._world = world; v._cam = cam; v._replay = replay; v._entry = entry; v._who = who; v._verified = verified; v._status = status; v._onExit = onExit;
            v.Setup();
        }

        void Setup()
        {
            // The watched runner: a figure of your own runner, solid, on the runner's layer (seen in every dimension).
            var go = new GameObject("Replay runner");
            go.layer = _world.mover.gameObject.layer;
            _runner = go.AddComponent<RemoteRunner>();
            _runner.moveSpeed = _world.mover.moveSpeed;
            RunnerLibrary.Build(_world.RunnerIndex, go.transform, go.layer, _world.litShader, _world.watercolorShader, _world.auraShader);
            _figure = go.transform;
            // Your own runner stays out of sight at the start; the camera follows the figure.
            foreach (var r in _world.mover.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            _world.goal.enabled = false;   // (no clock, falls or finish: nothing's being played)
            _world.SetControls(false);
            if (_cam != null) { _cameraWas = _cam.target; _cam.target = _figure; }
            _t = 0f;
            _playing = false;   // (opens paused at the start: PLAY begins it)
            MomentumBar.Ensure(_world);
            _counts = new int[4];
            foreach (var m in _replay.Timings)
            {
                if (m.boost > 0f) _counts[3]++;
                if (m.Perfect) _counts[0]++; else if (m.early) _counts[1]++; else _counts[2]++;
            }
            Drive(true);
        }

        /// <summary>Leave: everything back as it was, then (if asked) back to the records.</summary>
        void Finish(bool callBack)
        {
            if (_cam != null && _cameraWas != null) _cam.target = _cameraWas;
            if (_world != null)
            {
                foreach (var r in _world.mover.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = false;
                _world.goal.enabled = true;
            }
            if (_figure != null) { RemoteRunner.DestroyAvatar(_figure.Find("Avatar")); Destroy(_figure.gameObject); }
            if (Instance == this) Instance = null;
            Destroy(gameObject);
            // (The button that left doesn't also press whatever the records page highlights: the menus wait until it's let go.)
            PadInput.CancelCapture();
            if (callBack) _onExit?.Invoke();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        float Duration => Mathf.Max(0.01f, _replay.Duration);

        public void TogglePlay()
        {
            if (!_playing && _t >= Duration - 0.001f) _t = 0f; // (at the end: play from the start)
            _playing = !_playing;
        }

        public void Faster() => _speed = Mathf.Min(Speeds.Length - 1, _speed + 1);
        public void Slower() => _speed = Mathf.Max(0, _speed - 1);

        void Update()
        {
            if (_world == null) { Finish(false); return; }
            if (!_world.mover.inputEnabled) { } // (stays off)
            _world.SetControls(false);

            var kb = Keyboard.current;
            bool a = PadInput.Pad != null && PadInput.Pad.buttonSouth.isPressed, b = PadInput.Pad != null && PadInput.Pad.buttonEast.isPressed;
            bool aPressed = a && !_aWas, bPressed = b && !_bWas;
            _aWas = a; _bWas = b;
            bool dUp = PadInput.Pad != null && PadInput.Pad.dpad.up.isPressed, dDown = PadInput.Pad != null && PadInput.Pad.dpad.down.isPressed;
            bool upPressed = (dUp && !_dUpWas) || (kb != null && kb.upArrowKey.wasPressedThisFrame);
            bool downPressed = (dDown && !_dDownWas) || (kb != null && kb.downArrowKey.wasPressedThisFrame);
            _dUpWas = dUp; _dDownWas = dDown;
            bool esc = kb != null && kb.escapeKey.wasPressedThisFrame;
            bool enter = kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame);

            if (_confirmExit)
            {
                if (aPressed || enter) { Finish(true); return; }
                if (bPressed || esc) _confirmExit = false;
                return;
            }
            if (bPressed || esc) { _confirmExit = true; _playing = false; return; }
            if (aPressed || enter || (kb != null && kb.spaceKey.wasPressedThisFrame)) TogglePlay();
            if (upPressed) Faster();
            if (downPressed) Slower();

            bool rewind = _mouseRewind || (kb != null && kb.leftArrowKey.isPressed) || (PadInput.Pad != null && PadInput.Pad.leftShoulder.isPressed);
            bool forward = _mouseForward || (kb != null && kb.rightArrowKey.isPressed) || (PadInput.Pad != null && PadInput.Pad.rightShoulder.isPressed);
            float dt = Time.unscaledDeltaTime;
            bool scanning = rewind != forward;
            // The right stick drags the bar's knob, like the mouse: further over, faster (full over: the
            // whole run in StickSweepSeconds), and the run holds still under it like a mouse drag.
            float rx = PadInput.Pad != null ? PadInput.Pad.rightStick.ReadValue().x : 0f;
            bool stickDrag = Mathf.Abs(rx) > StickDeadzone;
            if (stickDrag)
            {
                float k = (Mathf.Abs(rx) - StickDeadzone) / (1f - StickDeadzone);
                _t += Mathf.Sign(rx) * k * k * Duration / StickSweepSeconds * dt;
            }
            else if (scanning) _t += (forward ? 1f : -1f) * ScanSpeed * dt;
            else if (_playing && !_scrubbing) _t += Speeds[_speed] * dt;
            if (_t >= Duration) { _t = Duration; if (_playing && !scanning && !stickDrag) _playing = false; }
            if (_t < 0f) _t = 0f;
            Drive(scanning || _scrubbing || stickDrag);
        }

        /// <summary>Put the figure where the run was at this moment (and the view in its dimension).</summary>
        void Drive(bool jump)
        {
            _replay.At(_t, out var cellPos, out int facing, out int dim);
            var u = _world.universes;
            if (dim >= 0 && dim < u.ActiveCount && u.Current != dim) u.SnapTo(dim);
            var maze = u.CurrentUniverse.maze;
            var o = maze.CellCenter(Vector2Int.zero);
            var ex = maze.CellCenter(Vector2Int.right) - o;
            var ey = maze.CellCenter(Vector2Int.up) - o;
            var pos = o + ex * cellPos.x + ey * cellPos.y;
            pos.y = _world.mover.transform.position.y;
            float rate = _playing ? Speeds[_speed] : 1f;
            float yaw = jump ? ((Cardinal)facing).Yaw()
                : Mathf.LerpAngle(_figure.eulerAngles.y, ((Cardinal)facing).Yaw(), 1f - Mathf.Exp(-Time.unscaledDeltaTime * 18f * rate));
            _figure.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            bool moving = _replay.MovingAt(_t) && (_playing || jump);
            _runner.IsMoving = moving;
            _runner.moveSpeed = _world.mover.moveSpeed * Mathf.Max(0.3f, _replay.SpeedAt(_t)) * (jump ? ScanSpeed : rate);
        }

        // ---------------- The controls ----------------

        void InitStyles()
        {
            if (_btn != null) return;
            _btn = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
            _btnBig = UiLook.Hero(new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold });
            _label = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _label.normal.textColor = Color.white;
            _small = new GUIStyle(GUI.skin.label) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            _small.normal.textColor = new Color(0.8f, 0.8f, 0.86f);
            _title = new GUIStyle(_label) { fontSize = 18 };
            _tally = new GUIStyle(_small) { fontSize = 15, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
        }

        bool Button(Rect r, string text, GUIStyle style)
        {
            UiLook.Back(r, style);
            return GUI.Button(r, text, style);
        }

        static string Clock(float t) => TimeFormat.Thousandths(t);

        void OnGUI()
        {
            if (_replay == null) return;
            UiScale.Begin();
            InitStyles();
            GUI.depth = -60;
            var ev = Event.current;

            const float w = 1040f, h = PanelHeight - 24f;
            var panel = new Rect((UiScale.W - w) / 2f, UiScale.H - h - 24f, w, h);
            UiLook.Panel(panel, new Color(0.05f, 0.04f, 0.1f, 0.9f));

            // Whose run, and whether it checked out. (_who is a player's name, or "You" already translated; _status was translated when it was made.)
            var mode = Loc.T(GameModes.Label((GameMode)_entry.mode));
            _title.normal.textColor = Color.white;
            TextFit.Label(new Rect(panel.x + 20f, panel.y + 10f, panel.width - 40f, 26f),
                Loc.F($"REPLAY  ·  {_who}  ·  seed {_entry.seed}  ·  {mode}  ·  {Clock(_entry.time)}"), _title);
            _small.normal.textColor = _verified ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.6f, 0.45f);
            TextFit.Label(new Rect(panel.x + 20f, panel.y + 36f, panel.width - 40f, 22f), _status, _small);

            // The bar: where you are in the run. Click or drag to jump.
            _barRect = new Rect(panel.x + 30f, panel.y + 80f, panel.width - 60f, 14f);
            UiLook.Chip(_barRect, new Color(1f, 1f, 1f, 0.14f), 7f);
            float f = Mathf.Clamp01(_t / Duration);
            // Each timed turn and shift as a mark above the bar, in its timing's colour (dimmer ahead of now).
            foreach (var m in _replay.Timings)
            {
                var col = TimingColor(m);
                if (m.at > _t) col.a = 0.4f;
                float mx = _barRect.x + _barRect.width * Mathf.Clamp01(m.at / Duration);
                float mh = m.boost > 0f || m.Perfect ? 12f : 8f;
                GUI.DrawTexture(new Rect(mx - 1.5f, _barRect.y - 4f - mh, 3f, mh), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, col, 0f, 0f);
            }
            if (f > 0f) UiLook.Chip(new Rect(_barRect.x, _barRect.y, Mathf.Max(14f, _barRect.width * f), _barRect.height), new Color(1f, 0.82f, 0.3f, 0.95f), 7f);
            var knob = new Rect(_barRect.x + _barRect.width * f - 11f, _barRect.center.y - 11f, 22f, 22f);
            UiLook.Chip(knob, Color.white, 11f);
            var grab = new Rect(_barRect.x - 8f, _barRect.y - 12f, _barRect.width + 16f, _barRect.height + 24f);
            if (!_confirmExit && ev.type == EventType.MouseDown && ev.button == 0 && grab.Contains(ev.mousePosition)) { _scrubbing = true; ev.Use(); }
            if (_scrubbing && (ev.type == EventType.MouseDrag || ev.type == EventType.MouseDown))
                _t = Mathf.Clamp01((ev.mousePosition.x - _barRect.x) / _barRect.width) * Duration;

            // Time, speed of play, and the runner's speed then.
            float ty = panel.y + 102f;
            _label.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(panel.x + 30f, ty, 320f, 30f), $"{Clock(_t)}  /  {Clock(Duration)}", _label);
            // The run's timings in all (the key to the marks' colours).
            {
                string[] names = { Loc.T("PERFECT"), Loc.T("EARLY"), Loc.T("LATE"), Loc.T("BOOSTS") };
                Color[] cols = { new Color(1f, 0.86f, 0.25f), MomentumBar.SpeedColor(Mathf.Lerp(Speedrun.BaseSpeed, 1f, 0.5f)),
                                 MomentumBar.SpeedColor(Speedrun.BaseSpeed), new Color(0.45f, 1f, 0.95f) };
                float cx = panel.center.x - 210f;
                for (int i = 0; i < 4; i++)
                {
                    GUI.DrawTexture(new Rect(cx, ty + 9f, 12f, 12f), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, cols[i], 0f, 3f);
                    _tally.normal.textColor = Color.Lerp(cols[i], Color.white, 0.3f);
                    TextFit.Label(new Rect(cx + 16f, ty - 4f, 92f, 38f), $"{_counts[i]} {names[i]}", _tally);
                    cx += 106f;
                }
            }
            _label.alignment = TextAnchor.MiddleRight;
            float sp = _replay.SpeedAt(_t);
            TextFit.Label(new Rect(panel.xMax - 350f, ty, 320f, 30f), sp > 0f ? Loc.F($"runner {sp:0.00}×") : Loc.T("runner standing"), _label);
            _label.alignment = TextAnchor.MiddleCenter;

            // Buttons: rewind (hold), play / pause, fast forward (hold), slower, speed, faster, leave.
            float by = panel.y + 138f, bh = 46f;
            float x = panel.center.x - 460f;
            _rewindRect = new Rect(x, by, 110f, bh); x += 120f;
            var play = new Rect(x, by, 160f, bh); x += 170f;
            _forwardRect = new Rect(x, by, 110f, bh); x += 140f;
            var slower = new Rect(x, by, 60f, bh); x += 66f;
            var speedRect = new Rect(x, by, 90f, bh); x += 96f;
            var faster = new Rect(x, by, 60f, bh); x += 100f;
            var leave = new Rect(x, by, 120f, bh);

            bool en = GUI.enabled;
            GUI.enabled = en && !_confirmExit;
            UiLook.Back(_rewindRect, _btn); GUI.Label(_rewindRect, "◀◀", _label);
            UiLook.Back(_forwardRect, _btn); GUI.Label(_forwardRect, "▶▶", _label);
            if (Button(play, _playing ? Loc.T("❚❚  PAUSE") : Loc.T("▶  PLAY"), _btnBig)) TogglePlay();
            if (Button(slower, "–", _btn)) Slower();
            if (Button(faster, "+", _btn)) Faster();
            if (Button(leave, Loc.T("LEAVE"), _btn)) { _confirmExit = true; _playing = false; }
            GUI.enabled = en;
            TextFit.Label(speedRect, SpeedNames[_speed], _label);
            // Rewind and fast forward work while the mouse button is held on them.
            if (!_confirmExit && ev.type == EventType.MouseDown && ev.button == 0)
            {
                if (_rewindRect.Contains(ev.mousePosition)) { _mouseRewind = true; ev.Use(); }
                else if (_forwardRect.Contains(ev.mousePosition)) { _mouseForward = true; ev.Use(); }
            }
            if (ev.rawType == EventType.MouseUp) { _mouseRewind = _mouseForward = false; _scrubbing = false; }

            _small.normal.textColor = new Color(0.8f, 0.8f, 0.86f);
            string hint = PadInput.UsingGamepad
                ? Loc.F($"{PadInput.Name(PadControl.A)} play / pause  ·  {PadInput.Name(PadControl.LB)} rewind  ·  {PadInput.Name(PadControl.RB)} fast forward  ·  right stick drag  ·  D-pad up / down speed  ·  {PadInput.Name(PadControl.B)} leave")
                : Loc.T("Enter / Space play / pause  ·  ← rewind  ·  → fast forward  ·  ↑ / ↓ speed  ·  Esc leave  ·  drag the bar to jump");
            TextFit.Label(new Rect(panel.x + 20f, panel.yMax - 28f, panel.width - 40f, 28f), hint, _small);

            if (_confirmExit) DrawConfirm();
        }

        void DrawConfirm()
        {
            const float w = 600f, h = 190f;
            var win = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            UiLook.Window(win, new Color(0.06f, 0.05f, 0.1f, 0.97f));
            TextFit.Label(new Rect(win.x, win.y + 20f, win.width, 32f), Loc.T("LEAVE THE REPLAY?"), _label);
            if (Button(new Rect(win.center.x - 250f, win.y + 80f, 220f, 56f), Loc.T("LEAVE"), _btnBig)) Finish(true);
            else if (Button(new Rect(win.center.x + 30f, win.y + 80f, 220f, 56f), Loc.T("KEEP WATCHING"), _btn)) _confirmExit = false;
            _small.normal.textColor = new Color(0.8f, 0.8f, 0.86f);
            TextFit.Label(new Rect(win.x, win.yMax - 36f, win.width, 22f),
                PadInput.UsingGamepad ? Loc.F($"{PadInput.Name(PadControl.A)} leave  ·  {PadInput.Name(PadControl.B)} keep watching") : Loc.T("Enter leave  ·  Esc keep watching"), _small);
        }
    }
}
