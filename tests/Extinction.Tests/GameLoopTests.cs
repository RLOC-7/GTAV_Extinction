using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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

        [Fact]
        public void ThrottlesRepeatedSystemErrors()
        {
            var lines = new List<string>();
            var logger = new Logger(null, lines.Add, logToFile: false);
            var now = 0L;
            var loop = new GameLoop(logger, null, () => now);
            loop.Start();
            var systems = new List<IGameSystem> { new ThrowingSystem() };

            loop.Tick(systems);
            now = 1000;
            loop.Tick(systems);
            now = 2000;
            loop.Tick(systems);
            Assert.Equal(1, lines.Count(l => l.Contains("Unhandled exception")));

            now = 61001;
            loop.Tick(systems);
            var errors = lines.Where(l => l.Contains("Unhandled exception")).ToList();
            Assert.Equal(2, errors.Count);
            Assert.Contains("+2 suppressed", errors[1]);
            loop.Stop();
        }

        [Fact]
        public void TwoTimedSystemsWithSameFrequencyBothTick()
        {
            var a = new TimedCountingSystem { Frequency = TickFrequency.Slow };
            var b = new TimedCountingSystem { Frequency = TickFrequency.Slow };
            var intervals = new Dictionary<TickFrequency, TimeSpan>
            {
                [TickFrequency.Slow] = TimeSpan.FromMilliseconds(50)
            };

            var now = 0L;
            var loop = new GameLoop(LogStub(), intervals, () => now);
            loop.Start();

            var systems = new List<IGameSystem> { a, b };

            now = 0;
            loop.Tick(systems);
            Assert.Equal(0, a.TickCount);
            Assert.Equal(0, b.TickCount);

            now = 51;
            loop.Tick(systems);
            Assert.Equal(1, a.TickCount);
            Assert.Equal(1, b.TickCount);

            now = 61;
            loop.Tick(systems);
            Assert.Equal(1, a.TickCount);
            Assert.Equal(1, b.TickCount);

            now = 101;
            loop.Tick(systems);
            Assert.Equal(2, a.TickCount);
            Assert.Equal(2, b.TickCount);

            loop.Stop();
        }

        [Fact]
        public void SystemsWithDifferentFrequenciesTickIndependently()
        {
            var slow = new TimedCountingSystem { Frequency = TickFrequency.Slow };
            var regular = new TimedCountingSystem { Frequency = TickFrequency.Regular };
            var intervals = new Dictionary<TickFrequency, TimeSpan>
            {
                [TickFrequency.Slow] = TimeSpan.FromMilliseconds(50),
                [TickFrequency.Regular] = TimeSpan.FromMilliseconds(100)
            };

            var now = 0L;
            var loop = new GameLoop(LogStub(), intervals, () => now);
            loop.Start();

            var systems = new List<IGameSystem> { slow, regular };

            now = 0;
            loop.Tick(systems);

            now = 51;
            loop.Tick(systems);
            Assert.Equal(1, slow.TickCount);
            Assert.Equal(0, regular.TickCount);

            now = 101;
            loop.Tick(systems);
            Assert.Equal(2, slow.TickCount);
            Assert.Equal(1, regular.TickCount);

            loop.Stop();
        }

        private static Logger LogStub()
        {
            return new Logger(null, null, logToFile: false);
        }

        [Fact]
        public void DefaultBudgetIsFiveMilliseconds()
        {
            var system = new CountingSystem();
            var loop = new GameLoop(LogStub());
            Assert.Equal(5.0, loop.GetBudget(system.GetType()));
        }

        [Fact]
        public void SetAndGetBudget()
        {
            var system = new CountingSystem();
            var loop = new GameLoop(LogStub());
            loop.SetBudget(system.GetType(), 12.5);
            Assert.Equal(12.5, loop.GetBudget(system.GetType()));
        }

        [Fact]
        public void SetBudgetRejectsNegative()
        {
            var loop = new GameLoop(LogStub());
            Assert.Throws<ArgumentOutOfRangeException>(() => loop.SetBudget(typeof(CountingSystem), -1));
        }

        [Fact]
        public void BudgetWarnsWhenExceeded()
        {
            var warns = new List<string>();
            var logger = new Logger(null, w => warns.Add(w), logToFile: false);
            var system = new CountingSystem();
            var loop = new GameLoop(logger);
            loop.Start();
            loop.SetBudget(system.GetType(), 0.0); // qualquer tick excede
            loop.Tick(new List<IGameSystem> { system });
            loop.Stop();
            Assert.Contains(warns, w => w.Contains("Performance budget exceeded"));
        }

        [Fact]
        public void BudgetThrottlesRepeatedWarnings()
        {
            var warns = new List<string>();
            var logger = new Logger(null, w => warns.Add(w), logToFile: false);
            var system = new CountingSystem();
            var now = 0L;
            var loop = new GameLoop(logger, null, () => now);
            loop.Start();
            loop.SetBudget(system.GetType(), 0.0);
            var systems = new List<IGameSystem> { system };

            now = 0;
            loop.Tick(systems);
            now = 1000;
            loop.Tick(systems);
            now = 2000;
            loop.Tick(systems);
            // Apenas o primeiro aviso dentro do intervalo de 60s
            Assert.Equal(1, warns.Count(w => w.Contains("Performance budget exceeded")));

            now = 61001;
            loop.Tick(systems);
            Assert.Equal(2, warns.Count(w => w.Contains("Performance budget exceeded")));
            loop.Stop();
        }

        [Fact]
        public void LogTelemetryWithoutSamplesDoesNotThrow()
        {
            var loop = new GameLoop(LogStub());
            loop.LogTelemetry(); // sem amostras, não deve lançar
        }

        [Fact]
        public void LogTelemetryWithSamplesLogsSystems()
        {
            var lines = new List<string>();
            var logger = new Logger(null, lines.Add, logToFile: false);
            var system = new CountingSystem();
            var loop = new GameLoop(logger);
            loop.Start();
            loop.Tick(new List<IGameSystem> { system });
            loop.LogTelemetry();
            loop.Stop();
            Assert.Contains(lines, l => l.Contains("System telemetry:"));
            Assert.Contains(lines, l => l.Contains("CountingSystem"));
        }
    }
}