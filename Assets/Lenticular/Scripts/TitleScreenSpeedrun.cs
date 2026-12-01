using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// SPEEDRUN PROTOTYPE (see Speedrun.cs): the SPEEDRUN toggle in the LOAD SEED window, and the
    /// speedrun tools (ghost, splits, speed meter) as toggles beside the pause menu. Delete with
    /// Speedrun.cs and the lines marked "SPEEDRUN PROTOTYPE" in TitleScreen.cs.
    /// </summary>
    public partial class TitleScreen
    {
        bool _seedSpeedrun;   // load the seed as a speedrun (momentum, ghost, splits)

        /// <summary>LOAD SEED: SPEEDRUN OFF | ON, the same look as RUN AS (each click switches).</summary>
        void DrawSpeedrunSeedToggle(Rect toggle, float headerY)
        {
            TextFit.Label(new Rect(toggle.x, headerY, toggle.width, 26f), Loc.T("SPEEDRUN TRAINING"), _colHeader);
            if (PadNav.Button(toggle, GUIContent.none, _dropHeader)) _seedSpeedrun = !_seedSpeedrun;
            var left = new Rect(toggle.x, toggle.y, toggle.width / 2f, toggle.height);
            var right = new Rect(toggle.center.x, toggle.y, toggle.width / 2f, toggle.height);
            UiLook.Chip(_seedSpeedrun ? right : left, new Color(1f, 0.82f, 0.25f, 0.22f), 9f);
            _seedToggle.normal.textColor = _seedSpeedrun ? new Color(0.7f, 0.7f, 0.75f) : Gold;
            TextFit.Label(left, Loc.T("OFF"), _seedToggle);
            _seedToggle.normal.textColor = _seedSpeedrun ? Gold : new Color(0.7f, 0.7f, 0.75f);
            TextFit.Label(right, Loc.T("ON"), _seedToggle);
        }

        /// <summary>Beside the pause menu in a speedrun: the tools, each a toggle.</summary>
        void DrawSpeedrunTools(Rect pause)
        {
            const float w = 340f, rowH = 64f, gap = 14f;
            var box = new Rect(pause.xMax + 20f, pause.y, w, 80f + 2 * rowH + gap + 24f);   // (ghost and splits: the speed meter is always on now, like momentum)
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.82f));
            TextFit.Label(new Rect(box.x, box.y + 22f, box.width, 40f), Loc.T("TRAINING"), _label);
            float y = box.y + 80f, x = box.x + 30f, bw = w - 60f;
            if (PadNav.Button(new Rect(x, y, bw, rowH), Speedrun.ShowGhost ? Loc.T("GHOST: ON") : Loc.T("GHOST: OFF"), _bigButton)) Speedrun.ShowGhost = !Speedrun.ShowGhost;
            y += rowH + gap;
            if (PadNav.Button(new Rect(x, y, bw, rowH), Speedrun.ShowSplits ? Loc.T("SPLITS: ON") : Loc.T("SPLITS: OFF"), _bigButton)) Speedrun.ShowSplits = !Speedrun.ShowSplits;
        }
    }
}
