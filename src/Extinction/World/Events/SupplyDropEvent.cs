using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using GTA;
using GTA.Math;

namespace Extinction.World.Events
{
    /// <summary>
    /// Supply drop: a military airdrop announced by region, delivered by a
    /// Titan flyby (or placed directly on the legacy path), guarded by a
    /// military squad with an escape Jeep, and evacuated in stages on
    /// expiry. Phases: 0 flyby, 1 falling, 2 landed, 3 looted, 4 evac.
    /// One drop at a time. Logic moved verbatim from the scheduler; game
    /// access flows through <see cref="ISupplyDropWorld"/>.
    /// </summary>
    public sealed class SupplyDropEvent : IWorldEvent
    {
        private static readonly VehicleSeat[] EvacSeats = new VehicleSeat[]
        {
            VehicleSeat.Driver,
            VehicleSeat.Passenger,
            VehicleSeat.LeftRear,
            VehicleSeat.RightRear
        };

        private sealed class Drop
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
            public int Phase;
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

        private readonly GameContext _context;
        private readonly SupplyDropConfig _config;
        private readonly Random _rng;
        private readonly ISupplyDropWorld _world;
        private Drop _drop;
        private int _abortStreak;

        public SupplyDropEvent(GameContext context, SupplyDropConfig config, Random rng, ISupplyDropWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public WorldEventType Type => WorldEventType.SupplyDrop;

        /// <summary>Live drop (for status reporting; at most one).</summary>
        public int ActiveCount => _drop != null ? 1 : 0;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            // Military airdrop: fixed [Airdrop.*] (or legacy ring) selects the
            // target, region is announced first, then either a Titan flyby
            // releases the crate overhead (DropFlybyEnabled) or the crate is
            // placed directly (legacy SP parity). Tiers/loot unchanged.
            if (_drop != null)
            {
                _context.Logger.Debug("Supply drop skipped: another drop is active.");
                return false;
            }
            if (!_world.HasLoot()) return false;
            // Fase 2+band: fixed [Airdrop.*] inside the requester band first
            // (open-landing validated), legacy global/ring fallback when the
            // band is empty or the landing is invalid.
            WorldPosition? pos = null;
            string fixedName = null;
            float? fixedHeading = null;
            var band = AirdropPolicy.FilterLocationsByBand(
                _world.FixedLocations(), playerPos, _config.LocateMinM, _config.LocateMaxM);
            if (band.Count > 0)
            {
                var loc = _world.FixedLocations()[band[_rng.Next(band.Count)]];
                var g = _world.OpenLanding(loc.Position.X, loc.Position.Y, loc.Position.Z);
                if (g.Z > 1f && !_world.IsWaterAt(g))
                {
                    pos = g;
                    fixedName = loc.Name;
                    fixedHeading = loc.AircraftHeading;
                }
                else
                {
                    _context.Logger.Debug("Airdrop {0}: landing invalid, using fallback.", loc.Name);
                }
            }
            // Global random like SP request: anywhere on map, even desert while player in city
            if (pos == null) pos = _world.RandomMapPoint();
            if (pos == null) pos = _world.RingPoint(playerPos, _config.RingMin, _config.RingMax);
            if (pos == null)
            {
                _world.Notify(_config.NotifyNoSite);
                return false;
            }
            var ground = _world.OpenLanding(pos.Value.X, pos.Value.Y, pos.Value.Z);
            // Hillside guard: a steep/unprobed target buries the crate in
            // limbo. Re-roll the ring a few times, else abort free of charge
            // (returning false burns no cooldown).
            for (int reseed = 0; reseed < 4 && !DropGround.IsValidDropTarget(_world, ground, pos.Value, _config.MaxSlopeDz); reseed++)
            {
                var retry = _world.RingPoint(playerPos, _config.RingMin, _config.RingMax);
                if (retry == null) break;
                pos = retry;
                fixedName = null;
                fixedHeading = null;
                ground = _world.OpenLanding(pos.Value.X, pos.Value.Y, pos.Value.Z);
            }
            if (!DropGround.IsValidDropTarget(_world, ground, pos.Value, _config.MaxSlopeDz))
            {
                _context.Logger.Warning("Event: supply drop target invalid after reseeds; aborting.");
                _world.Notify(_config.NotifyNoSite);
                return false;
            }
            var tier = SupplyDropPolicy.TierForRoll(_rng.NextDouble(), _config.MedicalWeight, _config.BaseWeight);
            string tierTable = SupplyDropPolicy.TierTable(tier);
            string name = _world.NextSpotName("SupplyDrop", nowMs);
            // Announce 1/2: region first, exact point only after release.
            string region = fixedName ?? _world.RegionName(ground);
            _context.Logger.Info("Event: military airdrop announced for {0} (tier {1}).", region, tierTable);
            _world.Notify(EventText.SafeFormat(_config.NotifyAnnounced, "Aviao militar rumo a {0}! Prepare-se!", region));
            _world.PreloadModels(tierTable);
            if (_config.FlybyEnabled)
            {
                return FireFlyby(ground, tier, tierTable, name, fixedHeading, nowMs);
            }
            // SP uses prop_mil_crate_01 for weapons, ex_prop_crate_closed_bc for loot - keep our tier mapping but force valid fallback
            string crateModel = tier == SupplyDropTier.Military ? "prop_mil_crate_01" : "ex_prop_crate_closed_bc";
            Prop crate = _world.SpawnCrateAt(ground, new[] { crateModel, "prop_mil_crate_01", "ex_prop_crate_closed_bc", "prop_box_wood05a" });
            if (crate == null || !_world.ExistsProp(crate))
            {
                _context.Logger.Warning("Event: supply drop crate failed at {0}; aborting with retry.", ground);
                var tmp = new Drop { SpotName = name, Target = ground };
                return AbortDropForRetry(tmp, "no crate at spawn");
            }
            // Area blip only (region circle, long-range). The exact crate
            // blip attaches once the player is within CrateBlipRadius.
            Blip areaBlip = _world.CreateAreaBlip(ground);
            Blip blip = areaBlip ?? _world.AttachDropBlip(ground);
            int bonusWeapons = tier == SupplyDropTier.Military
                ? _config.DropWeaponMin + _rng.Next(_config.DropWeaponMax - _config.DropWeaponMin + 1)
                : 0;
            // Legacy path (DropFlybyEnabled=false): crate directly on ground,
            // no flyby - fixes invisible crate & falling physics.
            var drop = new Drop
            {
                ExpireMs = nowMs + _config.SpotLifeMs,
                Blip = blip,
                SpotName = name,
                Target = ground,
                Phase = 2, // already landed like SP
                TierTable = tierTable,
                DropRolls = _config.DropRolls,
                BonusWeapons = bonusWeapons,
                ModdedChance = _config.ModdedChance,
                Crate = crate
            };
            _world.SetCrateFrozen(crate, true);
            _world.SetLodDist(crate, 1000);
            // SP parity: flare 5f around crate with exp_grd_flare - single particle + flare prop
            try { drop.FlareProp = _world.SpawnFlare(crate, ToWorld(CratePos(drop))); }
            catch (Exception ex) { _context.Logger.Debug("Spawn flare on ground failed: {0}", ex.Message); }
            // Register loot immediately (SP has no spot, direct loot - we keep loot spot at crate)
            try
            {
                _world.AddSpot(name, ground, _config.SpotRadius, tierTable, _config.SpotLifeMs, _config.DropRolls, true, bonusWeapons, _config.ModdedChance);
                if (!_world.IsSpotAvailable(name, nowMs))
                    _context.Logger.Warning("Event: supply drop loot spot did not register at {0}.", ground);
            }
            catch (Exception ex) { _context.Logger.Debug("Drop spot failed: {0}", ex.Message); }
            // Guards tight to crate (SP: Around(10f)), not 45f away.
            // Single Jeep lives in the guard spawn (DropJeepModel).
            SpawnDropGuards(drop);
            BlipDropGuards(drop);
            MaybeSpawnDropHostiles(drop, nowMs);
            _drop = drop;
            _world.EmitNoise(NoiseType.Vehicle, ground, 200f);
            _abortStreak = 0;
            _context.Logger.Info("Event: supply drop ({0}) placed at {1} (SP parity).", tierTable, ground);
            _world.Notify(EventText.SafeFormat(_config.NotifyPlaced, "Suprimentos {0} pousaram! Ver fumaça amarela!", SupplyDropPolicy.TierLabel(tier)));
            _world.ShowToast("~y~Merryweather~s~ " + tierTable + " drop nearby.");
            return true;
        }

