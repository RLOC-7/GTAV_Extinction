using System;
using System.Drawing;
using GTA.UI;

namespace Extinction.UI
{
    /// <summary>
    /// Thin SHVDN adapter drawing the shared menu chrome: translucent panel,
    /// neutral accent line, title, optional subtitle and footer hint. Every draw
    /// is best-effort so a UI failure never breaks gameplay.
    /// </summary>
    public static class MenuChrome
    {
        /// <summary>
        /// Draws a full panel. Empty/null subtitle and footer are skipped.
        /// </summary>
        public static void DrawPanel(
            MenuTheme theme,
            RectangleF panel,
            string title,
            string subtitle,
            string footer)
        {
            if (theme == null)
            {
                return;
            }

            float scale = theme.Scale;

            try
            {
                new ContainerElement(new PointF(panel.X, panel.Y), new SizeF(panel.Width, panel.Height), theme.Background).Draw();
            }
            catch { }

            try
            {
                new ContainerElement(
                    new PointF(panel.X, panel.Y),
                    new SizeF(panel.Width, 5f * scale),
                    theme.Accent).Draw();
            }
            catch { }

            if (!string.IsNullOrEmpty(title))
            {
                DrawText(title, panel.X + 25f * scale, panel.Y + 20f * scale, 0.65f * scale, theme.Text, Alignment.Left);
            }

            if (!string.IsNullOrEmpty(subtitle))
            {
                DrawText(subtitle, panel.X + panel.Width - 25f * scale, panel.Y + 15f * scale, 0.32f * scale, theme.Text, Alignment.Right);
            }

            if (!string.IsNullOrEmpty(footer))
            {
                DrawText(footer, panel.X + panel.Width / 2f, panel.Y + panel.Height - 30f * scale, 0.25f * scale, theme.Muted, Alignment.Center);
            }
        }

        /// <summary>
        /// Full-width highlight bar behind a selected list row (M-menu style).
        /// </summary>
        public static void DrawRowHighlight(MenuTheme theme, float x, float y, float width, float height)
        {
            if (theme == null)
            {
                return;
            }

            try
            {
                new ContainerElement(new PointF(x, y), new SizeF(width, height), theme.Selection).Draw();
            }
            catch { }
        }

        /// <summary>Draws a compact panel with the shared background and accent.</summary>
        public static void DrawCompactPanel(MenuTheme theme, RectangleF panel)
        {
            if (theme == null) return;

            try
            {
                new ContainerElement(new PointF(panel.X, panel.Y), new SizeF(panel.Width, panel.Height), theme.Background).Draw();
            }
            catch { }

            try
            {
                new ContainerElement(
                    new PointF(panel.X, panel.Y),
                    new SizeF(panel.Width, 3f * theme.Scale),
                    theme.Accent).Draw();
            }
            catch { }
        }

        /// <summary>Draws a centered action prompt using the shared compact-panel style.</summary>
        public static void DrawPrompt(MenuTheme theme, string text, PointF textPosition, float textScale)
        {
            if (theme == null || string.IsNullOrEmpty(text)) return;

            float scale = theme.Scale;
            float width = Math.Max(150f * scale, text.Length * 8f * scale + 28f * scale);
            float height = 34f * scale;
            var panel = new RectangleF(
                textPosition.X - width / 2f,
                textPosition.Y - 5f * scale,
                width,
                height);
            DrawCompactPanel(theme, panel);

            try
            {
                new TextElement(
                    text,
                    textPosition,
                    textScale * scale,
                    theme.Text,
                    GTA.UI.Font.ChaletLondon,
                    Alignment.Center,
                    true,
                    true).Draw();
            }
            catch { }
        }

        private static void DrawText(string text, float x, float y, float textScale, Color color, Alignment alignment)
        {
            try
            {
                new TextElement(text, new PointF(x, y), textScale, color, GTA.UI.Font.ChaletLondon, alignment, false, true).Draw();
            }
            catch { }
        }
    }
}
