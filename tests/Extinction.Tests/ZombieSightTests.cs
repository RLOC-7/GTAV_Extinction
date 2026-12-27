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
                AcquisitionDistance = 70f,
                AcquisitionMaxHeightZ = 6f
            };
        }

        [Fact]
        public void AcquiresTargetWithinAcquisitionRangeIgnoringLineOfSight()
        {
            var config = Config();

            Assert.True(ZombieSight.CanAcquire(50f, 0f, hasClearLineOfSight: false, config));
            Assert.True(ZombieSight.CanAcquire(70f, 0f, hasClearLineOfSight: false, config));
        }

        [Fact]
        public void BeyondAcquisitionRangeRequiresLineOfSight()
        {
            var config = Config();

            Assert.False(ZombieSight.CanAcquire(80f, 0f, hasClearLineOfSight: false, config));
            Assert.True(ZombieSight.CanAcquire(80f, 0f, hasClearLineOfSight: true, config));
            Assert.False(ZombieSight.CanAcquire(90f, 0f, hasClearLineOfSight: false, config));
            Assert.True(ZombieSight.CanAcquire(90f, 0f, hasClearLineOfSight: true, config));
        }

        [Fact]
        public void NeverAcquiresBeyondVisionDistance()
        {
            var config = Config();

            Assert.False(ZombieSight.CanAcquire(91f, 0f, hasClearLineOfSight: true, config));
            Assert.False(ZombieSight.CanAcquire(200f, 0f, hasClearLineOfSight: true, config));
        }

        [Fact]
        public void NullConfigNeverAcquires()
        {
            Assert.False(ZombieSight.CanAcquire(10f, 0f, hasClearLineOfSight: true, null));
        }

        [Fact]
        public void AcquisitionBlockedByUnreachableHeight()
        {
            var config = Config();

            // Within acquisition range but too high above (e.g. on a roof).
            Assert.False(ZombieSight.CanAcquire(10f, 10f, hasClearLineOfSight: false, config));
            Assert.False(ZombieSight.CanAcquire(10f, 7f, hasClearLineOfSight: false, config));

            // Exactly at the limit should still acquire.
            Assert.True(ZombieSight.CanAcquire(10f, 6f, hasClearLineOfSight: false, config));
            Assert.True(ZombieSight.CanAcquire(10f, 0f, hasClearLineOfSight: false, config));
        }
    }
}
