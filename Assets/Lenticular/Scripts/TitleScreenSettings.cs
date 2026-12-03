using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The title screen's settings menu (top left): Mute, Tutorial, Feedback (the Steam store page)
    /// and Help (how the game plays and what each mode does). Also starts the tutorial on the first
    /// launch, and gives it its own pause menu.
    /// </summary>
    public partial class TitleScreen
    {
        const string MutedKey = "Lenticular.Muted";
        Tutorial _tutorial;
        bool _settingsOpen, _helpWindow;
        Vector2 _helpScroll;

        public bool SettingsMenuOpen => _settingsOpen;
        public bool HelpWindowOpen => _helpWindow;

        /// <summary>Is all game sound off?</summary>
        public static bool Muted => PlayerPrefs.GetInt(MutedKey, 0) == 1;

        public void SetMuted(bool muted)
        {
            PlayerPrefs.SetInt(MutedKey, muted ? 1 : 0);
            PlayerPrefs.Save();
            GameSettings.ApplyAudio();
        }

        /// <summary>At startup: the saved mute setting, the tutorial helper, and the tutorial itself on the first launch.</summary>
        void SetUpSettings()
        {
            GameSettings.ApplyAll(); // display, graphics, volume (Gameplay Settings)
            _tutorial = gameObject.AddComponent<Tutorial>();
            _tutorial.world = world;
            _tutorial.title = this;
            if (!Tutorial.Done) StartTutorial(fromSettings: false);
        }

        // ---------------- Tutorial ----------------

        /// <summary>Play the tutorial (on the first launch, or from the settings menu).</summary>
        public void StartTutorial(bool fromSettings)
        {
            _settingsOpen = false;
            _helpWindow = false;
            if (MultiplayerSession.Active) return; // not from a lobby
            if (!_tutorial.Begin(fromSettings)) return;
            _gameInProgress = false; // there's no "resume" into the tutorial
            Close();
        }

        /// <summary>The tutorial finished or was left: back to the home screen.</summary>
        public void TutorialEnded()
        {
            Paused = false;
            Time.timeScale = 1f;
            _gameInProgress = false;
            Open();
            // The Enter that pressed FINISH mustn't also press START on the home page.
            _enterWasDown = true;
            _ignoreKeysUntilFrame = Time.frameCount + 1;
        }

        /// <summary>The tutorial's pause menu: Continue, and (when started from the settings menu) Leave.</summary>
        void DrawTutorialPause()
        {
            bool canLeave = Tutorial.FromSettings;
            string heading = Loc.T("PAUSED  ·  TUTORIAL"), carryOn = Loc.T("CONTINUE"), leave = Loc.T("LEAVE TUTORIAL"),
                   finish = Loc.T("Finish the tutorial to reach the home screen.");
            // (As wide as its longest line needs in the language in use.)
            float w = Mathf.Max(TextFit.Wide(460f, heading, _label, 60f), TextFit.Wide(460f, new[] { carryOn, canLeave ? leave : null }, _bigButton, 100f));
            if (!canLeave) w = TextFit.Wide(w, finish, _seedInfo, 40f);
            w = Mathf.Min(w, UiScale.W - 40f);
            float h = canLeave ? 330f : 270f;
            var panel = new Rect((UiScale.W - w) / 2f, (UiScale.H - h) / 2f, w, h);
            UiLook.Panel(panel, new Color(0f, 0f, 0f, 0.82f));
            TextFit.Label(new Rect(panel.x, panel.y + 22, panel.width, 36), heading, _label);
            float x = panel.x + 40f, bw = w - 80f;
            if (PadNav.Button(new Rect(x, panel.y + 90f, bw, 64f), carryOn, _bigButton)) Continue();
            if (canLeave)
            {
                if (PadNav.Button(new Rect(x, panel.y + 170f, bw, 64f), leave, _bigButton)) LeaveTutorial();
            }
            else
            {
                _seedInfo.normal.textColor = new Color(0.75f, 0.75f, 0.82f);
                TextFit.Label(new Rect(panel.x, panel.y + 166f, panel.width, 26f), finish, _seedInfo);
            }
            TextFit.Label(new Rect(panel.x, panel.yMax - 50, panel.width, 30), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to continue"), _body);
        }

        void LeaveTutorial()
        {
            Paused = false;
            Time.timeScale = 1f;
            PausedToHome?.Invoke();
            _tutorial.End(finished: false);
        }

        // ---------------- Settings menu (top left of the home page) ----------------

        static readonly Rect SettingsButton = new Rect(16f, 16f, 64f, 56f);
        const float SettingsItemH = 56f;
        const int ItemMute = 0, ItemGameSettings = 1, ItemLanguage = 2, ItemTutorial = 3, ItemFeedback = 4, ItemHelp = 5, ItemCredits = 6, ItemQuit = 7;
        static readonly int SettingsItems = WebEdition.On ? 3 : 8;

        // The web has only Mute, Tutorial and Help (no settings, language, feedback, credits or quitting): their places in the list.
        static bool ItemShown(int item) => !WebEdition.On || item == ItemMute || item == ItemTutorial || item == ItemHelp;
        static int ItemSlot(int item) => !WebEdition.On ? item : item == ItemMute ? 0 : item == ItemTutorial ? 1 : 2;

        // The menu is as wide as its longest item in the language in use (never narrower than in English).
        float _settingsItemW = 300f;

        Rect SettingsItem(int i) => new Rect(SettingsButton.x, SettingsButton.yMax + 10f + ItemSlot(i) * (SettingsItemH + 8f), _settingsItemW, SettingsItemH);

        int _settingsReturn = -1;   // the settings-menu item whose window is open (-1 none)

        /// <summary>
        /// A window opened from the settings menu has closed (B or its CLOSE button): with a controller,
        /// the menu opens again with the highlight on that item, rather than dropping you on the home page.
        /// </summary>
        void SettingsReturnCheck()
        {
            if (_settingsReturn < 0) return;
            bool stillOpen = _settingsReturn == ItemGameSettings ? _gameSettingsWindow : _settingsReturn == ItemQuit ? _quitWindow : _helpWindow;
            if (stillOpen && IsOpen) return;
            int item = _settingsReturn;
            _settingsReturn = -1;
            if (!IsOpen || !PadInput.UsingGamepad) return;
            _settingsOpen = true;
            PadNav.FocusNear(ToScreenRect(SettingsItem(item)));
        }

        /// <summary>A home-screen rect (GUI units, no clipping) in screen pixels, for aiming the highlight.</summary>
        static Rect ToScreenRect(Rect r) => new Rect(r.x * UiScale.Factor, r.y * UiScale.Factor, r.width * UiScale.Factor, r.height * UiScale.Factor);

        /// <summary>
        /// The menu button (three bars) and, when open, its items: Mute, Gameplay Settings, Language
        /// (which opens the list of languages beside the menu), Tutorial, Feedback, Help, Credits &amp;
        /// Privacy and Quit (Quit asks first).
        /// </summary>
        void DrawSettingsMenu(bool enabled)
        {
            var was = GUI.enabled;
            GUI.enabled = enabled;
            if (PadNav.Button(SettingsButton, GUIContent.none, _midButton)) { _settingsOpen = !_settingsOpen; _languageOpen = false; }
            // Three bars.
            var bar = new Color(1f, 1f, 1f, enabled ? 0.95f : 0.4f);
            for (int i = 0; i < 3; i++)
                UiLook.Chip(new Rect(SettingsButton.center.x - 15f, SettingsButton.center.y - 11f + i * 10f, 30f, 4f), bar, 2f);
            GUI.enabled = was;
            if (!enabled) { _settingsOpen = false; _languageOpen = false; return; }
            if (!_settingsOpen) { _languageOpen = false; return; }

            var labels = SettingsLabels();
            _settingsItemW = TextFit.Wide(300f, labels, _midButton, 76f, UiScale.W - 80f); // (76: room for the globe on the Language item, and the same on the other side)
            var list = SettingsList;
            UiLook.Popup(list, new Color(0.06f, 0.06f, 0.09f, 0.97f));
            int navLayer = PadNav.PushFront(); // (in front of the page, which is drawn after it)
            if (PadNav.Button(SettingsItem(ItemMute), labels[ItemMute], _midButton)) { _languageOpen = false; SetMuted(!Muted); }
            if (ItemShown(ItemGameSettings) && PadNav.Button(SettingsItem(ItemGameSettings), labels[ItemGameSettings], _midButton)) { OpenGameSettings(); _settingsReturn = ItemGameSettings; }
            if (ItemShown(ItemLanguage) && PadNav.Button(SettingsItem(ItemLanguage), labels[ItemLanguage], _languageOpen ? _toggleOn : _midButton))
            {
                _languageOpen = !_languageOpen;
                if (_languageOpen && PadInput.UsingGamepad) PadNav.FocusNear(ToScreenRect(LanguageItem(Loc.Current)));
            }
            if (ItemShown(ItemLanguage)) DrawGlobe(SettingsItem(ItemLanguage), 1f);
            if (PadNav.Button(SettingsItem(ItemTutorial), labels[ItemTutorial], _midButton)) StartTutorial(fromSettings: true);
            if (ItemShown(ItemFeedback) && PadNav.Button(SettingsItem(ItemFeedback), labels[ItemFeedback], _midButton)) { _settingsOpen = false; SteamService.OpenStorePage(); }
            if (PadNav.Button(SettingsItem(ItemHelp), labels[ItemHelp], _midButton)) { _settingsOpen = false; _creditsPage = false; _helpWindow = true; _helpScroll = Vector2.zero; _settingsReturn = ItemHelp; }
            if (ItemShown(ItemCredits) && PadNav.Button(SettingsItem(ItemCredits), labels[ItemCredits], _midButton)) { OpenCredits(); _settingsReturn = ItemCredits; }
            if (ItemShown(ItemQuit) && PadNav.Button(SettingsItem(ItemQuit), labels[ItemQuit], _midButton)) { _settingsOpen = false; OpenQuitWindow(); _settingsReturn = ItemQuit; } // (the Quit game? window confirms)

            // The languages, beside the menu: each in its own name; picking one switches at once.
            var languages = LanguageList;
            if (_settingsOpen && _languageOpen)
            {
                UiLook.Popup(languages, new Color(0.06f, 0.06f, 0.09f, 0.97f));
                var names = Loc.Names;
                for (int i = 0; i < names.Length; i++)
                    if (PadNav.Button(LanguageItem(i), Loc.Keep(names[i]), i == Loc.Current ? _toggleOn : _midButton) && i != Loc.Current)
                    {
                        Loc.Set(i);
                        break; // (the menu's own text has just changed language: drawn afresh next pass)
                    }
            }
            PadNav.PopFront(navLayer);
            if (!_settingsOpen) _languageOpen = false;

            // A click anywhere else closes the menu (and does nothing else).
            var ev = Event.current;
            if (ev.type == EventType.MouseDown && !list.Contains(ev.mousePosition) && !SettingsButton.Contains(ev.mousePosition)
                && !(_languageOpen && languages.Contains(ev.mousePosition)))
            {
                _settingsOpen = false;
                _languageOpen = false;
                ev.Use();
            }
        }

        Rect SettingsList => new Rect(SettingsButton.x - 6f, SettingsButton.yMax + 4f, _settingsItemW + 12f, SettingsItems * (SettingsItemH + 8f) + 8f);

        string[] SettingsLabels() => new[]
        {
            Muted ? Loc.T("UNMUTE") : Loc.T("MUTE"), Loc.T("GAMEPLAY SETTINGS"), Loc.T("LANGUAGE"), Loc.T("TUTORIAL"), Loc.T("FEEDBACK"),
            Loc.T("HELP"), Loc.T("CREDITS & PRIVACY"), Loc.T("QUIT"),
        };

        // ---------------- The language list (opened from the menu's Language item) ----------------

        bool _languageOpen;
        const float LanguageRowH = 46f, LanguageGap = 6f;

        public bool LanguageListOpen => _languageOpen;

        /// <summary>Esc / B with the language list open: it closes, and the highlight goes back to the Language item. True if it was open.</summary>
        bool LanguageBack()
        {
            if (!_languageOpen) return false;
            _languageOpen = false;
            if (PadInput.UsingGamepad) PadNav.FocusNear(ToScreenRect(SettingsItem(ItemLanguage)));
            return true;
        }

        // The list's shape: as many rows as fit the screen's height, in as many columns as that takes;
        // each column as wide as the longest name.
        void LanguageGrid(out int rows, out int columns, out float columnW)
        {
            int n = Loc.Names.Length;
            int most = Mathf.Max(1, Mathf.FloorToInt((UiScale.H - 24f - 12f) / (LanguageRowH + LanguageGap)));
            columns = Mathf.Max(1, Mathf.CeilToInt(n / (float)most));
            rows = Mathf.CeilToInt(n / (float)columns);
            columnW = TextFit.Wide(230f, Loc.Names, _midButton, 36f);
        }

        Rect LanguageList
        {
            get
            {
                LanguageGrid(out int rows, out int columns, out float columnW);
                float w = columns * columnW + (columns - 1) * LanguageGap + 12f, h = rows * (LanguageRowH + LanguageGap) - LanguageGap + 12f;
                var menu = SettingsList;
                float y = Mathf.Clamp(SettingsItem(ItemLanguage).y - 6f, 12f, Mathf.Max(12f, UiScale.H - 12f - h));
                return new Rect(menu.xMax + 10f, y, w, h);
            }
        }

        Rect LanguageItem(int i)
        {
            LanguageGrid(out int rows, out _, out float columnW);
            var list = LanguageList;
            return new Rect(list.x + 6f + (i / rows) * (columnW + LanguageGap), list.y + 6f + (i % rows) * (LanguageRowH + LanguageGap), columnW, LanguageRowH);
        }

        /// <summary>
        /// A small globe at the left of the Language item, so the item can be found in a language you
        /// can't read. The familiar globe logo (user, 2026-11-27): the rim, and evenly spaced lines of
        /// longitude (the middle one, and an oval half the globe's width, so they sit at even steps across
        /// it) and latitude (the equator, and one halfway up and down, each cut off at the rim).
        /// </summary>
        static void DrawGlobe(Rect item, float alpha)
        {
            const float d = 28f;
            var ring = new Rect(item.x + 17f, item.center.y - d / 2f, d, d);
            var keep = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, 0.92f * alpha);
            GUI.DrawTexture(ring, GlobeTexture);
            GUI.color = keep;
        }

        static Texture2D s_globe;

        /// <summary>The globe drawn once, smooth-edged, white on clear (tinted as it's drawn).</summary>
        static Texture2D GlobeTexture
        {
            get
            {
                if (s_globe != null) return s_globe;
                const int s = 128;
                const float R = s / 2f - 5f;                  // (the rim's middle, a little in from the edge)
                const float rim = 4.6f, line = 3.4f;          // (half-thicknesses, in texture pixels: 2 px and 1.5 px at 28 px across)
                var px = new Color32[s * s];
                for (int j = 0; j < s; j++)
                for (int i = 0; i < s; i++)
                {
                    float x = i + 0.5f - s / 2f, y = j + 0.5f - s / 2f, r = Mathf.Sqrt(x * x + y * y);
                    // How far from each line, in pixels.
                    float dist = Mathf.Abs(r - R) - (rim - line);                   // the rim (thicker: drawn as a line pushed out)
                    if (r < R)
                    {
                        dist = Mathf.Min(dist, Mathf.Abs(x));                         // the middle meridian
                        dist = Mathf.Min(dist, Mathf.Abs(y));                         // the equator
                        dist = Mathf.Min(dist, Mathf.Abs(Mathf.Abs(y) - R * 0.5f));   // latitudes halfway up and down
                        // The meridians half the width out: an ellipse 0.5 R across, R tall (distance by its gradient).
                        float a = R * 0.5f, b = R;
                        float k0 = Mathf.Sqrt(x * x / (a * a) + y * y / (b * b));
                        float k1 = Mathf.Sqrt(x * x / (a * a * a * a) + y * y / (b * b * b * b));
                        if (k1 > 1e-5f) dist = Mathf.Min(dist, Mathf.Abs(k0 * (k0 - 1f) / k1));
                    }
                    float cover = Mathf.Clamp01(line + 0.5f - dist);
                    if (r > R + rim + 1f) cover = 0f;
                    px[j * s + i] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(cover * 255f));
                }
                s_globe = new Texture2D(s, s, TextureFormat.RGBA32, true) { name = "LanguageGlobe", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
                s_globe.SetPixels32(px);
                s_globe.Apply(true, true);
                return s_globe;
            }
        }

        /// <summary>
        /// The menu painted again over any window drawn after it (the lobby, the seed window...), so it
        /// always shows on top. Paint only: its clicks were taken when it was drawn first, under the
        /// windows. With the menu shut, the button is also put in the top window's controller layer,
        /// so a controller can reach it from inside a window.
        /// </summary>
        void DrawSettingsMenuOnTop()
        {
            if (Event.current.type != EventType.Repaint) return;
            if (!_settingsOpen) PadNav.Target(SettingsButton);
            MenuFace(SettingsButton, "", _midButton);
            for (int i = 0; i < 3; i++)
                UiLook.Chip(new Rect(SettingsButton.center.x - 15f, SettingsButton.center.y - 11f + i * 10f, 30f, 4f), new Color(1f, 1f, 1f, 0.95f), 2f);
            if (!_settingsOpen) return;
            UiLook.Popup(SettingsList, new Color(0.06f, 0.06f, 0.09f, 0.97f));
            var labels = SettingsLabels();
            for (int i = 0; i < labels.Length; i++) if (ItemShown(i)) MenuFace(SettingsItem(i), labels[i], i == ItemLanguage && _languageOpen ? _toggleOn : _midButton);
            if (ItemShown(ItemLanguage)) DrawGlobe(SettingsItem(ItemLanguage), 1f);
            if (!_languageOpen) return;
            UiLook.Popup(LanguageList, new Color(0.06f, 0.06f, 0.09f, 0.97f));
            var names = Loc.Names;
            for (int i = 0; i < names.Length; i++) MenuFace(LanguageItem(i), Loc.Keep(names[i]), i == Loc.Current ? _toggleOn : _midButton);
        }

        /// <summary>A menu button's look (background, hover and text) with no click handling.</summary>
        void MenuFace(Rect r, string text, GUIStyle style)
        {
            bool was = GUI.enabled;
            GUI.enabled = true;
            UiLook.Back(r, style);
            int keep = TextFit.Shrink(r, ref text, style);
            style.Draw(r, new GUIContent(text), r.Contains(Event.current.mousePosition), false, false, false);
            TextFit.Restore(style, keep);
            GUI.enabled = was;
        }

        // ---------------- Help window ----------------

        GUIStyle _helpHeading, _helpBody;

        string HelpText()
        {
            bool pad = PadInput.UsingGamepad;
            string fwd = KeyBindings.Hint(GameAction.WalkForward), left = KeyBindings.Hint(GameAction.TurnLeft),
                   right = KeyBindings.Hint(GameAction.TurnRight), back = KeyBindings.Hint(GameAction.TurnAround),
                   map = KeyBindings.Hint(GameAction.Map), restart = KeyBindings.Hint(GameAction.Restart),
                   newMaze = KeyBindings.Hint(GameAction.NewMaze),
                   pause = pad ? PadMap.Name(PadMap.Get(PadAction.Pause)) : KeyBindings.Hint(GameAction.TitleScreen),
                   view = KeyBindings.Hint(GameAction.FirstPerson);
            return
                Loc.T("•  The maze exists in several parallel dimensions at once (2 to 9). Each has its own walls, and you're always in the same spot in all of them.") + "\n" +
                (pad
                    ? Loc.F($"•  Push the left stick (or D-pad) up to walk forward, or hold {PadMap.Name(PadMap.Get(PadAction.WalkHold))}. Left and right turn, down turns around. You always face north, east, south or west.")
                    : Loc.F($"•  Hold {fwd} to walk forward (tap for one step). {left} and {right} turn, {back} turns around. You always face north, east, south or west.")) + "\n" +
                (pad
                    ? Loc.F($"•  Flick the right stick toward a dimension's number on a number pad (7 up-left, 8 up, 9 up-right, 4 left, 6 right, 1 down-left, 2 down, 3 down-right; click the stick for 5), the same however many dimensions there are, or use {PadMap.Name(PadMap.Get(PadAction.PrevDimension))} / {PadMap.Name(PadMap.Get(PadAction.NextDimension))}, to shift into it. A wall in front of you here may be open there. Shifting never stops you moving.")
                    : Loc.T("•  Press a dimension's number key (1 to 9) to shift into it. A wall in front of you here may be open there. Shifting never stops you moving.")) + "\n" +
                (pad
                    ? Loc.F($"•  The maps (top left) show every dimension, numbered like a number pad. The white frame is your dimension, the white dot is you, green is the start, gold the goal. Hold {map} or {PadMap.Name(PadMap.Get(PadAction.PeekMap))} to see the full map.")
                    : Loc.F($"•  The maps (top left) show every dimension, numbered like a number pad. The white frame is your dimension, the white dot is you, green is the start, gold the goal. Hold {map} to see the full map.")) + "\n" +
                (pad
                    ? Loc.F($"•  {PadMap.Name(PadMap.Get(PadAction.Zoom))} changes the zoom. All the way out, the whole maze is in view and the left stick steers by the screen: push it the way you want to go.")
                    : Loc.F($"•  The mouse wheel zooms. All the way out, the whole maze is in view and the keys steer by the screen: {fwd} up, {right} right, {back} down, {left} left. All the way in is first person.")) + "\n" +
                (pad ? "" : Loc.T("•  In the close and mid views, move the mouse to swing the camera round your runner. Left-click, or leave the mouse still for 5 seconds, to bring the view home.") + "\n") +
                Loc.T("•  Reach the gold goal. The clock starts on your first step. \"Min shifts\" is the fewest shifts the maze can be solved in: match it for a perfect run.") + "\n" +
                Loc.T("•  On the home screen, pick the maze size, difficulty, number of dimensions, shape and mode, then START. Difficulty sets how many shifts a maze needs. Master adds holes: walk or shift onto one and you fall back to the start.") + "\n" +
                Loc.T("•  Every maze has a seed code (shown top right). Share it, and load one with SEED on the home screen.") + "\n" +
                Loc.F($"•  {restart} restarts the maze, {newMaze} opens the new maze menu, {view} switches to first person, {pause} stops the clock and asks before you leave.");
        }

        static string ChallengesText() =>
            Loc.T("•  CHALLENGES (on the home screen, beside APPEARANCE): everyone in the world gets the same mazes, and their seeds are never shown.") + "\n" +
            Loc.T("•  Daily: a new maze every day (UTC), any size, difficulty and shape, 3 to 9 dimensions, always a Challenge mode. Play it as often as you like (hold the Restart key, or View on a controller, for 1 s to start again); your best run counts. Solve it on days in a row for a streak, and with the fewest shifts for a perfect day.") + "\n" +
            Loc.F($"•  Monthly: four mazes, one opening each week (the 1st, 8th, 15th and 22nd): a gentle start, then a harder challenge in week 3, and anything goes in week 4 (always all 9 dimensions). You get {ChallengeMazes.MonthlyTries} tries at each and your best score counts; the clock can't be paused and leaving ends the run. Score = time plus a penalty for each shift over the fewest; your four scores are added up on the month's world leaderboard.") + "\n" +
            Loc.T("•  When a month ends, finishing in the top half earns a placing title for it (top 50%, top 10%, top 10, or 1st). Solving all four mazes earns that month's own title.");

        static string ArcadeText() =>
            Loc.T("•  MULTIPLAYER > MULTIPLAYER ARCADE: matchmaking for a Party Night with strangers (5 rounds of different arcade modes, running scoreboard). The lobby waits for 4 players, then counts down 60 seconds (15 seconds once all 8 are in); if it drops below 4, the countdown stops until there are 4 again. Pick MATCH TYPE: Unranked, just for fun (bots can fill empty places), or Ranked, no bots, where the final scoreboard counts as one ranked match: a top-three finish (never last) goes on Ranked Podiums. Ranked arcade never changes your ELO. A private lobby can still play any single arcade mode, or a Party Night, with friends.") + "\n" +
            Loc.T("•  Solo: pick any arcade mode on the home screen's MODE menu and press START to play it offline, with bots in the other 7 places. Each round rolls its own map (the maze settings are greyed out); PLAY AGAIN starts the next one with the same bots.") + "\n" +
            Loc.T("•  In the arcade, every dimension is a whole different maze, open enough to roam without shifting (shift for shortcuts or to escape). Difficulty is Normal, Hard or Expert: harder keeps more walls.") + "\n" +
            Loc.T("•  Coin Rush: 3 minutes. Every 15 s, 5 silver coins (5 points) appear in each dimension; every 30 s, one huge gold coin (50). There are always holes: a fall loses half your coins.") + "\n" +
            Loc.T("•  Key Heist: one key. Grab it, or catch whoever holds it in their dimension to steal it (they're safe for 5 s after taking it). The goal appears at 3:00: reach it holding the key to win.") + "\n" +
            Loc.T("•  King of the Dimension: Medium or Large mazes, always 9 dimensions. A zone appears in one dimension for 30 s, then moves. Get there first for the most points. 5 minutes; most points wins.") + "\n" +
            Loc.T("•  Collapse: race to the goal through 9 dimensions, each cut into small walled areas, so the goal takes 4 (Normal) to 8 (Expert) shifts to reach. Large or Huge mazes. From 0:15, every 15 s one collapses for good (its map flashes red first). Caught in it, or cut off from the goal? Back to the start. Placings go by finish time plus triple the usual penalty for each extra shift (Normal 6 s, Hard 4.5 s, Expert 3 s).") + "\n" +
            Loc.T("•  The Minotaur: one player is the Minotaur (faster, taps the Action key to charge through walls and burst out the other side, holds it to roar and see every runner for 3 s, sees runners in its dimension, their scent and every thread picked up, and shifts in half a second). Runners, all gladiators, collect their own 7 threads (shown on their map) and hold the Action key for 7 s at their dimension's door to escape (a horn tells the Minotaur); each dimension has one door and one lever. Runners can't shift again for 7 s after shifting. Caught runners are caged in the middle of the ring (30 s the first time, 45 s the second, 60 s after that; a countdown shows over their head) and drop half their threads; holding a lever for 3 s frees whoever is next to go when the pull is done (caged longest, of those whose wait is up), so two runners pulling at once free two. A round lasts up to 10:00 and ends sooner once no runner is free; escaped runners place first, then the Minotaur, then runners still free, then the caged. Freeing someone earns you a thread, and each rescue counts as escaping 20 s sooner when places are decided.") + "\n" +
            Loc.T("•  Prop Hunt: on a Small 9-dimension maze, hiders are disguised as props from a random skin (the Action key changes it, 3 times), move 25% faster, and glow (brighter and brighter over 15 s) once they've spent 30 s in one dimension, so they keep shifting (no shifting again for 5 s after a shift); one seeker waits 20 s, then guess props with the Action key (as often as you like, but a wrong one freezes you for 2 s). Found hiders become seekers.") + "\n" +
            Loc.T("•  Hot Potato: one bomb on a 20 s fuse; catch someone to pass it and reset the fuse (no passing straight back for 10 s, and one pass per 0.5 s). From 3:00 the fuse never resets, you can pass to anyone, and one pass per 1 s. The carrier sees everyone on the maps; everyone else sees only runners in their own dimension. The carrier runs 25% faster. When it blows, the carrier is out; last one standing wins. Small or Medium maps.") + "\n" +
            Loc.T("•  Thin Ice: an open arena. Every tile you leave drops a second later, in that dimension only (stand still 3 s and yours cracks too). Shift to find floor; fall and you're out. From 3:00 the edge melts. Last one standing wins.") + "\n" +
            Loc.T("•  Trails: a Large open arena with 9 dimensions. You never stop running: you steer and shift, and being stopped against the arena edge for 2 s in all costs a life. You leave a trail behind you (your last 10 tiles, in the dimension you left them in). You have 3 lives: running into any trail, your own included, or into another runner costs one, and so does shifting onto a trail. Each life someone loses to your trail is a takedown, and grows your trail by 5 tiles. After a lost life your trail is gone and you start again on a safe tile, waiting there until you steer (2 s at most). From 3:00 a dimension collapses every 20 s; being caught in one costs a life. Last one with lives left wins; for the other places, each takedown counts as lasting 20 s longer. You can't turn to face straight back into your own trail.") + "\n" +
            Loc.F($"•  Party Night: {MatchSettings.PartyRounds} rounds, each a different arcade mode, with a running scoreboard (10, 7, 5, 4, 3, 2, 1 points by placing; players who tie each get the full points for that place, and in Infected the survivors share 1st, then zombies by their score clock, which counts up while you survive, down once you are a zombie and gains 1 minute a catch, the first zombie starting at 3 minutes; in The Minotaur the runners place among themselves and the Minotaur scores up to 10 for the share of runners it kept from escaping) and a podium at the end.") + "\n" +
            Loc.T("•  Infected: Medium or Large mazes, 9 dimensions, one zombie, 25% faster. Catch a survivor in your dimension and they join the horde. Survivors last 3:00 (+0:30 per infection); shift dimensions to hide.");

        static string ProgressText() =>
            Loc.T("•  APPEARANCE: choose a maze skin, a runner and a colour palette (the Standard palette's colours can be customised, or set to colour-blind safe colours). TITLES: wear a title you've earned; every title shows what earns it.") + "\n" +
            Loc.T("•  Titles you earn become accolade ribbons, and unlock Steam achievements. LEADERBOARDS show world times, ratings, your records and anyone's accolades.") + "\n" +
            Loc.T("•  Every maze skin and runner comes with the game.");

        string SettingsText()
        {
            return
                Loc.T("•  The menu (top left) has Mute, Gameplay Settings, Language (the globe: pick the game's language from the list), this tutorial again, Feedback, Help, Credits & Privacy and Quit.") + "\n" +
                Loc.T("•  GAMEPLAY SETTINGS: display (mode, resolution with AUTO DETECT, VSync, frame rate limit, FPS counter), graphics, audio, camera (first-person field of view, head bob, zoom speed), interface size, accessibility (colour-blind palette, reduce flashing), error reports, and Streamer mode (hides lobby codes on screen so viewers can't join uninvited).") + "\n" +
                Loc.T("•  CONTROLS (home screen): change any key or mouse button. CONTROLLER LAYOUT there shows the controller's buttons (Xbox, PlayStation or Steam Deck) and how the right stick picks a dimension.") + "\n" +
                Loc.F($"•  Controllers (Xbox, PlayStation, Steam Deck) work everywhere: in menus the D-pad or left stick moves between buttons, {PadInput.Name(PadControl.A)} selects and {PadInput.Name(PadControl.B)} goes back. Controller buttons can't be changed yet.") + "\n" +
                Loc.F($"•  Typing with a controller: highlight a text box and press {PadInput.Name(PadControl.A)} for the on-screen keyboard ({PadInput.Name(PadControl.X)} backspace, {PadInput.Name(PadControl.Y)} space, {PadInput.Name(PadControl.B)} close). With a mouse, double-click a text box to bring it up.");
        }

        static string ModesText() =>
            Loc.T("•  Normal: the basic game. Restart any time; Esc stops the clock and asks before you leave.") + "\n" +
            Loc.T("•  Challenge: the map stays black until the clock starts (opening the full map starts it). No restarts, Esc doesn't stop the clock, and leaving ends the run. The seed is hidden until you solve it.") + "\n" +
            Loc.T("•  Hardcore: the maps show only each dimension's outline, with no inner walls (Master holes still show). The seed is hidden until you solve it, so leaving ends the run.") + "\n" +
            Loc.T("•  Hardcore Challenge: Hardcore and Challenge rules together.") + "\n" +
            Loc.T("•  Locked: a plasma field guards the goal. Find the key (cyan on the map) to lower it.") + "\n" +
            Loc.T("•  Locked Challenge, Locked Hardcore and Locked Hardcore Challenge: Locked, plus those rules.");

        static string OnlineText() =>
            Loc.T("•  Private lobby: friends join with a 6-letter code or a Steam invite, and the host starts the race. The host can change the game setup in the lobby at any time between rounds (everyone's lobby follows), and start a 60-second finish timer from the pause menu. The host can also kick a player (the cross by their name: they can come back) or block them (the circle: they're removed and can't rejoin that lobby; a new lobby starts with nobody blocked).") + "\n" +
            Loc.T("•  Matchmaking: race strangers, Ranked or Unranked. You pick the difficulty; each race's maze is rolled at random. Score = time plus a penalty for each shift over the minimum. Ranked uses Challenge rules and has its own rating for each difficulty.") + "\n" +
            Loc.T("•  Bots (Unranked): if everyone in the lobby allows them and nobody new joins for 60 seconds, bots marked BOT fill the empty places. They race at a human pace and never affect ratings.") + "\n" +
            Loc.T("•  In matchmaking races: the race ends 3× the winner's time (at least 5 minutes) after they finish; 45 seconds without moving puts you out; there's a shift limit; and once half the players have finished you can forfeit.") + "\n" +
            Loc.F($"•  Voice chat: in a private lobby everyone hears everyone the whole time, in every dimension, whatever the mode. In unranked matchmaking races it's the same. In ranked races voice is only for the lobby, the results and players who've finished and are watching: while you race your microphone is off and you hear nobody. Multiplayer Arcade matchmaking: each mode has its own rules. King of the Dimension, Key Heist and Coin Rush: everyone hears everyone, the whole time. Thin Ice, Trails and Collapse: players still in hear each other in every dimension, and players who are out (fallen, out of lives, or finished) talk only with each other. Infected: zombies talk with every zombie and survivors with every survivor, in any dimension; survivors also hear zombies in their own dimension (louder as they close in), but zombies never hear survivors. Hot Potato too: whoever holds the bomb hears nobody; players still in hear each other and the bomb carrier in every dimension; players who are out talk only with each other. The Minotaur: runners hear each other and caged players in every dimension, and talk with the Minotaur only while it's in their dimension; caged players talk only with each other (the Minotaur can hear them, they can't hear it). Prop Hunt: seekers talk with every seeker in any dimension and never hear the props; props hear the props and seekers in their own dimension (louder up close). A found prop becomes a seeker and joins the seekers' chat. In the lobby and on the results everyone hears each other. Your microphone is off until you pick Open mic or Push to talk (hold {TalkKey()}): the lobby asks the first time, and it's in Gameplay Settings (Audio). The speaker by a player's name lights up while they talk; click it to mute them. In a race, the pause menu lists everyone's speaker.") + "\n" +
            Loc.T("•  Reporting: the flag beside a player's speaker reports them. Pick what happened; they're muted for you and their Steam profile opens, where you can block them or report them to Steam. Anyone you've raced is also in Steam's Recent players list afterwards.");

        void DrawHelpWindow()
        {
            if (_helpHeading == null)
            {
                _helpHeading = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
                _helpHeading.normal.textColor = Gold;
                _helpBody = new GUIStyle(GUI.skin.label) { fontSize = 21, wordWrap = true, alignment = TextAnchor.UpperLeft };
                _helpBody.padding = new RectOffset(0, 0, 0, 0);
                _helpBody.normal.textColor = Color.white;
            }
            float w = Mathf.Min(1100f, UiScale.W - 60f), h = Mathf.Min(900f, UiScale.H - 60f);
            var win = MpWindow(w, h);
            TextFit.Label(new Rect(win.x, win.y + 18f, win.width, 32f), _creditsPage ? Loc.T("CREDITS & PRIVACY") : Loc.T("HELP"), _label);

            var sections = _creditsPage
                ? new[] { (Loc.T("CREDITS"), CreditsText()), (Loc.T("PRIVACY"), PrivacyText()), (Loc.T("LICENCES"), LicencesText()) }
                : new[] { (Loc.T("HOW TO PLAY"), HelpText()), (Loc.T("MODES"), ModesText()), (Loc.T("CHALLENGES"), ChallengesText()), (Loc.T("ONLINE"), OnlineText()),
                          (Loc.T("MULTIPLAYER ARCADE"), ArcadeText()), (Loc.T("APPEARANCE AND PROGRESS"), ProgressText()), (Loc.T("SETTINGS AND CONTROLLERS"), SettingsText()) };
            if (Demo.On && !_creditsPage)
            {
                var with = new (string, string)[sections.Length + 1];
                with[0] = (Loc.T("THE DEMO"), DemoHelpText());
                sections.CopyTo(with, 1);
                sections = with;
            }
            // The web: just the general idea of the game (how to play, and the maze modes).
            if (WebEdition.On && !_creditsPage) sections = new[] { (Loc.T("HOW TO PLAY"), HelpText()), (Loc.T("MODES"), ModesText()) };
            // A blank line between one point and the next (Help and Credits & Privacy alike).
            for (int i = 0; i < sections.Length; i++) sections[i] = (sections[i].Item1, sections[i].Item2.Replace("\n•", "\n\n•").TrimEnd());
            var view = new Rect(win.x + 30f, win.y + 64f, win.width - 60f, win.height - 64f - 96f);
            float textW = view.width - 24f;
            float contentH = 0f;
            foreach (var (_, text) in sections) contentH += 46f + _helpBody.CalcHeight(new GUIContent(text), textW) + 24f;

            PadScroll(ref _helpScroll, contentH - view.height);   // (the right stick scrolls)
            _helpScroll = GUI.BeginScrollView(view, _helpScroll, new Rect(0f, 0f, textW, contentH));
            float y = 0f;
            foreach (var (heading, text) in sections)
            {
                TextFit.Label(new Rect(0f, y, textW, 36f), heading, _helpHeading);
                y += 46f;
                float th = _helpBody.CalcHeight(new GUIContent(text), textW);
                TextFit.Label(new Rect(0f, y, textW, th), text, _helpBody);
                y += th + 24f;
            }
            GUI.EndScrollView();

            string close = Loc.T("CLOSE");
            float closeW = TextFit.Wide(220f, close, _bigButton, 40f, win.width - 80f);
            if (PadNav.Button(new Rect(win.center.x - closeW / 2f, win.yMax - 82f, closeW, 56f), close, _bigButton)) _helpWindow = false;
            TextFit.Label(new Rect(win.x, win.yMax - 24f, win.width, 20f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to close"), _body);
            SwallowOutside(win);
        }
    }
}
