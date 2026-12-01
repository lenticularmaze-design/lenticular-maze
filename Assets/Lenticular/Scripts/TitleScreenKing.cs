using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// King of the Dimension's overlays (Multiplayer Arcade): the zone's dimension, what it's worth
    /// and how long it stays (under the compass), the game clock and your points, what just
    /// happened, the scoreboard, the results, and its rules in the setup windows.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color RoyalPurple = new Color(0.78f, 0.55f, 1f);

        void DrawKingHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            var me = s.LocalPlayer;
            float flash = GameSettings.Blink(10f);
            int oldSize = _seedInfo.fontSize;

            // The zone, right under the compass.
            if (s.RaceStarted && s.KingSpotIndex >= 0)
            {
                var spot = s.KingSpot;
                float left = s.KingSpotLeft;
                int secs = Mathf.Max(0, Mathf.CeilToInt(left));
                bool scored = me != null && s.ScoredHere(me);
                bool wrongDim = me != null && !scored && me.cell == spot.cell && world.universes.Current != spot.dim;
                var w = new Rect((UiScale.W - 760f) / 2f, 112f, 760f, 38f);
                string text;
                Color fill, ink;
                if (wrongDim)
                {
                    text = Loc.F($"WRONG DIMENSION!  SHIFT TO {spot.dim + 1} TO TAKE THE ZONE");
                    fill = new Color(0.55f + 0.35f * flash, 0f, 0f, 0.8f + 0.15f * flash);
                    ink = Color.white;
                }
                else if (scored)
                {
                    text = Loc.F($"YOU SCORED HERE  ·  NEXT ZONE IN {secs}");
                    fill = new Color(0f, 0f, 0f, 0.55f);
                    ink = new Color(0.55f, 1f, 0.5f);
                }
                else
                {
                    text = Loc.F($"ZONE  ·  DIMENSION {spot.dim + 1}  ·  WORTH {MultiplayerSession.KingValue(left)}  ·  {secs}");
                    fill = new Color(0.32f, 0.12f, 0.55f, 0.82f);
                    ink = Color.Lerp(RoyalPurple, Color.white, 0.5f);
                }
                Fill(w, fill);
                Fill(new Rect(w.x, w.y, w.width, UiScale.Hair(2f)), new Color(1f, 0.8f, 0.35f, 0.85f));
                Fill(new Rect(w.x, w.yMax - 2f, w.width, UiScale.Hair(2f)), new Color(1f, 0.8f, 0.35f, 0.85f));
                _seedInfo.fontSize = 20;
                _seedInfo.normal.textColor = ink;
                TextFit.Label(w, text, _seedInfo);
            }

            // The clock and your points.
            var r = Banner("king", 520f, 158f, 64f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            float t = s.KingTimeLeft;
            _seedInfo.fontSize = 22;
            _seedInfo.normal.textColor = t < 30f ? new Color(1f, 0.45f, 0.4f) : Gold;
            TextFit.Line("king", new Rect(r.x, r.y + 4f, r.width, 30f), Loc.F($"KING OF THE DIMENSION  ·  {(int)(t / 60f)}:{(int)t % 60:00}"), _seedInfo);
            if (me != null)
            {
                var list = s.Standings();
                int place = list.IndexOf(me) + 1;
                _seedInfo.fontSize = 16;
                _seedInfo.normal.textColor = Color.white;
                TextFit.Line("king", new Rect(r.x, r.y + 34f, r.width, 24f), Loc.F($"You: {me.kingPoints} points  ·  {Ordinal(place)} of {list.Count}"), _seedInfo);
            }

            // What just happened.
            DrawArcadeFeed(r, s); // (the last few events, each on one line on a wide strip under the box)
            _seedInfo.fontSize = oldSize;
        }

        // (Translated here: the table's rows are "{0}st", "{0}nd", "{0}rd" and "{0}th", so a language writes its own, "{0}." say.)
        static string Ordinal(int n) => n % 100 >= 11 && n % 100 <= 13 ? Loc.F($"{n}th") : n % 10 == 1 ? Loc.F($"{n}st") : n % 10 == 2 ? Loc.F($"{n}nd") : n % 10 == 3 ? Loc.F($"{n}rd") : Loc.F($"{n}th");

        /// <summary>Left side: the scoreboard.</summary>
        void DrawKingList()
        {
            var list = Session.Standings();
            const float w = 300f, rowH = 30f;
            var box = new Rect(14f, UiScale.H * 0.42f, w, 36f + list.Count * rowH);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.55f));
            TextFit.Label(new Rect(box.x, box.y + 4f, box.width, 26f), Loc.T("POINTS"), _colHeader);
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
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : i == 0 && p.kingPoints > 0 ? Gold : RoyalPurple;
                TextFit.Label(new Rect(r.xMax - 90f, r.y, 90f, r.height), p.left ? Loc.T("left") : p.kingPoints.ToString(), _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                _rowLabel.fontSize = old;
                RaceVoiceIcon(box, r, p);
            }
            _rowLabel.normal.textColor = Color.white;
        }

        void DrawKingResults()
        {
            var s = Session;
            var list = s.Standings();
            const float w = 900f, rowH = 46f;
            float h = 170f + list.Count * rowH + 110f;
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, panel.width + 6f, panel.height + 6f), new Color(0.7f, 0.45f, 1f, 0.85f));
            UiLook.Panel(panel, new Color(0.06f, 0.04f, 0.09f, 0.98f));

            var me = s.LocalPlayer;
            bool won = me != null && list.Count > 0 && me.kingPoints > 0 && me.kingPoints >= list[0].kingPoints;
            TextFit.Label(new Rect(panel.x, panel.y + 18f, panel.width, 36f), won ? Loc.T("LONG LIVE THE KING!") : Loc.T("KING OF THE DIMENSION"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(panel.x, panel.y + 56f, panel.width, 26f), s.Settings.Describe(), _seedInfo);
            if (me != null && list.Count > 0)
            {
                _seedInfo.normal.textColor = won ? Gold : RoyalPurple;
                TextFit.Label(new Rect(panel.x, panel.y + 84f, panel.width, 26f), won
                    ? Loc.F($"You ruled the dimensions with {me.kingPoints} points!")
                    : Loc.F($"{list[0].name} took the crown with {list[0].kingPoints}. You scored {me.kingPoints}."), _seedInfo);
            }

            float[] cx = { panel.x + 30f, panel.x + 90f, panel.x + 560f };
            float hy = panel.y + 120f;
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(cx[0], hy, 60f, 24f), "#", _colHeader);
            TextFit.Label(new Rect(cx[1], hy, 300f, 24f), Loc.T("PLAYER"), _colHeader);
            TextFit.Label(new Rect(cx[2], hy, 300f, 24f), Loc.T("POINTS"), _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                float ry = hy + 30f + i * rowH;
                if (p.isLocal) Fill(new Rect(panel.x + 16f, ry, panel.width - 32f, rowH - 4f), new Color(1f, 0.82f, 0.25f, 0.1f));
                // (Equal points share a place.)
                int place = 1;
                foreach (var q in list) if (q.kingPoints > p.kingPoints && !q.left) place++;
                _rowLabel.normal.textColor = place == 1 && p.kingPoints > 0 ? Gold : Color.white;
                TextFit.Label(new Rect(cx[0], ry, 60f, rowH - 4f), p.left ? "–" : place.ToString(), _rowLabel);
                Dot(new Rect(cx[1], ry + (rowH - 4f) / 2f - 7f, 14f, 14f), p.color);
                NameWithTitle(new Rect(cx[1] + 24f, ry, 420f, rowH - 4f), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : place == 1 && p.kingPoints > 0 ? Gold : RoyalPurple;
                TextFit.Label(new Rect(cx[2], ry, 300f, rowH - 4f), p.left ? Loc.T("left the game") : $"{p.kingPoints}", _rowLabel);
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
