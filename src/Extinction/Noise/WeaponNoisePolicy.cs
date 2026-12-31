using System;

namespace Extinction.Noise
{
    public static class WeaponNoisePolicy
    {
        public static double GunshotRadius(string weaponName, double fallback)
        {
            if (string.IsNullOrEmpty(weaponName)) return fallback;
            string name = weaponName.Trim().ToUpperInvariant();
            if (!name.StartsWith("WEAPON_")) name = "WEAPON_" + name;
            if (name.Contains("SNIPER") || name.Contains("MARKSMAN")) return 150;
            if (name.Contains("RIFLE") || name.Contains("CARBINE") || name.Contains("BULLPUP")
                || name.Contains("ADVANCED") || name.Contains("SPECIALCARBINE")) return 120;
            if (name.Contains("SHOTGUN") || name.Contains("MUSKET")) return 100;
            if (name.Contains("SMG") || name.Contains("MACHINEPISTOL") || name.Contains("COMBATPDW")) return 80;
            if (name.Contains("PISTOL") || name.Contains("REVOLVER")) return 60;
            if (name.Contains("GRENADE") || name.Contains("RPG") || name.Contains("RAILGUN")
                || name.Contains("MINIGUN") || name.Contains("FIREWORK") || name.Contains("MOLOTOV")
                || name.Contains("STICKYBOMB") || name.Contains("PROXMINE") || name.Contains("PIPEBOMB")) return 200;
            if (name.Contains("KNIFE") || name.Contains("BAT") || name.Contains("CROWBAR")
                || name.Contains("BOTTLE") || name.Contains("DAGGER") || name.Contains("MACHETE")
                || name.Contains("UNARMED") || name.Contains("FLASHLIGHT") || name.Contains("NIGHTSTICK")) return 10;
            return fallback;
        }

        public static double SuppressedRadius(double configured)
        {
            return configured < 0 ? 0 : configured;
        }

        public static double MovementRadius(bool sprinting, bool running, bool walking)
        {
            if (sprinting) return 40;
            if (running) return 25;
            if (walking) return 10;
            return 0;
        }

        /// <summary>
        /// Whether a weapon class wears down faster per shot (rifles, shotguns,
        /// SMGs, heavies) vs. standard pistols/revolvers.
        /// </summary>
        public static bool IsHeavyWeapon(string weaponName)
        {
            if (string.IsNullOrEmpty(weaponName)) return false;
            string name = weaponName.Trim().ToUpperInvariant();
            if (!name.StartsWith("WEAPON_")) name = "WEAPON_" + name;
            // Pistols and revolvers wear slower.
            if (name.Contains("PISTOL") || name.Contains("REVOLVER")) return false;
            // Everything else that fires bullets wears faster.
            if (name.Contains("KNIFE") || name.Contains("BAT") || name.Contains("CROWBAR")
                || name.Contains("BOTTLE") || name.Contains("DAGGER") || name.Contains("MACHETE")
                || name.Contains("UNARMED") || name.Contains("FLASHLIGHT") || name.Contains("NIGHTSTICK"))
                return false;
            return true;
        }
    }
}
