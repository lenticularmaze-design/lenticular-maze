using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Prop Hunt (Multiplayer Arcade): hiders disguised as props from the round's skin, seekers
    /// guessing which props are people. User's rules: a random skin every round (the same for
    /// everyone, owned or not); a hider's disguise is a random prop and they can change it 3 times,
    /// each time to another random prop, with the Action button (E); seekers guess with the Action
    /// button; a hider who's found becomes a seeker; one seeker to start; always a Small maze with 9
    /// dimensions; disguised hiders move 25% faster than seekers.
    /// My picks (agreed earlier): seekers wait 20 s while the hiders hide; a hider who stays 30 s in one
    /// dimension glows brighter over 15 s (user's rule, replacing forced shifts and rooting; a shimmer marks where they left and arrived) and a disguise wobbles now and then,
    /// with a creak heard close by;
    /// a guess reaches your own tile or the next one you're facing; seekers guess as often as they like (user's rule): a
    /// wrong one freezes you for 2 s (and marks that prop
    /// as checked for you). Only a hider at full glow shows on a map (a yellow dot, to seekers, trailing 2 s after a shift);
    /// 4 minutes to find everyone.
    /// Scoring (like Infected): hiders never found share 1st, then seekers by finds (fewer wrong
    /// guesses first), then by how long they hid.
    /// The props: the round's skin is built once recording every decoration piece; pieces that touch
    /// are grouped into props, and the free-standing ones that fit on a tile become the disguises.
    /// Real copies (lookalikes) are scattered over the tiles from the seed, the same for everyone.
    /// </summary>
    public partial class MultiplayerSession
    {
        public const float PropHideTime = 20f, PropHuntTime = 240f;
        public const int PropRerolls = 3;
        public const float PropWrongFreeze = 2f; // (no limit on guesses, user's rule: a wrong one freezes you for 2 s)
        /// <summary>Disguised hiders move 25% faster than the seekers (user's rule).</summary>
        public const float PropHiderSpeed = 1.25f;
        /// <summary>Each hider found adds this much to the clock (user's rule).</summary>
        public const float PropFindBonus = 30f;
        /// <summary>After a shift a hider can't shift again for 5 s (user's rule).</summary>
        public const float PropShiftLock = 5f;
        /// <summary>A hider who stays 30 s in one dimension starts to glow, brighter and brighter over the next 15 s, so seekers can spot them (user's rule).</summary>
        public const float PropGlowAfter = 30f, PropGlowRamp = 15f;

        /// <summary>
        /// The skins Prop Hunt picks from: those with at least 5 kinds of free-standing prop (checked in
        /// the Editor with MultiplayerSession.TestPropKinds, 2026-11-15). None, Castle, Wisp Woods, Neon
        /// City and Haunted House have none that stand alone on a tile; Enchanted Forest, Vampiric and
        /// Raceway only 1-3. Re-check when skins change.
        /// </summary>
        public static readonly int[] PropHuntSkins = { 6, 7, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19 };

        /// <summary>The skin a Prop Hunt round with this seed uses (the same on every computer).</summary>
        public static int PropSkinFor(long seed) => PropHuntSkins[new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ 0x5C1)).Next(PropHuntSkins.Length)];

        const string PropKey = "prop", PropInKey = "propin";

        bool _propOver;
        string _propPublished = "";
        // The props: a list of types (pieces relative to the prop's foot), the same on every computer.
        /// <summary>
        /// A kind of prop. A wall prop (a cell door, a banner, a torch bracket...) was built against a
        /// wall: its pieces are turned so that wall is ahead (+Z), and it's always put back against a
        /// wall, wallDist out from the middle of the tile.
        /// </summary>
        class PropType { public readonly List<(Mesh mesh, Material mat, Matrix4x4 local)> pieces = new List<(Mesh, Material, Matrix4x4)>(); public Vector3 size; public bool wall; public float wallDist; }
        readonly List<PropType> _propTypes = new List<PropType>();
        readonly List<Mesh> _propMeshes = new List<Mesh>();
        // Lookalikes: per dimension, (cell, type, yaw).
        readonly List<(Vector2Int cell, int dim, int type, float yaw)> _decoys = new List<(Vector2Int, int, int, float)>();
        readonly HashSet<int> _checkedDecoys = new HashSet<int>();
        // You.
        int _myRerolls, _guessSeq, _wrong, _wrongCounted;
        ulong _guessTarget;
        float _frozenUntil = -1f, _lastShiftAt;
        float _propEnd, _shiftLockUntil = -1f, _propOverAt = -1f;
        // When each hider was last seen arriving in their dimension (for the glow; yours is _lastShiftAt).
        readonly Dictionary<ulong, float> _propDimSince = new Dictionary<ulong, float>();
        int _lastDim = -1;
        System.Random _propRng;
        long _propSeed;
        // Host: request numbers seen.
        readonly Dictionary<ulong, int> _propSeen = new Dictionary<ulong, int>();
        // Everyone: last dimension seen per player (for shimmers), and wobble schedules.
        readonly Dictionary<ulong, float> _creakHeard = new Dictionary<ulong, float>();
        readonly Dictionary<ulong, (int dim, Vector2Int cell)> _propLastSeen = new Dictionary<ulong, (int, Vector2Int)>();
        readonly HashSet<ulong> _foundSeen = new HashSet<ulong>();
        // What you see.
        Transform _propRoot, _myDisguise, _targetRing;
        int _myDisguiseType = -1;
        readonly Dictionary<ulong, (Transform obj, int type, int dim)> _ghostDisguises = new Dictionary<ulong, (Transform, int, int)>();
        int _myDisguiseDim = -1;
        readonly List<Transform> _decoyObjs = new List<Transform>();
        readonly List<(Transform t, float until)> _shimmers = new List<(Transform, float)>();
        Material _propRingMat, _propCheckMat, _propShimmerMat, _propGlowMat;
        static readonly Color PropGlowColor = new Color(1f, 0.93f, 0.55f);
        readonly List<Material> _propMats = new List<Material>();

        public bool PropOver => _propOver;
        public bool PropHiding => !_started || RaceTime < PropHideTime;
        public float PropHideLeft => Mathf.Max(0f, PropHideTime - RaceTime);
        public float PropTimeLeft => Mathf.Max(0f, _propEnd - RaceTime);
        public float PropShiftLockLeft => Mathf.Max(0f, _shiftLockUntil - RaceTime);
        public bool LocalIsSeeker { get { var me = LocalPlayer; return me != null && me.seeker; } }
        public bool PropLocalDisguised { get { var me = LocalPlayer; return Settings.IsPropHunt && me != null && !me.seeker && !me.left && State == SessionState.Racing; } }
        public int PropWrongGuesses => _wrong;
        public int PropRerollsLeft => _myRerolls;
        public bool PropFrozen => Time.time < _frozenUntil;
        /// <summary>Seconds until you start to glow (0 once you are), counting from when you arrived in this dimension (or the hunt began).</summary>
        public float PropGlowIn => Mathf.Max(0f, PropGlowAfter - (RaceTime - Mathf.Max(_lastShiftAt, PropHideTime)));
        /// <summary>How brightly a hider glows (0..1): nothing for their first 30 s in a dimension, then up over 15 s.</summary>
        float PropGlowOf(float since) => _propOver || RaceTime < PropHideTime ? 0f : Mathf.Clamp01((RaceTime - Mathf.Max(since, PropHideTime) - PropGlowAfter) / PropGlowRamp);
        public float PropMyGlow => PropGlowOf(_lastShiftAt);

        /// <summary>
        /// A hider at full glow (45 s in one dimension) also shows to the seekers as a pulsing yellow dot
        /// on their dimension's map. Shifting away doesn't lose it at once: the dot follows them into the
        /// new dimension for 2 more seconds (user's rule; deliberately unexplained in the game).
        /// </summary>
        public const float PropBeaconTrail = 2f;
        readonly Dictionary<ulong, float> _propBeaconUntil = new Dictionary<ulong, float>();

        void NoteBeacon(ulong id, float glow, float t) { if (glow >= 1f) _propBeaconUntil[id] = t + PropBeaconTrail; }

        bool PropBeaconOn(RacePlayer h) => !h.seeker && !h.left && !_propOver && _propBeaconUntil.TryGetValue(h.id, out float until) && RaceTime < until;

        /// <summary>For the maps: does this hider show to you as a yellow dot (you're a seeker, they've camped too long)?</summary>
        public bool PropBeaconOnMap(RacePlayer o) => Settings.IsPropHunt && State == SessionState.Racing && LocalIsSeeker && PropBeaconOn(o);
        public int PropHidersLeft { get { int n = 0; foreach (var p in Players) if (!p.seeker && !p.left) n++; return n; } }
        /// <summary>Seekers in the game now (the original one, plus every hider found).</summary>
        public int PropSeekerCount { get { int n = 0; foreach (var p in Players) if (p.seeker && !p.left) n++; return n; } }
        public int PropTypeCount => _propTypes.Count;
        /// <summary>What the Action button would do (for the HUD prompt).</summary>
        public string PropActionHint { get; private set; } = "";

        // ---------------- Start ----------------

        void PropHuntBegin(long seed)
        {
            PropCleanupObjects();
            _propOver = false;
            _propPublished = "";
            _propSeen.Clear(); _propLastSeen.Clear(); _propDimSince.Clear(); _propBeaconUntil.Clear(); _propMoves.Clear(); _foundSeen.Clear(); _checkedDecoys.Clear(); _decoys.Clear(); _creakHeard.Clear();
            _infBots.Clear();
            InfectedFeed.Clear();
            _propSeed = seed;
            _infRng = new System.Random(unchecked((int)seed ^ (int)(seed >> 32) ^ _round * 1777));
            _propRng = new System.Random(unchecked((int)System.DateTime.UtcNow.Ticks));
            if (_baseMoveSpeed < 0f) _baseMoveSpeed = _world.mover.moveSpeed;

            BuildPropLibrary();
            var u = _world.universes;
            int dims = Mathf.Max(1, u.ActiveCount);
            var maze = u.universes[0].maze;

            // One seeker to start (user's rule), picked by the seed: the same everywhere.
            var pick = new System.Random(unchecked((int)seed ^ 0x9E7));
            int seekers = 1;
            var order = new List<int>(); for (int i = 0; i < Players.Count; i++) order.Add(i);
            for (int i = order.Count - 1; i > 0; i--) { int j = pick.Next(i + 1); (order[i], order[j]) = (order[j], order[i]); }
            var spots = Spawns(maze, Players.Count, dims, seed);
            for (int i = 0; i < Players.Count; i++)
            {
                var p = Players[i];
                p.cell = spots[i].cell; p.dimension = spots[i].dim; p.outAt = -1f;
                p.seeker = order.IndexOf(i) < seekers;
                p.foundAt = -1f; p.finds = 0; p.wrongGuesses = 0; p.wrongCounted = 0; p.foundBy = 0;
                p.propIndex = p.seeker || _propTypes.Count == 0 ? -1 : (p.isBot || p.isLocal ? _infRng.Next(_propTypes.Count) : -1);
                if (p.isLocal) { _world.UseArcadeStart(p.cell, p.dimension); if (!p.seeker) p.propIndex = _propRng.Next(Mathf.Max(1, _propTypes.Count)); }
                _propLastSeen[p.id] = (p.dimension, p.cell);
            }
            _myRerolls = PropRerolls;
            _guessSeq = 0; _wrong = 0; _wrongCounted = 0; _guessTarget = 0; _propOverAt = -1f;
            _frozenUntil = -1f; _lastShiftAt = 0f; _lastDim = _world.universes.Current;
            _propEnd = PropHideTime + PropHuntTime;
            _shiftLockUntil = -1f;

            // Lookalikes, from the seed (the same on every computer).
            var drng = new System.Random(unchecked((int)seed ^ 0x0DEC));
            if (_propTypes.Count > 0)
                for (int d = 0; d < dims; d++)
                {
                    var m = u.universes[d].maze;
                    var cells = new List<Vector2Int>();
                    for (int y = 0; y < m.size; y++) for (int x = 0; x < m.size; x++) if (m.IsActive(new Vector2Int(x, y))) cells.Add(new Vector2Int(x, y));
                    int count = Mathf.Clamp(cells.Count / 7, 8, 40);
                    for (int k = 0; k < count && cells.Count > 0; k++)
                    {
                        int at = drng.Next(cells.Count);
                        _decoys.Add((cells[at], d, drng.Next(_propTypes.Count), drng.Next(4) * 90f));
                        cells.RemoveAt(at);
                    }
                }
            BuildPropObjects();
        }

        // ---------------- The props (from the round's skin) ----------------

        /// <summary>Rebuild dimension 1 recording its decoration, then group touching pieces into props and keep the free-standing ones.</summary>
        void BuildPropLibrary()
        {
            foreach (var m in _propMeshes) if (m != null) Object.Destroy(m);
            _propMeshes.Clear();
            _propTypes.Clear();
            var pieces = _world.RecordDimensionProps(0);
            var maze = MazeOf(0);
            int n = pieces.Count;
            var boxes = new Bounds[n];
            var keep = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var pc = pieces[i];
                if (pc.mesh == null) continue;
                var b = TransformBounds(pc.mesh.bounds, pc.world);
                boxes[i] = b;
                var mp = maze.WorldToMap(b.center);
                var cell = new Vector2Int(Mathf.FloorToInt(mp.x), Mathf.FloorToInt(mp.y));
                keep[i] = b.size.x < 2f && b.size.z < 2f && b.size.y < 2.8f && b.min.y > -0.05f && b.max.y < 3.2f && maze.IsActive(cell);
            }
            // Join pieces that touch (a coarse grid so this stays quick).
            var parent = new int[n];
            for (int i = 0; i < n; i++) parent[i] = i;
            int Find(int i) { while (parent[i] != i) { parent[i] = parent[parent[i]]; i = parent[i]; } return i; }
            var grid = new Dictionary<long, List<int>>();
            long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
            for (int i = 0; i < n; i++)
            {
                if (!keep[i]) continue;
                var b = boxes[i];
                int x0 = Mathf.FloorToInt(b.min.x), x1 = Mathf.FloorToInt(b.max.x), z0 = Mathf.FloorToInt(b.min.z), z1 = Mathf.FloorToInt(b.max.z);
                for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
                {
                    if (!grid.TryGetValue(Key(x, z), out var list)) grid[Key(x, z)] = list = new List<int>();
                    foreach (int j in list)
                    {
                        var bj = boxes[j]; bj.Expand(0.04f);
                        if (bj.Intersects(b)) { int a = Find(i), c = Find(j); if (a != c) parent[Mathf.Max(a, c)] = Mathf.Min(a, c); }
                    }
                    list.Add(i);
                }
            }
            var groups = new Dictionary<int, List<int>>();
            for (int i = 0; i < n; i++) if (keep[i]) { int r = Find(i); if (!groups.TryGetValue(r, out var g)) groups[r] = g = new List<int>(); g.Add(i); }
            // Free-standing props that fit on a tile, one of each kind.
            var byKind = new SortedDictionary<string, PropType>(System.StringComparer.Ordinal);
            var meshCopies = new Dictionary<Mesh, Mesh>();
            foreach (var g in groups.Values)
            {
                var b = boxes[g[0]];
                foreach (int i in g) b.Encapsulate(boxes[i]);
                if (b.min.y > 0.25f || b.size.y < 0.45f || b.size.y > 2.7f || b.size.x > 1.8f || b.size.z > 1.8f || Mathf.Max(b.size.x, b.size.z) < 0.3f || g.Count > 60) continue;
                var parts = new List<string>();
                foreach (int i in g) parts.Add(pieces[i].mesh.name + "/" + pieces[i].material.name);
                parts.Sort(System.StringComparer.Ordinal);
                string kind = $"{g.Count}|{Mathf.RoundToInt(b.size.x * 5)}x{Mathf.RoundToInt(b.size.y * 5)}x{Mathf.RoundToInt(b.size.z * 5)}|{string.Join(",", parts)}";
                if (byKind.ContainsKey(kind)) continue;
                var type = new PropType { size = b.size };
                var foot = Matrix4x4.Translate(new Vector3(-b.center.x, -b.min.y, -b.center.z));
                // Built flat against one of its tile's walls? Then it's a wall prop: turned so the wall is
                // ahead (+Z), remembering how far out from the middle of the tile it stood.
                var mapAt = maze.WorldToMap(b.center);
                var home = new Vector2Int(Mathf.FloorToInt(mapAt.x), Mathf.FloorToInt(mapAt.y));
                var off = b.center - maze.CellCenter(home); off.y = 0f;
                float bestAlong = 0f; Vector3 wallDir = Vector3.zero;
                foreach (var side in new[] { Cardinal.North, Cardinal.East, Cardinal.South, Cardinal.West })
                {
                    var w = (maze.CellCenter(home + side.Step()) - maze.CellCenter(home)); w.y = 0f; w.Normalize();
                    float along = Vector3.Dot(off, w), thick = Mathf.Abs(w.x) * b.size.x + Mathf.Abs(w.z) * b.size.z;
                    if (along > maze.cellSize * 0.5f - 0.8f && thick < 0.8f && maze.HasWall(home, side) && along > bestAlong) { bestAlong = along; wallDir = w; }
                }
                if (bestAlong > 0f)
                {
                    type.wall = true;
                    type.wallDist = bestAlong;
                    foot = Matrix4x4.Rotate(Quaternion.Inverse(Quaternion.LookRotation(wallDir, Vector3.up))) * foot;
                }
                foreach (int i in g)
                {
                    var src = pieces[i].mesh;
                    if (!meshCopies.TryGetValue(src, out var copy)) { copy = Object.Instantiate(src); copy.name = src.name; meshCopies[src] = copy; _propMeshes.Add(copy); }
                    type.pieces.Add((copy, pieces[i].material, foot * pieces[i].world));
                }
                byKind[kind] = type;
            }
            foreach (var t in byKind.Values) { _propTypes.Add(t); if (_propTypes.Count >= 24) break; }
        }

        static Bounds TransformBounds(Bounds b, Matrix4x4 m)
        {
            var c = m.MultiplyPoint3x4(b.center);
            var e = b.extents;
            var ax = m.MultiplyVector(new Vector3(e.x, 0f, 0f)); var ay = m.MultiplyVector(new Vector3(0f, e.y, 0f)); var az = m.MultiplyVector(new Vector3(0f, 0f, e.z));
            var ext = new Vector3(Mathf.Abs(ax.x) + Mathf.Abs(ay.x) + Mathf.Abs(az.x), Mathf.Abs(ax.y) + Mathf.Abs(ay.y) + Mathf.Abs(az.y), Mathf.Abs(ax.z) + Mathf.Abs(ay.z) + Mathf.Abs(az.z));
            return new Bounds(c, ext * 2f);
        }

        /// <summary>Make a prop of this type (its foot at the transform's origin), in this dimension's colours.</summary>
        Transform MakeProp(int type, Transform parent, string name, int dim)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            if (type < 0 || type >= _propTypes.Count) return root;
            foreach (var (mesh, dim1Mat, local) in _propTypes[type].pieces)
            {
                var mat = _world.DimensionMaterial(dim1Mat, dim);
                var go = new GameObject("Piece");
                go.transform.SetParent(root, false);
                go.transform.localPosition = local.GetColumn(3);
                go.transform.localRotation = local.rotation;
                go.transform.localScale = local.lossyScale;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            }
            return root;
        }

        void BuildPropObjects()
        {
            _propRoot = new GameObject("PropHunt").transform;
            _propRingMat = Glow(new Color(1f, 0.92f, 0.65f), 0.45f);
            _propCheckMat = new Material(_world.litShader); _propCheckMat.SetColor("_BaseColor", new Color(0.35f, 0.35f, 0.4f));
            _propShimmerMat = Glow(new Color(0.75f, 0.9f, 1f), 2.5f);
            _propGlowMat = Glow(PropGlowColor, 4f);
            _propMats.AddRange(new[] { _propRingMat, _propCheckMat, _propShimmerMat, _propGlowMat });
            for (int i = 0; i < _decoys.Count; i++)
            {
                var (cell, dim, type, yaw) = _decoys[i];
                var obj = MakeProp(type, _propRoot, "Lookalike", dim);
                var (pos, rot) = PropPlace(type, dim, cell, MazeOf(dim).CellCenter(cell), (Cardinal)(Mathf.RoundToInt(yaw / 90f) & 3));
                obj.SetPositionAndRotation(pos, rot);
                SetLayerAll(obj.gameObject, _world.universes.universes[dim].layer);
                _decoyObjs.Add(obj);
            }
            // A soft ring (short pieces round a circle) under whatever a seeker's guess would hit.
            _targetRing = new GameObject("GuessRing").transform;
            _targetRing.SetParent(_propRoot, false);
            for (int k = 0; k < 16; k++)
            {
                float a = (k + 0.5f) * Mathf.PI * 2f / 16f;
                MPart(PrimitiveType.Cube, _targetRing, new Vector3(Mathf.Cos(a) * 0.8f, 0f, Mathf.Sin(a) * 0.8f), new Vector3(0.06f, 0.02f, 0.3f), _propRingMat, Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 0f));
            }
            _targetRing.gameObject.SetActive(false);
        }

        // ---------------- Each frame ----------------

        void PropHuntUpdate()
        {
            var me = LocalPlayer;
            if (me != null && !me.left) { me.cell = _world.mover.Cell; me.dimension = _world.universes.Current; me.facing = _world.mover.Facing; }
            bool authority = !InSteamLobby || IsHost;
            float t = RaceTime;
            if (authority && _started && !_propOver)
            {
                ReadPropRequests(t);
                PropBotsUpdate(t);
                bool anySeeker = false;
                foreach (var p in Players) if (p.seeker && !p.left) anySeeker = true;
                if (PropHidersLeft == 0 || !anySeeker || t >= _propEnd) { _propOver = true; _propOverAt = Mathf.Min(t, _propEnd); }
            }
            if (authority) PublishProp(); else ReadProp();

            PropLocalUpdate(me, t);
            NotePropEvents();
            if (_started && !_propOver) PropCreaks(t);
            UpdatePropObjects(t);
            InfectedFeed.RemoveAll(f => Time.unscaledTime - f.at > 5f);
        }

        void PropLocalUpdate(RacePlayer me, float t)
        {
            PropActionHint = "";
            if (_world.mover.rooted) _world.mover.rooted = false; // (hiders are never rooted any more)
            if (me == null || _propOver) return;
            // Seekers wait (and can't see) while the hiders hide; a wrong guess freezes you for a moment.
            bool hold = (me.seeker && t < PropHideTime) || PropFrozen;
            if (_started)
            {
                if (hold && _world.mover.inputEnabled) _world.SetControls(false);
                else if (!hold && !_world.mover.inputEnabled && !TitleScreen.Blocking && !_localFinished) _world.SetControls(true);
            }
            // Hiders move 25% faster than seekers.
            _world.mover.moveSpeed = BaseSpeed * (me.seeker ? 1f : PropHiderSpeed);
            if (!_started) return;
            int dim = _world.universes.Current;
            if (dim != _lastDim)
            {
                _lastDim = dim; _lastShiftAt = t;
                // A hider's shift: no shifting again for 5 s (and the glow clock starts again).
                if (!me.seeker) _shiftLockUntil = t + PropShiftLock;
            }

            if (!me.seeker)
            {
                // (No forced shifts and no rooting: staying put just makes you glow. Disguise changes show
                // in their own banner at the top, not as a prompt.)
                if (KeyBindings.WasPressed(GameAction.Action) && !TitleScreen.Blocking && _myRerolls > 0 && _propTypes.Count > 1)
                {
                    int next = _propRng.Next(_propTypes.Count - 1);
                    if (next >= me.propIndex) next++;
                    me.propIndex = next;
                    _myRerolls--;
                }
            }
            else
            {
                var (hider, decoy) = PropTarget(me);
                bool any = hider != null || decoy >= 0;
                PropActionHint = t < PropHideTime || !any || PropFrozen ? "" : Loc.F($"{KeyBindings.Hint(GameAction.Action)}: guess this prop");   // (no limit on guesses: a wrong one freezes you)
                if (t >= PropHideTime && any && !PropFrozen && KeyBindings.WasPressed(GameAction.Action) && !TitleScreen.Blocking)
                {
                    if (hider != null)
                    {
                        _guessSeq++; _guessTarget = hider.id;
                        if (!InSteamLobby || IsHost) HostFind(me, hider, t);
                    }
                    else
                    {
                        // A real prop: frozen for a moment, and that prop checked (for you).
                        _wrong++; me.wrongGuesses = _wrong;
                        if (PropSeekerCount >= 2) { _wrongCounted++; me.wrongCounted = _wrongCounted; }   // (score: -5 s, once another seeker exists)
                        _frozenUntil = Time.time + PropWrongFreeze;
                        _checkedDecoys.Add(decoy);
                        InfectedFeed.Add((Loc.T("Just a prop! Frozen for 2 s."), new Color(1f, 0.6f, 0.45f), Time.unscaledTime));
                        ArcadeSfx.Play(ArcadeSfx.Sound.Buzz, 0.7f);
                    }
                }
            }
            ReportPropInput(me);
        }

        /// <summary>What a seeker's guess would hit: a hider (or a lookalike) on your tile or the next one you face.</summary>
        (RacePlayer hider, int decoy) PropTarget(RacePlayer me)
        {
            var maze = _world.universes.CurrentUniverse.maze;
            int dim = _world.universes.Current;
            var here = _world.mover.Cell;
            var next = maze.CanMove(here, _world.mover.Facing) ? here + _world.mover.Facing.Step() : here;
            foreach (var c in new[] { here, next })
            {
                foreach (var p in Players)
                    if (!p.isLocal && !p.seeker && !p.left && p.dimension == dim && p.cell == c) return (p, -1);
                for (int i = 0; i < _decoys.Count; i++)
                    if (_decoys[i].dim == dim && _decoys[i].cell == c && !_checkedDecoys.Contains(i)) return (null, i);
            }
            return (null, -1);
        }

        /// <summary>Hiders can't be held up; nothing to hold for seekers either (their wait is the controls).</summary>
        bool PropHoldShift(int dest) => LocalIsSeeker ? (PropHiding || PropFrozen) : RaceTime < _shiftLockUntil;

        void ReportPropInput(RacePlayer me)
        {
            if (!InSteamLobby || IsHost) return;
            SetMember(PropInKey, $"{_round}|{me.propIndex}|{_guessSeq}|{_guessTarget}|{_wrong}|{_wrongCounted}");
        }

        // ---- Host ----

        void ReadPropRequests(float t)
        {
            foreach (var p in Players)
            {
                if (p.isLocal || p.isBot || p.left) continue;
                var f = MemberValue(p.id, PropInKey).Split('|');
                if (f.Length < 5 || f[0] != _round.ToString()) continue;
                if (!p.seeker && int.TryParse(f[1], out int prop)) p.propIndex = prop;
                int.TryParse(f[4], out p.wrongGuesses);
                if (f.Length > 5) int.TryParse(f[5], out p.wrongCounted);
                int.TryParse(f[2], out int seq);
                _propSeen.TryGetValue(p.id, out int seen);
                if (seq > seen && ulong.TryParse(f[3], out ulong target))
                {
                    var h = Players.Find(z => z.id == target);
                    if (h != null) HostFind(p, h, t);
                }
                _propSeen[p.id] = Mathf.Max(seq, seen);
            }
        }

        /// <summary>Host: a seeker's guess at a hider. Allowed a tile of slack (the network's a moment behind).</summary>
        void HostFind(RacePlayer seeker, RacePlayer hider, float t)
        {
            if (!seeker.seeker || hider.seeker || hider.left || seeker.left || t < PropHideTime) return;
            if (seeker.dimension != hider.dimension) return;
            if (Mathf.Abs(seeker.cell.x - hider.cell.x) + Mathf.Abs(seeker.cell.y - hider.cell.y) > 2) return;
            hider.seeker = true;
            hider.foundAt = t;
            hider.foundBy = seeker.id;
            hider.propIndex = -1;
            seeker.finds++;
            _propEnd += PropFindBonus;   // (each find: 30 s more on the clock)
        }

        void PublishProp()
        {
            if (!InSteamLobby) return;
            string F(float v) => v.ToString("0.##", CultureInfo.InvariantCulture);
            var sb = new System.Text.StringBuilder();
            sb.Append(_round).Append('|').Append(_propOver ? '1' : '0').Append('|').Append(F(_propEnd)).Append('|');
            bool first = true;
            foreach (var p in Players)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append(p.id).Append(':').Append(p.seeker ? '1' : '0').Append(':').Append(p.propIndex).Append(':').Append(F(p.foundAt))
                  .Append(':').Append(p.finds).Append(':').Append(p.wrongGuesses).Append(':').Append(p.foundBy).Append(':').Append(p.wrongCounted);
            }
            sb.Append('|').Append(F(_propOverAt));   // (when the round ended: the score clocks stop there)
            string s = sb.ToString();
            if (s == _propPublished) return;
            _propPublished = s;
            SetData(PropKey, s);
        }

        void ReadProp()
        {
            var f = Data(PropKey).Split('|');
            if (f.Length < 4 || f[0] != _round.ToString()) return;
            _propOver = f[1] == "1";
            if (float.TryParse(f[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float end)) _propEnd = end;
            if (f.Length > 4) float.TryParse(f[4], NumberStyles.Float, CultureInfo.InvariantCulture, out _propOverAt);
            foreach (var part in f[3].Split(','))
            {
                var q = part.Split(':');
                if (q.Length < 7 || !ulong.TryParse(q[0], out ulong id)) continue;
                var p = Players.Find(z => z.id == id);
                if (p == null) continue;
                bool seeker = q[1] == "1";
                p.seeker = seeker;
                if (!p.isLocal || seeker) int.TryParse(q[2], out p.propIndex);
                float.TryParse(q[3], NumberStyles.Float, CultureInfo.InvariantCulture, out p.foundAt);
                int.TryParse(q[4], out p.finds);
                if (!p.isLocal) int.TryParse(q[5], out p.wrongGuesses);
                ulong.TryParse(q[6], out p.foundBy);
                if (q.Length > 7 && !p.isLocal) int.TryParse(q[7], out p.wrongCounted);
            }
            if (_started && RaceTime >= _propEnd + 3f) _propOver = true;
        }

        void NotePropEvents()
        {
            foreach (var p in Players)
            {
                if (p.foundAt < 0f || !_foundSeen.Add(p.id)) continue;
                var by = Players.Find(z => z.id == p.foundBy);
                string text = p.isLocal
                    ? (by == null ? Loc.T("Someone found you! You're a seeker now.  +30 s") : Loc.F($"{by.name} found you! You're a seeker now.  +30 s"))
                    : (by == null ? Loc.F($"Someone found {p.name}!  +30 s") : by.isLocal ? Loc.F($"You found {p.name}!  +30 s") : Loc.F($"{by.name} found {p.name}!  +30 s"));
                InfectedFeed.Add((text, new Color(1f, 0.82f, 0.35f), Time.unscaledTime));
                if (p.isLocal || (by != null && by.isLocal)) ArcadeSfx.Play(ArcadeSfx.Sound.Found, 0.8f);

            }
        }

        // ---------------- Bots (run by the host) ----------------

        void PropBotsUpdate(float t)
        {
            NoteHiderMoves(t);
            float now = Time.time;
            foreach (var p in Players)
            {
                if (!p.isBot || p.left) continue;
                if (!_infBots.TryGetValue(p.id, out var b)) _infBots[p.id] = b = new InfBot { nextThink = now + (float)_infRng.NextDouble() * 0.6f, nextShift = p.seeker ? now + 10f : 0f }; // (a hider's nextShift: how long it stays in a dimension)
                p.lastHeard = Time.unscaledTime;
                if (b.moving) { if (now < b.stepEnds) continue; b.moving = false; }
                if (now < b.nextThink) continue;
                if (p.seeker) ThinkSeeker(p, b, now, t);
                else ThinkHider(p, b, now, t);
            }
        }

        /// <summary>A hider bot: find a spot while the seekers wait, then keep still, shifting when it must (or a seeker gets close).</summary>
        void ThinkHider(RacePlayer p, InfBot b, float now, float t)
        {
            var maze = MazeOf(p.dimension);
            if (t < PropHideTime)
            {
                if (b.wander.x < 0) { Wander(p, b, maze, now, 0f); return; }
                if (p.cell != b.wander) { if (!StepToward(p, b, maze, b.wander, now)) b.wander = p.cell; return; }
                b.nextThink = now + 0.5f;
                b.chaseStarted = t;       // (when it last shifted / settled)
                return;
            }
            if (b.chaseStarted <= 0f) b.chaseStarted = PropHideTime;
            // Just shifted: off to a spot nearby (no rooting, so it gets there however long it takes).
            if (b.wander.x >= 0 && p.cell != b.wander && b.chaseStarted > PropHideTime)
            {
                if (StepToward(p, b, maze, b.wander, now)) return;
                b.wander = p.cell;
            }
            bool close = false;
            foreach (var s in Players)
                if (s.seeker && !s.left && s.dimension == p.dimension && Mathf.Abs(s.cell.x - p.cell.x) + Mathf.Abs(s.cell.y - p.cell.y) <= 3) close = true;
            // It moves on before it glows much (most leave before 30 s, some linger into the glow), or
            // when a seeker gets close.
            if (b.nextShift <= 0f) b.nextShift = PropGlowAfter - 8f + (float)_infRng.NextDouble() * 13f;
            if ((t - b.chaseStarted >= b.nextShift || (close && t - b.chaseStarted >= PropShiftLock && _infRng.NextDouble() < 0.3)) && _world.universes.ActiveCount > 1)
            {
                ShiftBot(p, b, now);
                b.chaseStarted = t;
                b.nextShift = PropGlowAfter - 8f + (float)_infRng.NextDouble() * 13f;
                // A spot a few steps away in the new dimension.
                var dist = Distances(MazeOf(p.dimension), p.cell, 4);
                var spots = new List<Vector2Int>();
                int size = MazeOf(p.dimension).size;
                for (int i = 0; i < dist.Length; i++) if (dist[i] >= 2) spots.Add(new Vector2Int(i % size, i / size));
                b.wander = spots.Count > 0 ? spots[_infRng.Next(spots.Count)] : p.cell;
                b.nextThink = now + 1f + (float)_infRng.NextDouble() * 2f;
                return;
            }
            b.nextThink = now + 0.6f + (float)_infRng.NextDouble();
        }

        // Host: where each hider was last seen and when they last moved (seeker bots notice movement).
        readonly Dictionary<ulong, (int dim, Vector2Int cell, float movedAt)> _propMoves = new Dictionary<ulong, (int, Vector2Int, float)>();

        float GlowOfHider(RacePlayer h) => h.isLocal ? PropMyGlow : _propDimSince.TryGetValue(h.id, out float since) ? PropGlowOf(since) : 0f;

        void NoteHiderMoves(float t)
        {
            foreach (var h in Players)
            {
                if (h.seeker || h.left) continue;
                if (!_propMoves.TryGetValue(h.id, out var m)) _propMoves[h.id] = (h.dimension, h.cell, -99f);
                else if (m.dim != h.dimension || m.cell != h.cell) _propMoves[h.id] = (h.dimension, h.cell, t);
            }
        }

        /// <summary>
        /// A seeker bot, like a person (good but not perfect): it heads for hiders that give themselves
        /// away (a glow in its dimension, a yellow map dot anywhere, or a prop it sees move close by),
        /// guesses a known one readily and a random prop now and then (2 s frozen when wrong), and
        /// otherwise roams and changes dimension now and then. No limit on guesses.
        /// </summary>
        void ThinkSeeker(RacePlayer p, InfBot b, float now, float t)
        {
            if (t < PropHideTime) { b.nextThink = now + 0.3f; return; }
            var maze = MazeOf(p.dimension);
            if (b.ignoreUntil > now) { b.nextThink = b.ignoreUntil; return; }   // (frozen after a wrong guess)
            var next = maze.CanMove(p.cell, p.facing) ? p.cell + p.facing.Step() : p.cell;

            // A target it's after: still hiding, and not chased for too long (it gives up after 9 s).
            var target = b.chaseId == 0 ? null : Players.Find(h => h.id == b.chaseId && !h.seeker && !h.left);
            if (target != null && (now - b.chaseStarted > 9f || (target.dimension != p.dimension && !PropBeaconOn(target)))) target = null;
            if (target == null) b.chaseId = 0;

            // Something on this tile or the next: guess it. Readily if it's the one it's after (or glowing),
            // less so for any other prop that might be a person, and now and then a lookalike (wrong).
            foreach (var h in Players)
            {
                if (h.seeker || h.left || h.dimension != p.dimension || (h.cell != p.cell && h.cell != next)) continue;
                double chance = h == target ? 0.7 : 0.35 + 0.5 * GlowOfHider(h);
                if (_infRng.NextDouble() < chance) { HostFind(p, h, t); b.chaseId = 0; b.nextThink = now + 0.8f; return; }
            }
            for (int i = 0; i < _decoys.Count; i++)
                if (_decoys[i].dim == p.dimension && _decoys[i].cell == next && _infRng.NextDouble() < (target != null ? 0.02 : 0.07))
                { p.wrongGuesses++; if (PropSeekerCount >= 2) p.wrongCounted++; b.ignoreUntil = now + PropWrongFreeze; b.nextThink = b.ignoreUntil; return; }

            // Nothing in hand: look for a giveaway.
            if (target == null)
            {
                RacePlayer best = null; double bestRoll = 1.0;
                foreach (var h in Players)
                {
                    if (h.seeker || h.left) continue;
                    double notice = 0;
                    if (PropBeaconOn(h)) notice = 0.4;                                          // a yellow dot on the maps
                    else if (h.dimension == p.dimension)
                    {
                        float g = GlowOfHider(h);
                        int dist = Mathf.Abs(h.cell.x - p.cell.x) + Mathf.Abs(h.cell.y - p.cell.y);
                        if (g > 0f) notice = 0.08 + 0.3 * g;                                      // a beam of light
                        else if (dist <= 9 && _propMoves.TryGetValue(h.id, out var mv) && t - mv.movedAt < 2f)
                            notice = t - _propDimSince.GetValueOrDefault(h.id, -99f) < 2f ? 0.2 : 0.1;  // a prop that moved (or shimmered in)
                        else if (dist <= 8) notice = 0.003;                                      // a hunch about that prop (now and then)
                    }
                    double roll = _infRng.NextDouble();
                    if (notice > 0 && roll < notice && roll < bestRoll) { bestRoll = roll; best = h; }
                }
                if (best != null) { target = best; b.chaseId = best.id; b.chaseStarted = now; }
            }

            if (target != null)
            {
                // The way there, walking and shifting (a dimension's maze alone often doesn't join up:
                // the way round can be through another one, as a player would go).
                var (shiftTo, dir, _) = FirstMoveToward(p.cell, p.dimension, target.cell, target.dimension);
                if (shiftTo >= 0)
                {
                    p.dimension = shiftTo;
                    b.wander = new Vector2Int(-1, -1);
                    b.nextThink = now + 0.35f + (float)_infRng.NextDouble() * 0.3f;
                    return;
                }
                if (dir.HasValue) { Step(p, b, maze, dir.Value, now); return; }
                b.chaseId = 0;
            }

            if (now >= b.nextShift && _world.universes.ActiveCount > 1 && _infRng.NextDouble() < 0.3)
            {
                // Now and then it moves on to another dimension, more often one where it saw a shimmer
                // (someone shifted in): half the time one with a hider in it.
                ShiftBot(p, b, now);
                if (_infRng.NextDouble() < 0.5)
                {
                    var withHiders = Players.FindAll(h => !h.seeker && !h.left && h.dimension != p.dimension);
                    if (withHiders.Count > 0) p.dimension = withHiders[_infRng.Next(withHiders.Count)].dimension;
                }
                b.nextShift = now + 6f + (float)_infRng.NextDouble() * 6f;
                return;
            }
            Wander(p, b, maze, now, 0.1f);
        }

        // ---------------- What you see ----------------

        /// <summary>
        /// A hider who's stayed too long in one dimension glows (g 0..1): a warm light round the disguise
        /// and a beam of light rising out of it (seen over the walls), both growing as g rises, pulsing.
        /// </summary>
        // Each hider's glow (by player): its own upright object that follows the disguise, so it
        // never tilts with a wobble or scales with the prop.
        readonly Dictionary<ulong, Transform> _propGlows = new Dictionary<ulong, Transform>();
        readonly HashSet<ulong> _propGlowsUsed = new HashSet<ulong>();

        void SetPropGlow(ulong id, Transform disguise, float g)
        {
            _propGlowsUsed.Add(id);
            _propGlows.TryGetValue(id, out var glow);
            if (g <= 0.001f || disguise == null) { if (glow != null && glow.gameObject.activeSelf) glow.gameObject.SetActive(false); return; }
            int layer = disguise.gameObject.layer;
            if (glow == null)
            {
                glow = new GameObject("HiderGlow").transform;
                glow.SetParent(_propRoot, false);
                var light = glow.gameObject.AddComponent<Light>();
                light.type = LightType.Point; light.color = PropGlowColor; light.shadows = LightShadows.None;
                var beam = MPart(PrimitiveType.Cylinder, glow, Vector3.zero, Vector3.one, _propGlowMat);
                beam.name = "Beam";
                beam.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _propGlows[id] = glow;
            }
            if (glow.gameObject.layer != layer) SetLayerAll(glow.gameObject, layer);
            var l = glow.GetComponent<Light>();
            l.cullingMask = 1 << layer;   // (only lights its own dimension)
            if (!glow.gameObject.activeSelf) glow.gameObject.SetActive(true);
            float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * (4f + 4f * g));
            l.intensity = (1.5f + 8f * g) * pulse;
            l.range = 2.5f + 4f * g;
            glow.SetPositionAndRotation(disguise.position + Vector3.up * 0.6f, Quaternion.identity);
            var b = glow.Find("Beam");
            float h = 0.4f + 4.6f * g, w = (0.05f + 0.13f * g) * pulse;
            b.localScale = new Vector3(w, h, w);
            b.localPosition = Vector3.up * h;   // (a cylinder is 2 high: it rises from the disguise)
        }

        /// <summary>Glows of hiders not updated this frame (found, gone, round over) go out.</summary>
        void HideUnusedGlows()
        {
            foreach (var kv in _propGlows)
                if (!_propGlowsUsed.Contains(kv.Key) && kv.Value != null && kv.Value.gameObject.activeSelf) kv.Value.gameObject.SetActive(false);
            _propGlowsUsed.Clear();
        }

        void UpdatePropObjects(float t)
        {
            if (_propRoot == null) return;
            var me = LocalPlayer;
            // Your disguise (it follows you; your runner is hidden).
            int myType = me != null && !me.seeker && !me.left && !_propOver ? me.propIndex : -1;
            int myDim = _world.universes.Current;
            if (myType != _myDisguiseType || myDim != _myDisguiseDim)
            {
                if (_myDisguise != null) Object.Destroy(_myDisguise.gameObject);
                _myDisguise = myType >= 0 ? MakeProp(myType, _propRoot, "YourDisguise", myDim) : null;   // (rebuilt on a shift: the new dimension's colours)
                if (_myDisguise != null) SetLayerAll(_myDisguise.gameObject, _world.mover.gameObject.layer);
                _myDisguiseType = myType;
                _myDisguiseDim = myDim;
            }
            if (_myDisguise != null)
            {
                var (pos, rot) = PropPlace(myType, myDim, _world.mover.Cell, _world.mover.transform.position, _world.mover.Facing);
                _myDisguise.SetPositionAndRotation(pos, rot * WobbleOf(me, t));
                SetPropGlow(me.id, _myDisguise, PropMyGlow);   // (you see your own glow too: time to move)
                NoteBeacon(me.id, PropMyGlow, t);
            }

            // Everyone else's: a hider's figure is hidden and its disguise rides along with it.
            foreach (var p in Players)
            {
                if (p.isLocal || p.ghost == null) continue;
                int want = !p.seeker && !p.left && !_propOver ? p.propIndex : -1;
                _ghostDisguises.TryGetValue(p.id, out var gd);
                if (gd.type != want || gd.dim != p.dimension || (want >= 0 && gd.obj == null))
                {
                    if (gd.obj != null) Object.Destroy(gd.obj.gameObject);
                    Transform obj = null;
                    if (want >= 0)
                    {
                        obj = MakeProp(want, p.ghost, "Disguise", p.dimension);
                        SetLayerAll(obj.gameObject, p.ghost.gameObject.layer);
                    }
                    _ghostDisguises[p.id] = (obj, want, p.dimension);
                    gd = _ghostDisguises[p.id];
                }
                SetRunnerHidden(p, want >= 0);
                // A shift starts their glow clock again.
                bool shifted = _propLastSeen.TryGetValue(p.id, out var last) && last.dim != p.dimension;
                if (shifted || !_propDimSince.ContainsKey(p.id)) _propDimSince[p.id] = shifted ? t : PropHideTime;
                if (gd.obj != null)
                {
                    var (pos, rot) = PropPlace(want, p.dimension, p.cell, p.ghost.position, p.facing);
                    gd.obj.SetPositionAndRotation(pos, rot * WobbleOf(p, t));
                    SetPropGlow(p.id, gd.obj, PropGlowOf(_propDimSince[p.id]));
                    NoteBeacon(p.id, PropGlowOf(_propDimSince[p.id]), t);
                }
                // A shift leaves a shimmer where they left and where they arrived (in those dimensions).
                if (shifted && !p.seeker && !p.left && t >= PropHideTime)
                {
                    Shimmer(last.dim, last.cell);
                    Shimmer(p.dimension, p.cell);
                }
                _propLastSeen[p.id] = (p.dimension, p.cell);
            }

            // Lookalikes you've checked get a grey ring.
            for (int i = 0; i < _decoyObjs.Count; i++)
                if (_checkedDecoys.Contains(i) && _decoyObjs[i] != null && _decoyObjs[i].Find("Checked") == null)
                {
                    var ring = MPart(PrimitiveType.Cylinder, _decoyObjs[i], new Vector3(0f, 0.02f, 0f), new Vector3(1.4f, 0.01f, 1.4f), _propCheckMat);
                    ring.name = "Checked";
                    SetLayerAll(ring.gameObject, _decoyObjs[i].gameObject.layer);
                }

            // The soft ring under whatever a seeker's guess would hit (the same for a real prop or a person).
            bool showRing = false;
            if (me != null && me.seeker && t >= PropHideTime && !_propOver)
            {
                var (hider, decoy) = PropTarget(me);
                Vector2Int cell = hider != null ? hider.cell : decoy >= 0 ? _decoys[decoy].cell : default;
                if (hider != null || decoy >= 0)
                {
                    showRing = true;
                    _targetRing.position = _world.universes.CurrentUniverse.maze.CellCenter(cell) + Vector3.up * 0.03f;
                    float pulse = 1f + 0.06f * Mathf.Sin(Time.time * 6f);
                    _targetRing.localScale = new Vector3(pulse, 1f, pulse);
                }
            }
            if (_targetRing.gameObject.activeSelf != showRing) _targetRing.gameObject.SetActive(showRing);

            HideUnusedGlows();

            // Shimmers fade.
            for (int i = _shimmers.Count - 1; i >= 0; i--)
            {
                var (sh, until) = _shimmers[i];
                if (sh == null || Time.time >= until) { if (sh != null) Object.Destroy(sh.gameObject); _shimmers.RemoveAt(i); continue; }
                float k = (until - Time.time) / 3f;
                sh.localScale = Vector3.one * (0.6f + 1.2f * (1f - k));
                sh.rotation = Quaternion.Euler(0f, Time.time * 200f, 0f);
            }
        }

        /// <summary>
        /// Where a prop stands on a tile: a free-standing one where it is, turned to face the way given;
        /// a wall prop flat against a wall of the tile (the wall faced first, then right, left, behind;
        /// in the middle only on a tile with no walls at all).
        /// </summary>
        (Vector3 pos, Quaternion rot) PropPlace(int type, int dim, Vector2Int cell, Vector3 at, Cardinal facing)
        {
            var free = (at, Quaternion.Euler(0f, facing.Yaw(), 0f));
            if (type < 0 || type >= _propTypes.Count || !_propTypes[type].wall) return free;
            var maze = MazeOf(dim);
            foreach (int turn in new[] { 0, 1, 3, 2 })
            {
                var side = (Cardinal)(((int)facing + turn) % 4);
                if (!maze.HasWall(cell, side)) continue;
                var w = maze.CellCenter(cell + side.Step()) - maze.CellCenter(cell); w.y = 0f; w.Normalize();
                return (at + w * _propTypes[type].wallDist, Quaternion.LookRotation(w, Vector3.up));
            }
            return free;
        }

        /// <summary>A short shimmer of light on a tile in a dimension (a hider shifted).</summary>
        void Shimmer(int dim, Vector2Int cell)
        {
            if (_propRoot == null || dim < 0 || dim >= _world.universes.ActiveCount) return;
            var sh = new GameObject("Shimmer").transform;
            sh.SetParent(_propRoot, false);
            sh.position = MazeOf(dim).CellCenter(cell) + Vector3.up * 1f;
            for (int k = 0; k < 6; k++)
            {
                float a = k * Mathf.PI / 3f;
                MPart(PrimitiveType.Sphere, sh, new Vector3(Mathf.Cos(a) * 0.6f, Mathf.Sin(a * 2f) * 0.4f, Mathf.Sin(a) * 0.6f), Vector3.one * 0.12f, _propShimmerMat);
            }
            var l = new GameObject("Glow").AddComponent<Light>();
            l.transform.SetParent(sh, false); l.type = LightType.Point; l.range = 3f; l.intensity = 1.6f; l.color = new Color(0.75f, 0.9f, 1f); l.shadows = LightShadows.None;
            SetLayerAll(sh.gameObject, _world.universes.universes[dim].layer);
            _shimmers.Add((sh, Time.time + 3f));
            if (dim == _world.universes.Current) ArcadeSfx.PlayAt(ArcadeSfx.Sound.Shimmer, sh.position, 0.7f);
        }

        /// <summary>A disguise wobbles now and then (every 20-40 s, the same moments on every computer), with a creak.</summary>
        Quaternion WobbleOf(RacePlayer p, float t)
        {
            float since = WobbleSince(p, t);
            if (since < 0f) return Quaternion.identity;
            float a = Mathf.Sin(since * 40f) * 9f * (1f - since / 0.7f);
            return Quaternion.Euler(a, 0f, a * 0.6f);
        }

        /// <summary>Seconds into this hider's current wobble (-1 when it isn't wobbling).</summary>
        float WobbleSince(RacePlayer p, float t)
        {
            if (p == null || t < PropHideTime) return -1f;
            var rng = new System.Random(unchecked((int)p.id * 977 ^ (int)_propSeed));
            float at = PropHideTime;
            while (true)
            {
                at += 20f + (float)rng.NextDouble() * 20f;
                if (at > t) return -1f;
                float since = t - at;
                if (since < 0.7f) return since;
            }
        }

        /// <summary>The creak of a wobbling disguise: heard close by, in its own dimension (yours too).</summary>
        void PropCreaks(float t)
        {
            foreach (var p in Players)
            {
                if (p.seeker || p.left || p.propIndex < 0) continue;
                float since = WobbleSince(p, t);
                if (since < 0f) continue;
                float started = t - since;
                if (_creakHeard.TryGetValue(p.id, out float heard) && Mathf.Abs(heard - started) < 0.05f) continue;
                _creakHeard[p.id] = started;
                if (p.isLocal) { ArcadeSfx.Play(ArcadeSfx.Sound.Creak, 0.5f); InfectedFeed.Add((Loc.T("Your disguise creaked!"), new Color(0.75f, 0.9f, 1f), Time.unscaledTime)); }
                else if (p.dimension == _world.universes.Current && p.ghost != null) ArcadeSfx.PlayAt(ArcadeSfx.Sound.Creak, p.ghost.position + Vector3.up * 0.8f, 1f, 0.9f + 0.2f * (p.id % 5) / 4f);
            }
        }

        /// <summary>Prop Hunt hides hiders' name tags (they'd give the game away).</summary>
        public bool PropHidesTag(RacePlayer p) => Settings.IsPropHunt && !p.seeker && !p.left && State == SessionState.Racing && !_propOver;

        // ---------------- The end ----------------

        /// <summary>Master of Disguise (never found) and Eagle Eye (3 finds, no wrong guess), 3+ real players, not private.</summary>
        void PropHuntResults()
        {
            SetMember(FinishedKey, "1");
            var me = LocalPlayer;
            if (me == null) return;
            bool counts = CountsForArcadeTitles;
            PlayerStats.RecordPropRound(counts && !me.seeker && !me.left, me.finds >= 2, counts && me.finds >= 3 && me.wrongGuesses == 0);
        }

        static int PropRank(RacePlayer p) => p.left ? 2 : p.seeker ? 1 : 0;

        /// <summary>Score time each find adds, and each wrong guess takes away (user's rules, 2026-11-20).</summary>
        public const float PropFindCredit = 30f, PropWrongCost = 5f;

        /// <summary>The moment the score clocks read: now while the round runs, when it ended once it's over.</summary>
        public float PropNow => _propOver && _propOverAt >= 0f ? _propOverAt : Mathf.Min(RaceTime, _propEnd);

        /// <summary>
        /// A player's score time (user's rules, 2026-11-20). The clocks start when the hunt does (after
        /// the hiding phase).
        /// - A hider's counts up while they hide, and stops for good when they're found.
        /// - The first seeker's follows the match clock: the time left on it (4:00 to start, and every
        ///   find by anyone puts 30 s back on it), so it counts down until the match ends and never
        ///   goes below zero from that.
        /// - Every seeker (the first one, and every hider once found) gets +30 s for each find they make
        ///   and -5 s for each wrong guess. The first seeker's wrong guesses only count once there's
        ///   another seeker (a lone seeker has to probe somewhere).
        /// Hiders never found still share 1st, whatever the clocks say.
        /// </summary>
        public float PropScore(RacePlayer p)
        {
            float now = PropNow;
            float extra = PropFindCredit * p.finds - PropWrongCost * p.wrongCounted;
            if (!p.seeker) return Mathf.Max(0f, now - PropHideTime);                          // still hiding: counting up
            if (p.foundAt >= 0f) return Mathf.Max(0f, p.foundAt - PropHideTime) + extra;      // found: hid this long
            return Mathf.Max(0f, _propEnd - now) + extra;                                       // the first seeker: the match clock
        }

        /// <summary>Hiders never found (sharing 1st), then seekers by their score time; anyone who left at the bottom.</summary>
        List<RacePlayer> PropStandings()
        {
            var list = new List<RacePlayer>(Players);
            list.Sort((a, b) =>
            {
                int ra = PropRank(a), rb = PropRank(b);
                if (ra != rb) return ra.CompareTo(rb);
                if (ra == 1)
                {
                    float sa = PropScore(a), sb = PropScore(b);
                    if (Mathf.Abs(sa - sb) >= 0.05f) return sb.CompareTo(sa);
                }
                return a.id.CompareTo(b.id);
            });
            return list;
        }

        bool PropSamePlace(RacePlayer a, RacePlayer b)
        {
            int ra = PropRank(a);
            if (ra != PropRank(b)) return false;
            if (ra != 1) return true;
            return Mathf.Abs(PropScore(a) - PropScore(b)) < 0.05f;
        }

        void PropCleanupObjects()
        {
            if (_propRoot != null) Object.Destroy(_propRoot.gameObject);
            _propRoot = _myDisguise = _targetRing = null;
            _myDisguiseType = -1; _myDisguiseDim = -1;
            foreach (var kv in _ghostDisguises) if (kv.Value.obj != null) Object.Destroy(kv.Value.obj.gameObject);
            _ghostDisguises.Clear();
            _propGlows.Clear(); _propGlowsUsed.Clear();   // (the glows go with _propRoot)
            _decoyObjs.Clear();
            _shimmers.Clear();
            foreach (var m in _propMats) if (m != null) Object.Destroy(m);
            _propMats.Clear();
        }

        void PropHuntCleanup()
        {
            PropCleanupObjects();
            if (_world != null && _world.mover != null) _world.mover.rooted = false;
            foreach (var m in _propMeshes) if (m != null) Object.Destroy(m);
            _propMeshes.Clear();
            _propTypes.Clear();
            _decoys.Clear();
            _propOver = false;
            _frozenUntil = -1f;
            PropActionHint = "";
        }

        // ---------------- Testing without a lobby ----------------

        /// <summary>Test only: a Prop Hunt game with bots and no network. seeker: -1 as the seed picks, 0 a hider, 1 a seeker.</summary>
        public void TestPropHunt(int bots, int botSeed = 7171, int seeker = -1)
        {
            LeaveQuietly();
            var rng = new System.Random(botSeed);
            Settings = MatchSettings.PropHuntPool(rng, bots + 1, true);
            IsPrivate = true;
            long seed = Settings.NewSeedCode();
            var specs = BotRacer.Make(bots, 2.4f, rng, new[] { "Player" });
            BeginRace(1, seed, ServerNow() + RaceLeadInSeconds, new ulong[] { 99 }, 99, specs);
            var me = LocalPlayer;
            if (me == null || seeker < 0 || (seeker == 1) == me.seeker) return;
            var other = Players.Find(p => p.isBot && p.seeker == (seeker == 1));   // (a bot in the role you want: you swap)
            if (other != null) { other.seeker = me.seeker; other.propIndex = other.seeker ? -1 : _infRng.Next(Mathf.Max(1, _propTypes.Count)); }
            me.seeker = seeker == 1;
            me.propIndex = me.seeker ? -1 : _propRng.Next(Mathf.Max(1, _propTypes.Count));
        }

        /// <summary>Test only: how many prop kinds each skin gives Prop Hunt (builds each skin on the current maze).</summary>
        public string TestPropKinds()
        {
            var sb = new System.Text.StringBuilder();
            int old = _world.MazeSkinIndex;
            for (int s = 0; s < MazeWorld.MazeSkinNames.Length; s++)
            {
                _world.SetMatchSkin(s, rebuild: true);
                _world.BuildAllNow();
                BuildPropLibrary();
                sb.Append($"{s} {MazeWorld.MazeSkinNames[s]}: {_propTypes.Count}\n");
            }
            _world.SetMatchSkin(-1, rebuild: true);
            return sb.ToString();
        }
    }
}
