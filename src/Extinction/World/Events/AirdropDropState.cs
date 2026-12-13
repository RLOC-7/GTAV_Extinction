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
    /// </summary>
    internal sealed class AirdropDropState
    {
        public WorldPosition Target;
        public readonly List<Vehicle> Vehicles = new List<Vehicle>();
        public Ped Pilot;
        public readonly List<Ped> Peds = new List<Ped>();
        public Blip Blip;
        public readonly List<Blip> ExtraBlips = new List<Blip>();
        public readonly List<Blip> GuardBlips = new List<Blip>();
        public Prop Crate;
        public Prop Chute;
        public Prop FlareProp;
        public string SpotName;
        public string TierTable;
        public int DropRolls;
        public int BonusWeapons;
        public double ModdedChance;
        public AirdropPhase Phase;
        public long ExpireMs;
        public long FallStartMs;
        public long LastPhysMs;
        public long LastFlareMs;
        public long LastBlipNameMs;
        public long LastReleaseMs;
        public int ReleaseAttempts;
        public long ReleaseTriggerMs;
        public long FlyStartMs;
        public Vector3 FlyVelocity;
        public float FlyDirX = 1f;
        public float FlyDirY;
        public float PrevAlong;
        public bool PrevAlongValid;
        public bool Prepared;
        public float RouteStartX;
        public float RouteStartY;
        public float RouteStartZ;
        public Vector3 CrateVelocity;
        public bool CrateSettled;
        public bool CrateBlipped;
        public bool Warned60;
        public bool WarnedZone;
        public long EvacUntilMs;
        public float EvacDestX;
        public float EvacDestY;
        public long LastRetaskMs;
        public int SmokeHandle;
    }
}
