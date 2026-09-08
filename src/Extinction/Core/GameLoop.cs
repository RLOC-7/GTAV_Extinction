using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Extinction.Core
{
    /// <summary>
    /// Tick cadence categories. Systems that implement
    /// <see cref="IFrequencyTickable"/> select one of these to control how
    /// often their logic runs, avoiding processing every frame unnecessarily.
    /// </summary>
    public enum TickFrequency
    {
        /// <summary>Runs on every frame.</summary>
        EveryFrame = 0,

        /// <summary>Runs every 250ms (configurable).</summary>
        Slow = 1,

        /// <summary>Runs every 1000ms (configurable).</summary>
        Regular = 2,

        /// <summary>Runs every 5000ms (configurable).</summary>
        Infrequent = 3
    }

    /// <summary>
    /// Allows a system to declare how often its <see cref="IGameSystem.Tick"/>
    /// should be invoked by the <see cref="GameLoop"/>.
    /// </summary>
    public interface IFrequencyTickable
    {
        /// <summary>Desired tick cadence.</summary>
        TickFrequency TickFrequency { get; }
    }

    /// <summary>
    /// Dispatches <see cref="IGameSystem.Tick"/> calls according to each
    /// system's declared frequency. Frequencies are configurable through the
    /// supplied interval map and default to sensible values.
    /// </summary>
    public sealed class GameLoop
    {
        private readonly Logger _logger;
        private readonly Dictionary<TickFrequency, TimeSpan> _intervals;
        private readonly Dictionary<IGameSystem, long> _lastTickMs =
            new Dictionary<IGameSystem, long>();
        private readonly Stopwatch _stopwatch = new Stopwatch();

        // Systems that run every frame, tracked separately for minimal overhead.
        private readonly List<IGameSystem> _everyFrameSystems = new List<IGameSystem>();
        private readonly List<IGameSystem> _timedSystems = new List<IGameSystem>();

        private bool _running;
        private List<IGameSystem> _boundSystems;
        private readonly Func<long> _clock;

        /// <summary>
        /// Initializes a game loop with default interval configuration.
        /// </summary>
        public GameLoop(Logger logger)
            : this(logger, null, null)
        {
        }

        /// <summary>
        /// Initializes a game loop with custom interval configuration.
        /// Keys not present fall back to defaults.
        /// </summary>
        public GameLoop(Logger logger, IReadOnlyDictionary<TickFrequency, TimeSpan> intervals)
            : this(logger, intervals, null)
        {
        }

        /// <summary>
        /// Initializes a game loop with custom interval configuration and an
        /// optional time source. When <paramref name="clock"/> is null a
        /// <see cref="Stopwatch"/> is used. Injecting a clock is intended for
        /// deterministic testing.
        /// </summary>
        public GameLoop(Logger logger, IReadOnlyDictionary<TickFrequency, TimeSpan> intervals, Func<long> clock)
        {
            _logger = logger;
            _clock = clock;
            _intervals = new Dictionary<TickFrequency, TimeSpan>
            {
                [TickFrequency.Slow] = TimeSpan.FromMilliseconds(250),
                [TickFrequency.Regular] = TimeSpan.FromSeconds(1),
                [TickFrequency.Infrequent] = TimeSpan.FromSeconds(5)
            };

            if (intervals == null)
            {
                return;
            }

            foreach (var pair in intervals)
            {
                _intervals[pair.Key] = pair.Value;
            }
        }

        /// <summary>Whether the loop is currently running.</summary>
        public bool IsRunning => _running;

        /// <summary>
        /// Re-classifies the given systems into fast and timed buckets.
        /// Resets accumulated timings. Called automatically by Tick() when
        /// needed, but exposed for explicit re-onboarding.
        /// </summary>
        private void RebuildBuckets(List<IGameSystem> systems)
        {
            _everyFrameSystems.Clear();
            _timedSystems.Clear();
            _lastTickMs.Clear();

            foreach (var system in systems)
            {
                var freq = (system as IFrequencyTickable)?.TickFrequency ?? TickFrequency.EveryFrame;
                if (freq == TickFrequency.EveryFrame)
                {
                    _everyFrameSystems.Add(system);
                }
                else
                {
                    _timedSystems.Add(system);
                    _lastTickMs[system] = 0;
                }
            }

            _boundSystems = systems;
        }

        /// <summary>Starts the loop and starts the clock.</summary>
        public void Start()
        {
            if (_running)
            {
                return;
            }

            _running = true;
            _stopwatch.Reset();
            _stopwatch.Start();
            _logger.Info("Game loop started.");
        }

        /// <summary>Stops the loop and resets accumulated timing.</summary>
        public void Stop()
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            _stopwatch.Stop();
            _lastTickMs.Clear();
            _logger.Info("Game loop stopped.");
        }

        /// <summary>
        /// Advances the loop. Systems with a cadence are ticked only when
        /// their configured interval has elapsed, while every-frame systems
        /// tick unconditionally.
        /// </summary>
        public void Tick(List<IGameSystem> systems)
        {
            if (!_running)
            {
                return;
            }

            if (!ReferenceEquals(_boundSystems, systems) || _boundSystems == null)
            {
                RebuildBuckets(systems);
            }

            var nowMs = _clock != null ? _clock() : _stopwatch.ElapsedMilliseconds;

            foreach (var system in _everyFrameSystems)
            {
                SafeTick(system);
            }

            foreach (var system in _timedSystems)
            {
                var freq = (system as IFrequencyTickable)?.TickFrequency ?? TickFrequency.EveryFrame;
                if (freq == TickFrequency.EveryFrame)
                {
                    continue;
                }

                if (!_lastTickMs.TryGetValue(system, out var last))
                {
                    _lastTickMs[system] = nowMs;
                    continue;
                }

                var intervalMs = (long)_intervals[freq].TotalMilliseconds;
                if (nowMs - last >= intervalMs)
                {
                    SafeTick(system);
                    _lastTickMs[system] = nowMs;
                }
            }
        }

        private void SafeTick(IGameSystem system)
        {
            try
            {
                system.Tick();
            }
            catch (Exception ex)
            {
                _logger.Error("Unhandled exception in system {0}: {1}", system.GetType().Name, ex);
            }
        }

        /// <inheritdoc />
        public void Dispose()
        {
            if (_running)
            {
                Stop();
            }
        }
    }
}
