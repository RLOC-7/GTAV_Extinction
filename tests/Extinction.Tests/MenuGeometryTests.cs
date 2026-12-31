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
        public void PanelCentersWithinResponsiveSafeArea()
        {
            var panel = MenuGeometry.Panel(420f, 300f, 1f, 1720f, 720f, 86f, 36f);

            Assert.Equal(650f, panel.X, 3);
            Assert.Equal(210f, panel.Y, 3);
            Assert.Equal(420f, panel.Width, 3);
            Assert.Equal(300f, panel.Height, 3);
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
        public void FitSlotUsesTightestDimension()
        {
            Assert.Equal(138f, MenuGeometry.FitSlot(750f, 500f, 5, 3, 15f), 3);
            Assert.Equal(43.333f, MenuGeometry.FitSlot(500f, 160f, 5, 3, 15f), 3);
            Assert.Equal(0f, MenuGeometry.FitSlot(0f, 500f, 5, 3, 15f));
            Assert.Equal(0f, MenuGeometry.FitSlot(10f, 10f, 5, 3, 100f));
        }

        [Fact]
        public void PanelTopLeftDocksCorrectly()
        {
            var panel = MenuGeometry.PanelTopLeft(800f, 480f, 1f);

            Assert.Equal(20f, panel.X);
            Assert.Equal(120f, panel.Y);
            Assert.Equal(800f, panel.Width);
            Assert.Equal(480f, panel.Height);
        }

        [Fact]
        public void PanelTopLeftScalesMargins()
        {
            var panel = MenuGeometry.PanelTopLeft(800f, 480f, 2f);

            Assert.Equal(40f, panel.X);
            Assert.Equal(240f, panel.Y);
            Assert.Equal(1600f, panel.Width);
            Assert.Equal(960f, panel.Height);
        }

        [Fact]
        public void GridCellsRejectDegenerateInput()
        {
            Assert.Empty(MenuGeometry.GridCells(0f, 0f, 0, 3, 136f, 15f));
            Assert.Empty(MenuGeometry.GridCells(0f, 0f, 5, 0, 136f, 15f));
            Assert.Empty(MenuGeometry.GridCells(0f, 0f, 5, 3, 0f, 15f));
        }

        [Fact]
        public void FitRowsCountsWholeLines()
        {
            Assert.Equal(10, MenuGeometry.FitRows(240f, 24f));
            Assert.Equal(0, MenuGeometry.FitRows(20f, 24f));
            Assert.Equal(0, MenuGeometry.FitRows(0f, 24f));
            Assert.Equal(0, MenuGeometry.FitRows(240f, 0f));
        }
    }
}
