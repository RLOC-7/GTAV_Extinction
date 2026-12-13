using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;

namespace Extinction.World.Events
{
    /// <summary>
    /// Rescue: a survivor besieged by zombies. The player clears the threat
    /// scan radius and gets close to collect gold/bandages + XP; a dead
    /// target fails the case. Stateful event — owns its cases (target ped +
    /// blip + threat cache + expiry) across ticks. Logic moved verbatim from
    /// the scheduler; game access flows through <see cref="IRescueWorld"/>.
    /// </summary>
    public sealed class RescueEvent : ITickableWorldEvent
    {
        private const long ThreatScanMs = 3000;

        private sealed class RescueCase
        {
            public WorldPosition Target;
            public Ped TargetPed;
            public Blip Blip;
            public long ExpireMs;
            public long LastThreatMs;
            public bool ThreatNear;
        }

        private readonly GameContext _context;
        private readonly RescueConfig _config;
        private readonly IRescueWorld _world;
        private readonly List<RescueCase> _cases = new List<RescueCase>();

        public RescueEvent(GameContext context, RescueConfig config, IRescueWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public WorldEventType Type => WorldEventType.Rescue;

        /// <summary>Live cases (for status reporting).</summary>
        public int ActiveCount => _cases.Count;

        public bool Fire(Ped player, WorldPosition playerPos, long nowMs)
        {
            if (!_world.HasServices) return false;
            var pos = _world.RingPoint(playerPos, _config.RingMin, _config.RingMax);
            if (pos == null) return false;
            int headroom = _world.Headroom;
            if (headroom <= 0) return false;
            var target = _world.SpawnTarget(pos.Value, nowMs);
            if (target == null) return false;
            int attackers = 0;
            for (int i = 0; i < RescuePolicy.AttackerLimit(headroom, _config.AttackersMax); i++)
            {
                var p = _world.RingPoint(pos.Value, _config.AttackerRingMin, _config.AttackerRingMax) ?? pos.Value;
                if (_world.QueueSpawn(_world.PickThreatType(), p)) attackers++;
            }
            if (_config.ScreamRadius > 0) _world.Scream(pos.Value, _config.ScreamRadius);
            var rescueCase = new RescueCase
            {
                Target = pos.Value,
                TargetPed = target,
                ExpireMs = nowMs + _config.LifeMs,
                Blip = _world.CreateBlip(pos.Value)
            };
            _cases.Add(rescueCase);
            _context.Logger.Info("Event: survivor rescue at {0}.", pos.Value);
            _world.Notify(_config.NotifyAlert);
            _world.Cue("RANK_UP", GameAudio.AwardsSet);
            return true;
        }

        /// <summary>Advances all cases: expires the old, resolves the rest.</summary>
        public void Update(Ped player, WorldPosition playerPos, long nowMs)
        {
            for (int i = _cases.Count - 1; i >= 0; i--)
            {
                var rescueCase = _cases[i];
                if (EventPolicy.IsExpired(nowMs, rescueCase.ExpireMs))
                {
                    ReleaseCase(rescueCase);
                    _cases.RemoveAt(i);
                    continue;
                }
                UpdateCase(rescueCase, playerPos, nowMs);
            }
        }

        /// <summary>Releases every case (scheduler shutdown).</summary>
        public void Reset()
        {
            foreach (var rescueCase in _cases) ReleaseCase(rescueCase);
            _cases.Clear();
        }

        private void UpdateCase(RescueCase rescueCase, WorldPosition playerPos, long nowMs)
        {
            if (!_world.TargetAlive(rescueCase.TargetPed))
            {
                _world.Notify(_config.NotifyLost);
                _context.Logger.Info("Event: rescue target lost.");
                rescueCase.ExpireMs = nowMs;
                return;
            }
            bool threatNear = false;
            if (_config.ThreatScanM > 0)
            {
                // 30m ped scan staggered to every 3s (cached in between).
                if (GameClock.HasElapsed(nowMs, rescueCase.LastThreatMs, ThreatScanMs))
                {
                    rescueCase.LastThreatMs = nowMs;
                    rescueCase.ThreatNear = _world.HasConvertedThreat(
                        _world.TargetPos(rescueCase.TargetPed), _config.ThreatScanM);
                }
                threatNear = rescueCase.ThreatNear;
            }
            if (!threatNear)
            {
                if (!RescuePolicy.PlayerInRescueRange(
                    (float)playerPos.DistanceTo(rescueCase.Target), _config.RescueRadiusM)) return;
                _world.Reward(_config.RewardGold, _config.RewardBandage);
                _world.Notify(EventText.SafeFormat(_config.NotifySaved, "Resgatado! +{0} ouro", _config.RewardGold));
                _world.Cue("SELECT", GameAudio.FrontendSet);
                _context.Logger.Info(
                    "Event: rescue completed (+{0} gold, +{1} bandage).", _config.RewardGold, _config.RewardBandage);
                _world.AddRescueXp();
                rescueCase.ExpireMs = nowMs;
            }
        }

        private void ReleaseCase(RescueCase rescueCase)
        {
            try { _world.DeleteBlip(rescueCase.Blip); }
            catch { }
            try { _world.ReleaseTarget(rescueCase.TargetPed); }
            catch { }
        }
    }
}
