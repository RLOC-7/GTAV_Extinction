using System;

namespace Extinction.Loot
{
    /// <summary>
    /// Pure cursor math for slot grids. Horizontal moves stop at the row
    /// edge (no wrap to the next row); vertical moves are plain steps that
    /// the caller scales by the column count. No game API.
    /// </summary>
    public static class GridNav
    {
        /// <summary>Moves the cursor horizontally, stopping at row edges.</summary>
        public static int MoveHorizontal(int cursor, int delta, int cols, int visible)
        {
            if (cols <= 0 || visible <= 0)
            {
                return Math.Max(0, cursor);
            }

            int col = cursor % cols;
            int newCol = col + delta;
            if (newCol < 0 || newCol >= cols)
            {
                return cursor;
            }

            int target = cursor + delta;
            if (target < 0 || target >= visible)
            {
                return cursor;
            }

            return target;
        }
    }
}
