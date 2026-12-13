using System.Collections.Generic;
using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class SystemBootstrapperTests
    {
        private class FakeSystem : IGameSystem, IFrequencyTickable
        {
            private readonly List<string> _log;
            private readonly string _name;

            public FakeSystem(List<string> log, string name)
            {
                _log = log;
                _name = name;
            }

            public TickFrequency TickFrequency => TickFrequency.Regular;

            public void Initialize() => _log.Add("init:" + _name);
            public void Tick() { }
            public void Shutdown() => _log.Add("shutdown:" + _name);
        }

        private interface IFakeService { }

        private sealed class ServiceSystem : FakeSystem, IFakeService
        {
            public ServiceSystem(List<string> log, string name)
                : base(log, name)
            {
            }
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        [Fact]
        public void RunRegistersInDeclaredOrderAndInitializesInOrder()
        {
            var log = new List<string>();
            var context = CreateContext();
            var bootstrapper = new SystemBootstrapper(new[]
            {
                new SystemDescriptor("first", ctx => new FakeSystem(log, "first")),
                new SystemDescriptor("second", ctx => new FakeSystem(log, "second")),
            });

            var instances = bootstrapper.Run(context);

            Assert.Equal(new[] { "first", "second" }, bootstrapper.Names);
            Assert.Equal(2, instances.Count);
            context.Initialize();
            Assert.Equal(new[] { "init:first", "init:second" }, log.ToArray());
        }

        [Fact]
        public void RunExposesServicesUnderDeclaredTypes()
        {
            var log = new List<string>();
            var context = CreateContext();
            var bootstrapper = new SystemBootstrapper(new[]
            {
                new SystemDescriptor(
                    "svc",
                    ctx => new ServiceSystem(log, "svc"),
                    new[] { typeof(ServiceSystem), typeof(IFakeService) }),
            });

            bootstrapper.Run(context);

            Assert.NotNull(context.Services.Resolve<ServiceSystem>());
            Assert.NotNull(context.Services.Resolve<IFakeService>());
            Assert.Same(
                context.Services.Resolve<ServiceSystem>(),
                context.Services.Resolve<IFakeService>());
        }

        [Fact]
        public void RunExecutesWireInOrderWithEarlierServicesVisible()
        {
            var log = new List<string>();
            var context = CreateContext();
            var bootstrapper = new SystemBootstrapper(new[]
            {
                new SystemDescriptor(
                    "early",
                    ctx => new FakeSystem(log, "early"),
                    new[] { typeof(FakeSystem) }),
                new SystemDescriptor(
                    "late",
                    ctx => new FakeSystem(log, "late"),
                    wire: (ctx, system) =>
                    {
                        Assert.NotNull(ctx.Services.Resolve<FakeSystem>());
                        log.Add("wire:late");
                    }),
            });

            bootstrapper.Run(context);

            Assert.Equal(new[] { "wire:late" }, log.ToArray());
        }

        [Fact]
        public void RunPropagatesFactoryFailure()
        {
            var log = new List<string>();
            var context = CreateContext();
            var bootstrapper = new SystemBootstrapper(new[]
            {
                new SystemDescriptor("ok", ctx => new FakeSystem(log, "ok")),
                new SystemDescriptor("bad", ctx => throw new System.InvalidOperationException("boom")),
            });

            Assert.Throws<System.InvalidOperationException>(() => bootstrapper.Run(context));
        }

        [Fact]
        public void RunRejectsNullFactoryResult()
        {
            var context = CreateContext();
            var bootstrapper = new SystemBootstrapper(new[]
            {
                new SystemDescriptor("null", ctx => null),
            });

            Assert.Throws<System.InvalidOperationException>(() => bootstrapper.Run(context));
        }

        [Fact]
        public void ConstructorRejectsDuplicatesAndNulls()
        {
            var log = new List<string>();
            Assert.Throws<System.ArgumentNullException>(() => new SystemBootstrapper(null));
            Assert.Throws<System.ArgumentException>(() => new SystemBootstrapper(new SystemDescriptor[]
            {
                null,
            }));
            Assert.Throws<System.ArgumentException>(() => new SystemBootstrapper(new[]
            {
                new SystemDescriptor("dup", ctx => new FakeSystem(log, "a")),
                new SystemDescriptor("dup", ctx => new FakeSystem(log, "b")),
            }));
            Assert.Throws<System.ArgumentNullException>(() => new SystemBootstrapper(new SystemDescriptor[0]).Run(null));
        }
    }
}
