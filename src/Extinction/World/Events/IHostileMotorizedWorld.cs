using System.Collections.Generic;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Shared world seam for motorized hostile events (Hunters, Raiders and
    /// Convoy): dynamic hostile blips, range-based ped cleanup, PedGroup
    /// binding, combat checks and the shared hostile attitude setup.
    /// </summary>
    public interface IHostileMotorizedWorld
    {
        /// <summary>Live tuning for hostile blips, cleanup range and PedGroup.</summary>
        HostileMotorizedTuning GetHostileTuning();

        /// <summary>Creates a hostile ped blip (visible on foot); null on failure.</summary>
        Blip CreatePedBlip(Ped ped);

        /// <summary>Sets a blip alpha (0 hidden, 255 visible).</summary>
        void SetBlipAlpha(Blip blip, int alpha);

        /// <summary>Binds the leader + members into a PedGroup (maxMembers includes the leader).</summary>
        void BindHostileGroup(Ped leader, IReadOnlyList<Ped> members, int maxMembers);

        /// <summary>Deletes the PedGroup bound to this leader (null-safe).</summary>
        void ReleaseHostileGroup(Ped leader);

        /// <summary>True when a ped is inside a vehicle (exception-safe false).</summary>
        bool IsInVehicle(Ped ped);

        /// <summary>True when a ped is currently fighting (exception-safe false).</summary>
        bool IsInCombat(Ped ped);

        /// <summary>Ped world position (zero when unavailable).</summary>
        WorldPosition PedPos(Ped ped);
    }
}
