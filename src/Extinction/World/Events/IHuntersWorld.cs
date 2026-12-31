using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// World seam behind the hunters event: survivor services, live tuning,
    /// street snapping, car + crew lifecycle, driving orders, blips and
    /// notifications. The production implementation lives in the scheduler
    /// (EventManager); tests use fakes with null entity tokens.
    /// </summary>
    public interface IHuntersWorld : IHostileMotorizedWorld
    {
        /// <summary>False when the survivor system is missing (never fires).</summary>
        bool HasSurvivors { get; }

        /// <summary>Live fire tuning (ring/squad/life).</summary>
        HuntersFireTuning GetFireTuning();

        /// <summary>Live update tuning (dissolve/arrive/retask).</summary>
        HuntersUpdateTuning GetUpdateTuning();

        /// <summary>Spawn ring point, or null when no ground was found.</summary>
        WorldPosition? RingPoint(WorldPosition center, float minD, float maxD);

        /// <summary>Snaps a ring point to a drivable street position.</summary>
        WorldPosition SnapForVehicle(WorldPosition ring, float refZ);

        /// <summary>Picks the squad car model (non-empty list).</summary>
        string PickCarModel(string[] models);

        /// <summary>Picks the spawn heading in degrees.</summary>
        int PickHeading();

        /// <summary>Spawns the squad car; null on failure.</summary>
        Vehicle SpawnVehicle(string model, WorldPosition pos, int heading);

        /// <summary>Protects a spawned ped or vehicle as a mission entity.</summary>
        void MakeMission(Entity entity);

        /// <summary>Creates the squad blip on the car; null when creation failed.</summary>
        Blip CreateVehicleBlip(Vehicle veh);

        /// <summary>Deletes a squad blip.</summary>
        void DeleteBlip(Blip blip);

        /// <summary>True when a squad car seat is free.</summary>
        bool IsSeatFree(Vehicle veh, VehicleSeat seat);

        /// <summary>Spawns one bandit hunter; null on failure.</summary>
        Ped SpawnHunter(WorldPosition pos);

        /// <summary>Boards a hunter; false when seating failed.</summary>
        bool BoardPed(Ped ped, Vehicle veh, VehicleSeat seat);

        /// <summary>Current driver, or null when there is none.</summary>
        Ped GetDriver(Vehicle veh);

        /// <summary>Orders a rushed drive to the destination.</summary>
        void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed);

        /// <summary>True when a hunter exists and is not dead (null-safe).</summary>
        bool IsAlivePed(Ped ped);

        /// <summary>True when a squad car exists and is not dead.</summary>
        bool IsAliveVehicle(Vehicle veh);

        /// <summary>Current squad car position.</summary>
        WorldPosition VehiclePos(Vehicle veh);

        /// <summary>Orders a hunter out of its vehicle (null/dead-safe).</summary>
        void LeaveVehicle(Ped ped);

        /// <summary>Deletes a squad car.</summary>
        void DeleteVehicle(Vehicle veh);

        /// <summary>Deletes a hunter and unregisters it from the survivor system.</summary>
        void ReleasePed(Ped ped);

        /// <summary>Director-gated event notification.</summary>
        void Notify(string text);

        /// <summary>Director-gated vanilla UI cue.</summary>
        void Cue(string sound, string soundSet);
    }
}
