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
        private readonly Dictionary<int, string> _vehicleCategory = new Dictionary<int, string>();
        private readonly Dictionary<string, AbandonedCategory> _categories = new Dictionary<string, AbandonedCategory>(StringComparer.OrdinalIgnoreCase);
        private readonly List<FixedSpot> _spots = new List<FixedSpot>();
        private readonly HashSet<int> _alarmed = new HashSet<int>();
        private readonly Random _rng = new Random();

        private bool _enabled = true;
        private int _targetCount = 6;
        private float _ringMin = 60f;
        private float _ringMax = 120f;
        private float _despawnDistance = 500f;
        private float _spotSpawnDistance = 800f;
        private long _spawnIntervalMs = 10000;
        private double _wreckedChance = 0.0;
        private long _lastSpawnMs;

        public AbandonedVehicles(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        public int ActiveCount => _vehicles.Count;

        private Logger Logger => _context.Logger;

        /// <summary>True while the vehicle's alarm is still armed (fires once on enter).</summary>
        public bool IsAlarmed(int handle)
        {
            return _alarmed.Contains(handle);
        }

        public void DisarmAlarm(int handle)
        {
            _alarmed.Remove(handle);
        }

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _enabled = cfg.GetBool("Abandoned", "Enabled", true);

            // Dead world takes precedence: no abandoned cars (and no skater
            // drivers) while the world is being emptied.
            try
            {
                var deadWorld = _context.Services.Resolve<World.ApocalypseProfile>();
                if (deadWorld != null && deadWorld.IsDeadWorldActive)
                {
                    _enabled = false;
                    Logger.Info("Abandoned vehicles disabled: dead world is active.");
                }
            }
            catch { }
            _targetCount = Math.Max(0, cfg.GetInt("Abandoned", "Count", 6));
            _ringMin = Math.Max(20f, (float)cfg.GetDouble("Abandoned", "RingMin", 60.0));
            _ringMax = Math.Max(_ringMin + 10f, (float)cfg.GetDouble("Abandoned", "RingMax", 120.0));
            _despawnDistance = Math.Max(100f, (float)cfg.GetDouble("Abandoned", "DespawnDistance", 500.0));
            _spotSpawnDistance = Math.Max(200f, (float)cfg.GetDouble("Abandoned", "SpotSpawnDistance", 800.0));
            _spawnIntervalMs = Math.Max(2000, cfg.GetInt("Abandoned", "SpawnIntervalMs", 10000));
            _wreckedChance = Math.Max(0.0, Math.Min(1.0, cfg.GetDouble("Abandoned", "WreckedChance", 0.0)));

            _categories.Clear();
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
                var kind = GarageVehicleKind.Land;
                var kindRaw = cfg.GetString(section, "Kind", "Land");
                if (!GaragePolicy.TryParseKind(kindRaw, out kind)) kind = GarageVehicleKind.Land;
                _categories[name] = new AbandonedCategory
                {
                    Name = name,
                    Models = list,
                    Weight = Math.Max(0, cfg.GetDouble(section, "Chance", 1.0)),
                    Kind = kind,
                    FuelMin = Math.Max(0, cfg.GetDouble(section, "FuelMin", 5.0)),
                    FuelMax = Math.Max(0, cfg.GetDouble(section, "FuelMax", 60.0)),
                    LockedChance = Math.Max(0, Math.Min(1, cfg.GetDouble(section, "LockedChance", 0.0))),
                    AlarmChance = Math.Max(0, Math.Min(1, cfg.GetDouble(section, "AlarmChance", 0.0))),
                    MaxActive = cfg.GetInt(section, "MaxActive", -1)
                };
            }
            if (_categories.Count == 0)
            {
                _categories["Popular"] = new AbandonedCategory
                {
                    Name = "Popular",
                    Models = new List<string> { "BLISTA", "PRAIRIE", "SEMINOLE", "DILETTANTE" },
                    Weight = 1.0
                };
            }

            _spots.Clear();
            foreach (var section in cfg.GetSectionNames())
            {
                GarageVehicleKind kind;
                string prefix;
                if (section.StartsWith("Helipad.", StringComparison.OrdinalIgnoreCase))
                {
                    kind = GarageVehicleKind.Air;
                    prefix = "Helipad.";
                }
                else if (section.StartsWith("Marina.", StringComparison.OrdinalIgnoreCase))
                {
                    kind = GarageVehicleKind.Water;
                    prefix = "Marina.";
                }
                else continue;
                var name = section.Substring(prefix.Length).Trim();
                if (string.IsNullOrEmpty(name)) continue;
                var posRaw = cfg.GetString(section, "Pos", cfg.GetString(section, "Center", null));
                if (string.IsNullOrEmpty(posRaw)
                    || !Zones.ZonePolicy.TryParseCenter(posRaw, out var pos)) continue;
                var models = new List<string>();
                foreach (var part in cfg.GetString(section, "Models", string.Empty)
                    .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var model = part.Trim().ToUpperInvariant();
                    if (!string.IsNullOrEmpty(model)) models.Add(model);
                }
                _spots.Add(new FixedSpot
                {
                    Name = section,
                    Pos = pos,
                    Radius = Math.Max(3f, (float)cfg.GetDouble(section, "Radius", 8.0)),
                    Models = models,
                    Kind = kind,
                    Heading = (float)cfg.GetDouble(section, "Heading", -1.0)
                });
            }
            Logger.Info("Abandoned vehicles initialized (enabled={0}, target={1}, categories={2}, spots={3}).",
                _enabled, _targetCount, _categories.Count, _spots.Count);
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
                        try
                        {
                            if (veh != null && veh.Exists())
                            {
                                _alarmed.Remove(veh.Handle);
                                _vehicleCategory.Remove(veh.Handle);
                                veh.Delete();
                            }
                        }
                        catch { }
                        _vehicles.RemoveAt(i);
                    }
                }
                catch { }
            }
            foreach (var spot in _spots)
            {
                try
                {
                    if (spot.LiveHandle < 0) continue;
                    var veh = Entity.FromHandle(spot.LiveHandle) as Vehicle;
                    if (veh == null || !veh.Exists()) spot.LiveHandle = -1;
                }
                catch { spot.LiveHandle = -1; }
            }

            if (_vehicles.Count >= _targetCount) return;
            if (Core.GameClock.ElapsedMs(nowMs, _lastSpawnMs) < _spawnIntervalMs) return;
            _lastSpawnMs = nowMs;
            SpawnOne(playerPos);
        }

        private void SpawnOne(WorldPosition playerPos)
        {
            var category = PickCategory();
            if (category == null) return;
            string modelName = category.Models[_rng.Next(category.Models.Count)];
            if (category.Kind == GarageVehicleKind.Air || category.Kind == GarageVehicleKind.Water)
            {
                SpawnAtFixedSpot(category, modelName, playerPos);
                return;
            }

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
            CreateVehicle(category, modelName, pos.Value, _rng.Next(360), null);
        }

        private void SpawnAtFixedSpot(AbandonedCategory category, string modelName, WorldPosition playerPos)
        {
            var options = new List<FixedSpot>();
            foreach (var spot in _spots)
            {
                if (spot.Kind != category.Kind || spot.LiveHandle >= 0) continue;
                double dx = spot.Pos.X - playerPos.X, dy = spot.Pos.Y - playerPos.Y;
                if (dx * dx + dy * dy > _spotSpawnDistance * _spotSpawnDistance) continue;
                if (IsSafePosition(spot.Pos)) continue;
                if (spot.Models.Count > 0 && !spot.Models.Contains(modelName)) continue;
                options.Add(spot);
            }
            if (options.Count == 0) return;
            var chosen = options[_rng.Next(options.Count)];
            WorldPosition pos;
            if (chosen.Kind == GarageVehicleKind.Water)
            {
                pos = chosen.Pos;
            }
            else
            {
                pos = Extinction.WorldGeometry.TryGetOpenLanding(chosen.Pos.X, chosen.Pos.Y, chosen.Pos.Z + 2f);
            }
            float heading = chosen.Heading >= 0 ? chosen.Heading : _rng.Next(360);
            var veh = CreateVehicle(category, modelName, pos, heading, chosen);
            if (veh != null) chosen.LiveHandle = veh.Handle;
        }

        private Vehicle CreateVehicle(AbandonedCategory category, string modelName, WorldPosition pos, float heading, FixedSpot spot)
        {
            try
            {
                var model = new Model(modelName);
                if (!model.IsValid) return null;
                model.Request(2000);
                if (!model.IsLoaded) return null;
                var veh = GTA.World.CreateVehicle(model, new Vector3(pos.X, pos.Y, pos.Z), heading);
                model.MarkAsNoLongerNeeded();
                if (veh == null || !veh.Exists()) return null;
                // Placa determinística para spots fixos: sem isso, o GTA gera
                // uma placa aleatória a cada sessão e o inventário persistente
                // do veículo não é reencontrado após reloadscripts.
                if (spot != null)
                {
                    try
                    {
                        var seed = spot.Name ?? modelName;
                        uint h = 2166136261;
                        foreach (char c in seed)
                        {
                            h ^= (uint)char.ToUpperInvariant(c);
                            h *= 16777619;
                        }
                        Function.Call(Hash.SET_VEHICLE_NUMBER_PLATE_TEXT, veh,
                            "EXT" + (h % 100000u).ToString("D5"));
                    }
                    catch { }
                }
                bool isWreck = _rng.NextDouble() < _wreckedChance;
                veh.EngineHealth = isWreck ? 0f : 200f + (float)_rng.NextDouble() * 400f;
                veh.BodyHealth = isWreck ? 100f + (float)_rng.NextDouble() * 300f : 200f + (float)_rng.NextDouble() * 400f;
                try
                {
                    double fuel = FuelPolicy.RollInitialFuel(_rng.NextDouble(),
                        Math.Min(category.FuelMin, category.FuelMax),
                        Math.Max(category.FuelMin, category.FuelMax));
                    veh.FuelLevel = isWreck ? 0f : (float)Math.Max(0, Math.Min(100.0, fuel));
                }
                catch { }
                if (!isWreck)
                {
                    try
                    {
                        if (_rng.NextDouble() < category.LockedChance)
                            veh.LockStatus = VehicleLockStatus.CannotEnter;
                    }
                    catch { }
                    try
                    {
                        if (_rng.NextDouble() < category.AlarmChance)
                            _alarmed.Add(veh.Handle);
                    }
                    catch { }
                }
                // Wreck: broken windows, random door open, no driver, no lock/alarm.
                if (isWreck)
                {
                    try
                    {
                        SmashRandomWindow(veh);
                        if (_rng.NextDouble() < 0.5) SmashRandomWindow(veh);
                        if (_rng.NextDouble() < 0.2) OpenRandomDoor(veh);
                    }
                    catch { }
                }
                else
                {
                    // Adicionar motorista ao veículo para evitar veículos "fantasma" sem ped
                    try
                    {
                        var pedModel = new Model("a_m_y_skater_01");
                        pedModel.Request(1000);
                        if (pedModel.IsLoaded)
                        {
                            var ped = Function.Call<Ped>(Hash.CREATE_PED, pedModel.Hash,
                                veh.Position.X, veh.Position.Y, veh.Position.Z, veh.Heading, true, false);
                            if (ped != null && ped.Exists())
                            {
                                Function.Call(Hash.SET_PED_INTO_VEHICLE, ped, veh, -1); // Assento do motorista
                                Function.Call(Hash.SET_PED_AS_NO_LONGER_NEEDED, ped);
                            }
                        }
                        pedModel.MarkAsNoLongerNeeded();
                    }
                    catch (Exception ex)
                    {
                        Logger.Debug("Could not create ped driver for vehicle: {0}", ex.Message);
                    }
                }

                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true);
                _vehicles.Add(veh);
                _vehicleCategory[veh.Handle] = category.Name;
                if (spot != null) spot.LiveHandle = veh.Handle;
                Logger.Info("Abandoned {0} ({1}) spawned{2}.", modelName, category.Name,
                    spot != null ? " at " + spot.Name : string.Empty);
                return veh;
            }
            catch (Exception ex) { Logger.Debug("Abandoned spawn failed: {0}", ex.Message); return null; }
        }

        private void SmashRandomWindow(Vehicle veh)
        {
            try
            {
                var windows = (VehicleWindowIndex[])Enum.GetValues(typeof(VehicleWindowIndex));
                var window = windows[_rng.Next(windows.Length)];
                veh.Windows[window].Smash();
            }
            catch { }
        }

        private void OpenRandomDoor(Vehicle veh)
        {
            try
            {
                var doors = veh.Doors.ToArray();
                var door = doors[_rng.Next(doors.Length)];
                door.Open(loose: false, instantly: true);
            }
            catch { }
        }

        private AbandonedCategory PickCategory()
        {
            double total = 0;
            foreach (var kv in _categories)
            {
                if (AtCap(kv.Value)) continue;
                total += Math.Max(0, kv.Value.Weight);
            }
            if (total <= 0) return null;
            double target = _rng.NextDouble() * total;
            double acc = 0;
            foreach (var kv in _categories)
            {
                if (AtCap(kv.Value)) continue;
                acc += Math.Max(0, kv.Value.Weight);
                if (target < acc) return kv.Value;
            }
            foreach (var kv in _categories)
            {
                if (!AtCap(kv.Value)) return kv.Value;
            }
            return null;
        }

        private bool AtCap(AbandonedCategory category)
        {
            if (category == null || category.MaxActive < 0) return false;
            int count = 0;
            foreach (var name in _vehicleCategory.Values)
            {
                if (string.Equals(name, category.Name, StringComparison.OrdinalIgnoreCase)
                    && ++count >= category.MaxActive) return true;
            }
            return false;
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        /// <summary>Libera um veículo da gestão de despawn (ex.: quando guardado na garagem).</summary>
        public void ReleaseVehicle(Vehicle veh)
        {
            if (veh == null) return;
            int handle = veh.Handle;
            for (int i = _vehicles.Count - 1; i >= 0; i--)
            {
                if (_vehicles[i] != null && _vehicles[i].Handle == handle)
                {
                    _vehicles.RemoveAt(i);
                    _vehicleCategory.Remove(handle);
                    _alarmed.Remove(handle);
                    foreach (var spot in _spots)
                        if (spot.LiveHandle == handle) spot.LiveHandle = -1;
                    Logger.Debug("Abandoned vehicle {0} released from despawn management.", handle);
                    return;
                }
            }
        }

        public void Shutdown()
        {
            foreach (var veh in _vehicles)
            {
                try { if (veh != null && veh.Exists()) veh.Delete(); } catch { }
            }
            _vehicles.Clear();
            _vehicleCategory.Clear();
            _alarmed.Clear();
            foreach (var spot in _spots) spot.LiveHandle = -1;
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

        private sealed class AbandonedCategory
        {
            public string Name;
            public List<string> Models = new List<string>();
            public double Weight = 1.0;
            public GarageVehicleKind Kind = GarageVehicleKind.Land;
            public double FuelMin = 5.0;
            public double FuelMax = 60.0;
            public double LockedChance;
            public double AlarmChance;
            public int MaxActive = -1;
        }

        private sealed class FixedSpot
        {
            public string Name;
            public Core.WorldPosition Pos;
            public float Radius = 8f;
            public List<string> Models = new List<string>();
            public GarageVehicleKind Kind = GarageVehicleKind.Air;
            public float Heading = -1f;
            public int LiveHandle = -1;
        }
    }
}
