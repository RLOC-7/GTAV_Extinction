using Extinction.Loot;
using Xunit;

namespace Extinction.Tests
{
    public class GridNavTests
    {
        [Fact]
        public void MovesWithinRow()
        {
            Assert.Equal(1, GridNav.MoveHorizontal(0, 1, 5, 15));
            Assert.Equal(0, GridNav.MoveHorizontal(1, -1, 5, 15));
            Assert.Equal(6, GridNav.MoveHorizontal(5, 1, 5, 15));
        }

        [Fact]
        public void StopsAtRowEdges()
        {
            Assert.Equal(0, GridNav.MoveHorizontal(0, -1, 5, 15));
            Assert.Equal(4, GridNav.MoveHorizontal(4, 1, 5, 15));
            Assert.Equal(5, GridNav.MoveHorizontal(5, -1, 5, 15));
            Assert.Equal(9, GridNav.MoveHorizontal(9, 1, 5, 15));
        }

        [Fact]
        public void StopsAtLastVisibleCell()
        {
            Assert.Equal(7, GridNav.MoveHorizontal(7, 1, 5, 8));
            Assert.Equal(6, GridNav.MoveHorizontal(7, -1, 5, 8));
        }

        [Fact]
        public void DegenerateInputKeepsCursor()
        {
            Assert.Equal(3, GridNav.MoveHorizontal(3, 1, 0, 15));
            Assert.Equal(3, GridNav.MoveHorizontal(3, 1, 5, 0));
        }
    }
}
