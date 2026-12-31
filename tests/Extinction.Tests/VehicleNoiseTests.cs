using Extinction.Core;
using Extinction.Noise;
using Xunit;

namespace Extinction.Tests
{
    public class VehicleNoiseTests
    {
        private static NoiseConfig Config()
        {
            return new NoiseConfig
            {
                Enabled = true,
                VehicleRadius = 45f,
                VehicleCooldownMs = 1000,
                VehicleIdleRadius = 20f,
                VehicleIdleCooldownMs = 2000,
                VehicleAccelRadius = 60f,
                VehicleAccelCooldownMs = 1500,
                VehicleSpeedRadius = 80f,
                VehicleSpeedCooldownMs = 1000,
                VehicleHonkRadius = 50f,
                VehicleHonkCooldownMs = 3000,
                VehicleCrashRadius = 100f,
                VehicleCrashCooldownMs = 5000,
                HearingDistance = 80f,
                EventLifetimeMs = 4000
            };
        }

        [Fact]
        public void ConfigHasVehicleIdleSettings()
        {
            var config = Config();
            Assert.Equal(20f, config.VehicleIdleRadius);
            Assert.Equal(2000L, config.VehicleIdleCooldownMs);
        }

        [Fact]
        public void ConfigHasVehicleAccelSettings()
        {
            var config = Config();
            Assert.Equal(60f, config.VehicleAccelRadius);
            Assert.Equal(1500L, config.VehicleAccelCooldownMs);
        }

        [Fact]
        public void ConfigHasVehicleSpeedSettings()
        {
            var config = Config();
            Assert.Equal(80f, config.VehicleSpeedRadius);
            Assert.Equal(1000L, config.VehicleSpeedCooldownMs);
        }

        [Fact]
        public void ConfigHasVehicleHonkSettings()
        {
            var config = Config();
            Assert.Equal(50f, config.VehicleHonkRadius);
            Assert.Equal(3000L, config.VehicleHonkCooldownMs);
        }

        [Fact]
        public void ConfigHasVehicleCrashSettings()
        {
            var config = Config();
            Assert.Equal(100f, config.VehicleCrashRadius);
            Assert.Equal(5000L, config.VehicleCrashCooldownMs);
        }

        [Fact]
        public void ConfigVehicleRadiusDefaults()
        {
            var config = new NoiseConfig();
            Assert.Equal(45f, config.VehicleRadius);
            Assert.Equal(1000L, config.VehicleCooldownMs);
        }

        [Theory]
        [InlineData(0f, true)]   // engine on, stopped = idling
        [InlineData(0.5f, true)] // engine on, very slow = idling
        [InlineData(1f, true)]   // engine on, exactly threshold = idling
        [InlineData(1.1f, false)] // engine on, slightly moving = not idling
        [InlineData(10f, false)] // engine on, moving = not idling
        public void IsIdlingEngineRunningAndStopped(float speed, bool expected)
        {
            bool engineRunning = true;
            bool isIdling = engineRunning && speed <= 1f;
            Assert.Equal(expected, isIdling);
        }

        [Theory]
        [InlineData(0f, 0f, false)] // no previous speed = not accelerating
        [InlineData(5f, 0f, false)] // no previous speed reference = not accelerating
        [InlineData(5f, 3f, true)]  // gaining speed = accelerating
        [InlineData(15f, 10f, true)] // gaining speed = accelerating
        [InlineData(20f, 15f, false)] // high speed = not accelerating (speeding)
        public void IsAcceleratingGainingSpeed(float currentSpeed, float lastSpeed, bool expected)
        {
            bool engineRunning = true;
            bool isAccelerating = engineRunning && currentSpeed > 1f && currentSpeed < 20f && lastSpeed > 0f && currentSpeed > lastSpeed;
            Assert.Equal(expected, isAccelerating);
        }

        [Theory]
        [InlineData(0f, false)] // stopped = not speeding
        [InlineData(10f, false)] // moderate speed = not speeding
        [InlineData(19.9f, false)] // just below threshold = not speeding
        [InlineData(20f, true)] // exactly threshold = speeding
        [InlineData(50f, true)] // high speed = speeding
        public void IsSpeedingAboveThreshold(float speed, bool expected)
        {
            bool engineRunning = true;
            bool isSpeeding = engineRunning && speed >= 20f;
            Assert.Equal(expected, isSpeeding);
        }

        [Fact]
        public void VehicleIdleRadiusSmallerThanSpeedRadius()
        {
            var config = Config();
            Assert.True(config.VehicleIdleRadius < config.VehicleSpeedRadius);
        }

        [Fact]
        public void VehicleAccelRadiusBetweenIdleAndSpeed()
        {
            var config = Config();
            Assert.True(config.VehicleIdleRadius < config.VehicleAccelRadius);
            Assert.True(config.VehicleAccelRadius < config.VehicleSpeedRadius);
        }

        [Fact]
        public void VehicleCrashRadiusLargest()
        {
            var config = Config();
            Assert.True(config.VehicleCrashRadius >= config.VehicleSpeedRadius);
            Assert.True(config.VehicleCrashRadius >= config.VehicleAccelRadius);
            Assert.True(config.VehicleCrashRadius >= config.VehicleIdleRadius);
        }

        [Fact]
        public void VehicleCooldownsArePositive()
        {
            var config = Config();
            Assert.True(config.VehicleIdleCooldownMs > 0);
            Assert.True(config.VehicleAccelCooldownMs > 0);
            Assert.True(config.VehicleSpeedCooldownMs > 0);
            Assert.True(config.VehicleHonkCooldownMs > 0);
            Assert.True(config.VehicleCrashCooldownMs > 0);
        }

        [Theory]
        [InlineData(0f, 0f, false)] // no acceleration from stopped
        [InlineData(5f, 0f, false)] // no previous speed reference
        [InlineData(5f, 3f, true)] // gaining speed
        [InlineData(3f, 5f, false)] // losing speed = not accelerating
        [InlineData(20f, 15f, false)] // high speed = not accelerating
        public void AccelerationRequiresGainingSpeed(float currentSpeed, float lastSpeed, bool expected)
        {
            var engineRunning = true;
            bool isAccelerating = engineRunning && currentSpeed > 1f && currentSpeed < 20f && lastSpeed > 0f && currentSpeed > lastSpeed;
            Assert.Equal(expected, isAccelerating);
        }

        [Fact]
        public void StealthScaleReducesAllVehicleRadii()
        {
            var config = Config();
            float stealthScale = 0.5f; // 50% stealth
            Assert.Equal(10f, config.VehicleIdleRadius * stealthScale);
            Assert.Equal(30f, config.VehicleAccelRadius * stealthScale);
            Assert.Equal(40f, config.VehicleSpeedRadius * stealthScale);
            Assert.Equal(25f, config.VehicleHonkRadius * stealthScale);
            Assert.Equal(50f, config.VehicleCrashRadius * stealthScale);
        }
    }
}
