using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lenticular
{
    public enum ReportReason { VoiceAbuse, Cheating, OffensiveName, Other }

    /// <summary>
    /// Reporting a player (the flag beside their speaker icon). The game has no servers, so a
    /// report does three things on the reporter's side: the player is muted for them, their Steam
    /// profile opens (where they can be blocked, or reported to Steam), and a note of the report is
    /// kept in a small file on this PC (so there's a record to send us through Feedback, and to
    /// send automatically once the game has somewhere to send it). No sound is ever recorded.
    ///
    /// Never write a player's name or Steam ID to the game log: error reports carry its last lines.
    /// </summary>
    public static class PlayerReports
    {
        const string FileName = "lenticular_reports.log";
        const int MaxNotes = 200;

        static readonly HashSet<ulong> s_reported = new HashSet<ulong>();

        // Domain reload is off in the editor, so reset between Play sessions.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => s_reported.Clear();

        /// <summary>Where the notes are kept.</summary>
        public static string FilePath => Path.Combine(Application.persistentDataPath, FileName);

        /// <summary>The reason's name, in English: translated where it's drawn, with Loc.T.</summary>
        public static string Label(ReportReason r) => r switch
        {
            ReportReason.VoiceAbuse => Loc.Mark("ABUSIVE VOICE CHAT"),
            ReportReason.Cheating => Loc.Mark("CHEATING"),
            ReportReason.OffensiveName => Loc.Mark("OFFENSIVE NAME"),
            _ => Loc.Mark("SOMETHING ELSE"),
        };

        /// <summary>You've reported this player since the game started (their flag stays lit).</summary>
        public static bool ReportedThisSession(ulong id) => s_reported.Contains(id);

        /// <summary>Keep a note of a report: when, who (Steam ID and name), why, and where it happened.</summary>
        public static void Add(ulong id, string name, ReportReason reason, string context)
        {
            s_reported.Add(id);
            try
            {
                var notes = File.Exists(FilePath) ? new List<string>(File.ReadAllLines(FilePath)) : new List<string>();
                notes.Add(string.Join("\t", DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss") + "Z", id.ToString(), OneLine(name), reason.ToString(), OneLine(context), "v" + Application.version));
                if (notes.Count > MaxNotes) notes.RemoveRange(0, notes.Count - MaxNotes);
                File.WriteAllLines(FilePath, notes);
            }
            catch (Exception) { } // (the note is a nicety: the mute and the Steam profile still happen)
        }

        static string OneLine(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');
    }
}
