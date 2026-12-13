using System.Collections.Generic;
using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class TickTimingTests
    {
        private sealed class CountingSystem : IGameSystem, IFrequencyTickable
        {
            public int TickCount { get; private set; }
            public TickFrequency TickFrequency => TickFrequency.EveryFrame;
            public void Initialize() { }
            public void Tick() => TickCount++;
            public void Shutdown() { }
        }

        private static GameLoop StartedLoop()
        {
            var loop = new GameLoop(new Logger(null, null, logToFile: false));
            loop.Start();
            return loop;
        }

        [Fact]
        public void TicksAreRecordedPerSystem()
        {
            var loop = StartedLoop();
            var a = new CountingSystem();
            var b = new CountingSystem();
            var systems = new List<IGameSystem> { a, b };
            loop.Tick(systems);
            loop.Tick(systems);
            loop.Tick(systems);

            var timings = loop.GetTimings();
            Assert.Equal(2, timings.Count);
            foreach (var timing in timings)
            {
                Assert.Equal(3, timing.Calls);
                Assert.True(timing.TotalMs >= 0.0);
                Assert.True(timing.MaxMs >= 0.0);
                Assert.True(timing.AvgMs >= 0.0);
            }
            loop.Stop();
        }

        [Fact]
        public void ResetTimingsClears()
        {
            var loop = StartedLoop();
            var systems = new List<IGameSystem> { new CountingSystem() };
            loop.Tick(systems);
            Assert.NotEmpty(loop.GetTimings());
            loop.ResetTimings();
            Assert.Empty(loop.GetTimings());
            loop.Stop();
        }

        [Fact]
        public void GetTimingsCapsCount()
        {
            var loop = StartedLoop();
            var systems = new List<IGameSystem> { new CountingSystem(), new CountingSystem(), new CountingSystem() };
            loop.Tick(systems);
            Assert.Single(loop.GetTimings(1));
            Assert.Equal(3, loop.GetTimings(10).Count);
            loop.Stop();
        }

        [Fact]
        public void TimingToStringMentionsNameAndCalls()
        {
            var timing = new SystemTiming("ZombieManager", 4, 2.0, 1.0);
            Assert.Equal(0.5, timing.AvgMs);
            Assert.Contains("ZombieManager", timing.ToString());
            Assert.Contains("4", timing.ToString());
        }
    }
}
