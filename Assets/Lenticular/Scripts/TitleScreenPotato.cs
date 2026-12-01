using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Hot Potato's overlays (Multiplayer Arcade): who has the bomb and how long its fuse has left
    /// (under the compass), who's out, the list, the results and the setup rules. Also the shared
    /// "you're out" bar for knock-out modes (Hot Potato, Thin Ice).
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color BombRed = new Color(1f, 0.42f, 0.3f);

        void DrawPotatoHud()
        {
            var s = Session;
            if (s.State != SessionState.Racing) return;
            var me = s.LocalPlayer;
            var holder = s.BombHolder;
            bool mine = holder != null && holder == me;
            float flash = GameSettings.Blink(Mathf.Lerp(16f, 6f, s.FuseLeft / MultiplayerSession.PotatoFuse));
            int oldSize = _seedInfo.fontSize;

            if (s.RaceStarted && !s.PotatoOver && (me == null || me.outAt < 0f))
            {
                string text;
                Color fill = new Color(0f, 0f, 0f, 0.6f), ink = BombRed;
                int fuse = Mathf.CeilToInt(s.FuseLeft);
                if (mine)
                {
                    fill = new Color(0.5f + 0.3f * flash, 0.08f, 0.05f, 0.88f);
                    ink = Color.white;
                    text = Loc.F($"YOU HAVE THE BOMB  ·  PASS IT ON!  ·  {fuse}");
                }
                else if (holder == null) text = Loc.F($"NEW BOMB IN {Mathf.CeilToInt(s.NextBombIn)}");
                else text = Loc.F($"{holder.name.ToUpperInvariant()} HAS THE BOMB  ·  {fuse}");
                var w = new Rect((UiScale.W - 760f) / 2f, 112f, 760f, 38f);
                Fill(w, fill);
                Fill(new Rect(w.x, w.y, w.width, UiScale.Hair(2f)), new Color(1f, 0.45f, 0.3f, 0.85f));
                Fill(new Rect(w.x, w.yMax - 2f, w.width, UiScale.Hair(2f)), new Color(1f, 0.45f, 0.3f, 0.85f));
                _seedInfo.fontSize = 20;
                _seedInfo.normal.textColor = ink;
                while (_seedInfo.fontSize > 12 && _seedInfo.CalcSize(new GUIContent(text)).x > w.width - 20f) _seedInfo.fontSize--;
                TextFit.Label(w, text, _seedInfo);
            }

            var r = Banner("potato", 520f, 158f, 64f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            _seedInfo.fontSize = 22;
            _seedInfo.normal.textColor = Gold;
            TextFit.Line("potato", new Rect(r.x, r.y + 4f, r.width, 30f), Loc.F($"HOT POTATO  ·  {s.PlayersStillIn} STILL IN"), _seedInfo);
            _seedInfo.fontSize = 16;
            _seedInfo.normal.textColor = Color.white;
            var from = s.BombPassedFrom;
            string sub = me != null && me.outAt >= 0f ? (s.PotatoFrenzy ? Loc.T("Past 3:00: the fuse won't reset") : Loc.T("You're out: watching the rest"))
                : s.PotatoFrenzy && holder != null ? (mine ? Loc.T("Past 3:00: the fuse won't reset. Pass it to anyone!") : Loc.T("Past 3:00: the fuse won't reset"))
                : mine && from != null && s.NoPassBackLeft > 0f ? Loc.F($"Can't pass it back to {from.name} for {Mathf.CeilToInt(s.NoPassBackLeft)} s")
                : mine ? Loc.T("Catch anyone in your dimension to pass it")
                : holder != null && holder.dimension == (me != null ? me.dimension : -1) ? Loc.T("The bomb is in your dimension: keep away!")
                : Loc.T("Keep away from whoever has the bomb");
            TextFit.Line("potato", new Rect(r.x, r.y + 34f, r.width, 24f), sub, _seedInfo);

            DrawArcadeFeed(r, s);
            _seedInfo.fontSize = oldSize;
            DrawOutBar(Loc.T("THE BOMB WENT OFF: YOU'RE OUT"));
        }

        /// <summary>The last few things that happened, under the HUD box.</summary>
        /// <summary>
        /// A HUD banner's box, centred across the top: <paramref name="atLeast"/> wide (its width in
        /// English), or as wide as its lines (drawn with TextFit.Line and the same name) need in the
        /// language in use.
        /// </summary>
        static Rect Banner(string box, float atLeast, float y, float h)
        {
            float w = TextFit.Grown(box, atLeast, UiScale.W - 40f);
            return new Rect((UiScale.W - w) / 2f, y, w, h);
        }

        void DrawArcadeFeed(Rect r, MultiplayerSession s)
        {
            float y = r.yMax + 8f;
            int oldSize = _seedInfo.fontSize;
            bool oldWrap = _seedInfo.wordWrap;
            // Each line on one line, never wrapped onto the next: a wide strip centred under the box,
            // and long lines (two long names in "X passed the bomb to Y!") shrunk to fit.
            float w = Mathf.Max(r.width, Mathf.Min(900f, UiScale.W - 40f));
            float x = r.center.x - w / 2f;
            _seedInfo.wordWrap = false;
            for (int i = s.InfectedFeed.Count - 1; i >= 0 && i >= s.InfectedFeed.Count - 3; i--)
            {
                var f = s.InfectedFeed[i];
                float a = Mathf.Clamp01(5f - (Time.unscaledTime - f.at));
                _seedInfo.fontSize = 20;
                while (_seedInfo.fontSize > 12 && _seedInfo.CalcSize(new GUIContent(f.text)).x > w - 16f) _seedInfo.fontSize--;
                _seedInfo.normal.textColor = new Color(0f, 0f, 0f, 0.8f * a);
                TextFit.Label(new Rect(x + 1.5f, y + 1.5f, w, 28f), f.text, _seedInfo);
                _seedInfo.normal.textColor = new Color(f.color.r, f.color.g, f.color.b, a);
                TextFit.Label(new Rect(x, y, w, 28f), f.text, _seedInfo);
                y += 28f;
            }
            _seedInfo.wordWrap = oldWrap;
            _seedInfo.fontSize = oldSize;
        }

        /// <summary>Knocked out (Hot Potato, Thin Ice): why, and who you're watching.</summary>
        void DrawOutBar(string why)
        {
            var s = Session;
            var me = s.LocalPlayer;
            if (me == null || me.outAt < 0f || !s.LocalFinished) return;
            DrawSpectateBar();
            var bar = new Rect((UiScale.W - 820f) / 2f, UiScale.H - 170f, 820f, 140f);
            _seedInfo.normal.textColor = new Color(1f, 0.5f, 0.42f);
            TextFit.Label(new Rect(bar.x, bar.y + 8f, bar.width, 30f), why, _seedInfo);
        }

        /// <summary>Left side: everyone, the carrier marked, the knocked out greyed.</summary>
        void DrawOutList(string title, bool potato)
        {
            var s = Session;
            var list = s.Players;
            const float w = 300f, rowH = 30f;
            var box = new Rect(14f, UiScale.H * 0.42f, w, 36f + list.Count * rowH);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.55f));
            TextFit.Label(new Rect(box.x, box.y + 4f, box.width, 26f), title, _colHeader);
            var holder = potato ? s.BombHolder : null;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                bool out_ = p.outAt >= 0f;
                var r = new Rect(box.x + 10f, box.y + 34f + i * rowH, box.width - 20f, rowH);
                Dot(new Rect(r.x, r.center.y - 6f, 12f, 12f), out_ || p.left ? new Color(p.color.r, p.color.g, p.color.b, 0.35f) : p.color);
                _rowLabel.normal.textColor = out_ || p.left ? new Color(0.6f, 0.6f, 0.66f) : p.isLocal ? Gold : Color.white;
                int old = _rowLabel.fontSize;
                _rowLabel.fontSize = 15;
                NameWithRibbon(new Rect(r.x + 20f, r.y, r.width - 110f, r.height), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleRight;
                _rowLabel.normal.textColor = p.left || out_ ? new Color(0.6f, 0.6f, 0.66f) : p == holder ? BombRed : new Color(0.75f, 0.75f, 0.8f);
                TextFit.Label(new Rect(r.xMax - 90f, r.y, 90f, r.height), p.left ? Loc.T("left") : out_ ? Loc.T("out") : p == holder ? Loc.T("BOMB") : "", _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                _rowLabel.fontSize = old;
                RaceVoiceIcon(box, r, p);
            }
            _rowLabel.normal.textColor = Color.white;
        }

        /// <summary>Results for a knock-out game: the last one standing, then who lasted longest.</summary>
        void DrawOutResults(string mode, Color edge, string winLine, string loseLine)
        {
            var s = Session;
            var list = s.Standings();
            const float w = 900f, rowH = 46f;
            float h = 170f + list.Count * rowH + 110f;
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, panel.width + 6f, panel.height + 6f), new Color(edge.r, edge.g, edge.b, 0.85f));
            UiLook.Panel(panel, new Color(0.06f, 0.05f, 0.06f, 0.98f));

            var me = s.LocalPlayer;
            var winner = s.LastStanding;
            TextFit.Label(new Rect(panel.x, panel.y + 18f, panel.width, 36f),
                winner == null ? Loc.F($"{mode}  ·  NOBODY LEFT STANDING") : winner == me ? Loc.T("YOU'RE THE LAST ONE STANDING!") : Loc.F($"{winner.name.ToUpperInvariant()} IS THE LAST ONE STANDING"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(panel.x, panel.y + 56f, panel.width, 26f), s.Settings.Describe(), _seedInfo);
            if (me != null)
            {
                int place = list.IndexOf(me) + 1;
                _seedInfo.normal.textColor = winner == me ? Gold : edge;
                TextFit.Label(new Rect(panel.x, panel.y + 84f, panel.width, 26f), winner == me ? winLine
                    : me.outAt >= 0f ? Loc.F($"{loseLine}  ·  {Ordinal(place)} of {list.Count}, out at {Clock(me.outAt)}") : Loc.F($"{Ordinal(place)} of {list.Count}"), _seedInfo);
            }

            float[] cx = { panel.x + 30f, panel.x + 90f, panel.x + 560f };
            float hy = panel.y + 120f;
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(cx[0], hy, 60f, 24f), "#", _colHeader);
            TextFit.Label(new Rect(cx[1], hy, 300f, 24f), Loc.T("PLAYER"), _colHeader);
            TextFit.Label(new Rect(cx[2], hy, 300f, 24f), Loc.T("LASTED"), _colHeader);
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
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : won ? Gold : edge;
                TextFit.Label(new Rect(cx[2], ry, 300f, rowH - 4f), p.left ? Loc.T("left the game") : won ? Loc.T("LAST STANDING") : p.outAt >= 0f ? Loc.F($"out at {Clock(p.outAt)}") : Loc.T("still in"), _rowLabel);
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

        /// <summary>
        /// The buttons under an arcade round's results, once they've shown a moment (user's rules):
        /// - Solo Party Night: LEAVE or NEXT ROUND; after the last round (final scores up) LEAVE or PLAY AGAIN.
        /// - Online Party Night: just LEAVE, and the next round starts by itself 10 s after everyone's
        ///   done; after the last round LEAVE or PLAY AGAIN (staying in the lobby for another party).
        /// - Any other arcade game: LEAVE or PLAY AGAIN.
        /// </summary>
        /// <summary>The line under an arcade round's results: a ranked Party Night's final scoreboard counts; otherwise nothing does.</summary>
        string ArcadeResultNote()
        {
            var s = Session;
            return s != null && s.Settings.party && s.Settings.ranked && !s.IsPrivate
                ? Loc.T("Ranked Party Night: the final scoreboard counts as one ranked match on Ranked Podiums (no ELO).")
                : Loc.T("Multiplayer Arcade: just for fun, nothing here counts toward leaderboards, ratings or records.");
        }

        void DrawArcadeResultButtons(Rect panel)
        {
            var s = Session;
            DrawPartyVote(panel); // (Party Night: the vote for the next round, under the results)
            if (s.ResultsShownFor < MultiplayerSession.ResultsButtonsDelay) return;
            float bw = 240f, by = panel.yMax - 80f;
            if (s.PartyAutoNext)
            {
                // Online Party Night mid-party: just LEAVE, centred (the vote's ring under the results counts down to the next round).
                if (PadNav.Button(new Rect(panel.center.x - bw / 2f, by, bw, 60f), Loc.T("LEAVE"), _bigButton)) s.Leave();
                return;
            }
            if (PadNav.Button(new Rect(panel.center.x - bw - 12f, by, bw, 60f), Loc.T("LEAVE"), _bigButton)) s.Leave();
            string again = s.Settings.party && !s.PartyFinal ? Loc.T("NEXT ROUND") : Loc.T("PLAY AGAIN");
            if (PadNav.Button(new Rect(panel.center.x + 12f, by, bw, 60f), again, _bigButton)) s.Rematch();
        }
    }
}
