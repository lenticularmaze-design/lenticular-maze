using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lenticular
{
    /// <summary>
    /// Follows the player from behind and high above the (3 m) maze walls, looking down and
    /// slightly ahead. It turns with the player's smooth swing. Being above the walls, it can
    /// always see the player; as a fallback, if a wall of the current dimension still gets in
    /// the way, the camera slides in closer.
    /// In first-person mode (toggled in game with the First-person key, Shift by default; saved) it sits at eye
    /// level instead, with a gentle head bob while walking; the runner is hidden but still casts
    /// its shadow.
    /// Zoom: three views, a step per wheel notch or Zoom out / Zoom in key (numpad -/+ by default), with a swoop between them.
    /// In: the normal view behind the runner. Mid: higher and further back, still behind the runner
    /// and turning with them. Out: the whole maze from over its middle, facing north like the maps,
    /// holding still (it doesn't turn with the runner). Swooping back in follows the runner
    /// smoothly even while they're moving.
    /// </summary>
    public class ThirdPersonCamera : MonoBehaviour
    {
        public Transform target;
        public UniverseManager universes;

        // Steep enough that a wall right behind the player (1.5 m away) never hides them,
        // feet included: needs height >= 3.2 x (distance - 0.4) with 3 m walls.
        public float distance = 2.5f;     // metres behind the player
        public float height = 8.5f;       // camera height above the floor (walls are 3 m)
        public float lookHeight = 1f;     // height of the point the camera aims at
        public float lookAhead = 2.5f;    // aim this far in front of the player
        public float castHeight = 1.8f;   // where the wall check's line starts (player's head)
        public float probeRadius = 0.15f; // camera "size" when checking for walls
        public float wallPadding = 0.2f;  // stay this far off a wall
        [Tooltip("The wall check only looks above this height (the maze's walls are 3 m): see FollowPosition.")]
        public float wallTop = 3.05f;

        [Header("First person")]
        public float eyeHeight = 1.6f;
        public float eyeForward = 0.12f;
        [Tooltip("Degrees the view tilts down, so holes in the floor stay in sight.")]
        public float eyePitch = 8f;
        public float firstPersonFov = 70f;
        public float bobHeight = 0.035f;
        public float bobSpeed = 10f;

        const string FirstPersonKey = "Lenticular.FirstPerson";
        static int s_firstPerson = -1; // -1 = not read from prefs yet

        // The zoom the player last chose this session (kept in memory only: the game starts zoomed in).
        static int s_sessionLevel;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_firstPerson = -1; s_sessionLevel = 0; SteersByScreen = false; FreeLookOn = false; }

        /// <summary>First-person view on or off (saved).</summary>
        public static bool FirstPerson
        {
            get
            {
                if (s_firstPerson < 0) s_firstPerson = PlayerPrefs.GetInt(FirstPersonKey, 0) != 0 ? 1 : 0;
                return s_firstPerson == 1;
            }
            set
            {
                s_firstPerson = value ? 1 : 0;
                PlayerPrefs.SetInt(FirstPersonKey, s_firstPerson);
                PlayerPrefs.Save();
            }
        }

        Camera _cam;
        float _baseFov;
        CardinalMover _mover;
        float _bob;
        Transform _hiddenAvatar;
        readonly Dictionary<Renderer, ShadowCastingMode> _hidden = new Dictionary<Renderer, ShadowCastingMode>();

        void Awake()
        {
            _cam = GetComponent<Camera>();
            if (_cam != null) _baseFov = _cam.fieldOfView;
            MazeGoal.RunStarted += ZoomForNewRun;
        }

        void OnDestroy() => MazeGoal.RunStarted -= ZoomForNewRun;

        /// <summary>
        /// Every run (a new maze, a restart, every online round, Party Night's included) starts at the
        /// zoom you last chose this session (no swoop). Only Challenge rules start zoomed in (zooming
        /// out there reveals the maze and starts the clock); your choice is kept for the next run.
        /// </summary>
        void ZoomForNewRun()
        {
            if (_goal == null) _goal = FindAnyObjectByType<MazeGoal>();
            bool challenge = _goal != null && _goal.world != null && _goal.world.ChallengeRules;
            _level = challenge ? 0 : s_sessionLevel;
            _blend = _level;
        }

        MazeGoal _goal;

        /// <summary>
        /// May the view zoom out right now? Always, the countdown before an online round's GO included
        /// (user's rule, 2026-11-20). In Challenge rules zooming out reveals the maze, so it starts the
        /// clock, just as opening the full map does.
        /// </summary>
        bool AllowZoomOut()
        {
            if (_goal == null) _goal = FindAnyObjectByType<MazeGoal>();
            if (_goal != null && _goal.world != null && _goal.world.ChallengeRules && !_goal.Timing && !_goal.Solved) _goal.StartClock();
            return true;
        }

        void OnDisable()
        {
            // The title screen takes over the camera: show the runner and restore the lens.
            SteersByScreen = false;
            ShowAvatar();
            if (_cam != null) _cam.fieldOfView = _baseFov;
        }

        [Header("Zoom (three views: in behind the runner, mid, out over the whole maze)")]
        [Tooltip("Mid view: camera height above the floor.")]
        public float midHeight = 17f;
        [Tooltip("Mid view: metres behind the runner.")]
        public float midDistance = 7f;
        [Tooltip("Mid view: aim this far in front of the runner.")]
        public float midLookAhead = 1.5f;
        [Tooltip("Overview pitch: degrees the view looks down when zoomed out.")]
        public float overviewPitch = 62f;
        [Tooltip("Seconds the swoop from one view to the next takes.")]
        public float swoopTime = 0.75f;
        [Tooltip("Extra height (as a share of the height gained) the camera rises through mid-swoop, so it arcs rather than sliding.")]
        public float swoopArc = 0.12f;

        int _level;       // 0 = in, 1 = mid, 2 = out (the whole-maze view)
        float _blend;     // the view shown, 0..2, easing toward _level (one level per swoopTime)

        /// <summary>(HitchTest) Straight to a zoom level; not remembered.</summary>
        internal void SetZoomForTest(int level) { _level = level; _blend = level; }

        /// <summary>Zoomed out to the whole-maze view?</summary>
        public bool ZoomedOut => _level == 2;

        /// <summary>
        /// Zoomed right out (the whole-maze view, which always faces north and holds still): the runner steers by the
        /// screen, not by the way it faces (the owner's design, 2026-12-02). See CardinalMover.SteersByScreen.
        /// </summary>
        public static bool SteersByScreen { get; private set; }
        /// <summary>The zoom level: 0 = behind the runner, 1 = mid (higher, still following the runner), 2 = the whole maze.</summary>
        public int ZoomLevel => _level;
        /// <summary>The view shown, 0..2 (between levels while swooping).</summary>
        public float Zoom => _blend;

        void Update()
        {
            // In game, the First-person key (Shift by default) switches the view (saved).
            if (!TitleScreen.Blocking && KeyBindings.WasPressed(GameAction.FirstPerson)) FirstPerson = !FirstPerson;

            // Zoom: three views, one step per wheel notch or key press. Wheel down or the Zoom out key
            // (numpad - by default) goes out; wheel up or Zoom in (numpad +) comes back in. The wheel
            // can't be rebound; the keys can (Controls).
            // (Zooming in from the close view goes on into first person, and zooming out of first person comes back to it.)
            if (!TitleScreen.Blocking && FirstPerson)
            {
                var m = UnityEngine.InputSystem.Mouse.current;
                bool outAsk = (m != null && m.scroll.ReadValue().y < -0.01f) || KeyBindings.WasPressed(GameAction.ZoomOut);
                if (outAsk) { FirstPerson = false; _level = 0; _blend = 0f; s_sessionLevel = 0; }
            }
            else if (!TitleScreen.Blocking)
            {
                int ask = 0; // +1 out, -1 in
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (mouse != null)
                {
                    float wheel = mouse.scroll.ReadValue().y;
                    if (wheel < -0.01f) ask = 1; else if (wheel > 0.01f) ask = -1;
                }
                if (KeyBindings.WasPressed(GameAction.ZoomOut)) ask = 1;
                if (KeyBindings.WasPressed(GameAction.ZoomIn)) ask = -1;
                if (PadInput.ZoomCycle) // (controller B: one button goes round the three views)
                {
                    if (_level < 2 && AllowZoomOut()) _level++;
                    else _level = 0;
                    ask = 0;
                }
                int before = _level;
                if (ask > 0 && _level < 2 && AllowZoomOut()) _level++;
                else if (ask < 0 && _level > 0) _level--;
                else if (ask < 0 && _level == 0 && _blend < 0.05f) FirstPerson = true; // (in past the close view: first person)
                if (_level != before || PadInput.ZoomCycle) s_sessionLevel = _level; // (remembered for the next run, this session)
            }
            _blend = Mathf.MoveTowards(_blend, _level, Time.unscaledDeltaTime / Mathf.Max(0.05f, swoopTime * 100f / GameSettings.ZoomSpeed)); // (Gameplay Settings: zoom transition speed)
            SteersByScreen = _level == 2 && !FirstPerson && isActiveAndEnabled;
            UpdateFreeLook();
        }

        // ---------------- Free look (the owner's design, 2026-12-02) ----------------
        // In the close and mid views the mouse swings the camera round the runner (so they always stay on screen),
        // at that zoom's distance; it keeps following them as they move. Leave the mouse still for FreeLookReturn
        // seconds, or left-click (the "Home camera" pop-up by the compass, MazeHud.DrawHomeHint), and the view
        // goes back to the standard one for that zoom; the mouse can't move it again until it's back. Not in first
        // person or the whole-maze view. While it's on, moving the mouse never shows the pointer
        // (TitleScreen.UpdateMatchCursor), and the pointer is held in the window.

        const float FreeLookReturn = 5f;        // seconds of a still mouse before the view goes back by itself
        const float FreeLookDegPerPixel = 0.12f; // mouse sensitivity
        const float FreeLookEase = 0.45f;       // seconds (roughly) the view takes to settle back by itself
        const float FreeLookHomeEase = 0.2f;    // the same after a left click
        const float HighestLook = 85f;          // degrees above level, at most (never right overhead)

        float _lookYaw, _lookPitch;   // the swing from the standard view: round the runner, and up (+) or down in degrees
        float _lookYawVel, _lookPitchVel;
        float _lookMovedAt = -100f;
        bool _homing, _homingFast;    // going back to the standard view (the mouse waits till it's there)

        // Steadiness (2026-12-02: the owner saw the view stutter while running, while the build's frames were perfectly
        // even; free look took every count of the mouse at once). The look the mouse asks for (_want*) is eased to
        // (_lookYaw/_lookPitch shown) over FreeLookGlide; from the standard view, the mouse has to move FreeLookStartPx
        // within FreeLookStartWindow before the view moves at all (a hand resting on it does nothing); and for a few frames
        // after free look comes back on or the pointer is locked again (the map closing, say), movement is ignored
        // (locking the pointer can report a jump of its own).
        const float FreeLookGlide = 0.05f, FreeLookStartPx = 10f, FreeLookStartWindow = 0.3f;
        const int FreeLookSettleFrames = 3;
        float _wantYaw, _wantPitch;
        Vector2 _nudge; float _nudgeSince = -1f;
        int _ignoreFrames;
        bool _wasOn; CursorLockMode _lockWas;
        bool _lmbWas;

        bool AtHome => _lookYaw == 0f && _lookPitch == 0f && _wantYaw == 0f && _wantPitch == 0f;

        /// <summary>The mouse is turning the view right now (so moving it shows no pointer).</summary>
        public static bool FreeLookOn { get; private set; }

        /// <summary>The camera is off its standard view and a left click would bring it home (the HUD shows the pop-up).</summary>
        public static bool HomeHintShowing { get; private set; }

        /// <summary>Is free look allowed right now (in play, close or mid view, nothing open over the game)?</summary>
        bool FreeLookAllowed()
        {
            if (TitleScreen.Blocking || FirstPerson || _level >= 2 || ReplayViewer.Active || !isActiveAndEnabled) return false;
            if (_goal == null) _goal = FindAnyObjectByType<MazeGoal>();
            var world = _goal != null ? _goal.world : null;
            if (world == null) return false;
            if (world.MenuOpen || (world.hud != null && world.hud.FullMapOpen)) return false;
            if (_goal.Solved) return false; // (the solved panel's buttons want the pointer)
            if (world.ChallengeRules && !_goal.Timing) return false; // (Challenge: looking round mustn't peek before the clock runs)
            return true;
        }

        void UpdateFreeLook()
        {
            FreeLookOn = FreeLookAllowed();
            if (FirstPerson || (_level == 2 && _blend >= 1.999f))
            {
                // First person and the whole-maze view: always the standard view (and it starts there next time).
                _lookYaw = _lookPitch = _lookYawVel = _lookPitchVel = _wantYaw = _wantPitch = 0f;
                _homing = _homingFast = false;
                HomeHintShowing = false;
                _nudge = Vector2.zero; _nudgeSince = -1f;
                return;
            }
            // Settle after free look comes back on, or the pointer is locked again.
            if (FreeLookOn != _wasOn || Cursor.lockState != _lockWas) _ignoreFrames = FreeLookSettleFrames;
            _wasOn = FreeLookOn; _lockWas = Cursor.lockState;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            bool lmb = mouse != null && mouse.leftButton.isPressed, clicked = lmb && !_lmbWas; // (held-state edge, like KeyBindings)
            _lmbWas = lmb;
            if (FreeLookOn && mouse != null && !_homing)
            {
                Vector2 d = mouse.delta.ReadValue();
                if (_ignoreFrames > 0) { _ignoreFrames--; d = Vector2.zero; }
                if (d.sqrMagnitude > 0.01f && AtHome)
                {
                    // From the standard view: only a real move starts it (the counts gathered so far are used, so nothing is lost).
                    if (_nudgeSince < 0f || Time.unscaledTime - _nudgeSince > FreeLookStartWindow) { _nudge = Vector2.zero; _nudgeSince = Time.unscaledTime; }
                    _nudge += d;
                    if (_nudge.magnitude < FreeLookStartPx) d = Vector2.zero;
                    else { d = _nudge; _nudge = Vector2.zero; _nudgeSince = -1f; }
                }
                if (d.sqrMagnitude > 0.01f)
                {
                    _lookMovedAt = Time.unscaledTime;
                    _wantYaw = Mathf.Repeat(_wantYaw + d.x * FreeLookDegPerPixel + 180f, 360f) - 180f;
                    _wantPitch -= d.y * FreeLookDegPerPixel; // (mouse up: the camera goes lower, to look up; the limits are applied with the pose)
                }
                // Left click: home now.
                if (!AtHome && clicked) { _homing = true; _homingFast = true; }
            }
            if (!AtHome && !_homing && Time.unscaledTime - _lookMovedAt >= FreeLookReturn) { _homing = true; _homingFast = false; }
            if (!_homing)
            {
                // The shown look glides to the one asked for.
                float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / FreeLookGlide);
                _lookYaw = Mathf.LerpAngle(_lookYaw, _wantYaw, k);
                _lookPitch = Mathf.Lerp(_lookPitch, _wantPitch, k);
                if (Mathf.Abs(Mathf.DeltaAngle(_lookYaw, _wantYaw)) < 0.001f) _lookYaw = _wantYaw;
                if (Mathf.Abs(_lookPitch - _wantPitch) < 0.001f) _lookPitch = _wantPitch;
            }
            if (_homing)
            {
                _wantYaw = _wantPitch = 0f;
                float ease = _homingFast ? FreeLookHomeEase : FreeLookEase;
                _lookYaw = Mathf.SmoothDampAngle(_lookYaw, 0f, ref _lookYawVel, ease, Mathf.Infinity, Time.unscaledDeltaTime);
                _lookPitch = Mathf.SmoothDamp(_lookPitch, 0f, ref _lookPitchVel, ease, Mathf.Infinity, Time.unscaledDeltaTime);
                if (Mathf.Abs(_lookYaw) < 0.05f && Mathf.Abs(_lookPitch) < 0.05f)
                {
                    _lookYaw = _lookPitch = _lookYawVel = _lookPitchVel = 0f;
                    _homing = _homingFast = false;
                    _lookMovedAt = -100f;
                }
            }
            HomeHintShowing = FreeLookOn && !AtHome && !_homing;
        }

        /// <summary>
        /// The free look on top of a standard view: the camera swung round the runner (the point it looks at) by the
        /// look's angles, so the runner stays on screen. It never drops below the wall tops (no wall can come between)
        /// and anything taller pulls it in, as the standard view does. Faded out on the way to the whole-maze view.
        /// </summary>
        void ApplyFreeLook(ref Vector3 position, ref Quaternion rotation)
        {
            float weight = Mathf.Clamp01(2f - _blend);
            if (weight <= 0f || AtHome || target == null) return;
            Vector3 pivot = target.position + Vector3.up * lookHeight;
            Vector3 off = position - pivot;
            float dist = off.magnitude;
            if (dist < 0.05f) return;
            // The height limits, as angles above level seen from the runner.
            float e0 = Mathf.Asin(Mathf.Clamp(off.y / dist, -1f, 1f)) * Mathf.Rad2Deg;
            float lowest = Mathf.Asin(Mathf.Clamp((target.position.y + wallTop + 0.6f - pivot.y) / dist, -1f, 1f)) * Mathf.Rad2Deg;
            lowest = Mathf.Min(Mathf.Max(lowest, 5f), e0);
            _lookPitch = Mathf.Clamp(_lookPitch, lowest - e0, Mathf.Max(HighestLook, e0) - e0);
            _wantPitch = Mathf.Clamp(_wantPitch, lowest - e0, Mathf.Max(HighestLook, e0) - e0);   // (so the mouse can't wind up past the limit)

            float yaw = _lookYaw * weight, up = _lookPitch * weight;
            var turn = Quaternion.AngleAxis(yaw, Vector3.up);
            Vector3 off1 = turn * off;
            Vector3 axis = Vector3.Cross(off1, Vector3.up);
            if (axis.sqrMagnitude < 1e-6f) return;
            axis.Normalize();
            var lift = Quaternion.AngleAxis(up, axis);
            if (((lift * off1).y - off1.y) * up < 0f) lift = Quaternion.AngleAxis(-up, axis); // (+ is always higher)
            var q = lift * turn;
            Vector3 swung = q * off;
            Vector3 forward = q * (rotation * Vector3.forward);
            rotation = Quaternion.LookRotation(forward, Vector3.up);

            // Something taller than the walls in the way: pull in, as the standard view does (checked above the wall tops).
            Vector3 dir = swung / dist;
            float clear = dir.y > 0.05f ? Mathf.Max(0f, (target.position.y + wallTop + probeRadius - pivot.y) / dir.y) : 0f;
            if (clear < dist - 0.01f)
            {
                Vector3 from = pivot + dir * clear;
                int mask = universes != null ? 1 << universes.CurrentUniverse.layer : Physics.DefaultRaycastLayers;
                if (Physics.SphereCast(from, probeRadius, dir, out var hit, dist - clear, mask, QueryTriggerInteraction.Ignore))
                {
                    position = from + dir * Mathf.Max(0.1f, hit.distance - wallPadding);
                    return;
                }
            }
            position = pivot + swung;
        }

        /// <summary>
        /// A view behind the runner (turning with them), pulled in if something taller than the walls gets in the way.
        /// The check looks along the line from the runner's head to the camera, but only from where that line clears the
        /// wall tops: the camera is always far above the 3 m walls, so a wall can never hide the runner. A wall right
        /// behind them is one they're walking through: after a shift partway through a step, the step finishes even if
        /// the new dimension has a wall across it. Checked from the head, that wall pulled the camera all the way down to
        /// the runner for a tenth of a second and back (the owner: the whole view stuttered; 2026-11-25).
        /// </summary>
        Vector3 FollowPosition(float h, float back)
        {
            Vector3 head = target.position + Vector3.up * castHeight;
            Vector3 desired = target.position + Vector3.up * h - target.forward * back;
            Vector3 offset = desired - head;
            float length = offset.magnitude;
            if (length > 0.001f)
            {
                Vector3 dir = offset / length;
                // (start where the line clears the wall tops, the probe's own size included)
                float clear = dir.y > 0.05f ? Mathf.Max(0f, (target.position.y + wallTop + probeRadius - head.y) / dir.y) : 0f;
                if (clear < length - 0.01f)
                {
                    Vector3 from = head + dir * clear;
                    int mask = universes != null ? 1 << universes.CurrentUniverse.layer : Physics.DefaultRaycastLayers;
                    if (Physics.SphereCast(from, probeRadius, dir, out var hit, length - clear, mask, QueryTriggerInteraction.Ignore))
                        desired = from + dir * Mathf.Max(0.1f, hit.distance - wallPadding);
                }
            }
            return desired;
        }

        /// <summary>The camera pose for one zoom level (0 in, 1 mid, 2 out).</summary>
        bool LevelPose(int level, out Vector3 position, out Quaternion rotation)
        {
            if (level == 2 && Overview(out position, out var overLook))
            {
                rotation = Quaternion.LookRotation(overLook - position, Vector3.up);
                return true;
            }
            bool mid = level == 1;
            position = FollowPosition(mid ? midHeight : height, mid ? midDistance : distance);
            var look = target.position + Vector3.up * lookHeight + target.forward * (mid ? midLookAhead : lookAhead);
            rotation = Quaternion.LookRotation(look - position, Vector3.up);
            return level != 2;
        }

        /// <summary>
        /// The whole-maze view: over the maze's middle, far enough back to fit it all, facing north
        /// (like the maps) and holding still: it doesn't turn with the runner.
        /// </summary>
        bool Overview(out Vector3 position, out Vector3 lookAt)
        {
            position = lookAt = Vector3.zero;
            if (universes == null || universes.CurrentUniverse.maze == null || _cam == null) return false;
            var u = universes.CurrentUniverse;
            lookAt = u.root.transform.position;
            // Fit a sphere round the maze (corners and wall tops) inside the narrower of the two view angles.
            float radius = u.maze.HalfExtent * 1.414f + 1.5f;
            float vHalf = _cam.fieldOfView * 0.5f * Mathf.Deg2Rad;
            float hHalf = Mathf.Atan(Mathf.Tan(vHalf) * _cam.aspect);
            // (A sphere round a flat square, seen from above, leaves a lot of room: 0.82 of it frames
            // the maze snugly with a little margin, near edge included.)
            float fit = radius / Mathf.Sin(Mathf.Min(vHalf, hHalf)) * 0.82f;
            var back = Vector3.back; // looking north, from the south side
            float pitch = overviewPitch * Mathf.Deg2Rad;
            position = lookAt + (back * Mathf.Cos(pitch) + Vector3.up * Mathf.Sin(pitch)) * fit;
            return true;
        }

        void LateUpdate()
        {
            if (target == null) return;
            if (FirstPerson)
            {
                FirstPersonView();
                return;
            }
            ShowAvatar();
            if (_cam != null) _cam.fieldOfView = _baseFov;

            // Swooping between two neighbouring views: blend from one to the other (the views behind the
            // runner keep following them while they move), easing in and out and arcing up a little
            // through the middle, so it reads as a swoop rather than a slide.
            int lower = Mathf.Clamp(Mathf.FloorToInt(_blend), 0, 1);
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_blend - lower));
            LevelPose(lower, out var p0, out var r0);
            if (t <= 0.0001f || (!LevelPose(lower + 1, out var p1, out var r1) && lower + 1 == 2)) { ApplyFreeLook(ref p0, ref r0); transform.SetPositionAndRotation(p0, r0); return; }
            float arc = Mathf.Sin(t * Mathf.PI) * swoopArc * Mathf.Abs(p1.y - p0.y);
            var pos = Vector3.Lerp(p0, p1, t) + Vector3.up * arc;
            var rot = Quaternion.Slerp(r0, r1, t);
            ApplyFreeLook(ref pos, ref rot);
            transform.SetPositionAndRotation(pos, rot);
        }

        void FirstPersonView()
        {
            HideAvatar();
            if (_cam != null) _cam.fieldOfView = GameSettings.FirstPersonFov; // (Gameplay Settings; firstPersonFov is the default)
            if (_mover == null) _mover = target.GetComponent<CardinalMover>();

            // Head bob while walking; settles back level when stopped.
            bool moving = _mover != null && _mover.IsMoving;
            if (moving) _bob += Time.deltaTime * bobSpeed;
            else _bob = Mathf.MoveTowards(_bob, Mathf.Round(_bob / Mathf.PI) * Mathf.PI, Time.deltaTime * bobSpeed);
            float bob = Mathf.Abs(Mathf.Sin(_bob)) * bobHeight * (GameSettings.HeadBob / 100f);

            transform.position = target.position + Vector3.up * (eyeHeight + bob) + target.forward * eyeForward;
            transform.rotation = target.rotation * Quaternion.Euler(eyePitch, 0f, 0f);
        }

        /// <summary>Hide the runner from view but keep its shadow (parts that cast none are just switched off).</summary>
        void HideAvatar()
        {
            var avatar = target.Find("Avatar");
            if (avatar == _hiddenAvatar) return;
            ShowAvatar();
            if (avatar == null) return;
            _hiddenAvatar = avatar;
            foreach (var r in avatar.GetComponentsInChildren<Renderer>())
            {
                _hidden[r] = r.shadowCastingMode;
                if (r.shadowCastingMode == ShadowCastingMode.Off) r.forceRenderingOff = true;
                else r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            }
        }

        void ShowAvatar()
        {
            foreach (var kv in _hidden)
            {
                if (kv.Key == null) continue;
                kv.Key.shadowCastingMode = kv.Value;
                // (Unless the match keeps your runner hidden: a Prop Hunt prop, caged, or out.)
                kv.Key.forceRenderingOff = MultiplayerSession.LocalRunnerHidden;
            }
            _hidden.Clear();
            _hiddenAvatar = null;
        }
    }
}
