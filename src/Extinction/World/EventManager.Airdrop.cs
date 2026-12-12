using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Noise;
using Extinction.UI;
using Extinction.Zombies;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.World
{
    public sealed partial class EventManager
    {
            private bool FireSupplyDrop(WorldPosition playerPos, long nowMs)
            {
                // Military airdrop: fixed [Airdrop.*] (or legacy ring) selects the
                // target, region is announced first, then either a Titan flyby
                // releases the crate overhead (DropFlybyEnabled) or the crate is
                // placed directly (legacy SP parity). Tiers/loot unchanged.
                if (HasActiveDrop())
                {
                    Logger.Debug("Supply drop skipped: another drop is active.");
                    return false;
                }
                var loot = Loot();
                if (loot == null) return false;
                // Fase 2+band: fixed [Airdrop.*] inside the requester band first
                // (open-landing validated), legacy global/ring fallback when the
                // band is empty or the landing is invalid.
                WorldPosition? pos = null;
                string fixedName = null;
                float? fixedHeading = null;
                var band = AirdropPolicy.FilterLocationsByBand(
                    _airdropLocations, playerPos, _dropConfig.LocateMinM, _dropConfig.LocateMaxM);
                if (band.Count > 0)
                {
                    var loc = _airdropLocations[band[_rng.Next(band.Count)]];
                    var g = Extinction.WorldGeometry.TryGetOpenLanding(loc.Position.X, loc.Position.Y, loc.Position.Z);
                    if (g.Z > 1f && !IsWaterAt(g))
                    {
                        pos = g;
                        fixedName = loc.Name;
                        fixedHeading = loc.AircraftHeading;
                    }
                    else
                    {
                        Logger.Debug("Airdrop {0}: landing invalid, using fallback.", loc.Name);
                    }
                }
                // Global random like SP request: anywhere on map, even desert while player in city
                if (pos == null) pos = RandomMapPoint(_rng);
                if (pos == null) pos = RingPoint(playerPos, _dropConfig.RingMin, _dropConfig.RingMax);
                if (pos == null)
                {
                    NotifyEvent(_dropConfig.NotifyNoSite);
                    return false;
                }
                var ground = Extinction.WorldGeometry.TryGetOpenLanding(pos.Value.X, pos.Value.Y, pos.Value.Z);
                var tier = SupplyDropPolicy.TierForRoll(_rng.NextDouble(), _dropConfig.MedicalWeight, _dropConfig.BaseWeight);
                string tierTable = SupplyDropPolicy.TierTable(tier);
                string name = "SupplyDrop-" + (nowMs % 100000) + "-" + (_spotSeq++ % 1000);
                // Announce 1/2: region first, exact point only after release.
                string region = fixedName ?? RegionName(ground);
                Logger.Info("Event: military airdrop announced for {0} (tier {1}).", region, tierTable);
                NotifyEvent(EventText.SafeFormat(_dropConfig.NotifyAnnounced, "Aviao militar rumo a {0}! Prepare-se!", region));
                PreloadCrateModels(tierTable);
                if (_dropConfig.FlybyEnabled)
                {
                    return FireSupplyDropFlyby(ground, tier, tierTable, name, fixedHeading, nowMs);
                }
                // SP uses prop_mil_crate_01 for weapons, ex_prop_crate_closed_bc for loot - keep our tier mapping but force valid fallback
                string crateModel = tier == SupplyDropTier.Military ? "prop_mil_crate_01" : "ex_prop_crate_closed_bc";
                Prop crate = SpawnCrate(ground, crateModel, "prop_mil_crate_01", "ex_prop_crate_closed_bc", "prop_box_wood05a");
                if (crate == null || !crate.Exists())
                {
                    Logger.Warning("Event: supply drop crate failed at {0}; aborting with retry.", ground);
                    var tmp = new ActiveEvent { Type = WorldEventType.SupplyDrop, SpotName = name, Target = ground };
                    return AbortDropForRetry(tmp, "no crate at spawn");
                }
                // Area blip only (region circle, long-range). The exact crate
                // blip attaches once the player is within CrateBlipRadius.
                Blip areaBlip = null;
                try
                {
                    var blipPos = new Vector3(crate.Position.X, crate.Position.Y, crate.Position.Z);
                    areaBlip = GTA.World.CreateBlip(blipPos.Around(45f), _dropConfig.ZoneRadius);
                    areaBlip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                    areaBlip.Alpha = 150;
                    try { areaBlip.IsShortRange = false; } catch { }
                }
                catch (Exception ex) { Logger.Debug("Drop area blip failed: {0}", ex.Message); }
                Blip blip = areaBlip ?? AttachDropBlip(ground, tier);
                int bonusWeapons = tier == SupplyDropTier.Military
                    ? _dropConfig.DropWeaponMin + _rng.Next(_dropConfig.DropWeaponMax - _dropConfig.DropWeaponMin + 1)
                    : 0;
                // Legacy path (DropFlybyEnabled=false): crate directly on ground,
                // no flyby - fixes invisible crate & falling physics.
                var active = new ActiveEvent
                {
                    Type = WorldEventType.SupplyDrop,
                    ExpireMs = nowMs + _dropConfig.SpotLifeMs,
                    Blip = blip,
                    SpotName = name,
                    Target = ground,
                    Phase = 2, // already landed like SP
                    TierTable = tierTable,
                    DropRolls = _dropConfig.DropRolls,
                    BonusWeapons = bonusWeapons,
                    Crate = crate
                };
                try { crate.IsPositionFrozen = true; } catch { }
                try { Function.Call(Hash.SET_ENTITY_LOD_DIST, crate, 1000); } catch { }
                // SP parity: flare 5f around crate with exp_grd_flare - single particle + flare prop
                SpawnFlareOnGround(active);
                // Register loot immediately (SP has no spot, direct loot - we keep loot spot at crate)
                try
                {
                    loot.AddDynamicSpot(name, ground, _dropConfig.SpotRadius, tierTable, _dropConfig.SpotLifeMs, _dropConfig.DropRolls, oneShot: true, bonusWeapons: bonusWeapons);
                    if (!loot.IsSpotAvailable(name, nowMs))
                        Logger.Warning("Event: supply drop loot spot did not register at {0}.", ground);
                }
                catch (Exception ex) { Logger.Debug("Drop spot failed: {0}", ex.Message); }
                // Guards tight to crate (SP: Around(10f)), not 45f away.
                // Single Jeep lives in SpawnDropGuards (DropJeepModel).
                SpawnDropGuards(active);
                BlipDropGuards(active);
                MaybeSpawnDropHostiles(active, null, nowMs);
                _active.Add(active);
                Noise()?.Emit(NoiseType.Vehicle, ground, 200f);
                _dropAbortStreak = 0;
                Logger.Info("Event: supply drop ({0}) placed at {1} (SP parity).", tierTable, ground);
                NotifyEvent(EventText.SafeFormat(_dropConfig.NotifyPlaced, "Suprimentos {0} pousaram! Ver fumaça amarela!", SupplyDropPolicy.TierLabel(tier)));
                GTA.UI.Notification.Show($"~y~Merryweather~s~ {tierTable} drop nearby.");
                return true;
            }
    
            /// <summary>
            /// Fase 2 flyby path: Titan spawns far away on a straight route over
            /// the target (Phase 0). Guards, loot spot and exact crate blip only
            /// appear after release/landing. Falls back to direct placement when
            /// the plane never streams (ReleaseCrate handles the no-plane case).
            /// </summary>
            private bool FireSupplyDropFlyby(WorldPosition ground, SupplyDropTier tier, string tierTable, string name, float? aircraftHeading, long nowMs)
            {
                int bonusWeapons = tier == SupplyDropTier.Military
                    ? _dropConfig.DropWeaponMin + _rng.Next(_dropConfig.DropWeaponMax - _dropConfig.DropWeaponMin + 1)
                    : 0;
                var active = new ActiveEvent
                {
                    Type = WorldEventType.SupplyDrop,
                    ExpireMs = nowMs + _dropConfig.FlybyTimeoutMs + _dropConfig.SpotLifeMs,
                    SpotName = name,
                    Target = ground,
                    Phase = 0,
                    TierTable = tierTable,
                    DropRolls = _dropConfig.DropRolls,
                    BonusWeapons = bonusWeapons,
                    FlyStartMs = nowMs
                };
                if (!SpawnFlyby(active, ground, aircraftHeading))
                {
                    Logger.Warning("Event: supply drop flyby failed at {0}; aborting with retry.", ground);
                    return AbortDropForRetry(active, "no plane at spawn");
                }
                // Region-level circle only; the exact crate blip attaches at release.
                try
                {
                    var areaBlip = GTA.World.CreateBlip(new Vector3(ground.X, ground.Y, ground.Z).Around(45f), _dropConfig.ZoneRadius);
                    areaBlip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                    areaBlip.Alpha = 150;
                    try { areaBlip.IsShortRange = false; } catch { }
                    active.Blip = areaBlip;
                }
                catch (Exception ex) { Logger.Debug("Drop area blip failed: {0}", ex.Message); }
                _active.Add(active);
                try { Noise()?.Emit(NoiseType.Vehicle, ground, 200f); } catch { }
                _dropAbortStreak = 0;
                Logger.Info("Event: Titan airborne for {0} ({1}).", ground, tierTable);
                return true;
            }
    
            private bool SpawnFlyby(ActiveEvent active, WorldPosition target)
            {
                float? heading = null;
                return SpawnFlyby(active, target, heading);
            }
    
            /// <summary>
            /// Fase 2: straight-line Titan pass over the target. With a fixed
            /// [Airdrop.*] heading the route is deterministic (0=N, 90=E);
            /// otherwise a random approach is used (legacy behavior).
            /// </summary>
            private bool SpawnFlyby(ActiveEvent active, WorldPosition target, float? aircraftHeading)
            {
                try
                {
                    float dx;
                    float dy;
                    if (aircraftHeading.HasValue)
                    {
                        double rad = aircraftHeading.Value * Math.PI / 180.0;
                        dx = (float)Math.Sin(rad);
                        dy = (float)Math.Cos(rad);
                        if (dx * dx + dy * dy < 0.01f) { dx = 1f; dy = 0f; }
                    }
                    else
                    {
                        double angle = _rng.NextDouble() * Math.PI * 2.0;
                        dx = (float)Math.Cos(angle);
                        dy = (float)Math.Sin(angle);
                    }
                    var start = new WorldPosition(
                        target.X - dx * _dropConfig.FlybyDistance,
                        target.Y - dy * _dropConfig.FlybyDistance,
                        target.Z + _dropConfig.FlybyAltitude);
                    var plane = SpawnVehicle(_dropConfig.PlaneModel, start, 0f);
                    if (plane == null) return false;
                    var pilot = SpawnPed("S_M_M_PILOT_01", start, 0f);
                    if (pilot == null) { try { plane.Delete(); } catch { } return false; }
                    try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, plane, true, true); } catch { }
                    try { pilot.SetIntoVehicle(plane, VehicleSeat.Driver); } catch { }
                    var fly = new Vector3(dx * _dropConfig.FlybySpeed, dy * _dropConfig.FlybySpeed, 0f);
                    try { plane.Velocity = fly; } catch { }
                    try { plane.Heading = (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI); } catch { }
                    active.Vehicles.Add(plane);
                    active.Pilot = pilot;
                    active.FlyVelocity = fly;
                    active.FlyDirX = dx;
                    active.FlyDirY = dy;
                    active.RouteStartX = start.X;
                    active.RouteStartY = start.Y;
                    active.RouteStartZ = start.Z;
                    active.PrevAlong = -_dropConfig.FlybyDistance;
                    active.PrevAlongValid = true;
                    active.Prepared = false;
                    return true;
                }
                catch (Exception ex) { Logger.Debug("Drop flyby failed: {0}", ex.Message); return false; }
            }
    
            /// <summary>
            /// Fire-and-forget streaming request for the drop models at announce
            /// time: by release (a minute later) they are usually cached, so the
            /// release-time load rarely stalls under a busy world.
            /// </summary>
            private void PreloadCrateModels(string tierTable)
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
    
            private int _dropAbortStreak;
    
            /// <summary>
            /// Aborts a drop that can never complete (no crate model) without
            /// burning the 30-minute cooldown: the next roll may refire soon,
            /// unless aborts repeat (broken streaming), in which case back off.
            /// </summary>
            private bool AbortDropForRetry(ActiveEvent active, string reason)
            {
                _dropAbortStreak++;
                Logger.Warning("Event: supply drop aborted ({0}); streak={1}.", reason, _dropAbortStreak);
                NotifyEvent(_dropConfig.NotifyFailed);
                CleanupActive(active);
                if (_dropAbortStreak < 3)
                {
                    try { _lastMs.Remove(WorldEventType.SupplyDrop); } catch { }
                }
                return true;
            }
    
            private bool ReleaseCrate(ActiveEvent active, long nowMs, bool quietRetry = false)
            {
                try
                {
                    Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
                    Vector3 origin;
                    Vector3 velocity;
                    bool planeUsable = false;
                    try { planeUsable = plane != null && plane.Exists(); } catch { planeUsable = false; }
                    if (planeUsable)
                    {
                        var pp = plane.Position;
                        float pdx = pp.X - active.Target.X;
                        float pdy = pp.Y - active.Target.Y;
                        float pdist = (float)Math.Sqrt(pdx * pdx + pdy * pdy);
                        if (AirdropPolicy.ClampReleaseOrigin(pdist, _dropConfig.ReleaseClampM))
                        {
                            Logger.Warning("Event: plane {0:F0}m off target; releasing over announced point.", pdist);
                            planeUsable = false;
                        }
                    }
                    if (planeUsable)
                    {
                        var pp = plane.Position;
                        origin = new Vector3(pp.X, pp.Y, pp.Z - 2f);
                        try { velocity = plane.Velocity; } catch { velocity = active.FlyVelocity; }
                        velocity = SupplyDropPolicy.DampReleaseVelocity(velocity, _dropConfig.ReleaseDamp);
                    }
                    else
                    {
                        origin = new Vector3(active.Target.X, active.Target.Y, active.Target.Z + _dropConfig.SkyHeight);
                        velocity = new Vector3(0f, 0f, 0f);
                        try
                        {
                            if (active.Pilot != null && active.Pilot.Exists()) active.Pilot.Delete();
                        }
                        catch { }
                        active.Pilot = null;
                    }
                    var cratePos = new WorldPosition(origin.X, origin.Y, origin.Z);
                    Prop crate = SpawnCrate(cratePos, SupplyDropPolicy.CrateModels(SupplyDropPolicy.TierForTable(active.TierTable)));
                    if (crate == null || !crate.Exists())
                    {
                        Logger.Warning("Event: supply drop crate failed; retrying with defaults.");
                        crate = SpawnCrate(cratePos, "prop_crate_01a", "prop_box_wood05a");
                    }
                    if (crate == null || !crate.Exists())
                    {
                        // Intermediate retries stay quiet; only the final abort
                        // notifies (via AbortDropForRetry).
                        if (!quietRetry) NotifyEvent(_dropConfig.NotifyFailed);
                        return false;
                    }
                    Prop chute = SpawnChute(new WorldPosition(origin.X, origin.Y, origin.Z + 3f));
                    active.Crate = crate;
                    active.Chute = chute;
                    active.CrateVelocity = velocity;
                    active.Phase = 1;
                    active.FallStartMs = nowMs;
                    active.LastPhysMs = nowMs;
                    StartDropSmoke(active);
                    Logger.Info("Event: supply drop ({0}) released.", active.TierTable);
                    NotifyEvent(_dropConfig.NotifyLaunched);
                    return true;
                }
                catch (Exception ex) { Logger.Debug("Drop release failed: {0}", ex.Message); return false; }
            }
    
            private void StartDropSmoke(ActiveEvent active)
            {
                if (!_dropConfig.Smoke || active.Crate == null || !active.Crate.Exists()) return;
                if (StartSmokePtfx(active)) return;
                try
                {
                    Function.Call(Hash.START_ENTITY_FIRE, active.Crate);
                    active.SmokeHandle = -2;
                }
                catch (Exception ex) { Logger.Debug("Drop smoke failed: {0}", ex.Message); }
            }
    
            private bool StartSmokePtfx(ActiveEvent active)
            {
                try
                {
                    string asset = string.IsNullOrWhiteSpace(_dropConfig.SmokeAsset) ? "core" : _dropConfig.SmokeAsset;
                    string effect = string.IsNullOrWhiteSpace(_dropConfig.SmokeEffect) ? "exp_grd_flare" : _dropConfig.SmokeEffect;
                    Function.Call(Hash.REQUEST_NAMED_PTFX_ASSET, asset);
                    long start = Environment.TickCount;
                    while (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset) && Environment.TickCount - start < 2000)
                    {
                        GTA.Script.Yield();
                    }
                    if (!Function.Call<bool>(Hash.HAS_NAMED_PTFX_ASSET_LOADED, asset)) return false;
                    Function.Call(Hash.USE_PARTICLE_FX_ASSET, asset);
                    int handle = Function.Call<int>(Hash.START_PARTICLE_FX_LOOPED_ON_ENTITY,
                        effect, active.Crate, 0f, 0f, 0.5f, 0f, 0f, 0f, 1.5f, false, false, false);
                    if (handle == 0) return false;
                    Function.Call(Hash.SET_PARTICLE_FX_LOOPED_COLOUR, handle, 1f, 0f, 0f);
                    Function.Call(Hash.REMOVE_NAMED_PTFX_ASSET, asset);
                    active.SmokeHandle = handle;
                    return true;
                }
                catch (Exception ex) { Logger.Debug("Drop ptfx failed: {0}", ex.Message); return false; }
            }
    
            private void StopDropSmoke(ActiveEvent active)
            {
                if (active.SmokeHandle < 0 && active.SmokeHandle != -2) return;
                int handle = active.SmokeHandle;
                active.SmokeHandle = -1;
                try
                {
                    if (handle >= 0) Function.Call(Hash.STOP_PARTICLE_FX_LOOPED, handle, false);
                    if (active.Crate != null && active.Crate.Exists())
                        Function.Call(Hash.STOP_ENTITY_FIRE, active.Crate);
                }
                catch { }
            }
    
            private Blip AttachDropBlip(WorldPosition target, SupplyDropTier tier)
            {
                // Single presentation for every tier: always yellow. Tiers only
                // vary the loot table, so there is a single recognizable drop.
                // IsShortRange off: the blip must stay visible until the event
                // ends or its timer expires, at any distance.
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, target.X, target.Y, target.Z);
                    blip.Sprite = BlipSprite.Standard;
                    blip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                    blip.ShowRoute = true;
                    try { blip.IsFlashing = true; } catch { }
                    try { blip.IsShortRange = false; } catch { }
                    blip.Name = "Supply Drop";
                    return blip;
                }
                catch (Exception ex) { Logger.Debug("Supply blip failed: {0}", ex.Message); return null; }
            }
    
            public static string RollSupplyTier(double roll)
            {
                return SupplyDropPolicy.TierTable(SupplyDropPolicy.TierForRoll(roll, 0.15, 0.25));
            }
    
            private void SpawnDropGuards(ActiveEvent active)
            {
                if (_dropConfig.GuardCount <= 0) return;
                Survivors.SurvivorManager survivors = null;
                try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                if (survivors == null) return;
                for (int i = 0; i < _dropConfig.GuardCount; i++)
                {
                    try
                    {
                        var p = RingPoint(active.Target, 3f, 10f) ?? active.Target;
                        string sniper = i == 0 && _dropConfig.SniperFirst ? "WEAPON_SNIPERRIFLE" : null;
                        var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Military, true, hostile: true, weaponOverride: sniper, leashRadius: _dropConfig.GuardLeashM);
                        if (ped != null) active.Peds.Add(ped);
                    }
                    catch (Exception ex) { Logger.Debug("Drop guard failed: {0}", ex.Message); }
                }
                if (_dropConfig.EscapeVehicle)
                {
                    try
                    {
                        var vp = RingPoint(active.Target, 20f, 30f) ?? active.Target;
                        var street = GTA.World.GetNextPositionOnStreet(new Vector3(vp.X, vp.Y, vp.Z).Around(25f));
                        var veh = SpawnVehicle(_dropConfig.JeepModel, ToWorld(street), _rng.Next(360));
                        if (veh != null)
                        {
                            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
                            active.Vehicles.Add(veh);
                        }
                    }
                    catch (Exception ex) { Logger.Debug("Drop escape vehicle failed: {0}", ex.Message); }
                }
                Logger.Info("Event: {0} military guards at drop.", _dropConfig.GuardCount);
            }
    
            private void MaybeSpawnDropHostiles(ActiveEvent active, Ped player, long nowMs)
            {
                double chance = _context.Configuration.GetDouble("Events", "DropHostilesChance", 0.35);
                if (_rng.NextDouble() >= chance) return;
                Survivors.SurvivorManager survivors = null;
                try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                if (survivors == null) return;
                int count = SupplyDropPolicy.RollHostiles(_rng.NextDouble(), _dropConfig.HostileMin, _dropConfig.HostileMax);
                for (int i = 0; i < count; i++)
                {
                    try
                    {
                        // SP parity: hostiles close to crate (10f), not 60f away
                        var p = RingPoint(active.Target, 8f, 12f) ?? active.Target;
                        var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Bandit, false);
                        if (ped != null) active.Peds.Add(ped);
                    }
                    catch (Exception ex) { Logger.Debug("Drop hostile failed: {0}", ex.Message); }
                }
                if (count > 0)
                {
                    Logger.Info("Event: {0} hostiles converging on drop.", count);
                    NotifyEvent(_dropConfig.NotifyHostiles);
                }
            }
    
            private void ThrowFlare(Ped player, WorldPosition pos)
            {
                try
                {
                    uint flareHash = (uint)WeaponHash.Flare;
                    if (player != null && player.Exists())
                    {
                        Function.Call(Hash.SHOOT_SINGLE_BULLET_BETWEEN_COORDS,
                            pos.X, pos.Y, pos.Z + 3f, pos.X, pos.Y, pos.Z - 1f,
                            0, true, flareHash, player, false, false, 10f);
                    }
                }
                catch (Exception ex) { Logger.Debug("Supply flare throw failed: {0}", ex.Message); }
            }
    
            private void SpawnFlareOnGround(ActiveEvent active)
            {
                if (active.Crate == null || !active.Crate.Exists()) return;
                try
                {
                    var cratePos = active.Crate.Position;
                    Vector3 flarePos = new Vector3(cratePos.X + 0.6f, cratePos.Y + 0.6f, cratePos.Z);
                    string[] candidates = { "weapon_flare", "prop_flare_01b", "prop_flare_01", "prop_flare_02" };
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
                            active.FlareProp = prop;
                            break;
                        }
                        catch { }
                    }
                    StartGroundFlarePtfx(active, flarePos);
                }
                catch (Exception ex) { Logger.Debug("Spawn flare on ground failed: {0}", ex.Message); }
            }
    
            private void StartGroundFlarePtfx(ActiveEvent active, Vector3 pos)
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
                    Entity targetEntity = active.FlareProp != null && active.FlareProp.Exists() ? (Entity)active.FlareProp : active.Crate;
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
    
            private bool UpdateSupplyDrop(ActiveEvent active, Ped player, long nowMs)
            {
                // Evacuating escort owns its own update; finishes with cleanup.
                if (active.Phase == 4)
                {
                    return UpdateEvacuation(active, nowMs);
                }
                if (active.Phase == 0)
                {
                    return UpdateFlyby(active, player, nowMs);
                }
                UpdateFlybyExit(active, nowMs);
                if (active.Phase == 1)
                {
                    if (active.Crate == null || !active.Crate.Exists())
                    {
                        Logger.Warning("Event: supply drop lost its crate; releasing cap.");
                        CleanupActive(active);
                        return true;
                    }
                    if (!UpdateFallingPackage(active, nowMs)) return false;
                    if (!LandPackage(active, player, nowMs))
                    {
                        return AbortDropForRetry(active, "landing failed");
                    }
                    return false;
                }
                if (SupplyDropPolicy.FlareDue(nowMs, active.LastFlareMs, _dropConfig.FlareIntervalMs))
                {
                    ThrowFlare(player, active.Target);
                    active.LastFlareMs = nowMs;
                }
                if (SupplyDropPolicy.WarnDue(nowMs, active.ExpireMs, _dropConfig.WarnBeforeMs, active.Warned60))
                {
                    active.Warned60 = true;
                    NotifyEvent(_dropConfig.NotifyExpiring);
                }
                if (active.Phase == 2)
                {
                    // Settle-on-approach: the landing probe may have run with the
                    // area collision still unloaded (player far), leaving the
                    // crate floating or buried. Re-probe once the player is near
                    // and snap the crate + loot spot to the real ground.
                    if (!active.CrateSettled && active.Crate != null && active.Crate.Exists()
                        && player != null && player.Exists())
                    {
                        try
                        {
                            var cp = active.Crate.Position;
                            float sdx = player.Position.X - cp.X;
                            float sdy = player.Position.Y - cp.Y;
                            if (sdx * sdx + sdy * sdy <= 200f * 200f)
                            {
                                var reprobe = Extinction.WorldGeometry.GroundClamp(cp.X, cp.Y, active.Target.Z);
                                float wantZ = reprobe.Z + 0.05f;
                                float diff = cp.Z - wantZ;
                                bool sane = reprobe.Z > 1f && diff > -50f && diff < 50f;
                                if (sane && AirdropPolicy.NeedsSettle(cp.Z, wantZ, 0.5f))
                                {
                                    try { active.Crate.IsPositionFrozen = false; } catch { }
                                    active.Crate.Position = new Vector3(cp.X, cp.Y, wantZ);
                                    try { active.Crate.IsPositionFrozen = true; } catch { }
                                    active.Target = new WorldPosition(reprobe.X, reprobe.Y, reprobe.Z);
                                    try
                                    {
                                        var lootMgr = Loot();
                                        if (lootMgr != null && !string.IsNullOrEmpty(active.SpotName)
                                            && lootMgr.IsSpotAvailable(active.SpotName, nowMs))
                                        {
                                            lootMgr.RemoveSpot(active.SpotName);
                                            lootMgr.AddDynamicSpot(active.SpotName, active.Target, _dropConfig.SpotRadius,
                                                active.TierTable, Math.Max(60000, active.ExpireMs - nowMs),
                                                active.DropRolls, oneShot: true, bonusWeapons: active.BonusWeapons);
                                        }
                                    }
                                    catch { }
                                    Logger.Info("Event: crate settled to ground ({0:F1}m correction).", diff);
                                }
                                if (sane) active.CrateSettled = true;
                            }
                        }
                        catch (Exception ex) { Logger.Debug("Drop settle failed: {0}", ex.Message); }
                    }
                    // Exact crate blip only within CrateBlipRadius; before that
                    // the player navigates by the area circle + red smoke.
                    if (!active.CrateBlipped && active.Crate != null && active.Crate.Exists())
                    {
                        try
                        {
                            var cp = active.Crate.Position;
                            float cdx = player.Position.X - cp.X;
                            float cdy = player.Position.Y - cp.Y;
                            float cdz = player.Position.Z - cp.Z;
                            float cdist = (float)Math.Sqrt(cdx * cdx + cdy * cdy + cdz * cdz);
                            if (AirdropPolicy.BlipVisible(cdist, _dropConfig.CrateBlipRadius))
                            {
                                Logger.Info("Event: player within {0:F0}m, attaching crate blip.", cdist);
                                SwapToCrateBlip(active);
                            }
                        }
                        catch (Exception ex) { Logger.Debug("Drop blip gate failed: {0}", ex.Message); }
                    }
                    UpdateDropBlips(active, player, nowMs);
                    PruneGuardBlips(active);
                    if (!active.WarnedZone)
                    {
                        try
                        {
                            float zoneR = _dropConfig.ZoneRadius > 0f ? _dropConfig.ZoneRadius : _dropConfig.HostileRadius;
                            float dx = player.Position.X - active.Target.X;
                            float dy = player.Position.Y - active.Target.Y;
                            if (dx * dx + dy * dy <= zoneR * zoneR)
                            {
                                active.WarnedZone = true;
                                NotifyEvent(_dropConfig.NotifyHostileZone);
                            }
                        }
                        catch { }
                    }
                }
                var loot = Loot();
                if (loot == null)
                {
                    CleanupActive(active);
                    return true;
                }
                if (active.Phase >= 2
                    && !string.IsNullOrEmpty(active.SpotName)
                    && !loot.IsSpotAvailable(active.SpotName, nowMs))
                {
                    if (active.Phase == 2)
                    {
                        active.Phase = 3;
                        active.ExpireMs = Math.Min(active.ExpireMs, nowMs + 30000);
                        if (active.Blip != null)
                        {
                            try { active.Blip.Delete(); } catch { }
                            active.Blip = null;
                        }
                        NotifyEvent(_dropConfig.NotifyEmptied);
                        Logger.Info("Event: supply drop ({0}) looted.", active.TierTable);
                    }
                }
                return false;
            }
    
            /// <summary>
            /// Hotfix: a failed crate spawn retries (spaced) inside a window
            /// instead of aborting the whole flyby on the first miss. Returns
            /// true only when the event must be dropped from the active list.
            /// </summary>
            private bool TryReleaseWithRetry(ActiveEvent active, long nowMs, string reason)
            {
                if (!AirdropPolicy.RetryDue(nowMs, active.LastReleaseMs, _dropConfig.ReleaseRetryEveryMs))
                    return false;
                active.LastReleaseMs = nowMs;
                active.ReleaseAttempts++;
                Logger.Info("Event: releasing crate ({0}, attempt {1}).", reason, active.ReleaseAttempts);
                if (ReleaseCrate(active, nowMs, quietRetry: true)) return false;
                if (AirdropPolicy.ShouldRetryRelease(active.ReleaseAttempts, _dropConfig.ReleaseRetryMax,
                        nowMs, active.ReleaseTriggerMs, _dropConfig.ReleaseRetryWindowMs))
                {
                    Logger.Warning("Event: crate release failed (attempt {0}); retrying.", active.ReleaseAttempts);
                    return false;
                }
                return AbortDropForRetry(active, "no crate at release after retries");
            }
    
            /// <summary>
            /// Kinematic route guidance: the Titan is snapped along its straight
            /// route by elapsed time, then given matching velocity/heading.
            /// Physics is never simulated outside the streaming bubble, so
            /// velocity-only guidance left the plane frozen at spawn.
            /// </summary>
            private void AdvanceFlyby(ActiveEvent active, long nowMs)
            {
                try
                {
                    Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
                    if (plane == null || !plane.Exists()) return;
                    float elapsedSec = Math.Max(0f, (nowMs - active.FlyStartMs) / 1000f);
                    float travel = AirdropPolicy.RouteTravel(_dropConfig.FlybySpeed, elapsedSec);
                    float x = active.RouteStartX + active.FlyDirX * travel;
                    float y = active.RouteStartY + active.FlyDirY * travel;
                    try { plane.Position = new Vector3(x, y, active.RouteStartZ); } catch { return; }
                    try { plane.Velocity = active.FlyVelocity; } catch { }
                    try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, plane, true, true, false); } catch { }
                    try { Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, plane, _dropConfig.FlybySpeed); } catch { }
                }
                catch (Exception ex) { Logger.Debug("Drop flyby advance failed: {0}", ex.Message); }
            }
    
            private bool UpdateFlyby(ActiveEvent active, Ped player, long nowMs)
            {
                Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
                if (plane == null || !plane.Exists())
                {
                    if (!SupplyDropPolicy.FlybyTimedOut(nowMs, active.FlyStartMs, _dropConfig.StreamGraceMs))
                    {
                        return false;
                    }
                    if (active.ReleaseTriggerMs <= 0) active.ReleaseTriggerMs = nowMs;
                    Logger.Debug("Event: supply drop flyby never streamed; releasing at target.");
                    return TryReleaseWithRetry(active, nowMs, "fallback-no-plane");
                }
                AdvanceFlyby(active, nowMs);
                float dist2D = 0f;
                float currAlong = 0f;
                bool alongValid = false;
                try
                {
                    var pp = plane.Position;
                    float dx = pp.X - active.Target.X;
                    float dy = pp.Y - active.Target.Y;
                    dist2D = (float)Math.Sqrt(dx * dx + dy * dy);
                    currAlong = AirdropPolicy.AlongTrack(active.Target.X, active.Target.Y, pp.X, pp.Y, active.FlyDirX, active.FlyDirY);
                    alongValid = true;
                }
                catch { }
                if (!active.Prepared && AirdropPolicy.ShouldPrepare(dist2D, _dropConfig.AircraftTriggerDistance))
                {
                    active.Prepared = true;
                    Logger.Info("Event: Titan {0:F0}m out, preparing drop.", dist2D);
                    // Re-warm crate models while the area streams in; the
                    // announce-time preload may have expired from the cache.
                    PreloadCrateModels(active.TierTable);
                }
                bool crossed = alongValid && active.PrevAlongValid
                    && AirdropPolicy.HasPassedTarget(active.PrevAlong, currAlong);
                if (alongValid) { active.PrevAlong = currAlong; active.PrevAlongValid = true; }
                bool timedOut = SupplyDropPolicy.FlybyTimedOut(nowMs, active.FlyStartMs, _dropConfig.FlybyTimeoutMs);
                if (SupplyDropPolicy.ShouldRelease(dist2D, _dropConfig.ReleaseRadius)
                    || crossed
                    || timedOut)
                {
                    if (active.ReleaseTriggerMs <= 0) active.ReleaseTriggerMs = nowMs;
                    string reason = timedOut ? "timeout"
                        : crossed ? "crossed" : "radius";
                    try
                    {
                        var pp = plane.Position;
                        Logger.Info("Event: release trigger ({0}) dist={1:F0}m plane=({2:F0},{3:F0}) target=({4:F0},{5:F0}).",
                            reason, dist2D, pp.X, pp.Y, active.Target.X, active.Target.Y);
                    }
                    catch { }
                    return TryReleaseWithRetry(active, nowMs, reason);
                }
                return false;
            }
    
            /// <summary>
            /// Keeps the Titan flying straight past the target after release
            /// (end-to-end dispatch route) and despawns it past the far edge
            /// or on timeout. No-op once cleaned.
            /// </summary>
            private void UpdateFlybyExit(ActiveEvent active, long nowMs)
            {
                try
                {
                    if (active.Pilot == null) return;
                    Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
                    bool planeGone = true;
                    try { planeGone = plane == null || !plane.Exists(); } catch { planeGone = true; }
                    bool timedOut = SupplyDropPolicy.FlybyTimedOut(nowMs, active.FlyStartMs, _dropConfig.FlybyTimeoutMs);
                    if (!planeGone && !timedOut)
                    {
                        AdvanceFlyby(active, nowMs);
                        bool pastEdge = false;
                        try
                        {
                            var pp = plane.Position;
                            float dx = pp.X - active.Target.X;
                            float dy = pp.Y - active.Target.Y;
                            float fx = active.FlyVelocity.X;
                            float fy = active.FlyVelocity.Y;
                            float len = (float)Math.Sqrt(fx * fx + fy * fy);
                            if (len > 0.01f && (dx * fx + dy * fy) / len > _dropConfig.FlybyDistance) pastEdge = true;
                        }
                        catch { }
                        if (!pastEdge) return;
                    }
                    try { if (plane != null && plane.Exists()) plane.Delete(); } catch { }
                    try { if (active.Pilot != null && active.Pilot.Exists()) active.Pilot.Delete(); } catch { }
                    active.Pilot = null;
                    try { if (plane != null) active.Vehicles.Remove(plane); } catch { }
                    Logger.Debug("Event: supply drop flyby exited.");
                }
                catch (Exception ex) { Logger.Debug("Drop flyby exit failed: {0}", ex.Message); }
            }
    
            private bool UpdateFallingPackage(ActiveEvent active, long nowMs)
            {
                if (active.Crate == null || !active.Crate.Exists())
                {
                    return false;
                }
                float dt = Math.Max(0.05f, Math.Min(2f, (nowMs - active.LastPhysMs) / 1000f));
                active.LastPhysMs = nowMs;
                if (_dropConfig.Smoke && active.SmokeHandle == -2)
                {
                    try { Function.Call(Hash.START_ENTITY_FIRE, active.Crate); } catch { }
                }
                Vector3 pos;
                try { pos = active.Crate.Position; } catch { return false; }
                Vector3 vel = active.CrateVelocity;
                long elapsed = nowMs - active.FallStartMs;
                float groundZ = active.Target.Z;
                try
                {
                    var ground = Extinction.WorldGeometry.GroundClamp(pos.X, pos.Y, active.Target.Z);
                    groundZ = ground.Z;
                }
                catch { }
                bool landed;
                SupplyDropPolicy.FallStep(ref pos, ref vel, dt, elapsed,
                    _dropConfig.Gravity, _dropConfig.TerminalVelocity, _dropConfig.ChuteDelayMs,
                    _dropConfig.WindX, _dropConfig.WindY, groundZ, out landed);
                active.CrateVelocity = vel;
                try { active.Crate.Position = pos; } catch { }
                if (active.Chute != null && active.Chute.Exists())
                {
                    try { active.Chute.Position = new Vector3(pos.X, pos.Y, pos.Z + 3f); } catch { }
                }
                return landed;
            }
    
            /// <summary>
            /// Settles the fallen crate: validates open ground near the fall
            /// point (never teleports it across the map), freezes it, lights
            /// the flare, posts guards, registers the loot spot and refreshes
            /// the blip. Returns false when anything load-bearing failed so the
            /// caller aborts instead of leaving a marker without a crate.
            /// </summary>
            /// <summary>
            /// Flattest open landing near the fall point: the exact spot when
            /// flat, else a spiral search (10m..100m) for the first flat open
            /// ground, else the flattest candidate seen. Crates no longer settle
            /// on steep hillsides.
            /// </summary>
            private WorldPosition FindFlatLanding(float x, float y, float fallbackZ)
            {
                var first = Extinction.WorldGeometry.TryGetOpenLanding(x, y, fallbackZ);
                if (AirdropPolicy.IsFlatEnough(first.Z, SlopeSamples(first.X, first.Y, fallbackZ), _dropConfig.MaxSlopeDz))
                    return first;
                WorldPosition best = first;
                float bestSpread = SlopeSpread(first.Z, SlopeSamples(first.X, first.Y, fallbackZ));
                for (float r = 10f; r <= 100f; r += 10f)
                {
                    for (int k = 0; k < 8; k++)
                    {
                        double a = k * Math.PI / 4.0;
                        float cx = x + (float)Math.Cos(a) * r;
                        float cy = y + (float)Math.Sin(a) * r;
                        float cdx = cx - x;
                        float cdy = cy - y;
                        if (cdx * cdx + cdy * cdy > 150f * 150f) continue;
                        WorldPosition c;
                        try { c = Extinction.WorldGeometry.TryGetOpenLanding(cx, cy, fallbackZ); }
                        catch { continue; }
                        var samples = SlopeSamples(c.X, c.Y, fallbackZ);
                        if (AirdropPolicy.IsFlatEnough(c.Z, samples, _dropConfig.MaxSlopeDz))
                        {
                            Logger.Info("Event: drop landing adjusted to flat ground {0:F0}m away.", Math.Sqrt(cdx * cdx + cdy * cdy));
                            return c;
                        }
                        float spread = SlopeSpread(c.Z, samples);
                        if (spread < bestSpread) { bestSpread = spread; best = c; }
                    }
                }
                Logger.Warning("Event: no flat landing near fall point; using flattest (spread {0:F1}m).", bestSpread);
                return best;
            }
    
            private float[] SlopeSamples(float x, float y, float fallbackZ)
            {
                var samples = new float[8];
                for (int k = 0; k < 8; k++)
                {
                    double a = k * Math.PI / 4.0;
                    try { samples[k] = Extinction.WorldGeometry.GroundClamp(x + (float)Math.Cos(a) * 8f, y + (float)Math.Sin(a) * 8f, fallbackZ).Z; }
                    catch { samples[k] = fallbackZ; }
                }
                return samples;
            }
    
            private static float SlopeSpread(float centerZ, float[] samples)
            {
                float spread = 0f;
                if (samples == null) return spread;
                foreach (var z in samples)
                {
                    float dz = z - centerZ;
                    if (dz < 0f) dz = -dz;
                    if (dz > spread) spread = dz;
                }
                return spread;
            }
    
            private bool LandPackage(ActiveEvent active, Ped player, long nowMs)
            {
                try
                {
                    if (active.Crate == null || !active.Crate.Exists())
                    {
                        Logger.Warning("Event: supply drop landed without crate.");
                        return false;
                    }
                    var fallPos = active.Crate.Position;
                    var ground = FindFlatLanding(fallPos.X, fallPos.Y, active.Target.Z);
                    active.Target = ground;
                    active.Crate.Position = new Vector3(ground.X, ground.Y, ground.Z + 0.05f);
                    try { active.Crate.IsPositionFrozen = true; } catch { }
                    try { Function.Call(Hash.SET_ENTITY_LOD_DIST, active.Crate, 1000); } catch { }
                    try
                    {
                        var cmodel = new Model(active.Crate.Model.Hash);
                        cmodel.MarkAsNoLongerNeeded();
                    }
                    catch { }
                    active.Phase = 2;
                }
                catch (Exception ex)
                {
                    Logger.Warning("Event: supply drop landing failed: {0}.", ex.Message);
                    return false;
                }
                if (active.Chute != null)
                {
                    try { if (active.Chute.Exists()) active.Chute.Delete(); } catch { }
                    active.Chute = null;
                }
                SpawnFlareOnGround(active);
                ThrowFlare(player, active.Target);
                active.LastFlareMs = nowMs;
                SpawnDropGuards(active);
                BlipDropGuards(active);
                MaybeSpawnDropHostiles(active, player, nowMs);
                UpdateDropBlips(active, player, nowMs);
                try
                {
                    var loot = Loot();
                    if (loot != null && !string.IsNullOrEmpty(active.SpotName))
                    {
                        loot.RemoveSpot(active.SpotName);
                        loot.AddDynamicSpot(active.SpotName, active.Target, _dropConfig.SpotRadius,
                            active.TierTable, _dropConfig.SpotLifeMs, active.DropRolls, oneShot: true, bonusWeapons: active.BonusWeapons);
                        if (!loot.IsSpotAvailable(active.SpotName, nowMs))
                        {
                            Logger.Warning("Event: supply drop loot spot did not register; retrying.");
                            loot.AddDynamicSpot(active.SpotName, active.Target, _dropConfig.SpotRadius,
                                active.TierTable, _dropConfig.SpotLifeMs, active.DropRolls, oneShot: true, bonusWeapons: active.BonusWeapons);
                        }
                        if (!loot.IsSpotAvailable(active.SpotName, nowMs))
                        {
                            Logger.Warning("Event: supply drop loot spot missing; aborting.");
                            return false;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Logger.Warning("Event: supply drop spot failed: {0}.", ex.Message);
                    return false;
                }
                active.ExpireMs = nowMs + _dropConfig.SpotLifeMs;
                active.Warned60 = false;
                _dropAbortStreak = 0;
                Logger.Info("Event: supply drop ({0}) landed.", active.TierTable);
                NotifyEvent(_dropConfig.NotifyLanded);
                CueAudio("SELECT", GameAudio.FrontendSet);
                return true;
            }
    
            private void BlipDropGuards(ActiveEvent active)
            {
                foreach (var ped in active.Peds)
                {
                    try
                    {
                        if (ped == null || !ped.Exists()) continue;
                        var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, ped.Handle);
                        blip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                        blip.Name = "Militar hostil";
                        try { blip.IsFlashing = false; } catch { }
                        active.GuardBlips.Add(blip);
                    }
                    catch (Exception ex) { Logger.Debug("Drop guard blip failed: {0}", ex.Message); }
                }
            }
    
            /// <summary>
            /// Swaps the route blip for an entity blip that follows the crate
            /// from release to landing. IsShortRange off so it stays visible
            /// until the event ends or expires. On failure the coord blip is
            /// kept as fallback (never delete before the new one exists).
            /// </summary>
            private void SwapToCrateBlip(ActiveEvent active)
            {
                try
                {
                    if (active.CrateBlipped) return;
                    if (active.Crate == null || !active.Crate.Exists()) return;
                    Blip blip = null;
                    try { blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, active.Crate.Handle); } catch { return; }
                    if (blip == null) return;
                    blip.Sprite = ParseBlipSprite(_dropConfig.CrateBlipSprite, BlipSprite.CrateDrop);
                    blip.Color = ParseBlipColor(_dropConfig.BlipColorName, BlipColor.Yellow);
                    try { blip.IsShortRange = false; } catch { }
                    blip.Name = "Supply Drop";
                    active.ExtraBlips.Add(blip);
                    if (active.Blip != null)
                    {
                        try { active.Blip.Delete(); } catch { }
                        active.Blip = null;
                    }
                    active.CrateBlipped = true;
                    Logger.Info("Event: supply drop crate blipped.");
                }
                catch (Exception ex) { Logger.Debug("Drop blip swap failed: {0}", ex.Message); }
            }
    
            private void UpdateDropBlips(ActiveEvent active, Ped player, long nowMs)
            {
                try
                {
                    if (active.Crate == null || !active.Crate.Exists() || player == null || !player.Exists()) return;
                    if (nowMs - active.LastBlipNameMs > 15000)
                    {
                        active.LastBlipNameMs = nowMs;
                        string name = "Supply Drop " + SupplyDropPolicy.FormatTimer(active.ExpireMs - nowMs);
                        foreach (var blip in active.ExtraBlips)
                        {
                            try { if (blip != null) blip.Name = name; } catch { }
                        }
                    }
                }
                catch (Exception ex) { Logger.Debug("Drop blip update failed: {0}", ex.Message); }
            }
    
            /// <summary>
            /// Staged expiry: the signal dies immediately (smoke, blips, crate
            /// and loot spot are removed as "recovered"), but surviving guards
            /// board the Jeep and drive off instead of being deleted in front of
            /// the player. Returns false when there is no escort to stage, so the
            /// caller falls back to instant cleanup.
            /// </summary>
            private bool StartEvacuation(ActiveEvent active, WorldPosition playerPos, long nowMs)
            {
                try
                {
                    Ped firstAlive = null;
                    foreach (var ped in active.Peds)
                    {
                        try { if (ped != null && ped.Exists() && !ped.IsDead) { firstAlive = ped; break; } } catch { }
                    }
                    Vehicle jeep = null;
                    foreach (var veh in active.Vehicles)
                    {
                        try { if (veh != null && veh.Exists() && !veh.IsDead) { jeep = veh; break; } } catch { }
                    }
                    NotifyEvent(_dropConfig.NotifyExpired);
                    if (firstAlive == null || jeep == null)
                    {
                        Logger.Info("Event: supply drop expired with no escort to stage.");
                        return false;
                    }
                    StopDropSmoke(active);
                    if (active.Crate != null)
                    {
                        try { if (active.Crate.Exists()) active.Crate.Delete(); } catch { }
                        active.Crate = null;
                    }
                    if (active.Chute != null)
                    {
                        try { if (active.Chute.Exists()) active.Chute.Delete(); } catch { }
                        active.Chute = null;
                    }
                    if (active.FlareProp != null)
                    {
                        try { if (active.FlareProp.Exists()) active.FlareProp.Delete(); } catch { }
                        active.FlareProp = null;
                    }
                    if (active.Blip != null)
                    {
                        try { active.Blip.Delete(); } catch { }
                        active.Blip = null;
                    }
                    foreach (var blip in active.ExtraBlips)
                    {
                        try { if (blip != null) blip.Delete(); } catch { }
                    }
                    active.ExtraBlips.Clear();
                    try { if (!string.IsNullOrEmpty(active.SpotName)) Loot()?.RemoveSpot(active.SpotName); } catch { }
                    AirdropPolicy.EvacDestination(active.Target.X, active.Target.Y,
                        playerPos.X, playerPos.Y, _dropConfig.EvacDriveM,
                        out float dx, out float dy);
                    active.EvacDestX = dx;
                    active.EvacDestY = dy;
                    active.EvacUntilMs = nowMs + _dropConfig.EvacTimeoutMs;
                    active.LastRetaskMs = 0;
                    active.Phase = 4;
                    BoardEvac(active, jeep);
                    Logger.Info("Event: supply drop expired; escort evacuating to ({0:F0},{1:F0}).", dx, dy);
                    return true;
                }
                catch (Exception ex) { Logger.Debug("Drop evac start failed: {0}", ex.Message); return false; }
            }
    
            private void BoardEvac(ActiveEvent active, Vehicle jeep)
            {
                int seat = 0;
                foreach (var ped in active.Peds)
                {
                    try
                    {
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        Vehicle cur = null;
                        try { cur = ped.CurrentVehicle; } catch { }
                        if (cur != null && cur.Exists()) continue;
                        var target = seat < ConvoyCrewSeats.Length ? ConvoyCrewSeats[seat] : VehicleSeat.Any;
                        seat++;
                        try { ped.Task.EnterVehicle(jeep, target); } catch { }
                    }
                    catch { }
                }
            }
    
            /// <summary>
            /// Drives the evacuating escort until the Jeep is far enough from the
            /// crate or the evacuation times out. Retasks every 20s because the
            /// survivor AI may reclaim peds for combat near the player.
            /// Returns true when the event is cleaned up.
            /// </summary>
            private bool UpdateEvacuation(ActiveEvent active, long nowMs)
            {
                try
                {
                    Vehicle jeep = null;
                    foreach (var veh in active.Vehicles)
                    {
                        try { if (veh != null && veh.Exists() && !veh.IsDead) { jeep = veh; break; } } catch { }
                    }
                    if (jeep == null)
                    {
                        Logger.Info("Event: evacuation ride lost; cleaning up.");
                        CleanupActive(active);
                        return true;
                    }
                    float jdx = jeep.Position.X - active.Target.X;
                    float jdy = jeep.Position.Y - active.Target.Y;
                    float jdist = (float)Math.Sqrt(jdx * jdx + jdy * jdy);
                    if (AirdropPolicy.ShouldFinishEvac(jdist, nowMs, active.EvacUntilMs, _dropConfig.EvacFinishM))
                    {
                        Logger.Info("Event: escort evacuated ({0:F0}m out); cleaning up.", jdist);
                        CleanupActive(active);
                        return true;
                    }
                    if (nowMs - active.LastRetaskMs >= 20000)
                    {
                        active.LastRetaskMs = nowMs;
                        float destZ = active.Target.Z;
                        try { destZ = Extinction.WorldGeometry.GroundClamp(active.EvacDestX, active.EvacDestY, active.Target.Z).Z; } catch { }
                        var dest = new Vector3(active.EvacDestX, active.EvacDestY, destZ);
                        bool driving = false;
                        foreach (var ped in active.Peds)
                        {
                            try
                            {
                                if (ped == null || !ped.Exists() || ped.IsDead) continue;
                                Vehicle cur = null;
                                try { cur = ped.CurrentVehicle; } catch { }
                                if (cur != null && cur.Exists() && cur == jeep)
                                {
                                    if (!driving)
                                    {
                                        driving = true;
                                        try { ped.Task.DriveTo(jeep, dest, 25f, 5f, DrivingStyle.Rushed); } catch { }
                                    }
                                    continue;
                                }
                                if (cur != null && cur.Exists()) continue;
                                try { ped.Task.EnterVehicle(jeep, VehicleSeat.Any); } catch { }
                            }
                            catch { }
                        }
                    }
                    return false;
                }
                catch (Exception ex) { Logger.Debug("Drop evac update failed: {0}", ex.Message); return false; }
            }
    
            private void PruneGuardBlips(ActiveEvent active)
            {
                try
                {
                    for (int i = active.GuardBlips.Count - 1; i >= 0; i--)
                    {
                        bool alive = i < active.Peds.Count;
                        try
                        {
                            var ped = alive ? active.Peds[i] : null;
                            alive = ped != null && ped.Exists() && !ped.IsDead;
                        }
                        catch { alive = false; }
                        if (alive) continue;
                        try
                        {
                            var blip = active.GuardBlips[i];
                            if (blip != null) blip.Delete();
                        }
                        catch { }
                        active.GuardBlips.RemoveAt(i);
                    }
                }
                catch { }
            }

    }
}
