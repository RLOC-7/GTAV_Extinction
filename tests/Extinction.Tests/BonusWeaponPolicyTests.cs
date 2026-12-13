using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class BonusWeaponPolicyTests
    {
        [Fact]
        public void PoolIsNotEmpty()
        {
            Assert.NotEmpty(BonusWeaponPolicy.AllowedWeapons);
        }

        [Theory]
        [InlineData("WEAPON_PISTOL", true)]
        [InlineData("WEAPON_CARBINERIFLE", true)]
        [InlineData("WEAPON_SNIPERRIFLE", true)]
        [InlineData("weapon_pistol", true)]
        [InlineData("WEAPON_RPG", false)]
        [InlineData("WEAPON_MINIGUN", false)]
        [InlineData("WEAPON_GRENADE", false)]
        [InlineData("WEAPON_KNIFE", false)]
        [InlineData("WEAPON_UNARMED", false)]
        [InlineData("", false)]
        [InlineData(null, false)]
        public void IsAllowedCuratesPool(string weaponId, bool expected)
        {
            Assert.Equal(expected, BonusWeaponPolicy.IsAllowed(weaponId));
        }
    }
}
