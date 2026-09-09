using Extinction.UI;
using Xunit;

namespace Extinction.Tests
{
    public class MenuGeometryTests
    {
        [Fact]
        public void PanelIsCentered()
        {
            var panel = MenuGeometry.Panel(800f, 480f, 1f);

            Assert.Equal(240f, panel.X);
            Assert.Equal(120f, panel.Y);
            Assert.Equal(800f, panel.Width);
            Assert.Equal(480f, panel.Height);
        }

        [Fact]
        public void PanelScalesAroundCenter()
        {
            var panel = MenuGeometry.Panel(800f, 480f, 2f);

            Assert.Equal(-160f, panel.X, 3);
            Assert.Equal(-120f, panel.Y, 3);
            Assert.Equal(1600f, panel.Width, 3);
            Assert.Equal(960f, panel.Height, 3);
        }

        [Fact]
        public void GridCellsFollowRowMajorMochilaMath()
        {
            var cells = MenuGeometry.GridCells(585f, 380f, 5, 3, 136f, 15f);

            Assert.Equal(15, cells.Length);
            Assert.Equal(585f, cells[0].X);
            Assert.Equal(380f, cells[0].Y);
            Assert.Equal(585f + 136f + 15f, cells[1].X);
            Assert.Equal(585f, cells[5].X);
            Assert.Equal(380f + 136f + 15f, cells[5].Y);
            Assert.Equal(136f, cells[14].Width);
        }

        [Fact]
        public void GridCellsRejectDegenerateInput()
        {
            Assert.Empty(MenuGeometry.GridCells(0f, 0f, 0, 3, 136f, 15f));
            Assert.Empty(MenuGeometry.GridCells(0f, 0f, 5, 0, 136f, 15f));
            Assert.Empty(MenuGeometry.GridCells(0f, 0f, 5, 3, 0f, 15f));
        }
    }
}
