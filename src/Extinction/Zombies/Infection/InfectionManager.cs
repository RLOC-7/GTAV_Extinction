using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.Zombies.Infection
{
    /// <summary>
    /// Game adapter for the world-infection feature. Every frame it keeps the
    /// ambient civilian density boosted (so there are victims to turn), and on
    /// a throttled cadence it screens the civilian peds around the player and
    /// converts eligible ones into zombies through
    /// <see cref="ZombieManager.ConvertPed"/>. When a sweep finds nothing to
    /// convert (sparse areas), it seeds fresh zombies via the spawn ring so the
    /// world is never stuck empty. With <c>TotalInfection</c> on, the adapter
    /// instead owns the whole world: densities are zeroed every frame and
    /// ambient police dispatch is suppressed, distant civilian traffic is cleaned up,
    /// and leftover civilians are swept away, so only the infected remain.
    /// </summary>
    public sealed class InfectionManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly Random _random = new Random();

        private InfectionConfig _config = new InfectionConfig();
        private ZombieManager _zombieManager;
        private Zones.ZoneManager _zoneManager;
        private Progression.ProgressionManager _progressionManager;
        private long _lastSweepMs;
        private long _lastCleanupMs;
        private long _lastSeedMs;
        private bool _reportedNoZombieSystem;

        /// <summary>Initializes the infection system bound to a game context.</summary>
        public InfectionManager(GameContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        /// <summary>Whether infection is currently active.</summary>
        public bool IsEnabled => _config.Enabled;

        public void SetEnabled(bool enabled)
        {
            _config.Enabled = enabled;
        }

        /// <summary>Whether bitten civilians near death turn into zombies.</summary>
        public bool BiteTurnEnabled => _config.BiteTurnEnabled;

        /// <summary>Health fraction at or below which a bitten civilian turns.</summary>
        public float BiteTurnThreshold => _config.BiteTurnThreshold;

        /// <summary>Configured conversion radius around the player (meters).</summary>
        public float Radius => _config.Radius;

        private double Difficulty()
        {
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                return _progressionManager != null ? _progressionManager.Difficulty : 1.0;
            }
            catch { return 1.0; }
        }

        private double CurrentZoneDensity()
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                var zone = _zoneManager?.CurrentZone;
                return zone != null && zone.ZombieDensity > 0 ? zone.ZombieDensity : 1.0;
            }
            catch { return 1.0; }
        }

        private Logger Logger => _context.Logger;

        /// <inheritdoc />
        public void Initialize()
        {
            var config = _context.Configuration;

            _config = new InfectionConfig
            {
                Enabled = config.GetBool("Infection", "Enabled", true),
                Radius = ReadFloat(config, "Infection", "Radius", 60f),
                IntervalMs = Math.Max(100, config.GetInt("Infection", "IntervalMs", 2500)),
                ChancePerCandidate = config.GetDouble("Infection", "ChancePerCandidate", 0.35),
                NightConvertMult = Math.Max(0.0, config.GetDouble("Infection", "NightConvertMult", 1.5)),
                MaxConvertsPerTick = Math.Max(1, config.GetInt("Infection", "MaxConvertsPerTick", 3)),
                MinSpawnDistance = ReadFloat(config, "Infection", "MinSpawnDistance", 12f),
                MaxConvertFraction = Math.Max(0f, ReadFloat(config, "Infection", "MaxConvertFraction", 0.5f)),
                SeedEnabled = config.GetBool("Infection", "SeedEnabled", true),
                SeedIntervalMs = Math.Max(1000, config.GetInt("Infection", "SeedIntervalMs", 10000)),
                SeedBatchSize = Math.Max(1, config.GetInt("Infection", "SeedBatchSize", 2)),
                PedDensityMultiplier = Math.Max(1f, ReadFloat(config, "Infection", "PedDensityMultiplier", 1.5f)),
                TotalInfection = config.GetBool("Infection", "TotalInfection", true),
                DeleteTrafficVehicles = config.GetBool("Infection", "DeleteTrafficVehicles", true),
                ClearCops = config.GetBool("Infection", "ClearCops", true),
                WantedLevel = Math.Max(0, config.GetInt("Infection", "WantedLevel", 0)),
                CleanupRadius = Math.Max(10f, ReadFloat(config, "Infection", "CleanupRadius", 200f)),
                MinimumTrafficCleanupDistance = Math.Max(0f, ReadFloat(config, "Infection", "MinimumTrafficCleanupDistance", 120f)),
                CleanupIntervalMs = Math.Max(250, config.GetInt("Infection", "CleanupIntervalMs", 1000)),
                BiteTurnEnabled = config.GetBool("Infection", "BiteTurnEnabled", true),
                BiteTurnThreshold = Math.Max(0f, ReadFloat(config, "Infection", "BiteTurnThreshold", 0.25f))
            };

            _lastSweepMs = Environment.TickCount;
            _lastCleanupMs = _lastSweepMs;
            _lastSeedMs = _lastSweepMs;
            _zombieManager = _context.Services.Resolve<ZombieManager>();
            try { _zoneManager = _context.Services.Resolve<Zones.ZoneManager>(); } catch { }

            if (_config.Enabled)
            {
                Logger.Info(
                    "Infection enabled (radius={0}m, interval={1}ms, chance={2:P0}, per-tick={3}, seed={4}x{5}ms, density={6}, total={7}, cleanup={8}m/{9}ms).",
                    _config.Radius,
                    _config.IntervalMs,
                    _config.ChancePerCandidate,
                    _config.MaxConvertsPerTick,
                    _config.SeedBatchSize,
                    _config.SeedIntervalMs,
                    _config.PedDensityMultiplier,
                    _config.TotalInfection,
                    _config.CleanupRadius,
                    _config.CleanupIntervalMs);
            }
            else
            {
                Logger.Info("Infection disabled by configuration.");
            }
        }

        /// <inheritdoc />
        public void Tick()
        {
            if (!_config.Enabled)
            {
                return;
            }

            var nowMs = (long)Environment.TickCount;

            if (_config.TotalInfection)
            {
                ApplyTotalInfectionDensity();
            }
            else
            {
                ApplyDensityMultiplier();
            }

            var sweepDue = Core.GameClock.ElapsedMs(nowMs, _lastSweepMs) >= _config.IntervalMs;
            var trafficCleanupDue = _config.TotalInfection
                && _config.DeleteTrafficVehicles
                && Core.GameClock.ElapsedMs(nowMs, _lastCleanupMs) >= _config.CleanupIntervalMs;

            if (!sweepDue && !trafficCleanupDue)
            {
                return;
            }

            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists())
            {
                return;
            }

            if (trafficCleanupDue)
            {
                _lastCleanupMs = nowMs;
                var removedVehicles = CleanupAmbientTraffic(player);
                if (removedVehicles > 0)
                {
                    Logger.Debug("Infection traffic cleanup: removed={0}.", removedVehicles);
                }
            }

            if (!sweepDue)
            {
                return;
            }

            _lastSweepMs = nowMs;

            if (_zombieManager == null)
            {
                if (!_reportedNoZombieSystem)
                {
                    _reportedNoZombieSystem = true;
                    Logger.Warning("Infection has no zombie system; conversions disabled.");
                }

                return;
            }

            Ped[] peds;
            try
            {
                peds = GTA.World.GetNearbyPeds(player.Position, _config.Radius);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to enumerate nearby peds for infection: {0}", ex.Message);
                return;
            }

            var screened = peds?.Length ?? 0;

            var candidates = CollectCandidates(peds, player);
            if (candidates.Count == 0)
            {
                Logger.Debug("Infection sweep: screened={0}, candidates=0; pool empty around the player.", screened);
                TrySeed(player, nowMs);
                return;
            }

            var availableHeadroom = _zombieManager.AvailableSpawnHeadroom;
            var effectivePopulation = _zombieManager.MaxGlobal - availableHeadroom;
            var budget = InfectionPolicy.ConversionBudget(
                _config,
                candidates.Count,
                effectivePopulation,
                _zombieManager.MaxGlobal);
            budget = Zones.DensityPolicy.ScaleBudget(budget, CurrentZoneDensity() * Difficulty());
            budget = InfectionPolicy.ClampBudget(_config, budget, availableHeadroom);

            if (budget <= 0)
            {
                Logger.Debug(
                    "Infection sweep: screened={0}, candidates={1}, budget=0 (ceiling reached).",
                    screened,
                    candidates.Count);
                return;
            }

            Shuffle(candidates);

            var converted = 0;
            var convertedHandles = _config.TotalInfection ? new HashSet<int>() : null;
            float hour = 12f;
            try { hour = (float)GTA.World.CurrentTimeOfDay.TotalHours; } catch { }
            bool isNight = ZombieNightPolicy.IsNight(hour);
            foreach (var ped in candidates)
            {
                if (converted >= budget)
                {
                    break;
                }

                if (ped == null || !ped.Exists())
                {
                    continue;
                }

                if (!InfectionPolicy.RollSucceeds(_config, _random.NextDouble(), isNight))
                {
                    continue;
                }

                if (_zombieManager.ConvertPed(ped) >= 0)
                {
                    converted++;
                    convertedHandles?.Add(ped.Handle);
                }
            }

            var deleted = 0;
            if (_config.TotalInfection)
            {
                deleted = DeleteLeftovers(candidates, convertedHandles);
            }

            Logger.Debug(
                "Infection sweep: screened={0}, candidates={1}, budget={2}, converted={3}, deleted={4}.",
                screened,
                candidates.Count,
                budget,
                converted,
                deleted);
        }

        /// <inheritdoc />
        public void Shutdown()
        {
        }

        /// <summary>
        /// Removes eligible civilians that were not converted so the world
        /// holds only the infected. Mission-critical peds are preserved.
        /// </summary>
        private int DeleteLeftovers(List<Ped> candidates, HashSet<int> convertedHandles)
        {
            var deleted = 0;

            foreach (var ped in candidates)
            {
                try
                {
                    if (ped == null || !ped.Exists())
                    {
                        continue;
                    }

                    try
                    {
                        if (Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, ped)) continue;
                    }
                    catch { }

                    if ((convertedHandles != null && convertedHandles.Contains(ped.Handle))
                        || _zombieManager.IsPedConverted(ped))
                    {
                        continue;
                    }

                    try
                    {
                        var survivors = _context.Services.Resolve<Survivors.SurvivorManager>();
                        if (survivors != null && survivors.IsSurvivor(ped.Handle))
                        {
                            continue;
                        }
                    }
                    catch { }

                    if (!InfectionPolicy.ShouldDeleteSurvivor(_config, eligible: true, converted: false))
                    {
                        continue;
                    }

                    if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped))
                    {
                        continue;
                    }

                    ped.Delete();
                    deleted++;
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to delete leftover civilian: {0}", ex.Message);
                }
            }

            return deleted;
        }

        /// <summary>
        /// Removes only civilian-driven traffic vehicles that are confirmed
        /// off-screen. Empty/parked vehicles, player vehicles, mission vehicles
        /// and mission drivers are preserved.
        /// </summary>
        private int CleanupAmbientTraffic(Ped player)
        {
            const int maxDeletesPerPass = 4;
            var deleted = 0;
            Vehicle[] vehicles;

            try
            {
                var radius = Math.Max(_config.Radius, _config.CleanupRadius);
                vehicles = GTA.World.GetNearbyVehicles(player.Position, radius);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to enumerate nearby traffic vehicles: {0}", ex.Message);
                return deleted;
            }

            if (vehicles == null || vehicles.Length == 0)
            {
                return deleted;
            }

            Vehicle playerVehicle = null;
            try { playerVehicle = player.CurrentVehicle; } catch { }

            foreach (var vehicle in vehicles)
            {
                if (deleted >= maxDeletesPerPass)
                {
                    break;
                }

                try
                {
                    if (vehicle == null || !vehicle.Exists())
                    {
                        continue;
                    }

                    var vehicleHasPlayer = playerVehicle != null
                        && playerVehicle.Exists()
                        && playerVehicle.Handle == vehicle.Handle;
                    var vehicleIsMission = Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, vehicle);
                    var driverHandle = Function.Call<int>(Hash.GET_PED_IN_VEHICLE_SEAT, vehicle, -1);
                    var driverExists = driverHandle != 0
                        && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, driverHandle);
                    var driverIsPlayer = driverExists && driverHandle == player.Handle;
                    var driverIsMission = driverExists
                        && Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, driverHandle);
                    var driver = driverExists ? Entity.FromHandle(driverHandle) as Ped : null;
                    if (driver == null || !driver.Exists())
                    {
                        continue;
                    }

                    var driverIsPolice = driver.IsInPoliceVehicle;
                    var driverIsFleeing = Function.Call<bool>(Hash.IS_PED_FLEEING, driverHandle);
                    var vehicleSirenActive = Function.Call<bool>(Hash.IS_VEHICLE_SIREN_ON, vehicle);
                    var vehiclePosition = vehicle.Position;
                    var playerPosition = player.Position;
                    var dx = vehiclePosition.X - playerPosition.X;
                    var dy = vehiclePosition.Y - playerPosition.Y;
                    var dz = vehiclePosition.Z - playerPosition.Z;
                    var distanceFromPlayer = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);

                    if (!InfectionPolicy.IsBeyondTrafficCleanupDistance(
                            distanceFromPlayer, _config.MinimumTrafficCleanupDistance))
                    {
                        continue;
                    }

                    if (!InfectionPolicy.ShouldDeleteTrafficVehicle(
                            _config.Enabled,
                            _config.TotalInfection,
                            _config.DeleteTrafficVehicles,
                            driverExists,
                            driverIsPlayer,
                            driverIsMission,
                            vehicleHasPlayer,
                            vehicleIsMission,
                            driverIsPolice,
                            driverIsFleeing,
                            vehicleSirenActive))
                    {
                        continue;
                    }

                    bool vehicleOnScreen;
                    bool driverOnScreen;
                    try
                    {
                        vehicleOnScreen = Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, vehicle);
                        driverOnScreen = Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, driverHandle);
                    }
                    catch
                    {
                        // Fail closed: never delete traffic if visibility is unknown.
                        continue;
                    }

                    if (!InfectionPolicy.ShouldDeleteOffScreenVehicle(true, vehicleOnScreen)
                        || driverOnScreen)
                    {
                        continue;
                    }

                    driver.Delete();
                    if (vehicle.Exists())
                    {
                        vehicle.Delete();
                    }
                    deleted++;
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to clean up ambient traffic vehicle: {0}", ex.Message);
                }
            }

            return deleted;
        }

        /// <summary>
        /// Boosts ambient civilian density for this frame so conversion sweeps
        /// have peds to turn. Runs every frame while the configured multiplier
        /// is above 1.0.
        /// </summary>
        private void ApplyDensityMultiplier()
        {
            if (_config.PedDensityMultiplier <= 1f)
            {
                return;
            }

            try
            {
                Function.Call(Hash.SET_PED_DENSITY_MULTIPLIER_THIS_FRAME, _config.PedDensityMultiplier);
                Function.Call(Hash.SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME, _config.PedDensityMultiplier);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to apply ped density multiplier: {0}", ex.Message);
            }
        }

        /// <summary>
        /// Suppresses ambient pedestrians and traffic while total infection is
        /// active. These native multipliers are frame-scoped and must be applied
        /// continuously, before the slower conversion/cleanup cadence checks.
        /// </summary>
        private void ApplyTotalInfectionDensity()
        {
            try
            {
                Function.Call(Hash.SET_PED_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
                Function.Call(Hash.SET_SCENARIO_PED_DENSITY_MULTIPLIER_THIS_FRAME, 0f);
                Function.Call(Hash.SET_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, InfectionPolicy.EffectiveVehicleDensity(_config));
                Function.Call(Hash.SET_RANDOM_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, InfectionPolicy.EffectiveVehicleDensity(_config));
                Function.Call(Hash.SET_PARKED_VEHICLE_DENSITY_MULTIPLIER_THIS_FRAME, InfectionPolicy.EffectiveVehicleDensity(_config));

                if (InfectionPolicy.ShouldClearCops(_config))
                {
                    try
                    {
                        Function.Call(Hash.SET_CREATE_RANDOM_COPS, false);
                        Function.Call(Hash.SET_DISPATCH_COPS_FOR_PLAYER, Game.Player.Handle, false);
                    }
                    catch (Exception ex)
                    {
                        Logger.Debug("Failed to suppress ambient police dispatch: {0}", ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to suppress ambient world density: {0}", ex.Message);
            }
        }

        /// <summary>
        /// <summary>
        /// Fallback for sweeps that found no convertible civilians: requests
        /// fresh zombies through the shared spawn ring. Cadence and headroom are
        /// enforced by <see cref="InfectionSeedPolicy"/>.
        /// </summary>
        private void TrySeed(Ped player, long nowMs)
        {
            if (_zombieManager.QueuedSpawnCount > 0
                || _zombieManager.HasPendingSpawn
                || _zombieManager.AvailableSpawnHeadroom <= 0)
            {
                return;
            }

            if (!InfectionSeedPolicy.ShouldSeed(
                    _config,
                    _zombieManager.ZombieCount,
                    _zombieManager.TargetPopulation,
                    nowMs,
                    _lastSeedMs))
            {
                return;
            }

            _lastSeedMs = nowMs;

            var spawned = _zombieManager.SeedZombiesFromInfection(_config.SeedBatchSize);
            if (spawned > 0)
            {
                Logger.Debug(
                    "Infection found no civilians to convert; seeded {0} zombie(s) ({1} total).",
                    spawned,
                    _zombieManager.ZombieCount);
            }
            else
            {
                Logger.Debug("Infection tried to seed zombies but no spawn position was available.");
            }
        }

        private List<Ped> CollectCandidates(Ped[] peds, Ped player)
        {
            var list = new List<Ped>();

            if (peds == null || peds.Length == 0)
            {
                return list;
            }

            foreach (var ped in peds)
            {
                if (!IsCandidate(ped, player) || _zombieManager.IsPedConverted(ped))
                {
                    continue;
                }

                list.Add(ped);
            }

            return list;
        }

        private bool IsCandidate(Ped ped, Ped player)
        {
            try
            {
                if (ped == null || !ped.Exists())
                {
                    return false;
                }

                if (ped.Handle == player.Handle)
                {
                    return false;
                }

                try
                {
                    if (World.AnimalPed.IsAnimal(ped)) return false;
                }
                catch { }

                if (ped.IsDead || !ped.IsOnFoot)
                {
                    return false;
                }

                // Mission-critical peds must keep acting out the story.
                if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped))
                {
                    return false;
                }

                try
                {
                    var survivors = _context.Services.Resolve<Survivors.SurvivorManager>();
                    if (survivors != null && survivors.IsSurvivor(ped.Handle))
                    {
                        return false;
                    }
                }
                catch { }

                // Safe zones and tent ground never convert.
                try
                {
                    if (_zombieManager != null && _zombieManager.IsProtectedPosition(ToWorld(ped.Position)))
                    {
                        return false;
                    }
                }
                catch { }
                var distance = player.Position.DistanceTo(ped.Position);
                return InfectionPolicy.IsEligible(_config, distance);
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        private void Shuffle(IList<Ped> items)
        {
            for (var i = items.Count - 1; i > 0; i--)
            {
                var j = _random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }
        }

        private static float ReadFloat(Configuration config, string section, string key, float fallback)
        {
            return (float)config.GetDouble(section, key, fallback);
        }
    }
}