using Extinction.Core;

namespace Extinction.Zombies
{
    public static class StuckOrbitPolicy
    {
        public static bool ShouldMarkStuck(
            WorldPosition lastProgress,
            WorldPosition current,
            long lastProgressMs,
            long nowMs,
            float stuckDistance,
            long stuckTimeMs)
        {
            if (GameClock.ElapsedMs(nowMs, lastProgressMs) < stuckTimeMs) return false;
            return lastProgress.DistanceTo(current) < stuckDistance;
        }

        public static WorldPosition OrbitPoint(
            WorldPosition anchor,
            WorldPosition target,
            int direction,
            float radius)
        {
            float dx = target.X - anchor.X;
            float dy = target.Y - anchor.Y;
            float len = (float)System.Math.Sqrt(dx * dx + dy * dy);
            if (len < 0.001f) { dx = 1f; dy = 0f; len = 1f; }
            float nx = dx / len;
            float ny = dy / len;
            int dir = direction >= 0 ? 1 : -1;
            return new WorldPosition(
                anchor.X + (-ny) * dir * radius,
                anchor.Y + nx * dir * radius,
                anchor.Z);
        }

        public static bool ShouldGiveUpHeight(float dz, long heightStuckSinceMs, long nowMs, float giveUpZ, long giveUpMs)
        {
            return ShouldGiveUpHeight(dz, heightStuckSinceMs, nowMs, giveUpZ, giveUpMs, heightStuckSinceMs != 0);
        }

        public static bool ShouldGiveUpHeight(
            float dz,
            long heightStuckSinceMs,
            long nowMs,
            float giveUpZ,
            long giveUpMs,
            bool hasStuckTimer)
        {
            if (System.Math.Abs(dz) < giveUpZ) return false;
            if (!hasStuckTimer) return false;
            return GameClock.ElapsedMs(nowMs, heightStuckSinceMs) >= giveUpMs;
        }
    }
}
