using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Noise;
using Extinction.UI;
using Extinction.World.Events;
using Extinction.World.Events.Adapters;
using Extinction.Zombies;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.World
{
    public sealed class EventManager : IGameSystem, IFrequencyTickable
    {
        internal readonly GameContext _context;
        internal readonly Random _rng = new Random();
        internal readonly Dictionary<WorldEventType, long> _lastMs = new Dictionary<WorldEventType, long>();
        private LootersEvent _lootersEvent;
        private RescueEvent _rescueEvent;
        private HuntersEvent _huntersEvent;
        private ConvoyEvent _convoyEvent;
        private HelicopterEvent _heliEvent;
        private SupplyDropEvent _dropEvent;
        private RaidersEvent _raidersEvent;
        private long _spotSeq;

        internal long _raiderRestockMs = 1800000;

        private ZombieManager _zombieManager;
        private NoiseManager _noiseManager;
        private LootManager _lootManager;
        private Zones.ZoneManager _zoneManager;
        private Shelter.ShelterManager _shelterManager;

        private bool _enabled = true;
        private EventDirectorConfig _director = new EventDirectorConfig();
        private OutbreakConfig _outbreak = new OutbreakConfig();
        private LootersConfig _looters = new LootersConfig();
        internal RescueConfig _rescue = new RescueConfig();
        internal RaidersConfig _raiders = new RaidersConfig();
        internal HuntersConfig _hunters = new HuntersConfig();
        internal ConvoyConfig _convoy = new ConvoyConfig();
        internal WeaponHash[] _raiderGuns = new WeaponHash[0];
        internal WeaponHash[] _convoyGuns = new WeaponHash[0];
        internal SupplyDropConfig _dropConfig = new SupplyDropConfig();
        internal HelicopterConfig _heliConfig = new HelicopterConfig();
        internal IReadOnlyList<AirdropLocation> _airdropLocations = new List<AirdropLocation>();

        public IReadOnlyList<AirdropLocation> AirdropLocations => _airdropLocations;

        public EventManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        internal Logger Logger => _context.Logger;

        public void Initialize()
        {
            Logger.Info("Event system initialized (enabled={0}).", _context.Configuration.GetBool("Events", "Enabled", true));
            var config = EventConfigLoader.Load(_context.Configuration, Logger);
            _enabled = config.Enabled;
            _director = config.Director;
            _outbreak = config.Outbreak;
            _looters = config.Looters;
            _rescue = config.Rescue;
            _raiders = config.Raiders;
            _hunters = config.Hunters;
            _convoy = config.Convoy;
            _dropConfig = config.Drop;
            _heliConfig = config.Helicopter;
            _raiderGuns = config.RaiderGuns;
            _convoyGuns = config.ConvoyGuns;
            _raiderRestockMs = config.RaidersRestockMs;
            _airdropLocations = config.AirdropLocations;

            _lootersEvent = new LootersEvent(_context, _looters, new LootersWorldAdapter(this));
            _rescueEvent = new RescueEvent(_context, _rescue, new RescueWorldAdapter(this));
            _huntersEvent = new HuntersEvent(_context, _hunters, _rng, new HuntersWorldAdapter(this));
            _convoyEvent = new ConvoyEvent(_context, _convoy, _rng, new ConvoyWorldAdapter(this));
            _dropEvent = new SupplyDropEvent(_context, _dropConfig, _rng, new SupplyDropWorldAdapter(this));
            _heliEvent = new HelicopterEvent(_context, _heliConfig, new HelicopterWorldAdapter(this));
            _raidersEvent = new RaidersEvent(_context, _raiders, _rng, new RaidersWorldAdapter(this));
            _raidersEvent.StartBase();
        }

        /// <summary>
        /// Fase A director: notification gate ([Events] NotifyEnabled).
        /// </summary>
        internal void NotifyEvent(string text)
        {
            if (!_director.NotifyEnabled) return;
            Notify.Show(text);
        }

        /// <summary>
        /// Fase A director: vanilla UI cue gated by [Events] EventAudioEnabled
        /// on top of the global [Audio] switch. Unknown sounds are silent.
        /// </summary>
        internal void CueAudio(string sound, string soundSet)
        {
            if (!_director.EventAudioEnabled) return;
            GameAudio.Play(_context.Configuration, sound, soundSet ?? GameAudio.FrontendSet);
        }

        private bool SafeBypassAllowed(WorldEventType type)
        {
            if (type == WorldEventType.SupplyDrop) return true;
            if (type == WorldEventType.Raiders) return true;
            if (type == WorldEventType.Rescue && _director.SafeAllowsRescue) return true;
            return false;
        }

        private float CurrentHour()
        {
            try { return (float)GTA.World.CurrentTimeOfDay.TotalHours; }
            catch { return -1f; }
        }

        private bool IsNightNow()
        {
            float hour = CurrentHour();
            if (hour < 0f) return false;
            return EventDirectorPolicy.IsNight(hour, _director.SunriseHour, _director.SunsetHour);
        }

        /// <summary>
        /// Fase C: resolves a configured blip color/sprite name. Unknown
        /// names fall back silently (then surface once in the log at init
        /// if needed); the event never breaks on a typo.
        /// </summary>
        internal BlipColor ParseBlipColor(string name, BlipColor fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(name)
                    && System.Enum.TryParse<BlipColor>(name.Trim(), true, out var color))
                    return color;
            }
            catch { }
            return fallback;
        }

        internal BlipSprite ParseBlipSprite(string name, BlipSprite fallback)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(name)
                    && System.Enum.TryParse<BlipSprite>(name.Trim(), true, out var sprite))
                    return sprite;
            }
            catch { }
            return fallback;
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;
            long nowMs = Environment.TickCount;
            var playerPos = ToWorld(player.Position);
            bool safe = IsSafePosition(playerPos);
            float hour = CurrentHour();
            string threatName;
            bool inZone;
            ResolveThreat(playerPos, out threatName, out inZone);
            float speedMps = 0f;
            try { speedMps = player.Velocity.Length(); } catch { }

            TryFire(WorldEventType.SupplyDrop, nowMs, player, playerPos, allowInSafe: true, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Outbreak, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Convoy, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Helicopter, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Looters, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Rescue, nowMs, player, playerPos, allowInSafe: _director.SafeAllowsRescue, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Raiders, nowMs, player, playerPos, allowInSafe: true, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);
            TryFire(WorldEventType.Hunters, nowMs, player, playerPos, allowInSafe: false, safe: safe, hour: hour, threatName: threatName, inZone: inZone, speedMps: speedMps);

            UpdateActives(player, playerPos, nowMs);
            try { _raidersEvent?.TickBase(player, playerPos, nowMs); } catch { }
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
            if (!bypassSafe && !SafeBypassAllowed(type) && IsSafePosition(playerPos)) return false;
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
                if (type == WorldEventType.Looters && _lootersEvent != null)
                {
                    active = _lootersEvent.ActiveCount;
                }
                else if (type == WorldEventType.Rescue && _rescueEvent != null)
                {
                    active = _rescueEvent.ActiveCount;
                }
                else if (type == WorldEventType.Hunters && _huntersEvent != null)
                {
                    active = _huntersEvent.ActiveCount;
                }
                else if (type == WorldEventType.Convoy && _convoyEvent != null)
                {
                    active = _convoyEvent.ActiveCount;
                }
                else if (type == WorldEventType.Helicopter && _heliEvent != null)
                {
                    active = _heliEvent.ActiveCount;
                }
                else if (type == WorldEventType.SupplyDrop && _dropEvent != null)
                {
                    active = _dropEvent.ActiveCount;
                }
                else if (type == WorldEventType.Raiders && _raidersEvent != null)
                {
                    active = _raidersEvent.ActiveCount;
                }
                else
                {
                    active = 0;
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

        private void TryFire(WorldEventType type, long nowMs, Ped player, WorldPosition playerPos, bool allowInSafe, bool safe,
            float hour, string threatName, bool inZone, float speedMps)
        {
            if (!allowInSafe && safe) return;
            var cfg = _context.Configuration;
            string prefix = type.ToString();
            if (!cfg.GetBool("Events", prefix + "Enabled", true)) return;
            if (!EventDirectorPolicy.SpeedGatePass(speedMps, _director.MinPlayerSpeedMps)) return;
            double chance = cfg.GetDouble("Events", prefix + "Chance", 0.004);
            double nightFactor = hour < 0f
                ? 1.0
                : EventDirectorPolicy.NightFactor(hour, _director.SunriseHour, _director.SunsetHour, _director.NightChanceMult);
            double threatFactor = EventDirectorPolicy.ThreatFactor(threatName, inZone, _director);
            chance = EventDirectorPolicy.EffectiveChance(chance, nightFactor, threatFactor);
            long cooldown = cfg.GetInt("Events", prefix + "CooldownMs", 1200000);
            _lastMs.TryGetValue(type, out var last);
            if (!EventPolicy.ShouldTrigger(nowMs, last, cooldown, _rng.NextDouble(), chance)) return;
            if (Fire(type, player, playerPos, nowMs)) _lastMs[type] = nowMs;
        }

        private void ResolveThreat(WorldPosition playerPos, out string threatName, out bool inZone)
        {
            threatName = null;
            inZone = false;
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager == null) return;
                var zone = Zones.ZonePolicy.ResolveCurrentZone(playerPos, _zoneManager.Zones);
                if (zone == null) return;
                inZone = true;
                threatName = zone.Threat.ToString();
            }
            catch { }
        }

        private bool Fire(WorldEventType type, Ped player, WorldPosition playerPos, long nowMs)
        {
            try
            {
                switch (type)
                {
                    case WorldEventType.SupplyDrop: return FireSupplyDrop(playerPos, nowMs);
                    case WorldEventType.Outbreak: return FireOutbreak(playerPos, nowMs);
                    case WorldEventType.Convoy: return FireConvoy(player, playerPos, nowMs);
                    case WorldEventType.Helicopter: return FireHelicopter(player, playerPos, nowMs);
                    case WorldEventType.Looters: return FireLooters(player, playerPos, nowMs);
                    case WorldEventType.Rescue: return FireRescue(playerPos, nowMs);
                    case WorldEventType.Raiders: return FireRaiders(player, playerPos, nowMs);
                    case WorldEventType.Hunters: return FireHunters(player, playerPos, nowMs);
                }
                return false;
            }
            catch (Exception ex) { Logger.Debug("Event {0} failed: {1}", type, ex.Message); return false; }
        }

        private bool FireSupplyDrop(WorldPosition playerPos, long nowMs)
        {
            if (_dropEvent == null) return false;
            return _dropEvent.Fire(null, playerPos, nowMs);
        }

        /// <summary>Unique loot-spot name for an event (shared sequence).</summary>
        internal string NextSpotName(string prefix, long nowMs)
        {
            return prefix + "-" + (nowMs % 100000) + "-" + (_spotSeq++ % 1000);
        }

        private bool FireOutbreak(WorldPosition playerPos, long nowMs)
        {
            var outbreak = new OutbreakEvent(
                _context,
                _outbreak,
                _rng,
                new OutbreakSpawnAdapter(this),
                RingPoint,
                IsNightNow,
                IsShelterProtected,
                NotifyEvent);
            return outbreak.Fire(null, playerPos, nowMs);
        }

        private bool IsShelterProtected(WorldPosition pos)
        {
            try
            {
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                if (shelter != null && shelter.IsProtected(pos)) return true;
            }
            catch { }
            return false;
        }

        private bool FireConvoy(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_convoyEvent == null) return false;
            return _convoyEvent.Fire(player, playerPos, nowMs);
        }

        internal string RegionName(WorldPosition pos)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                var zone = _zoneManager != null ? Zones.ZonePolicy.ResolveCurrentZone(pos, _zoneManager.Zones) : null;
                if (zone != null && !string.IsNullOrEmpty(zone.Name)) return zone.Name;
            }
            catch { }
            return "área desconhecida";
        }

        #region Base raiders (Merryweather squad from Camp Altruist)

        private bool FireRaiders(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_raidersEvent == null) return false;
            return _raidersEvent.Fire(player, playerPos, nowMs);
        }


        /// <summary>
        /// Motorized bandit squad hunting the player: common car + armed crew,
        /// drives to the player, dismounts on arrival and assaults on foot.
        /// Dissolves when wiped or outrun.
        /// </summary>
        private bool FireHunters(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_huntersEvent == null) return false;
            return _huntersEvent.Fire(player, playerPos, nowMs);
        }

        /// <summary>Shared ped release: delete + unregister from survivors.</summary>
        internal static void DeleteAndUnregister(EventManager manager, Ped ped)
        {
            try
            {
                if (ped == null) return;
                int handle = ped.Handle;
                if (ped.Exists()) ped.Delete();
                Survivors.SurvivorManager survivors = null;
                try { survivors = manager._context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                survivors?.UnregisterPed(handle);
            }
            catch { }
        }

        #endregion

        private bool FireHelicopter(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_heliEvent == null) return false;
            return _heliEvent.Fire(player, playerPos, nowMs);
        }


        private bool FireLooters(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (_lootersEvent == null) return false;
            return _lootersEvent.Fire(player, playerPos, nowMs);
        }

        private bool FireRescue(WorldPosition playerPos, long nowMs)
        {
            if (_rescueEvent == null) return false;
            return _rescueEvent.Fire(null, playerPos, nowMs);
        }

        private void UpdateActives(Ped player, WorldPosition playerPos, long nowMs)
        {
            // Each event owns its live set; a throwing event must not block
            // the rest (mirrors the old per-active isolation).
            try { _heliEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _lootersEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _rescueEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _dropEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _raidersEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _huntersEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
            try { _convoyEvent?.Update(player, playerPos, nowMs); }
            catch (Exception ex) { Logger.Debug("Event update failed: {0}", ex.Message); }
        }

        /// <summary>Streaming budget for event models (heavy scenes stall loads).</summary>
        internal const int ModelRequestMs = 5000;

        internal static bool IsWaterAt(WorldPosition pos)
        {
            try
            {
                float wh = Function.Call<float>(Hash.GET_WATER_HEIGHT, pos.X, pos.Y, pos.Z);
                return wh > -1000f && wh > pos.Z - 0.5f;
            }
            catch { return false; }
        }

        internal Prop SpawnCrate(WorldPosition pos, params string[] preferred)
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
                    model.Request(ModelRequestMs);
                    long start = Environment.TickCount;
                    while (!model.IsLoaded && Environment.TickCount - start < ModelRequestMs)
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

        internal static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        internal Ped SpawnPed(string modelName, WorldPosition pos, float heading)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(ModelRequestMs);
                long start = Environment.TickCount;
                while (!model.IsLoaded && Environment.TickCount - start < ModelRequestMs)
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

        internal Vehicle SpawnVehicle(string modelName, WorldPosition pos, float heading)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(ModelRequestMs);
                long start = Environment.TickCount;
                while (!model.IsLoaded && Environment.TickCount - start < ModelRequestMs)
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

        internal WorldPosition? RingPoint(WorldPosition center, float minD, float maxD)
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

        internal ZombieManager Zombies()
        {
            try
            {
                if (_zombieManager == null) _zombieManager = _context.Services.Resolve<ZombieManager>();
                return _zombieManager;
            }
            catch { return null; }
        }

        internal NoiseManager Noise()
        {
            try
            {
                if (_noiseManager == null) _noiseManager = _context.Services.Resolve<NoiseManager>();
                return _noiseManager;
            }
            catch { return null; }
        }

        internal LootManager Loot()
        {
            try
            {
                if (_lootManager == null) _lootManager = _context.Services.Resolve<LootManager>();
                return _lootManager;
            }
            catch { return null; }
        }

        public void Shutdown()
        {
            try { _lootersEvent?.Reset(); } catch { }
            try { _rescueEvent?.Reset(); } catch { }
            try { _huntersEvent?.Reset(); } catch { }
            try { _convoyEvent?.Reset(); } catch { }
            try { _heliEvent?.Reset(); } catch { }
            try { _dropEvent?.Reset(); } catch { }
            try { _raidersEvent?.Reset(); } catch { }
            try { _raidersEvent?.StopBase(); } catch { }
            try
            {
            }
            catch { }
            Logger.Debug("Event system shut down.");
        }
    }
}
