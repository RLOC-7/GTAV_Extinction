using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;

namespace Extinction.Zombies
{
    /// <summary>
    /// Streaming-model handle behind the spawn pipeline. The SHVDN
    /// implementation talks to the game; tests substitute fakes, so queue,
    /// timeout and failure paths are unit-testable without GTA V.
    /// </summary>
    public interface IPendingModel
    {
        bool IsInCdImage { get; }
        bool IsLoaded { get; }
        void Request();
        void Release();
        Model NativeModel { get; }
    }

    /// <summary>SHVDN-backed <see cref="IPendingModel"/> used in game.</summary>
    public sealed class ScriptModel : IPendingModel
    {
        private readonly Model _model;

        public ScriptModel(Model model) { _model = model; }

        public bool IsInCdImage { get { try { return _model.IsInCdImage; } catch { return false; } } }

        public bool IsLoaded { get { try { return _model.IsLoaded; } catch { return false; } } }

        public void Request() { try { _model.Request(); } catch { } }

        public void Release() { try { _model.MarkAsNoLongerNeeded(); } catch { } }

        public Model NativeModel => _model;
    }

    /// <summary>Loaded spawn ready for ped creation by the manager.</summary>
    public struct PendingSpawn
    {
        public IPendingModel Model;
        public WorldPosition Position;
        public float Heading;
        public ZombieTypeConfig TypeConfig;
        public bool IsHordeMember;
        public int HordeId;
    }

    /// <summary>
    /// Bounded spawn queue plus the single in-flight model slot. Pure queue
    /// and timeout rules; model streaming goes through
    /// <see cref="IPendingModel"/> so tests can drive every path. Failures
    /// surface through <see cref="SpawnFailed"/> with the horde id (-1 when
    /// no horde is waiting), so callers never hang on a lost spawn.
    /// </summary>
    public sealed class ZombieSpawnPipeline
    {
        private readonly Queue<ZombieSpawnRequest> _queue = new Queue<ZombieSpawnRequest>();
        private readonly Func<string, IPendingModel> _modelByName;
        private readonly Func<int, IPendingModel> _modelByHash;
        private readonly Func<WorldPosition, bool> _isRejected;
        private readonly Logger _logger;
        private readonly long _pendingTimeoutMs;
        private readonly Random _random = new Random();

        private WorldPosition? _pendingPosition;
        private IPendingModel _pendingModel;
        private float _pendingHeading;
        private long _pendingSinceMs;
        private ZombieTypeConfig _pendingTypeConfig;
        private bool _pendingIsHordeMember;
        private int _pendingHordeId = -1;

        /// <summary>Raised with the horde id whenever a spawn request dies.</summary>
        public event Action<int> SpawnFailed;

        public ZombieSpawnPipeline(
            Func<string, IPendingModel> modelByName,
            Func<int, IPendingModel> modelByHash,
            Func<WorldPosition, bool> isRejected,
            Logger logger,
            long pendingTimeoutMs = 15000)
        {
            _modelByName = modelByName;
            _modelByHash = modelByHash;
            _isRejected = isRejected;
            _logger = logger;
            _pendingTimeoutMs = pendingTimeoutMs;
        }

        public int QueuedCount => _queue.Count;

        public bool HasPending => _pendingPosition != null;

        public bool Enqueue(ZombieTypeConfig config, WorldPosition position, bool isHordeMember, int hordeId, int globalCount, int maxGlobal)
        {
            if (config == null || config.PedModels.Length == 0)
            {
                Fail(hordeId);
                return false;
            }
            try
            {
                if (_isRejected != null && _isRejected(position))
                {
                    Fail(hordeId);
                    return false;
                }
            }
            catch { }
            if (!ZombieSpawnBudget.CanEnqueue(globalCount, _queue.Count, HasPending, maxGlobal))
            {
                Fail(hordeId);
                return false;
            }
            _queue.Enqueue(new ZombieSpawnRequest(config, position, isHordeMember, hordeId));
            return true;
        }

        public bool BeginPending(ZombieTypeConfig config, WorldPosition position, bool isHordeMember, int hordeId, long nowMs, int modelHashOverride = 0)
        {
            if (HasPending || config == null)
            {
                return false;
            }
            IPendingModel model = null;
            if (modelHashOverride != 0)
            {
                var candidate = _modelByHash(modelHashOverride);
                if (candidate != null && candidate.IsInCdImage) model = candidate;
                if (model == null) return false;
            }
            else
            {
                if (config.PedModels.Length == 0) return false;
                int start = _random.Next(config.PedModels.Length);
                for (int i = 0; i < config.PedModels.Length; i++)
                {
                    var candidate = _modelByName(config.PedModels[(start + i) % config.PedModels.Length]);
                    if (candidate == null || !candidate.IsInCdImage) continue;
                    model = candidate;
                    break;
                }
                if (model == null)
                {
                    _logger?.Warning("No valid spawn model for zombie type {0}; request dropped.", config.Type);
                    return false;
                }
            }
            _pendingPosition = position;
            _pendingHeading = (float)(_random.NextDouble() * 360.0);
            _pendingSinceMs = nowMs;
            _pendingModel = model;
            _pendingTypeConfig = config;
            _pendingIsHordeMember = isHordeMember;
            _pendingHordeId = hordeId;
            model.Request();
            return true;
        }

        public bool TryDequeue(out ZombieSpawnRequest request)
        {
            if (_queue.Count == 0)
            {
                request = default(ZombieSpawnRequest);
                return false;
            }
            request = _queue.Dequeue();
            return true;
        }

        public bool TryFinish(long nowMs, out PendingSpawn spawn)
        {
            spawn = default(PendingSpawn);
            if (!HasPending || _pendingModel == null || _pendingTypeConfig == null)
            {
                return false;
            }
            var model = _pendingModel;
            var position = _pendingPosition.Value;
            var hordeId = _pendingHordeId;
            if (!model.IsInCdImage)
            {
                Fail(hordeId);
                ClearSlot();
                return false;
            }
            if (!model.IsLoaded)
            {
                if (Core.GameClock.ElapsedMs(nowMs, _pendingSinceMs) > _pendingTimeoutMs)
                {
                    _logger?.Debug("Abandoning pending zombie spawn at {0}; model load timed out.", position);
                    Fail(hordeId);
                    ClearSlot();
                    return false;
                }
                model.Request();
                return false;
            }
            spawn = new PendingSpawn
            {
                Model = model,
                Position = position,
                Heading = _pendingHeading,
                TypeConfig = _pendingTypeConfig,
                IsHordeMember = _pendingIsHordeMember,
                HordeId = hordeId
            };
            ClearSlot();
            return true;
        }

        public void ReportFailure(int hordeId)
        {
            Fail(hordeId);
        }

        public void Clear()
        {
            if (HasPending)
            {
                Fail(_pendingHordeId);
                ClearSlot();
            }
            while (_queue.Count > 0)
            {
                Fail(_queue.Dequeue().HordeId);
            }
        }

        private void Fail(int hordeId)
        {
            if (hordeId < 0) return;
            try { SpawnFailed?.Invoke(hordeId); } catch { }
        }

        private void ClearSlot()
        {
            try
            {
                if (_pendingModel != null) _pendingModel.Release();
            }
            catch { }
            _pendingPosition = null;
            _pendingModel = null;
            _pendingTypeConfig = null;
            _pendingIsHordeMember = false;
            _pendingHordeId = -1;
            _pendingHeading = 0f;
            _pendingSinceMs = 0;
        }
    }
}
