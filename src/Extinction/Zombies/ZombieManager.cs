using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;
using GTA.Native;

namespace Extinction.Zombies
{
    /// <summary>
    /// Owns the in-game zombie population: throttled ambient spawning around
    /// the player, per-zombie AI updates, death handling and smart despawn.
    /// Pure policy classes (<see cref="ZombieSpawnerPolicy"/>,
    /// <see cref="ZombieDespawnPolicy"/>) decide what is allowed; this adapter
    /// performs the actual world probing and ScriptHookVDotNet calls.
    /// </summary>
    public sealed class ZombieManager : IGameSystem, IFrequencyTickable
    {
        private const int MaxSpawnAttempts = 8;
        private const long PendingSpawnTimeoutMs = 5000;

        private static readonly string[] WalkerModels =
        {
            "a_m_m_hillbilly_01",
            "a_m_m_trampbe_01",
            "a_m_m_trampez_01",
            "a_m_m_migrant_01",
            "a_m_y_stwhi_01",
            "a_m_y_skater_01"
        };

        private readonly GameContext _context;
        private readonly List<ZombieInstance> _instances = new List<ZombieInstance>();
        private readonly ZombiePopulation _population = new ZombiePopulation();
        private readonly Random _random = new Random();

        private ZombieAIConfig _aiConfig = new ZombieAIConfig();
        private ZombieSpawnerConfig _spawnerConfig = new ZombieSpawnerConfig();
        private ZombieDespawnConfig _despawnConfig = new ZombieDespawnConfig();

        private int _zombieMaxHealth = 100;
        private int _zombieAttackDamage = 15;
        private string _movementClipSet = "move_m@drunk@verydrunk";

        private RelationshipGroup _zombieRelationshipGroup;
        private bool _relationshipEstablished;
        private int _nextId;
        private long _lastSpawnAttemptMs;

        private WorldPosition? _pendingPosition;
        private float _pendingHeading;
        private Model? _pendingModel;
        private long _pendingSinceMs;

        /// <summary>Initializes the zombie system bound to a game context.</summary>
        public ZombieManager(GameContext context)
        {
            _context = context;
        }

        /// <inheritdoc />
        public TickFrequency TickFrequency => TickFrequency.Slow;

        /// <summary>Number of zombies currently active in the world.</summary>
        public int ZombieCount => _instances.Count;

        /// <summary>Hard global cap on the active population.</summary>
        public int MaxGlobal => _spawnerConfig.MaxGlobal;

        private Logger Logger => _context.Logger;

        /// <inheritdoc />
        public void Initialize()
        {
            var config = _context.Configuration;

            _aiConfig = new ZombieAIConfig
            {
                VisionDistance = ReadFloat(config, "Zombie", "VisionDistance", 45f),
                AcquisitionDistance = ReadFloat(config, "Zombie", "AcquisitionDistance", 50f),
                AttackRange = ReadFloat(config, "Zombie", "AttackRange", 1.6f),
                LoseTargetDistance = ReadFloat(config, "Zombie", "LoseTargetDistance", 60f),
                InvestigateTimeoutMs = config.GetInt("Zombie", "InvestigateTimeoutMs", 6000),
                SearchTimeoutMs = config.GetInt("Zombie", "SearchTimeoutMs", 10000),
                AttackCooldownMs = config.GetInt("Zombie", "AttackCooldownMs", 1400),
                WalkSpeed = ReadFloat(config, "Zombie", "WalkSpeed", 0.9f),
                ChaseSpeed = ReadFloat(config, "Zombie", "ChaseSpeed", 1.8f)
            };

            _zombieMaxHealth = config.GetInt("Zombie", "MaxHealth", 100);
            _zombieAttackDamage = config.GetInt("Zombie", "AttackDamage", 15);
            _movementClipSet = config.GetString("Zombie", "MovementClipSet", "move_m@drunk@verydrunk");

            _spawnerConfig = new ZombieSpawnerConfig
            {
                MaxGlobal = config.GetInt("Population", "MaxGlobal", 40),
                MaxLocal = config.GetInt("Population", "MaxLocal", 8),
                LocalCheckRadius = ReadFloat(config, "Population", "LocalCheckRadius", 40f),
                MinSpawnDistance = ReadFloat(config, "Spawn", "MinSpawnDistance", 45f),
                MaxSpawnDistance = ReadFloat(config, "Spawn", "MaxSpawnDistance", 120f),
                SpawnIntervalMs = config.GetInt("Spawn", "SpawnIntervalMs", 1500)
            };

            _despawnConfig = new ZombieDespawnConfig
            {
                CullDistance = ReadFloat(config, "Despawn", "CullDistance", 120f),
                DeadDespawnDelayMs = config.GetInt("Despawn", "DeadDespawnDelayMs", 10000)
            };

            EnsureRelationship();

            Logger.Info(
                "Zombie system initialized (max={0}, local={1}, attackDamage={2}, clipSet={3}).",
                _spawnerConfig.MaxGlobal,
                _spawnerConfig.MaxLocal,
                _zombieAttackDamage,
                string.IsNullOrEmpty(_movementClipSet) ? "none" : _movementClipSet);
        }

