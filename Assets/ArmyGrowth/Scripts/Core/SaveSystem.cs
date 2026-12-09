using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

namespace ArmyGrowth
{
    public enum LoadResult
    {
        Fresh = 0,               // no save yet (first launch)
        Loaded = 1,              // main file read and verified
        RecoveredFromBackup = 2, // main file damaged; the previous good save was used
        CorruptReset = 3         // both files unreadable; started fresh (the bad files are kept aside)
    }

    /// <summary>On-disk wrapper: format version, timestamp and an integrity checksum around the profile.</summary>
    [Serializable]
    public sealed class SaveEnvelope
    {
        public int version;
        public string savedAtUtc;
        public string checksum;
        public PlayerProfile profile;
    }

    /// <summary>
    /// Local, offline save of the player profile as JSON in Application.persistentDataPath.
    ///
    /// Crash safety: writes go to a temp file first, the current save is copied to a .bak, then the
    /// temp file replaces the main one. A power cut at any point leaves either the old or the new
    /// save intact. Every file carries a checksum; a file that fails it (truncated, edited, disk
    /// error) is skipped in favour of the backup. Unknown newer versions are refused rather than
    /// overwritten (a downgrade never destroys progress).
    /// </summary>
    public sealed class SaveSystem
    {
        public const int CurrentVersion = 1;
        public const string FileName = "armygrowth_save.json";

        readonly string directory;
        public string MainPath => Path.Combine(directory, FileName);
        public string BackupPath => MainPath + ".bak";
        string TempPath => MainPath + ".tmp";

        /// <summary>Last error message (for logs and tests); empty when the last operation succeeded.</summary>
        public string LastError { get; private set; } = "";

        public SaveSystem(string directory)
        {
            this.directory = directory;
        }

        // ------------------------------------------------------------------ load

        public LoadResult Load(out PlayerProfile profile, int levelCount)
        {
            LastError = "";
            bool mainExists = File.Exists(MainPath), backupExists = File.Exists(BackupPath);
            if (!mainExists && !backupExists)
            {
                profile = Fresh(levelCount);
                return LoadResult.Fresh;
            }

            if (mainExists && TryRead(MainPath, out profile))
            {
                profile.EnsureSize(levelCount);
                return LoadResult.Loaded;
            }
            if (backupExists && TryRead(BackupPath, out profile))
            {
                profile.EnsureSize(levelCount);
                Quarantine(MainPath);
                return LoadResult.RecoveredFromBackup;
            }

            Quarantine(MainPath);
            Quarantine(BackupPath);
            profile = Fresh(levelCount);
            return LoadResult.CorruptReset;
        }

        static PlayerProfile Fresh(int levelCount)
        {
            var p = new PlayerProfile();
            p.EnsureSize(levelCount);
            return p;
        }

        bool TryRead(string path, out PlayerProfile profile)
        {
            profile = null;
            try
            {
                var text = File.ReadAllText(path, Encoding.UTF8);
                var env = JsonUtility.FromJson<SaveEnvelope>(text);
                if (env == null || env.profile == null) { LastError = $"{Path.GetFileName(path)}: empty or not a save"; return false; }
                if (env.version > CurrentVersion) { LastError = $"{Path.GetFileName(path)}: made by a newer version ({env.version})"; return false; }
                if (env.checksum != Checksum(JsonUtility.ToJson(env.profile))) { LastError = $"{Path.GetFileName(path)}: checksum mismatch"; return false; }
                profile = Migrate(env.profile, env.version);
                return true;
            }
            catch (Exception e)
            {
                LastError = $"{Path.GetFileName(path)}: {e.GetType().Name} {e.Message}";
                return false;
            }
        }

        /// <summary>Upgrades older save formats. Version 1 is the first shipped format.</summary>
        static PlayerProfile Migrate(PlayerProfile p, int fromVersion)
        {
            // Future format changes go here, e.g. if (fromVersion < 2) { ... }
            return p;
        }

        /// <summary>Moves an unreadable file aside (kept for support/debugging, never loaded again).</summary>
        void Quarantine(string path)
        {
            try
            {
                if (!File.Exists(path)) return;
                string dest = path + ".corrupt";
                if (File.Exists(dest)) File.Delete(dest);
                File.Move(path, dest);
            }
            catch (Exception e) { LastError = "quarantine failed: " + e.Message; }
        }

        // ------------------------------------------------------------------ save

        public bool Save(PlayerProfile profile)
        {
            LastError = "";
            try
            {
                Directory.CreateDirectory(directory);
                if (File.Exists(MainPath) && IsNewerVersion(MainPath))
                {
                    LastError = "existing save is from a newer version; not overwriting";
                    return false;
                }

                var env = new SaveEnvelope
                {
                    version = CurrentVersion,
                    savedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                    profile = profile
                };
                env.checksum = Checksum(JsonUtility.ToJson(profile));
                var json = JsonUtility.ToJson(env, true);

                using (var fs = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
                using (var w = new StreamWriter(fs, new UTF8Encoding(false)))
                {
                    w.Write(json);
                    w.Flush();
                    fs.Flush(true);
                }
                if (File.Exists(MainPath)) File.Copy(MainPath, BackupPath, true);
                File.Copy(TempPath, MainPath, true);
                File.Delete(TempPath);
                return true;
            }
            catch (Exception e)
            {
                LastError = $"save failed: {e.GetType().Name} {e.Message}";
                return false;
            }
        }

        bool IsNewerVersion(string path)
        {
            try
            {
                var env = JsonUtility.FromJson<SaveEnvelope>(File.ReadAllText(path, Encoding.UTF8));
                return env != null && env.version > CurrentVersion;
            }
            catch { return false; }
        }

        /// <summary>Deletes all save files (Settings → Reset progress).</summary>
        public void DeleteAll()
        {
            foreach (var p in new[] { MainPath, BackupPath, TempPath, MainPath + ".corrupt", BackupPath + ".corrupt" })
            {
                try { if (File.Exists(p)) File.Delete(p); }
                catch (Exception e) { LastError = "delete failed: " + e.Message; }
            }
        }

        /// <summary>FNV-1a 32-bit hash as hex. Detects damage, not tampering (it isn't a security feature).</summary>
        public static string Checksum(string text)
        {
            uint h = 2166136261;
            foreach (char c in text)
            {
                h ^= c;
                h *= 16777619;
            }
            return h.ToString("x8", CultureInfo.InvariantCulture);
        }
    }
}
