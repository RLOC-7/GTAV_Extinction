using System;
using System.Collections.Generic;
using System.Linq;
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
    /// cops/traffic/leftover civilians are swept away, so only the infected
    /// remain.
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
        /// <summary>
        /// Consecutive conversion sweeps an eligible civilian has remained
        /// visible and unconverted. Keyed by ped handle. Used to remove
        /// lingering civilians gradually instead of deleting them on first
        /// sight (which would cause abrupt pop-out) or letting them stay
        /// indefinitely.
        /// </summary>
        private readonly Dictionary<int, int> _visibleCivilianDwell = new Dictionary<int, int>();

        // PR 6: desempenho - atualizacoes distribuídas de infecção
        private int _infectionIndex; // round-robin cursor para candidatos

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

        /// <summary>Whether total infection mode is active (densities zeroed, world holds only the infected).</summary>
        public bool IsTotalInfectionActive => _config.TotalInfection;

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
                CleanupRadius = Math.Max(10f, ReadFloat(config, "Infection", "CleanupRadius", 80f)),
                CleanupIntervalMs = Math.Max(250, config.GetInt("Infection", "CleanupIntervalMs", 1000)),
                BiteTurnEnabled = config.GetBool("Infection", "BiteTurnEnabled", true),
                BiteTurnThreshold = Math.Max(0f, ReadFloat(config, "Infection", "BiteTurnThreshold", 0.25f)),
                MaxVisibleSweeps = Math.Max(1, config.GetInt("Infection", "MaxVisibleSweeps", 4))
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

            // Item 4: adaptação de raio à velocidade do jogador. Quando o
            // jogador se move rápido (sprintando ou dirigindo), expande o raio
            // da varredura para screenear áreas recém-alcançadas mais cedo,
            // evitando que civis fiquem sem tratamento durante deslocamento.
            float effectiveRadius = _config.Radius;
            try
            {
                float speedMps = player.Speed;
                effectiveRadius = InfectionPolicy.EffectiveScanRadius(_config, _config.Radius, speedMps);
            }
            catch { }

            Ped[] peds;
            try
            {
                peds = GTA.World.GetNearbyPeds(player.Position, effectiveRadius);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to enumerate nearby peds for infection: {0}", ex.Message);
                return;
            }

            var screened = peds?.Length ?? 0;

            // Item 5: evita processar o mesmo handle duas vezes numa única
            // varredura, mesmo que apareça múltiplas vezes na enumeração.
            var processedHandles = new HashSet<int>();

            var candidates = CollectCandidates(peds, player);
            if (candidates.Count == 0)
            {
                Logger.Debug("Infection sweep: screened={0}, candidates=0; pool empty around the player.", screened);
                TrySeed(player, nowMs);
                return;
            }

            var availableHeadroom = _zombieManager.AvailableSpawnHeadroom;
            var effectivePopulation = _zombieManager.TargetPopulation - availableHeadroom;
            var budget = InfectionPolicy.ConversionBudget(
                _config,
                candidates.Count,
                effectivePopulation,
                _zombieManager.TargetPopulation);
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

            // PR 6: desempenho - processa apenas um subconjunto de candidatos
            // por tick para evitar spikes de CPU em áreas com muitos peds.
            int candidatesToProcess = Math.Min(_config.MaxCandidatesPerTick, candidates.Count - _infectionIndex);
            if (candidatesToProcess <= 0)
            {
                // Reiniciou o índice: todos já foram processados nesta varredura.
                _infectionIndex = 0;
                candidatesToProcess = Math.Min(_config.MaxCandidatesPerTick, candidates.Count);
            }

            Shuffle(candidates);

            var converted = 0;
            var convertedHandles = new HashSet<int>();
            var deferred = 0; // não convertidos por chance ou por orçamento
            var protectedPeds = 0; // missão / sobrevivente / protegido
            float hour = 12f;
            try { hour = (float)GTA.World.CurrentTimeOfDay.TotalHours; } catch { }
            bool isNight = ZombieNightPolicy.IsNight(hour);
            int processedThisTick = 0;
            for (var i = _infectionIndex; i < candidates.Count && processedThisTick < candidatesToProcess; i++)
            {
                var ped = candidates[i];
                processedThisTick++;

                if (ped == null || !ped.Exists())
                {
                    continue;
                }

                // Item 5: pula se já foi processado nesta varredura.
                if (!processedHandles.Add(ped.Handle))
                {
                    continue;
                }

                if (!InfectionPolicy.RollSucceeds(_config, _random.NextDouble(), isNight))
                {
                    deferred++;
                    continue;
                }

                if (_zombieManager.ConvertPed(ped) >= 0)
                {
                    converted++;
                    convertedHandles.Add(ped.Handle);
                }
                else
                {
                    deferred++;
                }
            }

            // Avança o índice round-robin para o próximo lote.
            _infectionIndex += processedThisTick;
            if (_infectionIndex >= candidates.Count)
            {
                _infectionIndex = 0;
            }

            // Conta quantos candidatos foram protegidos (não elegíveis para
            // conversão: missão, sobrevivente, protegido, animal, morto,
            // dentro de veículo, player, fora do alcance).
            var elegibles = candidates.Count(p => InfectionPolicy.IsEligible(_config, player.Position.DistanceTo(p.Position)));
            protectedPeds = candidates.Count - elegibles;

            var deleted = 0;
            if (_config.TotalInfection)
            {
                deleted = DeleteLeftovers(candidates, convertedHandles);
            }

            // Civis elegíveis que ficaram visíveis e não convertidos são
            // removidos gradualmente após MaxVisibleSweeps varreduras
            // consecutivas. Isso evita que civis ambientais permaneçam
            // indefinidamente, sem deletá-los no primeiro frame em que
            // aparecem (pop-out abrupto).
            var lingeringRemoved = 0;
            var stillVisible = new HashSet<int>();
            foreach (var ped in candidates)
            {
                if (ped == null || !ped.Exists())
                {
                    continue;
                }

                // Convertido nesta varredura: não acumula dwell.
                if (convertedHandles.Contains(ped.Handle))
                {
                    _visibleCivilianDwell.Remove(ped.Handle);
                    continue;
                }

                bool onScreen;
                try
                {
                    onScreen = Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, ped);
                }
                catch
                {
                    // Falha fechada: não conta como visível, não remove.
                    continue;
                }

                if (onScreen)
                {
                    stillVisible.Add(ped.Handle);
                    int dwell = _visibleCivilianDwell.TryGetValue(ped.Handle, out var d) ? d + 1 : 1;
                    _visibleCivilianDwell[ped.Handle] = dwell;
                    if (InfectionPolicy.ShouldRemoveLingeringCivilian(_config, dwell))
                    {
                        try
                        {
                            ped.Delete();
                            lingeringRemoved++;
                        }
                        catch (Exception ex)
                        {
                            Logger.Debug("Failed to delete lingering civilian: {0}", ex.Message);
                        }
                        _visibleCivilianDwell.Remove(ped.Handle);
                    }
                }
                else
                {
                    // Saiu da tela: zera o dwell (não está mais lingering visível).
                    _visibleCivilianDwell.Remove(ped.Handle);
                }
            }

            // Limpa entradas de peds que deixaram de existir ou não são mais
            // candidatos (ex.: viraram zumbi por outra via).
            var stale = _visibleCivilianDwell.Keys
                .Where(h => !stillVisible.Contains(h) && !convertedHandles.Contains(h))
                .ToList();
            foreach (var h in stale)
            {
                _visibleCivilianDwell.Remove(h);
            }

            // Item 6: telemetria completa da varredura.
            Logger.Debug(
                "Infection sweep: screened={0}, elegibles={1}, protected={2}, deferred={3}, converted={4}, budget={5}, deleted={6}, lingeringRemoved={7}.",
                screened,
                elegibles,
                protectedPeds,
                deferred,
                converted,
                budget,
                deleted,
                lingeringRemoved);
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

                    if (!InfectionPolicy.ShouldDeleteTrafficVehicle(
                            _config.Enabled,
                            _config.TotalInfection,
                            _config.DeleteTrafficVehicles,
                            driverExists,
                            driverIsPlayer,
                            driverIsMission,
                            vehicleHasPlayer,
                            vehicleIsMission))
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

                    var driver = Entity.FromHandle(driverHandle) as Ped;
                    if (driver == null || !driver.Exists())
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

            // Low-population proximity: when few zombies are near the player,
            // seed more aggressively (larger batch, shorter interval).
            int nearCount = _zombieManager.HostilesNear(ToWorld(player.Position), _config.SeedProximityRadiusM);
            bool lowPopulation = nearCount < _config.SeedProximityMinZombies;

            long effectiveInterval = lowPopulation ? _config.SeedIntervalLowPopulationMs : _config.SeedIntervalMs;
            int effectiveBatch = lowPopulation ? _config.SeedBatchSizeLowPopulation : _config.SeedBatchSize;

            if (!InfectionSeedPolicy.ShouldSeed(
                    _config,
                    _zombieManager.ZombieCount,
                    _zombieManager.TargetPopulation,
                    nowMs,
                    _lastSeedMs,
                    effectiveInterval))
            {
                return;
            }

            _lastSeedMs = nowMs;

            var spawned = _zombieManager.SeedZombiesFromInfection(effectiveBatch);
            if (spawned > 0)
            {
                Logger.Debug(
                    "Infection found no civilians to convert; seeded {0} zombie(s) ({1} total, lowPop={2}).",
                    spawned,
                    _zombieManager.ZombieCount,
                    lowPopulation);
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