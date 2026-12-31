using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World.Events.Adapters
{
    internal sealed class ConvoyWorldAdapter : IConvoyWorld
    {
        private readonly EventManager _manager;
        private readonly HostileMotorizedAdapter _hostile;

        public ConvoyWorldAdapter(EventManager manager)
        {
            _manager = manager;
            _hostile = new HostileMotorizedAdapter(manager);
        }

        public long GetLifeMs()
        {
            return Math.Max(300000, _manager._context.Configuration.GetInt("Events", "ConvoyLifeMs", 1800000));
        }

        public Events.ConvoyUpdateTuning GetUpdateTuning()
        {
            var cfg = _manager._context.Configuration;
            return new Events.ConvoyUpdateTuning
            {
                DetectM = Math.Max(20f, (float)cfg.GetDouble("Events", "ConvoyDetectionM", 100.0)),
                RevealM = Math.Max(50f, (float)cfg.GetDouble("Events", "ConvoyBlipRevealM", 150.0)),
                RetaskMs = Math.Max(1000, cfg.GetInt("Events", "ConvoyRetaskMs", 5000)),
                WaypointRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "ConvoyWaypointRadius", 30.0)),
                EscapeRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "ConvoyEscapeRadius", 30.0))
            };
        }

        public WorldPosition FormationGround(WorldPosition slot)
        {
            return Extinction.WorldGeometry.TryGetGround(slot.X, slot.Y, slot.Z) ?? slot;
        }

        public int PickHeading() => _manager._rng.Next(360);

        public Vehicle SpawnVehicle(string model, WorldPosition pos, int heading)
        {
            return _manager.SpawnVehicle(model, pos, heading);
        }

        public void MakeMission(Entity entity)
        {
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
        }

        public bool IsSeatFree(Vehicle veh, VehicleSeat seat)
        {
            try { return veh.IsSeatFree(seat); } catch { return false; }
        }

        public Ped SpawnTrooper(WorldPosition pos)
        {
            try
            {
                string skin = HostileLoadoutPolicy.PickSkin(_manager._rng.NextDouble(), true);
                var ped = _manager.SpawnPed(skin, pos, 0f) ?? _manager.SpawnPed(_manager._convoy.CrewModel, pos, 0f);
                if (ped != null) _hostile.ApplyHostileAttitude(ped);
                return ped;
            }
            catch { return null; }
        }

        public WeaponHash PickGun(int index) => _manager._convoyGuns[index % _manager._convoyGuns.Length];

        public bool ArmTrooper(Ped ped, WeaponHash gun)
        {
            try
            {
                Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, (uint)gun, _manager._convoy.Ammo, false, true);
                var stats = HostileLoadoutPolicy.RollStats(_manager._rng.NextDouble(), true);
                ped.MaxHealth = 200;
                ped.Health = 200;
                ped.Armor = stats.Armor;
                ped.Accuracy = stats.Accuracy;
                Function.Call(Hash.SET_PED_SHOOT_RATE, ped, stats.ShootRate);
                Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped, stats.CombatAbility);
                try { Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX, ped, (uint)gun, stats.TintIndex); } catch { }
                foreach (uint comp in HostileLoadoutPolicy.GetAttachmentsFor(gun))
                {
                    try { Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, ped, (uint)gun, comp); } catch { }
                }
                return true;
            }
            catch { return false; }
        }

        public bool SeatPed(Ped ped, Vehicle veh, VehicleSeat seat)
        {
            try
            {
                ped.SetIntoVehicle(veh, seat);
                return true;
            }
            catch (Exception ex) { _manager.Logger.Debug("Convoy board failed: {0}", ex.Message); return false; }
        }

        public Ped GetDriver(Vehicle veh)
        {
            try { return veh.Driver; } catch { return null; }
        }

        public void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
        {
            try { driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), speed, 5f, DrivingStyle.Rushed); }
            catch (Exception ex) { _manager.Logger.Debug("Convoy drive failed: {0}", ex.Message); }
        }

        public string RegionName(WorldPosition pos) => _manager.RegionName(pos);

        public Blip CreateCargoBlip(Vehicle cargo)
        {
            if (cargo == null || !cargo.Exists()) return null;
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, cargo.Handle);
                blip.Sprite = BlipSprite.Standard;
                blip.Color = _manager.ParseBlipColor(_manager._convoy.BlipColor, BlipColor.Red);
                blip.Name = EventText.OrDefault(_manager._convoy.BlipName, "Comboio militar");
                return blip;
            }
            catch (Exception ex) { _manager.Logger.Debug("Convoy blip failed: {0}", ex.Message); return null; }
        }

        public Blip CreateHostileVehicleBlip(Vehicle veh)
        {
            try
            {
                return _hostile.CreateEntityBlip(veh, BlipSprite.Standard,
                    _manager.ParseBlipColor(_manager._convoy.BlipColor, BlipColor.Red),
                    EventText.OrDefault(_manager._convoy.BlipName, "Comboio militar"),
                    "Convoy escort");
            }
            catch (Exception ex) { _manager.Logger.Debug("Convoy escort blip failed: {0}", ex.Message); return null; }
        }

        public void DeleteBlip(Blip blip)
        {
            try { if (blip != null) blip.Delete(); } catch { }
        }

        public bool ExistsVehicle(Vehicle veh)
        {
            try { return veh != null && veh.Exists(); } catch { return false; }
        }

        public bool IsAliveVehicle(Vehicle veh)
        {
            try { return veh != null && veh.Exists() && !veh.IsDead; } catch { return false; }
        }

        public bool IsVehicleGone(Vehicle veh)
        {
            try { return veh == null || !veh.Exists() || veh.IsDead; } catch { return true; }
        }

        public WorldPosition VehiclePos(Vehicle veh) => EventManager.ToWorld(veh.Position);

        public bool IsAlivePed(Ped ped)
        {
            try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
        }

        public bool IsInVehicle(Ped ped)
        {
            try { return ped != null && ped.IsInVehicle(); } catch { return false; }
        }

        public void DismountPed(Ped ped)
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

        public void CombatPed(Ped ped, Ped target)
        {
            try { Function.Call(Hash.TASK_COMBAT_PED, ped, target, 0, 16); } catch { }
        }

        public Ped GetPlayerPed()
        {
            try
            {
                var me = GamePlayer.TryGetPed();
                if (me != null && me.Exists() && !me.IsDead) return me;
            }
            catch { }
            return null;
        }

        public void BlastNoise(WorldPosition anchor, float radius)
        {
            try { _manager.Noise()?.Emit(NoiseType.Gunshot, anchor, radius); } catch { }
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
            var cfg = _manager._convoy;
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

        public bool IsInCombat(Ped ped) => _hostile.IsInCombat(ped);

        public WorldPosition PedPos(Ped ped) => _hostile.PedPos(ped);
    }
}
