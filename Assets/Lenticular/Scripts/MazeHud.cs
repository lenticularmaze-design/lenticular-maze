using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>
    /// HUD. Upper left: one mini map per dimension in play, laid out like a number pad, always three wide
    /// (1-2-3 along the bottom, 7-8-9 on top), each labelled with its number. Each dimension's
    /// maze is different, so the map is how you plan your jumps. The player shows in every map
    /// (shared coordinates); the current dimension is outlined; the start (green) and goal (gold)
    /// are marked. M opens the same maps full screen; M again closes it.
    /// Top centre: the compass direction you're facing, in white.
    /// </summary>
    public class MazeHud : MonoBehaviour
    {
        public UniverseManager universes;
        public CardinalMover mover;
        public MazeGoal goal;

        public float blockSize = 152f; // size of one universe's mini map, in pixels
        public Vector2 origin = new Vector2(16f, 16f);
        public int pixelsPerCell = 6;

        static readonly Color StartColor = new Color(0.35f, 1f, 0.55f);
        static readonly Color GoalColor = new Color(1f, 0.84f, 0.2f);
        public static readonly Color KeyColor = new Color(0.3f, 0.95f, 1f); // Locked modes: the key (matches its glow)

        Texture2D[] _maps;      // full map images
        Texture2D[] _mini;      // mini map images, at their on-screen pixel size (see MiniMaps)
        int _miniPixels;
        Texture2D _white;
        Texture2D _circle;
        GUIStyle _title, _small, _letter, _heading, _bigTitle, _bigLabel;
        bool _fullMap;
        bool _mapKeyWas, _mapByKey; // the map key's state last frame, and whether holding it opened the map

        public bool FullMapOpen => _fullMap;


        /// <summary>Is the full map drawn right now (it isn't while paused in Challenge rules)?</summary>
        public bool FullMapShowing => _fullMap && !PausedHidden;

        /// <summary>Where the minimap panel is on screen (for things placed beside it, like the forfeit button).</summary>
        public Rect MiniMapArea { get; private set; }

        void Start()
        {
            _circle = BuildCircle(64);
            RefreshMaps();
        }

        /// <summary>Rebuild the map images (call after a new maze is generated).</summary>
        public void RefreshMaps()
        {
            _white = Texture2D.whiteTexture;
            // Nothing to draw until a maze has been generated (the scene may hold an empty placeholder).
            if (universes == null || universes.universes.Length == 0) return;
            var first = universes.universes[0].maze;
            if (first == null || first.size <= 0 || first.wallNorth == null || first.wallNorth.Length == 0) return;

            DestroyAll(_maps);
            DestroyAll(_mini);
            _mini = null;
            _miniPixels = 0;

            // Full map: a whole number of pixels per cell (it's always shown larger than this, so every
            // wall line survives the stretch).
            int size = universes.universes[0].maze.size;
            pixelsPerCell = Mathf.Clamp(Mathf.FloorToInt(blockSize / size), 3, 12);

            _maps = new Texture2D[universes.ActiveCount];
            for (int i = 0; i < _maps.Length; i++) _maps[i] = BuildMap(universes.universes[i], 0);
            // (The mini maps are built at their on-screen size the first time they're drawn: see MiniMaps.)
        }

        static void DestroyAll(Texture2D[] maps)
        {
            if (maps == null) return;
            foreach (var t in maps)
                if (t != null) Destroy(t);
        }

        /// <summary>
        /// The mini map images, one texture pixel per screen pixel. A point-filtered image drawn smaller
        /// than its own size skips whole rows and columns of pixels, and with them some one-pixel wall
        /// lines (that's how walls went missing once the HUD started scaling with the screen). So these
        /// are rebuilt whenever the mini map's size on screen changes (resolution or Interface scale).
        /// (The full map only uses these if a tiny window squeezes it below its own image size.)
        /// </summary>
        Texture2D[] MiniMaps(int screenPixels)
        {
            if (_mini != null && _miniPixels == screenPixels && _mini.Length == _maps.Length) return _mini;
            DestroyAll(_mini);
            _miniPixels = screenPixels;
            _mini = new Texture2D[_maps.Length];
            for (int i = 0; i < _mini.Length; i++) _mini[i] = BuildMap(universes.universes[i], screenPixels);
            return _mini;
        }

        /// <summary>A map rect snapped to whole screen pixels, and its width in screen pixels.</summary>
        static Rect SnapToPixels(Rect r, out int pixels)
        {
            float f = UiScale.Factor;
            float x = Mathf.Round(r.x * f), y = Mathf.Round(r.y * f);
            pixels = Mathf.Max(8, Mathf.RoundToInt(r.width * f));
            return new Rect(x / f, y / f, pixels / f, pixels / f);
        }

        /// <summary>Challenge rules, before the clock starts: the mini map is blacked out.</summary>
        bool MapHidden => goal != null && goal.world != null && goal.world.ChallengeRules && !goal.Timing && !goal.Solved;

        /// <summary>Challenge rules, paused mid-run: the maps are blacked out too (no studying them on pause).</summary>
        bool PausedHidden => TitleScreen.Paused && goal != null && goal.world != null && goal.world.ChallengeRules && !goal.Solved;

        void Update()
        {
            UpdateGoalArrow();
            // The full map is up while its key is held and goes when it's let go (the owner's design, 2026-12-02).
            // (Space on a solved maze is a new maze, not the map: see TitleScreenNewMaze.)
            bool held = KeyBindings.IsHeld(GameAction.Map) && !TitleScreen.Blocking && Tutorial.MapKeyAllowed;
            bool space = UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current.spaceKey.isPressed;
            if (held && !_mapKeyWas && !_fullMap && !(TitleScreen.SpaceMeansNewMaze && space))
            {
                ToggleFullMap();
                _mapByKey = _fullMap;
            }
            if (!held && _mapKeyWas && _mapByKey)
            {
                if (_fullMap) ToggleFullMap();
                _mapByKey = false;
            }
            _mapKeyWas = held;
        }

        /// <summary>
        /// Open or close the full-screen map (same as pressing M). In Challenge modes, opening it
        /// before your first step starts the clock: studying the map costs time.
        /// </summary>
        public void ToggleFullMap()
        {
            // Online races: the full map can't be opened until GO (no studying it during the countdown).
            if (!_fullMap && MapLockedUntilGo) return;
            _fullMap = !_fullMap;
            if (_fullMap && MapHidden) goal.StartClock();
        }


        /// <summary>An online race that hasn't reached GO yet.</summary>
        static bool MapLockedUntilGo => MultiplayerSession.InMatch && !MultiplayerSession.Instance.RaceStarted;

        static Texture2D BuildCircle(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "HudCircle",
            };
            var pixels = new Color[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(r - d)); // soft 1px edge
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return tex;
        }

        Texture2D _arrow;

        /// <summary>A solid arrowhead centred on <paramref name="centre"/>, pointing along the player's heading.</summary>
        void DrawArrow(Vector2 centre, float size, float yawDegrees, Color c) => DrawArrow(centre, size, size, yawDegrees, c);

        /// <summary>The arrowhead <paramref name="width"/> across and <paramref name="length"/> tip to back, turned to the yaw.</summary>
        void DrawArrow(Vector2 centre, float width, float length, float yawDegrees, Color c)
        {
            if (_arrow == null) _arrow = BuildArrow(64);
            var oldMatrix = GUI.matrix;
            var oldColour = GUI.color;
            UiScale.RotateAround(yawDegrees, centre); // yaw 0 = north = up on the map
            GUI.color = c;
            GUI.DrawTexture(new Rect(centre.x - width / 2f, centre.y - length / 2f, width, length), _arrow);
            GUI.color = oldColour;
            GUI.matrix = oldMatrix;
        }

        /// <summary>Upward-pointing arrowhead (a triangle with a notched back), soft-edged, with a dark outline.</summary>
        static Texture2D BuildArrow(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "HudArrow",
            };
            var px = new Color[size * size];
            // Roughly how far (in pixels) a point is inside the arrow: tip at the top, a V-notch in the back.
            float Inside(float x, float y)
            {
                float u = (x + 0.5f) / size * 2f - 1f;             // -1 (left) .. 1 (right)
                float v = (y + 0.5f) / size * 2f - 1f;             // -1 (bottom) .. 1 (top; textures draw top row up)
                float halfWidth = (0.95f - v) / 1.85f * 0.85f;      // 0 at the tip, 0.85 at the back
                float side = halfWidth - Mathf.Abs(u);
                float back = v - (-0.9f + 0.45f * (1f - Mathf.Abs(u) / 0.85f)); // the back is notched up in the middle
                float tip = 0.95f - v;
                return Mathf.Min(side, Mathf.Min(back, tip)) * size * 0.5f;
            }
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Inside(x, y);
                float fill = Mathf.Clamp01(d - 2.5f);       // body
                float edge = Mathf.Clamp01(d + 0.5f);       // body + outline
                var col = Color.Lerp(new Color(0.1f, 0f, 0f, 1f), Color.white, fill);
                col.a = edge;
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        void DrawCircle(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _circle);
            GUI.color = old;
        }

        /// <summary>
        /// One dimension's map image. <paramref name="pixels"/> 0: <see cref="pixelsPerCell"/> per cell
        /// (the full map). Otherwise exactly that many pixels across, for drawing 1:1 on screen (the mini
        /// map); cells then share the pixels as evenly as they can, so every wall gets its own line.
        /// </summary>
        Texture2D BuildMap(UniverseManager.Universe u, int pixels)
        {
            var m = u.maze;
            int w = pixels > 0 ? pixels : m.size * pixelsPerCell + 1;
            // Where each grid line falls: edge[i] is the pixel of the line between cells i-1 and i.
            var edge = new int[m.size + 1];
            for (int i = 0; i <= m.size; i++)
                edge[i] = pixels > 0 ? Mathf.RoundToInt(i * (w - 1) / (float)m.size) : i * pixelsPerCell;
            // Which cell each pixel column / row is in.
            var cellAt = new int[w];
            for (int i = 0, c = 0; i < w; i++)
            {
                while (c < m.size - 1 && i >= edge[c + 1]) c++;
                cellAt[i] = c;
            }
            // Walls two pixels thick once cells are big enough on a high-resolution screen (so they don't
            // turn into hairlines on 4K); the second pixel goes inward, never over the next line.
            int minCell = int.MaxValue;
            for (int i = 0; i < m.size; i++) minCell = Mathf.Min(minCell, edge[i + 1] - edge[i]);
            int thick = pixels > 0 && UiScale.Factor >= 1.4f && minCell >= 8 ? 2 : 1;
            var tex = new Texture2D(w, w, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = $"MiniMap_{u.name}",
            };

            var floor = new Color(u.color.r * 0.3f, u.color.g * 0.3f, u.color.b * 0.3f, 0.92f);
            var wall = Color.Lerp(u.color, Color.white, 0.35f);
            var px = new Color[w * w];
            for (int i = 0; i < px.Length; i++) px[i] = floor;
            // Shaped maze: cells outside the outline are left nearly clear.
            if (m.IsShaped)
            {
                var outside = new Color(0f, 0f, 0f, 0.15f);
                for (int y = 0; y < w; y++)
                for (int x = 0; x < w; x++)
                {
                    var c = new Vector2Int(cellAt[x], cellAt[y]);
                    if (!m.IsActive(c)) px[y * w + x] = outside;
                }
            }

            // Fill a cell's inside (between its grid lines).
            void Cell(Vector2Int c, Color color)
            {
                if (!m.InBounds(c)) return;
                for (int y = edge[c.y] + 1; y < edge[c.y + 1]; y++)
                for (int x = edge[c.x] + 1; x < edge[c.x + 1]; x++)
                    px[y * w + x] = color;
            }
            // Hardcore rules: only each maze's outline is shown (no inner walls; holes still show).
            bool outlineOnly = goal != null && goal.world != null && goal.world.HardcoreRules;

            // Holes (Master): black squares with a red X, so you can plan around them at a glance (in every mode).
            // (The X since 2026-12-02: the owner found plain black holes hard to spot on the mini map.)
            if (m.HasHoles)
            {
                var red = new Color(0.95f, 0.16f, 0.12f, 1f);
                for (int hy = 0; hy < m.size; hy++)
                for (int hx = 0; hx < m.size; hx++)
                {
                    var h = new Vector2Int(hx, hy);
                    if (!m.IsHole(h)) continue;
                    Cell(h, new Color(0f, 0f, 0f, 1f));
                    // The X: both diagonals of the cell's inside (a pixel's gap from the walls once there's room).
                    int x0 = edge[h.x] + 1, y0 = edge[h.y] + 1;
                    int n = Mathf.Min(edge[h.x + 1] - x0, edge[h.y + 1] - y0);
                    int inset = n >= 6 ? 1 : 0, s = n - 2 * inset;
                    float half = s >= 12 ? 1.1f : 0.6f;          // (two pixels thick on big cells)
                    for (int j = 0; j < s; j++)
                    for (int i = 0; i < s; i++)
                        if (Mathf.Min(Mathf.Abs(i - j), Mathf.Abs(i + j - (s - 1))) <= half)
                            px[(y0 + inset + j) * w + x0 + inset + i] = red;
                }
            }
            // (Start, goal and key are drawn over the map at screen size: see DrawMarkers.)

            // A wall along grid line `line` (y for H, x for V) from grid line a to b; `inward` is the side
            // the second pixel of a thick wall goes (+1 or -1).
            void H(int line, int a, int b, int inward)
            {
                for (int t = 0; t < thick; t++)
                {
                    int y = Mathf.Clamp(edge[line] + t * inward, 0, w - 1);
                    for (int x = edge[a]; x <= edge[b]; x++) px[y * w + x] = wall;
                }
            }
            void V(int line, int a, int b, int inward)
            {
                for (int t = 0; t < thick; t++)
                {
                    int x = Mathf.Clamp(edge[line] + t * inward, 0, w - 1);
                    for (int y = edge[a]; y <= edge[b]; y++) px[y * w + x] = wall;
                }
            }
            // An edge is on the outline when exactly one side of it is part of the maze.
            bool Outline(Vector2Int c, Cardinal d) => m.IsActive(c) != m.IsActive(c + d.Step());
            bool Show(Vector2Int c, Cardinal d) => m.HasWall(c, d) && (!outlineOnly || Outline(c, d));

            for (int cy = 0; cy < m.size; cy++)
            for (int cx = 0; cx < m.size; cx++)
            {
                var c = new Vector2Int(cx, cy);
                if (Show(c, Cardinal.North)) H(cy + 1, cx, cx + 1, -1);
                if (Show(c, Cardinal.East)) V(cx + 1, cy, cy + 1, -1);
                if (Show(c, Cardinal.South)) H(cy, cx, cx + 1, +1);
                if (Show(c, Cardinal.West)) V(cx, cy, cy + 1, +1);
            }

            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// The map grid is laid out like the number pad (user's rule), however many dimensions are in
        /// play: always three wide, each dimension's map where its key is (1-2-3 along the bottom, 4-6
        /// above, 7-9 on top), so you can pick one by feel. Only the rows in use are there, so with 4-6
        /// dimensions the whole grid sits up at the top with no gap above; a missing key's place in the
        /// top row stays empty.
        /// </summary>
        static void GridShape(int n, out int cols, out int rows)
        {
            cols = 3;
            rows = Mathf.Clamp((n + cols - 1) / cols, 1, 3);
        }

        /// <summary>Where dimension i's map goes, number-pad style: 1 bottom-left, counting right then up.</summary>
        static Rect BlockAt(Vector2 org, float s, float gap, int i, int cols, int rows)
        {
            int col = i % cols, row = rows - 1 - i / cols;
            return new Rect(org.x + col * (s + gap), org.y + row * (s + gap), s, s);
        }

        void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _white);
            GUI.color = old;
        }

        /// <summary>
        /// Test hook: draw no HUD at all (maps, compass, run panel). The trailer recorder sets it for its
        /// cinematic shots. Always false in normal play.
        /// </summary>
        internal static bool HiddenForCapture;

        // (Play mode can start without reloading scripts: never carry the hook into the next session.)
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetCaptureHook() => HiddenForCapture = false;

        void OnGUI()
        {
            UiScale.Begin();
            if (TitleScreen.IsOpen || HiddenForCapture) return;
            if (_maps == null || universes == null || mover == null) return;
            InitStyles();

            // (Paused in Challenge rules: the full map isn't shown either; the minimap below is blacked out.)
            if (FullMapShowing)
            {
                DrawFullMap();
                return;
            }

            GridShape(_maps.Length, out int cols, out int rows);
            float s = blockSize, gap = 8f;
            var back = new Rect(origin.x - 6, origin.y - 6, cols * s + (cols - 1) * gap + 12, rows * s + (rows - 1) * gap + 12);
            MiniMapArea = back;
            if (MapHidden || PausedHidden)
            {
                // Challenge, before the clock starts or while paused: every map is blacked out.
                UiLook.Panel(back, new Color(0f, 0f, 0f, 0.92f));
                for (int i = 0; i < _maps.Length; i++) Fill(BlockAt(origin, s, gap, i, cols, rows), Color.black);
                _small.alignment = TextAnchor.UpperLeft;
                _small.wordWrap = true;
                TextFit.Label(new Rect(back.x + 2, back.yMax + 6, back.width, 64),
                    PausedHidden && !MapHidden ? Loc.T("Map hidden while paused.")
                    : MapLockedUntilGo ? Loc.T("Map hidden until GO.")
                    : Loc.F($"Map hidden until the clock starts.  Hold {KeyBindings.Hint(GameAction.Map)} to see the map (starts the clock)"), _small);
            }
            else
            {
                UiLook.Panel(back, new Color(0f, 0f, 0f, 0.45f));
                DrawGrid(origin, s, gap, large: false);
            }

            DrawHeading();
        }

        void DrawFullMap()
        {
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.88f));

            GridShape(_maps.Length, out int cols, out int rows);
            const float gap = 40f; // room for each map's label above it
            float s = Mathf.Floor(Mathf.Min((UiScale.W * 0.94f - (cols - 1) * gap) / cols, (UiScale.H - 130f - rows * gap) / rows));
            float w = cols * s + (cols - 1) * gap, h = rows * s + (rows - 1) * gap;
            var org = new Vector2((UiScale.W - w) / 2f, 60f + gap * 0.6f + (UiScale.H - 120f - gap * 0.6f - h) / 2f);
            DrawGrid(org, s, gap, large: true);

            TextFit.Label(new Rect(0, 12, UiScale.W, 40), Loc.T("MAP"), _bigTitle);

            // Solo, outside Challenge rules, before the first step: the clock isn't running, so say so
            // (players can study the maps and plan a speedrun route for free).
            // (Not in the replay viewer: that run's clock isn't yours.)
            if (goal != null && !goal.Timing && !goal.Solved && goal.world != null && !goal.world.ChallengeRules && !MultiplayerSession.InMatch && !ReplayViewer.Active)
            {
                _bigLabel.normal.textColor = new Color(1f, 0.86f, 0.3f);
                _bigLabel.alignment = TextAnchor.MiddleLeft;
                TextFit.Label(new Rect(24, 16, UiScale.W * 0.3f, 60), Loc.T("Plan your route: the clock starts on your first step."), _bigLabel);
                _bigLabel.alignment = TextAnchor.MiddleCenter;
            }
            _bigLabel.normal.textColor = Color.white;
            TextFit.Label(new Rect(0, UiScale.H - 46, UiScale.W, 30),
                MapLegend() + Loc.T("White dot = you (same spot in every dimension)") + LegendGap + Loc.F($"Let go of {KeyBindings.Hint(GameAction.Map)} to close"), _bigLabel);
        }

        // Between the legend's entries. (Kept out of the translated text: each entry is its own, with no spaces at its ends to lose.)
        const string LegendGap = "   ·   ";

        /// <summary>What the full map's coloured markers mean in this game (arcade modes have their own): each entry translated, a gap after each.</summary>
        string MapLegend()
        {
            var s = MultiplayerSession.Instance;
            if (MultiplayerSession.InMatch && s != null && s.Settings.IsArcade)
            {
                var m = s.Settings;
                if (m.IsCoins) return Loc.T("Gold = the huge coin") + LegendGap;
                if (m.IsKing) return Loc.T("Gold ring = the zone") + LegendGap + Loc.T("Coloured dots = players") + LegendGap;
                if (m.IsHeist) return Loc.T("Key = the key (or its holder)") + (MultiplayerSession.HeistGoalShown ? LegendGap + Loc.T("Gold = goal") : "") + LegendGap + Loc.T("Coloured dots = players") + LegendGap;
                if (m.IsCollapse) return Loc.T("Green = start") + LegendGap + Loc.T("Gold = goal") + LegendGap + Loc.T("Red X = collapsed") + LegendGap;
                if (m.IsInfected) return Loc.T("Coloured dots = players near you") + LegendGap + Loc.T("Red = tracked survivors") + LegendGap;
                if (m.IsPotato) return Loc.T("Coloured dots = players") + LegendGap + Loc.T("Red ring = the bomb") + LegendGap;
                if (m.IsThinIce) return Loc.T("Black = ice gone") + LegendGap + Loc.T("Coloured dots = players") + LegendGap;
                if (m.IsTrails) return Loc.T("Coloured tiles = trails") + LegendGap + Loc.T("Coloured dots = players") + LegendGap + Loc.T("Red X = collapsed") + LegendGap;
                if (m.IsMinotaur) return s.LocalIsMinotaur
                    ? Loc.T("Coloured dots = runners in your dimension") + LegendGap + Loc.T("Gold rings = threads picked up") + LegendGap + Loc.T("Red = a door opening") + LegendGap
                    : Loc.T("Gold = your next thread") + LegendGap + Loc.T("Orange = threads you dropped") + LegendGap;
                if (m.IsPropHunt) return Loc.T("Nobody shows on the maps: hunt and hide by sight") + LegendGap;
            }
            return Loc.T("Green = start") + LegendGap + Loc.T("Gold = goal") + (goal != null && goal.locked && !goal.HasKey ? LegendGap + Loc.T("Key = the key") : "")
                + (universes != null && universes.CurrentUniverse != null && universes.CurrentUniverse.maze != null && universes.CurrentUniverse.maze.HasHoles ? LegendGap + Loc.T("Red X = hole") : "") + LegendGap;
        }

        // ---- The runner the maps and the compass show: yours, or in the replay viewer the run being watched ----

        /// <summary>The replay viewer's runner while a replay is open (null otherwise: your own runner).</summary>
        static Transform ReplayFigure => ReplayViewer.Active ? ReplayViewer.Instance.Figure : null;

        Vector2 ShownMapPosition
        {
            get
            {
                var f = ReplayFigure;
                return f != null ? universes.CurrentUniverse.maze.WorldToMap(f.position) : mover.MapPosition;
            }
        }

        float ShownYaw { get { var f = ReplayFigure; return f != null ? f.eulerAngles.y : mover.Yaw; } }

        /// <summary>The way the shown runner faces (the replay figure's nearest of north, east, south, west).</summary>
        Cardinal ShownFacing
        {
            get
            {
                var f = ReplayFigure;
                if (f == null) return mover.Facing;
                var best = Cardinal.North;
                float bestGap = 999f;
                for (int k = 0; k < 4; k++)
                {
                    float gap = Mathf.Abs(Mathf.DeltaAngle(f.eulerAngles.y, ((Cardinal)k).Yaw()));
                    if (gap < bestGap) { bestGap = gap; best = (Cardinal)k; }
                }
                return best;
            }
        }

        /// <summary>Every dimension's maze in a number-pad grid, with player, start and goal markers.</summary>
        void DrawGrid(Vector2 org, float s, float gap, bool large)
        {
            int size = universes.CurrentUniverse.maze.size;
            Vector2 mp = ShownMapPosition / size; // 0..1 across the maze
            float yawRad = ShownYaw * Mathf.Deg2Rad;
            var facing = new Vector2(Mathf.Sin(yawRad), -Mathf.Cos(yawRad)); // GUI y points down
            float scale = s / 76f;
            // How much to enlarge dots and labels for this map size.
            float k = large ? Mathf.Max(1.5f, scale * 0.6f) : Mathf.Max(1f, scale * 0.7f);
            GridShape(_maps.Length, out int cols, out int rows);
            Texture2D[] maps = _maps;

            for (int i = 0; i < _maps.Length; i++)
            {
                var u = universes.universes[i];
                var r = BlockAt(org, s, gap, i, cols, rows);
                if (!large || r.width * UiScale.Factor < _maps[i].width)
                {
                    // Mini map (or a full map squeezed into a tiny window): whole screen pixels, drawn 1:1
                    // from an image built at that size, so no wall line gets skipped.
                    r = SnapToPixels(r, out int screenPixels);
                    maps = MiniMaps(screenPixels);
                }
                bool current = i == universes.Current;

                if (current)
                {
                    // White frame around the current map (a border, so shaped mazes' cut-outs stay clear).
                    float b = Mathf.Max(3f, 2f * scale);
                    Fill(new Rect(r.x - b, r.y - b, r.width + 2 * b, b), Color.white);
                    Fill(new Rect(r.x - b, r.yMax, r.width + 2 * b, b), Color.white);
                    Fill(new Rect(r.x - b, r.y, b, r.height), Color.white);
                    Fill(new Rect(r.xMax, r.y, b, r.height), Color.white);
                }

                var old = GUI.color;
                GUI.color = current ? Color.white : new Color(1f, 1f, 1f, large ? 0.8f : 0.6f);
                GUI.DrawTexture(r, maps[i]);
                GUI.color = old;
                DrawMarkers(r, size, current || large ? 1f : 0.75f, i);

                // Player marker: same spot (and same size) in every dimension; brighter in the current one.
                // (Not while you're watching the others: you're no longer in the maze.)
                var p = new Vector2(r.x + mp.x * r.width, r.yMax - mp.y * r.height);
                float dot = 4f * k;
                bool watching = MultiplayerSession.Watching;
                if (!watching) DrawCircle(new Rect(p.x - dot / 2, p.y - dot / 2, dot, dot), current ? Color.white : new Color(1f, 1f, 1f, 0.6f));
                if (current && !watching)
                {
                    // White arrow (like your dot) just past the edge of your cell, so it sits over the wall line
                    // and onto the next tile: a wall drawn under it means you can't go that way. (Larger and white
                    // since 2026-12-02: a new player found the small red one hard to see.)
                    float cellPx = r.width / size;
                    float arrow = Mathf.Max(12f, cellPx * 0.8f);
                    var at = p + facing * (cellPx * 0.62f); // (0.8 left too big a gap from the dot: the owner, 2026-12-02)
                    DrawArrow(at, arrow, ShownYaw, Color.white);
                }

                // Online race: each opponent is a dot in their colour, only on the map of the dimension they're in.
                var session = MultiplayerSession.Instance;
                if (MultiplayerSession.InMatch && session != null)
                {
                    var maze = universes.CurrentUniverse.maze;
                    foreach (var o in session.Players)
                    {
                        if (o.isLocal || !o.hasState || o.left || o.finished || o.dimension != i) continue;
                        // Infected: a tracked survivor shows on a zombie's map wherever they are; otherwise
                        // only players close by in your dimension show.
                        bool tracked = session.ShowTrackedOnMap(o);
                        bool beacon = session.PropBeaconOnMap(o);   // (Prop Hunt: a hider who camped too long)
                        if (!tracked && !beacon && !session.ShowsOnMap(o)) continue;
                        var world = o.ghost != null && o.ghost.gameObject.activeInHierarchy ? o.ghost.position : maze.CellCenter(o.cell);
                        var m = maze.WorldToMap(world) / size;
                        var op = new Vector2(r.x + m.x * r.width, r.yMax - m.y * r.height);
                        float od = dot * 1.15f;
                        if (beacon)
                        {
                            // A pulsing yellow dot in a soft yellow glow.
                            float beat = GameSettings.Blink(5f);
                            float gs = od * (2.6f + 1.4f * beat);
                            DrawCircle(new Rect(op.x - gs / 2, op.y - gs / 2, gs, gs), new Color(1f, 0.9f, 0.2f, 0.25f + 0.25f * beat));
                            float bd = od * (1.3f + 0.25f * beat);
                            DrawCircle(new Rect(op.x - bd / 2 - 1, op.y - bd / 2 - 1, bd + 2, bd + 2), new Color(0f, 0f, 0f, 0.85f));
                            DrawCircle(new Rect(op.x - bd / 2, op.y - bd / 2, bd, bd), Color.Lerp(new Color(0.95f, 0.75f, 0.1f), new Color(1f, 1f, 0.45f), beat));
                            continue;
                        }
                        if (tracked)
                        {
                            // A flashing red dot in a pulsing red glow.
                            float flash = GameSettings.Blink(10f);
                            for (int h = 4; h >= 1; h--)
                            {
                                float hs = od * (1.8f + h * 1.5f + flash * 1.2f);
                                DrawCircle(new Rect(op.x - hs / 2, op.y - hs / 2, hs, hs), new Color(1f, 0.1f, 0.06f, (0.16f + 0.16f * flash) * (5 - h) / 4f));
                            }
                            float td = od * 1.6f;
                            DrawCircle(new Rect(op.x - td / 2 - 1, op.y - td / 2 - 1, td + 2, td + 2), new Color(0f, 0f, 0f, 0.85f));
                            DrawCircle(new Rect(op.x - td / 2, op.y - td / 2, td, td), Color.Lerp(new Color(0.6f, 0f, 0f), new Color(1f, 0.2f, 0.15f), flash));
                            continue;
                        }
                        DrawCircle(new Rect(op.x - od / 2 - 1, op.y - od / 2 - 1, od + 2, od + 2), new Color(0f, 0f, 0f, 0.8f));
                        DrawCircle(new Rect(op.x - od / 2, op.y - od / 2, od, od), o.color);
                    }
                }

                // King of the Dimension: the zone on its dimension's map, a pulsing purple ring round a gold dot
                // (faded once you've scored from it).
                if (MultiplayerSession.KingZoneOnMap(i, out var zoneCell, out bool zoneScored))
                {
                    var zp = MapToScreen(r, size, new Vector2(zoneCell.x + 0.5f, zoneCell.y + 0.5f));
                    float cellPx = r.width / size, pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
                    float fade = zoneScored ? 0.4f : 1f;
                    for (int h = 3; h >= 1; h--)
                    {
                        float hs = Mathf.Max(10f, cellPx * (1.2f + h * 0.9f + pulse * 0.8f));
                        DrawCircle(new Rect(zp.x - hs / 2, zp.y - hs / 2, hs, hs), new Color(0.65f, 0.3f, 1f, (0.14f + 0.12f * pulse) * (4 - h) / 3f * fade));
                    }
                    float zd = Mathf.Max(6f, cellPx * 1.1f);
                    DrawCircle(new Rect(zp.x - zd / 2 - 1, zp.y - zd / 2 - 1, zd + 2, zd + 2), new Color(0f, 0f, 0f, 0.85f * fade));
                    DrawCircle(new Rect(zp.x - zd / 2, zp.y - zd / 2, zd, zd), new Color(1f, 0.82f, 0.3f, fade));
                }

                // Coin Rush: the huge coin, on its dimension's map (silver coins don't show on the maps).
                MultiplayerSession.CoinsOnMap(i, _mapCoins);
                if (_mapCoins.Count > 0)
                {
                    float cellPx = r.width / size;
                    foreach (var (cc, big) in _mapCoins)
                    {
                        var cp = MapToScreen(r, size, new Vector2(cc.x + 0.5f, cc.y + 0.5f));
                        float cd = Mathf.Max(big ? 7f : 3f, cellPx * (big ? 1.1f : 0.45f));
                        DrawCircle(new Rect(cp.x - cd / 2 - 1, cp.y - cd / 2 - 1, cd + 2, cd + 2), new Color(0f, 0f, 0f, 0.7f));
                        DrawCircle(new Rect(cp.x - cd / 2, cp.y - cd / 2, cd, cd), big ? new Color(1f, 0.8f, 0.25f) : new Color(0.85f, 0.88f, 0.95f));
                    }
                }

                // Trails: every trail tile, in its owner's colour, on its dimension's map.
                MultiplayerSession.TrailsOnMap(i, _mapTrails);
                if (_mapTrails.Count > 0)
                {
                    float cellPx = r.width / size, td = Mathf.Max(3f, cellPx * 0.8f);
                    var oldCol = GUI.color;
                    foreach (var (tc, tcol) in _mapTrails)
                    {
                        var tp = MapToScreen(r, size, new Vector2(tc.x + 0.5f, tc.y + 0.5f));
                        GUI.color = tcol;
                        GUI.DrawTexture(new Rect(tp.x - td / 2f, tp.y - td / 2f, td, td), Texture2D.whiteTexture);
                    }
                    GUI.color = oldCol;
                }

                // The Minotaur: your next thread (a pulsing gold spool) and any threads you dropped, on their dimension's map.
                MultiplayerSession.ThreadsOnMap(i, _mapThreads);
                if (_mapThreads.Count > 0)
                {
                    float cellPx = r.width / size, pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                    foreach (var (tc, pile) in _mapThreads)
                    {
                        var tp = MapToScreen(r, size, new Vector2(tc.x + 0.5f, tc.y + 0.5f));
                        float td = Mathf.Max(pile ? 6f : 8f, cellPx * (pile ? 0.7f : 0.95f + 0.25f * pulse));
                        DrawCircle(new Rect(tp.x - td / 2 - 1, tp.y - td / 2 - 1, td + 2, td + 2), new Color(0f, 0f, 0f, 0.75f));
                        DrawCircle(new Rect(tp.x - td / 2, tp.y - td / 2, td, td), pile ? new Color(0.85f, 0.6f, 0.2f) : MultiplayerSession.MinoThreadColor);
                    }
                }

                // The Minotaur: a ring spreading out where a runner just picked up a thread (gold), and a
                // pulsing red ring on a door a runner is opening.
                MultiplayerSession.MinoPingsOnMap(i, _mapPings);
                if (_mapPings.Count > 0)
                {
                    float cellPx = r.width / size;
                    foreach (var (pc, kind, age) in _mapPings)
                    {
                        var pp = MapToScreen(r, size, new Vector2(pc.x + 0.5f, pc.y + 0.5f));
                        if (kind == 0)
                        {
                            float pd = Mathf.Max(10f, cellPx * Mathf.Lerp(1f, 4.5f, age));
                            DrawCircle(new Rect(pp.x - pd / 2, pp.y - pd / 2, pd, pd), new Color(1f, 0.82f, 0.3f, 0.55f * (1f - age)));
                            float cd = Mathf.Max(7f, cellPx * 0.9f);
                            DrawCircle(new Rect(pp.x - cd / 2 - 1, pp.y - cd / 2 - 1, cd + 2, cd + 2), new Color(0f, 0f, 0f, 0.8f * (1f - age)));
                            DrawCircle(new Rect(pp.x - cd / 2, pp.y - cd / 2, cd, cd), new Color(1f, 0.82f, 0.3f, 1f - age));
                        }
                        else
                        {
                            float beat = GameSettings.Blink(6f);
                            float gd = Mathf.Max(14f, cellPx * (2.4f + 1.2f * beat));
                            DrawCircle(new Rect(pp.x - gd / 2, pp.y - gd / 2, gd, gd), new Color(1f, 0.12f, 0.08f, 0.3f + 0.25f * beat));
                            float cd = Mathf.Max(9f, cellPx * 1.1f);
                            DrawCircle(new Rect(pp.x - cd / 2 - 1, pp.y - cd / 2 - 1, cd + 2, cd + 2), new Color(0f, 0f, 0f, 0.85f));
                            DrawCircle(new Rect(pp.x - cd / 2, pp.y - cd / 2, cd, cd), Color.Lerp(new Color(0.7f, 0.05f, 0.03f), new Color(1f, 0.3f, 0.2f), beat));
                        }
                    }
                }

                // Collapse: a dimension that's gone is dark with a red cross; the next one flashes red before it goes.
                int collapse = MultiplayerSession.CollapseStateOfDim(i);
                if (collapse != 0)
                {
                    var oldColor = GUI.color;
                    if (collapse == 2)
                    {
                        GUI.color = new Color(0f, 0f, 0f, 0.72f);
                        GUI.DrawTexture(r, Texture2D.whiteTexture);
                        GUI.color = new Color(1f, 0.2f, 0.15f, 0.9f);
                        float len = Mathf.Sqrt(r.width * r.width + r.height * r.height) * 0.8f, thick = Mathf.Max(2f, r.width * 0.05f);
                        foreach (float ang in new[] { 45f, -45f })
                        {
                            var m = GUI.matrix;
                            UiScale.RotateAround(ang, r.center);
                            GUI.DrawTexture(new Rect(r.center.x - len / 2f, r.center.y - thick / 2f, len, thick), Texture2D.whiteTexture);
                            GUI.matrix = m;
                        }
                    }
                    else
                    {
                        float flash = GameSettings.Blink(10f);
                        GUI.color = new Color(1f, 0.1f, 0.05f, 0.18f + 0.25f * flash);
                        GUI.DrawTexture(r, Texture2D.whiteTexture);
                        float b = Mathf.Max(2f, r.width * 0.035f);
                        GUI.color = new Color(1f, 0.15f, 0.1f, 0.6f + 0.4f * flash);
                        GUI.DrawTexture(new Rect(r.x, r.y, r.width, b), Texture2D.whiteTexture);
                        GUI.DrawTexture(new Rect(r.x, r.yMax - b, r.width, b), Texture2D.whiteTexture);
                        GUI.DrawTexture(new Rect(r.x, r.y, b, r.height), Texture2D.whiteTexture);
                        GUI.DrawTexture(new Rect(r.xMax - b, r.y, b, r.height), Texture2D.whiteTexture);
                    }
                    GUI.color = oldColor;
                }

                // Tutorial: the line to walk (on its dimension's map) and the pulsing map to shift into.
                if (Tutorial.Active) DrawTutorialRoute(i, r, size, k);
                if (_mapRects.Length != _maps.Length) _mapRects = new Rect[_maps.Length];
                _mapRects[i] = r;

                if (large)
                {
                    // Number and colour name above each map.
                    _bigLabel.normal.textColor = u.color;
                    TextFit.Label(new Rect(r.x, r.y - 30, r.width, 26), $"{i + 1} · {Loc.Upper(Palettes.Shown(u.name))}", _bigLabel);
                }
                else
                {
                    // Dimension number in the map's top-left corner, on a dark disc so it reads over walls.
                    float ls = 20f * k;
                    var lr = new Rect(r.x + 3, r.y + 3, ls, ls);
                    DrawCircle(lr, new Color(0f, 0f, 0f, 0.7f));
                    _letter.fontSize = Mathf.RoundToInt(13 * k);
                    _letter.normal.textColor = u.color;
                    TextFit.Label(lr, (i + 1).ToString(), _letter);
                }
            }
        }

        /// <summary>
        /// Start and goal as circles (smaller than a tile, so every wall line around them stays in view,
        /// and an open side reads at a glance), and in Locked modes a key icon on the key's tile.
        /// </summary>
        readonly System.Collections.Generic.List<(Vector2Int cell, bool big)> _mapCoins = new System.Collections.Generic.List<(Vector2Int, bool)>();
        readonly System.Collections.Generic.List<(Vector2Int cell, bool pile)> _mapThreads = new System.Collections.Generic.List<(Vector2Int, bool)>();
        readonly System.Collections.Generic.List<(Vector2Int cell, int kind, float age)> _mapPings = new System.Collections.Generic.List<(Vector2Int, int, float)>();
        readonly System.Collections.Generic.List<(Vector2Int cell, Color color)> _mapTrails = new System.Collections.Generic.List<(Vector2Int, Color)>();

        void DrawMarkers(Rect r, int size, float alpha, int dim = -1)
        {
            if (goal == null) return;
            float cell = r.width / size;
            Vector2 CentreOf(Vector2Int c) => MapToScreen(r, size, new Vector2(c.x + 0.5f, c.y + 0.5f));
            var shadow = new Color(0f, 0f, 0f, 0.75f * alpha);

            void Disc(Vector2Int c, Color col)
            {
                var p = CentreOf(c);
                float d = Mathf.Max(4f, cell * 0.62f), o = Mathf.Max(1f, cell * 0.08f);
                DrawCircle(new Rect(p.x - d / 2f - o, p.y - d / 2f - o, d + 2f * o, d + 2f * o), shadow);
                col.a = alpha;
                DrawCircle(new Rect(p.x - d / 2f, p.y - d / 2f, d, d), col);
            }
            if (!goal.noGoal)
            {
                Disc(goal.startCell, StartColor);
                Disc(goal.endCell, GoalColor);
            }
            else if (MultiplayerSession.HeistGoalShown) Disc(goal.endCell, GoalColor); // (Key Heist: once the goal is open)

            // Key Heist: the key, on the ground (every map) or with its holder (their dimension's map).
            if (MultiplayerSession.HeistKeyOnMap(dim, out var heistKey))
            {
                if (_keyIcon == null) _keyIcon = BuildKeyIcon(128);
                var kp = CentreOf(heistKey);
                float ks = Mathf.Max(10f, cell * 1.15f), pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);
                float hb = ks * (1.1f + 0.3f * pulse);
                DrawCircle(new Rect(kp.x - hb / 2f, kp.y - hb / 2f, hb, hb), new Color(1f, 0.75f, 0.3f, (0.25f + 0.2f * pulse) * alpha));
                DrawCircle(new Rect(kp.x - ks * 0.42f, kp.y - ks * 0.42f, ks * 0.84f, ks * 0.84f), new Color(0f, 0f, 0f, 0.6f * alpha));
                var oldKey = GUI.color;
                GUI.color = new Color(1f, 0.8f, 0.35f, alpha);
                GUI.DrawTexture(new Rect(kp.x - ks / 2f, kp.y - ks / 2f, ks, ks), _keyIcon);
                GUI.color = oldKey;
            }

            // Hot Potato: a pulsing red ring round the bomb carrier (on the map of their dimension).
            if (MultiplayerSession.PotatoBombOnMap(dim, out var bombCell))
            {
                var bp = CentreOf(bombCell);
                float pulse = GameSettings.Blink(9f);
                float bs = Mathf.Max(12f, cell * (1.5f + 0.5f * pulse));
                DrawCircle(new Rect(bp.x - bs / 2f, bp.y - bs / 2f, bs, bs), new Color(1f, 0.2f, 0.12f, (0.35f + 0.35f * pulse) * alpha));
                float core = Mathf.Max(6f, cell * 0.7f);
                DrawCircle(new Rect(bp.x - core / 2f, bp.y - core / 2f, core, core), new Color(0.08f, 0.06f, 0.06f, 0.95f * alpha));
            }

            if (goal.locked && !goal.HasKey)
            {
                if (_keyIcon == null) _keyIcon = BuildKeyIcon(128);
                var p = CentreOf(goal.keyCell);
                float ks = Mathf.Max(8f, cell * 0.95f);
                float bd = ks * 0.82f;
                DrawCircle(new Rect(p.x - bd / 2f, p.y - bd / 2f, bd, bd), new Color(0f, 0f, 0f, 0.55f * alpha));
                var old = GUI.color;
                GUI.color = new Color(KeyColor.r, KeyColor.g, KeyColor.b, alpha);
                GUI.DrawTexture(new Rect(p.x - ks / 2f, p.y - ks / 2f, ks, ks), _keyIcon);
                GUI.color = old;
            }
        }

        Texture2D _keyIcon;

        /// <summary>A key (round bow with a hole, a shaft, two teeth), white with a dark outline, lying diagonally.</summary>
        static Texture2D BuildKeyIcon(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                name = "HudKey",
            };
            var px = new Color[size * size];
            float S(float v) => v * size; // shape units (0..1) to pixels
            // Signed distance (pixels, positive inside) to a box centred at (cx, cy) with half-sizes (hx, hy).
            float Box(Vector2 q, float cx, float cy, float hx, float hy)
            {
                float dx = S(hx) - Mathf.Abs(q.x - S(cx)), dy = S(hy) - Mathf.Abs(q.y - S(cy));
                return Mathf.Min(dx, dy);
            }
            float Inside(Vector2 q)
            {
                // Bow: a ring at the left.
                float ring = Vector2.Distance(q, new Vector2(S(0.27f), S(0.5f)));
                float bow = Mathf.Min(S(0.22f) - ring, ring - S(0.08f));
                float shaft = Box(q, 0.63f, 0.5f, 0.2f, 0.075f);
                float tooth1 = Box(q, 0.77f, 0.36f, 0.055f, 0.12f);
                float tooth2 = Box(q, 0.62f, 0.39f, 0.045f, 0.09f);
                return Mathf.Max(bow, Mathf.Max(shaft, Mathf.Max(tooth1, tooth2)));
            }
            var mid = new Vector2(size / 2f, size / 2f);
            var rot = Quaternion.Euler(0f, 0f, 35f); // tilted, like a key lying on the floor
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 q = (Vector2)(rot * (new Vector2(x + 0.5f, y + 0.5f) - mid)) * 1.08f + mid;
                float d = Inside(q);
                float fill = Mathf.Clamp01(d + 0.5f);   // body
                float edge = Mathf.Clamp01(d + 5f);     // body + a thin outline
                var col = Color.Lerp(new Color(0.02f, 0.05f, 0.08f, 1f), Color.white, fill);
                col.a = edge;
                px[y * size + x] = col;
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        Rect[] _mapRects = new Rect[0];

        /// <summary>Where dimension i's map was last drawn (the full map while it's open), or an empty rect.</summary>
        public Rect MapRect(int i) => i >= 0 && i < _mapRects.Length ? _mapRects[i] : new Rect();

        /// <summary>
        /// Tutorial, on dimension i's map (drawn at r): the line still to walk, from the player to a ring
        /// at the shift point (in the colour of the dimension to shift into; gold at the goal). The map
        /// of the dimension to shift into gets a pulsing frame.
        /// </summary>
        void DrawTutorialRoute(int i, Rect r, int size, float k)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f);
            if (Tutorial.HighlightDimension == i)
            {
                var c = universes.universes[i].color;
                c.a = 0.5f + 0.5f * pulse;
                float b = 3f + 3f * pulse;
                Fill(new Rect(r.x - b, r.y - b, r.width + 2 * b, b), c);
                Fill(new Rect(r.x - b, r.yMax, r.width + 2 * b, b), c);
                Fill(new Rect(r.x - b, r.y, b, r.height), c);
                Fill(new Rect(r.xMax, r.y, b, r.height), c);
            }

            // The stretch to walk now (from where you are), and at a shift point the next stretch on
            // the map of the dimension to shift into.
            if (Tutorial.RouteForMap(out int dim, out var cells, out int from, out var endColor) && dim == i && cells.Count > 0)
                DrawRouteLine(r, size, cells, from, endColor, pulse, fromPlayer: true, alpha: 0.95f);
            if (Tutorial.NextRouteForMap(out int nextDim, out var nextCells, out var nextEnd) && nextDim == i && nextCells.Count > 0)
                DrawRouteLine(r, size, nextCells, 0, nextEnd, pulse, fromPlayer: false, alpha: 0.8f);
        }

        readonly List<Vector2> _routePoints = new List<Vector2>();

        static Vector2 MapToScreen(Rect r, int size, Vector2 m) => new Vector2(r.x + m.x / size * r.width, r.yMax - m.y / size * r.height);

        /// <summary>A gold line through cells[from..] (starting at the player's position, or that cell) with a ring at the end.</summary>
        void DrawRouteLine(Rect r, int size, List<Vector2Int> cells, int from, Color endColor, float pulse, bool fromPlayer, float alpha)
        {
            float cell = r.width / size;
            Vector2 CellAt(Vector2Int c) => MapToScreen(r, size, new Vector2(c.x + 0.5f, c.y + 0.5f));

            float w = Mathf.Max(5f, cell * 0.36f);
            var gold = new Color(1f, 0.86f, 0.3f, alpha);
            var points = _routePoints;
            points.Clear();
            points.Add(fromPlayer ? MapToScreen(r, size, mover.MapPosition) : CellAt(cells[from]));
            for (int n = from + 1; n < cells.Count; n++) points.Add(CellAt(cells[n]));
            // Dark outline first, then the gold line on top; round joints.
            for (int pass = 0; pass < 2; pass++)
            {
                float lw = pass == 0 ? w + 3f : w;
                var col = pass == 0 ? new Color(0f, 0f, 0f, 0.6f) : gold;
                for (int n = 0; n + 1 < points.Count; n++) DrawLine(points[n], points[n + 1], lw, col);
                for (int n = 1; n < points.Count; n++) DrawCircle(new Rect(points[n].x - lw / 2f, points[n].y - lw / 2f, lw, lw), col);
            }

            // The ring at the end of the line.
            var end = CellAt(cells[cells.Count - 1]);
            float ring = cell * (1.0f + 0.35f * pulse);
            DrawCircle(new Rect(end.x - ring / 2f - 2f, end.y - ring / 2f - 2f, ring + 4f, ring + 4f), new Color(0f, 0f, 0f, 0.7f));
            DrawCircle(new Rect(end.x - ring / 2f, end.y - ring / 2f, ring, ring), endColor);
            float inner = ring * 0.45f;
            DrawCircle(new Rect(end.x - inner / 2f, end.y - inner / 2f, inner, inner), Color.white);
        }

        /// <summary>A straight line from a to b, lw pixels wide.</summary>
        void DrawLine(Vector2 a, Vector2 b, float lw, Color c)
        {
            var d = b - a;
            float len = d.magnitude;
            if (len < 0.5f) return;
            var m = GUI.matrix;
            UiScale.RotateAround(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x, a.y - lw / 2f, len, lw), c);
            GUI.matrix = m;
        }

        /// <summary>Top-centre badge: the compass direction you're facing (N, E, S or W), in white.</summary>
        void DrawHeading()
        {
            Color color = Color.white;

            const float diameter = 96f;
            var circle = new Rect((UiScale.W - diameter) / 2f, 10f, diameter, diameter);
            DrawCircle(circle, new Color(0f, 0f, 0f, 0.65f));

            // The letter is drawn from strokes (not a font), so it sits in the exact centre of the
            // circle and looks the same in the editor and in builds (which use different fonts).
            const float letter = diameter * 0.5f;
            var old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(new Rect(circle.center.x - letter / 2f, circle.center.y - letter / 2f, letter, letter), HeadingLetter(ShownFacing));
            GUI.color = old;

            if (_goalArrowShown)
            {
                // The goal arrow: round the inside of the circle, its tip just inside the edge (see UpdateGoalArrow).
                // Wide and short (26 x 15), so its back stays clear of the letter in the middle at every angle.
                const float width = 26f, length = 15f;
                float a = _goalArrowAngle * Mathf.Deg2Rad;
                var dir = new Vector2(Mathf.Sin(a), -Mathf.Cos(a)); // (0 = up, clockwise; screen y runs down)
                float tipAt = diameter / 2f - 3f;
                DrawArrow(circle.center + dir * (tipAt - length * 0.475f), width, length, _goalArrowAngle, GoalArrowColor);
            }

            DrawShiftWarning(circle);
            if (ThirdPersonCamera.HomeHintShowing) DrawHomeHint(circle);
        }

        // ---- The goal arrow in the compass (the owner's design, 2026-12-02) ----
        // A red arrow runs round the inside of the compass circle, pointing the way to the goal as seen from the
        // camera: up is the way the camera faces, so it follows free look and the whole-maze view as well as the
        // runner's turns. It glides there (eased), never jumps.

        static readonly Color GoalArrowColor = new Color(1f, 0.18f, 0.14f);
        const float GoalArrowEase = 0.12f; // seconds (roughly) it takes to catch up
        float _goalArrowAngle, _goalArrowVel;
        bool _goalArrowShown;

        void UpdateGoalArrow()
        {
            bool was = _goalArrowShown;
            _goalArrowShown = false;
            var cam = Camera.main;
            if (goal == null || cam == null || universes == null || goal.Solved || MapHidden) return;
            if (goal.noGoal && !MultiplayerSession.HeistGoalShown) return; // (arcade modes without a goal; Key Heist once it's open)
            var maze = universes.CurrentUniverse.maze;
            if (maze == null) return;
            var fig = ReplayFigure;
            Vector3 from = fig != null ? fig.position : mover != null ? mover.transform.position : cam.transform.position;
            Vector3 toGoal = maze.CellCenter(goal.endCell) - from;
            toGoal.y = 0f;
            Vector3 look = cam.transform.forward;
            look.y = 0f;
            if (look.sqrMagnitude < 1e-6f) look = cam.transform.up; // (looking straight down: the top of the screen)
            look.y = 0f;
            if (toGoal.sqrMagnitude < 0.25f || look.sqrMagnitude < 1e-6f) return; // (standing on it)
            float target = Vector3.SignedAngle(look, toGoal, Vector3.up); // (+ = to the right, clockwise)
            _goalArrowAngle = was
                ? Mathf.SmoothDampAngle(_goalArrowAngle, target, ref _goalArrowVel, GoalArrowEase, Mathf.Infinity, Time.unscaledDeltaTime)
                : target;
            if (!was) _goalArrowVel = 0f;
            _goalArrowShown = true;
        }

        /// <summary>
        /// Beside the compass while the mouse has swung the camera off its standard view: a little mouse with its left
        /// button flashing and "Home camera" (the owner's design, 2026-12-02). A left click brings the view home now.
        /// </summary>
        GUIStyle _homeHintText;

        void DrawHomeHint(Rect compass)
        {
            var box = new Rect(compass.xMax + 12f, compass.center.y - 30f, 0f, 60f);
            var label = Loc.T("Home camera");
            float textW = Mathf.Ceil(_small.CalcSize(new GUIContent(label)).x);
            box.width = 14f + 30f + 10f + textW + 16f;
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.65f));

            // The mouse: a rounded body, the two buttons split down the middle, the left one flashing gold.
            var body = new Rect(box.x + 14f, box.y + 8f, 30f, 44f);
            UiLook.Chip(body, new Color(0.92f, 0.92f, 0.95f), 14f);
            bool on = Mathf.Repeat(Time.unscaledTime, 0.9f) < 0.5f;
            var left = new Rect(body.x + 3f, body.y + 3f, body.width / 2f - 4f, body.height * 0.42f - 3f);
            UiLook.Chip(left, on ? new Color(1f, 0.78f, 0.2f) : new Color(0.62f, 0.62f, 0.68f), 6f);
            Fill(new Rect(body.center.x - 1f, body.y + 2f, 2f, body.height * 0.42f - 1f), new Color(0.25f, 0.25f, 0.3f));
            Fill(new Rect(body.x + 2f, body.y + body.height * 0.42f, body.width - 4f, 2f), new Color(0.25f, 0.25f, 0.3f));

            _homeHintText ??= new GUIStyle(_small) { alignment = TextAnchor.MiddleLeft };
            TextFit.Label(new Rect(body.xMax + 10f, box.y, textW + 8f, box.height), label, _homeHintText);
        }

        /// <summary>Online races: under the compass, how many shifts are left once you're within 10 of the limit.</summary>
        void DrawShiftWarning(Rect compass)
        {
            var s = MultiplayerSession.Instance;
            if (s == null || !s.LocalRacing) return;
            int left = s.ShiftsLeft;
            if (left > MultiplayerSession.ShiftWarnLeft) return;
            var r = new Rect(compass.center.x - 230f, compass.yMax + 6f, 460f, 34f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.7f));
            var oldColour = _small.normal.textColor;
            var oldAlign = _small.alignment;
            int oldSize = _small.fontSize;
            _small.alignment = TextAnchor.MiddleCenter;
            _small.fontSize = 18;
            _small.normal.textColor = left <= 3 ? new Color(1f, 0.4f, 0.35f) : new Color(1f, 0.75f, 0.3f);
            TextFit.Label(r, left == 1 ? Loc.T("1 shift left before you're out!") : Loc.F($"{left} shifts left before you're out"), _small);
            _small.normal.textColor = oldColour;
            _small.alignment = oldAlign;
            _small.fontSize = oldSize;
        }

        // ---------------- Heading letters (N, E, S, W), drawn from strokes ----------------

        static Texture2D[] s_letters;

        static Texture2D HeadingLetter(Cardinal facing)
        {
            if (s_letters == null) s_letters = new Texture2D[4];
            int i = (int)facing & 3;
            if (s_letters[i] == null) s_letters[i] = BuildLetter(facing);
            return s_letters[i];
        }

        /// <summary>
        /// A bold white capital (N, E, S or W) with round stroke ends, centred in a square texture:
        /// its outline is exactly 1 unit tall and centred, so it lines up with the circle every time.
        /// </summary>
        static Texture2D BuildLetter(Cardinal facing)
        {
            const int size = 128;
            const float stroke = 0.085f; // half the stroke width, in letter heights
            var segs = new List<(Vector2 a, Vector2 b)>();
            void Line(float ax, float ay, float bx, float by) => segs.Add((new Vector2(ax, ay), new Vector2(bx, by)));
            void Arc(float cx, float cy, float r, float fromDeg, float toDeg)
            {
                const int steps = 24;
                for (int k = 0; k < steps; k++)
                {
                    float a0 = Mathf.Lerp(fromDeg, toDeg, k / (float)steps) * Mathf.Deg2Rad, a1 = Mathf.Lerp(fromDeg, toDeg, (k + 1) / (float)steps) * Mathf.Deg2Rad;
                    Line(cx + Mathf.Cos(a0) * r, cy + Mathf.Sin(a0) * r, cx + Mathf.Cos(a1) * r, cy + Mathf.Sin(a1) * r);
                }
            }

            // Stroke centre lines span y -0.5+stroke .. 0.5-stroke, so the drawn letter (with its
            // round ends) is exactly 1 tall; each letter is centred on x = 0.
            float t = 0.5f - stroke, b = -0.5f + stroke;
            switch (facing)
            {
                case Cardinal.North:
                    { float w = 0.30f; Line(-w, b, -w, t); Line(-w, t, w, b); Line(w, b, w, t); break; }
                case Cardinal.East:
                    { float l = -0.24f, r = 0.26f; Line(l, b, l, t); Line(l, t, r, t); Line(l, 0f, r - 0.05f, 0f); Line(l, b, r, b); break; }
                case Cardinal.South:
                    {
                        // Two bowls meeting in the middle: the top one opens to the lower right, the bottom one to the upper left.
                        float r = (t - b) / 4f;
                        Arc(0f, r, r, 35f, 270f);
                        Arc(0f, -r, r, 90f, -145f);
                        break;
                    }
                default: // West
                    { float w = 0.44f; Line(-w, t, -w * 0.5f, b); Line(-w * 0.5f, b, 0f, t - 0.28f); Line(0f, t - 0.28f, w * 0.5f, b); Line(w * 0.5f, b, w, t); break; }
            }

            // The drawn shape's actual bounds, so it's centred exactly (horizontally too).
            float minX = 99f, maxX = -99f;
            foreach (var (a, c) in segs) { minX = Mathf.Min(minX, Mathf.Min(a.x, c.x)); maxX = Mathf.Max(maxX, Mathf.Max(a.x, c.x)); }
            float shift = -(minX + maxX) / 2f;

            var px = new Color[size * size];
            float pixel = 1f / size;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                var p = new Vector2((x + 0.5f) / size - 0.5f - shift, (y + 0.5f) / size - 0.5f);
                float d = 99f;
                foreach (var (a, c) in segs)
                {
                    var pa = p - a; var ba = c - a;
                    float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
                    d = Mathf.Min(d, (pa - ba * h).magnitude);
                }
                float alpha = Mathf.Clamp01(0.5f - (d - stroke) / pixel);
                px[y * size + x] = new Color(1f, 1f, 1f, alpha);
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = $"Heading_{facing}", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave,
            };
            tex.SetPixels(px);
            tex.Apply(true, true);
            return tex;
        }

        void InitStyles()
        {
            if (_title != null) return;
            _heading = new GUIStyle(GUI.skin.label)
            {
                fontSize = 66, // 1.5x the original 44
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                padding = new RectOffset(0, 0, 0, 0),
                margin = new RectOffset(0, 0, 0, 0),
                clipping = TextClipping.Overflow,
            };
            _title = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };
            _small = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            _small.normal.textColor = Color.white;
            _letter = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
            _bigTitle = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _bigTitle.normal.textColor = Color.white;
            _bigLabel = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
        }

        void OnDestroy()
        {
            DestroyAll(_maps);
            DestroyAll(_mini);
            if (_circle != null) Destroy(_circle);
        }
    }
}
