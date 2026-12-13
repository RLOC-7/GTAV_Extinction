using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// A world event that owns live entities between ticks (the scheduler
    /// updates and tears down these; fire-and-forget events such as Outbreak
    /// implement only <see cref="IWorldEvent"/>).
    /// </summary>
    public interface ITickableWorldEvent : IWorldEvent
    {
        /// <summary>How many live instances the event currently runs.</summary>
        int ActiveCount { get; }

        /// <summary>Advances every live instance (called on the Regular tick).</summary>
        void Update(Ped player, WorldPosition playerPos, long nowMs);

        /// <summary>Despawns/unregisters everything the event owns.</summary>
        void Reset();
    }
}
