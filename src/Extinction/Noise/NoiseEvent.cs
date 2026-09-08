using Extinction.Core;

namespace Extinction.Noise
{
    /// <summary>
    /// Immutable description of a single noise occurrence: what made it, where,
    /// how far it carries and when it happened. Pure value type consumed by the
    /// <see cref="NoiseEventBus"/>, zombies and hordes.
    /// </summary>
    public readonly struct NoiseEvent
    {
        /// <summary>Initializes a noise event.</summary>
        public NoiseEvent(NoiseType type, WorldPosition position, float radius, long timestampMs)
        {
            Type = type;
            Position = position;
            Radius = radius;
            TimestampMs = timestampMs;
        }

        /// <summary>What produced the noise.</summary>
        public readonly NoiseType Type;

        /// <summary>Where the noise happened.</summary>
        public readonly WorldPosition Position;

        /// <summary>Maximum distance at which the noise can still be heard.</summary>
        public readonly float Radius;

        /// <summary>Game-clock millisecond at which the noise occurred.</summary>
        public readonly long TimestampMs;
    }
}