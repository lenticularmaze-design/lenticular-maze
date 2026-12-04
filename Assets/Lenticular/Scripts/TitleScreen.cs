using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>Play modes, picked on the title screen. (Saved by number: add new modes at the end.)</summary>
    public enum GameMode { Normal, Challenge, Hardcore, Locked, LockedChallenge, LockedHardcore, HardcoreChallenge, LockedHardcoreChallenge }

    /// <summary>
    /// Each mode is a mix of three rule sets:
    /// Challenge - the mini map stays black until the clock starts (opening the full map starts it);
    ///   no restarting the maze; leaving to the title screen ends the run (no Resume).
    /// Hardcore - the maps show only each dimension's outline, no inner walls.
    /// Locked - a plasma field guards the goal; grab the key somewhere in the maze to lower it.
    /// Challenge and Hardcore also hide the seed until the maze is solved.
    /// </summary>
    public static class GameModes
    {
        /// <summary>The order the modes are listed in the Mode menu.</summary>
        public static readonly GameMode[] MenuOrder =
        {
            GameMode.Normal, GameMode.Challenge, GameMode.Hardcore, GameMode.HardcoreChallenge,
            GameMode.Locked, GameMode.LockedChallenge, GameMode.LockedHardcore, GameMode.LockedHardcoreChallenge,
        };

        /// <summary>Name shown in the menus: in English (whoever draws it translates it, with Loc.T).</summary>
        public static string Label(GameMode m) => m switch
        {
            GameMode.LockedChallenge => Loc.Mark("Locked Challenge"),
            GameMode.LockedHardcore => Loc.Mark("Locked Hardcore"),
            GameMode.HardcoreChallenge => Loc.Mark("Hardcore Challenge"),
            GameMode.LockedHardcoreChallenge => Loc.Mark("Locked Hardcore Challenge"),
            _ => m.ToString(),
        };

        // (The names Label gives straight from the enum, for the translation table.)
        internal static readonly string[] LabelNamesForTable = { Loc.Mark("Normal"), Loc.Mark("Challenge"), Loc.Mark("Hardcore"), Loc.Mark("Locked") };

        public static bool HasChallengeRules(GameMode m) =>
            m == GameMode.Challenge || m == GameMode.LockedChallenge || m == GameMode.HardcoreChallenge || m == GameMode.LockedHardcoreChallenge;

        public static bool HasHardcoreRules(GameMode m) =>
            m == GameMode.Hardcore || m == GameMode.LockedHardcore || m == GameMode.HardcoreChallenge || m == GameMode.LockedHardcoreChallenge;

        public static bool HasLockedRules(GameMode m) =>
            m == GameMode.Locked || m == GameMode.LockedChallenge || m == GameMode.LockedHardcore || m == GameMode.LockedHardcoreChallenge;

        /// <summary>Is the seed hidden until the maze is solved?</summary>
        public static bool HidesSeed(GameMode m) => HasChallengeRules(m) || HasHardcoreRules(m);
    }

    /// <summary>
    /// The title screen: the LENTICULAR title, new-game settings (maze size and difficulty),
    /// START (builds a maze with those settings), CONTROLS (rebind every action) and SKINS
    /// (placeholder). Shown when the game starts; the Title key (Esc by default) brings it back
    /// mid-game, with RESUME to carry on (the run clock is paused meanwhile).
    /// Behind it, the camera slowly circles the maze; on first launch it also flips through
    /// the universes with the lenticular effect. While it's open, the HUD and game keys pause.
    /// </summary>
    [DefaultExecutionOrder(200)] // after MazeWorld has built the background maze
    public partial class TitleScreen : MonoBehaviour
    {
        public MazeWorld world;
        public ThirdPersonCamera followCamera;

        [Tooltip("Seconds between dimension flips in the title background.")]
        public float showcaseInterval = 3f;
        [Tooltip("Degrees per second the title camera circles the maze.")]
        public float orbitSpeed = 6f;

        /// <summary>True while the title screen (or one of its windows) is showing.</summary>
        public static bool IsOpen { get; private set; }

        /// <summary>True while the in-game pause menu is showing (time is stopped).</summary>
        public static bool Paused { get; private set; }

        /// <summary>True when game keys should be ignored: title screen or pause menu open.</summary>
        public static bool Blocking => IsOpen || Paused;

        /// <summary>The pause menu opened / closed back into the game / closed by going Home (raised immediately).</summary>
        public static event Action GamePaused, GameResumed, PausedToHome;

        enum Page { Title, Controls, Skins, Challenges }

        Page _page = Page.Title;
        MazeSizeOption _size;
        MazeDifficulty _difficulty;
        bool _gameInProgress;   // a maze has been started from this screen
        bool _canResume;        // opened from a game in progress
        float _orbitAngle = 35f;
        float _nextFlip;
        int _flipIndex;
        bool _enterWasDown;
        int _ignoreKeysUntilFrame;

        // Rebinding: the action/slot waiting for its next input.
        GameAction? _recordAction;
        int _recordSlot;
        IDisposable _recordHandle;

        GUIStyle _titleStyle, _tagline, _label, _button, _selected, _bigButton, _midButton, _body, _rowLabel, _bindBox, _bindBoxActive, _colHeader;

        const string SizeKey = "Lenticular.Size";
        const string DifficultyKey = "Lenticular.Difficulty";
        const string ShapeKey = "Lenticular.Shape";
        const string ModeKey = "Lenticular.Mode";
        const string SoloArcadeKey = "Lenticular.SoloArcade"; // the MODE menu's arcade pick (None = a maze mode)
        MazeShape _shape;
        GameMode _mode;
        ArcadeMode _soloArcade; // an arcade mode picked on the MODE menu: played solo, the lobby full of bots

        /// <summary>The play mode chosen on the title screen (saved).</summary>
        public GameMode SelectedMode => _mode;

        // Static state survives Play mode when domain reload is off; start each session closed.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            IsOpen = false;
            Paused = false;
            GamePaused = GameResumed = PausedToHome = null;
            s_rankedChoice = s_arcadeRankedChoice = false;
        }

        void Start()
        {
            Time.timeScale = 1f;
            _size = (MazeSizeOption)PlayerPrefs.GetInt(SizeKey, (int)world.startSize);
            _difficulty = (MazeDifficulty)PlayerPrefs.GetInt(DifficultyKey, (int)world.startDifficulty);
            if (!Enum.IsDefined(typeof(MazeSizeOption), _size)) _size = MazeSizeOption.Medium;
            if (!Enum.IsDefined(typeof(MazeDifficulty), _difficulty)) _difficulty = MazeDifficulty.Normal;
            _shape = (MazeShape)PlayerPrefs.GetInt(ShapeKey, (int)MazeShape.Square);
            if (!Enum.IsDefined(typeof(MazeShape), _shape)) _shape = MazeShape.Square;
            _mode = (GameMode)PlayerPrefs.GetInt(ModeKey, (int)GameMode.Normal);
            if (!Enum.IsDefined(typeof(GameMode), _mode)) _mode = GameMode.Normal;
            _soloArcade = WebEdition.On ? ArcadeMode.None : (ArcadeMode)PlayerPrefs.GetInt(SoloArcadeKey, 0);   // (the web: no arcade)
            if (Array.IndexOf(MatchSettings.ArcadeModes, _soloArcade) < 0) _soloArcade = ArcadeMode.None;
            LimitToDemo();
            Open();
            SetUpSettings(); // mute setting; the tutorial on the first launch
        }

        void OnDisable() => StopRecording();

        public void Open()
        {
            Paused = false;
            Time.timeScale = 1f;
            IsOpen = true;
            _page = Page.Title;
            _canResume = _gameInProgress;
            if (world.MenuOpen) world.SetMenu(false);
            world.SetControls(false);
            if (world.hud != null && world.hud.FullMapOpen) world.hud.ToggleFullMap();
            if (followCamera != null) followCamera.enabled = false;
            _nextFlip = Time.time + showcaseInterval;
            try { Accolades.Refresh(); } catch (Exception e) { Debug.LogException(e); } // (dates any newly earned titles)
        }

        /// <summary>Close the title screen as playing does (HitchTest: the hidden frame recorder).</summary>
        internal void CloseForTest() => Close();

        void Close()
        {
            StopRecording();
            _openDropdown = -1;
            _seedWindow = false;
            _recentSeedsOpen = false;
            _quitWindow = false;
            _settingsOpen = false;
            _helpWindow = false;
            if (_gameSettingsWindow) CloseGameSettings();
            CloseMultiplayerWindows();
            CloseLeaderboards();
            HideRunnerPreviews();
            IsOpen = false;
            if (followCamera != null) followCamera.enabled = true;
            world.SetControls(true);
        }

        /// <summary>Build a maze with the chosen settings and start playing.</summary>
        public void StartGame()
        {
            if (_soloArcade != ArcadeMode.None && MultiplayerSession.Instance != null)
            {
                // An arcade mode, solo: the round starts with bots in every other place.
                PlayerPrefs.SetInt(SoloArcadeKey, (int)_soloArcade);
                PlayerPrefs.Save();
                MultiplayerSession.Instance.StartSolo(_soloArcade);
                return;
            }
            if (!Demo.MazeAllowed) return; // (the demo: today's new random mazes are used up; the line under the panel says so)
            PlayerPrefs.SetInt(SizeKey, (int)_size);
            PlayerPrefs.SetInt(DifficultyKey, (int)_difficulty);
            PlayerPrefs.SetInt(ShapeKey, (int)_shape);
            PlayerPrefs.SetInt(ModeKey, (int)_mode);
            PlayerPrefs.Save();

            world.CurrentMode = _mode; // the mode this run is played in
            if (world.Generate(_size, _difficulty, MazeWorld.NewSeed(), _shape)) Demo.CountMaze();
            _gameInProgress = true;
            Close();
        }

        /// <summary>Back to the maze in progress, exactly where it was.</summary>
        public void Resume()
        {
            if (_canResume) Close();
        }

        // ---------------- Pause menu ----------------

        /// <summary>Stop time and ask "Leave this maze?" (solo; matches and the tutorial have their own menu).</summary>
        public void Pause()
        {
            if (IsOpen || Paused) return;
            Paused = true;
            // An online race can't stop for one player, and Challenge rules don't stop either:
            // the menu opens but the clock keeps running. Solo arcade (just you and bots) does stop.
            var mp = MultiplayerSession.Instance;
            bool solo = MultiplayerSession.InMatch && mp.Solo;
            Time.timeScale = (MultiplayerSession.InMatch && !solo) || GameModes.HasChallengeRules(world.CurrentMode) ? 1f : 0f;
            if (solo) mp.SetSoloPaused(true);
            world.SetControls(false);
            GamePaused?.Invoke();
        }

        /// <summary>Carry on exactly where you were.</summary>
        public void Continue()
        {
            if (!Paused) return;
            Paused = false;
            Time.timeScale = 1f;
            // Online: controls only while actually racing (not before GO, not after finishing).
            var mp = MultiplayerSession.Instance;
            if (mp != null) mp.SetSoloPaused(false);
            bool racing = !MultiplayerSession.InMatch || (mp.State == SessionState.Racing && mp.RaceStarted && !mp.LocalFinished);
            world.SetControls(racing);
            GameResumed?.Invoke();
        }

        /// <summary>Start this same maze again from the start pad (clock and shifts reset). Not in Challenge modes.</summary>
        public void RestartLevel()
        {
            if (GameModes.HasChallengeRules(world.CurrentMode)) return;
            Continue();
            world.goal.Restart();
        }

        /// <summary>Leave the run and go to the title screen (where Resume can bring you back).</summary>
        public void GoHome()
        {
            // Online race: Home means leaving the match (Leave brings the title back).
            if (MultiplayerSession.InMatch)
            {
                bool paused = Paused;
                Paused = false;
                Time.timeScale = 1f;
                MultiplayerSession.Instance?.SetSoloPaused(false);
                MultiplayerSession.Instance.Leave();
                if (paused) PausedToHome?.Invoke();
                return;
            }
            bool wasPaused = Paused;
            Paused = false;
            Time.timeScale = 1f;
            // Challenge and Hardcore (seed hidden): leaving the maze ends the run, so there's nothing to resume.
            if (LeavingLosesMaze || GameModes.HasChallengeRules(world.CurrentMode)) _gameInProgress = false;
            Open();
            if (world.SecretSeed) _page = Page.Challenges; // a Daily or Monthly run: back to the challenges
            if (wasPaused) PausedToHome?.Invoke();
        }

        public void ShowTitle() { StopRecording(); _page = Page.Title; _openDropdown = -1; _seedWindow = false; _quitWindow = false; _paletteWindow = false; _allTitlesWindow = false; CloseMultiplayerWindows(); CloseLeaderboards(); HideRunnerPreviews(); }
        public void ShowControls() { _page = Page.Controls; _openDropdown = -1; _seedWindow = false; CloseMultiplayerWindows(); HideRunnerPreviews(); }
        public void ShowSkins() { StopRecording(); _page = Page.Skins; _openDropdown = -1; _seedWindow = false; _paletteWindow = false; _allTitlesWindow = false; CloseMultiplayerWindows(); ShowChosenRows(); }

        void HideRunnerPreviews()
        {
            if (_runnerStage != null) _runnerStage.SetVisible(false);
        }

        /// <summary>
        /// The mouse pointer is hidden while you play (a solo run or a multiplayer match), the way it is for a
        /// controller: it goes the moment play starts and whenever a key is pressed; moving the mouse (or clicking)
        /// brings it back until the next key, or until the mouse has lain still a few seconds. It always shows for the
        /// home screen, the pause menu, the forfeit question, the results, a replay, the new-maze menu, the tutorial
        /// and any error.
        /// </summary>
        const float CursorIdleSeconds = 5f;
        Vector2 _lastMousePos;
        float _mouseMovedAt;
        bool _pointerWanted;   // (the mouse was moved in play, and no key pressed since)

        void UpdateMatchCursor()
        {
            var mouse = Mouse.current;
            if (mouse != null)
            {
                var pos = mouse.position.ReadValue();
                // (Free look: the mouse turns the view, so moving it never brings the pointer back.)
                if (ThirdPersonCamera.FreeLookOn) _lastMousePos = pos;
                else if ((pos - _lastMousePos).sqrMagnitude > 0.25f || mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
                {
                    _lastMousePos = pos;
                    _mouseMovedAt = Time.unscaledTime;
                    _pointerWanted = true;
                }
            }
            var kb = Keyboard.current;
            if (kb != null && kb.anyKey.wasPressedThisFrame) _pointerWanted = false;   // (playing with the keys: the pointer goes)
            var s = MultiplayerSession.Instance;
            bool menus = IsOpen || Paused || _forfeitConfirm || ReportShowing || MultiplayerSession.ShowingError || ReplayViewer.Active
                || Tutorial.Active || (world != null && world.MenuOpen);
            bool playing = !menus && (!MultiplayerSession.InMatch || (s != null && s.State == SessionState.Racing));
            if (!playing) _pointerWanted = false;   // (so it's gone the moment play starts)
            else if (_pointerWanted && Time.unscaledTime - _mouseMovedAt >= CursorIdleSeconds) _pointerWanted = false;
            bool hide = (playing && !_pointerWanted)
                || (PadInput.UsingGamepad && !PadHost.PointerMode); // (a controller: no pointer, unless its left stick is moving one)
            if (Cursor.visible == hide) Cursor.visible = !hide;
            // Free look: the hidden pointer is held in the window, so it can't wander off and click something else.
            var lockWanted = playing && hide && ThirdPersonCamera.FreeLookOn ? CursorLockMode.Locked : CursorLockMode.None;
            if (Cursor.lockState != lockWanted) Cursor.lockState = lockWanted;
        }

        void Update()
        {
            var kb = Keyboard.current;
            bool enter = kb != null && (kb.enterKey.isPressed || kb.numpadEnterKey.isPressed);
            bool enterPressed = enter && !_enterWasDown;
            _enterWasDown = enter;

            if (LoadingSplash.Showing) { _enterWasDown = enter; return; } // (the studio splash is up: no keys yet)
            CheckMonthlyPlacings(); // a finished month's placing title, fetched from Steam
            SettingsReturnCheck();  // (controller: back out of a settings-menu window onto its button)
            UpdateMatchCursor();
            bool keysIgnored = _recordAction.HasValue || Time.frameCount <= _ignoreKeysUntilFrame || OnScreenKeyboard.JustClosed; // (the on-screen keyboard takes Esc and Enter)
            if (OnScreenKeyboard.JustClosed) enterPressed = false;
            bool backPressed = !keysIgnored && KeyBindings.WasPressed(GameAction.TitleScreen);

            if (!IsOpen)
            {
                if (ReplayViewer.Active) return;   // (watching a replay: the viewer has its own keys, Esc / B leave it)
                if (!keysIgnored && !Paused) NewMazeKeys(enterPressed); // (Space on a solved maze; Enter in the New Maze window)
                // In game: the Pause key (Esc by default) closes an open menu/map first,
                // otherwise opens the pause menu; pressed again, it continues.
                if (!backPressed) return;
                if (ReportBack()) return; // Esc in the report window: never mind
                if (MultiplayerSession.InMatch && MultiplayerSession.Instance.State == SessionState.Results) return; // the leaderboard has its own buttons
                if (_forfeitConfirm) { _forfeitConfirm = false; return; } // Esc in the forfeit window: keep racing
                if (_finishTimerConfirm) { _finishTimerConfirm = false; return; } // Esc in the finish-timer window: back to the pause menu
                if (Paused) Continue();
                else if (world.MenuOpen) { if (_nmDrop >= 0) _nmDrop = -1; else world.SetMenu(false); }
                else if (world.hud != null && world.hud.FullMapOpen) world.hud.ToggleFullMap();
                else Pause();
                return;
            }

            if (keysIgnored) return;
            if (backPressed)
            {
                if (_awardMonth >= 0) CloseAwardWindow();                           // Esc closes the monthly results,
                else if (_helpWindow) _helpWindow = false;                          // the help window,
                else if (PadLayoutBack()) { }                                       // the controller layout (its list first),
                else if (_gameSettingsWindow) GameSettingsBack();                   // Gameplay Settings (a display question first),
                else if (_challengeConfirm >= 0) _challengeConfirm = -1;            // the "use a try?" window,
                else if (LanguageBack()) { }                                        // the language list (back on the menu's Language item),
                else if (_settingsOpen) { _settingsOpen = false; PadNav.FocusNear(ToScreenRect(SettingsButton)); } // the settings menu (back on its button),
                else if (_quitWindow) _quitWindow = false;                          // Esc in the quit window goes back,
                else if (_paletteWindow) RejectPalette();                           // closes the Customize window unchanged,
                else if (_allTitlesWindow) _allTitlesWindow = false;                // the All Titles window,
                else if (_titleListOpen) _titleListOpen = false;                    // the title list,
                else if (LeaderboardBack()) { }                                     // backs out of the leaderboards,
                else if (MultiplayerBack()) { }                                     // backs out of the multiplayer windows / lobby,
                else if (_seedWindow && _recentSeedsOpen) CloseRecentSeeds();       // the Recent Seeds list (back to Load Seed),
                else if (_seedWindow && _seedOpenDropdown >= 0) _seedOpenDropdown = -1; // a menu in the seed window,
                else if (_seedWindow) CloseSeedWindow();                            // then aborts the window
                else if (_openDropdown >= 0) _openDropdown = -1; // then closes an open drop-down
                else if (_page != Page.Title) ShowTitle();
                else if (!WebEdition.On) _quitWindow = true;     // on the home page itself: Quit game? window (not on the web: a page can't quit)
            }
            else if (enterPressed && _page == Page.Title)
            {
                if (_awardMonth >= 0) CloseAwardWindow();           // (Enter is OK on the monthly results)
                else if (_quitWindow || _helpWindow || _settingsOpen || _gameSettingsWindow) { } // (Enter never quits by accident, nor starts a game behind the help)
                else if (AnyLeaderboardWindow) LeaderboardEnter(); // (runs a search in the search window)
                else if (_seedWindow) { if (!_recentSeedsOpen) LoadSeed(); } // Enter loads the typed seed (if it's valid; not from the Recent Seeds list)
                else if (AnyMultiplayerWindow) MultiplayerEnter(); // (search / create / join in the multiplayer windows)
                else StartGame();
            }
        }

        void LateUpdate()
        {
            if (!IsOpen) return;

            // Background: circle the maze from above.
            var cam = world.universes.viewCamera;
            var maze = world.universes.CurrentUniverse.maze;
            if (cam != null && maze != null)
            {
                float extent = maze.size * maze.cellSize;
                _orbitAngle += orbitSpeed * Time.deltaTime;
                float a = _orbitAngle * Mathf.Deg2Rad;
                float radius = extent * 0.85f;
                cam.transform.position = new Vector3(Mathf.Sin(a) * radius, extent * 0.75f + 6f, Mathf.Cos(a) * radius);
                cam.transform.LookAt(Vector3.zero);
            }

            // On first launch, flip through the universes with the lenticular effect.
            // (Not when paused mid-game, so the run is left exactly as it was.)
            if (!_canResume && Time.time >= _nextFlip)
            {
                _nextFlip = Time.time + showcaseInterval;
                _flipIndex = (_flipIndex + 1) % world.universes.ActiveCount;
                world.mover.ShiftTo(_flipIndex);
            }
        }

        // ---------------- Drawing ----------------

        void OnGUI() => PadNav.Run(this, DrawGui); // (controller navigation: see PadNav)

        void DrawGui()
        {
            UiScale.Begin();
            if (!IsOpen)
            {
                bool demoSolved = Demo.On && world != null && world.goal.Solved && !Tutorial.Active && !ReplayViewer.Active;
                bool newMaze = world != null && world.MenuOpen && !Paused;
                if (!newMaze) _nmWasOpen = false;
                if (!Paused && !MultiplayerSession.InMatch && !MultiplayerSession.ShowingError && !demoSolved && !newMaze) return;
                InitStyles();
                GUI.depth = -20;
                if (demoSolved && !Paused && !MultiplayerSession.InMatch && !world.MenuOpen && !world.hud.FullMapShowing) DrawStoreCorner();
                // Nothing is ever drawn over the full-screen map (whatever the mode).
                bool fullMap = world != null && world.hud != null && world.hud.FullMapShowing && !Paused;
                // Reporting a player: the report window is on top, so nothing under it takes clicks.
                bool reporting = ReportShowing && MultiplayerSession.InMatch && !fullMap;
                if (reporting) GUI.enabled = false;
                if (MultiplayerSession.InMatch && !fullMap) DrawMatchOverlay(); // 3-2-1, name tags, spectating, leaderboard
                if (Paused) DrawPause();
                if (newMaze) { DrawNewMazeWindow(); _nmWasOpen = true; }
                GUI.enabled = true;
                if (reporting) DrawReportWindow();
                if (!fullMap) DrawMultiplayerError();
                return;
            }
            InitStyles();
            GUI.depth = -20;

            UiLook.Backdrop(0.55f);

            float titleTop = Mathf.Max(12f, UiScale.H * 0.06f);
            DrawTitle(new Rect(0, titleTop, UiScale.W, 150));
            float contentTop = titleTop + 190f;

            // Steam connection status, bottom-left. Click it to reconnect (or refresh the name). (Not on the web: no Steam there.)
            _body.alignment = TextAnchor.LowerLeft;
            _body.fontSize = 18;
            if (!WebEdition.On) {
            string steamText = SteamService.Ready ? Loc.F($"Steam: signed in as {SteamService.PlayerName}")
                : Time.unscaledTime < _steamRetryShownUntil ? Loc.T("Steam: still offline. Is Steam open and signed in? (click to retry)")
                : Loc.T("Steam: offline (click to reconnect)");
            var steamSize = _body.CalcSize(new GUIContent(steamText));
            var steamRect = new Rect(16, UiScale.H - 44, steamSize.x + 8f, 32);
            bool windowOver = _seedWindow || AnyMultiplayerWindow || _quitWindow || AnyLeaderboardWindow || _helpWindow || _settingsOpen || _gameSettingsWindow;
            bool steamHover = steamRect.Contains(Event.current.mousePosition) && !windowOver;
            _body.normal.textColor = steamHover ? Color.white : SteamService.Ready ? new Color(0.55f, 0.85f, 1f) : new Color(0.7f, 0.7f, 0.75f);
            TextFit.Label(steamRect, steamText, _body);
            if (steamHover) Fill(new Rect(steamRect.x, steamRect.yMax - 2f, steamSize.x, UiScale.Hair(1f)), Color.white);
            if (steamHover && Event.current.type == EventType.MouseDown && Event.current.button == 0)
            {
                Event.current.Use();
                if (!SteamService.Reconnect()) _steamRetryShownUntil = Time.unscaledTime + 4f;
            }
            }
            // Game version, bottom-right (for bug reports).
            _body.alignment = TextAnchor.LowerRight;
            _body.normal.textColor = new Color(0.7f, 0.7f, 0.75f);
            TextFit.Label(new Rect(UiScale.W - 216f, UiScale.H - 44f, 200f, 32f), Loc.Keep(WebEdition.On ? $"v{Application.version}  WEB" : Demo.On ? $"v{Application.version}  DEMO" : TestBuild.On ? $"v{Application.version}  TEST BUILD" : $"v{Application.version}"), _body);
            _body.fontSize = 14;
            _body.alignment = TextAnchor.MiddleCenter;
            _body.normal.textColor = new Color(0.85f, 0.85f, 0.9f);

            // Settings menu, top left of the home page: always usable, even with a window open (e.g.
            // Gameplay Settings from a private lobby). Drawn before the page so it takes its clicks
            // first (a window under it would swallow them), then painted again on top (below).
            bool menuHere = _page == Page.Title;
            if (menuHere) DrawSettingsMenu(enabled: true);

            // A window opened from the menu (Gameplay Settings, Help, Credits, the controller layout)
            // sits over whatever was open: what's under it ignores clicks.
            bool menuWindow = _helpWindow || _gameSettingsWindow || _padLayoutWindow;
            var wasEnabled = GUI.enabled;
            if (menuWindow) GUI.enabled = false;
            // Under a menu window everything is only painted: it never sees a click or a key. (Turning the GUI
            // off isn't enough: some windows switch their own buttons back on, or swallow clicks outside
            // themselves, and with the online play window open Gameplay Settings couldn't be used at all.)
            if (!menuWindow || Event.current.type == EventType.Repaint)
                switch (_page)
                {
                    case Page.Title: DrawMain(contentTop); break;
                    case Page.Controls: DrawControls(contentTop); break;
                    case Page.Challenges: DrawChallenges(contentTop); break;
                    default: DrawSkins(contentTop); break;
                }
            GUI.enabled = wasEnabled;
            if (_helpWindow) DrawHelpWindow();
            if (_gameSettingsWindow) DrawGameSettingsWindow();
            if (_padLayoutWindow) DrawPadLayoutWindow();
            if (_awardMonth >= 0) DrawAwardWindow(); // a finished month's placing (and title)
            if (menuHere) DrawSettingsMenuOnTop();
            DrawMultiplayerError();
        }

        void DrawPause()
        {
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0.02f, 0.02f, 0.05f, 0.6f));
            if (MultiplayerSession.InMatch) { DrawMatchPause(); return; }
            if (Tutorial.Active) { DrawTutorialPause(); return; }
            DrawLeaveCheck(); // (solo: "Leave this maze?" in place of the old pause menu: see TitleScreenNewMaze)
        }

        /// <summary>The title as one coloured layer per dimension, drifting apart and back like a lenticular print.</summary>
        void DrawTitle(Rect r)
        {
            const string title = "LENTICULAR";
            var u = world.universes.universes;
            int count = Mathf.Min(world.DimensionCount, u.Length); // follows the dimensions slider
            float spread = 4f + 3f * Mathf.Sin(Time.unscaledTime * 0.8f);

            for (int i = 0; i < count; i++)
            {
                // Spread the layers evenly around a circle, so any number of dimensions works.
                float angle = Mathf.PI * 2f * i / count + Mathf.PI * 0.25f;
                var o = new Vector2(Mathf.Cos(angle), -Mathf.Sin(angle)) * spread * 1.41f;
                var c = u[i].color;
                _titleStyle.normal.textColor = new Color(c.r, c.g, c.b, 0.85f);
                TextFit.Label(new Rect(r.x + o.x, r.y + o.y, r.width, r.height), Loc.Keep(title), _titleStyle);
            }
            _titleStyle.normal.textColor = new Color(1f, 0.98f, 0.94f, 1f);
            TextFit.Label(r, Loc.Keep(title), _titleStyle);

            TextFit.Label(new Rect(r.x, r.yMax - 6, r.width, 30), Loc.T("Parallel dimensions.  One maze.  Shift to find the way through."), _tagline);
        }

        void DrawMain(float top)
        {
            // (Wide enough that APPEARANCE fits its button, and LEADERBOARDS its heading, at the full text size.)
            float panelW = Mathf.Min(880f, UiScale.W - 40f);
            float x0 = (UiScale.W - panelW) / 2f;
            float y = top;
            float panelH = _canResume ? 384f : 306f;
            UiLook.Panel(new Rect(x0 - 20, y - 16, panelW + 40, panelH), new Color(0f, 0f, 0f, 0.7f));

            // Settings: drop-down menus on a 4-column grid. Row 1: size, difficulty, dimensions, shape.
            // Row 2: mode, with the other three spots kept free for more menus or buttons.
            var menus = BuildMenus();
            const int columns = 4;
            const float rowStep = 96f;
            float mw = (panelW - (columns - 1) * 12f) / columns;
            var headers = new Rect[menus.Length];
            for (int i = 0; i < menus.Length; i++)
                headers[i] = new Rect(x0 + (i % columns) * (mw + 12f), y + (i / columns) * rowStep + 30f, mw, 48f);

            // Clicks go to the menus first, so an open list takes the click before anything under it.
            var e = Event.current;
            // While a window (load seed, multiplayer) is open, everything behind it is inactive.
            bool windowOpen = _seedWindow || AnyMultiplayerWindow || _quitWindow || AnyLeaderboardWindow || _helpWindow || _settingsOpen || _gameSettingsWindow || _awardMonth >= 0;
            if (windowOpen) GUI.enabled = false;
            if (!windowOpen && e.type == EventType.MouseDown && e.button == 0 && DropdownClick(e.mousePosition, menus, headers)) e.Use();

            // Row 2, beside MODE: the box that opens the load-seed window.
            var seedBox = new Rect(x0 + (mw + 12f), y + rowStep + 30f, mw, 48f);
            TextFit.Label(new Rect(seedBox.x - 6f, seedBox.y - 30f, seedBox.width + 12f, 26), Demo.On ? Loc.T("DEMO MAZES") : Loc.T("SEED"), _label);
            // (Greyed out for a solo arcade mode: its rounds roll their own maps.)
            bool seedWasEnabled = GUI.enabled;
            bool soloArcade = _soloArcade != ArcadeMode.None && !Demo.On; // (the demo's mazes have nothing to do with the mode picked)
            if (soloArcade) { GUI.enabled = false; UiLook.Back(seedBox, _dropHeader); }
            else if (PadNav.Button(seedBox, GUIContent.none, _dropHeader)) { if (Demo.On) OpenDemoMazes(); else OpenSeedWindow(); }
            _dropText.normal.textColor = soloArcade ? new Color(0.55f, 0.55f, 0.58f) : Gold;
            TextFit.Label(new Rect(seedBox.x + 12f, seedBox.y, seedBox.width - 20f, seedBox.height), soloArcade ? Loc.T("Random") : Demo.On ? Loc.T("Pick a maze…") : Loc.T("Load seed…"), _dropText);
            GUI.enabled = seedWasEnabled;

            // Row 2, beside SEED: the box that opens the multiplayer window. (One spot left free after it.) (Not on the web.)
            if (!WebEdition.On) {
            var mpBox = new Rect(x0 + 2f * (mw + 12f), y + rowStep + 30f, mw, 48f);
            TextFit.Label(new Rect(mpBox.x - 6f, mpBox.y - 30f, mpBox.width + 12f, 26), Loc.T("MULTIPLAYER"), _label);
            if (PadNav.Button(mpBox, GUIContent.none, _dropHeader)) { if (Demo.Released) Demo.OpenStore(); else OpenMultiplayerWindow(); }
            _dropText.normal.textColor = Gold;
            TextFit.Label(new Rect(mpBox.x + 12f, mpBox.y, mpBox.width - 20f, mpBox.height), Demo.Released ? Loc.T("In the full game…") : Loc.T("Play online…"), _dropText);

            // Row 2, beside MULTIPLAYER: the global leaderboards.
            var lbBox = new Rect(x0 + 3f * (mw + 12f), y + rowStep + 30f, mw, 48f);
            // (A long heading: shrink it to fit one line.)
            int labelSize = _label.fontSize;
            var lbHead = new GUIContent(Demo.On ? Loc.T("FULL GAME") : Loc.T("LEADERBOARDS"));
            while (_label.fontSize > 12 && _label.CalcSize(lbHead).x > lbBox.width + 10f) _label.fontSize--;
            TextFit.Label(new Rect(lbBox.x - 6f, lbBox.y - 30f, lbBox.width + 12f, 26), lbHead, _label);
            _label.fontSize = labelSize;
            if (PadNav.Button(lbBox, GUIContent.none, _dropHeader)) { if (Demo.On) Demo.OpenStore(); else OpenLeaderboards(); }
            _dropText.normal.textColor = Gold;
            TextFit.Label(new Rect(lbBox.x + 12f, lbBox.y, lbBox.width - 20f, lbBox.height), Demo.On ? Demo.StoreLabel : Loc.T("View rankings…"), _dropText);
            }

            for (int i = 0; i < menus.Length; i++)
            {
                TextFit.Label(new Rect(headers[i].x - 6f, headers[i].y - 30f, headers[i].width + 12f, 26), menus[i].title, _label);
                DrawDropHeader(headers[i], menus[i], open: _openDropdown == i);
            }

            y += rowStep * ((menus.Length + columns - 1) / columns);
            int buttons = WebEdition.On ? 3 : 4;   // (the web: no CHALLENGES)
            float bw = (panelW - (buttons - 1) * 12) / buttons;
            if (_canResume)
            {
                if (PadNav.Button(new Rect(x0, y, panelW, 64), Loc.T("RESUME"), _heroButton)) Resume();
                y += 78;
            }
            if (Demo.On && !windowOpen) DrawDemoMazesLeft(new Rect(x0 - 20, top - 16, panelW + 40, panelH));
            bool startOn = GUI.enabled;
            GUI.enabled = startOn && (_soloArcade != ArcadeMode.None || Demo.MazeAllowed);
            if (PadNav.Button(new Rect(x0, y, bw, 64), _canResume ? Loc.T("NEW GAME") : Loc.T("START"), _canResume ? _bigButton : _heroButton)) StartGame();
            GUI.enabled = startOn;
            if (PadNav.Button(new Rect(x0 + bw + 12, y, bw, 64), Loc.T("CONTROLS"), _bigButton)) ShowControls();
            if (FitButton(new Rect(x0 + 2 * (bw + 12), y, bw, 64), Loc.T("APPEARANCE"), _bigButton)) ShowSkins();
            // (First-person view is now toggled in game, with Shift by default.)
            if (!WebEdition.On) ChallengesButton(new Rect(x0 + 3 * (bw + 12), y, bw, 64));

            // The open list is drawn last, on top of everything else on the page.
            if (_openDropdown >= 0 && _openDropdown < menus.Length)
                DrawDropList(headers[_openDropdown], menus[_openDropdown]);

            GUI.enabled = !(_helpWindow || _gameSettingsWindow || _padLayoutWindow); // (the windows below stay inactive under a menu window)
            // Under the Quit window (it can open from the menu over any of these) they're only painted, as
            // under a menu window: they never see its clicks or keys.
            if (!_quitWindow || Event.current.type == EventType.Repaint)
            {
                if (_seedWindow) DrawSeedWindow();
                DrawMultiplayerWindows();
                DrawLeaderboards();
            }
            if (_quitWindow) DrawQuitWindow();
        }

        // ---------------- Quit window (Esc on the home page) ----------------

        bool _quitWindow;
        float _steamRetryShownUntil; // after a failed reconnect, the Steam line says so for a few seconds

        public bool QuitWindowOpen => _quitWindow;

        public void OpenQuitWindow() { _openDropdown = -1; _quitWindow = true; }
        public void CloseQuitWindow() => _quitWindow = false;

        /// <summary>Close the game (in the editor: stop Play mode).</summary>
        public void QuitGame()
        {
            if (MultiplayerSession.Active) MultiplayerSession.Instance.Leave(); // leave any lobby cleanly
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        void DrawQuitWindow()
        {
            var win = MpWindow(520f, Demo.On ? 340f : 270f);
            TextFit.Label(new Rect(win.x, win.y + 26f, win.width, 36f), Loc.T("QUIT GAME?"), _label);
            float bw = 200f, by = win.y + 104f;
            if (Demo.On && PadNav.Button(new Rect(win.center.x - 210f, by + 80f, 420f, 64f), Demo.StoreLabel, _bigButton)) Demo.OpenStore(); // (thanks for playing: the full game)
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 64f), Loc.T("QUIT"), _bigButton)) QuitGame();
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 64f), Loc.T("BACK"), _bigButton)) CloseQuitWindow();
            TextFit.Label(new Rect(win.x, win.yMax - 40f, win.width, 24f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to go back"), _body);
            SwallowOutside(win);
        }

        // (The multiplayer windows, lobby screen and race overlays are in TitleScreenMultiplayer.cs.)

        // ---------------- Load-seed window ----------------

        // The seed = four settings (its first four digits: from the four menus, or typed in the settings
        // box) + a typed 6-digit maze number. Each setting starts unset ("Select one").
        bool _seedWindow;                   // is the load-seed window open?
        MazeSizeOption? _seedSize;
        MazeDifficulty? _seedDifficulty;
        int? _seedDims;
        MazeShape? _seedShape;
        string _seedText = "";              // the maze number as typed
        bool _seedLocked;                   // run the loaded seed as Locked (else Normal)
        int _seedOpenDropdown = -1;         // which of the window's menus is open
        bool _focusSeedField;               // put the cursor in the settings box when the window opens
        const string SeedFieldName = "SeedField", SettingsFieldName = "SeedSettingsField";
        static readonly string SelectOne = Loc.Mark("Select one"); // (translated where it's put in a menu)

        public bool SeedWindowOpen => _seedWindow;

        /// <summary>Open the window with every setting on "Select one" and both boxes blank.</summary>
        public void OpenSeedWindow()
        {
            _openDropdown = -1;
            _seedOpenDropdown = -1;
            _seedSize = null; _seedDifficulty = null; _seedDims = null; _seedShape = null;
            _seedText = "";
            _seedWindow = true;
            _focusSeedField = true;
        }

        /// <summary>
        /// Open the window with a whole seed already filled in, ready to load (from Personal Records).
        /// Run As is set to Locked if the record's mode had the Locked rules.
        /// </summary>
        public void OpenSeedWindowWith(long seed, GameMode mode)
        {
            CloseLeaderboards();
            OpenSeedWindow();
            TakePastedSeed(seed.ToString());
            _seedLocked = GameModes.HasLockedRules(mode);
            _focusSeedField = false; // (no cursor in a box, so Enter loads straight away)
            GUI.FocusControl(null);
        }

        public void CloseSeedWindow()
        {
            _seedWindow = false;
            _recentSeedsOpen = false;
            _seedOpenDropdown = -1;
        }

        bool SeedSettingsComplete => _seedSize.HasValue && _seedDifficulty.HasValue && _seedDims.HasValue && _seedShape.HasValue;

        /// <summary>
        /// The settings box's text: one digit per chosen setting, in order (size, difficulty, dimensions,
        /// shape). An unset setting before a set one shows as "_"; unset ones at the end are left off.
        /// </summary>
        string SettingsDigits()
        {
            var d = new[]
            {
                _seedSize.HasValue ? SeedCode.SizeDigit(_seedSize.Value) : '_',
                _seedDifficulty.HasValue ? SeedCode.DifficultyDigit(_seedDifficulty.Value) : '_',
                _seedDims.HasValue ? SeedCode.DimensionsDigit(_seedDims.Value) : '_',
                _seedShape.HasValue ? SeedCode.ShapeDigit(_seedShape.Value) : '_',
            };
            return new string(d).TrimEnd('_');
        }

        /// <summary>
        /// What was typed in the settings box sets the menus, digit by digit (a digit that doesn't fit
        /// its setting, or a "_", leaves that one unset; missing digits unset the rest). A whole pasted
        /// 10-digit seed fills in everything, maze number included.
        /// </summary>
        void TakeTypedSettings(string typed)
        {
            if (TakePastedSeed(typed)) return;
            var chars = new System.Collections.Generic.List<char>();
            foreach (char ch in typed) if ((char.IsDigit(ch) || ch == '_') && chars.Count < 4) chars.Add(ch);
            char At(int i) => i < chars.Count ? chars[i] : '_';
            _seedSize = SeedCode.SizeFromDigit(At(0), out var size) ? size : (MazeSizeOption?)null;
            _seedDifficulty = SeedCode.DifficultyFromDigit(At(1), out var diff) ? diff : (MazeDifficulty?)null;
            _seedDims = SeedCode.DimensionsFromDigit(At(2), world.MaxDimensionsAvailable, out int dims) ? dims : (int?)null;
            _seedShape = SeedCode.ShapeFromDigit(At(3), out var shape) ? shape : (MazeShape?)null;
        }

        /// <summary>A whole 10-digit seed pasted into either box fills in all four settings and the maze number.</summary>
        bool TakePastedSeed(string typed)
        {
            if (typed.Replace(" ", "").Replace("-", "").Length < 10 || !SeedCode.TryParse(typed, out long full)) return false;
            if (!SeedCode.TryDecode(full, out var size, out var diff, out int dims, out var shape, out int number)) return false;
            if (dims > world.MaxDimensionsAvailable) return false;
            _seedSize = size; _seedDifficulty = diff; _seedDims = dims; _seedShape = shape;
            _seedText = number.ToString("000000");
            return true;
        }

        /// <summary>The maze number typed so far (1-999999), or -1 if it isn't one.</summary>
        int TypedMazeNumber() =>
            int.TryParse(_seedText, out int n) && n >= 1 && n < SeedCode.MazeNumberLimit ? n : -1;

        /// <summary>The full 10-digit seed (-1 until all four settings are chosen and the maze number is valid).</summary>
        long WindowSeedCode()
        {
            int n = TypedMazeNumber();
            if (n < 0 || !SeedSettingsComplete) return -1;
            return SeedCode.Encode(_seedSize.Value, _seedDifficulty.Value, _seedDims.Value, _seedShape.Value, n);
        }

        /// <summary>
        /// The window's four menus: the usual setting menus with "Select one" added at the top of each
        /// (picking it unsets that setting).
        /// </summary>
        DropMenu[] SeedWindowMenus()
        {
            var basis = SettingMenus(_seedSize ?? MazeSizeOption.Medium, _seedDifficulty ?? MazeDifficulty.Normal,
                _seedDims ?? MazeWorld.MinDimensions, _seedShape ?? MazeShape.Square,
                s => _seedSize = s, d => _seedDifficulty = d, n => _seedDims = n, s => _seedShape = s);
            var isSet = new[] { _seedSize.HasValue, _seedDifficulty.HasValue, _seedDims.HasValue, _seedShape.HasValue };
            var clear = new Action[] { () => _seedSize = null, () => _seedDifficulty = null, () => _seedDims = null, () => _seedShape = null };
            var menus = new DropMenu[basis.Length];
            for (int i = 0; i < basis.Length; i++)
            {
                var b = basis[i];
                var options = new string[b.options.Length + 1];
                options[0] = Loc.T(SelectOne);
                b.options.CopyTo(options, 1);
                int index = i;
                menus[i] = new DropMenu
                {
                    title = b.title,
                    headerText = isSet[i] ? b.headerText : Loc.T(SelectOne),
                    options = options,
                    selected = isSet[i] ? b.selected + 1 : 0,
                    select = k => { if (k == 0) clear[index](); else b.select(k - 1); },
                    swatches = b.swatches == null ? null : (Func<int, int>)(k => k == 0 ? 0 : b.swatches(k - 1)),
                };
            }
            return menus;
        }

        /// <summary>Play the window's seed (exact maze), as Normal or Locked. False (window stays open) if it isn't valid.</summary>
        public bool LoadSeed()
        {
            long code = WindowSeedCode();
            if (code < 0) return false;
            world.CurrentMode = _seedLocked ? GameMode.Locked : GameMode.Normal;
            if (!world.GenerateFromCode(code)) return false;
            Speedrun.Arm(world, world.CurrentSeedCode, world.CurrentMode, _seedSpeedrun); // SPEEDRUN PROTOTYPE
            CloseSeedWindow();
            _gameInProgress = true;
            Close();
            return true;
        }

        /// <summary>
        /// Clean up what's in the number box: digits only, at most six. A pasted full 10-digit seed
        /// (spaces or dashes allowed) fills in all four menus and keeps just its maze number.
        /// </summary>
        void TakeTypedNumber(string typed)
        {
            if (TakePastedSeed(typed)) return;
            var digits = new System.Text.StringBuilder();
            foreach (char ch in typed) if (char.IsDigit(ch) && digits.Length < 6) digits.Append(ch);
            _seedText = digits.ToString();
        }

        void DrawSeedWindow()
        {
            if (_recentSeedsOpen) { DrawRecentSeeds(); return; }   // (its Recent Seeds list, in its place)
            // Dim everything behind, and swallow clicks that miss the window (nothing behind reacts).
            Fill(new Rect(0, 0, UiScale.W, UiScale.H), new Color(0f, 0f, 0f, 0.55f));
            const float w = 680f, h = 500f;
            var win = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            UiLook.Window(win, new Color(0.06f, 0.06f, 0.09f, 0.98f));

            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 32f), Loc.T("LOAD SEED"), _label);
            // Top right: the seeds you've run lately (pick one to fill it in here).
            if (PadNav.Button(new Rect(win.xMax - 196f, win.y + 14f, 180f, 40f), Loc.T("RECENT SEEDS"), _midButton)) { OpenRecentSeeds(); return; }

            // The first four digits: size, difficulty, dimensions and shape, from four drop-downs.
            var menus = SeedWindowMenus();
            float mw = (win.width - 60f - (menus.Length - 1) * 12f) / menus.Length;
            var headers = new Rect[menus.Length];
            for (int i = 0; i < menus.Length; i++) headers[i] = new Rect(win.x + 30f + i * (mw + 12f), win.y + 92f, mw, 48f);
            var ev = Event.current;
            // An open menu takes the click first (its list sits over the controls below it).
            if (ev.type == EventType.MouseDown && ev.button == 0 && DropdownClick(ev.mousePosition, menus, headers, ref _seedOpenDropdown)) ev.Use();
            for (int i = 0; i < menus.Length; i++)
            {
                TextFit.Label(new Rect(headers[i].x - 6f, headers[i].y - 30f, headers[i].width + 12f, 26f), menus[i].title, _colHeader);
                DrawDropHeader(headers[i], menus[i], open: _seedOpenDropdown == i);
            }

            // The seed typed as two boxes: [settings] – [maze number]. The settings box mirrors the menus
            // above (and typing in it sets them); the number box is the last six digits.
            // (Pasting a whole 10-digit seed into either box fills in everything.)
            var settingsField = new Rect(win.center.x - 225f, win.y + 184f, 150f, 56f);
            var numberField = new Rect(win.center.x - 35f, win.y + 184f, 260f, 56f);
            TextFit.Label(new Rect(settingsField.x - 20f, win.y + 156f, settingsField.width + 40f, 26f), Loc.T("SETTINGS"), _colHeader);
            TextFit.Label(new Rect(numberField.x, win.y + 156f, numberField.width, 26f), Loc.T("MAZE NUMBER"), _colHeader);
            TextFit.Label(new Rect(settingsField.xMax, settingsField.y, numberField.x - settingsField.xMax, settingsField.height), "–", _seedDash);

            bool wasComplete = SeedSettingsComplete;
            string shown = SettingsDigits();
            string typedSettings = OnScreenKeyboard.TextBox(settingsField, shown, 13, _seedField, SettingsFieldName, Loc.T("SEED SETTINGS"), numeric: true);
            if (typedSettings != shown) TakeTypedSettings(typedSettings);
            // Once the fourth setting is typed in, the cursor moves on to the maze number.
            if (!wasComplete && SeedSettingsComplete && GUI.GetNameOfFocusedControl() == SettingsFieldName && string.IsNullOrEmpty(_seedText))
                GUI.FocusControl(SeedFieldName);

            TakeTypedNumber(OnScreenKeyboard.TextBox(numberField, _seedText, 13, _seedField, SeedFieldName, Loc.T("MAZE NUMBER"), numeric: true));
            if (_focusSeedField && ev.type == EventType.Repaint)
            {
                GUI.FocusControl(SettingsFieldName);
                _focusSeedField = false;
            }

            // The full seed it adds up to, or what's still missing.
            long code = WindowSeedCode();
            bool valid = code > 0;
            bool numberTyped = !string.IsNullOrEmpty(_seedText);
            string info = valid ? Loc.F($"Seed  {code / SeedCode.MazeNumberLimit} {code % SeedCode.MazeNumberLimit:000000}")
                : !SeedSettingsComplete ? Loc.T("Pick all four settings (or type their digits), then the maze number")
                : !numberTyped ? Loc.T("Now type the maze number: 1 to 999999")
                : Loc.T("Maze number must be 1 to 999999");
            _seedInfo.normal.textColor = valid ? Gold : numberTyped && SeedSettingsComplete ? new Color(1f, 0.45f, 0.4f) : new Color(0.75f, 0.75f, 0.82f);
            TextFit.Label(new Rect(win.x + 20f, win.y + 248f, win.width - 40f, 30f), info, _seedInfo);

            // Run as: one box showing both choices; each click switches to the other.
            var toggle = new Rect(WebEdition.On ? win.center.x - 150f : win.center.x - 310f, win.y + 318f, 300f, 50f);   // (SPEEDRUN PROTOTYPE: moved left for the speedrun toggle; was centred, and is on the web: no training there)
            TextFit.Label(new Rect(toggle.x, win.y + 290f, toggle.width, 26f), Loc.T("RUN AS"), _colHeader);
            if (!WebEdition.On) DrawSpeedrunSeedToggle(new Rect(win.center.x + 10f, win.y + 318f, 300f, 50f), win.y + 290f); // SPEEDRUN PROTOTYPE
            if (PadNav.Button(toggle, GUIContent.none, _dropHeader)) _seedLocked = !_seedLocked;
            var left = new Rect(toggle.x, toggle.y, toggle.width / 2f, toggle.height);
            var right = new Rect(toggle.center.x, toggle.y, toggle.width / 2f, toggle.height);
            UiLook.Chip(_seedLocked ? right : left, new Color(1f, 0.82f, 0.25f, 0.22f), 9f);
            _seedToggle.normal.textColor = _seedLocked ? new Color(0.7f, 0.7f, 0.75f) : Gold;
            TextFit.Label(left, Loc.T("NORMAL"), _seedToggle);
            _seedToggle.normal.textColor = _seedLocked ? Gold : new Color(0.7f, 0.7f, 0.75f);
            TextFit.Label(right, Loc.T("LOCKED"), _seedToggle);

            // Load (only once the seed is valid) and Abort.
            float bw = 200f, by = win.y + 392f;
            GUI.enabled = valid;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 56f), Loc.T("LOAD"), _bigButton)) LoadSeed();
            GUI.enabled = true;
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 56f), Loc.T("ABORT"), _bigButton)) CloseSeedWindow();
            TextFit.Label(new Rect(win.x, win.yMax - 30f, win.width, 22f), Loc.T("Enter to load  ·  Esc to abort"), _body);

            // An open menu's list goes on top of everything in the window.
            if (_seedOpenDropdown >= 0 && _seedOpenDropdown < menus.Length)
                DrawDropList(headers[_seedOpenDropdown], menus[_seedOpenDropdown]);

            if (ev.type == EventType.MouseDown && !win.Contains(ev.mousePosition)) ev.Use();
        }

        // ---------------- Drop-down menus (size, difficulty, dimensions, shape) ----------------

        static readonly Color Gold = new Color(1f, 0.86f, 0.3f);
        const float DropRow = 40f;          // height of one option in an open list
        const float DropMinWidth = 330f;    // lists can be wider than their header
        int _openDropdown = -1;             // which menu is open (-1 = none)
        Texture2D _dot;

        /// <summary>One drop-down: its title, the text on its header, its options and what picking one does.</summary>
        class DropMenu
        {
            public string title, headerText;
            public string[] options;
            public int selected;
            public Action<int> select;
            public Func<int, int> swatches; // optional: how many dimension-colour dots to show after option k
            public Func<int, bool> locked;   // optional: options that are only in the full game (the demo shows them greyed)
            public bool disabled;            // greyed out: shows its value but can't be opened
        }

        static readonly MazeSizeOption[] SizeOptions = { MazeSizeOption.Small, MazeSizeOption.Medium, MazeSizeOption.Large, MazeSizeOption.Huge };

        // (The size, difficulty and shape names the menus show straight from their enums, for the translation table.)
        internal static readonly string[] SettingMenuNamesForTable =
        {
            Loc.Mark("Small"), Loc.Mark("Medium"), Loc.Mark("Large"), Loc.Mark("Huge"),
            Loc.Mark("Easy"), Loc.Mark("Normal"), Loc.Mark("Hard"), Loc.Mark("Expert"), Loc.Mark("Master"),
            Loc.Mark("Square"), Loc.Mark("Circle"), Loc.Mark("Diamond"), Loc.Mark("Cross"), Loc.Mark("Ring"), Loc.Mark("Heart"), Loc.Mark("Hourglass"), Loc.Mark("Lens"), Loc.Mark("Triangle"),
        };

        /// <summary>
        /// The four maze-setting menus (size, difficulty, dimensions, shape) for the given values; picking
        /// an option calls the matching setter. Used by the home screen and by the Load Seed window.
        /// </summary>
        DropMenu[] SettingMenus(MazeSizeOption size, MazeDifficulty difficulty, int dims, MazeShape shape,
            Action<MazeSizeOption> setSize, Action<MazeDifficulty> setDifficulty, Action<int> setDims, Action<MazeShape> setShape)
        {
            var sizeText = new string[SizeOptions.Length];
            for (int i = 0; i < SizeOptions.Length; i++) sizeText[i] = $"{Loc.T(SizeOptions[i].ToString())}   {(int)SizeOptions[i]} × {(int)SizeOptions[i]}";

            var diffs = (MazeDifficulty[])Enum.GetValues(typeof(MazeDifficulty));
            var diffText = new string[diffs.Length];
            // Just the name (user's call, 2026-11-24: the "N+ jumps" no longer held for every maze, e.g. Small
            // Master, and Master's holes are for players to find out).
            for (int i = 0; i < diffs.Length; i++) diffText[i] = Loc.T(diffs[i].ToString());

            int min = MazeWorld.MinDimensions, max = Mathf.Max(min, world.MaxDimensionsAvailable);
            var dimText = new string[max - min + 1];
            for (int i = 0; i < dimText.Length; i++) dimText[i] = (i + min).ToString();
            dims = Mathf.Clamp(dims, min, max);

            var shapes = (MazeShape[])Enum.GetValues(typeof(MazeShape));
            var shapeText = new string[shapes.Length];
            for (int i = 0; i < shapes.Length; i++) shapeText[i] = Loc.T(shapes[i].ToString());

            return new[]
            {
                new DropMenu { title = Loc.T("MAZE SIZE"), headerText = Loc.T(size.ToString()), options = sizeText,
                    selected = Array.IndexOf(SizeOptions, size), select = k => setSize(SizeOptions[k]) },
                new DropMenu { title = Loc.T("DIFFICULTY"), headerText = Loc.T(difficulty.ToString()), options = diffText,
                    selected = Array.IndexOf(diffs, difficulty), select = k => setDifficulty(diffs[k]) },
                new DropMenu { title = Loc.T("DIMENSIONS"), headerText = dims.ToString(), options = dimText,
                    selected = dims - min, select = k => setDims(k + min), swatches = k => k + min },
                new DropMenu { title = Loc.T("SHAPE"), headerText = Loc.T(shape.ToString()), options = shapeText,
                    selected = Mathf.Max(0, Array.IndexOf(shapes, shape)), select = k => setShape(shapes[k]), locked = k => !Demo.Has(shapes[k]) },
            };
        }

        /// <summary>The home screen's menus: the four maze settings, then MODE (second row, first column).</summary>
        DropMenu[] BuildMenus()
        {
            var settings = SettingMenus(_size, _difficulty, world.DimensionCount, _shape,
                s => _size = s, d => _difficulty = d, n => world.SetDimensionCount(n), s => _shape = s);

            // The maze modes, then the arcade modes (played solo against a lobby full of bots). An arcade
            // pick greys out the maze settings: each round rolls its own map, as online.
            var modes = GameModes.MenuOrder;
            var arcade = WebEdition.On ? new ArcadeMode[0] : MatchSettings.ArcadeModes;   // (the web: the maze modes only)
            var modeText = new string[modes.Length + arcade.Length];
            for (int i = 0; i < modes.Length; i++) modeText[i] = Loc.T(GameModes.Label(modes[i]));
            for (int i = 0; i < arcade.Length; i++) modeText[modes.Length + i] = Loc.F($"Arcade: {Loc.T(MatchSettings.ArcadeName(arcade[i]))}");
            bool isArcade = _soloArcade != ArcadeMode.None;
            var mode = new DropMenu
            {
                title = Loc.T("MODE"),
                headerText = isArcade ? Loc.F($"Arcade: {Loc.T(MatchSettings.ArcadeName(_soloArcade))}") : Loc.T(GameModes.Label(_mode)),
                options = modeText,
                selected = isArcade ? modes.Length + Mathf.Max(0, Array.IndexOf(arcade, _soloArcade)) : Mathf.Max(0, Array.IndexOf(modes, _mode)),
                locked = k => k < modes.Length ? !Demo.Has(modes[k]) : !Demo.Has(arcade[k - modes.Length]),
                select = k =>
                {
                    if (k < modes.Length) { _mode = modes[k]; _soloArcade = ArcadeMode.None; PlayerPrefs.SetInt(ModeKey, (int)_mode); }
                    else _soloArcade = arcade[k - modes.Length];
                    PlayerPrefs.SetInt(SoloArcadeKey, (int)_soloArcade);
                    PlayerPrefs.Save();
                },
            };
            if (isArcade) foreach (var m in settings) { m.disabled = true; m.headerText = Loc.T("Random"); m.swatches = null; }

            var all = new DropMenu[settings.Length + 1];
            settings.CopyTo(all, 0);
            all[settings.Length] = mode;
            return all;
        }

        static Rect DropListRect(Rect header, int count)
        {
            float w = Mathf.Max(header.width, DropMinWidth);
            float x = Mathf.Clamp(header.x, 8f, UiScale.W - w - 8f);
            return new Rect(x, header.yMax + 4f, w, count * DropRow + 8f);
        }

        static Rect DropItemRect(Rect header, int count, int k)
        {
            var list = DropListRect(header, count);
            return new Rect(list.x + 4f, list.y + 4f + k * DropRow, list.width - 8f, DropRow - 2f);
        }

        /// <summary>
        /// A mouse-down on the title page, for the drop-downs. While a menu is open, any click closes it:
        /// on one of its options it picks that option first; anywhere else it changes nothing. With no
        /// menu open, a click on a header opens that menu. Returns true if the click was used (so nothing
        /// underneath reacts to it). No drawing here, so it can be tested on its own.
        /// </summary>
        bool DropdownClick(Vector2 mouse, DropMenu[] menus, Rect[] headers) => DropdownClick(mouse, menus, headers, ref _openDropdown);

        /// <summary>The same, for any set of menus (the Load Seed window keeps its own open menu).</summary>
        static bool DropdownClick(Vector2 mouse, DropMenu[] menus, Rect[] headers, ref int open)
        {
            if (open >= 0 && open < menus.Length)
            {
                int i = open;
                for (int k = 0; k < menus[i].options.Length; k++)
                    if (DropItemRect(headers[i], menus[i].options.Length, k).Contains(mouse))
                    {
                        if (menus[i].locked != null && menus[i].locked(k)) return true; // (only in the full game: the list stays open)
                        menus[i].select(k);
                        break;
                    }
                open = -1;
                return true;
            }
            for (int i = 0; i < headers.Length; i++)
                if (headers[i].Contains(mouse)) { if (!menus[i].disabled) open = i; return true; }
            return false;
        }

        void DrawDropHeader(Rect r, DropMenu m, bool open)
        {
            bool wasEnabled = GUI.enabled;
            if (m.disabled) GUI.enabled = false; // (greyed out: an arcade mode rolls these itself)
            UiLook.Back(r, open ? _dropHeaderOpen : _dropHeader);
            _dropText.normal.textColor = m.disabled ? new Color(0.55f, 0.55f, 0.58f) : Gold;
            // Names too long for one line (e.g. "Locked Hardcore Challenge") wrap onto a second line,
            // a little smaller so two lines fit the header; only if even that won't fit do they shrink further.
            var textRect = new Rect(r.x + 12f, r.y + 2f, r.width - 40f, r.height - 4f);
            var content = new GUIContent(m.headerText);
            _dropText.fontSize = 18;
            if (_dropText.CalcSize(content).x > textRect.width)
            {
                _dropText.wordWrap = true;
                int size = 16;
                _dropText.fontSize = size;
                while (size > 10 && _dropText.CalcHeight(content, textRect.width) > textRect.height) _dropText.fontSize = --size;
            }
            TextFit.Label(textRect, content, _dropText);
            _dropText.wordWrap = false;
            _dropText.fontSize = 18;
            if (m.swatches != null) DrawSwatches(new Vector2(r.x + 36f, r.center.y), m.swatches(m.selected), r.xMax - 34f);
            if (!m.disabled) { DrawCaret(new Vector2(r.xMax - 18f, r.center.y), open); PadNav.Target(r); }
            GUI.enabled = wasEnabled;
        }

        void DrawDropList(Rect header, DropMenu m)
        {
            PadNav.BeginLayer(); // (an open list: a controller picks from it)
            var list = DropListRect(header, m.options.Length);
            UiLook.Popup(list, new Color(0.06f, 0.06f, 0.09f, 0.97f));
            var mouse = Event.current.mousePosition;
            for (int k = 0; k < m.options.Length; k++)
            {
                var r = DropItemRect(header, m.options.Length, k);
                PadNav.Target(r);
                bool chosen = k == m.selected;
                bool locked = m.locked != null && m.locked(k);
                if (locked)
                {
                    InitDemoStyles();
                    string full = Loc.T("FULL GAME");
                    float fullW = TextFit.Width(full, _demoLock) + 4f;
                    _demoLock.normal.textColor = new Color(1f, 0.86f, 0.3f, 0.7f);
                    TextFit.Label(new Rect(r.xMax - fullW - 10f, r.y, fullW, r.height), full, _demoLock);
                    _dropText.normal.textColor = new Color(0.5f, 0.5f, 0.55f);
                    TextFit.Label(new Rect(r.x + 12f, r.y, r.width - fullW - 30f, r.height), m.options[k], _dropText);
                    continue;
                }
                if (r.Contains(mouse)) UiLook.Row(r, new Color(1f, 1f, 1f, 0.14f));
                else if (chosen) UiLook.Row(r, new Color(1f, 0.82f, 0.25f, 0.12f));
                _dropText.normal.textColor = chosen ? Gold : Color.white;
                TextFit.Label(new Rect(r.x + 12f, r.y, r.width - 20f, r.height), m.options[k], _dropText);
                if (m.swatches != null) DrawSwatches(new Vector2(r.x + 40f, r.center.y), m.swatches(k), r.xMax - 8f);
            }
        }

        /// <summary>A row of small dots in the dimensions' colours (dimension 1 first), fitted before maxX.</summary>
        void DrawSwatches(Vector2 start, int count, float maxX)
        {
            float step = Mathf.Min(14f, (maxX - start.x) / Mathf.Max(1, count));
            float d = Mathf.Min(10f, step - 2f);
            for (int i = 0; i < count && i < world.universes.universes.Length; i++)
                Dot(new Rect(start.x + i * step, start.y - d / 2f, d, d), world.universes.universes[i].color);
        }

        /// <summary>A small triangle: pointing down when closed, up when open.</summary>
        void DrawCaret(Vector2 c, bool up)
        {
            for (int row = 0; row < 6; row++)
            {
                float half = (up ? row : 5 - row) + 0.5f;
                Fill(new Rect(c.x - half, c.y - 3f + row, half * 2f, UiScale.Hair(1f)), Gold);
            }
        }

        /// <summary>A button whose label shrinks (if it must) to fit on one line.</summary>
        static bool FitButton(Rect r, string text, GUIStyle style)
        {
            int old = style.fontSize;
            var content = new GUIContent(text);
            if (style.fontSize <= 0) style.fontSize = style.font != null ? style.font.fontSize : 14;
            while (style.fontSize > 10 && style.CalcSize(content).x > r.width - 6f) style.fontSize--;   // (CalcSize includes the padding)
            bool clicked = PadNav.Button(r, content, style);
            style.fontSize = old;
            return clicked;
        }

        void Dot(Rect r, Color c)
        {
            if (_dot == null) _dot = MakeDot(64);
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, _dot);
            GUI.color = old;
        }

        static Texture2D MakeDot(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "SliderDot" };
            var px = new Color[size * size];
            float r = size * 0.5f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((r - d) * 0.5f));
            }
            tex.SetPixels(px);
            tex.Apply();
            return tex;
        }

        void DrawControls(float top)
        {
            var actions = (GameAction[])Enum.GetValues(typeof(GameAction));
            bool controlsEnabled = GUI.enabled;
            if (_padLayoutWindow) GUI.enabled = false; // (the controller layout window is over the page)
            // Rows shrink to fit the screen (there are nine dimension keys).
            float rowH = Mathf.Clamp((UiScale.H - 250f) / actions.Length, 24f, 36f);
            _rowLabel.fontSize = rowH < 30f ? 15 : 17;
            _bindBox.fontSize = _bindBoxActive.fontSize = rowH < 30f ? 14 : 16;
            float panelW = Mathf.Min(1040f, UiScale.W - 40f); // (wide enough for the three buttons' text)
            float panelH = 70f + actions.Length * rowH + 130f;
            float y = Mathf.Min(top, UiScale.H - panelH - 16f);
            float x0 = (UiScale.W - panelW) / 2f;
            UiLook.Panel(new Rect(x0, y, panelW, panelH), new Color(0f, 0f, 0f, 0.8f));

            TextFit.Label(new Rect(x0, y + 12, panelW, 30), Loc.T("CONTROLS"), _label);
            float labelW = panelW * 0.42f, boxW = (panelW - labelW - 60f) / 2f;
            float bx0 = x0 + 20 + labelW, bx1 = bx0 + boxW + 12;
            TextFit.Label(new Rect(bx0, y + 44, boxW, 20), Loc.T("Main"), _colHeader);
            TextFit.Label(new Rect(bx1, y + 44, boxW, 20), Loc.T("Alternate"), _colHeader);

            float ry = y + 70f;
            foreach (var a in actions)
            {
                // (One line each: a long name shrinks to fit.)
                int rowSize = _rowLabel.fontSize;
                var actionName = new GUIContent(ActionLabel(a));
                while (_rowLabel.fontSize > 11 && _rowLabel.CalcSize(actionName).x > labelW) _rowLabel.fontSize--;
                TextFit.Label(new Rect(x0 + 24, ry, labelW, rowH - 6), actionName, _rowLabel);
                _rowLabel.fontSize = rowSize;
                for (int slot = 0; slot < KeyBindings.Slots; slot++)
                {
                    var box = new Rect(slot == 0 ? bx0 : bx1, ry, boxW, rowH - 6);
                    bool recordingThis = _recordAction == a && _recordSlot == slot;
                    string text = recordingThis ? Loc.T("Press a key…") : KeyBindings.KeyName(a, slot);
                    if (string.IsNullOrEmpty(text)) text = "—";

                    // Right-click clears a binding (when not recording).
                    var e = Event.current;
                    if (!_recordAction.HasValue && e.type == EventType.MouseDown && e.button == 1 && box.Contains(e.mousePosition))
                    {
                        KeyBindings.ClearBinding(a, slot);
                        e.Use();
                    }

                    if (PadNav.Button(box, text, recordingThis ? _bindBoxActive : _bindBox) && !_recordAction.HasValue)
                        StartRecording(a, slot);
                }
                ry += rowH;
            }

            TextFit.Label(new Rect(x0 + 20, ry + 6, panelW - 40, 40),
                Loc.T("Click a box, then press a key or mouse button. The mouse wheel always zooms (it can't be bound).\n") +
                Loc.T("Right-click a box to clear it. A key can only do one thing: binding it here removes it elsewhere."), _body);

            // RESET TO DEFAULTS · CONTROLLER LAYOUT · BACK
            float bw = (panelW - 80f) / 3f, bx = x0 + 20f;
            if (PadNav.Button(new Rect(bx, ry + 60, bw, 54), Loc.T("RESET TO DEFAULTS"), _midButton))
            {
                StopRecording();
                KeyBindings.ResetToDefaults();
            }
            if (PadNav.Button(new Rect(bx + bw + 20f, ry + 60, bw, 54), Loc.T("CONTROLLER LAYOUT"), _midButton)) { StopRecording(); OpenPadLayout(); }
            if (PadNav.Button(new Rect(bx + 2f * (bw + 20f), ry + 60, bw, 54), Loc.T("BACK"), _bigButton)) ShowTitle();
            GUI.enabled = controlsEnabled;
        }

        // ---------------- Skins window: Maze / Runner / Palette ----------------

        // (The Skins window itself is drawn in TitleScreenSkins.cs.)

        /// <summary>Lenticular-style stripes of the palette, with its four colours as swatches below.</summary>
        void DrawPalettePreview(Rect r, ColorPalette pal)
        {
            int k = pal.colors.Length;
            const int stripes = 24;
            float sw = r.width / stripes;
            float stripeH = r.height * 0.62f;
            for (int s = 0; s < stripes; s++)
                Fill(new Rect(r.x + s * sw, r.y, sw + 0.5f, stripeH), pal.colors[s % k]);
            float bw = r.width / k;
            for (int j = 0; j < k; j++)
                Fill(new Rect(r.x + j * bw, r.y + stripeH, bw + 0.5f, r.height - stripeH), pal.colors[j]);
        }

        void EnsureMazePreviews()
        {
            if (_mazePreviews != null && _previewPalette == world.PaletteIndex && _previewStamp == _paletteStamp) return;
            _previewStamp = _paletteStamp;
            if (_mazePreviews != null)
                foreach (var t in _mazePreviews)
                    if (t != null) Destroy(t);
            var pal = Palettes.Get(world.PaletteIndex);
            _mazePreviews = new Texture2D[MazeWorld.MazeSkinNames.Length];
            if (!WebEdition.On) for (int i = 0; i < _mazePreviews.Length; i++) _mazePreviews[i] = SkinPreviews.Make(i, pal);   // (the web edition paints each the first time its card shows)
            _previewPalette = world.PaletteIndex;
        }

        int _previewPalette = -1;
        int _previewStamp, _paletteStamp; // _paletteStamp goes up when the Standard colours change (previews redraw)

        /// <summary>Action name for the Controls list (translated); shift actions include the palette's colour name.</summary>
        string ActionLabel(GameAction a)
        {
            int dim = KeyBindings.DimensionOf(a);
            if (dim >= 0 && dim < world.universes.universes.Length)
                return $"{Loc.T(KeyBindings.Label(a))} ({Loc.T(world.universes.universes[dim].name)})";
            return Loc.T(KeyBindings.Label(a));
        }

        // ---------------- Rebinding ----------------

        void StartRecording(GameAction a, int slot)
        {
            StopRecording();
            _recordAction = a;
            _recordSlot = slot;
            _recordHandle = KeyBindings.RecordNextButton(path =>
            {
                if (!_recordAction.HasValue) return;
                KeyBindings.SetBinding(_recordAction.Value, _recordSlot, path);
                _recordAction = null;
                _recordHandle = null;
                // Don't let the key just recorded also trigger something this frame.
                _ignoreKeysUntilFrame = Time.frameCount + 1;
            });
        }

        void StopRecording()
        {
            _recordHandle?.Dispose();
            _recordHandle = null;
            _recordAction = null;
        }

        // ---------------- Helpers ----------------

        static void Fill(Rect r, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        void InitStyles()
        {
            if (_titleStyle != null) return;
            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 112,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                clipping = TextClipping.Overflow,
            };
            _tagline = new GUIStyle(GUI.skin.label) { fontSize = 20, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Italic };
            _tagline.normal.textColor = new Color(0.95f, 0.92f, 0.85f);
            _label = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _label.normal.textColor = Color.white;
            _body = new GUIStyle(GUI.skin.label) { fontSize = 14, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _body.normal.textColor = new Color(0.85f, 0.85f, 0.9f);
            _rowLabel = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleLeft };
            _rowLabel.normal.textColor = Color.white;
            _colHeader = new GUIStyle(GUI.skin.label) { fontSize = 13, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _colHeader.normal.textColor = new Color(0.75f, 0.75f, 0.82f);
            _button = new GUIStyle(GUI.skin.button) { fontSize = 17 };
            _selected = UiLook.Selected(new GUIStyle(_button) { fontStyle = FontStyle.Bold });
            _selected.normal.textColor = new Color(1f, 0.86f, 0.3f);
            _selected.hover.textColor = new Color(1f, 0.9f, 0.45f);
            _bigButton = new GUIStyle(GUI.skin.button) { fontSize = 24, fontStyle = FontStyle.Bold };
            _midButton = new GUIStyle(_bigButton) { fontSize = 18 };
            _heroButton = UiLook.Hero(new GUIStyle(_bigButton)); // the page's main action (START, RESUME)
            _seedField = new GUIStyle(GUI.skin.textField) { fontSize = 30, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _seedField.normal.textColor = _seedField.focused.textColor = _seedField.hover.textColor = Color.white;
            _seedInfo = new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _seedToggle = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _seedDash = new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            _seedDash.normal.textColor = Color.white;
            _dropHeader = UiLook.Field(new GUIStyle(GUI.skin.button));         // a choice box: set in, not raised like a button
            _dropHeaderOpen = UiLook.FieldOpen(new GUIStyle(GUI.skin.button)); // ...with its list open
            _dropText = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, wordWrap = false };
            _toggleOn = UiLook.Selected(new GUIStyle(_midButton));
            _toggleOn.normal.textColor = new Color(1f, 0.86f, 0.3f);
            _toggleOn.hover.textColor = new Color(1f, 0.9f, 0.45f);
            _bindBox = new GUIStyle(GUI.skin.textField) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            _bindBoxActive = UiLook.FieldOpen(new GUIStyle(_bindBox) { fontStyle = FontStyle.Bold });
            _bindBoxActive.normal.textColor = new Color(1f, 0.86f, 0.3f);
            _bindBoxActive.hover.textColor = new Color(1f, 0.86f, 0.3f);
            _tileName = new GUIStyle(GUI.skin.label) { fontSize = 16, alignment = TextAnchor.MiddleCenter };
            _tileName.normal.textColor = new Color(0.9f, 0.9f, 0.94f);
            _tileNameSelected = new GUIStyle(_tileName) { fontStyle = FontStyle.Bold };
            _tileNameSelected.normal.textColor = new Color(1f, 0.86f, 0.3f);
        }

        GUIStyle _tileName, _tileNameSelected, _toggleOn, _dropHeader, _dropHeaderOpen, _dropText, _heroButton;
        GUIStyle _seedField, _seedInfo, _seedToggle, _seedDash;
    }
}
