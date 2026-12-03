using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lenticular
{
    /// <summary>
    /// Player settings from the Gameplay Settings window (home screen menu): display, graphics,
    /// audio and camera. Saved in PlayerPrefs and applied at start-up and whenever one changes.
    ///
    /// Graphics are applied to the active URP asset. In a build that is a run-time copy, so nothing
    /// sticks; in the Editor the asset's original values are put back when Play mode ends, so
    /// testing settings never changes the project.
    /// </summary>
    public static class GameSettings
    {
        const string P = "Lenticular.Settings.";

        // ---------------- Display ----------------

        // No exclusive fullscreen: a freeze in it can't be got out of, not even to Task Manager (it happened on
        // the splash, 2026-11-30, and the owner had to sign out of Windows).
        public static readonly FullScreenMode[] DisplayModes = { FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };
        public static readonly string[] DisplayModeNames = { Loc.Mark("Borderless fullscreen"), Loc.Mark("Windowed") }; // (in English: translated where they're shown)
        public static readonly int[] FrameCaps = { 30, 60, 90, 120, 144, 165, 240, 0 }; // 0 = unlimited

        public static int DisplayModeIndex
        {
            get => Mathf.Clamp(PlayerPrefs.GetInt(P + "ScreenMode", OldDisplayMode), 0, DisplayModes.Length - 1);
            set => PlayerPrefs.SetInt(P + "ScreenMode", value);
        }

        /// <summary>Before ScreenMode: 0 borderless, 1 exclusive (now borderless), 2 windowed.</summary>
        static int OldDisplayMode => PlayerPrefs.HasKey(P + "DisplayMode")
            ? (PlayerPrefs.GetInt(P + "DisplayMode") == 2 ? 1 : 0)
            : IndexOfMode(Screen.fullScreenMode);

        /// <summary>
        /// Unity starts the game in the mode it was last in, before any of this is read: a game last left in
        /// exclusive fullscreen comes out of it before the splash.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSplashScreen)]
        static void LeaveExclusive()
        {
            if (!Application.isEditor && Screen.fullScreenMode == FullScreenMode.ExclusiveFullScreen)
                Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
        }

        public static Vector2Int Resolution
        {
            get => new Vector2Int(PlayerPrefs.GetInt(P + "ResW", Screen.width), PlayerPrefs.GetInt(P + "ResH", Screen.height));
            set { PlayerPrefs.SetInt(P + "ResW", value.x); PlayerPrefs.SetInt(P + "ResH", value.y); }
        }

        public static bool VSync { get => PlayerPrefs.GetInt(P + "VSync", 1) == 1; set => PlayerPrefs.SetInt(P + "VSync", value ? 1 : 0); }
        public static int FrameCap { get => PlayerPrefs.GetInt(P + "FrameCap", 0); set => PlayerPrefs.SetInt(P + "FrameCap", value); }

        /// <summary>Show the frame rate in the bottom-right corner (see FpsCounter).</summary>
        public static bool ShowFps { get => PlayerPrefs.GetInt(P + "ShowFps", 0) == 1; set => PlayerPrefs.SetInt(P + "ShowFps", value ? 1 : 0); }

        static int IndexOfMode(FullScreenMode m) { int i = System.Array.IndexOf(DisplayModes, m); return i < 0 ? 0 : i; }

        /// <summary>
        /// The monitor's own size (what AUTO DETECT picks: the sharpest). The desktop's resolution of the
        /// display the game is on, whatever size the game is drawn at right now.
        /// </summary>
        public static Vector2Int NativeResolution
        {
            get
            {
                var d = Display.main;
                if (d != null && d.systemWidth > 0 && d.systemHeight > 0) return new Vector2Int(d.systemWidth, d.systemHeight);
                var c = Screen.currentResolution;
                return new Vector2Int(c.width, c.height);
            }
        }

        /// <summary>The screen sizes on offer (each width × height once, smallest first, 800×600 and up).</summary>
        public static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (v.x >= 800 && v.y >= 600 && !list.Contains(v)) list.Add(v);
            }
            var cur = Resolution;
            if (!list.Contains(cur)) list.Add(cur);
            var native = NativeResolution;
            if (native.x >= 800 && native.y >= 600 && !list.Contains(native)) list.Add(native);
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        public static void ApplyDisplay()
        {
            if (WebEdition.On) return;   // (the web: the page sets the size, and the browser the frame rate)
            var r = Resolution;
            var mode = DisplayModes[DisplayModeIndex];
            // Only when something differs: at start-up it's nearly always right already, and asking again
            // rebuilds the screen's buffers in the busiest moment of the load.
            bool right = Screen.width == r.x && Screen.height == r.y && Screen.fullScreenMode == mode;
            if (!Application.isEditor && !right) Screen.SetResolution(r.x, r.y, mode);
            ApplyFrameRate();
        }

        public static void ApplyFrameRate()
        {
            RememberEditorDefaults();
            QualitySettings.vSyncCount = VSync ? 1 : 0;
            Application.targetFrameRate = VSync ? -1 : FrameCap > 0 ? FrameCap : -1;
        }

        // ---------------- Graphics ----------------

        public enum Preset { Low, Medium, High, Ultra, Custom }
        public static readonly string[] PresetNames = { Loc.Mark("Low"), Loc.Mark("Medium"), Loc.Mark("High"), Loc.Mark("Ultra"), Loc.Mark("Custom") };
        public static readonly int[] MsaaLevels = { 1, 2, 4, 8 };
        public static readonly string[] AntiAliasNames = { Loc.Mark("Off"), Loc.Mark("2× MSAA"), Loc.Mark("4× MSAA"), Loc.Mark("8× MSAA") };
        public static readonly string[] ShadowNames = { Loc.Mark("Off"), Loc.Mark("Low"), Loc.Mark("Medium"), Loc.Mark("High"), Loc.Mark("Ultra") };

        // Each preset: render scale %, anti-aliasing index, shadow index.
        static readonly (int scale, int aa, int shadows)[] Presets = { (75, 0, 1), (100, 0, 2), (100, 1, 3), (100, 2, 4) };

        public static int RenderScale { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "RenderScale", 100), 50, 150); set => PlayerPrefs.SetInt(P + "RenderScale", value); }
        public static int AntiAliasing { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "AA", 1), 0, MsaaLevels.Length - 1); set => PlayerPrefs.SetInt(P + "AA", value); }
        public static int Shadows { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "Shadows", 3), 0, ShadowNames.Length - 1); set => PlayerPrefs.SetInt(P + "Shadows", value); }

        /// <summary>Which preset the current graphics match (Custom when none).</summary>
        public static Preset CurrentPreset
        {
            get
            {
                for (int i = 0; i < Presets.Length; i++)
                    if (Presets[i].scale == RenderScale && Presets[i].aa == AntiAliasing && Presets[i].shadows == Shadows) return (Preset)i;
                return Preset.Custom;
            }
        }

        public static void UsePreset(Preset p)
        {
            if (p == Preset.Custom) return;
            var v = Presets[(int)p];
            RenderScale = v.scale; AntiAliasing = v.aa; Shadows = v.shadows;
            ApplyGraphics();
        }

        /// <summary>
        /// Shadows of one softness right out past the runner (the Pitch: bright, open, full of thin poles). The
        /// shadow map's sharpest ring normally ends about where the runner is, and thin shadows came and went at
        /// its edge as you ran, like a circle following you.
        /// </summary>
        public static bool EvenShadows { get; private set; }
        static Vector3? s_split4;
        public static void SetEvenShadows(bool on) { if (on == EvenShadows) return; EvenShadows = on; ApplyGraphics(); }

        public static void ApplyGraphics()
        {
            var a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (a == null) return;
            RememberEditorDefaults();
            a.renderScale = RenderScale / 100f;
            a.msaaSampleCount = MsaaLevels[AntiAliasing];
            s_split4 ??= a.cascade4Split; // (the project's own, kept for every other skin)
            a.cascade4Split = EvenShadows ? new Vector3(0.32f, 0.5f, 0.75f) : s_split4.Value;
            switch (Shadows)
            {
                case 0: a.shadowDistance = 0f; break;
                case 1: a.shadowDistance = 25f; a.mainLightShadowmapResolution = 512; a.shadowCascadeCount = 1; break;
                case 2: a.shadowDistance = 40f; a.mainLightShadowmapResolution = EvenShadows ? 2048 : 1024; a.shadowCascadeCount = EvenShadows ? 1 : 2; break;
                case 3: a.shadowDistance = 50f; a.mainLightShadowmapResolution = 2048; a.shadowCascadeCount = 4; break;
                default: a.shadowDistance = 80f; a.mainLightShadowmapResolution = 4096; a.shadowCascadeCount = 4; break;
            }
        }

        // ---------------- Audio ----------------

        public static int MasterVolume { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "Master", 100), 0, 100); set => PlayerPrefs.SetInt(P + "Master", value); }
        public static int MusicVolume { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "Music", 100), 0, 100); set => PlayerPrefs.SetInt(P + "Music", value); }
        /// <summary>Your runner's sounds (footsteps, wings, engines: RunnerSounds), 0-100.</summary>
        public static int RunnerVolume { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "RunnerSfx", 100), 0, 100); set => PlayerPrefs.SetInt(P + "RunnerSfx", value); }
        /// <summary>The music's extra "gallop" layer that joins in once the clock starts.</summary>
        public static bool DynamicMusic { get => PlayerPrefs.GetInt(P + "DynamicMusic", 1) == 1; set => PlayerPrefs.SetInt(P + "DynamicMusic", value ? 1 : 0); }

        public static void ApplyAudio() => AudioListener.volume = TitleScreen.Muted || MinimisedSilence.Hidden ? 0f : MasterVolume / 100f;

        // ---------------- Camera ----------------

        public static int FirstPersonFov { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "FpFov", 70), 60, 110); set => PlayerPrefs.SetInt(P + "FpFov", value); }
        public static int HeadBob { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "HeadBob", 100), 0, 100); set => PlayerPrefs.SetInt(P + "HeadBob", value); }
        /// <summary>Speed of the swoop between zoom views, as a percentage (100 = the original 0.75 s).</summary>
        public static int ZoomSpeed { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "ZoomSpeed", 100), 50, 200); set => PlayerPrefs.SetInt(P + "ZoomSpeed", value); }

        // ---------------- Interface ----------------

        /// <summary>Size of all menus and the HUD, on top of the automatic scaling to the screen (100 = standard).</summary>
        public static int HudScale { get => Mathf.Clamp(PlayerPrefs.GetInt(P + "HudScale", 100), 75, 150); set => PlayerPrefs.SetInt(P + "HudScale", value); }

        // ---------------- Accessibility ----------------

        /// <summary>Warnings glow steadily instead of blinking, and title effects don't flash.</summary>
        public static bool ReduceFlashing { get => PlayerPrefs.GetInt(P + "ReduceFlashing", 0) == 1; set => PlayerPrefs.SetInt(P + "ReduceFlashing", value ? 1 : 0); }

        /// <summary>Streamer mode: lobby codes are hidden on screen (shown as dots, with a SHOW button), so viewers can't join private lobbies uninvited.</summary>
        public static bool StreamerMode { get => PlayerPrefs.GetInt(P + "StreamerMode", 0) == 1; set => PlayerPrefs.SetInt(P + "StreamerMode", value ? 1 : 0); }

        /// <summary>
        /// A warning's blink, 0..1 (a dimension about to collapse, a tracked player, the last seconds
        /// of a round...). With Reduce flashing on it holds steady, bright enough to still stand out.
        /// </summary>
        public static float Blink(float speed) => ReduceFlashing ? 0.8f : 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * speed);

        // ---------------- Privacy ----------------

        /// <summary>Send a report when the game's code hits an error (see CrashReports). On by default.</summary>
        public static bool SendErrorReports
        {
            get => PlayerPrefs.GetInt(P + "ErrorReports", 1) == 1;
            set { PlayerPrefs.SetInt(P + "ErrorReports", value ? 1 : 0); CrashReports.Apply(); }
        }

        // ---------------- All ----------------

        public static void ApplyAll()
        {
            if (PlayerPrefs.HasKey(P + "ResW")) ApplyDisplay(); else ApplyFrameRate();
            ApplyGraphics();
            ApplyAudio();
        }

        public static void Save() => PlayerPrefs.Save();

        /// <summary>Everything back to its default (the display keeps its current size and mode).</summary>
        public static void ResetToDefaults()
        {
            foreach (var k in new[] { "VSync", "FrameCap", "RenderScale", "AA", "Shadows", "Master", "Music", "RunnerSfx", "DynamicMusic", "FpFov", "HeadBob", "ZoomSpeed", "HudScale", "ReduceFlashing", "ShowFps", "ErrorReports", "VoiceVolume", "StreamerMode" })
                PlayerPrefs.DeleteKey(P + k);
            VoiceChat.Reload(); // (the voice volume; the microphone choice and mutes are kept)
            if (TitleScreen.Muted) PlayerPrefs.SetInt("Lenticular.Muted", 0);
            ApplyFrameRate();
            ApplyGraphics();
            ApplyAudio();
            CrashReports.Apply();
            Save();
        }

        // ---------------- Editor: never change the project ----------------

        static bool s_remembered;
        static float s_scale, s_shadowDist; static int s_msaa, s_shadowRes, s_cascades, s_vsync;

        static void RememberEditorDefaults()
        {
#if UNITY_EDITOR
            if (s_remembered) return;
            var a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (a == null) return;
            s_remembered = true;
            s_scale = a.renderScale; s_msaa = a.msaaSampleCount; s_shadowDist = a.shadowDistance;
            s_shadowRes = a.mainLightShadowmapResolution; s_cascades = a.shadowCascadeCount; s_vsync = QualitySettings.vSyncCount;
            UnityEditor.EditorApplication.playModeStateChanged += RestoreEditorDefaults;
#endif
        }

#if UNITY_EDITOR
        static void RestoreEditorDefaults(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;
            UnityEditor.EditorApplication.playModeStateChanged -= RestoreEditorDefaults;
            s_remembered = false;
            var a = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (a != null)
            {
                a.renderScale = s_scale; a.msaaSampleCount = s_msaa; a.shadowDistance = s_shadowDist;
                a.mainLightShadowmapResolution = s_shadowRes; a.shadowCascadeCount = s_cascades;
                if (s_split4.HasValue) a.cascade4Split = s_split4.Value;
                EvenShadows = false;
            }
            QualitySettings.vSyncCount = s_vsync;
            Application.targetFrameRate = -1;
        }
#endif
    }
}
