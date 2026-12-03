using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// SPEEDRUN PROTOTYPE (2026-11-18, the user's request: easy to remove). A solo seed loaded from
    /// LOAD SEED with SPEEDRUN on plays with:
    /// - momentum: you start a little slower than normal and every step you chain without stopping
    ///   adds speed, up to <see cref="MaxSpeed"/>; a turn, U-turn or shift pressed near a tile's
    ///   centre keeps all of it and adds <see cref="PerfectBonus"/>, the further from the centre the more it loses (<see cref="KeepFor"/>);
    ///   stopping loses it all (but a wall ahead gives a late window to turn or shift in: <see cref="LateWindow"/>);
    ///   at full momentum a perfect one BOOSTS you above the top for three tiles (fading over the last two),
    ///   and chained perfects stack the boost (<see cref="BoostCap"/>);
    /// - you finish the moment you run through the goal's centre, and pick the key up running
    ///   over it (no need to stop on either);
    /// - a ghost of your best speedrun on that seed (seen in every dimension; tagged with the one it's in);
    /// - splits: at each shift, the time you spent in the dimension you left and where you went,
    ///   against the same split of your best run;
    /// - a speed meter.
    /// Ghost, splits and meter are toggles beside the pause menu. Training runs are practice only:
    /// each seed's best training run lives in memory for the session (gone when the game closes) and never touches the records, titles or stats.
    ///
    /// To remove it: delete this file, TitleScreenSpeedrun.cs, SpeedrunInput.cs and MomentumBar.cs, then the lines marked
    /// "SPEEDRUN PROTOTYPE" in CardinalMover.cs, AntiCheat.cs, MazeGoal.cs, TitleScreen.cs and KeyBindings.cs.
    /// </summary>
    public static class Speedrun
    {
        /// <summary>Speed multipliers: a standing start, what each chained step adds, the top.</summary>
        public const float BaseSpeed = 0.9f, StepGain = 0.1f, MaxSpeed = 1.6f;
        /// <summary>
        /// Timing: how far from a tile's centre a turn or shift is pressed (0 the centre, 1 the edge
        /// between two tiles). Inside the perfect zone it keeps all the built-up speed; beyond it,
        /// the further out the more is lost, down to <see cref="EdgeKeep"/> at the edge.
        /// (Was 0.1 and nothing kept at the edge: too unforgiving.)
        /// </summary>
        public const float PerfectZone = 0.2f, EdgeKeep = 0.2f;

        /// <summary>Share of the built-up speed kept by a turn or shift pressed this far from a tile centre.</summary>
        public static float KeepFor(float offset) => 1f - Mathf.InverseLerp(PerfectZone, 1f, offset) * (1f - EdgeKeep);

        /// <summary>
        /// The late window (user's rule, 2026-11-25): a runner that reaches a centre it can't go on from (a wall
        /// ahead) while wanting to keep going stops there, but holds its momentum for as long as it would have
        /// taken to run on to the tile's edge at the speed it came in at: this share of a step (the far half of
        /// the tile, the late side of the timing scale). A turn or shift pressed in it is timed late, exactly as
        /// it would be on an open tile (perfect just past the centre, then less and less kept), and the runner
        /// carries on with that speed; after it, the stop has cost everything, as before. The faster you come
        /// in, the shorter it is in time, as the early side is.
        /// </summary>
        public const float LateWindow = 0.5f;

        /// <summary>The last timed turn or shift (for the popup): what, how far out, early or late, what it kept.</summary>
        public struct Timing { public string what; public float offset, keep, at, boost; public bool early; }
        public static Timing LastTiming;

        /// <summary>What a perfectly timed turn, U-turn or shift adds on top of keeping all its speed (up to the top).</summary>
        public const float PerfectBonus = 0.1f;

        /// <summary>
        /// BOOST: a perfect turn, U-turn or shift made at full momentum (top speed) adds
        /// <see cref="PerfectBonus"/> above the top for <see cref="BoostTiles"/> tiles: all of it on the first, then
        /// draining away across the second and third (user's rule, 2026-11-27; it was one tile). Another perfect one
        /// while it lasts stacks another on it (at the strength it was earned at) and starts its three tiles again; an
        /// imperfect one, or a stop, drops you back to the top speed. Stacks up to <see cref="BoostCap"/>.
        /// </summary>
        public const float BoostCap = 1.0f;
        /// <summary>How many tiles a boost lasts (full on the first, fading over the rest).</summary>
        public const int BoostTiles = 3;

        /// <summary>
        /// Smooth momentum (user's rule, 2026-11-24): a step's speed doesn't jump at the tile's edge but rises
        /// (or falls) steadily across it, from the step before's speed to this step's. Each step still takes
        /// exactly the time it did (so times, records, replay checks and races are unchanged): only where the
        /// runner is within the step, and the speed shown, follow the ramp. u = how far through the step in
        /// time (0..1); returns how far along the tile.
        /// </summary>
        public static float StepEase(float u, float from, float to)
        {
            u = Mathf.Clamp01(u);
            if (from <= 0f || to <= 0f || Mathf.Abs(to - from) < 1e-4f) return u;
            return (from * u + 0.5f * (to - from) * u * u) / ((from + to) * 0.5f);   // (speed rising in a straight line; the step's average kept)
        }

        /// <summary>The speed shown this far (0..1, in time) through a step that ramps from one speed to another.</summary>
        public static float StepRamp(float u, float from, float to) => Mathf.Lerp(from, to, Mathf.Clamp01(u));

        /// <summary>The fastest a speedrun can go (top speed plus a full boost); the anticheat's limit.</summary>
        public const float TopSpeed = MaxSpeed + BoostCap;

        // The live run's momentum. The rules live in MomentumModel, so a replay (RunReplay) runs exactly the same ones.
        static readonly MomentumModel s_live = new MomentumModel();
        static readonly MomentumModel s_beforeStep = new MomentumModel();

        /// <summary>
        /// The step just begun is taken back (a turn pressed while the runner was still on the tile it had crossed: it turns
        /// there, as in the late window at a wall): the rules go back to their state before it. Returns the speed again.
        /// </summary>
        internal static float TakeBackStep()
        {
            if (!Momentum) return 1f;
            s_live.CopyFrom(s_beforeStep);
            return s_live.Speed;
        }

        /// <summary>The boost above top speed right now (0 if none).</summary>
        public static float Boost => s_live.boost;

        static MazeWorld s_world;
        static long s_seed = -1;
        static GameMode s_mode;

        static MazeWorld s_soloWorld; // the game's world (registered by its goal), for momentum in every solo run

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_world = null; s_soloWorld = null; s_seed = -1; s_live.Reset(); LastTiming = default; }

        // After a step or shift: the popup shows what its timing did.
        static void Popup()
        {
            if (!s_live.timedLast) return;
            LastTiming = new Timing { what = s_live.lastWhat, offset = s_live.lastOffset, keep = s_live.lastKeep, early = s_live.lastEarly,
                                      at = Time.unscaledTime, boost = s_live.lastBoost };
        }

        /// <summary>The goal registers the game's world: momentum, its input timing and its bar are then on for every solo run.</summary>
        public static void UseWorld(MazeWorld world)
        {
            if (world == null || world == s_soloWorld) return;
            s_soloWorld = world;
            SpeedrunInput.Hook();
            MomentumBar.Ensure(world);
            MazeGoal.RunStarted -= ResetMomentum;
            MazeGoal.RunStarted += ResetMomentum;
            MazeGoal.RunStarted -= RunRecorder.Begin;
            MazeGoal.RunStarted += RunRecorder.Begin; // (every solo run is recorded: replay check and ghost)
        }

        static void ResetMomentum() { s_live.Reset(); LastTiming = default; }

        /// <summary>
        /// MOMENTUM is on: every run (solo, online races and the Multiplayer Arcade), but not the tutorial.
        /// </summary>
        public static bool Momentum => s_soloWorld != null && !Tutorial.Active;

        /// <summary>
        /// Multiplayer Arcade rules: the same momentum, but a boost only stacks to <see cref="ArcadeBoostCap"/>
        /// (in a chase, a runaway 2.6× runner would be uncatchable, or a chaser inescapable).
        /// </summary>
        public static bool ArcadeMomentum => s_soloWorld != null && (MultiplayerSession.InArcade || s_soloWorld.CurrentArcade != ArcadeMode.None);
        public const float ArcadeBoostCap = 0.2f;

        /// <summary>The run is recorded (for its replay check and ghost): solo runs only, not online races or the arcade.</summary>
        public static bool Recording => Momentum && !MultiplayerSession.InMatch && !ArcadeMomentum && !WebEdition.On;   // (the web: runs aren't recorded: nothing to replay or check)

        /// <summary>
        /// Lose all momentum now (an arcade catch: infected, handed the bomb, robbed of the key): back to
        /// a standing start's speed. Returns the new speed multiplier.
        /// </summary>
        public static float LoseMomentum()
        {
            s_live.Reset();
            LastTiming = default;
            return Momentum ? s_live.Speed : 1f;
        }

        /// <summary>The same, for the anticheat (which knows its world).</summary>
        public static bool MomentumFor(MazeWorld world) => world != null && world == s_soloWorld && Momentum;

        /// <summary>LOAD SEED: this seed (and mode) is a speedrun from now on, or (on = false) not.</summary>
        public static void Arm(MazeWorld world, long seed, GameMode mode, bool on)
        {
            s_world = world;
            s_seed = on ? seed : -1;
            s_mode = mode;
            s_live.Reset();
            if (on) { SpeedrunDriver.Ensure(world); SpeedrunInput.Hook(); }
        }

        /// <summary>Is the maze being played a TRAINING run? (The armed seed, solo, not a challenge or the tutorial.) Training adds the ghost, splits and session bests to momentum.</summary>
        public static bool Active => s_world != null && s_seed >= 0 && s_world.CurrentSeedCode == s_seed && s_world.CurrentMode == s_mode
                                     && !MultiplayerSession.InMatch && !s_world.SecretSeed && !Tutorial.Active;

        /// <summary>The speed multiplier of the step under way (for the meter).</summary>
        public static float CurrentSpeed => s_live.Speed;

        internal static MazeWorld World => s_world;
        internal static long Seed => s_seed;
        internal static GameMode Mode => s_mode;

        /// <summary>
        /// The walking speed multiplier for a step that's starting (1 outside a speedrun).
        /// <paramref name="chained"/>: the last step ended this frame (no stop); <paramref name="turn"/>:
        /// 0 straight on, 1 a side turn at this corner, 2 a turn right round. <paramref name="turnOffset"/>:
        /// how far from a tile centre the turn was pressed (0..1), <paramref name="turnEarly"/> before it.
        /// </summary>
        public static float StepSpeed(bool chained, int turn, float turnOffset = 0f, bool turnEarly = false, bool judged = false)
        {
            if (!Momentum) return 1f;
            s_live.boostCap = ArcadeMomentum ? ArcadeBoostCap : BoostCap;
            s_beforeStep.CopyFrom(s_live);   // (so the step can be taken back: TakeBackStep)
            float v = s_live.Step(chained, turn, turnOffset, turnEarly, judged);
            Popup();
            return v;
        }

        /// <summary>
        /// A turn pressed mid-walk, this far from a tile centre (0..1): timed (and popped up) the moment
        /// it's pressed, and the step under way changes speed at once. <paramref name="kind"/>: 1 a side
        /// turn, 2 right round. <paramref name="held"/>: pressed in the <see cref="LateWindow"/> (no step
        /// under way: its speed is for the step it starts). Returns the new speed multiplier (1 outside a speedrun).
        /// </summary>
        public static float TurnSpeed(float offset, bool early, int kind, bool held = false)
        {
            if (!Momentum) return 1f;
            s_live.boostCap = ArcadeMomentum ? ArcadeBoostCap : BoostCap;
            float v = s_live.Turn(offset, early, kind, held);
            Popup();
            return v;
        }

        /// <summary>
        /// A shift pressed mid-walk, this far from a tile centre (0..1): it costs speed by its timing.
        /// <paramref name="held"/>: pressed in the <see cref="LateWindow"/>. Returns the new speed multiplier
        /// (1 outside a speedrun).
        /// </summary>
        public static float ShiftSpeed(float offset, bool early, bool held = false)
        {
            if (!Momentum) return 1f;
            s_live.boostCap = ArcadeMomentum ? ArcadeBoostCap : BoostCap;
            float v = s_live.Shift(offset, early, held);
            Popup();
            return v;
        }

        // ---------------- Tools (toggles beside the pause menu, remembered) ----------------

        const string P = "Lenticular.Speedrun.";
        public static bool ShowGhost { get => PlayerPrefs.GetInt(P + "Ghost", 1) == 1; set { PlayerPrefs.SetInt(P + "Ghost", value ? 1 : 0); PlayerPrefs.Save(); } }
        public static bool ShowSplits { get => PlayerPrefs.GetInt(P + "Splits", 1) == 1; set { PlayerPrefs.SetInt(P + "Splits", value ? 1 : 0); PlayerPrefs.Save(); } }

        /// <summary>
        /// The goal is reached in a training run: a verified run with a better score than the best you're
        /// racing (this session's training best or your personal record) becomes this session's best,
        /// with its ghost and splits from its recording. Returns true if it did; <paramref name="previous"/>
        /// is the best before it (null if none).
        /// </summary>
        public static bool Finish(float time, int shifts, int minShifts, bool verified, RunReplay replay, out SpeedrunBest previous)
        {
            previous = null;
            var d = SpeedrunDriver.Instance;
            return d != null && d.Finish(time, shifts, minShifts, verified, replay, out previous);
        }
    }

    /// <summary>A best run on a seed: its time, shifts and splits, and its recording replayed (the ghost; null if it has none).</summary>
    public class SpeedrunBest
    {
        public float time;
        public int shifts;
        public float[] splits = new float[0];
        public RunReplay replay;
        public bool fromRecord; // (your personal record's run, not a training run)
    }

    /// <summary>SPEEDRUN PROTOTYPE: plays the best run's ghost (from its recording) and draws the splits.</summary>
    public class SpeedrunDriver : MonoBehaviour
    {
        public static SpeedrunDriver Instance { get; private set; }
        const float GhostAlpha = 0.35f;
        const float SplitShowSeconds = 3.5f;
        const float TimingShowSeconds = 1.4f;

        MazeWorld _world;
        // This run so far.
        readonly List<float> _splits = new List<float>();
        // The best run being raced on the seed being played (null if none yet).
        SpeedrunBest _best;
        string _bestKey;
        // The ghost.
        Transform _ghost;
        RemoteRunner _ghostRunner;
        int _ghostSkin = -1;
        // The split just made (shown for a moment): the time spent in the dimension you left, and where you went.
        float _splitShownAt = -10f, _splitTime, _splitDelta;
        int _splitIndex, _splitFrom, _splitTo;
        bool _splitHasDelta;
        int _lastDim;   // the dimension you were in last frame (the one a shift leaves)
        float _segStart; // the run clock when you entered this dimension
        bool _ghostOtherDim;
        int _ghostDim;
        GUIStyle _style, _small, _tag, _timing;

        public static void Ensure(MazeWorld world)
        {
            if (Instance != null) { Instance._world = world; Instance._bestKey = null; return; } // (reload: the record may have changed)
            var go = new GameObject("Speedrun (prototype)");
            Instance = go.AddComponent<SpeedrunDriver>();
            Instance._world = world;
        }

        void OnEnable()
        {
            MazeGoal.RunStarted += OnRunStarted;
        }

        void OnDisable()
        {
            MazeGoal.RunStarted -= OnRunStarted;
            if (_world != null && _world.universes != null) _world.universes.Changed -= OnShift;
        }

        void Start()
        {
            if (_world != null) _world.universes.Changed += OnShift;
            OnRunStarted();
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        static string Folder => Path.Combine(Application.persistentDataPath, "speedrun");
        static string KeyFor(long seed, GameMode mode) => $"{seed}_{(int)mode}";

        void OnRunStarted()
        {
            _splits.Clear();
            _splitShownAt = -10f;
            _segStart = 0f;
        }

        void OnShift(int to)
        {
            int from = _lastDim;
            _lastDim = to;
            if (!Speedrun.Active || _world.goal == null || !_world.goal.Timing || _world.goal.Solved || TitleScreen.IsOpen) return;
            float t = _world.goal.Elapsed;
            _splits.Add(t);
            int k = _splits.Count - 1;
            // The split is the time spent in the dimension just left; against the same split of your best run.
            _splitIndex = _splits.Count;
            _splitTime = t - _segStart;
            _segStart = t;
            _splitFrom = from;
            _splitTo = to;
            _splitHasDelta = _best != null && _best.splits != null && k < _best.splits.Length;
            if (_splitHasDelta) _splitDelta = _splitTime - (_best.splits[k] - (k > 0 ? _best.splits[k - 1] : 0f));
            _splitShownAt = Time.unscaledTime;
        }

        // Training is practice only: each seed's best training run (with its ghost and splits) lives
        // in memory for this session and is gone when the game closes. Nothing is saved.
        static readonly Dictionary<string, SpeedrunBest> s_sessionBests = new Dictionary<string, SpeedrunBest>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetSession()
        {
            s_sessionBests.Clear();
            // Builds before training became session-only saved best runs to disk: clear them out.
            try { if (Directory.Exists(Folder)) Directory.Delete(Folder, true); } catch (Exception) { }
        }

        float ScoreOf(SpeedrunBest b) =>
            MatchSettings.SoloScore(b.time, b.shifts, _world != null ? _world.goal.minShifts : 0, _world != null ? _world.CurrentDifficulty : MazeDifficulty.Normal);

        /// <summary>
        /// The best run to race on the seed being played: this session's training best or your personal
        /// record (with its saved ghost), whichever scores better.
        /// </summary>
        void EnsureBestLoaded()
        {
            string key = KeyFor(Speedrun.Seed, Speedrun.Mode);
            if (key == _bestKey) return;
            _bestKey = key;
            s_sessionBests.TryGetValue(key, out var session);
            SpeedrunBest record = null;
            var entry = RecordBook.Best(Speedrun.Seed, Speedrun.Mode);
            if (entry != null)
            {
                record = new SpeedrunBest { time = entry.time, shifts = entry.shifts, fromRecord = true };
                var log = RecordBook.LoadGhost(Speedrun.Seed, Speedrun.Mode);
                if (log != null)
                {
                    var rep = new RunReplay(log, null, _world.goal.endCell); // (a ghost: no wall checks needed)
                    record.replay = rep;
                    record.splits = rep.Splits.ToArray();
                }
            }
            _best = session == null ? record : record == null ? session : ScoreOf(record) <= ScoreOf(session) ? record : session;
            DestroyGhost(); // (a different run: its own ghost)
        }

        /// <summary>A verified training run with a better SCORE (time plus the solo shift penalty) than the best being raced becomes this session's best.</summary>
        public bool Finish(float time, int shifts, int minShifts, bool verified, RunReplay replay, out SpeedrunBest previous)
        {
            EnsureBestLoaded();
            previous = _best;
            var diff = _world != null ? _world.CurrentDifficulty : MazeDifficulty.Normal;
            float score = MatchSettings.SoloScore(time, shifts, minShifts, diff);
            if (!verified || (_best != null && score >= MatchSettings.SoloScore(_best.time, _best.shifts, minShifts, diff))) return false;
            var best = new SpeedrunBest { time = time, shifts = shifts };
            if (replay != null && replay.Ok) { best.replay = replay; best.splits = replay.Splits.ToArray(); }
            else best.splits = _splits.ToArray();
            s_sessionBests[_bestKey] = best;
            _best = best;
            DestroyGhost();
            return true;
        }

        void Update()
        {
            if (_world == null || !Speedrun.Active)
            {
                if (_ghost != null) _ghost.gameObject.SetActive(false);
                return;
            }
            EnsureBestLoaded();
            DriveGhost(_world.goal);
            _lastDim = _world.universes.Current;
        }

        /// <summary>The best run's ghost, where it was at this moment of its run (in every dimension; a tag says which it's in when it isn't yours).</summary>
        void DriveGhost(MazeGoal goal)
        {
            bool show = Speedrun.ShowGhost && _best != null && _best.replay != null && !TitleScreen.IsOpen;
            if (!show) { if (_ghost != null) _ghost.gameObject.SetActive(false); return; }
            EnsureGhost();

            float t = goal.Timing || goal.Solved ? goal.Elapsed : 0f;
            _best.replay.At(t, out var cellPos, out int facing, out int dim);
            var maze = _world.universes.CurrentUniverse.maze;
            var o = maze.CellCenter(Vector2Int.zero);
            var ex = maze.CellCenter(Vector2Int.right) - o;
            var ey = maze.CellCenter(Vector2Int.up) - o;
            var pos = o + ex * cellPos.x + ey * cellPos.y;
            pos.y = _world.mover.transform.position.y;
            float yaw = Mathf.LerpAngle(_ghost.eulerAngles.y, ((Cardinal)facing).Yaw(), 1f - Mathf.Exp(-Time.deltaTime * 18f)); // (turns smoothly)
            _ghostDim = dim;
            _ghostOtherDim = _ghostDim != _world.universes.Current;

            _ghost.gameObject.SetActive(true);
            _ghost.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            _ghostRunner.IsMoving = _best.replay.MovingAt(t);
        }

        void EnsureGhost()
        {
            int skin = _world.RunnerIndex;
            if (_ghost != null && _ghostSkin == skin) return;
            DestroyGhost();
            var go = new GameObject("Speedrun ghost");
            go.layer = _world.mover.gameObject.layer;
            _ghostRunner = go.AddComponent<RemoteRunner>();
            _ghostRunner.alpha = GhostAlpha;
            _ghostRunner.moveSpeed = _world.mover.moveSpeed * Speedrun.TopSpeed;
            var avatar = RunnerLibrary.Build(skin, go.transform, go.layer, _world.litShader, _world.watercolorShader, _world.auraShader);
            RemoteRunner.MakeSeeThrough(avatar, _world.litShader, GhostAlpha);
            _ghost = go.transform;
            _ghostSkin = skin;
        }

        void DestroyGhost()
        {
            if (_ghost != null) { RunnerLibrary.ReleaseOwned(_ghost); Destroy(_ghost.gameObject); }
            _ghost = null;
            _ghostRunner = null;
            _ghostSkin = -1;
        }

        // ---------------- Speed meter and splits ----------------

        void OnGUI()
        {
            if (_world == null || !Speedrun.Active || TitleScreen.IsOpen || MazeHud.HiddenForCapture) return;
            UiScale.Begin();
            if (_style == null)
            {
                _style = new GUIStyle(GUI.skin.label) { fontSize = 44, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _small = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _tag = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                _timing = new GUIStyle(GUI.skin.label) { fontSize = 26, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
                UiLook.Face(_style); UiLook.Face(_small); UiLook.Face(_tag); UiLook.Face(_timing); // (some are drawn with GUI.Label directly: the real bold font)
            }

            // (The momentum bar and the turn / shift timing are drawn by MomentumBar, in every solo run.)

            // The ghost's tag, when it's in a different dimension from you: which one.
            if (Speedrun.ShowGhost && _ghost != null && _ghost.gameObject.activeSelf && _ghostOtherDim)
            {
                var cam = _world.universes.viewCamera != null ? _world.universes.viewCamera : Camera.main;
                if (cam != null)
                {
                    var sp = cam.WorldToScreenPoint(_ghost.position + Vector3.up * 2.4f);
                    if (sp.z > 0f)
                    {
                        // Screen pixels to the scaled GUI space, kept on screen (off screen it points the way).
                        var gp = new Vector2(sp.x, Screen.height - sp.y) * (UiScale.H / Screen.height);
                        gp.x = Mathf.Clamp(gp.x, 120f, UiScale.W - 120f);
                        gp.y = Mathf.Clamp(gp.y, 250f, UiScale.H - 110f);
                        var tr = new Rect(gp.x - 110f, gp.y - 34f, 220f, 34f);
                        Fill(tr, new Color(0f, 0f, 0f, 0.6f));
                        Fill(new Rect(tr.x, tr.y, 8f, tr.height), DimColor(_ghostDim));
                        _tag.normal.textColor = Color.Lerp(DimColor(_ghostDim), Color.white, 0.35f);
                        TextFit.Label(new Rect(tr.x + 8f, tr.y, tr.width - 8f, tr.height), Loc.F($"GHOST · {DimName(_ghostDim)}"), _tag);
                    }
                }
            }

            if (Speedrun.ShowSplits && Time.unscaledTime - _splitShownAt < SplitShowSeconds)
            {
                // The split just made: the time spent in the dimension you left, where you went, and
                // against the same split of your best run (green ahead, red behind).
                float a = Mathf.Clamp01((SplitShowSeconds - (Time.unscaledTime - _splitShownAt)) / 0.5f);
                var r = new Rect((UiScale.W - 760f) / 2f, 150f, 760f, 112f);
                Fill(r, new Color(0f, 0f, 0f, 0.7f * a));
                Fill(new Rect(r.x, r.y, r.width / 2f, 6f), WithA(DimColor(_splitFrom), a));
                Fill(new Rect(r.center.x, r.y, r.width / 2f, 6f), WithA(DimColor(_splitTo), a));

                _small.normal.textColor = new Color(1f, 1f, 1f, 0.85f * a);
                TextFit.Label(new Rect(r.x, r.y + 12f, r.width, 36f),
                    Loc.F($"SPLIT {_splitIndex}   ·   {DimName(_splitFrom)}  →  {DimName(_splitTo)}"), _small);

                string delta = _splitHasDelta ? $"     {(_splitDelta <= 0f ? "−" : "+")}{Mathf.Abs(_splitDelta):0.00}" : "";
                _style.normal.textColor = !_splitHasDelta ? new Color(1f, 1f, 1f, a)
                    : _splitDelta <= 0f ? new Color(0.45f, 1f, 0.55f, a) : new Color(1f, 0.45f, 0.4f, a);
                TextFit.Label(new Rect(r.x, r.y + 48f, r.width, 56f), $"{Clock(_splitTime)}{delta}", _style);
            }
        }

        /// <summary>A dimension as the map names it: its number and colour name.</summary>
        string DimName(int i)
        {
            var u = _world.universes.universes;
            if (i < 0 || i >= u.Length) return "?";
            return string.IsNullOrEmpty(u[i].name) ? $"{i + 1}" : $"{i + 1} · {Loc.Upper(Palettes.Shown(u[i].name))}";
        }

        Color DimColor(int i)
        {
            var u = _world.universes.universes;
            if (i < 0 || i >= u.Length) return Color.white;
            var c = u[i].color; c.a = 1f;
            return c;
        }

        static Color WithA(Color c, float a) { c.a = a; return c; }

        static string Clock(float t) => TimeFormat.Thousandths(t);
        static string PerfectBonusText => Speedrun.PerfectBonus.ToString("0.0") + "×";

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
