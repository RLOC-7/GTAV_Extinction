using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// What the zombie "senses" about the world in a single update. Produced by
    /// the game adapter (sight, hearing, distance) and consumed by the pure AI,
    /// keeping the state machine free of any GTA-specific code.
    /// </summary>
    public sealed class ZombiePerception
    {
        /// <summary>True when there is a valid target (the player is alive).</summary>
        public bool HasTarget;

        /// <summary>Current target position.</summary>
        public WorldPosition TargetPosition;

        /// <summary>Distance from the zombie to the target.</summary>
        public float TargetDistance;

        /// <summary>True when the target is within sight range and unobstructed.</summary>
        public bool CanSeeTarget;

        /// <summary>True when a noise was heard this tick (horde phase will feed this).</summary>
        public bool HeardNoise;

        /// <summary>Position of a heard noise, when <see cref="HeardNoise"/> is true.</summary>
        public WorldPosition NoisePosition;
    }
}