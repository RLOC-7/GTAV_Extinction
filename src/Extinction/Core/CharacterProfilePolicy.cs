using System;
using System.Collections.Generic;
using System.IO;

namespace Extinction.Core
{
    /// <summary>
    /// Pure per-character save file naming and legacy migration rules so each
    /// Story Mode protagonist (Michael, Franklin, Trevor) and Freemode ped keeps
    /// an independent inventory, equipment loadout, vitals, and skill tree.
    /// No GTA runtime calls; fully unit-testable.
    /// </summary>
    public static class CharacterProfilePolicy
    {
        public const string DefaultKey = "default";

        private static readonly string[] KnownKeys =
        {
            "michael",
            "franklin",
            "trevor",
            "freemode"
        };

        public static IReadOnlyList<string> AllKnownKeys => KnownKeys;

        public static string KeyFor(PlayerPedKind kind)
        {
            switch (kind)
            {
                case PlayerPedKind.Michael: return "michael";
                case PlayerPedKind.Franklin: return "franklin";
                case PlayerPedKind.Trevor: return "trevor";
                case PlayerPedKind.Freemode: return "freemode";
                default: return DefaultKey;
            }
        }

        public static string DisplayName(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return "Padrao";
            switch (key.Trim().ToLowerInvariant())
            {
                case "michael": return "Michael";
                case "franklin": return "Franklin";
                case "trevor": return "Trevor";
                case "freemode": return "Online";
                default: return "Padrao";
            }
        }

        public static string ResolveSavePath(string baseSavePath, string characterKey)
        {
            if (string.IsNullOrWhiteSpace(baseSavePath)) return null;
            if (string.IsNullOrWhiteSpace(characterKey)
                || characterKey.Trim().Equals(DefaultKey, StringComparison.OrdinalIgnoreCase))
            {
                return baseSavePath;
            }

            string dir = Path.GetDirectoryName(baseSavePath) ?? string.Empty;
            string name = Path.GetFileNameWithoutExtension(baseSavePath);
            string ext = Path.GetExtension(baseSavePath);
            string file = name + "_" + characterKey.Trim().ToLowerInvariant() + ext;
            return string.IsNullOrEmpty(dir) ? file : Path.Combine(dir, file);
        }

        /// <summary>
        /// Migrates a pre-profile legacy save file (extinction_save.ini /
        /// extinction_progression.ini) to the first played character only when
        /// no per-character save exists yet, so other protagonists start fresh.
        /// </summary>
        public static bool ShouldFallbackToLegacy(
            bool targetProfileExists,
            bool legacyExists,
            bool anyNamedProfileExists)
        {
            return !targetProfileExists && legacyExists && !anyNamedProfileExists;
        }

        public static bool AnyNamedProfileExists(string baseSavePath, Func<string, bool> fileExists)
        {
            if (string.IsNullOrWhiteSpace(baseSavePath) || fileExists == null) return false;
            foreach (var key in KnownKeys)
            {
                var path = ResolveSavePath(baseSavePath, key);
                if (!string.IsNullOrEmpty(path) && (fileExists(path) || fileExists(path + ".bak")))
                    return true;
            }
            return false;
        }
    }
}
