using System;
using System.IO;
using System.Text;

namespace Extinction.Core
{
    public static class SaveFiles
    {
        public const int SaveVersion = 1;

        public static string BackupPath(string path)
        {
            return string.IsNullOrEmpty(path) ? null : path + ".bak";
        }

        public static void WriteAtomic(string path, string content)
        {
            if (string.IsNullOrEmpty(path)) return;
            if (IsFutureVersionOnDisk(path))
            {
                // Never clobber a newer save with older-version data: park
                // ours in a sidecar and leave the future file (and .bak) alone.
                try
                {
                    int v = ReadVersion(File.ReadAllText(path, Encoding.UTF8));
                    File.WriteAllText(path + ".refused-v" + v + ".ini", content ?? string.Empty, Encoding.UTF8);
                }
                catch { }
                return;
            }
            try
            {
                if (File.Exists(path)) File.Copy(path, BackupPath(path), true);
            }
            catch { }
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content ?? string.Empty, Encoding.UTF8);
            File.Copy(tmp, path, true);
            try { File.Delete(tmp); } catch { }
        }

        public static bool TryReadText(string path, out string text)
        {
            text = null;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
                text = File.ReadAllText(path, Encoding.UTF8);
                return true;
            }
            catch { return false; }
        }

        public static bool TryReadBackupText(string path, out string text)
        {
            return TryReadText(BackupPath(path), out text);
        }

        /// <summary>Reads the SaveVersion= line; -1 when absent or invalid (legacy/foreign).</summary>
        public static int ReadVersion(string text)
        {
            if (string.IsNullOrEmpty(text)) return -1;
            foreach (var rawLine in text.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (!line.StartsWith("SaveVersion=", StringComparison.OrdinalIgnoreCase)) continue;
                var value = line.Substring("SaveVersion=".Length).Trim();
                if (int.TryParse(value, out var version)) return version;
                return -1;
            }
            return -1;
        }

        /// <summary>Future versions are refused (backup/defaults instead); missing counts as legacy.</summary>
        public static bool IsSupportedVersion(string text)
        {
            return ReadVersion(text) <= SaveVersion;
        }

        /// <summary>True when the file on disk carries a newer SaveVersion than this build.</summary>
        public static bool IsFutureVersionOnDisk(string path)
        {
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path)) return false;
                return ReadVersion(File.ReadAllText(path, Encoding.UTF8)) > SaveVersion;
            }
            catch { return false; }
        }
    }
}
