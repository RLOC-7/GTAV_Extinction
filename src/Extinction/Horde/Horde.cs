using System.Collections.Generic;
using Extinction.Core;

namespace Extinction.Horde
{
    /// <summary>
    /// Pure definition of a single horde: a logical group that owns a set of
    /// zombie member ids and moves through the world as a unit. All mutable
    /// fields are driven by <see cref="HordeLogic"/> on an external clock.
    /// </summary>
    public sealed class Horde
    {
        /// <summary>Initializes a new horde at the given center.</summary>
        public Horde(int id, WorldPosition center, long createdMs)
        {
            Id = id;
            Center = center;
            CreatedMs = createdMs;
        }

        /// <summary>Stable identifier within the current session.</summary>
        public int Id { get; }

        /// <summary>The point the group clusters around and drifts toward.</summary>
        public WorldPosition Center { get; set; }

        /// <summary>Current state of the group.</summary>
        public HordeState State { get; set; } = HordeState.Dormant;

        /// <summary>Optional destination the center is advancing toward.</summary>
        public WorldPosition? Destination { get; set; }

        /// <summary>Ids of the zombie members, added as they finish spawning.</summary>
        public List<int> MemberIds { get; } = new List<int>();

        /// <summary>Rough threat tier based on the number of members.</summary>
        public int ThreatLevel { get; set; } = 1;

        /// <summary>Number of members still queued for spawning.</summary>
        public int PendingSpawnCount { get; set; }

        /// <summary>Game-clock millisecond at which the horde was created.</summary>
        public long CreatedMs { get; }

        /// <summary>Game-clock millisecond at which the current state was entered.</summary>
        public long StateEnteredMs { get; set; }

        /// <summary>Game-clock millisecond of the last center advance.</summary>
        public long LastMoveMs { get; set; }
    }
}