using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;

namespace Extinction.World.Events
{
    /// <summary>
    /// Lifecycle of a live supply drop. Replaces the legacy int Phase
    /// (0 flyby, 1 falling, 2 landed, 3 looted, 4 evac).
    /// </summary>
    internal enum AirdropPhase
    {
        Flyby = 0,
        Falling = 1,
        Landed = 2,
        Looted = 3,
        Evac = 4
    }

    /// <summary>
    /// Mutable state of one live supply drop: entity handles and timers
    /// owned by <see cref="SupplyDropEvent"/> while the drop runs.
    /// State is encapsulated: fields are private, mutation goes through
    /// domain methods so callers cannot leave the drop in an invalid state.
    /// </summary>
    internal sealed class AirdropDropState
    {
        private readonly List<Vehicle> _vehicles = new List<Vehicle>();
        private readonly List<Ped> _peds = new List<Ped>();
        private readonly List<Blip> _extraBlips = new List<Blip>();
        private readonly List<Blip> _guardBlips = new List<Blip>();

        public WorldPosition Target { get; private set; }
        public IReadOnlyList<Vehicle> Vehicles => _vehicles;
        public Ped Pilot { get; private set; }
        public IReadOnlyList<Ped> Peds => _peds;
        public Blip Blip { get; private set; }
        public IReadOnlyList<Blip> ExtraBlips => _extraBlips;
        public IReadOnlyList<Blip> GuardBlips => _guardBlips;
        public Prop Crate { get; private set; }
        public Prop Chute { get; private set; }
        public Prop FlareProp { get; private set; }
        public string SpotName { get; private set; }
        public string TierTable { get; private set; }
        public int DropRolls { get; private set; }
        public int BonusWeapons { get; private set; }
        public double ModdedChance { get; private set; }
        public AirdropPhase Phase { get; private set; }
        public long ExpireMs { get; private set; }
        public long FallStartMs { get; private set; }
        public long LastPhysMs { get; private set; }
        public long LastFlareMs { get; private set; }
        public long LastBlipNameMs { get; private set; }
        public long LastReleaseMs { get; private set; }
        public int ReleaseAttempts { get; private set; }
        public long ReleaseTriggerMs { get; private set; }
        public long FlyStartMs { get; private set; }
        public Vector3 FlyVelocity { get; private set; }
        public float FlyDirX { get; private set; }
        public float FlyDirY { get; private set; }
        public float PrevAlong { get; private set; }
        public bool PrevAlongValid { get; private set; }
        public bool Prepared { get; private set; }
        public float RouteStartX { get; private set; }
        public float RouteStartY { get; private set; }
        public float RouteStartZ { get; private set; }
        public Vector3 CrateVelocity { get; private set; }
        public bool CrateSettled { get; private set; }
        public bool CrateBlipped { get; private set; }
        public bool Warned60 { get; private set; }
        public bool WarnedZone { get; private set; }
        public long EvacUntilMs { get; private set; }
        public float EvacDestX { get; private set; }
        public float EvacDestY { get; private set; }
        public long LastRetaskMs { get; private set; }
        public int SmokeHandle { get; private set; }

        // ---- Domain mutation methods ----

        public void SetTarget(WorldPosition target) => Target = target;

        public void AddVehicle(Vehicle veh) => _vehicles.Add(veh);
        public void RemoveVehicle(Vehicle veh) => _vehicles.Remove(veh);
        public void ClearVehicles() => _vehicles.Clear();

        public void SetPilot(Ped pilot) => Pilot = pilot;

        public void AddPed(Ped ped) => _peds.Add(ped);
        public void ClearPeds() => _peds.Clear();

        public void SetBlip(Blip blip) => Blip = blip;

        public void AddExtraBlip(Blip blip) => _extraBlips.Add(blip);
        public void ClearExtraBlips() => _extraBlips.Clear();

        public void AddGuardBlip(Blip blip) => _guardBlips.Add(blip);
        public void ClearGuardBlips() => _guardBlips.Clear();
        public void RemoveGuardBlipAt(int index) => _guardBlips.RemoveAt(index);

        public void SetCrate(Prop crate) => Crate = crate;
        public void SetChute(Prop chute) => Chute = chute;
        public void SetFlareProp(Prop flare) => FlareProp = flare;

        public void SetSpotName(string name) => SpotName = name;
        public void SetTierTable(string table) => TierTable = table;
        public void SetDropRolls(int rolls) => DropRolls = rolls;
        public void SetBonusWeapons(int weapons) => BonusWeapons = weapons;
        public void SetModdedChance(double chance) => ModdedChance = chance;

        public void SetPhase(AirdropPhase phase) => Phase = phase;

        public void SetExpireMs(long ms) => ExpireMs = ms;
        public void SetFallStartMs(long ms) => FallStartMs = ms;
        public void SetLastPhysMs(long ms) => LastPhysMs = ms;
        public void SetLastFlareMs(long ms) => LastFlareMs = ms;
        public void SetLastBlipNameMs(long ms) => LastBlipNameMs = ms;
        public void SetLastReleaseMs(long ms) => LastReleaseMs = ms;

        public void IncrementReleaseAttempts() => ReleaseAttempts++;
        public void SetReleaseTriggerMs(long ms) => ReleaseTriggerMs = ms;

        public void SetFlyStartMs(long ms) => FlyStartMs = ms;
        public void SetFlyVelocity(Vector3 vel) => FlyVelocity = vel;
        public void SetFlyDir(float x, float y) { FlyDirX = x; FlyDirY = y; }
        public void SetPrevAlong(float along, bool valid) { PrevAlong = along; PrevAlongValid = valid; }
        public void SetPrepared(bool prepared) => Prepared = prepared;

        public void SetRouteStart(float x, float y, float z) { RouteStartX = x; RouteStartY = y; RouteStartZ = z; }
        public void SetCrateVelocity(Vector3 vel) => CrateVelocity = vel;

        public void SetCrateSettled(bool settled) => CrateSettled = settled;
        public void SetCrateBlipped(bool blipped) => CrateBlipped = blipped;
        public void SetWarned60(bool warned) => Warned60 = warned;
        public void SetWarnedZone(bool warned) => WarnedZone = warned;

        public void SetEvacDestination(long untilMs, float x, float y)
        {
            EvacUntilMs = untilMs;
            EvacDestX = x;
            EvacDestY = y;
        }

        public void SetLastRetaskMs(long ms) => LastRetaskMs = ms;
        public void SetSmokeHandle(int handle) => SmokeHandle = handle;
    }
}
