using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieNightPolicyTests
    {
        [Theory]
        [InlineData(12f, false)]
        [InlineData(19.9f, false)]
        [InlineData(20f, true)]
        [InlineData(0f, true)]
        [InlineData(3.9f, true)]
        [InlineData(4f, false)]
        public void IsNight(float hour, bool expected)
        {
            Assert.Equal(expected, ZombieNightPolicy.IsNight(hour));
        }

        [Fact]
        public void RunnerMultiplier()
        {
            Assert.Equal(1.0, ZombieNightPolicy.RunnerMultiplier(12f, 3.0));
            Assert.Equal(3.0, ZombieNightPolicy.RunnerMultiplier(22f, 3.0));
            Assert.Equal(1.0, ZombieNightPolicy.RunnerMultiplier(22f, 0.5));
        }

        [Fact]
        public void NightFactor()
        {
            Assert.Equal(1.0, ZombieNightPolicy.NightFactor(12f, 2.0));
            Assert.Equal(2.0, ZombieNightPolicy.NightFactor(22f, 2.0));
            Assert.Equal(1.0, ZombieNightPolicy.NightFactor(22f, 0.5));
        }

        [Fact]
        public void EffectiveChance()
        {
            Assert.Equal(0.35, ZombieNightPolicy.EffectiveChance(0.35, 12f, 1.5), 6);
            Assert.Equal(0.525, ZombieNightPolicy.EffectiveChance(0.35, 22f, 1.5), 6);
            Assert.Equal(1.0, ZombieNightPolicy.EffectiveChance(0.9, 22f, 3.0), 6);
            Assert.Equal(0.0, ZombieNightPolicy.EffectiveChance(0.0, 22f, 3.0), 6);
        }
    }
}
