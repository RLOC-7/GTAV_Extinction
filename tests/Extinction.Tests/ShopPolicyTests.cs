using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class ShopPolicyTests
    {
        [Theory]
        [InlineData("Minimarket", "Store")]
        [InlineData("LIQUOR", "ShopLiquor")]
        [InlineData("Gunstore", "Military")]
        [InlineData("clothes", "ShopClothes")]
        [InlineData("Barber", "ShopBarber")]
        [InlineData("unknown-type", "Store")]
        [InlineData("", "Store")]
        [InlineData(null, "Store")]
        public void TableForMapsTypeWithFallback(string type, string expected)
        {
            Assert.Equal(expected, ShopPolicy.TableFor(type));
        }

        [Fact]
        public void ShouldShowBlipHasHysteresis()
        {
            Assert.True(ShopPolicy.ShouldShowBlip(99f * 99f, false));
            Assert.False(ShopPolicy.ShouldShowBlip(101f * 101f, false));
            Assert.True(ShopPolicy.ShouldShowBlip(129f * 129f, true));
            Assert.False(ShopPolicy.ShouldShowBlip(131f * 131f, true));
        }

        [Theory]
        [InlineData(0.0, 0.5, true)]
        [InlineData(0.49, 0.5, true)]
        [InlineData(0.5, 0.5, false)]
        [InlineData(0.99, 0.5, false)]
        [InlineData(0.0, 0.0, false)]
        [InlineData(0.99, 1.0, true)]
        [InlineData(-1.0, 0.5, false)]
        public void TryPickLockRespectsChance(double roll, double chance, bool expected)
        {
            Assert.Equal(expected, ShopPolicy.TryPickLock(roll, chance));
        }
    }
}
