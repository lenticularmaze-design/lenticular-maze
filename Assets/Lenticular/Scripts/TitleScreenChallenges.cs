using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The Challenges page (opened from the CHALLENGES button on the home page):
    /// the Daily challenge (one maze a day for everyone, any settings, played as often as you
    /// like, with a streak), the Monthly challenge (four mazes a month, one opening each week, 3
    /// tries each, best score per maze ranked on Steam), and your progress toward the daily titles.
    /// Challenge mazes keep their seed secret and never go in the personal records.
    /// </summary>
    public partial class TitleScreen
    {
        int _challengeConfirm = -1;   // monthly week waiting for "use a try?" (-1 none)
        string _challengeError = "";

        // ---------------- Monthly placings (when a month you played has ended) ----------------

        float _placingNextCheck;
        int _awardMonth = -1, _awardRank, _awardTotal;   // the result window (-1 = not showing)
        string _awardId = "";

        /// <summary>
        /// On the title screen: for a finished month you played, fetch your final place from its Steam
        /// board and give its placing title (only your highest tier), then show the result.
        /// </summary>
        void CheckMonthlyPlacings()
        {
            if (Demo.On || !IsOpen || _awardMonth >= 0 || Time.unscaledTime < _placingNextCheck) return;
            if (_page != Page.Title && _page != Page.Challenges) return; // (shown on the home or Challenges page)
            _placingNextCheck = Time.unscaledTime + 5f;
            int month = ChallengeProgress.NextPlacingToCheck();
            if (month < 0) return;
            _placingNextCheck = Time.unscaledTime + 20f; // (no answer from Steam: asked again in a bit)
            GlobalBoards.CheckMonthlyPlacing(month, (rank, total) =>
            {
                _awardId = ChallengeProgress.RecordPlacing(month, rank, total);
                if (rank > 0) { _awardMonth = month; _awardRank = rank; _awardTotal = total; }
                _placingNextCheck = Time.unscaledTime + 1f;
            });
        }

        void CloseAwardWindow() { _awardMonth = -1; _awardId = ""; }

        void DrawAwardWindow()
        {
            var win = MpWindow(700f, 360f);
            TextFit.Label(new Rect(win.x, win.y + 22f, win.width, 34f), Loc.F($"{Loc.Upper(ChallengeMazes.MonthName(_awardMonth))} MONTHLY RESULTS"), _label);
            Line(new Rect(win.x + 20f, win.y + 66f, win.width - 40f, 30f), Loc.F($"You finished #{_awardRank:N0} of {_awardTotal:N0}"), Color.white, 22);
            if (_awardId.Length > 0)
            {
                Line(new Rect(win.x + 20f, win.y + 106f, win.width - 40f, 24f), Loc.T("You earned the title"), Grey, 16);
                int old = _label.fontSize;
                _label.fontSize = 34;
                PlayerTitles.Draw(new Rect(win.x, win.y + 134f, win.width, 54f), _awardId, _label);
                _label.fontSize = old;
                Line(new Rect(win.x + 20f, win.y + 196f, win.width - 40f, 24f), Loc.T("Wear it from APPEARANCE, on the Titles tab"), Grey, 15);
            }
            else Line(new Rect(win.x + 20f, win.y + 120f, win.width - 40f, 50f), Loc.T("Finish in the top half to earn a placing title next month"), Grey, 17);
            if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 96f, 220f, 60f), Loc.T("OK"), _bigButton)) CloseAwardWindow();
            TextFit.Label(new Rect(win.x, win.yMax - 32f, win.width, 22f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to close"), _body);
            SwallowOutside(win);
        }

        public void ShowChallenges()
        {
            StopRecording();
            _page = Page.Challenges;
            _openDropdown = -1; _seedWindow = false; _quitWindow = false; _settingsOpen = false;
            _challengeConfirm = -1; _challengeError = "";
            CloseMultiplayerWindows();
            HideRunnerPreviews();
        }

        /// <summary>Something waiting: today's daily not solved yet, or an open monthly maze not tried yet.</summary>
        static bool ChallengeWaiting()
        {
            if (!ChallengeProgress.SolvedToday) return true;
            if (Demo.On) return false; // (the Monthly is the full game's)
            int month = ChallengeMazes.ThisMonth;
            for (int w = 0; w < ChallengeMazes.MonthlyWeeks; w++)
                if (ChallengeMazes.WeekOpen(month, w) && ChallengeProgress.TriesUsed(w) == 0) return true;
            return false;
        }

        /// <summary>The CHALLENGES button, last in the home page's row of buttons (a gold dot when something's waiting).</summary>
        void ChallengesButton(Rect r)
        {
            if (FitButton(r, Loc.T("CHALLENGES"), _bigButton)) ShowChallenges();
            if (ChallengeWaiting())
            {
                if (_dot == null) _dot = MakeDot(64);
                float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 3f);
                var old = GUI.color;
                GUI.color = new Color(1f, 0.82f, 0.25f, (GUI.enabled ? 1f : 0.4f) * pulse);
                GUI.DrawTexture(new Rect(r.xMax - 20f, r.y + 8f, 13f, 13f), _dot);
                GUI.color = old;
            }
        }

        /// <summary>Build a challenge maze (the seed kept secret) and start playing it.</summary>
        void StartChallenge(ChallengeMaze m)
        {
            _challengeConfirm = -1;
            if (MultiplayerSession.Active) { _challengeError = Loc.T("Leave the lobby first."); return; }
            if (m.kind == ChallengeKind.Monthly && (!ChallengeMazes.WeekOpen(m.period, m.week) || ChallengeProgress.TriesLeft(m.week) <= 0)) return;
            world.CurrentMode = m.mode;
            if (!world.GenerateChallenge(m)) { _challengeError = Loc.T("Couldn't build that maze. Please try again."); return; }
            // The try is used as the run starts: leaving the maze doesn't give it back.
            if (m.kind == ChallengeKind.Monthly) ChallengeProgress.UseTry(m);
            else ChallengeProgress.StartDaily(m);
            ChallengeProgress.ClearResult();
            _gameInProgress = true;
            Close();
        }

        // ---------------- Drawing ----------------

        void DrawChallenges(float top)
        {
            const float cardH = 482f, titlesH = 168f, gap = 16f; // (tall enough for the monthly card's RANKINGS button)
            top = Mathf.Max(110f, Mathf.Min(top, UiScale.H - (cardH + titlesH + 56f + 3 * gap + 24f)));
            float panelW = Mathf.Min(1220f, UiScale.W - 40f);
            float x0 = (UiScale.W - panelW) / 2f;
            float cardW = (panelW - gap) / 2f;
            UiLook.Panel(new Rect(x0 - 20f, top - 16f, panelW + 40f, cardH + titlesH + 56f + 2 * gap + 32f), new Color(0f, 0f, 0f, 0.7f));

            bool windowOpen = AnyLeaderboardWindow || _challengeConfirm >= 0 || _helpWindow || _awardMonth >= 0;
            if (windowOpen) GUI.enabled = false;

            DrawDailyCard(new Rect(x0, top, cardW, cardH));
            if (Demo.On)
            {
                DrawFullGameCard(new Rect(x0 + cardW + gap, top, cardW, cardH), Loc.T("MONTHLY CHALLENGE"),
                    Loc.T("Four mazes a month, three tries each, ranked against everyone on Steam. The Monthly challenge is in the full game."));
                DrawFullGameCard(new Rect(x0, top + cardH + gap, panelW, titlesH), Loc.T("DAILY TITLES"), Demo.Released
                    ? Loc.T("Titles for Daily streaks and perfect runs are in the full game.")
                    : Loc.T("Titles for Daily streaks and perfect runs are in the full game. Your streak comes with you."));
            }
            else
            {
                DrawMonthlyCard(new Rect(x0 + cardW + gap, top, cardW, cardH));
                DrawDailyTitles(new Rect(x0, top + cardH + gap, panelW, titlesH));
            }

            float by = top + cardH + titlesH + 2 * gap;
            if (PadNav.Button(new Rect(x0 + panelW / 2f - 110f, by, 220f, 56f), Loc.T("BACK"), _bigButton)) ShowTitle();
            if (_challengeError.Length > 0)
            {
                _seedInfo.normal.textColor = new Color(1f, 0.6f, 0.5f);
                TextFit.Label(new Rect(x0, by - 4f, panelW / 2f - 130f, 60f), _challengeError, _seedInfo);
            }

            GUI.enabled = true;
            if (_challengeConfirm >= 0) DrawChallengeConfirm();
            DrawLeaderboards(); // the monthly rankings
        }

        void DrawCard(Rect r)
        {
            UiLook.Card(r, new Color(0.06f, 0.06f, 0.09f, 0.96f));
        }

        /// <summary>(The text comes in already translated.)</summary>
        void Line(Rect r, string text, Color c, int size = 17, TextAnchor align = TextAnchor.MiddleCenter)
        {
            int oldSize = _seedInfo.fontSize;
            var oldAlign = _seedInfo.alignment;
            bool oldWrap = _seedInfo.wordWrap;
            _seedInfo.fontSize = size;
            _seedInfo.alignment = align;
            _seedInfo.wordWrap = false;
            _seedInfo.normal.textColor = c;
            // One line: a long one shrinks to fit rather than wrapping.
            var content = new GUIContent(text);
            while (_seedInfo.fontSize > 11 && _seedInfo.CalcSize(content).x > r.width) _seedInfo.fontSize--;
            TextFit.Label(r, content, _seedInfo);
            _seedInfo.fontSize = oldSize;
            _seedInfo.alignment = oldAlign;
            _seedInfo.wordWrap = oldWrap;
        }

        void Heading(Rect r, string text)
        {
            int old = _label.fontSize;
            _label.fontSize = 26;
            TextFit.Label(r, text, _label);
            _label.fontSize = old;
        }

        void DrawDailyCard(Rect r)
        {
            DrawCard(r);
            var m = ChallengeMazes.Daily(ChallengeMazes.Today);
            float x = r.x + 20f, w = r.width - 40f, y = r.y + 16f;
            Heading(new Rect(r.x, y, r.width, 34f), Loc.T("DAILY CHALLENGE"));
            y += 38f;
            var now = ChallengeMazes.UtcNow;
            // (The weekday and the date are written out in the game's language: "Monday 23 November".)
            Line(new Rect(x, y, w, 24f), Loc.F($"{ChallengeMazes.Weekday(now)} {ChallengeMazes.DayAndMonth(now)}  ·  new maze in {ChallengeMazes.Until(ChallengeMazes.DayStart(m.period + 1))}"), Grey, 16);
            y += 40f;

            // Today's settings (the maze itself, and its seed, stay a surprise).
            UiLook.Chip(new Rect(x, y, w, 64f), new Color(1f, 1f, 1f, 0.04f), 8f);
            Line(new Rect(x, y + 4f, w, 28f), Loc.F($"{Loc.T(m.size.ToString())}  ·  {Loc.T(m.difficulty.ToString())}  ·  {m.dimensions} dimensions"), Color.white, 19);
            Line(new Rect(x, y + 32f, w, 28f), $"{Loc.T(m.shape.ToString())}  ·  {Loc.T(GameModes.Label(m.mode))}", Color.white, 19);
            y += 80f;

            // Today's result.
            if (ChallengeProgress.SolvedToday)
            {
                Line(new Rect(x, y, w, 28f), ChallengeProgress.TodayPerfect ? Loc.T("SOLVED TODAY  ·  FEWEST SHIFTS!") : Loc.T("SOLVED TODAY"), Gold, 20);
                Line(new Rect(x, y + 28f, w, 26f),
                    Loc.F($"Best score {ChallengeMazes.Clock(ChallengeProgress.TodayBest)}  ·  {ChallengeProgress.TodayShifts} shifts (fewest {ChallengeProgress.TodayMin})"), Color.white, 17);
            }
            else
            {
                Line(new Rect(x, y, w, 28f), Loc.T("Not solved yet today"), Grey, 20);
                Line(new Rect(x, y + 28f, w, 26f), Loc.T("Solve it to keep your streak going"), Grey, 16);
            }
            y += 70f;

            // Streak.
            int streak = ChallengeProgress.Streak;
            Line(new Rect(x, y, w, 30f), streak == 1 ? Loc.F($"Streak  {streak} day") : Loc.F($"Streak  {streak} days"), streak > 0 ? Gold : Color.white, 22);
            Line(new Rect(x, y + 30f, w, 24f), ChallengeProgress.TodayRuns == 1
                ? Loc.F($"Best streak {ChallengeProgress.BestStreak}  ·  {ChallengeProgress.DailiesSolved} solved  ·  {ChallengeProgress.TodayRuns} run today")
                : Loc.F($"Best streak {ChallengeProgress.BestStreak}  ·  {ChallengeProgress.DailiesSolved} solved  ·  {ChallengeProgress.TodayRuns} runs today"), Grey, 16);

            float bh = 64f, by = r.yMax - bh - 18f;
            if (PadNav.Button(new Rect(x + 30f, by, w - 60f, bh), ChallengeProgress.SolvedToday ? Loc.T("PLAY AGAIN") : Loc.T("PLAY"), _heroButton)) StartChallenge(m);
            Line(new Rect(x, by - 26f, w, 22f), Loc.T("Play as often as you like  ·  seed kept secret"), Grey, 14);
        }

        void DrawMonthlyCard(Rect r)
        {
            DrawCard(r);
            int month = ChallengeMazes.ThisMonth;
            float x = r.x + 20f, w = r.width - 40f, y = r.y + 16f;
            Heading(new Rect(r.x, y, r.width, 34f), Loc.T("MONTHLY CHALLENGE"));
            y += 38f;
            Line(new Rect(x, y, w, 24f), Loc.F($"{ChallengeMazes.MonthName(month)}  ·  ends in {ChallengeMazes.Until(ChallengeMazes.MonthStart(month + 1))}"), Grey, 16);
            y += 28f;

            // The month's title, drawn with its effect.
            string titleId = PlayerTitles.MonthlyId(ChallengeMazes.CalendarMonth(month));
            string earn = Loc.T("Solve all 4 to earn  "); // (measured and drawn translated; the title follows it)
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 17;
            float earnW = _seedInfo.CalcSize(new GUIContent(earn)).x;
            _label.fontSize = 22;
            float titleW = _label.CalcSize(new GUIContent(PlayerTitles.Text(titleId))).x;
            _seedInfo.fontSize = oldSize;
            float ex = r.center.x - (earnW + titleW) / 2f;
            Line(new Rect(ex, y, earnW, 30f), earn, Color.white, 17, TextAnchor.MiddleLeft);
            var oldAlign = _label.alignment;
            _label.alignment = TextAnchor.MiddleLeft;
            PlayerTitles.Draw(new Rect(ex + earnW, y, titleW + 10f, 30f), titleId, _label);
            _label.alignment = oldAlign;
            _label.fontSize = 20;
            if (PlayerTitles.Earned(titleId)) Line(new Rect(x, y + 26f, w, 20f), Loc.T("(earned)"), Gold, 13);
            y += 50f;

            // One row per week.
            const float rowH = 62f;
            for (int wk = 0; wk < ChallengeMazes.MonthlyWeeks; wk++)
            {
                var row = new Rect(x, y + wk * (rowH + 6f), w, rowH);
                DrawWeekRow(row, month, wk);
            }
            y += ChallengeMazes.MonthlyWeeks * (rowH + 6f) + 6f;

            // Total, and the rankings.
            int solved = ChallengeProgress.MonthSolvedCount;
            Line(new Rect(x, y, w - 230f, 28f), solved > 0 ? Loc.F($"Total {ChallengeMazes.Clock(ChallengeProgress.MonthTotal)}  ·  {solved} of 4 solved") : Loc.T("No mazes solved yet this month"),
                solved > 0 ? Gold : Grey, 18, TextAnchor.MiddleLeft);
            Line(new Rect(x, y + 26f, w - 230f, 22f), Loc.T("Score = time + a penalty for each shift over the fewest"), Grey, 13, TextAnchor.MiddleLeft);
            if (PadNav.Button(new Rect(r.xMax - 20f - 210f, y, 210f, 52f), Loc.T("RANKINGS"), _midButton))
            {
                _lbKind = BoardKind.Monthly;
                _lbPage = LbPage.Board;
                _lbOpenDropdown = -1;
                _lbSearchOpen = false;
                ShowTop25();
            }
        }

        void DrawWeekRow(Rect row, int month, int wk)
        {
            var m = ChallengeMazes.Monthly(month, wk);
            bool open = ChallengeMazes.WeekOpen(month, wk);
            UiLook.Chip(row, new Color(1f, 1f, 1f, open ? 0.05f : 0.02f), 8f);
            Line(new Rect(row.x + 10f, row.y, 90f, row.height), Loc.F($"WEEK {wk + 1}"), open ? Color.white : Grey, 18, TextAnchor.MiddleLeft);

            float sx = row.x + 96f, sw = row.width - 96f - 248f;
            Line(new Rect(sx, row.y + 6f, sw, 24f), Loc.F($"{Loc.T(m.size.ToString())}  ·  {Loc.T(m.difficulty.ToString())}  ·  {m.dimensions} dims"), open ? Color.white : Grey, 15, TextAnchor.MiddleLeft);
            Line(new Rect(sx, row.y + 30f, sw, 24f), $"{Loc.T(m.shape.ToString())}  ·  {Loc.T(GameModes.Label(m.mode))}", open ? Color.white : Grey, 15, TextAnchor.MiddleLeft);

            float bx = row.xMax - 118f;
            var button = new Rect(bx, row.y + 9f, 108f, row.height - 18f);
            if (!open)
            {
                Line(new Rect(row.xMax - 250f, row.y, 240f, row.height), Loc.F($"Opens {ChallengeMazes.ShortDate(ChallengeMazes.WeekOpens(month, wk))}"), Grey, 16, TextAnchor.MiddleRight);
                return;
            }

            // Tries left (filled dots), and the best score.
            int used = ChallengeProgress.TriesUsed(wk);
            if (_dot == null) _dot = MakeDot(64);
            float dx = row.xMax - 240f;
            var old = GUI.color;
            for (int t = 0; t < ChallengeMazes.MonthlyTries; t++)
            {
                GUI.color = t < ChallengeMazes.MonthlyTries - used ? Gold : new Color(1f, 1f, 1f, 0.18f);
                GUI.DrawTexture(new Rect(dx + t * 20f, row.y + 12f, 13f, 13f), _dot);
            }
            GUI.color = old;
            float best = ChallengeProgress.BestScore(wk);
            Line(new Rect(dx - 10f, row.y + 30f, 125f, 26f), best >= 0f ? ChallengeMazes.Clock(best) : Loc.T("no score"), best >= 0f ? Gold : Grey, 16, TextAnchor.MiddleLeft);

            if (ChallengeProgress.TriesLeft(wk) > 0)
            {
                if (PadNav.Button(button, Loc.T("PLAY"), _midButton)) { _challengeConfirm = wk; _challengeError = ""; }
            }
            else Line(button, Loc.T("DONE##this week's tries are used up"), Grey, 16); // (not the keyboard's DONE key: its own row in the table)
        }

        /// <summary>"Use a try?" before a monthly run.</summary>
        void DrawChallengeConfirm()
        {
            int wk = _challengeConfirm;
            var m = ChallengeMazes.Monthly(ChallengeMazes.ThisMonth, wk);
            int tryNo = ChallengeProgress.TriesUsed(wk) + 1;
            var win = MpWindow(680f, 330f);
            TextFit.Label(new Rect(win.x, win.y + 22f, win.width, 34f), Loc.F($"START WEEK {wk + 1}?"), _label);
            Line(new Rect(win.x + 20f, win.y + 64f, win.width - 40f, 26f), m.Describe(), Color.white, 16); // (Describe: already translated)
            Line(new Rect(win.x + 20f, win.y + 100f, win.width - 40f, 26f), Loc.F($"This uses try {tryNo} of {ChallengeMazes.MonthlyTries}. Your best score counts."), Gold, 18);
            Line(new Rect(win.x + 20f, win.y + 128f, win.width - 40f, 26f), Loc.T("The clock can't be paused, and leaving the maze ends the run."), Grey, 16);
            float bw = 220f, by = win.y + 180f;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 64f), Loc.T("START"), _bigButton)) StartChallenge(m);
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 64f), Loc.T("BACK"), _bigButton)) _challengeConfirm = -1;
            TextFit.Label(new Rect(win.x, win.yMax - 40f, win.width, 24f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to go back"), _body);
            SwallowOutside(win);
        }

        /// <summary>Progress toward the daily challenge titles: two rows of five.</summary>
        void DrawDailyTitles(Rect r)
        {
            DrawCard(r);
            Line(new Rect(r.x, r.y + 6f, r.width, 26f), Loc.T("DAILY TITLES"), Color.white, 18);
            var ids = PlayerTitles.DailyIds;
            const int cols = 5;
            float cw = (r.width - 40f) / cols, ch = 62f;
            int oldSize = _label.fontSize;
            for (int i = 0; i < ids.Length; i++)
            {
                if (!PlayerTitles.TryGet(ids[i], out var t)) continue;
                var cell = new Rect(r.x + 20f + (i % cols) * cw, r.y + 34f + (i / cols) * (ch + 4f), cw - 10f, ch);
                UiLook.Chip(cell, new Color(1f, 1f, 1f, 0.04f), 8f);
                _label.fontSize = 18;
                PlayerTitles.Draw(new Rect(cell.x, cell.y + 2f, cell.width, 26f), t.id, _label);
                int have = Mathf.Min(PlayerTitles.Progress(t.id), t.goal);
                bool earned = have >= t.goal;
                // A thin bar and the count.
                var bar = new Rect(cell.x + 12f, cell.y + 32f, cell.width - 24f, 6f);
                UiLook.Chip(bar, new Color(1f, 1f, 1f, 0.12f), 4f);
                UiLook.Chip(new Rect(bar.x, bar.y, bar.width * have / Mathf.Max(1, t.goal), bar.height), earned ? Gold : SteamBlue, 4f);
                string count = earned ? Loc.T("EARNED")
                    : t.id == "precise" || t.id == "flawless" || t.id == "immaculate" ? Loc.F($"{have} / {t.goal} fewest-shift days")
                    : t.id == "onaroll" || t.id == "weekwarrior" || t.id == "ironwill" || t.id == "unstoppable" ? Loc.F($"{have} / {t.goal} days in a row")
                    : Loc.F($"{have} / {t.goal} dailies");
                Line(new Rect(cell.x, cell.y + 40f, cell.width, 20f), count, earned ? Gold : Grey, 13);
            }
            _label.fontSize = oldSize;
        }
    }
}
