using System;
using System.Collections.Generic;

namespace Extinction.Survival
{
    public static class WeaponSuppressorPolicy
    {
        private const uint PistolFam = 0x65EA7EBB;
        private const uint PistolSupp = 0xC304849A;
        private const uint RifleSupp = 0x837445AA;
        private const uint AssaultSupp = 0xA73D4664;
        private const uint PumpSupp = 0xE608B35E;

        public static readonly uint[] SuppressorComponents =
        {
            PistolSupp, RifleSupp, AssaultSupp, PumpSupp
        };

        private static readonly Dictionary<string, uint> Components = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
        {
            { "WEAPON_PISTOL", PistolFam },
            { "WEAPON_COMBATPISTOL", PistolSupp },
            { "WEAPON_APPISTOL", PistolSupp },
            { "WEAPON_HEAVYPISTOL", PistolSupp },
            { "WEAPON_VINTAGEPISTOL", PistolSupp },
            { "WEAPON_MACHINEPISTOL", PistolSupp },
            { "WEAPON_SMG", PistolSupp },
            { "WEAPON_MICROSMG", AssaultSupp },
            { "WEAPON_ASSAULTSMG", AssaultSupp },
            { "WEAPON_ASSAULTRIFLE", AssaultSupp },
            { "WEAPON_SPECIALCARBINE", AssaultSupp },
            { "WEAPON_HEAVYSHOTGUN", AssaultSupp },
            { "WEAPON_SNIPERRIFLE", AssaultSupp },
            { "WEAPON_PISTOL50", AssaultSupp },
            { "WEAPON_CARBINERIFLE", RifleSupp },
            { "WEAPON_ADVANCEDRIFLE", RifleSupp },
            { "WEAPON_BULLPUPRIFLE", RifleSupp },
            { "WEAPON_ASSAULTSHOTGUN", RifleSupp },
            { "WEAPON_MARKSMANRIFLE", RifleSupp },
            { "WEAPON_COMBATSHOTGUN", RifleSupp },
            { "WEAPON_PUMPSHOTGUN", PumpSupp }
        };

        public static bool TryGetComponent(string weaponName, out uint component)
        {
            component = 0;
            if (string.IsNullOrEmpty(weaponName)) return false;
            string key = weaponName.Trim();
            if (Components.TryGetValue(key, out component)) return true;
            if (!key.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
            {
                return Components.TryGetValue("WEAPON_" + key, out component);
            }
            return false;
        }
    }
}
