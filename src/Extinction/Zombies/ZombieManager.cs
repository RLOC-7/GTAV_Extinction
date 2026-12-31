using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Horde;
using Extinction.Noise;
using Extinction.Zombies.Infection;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.Zombies
{
    /// <summary>
    /// Owns the in-game zombie population: throttled ambient spawning around
    /// the player, per-zombie AI updates, death handling and smart despawn.
    /// Spawning flows through <see cref="ZombieSpawnPipeline"/> (bounded queue
    /// plus one in-flight model slot) and targeting through
    /// <see cref="ZombieTargetSelector"/>; pure policy classes
    /// (<see cref="ZombieSpawnerPolicy"/>, <see cref="ZombieDespawnPolicy"/>,
    /// <see cref="ZombieSpawnBudget"/>, <see cref="ZombieTypeConfigParser"/>)
    /// decide what is allowed. This adapter performs the actual world probing
    /// and ScriptHookVDotNet calls.
    /// </summary>
    public sealed class ZombieManager : IGameSystem, IFrequencyTickable
    {
        private const int MaxSpawnAttempts = 12;
        private const long PopulationTelemetryIntervalMs = 20000;

        private readonly GameContext _context;
        private readonly List<ZombieInstance> _instances = new List<ZombieInstance>();
        private readonly HashSet<int> _pedHandles = new HashSet<int>();
        private readonly ZombiePopulation _population = new ZombiePopulation();
        private readonly ZombieSpawnPipeline _spawnPipeline;
        private readonly ZombieTargetSelector _targetSelector;
        private readonly Random _random = new Random();

        private ZombieTypeConfig[] _typeConfigs = new ZombieTypeConfig[(int)ZombieType.Soldier + 1];
        private ZombieSpawnerConfig _spawnerConfig = new ZombieSpawnerConfig();

        private ZombieDespawnConfig _despawnConfig = new ZombieDespawnConfig();

        private ReviveConfig _reviveConfig = new ReviveConfig();
        private NoiseManager _noiseManager;
        private IPopulationDirector _populationDirector;
        private InfectionManager _infectionManager;
        private Zones.ZoneManager _zoneManager;
        private bool _allowClimbing;
        private int _spawnQueueBatchSize = 2;
        private string _attackAnimDict = "melee@unarmed@streamed_core";
        private string _attackAnimName = "heavy_punch_a";
        private string _feedAnimDict = "amb@world_human_bum_wash@male@high@idle_a";
        private string _feedAnimName = "idle_b";
        private float _sensingRange = 90f;
        private long _targetScanIntervalMs = 2000;
        private float _packCallRadius = 30f;
        private bool _zombieAudioEnabled = true;
        private long _zombieAudioGlobalCooldownMs = 1000;
        private long _lastZombieAudioMs;
        private bool _hasPlayedZombieAudio;
        private int _zombieSoundsThisTick;
        private const int MaxZombieSoundsPerTick = 3;
        private readonly List<string> _globalRecentSoundIds = new List<string>();
        private const int MaxGlobalRecentSoundIds = 8;
        private readonly List<ZombieInstance> _screamAudioCandidates = new List<ZombieInstance>();
        private readonly List<ZombieInstance> _huntAudioCandidates = new List<ZombieInstance>();

        /// <summary>
        /// Records a sound ID played by any zombie so the same sound is not
        /// repeated back-to-back across different zombies. Keeps a small ring
        /// buffer; oldest entries drop off when <see cref="MaxGlobalRecentSoundIds"/>
        /// is exceeded.
        /// </summary>
        private void RegisterGlobalSound(string soundId)
        {
            if (string.IsNullOrEmpty(soundId)) return;
            _globalRecentSoundIds.Add(soundId);
            while (_globalRecentSoundIds.Count > MaxGlobalRecentSoundIds)
                _globalRecentSoundIds.RemoveAt(0);
        }

        private RelationshipGroup _zombieRelationshipGroup;
        private bool _relationshipEstablished;
        private Survivors.SurvivorManager _survivorManager;
        private Shelter.ShelterManager _shelterManager;
        private Survival.SurvivalManager _survivalManager;
        private Loot.LootManager _lootManager;
        private readonly Dictionary<int, Blip> _hunterBlips = new Dictionary<int, Blip>();
        private bool _hunterBlipEnabled;

        // PR 6: desempenho - atualizacoes distribuídas de IA por zumbi
        private long _engagedUpdateMs = 250;
        private long _distantIdleUpdateMs = 2000;
        private int _maxUpdatesPerTick = 12;
        private float _distantThreshold = 120f;
        private int _updateIndex;

        private bool PlayerHasMap()
        {
            try
            {
                if (_survivalManager == null) _survivalManager = _context.Services.Resolve<Survival.SurvivalManager>();
                return _survivalManager != null && _survivalManager.HasNavigation;
            }
            catch { return false; }
        }

        private void UpdateHunterBlip(ZombieStatus status, Ped ped, WorldPosition playerPos)
        {
            float senseRadius = 0f;
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                if (_progressionManager != null) senseRadius = _progressionManager.SenseRevealRadius;
            }
            catch { }

            bool sensed = senseRadius > 0f
                && status.State != ZombieState.Dead
                && status.Position.DistanceTo(playerPos) <= senseRadius;

            bool hunting = sensed || ZombieBlipPolicy.ShouldShowHunterBlip(_hunterBlipEnabled,
                PlayerHasMap() && (status.State == ZombieState.Chasing || status.State == ZombieState.Attacking || status.State == ZombieState.Searching));
            if (!_hunterBlips.TryGetValue(status.Id, out var blip) || blip == null)
            {
                _hunterBlips.Remove(status.Id);
                if (!hunting) return;
                try
                {
                    var created = Function.Call<Blip>(Hash.ADD_BLIP_FOR_ENTITY, ped.Handle);
                    created.Sprite = BlipSprite.Standard;
                    created.Color = sensed ? BlipColor.Orange : BlipColor.Red;
                    created.Name = "Zombie";
                    created.Scale = sensed ? 0.65f : 0.85f;
                    _hunterBlips[status.Id] = created;
                }
                catch { }
                return;
            }
            if (!hunting || !ped.Exists() || status.State == ZombieState.Dead)
            {
                try { blip.Delete(); } catch { }
                _hunterBlips.Remove(status.Id);
            }
        }

        private void ClearHunterBlips()
        {
            foreach (var kv in _hunterBlips)
            {
                try { kv.Value?.Delete(); } catch { }
            }
            _hunterBlips.Clear();
        }
        private double _ambientModelChance = 0.5;
        private double _runnerNightWeight = 2.0;
        private int _lastAmbientModelHash;
        private long _lastAmbientModelMs;

        private int TryPickAmbientModel(Ped player, WorldPosition playerPos)
        {
            if (_random.NextDouble() >= _ambientModelChance) return 0;
            var nowMs = (long)Environment.TickCount;
            // Reusa o modelo sorteado no último segundo para não varrer
            // GetNearbyPeds a cada tentativa de spawn.
            if (Core.GameClock.ElapsedMs(nowMs, _lastAmbientModelMs) < 1000 && _lastAmbientModelHash != 0)
                return _lastAmbientModelHash;
            try
            {
                var peds = GTA.World.GetNearbyPeds(new Vector3(playerPos.X, playerPos.Y, playerPos.Z), 60f);
                if (peds == null || peds.Length == 0) return 0;
                int start = _random.Next(peds.Length);
                for (int i = 0; i < peds.Length; i++)
                {
                    var ped = peds[(start + i) % peds.Length];
                    try
                    {
                        if (ped == null || !ped.Exists() || ped.IsDead) continue;
                        if (player != null && ped.Handle == player.Handle) continue;
                        if (IsPedConverted(ped)) continue;
                        _lastAmbientModelHash = ped.Model.Hash;
                        _lastAmbientModelMs = nowMs;
                        return _lastAmbientModelHash;
                    }
                    catch { }
                }
            }
            catch { }
            return 0;
        }

        public void SetExempt(int id, long untilMs)
        {
            var status = GetStatus(id);
            if (status != null)
            {
                status.ExemptUntilMs = untilMs;
                status.HasDespawnExemption = true;
            }
        }

        private bool IsNearBuildable(WorldPosition position)
        {
            try
            {
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                return _shelterManager != null && _shelterManager.IsNearBuildable(position, 30f);
            }
            catch { return false; }
        }

        public int ZombieGroupHash => _zombieRelationshipGroup != null ? _zombieRelationshipGroup.Hash : 0;
        private int _nextId;
        private long _lastSpawnAttemptMs;
        private long _lastTelemetryMs;
        private int _targetScansThisTick;
        private const int MaxTargetScansPerTick = 8;

        /// <summary>Raised when a horde spawn request completes. Second argument is the zombie id (-1 on failure).</summary>
        public event Action<int, int> HordeMemberSpawned;

        /// <summary>Raised when a zombie attack swing lands on the player (bite hook for survival).</summary>
        public event Action PlayerBitten;

        /// <summary>Initializes the zombie system bound to a game context.</summary>
        public ZombieManager(GameContext context)
        {
            _context = context;
            _targetSelector = new ZombieTargetSelector(
                h => _pedHandles.Contains(h),
                h =>
                {
                    try
                    {
                        if (_survivorManager == null) _survivorManager = _context.Services.Resolve<Survivors.SurvivorManager>();
                        return _survivorManager != null && _survivorManager.IsSurvivor(h);
                    }
                    catch { return false; }
                },
                () => _sensingRange,
                () => _targetScanIntervalMs,
                CanScanTarget,
                _context.Logger);
            _spawnPipeline = new ZombieSpawnPipeline(
                name => new ScriptModel(new Model(name)),
                hash => new ScriptModel(new Model(hash)),
                IsSpawnLegal,
                _context.Logger);
            _spawnPipeline.SpawnFailed += RaiseSpawnFailure;
        }

        /// <inheritdoc />
        public TickFrequency TickFrequency => TickFrequency.Slow;

        /// <summary>Number of living zombies currently active in the world. Corpses awaiting cleanup do not hold population slots.</summary>
        public int ZombieCount => AliveCount;

        private int AliveCount
        {
            get
            {
                int alive = 0;
                foreach (var instance in _instances)
                {
                    try
                    {
                        if (instance?.Entity?.Status?.State != ZombieState.Dead) alive++;
                    }
                    catch { }
                }
                return alive;
            }
        }

        private bool IsOnScreen(Ped ped)
        {
            try
            {
                if (ped == null || !ped.Exists()) return false;
                return Function.Call<bool>(Hash.IS_ENTITY_ON_SCREEN, ped);
            }
            catch { return false; }
        }

        /// <summary>Hard global cap on the active population.</summary>
        public int MaxGlobal => _spawnerConfig.MaxGlobal;

        /// <summary>Number of living zombies currently active in the world.</summary>
        public int ActivePopulation => AliveCount;

        /// <summary>Number of spawn requests waiting in the pipeline or in-flight.</summary>
        public int PendingPopulation
        {
            get
            {
                int queued = 0;
                int pending = 0;
                try { queued = _spawnPipeline.QueuedCount; } catch { }
                try { pending = _spawnPipeline.HasPending ? 1 : 0; } catch { }
                return queued + pending;
            }
        }

        /// <summary>Day/night target population from the director, clamped by
        /// <see cref="MaxGlobal"/>. When infection is active this is used as a
        /// soft target instead of the hard cap, so the director still controls
        /// density even while the world converts.</summary>
        public int DesiredPopulation
        {
            get
            {
                var desired = _populationDirector?.DesiredPopulation ?? 0;
                return Math.Max(0, Math.Min(desired, MaxGlobal));
            }
        }

        /// <summary>Current spawn ceiling. The director's day/night target
        /// clamped by the hard global cap applies regardless of infection state;
        /// infection no longer bypasses the director entirely.</summary>
        public int TargetPopulation
        {
            get
            {
                return PopulationGate.ResolveCeiling(DesiredPopulation, MaxGlobal);
            }
        }

        /// <summary>Number of spawn requests still waiting in the queue.</summary>
        public int QueuedSpawnCount => _spawnPipeline.QueuedCount;

        /// <summary>Free global slots after accounting for queued and in-flight requests.</summary>
        public int AvailableSpawnHeadroom => GetSpawnHeadroom();

        /// <summary>Whether a model load is in flight (counts as 1 headroom unit).</summary>
        public bool HasPendingSpawn
        {
            get { try { return _spawnPipeline.HasPending; } catch { return false; } }
        }

        public int HostilesNear(WorldPosition pos, float radius)
        {
            int count = 0;
            foreach (var instance in _instances)
            {
                try
                {
                    var entity = instance?.Entity;
                    if (entity == null || !entity.IsValid) continue;
                    if (entity.Status.State == ZombieState.Dead) continue;
                    if (entity.Status.Position.DistanceTo(pos) <= radius) count++;
                }
                catch { }
            }
            return count;
        }

        /// <summary>Per-archetype tuning tables, indexed by <see cref="ZombieType"/>.</summary>
        public IReadOnlyList<ZombieTypeConfig> ZombieTypes => _typeConfigs;

        public ZombieType PickThreatType()
        {
            return PickType()?.Type ?? ZombieType.Walker;
        }

        public ZombieType? GetZombieType(int handle)
        {
            foreach (var instance in _instances)
            {
                try
                {
                    if (instance.Entity != null && instance.Entity.Ped != null
                        && instance.Entity.Ped.Handle == handle)
                    {
                        return instance.Entity.Status.Type;
                    }
                }
                catch { }
            }
            return null;
        }

        private ZombieTypeConfig PickType()
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
            }
            catch { }
            var threat = _zoneManager != null ? _zoneManager.CurrentThreat : Zones.ZoneThreat.Low;
            float hour = 12f;
            try { hour = (float)GTA.World.CurrentTimeOfDay.TotalHours; } catch { }
            double nightWeight = _runnerNightWeight;
            return ZombieTypeConfigParser.PickForThreat(_typeConfigs, _random.NextDouble(), threat,
                t => t == ZombieType.Runner ? ZombieNightPolicy.RunnerMultiplier(hour, nightWeight) : 1.0);
        }

        private Progression.ProgressionManager _progressionManager;

        private double PlayerCombatTakenScale(Ped player, Ped target)
        {
            try
            {
                if (target == null || player == null || target.Handle != player.Handle) return 1.0;
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                if (_progressionManager == null) return 1.0;
                return Math.Max(0.7, 1.0 - _progressionManager.SkillBonus(Progression.SkillId.Combat) * 0.6);
            }
            catch { return 1.0; }
        }

        private Logger Logger => _context.Logger;

        /// <inheritdoc />
        public void Initialize()
        {
            var config = _context.Configuration;

            _typeConfigs = ZombieTypeConfigParser.BuildAll(config);
            _zombieAudioEnabled = GameAudio.Enabled(config);
            _zombieAudioGlobalCooldownMs = Math.Max(0, config.GetInt("Zombie", "AudioGlobalCooldownMs", 1000));

            _spawnerConfig = new ZombieSpawnerConfig
            {
                MaxGlobal = config.GetInt("Population", "MaxGlobal", 40),
                MaxLocal = config.GetInt("Population", "MaxLocal", 8),
                LocalCheckRadius = ReadFloat(config, "Population", "LocalCheckRadius", 40f),
                MinSpawnDistance = ReadFloat(config, "Spawn", "MinSpawnDistance", 25f),
                MaxSpawnDistance = ReadFloat(config, "Spawn", "MaxSpawnDistance", 90f),
                SpawnIntervalMs = config.GetInt("Spawn", "SpawnIntervalMs", 1500),
                AmbientSpawnEnabled = config.GetBool("Population", "AmbientSpawnEnabled", true),
                AmbientWithInfection = config.GetBool("Population", "AmbientWithInfection", false),
                ProximityBoostEnabled = config.GetBool("Population", "ProximityBoostEnabled", false),
                ProximityMinZombies = config.GetInt("Population", "ProximityMinZombies", 4),
                ProximityRadiusM = ReadFloat(config, "Population", "ProximityRadiusM", 60f),
                ProximityMinSpawnDistanceM = ReadFloat(config, "Spawn", "ProximityMinSpawnDistanceM", 12f)
            };

            _despawnConfig = new ZombieDespawnConfig
            {
                CullDistance = ReadFloat(config, "Despawn", "CullDistance", 120f),
                DeadDespawnDelayMs = config.GetInt("Despawn", "DeadDespawnDelayMs", 60000),
                CorpseLootGraceMs = config.GetInt("Despawn", "CorpseLootGraceMs", 30000),
                CorpseLootCapMs = config.GetInt("Despawn", "CorpseLootCapMs", 300000),
                CorpseCullDistance = ReadFloat(config, "Despawn", "CorpseCullDistance", 100f),
                SeenGraceMs = config.GetInt("Despawn", "SeenGraceMs", 10000),
                ImportantDespawnTimeoutMs = config.GetInt("Despawn", "ImportantDespawnTimeoutMs", 300000)
                // Note: ExHordeGraceMs is owned by HordeManager (HordeConfig),
                // not the despawn config.
            };

            _reviveConfig = new ReviveConfig
            {
                Enabled = config.GetBool("Revive", "Enabled", true),
                Chance = Math.Max(0.0, Math.Min(1.0, config.GetDouble("Revive", "GetUpChance", 0.35))),
                DelayMs = Math.Max(1000, config.GetInt("Revive", "GetUpDelayMs", 10000)),
                MaxRevives = Math.Max(0, config.GetInt("Revive", "MaxRevives", 1)),
                PauseRadiusM = ReadFloat(config, "Revive", "PauseRadiusM", 3f)
            };

                _ambientModelChance = Math.Max(0, Math.Min(1, config.GetDouble("Spawn", "AmbientModelChance", 0.5)));
                _runnerNightWeight = Math.Max(1.0, config.GetDouble("Zombie", "RunnerNightWeight", 2.0));
                _spawnQueueBatchSize = Math.Max(1, config.GetInt("Horde", "SpawnBatchSize", 4));

            _allowClimbing = config.GetBool("Zombie", "AllowClimbing", false);

            _attackAnimDict = config.GetString("Zombie", "AttackAnimDict", _attackAnimDict);
            _attackAnimName = config.GetString("Zombie", "AttackAnimName", _attackAnimName);
            if (string.IsNullOrWhiteSpace(_attackAnimDict))
            {
                _attackAnimDict = "melee@unarmed@streamed_core";
            }

            if (string.IsNullOrWhiteSpace(_attackAnimName))
            {
                _attackAnimName = "heavy_punch_a";
            }

            _feedAnimDict = config.GetString("Zombie", "FeedAnimDict", _feedAnimDict);
            _feedAnimName = config.GetString("Zombie", "FeedAnimName", _feedAnimName);
            if (string.IsNullOrWhiteSpace(_feedAnimDict))
            {
                _feedAnimDict = "amb@world_human_bum_wash@male@high@idle_a";
            }

            if (string.IsNullOrWhiteSpace(_feedAnimName))
            {
                _feedAnimName = "idle_b";
            }

            _sensingRange = Math.Max(10f, ReadFloat(config, "Zombie", "SensingRange", 90f));
            _targetScanIntervalMs = Math.Max(250, config.GetInt("Zombie", "TargetScanIntervalMs", 2000));
            _packCallRadius = Math.Max(0f, ReadFloat(config, "Zombie", "PackCallRadius", 30f));
            _hunterBlipEnabled = config.GetBool("Zombie", "HunterBlipEnabled", false);

            // PR 6: desempenho - atualizacoes distribuídas de IA por zumbi
            _engagedUpdateMs = Math.Max(100, config.GetInt("Zombie", "EngagedUpdateMs", 250));
            _distantIdleUpdateMs = Math.Max(500, config.GetInt("Zombie", "DistantIdleUpdateMs", 2000));
            _maxUpdatesPerTick = Math.Max(1, config.GetInt("Zombie", "MaxUpdatesPerTick", 12));
            _distantThreshold = Math.Max(10f, ReadFloat(config, "Zombie", "DistantThreshold", 120f));
            _updateIndex = 0;

            _lastSpawnAttemptMs = Environment.TickCount;
            _lastTelemetryMs = _lastSpawnAttemptMs;

            _noiseManager = _context.Services.Resolve<NoiseManager>();
            _populationDirector = _context.Services.Resolve<IPopulationDirector>();
            _infectionManager = _context.Services.Resolve<InfectionManager>();

            EnsureRelationship();

            Logger.Info(
                "Zombie system initialized (max={0}, target={1}, ambient={2}, batch={3}, infection={4}).",
                _spawnerConfig.MaxGlobal,
                TargetPopulation,
                _spawnerConfig.AmbientSpawnEnabled,
                _spawnQueueBatchSize,
                _infectionManager != null ? _infectionManager.IsEnabled : false);
        }

        /// <inheritdoc />
        public void Tick()
        {
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists())
            {
                return;
            }

            var nowMs = (long)Environment.TickCount;

            _targetScansThisTick = 0;

            UpdateZombies(player, nowMs);
            TrySpawn(player, nowMs);
            LogPopulationTelemetry(player, nowMs);
        }

        /// <inheritdoc />
        public void Shutdown()
        {
            var removed = ClearAll();
            ClearHunterBlips();
            Logger.Info("Zombie system shut down (removed {0} zombies).", removed);
        }

        /// <summary>
        /// Debug helper: attempts to spawn <paramref name="count"/> zombies
        /// near the player immediately, bypassing the ambient spawn interval.
        /// </summary>
        public int SpawnZombiesNearPlayer(int count)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists())
            {
                return 0;
            }

            var nowMs = (long)Environment.TickCount;
            var playerPos = ToWorld(player.Position);
            if (IsMapSafeZone(playerPos)) return 0;
            var spawned = 0;

            for (var i = 0; i < count; i++)
            {
                if (AliveCount >= TargetPopulation || AvailableSpawnHeadroom <= 0 || _spawnPipeline.QueuedCount > 0)
                {
                    break;
                }

                if (!TryPickSpawn(player, playerPos, out var position))
                {
                    break;
                }

                if (IsSafePosition(position))
                {
                    continue;
                }

                if (IsNearBuildable(position))
                {
                    continue;
                }

                if (_spawnPipeline.HasPending || _spawnPipeline.QueuedCount > 0)
                {
                    break;
                }

                var typeConfig = PickType();
                if (typeConfig == null || !_spawnPipeline.BeginPending(typeConfig, position, false, -1, nowMs, TryPickAmbientModel(player, playerPos)))
                {
                    break;
                }

                if (!FinishPipeline(playerPos, nowMs))
                {
                    break;
                }

                // Debug spawns pay no kill XP (see ShouldGrantKillXp).
                try
                {
                    if (_instances.Count > 0)
                        _instances[_instances.Count - 1].Entity.Status.IsDebugSpawn = true;
                }
                catch { }

                spawned++;
            }

            return spawned;
        }

        /// <summary>
        /// Seeds <paramref name="count"/> zombies through the shared spawn ring,
        /// bypassing the ambient spawn interval so the world-infection system can
        /// populate remote areas that have no civilians to convert. Honors the
        /// global cap and the per-location rules; returns how many spawned.
        /// </summary>
        public int SeedZombiesFromInfection(int count)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists())
            {
                return 0;
            }

            var nowMs = (long)Environment.TickCount;
            var playerPos = ToWorld(player.Position);
            if (IsMapSafeZone(playerPos) || IsPlayerAirborne(player, playerPos))
            {
                return 0;
            }
            var spawned = 0;

            for (var i = 0; i < count; i++)
            {
                if (AvailableSpawnHeadroom <= 0 || _spawnPipeline.QueuedCount > 0)
                {
                    break;
                }

                if (!TryPickSpawn(player, playerPos, out var position))
                {
                    break;
                }

                if (IsSafePosition(position))
                {
                    continue;
                }

                if (IsNearBuildable(position))
                {
                    continue;
                }

                if (_spawnPipeline.HasPending || _spawnPipeline.QueuedCount > 0)
                {
                    break;
                }

                var typeConfig = PickType();
                if (typeConfig == null || !_spawnPipeline.BeginPending(typeConfig, position, false, -1, nowMs))
                {
                    break;
                }

                if (!FinishPipeline(playerPos, nowMs))
                {
                    break;
                }

                spawned++;
            }

            return spawned;
        }

        /// <summary>
        /// Queues one zombie of the given type at a fixed position (used by
        /// hordes and events). The spawn is performed lazily through the model
        /// loading pipeline, so this never blocks the main thread.
        /// </summary>
        private bool IsMapSafeZone(WorldPosition pos)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                return _zoneManager != null && Zones.ZonePolicy.IsSafePosition(pos, _zoneManager.Zones);
            }
            catch { return false; }
        }

        private bool IsSafePosition(WorldPosition pos)
        {
            if (IsMapSafeZone(pos)) return true;
            try
            {
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                return _shelterManager != null && _shelterManager.IsInTentSafezone(pos);
            }
            catch { return false; }
        }

        public bool QueueSpawn(ZombieType type, WorldPosition position, bool isHordeMember, int hordeId = -1)
        {
            return _spawnPipeline.Enqueue(GetTypeConfig(type), position, isHordeMember, hordeId, AliveCount, _spawnerConfig.MaxGlobal);
        }

        private bool FinishPipeline(WorldPosition playerPos, long nowMs)
        {
            if (!_spawnPipeline.TryFinish(nowMs, out var spawn))
            {
                return false;
            }
            // Cap re-check at materialization: headroom evaporates between
            // enqueue (budget ok) and model-ready ticks. Corpses don't hold
            // slots; the single in-flight pending slot does.
            if (AvailableSpawnHeadroom <= 0)
            {
                _spawnPipeline.ReportFailure(spawn.HordeId);
                return false;
            }
            if (!IsSpawnLegal(spawn.Position))
            {
                _spawnPipeline.ReportFailure(spawn.HordeId);
                return false;
            }
            var ped = TryCreatePed(spawn.Model.NativeModel, spawn.Position, spawn.Heading);
            if (ped == null)
            {
                Logger.Debug("Failed to create zombie ped at {0}.", spawn.Position);
                _spawnPipeline.ReportFailure(spawn.HordeId);
                return false;
            }
            SpawnInstance(ped, spawn.Position, spawn.TypeConfig, nowMs, spawn.IsHordeMember, spawn.HordeId);
            return true;
        }

        /// <summary>Free global slots counting living, queued and in-flight.</summary>
        private int GetSpawnHeadroom()
        {
            int pending = 0;
            try { pending = _spawnPipeline.HasPending ? 1 : 0; } catch { }
            int queued = 0;
            try { queued = _spawnPipeline.QueuedCount; } catch { }
            return Math.Max(0, _spawnerConfig.MaxGlobal - AliveCount - queued - pending);
        }

        /// <summary>
        /// Converts an existing game ped into a tracked zombie in place. The
        /// ped keeps its model (the civilian that "turns"), but it is handed to
        /// the zombie relationship group, cleared of its scripted tasks and
        /// driven by the zombie FSM. Returns the new zombie id, or -1 when the
        /// ped is not convertible (already a zombie, world at cap, no type).
        /// </summary>
        public int ConvertPed(Ped ped)
        {
            if (ped == null || !ped.Exists() || _pedHandles.Contains(ped.Handle))
            {
                return -1;
            }

            if (!IsConvertible(ped))
            {
                return -1;
            }

            var nowMs = (long)Environment.TickCount;

            if (AvailableSpawnHeadroom <= 0)
            {
                return -1;
            }

            var typeConfig = PickType();
            if (typeConfig == null && _typeConfigs.Length > (int)ZombieType.Walker)
            {
                typeConfig = _typeConfigs[(int)ZombieType.Walker];
            }

            if (typeConfig == null)
            {
                return -1;
            }

            var position = ToWorld(ped.Position);

            // Safe ground never converts, no matter the caller.
            if (IsProtectedPosition(position))
            {
                return -1;
            }

            var status = new ZombieStatus(_nextId++, typeConfig.Type, position, nowMs)
            {
                MaxHealth = typeConfig.MaxHealth,
                Health = typeConfig.MaxHealth
            };

            try
            {
                ApplyPedSetup(ped, typeConfig);
                Function.Call(Hash.CLEAR_PED_TASKS_IMMEDIATELY, ped);
            }
            catch (Exception ex)
            {
                // Setup is best-effort: a cosmetic failure must never block the
                // conversion, so the ped is still handed to the zombie FSM below.
                Logger.Debug("Failed to prepare converted ped {0}: {1}", ped.Handle, ex.Message);
            }

            var entity = new ZombieEntity(ped, status, typeConfig.AI, _context.Logger)
            {
                AttackDamage = typeConfig.AttackDamage,
                AttackRange = typeConfig.AI.AttackRange,
                MovementClipSet = typeConfig.MovementClipSet,
                AttackAnimDict = _attackAnimDict,
                AttackAnimName = _attackAnimName,
                FeedAnimDict = _feedAnimDict,
                FeedAnimName = _feedAnimName,
                JumpAttackChance = typeConfig.JumpAttackChance,
                GrabChance = typeConfig.GrabChance,
                PlayAudio = typeConfig.PlayAudio,
                AudioEnabled = _zombieAudioEnabled,
                ScreamSpeech = typeConfig.ScreamSpeech,
                ScreamSpeechParam = typeConfig.ScreamSpeechParam,
                MuteSpeech = typeConfig.MuteSpeech,
                SpeechMuteMs = typeConfig.SpeechMuteMs,
                IdleMoanChance = typeConfig.IdleMoanChance,
                IdleMoanIntervalMs = typeConfig.IdleMoanIntervalMs,
                AttackImpactSound = typeConfig.AttackImpactSound,
                DeathMoanSound = typeConfig.DeathMoanSound,
                HuntAudioPitchVariation = typeConfig.HuntAudioPitchVariation
            };

            var instance = new ZombieInstance(entity, new ZombieAI(typeConfig.AI), typeConfig);
            _instances.Add(instance);
            _pedHandles.Add(ped.Handle);
            _population.RegisterSpawn(position);

            Logger.Debug("Converted ped {0} into zombie {1} ({2}) at {3}.", ped.Handle, status.Id, typeConfig.Type, position);
            return status.Id;
        }

        /// <summary>
        /// Last-line defense for every conversion path: never the player, a
        /// corpse, an animal, a mission ped or a registered survivor. Callers
        /// filter too, but ConvertPed is public so the guards live here.
        /// </summary>
        private bool IsConvertible(Ped ped)
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player != null && player.Exists() && ped.Handle == player.Handle) return false;
            }
            catch { }
            try
            {
                if (ped.IsDead || !ped.IsOnFoot) return false;
            }
            catch { }
            try
            {
                if (World.AnimalPed.IsAnimal(ped)) return false;
            }
            catch { }
            try
            {
                if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, ped)) return false;
            }
            catch { }
            try
            {
                if (_survivorManager == null) _survivorManager = _context.Services.Resolve<Survivors.SurvivorManager>();
                if (_survivorManager != null && _survivorManager.IsSurvivor(ped.Handle)) return false;
            }
            catch { }
            return true;
        }

        /// <summary>
        /// True on protected ground: safe zones and tent radius never
        /// convert, regardless of which system requested it.
        /// </summary>
        public bool IsProtectedPosition(WorldPosition position)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null && Zones.ZonePolicy.IsSafePosition(position, _zoneManager.Zones)) return true;
            }
            catch { }
            try
            {
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                if (_shelterManager != null && _shelterManager.IsInTentSafezone(position)) return true;
            }
            catch { }
            return false;
        }

        /// <summary>Orçamento de escaneamento de alvos por tick.</summary>
        private bool CanScanTarget()
        {
            if (_targetScansThisTick >= MaxTargetScansPerTick) return false;
            _targetScansThisTick++;
            return true;
        }

        /// <summary>
        /// Full spawn legality for a fixed position: not protected, not
        /// buildable, not inside a spawn block. Ambient parity for hordes,
        /// events and re-queues.
        /// </summary>
        public bool IsSpawnLegal(WorldPosition position)
        {
            if (IsProtectedPosition(position)) return false;
            if (IsNearBuildable(position)) return false;
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null && _zoneManager.IsSpawnBlocked(position)) return false;
            }
            catch { }
            return true;
        }

        /// <summary>Returns the current status of the zombie, or null when gone.</summary>
        public ZombieStatus GetStatus(int id)
        {
            foreach (var instance in _instances)
            {
                if (instance.Entity.Status.Id == id)
                {
                    return instance.Entity.Status;
                }
            }

            return null;
        }

        /// <summary>Lightweight snapshot for progression kill tracking.</summary>
        public List<ZombieSnapshot> GetSnapshots()
        {
            var list = new List<ZombieSnapshot>(_instances.Count);
            foreach (var instance in _instances)
            {
                var status = instance.Entity?.Status;
                if (status == null) continue;
                list.Add(new ZombieSnapshot
                {
                    Id = status.Id,
                    Type = status.Type.ToString(),
                    IsDead = status.State == ZombieState.Dead,
                    SpawnTimeMs = status.SpawnTimeMs,
                    Position = status.Position,
                    FinalDeath = status.State == ZombieState.Dead && !status.HasScheduledRevive,
                    IsDebugSpawn = status.IsDebugSpawn
                });
            }
            return list;
        }

        /// <summary>Whether a zombie with the given id is still in the world.</summary>
        public bool HasZombie(int id)
        {
            return GetStatus(id) != null;
        }

        /// <summary>Whether the given game ped is already tracked as a zombie.</summary>
        public bool IsPedConverted(Ped ped)
        {
            return ped != null && _pedHandles.Contains(ped.Handle);
        }

        /// <summary>Whether the zombie is currently pursuing the player.</summary>
        public bool IsEngaged(int id)
        {
            var status = GetStatus(id);
            return status != null
                && (status.State == ZombieState.Investigating
                    || status.State == ZombieState.Chasing
                    || status.State == ZombieState.Attacking
                    || status.State == ZombieState.Searching);
        }

        /// <summary>Updates a zombie's horde membership and follow point.</summary>
        public void SetHordeFlags(int id, bool isHordeMember, WorldPosition? followPoint)
        {
            var status = GetStatus(id);
            if (status == null)
            {
                return;
            }

            status.IsHordeMember = isHordeMember;
            status.FollowPoint = followPoint;
        }

        /// <summary>Removes all zombies from the world; returns how many were removed.</summary>
        public int ClearAll()
        {
            var count = _instances.Count;

            for (var i = _instances.Count - 1; i >= 0; i--)
            {
                _instances[i].Entity.Delete();
            }

            _instances.Clear();
            _population.Clear();
            _pedHandles.Clear();
            _spawnPipeline.Clear();
            ClearHunterBlips();

            if (count > 0)
            {
                Logger.Info("Cleared {0} zombies.", count);
            }

            return count;
        }

        /// <summary>
        /// Periodic state histogram for diagnosis: how many zombies are in each
        /// FSM state and how far the surviving ones are from the player. Logs at
        /// Info on a slow cadence so an empty-area or attack failure is visible
        /// in the log without spamming it.
        /// </summary>
        private void LogPopulationTelemetry(Ped player, long nowMs)
        {
            if (_instances.Count == 0)
            {
                return;
            }

            if (Core.GameClock.ElapsedMs(nowMs, _lastTelemetryMs) < PopulationTelemetryIntervalMs)
            {
                return;
            }

            _lastTelemetryMs = nowMs;

            var idle = 0;
            var investigating = 0;
            var chasing = 0;
            var attacking = 0;
            var searching = 0;
            var dead = 0;

            var playerPos = ToWorld(player.Position);
            var distanceSum = 0f;

            foreach (var instance in _instances)
            {
                switch (instance.Entity.Status.State)
                {
                    case ZombieState.Idle:
                        idle++;
                        break;
                    case ZombieState.Investigating:
                        investigating++;
                        break;
                    case ZombieState.Chasing:
                        chasing++;
                        break;
                    case ZombieState.Attacking:
                        attacking++;
                        break;
                    case ZombieState.Searching:
                        searching++;
                        break;
                    case ZombieState.Dead:
                        dead++;
                        break;
                }

                distanceSum += instance.Entity.Status.Position.DistanceTo(playerPos);
            }

            Logger.Debug(
                "Zombie telemetry ({0} active): idle={1}, investigating={2}, chasing={3}, attacking={4}, searching={5}, dead={6}, avgDist={7:F1}m.",
                _instances.Count,
                idle,
                investigating,
                chasing,
                attacking,
                searching,
                dead,
                distanceSum / _instances.Count);
        }

        private void UpdateZombies(Ped player, long nowMs)
        {
            var playerPos = ToWorld(player.Position);
            float hour = 12f;
            try { hour = (float)GTA.World.CurrentTimeOfDay.TotalHours; } catch { }
            _zombieSoundsThisTick = 0;

            var toUpdate = new List<ZombieInstance>();

            // Primeira passagem: remover invalidos, sincronizar posicao e selecionar
            // zumbis para atualizacao de AI completa (distribuida por tick)
            for (var i = _instances.Count - 1; i >= 0; i--)
            {
                var instance = _instances[i];
                var entity = instance.Entity;
                var status = entity.Status;

                if (!entity.IsValid)
                {
                    bool wasAlive = status.State != ZombieState.Dead;
                    var lastPos = status.Position;
                    var lastType = status.Type;
                    bool wasHorde = status.IsHordeMember;
                    int wasHordeId = status.HordeId;
                    RemoveAt(i);
                    if (wasAlive && AliveCount < _spawnerConfig.MaxGlobal
                        && !IsSafePosition(lastPos) && !IsNearBuildable(lastPos)
                        && IsSpawnLegal(lastPos)
                        && lastPos.DistanceTo(playerPos) >= _spawnerConfig.MinSpawnDistance)
                    {
                        QueueSpawn(lastType, lastPos, wasHorde, wasHordeId);
                    }
                    continue;
                }

                // Sempre sincroniza do jogo para manter posicao atualizada (barato)
                entity.SyncFromGame(nowMs);
                if (status.State != ZombieState.Dead)
                {
                    bool onFire = false;
                    try { onFire = entity.Ped != null && entity.Ped.IsOnFire; } catch { }
                    if (onFire) status.Health = 0;
                }
                UpdateHunterBlip(status, entity.Ped, playerPos);

                // Decide se este zumbi recebe AI completa neste tick
                bool isEngaged = status.State == ZombieState.Investigating
                    || status.State == ZombieState.Chasing
                    || status.State == ZombieState.Attacking
                    || status.State == ZombieState.Searching;

                float distToPlayer = status.Position.DistanceTo(playerPos);
                bool isDistant = distToPlayer > _distantThreshold;
                long updateInterval = isEngaged ? _engagedUpdateMs
                    : isDistant ? _distantIdleUpdateMs : _distantIdleUpdateMs;

                bool dueForUpdate = Core.GameClock.ElapsedMs(nowMs, status.LastAIUpdateMs) >= updateInterval;

                if (dueForUpdate)
                {
                    toUpdate.Add(instance);
                    status.LastAIUpdateMs = nowMs;
                }
                else
                {
                    // Nao eh hora de atualizar AI completa: mantem estado minimo
                    continue;
                }
            }

            // Segunda passagem: atualizacao completa de AI apenas para os selecionados
            int updated = 0;
            for (var i = 0; i < toUpdate.Count && updated < _maxUpdatesPerTick; i++)
            {
                var instance = toUpdate[i];
                var entity = instance.Entity;
                var status = entity.Status;

                var target = _targetSelector.ResolveTarget(instance, player, nowMs);
                var perception = BuildPerception(instance, target, nowMs);
                status.DamageDealtScale = PlayerCombatTakenScale(player, target);
                instance.AI.Update(status, perception, nowMs);

                var nightJumpChance = Math.Min(1.0, instance.TypeConfig.JumpAttackChance * ZombieNightPolicy.NightFactor(hour, instance.TypeConfig.NightTackleMult));
                var roll = (nightJumpChance > 0 || instance.TypeConfig.GrabChance > 0) ? _random.NextDouble() : 1.0;
                entity.JumpAttackChance = nightJumpChance;
                entity.ApplyState(instance.AI, target, nowMs, roll);
                MaybeScheduleRevive(instance, nowMs);
                MaybeRevive(instance, playerPos, nowMs);
                if (status.State == ZombieState.Attacking && !status.PackHowled)
                {
                    status.PackHowled = true;
                    if (_noiseManager != null
                        && (!status.HasScreamCooldown
                            || Core.GameClock.ElapsedMs(nowMs, status.NextScreamMs) >= 0))
                    {
                        status.NextScreamMs = nowMs + instance.TypeConfig.ScreamCooldownMs;
                        status.HasScreamCooldown = true;
                        try
                        {
                            _noiseManager.Emit(Noise.NoiseType.Scream, status.Position, _packCallRadius);
                            QueueScreamAudio(instance);
                        }
                        catch { }
                    }
                }
                else if (status.State != ZombieState.Attacking)
                {
                    status.PackHowled = false;
                }
                if (status.TargetIsDead && instance.Target != null)
                {
                    if (!status.HasFeedingSince)
                    {
                        status.FeedingSinceMs = nowMs;
                        status.HasFeedingSince = true;
                    }
                    else if (Core.GameClock.ElapsedMs(nowMs, status.FeedingSinceMs) >= instance.TypeConfig.AI.FeedTimeoutMs)
                    {
                        _targetSelector.ClearTarget(instance);
                    }
                }
                else
                {
                    status.FeedingSinceMs = 0;
                    status.HasFeedingSince = false;
                }
                if (entity.ConsumeGrabbedPlayer())
                {
                    try
                    {
                        if (_survivalManager == null) _survivalManager = _context.Services.Resolve<Survival.SurvivalManager>();
                        _survivalManager?.ApplyGrabEffects();
                    }
                    catch { }
                }
                MaybeBiteTurn(instance, target, player);

                if (instance.LastClipState != status.State)
                {
                    instance.ClipSetApplied = false;
                    instance.LastClipState = status.State;
                }

                if (!instance.ClipSetApplied)
                {
                    TryApplyClipSet(instance);
                }

                MaybeScream(instance, nowMs);
                if (!ZombieAudioPolicy.IsVocalState(status.State))
                {
                    status.PendingScreamAudio = false;
                }

                if (!ZombieAudioPolicy.IsVocalState(status.State))
                {
                    entity.TryPlayIdleMoan(nowMs);
                }

                float audioDistance = status.Position.DistanceTo(playerPos);
                if (status.PendingScreamAudio && audioDistance <= _sensingRange)
                {
                    _screamAudioCandidates.Add(instance);
                }
                if (audioDistance <= _sensingRange && entity.CanPlayHuntAudio(nowMs))
                {
                    _huntAudioCandidates.Add(instance);
                }

                var isEngagedNow = status.State == ZombieState.Investigating
                    || status.State == ZombieState.Chasing
                    || status.State == ZombieState.Attacking
                    || status.State == ZombieState.Searching;

                long? lastLootMs = null;
                try
                {
                    if (_lootManager == null) _lootManager = _context.Services.Resolve<Loot.LootManager>();
                    long lootedMs;
                    if (_lootManager != null && _lootManager.TryGetLastLootedMs(entity.OriginalPedHandle, out lootedMs))
                    {
                        lastLootMs = lootedMs;
                    }
                }
                catch { }
                long? lastSeenMs = status.HasBeenSeen ? (long?)status.LastSeenMs : null;
                bool shouldDespawn = ZombieDespawnPolicy.ShouldDespawn(
                    _despawnConfig,
                    nowMs,
                    status,
                    playerPos,
                    isEngagedNow,
                    false,
                    status.IsHordeMember,
                    lastSeenMs,
                    lastLootMs);
                if (shouldDespawn)
                {
                    bool onScreen = IsOnScreen(entity.Ped);
                    if (onScreen)
                    {
                        status.LastSeenMs = nowMs;
                        status.HasBeenSeen = true;
                        lastSeenMs = nowMs;
                    }
                    shouldDespawn = ZombieDespawnPolicy.ShouldDespawn(
                        _despawnConfig,
                        nowMs,
                        status,
                        playerPos,
                        isEngagedNow,
                        onScreen,
                        status.IsHordeMember,
                        lastSeenMs,
                        lastLootMs);
                }
                if (shouldDespawn)
                {
                    RemoveAt(_instances.IndexOf(instance));
                }
                _population.RefreshPositions(new[] { status.Position });
                updated++;
            }

            // Se nao atualizamos todos os devidos, avanca o indice para o proximo tick
            // pegar os restantes (round-robin leve)
            if (toUpdate.Count > updated)
            {
                _updateIndex = (_updateIndex + 1) % _instances.Count;
            }

            PlayScheduledZombieAudio(nowMs);
            RefreshPopulation();
        }

        private static void QueueScreamAudio(ZombieInstance instance)
        {
            if (instance != null
                && instance.TypeConfig.ScreamRadius > 0f
                && instance.Entity.AudioEnabled
                && instance.Entity.PlayAudio
                && !string.IsNullOrWhiteSpace(instance.Entity.ScreamSpeech))
            {
                instance.Entity.Status.PendingScreamAudio = true;
            }
        }

        private void PlayScheduledZombieAudio(long nowMs)
        {
            if (!_zombieAudioEnabled) return;

            // Gritos têm prioridade máxima: um por tick, respeitando o cooldown
            // global e evitando repetição do mesmo som entre zumbis diferentes.
            if (_screamAudioCandidates.Count > 0
                && ZombieAudioPolicy.CanPlay(
                    nowMs, _lastZombieAudioMs, _hasPlayedZombieAudio, _zombieAudioGlobalCooldownMs))
            {
                var scream = _screamAudioCandidates[0];
                _screamAudioCandidates.Clear();
                if (scream.Entity.IsValid
                    && !ZombieAudioPolicy.IsRecentSound(
                        scream.Entity.ScreamSpeech ?? string.Empty,
                        _globalRecentSoundIds,
                        MaxGlobalRecentSoundIds)
                    && scream.Entity.TryPlayScreamAudio(nowMs))
                {
                    scream.Entity.Status.PendingScreamAudio = false;
                    _lastZombieAudioMs = nowMs;
                    _hasPlayedZombieAudio = true;
                    _zombieSoundsThisTick++;
                    RegisterGlobalSound(scream.Entity.ScreamSpeech);
                }
            }
            else
            {
                _screamAudioCandidates.Clear();
            }

            // Sons de caça: até MaxZombieSoundsPerTick por tick, respeitando
            // o cooldown individual de cada zumbi (CanPlayHuntAudio já filtra
            // pelo intervalo de 5s por zumbi) e evitando repetição global.
            for (var i = 0; i < _huntAudioCandidates.Count && _zombieSoundsThisTick < MaxZombieSoundsPerTick; i++)
            {
                var hunt = _huntAudioCandidates[i];
                if (!hunt.Entity.IsValid) continue;
                if (hunt.Entity.TryPlayHuntAudio(nowMs))
                {
                    _zombieSoundsThisTick++;
                    // Atualiza o cooldown global apenas para evitar spam absoluto.
                    _lastZombieAudioMs = nowMs;
                    _hasPlayedZombieAudio = true;
                    RegisterGlobalSound("PAIN");
                }
            }
            _huntAudioCandidates.Clear();
        }

        /// <summary>
        /// Re-syncs the density tracker with live instance positions so the
        /// local spawn cap follows migrating zombies instead of their stale
        /// spawn points. Corpses don't vote: a kill site must not suppress
        /// fresh spawns through its 60s cleanup window.
        /// </summary>
        private void RefreshPopulation()
        {
            try
            {
                var positions = new List<WorldPosition>(_instances.Count);
                foreach (var instance in _instances)
                {
                    try
                    {
                        var status = instance?.Entity?.Status;
                        if (status == null || status.State == ZombieState.Dead) continue;
                        positions.Add(status.Position);
                    }
                    catch { }
                }
                _population.RefreshPositions(positions);
            }
            catch { }
        }

        /// <summary>
        /// Whether the player slips by unseen: behind the zombie's frontal
        /// arc, quiet (no sprint, shots or engine) and outside reveal range.
        /// Noise-driven investigation still applies separately.
        /// </summary>
        private bool IsSneakingPast(ZombieInstance instance, Ped target, float distance, ZombieAIConfig aiConfig)
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return false;
                if (target == null || !target.Exists() || target.Handle != player.Handle) return false;
                bool noisy = player.IsSprinting || player.IsShooting;
                try { if (player.IsInVehicle()) noisy = true; } catch { }
                var zped = instance.Entity.Ped;
                if (zped == null || !zped.Exists()) return false;
                var status = instance.Entity.Status;
                float bearing = SneakPolicy.AngleTo(status.Position.X, status.Position.Y, target.Position.X, target.Position.Y);
                float diff = SneakPolicy.FacingDifference(zped.Heading, bearing);
                return SneakPolicy.IsHidden(diff, distance, aiConfig.SneakArcDeg, aiConfig.SneakRevealDistance, noisy);
            }
            catch { return false; }
        }

        /// <summary>
        /// Schedules get-up-again once per death. Only clean kills roll;
        /// headshots, fire and explosions stay dead.
        /// </summary>
        private void MaybeScheduleRevive(ZombieInstance instance, long nowMs)
        {
            var status = instance.Entity.Status;
            if (status.State != ZombieState.Dead || status.DeathProcessed) return;
            status.DeathProcessed = true;
            try
            {
                var kind = ClassifyKill(instance.Entity.Ped);
                if (RevivePolicy.ShouldRevive(_random.NextDouble(), kind, status.ReviveCount, _reviveConfig))
                {
                    status.ReviveAtMs = nowMs + _reviveConfig.DelayMs;
                    status.HasScheduledRevive = true;
                    Logger.Debug("Zombie {0} will get up ({1}).", status.Id, kind);
                }
            }
            catch (Exception ex) { Logger.Debug("Revive schedule failed: {0}", ex.Message); }
        }

        private static readonly HashSet<WeaponHash> ExplosiveCauses = new HashSet<WeaponHash>
        {
            WeaponHash.Grenade, WeaponHash.GrenadeLauncher, WeaponHash.RPG,
            WeaponHash.StickyBomb, WeaponHash.ProximityMine, WeaponHash.PipeBomb
        };

        private const int HeadBoneId = 31086;

        private static KillKind ClassifyKill(Ped ped)
        {
            try
            {
                if (ped == null || !ped.Exists()) return KillKind.Normal;
                if (ped.IsOnFire) return KillKind.Burning;
                var cause = ped.CauseOfDeath;
                if (cause == WeaponHash.Molotov || cause == WeaponHash.PetrolCan) return KillKind.Burning;
                if (ExplosiveCauses.Contains(cause)) return KillKind.Exploded;
                using (var bone = new OutputArgument())
                {
                    if (Function.Call<bool>(Hash.GET_PED_LAST_DAMAGE_BONE, ped, bone)
                        && bone.GetResult<int>() == HeadBoneId) return KillKind.Headshot;
                    Function.Call(Hash.CLEAR_PED_LAST_DAMAGE_BONE, ped);
                }
            }
            catch { }
            return KillKind.Normal;
        }

        /// <summary>
        /// Brings a scheduled corpse back up. Paused while the player is
        /// close so loot is never stolen mid-search.
        /// </summary>
        private void MaybeRevive(ZombieInstance instance, WorldPosition playerPos, long nowMs)
        {
            var status = instance.Entity.Status;
            if (status.State != ZombieState.Dead || !status.HasScheduledRevive) return;
            try
            {
                bool playerNear = status.Position.DistanceTo(playerPos) <= _reviveConfig.PauseRadiusM;
                status.ReviveAtMs = RevivePolicy.RearmAfterPause(
                    nowMs, status.ReviveAtMs, status.HasScheduledRevive, playerNear, 2000);
                if (!RevivePolicy.ReviveDue(nowMs, status.ReviveAtMs, status.HasScheduledRevive, playerNear)) return;
                var ped = instance.Entity.Ped;
                if (ped == null || !ped.Exists())
                {
                    status.ReviveAtMs = 0;
                    status.HasScheduledRevive = false;
                    return;
                }
                ped.Health = (int)Math.Max(1f, status.MaxHealth);
                status.Health = status.MaxHealth;
                status.State = ZombieState.Idle;
                status.ReviveCount++;
                status.ReviveAtMs = 0;
                status.HasScheduledRevive = false;
                status.DeathProcessed = false;
                status.AttackRequested = false;
                Logger.Debug("Zombie {0} got back up (#{1}).", status.Id, status.ReviveCount);
            }
            catch (Exception ex) { Logger.Debug("Revive failed: {0}", ex.Message); }
        }

        /// <summary>
        /// Turns a bitten civilian that dropped to the threshold fraction.
        /// Fires at most once per swing; never turns the player.
        /// </summary>
        private void MaybeBiteTurn(ZombieInstance instance, Ped target, Ped player)
        {
            var victim = instance.Entity.ConsumeAttackTarget();
            if (victim == null)
            {
                return;
            }

            if (_infectionManager == null || !_infectionManager.IsEnabled || !_infectionManager.BiteTurnEnabled)
            {
                try
                {
                    var me = GamePlayer.TryGetPed();
                    if (me != null && victim.Exists() && victim.Handle == me.Handle)
                    {
                        UI.Notify.Show("Mordido! (infeccao OFF)");
                    }
                }
                catch { }
                return;
            }

            try
            {
                if (!victim.Exists() || victim.IsDead || victim.IsRagdoll)
                {
                    return;
                }

                if (player != null && victim.Handle == player.Handle)
                {
                    try { PlayerBitten?.Invoke(); } catch (Exception ex) { Logger.Debug("PlayerBitten failed: {0}", ex.Message); }
                    return;
                }

                if (IsPedConverted(victim))
                {
                    return;
                }

                try
                {
                    if (_survivorManager == null) _survivorManager = _context.Services.Resolve<Survivors.SurvivorManager>();
                    if (_survivorManager != null && _survivorManager.IsSurvivor(victim.Handle))
                    {
                        return;
                    }
                }
                catch { }

                var inVehicle = false;
                try
                {
                    var vehicle = victim.CurrentVehicle;
                    inVehicle = vehicle != null && vehicle.Exists();
                }
                catch (Exception)
                {
                    // Treat as on foot when the check itself fails.
                }

                if (inVehicle)
                {
                    return;
                }

                if (Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY, victim))
                {
                    return;
                }

                var maxHealth = victim.MaxHealth;
                if (maxHealth <= 0)
                {
                    return;
                }

                var fraction = (float)victim.Health / maxHealth;
                var headroom = AvailableSpawnHeadroom > 0;

                if (InfectionPolicy.ShouldBiteTurn(
                    _infectionManager.IsEnabled,
                    _infectionManager.BiteTurnEnabled,
                    _infectionManager.BiteTurnThreshold,
                    fraction,
                    victimIsPlayer: false,
                    victimConverted: false,
                    victimIsMissionEntity: false,
                    victimInVehicle: false,
                    headroom))
                {
                    ConvertPed(victim);
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Bite-to-turn failed: {0}", ex.Message);
            }
        }

        private ZombiePerception BuildPerception(ZombieInstance instance, Ped target, long nowMs)
        {
            var perception = new ZombiePerception();
            var status = instance.Entity.Status;
            var aiConfig = instance.TypeConfig.AI;

            if (target != null)
            {
                try
                {
                    if (target.Exists())
                    {
                        var targetPos = ToWorld(target.Position);
                        var zombiePos = status.Position;

                        perception.HasTarget = true;
                        perception.TargetPosition = targetPos;
                        perception.TargetDistance = zombiePos.DistanceTo(targetPos);

                        bool hasLos = CheckLineOfSight(status, instance.Entity.Ped, target, perception.TargetDistance, aiConfig, nowMs);
                        perception.CanSeeTarget = ZombieSight.CanAcquire(
                            perception.TargetDistance,
                            Math.Abs(targetPos.Z - zombiePos.Z),
                            hasLos,
                            aiConfig);
                        if (perception.CanSeeTarget)
                        {
                            if (IsSneakingPast(instance, target, perception.TargetDistance, aiConfig)) perception.CanSeeTarget = false;
                            else status.LastSeenTargetMs = nowMs;
                        }
                    }
                }
                catch (Exception)
                {
                    // A target that vanished mid-tick simply counts as no target.
                }
            }

            // A horde pull beats any ambient noise: the center wants the member.
            if (status.FollowPoint != null)
            {
                perception.HeardNoise = true;
                perception.NoisePosition = status.FollowPoint.Value;
            }
            else if (_noiseManager != null
                && _noiseManager.TryHearLoudest(
                    status.Position,
                    nowMs,
                    _noiseManager.HearingDistance,
                    out var heard,
                    out _))
            {
                perception.HeardNoise = true;
                perception.NoisePosition = heard.Position;
            }
            else if (target == null)
            {
                try
                {
                    if (_survivalManager == null) _survivalManager = _context.Services.Resolve<Survival.SurvivalManager>();
                    var scent = _survivalManager?.GetFreshScent(status.Position, 40f, nowMs);
                    if (scent != null)
                    {
                        perception.HeardNoise = true;
                        perception.NoisePosition = scent.Value;
                    }
                }
                catch { }
            }

            return perception;
        }

        private void MaybeScream(ZombieInstance instance, long nowMs)
        {
            var typeConfig = instance.TypeConfig;
            if (typeConfig.ScreamRadius <= 0f || _noiseManager == null)
            {
                return;
            }

            var status = instance.Entity.Status;
            if (status.State != ZombieState.Chasing && status.State != ZombieState.Attacking)
            {
                return;
            }

            if (status.HasScreamCooldown
                && Core.GameClock.ElapsedMs(nowMs, status.NextScreamMs) < 0)
            {
                return;
            }

            _noiseManager.Emit(Extinction.Noise.NoiseType.Scream, status.Position, typeConfig.ScreamRadius);
            status.NextScreamMs = nowMs + typeConfig.ScreamCooldownMs;
            status.HasScreamCooldown = true;
            QueueScreamAudio(instance);
        }

        private void TrySpawn(Ped player, long nowMs)
        {
            var playerPos = ToWorld(player.Position);

            // Horde/event and debug queued spawns are always processed; only the
            // ambient auto-spawner is optional (off when infection drives the world).
            ProcessSpawnWork(playerPos, nowMs);
            if (_spawnPipeline.HasPending || _spawnPipeline.QueuedCount > 0)
            {
                return;
            }

            bool infectionDriving = _infectionManager != null && _infectionManager.IsTotalInfectionActive;
            if (!_spawnerConfig.AmbientSpawnEnabled &&
                !(_spawnerConfig.AmbientWithInfection && infectionDriving))
            {
                return;
            }

            // Allow zombies to spawn around the player's base tent perimeter;
            // only block spawning entirely inside map-level Threat=Safe zones.
            // Candidate checks still keep spawns outside the tent radius.
            if (IsMapSafeZone(playerPos))
            {
                return;
            }

            if (Core.GameClock.ElapsedMs(nowMs, _lastSpawnAttemptMs) < _spawnerConfig.SpawnIntervalMs)
            {
                return;
            }

            _lastSpawnAttemptMs = nowMs;

            if (AliveCount >= TargetPopulation)
            {
                return;
            }

            // Try a normal ambient spawn first.
            if (TryPickSpawn(player, playerPos, out var position))
            {
                if (!IsSafePosition(position) && !IsNearBuildable(position))
                {
                    SpawnAmbient(typeConfig: PickType(), position, playerPos, nowMs);
                    return;
                }
            }

            // Proximity boost: when few zombies are near the player, relax the
            // minimum spawn distance so zombies appear closer and faster.
            if (_spawnerConfig.ProximityBoostEnabled)
            {
                int nearCount = HostilesNear(playerPos, _spawnerConfig.ProximityRadiusM);
                if (nearCount < _spawnerConfig.ProximityMinZombies)
                {
                    if (TryPickSpawnProximity(player, playerPos, out position))
                    {
                        if (!IsSafePosition(position) && !IsNearBuildable(position))
                        {
                            SpawnAmbient(typeConfig: PickType(), position, playerPos, nowMs);
                            return;
                        }
                    }
                }
            }
        }

        private void SpawnAmbient(ZombieTypeConfig typeConfig, WorldPosition position, WorldPosition playerPos, long nowMs)
        {
            if (typeConfig == null) return;
            if (!_spawnPipeline.BeginPending(typeConfig, position, false, -1, nowMs, TryPickAmbientModel(playerPos))) return;
            FinishPipeline(playerPos, nowMs);
        }

        private Model TryPickAmbientModel(WorldPosition playerPos)
        {
            var player = GamePlayer.TryGetPed();
            return TryPickAmbientModel(player, playerPos);
        }

        /// <summary>
        /// Advances the shared spawn pipeline: finishes whatever in-flight model
        /// load exists, then starts queued horde/event members until the batch
        /// budget is used or a model load needs more time. Ambient spawning is
        /// only considered once this work is fully drained, so a horde queue no
        /// longer starves ambient spawns or vice versa.
        /// </summary>
        private void ProcessSpawnWork(WorldPosition playerPos, long nowMs)
        {
            for (var i = 0; i < _spawnQueueBatchSize; i++)
            {
                if (_spawnPipeline.HasPending)
                {
                    if (FinishPipeline(playerPos, nowMs))
                    {
                        continue;
                    }

                    return;
                }

                if (!_spawnPipeline.TryDequeue(out var request))
                {
                    return;
                }

                if (!_spawnPipeline.BeginPending(request.Config, request.Position, request.IsHordeMember, request.HordeId, nowMs))
                {
                    _spawnPipeline.ReportFailure(request.HordeId);
                    continue;
                }

                if (FinishPipeline(playerPos, nowMs))
                {
                    continue;
                }

                return;
            }
        }

        private void RaiseSpawnFailure(int hordeId)
        {
            if (hordeId >= 0)
            {
                HordeMemberSpawned?.Invoke(hordeId, -1);
            }
        }

        private void SpawnInstance(Ped ped, WorldPosition position, ZombieTypeConfig typeConfig, long nowMs, bool isHordeMember, int hordeId = -1)
        {
            var status = new ZombieStatus(_nextId++, typeConfig.Type, position, nowMs)
            {
                MaxHealth = typeConfig.MaxHealth,
                Health = typeConfig.MaxHealth,
                IsHordeMember = isHordeMember,
                HordeId = hordeId
            };

            ApplyPedSetup(ped, typeConfig);

            var entity = new ZombieEntity(ped, status, typeConfig.AI, _context.Logger)
            {
                AttackDamage = typeConfig.AttackDamage,
                AttackRange = typeConfig.AI.AttackRange,
                MovementClipSet = typeConfig.MovementClipSet,
                AttackAnimDict = _attackAnimDict,
                AttackAnimName = _attackAnimName,
                FeedAnimDict = _feedAnimDict,
                FeedAnimName = _feedAnimName,
                JumpAttackChance = typeConfig.JumpAttackChance,
                GrabChance = typeConfig.GrabChance,
                PlayAudio = typeConfig.PlayAudio,
                AudioEnabled = _zombieAudioEnabled,
                ScreamSpeech = typeConfig.ScreamSpeech,
                ScreamSpeechParam = typeConfig.ScreamSpeechParam,
                MuteSpeech = typeConfig.MuteSpeech,
                SpeechMuteMs = typeConfig.SpeechMuteMs,
                IdleMoanChance = typeConfig.IdleMoanChance,
                IdleMoanIntervalMs = typeConfig.IdleMoanIntervalMs,
                AttackImpactSound = typeConfig.AttackImpactSound,
                DeathMoanSound = typeConfig.DeathMoanSound,
                HuntAudioPitchVariation = typeConfig.HuntAudioPitchVariation
            };

            var instance = new ZombieInstance(entity, new ZombieAI(typeConfig.AI), typeConfig);
            _instances.Add(instance);
            _pedHandles.Add(ped.Handle);
            _population.RegisterSpawn(position);

            if (hordeId >= 0)
            {
                HordeMemberSpawned?.Invoke(hordeId, status.Id);
            }

            Logger.Debug("Spawned zombie {0} ({1}) at {2}.", status.Id, status.Type, position);
        }

        private void ApplyPedSetup(Ped ped, ZombieTypeConfig typeConfig)
        {
            ped.MaxHealth = typeConfig.MaxHealth;
            ped.Health = typeConfig.MaxHealth;
            ped.AlwaysKeepTask = true;
            ped.BlockPermanentEvents = true;

            // Keep the game's own ped management from deleting the ped mid-chase
            // or while turning; the mod owns this ped until it despawns.
            try
            {
                ped.IsPersistent = true;
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to persist ped {0}: {1}", ped.Handle, ex.Message);
            }

            EnsureRelationship();
            if (_relationshipEstablished)
            {
                try
                {
                    ped.RelationshipGroup = _zombieRelationshipGroup;
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to assign zombie relationship group: {0}", ex.Message);
                }
            }

            if (!_allowClimbing)
            {
                try
                {
                    Function.Call(Hash.SET_PED_PATH_CAN_USE_LADDERS, ped, false);
                    Function.Call(Hash.SET_PED_PATH_CAN_USE_CLIMBOVERS, ped, false);
                }
                catch (Exception ex)
                {
                    Logger.Debug("Failed to disable climbing for ped {0}: {1}", ex.Message);
                }
            }

            try
            {
                if (CombatTuningPolicy.IsValidMovement(typeConfig.CombatMovement))
                    Function.Call(Hash.SET_PED_COMBAT_MOVEMENT, ped, typeConfig.CombatMovement);
                if (CombatTuningPolicy.IsValidRange(typeConfig.CombatRange))
                    Function.Call(Hash.SET_PED_COMBAT_RANGE, ped, typeConfig.CombatRange);
                Function.Call(Hash.SET_PED_COMBAT_ATTRIBUTES, ped, 5, true);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to tune combat for ped {0}: {1}", ped.Handle, ex.Message);
            }

            try
            {
                ped.DiesOnLowHealth = true;
                ped.CanPlayGestures = false;
                ped.CanRagdoll = true;
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to dehumanize ped {0}: {1}", ped.Handle, ex.Message);
            }

            ApplyBloodWounds(ped);
            ApplyUndeadLook(ped);
        }

        private void ApplyBloodWounds(Ped ped)
        {
            try
            {
                Function.Call(Hash.APPLY_PED_DAMAGE_PACK, ped, "BigHitByVehicle", 0f, 1f);
                Function.Call(Hash.APPLY_PED_DAMAGE_PACK, ped, "Explosion_Med", 0f, 1f);
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to apply blood wounds to ped {0}: {1}", ped.Handle, ex.Message);
            }
        }

        private void TryApplyClipSet(ZombieInstance instance)
        {
            var clipSet = instance.Entity.MovementClipSet;
            if (string.IsNullOrEmpty(clipSet))
            {
                instance.ClipSetApplied = true;
                return;
            }

            try
            {
                Function.Call(Hash.REQUEST_CLIP_SET, clipSet);
                if (Function.Call<bool>(Hash.HAS_CLIP_SET_LOADED, clipSet))
                {
                    Function.Call(Hash.SET_PED_MOVEMENT_CLIPSET, instance.Entity.Ped, clipSet, 1.0f);
                    Logger.Debug("Applied movement clip set {0} to zombie {1}.", clipSet, instance.Entity.Status.Id);
                    instance.ClipSetApplied = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Clip set application failed: {0}", ex.Message);
            }
        }

        private void ApplyUndeadLook(Ped ped)
        {
            var shapeFirst = _random.Next(0, 21);
            var shapeSecond = _random.Next(0, 21);
            var skinFirst = _random.Next(0, 21);
            var skinSecond = _random.Next(0, 21);

            try
            {
                Function.Call(Hash.SET_PED_RANDOM_COMPONENT_VARIATION, ped, 0);
                Function.Call(Hash.SET_PED_RANDOM_PROPS, ped, 0);
                Function.Call(Hash.SET_PED_HEAD_BLEND_DATA, ped, shapeFirst, shapeSecond, 0, skinFirst, skinSecond, 0, 0f, 1f, 0f, true);
            }
            catch (Exception ex)
            {
                // Cosmetic only; a failed look never blocks the spawn.
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        }

        private bool TryPickSpawn(Ped player, WorldPosition playerPos, out WorldPosition candidate)
        {
            return TryPickSpawnCore(player, playerPos, out candidate, allowInView: false)
                || TryPickSpawnCore(player, playerPos, out candidate, allowInView: true);
        }

        private bool TryPickSpawnCore(Ped player, WorldPosition playerPos, out WorldPosition candidate, bool allowInView)
        {
            candidate = default;

            for (var attempt = 0; attempt < MaxSpawnAttempts; attempt++)
            {
                candidate = PickCandidate(playerPos);

                try
                {
                    if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                    if (_zoneManager != null && _zoneManager.IsSpawnBlocked(candidate)) continue;
                }
                catch { }

                var hasLineOfSight = HasClearLineOfSight(player, candidate);
                var localCount = _population.CountWithinRadius(candidate, _spawnerConfig.LocalCheckRadius);

                if (ZombieSpawnerPolicy.CanSpawnAt(
                        _spawnerConfig,
                        AliveCount,
                        localCount,
                        playerPos,
                        candidate,
                        hasLineOfSight,
                        allowInView))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryPickSpawnProximity(Ped player, WorldPosition playerPos, out WorldPosition candidate)
        {
            candidate = default;

            for (var attempt = 0; attempt < MaxSpawnAttempts; attempt++)
            {
                candidate = PickCandidate(playerPos);

                try
                {
                    if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                    if (_zoneManager != null && _zoneManager.IsSpawnBlocked(candidate)) continue;
                }
                catch { }

                var hasLineOfSight = HasClearLineOfSight(player, candidate);
                var localCount = _population.CountWithinRadius(candidate, _spawnerConfig.LocalCheckRadius);

                if (ZombieSpawnerPolicy.CanSpawnWithProximityBoost(
                        _spawnerConfig,
                        AliveCount,
                        localCount,
                        playerPos,
                        candidate,
                        hasLineOfSight,
                        allowInView: false))
                {
                    return true;
                }
            }

            return false;
        }

        private bool IsPlayerAirborne(Ped player, WorldPosition playerPos)
        {
            try
            {
                if (player.IsInVehicle())
                {
                    var veh = player.CurrentVehicle;
                    if (veh != null && veh.Exists())
                    {
                        if (veh.ClassType == VehicleClass.Helicopters || veh.ClassType == VehicleClass.Planes) return true;
                        // High above ground while in any vehicle (e.g. heli at 200m)
                        var g = WorldGeometry.TryGetGround(playerPos.X, playerPos.Y, 1000f);
                        if (g.HasValue && playerPos.Z - g.Value.Z > 35f) return true;
                    }
                }
            }
            catch { }
            return false;
        }

        private WorldPosition PickCandidate(WorldPosition playerPos)
        {
            // Always spawn on ground below the candidate XY, never at the
            // player's air altitude (prevents sky zombies hitting heli rotors).
            for (var attempt = 0; attempt < MaxSpawnAttempts; attempt++)
            {
                var angle = (float)(_random.NextDouble() * Math.PI * 2.0);
                var offset = _spawnerConfig.MinSpawnDistance
                    + (float)_random.NextDouble() * (_spawnerConfig.MaxSpawnDistance - _spawnerConfig.MinSpawnDistance);

                var x = playerPos.X + (float)Math.Cos(angle) * offset;
                var y = playerPos.Y + (float)Math.Sin(angle) * offset;

                // Probe from high above to reliably hit ground, even when player is in a heli at 300m.
                WorldPosition? ground = null;
                try
                {
                    float gz = GTA.World.GetGroundHeight(new Vector3(x, y, 1000f));
                    if (gz > 1f && gz < 1000f) ground = new WorldPosition(x, y, gz);
                    else ground = WorldGeometry.TryGetGround(x, y, 1000f);
                }
                catch { ground = WorldGeometry.TryGetGround(x, y, 1000f); }

                if (ground.HasValue) return ground.Value;

                var fallback = WorldGeometry.TryGetGround(x, y, 1000f);
                if (fallback.HasValue) return fallback.Value;
            }

            // Fallback: ground under player, never the player's air position.
            try
            {
                float gz = GTA.World.GetGroundHeight(new Vector3(playerPos.X, playerPos.Y, 1000f));
                if (gz > 1f) return new WorldPosition(playerPos.X, playerPos.Y, gz);
            }
            catch { }
            var pg = WorldGeometry.TryGetGround(playerPos.X, playerPos.Y, 1000f);
            if (pg.HasValue) return pg.Value;
            return WorldGeometry.GroundClamp(playerPos.X, playerPos.Y, 1000f);
        }

        private const long LosCheckIntervalMs = 1000;

        private bool CheckLineOfSight(ZombieStatus status, Ped zombie, Ped target, float distance, ZombieAIConfig aiConfig, long nowMs)
        {
            if (distance <= aiConfig.AcquisitionDistance)
            {
                return true;
            }
            if (distance > aiConfig.VisionDistance)
            {
                return false;
            }
            if (status.HasLosCheck && Core.GameClock.ElapsedMs(nowMs, status.NextLosCheckMs) < 0)
            {
                return status.LastLosResult;
            }
            bool clear = ZombieLos.HasClearSight(zombie, target);
            status.LastLosResult = clear;
            status.NextLosCheckMs = nowMs + LosCheckIntervalMs + (status.Id % 8) * 125;
            status.HasLosCheck = true;
            return clear;
        }

        private static bool HasClearLineOfSight(Ped player, WorldPosition target)
        {
            var start = player.Position;
            start.Z += 1.0f;
            var end = new Vector3(target.X, target.Y, target.Z + 1.0f);

            // Living body blockers (civilians, vehicles) do not hide the player
            // from a hungry zombie; only solid geometry blocks sight.
            var flags = IntersectFlags.Everything
                & ~IntersectFlags.Vehicles
                & ~IntersectFlags.Peds
                & ~IntersectFlags.Ragdolls
                & ~IntersectFlags.PedCapsules;

            RaycastResult ray = GTA.World.Raycast(start, end, flags, null);
            if (!ray.DidHit)
            {
                return true;
            }

            if (ray.HitEntity != null && ray.HitEntity.Handle == player.Handle)
            {
                return true;
            }

            var hit = new WorldPosition(ray.HitPosition.X, ray.HitPosition.Y, ray.HitPosition.Z);
            return hit.DistanceTo(target) < 2f;
        }

        private Ped TryCreatePed(Model model, WorldPosition position, float heading)
        {
            try
            {
                return GTA.World.CreatePed(model, new Vector3(position.X, position.Y, position.Z), heading);
            }
            catch (Exception ex)
            {
                Logger.Debug("World.CreatePed failed at {0}: {1}", position, ex.Message);
                return null;
            }
        }

        private void EnsureRelationship()
        {
            if (_relationshipEstablished)
            {
                return;
            }

            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists())
                {
                    // The game may still be loading on the first frames; retry
                    // on the next ped setup instead of binding hate to group 0.
                    return;
                }

                _zombieRelationshipGroup = GTA.World.AddRelationshipGroup("EXT_ZOMBIES");

                var playerGroup = player.RelationshipGroup.Hash;

                Function.Call(
                    Hash.SET_RELATIONSHIP_BETWEEN_GROUPS,
                    Relationship.Hate,
                    _zombieRelationshipGroup.Hash,
                    playerGroup);
                Function.Call(
                    Hash.SET_RELATIONSHIP_BETWEEN_GROUPS,
                    Relationship.Hate,
                    playerGroup,
                    _zombieRelationshipGroup.Hash);

                // Survivors (set up by SurvivorManager, possibly later) are hated
                // too so zombies hunt them without scanner changes.
                foreach (var groupName in new[] { "EXT_SURVIVORS", "EXT_BANDITS" })
                {
                    try
                    {
                        var group = GTA.World.AddRelationshipGroup(groupName);
                        Function.Call(
                            Hash.SET_RELATIONSHIP_BETWEEN_GROUPS,
                            Relationship.Hate,
                            _zombieRelationshipGroup.Hash,
                            group.Hash);
                        Function.Call(
                            Hash.SET_RELATIONSHIP_BETWEEN_GROUPS,
                            Relationship.Hate,
                            group.Hash,
                            _zombieRelationshipGroup.Hash);
                    }
                    catch (Exception ex)
                    {
                        Logger.Debug("Failed to link relationship group {0}: {1}", groupName, ex.Message);
                    }
                }

                // Zombies also hunt the living world (civilians and cops), not
                // just the player; civilians flee and cops fight back through
                // the same mutual-hate relationship.
                foreach (var groupName in new[] { "CIVMALE", "CIVFEMALE", "COP" })
                {
                    try
                    {
                        var group = GTA.World.AddRelationshipGroup(groupName);
                        Function.Call(
                            Hash.SET_RELATIONSHIP_BETWEEN_GROUPS,
                            Relationship.Hate,
                            _zombieRelationshipGroup.Hash,
                            group.Hash);
                        Function.Call(
                            Hash.SET_RELATIONSHIP_BETWEEN_GROUPS,
                            Relationship.Hate,
                            group.Hash,
                            _zombieRelationshipGroup.Hash);
                    }
                    catch (Exception ex)
                    {
                        Logger.Debug("Failed to link relationship group {0}: {1}", groupName, ex.Message);
                    }
                }

                _relationshipEstablished = true;
                Logger.Info(
                    "Zombie relationship established (zombies={0}, playerGroup={1}).",
                    _zombieRelationshipGroup.Hash,
                    playerGroup);
            }
            catch (Exception ex)
            {
                Logger.Warning("Failed to establish zombie relationship: {0}", ex.Message);
            }
        }

        private void RemoveAt(int index)
        {
            var entity = _instances[index].Entity;
            _pedHandles.Remove(entity.OriginalPedHandle);
            try
            {
                if (_lootManager == null) _lootManager = _context.Services.Resolve<Loot.LootManager>();
                if (entity.Ped != null) _lootManager?.ForgetPed(entity.Ped.Handle);
            }
            catch { }
            var status = entity.Status;
            if (_hunterBlips.TryGetValue(status.Id, out var blip))
            {
                try { blip?.Delete(); } catch { }
                _hunterBlips.Remove(status.Id);
            }
            _instances.RemoveAt(index);
            _population.RegisterDespawn(status.Position);
        }

        private ZombieTypeConfig GetTypeConfig(ZombieType type)
        {
            var index = (int)type;
            return index >= 0 && index < _typeConfigs.Length ? _typeConfigs[index] : null;
        }

        private IEnumerable<string> DescribeTypes()
        {
            foreach (var config in _typeConfigs)
            {
                if (config != null)
                {
                    yield return $"{config.Type}";
                }
            }
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        private static float ReadFloat(Configuration config, string section, string key, float fallback)
        {
            return (float)config.GetDouble(section, key, fallback);
        }

    }
}