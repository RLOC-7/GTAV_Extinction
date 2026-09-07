using System;
using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>
    /// Mutable runtime state for a single zombie. Pure data, independent of any
    /// game API, so it can be driven and tested without GTA V.
    /// </summary>
    public sealed class ZombieStatus
    {
        /// <summary>Stable identifier within the current session.</summary>
        public int Id { get; }

        /// <summary>Archetype of this zombie.</summary>
        public ZombieType Type { get; }

        /// <summary>Current world position.</summary>
        public WorldPosition Position { get; set; }

        /// <summary>Current health. Reaching zero moves the zombie to <see cref="ZombieState.Dead"/>.</summary>
        public float Health { get; set; }

        /// <summary>Maximum health.</summary>
        public float MaxHealth { get; set; }

        /// <summary>Current AI state.</summary>
        public ZombieState State { get; set; } = ZombieState.Idle;

        /// <summary>True while the AI wants the adapter to perform one attack swing.</summary>
        public bool AttackRequested { get; set; }

        /// <summary>Last position where the target was known to be.</summary>
        public WorldPosition LastKnownTargetPosition { get; set; }

        /// <summary>Game-clock millisecond the zombie was spawned.</summary>
        public long SpawnTimeMs { get; }

        /// <summary>Game-clock millisecond of the last AI update.</summary>
        public long LastUpdateMs { get; set; }

        /// <summary>Game-clock millisecond of the last damage received.</summary>
        public long LastDamageTimeMs { get; set; }

        /// <summary>Game-clock millisecond the zombie died, when applicable.</summary>
        public long DeathTimeMs { get; set; }

        /// <summary>Constructs a new status instance.</summary>
        public ZombieStatus(int id, ZombieType type, WorldPosition position, long spawnTimeMs)
        {
            Id = id;
            Type = type;
            Position = position;
            SpawnTimeMs = spawnTimeMs;
        }
    }
}