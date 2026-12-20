using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.World.Events.Adapters
{
    internal sealed class SupplyDropWorldAdapter : ISupplyDropWorld
    {
        private readonly EventManager _manager;

        public SupplyDropWorldAdapter(EventManager manager) { _manager = manager; }

        private SupplyDropConfig Drop => _manager._dropConfig;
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

        public bool HasLoot() => _manager.Loot() != null;

        public System.Collections.Generic.IReadOnlyList<AirdropLocation> FixedLocations()
        {
            return _manager.AirdropLocations;
        }

        public WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            return _manager.RingPoint(center, minD, maxD);
        }

        public WorldPosition? RandomMapPoint()
        {
            var rng = _manager._rng;
            for (int i = 0; i < 24; i++)
            {
                float x = -3000f + (float)rng.NextDouble() * 6000f;
                float y = -3000f + (float)rng.NextDouble() * 7500f;
                var g = Extinction.WorldGeometry.TryGetOpenLanding(x, y, 30f);
                if (g.Z <= 1f) continue;
                if (IsWaterAt(g)) continue;
                return g;
            }
            return null;
        }

        public string NextSpotName(string prefix, long nowMs) => _manager.NextSpotName(prefix, nowMs);

        public string RegionName(WorldPosition pos) => _manager.RegionName(pos);

        public void PreloadModels(string tierTable)
        {
            try
            {
                var names = new System.Collections.Generic.List<string>(
                    SupplyDropPolicy.CrateModels(SupplyDropPolicy.TierForTable(tierTable)));
                names.AddRange(new[] { "prop_mil_crate_01", "ex_prop_crate_closed_bc", "prop_box_wood05a" });
                foreach (var name in names)
                {
                    try
                    {
                        var model = new Model(name);
                        if (!model.IsValid || model.IsLoaded) continue;
                        Function.Call(Hash.REQUEST_MODEL, model.Hash);
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Logger.Debug("Drop preload failed: {0}", ex.Message); }
        }

        public Vehicle SpawnPlane(WorldPosition start)
        {
            return _manager.SpawnVehicle(Drop.PlaneModel, start, 0f);
        }

        public Ped SpawnPilot(WorldPosition start)
        {
            return _manager.SpawnPed("S_M_M_PILOT_01", start, 0f);
        }

        public void MakeMission(Entity entity)
        {
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, entity, true, true); } catch { }
        }

        public void SeatPilot(Ped pilot, Vehicle plane)
        {
            try { pilot.SetIntoVehicle(plane, VehicleSeat.Driver); } catch { }
        }

        public void SetPlaneVelocity(Vehicle plane, float vx, float vy)
        {
            try { plane.Velocity = new Vector3(vx, vy, 0f); } catch { }
        }

        public void SetPlaneHeading(Vehicle plane, float heading)
        {
            try { plane.Heading = heading; } catch { }
        }

        public bool SetEntityPos(Entity entity, Vector3 pos)
        {
            try { entity.Position = pos; return true; } catch { return false; }
        }

        public void KeepEngineOn(Vehicle plane, float speed)
        {
            try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, plane, true, true, false); } catch { }
            try { Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, plane, speed); } catch { }
        }

        public Vector3 PlanePos(Vehicle plane) => plane.Position;
        public Vector3 PlaneVel(Vehicle plane) => plane.Velocity;

        public bool ExistsVehicle(Vehicle veh)
        {
            try { return veh != null && veh.Exists(); } catch { return false; }
        }

        public void DeleteVehicle(Vehicle veh)
        {
            try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
        }

        public void DeletePed(Ped ped)
        {
            try { if (ped != null && ped.Exists()) ped.Delete(); } catch { }
        }

        public System.Collections.Generic.List<Ped> SpawnGuards(WorldPosition target)
        {
            if (Drop.GuardCount <= 0) return new System.Collections.Generic.List<Ped>();
            Survivors.SurvivorManager survivors = null;
            try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return null;
            var guards = new System.Collections.Generic.List<Ped>();
            for (int i = 0; i < Drop.GuardCount; i++)
            {
                try
                {
                    var p = _manager.RingPoint(target, 3f, 10f) ?? target;
                    string sniper = i == 0 && Drop.SniperFirst ? "WEAPON_SNIPERRIFLE" : null;
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Military, true, hostile: true, weaponOverride: sniper, leashRadius: Drop.GuardLeashM);
                    if (ped != null) guards.Add(ped);
                }
                catch (Exception ex) { Logger.Debug("Drop guard failed: {0}", ex.Message); }
            }
            return guards;
        }

        public Vehicle SpawnJeep(WorldPosition target)
        {
            if (!Drop.EscapeVehicle) return null;
            try
            {
                var vp = _manager.RingPoint(target, 20f, 30f) ?? target;
                var street = GTA.World.GetNextPositionOnStreet(new Vector3(vp.X, vp.Y, vp.Z).Around(25f));
                var veh = _manager.SpawnVehicle(Drop.JeepModel, EventManager.ToWorld(street), _manager._rng.Next(360));
                if (veh != null)
                {
                    try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
                    return veh;
                }
            }
            catch (Exception ex) { Logger.Debug("Drop escape vehicle failed: {0}", ex.Message); }
            return null;
        }

        public double HostilesChance()
        {
            return _manager._context.Configuration.GetDouble("Events", "DropHostilesChance", 0.35);
        }

        public System.Collections.Generic.List<Ped> SpawnHostiles(WorldPosition target, int count)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return null;
            var hostiles = new System.Collections.Generic.List<Ped>();
            for (int i = 0; i < count; i++)
            {
                try
                {
                    // SP parity: hostiles close to crate (10f), not 60f away
                    var p = _manager.RingPoint(target, 8f, 12f) ?? target;
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Bandit, false);
                    if (ped != null) hostiles.Add(ped);
                }
                catch (Exception ex) { Logger.Debug("Drop hostile failed: {0}", ex.Message); }
            }
            return hostiles;
        }

        public Prop SpawnCrateAt(WorldPosition pos, string[] models)
        {
            var candidates = new System.Collections.Generic.List<string>();
            if (models != null) candidates.AddRange(models);
            candidates.AddRange(new[] { "prop_mil_crate_01", "ch_prop_ch_crate_01a", "ex_prop_crate_closed_bc", "prop_box_wood05a", "prop_crate_01a", "prop_box_tea01a", "prop_box_guncase_01a" });
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(EventManager.ModelRequestMs);
                    long start = Environment.TickCount;
                    while (!model.IsLoaded && Environment.TickCount - start < EventManager.ModelRequestMs)
                    {
                        GTA.Script.Yield();
                    }
                    if (!model.IsLoaded) continue;
                    var prop = GTA.World.CreateProp(model, new Vector3(pos.X, pos.Y, pos.Z), false, false);
                    if (prop == null || !prop.Exists()) continue;
                    Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
                    Logger.Info("Supply crate model: {0}.", name);
                    return prop;
                }
                catch (Exception ex) { Logger.Debug("Supply crate candidate {0} failed: {1}", name, ex.Message); }
            }
            Logger.Warning("Supply drop aborted: no crate model available.");
            return null;
        }

        public bool ExistsProp(Prop prop)
        {
            try { return prop != null && prop.Exists(); } catch { return false; }
        }

        public Vector3 PropPos(Prop prop) => prop.Position;

        public void SetPropPos(Prop prop, Vector3 pos)
        {
            try { prop.Position = pos; } catch { }
        }

        public void SetCrateFrozen(Prop crate, bool frozen)
        {
            try { crate.IsPositionFrozen = frozen; } catch { }
        }

        public void SetLodDist(Prop crate, int dist)
        {
            try { Function.Call(Hash.SET_ENTITY_LOD_DIST, crate, dist); } catch { }
        }

        public void ReleaseCrateModel(Prop crate)
        {
            try
            {
                var cmodel = new Model(crate.Model.Hash);
                cmodel.MarkAsNoLongerNeeded();
            }
            catch { }
        }

        public Prop SpawnChute(WorldPosition pos)
        {
            string[] candidates = { "p_parachute_s", "prop_parachute" };
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(EventManager.ModelRequestMs);
                    long start = Environment.TickCount;
                    while (!model.IsLoaded && Environment.TickCount - start < EventManager.ModelRequestMs)
                    {
                        GTA.Script.Yield();
                    }
                    if (!model.IsLoaded) continue;
                    var prop = GTA.World.CreateProp(model, new Vector3(pos.X, pos.Y, pos.Z), false, false);
                    model.MarkAsNoLongerNeeded();
                    if (prop == null || !prop.Exists()) continue;
                    Logger.Info("Supply chute model: {0}.", name);
                    return prop;
                }
                catch { }
            }
            return null;
        }

        public Prop SpawnFlare(Prop crate, WorldPosition cratePos)
        {
            if (crate == null || !crate.Exists()) return null;
            try
            {
                Vector3 flarePos = new Vector3(cratePos.X + 0.6f, cratePos.Y + 0.6f, cratePos.Z);
                string[] candidates = { "weapon_flare", "prop_flare_01b", "prop_flare_01", "prop_flare_02" };
                Prop flare = null;
                foreach (var name in candidates)
                {
                    try
                    {
                        var model = new Model(name);
                        if (!model.IsValid) continue;
                        model.Request(2000);
                        long start = Environment.TickCount;
                        while (!model.IsLoaded && Environment.TickCount - start < 1500)
                        {
                            GTA.Script.Yield();
                        }
                        if (!model.IsLoaded) continue;
                        var prop = GTA.World.CreateProp(model, flarePos, false, false);
                        model.MarkAsNoLongerNeeded();
                        if (prop == null || !prop.Exists()) continue;
                        Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, prop, true, true);
                        flare = prop;
                        break;
                    }
                    catch { }
                }
                StartGroundFlarePtfx(flare, crate, flarePos);
                return flare;
            }
            catch (Exception ex) { Logger.Debug("Spawn flare on ground failed: {0}", ex.Message); return null; }
        }

        private void StartGroundFlarePtfx(Prop flare, Prop crate, Vector3 flarePos)
        {
            try
            {
                string asset = "core";
                string effect = "exp_grd_flare";
                Function.Call(Hash.REQUEST_NAMED_PTFX_ASSET, asset);
                long start = Environment.TickCount;
                while (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset) && Environment.TickCount - start < 1500)
                {
                    GTA.Script.Yield();
                }
                if (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset)) return;
                Function.Call(Hash.USE_PARTICLE_FX_ASSET, asset);
                Entity targetEntity = flare != null && flare.Exists() ? (Entity)flare : crate;
                if (targetEntity != null && targetEntity.Exists())
                {
                    int handle = Function.Call<int>(Hash.START_PARTICLE_FX_LOOPED_ON_ENTITY,
                        effect, targetEntity, 0f, 0f, 0.1f, 0f, 0f, 0f, 2.0f, false, false, false);
                    if (handle != 0)
                    {
                        Function.Call(Hash.SET_PARTICLE_FX_LOOPED_COLOUR, handle, 1f, 0f, 0f);
                    }
                }
                Function.Call(Hash.REMOVE_NAMED_PTFX_ASSET, asset);
            }
            catch (Exception ex) { Logger.Debug("Ground flare ptfx failed: {0}", ex.Message); }
        }

        public void DeleteProp(Prop prop)
        {
            try { if (prop != null && prop.Exists()) prop.Delete(); } catch { }
        }

        public int StartSmoke(Prop crate)
        {
            if (!Drop.Smoke || crate == null || !crate.Exists()) return -1;
            int handle = TryStartSmokePtfx(crate);
            if (handle > 0) return handle;
            try
            {
                Function.Call(Hash.START_ENTITY_FIRE, crate);
                return -2;
            }
            catch (Exception ex) { Logger.Debug("Drop smoke failed: {0}", ex.Message); return -1; }
        }

        private int TryStartSmokePtfx(Prop crate)
        {
            try
            {
                string asset = string.IsNullOrWhiteSpace(Drop.SmokeAsset) ? "core" : Drop.SmokeAsset;
                string effect = string.IsNullOrWhiteSpace(Drop.SmokeEffect) ? "exp_grd_flare" : Drop.SmokeEffect;
                Function.Call(Hash.REQUEST_NAMED_PTFX_ASSET, asset);
                long start = Environment.TickCount;
                while (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset) && Environment.TickCount - start < 2000)
                {
                    GTA.Script.Yield();
                }
                if (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset)) return -1;
                Function.Call(Hash.USE_PARTICLE_FX_ASSET, asset);
                int handle = Function.Call<int>(Hash.START_PARTICLE_FX_LOOPED_ON_ENTITY,
                    effect, crate, 0f, 0f, 0.5f, 0f, 0f, 0f, 1.5f, false, false, false);
                if (handle == 0) return -1;
                Function.Call(Hash.SET_PARTICLE_FX_LOOPED_COLOUR, handle, 1f, 0f, 0f);
                Function.Call(Hash.REMOVE_NAMED_PTFX_ASSET, asset);
                return handle;
            }
            catch (Exception ex) { Logger.Debug("Drop ptfx failed: {0}", ex.Message); return -1; }
        }

        public void StopSmoke(Prop crate, int handle)
        {
            if (handle < 0 && handle != -2) return;
            try
            {
                if (handle >= 0) Function.Call(Hash.STOP_PARTICLE_FX_LOOPED, handle, false);
                if (crate != null && crate.Exists())
                    Function.Call(Hash.STOP_ENTITY_FIRE, crate);
            }
            catch { }
        }

        public void RestartFire(Prop crate)
        {
            try { Function.Call(Hash.START_ENTITY_FIRE, crate); } catch { }
        }

        public void ThrowFlare(Ped player, WorldPosition target)
        {
            try
            {
                uint flareHash = (uint)WeaponHash.Flare;
                if (player != null && player.Exists())
                {
                    Function.Call(Hash.SHOOT_SINGLE_BULLET_BETWEEN_COORDS,
                        target.X, target.Y, target.Z + 3f, target.X, target.Y, target.Z - 1f,
                        0, true, flareHash, player, false, false, 10f);
                }
            }
            catch (Exception ex) { Logger.Debug("Supply flare throw failed: {0}", ex.Message); }
        }

        public Blip CreateAreaBlip(WorldPosition ground)
        {
            try
            {
                var areaBlip = GTA.World.CreateBlip(new Vector3(ground.X, ground.Y, ground.Z).Around(45f), Drop.ZoneRadius);
                areaBlip.Color = _manager.ParseBlipColor(Drop.BlipColorName, BlipColor.Yellow);
                areaBlip.Alpha = 150;
                try { areaBlip.IsShortRange = false; } catch { }
                return areaBlip;
            }
            catch (Exception ex) { Logger.Debug("Drop area blip failed: {0}", ex.Message); return null; }
        }

        public Blip AttachDropBlip(WorldPosition ground)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, ground.X, ground.Y, ground.Z);
                blip.Sprite = BlipSprite.Standard;
                blip.Color = _manager.ParseBlipColor(Drop.BlipColorName, BlipColor.Yellow);
                blip.ShowRoute = true;
                try { blip.IsFlashing = true; } catch { }
                try { blip.IsShortRange = false; } catch { }
                blip.Name = "Supply Drop";
                return blip;
            }
            catch (Exception ex) { Logger.Debug("Supply blip failed: {0}", ex.Message); return null; }
        }

        public Blip AttachCrateBlip(Prop crate)
        {
            try
            {
                Blip blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, crate.Handle);
                if (blip == null) return null;
                blip.Sprite = _manager.ParseBlipSprite(Drop.CrateBlipSprite, BlipSprite.CrateDrop);
                blip.Color = _manager.ParseBlipColor(Drop.BlipColorName, BlipColor.Yellow);
                try { blip.IsShortRange = false; } catch { }
                blip.Name = "Supply Drop";
                return blip;
            }
            catch { return null; }
        }

        public Blip AttachGuardBlip(Ped ped)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, ped.Handle);
                blip.Color = _manager.ParseBlipColor(Drop.BlipColorName, BlipColor.Yellow);
                blip.Name = "Militar hostil";
                try { blip.IsFlashing = false; } catch { }
                return blip;
            }
            catch (Exception ex) { Logger.Debug("Drop guard blip failed: {0}", ex.Message); return null; }
        }

        public void DeleteBlip(Blip blip)
        {
            try { if (blip != null) blip.Delete(); } catch { }
        }

        public void RenameBlip(Blip blip, string name)
        {
            try { if (blip != null) blip.Name = name; } catch { }
        }

        public void ReleasePed(Ped ped) => EventManager.DeleteAndUnregister(_manager, ped);

        public void AddSpot(string name, WorldPosition target, float radius, string table, long lifeMs, int rolls, bool oneShot, int bonusWeapons, double moddedChance)
        {
            var loot = _manager.Loot();
            loot?.AddDynamicSpot(name, target, radius, table, lifeMs, rolls, oneShot: oneShot, bonusWeapons: bonusWeapons, moddedChance: moddedChance);
        }

        public void MoveSpot(string name, WorldPosition target, float radius, string table, long lifeMs, int rolls, bool oneShot, int bonusWeapons, double moddedChance)
        {
            var loot = _manager.Loot();
            if (loot == null) return;
            loot.RemoveSpot(name);
            loot.AddDynamicSpot(name, target, radius, table, lifeMs, rolls, oneShot: oneShot, bonusWeapons: bonusWeapons, moddedChance: moddedChance);
        }

        public void RemoveSpot(string name)
        {
            try { _manager.Loot()?.RemoveSpot(name); } catch { }
        }

        public bool IsSpotAvailable(string name, long nowMs)
        {
            var loot = _manager.Loot();
            if (loot == null) return false;
            return loot.IsSpotAvailable(name, nowMs);
        }

        public void EmitNoise(NoiseType type, WorldPosition pos, float radius)
        {
            try { _manager.Noise()?.Emit(type, pos, radius); } catch { }
        }

        public WorldPosition PlayerPos(Ped player) => EventManager.ToWorld(player.Position);

        public bool IsAlivePed(Ped ped)
        {
            try { return ped != null && ped.Exists() && !ped.IsDead; } catch { return false; }
        }

        public bool ExistsPed(Ped ped)
        {
            try { return ped != null && ped.Exists(); } catch { return false; }
        }

        public bool IsAliveVehicle(Vehicle veh)
        {
            try { return veh != null && veh.Exists() && !veh.IsDead; } catch { return false; }
        }

        public WorldPosition VehiclePos(Vehicle veh) => EventManager.ToWorld(veh.Position);

        public Vehicle CurrentVehicle(Ped ped)
        {
            try { return ped.CurrentVehicle; } catch { return null; }
        }

        public void EnterVehicle(Ped ped, Vehicle veh, VehicleSeat seat)
        {
            try { ped.Task.EnterVehicle(veh, seat); } catch { }
        }

        public void DriveTo(Ped driver, Vehicle veh, WorldPosition dest, float speed)
        {
            try { driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), speed, 5f, DrivingStyle.Rushed); } catch { }
        }

        public void RefundCooldown()
        {
            try { _manager._lastMs.Remove(WorldEventType.SupplyDrop); } catch { }
        }

        public void Notify(string text) => _manager.NotifyEvent(text);

        public void Cue(string sound, string soundSet) => _manager.CueAudio(sound, soundSet);

        public void ShowToast(string text)
        {
            GTA.UI.Notification.Show(text);
        }

        public void PlayPlaneEngineSound(Vehicle plane)
        {
            try
            {
                Function.Call(Hash.PLAY_SOUND_FROM_ENTITY, -1, "PLANE", plane, "PLANES", true, 0);
            }
            catch { }
        }
    }
}
