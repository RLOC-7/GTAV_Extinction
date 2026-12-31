using System.Drawing;
using Extinction.Zones;

namespace Extinction.Survival
{
    public static class GpsPolicy
    {
        public static string Format(float x, float y, float z, string zone, ZoneThreat threat, bool showZone, bool showThreat, int decimals)
        {
            if (decimals < 0) decimals = 0;
            if (decimals > 1) decimals = 1;
            string fmt = decimals == 0 ? "F0" : "F1";
            string coords = "X: " + x.ToString(fmt) + " Y: " + y.ToString(fmt) + " Z: " + z.ToString(fmt);
            if (!showZone) return coords;
            string name = string.IsNullOrWhiteSpace(zone) ? "Wilderness" : zone.Trim();
            if (showThreat) return coords + " | " + name + " [" + threat + "]";
            return coords + " | " + name;
        }

        /// <summary>Minimap-aligned anchor plus safe-area and user offsets.</summary>
        public static PointF GpsLayout(float scale, float offsetX, float offsetY = 0f, float safeInsetX = 0f, float safeInsetY = 0f)
        {
            // Same X as minimap (20px base) so GPS sits directly above the minimap.
            return new PointF(20f * scale + safeInsetX + offsetX, 496f + safeInsetY + offsetY);
        }

        /// <summary>GPS panel width matching the minimap width (240 base px).</summary>
        public static float GpsWidth(float scale) => HudPolicy.MinimapWidth * scale;
    }
}
