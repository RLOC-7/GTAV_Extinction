using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>Defensively read crash inputs (mirrors the legacy probe).</summary>
    public struct HeliCrashState
    {
        public bool Exists;
        public bool Dead;
        public bool Driveable;
        public float Health;
    }

    /// <summary>
    /// World seam behind the helicopter event: recon flight, crash site with
    /// loot crate + guards, wreck blip and notifications. The production
    /// implementation lives in the scheduler (EventManager); tests use fakes
    /// with null entity tokens.
    /// </summary>
    public interface IHelicopterWorld
    {
        /// <summary>Spawn ring point, or null when no ground was found.</summary>
        WorldPosition? RingPoint(WorldPosition center, float minD, float maxD);

        /// <summary>Spawns the recon helicopter; null on failure.</summary>
        Vehicle SpawnVehicle(string model, WorldPosition pos);

        /// <summary>Spawns the pilot; null on failure.</summary>
        Ped SpawnPilot(WorldPosition pos);

        /// <summary>Deletes a helicopter.</summary>
        void DeleteVehicle(Vehicle heli);

        /// <summary>Protects a spawned helicopter or pilot as a mission entity.</summary>
        void MakeMission(Entity entity);

        /// <summary>Seats the pilot (failures swallowed).</summary>
        void SeatPilot(Ped pilot, Vehicle heli);

        /// <summary>Kicks the helicopter toward the player at recon speed.</summary>
        void FlyToward(Vehicle heli, WorldPosition from, WorldPosition dest, float speed);

        /// <summary>True when the helicopter entity exists.</summary>
        bool ExistsVehicle(Vehicle heli);

        /// <summary>Current helicopter position.</summary>
        WorldPosition VehiclePos(Vehicle heli);

        /// <summary>Cooldown-gated noise event (null-safe).</summary>
        void EmitNoise(NoiseType type, WorldPosition pos, float radius);

        /// <summary>Crash probe inputs (total failure reads as not crashed).</summary>
        HeliCrashState GetCrashState(Vehicle heli);

        /// <summary>Ground under the wreck, falling back when probing fails.</summary>
        WorldPosition CrashGround(Vehicle heli, WorldPosition fallback);

        /// <summary>Spawns the wreck crate; null when no model was available.</summary>
        Prop SpawnCrate(WorldPosition ground);

        /// <summary>Deletes the wreck crate.</summary>
        void DeleteCrate(Prop crate);

        /// <summary>Registers the one-shot wreck loot spot; returns its name.</summary>
        string RegisterWreckSpot(WorldPosition ground, long nowMs);

        /// <summary>Removes a wreck loot spot.</summary>
        void RemoveSpot(string spotName);

        /// <summary>Spawns the hostile wreck guards; null when no survivors system.</summary>
        List<Ped> SpawnGuards(WorldPosition target);

        /// <summary>Attaches the crash blip; null when creation failed.</summary>
        Blip AttachCrashBlip(WorldPosition ground);

        /// <summary>Deletes a crash blip.</summary>
        void DeleteBlip(Blip blip);

        /// <summary>Deletes a pilot/guard and unregisters it from the survivor system.</summary>
        void ReleasePed(Ped ped);

        /// <summary>Director-gated event notification.</summary>
        void Notify(string text);

        /// <summary>Director-gated vanilla UI cue.</summary>
        void Cue(string sound, string soundSet);
    }
}
