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

        [Fact]
        public void VerticalStaysInsidePage()
        {
            var mv = GridNav.MoveVertical(2, 0, 1, 5, 30, 15);
            Assert.Equal(0, mv.Page);
            Assert.Equal(7, mv.Cursor);
        }

        [Fact]
        public void VerticalDownTurnsPageOnSameColumn()
        {
            var mv = GridNav.MoveVertical(12, 0, 1, 5, 30, 15);
            Assert.Equal(1, mv.Page);
            Assert.Equal(2, mv.Cursor);
        }

        [Fact]
        public void VerticalUpTurnsPageToLastRow()
        {
            var mv = GridNav.MoveVertical(2, 1, -1, 5, 30, 15);
            Assert.Equal(0, mv.Page);
            Assert.Equal(12, mv.Cursor);
        }

        [Fact]
        public void VerticalStopsAtEnds()
        {
            var bottom = GridNav.MoveVertical(14, 1, 1, 5, 30, 15);
            Assert.Equal(1, bottom.Page);
            Assert.Equal(14, bottom.Cursor);

            var top = GridNav.MoveVertical(0, 0, -1, 5, 30, 15);
            Assert.Equal(0, top.Page);
            Assert.Equal(0, top.Cursor);
        }

        [Fact]
        public void VerticalClampsToPartialLastPage()
        {
            // total 17: page 1 shows 15, 16 (cols 0, 1)
            var mv = GridNav.MoveVertical(14, 0, 1, 5, 17, 15);
            Assert.Equal(1, mv.Page);
            Assert.Equal(1, mv.Cursor);
        }

        [Fact]
        public void PageForFollowsAbsoluteCursor()
        {
            Assert.Equal(0, GridNav.PageFor(0, 17, 6));
            Assert.Equal(0, GridNav.PageFor(5, 17, 6));
            Assert.Equal(1, GridNav.PageFor(6, 17, 6));
            Assert.Equal(2, GridNav.PageFor(16, 17, 6));
            Assert.Equal(0, GridNav.PageFor(99, 0, 6));
            Assert.Equal(0, GridNav.PageFor(-3, 17, 6));
        }
    }
}
