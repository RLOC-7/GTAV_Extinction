using System;
using System.Drawing;
using Extinction.Core;

namespace Extinction.UI
{
    /// <summary>
    /// Shared graphite-and-amber visual identity for menus and HUD overlays.
    /// Pure data with no GTA dependency; built from the <c>[Menu]</c> section.
    /// </summary>
    public sealed class MenuTheme
    {
        public static readonly Color SuccessColor = Color.FromArgb(255, 78, 163, 119);
        public static readonly Color WarningColor = Color.FromArgb(255, 229, 169, 59);
        public static readonly Color DangerColor = Color.FromArgb(255, 220, 88, 83);

        /// <summary>Panel background color (alpha from BgOpacity).</summary>
        public Color Background = Color.FromArgb(245, 19, 22, 28);

        /// <summary>Warm amber accent for focus, actions, and panel details.</summary>
        public Color Accent = Color.FromArgb(255, 229, 169, 59);

        /// <summary>Slot background color (alpha from SlotOpacity).</summary>
        public Color Slot = Color.FromArgb(230, 23, 27, 34);

        /// <summary>Primary text color.</summary>
        public Color Text = Color.FromArgb(255, 237, 240, 244);

        /// <summary>Secondary/hint text color.</summary>
        public Color Muted = Color.FromArgb(255, 143, 153, 168);

        /// <summary>Semantic color used for critical or unavailable states.</summary>
        public Color Danger = DangerColor;

        /// <summary>Text color with strong contrast against the accent.</summary>
        public Color AccentText => RelativeLuminance(Accent) > 0.179 ? Color.Black : Color.White;

        /// <summary>Subtle accent fill used to mark selected rows and cells.</summary>
        public Color Selection => Color.FromArgb(34, Accent.R, Accent.G, Accent.B);

        /// <summary>Accent outline used to make the focused grid cell easy to find.</summary>
        public Color SelectionBorder => Color.FromArgb(210, Accent.R, Accent.G, Accent.B);

        /// <summary>Shared panel and notification scale, clamped to 0.5..2.</summary>
        public float Scale = 0.85f;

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
            theme.Background = Color.FromArgb(bg, theme.Background.R, theme.Background.G, theme.Background.B);

            int slot = ClampByte(config.GetInt("Menu", "SlotOpacity", theme.Slot.A));
            theme.Slot = Color.FromArgb(slot, theme.Slot.R, theme.Slot.G, theme.Slot.B);

            theme.Scale = Math.Max(0.5f, Math.Min(2f, (float)config.GetDouble("Menu", "Scale", theme.Scale)));

            return theme;
        }

        /// <summary>Returns a copy of the color with a clamped alpha channel.</summary>
        public static Color WithOpacity(Color color, int opacity)
        {
            return Color.FromArgb(ClampByte(opacity), color.R, color.G, color.B);
        }

        private static double RelativeLuminance(Color color)
        {
            double r = Linearize(color.R / 255.0);
            double g = Linearize(color.G / 255.0);
            double b = Linearize(color.B / 255.0);
            return 0.2126 * r + 0.7152 * g + 0.0722 * b;
        }

        private static double Linearize(double channel)
        {
            return channel <= 0.04045
                ? channel / 12.92
                : Math.Pow((channel + 0.055) / 1.055, 2.4);
        }

        private static int ClampByte(int v)
        {
            return Math.Max(0, Math.Min(255, v));
        }
    }
}
