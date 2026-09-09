using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class EventPolicyTests
    {
        [Theory]
        [InlineData(10000, 0, 60000, 0.001, 0.004, true)]
        [InlineData(10000, 9000, 60000, 0.001, 0.004, false)]
        [InlineData(100000, 0, 60000, 0.001, 0.004, true)]
        [InlineData(100000, 0, 60000, 0.5, 0.004, false)]
        [InlineData(100000, 0, 60000, 0.001, 0.0, false)]
        public void TriggerRespectsCooldownAndChance(long now, long last, long cooldown, double roll, double chance, bool expected)
        {
            Assert.Equal(expected, EventPolicy.ShouldTrigger(now, last, cooldown, roll, chance));
        }

        [Theory]
        [InlineData(0.05, "AirdropMedical")]
        [InlineData(0.20, "AirdropBase")]
        [InlineData(0.70, "Military")]
        public void SupplyTierRolls(double roll, string expected)
        {
            Assert.Equal(expected, EventManager.RollSupplyTier(roll));
        }

        [Fact]
        public void ExpiryChecksDeadline()
        {
            Assert.False(EventPolicy.IsExpired(999, 1000));
            Assert.True(EventPolicy.IsExpired(1000, 1000));
            Assert.False(EventPolicy.IsExpired(99999, 0));
        }
    }
}
