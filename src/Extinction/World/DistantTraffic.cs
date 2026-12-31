using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World
{
    public sealed class DistantTraffic : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly List<TrafficUnit> _units = new List<TrafficUnit>();
        private readonly Random _rng = new Random();

        private bool _enabled = false;
        private int _targetCount = 3;
        private float _ringMin = 500f;
        private float _ringMax = 1000f;
        private float _despawnDistance = 150f;
        private long _spawnIntervalMs = 45000;
        private long _maxLifetimeMs = 180000;
        private long _lastSpawnMs;
        private string[] _models = { "BLISTA", "PRAIRIE", "SEMINOLE", "DILETTANTE", "TAXI", "MULE" };
        private string[] _drivers = { "A_M_M_HILLBILLY_01", "A_M_M_TRAMP_01", "A_F_M_BUM_01" };

        public DistantTraffic(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.Regular;

        private Logger Logger => _context.Logger;

        private static bool IsOnScreen(Vehicle vehicle)
        {
            try { return vehicle != null && vehicle.Exists() && Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, vehicle); }
            catch { return false; }
        }

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _enabled = cfg.GetBool("DistantTraffic", "Enabled", false);

            // Dead world takes precedence: no distant traffic while the world
            // is being emptied.
            try
            {
                var deadWorld = _context.Services.Resolve<World.ApocalypseProfile>();
                if (deadWorld != null && deadWorld.IsDeadWorldActive)
                {
                    _enabled = false;
                    Logger.Info("Distant traffic disabled: dead world is active.");
                }
            }
            catch { }
            _targetCount = Math.Max(0, cfg.GetInt("DistantTraffic", "Count", 3));
            _ringMin = Math.Max(100f, (float)cfg.GetDouble("DistantTraffic", "RingMin", 500.0));
            _ringMax = Math.Max(_ringMin + 50f, (float)cfg.GetDouble("DistantTraffic", "RingMax", 1000.0));
            _despawnDistance = Math.Max(100f, (float)cfg.GetDouble("DistantTraffic", "DespawnDistance", 150.0));
            _spawnIntervalMs = Math.Max(5000, cfg.GetInt("DistantTraffic", "SpawnIntervalMs", 45000));
            var models = cfg.GetString("DistantTraffic", "Models", null);
            if (!string.IsNullOrEmpty(models))
            {
                var list = new List<string>();
                foreach (var part in models.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var model = part.Trim().ToUpperInvariant();
                    if (!string.IsNullOrEmpty(model)) list.Add(model);
                }
                if (list.Count > 0) _models = list.ToArray();
            }
            Logger.Info("Distant traffic initialized (enabled={0}, target={1}).", _enabled, _targetCount);
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;
            long nowMs = Environment.TickCount;
            var playerPos = ToWorld(player.Position);

            for (int i = _units.Count - 1; i >= 0; i--)
            {
                var unit = _units[i];
                bool gone = false;
                try
                {
                    if (unit.Vehicle == null || !unit.Vehicle.Exists()) gone = true;
                    else if (Core.GameClock.ElapsedMs(nowMs, unit.SpawnMs) > _maxLifetimeMs) gone = true;
                    else if (playerPos.DistanceTo(ToWorld(unit.Vehicle.Position)) < _despawnDistance
                        && !IsOnScreen(unit.Vehicle)) gone = true;
                }
                catch { gone = true; }
                if (gone)
                {
                    try { if (unit.Driver != null && unit.Driver.Exists()) unit.Driver.Delete(); } catch { }
                    try { if (unit.Vehicle != null && unit.Vehicle.Exists()) unit.Vehicle.Delete(); } catch { }
                    _units.RemoveAt(i);
                }
            }

            if (_units.Count >= _targetCount) return;
            if (Core.GameClock.ElapsedMs(nowMs, _lastSpawnMs) < _spawnIntervalMs) return;
            _lastSpawnMs = nowMs;
            SpawnOne(playerPos);
        }

        private void SpawnOne(WorldPosition playerPos)
        {
            WorldPosition? pos = null;
            for (int i = 0; i < 8; i++)
            {
                double angle = _rng.NextDouble() * Math.PI * 2.0;
                float dist = _ringMin + (float)_rng.NextDouble() * (_ringMax - _ringMin);
                float x = playerPos.X + (float)Math.Cos(angle) * dist;
                float y = playerPos.Y + (float)Math.Sin(angle) * dist;
                var ground = Extinction.WorldGeometry.TryGetGround(x, y, playerPos.Z);
                if (ground != null) { pos = ground; break; }
            }
            if (pos == null) return;

            // Snap to the nearest street so cars don't spawn on water,
            // rooftops or slopes where they drive nowhere (hunters pattern).
            try
            {
                var street = GTA.World.GetNextPositionOnStreet(new Vector3(pos.Value.X, pos.Value.Y, pos.Value.Z));
                if (street != Vector3.Zero) pos = ToWorld(street);
            }
            catch { }

            double exitAngle = _rng.NextDouble() * Math.PI * 2.0;
            var dest = new WorldPosition(
                playerPos.X + (float)Math.Cos(exitAngle) * (_ringMax + 200f),
                playerPos.Y + (float)Math.Sin(exitAngle) * (_ringMax + 200f),
                playerPos.Z);
            try
            {
                var vehicleModel = new Model(_models[_rng.Next(_models.Length)]);
                if (!vehicleModel.IsValid) return;
                vehicleModel.Request(2000);
                if (!vehicleModel.IsLoaded) return;
                var veh = GTA.World.CreateVehicle(vehicleModel, new Vector3(pos.Value.X, pos.Value.Y, pos.Value.Z), _rng.Next(360));
                vehicleModel.MarkAsNoLongerNeeded();
                if (veh == null || !veh.Exists()) return;
                var driverModel = new Model(_drivers[_rng.Next(_drivers.Length)]);
                if (!driverModel.IsValid) { try { veh.Delete(); } catch { } return; }
                driverModel.Request(2000);
                if (!driverModel.IsLoaded) { try { veh.Delete(); } catch { } return; }
                var driver = GTA.World.CreatePed(driverModel, new Vector3(pos.Value.X, pos.Value.Y, pos.Value.Z), 0f);
                driverModel.MarkAsNoLongerNeeded();
                if (driver == null || !driver.Exists()) { try { veh.Delete(); } catch { } return; }
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, veh, true, true);
                Function.Call(Hash.SET_ENTITY_AS_MISSION_ENTITY, driver, true, true);
                driver.SetIntoVehicle(veh, VehicleSeat.Driver);
                driver.Task.DriveTo(veh, new Vector3(dest.X, dest.Y, dest.Z), 12f, 5f, DrivingStyle.Normal);
                _units.Add(new TrafficUnit { Vehicle = veh, Driver = driver, SpawnMs = Environment.TickCount });
                Logger.Debug("Distant traffic spawned ({0} units).", _units.Count);
            }
            catch (Exception ex) { Logger.Debug("Distant traffic spawn failed: {0}", ex.Message); }
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        /// <summary>Libera um veículo (e seu motorista, se não for o player) da gestão de despawn.</summary>
        public void ReleaseVehicle(Vehicle veh)
        {
            if (veh == null) return;
            int handle = veh.Handle;
            for (int i = _units.Count - 1; i >= 0; i--)
            {
                var unit = _units[i];
                if (unit.Vehicle != null && unit.Vehicle.Handle == handle)
                {
                    if (unit.Driver != null && unit.Driver.Exists() && unit.Driver.Handle != Game.Player?.Character?.Handle)
                    {
                        try { unit.Driver.Delete(); } catch { }
                    }
                    _units.RemoveAt(i);
                    Logger.Debug("Distant traffic vehicle {0} released from despawn management.", handle);
                    return;
                }
            }
        }

        public void Shutdown()
        {
            foreach (var unit in _units)
            {
                try { if (unit.Driver != null && unit.Driver.Exists()) unit.Driver.Delete(); } catch { }
                try { if (unit.Vehicle != null && unit.Vehicle.Exists()) unit.Vehicle.Delete(); } catch { }
            }
            _units.Clear();
            Logger.Debug("Distant traffic shut down.");
        }

        private sealed class TrafficUnit
        {
            public Vehicle Vehicle;
            public Ped Driver;
            public long SpawnMs;
        }
    }
}
