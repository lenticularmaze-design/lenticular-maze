using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

namespace Lenticular
{
    // The saved records, and a simple stand-in for the game's run checks (the full checks aren't part of this copy).

    /// <summary>A run's timer.</summary>
    public sealed class GuardedFloat
    {
        public bool Tampered => false;
        public GuardedFloat(float value = 0f) => Value = value;
        public float Value { get; set; }
    }

    /// <summary>A run's counter.</summary>
    public sealed class GuardedInt
    {
        public bool Tampered => false;
        public GuardedInt(int value = 0) => Value = value;
        public int Value { get; set; }
    }

    /// <summary>Counts a run's steps and keeps any reason it shouldn't be saved (a stand-in: see the top of the file).</summary>
    public sealed class RunGuard
    {
        readonly CardinalMover _mover;
        readonly List<string> _reasons = new List<string>();
        Vector2Int _lastCell;
        int _steps;

        public int Steps => _steps;
        public IReadOnlyList<string> Reasons => _reasons;
        public bool Verified => _reasons.Count == 0;

        public RunGuard(MazeWorld world, MazeGoal goal, CardinalMover mover) { _mover = mover; _lastCell = mover.Cell; }

        public void Fail(string reason) { if (!_reasons.Contains(reason)) _reasons.Add(reason); }
        public void ClockTick(float gameDelta) { }
        public void ClockPaused() { }
        public void AllowTeleport() { }
        public void Watch() { if (_mover.Cell != _lastCell) { _steps++; _lastCell = _mover.Cell; } }
        public bool Finish(float elapsed, bool timerTampered, bool lockedWithoutKey) { Watch(); return Verified; }
    }

    /// <summary>
    /// Personal-best records (best time per seed and mode). Only runs that passed every RunGuard
    /// check get in. Three layers keep them hard to alter:
    /// - the file is encrypted (AES) with a key tied to the player's Steam account (or this PC
    ///   without Steam; see SaveAccount), so it can't be read or searched;
    /// - the whole file is signed (HMAC): an edited file, or one copied from another account, fails the
    ///   check, is set aside (renamed .tampered) and records start fresh;
    /// - every record carries its own signature too, checked whenever records are read, so a record
    ///   changed in memory while the game runs is dropped instead of shown or saved.
    /// </summary>
    public static class RecordBook
    {
        [Serializable]
        public class Entry
        {
            public long seed;
            public int mode;
            public float time;
            public int shifts;
            public string date;
            public string sig; // this record's own signature
            // The maze's fewest shifts (scored = 1), so the record has a score: the time plus the solo
            // penalty for each shift over that. Records from before solo scoring (scored = 0) don't
            // know it; they're scored with the maze's fewest shifts once it's played again.
            public int minShifts;
            public int scored;

            /// <summary>The record's solo score (<paramref name="minShiftsIfUnknown"/>: the maze's fewest shifts, for an old record).</summary>
            public float Score(int minShiftsIfUnknown)
            {
                int ms = scored == 1 ? minShifts : minShiftsIfUnknown;
                return SeedCode.TryDecode(seed, out _, out var diff, out _, out _, out _)
                    ? MatchSettings.SoloScore(time, shifts, ms, diff) : time;
            }

            /// <summary>The score for sorting and showing (an old record without its fewest shifts: its time).</summary>
            public float ShownScore => Score(shifts);

            public Entry Copy() => (Entry)MemberwiseClone();
        }

        /// <summary>
        /// Records beaten this session (the old best each time). Kept in memory only: they're gone when
        /// the game closes; only each seed's best is ever saved.
        /// </summary>
        public static readonly List<Entry> ReplacedThisSession = new List<Entry>();

        [Serializable]
        class FileData
        {
            public int version = 2;
            // Which maze generator the records were set on (MazePuzzle.Generation; missing = 0, the first).
            // A new generator builds a different maze for every seed, so older records are retired.
            public int mazes;
            public List<Entry> entries = new List<Entry>();
        }

