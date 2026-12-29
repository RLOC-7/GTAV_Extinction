namespace Extinction.Zombies
{
    /// <summary>
    /// Tunable AI parameters. Values are read from the <c>extinction.ini</c>
    /// <c>[Zombie]</c> section by the adapter and consumed by the pure state
    /// machine.
    /// </summary>
    public sealed class ZombieAIConfig
    {
        /// <summary>Range (meters) at which a zombie can spot the player.</summary>
        public float VisionDistance = 90f;

        /// <summary>Distance (meters) at which a player starts a chase even without line of sight.</summary>
        public float AcquisitionDistance = 70f;

        /// <summary>
        /// Maximum vertical gap (meters) for acquisition: inside
        /// AcquisitionDistance the zombie senses the victim even behind cover,
        /// but not if the victim is unreachably high (e.g. on a roof).
        /// </summary>
        public float AcquisitionMaxHeightZ = 6f;

        /// <summary>Distance (meters) at which a chase escalates to an attack.</summary>
        public float AttackRange = 2.2f;

        /// <summary>Distance (meters) beyond which a pursued target is considered lost.</summary>
        public float LoseTargetDistance = 110f;

        /// <summary>Milliseconds without line of sight before a chase/attack gives up to searching.</summary>
        public long LoseSightMs = 5000;

        /// <summary>Milliseconds feeding on one corpse before dropping it and searching again.</summary>
        public long FeedTimeoutMs = 20000;

        /// <summary>Milliseconds spent heading to a noise before giving up.</summary>
        public long InvestigateTimeoutMs = 6000;

        /// <summary>Milliseconds spent searching the last known position before idling.</summary>
        public long SearchTimeoutMs = 10000;

        /// <summary>Minimum milliseconds between two attacks.</summary>
        public long AttackCooldownMs = 1400;

        /// <summary>Walking speed when not chasing.</summary>
        public float WalkSpeed = 0.9f;

        /// <summary>Walking speed while chasing.</summary>
        public float ChaseSpeed = 1.8f;

        /// <summary>
        /// Target drift (meters) that forces a chase navigation task to be
        /// re-issued. Re-issuing every tick freezes GTA peds, so chasing re-paths
        /// only when the target moved this far or <see cref="ChaseRetaskIntervalMs"/>
        /// elapsed.
        /// </summary>
        public float ChaseRetaskDistance = 3f;

        /// <summary>Minimum milliseconds between two chase navigation commands.</summary>
        public long ChaseRetaskIntervalMs = 1500;

        /// <summary>Radius (meters) inside which the zombie scans for hated peds to hunt.</summary>
        public float SensingRange = 90f;

        /// <summary>Frontal arc (degrees) inside which a quiet target is seen; outside it sneaks by.</summary>
        public float SneakArcDeg = 100f;

        /// <summary>Distance (meters) inside which even a sneaking target is noticed.</summary>
        public float SneakRevealDistance = 6f;

        /// <summary>Minimum milliseconds between two target scans per zombie.</summary>
        public long TargetScanIntervalMs = 2000;

        /// <summary>Movement (meters) below which a chasing zombie is considered stuck.</summary>
        public float StuckDistance = 0.5f;

        /// <summary>Milliseconds without progress before a chasing zombie starts orbiting.</summary>
        public long StuckTimeMs = 3000;

        /// <summary>Orbit radius (meters) around the stuck point.</summary>
        public float OrbitRadius = 2.5f;

        /// <summary>Milliseconds before the orbit direction flips.</summary>
        public long OrbitSwitchMs = 4000;

        /// <summary>Milliseconds orbiting before giving up to searching.</summary>
        public long OrbitTimeoutMs = 20000;

        /// <summary>Vertical gap (meters) to the target that counts as unreachable height.</summary>
        public float HeightGiveUpZ = 4f;

        /// <summary>Milliseconds of unreachable height before giving up to searching.</summary>
        public long HeightGiveUpMs = 6000;

        /// <summary>Multiplier applied to hearing range. Runner hears farther, Soldier hears less.</summary>
        public float HearingMultiplier = 1.0f;

        /// <summary>Multiplier applied to vision range. Soldier sees farther, Brute sees less.</summary>
        public float VisionMultiplier = 1.0f;

        /// <summary>Maximum number of last-known target positions the zombie remembers.</summary>
        public int MemorySize = 3;

        /// <summary>Milliseconds between AI updates for an engaged zombie (chasing/attacking/searching).</summary>
        public long EngagedUpdateMs = 250;

        /// <summary>Milliseconds between AI updates for an idle zombie far from the player.</summary>
        public long DistantIdleUpdateMs = 2000;

        /// <summary>Maximum zombies to update AI for per tick.</summary>
        public int MaxUpdatesPerTick = 12;

        /// <summary>Distance (meters) beyond which a zombie is considered "distant" and updated less often.</summary>
        public float DistantThreshold = 120f;
    }
}