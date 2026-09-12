using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieSightTests
    {
        private static ZombieAIConfig Config()
        {
            return new ZombieAIConfig
            {
                VisionDistance = 90f,
                AcquisitionDistance = 70f
            };
        }

        [Fact]
        public void AcquiresTargetWithinAcquisitionRangeIgnoringLineOfSight()
        {
            var config = Config();

            Assert.True(ZombieSight.CanAcquire(50f, hasClearLineOfSight: false, config));
            Assert.True(ZombieSight.CanAcquire(70f, hasClearLineOfSight: false, config));
        }

        [Fact]
        public void BeyondAcquisitionRangeRequiresLineOfSight()
        {
            var config = Config();

            Assert.False(ZombieSight.CanAcquire(80f, hasClearLineOfSight: false, config));
            Assert.True(ZombieSight.CanAcquire(80f, hasClearLineOfSight: true, config));
            Assert.False(ZombieSight.CanAcquire(90f, hasClearLineOfSight: false, config));
            Assert.True(ZombieSight.CanAcquire(90f, hasClearLineOfSight: true, config));
        }

        [Fact]
        public void NeverAcquiresBeyondVisionDistance()
        {
            var config = Config();

            Assert.False(ZombieSight.CanAcquire(91f, hasClearLineOfSight: true, config));
            Assert.False(ZombieSight.CanAcquire(200f, hasClearLineOfSight: true, config));
        }

        [Fact]
        public void NullConfigNeverAcquires()
        {
            Assert.False(ZombieSight.CanAcquire(10f, hasClearLineOfSight: true, null));
        }
    }
}