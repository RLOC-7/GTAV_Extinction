using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World.Events.Adapters
{
    internal sealed class HelicopterWorldAdapter : IHelicopterWorld
    {
        private readonly EventManager _manager;

        public HelicopterWorldAdapter(EventManager manager) { _manager = manager; }

        public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            return _manager.RingPoint(center, minD, maxD);
        }

        public Vehicle SpawnVehicle(string model, WorldPosition pos)
        {
            return _manager.SpawnVehicle(model, pos, 0f);
        }

        public Ped SpawnPilot(WorldPosition pos)
        {
            return _manager.SpawnPed(_manager._heliConfig.PilotModel, pos, 0f);
        }

        public void DeleteVehicle(Vehicle heli)
        {
            try { if (heli != null && heli.Exists()) heli.Delete(); } catch { }
        }

        public void MakeMission(Entity entity)
        {
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
        }

        public void SeatPilot(Ped pilot, Vehicle heli)
        {
            try { pilot.SetIntoVehicle(heli, VehicleSeat.Driver); } catch { }
        }

        public void FlyToward(Vehicle heli, WorldPosition from, WorldPosition dest, float speed)
        {
            try
            {
                var dir = new Vector3(dest.X - from.X, dest.Y - from.Y, 0f);
                float len = dir.Length();
                if (len > 0.01f) dir /= len;
                heli.Velocity = dir * speed;
            }
            catch { }
        }

        public bool ExistsVehicle(Vehicle heli)
        {
            try { return heli != null && heli.Exists(); } catch { return false; }
        }

        public WorldPosition VehiclePos(Vehicle heli) => EventManager.ToWorld(heli.Position);

        public void EmitNoise(NoiseType type, WorldPosition pos, float radius)
        {
            try { _manager.Noise()?.Emit(type, pos, radius); } catch { }
        }

        public Events.HeliCrashState GetCrashState(Vehicle heli)
        {
            try
            {
                bool dead = heli.IsDead;
                bool driveable = true;
                float health = 1000f;
                try { driveable = heli.IsDriveable; } catch { }
                try { health = heli.Health; } catch { }
                return new Events.HeliCrashState { Exists = true, Dead = dead, Driveable = driveable, Health = health };
            }
            catch { return new Events.HeliCrashState { Exists = false, Dead = false, Driveable = true, Health = 1000f }; }
        }

        public WorldPosition CrashGround(Vehicle heli, WorldPosition fallback)
        {
            try
            {
                var p = heli.Position;
                return Extinction.WorldGeometry.GroundClamp(p.X, p.Y, p.Z);
            }
            catch { return fallback; }
        }

        public Prop SpawnCrate(WorldPosition ground)
        {
            return _manager.SpawnCrate(ground, "ch_prop_ch_crate_01a", "prop_mil_crate_01", "ex_prop_crate_closed_bc", "prop_box_wood05a");
        }

        public void DeleteCrate(Prop crate)
        {
            try { if (crate != null && crate.Exists()) crate.Delete(); } catch { }
        }

        public string RegisterWreckSpot(WorldPosition ground, long nowMs)
        {
            var cfg = _manager._heliConfig;
            string spotName = _manager.NextSpotName("HeliWreck", nowMs);
            try
            {
                var loot = _manager.Loot();
                loot?.AddDynamicSpot(spotName, ground, cfg.WreckSpotRadius, cfg.WreckLootTable, cfg.WreckLifeMs, cfg.WreckRolls, oneShot: true, bonusWeapons: cfg.WreckBonusWeapons, moddedChance: cfg.ModdedChance);
            }
            catch (Exception ex) { _manager.Logger.Debug("Heli wreck spot failed: {0}", ex.Message); }
            return spotName;
        }

        public void RemoveSpot(string spotName)
        {
            try { _manager.Loot()?.RemoveSpot(spotName); } catch { }
        }

        public System.Collections.Generic.List<Ped> SpawnGuards(WorldPosition target)
        {
            var cfg = _manager._heliConfig;
            int count = HelicopterPolicy.ClampGuards(cfg.GuardCount);
            if (count <= 0) return new System.Collections.Generic.List<Ped>();
            Survivors.SurvivorManager survivors = null;
            try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return null;
            var guards = new System.Collections.Generic.List<Ped>();
            for (int i = 0; i < count; i++)
            {
                try
                {
                    var p = _manager.RingPoint(target, 3f, 10f) ?? target;
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Military, true, hostile: true, leashRadius: cfg.GuardLeashM);
                    if (ped != null) guards.Add(ped);
                }
                catch (Exception ex) { _manager.Logger.Debug("Heli guard failed: {0}", ex.Message); }
            }
            return guards;
        }

        public Blip AttachCrashBlip(WorldPosition target)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, target.X, target.Y, target.Z);
                blip.Sprite = _manager.ParseBlipSprite(_manager._heliConfig.CrashBlipSprite, BlipSprite.Dead);
                blip.Color = _manager.ParseBlipColor(_manager._heliConfig.CrashBlipColor, BlipColor.Red);
                blip.ShowRoute = true;
                try { blip.IsFlashing = true; } catch { }
                blip.Name = EventText.OrDefault(_manager._heliConfig.CrashBlipName, "Queda de helicoptero");
                return blip;
            }
            catch (Exception ex) { _manager.Logger.Debug("Heli crash blip failed: {0}", ex.Message); return null; }
        }

        public void DeleteBlip(Blip blip)
        {
            try { if (blip != null) blip.Delete(); } catch { }
        }

        public void ReleasePed(Ped ped) => EventManager.DeleteAndUnregister(_manager, ped);

        public void Notify(string text) => _manager.NotifyEvent(text);

        public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);
    }
}
