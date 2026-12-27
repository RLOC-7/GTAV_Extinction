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

        /// <summary>Whether ambient police creation and dispatch are suppressed while total infection is on.</summary>
        public bool ClearCops = true;

        /// <summary>Wanted-level cap applied every frame while total infection is on.</summary>
        public int WantedLevel = 0;

        /// <summary>
        /// Radius (meters) around the player covered by the ambient traffic cleanup pass.
        /// Should be wider than <see cref="Radius"/>.
        /// </summary>
        public float CleanupRadius = 200f;

        /// <summary>Minimum distance before an off-screen civilian vehicle can be removed.</summary>
        public float MinimumTrafficCleanupDistance = 120f;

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
    }
}