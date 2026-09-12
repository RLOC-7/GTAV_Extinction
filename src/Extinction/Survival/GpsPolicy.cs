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

        public static PointF GpsLayout(float scale, float offsetX, float offsetY)
        {
            return new PointF(16f * scale + offsetX, 496f * scale + offsetY);
        }
    }
}
