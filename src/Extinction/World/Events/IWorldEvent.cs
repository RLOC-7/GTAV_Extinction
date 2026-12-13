using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Uniform contract for world events (pilot: Outbreak, more to follow).
    /// The scheduler (EventManager) owns chance/cooldown/safe gates; the
    /// event owns its fire logic and reports success — true burns cooldown.
    /// </summary>
    public interface IWorldEvent
    {
        /// <summary>Which scheduler slot this event fills.</summary>
        WorldEventType Type { get; }

        /// <summary>
        /// Attempts to start the event. Returns true when it fired.
        /// Fire-and-forget events (Outbreak) hold no active state.
        /// </summary>
        bool Fire(Ped player, WorldPosition playerPos, long nowMs);
    }
}
