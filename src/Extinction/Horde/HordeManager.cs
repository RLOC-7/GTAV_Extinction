using System;
using System.Collections.Generic;
using Extinction.Core;
using Extinction.Noise;
using Extinction.Zombies;
using GTA;
using GTA.Math;

namespace Extinction.Horde
{
    /// <summary>
    /// Game adapter owning the active hordes and the <see cref="HordeDirector"/>.
    /// It reads the world (time of day, member states, noises), feeds the pure
    /// <see cref="HordeLogic"/> and translates the outcome into spawn requests
    /// (through <see cref="ZombieManager.QueueSpawn"/>) and member follow-pulls.
    /// Implements <see cref="IPopulationDirector"/> so the zombie spawner is
    /// capped by the director's day/night target.
    /// </summary>
    public sealed class HordeManager : IGameSystem, IFrequencyTickable, IPopulationDirector
    {
        private const long DormantDissolveTimeoutMs = 30000;
        private const int MaxSpawnPickAttempts = 12;

        private readonly GameContext _context;
        private readonly List<Horde> _hordes = new List<Horde>();
        private readonly Random _random = new Random();

        private HordeConfig _hordeConfig = new HordeConfig();
        private HordeDirectorConfig _directorConfig = new HordeDirectorConfig();
        private HordeDirector _director;
        private ZombieManager _zombieManager;
        private NoiseManager _noiseManager;
        private Zones.ZoneManager _zoneManager;
        private Progression.ProgressionManager _progressionManager;
        private int _nextHordeId;

        private double Difficulty()
        {
            try
            {
                if (_progressionManager == null) _progressionManager = _context.Services.Resolve<Progression.ProgressionManager>();
                return _progressionManager != null ? _progressionManager.Difficulty : 1.0;
            }
            catch { return 1.0; }
        }

        private Ped _player;
        private WorldPosition _playerPosition;
        private long _lastTickMs;

        /// <summary>Initializes the horde system bound to a game context.</summary>
        public HordeManager(GameContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public TickFrequency TickFrequency => TickFrequency.Regular;

        /// <summary>Number of hordes currently active.</summary>
        public int ActiveHordeCount => _hordes.Count;

        /// <summary>Current director-requested population ceiling.</summary>
        public int DesiredPopulation { get; private set; }

        private Zones.Zone CurrentZone()
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                return _zoneManager?.CurrentZone;
            }
            catch { return null; }
        }

        private double CurrentZoneDensity()
        {
            var zone = CurrentZone();
            return zone != null && zone.ZombieDensity > 0 ? zone.ZombieDensity : 1.0;
        }

        private double CurrentZoneHordeChance()
        {
            var zone = CurrentZone();
            return zone != null ? zone.HordeChance : 0.0;
        }

        private bool IsSafePosition(WorldPosition pos)
        {
            try
            {
                if (_zoneManager == null) _zoneManager = _context.Services.Resolve<Zones.ZoneManager>();
                if (_zoneManager != null && Zones.ZonePolicy.IsSafePosition(pos, _zoneManager.Zones)) return true;
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                return shelter != null && shelter.IsInTentSafezone(pos);
            }
            catch { return false; }
        }

        private Logger Logger => _context.Logger;

