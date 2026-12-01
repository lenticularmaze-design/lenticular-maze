#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>
    /// Connects the game to Steam when it starts (through Steamworks.NET) and keeps Steam's
    /// callbacks running. If Steam isn't installed, isn't running or isn't signed in, the game
    /// simply carries on offline: everything single-player works exactly as before.
    ///
    /// Development uses Valve's test App ID 480 ("Spacewar"), read from steam_appid.txt in the
    /// project folder. When the game has its own App ID: put it in <see cref="AppId"/> and in
    /// steam_appid.txt, and turn on <see cref="RestartThroughSteam"/> for release builds.
    /// Created automatically at startup; nothing needs adding to the scene.
    /// </summary>
    [DisallowMultipleComponent]
    public class SteamService : MonoBehaviour
    {
        /// <summary>The game's Steam App ID (480 = Valve's "Spacewar" test app, for development).</summary>
        public const uint AppId = 480;

        /// <summary>
        /// Release builds: if the game wasn't started through Steam, ask Steam to start it (and quit).
        /// Off while developing with the test App ID.
        /// </summary>
        public const bool RestartThroughSteam = false;

        static SteamService _instance;

        /// <summary>Is Steam connected and ready to use?</summary>
        public static bool Ready { get; private set; }

        /// <summary>Why Steam isn't available (empty when it is). In the language in use (translated when it's set).</summary>
        public static string Problem { get; private set; } = "";

        /// <summary>The signed-in player's Steam name ("" when offline).</summary>
        public static string PlayerName { get; private set; } = "";

        // Domain reload is off in the editor, so reset between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _instance = null;
            Ready = false;
            Problem = "";
            PlayerName = "";
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void CreateAtStartup()
        {
            if (_instance != null) return;
            var go = new GameObject("Steam");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<SteamService>();
        }

        void Awake()
        {
#if DISABLESTEAMWORKS
            Problem = Loc.T("Steam isn't available on this platform.");
#else
            // Make sure the Steam library matches this build before calling into it.
            if (!Packsize.Test()) { Fail(Loc.T("Steamworks.NET was built for a different platform.")); return; }
            if (!DllCheck.Test()) { Fail(Loc.T("The Steam library (steam_api64.dll) is the wrong version.")); return; }

#pragma warning disable CS0162 // (unreachable while RestartThroughSteam is false)
            try
            {
                if (RestartThroughSteam && !Application.isEditor && SteamAPI.RestartAppIfNecessary(new AppId_t(AppId)))
                {
                    Application.Quit(); // Steam is starting the game properly
                    return;
                }
            }
            catch (System.DllNotFoundException e)
            {
                Fail(Loc.F($"The Steam library couldn't be loaded: {e.Message}"));
                return;
            }
            // Started outside Steam (a build run straight from its folder): tell Steam which app this
            // is, so it connects even without steam_appid.txt beside the game. (Only while developing:
            // a released game is started by Steam, which knows its App ID.)
            if (!RestartThroughSteam) System.Environment.SetEnvironmentVariable("SteamAppId", AppId.ToString());
#pragma warning restore CS0162
            Connect();
#endif
        }

        /// <summary>
        /// Try to connect to Steam again (the home screen's Steam status line does this when
        /// clicked): picks up Steam if it was started or signed in after the game. Connected already,
        /// it just refreshes the player's name. True if Steam is ready afterwards.
        /// </summary>
        public static bool Reconnect()
        {
#if DISABLESTEAMWORKS
            return false;
#else
            if (_instance == null) return false;
            if (Ready)
            {
                PlayerName = SteamFriends.GetPersonaName();
                return true;
            }
            _instance.Connect();
            return Ready;
#endif
        }

#if !DISABLESTEAMWORKS
        void Connect()
        {
            try
            {
                var result = SteamAPI.InitEx(out string error);
                if (result != ESteamAPIInitResult.k_ESteamAPIInitResult_OK)
                {
                    string detail = (error ?? "").Trim().TrimEnd('.');
                    Fail(result == ESteamAPIInitResult.k_ESteamAPIInitResult_NoSteamClient
                        ? Loc.T("Steam isn't running (or isn't signed in). Playing offline.")
                        : detail.Contains("install directory")
                            ? Loc.T("Steam isn't installed on this PC. Playing offline.")
                            : Loc.F($"Steam couldn't start ({result}): {detail}. Playing offline."));
                    return;
                }
            }
            catch (System.DllNotFoundException e)
            {
                Fail(Loc.F($"The Steam library couldn't be loaded: {e.Message}"));
                return;
            }

            Ready = true;
            Problem = "";
            PlayerName = SteamFriends.GetPersonaName();
            Debug.Log($"[Lenticular] Steam ready (App ID {SteamUtils.GetAppID()})."); // (no player name: logs can go out in crash reports)
            SaveAccount.UseSteamAccount(SteamUser.GetSteamID().m_SteamID); // saves belong to this account from now on
            SteamAchievements.MarkDirty(); // unlock anything earned before (or while offline)
            SteamFounder.OnSteamReady(); // the Founder item (Steam Inventory)
            RecordsShare.OnSteamReady(); // share your personal records (if they changed since last time)
            Loc.SteamReady(); // (no language picked in the menu yet: the one Steam is set to for this game)
        }
#endif

        /// <summary>
        /// The language Steam is set to for this game, in Steam's own naming ("english", "french",
        /// "schinese"...), or null without Steam.
        /// </summary>
        public static string GameLanguage
        {
            get
            {
#if !DISABLESTEAMWORKS
                if (Ready) return SteamApps.GetCurrentGameLanguage();
#endif
                return null;
            }
        }

        /// <summary>Is the game running on a Steam Deck? (False without Steam.)</summary>
        public static bool OnSteamDeck
        {
            get
            {
#if !DISABLESTEAMWORKS
                if (!Ready) return false;
                if (s_deck < 0) s_deck = SteamUtils.IsSteamRunningOnSteamDeck() ? 1 : 0;
                return s_deck == 1;
#else
                return false;
#endif
            }
        }
        static int s_deck = -1;

        /// <summary>The game's Steam store page (for feedback and reviews).</summary>
        public static string StoreUrl => $"https://store.steampowered.com/app/{AppId}/";

        /// <summary>Open the game's store page: in the Steam overlay when it's available, otherwise in the web browser.</summary>
        public static void OpenStorePage()
        {
#if !DISABLESTEAMWORKS
            if (Ready && SteamUtils.IsOverlayEnabled())
            {
                SteamFriends.ActivateGameOverlayToStore(new AppId_t(AppId), EOverlayToStoreFlag.k_EOverlayToStoreFlag_None);
                return;
            }
#endif
            Application.OpenURL(StoreUrl);
        }

        static void Fail(string why)
        {
            Ready = false;
            Problem = why;
            Debug.Log("[Lenticular] " + why); // a note, not an error: offline play is fine
        }

        void Update()
        {
#if !DISABLESTEAMWORKS
            if (Ready)
            {
                SteamAPI.RunCallbacks(); // lets Steam deliver lobby, friends and network events
                SteamFounder.Tick();
                SteamAchievements.Tick(); // unlocks newly earned titles' achievements
                Accolades.Tick();         // a looked-up player's ribbons, as Steam confirms them
            }
#endif
        }

        void OnDestroy()
        {
            if (_instance != this) return;
#if !DISABLESTEAMWORKS
            if (Ready) SteamAPI.Shutdown();
#endif
            Ready = false;
            _instance = null;
        }
    }
}
