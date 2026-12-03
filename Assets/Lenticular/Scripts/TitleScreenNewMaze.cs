using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lenticular
{
    /// <summary>
    /// In a solo maze (the owner's design, 2026-12-02, after a new player's feedback):
    /// - Esc no longer opens a pause menu: it asks "Leave this maze?" (YES / NO). Hardcore and Challenge mazes keep
    ///   their seed hidden, so the question warns that leaving means you can't come back to that one; leaving them
    ///   ends the run.
    /// - The NEW MAZE window (N) has every setting the home screen has, as drop-downs: mode, size, difficulty, shape
    ///   and dimensions. It opens on the maze being played.
    /// - A solved maze offers Space: a new maze with exactly the same settings, straight away.
    /// </summary>
    public partial class TitleScreen
    {
        // ---------------- Leave this maze? ----------------

        /// <summary>Leaving now loses this maze for good (its seed is hidden and it isn't solved).</summary>
        bool LeavingLosesMaze => world.SecretSeed || (GameModes.HidesSeed(world.CurrentMode) && !world.goal.Solved);

        void DrawLeaveCheck()
        {
            bool loses = LeavingLosesMaze;
            float w = 600f, h = 330f;
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            UiLook.Window(panel, new Color(0.06f, 0.06f, 0.09f, 0.97f));
            TextFit.Label(new Rect(panel.x, panel.y + 24f, panel.width, 40f), Loc.T("LEAVE THIS MAZE?"), _label);
            float y = panel.y + 76f;
            if (loses)
            {
                var warn = new GUIStyle(_seedInfo) { wordWrap = true, fontSize = 18 };
                warn.normal.textColor = new Color(1f, 0.72f, 0.45f);
                TextFit.Label(new Rect(panel.x + 36f, y, panel.width - 72f, 72f),
                    Loc.T("Hardcore and Challenge mazes keep their seed hidden, so you won't be able to come back to this one."), warn);
                y += 82f;
            }
            else
            {
                // Nothing is lost: RESUME on the home screen picks it up again (the owner's request, 2026-12-02).
                var note = new GUIStyle(_seedInfo) { wordWrap = true, fontSize = 18 };
                note.normal.textColor = new Color(0.75f, 0.88f, 1f);
                TextFit.Label(new Rect(panel.x + 36f, y, panel.width - 72f, 72f),
                    Loc.T("You can carry on with this maze later: RESUME on the home screen brings you back to it."), note);
                y += 82f;
            }
            const float bw = 220f, bh = 64f;
            if (PadNav.Button(new Rect(panel.center.x - bw - 10f, y, bw, bh), Loc.T("YES"), _bigButton)) GoHome();
            if (PadNav.Button(new Rect(panel.center.x + 10f, y, bw, bh), Loc.T("NO"), _heroButton)) Continue();
            TextFit.Label(new Rect(panel.x, panel.yMax - 44f, panel.width, 28f),
                GameModes.HasChallengeRules(world.CurrentMode) && !world.goal.Solved
                    ? Loc.F($"The clock is still running  ·  {KeyBindings.Hint(GameAction.TitleScreen)} to go back")
                    : Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to go back"), _body);
            if (Speedrun.Active) DrawSpeedrunTools(panel); // SPEEDRUN PROTOTYPE (the training toggles stay beside it)
        }

        // ---------------- A new maze ----------------

        MazeSizeOption _nmSize; MazeDifficulty _nmDifficulty; MazeShape _nmShape; GameMode _nmMode; int _nmDims;
        int _nmDrop = -1;
        bool _nmWasOpen;

        /// <summary>A new maze, now: these settings and a new seed. (The New Maze window, and Space on a solved maze.)</summary>
        public void NewMaze(MazeSizeOption size, MazeDifficulty difficulty, int dims, MazeShape shape, GameMode mode)
        {
            if (!Demo.MazeAllowed) return; // (the demo: today's new random mazes are used up)
            _nmDrop = -1;
            world.SetMenu(false);
            world.CurrentMode = mode;
            if (world.Generate(size, difficulty, MazeWorld.NewSeed(), shape, dims)) Demo.CountMaze();
            // The home screen's menus follow (and are remembered), as if it had been started from there.
            _size = size; _difficulty = difficulty; _shape = shape; _mode = mode; _soloArcade = ArcadeMode.None;
            world.SetDimensionCount(dims);
            PlayerPrefs.SetInt(SizeKey, (int)size); PlayerPrefs.SetInt(DifficultyKey, (int)difficulty);
            PlayerPrefs.SetInt(ShapeKey, (int)shape); PlayerPrefs.SetInt(ModeKey, (int)mode); PlayerPrefs.SetInt(SoloArcadeKey, 0);
            PlayerPrefs.Save();
            _gameInProgress = true;
            world.SetControls(true);
        }

        /// <summary>Space (or NEW MAZE on the solved panel): the same settings, a new seed.</summary>
        public void NewMazeSameSettings() =>
            NewMaze(world.CurrentSize, world.CurrentDifficulty, world.universes.ActiveCount, world.CurrentShape, world.CurrentMode);

        /// <summary>Can Space start a new maze right now? (A solved solo maze, nothing else open.)</summary>
        bool CanQuickNewMaze => world != null && world.goal.Solved && !Paused && !world.MenuOpen && !MultiplayerSession.InMatch
            && !world.SecretSeed && !Tutorial.Active && !ReplayViewer.Active && world.CurrentArcade == ArcadeMode.None
            && (world.hud == null || !world.hud.FullMapOpen);

        static TitleScreen s_nmSelf;
        static int s_nmSpaceFrame = -10;
        bool _nmSpaceWas;

        /// <summary>Space means "a new maze, same settings" right now, so the full map (whose keys include Space) leaves it alone.</summary>
        public static bool SpaceMeansNewMaze =>
            Time.frameCount - s_nmSpaceFrame <= 1 || (s_nmSelf != null && s_nmSelf.CanQuickNewMaze && Demo.MazeAllowed);

        /// <summary>In play, every frame (title closed): Space on a solved maze, Enter in the New Maze window.</summary>
        void NewMazeKeys(bool enterPressed)
        {
            var kb = Keyboard.current;
            s_nmSelf = this;
            bool space = kb != null && kb.spaceKey.isPressed, spacePressed = space && !_nmSpaceWas; // (held-state edge, like KeyBindings)
            _nmSpaceWas = space;
            if (CanQuickNewMaze && spacePressed && Demo.MazeAllowed) { s_nmSpaceFrame = Time.frameCount; NewMazeSameSettings(); return; }
            if (world.MenuOpen && enterPressed && _nmDrop < 0) NewMaze(_nmSize, _nmDifficulty, _nmDims, _nmShape, _nmMode);
        }

        /// <summary>The New Maze window's menus: the home screen's, without the arcade modes (those start from home).</summary>
        DropMenu[] NewMazeMenus()
        {
            var s = SettingMenus(_nmSize, _nmDifficulty, _nmDims, _nmShape,
                v => _nmSize = v, d => _nmDifficulty = d, n => _nmDims = n, v => _nmShape = v);
            var modes = GameModes.MenuOrder;
            var names = new string[modes.Length];
            for (int i = 0; i < modes.Length; i++) names[i] = Loc.T(GameModes.Label(modes[i]));
            var mode = new DropMenu
            {
                title = Loc.T("MODE"), headerText = Loc.T(GameModes.Label(_nmMode)), options = names,
                selected = Mathf.Max(0, Array.IndexOf(modes, _nmMode)), select = k => _nmMode = modes[k],
                locked = k => !Demo.Has(modes[k]),
            };
            return new[] { mode, s[0], s[1], s[3], s[2] };
        }

        void DrawNewMazeWindow()
        {
            if (!_nmWasOpen)
            {
                // Opens on the maze being played.
                _nmSize = world.CurrentSize; _nmDifficulty = world.CurrentDifficulty; _nmShape = world.CurrentShape;
                _nmMode = Demo.Has(world.CurrentMode) ? world.CurrentMode : GameMode.Normal;
                _nmDims = Mathf.Clamp(world.universes.ActiveCount, MazeWorld.MinDimensions, world.MaxDimensionsAvailable);
                if (!Demo.Has(_nmShape)) _nmShape = MazeShape.Square;
                _nmDrop = -1;
            }
            var win = MpWindow(900f, Demo.On ? 470f : 440f);
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 32f), Loc.T("NEW MAZE"), _label);
            _seedInfo.normal.textColor = Grey;
            TextFit.Label(new Rect(win.x + 20f, win.y + 54f, win.width - 40f, 26f),
                Loc.T("Every maze is new. Each dimension has different walls; none reaches the goal alone."), _seedInfo);

            var menus = NewMazeMenus();
            const int columns = 4;
            float mw = (win.width - 60f - (columns - 1) * 16f) / columns;
            var headers = new Rect[menus.Length];
            for (int i = 0; i < menus.Length; i++)
                headers[i] = new Rect(win.x + 30f + (i % columns) * (mw + 16f), win.y + 130f + (i / columns) * 96f, mw, 48f);
            var ev = Event.current;
            if (GUI.enabled && ev.type == EventType.MouseDown && ev.button == 0 && DropdownClick(ev.mousePosition, menus, headers, ref _nmDrop)) ev.Use();
            for (int i = 0; i < menus.Length; i++)
            {
                TextFit.Label(new Rect(headers[i].x - 6f, headers[i].y - 30f, headers[i].width + 12f, 26f), menus[i].title, _colHeader);
                DrawDropHeader(headers[i], menus[i], open: _nmDrop == i);
            }

            float by = win.y + 330f;
            if (Demo.On)
            {
                _seedInfo.normal.textColor = Demo.MazesLeft > 0 ? Grey : Gold;
                TextFit.Label(new Rect(win.x + 20f, by - 6f, win.width - 40f, 26f), Demo.MazesLine, _seedInfo);
                by += 30f;
            }
            const float bw = 240f;
            bool was = GUI.enabled;
            GUI.enabled = was && Demo.MazeAllowed;
            if (PadNav.Button(new Rect(win.center.x - bw - 10f, by, bw, 60f), Loc.T("GENERATE"), _heroButton))
                NewMaze(_nmSize, _nmDifficulty, _nmDims, _nmShape, _nmMode);
            GUI.enabled = was;
            if (PadNav.Button(new Rect(win.center.x + 10f, by, bw, 60f), Loc.T("CANCEL"), _bigButton)) { _nmDrop = -1; world.SetMenu(false); }
            TextFit.Label(new Rect(win.x, win.yMax - 30f, win.width, 22f),
                Loc.F($"Enter to generate  ·  {KeyBindings.Hint(GameAction.NewMaze)} or {KeyBindings.Hint(GameAction.TitleScreen)} to cancel"), _body);

            if (_nmDrop >= 0 && _nmDrop < menus.Length) DrawDropList(headers[_nmDrop], menus[_nmDrop]);
            SwallowOutside(win);
        }
    }
}
