using Extinction.Core;
using Xunit;

namespace Extinction.Tests
{
    public class ServiceContainerTests
    {
        private interface ILoggerService { }
        private sealed class LoggerService : ILoggerService { }

        [Fact]
        public void RegistersAndResolves()
        {
            var container = new ServiceContainer();
            var service = new LoggerService();
            container.Register<ILoggerService>(service);

            Assert.Same(service, container.Resolve<ILoggerService>());
        }

        [Fact]
        public void ReturnsNullWhenNotRegistered()
        {
            var container = new ServiceContainer();
            Assert.Null(container.Resolve<ILoggerService>());
        }

        [Fact]
        public void OverwritesExistingRegistration()
        {
            var container = new ServiceContainer();
            var first = new LoggerService();
            var second = new LoggerService();
            container.Register<ILoggerService>(first);
            container.Register<ILoggerService>(second);

            Assert.Same(second, container.Resolve<ILoggerService>());
        }

        [Fact]
        public void UnregisterRemovesService()
        {
            var container = new ServiceContainer();
            container.Register<ILoggerService>(new LoggerService());
            Assert.True(container.Unregister<ILoggerService>());
            Assert.False(container.IsRegistered<ILoggerService>());
        }
    }
}