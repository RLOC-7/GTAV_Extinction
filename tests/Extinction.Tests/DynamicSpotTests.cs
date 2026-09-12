using Extinction.Core;
using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class DynamicSpotTests
    {
        [Fact]
        public void OneShotSpotStoresBonusRolls()
        {
            var loot = new LootManager(null);
            loot.AddDynamicSpot("d1", new WorldPosition(10, 0, 0), 4f, "Military", 600000, 4, oneShot: true);
            var spot = loot.FindSpot("d1");
            Assert.NotNull(spot);
            Assert.Equal(4, spot.BonusRolls);
            Assert.True(spot.OneShot);
            loot.RemoveSpot("d1");
            Assert.Null(loot.FindSpot("d1"));
        }

        [Fact]
        public void BonusWeaponsStored()
        {
            var loot = new LootManager(null);
            loot.AddDynamicSpot("w1", new WorldPosition(0, 0, 0), 4f, "Military", 600000, 4, oneShot: true, bonusWeapons: 3);
            var spot = loot.FindSpot("w1");
            Assert.NotNull(spot);
            Assert.Equal(3, spot.BonusWeapons);
            Assert.True(spot.OneShot);
        }

        [Fact]
        public void RegularSpotDefaults()
        {
            var loot = new LootManager(null);
            loot.AddDynamicSpot("s1", new WorldPosition(0, 0, 0), 4f, "Store", 600000);
            var spot = loot.FindSpot("s1");
            Assert.NotNull(spot);
            Assert.Equal(0, spot.BonusRolls);
            Assert.False(spot.OneShot);
        }

        [Fact]
        public void ForceCooldownRespectsRadiusAndCooldown()
        {
            var loot = new LootManager(null);
            loot.AddDynamicSpot("near", new WorldPosition(0, 0, 0), 4f, "Store", 60000);
            loot.AddDynamicSpot("far", new WorldPosition(1000, 0, 0), 4f, "Store", 60000);
            Assert.False(loot.ForceCooldownNearest(new WorldPosition(500, 0, 0), 1000, 20f));
            Assert.True(loot.ForceCooldownNearest(new WorldPosition(5, 0, 0), 1000, 20f));
            Assert.False(loot.ForceCooldownNearest(new WorldPosition(5, 0, 0), 2000, 20f));
        }
    }
}
