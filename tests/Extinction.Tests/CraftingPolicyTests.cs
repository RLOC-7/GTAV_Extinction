using System.Collections.Generic;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class CraftingPolicyTests
    {
        private static Recipe BandageRecipe()
        {
            var recipe = new Recipe("Bandage", "BANDAGE", 1) { Basic = true };
            recipe.Ingredients["CLOTH"] = 2;
            recipe.Ingredients["SCRAP"] = 1;
            return recipe;
        }

        [Fact]
        public void IngredientStatusReportsHaveNeed()
        {
            var counts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "CLOTH", 50 },
                { "SCRAP", 0 }
            };

            var status = CraftingPolicy.IngredientStatus(counts, BandageRecipe());

            Assert.Equal(2, status.Count);
            Assert.Equal("CLOTH", status[0].Id);
            Assert.Equal(50, status[0].Have);
            Assert.Equal(2, status[0].Need);
            Assert.True(status[0].Ok);
            Assert.Equal("SCRAP", status[1].Id);
            Assert.Equal(0, status[1].Have);
            Assert.Equal(1, status[1].Need);
            Assert.False(status[1].Ok);
        }

        [Fact]
        public void IngredientStatusHandlesNulls()
        {
            var withoutCounts = CraftingPolicy.IngredientStatus(null, BandageRecipe());
            Assert.Equal(2, withoutCounts.Count);
            Assert.All(withoutCounts, p => Assert.Equal(0, p.Have));
            Assert.Empty(CraftingPolicy.IngredientStatus(new Dictionary<string, int>(), null));
        }

        [Theory]
        [InlineData(6, 0.0, 6)]
        [InlineData(6, 0.30, 4)]
        [InlineData(1, 0.30, 1)]
        [InlineData(4, 0.90, 2)]
        public void DiscountedCostFloorsAtOne(int qty, double discount, int expected)
        {
            var recipe = new Recipe("T", "BANDAGE", 1);
            recipe.Ingredients["CLOTH"] = qty;
            var cost = CraftingPolicy.DiscountedCost(recipe, discount);
            Assert.Equal(expected, cost["CLOTH"]);
        }

        [Fact]
        public void ApplyCraftHonorsDiscount()
        {
            var inv = new Inventory();
            inv.Add("CLOTH", 1);
            var recipe = BandageRecipe();
            Assert.False(CraftingPolicy.ApplyCraft(inv, recipe));
            var cheap = new Recipe("C", "BANDAGE", 1);
            cheap.Ingredients["CLOTH"] = 2;
            Assert.True(CraftingPolicy.ApplyCraft(inv, cheap, 0.5));
            Assert.Equal(1, inv.Get("BANDAGE"));
        }

        [Fact]
        public void ApplyCraftRefusesWhenResultOverflowsCap()
        {
            var inv = new Inventory { MaxPerItem = 5 };
            inv.Add("CLOTH", 5);
            inv.Add("SCRAP", 5);
            inv.Add("BANDAGE", 5);
            Assert.False(CraftingPolicy.ApplyCraft(inv, BandageRecipe(), 0.0));
            Assert.Equal(5, inv.Get("CLOTH"));
            Assert.Equal(5, inv.Get("SCRAP"));
            Assert.Equal(5, inv.Get("BANDAGE"));
        }

        [Fact]
        public void CanCraftMatchesIngredientStatus()
        {
            var rich = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "CLOTH", 50 },
                { "SCRAP", 6 }
            };
            var poor = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
            {
                { "CLOTH", 50 }
            };

            Assert.True(CraftingPolicy.CanCraft(rich, BandageRecipe()));
            Assert.False(CraftingPolicy.CanCraft(poor, BandageRecipe()));
        }

        private static Recipe ParkMeterRecipe()
        {
            var recipe = new Recipe("ParkMeter", "PARKMETER", 1);
            recipe.Ingredients["ELECTRONICS"] = 5;
            recipe.Ingredients["BATTERY"] = 1;
            recipe.Ingredients["METAL"] = 5;
            return recipe;
        }

        [Fact]
        public void ParkMeterCraftConsumesExactIngredients()
        {
            var inv = new Inventory();
            inv.Add("ELECTRONICS", 5);
            inv.Add("BATTERY", 1);
            inv.Add("METAL", 5);
            var recipe = ParkMeterRecipe();

            Assert.True(CraftingPolicy.CanCraft(
                new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase)
                {
                    { "ELECTRONICS", 5 }, { "BATTERY", 1 }, { "METAL", 5 }
                }, recipe));
            Assert.True(CraftingPolicy.ApplyCraft(inv, recipe, 0.0));
            Assert.Equal(1, inv.Get("PARKMETER"));
            Assert.Equal(0, inv.Get("ELECTRONICS"));
            Assert.Equal(0, inv.Get("BATTERY"));
            Assert.Equal(0, inv.Get("METAL"));
        }

        [Fact]
        public void ParkMeterCraftRefusesWhenShort()
        {
            var inv = new Inventory();
            inv.Add("ELECTRONICS", 4);
            inv.Add("BATTERY", 1);
            inv.Add("METAL", 5);

            Assert.False(CraftingPolicy.ApplyCraft(inv, ParkMeterRecipe(), 0.0));
            Assert.Equal(4, inv.Get("ELECTRONICS"));
            Assert.Equal(0, inv.Get("PARKMETER"));
        }
    }
}
