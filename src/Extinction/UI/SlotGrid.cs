using System;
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
                            theme.Selection).Draw();
                    }
                    catch { }

                    try
                    {
                        float border = Math.Max(1f, 1.5f * theme.Scale);
                        var outline = theme.SelectionBorder;
                        new ContainerElement(new PointF(cell.X, cell.Y), new SizeF(cell.Width, border), outline).Draw();
                        new ContainerElement(new PointF(cell.X, cell.Bottom - border), new SizeF(cell.Width, border), outline).Draw();
                        new ContainerElement(new PointF(cell.X, cell.Y), new SizeF(border, cell.Height), outline).Draw();
                        new ContainerElement(new PointF(cell.Right - border, cell.Y), new SizeF(border, cell.Height), outline).Draw();
                    }
                    catch { }
                }
            }
        }
    }
}
