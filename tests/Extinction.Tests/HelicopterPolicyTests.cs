using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class HelicopterPolicyTests
    {
        [Theory]
        [InlineData(true, false, true, 1000f, false)]
        [InlineData(true, true, true, 1000f, true)]
        [InlineData(true, false, false, 1000f, true)]
        [InlineData(true, false, true, 0f, true)]
        [InlineData(true, false, true, -10f, true)]
        [InlineData(false, false, false, 0f, false)]
        public void IsCrashed(bool exists, bool dead, bool driveable, float health, bool expected)
        {
            Assert.Equal(expected, HelicopterPolicy.IsCrashed(exists, dead, driveable, health));
        }

        [Fact]
        public void WreckExpiresAfterLife()
        {
            Assert.False(HelicopterPolicy.WreckExpired(100000, 50000, 600000));
            Assert.True(HelicopterPolicy.WreckExpired(650000, 50000, 600000));
            Assert.False(HelicopterPolicy.WreckExpired(999999, 0, 600000));
        }

        [Theory]
        [InlineData(-2, 0)]
        [InlineData(0, 0)]
        [InlineData(3, 3)]
        [InlineData(6, 6)]
        [InlineData(9, 6)]
        public void ClampGuards(int input, int expected)
        {
            Assert.Equal(expected, HelicopterPolicy.ClampGuards(input));
        }
    }
}
