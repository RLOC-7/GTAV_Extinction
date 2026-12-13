using Extinction.Core;

namespace Extinction.Zombies.Infection
{
    /// <summary>
    /// Pure rules for the ambient seeding fallback. When a conversion sweep
    /// finds no civilian ped to turn (sparse map areas, low ambient density),
    /// the infection "seeds" brand-new zombies through the spawn ring so the
    /// world is never stuck empty. Kept apart from the game adapter so the
    /// trigger is unit-testable.
    /// </summary>
    public static class InfectionSeedPolicy
    {
        /// <summary>
        /// Whether the infection may spawn fresh zombies on this sweep.
        /// Requires the feature and seeding to be enabled, headroom below the
        /// population target, and the seed cadence to have elapsed.
        /// </summary>
        public static bool ShouldSeed(
            InfectionConfig config,
            int zombieCount,
            int targetPopulation,
            long nowMs,
            long lastSeedMs)
        {
            if (config == null || !config.Enabled || !config.SeedEnabled)
            {
                return false;
            }

            if (zombieCount >= targetPopulation)
            {
                return false;
            }

            return GameClock.ElapsedMs(nowMs, lastSeedMs) >= config.SeedIntervalMs;
        }
    }
}