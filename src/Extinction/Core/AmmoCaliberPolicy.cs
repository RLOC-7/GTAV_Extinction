using System;
using System.Collections.Generic;

namespace Extinction.Core
{
    /// <summary>
    /// Pure caliber-based ammo mapping so weapons sharing the same caliber
    /// share a single AMMO:* inventory item instead of one variant per weapon.
    /// Legacy AMMO:WEAPON_* keys are normalized to their caliber automatically.
    /// No GTA runtime calls; fully unit-testable.
    /// </summary>
    public static class AmmoCaliberPolicy
    {
        public const string Caliber9mm = "AMMO:9MM";
        public const string Caliber45Acp = "AMMO:45ACP";
        public const string Caliber50Cal = "AMMO:50CAL";
        public const string Caliber556 = "AMMO:556";
        public const string Caliber762 = "AMMO:762";
        public const string Caliber12g = "AMMO:12G";
        public const string CaliberSniper = "AMMO:SNIPER";
        public const string CaliberHeavy = "AMMO:HEAVY";

        private static readonly Dictionary<string, string> WeaponToCaliber =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                // 9mm (pistols + SMGs)
                { "PISTOL", Caliber9mm },
                { "PISTOL_MK2", Caliber9mm },
                { "PISTOLMK2", Caliber9mm },
                { "COMBATPISTOL", Caliber9mm },
                { "APPISTOL", Caliber9mm },
                { "SNSPISTOL", Caliber9mm },
                { "SNSPISTOL_MK2", Caliber9mm },
                { "SNSPISTOLMK2", Caliber9mm },
                { "VINTAGEPISTOL", Caliber9mm },
                { "CERAMICPISTOL", Caliber9mm },
                { "MACHINEPISTOL", Caliber9mm },
                { "SMG", Caliber9mm },
                { "SMG_MK2", Caliber9mm },
                { "SMGMK2", Caliber9mm },
                { "MICROSMG", Caliber9mm },
                { "MINISMG", Caliber9mm },
                { "COMBATPDW", Caliber9mm },
                { "TACTICALSMG", Caliber9mm },

                // .45 ACP
                { "HEAVYPISTOL", Caliber45Acp },
                { "GUSENBERG", Caliber45Acp },

                // .50 / Revolver
                { "PISTOL50", Caliber50Cal },
                { "REVOLVER", Caliber50Cal },
                { "REVOLVER_MK2", Caliber50Cal },
                { "HEAVYREVOLVER", Caliber50Cal },
                { "HEAVYREVOLVERMK2", Caliber50Cal },
                { "DOUBLEACTION", Caliber50Cal },
                { "DOUBLEACTIONREVOLVER", Caliber50Cal },
                { "NAVYREVOLVER", Caliber50Cal },
                { "MARKSMANPISTOL", Caliber50Cal },
                { "GADGETPISTOL", Caliber50Cal },
                { "PERICOPISTOL", Caliber50Cal },

                // 5.56mm (carbines & modern rifles)
                { "CARBINERIFLE", Caliber556 },
                { "CARBINERIFLE_MK2", Caliber556 },
                { "CARBINERIFLEMK2", Caliber556 },
                { "SPECIALCARBINE", Caliber556 },
                { "SPECIALCARBINE_MK2", Caliber556 },
                { "SPECIALCARBINEMK2", Caliber556 },
                { "BULLPUPRIFLE", Caliber556 },
                { "BULLPUPRIFLE_MK2", Caliber556 },
                { "BULLPUPRIFLEMK2", Caliber556 },
                { "ADVANCEDRIFLE", Caliber556 },
                { "COMPACTRIFLE", Caliber556 },
                { "MILITARYRIFLE", Caliber556 },
                { "HEAVYRIFLE", Caliber556 },
                { "TACTICALRIFLE", Caliber556 },
                { "SERVICECARBINE", Caliber556 },
                { "BATTLERIFLE", Caliber556 },

                // 7.62mm (AK-style rifles & LMGs)
                { "ASSAULTRIFLE", Caliber762 },
                { "ASSAULTRIFLE_MK2", Caliber762 },
                { "ASSAULTRIFLEMK2", Caliber762 },
                { "MG", Caliber762 },
                { "COMBATMG", Caliber762 },
                { "COMBATMG_MK2", Caliber762 },
                { "COMBATMGMK2", Caliber762 },

                // 12 gauge shotguns
                { "SHOTGUN", Caliber12g },
                { "PUMPSHOTGUN", Caliber12g },
                { "PUMPSHOTGUN_MK2", Caliber12g },
                { "PUMPSHOTGUNMK2", Caliber12g },
                { "SAWNOFFSHOTGUN", Caliber12g },
                { "ASSAULTSHOTGUN", Caliber12g },
                { "BULLPUPSHOTGUN", Caliber12g },
                { "HEAVYSHOTGUN", Caliber12g },
                { "SWEEPERSHOTGUN", Caliber12g },
                { "AUTOSHOTGUN", Caliber12g },
                { "DBSHOTGUN", Caliber12g },
                { "DOUBLEBARRELSHOTGUN", Caliber12g },
                { "COMBATSHOTGUN", Caliber12g },

