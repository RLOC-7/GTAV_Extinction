using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class RaidersPolicyTests
    {
        [Theory]
        [InlineData(0f, 0f, 30f, true)]
        [InlineData(30f, 0f, 30f, true)]
        [InlineData(21f, 21f, 30f, true)]
        [InlineData(31f, 0f, 30f, false)]
        [InlineData(100f, 100f, 30f, false)]
        [InlineData(0f, 0f, 0f, false)]
        [InlineData(0f, 0f, -5f, false)]
        public void HasArrivedUsesRadius(float dx, float dy, float radius, bool expected)
        {
            Assert.Equal(expected, RaidersPolicy.HasArrived(dx, dy, radius));
        }

        [Fact]
        public void CrateSpotValidFlat()
        {
            Assert.True(RaidersPolicy.CrateSpotValid(80f, new[] { 79f, 80f, 81f, 80.5f }, 3f));
        }

        [Fact]
        public void CrateSpotValidSteep()
        {
            Assert.False(RaidersPolicy.CrateSpotValid(80f, new[] { 79f, 80f, 95f, 80.5f }, 3f));
        }

        [Theory]
        [InlineData(0f, true)]
        [InlineData(-2f, true)]
        public void CrateSpotValidDisabled(float maxDz, bool expected)
        {
            Assert.Equal(expected, RaidersPolicy.CrateSpotValid(80f, new[] { 79f, 120f }, maxDz));
        }

        [Theory]
        [InlineData(-3, 1)]
        [InlineData(0, 1)]
        [InlineData(1, 1)]
        [InlineData(6, 6)]
        [InlineData(12, 12)]
        [InlineData(99, 12)]
        public void ClampSettleTries(int input, int expected)
        {
            Assert.Equal(expected, RaidersPolicy.ClampSettleTries(input));
        }
    }
}
