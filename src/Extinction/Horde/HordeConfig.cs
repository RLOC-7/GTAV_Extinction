namespace Extinction.Horde
{
    /// <summary>
    /// Tuning for horde behavior. Populated from the <c>[Horde]</c>
    /// configuration section and consumed by <see cref="HordeManager"/> and the
    /// pure <see cref="HordeLogic"/>.
    /// </summary>
    public sealed class HordeConfig
    {
        /// <summary>Maximum number of simultaneously active hordes.</summary>
        public int MaxActive = 2;

        /// <summary>Below this many alive members the horde dissolves.</summary>
        public int MinMembers = 3;

        /// <summary>Hordes younger than this (ms) do not dissolve due to member count.</summary>
        public long DispersalGraceMs = 60000;

        /// <summary>Maximum number of members a horde can have.</summary>
        public int MaxMembers = 12;

        /// <summary>Horde centers spawn no closer than this to the player (meters).</summary>
        public float SpawnRingMin = 80f;

        /// <summary>Horde centers spawn no farther than this from the player (meters).</summary>
        public float SpawnRingMax = 160f;

        /// <summary>Members spawn clustered within this radius of the center (meters).</summary>
        public float Radius = 15f;

        /// <summary>How fast the center moves toward a destination (meters/second).</summary>
        public float MigrationSpeed = 3.5f;

        /// <summary>Typical distance of a relocation destination (meters).</summary>
        public float MigrationRange = 120f;

        /// <summary>Within this distance of the destination the center counts as arrived (meters).</summary>
        public float DispersalProximity = 12f;

        /// <summary>Noises within this radius of the center make the horde investigate (meters).</summary>
        public float ScatterRadius = 40f;

        /// <summary>Hordes farther than this from the player are dissolved (meters).</summary>
        public float MaxHordePlayerDistance = 500f;

        /// <summary>Fresh ex-horde members keep despawn exemption this long (ms, from [Despawn]).</summary>
        public long ExHordeGraceMs = 60000;
    }
}