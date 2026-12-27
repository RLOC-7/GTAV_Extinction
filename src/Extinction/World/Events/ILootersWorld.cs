using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// World seam behind the looters event: loot spots, ped lifecycle, task
    /// orders and notifications. The production implementation lives in the
    /// scheduler (EventManager); tests use fakes with null peds.
    /// </summary>
    public interface ILootersWorld
    {
        /// <summary>Nearest loot spot anchor, or null when there is none nearby.</summary>
        WorldPosition? NearestSpot(WorldPosition playerPos, float radius);

        /// <summary>Spawn ring point, or null when no ground was found.</summary>
        WorldPosition? RingPoint(WorldPosition center, float minD, float maxD);

        /// <summary>Spawns a looter ped; null when the model/load failed.</summary>
        Ped SpawnPed(string model, WorldPosition pos);

        /// <summary>Protects a spawned ped as a mission entity.</summary>
        void MakeMission(Ped ped);

        /// <summary>True when the ped exists and is not dead.</summary>
        bool IsAlive(Ped ped);

        /// <summary>Current ped position.</summary>
        WorldPosition PedPos(Ped ped);

        /// <summary>Orders melee combat against the player (throttled by caller).</summary>
        void OrderCombat(Ped ped, Ped player);

        /// <summary>Orders a straight walk to the loot anchor (throttled by caller).</summary>
        void OrderGo(Ped ped, WorldPosition target, float speed);

        /// <summary>Releases a looter to wander after stripping a spot.</summary>
        void Wander(Ped ped);

        /// <summary>Deletes a looter and unregisters it from the survivor system.</summary>
        void Release(Ped ped);

        /// <summary>Empties the nearest loot spot; true when something was taken.</summary>
        bool StripSpot(WorldPosition target, long nowMs, float radius);

        /// <summary>Director-gated event notification.</summary>
        void Notify(string text);

        /// <summary>True when the player has direct line of sight to the point.</summary>
        bool HasLineOfSight(WorldPosition from, WorldPosition to);

        /// <summary>True when the point falls inside a player safe zone.</summary>
        bool IsSafePosition(WorldPosition pos);
    }
}
