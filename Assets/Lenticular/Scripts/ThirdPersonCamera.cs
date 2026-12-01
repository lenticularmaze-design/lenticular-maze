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
        static void ResetStatics() { s_firstPerson = -1; s_sessionLevel = 0; }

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
            if (!TitleScreen.Blocking && !FirstPerson)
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
                if (_level != before || PadInput.ZoomCycle) s_sessionLevel = _level; // (remembered for the next run, this session)
            }
            _blend = Mathf.MoveTowards(_blend, _level, Time.unscaledDeltaTime / Mathf.Max(0.05f, swoopTime * 100f / GameSettings.ZoomSpeed)); // (Gameplay Settings: zoom transition speed)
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
            if (t <= 0.0001f) { transform.SetPositionAndRotation(p0, r0); return; }
            if (!LevelPose(lower + 1, out var p1, out var r1) && lower + 1 == 2) { transform.SetPositionAndRotation(p0, r0); return; }
            float arc = Mathf.Sin(t * Mathf.PI) * swoopArc * Mathf.Abs(p1.y - p0.y);
            transform.SetPositionAndRotation(Vector3.Lerp(p0, p1, t) + Vector3.up * arc, Quaternion.Slerp(r0, r1, t));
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
