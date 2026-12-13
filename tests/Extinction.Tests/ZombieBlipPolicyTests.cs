using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class ZombieBlipPolicyTests
    {
        [Theory]
        [InlineData(false, true, false)]
        [InlineData(false, false, false)]
        [InlineData(true, false, false)]
        [InlineData(true, true, true)]
        public void ShouldShowHunterBlip(bool enabled, bool hunting, bool expected)
        {
            Assert.Equal(expected, ZombieBlipPolicy.ShouldShowHunterBlip(enabled, hunting));
        }
    }
}
