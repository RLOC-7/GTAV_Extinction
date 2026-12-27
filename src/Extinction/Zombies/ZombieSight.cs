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
        /// <param name="targetDistance">3D distance to the target.</param>
        /// <param name="targetDeltaZ">Absolute vertical difference to the target.</param>
        /// <param name="hasClearLineOfSight">Whether there is a clear sight line.</param>
        /// <param name="config">Zombie AI tuning.</param>
        public static bool CanAcquire(float targetDistance, float targetDeltaZ, bool hasClearLineOfSight, ZombieAIConfig config)
        {
            if (config == null)
            {
                return false;
            }

            if (targetDistance <= config.AcquisitionDistance)
            {
                // Inside acquisition range the zombie "senses" a victim even
                // behind cover, but not if the victim is unreachably high.
                if (targetDeltaZ > config.AcquisitionMaxHeightZ) return false;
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