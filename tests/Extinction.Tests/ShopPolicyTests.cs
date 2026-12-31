using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class ShopPolicyTests
    {
        [Theory]
        [InlineData(10, 0.3, 3)]
        [InlineData(20, 0.3, 6)]
        [InlineData(1, 0.3, 1)]
        [InlineData(100, 0.3, 30)]
        [InlineData(10, 0.0, 0)]
        [InlineData(10, 1.0, 10)]
        [InlineData(0, 0.3, 0)]
        [InlineData(-5, 0.3, 0)]
        public void GetSellPriceReturnsFlooredFractionOfBuyPrice(int buyPrice, double sellRate, int expected)
        {
            Assert.Equal(expected, ShopPolicy.GetSellPrice(buyPrice, sellRate));
        }

        [Theory]
        [InlineData("Bandage", true)]
        [InlineData("Medkit", true)]
        [InlineData("AMMO:9MM", false)]
        [InlineData("WEAPON_PISTOL", false)]
        [InlineData("WEAPON_KNIFE", false)]
        [InlineData("BUILD_WALL", false)]
        [InlineData("CannedFood", true)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void CanSellFiltersWeaponsAmmoAndBuild(string itemId, bool expected)
        {
            Assert.Equal(expected, ShopPolicy.CanSell(itemId));
        }
    }
}
