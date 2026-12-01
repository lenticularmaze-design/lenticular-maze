using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    public enum MazeSizeOption
    {
        Small = 9,
        Medium = 13,
        Large = 17,
        Huge = 21,
    }

    public enum MazeDifficulty
    {
        Easy,
        Normal,
        Hard,
        Expert,
        Master, // Expert-plus, with holes in the floor of some universes
    }

    /// <summary>
    /// Generates the multi-universe maze at runtime, in any size and difficulty, with a new
    /// random layout each time. Builds every universe's geometry (plain or castle style), places
    /// the start pad and goal gem, and resets the player and HUD. Press N for the New Maze menu.
    /// Runs after the other scripts' Awake (execution order 100) so the first maze exists before
    /// anything's Start.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public partial class MazeWorld : MonoBehaviour
    {
        public UniverseManager universes;
        public CardinalMover mover;
        public MazeGoal goal;
        public MazeHud hud;

        [Tooltip("URP Lit, for plain walls, floors and runners.")]
        public Shader litShader;
        [Tooltip("Lenticular/Watercolor, for the castle skin.")]
        public Shader watercolorShader;
        [Tooltip("Lenticular/WispAura, for the Wisp runner's glow.")]
        public Shader auraShader;
        public Material startMaterial;
        public Material goalMaterial;

        // ---- Player look choices (saved between sessions) ----
        // Same order as the runners they pair with: None/Classic, Castle/Knight, Wisp Woods/Wisp,
        // Neon City/Suit, Haunted House/Ghost, Enchanted Forest/Fairy, Wild West/Cowboy, Space Station/Astronaut.
        // New packs go on the end.
        public static readonly string[] MazeSkinNames = { Loc.Mark("None"), Loc.Mark("Castle"), Loc.Mark("Wisp Woods"), Loc.Mark("Neon City"), Loc.Mark("Haunted House"), Loc.Mark("Enchanted Forest"), Loc.Mark("Wild West"), Loc.Mark("Space Station"), Loc.Mark("Vampiric"), Loc.Mark("Raceway"), Loc.Mark("Prison Break"), Loc.Mark("Other Worldly"), Loc.Mark("Battlefield"), Loc.Mark("Hydro Race"), Loc.Mark("Colosseum"), Loc.Mark("Construction Site"), Loc.Mark("The Pitch"), Loc.Mark("The Labyrinth"), Loc.Mark("Great Wall"), Loc.Mark("Dia De Los Muertos") };

        // The size and difficulty names as ToString() gives them, so they reach the translation table
        // (they're drawn with Loc.T(value.ToString())).
        internal static readonly string[] SizeNamesForTable = { Loc.Mark("Small"), Loc.Mark("Medium"), Loc.Mark("Large"), Loc.Mark("Huge") };
        internal static readonly string[] DifficultyNamesForTable = { Loc.Mark("Easy"), Loc.Mark("Normal"), Loc.Mark("Hard"), Loc.Mark("Expert"), Loc.Mark("Master") };
        const int MazeSkinListVersion = 2;  // bump when skins are inserted, and convert saved choices in Awake
        const string MazeSkinVersionKey = "Lenticular.MazeSkinVersion";
        const string PaletteKey = "Lenticular.Palette";
        const string MazeSkinKey = "Lenticular.MazeSkin";
        const string RunnerKey = "Lenticular.Runner";

        public int PaletteIndex { get; private set; }
        public int MazeSkinIndex { get; private set; }
        public int RunnerIndex { get; private set; }
        public bool CastleStyle => MazeSkinIndex == 1;
        public bool WispStyle => MazeSkinIndex == 2;
        public bool NeonStyle => MazeSkinIndex == 3;
        public bool HauntedStyle => MazeSkinIndex == 4;
        public bool EnchantedStyle => MazeSkinIndex == 5;
        public bool WesternStyle => MazeSkinIndex == 6;
        public bool SpaceStyle => MazeSkinIndex == 7;
        public bool VampiricStyle => MazeSkinIndex == 8;
        public bool RacewayStyle => MazeSkinIndex == 9;
        public bool PrisonStyle => MazeSkinIndex == 10;
        public bool AlienStyle => MazeSkinIndex == 11;
        public bool BattleStyle => MazeSkinIndex == 12;
        public bool HydroStyle => MazeSkinIndex == 13;
        public bool ColosseumStyle => MazeSkinIndex == 14;
        public bool ConstructionStyle => MazeSkinIndex == 15;
        public event System.Action LookChanged;

        MazeGeometry.Skin[] _skins;
        MaterialPropertyBlock _towerBlock;
        Material _flame;            // shared candle-flame material (Haunted House), flickered in Update
        int _flickerStep = -1;
        static readonly Color FlameColor = new Color(1f, 0.5f, 0.14f);
        Material _firefly;          // shared firefly material (Enchanted Forest), twinkled in Update
        static readonly Color FireflyColor = new Color(1f, 0.88f, 0.42f);
        UnityEngine.Rendering.Universal.Bloom _bloom;

        // Day environment (as built), so night skins can switch away and back.
        Light _sun;
        Color _dayAmbient, _daySunColor, _dayBackground;
        float _daySunIntensity;
        Quaternion _daySunRotation;
        bool _dayFog;
        UnityEngine.Rendering.Volume _nightVolume;
        Light _playerLight;

        public float cellSize = 3f;
        public float wallHeight = 3f;
        public float wallThickness = 0.3f;

        [Header("First maze")]
        public MazeSizeOption startSize = MazeSizeOption.Medium;
        public MazeDifficulty startDifficulty = MazeDifficulty.Normal;
        [Tooltip("Maze number for the first (title background) maze, 1-999999. 0 = random every time.")]
        public int fixedSeed;

        // ---- Number of dimensions (chosen on the title screen; used by the next maze generated) ----
        public const int MinDimensions = 2, MaxDimensions = 9;
        const string DimensionsKey = "Lenticular.Dimensions";

        /// <summary>Dimensions for the next maze (2-9, saved). The current maze keeps the number it was made with.</summary>
        public int DimensionCount { get; private set; } = 4;

        /// <summary>Most dimensions this scene can hold (9 once the scene has nine dimension layers).</summary>
        public int MaxDimensionsAvailable => Mathf.Min(MaxDimensions, universes.universes.Length);

        public void SetDimensionCount(int count)
        {
            count = Mathf.Clamp(count, MinDimensions, MaxDimensionsAvailable);
            if (count == DimensionCount) return;
            DimensionCount = count;
            PlayerPrefs.SetInt(DimensionsKey, count);
            PlayerPrefs.Save();
        }

        public MazeSizeOption CurrentSize { get; private set; }
        public MazeDifficulty CurrentDifficulty { get; private set; }
        /// <summary>Outline of the current maze (Square = normal).</summary>
        public MazeShape CurrentShape { get; private set; }

        /// <summary>The play mode of the current run (set when a game is started from the title screen).</summary>
        public GameMode CurrentMode { get; set; } = GameMode.Normal;

        /// <summary>Is the current run played with Challenge rules?</summary>
        public bool ChallengeRules => GameModes.HasChallengeRules(CurrentMode);

        /// <summary>Is the current run played with Hardcore rules (maps show outlines only)?</summary>
        public bool HardcoreRules => GameModes.HasHardcoreRules(CurrentMode);

        /// <summary>Is the current run played with Locked rules (plasma field on the goal, find the key)?</summary>
        public bool LockedRules => GameModes.HasLockedRules(CurrentMode);
        /// <summary>The maze's own number (the seed code's last six digits).</summary>
        public int CurrentMazeNumber { get; private set; }

        /// <summary>
        /// The full seed: size, difficulty, dimensions, shape and maze number in one number (see
        /// <see cref="SeedCode"/>). <see cref="GenerateFromCode"/> rebuilds exactly this maze.
        /// </summary>
        public long CurrentSeedCode { get; private set; }
        public int CurrentMinShifts { get; private set; }
        public int TargetShifts { get; private set; }
        public string LastReport { get; private set; } = "";
        public bool MenuOpen => _menuOpen;

        /// <summary>
        /// The Daily or Monthly challenge being played (null for any other maze). Its seed is secret:
        /// never shown, logged or saved, and the run isn't kept in the personal records.
        /// </summary>
        public ChallengeMaze ActiveChallenge { get; private set; }
        public bool SecretSeed => ActiveChallenge != null;
        ChallengeMaze _pendingChallenge;

        /// <summary>
        /// The Multiplayer Arcade mode the current maze was built for (None otherwise). Arcade mazes
        /// give every dimension its own open, fully walkable maze (no forced shifts: see
        /// MazePuzzle.TryGenerateArcade), and Coin Rush always has holes. Set only through
        /// <see cref="GenerateArcadeFromCode"/>; any other new maze is an ordinary one.
        /// </summary>
        public ArcadeMode CurrentArcade { get; private set; }
        ArcadeMode _pendingArcade;

        public bool GenerateArcadeFromCode(long code, ArcadeMode arcade)
        {
            _pendingArcade = arcade;
            bool ok = GenerateFromCode(code);
            _pendingArcade = ArcadeMode.None;
            return ok;
        }

        /// <summary>Build a Daily or Monthly challenge maze (with the seed kept secret). Its mode must already be set.</summary>
        public bool GenerateChallenge(ChallengeMaze c)
        {
            // If a maze number can't make a puzzle, the next ones are tried (the same for every player).
            for (int k = 0; k < 20; k++)
            {
                _pendingChallenge = c;
                int number = 1 + (c.number - 1 + k * 7919) % (SeedCode.MazeNumberLimit - 1);
                if (Generate(c.size, c.difficulty, number, c.shape, Mathf.Min(c.dimensions, MaxDimensionsAvailable))) return true;
            }
            _pendingChallenge = null;
            return false;
        }

        Transform _startPad, _goalPad, _gem;
        bool _menuOpen;
        MazeSizeOption _menuSize;
        MazeDifficulty _menuDifficulty;
        bool _enterWasDown;
        GUIStyle _title, _label, _info, _desc, _button, _selected;

        /// <summary>Puzzle settings for a difficulty, scaled a little with maze size.</summary>
        public static (int segments, int minShifts, int variations, int openings) Preset(MazeDifficulty d, int size)
        {
            float area = size * size / 169f; // relative to 13x13
            (int seg, int min, int var, int open) p = d switch
            {
                MazeDifficulty.Easy => (4, 2, 4, 6),
                MazeDifficulty.Normal => (6, 4, 8, 3),
                MazeDifficulty.Hard => (8, 6, 12, 2),
                MazeDifficulty.Expert => (10, 8, 16, 1),
                _ => (12, 10, 18, 1), // Master
            };
            return (p.seg + Mathf.RoundToInt((size - 13) / 4f),
                    p.min,
                    Mathf.RoundToInt(p.var * area),
                    Mathf.RoundToInt(p.open * area));
        }

        /// <summary>
        /// Arcade maps: how open each dimension's maze is (1 = most open). Every difficulty stays easy
        /// to roam; harder ones just keep a few more walls and dead ends.
        /// </summary>
        /// <summary>Collapse: the fewest shifts its goal should take, and how small its walled areas are (cells each).</summary>
        public static int CollapseShifts(MazeDifficulty d) => d <= MazeDifficulty.Normal ? 4 : d == MazeDifficulty.Hard ? 6 : 8;
        public static int CollapseCellsPerArea(MazeDifficulty d) => d <= MazeDifficulty.Normal ? 10 : d == MazeDifficulty.Hard ? 8 : 6;

        public static float ArcadeOpenness(MazeDifficulty d) =>
            d <= MazeDifficulty.Normal ? 1f : d == MazeDifficulty.Hard ? 0.6f : 0.25f;

        /// <summary>Share of each universe's cells that are holes (Master only).</summary>
        public static float HoleFraction(MazeDifficulty d) => d == MazeDifficulty.Master ? 0.12f : 0f;

        void Awake()
        {
            goal.world = this;
            // Saved look: palette, maze skin and runner (defaults: Classic, None, Classic).
            Palettes.LoadStandard(); // the player's own Standard colours, if they customised them
            PaletteIndex = Mathf.Clamp(PlayerPrefs.GetInt(PaletteKey, 0), 0, Palettes.All.Length - 1);
            // Saved before Wisp Woods was inserted at 2: Neon City and Haunted House each moved up one.
            if (PlayerPrefs.GetInt(MazeSkinVersionKey, 1) < MazeSkinListVersion)
            {
                int old = PlayerPrefs.GetInt(MazeSkinKey, 0);
                if (old >= 2) PlayerPrefs.SetInt(MazeSkinKey, old + 1);
                PlayerPrefs.SetInt(MazeSkinVersionKey, MazeSkinListVersion);
                PlayerPrefs.Save();
            }
            MazeSkinIndex = Demo.Skin(Mathf.Clamp(PlayerPrefs.GetInt(MazeSkinKey, 0), 0, MazeSkinNames.Length - 1));
            RunnerIndex = Demo.Runner(Mathf.Clamp(PlayerPrefs.GetInt(RunnerKey, 0), 0, RunnerLibrary.Names.Length - 1));
            DimensionCount = Mathf.Clamp(PlayerPrefs.GetInt(DimensionsKey, 4), MinDimensions, MaxDimensionsAvailable);

            CaptureDayEnvironment();
            CreateMaterials();
            ApplyPalette();
            ApplyEnvironment();
            if (auraShader == null) auraShader = Shader.Find("Lenticular/WispAura");
            RunnerLibrary.Build(RunnerIndex, mover.transform, mover.gameObject.layer, litShader, watercolorShader, auraShader);

            CreateMarkers();
            int seed = fixedSeed > 0 ? 1 + (fixedSeed - 1) % (SeedCode.MazeNumberLimit - 1) : NewSeed();
            Generate(startSize, startDifficulty, seed);
        }

        // ---------------- Look: palette, maze skin, runner ----------------

        public void SetPalette(int index)
        {
            PaletteIndex = Mathf.Clamp(index, 0, Palettes.All.Length - 1);
            PlayerPrefs.SetInt(PaletteKey, PaletteIndex);
            PlayerPrefs.Save();
            ApplyPalette();
            LookChanged?.Invoke();
        }

        /// <summary>Show a maze skin without choosing it (nothing saved; HitchTest, the hidden frame recorder).</summary>
        internal void ShowMazeSkinForTest(int index)
        {
            index = Mathf.Clamp(index, 0, MazeSkinNames.Length - 1);
            if (index == MazeSkinIndex) return;
            MazeSkinIndex = index;
            BuildGeometry();
            ApplyEnvironment();
            LookChanged?.Invoke();
        }

        public void SetMazeSkin(int index)
        {
            index = Demo.Skin(Mathf.Clamp(index, 0, MazeSkinNames.Length - 1));
            if (index == MazeSkinIndex) return;
            MazeSkinIndex = index;
            PlayerPrefs.SetInt(MazeSkinKey, MazeSkinIndex);
            PlayerPrefs.Save();
            BuildGeometry(); // same mazes, new skin
            ApplyEnvironment();
            LookChanged?.Invoke();
        }

        public void SetRunner(int index)
        {
            RunnerIndex = Demo.Runner(Mathf.Clamp(index, 0, RunnerLibrary.Names.Length - 1));
            PlayerPrefs.SetInt(RunnerKey, RunnerIndex);
            PlayerPrefs.Save();
            if (RunnerOverride < 0) RunnerLibrary.Build(RunnerIndex, mover.transform, mover.gameObject.layer, litShader, watercolorShader, auraShader);
            LookChanged?.Invoke();
        }

        /// <summary>
        /// A match's maze skin (The Minotaur: The Labyrinth; Prop Hunt: a random one), the same for
        /// everyone whether they own it or not. Not saved: -1 puts your own skin back. Only the
        /// skin index changes here; the caller's next maze build uses it (or call with rebuild).
        /// </summary>
        public void SetMatchSkin(int index, bool rebuild = false)
        {
            int saved = Demo.Skin(Mathf.Clamp(PlayerPrefs.GetInt(MazeSkinKey, 0), 0, MazeSkinNames.Length - 1));
            int want = index >= 0 ? Mathf.Clamp(index, 0, MazeSkinNames.Length - 1) : saved;
            MatchSkin = index >= 0 ? want : -1;
            if (want == MazeSkinIndex) return;
            MazeSkinIndex = want;
            ApplyEnvironment();
            if (rebuild) BuildGeometry();
            LookChanged?.Invoke();
        }

        /// <summary>The skin a match is showing everyone (-1: none, your own skin shows).</summary>
        public int MatchSkin { get; private set; } = -1;

        /// <summary>
        /// One dimension's maze changed (The Minotaur broke or rebuilt a wall): build its geometry
        /// and wall colliders again. The dimension on screen is rebuilt now; any other waits until
        /// it's shown (or a later frame).
        /// </summary>
        public void RebuildDimension(int dim)
        {
            if (_built == null || dim < 0 || dim >= _built.Length) return;
            ClearUniverse(dim);
            _wallCollidersFor[dim] = null;
            if (dim == universes.Current) BuildUniverse(dim);
            else _buildPending = true;
        }

        /// <summary>
        /// Prop Hunt: rebuild this dimension recording every decoration piece (mesh, material and
        /// where it went, in world space), for the disguises and lookalikes.
        /// </summary>
        public List<MazeGeometry.PieceRecord> RecordDimensionProps(int dim)
        {
            if (_built == null || dim < 0 || dim >= _built.Length) return new List<MazeGeometry.PieceRecord>();
            MazeGeometry.StartRecordingPieces();
            BuildUniverse(dim);
            return MazeGeometry.TakeRecordedPieces();
        }

        // Each dimension has its own copy of the skin's materials (tinted in its colour): dimension 1's → this dimension's.
        Dictionary<Material, Material>[] _dimMaterials;
        MazeGeometry.Skin[] _dimMaterialsFor;

        /// <summary>
        /// This dimension's version of one of dimension 1's skin materials (Prop Hunt's disguises are
        /// copied from dimension 1 and wear the colours of the dimension they're in). Materials that
        /// aren't per dimension come back unchanged.
        /// </summary>
        public Material DimensionMaterial(Material dim1, int dim)
        {
            if (dim1 == null || _skins == null || dim <= 0 || dim >= _skins.Length) return dim1;
            if (_dimMaterials == null || _dimMaterialsFor != _skins)
            {
                _dimMaterialsFor = _skins;
                _dimMaterials = new Dictionary<Material, Material>[_skins.Length];
                var fields = typeof(MazeGeometry.Skin).GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                for (int d = 1; d < _skins.Length; d++)
                {
                    var map = _dimMaterials[d] = new Dictionary<Material, Material>();
                    if (_skins[0] == null || _skins[d] == null) continue;
                    foreach (var f in fields)
                    {
                        if (f.FieldType != typeof(Material)) continue;
                        var a = f.GetValue(_skins[0]) as Material;
                        var b = f.GetValue(_skins[d]) as Material;
                        if (a != null && b != null && a != b && !map.ContainsKey(a)) map[a] = b;
                    }
                }
            }
            var m = _dimMaterials[dim];
            return m != null && m.TryGetValue(dim1, out var r) ? r : dim1;
        }

        /// <summary>A look worn for now without changing your chosen runner (Infected: the zombie), or -1.</summary>
        public int RunnerOverride { get; private set; } = -1;

        /// <summary>The runner you're showing: the override if there is one, else your chosen runner (sent to other players).</summary>
        public int ShownRunner => RunnerOverride >= 0 ? RunnerOverride : RunnerIndex;

        /// <summary>Wear a look for now (-1 = back to your own runner). Your chosen runner isn't changed.</summary>
        public void SetRunnerOverride(int index)
        {
            if (index == RunnerOverride) return;
            RunnerOverride = index;
            RunnerLibrary.Build(ShownRunner, mover.transform, mover.gameObject.layer, litShader, watercolorShader, auraShader);
        }

        // ---------------- Arcade (no goal, a set spawn) ----------------

        /// <summary>
        /// Arcade modes (Infected): this maze has no goal (its pads and beacon hidden, never finished),
        /// and you start on this cell in this dimension, facing an open side.
        /// </summary>
        public void UseArcadeStart(Vector2Int cell, int dimension)
        {
            var maze = universes.universes[Mathf.Clamp(dimension, 0, universes.ActiveCount - 1)].maze;
            var facing = ArcadeStartFacing(maze, cell);
            mover.startCell = cell;
            mover.startFacing = facing;
            goal.startCell = cell;
            goal.startFacing = facing;
            goal.startUniverse = Mathf.Clamp(dimension, 0, universes.ActiveCount - 1);
            goal.noGoal = true;
            SetGoalMarkersShown(false);
            goal.Restart();
            if (hud != null) hud.RefreshMaps();
        }

        /// <summary>Facing the longest straight open run from here (so an arcade start never faces a wall or the edge).</summary>
        public static Cardinal ArcadeStartFacing(MazeLayout maze, Vector2Int cell)
        {
            var facing = Cardinal.North;
            int longest = -1;
            foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
            {
                int n = 0;
                for (var c = cell; n < 40 && maze.CanMove(c, d); c += d.Step()) n++;
                if (n > longest) { longest = n; facing = d; }
            }
            return facing;
        }

        /// <summary>Arcade modes: show or hide the goal (pad and beacon) without making it reachable.</summary>
        public void ShowArcadeGoal(bool show)
        {
            if (_goalPad != null && _goalPad.gameObject.activeSelf != show) _goalPad.gameObject.SetActive(show);
            if (_gem != null && _gem.gameObject.activeSelf != show) _gem.gameObject.SetActive(show);
        }

        void SetGoalMarkersShown(bool show)
        {
            if (_startPad != null) _startPad.gameObject.SetActive(show);
            if (_goalPad != null) _goalPad.gameObject.SetActive(show);
            if (_gem != null) _gem.gameObject.SetActive(show);
        }

        /// <summary>One set of materials per universe, recoloured in place when the palette changes.</summary>
        void CreateMaterials()
        {
            Material Lit(string name)
            {
                var m = new Material(litShader) { name = name };
                m.SetFloat("_Smoothness", 0.15f);
                return m;
            }
            Material Wc(string name, float pattern, Vector2 block, float wash, float paperBleed = 0.3f, float inkWidth = 2.2f)
            {
                var m = new Material(watercolorShader) { name = name };
                m.SetFloat("_Pattern", pattern);
                m.SetVector("_BlockSize", new Vector4(block.x, block.y, 0, 0));
                m.SetFloat("_WashScale", wash);
                m.SetFloat("_PaperBleed", paperBleed);
                m.SetFloat("_InkWidth", inkWidth);
                return m;
            }
            // Watercolour for small sculpted things that stand still (the castle's gate guards, the ironwork on its doors):
            // painted like the knight runner, with a fine wash, bold ink and an outline drawn round rounded forms.
            Material WcFigure(string name, float wash = 6.5f, float inkWidth = 3f, float rimInk = 0.85f)
            {
                var m = Wc(name, 0f, Vector2.one, wash, paperBleed: 0.2f, inkWidth: inkWidth);
                m.SetFloat("_RimInk", rimInk);
                return m;
            }
            // ... and for sculpted animals that move (the castle's horses): the paint stays where it sat on the animal at rest.
            Material WcCreature(string name)
            {
                var m = WcFigure(name, 4.5f, 2.4f, 0.75f);
                m.SetFloat("_ObjectSpace", 2f);
                return m;
            }

            var pit = Lit("HolePit");
            pit.SetColor("_BaseColor", new Color(0.02f, 0.02f, 0.03f));
            pit.SetFloat("_Smoothness", 0f);

            // ---- Neon City materials shared by every universe ----
            Material Glow(string name, Color colour, float intensity)
            {
                var m = Lit(name);
                m.SetColor("_BaseColor", colour * 0.5f);
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                m.SetColor("_EmissionColor", colour * intensity);
                return m;
            }
            var street = Lit("NeonStreet");           // wet-look asphalt
            street.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.08f));
            street.SetFloat("_Smoothness", 0.82f);
            var curb = Lit("NeonCurb");
            curb.SetColor("_BaseColor", new Color(0.32f, 0.32f, 0.36f));
            curb.SetFloat("_Smoothness", 0.35f);
            var cityGrounds = Lit("NeonGrounds");
            cityGrounds.SetColor("_BaseColor", new Color(0.04f, 0.04f, 0.06f));
            cityGrounds.SetFloat("_Smoothness", 0.7f);
            var shopWindow = Glow("NeonShopWindow", new Color(1f, 0.82f, 0.55f), 1.25f);
            var shutter = Lit("NeonShutter");
            shutter.SetColor("_BaseColor", new Color(0.22f, 0.23f, 0.26f));
            shutter.SetFloat("_Smoothness", 0.55f);
            var beacon = Glow("NeonBeacon", new Color(1f, 0.1f, 0.08f), 3f);
            // Street centre-line paint: a little self-lit so it reads on the dark asphalt at night.
            var centreLine = Glow("NeonCentreLine", new Color(1f, 0.78f, 0.1f), 0.55f);
            centreLine.SetColor("_BaseColor", new Color(1f, 0.8f, 0.15f));
            centreLine.SetFloat("_Smoothness", 0.4f);

            var windowGrid = MakeWindowTexture();
            var tower = Lit("NeonTower");
            tower.SetTexture("_BaseMap", windowGrid);
            tower.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.6f));
            tower.SetFloat("_Smoothness", 0.4f);
            tower.EnableKeyword("_EMISSION");
            tower.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            tower.SetTexture("_EmissionMap", windowGrid);
            tower.SetColor("_EmissionColor", Color.white * 1.3f);
            _towerBlock = new MaterialPropertyBlock();

            // ---- Haunted House (claymation) materials shared by every dimension ----
            var hauntPost = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.75f, 0.62f, 0.58f), 0.28f);
            var hauntFrame = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.62f, 0.46f, 0.22f), 0.45f);
            var hauntCanvas = ClayKit.Clay(litShader, ClayKit.Portrait, ClayKit.ClayNormal, Color.white, 0.35f);
            var hauntIron = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.14f, 0.13f, 0.16f), 0.4f);
            var hauntWax = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.93f, 0.88f, 0.74f), 0.35f);
            _flame = Glow("HauntFlame", FlameColor, 3.2f);
            var hauntWeb = ClayKit.Cutout(litShader, ClayKit.Cobweb, new Color(0.86f, 0.85f, 0.92f));
            var hauntMud = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.24f, 0.19f, 0.24f), 0.15f, new Vector2(40f, 40f));
            var hauntBark = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.22f, 0.16f, 0.18f), 0.2f, new Vector2(1f, 2f));
            var hauntStone = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.50f, 0.48f, 0.58f), 0.2f);
            // The graveyard's pumpkins.
            var hauntPumpkin = Lit("HauntPumpkin");
            hauntPumpkin.SetColor("_BaseColor", new Color(0.93f, 0.44f, 0.09f));
            hauntPumpkin.SetFloat("_Smoothness", 0.35f);
            // The house's outside: weathered clapboard, near-black trim and shutters, dark old glass.
            var hauntSiding = ClayKit.Clay(litShader, MakeClapboardTexture(), ClayKit.ClayNormal, Color.white, 0.12f);
            var hauntShutter = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.26f, 0.24f, 0.26f), 0.2f);
            var hauntGlass = Lit("HauntWindowGlass");
            hauntGlass.SetColor("_BaseColor", new Color(0.05f, 0.06f, 0.09f));
            hauntGlass.SetFloat("_Smoothness", 0.92f);

            // ---- Wisp Woods materials shared by every dimension ----
            var woodsBark = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.42f, 0.42f, 0.46f), 0.2f, new Vector2(1f, 3f));
            var woodsStem = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.80f, 0.80f, 0.74f), 0.3f);
            var woodsCanopy = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, new Color(0.75f, 0.85f, 0.9f), 0.25f, new Vector2(2f, 2f));
            var woodsMoss = ClayKit.Clay(litShader, ClayKit.MossAlbedo, ClayKit.MossNormal, Color.white, 0.2f);
            var woodsGrounds = ClayKit.Clay(litShader, ClayKit.MossAlbedo, ClayKit.MossNormal, Color.white, 0.15f, new Vector2(60f, 60f));
            var woodsVine = Lit("WoodsVine");
            woodsVine.SetColor("_BaseColor", new Color(0.05f, 0.13f, 0.09f));

            // ---- Enchanted Forest materials shared by every dimension ----
            var fairyFloor = ClayKit.Clay(litShader, ClayKit.MossAlbedo, ClayKit.MossNormal, new Color(1.05f, 1.15f, 0.85f), 0.2f);
            var fairyGrounds = ClayKit.Clay(litShader, ClayKit.MossAlbedo, ClayKit.MossNormal, new Color(1.0f, 1.1f, 0.8f), 0.15f, new Vector2(60f, 60f));
            var fairyBark = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.62f, 0.44f, 0.34f), 0.2f, new Vector2(1f, 3f));
            // The deer that graze in the forest's glades (a warm coat, dark hooves and eyes), and the unicorn (white, faintly aglow).
            var fairyDeer = Lit("FairyDeer");
            fairyDeer.SetColor("_BaseColor", new Color(0.62f, 0.41f, 0.25f));
            var fairyDeerDark = Lit("FairyDeerDark");
            fairyDeerDark.SetColor("_BaseColor", new Color(0.2f, 0.14f, 0.1f));
            var fairyUnicorn = Glow("FairyUnicorn", new Color(1f, 0.98f, 0.95f), 0.45f);
            fairyUnicorn.SetColor("_BaseColor", new Color(0.97f, 0.96f, 0.94f));
            var fairySpot = Lit("FairySpot");
            fairySpot.SetColor("_BaseColor", new Color(0.98f, 0.96f, 0.92f));
            fairySpot.SetFloat("_Smoothness", 0.35f);
            var fairyStem = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.95f, 0.9f, 0.78f), 0.3f);
            var fairyCentre = Glow("FairyFlowerHeart", new Color(1f, 0.85f, 0.3f), 0.6f);
            fairyCentre.SetColor("_BaseColor", new Color(1f, 0.85f, 0.3f));
            var fairyLeaf = Lit("FairyLeaf");
            fairyLeaf.SetColor("_BaseColor", new Color(0.25f, 0.52f, 0.22f));
            fairyLeaf.SetFloat("_Smoothness", 0.35f);
            _firefly = Glow("FairyFirefly", FireflyColor, 2.6f);

            // ---- Wild West materials shared by every dimension ----
            var strata = MakeStrataTexture();
            var westSand = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.93f, 0.76f, 0.54f), 0.12f);
            var westGrounds = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.90f, 0.72f, 0.50f), 0.1f, new Vector2(70f, 70f));
            var westButte = ClayKit.Clay(litShader, strata, ClayKit.ClayNormal, new Color(0.95f, 0.85f, 0.8f), 0.1f, new Vector2(3f, 2f));
            var ribs = MakeCactusTexture();
            var westCactus = ClayKit.Clay(litShader, ribs, ClayKit.ClayNormal, Color.white, 0.3f, new Vector2(3f, 2f));
            var westPad = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.42f, 0.62f, 0.32f), 0.35f);
            var westHeart = Glow("WestFlowerHeart", new Color(1f, 0.85f, 0.3f), 0.4f);
            westHeart.SetColor("_BaseColor", new Color(1f, 0.85f, 0.3f));
            var westTumble = ClayKit.Cutout(litShader, MakeTangleTexture(), new Color(0.72f, 0.58f, 0.40f));
            var westStone = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.78f, 0.48f, 0.34f), 0.15f);
            // The ranch: weathered timber, the mustangs' coats, bleached bone and wagon canvas, and the windmill's ironwork.
            var westWood = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.6f, 0.44f, 0.32f), 0.2f, new Vector2(1f, 3f));
            var westHorse = Lit("WestHorse");
            westHorse.SetColor("_BaseColor", new Color(0.5f, 0.29f, 0.16f));
            var westHorsePale = Lit("WestHorsePale");
            westHorsePale.SetColor("_BaseColor", new Color(0.85f, 0.68f, 0.42f));
            var westHorseDark = Lit("WestHorseDark");
            westHorseDark.SetColor("_BaseColor", new Color(0.15f, 0.1f, 0.08f));
            var westBone = Lit("WestBone");
            westBone.SetColor("_BaseColor", new Color(0.94f, 0.9f, 0.8f));
            var westIron = Lit("WestIron");
            westIron.SetColor("_BaseColor", new Color(0.46f, 0.48f, 0.5f));
            westIron.SetFloat("_Metallic", 0.6f);
            westIron.SetFloat("_Smoothness", 0.4f);

            // ---- Space Station materials shared by every dimension ----
            var hull = MakePanelTexture();
            var spaceFloor = Lit("SpaceFloor");
            spaceFloor.SetTexture("_BaseMap", MakeGratingTexture());
            spaceFloor.SetColor("_BaseColor", Color.white);
            spaceFloor.SetFloat("_Smoothness", 0.55f);
            spaceFloor.SetFloat("_Metallic", 0.6f);
            var spaceDeck = Lit("SpaceDeck");
            spaceDeck.SetTexture("_BaseMap", hull);
            spaceDeck.SetColor("_BaseColor", new Color(0.55f, 0.58f, 0.64f));
            spaceDeck.SetFloat("_Smoothness", 0.5f);
            var spaceTrim = Lit("SpaceTrim");
            spaceTrim.SetColor("_BaseColor", new Color(0.22f, 0.24f, 0.28f));
            spaceTrim.SetFloat("_Smoothness", 0.6f);
            spaceTrim.SetFloat("_Metallic", 0.5f);
            // The station's outside: armoured hull plates (the panel texture, gunmetal), yellow-and-black
            // hazard bands, and warm-lit portholes.
            var spaceArmor = Lit("SpaceArmor");
            spaceArmor.SetTexture("_BaseMap", hull);
            spaceArmor.SetColor("_BaseColor", new Color(0.5f, 0.53f, 0.58f));
            spaceArmor.SetFloat("_Smoothness", 0.45f);
            spaceArmor.SetFloat("_Metallic", 0.55f);
            var spaceHazard = Lit("SpaceHazard");
            spaceHazard.SetTexture("_BaseMap", MakeCautionTapeTexture());
            spaceHazard.SetColor("_BaseColor", new Color(1f, 0.8f, 0.12f));
            spaceHazard.SetFloat("_Smoothness", 0.4f);
            var spaceWindow = Glow("SpaceWindow", new Color(1f, 0.86f, 0.62f), 1.5f);
            spaceWindow.SetColor("_BaseColor", new Color(1f, 0.9f, 0.7f));
            spaceWindow.SetFloat("_Smoothness", 0.9f);
            var spacePipe = Lit("SpacePipe");
            spacePipe.SetColor("_BaseColor", new Color(0.70f, 0.72f, 0.76f));
            spacePipe.SetFloat("_Smoothness", 0.8f);
            spacePipe.SetFloat("_Metallic", 0.9f);
            var stars = Lit("SpaceStars");
            stars.SetColor("_BaseColor", Color.black);
            stars.SetFloat("_Smoothness", 0f);
            stars.EnableKeyword("_EMISSION");
            stars.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            stars.SetTexture("_EmissionMap", MakeStarTexture());
            stars.SetColor("_EmissionColor", Color.white * 1.6f);
            stars.SetFloat("_Cull", 1f); // seen from inside the sphere
            var solar = Lit("SpaceSolar");
            solar.SetTexture("_BaseMap", MakeSolarTexture());
            solar.SetColor("_BaseColor", Color.white);
            solar.SetFloat("_Smoothness", 0.85f);
            solar.SetFloat("_Metallic", 0.4f);
            // Spacewalkers (white suits, gold visors) and the asteroids.
            var spaceSuit = Lit("SpaceSuit");
            spaceSuit.SetColor("_BaseColor", new Color(0.93f, 0.94f, 0.96f));
            spaceSuit.SetFloat("_Smoothness", 0.35f);
            var spaceVisor = Lit("SpaceVisor");
            spaceVisor.SetColor("_BaseColor", new Color(1f, 0.72f, 0.26f));
            spaceVisor.SetFloat("_Metallic", 0.9f);
            spaceVisor.SetFloat("_Smoothness", 0.85f);
            var spaceRock = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.47f, 0.43f, 0.41f), 0.2f);
            var spaceModule = Lit("SpaceModule");
            spaceModule.SetTexture("_BaseMap", windowGrid);
            spaceModule.SetColor("_BaseColor", new Color(0.85f, 0.87f, 0.9f));
            spaceModule.EnableKeyword("_EMISSION");
            spaceModule.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            spaceModule.SetTexture("_EmissionMap", windowGrid);
            spaceModule.SetColor("_EmissionColor", Color.white * 0.9f);
            var planetTex = MakePlanetTexture();
            var screenTex = MakeScreenTexture();

            // ---- Vampiric materials shared by every dimension ----
            var vampWall = Lit("VampStone");
            vampWall.SetTexture("_BaseMap", MakeStoneBlockTexture());
            vampWall.SetColor("_BaseColor", new Color(0.62f, 0.6f, 0.66f));
            vampWall.SetFloat("_Smoothness", 0.2f);
            var vampOuter = Lit("VampOuterStone");
            vampOuter.SetTexture("_BaseMap", MakeCastleOuterTexture());
            vampOuter.SetColor("_BaseColor", new Color(0.78f, 0.78f, 0.8f));
            vampOuter.SetFloat("_Smoothness", 0.1f);
            var vampFloor = ClayKit.Clay(litShader, ClayKit.FloorAlbedo, ClayKit.FloorNormal, new Color(0.45f, 0.36f, 0.34f), 0.45f);
            var vampWood = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.42f, 0.26f, 0.2f), 0.4f, new Vector2(2f, 1f));
            var vampVelvet = Lit("VampVelvet");
            vampVelvet.SetColor("_BaseColor", new Color(0.42f, 0.02f, 0.06f));
            vampVelvet.SetFloat("_Smoothness", 0.25f);
            var vampIron = Lit("VampIron");
            vampIron.SetColor("_BaseColor", new Color(0.12f, 0.11f, 0.12f));
            vampIron.SetFloat("_Smoothness", 0.5f);
            vampIron.SetFloat("_Metallic", 0.8f);
            var vampGilt = Lit("VampGilt");
            vampGilt.SetColor("_BaseColor", new Color(0.78f, 0.58f, 0.22f));
            vampGilt.SetFloat("_Smoothness", 0.7f);
            vampGilt.SetFloat("_Metallic", 0.9f);
            var vampCanvas = Lit("VampCanvas");
            vampCanvas.SetTexture("_BaseMap", ClayKit.Portrait);
            vampCanvas.SetColor("_BaseColor", new Color(0.8f, 0.72f, 0.72f));
            var vampWax = Lit("VampWax");
            vampWax.SetColor("_BaseColor", new Color(0.92f, 0.88f, 0.78f));
            // The full moon: its own shader, which ignores the night's haze (an ordinary lit moon is swallowed by it), and a soft halo round it.
            var moonShader = Shader.Find("Lenticular/Moon");
            var vampMoon = moonShader != null ? new Material(moonShader) { name = "VampMoon" } : Glow("VampMoon", new Color(1f, 0.96f, 0.86f), 1.8f);
            vampMoon.SetColor("_Color", new Color(1.25f, 1.16f, 0.98f));
            vampMoon.SetFloat("_Power", 0.45f);
            vampMoon.SetFloat("_Seas", 0.32f);
            var vampMoonHalo = moonShader != null ? new Material(moonShader) { name = "VampMoonHalo" } : Glow("VampMoonHalo", new Color(1f, 0.96f, 0.86f), 0.2f);
            vampMoonHalo.SetColor("_Color", new Color(0.5f, 0.43f, 0.37f));
            vampMoonHalo.SetFloat("_Power", 9f);   // (a glow gathered close round the disc, gone well before the sphere's edge)
            vampMoonHalo.SetFloat("_Seas", 0f);
            // Beyond the castle's wall: the moor, the dark pines, and snow on the peaks.
            var vampMoor = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.2f, 0.23f, 0.21f), 0.1f, new Vector2(40f, 40f));
            var vampPine = Lit("VampPine");
            vampPine.SetColor("_BaseColor", new Color(0.07f, 0.11f, 0.1f));
            var vampSnow = Lit("VampSnow");
            vampSnow.SetColor("_BaseColor", new Color(0.5f, 0.53f, 0.66f));
            var vampMountain = Lit("VampMountain");
            vampMountain.SetColor("_BaseColor", new Color(0.1f, 0.09f, 0.14f));
            // The rock of the keep's crag: dark like the peaks, but mottled, so its faces show by moonlight.
            var vampCrag = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.2f, 0.19f, 0.26f), 0.12f);
            var vampBat = Lit("VampBat");
            vampBat.SetColor("_BaseColor", new Color(0.03f, 0.02f, 0.03f));
            // The bats' wing skin (a dark wine, lighter than their fur, so the wings show against the night) and their red eyes.
            var vampBatWing = Lit("VampBatWing");
            vampBatWing.SetColor("_BaseColor", new Color(0.17f, 0.07f, 0.09f));
            vampBatWing.SetFloat("_Smoothness", 0.35f);
            var vampBatEye = Glow("VampBatEye", new Color(1f, 0.16f, 0.1f), 2.2f);
            var rugTex = MakeRugTexture();

            // ---- Raceway materials shared by every dimension ----
            var raceFence = ClayKit.Cutout(litShader, MakeChainLinkTexture(), new Color(0.72f, 0.74f, 0.78f));
            raceFence.SetTextureScale("_BaseMap", new Vector2(cellSize / 0.3f, 2.4f / 0.3f));
            var raceAsphalt = Lit("RaceAsphalt");
            raceAsphalt.SetTexture("_BaseMap", MakeAsphaltTexture());
            raceAsphalt.SetColor("_BaseColor", Color.white);
            raceAsphalt.SetFloat("_Smoothness", 0.25f);
            var raceGrass = Lit("RaceGrass");
            raceGrass.SetTexture("_BaseMap", MakeGrassStripesTexture());
            raceGrass.SetTextureScale("_BaseMap", new Vector2(24f, 24f));
            raceGrass.SetColor("_BaseColor", Color.white);
            var raceKerb = Lit("RaceKerb");
            raceKerb.SetTexture("_BaseMap", MakeKerbTexture());
            raceKerb.SetTextureScale("_BaseMap", new Vector2(cellSize / 1.0f, 1f));
            raceKerb.SetColor("_BaseColor", Color.white);
            var racePost = Lit("RacePost");
            racePost.SetColor("_BaseColor", new Color(0.55f, 0.57f, 0.6f));
            racePost.SetFloat("_Smoothness", 0.6f);
            racePost.SetFloat("_Metallic", 0.7f);
            var raceStand = Lit("RaceStand");
            raceStand.SetColor("_BaseColor", new Color(0.62f, 0.62f, 0.64f));
            // The fans in the grandstands (see MazeGeometry.AddRaceCrowd): the crowd shader moves each one on their own.
            var raceCrowd = MazeGeometry.CrowdMaterial("RaceCrowd", MazeGeometry.ModernCrowdSwatches(), false, litShader);
            var raceRoof = Lit("RaceRoof");
            raceRoof.SetColor("_BaseColor", new Color(0.85f, 0.86f, 0.9f));
            var raceLight = Glow("RaceLight", new Color(1f, 1f, 0.95f), 0.25f);
            raceLight.SetColor("_BaseColor", new Color(0.97f, 0.97f, 0.97f));
            // Race day round the circuit: paints for cars, tents, flags and hoardings; tyres, gravel traps, glass, the hills beyond.
            Material RacePaint(string name, Color colour, float smooth = 0.5f)
            {
                var m = Lit(name);
                m.SetColor("_BaseColor", colour);
                m.SetFloat("_Smoothness", smooth);
                return m;
            }
            var raceRed = RacePaint("RaceRed", new Color(0.86f, 0.1f, 0.1f));
            var raceBlue = RacePaint("RaceBlue", new Color(0.12f, 0.32f, 0.82f));
            var raceYellow = RacePaint("RaceYellow", new Color(1f, 0.8f, 0.1f));
            var raceOrange = RacePaint("RaceOrange", new Color(1f, 0.45f, 0.08f));
            var raceTyre = RacePaint("RaceTyre", new Color(0.05f, 0.05f, 0.055f), 0.25f);
            var raceGlass = RacePaint("RaceGlass", new Color(0.08f, 0.12f, 0.2f), 0.9f);
            var raceHill = RacePaint("RaceHill", new Color(0.3f, 0.62f, 0.24f), 0.1f);
            var raceTent = RacePaint("RaceTent", new Color(0.95f, 0.95f, 0.93f), 0.2f);
            var raceGravel = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.84f, 0.78f, 0.64f), 0.1f, new Vector2(3f, 3f));
            // ---- Prison Break materials shared by every dimension ----
            var prisonWall = Lit("PrisonCinderBlock");
            prisonWall.SetTexture("_BaseMap", MakeCinderBlockTexture());
            prisonWall.SetColor("_BaseColor", new Color(0.86f, 0.85f, 0.8f));
            prisonWall.SetFloat("_Smoothness", 0.25f);
            var prisonOuter = Lit("PrisonOuterPanels");
            prisonOuter.SetTexture("_BaseMap", MakeConcretePanelTexture());
            prisonOuter.SetColor("_BaseColor", Color.white);
            prisonOuter.SetFloat("_Smoothness", 0.12f);
            var prisonPaint = Lit("PrisonPaintBand");
            prisonPaint.SetColor("_BaseColor", new Color(0.24f, 0.27f, 0.29f));
            prisonPaint.SetFloat("_Smoothness", 0.35f);
            var prisonFloor = Lit("PrisonSteelPlate");
            prisonFloor.SetTexture("_BaseMap", MakeDiamondPlateTexture());
            prisonFloor.SetColor("_BaseColor", new Color(0.9f, 0.88f, 0.84f)); // (warm a touch: the night light is cold, steel should still read grey)
            prisonFloor.SetFloat("_Smoothness", 0.55f);
            prisonFloor.SetFloat("_Metallic", 0.75f);
            var prisonSteel = Lit("PrisonSteel");
            prisonSteel.SetColor("_BaseColor", new Color(0.62f, 0.64f, 0.67f));
            prisonSteel.SetFloat("_Smoothness", 0.6f);
            prisonSteel.SetFloat("_Metallic", 0.8f);
            var prisonMattress = Lit("PrisonMattress");
            prisonMattress.SetColor("_BaseColor", new Color(0.55f, 0.6f, 0.66f));
            var prisonDark = Lit("PrisonDark");
            prisonDark.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.04f));
            prisonDark.SetFloat("_Smoothness", 0f);
            var prisonLamp = Glow("PrisonLamp", new Color(0.86f, 0.95f, 1f), 2.4f);
            prisonLamp.SetColor("_BaseColor", new Color(0.9f, 0.96f, 1f));
            var prisonConcrete = Lit("PrisonConcrete");
            prisonConcrete.SetColor("_BaseColor", new Color(0.56f, 0.56f, 0.55f));
            prisonConcrete.SetFloat("_Smoothness", 0.15f);
            var prisonYard = Lit("PrisonYard");
            prisonYard.SetTexture("_BaseMap", MakeYardTexture());
            prisonYard.SetTextureScale("_BaseMap", new Vector2(40f, 40f));
            prisonYard.SetColor("_BaseColor", new Color(0.5f, 0.5f, 0.5f));
            prisonYard.SetFloat("_Smoothness", 0.2f);
            var prisonWire = Lit("PrisonRazorWire");
            prisonWire.SetColor("_BaseColor", new Color(0.7f, 0.72f, 0.76f));
            prisonWire.SetFloat("_Smoothness", 0.75f);
            prisonWire.SetFloat("_Metallic", 0.9f);
            prisonWire.SetFloat("_Cull", 0f);
            var prisonGlass = Glow("PrisonWindowGlow", new Color(0.35f, 0.45f, 0.55f), 0.35f);
            prisonGlass.SetColor("_BaseColor", new Color(0.06f, 0.08f, 0.1f));
            Material prisonBeam = null;
            if (auraShader == null) auraShader = Shader.Find("Lenticular/WispAura");
            if (auraShader != null)
            {
                prisonBeam = new Material(auraShader) { name = "PrisonSearchlight" };
                prisonBeam.SetColor("_Color", new Color(1f, 0.95f, 0.8f));
                prisonBeam.SetFloat("_Intensity", 0.26f);
                prisonBeam.SetFloat("_Falloff", 1.6f);
            }

            // ---- Hydro Race materials shared by every dimension ----
            var waterTex = MakeWaterTexture();
            _hydroWater = Lit("HydroWater");
            _hydroWater.SetTexture("_BaseMap", waterTex);
            _hydroWater.SetColor("_BaseColor", Color.white);
            _hydroWater.SetFloat("_Smoothness", 0.9f);
            // Prison Break: the night sea round the island (the same ripples, dark; it drifts too: see RippleWater), and the island's rock.
            _prisonSea = Lit("PrisonSea");
            _prisonSea.SetTexture("_BaseMap", waterTex);
            _prisonSea.SetColor("_BaseColor", new Color(0.07f, 0.12f, 0.2f));
            _prisonSea.SetFloat("_Smoothness", 0.4f);   // (dull enough that it doesn't mirror a bright sky all the way to the horizon)
            var prisonRock = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.32f, 0.33f, 0.36f), 0.15f);
            var hydroWhite = Lit("HydroWhite");
            hydroWhite.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.95f));
            hydroWhite.SetFloat("_Smoothness", 0.6f);
            var hydroRope = Lit("HydroRope");
            hydroRope.SetColor("_BaseColor", new Color(0.18f, 0.2f, 0.24f));
            hydroRope.SetFloat("_Smoothness", 0.3f);
            var hydroWood = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.78f, 0.62f, 0.46f), 0.25f, new Vector2(3f, 1f));
            var hydroRubber = Lit("HydroRubber");
            hydroRubber.SetColor("_BaseColor", new Color(0.06f, 0.06f, 0.06f));
            hydroRubber.SetFloat("_Smoothness", 0.25f);
            var hydroSand = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.96f, 0.86f, 0.62f), 0.15f);
            var hydroGrass = ClayKit.Clay(litShader, ClayKit.MossAlbedo, ClayKit.MossNormal, new Color(0.9f, 1.1f, 0.8f), 0.15f, new Vector2(4f, 4f));
            var hydroPalm = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.7f, 0.56f, 0.4f), 0.15f, new Vector2(1f, 2f));
            var hydroLeaf = Lit("HydroPalmLeaf");
            hydroLeaf.SetColor("_BaseColor", new Color(0.22f, 0.55f, 0.2f));
            hydroLeaf.SetFloat("_Smoothness", 0.4f);
            var hydroHull = Lit("HydroYachtHull");
            hydroHull.SetColor("_BaseColor", new Color(0.97f, 0.97f, 0.98f));
            hydroHull.SetFloat("_Smoothness", 0.75f);
            var hydroGlass = Lit("HydroGlass");
            hydroGlass.SetColor("_BaseColor", new Color(0.08f, 0.12f, 0.18f));
            hydroGlass.SetFloat("_Smoothness", 0.95f);
            var hydroRed = Lit("HydroRed");
            hydroRed.SetColor("_BaseColor", new Color(0.82f, 0.12f, 0.1f));
            hydroRed.SetFloat("_Smoothness", 0.5f);
            var hydroLamp = Glow("HydroLamp", new Color(1f, 0.95f, 0.75f), 1.6f);
            var hydroFoam = Lit("HydroFoam");
            hydroFoam.SetColor("_BaseColor", new Color(0.92f, 0.96f, 1f));
            hydroFoam.SetFloat("_Smoothness", 0.3f);
            // The far shore: terracotta roofs in the harbour town, and the cliffs.
            var hydroRoof = RacePaint("HydroRoof", new Color(0.8f, 0.42f, 0.28f), 0.2f);
            var hydroCliff = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.72f, 0.66f, 0.56f), 0.12f);

            // ---- Colosseum materials shared by every dimension ----
            var arenaWall = Lit("ArenaTravertine");
            arenaWall.SetTexture("_BaseMap", MakeAshlarTexture());
            arenaWall.SetColor("_BaseColor", Color.white);
            arenaWall.SetFloat("_Smoothness", 0.2f);
            var arenaSand = Lit("ArenaSand");
            arenaSand.SetTexture("_BaseMap", MakeArenaSandTexture());
            arenaSand.SetColor("_BaseColor", Color.white);
            arenaSand.SetFloat("_Smoothness", 0.08f);
            var arenaMarble = Lit("ArenaMarble");
            arenaMarble.SetColor("_BaseColor", new Color(0.93f, 0.91f, 0.86f));
            arenaMarble.SetFloat("_Smoothness", 0.45f);
            var arenaSeat = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.9f, 0.82f, 0.68f), 0.15f);
            var arenaStone = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.66f, 0.6f, 0.52f), 0.12f);
            var arenaBronze = Lit("ArenaBronze");
            arenaBronze.SetColor("_BaseColor", new Color(0.8f, 0.58f, 0.27f));
            arenaBronze.SetFloat("_Smoothness", 0.62f);
            arenaBronze.SetFloat("_Metallic", 0.85f);
            var arenaIron = Lit("ArenaIron");
            arenaIron.SetColor("_BaseColor", new Color(0.62f, 0.64f, 0.68f));
            arenaIron.SetFloat("_Smoothness", 0.7f);
            arenaIron.SetFloat("_Metallic", 0.85f);
            var arenaWood = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.66f, 0.5f, 0.36f), 0.2f, new Vector2(1f, 3f));
            var arenaClay = Lit("ArenaTerracotta");
            arenaClay.SetColor("_BaseColor", new Color(0.74f, 0.4f, 0.24f));
            arenaClay.SetFloat("_Smoothness", 0.2f);
            var arenaDark = Lit("ArenaDark");
            arenaDark.SetColor("_BaseColor", new Color(0.05f, 0.04f, 0.04f));
            arenaDark.SetFloat("_Smoothness", 0f);
            var arenaCanvas = Lit("ArenaCanvas");
            arenaCanvas.SetColor("_BaseColor", new Color(0.94f, 0.9f, 0.8f));
            arenaCanvas.SetFloat("_Smoothness", 0.1f);
            // Fire: soft, flickering flames (an outer flame and a hot core) from the flame shader.
            var flameShader = Shader.Find("Lenticular/Flame");
            Material arenaFire, arenaFireCore;
            if (flameShader != null)
            {
                arenaFire = new Material(flameShader) { name = "ArenaFlame" };
                arenaFire.SetColor("_BaseColor", new Color(1f, 0.55f, 0.12f));
                arenaFire.SetColor("_TipColor", new Color(0.85f, 0.12f, 0.02f));
                arenaFire.SetFloat("_Intensity", 1.6f);
                arenaFire.SetFloat("_Falloff", 1.2f);
                arenaFire.SetFloat("_Sway", 0.06f);
                arenaFireCore = new Material(flameShader) { name = "ArenaFlameCore" };
                arenaFireCore.SetColor("_BaseColor", new Color(1f, 0.95f, 0.7f));
                arenaFireCore.SetColor("_TipColor", new Color(1f, 0.6f, 0.12f));
                arenaFireCore.SetFloat("_Intensity", 1.4f);
                arenaFireCore.SetFloat("_Falloff", 1.6f);
                arenaFireCore.SetFloat("_Sway", 0.035f);
                arenaFireCore.SetFloat("_Speed", 1.3f);
            }
            else
            {
                arenaFire = Glow("ArenaFire", new Color(1f, 0.36f, 0.05f), 1.7f);
                arenaFireCore = Glow("ArenaFireCore", new Color(1f, 0.8f, 0.4f), 1.7f);
            }
            var arenaCrowd = MazeGeometry.CrowdMaterial("ArenaCrowd", MazeGeometry.CrowdSwatches(), false, litShader); // (each fan moves on their own: the crowd shader)

            // ---- Construction Site materials shared by every dimension ----
            var siteDirt = Lit("SiteDirt");
            siteDirt.SetTexture("_BaseMap", MakeSiteDirtTexture());
            siteDirt.SetColor("_BaseColor", Color.white);
            siteDirt.SetFloat("_Smoothness", 0.08f);
            var siteGravel = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.6f, 0.58f, 0.55f), 0.1f, new Vector2(3f, 3f));
            var siteConcrete = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.74f, 0.73f, 0.7f), 0.12f);
            var siteFence = ClayKit.Cutout(litShader, MakeChainLinkTexture(), new Color(0.78f, 0.8f, 0.82f));
            siteFence.SetTextureScale("_BaseMap", new Vector2(2.6f / 0.3f, 2f / 0.3f));
            var siteSteel = Lit("SiteSteel");
            siteSteel.SetColor("_BaseColor", new Color(0.62f, 0.64f, 0.66f));
            siteSteel.SetFloat("_Smoothness", 0.6f);
            siteSteel.SetFloat("_Metallic", 0.75f);
            var siteRust = Lit("SiteRust");
            siteRust.SetColor("_BaseColor", new Color(0.42f, 0.24f, 0.14f));
            siteRust.SetFloat("_Smoothness", 0.25f);
            siteRust.SetFloat("_Metallic", 0.4f);
            var siteWood = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.86f, 0.72f, 0.52f), 0.15f, new Vector2(1f, 2f));
            var siteWhite = Lit("SiteWhite");
            siteWhite.SetColor("_BaseColor", new Color(0.95f, 0.95f, 0.94f));
            siteWhite.SetFloat("_Smoothness", 0.55f);
            var siteRubber = Lit("SiteRubber");
            siteRubber.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.07f));
            siteRubber.SetFloat("_Smoothness", 0.2f);
            var siteSign = Lit("SiteSign");
            siteSign.SetTexture("_BaseMap", MakeSiteSignTexture());
            siteSign.SetColor("_BaseColor", Color.white);
            siteSign.SetFloat("_Smoothness", 0.4f);
            var siteLamp = Glow("SiteLamp", new Color(1f, 0.72f, 0.2f), 2.2f);
            var sitePipe = Lit("SitePipe");
            sitePipe.SetColor("_BaseColor", new Color(0.86f, 0.86f, 0.84f));
            sitePipe.SetFloat("_Smoothness", 0.45f);
            var siteGlass = Lit("SiteGlass");
            siteGlass.SetColor("_BaseColor", new Color(0.1f, 0.16f, 0.22f));
            siteGlass.SetFloat("_Smoothness", 0.95f);
            // The city round the site: three kinds of building front (rows of windows by day).
            var facadeTex = MakeFacadeTexture();
            Material Facade(string name, Color colour)
            {
                var m = Lit(name);
                m.SetTexture("_BaseMap", facadeTex);
                m.SetColor("_BaseColor", colour);
                m.SetFloat("_Smoothness", 0.35f);
                return m;
            }
            var siteFacadeA = Facade("SiteFacadeStone", new Color(0.86f, 0.82f, 0.74f));
            var siteFacadeB = Facade("SiteFacadeBrick", new Color(0.78f, 0.56f, 0.46f));
            var siteFacadeC = Facade("SiteFacadeGlass", new Color(0.62f, 0.76f, 0.88f));
            var tapeTex = MakeCautionTapeTexture();

            // ---- Battlefield materials shared by every dimension ----
            var mudTex = MakeMudTexture();
            var battleMud = Lit("BattleMud");
            battleMud.SetTexture("_BaseMap", mudTex);
            battleMud.SetColor("_BaseColor", Color.white);
            battleMud.SetFloat("_Smoothness", 0.42f); // wet
            var battleGrounds = Lit("BattleGrounds");
            battleGrounds.SetTexture("_BaseMap", mudTex);
            battleGrounds.SetTextureScale("_BaseMap", new Vector2(70f, 70f));
            battleGrounds.SetColor("_BaseColor", new Color(0.92f, 0.9f, 0.88f));
            battleGrounds.SetFloat("_Smoothness", 0.35f);
            var battleSandbag = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.72f, 0.64f, 0.46f), 0.12f);
            var battleConcrete = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.66f, 0.65f, 0.62f), 0.12f);
            var battleSheet = Lit("BattleRustSheet");
            battleSheet.SetTexture("_BaseMap", MakeCorrugatedTexture());
            battleSheet.SetTextureScale("_BaseMap", new Vector2(1f, 1f));
            battleSheet.SetColor("_BaseColor", Color.white);
            battleSheet.SetFloat("_Smoothness", 0.3f);
            battleSheet.SetFloat("_Metallic", 0.4f);
            var battleWood = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.62f, 0.5f, 0.4f), 0.15f, new Vector2(1f, 3f));
            var battleSteel = Lit("BattleSteel");
            battleSteel.SetColor("_BaseColor", new Color(0.24f, 0.22f, 0.2f));
            battleSteel.SetFloat("_Smoothness", 0.35f);
            battleSteel.SetFloat("_Metallic", 0.7f);
            var battleWire = Lit("BattleWire");
            battleWire.SetColor("_BaseColor", new Color(0.55f, 0.55f, 0.56f));
            battleWire.SetFloat("_Smoothness", 0.6f);
            battleWire.SetFloat("_Metallic", 0.9f);
            battleWire.SetFloat("_Cull", 0f); // (thin wire and blades: show both sides)
            var battleWater = Lit("BattlePuddle");
            battleWater.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.13f));
            battleWater.SetFloat("_Smoothness", 0.95f);
            var battleRubber = Lit("BattleRubber");
            battleRubber.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.07f));
            battleRubber.SetFloat("_Smoothness", 0.25f);
            var battleDrum = Lit("BattleDrum");
            battleDrum.SetColor("_BaseColor", new Color(0.3f, 0.34f, 0.2f));
            battleDrum.SetFloat("_Smoothness", 0.4f);
            battleDrum.SetFloat("_Metallic", 0.5f);
            var battleCrate = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.5f, 0.55f, 0.36f), 0.15f);
            var battleWreck = Lit("BattleWreck");
            battleWreck.SetColor("_BaseColor", new Color(0.16f, 0.15f, 0.13f));
            battleWreck.SetFloat("_Smoothness", 0.15f);
            var battleSmoke = Lit("BattleSmoke");
            battleSmoke.SetColor("_BaseColor", new Color(0.33f, 0.32f, 0.31f));
            battleSmoke.SetFloat("_Smoothness", 0f);
            var battleBark = ClayKit.Clay(litShader, ClayKit.WoodAlbedo, ClayKit.WoodNormal, new Color(0.18f, 0.16f, 0.15f), 0.1f, new Vector2(1f, 3f));
            // The front line: olive drab on the vehicles and guns, canvas, the ruins' brick, and the flash of the guns.
            var battleOlive = RacePaint("BattleOlive", new Color(0.33f, 0.36f, 0.24f), 0.25f);
            var battleCanvas = RacePaint("BattleCanvas", new Color(0.6f, 0.58f, 0.46f), 0.1f);
            var battleBrick = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.56f, 0.33f, 0.26f), 0.1f);
            var battleFlash = Glow("BattleFlash", new Color(1f, 0.62f, 0.2f), 2.6f);

            // ---- Other Worldly materials shared by every dimension ----
            var alienSoil = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.56f, 0.52f, 0.68f), 0.3f);
            var alienGrounds = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.30f, 0.28f, 0.40f), 0.2f, new Vector2(60f, 60f));
            var alienSpire = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, new Color(0.36f, 0.30f, 0.46f), 0.2f, new Vector2(2f, 4f));
            var alienPlanet = Lit("AlienPlanet");
            alienPlanet.SetTexture("_BaseMap", planetTex);
            alienPlanet.SetColor("_BaseColor", new Color(0.95f, 0.75f, 0.9f));
            alienPlanet.EnableKeyword("_EMISSION");
            alienPlanet.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            alienPlanet.SetTexture("_EmissionMap", planetTex);
            alienPlanet.SetColor("_EmissionColor", new Color(0.55f, 0.4f, 0.6f)); // lit by its own star, whatever our sun does
            var alienRing = Glow("AlienRing", new Color(0.85f, 0.8f, 0.95f), 0.5f);
            alienRing.SetColor("_BaseColor", new Color(0.8f, 0.76f, 0.9f));
            var alienMoon = Glow("AlienMoon", new Color(0.8f, 1f, 0.95f), 0.9f);
            alienMoon.SetColor("_BaseColor", new Color(0.85f, 0.95f, 0.92f));

            var vampGrounds = Lit("VampCourtyard"); // the courtyard outside: the castle stone as flagstones
            vampGrounds.SetTexture("_BaseMap", vampWall.GetTexture("_BaseMap"));
            vampGrounds.SetTextureScale("_BaseMap", new Vector2(90f, 90f));
            vampGrounds.SetColor("_BaseColor", new Color(0.45f, 0.42f, 0.48f));
            vampGrounds.SetFloat("_Smoothness", 0.25f);

            CreatePitchMaterials(); // (The Pitch: cel-shaded, see MazeWorldPitch.cs)
            CreateLabyrinthMaterials(); // (The Labyrinth: see MazeWorldLabyrinth.cs)
            CreateGreatWallMaterials(); // (Great Wall: see MazeWorldGreatWall.cs)
            CreateMuertosMaterials();   // (Día de los Muertos: see MazeWorldMuertos.cs)

            _skins = new MazeGeometry.Skin[universes.universes.Length];
            for (int i = 0; i < _skins.Length; i++)
            {
                _skins[i] = new MazeGeometry.Skin
                {
                    wall = Lit($"U{i}_Wall"),
                    floor = Lit($"U{i}_Floor"),
                    plainGrounds = Lit($"U{i}_Grounds"),
                    castleStone = Wc($"U{i}_CastleStone", 1f, new Vector2(0.9f, 0.45f), 0.35f),
                    castleTower = Wc($"U{i}_CastleTower", 1f, new Vector2(0.7f, 0.4f), 0.4f),
                    castleFloor = Wc($"U{i}_CastleFloor", 2f, new Vector2(1.3f, 0.95f), 0.25f, paperBleed: 0.08f),
                    castleGrounds = Wc($"U{i}_CastleGrounds", 0f, Vector2.one, 0.07f, paperBleed: 0.15f, inkWidth: 0f),
                    banner1 = Wc($"U{i}_Banner1", 0f, Vector2.one, 1.2f),
                    banner2 = Wc($"U{i}_Banner2", 0f, Vector2.one, 1.2f),
                    castleThatch = Wc($"U{i}_CastleThatch", 0f, Vector2.one, 0.9f, paperBleed: 0.2f),
                    castlePlaster = Wc($"U{i}_CastlePlaster", 0f, Vector2.one, 0.6f, paperBleed: 0.2f),
                    castleTimber = Wc($"U{i}_CastleTimber", 0f, Vector2.one, 1.4f, paperBleed: 0.1f, inkWidth: 1.2f),
                    castleRoad = Wc($"U{i}_CastleRoad", 0f, Vector2.one, 0.25f, paperBleed: 0.15f, inkWidth: 0f),
                    castleWheat = Wc($"U{i}_CastleWheat", 0f, Vector2.one, 0.7f, paperBleed: 0.15f, inkWidth: 1f),
                    castleCrop = Wc($"U{i}_CastleCrop", 0f, Vector2.one, 0.7f, paperBleed: 0.15f, inkWidth: 1f),
                    castleSoil = Wc($"U{i}_CastleSoil", 0f, Vector2.one, 0.4f, paperBleed: 0.15f, inkWidth: 0f),
                    // (No ink outlines on the round things: the ink follows texture seams, a line down each tree crown.)
                    castleLeaf = Wc($"U{i}_CastleLeaf", 0f, Vector2.one, 0.8f, paperBleed: 0.25f, inkWidth: 0f),
                    // (The horses move: painted like the runners, the wash fixed to the animal so it doesn't swim as it walks.)
                    castleHorse = WcCreature($"U{i}_CastleHorse"),
                    castleHorseGrey = WcCreature($"U{i}_CastleHorseGrey"),
                    castleHorseDark = WcCreature($"U{i}_CastleHorseDark"),
                    // The castle gates. The guards are painted like the knight runner (a fine wash, bold ink on every plate
                    // edge, a drawn outline round the rounded forms); the door's oak, iron and stone like the rest of the castle.
                    castleGold = WcFigure($"U{i}_CastleGold"),
                    castleGoldDark = WcFigure($"U{i}_CastleGoldDark"),
                    castleGuardCloth = WcFigure($"U{i}_CastleGuardCloth"),
                    castleGuardPlume = WcFigure($"U{i}_CastleGuardPlume"),
                    castleSteel = WcFigure($"U{i}_CastleSteel"),
                    castleIron = WcFigure($"U{i}_CastleIron", 3.5f, 2.2f, 0.5f),
                    castleDoor = WcFigure($"U{i}_CastleDoor", 2.6f, 2.2f, 0f),
                    castleGateStone = Wc($"U{i}_CastleGateStone", 0f, Vector2.one, 0.9f, paperBleed: 0.2f),
                    pit = pit,
                    neonFacade = Lit($"U{i}_NeonFacade"),
                    neonTube = Glow($"U{i}_NeonTube", Color.white, 3f),
                    neonSign = Glow($"U{i}_NeonSign", Color.white, 2.4f),
                    neonStreet = street,
                    neonCurb = curb,
                    neonGrounds = cityGrounds,
                    neonWindow = shopWindow,
                    neonShutter = shutter,
                    neonTower = tower,
                    neonBeacon = beacon,
                    neonLine = centreLine,
                    // Wallpaper texture is painted per dimension in ApplyPalette.
                    hauntWall = ClayKit.Clay(litShader, null, ClayKit.WallNormal, Color.white, 0.18f),
                    hauntFloor = ClayKit.Clay(litShader, ClayKit.FloorAlbedo, ClayKit.FloorNormal, Color.white, 0.3f),
                    hauntPost = hauntPost,
                    hauntFrame = hauntFrame,
                    hauntCanvas = hauntCanvas,
                    hauntIron = hauntIron,
                    hauntWax = hauntWax,
                    hauntFlame = _flame,
                    hauntGhost = Glow($"U{i}_HauntGhost", Color.white, 1.3f),
                    hauntPumpkin = hauntPumpkin,
                    hauntWeb = hauntWeb,
                    hauntMud = hauntMud,
                    hauntBark = hauntBark,
                    hauntStone = hauntStone,
                    hauntSiding = hauntSiding,
                    hauntShutter = hauntShutter,
                    hauntGlass = hauntGlass,
                    // Wisp Woods: hedges tinted per dimension; glows pulse in the dimension's colour.
                    woodsHedge = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, Color.white, 0.25f),
                    woodsFloor = woodsMoss,
                    woodsGrounds = woodsGrounds,
                    woodsBark = woodsBark,
                    woodsCanopy = woodsCanopy,
                    woodsStem = woodsStem,
                    woodsVine = woodsVine,
                    woodsGlow = Glow($"U{i}_WoodsGlow", Color.white, 2f),
                    woodsMote = Glow($"U{i}_WoodsMote", Color.white, 2.5f),
                    // Enchanted Forest: firs lean a little toward the dimension's colour; flowers
                    // and toadstool caps take it fully.
                    fairyHedge = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, Color.white, 0.25f),
                    fairyNeedles = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, Color.white, 0.25f, new Vector2(2f, 2f)),
                    fairyNeedlesDark = ClayKit.Clay(litShader, ClayKit.FoliageAlbedo, ClayKit.FoliageNormal, Color.white, 0.25f, new Vector2(2f, 2f)),
                    fairyPetal = Glow($"U{i}_FairyPetal", Color.white, 0.35f),
                    fairyCap = Lit($"U{i}_FairyCap"),
                    fairyFloor = fairyFloor,
                    fairyGrounds = fairyGrounds,
                    fairyBark = fairyBark,
                    fairySpot = fairySpot,
                    fairyStem = fairyStem,
                    fairyCentre = fairyCentre,
                    fairyLeaf = fairyLeaf,
                    fairyFirefly = _firefly,
                    fairyDeer = fairyDeer,
                    fairyDeerDark = fairyDeerDark,
                    fairyUnicorn = fairyUnicorn,
                    // Wild West: canyon rock leans a little toward the dimension's colour; the cactus flowers take it fully.
                    westRock = ClayKit.Clay(litShader, strata, ClayKit.ClayNormal, Color.white, 0.12f),
                    westFlower = Glow($"U{i}_WestFlower", Color.white, 0.3f),
                    westSand = westSand,
                    westGrounds = westGrounds,
                    westButte = westButte,
                    westCactus = westCactus,
                    westPad = westPad,
                    westFlowerHeart = westHeart,
                    westTumble = westTumble,
                    westStone = westStone,
                    westWood = westWood,
                    westHorse = westHorse,
                    westHorsePale = westHorsePale,
                    westHorseDark = westHorseDark,
                    westBone = westBone,
                    westIron = westIron,
                    // Space Station: hull panels and the planet lean toward the dimension's colour;
                    // light strips and screens glow in it.
                    spaceWall = Lit($"U{i}_SpaceWall"),
                    spaceStrip = Glow($"U{i}_SpaceStrip", Color.white, 3f),
                    spaceScreen = Glow($"U{i}_SpaceScreen", Color.white, 1.6f),
                    spacePlanet = Lit($"U{i}_SpacePlanet"),
                    spaceFloor = spaceFloor,
                    spaceDeck = spaceDeck,
                    spaceTrim = spaceTrim,
                    spacePipe = spacePipe,
                    spaceStars = stars,
                    spaceSolar = solar,
                    spaceModule = spaceModule,
                    spaceArmor = spaceArmor,
                    spaceHazard = spaceHazard,
                    spaceWindow = spaceWindow,
                    spaceSuit = spaceSuit,
                    spaceVisor = spaceVisor,
                    spaceRock = spaceRock,
                    // Vampiric: the runner rugs take the dimension's colour.
                    vampRug = Lit($"U{i}_VampRug"),
                    vampWall = vampWall,
                    vampOuter = vampOuter,
                    prisonOuter = prisonOuter,
                    vampFloor = vampFloor,
                    vampGrounds = vampGrounds,
                    // Raceway: the safety barriers take the dimension's colour.
                    raceBarrier = Lit($"U{i}_RaceBarrier"),
                    raceFence = raceFence,
                    raceAsphalt = raceAsphalt,
                    raceGrass = raceGrass,
                    raceKerb = raceKerb,
                    racePost = racePost,
                    raceStand = raceStand,
                    raceCrowd = raceCrowd,
                    raceRoof = raceRoof,
                    raceLight = raceLight,
                    raceRed = raceRed,
                    raceBlue = raceBlue,
                    raceYellow = raceYellow,
                    raceOrange = raceOrange,
                    raceTyre = raceTyre,
                    raceGlass = raceGlass,
                    raceHill = raceHill,
                    raceTent = raceTent,
                    raceGravel = raceGravel,
                    vampWood = vampWood,
                    vampVelvet = vampVelvet,
                    vampIron = vampIron,
                    vampGilt = vampGilt,
                    vampCanvas = vampCanvas,
                    vampWax = vampWax,
                    vampMoon = vampMoon,
                    vampMountain = vampMountain,
                    vampCrag = vampCrag,
                    vampBat = vampBat,
                    vampBatWing = vampBatWing,
                    vampBatEye = vampBatEye,
                    vampMoonHalo = vampMoonHalo,
                    vampMoor = vampMoor,
                    vampPine = vampPine,
                    vampSnow = vampSnow,
                    // Prison Break: the cell doors' bars and the painted floor stripes take the dimension's colour.
                    prisonBars = Lit($"U{i}_PrisonBars"),
                    prisonStripe = Lit($"U{i}_PrisonStripe"),
                    prisonWall = prisonWall,
                    prisonPaint = prisonPaint,
                    prisonFloor = prisonFloor,
                    prisonSteel = prisonSteel,
                    prisonMattress = prisonMattress,
                    prisonDark = prisonDark,
                    prisonLamp = prisonLamp,
                    prisonConcrete = prisonConcrete,
                    prisonYard = prisonYard,
                    prisonWire = prisonWire,
                    prisonBeam = prisonBeam,
                    prisonGlass = prisonGlass,
                    prisonSea = _prisonSea,
                    prisonRock = prisonRock,
                    // Other Worldly: rock leans toward the dimension's colour; the vegetation is in it, and glows.
                    alienRock = ClayKit.Clay(litShader, ClayKit.Mottle, ClayKit.ClayNormal, Color.white, 0.3f),
                    alienPlant = Lit($"U{i}_AlienPlant"),
                    alienGlow = Glow($"U{i}_AlienGlow", Color.white, 2.2f),
                    alienCrystal = Glow($"U{i}_AlienCrystal", Color.white, 0.9f),
                    alienSoil = alienSoil,
                    alienGrounds = alienGrounds,
                    alienStalk = alienSpire,
                    alienSpire = alienSpire,
                    alienPlanet = alienPlanet,
                    alienRing = alienRing,
                    alienMoon = alienMoon,
                    // Battlefield: flags and the jersey barriers' warning stripes take the dimension's colour.
                    battleFlag = Lit($"U{i}_BattleFlag"),
                    battlePaint = Lit($"U{i}_BattlePaint"),                    battleMud = battleMud,
                    battleGrounds = battleGrounds,
                    battleSandbag = battleSandbag,
                    battleConcrete = battleConcrete,
                    battleSheet = battleSheet,
                    battleWood = battleWood,
                    battleSteel = battleSteel,
                    battleWire = battleWire,
                    battleWater = battleWater,
                    battleRubber = battleRubber,
                    battleDrum = battleDrum,
                    battleCrate = battleCrate,
                    battleWreck = battleWreck,
                    battleSmoke = battleSmoke,
                    battleBark = battleBark,
                    battleOlive = battleOlive,
                    battleCanvas = battleCanvas,
                    battleBrick = battleBrick,
                    battleFlash = battleFlash,
                    // Hydro Race: buoys, booms, pylons and banners take the dimension's colour.
                    hydroMark = Lit($"U{i}_HydroMark"),
                    hydroWater = _hydroWater,
                    hydroWhite = hydroWhite,
                    hydroRope = hydroRope,
                    hydroWood = hydroWood,
                    hydroRubber = hydroRubber,
                    hydroSand = hydroSand,
                    hydroGrass = hydroGrass,
                    hydroPalm = hydroPalm,
                    hydroLeaf = hydroLeaf,
                    hydroHull = hydroHull,
                    hydroGlass = hydroGlass,
                    hydroRed = hydroRed,
                    hydroLamp = hydroLamp,
                    hydroFoam = hydroFoam,
                    hydroRoof = hydroRoof,
                    hydroCliff = hydroCliff,
                    // Colosseum: banners, the awning's stripes, shields and painted bands take the dimension's colour.
                    arenaBanner = Lit($"U{i}_ArenaBanner"),
                    arenaPaint = Lit($"U{i}_ArenaPaint"),
                    arenaWall = arenaWall,
                    arenaSand = arenaSand,
                    arenaMarble = arenaMarble,
                    arenaSeat = arenaSeat,
                    arenaStone = arenaStone,
                    arenaBronze = arenaBronze,
                    arenaIron = arenaIron,
                    arenaWood = arenaWood,
                    arenaClay = arenaClay,
                    arenaFire = arenaFire,
                    arenaFireCore = arenaFireCore,
                    arenaDark = arenaDark,
                    arenaCanvas = arenaCanvas,
                    arenaCrowd = arenaCrowd,
                };
                _skins[i].siteColor = Lit($"U{i}_SiteColor");
                _skins[i].siteColor.SetFloat("_Smoothness", 0.6f);  // glossy plastic: barrels, cones, barriers
                _skins[i].sitePaint = Lit($"U{i}_SitePaint");
                _skins[i].sitePaint.SetFloat("_Smoothness", 0.3f);  // painted plywood, steel and fabric
                _skins[i].siteTape = Lit($"U{i}_SiteTape");
                _skins[i].siteTape.SetTexture("_BaseMap", tapeTex);
                _skins[i].siteTape.SetFloat("_Smoothness", 0.5f);
                _skins[i].siteDirt = siteDirt; _skins[i].siteGravel = siteGravel; _skins[i].siteConcrete = siteConcrete;
                _skins[i].siteFence = siteFence; _skins[i].siteSteel = siteSteel; _skins[i].siteRust = siteRust; _skins[i].siteWood = siteWood;
                _skins[i].siteWhite = siteWhite; _skins[i].siteRubber = siteRubber; _skins[i].siteSign = siteSign; _skins[i].siteLamp = siteLamp;
                _skins[i].sitePipe = sitePipe; _skins[i].siteGlass = siteGlass;
                _skins[i].siteFacadeA = siteFacadeA; _skins[i].siteFacadeB = siteFacadeB; _skins[i].siteFacadeC = siteFacadeC;
                AssignPitchSkin(_skins[i], i);
                AssignLabyrinthSkin(_skins[i], i);
                AssignGreatWallSkin(_skins[i], i);
                AssignMuertosSkin(_skins[i], i);
                _skins[i].arenaBanner.SetFloat("_Smoothness", 0.15f);
                _skins[i].arenaPaint.SetFloat("_Smoothness", 0.5f);
                _skins[i].hydroMark.SetFloat("_Smoothness", 0.65f); // glossy inflatable plastic
                _skins[i].alienRock.name = $"U{i}_AlienRock";
                _skins[i].alienPlant.SetFloat("_Smoothness", 0.55f);
                _skins[i].alienCrystal.SetFloat("_Smoothness", 0.9f);
                _skins[i].prisonBars.SetFloat("_Smoothness", 0.5f);
                _skins[i].prisonBars.SetFloat("_Metallic", 0.55f);
                _skins[i].prisonStripe.SetFloat("_Smoothness", 0.3f);
                _skins[i].vampRug.SetTexture("_BaseMap", rugTex);
                _skins[i].vampRug.SetFloat("_Smoothness", 0.15f);
                _skins[i].spaceWall.SetTexture("_BaseMap", hull);
                _skins[i].spaceWall.SetFloat("_Smoothness", 0.45f);
                _skins[i].spaceScreen.SetTexture("_BaseMap", screenTex);
                _skins[i].spaceScreen.SetTexture("_EmissionMap", screenTex);
                _skins[i].spacePlanet.SetTexture("_BaseMap", planetTex);
                _skins[i].spacePlanet.SetFloat("_Smoothness", 0.2f);
                _skins[i].hauntWall.name = $"U{i}_HauntWall";
                _skins[i].hauntFloor.name = $"U{i}_HauntFloor";
            }
        }

        /// <summary>Recolour every universe (names, walls, floors, grounds, castle) from the current palette.</summary>
        void ApplyPalette()
        {
            var pal = Palettes.Get(PaletteIndex);
            for (int i = 0; i < universes.universes.Length; i++)
            {
                int pi = i % pal.colors.Length;
                var color = pal.colors[pi];
                var u = universes.universes[i];
                u.color = color;
                u.name = pal.colorNames[pi];

                var s = _skins[i];
                s.wall.SetColor("_BaseColor", color);
                var floor = color * 0.4f; floor.a = 1f;
                s.floor.SetColor("_BaseColor", floor);
                s.plainGrounds.SetColor("_BaseColor", Palettes.PlainGrounds(color));

                // Neon City: facades are near-black tinted toward the universe colour; the neon
                // tubes glow in the universe colour, the blade signs in its complementary hue.
                var facade = Color.Lerp(new Color(0.07f, 0.07f, 0.09f), color, 0.12f); facade.a = 1f;
                s.neonFacade.SetColor("_BaseColor", facade);
                s.neonFacade.SetFloat("_Smoothness", 0.3f);
                s.neonTube.SetColor("_BaseColor", color * 0.5f);
                s.neonTube.SetColor("_EmissionColor", color * 3f);
                Color.RGBToHSV(color, out float hue, out float sat, out _);
                var signColour = Color.HSVToRGB(Mathf.Repeat(hue + 0.5f, 1f), Mathf.Max(0.6f, sat), 1f);
                s.neonSign.SetColor("_BaseColor", signColour * 0.5f);
                s.neonSign.SetColor("_EmissionColor", signColour * 2.4f);

                // Haunted House: wallpaper in the dimension's colour; floorboards faintly tinted toward it.
                var oldPaper = s.hauntWall.GetTexture("_BaseMap");
                s.hauntWall.SetTexture("_BaseMap", ClayKit.MakeWallpaper(color));
                if (oldPaper != null && oldPaper.name == "Wallpaper") Destroy(oldPaper);
                var boards = Color.Lerp(Color.white, color, 0.18f); boards.a = 1f;
                s.hauntFloor.SetColor("_BaseColor", boards);

                // Wisp Woods: hedges lean slightly toward the dimension's colour; glows take it fully
                // (their brightness pulses in Update, in step with the Wisp runner).
                var hedge = Color.Lerp(Color.white, color, 0.1f); hedge.a = 1f;
                s.woodsHedge.SetColor("_BaseColor", hedge);
                s.woodsGlow.SetColor("_BaseColor", color * 0.6f);
                s.woodsMote.SetColor("_BaseColor", Color.Lerp(color, Color.white, 0.35f) * 0.6f);
                // Haunted House: the graveyard's ghosts and wisps are a pale shade of the dimension's colour.
                var ghostly = Color.Lerp(color, Color.white, 0.55f);
                s.hauntGhost.SetColor("_BaseColor", ghostly * 0.8f);
                s.hauntGhost.SetColor("_EmissionColor", ghostly * 0.62f);   // (soft enough that their folds and faces still read)

                // Enchanted Forest: evergreen hedges and firs with a hint of the dimension's colour;
                // flowers and toadstool caps in the colour itself (petals glow faintly).
                var evergreen = new Color(0.80f, 1.1f, 0.74f);
                var fir = Color.Lerp(evergreen, color, 0.22f); fir.a = 1f;
                s.fairyHedge.SetColor("_BaseColor", Color.Lerp(evergreen, color, 0.12f));
                s.fairyNeedles.SetColor("_BaseColor", fir);
                s.fairyNeedlesDark.SetColor("_BaseColor", fir * 0.78f);
                var petalCol = color; petalCol.a = 1f;
                s.fairyPetal.SetColor("_BaseColor", petalCol);
                s.fairyPetal.SetColor("_EmissionColor", petalCol * 0.35f);
                s.fairyCap.SetColor("_BaseColor", petalCol);
                s.fairyCap.SetFloat("_Smoothness", 0.55f);

                // Wild West: red rock with a hint of the dimension's colour; cactus flowers in it.
                var rock = Color.Lerp(Color.white, color, 0.14f); rock.a = 1f;
                s.westRock.SetColor("_BaseColor", rock);
                s.westFlower.SetColor("_BaseColor", petalCol);
                s.westFlower.SetColor("_EmissionColor", petalCol * 0.3f);

                // Space Station: near-white hull with a tint of the colour; strips and screens glow in it.
                var hullCol = Color.Lerp(new Color(0.9f, 0.91f, 0.93f), color, 0.1f); hullCol.a = 1f;
                s.spaceWall.SetColor("_BaseColor", hullCol);
                s.spaceStrip.SetColor("_BaseColor", petalCol * 0.6f);
                s.spaceStrip.SetColor("_EmissionColor", petalCol * 3f);
                s.spaceScreen.SetColor("_BaseColor", petalCol * 0.5f);
                s.spaceScreen.SetColor("_EmissionColor", Color.Lerp(petalCol, Color.white, 0.25f) * 1.6f);
                var planet = Color.Lerp(new Color(0.55f, 0.65f, 0.85f), color, 0.45f); planet.a = 1f;
                s.spacePlanet.SetColor("_BaseColor", planet);

                // Vampiric: the hallway rugs in the dimension's colour.
                s.vampRug.SetColor("_BaseColor", petalCol);

                // Raceway: safety barriers painted in the dimension's colour.
                s.raceBarrier.SetColor("_BaseColor", petalCol);
                s.raceBarrier.SetFloat("_Smoothness", 0.45f);

                // Prison Break: cell-door bars and painted floor stripes in the dimension's colour.
                s.prisonBars.SetColor("_BaseColor", petalCol);
                s.prisonStripe.SetColor("_BaseColor", petalCol);

                // Hydro Race: race markers in the dimension's colour.
                s.hydroMark.SetColor("_BaseColor", petalCol);

                // Colosseum: banners, awning stripes, painted shields and bands in the dimension's colour.
                s.arenaBanner.SetColor("_BaseColor", petalCol);
                s.arenaPaint.SetColor("_BaseColor", petalCol);

                // The Pitch: flags, kits, cones and a band of seats in the dimension's colour; the LED boards glow in it.
                ApplyPitchPalette(s, petalCol);
                // The Labyrinth: the painted dado, the columns and the Greek-key frieze in the dimension's colour.
                ApplyLabyrinthPalette(s, petalCol);
                // Great Wall: lacquered walls and pillars, doors, lanterns and flags in the dimension's colour.
                ApplyGreatWallPalette(s, petalCol);
                // Día de los Muertos: painted tombs, sugar-skull icing, flowers and papel picado in the dimension's colour.
                ApplyMuertosPalette(s, petalCol);

                // Construction Site: barrels, cones, barriers, hoarding, the crane and the caution tape in the dimension's colour.
                s.siteColor.SetColor("_BaseColor", petalCol);
                s.sitePaint.SetColor("_BaseColor", Color.Lerp(petalCol, new Color(0.5f, 0.5f, 0.5f), 0.15f));
                s.siteTape.SetColor("_BaseColor", petalCol);

                // Battlefield: flags and warning stripes in the dimension's colour.
                s.battleFlag.SetColor("_BaseColor", petalCol);
                s.battlePaint.SetColor("_BaseColor", petalCol);
                s.battlePaint.SetFloat("_Smoothness", 0.3f);
                // Other Worldly: violet rock with a hint of the colour; plants in the colour, their bulbs and crystals glowing in it.
                var alienRock = Color.Lerp(new Color(0.52f, 0.46f, 0.62f), color, 0.18f); alienRock.a = 1f;
                s.alienRock.SetColor("_BaseColor", alienRock);
                var plant = Color.Lerp(petalCol, Color.black, 0.25f); plant.a = 1f;
                s.alienPlant.SetColor("_BaseColor", plant);
                s.alienGlow.SetColor("_BaseColor", Color.Lerp(petalCol, Color.white, 0.3f));
                s.alienGlow.SetColor("_EmissionColor", petalCol * 2.2f);
                s.alienCrystal.SetColor("_BaseColor", Color.Lerp(petalCol, Color.white, 0.35f) * 0.8f);
                s.alienCrystal.SetColor("_EmissionColor", petalCol * 0.9f);

                var t = Palettes.CastleFor(pal, pi);
                Wash(s.castleStone, t.stoneA, t.stoneB, t.stoneAccent, t.shadow, t.ink);
                Wash(s.castleTower, t.towerA, t.towerB, t.towerAccent, t.shadow, t.ink);
                Wash(s.castleFloor, t.floorA, t.floorB, t.floorAccent, t.shadow * 0.8f, t.ink);
                Wash(s.castleGrounds, t.groundA, t.groundB, t.groundAccent, t.shadow, t.ink);
                Wash(s.banner1, t.banner1A, t.banner1B, t.banner2A, t.shadow * 0.6f, t.ink);
                Wash(s.banner2, t.banner2A, t.banner2B, t.banner1A, t.shadow, t.ink);
                // The countryside: natural colours (straw, whitewash, oak, earth, wheat, greens), each
                // washed a little toward the dimension's grounds so they sit in the same painting.
                Color Nat(Color c, float k = 0.22f) { var m = Color.Lerp(c, t.groundA, k); m.a = 1f; return m; }
                Wash(s.castleThatch, Nat(new Color(0.82f, 0.68f, 0.4f)), Nat(new Color(0.66f, 0.52f, 0.3f)), Nat(new Color(0.9f, 0.8f, 0.52f)), t.shadow, t.ink);
                Wash(s.castlePlaster, Nat(new Color(0.95f, 0.91f, 0.82f), 0.12f), Nat(new Color(0.88f, 0.83f, 0.72f), 0.12f), Nat(new Color(0.98f, 0.95f, 0.88f), 0.1f), t.shadow * 0.7f, t.ink);
                Wash(s.castleTimber, Nat(new Color(0.36f, 0.24f, 0.15f), 0.12f), Nat(new Color(0.28f, 0.18f, 0.11f), 0.12f), Nat(new Color(0.45f, 0.32f, 0.2f), 0.12f), t.shadow, t.ink);
                Wash(s.castleRoad, Nat(new Color(0.76f, 0.62f, 0.44f), 0.1f), Nat(new Color(0.66f, 0.52f, 0.36f), 0.1f), Nat(new Color(0.84f, 0.72f, 0.54f), 0.1f), t.shadow * 0.6f, t.ink);
                Wash(s.castleWheat, Nat(new Color(0.92f, 0.78f, 0.38f), 0.15f), Nat(new Color(0.84f, 0.66f, 0.28f), 0.15f), Nat(new Color(0.98f, 0.88f, 0.5f), 0.15f), t.shadow, t.ink);
                Wash(s.castleCrop, Nat(new Color(0.46f, 0.66f, 0.3f)), Nat(new Color(0.34f, 0.54f, 0.22f)), Nat(new Color(0.6f, 0.76f, 0.38f)), t.shadow, t.ink);
                Wash(s.castleSoil, Nat(new Color(0.55f, 0.37f, 0.22f), 0.08f), Nat(new Color(0.46f, 0.3f, 0.18f), 0.08f), Nat(new Color(0.62f, 0.45f, 0.29f), 0.08f), t.shadow * 0.6f, t.ink);
                Wash(s.castleLeaf, Nat(new Color(0.34f, 0.56f, 0.28f)), Nat(new Color(0.24f, 0.44f, 0.22f)), Nat(new Color(0.5f, 0.7f, 0.34f)), t.shadow, t.ink);
                Wash(s.castleHorse, Nat(new Color(0.52f, 0.34f, 0.2f), 0.1f), Nat(new Color(0.4f, 0.25f, 0.15f), 0.1f), Nat(new Color(0.62f, 0.44f, 0.28f), 0.1f), t.shadow, t.ink);
                Wash(s.castleHorseGrey, Nat(new Color(0.9f, 0.88f, 0.84f), 0.08f), Nat(new Color(0.7f, 0.69f, 0.68f), 0.08f), Nat(new Color(0.98f, 0.96f, 0.92f), 0.06f), t.shadow, t.ink);
                Wash(s.castleHorseDark, new Color(0.2f, 0.14f, 0.1f), new Color(0.11f, 0.08f, 0.06f), new Color(0.32f, 0.23f, 0.16f), t.shadow, new Color(0.06f, 0.04f, 0.03f));
                // The gates. The guards' armour is the knight runner's paint in gold (barely washed toward the grounds, and
                // its shadows kept warm, so the gold stays gold in every dimension); their cloth and plumes take the castle's
                // banner colours. The door is dark oak whatever the dimension, its iron near black, its arch the towers' stone.
                Color Warm(Color c, float k) { var m = Color.Lerp(c, t.shadow, k); m.a = 1f; return m; }
                Wash(s.castleGold, Nat(new Color(0.98f, 0.82f, 0.36f), 0.04f), Nat(new Color(0.8f, 0.55f, 0.16f), 0.04f), new Color(1f, 0.95f, 0.72f), Warm(new Color(0.5f, 0.3f, 0.2f), 0.3f), new Color(0.22f, 0.12f, 0.05f));
                Wash(s.castleGoldDark, Nat(new Color(0.84f, 0.62f, 0.22f), 0.04f), Nat(new Color(0.58f, 0.38f, 0.1f), 0.04f), new Color(0.98f, 0.84f, 0.48f), Warm(new Color(0.4f, 0.24f, 0.16f), 0.3f), new Color(0.2f, 0.11f, 0.05f));
                Wash(s.castleGuardCloth, t.banner1A, t.banner1B, t.banner2A, t.shadow * 0.6f, t.ink);
                Wash(s.castleGuardPlume, t.banner2A, t.banner2B, t.banner1A, t.shadow * 0.8f, t.ink);
                Wash(s.castleSteel, Nat(new Color(0.88f, 0.9f, 0.95f), 0.05f), Nat(new Color(0.6f, 0.65f, 0.76f), 0.05f), Color.white, Warm(new Color(0.36f, 0.38f, 0.5f), 0.3f), t.ink);
                Wash(s.castleIron, new Color(0.25f, 0.25f, 0.28f), new Color(0.13f, 0.13f, 0.16f), new Color(0.4f, 0.4f, 0.45f), Warm(new Color(0.08f, 0.08f, 0.11f), 0.2f), new Color(0.04f, 0.04f, 0.06f));
                Wash(s.castleDoor, new Color(0.31f, 0.2f, 0.12f), new Color(0.2f, 0.12f, 0.07f), new Color(0.42f, 0.28f, 0.16f), Warm(new Color(0.12f, 0.07f, 0.05f), 0.25f), new Color(0.07f, 0.04f, 0.03f));
                Wash(s.castleGateStone, t.towerA, t.towerB, t.towerAccent, t.shadow, t.ink);
            }
            if (hud != null) hud.RefreshMaps();
        }

        // ---------------- Raceway textures ----------------

        /// <summary>Chain-link fence: a diamond mesh of wire on a clear background (cut out).</summary>
        static Texture2D MakeChainLinkTexture()
        {
            const int s = 32;
            var tex = NewTex("ChainLink", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                // Two diagonal wires crossing make the diamond.
                int d1 = Mathf.Abs(((x + y) % s) - s / 2), d2 = Mathf.Abs(((x - y + s) % s) - s / 2);
                bool wire = d1 >= s / 2 - 1 || d2 >= s / 2 - 1;
                px[y * s + x] = wire ? new Color(0.9f, 0.9f, 0.92f, 1f) : new Color(1f, 1f, 1f, 0f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Track asphalt: dark grey with fine speckle and faint rubber streaks.</summary>
        static Texture2D MakeAsphaltTexture()
        {
            const int s = 128;
            var tex = NewTex("Asphalt", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(7);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float c = 0.2f + 0.05f * Mathf.PerlinNoise(x * 0.1f, y * 0.1f) + ((float)rng.NextDouble() - 0.5f) * 0.06f;
                c -= 0.03f * Mathf.PerlinNoise(x * 0.02f, y * 0.25f); // rubbered-in streaks
                px[y * s + x] = new Color(c, c, c * 1.04f, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Mown grass in light and dark stripes.</summary>
        static Texture2D MakeGrassStripesTexture()
        {
            const int s = 64;
            var tex = NewTex("GrassStripes", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float stripe = (x / 32) % 2 == 0 ? 1f : 0.85f;
                var c = new Color(0.28f, 0.55f, 0.22f) * stripe * (0.9f + 0.15f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f));
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Kerb: alternating red and white blocks along its length.</summary>
        // ---------------- Hydro Race textures ----------------

        /// <summary>
        /// Lake water: deep blue-green with lighter wave crests, sun glints and the bright netted
        /// lines of light (caustics) you see in clear water. Tiles seamlessly.
        /// </summary>
        static Texture2D MakeWaterTexture()
        {
            const int s = 256;
            var tex = NewTex("Water", s, s);
            var px = new Color[s * s];
            float Tile(float x, float y, float f) // seamless noise: blend four wrapped samples
            {
                float u = x / s, v = y / s;
                float a = Mathf.PerlinNoise(x * f, y * f), b = Mathf.PerlinNoise((x - s) * f, y * f);
                float cc = Mathf.PerlinNoise(x * f, (y - s) * f), d = Mathf.PerlinNoise((x - s) * f, (y - s) * f);
                return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(cc, d, u), v);
            }
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float waves = Tile(x, y, 0.035f), detail = Tile(x + 31f, y + 17f, 0.11f);
                var c = Color.Lerp(new Color(0.05f, 0.32f, 0.48f), new Color(0.12f, 0.5f, 0.62f), waves);
                // Caustic net: bright where two noise fields cross the middle.
                float n1 = Mathf.Abs(Tile(x, y, 0.06f) - 0.5f), n2 = Mathf.Abs(Tile(x + 90f, y + 40f, 0.06f) - 0.5f);
                float caustic = Mathf.Clamp01(1f - Mathf.Min(n1, n2) * 18f);
                c += new Color(0.35f, 0.5f, 0.5f) * caustic * 0.35f;
                c += new Color(0.25f, 0.3f, 0.3f) * Mathf.Clamp01(detail * 3f - 2.2f);     // little white wave tips
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Battlefield textures ----------------

        /// <summary>
        /// Churned mud: brown, darker where it's wet, with tank-track ruts (two parallel tread
        /// marks) running across it. 3 m per tile, so the ruts line up between cells.
        /// </summary>
        static Texture2D MakeMudTexture()
        {
            const int s = 256;
            var tex = NewTex("Mud", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(1916);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float big = Mathf.PerlinNoise(x * 0.025f, y * 0.025f), fine = Mathf.PerlinNoise(x * 0.18f + 40f, y * 0.18f);
                var mud = Color.Lerp(new Color(0.40f, 0.31f, 0.21f), new Color(0.22f, 0.17f, 0.12f), big * 0.9f + fine * 0.25f);
                mud *= 0.94f + 0.08f * (float)rng.NextDouble();
                // Two tread ruts running the length of the tile, with cross-bar tread marks.
                foreach (int cx in new[] { 74, 108, 168, 202 })
                {
                    int dx = Mathf.Abs(x - cx);
                    if (dx < 11) mud *= 0.78f + 0.1f * (dx / 11f);
                    if (dx < 9 && y % 10 < 3) mud *= 0.82f;
                }
                mud.a = 1f;
                px[y * s + x] = mud;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Construction Site textures ----------------

        /// <summary>Packed site dirt: dusty tan earth with gravel specks, darker scuffs and tyre tracks.</summary>
        static Texture2D MakeSiteDirtTexture()
        {
            const int s = 256;
            var tex = NewTex("SiteDirt", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(2077);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float big = Mathf.PerlinNoise(x * 0.02f, y * 0.02f), fine = Mathf.PerlinNoise(x * 0.15f + 21f, y * 0.15f);
                var c = Color.Lerp(new Color(0.72f, 0.62f, 0.48f), new Color(0.56f, 0.47f, 0.36f), big * 0.8f + fine * 0.3f);
                double g = rng.NextDouble();
                if (g < 0.04) c = Color.Lerp(c, new Color(0.62f, 0.62f, 0.6f), 0.7f);   // gravel specks
                else if (g < 0.07) c *= 0.82f;
                // Faint tyre tracks: one pair of shallow ruts, wandering a little, fading in and out.
                float wander = Mathf.Sin(y * 0.0245f) * 10f;
                float fade = Mathf.PerlinNoise(y * 0.012f, 4.2f);
                foreach (int cx in new[] { 88, 120 })
                {
                    float dx = Mathf.Abs(x - cx - wander);
                    if (dx < 6f) c *= 1f - 0.07f * fade * (1f - dx / 6f);
                }
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Caution tape: bold diagonal black stripes on white (the material tints the white to the dimension's colour).</summary>
        static Texture2D MakeCautionTapeTexture()
        {
            const int w = 256, h = 16;
            var tex = NewTex("CautionTape", w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                bool black = ((x + y) / 12) % 2 == 0;
                var c = black ? new Color(0.05f, 0.05f, 0.05f) : Color.white;
                if (y < 1 || y >= h - 1) c *= 0.8f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>A site warning sign: a red "DANGER" header band with white block letters over a white panel with lines of black text.</summary>
        static Texture2D MakeSiteSignTexture()
        {
            const int w = 128, h = 96;
            var tex = NewTex("SiteSign", w, h);
            var px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.97f, 0.97f, 0.95f);
            void Rect(int x0, int y0, int x1, int y1, Color c) { for (int y = y0; y < y1; y++) for (int x = x0; x < x1; x++) px[y * w + x] = c; }
            var red = new Color(0.82f, 0.1f, 0.08f);
            var black = new Color(0.08f, 0.08f, 0.08f);
            Rect(0, 0, w, 3, black); Rect(0, h - 3, w, h, black); Rect(0, 0, 3, h, black); Rect(w - 3, 0, w, h, black); // border
            Rect(6, 58, w - 6, 90, red);                                                                                 // header band
            // "DANGER" as six chunky white blocks with gaps (reads as lettering at a distance).
            for (int k = 0; k < 6; k++) Rect(14 + k * 17, 66, 14 + k * 17 + 12, 82, Color.white);
            // Lines of black text below.
            for (int line = 0; line < 3; line++)
            {
                int y = 40 - line * 14;
                int x = 12;
                var rng = new System.Random(line * 13 + 5);
                while (x < w - 16)
                {
                    int len = 6 + rng.Next(14);
                    Rect(x, y, Mathf.Min(x + len, w - 12), y + 7, black);
                    x += len + 4;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Haunted House textures ----------------

        /// <summary>
        /// Weathered clapboard: long overlapping horizontal boards in faded grey-green paint, each with
        /// a deep shadow line under its lap, wood grain, grime streaks running down, and long strips of
        /// paint peeled away to show dark old wood.
        /// </summary>
        static Texture2D MakeClapboardTexture()
        {
            const int s = 128, board = 16;
            var tex = NewTex("Clapboard", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(1888);
            var paint = new Color(0.44f, 0.46f, 0.41f);
            var wood = new Color(0.22f, 0.17f, 0.14f);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int row = y / board, by = y % board;
                // Each board runs the whole width unbroken: lighter at its lower edge (where it laps
                // out over the board below), in deep shadow just under the board above.
                float shade = 0.7f + 0.38f * (by / (float)board);
                if (by < 3) shade = 0.22f + 0.1f * by;
                float grain = 0.93f + 0.1f * Mathf.PerlinNoise(x * 0.04f + row * 7.3f, y * 0.9f);
                var c = paint * shade * grain;
                // Peeling: a few long strips along a board where the paint has gone and dark wood shows.
                float peel = Mathf.PerlinNoise(x * 0.018f + row * 3.1f, row * 1.9f);
                if (peel > 0.74f && by >= 4 && by < board - 2) c = Color.Lerp(c, wood * (0.9f + 0.2f * grain), Mathf.Clamp01((peel - 0.74f) * 14f));
                // Grime streaking down the boards.
                float streak = Mathf.PerlinNoise(x * 0.22f, 3.7f) * Mathf.PerlinNoise(x * 0.03f + 11f, y * 0.01f);
                c *= 1f - 0.28f * Mathf.Clamp01(streak * 1.6f - 0.25f);
                c *= 0.96f + 0.06f * (float)rng.NextDouble();
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Colosseum textures ----------------

        /// <summary>Travertine ashlar: big warm cream blocks in offset courses, pitted, with thin mortar lines.</summary>
        static Texture2D MakeAshlarTexture()
        {
            const int s = 128;
            var tex = NewTex("Ashlar", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(753);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int row = y / 32, bx = x + (row % 2) * 32, col = bx / 64;
                float block = 0.92f + 0.08f * Mathf.PerlinNoise(col * 3.1f + row * 1.7f, row * 2.3f);
                float grain = 0.93f + 0.1f * Mathf.PerlinNoise(x * 0.2f, y * 0.06f); // travertine's streaky layers
                var c = new Color(0.9f, 0.83f, 0.7f) * block * grain;
                if (rng.NextDouble() < 0.025) c *= 0.75f;                      // small pits
                if (y % 32 < 2 || bx % 64 < 2) c = new Color(0.62f, 0.56f, 0.47f); // mortar
                else if (y % 32 == 2) c *= 1.06f;                               // a lit top edge on each block
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Arena sand: warm, fine-grained, with soft drifts and scuffed patches.</summary>
        static Texture2D MakeArenaSandTexture()
        {
            const int s = 256;
            var tex = NewTex("ArenaSand", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(1990);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float drift = Mathf.PerlinNoise(x * 0.02f, y * 0.02f), scuff = Mathf.PerlinNoise(x * 0.07f + 50f, y * 0.07f);
                var c = Color.Lerp(new Color(0.9f, 0.78f, 0.56f), new Color(0.78f, 0.64f, 0.44f), drift * 0.7f + scuff * 0.3f);
                c *= 0.92f + 0.14f * (float)rng.NextDouble();                 // grains
                if (rng.NextDouble() < 0.01) c *= 0.8f;                         // pebbles
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Rusty corrugated sheet metal: ridges in streaky orange-brown rust over grey galvanising.</summary>
        static Texture2D MakeCorrugatedTexture()
        {
            const int s = 128;
            var tex = NewTex("Corrugated", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float ridge = 0.75f + 0.25f * Mathf.Sin(x / (float)s * Mathf.PI * 2f * 16f);
                float rust = Mathf.Clamp01(Mathf.PerlinNoise(x * 0.04f, y * 0.12f) * 1.4f - 0.2f + (1f - y / (float)s) * 0.3f);
                var c = Color.Lerp(new Color(0.55f, 0.56f, 0.56f), new Color(0.5f, 0.24f, 0.1f), rust) * ridge;
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Prison Break textures ----------------

        /// <summary>
        /// Painted cinder block in a running bond: 8 blocks across and 16 courses up per 3 m tile
        /// (the walls use world-space UVs, 3 m per repeat), with recessed mortar and a little
        /// block-to-block variation in the paint.
        /// </summary>
        static Texture2D MakeCinderBlockTexture()
        {
            const int s = 256, bw = 32, bh = 16;
            var tex = NewTex("CinderBlock", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(311);
            for (int y = 0; y < s; y++)
            {
                int row = y / bh;
                int shift = row % 2 == 0 ? 0 : bw / 2;
                for (int x = 0; x < s; x++)
                {
                    int lx = (x + shift) % bw, ly = y % bh;
                    int block = row * 64 + (x + shift) / bw;
                    float tone = 0.9f + 0.1f * ClayKit.Hash01(block * 7 + 3);
                    float grain = 0.97f + 0.03f * (float)rng.NextDouble();
                    bool mortar = lx < 2 || ly < 2;
                    float v = mortar ? 0.62f : tone * grain;
                    // A soft shadow just under each mortar line, so the blocks read as raised.
                    if (!mortar && (ly == 2 || lx == 2)) v *= 0.9f;
                    px[y * s + x] = new Color(v, v, v * 0.97f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Steel diamond (tread) plate: raised diamonds on a scuffed plate, with weld seams every 1.5 m.</summary>
        static Texture2D MakeDiamondPlateTexture()
        {
            const int s = 256, cell = 16; // 3 m per tile: a diamond about every 19 cm
            var tex = NewTex("DiamondPlate", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(17);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                // Alternating diamonds leaning left and right, like real tread plate.
                int cx = x / cell, cy = y / cell;
                float u = (x % cell) / (float)cell - 0.5f, v = (y % cell) / (float)cell - 0.5f;
                bool lean = (cx + cy) % 2 == 0;
                float a = lean ? (u + v) : (u - v), b = lean ? (u - v) : (u + v);
                bool ridge = Mathf.Abs(a) < 0.34f && Mathf.Abs(b) < 0.08f;
                float baseV = 0.55f + 0.08f * (float)rng.NextDouble();
                float val = ridge ? 0.82f + 0.08f * Mathf.Sign(a) : baseV;
                // Weld seams between plates (every 128 px = 1.5 m).
                if (x % 128 < 2 || y % 128 < 2) val = 0.32f;
                px[y * s + x] = new Color(val, val * 1.01f, val * 1.04f, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Yard concrete: big slabs with dark joints and stains.</summary>
        static Texture2D MakeYardTexture()
        {
            const int s = 128;
            var tex = NewTex("YardConcrete", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(5);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float stain = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.25f;
                float v = 0.8f - stain + 0.06f * (float)rng.NextDouble();
                if (x % 64 < 2 || y % 64 < 2) v = 0.35f;
                px[y * s + x] = new Color(v, v, v, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        static Texture2D MakeKerbTexture()
        {
            const int s = 32;
            var tex = NewTex("Kerb", s, 8);
            tex.filterMode = FilterMode.Point;
            var px = new Color[s * 8];
            for (int y = 0; y < 8; y++)
            for (int x = 0; x < s; x++)
                px[y * s + x] = x < s / 2 ? new Color(0.85f, 0.08f, 0.08f) : new Color(0.95f, 0.95f, 0.95f);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>A packed crowd: rows of fans in bright shirts with heads, a few waving flags.</summary>
        static Texture2D MakeCrowdTexture()
        {
            const int w = 64, h = 32;
            var tex = NewTex("Crowd", w, h);
            var px = new Color[w * h];
            var rng = new System.Random(31);
            Color[] shirts =
            {
                new Color(0.9f, 0.1f, 0.1f), new Color(0.95f, 0.85f, 0.2f), new Color(0.15f, 0.35f, 0.85f), new Color(0.95f, 0.95f, 0.95f),
                new Color(0.1f, 0.6f, 0.3f), new Color(0.95f, 0.5f, 0.1f), new Color(0.1f, 0.1f, 0.12f), new Color(0.6f, 0.2f, 0.7f),
            };
            Color[] skins = { new Color(0.95f, 0.8f, 0.68f), new Color(0.78f, 0.58f, 0.42f), new Color(0.5f, 0.34f, 0.24f) };
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.3f, 0.3f, 0.32f, 1f);
            // Eight fans across, two rows: shirt below, head above.
            for (int row = 0; row < 2; row++)
            for (int f = 0; f < 8; f++)
            {
                var shirt = shirts[rng.Next(shirts.Length)];
                var skinC = skins[rng.Next(skins.Length)];
                int cx = f * 8 + 4 + rng.Next(-1, 2), by = row * 16;
                for (int y = by + 1; y < by + 9; y++) for (int x = cx - 3; x <= cx + 3; x++) px[y * w + ((x + w) % w)] = shirt;
                for (int y = by + 9; y < by + 14; y++) for (int x = cx - 2; x <= cx + 2; x++) px[y * w + ((x + w) % w)] = skinC;
                if (rng.NextDouble() < 0.18) // an arm up with a little flag
                    for (int y = by + 9; y < by + 16; y++) px[y * w + ((cx + 4) % w)] = shirts[rng.Next(shirts.Length)];
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Vampiric textures ----------------

        /// <summary>Castle stone: dark, uneven blocks in offset courses with deep mortar lines.</summary>
        static Texture2D MakeStoneBlockTexture()
        {
            const int s = 128;
            var tex = NewTex("StoneBlocks", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int row = y / 32, bx = x + (row % 2) * 32, col = bx / 64;
                float block = 0.75f + 0.25f * Mathf.PerlinNoise(col * 3.7f + row * 1.3f, row * 2.1f);
                float grain = 0.88f + 0.2f * Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
                float c = 0.42f * block * grain;
                if (y % 32 < 2 || bx % 64 < 2) c = 0.12f; // mortar
                px[y * s + x] = new Color(c, c * 0.97f, c * 1.04f, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// A castle's outer wall (4 m per repeat): big weathered blocks of uneven length in 1 m
        /// courses, darker and rougher than the halls, moss in the joints and creeping up from the
        /// foot, and pale lichen spots.
        /// </summary>
        static Texture2D MakeCastleOuterTexture()
        {
            const int s = 128, course = 32;
            var tex = NewTex("CastleOuter", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(1462);
            var moss = new Color(0.17f, 0.23f, 0.13f);
            for (int y = 0; y < s; y++)
            {
                int row = y / course, ly = y % course;
                int shift = (row * 23) % 64;                     // each course's joints in a different place
                int width = row % 2 == 0 ? 64 : 42;              // longer and shorter blocks
                if (width == 42) shift = (row * 17) % 42;
                for (int x = 0; x < s; x++)
                {
                    int bx = (x + shift) % s;
                    // 42-px blocks don't divide 128: let the last block in the row run long instead.
                    int col = Mathf.Min(bx / width, s / width - 1), lx = bx - col * width;
                    bool joint = ly < 2 || lx < 2;
                    float block = 0.7f + 0.3f * ClayKit.Hash01(row * 97 + col * 13 + 5);
                    float grain = 0.82f + 0.26f * Mathf.PerlinNoise(x * 0.11f + row * 5f, y * 0.11f);
                    float pit = rng.NextDouble() < 0.03 ? 0.7f : 1f;
                    var c = new Color(0.36f, 0.35f, 0.37f) * (block * grain * pit);
                    // Rounded, worn arrises: darker towards each block's edges.
                    float edge = Mathf.Min(Mathf.Min(lx, width - lx), Mathf.Min(ly, course - ly));
                    c *= 0.82f + 0.18f * Mathf.Clamp01(edge / 5f);
                    if (joint) c = new Color(0.1f, 0.1f, 0.1f);
                    // Moss: in the joints, and in patches.
                    float m = Mathf.PerlinNoise(x * 0.06f + 30f, y * 0.06f);
                    if (joint && m > 0.45f) c = Color.Lerp(c, moss, 0.8f);
                    else if (m > 0.68f) c = Color.Lerp(c, moss * (0.9f + 0.2f * grain), Mathf.Clamp01((m - 0.68f) * 6f));
                    // Lichen: pale grey-green spots.
                    if (!joint && Mathf.PerlinNoise(x * 0.3f + 7f, y * 0.3f + 3f) > 0.8f) c = Color.Lerp(c, new Color(0.55f, 0.58f, 0.5f), 0.45f);
                    c.a = 1f;
                    px[y * s + x] = c;
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>
        /// Precast concrete panels (3 m per repeat): two 1.5 m panels across with dark joints between,
        /// a shallow reveal line across each, rows of form-tie holes, mottled grey and rain-streaked from the top.
        /// </summary>
        static Texture2D MakeConcretePanelTexture()
        {
            const int s = 256, panel = 128;
            var tex = NewTex("ConcretePanels", s, s);
            var px = new Color[s * s];
            var rng = new System.Random(1971);
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int lx = x % panel, ly = y % panel, pIndex = (x / panel) + (y / panel) * 2;
                float tone = 0.92f + 0.08f * ClayKit.Hash01(pIndex * 11 + 1);
                float mottle = 0.9f + 0.12f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f) + 0.04f * (float)rng.NextDouble();
                var c = new Color(0.62f, 0.61f, 0.58f) * (tone * mottle);
                // Rain streaks running down from the top of each panel.
                float streak = Mathf.PerlinNoise(x * 0.35f, 9.1f) * (0.4f + 0.6f * ly / (float)panel);
                c *= 1f - 0.22f * Mathf.Clamp01(streak * 1.8f - 0.55f);
                // Tie holes: a grid of small dark dots.
                if ((lx + 16) % 32 < 3 && (ly + 16) % 32 < 3) c *= 0.55f;
                // A shallow reveal line across the middle of each panel (lit edge above, shadow below).
                if (ly == panel / 2 || ly == panel / 2 + 1) c *= 0.7f;
                else if (ly == panel / 2 + 2) c *= 1.08f;
                // The joints between panels.
                if (lx < 3 || ly < 3) c = new Color(0.16f, 0.16f, 0.16f);
                c.a = 1f;
                px[y * s + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>A runner rug (tinted per dimension): a field of small diamonds, a darker band and a pale border along each side.</summary>
        static Texture2D MakeRugTexture()
        {
            const int s = 64;
            var tex = NewTex("RunnerRug", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                // V runs across the rug (0 and 1 are its long edges).
                float c = 0.78f;
                int fromEdge = Mathf.Min(y, s - 1 - y);
                if (fromEdge < 3) c = 0.5f;                          // a dark edge
                else if (fromEdge < 7) c = 1f;                       // a pale border stripe
                else if (fromEdge < 11) c = 0.55f;                   // a deep band
                else
                {
                    int dx = Mathf.Abs((x % 16) - 8), dy = Mathf.Abs(((y - 11) % 14) - 7);
                    if (dx + dy < 4) c = 1f;                         // diamonds down the middle
                    else if (dx + dy < 6) c = 0.62f;
                }
                c *= 0.92f + 0.12f * Mathf.PerlinNoise(x * 0.4f, y * 0.4f); // a little woven texture
                px[y * s + x] = new Color(c, c, c, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Space Station textures ----------------

        static Texture2D NewTex(string name, int w, int h, bool repeat = true) =>
            new Texture2D(w, h, TextureFormat.RGBA32, true) { name = name, wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp };

        /// <summary>Hull panels: white plates with dark seams, a bolt at each corner, and a grey band.</summary>
        static Texture2D MakePanelTexture()
        {
            const int s = 128;
            var tex = NewTex("HullPanels", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int px2 = x % 64, py2 = y % 64;
                float c = 0.95f - 0.04f * Mathf.PerlinNoise(x * 0.05f, y * 0.05f);
                if (y >= 24 && y < 34) c *= 0.78f;                         // a grey band across the panels
                if (px2 < 2 || py2 < 2) c = 0.35f;                         // seams
                else if (px2 < 3 || py2 < 3) c *= 0.82f;
                bool bolt = (px2 - 7) * (px2 - 7) + (py2 - 7) * (py2 - 7) < 5 || (px2 - 57) * (px2 - 57) + (py2 - 57) * (py2 - 57) < 5;
                if (bolt) c = 0.6f;
                px[y * s + x] = new Color(c, c, c * 1.01f, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Floor grating: dark metal with rows of slots.</summary>
        static Texture2D MakeGratingTexture()
        {
            const int s = 64;
            var tex = NewTex("Grating", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float c = 0.42f;
                int sx = x % 16, sy = y % 8;
                if (sx > 2 && sx < 14 && sy > 2 && sy < 6) c = 0.12f;      // slots
                if (x < 1 || y < 1) c = 0.28f;                              // plate edges
                c *= 0.92f + 0.12f * Mathf.PerlinNoise(x * 0.2f, y * 0.2f);
                px[y * s + x] = new Color(c, c * 1.02f, c * 1.06f, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Stars: scattered points of different brightness and tint, plus a faint band of the galaxy.</summary>
        static Texture2D MakeStarTexture()
        {
            const int w = 2048, h = 1024;
            var tex = NewTex("Stars", w, h);
            var px = new Color[w * h];
            var rng = new System.Random(2001);
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    // The Milky Way: a soft, cloudy band across the sky.
                    float band = Mathf.Exp(-Mathf.Pow((y - h * 0.5f - 90f * Mathf.Sin(x * 0.003f)) / 70f, 2f));
                    float cloud = band * Mathf.PerlinNoise(x * 0.01f, y * 0.02f) * 0.10f;
                    px[y * w + x] = new Color(cloud * 0.8f, cloud * 0.8f, cloud, 1f);
                }
            }
            for (int k = 0; k < 9000; k++)
            {
                int x = rng.Next(w), y = rng.Next(h);
                float b = Mathf.Pow((float)rng.NextDouble(), 3f) * 0.9f + 0.1f;
                float tint = (float)rng.NextDouble();
                var c = tint < 0.15f ? new Color(1f, 0.8f, 0.6f) : tint < 0.35f ? new Color(0.7f, 0.8f, 1f) : Color.white;
                px[y * w + x] = c * b;
                if (b > 0.75f) // the brightest have a little glow
                    foreach (var (dx, dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                        px[((y + dy + h) % h) * w + (x + dx + w) % w] += c * b * 0.35f;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>A planet's surface (greyscale, tinted per dimension): swirling cloud bands over oceans and land.</summary>
        static Texture2D MakePlanetTexture()
        {
            const int w = 512, h = 256;
            var tex = NewTex("Planet", w, h);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float lat = (float)y / h;
                float land = Mathf.PerlinNoise(x * 0.012f, y * 0.024f) + 0.5f * Mathf.PerlinNoise(x * 0.04f, y * 0.06f);
                float c = land > 0.95f ? 0.75f : 0.45f;                     // land is lighter than ocean
                float swirl = Mathf.PerlinNoise(x * 0.02f + Mathf.Sin(lat * 18f) * 2f, lat * 30f);
                if (swirl > 0.62f) c = Mathf.Lerp(c, 1f, (swirl - 0.62f) * 2.4f); // clouds
                if (lat < 0.07f || lat > 0.93f) c = 0.98f;                    // ice caps
                px[y * w + x] = new Color(c, c, c, 1f);
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>A console screen: a dark display with a graph line, bars and rows of readouts.</summary>
        static Texture2D MakeScreenTexture()
        {
            const int s = 64;
            var tex = NewTex("Screen", s, s, repeat: false);
            var px = new Color[s * s];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0.06f, 0.07f, 0.09f, 1f);
            void Dot(int x, int y, float b) { if (x >= 0 && x < s && y >= 0 && y < s) px[y * s + x] = new Color(b, b, b, 1f); }
            // A frame, a wavy graph, some bars and lines of "text".
            for (int i = 2; i < s - 2; i++) { Dot(i, 2, 0.6f); Dot(i, s - 3, 0.6f); Dot(2, i, 0.6f); Dot(s - 3, i, 0.6f); }
            for (int x = 5; x < 36; x++) Dot(x, 44 + Mathf.RoundToInt(6f * Mathf.Sin(x * 0.4f)), 1f);
            for (int b = 0; b < 5; b++)
                for (int y = 8; y < 14 + b * 5; y++) for (int x = 40 + b * 4; x < 42 + b * 4; x++) Dot(x, y, 0.85f);
            var rng = new System.Random(9);
            for (int row = 0; row < 4; row++)
                for (int x = 6; x < 6 + 10 + rng.Next(22); x++) if (rng.NextDouble() > 0.25) Dot(x, 10 + row * 6, 0.55f);
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Solar panel: deep blue cells in a silver grid.</summary>
        static Texture2D MakeSolarTexture()
        {
            const int s = 64;
            var tex = NewTex("Solar", s, s);
            var px = new Color[s * s];
            for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                bool line = x % 8 == 0 || y % 16 == 0;
                px[y * s + x] = line ? new Color(0.75f, 0.77f, 0.8f) : new Color(0.08f, 0.16f, 0.42f) * (0.85f + 0.3f * Mathf.PerlinNoise(x * 0.1f, y * 0.1f));
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Banded desert sandstone (Wild West walls and buttes): rows of red, rust, tan and cream, a little uneven.</summary>
        static Texture2D MakeStrataTexture()
        {
            const int w = 64, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Strata", wrapMode = TextureWrapMode.Repeat };
            Color[] bands =
            {
                new Color(0.80f, 0.42f, 0.28f), new Color(0.88f, 0.58f, 0.38f), new Color(0.70f, 0.34f, 0.24f),
                new Color(0.93f, 0.74f, 0.54f), new Color(0.78f, 0.46f, 0.30f), new Color(0.62f, 0.30f, 0.22f),
                new Color(0.90f, 0.66f, 0.46f), new Color(0.84f, 0.50f, 0.32f),
            };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // Bands of uneven thickness, their edges wavering a little across the rock.
                float v = y + 3f * Mathf.PerlinNoise(x * 0.08f, y * 0.02f) + 1.2f * Mathf.Sin(x * 0.0982f);
                int band = Mathf.FloorToInt(v / 16f + 0.4f * Mathf.Sin(Mathf.Floor(v / 16f) * 2.3f));
                var c = bands[((band % bands.Length) + bands.Length) % bands.Length];
                c *= 0.9f + 0.18f * Mathf.PerlinNoise(x * 0.3f, y * 0.3f);
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Cactus skin: green with darker vertical ribs and pale spine dots along them.</summary>
        static Texture2D MakeCactusTexture()
        {
            const int w = 64, h = 64;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "CactusRibs", wrapMode = TextureWrapMode.Repeat };
            var green = new Color(0.30f, 0.52f, 0.26f);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float rib = Mathf.Abs(Mathf.Sin(x / (float)w * Mathf.PI * 8f)); // eight ribs around
                var c = green * (0.62f + 0.48f * rib);
                if (rib > 0.97f && y % 8 == 0) c = new Color(0.92f, 0.9f, 0.78f); // spines on the rib crests
                c.a = 1f;
                px[y * w + x] = c;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Tumbleweed: a tangle of thin dry twigs on a clear background (cut out).</summary>
        static Texture2D MakeTangleTexture()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "Tangle", wrapMode = TextureWrapMode.Repeat };
            var px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(1f, 1f, 1f, 0f);
            var rng = new System.Random(5);
            for (int s = 0; s < 70; s++)
            {
                // A curving twig: a short random walk.
                float x = rng.Next(size), y = rng.Next(size), a = (float)rng.NextDouble() * Mathf.PI * 2f;
                int len = 20 + rng.Next(40);
                float shade = 0.75f + 0.35f * (float)rng.NextDouble();
                for (int k = 0; k < len; k++)
                {
                    a += ((float)rng.NextDouble() - 0.5f) * 0.5f;
                    x += Mathf.Cos(a); y += Mathf.Sin(a);
                    int ix = ((int)x % size + size) % size, iy = ((int)y % size + size) % size;
                    px[iy * size + ix] = new Color(shade, shade * 0.95f, shade * 0.85f, 1f);
                    int jx = (ix + 1) % size;
                    px[iy * size + jx] = new Color(shade * 0.85f, shade * 0.8f, shade * 0.7f, 1f);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        /// <summary>Window grid for the skyline towers: dark facade with a scatter of lit windows.</summary>
        /// <summary>A building front by day: a pale wall (the material tints it) with rows of blue-grey windows, a few with their blinds down.</summary>
        static Texture2D MakeFacadeTexture()
        {
            const int size = 64, cell = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "FacadeWindows",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
            };
            var rng = new System.Random(311);
            var px = new Color[size * size];
            for (int i = 0; i < px.Length; i++) px[i] = Color.white;
            for (int cy = 0; cy < size / cell; cy++)
            for (int cx = 0; cx < size / cell; cx++)
            {
                double roll = rng.NextDouble();
                Color glass = roll < 0.15 ? new Color(0.8f, 0.8f, 0.76f) : new Color(0.26f, 0.36f, 0.48f) * (0.8f + 0.4f * (float)rng.NextDouble());
                for (int y = 2; y < cell - 1; y++)
                for (int x = 1; x < cell - 2; x++)
                    px[(cy * cell + y) * size + cx * cell + x] = glass;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        static Texture2D MakeWindowTexture()
        {
            const int size = 64, cell = 8;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
            {
                name = "TowerWindows",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Repeat,
            };
            var rng = new System.Random(77);
            var px = new Color[size * size];
            var wall = new Color(0.02f, 0.02f, 0.03f);
            for (int i = 0; i < px.Length; i++) px[i] = wall;
            for (int cy = 0; cy < size / cell; cy++)
            for (int cx = 0; cx < size / cell; cx++)
            {
                double roll = rng.NextDouble();
                Color lit = roll < 0.30 ? new Color(1f, 0.82f, 0.55f) * (0.6f + 0.4f * (float)rng.NextDouble())   // warm
                          : roll < 0.42 ? new Color(0.55f, 0.85f, 1f) * (0.5f + 0.4f * (float)rng.NextDouble())   // cool
                          : new Color(0.05f, 0.05f, 0.07f);                                                       // dark
                for (int y = 2; y < cell - 1; y++)
                for (int x = 1; x < cell - 2; x++)
                    px[(cy * cell + y) * size + cx * cell + x] = lit;
            }
            tex.SetPixels(px);
            tex.Apply(true);
            return tex;
        }

        // ---------------- Environment: day for most skins, night for Neon City ----------------

        void CaptureDayEnvironment()
        {
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Directional) { _sun = l; break; }
            _dayAmbient = RenderSettings.ambientLight;
            _dayFog = RenderSettings.fog;
            if (_sun != null)
            {
                _daySunColor = _sun.color;
                _daySunIntensity = _sun.intensity;
                _daySunRotation = _sun.transform.rotation;
            }
            if (universes.viewCamera != null) _dayBackground = universes.viewCamera.backgroundColor;
        }

        /// <summary>Lighting for a night-time skin.</summary>
        struct NightLook
        {
            public Color ambient, fog, sun, background, playerLight;
            public float fogDensity, sunIntensity, bloom, playerIntensity, playerRange;
            public Vector3 sunAngles;
        }

        /// <summary>The current skin's night lighting, or null for the original daylight.</summary>
        NightLook? CurrentNight()
        {
            if (NeonStyle) // moonlit downtown; a street-lamp glow follows the runner
                return new NightLook
                {
                    ambient = new Color(0.26f, 0.28f, 0.40f), fog = new Color(0.05f, 0.04f, 0.12f), fogDensity = 0.012f,
                    sun = new Color(0.55f, 0.62f, 1f), sunIntensity = 0.35f, sunAngles = new Vector3(62f, 40f, 0f),
                    background = new Color(0.03f, 0.02f, 0.08f), bloom = 1.4f,
                    playerLight = new Color(1f, 0.9f, 0.78f), playerIntensity = 2.2f, playerRange = 7f,
                };
            if (HauntedStyle) // purple stop-motion dusk; a warm candle glow around the runner
                return new NightLook
                {
                    ambient = new Color(0.44f, 0.39f, 0.58f), fog = new Color(0.12f, 0.09f, 0.20f), fogDensity = 0.011f,
                    sun = new Color(0.66f, 0.70f, 1f), sunIntensity = 0.7f, sunAngles = new Vector3(55f, -35f, 0f),
                    background = new Color(0.09f, 0.06f, 0.15f), bloom = 0.8f,
                    playerLight = new Color(1f, 0.78f, 0.52f), playerIntensity = 1.8f, playerRange = 6.5f,
                };
            if (WispStyle) // misty moonlit forest; a soft cool glow around the runner
                return new NightLook
                {
                    ambient = new Color(0.34f, 0.42f, 0.50f), fog = new Color(0.06f, 0.12f, 0.14f), fogDensity = 0.013f,
                    sun = new Color(0.62f, 0.78f, 1f), sunIntensity = 0.75f, sunAngles = new Vector3(52f, 120f, 0f),
                    background = new Color(0.03f, 0.06f, 0.09f), bloom = 1.2f,
                    playerLight = new Color(0.72f, 0.88f, 1f), playerIntensity = 1.4f, playerRange = 6f,
                };
            if (EnchantedStyle) // golden fairy-tale dusk: lilac haze, warm low sun, a soft glow around the runner
                return new NightLook
                {
                    ambient = new Color(0.80f, 0.72f, 0.84f), fog = new Color(0.62f, 0.50f, 0.66f), fogDensity = 0.007f,
                    sun = new Color(1f, 0.84f, 0.64f), sunIntensity = 1.6f, sunAngles = new Vector3(42f, -55f, 0f),
                    background = new Color(0.56f, 0.44f, 0.62f), bloom = 0.6f,
                    playerLight = new Color(1f, 0.88f, 0.96f), playerIntensity = 1.2f, playerRange = 5.5f,
                };
            if (RacewayStyle) // race day: bright sun, blue sky, a light haze
                return new NightLook
                {
                    ambient = new Color(0.78f, 0.8f, 0.88f), fog = new Color(0.72f, 0.82f, 0.95f), fogDensity = 0.003f,
                    sun = new Color(1f, 0.97f, 0.9f), sunIntensity = 1.6f, sunAngles = new Vector3(52f, 35f, 0f),
                    background = new Color(0.45f, 0.66f, 0.95f), bloom = 0.3f,
                    playerLight = new Color(1f, 0.95f, 0.9f), playerIntensity = 0.4f, playerRange = 4f,
                };
            if (HydroStyle) // race day on the lake: bright sun, a deep blue sky, sparkling water, a light haze
                return new NightLook
                {
                    ambient = new Color(0.74f, 0.8f, 0.9f), fog = new Color(0.7f, 0.82f, 0.95f), fogDensity = 0.0035f,
                    sun = new Color(1f, 0.97f, 0.9f), sunIntensity = 1.6f, sunAngles = new Vector3(48f, -30f, 0f),
                    background = new Color(0.4f, 0.64f, 0.95f), bloom = 0.45f,
                    playerLight = new Color(1f, 0.97f, 0.92f), playerIntensity = 0.4f, playerRange = 4f,
                };
            if (ConstructionStyle) // a bright, dusty working day: strong sun, a pale blue sky, a hazy dust in the air
                return new NightLook
                {
                    ambient = new Color(0.8f, 0.78f, 0.74f), fog = new Color(0.82f, 0.78f, 0.7f), fogDensity = 0.004f,
                    sun = new Color(1f, 0.95f, 0.85f), sunIntensity = 1.6f, sunAngles = new Vector3(50f, 25f, 0f),
                    background = new Color(0.55f, 0.72f, 0.92f), bloom = 0.4f,
                    playerLight = new Color(1f, 0.95f, 0.88f), playerIntensity = 0.4f, playerRange = 4f,
                };
            if (MuertosStyle) // the night of the dead: a deep violet sky, a purple haze, candlelight everywhere, a warm marigold glow round the runner
                return new NightLook
                {
                    ambient = new Color(0.46f, 0.38f, 0.56f), fog = new Color(0.16f, 0.08f, 0.24f), fogDensity = 0.006f,
                    sun = new Color(0.7f, 0.66f, 1f), sunIntensity = 0.7f, sunAngles = new Vector3(52f, 30f, 0f),
                    background = new Color(0.1f, 0.05f, 0.18f), bloom = 1.3f,
                    playerLight = new Color(1f, 0.66f, 0.32f), playerIntensity = 1.8f, playerRange = 6.5f,
                };
            if (GreatWallStyle) // a golden evening in the hills: warm low sun, a soft blue-green mist, lanterns glowing
                return new NightLook
                {
                    ambient = new Color(0.72f, 0.68f, 0.66f), fog = new Color(0.62f, 0.66f, 0.66f), fogDensity = 0.0045f,
                    sun = new Color(1f, 0.84f, 0.62f), sunIntensity = 1.35f, sunAngles = new Vector3(34f, -50f, 0f),
                    background = new Color(0.6f, 0.62f, 0.66f), bloom = 0.7f,
                    playerLight = new Color(1f, 0.82f, 0.6f), playerIntensity = 0.9f, playerRange = 5f,
                };
            if (LabyrinthStyle) // dusk over Crete: a low amber sun, a violet-rose sky, a warm torch glow carried through the halls
                return new NightLook
                {
                    ambient = new Color(0.66f, 0.56f, 0.56f), fog = new Color(0.52f, 0.36f, 0.36f), fogDensity = 0.006f,
                    sun = new Color(1f, 0.74f, 0.5f), sunIntensity = 1.25f, sunAngles = new Vector3(30f, -60f, 0f),
                    background = new Color(0.46f, 0.32f, 0.42f), bloom = 0.8f,
                    playerLight = new Color(1f, 0.72f, 0.45f), playerIntensity = 1.3f, playerRange = 5.5f,
                };
            if (PitchStyle) // match day: a bright summer afternoon, a clear blue sky, crisp light for the cel-shading
                return new NightLook
                {
                    ambient = new Color(0.82f, 0.85f, 0.92f), fog = new Color(0.74f, 0.84f, 0.96f), fogDensity = 0.0025f,
                    sun = new Color(1f, 0.96f, 0.88f), sunIntensity = 1.5f, sunAngles = new Vector3(50f, -35f, 0f),
                    background = new Color(0.42f, 0.66f, 0.96f), bloom = 0.35f,
                    playerLight = new Color(1f, 0.96f, 0.9f), playerIntensity = 0.3f, playerRange = 4f,
                };
            if (ColosseumStyle) // games day in Rome: a hot afternoon sun, a deep blue sky, a warm dusty haze
                return new NightLook
                {
                    ambient = new Color(0.8f, 0.75f, 0.68f), fog = new Color(0.86f, 0.8f, 0.68f), fogDensity = 0.0035f,
                    sun = new Color(1f, 0.92f, 0.76f), sunIntensity = 1.6f, sunAngles = new Vector3(46f, -40f, 0f),
                    background = new Color(0.46f, 0.66f, 0.94f), bloom = 0.45f,
                    playerLight = new Color(1f, 0.92f, 0.8f), playerIntensity = 0.4f, playerRange = 4f,
                };
            if (BattleStyle) // a grim, overcast day over the battlefield: flat grey light, a brown haze of smoke and dust
                return new NightLook
                {
                    ambient = new Color(0.58f, 0.56f, 0.52f), fog = new Color(0.46f, 0.43f, 0.38f), fogDensity = 0.011f,
                    sun = new Color(1f, 0.88f, 0.72f), sunIntensity = 0.95f, sunAngles = new Vector3(36f, 120f, 0f),
                    background = new Color(0.44f, 0.42f, 0.38f), bloom = 0.3f,
                    playerLight = new Color(1f, 0.92f, 0.8f), playerIntensity = 0.5f, playerRange = 4f,
                };
            if (AlienStyle) // dusk on another world: violet sky and haze, a teal-green sun, everything alive glowing
                return new NightLook
                {
                    ambient = new Color(0.46f, 0.40f, 0.58f), fog = new Color(0.16f, 0.09f, 0.24f), fogDensity = 0.008f,
                    sun = new Color(0.62f, 1f, 0.88f), sunIntensity = 0.85f, sunAngles = new Vector3(38f, -70f, 0f),
                    background = new Color(0.12f, 0.06f, 0.2f), bloom = 1.2f,
                    playerLight = new Color(0.75f, 1f, 0.92f), playerIntensity = 1.2f, playerRange = 6f,
                };
            if (PrisonStyle) // lights-out in the cell block: cold moonlight, a teal-grey haze, harsh fluorescent light over the runner
                return new NightLook
                {
                    ambient = new Color(0.36f, 0.40f, 0.44f), fog = new Color(0.05f, 0.07f, 0.08f), fogDensity = 0.010f,
                    sun = new Color(0.66f, 0.76f, 0.95f), sunIntensity = 0.6f, sunAngles = new Vector3(55f, 20f, 0f),
                    background = new Color(0.02f, 0.03f, 0.04f), bloom = 0.9f,
                    playerLight = new Color(0.86f, 0.95f, 1f), playerIntensity = 1.7f, playerRange = 6.5f,
                };
            if (VampiricStyle) // a castle at midnight: cold moonlight, a crimson haze, a candle carried through the halls
                return new NightLook
                {
                    ambient = new Color(0.40f, 0.33f, 0.44f), fog = new Color(0.09f, 0.03f, 0.07f), fogDensity = 0.009f,
                    sun = new Color(0.62f, 0.68f, 0.95f), sunIntensity = 0.65f, sunAngles = new Vector3(48f, 150f, 0f),
                    background = new Color(0.05f, 0.02f, 0.07f), bloom = 1.0f,
                    playerLight = new Color(1f, 0.68f, 0.42f), playerIntensity = 1.9f, playerRange = 6.5f,
                };
            if (SpaceStyle) // deep space: black sky, hard white starlight, cool station lighting
                return new NightLook
                {
                    ambient = new Color(0.52f, 0.56f, 0.66f), fog = new Color(0.0f, 0.0f, 0.01f), fogDensity = 0.0004f,
                    sun = new Color(1f, 0.98f, 0.95f), sunIntensity = 1.5f, sunAngles = new Vector3(42f, -125f, 0f),
                    background = new Color(0.004f, 0.005f, 0.014f), bloom = 1.1f,
                    playerLight = new Color(0.82f, 0.9f, 1f), playerIntensity = 1.4f, playerRange = 6f,
                };
            if (WesternStyle) // late afternoon in the desert: hot golden sun, dusty haze, a warm sky
                return new NightLook
                {
                    ambient = new Color(0.86f, 0.74f, 0.64f), fog = new Color(0.94f, 0.76f, 0.58f), fogDensity = 0.0045f,
                    sun = new Color(1f, 0.86f, 0.66f), sunIntensity = 1.7f, sunAngles = new Vector3(34f, 65f, 0f),
                    background = new Color(0.96f, 0.72f, 0.48f), bloom = 0.35f,
                    playerLight = new Color(1f, 0.9f, 0.75f), playerIntensity = 0.6f, playerRange = 4f,
                };
            return null;
        }

        /// <summary>
        /// Night lighting (moonlight, dark sky, fog, bloom, a light that follows the runner) for the
        /// night-time skins (see <see cref="CurrentNight"/>); the original day otherwise.
        /// </summary>
        void ApplyEnvironment()
        {
            var look = CurrentNight();
            bool night = look.HasValue;
            var n = look.GetValueOrDefault();
            var cam = universes.viewCamera;

            RenderSettings.ambientLight = night ? n.ambient : _dayAmbient;
            GameSettings.SetEvenShadows(PitchStyle);

            // At night a soft overhead light follows the runner, like walking under street lamps,
            // so the player (and the street around them) stays readable.
            if (night && _playerLight == null)
            {
                var go = new GameObject("StreetLight (follows player)");
                go.transform.SetParent(mover.transform, false);
                go.transform.localPosition = new Vector3(0f, 3.4f, -0.6f);
                _playerLight = go.AddComponent<Light>();
                _playerLight.type = LightType.Point;
                _playerLight.color = new Color(1f, 0.9f, 0.78f);
                _playerLight.intensity = 2.2f;
                _playerLight.range = 7f;
                _playerLight.shadows = LightShadows.None;
            }
            if (_playerLight != null)
            {
                _playerLight.enabled = night;
                if (night)
                {
                    _playerLight.color = n.playerLight;
                    _playerLight.intensity = n.playerIntensity;
                    _playerLight.range = n.playerRange;
                }
            }
            RenderSettings.fog = night || _dayFog;
            if (night)
            {
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = n.fog;
                RenderSettings.fogDensity = n.fogDensity;
            }
            if (_sun != null)
            {
                _sun.color = night ? n.sun : _daySunColor;
                _sun.intensity = night ? n.sunIntensity : _daySunIntensity;
                _sun.transform.rotation = night ? Quaternion.Euler(n.sunAngles) : _daySunRotation;
                // The Pitch: thin poles and tripods all over a bright open field. Its shadows are one softness
                // all round the runner, and no bias eats the thin ones away (see GameSettings.EvenShadows).
                var sunData = UnityEngine.Rendering.Universal.LightExtensions.GetUniversalAdditionalLightData(_sun);
                sunData.usePipelineSettings = !PitchStyle;
                _sun.shadowNormalBias = PitchStyle ? 0f : 0.4f;
                _sun.shadowBias = PitchStyle ? 0.4f : 0.05f;
            }
            if (cam != null)
            {
                cam.backgroundColor = night ? n.background : _dayBackground;
                // Bloom makes the neon glow; only switched on at night so other skins look as before.
                var data = UnityEngine.Rendering.Universal.CameraExtensions.GetUniversalAdditionalCameraData(cam);
                if (data != null) data.renderPostProcessing = night;
            }

            if (night && _nightVolume == null) _nightVolume = CreateNightVolume();
            if (_nightVolume != null) _nightVolume.weight = night ? 1f : 0f;
            if (_bloom != null && night) _bloom.intensity.Override(n.bloom);
        }

        UnityEngine.Rendering.Volume CreateNightVolume()
        {
            var go = new GameObject("NightPostFX");
            go.transform.SetParent(transform, false);
            var volume = go.AddComponent<UnityEngine.Rendering.Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            var profile = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
            bloom.intensity.Override(1.4f);
            bloom.threshold.Override(0.85f);
            bloom.scatter.Override(0.72f);
            _bloom = bloom;
            var vignette = profile.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vignette.intensity.Override(0.32f);
            vignette.smoothness.Override(0.5f);
            volume.sharedProfile = profile;
            return volume;
        }

        static void Wash(Material m, Color a, Color b, Color accent, Color shadow, Color ink)
        {
            a.a = b.a = accent.a = shadow.a = ink.a = 1f;
            m.SetColor("_ColorA", a);
            m.SetColor("_ColorB", b);
            m.SetColor("_AccentColor", accent);
            m.SetColor("_ShadowColor", shadow);
            m.SetColor("_InkColor", ink);
        }

        /// <summary>(Re)build every universe's geometry from its current maze and the chosen skin.</summary>
        /// <summary>How long the last rebuild's stages took (for checking performance).</summary>
        public string LastBuildTiming { get; private set; } = "";

        // Building is per dimension: the one on screen is built at once, the others one per frame
        // after (see Update), and any not built yet is built on the spot before it's shown (see
        // UniverseManager.BeforeShow). A skin change then costs about one dimension's build, not nine.
        bool[] _built;
        List<Mesh>[] _builtMeshes;
        GameObject[] _wallColliders;
        MazeLayout[] _wallCollidersFor;
        bool _buildPending;
        bool _hookedBuild;
        const string WallCollidersName = "WallColliders";

        void BuildGeometry()
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            int count = universes.universes.Length;
            if (_built == null || _built.Length != count)
            {
                _built = new bool[count];
                _builtMeshes = new List<Mesh>[count];
                _wallColliders = new GameObject[count];
                _wallCollidersFor = new MazeLayout[count];
            }
            if (!_hookedBuild) { universes.BeforeShow += EnsureBuilt; _hookedBuild = true; }
            MazeGeometry.ReleaseGeneratedMeshes(); // (anything made outside a dimension's build)
            ClayKit.ShapePeriod = cellSize * 8f;

            // Clear every dimension now (so none shows the old skin), keeping the wall colliders.
            for (int i = 0; i < count; i++) ClearUniverse(i);
            ClayKit.NewMaze();

            // The dimension on screen first; the rest follow, one per frame.
            int current = System.Array.IndexOf(universes.universes, universes.CurrentUniverse);
            if (current < 0) current = 0;
            long first = BuildUniverse(current);
            _buildPending = true;
            LastBuildTiming = $"shown dimension {first} ms (total {clock.ElapsedMilliseconds} ms); the others build over the next frames";
        }

        /// <summary>Remove a dimension's skin geometry and free its meshes (its wall colliders stay while its maze does).</summary>
        void ClearUniverse(int i)
        {
            var u = universes.universes[i];
            _built[i] = false;
            for (int c = u.root.transform.childCount - 1; c >= 0; c--)
            {
                var child = u.root.transform.GetChild(c).gameObject;
                if (child == _wallColliders[i]) continue;
                Destroy(child);
            }
            if (_builtMeshes[i] != null)
            {
                foreach (var m in _builtMeshes[i]) if (m != null) Destroy(m);
                _builtMeshes[i] = null;
            }
        }

        /// <summary>Build a dimension now if it isn't built yet (before it's shown).</summary>
        void EnsureBuilt(int i)
        {
            if (_built == null || i < 0 || i >= _built.Length || _built[i]) return;
            BuildUniverse(i);
        }

        /// <summary>Build the next dimension still waiting (one per frame, so no single frame takes long).</summary>
        void BuildNextPending()
        {
            if (!_buildPending || _built == null) return;
            for (int i = 0; i < _built.Length; i++)
            {
                if (_built[i] || universes.universes[i].maze == null) continue;
                BuildUniverse(i);
                return;
            }
            _buildPending = false;
        }

        /// <summary>Have all dimensions in play been built (for tests and timing)?</summary>
        public bool AllDimensionsBuilt
        {
            get
            {
                if (_built == null) return true;
                for (int i = 0; i < _built.Length; i++) if (!_built[i] && universes.universes[i].maze != null) return false;
                return true;
            }
        }

        /// <summary>Build every dimension still waiting, now (for tests and timing).</summary>
        public void BuildAllNow()
        {
            if (_built == null) return;
            for (int i = 0; i < _built.Length; i++) EnsureBuilt(i);
        }

        /// <summary>Build one dimension's geometry for the current skin. Returns the milliseconds it took.</summary>
        long BuildUniverse(int i)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var u = universes.universes[i];
            _built[i] = true;
            if (u.maze == null)
            {
                if (_wallColliders[i] != null) { Destroy(_wallColliders[i]); _wallColliders[i] = null; _wallCollidersFor[i] = null; }
                return 0;
            }
            // Leftovers from an earlier build of this dimension (a skin change that arrived mid-way).
            ClearUniverse(i);
            _built[i] = true;

            bool newColliders = _wallCollidersFor[i] != u.maze || _wallColliders[i] == null;
            if (newColliders) MazeGeometry.RecordWallBoxes();

            var holder = new GameObject("Maze").transform;
            holder.SetParent(u.root.transform, false);
            // Clay shapes outside the walls (tombstones and the like) are worked out in parallel at the end.
            ClayKit.BeginDeferred();
            try
            {
                // Decorations and walls go into a few combined meshes rather than thousands of objects (fast to switch skins).
                MazeGeometry.BeginDecorBatch();
                if (CastleStyle) MazeGeometry.BuildCastle(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (NeonStyle) MazeGeometry.BuildNeon(holder, u.maze, _skins[i], wallHeight, wallThickness, _towerBlock);
                else if (HauntedStyle) MazeGeometry.BuildHaunted(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (WispStyle) MazeGeometry.BuildWoods(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (EnchantedStyle) MazeGeometry.BuildEnchanted(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (WesternStyle) MazeGeometry.BuildWestern(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (SpaceStyle) MazeGeometry.BuildSpace(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (VampiricStyle) MazeGeometry.BuildVampiric(holder, u.maze, _skins[i], wallHeight, wallThickness, _flame);
                else if (RacewayStyle) MazeGeometry.BuildRaceway(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (PrisonStyle) MazeGeometry.BuildPrison(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (AlienStyle) MazeGeometry.BuildAlien(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (BattleStyle) MazeGeometry.BuildBattlefield(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (HydroStyle) MazeGeometry.BuildHydro(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (ColosseumStyle) MazeGeometry.BuildColosseum(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (ConstructionStyle) MazeGeometry.BuildConstruction(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (PitchStyle) MazeGeometry.BuildPitch(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (LabyrinthStyle) MazeGeometry.BuildLabyrinth(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (GreatWallStyle) MazeGeometry.BuildGreatWall(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else if (MuertosStyle) MazeGeometry.BuildMuertos(holder, u.maze, _skins[i], wallHeight, wallThickness);
                else MazeGeometry.BuildPlain(holder, u.maze, _skins[i], wallHeight, wallThickness);
                MazeGeometry.EndDecorBatch(holder);
            }
            finally
            {
                ClayKit.EndDeferred(); // (always: an error mid-build must not leave boxes unbuilt)
                var boxes = MazeGeometry.TakeWallBoxes();
                if (newColliders && boxes != null) MakeWallColliders(i, boxes);
                _builtMeshes[i] = MazeGeometry.TakeGeneratedMeshes();
            }

            SetLayerRecursive(holder.gameObject, u.layer);
            if (CastleStyle) MazeGeometry.AddCastleCountryside(u.root.transform, u.maze, _skins[i], u.layer);
            if (WesternStyle) MazeGeometry.AddRollingTumbleweeds(u.root.transform, u.maze, _skins[i], u.layer);
            if (VampiricStyle) MazeGeometry.AddBats(u.root.transform, u.maze, _skins[i], u.layer);
            if (PrisonStyle && _skins[i].prisonBeam != null) MazeGeometry.AddSearchlights(u.root.transform, u.maze, _skins[i], u.layer);
            if (ColosseumStyle) MazeGeometry.AddArena(u.root.transform, u.maze, _skins[i], u.layer);
            if (RacewayStyle) MazeGeometry.AddRaceCrowd(u.root.transform, u.maze, _skins[i], u.layer);
            if (PitchStyle) MazeGeometry.AddPitchStadium(u.root.transform, u.maze, _skins[i], u.layer);
            if (GreatWallStyle) MazeGeometry.AddPandas(u.root.transform, u.maze, _skins[i], u.layer);
            if (WispStyle) MazeGeometry.AddWoodsOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (HauntedStyle) MazeGeometry.AddHauntedOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (EnchantedStyle) MazeGeometry.AddEnchantedOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (WesternStyle) MazeGeometry.AddWesternOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (SpaceStyle) MazeGeometry.AddSpaceOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (VampiricStyle) MazeGeometry.AddVampiricOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (RacewayStyle) MazeGeometry.AddRacewayOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (HydroStyle) MazeGeometry.AddHydroOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (PrisonStyle) MazeGeometry.AddPrisonOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (BattleStyle) MazeGeometry.AddBattleOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (ConstructionStyle) MazeGeometry.AddConstructionOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (LabyrinthStyle) MazeGeometry.AddLabyrinthOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (AlienStyle) MazeGeometry.AddAlienOutskirts(u.root.transform, u.maze, _skins[i], u.layer);
            if (MuertosStyle) MazeGeometry.AddSpiritRealm(u.root.transform, u.maze, _skins[i], u.layer);
            return clock.ElapsedMilliseconds;
        }

        /// <summary>
        /// One object of box colliders for a dimension's walls and piers (the camera's wall check
        /// uses them). They depend only on the maze, so a skin change keeps them.
        /// </summary>
        void MakeWallColliders(int i, List<(Vector3 centre, Vector3 size)> boxes)
        {
            var u = universes.universes[i];
            if (_wallColliders[i] != null) Destroy(_wallColliders[i]);
            var go = new GameObject(WallCollidersName);
            go.layer = u.layer;
            go.transform.SetParent(u.root.transform, false);
            foreach (var (centre, size) in boxes)
            {
                var col = go.AddComponent<BoxCollider>();
                col.center = centre;
                col.size = size;
            }
            _wallColliders[i] = go;
            _wallCollidersFor[i] = u.maze;
        }

        /// <summary>A fresh random maze number (1-999999).</summary>
        public static int NewSeed() => SeedCode.NewMazeNumber();

        void CreateMarkers()
        {
            var root = new GameObject("StartAndGoal").transform;
            root.SetParent(transform, false);

            _startPad = Marker("StartPad", PrimitiveType.Cylinder, root, startMaterial, new Vector3(2.2f, 0.02f, 2.2f));
            _goalPad = Marker("GoalPad", PrimitiveType.Cylinder, root, goalMaterial, new Vector3(2.2f, 0.02f, 2.2f));
            // A floating gem above the wall tops marks the goal from anywhere.
            _gem = Marker("GoalGem", PrimitiveType.Cube, root, goalMaterial, Vector3.one * 0.9f);
            _gem.rotation = Quaternion.Euler(45f, 0f, 45f);
            goal.beaconGem = _gem;

            CreateLock(root);
        }

        // ---------------- Locked modes: plasma field and key ----------------

        static readonly Color PlasmaColor = new Color(0.35f, 0.85f, 1f);
        Transform _plasmaField, _key;

        /// <summary>
        /// The plasma field that seals the goal tile (two glowing shells and a light; its pivot is on
        /// the floor so it can sink away) and the floating key that lowers it. Both are hidden unless
        /// the run uses Locked rules. Visible in every dimension.
        /// </summary>
        void CreateLock(Transform root)
        {
            var outer = new Material(auraShader) { name = "PlasmaOuter" };
            outer.SetColor("_Color", PlasmaColor);
            outer.SetFloat("_Intensity", 1f);
            outer.SetFloat("_Falloff", 1.4f);
            var inner = new Material(auraShader) { name = "PlasmaInner" };
            inner.SetColor("_Color", Color.Lerp(PlasmaColor, Color.white, 0.4f));
            inner.SetFloat("_Intensity", 0.7f);
            inner.SetFloat("_Falloff", 3.5f);

            _plasmaField = new GameObject("PlasmaField").transform;
            _plasmaField.SetParent(root, false);
            var shell = Marker("PlasmaShell", PrimitiveType.Cylinder, _plasmaField, outer, new Vector3(2.75f, wallHeight * 0.55f, 2.75f));
            shell.localPosition = new Vector3(0f, wallHeight * 0.55f, 0f);
            var core = Marker("PlasmaCore", PrimitiveType.Cylinder, _plasmaField, inner, new Vector3(2.5f, wallHeight * 0.5f, 2.5f));
            core.localPosition = new Vector3(0f, wallHeight * 0.5f, 0f);
            foreach (var r in _plasmaField.GetComponentsInChildren<MeshRenderer>())
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var light = new GameObject("PlasmaLight").AddComponent<Light>();
            light.transform.SetParent(_plasmaField, false);
            light.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            light.type = LightType.Point;
            light.color = PlasmaColor;
            light.intensity = 2f;
            light.range = 5f;
            light.shadows = LightShadows.None;

            // Key: a glowing cyan key (bow, shaft, two teeth), tilted so it reads from above as it spins.
            var keyGlow = new Material(litShader) { name = "KeyGlow" };
            keyGlow.SetColor("_BaseColor", PlasmaColor * 0.6f);
            keyGlow.EnableKeyword("_EMISSION");
            keyGlow.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            keyGlow.SetColor("_EmissionColor", PlasmaColor * 2.2f);
            _key = new GameObject("Key").transform;
            _key.SetParent(root, false);
            var shape = new GameObject("KeyShape").transform;
            shape.SetParent(_key, false);
            shape.localRotation = Quaternion.Euler(60f, 0f, 0f);
            shape.localScale = Vector3.one * 1.4f;
            var bow = Marker("Bow", PrimitiveType.Cylinder, shape, keyGlow, new Vector3(0.45f, 0.05f, 0.45f));
            bow.localPosition = new Vector3(-0.4f, 0f, 0f);
            bow.localRotation = Quaternion.Euler(90f, 0f, 0f);
            Marker("Shaft", PrimitiveType.Cube, shape, keyGlow, new Vector3(0.7f, 0.1f, 0.1f)).localPosition = new Vector3(0.12f, 0f, 0f);
            Marker("Tooth", PrimitiveType.Cube, shape, keyGlow, new Vector3(0.09f, 0.2f, 0.1f)).localPosition = new Vector3(0.32f, -0.13f, 0f);
            Marker("Tooth", PrimitiveType.Cube, shape, keyGlow, new Vector3(0.09f, 0.14f, 0.1f)).localPosition = new Vector3(0.45f, -0.1f, 0f);
            var keyLight = new GameObject("KeyLight").AddComponent<Light>();
            keyLight.transform.SetParent(_key, false);
            keyLight.type = LightType.Point;
            keyLight.color = PlasmaColor;
            keyLight.intensity = 1.2f;
            keyLight.range = 3f;
            keyLight.shadows = LightShadows.None;

            goal.plasmaField = _plasmaField;
            goal.plasmaMaterial = outer;
            goal.keyObject = _key;
            _plasmaField.gameObject.SetActive(false);
            _key.gameObject.SetActive(false);
        }

        static Transform Marker(string name, PrimitiveType type, Transform parent, Material mat, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go.transform;
        }

        /// <summary>Open rooms inside the maze (small areas with no inner walls). Off for now.</summary>
        public static int RoomsFor(MazeShape shape, int size) => 0;

        /// <summary>
        /// Rebuild the exact maze a seed code describes (its size, difficulty, dimensions, shape
        /// and maze number). The play mode stays whatever <see cref="CurrentMode"/> is. False if
        /// the code isn't valid or needs more dimensions than this scene has.
        /// </summary>
        public bool GenerateFromCode(long code)
        {
            if (!SeedCode.TryDecode(code, out var size, out var difficulty, out int dims, out var shape, out int number)) return false;
            if (dims > MaxDimensionsAvailable) return false;
            return Generate(size, difficulty, number, shape, dims);
        }

        /// <summary>
        /// Build a brand-new puzzle and put the player at its start. <paramref name="seed"/> is the
        /// maze number (1-999999); <paramref name="dimensions"/> defaults to <see cref="DimensionCount"/>.
        /// A shape other than Square cuts the maze to that outline. The same settings and maze
        /// number always build the same maze (see <see cref="CurrentSeedCode"/>).
        /// </summary>
        public bool Generate(MazeSizeOption size, MazeDifficulty difficulty, int seed, MazeShape shape = MazeShape.Square, int dimensions = -1)
        {
            int n = (int)size;
            seed = Mathf.Clamp(seed, 1, SeedCode.MazeNumberLimit - 1);
            // Only GenerateChallenge builds a challenge maze; any other new maze is an ordinary one.
            var challenge = _pendingChallenge;
            _pendingChallenge = null;
            ActiveChallenge = challenge;
            var arcade = _pendingArcade;
            _pendingArcade = ArcadeMode.None;
            CurrentArcade = arcade;
            int count = Mathf.Clamp(dimensions > 0 ? dimensions : DimensionCount, 1, universes.universes.Length);
            var p = Preset(difficulty, n);
            var mask = MazeShapes.Mask(shape, n);
            int rooms = RoomsFor(shape, n);
            float holes = arcade == ArcadeMode.Coins ? HoleFraction(MazeDifficulty.Master) : HoleFraction(difficulty);
            var puzzle = MazePuzzle.Generate(n, cellSize, seed, count,
                p.segments, p.openings, p.variations, p.minShifts, attempts: 30, holeFraction: holes,
                shapeMask: mask, rooms: rooms, separateMazes: arcade != ArcadeMode.None, arcadeOpenness: ArcadeOpenness(difficulty),
                // Collapse: small walled areas and a goal that takes 4 / 6 / 8 shifts (Normal / Hard / Expert) to reach.
                arcadeMinShifts: arcade == ArcadeMode.Collapse ? CollapseShifts(difficulty) : 0,
                arcadeCellsPerArea: arcade == ArcadeMode.Collapse ? CollapseCellsPerArea(difficulty) : 0);
            if (puzzle == null)
            {
                LastReport = challenge != null ? $"Could not generate the {challenge.kind} challenge maze (try {size} {difficulty} {shape})."
                    : $"Could not generate a {size} {difficulty} {shape} maze from seed {seed}.";
                Debug.LogWarning("[Lenticular] " + LastReport);
                return false;
            }

            // Thin Ice and Trails: an open arena, no inner walls in any dimension.
            if (arcade == ArcadeMode.ThinIce || arcade == ArcadeMode.Trails)
                foreach (var layout in puzzle.layouts) layout.OpenAll();

            // The first 'count' dimensions get a maze; the rest are emptied and hidden.
            for (int i = 0; i < universes.universes.Length; i++)
                universes.universes[i].maze = i < count ? puzzle.layouts[i] : null;
            universes.ActiveCount = count;
            CurrentShape = shape;
            // The code records the maze number asked for (not the generator's internal attempt), so
            // building from it again repeats every step and gives the identical maze. (Set before the
            // goal restarts, so the new run's anticheat watch starts from this seed.)
            CurrentMazeNumber = seed;
            CurrentSeedCode = SeedCode.Encode(size, difficulty, count, shape, seed);
            BuildGeometry();
            // A new maze builds every dimension now: a run never starts with frames spent building
            // in the background (only a skin change spreads the work over the following frames).
            BuildAllNow();

            // Start and goal markers (Default layer: visible in every universe).
            var maze0 = puzzle.layouts[0];
            _startPad.position = maze0.CellCenter(puzzle.start) + new Vector3(0f, 0.02f, 0f);
            _goalPad.position = maze0.CellCenter(puzzle.end) + new Vector3(0f, 0.02f, 0f);
            _gem.position = maze0.CellCenter(puzzle.end) + new Vector3(0f, 4.6f, 0f);

            // Face an open side of the start cell (north if possible).
            var facing = Cardinal.North;
            foreach (var d in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                if (maze0.CanMove(puzzle.start, d)) { facing = d; break; }
            mover.startCell = puzzle.start;
            mover.startFacing = facing;

            goal.startCell = puzzle.start;
            goal.endCell = puzzle.end;
            goal.startFacing = facing;
            goal.startUniverse = 0;
            goal.minShifts = puzzle.minShifts;
            goal.noGoal = false;          // (an arcade mode turns these off again: UseArcadeStart)
            goal.barrierUp = false;
            SetGoalMarkersShown(true);

            // Locked rules: a plasma field seals the goal; the key is placed as a detour.
            goal.locked = LockedRules;
            if (goal.locked)
            {
                var key = MazePuzzle.PlaceKey(puzzle.layouts, puzzle.start, puzzle.end, puzzle.seedUsed);
                goal.keyCell = key;
                _key.position = maze0.CellCenter(key) + new Vector3(0f, 1.5f, 0f);
                _plasmaField.position = maze0.CellCenter(puzzle.end);
                int withKey = MazePuzzle.MinShiftsWithKey(puzzle.layouts, puzzle.start, key, puzzle.end, 0);
                if (withKey >= 0) goal.minShifts = withKey;
            }
            goal.Restart();

            if (hud != null) hud.RefreshMaps();

            CurrentSize = size;
            CurrentDifficulty = difficulty;
            CurrentMinShifts = goal.minShifts;
            TargetShifts = p.minShifts;
            // (A challenge maze's seed stays out of the log: the log file is on the player's PC.)
            LastReport = $"{size} {n}x{n} {shape} · {count} dimensions · {difficulty} · {(challenge != null ? $"{challenge.kind} challenge" : $"seed {CurrentSeedCode}")} · base path {puzzle.pathEdges} steps · " +
                         $"fewest jumps {puzzle.minShifts} (target {p.minShifts})";
            Debug.Log("[Lenticular] New maze: " + LastReport);
            // For crash reports: what was being played.
            CrashReports.Note("maze", LastReport);
            CrashReports.Note("mode", $"{CurrentMode}{(CurrentArcade != ArcadeMode.None ? " · " + CurrentArcade : "")}{(MultiplayerSession.InMatch ? " · online" : "")}");
            CrashReports.Note("skin", $"maze {MazeSkinIndex}, runner {RunnerIndex}, palette {PaletteIndex}");
            return true;
        }

        static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform child in go.transform) SetLayerRecursive(child.gameObject, layer);
        }

        // ---------------- New Maze menu (N) ----------------

        void Update()
        {
            // Enter confirms the menu (a fixed UI key); the New Maze key is rebindable.
            // The pause/back key (Esc by default) is handled by TitleScreen so one press never does two things.
            var kb = Keyboard.current;
            bool enter = kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed);
            bool enterPressed = enter && !_enterWasDown;
            _enterWasDown = enter;
            BuildNextPending(); // the dimensions not on screen, one per frame after a rebuild
            FlickerCandles();
            PulseWoodsGlow();
            TwinkleFireflies();
            RippleWater();
            if (TitleScreen.Blocking || MultiplayerSession.InMatch || Tutorial.Active) return; // no New Maze menu during an online race or the tutorial
            if (SecretSeed) return; // nor in a Daily or Monthly challenge (Home leaves it)

            if (!ReplayViewer.Active && KeyBindings.WasPressed(GameAction.NewMaze)) SetMenu(!_menuOpen);   // (the replay viewer uses A itself)
            if (_menuOpen && enterPressed) GenerateFromMenu();
        }

        /// <summary>Haunted House candles flicker in steps, 12 times a second, like stop-motion frames.</summary>
        void FlickerCandles()
        {
            if (!(HauntedStyle || VampiricStyle) || _flame == null) return; // (the castle's candles flicker too)
            int step = Mathf.FloorToInt(Time.time * 12f);
            if (step == _flickerStep) return;
            _flickerStep = step;
            float f = 0.7f + 0.55f * Mathf.PerlinNoise(step * 0.37f, 0.5f);
            _flame.SetColor("_EmissionColor", FlameColor * (2.2f * f));
        }

        /// <summary>
        /// Wisp Woods mushrooms, vines and motes breathe brighter and dimmer on the same 2.6 s
        /// pulse as the Wisp runner (see WispGlow), each in its dimension's colour.
        /// </summary>
        void PulseWoodsGlow()
        {
            if (!WispStyle) return;
            float p = 0.5f + 0.5f * Mathf.Sin(Time.time * Mathf.PI * 2f / 2.6f);
            p = p * p * (3f - 2f * p);
            for (int i = 0; i < _skins.Length; i++)
            {
                var c = universes.universes[i].color;
                c.a = 1f;
                _skins[i].woodsGlow.SetColor("_EmissionColor", c * Mathf.Lerp(1.0f, 2.8f, p));
                _skins[i].woodsMote.SetColor("_EmissionColor", Color.Lerp(c, Color.white, 0.35f) * Mathf.Lerp(0.9f, 2.8f, p));
            }
        }

        Material _hydroWater, _prisonSea;

        /// <summary>Hydro Race: the water's ripples drift slowly (the two water materials scroll). Prison Break: so does the night sea round the island.</summary>
        void RippleWater()
        {
            float t = Time.time;
            if (PrisonStyle && _prisonSea != null) _prisonSea.SetTextureOffset("_BaseMap", new Vector2(t * 0.009f, t * 0.015f));
            if (LabyrinthStyle && _lab != null && _lab.sea != null) _lab.sea.SetTextureOffset("_BaseMap", new Vector2(t * 0.008f, -t * 0.012f));   // (The Labyrinth: the sea off Crete)
            if (!HydroStyle || _hydroWater == null) return;
            // (The lake outside uses this same material, so the course and the lake drift as one.)
            _hydroWater.SetTextureOffset("_BaseMap", new Vector2(t * 0.012f, t * 0.02f));
        }

        /// <summary>Enchanted Forest fireflies glow brighter and dimmer, slowly and unevenly.</summary>
        void TwinkleFireflies()
        {
            if (!EnchantedStyle || _firefly == null) return;
            float f = 0.55f + 0.75f * Mathf.PerlinNoise(Time.time * 0.9f, 0.3f);
            _firefly.SetColor("_EmissionColor", FireflyColor * (2.6f * f));
        }

        public void SetMenu(bool open)
        {
            _menuOpen = open;
            if (open)
            {
                _menuSize = CurrentSize;
                _menuDifficulty = CurrentDifficulty;
            }
            // Pause the player's controls while the menu is up.
            SetControls(!open);
        }

        /// <summary>Turn the player's keys (movement, turns, 1-4 shifts) on or off.</summary>
        public void SetControls(bool on)
        {
            mover.inputEnabled = on;
            var shifter = mover.GetComponent<DimensionShifter>();
            if (shifter != null) shifter.enabled = on;
        }

        void GenerateFromMenu()
        {
            if (!Demo.MazeAllowed) return; // (the demo: today's new random mazes are used up)
            SetMenu(false);
            Demo.CountMaze();
            Generate(_menuSize, _menuDifficulty, NewSeed(), CurrentShape); // same shape, new maze
        }

        void OnGUI() => PadNav.Run(this, DrawGui); // (controller navigation: see PadNav)

        void DrawGui()
        {
            UiScale.Begin();
            if (TitleScreen.IsOpen) return;
            InitStyles();

            if (!_menuOpen) return;

            GUI.depth = -10;
            var panel = new Rect((UiScale.W - 640) / 2f, (UiScale.H - 400) / 2f, 640, 400);
            UiLook.Window(panel, new Color(0f, 0f, 0f, 0.94f));

            TextFit.Label(new Rect(panel.x, panel.y + 16, panel.width, 44), Loc.T("NEW MAZE"), _title);

            float x0 = panel.x + 30, w = (panel.width - 60 - 3 * 10) / 4f;
            TextFit.Label(new Rect(x0, panel.y + 70, 400, 30), Loc.T("Size"), _label);
            var sizes = new[] { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };
            for (int i = 0; i < 4; i++)
            {
                int n = (int)sizes[i];
                var r = new Rect(x0 + i * (w + 10), panel.y + 102, w, 46);
                if (PadNav.Button(r, $"{Loc.T(sizes[i].ToString())}\n{n} × {n}", sizes[i] == _menuSize ? _selected : _button)) _menuSize = sizes[i];
            }

            TextFit.Label(new Rect(x0, panel.y + 162, 400, 30), Loc.T("Difficulty"), _label);
            var diffs = (MazeDifficulty[])System.Enum.GetValues(typeof(MazeDifficulty));
            float dw = (panel.width - 60 - (diffs.Length - 1) * 10) / diffs.Length;
            for (int i = 0; i < diffs.Length; i++)
            {
                var pr = Preset(diffs[i], (int)_menuSize);
                var r = new Rect(x0 + i * (dw + 10), panel.y + 194, dw, 46);
                string sub = diffs[i] == MazeDifficulty.Master ? Loc.F($"{pr.minShifts}+ · holes") : Loc.F($"{pr.minShifts}+ jumps");
                if (PadNav.Button(r, $"{Loc.T(diffs[i].ToString())}\n{sub}", diffs[i] == _menuDifficulty ? _selected : _button)) _menuDifficulty = diffs[i];
            }

            TextFit.Label(new Rect(x0, panel.y + 256, panel.width - 60, 44),
                Loc.T("Every maze is new. Each dimension has different walls; none reaches the goal alone.\nHarder = more one-dimension stretches, fewer shortcuts, more jumps needed."), _desc);

            if (Demo.On) TextFit.Label(new Rect(panel.x + 30, panel.y + 372, panel.width - 60, 24), Demo.MazesLine, _desc);
            GUI.enabled = Demo.MazeAllowed;
            if (PadNav.Button(new Rect(panel.x + panel.width / 2f - 210, panel.y + 320, 200, 50), Loc.T("Generate  (Enter)"), _selected)) GenerateFromMenu();
            GUI.enabled = true;
            if (PadNav.Button(new Rect(panel.x + panel.width / 2f + 10, panel.y + 320, 200, 50),
                    Loc.F($"Cancel  ({KeyBindings.DisplayName(GameAction.NewMaze)} / {KeyBindings.DisplayName(GameAction.TitleScreen)})"), _button)) SetMenu(false);
        }

        void InitStyles()
        {
            if (_title != null) return;
            _title = new GUIStyle(GUI.skin.label) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _title.normal.textColor = Color.white;
            _label = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold };
            _label.normal.textColor = Color.white;
            _info = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.UpperRight, wordWrap = true };
            _info.normal.textColor = new Color(0.85f, 0.85f, 0.9f);
            _desc = new GUIStyle(_info) { alignment = TextAnchor.UpperLeft };
            _button = new GUIStyle(GUI.skin.button) { fontSize = 15 };
            _selected = UiLook.Selected(new GUIStyle(_button) { fontStyle = FontStyle.Bold });
            _selected.normal.textColor = new Color(1f, 0.86f, 0.3f);
            _selected.hover.textColor = new Color(1f, 0.9f, 0.45f);
        }
    }
}
