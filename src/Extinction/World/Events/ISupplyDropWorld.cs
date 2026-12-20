using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using GTA;
using GTA.Math;

namespace Extinction.World.Events
{
    /// <summary>
    /// World seam behind the supply drop: site selection, Titan flyby,
    /// crate physics/landing, guards, loot spots, blips, smoke/flare and
    /// evacuation. The production implementation lives in the scheduler
    /// (EventManager); tests use fakes with null entity tokens.
    /// </summary>
    public interface ISupplyDropWorld : IDropProbes
    {
        /// <summary>False when the loot system is missing (never fires).</summary>
        bool HasLoot();

        /// <summary>Fixed [Airdrop.*] locations for the band pick.</summary>
        IReadOnlyList<AirdropLocation> FixedLocations();

        /// <summary>Spawn ring point, or null when no ground was found.</summary>
        WorldPosition? RingPoint(WorldPosition center, float minD, float maxD);

        /// <summary>Global random map point, or null when none validated.</summary>
        WorldPosition? RandomMapPoint();

        /// <summary>Unique loot-spot name for a drop.</summary>
        string NextSpotName(string prefix, long nowMs);

        /// <summary>Zone-based region name for the announcement.</summary>
        string RegionName(WorldPosition pos);

        /// <summary>Fire-and-forget model streaming request.</summary>
        void PreloadModels(string tierTable);

        /// <summary>Spawns the Titan; null on failure.</summary>
        Vehicle SpawnPlane(WorldPosition start);

        /// <summary>Spawns the Titan pilot; null on failure.</summary>
        Ped SpawnPilot(WorldPosition start);

        /// <summary>Protects a spawned plane/pilot/crate as a mission entity.</summary>
        void MakeMission(Entity entity);

        /// <summary>Seats the pilot (failures swallowed).</summary>
        void SeatPilot(Ped pilot, Vehicle plane);

        /// <summary>Sets the flyby velocity vector.</summary>
        void SetPlaneVelocity(Vehicle plane, float vx, float vy);

        /// <summary>Sets the flyby heading in degrees.</summary>
        void SetPlaneHeading(Vehicle plane, float heading);

        /// <summary>Sets an entity position (false when it failed).</summary>
        bool SetEntityPos(Entity entity, Vector3 pos);

        /// <summary>Current plane position.</summary>
        Vector3 PlanePos(Vehicle plane);

        /// <summary>Current plane velocity.</summary>
        Vector3 PlaneVel(Vehicle plane);

        /// <summary>Keeps the engine on during kinematic guidance.</summary>
        void KeepEngineOn(Vehicle plane, float speed);

        /// <summary>True when a vehicle entity exists.</summary>
        bool ExistsVehicle(Vehicle veh);

        /// <summary>Deletes a plane/Jeep.</summary>
        void DeleteVehicle(Vehicle veh);

        /// <summary>Plain ped delete (no survivor unregister).</summary>
        void DeletePed(Ped ped);

        /// <summary>Spawns the wreck/fall crate from a model chain.</summary>
        Prop SpawnCrateAt(WorldPosition pos, string[] models);

        /// <summary>True when a prop exists.</summary>
        bool ExistsProp(Prop prop);

        /// <summary>Current prop position.</summary>
        Vector3 PropPos(Prop prop);

        /// <summary>Sets a prop position (fall physics + settle).</summary>
        void SetPropPos(Prop prop, Vector3 pos);

        /// <summary>Freezes/unfreezes a crate in place.</summary>
        void SetCrateFrozen(Prop crate, bool frozen);

        /// <summary>Long-range visibility for the crate.</summary>
        void SetLodDist(Prop crate, int dist);

        /// <summary>Releases the crate model after landing.</summary>
        void ReleaseCrateModel(Prop crate);

        /// <summary>Spawns the parachute (null-tolerant).</summary>
        Prop SpawnChute(WorldPosition pos);

        /// <summary>Spawns the ground flare + red ptfx (null-tolerant).</summary>
        Prop SpawnFlare(Prop crate, WorldPosition cratePos);

        /// <summary>Deletes a crate/chute/flare prop.</summary>
        void DeleteProp(Prop prop);

