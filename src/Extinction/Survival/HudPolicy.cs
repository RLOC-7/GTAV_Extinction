using System;
using System.Drawing;

namespace Extinction.Survival
{
    public static class HudPolicy
    {
        public static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

        public static Color BarColor(double fraction)
        {
            fraction = Clamp01(fraction);
            if (fraction > 0.5) return Color.FromArgb(255, 60, 200, 80);
            if (fraction > 0.25) return Color.FromArgb(255, 230, 200, 40);
            return Color.FromArgb(255, 220, 50, 50);
        }

        public static Color FatigueBarColor(double fatigueFraction)
        {
            fatigueFraction = Clamp01(fatigueFraction);
            if (fatigueFraction < 0.5) return Color.FromArgb(255, 60, 200, 80);
            if (fatigueFraction < 0.75) return Color.FromArgb(255, 230, 200, 40);
            return Color.FromArgb(255, 220, 50, 50);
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
            if (fraction > 0.66) return Color.FromArgb(255, 60, 200, 80);
            if (fraction > 0.33) return Color.FromArgb(255, 230, 200, 40);
            return Color.FromArgb(255, 220, 50, 50);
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

        public static float IconOnlyRightStartX(float scale, float offsetX)
        {
            float iconSize = 32f * scale;
            float gap = 6f * scale;
            float totalW = 5 * iconSize + 4 * gap;
            return 1280f - totalW - 20f * scale + offsetX;
        }

        public static BarGeometry BadgeLayout(int slot, float scale, float offsetX, float offsetY, string layout)
        {
            float iconSize = 32f * scale;
            float gap = 6f * scale;
            float badgeSize = 20f * scale;
            float y = 720f - 48f * scale - iconSize - gap - slot * (badgeSize + 4f * scale) + offsetY;
            float x = IconOnlyRightStartX(scale, offsetX);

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

        public static BarGeometry HudLayout(int index, float scale, float offsetX, float offsetY, string layout)
        {
            if (layout == "IconOnlyRight")
            {
                // Horizontal row in bottom-right corner, icons only
                float iconSize = 32f * scale;
                float gap = 6f * scale;
                float totalW = 5 * iconSize + 4 * gap;
                float startX = 1280f - totalW - 20f * scale + offsetX;
                float y = 720f - 48f * scale + offsetY; // Moved up 8px for text margin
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
                float x = 40f * scale + offsetX;
                float startY = 672f + offsetY;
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
                float y = 672f + offsetY;
                float totalW = 5 * barW + 4 * gap;
                float startX = (1280f - totalW) / 2f + offsetX;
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
