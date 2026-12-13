using System.Collections.Generic;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// World seam behind the raiders event: the persistent HQ (garrison +
    /// supply crates) and the motorized raid. The production implementation
    /// lives in the scheduler (EventManager); tests use fakes with null
    /// entity tokens.
    /// </summary>
    public interface IRaidersWorld : IDropProbes
    {
        /// <summary>Raw [Events] RaidersBase config for parsing.</summary>
        string BaseConfigRaw();

        /// <summary>Spawns one armed raider; null when no model worked.</summary>
        Ped SpawnRaider(WorldPosition pos, float heading, int loadoutIndex);

        /// <summary>Picks a spawn heading in degrees.</summary>
        int PickHeading();

        /// <summary>Creates the HQ blip (null-tolerant).</summary>
        Blip CreateBaseBlip(WorldPosition home);

        /// <summary>Spawns a base crate prop; null on failure.</summary>
        Prop SpawnCrate(WorldPosition pos, string model);

        /// <summary>Snaps a base crate to the ground and freezes it.</summary>
        void SettleCrate(Prop crate, WorldPosition pos);

        /// <summary>Registers a base crate loot spot.</summary>
        void AddCrateSpot(string spotName, WorldPosition pos, float radius, string table, long restockMs);

        /// <summary>Removes a loot spot.</summary>
        void RemoveSpot(string name);

        /// <summary>Attaches a crate blip (null-tolerant).</summary>
        Blip AttachCrateBlip(Prop crate, string table);

        /// <summary>Deletes a blip.</summary>
        void DeleteBlip(Blip blip);

        /// <summary>True when a ped/prop exists (dead or alive).</summary>
        bool ExistsPed(Ped ped);

        /// <summary>True when a ped exists and is not dead (null-safe).</summary>
        bool IsAlivePed(Ped ped);

        /// <summary>True when a prop exists.</summary>
        bool ExistsProp(Prop prop);

        /// <summary>Deletes a raider (plain, no unregister).</summary>
        void DeletePed(Ped ped);

        /// <summary>Deletes a raider and unregisters it.</summary>
        void ReleasePed(Ped ped);

        /// <summary>True when a truck exists (dead or alive).</summary>
        bool ExistsVehicle(Vehicle veh);

        /// <summary>Deletes a crate prop.</summary>
        void DeleteProp(Prop prop);

        /// <summary>Spawn ring point, or null when no ground was found.</summary>
        WorldPosition? RingPoint(WorldPosition center, float minD, float maxD);

        /// <summary>Shelter position when the player has a shelter (raid target).</summary>
        WorldPosition? ShelterTarget();

        /// <summary>Spawns the raid truck; null on failure.</summary>
        Vehicle SpawnVehicle(string model, WorldPosition pos);

        /// <summary>Protects a spawned truck/raider as a mission entity.</summary>
        void MakeMission(Entity entity);

        /// <summary>Creates the raid blip on the truck (null-tolerant).</summary>
        Blip CreateRaidBlip(Vehicle veh);

        /// <summary>True when a truck seat is free.</summary>
        bool IsSeatFree(Vehicle veh, VehicleSeat seat);

        /// <summary>Boards a raider; false when seating failed.</summary>
        bool BoardPed(Ped ped, Vehicle veh, VehicleSeat seat);

        /// <summary>Current driver, or null when there is none.</summary>
        Ped GetDriver(Vehicle veh);

        /// <summary>Orders a rushed drive to the destination.</summary>
        void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed);

        /// <summary>True when a truck exists and is not dead.</summary>
        bool IsAliveVehicle(Vehicle veh);

        /// <summary>Current truck position.</summary>
        WorldPosition VehiclePos(Vehicle veh);

        /// <summary>Orders a raider out of its truck (null/dead-safe).</summary>
        void LeaveVehicle(Ped ped);

        /// <summary>Deletes a raid truck.</summary>
        void DeleteVehicle(Vehicle veh);

        /// <summary>True when a raider sits in a truck (exception-safe false).</summary>
        bool IsInVehicle(Ped ped);

        /// <summary>Orders melee combat against a target.</summary>
        void CombatPed(Ped ped, Ped target);

        /// <summary>Live player ped, or null when unavailable/dead.</summary>
        Ped GetPlayerPed();

        /// <summary>Crate restock lifetime (init-time knob).</summary>
        long CrateRestockMs();

        /// <summary>Director-gated event notification.</summary>
        void Notify(string text);

        /// <summary>Director-gated vanilla UI cue.</summary>
        void Cue(string sound, string soundSet);
    }
}
