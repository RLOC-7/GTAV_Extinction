using System.Collections.Generic;
using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class GameContextTests
    {
        private sealed class RecordingSystem : IGameSystem, IFrequencyTickable
        {
            public List<string> Calls { get; } = new List<string>();
            public bool ThrowsOnInitialize { get; set; }
            public bool ThrowsOnShutdown { get; set; }
            public TickFrequency TickFrequency => TickFrequency.Regular;

            public void Initialize()
            {
                Calls.Add("init");
                if (ThrowsOnInitialize)
                {
                    throw new System.InvalidOperationException("init failure");
                }
            }

            public void Tick() => Calls.Add("tick");
            public void Shutdown()
            {
                Calls.Add("shutdown");
                if (ThrowsOnShutdown)
                {
                    throw new System.InvalidOperationException("shutdown failure");
                }
            }
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        [Fact]
        public void InitializeOrdersSystemsThenTicksAndShutsDownReverse()
        {
            var context = CreateContext();
            var system = new RecordingSystem();
            system.ThrowsOnInitialize = false;

            context.RegisterSystem(system);
            context.Initialize();

            Assert.Equal(new[] { "init" }, system.Calls.ToArray());
            Assert.True(context.IsRunning);

            context.Tick();
            context.Shutdown();

            Assert.Equal("shutdown", system.Calls[system.Calls.Count - 1]);
        }

        [Fact]
        public void ShutdownIsIdempotent()
        {
            var context = CreateContext();
            context.Initialize();
            context.Shutdown();
            context.Shutdown();

            Assert.False(context.IsRunning);
        }

        [Fact]
        public void InitializeContinuesAfterSystemFailure()
        {
            var context = CreateContext();
            var bad = new RecordingSystem { ThrowsOnInitialize = true };
            var good = new RecordingSystem();

            context.RegisterSystem(bad);
            context.RegisterSystem(good);
            context.Initialize();

            Assert.Contains("init", good.Calls);
            Assert.False(context.IsRunning == false);
            Assert.True(context.IsRunning);
        }

        [Fact]
        public void TickDoesNothingWhenNotRunning()
        {
            var context = CreateContext();
            var system = new RecordingSystem();
            context.RegisterSystem(system);

            context.Tick();

            Assert.DoesNotContain("tick", system.Calls);
        }
    }
}