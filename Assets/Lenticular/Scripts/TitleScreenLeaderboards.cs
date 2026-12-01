using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The home screen's leaderboards: pick ELO or Ranked Podiums (global, on Steam), then see the
    /// top 25; or Personal Records (your own fastest runs, see TitleScreenRecords). MY STATS
    /// jumps to your own line with 12 players above and below; SEARCH opens a small window to find
    /// a player by Steam name (one match jumps to them; several are listed to pick from).
    /// </summary>
    public partial class TitleScreen
    {
        enum LbPage { None, Choose, Board, Records, Accolades, Demo }
        enum LbView { Top, Me, Search, Player }

        LbPage _lbPage;
        BoardKind _lbKind;
        MazeDifficulty _lbEloDifficulty = MazeDifficulty.Normal; // which difficulty's ELO board is shown
        int _lbOpenDropdown = -1;
        LbView _lbView;
        string _lbViewName = "";   // the player searched for / jumped to
        bool _lbSearchOpen;
        string _lbSearchText = "";
        bool _lbFocusSearch;
        const string LbSearchField = "LeaderboardSearchField";

        bool AnyLeaderboardWindow => _lbPage != LbPage.None;
        public bool LeaderboardsOpen => _lbPage != LbPage.None;

        public void OpenLeaderboards()
        {
            _openDropdown = -1;
            _lbPage = LbPage.Choose;
            _lbSearchOpen = false;
            _recordsFromRecent = false;
        }

        void CloseLeaderboards()
        {
            _lbPage = LbPage.None;
            _lbSearchOpen = false;
        }

        /// <summary>Open a board on its top 25.</summary>
        public void ShowBoard(BoardKind kind)
        {
            _lbKind = kind;
            if (GlobalBoards.IsElo(kind)) _lbEloDifficulty = GlobalBoards.EloDifficulty(kind);
            _lbPage = LbPage.Board;
            _lbOpenDropdown = -1;
            ShowTop25();
        }

        /// <summary>ELO board: switch to another difficulty's ratings (keeping "your standing" if that's the view).</summary>
        public void ShowEloDifficulty(MazeDifficulty d)
        {
            _lbEloDifficulty = d;
            _lbKind = GlobalBoards.EloBoard(d);
            if (_lbView == LbView.Me) ShowMyStats();
            else ShowTop25();
        }

        public void ShowTop25() { _lbView = LbView.Top; GlobalBoards.ShowTop(_lbKind); }

        /// <summary>Your line, with the 12 players above and below you.</summary>
        public void ShowMyStats() { _lbView = LbView.Me; GlobalBoards.ShowAroundMe(_lbKind); }

        public void OpenLeaderboardSearch()
        {
            _lbSearchOpen = true;
            _lbFocusSearch = true;
        }

        public void SubmitLeaderboardSearch()
        {
            string text = _lbSearchText.Trim();
            if (text.Length == 0) return;
            _lbSearchOpen = false;
            _lbView = LbView.Search;
            _lbViewName = text;
            GlobalBoards.Search(_lbKind, text);
        }

        /// <summary>Esc in the leaderboards. True if it was used.</summary>
        bool LeaderboardBack()
        {
            if (_lbPage == LbPage.None) return false;
            if (_lbPage == LbPage.Accolades) { AccoladesBack(); return true; } // (the accolades window: its pop-up, then back)
            if (_lbSearchOpen) _lbSearchOpen = false;            // abort the search window,
            else if (_lbOpenDropdown >= 0) _lbOpenDropdown = -1;  // close the difficulty list,
            else if (_recOpenDropdown >= 0) _recOpenDropdown = -1; // close a records filter list,
            else if (_lbPage == LbPage.Board && GlobalBoards.IsMonthly(_lbKind)) CloseLeaderboards(); // (monthly: back to the Challenges page)
            else if (_lbPage == LbPage.Records && RecordsBackToRecent()) { }  // (opened from recent opponents: back there)
            else if (_lbPage == LbPage.Board || _lbPage == LbPage.Records) _lbPage = LbPage.Choose; // back to the choices,
            else CloseLeaderboards();                            // then close
            return true;
        }

        void LeaderboardEnter()
        {
            if (_lbPage == LbPage.Accolades) SearchAccolades();
            else if (_lbSearchOpen) SubmitLeaderboardSearch();
            else if (_lbPage == LbPage.Records) SubmitRecordSearch(); // (the Steam ID box)
        }

        // ---------------- Drawing ----------------

        void DrawLeaderboards()
        {
            if (_lbPage == LbPage.Choose) DrawBoardChooser();
            else if (_lbPage == LbPage.Records) DrawPersonalRecords();
            else if (_lbPage == LbPage.Accolades) DrawAccolades();
            else if (_lbPage == LbPage.Demo) DrawDemoMazes();
            else if (_lbPage == LbPage.Board)
            {
                if (_lbSearchOpen) GUI.enabled = false; // the board ignores clicks while the search window is up
                DrawBoard();
                GUI.enabled = true;
                if (_lbSearchOpen) DrawSearchWindow();
            }
        }

        void DrawBoardChooser()
        {
            var win = MpWindow(640f, 690f);
            TextFit.Label(new Rect(win.x, win.y + 20f, win.width, 32f), Loc.T("LEADERBOARDS"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 56f, win.width - 40f, 26f), Loc.T("Global rankings on Steam, and your own records"), _seedInfo);

            float bw = win.width - 120f, bx = win.x + 60f;
            var elo = new Rect(bx, win.y + 100f, bw, 96f);
            var ranked = new Rect(bx, win.y + 210f, bw, 96f);
            var records = new Rect(bx, win.y + 320f, bw, 96f);
            var accolades = new Rect(bx, win.y + 430f, bw, 96f);
            if (PadNav.Button(elo, GUIContent.none, _bigButton)) ShowBoard(GlobalBoards.EloBoard(_lbEloDifficulty));
            if (PadNav.Button(ranked, GUIContent.none, _bigButton)) ShowBoard(BoardKind.RankedPodiums);
            if (PadNav.Button(records, GUIContent.none, _bigButton)) OpenPersonalRecords();
            if (PadNav.Button(accolades, GUIContent.none, _bigButton)) OpenAccolades();
            // Each button: an icon, a name and a one-line description.
            RankEmblems.Draw(new Rect(elo.x + 16f, elo.y + 12f, 72f, 72f), RankedRating.RankCount - 1);
            DrawPodiumIcon(new Rect(ranked.x + 16f, ranked.y + 12f, 72f, 72f));
            DrawStopwatchIcon(new Rect(records.x + 16f, records.y + 12f, 72f, 72f));
            DrawRibbonIcon(new Rect(accolades.x + 16f, accolades.y + 12f, 72f, 72f));
            DrawChoiceText(elo, Loc.T("ELO RATING"), Loc.T("Ranked rating per difficulty, highest first"));
            DrawChoiceText(ranked, Loc.T("RANKED PODIUMS"), Loc.T("Ranked races and Party Nights  ·  3 / 2 / 1 points  ·  matches played"));
            DrawChoiceText(records, Loc.T("PERSONAL RECORDS"), Loc.T("Your fastest verified runs, by any settings"));
            DrawChoiceText(accolades, Loc.T("ACCOLADES"), Loc.T("Your ribbons, or a player's by Steam ID"));

            if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 112f, 220f, 56f), Loc.T("BACK"), _bigButton)) CloseLeaderboards();
            TextFit.Label(new Rect(win.x, win.yMax - 40f, win.width, 22f), Loc.T("Esc to go back"), _body);
            SwallowOutside(win);
        }

        /// <summary>(The title and blurb come in already translated.)</summary>
        void DrawChoiceText(Rect r, string title, string blurb)
        {
            int old = _label.fontSize;
            _label.alignment = TextAnchor.MiddleLeft;
            _label.fontSize = 26;
            TextFit.Label(new Rect(r.x + 108f, r.y + 14f, r.width - 120f, 36f), title, _label);
            _label.fontSize = old;
            _label.alignment = TextAnchor.MiddleCenter;
            _seedInfo.alignment = TextAnchor.MiddleLeft;
            _seedInfo.normal.textColor = Grey;
            // (One line: a long one shrinks to fit.)
            int oldInfo = _seedInfo.fontSize;
            var blurbText = new GUIContent(blurb);
            while (_seedInfo.fontSize > 12 && _seedInfo.CalcSize(blurbText).x > r.width - 120f) _seedInfo.fontSize--;
            TextFit.Label(new Rect(r.x + 108f, r.y + 52f, r.width - 120f, 28f), blurbText, _seedInfo);
            _seedInfo.fontSize = oldInfo;
            _seedInfo.alignment = TextAnchor.MiddleCenter;
        }

        static readonly Color PodiumGold = new Color(1f, 0.82f, 0.25f), PodiumSilver = new Color(0.82f, 0.85f, 0.92f), PodiumBronze = new Color(0.86f, 0.55f, 0.3f);

        /// <summary>A little three-step podium (2nd, 1st, 3rd) in gold, silver and bronze.</summary>
        void DrawPodiumIcon(Rect r)
        {
            float w = r.width / 3f;
            Fill(new Rect(r.x, r.yMax - r.height * 0.55f, w - 3f, r.height * 0.55f), PodiumSilver);
            Fill(new Rect(r.x + w, r.yMax - r.height * 0.8f, w - 3f, r.height * 0.8f), PodiumGold);
            Fill(new Rect(r.x + 2f * w, r.yMax - r.height * 0.35f, w - 3f, r.height * 0.35f), PodiumBronze);
        }

        /// <summary>A little gold stopwatch: a ring with a crown button and a hand.</summary>
        void DrawStopwatchIcon(Rect r)
        {
            if (_dot == null) _dot = MakeDot(64);
            float s = r.width * 0.78f;
            var face = new Rect(r.center.x - s / 2f, r.yMax - s - 2f, s, s);
            Fill(new Rect(r.center.x - 6f, face.y - 10f, 12f, 10f), PodiumGold);          // crown button
            var old = GUI.color;
            GUI.color = PodiumGold; GUI.DrawTexture(face, _dot);                            // ring
            GUI.color = new Color(0.06f, 0.06f, 0.09f); GUI.DrawTexture(new Rect(face.x + 6f, face.y + 6f, s - 12f, s - 12f), _dot);
            GUI.color = old;
            Fill(new Rect(face.center.x - 2f, face.y + 12f, 4f, s / 2f - 12f), Color.white);  // hand
            Fill(new Rect(face.center.x - 4f, face.center.y - 4f, 8f, 8f), PodiumGold);      // pin
        }

        void DrawBoard()
        {
            bool elo = GlobalBoards.IsElo(_lbKind), monthly = GlobalBoards.IsMonthly(_lbKind);
            float rowH = Mathf.Clamp((UiScale.H - 420f) / GlobalBoards.PageSize, 24f, 36f);
            float w = 1120f, h = 138f + GlobalBoards.PageSize * rowH + 140f; // rows, a line for notes, the buttons
            var win = MpWindow(w, h);

            // ELO: a drop-down picks which difficulty's ratings to show (each is tracked separately).
            DropMenu diffMenu = null;
            var diffHeader = new Rect(win.xMax - 250f, win.y + 44f, 226f, 44f);
            if (elo)
            {
                var diffs = (MazeDifficulty[])System.Enum.GetValues(typeof(MazeDifficulty));
                var names = new string[diffs.Length];
                for (int i = 0; i < diffs.Length; i++) names[i] = Loc.T(diffs[i].ToString());
                diffMenu = new DropMenu { title = Loc.T("DIFFICULTY"), headerText = Loc.T(_lbEloDifficulty.ToString()), options = names,
                    selected = (int)_lbEloDifficulty, select = k => ShowEloDifficulty(diffs[k]) };
                // Clicks go to the open list first, so it takes the click before the rows under it.
                var e0 = Event.current;
                if (GUI.enabled && e0.type == EventType.MouseDown && e0.button == 0 &&
                    DropdownClick(e0.mousePosition, new[] { diffMenu }, new[] { diffHeader }, ref _lbOpenDropdown)) e0.Use();
            }

            string view = _lbView == LbView.Top ? Loc.T("TOP 25") : _lbView == LbView.Me ? Loc.T("YOUR STANDING")
                : _lbView == LbView.Search ? Loc.F($"SEARCH: \"{_lbViewName}\"") : Loc.T("PLAYER");
            string boardTitle = elo ? Loc.F($"ELO RATING ({Loc.Upper(Loc.T(_lbEloDifficulty.ToString()))})")
                : monthly ? Loc.F($"MONTHLY CHALLENGE ({Loc.Upper(ChallengeMazes.MonthName(ChallengeMazes.ThisMonth))})") : Loc.T("RANKED PODIUMS");
            TextFit.Label(new Rect(win.x, win.y + 16f, win.width, 32f), $"{boardTitle}  ·  {view}", _label);

            // Your own stat line, always shown under the title.
            _seedInfo.normal.textColor = Gold;
            string mine;
            if (elo)
            {
                var d = _lbEloDifficulty;
                float r = RankedRating.Rating(d);
                mine = RankedRating.Games(d) > 0
                    ? Loc.F($"You: {Loc.T(RankedRating.NameOf(r))}   {Mathf.RoundToInt(r)}   ·   {RankedRating.Games(d)} ranked races   ·   best {Mathf.RoundToInt(RankedRating.Peak(d))}")
                    : Loc.F($"You: no ranked {Loc.T(d.ToString())} races yet");
            }
            else if (monthly)
            {
                int n = ChallengeProgress.MonthSolvedCount;
                mine = n > 0 ? Loc.F($"You: {n} of {ChallengeMazes.MonthlyWeeks} mazes solved   ·   total score {ChallengeMazes.Clock(ChallengeProgress.MonthTotal)}   ·   {ChallengeProgress.MonthTriesUsed} tries used")
                    : Loc.T("You: no monthly mazes solved yet");
            }
            else
            {
                var (f, s, t) = RankedRating.Podiums();
                int played = RankedRating.RankedMatches;
                mine = played == 1
                    ? Loc.F($"You: {played:N0} ranked match   ·   {f} × 1st   ·   {s} × 2nd   ·   {t} × 3rd   =   {RankedRating.PodiumPoints(f, s, t)} points")
                    : Loc.F($"You: {played:N0} ranked matches   ·   {f} × 1st   ·   {s} × 2nd   ·   {t} × 3rd   =   {RankedRating.PodiumPoints(f, s, t)} points");
            }
            TextFit.Label(new Rect(win.x + 20f, win.y + 50f, win.width - 40f, 26f), mine, _seedInfo);
            _seedInfo.normal.textColor = Grey;
            if (GlobalBoards.TotalEntries >= 0)
                TextFit.Label(new Rect(win.x + 20f, win.y + 74f, win.width - 40f, 28f), Loc.F($"{GlobalBoards.TotalEntries:N0} players on this board"), _seedInfo);

            // Columns.
            float x0 = win.x + 30f, hy = win.y + 108f;
            float[] cx = elo ? new[] { x0, x0 + 90f, x0 + 640f, x0 + 800f, x0 + 930f }
                : monthly ? new[] { x0, x0 + 90f, x0 + 640f, x0 + 820f }
                : new[] { x0, x0 + 90f, x0 + 470f, x0 + 600f, x0 + 705f, x0 + 810f, x0 + 910f };
            string[] heads = elo ? new[] { "#", Loc.T("PLAYER"), Loc.T("RATING"), Loc.T("RACES"), Loc.T("BEST") }
                : monthly ? new[] { "#", Loc.T("PLAYER"), Loc.T("MAZES"), Loc.T("TOTAL SCORE") }
                : new[] { "#", Loc.T("PLAYER"), Loc.T("MATCHES"), Loc.T("1ST"), Loc.T("2ND"), Loc.T("3RD"), Loc.T("POINTS") };
            _colHeader.alignment = TextAnchor.MiddleLeft;
            for (int i = 0; i < heads.Length; i++) TextFit.Label(new Rect(cx[i], hy, 200f, 24f), heads[i], _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;

            float ry0 = hy + 30f;
            var rows = GlobalBoards.Rows;
            var ev = Event.current;
            bool pickList = _lbView == LbView.Search && GlobalBoards.HighlightRank == 0 && rows.Count > 1;
            int oldSize = _rowLabel.fontSize;
            _rowLabel.fontSize = rowH < 30f ? 15 : 17;
            for (int i = 0; i < rows.Count && i < GlobalBoards.PageSize; i++)
            {
                var row = rows[i];
                var rr = new Rect(win.x + 16f, ry0 + i * rowH, win.width - 32f, rowH - 3f);
                bool highlight = row.rank == GlobalBoards.HighlightRank && row.rank > 0;
                Fill(rr, row.isMe ? new Color(1f, 0.82f, 0.25f, 0.16f) : highlight ? new Color(0.55f, 0.85f, 1f, 0.16f)
                    : new Color(1f, 1f, 1f, i % 2 == 0 ? 0.035f : 0f));
                if (pickList) PadNav.Target(rr);
                if (pickList && GUI.enabled && rr.Contains(ev.mousePosition))
                {
                    Fill(rr, new Color(1f, 1f, 1f, 0.08f));
                    if (ev.type == EventType.MouseDown && ev.button == 0)
                    {
                        // A search result picked: show that player with 12 either side.
                        _lbView = LbView.Player;
                        _lbViewName = row.name;
                        GlobalBoards.ShowAround(_lbKind, row.rank, row.id);
                        ev.Use();
                    }
                }

                _rowLabel.normal.textColor = row.rank == 1 ? PodiumGold : row.rank == 2 ? PodiumSilver : row.rank == 3 ? PodiumBronze : Color.white;
                TextFit.Label(new Rect(cx[0], rr.y, 80f, rr.height), row.rank.ToString("N0"), _rowLabel);
                float nameX = cx[1];
                if (elo)
                {
                    RankEmblems.DrawForRating(new Rect(nameX, rr.y + 1f, rr.height - 2f, rr.height - 2f), row.score);
                    nameX += rr.height + 6f;
                }
                _rowLabel.normal.textColor = row.isMe ? Gold : Color.white;
                TextFit.Label(new Rect(nameX, rr.y, cx[2] - nameX - 10f, rr.height), row.isMe ? Loc.F($"{row.name} (you)") : Loc.Keep(row.name), _rowLabel);
                _rowLabel.normal.textColor = Color.white;
                if (elo)
                {
                    _rowLabel.normal.textColor = RankEmblems.TextColour(RankedRating.RankAt(RankedRating.RankIndex(row.score)).tier);
                    TextFit.Label(new Rect(cx[2], rr.y, 150f, rr.height), row.score.ToString(), _rowLabel);
                    _rowLabel.normal.textColor = new Color(0.8f, 0.8f, 0.86f);
                    TextFit.Label(new Rect(cx[3], rr.y, 120f, rr.height), row.a.ToString("N0"), _rowLabel);
                    TextFit.Label(new Rect(cx[4], rr.y, 120f, rr.height), row.b.ToString(), _rowLabel);
                }
                else if (monthly)
                {
                    _rowLabel.normal.textColor = new Color(0.8f, 0.8f, 0.86f);
                    TextFit.Label(new Rect(cx[2], rr.y, 160f, rr.height), $"{row.a} / {ChallengeMazes.MonthlyWeeks}", _rowLabel);
                    _rowLabel.normal.textColor = Color.white;
                    TextFit.Label(new Rect(cx[3], rr.y, 200f, rr.height), ChallengeMazes.Clock(GlobalBoards.MonthlyTotalSeconds(row.b, row.c)), _rowLabel);
                }
                else
                {
                    _rowLabel.normal.textColor = new Color(0.8f, 0.8f, 0.86f); TextFit.Label(new Rect(cx[2], rr.y, 120f, rr.height), row.matches.ToString("N0"), _rowLabel);
                    _rowLabel.normal.textColor = PodiumGold; TextFit.Label(new Rect(cx[3], rr.y, 100f, rr.height), row.a.ToString("N0"), _rowLabel);
                    _rowLabel.normal.textColor = PodiumSilver; TextFit.Label(new Rect(cx[4], rr.y, 100f, rr.height), row.b.ToString("N0"), _rowLabel);
                    _rowLabel.normal.textColor = PodiumBronze; TextFit.Label(new Rect(cx[5], rr.y, 100f, rr.height), row.c.ToString("N0"), _rowLabel);
                    _rowLabel.normal.textColor = Color.white; TextFit.Label(new Rect(cx[6], rr.y, 140f, rr.height), row.score.ToString("N0"), _rowLabel);
                }
            }
            _rowLabel.fontSize = oldSize;
            _rowLabel.normal.textColor = Color.white;

            // Loading / errors / empty.
            // (GlobalBoards.Error comes already translated.)
            string note = GlobalBoards.Busy ? Loc.T("Loading…")
                : GlobalBoards.Error.Length > 0 ? GlobalBoards.Error
                : rows.Count == 0 ? Loc.T("No one on this board yet.")
                : pickList ? Loc.T("Several players match: click one to see their spot.")
                : GlobalBoards.HiddenCount == 1 ? Loc.F($"{GlobalBoards.HiddenCount} unverified entry hidden here (the rank numbers still count them).")
                : GlobalBoards.HiddenCount > 0 ? Loc.F($"{GlobalBoards.HiddenCount} unverified entries hidden here (the rank numbers still count them).")
                : "";
            if (note.Length > 0)
            {
                _seedInfo.normal.textColor = GlobalBoards.Error.Length > 0 && !GlobalBoards.Busy ? new Color(1f, 0.6f, 0.5f) : SteamBlue;
                float ny = rows.Count == 0 ? ry0 + 4f * rowH : ry0 + Mathf.Min(rows.Count, GlobalBoards.PageSize) * rowH + 4f;
                TextFit.Label(new Rect(win.x + 20f, ny, win.width - 40f, 30f), note, _seedInfo);
            }

            // Buttons: Top 25, My stats, Search, Back.
            float bw = 220f, gap = 16f, by = win.yMax - 84f;
            float bx = win.center.x - (4 * bw + 3 * gap) / 2f;
            if (PadNav.Button(new Rect(bx, by, bw, 60f), Loc.T("TOP 25"), _midButton)) ShowTop25();
            if (PadNav.Button(new Rect(bx + (bw + gap), by, bw, 60f), Loc.T("MY STATS"), _midButton)) ShowMyStats();
            if (PadNav.Button(new Rect(bx + 2 * (bw + gap), by, bw, 60f), Loc.T("SEARCH…"), _midButton)) OpenLeaderboardSearch();
            if (PadNav.Button(new Rect(bx + 3 * (bw + gap), by, bw, 60f), Loc.T("BACK"), _bigButton))
            {
                if (monthly) CloseLeaderboards(); // (back to the Challenges page)
                else { _lbPage = LbPage.Choose; _lbOpenDropdown = -1; }
            }

            // The difficulty drop-down (ELO), drawn last so its open list sits on top of the rows.
            if (diffMenu != null)
            {
                // The label sits over the drop-down (beside it, it ran into the line of stats).
                TextFit.Label(new Rect(diffHeader.x, diffHeader.y - 24f, diffHeader.width, 22f), Loc.T("DIFFICULTY"), _colHeader);
                DrawDropHeader(diffHeader, diffMenu, open: _lbOpenDropdown == 0);
                if (_lbOpenDropdown == 0) DrawDropList(diffHeader, diffMenu);
            }
            SwallowOutside(win);
        }

        /// <summary>The small search window: a Steam name box, SEARCH and ABORT.</summary>
        void DrawSearchWindow()
        {
            var win = MpWindow(620f, 300f);
            TextFit.Label(new Rect(win.x, win.y + 20f, win.width, 32f), Loc.T("SEARCH PLAYERS"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 54f, win.width - 40f, 26f), Loc.T("Type a Steam name (or part of one)"), _seedInfo);

            var field = new Rect(win.x + 40f, win.y + 94f, win.width - 80f, 60f);
            _lbSearchText = OnScreenKeyboard.TextBox(field, _lbSearchText, 32, _seedField, LbSearchField, Loc.T("STEAM NAME"));
            if (_lbFocusSearch && Event.current.type == EventType.Repaint) { GUI.FocusControl(LbSearchField); _lbFocusSearch = false; }

            float bw = 200f, by = win.y + 180f;
            GUI.enabled = _lbSearchText.Trim().Length > 0;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 60f), Loc.T("SEARCH"), _bigButton)) SubmitLeaderboardSearch();
            GUI.enabled = true;
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 60f), Loc.T("ABORT"), _bigButton)) _lbSearchOpen = false;
            TextFit.Label(new Rect(win.x, win.yMax - 32f, win.width, 22f), Loc.T("Enter to search  ·  Esc to abort"), _body);
            SwallowOutside(win);
        }
    }
}
