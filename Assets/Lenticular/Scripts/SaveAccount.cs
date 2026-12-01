using System;
using System.IO;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// Whose saves are loaded, and where they live.
    ///
    /// With Steam connected, saves belong to the Steam account: they're kept in a folder named after
    /// the account's Steam ID and signed with a key made from it. They then work on any PC the
    /// player signs in on (so Steam Cloud can carry them), while a file copied from someone else's
    /// account still fails its check. Each account on a shared PC keeps its own saves.
    ///
    /// Without Steam, saves stay as they always were: in the main save folder, signed for this PC.
    ///
    /// The first time an account connects, saves made the old way on this PC (signed for the PC)
    /// are checked, re-signed for the account and moved into its folder; the old files are kept
    /// beside them as *.migrated.
    ///
    /// Steam Cloud (Steamworks, Auto-Cloud): root WinAppDataLocalLow, path
    /// "Deep Threat Studios/Lenticular/{64BitSteamID}", pattern "*" (every file, recursive: the .dat files,
    /// challenge progress in gfx/pso_cache.bin, record ghosts in ghosts/*.ghost, recent opponents .json).
    /// </summary>
    public static class SaveAccount
    {
        static ulong s_id; // 0 = no Steam account: saves are tied to this PC

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_id = 0;

        /// <summary>The Steam account the saves belong to (0 when Steam isn't connected).</summary>
        public static ulong SteamId => s_id;

        /// <summary>The folder this player's saves are in.</summary>
        public static string Folder => s_id == 0 ? Application.persistentDataPath : Path.Combine(Application.persistentDataPath, s_id.ToString());

        public static string PathOf(string fileName) => Path.Combine(Folder, fileName);

        /// <summary>What the save signatures are tied to: the Steam account, or this PC without one.</summary>
        internal static string Identity => s_id == 0 ? DeviceIdentity : "steam:" + s_id;

        /// <summary>The old way: this PC's ID.</summary>
        internal static string DeviceIdentity => SystemInfo.deviceUniqueIdentifier ?? "";

        /// <summary>Called when Steam connects: switch the saves to this account (moving this PC's old saves over the first time).</summary>
        internal static void UseSteamAccount(ulong steamId)
        {
            if (steamId == 0 || steamId == s_id) return;
            s_id = steamId;
            try
            {
                Directory.CreateDirectory(Folder);
                DemoCarryOver.TakeProgress(); // (the full game, first time: what the demo's stats and streak earned)
                Migrate();
                DemoCarryOver.SetAside();     // (the demo, once the full game is out)
            }
            catch (Exception e) { Debug.LogWarning($"[Lenticular] Couldn't move saves to the Steam account: {e.Message}"); }
            // Anything already loaded came from the PC's saves: load the account's instead.
            RecordBook.Reload();
            PlayerStats.Reload();
            RankedRating.Reload();
            ChallengeProgress.Reload();
        }

        static void Migrate()
        {
            string root = Application.persistentDataPath;
            ResignLines(Path.Combine(root, PlayerStats.FileName), PathOf(PlayerStats.FileName));
            ResignLines(Path.Combine(root, RankedRating.FileName), PathOf(RankedRating.FileName));
            RecordBook.Migrate(Path.Combine(root, RecordBook.FileName), PathOf(RecordBook.FileName));
            ChallengeProgress.MigrateFromDevice();
        }

        /// <summary>A "body / signature" file signed for this PC: re-signed for the account, written to its folder.</summary>
        static void ResignLines(string from, string to)
        {
            if (!File.Exists(from) || File.Exists(to)) return;
            try
            {
                var lines = File.ReadAllLines(from);
                if (lines.Length < 2 || RecordBook.SignAs(lines[0], DeviceIdentity) != lines[1].Trim()) return; // not a good file: leave it
                var temp = to + ".tmp";
                File.WriteAllLines(temp, new[] { lines[0], RecordBook.Sign(lines[0]) });
                File.Move(temp, to);
                SetAside(from);
            }
            catch (Exception e) { Debug.LogWarning($"[Lenticular] Couldn't move {Path.GetFileName(from)}: {e.Message}"); }
        }

        /// <summary>Keep a moved file as *.migrated (so it isn't moved again or loaded without Steam).</summary>
        internal static void SetAside(string path)
        {
            try
            {
                var kept = path + ".migrated";
                if (File.Exists(kept)) File.Delete(kept);
                File.Move(path, kept);
            }
            catch (Exception) { }
        }
    }
}
