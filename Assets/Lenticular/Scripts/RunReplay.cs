using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The momentum rules as a model with its own state, so the live run (Speedrun) and a replay of a
    /// recorded run (RunReplay) run exactly the same code.
    /// </summary>
    public class MomentumModel
    {
        public float speed = Speedrun.BaseSpeed;
        public float boost;      // the boost above top speed right now (fading: see boostPeak)
        public float boostPeak;  // the boost as earned (multiples of PerfectBonus): what a chained perfect stacks on
        public int boostAge;     // tiles of it run so far (0: its first, at full strength)
        public int boostLeft;    // steps still to start before its first tile (1: it was earned for the tile ahead)
        public float lapsed;     // a boost that ran out as this step began (a perfect timed on that centre still stacks on it)
        /// <summary>How far a boost can stack above the top (the Multiplayer Arcade allows less: see Speedrun.ArcadeBoostCap).</summary>
        public float boostCap = Speedrun.BoostCap;
        /// <summary>
        /// How many tiles a boost lasts (user's rule, 2026-11-27: three, at full strength for the first and fading away
        /// over the second and third). Runs recorded before it (recording version 3 and earlier) replay with one.
        /// </summary>
        public int boostTiles = Speedrun.BoostTiles;

        // What the last step or shift's timing did (for the popup).
        public bool timedLast;
        public string lastWhat;   // TURN, U-TURN or SHIFT: kept in English (whoever draws it translates it, with Loc.T)
        public float lastOffset, lastKeep, lastBoost;
        public bool lastEarly;

        public float Speed => speed + boost;

        public void Reset() { speed = Speedrun.BaseSpeed; ClearBoost(); lapsed = 0f; timedLast = false; }

        /// <summary>Take another model's state (a step taken back goes back to the state before it: see CardinalMover.TryTakeBackForTurn).</summary>
        public void CopyFrom(MomentumModel o)
        {
            speed = o.speed; boost = o.boost; boostPeak = o.boostPeak; boostAge = o.boostAge; boostLeft = o.boostLeft; lapsed = o.lapsed;
        }

        void ClearBoost() { boost = 0f; boostPeak = 0f; boostAge = 0; boostLeft = 0; }

        /// <summary>
        /// How much of a boost is left on a tile of it: all of it on the first; then, for a three-tile boost, half as the
        /// second begins and none by the end of the third (each step's speed ramps smoothly from the last's, StepEase, so it
        /// drains away steadily across the second and third tiles rather than in steps).
        /// </summary>
        float BoostShare(int age) => boostTiles <= 1 ? (age == 0 ? 1f : 0f) : Mathf.Clamp01(1f - age / (float)(boostTiles - 1));

        /// <summary>
        /// A step starts. <paramref name="turn"/>: 0 straight on, 1 a side turn, 2 right round. Returns its speed.
        /// <paramref name="judged"/>: this corner's turn was already timed at its press (<see cref="Turn"/>,
        /// recordings from version 2): the step keeps the speed that press earned.
        /// </summary>
        public float Step(bool chained, int turn, float turnOffset, bool turnEarly, bool judged = false)
        {
            timedLast = false;
            TickBoost();
            if (!chained) { speed = Speedrun.BaseSpeed; ClearBoost(); lapsed = 0f; } // from a standstill
            else if (judged) { }                                                // (timed at the press: no change here)
            else if (turn == 1) Lose(Loc.Mark("TURN"), turnOffset, turnEarly);           // a turn keeps what its timing earns
            else if (turn == 2) Lose(Loc.Mark("U-TURN"), turnOffset, turnEarly);         // so does turning right round (back key)
            else speed = Mathf.Min(Speedrun.MaxSpeed, speed + Speedrun.StepGain); // straight on: faster
            return Speed;
        }

        /// <summary>
        /// A shift mid-walk: it costs (or earns) speed by its timing. Returns the new speed.
        /// <paramref name="held"/>: pressed in the late window at a wall (Speedrun.LateWindow): no step is under
        /// way, so its speed (and any boost) is for the step it lets you start.
        /// </summary>
        public float Shift(float offset, bool early, bool held = false)
        {
            timedLast = false;
            Lose(Loc.Mark("SHIFT"), offset, early, nextTile: early || held); // (just before a centre: the boost is for the tile ahead)
            return Speed;
        }

        /// <summary>
        /// A turn pressed mid-walk (user's rule, 2026-11-20): timed the moment it's pressed, like a shift;
        /// the step under way changes speed at once. <paramref name="kind"/>: 1 a side turn, 2 right round.
        /// <paramref name="held"/>: pressed in the late window at a wall (its speed is for the step after the turn).
        /// Returns the new speed.
        /// </summary>
        public float Turn(float offset, bool early, int kind, bool held = false)
        {
            timedLast = false;
            Lose(kind == 2 ? Loc.Mark("U-TURN") : Loc.Mark("TURN"), offset, early, nextTile: early || held); // (before a centre: the boost is for the tile after the turn)
            return Speed;
        }

        /// <summary>A step begins: the boost moves on a tile (fading, or running out).</summary>
        void TickBoost()
        {
            lapsed = 0f;
            if (boostLeft > 0) { boostLeft--; return; }   // (earned for the tile ahead: this is its first)
            if (boostPeak <= 0f) { boost = 0f; return; }
            boostAge++;
            if (boostAge >= boostTiles) { lapsed = boostPeak; ClearBoost(); return; }   // run out
            boost = boostPeak * BoostShare(boostAge);
        }

        void Lose(string what, float offset, bool early, bool nextTile = false)
        {
            float keep = Speedrun.KeepFor(offset);
            bool perfect = keep >= 0.999f;
            float boostBefore = boost;
            if (perfect && speed >= Speedrun.MaxSpeed - 0.001f)
            {
                // Full momentum: boost above the top, for boostTiles tiles from here, fading after the first (stacking on a
                // boost still running, even one fading, at the strength it was earned at; or on one whose last tile ended at
                // the centre this was timed on: a turn, or a shift just past it).
                float stackOn = Mathf.Max(boostPeak, nextTile ? 0f : lapsed);
                boostPeak = Mathf.Min(boostCap, stackOn + Speedrun.PerfectBonus);
                boost = boostPeak;
                boostAge = 0;
                boostLeft = nextTile ? 1 : 0;
                boostBefore = stackOn;
            }
            else
            {
                if (perfect) speed = Mathf.Min(Speedrun.MaxSpeed, speed + Speedrun.PerfectBonus);   // perfect: faster
                else { speed = Speedrun.BaseSpeed + (speed - Speedrun.BaseSpeed) * keep; ClearBoost(); } // off-centre: slower, boost gone
            }
            lapsed = 0f;
            timedLast = true; lastWhat = what; lastOffset = offset; lastKeep = keep; lastEarly = early;
            lastBoost = boost > boostBefore ? boost : 0f;
        }
    }

    /// <summary>
    /// A recorded run: what the runner did, on the runner's own clock (seconds of game time since the
    /// run began). Small (a few KB): every step (where from, which way, which dimension, how fast),
    /// every turn and shift press (exactly when), when each shift took effect, falls back to the start,
    /// and the finish. Rebuilt exactly into a ghost, and replayed to verify the run.
    /// </summary>
    public class RunLog
    {
        public enum Kind : byte { Step = 0, Shift = 1, TurnPress = 2, Reset = 3, Finish = 4, Start = 5, Back = 6 }   // (Start: when the official clock started; Back, version 5: the step under way was taken back)

        public struct Ev
        {
            public Kind k;
            public double t;    // Step: when it began. Shift: when it took effect. TurnPress: when pressed. Reset / Finish: when.
            public double t2;   // Shift: when it was pressed. TurnPress (version 2): when its speed change took effect.
            public int a, b;    // Step: cell (packed), facing | dimension << 4. Shift: from, to. TurnPress: quarter turns, and (version 2) the turn it was timed as (0 none). Reset: cell, facing.
            public float s;     // Step: its speed. Shift: the speed after it (0 standing). TurnPress (version 2): the speed after it (0 not timed). Finish: the official time.
        }

        /// <summary>
        /// 1: a turn was timed when the runner took it at the corner. 2 (2026-11-20): a turn is timed the
        /// moment it's pressed, and the step under way changes speed then. 3 (2026-11-25): the late window at a
        /// wall (Speedrun.LateWindow): a turn or shift pressed in it is marked (HeldTurn, HeldShift), and so is
        /// the step that carries on from it with its speed (FromHold). 4 (2026-11-27): a boost lasts three tiles,
        /// fading over the last two (Speedrun.BoostTiles; it was one). 5 (2026-12-02): a turn pressed before the runner
        /// is past the tile it just crossed turns there (Back: the step under way is taken back, and the turn is timed in
        /// that tile's late window, as at a wall). Each recording keeps its own version and is replayed by its own rule.
        /// </summary>
        public const int Version = 5;

        /// <summary>Version 3 marks: in a TurnPress's b (a turn timed in the late window), in a Shift's b (a
        /// shift timed in it), in a Step's b (a step that carried on from it, keeping its speed).</summary>
        public const int HeldTurn = 4, HeldShift = 0x100, FromHold = 0x1000;
        public int version = Version;
        public float cellSize, moveSpeed;
        public int startCell, startFacing, startDim;
        public bool interrupted;                  // the title screen opened mid-run (not replayable)
        public readonly List<Ev> ev = new List<Ev>();

        public static int Pack(Vector2Int c) => c.x | (c.y << 12);
        public static Vector2Int Unpack(int p) => new Vector2Int(p & 0xFFF, p >> 12);

        /// <summary>
        /// The run's start on its own clock: when the official clock started (its Start event; recordings
        /// from before 2026-11-20 have none: their first step or shift).
        /// </summary>
        public double RunStart
        {
            get
            {
                foreach (var e in ev) if (e.k == Kind.Start) return e.t;
                foreach (var e in ev) if (e.k == Kind.Step || e.k == Kind.Shift) return e.k == Kind.Shift ? e.t2 : e.t;
                return 0;
            }
        }

        public bool Finished => ev.Count > 0 && ev[ev.Count - 1].k == Kind.Finish;
        public float OfficialTime => Finished ? ev[ev.Count - 1].s : -1f;

        // ---------------- Saving: compact binary, gzipped ----------------

        public byte[] ToBytes()
        {
            using var ms = new MemoryStream();
            using (var gz = new GZipStream(ms, System.IO.Compression.CompressionLevel.Optimal, true))
            using (var w = new BinaryWriter(gz))
            {
                w.Write(version); w.Write(cellSize); w.Write(moveSpeed);
                w.Write(startCell); w.Write((byte)startFacing); w.Write((byte)startDim); w.Write(interrupted);
                w.Write(ev.Count);
                foreach (var e in ev)
                {
                    w.Write((byte)e.k); w.Write(e.t); w.Write(e.k == Kind.Shift || e.k == Kind.TurnPress ? e.t2 : 0d);
                    w.Write(e.a); w.Write(e.b); w.Write(e.s);
                }
            }
            return ms.ToArray();
        }

        public static RunLog FromBytes(byte[] bytes)
        {
            try
            {
                using var ms = new MemoryStream(bytes);
                using var gz = new GZipStream(ms, CompressionMode.Decompress);
                using var r = new BinaryReader(gz);
                int version = r.ReadInt32();
                if (version < 1 || version > Version) return null;
                var log = new RunLog { version = version, cellSize = r.ReadSingle(), moveSpeed = r.ReadSingle(), startCell = r.ReadInt32(),
                                       startFacing = r.ReadByte(), startDim = r.ReadByte(), interrupted = r.ReadBoolean() };
                int n = r.ReadInt32();
                if (n < 0 || n > 200000) return null;
                for (int i = 0; i < n; i++)
                    log.ev.Add(new Ev { k = (Kind)r.ReadByte(), t = r.ReadDouble(), t2 = r.ReadDouble(), a = r.ReadInt32(), b = r.ReadInt32(), s = r.ReadSingle() });
                return log;
            }
            catch (Exception) { return null; }
        }
    }

    /// <summary>
    /// Records the run being played (solo runs with momentum): the runner reports each step, press,
    /// shift and fall; the goal reports the finish. A new log starts with every run.
    /// </summary>
    public static class RunRecorder
    {
        public static RunLog Current { get; private set; }
        static bool s_header;
        const int MaxEvents = 100000;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; s_header = false; }

        /// <summary>A run starts from scratch (a new maze or a restart).</summary>
        public static void Begin() { Current = new RunLog(); s_header = false; }

        /// <summary>The title screen opened mid-run: the recording can't be replayed exactly.</summary>
        public static void Interrupt() { if (Current != null) Current.interrupted = true; }

        static bool Ready(CardinalMover m)
        {
            if (Current == null || !Speedrun.Recording || m == null || m.universes == null) return false;
            if (Current.ev.Count >= MaxEvents) { Current.interrupted = true; return false; }
            if (!s_header)
            {
                // Where the run starts: the runner as it is before its first recorded event.
                var maze = m.universes.CurrentUniverse.maze;
                Current.cellSize = maze != null ? maze.cellSize : 3f;
                Current.moveSpeed = m.moveSpeed;
                Current.startCell = RunLog.Pack(m.Cell);
                Current.startFacing = (int)m.Facing;
                Current.startDim = m.universes.Current;
                s_header = true;
            }
            return true;
        }

        /// <param name="fromHold">It carried on from the late window at a wall, keeping the speed a press there earned.</param>
        public static void Step(CardinalMover m, double t, Vector2Int from, Cardinal facing, int dim, float speed, bool fromHold = false)
        {
            if (!Ready(m)) return;
            Current.ev.Add(new RunLog.Ev { k = RunLog.Kind.Step, t = t, a = RunLog.Pack(from), b = (int)facing | (dim << 4) | (fromHold ? RunLog.FromHold : 0), s = speed });
        }

        /// <param name="applied">When the speed change took effect (the runner's clock).</param>
        /// <param name="kind">The turn it was timed as (1 a side turn, 2 right round); 0 not timed.</param>
        /// <param name="speed">The speed it earned (0 not timed).</param>
        /// <param name="held">Timed in the late window at a wall.</param>
        public static void TurnPress(CardinalMover m, double t, double applied, int quarterTurns, int kind, float speed, bool held = false)
        {
            if (!Ready(m)) return;
            Current.ev.Add(new RunLog.Ev { k = RunLog.Kind.TurnPress, t = t, t2 = applied, a = quarterTurns, b = kind | (held ? RunLog.HeldTurn : 0), s = speed });
        }

        /// <param name="held">Timed in the late window at a wall.</param>
        public static void Shift(CardinalMover m, double applied, double pressed, int from, int to, float speedIfMoving, bool held = false)
        {
            if (!Ready(m)) return;
            Current.ev.Add(new RunLog.Ev { k = RunLog.Kind.Shift, t = applied, t2 = pressed, a = from, b = to | (held ? RunLog.HeldShift : 0), s = speedIfMoving });
        }

        /// <summary>The step under way was taken back at t: the runner turns on the tile it had just crossed (version 5).</summary>
        public static void TakeBack(CardinalMover m, double t)
        {
            if (!Ready(m)) return;
            Current.ev.Add(new RunLog.Ev { k = RunLog.Kind.Back, t = t });
        }

        public static void Reset(CardinalMover m, double t, Vector2Int cell, Cardinal facing, int dim)
        {
            if (!Ready(m)) return;
            Current.ev.Add(new RunLog.Ev { k = RunLog.Kind.Reset, t = t, a = RunLog.Pack(cell), b = (int)facing | (dim << 4) });
        }

        /// <summary>The official clock started at t (the runner's clock): the run's time is measured from here.</summary>
        public static void ClockStart(CardinalMover m, double t)
        {
            if (!Ready(m)) return;
            foreach (var e in Current.ev) if (e.k == RunLog.Kind.Start) return;
            Current.ev.Add(new RunLog.Ev { k = RunLog.Kind.Start, t = t });
        }

        public static void Finish(CardinalMover m, double t, float officialTime)
        {
            if (!Ready(m)) return;
            Current.ev.Add(new RunLog.Ev { k = RunLog.Kind.Finish, t = t, s = officialTime });
        }
    }

    /// <summary>
    /// Turns a RunLog back into the run: replays it through the maze and the momentum rules to check
    /// it (every step legal, never started before the last one ended, every speed exactly what its
    /// presses earn), and gives the runner's position, facing and dimension at any moment (the ghost).
    /// </summary>
    public class RunReplay
    {
        struct Seg { public double t; public float p, dur, speed, boost; }   // from time t, progress p, at this step duration (and momentum speed, boost)
        class StepRec
        {
            public double start, end;
            public Vector2Int from, to;
            public int facing, dim;
            public float speed;
            public float fromSpeed;   // smooth momentum: the speed the step ramps up (or down) from (the step before's, if it chained on)
            public StepRec before;    // the step before it (null after a fall or at the start)
            public bool chained;      // it carried straight on from that one
            public readonly MomentumModel modelBefore = new MomentumModel();   // the rules' state before it (a Back undoes it)
            public readonly List<Seg> segs = new List<Seg>();

            public Seg SegAt(double t)
            {
                var g = segs[0];
                foreach (var s in segs) if (s.t <= t) g = s;
                return g;
            }

            public float ProgressAt(double t)
            {
                var g = SegAt(t);
                return g.p + (float)((t - g.t) / g.dur);
            }
        }

        readonly List<StepRec> _steps = new List<StepRec>();
        readonly List<(double t, int dim)> _dims = new List<(double, int)>();
        readonly List<(double t, Vector2Int cell, int facing)> _resets = new List<(double, Vector2Int, int)>();
        public RunLog Log { get; }
        public double RunStart { get; private set; }
        public double FinishAt { get; private set; } = -1;
        public bool Ok { get; private set; }
        public string Reason { get; private set; } = "";
        public readonly List<float> Splits = new List<float>(); // run time of each shift

        /// <summary>A turn or shift's timing, as the run's momentum rules judged it (what the ring's pop-up showed).</summary>
        public struct TimingMark
        {
            public float at;        // run time of the press (when the timing was made: the pop-up shows here)
            public float effectAt;  // run time the runner took it (a turn: at the tile centre; a shift: at once)
            public string what;     // TURN, U-TURN or SHIFT (in English: translated where it's drawn)
            public float offset, keep, boost, speedAfter, boostAfter;
            public bool early;
            public bool Perfect => keep >= 0.999f;
        }
        /// <summary>Every timed turn and shift of the run, in order (filled while replaying).</summary>
        public readonly List<TimingMark> Timings = new List<TimingMark>();

        void NoteTiming(MomentumModel m, double pressed, double took)
        {
            if (!m.timedLast) return;
            if (double.IsNaN(pressed) || pressed > took) pressed = took;
            Timings.Add(new TimingMark { at = (float)(pressed - RunStart), effectAt = (float)(took - RunStart), what = m.lastWhat, offset = m.lastOffset,
                                         keep = m.lastKeep, boost = m.lastBoost, early = m.lastEarly, speedAfter = m.Speed, boostAfter = m.boost });
        }

        const float SpeedTolerance = 0.02f, TimeTolerance = 0.003f;

        /// <param name="layouts">The maze's dimensions; null skips the wall checks (a ghost only).</param>
        public RunReplay(RunLog log, MazeLayout[] layouts, Vector2Int end)
        {
            Log = log;
            Ok = Replay(layouts, end, out string why);
            Reason = why;
            Timings.Sort((x, y) => x.at.CompareTo(y.at)); // (by press: a turn pressed before a shift is judged after it)
        }

        // (The reason is shown to the player, on the finish panel, the records page and the replay viewer: each is translated here, as it's given.)
        bool Fail(out string why, string reason) { why = reason; return false; }

        bool Replay(MazeLayout[] layouts, Vector2Int end, out string why)
        {
            why = "";
            var log = Log;
            if (log == null) return Fail(out why, Loc.T("no recording"));
            RunStart = log.RunStart;
            var model = new MomentumModel { boostTiles = log.version >= 4 ? Speedrun.BoostTiles : 1 };   // (each recording by its own rule)
            var cell = RunLog.Unpack(log.startCell);
            int facing = log.startFacing, dim = log.startDim;
            double lastShiftAt = -1; int dimBefore = dim;
            StepRec prev = null;            // the last step (null after a fall back to the start)
            double turnPressAt = double.NaN; // the latest turn press
            bool turnJudged = false;         // (version 2) the coming corner's turn was timed at its press
            bool heldTimed = false;          // (version 3) a turn or shift was timed in the late window after the last step
            float heldSpeed = 0f;            // (and the speed it left)
            _dims.Add((double.MinValue, dim));
            _resets.Add((double.MinValue, cell, facing));

            foreach (var e in log.ev)
            {
                switch (e.k)
                {
                    case RunLog.Kind.TurnPress:
                    {
                        turnPressAt = e.t;
                        if (log.version < 2 || e.s <= 0f) break;
                        if (log.version >= 3 && (e.b & RunLog.HeldTurn) != 0)
                        {
                            // Version 3: timed in the late window at a wall (the step had ended there); its speed is
                            // for the step it lets the runner start. (The corner's earlier timing, if any, was spent.)
                            if (!InLateWindow(prev, e.t2)) return Fail(out why, Loc.T("a late turn or shift after its window"));
                            float hOff = HeldOffset(prev, e.t, out bool hEarly);
                            float hv = model.Turn(hOff, hEarly, (e.b & 3) == 2 ? 2 : 1, held: true);
                            if (Mathf.Abs(hv - e.s) > SpeedTolerance) return Fail(out why, Loc.F($"a turn's speed doesn't match ({e.s:0.00} recorded, {hv:0.00} earned)"));
                            turnJudged = true; heldTimed = true; heldSpeed = hv;
                            NoteTiming(model, e.t, e.t);
                            break;
                        }
                        // Version 2: timed at the press, and the step under way changed speed then (like a shift).
                        if (prev == null || e.t2 < prev.start - TimeTolerance || e.t2 > prev.end + TimeTolerance)
                            return Fail(out why, Loc.T("a timed turn with no step under way"));
                        if (turnJudged) return Fail(out why, Loc.T("two timed turns at one corner"));
                        float off = OffsetAt(prev, e.t, out bool early);
                        float v = model.Turn(off, early, (e.b & 3) == 2 ? 2 : 1);
                        if (Mathf.Abs(v - e.s) > SpeedTolerance) return Fail(out why, Loc.F($"a turn's speed doesn't match ({e.s:0.00} recorded, {v:0.00} earned)"));
                        float p = prev.ProgressAt(e.t2);
                        float dur = log.cellSize / (log.moveSpeed * v);
                        prev.segs.Add(new Seg { t = e.t2, p = p, dur = dur, speed = v, boost = model.boost });
                        prev.end = e.t2 + (1f - p) * dur;
                        prev.speed = v;
                        turnJudged = true;
                        NoteTiming(model, e.t, e.t);
                        break;
                    }

                    case RunLog.Kind.Back:
                    {
                        // Version 5: the step under way taken back (a turn pressed before the runner was past the tile it had
                        // just crossed: it turns there). Only a step that carried straight on, early enough to still be on
                        // that tile (the late window of the step before); the rules go back to their state before it.
                        if (log.version < 5) return Fail(out why, Loc.T("a step taken back in an old recording"));
                        if (prev == null || prev.before == null || !prev.chained || _steps.Count == 0 || _steps[_steps.Count - 1] != prev)
                            return Fail(out why, Loc.T("a step taken back with none to take back"));
                        if (!InLateWindow(prev.before, e.t)) return Fail(out why, Loc.T("a step taken back too late"));
                        model.CopyFrom(prev.modelBefore);
                        _steps.RemoveAt(_steps.Count - 1);
                        cell = prev.from; facing = prev.before.facing;
                        prev = prev.before;
                        turnJudged = false; heldTimed = false;
                        break;
                    }

                    case RunLog.Kind.Reset:
                        cell = RunLog.Unpack(e.a); facing = e.b & 0xF; prev = null; heldTimed = false;
                        if ((e.b >> 4) != dim) { dim = e.b >> 4; _dims.Add((e.t, dim)); }
                        _resets.Add((e.t, cell, facing));
                        break;

                    case RunLog.Kind.Shift:
                    {
                        if (e.a != dim) return Fail(out why, Loc.T("a shift from the wrong dimension"));
                        bool heldShift = log.version >= 3 && (e.b & RunLog.HeldShift) != 0;
                        dimBefore = dim; dim = e.b & 0xFF; lastShiftAt = e.t;
                        _dims.Add((e.t, dim));
                        Splits.Add((float)(e.t2 - RunStart));
                        if (e.s > 0f && heldShift)
                        {
                            // Version 3: timed in the late window at a wall; its speed is for the step it lets the runner start.
                            if (!InLateWindow(prev, e.t)) return Fail(out why, Loc.T("a late turn or shift after its window"));
                            float hOff = HeldOffset(prev, e.t2, out bool hEarly);
                            float hv = model.Shift(hOff, hEarly, held: true);
                            if (Mathf.Abs(hv - e.s) > SpeedTolerance) return Fail(out why, Loc.F($"a shift's speed doesn't match ({e.s:0.00} recorded, {hv:0.00} earned)"));
                            heldTimed = true; heldSpeed = hv;
                            NoteTiming(model, e.t2, e.t);
                        }
                        else if (e.s > 0f) // (the runner was mid-step: recorded with its new speed)
                        {
                            if (prev == null || e.t < prev.start - TimeTolerance || e.t > prev.end + TimeTolerance)
                                return Fail(out why, Loc.T("a shift mid-step with no step under way"));
                            // Mid-step: the speed changes by the press's timing; the rest of the step goes at the new speed.
                            float off = OffsetAt(prev, e.t2, out bool early);
                            float v = model.Shift(off, early);
                            if (Mathf.Abs(v - e.s) > SpeedTolerance) return Fail(out why, Loc.F($"a shift's speed doesn't match ({e.s:0.00} recorded, {v:0.00} earned)"));
                            float p = prev.ProgressAt(e.t);
                            float dur = log.cellSize / (log.moveSpeed * v);
                            prev.segs.Add(new Seg { t = e.t, p = p, dur = dur, speed = v, boost = model.boost });
                            NoteTiming(model, e.t2, e.t);
                            prev.end = e.t + (1f - p) * dur;
                            prev.speed = v;
                        }
                        break;
                    }

                    case RunLog.Kind.Step:
                    {
                        var from = RunLog.Unpack(e.a);
                        int f = e.b & 0xF, d = (e.b >> 4) & 0xFF;
                        bool fromHold = log.version >= 3 && (e.b & RunLog.FromHold) != 0;
                        if (from != cell) return Fail(out why, Loc.T("a step from the wrong place"));
                        if (d != dim) return Fail(out why, Loc.T("a step in the wrong dimension"));
                        if (prev != null && e.t < prev.end - TimeTolerance) return Fail(out why, Loc.T("a step began before the last one ended"));
                        if (layouts != null)
                        {
                            var dir = (Cardinal)f;
                            bool legal = layouts[dim].CanMove(from, dir)
                                         || (e.t - lastShiftAt < 0.1 && layouts[dimBefore].CanMove(from, dir)); // (a shift in the same frame)
                            if (!legal) return Fail(out why, Loc.T("a step through a wall"));
                        }
                        bool chained = prev != null && Math.Abs(e.t - prev.end) < TimeTolerance;
                        if (fromHold)
                        {
                            // Version 3: carried on from the late window at a wall, with what a press timed there earned.
                            if (!heldTimed || !InLateWindow(prev, e.t)) return Fail(out why, Loc.T("a step kept its speed after a stop"));
                            chained = true;
                        }
                        int turn = prev == null ? 0 : ((f - prev.facing + 4) % 4) switch { 0 => 0, 2 => 2, _ => 1 };
                        var modelBefore = new MomentumModel(); modelBefore.CopyFrom(model);
                        float off = 0f; bool early = false;
                        if (turn != 0 && !double.IsNaN(turnPressAt)) off = OffsetAt(prev, turnPressAt, out early);
                        float v = model.Step(chained, turn, off, early, turnJudged);
                        turnJudged = false;
                        if (Mathf.Abs(v - e.s) > SpeedTolerance) return Fail(out why, Loc.F($"a step's speed doesn't match ({e.s:0.00} recorded, {v:0.00} earned)"));
                        float dur = log.cellSize / (log.moveSpeed * v);
                        var st = new StepRec { start = e.t, end = e.t + dur, from = from, to = from + ((Cardinal)f).Step(), facing = f, dim = dim, speed = v,
                                               fromSpeed = fromHold ? heldSpeed : chained && prev != null && prev.segs.Count > 0 ? prev.segs[prev.segs.Count - 1].speed : v };
                        heldTimed = false;
                        st.before = prev; st.chained = chained; st.modelBefore.CopyFrom(modelBefore);
                        st.segs.Add(new Seg { t = e.t, p = 0f, dur = dur, speed = v, boost = model.boost });
                        NoteTiming(model, turnPressAt, e.t);   // (a turn's timing was made at its press)
                        _steps.Add(st);
                        prev = st; cell = st.to; facing = f;
                        break;
                    }

                    case RunLog.Kind.Finish:
                    {
                        FinishAt = e.t;
                        if (cell != end) return Fail(out why, Loc.T("the recording doesn't end on the goal"));
                        if (prev != null && e.t < prev.end - TimeTolerance) return Fail(out why, Loc.T("finished before reaching the goal"));
                        double runTime = e.t - RunStart;
                        if (Math.Abs(runTime - e.s) > 0.12) return Fail(out why, Loc.F($"the clock doesn't match the recording ({e.s:0.000} s timed, {runTime:0.000} s recorded)"));
                        return true;
                    }
                }
            }
            return Fail(out why, Loc.T("the recording has no finish"));
        }

        /// <summary>
        /// (Version 3) Is time t in the late window after step s ended (Speedrun.LateWindow of a step, at the pace
        /// it ended at)? The live runner checks it each frame on the same clock.
        /// </summary>
        static bool InLateWindow(StepRec s, double t)
        {
            if (s == null || s.segs.Count == 0) return false;
            float dur = s.segs[s.segs.Count - 1].dur;
            return t >= s.end - TimeTolerance && t <= s.end + Speedrun.LateWindow * dur + TimeTolerance;
        }

        /// <summary>(Version 3) How far past the centre step s ended on a press at time t was (the live rule in the late window: always that centre).</summary>
        static float HeldOffset(StepRec s, double t, out bool early)
        {
            float p = s.ProgressAt(t);
            early = p < 1f;
            return Mathf.Clamp01(Mathf.Abs(p - 1f) * 2f);
        }

        /// <summary>How far from a tile centre a press at time t was, by the step under way then (the live rule, TileOffsetAt).</summary>
        static float OffsetAt(StepRec s, double t, out bool early)
        {
            early = false;
            if (s == null || t < s.start - TimeTolerance) return 0f;
            float p = s.ProgressAt(t);
            if (p > 1.5f) return 0f; // (long after the step: standing still)
            float centre = Mathf.Round(p);
            early = p < centre;
            return Mathf.Clamp01(Mathf.Abs(p - centre) * 2f);
        }

        // ---------------- The ghost: where the runner was at a moment of the run ----------------

        /// <summary>The runner at <paramref name="runTime"/> seconds into the run: its cell position (fractional), facing (0-3) and dimension.</summary>
        public void At(float runTime, out Vector2 cellPos, out int facing, out int dim)
        {
            double t = RunStart + runTime;
            dim = _dims[0].dim;
            foreach (var d in _dims) if (d.t <= t) dim = d.dim;
            var r = _resets[0];
            foreach (var x in _resets) if (x.t <= t) r = x;
            cellPos = r.cell; facing = r.facing;
            StepRec last = null;
            foreach (var s in _steps)
            {
                if (s.start > t) break;
                if (s.start < r.t) continue; // (before the last fall)
                last = s;
            }
            if (last == null) return;
            facing = last.facing;
            float p = Mathf.Clamp01(last.ProgressAt(t));
            cellPos = Vector2.Lerp(last.from, last.to, DrawnProgress(last, t, p));
        }

        /// <summary>
        /// Where the runner is drawn along its step (0..1) at progress <paramref name="p"/>: smooth momentum, as in play,
        /// with the same smoothing of a speed change partway through the step (CardinalMover.ChangeStepSpeed): the jump the
        /// new speed's curve would make is kept and faded out over the rest of the step.
        /// </summary>
        static float DrawnProgress(StepRec s, double t, float p)
        {
            float fix = 0f, fixFrom = 1f;
            int seg = 0;
            for (int k = 1; k < s.segs.Count && s.segs[k].t <= t; k++)
            {
                float u0 = Mathf.Clamp01(s.segs[k].p);
                float before = Speedrun.StepEase(u0, s.fromSpeed, s.segs[k - 1].speed) + (fixFrom < 1f ? fix * Mathf.Clamp01((1f - u0) / (1f - fixFrom)) : 0f);
                float after = Speedrun.StepEase(u0, s.fromSpeed, s.segs[k].speed);
                if (u0 < 0.999f) { fix = before - after; fixFrom = u0; }
                seg = k;
            }
            float drawn = Speedrun.StepEase(p, s.fromSpeed, s.segs[seg].speed);
            return fixFrom < 1f ? drawn + fix * Mathf.Clamp01((1f - p) / (1f - fixFrom)) : drawn;
        }

        /// <summary>Is the runner mid-step at that moment (for the ghost's walk)?</summary>
        public bool MovingAt(float runTime)
        {
            double t = RunStart + runTime;
            foreach (var s in _steps) if (s.start <= t && t < s.end) return true;
            return false;
        }

        /// <summary>The run's length, start to finish (0 if it has no finish).</summary>
        public float Duration => FinishAt >= 0 ? (float)(FinishAt - RunStart) : 0f;

        /// <summary>The momentum speed (multiplier) of the step under way at this run time (0 standing).</summary>
        public float SpeedAt(float runTime)
        {
            double t = RunStart + runTime;
            foreach (var s in _steps) if (s.start <= t && t < s.end) return Speedrun.StepRamp(s.ProgressAt(t), s.fromSpeed, s.SegAt(t).speed);   // (smooth momentum)
            return 0f;
        }

        /// <summary>The perfect-timing boost above top speed at this run time (part of SpeedAt; 0 standing or with none).</summary>
        public float BoostAt(float runTime)
        {
            double t = RunStart + runTime;
            foreach (var s in _steps) if (s.start <= t && t < s.end) return s.SegAt(t).boost;
            return 0f;
        }

        /// <summary>
        /// The momentum as the replay's ring shows it: like SpeedAt / BoostAt, but a timing counts from
        /// its press (a turn's speed change shows when it was pressed, not when the runner reached the centre).
        /// </summary>
        public void ShownMomentumAt(float runTime, out float speed, out float boost)
        {
            speed = SpeedAt(runTime);
            boost = BoostAt(runTime);
            if (speed <= 0f) return;
            foreach (var m in Timings)
            {
                if (m.at > runTime + 0.0001f) break;
                if (m.effectAt > runTime) { speed = m.speedAfter; boost = m.boostAfter; } // (pressed, not taken yet)
            }
        }

        /// <summary>The latest timed turn or shift at or before this run time (false: none yet).</summary>
        public bool LastTimingAt(float runTime, out TimingMark mark)
        {
            mark = default;
            bool any = false;
            foreach (var m in Timings) { if (m.at > runTime + 0.0001f) break; mark = m; any = true; }
            return any;
        }

        /// <summary>How many shifts the recording made.</summary>
        public int ShiftCount { get { int n = 0; foreach (var e in Log.ev) if (e.k == RunLog.Kind.Shift) n++; return n; } }
    }
}
