#if !(UNITY_STANDALONE_WIN || UNITY_STANDALONE_LINUX || UNITY_STANDALONE_OSX || STEAMWORKS_WIN || STEAMWORKS_LIN_OSX)
#define DISABLESTEAMWORKS
#endif

using System.Collections.Generic;
using UnityEngine;
#if !DISABLESTEAMWORKS
using Steamworks;
#endif

namespace Lenticular
{
    /// <summary>
    /// Checks another player's titles (worn in a lobby, or as ribbons on their accolades) against
    /// their real Steam achievements (user's request, 2026-11-24). Every earned title has its own
    /// achievement (<see cref="SteamAchievements"/>), and Steam lets any game read any player's
    /// achievements for it, so a modded game that claims a title its player never earned is caught:
    /// the title isn't shown. (Monthly placing titles are checked against the placing tier
    /// achievement: Steam can't say which month, only that they've placed that well.)
    ///
    /// Not checked here: Founder (its own Steam proof, <see cref="SteamFounder"/>), Dimension Weaver
    /// (bound to the creator's Steam ID) and titles with no achievement.
    ///
    /// The check is skipped (the title shown) while the achievement isn't set up on Steamworks yet
    /// (as on the test App ID 480), while every title is unlocked for testing, and without Steam.
    /// While a player's achievements are on their way the title waits (a moment); if Steam can't
    /// give them, the title stays hidden and the game asks again a minute later.
    ///
    /// What it can't stop: someone unlocking the achievements themselves with a third-party Steam
    /// tool (only a game server could; Lenticular has none).
    /// </summary>
    public static class SteamTitleCheck
    {
        public enum Verdict { Yes, No, Pending }

        /// <summary>Goes up whenever a player's achievements arrive (lists that filter by it can redo themselves).</summary>
        public static int Version { get; private set; }

        const float RefreshAfter = 600f;   // a player's achievements are fetched again after this long
        const float RetryAfter = 60f;      // ...or this long after Steam couldn't give them
        const float RecheckNoAfter = 30f;  // a title they didn't have: asked again at most this often (just earned it?)

#if !DISABLESTEAMWORKS
        enum State { Pending, Ready, Failed }
        class User { public State state; public float at; public bool asking; }
        static readonly Dictionary<ulong, User> _users = new Dictionary<ulong, User>();
        static Callback<UserStatsReceived_t> _onStats;
#endif

        // Domain reload is off in the editor, so reset between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Version = 0;
#if !DISABLESTEAMWORKS
            _users.Clear();
            _onStats = null;
#endif
        }

        /// <summary>The Steam achievement behind a title ("" if it has none to check).</summary>
        public static string AchievementFor(string titleId)
        {
            if (!PlayerTitles.TryGet(titleId ?? "", out var t) || t.reserved) return "";
            if (t.tier > 0) return "MONTHLY_PLACING_" + t.tier;     // (monthly placing titles)
            if (t.exclusive || t.goal <= 0) return "";              // (Founder, Dimension Weaver: checked their own ways)
            return SteamAchievements.ApiName(t.id);
        }

        /// <summary>May this player be shown wearing this title (or holding its ribbon)?</summary>
        public static Verdict Check(ulong steamId, string titleId)
        {
            if (PlayerTitles.UnlockAllForTesting) return Verdict.Yes;
            string api = AchievementFor(titleId);
            if (api.Length == 0) return Verdict.Yes;
#if DISABLESTEAMWORKS
            return Verdict.Yes;
#else
            if (!SteamService.Ready || steamId == 0) return Verdict.Yes;
            if (steamId == SteamUser.GetSteamID().m_SteamID) return Verdict.Yes; // (your own: the game's own rules)
            if (!SteamUserStats.GetAchievement(api, out _)) return Verdict.Yes;  // not set up on Steamworks yet: nothing to check against
            return Achieved(steamId, api);
#endif
        }

#if !DISABLESTEAMWORKS
        /// <summary>Has this player got this achievement, by Steam? (asks Steam when needed)</summary>
        static Verdict Achieved(ulong steamId, string api)
        {
            float now = Time.unscaledTime;
            if (!_users.TryGetValue(steamId, out var u)) { u = new User { state = State.Pending }; _users[steamId] = u; Ask(steamId, u); return Verdict.Pending; }
            switch (u.state)
            {
                case State.Pending:
                    if (!u.asking) Ask(steamId, u);
                    return Verdict.Pending;
                case State.Failed:
                    if (!u.asking && now - u.at > RetryAfter) Ask(steamId, u);
                    return Verdict.No;
            }
            if (!u.asking && now - u.at > RefreshAfter) Ask(steamId, u);
            bool got = SteamUserStats.GetUserAchievement(new CSteamID(steamId), api, out bool achieved) && achieved;
            if (!got && !u.asking && now - u.at > RecheckNoAfter) Ask(steamId, u); // (earned it since we last asked?)
            return got ? Verdict.Yes : Verdict.No;
        }

        static void Ask(ulong steamId, User u)
        {
            if (_onStats == null) _onStats = Callback<UserStatsReceived_t>.Create(OnStats);
            u.asking = SteamUserStats.RequestUserStats(new CSteamID(steamId)) != SteamAPICall_t.Invalid;
            if (!u.asking) { u.state = u.state == State.Ready ? State.Ready : State.Failed; u.at = Time.unscaledTime; }
        }

        static void OnStats(UserStatsReceived_t r)
        {
            if (r.m_nGameID != SteamUtils.GetAppID().m_AppId) return;
            if (!_users.TryGetValue(r.m_steamIDUser.m_SteamID, out var u)) return;
            u.asking = false;
            u.at = Time.unscaledTime;
            // (A failed refresh keeps what Steam told us before.)
            if (r.m_eResult == EResult.k_EResultOK) u.state = State.Ready;
            else if (u.state != State.Ready) u.state = State.Failed;
            Version++;
        }
#endif

        /// <summary>Test only: ask Steam whether this player has this achievement (no shortcuts for your own or unset ones).</summary>
        public static Verdict TestAchieved(ulong steamId, string api)
        {
#if DISABLESTEAMWORKS
            return Verdict.No;
#else
            return SteamService.Ready ? Achieved(steamId, api) : Verdict.No;
#endif
        }
    }
}
