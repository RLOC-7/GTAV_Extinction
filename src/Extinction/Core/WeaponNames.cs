using System;

namespace Extinction.Core
{
    /// <summary>
    /// Weapon name normalization. SHVDN <c>WeaponHash</c> members carry no
    /// <c>WEAPON_</c> prefix (Pistol, CarbineRifle, ...), while config, loot
    /// tables and save files use prefixed ids, so every parse site goes
    /// through here instead of duplicating the strip logic.
    /// </summary>
    public static class WeaponNames
    {
        public static string Normalize(string name)
        {
            if (string.IsNullOrEmpty(name)) return string.Empty;
            var trimmed = name.Trim();
            if (trimmed.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(7);
            }
            return trimmed;
        }

        public static string ToId(string name)
        {
            var normalized = Normalize(name);
            return string.IsNullOrEmpty(normalized) ? string.Empty : "WEAPON_" + normalized.ToUpperInvariant();
        }
    }
}
