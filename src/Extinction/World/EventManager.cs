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
    public sealed class EventManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly Random _rng = new Random();
        private readonly Dictionary<WorldEventType, long> _lastMs = new Dictionary<WorldEventType, long>();
        private readonly List<ActiveEvent> _active = new List<ActiveEvent>();
        private long _spotSeq;

        private WorldPosition? _raiderBase;
        private readonly List<Ped> _raiderGarrison = new List<Ped>();
        private readonly List<Prop> _raiderCrates = new List<Prop>();
        private readonly List<Blip> _raiderBlips = new List<Blip>();
        private long _raiderCheckMs;
        private long _raiderRestockMs = 1800000;

        private ZombieManager _zombieManager;
        private NoiseManager _noiseManager;
        private LootManager _lootManager;
        private Zones.ZoneManager _zoneManager;
        private Shelter.ShelterManager _shelterManager;

        private bool _enabled = true;
        private SupplyDropConfig _dropConfig = new SupplyDropConfig();
        private HelicopterConfig _heliConfig = new HelicopterConfig();

        public EventManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            Logger.Info("Event system initialized (enabled={0}).", cfg.GetBool("Events", "Enabled", true));
            _enabled = cfg.GetBool("Events", "Enabled", true);
            _dropConfig = new SupplyDropConfig
            {
                RingMin = Math.Max(10f, (float)cfg.GetDouble("Events", "DropRingMin", 80.0)),
                RingMax = Math.Max(20f, (float)cfg.GetDouble("Events", "DropRingMax", 150.0)),
                SkyHeight = Math.Max(20f, (float)cfg.GetDouble("Events", "DropSkyHeight", 60.0)),
                FallMs = Math.Max(1000, cfg.GetInt("Events", "DropFallMs", 8000)),
                SpotRadius = Math.Max(1f, (float)cfg.GetDouble("Events", "DropSpotRadius", 4.0)),
                SpotLifeMs = Math.Max(60000, cfg.GetInt("Events", "DropSpotLifeMs", cfg.GetInt("Events", "SupplyDropSpotMs", 600000))),
                FlareIntervalMs = Math.Max(5000, cfg.GetInt("Events", "DropFlareMs", 25000)),
                WarnBeforeMs = Math.Max(10000, cfg.GetInt("Events", "DropWarnMs", 60000)),
                GuardCount = Math.Max(0, cfg.GetInt("Events", "DropGuards", 6)),
                HostileMin = Math.Max(0, cfg.GetInt("Events", "DropHostileMin", 2)),
                HostileMax = Math.Max(0, cfg.GetInt("Events", "DropHostileMax", 3)),
                MedicalWeight = Math.Max(0, cfg.GetDouble("Events", "DropMedicalW", 0.15)),
                BaseWeight = Math.Max(0, cfg.GetDouble("Events", "DropBaseW", 0.25)),
                DropRolls = Math.Max(1, cfg.GetInt("Events", "DropRolls", 4)),
                DropWeaponMin = Math.Max(0, cfg.GetInt("Events", "DropWeaponMin", 3)),
                DropWeaponMax = Math.Max(0, cfg.GetInt("Events", "DropWeaponMax", 5)),
                PlaneModel = cfg.GetString("Events", "DropPlaneModel", "TITAN"),
                FlybyDistance = Math.Max(300f, (float)cfg.GetDouble("Events", "DropFlybyDistance", 2500.0)),
                FlybySpeed = Math.Max(20f, (float)cfg.GetDouble("Events", "DropFlybySpeed", 60.0)),
                FlybyAltitude = Math.Max(60f, (float)cfg.GetDouble("Events", "DropFlybyAltitude", 150.0)),
                ReleaseRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "DropReleaseRadius", 40.0)),
                ReleaseDamp = Math.Min(1.0, Math.Max(0.0, cfg.GetDouble("Events", "DropReleaseDamp", 0.15))),
                FlybyTimeoutMs = Math.Max(30000, cfg.GetInt("Events", "DropFlybyTimeoutMs", 150000)),
                StreamGraceMs = Math.Max(1000, cfg.GetInt("Events", "DropStreamGraceMs", 5000)),
                Gravity = Math.Max(1f, (float)cfg.GetDouble("Events", "DropGravity", 9.8)),
                TerminalVelocity = Math.Max(2f, (float)cfg.GetDouble("Events", "DropTerminalVelocity", 8.0)),
                ChuteDelayMs = Math.Max(0, cfg.GetInt("Events", "DropChuteDelayMs", 1500)),
                WindX = (float)cfg.GetDouble("Events", "DropWindX", 0.0),
                WindY = (float)cfg.GetDouble("Events", "DropWindY", 0.0),
                Smoke = cfg.GetBool("Events", "DropSmoke", true),
                SmokeAsset = cfg.GetString("Events", "DropSmokeAsset", "core"),
                SmokeEffect = cfg.GetString("Events", "DropSmokeEffect", "exp_grd_flare"),
                HostileRadius = Math.Max(30f, (float)cfg.GetDouble("Events", "DropHostileRadius", 145.0)),
                CrateBlipRadius = Math.Max(10f, (float)cfg.GetDouble("Events", "DropCrateBlipRadius", 50.0)),
                SniperFirst = cfg.GetBool("Events", "DropSniperFirst", true),
                EscapeVehicle = cfg.GetBool("Events", "DropEscapeVehicle", true)
            };
            if (_dropConfig.RingMax < _dropConfig.RingMin) _dropConfig.RingMax = _dropConfig.RingMin + 10f;
            if (_dropConfig.HostileMax < _dropConfig.HostileMin) _dropConfig.HostileMax = _dropConfig.HostileMin;
            if (_dropConfig.DropWeaponMax < _dropConfig.DropWeaponMin) _dropConfig.DropWeaponMax = _dropConfig.DropWeaponMin;
            _heliConfig = new HelicopterConfig
            {
                RingMin = Math.Max(50f, (float)cfg.GetDouble("Events", "HeliRingMin", 200.0)),
                RingMax = Math.Max(100f, (float)cfg.GetDouble("Events", "HeliRingMax", 300.0)),
                Altitude = Math.Max(40f, (float)cfg.GetDouble("Events", "HeliAltitude", 120.0)),
                Speed = Math.Max(5f, (float)cfg.GetDouble("Events", "HeliSpeed", 25.0)),
                LifeMs = Math.Max(30000, cfg.GetInt("Events", "HeliLifeMs", 90000)),
                NoiseIntervalMs = Math.Max(1000, cfg.GetInt("Events", "HeliNoiseMs", 5000)),
                NoiseRadius = Math.Max(20f, (float)cfg.GetDouble("Events", "HeliNoiseRadius", 120.0)),
                DespawnDistance = Math.Max(500f, (float)cfg.GetDouble("Events", "HeliDespawnDistance", 2000.0)),
                WreckLifeMs = Math.Max(60000, cfg.GetInt("Events", "HeliWreckLifeMs", 600000)),
                WreckSpotRadius = Math.Max(1f, (float)cfg.GetDouble("Events", "HeliSpotRadius", 4.0)),
                WreckLootTable = cfg.GetString("Events", "HeliLootTable", "Military")
            };
            if (string.IsNullOrWhiteSpace(_heliConfig.WreckLootTable)) _heliConfig.WreckLootTable = "Military";
            if (_heliConfig.RingMax < _heliConfig.RingMin) _heliConfig.RingMax = _heliConfig.RingMin + 50f;
            _raiderRestockMs = Math.Max(60000, cfg.GetInt("Events", "RaidersRestockMs", 1800000));
            SpawnRaiderBase();
        }

        private bool HasActiveDrop()
        {
            foreach (var a in _active)
            {
                if (a.Type == WorldEventType.SupplyDrop) return true;
            }
            return false;
        }

        public void Tick()
        {
            Cleanup();
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            long nowMs = Environment.TickCount;
            var playerPos = ToWorld(player.Position);
            bool safe = IsSafePosition(playerPos);

            TryFire(WorldEventType.SupplyDrop, nowMs, player, playerPos, allowInSafe: true, safe: safe);
            TryFire(WorldEventType.Outbreak, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Convoy, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Helicopter, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Looters, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Rescue, nowMs, player, playerPos, allowInSafe: false, safe: safe);
            TryFire(WorldEventType.Raiders, nowMs, player, playerPos, allowInSafe: true, safe: safe);

            UpdateActives(player, playerPos, nowMs);
            TickRaiderBase(player, nowMs);
        }

        public bool ForceEvent(string name)
        {
            return ForceEvent(name, false);
        }

        public bool ForceEvent(string name, bool bypassSafe)
        {
            if (!Enum.TryParse<WorldEventType>(name, true, out var type)) return false;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            var playerPos = ToWorld(player.Position);
            if (!bypassSafe && type != WorldEventType.SupplyDrop && IsSafePosition(playerPos)) return false;
            long nowMs = Environment.TickCount;
            if (!Fire(type, player, playerPos, nowMs)) return false;
            _lastMs[type] = nowMs;
            return true;
        }

        public List<EventStatus> GetStatus()
        {
            var list = new List<EventStatus>();
            long nowMs = Environment.TickCount;
            var cfg = _context.Configuration;
            foreach (WorldEventType type in Enum.GetValues(typeof(WorldEventType)))
            {
                string prefix = type.ToString();
                int active = 0;
                foreach (var a in _active)
                {
                    if (a.Type == type) active++;
                }
                _lastMs.TryGetValue(type, out var last);
                long cooldown = cfg.GetInt("Events", prefix + "CooldownMs", 1200000);
                long left = last > 0 ? Math.Max(0, last + cooldown - nowMs) : 0;
                list.Add(new EventStatus
                {
                    Type = type,
                    Enabled = cfg.GetBool("Events", prefix + "Enabled", true),
                    ActiveCount = active,
                    CooldownLeftMs = left
                });
            }
            return list;
        }

        private void TryFire(WorldEventType type, long nowMs, Ped player, WorldPosition playerPos, bool allowInSafe, bool safe)
        {
            if (!allowInSafe && safe) return;
            var cfg = _context.Configuration;
            string prefix = type.ToString();
            if (!cfg.GetBool("Events", prefix + "Enabled", true)) return;
            double chance = cfg.GetDouble("Events", prefix + "Chance", 0.004);
            long cooldown = cfg.GetInt("Events", prefix + "CooldownMs", 1200000);
            _lastMs.TryGetValue(type, out var last);
            if (!EventPolicy.ShouldTrigger(nowMs, last, cooldown, _rng.NextDouble(), chance)) return;
            if (Fire(type, player, playerPos, nowMs)) _lastMs[type] = nowMs;
        }

        private bool Fire(WorldEventType type, Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                switch (type)
                {
                    case WorldEventType.SupplyDrop: return FireSupplyDrop(playerPos, nowMs);
                    case WorldEventType.Outbreak: FireOutbreak(playerPos, nowMs); break;
                    case WorldEventType.Convoy: FireConvoy(player, playerPos, nowMs); break;
                    case WorldEventType.Helicopter: FireHelicopter(player, playerPos, nowMs); break;
                    case WorldEventType.Looters: FireLooters(player, playerPos, nowMs); break;
                    case WorldEventType.Rescue: FireRescue(playerPos, nowMs); break;
                    case WorldEventType.Raiders: FireRaiders(player, playerPos, nowMs); break;
                }
                return true;
            }
            catch (Exception ex) { Logger.Debug("Event {0} failed: {1}", type, ex.Message); return false; }
        }

        private bool FireSupplyDrop(WorldPosition playerPos, long nowMs)
        {
            if (HasActiveDrop())
            {
                Logger.Debug("Supply drop skipped: another drop is active.");
                return false;
            }
            var loot = Loot();
            if (loot == null) return false;
            var pos = RingPoint(playerPos, _dropConfig.RingMin, _dropConfig.RingMax);
            if (pos == null)
            {
                Notify.Show("Drop falhou: sem local!");
                return false;
            }
            var tier = SupplyDropPolicy.TierForRoll(_rng.NextDouble(), _dropConfig.MedicalWeight, _dropConfig.BaseWeight);
            string tierTable = SupplyDropPolicy.TierTable(tier);
            string name = "SupplyDrop-" + (nowMs % 100000) + "-" + (_spotSeq++ % 1000);
            Blip blip = AttachDropBlip(pos.Value, tier);
            int bonusWeapons = tier == SupplyDropTier.Military
                ? _dropConfig.DropWeaponMin + _rng.Next(_dropConfig.DropWeaponMax - _dropConfig.DropWeaponMin + 1)
                : 0;
            // NOTE: the loot spot is registered ONLY on landing (see
            // LandPackage). Registering it here would leave an invisible,
            // lootable spot at the mark while the crate is still flying.
            var active = new ActiveEvent
            {
                Type = WorldEventType.SupplyDrop,
                ExpireMs = nowMs + _dropConfig.SpotLifeMs + _dropConfig.FlybyTimeoutMs,
                Blip = blip,
                SpotName = name,
                Target = pos.Value,
                Phase = 0,
                FallStartMs = nowMs,
                FlyStartMs = nowMs,
                TierTable = tierTable,
                DropRolls = _dropConfig.DropRolls,
                BonusWeapons = bonusWeapons
            };
            if (!SpawnFlyby(active, pos.Value))
            {
                loot.RemoveSpot(name);
                if (blip != null) { try { blip.Delete(); } catch { } }
                Notify.Show("Drop falhou: sem aeronave!");
                return false;
            }
            _active.Add(active);
            Noise()?.Emit(NoiseType.Vehicle, pos.Value, 200f);
            Logger.Info("Event: supply drop ({0}) inbound at {1}.", tierTable, pos.Value);
            Notify.Show($"Aeronave se aproximando! Suprimentos {SupplyDropPolicy.TierLabel(tier)} a caminho!");
            return true;
        }

        private bool SpawnFlyby(ActiveEvent active, WorldPosition target)
        {
            try
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dx = (float)Math.Cos(angle);
                float dy = (float)Math.Sin(angle);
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
                return true;
            }
            catch (Exception ex) { Logger.Debug("Drop flyby failed: {0}", ex.Message); return false; }
        }

        private bool ReleaseCrate(ActiveEvent active, long nowMs)
        {
            try
            {
                Vehicle plane = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
                Vector3 origin;
                Vector3 velocity;
                if (plane != null && plane.Exists())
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
                    Notify.Show("Drop falhou: sem caixa!");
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
                SwapToCrateBlip(active);
                Logger.Info("Event: supply drop ({0}) released.", active.TierTable);
                Notify.Show("Caixa lancada! Observe a fumaca!");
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
                blip.Color = BlipColor.Yellow;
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
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Military, true, hostile: true, weaponOverride: sniper);
                    if (ped != null) active.Peds.Add(ped);
                }
                catch (Exception ex) { Logger.Debug("Drop guard failed: {0}", ex.Message); }
            }
            if (_dropConfig.EscapeVehicle)
            {
                try
                {
                    var vp = RingPoint(active.Target, 20f, 30f) ?? active.Target;
                    var veh = SpawnVehicle("MESA3", vp, _rng.Next(360));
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
                    var p = RingPoint(active.Target, 30f, 60f) ?? active.Target;
                    var ped = survivors.SpawnAt(p, Survivors.SurvivorType.Bandit, false);
                    if (ped != null) active.Peds.Add(ped);
                }
                catch (Exception ex) { Logger.Debug("Drop hostile failed: {0}", ex.Message); }
            }
            if (count > 0)
            {
                Logger.Info("Event: {0} hostiles converging on drop.", count);
                Notify.Show("Hostis vindo roubar o drop!");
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
                LandPackage(active, player, nowMs);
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
                Notify.Show("Sinal do drop se apagando!");
            }
            if (active.Phase == 2)
            {
                UpdateDropBlips(active, player, nowMs);
                PruneGuardBlips(active);
                if (!active.WarnedZone)
                {
                    try
                    {
                        float dx = player.Position.X - active.Target.X;
                        float dy = player.Position.Y - active.Target.Y;
                        if (dx * dx + dy * dy <= _dropConfig.HostileRadius * _dropConfig.HostileRadius)
                        {
                            active.WarnedZone = true;
                            Notify.Show("Zona hostil! Os guardas atiram!");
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
                    Notify.Show("Caixa esvaziada!");
                    Logger.Info("Event: supply drop ({0}) looted.", active.TierTable);
                }
            }
            return false;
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
                Logger.Debug("Event: supply drop flyby never streamed; releasing at target.");
                if (!ReleaseCrate(active, nowMs))
                {
                    CleanupActive(active);
                    return true;
                }
                return false;
            }
            try { plane.Velocity = active.FlyVelocity; } catch { }
            try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, plane, true, true, false); } catch { }
            try { Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, plane, _dropConfig.FlybySpeed); } catch { }
            float dist2D = 0f;
            try
            {
                var pp = plane.Position;
                float dx = pp.X - active.Target.X;
                float dy = pp.Y - active.Target.Y;
                dist2D = (float)Math.Sqrt(dx * dx + dy * dy);
            }
            catch { }
            if (SupplyDropPolicy.ShouldRelease(dist2D, _dropConfig.ReleaseRadius)
                || SupplyDropPolicy.FlybyTimedOut(nowMs, active.FlyStartMs, _dropConfig.FlybyTimeoutMs))
            {
                if (!ReleaseCrate(active, nowMs))
                {
                    CleanupActive(active);
                    return true;
                }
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
                    try { plane.Velocity = active.FlyVelocity; } catch { }
                    try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, plane, true, true, false); } catch { }
                    try { Function.Call(Hash.SET_VEHICLE_FORWARD_SPEED, plane, _dropConfig.FlybySpeed); } catch { }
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

        private void LandPackage(ActiveEvent active, Ped player, long nowMs)
        {
            active.Phase = 2;
            if (active.Crate != null && active.Crate.Exists())
            {
                try
                {
                    var p = active.Crate.Position;
                    var ground = Extinction.WorldGeometry.TryGetOpenLanding(p.X, p.Y, active.Target.Z);
                    active.Target = ground;
                    active.Crate.Position = new Vector3(ground.X, ground.Y, ground.Z + 0.05f);
                    try { active.Crate.IsPositionFrozen = true; } catch { }
                    try { Function.Call(Hash.SET_ENTITY_LOD_DIST, active.Crate, 1000); } catch { }
                }
                catch { }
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
                }
            }
            catch (Exception ex) { Logger.Debug("Drop spot re-anchor failed: {0}", ex.Message); }
            active.ExpireMs = nowMs + _dropConfig.SpotLifeMs;
            active.Warned60 = false;
            Logger.Info("Event: supply drop ({0}) landed.", active.TierTable);
            Notify.Show("Caixa no solo! Corra!");
        }

        private void BlipDropGuards(ActiveEvent active)
        {
            foreach (var ped in active.Peds)
            {
                try
                {
                    if (ped == null || !ped.Exists()) continue;
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, ped.Handle);
                    blip.Color = BlipColor.Yellow;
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
                blip.Sprite = BlipSprite.CrateDrop;
                blip.Color = BlipColor.Yellow;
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

        private void FireOutbreak(WorldPosition playerPos, long nowMs)
        {
            var zombies = Zombies();
            if (zombies == null) return;
            var pos = RingPoint(playerPos, 60f, 120f);
            if (pos == null) return;
            try
            {
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                if (shelter != null && shelter.IsProtected(pos.Value)) return;
            }
            catch { }
            int headroom = zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
            if (headroom <= 0) return;
            int count = Math.Min(6 + _rng.Next(5), headroom);
            for (int i = 0; i < count; i++)
            {
                var p = RingPoint(pos.Value, 0f, 12f) ?? pos.Value;
                zombies.QueueSpawn(zombies.PickThreatType(), p, isHordeMember: false);
            }
            Noise()?.Emit(NoiseType.Scream, pos.Value, 80f);
            Logger.Info("Event: outbreak ({0} zombies) at {1}.", count, pos.Value);
            Notify.Show("Surto proximo! Corra!");
        }

        private static readonly VehicleSeat[] ConvoyCrewSeats = new VehicleSeat[]
        {
            VehicleSeat.Driver,
            VehicleSeat.Passenger,
            VehicleSeat.LeftRear,
            VehicleSeat.RightRear
        };

        private static readonly WeaponHash[] ConvoyLoadout = new WeaponHash[]
        {
            WeaponHash.CarbineRifle,
            WeaponHash.CombatMG,
            WeaponHash.AssaultRifle
        };

        private void FireConvoy(Ped player, WorldPosition playerPos, long nowMs)
        {
            var pos = RingPoint(playerPos, 50f, 100f);
            if (pos == null) return;
            WorldPosition dest = playerPos;
            bool invading = false;
            try
            {
                Shelter.ShelterManager shelter = null;
                try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
                if (shelter != null && shelter.HasShelter)
                {
                    dest = shelter.Position;
                    invading = true;
                }
                else dest = RingPoint(playerPos, 300f, 400f) ?? playerPos;
            }
            catch { dest = RingPoint(playerPos, 300f, 400f) ?? playerPos; }
            var active = new ActiveEvent { Type = WorldEventType.Convoy, ExpireMs = nowMs + 600000, Target = dest, Phase = 0 };
            string[] models = { "CRUSADER", "BARRACKS" };
            int crewIndex = 0;
            foreach (var modelName in models)
            {
                var veh = SpawnVehicle(modelName, pos.Value, _rng.Next(360));
                if (veh == null) continue;
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
                active.Vehicles.Add(veh);
                try
                {
                    var vblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, veh.Handle);
                    vblip.Sprite = BlipSprite.Standard;
                    vblip.Color = BlipColor.Red;
                    vblip.Name = "Comboio hostil";
                    active.ExtraBlips.Add(vblip);
                }
                catch (Exception ex) { Logger.Debug("Convoy blip failed: {0}", ex.Message); }
                Ped driver = null;
                foreach (var seat in ConvoyCrewSeats)
                {
                    bool free = false;
                    try { free = veh.IsSeatFree(seat); } catch { continue; }
                    if (!free) continue;
                    var trooper = SpawnPed("S_M_M_MARINE_01", pos.Value, 0f);
                    if (trooper == null) continue;
                    try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, trooper, true, true); } catch { }
                    active.Peds.Add(trooper);
                    try
                    {
                        var gun = ConvoyLoadout[crewIndex % ConvoyLoadout.Length];
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, trooper, (uint)gun, 300, false, false);
                        crewIndex++;
                    }
                    catch (Exception ex) { Logger.Debug("Convoy arm failed: {0}", ex.Message); }
                    try
                    {
                        trooper.SetIntoVehicle(veh, seat);
                        if (seat == VehicleSeat.Driver) driver = trooper;
                    }
                    catch (Exception ex) { Logger.Debug("Convoy board failed: {0}", ex.Message); }
                }
                if (driver == null)
                {
                    try { driver = veh.Driver; } catch { driver = null; }
                }
                if (driver == null) continue;
                try
                {
                    driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), 20f, 5f, DrivingStyle.Rushed);
                }
                catch (Exception ex) { Logger.Debug("Convoy drive failed: {0}", ex.Message); }
            }
            if (active.Vehicles.Count == 0 && active.Peds.Count == 0) return;
            _active.Add(active);
            Logger.Info("Event: military convoy near {0} dest {1}.", pos.Value, dest);
            Notify.Show(invading ? "Comboio hostil indo para sua base!" : "Comboio militar avistado!");
        }

        /// <summary>
        /// Drives the convoy to its target; on arrival everyone dismounts
        /// and assaults the player (retasked every 5s). Ends when wiped.
        /// </summary>
        private bool UpdateConvoy(ActiveEvent active, Ped player, long nowMs)
        {
            try
            {
                bool anyAlive = false;
                foreach (var ped in active.Peds)
                {
                    try { if (ped != null && ped.Exists() && !ped.IsDead) { anyAlive = true; break; } } catch { }
                }
                if (!anyAlive)
                {
                    CleanupActive(active);
                    return true;
                }
                if (active.Phase == 0)
                {
                    bool arrived = false;
                    foreach (var veh in active.Vehicles)
                    {
                        try
                        {
                            if (veh == null || !veh.Exists()) continue;
                            var p = veh.Position;
                            float dx = p.X - active.Target.X;
                            float dy = p.Y - active.Target.Y;
                            if (dx * dx + dy * dy <= 30f * 30f) { arrived = true; break; }
                        }
                        catch { }
                    }
                    if (!arrived) return false;
                    active.Phase = 1;
                    foreach (var ped in active.Peds)
                    {
                        try
                        {
                            if (ped == null || !ped.Exists() || ped.IsDead) continue;
                            Vehicle v = null;
                            try { v = ped.CurrentVehicle; } catch { }
                            if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
                        }
                        catch { }
                    }
                    Notify.Show("Invasores desembarcaram!");
                    Logger.Info("Event: convoy arrived, assaulting.");
                }
                if (nowMs - active.LastCombatMs < 5000) return false;
                active.LastCombatMs = nowMs;
                Ped target = null;
                try
                {
                    var me = GamePlayer.TryGetPed();
                    if (me != null && me.Exists() && !me.IsDead) target = me;
                }
                catch { }
                if (target == null) return false;
                foreach (var ped in active.Peds)
                {
                    try
                    {
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        try { if (ped.IsInVehicle()) continue; } catch { }
                        Function.Call(Hash.TASK_COMBAT_PED, ped, target, 0, 16);
                    }
                    catch { }
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Convoy update failed: {0}", ex.Message); return false; }
        }

        #region Base raiders (Merryweather squad from Camp Altruist)

        private static readonly string[] RaiderModels = new[] { "S_M_M_SECURITY_01", "S_M_M_MARINE_01" };

        private static readonly WeaponHash[] RaiderLoadout = new WeaponHash[]
        {
            WeaponHash.CarbineRifleMk2,
            WeaponHash.SpecialCarbineMk2,
            WeaponHash.CombatMGMk2,
            WeaponHash.AssaultrifleMk2
        };

        private const int RaiderGarrisonCount = 8;
        private const int RaiderSquadCount = 4;

        private Ped SpawnRaider(WorldPosition pos, float heading, int loadoutIndex)
        {
            foreach (var model in RaiderModels)
            {
                try
                {
                    var ped = SpawnPed(model, pos, heading);
                    if (ped == null) continue;
                    try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
                    try
                    {
                        var gun = RaiderLoadout[loadoutIndex % RaiderLoadout.Length];
                        Function.Call(Hash.GIVE_WEAPON_TO_PED, ped, (uint)gun, 300, false, false);
                    }
                    catch (Exception ex) { Logger.Debug("Raider arm failed: {0}", ex.Message); }
                    return ped;
                }
                catch { }
            }
            return null;
        }

        private void SpawnRaiderBase()
        {
            try
            {
                var raw = _context.Configuration.GetString("Events", "RaidersBase", "-970,4795,80");
                WorldPosition center;
                if (!Zones.ZonePolicy.TryParseCenter(raw ?? string.Empty, out center))
                {
                    Logger.Warning("Raiders base position invalid; HQ disabled.");
                    _raiderBase = null;
                    return;
                }
                var ground = Extinction.WorldGeometry.TryGetOpenLanding(center.X, center.Y, center.Z);
                _raiderBase = ground;
                Logger.Info("Raiders base at {0}.", ground);
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, ground.X, ground.Y, ground.Z);
                    blip.Sprite = BlipSprite.Standard;
                    blip.Color = BlipColor.Red;
                    blip.Name = "Base saqueadora";
                    _raiderBlips.Add(blip);
                }
                catch (Exception ex) { Logger.Debug("Raider base blip failed: {0}", ex.Message); }
                SpawnRaiderGarrison();
                SpawnRaiderCrate("RaidersBase-Military", "Military");
                SpawnRaiderCrate("RaidersBase-Medical", "AirdropMedical");
            }
            catch (Exception ex) { Logger.Debug("Raider base failed: {0}", ex.Message); }
        }

        private void SpawnRaiderGarrison()
        {
            try
            {
                if (!_raiderBase.HasValue) return;
                var home = _raiderBase.Value;
                for (int i = 0; i < RaiderGarrisonCount; i++)
                {
                    try
                    {
                        var p = RingPoint(home, 5f, 15f) ?? home;
                        var guard = SpawnRaider(p, _rng.Next(360), i);
                        if (guard != null) _raiderGarrison.Add(guard);
                    }
                    catch (Exception ex) { Logger.Debug("Raider guard failed: {0}", ex.Message); }
                }
                Logger.Info("Event: raider garrison posted ({0}).", _raiderGarrison.Count);
            }
            catch (Exception ex) { Logger.Debug("Raider garrison failed: {0}", ex.Message); }
        }

        private void SpawnRaiderCrate(string spotName, string table)
        {
            try
            {
                if (!_raiderBase.HasValue) return;
                var home = _raiderBase.Value;
                var pos = RingPoint(home, 3f, 6f) ?? home;
                var crate = SpawnCrate(pos, "ch_prop_ch_crate_01a");
                if (crate == null || !crate.Exists()) return;
                _raiderCrates.Add(crate);
                var loot = Loot();
                if (loot != null)
                {
                    loot.RemoveSpot(spotName);
                    loot.AddDynamicSpot(spotName, pos, 4f, table, _raiderRestockMs, 0, oneShot: false, bonusWeapons: 0);
                }
                try
                {
                    var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, crate.Handle);
                    blip.Sprite = BlipSprite.CrateDrop;
                    blip.Color = BlipColor.Yellow;
                    blip.Name = table.Equals("Military", StringComparison.OrdinalIgnoreCase)
                        ? "Suprimentos militares" : "Suprimentos medicos";
                    _raiderBlips.Add(blip);
                }
                catch (Exception ex) { Logger.Debug("Raider crate blip failed: {0}", ex.Message); }
                Logger.Info("Event: raider supply crate ({0}).", table);
            }
            catch (Exception ex) { Logger.Debug("Raider crate failed: {0}", ex.Message); }
        }

        private void TickRaiderBase(Ped player, long nowMs)
        {
            try
            {
                if (!_raiderBase.HasValue) return;
                if (nowMs - _raiderCheckMs < 60000) return;
                _raiderCheckMs = nowMs;
                for (int i = _raiderGarrison.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        var p = _raiderGarrison[i];
                        if (p == null || !p.Exists() || p.IsDead) _raiderGarrison.RemoveAt(i);
                    }
                    catch { _raiderGarrison.RemoveAt(i); }
                }
                for (int i = _raiderCrates.Count - 1; i >= 0; i--)
                {
                    try
                    {
                        var c = _raiderCrates[i];
                        if (c == null || !c.Exists()) _raiderCrates.RemoveAt(i);
                    }
                    catch { _raiderCrates.RemoveAt(i); }
                }
                if (_raiderCrates.Count < 2)
                {
                    SpawnRaiderCrate(_raiderCrates.Count == 0 ? "RaidersBase-Military" : "RaidersBase-Medical",
                        _raiderCrates.Count == 0 ? "Military" : "AirdropMedical");
                }
                if (_raiderGarrison.Count > 0) return;
                try
                {
                    if (player == null || !player.Exists()) return;
                    var b = _raiderBase.Value;
                    float dx = player.Position.X - b.X;
                    float dy = player.Position.Y - b.Y;
                    if (dx * dx + dy * dy < 200f * 200f) return;
                }
                catch { return; }
                SpawnRaiderGarrison();
                Logger.Info("Event: raider base garrison restored.");
            }
            catch (Exception ex) { Logger.Debug("Raider base tick failed: {0}", ex.Message); }
        }

        private bool HasActiveRaiders()
        {
            foreach (var a in _active)
            {
                if (a.Type == WorldEventType.Raiders) return true;
            }
            return false;
        }

        private void FireRaiders(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (HasActiveRaiders())
            {
                Logger.Debug("Raiders skipped: raid already active.");
                return;
            }
            if (!_raiderBase.HasValue) return;
            var home = _raiderBase.Value;
            WorldPosition dest = playerPos;
            bool invading = false;
            try
            {
                Shelter.ShelterManager shelter = null;
                try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
                if (shelter != null && shelter.HasShelter)
                {
                    dest = shelter.Position;
                    invading = true;
                }
            }
            catch { }
            var active = new ActiveEvent { Type = WorldEventType.Raiders, ExpireMs = nowMs + 600000, Target = dest, Phase = 0 };
            var veh = SpawnVehicle("INSURGENT", home, 0f);
            if (veh == null) return;
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true); } catch { }
            active.Vehicles.Add(veh);
            try
            {
                var vblip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, veh.Handle);
                vblip.Sprite = BlipSprite.Standard;
                vblip.Color = BlipColor.Red;
                vblip.Name = "Saqueadores";
                active.ExtraBlips.Add(vblip);
            }
            catch (Exception ex) { Logger.Debug("Raiders blip failed: {0}", ex.Message); }
            Ped driver = null;
            int boarded = 0;
            foreach (var seat in ConvoyCrewSeats)
            {
                if (boarded >= RaiderSquadCount) break;
                bool free = false;
                try { free = veh.IsSeatFree(seat); } catch { continue; }
                if (!free) continue;
                var soldier = SpawnRaider(home, 0f, boarded);
                if (soldier == null) continue;
                active.Peds.Add(soldier);
                try
                {
                    soldier.SetIntoVehicle(veh, seat);
                    if (seat == VehicleSeat.Driver) driver = soldier;
                }
                catch (Exception ex) { Logger.Debug("Raiders board failed: {0}", ex.Message); }
                boarded++;
            }
            if (driver == null)
            {
                try { driver = veh.Driver; } catch { driver = null; }
            }
            if (driver == null)
            {
                CleanupActive(active);
                return;
            }
            try
            {
                driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), 20f, 5f, DrivingStyle.Rushed);
            }
            catch (Exception ex) { Logger.Debug("Raiders drive failed: {0}", ex.Message); }
            _active.Add(active);
            Logger.Info("Event: raiders raid from {0} to {1} ({2} boarded).", home, dest, boarded);
            Notify.Show(invading ? "Saqueadores a caminho da sua base!" : "Saqueadores avistados!");
        }

        /// <summary>
        /// Drives the raider squad to its target; on arrival everyone
        /// dismounts and assaults the player (retasked every 5s). Ends
        /// when the squad is wiped.
        /// </summary>
        private bool UpdateRaiders(ActiveEvent active, Ped player, long nowMs)
        {
            try
            {
                bool anyAlive = false;
                foreach (var ped in active.Peds)
                {
                    try { if (ped != null && ped.Exists() && !ped.IsDead) { anyAlive = true; break; } } catch { }
                }
                if (!anyAlive)
                {
                    CleanupActive(active);
                    return true;
                }
                if (active.Phase == 0)
                {
                    bool arrived = false;
                    foreach (var veh in active.Vehicles)
                    {
                        try
                        {
                            if (veh == null || !veh.Exists()) continue;
                            var p = veh.Position;
                            if (RaidersPolicy.HasArrived(p.X - active.Target.X, p.Y - active.Target.Y, 30f)) { arrived = true; break; }
                        }
                        catch { }
                    }
                    if (!arrived) return false;
                    active.Phase = 1;
                    foreach (var ped in active.Peds)
                    {
                        try
                        {
                            if (ped == null || !ped.Exists() || ped.IsDead) continue;
                            Vehicle v = null;
                            try { v = ped.CurrentVehicle; } catch { }
                            if (v != null && v.Exists()) Function.Call(Hash.TASK_LEAVE_VEHICLE, ped, v, 0);
                        }
                        catch { }
                    }
                    Notify.Show("Saqueadores desembarcaram!");
                    Logger.Info("Event: raiders arrived, assaulting.");
                }
                if (nowMs - active.LastCombatMs < 5000) return false;
                active.LastCombatMs = nowMs;
                Ped target = null;
                try
                {
                    var me = GamePlayer.TryGetPed();
                    if (me != null && me.Exists() && !me.IsDead) target = me;
                }
                catch { }
                if (target == null) return false;
                foreach (var ped in active.Peds)
                {
                    try
                    {
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        try { if (ped.IsInVehicle()) continue; } catch { }
                        Function.Call(Hash.TASK_COMBAT_PED, ped, target, 0, 16);
                    }
                    catch { }
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Raiders update failed: {0}", ex.Message); return false; }
        }

        #endregion

        private void FireHelicopter(Ped player, WorldPosition playerPos, long nowMs)
        {
            var pos = RingPoint(playerPos, _heliConfig.RingMin, _heliConfig.RingMax);
            if (pos == null) return;
            var skyPos = new WorldPosition(pos.Value.X, pos.Value.Y, playerPos.Z + _heliConfig.Altitude);
            var heli = SpawnVehicle("BUZZARD", skyPos, 0f);
            if (heli == null) return;
            var pilot = SpawnPed("S_M_M_PILOT_01", skyPos, 0f);
            if (pilot == null) { try { heli.Delete(); } catch { } return; }
            try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, heli, true, true); } catch { }
            try { pilot.SetIntoVehicle(heli, VehicleSeat.Driver); } catch { }
            var dir = new Vector3(playerPos.X - pos.Value.X, playerPos.Y - pos.Value.Y, 0f);
            float len = dir.Length();
            if (len > 0.01f) dir /= len;
            try { heli.Velocity = dir * _heliConfig.Speed; } catch { }
            _active.Add(new ActiveEvent
            {
                Type = WorldEventType.Helicopter,
                ExpireMs = nowMs + _heliConfig.LifeMs,
                Vehicles = new List<Vehicle> { heli },
                Peds = new List<Ped> { pilot },
                Target = playerPos,
                Phase = 0,
                LastNoiseMs = 0
            });
            Logger.Info("Event: recon helicopter overhead.");
            Notify.Show("Helicoptero de reconhecimento!");
        }

        private bool UpdateHelicopter(ActiveEvent active, Ped player, WorldPosition playerPos, long nowMs)
        {
            var heli = active.Vehicles.Count > 0 ? active.Vehicles[0] : null;
            if (active.Phase == 0)
            {
                if (heli == null || !heli.Exists())
                {
                    CleanupActive(active);
                    return true;
                }
                if (nowMs - active.LastNoiseMs > _heliConfig.NoiseIntervalMs)
                {
                    active.LastNoiseMs = nowMs;
                    Noise()?.Emit(NoiseType.Vehicle, ToWorld(heli.Position), _heliConfig.NoiseRadius);
                }
                if (IsHeliCrashed(heli))
                {
                    RegisterCrashSite(active, player, heli, nowMs);
                    return false;
                }
                if (heli.Position.DistanceTo(player.Position) > _heliConfig.DespawnDistance)
                {
                    CleanupActive(active);
                    return true;
                }
                return false;
            }
            if (HelicopterPolicy.WreckExpired(nowMs, active.FallStartMs, _heliConfig.WreckLifeMs))
            {
                CleanupActive(active);
                return true;
            }
            return false;
        }

        private bool IsHeliCrashed(Vehicle heli)
        {
            try
            {
                bool dead = heli.IsDead;
                bool driveable = true;
                float health = 1000f;
                try { driveable = heli.IsDriveable; } catch { }
                try { health = heli.Health; } catch { }
                return HelicopterPolicy.IsCrashed(true, dead, driveable, health);
            }
            catch { return false; }
        }

        private void RegisterCrashSite(ActiveEvent active, Ped player, Vehicle heli, long nowMs)
        {
            active.Phase = 1;
            WorldPosition ground = active.Target;
            try
            {
                var p = heli.Position;
                ground = Extinction.WorldGeometry.GroundClamp(p.X, p.Y, p.Z);
            }
            catch { }
            active.Target = ground;
            active.FallStartMs = nowMs;
            active.ExpireMs = nowMs + _heliConfig.WreckLifeMs;
            var crate = SpawnCrate(ground, "ch_prop_ch_crate_01a");
            if (crate != null) active.Crate = crate;
            string spotName = "HeliWreck-" + (nowMs % 100000) + "-" + (_spotSeq++ % 1000);
            active.SpotName = spotName;
            try { Loot()?.AddDynamicSpot(spotName, ground, _heliConfig.WreckSpotRadius, _heliConfig.WreckLootTable, _heliConfig.WreckLifeMs); }
            catch (Exception ex) { Logger.Debug("Heli wreck spot failed: {0}", ex.Message); }
            active.Blip = AttachCrashBlip(ground);
            Noise()?.Emit(NoiseType.Gunshot, ground, 150f);
            Logger.Info("Event: helicopter crashed at {0} ({1} loot).", ground, _heliConfig.WreckLootTable);
            Notify.Show("Helicoptero caiu! Vasculhe os destrocos!");
        }

        private Blip AttachCrashBlip(WorldPosition target)
        {
            try
            {
                var blip = Function.Call<Blip>(Hash.ADD_BLIP_FOR_COORD, target.X, target.Y, target.Z);
                blip.Sprite = BlipSprite.Dead;
                blip.Color = BlipColor.GreyDark;
                blip.ShowRoute = true;
                try { blip.IsFlashing = true; } catch { }
                blip.Name = "Queda de helicoptero";
                return blip;
            }
            catch (Exception ex) { Logger.Debug("Heli crash blip failed: {0}", ex.Message); return null; }
        }

        private void FireLooters(Ped player, WorldPosition playerPos, long nowMs)
        {
            var loot = Loot();
            WorldPosition anchor = playerPos;
            var spot = loot?.NearestSpotPosition(playerPos, 80f);
            if (spot != null) anchor = spot.Value;
            string[] models = { "A_M_M_HILLBILLY_01", "A_M_Y_HIPSTER_01", "A_M_M_TRAMP_01" };
            var active = new ActiveEvent { Type = WorldEventType.Looters, ExpireMs = nowMs + 300000, Target = anchor };
            foreach (var modelName in models)
            {
                var p = RingPoint(anchor, 5f, 15f) ?? anchor;
                var ped = SpawnPed(modelName, p, 0f);
                if (ped == null) continue;
                try { Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, ped, true, true); } catch { }
                active.Peds.Add(ped);
            }
            if (active.Peds.Count == 0) return;
            _active.Add(active);
            Logger.Info("Event: looters near {0}.", anchor);
            Notify.Show("Saqueadores na area!");
        }

        private void FireRescue(WorldPosition playerPos, long nowMs)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            var zombies = Zombies();
            if (survivors == null || zombies == null) return;
            var pos = RingPoint(playerPos, 50f, 100f);
            if (pos == null) return;
            var target = survivors.SpawnRescueTarget(pos.Value, nowMs);
            if (target == null) return;
            int headroom = zombies.MaxGlobal - zombies.ZombieCount - zombies.QueuedSpawnCount;
            if (headroom <= 0) return;
            int attackers = 0;
            for (int i = 0; i < Math.Min(4, headroom); i++)
            {
                var p = RingPoint(pos.Value, 5f, 15f) ?? pos.Value;
                if (zombies.QueueSpawn(zombies.PickThreatType(), p, isHordeMember: false)) attackers++;
            }
            Noise()?.Emit(NoiseType.Scream, pos.Value, 80f);
            _active.Add(new ActiveEvent
            {
                Type = WorldEventType.Rescue,
                ExpireMs = nowMs + 180000,
                TargetPed = target,
                Target = pos.Value,
                Phase = attackers
            });
            Logger.Info("Event: survivor rescue at {0}.", pos.Value);
            Notify.Show("Sobrevivente pedindo ajuda!");
        }

        private void UpdateRescue(ActiveEvent active, Ped player, WorldPosition playerPos, long nowMs)
        {
            var target = active.TargetPed;
            if (target == null || !target.Exists() || target.IsDead)
            {
                Notify.Show("Nao resistiu...");
                Logger.Info("Event: rescue target lost.");
                active.ExpireMs = nowMs;
                return;
            }
            var zombies = Zombies();
            bool threatNear = false;
            if (zombies != null)
            {
                try
                {
                    foreach (var ped in GTA.World.GetNearbyPeds(target.Position, 30f))
                    {
                        try
                        {
                            if (ped != null && ped.Exists() && !ped.IsDead && zombies.IsPedConverted(ped))
                            {
                                threatNear = true;
                                break;
                            }
                        }
                        catch { }
                    }
                }
                catch { }
            }
            if (!threatNear)
            {
                if (playerPos.DistanceTo(active.Target) > 30f) return;
                try
                {
                    var survival = _context.Services.Resolve<Survival.SurvivalManager>();
                    if (survival != null)
                    {
                        survival.TryAddCapped("Gold", 5);
                        survival.TryAddCapped("Bandage", 1);
                    }
                }
                catch { }
                Notify.Show("Resgatado! +5 ouro");
                Logger.Info("Event: rescue completed (+5 gold, +1 bandage).");
                try
                {
                    var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                    progression?.AddRescueXp();
                }
                catch { }
                active.ExpireMs = nowMs;
            }
        }

        private void UpdateActives(Ped player, WorldPosition playerPos, long nowMs)
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var active = _active[i];
                if (EventPolicy.IsExpired(nowMs, active.ExpireMs))
                {
                    CleanupActive(active);
                    _active.RemoveAt(i);
                    continue;
                }
                try
                {
                    if (active.Type == WorldEventType.Helicopter)
                    {
                        if (UpdateHelicopter(active, player, playerPos, nowMs)) _active.RemoveAt(i);
                    }
                    else if (active.Type == WorldEventType.Looters)
                    {
                        UpdateLooters(active, player, nowMs);
                    }
                    else if (active.Type == WorldEventType.Rescue)
                    {
                        UpdateRescue(active, player, playerPos, nowMs);
                    }
                    else if (active.Type == WorldEventType.SupplyDrop)
                    {
                        if (UpdateSupplyDrop(active, player, nowMs)) _active.RemoveAt(i);
                    }
                    else if (active.Type == WorldEventType.Raiders)
                    {
                        if (UpdateRaiders(active, player, nowMs)) _active.RemoveAt(i);
                    }
                    else if (active.Type == WorldEventType.Convoy)
                    {
                        if (UpdateConvoy(active, player, nowMs)) _active.RemoveAt(i);
                    }
                }
                catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            }
        }

        private void UpdateLooters(ActiveEvent active, Ped player, long nowMs)
        {
            var loot = Loot();
            foreach (var ped in active.Peds)
            {
                if (ped == null || !ped.Exists() || ped.IsDead) continue;
                float distPlayer = ped.Position.DistanceTo(player.Position);
                if (distPlayer < 25f)
                {
                    try { Function.Call(Hash.TASK_COMBAT_PED, ped, player, 0, 16); } catch { }
                    continue;
                }
                if (active.Phase == 0)
                {
                    try { Function.Call(Hash.TASK_GO_STRAIGHT_TO_COORD, ped, active.Target.X, active.Target.Y, active.Target.Z, 1.5f, 10000, 0f, 0.5f); } catch { }
                    if (ped.Position.DistanceTo(new Vector3(active.Target.X, active.Target.Y, active.Target.Z)) < 4f)
                    {
                        active.Phase = 1;
                        if (loot != null && loot.ForceCooldownNearest(active.Target, nowMs, 20f))
                        {
                            Notify.Show("Saqueadores levaram tudo!");
                            Logger.Info("Event: looters stripped a loot spot.");
                        }
                        try { ped.Task.WanderAround(); } catch { }
                    }
                }
            }
        }

        private Prop SpawnCrate(WorldPosition pos, params string[] preferred)
        {
            var candidates = new System.Collections.Generic.List<string>();
            if (preferred != null) candidates.AddRange(preferred);
            candidates.AddRange(new[] { "prop_mil_crate_01", "ch_prop_ch_crate_01a", "ex_prop_crate_closed_bc", "prop_box_wood05a", "prop_crate_01a", "prop_box_tea01a", "prop_box_guncase_01a" });
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(2000);
                    long start = Environment.TickCount;
                    while (!model.IsLoaded && Environment.TickCount - start < 2000)
                    {
                        GTA.Script.Yield();
                    }
                    if (!model.IsLoaded) continue;
                    var prop = GTA.World.CreateProp(model, new Vector3(pos.X, pos.Y, pos.Z), false, false);
                    model.MarkAsNoLongerNeeded();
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

        private Prop SpawnChute(WorldPosition pos)
        {
            string[] candidates = { "p_parachute_s", "prop_parachute" };
            foreach (var name in candidates)
            {
                try
                {
                    var model = new Model(name);
                    if (!model.IsValid) continue;
                    model.Request(2000);
                    long start = Environment.TickCount;
                    while (!model.IsLoaded && Environment.TickCount - start < 2000)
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

        private void CleanupActive(ActiveEvent active)
        {
            try
            {
                StopDropSmoke(active);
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
                foreach (var blip in active.GuardBlips)
                {
                    try { if (blip != null) blip.Delete(); } catch { }
                }
                active.GuardBlips.Clear();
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
                if (!string.IsNullOrEmpty(active.SpotName))
                {
                    try { Loot()?.RemoveSpot(active.SpotName); } catch { }
                }
                Survivors.SurvivorManager survivors = null;
                try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                foreach (var ped in active.Peds)
                {
                    try
                    {
                        if (ped == null) continue;
                        int handle = ped.Handle;
                        if (ped.Exists()) ped.Delete();
                        survivors?.UnregisterPed(handle);
                    }
                    catch { }
                }
                if (active.Pilot != null)
                {
                    try { if (active.Pilot.Exists()) active.Pilot.Delete(); } catch { }
                    active.Pilot = null;
                }
                foreach (var veh in active.Vehicles)
                {
                    try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
                }
            }
            catch { }
        }

        private void Cleanup()
        {
            long nowMs = Environment.TickCount;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (EventPolicy.IsExpired(nowMs, _active[i].ExpireMs))
                {
                    CleanupActive(_active[i]);
                    _active.RemoveAt(i);
                }
            }
        }

        private WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
        {
            for (int i = 0; i < 12; i++)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dist = minD + (float)_rng.NextDouble() * Math.Max(1f, maxD - minD);
                float x = center.X + (float)Math.Cos(angle) * dist;
                float y = center.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetOutdoorGround(x, y, center.Z, true);
                if (ground != null) return ground;
            }
            for (int i = 0; i < 6; i++)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dist = minD + (float)_rng.NextDouble() * Math.Max(1f, maxD - minD);
                float x = center.X + (float)Math.Cos(angle) * dist;
                float y = center.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetGround(x, y, center.Z);
                if (ground != null) return ground;
            }
            return null;
        }

        private Ped SpawnPed(string modelName, WorldPosition pos, float heading)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(2000);
                long start = Environment.TickCount;
                while (!model.IsLoaded && Environment.TickCount - start < 2000)
                {
                    GTA.Script.Yield();
                }
                if (!model.IsLoaded) return null;
                var ped = GTA.World.CreatePed(model, new Vector3(pos.X, pos.Y, pos.Z), heading);
                model.MarkAsNoLongerNeeded();
                return ped;
            }
            catch (Exception ex) { Logger.Debug("SpawnPed failed: {0}", ex.Message); return null; }
        }

        private Vehicle SpawnVehicle(string modelName, WorldPosition pos, float heading)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(2000);
                long start = Environment.TickCount;
                while (!model.IsLoaded && Environment.TickCount - start < 2000)
                {
                    GTA.Script.Yield();
                }
                if (!model.IsLoaded) return null;
                var veh = GTA.World.CreateVehicle(model, new Vector3(pos.X, pos.Y, pos.Z), heading);
                model.MarkAsNoLongerNeeded();
                return veh;
            }
            catch (Exception ex) { Logger.Debug("SpawnVehicle failed: {0}", ex.Message); return null; }
        }

        private bool IsSafePosition(WorldPosition pos)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null && Zones.ZonePolicy.IsSafePosition(pos, _zoneManager.Zones)) return true;
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                return _shelterManager != null && _shelterManager.IsInTentSafezone(pos);
            }
            catch { return false; }
        }

        private ZombieManager Zombies()
        {
            try
            {
                if (_zombieManager == null) _zombieManager = _context.Services.Resolve<ZombieManager>();
                return _zombieManager;
            }
            catch { return null; }
        }

        private NoiseManager Noise()
        {
            try
            {
                if (_noiseManager == null) _noiseManager = _context.Services.Resolve<NoiseManager>();
                return _noiseManager;
            }
            catch { return null; }
        }

        private LootManager Loot()
        {
            try
            {
                if (_lootManager == null) _lootManager = _context.Services.Resolve<LootManager>();
                return _lootManager;
            }
            catch { return null; }
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        private sealed class ActiveEvent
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
        }

        public void Shutdown()
        {
            for (int i = _active.Count - 1; i >= 0; i--) CleanupActive(_active[i]);
            _active.Clear();
            try
            {
                foreach (var p in _raiderGarrison)
                {
                    try { if (p != null && p.Exists()) p.Delete(); } catch { }
                }
                _raiderGarrison.Clear();
                foreach (var c in _raiderCrates)
                {
                    try { if (c != null && c.Exists()) c.Delete(); } catch { }
                }
                _raiderCrates.Clear();
                foreach (var b in _raiderBlips)
                {
                    try { if (b != null) b.Delete(); } catch { }
                }
                _raiderBlips.Clear();
                try { Loot()?.RemoveSpot("RaidersBase-Military"); } catch { }
                try { Loot()?.RemoveSpot("RaidersBase-Medical"); } catch { }
            }
            catch { }
            Logger.Debug("Event system shut down.");
        }
    }
}