        /// <summary>
        /// Records set on an older maze generator are for mazes that no longer exist (every seed builds
        /// a new maze): they go, with their ghosts. Runs once per file.
        /// </summary>
        static void RetireOldMazes()
        {
            if (_data.mazes == MazePuzzle.Generation) return;
            bool had = _data.entries.Count > 0;
            _data.entries.Clear();
            _data.mazes = MazePuzzle.Generation;
            try
            {
                string ghosts = Path.Combine(Path.GetDirectoryName(FilePath) ?? "", "ghosts");
                if (Directory.Exists(ghosts)) Directory.Delete(ghosts, true);
            }
            catch (Exception e) { Debug.LogWarning("[Lenticular] Couldn't clear old ghosts: " + e.Message); }
            if (had) Debug.Log("[Lenticular] Mazes changed: records from the old mazes were cleared.");
            Save();
        }

        const string FormatTag = "2:"; // encrypted files start with this (version 1 files were plain base64)

        static FileData _data;
        static string _pathOverride;

        /// <summary>True if the last load found an edited records file (shown once, then cleared).</summary>
        public static bool TamperedOnLoad { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            _data = null;
            TamperedOnLoad = false;
            ReplacedThisSession.Clear();
        }

        internal const string FileName = "lenticular_records.dat";
        static string FilePath => _pathOverride ?? SaveAccount.PathOf(FileName);

        /// <summary>Forget what's loaded (the save account changed).</summary>
        internal static void Reload() => _data = null;

        /// <summary>
        /// A records file signed for this PC (the old way): checked, re-signed and re-encrypted for
        /// the current account, written to <paramref name="to"/>. Nothing happens if it's missing or
        /// the account already has records.
        /// </summary>
        internal static void Migrate(string from, string to)
        {
            if (!File.Exists(from) || File.Exists(to) || from == to) return;
            var oldPath = _pathOverride;
            bool ok;
            try
            {
                s_identityOverride = SaveAccount.DeviceIdentity;
                _pathOverride = from;
                _data = null;
                Load();
                ok = !TamperedOnLoad;
            }
            finally { s_identityOverride = null; }
            try
            {
                if (ok)
                {
                    foreach (var e in _data.entries) if (e != null) e.sig = EntrySig(e);
                    _pathOverride = to;
                    Save();
                    SaveAccount.SetAside(from);
                }
            }
            catch (Exception e) { Debug.LogWarning($"[Lenticular] Couldn't move records: {e.Message}"); }
            finally
            {
                _pathOverride = oldPath;
                _data = null;
                TamperedOnLoad = false;
            }
        }

        /// <summary>For tests: use another file (null = the real one).</summary>
        public static void UseFile(string path)
        {
            _pathOverride = path;
            _data = null;
            TamperedOnLoad = false;
        }

        /// <summary>
        /// Personal records are for the runs you'd work a time down on: Normal and Locked. Challenge and
        /// Hardcore runs (any mix) aren't kept or shown (older ones stay in the file, ignored).
        /// </summary>
        public static bool Keeps(GameMode mode) => mode == GameMode.Normal || mode == GameMode.Locked;
        public static readonly GameMode[] KeptModes = { GameMode.Normal, GameMode.Locked };

        public static Entry Best(long seed, GameMode mode)
        {
            if (!Keeps(mode)) return null;
            Load();
            DropAltered();
            foreach (var e in _data.entries)
                if (e.seed == seed && e.mode == (int)mode) return e;
            return null;
        }

        /// <summary>Every personal record (one per seed and mode), as copies, fastest first.</summary>
        public static List<Entry> All()
        {
            Load();
            DropAltered();
            var list = new List<Entry>(_data.entries.Count);
            foreach (var e in _data.entries) if (Keeps((GameMode)e.mode)) list.Add(e.Copy());
            list.Sort((a, b) => a.ShownScore.CompareTo(b.ShownScore));
            return list;
        }

        /// <summary>
        /// Record a verified finish. The best SCORE per seed and mode is kept (time plus the solo
        /// penalty for shifts over <paramref name="minShifts"/>). Returns true if it's a new personal
        /// best (and saves it); the old one goes to <see cref="ReplacedThisSession"/>.
        /// </summary>
        public static bool Submit(long seed, GameMode mode, float time, int shifts, int minShifts)
        {
            if (!Keeps(mode)) return false;
            Load();
            var best = Best(seed, mode);
            var run = new Entry { seed = seed, mode = (int)mode, time = time, shifts = shifts, minShifts = minShifts, scored = 1 };
            if (best != null && best.Score(minShifts) <= run.Score(minShifts)) return false;
            if (best == null)
            {
                best = new Entry { seed = seed, mode = (int)mode };
                _data.entries.Add(best);
            }
            else ReplacedThisSession.Add(best.Copy());
            best.time = time;
            best.shifts = shifts;
            best.minShifts = minShifts;
            best.scored = 1;
            best.date = DateTime.UtcNow.ToString("yyyy-MM-dd");
            best.sig = EntrySig(best);
            Save();
            return true;
        }

