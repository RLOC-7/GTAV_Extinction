using System;
using System.Collections.Generic;

namespace Extinction.UI
{
    /// <summary>
    /// Pure visibility protocol shared by the LemonUI menus (F9 admin,
    /// F10 system): exactly one menu visible, the parent hides while a
    /// submenu is open and restores when the last submenu closes. The
    /// adapters (which own the real LemonUI objects) apply visibility and
    /// gate external hide-alls through their own suppress flag; they also
    /// re-sync via <see cref="HideAll"/> when LemonUI reports nothing open
    /// (e.g. dismissed with an unwired key), so the state can never drift.
    /// </summary>
    public sealed class MenuShellState
    {
        private readonly HashSet<string> _openSubmenus =
            new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Whether the root menu should be visible.</summary>
        public bool MainVisible { get; private set; }

        /// <summary>True when anything should be visible.</summary>
        public bool IsOpen => MainVisible || _openSubmenus.Count > 0;

        /// <summary>Ids of currently open submenus (for diagnostics).</summary>
        public IReadOnlyCollection<string> OpenSubmenus => _openSubmenus;

        /// <summary>Shows the root menu (e.g. toggle from closed).</summary>
        public void ShowMain()
        {
            MainVisible = true;
        }

        /// <summary>
        /// Toggles the whole session: hides everything when open, shows the
        /// root menu when closed.
        /// </summary>
        public void Toggle()
        {
            if (IsOpen) HideAll();
            else MainVisible = true;
        }

        /// <summary>Hides everything (toggle-off, close, opening another menu).</summary>
        public void HideAll()
        {
            MainVisible = false;
            _openSubmenus.Clear();
        }

        /// <summary>Closes the whole session.</summary>
        public void Close() => HideAll();

        /// <summary>Records an opened submenu; hides the root while it is up.</summary>
        public void SubmenuShown(string id)
        {
            if (string.IsNullOrEmpty(id)) return;
            _openSubmenus.Add(id);
            MainVisible = false;
        }

        /// <summary>
        /// Records a closed submenu. Returns true when the root menu should
        /// be restored (no other submenu still open).
        /// </summary>
        public bool SubmenuClosed(string id)
        {
            if (!string.IsNullOrEmpty(id)) _openSubmenus.Remove(id);
            if (_openSubmenus.Count == 0)
            {
                MainVisible = true;
                return true;
            }
            return false;
        }
    }
}
