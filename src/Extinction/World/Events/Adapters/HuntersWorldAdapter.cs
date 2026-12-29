using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World.Events.Adapters
{
    internal sealed class HuntersWorldAdapter : IHuntersWorld
    {
        private readonly EventManager _manager;
        private readonly HostileMotorizedAdapter _hostile;

        public HuntersWorldAdapter(EventManager manager)
        {
            _manager = manager;
            _hostile = new HostileMotorizedAdapter(manager);
        }

        public bool HasSurvivors
        {
            get
            {
                Survivors.SurvivorManager survivors = null;
                try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                return survivors != null;
            }
        }

        public Events.HuntersFireTuning GetFireTuning()
        {
            var cfg = _manager._context.Configuration;
            float ringMin = Math.Max(40f, (float)cfg.GetDouble("Events", "HuntersRingMin", 150.0));
            int squadMin = Math.Max(1, Math.Min(
                HuntersPolicy.MaxVehicleCrew,
                cfg.GetInt("Events", "HuntersSquadMin", 3)));
            return new Events.HuntersFireTuning
            {
                RingMin = ringMin,
                RingMax = Math.Max(ringMin + 10f, (float)cfg.GetDouble("Events", "HuntersRingMax", 400.0)),
                SquadMin = squadMin,
                SquadMax = Math.Max(squadMin, Math.Min(
                    HuntersPolicy.MaxVehicleCrew,
                    cfg.GetInt("Events", "HuntersSquadMax", 4))),
                LifeMs = Math.Max(60000, cfg.GetInt("Events", "HuntersLifeMs", 600000))
            };
        }

        public Events.HuntersUpdateTuning GetUpdateTuning()
        {
            var cfg = _manager._context.Configuration;
            return new Events.HuntersUpdateTuning
            {
                DissolveDistance = Math.Max(100f, (float)cfg.GetDouble("Events", "HuntersDissolveDistance", 500.0)),
                ArriveRadius = Math.Max(5f, (float)cfg.GetDouble("Events", "HuntersArriveRadius", 25.0)),
                RetaskMs = Math.Max(1000, cfg.GetInt("Events", "HuntersRetaskMs", 5000))
            };
        }

        public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            return _manager.RingPoint(center, minD, maxD);
        }

        public WorldPosition SnapForVehicle(WorldPosition ring, float refZ)
        {
            var ground = Extinction.WorldGeometry.TryGetOpenLanding(ring.X, ring.Y, refZ);
            // Snap vehicle to nearest street so it can drive (fixes off-road spawns)
            try
            {
                var street = GTA.World.GetNextPositionOnStreet(new Vector3(ground.X, ground.Y, ground.Z));
                if (street != Vector3.Zero) ground = EventManager.ToWorld(street);
            }
            catch { }
            return ground;
        }

        public string PickCarModel(string[] models) => models[_manager._rng.Next(models.Length)];

        public int PickHeading() => _manager._rng.Next(360);

        public Vehicle SpawnVehicle(string model, WorldPosition pos, int heading)
        {
            return _manager.SpawnVehicle(model, pos, heading);
        }

        public void MakeMission(Entity entity)
        {
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
        }

        public Blip CreateVehicleBlip(Vehicle veh)
        {
            try
            {
                var vblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, veh.Handle);
                vblip.Sprite = BlipSprite.Standard;
                vblip.Color = _manager.ParseBlipColor(_manager._hunters.BlipColor, BlipColor.Red);
                vblip.Name = EventText.OrDefault(_manager._hunters.BlipName, "Ca├ºadores");
                return vblip;
            }
            catch (Exception ex) { _manager.Logger.Debug("Hunters blip failed: {0}", ex.Message); return null; }
        }

        public void DeleteBlip(Blip blip)
        {
            try { if (blip != null) blip.Delete(); } catch { }
        }

        public bool IsSeatFree(Vehicle veh, VehicleSeat seat)
        {
            try { return veh.IsSeatFree(seat); } catch { return false; }
        }

        public Ped SpawnHunter(WorldPosition pos)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return null;
            try
            {
                var hunter = survivors.SpawnAt(pos, Survivors.SurvivorType.Bandit, false);
                if (hunter != null) _hostile.ApplyHostileAttitude(hunter);
                return hunter;
            }
            catch { return null; }
        }

        public bool BoardPed(Ped ped, Vehicle veh, VehicleSeat seat)
        {
            try
            {
                ped.SetIntoVehicle(veh, seat);
                return true;
            }
            catch (Exception ex) { _manager.Logger.Debug("Hunters board failed: {0}", ex.Message); return false; }
        }

        public Ped GetDriver(Vehicle veh)
        {
            try { return veh.Driver; } catch { return null; }
        }

        public void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
        {
            try { driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), speed, 5f, DrivingStyle.Rushed); }
            catch (Exception ex) { _manager.Logger.Debug("Hunters drive failed: {0}", ex.Message); }
        }

        public bool IsAlivePed(Ped ped)
        {
            try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
        }

        public bool IsAliveVehicle(Vehicle veh)
        {
            try { return veh != null && veh.Exists() && !veh.IsDead; } catch { return false; }
        }

        public WorldPosition VehiclePos(Vehicle veh) => EventManager.ToWorld(veh.Position);

        public void LeaveVehicle(Ped ped)
        {
            try
            {
                if (ped == null || !ped.Exists() || ped.IsDead) return;
                Vehicle v = null;
                try { v = ped.CurrentVehicle; } catch { }
                if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
            }
            catch { }
        }

        public void DeleteVehicle(Vehicle veh)
        {
            try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
        }

        public void ReleasePed(Ped ped) => EventManager.DeleteAndUnregister(_manager, ped);

        public void Notify(string text) => _manager.NotifyEvent(text);

        public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);

        // Shared hostile motorized seam (IHostileMotorizedWorld).
        public Events.HostileMotorizedTuning GetHostileTuning()
        {
            var cfg = _manager._hunters;
            return new Events.HostileMotorizedTuning
            {
                BlipEnabled = cfg.HostileBlipEnabled,
                DeleteRangeM = cfg.HostileDeleteRangeM,
                PedGroupMax = cfg.HostilePedGroupMax
            };
        }

        public Blip CreatePedBlip(Ped ped) => _hostile.CreatePedBlip(ped);

        public void SetBlipAlpha(Blip blip, int alpha) => _hostile.SetBlipAlpha(blip, alpha);

        public void BindHostileGroup(Ped leader, IReadOnlyList<Ped> members, int maxMembers)
        {
            _hostile.BindGroup(leader, members, maxMembers);
        }

        public void ReleaseHostileGroup(Ped leader) => _hostile.ReleaseGroup(leader);

        public bool IsInVehicle(Ped ped) => _hostile.IsInVehicle(ped);

        public bool IsInCombat(Ped ped) => _hostile.IsInCombat(ped);

        public WorldPosition PedPos(Ped ped) => _hostile.PedPos(ped);
    }
}
