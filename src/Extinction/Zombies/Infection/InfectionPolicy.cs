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

        /// <summary>
        /// Re-clamps a density/difficulty-scaled budget to the per-tick cap
        /// and live headroom. Scaling must never exceed either.
        /// </summary>
        public static int ClampBudget(InfectionConfig config, int budget, int headroom)
        {
            if (config == null) return 0;
            if (budget <= 0 || headroom <= 0) return 0;
            return Math.Min(budget, Math.Min(config.MaxConvertsPerTick, headroom));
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
            return RollSucceeds(config, roll, false);
        }

        /// <summary>Whether a per-ped chance roll succeeds, with the night multiplier applied.</summary>
        public static bool RollSucceeds(InfectionConfig config, double roll, bool isNight)
        {
            if (config == null) return false;
            double chance = config.ChancePerCandidate;
            if (isNight)
            {
                double mult = config.NightConvertMult < 0.0 ? 0.0 : config.NightConvertMult;
                chance = Math.Min(1.0, chance * mult);
            }
            return chance > 0 && roll < chance;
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
        /// Vehicle density applied on a frame. Total infection suppresses
        /// ambient traffic; otherwise the native density remains untouched.
        /// </summary>
        public static float EffectiveVehicleDensity(InfectionConfig config)
        {
            if (config == null || !config.Enabled)
            {
                return 1f;
            }

            return config.TotalInfection ? 0f : 1f;
        }

        /// <summary>
        /// Deletes a vehicle only when its visibility check succeeded and it
        /// is confirmed to be outside the player's view.
        /// </summary>
        public static bool ShouldDeleteOffScreenVehicle(bool visibilityQuerySucceeded, bool isOnScreen)
        {
            return visibilityQuerySucceeded && !isOnScreen;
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
            return ShouldDeleteTrafficVehicle(
                config, driverExists, driverIsPlayer, driverIsMissionEntity, false);
        }

        /// <summary>Same, but never touches a mission-critical vehicle (events).</summary>
        public static bool ShouldDeleteTrafficVehicle(
            InfectionConfig config,
            bool driverExists,
            bool driverIsPlayer,
            bool driverIsMissionEntity,
            bool vehicleIsMissionEntity)
        {
            if (config == null)
            {
                return false;
            }

            return ShouldDeleteTrafficVehicle(
                config.Enabled, config.TotalInfection, config.DeleteTrafficVehicles,
                driverExists, driverIsPlayer, driverIsMissionEntity, false, vehicleIsMissionEntity);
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
            return ShouldDeleteTrafficVehicle(
                featureEnabled, totalInfection, deleteTraffic,
                driverExists, driverIsPlayer, driverIsMissionEntity, false);
        }

        /// <summary>Same, but never touches the vehicle the player is riding.</summary>
        public static bool ShouldDeleteTrafficVehicle(
            bool featureEnabled,
            bool totalInfection,
            bool deleteTraffic,
            bool driverExists,
            bool driverIsPlayer,
            bool driverIsMissionEntity,
            bool vehicleHasPlayer)
        {
            return ShouldDeleteTrafficVehicle(
                featureEnabled, totalInfection, deleteTraffic,
                driverExists, driverIsPlayer, driverIsMissionEntity, vehicleHasPlayer, false);
        }

        /// <summary>Same, but never touches a mission-critical vehicle (events).</summary>
        public static bool ShouldDeleteTrafficVehicle(
            bool featureEnabled,
            bool totalInfection,
            bool deleteTraffic,
            bool driverExists,
            bool driverIsPlayer,
            bool driverIsMissionEntity,
            bool vehicleHasPlayer,
            bool vehicleIsMissionEntity)
        {
            if (!featureEnabled || !totalInfection || !deleteTraffic)
            {
                return false;
            }

            if (vehicleHasPlayer) return false;
            if (vehicleIsMissionEntity) return false;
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
        /// Whether an NPC aircraft must go: it has a non-player, non-mission
        /// pilot and the airframe itself is not mission-critical (event heli).
        /// </summary>
        public static bool ShouldClearAircraft(bool driverExists, bool driverIsPlayer, bool driverIsMission, bool vehicleIsMission)
        {
            return ShouldClearAircraft(driverExists, driverIsPlayer, driverIsMission, vehicleIsMission, false);
        }

        /// <summary>Same, but never touches the aircraft the player is riding.</summary>
        public static bool ShouldClearAircraft(bool driverExists, bool driverIsPlayer, bool driverIsMission, bool vehicleIsMission, bool vehicleHasPlayer)
        {
            if (vehicleHasPlayer) return false;
            if (vehicleIsMission) return false;
            return driverExists && !driverIsPlayer && !driverIsMission;
        }

        /// <summary>
        /// Whether a loose ped must go in a dead world: only zombies,
        /// hostiles, neutral survivors, animals, mission peds, corpses and
        /// the player (or its vehicle) stay. Everything else is removed so
        /// the streets hold no normal civilians.
        /// </summary>
        public static bool ShouldDeleteLoosePed(
            bool isDead,
            bool isPlayer,
            bool isMission,
            bool isAnimal,
            bool isZombie,
            bool isSurvivor,
            bool inPlayerVehicle)
        {
            if (isDead) return false;
            if (isPlayer) return false;
            if (isMission) return false;
            if (isAnimal) return false;
            if (isZombie) return false;
            if (isSurvivor) return false;
            if (inPlayerVehicle) return false;
            return true;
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
        /// Whether a civilian that has been visible, eligible and unconverted
        /// for <paramref name="consecutiveVisibleSweeps"/> sweeps should now be
        /// removed. Keeps the on-screen check for immediate deletion but allows
        /// a graceful transition so civilians are not deleted the moment they
        /// appear, nor linger indefinitely in the active area.
        /// </summary>
        public static bool ShouldRemoveLingeringCivilian(InfectionConfig config, int consecutiveVisibleSweeps)
        {
            if (config == null || !config.Enabled) return false;
            return consecutiveVisibleSweeps >= config.MaxVisibleSweeps;
        }

        /// <summary>
        /// Effective scan radius when accounting for player movement speed.
        /// When the player moves faster than <see cref="InfectionConfig.SpeedThresholdMps"/>,
        /// the bonus radius is added so newly reached areas are screened sooner.
        /// </summary>
        public static float EffectiveScanRadius(InfectionConfig config, float baseRadius, float playerSpeedMps)
        {
            if (config == null || !config.Enabled) return baseRadius;
            if (playerSpeedMps > config.SpeedThresholdMps)
                return baseRadius + config.MaxSpeedRadiusBonus;
            return baseRadius;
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