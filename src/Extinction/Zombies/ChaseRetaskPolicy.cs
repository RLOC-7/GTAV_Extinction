using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// Pure rule deciding when a chasing zombie may re-issue its navigation
    /// task. Re-issuing the nav-mesh follow on every tick makes GTA ped tasks
    /// thrash and can stall the zombie entirely, so the adapter only re-paths
    /// when the player moved far enough or enough time elapsed since the last
    /// order. Fully deterministic and unit-testable.
    /// </summary>
    public static class ChaseRetaskPolicy
    {
        /// <summary>
        /// Whether a chase navigation command should be issued right now.
        /// A fresh chase (no previous task) always re-paths.
        /// </summary>
        /// <param name="nowMs">Current game clock.</param>
        /// <param name="lastTaskMs">Clock of the last issued chase command.</param>
        /// <param name="movedDistance">How far the target has drifted since the last command (meters).</param>
        /// <param name="retaskDistance">Distance threshold that forces a re-path (meters).</param>
        /// <param name="retaskIntervalMs">Time threshold that forces a re-path (ms).</param>
        public static bool ShouldRetask(
            long nowMs,
            long lastTaskMs,
            float movedDistance,
            float retaskDistance,
            long retaskIntervalMs)
        {
            return ShouldRetask(nowMs, lastTaskMs, lastTaskMs != 0, movedDistance, retaskDistance, retaskIntervalMs);
        }

        public static bool ShouldRetask(
            long nowMs,
            long lastTaskMs,
            bool hasPreviousTask,
            float movedDistance,
            float retaskDistance,
            long retaskIntervalMs)
        {
            if (!hasPreviousTask)
            {
                return true;
            }

            if (GameClock.ElapsedMs(nowMs, lastTaskMs) >= retaskIntervalMs)
            {
                return true;
            }

            return movedDistance >= retaskDistance;
        }
    }
}