        /// <inheritdoc />
        public void Tick()
        {
            var player = TryGetPlayer();
            if (player == null || !player.Exists())
            {
                return;
            }

            var nowMs = (long)Environment.TickCount;

            UpdateZombies(player, nowMs);
            TrySpawn(player, nowMs);
        }

        /// <inheritdoc />
        public void Shutdown()
        {
            var removed = ClearAll();
            Logger.Info("Zombie system shut down (removed {0} zombies).", removed);
        }

        /// <summary>
        /// Debug helper: attempts to spawn <paramref name="count"/> zombies
        /// near the player immediately, bypassing the ambient spawn interval.
        /// </summary>
        public int SpawnZombiesNearPlayer(int count)
        {
            var player = TryGetPlayer();
            if (player == null || !player.Exists())
            {
                return 0;
            }

            var nowMs = (long)Environment.TickCount;
            var playerPos = ToWorld(player.Position);
            var spawned = 0;

            for (var i = 0; i < count; i++)
            {
                if (_population.GlobalCount >= _spawnerConfig.MaxGlobal)
                {
                    break;
                }

                if (!TryPickSpawn(player, playerPos, out var position))
                {
                    break;
                }

                var model = new Model(NextModelName());
                model.Request();

                if (model.IsLoaded)
                {
                    var ped = TryCreatePed(model, position);
                    if (ped != null)
                    {
                        SpawnInstance(ped, position, nowMs);
                        spawned++;
                        continue;
                    }
                }

                _pendingPosition = position;
                _pendingHeading = NextHeading();
                _pendingSinceMs = nowMs;
                _pendingModel = model;
                break;
            }

            return spawned;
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
            _pendingPosition = null;
            _pendingModel = null;

            if (count > 0)
            {
                Logger.Info("Cleared {0} zombies.", count);
            }

            return count;
        }

        private void UpdateZombies(Ped player, long nowMs)
        {
            var playerPos = ToWorld(player.Position);

            for (var i = _instances.Count - 1; i >= 0; i--)
            {
                var instance = _instances[i];
                var entity = instance.Entity;
                var status = entity.Status;

                if (!entity.IsValid)
                {
                    RemoveAt(i);
                    continue;
                }

                entity.SyncFromGame(nowMs);

                var perception = BuildPerception(entity, player);
                instance.AI.Update(status, perception, nowMs);
                entity.ApplyState(instance.AI, player, nowMs);

                if (!instance.ClipSetApplied)
                {
                    TryApplyClipSet(instance);
                }

                var engaged = status.State == ZombieState.Investigating
                    || status.State == ZombieState.Chasing
                    || status.State == ZombieState.Attacking
                    || status.State == ZombieState.Searching;

                if (ZombieDespawnPolicy.ShouldDespawn(
                        _despawnConfig,
                        nowMs,
                        status,
                        playerPos,
                        engaged,
                        perception.CanSeeTarget))
                {
                    entity.Delete();
                    RemoveAt(i);
                }
            }
        }

