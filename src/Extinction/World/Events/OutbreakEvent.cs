using System;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Outbreak: an instantaneous zombie pack spawned in a ring around the
    /// player, screaming to attract zombies/hordes. Fire-and-forget — no
    /// active state, no per-tick update, no cleanup beyond the shared spawn
    /// queue. Logic moved verbatim from EventManager; game access flows
    /// through the injected seams.
    /// </summary>
    public sealed class OutbreakEvent : IWorldEvent
    {
        private readonly GameContext _context;
        private readonly OutbreakConfig _config;
        private readonly Random _rng;
        private readonly IOutbreakSpawns _spawns;
        private readonly Func<WorldPosition, float, float, WorldPosition?> _ringPoint;
        private readonly Func<bool> _isNightNow;
        private readonly Func<WorldPosition, bool> _isProtected;
        private readonly Action<string> _notify;

        public OutbreakEvent(
            GameContext context,
            OutbreakConfig config,
            Random rng,
            IOutbreakSpawns spawns,
            Func<WorldPosition, float, float, WorldPosition?> ringPoint,
            Func<bool> isNightNow,
            Func<WorldPosition, bool> isProtected,
            Action<string> notify)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _spawns = spawns ?? throw new ArgumentNullException(nameof(spawns));
            _ringPoint = ringPoint ?? throw new ArgumentNullException(nameof(ringPoint));
            _isNightNow = isNightNow ?? throw new ArgumentNullException(nameof(isNightNow));
            _isProtected = isProtected ?? throw new ArgumentNullException(nameof(isProtected));
            _notify = notify ?? throw new ArgumentNullException(nameof(notify));
        }

        public WorldEventType Type => WorldEventType.Outbreak;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (!_spawns.HasZombies) return false;
            var pos = _ringPoint(playerPos, _config.RingMin, _config.RingMax);
            if (pos == null) return false;
            if (_isProtected(pos.Value)) return false;
            int headroom = _spawns.Headroom;
            if (headroom <= 0) return false;
            int count = OutbreakPolicy.RollCount(_rng.NextDouble(), _config.CountMin, _config.CountMax);
            count = OutbreakPolicy.ScaleForNight(count, _isNightNow(), _config.NightCountMult);
            count = OutbreakPolicy.ClampToHeadroom(count, headroom);
            if (count <= 0) return false;
            int queued = 0;
            for (int i = 0; i < count; i++)
            {
                var p = _ringPoint(pos.Value, 0f, _config.ClusterRadius) ?? pos.Value;
                if (_spawns.QueueSpawn(_spawns.PickThreatType(), p)) queued++;
            }
            if (queued <= 0) return false;
            if (_config.ScreamRadius > 0) _spawns.Scream(pos.Value, _config.ScreamRadius);
            _context.Logger.Info("Event: outbreak ({0} zombies) at {1}.", queued, pos.Value);
            _notify(_config.NotifyAlert);
            return true;
        }
    }
}
