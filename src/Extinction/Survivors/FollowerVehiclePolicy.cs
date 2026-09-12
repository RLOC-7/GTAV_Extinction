namespace Extinction.Survivors
{
    public static class FollowerVehiclePolicy
    {
        public static bool ShouldBoard(bool playerInVehicle, float vehicleSpeedMps, float followerDistM, float boardRadiusM, float maxSpeedMps)
        {
            if (!playerInVehicle) return false;
            if (followerDistM > boardRadiusM) return false;
            return vehicleSpeedMps <= maxSpeedMps;
        }

        public static bool ShouldExit(bool playerInVehicle)
        {
            return !playerInVehicle;
        }
    }
}
