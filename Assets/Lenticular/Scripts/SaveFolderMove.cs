using System;
using System.IO;
using UnityEngine;

namespace Lenticular
{
    /// <summary>
    /// The developer name changed from "Lenticular Games" to "Deep Threat Studios" (2026-11-16), and
    /// Windows keeps a game's saves under its developer's name (AppData\LocalLow\&lt;developer&gt;\Lenticular).
    /// On the first launch after the change, saves from the old folder are copied into the new one
    /// (only if the new one has none yet). The old folder is left as it was, as a backup.
    /// Settings kept in the Windows registry (by developer name too) start fresh once.
    /// </summary>
    public static class SaveFolderMove
    {
        public const string OldCompany = "Lenticular Games";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void MoveOldSaves()
        {
            if (Application.isEditor) return;   // (the Editor keeps its own test saves)
            try
            {
                string now = Path.GetFullPath(Application.persistentDataPath);
                var company = Directory.GetParent(now);
                if (company == null || company.Parent == null) return;
                string old = Path.GetFullPath(Path.Combine(company.Parent.FullName, OldCompany, Application.productName));
                if (string.Equals(old, now, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(old)) return;
                if (HasSaves(now) || !HasSaves(old)) return;

                foreach (string file in Directory.GetFiles(old, "*", SearchOption.AllDirectories))
                {
                    string name = Path.GetFileName(file);
                    if (name.StartsWith("Player", StringComparison.OrdinalIgnoreCase) && name.EndsWith(".log", StringComparison.OrdinalIgnoreCase)) continue;
                    string to = Path.Combine(now, file.Substring(old.Length).TrimStart('\\', '/'));
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    if (!File.Exists(to)) File.Copy(file, to);
                }
                Debug.Log($"Saves copied over from the old developer folder ({OldCompany}).");
            }
            catch (Exception e)
            {
                Debug.LogWarning("Couldn't copy the saves from the old developer folder: " + e.Message);
            }
        }

        // (Any save file at all: the Player.log Unity writes on every launch doesn't count.)
        static bool HasSaves(string dir) =>
            Directory.Exists(dir) && Directory.GetFiles(dir, "*.dat", SearchOption.AllDirectories).Length > 0;
    }
}
