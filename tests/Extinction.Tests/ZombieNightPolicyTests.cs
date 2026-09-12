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
    }
}
