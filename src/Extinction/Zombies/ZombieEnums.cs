namespace Extinction.Zombies
{
    /// <summary>
    /// High-level behavioral state of a zombie, driven by the pure AI state
    /// machine. Maps 1:1 to the FSM described in the project plan.
    /// </summary>
    public enum ZombieState
    {
        /// <summary>No stimulus; standing or wandering slowly.</summary>
        Idle = 0,

        /// <summary>Heard a noise or suspects the player; heading to the last known position.</summary>
        Investigating = 1,

        /// <summary>Player is visible and being pursued.</summary>
        Chasing = 2,

        /// <summary>Close enough to lash out at the player.</summary>
        Attacking = 3,

        /// <summary>Lost sight of the player; hunting the last known position for a while.</summary>
        Searching = 4,

        /// <summary>Health reached zero; awaiting cleanup.</summary>
        Dead = 5
    }

    /// <summary>
    /// Zombie archetype. Phase 1 ships only the base walker; further types are
    /// added in the horde phase.
    /// </summary>
    public enum ZombieType
    {
        /// <summary>Standard shambler: moderate health, slow, basic behavior.</summary>
        Walker = 0
    }
}