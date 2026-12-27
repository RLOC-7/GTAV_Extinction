using System;

namespace Extinction.Core
{
    /// <summary>
    /// Pure magazine/reserve ammo rules so equipping or reloading a firearm
    /// only moves one magazine at a time from the backpack reserve (AMMO:*)
    /// into the weapon. Reserve ammo stays visible in the inventory.
    /// No GTA runtime calls; fully unit-testable.
    /// </summary>
    public static class AmmoClipPolicy
    {
        public const int DefaultClipSize = 12;

        /// <summary>
        /// Computes how many bullets should be moved from the backpack reserve
        /// into the weapon so it holds at most one full magazine.
        /// </summary>
        public static int LoadMagazineAmount(int currentPedAmmo, int maxClipSize, int availableReserve)
        {
            if (maxClipSize <= 0 || availableReserve <= 0) return 0;
            int current = Math.Max(0, currentPedAmmo);
            int needed = maxClipSize - current;
            if (needed <= 0) return 0;
            return Math.Min(needed, availableReserve);
        }

        /// <summary>
        /// Returns a sensible fallback magazine capacity when the game native
        /// returns 0 for a firearm.
        /// </summary>
        public static int FallbackClipSize(string weaponId)
        {
            if (string.IsNullOrWhiteSpace(weaponId)) return DefaultClipSize;
            string caliber = AmmoCaliberPolicy.GetCaliberKey(weaponId);
            switch (caliber.ToUpperInvariant())
            {
                case "9MM": return weaponId.IndexOf("SMG", StringComparison.OrdinalIgnoreCase) >= 0 ? 30 : 12;
                case "45ACP": return weaponId.IndexOf("GUSENBERG", StringComparison.OrdinalIgnoreCase) >= 0 ? 30 : 18;
                case "50CAL": return 7;
                case "556": return 30;
                case "762": return weaponId.IndexOf("MG", StringComparison.OrdinalIgnoreCase) >= 0 ? 100 : 30;
                case "12G": return 8;
                case "SNIPER": return 10;
                case "HEAVY": return 1;
                default: return DefaultClipSize;
            }
        }

        /// <summary>
        /// True when a held firearm should draw a fresh magazine from reserve.
        /// </summary>
        public static bool ShouldReload(int currentPedAmmo, int maxClipSize, int availableReserve)
        {
            return LoadMagazineAmount(currentPedAmmo, maxClipSize, availableReserve) > 0;
        }
    }
}
