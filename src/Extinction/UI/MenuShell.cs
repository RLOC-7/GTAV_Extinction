using System;
using System.Drawing;
using LemonUI.Menus;

namespace Extinction.UI
{
    /// <summary>
    /// Shared LemonUI helpers for the F9/F10 menus: neon identity, guarded
    /// actions and submenu wiring against a <see cref="MenuShellState"/>.
    /// Thin adapter only — the visibility protocol itself stays pure and
    /// tested in the state class.
    /// </summary>
    public static class MenuShell
    {
        /// <summary>Shared neon accent (green #00FF66).</summary>
        public static readonly Color Neon = Color.FromArgb(255, 0, 255, 102);

        /// <summary>Applies the neon hover identity to an item (best-effort).</summary>
        public static void ApplyNeon(NativeItem item)
        {
            try
            {
                if (item == null) return;
                item.Colors.BackgroundHovered = Neon;
                item.Colors.TitleHovered = Color.Black;
            }
            catch { }
        }

        /// <summary>
        /// Adds a guarded action row: exceptions go to onError, never to SHVDN.
        /// </summary>
        public static NativeItem AddAction(NativeMenu menu, string title, Action action, Action<Exception> onError)
        {
            var item = new NativeItem(title);
            item.Activated += (sender, e) =>
            {
                try { action(); }
                catch (Exception ex)
                {
                    try { if (onError != null) onError(ex); } catch { }
                }
            };
            ApplyNeon(item);
            menu.Add(item);
            return item;
        }

        /// <summary>
        /// Wires a submenu to the shared anti-overlap protocol: showing hides
        /// the root menu, closing restores it when no sibling is still open
        /// (unless the adapter is suppressing the restore).
        /// </summary>
        public static void WireSubmenu(
            string id,
            NativeMenu submenu,
            MenuShellState state,
            Action hideMain,
            Func<bool> suppressRestore,
            Action restoreMain)
        {
            submenu.Shown += (sender, e) =>
            {
                try
                {
                    state.SubmenuShown(id);
                    if (hideMain != null) hideMain();
                }
                catch { }
            };
            submenu.Closed += (sender, e) =>
            {
                try
                {
                    if (suppressRestore != null && suppressRestore()) return;
                    if (state.SubmenuClosed(id) && restoreMain != null) restoreMain();
                }
                catch { }
            };
        }
    }
}
