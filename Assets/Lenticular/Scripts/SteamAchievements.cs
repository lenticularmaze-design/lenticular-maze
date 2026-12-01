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
    /// Steam achievements: one for every title a player can earn (see <see cref="PlayerTitles"/>),
    /// plus one for each monthly challenge placing tier. A title's achievement unlocks when the title
    /// is earned; the check runs when Steam connects (so titles earned before achievements existed,
    /// or while offline, unlock then) and shortly after any progress is saved.
    ///
    /// Not achievements: BOT (given by the game) and Founder (only the first buyers can ever get it).
    /// Each achievement's API name, display name, description and hidden flag are listed by
    /// <see cref="List"/>; the Editor menu "Lenticular/Export Steam Achievements" writes them out for
    /// entering in Steamworks. API names never change once published, so they come from title ids.
    /// </summary>
    public static class SteamAchievements
    {
        public struct Def
        {
            public string apiName;   // e.g. TITLE_ROOKIE
            public string name;      // shown on Steam
            public string how;       // the description
            public bool hidden;      // a secret title: Steam shows "Hidden achievement" until unlocked
            public string titleId;   // the title it mirrors ("" for placing tiers)
            public int placingTier;  // 1-4 for the monthly placing achievements
        }

        /// <summary>Every achievement, in the order they should be entered in Steamworks.</summary>
        public static List<Def> List()
        {
            var list = new List<Def>();
            foreach (var t in PlayerTitles.All)
            {
                if (t.reserved || t.exclusive || t.goal <= 0) continue;
                list.Add(new Def { apiName = ApiName(t.id), name = t.text, how = t.how, hidden = t.hidden, titleId = t.id });
            }
            string[] placed = { "", "in the top 50%", "in the top 10%", "in the top 10", "in 1st place" };
            for (int tier = 1; tier <= 4; tier++)
                list.Add(new Def
                {
                    apiName = "MONTHLY_PLACING_" + tier,
                    name = "Monthly " + PlayerTitles.RankWords[tier],
                    how = $"Finish a monthly challenge {placed[tier]}",
                    placingTier = tier,
                });
            return list;
        }

        public static string ApiName(string titleId) => "TITLE_" + titleId.ToUpperInvariant();

        /// <summary>Has the player earned this achievement (by the game's own rules)?</summary>
        public static bool Earned(Def d)
        {
            if (d.placingTier > 0)
            {
                foreach (var id in ChallengeProgress.RankTitles)
                    if (PlayerTitles.TryGet(id, out var t) && t.tier >= d.placingTier) return true;
                return false;
            }
            return PlayerTitles.Earned(d.titleId);
        }

        // ---------------- Unlocking ----------------

        static bool s_dirty = true;   // check at the next chance (start-up counts)
        static float s_checkAt;
        static bool s_checking;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { s_dirty = true; s_checkAt = 0f; s_checking = false; }

        /// <summary>Progress was saved: check for new achievements shortly (not mid-save).</summary>
        public static void MarkDirty()
        {
            if (s_checking) return;
            if (!s_dirty) s_checkAt = Time.unscaledTime + 0.5f;
            s_dirty = true;
        }

        /// <summary>Called every frame while Steam is connected.</summary>
        internal static void Tick()
        {
            if (!s_dirty || Time.unscaledTime < s_checkAt) return;
            s_dirty = false;
            Sync();
        }

        /// <summary>Unlock on Steam every achievement the player has earned but Steam doesn't have yet. Returns how many were unlocked.</summary>
        public static int Sync()
        {
#if DISABLESTEAMWORKS
            return 0;
#else
            if (!SteamService.Ready || Demo.On) return 0; // (the full game gives them, from what the demo's stats earned)
            int unlocked = 0;
            s_checking = true;
            try
            {
                foreach (var d in List())
                {
                    if (!SteamUserStats.GetAchievement(d.apiName, out bool has)) continue; // not set up in Steamworks (yet)
                    if (has || !Earned(d)) continue;
                    if (SteamUserStats.SetAchievement(d.apiName)) unlocked++;
                }
                if (unlocked > 0) SteamUserStats.StoreStats(); // sends them and shows Steam's pop-up
            }
            catch (System.Exception e) { Debug.LogWarning("[Lenticular] Achievements: " + e.Message); }
            finally { s_checking = false; }
            return unlocked;
#endif
        }
    }
}
