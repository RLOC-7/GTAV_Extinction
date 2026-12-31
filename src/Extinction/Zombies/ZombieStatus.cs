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

        /// <summary>Last positions where the target was known to be, newest first.</summary>
        public System.Collections.Generic.List<WorldPosition> LastKnownTargetPositions { get; } = new System.Collections.Generic.List<WorldPosition>();

        /// <summary>Most recent known target position (shortcut for LastKnownTargetPositions[0]).</summary>
        public WorldPosition LastKnownTargetPosition
        {
            get => LastKnownTargetPositions.Count > 0 ? LastKnownTargetPositions[0] : WorldPosition.Zero;
            set
            {
                if (LastKnownTargetPositions.Count > 0 && LastKnownTargetPositions[0].Equals(value)) return;
                LastKnownTargetPositions.Insert(0, value);
                while (LastKnownTargetPositions.Count > MemorySize) LastKnownTargetPositions.RemoveAt(LastKnownTargetPositions.Count - 1);
            }
        }

        /// <summary>Game-clock millisecond the zombie was spawned.</summary>
        public long SpawnTimeMs { get; }

        /// <summary>Type of the last noise heard.</summary>
        public ZombieNoiseType LastHeardNoiseType { get; set; }

        /// <summary>Position of the last noise heard.</summary>
        public WorldPosition LastHeardNoisePosition { get; set; }

        /// <summary>Game-clock millisecond the last noise was heard.</summary>
        public long LastHeardNoiseMs { get; set; }

        /// <summary>True when the target was last seen sneaking (quiet movement).</summary>
        public bool TargetWasSneaking { get; set; }

        /// <summary>Maximum number of last-known target positions the zombie remembers.</summary>
        public int MemorySize { get; set; } = 3;

        /// <summary>Game-clock millisecond of the last AI update.</summary>
        public long LastUpdateMs { get; set; }

        /// <summary>Game-clock millisecond of the last AI state-machine update (distributed across ticks).</summary>
        public long LastAIUpdateMs { get; set; }

        /// <summary>Game-clock millisecond of the last damage received.</summary>
        public long LastDamageTimeMs { get; set; }

        /// <summary>Game-clock millisecond the zombie died, when applicable.</summary>
        public long DeathTimeMs { get; set; }

        /// <summary>Whether this death was already processed for get-up-again.</summary>
        public bool DeathProcessed { get; set; }

        /// <summary>How many times this zombie already got back up.</summary>
        public int ReviveCount { get; set; }

        /// <summary>Game-clock millisecond a scheduled revive fires.</summary>
        public long ReviveAtMs { get; set; }

        public bool HasScheduledRevive { get; set; }

        /// <summary>True for debug-spawned zombies: their kills grant no XP.</summary>
        public bool IsDebugSpawn { get; set; }

        /// <summary>
        /// True while the zombie belongs to a horde. Horde members skip the
        /// distance culling so a migrating horde does not fall apart.
        /// </summary>
        public bool IsHordeMember { get; set; }

        /// <summary>Owning horde id (-1 when none); preserved across re-queues.</summary>
        public int HordeId { get; set; } = -1;

        /// <summary>
        /// Optional world point the horde wants this zombie to walk toward.
        /// Consumed as a heard noise so members naturally flock to the horde
        /// center. Null when no horde is pulling the zombie.
        /// </summary>
        public WorldPosition? FollowPoint { get; set; }

        /// <summary>Game-clock millisecond before which a screamer cannot scream again.</summary>
        public long NextScreamMs { get; set; }

        public bool HasScreamCooldown { get; set; }

        /// <summary>Audible scream queued until the shared voice channel is available.</summary>
        public bool PendingScreamAudio { get; set; }

        /// <summary>Damage multiplier applied on the next swing (1 = normal).</summary>
        public double DamageDealtScale { get; set; } = 1.0;

        /// <summary>Game handle of the current target ped (-1 when none).</summary>
        public int TargetPedHandle { get; set; } = -1;

        /// <summary>Whether the current target is the player.</summary>
        public bool TargetIsPlayer { get; set; }

        /// <summary>Whether the current target is dead (feeding, not fighting).</summary>
        public bool TargetIsDead { get; set; }

        /// <summary>Game-clock millisecond before which no new target scan runs.</summary>
        public long NextTargetScanMs { get; set; }

        public bool HasTargetScanSchedule { get; set; }

        /// <summary>Game-clock millisecond before which the cached sight check is reused.</summary>
        public long NextLosCheckMs { get; set; }

        public bool HasLosCheck { get; set; }

        /// <summary>Last line-of-sight result (true = clear).</summary>
        public bool LastLosResult { get; set; }

        /// <summary>Game-clock millisecond the target was last seen clearly (0 = never).</summary>
        public long LastSeenTargetMs { get; set; }

        /// <summary>Game-clock millisecond feeding on the current corpse started.</summary>
        public long FeedingSinceMs { get; set; }

        public bool HasFeedingSince { get; set; }

        /// <summary>True after this zombie landed its jumping tackle (once per instance).</summary>
        public bool Tackled { get; set; }

        /// <summary>Game-clock millisecond the player last saw this zombie.</summary>
        public long LastSeenMs { get; set; }

        public bool HasBeenSeen { get; set; }

        /// <summary>Game-clock millisecond until which culling is suspended.</summary>
        public long ExemptUntilMs { get; set; }

        public bool HasDespawnExemption { get; set; }

        /// <summary>True after this chase already howled for the pack.</summary>
        public bool PackHowled { get; set; }

        /// <summary>Last position where chase progress was observed.</summary>
        public WorldPosition LastProgressPosition { get; set; }

        /// <summary>Game-clock millisecond progress was last observed.</summary>
        public long LastProgressMs { get; set; }

        /// <summary>True while orbiting an obstacle instead of pushing into it.</summary>
        public bool IsOrbiting { get; set; }

        /// <summary>Current orbit direction (+1/-1).</summary>
        public int OrbitDirection { get; set; } = 1;

        /// <summary>Game-clock millisecond to flip the orbit direction.</summary>
        public long OrbitNextSwitchMs { get; set; }

        /// <summary>Point where the zombie got stuck and orbits around.</summary>
        public WorldPosition OrbitAnchor { get; set; }

        /// <summary>Game-clock millisecond orbiting started.</summary>
        public long OrbitStartedMs { get; set; }

        /// <summary>Game-clock millisecond unreachable height was first seen.</summary>
        public long HeightStuckSinceMs { get; set; }

        public bool HasHeightStuckTimer { get; set; }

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