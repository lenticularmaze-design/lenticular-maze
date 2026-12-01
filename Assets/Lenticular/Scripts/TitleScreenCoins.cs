using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Coin Rush's overlays (Multiplayer Arcade): the clock, the next coins and huge coin (under the
    /// compass), your points and place, what just happened, the scoreboard, results and setup rules.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color CoinGold = new Color(1f, 0.82f, 0.3f);

        void DrawCoinsHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            var me = s.LocalPlayer;
            int oldSize = _seedInfo.fontSize;
            float flash = GameSettings.Blink(8f);

            // Under the compass: the huge coin if one's out, else when the next coins come.
            if (s.RaceStarted)
            {
                var big = s.BigCoinOut;
                var w = new Rect((UiScale.W - 760f) / 2f, 112f, 760f, 38f);
                string text;
                if (big.HasValue)
                {
                    bool here = world.universes.Current == big.Value.dim;
                    text = here ? Loc.T("THE HUGE COIN IS IN THIS DIMENSION!  ·  50 POINTS") : Loc.F($"HUGE COIN IN DIMENSION {big.Value.dim + 1}  ·  50 POINTS");
                    Fill(w, new Color(0.55f + 0.25f * flash, 0.4f + 0.15f * flash, 0.05f, 0.85f));
                    _seedInfo.normal.textColor = Color.white;
                }
                else
                {
                    text = Loc.F($"NEW COINS IN {Mathf.CeilToInt(s.NextWaveIn)}  ·  HUGE COIN IN {Mathf.CeilToInt(s.NextBigCoinIn)}");
                    Fill(w, new Color(0f, 0f, 0f, 0.6f));
                    _seedInfo.normal.textColor = CoinGold;
                }
                Fill(new Rect(w.x, w.y, w.width, UiScale.Hair(2f)), new Color(1f, 0.82f, 0.3f, 0.85f));
                Fill(new Rect(w.x, w.yMax - 2f, w.width, UiScale.Hair(2f)), new Color(1f, 0.82f, 0.3f, 0.85f));
                _seedInfo.fontSize = 20;
                TextFit.Label(w, text, _seedInfo);
            }

            var r = Banner("coins", 520f, 158f, 64f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            float t = s.CoinsTimeLeft;
            _seedInfo.fontSize = 22;
            _seedInfo.normal.textColor = t < 30f ? new Color(1f, 0.45f, 0.4f) : Gold;
            TextFit.Line("coins", new Rect(r.x, r.y + 4f, r.width, 30f), Loc.F($"COIN RUSH  ·  {(int)(t / 60f)}:{(int)t % 60:00}"), _seedInfo);
            if (me != null)
            {
                var list = s.Standings();
                _seedInfo.fontSize = 16;
                _seedInfo.normal.textColor = Color.white;
                TextFit.Line("coins", new Rect(r.x, r.y + 34f, r.width, 24f), Loc.F($"You: {MultiplayerSession.PointsOf(me)} points  ·  {Ordinal(list.IndexOf(me) + 1)} of {list.Count}"), _seedInfo);
            }

            DrawArcadeFeed(r, s); // (the last few events, each on one line on a wide strip under the box)
            _seedInfo.fontSize = oldSize;
        }

        void DrawCoinsList()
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
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : i == 0 && p.coins > 0 ? Gold : CoinGold;
                TextFit.Label(new Rect(r.xMax - 90f, r.y, 90f, r.height), p.left ? Loc.T("left") : MultiplayerSession.PointsOf(p).ToString(), _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                _rowLabel.fontSize = old;
                RaceVoiceIcon(box, r, p);
            }
            _rowLabel.normal.textColor = Color.white;
        }

        void DrawCoinsResults()
        {
            var s = Session;
            var list = s.Standings();
            const float w = 900f, rowH = 46f;
            float h = 170f + list.Count * rowH + 110f;
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, panel.width + 6f, panel.height + 6f), new Color(1f, 0.82f, 0.3f, 0.85f));
            UiLook.Panel(panel, new Color(0.05f, 0.07f, 0.05f, 0.98f));

            var me = s.LocalPlayer;
            bool won = me != null && list.Count > 0 && me.coins > 0 && me.coins >= list[0].coins;
            TextFit.Label(new Rect(panel.x, panel.y + 18f, panel.width, 36f), won ? Loc.T("MONEY, MONEY, MONEY!") : Loc.T("COIN RUSH"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(panel.x, panel.y + 56f, panel.width, 26f), s.Settings.Describe(), _seedInfo);
            if (me != null && list.Count > 0)
            {
                _seedInfo.normal.textColor = won ? Gold : CoinGold;
                TextFit.Label(new Rect(panel.x, panel.y + 84f, panel.width, 26f), won
                    ? Loc.F($"Richest in the maze with {MultiplayerSession.PointsOf(me)} points!")
                    : Loc.F($"{list[0].name} got rich with {MultiplayerSession.PointsOf(list[0])}. You banked {MultiplayerSession.PointsOf(me)}."), _seedInfo);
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
                int place = 1;
                foreach (var q in list) if (q.coins > p.coins && !q.left) place++;
                _rowLabel.normal.textColor = place == 1 && p.coins > 0 ? Gold : Color.white;
                TextFit.Label(new Rect(cx[0], ry, 60f, rowH - 4f), p.left ? "–" : place.ToString(), _rowLabel);
                Dot(new Rect(cx[1], ry + (rowH - 4f) / 2f - 7f, 14f, 14f), p.color);
                NameWithTitle(new Rect(cx[1] + 24f, ry, 420f, rowH - 4f), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : place == 1 && p.coins > 0 ? Gold : CoinGold;
                TextFit.Label(new Rect(cx[2], ry, 300f, rowH - 4f), p.left ? Loc.T("left the game") : MultiplayerSession.PointsOf(p).ToString(), _rowLabel);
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
