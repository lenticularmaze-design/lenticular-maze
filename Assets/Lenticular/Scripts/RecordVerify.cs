using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>A shared record's check: waiting, its run replays to its time, it has no run to check, or its run doesn't hold up.</summary>
    public enum RecordCheck { Pending, Verified, NoRecording, Failed }

    /// <summary>
    /// Checks records downloaded from other players (user's request, 2026-11-20). A shared file is
    /// signed, but the signing key ships with the game, so a determined cheater could sign made-up
    /// times. Here every downloaded record's run is replayed on this computer: the maze is generated
    /// from its seed (layouts only, no 3D), and the recording is put through the same checks as a run
    /// at its finish (every step legal, every speed earned, the clock matching). The record's time
    /// must be the recording's own time, and it can't claim fewer shifts than it made. A record that
    /// fails is marked unverified; one with no recording can't be checked.
    /// </summary>
    public static class RecordVerify
    {
        /// <summary>A seed's maze, as the game generates it: every dimension's layout, and the start and goal.</summary>
        public static MazeLayout[] Layouts(long seed, out Vector2Int start, out Vector2Int end)
        {
            start = end = default;
            if (!SeedCode.TryDecode(seed, out var size, out var diff, out int dims, out var shape, out int number)) return null;
            int n = (int)size;
            var p = MazeWorld.Preset(diff, n);
            // (Exactly as MazeWorld.Generate calls it, so the maze is the same.)
            var r = MazePuzzle.Generate(n, 3f, number, dims, p.segments, p.openings, p.variations, p.minShifts,
                attempts: 30, holeFraction: MazeWorld.HoleFraction(diff), shapeMask: MazeShapes.Mask(shape, n),
                rooms: MazeWorld.RoomsFor(shape, n), separateMazes: false, arcadeOpenness: MazeWorld.ArcadeOpenness(diff));
            if (r == null || r.layouts == null) return null;
            start = r.start; end = r.end;
            return r.layouts;
        }

        /// <summary>
        /// Check one record against its recording. The reason says why it failed ("" if it didn't), in
        /// the language in use (it's shown on the records page; kept in memory only, never saved or sent).
        /// </summary>
        public static RecordCheck Check(RecordBook.Entry e, RunLog log, out string reason)
        {
            reason = "";
            if (log == null || !log.Finished) { reason = Loc.T("no recording of the run"); return RecordCheck.NoRecording; }
            var layouts = Layouts(e.seed, out _, out var end);
            if (layouts == null) { reason = Loc.T("the seed doesn't make a maze"); return RecordCheck.Failed; }
            var replay = new RunReplay(log, layouts, end);
            if (!replay.Ok) { reason = replay.Reason; return RecordCheck.Failed; }
            if (Mathf.Abs(log.OfficialTime - e.time) > 0.002f) { reason = Loc.F($"its time ({e.time:0.000} s) isn't its run's ({log.OfficialTime:0.000} s)"); return RecordCheck.Failed; }
            if (e.shifts < replay.ShiftCount) { reason = Loc.F($"it claims {e.shifts} shifts, its run made {replay.ShiftCount}"); return RecordCheck.Failed; }
            return RecordCheck.Verified;
        }

        // ---------------- Checking a downloaded player's records, a few at a time ----------------

        static SharedRecords s_queueFor;
        static readonly Queue<RecordBook.Entry> s_queue = new Queue<RecordBook.Entry>();

        /// <summary>Check every record in a downloaded file (one a frame: each needs its maze generated).</summary>
        public static void CheckAll(SharedRecords shared)
        {
            s_queue.Clear();
            s_queueFor = shared;
            if (shared == null) return;
            foreach (var e in shared.entries) { shared.checks[SharedRecords.Key(e.seed, e.mode)] = (RecordCheck.Pending, ""); s_queue.Enqueue(e); }
            RecordsShareDriver.Ensure();
        }

        /// <summary>Called every frame by the driver: checks the next record.</summary>
        internal static void Tick()
        {
            if (s_queueFor == null || s_queue.Count == 0) return;
            var e = s_queue.Dequeue();
            string key = SharedRecords.Key(e.seed, e.mode);
            s_queueFor.runs.TryGetValue(key, out var log);
            RecordCheck c;
            string why;
            try { c = Check(e, log, out why); }
            catch (System.Exception ex) { c = RecordCheck.Failed; why = Loc.F($"couldn't be checked: {ex.Message}"); }
            s_queueFor.checks[key] = (c, why);
        }

        /// <summary>How a downloaded record checked out (Pending until it has been).</summary>
        public static (RecordCheck check, string reason) Of(SharedRecords shared, RecordBook.Entry e) =>
            shared != null && shared.checks.TryGetValue(SharedRecords.Key(e.seed, e.mode), out var c) ? c : (RecordCheck.Pending, "");
    }
}
