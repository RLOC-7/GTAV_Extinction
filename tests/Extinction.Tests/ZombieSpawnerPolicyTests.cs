using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieSpawnerPolicyTests
    {
        private static ZombieSpawnerConfig Config() => new ZombieSpawnerConfig
        {
            MaxGlobal = 40,
            MaxLocal = 8,
            MinSpawnDistance = 25f,
            MaxSpawnDistance = 90f,
            ProximityMinSpawnDistanceM = 12f,
            ProximityRadiusM = 60f,
            ProximityMinZombies = 4
        };

        [Fact]
        public void ProximityBoostRejectsWhenAtGlobalCap()
        {
            var cfg = Config();
            var playerPos = new WorldPosition(0, 0, 0);
            var candidate = new WorldPosition(30, 0, 0);

            Assert.False(ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                cfg, 40, 0, playerPos, candidate, false));
        }

        [Fact]
        public void ProximityBoostRejectsWhenAtLocalCap()
        {
            var cfg = Config();
            var playerPos = new WorldPosition(0, 0, 0);
            var candidate = new WorldPosition(30, 0, 0);

            Assert.False(ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                cfg, 0, 8, playerPos, candidate, false));
        }

        [Fact]
        public void ProximityBoostRejectsTooClose()
        {
            var cfg = Config();
            var playerPos = new WorldPosition(0, 0, 0);
            var candidate = new WorldPosition(10, 0, 0); // below ProximityMinSpawnDistanceM=12

            Assert.False(ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                cfg, 0, 0, playerPos, candidate, false));
        }

        [Fact]
        public void ProximityBoostRejectsTooFar()
        {
            var cfg = Config();
            var playerPos = new WorldPosition(0, 0, 0);
            var candidate = new WorldPosition(100, 0, 0); // above MaxSpawnDistance=90

            Assert.False(ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                cfg, 0, 0, playerPos, candidate, false));
        }

        [Fact]
        public void ProximityBoostRejectsInLineOfSight()
        {
            var cfg = Config();
            var playerPos = new WorldPosition(0, 0, 0);
            var candidate = new WorldPosition(30, 0, 0);

            Assert.False(ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                cfg, 0, 0, playerPos, candidate, hasLineOfSight: true, allowInView: false));
        }

        [Fact]
        public void ProximityBoostAcceptsValidCandidate()
        {
            var cfg = Config();
            var playerPos = new WorldPosition(0, 0, 0);
            var candidate = new WorldPosition(30, 0, 0);

            Assert.True(ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                cfg, 0, 0, playerPos, candidate, false));
        }

        [Fact]
        public void ProximityBoostAcceptsInViewWhenAllowed()
        {
            var cfg = Config();
            var playerPos = new WorldPosition(0, 0, 0);
            var candidate = new WorldPosition(30, 0, 0);

            Assert.True(ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                cfg, 0, 0, playerPos, candidate, hasLineOfSight: true, allowInView: true));
        }

        [Fact]
        public void ProximityBoostRespectsCustomMinDistance()
        {
            var cfg = Config();
            cfg.ProximityMinSpawnDistanceM = 50f;
            var playerPos = new WorldPosition(0, 0, 0);
            var candidate = new WorldPosition(30, 0, 0); // below custom 50

            Assert.False(ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                cfg, 0, 0, playerPos, candidate, false));
        }
    }
}
