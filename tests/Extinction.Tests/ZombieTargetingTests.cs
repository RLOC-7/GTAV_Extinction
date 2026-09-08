using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieTargetingTests
    {
        [Fact]
        public void PlayerIsAlwaysPreyWhileAlive()
        {
            Assert.True(ZombieTargeting.ShouldAcceptTarget(true, false, false, false));
            Assert.True(ZombieTargeting.ShouldAcceptTarget(true, false, true, false));
        }

        [Fact]
        public void DeadPlayerIsNeverTargeted()
        {
            Assert.False(ZombieTargeting.ShouldAcceptTarget(true, true, false, true));
        }

        [Fact]
        public void DeadCivilianIsKeptForFeeding()
        {
            Assert.True(ZombieTargeting.ShouldAcceptTarget(false, true, false, false));
            Assert.True(ZombieTargeting.ShouldAcceptTarget(false, true, true, false));
        }

        [Fact]
        public void MissionPedIsNeverHunted()
        {
            Assert.False(ZombieTargeting.ShouldAcceptTarget(false, false, true, true));
        }

        [Fact]
        public void LivingCivilianNeedsHate()
        {
            Assert.True(ZombieTargeting.ShouldAcceptTarget(false, false, false, true));
            Assert.False(ZombieTargeting.ShouldAcceptTarget(false, false, false, false));
        }
    }
}
