using Extinction.Debug;
using Xunit;

namespace Extinction.Tests
{
    public class BlackoutPolicyTests
    {
        [Fact]
        public void BlackoutOnMapsToNativeTrueToDisableLights()
        {
            Assert.True(BlackoutPolicy.ToNativeState(true));
        }

        [Fact]
        public void BlackoutOffMapsToNativeFalseToEnableLights()
        {
            Assert.False(BlackoutPolicy.ToNativeState(false));
        }

        [Fact]
        public void BlackoutOnExemptsVehicles()
        {
            Assert.False(BlackoutPolicy.ToVehicleState(true));
        }

        [Fact]
        public void BlackoutOffRestoresVehicles()
        {
            Assert.True(BlackoutPolicy.ToVehicleState(false));
        }
    }
}
