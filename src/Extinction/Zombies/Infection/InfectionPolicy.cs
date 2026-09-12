using System;

namespace Extinction.Zombies.Infection
{
    /// <summary>
    /// Pure rules deciding how the infection progresses on each sweep. Keeps
    /// the conversion budget and per-ped eligibility testable without a game
    /// API; the adapter feeds the runtime facts (screened pool, current zombie
    /// count) and performs the actual world conversion.
    /// </summary>
    public static class InfectionPolicy
    {
        /// <summary>
        /// How many peds may be converted in a single sweep. Bounded by the
        /// configured per-tick cap, a fraction of the screened pool and the
        /// remaining global zombie headroom so a full world never overflows.
        /// </summary>
        public static int ConversionBudget(InfectionConfig config, int screenedCount, int globalCount, int maxGlobal)
        {
            if (config == null || !config.Enabled || screenedCount <= 0)
            {
                return 0;
            }

            if (globalCount >= maxGlobal)
            {
                return 0;
            }

            var byFraction = (int)Math.Floor(config.MaxConvertFraction * screenedCount);
            var headroom = maxGlobal - globalCount;

            return Math.Max(0, Math.Min(byFraction, Math.Min(config.MaxConvertsPerTick, headroom)));
        }

        /// <summary>Whether a single candidate sits within the conversion band around the player.</summary>
        public static bool IsEligible(InfectionConfig config, float distanceFromPlayer)
        {
            if (config == null || !config.Enabled)
            {
                return false;
            }

            return distanceFromPlayer >= config.MinSpawnDistance
                && distanceFromPlayer <= config.Radius;
        }

        /// <summary>Whether a per-ped chance roll (0..1) succeeds.</summary>
        public static bool RollSucceeds(InfectionConfig config, double roll)
        {
            return config != null && config.ChancePerCandidate > 0 && roll < config.ChancePerCandidate;
        }

        /// <summary>
        /// Ped density applied on a frame: zeroed while total infection owns
        /// the world, otherwise the configured boost multiplier.
        /// </summary>
        public static float EffectivePedDensity(InfectionConfig config)
        {
            if (config == null || !config.Enabled)
            {
                return 1f;
            }

            return config.TotalInfection ? 0f : config.PedDensityMultiplier;
        }

        /// <summary>
        /// Whether a traffic vehicle must go: it has a driver that is neither
        /// the player nor a mission-critical ped.
        /// </summary>
        public static bool ShouldDeleteTrafficVehicle(
            InfectionConfig config,
            bool driverExists,
            bool driverIsPlayer,
            bool driverIsMissionEntity)
        {
            if (config == null)
            {
                return false;
            }

            return ShouldDeleteTrafficVehicle(
                config.Enabled, config.TotalInfection, config.DeleteTrafficVehicles,
                driverExists, driverIsPlayer, driverIsMissionEntity);
        }

        /// <summary>Primitive overload so the apocalypse profile decides without the infection config.</summary>
        public static bool ShouldDeleteTrafficVehicle(
            bool featureEnabled,
            bool totalInfection,
            bool deleteTraffic,
            bool driverExists,
            bool driverIsPlayer,
            bool driverIsMissionEntity)
        {
            if (!featureEnabled || !totalInfection || !deleteTraffic)
            {
                return false;
            }

            return driverExists && !driverIsPlayer && !driverIsMissionEntity;
        }

        /// <summary>Whether the cop cleanup pass runs on this frame.</summary>
        public static bool ShouldClearCops(InfectionConfig config)
        {
            if (config == null)
            {
                return false;
            }

            return ShouldClearCops(config.Enabled, config.TotalInfection, config.ClearCops);
        }

        /// <summary>Primitive overload so the apocalypse profile decides without the infection config.</summary>
        public static bool ShouldClearCops(bool featureEnabled, bool totalInfection, bool clearCops)
        {
            return featureEnabled && totalInfection && clearCops;
        }

        /// <summary>
        /// Whether an eligible civilian that was not converted must be removed
        /// so the world holds only the infected.
        /// </summary>
        public static bool ShouldDeleteSurvivor(InfectionConfig config, bool eligible, bool converted)
        {
            if (config == null || !config.Enabled || !config.TotalInfection)
            {
                return false;
            }

            return eligible && !converted;
        }

        /// <summary>
        /// Whether a bitten ped turns: the feature and the bite rule are on,
        /// the victim is a living on-foot civilian at or below the health
        /// threshold, and the world has headroom for one more zombie.
        /// </summary>
        public static bool ShouldBiteTurn(
            InfectionConfig config,
            float victimHealthFraction,
            bool victimIsPlayer,
            bool victimConverted,
            bool victimIsMissionEntity,
            bool victimInVehicle,
            bool hasHeadroom)
        {
            if (config == null)
            {
                return false;
            }

            return ShouldBiteTurn(
                config.Enabled,
                config.BiteTurnEnabled,
                config.BiteTurnThreshold,
                victimHealthFraction,
                victimIsPlayer,
                victimConverted,
                victimIsMissionEntity,
                victimInVehicle,
                hasHeadroom);
        }

        /// <summary>Primitive overload so game adapters can decide without exposing the config object.</summary>
        public static bool ShouldBiteTurn(
            bool featureEnabled,
            bool biteEnabled,
            float threshold,
            float victimHealthFraction,
            bool victimIsPlayer,
            bool victimConverted,
            bool victimIsMissionEntity,
            bool victimInVehicle,
            bool hasHeadroom)
        {
            if (!featureEnabled || !biteEnabled)
            {
                return false;
            }

            if (victimIsPlayer || victimConverted || victimIsMissionEntity || victimInVehicle || !hasHeadroom)
            {
                return false;
            }

            return victimHealthFraction <= threshold;
        }
    }
}