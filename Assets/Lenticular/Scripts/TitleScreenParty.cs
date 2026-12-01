using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Party Night's overlays (Multiplayer Arcade): the setup rules, which round this is (during
    /// play), and the running scoreboard beside each round's results, a podium after the last.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color PartyPink = new Color(1f, 0.6f, 0.95f);

        /// <summary>During a Party Night round: which round it is, at the bottom of the screen.</summary>
        void DrawPartyBanner()
        {
            var s = Session;
            if (!s.Settings.party || s.State != SessionState.Racing) return;
            if (world.hud != null && world.hud.FullMapOpen) return;
            var r = new Rect((UiScale.W - 520f) / 2f, UiScale.H - 46f, 520f, 32f);
            Fill(r, new Color(0.12f, 0.03f, 0.12f, 0.7f));
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 17;
            _seedInfo.normal.textColor = PartyPink;
            TextFit.Label(r, Loc.F($"PARTY NIGHT  ·  ROUND {s.PartyRound} OF {MatchSettings.PartyRounds}  ·  {Loc.Upper(Loc.T(MatchSettings.ArcadeName(s.Settings.arcade)))}"), _seedInfo);
            _seedInfo.fontSize = oldSize;
        }

        /// <summary>Beside a round's results: the scoreboard so far (this round's points in brackets); after the last round, the podium.</summary>
        void DrawPartyBoard()
        {
            var s = Session;
            if (!s.Settings.party) return;
            var table = s.PartyTable();
            bool final = s.PartyFinal;
            const float w = 400f, rowH = 34f;
            float podium = final && table.Count > 0 ? 190f : 0f;
            float h = 90f + podium + table.Count * rowH + 40f;
            var box = new Rect(UiScale.W - w - 24f, Mathf.Max(24f, (UiScale.H - h) / 2f), w, h);
            Fill(new Rect(box.x - 3f, box.y - 3f, box.width + 6f, box.height + 6f), new Color(1f, 0.55f, 0.95f, 0.8f));
            UiLook.Panel(box, new Color(0.08f, 0.03f, 0.08f, 0.97f));
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 22;
            _seedInfo.normal.textColor = PartyPink;
            TextFit.Label(new Rect(box.x, box.y + 12f, box.width, 30f), final ? Loc.T("PARTY NIGHT  ·  FINAL") : Loc.T("PARTY NIGHT"), _seedInfo);
            _seedInfo.fontSize = 16;
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(box.x, box.y + 44f, box.width, 24f), final ? Loc.T("Most points wins the night") : Loc.F($"After round {s.PartyRound} of {MatchSettings.PartyRounds}"), _seedInfo);

            float y = box.y + 78f;
            var me = s.LocalPlayer;
            if (podium > 0f)
            {
                // The podium: 2nd, 1st, 3rd.
                float[] heights = { 150f, 110f, 80f };
                int[] order = { 1, 0, 2 };
                Color[] metals = { Gold, new Color(0.82f, 0.85f, 0.92f), new Color(0.86f, 0.55f, 0.32f) };
                float bw = (box.width - 60f) / 3f;
                for (int k = 0; k < 3; k++)
                {
                    int place = order[k];
                    if (place >= table.Count) continue;
                    var e = table[place];
                    float bh = heights[place];
                    var block = new Rect(box.x + 20f + k * (bw + 10f), y + podium - 10f - bh, bw, bh);
                    Fill(block, new Color(metals[place].r, metals[place].g, metals[place].b, 0.85f));
                    _seedInfo.fontSize = 30;
                    _seedInfo.normal.textColor = new Color(0.1f, 0.06f, 0.1f);
                    TextFit.Label(new Rect(block.x, block.y + 6f, block.width, 36f), (place + 1).ToString(), _seedInfo);
                    _seedInfo.fontSize = 14;
                    TextFit.Label(new Rect(block.x, block.y + 42f, block.width, 22f), Loc.F($"{e.points} pts"), _seedInfo);
                    _seedInfo.fontSize = 15;
                    _seedInfo.normal.textColor = me != null && e.id == me.id ? Gold : Color.white;
                    string name = me != null && e.id == me.id ? Loc.T("You") : Loc.Keep(e.name);
                    while (_seedInfo.fontSize > 10 && _seedInfo.CalcSize(new GUIContent(name)).x > block.width - 4f) _seedInfo.fontSize--;
                    TextFit.Label(new Rect(block.x - 4f, block.y - 26f, block.width + 8f, 24f), name, _seedInfo);
                }
                y += podium;
            }

            for (int i = 0; i < table.Count; i++)
            {
                var e = table[i];
                var r = new Rect(box.x + 16f, y + i * rowH, box.width - 32f, rowH - 4f);
                bool mine = me != null && e.id == me.id;
                if (mine) Fill(r, new Color(1f, 0.82f, 0.25f, 0.1f));
                var p = s.Players.Find(z => z.id == e.id);
                Dot(new Rect(r.x + 4f, r.center.y - 6f, 12f, 12f), p != null ? p.color : new Color(0.5f, 0.5f, 0.55f));
                _rowLabel.normal.textColor = mine ? Gold : Color.white;
                int old = _rowLabel.fontSize;
                _rowLabel.fontSize = 15;
                TextFit.Label(new Rect(r.x + 24f, r.y, 40f, r.height), $"{i + 1}.", _rowLabel);
                TextFit.Label(new Rect(r.x + 52f, r.y, r.width - 170f, r.height), mine ? Loc.F($"{e.name} (you)") : Loc.Keep(e.name), _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleRight;
                _rowLabel.normal.textColor = PartyPink;
                TextFit.Label(new Rect(r.xMax - 120f, r.y, 60f, r.height), e.last > 0 ? $"+{e.last}" : "", _rowLabel);
                _rowLabel.normal.textColor = mine ? Gold : Color.white;
                TextFit.Label(new Rect(r.xMax - 60f, r.y, 56f, r.height), e.points.ToString(), _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                _rowLabel.fontSize = old;
            }
            if (table.Count == 0)
            {
                _seedInfo.normal.textColor = Grey;
                TextFit.Label(new Rect(box.x, y, box.width, 26f), Loc.T("Adding up the points…"), _seedInfo);
            }
            _rowLabel.normal.textColor = Color.white;
            _seedInfo.fontSize = oldSize;
        }
    }
}
