using System;
using System.Collections.Generic;
using System.Globalization;

namespace Extinction.Loot
{
    /// <summary>
    /// Pure rules for looting 24/7 convenience-store shelves: which prop
    /// models count as shelves, deterministic shelf identity, interaction
    /// range and the food/water roll. No GTA API; unit-testable.
    /// </summary>
    public static class ShelfLootPolicy
    {
        public const float DefaultScanRadius = 15f;
        public const float DefaultInteractRadius = 1.5f;
        public const double DefaultFoodChance = 0.7;
        public const int DefaultScanMs = 500;
        public const string DefaultFoodItem = "CannedFood";
        public const string DefaultWaterItem = "WaterBottle";
        public const string ShelfAnimAction = "Robbery";
        public const string PromptLabel = "E: saquear prateleira";

        public static readonly string[] DefaultModelNames =
        {
            "v_ret_247shelves01",
            "v_ret_247shelves02",
            "v_ret_247shelves03",
            "v_ret_247shelves04",
            "v_ret_247shelves05"
        };

        public static string DefaultModelsCsv => string.Join(",", DefaultModelNames);

        /// <summary>Parses a comma/semicolon model list, falling back to defaults.</summary>
        public static string[] ParseModels(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return (string[])DefaultModelNames.Clone();
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var name = part.Trim();
                if (name.Length == 0) continue;
                if (seen.Add(name)) list.Add(name);
            }
            if (list.Count == 0) return (string[])DefaultModelNames.Clone();
            return list.ToArray();
        }

        /// <summary>
        /// Stable per-session identity for a shelf prop: model plus rounded
        /// world position (survives prop handle recycling/streaming).
        /// </summary>
        public static string ShelfKey(uint modelHash, float x, float y, float z)
        {
            const MidpointRounding rounding = MidpointRounding.AwayFromZero;
            return modelHash.ToString(CultureInfo.InvariantCulture) + "@" +
                Math.Round(x, 1, rounding).ToString(CultureInfo.InvariantCulture) + "," +
                Math.Round(y, 1, rounding).ToString(CultureInfo.InvariantCulture) + "," +
                Math.Round(z, 1, rounding).ToString(CultureInfo.InvariantCulture);
        }

        /// <summary>Whether a prop at the given distance can be looted.</summary>
        public static bool IsInInteractRange(float distance, float interactRadius)
        {
            if (float.IsNaN(distance) || float.IsNaN(interactRadius)) return false;
            if (interactRadius <= 0f) return false;
            return distance >= 0f && distance <= interactRadius;
        }

        /// <summary>
        /// Loot roll: packaged food (CannedFood) under foodChance, otherwise
        /// clean water (WaterBottle). Invalid/empty ids fall back to defaults.
        /// </summary>
        public static string PickItem(double roll, double foodChance, string foodItem, string waterItem)
        {
            string food = string.IsNullOrWhiteSpace(foodItem) ? DefaultFoodItem : foodItem.Trim();
            string water = string.IsNullOrWhiteSpace(waterItem) ? DefaultWaterItem : waterItem.Trim();
            if (double.IsNaN(foodChance) || foodChance <= 0.0) return water;
            if (foodChance >= 1.0) return food;
            if (double.IsNaN(roll) || double.IsInfinity(roll) || roll < 0.0) roll = 0.0;
            return roll < foodChance ? food : water;
        }
    }
}