        /// <summary>
        /// Fase 2 flyby path: Titan spawns far away on a straight route over
        /// the target (Phase 0). Guards, loot spot and exact crate blip only
        /// appear after release/landing. Falls back to direct placement when
        /// the plane never streams (ReleaseCrate handles the no-plane case).
        /// </summary>
        private bool FireFlyby(WorldPosition ground, SupplyDropTier tier, string tierTable, string name, float? aircraftHeading, long nowMs)
        {
            int bonusWeapons = tier == SupplyDropTier.Military
                ? _config.DropWeaponMin + _rng.Next(_config.DropWeaponMax - _config.DropWeaponMin + 1)
                : 0;
            var drop = new Drop
            {
                ExpireMs = nowMs + _config.FlybyTimeoutMs + _config.SpotLifeMs,
                SpotName = name,
                Target = ground,
                Phase = 0,
                TierTable = tierTable,
                DropRolls = _config.DropRolls,
                BonusWeapons = bonusWeapons,
                ModdedChance = _config.ModdedChance,
                FlyStartMs = nowMs
            };
            if (!SpawnFlyby(drop, ground, aircraftHeading))
            {
                _context.Logger.Warning("Event: supply drop flyby failed at {0}; aborting with retry.", ground);
                return AbortDropForRetry(drop, "no plane at spawn");
            }
            // Region-level circle only; the exact crate blip attaches at release.
            drop.Blip = _world.CreateAreaBlip(ground);
            _drop = drop;
            try { _world.EmitNoise(NoiseType.Vehicle, ground, 200f); } catch { }
            _abortStreak = 0;
            _context.Logger.Info("Event: Titan airborne for {0} ({1}).", ground, tierTable);
            return true;
        }

