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
        /// <summary>Kills ambient generator scripts (traffic, dispatch, shops).</summary>
        public bool KillTrafficScripts = true;
        /// <summary>Comma-separated script names terminated while active.</summary>
        public string TrafficScripts = "traffick_air,traffick_ground,emergencycall,emergencycalllauncher,am_taxi,am_vehicle_spawn,am_vehiclespawn,spawn_activities,shop_controller,shoprobberies,re_shoprobbery,re_atmrobbery,gb_rob_shop,re_prison,am_prison,gb_biker_free_prisoner,re_prisonvanbreak,am_prisonvanbreak,audiotest,freemode,re_prisonerlift,re_lossantosintl,re_armybase,restrictedareas,stripclub,re_gangfight,re_gang_intimidation,re_crashrescue,re_rescuehostage,fm_mission_controller,player_scene_m_shopping,ob_vend1,ob_vend2,clothes_shop_sp,gunclub_shop,hairdo_shop_sp";
        /// <summary>If true, stopped trains stay as wrecks on the tracks.</summary>
        public bool TrainsAsWrecks = true;
        /// <summary>Deletes NPC-piloted aircraft anywhere on the map.</summary>
        public bool AircraftCleanup = true;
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
        private DeadWorldConfig _deadWorld = new DeadWorldConfig();
        private long _lastCleanupMs;

        public ApocalypseProfile(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        /// <summary>True while either infection total-infection or dead-world mode is active.</summary>
        public bool IsActive => _config.Enabled && (_config.TotalInfection || _deadWorld.Enabled);

        /// <summary>True while dead-world mode is active (independent of infection).</summary>
        public bool IsDeadWorldActive => _deadWorld.Enabled;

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
                CleanupIntervalMs = Math.Max(250, config.GetInt("Infection", "CleanupIntervalMs", 1000)),
                KillTrafficScripts = config.GetBool("Infection", "KillTrafficScripts", true),
                TrafficScripts = config.GetString("Infection", "TrafficScripts", new ApocalypseConfig().TrafficScripts),
                TrainsAsWrecks = config.GetBool("Infection", "TrainsAsWrecks", true),
                AircraftCleanup = config.GetBool("Infection", "AircraftCleanup", true)
            };
            _deadWorld = new DeadWorldConfig
            {
                Enabled = config.GetBool("DeadWorld", "Enabled", false),
                GlobalCleanupRadiusM = DeadWorldPolicy.ClampGlobalRadius(
                    (float)config.GetDouble("DeadWorld", "GlobalCleanupRadiusM", 0.0)),
                DeleteOnScreenVehicles = config.GetBool("DeadWorld", "DeleteOnScreenVehicles", false),
                DisableAbandonedVehicles = config.GetBool("DeadWorld", "DisableAbandonedVehicles", true),
                DisableDistantTraffic = config.GetBool("DeadWorld", "DisableDistantTraffic", true),
                DisableAnimalSpawner = config.GetBool("DeadWorld", "DisableAnimalSpawner", true),
                RemoveShockingEvents = config.GetBool("DeadWorld", "RemoveShockingEvents", false)
            };
            _lastCleanupMs = Environment.TickCount;
            Logger.Info("Apocalypse profile initialized (active={0}).", IsActive);
            if (IsActive)
            {
                SuppressTrains(null);
                SuppressEmergencyDispatch();
                PurgeWorld();
            }
        }

        private bool _scriptsKilled;

        public void Tick()
        {
            if (!IsActive) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;
            long nowMs = Environment.TickCount;
            ApplyWorldSuppression();
            if (_deadWorld.RemoveShockingEvents)
            {
                RemoveShockingEvents();
            }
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

            if (_config.KillTrafficScripts)
            {
                KillTrafficScripts();
            }

            if (InfectionPolicy.ShouldClearCops(_config.Enabled, _config.TotalInfection, _config.ClearCops)
                || DeadWorldPolicy.ShouldClearCops(_deadWorld.Enabled, _config.ClearCops))
            {
                ClearCops(player);
            }

            bool deleteTraffic = _config.DeleteTrafficVehicles || _deadWorld.Enabled;
            if (deleteTraffic)
            {
                ClearTraffic(player, deleteTraffic);
            }

            ClearCivilians(player);

            if (_config.AircraftCleanup)
            {
                ClearAircraft(player);
            }
        }

        /// <summary>
        /// Terminates ambient generator scripts (traffic, dispatch, taxis,
        /// shops) at the root so they stop spawning. NOTE: the engine cannot
        /// restart them; they stay dead until the game restarts. Shutdown
        /// restores densities/wanted/dispatch, but not these scripts.
        /// </summary>
        private void KillTrafficScripts()
        {
            try
            {
                var raw = _config.TrafficScripts ?? string.Empty;
                int killed = 0;
                foreach (var part in raw.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var name = part.Trim();
                    if (name.Length == 0) continue;
                    try { Function.Call(Hash.TERMINATE_ALL_SCRIPTS_WITH_THIS_NAME, name); killed++; } catch { }
                }
                if (!_scriptsKilled)
                {
                    _scriptsKilled = true;
                    Logger.Info("Traffic scripts terminated ({0}).", killed);
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to kill traffic scripts: {0}", ex.Message);
            }
        }

        /// <summary>
        /// One-time map-wide purge on load: removes pre-existing driven
        /// traffic and loose civilians the throttled passes would take
        /// minutes to reach. Skips on-screen, mission, player and tracked
        /// entities (our zombies/survivors/followers). Parked wrecks stay.
        /// </summary>
        private void PurgeWorld()
        {
            int peds = 0;
            int vehicles = 0;
            try
            {
                var player = GamePlayer.TryGetPed(_context.Logger);
                int playerHandle = player != null && player.Exists() ? player.Handle : -1;
                Zombies.ZombieManager zombies = null;
                Survivors.SurvivorManager survivors = null;
                try { zombies = _context.Services.Resolve<Zombies.ZombieManager>(); } catch { }
                try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
                Ped[] allPeds = null;
                try { allPeds = GTA.World.GetAllPeds(); } catch { }
                if (allPeds != null)
                {
                    foreach (var ped in allPeds)
                    {
                        try
                        {
                            if (ped == null || !ped.Exists() || ped.IsDead) continue;
                            if (ped.Handle == playerHandle) continue;
                            if (IsOnScreen(ped)) continue;
                            if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped)) continue;
                            try { if (World.AnimalPed.IsAnimal(ped)) continue; } catch { }
                            if (zombies != null && zombies.IsPedConverted(ped)) continue;
                            if (survivors != null && survivors.IsSurvivor(ped.Handle)) continue;
                            try { if (ped.IsInVehicle()) continue; } catch { }
                            ped.Delete();
                            peds++;
                        }
                        catch { }
                    }
                }
                if (_config.DeleteTrafficVehicles)
                {
                    Vehicle[] allVehicles = null;
                    try { allVehicles = GTA.World.GetAllVehicles(); } catch { }
                    if (allVehicles != null)
                    {
                        foreach (var veh in allVehicles)
                        {
                            try
                            {
                                if (veh == null || !veh.Exists()) continue;
                                if (veh.ClassType == VehicleClass.Trains) continue;
                                if (IsOnScreen(veh)) continue;
                                if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, veh)) continue;
                                var driver = veh.Driver;
                                bool hasDriver = driver != null && driver.Exists();
                                if (!hasDriver) continue;
                                if (driver.Handle == playerHandle) continue;
                                try { if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, driver)) continue; } catch { }
                                veh.Delete();
                                vehicles++;
                            }
                            catch { }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("World purge failed: {0}", ex.Message);
            }
            Logger.Info("World purge: {0} peds, {1} driven vehicles removed.", peds, vehicles);
        }

        /// <summary>
        /// Deletes NPC-piloted aircraft anywhere: ambient helis/planes have
        /// no place in a dead world. Mission, player and event aircraft are
        /// preserved, as is anything on screen.
        /// </summary>
        private void ClearAircraft(Ped player)
        {
            Vehicle[] vehicles;
            try
            {
                vehicles = GTA.World.GetAllVehicles();
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to enumerate vehicles for aircraft cleanup: {0}", ex.Message);
                return;
            }

            if (vehicles == null || vehicles.Length == 0)
            {
                return;
            }

            var removed = 0;
            int playerVehHandle = PlayerVehicleHandle(player);
            foreach (var vehicle in vehicles)
            {
                try
                {
                    if (vehicle == null || !vehicle.Exists()) continue;
                    if (vehicle.ClassType != VehicleClass.Helicopters && vehicle.ClassType != VehicleClass.Planes) continue;
                    if (IsOnScreen(vehicle)) continue;
                    bool vehicleIsMission = false;
                    try { vehicleIsMission = Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, vehicle); } catch { }
                    var driver = vehicle.Driver;
                    var driverExists = driver != null && driver.Exists();
                    var driverIsPlayer = driverExists && driver.Handle == player.Handle;
                    var driverIsMission = false;
                    if (driverExists)
                    {
                        try { driverIsMission = Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, driver); } catch { }
                    }
                    if (!InfectionPolicy.ShouldClearAircraft(driverExists, driverIsPlayer, driverIsMission, vehicleIsMission, vehicle.Handle == playerVehHandle)) continue;
                    vehicle.Delete();
                    removed++;
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to clear aircraft: {0}", ex.Message);
                }
            }

            if (removed > 0)
            {
                Logger.Debug("Total infection cleared {0} aircraft.", removed);
            }
        }

        /// <summary>Handle of the vehicle the player is riding, or -1.</summary>
        private static int PlayerVehicleHandle(Ped player)
        {
            try
            {
                var veh = player != null && player.Exists() && player.IsInVehicle() ? player.CurrentVehicle : null;
                if (veh != null && veh.Exists()) return veh.Handle;
            }
            catch { }
            return -1;
        }

        private Zombies.ZombieManager _zombieManager;
        private Survivors.SurvivorManager _survivorManager;

        /// <summary>
        /// Removes loose civilians in the cleanup radius so only zombies,
        /// hostiles, neutral survivors (plus mission, animals, corpses and
        /// the player) remain. Event cars and abandoned wrecks are untouched.
        /// </summary>
        private void ClearCivilians(Ped player)
        {
            Ped[] peds;
            try
            {
                float radius = _config.CleanupRadius;
                if (_deadWorld.Enabled && _deadWorld.GlobalCleanupRadiusM > 0f)
                    radius = _deadWorld.GlobalCleanupRadiusM;
                peds = GTA.World.GetNearbyPeds(player.Position, radius);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to enumerate peds for civilian cleanup: {0}", ex.Message);
                return;
            }

            if (peds == null || peds.Length == 0)
            {
                return;
            }

            try { if (_zombieManager == null) _zombieManager = _context.Services.Resolve<Zombies.ZombieManager>(); } catch { }
            try { if (_survivorManager == null) _survivorManager = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            int playerVehHandle = PlayerVehicleHandle(player);
            var removed = 0;
            foreach (var ped in peds)
            {
                try
                {
                    if (ped == null || !ped.Exists()) continue;
                    if (ped.Handle == player.Handle) continue;
                    bool skipOnScreen = IsOnScreen(ped);
                    if (skipOnScreen && !(_deadWorld.Enabled && _deadWorld.DeleteOnScreenVehicles))
                    {
                        continue;
                    }
                    bool isMission = false;
                    try { isMission = Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped); } catch { }
                    bool isAnimal = false;
                    try { isAnimal = World.AnimalPed.IsAnimal(ped); } catch { }
                    bool isZombie = false;
                    try { isZombie = _zombieManager != null && _zombieManager.IsPedConverted(ped); } catch { }
                    bool isSurvivor = false;
                    try { isSurvivor = _survivorManager != null && _survivorManager.IsSurvivor(ped.Handle); } catch { }
                    bool inPlayerVehicle = false;
                    try
                    {
                        var veh = ped.IsInVehicle() ? ped.CurrentVehicle : null;
                        inPlayerVehicle = veh != null && veh.Exists() && veh.Handle == playerVehHandle;
                    }
                    catch { }
                    bool shouldDelete = _deadWorld.Enabled
                        ? DeadWorldPolicy.ShouldDeletePed(
                            ped.IsDead, ped.Handle == player.Handle, isMission, isAnimal, isZombie, isSurvivor, inPlayerVehicle)
                        : InfectionPolicy.ShouldDeleteLoosePed(
                            ped.IsDead, ped.Handle == player.Handle, isMission, isAnimal, isZombie, isSurvivor, inPlayerVehicle);
                    if (!shouldDelete) continue;
                    ped.Delete();
                    removed++;
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to clear civilian: {0}", ex.Message);
                }
            }

            if (removed > 0)
            {
                Logger.Debug("Total infection cleared {0} loose civilian(s).", removed);
            }
        }

        /// <summary>
        /// Dead world: no random trains; as wreck they are stopped (speed 0)
        /// and kept on the tracks as scenery. The old per-tick
        /// SET_TRAIN_SPEED(0) fought the train AI, so we use the global flag
        /// plus a one-shot stop.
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
                if (_config.TrainsAsWrecks)
                {
                    try
                    {
                        foreach (var veh in GTA.World.GetAllVehicles())
                        {
                            try
                            {
                                if (veh == null || !veh.Exists() || veh.ClassType != VehicleClass.Trains) continue;
                                if (IsOnScreen(veh)) continue;
                                Function.Call((Hash)0xAA0BC91BE0B796E3UL, veh.Handle, 0f);
                            }
                            catch { }
                        }
                    }
                    catch { }
                }
                else
                {
                    Function.Call(Hash.DELETE_ALL_TRAINS);
                }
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
                float radius = _config.CleanupRadius;
                if (_deadWorld.Enabled && _deadWorld.GlobalCleanupRadiusM > 0f)
                    radius = _deadWorld.GlobalCleanupRadiusM;
                Function.Call(Hash.CLEAR_AREA_OF_COPS, p.X, p.Y, p.Z, radius, 0);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to clear cops: {0}", ex.Message);
            }
        }

        /// <summary>Removes shocking events (sirens, screams, accidents, etc.) every frame while active.</summary>
        private void RemoveShockingEvents()
        {
            try
            {
                Function.Call((Hash)0xEAABE8FDFA21274CUL, 1);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to remove shocking events: {0}", ex.Message);
            }
        }

        private void ClearTraffic(Ped player, bool deadWorldMode)
        {
            Vehicle[] vehicles;
            try
            {
                vehicles = GTA.World.GetAllVehicles();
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

            int playerVehHandle = PlayerVehicleHandle(player);
            int nearbyCount = 0;
            try
            {
                var nearby = GTA.World.GetNearbyVehicles(player.Position, _config.CleanupRadius);
                nearbyCount = nearby?.Length ?? 0;
            }
            catch { }
            var removed = 0;
            foreach (var vehicle in vehicles)
            {
                try
                {
                    if (vehicle == null || !vehicle.Exists())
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
                    var vehicleIsMission = false;
                    try
                    {
                        vehicleIsMission = Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, vehicle);
                    }
                    catch (Exception)
                    {
                        // Treat as civilian when the check itself fails.
                    }

                    bool skipOnScreen = IsOnScreen(vehicle);
                    if (skipOnScreen)
                    {
                        if (!deadWorldMode)
                        {
                            continue;
                        }
                        // Modo mundo morto: carros fantasma (sem motorista) nunca ficam na tela.
                        // Se tem motorista NPC e o usuário desativou DeleteOnScreenVehicles, preserva.
                        if (!_deadWorld.DeleteOnScreenVehicles && driverExists && !driverIsPlayer && !driverIsMission)
                        {
                            continue;
                        }
                        // Whitelist: veículos de missão, do jogador ou com motorista de missão ficam.
                        if (vehicleIsMission || vehicle.Handle == playerVehHandle || driverIsMission)
                        {
                            continue;
                        }
                    }

                    bool shouldDelete;
                    if (deadWorldMode)
                    {
                        // Mundo morto: remove tudo que não está na whitelist,
                        // incluindo veículos sem motorista (carros fantasma).
                        shouldDelete = !vehicleIsMission
                            && vehicle.Handle != playerVehHandle
                            && !driverIsPlayer
                            && !driverIsMission;
                    }
                    else
                    {
                        shouldDelete = InfectionPolicy.ShouldDeleteTrafficVehicle(
                            _config.Enabled, _config.TotalInfection, _config.DeleteTrafficVehicles,
                            driverExists, driverIsPlayer, driverIsMission, vehicle.Handle == playerVehHandle, vehicleIsMission);
                    }
                    if (!shouldDelete)
                    {
                        continue;
                    }

                    if (vehicle.ClassType == VehicleClass.Planes && driverExists && !driver.IsDead)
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
