using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Thin Ice's overlays (Multiplayer Arcade): how many are still in and when the melt starts
    /// (under the compass), a warning when the tile you're on is cracking, the setup rules.
    /// The list and results are the shared knock-out ones (see TitleScreenPotato).
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color IceBlue = new Color(0.62f, 0.86f, 1f);

        void DrawThinIceHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            var me = s.LocalPlayer;
            int oldSize = _seedInfo.fontSize;

            // The tile under you is about to go: move (or shift)!
            if (s.RaceStarted && me != null && me.outAt < 0f && s.IceUnderYouCracking)
            {
                float flash = GameSettings.Blink(14f);
                var w = new Rect((UiScale.W - 760f) / 2f, 112f, 760f, 38f);
                Fill(w, new Color(0.15f + 0.25f * flash, 0.35f + 0.25f * flash, 0.55f + 0.2f * flash, 0.88f));
                _seedInfo.fontSize = 20;
                _seedInfo.normal.textColor = Color.white;
                TextFit.Label(w, Loc.T("THE ICE UNDER YOU IS CRACKING  ·  MOVE!"), _seedInfo);
            }

            var r = Banner("thinice", 520f, 158f, 64f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            _seedInfo.fontSize = 22;
            _seedInfo.normal.textColor = s.IceMelting ? new Color(1f, 0.55f, 0.45f) : IceBlue;
            TextFit.Line("thinice", new Rect(r.x, r.y + 4f, r.width, 30f), Loc.F($"THIN ICE  ·  {s.PlayersStillIn} STILL IN"), _seedInfo);
            _seedInfo.fontSize = 16;
            _seedInfo.normal.textColor = Color.white;
            TextFit.Line("thinice", new Rect(r.x, r.y + 34f, r.width, 24f), s.IceMelting ? Loc.T("The ice is melting from the edge!")
                : Loc.F($"Tiles you leave drop  ·  the edge melts in {Clock(s.IceMeltIn)}"), _seedInfo);

            DrawArcadeFeed(r, s);
            _seedInfo.fontSize = oldSize;
            DrawOutBar(Loc.T("YOU FELL THROUGH THE ICE: YOU'RE OUT"));
        }
    }
}
