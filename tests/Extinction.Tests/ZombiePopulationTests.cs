using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombiePopulationTests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        [Fact]
        public void RegisterSpawnTracksGlobalCount()
        {
            var pop = new ZombiePopulation();
            Assert.Equal(0, pop.GlobalCount);

            pop.RegisterSpawn(P(0, 0));
            pop.RegisterSpawn(P(5, 5));

            Assert.Equal(2, pop.GlobalCount);
        }

        [Fact]
        public void CountWithinRadiusCountsNeighbours()
        {
            var pop = new ZombiePopulation();
            pop.RegisterSpawn(P(0, 0));
            pop.RegisterSpawn(P(10, 0));
            pop.RegisterSpawn(P(30, 0));

            Assert.Equal(2, pop.CountWithinRadius(P(5, 0), 15f));
            Assert.Equal(3, pop.CountWithinRadius(P(5, 0), 40f));
            Assert.Equal(0, pop.CountWithinRadius(P(100, 100), 10f));
        }

        [Fact]
        public void RegisterDespawnRemovesClosest()
        {
            var pop = new ZombiePopulation();
            pop.RegisterSpawn(P(0, 0));
            pop.RegisterSpawn(P(10, 0));
            pop.RegisterSpawn(P(30, 0));

            pop.RegisterDespawn(P(11, 0));

            Assert.Equal(2, pop.GlobalCount);
            Assert.Equal(0, pop.CountWithinRadius(P(11, 0), 5f));
            Assert.Equal(1, pop.CountWithinRadius(P(30, 0), 5f));
        }

        [Fact]
        public void RegisterDespawnOnEmptyIsNoOp()
        {
            var pop = new ZombiePopulation();

            pop.RegisterDespawn(P(0, 0));

            Assert.Equal(0, pop.GlobalCount);
        }

        [Fact]
        public void ClearResetsAll()
        {
            var pop = new ZombiePopulation();
            pop.RegisterSpawn(P(0, 0));
            pop.RegisterSpawn(P(5, 5));

            pop.Clear();

            Assert.Equal(0, pop.GlobalCount);
            Assert.Equal(0, pop.CountWithinRadius(P(0, 0), 100f));
        }

        [Fact]
        public void RefreshPositionsReplacesStaleSpots()
        {
            var pop = new ZombiePopulation();
            pop.RegisterSpawn(P(0, 0));
            pop.RegisterSpawn(P(10, 0));

            pop.RefreshPositions(new System.Collections.Generic.List<WorldPosition> { P(100, 0), P(110, 0) });

            Assert.Equal(2, pop.GlobalCount);
            Assert.Equal(0, pop.CountWithinRadius(P(5, 0), 15f));
            Assert.Equal(2, pop.CountWithinRadius(P(105, 0), 15f));
        }
    }
}