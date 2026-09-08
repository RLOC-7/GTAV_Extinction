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
    /// Zombie archetype. Phase 2 adds the runner, brute and screamer on top of
    /// the base walker. Every type is configurable through the
    /// <c>[Type.*]</c> configuration sections.
    /// </summary>
    public enum ZombieType
    {
        /// <summary>Standard shambler: moderate health, slow, basic behavior.</summary>
        Walker = 0,

        /// <summary>Fast and fragile; dangerous when it gets to chase.</summary>
        Runner = 1,

        /// <summary>Slow and tough; deals heavy damage.</summary>
        Brute = 2,

        /// <summary>Weak; periodically screams and attracts other zombies.</summary>
        Screamer = 3,

        /// <summary>Military infected: tough, steady, drawn from armed forces peds.</summary>
        Soldier = 4
    }
}