using System.Drawing;

namespace Extinction.UI
{
    /// <summary>
    /// Pure geometry for menu panels in the 1280x720 virtual-pixel space used
    /// by the SHVDN UI primitives. No game API; fully unit-testable.
    /// </summary>
    public static class MenuGeometry
    {
        /// <summary>Virtual canvas width used by the UI primitives.</summary>
        public const float CanvasWidth = 1280f;

        /// <summary>Virtual canvas height used by the UI primitives.</summary>
        public const float CanvasHeight = 720f;

        /// <summary>Centered panel rectangle for the given size and scale.</summary>
        public static RectangleF Panel(float width, float height, float scale)
        {
            float w = width * scale;
            float h = height * scale;
            return new RectangleF((CanvasWidth - w) / 2f, (CanvasHeight - h) / 2f, w, h);
        }

        /// <summary>
        /// Slot cells for a grid, row-major. Returns one rectangle per cell
        /// (cols * rows), each <paramref name="slot"/> big with
        /// <paramref name="gap"/> between cells.
        /// </summary>
        public static RectangleF[] GridCells(
            float originX,
            float originY,
            int cols,
            int rows,
            float slot,
            float gap)
        {
            if (cols <= 0 || rows <= 0 || slot <= 0)
            {
                return new RectangleF[0];
            }

            var cells = new RectangleF[cols * rows];
            for (int i = 0; i < cells.Length; i++)
            {
                int row = i / cols;
                int col = i % cols;
                cells[i] = new RectangleF(
                    originX + col * (slot + gap),
                    originY + row * (slot + gap),
                    slot,
                    slot);
            }

            return cells;
        }
    }
}
