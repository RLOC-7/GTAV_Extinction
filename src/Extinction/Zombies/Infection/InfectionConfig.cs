namespace Extinction.Zombies.Infection
{
    /// <summary>
    /// Tuning for the world-infection feature. Populated from the
    /// <c>[Infection]</c> configuration section. Pure data; consumed by the
    /// testable policy and the game adapter.
    /// </summary>
    public sealed class InfectionConfig
    {
        /// <summary>Whether infection is active at all.</summary>
        public bool Enabled = true;

        /// <summary>Radius (meters) around the player where civilian peds are screened for conversion.</summary>
        public float Radius = 60f;

        /// <summary>Milliseconds between conversion sweeps.</summary>
        public long IntervalMs = 2500;

        /// <summary>Per-candidate chance that a screened ped is converted on a sweep.</summary>
        public double ChancePerCandidate = 0.35;

        /// <summary>Night multiplier for the per-candidate chance (20h-4h, floor 1).</summary>
        public double NightConvertMult = 1.5;

        /// <summary>Hard cap on conversions per sweep.</summary>
        public int MaxConvertsPerTick = 3;

        /// <summary>Never convert a ped closer than this (meters).</summary>
        public float MinSpawnDistance = 12f;

        /// <summary>Fraction of the screened candidates that may be converted per sweep (0..1).</summary>
        public float MaxConvertFraction = 0.5f;

        /// <summary>
        /// Whether the seeding fallback spawns fresh zombies when a sweep finds
        /// no civilian ped to convert. Keeps sparse areas from ever going empty.
        /// </summary>
        public bool SeedEnabled = true;

        /// <summary>Milliseconds that must pass between two seeding events.</summary>
        public long SeedIntervalMs = 10000;

        /// <summary>How many zombies a single seeding event requests.</summary>
        public int SeedBatchSize = 2;

        /// <summary>How many zombies a single seeding event requests when few zombies are near the player.</summary>
        public int SeedBatchSizeLowPopulation = 4;

        /// <summary>Milliseconds between seeding events when few zombies are near the player.</summary>
        public long SeedIntervalLowPopulationMs = 4000;

        /// <summary>Radius (meters) around the player counted as "nearby" for low-population seed.</summary>
        public float SeedProximityRadiusM = 60f;

        /// <summary>Minimum zombies desired near the player before low-population seed kicks in.</summary>
        public int SeedProximityMinZombies = 3;

        /// <summary>
        /// Ambient civilian density multiplier applied every frame while enabled
        /// (SET_PED_DENSITY_MULTIPLIER_THIS_FRAME). Raises the local pedestrian
        /// pool so conversion sweeps have more victims. 1.0/less leaves density
        /// untouched. Ignored while <see cref="TotalInfection"/> is on (density
        /// is zeroed instead).
        /// </summary>
        public float PedDensityMultiplier = 1.5f;

        /// <summary>
        /// Apocalypse mode: the world holds only the infected. While on, every
        /// frame zeroes ped/scenario/vehicle densities, the wanted level is
        /// capped and cops/traffic are swept away, and leftover civilians found
        /// by sweeps are removed instead of left walking.
        /// </summary>
        public bool TotalInfection = true;

        /// <summary>
        /// Whether traffic vehicles driven by a non-player civilian are deleted
        /// (driver goes with the car). Parked/empty vehicles are left alone.
        /// </summary>
        public bool DeleteTrafficVehicles = true;

        /// <summary>Whether nearby cops are cleared while total infection is on.</summary>
        public bool ClearCops = true;

        /// <summary>Wanted-level cap applied every frame while total infection is on.</summary>
        public int WantedLevel = 0;

        /// <summary>
        /// Radius (meters) around the player covered by the cop/traffic cleanup
        /// passes. Should be wider than <see cref="Radius"/>.
        /// </summary>
        public float CleanupRadius = 80f;

        /// <summary>Milliseconds between cop/traffic cleanup passes.</summary>
        public long CleanupIntervalMs = 1000;

        /// <summary>
        /// Whether a zombie swing that leaves a civilian near death turns the
        /// victim instead of just hurting it.
        /// </summary>
        public bool BiteTurnEnabled = true;

        /// <summary>
        /// Health fraction (0..1) at or below which a bitten civilian turns.
        /// </summary>
        public float BiteTurnThreshold = 0.25f;

        /// <summary>
        /// Consecutive conversion sweeps an eligible civilian may remain
        /// visible and unconverted before being removed. Keeps the on-screen
        /// check for immediate deletion but allows a graceful transition so
        /// civilians are not deleted the moment they appear, nor linger
        /// indefinitely in the active area.
        /// </summary>
        public int MaxVisibleSweeps = 4;

        /// <summary>
        /// Extra radius (meters) added to the sweep when the player is moving
        /// fast (sprinting or driving), so newly reached areas are screened
        /// sooner instead of waiting for the next fixed cadence.
        /// </summary>
        public float MaxSpeedRadiusBonus = 40f;

        /// <summary>
        /// Speed (m/s) above which the player is considered to be moving fast,
        /// triggering the <see cref="MaxSpeedRadiusBonus"/> radius expansion.
        /// </summary>
        public float SpeedThresholdMps = 5f;

        /// <summary>
        /// Maximum number of candidate peds to process per sweep tick. Limits
        /// CPU spike in dense areas.
        /// </summary>
        public int MaxCandidatesPerTick = 20;
    }
}