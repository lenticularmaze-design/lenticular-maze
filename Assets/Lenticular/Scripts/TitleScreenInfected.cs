using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Infected's overlays (Multiplayer Arcade): the round clock and your role under the compass,
    /// what just happened (who was infected), the player list (survivors and zombies) and the results.
    /// </summary>
    public partial class TitleScreen
    {
        static readonly Color InfectedGreen = new Color(0.55f, 1f, 0.4f);

        /// <summary>An Infected score clock, which can go below zero: "2:05", "-0:40".</summary>
        static string ScoreClock(float t)
        {
            int s = Mathf.RoundToInt(Mathf.Abs(t));
            return $"{(t < -0.5f ? "-" : "")}{s / 60}:{s % 60:00}";
        }

        /// <summary>Under the compass: the clock, how many survivors are left, and what you are.</summary>
        void DrawInfectedHud()
        {
            var s = Session;
            var me = s.LocalPlayer;
            bool zombie = me != null && me.infected;
            float left = s.InfectedTimeLeft;
            int survivors = s.SurvivorCount;

            DrawTrackedNotice();
            var r = Banner("infected", 520f, 158f, 64f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.62f));
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 24;
            _seedInfo.normal.textColor = left < 30f ? new Color(1f, 0.45f, 0.4f) : Gold;
            TextFit.Line("infected", new Rect(r.x, r.y + 4f, r.width, 30f),
                zombie ? Loc.F($"INFECT THEM IN  {(int)(left / 60f)}:{(int)left % 60:00}") : Loc.F($"SURVIVE  {(int)(left / 60f)}:{(int)left % 60:00}"), _seedInfo);
            _seedInfo.fontSize = 16;
            _seedInfo.normal.textColor = zombie ? InfectedGreen : Color.white;
            string score = me != null ? "  ·  " + Loc.F($"score {ScoreClock(s.InfectedScore(me))}") : "";
            TextFit.Line("infected", new Rect(r.x, r.y + 34f, r.width, 24f), zombie
                ? Loc.T("You're a ZOMBIE") + "  ·  " + (survivors == 1 ? Loc.F($"{survivors} survivor left") : Loc.F($"{survivors} survivors left")) + score + "  ·  " + Loc.T("+1:00 a catch")
                : Loc.T("You're a SURVIVOR") + "  ·  " + (survivors == 2 ? Loc.F($"{survivors - 1} other left") : Loc.F($"{survivors - 1} others left")) + score + "  ·  " + Loc.T("shift to hide"), _seedInfo);
            _seedInfo.fontSize = oldSize;

            // What just happened (fades after a few seconds).
            DrawArcadeFeed(r, s); // (the last few events, each on one line on a wide strip under the box)
            int big = _seedInfo.fontSize;
            _seedInfo.fontSize = big;
        }

        /// <summary>
        /// Right under the compass, flashing bright red while anyone is tracked: survivors see it when
        /// it's them (and what will shake it off); zombies see who's showing on their map.
        /// </summary>
        void DrawTrackedNotice()
        {
            var s = Session;
            var me = s.LocalPlayer;
            if (me == null || s.State != SessionState.Racing) return;
            string text;
            if (!me.infected)
            {
                if (!s.IsTracked(me)) return;
                float left = s.TrackedTimeLeft(me);
                text = left >= 0f ? Loc.F($"TRACKED  ·  ZOMBIES CAN SEE YOU ON THEIR MAP  ·  {Mathf.CeilToInt(left)}")
                     : me.trackReason == 1 ? Loc.T("TRACKED!  YOU STAYED STILL TOO LONG  ·  MOVE!") : Loc.T("TRACKED!  TOO LONG IN ONE DIMENSION  ·  SHIFT!");
            }
            else
            {
                var tracked = s.TrackedPlayers();
                if (tracked.Count == 0) return;
                var names = new System.Collections.Generic.List<string>();
                foreach (var p in tracked) names.Add(p.name);
                text = Loc.F($"TRACKING  {string.Join(", ", names)}  ·  ON YOUR MAP");
            }
            float flash = GameSettings.Blink(10f);
            var r = new Rect((UiScale.W - 760f) / 2f, 112f, 760f, 38f);
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 20;
            // Too many names to fit: just how many.
            if (me.infected && _seedInfo.CalcSize(new GUIContent(text)).x > r.width - 24f)
            {
                int n = s.TrackedPlayers().Count;
                text = n == 1 ? Loc.F($"TRACKING {n} SURVIVOR  ·  ON YOUR MAP") : Loc.F($"TRACKING {n} SURVIVORS  ·  ON YOUR MAP");
            }
            Fill(r, new Color(0.55f + 0.35f * flash, 0f, 0f, 0.75f + 0.2f * flash));
            Fill(new Rect(r.x, r.y, r.width, UiScale.Hair(2f)), new Color(1f, 0.4f, 0.35f, 0.9f));
            Fill(new Rect(r.x, r.yMax - 2f, r.width, UiScale.Hair(2f)), new Color(1f, 0.4f, 0.35f, 0.9f));
            _seedInfo.normal.textColor = Color.Lerp(new Color(1f, 0.82f, 0.8f), Color.white, flash);
            TextFit.Label(r, text, _seedInfo);
            _seedInfo.fontSize = oldSize;
        }

        /// <summary>Left side: everyone, survivors first, then the zombies.</summary>
        void DrawInfectedList()
        {
            var list = Session.Standings();
            const float w = 300f, rowH = 30f;
            var box = new Rect(14f, UiScale.H * 0.42f, w, 36f + list.Count * rowH);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.55f));
            TextFit.Label(new Rect(box.x, box.y + 4f, box.width, 26f), Loc.T("INFECTED"), _colHeader);
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                var r = new Rect(box.x + 10f, box.y + 34f + i * rowH, box.width - 20f, rowH);
                Dot(new Rect(r.x, r.center.y - 6f, 12f, 12f), p.infected ? InfectedGreen : p.color);
                _rowLabel.normal.textColor = p.isLocal ? Gold : Color.white;
                int old = _rowLabel.fontSize;
                _rowLabel.fontSize = 15;
                NameWithRibbon(new Rect(r.x + 20f, r.y, r.width - 110f, r.height), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                // Each player's live score clock: survivors' count up, zombies' count down (+1:00 a catch).
                string state = p.left ? Loc.T("left") : ScoreClock(Session.InfectedScore(p));
                _rowLabel.alignment = TextAnchor.MiddleRight;
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : p.infected ? InfectedGreen : Color.white;
                TextFit.Label(new Rect(r.xMax - 90f, r.y, 90f, r.height), state, _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                _rowLabel.fontSize = old;
                RaceVoiceIcon(box, r, p);
            }
            _rowLabel.normal.textColor = Color.white;
        }

        /// <summary>Who won, the survivors, and when each zombie was infected; after 5 seconds, Leave and Play again.</summary>
        void DrawInfectedResults()
        {
            var s = Session;
            var list = s.Standings();
            const float w = 900f, rowH = 46f;
            float h = 170f + list.Count * rowH + 110f;
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            Fill(new Rect(panel.x - 3f, panel.y - 3f, panel.width + 6f, panel.height + 6f), new Color(0.45f, 0.95f, 0.35f, 0.8f));
            UiLook.Panel(panel, new Color(0.05f, 0.07f, 0.05f, 0.98f));

            int survivors = s.SurvivorCount;
            TextFit.Label(new Rect(panel.x, panel.y + 18f, panel.width, 36f), s.SurvivorsWon
                ? (survivors == 1 ? Loc.T("LAST MAN STANDING!") : Loc.T("THE SURVIVORS WIN!")) : Loc.T("THE ZOMBIES WIN!"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(panel.x, panel.y + 56f, panel.width, 26f), s.Settings.Describe(), _seedInfo);
            var me = s.LocalPlayer;
            if (me != null)
            {
                _seedInfo.normal.textColor = !me.infected && s.SurvivorsWon ? Gold : InfectedGreen;
                TextFit.Label(new Rect(panel.x, panel.y + 84f, panel.width, 26f), !me.infected
                    ? (s.SurvivorsWon ? (survivors == 1 ? Loc.T("You were the only survivor!") : Loc.T("You survived!")) : Loc.T("You survived to the end."))
                    : me.patientZero ? Loc.T("You started as the zombie.") : Loc.F($"You were infected at {RaceClock(me.infectedAt)}."), _seedInfo);
            }

            float[] cx = { panel.x + 30f, panel.x + 90f, panel.x + 470f };
            float hy = panel.y + 120f;
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(cx[0], hy, 60f, 24f), "#", _colHeader);
            TextFit.Label(new Rect(cx[1], hy, 300f, 24f), Loc.T("PLAYER"), _colHeader);
            TextFit.Label(new Rect(cx[2], hy, 410f, 24f), Loc.T("SCORE"), _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                float ry = hy + 30f + i * rowH;
                if (p.isLocal) Fill(new Rect(panel.x + 16f, ry, panel.width - 32f, rowH - 4f), new Color(1f, 0.82f, 0.25f, 0.1f));
                _rowLabel.normal.textColor = !p.infected && !p.left ? Gold : Color.white;
                TextFit.Label(new Rect(cx[0], ry, 60f, rowH - 4f), (s.PlaceAt(list, i) + 1).ToString(), _rowLabel);
                Dot(new Rect(cx[1], ry + (rowH - 4f) / 2f - 7f, 14f, 14f), p.infected ? InfectedGreen : p.color);
                NameWithTitle(new Rect(cx[1] + 24f, ry, 350f, rowH - 4f), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.normal.textColor = p.left ? new Color(0.6f, 0.6f, 0.66f) : p.infected ? InfectedGreen : Gold;
                // The score clock and how it got there, e.g. "lasted 2:10 · zombie 1:40 · 2 caught = 2:30".
                float score = s.InfectedScore(p);
                string result;
                if (p.left) result = Loc.T("left the round");
                else if (!p.infected) result = Loc.F($"SURVIVED  {ScoreClock(score)}");
                else
                {
                    float at = Mathf.Max(0f, p.infectedAt), zombieFor = Mathf.Max(0f, s.InfectedNow - at);
                    string start = p.patientZero ? Loc.F($"started {ScoreClock(Mathf.Max(MultiplayerSession.InfectedFirstZombieBase, at))}") : Loc.F($"lasted {ScoreClock(at)}");
                    string caught = p.infections > 0 ? "  ·  " + Loc.F($"{p.infections} caught") : "";
                    result = start + "  ·  " + Loc.F($"zombie {ScoreClock(zombieFor)}") + caught + "  =  " + ScoreClock(score);
                }
                TextFit.Label(new Rect(cx[2], ry, 410f, rowH - 4f), result, _rowLabel);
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
