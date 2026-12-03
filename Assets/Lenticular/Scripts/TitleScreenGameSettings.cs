using System.Collections.Generic;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The Gameplay Settings window (home screen menu): Display, Graphics, Audio and Camera.
    /// Every change applies at once and is saved. A change to the display mode or resolution asks
    /// "Keep these display settings?" and goes back on its own after 15 seconds (or on Revert / Esc),
    /// so a setting the monitor can't show never strands the player.
    /// </summary>
    public partial class TitleScreen
    {
        bool _gameSettingsWindow;
        Vector2 _gameSettingsScroll;
        string _gameSettingsHint;

        // Display change waiting for "Keep"?
        float _displayRevertAt = -1f;
        int _prevDisplayMode;
        Vector2Int _prevResolution;
        const float DisplayRevertSeconds = 15f;

        public bool GameSettingsOpen => _gameSettingsWindow;

        GUIStyle _gsRowLabel, _gsValue, _gsHeading, _gsHint, _gsArrow, _gsSmallButton;

        public void OpenGameSettings()
        {
            _settingsOpen = false;
            _gameSettingsWindow = true;
            _gameSettingsScroll = Vector2.zero;
        }

        void CloseGameSettings()
        {
            _gsOpenDrop = -1;
            if (_displayRevertAt > 0f) RevertDisplay();
            _gameSettingsWindow = false;
            GameSettings.Save();
        }

        /// <summary>Esc in the window: answers the display question first (as Revert), then closes.</summary>
        void GameSettingsBack()
        {
            if (_gsOpenDrop >= 0) _gsOpenDrop = -1;              // an open drop-down closes first
            else if (_displayRevertAt > 0f) RevertDisplay();
            else CloseGameSettings();
        }

        void ChangeDisplay(int mode, Vector2Int res)
        {
            if (_displayRevertAt < 0f) { _prevDisplayMode = GameSettings.DisplayModeIndex; _prevResolution = GameSettings.Resolution; }
            GameSettings.DisplayModeIndex = mode;
            GameSettings.Resolution = res;
            GameSettings.ApplyDisplay();
            _displayRevertAt = Time.unscaledTime + DisplayRevertSeconds;
        }

        void KeepDisplay() { _displayRevertAt = -1f; GameSettings.Save(); }

        void RevertDisplay()
        {
            _displayRevertAt = -1f;
            GameSettings.DisplayModeIndex = _prevDisplayMode;
            GameSettings.Resolution = _prevResolution;
            GameSettings.ApplyDisplay();
            GameSettings.Save();
        }

        void InitGameSettingsStyles()
        {
            if (_gsRowLabel != null) return;
            _gsRowLabel = new GUIStyle(GUI.skin.label) { fontSize = 19, alignment = TextAnchor.MiddleLeft };
            _gsRowLabel.normal.textColor = Color.white;
            _gsValue = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip };
            _gsHeading = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleLeft };
            _gsHeading.normal.textColor = Gold;
            _gsHint = new GUIStyle(GUI.skin.label) { fontSize = 17, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            _gsHint.normal.textColor = new Color(0.78f, 0.8f, 0.88f);
            _gsArrow = new GUIStyle(GUI.skin.button) { fontSize = 20, fontStyle = FontStyle.Bold };
            _gsSmallButton = new GUIStyle(GUI.skin.button) { fontSize = 15, fontStyle = FontStyle.Bold };
        }

        // ---------------- The window ----------------

        const float GsRowH = 50f, GsHeadH = 46f, GsColGap = 40f;

        void DrawGameSettingsWindow()
        {
            InitGameSettingsStyles();
            bool twoColumns = UiScale.W >= 1280f;
            float w = Mathf.Min(twoColumns ? 1220f : 700f, UiScale.W - 40f);
            // Content: left column Display + Graphics, right column Audio + Camera + Interface (one column on narrow screens).
            float leftH = 3 * GsHeadH + 11 * GsRowH + 32f, rightH = 4 * GsHeadH + 12 * GsRowH + 48f;
            float contentH = twoColumns ? Mathf.Max(leftH, rightH) : leftH + rightH;
            float h = Mathf.Min(contentH + 62f + 150f + 8f, UiScale.H - 40f);
            var win = MpWindow(w, h);
            TextFit.Label(new Rect(win.x, win.y + 16f, win.width, 34f), Loc.T("GAMEPLAY SETTINGS"), _label);

            bool asking = _displayRevertAt > 0f;
            var wasEnabled = GUI.enabled;
            GUI.enabled = wasEnabled && !asking;
            _gameSettingsHint = null;

            float colW = twoColumns ? (win.width - 60f - GsColGap) / 2f : win.width - 60f - 20f;
            var view = new Rect(win.x + 30f, win.y + 62f, win.width - 60f, win.height - 62f - 150f);
            _gsView = view;
            GsDropClick(); // (an open drop-down takes the click before anything under it)
            _gameSettingsScroll = GUI.BeginScrollView(view, _gameSettingsScroll, new Rect(0f, 0f, view.width - 20f, contentH));
            float y = DrawDisplaySection(0f, 0f, colW);
            y = DrawGraphicsSection(0f, y, colW);
            y = DrawAccessibilitySection(0f, y, colW);
            float rx = twoColumns ? colW + GsColGap : 0f, ry = twoColumns ? 0f : y;
            ry = DrawAudioSection(rx, ry, colW);
            ry = DrawCameraSection(rx, ry, colW);
            ry = DrawInterfaceSection(rx, ry, colW);
            DrawPrivacySection(rx, ry, colW);
            GUI.EndScrollView();

            // What the row under the pointer does.
            TextFit.Label(new Rect(win.x + 40f, win.yMax - 146f, win.width - 80f, 52f),
                _gameSettingsHint ?? Loc.T("Changes apply right away and are saved."), _gsHint);

            float bw = 260f, by = win.yMax - 86f;
            if (PadNav.Button(new Rect(win.center.x - bw - 12f, by, bw, 56f), Loc.T("RESET TO DEFAULTS"), _midButton)) GameSettings.ResetToDefaults();
            if (PadNav.Button(new Rect(win.center.x + 12f, by, bw, 56f), Loc.T("CLOSE"), _bigButton)) CloseGameSettings();
            TextFit.Label(new Rect(win.x, win.yMax - 26f, win.width, 22f), Loc.F($"{KeyBindings.Hint(GameAction.TitleScreen)} to close"), _body);
            GUI.enabled = wasEnabled;

            DrawGsDropList();
            if (asking) DrawDisplayConfirm(win);
            SwallowOutside(win);
        }

        float Heading(float x, float y, float w, string text)
        {
            TextFit.Label(new Rect(x, y + 6f, w, 34f), text, _gsHeading);
            Fill(new Rect(x, y + GsHeadH - 6f, w, UiScale.Hair(2f)), new Color(1f, 0.82f, 0.25f, 0.35f));
            return y + GsHeadH;
        }

        /// <summary>A list of names kept in English (GameSettings' *Names), translated for showing.</summary>
        static string[] GsTranslated(string[] names)
        {
            var shown = new string[names.Length];
            for (int i = 0; i < names.Length; i++) shown[i] = Loc.T(names[i]);
            return shown;
        }

        float DrawDisplaySection(float x, float y, float w)
        {
            y = Heading(x, y, w, Loc.T("DISPLAY"));
            // Display mode and resolution: drop-down menus (picking one asks "Keep these display settings?").
            var modeMenu = new DropMenu { title = Loc.T("Display mode"), headerText = Loc.T(GameSettings.DisplayModeNames[GameSettings.DisplayModeIndex]),
                options = GsTranslated(GameSettings.DisplayModeNames), selected = GameSettings.DisplayModeIndex,
                select = k => { if (k != GameSettings.DisplayModeIndex) ChangeDisplay(k, GameSettings.Resolution); } };
            GsDropRow(new Rect(x, y, w, GsRowH), GsDropMode, modeMenu, 0f,
                Loc.T("Borderless fills the screen as a window (quick alt-tab). Windowed runs in a window."));
            y += GsRowH;

            var sizes = GameSettings.Resolutions();
            var names = new string[sizes.Count];
            var native = GameSettings.NativeResolution;
            for (int i = 0; i < sizes.Count; i++) names[i] = sizes[i] == native ? Loc.F($"{sizes[i].x} × {sizes[i].y}   (your screen)") : $"{sizes[i].x} × {sizes[i].y}";
            int cur = Mathf.Max(0, sizes.IndexOf(GameSettings.Resolution));
            var resMenu = new DropMenu { title = Loc.T("Resolution"), headerText = $"{sizes[cur].x} × {sizes[cur].y}", options = names, selected = cur,
                select = k => { if (sizes[k] != GameSettings.Resolution) ChangeDisplay(GameSettings.DisplayModeIndex, sizes[k]); } };
            var resRow = new Rect(x, y, w, GsRowH);
            // The row holds the name, AUTO DETECT and the list. Where the words run longer than in English,
            // the button widens and the list's box gives up the room (never under 200).
            string autoText = Loc.T("AUTO DETECT");
            float autoW = TextFit.Wide(150f, autoText, _gsSmallButton, 16f, 210f);
            float boxW = Mathf.Min(300f, resRow.width * 0.55f);
            float nameRoom = resRow.width - boxW - autoW - 8f - 10f, nameW = TextFit.Width(resMenu.title, _gsRowLabel);
            if (nameW > nameRoom + 6f) boxW = Mathf.Max(200f, boxW - (nameW - nameRoom));
            GsDropRow(resRow, GsDropRes, resMenu, autoW + 8f,
                Loc.T("The size the game is drawn at. Your monitor's own size looks sharpest: AUTO DETECT picks it."), boxW);
            // Auto detect: your monitor's own size (sharpest).
            var auto = new Rect(resRow.xMax - boxW - autoW - 8f, resRow.y + 6f, autoW, resRow.height - 12f);
            if (PadNav.Button(auto, autoText, _gsSmallButton) && native != GameSettings.Resolution)
                ChangeDisplay(GameSettings.DisplayModeIndex, native);
            y += GsRowH;

            int vs = Cycler(new Rect(x, y, w, GsRowH), Loc.T("VSync"), new[] { Loc.T("Off"), Loc.T("On") }, GameSettings.VSync ? 1 : 0,
                Loc.T("Matches frames to the monitor's refresh: no tearing, slightly more input delay."));
            if ((vs == 1) != GameSettings.VSync) { GameSettings.VSync = vs == 1; GameSettings.ApplyFrameRate(); GameSettings.Save(); }
            y += GsRowH;

            var capNames = new string[GameSettings.FrameCaps.Length];
            for (int i = 0; i < capNames.Length; i++) capNames[i] = GameSettings.FrameCaps[i] == 0 ? Loc.T("Unlimited") : Loc.F($"{GameSettings.FrameCaps[i]} fps");
            int capIndex = Mathf.Max(0, System.Array.IndexOf(GameSettings.FrameCaps, GameSettings.FrameCap));
            var was = GUI.enabled;
            GUI.enabled = was && !GameSettings.VSync;
            int cap = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Frame rate limit"), GameSettings.VSync ? new[] { Loc.T("Set by VSync") } : capNames,
                GameSettings.VSync ? 0 : capIndex, Loc.T("The most frames per second drawn (with VSync off). Lower saves power and heat."));
            if (!GameSettings.VSync && cap != capIndex) { GameSettings.FrameCap = GameSettings.FrameCaps[cap]; GameSettings.ApplyFrameRate(); GameSettings.Save(); }
            GUI.enabled = was;
            y += GsRowH;

            int fps = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Show FPS"), new[] { Loc.T("Off"), Loc.T("On") }, GameSettings.ShowFps ? 1 : 0,
                Loc.T("Shows the frame rate (frames per second) in the bottom-right corner, in menus and in matches."));
            if ((fps == 1) != GameSettings.ShowFps) { GameSettings.ShowFps = fps == 1; GameSettings.Save(); }
            return y + GsRowH + 16f;
        }

        float DrawGraphicsSection(float x, float y, float w)
        {
            y = Heading(x, y, w, Loc.T("GRAPHICS"));
            var preset = GameSettings.CurrentPreset;
            bool custom = preset == GameSettings.Preset.Custom;
            var names = custom ? GsTranslated(GameSettings.PresetNames) : new[] { Loc.T("Low"), Loc.T("Medium"), Loc.T("High"), Loc.T("Ultra") };
            int p = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Quality preset"), names, (int)preset,
                Loc.T("Sets render scale, anti-aliasing and shadows together. Changing one of those makes it Custom."));
            if (p != (int)preset && p < 4) { GameSettings.UsePreset((GameSettings.Preset)p); GameSettings.Save(); }
            y += GsRowH;

            int scale = Slider(new Rect(x, y, w, GsRowH), Loc.T("Render scale"), GameSettings.RenderScale, 50, 150, 5, "%",
                Loc.T("Draws the 3D view at this share of the resolution. Below 100% runs faster but softer; above 100% is sharper but slower."));
            if (scale != GameSettings.RenderScale) { GameSettings.RenderScale = scale; GameSettings.ApplyGraphics(); }
            y += GsRowH;

            int aa = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Anti-aliasing"), GsTranslated(GameSettings.AntiAliasNames), GameSettings.AntiAliasing,
                Loc.T("Smooths jagged edges on walls and fences. Higher costs more performance."));
            if (aa != GameSettings.AntiAliasing) { GameSettings.AntiAliasing = aa; GameSettings.ApplyGraphics(); GameSettings.Save(); }
            y += GsRowH;

            int sh = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Shadows"), GsTranslated(GameSettings.ShadowNames), GameSettings.Shadows,
                Loc.T("Shadow sharpness and how far away they're drawn. Off is fastest."));
            if (sh != GameSettings.Shadows) { GameSettings.Shadows = sh; GameSettings.ApplyGraphics(); GameSettings.Save(); }
            return y + GsRowH + 16f;
        }

        float DrawAudioSection(float x, float y, float w)
        {
            y = Heading(x, y, w, Loc.T("AUDIO"));
            int master = Slider(new Rect(x, y, w, GsRowH), Loc.T("Master volume"), GameSettings.MasterVolume, 0, 100, 1, "%", Loc.T("The loudness of everything."));
            if (master != GameSettings.MasterVolume) { GameSettings.MasterVolume = master; GameSettings.ApplyAudio(); }
            y += GsRowH;

            int music = Slider(new Rect(x, y, w, GsRowH), Loc.T("Music volume"), GameSettings.MusicVolume, 0, 100, 1, "%", Loc.T("The loudness of the music."));
            if (music != GameSettings.MusicVolume) GameSettings.MusicVolume = music;
            y += GsRowH;

            int runner = Slider(new Rect(x, y, w, GsRowH), Loc.T("Runner sounds"), GameSettings.RunnerVolume, 0, 100, 1, "%",
                Loc.T("Your runner's own sounds: footsteps, wings, engines and the like."));
            if (runner != GameSettings.RunnerVolume) GameSettings.RunnerVolume = runner;
            y += GsRowH;

            int dyn = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Dynamic music"), new[] { Loc.T("Off"), Loc.T("On") }, GameSettings.DynamicMusic ? 1 : 0,
                Loc.T("An extra layer joins the music once your clock starts, urging you on."));
            if ((dyn == 1) != GameSettings.DynamicMusic) { GameSettings.DynamicMusic = dyn == 1; GameSettings.Save(); }
            y += GsRowH;

            int mute = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Mute all"), new[] { Loc.T("Off"), Loc.T("On") }, Muted ? 1 : 0, Loc.T("Silences the game (same as Mute in the menu)."));
            if ((mute == 1) != Muted) SetMuted(mute == 1);
            y += GsRowH;

            // Voice chat (online): how loud other players are, and how your own microphone works.
            int voice = Slider(new Rect(x, y, w, GsRowH), Loc.T("Voice chat volume"), VoiceChat.Volume, 0, 200, 5, "%",
                Loc.T("How loud other players' voices are in lobbies and matches. 0% turns their voices off."));
            if (voice != VoiceChat.Volume) VoiceChat.Volume = voice;
            y += GsRowH;

            // (Not chosen yet shows as Off: the microphone stays off until you pick.)
            int micNow = VoiceChat.Mode == VoiceMode.OpenMic ? 0 : VoiceChat.Mode == VoiceMode.PushToTalk ? 1 : 2;
            int mic = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Microphone"), new[] { Loc.T("Open mic"), Loc.T("Push to talk"), Loc.T("Off") }, micNow,
                Loc.F($"Open mic: on whenever you're in a lobby or match. Push to talk: only while you hold {TalkKey()}. Off: nobody hears you."));
            if (mic != micNow) { VoiceChat.Mode = mic == 0 ? VoiceMode.OpenMic : mic == 1 ? VoiceMode.PushToTalk : VoiceMode.Off; VoiceChat.MicMuted = false; }
            return y + GsRowH + 16f;
        }

        float DrawCameraSection(float x, float y, float w)
        {
            y = Heading(x, y, w, Loc.T("CAMERA"));
            int fov = Slider(new Rect(x, y, w, GsRowH), Loc.T("First-person field of view"), GameSettings.FirstPersonFov, 60, 110, 1, "°",
                Loc.T("How wide the first-person view is (vertical degrees). Wider shows more but can feel faster."));
            if (fov != GameSettings.FirstPersonFov) GameSettings.FirstPersonFov = fov;
            y += GsRowH;

            int bob = Slider(new Rect(x, y, w, GsRowH), Loc.T("Head bob"), GameSettings.HeadBob, 0, 100, 5, "%",
                Loc.T("The gentle bounce of the first-person view while walking. Turn it down if it causes motion sickness."));
            if (bob != GameSettings.HeadBob) GameSettings.HeadBob = bob;
            y += GsRowH;

            int zoom = Slider(new Rect(x, y, w, GsRowH), Loc.T("Zoom transition speed"), GameSettings.ZoomSpeed, 50, 200, 10, "%",
                Loc.T("How fast the camera swoops between the zoom views. 100% is the original speed."));
            if (zoom != GameSettings.ZoomSpeed) GameSettings.ZoomSpeed = zoom;
            return y + GsRowH + 16f;
        }

        // Turning the colour-blind palette on remembers the palette and Standard colours it replaced.
        const string PaletteBeforeColourBlindKey = "Lenticular.PaletteBeforeColourBlind";
        const string StandardBeforeColourBlindKey = "Lenticular.StandardBeforeColourBlind";

        float DrawAccessibilitySection(float x, float y, float w)
        {
            y = Heading(x, y, w, Loc.T("ACCESSIBILITY"));
            bool cb = world != null && world.PaletteIndex == 0 && Palettes.StandardIsColourBlind;
            int pick = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Colour-blind palette"), new[] { Loc.T("Off"), Loc.T("On") }, cb ? 1 : 0,
                Loc.T("The Standard palette in colours picked to stay easy to tell apart with any colour blindness (red-green or blue-yellow). The map also numbers every dimension."));
            if (world != null && (pick == 1) != cb) SetColourBlind(pick == 1);
            y += GsRowH;

            int rf = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Reduce flashing"), new[] { Loc.T("Off"), Loc.T("On") }, GameSettings.ReduceFlashing ? 1 : 0,
                Loc.T("Warnings that blink red (a dimension about to collapse, being tracked, the last seconds of a round) glow steadily instead, and titles don't flash."));
            if ((rf == 1) != GameSettings.ReduceFlashing) { GameSettings.ReduceFlashing = rf == 1; GameSettings.Save(); }
            return y + GsRowH + 16f;
        }

        /// <summary>
        /// On: the Standard palette takes the colour-blind colours (the same as the CUSTOM window's
        /// COLOUR-BLIND SAFE button) and is selected. Off: the colours and palette from before come back.
        /// </summary>
        void SetColourBlind(bool on)
        {
            if (on)
            {
                var hex = new string[Palettes.Standard.colors.Length];
                for (int i = 0; i < hex.Length; i++) hex[i] = ColorUtility.ToHtmlStringRGB(Palettes.Standard.colors[i]);
                PlayerPrefs.SetString(StandardBeforeColourBlindKey, string.Join(";", hex));
                PlayerPrefs.SetInt(PaletteBeforeColourBlindKey, world.PaletteIndex);
                Palettes.SetStandard(Palettes.ColourBlindColors);
                world.SetPalette(0);
            }
            else
            {
                var cols = (Color[])Palettes.Standard.defaultColors.Clone();
                var parts = PlayerPrefs.GetString(StandardBeforeColourBlindKey, "").Split(';');
                for (int i = 0; i < cols.Length && i < parts.Length; i++)
                    if (ColorUtility.TryParseHtmlString("#" + parts[i], out var c)) cols[i] = c;
                // (if those were the colour-blind colours too, go back to the built-in ones)
                bool same = true;
                for (int i = 0; i < cols.Length; i++) same &= ColorUtility.ToHtmlStringRGB(cols[i]) == ColorUtility.ToHtmlStringRGB(Palettes.ColourBlindColors[i]);
                Palettes.SetStandard(same ? Palettes.Standard.defaultColors : cols);
                world.SetPalette(PlayerPrefs.GetInt(PaletteBeforeColourBlindKey, 0));
                PlayerPrefs.DeleteKey(StandardBeforeColourBlindKey);
                PlayerPrefs.DeleteKey(PaletteBeforeColourBlindKey);
            }
            _paletteStamp++; // (the menu's maze previews repaint)
        }

        float DrawPrivacySection(float x, float y, float w)
        {
            y = Heading(x, y, w, Loc.T("PRIVACY"));
            int er = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Send error reports"), new[] { Loc.T("Off"), Loc.T("On") }, GameSettings.SendErrorReports ? 1 : 0,
                Loc.T("When the game's code hits an error, send a technical report (no Steam name or ID) so it can be fixed. See Credits & Privacy in the menu."));
            if ((er == 1) != GameSettings.SendErrorReports) { GameSettings.SendErrorReports = er == 1; GameSettings.Save(); }
            y += GsRowH;

            int sm = Cycler(new Rect(x, y, w, GsRowH), Loc.T("Streamer mode"), new[] { Loc.T("Off"), Loc.T("On") }, GameSettings.StreamerMode ? 1 : 0,
                Loc.T("Hides lobby codes on screen (yours and any you type), so viewers can't join your private lobby uninvited. SHOW reveals yours for a few seconds; COPY still works."));
            if ((sm == 1) != GameSettings.StreamerMode) { GameSettings.StreamerMode = sm == 1; GameSettings.Save(); }
            return y + GsRowH + 16f;
        }

        int? _hudScalePending; // while the slider is held: the interface only resizes when it's let go

        float DrawInterfaceSection(float x, float y, float w)
        {
            y = Heading(x, y, w, Loc.T("INTERFACE"));
            int shown = _hudScalePending ?? GameSettings.HudScale;
            int ui = Slider(new Rect(x, y, w, GsRowH), Loc.T("Interface scale"), shown, 75, 150, 5, "%",
                Loc.T("The size of all menus and the HUD. They already grow and shrink with your resolution; this makes them bigger or smaller on top."));
            if (ui != shown) _hudScalePending = ui;
            if (_hudScalePending.HasValue && _sliderDragging == 0)
            {
                GameSettings.HudScale = _hudScalePending.Value;
                GameSettings.Save();
                _hudScalePending = null;
            }
            return y + GsRowH + 16f;
        }

        // ---------------- Drop-down rows (display mode, resolution) ----------------
        // The header sits in the scrolling list of rows; its open list is drawn over the whole window
        // (after the scroll view, so it's never clipped) and takes the next click, wherever it lands.

        const int GsDropMode = 0, GsDropRes = 1;
        int _gsOpenDrop = -1;          // which drop-down is open (-1 = none)
        DropMenu _gsOpenMenu;          // its options, as last drawn
        Rect _gsOpenHeader;            // its header, in window coordinates
        Rect _gsView;                  // the settings' scroll view (to turn row coordinates into window ones)

        /// <summary>A row with a drop-down menu on the right (<paramref name="reserve"/>: room kept free to its left, for a button).</summary>
        void GsDropRow(Rect row, int id, DropMenu m, float reserve, string hint, float boxWidth = 0f)
        {
            NoteHint(row, hint);
            float boxW = boxWidth > 0f ? boxWidth : Mathf.Min(300f, row.width * 0.55f);
            TextFit.Label(new Rect(row.x, row.y, row.width - boxW - reserve - 10f, row.height), m.title, _gsRowLabel);
            var header = new Rect(row.xMax - boxW, row.y + 6f, boxW, row.height - 12f);
            bool open = _gsOpenDrop == id;
            DrawDropHeader(header, m, open);
            if (open)
            {
                _gsOpenMenu = m;
                _gsOpenHeader = new Rect(header.x + _gsView.x - _gameSettingsScroll.x, header.y + _gsView.y - _gameSettingsScroll.y, header.width, header.height);
            }
            var ev = Event.current;
            if (GUI.enabled && _gsOpenDrop < 0 && ev.type == EventType.MouseDown && ev.button == 0 && header.Contains(ev.mousePosition))
            {
                _gsOpenDrop = id;
                _gsOpenMenu = m;
                ev.Use();
            }
        }

        /// <summary>Where an open list goes: below its header, or above it if there's no room; rows shrink if it's long.</summary>
        static Rect GsDropListRect(Rect header, int count, out float rowH)
        {
            rowH = 36f;
            float roomBelow = UiScale.H - 12f - header.yMax - 4f, roomAbove = header.y - 4f - 12f;
            float need = count * rowH + 8f;
            bool below = need <= roomBelow || roomBelow >= roomAbove;
            float room = below ? roomBelow : roomAbove;
            if (need > room) { rowH = Mathf.Max(24f, (room - 8f) / count); need = count * rowH + 8f; }
            float w = Mathf.Max(header.width, 300f);
            float x = Mathf.Clamp(header.x + header.width - w, 8f, UiScale.W - w - 8f);
            return new Rect(x, below ? header.yMax + 4f : header.y - 4f - need, w, need);
        }

        static Rect GsDropItem(Rect list, float rowH, int k) => new Rect(list.x + 4f, list.y + 4f + k * rowH, list.width - 8f, rowH - 2f);

        /// <summary>
        /// While a list is open, the next click (or controller press) answers it: on an option, that
        /// option; anywhere else, nothing. Either way it closes. True if the click was used.
        /// </summary>
        bool GsDropClick()
        {
            var ev = Event.current;
            if (_gsOpenDrop < 0 || _gsOpenMenu == null) return false;
            if (ev.type == EventType.ScrollWheel) { _gsOpenDrop = -1; return false; }   // (scrolling the rows away: close it)
            if (ev.type != EventType.MouseDown) return false;
            var m = _gsOpenMenu;
            var list = GsDropListRect(_gsOpenHeader, m.options.Length, out float rowH);
            _gsOpenDrop = -1;
            for (int k = 0; k < m.options.Length; k++)
                if (GsDropItem(list, rowH, k).Contains(ev.mousePosition)) { m.select(k); break; }
            ev.Use();
            return true;
        }

        void DrawGsDropList()
        {
            if (_gsOpenDrop < 0 || _gsOpenMenu == null) return;
            var m = _gsOpenMenu;
            PadNav.BeginLayer(); // (an open list: a controller picks from it)
            var list = GsDropListRect(_gsOpenHeader, m.options.Length, out float rowH);
            UiLook.Popup(list, new Color(0.06f, 0.06f, 0.09f, 0.98f));
            var mouse = Event.current.mousePosition;
            for (int k = 0; k < m.options.Length; k++)
            {
                var r = GsDropItem(list, rowH, k);
                PadNav.Target(r);
                bool chosen = k == m.selected;
                if (r.Contains(mouse)) UiLook.Row(r, new Color(1f, 1f, 1f, 0.14f));
                else if (chosen) UiLook.Row(r, new Color(1f, 0.82f, 0.25f, 0.12f));
                _dropText.normal.textColor = chosen ? Gold : Color.white;
                TextFit.Label(new Rect(r.x + 12f, r.y, r.width - 20f, r.height), m.options[k], _dropText);
            }
        }

        // ---------------- Controls ----------------

        /// <summary>A row with a ◀ value ▶ chooser. Clicking the value also steps forward. Returns the new index.</summary>
        int Cycler(Rect row, string label, string[] options, int index, string hint)
        {
            NoteHint(row, hint);
            float boxW = Mathf.Min(300f, row.width * 0.55f);
            TextFit.Label(new Rect(row.x, row.y, row.width - boxW - 10f, row.height), label, _gsRowLabel);
            var box = new Rect(row.xMax - boxW, row.y + 6f, boxW, row.height - 12f);
            int n = options.Length;
            index = Mathf.Clamp(index, 0, n - 1);
            if (PadNav.Button(new Rect(box.x, box.y, 44f, box.height), "◀", _gsArrow) && n > 1) index = (index + n - 1) % n;
            var mid = new Rect(box.x + 48f, box.y, box.width - 96f, box.height);
            UiLook.Chip(mid, new Color(1f, 1f, 1f, GUI.enabled ? 0.07f : 0.03f), 8f);
            _gsValue.normal.textColor = GUI.enabled ? Color.white : new Color(0.55f, 0.55f, 0.6f);
            TextFit.Label(mid, options[index], _gsValue);
            if (GUI.enabled && n > 1 && Event.current.type == EventType.MouseDown && Event.current.button == 0 && mid.Contains(Event.current.mousePosition))
            {
                index = (index + 1) % n;
                Event.current.Use();
            }
            if (PadNav.Button(new Rect(box.xMax - 44f, box.y, 44f, box.height), "▶", _gsArrow) && n > 1) index = (index + 1) % n;
            return index;
        }

        int _sliderDragging; // the control id being dragged (0 = none)

        /// <summary>A row with a slider (drag or click the track; the ◀ ▶ buttons nudge one step). Returns the new value.</summary>
        int Slider(Rect row, string label, int value, int min, int max, int step, string unit, string hint)
        {
            NoteHint(row, hint);
            float boxW = Mathf.Min(300f, row.width * 0.55f);
            TextFit.Label(new Rect(row.x, row.y, row.width - boxW - 10f, row.height), label, _gsRowLabel);
            var box = new Rect(row.xMax - boxW, row.y + 6f, boxW, row.height - 12f);
            if (PadNav.Button(new Rect(box.x, box.y, 44f, box.height), "◀", _gsArrow)) { value = Mathf.Max(min, value - step); GameSettings.Save(); }
            if (PadNav.Button(new Rect(box.xMax - 44f, box.y, 44f, box.height), "▶", _gsArrow)) { value = Mathf.Min(max, value + step); GameSettings.Save(); }

            var area = new Rect(box.x + 52f, box.y, box.width - 104f, box.height);
            const float valueW = 62f;
            var track = new Rect(area.x + 4f, area.center.y - 3f, area.width - valueW - 12f, 6f);
            float t = (value - min) / (float)(max - min);
            bool on = GUI.enabled;
            UiLook.Chip(track, new Color(1f, 1f, 1f, on ? 0.18f : 0.08f), 3f);
            UiLook.Chip(new Rect(track.x, track.y, track.width * t, track.height), on ? Gold : new Color(0.5f, 0.45f, 0.3f), 3f);
            var thumb = new Rect(track.x + track.width * t - 7f, track.center.y - 11f, 14f, 22f);
            UiLook.Chip(thumb, on ? Color.white : new Color(0.6f, 0.6f, 0.65f), 7f);
            _gsValue.normal.textColor = on ? Color.white : new Color(0.55f, 0.55f, 0.6f);
            TextFit.Label(new Rect(area.xMax - valueW, area.y, valueW, area.height), value + unit, _gsValue);

            int id = GUIUtility.GetControlID(FocusType.Passive, area);
            var ev = Event.current;
            var grab = new Rect(track.x - 8f, area.y, track.width + 16f, area.height);
            int FromMouse()
            {
                float f = Mathf.Clamp01((ev.mousePosition.x - track.x) / track.width);
                int v = min + Mathf.RoundToInt(f * (max - min) / step) * step;
                return Mathf.Clamp(v, min, max);
            }
            switch (ev.GetTypeForControl(id))
            {
                case EventType.MouseDown:
                    if (on && ev.button == 0 && grab.Contains(ev.mousePosition)) { GUIUtility.hotControl = id; _sliderDragging = id; value = FromMouse(); ev.Use(); }
                    break;
                case EventType.MouseDrag:
                    if (GUIUtility.hotControl == id) { value = FromMouse(); ev.Use(); }
                    break;
                case EventType.MouseUp:
                    if (GUIUtility.hotControl == id) { GUIUtility.hotControl = 0; _sliderDragging = 0; GameSettings.Save(); ev.Use(); }
                    break;
            }
            return value;
        }

        void NoteHint(Rect row, string hint)
        {
            if (row.Contains(Event.current.mousePosition)) _gameSettingsHint = hint;
        }

        // ---------------- Keep these display settings? ----------------

        void DrawDisplayConfirm(Rect over)
        {
            float left = _displayRevertAt - Time.unscaledTime;
            if (left <= 0f) { RevertDisplay(); return; }
            const float w = 560f, h = 230f;
            var box = new Rect(over.center.x - w / 2f, over.center.y - h / 2f, w, h);
            UiLook.Chip(over, new Color(0f, 0f, 0f, 0.5f), 20f);
            UiLook.Window(box, new Color(0.06f, 0.06f, 0.09f, 1f));
            TextFit.Label(new Rect(box.x, box.y + 18f, box.width, 34f), Loc.T("KEEP THESE DISPLAY SETTINGS?"), _label);
            TextFit.Label(new Rect(box.x + 20f, box.y + 60f, box.width - 40f, 50f), Loc.F($"Going back to the previous settings in {Mathf.CeilToInt(left)} s."), _gsHint);
            if (PadNav.Button(new Rect(box.center.x - 222f, box.yMax - 88f, 210f, 60f), Loc.T("KEEP"), _bigButton)) KeepDisplay();
            if (PadNav.Button(new Rect(box.center.x + 12f, box.yMax - 88f, 210f, 60f), Loc.T("REVERT"), _bigButton)) RevertDisplay();
        }
    }
}
