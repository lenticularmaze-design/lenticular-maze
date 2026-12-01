using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Key Heist's overlays (Multiplayer Arcade): who has the key and what to do (under the compass),
    /// when the goal opens, what just happened, the list, the results, and the setup rules.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color BrassColour = new Color(1f, 0.78f, 0.38f);

        void DrawHeistHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            var me = s.LocalPlayer;
            var holder = s.KeyHolder;
            bool mine = holder != null && holder == me;
            float flash = GameSettings.Blink(10f);
            int oldSize = _seedInfo.fontSize;

            if (s.RaceStarted)
            {
                string text;
                Color fill = new Color(0f, 0f, 0f, 0.6f), ink = BrassColour;
                int safe = Mathf.CeilToInt(s.KeySafeLeft);
                if (mine)
                {
                    fill = new Color(0.45f + 0.25f * flash, 0.3f + 0.15f * flash, 0.05f, 0.85f);
                    ink = Color.white;
                    text = s.KeySafe ? Loc.F($"YOU HAVE THE KEY  ·  SAFE FOR {safe}")
                        : s.HeistGoalOpen ? Loc.T("YOU HAVE THE KEY  ·  GET TO THE GOAL!")
                        : Loc.F($"YOU HAVE THE KEY  ·  KEEP IT  ·  GOAL OPENS IN {Clock(s.HeistGoalOpensIn)}");
                }
                else if (holder == null) text = Loc.T("THE KEY IS LOOSE  ·  GRAB IT!");
                else text = s.KeySafe ? Loc.F($"{Loc.Upper(holder.name)} HAS THE KEY  ·  SAFE FOR {safe}")
                                      : Loc.F($"{Loc.Upper(holder.name)} HAS THE KEY  ·  STEAL IT!");
                var w = new Rect((UiScale.W - 760f) / 2f, 112f, 760f, 38f);
                Fill(w, fill);
                Fill(new Rect(w.x, w.y, w.width, UiScale.Hair(2f)), new Color(1f, 0.78f, 0.38f, 0.85f));
                Fill(new Rect(w.x, w.yMax - 2f, w.width, UiScale.Hair(2f)), new Color(1f, 0.78f, 0.38f, 0.85f));
                _seedInfo.fontSize = 20;
                _seedInfo.normal.textColor = ink;
                // Names can be long: shrink to fit.
                while (_seedInfo.fontSize > 12 && _seedInfo.CalcSize(new GUIContent(text)).x > w.width - 20f) _seedInfo.fontSize--;
                TextFit.Label(w, text, _seedInfo);
            }

            // The goal's status.
            var r = Banner("heist", 520f, 158f, 64f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            _seedInfo.fontSize = 22;
            _seedInfo.normal.textColor = s.HeistGoalOpen ? new Color(0.55f, 1f, 0.55f) : Gold;
            TextFit.Line("heist", new Rect(r.x, r.y + 4f, r.width, 30f), s.HeistGoalOpen ? Loc.T("KEY HEIST  ·  THE GOAL IS OPEN") : Loc.F($"KEY HEIST  ·  GOAL APPEARS IN {Clock(s.HeistGoalOpensIn)}"), _seedInfo);
            _seedInfo.fontSize = 16;
            _seedInfo.normal.textColor = Color.white;
            float capLeft = Mathf.Max(0f, MultiplayerSession.HeistMaxTime - s.RaceTime);
            TextFit.Line("heist", new Rect(r.x, r.y + 34f, r.width, 24f), s.HeistGoalOpen
                ? (s.KeySafe ? Loc.T("The barrier's up while the key is newly taken") : Loc.F($"First out with the key wins  ·  {Clock(capLeft)} left"))
                : Loc.T("Grab the key and hold on to it"), _seedInfo);

            DrawArcadeFeed(r, s); // (the last few events, each on one line on a wide strip under the box)
            _seedInfo.fontSize = oldSize;
        }

        static string Clock(float t) => $"{(int)(t / 60f)}:{(int)t % 60:00}";

        /// <summary>Left side: everyone, the key's holder marked.</summary>
        void DrawHeistList()
        {
            var s = Session;
            var list = s.Players;
            const float w = 300f, rowH = 30f;
            var box = new Rect(14f, UiScale.H * 0.42f, w, 36f + list.Count * rowH);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.55f));
            TextFit.Label(new Rect(box.x, box.y + 4f, box.width, 26f), Loc.T("KEY HEIST"), _colHeader);
            var holder = s.KeyHolder;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                var r = new Rect(box.x + 10f, box.y + 34f + i * rowH, box.width - 20f, rowH);
                Dot(new Rect(r.x, r.center.y - 6f, 12f, 12f), p.color);
                _rowLabel.normal.textColor = p.isLocal ? Gold : Color.white;
                int old = _rowLabel.fontSize;
                _rowLabel.fontSize = 15;
                NameWithRibbon(new Rect(r.x + 20f, r.y, r.width - 110f, r.height), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleRight;
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : p == holder ? BrassColour : new Color(0.75f, 0.75f, 0.8f);
                TextFit.Label(new Rect(r.xMax - 90f, r.y, 90f, r.height), p.left ? Loc.T("left") : p == holder ? Loc.T("KEY") : "", _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                _rowLabel.fontSize = old;
                RaceVoiceIcon(box, r, p);
            }
            _rowLabel.normal.textColor = Color.white;
        }

        void DrawHeistResults()
        {
            var s = Session;
            var list = s.Standings();
            const float w = 900f, rowH = 46f;
            float h = 170f + list.Count * rowH + 110f;
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, panel.width + 6f, panel.height + 6f), new Color(1f, 0.72f, 0.3f, 0.85f));
            UiLook.Panel(panel, new Color(0.07f, 0.06f, 0.04f, 0.98f));

            var me = s.LocalPlayer;
            var winner = s.HeistWinner;
            TextFit.Label(new Rect(panel.x, panel.y + 18f, panel.width, 36f),
                winner == null ? Loc.T("NOBODY GOT OUT") : winner == me ? Loc.T("YOU ESCAPED WITH THE KEY!") : Loc.F($"{Loc.Upper(winner.name)} ESCAPED WITH THE KEY"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(panel.x, panel.y + 56f, panel.width, 26f), s.Settings.Describe(), _seedInfo);
            if (me != null)
            {
                _seedInfo.normal.textColor = winner == me ? Gold : BrassColour;
                TextFit.Label(new Rect(panel.x, panel.y + 84f, panel.width, 26f), winner == me ? Loc.T("The lock never stood a chance.")
                    : me.keyHeld > 0f ? Loc.F($"You held the key for {Mathf.RoundToInt(me.keyHeld)} s.") : Loc.T("You never got your hands on the key."), _seedInfo);
            }

            float[] cx = { panel.x + 30f, panel.x + 90f, panel.x + 560f };
            float hy = panel.y + 120f;
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(cx[0], hy, 60f, 24f), "#", _colHeader);
            TextFit.Label(new Rect(cx[1], hy, 300f, 24f), Loc.T("PLAYER"), _colHeader);
            TextFit.Label(new Rect(cx[2], hy, 300f, 24f), Loc.T("KEY"), _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                float ry = hy + 30f + i * rowH;
                if (p.isLocal) Fill(new Rect(panel.x + 16f, ry, panel.width - 32f, rowH - 4f), new Color(1f, 0.82f, 0.25f, 0.1f));
                bool won = winner != null && p == winner;
                _rowLabel.normal.textColor = won ? Gold : Color.white;
                TextFit.Label(new Rect(cx[0], ry, 60f, rowH - 4f), p.left ? "–" : (i + 1).ToString(), _rowLabel);
                Dot(new Rect(cx[1], ry + (rowH - 4f) / 2f - 7f, 14f, 14f), p.color);
                NameWithTitle(new Rect(cx[1] + 24f, ry, 420f, rowH - 4f), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : won ? Gold : BrassColour;
                TextFit.Label(new Rect(cx[2], ry, 300f, rowH - 4f), p.left ? Loc.T("left the game") : won ? Loc.T("ESCAPED")
                    : p.keyHeld > 0f ? Loc.F($"held it {Mathf.RoundToInt(p.keyHeld)} s") : "–", _rowLabel);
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
