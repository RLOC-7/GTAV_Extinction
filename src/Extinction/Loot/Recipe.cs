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

        public Dictionary<string, int> Ingredients { get; } = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        public Recipe(string name, string result, int count)
        {
            Name = name;
            Result = result;
            Count = Math.Max(1, count);
        }
    }

    public static class CraftingPolicy
    {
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
