using Extinction.Survival;
using Extinction.Zones;
using Xunit;

namespace Extinction.Tests
{
    public class GpsPolicyTests
    {
        [Fact]
        public void FormatCoordsOnly()
        {
            Assert.Equal("X: 215 Y: -810 Z: 30", GpsPolicy.Format(215.4f, -810.4f, 30.2f, "Downtown", ZoneThreat.High, false, false, 0));
        }

        [Fact]
        public void FormatWithZoneAndThreat()
        {
            Assert.Equal("X: 215 Y: -810 Z: 30 | Downtown [High]", GpsPolicy.Format(215f, -810f, 30f, "Downtown", ZoneThreat.High, true, true, 0));
        }

        [Fact]
        public void FormatBlankZoneFallsBackToWilderness()
        {
            Assert.Equal("X: 0 Y: 0 Z: 0 | Wilderness", GpsPolicy.Format(0, 0, 0, "", ZoneThreat.Low, true, false, 0));
        }

        [Fact]
        public void GpsLayoutStaysAboveMinimap()
        {
            var p = GpsPolicy.GpsLayout(1f, 0, 0);
            Assert.True(p.X >= 0 && p.X < 400);
            Assert.True(p.Y > 400 && p.Y < 700);
        }
    }
}
