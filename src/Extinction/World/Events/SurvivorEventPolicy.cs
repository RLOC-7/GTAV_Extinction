using System.Collections.Generic;

namespace Extinction.World.Events
{
    /// <summary>
    /// Pure rules for the SurvivorEventController: decides whether a spawn
    /// attempt may happen based on elapsed time and chance, and whether an
    /// event type is allowed to run concurrently.
    /// </summary>
    public static class SurvivorEventPolicy
    {
        /// <summary>
        /// Whether a spawn attempt should occur now. Based on elapsed seconds
        /// since the last attempt and the configured chance.
        /// </summary>
        public static bool ShouldAttemptSpawn(int intervalSeconds, float spawnChance, long nowMs, long lastAttemptMs)
        {
            if (intervalSeconds <= 0) return false;
            if (spawnChance <= 0f) return false;
            if (nowMs - lastAttemptMs < intervalSeconds * 1000L) return false;
            return true;
        }

        /// <summary>
        /// Whether the random roll passes the spawn chance.
        /// </summary>
        public static bool RollSpawn(float spawnChance, double roll)
        {
            if (spawnChance <= 0f) return false;
            if (spawnChance >= 1f) return true;
            return roll < spawnChance;
        }

        /// <summary>
        /// Whether an event type is allowed to run (not disabled by config).
        /// </summary>
        public static bool IsTypeAllowed(SurvivorEventType type, bool allowFriendly, bool allowHostile, bool allowMerryweather)
        {
            switch (type)
            {
                case SurvivorEventType.Friendly:
                    return allowFriendly;
                case SurvivorEventType.Hostile:
                    return allowHostile;
                case SurvivorEventType.Merryweather:
                    return allowMerryweather;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Whether a type is already active (one of each type at a time).
        /// </summary>
        public static bool IsTypeActive(SurvivorEventType type, IReadOnlyList<SurvivorEventType> activeTypes)
        {
            if (activeTypes == null) return false;
            foreach (var t in activeTypes)
            {
                if (t == type) return true;
            }
            return false;
        }

        /// <summary>
        /// Picks a random event type from the allowed ones.
        /// </summary>
        public static SurvivorEventType PickType(double roll, bool allowFriendly, bool allowHostile, bool allowMerryweather)
        {
            var allowed = new List<SurvivorEventType>();
            if (allowFriendly) allowed.Add(SurvivorEventType.Friendly);
            if (allowHostile) allowed.Add(SurvivorEventType.Hostile);
            if (allowMerryweather) allowed.Add(SurvivorEventType.Merryweather);
            if (allowed.Count == 0) return SurvivorEventType.None;

            int index = (int)(roll * allowed.Count);
            if (index >= allowed.Count) index = allowed.Count - 1;
            return allowed[index];
        }
    }

    /// <summary>Type of survivor event.</summary>
    public enum SurvivorEventType
    {
        None,
        Friendly,
        Hostile,
        Merryweather,
    }
}
