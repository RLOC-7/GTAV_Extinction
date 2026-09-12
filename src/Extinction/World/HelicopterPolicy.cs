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
            return crashMs > 0 && nowMs >= crashMs + wreckLifeMs;
        }
    }
}
