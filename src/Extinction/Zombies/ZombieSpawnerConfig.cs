namespace Extinction.Zombies
{
    /// <summary>
    /// Spawn tuning for ambient zombie population. Populated from the
    /// <c>[Spawn]</c> and <c>[Population]</c> configuration sections.
    /// </summary>
    public sealed class ZombieSpawnerConfig
    {
        /// <summary>Hard global cap on spawned zombies.</summary>
        public int MaxGlobal = 40;

        /// <summary>Maximum zombies allowed around a single location.</summary>
        public int MaxLocal = 8;

        /// <summary>Never spawn closer than this (meters).</summary>
        public float MinSpawnDistance = 25f;

        /// <summary>Never spawn farther than this (meters).</summary>
        public float MaxSpawnDistance = 90f;

        /// <summary>Radius used to count "local" zombies (meters).</summary>
        public float LocalCheckRadius = 40f;

        /// <summary>Milliseconds between spawn attempts.</summary>
        public long SpawnIntervalMs = 1500;

        /// <summary>
        /// Whether the ambient spawner creates brand-new zombie peds on its
        /// own. When the world-infection system is driving the population,
        /// this should be off so ambience comes from converting civilians.
        /// </summary>
        public bool AmbientSpawnEnabled = true;
    }
}