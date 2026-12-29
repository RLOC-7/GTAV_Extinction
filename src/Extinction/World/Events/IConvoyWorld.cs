using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// World seam behind the convoy event: live tuning, formation ground,
    /// vehicle + crew lifecycle, driving/combat orders, cargo blips, blast
    /// noise and notifications. The production implementation lives in the
    /// scheduler (EventManager); tests use fakes with null entity tokens.
    /// </summary>
    public interface IConvoyWorld : IHostileMotorizedWorld
    {
        /// <summary>Live convoy lifetime.</summary>
        long GetLifeMs();

        /// <summary>Live update tuning (detect/reveal/retask/waypoint/escape).</summary>
        ConvoyUpdateTuning GetUpdateTuning();

        /// <summary>Ground probe for a formation slot (falls back to the slot).</summary>
        WorldPosition FormationGround(WorldPosition slot);

        /// <summary>Picks the spawn heading in degrees.</summary>
        int PickHeading();

        /// <summary>Spawns a convoy vehicle; null on failure.</summary>
        Vehicle SpawnVehicle(string model, WorldPosition pos, int heading);

        /// <summary>Protects a spawned ped or vehicle as a mission entity.</summary>
        void MakeMission(Entity entity);

        /// <summary>True when a vehicle seat is free.</summary>
        bool IsSeatFree(Vehicle veh, VehicleSeat seat);

        /// <summary>Spawns one marine trooper; null on failure.</summary>
        Ped SpawnTrooper(WorldPosition pos);

        /// <summary>Picks the loadout gun for a crew slot (may throw when empty).</summary>
        WeaponHash PickGun(int index);

        /// <summary>Arms a trooper; false when giving failed (index advances only on success).</summary>
        bool ArmTrooper(Ped ped, WeaponHash gun);

        /// <summary>Seats a trooper; false when seating failed.</summary>
        bool SeatPed(Ped ped, Vehicle veh, VehicleSeat seat);

        /// <summary>Current driver, or null when there is none.</summary>
        Ped GetDriver(Vehicle veh);

        /// <summary>Orders a rushed drive to the destination.</summary>
        void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed);

        /// <summary>Zone-based region name for the announcement.</summary>
        string RegionName(WorldPosition pos);

        /// <summary>Creates the cargo blip; null when the cargo is gone or creation failed.</summary>
        Blip CreateCargoBlip(Vehicle cargo);

        /// <summary>Creates an escort-vehicle hostile blip; null on failure.</summary>
        Blip CreateHostileVehicleBlip(Vehicle veh);

        /// <summary>Deletes a convoy blip.</summary>
        void DeleteBlip(Blip blip);

        /// <summary>True when a vehicle entity exists.</summary>
        bool ExistsVehicle(Vehicle veh);

        /// <summary>True when a vehicle exists and is not dead.</summary>
        bool IsAliveVehicle(Vehicle veh);

        /// <summary>True when a vehicle is missing or dead.</summary>
        bool IsVehicleGone(Vehicle veh);

        /// <summary>Current vehicle position.</summary>
        WorldPosition VehiclePos(Vehicle veh);

        /// <summary>True when a trooper exists and is not dead (null-safe).</summary>
        bool IsAlivePed(Ped ped);

        /// <summary>Orders a trooper out of its vehicle (null/dead-safe).</summary>
        void DismountPed(Ped ped);

        /// <summary>Orders melee combat against a target.</summary>
        void CombatPed(Ped ped, Ped target);

        /// <summary>Live player ped, or null when unavailable/dead.</summary>
        Ped GetPlayerPed();

        /// <summary>Gunshot noise when the cargo blows (radius gated by caller).</summary>
        void BlastNoise(WorldPosition anchor, float radius);

        /// <summary>Deletes a convoy vehicle.</summary>
        void DeleteVehicle(Vehicle veh);

        /// <summary>Deletes a trooper and unregisters it from the survivor system.</summary>
        void ReleasePed(Ped ped);

        /// <summary>Director-gated event notification.</summary>
        void Notify(string text);

        /// <summary>Director-gated vanilla UI cue.</summary>
        void Cue(string sound, string soundSet);
    }
}
