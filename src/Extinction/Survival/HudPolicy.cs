using System;
using System.Drawing;
using Extinction.UI;

namespace Extinction.Survival
{
    public static class HudPolicy
    {
        public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        public static Color BarColor(double fraction)
        {
            fraction = Clamp01(fraction);
            if (fraction > 0.5) return MenuTheme.SuccessColor;
            if (fraction > 0.25) return MenuTheme.WarningColor;
            return MenuTheme.DangerColor;
        }

        public static Color FatigueBarColor(double fatigueFraction)
        {
            fatigueFraction = Clamp01(fatigueFraction);
            if (fatigueFraction < 0.5) return MenuTheme.SuccessColor;
            if (fatigueFraction < 0.75) return MenuTheme.WarningColor;
            return MenuTheme.DangerColor;
        }

        public static double StaminaFraction(double fatigue)
        {
            return Clamp01((100.0 - fatigue) / 100.0);
        }

        public static bool IsStaminaCritical(double fatigue)
        {
            return (100.0 - fatigue) <= 25.0;
        }

        /// <summary>Icon tint based on fraction: green (>.66), yellow (>.33), red.</summary>
        public static Color IconTint(double fraction)
        {
            fraction = Clamp01(fraction);
            if (fraction > 0.66) return MenuTheme.SuccessColor;
            if (fraction > 0.33) return MenuTheme.WarningColor;
            return MenuTheme.DangerColor;
        }

        public static bool ShouldBlink(long nowMs, int intervalMs = 500)
        {
            return (nowMs / intervalMs) % 2 == 0;
        }

        public static string BarLabel(string name, double value, bool showValues, bool isCritical, string criticalWord, long nowMs)
        {
            if (isCritical) return ShouldBlink(nowMs) ? criticalWord : string.Empty;
            if (showValues) return $"{name} {(int)Math.Round(value)}";
            return name;
        }

        public static bool ShouldUseIconOnlyTextFallback(bool iconsEnabled, bool iconsLoaded, string iconMode)
        {
            return !iconsEnabled || !iconsLoaded || string.IsNullOrEmpty(iconMode)
                || string.Equals(iconMode, "None", StringComparison.OrdinalIgnoreCase);
        }

        public static float FillWidth(float totalWidth, double fraction)
        {
            return (float)(totalWidth * Clamp01(fraction));
        }

        public static float FillHeight(float totalHeight, double fraction)
        {
            return (float)(totalHeight * Clamp01(fraction));
        }

        public struct BarGeometry
        {
            public float X;
            public float Y;
            public float Width;
            public float Height;
            public float LabelX;
            public float LabelY;
            public float IconX;
            public float IconY;
        }

        /// <summary>Icons in the bottom-right row (HP/Food/Water/Blood/Fatigue/Vest).</summary>
        public const int IconCount = 6;

        /// <summary>Minimap width in base UI pixels (fuel bar matches it).</summary>
        public const float MinimapWidth = 240f;

        public static PointF SafeZoneInsets(float screenWidth, float screenHeight, float safeZoneSize)
        {
            if (float.IsNaN(screenWidth) || float.IsInfinity(screenWidth) || screenWidth <= 0f) screenWidth = 1280f;
            if (float.IsNaN(screenHeight) || float.IsInfinity(screenHeight) || screenHeight <= 0f) screenHeight = 720f;
            if (float.IsNaN(safeZoneSize) || float.IsInfinity(safeZoneSize)) safeZoneSize = 1f;
            safeZoneSize = Math.Max(0.9f, Math.Min(1f, safeZoneSize));
            float margin = (1f - safeZoneSize) / 2f;
            return new PointF(screenWidth * margin, screenHeight * margin);
        }

        public static float IconOnlyRightStartX(float scale, float offsetX, float screenWidth = 1280f, float safeInsetX = 0f)
        {
            float iconSize = 32f * scale;
            float gap = 6f * scale;
            float totalW = IconCount * iconSize + (IconCount - 1) * gap;
            return screenWidth - totalW - 20f * scale - safeInsetX + offsetX;
        }

