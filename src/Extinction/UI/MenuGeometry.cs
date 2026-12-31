using System;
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

        public static RectangleF Panel(
            float width,
            float height,
            float scale,
            float screenWidth,
            float screenHeight,
            float safeInsetX,
            float safeInsetY)
        {
            float w = width * scale;
            float h = height * scale;
            float safeWidth = Math.Max(0f, screenWidth - 2f * safeInsetX);
            float safeHeight = Math.Max(0f, screenHeight - 2f * safeInsetY);
            return new RectangleF(
                safeInsetX + (safeWidth - w) / 2f,
                safeInsetY + (safeHeight - h) / 2f,
                w,
                h);
        }

        /// <summary>Panel docked to the top-left corner (M-menu style).</summary>
        public static RectangleF PanelTopLeft(float width, float height, float scale)
        {
            return new RectangleF(20f * scale, 120f * scale, width * scale, height * scale);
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

        /// <summary>
        /// How many text rows fit in the available height. Never negative.
        /// </summary>
        public static int FitRows(float availH, float lineH)
        {
            if (availH <= 0 || lineH <= 0)
            {
                return 0;
            }

            return Math.Max(0, (int)(availH / lineH));
        }

        /// <summary>
        /// Largest square slot that fits a cols×rows grid with gap spacing
        /// inside the available width/height. Never negative.
        /// </summary>
        public static float FitSlot(float availW, float availH, int cols, int rows, float gap)
        {
            if (cols <= 0 || rows <= 0 || availW <= 0 || availH <= 0)
            {
                return 0f;
            }

            float byW = (availW - (cols - 1) * gap) / cols;
            float byH = (availH - (rows - 1) * gap) / rows;
            float slot = Math.Min(byW, byH);
            return slot < 0 ? 0 : slot;
        }
    }
}