        /// <summary>Starts crate smoke (ptfx handle, -2 fire fallback, -1 fail).</summary>
        int StartSmoke(Prop crate);

        /// <summary>Re-ignites the fire fallback while falling.</summary>
        void RestartFire(Prop crate);

        /// <summary>Stops crate smoke/fire.</summary>
        void StopSmoke(Prop crate, int handle);

        /// <summary>Throws the landing flare (needs the player).</summary>
        void ThrowFlare(Ped player, WorldPosition target);

        /// <summary>Region circle blip (null-tolerant).</summary>
        Blip CreateAreaBlip(WorldPosition ground);

        /// <summary>Yellow coord blip fallback (null-tolerant).</summary>
        Blip AttachDropBlip(WorldPosition ground);

        /// <summary>Entity blip following the crate (null-tolerant).</summary>
        Blip AttachCrateBlip(Prop crate);

        /// <summary>Guard blip (null-tolerant).</summary>
        Blip AttachGuardBlip(Ped ped);

        /// <summary>Deletes a blip.</summary>
        void DeleteBlip(Blip blip);

        /// <summary>Renames a blip (drop timer).</summary>
        void RenameBlip(Blip blip, string name);

        /// <summary>Deletes a guard/hostile and unregisters it.</summary>
        void ReleasePed(Ped ped);

        /// <summary>Spawns the military guard squad (null when no survivors).</summary>
        List<Ped> SpawnGuards(WorldPosition target);

        /// <summary>Spawns the escape Jeep (null-tolerant).</summary>
        Vehicle SpawnJeep(WorldPosition target);

        /// <summary>Live DropHostilesChance knob.</summary>
        double HostilesChance();

        /// <summary>Spawns bandit hostiles around the site (null when no survivors).</summary>
        List<Ped> SpawnHostiles(WorldPosition target, int count);

        /// <summary>Registers the one-shot drop loot spot.</summary>
        void AddSpot(string name, WorldPosition target, float radius, string table, long lifeMs, int rolls, bool oneShot, int bonusWeapons, double moddedChance);

        /// <summary>Moves a spot to the settled ground.</summary>
        void MoveSpot(string name, WorldPosition target, float radius, string table, long lifeMs, int rolls, bool oneShot, int bonusWeapons, double moddedChance);

        /// <summary>Removes a loot spot.</summary>
        void RemoveSpot(string name);

        /// <summary>True when the spot is still lootable.</summary>
        bool IsSpotAvailable(string name, long nowMs);

        /// <summary>Vehicle/gunshot noise event (null-safe).</summary>
        void EmitNoise(NoiseType type, WorldPosition pos, float radius);

        /// <summary>Current player position.</summary>
        WorldPosition PlayerPos(Ped player);

        /// <summary>True when a ped/player exists and is not dead.</summary>
        bool IsAlivePed(Ped ped);

        /// <summary>True when a ped exists (dead or alive).</summary>
        bool ExistsPed(Ped ped);

        /// <summary>True when a vehicle exists and is not dead.</summary>
        bool IsAliveVehicle(Vehicle veh);

        /// <summary>Current vehicle position.</summary>
        WorldPosition VehiclePos(Vehicle veh);

        /// <summary>Current vehicle of a ped (null-tolerant).</summary>
        Vehicle CurrentVehicle(Ped ped);

        /// <summary>Boards a ped into a vehicle seat.</summary>
        void EnterVehicle(Ped ped, Vehicle veh, VehicleSeat seat);

        /// <summary>Orders a rushed drive to the destination.</summary>
        void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed);

        /// <summary>Refunds the scheduler cooldown after an abort.</summary>
        void RefundCooldown();

        /// <summary>Director-gated event notification.</summary>
        void Notify(string text);

        /// <summary>Director-gated vanilla UI cue.</summary>
        void Cue(string sound, string soundSet);

        /// <summary>One-shot Merryweather toast.</summary>
        void ShowToast(string text);

        /// <summary>Plays the Titan engine sound positioned on the vehicle entity.</summary>
        void PlayPlaneEngineSound(Vehicle plane);
    }
}
