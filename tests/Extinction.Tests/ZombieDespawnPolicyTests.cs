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

            Assert.False(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000 + 9999, zombie, P(0, 0), isEngaged: false, isVisible: true));
            Assert.True(ZombieDespawnPolicy.ShouldDespawn(config, nowMs: 1000 + 10000, zombie, P(0, 0), isEngaged: false, isVisible: true));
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