        /// <summary>
        /// Fase 2: straight-line Titan pass over the target. With a fixed
        /// [Airdrop.*] heading the route is deterministic (0=N, 90=E);
        /// otherwise a random approach is used (legacy behavior).
        /// </summary>
        private bool SpawnFlyby(Drop drop, WorldPosition target, float? aircraftHeading)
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
                    target.X - dx * _config.FlybyDistance,
                    target.Y - dy * _config.FlybyDistance,
                    target.Z + _config.FlybyAltitude);
                var plane = _world.SpawnPlane(start);
                if (plane == null) return false;
                var pilot = _world.SpawnPilot(start);
                if (pilot == null)
                {
                    _world.DeleteVehicle(plane);
                    return false;
                }
                _world.MakeMission(plane);
                _world.MakeMission(pilot);
                _world.SeatPilot(pilot, plane);
                _world.SetPlaneVelocity(plane, dx * _config.FlybySpeed, dy * _config.FlybySpeed);
                _world.SetPlaneHeading(plane, (float)(Math.Atan2(dy, dx) * 180.0 / Math.PI));
                drop.Vehicles.Add(plane);
                drop.Pilot = pilot;
                drop.FlyVelocity = new Vector3(dx * _config.FlybySpeed, dy * _config.FlybySpeed, 0f);
                drop.FlyDirX = dx;
                drop.FlyDirY = dy;
                drop.RouteStartX = start.X;
                drop.RouteStartY = start.Y;
                drop.RouteStartZ = start.Z;
                drop.PrevAlong = -_config.FlybyDistance;
                drop.PrevAlongValid = true;
                drop.Prepared = false;
                return true;
            }
            catch (Exception ex) { _context.Logger.Debug("Drop flyby failed: {0}", ex.Message); return false; }
        }

        /// <summary>
        /// Aborts a drop that can never complete (no crate model) without
        /// burning the 30-minute cooldown: the next roll may refire soon,
        /// unless aborts repeat (broken streaming), in which case back off.
        /// </summary>
        private bool AbortDropForRetry(Drop drop, string reason)
        {
            _abortStreak++;
            _context.Logger.Warning("Event: supply drop aborted ({0}); streak={1}.", reason, _abortStreak);
            _world.Notify(_config.NotifyFailed);
            ReleaseDrop(drop);
            if (_abortStreak < 3)
            {
                try { _world.RefundCooldown(); } catch { }
            }
            return true;
        }

        private bool ReleaseCrate(Drop drop, long nowMs, bool quietRetry = false)
        {
            try
            {
                Vehicle plane = drop.Vehicles.Count > 0 ? drop.Vehicles[0] : null;
                Vector3 origin;
                Vector3 velocity;
                bool planeUsable = false;
                try { planeUsable = _world.ExistsVehicle(plane); } catch { planeUsable = false; }
                if (planeUsable)
                {
                    var pp = _world.PlanePos(plane);
                    float pdx = pp.X - drop.Target.X;
                    float pdy = pp.Y - drop.Target.Y;
                    float pdist = (float)Math.Sqrt(pdx * pdx + pdy * pdy);
                    if (AirdropPolicy.ClampReleaseOrigin(pdist, _config.ReleaseClampM))
                    {
                        _context.Logger.Warning("Event: plane {0:F0}m off target; releasing over announced point.", pdist);
                        planeUsable = false;
                    }
                    else
                    {
                        // Vertical sanity: a plane inside/near rock (hillside
                        // crossing) must not release from its own position.
                        try
                        {
                            var tg = _world.OutdoorGround(pp.X, pp.Y, pp.Z) ?? _world.Ground(pp.X, pp.Y, pp.Z);
                            if (tg != null && AirdropPolicy.ReleaseAltUnsafe(pp.Z, tg.Value.Z, true, 30f))
                            {
                                _context.Logger.Warning("Event: plane too low over terrain; releasing over announced point.");
                                planeUsable = false;
                            }
                        }
                        catch { }
                    }
                }
                if (planeUsable)
                {
                    var pp = _world.PlanePos(plane);
                    origin = new Vector3(pp.X, pp.Y, pp.Z - 2f);
                    try { velocity = _world.PlaneVel(plane); } catch { velocity = drop.FlyVelocity; }
                    velocity = SupplyDropPolicy.DampReleaseVelocity(velocity, _config.ReleaseDamp);
                }
                else
                {
                    origin = new Vector3(drop.Target.X, drop.Target.Y, drop.Target.Z + _config.SkyHeight);
                    velocity = new Vector3(0f, 0f, 0f);
                    try
                    {
                        if (drop.Pilot != null && _world.ExistsPed(drop.Pilot)) _world.DeletePed(drop.Pilot);
                    }
                    catch { }
                    drop.Pilot = null;
                }
                var cratePos = new WorldPosition(origin.X, origin.Y, origin.Z);
                Prop crate = _world.SpawnCrateAt(cratePos, SupplyDropPolicy.CrateModels(SupplyDropPolicy.TierForTable(drop.TierTable)));
                if (crate == null || !_world.ExistsProp(crate))
                {
                    _context.Logger.Warning("Event: supply drop crate failed; retrying with defaults.");
                    crate = _world.SpawnCrateAt(cratePos, new[] { "prop_crate_01a", "prop_box_wood05a" });
                }
                if (crate == null || !_world.ExistsProp(crate))
                {
                    // Intermediate retries stay quiet; only the final abort
                    // notifies (via AbortDropForRetry).
                    if (!quietRetry) _world.Notify(_config.NotifyFailed);
                    return false;
                }
                Prop chute = _world.SpawnChute(new WorldPosition(origin.X, origin.Y, origin.Z + 3f));
                drop.Crate = crate;
                drop.Chute = chute;
                drop.CrateVelocity = velocity;
                drop.Phase = 1;
                drop.FallStartMs = nowMs;
                drop.LastPhysMs = nowMs;
                drop.SmokeHandle = _world.StartSmoke(crate);
                _context.Logger.Info("Event: supply drop ({0}) released.", drop.TierTable);
                _world.Notify(_config.NotifyLaunched);
                return true;
            }
            catch (Exception ex) { _context.Logger.Debug("Drop release failed: {0}", ex.Message); return false; }
        }

        /// <summary>Advances the live drop (at most one).</summary>
        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            var drop = _drop;
            if (drop == null) return;
            if (EventPolicy.IsExpired(nowMs, drop.ExpireMs))
            {
                // Landed drops evacuate in stages instead of vanishing;
                // evacuating escorts own their lifetime until finished.
                if (drop.Phase == 2 && StartEvacuation(drop, playerPos, nowMs)) return;
                if (drop.Phase == 4) return;
                ReleaseDrop(drop);
                _drop = null;
                return;
            }
            if (UpdateDrop(drop, player, playerPos, nowMs))
            {
                _drop = null;
            }
        }

        /// <summary>Releases the live drop (scheduler shutdown).</summary>
        public void Reset()
        {
            if (_drop == null) return;
            ReleaseDrop(_drop);
            _drop = null;
        }

        /// <summary>True when the drop left the live set (already cleaned where needed).</summary>
        private bool UpdateDrop(Drop drop, Ped player, WorldPosition playerPos, long nowMs)
        {
            // Evacuating escort owns its own update; finishes with cleanup.
            if (drop.Phase == 4)
            {
                if (UpdateEvacuation(drop, nowMs))
                {
                    ReleaseDrop(drop);
                    return true;
                }
                return false;
            }
            if (drop.Phase == 0)
            {
                return UpdateFlyby(drop, player, nowMs);
            }
            UpdateFlybyExit(drop, nowMs);
            if (drop.Phase == 1)
            {
                if (drop.Crate == null || !_world.ExistsProp(drop.Crate))
                {
                    _context.Logger.Warning("Event: supply drop lost its crate; releasing cap.");
                    ReleaseDrop(drop);
                    return true;
                }
                if (!UpdateFallingPackage(drop, player, nowMs)) return false;
                if (!LandPackage(drop, player, nowMs))
                {
                    return AbortDropForRetry(drop, "landing failed");
                }
                return false;
            }
            if (SupplyDropPolicy.FlareDue(nowMs, drop.LastFlareMs, _config.FlareIntervalMs))
            {
                _world.ThrowFlare(player, drop.Target);
                drop.LastFlareMs = nowMs;
            }
            if (SupplyDropPolicy.WarnDue(nowMs, drop.ExpireMs, _config.WarnBeforeMs, drop.Warned60))
            {
                drop.Warned60 = true;
                _world.Notify(_config.NotifyExpiring);
            }
            if (drop.Phase == 2)
            {
                UpdateLanded(drop, player, playerPos, nowMs);
            }
            if (!_world.HasLoot())
            {
                ReleaseDrop(drop);
                return true;
            }
            if (drop.Phase >= 2
                && !string.IsNullOrEmpty(drop.SpotName)
                && !_world.IsSpotAvailable(drop.SpotName, nowMs))
            {
                if (drop.Phase == 2)
                {
                    drop.Phase = 3;
                    drop.ExpireMs = Math.Min(drop.ExpireMs, nowMs + 30000);
                    if (drop.Blip != null)
                    {
                        _world.DeleteBlip(drop.Blip);
                        drop.Blip = null;
                    }
                    _world.Notify(_config.NotifyEmptied);
                    _context.Logger.Info("Event: supply drop ({0}) looted.", drop.TierTable);
                }
            }
            return false;
        }

        private void UpdateLanded(Drop drop, Ped player, WorldPosition playerPos, long nowMs)
        {
            // Settle-on-approach: the landing probe may have run with the
            // area collision still unloaded (player far), leaving the
            // crate floating or buried. Re-probe once the player is near
            // and snap the crate + loot spot to the real ground.
            if (!drop.CrateSettled && drop.Crate != null && _world.ExistsProp(drop.Crate)
                && _world.IsAlivePed(player))
            {
                try
                {
                    var cp = _world.PropPos(drop.Crate);
                    var pp = _world.PlayerPos(player);
                    float sdx = pp.X - cp.X;
                    float sdy = pp.Y - cp.Y;
                    if (sdx * sdx + sdy * sdy <= 200f * 200f)
                    {
                        var reprobe = _world.GroundClamp(cp.X, cp.Y, drop.Target.Z);
                        float wantZ = reprobe.Z + 0.05f;
                        float diff = cp.Z - wantZ;
                        // Tight window on purpose: a large correction is
                        // a bad probe on a slope, and teleporting there
                        // buries the crate. Flat reprobe only.
                        bool flat = AirdropPolicy.IsFlatEnough(reprobe.Z, DropGround.SlopeSamples(_world, reprobe.X, reprobe.Y, drop.Target.Z), _config.MaxSlopeDz);
                        bool sane = reprobe.Z > 1f && diff > -5f && diff < 5f && flat && !DropGround.IsBuriedLanding(_world, reprobe.X, reprobe.Y, reprobe.Z);
                        if (sane && AirdropPolicy.NeedsSettle(cp.Z, wantZ, 0.5f))
                        {
                            _world.SetCrateFrozen(drop.Crate, false);
                            _world.SetPropPos(drop.Crate, new Vector3(cp.X, cp.Y, wantZ));
                            _world.SetCrateFrozen(drop.Crate, true);
                            drop.Target = new WorldPosition(reprobe.X, reprobe.Y, reprobe.Z);
                            try
                            {
                                if (!string.IsNullOrEmpty(drop.SpotName)
                                    && _world.IsSpotAvailable(drop.SpotName, nowMs))
                                {
                                    _world.MoveSpot(drop.SpotName, drop.Target, _config.SpotRadius,
                                        drop.TierTable, Math.Max(60000, drop.ExpireMs - nowMs),
                                        drop.DropRolls, true, drop.BonusWeapons, drop.ModdedChance);
                                }
                            }
                            catch { }
                            _context.Logger.Info("Event: crate settled to ground ({0:F1}m correction).", diff);
                        }
                        if (sane) drop.CrateSettled = true;
                    }
                }
                catch (Exception ex) { _context.Logger.Debug("Drop settle failed: {0}", ex.Message); }
            }
            // Exact crate blip only within CrateBlipRadius; before that
            // the player navigates by the area circle + red smoke.
            if (!drop.CrateBlipped && drop.Crate != null && _world.ExistsProp(drop.Crate))
            {
                try
                {
                    var cp = _world.PropPos(drop.Crate);
                    var pp = _world.PlayerPos(player);
                    float cdx = pp.X - cp.X;
                    float cdy = pp.Y - cp.Y;
                    float cdz = pp.Z - cp.Z;
                    float cdist = (float)Math.Sqrt(cdx * cdx + cdy * cdy + cdz * cdz);
                    if (AirdropPolicy.BlipVisible(cdist, _config.CrateBlipRadius))
                    {
                        _context.Logger.Info("Event: player within {0:F0}m, attaching crate blip.", cdist);
                        SwapToCrateBlip(drop);
                    }
                }
                catch (Exception ex) { _context.Logger.Debug("Drop blip gate failed: {0}", ex.Message); }
            }
            UpdateDropBlips(drop, player, nowMs);
            PruneGuardBlips(drop);
            if (!drop.WarnedZone)
            {
                try
                {
                    float zoneR = _config.ZoneRadius > 0f ? _config.ZoneRadius : _config.HostileRadius;
                    var pp = _world.PlayerPos(player);
                    float dx = pp.X - drop.Target.X;
                    float dy = pp.Y - drop.Target.Y;
                    if (dx * dx + dy * dy <= zoneR * zoneR)
                    {
                        drop.WarnedZone = true;
                        _world.Notify(_config.NotifyHostileZone);
                    }
                }
                catch { }
            }
        }

        /// <summary>
        /// Hotfix: a failed crate spawn retries (spaced) inside a window
        /// instead of aborting the whole flyby on the first miss. Returns
        /// true only when the event must be dropped from the live set.
        /// </summary>
        private bool TryReleaseWithRetry(Drop drop, long nowMs, string reason)
        {
            if (!AirdropPolicy.RetryDue(nowMs, drop.LastReleaseMs, _config.ReleaseRetryEveryMs))
                return false;
            drop.LastReleaseMs = nowMs;
            drop.ReleaseAttempts++;
            _context.Logger.Info("Event: releasing crate ({0}, attempt {1}).", reason, drop.ReleaseAttempts);
            if (ReleaseCrate(drop, nowMs, quietRetry: true)) return false;
            if (AirdropPolicy.ShouldRetryRelease(drop.ReleaseAttempts, _config.ReleaseRetryMax,
                    nowMs, drop.ReleaseTriggerMs, _config.ReleaseRetryWindowMs))
            {
                _context.Logger.Warning("Event: crate release failed (attempt {0}); retrying.", drop.ReleaseAttempts);
                return false;
            }
            return AbortDropForRetry(drop, "no crate at release after retries");
        }

        /// <summary>
        /// Kinematic route guidance: the Titan is snapped along its straight
        /// route by elapsed time, then given matching velocity/heading.
        /// Physics is never simulated outside the streaming bubble, so
        /// velocity-only guidance left the plane frozen at spawn.
        /// </summary>
        private void AdvanceFlyby(Drop drop, long nowMs)
        {
            try
            {
                Vehicle plane = drop.Vehicles.Count > 0 ? drop.Vehicles[0] : null;
                if (!_world.ExistsVehicle(plane)) return;
                float elapsedSec = Math.Max(0f, GameClock.ElapsedMs(nowMs, drop.FlyStartMs) / 1000f);
                float travel = AirdropPolicy.RouteTravel(_config.FlybySpeed, elapsedSec);
                float x = drop.RouteStartX + drop.FlyDirX * travel;
                float y = drop.RouteStartY + drop.FlyDirY * travel;
                // Terrain following: never fly below ground + clearance,
                // or the Titan crosses hillsides and releases inside rock.
                float z = drop.RouteStartZ;
                try
                {
                    var tp = _world.PlanePos(plane);
                    var tg = _world.OutdoorGround(tp.X, tp.Y, tp.Z) ?? _world.Ground(tp.X, tp.Y, tp.Z);
                    if (tg != null) z = AirdropPolicy.FlySafeZ(drop.RouteStartZ, tg.Value.Z, true, _config.FlyClearanceM);
                }
                catch { }
                if (!_world.SetEntityPos(plane, new Vector3(x, y, z))) return;
                _world.SetPlaneVelocity(plane, drop.FlyVelocity.X, drop.FlyVelocity.Y);
                _world.KeepEngineOn(plane, _config.FlybySpeed);
            }
            catch (Exception ex) { _context.Logger.Debug("Drop flyby advance failed: {0}", ex.Message); }
        }

        private bool UpdateFlyby(Drop drop, Ped player, long nowMs)
        {
            Vehicle plane = drop.Vehicles.Count > 0 ? drop.Vehicles[0] : null;
            if (!_world.ExistsVehicle(plane))
            {
                if (!SupplyDropPolicy.FlybyTimedOut(nowMs, drop.FlyStartMs, _config.StreamGraceMs))
                {
                    return false;
                }
                if (drop.ReleaseTriggerMs <= 0) drop.ReleaseTriggerMs = nowMs;
                _context.Logger.Debug("Event: supply drop flyby never streamed; releasing at target.");
                return TryReleaseWithRetry(drop, nowMs, "fallback-no-plane");
            }
            AdvanceFlyby(drop, nowMs);
            float dist2D = 0f;
            float currAlong = 0f;
            bool alongValid = false;
            try
            {
                var pp = _world.PlanePos(plane);
                float dx = pp.X - drop.Target.X;
                float dy = pp.Y - drop.Target.Y;
                dist2D = (float)Math.Sqrt(dx * dx + dy * dy);
                currAlong = AirdropPolicy.AlongTrack(drop.Target.X, drop.Target.Y, pp.X, pp.Y, drop.FlyDirX, drop.FlyDirY);
                alongValid = true;
            }
            catch { }
            if (!drop.Prepared && AirdropPolicy.ShouldPrepare(dist2D, _config.AircraftTriggerDistance))
            {
                drop.Prepared = true;
                _context.Logger.Info("Event: Titan {0:F0}m out, preparing drop.", dist2D);
                // Re-warm crate models while the area streams in; the
                // announce-time preload may have expired from the cache.
                _world.PreloadModels(drop.TierTable);
            }
            bool crossed = alongValid && drop.PrevAlongValid
                && AirdropPolicy.HasPassedTarget(drop.PrevAlong, currAlong);
            if (alongValid) { drop.PrevAlong = currAlong; drop.PrevAlongValid = true; }
            bool timedOut = SupplyDropPolicy.FlybyTimedOut(nowMs, drop.FlyStartMs, _config.FlybyTimeoutMs);
            if (SupplyDropPolicy.ShouldRelease(dist2D, _config.ReleaseRadius)
                || crossed
                || timedOut)
            {
                if (drop.ReleaseTriggerMs <= 0) drop.ReleaseTriggerMs = nowMs;
                string reason = timedOut ? "timeout"
                    : crossed ? "crossed" : "radius";
                try
                {
                    var pp = _world.PlanePos(plane);
                    _context.Logger.Info("Event: release trigger ({0}) dist={1:F0}m plane=({2:F0},{3:F0}) target=({4:F0},{5:F0}).",
                        reason, dist2D, pp.X, pp.Y, drop.Target.X, drop.Target.Y);
                }
                catch { }
                return TryReleaseWithRetry(drop, nowMs, reason);
            }
            return false;
        }

        /// <summary>
        /// Keeps the Titan flying straight past the target after release
        /// (end-to-end dispatch route) and despawns it past the far edge
        /// or on timeout. No-op once cleaned.
        /// </summary>
        private void UpdateFlybyExit(Drop drop, long nowMs)
        {
            try
            {
                if (drop.Pilot == null) return;
                Vehicle plane = drop.Vehicles.Count > 0 ? drop.Vehicles[0] : null;
                bool planeGone = true;
                try { planeGone = !_world.ExistsVehicle(plane); } catch { planeGone = true; }
                bool timedOut = SupplyDropPolicy.FlybyTimedOut(nowMs, drop.FlyStartMs, _config.FlybyTimeoutMs);
                if (!planeGone && !timedOut)
                {
                    AdvanceFlyby(drop, nowMs);
                    bool pastEdge = false;
                    try
                    {
                        var pp = _world.PlanePos(plane);
                        float dx = pp.X - drop.Target.X;
                        float dy = pp.Y - drop.Target.Y;
                        float fx = drop.FlyVelocity.X;
                        float fy = drop.FlyVelocity.Y;
                        float len = (float)Math.Sqrt(fx * fx + fy * fy);
                        if (len > 0.01f && (dx * fx + dy * fy) / len > _config.FlybyDistance) pastEdge = true;
                    }
                    catch { }
                    if (!pastEdge) return;
                }
                if (plane != null && _world.ExistsVehicle(plane)) _world.DeleteVehicle(plane);
                if (drop.Pilot != null && _world.ExistsPed(drop.Pilot)) _world.DeletePed(drop.Pilot);
                drop.Pilot = null;
                try { if (plane != null) drop.Vehicles.Remove(plane); } catch { }
                _context.Logger.Debug("Event: supply drop flyby exited.");
            }
            catch (Exception ex) { _context.Logger.Debug("Drop flyby exit failed: {0}", ex.Message); }
        }

        private bool UpdateFallingPackage(Drop drop, Ped player, long nowMs)
        {
            if (drop.Crate == null || !_world.ExistsProp(drop.Crate))
            {
                return false;
            }
            // Blind probes are only trustworthy with collision loaded
            // (player near); far away the area may not be streamed, so the
            // descent continues on the legacy fallback instead of aborting.
            bool collisionLoaded = false;
            try
            {
                if (_world.IsAlivePed(player) && drop.Crate != null && _world.ExistsProp(drop.Crate))
                {
                    var pp = _world.PlayerPos(player);
                    var cp = _world.PropPos(drop.Crate);
                    float pdx = pp.X - cp.X;
                    float pdy = pp.Y - cp.Y;
                    collisionLoaded = pdx * pdx + pdy * pdy <= 350f * 350f;
                }
            }
            catch { }
            float dt = Math.Max(0.05f, Math.Min(2f, GameClock.ElapsedMs(nowMs, drop.LastPhysMs) / 1000f));
            drop.LastPhysMs = nowMs;
            if (_config.Smoke && drop.SmokeHandle == -2)
            {
                _world.RestartFire(drop.Crate);
            }
            Vector3 pos;
            try { pos = _world.PropPos(drop.Crate); } catch { return false; }
            Vector3 vel = drop.CrateVelocity;
            long elapsed = GameClock.ElapsedMs(nowMs, drop.FallStartMs);
            // Swept ground: probe at step start AND end. Hillsides rise
            // between probes, and a blind probe (fallback) must stop the
            // descent for validation instead of tunneling through rock.
            float startGround = DropGround.ProbeFallGround(_world, pos.X, pos.Y, drop.Target.Z, out _);
            float stepDt = SupplyDropPolicy.ClampFallDt(dt, -vel.Z, pos.Z - startGround, _config.MaxFallStepM);
            bool landed;
            SupplyDropPolicy.FallStep(ref pos, ref vel, stepDt, elapsed,
                _config.Gravity, _config.TerminalVelocity, _config.ChuteDelayMs,
                _config.WindX, _config.WindY, startGround, out landed);
            float endGround = DropGround.ProbeFallGround(_world, pos.X, pos.Y, drop.Target.Z, out bool endValid);
            if (!endValid && collisionLoaded)
            {
                // Unprobable terrain under loaded collision: stop here and
                // let landing validation decide instead of tunneling.
                landed = true;
            }
            else
            {
                float swept = SupplyDropPolicy.SweptGroundZ(startGround, endGround);
                if (pos.Z <= swept)
                {
                    pos.Z = swept;
                    landed = true;
                }
            }
            drop.CrateVelocity = vel;
            _world.SetPropPos(drop.Crate, pos);
            if (drop.Chute != null && _world.ExistsProp(drop.Chute))
            {
                _world.SetPropPos(drop.Chute, new Vector3(pos.X, pos.Y, pos.Z + 3f));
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
        private bool LandPackage(Drop drop, Ped player, long nowMs)
        {
            try
            {
                if (drop.Crate == null || !_world.ExistsProp(drop.Crate))
                {
                    _context.Logger.Warning("Event: supply drop landed without crate.");
                    return false;
                }
                var fallPos = _world.PropPos(drop.Crate);
                var ground = DropGround.FindFlatLanding(_world,
                    (f, a) => _context.Logger.Info(f, a),
                    (f, a) => _context.Logger.Warning(f, a),
                    fallPos.X, fallPos.Y, drop.Target.Z, _config.MaxSlopeDz);
                // Never mark loot inside rock: real ground well above the
                // result means the point is buried (hillside tunneling).
                // Steep fallbacks are rejected too — the abort path refunds
                // the cooldown and the next roll picks a new target.
                if (DropGround.IsBuriedLanding(_world, ground.X, ground.Y, ground.Z)
                    || !AirdropPolicy.IsFlatEnough(ground.Z, DropGround.SlopeSamples(_world, ground.X, ground.Y, drop.Target.Z), _config.MaxSlopeDz))
                {
                    _context.Logger.Warning("Event: supply drop landing invalid (buried/steep) at {0}; aborting.", ground);
                    return false;
                }
                drop.Target = ground;
                _world.SetPropPos(drop.Crate, new Vector3(ground.X, ground.Y, ground.Z + 0.05f));
                _world.SetCrateFrozen(drop.Crate, true);
                _world.SetLodDist(drop.Crate, 1000);
                _world.ReleaseCrateModel(drop.Crate);
                drop.Phase = 2;
            }
            catch (Exception ex)
            {
                _context.Logger.Warning("Event: supply drop landing failed: {0}.", ex.Message);
                return false;
            }
            if (drop.Chute != null)
            {
                if (_world.ExistsProp(drop.Chute)) _world.DeleteProp(drop.Chute);
                drop.Chute = null;
            }
            drop.FlareProp = null;
            try { drop.FlareProp = _world.SpawnFlare(drop.Crate, ToWorld(CratePos(drop))); }
            catch (Exception ex) { _context.Logger.Debug("Spawn flare on ground failed: {0}", ex.Message); }
            _world.ThrowFlare(player, drop.Target);
            drop.LastFlareMs = nowMs;
            SpawnDropGuards(drop);
            BlipDropGuards(drop);
            MaybeSpawnDropHostiles(drop, nowMs);
            UpdateDropBlips(drop, player, nowMs);
            try
            {
                if (!string.IsNullOrEmpty(drop.SpotName))
                {
                    _world.RemoveSpot(drop.SpotName);
                    _world.AddSpot(drop.SpotName, drop.Target, _config.SpotRadius,
                        drop.TierTable, _config.SpotLifeMs, drop.DropRolls, true, drop.BonusWeapons, drop.ModdedChance);
                    if (!_world.IsSpotAvailable(drop.SpotName, nowMs))
                    {
                        _context.Logger.Warning("Event: supply drop loot spot did not register; retrying.");
                        _world.AddSpot(drop.SpotName, drop.Target, _config.SpotRadius,
                            drop.TierTable, _config.SpotLifeMs, drop.DropRolls, true, drop.BonusWeapons, drop.ModdedChance);
                    }
                    if (!_world.IsSpotAvailable(drop.SpotName, nowMs))
                    {
                        _context.Logger.Warning("Event: supply drop loot spot missing; aborting.");
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                _context.Logger.Warning("Event: supply drop spot failed: {0}.", ex.Message);
                return false;
            }
            drop.ExpireMs = nowMs + _config.SpotLifeMs;
            drop.Warned60 = false;
            _abortStreak = 0;
            _context.Logger.Info("Event: supply drop ({0}) landed.", drop.TierTable);
            _world.Notify(_config.NotifyLanded);
            _world.Cue("SELECT", GameAudio.FrontendSet);
            return true;
        }

        private Vector3 CratePos(Drop drop) => _world.PropPos(drop.Crate);

        private static WorldPosition ToWorld(Vector3 v) => new WorldPosition(v.X, v.Y, v.Z);

        private void BlipDropGuards(Drop drop)
        {
            foreach (var ped in drop.Peds)
            {
                try
                {
                    if (!_world.ExistsPed(ped)) continue;
                    var blip = _world.AttachGuardBlip(ped);
                    if (blip != null) drop.GuardBlips.Add(blip);
                }
                catch (Exception ex) { _context.Logger.Debug("Drop guard blip failed: {0}", ex.Message); }
            }
        }

        /// <summary>
        /// Swaps the route blip for an entity blip that follows the crate
        /// from release to landing. IsShortRange off so it stays visible
        /// until the event ends or expires. On failure the coord blip is
        /// kept as fallback (never delete before the new one exists).
        /// </summary>
        private void SwapToCrateBlip(Drop drop)
        {
            try
            {
                if (drop.CrateBlipped) return;
                if (drop.Crate == null || !_world.ExistsProp(drop.Crate)) return;
                Blip blip = _world.AttachCrateBlip(drop.Crate);
                if (blip == null) return;
                drop.ExtraBlips.Add(blip);
                if (drop.Blip != null)
                {
                    _world.DeleteBlip(drop.Blip);
                    drop.Blip = null;
                }
                drop.CrateBlipped = true;
                _context.Logger.Info("Event: supply drop crate blipped.");
            }
            catch (Exception ex) { _context.Logger.Debug("Drop blip swap failed: {0}", ex.Message); }
        }

        private void UpdateDropBlips(Drop drop, Ped player, long nowMs)
        {
            try
            {
                if (drop.Crate == null || !_world.ExistsProp(drop.Crate) || !_world.IsAlivePed(player)) return;
                if (GameClock.ElapsedMs(nowMs, drop.LastBlipNameMs) > 15000)
                {
                    drop.LastBlipNameMs = nowMs;
                    string name = "Supply Drop " + SupplyDropPolicy.FormatTimer(drop.ExpireMs - nowMs);
                    foreach (var blip in drop.ExtraBlips)
                    {
                        _world.RenameBlip(blip, name);
                    }
                }
            }
            catch (Exception ex) { _context.Logger.Debug("Drop blip update failed: {0}", ex.Message); }
        }

        /// <summary>
        /// Staged expiry: the signal dies immediately (smoke, blips, crate
        /// and loot spot are removed as "recovered"), but surviving guards
        /// board the Jeep and drive off instead of being deleted in front of
        /// the player. Returns false when there is no escort to stage, so the
        /// caller falls back to instant cleanup.
        /// </summary>
        private bool StartEvacuation(Drop drop, WorldPosition playerPos, long nowMs)
        {
            try
            {
                Ped firstAlive = null;
                foreach (var ped in drop.Peds)
                {
                    if (_world.IsAlivePed(ped)) { firstAlive = ped; break; }
                }
                Vehicle jeep = null;
                foreach (var veh in drop.Vehicles)
                {
                    if (_world.IsAliveVehicle(veh)) { jeep = veh; break; }
                }
                _world.Notify(_config.NotifyExpired);
                if (firstAlive == null || jeep == null)
                {
                    _context.Logger.Info("Event: supply drop expired with no escort to stage.");
                    return false;
                }
                _world.StopSmoke(drop.Crate, drop.SmokeHandle);
                drop.SmokeHandle = -1;
                if (drop.Crate != null)
                {
                    if (_world.ExistsProp(drop.Crate)) _world.DeleteProp(drop.Crate);
                    drop.Crate = null;
                }
                if (drop.Chute != null)
                {
                    if (_world.ExistsProp(drop.Chute)) _world.DeleteProp(drop.Chute);
                    drop.Chute = null;
                }
                if (drop.FlareProp != null)
                {
                    if (_world.ExistsProp(drop.FlareProp)) _world.DeleteProp(drop.FlareProp);
                    drop.FlareProp = null;
                }
                if (drop.Blip != null)
                {
                    _world.DeleteBlip(drop.Blip);
                    drop.Blip = null;
                }
                foreach (var blip in drop.ExtraBlips)
                {
                    _world.DeleteBlip(blip);
                }
                drop.ExtraBlips.Clear();
                try { if (!string.IsNullOrEmpty(drop.SpotName)) _world.RemoveSpot(drop.SpotName); } catch { }
                AirdropPolicy.EvacDestination(drop.Target.X, drop.Target.Y,
                    playerPos.X, playerPos.Y, _config.EvacDriveM,
                    out float dx, out float dy);
                drop.EvacDestX = dx;
                drop.EvacDestY = dy;
                drop.EvacUntilMs = nowMs + _config.EvacTimeoutMs;
                drop.ExpireMs = drop.EvacUntilMs;
                drop.LastRetaskMs = 0;
                drop.Phase = 4;
                BoardEvac(drop, jeep);
                _context.Logger.Info("Event: supply drop expired; escort evacuating to ({0:F0},{1:F0}).", dx, dy);
                return true;
            }
            catch (Exception ex) { _context.Logger.Debug("Drop evac start failed: {0}", ex.Message); return false; }
        }

        private void BoardEvac(Drop drop, Vehicle jeep)
        {
            int seat = 0;
            foreach (var ped in drop.Peds)
            {
                try
                {
                    if (!_world.IsAlivePed(ped)) continue;
                    Vehicle cur = _world.CurrentVehicle(ped);
                    if (cur != null && _world.ExistsVehicle(cur)) continue;
                    var target = seat < EvacSeats.Length ? EvacSeats[seat] : VehicleSeat.Any;
                    seat++;
                    _world.EnterVehicle(ped, jeep, target);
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
        private bool UpdateEvacuation(Drop drop, long nowMs)
        {
            try
            {
                Vehicle jeep = null;
                foreach (var veh in drop.Vehicles)
                {
                    if (_world.IsAliveVehicle(veh)) { jeep = veh; break; }
                }
                if (jeep == null)
                {
                    _context.Logger.Info("Event: evacuation ride lost; cleaning up.");
                    return true;
                }
                var jp = _world.VehiclePos(jeep);
                float jdx = jp.X - drop.Target.X;
                float jdy = jp.Y - drop.Target.Y;
                float jdist = (float)Math.Sqrt(jdx * jdx + jdy * jdy);
                if (AirdropPolicy.ShouldFinishEvac(jdist, nowMs, drop.EvacUntilMs, _config.EvacFinishM))
                {
                    _context.Logger.Info("Event: escort evacuated ({0:F0}m out); cleaning up.", jdist);
                    return true;
                }
                if (GameClock.HasElapsed(nowMs, drop.LastRetaskMs, 20000))
                {
                    drop.LastRetaskMs = nowMs;
                    float destZ = drop.Target.Z;
                    try { destZ = _world.GroundClamp(drop.EvacDestX, drop.EvacDestY, drop.Target.Z).Z; } catch { }
                    var dest = new WorldPosition(drop.EvacDestX, drop.EvacDestY, destZ);
                    bool driving = false;
                    foreach (var ped in drop.Peds)
                    {
                        try
                        {
                            if (!_world.IsAlivePed(ped)) continue;
                            Vehicle cur = _world.CurrentVehicle(ped);
                            if (cur != null && _world.ExistsVehicle(cur) && cur == jeep)
                            {
                                if (!driving)
                                {
                                    driving = true;
                                    _world.DriveTo(ped, jeep, dest, 25f);
                                }
                                continue;
                            }
                            if (cur != null && _world.ExistsVehicle(cur)) continue;
                            _world.EnterVehicle(ped, jeep, VehicleSeat.Any);
                        }
                        catch { }
                    }
                }
                return false;
            }
            catch (Exception ex) { _context.Logger.Debug("Drop evac update failed: {0}", ex.Message); return false; }
        }

        private void PruneGuardBlips(Drop drop)
        {
            try
            {
                for (int i = drop.GuardBlips.Count - 1; i >= 0; i--)
                {
                    bool alive = i < drop.Peds.Count;
                    try
                    {
                        var ped = alive ? drop.Peds[i] : null;
                        alive = _world.IsAlivePed(ped);
                    }
                    catch { alive = false; }
                    if (alive) continue;
                    try
                    {
                        var blip = drop.GuardBlips[i];
                        if (blip != null) _world.DeleteBlip(blip);
                    }
                    catch { }
                    drop.GuardBlips.RemoveAt(i);
                }
            }
            catch { }
        }

        private void ReleaseDrop(Drop drop)
        {
            // Mirrors the shared cleanup for drop-owned entities.
            _world.StopSmoke(drop.Crate, drop.SmokeHandle);
            drop.SmokeHandle = -1;
            if (drop.Blip != null)
            {
                _world.DeleteBlip(drop.Blip);
                drop.Blip = null;
            }
            foreach (var blip in drop.ExtraBlips)
            {
                _world.DeleteBlip(blip);
            }
            drop.ExtraBlips.Clear();
            foreach (var blip in drop.GuardBlips)
            {
                _world.DeleteBlip(blip);
            }
            drop.GuardBlips.Clear();
            if (drop.Crate != null)
            {
                if (_world.ExistsProp(drop.Crate)) _world.DeleteProp(drop.Crate);
                drop.Crate = null;
            }
            if (drop.Chute != null)
            {
                if (_world.ExistsProp(drop.Chute)) _world.DeleteProp(drop.Chute);
                drop.Chute = null;
            }
            if (drop.FlareProp != null)
            {
                if (_world.ExistsProp(drop.FlareProp)) _world.DeleteProp(drop.FlareProp);
                drop.FlareProp = null;
            }
            if (!string.IsNullOrEmpty(drop.SpotName))
            {
                _world.RemoveSpot(drop.SpotName);
            }
            foreach (var ped in drop.Peds)
            {
                _world.ReleasePed(ped);
            }
            if (drop.Pilot != null)
            {
                _world.DeletePed(drop.Pilot);
                drop.Pilot = null;
            }
            foreach (var veh in drop.Vehicles)
            {
                _world.DeleteVehicle(veh);
            }
        }

        private void SpawnDropGuards(Drop drop)
        {
            if (_config.GuardCount <= 0) return;
            var guards = _world.SpawnGuards(drop.Target);
            if (guards == null) return;
            foreach (var guard in guards) drop.Peds.Add(guard);
            var jeep = _world.SpawnJeep(drop.Target);
            if (jeep != null) drop.Vehicles.Add(jeep);
            _context.Logger.Info("Event: {0} military guards at drop.", _config.GuardCount);
        }

        private void MaybeSpawnDropHostiles(Drop drop, long nowMs)
        {
            double chance = _world.HostilesChance();
            if (_rng.NextDouble() >= chance) return;
            int count = SupplyDropPolicy.RollHostiles(_rng.NextDouble(), _config.HostileMin, _config.HostileMax);
            var hostiles = _world.SpawnHostiles(drop.Target, count);
            if (hostiles == null) return;
            foreach (var hostile in hostiles) drop.Peds.Add(hostile);
            if (hostiles.Count > 0)
            {
                _context.Logger.Info("Event: {0} hostiles converging on drop.", hostiles.Count);
                _world.Notify(_config.NotifyHostiles);
            }
        }
    }
}
