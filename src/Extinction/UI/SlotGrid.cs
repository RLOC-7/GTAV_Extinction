using System.Drawing;
using GTA.UI;

namespace Extinction.UI
{
    /// <summary>
    /// Thin SHVDN adapter drawing slot grids (mochila, baú). The selected
    /// cell gets an accent overlay; every draw is best-effort.
    /// </summary>
    public static class SlotGrid
    {
        /// <summary>Draws all cells, highlighting <paramref name="selectedIndex"/>.</summary>
        public static void Draw(MenuTheme theme, RectangleF[] cells, int selectedIndex)
        {
            if (theme == null || cells == null)
            {
                return;
            }

            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                try
                {
                    new ContainerElement(new PointF(cell.X, cell.Y), new SizeF(cell.Width, cell.Height), theme.Slot).Draw();
                }
                catch { }

                if (i == selectedIndex)
                {
                    try
                    {
                        new ContainerElement(
                            new PointF(cell.X, cell.Y),
                            new SizeF(cell.Width, cell.Height),
                            Color.FromArgb(70, theme.Accent)).Draw();
                    }
                    catch { }
                }
            }
        }
    }
}
