using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class WeaponDurabilityPolicyTests
    {
        [Theory]
        [InlineData(100.0, false, 99.95)]
        [InlineData(50.0, false, 49.95)]
        [InlineData(0.05, false, 0.0)]
        [InlineData(0.0, false, 0.0)]
        [InlineData(100.0, true, 99.9)]
        [InlineData(0.10, true, 0.0)]
        public void ComputeWearReducesDurabilityAndClampsAtZero(
            double current, bool isHeavy, double expected)
        {
            var result = WeaponDurabilityPolicy.ComputeWear("WEAPON_PISTOL", current, isHeavy);
            Assert.Equal(expected, result, 6);
        }

        [Theory]
        [InlineData(100.0, true)]
        [InlineData(50.0, true)]
        [InlineData(0.01, true)]
        [InlineData(0.0, false)]
        [InlineData(-1.0, false)]
        public void IsUsableReflectsBrokenThreshold(double durability, bool expected)
        {
            Assert.Equal(expected, WeaponDurabilityPolicy.IsUsable(durability));
        }

        [Theory]
        [InlineData(100.0, 10, 100, 100, 0, 100.0, 0, 0, true)]
        [InlineData(50.0, 2, 100, 100, 2, 100.0, 4, 2, true)]
        [InlineData(50.0, 10, 4, 100, 2, 100.0, 4, 2, true)]
        [InlineData(50.0, 10, 0, 100, 0, 50.0, 0, 0, false)]
        [InlineData(50.0, 10, 100, 0, 0, 50.0, 0, 0, false)]
        public void ComputeRepairScalesWithKitsAndMaterials(
            double current, int kits, int scrap, int metal,
            int expectedKits, double expectedDurability,
            int expectedScrap, int expectedMetal, bool success)
        {
            var result = WeaponDurabilityPolicy.ComputeRepair(
                current, kits, scrap, metal, kitsPerRepair: 1);
            Assert.Equal(success, result.Success);
            if (success)
            {
                Assert.Equal(expectedDurability, result.ResultingDurability, 6);
                Assert.Equal(expectedKits, result.KitsConsumed);
                Assert.Equal(expectedScrap, result.ScrapConsumed);
                Assert.Equal(expectedMetal, result.MetalConsumed);
            }
        }

        [Fact]
        public void DefaultDurabilityIs100()
        {
            Assert.Equal(100.0, WeaponDurabilityPolicy.DefaultDurability);
        }
    }
}
