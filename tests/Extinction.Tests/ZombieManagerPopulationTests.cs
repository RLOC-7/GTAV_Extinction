using System.Collections.Generic;
using Extinction.Core;
using Extinction.Horde;
using Extinction.Zombies;
using Extinction.Zombies.Infection;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieManagerPopulationTests
    {
        private sealed class StubPopulationDirector : IPopulationDirector
        {
            public int DesiredPopulation { get; set; }
        }

        private static GameContext CreateContext()
        {
            var logger = new Logger(null, null, logToFile: false);
            var config = new Configuration();
            return new GameContext(logger, config);
        }

        private static ZombieManager CreateManager(GameContext context, IPopulationDirector director = null, InfectionManager infection = null)
        {
            if (director != null)
                context.Services.Register<IPopulationDirector>(director);
            if (infection != null)
                context.Services.Register<InfectionManager>(infection);
            var manager = new ZombieManager(context);
            manager.Initialize();
            return manager;
        }

        [Fact]
        public void DesiredPopulationReturnsZeroWhenNoDirector()
        {
            var context = CreateContext();
            var manager = CreateManager(context);
            Assert.Equal(0, manager.DesiredPopulation);
        }

        [Fact]
        public void DesiredPopulationReturnsDirectorValue()
        {
            var context = CreateContext();
            var director = new StubPopulationDirector { DesiredPopulation = 25 };
            var manager = CreateManager(context, director);
            Assert.Equal(25, manager.DesiredPopulation);
        }

        [Fact]
        public void DesiredPopulationIsClampedByMaxGlobal()
        {
            var context = CreateContext();
            var director = new StubPopulationDirector { DesiredPopulation = 200 }; // above MaxGlobal=40
            var manager = CreateManager(context, director);
            Assert.Equal(40, manager.DesiredPopulation);
        }

        [Fact]
        public void TargetPopulationRespectsDirectorWhenNoInfection()
        {
            var context = CreateContext();
            var director = new StubPopulationDirector { DesiredPopulation = 15 };
            var manager = CreateManager(context, director);
            Assert.Equal(15, manager.TargetPopulation);
        }

        [Fact]
        public void TargetPopulationRespectsDirectorDuringInfection()
        {
            var context = CreateContext();
            var director = new StubPopulationDirector { DesiredPopulation = 10 };
            var infection = new InfectionManager(context) { };
            var manager = CreateManager(context, director, infection);
            Assert.Equal(10, manager.DesiredPopulation);
            Assert.Equal(10, manager.TargetPopulation);
        }

        [Fact]
        public void ActivePopulationStartsAtZero()
        {
            var context = CreateContext();
            var manager = CreateManager(context);
            Assert.Equal(0, manager.ActivePopulation);
        }

        [Fact]
        public void PendingPopulationStartsAtZero()
        {
            var context = CreateContext();
            var manager = CreateManager(context);
            Assert.Equal(0, manager.PendingPopulation);
        }

        [Fact]
        public void MaxGlobalDefaultsTo40()
        {
            var context = CreateContext();
            var manager = CreateManager(context);
            Assert.Equal(40, manager.MaxGlobal);
        }
    }
}