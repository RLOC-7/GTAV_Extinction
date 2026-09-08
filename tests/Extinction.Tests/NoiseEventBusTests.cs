using Extinction.Core;
using Extinction.Noise;
using Xunit;

namespace Extinction.Tests
{
    public class NoiseEventBusTests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        private static NoiseEvent Ev(NoiseType type, WorldPosition position, float radius, long timestampMs)
        {
            return new NoiseEvent(type, position, radius, timestampMs);
        }

        private static NoiseEventBus Bus(long lifetimeMs = 4000, int capacity = 128)
        {
            return new NoiseEventBus(capacity, lifetimeMs);
        }

        [Fact]
        public void AddIncreasesCount()
        {
            var bus = Bus();
            bus.Add(Ev(NoiseType.Gunshot, P(0, 0), 20f, 100));

            Assert.Equal(1, bus.Count);
        }

        [Fact]
        public void ExpireDropsStaleEvents()
        {
            var bus = Bus(lifetimeMs: 100);
            bus.Add(Ev(NoiseType.Gunshot, P(0, 0), 20f, timestampMs: 0));

            bus.Expire(nowMs: 50);
            Assert.Equal(1, bus.Count);

            bus.Expire(nowMs: 101);
            Assert.Equal(0, bus.Count);
        }

        [Fact]
        public void CapacityDropsOldest()
        {
            var bus = Bus(lifetimeMs: 100000, capacity: 2);
            bus.Add(Ev(NoiseType.Footstep, P(0, 0), 10f, 1));
            bus.Add(Ev(NoiseType.Gunshot, P(0, 0), 10f, 2));
            bus.Add(Ev(NoiseType.Vehicle, P(0, 0), 10f, 3));

            Assert.Equal(2, bus.Count);
            Assert.True(bus.TryHearLoudest(P(0, 0), 100, 100f, out var heard, out _));
            Assert.Equal(NoiseType.Vehicle, heard.Type);
        }

        [Fact]
        public void HearsNoiseWithinRadius()
        {
            var bus = Bus();
            bus.Add(Ev(NoiseType.Gunshot, P(50, 0), 100f, 10));

            Assert.True(bus.TryHearLoudest(P(0, 0), 100, 100f, out _, out _));
        }

        [Fact]
        public void IgnoresNoiseOutsideRadius()
        {
            var bus = Bus();
            bus.Add(Ev(NoiseType.Gunshot, P(300, 0), 100f, 10));

            Assert.False(bus.TryHearLoudest(P(0, 0), 100, 100f, out _, out _));
        }

        [Fact]
        public void MaxHearingDistanceLimitsReception()
        {
            var bus = Bus();
            bus.Add(Ev(NoiseType.Gunshot, P(30, 0), 100f, 10));

            Assert.True(bus.TryHearLoudest(P(0, 0), 100, 50f, out _, out _));
            Assert.False(bus.TryHearLoudest(P(0, 0), 100, 20f, out _, out _));
        }

        [Fact]
        public void LoudestEventWins()
        {
            var bus = Bus();
            bus.Add(Ev(NoiseType.Footstep, P(10, 0), 20f, 10));
            bus.Add(Ev(NoiseType.Gunshot, P(80, 0), 400f, 10));

            Assert.True(bus.TryHearLoudest(P(0, 0), 100, 100f, out var heard, out _));
            Assert.Equal(NoiseType.Gunshot, heard.Type);
        }

        [Fact]
        public void FreshEventWinsTies()
        {
            var bus = Bus();
            bus.Add(Ev(NoiseType.Footstep, P(10, 0), 20f, 10));
            bus.Add(Ev(NoiseType.Vehicle, P(10, 0), 20f, 40));

            Assert.True(bus.TryHearLoudest(P(0, 0), 100, 100f, out var heard, out _));
            Assert.Equal(NoiseType.Vehicle, heard.Type);
        }

        [Fact]
        public void StaleEventIsNotHeardEvenWithinRadius()
        {
            var bus = Bus(lifetimeMs: 100);
            bus.Add(Ev(NoiseType.Gunshot, P(5, 0), 50f, 0));

            Assert.False(bus.TryHearLoudest(P(0, 0), 500, 100f, out _, out _));
        }

        [Fact]
        public void ClearEmptiesTheBus()
        {
            var bus = Bus();
            bus.Add(Ev(NoiseType.Gunshot, P(0, 0), 50f, 0));
            bus.Clear();

            Assert.Equal(0, bus.Count);
        }
    }
}