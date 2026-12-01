using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The demo's stats, Daily streak, settings and "tutorial done" come over to the full game, once: the
    /// first time a Steam account (stats and streak) or this PC (settings) starts the full game. Personal
    /// records never do. The demo keeps its saves in its own folder beside the full game's
    /// (LocalLow\Deep Threat Studios\Lenticular Demo), signed for the Steam account, so a file edited or
    /// copied from someone else is ignored.
    ///
    /// Once the full game is out, the demo's first start sets aside a copy of what had been earned by then
    /// (the "carry" folder, empty for someone new): from there on only that copy can come over.
    /// </summary>
    public static class DemoCarryOver
    {
        public const string DemoProduct = "Lenticular Demo";
        const string CarryFolder = "carry", SettingsFile = "settings_for_full_game.json", DoneKey = "Lenticular.DemoSettingsTaken", TutorialKey = "Lenticular.TutorialDone";
        static string ProgressFile => Path.Combine("gfx", "pso_cache.bin"); // (ChallengeProgress's copy that belongs to the account)

        // ---------------- The demo's side ----------------

        /// <summary>The demo, as an account's saves come into use: after release, set aside what had been earned before it (once).</summary>
        internal static void SetAside()
        {
            if (Demo.Released && !Application.isEditor) SetAside(SaveAccount.Folder);
        }

        internal static void SetAside(string folder)
        {
            try
            {
                string carry = Path.Combine(folder, CarryFolder);
                if (Directory.Exists(carry)) return;
                Directory.CreateDirectory(carry);
                Copy(Path.Combine(folder, PlayerStats.FileName), Path.Combine(carry, PlayerStats.FileName));
                Copy(Path.Combine(folder, ProgressFile), Path.Combine(carry, ProgressFile));
            }
            catch (Exception e) { Debug.LogWarning("[Lenticular] Demo saves couldn't be set aside: " + e.Message); }
        }

        // The settings that come over (PlayerPrefs are the demo's own, out of the full game's reach).
        static readonly string[] Ints =
        {
            TutorialKey, "Lenticular.Muted", "Lenticular.Palette", "Lenticular.MazeSkin", "Lenticular.MazeSkinVersion", "Lenticular.Runner", "Lenticular.FirstPerson",
            "Lenticular.Settings.VSync", "Lenticular.Settings.FrameCap", "Lenticular.Settings.RenderScale", "Lenticular.Settings.AA", "Lenticular.Settings.Shadows",
            "Lenticular.Settings.Master", "Lenticular.Settings.Music", "Lenticular.Settings.DynamicMusic", "Lenticular.Settings.FpFov", "Lenticular.Settings.HeadBob",
            "Lenticular.Settings.ZoomSpeed", "Lenticular.Settings.HudScale", "Lenticular.Settings.ReduceFlashing", "Lenticular.Settings.ShowFps", "Lenticular.Settings.StreamerMode",
            "Lenticular.Settings.ErrorReports", "Lenticular.Settings.ScreenMode", "Lenticular.Settings.ResW", "Lenticular.Settings.ResH",
        };

        static List<string> Strings()
        {
            var keys = new List<string> { "Lenticular.Language", "Lenticular.StandardColors" };
            keys.AddRange(KeyBindings.SavedKeys());
            return keys;
        }

        [Serializable] class Pref { public string key; public int number; public string text; }
        [Serializable] class Prefs { public List<Pref> all = new List<Pref>(); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void WatchForQuit()
        {
            if (Application.isEditor || !Demo.On) return;
            Application.quitting += () => WriteSettings(Application.persistentDataPath);
        }

        internal static void WriteSettings(string folder)
        {
            try
            {
                var p = new Prefs();
                foreach (var k in Ints) if (PlayerPrefs.HasKey(k)) p.all.Add(new Pref { key = k, number = PlayerPrefs.GetInt(k) });
                foreach (var k in Strings()) if (PlayerPrefs.HasKey(k)) p.all.Add(new Pref { key = k, text = PlayerPrefs.GetString(k) });
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, SettingsFile), JsonUtility.ToJson(p));
            }
            catch (Exception e) { Debug.LogWarning("[Lenticular] Demo settings couldn't be saved for the full game: " + e.Message); }
        }

        // ---------------- The full game's side ----------------

        /// <summary>The demo's save folder, beside this game's.</summary>
        static string DemoRoot => Path.Combine(Directory.GetParent(Path.GetFullPath(Application.persistentDataPath)).FullName, DemoProduct);

        /// <summary>First start on this PC: the demo's settings, before anything reads them.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void TakeSettings()
        {
            if (Application.isEditor || Demo.On || PlayerPrefs.HasKey(DoneKey)) return;
            bool played = PlayerPrefs.HasKey(TutorialKey);
            PlayerPrefs.SetInt(DoneKey, 1);
            if (!played) ReadSettings(DemoRoot);
            PlayerPrefs.Save();
        }

        internal static int ReadSettings(string folder)
        {
            int n = 0;
            try
            {
                string file = Path.Combine(folder, SettingsFile);
                if (!File.Exists(file)) return 0;
                var p = JsonUtility.FromJson<Prefs>(File.ReadAllText(file));
                if (p?.all == null) return 0;
                var strings = Strings();
                foreach (var e in p.all)
                {
                    // (Only the settings listed above: the file is plain text.)
                    if (Array.IndexOf(Ints, e.key) >= 0) { PlayerPrefs.SetInt(e.key, e.number); n++; }
                    else if (strings.Contains(e.key)) { PlayerPrefs.SetString(e.key, e.text ?? ""); n++; }
                }
            }
            catch (Exception e) { Debug.LogWarning("[Lenticular] The demo's settings couldn't be read: " + e.Message); }
            return n;
        }

        /// <summary>The first time an account uses the full game (it has no saves here yet): the demo's stats and Daily progress.</summary>
        internal static void TakeProgress()
        {
            if (Application.isEditor || Demo.On || SaveAccount.SteamId == 0) return;
            TakeProgress(Path.Combine(DemoRoot, SaveAccount.SteamId.ToString()), SaveAccount.Folder);
        }

        internal static bool TakeProgress(string from, string to)
        {
            try
            {
                string stats = Path.Combine(to, PlayerStats.FileName), progress = Path.Combine(to, ProgressFile);
                if (File.Exists(stats) || File.Exists(progress) || !Directory.Exists(from)) return false;
                string carry = Path.Combine(from, CarryFolder);
                if (Directory.Exists(carry)) from = carry;
                // (Both files are signed for the account, and checked when they're loaded.)
                Copy(Path.Combine(from, PlayerStats.FileName), stats);
                Copy(Path.Combine(from, ProgressFile), progress);
                bool any = File.Exists(stats) || File.Exists(progress);
                if (any) Debug.Log("[Lenticular] Stats and Daily progress brought over from the demo.");
                return any;
            }
            catch (Exception e) { Debug.LogWarning("[Lenticular] The demo's progress couldn't be brought over: " + e.Message); return false; }
        }

        static void Copy(string from, string to)
        {
            if (!File.Exists(from) || File.Exists(to)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(to));
            File.Copy(from, to);
        }
    }
}
