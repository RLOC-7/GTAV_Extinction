using Extinction.World;
using Xunit;

namespace Extinction.Tests
{
    public class HuntersPolicyTests
    {
        [Fact]
        public void HasArrivedUsesRadius()
        {
            Assert.True(HuntersPolicy.HasArrived(10f, 10f, 25f));
            Assert.False(HuntersPolicy.HasArrived(20f, 20f, 25f));
            Assert.False(HuntersPolicy.HasArrived(0f, 0f, 0f));
        }

        [Fact]
        public void ShouldDissolveWhenWipedOrOutrun()
        {
            Assert.True(HuntersPolicy.ShouldDissolve(100f, 500f, 0));
            Assert.True(HuntersPolicy.ShouldDissolve(600f, 500f, 3));
            Assert.False(HuntersPolicy.ShouldDissolve(100f, 500f, 3));
            Assert.False(HuntersPolicy.ShouldDissolve(9999f, 0f, 3));
        }

        [Fact]
        public void RetaskDueRespectsInterval()
        {
            Assert.True(HuntersPolicy.RetaskDue(6000, 0, 5000));
            Assert.False(HuntersPolicy.RetaskDue(4000, 0, 5000));
            Assert.True(HuntersPolicy.RetaskDue(1000, 0, 0));
        }

        [Fact]
        public void SquadSizeStaysInRange()
        {
            Assert.Equal(3, HuntersPolicy.SquadSize(0.0, 3, 4));
            Assert.Equal(4, HuntersPolicy.SquadSize(0.99, 3, 4));
            Assert.Equal(3, HuntersPolicy.SquadSize(0.4, 3, 4));
            Assert.Equal(2, HuntersPolicy.SquadSize(0.9, 2, 2));
        }
    }
}
