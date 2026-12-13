using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Noise;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace Extinction.World
{
    /// <summary>
    /// Gasoline adapter: drains fuel from every fueled vehicle around the
    /// player, kills the engine at 0 (hardcore), warns at low fuel, draws a
    /// small gauge while driving and handles the X key (refuel with a
    /// jerrycan, siphon with an empty bottle, lockpick a locked wreck).
    /// Heavy work (world scan + drain) runs throttled at ~1s; only the
    /// one-line gauge draws every frame. Best-effort throughout: a native
    /// failure never breaks the tick.
    /// </summary>
    public sealed class VehicleFuelManager : IGameSystem, IFrequencyTickable
    {
        public const string JerryCanId = "JerryCan";
        public const string BottleId = "EmptyBottle";
        public const string LockpickId = "Lockpick";

        private const float InteractRadius = 4f;
        private const float ScanRadius = 150f;
        private const long DrainIntervalMs = 1000;

        private readonly GameContext _context;
        private FuelConfig _config = new FuelConfig();
        private readonly HashSet<int> _emptyWarned = new HashSet<int>();
        private readonly HashSet<int> _lowWarned = new HashSet<int>();
        private readonly HashSet<int> _alarmFired = new HashSet<int>();
        private long _lastDrainMs;
        private long _lastPruneMs;

        private NoiseManager _noise;
        private AbandonedVehicles _abandoned;

        public VehicleFuelManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _config = new FuelConfig
            {
                Enabled = cfg.GetBool("Fuel", "Enabled", true),
                TankCapacity = Math.Max(10.0, cfg.GetDouble("Fuel", "TankCapacity", 100.0)),
                DrainIdlePerSec = Math.Max(0.0, cfg.GetDouble("Fuel", "DrainIdlePerSec", 0.03)),
                DrainPerMps = Math.Max(0.0, cfg.GetDouble("Fuel", "DrainPerMps", 0.005)),
                MultCar = Math.Max(0.0, cfg.GetDouble("Fuel", "MultCar", 1.0)),
                MultMoto = Math.Max(0.0, cfg.GetDouble("Fuel", "MultMoto", 0.6)),
                MultTruck = Math.Max(0.0, cfg.GetDouble("Fuel", "MultTruck", 1.4)),
                MultOffroad = Math.Max(0.0, cfg.GetDouble("Fuel", "MultOffroad", 1.1)),
                MultHeli = Math.Max(0.0, cfg.GetDouble("Fuel", "MultHeli", 2.5)),
                MultPlane = Math.Max(0.0, cfg.GetDouble("Fuel", "MultPlane", 2.0)),
                MultBoat = Math.Max(0.0, cfg.GetDouble("Fuel", "MultBoat", 1.5)),
                LowWarnPct = Math.Max(1.0, Math.Min(90.0, cfg.GetDouble("Fuel", "LowWarnPct", 20.0))),
                JerryCanLiters = Math.Max(1.0, cfg.GetDouble("Fuel", "JerryCanLiters", 25.0)),
                SiphonUnits = Math.Max(1.0, cfg.GetDouble("Fuel", "SiphonUnits", 10.0)),
                UnlockChance = Math.Max(0.0, Math.Min(1.0, cfg.GetDouble("Fuel", "UnlockChance", 0.6))),
                AlarmNoiseRadius = Math.Max(0.0, cfg.GetDouble("Fuel", "AlarmNoiseRadius", 80.0))
            };
            Logger.Info("Fuel system initialized (enabled={0}, idle={1:F3}/s, perMps={2:F4}).",
                _config.Enabled, _config.DrainIdlePerSec, _config.DrainPerMps);
        }

        public void Tick()
        {
            if (!_config.Enabled) return;
            var player = GamePlayer.TryGetPed(Logger);
            if (player == null || !player.Exists() || player.IsDead) return;
            long nowMs = Environment.TickCount;

            try
            {
                if (player.IsInVehicle())
                {
                    var current = player.CurrentVehicle;
                    if (current != null && current.Exists() && NeedsFuel(current))
                    {
                        CheckAlarm(current);
                    }
                }
            }
            catch { }

            if (Core.GameClock.ElapsedMs(nowMs, _lastDrainMs) < DrainIntervalMs) return;
            long dtMs = _lastDrainMs == 0 ? DrainIntervalMs : Core.GameClock.ElapsedMs(nowMs, _lastDrainMs);
            _lastDrainMs = nowMs;
            double dtSec = Math.Max(0.2, Math.Min(5.0, dtMs / 1000.0));

            if (Core.GameClock.ElapsedMs(nowMs, _lastPruneMs) > 10000) { _lastPruneMs = nowMs; Prune(player); }
            DrainNearby(player, dtSec);
        }

        private void DrainNearby(Ped player, double dtSec)
        {
            try
            {
                var seen = new HashSet<int>();
                foreach (var veh in GTA.World.GetNearbyVehicles(player.Position, ScanRadius))
                {
                    try
                    {
                        if (veh == null || !veh.Exists() || veh.IsDead) continue;
                        if (!NeedsFuel(veh)) continue;
                        seen.Add(veh.Handle);
                        float speed = 0f;
                        bool engineOn = false;
                        try { speed = veh.Speed; engineOn = veh.IsEngineRunning; } catch { }
                        if (!engineOn && speed < 0.5f) continue;
                        var vc = Classify(veh);
                        double drain = FuelPolicy.DrainPerSec(speed, vc, _config) * dtSec;
                        if (drain <= 0) continue;
                        float fuel = 0f;
                        try { fuel = veh.FuelLevel; } catch { continue; }
                        fuel = (float)FuelPolicy.Clamp(fuel - drain, _config);
                        try { veh.FuelLevel = fuel; } catch { }
                        if (FuelPolicy.IsEmpty(fuel))
                        {
                            try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, veh, false, true, false); } catch { }
                            if (_emptyWarned.Add(veh.Handle))
                            {
                                UI.Notify.Show("Sem gasolina! Motor morto.");
                                Logger.Info("Vehicle out of fuel (engine killed).");
                            }
                        }
                        else if (FuelPolicy.IsLow(fuel, _config))
                        {
                            if (_lowWarned.Add(veh.Handle)) UI.Notify.Show("Combustível baixo!");
                        }
                        else
                        {
                            _lowWarned.Remove(veh.Handle);
                            _emptyWarned.Remove(veh.Handle);
                        }
                    }
                    catch { }
                }
            }
            catch (Exception ex) { Logger.Debug("Fuel drain failed: {0}", ex.Message); }
        }

        private void CheckAlarm(Vehicle current)
        {
            try
            {
                if (_abandoned == null) _abandoned = _context.Services.Resolve<AbandonedVehicles>();
                if (_abandoned == null || !_abandoned.IsAlarmed(current.Handle)) return;
                if (!_alarmFired.Add(current.Handle)) return;
                try { Function.Call(Hash.SET_VEHICLE_ALARM, current, true); } catch { }
                _abandoned.DisarmAlarm(current.Handle);
                try
                {
                    if (_noise == null) _noise = _context.Services.Resolve<NoiseManager>();
                    var p = current.Position;
                    _noise?.Emit(NoiseType.Gunshot, new WorldPosition(p.X, p.Y, p.Z), (float)_config.AlarmNoiseRadius);
                }
                catch { }
                UI.Notify.Show("Alarme disparou! Corra!");
                Logger.Info("Car alarm triggered (noise emitted).");
            }
            catch { }
        }

        private void Prune(Ped player)
        {
            try
            {
                var nearby = new HashSet<int>();
                foreach (var veh in GTA.World.GetNearbyVehicles(player.Position, ScanRadius))
                {
                    try { if (veh != null && veh.Exists()) nearby.Add(veh.Handle); } catch { }
                }
                _emptyWarned.RemoveWhere(h => !nearby.Contains(h));
                _lowWarned.RemoveWhere(h => !nearby.Contains(h));
                _alarmFired.RemoveWhere(h => !nearby.Contains(h));
            }
            catch { }
        }

        /// <summary>
        /// Current fuel fraction of the player's vehicle (0..1) for HUDs.
        /// Returns false on foot, in a fuel-free vehicle, or with fuel off.
        /// </summary>
        public bool TryGetPlayerFuel(out double fraction)
        {
            fraction = 0.0;
            if (!_config.Enabled) return false;
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || !player.IsInVehicle()) return false;
                var current = player.CurrentVehicle;
                if (current == null || !current.Exists() || !NeedsFuel(current)) return false;
                fraction = FuelPolicy.Clamp(current.FuelLevel, _config) / _config.TankCapacity;
                if (fraction < 0.0) fraction = 0.0;
                if (fraction > 1.0) fraction = 1.0;
                return true;
            }
            catch { fraction = 0.0; return false; }
        }

        /// <summary>
        /// X-key interaction on foot near a vehicle: unlock (lockpick),
        /// refuel (jerrycan) or siphon (empty bottle). Returns true when the
        /// key press was consumed.
        /// </summary>
        public bool TryFuelInteract()
        {
            if (!_config.Enabled) return false;
            var player = GamePlayer.TryGetPed(Logger);
            if (player == null || !player.Exists() || player.IsDead) return false;
            try { if (player.IsInVehicle()) return false; } catch { return false; }
            var veh = NearestFueled(player);
            if (veh == null) return false;

            var survival = Survival();
            if (survival == null) return false;

            if (IsLocked(veh))
            {
                if (survival.Inventory.Get(LockpickId) <= 0)
                {
                    UI.Notify.Show("Trancado! Precisa de gazua (X).");
                    return true;
                }
                if (FuelPolicy.UnlockSuccess(new Random().NextDouble(), _config.UnlockChance))
                {
                    survival.Inventory.Consume(LockpickId);
                    try { veh.LockStatus = VehicleLockStatus.Unlocked; } catch { }
                    UI.Notify.Show("Destrancado!");
                    Logger.Info("Vehicle unlocked with lockpick.");
                }
                else
                {
                    UI.Notify.Show("Gazua falhou! Tente de novo.");
                    Logger.Info("Lockpick attempt failed.");
                }
                return true;
            }

            float fuel = 0f;
            try { fuel = (float)FuelPolicy.Clamp(veh.FuelLevel, _config); } catch { return false; }

            if (survival.Inventory.Get(JerryCanId) > 0 && fuel < _config.TankCapacity - 0.5)
            {
                double added = FuelPolicy.RefuelAmount(fuel, _config);
                if (added <= 0) { UI.Notify.Show("Tanque cheio!"); return true; }
                survival.Inventory.Consume(JerryCanId);
                bool wasEmpty = FuelPolicy.IsEmpty(fuel);
                try { veh.FuelLevel = (float)FuelPolicy.Clamp(fuel + added, _config); } catch { }
                if (wasEmpty)
                {
                    try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, veh, true, true, false); } catch { }
                    _emptyWarned.Remove(veh.Handle);
                }
                _lowWarned.Remove(veh.Handle);
                UI.Notify.Show("+" + (int)Math.Round(added) + " gasolina!");
                Logger.Info("Refueled +{0:F0} (jerrycan).", added);
                return true;
            }

            if (survival.Inventory.Get(BottleId) > 0 && fuel > 1.0)
            {
                double taken = FuelPolicy.SiphonAmount(fuel, _config);
                if (taken <= 0) { UI.Notify.Show("Sem combustível p/ sifonar!"); return true; }
                int room = survival.Inventory.MaxPerItem - survival.Inventory.Get(JerryCanId);
                if (room <= 0) { UI.Notify.Show("Sem espaço p/ galão!"); return true; }
                survival.Inventory.Consume(BottleId);
                try { veh.FuelLevel = (float)FuelPolicy.Clamp(fuel - taken, _config); } catch { }
                survival.Inventory.Add(JerryCanId, 1);
                UI.Notify.Show("Sifonado: +1 galão!");
                Logger.Info("Siphoned {0:F0} fuel into a jerrycan.", taken);
                return true;
            }

            if (fuel >= _config.TankCapacity - 0.5) UI.Notify.Show("Tanque cheio! ⛽");
            else if (survival.Inventory.Get(JerryCanId) <= 0 && survival.Inventory.Get(BottleId) <= 0)
                UI.Notify.Show("Sem galão! Saqueie veículos (E).");
            else UI.Notify.Show("⛽ " + (int)Math.Round(fuel / _config.TankCapacity * 100.0) + "%");
            return true;
        }

        private Vehicle NearestFueled(Ped player)
        {
            try
            {
                Vehicle best = null;
                float bestDist = InteractRadius;
                foreach (var veh in GTA.World.GetNearbyVehicles(player.Position, InteractRadius))
                {
                    try
                    {
                        if (veh == null || !veh.Exists() || !NeedsFuel(veh)) continue;
                        float d = player.Position.DistanceTo(veh.Position);
                        if (d < bestDist) { bestDist = d; best = veh; }
                    }
                    catch { }
                }
                return best;
            }
            catch { return null; }
        }

        private static bool IsLocked(Vehicle veh)
        {
            try { return veh.LockStatus != VehicleLockStatus.Unlocked; } catch { return false; }
        }

        private Survival.SurvivalManager Survival()
        {
            try { return _context.Services.Resolve<Survival.SurvivalManager>(); } catch { return null; }
        }

        /// <summary>Maps a live GTA vehicle onto a fuel bucket (string-based
        /// class check so new SHVDN enum members can never break the build).</summary>
        public static FuelVehicleClass Classify(Vehicle veh)
        {
            VehicleType type;
            try { type = veh.Type; } catch { return FuelVehicleClass.Car; }
            switch (type)
            {
                case VehicleType.Bicycle:
                    return FuelVehicleClass.Unfueled;
                case VehicleType.Motorcycle:
                case VehicleType.QuadBike:
                case VehicleType.AmphibiousQuadBike:
                    return FuelVehicleClass.Moto;
                case VehicleType.Boat:
                case VehicleType.Submarine:
                case VehicleType.SubmarineCar:
                    return FuelVehicleClass.Boat;
                case VehicleType.Plane:
                case VehicleType.Blimp:
                case VehicleType.Autogyro:
                    return FuelVehicleClass.Plane;
                case VehicleType.Helicopter:
                    return FuelVehicleClass.Heli;
                default:
                    break;
            }
            try
            {
                string cls = veh.ClassType.ToString().ToLowerInvariant();
                if (cls.Contains("offroad") || cls.Contains("off_road")) return FuelVehicleClass.Offroad;
                if (cls.Contains("commercial") || cls.Contains("industrial")
                    || cls.Contains("utility") || cls.Contains("van")) return FuelVehicleClass.Truck;
            }
            catch { }
            return FuelVehicleClass.Car;
        }

        private static bool NeedsFuel(Vehicle veh)
        {
            try { return FuelPolicy.NeedsFuel(Classify(veh)); } catch { return true; }
        }

        public void Shutdown()
        {
            _emptyWarned.Clear();
            _lowWarned.Clear();
            _alarmFired.Clear();
        }
    }
}
