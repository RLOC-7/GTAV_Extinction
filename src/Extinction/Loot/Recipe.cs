using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    public sealed class Recipe
    {
        public string Name { get; }

        public string Result { get; }

        public int Count { get; }

        public bool Basic { get; set; }

        public string Station { get; set; } = string.Empty;

        public Dictionary<string, int> Ingredients { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public Recipe(string name, string result, int count)
        {
            Name = name;
            Result = result;
            Count = Math.Max(1, count);
        }
    }

    public sealed class IngredientStatus
    {
        public string Id;
        public int Have;
        public int Need;
        public bool Ok => Have >= Need;
    }

    public static class CraftingPolicy
    {
        /// <summary>Per-ingredient have/need snapshot for the detail panel.</summary>
        public static List<IngredientStatus> IngredientStatus(IReadOnlyDictionary<string, int> counts, Recipe recipe, double discountRate = 0.0)
        {
            var list = new List<IngredientStatus>();
            if (recipe == null) return list;
            foreach (var kv in DiscountedCost(recipe, discountRate))
            {
                int have = 0;
                if (counts != null) counts.TryGetValue(kv.Key, out have);
                list.Add(new IngredientStatus { Id = kv.Key, Have = have, Need = kv.Value });
            }
            return list;
        }

        public static bool CanCraft(IReadOnlyDictionary<string, int> counts, Recipe recipe, double discountRate = 0.0)
        {
            if (counts == null || recipe == null) return false;
            var cost = DiscountedCost(recipe, discountRate);
            if (cost.Count == 0) return false;
            foreach (var kv in cost)
            {
                if (!counts.TryGetValue(kv.Key, out var have) || have < kv.Value) return false;
            }
            return true;
        }

        public static bool CanCraft(Inventory inventory, Recipe recipe, double discountRate = 0.0)
        {
            return inventory != null
                && CanCraft(inventory.Counts, recipe, discountRate)
                && CanFitResult(inventory, recipe);
        }

        public static bool CanFitResult(Inventory inventory, Recipe recipe)
        {
            if (inventory == null || recipe == null) return false;
            if (recipe.Result.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
                return true;
            if (recipe.Result.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
            {
                // Munição empilha até MaxPerItem; respeita o limite real do inventário.
                return (long)inventory.Get(recipe.Result) + recipe.Count <= inventory.MaxPerItem;
            }
            return (long)inventory.Get(recipe.Result) + recipe.Count <= inventory.MaxPerItem;
        }

        public static Dictionary<string, int> DiscountedCost(Recipe recipe, double discountRate)
        {
            var cost = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            if (recipe == null) return cost;
            if (discountRate < 0) discountRate = 0;
            if (discountRate > 0.5) discountRate = 0.5;
            foreach (var kv in recipe.Ingredients)
            {
                if (kv.Value <= 0) continue;
                cost[kv.Key] = Math.Max(1, (int)Math.Floor(kv.Value * (1.0 - discountRate)));
            }
            return cost;
        }

        public static bool ApplyCraft(Inventory inventory, Recipe recipe, double discountRate = 0.0)
        {
            if (inventory == null || recipe == null) return false;
            var cost = DiscountedCost(recipe, discountRate);
            if (cost.Count == 0) return false;
            foreach (var kv in cost)
            {
                if (inventory.Get(kv.Key) < kv.Value) return false;
            }
            if (inventory.Get(recipe.Result) + recipe.Count > inventory.MaxPerItem) return false;
            foreach (var kv in cost)
            {
                if (!inventory.Consume(kv.Key, kv.Value)) return false;
            }
            inventory.Add(recipe.Result, recipe.Count);
            return true;
        }
    }
}
