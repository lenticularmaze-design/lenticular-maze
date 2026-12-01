using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The last 100 real players you've played online (never bots), newest first: their Steam ID, the
    /// Steam name they had then, when, and what you played. One entry per player: meeting them again
    /// moves them back to the top. Saved on this PC with the account's other saves
    /// (lenticular_recent_opponents.json); nothing is sent anywhere.
    /// </summary>
    public static class RecentOpponents
    {
        public const int Max = 100;
        internal const string FileName = "lenticular_recent_opponents.json";

        [Serializable]
        public class Entry
        {
            public string id;    // Steam ID (64-bit, as text: JsonUtility and ulong don't mix)
            public string name;  // their Steam name at the time
            public string when;  // UTC, ISO 8601 ("o")
            public string mode;  // what you played, e.g. "Ranked race · Normal", "Party Night · Hot Potato"

            public ulong SteamId => ulong.TryParse(id, out ulong v) ? v : 0;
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
            string path = FilePath;
            if (_data != null && _loadedFrom == path) return; // (a different save account: its own list)
            _loadedFrom = path;
            _data = new FileData();
            try { if (File.Exists(path)) _data = JsonUtility.FromJson<FileData>(File.ReadAllText(path)) ?? new FileData(); }
            catch (Exception e) { Debug.LogWarning("[Lenticular] Couldn't read recent opponents: " + e.Message); }
            _data.entries.RemoveAll(e => e == null || e.SteamId == 0);
        }

        static void Save()
        {
            try { File.WriteAllText(FilePath, JsonUtility.ToJson(_data)); }
            catch (Exception e) { Debug.LogWarning("[Lenticular] Couldn't save recent opponents: " + e.Message); }
        }

        /// <summary>Your own Steam ID ("" without Steam): you're never one of your own opponents.</summary>
        static string Me => RecordsShare.MyId;

        /// <summary>Everyone, newest first (copies); never you.</summary>
        public static List<Entry> All()
        {
            Load();
            string me = Me;
            var list = new List<Entry>();
            foreach (var e in _data.entries)
                if (e.id != me) list.Add(new Entry { id = e.id, name = e.name, when = e.when, mode = e.mode });
            return list;
        }

        /// <summary>A match started with these players (their Steam IDs and names): each goes to the top.</summary>
        public static void Note(IEnumerable<(ulong id, string name)> players, string mode)
        {
            Load();
            string now = DateTime.UtcNow.ToString("o");
            string me = Me;
            bool any = false;
            _data.entries.RemoveAll(e => e.id == me); // (never you, even in an older list)
            foreach (var (id, name) in players)
            {
                if (id == 0) continue;
                string key = id.ToString();
                if (key == me) continue; // you're never your own opponent
                _data.entries.RemoveAll(e => e.id == key);
                _data.entries.Insert(0, new Entry { id = key, name = name ?? "", when = now, mode = mode ?? "" });
                any = true;
            }
            if (!any) return;
            if (_data.entries.Count > Max) _data.entries.RemoveRange(Max, _data.entries.Count - Max);
            Save();
        }
    }
}
