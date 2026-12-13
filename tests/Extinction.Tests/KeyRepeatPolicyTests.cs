using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class KeyRepeatPolicyTests
    {
        [Fact]
        public void SilentBeforeDelay()
        {
            Assert.False(KeyRepeatPolicy.ShouldFire(0, -1));
            Assert.False(KeyRepeatPolicy.ShouldFire(399, -1));
            Assert.False(KeyRepeatPolicy.ShouldFire(-10, -1));
        }

        [Fact]
        public void FirstRepeatAtDelay()
        {
            Assert.True(KeyRepeatPolicy.ShouldFire(400, -1));
            Assert.True(KeyRepeatPolicy.ShouldFire(1000, -1));
        }

        [Fact]
        public void CadenceAfterFirst()
        {
            Assert.False(KeyRepeatPolicy.ShouldFire(450, 400));
            Assert.True(KeyRepeatPolicy.ShouldFire(490, 400));
            Assert.True(KeyRepeatPolicy.ShouldFire(580, 490));
        }

        [Fact]
        public void FutureStampResets()
        {
            Assert.True(KeyRepeatPolicy.ShouldFire(500, 900));
        }
    }
}
