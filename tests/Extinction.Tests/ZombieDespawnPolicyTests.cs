using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieDespawnPolicyTests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        private static ZombieDespawnConfig Config()
        {
            return new ZombieDespawnConfig
            {
                DeadDespawnDelayMs = 10000,
                CullDistance = 120f
            };
        }

        private static ZombieStatus AliveStatus(ZombieState state, WorldPosition position)
        {
            return new ZombieStatus(1, ZombieType.Walker, position, spawnTimeMs: 0)
            {
                MaxHealth = 100,
                Health = 100,
                State = state
            };
        }

        private static ZombieStatus DeadStatus(WorldPosition position, long deathTimeMs)
        {
            var status = AliveStatus(ZombieState.Dead, position);
            status.Health = 0;
            status.DeathTimeMs = deathTimeMs;
            return status;
        }

        [Fact]
        public void AliveFarAndIrrelevantIsCulled()
        {
            var config = Config();
            var zombie = AliveStatus(ZombieState.Idle, P(200, 0));

            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000, zombie, P(0, 0), isEngaged: false, isVisible: false));
        }

        [Fact]
        public void AliveCloseIsNotCulled()
        {
            var config = Config();
            var zombie = AliveStatus(ZombieState.Idle, P(50, 0));

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000, zombie, P(0, 0), isEngaged: false, isVisible: false));
        }

        [Fact]
        public void EngagedZombieSurvivesCullDistance()
        {
            var config = Config();
            var zombie = AliveStatus(ZombieState.Chasing, P(200, 0));

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000, zombie, P(0, 0), isEngaged: true, isVisible: false));
        }

        [Fact]
        public void VisibleZombieSurvivesCullDistance()
        {
            var config = Config();
            var zombie = AliveStatus(ZombieState.Idle, P(200, 0));

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000, zombie, P(0, 0), isEngaged: false, isVisible: true));
        }

        [Fact]
        public void DeadCorpseGetsGracePeriod()
        {
            var config = Config();
            var zombie = DeadStatus(P(5, 0), deathTimeMs: 1000);

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000 + 9999, zombie, P(0, 0), isEngaged: false, isVisible: false));
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000 + 10000, zombie, P(0, 0), isEngaged: false, isVisible: false));
        }

        [Fact]
        public void VisibleCorpseSurvivesPastDelay()
        {
            var config = Config();
            var zombie = DeadStatus(P(5, 0), deathTimeMs: 1000);

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000 + 60000, zombie, P(0, 0), isEngaged: false, isVisible: true));
        }

        [Fact]
        public void CorpseKeepsGraceBeforeCullDistance()
        {
            var config = Config();
            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, 2000, DeadStatus(P(150, 0), 1000), P(0, 0), false, false, false, 0, 0));
            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, 2000, DeadStatus(P(50, 0), 1000), P(0, 0), false, false, false, 0, 0));
        }

        [Fact]
        public void CorpseCleansUpAfterDelayUnlessProtected()
        {
            var config = Config();
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, 20000, DeadStatus(P(150, 0), 1000), P(0, 0), false, false, false, 0, 0));
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, 20000, DeadStatus(P(50, 0), 1000), P(0, 0), false, false, false, 0, 0));
            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, 20000, DeadStatus(P(50, 0), 1000), P(0, 0), false, true, false, 0, 0));
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, 20000, DeadStatus(P(150, 0), 1000), P(0, 0), false, true, false, 0, 0));
        }

        [Fact]
        public void RecentlyLootedCorpseWaitsWithHardCap()
        {
            var config = Config();
            var zombie = DeadStatus(P(5, 0), deathTimeMs: 0);

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, 20000, zombie, P(0, 0), false, false, false, 0, 15000));
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, 400000, zombie, P(0, 0), false, false, false, 0, 390000));
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, 20000, zombie, P(0, 0), false, false, false, 0, 0));
        }

        [Fact]
        public void RecentlySeenAliveSurvivesCull()
        {
            var config = Config();
            var zombie = AliveStatus(ZombieState.Idle, P(200, 0));

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, 20000, zombie, P(0, 0), false, false, false, 15000, 0));
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, 20000, zombie, P(0, 0), false, false, false, 5000, 0));
        }

        [Fact]
        public void ExemptZombieSurvivesCull()
        {
            var config = Config();
            var zombie = AliveStatus(ZombieState.Idle, P(500, 0));
            zombie.ExemptUntilMs = 60000;

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, 10000, zombie, P(0, 0), false, false, false, 0, 0));
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, 70000, zombie, P(0, 0), false, false, false, 0, 0));
        }

        [Fact]
        public void NullConfigOrZombieIsFalse()
        {
            Assert.False(ZombieDespawnPolicy.ShouldDespawn(null, 1000, AliveStatus(ZombieState.Idle, P(200, 0)), P(0, 0), false, false));
            Assert.False(ZombieDespawnPolicy.ShouldDespawn(Config(), 1000, null, P(0, 0), false, false));
        }

        [Fact]
        public void ImportantAliveZombieSurvivesCullDistance()
        {
            var config = Config();
            var zombie = AliveStatus(ZombieState.Idle, P(500, 0));

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000, zombie, P(0, 0), isEngaged: false, isVisible: false, isImportant: true));
        }

        [Fact]
        public void ImportantDeadZombieIsStillCleanedUp()
        {
            var config = Config();
            var zombie = DeadStatus(P(500, 0), deathTimeMs: 1000);

            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000 + 10000, zombie, P(0, 0), isEngaged: false, isVisible: false, isImportant: true));
        }

        [Fact]
        public void ConvertedCivilianIsCulledLikeAnyZombieWhenFar()
        {
            var config = Config();
            var converted = AliveStatus(ZombieState.Idle, P(200, 0));

            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000, converted, P(0, 0), isEngaged: false, isVisible: false));
            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000, converted, P(0, 0), isEngaged: true, isVisible: false));
        }
    }
}