        /// <summary>A record's own signature: its seed, mode, exact time, shifts and date (and fewest shifts, once scored).</summary>
        static string EntrySig(Entry e)
        {
            int timeBits = BitConverter.ToInt32(BitConverter.GetBytes(e.time), 0);
            string scoredPart = e.scored == 1 ? $"|m{e.minShifts}" : ""; // (older records keep their original signature)
            return Sign($"rec|{e.seed}|{e.mode}|{timeBits}|{e.shifts}|{e.date}{scoredPart}").Substring(0, 24);
        }

        /// <summary>Remove any record whose signature no longer matches it (changed in memory).</summary>
        static void DropAltered()
        {
            if (_data.entries.RemoveAll(e => e == null || e.sig != EntrySig(e)) > 0) Save();
        }

        static void Load()
        {
            if (_data != null) return;
            _data = new FileData { mazes = MazePuzzle.Generation };
            if (!File.Exists(FilePath)) return;
            try
            {
                var lines = File.ReadAllLines(FilePath);
                if (lines.Length >= 2 && Sign(lines[0]) == lines[1].Trim())
                {
                    bool old = !lines[0].StartsWith(FormatTag, StringComparison.Ordinal);
                    var json = old
                        ? Encoding.UTF8.GetString(Convert.FromBase64String(lines[0]))
                        : Decrypt(lines[0].Substring(FormatTag.Length));
                    _data = JsonUtility.FromJson<FileData>(json) ?? new FileData();
                    if (old)
                    {
                        // A version 1 file (signed but not encrypted): sign each record and save it encrypted.
                        foreach (var e in _data.entries) if (e != null) e.sig = EntrySig(e);
                        _data.version = 2;
                        Save();
                    }
                    else if (_data.entries.RemoveAll(e => e == null || e.sig != EntrySig(e)) > 0)
                    {
                        // A signed file whose records don't match their own signatures: treat as tampered.
                        throw new InvalidDataException();
                    }
                    RetireOldMazes();
                    return;
                }
            }
            catch (Exception) { /* unreadable counts as tampered */ }

            // Signature doesn't match: keep the edited file for reference, start fresh.
            TamperedOnLoad = true;
            try { File.Copy(FilePath, FilePath + ".tampered", true); File.Delete(FilePath); } catch (Exception) { }
            _data = new FileData { mazes = MazePuzzle.Generation };
        }

        public static void ClearTamperNotice() => TamperedOnLoad = false;

        // ---------------- Ghosts: each record's run (its recording), for training to race ----------------

        static string GhostPath(long seed, GameMode mode) =>
            Path.Combine(Path.GetDirectoryName(FilePath) ?? "", "ghosts", $"{seed}_{(int)mode}.ghost");

        static string GhostSig(long seed, GameMode mode, string body) => Sign($"ghost|{seed}|{(int)mode}|{body}");

        /// <summary>The new record's ghost: its run's recording, encrypted and signed (null: it has none, so any old ghost goes).</summary>
        public static void SaveGhost(long seed, GameMode mode, RunLog log)
        {
            string path = GhostPath(seed, mode);
            try
            {
                if (log == null) { if (File.Exists(path)) File.Delete(path); return; }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                string body = Encrypt(Convert.ToBase64String(log.ToBytes()));
                File.WriteAllLines(path, new[] { body, GhostSig(seed, mode, body) });
            }
            catch (Exception e) { Debug.LogWarning("[Lenticular] Couldn't save the record's ghost: " + e.Message); }
        }

        /// <summary>A record's ghost (null if it has none, or the file was edited).</summary>
        public static RunLog LoadGhost(long seed, GameMode mode)
        {
            try
            {
                string path = GhostPath(seed, mode);
                if (!File.Exists(path)) return null;
                var lines = File.ReadAllLines(path);
                if (lines.Length < 2 || GhostSig(seed, mode, lines[0]) != lines[1].Trim()) return null;
                return RunLog.FromBytes(Convert.FromBase64String(Decrypt(lines[0])));
            }
            catch (Exception) { return null; }
        }

