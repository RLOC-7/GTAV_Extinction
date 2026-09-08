using Extinction.Core;
using Extinction.Noise;

namespace Extinction.Horde
{
    /// <summary>
    /// Everything the pure <see cref="HordeLogic"/> needs to know about the
    /// world in a single update. Produced by the game adapter; all fields are
    /// plain data so the state machine stays deterministic and testable.
    /// </summary>
    public struct HordeInputs
    {
        /// <summary>Current game-clock millisecond.</summary>
        public long NowMs;

        /// <summary>Current player position.</summary>
        public WorldPosition PlayerPosition;

        /// <summary>True when at least one member is chasing or attacking the player.</summary>
        public bool AnyMemberEngaged;

        /// <summary>Number of members currently alive in the world.</summary>
        public int AliveMemberCount;

        /// <summary>Significant noise heard near the horde center, if any.</summary>
        public NoiseEvent? HeardNoise;

        /// <summary>Roll in [0,1) deciding where the center wanders next.</summary>
        public double WanderRoll;

        /// <summary>Roll in [0,1) deciding whether the horde begins a migration.</summary>
        public double MigrateRoll;
    }
}