        /// <inheritdoc />
        public void Initialize()
        {
            var config = _context.Configuration;

            _directorConfig = new HordeDirectorConfig
            {
                SunriseHour = config.GetInt("Director", "SunriseHour", 6),
                SunsetHour = config.GetInt("Director", "SunsetHour", 18),
                PopulationDay = config.GetInt("Director", "PopulationDay", 20),
                PopulationNight = config.GetInt("Director", "PopulationNight", 40),
                DayHordeChance = config.GetDouble("Director", "DayHordeChance", 0.02),
                NightHordeChance = config.GetDouble("Director", "NightHordeChance", 0.15)
            };

            _hordeConfig = new HordeConfig
            {
                MaxActive = Math.Max(0, config.GetInt("Horde", "MaxActive", 2)),
                MinMembers = Math.Max(1, config.GetInt("Horde", "MinMembers", 3)),
                MaxMembers = Math.Max(1, config.GetInt("Horde", "MaxMembers", 12)),
                SpawnRingMin = ReadFloat(config, "Horde", "SpawnRingMin", 80f),
                SpawnRingMax = ReadFloat(config, "Horde", "SpawnRingMax", 160f),
                Radius = ReadFloat(config, "Horde", "Radius", 15f),
                MigrationSpeed = ReadFloat(config, "Horde", "MigrationSpeed", 3.5f),
                MigrationRange = ReadFloat(config, "Horde", "MigrationRange", 120f),
                DispersalProximity = ReadFloat(config, "Horde", "DispersalProximity", 12f),
                ScatterRadius = ReadFloat(config, "Horde", "ScatterRadius", 40f),
                MaxHordePlayerDistance = ReadFloat(config, "Horde", "MaxHordePlayerDistance", 500f),
                DispersalGraceMs = config.GetInt("Horde", "DispersalGraceMs", 60000),
                ExHordeGraceMs = Math.Max(0, config.GetInt("Despawn", "ExHordeGraceMs", 60000))
            };

            if (_hordeConfig.MaxMembers < _hordeConfig.MinMembers)
            {
                _hordeConfig.MinMembers = _hordeConfig.MaxMembers;
            }

            _director = new HordeDirector(_directorConfig);

            DesiredPopulation = ReadDesiredPopulation();

            _zombieManager = _context.Services.Resolve<ZombieManager>();
            _noiseManager = _context.Services.Resolve<NoiseManager>();
            try { _zoneManager = _context.Services.Resolve<Zones.ZoneManager>(); } catch { }

            if (_zombieManager != null)
            {
                _zombieManager.HordeMemberSpawned += OnHordeMemberSpawned;
            }

            Logger.Info(
                "Horde system initialized (maxActive={0}, members={1}-{2}, ring={3}-{4}m, day/night pop={5}/{6}).",
                _hordeConfig.MaxActive,
                _hordeConfig.MinMembers,
                _hordeConfig.MaxMembers,
                _hordeConfig.SpawnRingMin,
                _hordeConfig.SpawnRingMax,
                _directorConfig.PopulationDay,
                _directorConfig.PopulationNight);
        }

        /// <inheritdoc />
        public void Tick()
        {
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists())
            {
                return;
            }

            if (_zombieManager == null)
            {
                return;
            }

            _player = player;
            _playerPosition = ToWorld(player.Position);
            _lastTickMs = (long)Environment.TickCount;

            var hour = TryGetHour();
            DesiredPopulation = Math.Min(_zombieManager.MaxGlobal, (int)Math.Round(Zones.DensityPolicy.DesiredPopulation(
                ReadDesiredPopulation(hour), CurrentZoneDensity(), _zombieManager.MaxGlobal) * Difficulty()));

            if (_hordes.Count < _hordeConfig.MaxActive)
            {
                var spawnRoll = _random.NextDouble();
                double chance = Zones.DensityPolicy.HordeChance(_director.HordeChance(hour), CurrentZoneHordeChance()) * Difficulty();
                if (spawnRoll < chance && !IsSafePosition(_playerPosition))
                {
                    TrySpawnHorde(null, fromDirector: true);
                }
            }

