using System;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The title screen's multiplayer parts: the chooser (Private lobby / Matchmaking / join with a
    /// code), the two setup windows, the lobby window, and in game the race overlays
    /// (3-2-1, name tags, player list, spectating, leaderboard) and the race's pause menu.
    /// </summary>
    public partial class TitleScreen
    {
        enum MpSetup { None, Matchmaking, Private, Arcade }

        bool _mpWindow;                     // the chooser window
        string _mpNote = "";                // a short message in the chooser
        MpSetup _mpSetup;                   // which setup window is open
        int _mpOpenDropdown = -1;
        MatchSettings _mpSettings;
        string _joinCode = "";
        static bool s_rankedChoice; // the last Ranked / Unranked pick this session (starts Unranked)
        static bool s_botsChoice = true; // the last Bots Yes / No pick this session (starts Yes)
        static bool s_privateBotsChoice; // private lobbies' Bots pick (starts No)
        static ArcadeMode s_privateArcade;  // the private lobby's last MODE pick, if an arcade mode
        static bool s_arcadeRankedChoice; // the Multiplayer Arcade window's last Ranked / Unranked pick (starts Unranked)
        const string JoinFieldName = "JoinCodeField";

        static MultiplayerSession Session => MultiplayerSession.Instance;

        /// <summary>Any multiplayer window (chooser, setup, lobby) is showing over the home screen.</summary>
        bool AnyMultiplayerWindow => _mpWindow || _recentWindow || _mpSetup != MpSetup.None || MultiplayerSession.Active || _ranksWindow;

        public bool MultiplayerWindowOpen => _mpWindow;

        public void OpenMultiplayerWindow()
        {
            _openDropdown = -1;
            _mpNote = "";
            _mpWindow = true;
        }

        public void CloseMultiplayerWindow() => _mpWindow = false;

        void CloseMultiplayerWindows()
        {
            _mpWindow = false;
            _recentWindow = false;
            _mpSetup = MpSetup.None;
            _mpOpenDropdown = -1;
            _ranksWindow = false;
            _rulesWindow = false;
        }

        /// <summary>Private lobby: pick the settings and player count, then create it.</summary>
        public void ChoosePrivateLobby() => OpenSetup(MpSetup.Private);

        /// <summary>Matchmaking: pick the settings, then search.</summary>
        public void ChooseMatchmaking() => OpenSetup(MpSetup.Matchmaking);

        /// <summary>Multiplayer Arcade: pick a silly mode (and bots), then search.</summary>
        public void ChooseArcade() => OpenSetup(MpSetup.Arcade);

        void OpenSetup(MpSetup kind)
        {
            // Start from what's chosen on the home screen.
            MatchSettings.Split(_mode, out var baseMode, out bool locked);
            _mpSettings = new MatchSettings
            {
                baseMode = baseMode,
                locked = locked,
                size = _size,
                difficulty = _difficulty,
                shape = _shape,
                dimensions = world.DimensionCount,
                maxPlayers = MatchSettings.MatchmakingPlayers,
                ranked = kind == MpSetup.Matchmaking ? s_rankedChoice : kind == MpSetup.Arcade && s_arcadeRankedChoice,
                bots = kind == MpSetup.Private ? s_privateBotsChoice : s_botsChoice,
                arcade = kind == MpSetup.Arcade ? ArcadeMode.Party : kind == MpSetup.Private ? s_privateArcade : ArcadeMode.None,   // (arcade matchmaking: always a Party Night)
            };
            _mpSettings.party = _mpSettings.arcade == ArcadeMode.Party;
            _mpSettings = Demo.Limit(_mpSettings);
            _mpWindow = false;
            _mpSetup = kind;
            _mpOpenDropdown = -1;
        }

        /// <summary>Search (matchmaking) or Create (private) with the setup window's choices.</summary>
        public void ConfirmMultiplayerSetup()
        {
            if (_mpSetup == MpSetup.None || Session == null) return;
            _mpOpenDropdown = -1;
            if (_mpSetup == MpSetup.Matchmaking || _mpSetup == MpSetup.Arcade) Session.SearchMatch(_mpSettings);
            else Session.CreatePrivate(_mpSettings);
            // The searching / lobby window shows over this one; if it fails, this window is back with the error.
        }

        public void JoinWithCode()
        {
            if (Session != null) Session.JoinByCode(_joinCode);
        }

        /// <summary>Esc in the multiplayer windows. True if it was used.</summary>
        bool MultiplayerBack()
        {
            if (_ranksWindow) { _ranksWindow = false; return true; }           // close the ranks window first
            if (_rulesWindow) { _rulesWindow = false; return true; }           // or the rules pop-up
            if (ReportBack()) return true;                                     // then the report window,
            if (VoiceChoiceBack()) return true;                                // then the microphone window
            if (_lobbyDropdown >= 0) { _lobbyDropdown = -1; return true; }     // then a private lobby's open menu
            if (_blockTarget != 0) { _blockTarget = 0; return true; }           // then the "block?" window
            if (MultiplayerSession.Active) { Session.Leave(); return true; }   // leave the lobby / stop searching
            if (_mpSetup != MpSetup.None)
            {
                if (_mpOpenDropdown >= 0) _mpOpenDropdown = -1;                 // close an open menu,
                else { _mpSetup = MpSetup.None; _mpWindow = true; }            // else back to the chooser
                return true;
            }
            if (RecentPickBack()) return true;                                 // recent opponents: the player window first,
            if (_recentWindow) { CloseRecentOpponents(); return true; }       // recent opponents: back to the chooser
            if (_mpWindow) { CloseMultiplayerWindow(); return true; }
            return false;
        }

        /// <summary>Enter in the multiplayer windows.</summary>
        void MultiplayerEnter()
        {
            if (MultiplayerSession.Active || _ranksWindow || _rulesWindow) return;
            if (_mpSetup != MpSetup.None) ConfirmMultiplayerSetup();
            else if (_mpWindow && MultiplayerSession.CleanCode(_joinCode).Length == 6) JoinWithCode();
        }

        // ---------------- Called by the session ----------------

        /// <summary>A race begins: build its maze from the shared seed and go straight in.</summary>
        public void BeginMultiplayerRace(long code, GameMode mode)
        {
            CloseMultiplayerWindows();
            _seedWindow = false;
            _openDropdown = -1;
            Paused = false;
            Time.timeScale = 1f;
            world.CurrentMode = mode;
            var arcade = MultiplayerSession.Instance != null ? MultiplayerSession.Instance.Settings.arcade : ArcadeMode.None;
            world.GenerateArcadeFromCode(code, arcade);
            _gameInProgress = false; // a race can't be resumed from Home
            Close();
        }

        /// <summary>Back from a race (Leave or Rematch) to the home screen; the lobby window shows if still in one.</summary>
        public void ReturnFromMatch()
        {
            Paused = false;
            Time.timeScale = 1f;
            _gameInProgress = false;
            Open();
            ShowTitle();
        }

        /// <summary>Show the home screen with the lobby window (after accepting a Steam invite mid-game).</summary>
        public void ShowLobby()
        {
            if (!IsOpen)
            {
                Paused = false;
                Time.timeScale = 1f;
                if (GameModes.HasChallengeRules(world.CurrentMode)) _gameInProgress = false;
                Open();
            }
            ShowTitle();
        }

        // ---------------- Home-screen windows ----------------

        void DrawMultiplayerWindows()
        {
            // Once in a lobby, the chooser/setup windows are done with (leaving the lobby goes to the home screen).
            // (The rules pop-up stays if the lobby's own RULES button opened it.)
            if (MultiplayerSession.Active && Session.State != SessionState.Searching)
            {
                bool keepRules = _rulesWindow && _rulesFromLobby;
                CloseMultiplayerWindows();
                _rulesWindow = keepRules;
            }
            if (!_rulesWindow) _rulesFromLobby = false;
            if (!MultiplayerSession.Active) _lobbyDropdown = -1;
            if (!MultiplayerSession.Active) { _voiceChoice = false; _reportTarget = 0; }
            bool voiceAsk = VoiceChoiceShowing;    // how should your microphone work? (the first time in a lobby)
            bool report = ReportShowing;           // reporting a player
            bool blockAsk = BlockConfirmShowing;   // the host blocking a player
            if (!blockAsk) _blockTarget = 0;
            bool enabledIn = GUI.enabled;          // (off while a menu window sits over everything)
            if (_ranksWindow || _rulesWindow || voiceAsk || report || blockAsk || _quitWindow) GUI.enabled = false; // the window under the ranks / microphone / report / quit window ignores clicks
            if (MultiplayerSession.Active) DrawLobbyWindow();
            else if (_mpSetup != MpSetup.None) DrawSetupWindow();
            else if (_recentWindow) DrawRecentOpponents();
            else if (_mpWindow) DrawMultiplayerWindow();
            GUI.enabled = enabledIn;
            if (_ranksWindow) DrawRanksWindow(); // over whichever window opened it
            else if (_rulesWindow && (_rulesFromLobby ? MultiplayerSession.Active : _mpSetup != MpSetup.None && !MultiplayerSession.Active)) DrawRulesWindow(); // over the setup window or the private lobby
            else if (report) DrawReportWindow();
            else if (blockAsk) DrawBlockConfirm();
            else if (voiceAsk) DrawVoiceChoice();
        }

        Rect MpWindow(float w, float h)
        {
            PadNav.BeginLayer(); // (a controller can only reach this window's controls)
            // Dim everything behind; a gold-edged panel in the middle.
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0f, 0f, 0f, 0.55f));
            var win = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            UiLook.Window(win, new Color(0.06f, 0.06f, 0.09f, 0.98f));
            return win;
        }

        static void SwallowOutside(Rect win)
        {
            var ev = Event.current;
            // (Not while another window is on top of this one: that window handles the clicks.)
            if (GUI.enabled && ev.type == EventType.MouseDown && !win.Contains(ev.mousePosition)) ev.Use();
        }

        static readonly Color SteamBlue = new Color(0.55f, 0.85f, 1f);
        static readonly Color Grey = new Color(0.75f, 0.75f, 0.82f);

        /// <summary>The chooser: Private lobby, Matchmaking, or join a friend's lobby with its code.</summary>
        void DrawMultiplayerWindow()
        {
            const float extra = 86f * 2f; // (room for MULTIPLAYER ARCADE and RECENT OPPONENTS)
            var win = MpWindow(560f, 520f + extra);
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 32f), Loc.T("MULTIPLAYER"), _label);

            _seedInfo.normal.textColor = SteamService.Ready ? SteamBlue : Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 54f, win.width - 40f, 26f),
                SteamService.Ready ? Loc.F($"Steam: signed in as {SteamService.PlayerName}") : Loc.T("Steam: offline (multiplayer needs Steam running)"), _seedInfo);

            float bw = win.width - 120f, bx = win.x + 60f;
            if (PadNav.Button(new Rect(bx, win.y + 96f, bw, 72f), Loc.T("PRIVATE LOBBY"), _bigButton)) ChoosePrivateLobby();
            if (PadNav.Button(new Rect(bx, win.y + 182f, bw, 72f), Loc.T("MULTIPLAYER ARCADE"), _bigButton)) ChooseArcade();
            if (PadNav.Button(new Rect(bx, win.y + 268f, bw, 72f), Loc.T("MATCHMAKING"), _bigButton)) ChooseMatchmaking();
            if (PadNav.Button(new Rect(bx, win.y + 354f, bw, 72f), Loc.T("RECENT OPPONENTS"), _bigButton)) OpenRecentOpponents();
            var full = win;
            win.y += extra; win.height -= extra; // (the rest sits lower; the bottom stays put)

            // Join a friend's private lobby with the 6-letter code they read out.
            TextFit.Label(new Rect(win.x, win.y + 270f, win.width, 26f), Loc.T("JOIN A FRIEND'S LOBBY WITH ITS CODE"), _colHeader);
            string join = Loc.T("JOIN");
            float joinW = TextFit.Wide(160f, join, _bigButton, 24f, 250f);   // (wider if the word is longer in the language in use)
            var field = new Rect(bx, win.y + 300f, bw - joinW - 12f, 60f);
            _joinCode = MultiplayerSession.CleanCode(OnScreenKeyboard.TextBox(field, _joinCode, 12, _seedField, JoinFieldName, Loc.T("LOBBY CODE"), masked: GameSettings.StreamerMode));
            GUI.enabled = _joinCode.Length == 6;
            if (PadNav.Button(new Rect(field.xMax + 12f, field.y, joinW, 60f), join, _bigButton)) JoinWithCode();
            GUI.enabled = true;

            if (_mpNote.Length > 0)
            {
                _seedInfo.normal.textColor = Gold;
                TextFit.Label(new Rect(win.x + 20f, win.y + 366f, win.width - 40f, 26f), _mpNote, _seedInfo);
            }

            if (PadNav.Button(new Rect(win.center.x - 110f, win.y + 404f, 220f, 56f), Loc.T("BACK"), _bigButton)) CloseMultiplayerWindow();
            TextFit.Label(new Rect(win.x, win.yMax - 30f, win.width, 22f), Loc.T("Esc to go back"), _body);
            SwallowOutside(full);
        }

        /// <summary>The setup window's menus: MODE, LOCKED, SIZE, DIFFICULTY, SHAPE, DIMENSIONS (+ PLAYERS for private).</summary>
        DropMenu[] SetupMenus() => SetupMenus(_mpSetup);

        /// <summary>The setup menus for a kind of setup window (the private lobby's own window uses Private), editing _mpSettings.</summary>
        DropMenu[] SetupMenus(MpSetup kind)
        {
            // Multiplayer Arcade (user's rule): always a Party Night; just Ranked or Unranked, and bots when unranked.
            if (kind == MpSetup.Arcade)
            {
                var arcadeRanked = new DropMenu { title = Loc.T("MATCH TYPE"), headerText = _mpSettings.ranked ? Loc.T("Ranked") : Loc.T("Unranked"),
                    options = new[] { Loc.T("Unranked"), Loc.T("Ranked") }, selected = _mpSettings.ranked ? 1 : 0, locked = k => k == 1 && Demo.On,
                    select = k => { _mpSettings.ranked = k == 1; s_arcadeRankedChoice = _mpSettings.ranked; } };
                if (_mpSettings.ranked) return new[] { arcadeRanked };
                var arcadeBots = new DropMenu { title = Loc.T("BOTS"), headerText = _mpSettings.bots ? Loc.T("Yes") : Loc.T("No"),
                    options = new[] { Loc.T("Yes   fill empty places"), Loc.T("No   real players only") }, selected = _mpSettings.bots ? 0 : 1,
                    select = k => { _mpSettings.bots = k == 0; s_botsChoice = _mpSettings.bots; } };
                return new[] { arcadeRanked, arcadeBots };
            }

            var modes = MatchSettings.BaseModes;
            bool privateLobby = kind == MpSetup.Private;
            // Private lobbies can also play the arcade modes (the last choices on the MODE menu).
            var arcadeList = MatchSettings.ArcadeModes;
            var modeText = new string[modes.Length + (privateLobby ? arcadeList.Length : 0)];
            for (int i = 0; i < modes.Length; i++) modeText[i] = Loc.T(GameModes.Label(modes[i]));
            if (privateLobby) for (int i = 0; i < arcadeList.Length; i++) modeText[modes.Length + i] = Loc.T(MatchSettings.ArcadeName(arcadeList[i]));
            var mode = new DropMenu { title = Loc.T("MODE"),
                headerText = _mpSettings.IsArcade ? Loc.T(MatchSettings.ArcadeName(_mpSettings.arcade)) : Loc.T(GameModes.Label(_mpSettings.baseMode)), options = modeText,
                selected = _mpSettings.IsArcade ? modes.Length + Mathf.Max(0, Array.IndexOf(arcadeList, _mpSettings.arcade)) : Mathf.Max(0, Array.IndexOf(modes, _mpSettings.baseMode)),
                locked = k => k < modes.Length ? !Demo.Has(modes[k]) : !Demo.Has(arcadeList[k - modes.Length]),
                select = k =>
                {
                    _mpSettings.arcade = k >= modes.Length ? arcadeList[k - modes.Length] : ArcadeMode.None;
                    _mpSettings.party = _mpSettings.arcade == ArcadeMode.Party;
                    if (k < modes.Length) _mpSettings.baseMode = modes[k];
                    s_privateArcade = _mpSettings.arcade;
                } };
            var privateBots = new DropMenu { title = Loc.T("BOTS"), headerText = _mpSettings.bots ? Loc.T("Yes") : Loc.T("No"),
                options = new[] { Loc.T("Yes   fill empty places"), Loc.T("No   real players only") }, selected = _mpSettings.bots ? 0 : 1,
                select = k => { _mpSettings.bots = k == 0; s_privateBotsChoice = _mpSettings.bots; } };
            if (privateLobby && _mpSettings.IsArcade) return new[] { mode, privateBots };
            var locked = new DropMenu { title = Loc.T("LOCKED"), headerText = _mpSettings.locked ? Loc.T("Locked") : Loc.T("Unlocked"),
                options = new[] { Loc.T("Unlocked"), Loc.T("Locked   key opens the goal") }, selected = _mpSettings.locked ? 1 : 0, locked = k => k == 1 && Demo.On,
                select = k => _mpSettings.locked = k == 1 };

            // Size, difficulty, dimensions and shape: the home screen's own menus.
            var s = SettingMenus(_mpSettings.size, _mpSettings.difficulty, _mpSettings.dimensions, _mpSettings.shape,
                v => _mpSettings.size = v, d => _mpSettings.difficulty = d, n => _mpSettings.dimensions = n, v => _mpSettings.shape = v);

            if (kind != MpSetup.Private)
            {
                // Matchmaking only: ranked or unranked (remembered for next time).
                var ranked = new DropMenu { title = Loc.T("MATCH TYPE"), headerText = _mpSettings.ranked ? Loc.T("Ranked") : Loc.T("Unranked"),
                    options = new[] { Loc.T("Unranked"), Loc.T("Ranked") }, selected = _mpSettings.ranked ? 1 : 0, locked = k => k == 1 && Demo.On,
                    select = k => { _mpSettings.ranked = k == 1; s_rankedChoice = _mpSettings.ranked; } };
                // Matchmaking only picks the difficulty: the maze comes from the ranked or unranked pool each race.
                if (_mpSettings.ranked) return new[] { s[1], ranked };
                var bots = new DropMenu { title = Loc.T("BOTS"), headerText = _mpSettings.bots ? Loc.T("Yes") : Loc.T("No"),
                    options = new[] { Loc.T("Yes   fill empty places"), Loc.T("No   real players only") }, selected = _mpSettings.bots ? 0 : 1,
                    select = k => { _mpSettings.bots = k == 0; s_botsChoice = _mpSettings.bots; } };
                return new[] { s[1], ranked, bots };
            }

            var counts = new string[7];
            for (int i = 0; i < counts.Length; i++) counts[i] = Loc.F($"{i + 2} players");
            int max = Mathf.Clamp(_mpSettings.maxPlayers, 2, 8);
            var players = new DropMenu { title = Loc.T("PLAYERS"), headerText = Loc.F($"{max} players"), options = counts,
                selected = max - 2, select = k => _mpSettings.maxPlayers = k + 2 };
            return new[] { mode, locked, s[0], s[1], s[3], s[2], players, privateBots };
        }

        void DrawSetupWindow()
        {
            bool isPrivate = _mpSetup == MpSetup.Private, isArcade = _mpSetup == MpSetup.Arcade;
            var win = MpWindow(880f, 520f);
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 32f), isPrivate ? Loc.T("PRIVATE LOBBY") : isArcade ? Loc.T("MULTIPLAYER ARCADE") : Loc.T("MATCHMAKING"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 52f, win.width - 40f, 26f),
                isPrivate ? (_mpSettings.IsArcade && !_mpSettings.IsCollapse
                                ? Loc.T("Friends join with the lobby's code or a Steam invite. You start the round.")
                                : Loc.T("Friends join with the lobby's code or a Steam invite. You start the race."))
                          : isArcade ? Loc.F($"Up to {MatchSettings.MatchmakingPlayers} players. A 60 second countdown starts once {MultiplayerSession.ArcadeMinPlayers} are in ({MultiplayerSession.ArcadeFullCountdown} s once all {MatchSettings.MatchmakingPlayers} are).")
                          : Loc.F($"Up to {MatchSettings.MatchmakingPlayers} players. A 60 second countdown starts once 2 are in."), _seedInfo);

            var menus = SetupMenus();
            const int columns = 4;
            float mw = (win.width - 60f - (columns - 1) * 16f) / columns;
            var headers = new Rect[menus.Length];
            for (int i = 0; i < menus.Length; i++)
                headers[i] = new Rect(win.x + 30f + (i % columns) * (mw + 16f), win.y + 130f + (i / columns) * 96f, mw, 48f);

            var ev = Event.current;
            if (GUI.enabled && ev.type == EventType.MouseDown && ev.button == 0 && DropdownClick(ev.mousePosition, menus, headers, ref _mpOpenDropdown)) ev.Use();
            for (int i = 0; i < menus.Length; i++)
            {
                TextFit.Label(new Rect(headers[i].x - 6f, headers[i].y - 30f, headers[i].width + 12f, 26f), menus[i].title, _colHeader);
                DrawDropHeader(headers[i], menus[i], open: _mpOpenDropdown == i);
            }

            // Ranked: your rank where the second row of menus would be.
            if (isArcade)
            {
                // Multiplayer Arcade: always a Party Night (each round's rules show as it starts).
                _seedInfo.normal.textColor = Grey;
                TextFit.Label(new Rect(win.x + 30f, win.y + 206f, win.width - 60f, 44f),
                    Loc.F($"Every game is a Party Night: {MatchSettings.PartyRounds} rounds of different arcade modes, with a running scoreboard."), _seedInfo);
                TextFit.Label(new Rect(win.x + 30f, win.y + 244f, win.width - 60f, 44f), _mpSettings.ranked
                    ? Loc.T("Ranked: the final scoreboard counts as one ranked match (Ranked Podiums). No bots.")
                    : _mpSettings.bots ? Loc.T("Bots: when the countdown ends, bots fill any places still empty.")
                    : Loc.T("Bots: off. You'll only play real players."), _seedInfo);
            }
            else if (_mpSettings.IsArcade) DrawRulesButton(headers[0], new Rect(win.x + 30f, win.y + 200f, win.width - 60f, 110f)); // (private arcade: the rules are a pop-up)
            else if (!isPrivate && _mpSettings.ranked) DrawYourRank(new Rect(win.x + 30f, win.y + 200f, win.width - 60f, 96f));
            else if (!isPrivate)
            {
                // Unranked: what's random, and what Bots means.
                _seedInfo.normal.textColor = Grey;
                TextFit.Label(new Rect(win.x + 30f, win.y + 206f, win.width - 60f, 44f),
                    Loc.T("Each race rolls a random mode, size, shape and number of dimensions at your difficulty."), _seedInfo);
                TextFit.Label(new Rect(win.x + 30f, win.y + 244f, win.width - 60f, 44f), _mpSettings.bots
                    ? Loc.F($"Bots: after {MultiplayerSession.BotFillSeconds} seconds with nobody new joining, bots fill the empty places.")
                    : Loc.T("Bots: off. You'll only race real players."), _seedInfo);
            }

            _seedInfo.normal.textColor = Gold;
            if (!isArcade)
            {
                // (One line in English; where it runs to two in the language in use, it takes the gap above it.)
                string setup = isPrivate ? _mpSettings.DescribeSetup() : _mpSettings.LobbyLine();
                float setupH = Mathf.Min(52f, TextFit.Tall(28f, setup, _seedInfo, win.width - 40f));
                TextFit.Label(new Rect(win.x + 20f, win.y + 342f - setupH, win.width - 40f, setupH), setup, _seedInfo);
            }
            _seedInfo.normal.textColor = Grey;
            if (!_mpSettings.IsArcade)
                TextFit.Label(new Rect(win.x + 20f, win.y + 342f, win.width - 40f, 26f),
                    Loc.F($"Score = time + {PenaltyText(_mpSettings.difficulty)} for each shift over the minimum  ({Loc.T(_mpSettings.difficulty.ToString())})."), _seedInfo);
            else if (!(isArcade && _mpSettings.ranked))
                TextFit.Label(new Rect(win.x + 20f, win.y + (isArcade ? 290f : 342f), win.width - 40f, 26f), Loc.T("Just for fun: nothing counts toward leaderboards, ratings or records."), _seedInfo);

            float bw = 220f, by = win.y + 390f;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 60f), Loc.T("ABORT"), _bigButton)) { _mpSetup = MpSetup.None; _mpWindow = true; }
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 60f), isPrivate ? Loc.T("CREATE") : Loc.T("SEARCH"), _bigButton)) ConfirmMultiplayerSetup();
            TextFit.Label(new Rect(win.x, win.yMax - 30f, win.width, 22f), isPrivate ? Loc.T("Enter to create  ·  Esc to go back") : Loc.T("Enter to search  ·  Esc to go back"), _body);

            if (_mpOpenDropdown >= 0 && _mpOpenDropdown < menus.Length)
                DrawDropList(headers[_mpOpenDropdown], menus[_mpOpenDropdown]);
            SwallowOutside(win);
        }

        /// <summary>Your emblem, rank, rating and placement progress at the chosen difficulty, with a button to see every rank.</summary>
        void DrawYourRank(Rect r)
        {
            Fill(r, new Color(1f, 1f, 1f, 0.05f));
            var diff = _mpSettings.difficulty; // each difficulty has its own rating
            float rating = RankedRating.Rating(diff);
            int index = RankedRating.RankIndex(rating);
            var (tier, _) = RankedRating.RankAt(index);
            RankEmblems.Draw(new Rect(r.x + 12f, r.y + 8f, 80f, 80f), index);
            _rowLabel.normal.textColor = RankEmblems.TextColour(tier);
            int old = _rowLabel.fontSize;
            _rowLabel.fontSize = 22;
            TextFit.Label(new Rect(r.x + 108f, r.y + 10f, 460f, 36f), $"{Loc.T(RankedRating.NameOf(rating))}   {Mathf.RoundToInt(rating)}   ({Loc.T(diff.ToString())})", _rowLabel);
            _rowLabel.fontSize = old;
            _rowLabel.normal.textColor = Grey;
            int games = RankedRating.Games(diff);
            TextFit.Label(new Rect(r.x + 108f, r.y + 48f, Mathf.Max(460f, r.width - 330f), 32f), games < RankedRating.PlacementGames
                ? Loc.F($"Placement: {games} / {RankedRating.PlacementGames} {Loc.T(diff.ToString())} races (ratings move faster)")
                : Loc.F($"{games} ranked {Loc.T(diff.ToString())} races   ·   best {Mathf.RoundToInt(RankedRating.Peak(diff))}"), _rowLabel);
            _rowLabel.normal.textColor = Color.white;
            if (PadNav.Button(new Rect(r.xMax - 210f, r.y + 20f, 196f, 56f), Loc.T("VIEW RANKS"), _midButton)) _ranksWindow = true;
        }

        // ---------------- Ranks window: every rank, its emblem and rating range ----------------

        bool _ranksWindow;

        public bool RanksWindowOpen => _ranksWindow;
        public void OpenRanksWindow() => _ranksWindow = true;

        void DrawRanksWindow()
        {
            const float cellW = 196f, cellH = 196f, emblem = 116f;
            float w = 6 * cellW + 80f, h = 3 * cellH + 210f;
            var win = MpWindow(w, h);
            TextFit.Label(new Rect(win.x, win.y + 16f, win.width, 32f), Loc.T("RANKS"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 48f, win.width - 40f, 26f),
                Loc.F($"Everyone starts at {RankedRating.Start} (Silver III). Each tier has three divisions: III, II, then I. Prism has no top."), _seedInfo);

            int mine = RankedRating.RankIndex(RankedRating.Rating(_mpSettings.difficulty)); // your rank at the chosen difficulty
            float x0 = win.x + 40f, y0 = win.y + 88f;
            for (int r = 0; r < RankedRating.RankCount; r++)
            {
                var (tier, division) = RankedRating.RankAt(r);
                // Tiers in columns (Bronze .. Diamond, then Prism); division I at the top.
                int col = (int)tier;
                int row = tier == RankTier.Prism ? 1 : division - 1;
                var cell = new Rect(x0 + col * cellW, y0 + row * cellH, cellW - 12f, cellH - 12f);
                if (r == mine)
                {
                    // Your rank: a gold border round its cell.
                    Fill(new Rect(cell.x - 3f, cell.y - 3f, cell.width + 6f, cell.height + 6f), Gold);
                    Fill(cell, new Color(0.06f, 0.06f, 0.09f, 1f));
                }
                Fill(cell, new Color(1f, 1f, 1f, r == mine ? 0.1f : 0.04f));
                RankEmblems.Draw(new Rect(cell.center.x - emblem / 2f, cell.y + 10f, emblem, emblem), r);
                _label.normal.textColor = RankEmblems.TextColour(tier);
                TextFit.Label(new Rect(cell.x, cell.y + emblem + 12f, cell.width, 28f), Loc.Upper(Loc.T(RankedRating.Name(tier, division))), _label);
                _label.normal.textColor = Color.white;
                var (low, high) = RankedRating.RangeOf(r);
                _seedInfo.normal.textColor = Grey;
                TextFit.Label(new Rect(cell.x, cell.y + emblem + 40f, cell.width, 24f),
                    high < 0 ? $"{low}+" : r == 0 ? Loc.F($"under {high + 1}") : $"{low} – {high}", _seedInfo);
            }

            if (PadNav.Button(new Rect(win.center.x - 110f, win.yMax - 82f, 220f, 56f), Loc.T("BACK"), _bigButton)) _ranksWindow = false;
            SwallowOutside(win);
        }

        /// <summary>Searching, or in a lobby: who's here, the code (private), the countdown or Start.</summary>
        const float LobbyRowH = 54f, LobbyRowStep = 60f;   // a lobby player row: a title line over the name
        /// <summary>Streamer mode: how long SHOW reveals the lobby code (pressing it again hides it at once).</summary>
        const float CodeShowSeconds = 5f;
        float _codeShownUntil;

        void DrawLobbyWindow()
        {
            var s = Session;
            if (s.State == SessionState.Searching)
            {
                var sw = MpWindow(620f, 260f);
                TextFit.Label(new Rect(sw.x, sw.y + 22f, sw.width, 32f), Loc.T("MULTIPLAYER"), _label);
                int dots = (int)(Time.unscaledTime * 2f) % 4;
                _seedInfo.normal.textColor = SteamBlue;
                TextFit.Label(new Rect(sw.x + 20f, sw.y + 80f, sw.width - 40f, 60f), (s.Status.Length > 0 ? s.Status.TrimEnd('…') : Loc.T("Connecting")) + new string('.', dots), _seedInfo);
                if (PadNav.Button(new Rect(sw.center.x - 110f, sw.y + 160f, 220f, 56f), Loc.T("ABORT"), _bigButton)) s.Leave();
                SwallowOutside(sw);
                return;
            }

            // (Taller rows: each title sits above its name. A private lobby is taller again: its game
            // setup menus sit above the players, and its code below them.)
            var win = MpWindow(1080f, s.IsPrivate ? 840f : 700f);
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 32f), s.IsPrivate ? Loc.T("PRIVATE LOBBY") : s.Settings.IsArcade ? Loc.T("MULTIPLAYER ARCADE") : Loc.T("MATCHMAKING"), _label);
            _seedInfo.normal.textColor = Gold;
            TextFit.Label(new Rect(win.x + 20f, win.y + 54f, win.width - 40f, 26f), s.IsPrivate ? s.Settings.DescribeSetup() : s.Settings.LobbyLine(), _seedInfo);
            // Voice chat: your microphone (click to change how it works).
            bool voice = s.VoiceShown;
            if (voice && PadNav.Button(new Rect(win.xMax - 290f, win.y + 12f, 270f, 40f), MicLabel(), _midButton)) _voiceChoice = true;

            float y = win.y + 92f;
            // Private lobby: the game setup (the host changes it here; everyone else sees it).
            if (s.IsPrivate) y = DrawLobbySetup(win, y);

            // Players: two columns of up to four; empty places shown as open slots.
            y = DrawLobbyPlayers(win, y, voice);

            if (s.IsPrivate)
            {
                // The code friends type in (MULTIPLAYER → Join with code).
                TextFit.Label(new Rect(win.x, y, win.width, 22f), Loc.T("LOBBY CODE"), _colHeader);
                // (The box itself centred under the label: COPY to its right, and in Streamer mode SHOW to its left, the same distance out.)
                var codeRect = new Rect(win.center.x - 110f, y + 24f, 220f, 56f);
                Fill(codeRect, new Color(1f, 1f, 1f, 0.08f));
                // Streamer mode: dots instead of the code (SHOW reveals it for a few seconds; COPY still copies it).
                bool hidden = GameSettings.StreamerMode && Time.unscaledTime >= _codeShownUntil;
                _seedDash.normal.textColor = Gold;
                TextFit.Label(codeRect, hidden ? new string('•', s.LobbyCode.Length) : Loc.Keep(s.LobbyCode), _seedDash);
                _seedDash.normal.textColor = Color.white;
                // (SHOW and COPY: the same width, as wide as the longer word needs in the language in use.)
                string show = Loc.T("SHOW"), copy = Loc.T("COPY");
                float sideW = TextFit.Wide(108f, new[] { show, copy }, _midButton, 16f, 210f);
                if (GameSettings.StreamerMode
                    && PadNav.Button(new Rect(codeRect.x - 12f - sideW, codeRect.y + 6f, sideW, 44f), hidden ? show : $"{Mathf.CeilToInt(_codeShownUntil - Time.unscaledTime)} s", _midButton))
                    _codeShownUntil = hidden ? Time.unscaledTime + CodeShowSeconds : 0f;
                if (PadNav.Button(new Rect(codeRect.xMax + 12f, codeRect.y + 6f, sideW, 44f), copy, _midButton))
                    GUIUtility.systemCopyBuffer = s.LobbyCode;
                y += 92f;
            }

            DrawLobbyStatus(win, y);
            DrawLobbyButtons(win);
            if (s.IsPrivate && _lobbyDropdown >= 0 && _lobbyMenus != null && _lobbyDropdown < _lobbyMenus.Length)
                DrawDropList(_lobbyHeaders[_lobbyDropdown], _lobbyMenus[_lobbyDropdown]); // (over everything in the window)
            SwallowOutside(win);
        }

        // ---------------- Private lobby: the game setup, changed in the lobby ----------------

        int _lobbyDropdown = -1;        // the private lobby's open setup menu (-1 none)
        bool _rulesFromLobby;           // the rules pop-up was opened from the lobby (not the setup window)
        DropMenu[] _lobbyMenus;
        Rect[] _lobbyHeaders;

        /// <summary>
        /// The private lobby's game setup: the same menus as the setup window. The host can change them
        /// whenever no round is running, and everyone's lobby follows (nobody rejoins); everyone else
        /// sees them greyed. Returns where the players list starts.
        /// </summary>
        float DrawLobbySetup(Rect win, float y)
        {
            var s = Session;
            bool canEdit = s.CanHostChangeSettings;
            _mpSettings = s.Settings;
            if (_mpSettings.party) _mpSettings.arcade = ArcadeMode.Party; // (after a party round the lobby holds that round's mode)
            var before = _mpSettings;
            var menus = SetupMenus(MpSetup.Private);
            if (!canEdit) { foreach (var m in menus) m.disabled = true; _lobbyDropdown = -1; }

            const int columns = 4;
            float mw = (win.width - 60f - (columns - 1) * 16f) / columns;
            var headers = new Rect[menus.Length];
            for (int i = 0; i < menus.Length; i++)
                headers[i] = new Rect(win.x + 30f + (i % columns) * (mw + 16f), y + 32f + (i / columns) * 96f, mw, 48f);
            _lobbyMenus = menus;
            _lobbyHeaders = headers;

            var ev = Event.current;
            if (GUI.enabled && ev.type == EventType.MouseDown && ev.button == 0 && DropdownClick(ev.mousePosition, menus, headers, ref _lobbyDropdown))
            {
                ev.Use();
                if (canEdit && !SameSetup(before, _mpSettings)) s.HostChangeSettings(_mpSettings);
            }
            for (int i = 0; i < menus.Length; i++)
            {
                TextFit.Label(new Rect(headers[i].x - 6f, headers[i].y - 30f, headers[i].width + 12f, 26f), menus[i].title, _colHeader);
                DrawDropHeader(headers[i], menus[i], open: _lobbyDropdown == i);
            }
            if (_mpSettings.IsArcade)
            {
                // (An arcade mode has two menus: its rules go under MODE, as in the setup window.)
                bool was = _rulesWindow;
                DrawRulesButton(headers[0], new Rect(win.x + 30f, y, win.width - 60f, 110f));
                if (_rulesWindow && !was) { _rulesFromLobby = true; _lobbyDropdown = -1; }
            }
            return y + 196f;
        }

        /// <summary>Do two setups play the same (everything the lobby shares, and the player limit)?</summary>
        static bool SameSetup(MatchSettings a, MatchSettings b)
        {
            if (a.maxPlayers != b.maxPlayers) return false;
            var x = a.ToLobbyData();
            var z = b.ToLobbyData();
            for (int i = 0; i < x.Length; i++) if (x[i].value != z[i].value) return false;
            return true;
        }

        /// <summary>The lobby's players: two columns of up to four, empty places as open slots. Returns the y below them.</summary>
        float DrawLobbyPlayers(Rect win, float y, bool voice)
        {
            var s = Session;
            TextFit.Label(new Rect(win.x, y, win.width, 22f), Loc.F($"PLAYERS  {s.Members.Count} / {s.MaxMembers}"), _colHeader);
            bool hosting = s.IsPrivate && s.IsHost;   // (a private lobby's host can kick and block)
            if (voice || hosting)
            {
                _colHeader.alignment = TextAnchor.MiddleRight;
                TextFit.Label(new Rect(win.x + win.width / 2f, y, win.width / 2f - 32f, 22f),
                    hosting ? Loc.T("cross: kick  ·  circle: block  ·  flag: report  ·  speaker: mute") : Loc.T("speaker: mute a player  ·  flag: report them"), _colHeader);
                _colHeader.alignment = TextAnchor.MiddleCenter;
            }
            y += 28f;
            float colW = (win.width - 80f) / 2f;
            float voiceW = voice ? 72f : 0f, kickW = hosting ? 68f : 0f;
            float iconW = voiceW + kickW; // room at the right of each row for kick and block (host), the report flag and the voice icon
            for (int i = 0; i < Mathf.Max(s.MaxMembers, s.Members.Count); i++)
            {
                var r = new Rect(win.x + 30f + (i / 4) * (colW + 20f), y + (i % 4) * LobbyRowStep, colW, LobbyRowH);
                Fill(r, new Color(1f, 1f, 1f, 0.05f));
                if (i < s.Members.Count)
                {
                    var m = s.Members[i];
                    Dot(new Rect(r.x + 12f, r.center.y - 7f, 14f, 14f), MultiplayerSession.PlayerColors[i % MultiplayerSession.PlayerColors.Length]);
                    _rowLabel.normal.textColor = Color.white;
                    float nameX = r.x + 36f;
                    if (s.Settings.ranked && !s.Settings.IsArcade && m.rating >= 0)
                    {
                        // Ranked: their emblem before the name, their rating after it.
                        RankEmblems.DrawForRating(new Rect(nameX - 4f, r.center.y - 19f, 38f, 38f), m.rating);
                        nameX += 38f;
                        _colHeader.alignment = TextAnchor.MiddleRight;
                        _colHeader.normal.textColor = RankEmblems.TextColour(RankedRating.RankAt(RankedRating.RankIndex(m.rating)).tier);
                        TextFit.Label(new Rect(r.xMax - 172f - iconW, r.y, 56f, r.height), m.rating.ToString(), _colHeader);
                        _colHeader.normal.textColor = Grey;
                        _colHeader.alignment = TextAnchor.MiddleCenter;
                    }
                    string tag = m.host ? Loc.T("HOST") : "";
                    if (!m.ready) tag = (tag.Length > 0 ? tag + " · " : "") + Loc.T("in a race");
                    // (The name gets the tag's room when there's no tag, and the rating's when there's no rating.)
                    bool rated = s.Settings.ranked && !s.Settings.IsArcade && m.rating >= 0;
                    float nameRight = r.xMax - iconW - (tag.Length > 0 ? 112f : 8f) - (rated ? 66f : 0f);
                    NameUnderTitle(new Rect(nameX, r.y, nameRight - nameX, r.height), m.name, m.title, _rowLabel);
                    _colHeader.alignment = TextAnchor.MiddleRight;
                    TextFit.Label(new Rect(r.xMax - 112f - iconW, r.y, 100f, r.height), tag, _colHeader);
                    _colHeader.alignment = TextAnchor.MiddleCenter;
                    // Voice chat: lit while they talk; click to mute them (your own: your microphone).
                    // The flag beside it reports them.
                    if (voice && i < s.MemberIds.Count)
                    {
                        bool mine = s.MemberIds[i] == s.LocalSteamId;
                        if (!mine) ReportIcon(new Rect(r.xMax - 72f, r.center.y - 13f, 26f, 26f), s.MemberIds[i], m.name, pad: true);
                        VoiceIcon(new Rect(r.xMax - 38f, r.center.y - 15f, 30f, 30f), s.MemberIds[i], mine, pad: true);
                    }
                    // Private lobby host: kick (cross) and block from this lobby (circle).
                    if (hosting && i < s.MemberIds.Count && s.CanKick(s.MemberIds[i]))
                    {
                        float kx = r.xMax - voiceW - kickW;
                        if (HostIcon(new Rect(kx + 4f, r.center.y - 13f, 26f, 26f), VoiceIcons.Kick)) s.KickMember(s.MemberIds[i]);
                        if (HostIcon(new Rect(kx + 36f, r.center.y - 13f, 26f, 26f), VoiceIcons.Block)) { _blockTarget = s.MemberIds[i]; _blockName = m.name; }
                    }
                }
                else
                {
                    _rowLabel.normal.textColor = new Color(0.5f, 0.5f, 0.56f);
                    TextFit.Label(new Rect(r.x + 36f, r.y, r.width - 40f, r.height), Loc.T("open slot"), _rowLabel);
                }
            }
            _rowLabel.normal.textColor = Color.white;
            return y + 4 * LobbyRowStep + 12f;
        }

        // ---------------- Private lobby host: kick and block ----------------

        ulong _blockTarget;      // the player the "block?" window is about (0 = none)
        string _blockName = "";

        /// <summary>Is the "block this player?" window up (still in a lobby, and they're still in it)?</summary>
        bool BlockConfirmShowing => _blockTarget != 0 && MultiplayerSession.Active && Session.CanKick(_blockTarget);

        /// <summary>A small icon button in a lobby row (kick or block): grey, red on hover. True when clicked.</summary>
        bool HostIcon(Rect r, Texture2D icon)
        {
            bool click = PadNav.Button(r, GUIContent.none, GUIStyle.none);
            if (Event.current.type == EventType.Repaint)
            {
                bool hover = GUI.enabled && r.Contains(Event.current.mousePosition);
                if (hover) Fill(new Rect(r.x - 3f, r.y - 3f, r.width + 6f, r.height + 6f), new Color(1f, 1f, 1f, 0.12f));
                var old = GUI.color;
                GUI.color = hover ? new Color(1f, 0.42f, 0.38f) : new Color(0.75f, 0.75f, 0.82f, 0.75f);
                GUI.DrawTexture(r, icon);
                GUI.color = old;
            }
            return click;
        }

        /// <summary>Block a player from this private lobby? They're removed and can't come back while it lasts.</summary>
        void DrawBlockConfirm()
        {
            var win = MpWindow(700f, 330f);
            TextFit.Label(new Rect(win.x, win.y + 22f, win.width, 32f), Loc.T("BLOCK FROM THIS LOBBY?"), _label);
            _seedInfo.normal.textColor = Gold;
            TextFit.Label(new Rect(win.x + 30f, win.y + 64f, win.width - 60f, 28f), Loc.Keep(_blockName), _seedInfo);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 30f, win.y + 100f, win.width - 60f, 80f),
                Loc.T("They're removed now and can't rejoin this lobby, even with its code or an invite.\nA new lobby starts with nobody blocked."), _seedInfo);
            float bw = 220f, by = win.yMax - 96f;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 60f), Loc.T("CANCEL"), _bigButton)) _blockTarget = 0;
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 60f), Loc.T("BLOCK"), _bigButton)) { Session.BlockMember(_blockTarget); _blockTarget = 0; }
            TextFit.Label(new Rect(win.x, win.yMax - 30f, win.width, 22f), Loc.T("Esc to cancel"), _body);
            SwallowOutside(win);
        }

        /// <summary>The lobby's status line: what happens next.</summary>
        void DrawLobbyStatus(Rect win, float y)
        {
            var s = Session;
            string status;
            Color statusColor = SteamBlue;
            if (s.LobbyBusy) status = Loc.T("A race is under way. You'll be in the next one.");
            else if (!s.IsPrivate)
            {
                int open = s.MaxMembers - s.Members.Count;
                if (s.CountdownLeft >= 0)
                {
                    status = Loc.F($"Match starts in {s.CountdownLeft / 60}:{s.CountdownLeft % 60:00}");
                    if (s.BotsWillFill && open > 0) status += "   ·   " + (open == 1 ? Loc.F($"bots fill {open} open slot") : Loc.F($"bots fill {open} open slots"));
                    statusColor = Gold;
                }
                else if (s.Settings.IsArcade)
                    status = Loc.F($"Waiting for at least {MultiplayerSession.ArcadeMinPlayers} players  ({s.Members.Count}/{s.MaxMembers})   ·   then 60 s, or {MultiplayerSession.ArcadeFullCountdown} s once it's full");
                else status = Loc.F($"Waiting for at least 2 players  ({s.Members.Count}/{s.MaxMembers})");
            }
            else
            {
                // What the host starts: the party, a round of it, the round or the race (each a whole sentence, for translating).
                int open = s.MaxMembers - s.Members.Count;
                if (s.Settings.party && !(s.PartyFinal || s.PartyRound == 0))
                    status = s.IsHost ? Loc.F($"Change the setup above any time, and start round {s.PartyRound + 1} of the party whenever you're ready.")
                                      : Loc.F($"The host picks the setup and starts round {s.PartyRound + 1} of the party.");
                else if (s.Settings.party)
                    status = s.IsHost ? Loc.T("Change the setup above any time, and start the party whenever you're ready.") : Loc.T("The host picks the setup and starts the party.");
                else if (s.Settings.IsArcade && !s.Settings.IsCollapse)
                    status = s.IsHost ? Loc.T("Change the setup above any time, and start the round whenever you're ready.") : Loc.T("The host picks the setup and starts the round.");
                else
                    status = s.IsHost ? Loc.T("Change the setup above any time, and start the race whenever you're ready.") : Loc.T("The host picks the setup and starts the race.");
                if (s.BotsWillFill && open > 0) status += "   ·   " + (open == 1 ? Loc.F($"bots fill {open} open slot") : Loc.F($"bots fill {open} open slots"));
                else if (s.IsHost && s.NeedsOthers && !s.CanHostStart && !s.LobbyBusy)
                {
                    string game = s.Settings.party ? Loc.T("Party Night") : Loc.T(MatchSettings.ArcadeName(s.Settings.arcade));
                    status = Loc.F($"{game} needs at least 2 players (or bots).");
                }
            }
            // The host left: who took over (for a few seconds).
            if (s.ShowHostNotice) { status = Loc.F($"The host left. {s.HostNotice}.   ·   {status}"); statusColor = Gold; }
            _seedInfo.normal.textColor = statusColor;
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = s.CountdownLeft >= 0 && !s.IsPrivate ? 28 : 19;
            TextFit.Label(new Rect(win.x + 20f, y, win.width - 40f, 40f), status, _seedInfo);
            _seedInfo.fontSize = oldSize;
        }

        /// <summary>The lobby's buttons: Invite friends (Steam overlay) and Start for the private host; Leave for everyone.</summary>
        void DrawLobbyButtons(Rect win)
        {
            var s = Session;
            float by = win.yMax - 96f, bw = 220f;
            if (s.IsPrivate)
            {
                float total = s.IsHost ? 3 * bw + 24f : 2 * bw + 12f;
                float bx = win.center.x - total / 2f;
                if (PadNav.Button(new Rect(bx, by, bw, 60f), Loc.T("INVITE FRIENDS"), _midButton)) s.InviteFriends();
                bx += bw + 12f;
                if (s.IsHost)
                {
                    bool startWas = GUI.enabled;
                    GUI.enabled = startWas && s.CanHostStart;
                    if (PadNav.Button(new Rect(bx, by, bw, 60f), Loc.T("START"), _bigButton)) s.HostStart();
                    GUI.enabled = startWas;
                    bx += bw + 12f;
                }
                if (PadNav.Button(new Rect(bx, by, bw, 60f), Loc.T("LEAVE"), _bigButton)) s.Leave();
            }
            else if (PadNav.Button(new Rect(win.center.x - bw / 2f, by, bw, 60f), Loc.T("LEAVE"), _bigButton)) s.Leave();
            TextFit.Label(new Rect(win.x, win.yMax - 30f, win.width, 22f), Loc.T("Esc to leave"), _body);
        }

        void DrawMultiplayerError()
        {
            if (!MultiplayerSession.ShowingError) return;
            var r = new Rect((UiScale.W - 900f) / 2f, 24f, 900f, 50f);
            Fill(r, new Color(0.35f, 0.05f, 0.05f, 0.92f));
            _seedInfo.normal.textColor = new Color(1f, 0.8f, 0.75f);
            TextFit.Label(r, Session.LastError, _seedInfo);
        }

        // ---------------- In-game race overlays ----------------

        static string RaceClock(float t) => TimeFormat.Thousandths(t);

        /// <summary>Seconds, e.g. "2 s" or "1.5 s".</summary>
        static string Secs(float s) => $"{Mathf.Max(0f, s):0.#} s";

        /// <summary>The shift penalty in words, e.g. "2.5 seconds".</summary>
        static string PenaltyText(MazeDifficulty d)
        {
            float p = MatchSettings.ShiftPenalty(d);
            return Mathf.Approximately(p, 1f) ? Loc.F($"{p:0.#} second") : Loc.F($"{p:0.#} seconds");
        }

        GUIStyle _countdownStyle, _tagStyle;

        static GUIStyle s_nameLine, s_titleLine;

        /// <summary>
        /// A player's name with their full title beside it (results, lobby, leaderboards), on one line:
        /// the title never wraps, and shrinks if it ever runs out of room. The longest titles are
        /// monthly placings such as "Harvest Moon Contender '26".
        /// </summary>
        static void NameWithTitle(Rect r, string name, string titleId, GUIStyle style)
        {
            PrepareNameStyles(style);
            string title = PlayerTitles.Text(titleId);
            int baseSize = style.fontSize > 0 ? style.fontSize : 14;
            if (title.Length == 0) { TextFit.Label(r, Loc.Keep(name), s_nameLine); return; }
            // The title gets its own room first (shrinking to make way for a long name, down to 8 px);
            // the name then has the rest of the row, never less than 45% of it, and is fitted into
            // that (smaller, then ending in "…"): neither ever runs under the other or is cut off.
            var titleText = new GUIContent(title);
            float nameFull = TextFit.Ready(s_nameLine).CalcSize(new GUIContent(name)).x;
            int size = Mathf.Max(10, Mathf.RoundToInt(baseSize * 0.75f));
            s_titleLine.fontSize = size;
            float titleW = TextFit.Ready(s_titleLine).CalcSize(titleText).x;
            while (size > 8 && nameFull + 8f + titleW > r.width) { s_titleLine.fontSize = --size; titleW = s_titleLine.CalcSize(titleText).x; }
            float nameW = Mathf.Min(nameFull + 2f, Mathf.Max(r.width * 0.45f, r.width - titleW - 8f));
            TextFit.Label(new Rect(r.x, r.y, nameW, r.height), Loc.Keep(name), s_nameLine);
            PlayerTitles.Draw(new Rect(r.x + nameW + 8f, r.y, r.width - nameW - 8f, r.height), titleId, s_titleLine);
        }

        /// <summary>
        /// The lobby's player rows (user's rule): the title on a small line above the name, so a long
        /// title never runs into the name. Both shrink to fit their line; no title: just the name, centred.
        /// </summary>
        static void NameUnderTitle(Rect r, string name, string titleId, GUIStyle style)
        {
            PrepareNameStyles(style);
            string title = PlayerTitles.Text(titleId);
            if (title.Length == 0) { TextFit.Label(r, Loc.Keep(name), s_nameLine); return; }
            float titleH = Mathf.Round(r.height * 0.46f);
            int baseSize = style.fontSize > 0 ? style.fontSize : 14;
            int size = Mathf.Max(11, baseSize - 2);   // (a little smaller than the name, still easy to read)
            s_titleLine.fontSize = size;
            while (size > 8 && s_titleLine.CalcSize(new GUIContent(title)).x > r.width) s_titleLine.fontSize = --size;
            PlayerTitles.Draw(new Rect(r.x, r.y + 2f, r.width, titleH), titleId, s_titleLine);
            TextFit.Label(new Rect(r.x, r.y + titleH - 2f, r.width, r.height - titleH), Loc.Keep(name), s_nameLine);
        }

        /// <summary>
        /// The small in-game lists (user's rule): a player's name with their title's ribbon beside it
        /// instead of the words (the full title shows on name tags, results and leaderboards). Bots keep
        /// their BOT title as text.
        /// </summary>
        static void NameWithRibbon(Rect r, string name, string titleId, GUIStyle style)
        {
            if (string.IsNullOrEmpty(titleId) || titleId == PlayerTitles.BotId || !PlayerTitles.TryGet(titleId, out _))
            {
                NameWithTitle(r, name, titleId, style);
                return;
            }
            PrepareNameStyles(style);
            float rh = Mathf.Min(13f, r.height * 0.45f), rw = rh * RibbonArt.W / RibbonArt.H;
            // A long name shrinks a little to leave room for the ribbon (and is clipped only past that).
            float room = r.width - rw - 8f;
            int size = s_nameLine.fontSize > 0 ? s_nameLine.fontSize : 14, min = Mathf.Max(10, size - 4);
            while (size > min && s_nameLine.CalcSize(new GUIContent(name)).x > room) s_nameLine.fontSize = --size;
            float nameW = Mathf.Min(s_nameLine.CalcSize(new GUIContent(name)).x, room);
            TextFit.Label(new Rect(r.x, r.y, nameW + 2f, r.height), Loc.Keep(name), s_nameLine);
            if (Event.current.type != EventType.Repaint) return;
            var rr = new Rect(r.x + nameW + 8f, r.center.y - rh / 2f, rw, rh);
            var old = GUI.color;
            GUI.color = new Color(0.02f, 0.02f, 0.03f, 1f);
            GUI.DrawTexture(new Rect(rr.x - 1f, rr.y - 1f, rr.width + 2f, rr.height + 2f), Texture2D.whiteTexture);
            GUI.color = old;
            RibbonArt.Draw(rr, titleId, -1);
        }

        static void PrepareNameStyles(GUIStyle style)
        {
            if (s_nameLine == null) { s_nameLine = new GUIStyle(style); s_titleLine = new GUIStyle(style); }
            Single(s_nameLine, style); Single(s_titleLine, style);
        }

        static void Single(GUIStyle s, GUIStyle from)
        {
            s.font = from.font; s.fontSize = from.fontSize; s.fontStyle = from.fontStyle; s.alignment = from.alignment;
            s.normal.textColor = from.normal.textColor; s.richText = from.richText;
            s.wordWrap = false; s.clipping = TextClipping.Clip;
        }


        void DrawMatchOverlay()
        {
            var s = Session;
            if (_countdownStyle == null)
            {
                _countdownStyle = new GUIStyle(_titleStyle) { fontSize = 150 };
                _tagStyle = new GUIStyle(_colHeader) { fontSize = 16, clipping = TextClipping.Overflow };
            }
            bool infected = s.Settings.IsInfected;
            if (s.State == SessionState.Results)
            {
                if (infected) DrawInfectedResults(); else if (s.Settings.IsCollapse) DrawCollapseResults(); else if (s.Settings.IsKing) DrawKingResults(); else if (s.Settings.IsHeist) DrawHeistResults(); else if (s.Settings.IsCoins) DrawCoinsResults();
                else if (s.Settings.IsPotato) DrawOutResults(Loc.T("HOT POTATO"), BombRed, Loc.T("Not a scratch on you."), Loc.T("The bomb got you"));
                else if (s.Settings.IsThinIce) DrawOutResults(Loc.T("THIN ICE"), IceBlue, Loc.T("Sure-footed to the end."), Loc.T("Through the ice"));
                else if (s.Settings.IsMinotaur) DrawMinotaurResults();
                else if (s.Settings.IsPropHunt) DrawPropHuntResults();
                else if (s.Settings.IsTrails) DrawTrailsResults();
                else DrawResults();
                DrawPartyBoard();
                if (Demo.On) DrawStoreCorner();
                return;
            }

            DrawNameTags();
            if (infected) DrawInfectedList(); else if (s.Settings.IsKing) DrawKingList(); else if (s.Settings.IsHeist) DrawHeistList(); else if (s.Settings.IsCoins) DrawCoinsList();
            else if (s.Settings.IsPotato) DrawOutList(Loc.T("HOT POTATO"), potato: true);
            else if (s.Settings.IsThinIce) DrawOutList(Loc.T("THIN ICE"), potato: false);
            else if (s.Settings.IsMinotaur) DrawMinotaurList();
            else if (s.Settings.IsPropHunt) DrawPropHuntList();
            else if (s.Settings.IsTrails) DrawTrailsList();
            else DrawRaceList();
            DrawPartyBanner();

            // 3-2-1, then GO! for a moment.
            if (!s.RaceStarted)
            {
                int n = Mathf.CeilToInt(s.RaceCountdown);
                _countdownStyle.normal.textColor = Gold;
                _countdownStyle.fontSize = n > 3 ? 80 : 150;
                TextFit.Label(new Rect(0, UiScale.H * 0.3f, UiScale.W, 200f), n > 3 ? Loc.T("GET READY") : n.ToString(), _countdownStyle);
            }
            else if (-s.RaceCountdown < 1.2f)
            {
                _countdownStyle.fontSize = 150;
                _countdownStyle.normal.textColor = new Color(0.45f, 1f, 0.55f, Mathf.Clamp01(1.2f + s.RaceCountdown) * 2f);
                TextFit.Label(new Rect(0, UiScale.H * 0.3f, UiScale.W, 200f), Loc.T("GO!"), _countdownStyle);
            }

            if (infected) { DrawInfectedHud(); return; }
            if (s.Settings.IsCollapse) DrawCollapseHud();
            if (s.Settings.IsKing) { DrawKingHud(); return; }
            if (s.Settings.IsHeist) { DrawHeistHud(); return; }
            if (s.Settings.IsCoins) { DrawCoinsHud(); return; }
            if (s.Settings.IsPotato) { DrawPotatoHud(); return; }
            if (s.Settings.IsThinIce) { DrawThinIceHud(); return; }
            if (s.Settings.IsMinotaur) { DrawMinotaurHud(); return; }
            if (s.Settings.IsPropHunt) { DrawPropHuntHud(); return; }
            if (s.Settings.IsTrails) { DrawTrailsHud(); return; }
            DrawFinishWindow();
            DrawAfkWarning();
            DrawForfeitButton();

            if (s.LocalFinished) DrawSpectateBar();
            if (_forfeitConfirm) DrawForfeitConfirm();
        }

        /// <summary>Once someone has finished: how long the rest have left (under the compass).</summary>
        void DrawFinishWindow()
        {
            float left = Session.FinishTimeLeft;
            if (left < 0f || Session.State != SessionState.Racing) return;
            var r = new Rect((UiScale.W - 420f) / 2f, 150f, 420f, 40f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.6f));
            _seedInfo.normal.textColor = left < 30f ? new Color(1f, 0.45f, 0.4f) : Gold;
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 20;
            TextFit.Label(r, Loc.F($"FINISH WITHIN  {(int)(left / 60f)}:{(int)left % 60:00}"), _seedInfo);
            _seedInfo.fontSize = oldSize;
        }

        /// <summary>After 30 s without moving: are you still there? (Out at 45 s.)</summary>
        void DrawAfkWarning()
        {
            var s = Session;
            float idle = s.IdleFor;
            if (idle < MultiplayerSession.AfkWarnAfter) return;
            int secs = Mathf.CeilToInt(MultiplayerSession.AfkOutAfter - idle);
            var r = new Rect((UiScale.W - 700f) / 2f, UiScale.H * 0.36f, 700f, 120f);
            UiLook.Panel(r, new Color(0f, 0f, 0f, 0.8f));
            _label.normal.textColor = new Color(1f, 0.45f, 0.4f);
            TextFit.Label(new Rect(r.x, r.y + 18f, r.width, 40f), Loc.T("STILL THERE?"), _label);
            _label.normal.textColor = Color.white;
            _seedInfo.normal.textColor = Color.white;
            TextFit.Label(new Rect(r.x, r.y + 64f, r.width, 30f), Loc.F($"Move, turn or shift to stay in the race  ·  out in {secs}s"), _seedInfo);
        }

        bool _forfeitConfirm;
        public bool ForfeitConfirmOpen => _forfeitConfirm;
        public void CloseForfeitConfirm() => _forfeitConfirm = false;

        /// <summary>Once half the players have finished: a FORFEIT button beside the map.</summary>
        void DrawForfeitButton()
        {
            var s = Session;
            if (!s.CanForfeit) { _forfeitConfirm = false; return; }
            if (world.hud == null || world.hud.FullMapOpen) return;
            var map = world.hud.MiniMapArea;
            if (map.width <= 0f) return;
            if (!_forfeitConfirm && PadNav.Button(new Rect(map.xMax + 12f, map.y, 170f, 52f), Loc.T("FORFEIT"), _midButton)) _forfeitConfirm = true;
        }

        /// <summary>Are you sure? Forfeiting puts you out (DNF, last place in ranked) and you spectate the rest.</summary>
        void DrawForfeitConfirm()
        {
            var win = MpWindow(600f, 290f);
            TextFit.Label(new Rect(win.x, win.y + 24f, win.width, 36f), Loc.T("FORFEIT THIS RACE?"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 66f, win.width - 40f, 50f),
                Session.Settings.ranked ? Loc.T("You'll be marked DNF, which counts as last place for your rating.\nYou can watch the rest of the race.")
                                        : Loc.T("You'll be marked DNF.\nYou can watch the rest of the race."), _seedInfo);
            float bw = 220f, by = win.y + 150f;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 60f), Loc.T("FORFEIT"), _bigButton)) { _forfeitConfirm = false; Session.Forfeit(); }
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 60f), Loc.T("KEEP RACING"), _bigButton)) _forfeitConfirm = false;
            TextFit.Label(new Rect(win.x, win.yMax - 40f, win.width, 24f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to keep racing"), _body);
            SwallowOutside(win);
        }

        /// <summary>Each visible opponent's name above their figure, in their colour.</summary>
        void DrawNameTags()
        {
            var cam = world.universes.viewCamera;
            if (cam == null || (world.hud != null && world.hud.FullMapOpen)) return; // not over the full map
            foreach (var p in Session.Players)
            {
                if (p.ghost == null || !p.ghost.gameObject.activeInHierarchy) continue;
                if (Session.PropHidesTag(p)) continue;   // (Prop Hunt: a hider's name would give them away)
                var sp = cam.WorldToScreenPoint(p.ghost.position + Vector3.up * 2.4f); // just above the tallest runner
                if (sp.z <= 0f) continue;
                var at = UiScale.FromScreen(sp);
                var r = new Rect(at.x - 120f, at.y - 24f, 240f, 24f);
                _tagStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                TextFit.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), Loc.Keep(p.name), _tagStyle);
                _tagStyle.normal.textColor = p.color;
                TextFit.Label(r, Loc.Keep(p.name), _tagStyle);
                // Infected: zombies are marked ZOMBIE above the name (instead of their title).
                if (Session.Settings.IsInfected && p.infected)
                {
                    int size = _tagStyle.fontSize;
                    _tagStyle.fontSize = 13;
                    var tr = new Rect(r.x, r.y - 17f, r.width, 18f);
                    _tagStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                    TextFit.Label(new Rect(tr.x + 1.5f, tr.y + 1.5f, tr.width, tr.height), Loc.T("ZOMBIE"), _tagStyle);
                    _tagStyle.normal.textColor = InfectedGreen;
                    TextFit.Label(tr, Loc.T("ZOMBIE"), _tagStyle);
                    _tagStyle.fontSize = size;
                    continue;
                }
                // Their title on a small line above the name (bots: BOT).
                string title = PlayerTitles.Text(p.title);
                if (title.Length > 0)
                {
                    int size = _tagStyle.fontSize;
                    _tagStyle.fontSize = 13;
                    var tr = new Rect(r.x, r.y - 17f, r.width, 18f);
                    _tagStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
                    TextFit.Label(new Rect(tr.x + 1.5f, tr.y + 1.5f, tr.width, tr.height), Loc.Keep(title), _tagStyle);
                    PlayerTitles.Draw(tr, p.title, _tagStyle);
                    _tagStyle.fontSize = size;
                }
            }
        }

        /// <summary>Left side: everyone in the race with their colour, and finish times as they come in.</summary>
        void DrawRaceList()
        {
            var list = Session.Standings();
            const float w = 350f, rowH = 30f; // (wide enough that a 32-letter Steam name fits, a little smaller, without being shortened)
            var box = new Rect(14f, UiScale.H * 0.42f, w, 36f + list.Count * rowH);
            UiLook.Panel(box, new Color(0f, 0f, 0f, 0.55f));
            TextFit.Label(new Rect(box.x, box.y + 4f, box.width, 26f), Loc.T("RACE"), _colHeader);
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                var r = new Rect(box.x + 10f, box.y + 34f + i * rowH, box.width - 20f, rowH);
                Dot(new Rect(r.x, r.center.y - 6f, 12f, 12f), p.color);
                _rowLabel.normal.textColor = p.isLocal ? Gold : Color.white;
                int old = _rowLabel.fontSize;
                _rowLabel.fontSize = 15;
                string state = p.finished ? RaceClock(p.score) : Loc.T(MultiplayerSession.OutReason(p));
                float stateW = TextFit.Wide(90f, state, _rowLabel, 6f, r.width * 0.45f);   // (the state column: as wide as its word in the language in use)
                NameWithRibbon(new Rect(r.x + 20f, r.y, r.width - 20f - stateW, r.height), p.isLocal ? Loc.F($"{p.name} (you)") : Loc.Keep(p.name), p.title, _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleRight;
                _rowLabel.normal.textColor = p.finished ? new Color(0.45f, 1f, 0.55f) : new Color(0.7f, 0.7f, 0.76f);
                TextFit.Label(new Rect(r.xMax - stateW, r.y, stateW, r.height), state, _rowLabel);
                _rowLabel.alignment = TextAnchor.MiddleLeft;
                _rowLabel.fontSize = old;
                RaceVoiceIcon(box, r, p);
            }
            _rowLabel.normal.textColor = Color.white;
        }

        /// <summary>After you finish: your result, and who you're watching (◀ ▶ or the turn keys switch).</summary>
        void DrawSpectateBar()
        {
            var s = Session;
            var me = s.Players.Find(p => p.isLocal);
            var bar = new Rect((UiScale.W - 820f) / 2f, UiScale.H - 170f, 820f, 140f);
            UiLook.Panel(bar, new Color(0f, 0f, 0f, 0.75f));
            if (me != null && me.finished)
            {
                _seedInfo.normal.textColor = new Color(0.45f, 1f, 0.55f);
                TextFit.Label(new Rect(bar.x, bar.y + 8f, bar.width, 30f),
                    Loc.F($"FINISHED   {RaceClock(me.time)}  +{Secs(me.score - me.time)}  =  {RaceClock(me.score)}"), _seedInfo);
            }
            else if (me != null && me.dnf)
            {
                _seedInfo.normal.textColor = new Color(1f, 0.5f, 0.42f);
                TextFit.Label(new Rect(bar.x, bar.y + 8f, bar.width, 30f), Loc.F($"OUT OF THE RACE  ·  {Loc.Upper(Loc.T(me.dnfReason))}"), _seedInfo);
            }
            var watched = s.Spectated;
            if (watched == null)
            {
                int left = s.Players.FindAll(p => !p.isLocal && !p.finished && !p.left && !p.dnf).Count;
                _seedInfo.normal.textColor = Grey;
                TextFit.Label(new Rect(bar.x, bar.y + 52f, bar.width, 40f), left > 0 ? Loc.F($"Waiting for {left} more to finish…") : Loc.T("Waiting for results…"), _seedInfo);
                return;
            }
            if (PadNav.Button(new Rect(bar.x + 30f, bar.y + 48f, 80f, 54f), "◀", _bigButton)) s.CycleSpectate(-1);
            if (PadNav.Button(new Rect(bar.xMax - 110f, bar.y + 48f, 80f, 54f), "▶", _bigButton)) s.CycleSpectate(1);
            _seedInfo.normal.textColor = watched.color;
            TextFit.Label(new Rect(bar.x + 120f, bar.y + 48f, bar.width - 240f, 30f), Loc.F($"Watching {watched.name}"), _seedInfo);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(bar.x + 120f, bar.y + 76f, bar.width - 240f, 26f), Loc.F($"in dimension {watched.dimension + 1}"), _seedInfo);
            TextFit.Label(new Rect(bar.x, bar.yMax - 32f, bar.width, 26f),
                Loc.F($"{KeyBindings.DisplayName(GameAction.TurnLeft)} / {KeyBindings.DisplayName(GameAction.TurnRight)} to switch player"), _body);
        }

        /// <summary>The leaderboard; after 5 seconds, Leave and Rematch appear below it.</summary>
        void DrawResults()
        {
            var s = Session;
            var list = s.Standings();
            bool ranked = s.Settings.ranked;
            float w = ranked ? 1160f : 900f;
            const float rowH = 46f;
            float h = 150f + list.Count * rowH + 120f + (s.BotCount > 0 ? 26f : 0f);
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.55f));
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            UiLook.Window(panel, new Color(0.06f, 0.06f, 0.09f, 0.98f));

            TextFit.Label(new Rect(panel.x, panel.y + 18f, panel.width, 36f), Loc.T("RACE RESULTS"), _label);
            _seedInfo.normal.textColor = Grey;
            long seed = world.CurrentSeedCode;
            TextFit.Label(new Rect(panel.x, panel.y + 54f, panel.width, 26f),
                s.Settings.IsArcade ? s.Settings.Describe()
                    : Loc.F($"{s.Settings.Describe()}   ·   Seed {seed / SeedCode.MazeNumberLimit} {seed % SeedCode.MazeNumberLimit:000000}"), _seedInfo);

            // Columns: place, player, score, time, extra shifts.
            float[] cx = { panel.x + 30f, panel.x + 100f, panel.x + 480f, panel.x + 620f, panel.x + 760f };
            float hy = panel.y + 92f;
            _colHeader.alignment = TextAnchor.MiddleLeft;
            TextFit.Label(new Rect(cx[0], hy, 60f, 24f), "#", _colHeader);
            TextFit.Label(new Rect(cx[1], hy, 300f, 24f), Loc.T("PLAYER"), _colHeader);
            TextFit.Label(new Rect(cx[2], hy, 130f, 24f), Loc.T("SCORE"), _colHeader);
            TextFit.Label(new Rect(cx[3], hy, 130f, 24f), Loc.T("TIME"), _colHeader);
            TextFit.Label(new Rect(cx[4], hy - 9f, 132f, 42f), Loc.T("EXTRA SHIFTS"), _colHeader);   // (room for two lines: the words run longer in some languages)
            float rx = panel.x + 900f; // ranked: the rating column
            if (ranked) TextFit.Label(new Rect(rx, hy, 240f, 24f), Loc.T("RATING"), _colHeader);
            _colHeader.alignment = TextAnchor.MiddleCenter;

            bool anyUnverified = false;
            int place = 0;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                float ry = hy + 30f + i * rowH;
                if (p.isLocal) Fill(new Rect(panel.x + 16f, ry, panel.width - 32f, rowH - 4f), new Color(1f, 0.82f, 0.25f, 0.1f));
                _rowLabel.normal.textColor = i == 0 && p.finished ? Gold : Color.white;
                TextFit.Label(new Rect(cx[0], ry, 60f, rowH - 4f), p.finished ? (++place).ToString() : "–", _rowLabel);
                Dot(new Rect(cx[1], ry + (rowH - 4f) / 2f - 7f, 14f, 14f), p.color);
                bool unverified = p.finished && !p.verified;
                anyUnverified |= unverified;
                NameWithTitle(new Rect(cx[1] + 24f, ry, 340f, rowH - 4f), (p.isLocal ? Loc.F($"{p.name} (you)") : p.name) + (unverified ? "  *" : ""), p.title, _rowLabel);
                if (p.finished)
                {
                    TextFit.Label(new Rect(cx[2], ry, 130f, rowH - 4f), RaceClock(p.score), _rowLabel);
                    _rowLabel.normal.textColor = new Color(0.8f, 0.8f, 0.86f);
                    TextFit.Label(new Rect(cx[3], ry, 130f, rowH - 4f), RaceClock(p.time), _rowLabel);
                    TextFit.Label(new Rect(cx[4], ry, 130f, rowH - 4f), p.extraShifts > 0 ? $"+{p.extraShifts}  (+{Secs(p.score - p.time)})" : "0", _rowLabel);
                }
                else
                {
                    _rowLabel.normal.textColor = new Color(0.6f, 0.6f, 0.66f);
                    string why = p.disconnected ? Loc.T("DNF  ·  disconnected") : p.left ? Loc.T("left the race")
                        : p.dnf ? Loc.F($"DNF  ·  {Loc.T(p.dnfReason)}") : Loc.T("did not finish");
                    TextFit.Label(new Rect(cx[2], ry, 420f, rowH - 4f), why, _rowLabel);
                }
                if (ranked && !float.IsNaN(p.newRating)) DrawRatingChange(new Rect(rx, ry, 250f, rowH - 4f), p.rating, p.newRating);
            }
            _rowLabel.normal.textColor = Color.white;

            float fy = hy + 30f + list.Count * rowH + 6f;
            _seedInfo.normal.textColor = Grey;
            int oldSize = _seedInfo.fontSize;
            _seedInfo.fontSize = 15;
            TextFit.Label(new Rect(panel.x + 20f, fy, panel.width - 40f, 24f),
                Loc.F($"Score = finish time + {PenaltyText(s.Settings.difficulty)} for each dimension shift over the minimum ({world.goal.minShifts}) on {Loc.T(s.Settings.difficulty.ToString())}.") +
                (anyUnverified ? "   " + Loc.T("* unverified run") : ""), _seedInfo);
            int botCount = s.BotCount;
            if (botCount > 0)
                TextFit.Label(new Rect(panel.x + 20f, fy + 22f, panel.width - 40f, 24f),
                    botCount == 1 ? Loc.F($"{botCount} bot filled empty places in this race. Your time still counts for your Personal Records.")
                                  : Loc.F($"{botCount} bots filled empty places in this race. Your time still counts for your Personal Records."), _seedInfo);
            _seedInfo.fontSize = oldSize;

            // Leave / Rematch, once the board has been up for 5 seconds.
            if (s.ResultsShownFor >= MultiplayerSession.ResultsButtonsDelay)
            {
                float bw = 240f, by = panel.yMax - 80f;
                if (PadNav.Button(new Rect(panel.center.x - bw - 12f, by, bw, 60f), Loc.T("LEAVE"), _bigButton)) s.Leave();
                if (PadNav.Button(new Rect(panel.center.x + 12f, by, bw, 60f), Loc.T("REMATCH"), _bigButton)) s.Rematch();
            }
        }

        /// <summary>A rating change: the new rank's emblem, then "1042 → 1061  +19" (green up, red down).</summary>
        void DrawRatingChange(Rect r, float before, float after)
        {
            int b = Mathf.RoundToInt(before), a = Mathf.RoundToInt(after), d = a - b;
            RankEmblems.DrawForRating(new Rect(r.x, r.y + 1f, r.height - 2f, r.height - 2f), after);
            _rowLabel.normal.textColor = new Color(0.8f, 0.8f, 0.86f);
            TextFit.Label(new Rect(r.x + r.height + 4f, r.y, 130f, r.height), $"{b} → {a}", _rowLabel);
            _rowLabel.normal.textColor = d > 0 ? new Color(0.45f, 1f, 0.55f) : d < 0 ? new Color(1f, 0.5f, 0.42f) : Grey;
            TextFit.Label(new Rect(r.x + r.height + 136f, r.y, 70f, r.height), d > 0 ? $"+{d}" : d.ToString(), _rowLabel);
            // A new rank reached (or lost) is called out.
            int rb = RankedRating.RankIndex(before), ra = RankedRating.RankIndex(after);
            if (ra != rb)
            {
                _colHeader.alignment = TextAnchor.MiddleLeft;
                _colHeader.normal.textColor = ra > rb ? Gold : new Color(1f, 0.5f, 0.42f);
                TextFit.Label(new Rect(r.x + r.height + 4f, r.y + r.height - 18f, 220f, 20f), (ra > rb ? "▲ " : "▼ ") + Loc.T(RankedRating.NameOf(after)), _colHeader);
                _colHeader.normal.textColor = Grey;
                _colHeader.alignment = TextAnchor.MiddleCenter;
            }
            _rowLabel.normal.textColor = Color.white;
        }

        /// <summary>The race's pause menu: the race keeps going, so just Continue or Leave match.</summary>
        void DrawMatchPause()
        {
            if (_finishTimerConfirm && Session.CanStartFinishTimer) { DrawFinishTimerConfirm(); return; }
            _finishTimerConfirm = false;

            // Private lobby host: one more button, to give everyone 60 s to finish.
            bool timerButton = Session.CanStartFinishTimer;
            float w = 460f, h = timerButton ? 410f : 330f;
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            UiLook.Panel(panel, new Color(0f, 0f, 0f, 0.82f));
            TextFit.Label(new Rect(panel.x, panel.y + 22, panel.width, 36), Loc.T("PAUSED"), _label);
            // (Solo arcade really stops, so no warning there: just a quiet note.)
            _seedInfo.normal.textColor = Session.Solo ? Grey : new Color(1f, 0.6f, 0.5f);
            TextFit.Label(new Rect(panel.x, panel.y + 56, panel.width, 26), Session.Solo ? Loc.T("Everything waits until you continue") : Loc.T("The race clock is still running!"), _seedInfo);
            float x = panel.x + 40f, bw = w - 80f, y = panel.y + 100f;
            if (PadNav.Button(new Rect(x, y, bw, 64f), Loc.T("CONTINUE"), _bigButton)) Continue();
            y += 80f;
            if (timerButton)
            {
                if (PadNav.Button(new Rect(x, y, bw, 64f), Loc.F($"{(int)MultiplayerSession.HostTimerSeconds}S FINISH TIMER"), _bigButton)) _finishTimerConfirm = true;
                y += 80f;
            }
            if (PadNav.Button(new Rect(x, y, bw, 64f), Loc.T("LEAVE MATCH"), _bigButton)) GoHome();
            TextFit.Label(new Rect(panel.x, panel.yMax - 50, panel.width, 30),
                Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to continue"), _body);
            DrawPauseVoice(panel); // who's talking, mute buttons and your microphone
        }

        bool _finishTimerConfirm;
        public bool FinishTimerConfirmOpen => _finishTimerConfirm;
        public void CloseFinishTimerConfirm() => _finishTimerConfirm = false;

        /// <summary>Host: are you sure? Everyone still racing gets 60 seconds, then a DNF.</summary>
        void DrawFinishTimerConfirm()
        {
            var win = MpWindow(640f, 290f);
            TextFit.Label(new Rect(win.x, win.y + 24f, win.width, 36f), Loc.T("START THE FINISH TIMER?"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 66f, win.width - 40f, 50f),
                Loc.F($"Everyone still racing gets {(int)MultiplayerSession.HostTimerSeconds} seconds to finish.\nAnyone who doesn't is marked DNF."), _seedInfo);
            float bw = 220f, by = win.y + 150f;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 60f), Loc.T("START"), _bigButton))
            {
                _finishTimerConfirm = false;
                Session.StartFinishTimer();
                Continue();
            }
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 60f), Loc.T("CANCEL"), _bigButton)) _finishTimerConfirm = false;
            TextFit.Label(new Rect(win.x, win.yMax - 40f, win.width, 24f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to cancel"), _body);
            SwallowOutside(win);
        }
    }
}
