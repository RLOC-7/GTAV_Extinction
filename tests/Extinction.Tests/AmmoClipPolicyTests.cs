using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class AmmoClipPolicyTests
    {
        [Theory]
        [InlineData(0, 30, 120, 30)]
        [InlineData(10, 30, 120, 20)]
        [InlineData(30, 30, 120, 0)]
        [InlineData(35, 30, 120, 0)]
        [InlineData(0, 30, 12, 12)]
        [InlineData(5, 12, 4, 4)]
        [InlineData(0, 12, 0, 0)]
        [InlineData(0, 0, 50, 0)]
        public void LoadMagazineAmountMovesOnlyUpToOneClip(int currentPed, int maxClip, int reserve, int expected)
        {
            Assert.Equal(expected, AmmoClipPolicy.LoadMagazineAmount(currentPed, maxClip, reserve));
        }

        [Theory]
        [InlineData("WEAPON_PISTOL", 12)]
        [InlineData("WEAPON_SMG", 30)]
        [InlineData("WEAPON_CARBINERIFLE", 30)]
        [InlineData("WEAPON_ASSAULTRIFLE", 30)]
        [InlineData("WEAPON_COMBATMG", 100)]
        [InlineData("WEAPON_PUMPSHOTGUN", 8)]
        [InlineData("WEAPON_SNIPERRIFLE", 10)]
        [InlineData("WEAPON_RPG", 1)]
        public void FallbackClipSizeReturnsReasonableCaliberDefaults(string weaponId, int expected)
        {
            Assert.Equal(expected, AmmoClipPolicy.FallbackClipSize(weaponId));
        }

        [Fact]
        public void ShouldReloadOnlyWhenBelowMaxAndReserveAvailable()
        {
            Assert.True(AmmoClipPolicy.ShouldReload(0, 12, 30));
            Assert.True(AmmoClipPolicy.ShouldReload(5, 12, 1));
            Assert.False(AmmoClipPolicy.ShouldReload(12, 12, 30));
            Assert.False(AmmoClipPolicy.ShouldReload(0, 12, 0));
        }
    }
}
