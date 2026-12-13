using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class WeaponModPolicyTests
    {
        [Theory]
        [InlineData(-0.5, 0.0)]
        [InlineData(0.0, 0.0)]
        [InlineData(0.35, 0.35)]
        [InlineData(1.5, 1.0)]
        public void ClampChance(double input, double expected)
        {
            Assert.Equal(expected, WeaponModPolicy.ClampChance(input), 9);
        }

        [Theory]
        [InlineData(0.1, 0.35, true)]
        [InlineData(0.349, 0.35, true)]
        [InlineData(0.35, 0.35, false)]
        [InlineData(0.9, 0.35, false)]
        [InlineData(0.0, 0.0, false)]
        [InlineData(-0.1, 0.5, false)]
        [InlineData(1.2, 0.5, false)]
        public void ShouldAttachMod(double roll, double chance, bool expected)
        {
            Assert.Equal(expected, WeaponModPolicy.ShouldAttachMod(roll, chance));
        }

        [Theory]
        [InlineData(0.0, 1)]
        [InlineData(0.5, 4)]
        [InlineData(0.999, 7)]
        [InlineData(-1.0, 1)]
        [InlineData(2.0, 7)]
        public void PickTintIndexStaysVisible(double roll, int expected)
        {
            Assert.Equal(expected, WeaponModPolicy.PickTintIndex(roll));
        }
    }
}