        static void Save()
        {
            var body = FormatTag + Encrypt(JsonUtility.ToJson(_data));
            var temp = FilePath + ".tmp";
            File.WriteAllLines(temp, new[] { body, Sign(body) });
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(temp, FilePath);
        }

        // ---- Encryption: AES-256 (CBC), a fresh random IV per save, key derived from the signing key ----

        static byte[] _aesKey;

        static byte[] AesKey()
        {
            Sign(""); // makes sure _key is the current identity's (and clears _aesKey if that changed)
            if (_aesKey == null)
            {
                using (var sha = SHA256.Create())
                {
                    var salted = new byte[_key.Length + 4];
                    _key.CopyTo(salted, 0);
                    salted[_key.Length] = 0x6c; salted[_key.Length + 1] = 0x65; salted[_key.Length + 2] = 0x6e; salted[_key.Length + 3] = 0x73;
                    _aesKey = sha.ComputeHash(salted);
                }
            }
            return _aesKey;
        }

        static string Encrypt(string text)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = AesKey();
                aes.GenerateIV();
                using (var enc = aes.CreateEncryptor())
                {
                    var plain = Encoding.UTF8.GetBytes(text);
                    var cipher = enc.TransformFinalBlock(plain, 0, plain.Length);
                    var all = new byte[aes.IV.Length + cipher.Length];
                    aes.IV.CopyTo(all, 0);
                    cipher.CopyTo(all, aes.IV.Length);
                    return Convert.ToBase64String(all);
                }
            }
        }

        static string Decrypt(string base64)
        {
            var all = Convert.FromBase64String(base64);
            using (var aes = Aes.Create())
            {
                aes.Key = AesKey();
                var iv = new byte[16];
                Array.Copy(all, iv, 16);
                aes.IV = iv;
                using (var dec = aes.CreateDecryptor())
                    return Encoding.UTF8.GetString(dec.TransformFinalBlock(all, 16, all.Length - 16));
            }
        }

        static byte[] _key;
        static string _keyIdentity;
        static string s_identityOverride; // (while moving a PC-signed file to the account)

        /// <summary>
        /// HMAC-SHA256 of the file body, keyed by a built-in secret mixed with whose saves these are:
        /// the Steam account, or this PC without Steam (see <see cref="SaveAccount"/>). Also signs the
        /// stats, ranked rating and challenge progress files.
        /// </summary>
        internal static string Sign(string body)
        {
            string identity = s_identityOverride ?? SaveAccount.Identity;
            if (_key == null || _keyIdentity != identity)
            {
                _key = KeyFor(identity);
                _keyIdentity = identity;
                _aesKey = null; // the records encryption key comes from this one
            }
            return Hmac(_key, body);
        }

        /// <summary>The signature <paramref name="body"/> would have for another identity (e.g. this PC, for old saves).</summary>
        internal static string SignAs(string body, string identity) => Hmac(KeyFor(identity), body);

        static byte[] KeyFor(string identity)
        {
            // The secret is stored split and masked so it isn't one obvious string in the build.
            byte[] a = { 0x9a, 0xae, 0xcf, 0x91, 0x08, 0x6b, 0x8f, 0xa6, 0xa4, 0x0a, 0xb0, 0x24, 0x25, 0x90, 0x04, 0xb6 };
            byte[] b = { 0xc3, 0x34, 0x3f, 0xae, 0x53, 0xe2, 0x5e, 0x7d, 0xae, 0x92, 0x45, 0x27, 0xaa, 0x54, 0x74, 0x50 };
            var mix = new byte[a.Length];
            for (int i = 0; i < a.Length; i++) mix[i] = (byte)(a[i] ^ b[(i * 7) % b.Length] ^ (i * 13));
            var who = Encoding.UTF8.GetBytes(identity ?? "");
            using (var sha = SHA256.Create())
            {
                var all = new byte[mix.Length + who.Length];
                mix.CopyTo(all, 0);
                who.CopyTo(all, mix.Length);
                return sha.ComputeHash(all);
            }
        }

        static string Hmac(byte[] key, string body)
        {
            using (var hmac = new HMACSHA256(key))
                return BitConverter.ToString(hmac.ComputeHash(Encoding.UTF8.GetBytes(body))).Replace("-", "");
        }
    }
}
