using System;
using LemonUI.Menus;

namespace Extinction.UI
{
    /// <summary>
    /// Shared LemonUI helpers for the F10 menu tree: themed styling, guarded
    /// actions and submenu wiring against a <see cref="MenuShellState"/>.
    /// Thin adapter only — the visibility protocol itself stays pure and
    /// tested in the state class.
    /// </summary>
    public static class MenuShell
    {
        /// <summary>Applies the shared visual identity to a LemonUI item.</summary>
        public static void ApplyTheme(NativeItem item, MenuTheme theme)
        {
            try
            {
                if (item == null) return;
                if (theme == null) theme = MenuTheme.Default();
                item.UseCustomBackground = true;
                item.Colors.TitleNormal = theme.Text;
                item.Colors.TitleHovered = theme.AccentText;
                item.Colors.TitleDisabled = theme.Muted;
                item.Colors.AltTitleNormal = theme.Muted;
                item.Colors.AltTitleHovered = theme.AccentText;
                item.Colors.AltTitleDisabled = theme.Muted;
                item.Colors.BackgroundNormal = theme.Background;
                item.Colors.BackgroundHovered = theme.Accent;
                item.Colors.BackgroundDisabled = theme.Slot;
                item.Colors.ArrowsNormal = theme.Accent;
                item.Colors.ArrowsHovered = theme.AccentText;
                item.Colors.ArrowsDisabled = theme.Muted;
                item.Colors.BadgeLeftNormal = theme.Accent;
                item.Colors.BadgeLeftHovered = theme.AccentText;
                item.Colors.BadgeLeftDisabled = theme.Muted;
                item.Colors.BadgeRightNormal = theme.Accent;
                item.Colors.BadgeRightHovered = theme.AccentText;
                item.Colors.BadgeRightDisabled = theme.Muted;
            }
            catch { }
        }

        /// <summary>
        /// Adds a guarded action row: exceptions go to onError, never to SHVDN.
        /// </summary>
        public static NativeItem AddAction(
            NativeMenu menu, string title, Action action, Action<Exception> onError, MenuTheme theme = null)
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
            ApplyTheme(item, theme);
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