            for (var i = _hordes.Count - 1; i >= 0; i--)
            {
                if (!UpdateHorde(_hordes[i]))
                {
                    _hordes.RemoveAt(i);
                }
            }
        }

        /// <inheritdoc />
        public void Shutdown()
        {
            if (_zombieManager != null)
            {
                _zombieManager.HordeMemberSpawned -= OnHordeMemberSpawned;
            }

            for (var i = _hordes.Count - 1; i >= 0; i--)
            {
                ReleaseHorde(_hordes[i]);
            }

            _hordes.Clear();
            Logger.Debug("Horde system shut down.");
        }

        /// <summary>
        /// Debug helper: creates a horde near the player immediately. Returns
        /// 1 when the horde formed, 0 when it could not spawn (cap, ground,
        /// safe zone). Never forms inside safe ground.
        /// </summary>
        public int SpawnHordeNearPlayer(int? memberCountOverride)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists())
            {
                return 0;
            }

            _playerPosition = ToWorld(player.Position);
            try
            {
                if (_zombieManager != null && _zombieManager.IsProtectedPosition(_playerPosition))
                {
                    return 0;
                }
            }
            catch { }
            return TrySpawnHorde(memberCountOverride) ? 1 : 0;
        }

        private bool TrySpawnHorde(int? memberCountOverride, bool fromDirector = false)
        {
            var size = memberCountOverride.HasValue && memberCountOverride.Value > 0
                ? memberCountOverride.Value
                : _random.Next(_hordeConfig.MinMembers, _hordeConfig.MaxMembers + 1);

            // Director-triggered hordes respect the day/night population target;
            // manual ones (debug hotkey) may fill up to the hard global cap so a
            // full world does not silently reject the player's request.
            var ceiling = fromDirector ? DesiredPopulation : _zombieManager.MaxGlobal;
            var headroom = ceiling - _zombieManager.ZombieCount - _zombieManager.QueuedSpawnCount
                - (_zombieManager.HasPendingSpawn ? 1 : 0);
            if (headroom < size)
            {
                return false;
            }

            var center = PickHordeCenter(_hordeConfig.SpawnRingMin, _hordeConfig.SpawnRingMax);
            if (center == null)
            {
                Logger.Debug("Horde spawn skipped: no valid ground in ring.");
                return false;
            }
            var nowMs = (long)Environment.TickCount;

            var horde = new Horde(_nextHordeId++, center.Value, nowMs)
            {
                ThreatLevel = Math.Max(1, size / 4)
            };

            var centerThreat = Zones.ZonePolicy.ResolveCurrentZone(center.Value, _zoneManager?.Zones)?.Threat ?? Zones.ZoneThreat.Low;
            int failedGround = 0, failedLegal = 0, failedType = 0, failedQueue = 0;
            for (var i = 0; i < size; i++)
            {
                // Se o pipeline/teto global está cheio, parar de tentar: enfileirar
                // mais membros só iria falhar todos (CanEnqueue rejeita quando
                // AliveCount + Queued + Pending >= MaxGlobal). Parar cedo preserva
                // os membros já enfileirados e deixa a horda rolar com o que couber.
                if (_zombieManager != null && _zombieManager.AvailableSpawnHeadroom <= 0)
                {
                    break;
                }

                WorldPosition? memberPosition = null;
                bool groundOk = false;
                for (int attempt = 0; attempt < MaxSpawnPickAttempts; attempt++)
                {
                    var candidate = PickMemberPosition(center.Value, _hordeConfig.Radius);
                    try
                    {
                        if (_zombieManager != null && !_zombieManager.IsSpawnLegal(candidate))
                        {
                            failedLegal++;
                            continue;
                        }
                    }
                    catch { }
                    groundOk = true;
                    memberPosition = candidate;
                    break;
                }
                if (!groundOk || memberPosition == null) continue;
                var typeConfig = ZombieTypeConfigParser.PickForThreat(_zombieManager.ZombieTypes, _random.NextDouble(), centerThreat);
                if (typeConfig == null)
                {
                    failedType++;
                    continue;
                }

                if (_zombieManager.QueueSpawn(typeConfig.Type, memberPosition.Value, isHordeMember: true, hordeId: horde.Id))
                {
                    horde.PendingSpawnCount++;
                }
                else
                {
                    failedQueue++;
                }
            }

            if (horde.PendingSpawnCount == 0)
            {
                Logger.Warning(
                    "Horde {0} could not queue any members at {1}. size={2} failures(ground={3}, legal={4}, type={5}, queue={6}).",
                    horde.Id, center.Value, size, failedGround, failedLegal, failedType, failedQueue);
                return false;
            }

            if (horde.PendingSpawnCount == 0)
            {
                Logger.Warning("Horde {0} could not queue any members at {1}.", horde.Id, center.Value);
                return false;
            }

            _hordes.Add(horde);
            Logger.Info(
                "Horde {0} formed ({1} members) at {2}, threat={3}.",
                horde.Id,
                horde.PendingSpawnCount,
                center,
                horde.ThreatLevel);
            return true;
        }

        private bool UpdateHorde(Horde horde)
        {
            CleanupMembers(horde);

            if (horde.State == HordeState.Dormant)
            {
                if (horde.PendingSpawnCount > 0 &&
                    Core.GameClock.ElapsedMs(_lastTickMs, horde.CreatedMs) > DormantDissolveTimeoutMs)
                {
                    Logger.Warning("Horde {0} never finished spawning; dissolving.", horde.Id);
                    ReleaseHorde(horde);
                    return false;
                }

                if (horde.PendingSpawnCount == 0)
                {
                    // Fully-failed hordes never roam empty for 60s in a slot.
                    if (horde.MemberIds.Count == 0)
                    {
                        Logger.Debug("Horde {0} dissolved (no members spawned).", horde.Id);
                        ReleaseHorde(horde);
                        return false;
                    }
                    Enter(horde, HordeState.Roaming);
                }

                return true;
            }

            float hdx = horde.Center.X - _playerPosition.X;
            float hdy = horde.Center.Y - _playerPosition.Y;
            float hdist2D = (float)Math.Sqrt(hdx * hdx + hdy * hdy);
            if (hdist2D > _hordeConfig.MaxHordePlayerDistance)
            {
                Logger.Info("Horde {0} dispersed (reason=distance, dist={1:F0}m, members={2}).", horde.Id, hdist2D, horde.MemberIds.Count);
                ReleaseHorde(horde);
                return false;
            }

            if (IsSafePosition(horde.Center)
                || (IsSafePosition(_playerPosition) && horde.Center.DistanceTo(_playerPosition) < 50f))
            {
                Logger.Info("Horde {0} dispersed (reason=safe-zone, members={1}).", horde.Id, horde.MemberIds.Count);
                ReleaseHorde(horde);
                return false;
            }

            var inputs = BuildInputs(horde);
            var action = HordeLogic.Update(horde, _hordeConfig, ref inputs);

            if (action == HordeAction.Dissolve)
            {
                var reason = inputs.AliveMemberCount < _hordeConfig.MinMembers ? "members" : "migration/timeout";
                Logger.Info("Horde {0} dispersed (reason={1}, members={2}, alive={3}, age={4}ms).", horde.Id, reason, horde.MemberIds.Count, inputs.AliveMemberCount, _lastTickMs - horde.CreatedMs);
                ReleaseHorde(horde);
                return false;
            }

            PullMembersToCenter(horde);
            return true;
        }

        private HordeInputs BuildInputs(Horde horde)
        {
            var predictedPos = _playerPosition;
            try
            {
                Vector3 vel = default;
                bool hasVel = false;
                if (_player != null && _player.IsInVehicle())
                {
                    var veh = _player.CurrentVehicle;
                    if (veh != null && veh.Exists())
                    {
                        vel = veh.Velocity;
                        hasVel = true;
                    }
                }
                else if (_player != null)
                {
                    vel = _player.Velocity;
                    hasVel = vel.Length() > 3f;
                }

                if (hasVel)
                {
                    predictedPos = new WorldPosition(
                        _playerPosition.X + vel.X * 2f,
                        _playerPosition.Y + vel.Y * 2f,
                        _playerPosition.Z);
                }
            }
            catch { }

            var inputs = new HordeInputs
            {
                NowMs = _lastTickMs,
                PlayerPosition = predictedPos,
                AnyMemberEngaged = false,
                AliveMemberCount = 0,
                WanderRoll = _random.NextDouble(),
                MigrateRoll = _random.NextDouble()
            };

            foreach (var id in horde.MemberIds)
            {
                if (!_zombieManager.HasZombie(id))
                {
                    continue;
                }

                inputs.AliveMemberCount++;
                if (_zombieManager.IsEngaged(id))
                {
                    inputs.AnyMemberEngaged = true;
                }
            }

            if (_noiseManager != null &&
                _noiseManager.TryHearLoudest(horde.Center, _lastTickMs, float.MaxValue, out var heard, out var heardDistance) &&
                heardDistance <= _hordeConfig.ScatterRadius)
            {
                inputs.HeardNoise = heard;
            }

            return inputs;
        }

        private void PullMembersToCenter(Horde horde)
        {
            foreach (var id in horde.MemberIds)
            {
                if (_zombieManager.HasZombie(id))
                {
                    _zombieManager.SetHordeFlags(id, true, horde.Center);
                }
            }
        }

        private void CleanupMembers(Horde horde)
        {
            for (var i = horde.MemberIds.Count - 1; i >= 0; i--)
            {
                if (!_zombieManager.HasZombie(horde.MemberIds[i]))
                {
                    horde.MemberIds.RemoveAt(i);
                }
            }
        }

        private void ReleaseHorde(Horde horde)
        {
            long exemptUntil = (long)Environment.TickCount + _hordeConfig.ExHordeGraceMs;
            foreach (var id in horde.MemberIds)
            {
                _zombieManager.SetHordeFlags(id, false, null);
                _zombieManager.SetExempt(id, exemptUntil);
            }

            horde.MemberIds.Clear();
        }

        private void OnHordeMemberSpawned(int hordeId, int zombieId)
        {
            var horde = FindHorde(hordeId);
            if (horde == null)
            {
                // Late arrival after dissolve: demote so it isn't
                // un-cullable forever as an orphaned horde member.
                if (zombieId >= 0)
                {
                    try { _zombieManager.SetHordeFlags(zombieId, false, null); } catch { }
                }
                return;
            }

            horde.PendingSpawnCount = Math.Max(0, horde.PendingSpawnCount - 1);

            if (zombieId >= 0)
            {
                horde.MemberIds.Add(zombieId);
            }
            else
            {
                Logger.Debug("Horde {0} lost a queued member (spawn failed).", hordeId);
            }
        }

        private Horde FindHorde(int id)
        {
            foreach (var horde in _hordes)
            {
                if (horde.Id == id)
                {
                    return horde;
                }
            }

            return null;
        }

        private WorldPosition? PickHordeCenter(float minDistance, float maxDistance)
        {
            for (var attempt = 0; attempt < MaxSpawnPickAttempts; attempt++)
            {
                var angle = (float)(_random.NextDouble() * Math.PI * 2.0);
                var distance = minDistance + (float)_random.NextDouble() * (maxDistance - minDistance);

                var x = _playerPosition.X + (float)Math.Cos(angle) * distance;
                var y = _playerPosition.Y + (float)Math.Sin(angle) * distance;

                var ground = WorldGeometry.TryGetGround(x, y, _playerPosition.Z);
                if (ground.HasValue)
                {
                    try
                    {
                        if (_zoneManager != null && _zoneManager.IsSpawnBlocked(ground.Value)) continue;
                    }
                    catch { }
                    try
                    {
                        // Never form inside safe ground (instant dissolve).
                        if (_zombieManager != null && _zombieManager.IsProtectedPosition(ground.Value)) continue;
                    }
                    catch { }
                    return ground.Value;
                }
            }

            // No valid ground: fail instead of dropping the horde on the player.
            return null;
        }

        private WorldPosition PickMemberPosition(WorldPosition center, float radius)
        {
            var angle = (float)(_random.NextDouble() * Math.PI * 2.0);
            var distance = (float)_random.NextDouble() * radius;

            var x = center.X + (float)Math.Cos(angle) * distance;
            var y = center.Y + (float)Math.Sin(angle) * distance;

            return WorldGeometry.GroundClamp(x, y, center.Z);
        }

        private static void Enter(Horde horde, HordeState state)
        {
            if (horde.State != state)
            {
                horde.State = state;
            }
        }

        private float TryGetHour()
        {
            try
            {
                return (float)GTA.World.CurrentTimeOfDay.TotalHours;
            }
            catch (Exception ex)
            {
                Logger.Debug("Failed to read time of day: {0}", ex.Message);
                return 12f; // dia por padrão quando não dá para ler o relógio
            }
        }

        private int ReadDesiredPopulation()
        {
            return ReadDesiredPopulation(TryGetHour());
        }

        private int ReadDesiredPopulation(float hour)
        {
            return _director.DesiredPopulation(hour);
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