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
        public const string EmptyJerryCanId = "EmptyJerryCan";
        public const string WeaponPetrolCanId = "WEAPON_PETROLCAN";
        public const string AmmoPetrolCanId = "AMMO:WEAPON_PETROLCAN";
        public const string BottleId = "EmptyBottle";
        public const string LockpickId = "Lockpick";

        private const float ScanRadius = 150f;
        private const long DrainIntervalMs = 1000;
        private const long PumpScanIntervalMs = 250;

        private readonly GameContext _context;
        private FuelConfig _config = new FuelConfig();
        private UI.MenuTheme _theme = UI.MenuTheme.Default();
        private Model[] _pumpModels = Array.Empty<Model>();
        private readonly Dictionary<string, double> _pumpReserves = new Dictionary<string, double>(StringComparer.Ordinal);
        private readonly HashSet<int> _emptyWarned = new HashSet<int>();
        private readonly HashSet<int> _lowWarned = new HashSet<int>();
        private readonly HashSet<int> _alarmFired = new HashSet<int>();
        private long _lastDrainMs;
        private long _lastPruneMs;
        private long _lastPumpScanMs;
        private string _pumpPrompt;

        private NoiseManager _noise;
        private AbandonedVehicles _abandoned;

        public VehicleFuelManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _theme = UI.MenuTheme.FromConfig(cfg);
            _pumpModels = new Model[GasPumpPolicy.PumpModelNames.Length];
            for (int i = 0; i < GasPumpPolicy.PumpModelNames.Length; i++)
                _pumpModels[i] = new Model(GasPumpPolicy.PumpModelNames[i]);
            _config = new FuelConfig
            {
                Enabled = cfg.GetBool("Fuel", "Enabled", true),
                TankCapacity = Math.Max(10.0, cfg.GetDouble("Fuel", "TankCapacity", 100.0)),
                DrainIdlePerSec = Math.Max(0.0, cfg.GetDouble("Fuel", "DrainIdlePerSec", 0.008)),
                DrainPerMps = Math.Max(0.0, cfg.GetDouble("Fuel", "DrainPerMps", 0.0014)),
                MultCar = Math.Max(0.0, cfg.GetDouble("Fuel", "MultCar", 1.0)),
                MultMoto = Math.Max(0.0, cfg.GetDouble("Fuel", "MultMoto", 0.55)),
                MultTruck = Math.Max(0.0, cfg.GetDouble("Fuel", "MultTruck", 1.25)),
                MultOffroad = Math.Max(0.0, cfg.GetDouble("Fuel", "MultOffroad", 1.05)),
                MultHeli = Math.Max(0.0, cfg.GetDouble("Fuel", "MultHeli", 1.6)),
                MultPlane = Math.Max(0.0, cfg.GetDouble("Fuel", "MultPlane", 1.4)),
                MultBoat = Math.Max(0.0, cfg.GetDouble("Fuel", "MultBoat", 1.2)),
                LowWarnPct = Math.Max(1.0, Math.Min(90.0, cfg.GetDouble("Fuel", "LowWarnPct", 20.0))),
                JerryCanLiters = Math.Max(1.0, cfg.GetDouble("Fuel", "JerryCanLiters", 35.0)),
                SiphonUnits = Math.Max(1.0, cfg.GetDouble("Fuel", "SiphonUnits", 15.0)),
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

            bool inVehicle = false;
            try
            {
                inVehicle = player.IsInVehicle();
                if (inVehicle)
                {
                    _pumpPrompt = null;
                    var current = player.CurrentVehicle;
                    if (current != null && current.Exists() && NeedsFuel(current))
                    {
                        CheckAlarm(current);
                    }
                }
            }
            catch { }

            if (!inVehicle)
            {
                if (Core.GameClock.ElapsedMs(nowMs, _lastPumpScanMs) >= PumpScanIntervalMs)
                {
                    _lastPumpScanMs = nowMs;
                    UpdatePumpPrompt(player);
                }
                if (!string.IsNullOrEmpty(_pumpPrompt))
                {
                    try { UI.MenuChrome.DrawPrompt(_theme, _pumpPrompt, new PointF(640f, 520f), 0.30f); } catch { }
                }
            }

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

            var survival = Survival();
            if (survival == null) return false;

            var veh = NearestFueled(player);

            if (TryFindNearestGasPump(player, out string pumpKey))
            {
                if (TryInteractWithPump(player, survival, pumpKey, veh))
                    return true;
            }

            if (veh == null) return false;

            if (Vehicles.VehicleStorageManager.IsVehicleDestroyed(veh))
            {
                UI.Notify.Show("Veiculo destruido! Nao e possivel abastecer.");
                return true;
            }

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

            if (fuel < _config.TankCapacity - 0.5)
            {
                if (TryRefuelFromPedPetrolCan(player, veh, fuel)) return true;
                if (TryRefuelFromJerryCan(survival, veh, fuel)) return true;
                if (TryRefuelFromInventoryPetrolCan(survival, veh, fuel)) return true;
            }

            if (survival.Inventory.Get(EmptyJerryCanId) > 0 && fuel > 5.0)
            {
                int room = survival.Inventory.MaxPerItem - survival.Inventory.Get(JerryCanId);
                if (room <= 0) { UI.Notify.Show("Sem espaco p/ galao!"); return true; }
                double request = Math.Min(fuel, _config.JerryCanLiters);
                if (request > 0.5)
                {
                    survival.Inventory.Consume(EmptyJerryCanId);
                    try { veh.FuelLevel = (float)FuelPolicy.Clamp(fuel - request, _config); } catch { }
                    survival.Inventory.Add(JerryCanId, 1);
                    UI.Notify.Show($"Sifonado +{request:F0}L p/ galao!");
                    Logger.Info("Siphoned {0:F0} fuel into EmptyJerryCan -> JerryCan.", request);
                    return true;
                }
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
            else if (HasNoFuelContainer(player, survival))
                UI.Notify.Show("Sem galão! Saqueie veículos (E).");
            else UI.Notify.Show("⛽ " + (int)Math.Round(fuel / _config.TankCapacity * 100.0) + "%");
            return true;
        }

        private bool TryRefuelFromPedPetrolCan(Ped player, Vehicle veh, float fuel)
        {
            try
            {
                if (!Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)WeaponHash.PetrolCan, false))
                    return false;
                int pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)WeaponHash.PetrolCan));
                if (pedAmmo <= 0) return false;

                double added = FuelPolicy.PetrolCanTransfer(fuel, pedAmmo, _config, out int unitsConsumed);
                if (added <= 0 || unitsConsumed <= 0) return false;

                int remaining = Math.Max(0, pedAmmo - unitsConsumed);
                Function.Call(Hash.SET_PED_AMMO, player, (uint)WeaponHash.PetrolCan, remaining);
                ApplyAddedFuel(veh, fuel, added);
                int pctLeft = (int)Math.Round(remaining * 100.0 / FuelPolicy.MaxPetrolCanUnits);
                UI.Notify.Show(remaining > 0
                    ? $"+{(int)Math.Round(added)} gasolina! (Galao {pctLeft}%)"
                    : $"+{(int)Math.Round(added)} gasolina! Galao vazio, encha na bomba (X).");
                Logger.Info("Refueled +{0:F0} from ped PetrolCan (ammo {1}->{2}).", added, pedAmmo, remaining);
                return true;
            }
            catch { return false; }
        }

        private bool TryRefuelFromJerryCan(Survival.SurvivalManager survival, Vehicle veh, float fuel)
        {
            if (survival.Inventory.Get(JerryCanId) <= 0) return false;
            double added = FuelPolicy.RefuelAmount(fuel, _config);
            if (added <= 0) { UI.Notify.Show("Tanque cheio!"); return true; }
            if (!survival.Inventory.Consume(JerryCanId)) return false;
            if (survival.Inventory.Get(EmptyJerryCanId) < survival.Inventory.MaxPerItem)
                survival.Inventory.Add(EmptyJerryCanId, 1);
            ApplyAddedFuel(veh, fuel, added);
            UI.Notify.Show("+" + (int)Math.Round(added) + " gasolina! (Galao vazio devolvido)");
            Logger.Info("Refueled +{0:F0} (jerrycan -> empty).", added);
            return true;
        }

        private bool TryRefuelFromInventoryPetrolCan(Survival.SurvivalManager survival, Vehicle veh, float fuel)
        {
            if (survival.Inventory.Get(WeaponPetrolCanId) <= 0) return false;
            int invAmmo = survival.Inventory.Get(AmmoPetrolCanId);
            if (invAmmo > 0)
            {
                double added = FuelPolicy.PetrolCanTransfer(fuel, invAmmo, _config, out int unitsConsumed);
                if (added <= 0 || unitsConsumed <= 0) return false;
                if (!survival.Inventory.Consume(AmmoPetrolCanId, unitsConsumed)) return false;
                int remaining = survival.Inventory.Get(AmmoPetrolCanId);
                if (remaining <= 0)
                {
                    survival.Inventory.Consume(WeaponPetrolCanId, 1);
                    if (survival.Inventory.Get(EmptyJerryCanId) < survival.Inventory.MaxPerItem)
                        survival.Inventory.Add(EmptyJerryCanId, 1);
                }
                ApplyAddedFuel(veh, fuel, added);
                int pctLeft = (int)Math.Round(remaining * 100.0 / FuelPolicy.MaxPetrolCanUnits);
                UI.Notify.Show(remaining > 0
                    ? $"+{(int)Math.Round(added)} gasolina! (Galao {pctLeft}%)"
                    : $"+{(int)Math.Round(added)} gasolina! (Galao esvaziou)");
                Logger.Info("Refueled +{0:F0} from inventory WEAPON_PETROLCAN (ammo left={1}).", added, remaining);
                return true;
            }

            double charge = FuelPolicy.RefuelAmount(fuel, _config);
            if (charge <= 0) { UI.Notify.Show("Tanque cheio!"); return true; }
            if (!survival.Inventory.Consume(WeaponPetrolCanId, 1)) return false;
            if (survival.Inventory.Get(EmptyJerryCanId) < survival.Inventory.MaxPerItem)
                survival.Inventory.Add(EmptyJerryCanId, 1);
            ApplyAddedFuel(veh, fuel, charge);
            UI.Notify.Show("+" + (int)Math.Round(charge) + " gasolina! (Galao vazio devolvido)");
            Logger.Info("Refueled +{0:F0} from standalone inventory WEAPON_PETROLCAN.", charge);
            return true;
        }

        private void ApplyAddedFuel(Vehicle veh, float currentFuel, double added)
        {
            bool wasEmpty = FuelPolicy.IsEmpty(currentFuel);
            try { veh.FuelLevel = (float)FuelPolicy.Clamp(currentFuel + added, _config); } catch { }
            if (wasEmpty)
            {
                try { Function.Call(Hash.SET_VEHICLE_ENGINE_ON, veh, true, true, false); } catch { }
                _emptyWarned.Remove(veh.Handle);
            }
            _lowWarned.Remove(veh.Handle);
        }

        private static bool HasNoFuelContainer(Ped player, Survival.SurvivalManager survival)
        {
            if (survival.Inventory.Get(JerryCanId) > 0 || survival.Inventory.Get(BottleId) > 0
                || survival.Inventory.Get(WeaponPetrolCanId) > 0 || survival.Inventory.Get(EmptyJerryCanId) > 0)
                return false;
            try
            {
                if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)WeaponHash.PetrolCan, false)
                    && Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)WeaponHash.PetrolCan) > 0)
                    return false;
            }
            catch { }
            return true;
        }

        private bool TryFindNearestGasPump(Ped player, out string pumpKey)
        {
            pumpKey = null;
            if (_pumpModels == null || _pumpModels.Length == 0) return false;
            try
            {
                var props = GTA.World.GetNearbyProps(player.Position, GasPumpPolicy.PumpInteractRadius, _pumpModels);
                if (props == null || props.Length == 0) return false;
                Prop best = null;
                float bestDist = float.MaxValue;
                for (int i = 0; i < props.Length; i++)
                {
                    var prop = props[i];
                    if (prop == null || !prop.Exists()) continue;
                    float d = player.Position.DistanceTo(prop.Position);
                    if (d <= GasPumpPolicy.PumpInteractRadius && d < bestDist)
                    {
                        bestDist = d;
                        best = prop;
                    }
                }
                if (best == null) return false;
                var p = best.Position;
                pumpKey = GasPumpPolicy.PumpKey(new WorldPosition(p.X, p.Y, p.Z));
                return true;
            }
            catch { return false; }
        }

        private void UpdatePumpPrompt(Ped player)
        {
            if (TryFindNearestGasPump(player, out string pumpKey))
            {
                double reserve = GasPumpPolicy.GetReserve(_pumpReserves, pumpKey);
                int pct = (int)Math.Round(reserve * 100.0 / GasPumpPolicy.DefaultPumpReserveLiters);
                _pumpPrompt = reserve > 0.5
                    ? $"X Sifonar bomba ({pct}%)"
                    : "Bomba seca";
            }
            else
            {
                _pumpPrompt = null;
            }
        }

        private bool TryInteractWithPump(Ped player, Survival.SurvivalManager survival, string pumpKey, Vehicle nearbyVeh)
        {
            double reserve = GasPumpPolicy.GetReserve(_pumpReserves, pumpKey);
            if (reserve <= 0.5)
            {
                if (nearbyVeh != null) return false;
                UI.Notify.Show("Bomba de combustivel seca!");
                return true;
            }

            if (survival.Inventory.Get(EmptyJerryCanId) > 0)
            {
                if (survival.Inventory.Get(JerryCanId) >= survival.Inventory.MaxPerItem)
                {
                    UI.Notify.Show("Mochila cheia para galao!");
                    return true;
                }
                if (GasPumpPolicy.TryDraw(_pumpReserves, pumpKey, _config.JerryCanLiters, out double drawn, out double rem))
                {
                    survival.Inventory.Consume(EmptyJerryCanId);
                    survival.Inventory.Add(JerryCanId, 1);
                    int pct = (int)Math.Round(rem * 100.0 / GasPumpPolicy.DefaultPumpReserveLiters);
                    UI.Notify.Show($"Galao abastecido na bomba (+{drawn:F0}L)! Bomba {pct}%");
                    Logger.Info("Pump {0} refilled EmptyJerryCan -> JerryCan ({1:F0}L, rem={2:F0}L).", pumpKey, drawn, rem);
                    return true;
                }
            }

            try
            {
                if (Function.Call<bool>(Hash.HAS_PED_GOT_WEAPON, player, (uint)WeaponHash.PetrolCan, false))
                {
                    int pedAmmo = Math.Max(0, Function.Call<int>(Hash.GET_AMMO_IN_PED_WEAPON, player, (uint)WeaponHash.PetrolCan));
                    if (pedAmmo < FuelPolicy.MaxPetrolCanUnits)
                    {
                        double missingLiters = (FuelPolicy.MaxPetrolCanUnits - pedAmmo) / (double)FuelPolicy.PetrolCanUnitsPerLiter;
                        double req = Math.Min(missingLiters, _config.JerryCanLiters);
                        if (GasPumpPolicy.TryDraw(_pumpReserves, pumpKey, req, out double drawn, out double rem))
                        {
                            int addUnits = Math.Max(1, (int)Math.Round(drawn * FuelPolicy.PetrolCanUnitsPerLiter));
                            int nextAmmo = Math.Min(FuelPolicy.MaxPetrolCanUnits, pedAmmo + addUnits);
                            Function.Call(Hash.SET_PED_AMMO, player, (uint)WeaponHash.PetrolCan, nextAmmo);
                            int pct = (int)Math.Round(rem * 100.0 / GasPumpPolicy.DefaultPumpReserveLiters);
                            UI.Notify.Show($"Galao portatil abastecido (+{drawn:F0}L)! Bomba {pct}%");
                            Logger.Info("Pump {0} refilled ped PetrolCan ({1}->{2}).", pumpKey, pedAmmo, nextAmmo);
                            return true;
                        }
                    }
                }
            }
            catch { }

            if (survival.Inventory.Get(WeaponPetrolCanId) > 0)
            {
                int invAmmo = survival.Inventory.Get(AmmoPetrolCanId);
                if (invAmmo < FuelPolicy.MaxPetrolCanUnits)
                {
                    double missingLiters = (FuelPolicy.MaxPetrolCanUnits - invAmmo) / (double)FuelPolicy.PetrolCanUnitsPerLiter;
                    double req = Math.Min(missingLiters, _config.JerryCanLiters);
                    if (GasPumpPolicy.TryDraw(_pumpReserves, pumpKey, req, out double drawn, out double rem))
                    {
                        int addUnits = Math.Max(1, (int)Math.Round(drawn * FuelPolicy.PetrolCanUnitsPerLiter));
                        survival.Inventory.AddWithMaximum(AmmoPetrolCanId, addUnits, FuelPolicy.MaxPetrolCanUnits);
                        int pct = (int)Math.Round(rem * 100.0 / GasPumpPolicy.DefaultPumpReserveLiters);
                        UI.Notify.Show($"Galao abastecido na bomba (+{drawn:F0}L)! Bomba {pct}%");
                        Logger.Info("Pump {0} refilled inventory WEAPON_PETROLCAN.", pumpKey);
                        return true;
                    }
                }
            }

            if (survival.Inventory.Get(BottleId) > 0)
            {
                if (survival.Inventory.Get(JerryCanId) >= survival.Inventory.MaxPerItem)
                {
                    UI.Notify.Show("Mochila cheia para galao!");
                    return true;
                }
                if (GasPumpPolicy.TryDraw(_pumpReserves, pumpKey, _config.SiphonUnits, out double drawn, out double rem))
                {
                    survival.Inventory.Consume(BottleId);
                    survival.Inventory.Add(JerryCanId, 1);
                    int pct = (int)Math.Round(rem * 100.0 / GasPumpPolicy.DefaultPumpReserveLiters);
                    UI.Notify.Show($"Sifonado da bomba: +1 galao! Bomba {pct}%");
                    Logger.Info("Pump {0} siphoned via EmptyBottle ({1:F0}L, rem={2:F0}L).", pumpKey, drawn, rem);
                    return true;
                }
            }

            if (nearbyVeh != null && !Vehicles.VehicleStorageManager.IsVehicleDestroyed(nearbyVeh) && !IsLocked(nearbyVeh))
            {
                float vFuel = 0f;
                try { vFuel = (float)FuelPolicy.Clamp(nearbyVeh.FuelLevel, _config); } catch { }
                if (vFuel < _config.TankCapacity - 0.5)
                {
                    double req = FuelPolicy.RefuelAmount(vFuel, _config);
                    if (GasPumpPolicy.TryDraw(_pumpReserves, pumpKey, req, out double drawn, out double rem))
                    {
                        ApplyAddedFuel(nearbyVeh, vFuel, drawn);
                        int pct = (int)Math.Round(rem * 100.0 / GasPumpPolicy.DefaultPumpReserveLiters);
                        UI.Notify.Show($"+{(int)Math.Round(drawn)} gasolina da bomba! Bomba {pct}%");
                        Logger.Info("Pump {0} refueled vehicle directly (+{1:F0}L).", pumpKey, drawn);
                        return true;
                    }
                }
                return false;
            }

            if (nearbyVeh != null) return false;

            int pumpPct = (int)Math.Round(reserve * 100.0 / GasPumpPolicy.DefaultPumpReserveLiters);
            UI.Notify.Show($"Bomba ({pumpPct}%): use Galao vazio, Galao portatil ou Garrafa vazia!");
            return true;
        }

        private Vehicle NearestFueled(Ped player)
        {
            try
            {
                Vehicle best = null;
                float bestDist = float.MaxValue;
                const float searchRadius = 8.0f;
                foreach (var veh in GTA.World.GetNearbyVehicles(player.Position, searchRadius))
                {
                    try
                    {
                        if (veh == null || !veh.Exists() || veh.IsDead) continue;
                        var vc = Classify(veh);
                        if (!FuelPolicy.NeedsFuel(vc)) continue;
                        float allowed = FuelPolicy.InteractRadiusFor(vc);
                        float d = player.Position.DistanceTo(veh.Position);
                        if (d <= allowed && d < bestDist) { bestDist = d; best = veh; }
                    }
                    catch { }
                }
                return best;
            }
            catch { return null; }
        }

        private static bool IsLocked(Vehicle veh)
        {
            try { return FuelPolicy.IsVehicleLocked((int)veh.LockStatus); } catch { return false; }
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
            _pumpReserves.Clear();
            _pumpPrompt = null;
        }
    }
}
