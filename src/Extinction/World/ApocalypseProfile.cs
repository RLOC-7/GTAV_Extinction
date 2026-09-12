using System;
using Extinction.Core;
using Extinction.Zombies.Infection;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.World
{
    public sealed class ApocalypseConfig
    {
        public bool Enabled = true;
        public bool TotalInfection = true;
        public bool DeleteTrafficVehicles = true;
        public bool ClearCops = true;
        public int WantedLevel;
        public float CleanupRadius = 80f;
        public long CleanupIntervalMs = 1000;
    }

    /// <summary>
    /// Owns the dead-world profile: zeroed ambient densities every frame plus
    /// throttled cop/traffic cleanup, with vanilla settings restored on
    /// shutdown. Split out of the infection converter so conversion sweeps
    /// and world suppression evolve independently.
    /// </summary>
    public sealed class ApocalypseProfile : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private ApocalypseConfig _config = new ApocalypseConfig();
        private long _lastCleanupMs;

        public ApocalypseProfile(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsActive => _config.Enabled && _config.TotalInfection;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var config = _context.Configuration;
            _config = new ApocalypseConfig
            {
                Enabled = config.GetBool("Infection", "Enabled", true),
                TotalInfection = config.GetBool("Infection", "TotalInfection", true),
                DeleteTrafficVehicles = config.GetBool("Infection", "DeleteTrafficVehicles", true),
                ClearCops = config.GetBool("Infection", "ClearCops", true),
                WantedLevel = Math.Max(0, config.GetInt("Infection", "WantedLevel", 0)),
                CleanupRadius = Math.Max(10f, (float)config.GetDouble("Infection", "CleanupRadius", 80.0)),
                CleanupIntervalMs = Math.Max(250, config.GetInt("Infection", "CleanupIntervalMs", 1000))
            };
            Logger.Info("Apocalypse profile initialized (active={0}).", IsActive);
            if (IsActive)
            {
                SuppressTrains(null);
                SuppressEmergencyDispatch();
            }
        }

        public void Tick()
        {
            if (!IsActive) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;
            long nowMs = Environment.TickCount;
            ApplyWorldSuppression();
            MaybeCleanupWorld(player, nowMs);
        }

        public void Shutdown()
        {
            if (!IsActive) return;
            try
            {
                Function.Call(Hash.SET_MAX_WANTED_LEVEL, 5);
                Function.Call(Hash.SET_CREATE_RANDOM_COPS, true);
                Function.Call(Hash.SET_RANDOM_TRAINS, true);
                foreach (var service in DispatchServices)
                {
                    try { Function.Call(Hash.ENABLE_DISPATCH_SERVICE, service, true); } catch { }
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to restore world settings: {0}", ex.Message);
            }
        }

        /// <summary>Dispatch services whose emergency vehicles must never spawn (police, fire, ambulance...).</summary>
        private static readonly int[] DispatchServices = new int[] { 1, 2, 3, 4, 5, 6, 12 };

        private static bool IsOnScreen(Entity entity)
        {
            try { return entity != null && entity.Exists() && Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, entity); }
            catch { return false; }
        }

        private void ApplyWorldSuppression()
        {
            try
            {
                Function.Call(Hash.SET_PED_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
                Function.Call(Hash.SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
                Function.Call(Hash.SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
                Function.Call(Hash.SET_RANDOM_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
                Function.Call(Hash.SET_PARKED_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
                Game.MaxWantedLevel = _config.WantedLevel;
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to apply world suppression: {0}", ex.Message);
            }
        }

        private void MaybeCleanupWorld(Ped player, long nowMs)
        {
            if (Core.GameClock.ElapsedMs(nowMs, _lastCleanupMs) < _config.CleanupIntervalMs)
            {
                return;
            }

            _lastCleanupMs = nowMs;

            SuppressTrains(player);
            SuppressEmergencyDispatch();

            if (InfectionPolicy.ShouldClearCops(_config.Enabled, _config.TotalInfection, _config.ClearCops))
            {
                ClearCops(player);
            }

            if (_config.DeleteTrafficVehicles)
            {
                ClearTraffic(player);
            }
        }

        /// <summary>
        /// Dead world: no random trains ever, existing ones removed. The old
        /// per-tick SET_TRAIN_SPEED(0) fought the train AI (stop-and-go judder
        /// plus constant horn at obstacles), so it is gone.
        /// </summary>
        private void SuppressTrains(Ped player)
        {
            try
            {
                bool playerOnTrain = false;
                try
                {
                    var veh = player != null && player.Exists() && player.IsInVehicle() ? player.CurrentVehicle : null;
                    playerOnTrain = veh != null && veh.Exists() && veh.ClassType == VehicleClass.Trains;
                }
                catch { }
                if (playerOnTrain) return;
                Function.Call(Hash.SET_RANDOM_TRAINS, false);
                Function.Call(Hash.DELETE_ALL_TRAINS);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to suppress trains: {0}", ex.Message);
            }
        }

        /// <summary>
        /// Blocks police/fire/ambulance dispatch so no sirens answer deaths
        /// in a world without emergency services. Restored on shutdown.
        /// </summary>
        private void SuppressEmergencyDispatch()
        {
            try
            {
                foreach (var service in DispatchServices)
                {
                    try { Function.Call(Hash.ENABLE_DISPATCH_SERVICE, service, false); } catch { }
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to suppress dispatch: {0}", ex.Message);
            }
        }

        private void ClearCops(Ped player)
        {
            try
            {
                Function.Call(Hash.SET_CREATE_RANDOM_COPS, false);

                var p = player.Position;
                Function.Call(Hash.CLEAR_AREA_OF_COPS, p.X, p.Y, p.Z, _config.CleanupRadius, 0);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to clear cops: {0}", ex.Message);
            }
        }

        private void ClearTraffic(Ped player)
        {
            Vehicle[] vehicles;
            try
            {
                vehicles = GTA.World.GetNearbyVehicles(player.Position, _config.CleanupRadius);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to enumerate vehicles for traffic cleanup: {0}", ex.Message);
                return;
            }

            if (vehicles == null || vehicles.Length == 0)
            {
                return;
            }

            var removed = 0;
            foreach (var vehicle in vehicles)
            {
                try
                {
                if (vehicle == null || !vehicle.Exists())
                {
                    continue;
                }

                if (IsOnScreen(vehicle))
                {
                    continue;
                }

                if (vehicle.ClassType == VehicleClass.Trains)
                {
                    continue;
                }

                    var driver = vehicle.Driver;
                    var driverExists = driver != null && driver.Exists();
                    var driverIsPlayer = driverExists && driver.Handle == player.Handle;
                    var driverIsMission = false;
                    if (driverExists)
                    {
                        try
                        {
                            driverIsMission = Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, driver);
                        }
                        catch (Exception)
                        {
                            // Treat as civilian when the check itself fails.
                        }
                    }

                    if (!InfectionPolicy.ShouldDeleteTrafficVehicle(
                        _config.Enabled, _config.TotalInfection, _config.DeleteTrafficVehicles,
                        driverExists, driverIsPlayer, driverIsMission))
                    {
                        continue;
                    }

                    if (vehicle.ClassType == VehicleClass.Planes && !driver.IsDead)
                    {
                        try
                        {
                            driver.Kill();
                        }
                        catch (Exception)
                        {
                            // The vehicle deletion below still removes the wreck.
                        }
                    }

                    vehicle.Delete();
                    removed++;
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to clear traffic vehicle: {0}", ex.Message);
                }
            }

            if (removed > 0)
            {
                Logger.Debug("Total infection cleared {0} traffic vehicle(s).", removed);
            }
        }
    }
}
