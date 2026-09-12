using Extinction.Core;
using Extinction.Zones;
using Xunit;

namespace Extinction.Tests
{
    public class ZonePolicyTests
    {
        private static Zone Zone(string name, float x, float y, float z, float r, ZoneThreat t)
        {
            return new Zone(name, new WorldPosition(x, y, z), r, t, 1.0, 1.0, 0.02, 0.01);
        }

        [Fact]
        public void ResolvesSingleContainingZone()
        {
            var zones = new[] { Zone("A", 0, 0, 0, 100, ZoneThreat.Medium) };
            var cur = ZonePolicy.ResolveCurrentZone(new WorldPosition(10, 0, 0), zones);
            Assert.Equal("A", cur.Name);
        }

        [Fact]
        public void ReturnsNullWhenOutsideAllZones()
        {
            var zones = new[] { Zone("A", 0, 0, 0, 10, ZoneThreat.High) };
            Assert.Null(ZonePolicy.ResolveCurrentZone(new WorldPosition(100, 0, 0), zones));
        }

        [Fact]
        public void PicksHigherThreatWhenOverlapping()
        {
            var zones = new[]
            {
                Zone("Low", 0,0,0, 200, ZoneThreat.Low),
                Zone("High", 0,0,0, 200, ZoneThreat.High)
            };
            var cur = ZonePolicy.ResolveCurrentZone(new WorldPosition(10,0,0), zones);
            Assert.Equal("High", cur.Name);
        }

        [Fact]
        public void PicksCloserWhenSameThreat()
        {
            var zones = new[]
            {
                Zone("Far", 100,0,0, 500, ZoneThreat.Medium),
                Zone("Near", 10,0,0, 500, ZoneThreat.Medium)
            };
            var cur = ZonePolicy.ResolveCurrentZone(new WorldPosition(12,0,0), zones);
            Assert.Equal("Near", cur.Name);
        }

        [Fact]
        public void TryParseCenterValid()
        {
            Assert.True(ZonePolicy.TryParseCenter("100, -200, 30", out var pos));
            Assert.Equal(100f, pos.X);
            Assert.Equal(-200f, pos.Y);
            Assert.Equal(30f, pos.Z);
        }

        [Fact]
        public void TryParseCenterInvalid()
        {
            Assert.False(ZonePolicy.TryParseCenter("bad", out _));
            Assert.False(ZonePolicy.TryParseCenter("", out _));
        }

        [Fact]
        public void ZoneContains()
        {
            var z = Zone("A", 0,0,0, 10, ZoneThreat.Low);
            Assert.True(z.Contains(new WorldPosition(5,0,0)));
            Assert.False(z.Contains(new WorldPosition(20,0,0)));
        }

        [Fact]
        public void BlockedPosition()
        {
            var blocks = new[]
            {
                Zone("NoSpawn", 0, 0, 0, 100, ZoneThreat.Safe)
            };
            Assert.True(ZonePolicy.IsBlockedPosition(new WorldPosition(50, 0, 0), blocks));
            Assert.False(ZonePolicy.IsBlockedPosition(new WorldPosition(150, 0, 0), blocks));
            Assert.False(ZonePolicy.IsBlockedPosition(new WorldPosition(0, 0, 0), null));
        }

        [Fact]
        public void IsSafePositionOnlyInsideSafeZone()
        {
            var zones = new[]
            {
                Zone("Safe", 0,0,0, 100, ZoneThreat.Safe),
                Zone("Hot", 1000,0,0, 100, ZoneThreat.Extreme)
            };
            Assert.True(ZonePolicy.IsSafePosition(new WorldPosition(10,0,0), zones));
            Assert.False(ZonePolicy.IsSafePosition(new WorldPosition(1010,0,0), zones));
            Assert.False(ZonePolicy.IsSafePosition(new WorldPosition(500,0,0), zones));
            Assert.False(ZonePolicy.IsSafePosition(new WorldPosition(10,0,0), null));
        }
    }
}
