using Extinction.Zombies;
using Xunit;

namespace Extinction.Tests
{
    public class SneakPolicyTests
    {
        [Fact]
        public void AngleToFollowsCompass()
        {
            Assert.Equal(0f, SneakPolicy.AngleTo(0, 0, 0, 10), 4);
            Assert.Equal(90f, SneakPolicy.AngleTo(0, 0, 10, 0), 4);
            Assert.Equal(180f, SneakPolicy.AngleTo(0, 0, 0, -10), 4);
            Assert.Equal(270f, SneakPolicy.AngleTo(0, 0, -10, 0), 4);
        }

        [Fact]
        public void FacingDifferenceWraps()
        {
            Assert.Equal(0f, SneakPolicy.FacingDifference(10f, 10f), 4);
            Assert.Equal(20f, SneakPolicy.FacingDifference(350f, 10f), 4);
            Assert.Equal(180f, SneakPolicy.FacingDifference(0f, 180f), 4);
            Assert.Equal(90f, SneakPolicy.FacingDifference(0f, 270f), 4);
        }

        [Fact]
        public void BehindAndQuietStaysHidden()
        {
            Assert.True(SneakPolicy.IsHidden(150f, 20f, 100f, 6f, false));
            Assert.False(SneakPolicy.IsHidden(30f, 20f, 100f, 6f, false));
            Assert.False(SneakPolicy.IsHidden(150f, 5f, 100f, 6f, false));
            Assert.False(SneakPolicy.IsHidden(150f, 20f, 100f, 6f, true));
            Assert.False(SneakPolicy.IsHidden(150f, 20f, 0f, 6f, false));
        }
    }
}
