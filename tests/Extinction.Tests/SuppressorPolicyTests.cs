using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class SuppressorPolicyTests
    {
        [Theory]
        [InlineData("Pistol", 0x65EA7EBB)]
        [InlineData("WEAPON_PISTOL", 0x65EA7EBB)]
        [InlineData("WEAPON_CARBINERIFLE", 0x837445AA)]
        [InlineData("WEAPON_ASSAULTRIFLE", 0xA73D4664)]
        [InlineData("WEAPON_PUMPSHOTGUN", 0xE608B35E)]
        [InlineData("weapon_smg", 0xC304849A)]
        public void KnownWeaponsResolve(string weapon, uint expected)
        {
            Assert.True(WeaponSuppressorPolicy.TryGetComponent(weapon, out var component));
            Assert.Equal(expected, component);
        }

        [Theory]
        [InlineData("WEAPON_KNIFE")]
        [InlineData("WEAPON_UNARMED")]
        [InlineData("")]
        [InlineData(null)]
        public void UnsupportedWeaponsFail(string weapon)
        {
            Assert.False(WeaponSuppressorPolicy.TryGetComponent(weapon, out _));
        }
    }
}
