using System.Collections.Generic;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class CraftingPolicyTests
    {
        private static Recipe Bandage()
        {
            var recipe = new Recipe("Bandage", "Bandage", 1);
            recipe.Ingredients["Cloth"] = 2;
            return recipe;
        }

        [Fact]
        public void CanCraftChecksAllIngredients()
        {
            var counts = new Dictionary<string, int> { { "Cloth", 2 } };
            Assert.True(CraftingPolicy.CanCraft(counts, Bandage()));
            counts["Cloth"] = 1;
            Assert.False(CraftingPolicy.CanCraft(counts, Bandage()));
        }

        [Fact]
        public void ApplyCraftConsumesAndGrants()
        {
            var inv = new Inventory();
            inv.Add("Cloth", 3);
            Assert.True(CraftingPolicy.ApplyCraft(inv, Bandage()));
            Assert.Equal(1, inv.Get("Cloth"));
            Assert.Equal(1, inv.Get("Bandage"));
            Assert.False(CraftingPolicy.ApplyCraft(inv, Bandage()));
        }
    }
}
