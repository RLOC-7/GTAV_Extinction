namespace Extinction.Horde
{
    /// <summary>
    /// High-level state machine of a horde as described in the project plan:
    /// a horde is a logical entity (center, members, destination) that reacts
    /// to the world, not a dumb pile of spawned zombies.
    /// </summary>
    public enum HordeState
    {
        /// <summary>Members are still spawning; nothing happens yet.</summary>
        Dormant = 0,

        /// <summary>Wandering slowly as a group, drifting between local points.</summary>
        Roaming = 1,

        /// <summary>Advancing toward a heard noise.</summary>
        Investigating = 2,

        /// <summary>Relocating to a director-assigned destination.</summary>
        Migrating = 3,

        /// <summary>Members are actively chasing the player.</summary>
        Attacking = 4,

        /// <summary>Final state; the horde dissolves and releases its members.</summary>
        Dispersing = 5
    }

    /// <summary>What the horde logic asks the adapter to do this tick.</summary>
    public enum HordeAction
    {
        /// <summary>No special action; continue normally.</summary>
        None = 0,

        /// <summary>Release all members and remove the horde.</summary>
        Dissolve = 1
    }
}