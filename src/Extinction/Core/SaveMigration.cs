using System;

namespace Extinction.Core
{
    /// <summary>
    /// Forward-migrates save text to the current <see cref="SaveFiles.SaveVersion"/>.
    /// v1 is the first versioned format: legacy files without a SaveVersion=
    /// line are normalized with a v1 header (identical parse result); newer
    /// versions are refused upstream by
    /// <see cref="SaveFiles.IsSupportedVersion"/>. Add a branch per future
    /// version here instead of scattering upgrades across loaders.
    /// </summary>
    public static class SaveMigration
    {
        public static string Migrate(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (SaveFiles.ReadVersion(text) >= 0) return text;
            return "SaveVersion=" + SaveFiles.SaveVersion + "\r\n" + text;
        }
    }
}