        private ZombiePerception BuildPerception(ZombieEntity entity, Ped player)
        {
            var perception = new ZombiePerception();

            if (player == null || !player.Exists())
            {
                return perception;
            }

            var playerPos = ToWorld(player.Position);
            var zombiePos = entity.Status.Position;

            perception.HasTarget = true;
            perception.TargetPosition = playerPos;
            perception.TargetDistance = zombiePos.DistanceTo(playerPos);

            if (perception.TargetDistance <= _aiConfig.VisionDistance)
            {
                perception.CanSeeTarget = HasClearLineOfSight(player, zombiePos);
            }

            return perception;
        }

        private void TrySpawn(Ped player, long nowMs)
        {
            var playerPos = ToWorld(player.Position);

            if (_pendingPosition != null)
            {
                TryFinishPending(playerPos, nowMs);
                return;
            }

            if (nowMs - _lastSpawnAttemptMs < _spawnerConfig.SpawnIntervalMs)
            {
                return;
            }

            _lastSpawnAttemptMs = nowMs;

            if (!TryPickSpawn(player, playerPos, out var position))
            {
                return;
            }

            var model = new Model(NextModelName());
            if (!model.IsInCdImage)
            {
                Logger.Debug("Spawn model {0} is not in the CD image; trying next interval.", model);
                return;
            }

            _pendingPosition = position;
            _pendingHeading = NextHeading();
            _pendingSinceMs = nowMs;
            _pendingModel = model;
            model.Request();

            TryFinishPending(playerPos, nowMs);
        }

        private void TryFinishPending(WorldPosition playerPos, long nowMs)
        {
            var model = _pendingModel.Value;
            var position = _pendingPosition.Value;

            if (!model.IsInCdImage)
            {
                ClearPending();
                return;
            }

            if (!model.IsLoaded)
            {
                if (nowMs - _pendingSinceMs > PendingSpawnTimeoutMs)
                {
                    Logger.Debug("Abandoning pending zombie spawn at {0}; model load timed out.", position);
                    ClearPending();
                    return;
                }

                model.Request();
                return;
            }

            ClearPending();

            var ped = TryCreatePed(model, position);
            if (ped == null)
            {
                Logger.Debug("Failed to create zombie ped at {0}.", position);
                return;
            }

            SpawnInstance(ped, position, nowMs);
        }

        private void SpawnInstance(Ped ped, WorldPosition position, long nowMs)
        {
            var status = new ZombieStatus(_nextId++, ZombieType.Walker, position, nowMs);
            status.MaxHealth = _zombieMaxHealth;
            status.Health = _zombieMaxHealth;

            ApplyPedSetup(ped);

            var entity = new ZombieEntity(ped, status, _aiConfig, _context.Logger)
            {
                AttackDamage = _zombieAttackDamage,
                MovementClipSet = _movementClipSet
            };

            var instance = new ZombieInstance(entity, new ZombieAI(_aiConfig));
            _instances.Add(instance);
            _population.RegisterSpawn(position);

            Logger.Info("Spawned zombie {0} ({1}) at {2}.", status.Id, status.Type, position);
        }

        private void ApplyPedSetup(Ped ped)
        {
            ped.MaxHealth = _zombieMaxHealth;
            ped.Health = _zombieMaxHealth;
            ped.AlwaysKeepTask = true;
            ped.BlockPermanentEvents = true;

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

            ApplyUndeadLook(ped);
        }

