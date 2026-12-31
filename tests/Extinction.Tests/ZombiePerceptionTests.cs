using Extinction.Core;
using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombiePerceptionTests
    {
        private static WorldPosition P(float x, float y, float z = 0f)
        {
            return new WorldPosition(x, y, z);
        }

        [Fact]
        public void DefaultPerceptionHasNoTargetAndNoNoise()
        {
            var p = new ZombiePerception();

            Assert.False(p.HasTarget);
            Assert.False(p.HeardNoise);
            Assert.False(p.CanSeeTarget);
            Assert.False(p.TargetSneaking);
            Assert.Equal(ZombieNoiseType.None, p.NoiseType);
            Assert.Equal(0f, p.NoiseVolume);
            Assert.Equal(WorldPosition.Zero, p.TargetPosition);
            Assert.Equal(WorldPosition.Zero, p.NoisePosition);
        }

        [Fact]
        public void PerceptionCanStoreFootstepNoise()
        {
            var p = new ZombiePerception
            {
                HeardNoise = true,
                NoiseType = ZombieNoiseType.Footsteps,
                NoiseVolume = 0.3f,
                NoisePosition = P(10, 5)
            };

            Assert.True(p.HeardNoise);
            Assert.Equal(ZombieNoiseType.Footsteps, p.NoiseType);
            Assert.Equal(0.3f, p.NoiseVolume);
            Assert.Equal(P(10, 5), p.NoisePosition);
        }

        [Fact]
        public void PerceptionCanStoreGunshotNoise()
        {
            var p = new ZombiePerception
            {
                HeardNoise = true,
                NoiseType = ZombieNoiseType.Gunshot,
                NoiseVolume = 1.0f,
                NoisePosition = P(100, 50)
            };

            Assert.True(p.HeardNoise);
            Assert.Equal(ZombieNoiseType.Gunshot, p.NoiseType);
            Assert.Equal(1.0f, p.NoiseVolume);
            Assert.Equal(P(100, 50), p.NoisePosition);
        }

        [Fact]
        public void PerceptionCanStoreVehicleNoise()
        {
            var p = new ZombiePerception
            {
                HeardNoise = true,
                NoiseType = ZombieNoiseType.Vehicle,
                NoiseVolume = 0.8f,
                NoisePosition = P(200, 300)
            };

            Assert.True(p.HeardNoise);
            Assert.Equal(ZombieNoiseType.Vehicle, p.NoiseType);
            Assert.Equal(0.8f, p.NoiseVolume);
            Assert.Equal(P(200, 300), p.NoisePosition);
        }

        [Fact]
        public void TargetSneakingFlagIsPropagated()
        {
            var p = new ZombiePerception
            {
                HasTarget = true,
                TargetPosition = P(5, 0),
                TargetDistance = 5f,
                CanSeeTarget = true,
                TargetSneaking = true
            };

            Assert.True(p.HasTarget);
            Assert.True(p.CanSeeTarget);
            Assert.True(p.TargetSneaking);
        }

        [Fact]
        public void AllNoiseTypesAreDistinct()
        {
            var types = new[]
            {
                ZombieNoiseType.None,
                ZombieNoiseType.Footsteps,
                ZombieNoiseType.Gunshot,
                ZombieNoiseType.Vehicle,
                ZombieNoiseType.Scream,
                ZombieNoiseType.Impact
            };

            Assert.Equal(6, types.Length);
            Assert.Distinct(types);
        }
    }
}
