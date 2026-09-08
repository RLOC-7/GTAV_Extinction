using Extinction.Zombies.Infection;
using Xunit;

namespace Extinction.Tests
{
    public class InfectionSeedPolicyTests
    {
        private static InfectionConfig Config()
        {
            return new InfectionConfig
            {
                Enabled = true,
                SeedEnabled = true,
                SeedIntervalMs = 10000,
                SeedBatchSize = 2
            };
        }

        [Fact]
        public void DoesNotSeedWhenInfectionDisabled()
        {
            var config = Config();
            config.Enabled = false;

            Assert.False(InfectionSeedPolicy.ShouldSeed(config, 0, 40, nowMs: 20000, lastSeedMs: 0));
        }

        [Fact]
        public void DoesNotSeedWhenSeedingDisabled()
        {
            var config = Config();
            config.SeedEnabled = false;

            Assert.False(InfectionSeedPolicy.ShouldSeed(config, 0, 40, nowMs: 20000, lastSeedMs: 0));
        }

        [Fact]
        public void DoesNotSeedAtOrAbovePopulationTarget()
        {
            Assert.False(InfectionSeedPolicy.ShouldSeed(Config(), 40, 40, nowMs: 20000, lastSeedMs: 0));
            Assert.False(InfectionSeedPolicy.ShouldSeed(Config(), 41, 40, nowMs: 20000, lastSeedMs: 0));
        }

        [Fact]
        public void DoesNotSeedInsideCadence()
        {
            Assert.False(InfectionSeedPolicy.ShouldSeed(Config(), 0, 40, nowMs: 9000, lastSeedMs: 0));
        }

        [Fact]
        public void SeedsAfterCadenceWithHeadroom()
        {
            Assert.True(InfectionSeedPolicy.ShouldSeed(Config(), 0, 40, nowMs: 10000, lastSeedMs: 0));
            Assert.True(InfectionSeedPolicy.ShouldSeed(Config(), 10, 40, nowMs: 20000, lastSeedMs: 5000));
        }

        [Fact]
        public void SeedsIgnoringIntervalBoundary()
        {
            Assert.True(InfectionSeedPolicy.ShouldSeed(Config(), 39, 40, nowMs: 10001, lastSeedMs: 1));
        }

        [Fact]
        public void NullConfigNeverSeeds()
        {
            Assert.False(InfectionSeedPolicy.ShouldSeed(null, 0, 40, nowMs: 20000, lastSeedMs: 0));
        }
    }
}