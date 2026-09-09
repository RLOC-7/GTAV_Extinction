using System;
using System.Drawing;
using Extinction.Core;

namespace Extinction.UI
{
    /// <summary>
    /// Shared visual identity for every menu (mochila, trader, shelter):
    /// near-black translucent background, neon-green accent, dark slots.
    /// Pure data with no GTA dependency; built from the <c>[Menu]</c>
    /// configuration section so the look is tunable without recompiling.
    /// </summary>
    public sealed class MenuTheme
    {
        /// <summary>Panel background color (alpha from BgOpacity).</summary>
        public Color Background = Color.FromArgb(240, 2, 2, 3);

        /// <summary>Neon accent used for the top line, titles and selection.</summary>
        public Color Accent = Color.FromArgb(255, 0, 255, 102);

        /// <summary>Slot background color (alpha from SlotOpacity).</summary>
        public Color Slot = Color.FromArgb(100, 31, 40, 51);

        /// <summary>Primary text color.</summary>
        public Color Text = Color.FromArgb(255, 240, 240, 240);

        /// <summary>Secondary/hint text color.</summary>
        public Color Muted = Color.FromArgb(255, 180, 180, 180);

        /// <summary>Global UI scale multiplier, clamped to 0.5..2.</summary>
        public float Scale = 1f;

        /// <summary>Default panel size in 1280x720 virtual pixels.</summary>
        public float PanelWidth = 800f;

        /// <summary>Default panel size in 1280x720 virtual pixels.</summary>
        public float PanelHeight = 480f;

        /// <summary>Returns the default theme.</summary>
        public static MenuTheme Default()
        {
            return new MenuTheme();
        }

        /// <summary>
        /// Builds a theme from the <c>[Menu]</c> section, falling back to the
        /// defaults for missing keys.
        /// </summary>
        public static MenuTheme FromConfig(Configuration config)
        {
            var theme = new MenuTheme();
            if (config == null)
            {
                return theme;
            }

            int r = ClampByte(config.GetInt("Menu", "AccentR", theme.Accent.R));
            int g = ClampByte(config.GetInt("Menu", "AccentG", theme.Accent.G));
            int b = ClampByte(config.GetInt("Menu", "AccentB", theme.Accent.B));
            theme.Accent = Color.FromArgb(255, r, g, b);

            int bg = ClampByte(config.GetInt("Menu", "BgOpacity", theme.Background.A));
            theme.Background = Color.FromArgb(bg, 2, 2, 3);

            int slot = ClampByte(config.GetInt("Menu", "SlotOpacity", theme.Slot.A));
            theme.Slot = Color.FromArgb(slot, 31, 40, 51);

            theme.Scale = Math.Max(0.5f, Math.Min(2f, (float)config.GetDouble("Menu", "Scale", theme.Scale)));

            return theme;
        }

        private static int ClampByte(int v)
        {
            return Math.Max(0, Math.Min(255, v));
        }
    }
}
