namespace Extinction.Zombies
{
    /// <summary>How a zombie died, for get-up-again eligibility.</summary>
    public enum KillKind
    {
        Normal = 0,
        Headshot = 1,
        Burning = 2,
        Exploded = 3
    }

    /// <summary>Tuning for get-up-again, read from the [Revive] section.</summary>
    public sealed class ReviveConfig
    {
        public bool Enabled = true;
        public double Chance = 0.35;
        public long DelayMs = 10000;
        public int MaxRevives = 1;
        public float PauseRadiusM = 3f;
    }

    /// <summary>
    /// Pure rules for zombies getting back up after death. Only clean
    /// (non-headshot, non-fire, non-explosion) kills can reanimate, at most
    /// <see cref="ReviveConfig.MaxRevives"/> times each. Unit-tested.
    /// </summary>
    public static class RevivePolicy
    {
        public static bool ShouldRevive(double roll, KillKind kind, int reviveCount, ReviveConfig config)
        {
            if (config == null || !config.Enabled) return false;
            if (kind != KillKind.Normal) return false;
            if (reviveCount < 0 || reviveCount >= config.MaxRevives) return false;
            if (config.Chance <= 0.0) return false;
            if (roll < 0.0 || roll >= 1.0) return false;
            return roll < config.Chance;
        }

        /// <summary>Whether a scheduled revive fires now. Paused while the player is close.</summary>
        public static bool ReviveDue(long nowMs, long reviveAtMs, bool playerNear)
        {
            return ReviveDue(nowMs, reviveAtMs, reviveAtMs != 0, playerNear);
        }

        public static bool ReviveDue(long nowMs, long reviveAtMs, bool hasScheduledRevive, bool playerNear)
        {
            if (!hasScheduledRevive) return false;
            if (playerNear) return false;
            return Core.GameClock.ElapsedMs(nowMs, reviveAtMs) >= 0;
        }

        /// <summary>
        /// Re-arms a revive that became due while paused: stepping out of
        /// range gives a short grace instead of an instant get-up.
        /// </summary>
        public static long RearmAfterPause(long nowMs, long reviveAtMs, bool playerNear, long rearmMs)
        {
            return RearmAfterPause(nowMs, reviveAtMs, reviveAtMs != 0, playerNear, rearmMs);
        }

        public static long RearmAfterPause(
            long nowMs,
            long reviveAtMs,
            bool hasScheduledRevive,
            bool playerNear,
            long rearmMs)
        {
            if (!hasScheduledRevive || rearmMs <= 0) return reviveAtMs;
            if (!playerNear) return reviveAtMs;
            if (Core.GameClock.ElapsedMs(nowMs, reviveAtMs) < 0) return reviveAtMs;
            return nowMs + rearmMs;
        }
    }
}
