namespace Extinction.Zombies
{
    /// <summary>
    /// Pure rules deciding whether a zombie has a fix on the player this tick.
    /// Inside <see cref="ZombieAIConfig.AcquisitionDistance"/> zombies "sense"
    /// a nearby victim even behind cover; between acquisition and vision range
    /// a clear sight line is required, so breaking line of sight shakes a
    /// distant pursuer. Kept apart from the game adapter so the thresholds are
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

            if (targetDistance <= config.AcquisitionDistance)
            {
                return true;
            }

            if (targetDistance > config.VisionDistance)
            {
                return false;
            }

            return hasClearLineOfSight;
        }
    }
}