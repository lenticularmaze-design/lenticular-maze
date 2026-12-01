using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Watching a record's run (the ▶ on a Personal Records row, yours or a player you looked up): the
    /// record's maze is built from its seed, the run is checked once more against it, and the replay
    /// viewer (ReplayViewer) plays it. Leaving goes back to the same records list.
    /// </summary>
    public partial class TitleScreen
    {
        string _watchNote = "";
        // Your own records' runs (their saved ghosts), read once each.
        readonly System.Collections.Generic.Dictionary<string, RunLog> _ownRuns = new System.Collections.Generic.Dictionary<string, RunLog>();
        GUIStyle _runCell;

        RunLog OwnRun(RecordBook.Entry e)
        {
            string key = SharedRecords.Key(e.seed, e.mode);
            if (!_ownRuns.TryGetValue(key, out var log)) _ownRuns[key] = log = RecordBook.LoadGhost(e.seed, (GameMode)e.mode);
            return log;
        }

        /// <summary>
        /// A record row's first cell: ▶ to watch its run (your own, or a verified one of the player you
        /// looked up), … while it's being checked, — with no recording, a red ✗ if it didn't check out
        /// (hovering over it says why).
        /// </summary>
        void DrawRunCell(Rect r, RecordBook.Entry e, SharedRecords viewing, Event ev, ref string hoverWhy)
        {
            if (_runCell == null) _runCell = new GUIStyle(_rowLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 20 };
            RecordCheck check; string why = "";
            RunLog log;
            if (viewing == null) { log = OwnRun(e); check = log != null && log.Finished ? RecordCheck.Verified : RecordCheck.NoRecording; }
            else { (check, why) = RecordVerify.Of(viewing, e); viewing.runs.TryGetValue(SharedRecords.Key(e.seed, e.mode), out log); }

            bool hover = GUI.enabled && _recOpenDropdown < 0 && r.Contains(ev.mousePosition);
            switch (check)
            {
                case RecordCheck.Verified:
                    if (_recOpenDropdown < 0) PadNav.Target(r);
                    if (hover) Fill(r, new Color(1f, 0.82f, 0.25f, 0.22f));
                    _runCell.normal.textColor = hover ? Color.white : Gold;
                    TextFit.Label(r, "▶", _runCell);
                    if (hover) hoverWhy = viewing == null ? Loc.T("Watch your run") : Loc.T("Watch this run (it checked out: it replays exactly to its time)");
                    if (hover && ev.type == EventType.MouseDown && ev.button == 0)
                    {
                        ev.Use();
                        WatchRun(e, log, viewing == null ? Loc.T("You") : viewing.name, viewing);
                    }
                    break;
                case RecordCheck.Pending:
                    _runCell.normal.textColor = new Color(0.7f, 0.7f, 0.78f);
                    TextFit.Label(r, "…", _runCell);
                    if (hover) hoverWhy = Loc.T("Checking this run…");
                    break;
                case RecordCheck.NoRecording:
                    _runCell.normal.textColor = new Color(0.55f, 0.55f, 0.6f);
                    TextFit.Label(r, "—", _runCell);
                    if (hover) hoverWhy = Loc.T("No recording of this run (set before runs were recorded), so it can't be watched or checked");
                    break;
                default:
                    _runCell.normal.textColor = new Color(1f, 0.45f, 0.4f);
                    TextFit.Label(r, "✗", _runCell);
                    if (hover) hoverWhy = Loc.F($"Unverified: {why}"); // (why: translated when the check was made, see RecordVerify)
                    break;
            }
        }

        /// <summary>Watch this record's run. <paramref name="from"/>: the player's downloaded records (null: your own).</summary>
        public void WatchRun(RecordBook.Entry entry, RunLog log, string who, SharedRecords from)
        {
            _watchNote = "";
            if (log == null || !log.Finished) { _watchNote = Loc.T("That record has no recording to watch."); return; }
            var mode = (GameMode)entry.mode;
            world.CurrentMode = mode;
            if (!world.GenerateFromCode(entry.seed)) { _watchNote = Loc.T("That maze can't be built here."); return; }
            Speedrun.Arm(world, world.CurrentSeedCode, mode, false);

            var u = world.universes;
            var layouts = new MazeLayout[u.ActiveCount];
            for (int i = 0; i < layouts.Length; i++) layouts[i] = u.universes[i].maze;
            var replay = new RunReplay(log, layouts, world.goal.endCell);
            bool timeOk = Mathf.Abs(log.OfficialTime - entry.time) <= 0.002f;
            bool verified = replay.Ok && timeOk;
            string status = verified ? Loc.T("VERIFIED: this run replays exactly to its time")
                : !replay.Ok ? Loc.F($"UNVERIFIED: {replay.Reason}") : Loc.T("UNVERIFIED: its time isn't its run's");

            var leaderPage = from;
            _gameInProgress = false;   // (the title won't offer to "resume" the replay's maze)
            Close();
            world.SetControls(false);
            ReplayViewer.Begin(world, followCamera, replay, entry, who, verified, status, () =>
            {
                // Back to the records it was watched from.
                Open();
                if (Demo.On) { OpenDemoMazes(); return; }
                OpenLeaderboards();
                OpenPersonalRecords();
                if (leaderPage != null) RecordsShare.RestoreViewing(leaderPage);
            });
        }
    }
}
