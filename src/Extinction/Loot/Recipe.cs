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
        public static List<IngredientStatus> IngredientStatus(IReadOnlyDictionary<string, int> counts, Recipe recipe)
        {
            var list = new List<IngredientStatus>();
            if (recipe == null) return list;
            foreach (var kv in recipe.Ingredients)
            {
                if (kv.Value <= 0) continue;
                int have = 0;
                if (counts != null) counts.TryGetValue(kv.Key, out have);
                list.Add(new IngredientStatus { Id = kv.Key, Have = have, Need = kv.Value });
            }
            return list;
        }

        public static bool CanCraft(IReadOnlyDictionary<string, int> counts, Recipe recipe)
        {
            if (counts == null || recipe == null || recipe.Ingredients.Count == 0) return false;
            foreach (var kv in recipe.Ingredients)
            {
                if (kv.Value <= 0) continue;
                if (!counts.TryGetValue(kv.Key, out var have) || have < kv.Value) return false;
            }
            return true;
        }

        public static bool ApplyCraft(Inventory inventory, Recipe recipe)
        {
            if (inventory == null || !CanCraft(inventory.Counts, recipe)) return false;
            foreach (var kv in recipe.Ingredients)
            {
                if (kv.Value <= 0) continue;
                if (!inventory.Consume(kv.Key, kv.Value)) return false;
            }
            inventory.Add(recipe.Result, recipe.Count);
            return true;
        }
    }
}
