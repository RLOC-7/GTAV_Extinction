using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World
{
    public sealed class AbandonedVehicles : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly List<Vehicle> _vehicles = new List<Vehicle>();
        private readonly Dictionary<string, List<string>> _categories = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, double> _weights = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private readonly Random _rng = new Random();

        private bool _enabled = true;
        private int _targetCount = 6;
        private float _ringMin = 60f;
        private float _ringMax = 120f;
        private float _despawnDistance = 500f;
        private long _spawnIntervalMs = 10000;
        private long _lastSpawnMs;

        public AbandonedVehicles(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        public int ActiveCount => _vehicles.Count;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _enabled = cfg.GetBool("Abandoned", "Enabled", true);
            _targetCount = Math.Max(0, cfg.GetInt("Abandoned", "Count", 6));
            _ringMin = Math.Max(20f, (float)cfg.GetDouble("Abandoned", "RingMin", 60.0));
            _ringMax = Math.Max(_ringMin + 10f, (float)cfg.GetDouble("Abandoned", "RingMax", 120.0));
            _despawnDistance = Math.Max(100f, (float)cfg.GetDouble("Abandoned", "DespawnDistance", 500.0));
            _spawnIntervalMs = Math.Max(2000, cfg.GetInt("Abandoned", "SpawnIntervalMs", 10000));

            _categories.Clear();
            _weights.Clear();
            foreach (var section in cfg.GetSectionNames())
            {
                if (!section.StartsWith("Abandoned.", StringComparison.OrdinalIgnoreCase)) continue;
                var name = section.Substring(10).Trim();
                if (string.IsNullOrEmpty(name)) continue;
                var models = cfg.GetString(section, "Models", null);
                if (string.IsNullOrEmpty(models)) continue;
                var list = new List<string>();
                foreach (var part in models.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var model = part.Trim().ToUpperInvariant();
                    if (!string.IsNullOrEmpty(model)) list.Add(model);
                }
                if (list.Count == 0) continue;
                _categories[name] = list;
                _weights[name] = Math.Max(0, cfg.GetDouble(section, "Chance", 1.0));
            }
            if (_categories.Count == 0)
            {
                _categories["Popular"] = new List<string> { "BLISTA", "PRAIRIE", "SEMINOLE", "DILETTANTE" };
                _weights["Popular"] = 1.0;
            }
            Logger.Info("Abandoned vehicles initialized (enabled={0}, target={1}, categories={2}).", _enabled, _targetCount, _categories.Count);
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;
            long nowMs = Environment.TickCount;
            var playerPos = ToWorld(player.Position);

            for (int i = _vehicles.Count - 1; i >= 0; i--)
            {
                try
                {
                    var veh = _vehicles[i];
                    if (veh == null || !veh.Exists() || playerPos.DistanceTo(ToWorld(veh.Position)) > _despawnDistance)
                    {
                        try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
                        _vehicles.RemoveAt(i);
                    }
                }
                catch { }
            }

            if (_vehicles.Count >= _targetCount) return;
            if (nowMs - _lastSpawnMs < _spawnIntervalMs) return;
            _lastSpawnMs = nowMs;
            SpawnOne(playerPos);
        }

        private void SpawnOne(WorldPosition playerPos)
        {
            string category = PickCategory();
            if (category == null) return;
            var models = _categories[category];
            string modelName = models[_rng.Next(models.Count)];
            WorldPosition? pos = null;
            for (int i = 0; i < 8; i++)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dist = _ringMin + (float)_rng.NextDouble() * (_ringMax - _ringMin);
                float x = playerPos.X + (float)Math.Cos(angle) * dist;
                float y = playerPos.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetGround(x, y, playerPos.Z);
                if (ground != null && !IsSafePosition(ground.Value)) { pos = ground; break; }
            }
            if (pos == null) return;

            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return;
                model.Request(2000);
                if (!model.IsLoaded) return;
                var veh = GTA.World.CreateVehicle(model, new Vector3(pos.Value.X, pos.Value.Y, pos.Value.Z), _rng.Next(360));
                model.MarkAsNoLongerNeeded();
                if (veh == null || !veh.Exists()) return;
                veh.EngineHealth = 200f + (float)_rng.NextDouble() * 400f;
                veh.BodyHealth = 200f + (float)_rng.NextDouble() * 400f;
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true);
                _vehicles.Add(veh);
                Logger.Info("Abandoned {0} ({1}) spawned.", modelName, category);
            }
            catch (Exception ex) { Logger.Debug("Abandoned spawn failed: {0}", ex.Message); }
        }

        private string PickCategory()
        {
            double total = 0;
            foreach (var kv in _weights) total += Math.Max(0, kv.Value);
            if (total <= 0) return null;
            double target = _rng.NextDouble() * total;
            double acc = 0;
            foreach (var kv in _weights)
            {
                acc += Math.Max(0, kv.Value);
                if (target < acc && _categories.ContainsKey(kv.Key)) return kv.Key;
            }
            foreach (var kv in _categories) return kv.Key;
            return null;
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        public void Shutdown()
        {
            foreach (var veh in _vehicles)
            {
                try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
            }
            _vehicles.Clear();
            Logger.Debug("Abandoned vehicles shut down.");
        }

        private Zones.ZoneManager _zoneManager;
        private Shelter.ShelterManager _shelterManager;

        /// <summary>No wrecks inside tent protection or Threat=Safe zones.</summary>
        private bool IsSafePosition(Core.WorldPosition pos)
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
    }
}