        /// <summary>
        /// Fuel bar under the minimap (bottom-left), as wide as the map
        /// with a small gap. Bottom-anchored so it never leaves the canvas;
        /// follows the shared OffsetX/Y (F10 moves it too).
        /// </summary>
        public static BarGeometry FuelBarLayout(
            float scale,
            float offsetX,
            float offsetY,
            string layout,
            float screenHeight = 720f,
            float safeInsetX = 0f,
            float safeInsetY = 0f)
        {
            var empty = new BarGeometry();
            if (layout != "IconOnlyRight") return empty;
            float w = MinimapWidth * scale;
            float h = 6f * scale;
            float x = 20f * scale + safeInsetX + offsetX;
            float y = screenHeight - 8f * scale - h - safeInsetY + offsetY;
            return new BarGeometry
            {
                X = x,
                Y = y,
                Width = w,
                Height = h,
                LabelX = x + w / 2f,
                LabelY = y + h / 2f,
                IconX = x,
                IconY = y
            };
        }

        public static BarGeometry BadgeLayout(
            int slot,
            float scale,
            float offsetX,
            float offsetY,
            string layout,
            float screenWidth = 1280f,
            float screenHeight = 720f,
            float safeInsetX = 0f,
            float safeInsetY = 0f)
        {
            float iconSize = 32f * scale;
            float gap = 6f * scale;
            float badgeSize = 20f * scale;
            float y = screenHeight - 48f * scale - safeInsetY - iconSize - gap - slot * (badgeSize + 6f * scale) + offsetY;
            float x = IconOnlyRightStartX(scale, offsetX, screenWidth, safeInsetX);

            return new BarGeometry
            {
                X = x,
                Y = y,
                Width = badgeSize,
                Height = badgeSize,
                IconX = x + badgeSize / 2f,
                IconY = y + badgeSize / 2f,
                LabelX = x + badgeSize / 2f,
                LabelY = y + badgeSize - 2f * scale
            };
        }

        public static BarGeometry HudLayout(
            int index,
            float scale,
            float offsetX,
            float offsetY,
            string layout,
            float screenWidth = 1280f,
            float screenHeight = 720f,
            float safeInsetX = 0f,
            float safeInsetY = 0f)
        {
            if (layout == "IconOnlyRight")
            {
                // Horizontal row in bottom-right corner, icons only
                float iconSize = 32f * scale;
                float gap = 6f * scale;
                float totalW = IconCount * iconSize + (IconCount - 1) * gap;
                float startX = screenWidth - totalW - 20f * scale - safeInsetX + offsetX;
                float y = screenHeight - 48f * scale - safeInsetY + offsetY;
                float x = startX + index * (iconSize + gap);

                return new BarGeometry
                {
                    X = x,
                    Y = y,
                    Width = iconSize,
                    Height = iconSize,
                    IconX = x + iconSize / 2f,
                    IconY = y + iconSize / 2f,
                    LabelX = x + iconSize / 2f,
                    LabelY = y + iconSize - 2f * scale // Text inside bottom of icon, not below
                };
            }
            else if (layout == "VerticalLeft")
            {
                // Vertical stack on the left side of screen (legacy)
                float barW = 10f * scale;
                float barH = 120f * scale;
                float gap = 8f * scale;
                float x = 40f * scale + safeInsetX + offsetX;
                float startY = screenHeight - 48f * scale - safeInsetY + offsetY;
                float y = startY - index * (barH + gap);

                return new BarGeometry
                {
                    X = x,
                    Y = y,
                    Width = barW,
                    Height = barH,
                    LabelX = x + barW / 2f,
                    LabelY = y + barH + 14f * scale,
                    IconX = x + barW / 2f,
                    IconY = y - 18f * scale
                };
            }
            else
            {
                // Horizontal center (legacy)
                float barW = 120f * scale;
                float barH = 12f * scale;
                float gap = 8f * scale;
                float y = screenHeight - 48f * scale - safeInsetY + offsetY;
                float totalW = IconCount * barW + (IconCount - 1) * gap;
                float startX = (screenWidth - totalW) / 2f + offsetX;
                float x = startX + index * (barW + gap);

                return new BarGeometry
                {
                    X = x,
                    Y = y,
                    Width = barW,
                    Height = barH,
                    LabelX = x + barW / 2f,
                    LabelY = y - 14f * scale,
                    IconX = x - 18f * scale,
                    IconY = y + barH / 2f - 8f * scale
                };
            }
        }
    }
}
