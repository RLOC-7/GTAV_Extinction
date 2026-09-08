using System.Collections.Generic;
using Extinction.Survival;
using Xunit;

namespace Extinction.Tests
{
    public class BleedPolicyTests
    {
        [Theory]
        [InlineData(0.1, 0.35, true)]
        [InlineData(0.5, 0.35, false)]
        [InlineData(0.9, 0.0, false)]
        [InlineData(0.9, 1.0, true)]
        public void GrantFollowsRate(double roll, double rate, bool expected)
        {
            Assert.Equal(expected, BleedPolicy.TryGrantBleed(roll, rate));
        }

        [Theory]
        [InlineData(0, 1.5, 0.0)]
        [InlineData(1, 1.5, 1.5)]
        [InlineData(2, 1.5, 3.0)]
        [InlineData(3, 2.0, 6.0)]
        public void DamageMultipliesByStacks(int stacks, double baseDmg, double expected)
        {
            Assert.Equal(expected, BleedPolicy.DamagePerSec(stacks, baseDmg), 3);
        }

        [Fact]
        public void StacksExpireIndependently()
        {
            var expiries = new List<long> { 1000, 2000, 3000 };
            Assert.Equal(1, BleedPolicy.ExpireStacks(expiries, 1000));
            Assert.Equal(2, expiries.Count);
            Assert.Equal(2, BleedPolicy.ExpireStacks(expiries, 5000));
            Assert.Empty(expiries);
        }

        [Fact]
        public void AddStackRespectsCap()
        {
            var expiries = new List<long>();
            Assert.True(BleedPolicy.AddStack(expiries, 0, 30000, 2));
            Assert.True(BleedPolicy.AddStack(expiries, 0, 30000, 2));
            Assert.False(BleedPolicy.AddStack(expiries, 0, 30000, 2));
            Assert.Equal(2, expiries.Count);
        }
    }
}
