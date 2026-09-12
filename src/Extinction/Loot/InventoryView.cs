using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    public sealed class InventoryView
    {
        public int PageSize { get; set; } = 6;

        public int Page { get; private set; }

        public int Cursor { get; private set; }

        public void Reset()
        {
            Page = 0;
            Cursor = 0;
        }

        public int PageCount(int total)
        {
            if (total <= 0) return 1;
            return (total + PageSize - 1) / PageSize;
        }

        public void Clamp(int total)
        {
            int pages = PageCount(total);
            if (Page >= pages) Page = pages - 1;
            if (Page < 0) Page = 0;
            int visible = Math.Min(PageSize, total - Page * PageSize);
            if (visible < 0) visible = 0;
            if (Cursor >= visible) Cursor = Math.Max(0, visible - 1);
            if (Cursor < 0) Cursor = 0;
        }

        public void MoveCursor(int delta, int total)
        {
            Clamp(total);
            int visible = Math.Min(PageSize, total - Page * PageSize);
            if (visible <= 0) return;
            Cursor = Math.Max(0, Math.Min(visible - 1, Cursor + delta));
        }

        public void NextPage(int total)
        {
            int pages = PageCount(total);
            if (Page < pages - 1) Page++;
            Cursor = 0;
        }

        public void PrevPage(int total)
        {
            if (Page > 0) Page--;
            Cursor = 0;
        }

        /// <summary>Sets the page, clamped to the available range.</summary>
        public void SetPage(int page, int total)
        {
            int pages = PageCount(total);
            Page = Math.Max(0, Math.Min(pages - 1, page));
        }

        /// <summary>Sets the cursor, clamped to the visible page.</summary>
        public void SetCursor(int value, int total)
        {
            Clamp(total);
            int visible = Math.Min(PageSize, total - Page * PageSize);
            if (visible <= 0)
            {
                Cursor = 0;
                return;
            }

            Cursor = Math.Max(0, Math.Min(visible - 1, value));
        }

        public int SelectedIndex(int total)
        {
            Clamp(total);
            int index = Page * PageSize + Cursor;
            return index < total ? index : -1;
        }
    }
}
