using System;
using Extinction.Core;
using Extinction.Noise;
using Extinction.Zombies;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World.Events.Adapters
{
    internal sealed class RescueWorldAdapter : IRescueWorld
    {
        private readonly EventManager _manager;

        public RescueWorldAdapter(EventManager manager) { _manager = manager; }

        public bool HasServices
        {
            get
            {
                Survivors.SurvivorManager survivors = null;
                try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                return survivors != null && _manager.Zombies() != null;
            }
        }

        public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            return _manager.RingPoint(center, minD, maxD);
        }

        public int Headroom
        {
            get
            {
                var zombies = _manager.Zombies();
                if (zombies == null) return 0;
                return zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
            }
        }

        public Ped SpawnTarget(WorldPosition pos, long nowMs)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return null;
            try { return survivors.SpawnRescueTarget(pos, nowMs); } catch { return null; }
        }

        public ZombieType PickThreatType() => _manager.Zombies().PickThreatType();

        public bool QueueSpawn(ZombieType type, WorldPosition position)
        {
            return _manager.Zombies().QueueSpawn(type, position, isHordeMember: false);
        }

        public void Scream(WorldPosition position, float radius)
        {
            _manager.Noise()?.Emit(NoiseType.Scream, position, radius);
        }

        public Blip CreateBlip(WorldPosition pos)
        {
            try
            {
                var rblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, pos.X, pos.Y, pos.Z);
                rblip.Sprite = _manager.ParseBlipSprite(_manager._rescue.BlipSprite, BlipSprite.Standard);
                rblip.Color = _manager.ParseBlipColor(_manager._rescue.BlipColor, BlipColor.Green);
                rblip.ShowRoute = true;
                try { rblip.IsShortRange = false; } catch { }
                rblip.Name = EventText.OrDefault(_manager._rescue.BlipName, "Resgate");
                return rblip;
            }
            catch (Exception ex) { _manager.Logger.Debug("Rescue blip failed: {0}", ex.Message); return null; }
        }

        public void DeleteBlip(Blip blip)
        {
            try { if (blip != null) blip.Delete(); } catch { }
        }

        public bool TargetAlive(Ped target)
        {
            try { return target != null && target.Exists() && !target.IsDead; } catch { return false; }
        }

        public WorldPosition TargetPos(Ped target) => EventManager.ToWorld(target.Position);

        public bool HasConvertedThreat(WorldPosition around, float radius)
        {
            var zombies = _manager.Zombies();
            if (zombies == null) return false;
            try
            {
                foreach (var ped in GTA.World.GetNearbyPeds(ToVector(around), radius))
                {
                    try
                    {
                        if (ped != null && ped.Exists() && !ped.IsDead && zombies.IsPedConverted(ped))
                        {
                            return true;
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return false;
        }

        public void Reward(int gold, int bandages)
        {
            try
            {
                var survival = _manager._context.Services.Resolve<Survival.SurvivalManager>();
                if (survival != null)
                {
                    if (gold > 0) survival.TryAddCapped("Gold", gold);
                    if (bandages > 0) survival.TryAddCapped("Bandage", bandages);
                }
            }
            catch { }
        }

        public void AddRescueXp()
        {
            try
            {
                var progression = _manager._context.Services.Resolve<Progression.ProgressionManager>();
                progression?.AddRescueXp();
            }
            catch { }
        }

        public void ReleaseTarget(Ped target)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            try
            {
                if (target == null) return;
                int handle = target.Handle;
                bool follower = false;
                try { follower = survivors != null && survivors.IsFollower(handle); } catch { }
                if (!follower && target.Exists()) target.Delete();
                if (!follower) survivors?.UnregisterPed(handle);
            }
            catch { }
        }

        public void Notify(string text) => _manager.NotifyEvent(text);

        public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);

        private static Vector3 ToVector(WorldPosition pos)
        {
            return new Vector3(pos.X, pos.Y, pos.Z);
        }
    }
}