        private void TryApplyClipSet(ZombieInstance instance)
        {
            if (string.IsNullOrEmpty(_movementClipSet))
            {
                instance.ClipSetApplied = true;
                return;
            }

            try
            {
                Function.Call(Hash.REQUEST_CLIP_SET, _movementClipSet);
                if (Function.Call<bool>(Hash.HAS_CLIP_SET_LOADED, _movementClipSet))
                {
                    Function.Call(Hash.SET_PED_MOVEMENT_CLIPSET, instance.Entity.Ped, _movementClipSet, 1.0f);
                    instance.ClipSetApplied = true;
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Clip set application failed: {0}", ex.Message);
                instance.ClipSetApplied = true;
            }
        }

        private static void ApplyUndeadLook(Ped ped)
        {
            try
            {
                Function.Call(Hash.SET_PED_RANDOM_COMPONENT_VARIATION, ped, 0);
                Function.Call(Hash.SET_PED_RANDOM_PROPS, ped, 0);
                Function.Call(Hash.SET_PED_HEAD_BLEND_DATA, ped, 0, 0, 0, 4, 4, 4, 0f, 1f, 0f, true);
            }
            catch (Exception ex)
            {
                // Cosmetic only; a failed look never blocks the spawn.
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        }

        private bool TryPickSpawn(Ped player, WorldPosition playerPos, out WorldPosition candidate)
        {
            candidate = default;

            for (var attempt = 0; attempt < MaxSpawnAttempts; attempt++)
            {
                candidate = PickCandidate(playerPos);

                var hasLineOfSight = HasClearLineOfSight(player, candidate);
                var localCount = _population.CountWithinRadius(candidate, _spawnerConfig.LocalCheckRadius);

                if (ZombieSpawnerPolicy.CanSpawnAt(
                        _spawnerConfig,
                        _population.GlobalCount,
                        localCount,
                        playerPos,
                        candidate,
                        hasLineOfSight))
                {
                    return true;
                }
            }

            return false;
        }

        private WorldPosition PickCandidate(WorldPosition playerPos)
        {
            var angle = (float)(_random.NextDouble() * Math.PI * 2.0);
            var offset = _spawnerConfig.MinSpawnDistance
                + (float)_random.NextDouble() * (_spawnerConfig.MaxSpawnDistance - _spawnerConfig.MinSpawnDistance);

            var x = playerPos.X + (float)Math.Cos(angle) * offset;
            var y = playerPos.Y + (float)Math.Sin(angle) * offset;
            var z = World.GetGroundHeight(new Vector3(x, y, playerPos.Z));

            return new WorldPosition(x, y, z);
        }

        private static bool HasClearLineOfSight(Ped player, WorldPosition target)
        {
            var start = player.Position;
            var end = new Vector3(target.X, target.Y, target.Z);

            RaycastResult ray = World.Raycast(start, end, IntersectFlags.Everything, null);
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

        private Ped TryCreatePed(Model model, WorldPosition position)
        {
            try
            {
                return World.CreatePed(model, new Vector3(position.X, position.Y, position.Z), 0f);
            }
            catch (Exception ex)
            {
                Logger.Debug("World.CreatePed failed at {0}: {1}", position, ex.Message);
                return null;
            }
        }

        private static Ped TryGetPlayer()
        {
            try
            {
                return Game.Player.Character;
            }
            catch (Exception)
            {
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
                _zombieRelationshipGroup = World.AddRelationshipGroup("EXT_ZOMBIES");

                var player = TryGetPlayer();
                var playerGroup = player != null ? player.RelationshipGroup.Hash : 0;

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

                _relationshipEstablished = true;
            }
            catch (Exception ex)
            {
                Logger.Warning("Failed to establish zombie relationship: {0}", ex.Message);
            }
        }

        private void RemoveAt(int index)
        {
            var status = _instances[index].Entity.Status;
            _instances.RemoveAt(index);
            _population.RegisterDespawn(status.Position);
        }

        private void ClearPending()
        {
            _pendingPosition = null;
            _pendingModel = null;
        }

        private string NextModelName()
        {
            return WalkerModels[_random.Next(WalkerModels.Length)];
        }

        private float NextHeading()
        {
            return (float)(_random.NextDouble() * 360.0);
        }

        private static WorldPosition ToWorld(Vector3 v)
        {
            return new WorldPosition(v.X, v.Y, v.Z);
        }

        private static float ReadFloat(Configuration config, string section, string key, float fallback)
        {
            return (float)config.GetDouble(section, key, fallback);
        }

        private sealed class ZombieInstance
        {
            public ZombieInstance(ZombieEntity entity, ZombieAI ai)
            {
                Entity = entity;
                AI = ai;
            }

            public ZombieEntity Entity { get; }

            public ZombieAI AI { get; }

            public bool ClipSetApplied { get; set; }
        }
    }
}