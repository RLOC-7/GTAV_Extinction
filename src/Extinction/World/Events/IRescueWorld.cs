using Extinction.Core;
using Extinction.Zombies;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// World seam behind the rescue event: survivor/zombie services, spawn
    /// ring, rescue-target lifecycle, blips, threat scans, rewards and
    /// notifications. The production implementation lives in the scheduler
    /// (EventManager); tests use fakes with null peds/blips.
    /// </summary>
    public interface IRescueWorld
    {
        /// <summary>False when the survivor or zombie system is missing (never fires).</summary>
        bool HasServices { get; }

        /// <summary>Spawn ring point, or null when no ground was found.</summary>
        WorldPosition? RingPoint(WorldPosition center, float minD, float maxD);

        /// <summary>Free population slots for the attackers.</summary>
        int Headroom { get; }

        /// <summary>Spawns the besieged survivor; null on failure.</summary>
        Ped SpawnTarget(WorldPosition pos, long nowMs);

        /// <summary>Threat-weighted zombie type for one attacker.</summary>
        ZombieType PickThreatType();

        /// <summary>Queues one attacker; false when the queue refused it.</summary>
        bool QueueSpawn(ZombieType type, WorldPosition position);

        /// <summary>Besieged-survivor scream that pulls zombies/hordes in.</summary>
        void Scream(WorldPosition position, float radius);

        /// <summary>Creates the styled rescue blip; null when creation failed.</summary>
        Blip CreateBlip(WorldPosition pos);

        /// <summary>Deletes a rescue blip.</summary>
        void DeleteBlip(Blip blip);

        /// <summary>True when the rescue target exists and is alive.</summary>
        bool TargetAlive(Ped target);

        /// <summary>Current rescue-target position.</summary>
        WorldPosition TargetPos(Ped target);

        /// <summary>True when a converted zombie is within radius of a position.</summary>
        bool HasConvertedThreat(WorldPosition around, float radius);

        /// <summary>Pays the gold/bandage reward (each gated by its own config).</summary>
        void Reward(int gold, int bandages);

        /// <summary>Awards rescue XP.</summary>
        void AddRescueXp();

        /// <summary>
        /// Releases a rescue target: followers are kept, the rest are
        /// deleted and unregistered (matches the old shared cleanup).
        /// </summary>
        void ReleaseTarget(Ped target);

        /// <summary>Director-gated event notification.</summary>
        void Notify(string text);

        /// <summary>Director-gated vanilla UI cue.</summary>
        void Cue(string sound, string soundSet);
    }
}
