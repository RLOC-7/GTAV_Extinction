using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieSpawnerPolicyTests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        private static ZombieSpawnerConfig Config()
        {
            return new ZombieSpawnerConfig
            {
                MaxGlobal = 40,
                MaxLocal = 8,
                MinSpawnDistance = 45f,
                MaxSpawnDistance = 120f,
                LocalCheckRadius = 40f
            };
        }

        [Fact]
        public void AcceptsValidCandidate()
        {
            var config = Config();
            var player = P(0, 0);

            Assert.True(ZombieSpawnerPolicy.CanSpawnAt(config, 5, 2, player, P(60, 0), hasLineOfSight: false));
        }

        [Fact]
        public void RejectsWhenGlobalCapReached()
        {
            var config = Config();

            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(config, 40, 0, P(0, 0), P(60, 0), hasLineOfSight: false));
        }

        [Fact]
        public void RejectsWhenLocalCapReached()
        {
            var config = Config();

            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 8, P(0, 0), P(60, 0), hasLineOfSight: false));
        }

        [Fact]
        public void RejectsTooCloseToPlayer()
        {
            var config = Config();

            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(44, 0), hasLineOfSight: false));
        }

        [Fact]
        public void RejectsTooFarFromPlayer()
        {
            var config = Config();

            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(121, 0), hasLineOfSight: false));
        }

        [Fact]
        public void RejectsCandidateInsideLineOfSight()
        {
            var config = Config();

            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(60, 0), hasLineOfSight: true));
        }

        [Fact]
        public void RejectsNullConfig()
        {
            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(null, 0, 0, P(0, 0), P(60, 0), hasLineOfSight: false));
        }

        [Fact]
        public void BoundaryDistanceIsAccepted()
        {
            var config = Config();

            Assert.True(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(45, 0), hasLineOfSight: false));
            Assert.True(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(120, 0), hasLineOfSight: false));
        }

        [Fact]
        public void VisibleCandidateAcceptedOnlyWhenAllowedInView()
        {
            var config = Config();

            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(60, 0), hasLineOfSight: true));
            Assert.True(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(60, 0), hasLineOfSight: true, allowInView: true));
        }

        [Fact]
        public void DistanceLimitsStillApplyWhenInViewAllowed()
        {
            var config = Config();

            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(44, 0), hasLineOfSight: true, allowInView: true));
            Assert.False(ZombieSpawnerPolicy.CanSpawnAt(config, 0, 0, P(0, 0), P(121, 0), hasLineOfSight: true, allowInView: true));
        }
    }
}