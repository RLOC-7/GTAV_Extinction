namespace Extinction.World.Events
{
    /// <summary>
    /// Pure configuration for the SurvivorEventController (ZombiesMod-style
    /// periodic survivor spawning). No game API; unit-testable.
    /// </summary>
    public sealed class SurvivorEventConfig
    {
        /// <summary>Master switch for the controller.</summary>
        public bool Enabled = false;

        /// <summary>Seconds between spawn attempts.</summary>
        public int IntervalSeconds = 30;

        /// <summary>Chance (0..1) to spawn when the interval elapses.</summary>
        public float SpawnChance = 0.7f;

        /// <summary>Seconds a Merryweather event stays active before expiring.</summary>
        public int MerryweatherTimeoutSeconds = 120;

        /// <summary>Whether Friendly survivors events are allowed.</summary>
        public bool AllowFriendly = true;

        /// <summary>Whether Hostile (raiders) events are allowed.</summary>
        public bool AllowHostile = true;

        /// <summary>Whether Merryweather events are allowed.</summary>
        public bool AllowMerryweather = true;
    }
}
