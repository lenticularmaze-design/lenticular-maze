using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The demo's own screens (see Demo): the DEMO MAZES window (its six fixed mazes, with your best on each,
    /// PLAY, TRAIN and watching the run), the full game's button, and the locks on what the demo hasn't got.
    /// Nothing here shows in the full game.
    /// </summary>
    public partial class TitleScreen
    {
        GUIStyle _demoNote, _demoLock;
        string _demoError = "";

        void InitDemoStyles()
        {
            if (_demoNote != null) return;
            _demoNote = new GUIStyle(_body) { fontSize = 18, alignment = TextAnchor.MiddleCenter };
            _demoLock = new GUIStyle(_body) { fontSize = 14, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleRight };
        }

        /// <summary>The setup on the home screen, with anything the demo hasn't got put back to what it has.</summary>
        void LimitToDemo()
        {
            if (!Demo.On) return;
            if (!Demo.Has(_shape)) _shape = MazeShape.Square;
            if (!Demo.Has(_mode)) _mode = GameMode.Normal;
            if (!Demo.Has(_soloArcade)) _soloArcade = ArcadeMode.None;
        }

        // ---------------- Demo mazes ----------------

        public void OpenDemoMazes()
        {
            _openDropdown = -1;
            _lbPage = LbPage.Demo;
            _ownRuns.Clear(); _watchNote = "";
            _demoError = "";
        }

        /// <summary>Play one of the demo's fixed mazes (training = as speedrun training: ghost, splits, no record).</summary>
        public void PlayDemoMaze(Demo.Maze m, bool training)
        {
            if (MultiplayerSession.Active) { _demoError = Loc.T("Leave the lobby first."); return; }
            world.CurrentMode = GameMode.Normal;
            if (!world.GenerateFromCode(m.Seed)) { _demoError = Loc.T("Couldn't build that maze. Please try again."); return; }
            Speedrun.Arm(world, world.CurrentSeedCode, GameMode.Normal, training);
            _gameInProgress = true;
            Close();
        }

        void DrawDemoMazes()
        {
            InitDemoStyles();
            const float rowH = 78f, rowGap = 8f;
            float w = Mathf.Min(1180f, UiScale.W - 40f);
            var win = MpWindow(w, 212f + Demo.Mazes.Length * (rowH + rowGap));
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 32f), Loc.T("DEMO MAZES"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 52f, win.width - 40f, 26f),
                Loc.T("The same six mazes for everyone  ·  your best run on each is kept  ·  play them as often as you like"), _seedInfo);

            // (PLAY and TRAIN: the same width, as wide as the longer word needs in the language in use.)
            string play = Loc.T("PLAY"), train = Loc.T("TRAIN##practise a maze: a training run");
            float bw = TextFit.Wide(130f, new[] { play, train }, _midButton, 24f, 220f);
            var ev = Event.current;
            string hover = "";
            for (int i = 0; i < Demo.Mazes.Length; i++)
            {
                var m = Demo.Mazes[i];
                var row = new Rect(win.x + 30f, win.y + 92f + i * (rowH + rowGap), win.width - 60f, rowH);
                UiLook.Chip(row, new Color(1f, 1f, 1f, 0.05f), 8f);
                float buttons = row.xMax - 2f * bw - 26f;
                float bestX = buttons - 250f;
                Line(new Rect(row.x + 18f, row.y + 8f, bestX - row.x - 24f, 32f), Loc.T(m.name), Color.white, 22, TextAnchor.MiddleLeft);
                Line(new Rect(row.x + 18f, row.y + 42f, bestX - row.x - 24f, 26f),
                    Loc.F($"{Loc.T(m.size.ToString())}  ·  {Loc.T(m.difficulty.ToString())}  ·  {m.dimensions} dimensions  ·  {Loc.T(m.shape.ToString())}"), Grey, 16, TextAnchor.MiddleLeft);

                var best = RecordBook.Best(m.Seed, GameMode.Normal);
                if (best != null)
                {
                    DrawRunCell(new Rect(bestX, row.y + 18f, 40f, 40f), best, null, ev, ref hover);
                    Line(new Rect(bestX + 46f, row.y + 8f, 190f, 34f), RecordClock(best.ShownScore), Gold, 22, TextAnchor.MiddleLeft);
                    Line(new Rect(bestX + 46f, row.y + 42f, 190f, 26f), Loc.F($"{best.shifts} shifts"), Grey, 16, TextAnchor.MiddleLeft);
                }
                else Line(new Rect(bestX + 46f, row.y, 190f, row.height), Loc.T("not solved yet"), Grey, 16, TextAnchor.MiddleLeft);

                if (PadNav.Button(new Rect(buttons, row.y + 13f, bw, rowH - 26f), play, _midButton)) { PlayDemoMaze(m, false); return; }
                if (PadNav.Button(new Rect(buttons + bw + 12f, row.y + 13f, bw, rowH - 26f), train, _midButton)) { PlayDemoMaze(m, true); return; }
            }

            string note = _demoError.Length > 0 ? _demoError : _watchNote.Length > 0 ? _watchNote : hover;
            float by = win.yMax - 106f;
            if (note.Length > 0) Line(new Rect(win.x + 20f, by - 8f, win.width - 40f, 26f), note, _demoError.Length > 0 || _watchNote.Length > 0 ? new Color(1f, 0.6f, 0.45f) : SteamBlue, 16);
            if (PadNav.Button(new Rect(win.center.x - 110f, by + 24f, 220f, 56f), Loc.T("BACK"), _bigButton)) CloseLeaderboards();
            TextFit.Label(new Rect(win.x, win.yMax - 24f, win.width, 20f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to go back"), _body);
            SwallowOutside(win);
        }

        // ---------------- The home screen ----------------

        /// <summary>Under the home panel: how many new random mazes are left today (or that there are none).</summary>
        void DrawDemoMazesLeft(Rect panel)
        {
            InitDemoStyles();
            if (_soloArcade != ArcadeMode.None) return; // (arcade rounds aren't counted)
            string text = Demo.MazesLine;
            float w = Mathf.Min(panel.width, TextFit.Width(text, _demoNote) + 40f);
            var r = new Rect(panel.center.x - w / 2f, panel.yMax + 10f, w, 36f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.6f));
            _demoNote.normal.textColor = Demo.MazesLeft > 0 ? new Color(0.85f, 0.85f, 0.9f) : Gold;
            TextFit.Label(r, text, _demoNote);
        }

        /// <summary>Bottom right, in a solved maze or a match's results: the full game's button (for the mouse; a controller has it on the home screen).</summary>
        void DrawStoreCorner()
        {
            string text = Demo.StoreLabel;
            float w = TextFit.Wide(220f, text, _bigButton, 40f, 420f);
            var r = new Rect(UiScale.W - w - 24f, UiScale.H - 156f, w, 60f); // (above the frame-rate counter)
            UiLook.Back(r, _bigButton);
            TextFit.Label(r, text, _label);
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && ev.button == 0 && r.Contains(ev.mousePosition)) { ev.Use(); Demo.OpenStore(); }
        }

        /// <summary>A part of a page that's only in the full game: what it is, and the store button.</summary>
        void DrawFullGameCard(Rect r, string heading, string what)
        {
            InitDemoStyles();
            DrawCard(r);
            Heading(new Rect(r.x, r.y + 16f, r.width, 34f), heading);
            bool tall = r.height > 260f;
            var body = new GUIStyle(_demoNote) { wordWrap = true, alignment = TextAnchor.UpperCenter };
            body.normal.textColor = Grey;
            float bw = TextFit.Wide(260f, Demo.StoreLabel, _bigButton, 40f, r.width - 60f);
            if (tall)
            {
                TextFit.Label(new Rect(r.x + 40f, r.y + 110f, r.width - 80f, 150f), what, body);
                if (PadNav.Button(new Rect(r.center.x - bw / 2f, r.yMax - 84f, bw, 64f), Demo.StoreLabel, _bigButton)) Demo.OpenStore();
            }
            else TextFit.Label(new Rect(r.x + 40f, r.y + 62f, r.width - 80f, r.height - 72f), what, body);
        }

        /// <summary>A card the demo hasn't got: dimmed, with FULL GAME across it.</summary>
        void DrawLockedCard(Rect card)
        {
            InitDemoStyles();
            UiLook.Chip(card, new Color(0.02f, 0.02f, 0.05f, 0.62f), 12f);
            var band = new Rect(card.x + 12f, card.y + card.width * 0.42f, card.width - 24f, 40f);
            UiLook.Chip(band, new Color(0f, 0f, 0f, 0.8f), 8f);
            var style = new GUIStyle(_demoNote) { fontStyle = FontStyle.Bold };
            style.normal.textColor = Gold;
            TextFit.Label(band, Loc.T("FULL GAME"), style);
        }

        /// <summary>The Help page's first section in the demo: what's in it.</summary>
        static string DemoHelpText() =>
            Loc.F($"•  This is the demo: six demo mazes with your best runs kept, {Demo.MazesADay} new random mazes a day, the Daily challenge, private lobbies, unranked online races and Party Nights, four arcade modes and four looks.") + "\n" +
            Loc.T("•  The full game adds every mode, shape and look, seed codes, ranked play and leaderboards, records on any maze, the Monthly challenge, titles, ribbons and achievements.") + "\n" +
            (Demo.Released ? Loc.T("•  Online play in the demo has ended, and the demo's stats and Daily streak no longer come over to the full game.")
                           : Loc.T("•  Your stats and Daily streak come over to the full game the first time you start it on the same Steam account and PC."));
    }
}
