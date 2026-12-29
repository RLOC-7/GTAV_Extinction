using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// Pure rules that decide whether a candidate spawn position is acceptable.
    /// Keeps the spawn logic testable; the adapter performs the actual world
    /// probing (ground, line of sight) before calling it.
    /// </summary>
    public static class ZombieSpawnerPolicy
    {
        /// <summary>
        /// Evaluates a candidate position against population limits and distance
        /// rules. A candidate inside the player's line of sight is rejected so
        /// zombies never pop into view.
        /// </summary>
        public static bool CanSpawnAt(
            ZombieSpawnerConfig config,
            int globalCount,
            int localCount,
            WorldPosition playerPosition,
            WorldPosition candidate,
            bool hasLineOfSight,
            bool allowInView = false)
        {
            if (config == null)
            {
                return false;
            }

            if (globalCount >= config.MaxGlobal)
            {
                return false;
            }

            if (localCount >= config.MaxLocal)
            {
                return false;
            }

            var distance = playerPosition.DistanceTo(candidate);
            if (distance < config.MinSpawnDistance)
            {
                return false;
            }

            if (distance > config.MaxSpawnDistance)
            {
                return false;
            }

            if (hasLineOfSight && !allowInView)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Whether a candidate is acceptable under proximity boost rules.
        /// Proximity boost relaxes the minimum spawn distance so zombies can
        /// appear closer to the player when the nearby population is low.
        /// Line-of-sight rejection still applies unless <paramref name="allowInView"/>
        /// is set.
        /// </summary>
        public static bool CanSpawnWithProximityBoost(
            ZombieSpawnerConfig config,
            int globalCount,
            int localCount,
            WorldPosition playerPosition,
            WorldPosition candidate,
            bool hasLineOfSight,
            bool allowInView = false)
        {
            if (config == null)
            {
                return false;
            }

            if (globalCount >= config.MaxGlobal)
            {
                return false;
            }

            if (localCount >= config.MaxLocal)
            {
                return false;
            }

            var distance = playerPosition.DistanceTo(candidate);
            if (distance < config.ProximityMinSpawnDistanceM)
            {
                return false;
            }

            if (distance > config.MaxSpawnDistance)
            {
                return false;
            }

            if (hasLineOfSight && !allowInView)
            {
                return false;
            }

            return true;
        }
    }
}