using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// RECENT SEEDS (from the Load Seed window): the last <see cref="Max"/> seeds you ran, newest first,
    /// each once (user's design, 2026-11-24). A seed is noted when its run's clock starts, so a run you
    /// don't finish counts, and so do Hardcore and Challenge runs (whose seed is hidden until solved:
    /// this is where you can see it). Running a seed puts it at the top with the time you started; a
    /// seed already at the top is left as it is (it already shows when you started on it). The 26th
    /// drops off the end. Not noted: daily and monthly challenge mazes (their seeds are secret), the
    /// tutorial, online races and arcade rounds. Kept per save account, on this PC.
    /// </summary>
    public static class RecentSeeds
    {
        public const int Max = 25;
        internal const string FileName = "lenticular_recent_seeds.json";

        [Serializable]
        public class Entry
        {
            public string seed;   // the 10-digit seed code (as text: JsonUtility and long don't mix)
            public int mode;      // the GameMode it was run in
            public string when;   // when that run started, UTC, ISO 8601 ("o")

            public long Code => long.TryParse(seed, out long v) ? v : 0;
            public DateTime LocalTime => DateTime.TryParse(when, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) ? t.ToLocalTime() : DateTime.MinValue;
        }

        [Serializable]
        class FileData { public List<Entry> entries = new List<Entry>(); }

        static FileData _data;
        static string _loadedFrom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { _data = null; _loadedFrom = null; }

        static string FilePath => SaveAccount.PathOf(FileName);

        static void Load()
        {
            if (WebEdition.On) { if (_data == null) _data = new FileData(); return; }   // (the web: the list lives only while the page is open)
            string path = FilePath;
            if (_data != null && _loadedFrom == path) return; // (a different save account: its own list)
            _loadedFrom = path;
            _data = new FileData();
            try { if (File.Exists(path)) _data = JsonUtility.FromJson<FileData>(File.ReadAllText(path)) ?? new FileData(); }
            catch (Exception e) { Debug.LogWarning("[Lenticular] Couldn't read recent seeds: " + e.Message); }
            _data.entries.RemoveAll(e => e == null || e.Code <= 0);
        }

        static void Save()
        {
            if (WebEdition.On) return;   // (the web: nothing saved, the list goes when the page is refreshed)
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(_data)); }
            catch (Exception e) { Debug.LogWarning("[Lenticular] Couldn't save recent seeds: " + e.Message); }
        }

        /// <summary>The list, newest first (copies).</summary>
        public static List<Entry> All()
        {
            Load();
            var list = new List<Entry>();
            foreach (var e in _data.entries) list.Add(new Entry { seed = e.seed, mode = e.mode, when = e.when });
            return list;
        }

        /// <summary>A run of this world's maze has just started (its clock): note its seed, if it's one to note.</summary>
        public static void NoteRun(MazeWorld world)
        {
            if (world == null || world.SecretSeed || Tutorial.Active || MultiplayerSession.InMatch || world.CurrentArcade != ArcadeMode.None) return;
            Note(world.CurrentSeedCode, world.CurrentMode);
        }

        /// <summary>Put a seed at the top (the time now), unless it's already there; at most <see cref="Max"/> kept.</summary>
        public static void Note(long code, GameMode mode)
        {
            if (code <= 0) return;
            Load();
            string key = code.ToString();
            if (_data.entries.Count > 0 && _data.entries[0].seed == key) return;   // (already at the top: it keeps when you started on it)
            _data.entries.RemoveAll(e => e.seed == key);
            _data.entries.Insert(0, new Entry { seed = key, mode = (int)mode, when = DateTime.UtcNow.ToString("o") });
            if (_data.entries.Count > Max) _data.entries.RemoveRange(Max, _data.entries.Count - Max);
            Save();
        }
    }
}
