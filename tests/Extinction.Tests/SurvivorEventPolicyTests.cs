using System.Collections.Generic;
using Extinction.World;
using Extinction.World.Events;
using Xunit;

namespace Extinction.Tests
{
    public class SurvivorEventPolicyTests
    {
        [Fact]
        public void ShouldAttemptSpawnFalseWhenIntervalNotElapsed()
        {
            Assert.False(SurvivorEventPolicy.ShouldAttemptSpawn(30, 0.7f, 10000, 0));
        }

        [Fact]
        public void ShouldAttemptSpawnTrueWhenIntervalElapsed()
        {
            Assert.True(SurvivorEventPolicy.ShouldAttemptSpawn(30, 0.7f, 31000, 0));
        }

        [Fact]
        public void ShouldAttemptSpawnFalseWhenIntervalZero()
        {
            Assert.False(SurvivorEventPolicy.ShouldAttemptSpawn(0, 0.7f, 10000, 0));
        }

        [Fact]
        public void ShouldAttemptSpawnFalseWhenChanceZero()
        {
            Assert.False(SurvivorEventPolicy.ShouldAttemptSpawn(30, 0f, 31000, 0));
        }

        [Fact]
        public void RollSpawnFalseWhenChanceZero()
        {
            Assert.False(SurvivorEventPolicy.RollSpawn(0f, 0.1));
        }

        [Fact]
        public void RollSpawnTrueWhenChanceOne()
        {
            Assert.True(SurvivorEventPolicy.RollSpawn(1f, 0.9));
        }

        [Fact]
        public void RollSpawnFollowsChance()
        {
            Assert.True(SurvivorEventPolicy.RollSpawn(0.7f, 0.1));
            Assert.False(SurvivorEventPolicy.RollSpawn(0.7f, 0.9));
        }

        [Fact]
        public void IsTypeAllowedRespectsFlags()
        {
            Assert.True(SurvivorEventPolicy.IsTypeAllowed(SurvivorEventType.Friendly, true, false, false));
            Assert.False(SurvivorEventPolicy.IsTypeAllowed(SurvivorEventType.Friendly, false, false, false));
            Assert.True(SurvivorEventPolicy.IsTypeAllowed(SurvivorEventType.Hostile, false, true, false));
            Assert.True(SurvivorEventPolicy.IsTypeAllowed(SurvivorEventType.Merryweather, false, false, true));
        }

        [Fact]
        public void IsTypeActiveDetectsActiveType()
        {
            var active = new List<SurvivorEventType> { SurvivorEventType.Friendly };
            Assert.True(SurvivorEventPolicy.IsTypeActive(SurvivorEventType.Friendly, active));
            Assert.False(SurvivorEventPolicy.IsTypeActive(SurvivorEventType.Hostile, active));
            Assert.False(SurvivorEventPolicy.IsTypeActive(SurvivorEventType.Friendly, null));
        }

        [Fact]
        public void PickTypeReturnsNoneWhenNothingAllowed()
        {
            Assert.Equal(SurvivorEventType.None,
                SurvivorEventPolicy.PickType(0.5, false, false, false));
        }

        [Fact]
        public void PickTypeReturnsAllowedTypes()
        {
            var t = SurvivorEventPolicy.PickType(0.1, true, false, false);
            Assert.Equal(SurvivorEventType.Friendly, t);
        }
    }
}
