using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class WeaponNamesTests
    {
        [Theory]
        [InlineData("WEAPON_PISTOL", "PISTOL")]
        [InlineData("weapon_carbinerifle", "carbinerifle")]
        [InlineData("Pistol", "Pistol")]
        [InlineData("", "")]
        public void NormalizeStripsPrefix(string input, string expected)
        {
            Assert.Equal(expected, WeaponNames.Normalize(input));
        }

        [Theory]
        [InlineData("WEAPON_PISTOL", "WEAPON_PISTOL")]
        [InlineData("Pistol", "WEAPON_PISTOL")]
        [InlineData("", "")]
        public void ToIdAddsPrefix(string input, string expected)
        {
            Assert.Equal(expected, WeaponNames.ToId(input));
        }
    }
}
