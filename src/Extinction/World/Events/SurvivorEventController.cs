using System;
using System.Collections.Generic;
using Extinction.Core;
using GTA;
using GTA.Math;

namespace Extinction.World.Events
{
    /// <summary>
    /// Survivor event controller modeled after ZombiesMod.SurvivorController.
    /// Spawns survivor events periodically (fixed interval, not per-tick
    /// chance): Friendly, Hostile (raiders), and Merryweather. Only one event
    /// of each type may run at a time. Uses an <see cref="ISurvivorEventWorld"/>
    /// seam for game access; pure rules live in <see cref="SurvivorEventPolicy"/>.
    /// </summary>
    public sealed class SurvivorEventController : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly SurvivorEventConfig _config;
        private readonly Random _rng;
        private readonly ISurvivorEventWorld _world;
        private readonly List<ITickableWorldEvent> _events = new List<ITickableWorldEvent>();
        private readonly List<SurvivorEventType> _activeTypes = new List<SurvivorEventType>();

        private bool _enabled;
        private long _lastAttemptMs;

        public SurvivorEventController(GameContext context, SurvivorEventConfig config, Random rng, ISurvivorEventWorld world)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
            _config = config ?? throw new ArgumentNullException(nameof(config));
            _rng = rng ?? throw new ArgumentNullException(nameof(rng));
            _world = world ?? throw new ArgumentNullException(nameof(world));
        }

        public TickFrequency TickFrequency => TickFrequency.Slow;

        /// <summary>Whether the controller is enabled.</summary>
        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; }
        }

        /// <summary>Number of active events.</summary>
        public int ActiveCount => _events.Count;

        public void Initialize()
        {
            _enabled = _config.Enabled;
            _lastAttemptMs = Environment.TickCount;
            _context.Logger.Info("Survivor event controller initialized (enabled={0}, interval={1}s, chance={2:P0}).",
                _enabled, _config.IntervalSeconds, _config.SpawnChance);
        }

        public void Tick()
        {
            var nowMs = Environment.TickCount;
            if (!_enabled) return;

            UpdateEvents(nowMs);
            TrySpawn(nowMs);
        }

        internal void Tick(long nowMs)
        {
            if (!_enabled) return;

            UpdateEvents(nowMs);
            TrySpawn(nowMs);
        }

        /// <summary>Shutdown all active events.</summary>
        public void Shutdown()
        {
            foreach (var evt in _events)
            {
                try { evt.Reset(); } catch { }
            }
            _events.Clear();
            _activeTypes.Clear();
        }

        private void TrySpawn(long nowMs)
        {
            if (!SurvivorEventPolicy.ShouldAttemptSpawn(_config.IntervalSeconds, _config.SpawnChance, nowMs, _lastAttemptMs))
                return;

            _lastAttemptMs = nowMs;

            var roll = _rng.NextDouble();
            if (!SurvivorEventPolicy.RollSpawn(_config.SpawnChance, roll)) return;

            // Pick a type that is allowed and not already active
            SurvivorEventType type;
            int attempts = 0;
            do
            {
                type = SurvivorEventPolicy.PickType(_rng.NextDouble(),
                    _config.AllowFriendly, _config.AllowHostile, _config.AllowMerryweather);
                attempts++;
                if (attempts > 10) return; // Avoid infinite loop
            } while (type == SurvivorEventType.None ||
                     !SurvivorEventPolicy.IsTypeAllowed(type,
                         _config.AllowFriendly, _config.AllowHostile, _config.AllowMerryweather) ||
                     SurvivorEventPolicy.IsTypeActive(type, _activeTypes));

            SpawnEvent(type, nowMs);
        }

        private void SpawnEvent(SurvivorEventType type, long nowMs)
        {
            ITickableWorldEvent evt;
            switch (type)
            {
                case SurvivorEventType.Friendly:
                    evt = new FriendlySurvivorsEvent(_context, _rng, _world);
                    break;
                case SurvivorEventType.Merryweather:
                    evt = new MerryweatherSurvivorsEvent(_context, _rng, _world, _config.MerryweatherTimeoutSeconds);
                    break;
                case SurvivorEventType.Hostile:
                    // Hostile delegates to the existing RaidersEvent via the event manager.
                    // We signal the world seam to fire a raid if it supports it.
                    FireHostileRaid(nowMs);
                    return;
                default:
                    return;
            }

            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;

            var playerPos = ToWorld(player.Position);
            if (!evt.Fire(player, playerPos, nowMs)) return;

            _events.Add(evt);
            _activeTypes.Add(type);
            _context.Logger.Info("Survivor event started: {0}.", type);
        }

        private void FireHostileRaid(long nowMs)
        {
            // Hostile events are handled by the existing RaidersEvent through
            // the EventManager. We notify the world seam to attempt a raid.
            _world.Notify("Saqueadores a caminho!");
            _context.Logger.Debug("Survivor event: hostile raid signaled.");
        }

        private void UpdateEvents(long nowMs)
        {
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists()) return;
            var playerPos = ToWorld(player.Position);

            for (int i = _events.Count - 1; i >= 0; i--)
            {
                var evt = _events[i];
                evt.Update(player, playerPos, nowMs);

                // Remove completed/inactive events
                if (evt.ActiveCount == 0)
                {
                    var type = GetEventType(evt);
                    _events.RemoveAt(i);
                    if (type != SurvivorEventType.None)
                        _activeTypes.Remove(type);
                }
            }
        }

        private SurvivorEventType GetEventType(ITickableWorldEvent evt)
        {
            if (evt is FriendlySurvivorsEvent) return SurvivorEventType.Friendly;
            if (evt is MerryweatherSurvivorsEvent) return SurvivorEventType.Merryweather;
            return SurvivorEventType.None;
        }

        private static WorldPosition ToWorld(Vector3 v) => new WorldPosition(v.X, v.Y, v.Z);
    }
}
