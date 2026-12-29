using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World.Events.Adapters
{
    internal sealed class RaidersWorldAdapter : IRaidersWorld
    {
        private readonly EventManager _manager;
        private readonly HostileMotorizedAdapter _hostile;

        public RaidersWorldAdapter(EventManager manager)
        {
            _manager = manager;
            _hostile = new HostileMotorizedAdapter(manager);
        }

        private RaidersConfig Raiders => _manager._raiders;
        private Logger Logger => _manager._context.Logger;

        public WorldPosition OpenLanding(float x, float y, float z)
        {
            return Extinction.WorldGeometry.TryGetOpenLanding(x, y, z);
        }

        public WorldPosition? Ground(float x, float y, float z)
        {
            return Extinction.WorldGeometry.TryGetGround(x, y, z);
        }

        public WorldPosition? OutdoorGround(float x, float y, float z)
        {
            return Extinction.WorldGeometry.TryGetOutdoorGround(x, y, z, true);
        }

        public WorldPosition GroundClamp(float x, float y, float z)
        {
            return Extinction.WorldGeometry.GroundClamp(x, y, z);
        }

        public bool IsWaterAt(WorldPosition pos) => EventManager.IsWaterAt(pos);

        public string BaseConfigRaw()
        {
            return _manager._context.Configuration.GetString("Events", "RaidersBase", "-970,4795,80");
        }

        public Ped SpawnRaider(WorldPosition pos, float heading, int loadoutIndex)
        {
            string[] models = Raiders.Models.Length > 0 ? Raiders.Models : HostileLoadoutPolicy.EliteSkins;
            int start = _manager._rng.Next(models.Length);
            for (int i = 0; i < models.Length; i++)
            {
                var model = models[(start + i) % models.Length];
                try
                {
                    var ped = _manager.SpawnPed(model, pos, heading);
                    if (ped == null) continue;
                    _hostile.ApplyHostileAttitude(ped);
                    try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
                    try
                    {
                        var gun = _manager._raiderGuns[loadoutIndex % _manager._raiderGuns.Length];
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, (uint)gun, Raiders.Ammo, false, true);
                        var stats = HostileLoadoutPolicy.RollStats(_manager._rng.NextDouble(), true);
                        ped.MaxHealth = 220;
                        ped.Health = 220;
                        ped.Armor = stats.Armor;
                        ped.Accuracy = stats.Accuracy;
                        Function.Call(Hash.SET_PED_SHOOT_RATE, ped, stats.ShootRate);
                        Function.Call(Hash.SET_PED_COMBAT_ABILITY, ped, stats.CombatAbility);
                        Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, true);
                        Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 46, true);
                        try { Function.Call(Hash.SET_PED_WEAPON_TINT_INDEX, ped, (uint)gun, stats.TintIndex); } catch { }
                        foreach (uint comp in HostileLoadoutPolicy.GetAttachmentsFor(gun))
                        {
                            try { Function.Call(Hash.GIVE_WEAPON_COMPONENT_TO_PED, ped, (uint)gun, comp); } catch { }
                        }
                    }
                    catch (Exception ex) { Logger.Debug("Raider arm failed: {0}", ex.Message); }
                    return ped;
                }
                catch { }
            }
            return null;
        }

        public int PickHeading() => _manager._rng.Next(360);

        public Blip CreateBaseBlip(WorldPosition home)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, home.X, home.Y, home.Z);
                blip.Sprite = BlipSprite.Standard;
                blip.Color = BlipColor.Red;
                blip.Name = EventText.OrDefault(Raiders.BaseBlipName, "Base saqueadora");
                return blip;
            }
            catch (Exception ex) { Logger.Debug("Raider base blip failed: {0}", ex.Message); return null; }
        }

        public Prop SpawnCrate(WorldPosition pos, string model)
        {
            return _manager.SpawnCrate(pos, model);
        }

        public void SettleCrate(Prop crate, WorldPosition pos)
        {
            try
            {
                var ground = Extinction.WorldGeometry.GroundClamp(pos.X, pos.Y, pos.Z);
                float wantZ = ground.Z + 0.05f;
                try { crate.IsPositionFrozen = false; } catch { }
                crate.Position = new Vector3(ground.X, ground.Y, wantZ);
                try { crate.IsPositionFrozen = true; } catch { }
            }
            catch (Exception ex) { Logger.Debug("Raider crate settle failed: {0}", ex.Message); }
        }

        public void AddCrateSpot(string spotName, WorldPosition pos, float radius, string table, long restockMs)
        {
            var loot = _manager.Loot();
            if (loot == null) return;
            loot.RemoveSpot(spotName);
            loot.AddDynamicSpot(spotName, pos, radius, table, restockMs, 0, oneShot: false, bonusWeapons: 0);
        }

        public void RemoveSpot(string name)
        {
            try { _manager.Loot()?.RemoveSpot(name); } catch { }
        }

        public Blip AttachCrateBlip(Prop crate, string table)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, crate.Handle);
                blip.Sprite = BlipSprite.CrateDrop;
                blip.Color = BlipColor.Yellow;
                if (table.Equals("Military", StringComparison.OrdinalIgnoreCase))
                    blip.Name = "Suprimentos militares";
                else if (table.Equals("AirdropMedical", StringComparison.OrdinalIgnoreCase))
                    blip.Name = "Suprimentos medicos";
                else
                    blip.Name = "Suprimentos (" + table + ")";
                return blip;
            }
            catch (Exception ex) { Logger.Debug("Raider crate blip failed: {0}", ex.Message); return null; }
        }

        public void DeleteBlip(Blip blip)
        {
            try { if (blip != null) blip.Delete(); } catch { }
        }

        public bool ExistsPed(Ped ped)
        {
            try { return ped != null && ped.Exists(); } catch { return false; }
        }

        public bool IsAlivePed(Ped ped)
        {
            try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
        }

        public bool ExistsProp(Prop prop)
        {
            try { return prop != null && prop.Exists(); } catch { return false; }
        }

        public void ReleasePed(Ped ped) => EventManager.DeleteAndUnregister(_manager, ped);

        public void DeletePed(Ped ped)
        {
            try { if (ped != null && ped.Exists()) ped.Delete(); } catch { }
        }

        public void DeleteProp(Prop prop)
        {
            try { if (prop != null && prop.Exists()) prop.Delete(); } catch { }
        }

        public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            return _manager.RingPoint(center, minD, maxD);
        }

        public WorldPosition? ShelterTarget()
        {
            try
            {
                var shelter = _manager._context.Services.Resolve<Shelter.ShelterManager>();
                if (shelter != null && shelter.HasShelter) return shelter.Position;
            }
            catch { }
            return null;
        }

        public Vehicle SpawnVehicle(string model, WorldPosition pos)
        {
            return _manager.SpawnVehicle(model, pos, 0f);
        }

        public void MakeMission(Entity entity)
        {
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
        }

        public Blip CreateRaidBlip(Vehicle veh)
        {
            try
            {
                var vblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, veh.Handle);
                vblip.Sprite = BlipSprite.Standard;
                vblip.Color = _manager.ParseBlipColor(Raiders.BlipColor, BlipColor.Red);
                vblip.Name = EventText.OrDefault(Raiders.BlipName, "Saqueadores");
                return vblip;
            }
            catch (Exception ex) { Logger.Debug("Raiders blip failed: {0}", ex.Message); return null; }
        }

        public bool IsSeatFree(Vehicle veh, VehicleSeat seat)
        {
            try { return veh.IsSeatFree(seat); } catch { return false; }
        }

        public bool BoardPed(Ped ped, Vehicle veh, VehicleSeat seat)
        {
            try
            {
                ped.SetIntoVehicle(veh, seat);
                return true;
            }
            catch (Exception ex) { Logger.Debug("Raiders board failed: {0}", ex.Message); return false; }
        }

        public Ped GetDriver(Vehicle veh)
        {
            try { return veh.Driver; } catch { return null; }
        }

        public void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
        {
            try { driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), speed, 5f, DrivingStyle.Rushed); }
            catch (Exception ex) { Logger.Debug("Raiders drive failed: {0}", ex.Message); }
        }

        public bool IsAliveVehicle(Vehicle veh)
        {
            try { return veh != null && veh.Exists() && !veh.IsDead; } catch { return false; }
        }

        public bool ExistsVehicle(Vehicle veh)
        {
            try { return veh != null && veh.Exists(); } catch { return false; }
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

        public bool IsInVehicle(Ped ped)
        {
            try { return ped != null && ped.IsInVehicle(); } catch { return false; }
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

        public long CrateRestockMs() => _manager._raiderRestockMs;

        public void Notify(string text) => _manager.NotifyEvent(text);

        public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);

        // Shared hostile motorized seam (IHostileMotorizedWorld).
        public Events.HostileMotorizedTuning GetHostileTuning()
        {
            var cfg = _manager._raiders;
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
