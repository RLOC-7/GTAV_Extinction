using Extinction.Core;
using Extinction.Zones;
using Xunit;

namespace Extinction.Tests
{
    public class SafeZonePolicyTests
    {
        [Theory]
        [InlineData(100, 100f)]
        [InlineData(10, 20f)]
        [InlineData(500, 300f)]
        [InlineData(-5, 20f)]
        public void ClampTentRadius(double raw, float expected)
        {
            Assert.Equal(expected, SafeZonePolicy.ClampTentRadius(raw));
        }

        [Fact]
        public void InsideTentRadiusIsSafe()
        {
            var tent = new WorldPosition(0, 0, 0);
            Assert.True(SafeZonePolicy.IsInTentRadius(tent, true, new WorldPosition(50, 0, 0), 100f));
        }

        [Fact]
        public void BorderIsExclusive()
        {
            var tent = new WorldPosition(0, 0, 0);
            Assert.False(SafeZonePolicy.IsInTentRadius(tent, true, new WorldPosition(100, 0, 0), 100f));
            Assert.False(SafeZonePolicy.IsInTentRadius(tent, true, new WorldPosition(150, 0, 0), 100f));
        }

        [Fact]
        public void NoShelterIsNeverSafe()
        {
            var tent = new WorldPosition(0, 0, 0);
            Assert.False(SafeZonePolicy.IsInTentRadius(tent, false, new WorldPosition(0, 0, 0), 100f));
        }

        [Fact]
        public void ZeroRadiusIsNeverSafe()
        {
            var tent = new WorldPosition(0, 0, 0);
            Assert.False(SafeZonePolicy.IsInTentRadius(tent, true, new WorldPosition(0, 0, 0), 0f));
        }
    }
}
