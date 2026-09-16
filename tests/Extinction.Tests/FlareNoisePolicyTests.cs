using Extinction.Core;
using Extinction.Noise;
using Xunit;

namespace Extinction.Tests
{
    public class FlareNoisePolicyTests
    {
        [Fact]
        public void OnlyFlareWeaponsOnEdgeStart()
        {
            Assert.True(FlareNoisePolicy.ShouldStart("FlareGun", true));
            Assert.True(FlareNoisePolicy.ShouldStart("Flare", true));
            Assert.True(FlareNoisePolicy.ShouldStart("flaregun", true));
            Assert.False(FlareNoisePolicy.ShouldStart("FlareGun", false));
            Assert.False(FlareNoisePolicy.ShouldStart("Pistol", true));
            Assert.False(FlareNoisePolicy.ShouldStart(null, true));
        }

        [Fact]
        public void LandingProjectsForward()
        {
            var landing = FlareNoisePolicy.Landing(100, 200, 30, 0.0, 1.0, 20.0);
            Assert.Equal(100.0, landing.X, 5);
            Assert.Equal(220.0, landing.Y, 5);
            Assert.Equal(30.0, landing.Z, 5);
        }

        [Fact]
        public void ActiveWindowAndRefreshCadence()
        {
            Assert.True(FlareNoisePolicy.IsActive(25000, 30000));
            Assert.False(FlareNoisePolicy.IsActive(30000, 30000));
            Assert.False(FlareNoisePolicy.IsActive(1000, 0));
            Assert.True(FlareNoisePolicy.ShouldRefresh(5000, 1000, 3000));
            Assert.False(FlareNoisePolicy.ShouldRefresh(3000, 1000, 3000));
        }
    }
}
