using System;

namespace Extinction.Zombies
{
    /// <summary>
    /// Pure sneak rules: a quiet target outside the zombie's frontal arc
    /// stays unnoticed until close. Noise (sprinting, shooting, engines)
    /// always gives the target away. Unit-tested.
    /// </summary>
    public static class SneakPolicy
    {
        /// <summary>Compass angle (0-360, 0 = north) from one point to another.</summary>
        public static float AngleTo(double fromX, double fromY, double toX, double toY)
        {
            double rad = Math.Atan2(toX - fromX, toY - fromY);
            double deg = rad * 180.0 / Math.PI;
            if (deg < 0) deg += 360.0;
            return (float)deg;
        }

        /// <summary>Smallest angle (0-180) between facing and bearing.</summary>
        public static float FacingDifference(float facingDeg, float bearingDeg)
        {
            float diff = Math.Abs(facingDeg - bearingDeg) % 360f;
            if (diff > 180f) diff = 360f - diff;
            return diff;
        }

        /// <summary>Whether the target escapes visual acquisition this tick.</summary>
        public static bool IsHidden(float facingDiffDeg, float distance, float sneakArcDeg, float revealDistance, bool targetNoisy)
        {
            if (targetNoisy) return false;
            if (distance <= revealDistance) return false;
            if (sneakArcDeg <= 0f) return false;
            return facingDiffDeg > sneakArcDeg / 2f;
        }
    }
}
