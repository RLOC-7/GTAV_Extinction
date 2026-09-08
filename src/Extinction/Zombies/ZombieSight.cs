namespace Extinction.Zombies
{
    /// <summary>
    /// Pure rules deciding whether a zombie has a fix on the player this tick.
    /// Acquisition is proximity-based: zombies "sense" a nearby player even
    /// behind cover, so a clear sight line is not required anywhere inside the
    /// vision envelope. This keeps urban zombies hunting instead of freezing
    /// behind buildings. Kept apart from the game adapter so the thresholds are
    /// unit-testable.
    /// </summary>
    public static class ZombieSight
    {
        /// <summary>
        /// Whether the zombie can acquire the target right now.
        /// </summary>
        public static bool CanAcquire(float targetDistance, bool hasClearLineOfSight, ZombieAIConfig config)
        {
            if (config == null)
            {
                return false;
            }

            return targetDistance <= config.VisionDistance;
        }
    }
}