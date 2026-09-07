using System;
using System.Collections.Generic;
using System.IO;
using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class GameLoopTests
    {
        private sealed class CountingSystem : IGameSystem
        {
            public int TickCount { get; private set; }
            public void Initialize() { }
            public void Tick() => TickCount++;
            public void Shutdown() { }
        }

        private sealed class TimedCountingSystem : IGameSystem, IFrequencyTickable
        {
            public TickFrequency Frequency { get; set; } = TickFrequency.Slow;
            public int TickCount { get; private set; }
            public TickFrequency TickFrequency => Frequency;
            public void Initialize() { }
            public void Tick() => TickCount++;
            public void Shutdown() { }
        }

        [Fact]
        public void EveryFrameSystemsTickEveryFrame()
        {
            var system = new CountingSystem();
            var loop = new GameLoop(LogStub());
            loop.Start();
            loop.Tick(new List<IGameSystem> { system });
            loop.Tick(new List<IGameSystem> { system });
            loop.Stop();

            Assert.Equal(2, system.TickCount);
        }

        [Fact]
        public void TimedSystemsRespectInterval()
        {
            var system = new TimedCountingSystem { Frequency = TickFrequency.Slow };
            var intervals = new Dictionary<TickFrequency, TimeSpan>
            {
                [TickFrequency.Slow] = TimeSpan.FromMilliseconds(50)
            };

            var now = 0L;
            var loop = new GameLoop(LogStub(), intervals, () => now);
            loop.Start();

            var systems = new List<IGameSystem> { system };

            now = 0;
            loop.Tick(systems);   // buckets rebuilt; below interval
            Assert.Equal(0, system.TickCount);

            now = 49;
            loop.Tick(systems);   // still below the 50ms interval
            Assert.Equal(0, system.TickCount);

            now = 51;
            loop.Tick(systems);   // crossed the interval
            Assert.Equal(1, system.TickCount);

            now = 61;
            loop.Tick(systems);   // only 10ms after the last tick
            Assert.Equal(1, system.TickCount);

            now = 101;
            loop.Tick(systems);   // another 50ms elapsed
            Assert.Equal(2, system.TickCount);

            loop.Stop();
        }

        [Fact]
        public void DoesNotTickWhenStopped()
        {
            var system = new CountingSystem();
            var loop = new GameLoop(LogStub());
            loop.Tick(new List<IGameSystem> { system });

            Assert.Equal(0, system.TickCount);
        }

        private sealed class ThrowingSystem : IGameSystem
        {
            public void Initialize() { }
            public void Tick() => throw new InvalidOperationException("boom");
            public void Shutdown() { }
        }

        [Fact]
        public void SwallowsSystemExceptionsAndContinues()
        {
            var healthy = new CountingSystem();
            var bad = new ThrowingSystem();
            var loop = new GameLoop(LogStub());
            loop.Start();
            loop.Tick(new List<IGameSystem> { healthy, bad });
            loop.Stop();

            Assert.Equal(1, healthy.TickCount);
        }

        private static Logger LogStub()
        {
            return new Logger(null, null, logToFile: false);
        }
    }
}