using Extinction.Zombies.Infection;
using Xunit;

namespace Extinction.Tests
{
    public class InfectionSeedPolicyTests
    {
        private static InfectionConfig Config() => new InfectionConfig
        {
            Enabled = true,
            SeedEnabled = true,
            SeedIntervalMs = 10000
        };

        [Fact]
        public void ShouldSeedFalseWhenDisabled()
        {
            var config = Config();
            config.Enabled = false;

            Assert.False(InfectionSeedPolicy.ShouldSeed(config, 5, 40, 1000, 0));
        }

        [Fact]
        public void ShouldSeedFalseWhenSeedEnabledFalse()
        {
            var config = Config();
            config.SeedEnabled = false;

            Assert.False(InfectionSeedPolicy.ShouldSeed(config, 5, 40, 1000, 0));
        }

        [Fact]
        public void ShouldSeedFalseWhenAtTargetPopulation()
        {
            var config = Config();

            Assert.False(InfectionSeedPolicy.ShouldSeed(config, 40, 40, 1000, 0));
        }

        [Fact]
        public void ShouldSeedFalseWhenIntervalNotElapsed()
        {
            var config = Config();

            Assert.False(InfectionSeedPolicy.ShouldSeed(config, 5, 40, 5000, 0));
        }

        [Fact]
        public void ShouldSeedTrueWhenIntervalElapsed()
        {
            var config = Config();

            Assert.True(InfectionSeedPolicy.ShouldSeed(config, 5, 40, 11000, 0));
        }

        [Fact]
        public void ShouldSeedUsesEffectiveIntervalWhenProvided()
        {
            var config = Config();

            // Default interval (10000) not elapsed yet.
            Assert.False(InfectionSeedPolicy.ShouldSeed(config, 5, 40, 5000, 0));

            // Effective interval of 4000 IS elapsed at 5000.
            Assert.True(InfectionSeedPolicy.ShouldSeed(config, 5, 40, 5000, 0, effectiveIntervalMs: 4000));
        }

        [Fact]
        public void ShouldSeedFalseWithEffectiveIntervalWhenNotElapsed()
        {
            var config = Config();

            Assert.False(InfectionSeedPolicy.ShouldSeed(config, 5, 40, 2000, 0, effectiveIntervalMs: 4000));
        }
    }
}
