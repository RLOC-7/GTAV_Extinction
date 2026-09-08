using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    public sealed class LootTable
    {
        public string Name { get; }

        public List<LootItem> Items { get; } = new List<LootItem>();

        public LootTable(string name)
        {
            Name = name;
        }

        public double TotalWeight
        {
            get
            {
                double total = 0;
                foreach (var item in Items)
                {
                    if (item.Weight > 0) total += item.Weight;
                }
                return total;
            }
        }

        public static int RollCount(Random rng, double luckMultiplier)
        {
            if (rng == null) return 1;
            if (luckMultiplier >= 1.0)
            {
                int extra = (int)(luckMultiplier - 1.0);
                double frac = (luckMultiplier - 1.0) - extra;
                return 1 + extra + (rng.NextDouble() < frac ? 1 : 0);
            }
            return rng.NextDouble() < luckMultiplier ? 1 : 0;
        }

        public LootItem Roll(Random rng)
        {
            if (rng == null || Items.Count == 0) return null;
            double total = TotalWeight;
            if (total <= 0) return null;
            double roll = rng.NextDouble() * total;
            double acc = 0;
            foreach (var item in Items)
            {
                if (item.Weight <= 0) continue;
                acc += item.Weight;
                if (roll < acc) return item;
            }
            return Items[Items.Count - 1];
        }
    }
}
