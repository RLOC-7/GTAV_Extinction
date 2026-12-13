using System;

namespace Extinction.Loot
{
    /// <summary>
    /// Curated bonus-weapon pool for event crates (GTA-free so xUnit can
    /// cover it). Only standard firearms: no heavies, explosives,
    /// throwables or melee. Every entry must parse via TryParseWeapon.
    /// </summary>
    public static class BonusWeaponPolicy
    {
        public static readonly string[] AllowedWeapons = new[]
        {
            "WEAPON_PISTOL",
            "WEAPON_COMBATPISTOL",
            "WEAPON_APPISTOL",
            "WEAPON_PISTOL50",
            "WEAPON_HEAVYPISTOL",
            "WEAPON_MACHINEPISTOL",
            "WEAPON_SMG",
            "WEAPON_MICROSMG",
            "WEAPON_ASSAULTSMG",
            "WEAPON_PUMPSHOTGUN",
            "WEAPON_SAWNOFFSHOTGUN",
            "WEAPON_ASSAULTSHOTGUN",
            "WEAPON_BULLPUPRIFLE",
            "WEAPON_COMBATSHOTGUN",
            "WEAPON_ASSAULTRIFLE",
            "WEAPON_CARBINERIFLE",
            "WEAPON_ADVANCEDRIFLE",
            "WEAPON_SPECIALCARBINE",
            "WEAPON_SNIPERRIFLE",
            "WEAPON_MARKSMANRIFLE",
        };

        public static bool IsAllowed(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId)) return false;
            foreach (var allowed in AllowedWeapons)
            {
                if (allowed.Equals(weaponId.Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
