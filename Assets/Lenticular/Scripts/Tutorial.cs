using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>
    /// The tutorial: a fixed Small (9x9) Normal maze with 4 dimensions, walked along its best route.
    /// A line on the maps shows where to walk to the next shift point; at the first one you open
    /// and close the full map, then a prompt says which dimension to shift to, and so on to the goal.
    /// Only what's needed to move on is allowed at each step (the other keys do nothing), and text
    /// bubbles explain the key parts of the game.
    ///
    /// Plays on the game's first start (until finished) and can be replayed from the title screen's
    /// settings menu; started from there, its pause menu can leave it.
    /// </summary>
    [DefaultExecutionOrder(-50)] // before the mover reads its keys
    public class Tutorial : MonoBehaviour
    {
        /// <summary>The tutorial maze's number (Small, Normal, Square, 4 dimensions).</summary>
        public const int MazeNumber = 13; // 4 shifts, 24 steps, visits all four dimensions (1 > 3 > 4 > 2 > 1)
        public const int Dimensions = 4;
        const string DoneKey = "Lenticular.TutorialDone";

        /// <summary>Has the tutorial been finished on this PC?</summary>
        public static bool Done => PlayerPrefs.GetInt(DoneKey, 0) == 1;

        public static Tutorial Instance { get; private set; }

        /// <summary>Is the tutorial running?</summary>
        public static bool Active => Instance != null && Instance._running;

        /// <summary>Was it started from the settings menu (its pause menu can leave it)?</summary>
        public static bool FromSettings => Active && Instance._fromSettings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        enum Step { Welcome, Maps, Compass, Clock, Walk, OpenMap, CloseMap, Shift, Solved, Wrap }

        [System.NonSerialized] public MazeWorld world;
        [System.NonSerialized] public TitleScreen title;

        bool _running, _fromSettings;
        Step _step;
        int _segment;                                   // which stretch of the route is being walked
        readonly List<Segment> _route = new List<Segment>();
        bool _nextWasDown;

        /// <summary>One stretch walked in one dimension: its cells in order; it ends at a shift point (or the goal).</summary>
        class Segment
        {
            public int dimension;
            public readonly List<Vector2Int> cells = new List<Vector2Int>();
            public int shiftTo = -1;                    // the dimension to shift into at its end (-1 = it ends at the goal)
        }

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            if (_guide != null) Destroy(_guide.gameObject);
            if (_guideEnd != null) Destroy(_guideEnd.gameObject);
            if (_guideMat != null) Destroy(_guideMat);
            if (_guideEndMat != null) Destroy(_guideEndMat);
        }

        // ---------------- Start / end ----------------

        /// <summary>Build the tutorial maze and start at the first bubble.</summary>
        public bool Begin(bool fromSettings)
        {
            world.CurrentMode = GameMode.Normal;
            if (!world.Generate(MazeSizeOption.Small, MazeDifficulty.Normal, MazeNumber, MazeShape.Square, Dimensions)) return false;
            if (!BuildRoute()) return false;
            _fromSettings = fromSettings;
            _segment = 0;
            _step = Step.Welcome;
            _running = true;
            return true;
        }

        /// <summary>Stop the tutorial (finished, or left from the pause menu) and go back to the home screen.</summary>
        public void End(bool finished)
        {
            if (!_running) return;
            _running = false;
            if (finished)
            {
                PlayerPrefs.SetInt(DoneKey, 1);
                PlayerPrefs.Save();
            }
            if (world.hud != null && world.hud.FullMapOpen) world.hud.ToggleFullMap();
            title.TutorialEnded();
        }

        /// <summary>
        /// Skip the tutorial (the web edition's button, bottom left, 2026-12-03): to the home screen, and it counts as done,
        /// so it doesn't start again next time. (TUTORIAL in the menu still plays it whenever you like.)
        /// </summary>
        public void Skip() => End(finished: true);

        // ---------------- The route ----------------

        /// <summary>
        /// The best route from start to goal: fewest shifts, then fewest steps. Split into one segment
        /// per dimension walked in.
        /// </summary>
        bool BuildRoute()
        {
            _route.Clear();
            var u = world.universes;
            var layouts = new MazeLayout[u.ActiveCount];
            for (int i = 0; i < layouts.Length; i++) layouts[i] = u.universes[i].maze;
            var states = BestRoute(layouts, world.goal.startCell, world.goal.endCell, world.goal.startUniverse);
            if (states == null || states.Count == 0) return false;

            Segment seg = null;
            foreach (var (dim, cell) in states)
            {
                if (seg == null || dim != seg.dimension)
                {
                    if (seg != null) seg.shiftTo = dim;
                    seg = new Segment { dimension = dim };
                    _route.Add(seg);
                }
                if (seg.cells.Count == 0 || seg.cells[seg.cells.Count - 1] != cell) seg.cells.Add(cell);
            }
            return true;
        }

        /// <summary>Fewest shifts, then fewest steps (Dijkstra over dimension + cell). Null if there's no way through.</summary>
        public static List<(int u, Vector2Int c)> BestRoute(MazeLayout[] layouts, Vector2Int start, Vector2Int end, int startUniverse)
        {
            int size = layouts[0].size, cells = size * size, count = layouts.Length;
            var dist = new int[count * cells];
            var prev = new int[count * cells];
            for (int i = 0; i < dist.Length; i++) { dist[i] = int.MaxValue; prev[i] = -1; }
            int Id(int u, Vector2Int c) => u * cells + c.y * size + c.x;
            const int ShiftCost = 10000;

            var open = new SortedSet<(int d, int id)>();
            int s0 = Id(startUniverse, start);
            dist[s0] = 0;
            open.Add((0, s0));
            while (open.Count > 0)
            {
                var (d, id) = open.Min;
                open.Remove(open.Min);
                if (d > dist[id]) continue;
                int u = id / cells, ci = id % cells;
                var c = new Vector2Int(ci % size, ci / size);
                if (c == end)
                {
                    var route = new List<(int, Vector2Int)>();
                    for (int s = id; s != -1; s = prev[s]) route.Add((s / cells, new Vector2Int(s % cells % size, s % cells / size)));
                    route.Reverse();
                    return route;
                }
                void Relax(int nid, int nd)
                {
                    if (nd >= dist[nid]) return;
                    dist[nid] = nd;
                    prev[nid] = id;
                    open.Add((nd, nid));
                }
                for (int k = 0; k < 4; k++)
                {
                    var dir = (Cardinal)k;
                    if (!layouts[u].CanMove(c, dir)) continue;
                    var next = c + dir.Step();
                    if (layouts[u].IsHole(next)) continue;
                    Relax(Id(u, next), d + 1);
                }
                for (int v = 0; v < count; v++)
                    if (v != u && !layouts[v].IsHole(c)) Relax(Id(v, c), d + ShiftCost);
            }
            return null;
        }

        Segment Current => _route[Mathf.Clamp(_segment, 0, _route.Count - 1)];
        bool LastSegment => _segment >= _route.Count - 1;

        // ---------------- What's allowed (checked by the HUD, shifter and mover) ----------------

        /// <summary>Can the map key open or close the full map right now?</summary>
        public static bool MapKeyAllowed => !Active || Instance._step == Step.OpenMap || Instance._step == Step.CloseMap;

        /// <summary>Can the shift key for dimension k (0-based) be used right now?</summary>
        public static bool ShiftAllowed(int k) => !Active || (Instance._step == Step.Shift && k == Instance.Current.shiftTo);

        /// <summary>Can the player walk into cell c right now? (Only along the line, while walking.)</summary>
        public static bool CanEnter(Vector2Int c) => !Active || (Instance._step == Step.Walk && Instance.Current.cells.Contains(c));

        /// <summary>
        /// For the HUD: the line to draw (dimension, the cells still to walk, from the player on) and
        /// the colour of the ring at its end. False when there's nothing to show.
        /// </summary>
        public static bool RouteForMap(out int dimension, out List<Vector2Int> cells, out int from, out Color endColor)
        {
            dimension = -1; cells = null; from = 0; endColor = Color.white;
            if (!Active) return false;
            var t = Instance;
            if (t._step < Step.Walk || t._step > Step.Shift) return false;
            var seg = t.Current;
            dimension = seg.dimension;
            cells = seg.cells;
            from = Mathf.Max(0, seg.cells.IndexOf(t.world.mover.Cell)); // (the line starts where you are)
            var u = t.world.universes.universes;
            endColor = seg.shiftTo >= 0 ? u[seg.shiftTo].color : new Color(1f, 0.84f, 0.2f);
            return true;
        }

        // ---------------- The guide line in the maze itself ----------------

        LineRenderer _guide;
        Transform _guideEnd;
        Material _guideMat, _guideEndMat;
        Vector3[] _guidePoints = new Vector3[0];
        const float GuideHeight = 0.12f; // just above the floor (and any rugs or kerbs)

        /// <summary>A glowing gold strip on the floor along the line still to walk, and a pulsing disc at its end.</summary>
        void UpdateGuide()
        {
            bool show = _running && RouteForMap(out int dim, out var cells, out int from, out var endColor)
                        && world.universes.Current == dim && !world.goal.Solved;
            if (!show)
            {
                if (_guide != null) _guide.gameObject.SetActive(false);
                if (_guideEnd != null) _guideEnd.gameObject.SetActive(false);
                return;
            }
            RouteForMap(out dim, out cells, out from, out endColor);
            EnsureGuide();
            var maze = world.universes.CurrentUniverse.maze;
            int n = cells.Count - from; // the player's spot, then each cell after it
            if (_guidePoints.Length != n) _guidePoints = new Vector3[n];
            var lift = new Vector3(0f, GuideHeight, 0f);
            var p = world.mover.transform.position;
            _guidePoints[0] = new Vector3(p.x, GuideHeight, p.z);
            for (int i = 1; i < n; i++) _guidePoints[i] = maze.CellCenter(cells[from + i]) + lift;
            _guide.gameObject.SetActive(n >= 2);
            _guide.positionCount = n;
            _guide.SetPositions(_guidePoints);

            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
            _guideEnd.gameObject.SetActive(true);
            _guideEnd.position = maze.CellCenter(cells[cells.Count - 1]) + new Vector3(0f, GuideHeight * 0.8f, 0f);
            float d = maze.cellSize * (0.55f + 0.15f * pulse);
            _guideEnd.localScale = new Vector3(d, 0.01f, d);
            endColor.a = 1f;
            _guideEndMat.SetColor("_BaseColor", endColor * 0.7f);
            _guideEndMat.SetColor("_EmissionColor", endColor * (1.2f + 1.3f * pulse));
        }

        void EnsureGuide()
        {
            if (_guide != null) return;
            var gold = new Color(1f, 0.82f, 0.25f);
            _guideMat = GlowMaterial("TutorialGuide", gold, 0.9f);
            var go = new GameObject("TutorialGuide");
            go.transform.rotation = Quaternion.Euler(90f, 0f, 0f); // lie flat on the floor
            _guide = go.AddComponent<LineRenderer>();
            _guide.useWorldSpace = true;
            _guide.alignment = LineAlignment.TransformZ;
            _guide.widthMultiplier = world.cellSize * 0.22f;
            _guide.numCornerVertices = 4;
            _guide.numCapVertices = 4;
            _guide.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _guide.receiveShadows = false;
            _guide.sharedMaterial = _guideMat;

            _guideEndMat = GlowMaterial("TutorialGuideEnd", gold, 1.8f);
            var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "TutorialGuideEnd";
            Destroy(disc.GetComponent<Collider>());
            var r = disc.GetComponent<MeshRenderer>();
            r.sharedMaterial = _guideEndMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _guideEnd = disc.transform;
        }

        Material GlowMaterial(string name, Color c, float glow)
        {
            var m = new Material(world.litShader) { name = name };
            m.SetColor("_BaseColor", c * 0.7f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            m.SetColor("_EmissionColor", c * glow);
            return m;
        }

        void LateUpdate() => UpdateGuide(); // after the mover has moved this frame

        /// <summary>
        /// For the HUD, at a shift point (map open, or waiting for the shift): the next stretch of the
        /// line, on the map of the dimension to shift into, so you can see the path carry on there.
        /// </summary>
        public static bool NextRouteForMap(out int dimension, out List<Vector2Int> cells, out Color endColor)
        {
            dimension = -1; cells = null; endColor = Color.white;
            if (!Active) return false;
            var t = Instance;
            if (t._step != Step.CloseMap && t._step != Step.Shift && t._step != Step.OpenMap) return false;
            if (t._segment + 1 >= t._route.Count) return false;
            var next = t._route[t._segment + 1];
            dimension = next.dimension;
            cells = next.cells;
            var u = t.world.universes.universes;
            endColor = next.shiftTo >= 0 ? u[next.shiftTo].color : new Color(1f, 0.84f, 0.2f);
            return true;
        }

        /// <summary>For the HUD: the dimension whose map should pulse (the one to shift into), or -1.</summary>
        public static int HighlightDimension => Active && (Instance._step == Step.Shift || Instance._step == Step.CloseMap) ? Instance.Current.shiftTo : -1;

        /// <summary>The goal's "maze solved" panel is replaced by the tutorial's own bubbles.</summary>
        public static bool HidesSolvedPanel => Active;

        // ---------------- Each frame ----------------

        void Update()
        {
            if (!_running) return;
            // An online match takes over (e.g. a Steam invite accepted mid-tutorial): stop quietly.
            if (MultiplayerSession.InMatch) { _running = false; return; }

            var mover = world.mover;
            // Keys: walking and turning only while walking the line (the shifter is gated per key).
            bool free = !TitleScreen.Blocking && !world.MenuOpen;
            mover.inputEnabled = free && _step == Step.Walk;
            var shifter = mover.GetComponent<DimensionShifter>();
            if (shifter != null) shifter.enabled = free;

            // A map or shift step with nowhere to shift to (the route's last stretch: only reachable by
            // forcing the step, as the text-check tour does) goes back to walking.
            if ((_step == Step.OpenMap || _step == Step.CloseMap || _step == Step.Shift) && Current.shiftTo < 0) _step = Step.Walk;

            switch (_step)
            {
                case Step.Walk:
                    if (world.goal.Solved) { _step = Step.Solved; break; }
                    if (!mover.IsMoving && mover.Cell == Current.cells[Current.cells.Count - 1] && !LastSegment)
                        _step = _segment == 0 ? Step.OpenMap : Step.Shift;
                    break;
                case Step.OpenMap:
                    if (world.hud.FullMapOpen) _step = Step.CloseMap;
                    break;
                case Step.CloseMap:
                    if (!world.hud.FullMapOpen) _step = Step.Shift;
                    break;
                case Step.Shift:
                    if (world.universes.Current == Current.shiftTo)
                    {
                        _segment++;
                        _step = Step.Walk;
                    }
                    break;
            }

            // Enter presses a bubble's button. (Not Space: by default that's also the map key.)
            var kb = Keyboard.current;
            bool next = kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed);
            bool pressed = next && !_nextWasDown;
            _nextWasDown = next;
            if (pressed && !TitleScreen.Blocking && HasButton) Advance();
        }

        bool HasButton => _step == Step.Welcome || _step == Step.Maps || _step == Step.Compass || _step == Step.Clock
                          || _step == Step.Solved || _step == Step.Wrap;

        void Advance()
        {
            switch (_step)
            {
                case Step.Welcome: _step = Step.Maps; break;
                case Step.Maps: _step = Step.Compass; break;
                case Step.Compass: _step = Step.Clock; break;
                case Step.Clock: _step = Step.Walk; break;
                case Step.Solved: _step = Step.Wrap; break;
                case Step.Wrap: End(finished: true); break;
            }
        }

        // ---------------- Bubbles ----------------

        GUIStyle _titleStyle, _bodyStyle, _buttonStyle;
        static readonly Color Gold = new Color(1f, 0.86f, 0.3f);

        enum Side { Center, Right, Below, Left, Above }

        string Key(GameAction a) => KeyBindings.Hint(a);
        string DimName(int i)
        {
            var u = world.universes.universes;
            return i >= 0 && i < u.Length ? $"{i + 1} ({Palettes.Shown(u[i].name)})" : (i + 1).ToString(); // (never out of range, whatever the step)
        }

        void OnGUI() => PadNav.Run(this, DrawGui); // (controller navigation: see PadNav)

        void DrawGui()
        {
            UiScale.Begin();
            if (!_running || TitleScreen.Blocking) return;
            InitStyles();
            GUI.depth = -40; // over the HUD and the full map
            if (WebEdition.On) DrawSkipButton();

            var hud = world.hud;
            var miniMap = hud.MiniMapArea;
            var compass = new Rect((UiScale.W - 96f) / 2f, 10f, 96f, 96f);
            var stats = new Rect(UiScale.W - 396f, 16f, 380f, 348f);
            // Walking and shifting bubbles point at the maps (where the line is).
            var bottom = miniMap.width > 0f ? miniMap : new Rect(UiScale.W / 2f, UiScale.H - 40f, 0f, 0f);
            string fwd = Key(GameAction.WalkForward), left = Key(GameAction.TurnLeft), right = Key(GameAction.TurnRight),
                   back = Key(GameAction.TurnAround), map = Key(GameAction.Map);

            switch (_step)
            {
                case Step.Welcome:
                    Bubble(new Rect(UiScale.W / 2f, UiScale.H / 2f, 0f, 0f), Side.Center, Loc.T("WELCOME TO LENTICULAR"),
                        Loc.T("This maze exists in several parallel dimensions at once, each with its own walls.\n") +
                        Loc.T("A wall in one dimension can be an open hallway in another. To reach the gold goal, you shift between them."),
                        Loc.T("NEXT"));
                    break;
                case Step.Maps:
                    Bubble(miniMap, Side.Right, Loc.T("THE MAPS"),
                        Loc.T("One map for each dimension, numbered like a number pad. The white frame is the dimension you're in.\n") +
                        Loc.T("The white dot is you: you're in the same spot in every dimension. Green is the start, gold is the goal."),
                        Loc.T("NEXT"));
                    break;
                case Step.Compass:
                    Bubble(compass, Side.Below, Loc.T("YOUR HEADING"),
                        Loc.T("This shows which way you're facing. You always face north, east, south or west, and the red arrow on the map points the same way."),
                        Loc.T("NEXT"));
                    break;
                case Step.Clock:
                    Bubble(stats, Side.Left, Loc.T("TIME AND SHIFTS"),
                        Loc.T("Your time, how many shifts you've made, and the fewest shifts this maze can be solved in.\n") +
                        Loc.T("The clock starts on your first step, so you can study the maps first."),
                        Loc.T("NEXT"));
                    break;
                case Step.Walk:
                    string walkText = _segment == 0
                        ? (PadInput.UsingGamepad
                            ? Loc.F($"Follow the gold line on the map to the ring.\nPush the left stick up to walk forward (or hold {PadMap.Name(PadMap.Get(PadAction.WalkHold))}). Push it left or right to turn, down to turn around.")
                            : Loc.F($"Follow the gold line on the map to the ring.\nHold {fwd} to walk forward (tap it for one step). {left} and {right} turn, {back} turns around."))
                        : _segment == 1
                            ? Loc.T("You shifted! You're in the same spot, but this dimension has different walls. Follow the new line.")
                            : LastSegment ? Loc.T("Last stretch: follow the line to the gold goal.") : Loc.T("Follow the line to the next shift point.");
                    Bubble(bottom, Side.Right, LastSegment ? Loc.T("TO THE GOAL") : Loc.T("WALK THE LINE"), walkText, null);
                    break;
                case Step.OpenMap:
                    Bubble(bottom, Side.Right, Loc.T("A SHIFT POINT"),
                        Loc.F($"The way on is blocked here, but it's open in another dimension.\nHold {map} to see the full map."), null);
                    break;
                case Step.CloseMap:
                {
                    int to = Current.shiftTo;
                    var target = hud.MapRect(to);
                    Bubble(target.width > 0f ? target : new Rect(UiScale.W / 2f, UiScale.H / 2f, 0f, 0f),
                        target.center.x < UiScale.W / 2f ? Side.Right : Side.Left, Loc.T("THE FULL MAP"),
                        Loc.F($"Every dimension at once. Your dot is in the same spot in each.\nIn {DimName(to)} the path carries on from where you stand.\nLet go of {map} to close it."), null);
                    break;
                }
                case Step.Shift:
                {
                    // Each way of shifting is a whole sentence of its own (a translation orders its words its own way).
                    int to = Current.shiftTo;
                    string dimension = DimName(to);
                    string text;
                    if (PadInput.UsingGamepad)
                    {
                        // e.g. "Flick the right stick up-left (toward map 7), or press RB, to shift into dimension 7 (Violet)."
                        // (FlickHint gives its phrase in the language in use; it starts the sentence, so its first letter is a capital.)
                        string flick = PadInput.FlickHint(to, world.universes.ActiveCount);
                        flick = Loc.Upper(flick.Substring(0, 1)) + flick.Substring(1);
                        string next = PadMap.Name(PadMap.Get(PadAction.NextDimension));
                        text = _segment == 0
                            ? Loc.F($"{flick} (toward map {to + 1}), or press {next}, to shift into dimension {dimension}.\nShifting never stops you moving, and you can shift any time.")
                            : Loc.F($"Shift point! {flick} (toward map {to + 1}), or press {next}, to shift into {dimension}.");
                    }
                    else
                    {
                        string key = Key(KeyBindings.ShiftAction(to));
                        text = _segment == 0
                            ? Loc.F($"Press {key} to shift into dimension {dimension}.\nShifting never stops you moving, and you can shift any time.")
                            : Loc.F($"Shift point! Press {key} to shift into {dimension}.");
                    }
                    Bubble(bottom, Side.Right, Loc.T("SHIFT"), text, null);
                    break;
                }
                case Step.Solved:
                    Bubble(stats, Side.Left, Loc.T("MAZE SOLVED!"),
                        Loc.F($"You made {world.goal.Shifts} shifts. \"Min shifts\" is the fewest the maze can be solved in: match it for a perfect run.\n") +
                        Loc.T("On harder mazes there's no line. Use the maps to plan your own route."), Loc.T("NEXT"));
                    break;
                case Step.Wrap:
                    Bubble(new Rect(UiScale.W / 2f, UiScale.H / 2f, 0f, 0f), Side.Center, Loc.T("YOU'RE READY"),
                        Loc.T("On the home screen, pick a maze size, difficulty, number of dimensions, shape and mode, then press START.\n") +
                        Loc.T("CHALLENGES (beside APPEARANCE) has a daily maze and a monthly challenge; MULTIPLAYER races friends or strangers, or plays the arcade modes.\n") +
                        Loc.T("The menu (top left) has Help with everything, Gameplay Settings, and this tutorial again any time."),
                        Loc.T("FINISH"));
                    break;
            }
        }

        /// <summary>A text bubble beside <paramref name="anchor"/> with a pointer towards it, and an optional button.</summary>
        void Bubble(Rect anchor, Side side, string heading, string text, string button)
        {
            const float w = 620f, pad = 24f;
            float bodyH = _bodyStyle.CalcHeight(new GUIContent(text), w - 2f * pad);
            float h = pad + 30f + 8f + bodyH + (button != null ? 70f : 0f) + pad;
            const float gap = 22f;
            Rect box = side switch
            {
                Side.Right => new Rect(anchor.xMax + gap, anchor.center.y - h / 2f, w, h),
                Side.Left => new Rect(anchor.x - gap - w, anchor.center.y - h / 2f, w, h),
                Side.Below => new Rect(anchor.center.x - w / 2f, anchor.yMax + gap, w, h),
                Side.Above => new Rect(anchor.center.x - w / 2f, anchor.y - gap - h, w, h),
                _ => new Rect(anchor.center.x - w / 2f, anchor.center.y - h / 2f, w, h),
            };
            box.x = Mathf.Clamp(box.x, 12f, UiScale.W - w - 12f);
            box.y = Mathf.Clamp(box.y, 12f, UiScale.H - h - 12f);

            // Pointer: a gold diamond half under the box's edge, towards the anchor.
            if (side != Side.Center)
            {
                Vector2 tip = side switch
                {
                    Side.Right => new Vector2(box.x, Mathf.Clamp(anchor.center.y, box.y + 24f, box.yMax - 24f)),
                    Side.Left => new Vector2(box.xMax, Mathf.Clamp(anchor.center.y, box.y + 24f, box.yMax - 24f)),
                    Side.Below => new Vector2(Mathf.Clamp(anchor.center.x, box.x + 24f, box.xMax - 24f), box.y),
                    _ => new Vector2(Mathf.Clamp(anchor.center.x, box.x + 24f, box.xMax - 24f), box.yMax),
                };
                var m = GUI.matrix;
                UiScale.RotateAround(45f, tip);
                Fill(new Rect(tip.x - 14f, tip.y - 14f, 28f, 28f), Gold);
                GUI.matrix = m;
            }
            Fill(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), Gold);
            UiLook.Panel(box, new Color(0.06f, 0.06f, 0.09f, 0.97f));

            TextFit.Label(new Rect(box.x + pad, box.y + pad, w - 2f * pad, 30f), heading, _titleStyle);
            TextFit.Label(new Rect(box.x + pad, box.y + pad + 38f, w - 2f * pad, bodyH), text, _bodyStyle);
            if (button != null)
            {
                var b = new Rect(box.center.x - 110f, box.yMax - pad - 56f, 220f, 56f);
                PadNav.BeginLayer(); // (a controller presses it with A)
                if (PadNav.Button(b, button, _buttonStyle)) Advance();
            }
            // Clicks on the bubble don't reach anything behind it.
            if (Event.current.type == EventType.MouseDown && box.Contains(Event.current.mousePosition)) Event.current.Use();
        }

        /// <summary>The web edition's Skip Tutorial button, always there at the bottom left. (Mouse only: a controller's A stays on
        /// the tutorial's own buttons, so it can never skip by accident.)</summary>
        void DrawSkipButton()
        {
            string skip = Loc.T("SKIP TUTORIAL");
            float w = TextFit.Wide(220f, skip, _buttonStyle, 40f);
            var r = new Rect(16f, UiScale.H - 16f - 56f, w, 56f);
            UiLook.Back(r, _buttonStyle);
            if (GUI.Button(r, skip, _buttonStyle)) Skip();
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
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _titleStyle.normal.textColor = Gold;
            _bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 20, wordWrap = true, alignment = TextAnchor.UpperLeft };
            _bodyStyle.normal.textColor = Color.white;
            _buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 22, fontStyle = FontStyle.Bold };
        }
    }
}
