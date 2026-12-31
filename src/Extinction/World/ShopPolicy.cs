using System;

namespace Extinction.World
{
    /// <summary>
    /// Pure rules for the abandoned-shops system: shop type to loot table,
    /// map-blip hysteresis and lockpick rolls. No game API; unit-testable.
    /// </summary>
    public static class ShopPolicy
    {
        public const float BlipShowM = 100f;
        public const float BlipHideM = 130f;

        /// <summary>Loot table for a shop type, falling back to Store.</summary>
        public static string TableFor(string type)
        {
            if (string.IsNullOrWhiteSpace(type)) return "Store";
            switch (type.Trim().ToLowerInvariant())
            {
                case "minimarket": return "Store";
                case "liquor": return "ShopLiquor";
                case "gunstore": return "Military";
                case "clothes": return "ShopClothes";
                case "barber": return "ShopBarber";
                default: return "Store";
            }
        }

        /// <summary>
        /// Map-blip hysteresis: appears within 100m, disappears past 130m,
        /// stays as-is between (no flicker at the boundary).
        /// </summary>
        public static bool ShouldShowBlip(float distSq, bool shown)
        {
            if (shown) return distSq <= BlipHideM * BlipHideM;
            return distSq <= BlipShowM * BlipShowM;
        }

        /// <summary>Lockpick roll: opens when roll is under the chance.</summary>
        public static bool TryPickLock(double roll, double chance)
        {
            if (chance <= 0) return false;
            if (chance >= 1) return true;
            if (roll < 0 || roll >= 1) return false;
            return roll < chance;
        }

        /// <summary>
        /// Sell price for one unit of an item: floor(buyPrice * sellRate),
        /// with a minimum of 1 gold when buyPrice > 0 and sellRate > 0.
        /// </summary>
        public static int GetSellPrice(int buyPrice, double sellRate)
        {
            if (buyPrice <= 0) return 0;
            if (sellRate <= 0) return 0;
            var price = (int)Math.Floor(buyPrice * sellRate);
            return Math.Max(1, price);
        }

        /// <summary>
        /// Whether an item can be sold to the trader. Weapons, ammo and
        /// build pieces are not bought back; consumables and materials are.
        /// </summary>
        public static bool CanSell(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            var upper = itemId.ToUpperInvariant();
            if (upper.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)) return false;
            if (upper.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)) return false;
            if (upper.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }
    }
}
