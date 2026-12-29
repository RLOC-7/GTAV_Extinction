using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class ShelfLootPolicyTests
    {
        [Fact]
        public void DefaultsMatch247ShelfPropsAndItems()
        {
            Assert.Equal(5, ShelfLootPolicy.DefaultModelNames.Length);
            Assert.Contains("v_ret_247shelves01", ShelfLootPolicy.DefaultModelNames);
            Assert.Contains("v_ret_247shelves05", ShelfLootPolicy.DefaultModelNames);
            Assert.Equal("CannedFood", ShelfLootPolicy.DefaultFoodItem);
            Assert.Equal("WaterBottle", ShelfLootPolicy.DefaultWaterItem);
            Assert.Equal("Robbery", ShelfLootPolicy.ShelfAnimAction);
        }

        [Fact]
        public void ParseModelsTrimsSplitsAndDeduplicates()
        {
            var parsed = ShelfLootPolicy.ParseModels(" v_ret_247shelves01 , v_ret_247shelves02; v_ret_247shelves01 ");
            Assert.Equal(new[] { "v_ret_247shelves01", "v_ret_247shelves02" }, parsed);
        }

        [Fact]
        public void ParseModelsFallsBackToDefaultsWhenBlank()
        {
            Assert.Equal(ShelfLootPolicy.DefaultModelNames, ShelfLootPolicy.ParseModels(null));
            Assert.Equal(ShelfLootPolicy.DefaultModelNames, ShelfLootPolicy.ParseModels("   "));
            Assert.Equal(ShelfLootPolicy.DefaultModelNames, ShelfLootPolicy.ParseModels(",,;"));
        }

        [Fact]
        public void ShelfKeyIsStableForRoundedPositionAndModel()
        {
            string a = ShelfLootPolicy.ShelfKey(0xABCD, 218.21f, -808.44f, 30.12f);
            string b = ShelfLootPolicy.ShelfKey(0xABCD, 218.24f, -808.41f, 30.09f);
            string otherModel = ShelfLootPolicy.ShelfKey(0x1234, 218.21f, -808.44f, 30.12f);
            string otherPos = ShelfLootPolicy.ShelfKey(0xABCD, 218.8f, -808.44f, 30.12f);

            Assert.Equal("43981@218.2,-808.4,30.1", a);
            Assert.Equal(a, b);
            Assert.NotEqual(a, otherModel);
            Assert.NotEqual(a, otherPos);
        }

        [Fact]
        public void InteractRangeMatchesReferenceDistance()
        {
            Assert.True(ShelfLootPolicy.IsInInteractRange(0f, 1.5f));
            Assert.True(ShelfLootPolicy.IsInInteractRange(1.5f, 1.5f));
            Assert.False(ShelfLootPolicy.IsInInteractRange(1.5001f, 1.5f));
            Assert.False(ShelfLootPolicy.IsInInteractRange(-0.1f, 1.5f));
            Assert.False(ShelfLootPolicy.IsInInteractRange(0f, 0f));
            Assert.False(ShelfLootPolicy.IsInInteractRange(float.NaN, 1.5f));
            Assert.False(ShelfLootPolicy.IsInInteractRange(0f, float.NaN));
        }

        [Fact]
        public void PickItemFoodBelowChanceWaterAbove()
        {
            Assert.Equal("CannedFood", ShelfLootPolicy.PickItem(0.0, 0.7, "CannedFood", "WaterBottle"));
            Assert.Equal("CannedFood", ShelfLootPolicy.PickItem(0.699, 0.7, "CannedFood", "WaterBottle"));
            Assert.Equal("WaterBottle", ShelfLootPolicy.PickItem(0.7, 0.7, "CannedFood", "WaterBottle"));
            Assert.Equal("WaterBottle", ShelfLootPolicy.PickItem(0.999, 0.7, "CannedFood", "WaterBottle"));
        }

        [Fact]
        public void PickItemHandlesChanceBounds()
        {
            Assert.Equal("WaterBottle", ShelfLootPolicy.PickItem(0.0, 0.0, "CannedFood", "WaterBottle"));
            Assert.Equal("CannedFood", ShelfLootPolicy.PickItem(0.999, 1.0, "CannedFood", "WaterBottle"));
            Assert.Equal("WaterBottle", ShelfLootPolicy.PickItem(0.0, double.NaN, "CannedFood", "WaterBottle"));
        }

        [Fact]
        public void PickItemUsesCustomIdsAndFallsBackOnBlank()
        {
            Assert.Equal("PackagedFood", ShelfLootPolicy.PickItem(0.1, 0.7, " PackagedFood ", "CleanWater"));
            Assert.Equal("CleanWater", ShelfLootPolicy.PickItem(0.9, 0.7, "PackagedFood", " CleanWater "));
            Assert.Equal(ShelfLootPolicy.DefaultFoodItem, ShelfLootPolicy.PickItem(0.1, 0.7, "", null));
            Assert.Equal(ShelfLootPolicy.DefaultWaterItem, ShelfLootPolicy.PickItem(0.9, 0.7, "   ", "   "));
        }
    }
}
