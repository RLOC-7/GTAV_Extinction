using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieAITests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        private static ZombieStatus Zombie(WorldPosition position)
        {
            var status = new ZombieStatus(1, ZombieType.Walker, position, spawnTimeMs: 0)
            {
                MaxHealth = 100,
                Health = 100
            };
            return status;
        }

        private static ZombiePerception Target(WorldPosition position, float distance, bool canSee = false)
        {
            return new ZombiePerception
            {
                HasTarget = true,
                TargetPosition = position,
                TargetDistance = distance,
                CanSeeTarget = canSee
            };
        }

        [Fact]
        public void IdleChasesVisibleTarget()
        {
            var ai = new ZombieAI(new ZombieAIConfig());
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: true), nowMs: 100);

            Assert.Equal(ZombieState.Chasing, zombie.State);
            Assert.Equal(P(5, 0), zombie.LastKnownTargetPosition);
        }

        [Fact]
        public void IdleIgnoresTargetNotSeen()
        {
            var ai = new ZombieAI(new ZombieAIConfig());
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: false), nowMs: 100);

            Assert.Equal(ZombieState.Idle, zombie.State);
        }

        [Fact]
        public void IdleInvestigatesHeardNoise()
        {
            var ai = new ZombieAI(new ZombieAIConfig());
            var zombie = Zombie(P(0, 0));

            var perception = new ZombiePerception { HeardNoise = true, NoisePosition = P(10, 10) };
            ai.Update(zombie, perception, nowMs: 100);

            Assert.Equal(ZombieState.Investigating, zombie.State);
            Assert.Equal(P(10, 10), zombie.LastKnownTargetPosition);
        }

        [Fact]
        public void InvestigatingTimesOutBackToIdle()
        {
            var config = new ZombieAIConfig { InvestigateTimeoutMs = 6000 };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, new ZombiePerception { HeardNoise = true, NoisePosition = P(10, 10) }, nowMs: 100);
            Assert.Equal(ZombieState.Investigating, zombie.State);

            ai.Update(zombie, new ZombiePerception(), nowMs: 6100);

            Assert.Equal(ZombieState.Idle, zombie.State);
        }

        [Fact]
        public void ChasingEscalatesToAttackInRange()
        {
            var config = new ZombieAIConfig { AttackRange = 1.6f };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: true), nowMs: 100);
            Assert.Equal(ZombieState.Chasing, zombie.State);

            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 200);

            Assert.Equal(ZombieState.Attacking, zombie.State);
        }

        [Fact]
        public void AttackRequestedOnlyAfterCooldown()
        {
            var config = new ZombieAIConfig { AttackRange = 1.6f, AttackCooldownMs = 1400 };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: true), nowMs: 100);
            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 200);
            Assert.Equal(ZombieState.Attacking, zombie.State);
            Assert.False(zombie.AttackRequested, "attack is requested on the next update while already attacking");

            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 300);
            Assert.True(zombie.AttackRequested);

            ai.CompleteAttack(zombie, nowMs: 200);
            Assert.False(zombie.AttackRequested);

            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 1000);
            Assert.False(zombie.AttackRequested, "attack must wait for the cooldown");

            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 1700);
            Assert.True(zombie.AttackRequested);
        }

        [Fact]
        public void AttackCooldownSurvivesTickCountWrap()
        {
            var config = new ZombieAIConfig { AttackRange = 1.6f, AttackCooldownMs = 500 };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));
            zombie.State = ZombieState.Attacking;
            var perception = Target(P(1, 0), 1f, canSee: true);

            ai.CompleteAttack(zombie, nowMs: (long)int.MaxValue - 100);
            ai.Update(zombie, perception, nowMs: (long)int.MinValue + 398);
            Assert.False(zombie.AttackRequested);

            ai.Update(zombie, perception, nowMs: (long)int.MinValue + 399);
            Assert.True(zombie.AttackRequested);
        }

        [Fact]
        public void ChasingLosesTargetAndSearches()
        {
            var config = new ZombieAIConfig { LoseTargetDistance = 60f };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: true), nowMs: 100);
            ai.Update(zombie, Target(P(70, 0), 70f, canSee: false), nowMs: 200);

            Assert.Equal(ZombieState.Searching, zombie.State);
        }

        [Fact]
        public void SearchingFindsTargetAndChases()
        {
            var config = new ZombieAIConfig { LoseTargetDistance = 60f, SearchTimeoutMs = 10000 };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: true), nowMs: 100);
            ai.Update(zombie, Target(P(70, 0), 70f, canSee: false), nowMs: 200);
            Assert.Equal(ZombieState.Searching, zombie.State);

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: true), nowMs: 300);

            Assert.Equal(ZombieState.Chasing, zombie.State);
        }

        [Fact]
        public void SearchingTimesOutBackToIdle()
        {
            var config = new ZombieAIConfig { LoseTargetDistance = 60f, SearchTimeoutMs = 10000 };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: true), nowMs: 100);
            ai.Update(zombie, Target(P(70, 0), 70f, canSee: false), nowMs: 200);

            ai.Update(zombie, new ZombiePerception(), nowMs: 10200);

            Assert.Equal(ZombieState.Idle, zombie.State);
        }

        [Fact]
        public void ZeroHealthEntersDead()
        {
            var ai = new ZombieAI(new ZombieAIConfig());
            var zombie = Zombie(P(0, 0));
            zombie.Health = 0;

            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 500);

            Assert.Equal(ZombieState.Dead, zombie.State);
            Assert.Equal(500, zombie.DeathTimeMs);
            Assert.False(zombie.AttackRequested);
        }

        [Fact]
        public void DeadStateIsSticky()
        {
            var ai = new ZombieAI(new ZombieAIConfig());
            var zombie = Zombie(P(0, 0));
            zombie.Health = 0;

            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 500);

            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 600);

            Assert.Equal(ZombieState.Dead, zombie.State);
            Assert.Equal(500, zombie.DeathTimeMs);
        }

        [Fact]
        public void AttackingBacksOffWhenTargetLeavesRange()
        {
            var config = new ZombieAIConfig { AttackRange = 1.6f, LoseTargetDistance = 60f };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));

            ai.Update(zombie, Target(P(5, 0), 5f, canSee: true), nowMs: 100);
            ai.Update(zombie, Target(P(1, 0), 1f, canSee: true), nowMs: 200);
            Assert.Equal(ZombieState.Attacking, zombie.State);

            ai.Update(zombie, Target(P(4, 0), 4f, canSee: true), nowMs: 300);

            Assert.Equal(ZombieState.Chasing, zombie.State);
        }

        [Fact]
        public void ChasingGivesUpWithoutSightAfterLoseSightMs()
        {
            var config = new ZombieAIConfig { LoseSightMs = 5000 };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));
            zombie.State = ZombieState.Chasing;
            zombie.LastSeenTargetMs = 1000;

            ai.Update(zombie, Target(P(50, 0), 50f, canSee: false), nowMs: 5999);
            Assert.Equal(ZombieState.Chasing, zombie.State);

            ai.Update(zombie, Target(P(50, 0), 50f, canSee: false), nowMs: 6000);
            Assert.Equal(ZombieState.Searching, zombie.State);
        }

        [Fact]
        public void AttackingGivesUpWithoutSightAfterLoseSightMs()
        {
            var config = new ZombieAIConfig { AttackRange = 2.2f, LoseSightMs = 5000 };
            var ai = new ZombieAI(config);
            var zombie = Zombie(P(0, 0));
            zombie.State = ZombieState.Attacking;
            zombie.LastSeenTargetMs = 1000;

            ai.Update(zombie, Target(P(1, 0), 1f, canSee: false), nowMs: 6000);
            Assert.Equal(ZombieState.Searching, zombie.State);
        }

        [Fact]
        public void NullZombieIsIgnored()
        {
            var ai = new ZombieAI(new ZombieAIConfig());

            ai.Update(null, new ZombiePerception(), nowMs: 100);
        }
    }
}