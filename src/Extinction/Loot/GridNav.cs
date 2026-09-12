using System;

namespace Extinction.Loot
{
    /// <summary>
    /// Pure cursor math for slot grids. Horizontal moves stop at the row
    /// edge (no wrap to the next row); vertical moves turn the page when
    /// leaving the visible window. No game API.
    /// </summary>
    public static class GridNav
    {
        /// <summary>Result of a vertical move: page to show and cursor on it.</summary>
        public struct VerticalMove
        {
            public int Page;
            public int Cursor;
        }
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

        /// <summary>
        /// Page holding the absolute cursor, clamped to the valid range.
        /// </summary>
        public static int PageFor(int cursorAbs, int total, int pageSize)
        {
            if (pageSize <= 0 || total <= 0) return 0;
            int pages = Math.Max(1, (total + pageSize - 1) / pageSize);
            return Math.Max(0, Math.Min(pages - 1, cursorAbs / pageSize));
        }

        /// <summary>
        /// Moves the cursor vertically by whole rows. Leaving the visible
        /// window turns the page, landing on the same column when possible;
        /// stops at the first/last item.
        /// </summary>
        public static VerticalMove MoveVertical(int cursor, int page, int rowDelta, int cols, int total, int pageSize)
        {
            if (cols <= 0 || pageSize <= 0 || total <= 0)
            {
                return new VerticalMove { Page = Math.Max(0, page), Cursor = Math.Max(0, cursor) };
            }

            int pages = Math.Max(1, (total + pageSize - 1) / pageSize);
            page = Math.Max(0, Math.Min(pages - 1, page));
            int visible = Math.Min(pageSize, total - page * pageSize);
            cursor = Math.Max(0, Math.Min(Math.Max(0, visible - 1), cursor));

            int target = cursor + rowDelta * cols;
            if (target >= 0 && target < visible)
            {
                return new VerticalMove { Page = page, Cursor = target };
            }

            if (rowDelta > 0)
            {
                if (page >= pages - 1)
                {
                    return new VerticalMove { Page = page, Cursor = visible - 1 };
                }

                int newPage = page + 1;
                int newVisible = Math.Min(pageSize, total - newPage * pageSize);
                int col = cursor % cols;
                return new VerticalMove { Page = newPage, Cursor = Math.Min(col, newVisible - 1) };
            }

            if (rowDelta < 0)
            {
                if (page <= 0)
                {
                    return new VerticalMove { Page = page, Cursor = cursor % cols };
                }

                int newPage = page - 1;
                int newVisible = Math.Min(pageSize, total - newPage * pageSize);
                int lastRowStart = ((newVisible - 1) / cols) * cols;
                int col = cursor % cols;
                return new VerticalMove { Page = newPage, Cursor = Math.Min(col + lastRowStart, newVisible - 1) };
            }

            return new VerticalMove { Page = page, Cursor = cursor };
        }
    }
}
