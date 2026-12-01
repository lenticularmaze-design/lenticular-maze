using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Collapse's overlays (Multiplayer Arcade): under the compass, which dimension goes next and
    /// when (flashing red in the last 5 seconds, louder still if you're standing in it), how many
    /// are left, the time left to finish once someone has, what just happened; and the results.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color CollapseOrange = new Color(1f, 0.62f, 0.35f);

        void DrawCollapseHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            float flash = GameSettings.Blink(10f);
            int next = s.NextCollapseDim;
            float inSecs = s.NextCollapseIn;
            int oldSize = _seedInfo.fontSize;

            // The warning, right under the compass.
            if (next >= 0 && s.RaceStarted)
            {
                bool soon = inSecs <= MultiplayerSession.CollapseWarning;
                bool inIt = world.universes.Current == next && !s.LocalFinished;
                var w = new Rect((UiScale.W - 760f) / 2f, 112f, 760f, 38f);
                if (soon)
                {
                    Fill(w, new Color(0.55f + 0.35f * flash, 0f, 0f, 0.75f + 0.2f * flash));
                    Fill(new Rect(w.x, w.y, w.width, UiScale.Hair(2f)), new Color(1f, 0.4f, 0.35f, 0.9f));
                    Fill(new Rect(w.x, w.yMax - 2f, w.width, UiScale.Hair(2f)), new Color(1f, 0.4f, 0.35f, 0.9f));
                }
                else Fill(w, new Color(0f, 0f, 0f, 0.55f));
                _seedInfo.fontSize = 20;
                _seedInfo.normal.textColor = soon ? Color.Lerp(new Color(1f, 0.82f, 0.8f), Color.white, flash) : CollapseOrange;
                int secs = Mathf.Max(0, Mathf.CeilToInt(inSecs));
                TextFit.Label(w, inIt && soon ? Loc.F($"YOU'RE IN DIMENSION {next + 1}  ·  IT COLLAPSES IN {secs}  ·  SHIFT OUT!")
                    : soon ? Loc.F($"DIMENSION {next + 1} COLLAPSES IN {secs}!")
                    : Loc.F($"NEXT COLLAPSE  ·  DIMENSION {next + 1}  ·  {secs / 60}:{secs % 60:00}"), _seedInfo);
            }

            // The status box.
            var r = Banner("collapse", 520f, 158f, 64f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            _seedInfo.fontSize = 22;
            _seedInfo.normal.textColor = Gold;
            TextFit.Line("collapse", new Rect(r.x, r.y + 4f, r.width, 30f), Loc.F($"COLLAPSE  ·  {s.DimensionsLeft} of {world.universes.ActiveCount} dimensions left"), _seedInfo);
            _seedInfo.fontSize = 16;
            float left = s.CollapseFinishLeft;
            _seedInfo.normal.textColor = left >= 0f && left < 30f ? new Color(1f, 0.45f, 0.4f) : Color.white;
            TextFit.Line("collapse", new Rect(r.x, r.y + 34f, r.width, 24f), left >= 0f
                ? Loc.F($"Finish within {(int)(left / 60f)}:{(int)left % 60:00}")
                : next < 0 ? Loc.T("No more will collapse  ·  race to the goal!") : Loc.T("Race to the goal before your way falls away"), _seedInfo);

            // What just happened.
            DrawArcadeFeed(r, s); // (the last few events, each on one line on a wide strip under the box)
            _seedInfo.fontSize = oldSize;
        }

        /// <summary>Placings by finish time plus the extra-shift penalty; after 5 seconds, Leave and Play again.</summary>
        void DrawCollapseResults()
        {
            var s = Session;
            var list = s.Standings();
            const float w = 900f, rowH = 46f;
            float h = 170f + list.Count * rowH + 110f;
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, panel.width + 6f, panel.height + 6f), new Color(1f, 0.55f, 0.25f, 0.8f));
            UiLook.Panel(panel, new Color(0.07f, 0.05f, 0.05f, 0.98f));

            // A finish: its time, and with extra shifts what they cost, e.g. "1:42.3 +2 shifts = 1:46.3".
            string Counted(RacePlayer p) => p.extraShifts <= 0 ? RaceClock(p.time)
                : p.extraShifts == 1 ? Loc.F($"{RaceClock(p.time)} +{p.extraShifts} shift = {RaceClock(p.score)}")
                : Loc.F($"{RaceClock(p.time)} +{p.extraShifts} shifts = {RaceClock(p.score)}");
            var me = s.LocalPlayer;
            bool won = me != null && me.finished && list.Count > 0 && list[0] == me;
            TextFit.Label(new Rect(panel.x, panel.y + 18f, panel.width, 36f), won ? Loc.T("YOU HELD YOUR FOOTING!") : Loc.T("COLLAPSE RESULTS"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(panel.x, panel.y + 56f, panel.width, 26f), s.Settings.Describe(), _seedInfo);
            if (me != null)
            {
                _seedInfo.normal.textColor = won ? Gold : CollapseOrange;
                TextFit.Label(new Rect(panel.x, panel.y + 84f, panel.width, 26f), me.finished
                    ? (won ? Loc.F($"First to the goal: {Counted(me)}!") : Loc.F($"You reached the goal: {Counted(me)}."))
                    : Loc.T("You didn't reach the goal in time."), _seedInfo);
            }

            float[] cx = { panel.x + 30f, panel.x + 90f, panel.x + 560f };
            float hy = panel.y + 120f;
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(cx[0], hy, 60f, 24f), "#", _colHeader);
            TextFit.Label(new Rect(cx[1], hy, 300f, 24f), Loc.T("PLAYER"), _colHeader);
            TextFit.Label(new Rect(cx[2], hy, 320f, 24f), Loc.F($"TIME (+{s.ShiftPenaltyNow:0.#} S AN EXTRA SHIFT)"), _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;
            int place = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                float ry = hy + 30f + i * rowH;
                if (p.isLocal) Fill(new Rect(panel.x + 16f, ry, panel.width - 32f, rowH - 4f), new Color(1f, 0.82f, 0.25f, 0.1f));
                _rowLabel.normal.textColor = i == 0 && p.finished ? Gold : Color.white;
                TextFit.Label(new Rect(cx[0], ry, 60f, rowH - 4f), p.finished ? (++place).ToString() : "–", _rowLabel);
                Dot(new Rect(cx[1], ry + (rowH - 4f) / 2f - 7f, 14f, 14f), p.color);
                NameWithTitle(new Rect(cx[1] + 24f, ry, 420f, rowH - 4f), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.normal.textColor = p.finished ? (i == 0 ? Gold : Color.white) : new Color(0.6f, 0.6f, 0.66f);
                TextFit.Label(new Rect(cx[2], ry, 320f, rowH - 4f), p.finished ? Counted(p)
                    : p.left ? Loc.T("left the race") : Loc.F($"DNF  ·  {Loc.T(MultiplayerSession.OutReason(p))}"), _rowLabel);
            }
            _rowLabel.normal.textColor = Color.white;

            float fy = hy + 30f + list.Count * rowH + 6f;
            _seedInfo.normal.textColor = Grey;
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 15;
            TextFit.Label(new Rect(panel.x + 20f, fy, panel.width - 40f, 24f), ArcadeResultNote(), _seedInfo);
            _seedInfo.fontSize = oldSize;

            DrawArcadeResultButtons(panel);
        }
    }
}
