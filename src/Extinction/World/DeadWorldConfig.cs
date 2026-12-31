namespace Extinction.World
{
    /// <summary>
    /// Pure configuration for the dead-world mode (ambient ped/vehicle/cop
    /// suppression). No game API; unit-testable.
    /// </summary>
    public sealed class DeadWorldConfig
    {
        /// <summary>Master switch: enables dead-world behavior independently of infection.</summary>
        public bool Enabled = false;

        /// <summary>
        /// Global cleanup radius around the player for cops/traffic/loose peds.
        /// 0 means only the existing <see cref="InfectionConfig.CleanupRadius"/> is used.
        /// </summary>
        public float GlobalCleanupRadiusM = 0f;

        /// <summary>
        /// Allows deleting vehicles with an NPC driver even when on screen.
        /// Whitelist (player vehicle, mission entities, event vehicles, garage,
        /// abandoned) is always respected. Default false to avoid popping the
        /// vehicle the player is looking at.
        /// </summary>
        public bool DeleteOnScreenVehicles = false;

        /// <summary>When dead world is active, disable AbandonedVehicles spawning (incl. skater driver).</summary>
        public bool DisableAbandonedVehicles = true;

        /// <summary>When dead world is active, disable DistantTraffic spawning.</summary>
        public bool DisableDistantTraffic = true;

        /// <summary>When dead world is active, disable AnimalSpawner spawning.</summary>
        public bool DisableAnimalSpawner = true;

        /// <summary>
        /// When dead world is active, removes shocking events (sirens, screams,
        /// accidents, etc.) so no emergency audio cues appear. Default false.
        /// </summary>
        public bool RemoveShockingEvents = false;
    }
}
