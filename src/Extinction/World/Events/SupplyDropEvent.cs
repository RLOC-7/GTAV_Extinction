using System;
using Extinction.Core;
using Extinction.Noise;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World.Events
{
    /// <summary>
    /// Supply drop: a military airdrop announced by region, delivered by a
    /// Titan flyby (or placed directly on the legacy path), guarded by a
    /// military squad with an escape Jeep, and evacuated in stages on
    /// expiry. Phases: Flyby, Falling, Landed, Looted, Evac.
    /// One drop at a time. Logic moved verbatim from the scheduler; game
    /// access flows through <see cref="ISupplyDropWorld"/>.
    /// </summary>
    public sealed class SupplyDropEvent : ITickableWorldEvent
    {
        private const string SpotNamePrefix = "SupplyDrop";
        private const string AbortReasonNoPlane = "no plane at spawn";
        private const string AbortReasonNoCrate = "no crate at spawn";
        private const string AbortReasonLandingFailed = "landing failed";
        private const string AbortReasonNoCrateAfterRetries = "no crate at release after retries";
        private const string ReleaseReasonTimeout = "timeout";
        private const string ReleaseReasonCrossed = "crossed";
        private const string ReleaseReasonRadius = "radius";
        private const string PlaneSoundName = "PLANE";
        private const string PlaneSoundSet = "PLANES";
        private const string LandedSoundName = "SELECT";
        private const string MilitaryCrateModel = "prop_mil_crate_01";
        private const string MedicalCrateModel = "ex_prop_crate_closed_bc";
        private const string DefaultCrateModelFallback1 = "prop_crate_01a";
        private const string DefaultCrateModelFallback2 = "prop_box_wood05a";
        private const string MerryweatherToastPrefix = "~y~Merryweather~s~ ";

        private readonly GameContext _context;
        private readonly SupplyDropConfig _config;
        private readonly Random _rng;
        private readonly ISupplyDropWorld _world;
        private readonly AirdropBlips _blips;
        private readonly AirdropEvac _evac;
        private readonly AirdropGuards _guards;
        private readonly AirdropFlight _flight;
        private AirdropDropState _drop;
        private int _abortStreak;
        private long _lastEngineSoundMs;

        public SupplyDropEvent(GameContext context, SupplyDropConfig config, Random rng, ISupplyDropWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
            ValidateConfig(_config);
            _blips = new AirdropBlips(context, world);
            _evac = new AirdropEvac(context, config, world);
            _guards = new AirdropGuards(context, config, rng, world);
            _flight = new AirdropFlight(context, config, world);
        }

        /// <summary>
        /// Valida valores críticos da configuração no construtor para falhar
        /// cedo com mensagem clara, em vez de falhar silenciosamente durante
        /// o voo ou o pouso.
        /// </summary>
        private static void ValidateConfig(SupplyDropConfig config)
        {
            if (config.RingMin <= 0f)
                throw new ArgumentOutOfRangeException(nameof(config.RingMin), config.RingMin, "RingMin deve ser > 0.");
            if (config.RingMax <= config.RingMin)
                throw new ArgumentOutOfRangeException(nameof(config.RingMax), config.RingMax, "RingMax deve ser > RingMin.");
            if (config.FlybyDistance <= 0f)
                throw new ArgumentOutOfRangeException(nameof(config.FlybyDistance), config.FlybyDistance, "FlybyDistance deve ser > 0.");
            if (config.ReleaseRadius <= 0f)
                throw new ArgumentOutOfRangeException(nameof(config.ReleaseRadius), config.ReleaseRadius, "ReleaseRadius deve ser > 0.");
            if (config.FlybySpeed <= 0f)
                throw new ArgumentOutOfRangeException(nameof(config.FlybySpeed), config.FlybySpeed, "FlybySpeed deve ser > 0.");
            if (config.FlybyAltitude <= 0f)
                throw new ArgumentOutOfRangeException(nameof(config.FlybyAltitude), config.FlybyAltitude, "FlybyAltitude deve ser > 0.");
            if (config.GuardCount < 0)
                throw new ArgumentOutOfRangeException(nameof(config.GuardCount), config.GuardCount, "GuardCount deve ser >= 0.");
            if (config.HostileMin < 0)
                throw new ArgumentOutOfRangeException(nameof(config.HostileMin), config.HostileMin, "HostileMin deve ser >= 0.");
            if (config.HostileMax < config.HostileMin)
                throw new ArgumentOutOfRangeException(nameof(config.HostileMax), config.HostileMax, "HostileMax deve ser >= HostileMin.");
            if (config.DropWeaponMin < 0)
                throw new ArgumentOutOfRangeException(nameof(config.DropWeaponMin), config.DropWeaponMin, "DropWeaponMin deve ser >= 0.");
            if (config.DropWeaponMax < config.DropWeaponMin)
                throw new ArgumentOutOfRangeException(nameof(config.DropWeaponMax), config.DropWeaponMax, "DropWeaponMax deve ser >= DropWeaponMin.");
            if (config.MedicalWeight < 0.0 || config.MedicalWeight > 1.0)
                throw new ArgumentOutOfRangeException(nameof(config.MedicalWeight), config.MedicalWeight, "MedicalWeight deve estar entre 0 e 1.");
            if (config.BaseWeight < 0.0 || config.BaseWeight > 1.0)
                throw new ArgumentOutOfRangeException(nameof(config.BaseWeight), config.BaseWeight, "BaseWeight deve estar entre 0 e 1.");
            if (config.MedicalWeight + config.BaseWeight > 1.0)
                throw new ArgumentOutOfRangeException(nameof(config.BaseWeight), config.BaseWeight, "MedicalWeight + BaseWeight não pode exceder 1.");
            if (config.ReleaseRetryMax < 1)
                throw new ArgumentOutOfRangeException(nameof(config.ReleaseRetryMax), config.ReleaseRetryMax, "ReleaseRetryMax deve ser >= 1.");
            if (config.ReleaseRetryEveryMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(config.ReleaseRetryEveryMs), config.ReleaseRetryEveryMs, "ReleaseRetryEveryMs deve ser > 0.");
            if (config.ReleaseRetryWindowMs <= 0)
                throw new ArgumentOutOfRangeException(nameof(config.ReleaseRetryWindowMs), config.ReleaseRetryWindowMs, "ReleaseRetryWindowMs deve ser > 0.");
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

            WorldPosition ground;
            string fixedName;
            float? fixedHeading;
            if (!SelectDropTarget(playerPos, out ground, out fixedName, out fixedHeading)) return false;

            var tier = SupplyDropPolicy.TierForRoll(_rng.NextDouble(), _config.MedicalWeight, _config.BaseWeight);
            string tierTable = SupplyDropPolicy.TierTable(tier);
            string name = _world.NextSpotName(SpotNamePrefix, nowMs);
            AnnounceDrop(ground, fixedName, tier, tierTable);

            if (_config.FlybyEnabled)
            {
                return FireFlyby(ground, tier, tierTable, name, fixedHeading, nowMs);
            }
            return SpawnDirectDrop(ground, tier, tierTable, name, nowMs);
        }

        /// <summary>
        /// Seleciona o ponto de pouso do suprimento: tenta pontos fixos
        /// [Airdrop.*] dentro da faixa do jogador primeiro, depois fallback
        /// para ponto aleatório global ou anel ao redor do jogador.
        /// Retorna false quando não há local válido (não queima cooldown).
        /// </summary>
        private bool SelectDropTarget(WorldPosition playerPos, out WorldPosition ground, out string fixedName, out float? fixedHeading)
        {
            ground = default;
            fixedName = null;
            fixedHeading = null;
            // Fase 2+band: fixed [Airdrop.*] inside the requester band first
            // (open-landing validated), legacy global/ring fallback when the
            // band is empty or the landing is invalid.
            WorldPosition? pos = null;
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
            ground = _world.OpenLanding(pos.Value.X, pos.Value.Y, pos.Value.Z);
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
            return true;
        }

        /// <summary>
        /// Anuncia o drop na região (1/2 do anúncio: avisa a região primeiro,
        /// o ponto exato só é revelado após o release).
        /// </summary>
        private void AnnounceDrop(WorldPosition ground, string fixedName, SupplyDropTier tier, string tierTable)
        {
            string region = fixedName ?? _world.RegionName(ground);
            _context.Logger.Info("Event: military airdrop announced for {0} (tier {1}).", region, tierTable);
            _world.Notify(EventText.SafeFormat(_config.NotifyAnnounced, "Aviao militar rumo a {0}! Prepare-se!", region));
            _world.PreloadModels(tierTable);
        }

        /// <summary>
        /// Caminho legado (DropFlybyEnabled=false): coloca a caixa diretamente
        /// no chão, sem flyby. Corrige caixa invisível e física de queda.
        /// </summary>
        private bool SpawnDirectDrop(WorldPosition ground, SupplyDropTier tier, string tierTable, string name, long nowMs)
        {
            // SP uses prop_mil_crate_01 for weapons, ex_prop_crate_closed_bc for loot - keep our tier mapping but force valid fallback
            string crateModel = tier == SupplyDropTier.Military ? MilitaryCrateModel : MedicalCrateModel;
            Prop crate = _world.SpawnCrateAt(ground, new[] { crateModel, MilitaryCrateModel, MedicalCrateModel, DefaultCrateModelFallback2 });
            if (crate == null || !_world.ExistsProp(crate))
            {
                _context.Logger.Warning("Event: supply drop crate failed at {0}; aborting with retry.", ground);
                var tmp = new AirdropDropState { SpotName = name, Target = ground };
                return AbortDropForRetry(tmp, AbortReasonNoCrate);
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
            var drop = new AirdropDropState
            {
                ExpireMs = nowMs + _config.SpotLifeMs,
                Blip = blip,
                SpotName = name,
                Target = ground,
                Phase = AirdropPhase.Landed, // already landed like SP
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
            _guards.Spawn(drop);
            _blips.AttachGuards(drop);
            _guards.MaybeSpawnHostiles(drop);
            _drop = drop;
            _world.EmitNoise(NoiseType.Vehicle, ground, 200f);
            _abortStreak = 0;
            _context.Logger.Info("Event: supply drop ({0}) placed at {1} (SP parity).", tierTable, ground);
            _world.Notify(EventText.SafeFormat(_config.NotifyPlaced, "Suprimentos {0} pousaram! Ver fumaça amarela!", SupplyDropPolicy.TierLabel(tier)));
            _world.ShowToast(MerryweatherToastPrefix + tierTable + " drop nearby.");
            return true;
        }

        /// <summary>
        /// Fase 2 flyby path: Titan spawns far away on a straight route over
        /// the target (phase Flyby). Guards, loot spot and exact crate blip only
        /// appear after release/landing. Falls back to direct placement when
        /// the plane never streams (ReleaseCrate handles the no-plane case).
        /// </summary>
        private bool FireFlyby(WorldPosition ground, SupplyDropTier tier, string tierTable, string name, float? aircraftHeading, long nowMs)
        {
            int bonusWeapons = tier == SupplyDropTier.Military
                ? _config.DropWeaponMin + _rng.Next(_config.DropWeaponMax - _config.DropWeaponMin + 1)
                : 0;
            var drop = new AirdropDropState
            {
                ExpireMs = nowMs + _config.FlybyTimeoutMs + _config.SpotLifeMs,
                SpotName = name,
                Target = ground,
                Phase = AirdropPhase.Flyby,
                TierTable = tierTable,
                DropRolls = _config.DropRolls,
                BonusWeapons = bonusWeapons,
                ModdedChance = _config.ModdedChance,
                FlyStartMs = nowMs
            };
            if (!SpawnFlyby(drop, ground, aircraftHeading))
            {
                _context.Logger.Warning("Event: supply drop flyby failed at {0}; aborting with retry.", ground);
                return AbortDropForRetry(drop, AbortReasonNoPlane);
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
        private bool SpawnFlyby(AirdropDropState drop, WorldPosition target, float? aircraftHeading)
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
                // GTA heading: 0 = Norte, 90 = Leste, sentido horario.
                // Math.Atan2(dy, dx): 0 = Leste, PI/2 = Norte.
                float heading = (float)((90.0 - Math.Atan2(dy, dx) * 180.0 / Math.PI + 360.0) % 360.0);
                _world.SetPlaneHeading(plane, heading);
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
                // Audio de aproximação posicional: o player ouve o motor do
                // avião vindo da direção correta, não como som de UI.
                try
                {
                    CuePlaneApproachAudio(plane);
                }
                catch { }
                return true;
            }
            catch (Exception ex) { _context.Logger.Debug("Drop flyby failed: {0}", ex.Message); return false; }
        }

        /// <summary>
        /// Toca o som de aproximação do avião militar vinculado à entidade do
        /// Titan. O som vem da direção do avião, não como som de UI.
        /// </summary>
        private void CuePlaneApproachAudio(Vehicle plane)
        {
            if (!_context.Configuration.GetBool("Events", "EventAudioEnabled", true)) return;
            try
            {
                // Som de motor de avião vinculado à entidade (posicional).
                // PLAY_SOUND_FROM_ENTITY faz o som vir da direção do avião.
                Function.Call(Hash.PLAY_SOUND_FROM_ENTITY, -1, PlaneSoundName, plane, PlaneSoundSet, true, 0);
            }
            catch { }
        }

        /// <summary>
        /// Aborts a drop that can never complete (no crate model) without
        /// burning the 30-minute cooldown: the next roll may refire soon,
        /// unless aborts repeat (broken streaming), in which case back off.
        /// </summary>
        private bool AbortDropForRetry(AirdropDropState drop, string reason)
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

        private bool ReleaseCrate(AirdropDropState drop, long nowMs, bool quietRetry = false)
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
                    float pdist = AirdropPolicy.Distance2D(pp.X, pp.Y, drop.Target.X, drop.Target.Y);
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
                    // Desvio aleatório de +-15m no release para o crate não
                    // cair sempre no mesmo ponto exato (menos previsível).
                    float offsetX = (float)(_rng.NextDouble() * 30f - 15f);
                    float offsetY = (float)(_rng.NextDouble() * 30f - 15f);
                    origin = new Vector3(pp.X + offsetX, pp.Y + offsetY, pp.Z - 2f);
                    try { velocity = _world.PlaneVel(plane); } catch { velocity = drop.FlyVelocity; }
                    // Crate cai verticalmente no ponto de release; nao herda
                    // velocidade horizontal do aviao (evita o efeito de voar
                    // para frente enquanto cai).
                    velocity = new Vector3(0f, 0f, velocity.Z);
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
                    crate = _world.SpawnCrateAt(cratePos, new[] { DefaultCrateModelFallback1, DefaultCrateModelFallback2 });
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
                drop.Phase = AirdropPhase.Falling;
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
                if (drop.Phase == AirdropPhase.Landed && _evac.Start(drop, playerPos, nowMs)) return;
                if (drop.Phase == AirdropPhase.Evac) return;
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
        private bool UpdateDrop(AirdropDropState drop, Ped player, WorldPosition playerPos, long nowMs)
        {
            // Evacuating escort owns its own update; finishes with cleanup.
            if (drop.Phase == AirdropPhase.Evac)
            {
                if (_evac.Update(drop, nowMs))
                {
                    ReleaseDrop(drop);
                    return true;
                }
                return false;
            }
            if (drop.Phase == AirdropPhase.Flyby)
            {
                return UpdateFlyby(drop, player, nowMs);
            }
            _flight.Exit(drop, nowMs);
            if (drop.Phase == AirdropPhase.Falling)
            {
                if (drop.Crate == null || !_world.ExistsProp(drop.Crate))
                {
                    _context.Logger.Warning("Event: supply drop lost its crate; releasing cap.");
                    ReleaseDrop(drop);
                    return true;
                }
                if (!_flight.Fall(drop, player, nowMs)) return false;
                if (!LandPackage(drop, player, nowMs))
                {
                    return AbortDropForRetry(drop, AbortReasonLandingFailed);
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
            if (drop.Phase == AirdropPhase.Landed)
            {
                UpdateLanded(drop, player, playerPos, nowMs);
            }
            if (!_world.HasLoot())
            {
                ReleaseDrop(drop);
                return true;
            }
            if (drop.Phase >= AirdropPhase.Landed
                && !string.IsNullOrEmpty(drop.SpotName)
                && !_world.IsSpotAvailable(drop.SpotName, nowMs))
            {
                if (drop.Phase == AirdropPhase.Landed)
                {
                    drop.Phase = AirdropPhase.Looted;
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

        private void UpdateLanded(AirdropDropState drop, Ped player, WorldPosition playerPos, long nowMs)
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
                    if (AirdropPolicy.Within2D(pp.X, pp.Y, cp.X, cp.Y, AirdropPolicy.SettleApproachRadiusM))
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
                    float cdist = AirdropPolicy.Distance3D(pp.X, pp.Y, pp.Z, cp.X, cp.Y, cp.Z);
                    if (AirdropPolicy.BlipVisible(cdist, _config.CrateBlipRadius))
                    {
                        _context.Logger.Info("Event: player within {0:F0}m, attaching crate blip.", cdist);
                        _blips.SwapToCrate(drop);
                    }
                }
                catch (Exception ex) { _context.Logger.Debug("Drop blip gate failed: {0}", ex.Message); }
            }
            _blips.RefreshName(drop, player, nowMs);
            _blips.PruneGuards(drop);
            if (!drop.WarnedZone)
            {
                try
                {
                    float zoneR = _config.ZoneRadius > 0f ? _config.ZoneRadius : _config.HostileRadius;
                    var pp = _world.PlayerPos(player);
                    if (AirdropPolicy.Within2D(pp.X, pp.Y, drop.Target.X, drop.Target.Y, zoneR))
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
        private bool TryReleaseWithRetry(AirdropDropState drop, long nowMs, string reason)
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
            return AbortDropForRetry(drop, AbortReasonNoCrateAfterRetries);
        }

        private bool UpdateFlyby(AirdropDropState drop, Ped player, long nowMs)
        {
            Vehicle plane = drop.Vehicles.Count > 0 ? drop.Vehicles[0] : null;
            if (!_world.ExistsVehicle(plane))
            {
                if (!SupplyDropPolicy.FlybyTimedOut(nowMs, drop.FlyStartMs, _config.StreamGraceMs))
                {
                    return false;
                }
                // Aviao nao streamou (player longe): solta a caixa diretamente
                // no chão do ponto alvo, sem depender do aviao. Garante que o
                // drop nao fique travado no ar.
                if (drop.ReleaseTriggerMs <= 0) drop.ReleaseTriggerMs = nowMs;
                _context.Logger.Debug("Event: supply drop plane never streamed; releasing crate at target.");
                if (ReleaseCrate(drop, nowMs, quietRetry: false)) return false;
                // Se nao conseguiu spawnar a caixa mesmo assim, aborta com retry.
                return AbortDropForRetry(drop, AbortReasonNoPlane);
            }
            _flight.Advance(drop, nowMs);
            PlayFlybyEngineSound(plane, nowMs);
            float dist2D = 0f;
            float currAlong = 0f;
            bool alongValid = false;
            ReadFlybyPlanePosition(plane, drop, ref dist2D, ref currAlong, ref alongValid);
            PrepareFlybyRelease(drop, dist2D);
            bool crossed = alongValid && drop.PrevAlongValid
                && AirdropPolicy.HasPassedTarget(drop.PrevAlong, currAlong);
            if (alongValid) { drop.PrevAlong = currAlong; drop.PrevAlongValid = true; }
            bool timedOut = SupplyDropPolicy.FlybyTimedOut(nowMs, drop.FlyStartMs, _config.FlybyTimeoutMs);
            if (CheckFlybyReleaseTrigger(dist2D, crossed, timedOut))
            {
                if (drop.ReleaseTriggerMs <= 0) drop.ReleaseTriggerMs = nowMs;
                string reason = timedOut ? ReleaseReasonTimeout
                    : crossed ? ReleaseReasonCrossed : ReleaseReasonRadius;
                LogFlybyRelease(plane, drop, reason, dist2D);
                return TryReleaseWithRetry(drop, nowMs, reason);
            }
            return false;
        }

        /// <summary>
        /// Toca o som do motor do avião vinculado à entidade, periodicamente,
        /// enquanto voa. O player ouve o avião se aproximando e passando.
        /// </summary>
        private void PlayFlybyEngineSound(Vehicle plane, long nowMs)
        {
            if (GameClock.ElapsedMs(nowMs, _lastEngineSoundMs) <= 2000) return;
            _lastEngineSoundMs = nowMs;
            try
            {
                Function.Call(Hash.PLAY_SOUND_FROM_ENTITY, -1, PlaneSoundName, plane, PlaneSoundSet, true, 0);
            }
            catch { }
        }

        /// <summary>
        /// Lê a distância 2D e a projeção ao longo da pista do avião em relação
        /// ao alvo, usada para decidir quando soltar a caixa.
        /// </summary>
        private void ReadFlybyPlanePosition(Vehicle plane, AirdropDropState drop, ref float dist2D, ref float currAlong, ref bool alongValid)
        {
            try
            {
                var pp = _world.PlanePos(plane);
                dist2D = AirdropPolicy.Distance2D(pp.X, pp.Y, drop.Target.X, drop.Target.Y);
                currAlong = AirdropPolicy.AlongTrack(drop.Target.X, drop.Target.Y, pp.X, pp.Y, drop.FlyDirX, drop.FlyDirY);
                alongValid = true;
            }
            catch { }
        }

        /// <summary>
        /// Marca o drop como preparado quando o avião chega na distância de
        /// preparação, reaquecendo os modelos da caixa.
        /// </summary>
        private void PrepareFlybyRelease(AirdropDropState drop, float dist2D)
        {
            if (!drop.Prepared && AirdropPolicy.ShouldPrepare(dist2D, _config.AircraftTriggerDistance))
            {
                drop.Prepared = true;
                _context.Logger.Info("Event: Titan {0:F0}m out, preparing drop.", dist2D);
                // Re-warm crate models while the area streams in; the
                // announce-time preload may have expired from the cache.
                _world.PreloadModels(drop.TierTable);
            }
        }

        /// <summary>
        /// Decide se o avião deve soltar a caixa: raio de release alcançado,
        /// cruzou o ponto alvo, ou timeout do flyby.
        /// </summary>
        private bool CheckFlybyReleaseTrigger(float dist2D, bool crossed, bool timedOut)
        {
            return AirdropPolicy.ShouldRelease(dist2D, _config.ReleaseRadius)
                || crossed
                || timedOut;
        }

        /// <summary>
        /// Loga o motivo do release do crate para rastreamento de debug.
        /// </summary>
        private void LogFlybyRelease(Vehicle plane, AirdropDropState drop, string reason, float dist2D)
        {
            try
            {
                var pp = _world.PlanePos(plane);
                _context.Logger.Info("Event: release trigger ({0}) dist={1:F0}m plane=({2:F0},{3:F0},{4:F0}) target=({5:F0},{6:F0},{7:F0}).",
                    reason, dist2D, pp.X, pp.Y, pp.Z, drop.Target.X, drop.Target.Y, drop.Target.Z);
            }
            catch { }
        }

        /// <summary>
        /// Settles the fallen crate: validates open ground near the fall
        /// point (never teleports it across the map), freezes it, lights
        /// the flare, posts guards, registers the loot spot and refreshes
        /// the blip. Returns false when anything load-bearing failed so the
        /// caller aborts instead of leaving a marker without a crate.
        /// </summary>
        private bool LandPackage(AirdropDropState drop, Ped player, long nowMs)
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
                drop.Phase = AirdropPhase.Landed;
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
            _guards.Spawn(drop);
            _blips.AttachGuards(drop);
            _guards.MaybeSpawnHostiles(drop);
            _blips.RefreshName(drop, player, nowMs);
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
            _world.Cue(LandedSoundName, GameAudio.FrontendSet);
            return true;
        }

        private Vector3 CratePos(AirdropDropState drop) => _world.PropPos(drop.Crate);

        private static WorldPosition ToWorld(Vector3 v) => new WorldPosition(v.X, v.Y, v.Z);

        private void ReleaseDrop(AirdropDropState drop)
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
    }
}
