using Extinction.Core;
using Extinction.Zombies;

namespace Extinction.World.Events
{
    /// <summary>
    /// Spawn-burst seam behind the outbreak event. The production
    /// implementation resolves the zombie/noise managers; tests use fakes,
    /// so the whole fire flow is unit-testable without the game.
    /// </summary>
    public interface IOutbreakSpawns
    {
        /// <summary>False when no zombie system is available (never fires).</summary>
        bool HasZombies { get; }

        /// <summary>Free population slots for the pack.</summary>
        int Headroom { get; }

        /// <summary>Threat-weighted zombie type for one pack member.</summary>
        ZombieType PickThreatType();

        /// <summary>Queues one pack member; false when the queue refused it.</summary>
        bool QueueSpawn(ZombieType type, WorldPosition position);

        /// <summary>Pack scream that pulls zombies/hordes to the site.</summary>
        void Scream(WorldPosition position, float radius);
    }
}
