namespace Extinction.World
{
    public enum WorldEventType
    {
        SupplyDrop = 0,
        Outbreak = 1,
        Convoy = 2,
        Helicopter = 3,
        Looters = 4,
        Rescue = 5,
        Raiders = 6
    }

    public struct EventStatus
    {
        public WorldEventType Type;
        public bool Enabled;
        public int ActiveCount;
        public long CooldownLeftMs;
    }

    public static class EventPolicy
    {
        public static bool ShouldTrigger(long nowMs, long lastMs, long cooldownMs, double roll, double chance)
        {
            if (chance <= 0) return false;
            if (roll < 0 || roll >= chance) return false;
            if (lastMs > 0 && !Core.GameClock.HasElapsed(nowMs, lastMs, cooldownMs)) return false;
            return true;
        }

        public static bool IsExpired(long nowMs, long expireMs)
        {
            return expireMs > 0 && Core.GameClock.HasElapsed(nowMs, expireMs, 0);
        }
    }
}
