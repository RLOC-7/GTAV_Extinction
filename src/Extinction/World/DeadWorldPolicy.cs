namespace Extinction.World
{
    /// <summary>
    /// Pure rules for dead-world suppression: whether a given ped, vehicle,
    /// aircraft or train should be deleted while dead-world mode is active.
    /// No GTA types; fully unit-testable. The caller extracts the booleans
    /// from SHVDN entities and feeds them here.
    /// </summary>
    public static class DeadWorldPolicy
    {
        /// <summary>
        /// Whether a loose ped should be removed. Everyone who matters stays:
        /// player, mission entities, zombies, survivors, animals, corpses and
        /// anyone inside the player's vehicle. Everything else goes.
        /// </summary>
        public static bool ShouldDeletePed(
            bool isDead,
            bool isPlayer,
            bool isMissionEntity,
            bool isAnimal,
            bool isZombie,
            bool isSurvivor,
            bool inPlayerVehicle)
        {
            if (isDead) return false;
            if (isPlayer) return false;
            if (isMissionEntity) return false;
            if (isAnimal) return false;
            if (isZombie) return false;
            if (isSurvivor) return false;
            if (inPlayerVehicle) return false;
            return true;
        }

        /// <summary>
        /// Whether a traffic/driven vehicle should be removed. Parked/empty
        /// vehicles stay (they become scenery/wrecks). The player's vehicle,
        /// mission vehicles and any vehicle the player is riding stay.
        /// </summary>
        public static bool ShouldDeleteVehicle(
            bool driverExists,
            bool driverIsPlayer,
            bool driverIsMissionEntity,
            bool vehicleIsMissionEntity,
            bool vehicleHasPlayer)
        {
            if (vehicleHasPlayer) return false;
            if (vehicleIsMissionEntity) return false;
            return driverExists && !driverIsPlayer && !driverIsMissionEntity;
        }

        /// <summary>
        /// Whether an NPC-piloted aircraft should be removed. Never touches
        /// the player's aircraft, mission aircraft, or anything the player rides.
        /// </summary>
        public static bool ShouldDeleteAircraft(
            bool driverExists,
            bool driverIsPlayer,
            bool driverIsMissionEntity,
            bool vehicleIsMissionEntity,
            bool vehicleHasPlayer)
        {
            if (vehicleHasPlayer) return false;
            if (vehicleIsMissionEntity) return false;
            return driverExists && !driverIsPlayer && !driverIsMissionEntity;
        }

        /// <summary>
        /// Whether random cops should be suppressed/cleared. Active only while
        /// dead-world mode and ClearCops are both on.
        /// </summary>
        public static bool ShouldClearCops(bool deadWorldActive, bool clearCops)
        {
            return deadWorldActive && clearCops;
        }

        /// <summary>
        /// Clamps the global cleanup radius: non-positive means disabled
        /// (fall back to the local Infection radius).
        /// </summary>
        public static float ClampGlobalRadius(float raw)
        {
            if (float.IsNaN(raw)) return 0f;
            if (raw <= 0f) return 0f;
            return raw;
        }
    }
}
