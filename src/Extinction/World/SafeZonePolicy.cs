using Extinction.Core;

namespace Extinction.Zones
{
    public static class SafeZonePolicy
    {
        public const float DefaultTentRadius = 100f;
        public const float MinTentRadius = 20f;
        public const float MaxTentRadius = 300f;

        public static float ClampTentRadius(double raw)
        {
            if (raw < MinTentRadius) return MinTentRadius;
            if (raw > MaxTentRadius) return MaxTentRadius;
            return (float)raw;
        }

        public static bool IsInTentRadius(WorldPosition tentPos, bool hasShelter, WorldPosition pos, float radius)
        {
            if (!hasShelter || radius <= 0) return false;
            return tentPos.DistanceTo(pos) < radius;
        }
    }
}
