using Extinction.Survivors;
using Xunit;

namespace Extinction.Tests
{
    public class FollowerVehiclePolicyTests
    {
        [Theory]
        [InlineData(true, 0f, 10f, true)]
        [InlineData(true, 5f, 15f, true)]
        [InlineData(true, 6f, 10f, false)]
        [InlineData(true, 0f, 16f, false)]
        [InlineData(false, 0f, 5f, false)]
        public void ShouldBoard(bool inVehicle, float speed, float dist, bool expected)
        {
            Assert.Equal(expected, FollowerVehiclePolicy.ShouldBoard(inVehicle, speed, dist, 15f, 5f));
        }

        [Fact]
        public void ShouldExitWhenPlayerOnFoot()
        {
            Assert.True(FollowerVehiclePolicy.ShouldExit(false));
            Assert.False(FollowerVehiclePolicy.ShouldExit(true));
        }
    }
}
