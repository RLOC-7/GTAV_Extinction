namespace Extinction.World
{
    public static class HelicopterPolicy
    {
        public static bool IsCrashed(bool exists, bool dead, bool driveable, float health)
        {
            if (!exists) return false;
            if (dead) return true;
            if (!driveable) return true;
            return health <= 0f;
        }

        public static bool WreckExpired(long nowMs, long crashMs, long wreckLifeMs)
        {
            return crashMs > 0 && Core.GameClock.ElapsedMs(nowMs, crashMs) >= wreckLifeMs;
        }

        public static int ClampGuards(int count)
        {
            if (count < 0) return 0;
            if (count > 6) return 6;
            return count;
        }

        public static int ClampNonNegative(int value)
        {
            return value < 0 ? 0 : value;
        }
    }
}