                // Sniper / DMR
                { "SNIPERRIFLE", CaliberSniper },
                { "HEAVYSNIPER", CaliberSniper },
                { "HEAVYSNIPER_MK2", CaliberSniper },
                { "HEAVYSNIPERMK2", CaliberSniper },
                { "MARKSMANRIFLE", CaliberSniper },
                { "MARKSMANRIFLE_MK2", CaliberSniper },
                { "MARKSMANRIFLEMK2", CaliberSniper },
                { "PRECISIONRIFLE", CaliberSniper },
                { "MUSKET", CaliberSniper },

                // Heavy / launcher
                { "RPG", CaliberHeavy },
                { "HOMINGLAUNCHER", CaliberHeavy },
                { "GRENADELAUNCHER", CaliberHeavy },
                { "COMPACTLAUNCHER", CaliberHeavy },
                { "COMPACTGRENADELAUNCHER", CaliberHeavy },
                { "MINIGUN", CaliberHeavy },
                { "RAILGUN", CaliberHeavy },
                { "RAILGUNXM3", CaliberHeavy },
                { "FIREWORK", CaliberHeavy },
                { "EMPLAUNCHER", CaliberHeavy },
                { "WIDOWMAKER", CaliberHeavy },
            };

        private static readonly HashSet<string> CanonicalCalibers =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                Caliber9mm,
                Caliber45Acp,
                Caliber50Cal,
                Caliber556,
                Caliber762,
                Caliber12g,
                CaliberSniper,
                CaliberHeavy,
            };

        public static IReadOnlyCollection<string> AllCalibers => CanonicalCalibers;

        public static bool IsCanonicalCaliber(string id)
        {
            return !string.IsNullOrEmpty(id) && CanonicalCalibers.Contains(id.Trim());
        }

        public static bool IsAmmoId(string id)
        {
            return !string.IsNullOrEmpty(id) && id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Maps a weapon name/id (e.g. "WEAPON_COMBATPISTOL", "CarbineRifle")
        /// or a legacy ammo id (e.g. "AMMO:WEAPON_PISTOL") to its shared caliber
        /// ammo id (e.g. "AMMO:9MM"). Falls back to "AMMO:WEAPON_*" if unknown.
        /// </summary>
        public static string ResolveAmmoId(string weaponOrAmmoId)
        {
            if (string.IsNullOrWhiteSpace(weaponOrAmmoId)) return string.Empty;
            string trimmed = weaponOrAmmoId.Trim();

            if (IsCanonicalCaliber(trimmed))
                return trimmed.ToUpperInvariant();

            if (trimmed.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
            {
                string suffix = trimmed.Substring(5).Trim();
                if (IsCanonicalCaliber("AMMO:" + suffix))
                    return ("AMMO:" + suffix).ToUpperInvariant();
                string normalizedWeapon = WeaponNames.Normalize(suffix);
                if (WeaponToCaliber.TryGetValue(normalizedWeapon, out var cal))
                    return cal;
                return "AMMO:" + WeaponNames.ToId(suffix);
            }

            string weaponKey = WeaponNames.Normalize(trimmed);
            if (WeaponToCaliber.TryGetValue(weaponKey, out var caliber))
                return caliber;

            string canonicalWeaponId = WeaponNames.ToId(trimmed);
            return string.IsNullOrEmpty(canonicalWeaponId) ? string.Empty : "AMMO:" + canonicalWeaponId;
        }

        /// <summary>
        /// Normalizes AMMO:* ids to their shared caliber. Leaves non-ammo ids untouched.
        /// </summary>
        public static string NormalizeAmmoId(string id)
        {
            if (!IsAmmoId(id)) return id;
            return ResolveAmmoId(id);
        }

        /// <summary>
        /// Returns the short caliber key without the "AMMO:" prefix (e.g. "9MM").
        /// </summary>
        public static string GetCaliberKey(string weaponOrAmmoId)
        {
            string resolved = ResolveAmmoId(weaponOrAmmoId);
            return resolved.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)
                ? resolved.Substring(5)
                : resolved;
        }

        /// <summary>
        /// Returns true if the given weapon accepts the given ammo id.
        /// </summary>
        public static bool MatchesCaliber(string ammoId, string weaponId)
        {
            if (string.IsNullOrWhiteSpace(ammoId) || string.IsNullOrWhiteSpace(weaponId)) return false;
            string expected = ResolveAmmoId(weaponId);
            string actual = ResolveAmmoId(ammoId);
            return !string.IsNullOrEmpty(expected)
                && string.Equals(expected, actual, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Friendly Portuguese display label for a canonical caliber ammo id,
        /// or null when the id is not a known caliber.
        /// </summary>
        public static string DisplayName(string ammoId)
        {
            if (string.IsNullOrEmpty(ammoId)) return null;
            string resolved = NormalizeAmmoId(ammoId);
            switch (resolved.ToUpperInvariant())
            {
                case Caliber9mm: return "Balas 9mm";
                case Caliber45Acp: return "Balas .45 ACP";
                case Caliber50Cal: return "Balas .50";
                case Caliber556: return "Balas 5.56mm";
                case Caliber762: return "Balas 7.62mm";
                case Caliber12g: return "Balas 12g";
                case CaliberSniper: return "Balas Sniper";
                case CaliberHeavy: return "Balas Pesada";
                default: return null;
            }
        }
    }
}
