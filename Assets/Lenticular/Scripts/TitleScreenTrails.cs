using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Trails' overlays (Multiplayer Arcade): the HUD under the compass (your lives, tail and
    /// takedowns, and the collapses), the player list and the results.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color TrailNeon = new Color(0.3f, 1f, 0.85f);

        void DrawTrailsHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            var me = s.LocalPlayer;
            int oldSize = _seedInfo.fontSize;

            // Your dimension is about to collapse: get out!
            if (s.RaceStarted && me != null && me.outAt < 0f && s.NextCollapseDim == world.universes.Current && s.NextCollapseIn >= 0f && s.NextCollapseIn <= MultiplayerSession.CollapseWarning)
                Banner(Loc.F($"DIMENSION {s.NextCollapseDim + 1} COLLAPSES IN {Mathf.CeilToInt(s.NextCollapseIn)}  ·  SHIFT OUT!"), new Color(0.55f + 0.3f * GameSettings.Blink(10f), 0.08f, 0.05f, 0.9f));
            // Stopped against the edge: turn away before the clock runs out.
            else if (me != null && me.outAt < 0f && s.TrailsEdgeTime > 0.25f)
                Banner(Loc.F($"EDGE!  TURN AWAY  ·  {Mathf.Max(0f, MultiplayerSession.TrailsEdgeGrace - s.TrailsEdgeTime):0.0} S"), new Color(0.55f + 0.3f * GameSettings.Blink(10f), 0.08f, 0.05f, 0.9f));
            // Just started again: you're waiting on your safe tile.
            else if (me != null && me.outAt < 0f && s.TrailsWaitLeft >= 0f)
                Banner(Loc.F($"STEER TO GO  ·  OFF IN {s.TrailsWaitLeft:0.0} S"), new Color(0.05f, 0.35f, 0.3f, 0.9f));

            // Three lines: lives, your tail and takedowns, and the collapses (or the clock).
            var r = new Rect((UiScale.W - 760f) / 2f, 158f, 760f, 88f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            if (me != null && me.outAt < 0f)
            {
                _seedInfo.normal.textColor = me.lives <= 1 ? new Color(1f, 0.45f, 0.35f) : TrailNeon;
                FitLine(new Rect(r.x + 10f, r.y + 4f, r.width - 20f, 30f), me.lives == 1
                    ? Loc.F($"TRAILS  ·  {me.lives} LIFE LEFT  ·  {s.PlayersStillIn} STILL IN")
                    : Loc.F($"TRAILS  ·  {me.lives} LIVES LEFT  ·  {s.PlayersStillIn} STILL IN"), _seedInfo, 22);
                _seedInfo.normal.textColor = Color.white;
                FitLine(new Rect(r.x + 10f, r.y + 34f, r.width - 20f, 26f), me.takedowns == 1
                    ? Loc.F($"Your trail: {MultiplayerSession.TailLength(me)} tiles  ·  {me.takedowns} takedown (+{MultiplayerSession.TrailsPerTakedown} tiles each)")
                    : Loc.F($"Your trail: {MultiplayerSession.TailLength(me)} tiles  ·  {me.takedowns} takedowns (+{MultiplayerSession.TrailsPerTakedown} tiles each)"), _seedInfo, 17);
            }
            else
            {
                _seedInfo.normal.textColor = TrailNeon;
                FitLine(new Rect(r.x + 10f, r.y + 4f, r.width - 20f, 30f), Loc.F($"TRAILS  ·  {s.PlayersStillIn} STILL IN"), _seedInfo, 22);
                _seedInfo.normal.textColor = Color.white;
                FitLine(new Rect(r.x + 10f, r.y + 34f, r.width - 20f, 26f), Loc.T("Out of lives: watching the rest"), _seedInfo, 17);
            }
            _seedInfo.normal.textColor = new Color(0.78f, 0.78f, 0.8f);
            string clock = s.RaceTime < MultiplayerSession.TrailsCollapseFrom
                ? Loc.F($"Dimensions start collapsing in {Clock(s.TrailsCollapseIn)}  ·  ends in {Clock(s.TrailsTimeLeft)}")
                : s.NextCollapseDim >= 0 ? Loc.F($"Dimension {s.NextCollapseDim + 1} collapses in {Mathf.CeilToInt(Mathf.Max(0f, s.NextCollapseIn))} s  ·  {s.DimensionsLeft} left  ·  ends in {Clock(s.TrailsTimeLeft)}")
                : Loc.F($"Last dimension standing  ·  ends in {Clock(s.TrailsTimeLeft)}");
            FitLine(new Rect(r.x + 10f, r.y + 60f, r.width - 20f, 24f), clock, _seedInfo, 15);

            DrawArcadeFeed(r, s);
            _seedInfo.fontSize = oldSize;
            DrawOutBar(Loc.T("OUT OF LIVES: YOU'RE OUT"));
        }

        void DrawTrailsList()
        {
            DrawRoleList(Loc.T("TRAILS"), p =>
                p.left ? (Loc.T("left"), Grey) : p.outAt >= 0f ? (Loc.F($"out · {p.takedowns} TD"), Grey)
                : (p.lives == 1 ? Loc.F($"{p.lives} life · {p.takedowns} TD") : Loc.F($"{p.lives} lives · {p.takedowns} TD"), p.lives <= 1 ? new Color(1f, 0.55f, 0.45f) : TrailNeon));
        }

        void DrawTrailsResults()
        {
            var s = Session;
            var me = s.LocalPlayer;
            var list = s.Standings();
            bool won = me != null && list.Count > 0 && list[0] == me && (list.Count < 2 || !s.SamePlace(list[0], list[1]));
            // Out of lives: when, and (with takedowns) what that counts as for placing, 20 s longer for each.
            string Counted(RacePlayer p) => p.takedowns > 0 ? Loc.F($"{Clock(p.outAt)} +{p.takedowns * MultiplayerSession.TrailsTakedownCredit:0}s = {Clock(MultiplayerSession.TrailsScore(p))}") : Clock(p.outAt);
            // (Each case a whole line: one takedown or several, and with any, what the time counts as.)
            string mine = me == null ? "" : won ? Loc.T("Last trail standing!")
                : me.outAt >= 0f ? (me.takedowns <= 0 ? Loc.F($"Out of lives at {Clock(me.outAt)}  ·  {me.takedowns} takedowns")
                    : me.takedowns == 1 ? Loc.F($"Out of lives at {Clock(me.outAt)}  ·  {me.takedowns} takedown (counts as {Clock(MultiplayerSession.TrailsScore(me))})")
                    : Loc.F($"Out of lives at {Clock(me.outAt)}  ·  {me.takedowns} takedowns (counts as {Clock(MultiplayerSession.TrailsScore(me))})"))
                : me.takedowns == 1 ? Loc.F($"Lasted to the end  ·  {me.takedowns} takedown") : Loc.F($"Lasted to the end  ·  {me.takedowns} takedowns");
            DrawPlacedResults(won ? Loc.T("YOU WIN TRAILS!") : Loc.T("TRAILS"), TrailNeon, mine, Loc.T("LASTED (+20 s A TAKEDOWN)  ·  TD"), p =>
                p.left ? (Loc.T("left"), Grey)
                : p.outAt < 0f ? (p.lives == 1 ? Loc.F($"to the end ({p.lives} life)  ·  {p.takedowns}") : Loc.F($"to the end ({p.lives} lives)  ·  {p.takedowns}"), TrailNeon)
                : ($"{Counted(p)}  ·  {p.takedowns}", Color.white));
        }
    }
}
