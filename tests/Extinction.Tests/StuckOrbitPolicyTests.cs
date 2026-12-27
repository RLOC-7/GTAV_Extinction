using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class StuckOrbitPolicyTests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        [Fact]
        public void MarksStuckWhenStillPastTimeout()
        {
            Assert.True(StuckOrbitPolicy.ShouldMarkStuck(P(0, 0), P(0.1f, 0), 0, 3000, 0.5f, 3000));
        }

        [Fact]
        public void NotStuckBeforeTimeout()
        {
            Assert.False(StuckOrbitPolicy.ShouldMarkStuck(P(0, 0), P(0.1f, 0), 0, 2999, 0.5f, 3000));
        }

        [Fact]
        public void NotStuckWhenMoving()
        {
            Assert.False(StuckOrbitPolicy.ShouldMarkStuck(P(0, 0), P(5, 0), 0, 5000, 0.5f, 3000));
        }

        [Fact]
        public void OrbitPointFlipsSides()
        {
            var anchor = P(0, 0);
            var target = P(10, 0);
            var left = StuckOrbitPolicy.OrbitPoint(anchor, target, 1, 2.5f);
            var right = StuckOrbitPolicy.OrbitPoint(anchor, target, -1, 2.5f);
            Assert.Equal(2.5f, left.Y, 3);
            Assert.Equal(-2.5f, right.Y, 3);
            Assert.Equal(0f, left.X, 3);
        }

        [Fact]
        public void HeightGiveUpOnlyAfterTimeout()
        {
            Assert.False(StuckOrbitPolicy.ShouldGiveUpHeight(5f, 1000, 6999, 4f, 6000));
            Assert.True(StuckOrbitPolicy.ShouldGiveUpHeight(5f, 1000, 7000, 4f, 6000));
            Assert.False(StuckOrbitPolicy.ShouldGiveUpHeight(2f, 1000, 99999, 4f, 6000));
        }

        [Fact]
        public void HeightGiveUpSupportsNegativeClockValues()
        {
            Assert.True(StuckOrbitPolicy.ShouldGiveUpHeight(
                5f, -1000, -500, 4f, 500, hasStuckTimer: true));
            Assert.False(StuckOrbitPolicy.ShouldGiveUpHeight(
                5f, -1000, -500, 4f, 500, hasStuckTimer: false));
        }

        [Fact]
        public void ChasingGivesUpUnreachableHeight()
        {
            var config = new ZombieAIConfig { HeightGiveUpZ = 4f, HeightGiveUpMs = 6000 };
            var ai = new ZombieAI(config);
            var zombie = new ZombieStatus(1, ZombieType.Walker, P(0, 0, 0), 0)
            {
                MaxHealth = 100,
                Health = 100,
                State = ZombieState.Chasing
            };
            var roof = new ZombiePerception
            {
                HasTarget = true,
                TargetPosition = P(3, 0, 10),
                TargetDistance = 10f,
                CanSeeTarget = true
            };
            ai.Update(zombie, roof, nowMs: 1000);
            Assert.Equal(ZombieState.Chasing, zombie.State);
            ai.Update(zombie, roof, nowMs: 7000);
            Assert.Equal(ZombieState.Searching, zombie.State);
        }

        [Fact]
        public void ChasingOrbitTimeoutGoesSearching()
        {
            var config = new ZombieAIConfig { OrbitTimeoutMs = 20000 };
            var ai = new ZombieAI(config);
            var zombie = new ZombieStatus(1, ZombieType.Walker, P(0, 0, 0), 0)
            {
                MaxHealth = 100,
                Health = 100,
                State = ZombieState.Chasing,
                IsOrbiting = true,
                OrbitStartedMs = 1000
            };
            var near = new ZombiePerception
            {
                HasTarget = true,
                TargetPosition = P(5, 0, 0),
                TargetDistance = 5f,
                CanSeeTarget = true
            };
            ai.Update(zombie, near, nowMs: 20999);
            Assert.Equal(ZombieState.Chasing, zombie.State);
            ai.Update(zombie, near, nowMs: 21000);
            Assert.Equal(ZombieState.Searching, zombie.State);
            Assert.False(zombie.IsOrbiting);
        }
    }
}
