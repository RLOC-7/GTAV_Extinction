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
    }
}
