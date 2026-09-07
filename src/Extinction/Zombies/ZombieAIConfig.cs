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
        public float VisionDistance = 45f;

        /// <summary>Distance (meters) at which a visible player starts a chase.</summary>
        public float AcquisitionDistance = 50f;

        /// <summary>Distance (meters) at which a chase escalates to an attack.</summary>
        public float AttackRange = 1.6f;

        /// <summary>Distance (meters) beyond which a pursued target is considered lost.</summary>
        public float LoseTargetDistance = 60f;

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
    }
}