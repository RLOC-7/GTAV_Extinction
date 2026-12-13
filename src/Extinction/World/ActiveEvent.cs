using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;

namespace Extinction.World
{
    internal sealed class ActiveEvent
    {
        public WorldEventType Type;
        public long ExpireMs;
        public Ped TargetPed;
        public Ped Pilot;
        public Prop Crate;
        public Prop Chute;
        public Prop FlareProp;
        public long FallStartMs;
        public long LastPhysMs;
        public long LastFlareMs;
        public long FlyStartMs;
        public Vector3 FlyVelocity;
        public float FlyDirX = 1f;
        public float FlyDirY;
        public float PrevAlong;
        public bool PrevAlongValid;
        public bool Prepared;
        public int ReleaseAttempts;
        public long ReleaseTriggerMs;
        public long LastReleaseMs;
        public float RouteStartX;
        public float RouteStartY;
        public float RouteStartZ;
        public bool CrateSettled;
        public long EvacUntilMs;
        public float EvacDestX;
        public float EvacDestY;
        public Vector3 CrateVelocity;
        public int SmokeHandle = -1;
        public string TierTable;
        public int DropRolls;
        public int BonusWeapons;
        public long LastCombatMs;
        public bool Warned60;
        public bool WarnedZone;
        public bool CrateBlipped;
        public long LastBlipNameMs;
        public List<Ped> Peds = new List<Ped>();
        public List<Vehicle> Vehicles = new List<Vehicle>();
        public List<Blip> ExtraBlips = new List<Blip>();
        public List<Blip> GuardBlips = new List<Blip>();
        public Blip Blip;
        public string SpotName;
        public WorldPosition Target;
        public int Phase;
        public long LastNoiseMs;
        public long LastRetaskMs;
        public int WaypointIndex;
        public bool BlipRevealed;
        public int RouteIndex;
    }

}
