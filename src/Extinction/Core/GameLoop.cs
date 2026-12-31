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

    /// <summary>Accumulated tick cost of one system (measured, never logged hot).</summary>
    public sealed class SystemTiming
    {
        public SystemTiming(string name, long calls, double totalMs, double maxMs)
        {
            Name = name;
            Calls = calls;
            TotalMs = totalMs;
            MaxMs = maxMs;
        }

        public string Name { get; }
        public long Calls { get; }
        public double TotalMs { get; }
        public double MaxMs { get; }

        /// <summary>Mean cost per tick in milliseconds.</summary>
        public double AvgMs => Calls > 0 ? TotalMs / Calls : 0.0;

        public override string ToString()
        {
            return string.Format("{0}: {1} calls, total {2:F1}ms, avg {3:F3}ms, max {4:F1}ms",
                Name, Calls, TotalMs, AvgMs, MaxMs);
        }
    }

    /// <summary>
    /// Dispatches <see cref="IGameSystem.Tick"/> calls according to each
    /// system's declared frequency. Frequencies are configurable through the
    /// supplied interval map and default to sensible values.
    /// </summary>
    public sealed class GameLoop
    {
        private sealed class TimingSample
        {
            public long Calls;
            public double TotalMs;
            public double MaxMs;
        }

        private readonly Logger _logger;
        private readonly Dictionary<TickFrequency, TimeSpan> _intervals;
        private readonly Dictionary<IGameSystem, TimingSample> _timings =
            new Dictionary<IGameSystem, TimingSample>();
        private readonly Dictionary<IGameSystem, long> _lastTickMs =
            new Dictionary<IGameSystem, long>();
        private readonly Dictionary<IGameSystem, long> _lastErrorMs =
            new Dictionary<IGameSystem, long>();
        private readonly Dictionary<IGameSystem, int> _errorDropped =
            new Dictionary<IGameSystem, int>();
        private readonly Dictionary<Type, double> _budgetMs =
            new Dictionary<Type, double>();
        private readonly Dictionary<IGameSystem, long> _lastBudgetWarnMs =
            new Dictionary<IGameSystem, long>();
        private long _lastTelemetryMs;
        private const double DefaultBudgetMs = 5.0;
        private const long BudgetWarnIntervalMs = 60000;
        private const long TelemetryIntervalMs = 30000;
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

        /// <summary>Configured interval for a cadence (defaults when absent).</summary>
        public TimeSpan GetInterval(TickFrequency frequency)
        {
            if (_intervals.TryGetValue(frequency, out var interval)) return interval;
            return TimeSpan.FromMilliseconds(250);
        }

        /// <summary>Per-system tick cost snapshot, sorted by total ms descending.</summary>
        public IReadOnlyList<SystemTiming> GetTimings(int maxCount = 10)
        {
            var list = new List<SystemTiming>(_timings.Count);
            foreach (var pair in _timings)
            {
                var sample = pair.Value;
                list.Add(new SystemTiming(
                    pair.Key.GetType().Name, sample.Calls, sample.TotalMs, sample.MaxMs));
            }
            list.Sort((a, b) => b.TotalMs.CompareTo(a.TotalMs));
            if (maxCount > 0 && list.Count > maxCount) list.RemoveRange(maxCount, list.Count - maxCount);
            return list;
        }

        /// <summary>Clears accumulated tick costs.</summary>
        public void ResetTimings()
        {
            _timings.Clear();
        }

        /// <summary>Sets the per-tick budget (ms) for a system type.</summary>
        public void SetBudget(Type systemType, double maxMs)
        {
            if (systemType == null) throw new ArgumentNullException(nameof(systemType));
            if (maxMs < 0) throw new ArgumentOutOfRangeException(nameof(maxMs), maxMs, "Budget deve ser >= 0.");
            _budgetMs[systemType] = maxMs;
        }

        /// <summary>Gets the per-tick budget (ms) for a system type (default 5ms).</summary>
        public double GetBudget(Type systemType)
        {
            if (systemType == null) return DefaultBudgetMs;
            if (_budgetMs.TryGetValue(systemType, out var ms)) return ms;
            return DefaultBudgetMs;
        }

        /// <summary>Logs the current per-system tick costs (telemetry snapshot).</summary>
        public void LogTelemetry()
        {
            var timings = GetTimings(0);
            if (timings.Count == 0) return;
            _logger.Info("System telemetry: {0} system(s) sampled.", timings.Count);
            foreach (var timing in timings)
            {
                var budget = GetBudget(timing.GetType() == null ? null : timing.GetType());
                var over = timing.AvgMs > budget ? " [OVER BUDGET]" : "";
                _logger.Info("  {0}{1}", timing, over);
            }
        }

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

                if (!_intervals.TryGetValue(freq, out var interval))
                {
                    SafeTick(system);
                    _lastTickMs[system] = nowMs;
                    continue;
                }

                var intervalMs = (long)interval.TotalMilliseconds;
                if (nowMs - last >= intervalMs)
                {
                    SafeTick(system);
                    _lastTickMs[system] = nowMs;
                }
            }

            // Telemetria espaçada (não spam por frame): loga custo de cada
            // sistema a cada TelemetryIntervalMs.
            if (nowMs - _lastTelemetryMs >= TelemetryIntervalMs)
            {
                _lastTelemetryMs = nowMs;
                LogTelemetry();
            }
        }

        private void SafeTick(IGameSystem system)
        {
            long start = Stopwatch.GetTimestamp();
            long nowMs = _clock != null ? _clock() : _stopwatch.ElapsedMilliseconds;
            try
            {
                system.Tick();
            }
            catch (Exception ex)
            {
                // One sick system must not spam the disk every frame: full
                // error at most once per minute per system (count suppressed).
                try
                {
                    if (!_lastErrorMs.TryGetValue(system, out var last) || nowMs - last >= 60000)
                    {
                        _lastErrorMs[system] = nowMs;
                        int dropped = 0;
                        if (_errorDropped.TryGetValue(system, out var d)) dropped = d;
                        _errorDropped.Remove(system);
                        if (dropped > 0)
                            _logger?.Error("Unhandled exception in system {0} (+{1} suppressed): {2}", system.GetType().Name, dropped, ex);
                        else
                            _logger?.Error("Unhandled exception in system {0}: {1}", system.GetType().Name, ex);
                    }
                    else
                    {
                        _errorDropped.TryGetValue(system, out var d);
                        _errorDropped[system] = d + 1;
                    }
                }
                catch { }
            }
            finally
            {
                try
                {
                    double ms = (Stopwatch.GetTimestamp() - start) * 1000.0 / Stopwatch.Frequency;
                    if (!_timings.TryGetValue(system, out var sample))
                    {
                        sample = new TimingSample();
                        _timings[system] = sample;
                    }
                    sample.Calls++;
                    sample.TotalMs += ms;
                    if (ms > sample.MaxMs) sample.MaxMs = ms;
                    // Performance budget: aviso throttled quando um sistema
                    // excede o orçamento por tick (1 aviso/min por sistema).
                    var budget = GetBudget(system.GetType());
                    if (ms > budget)
                    {
                        if (!_lastBudgetWarnMs.TryGetValue(system, out var lastWarn)
                            || nowMs - lastWarn >= BudgetWarnIntervalMs)
                        {
                            _lastBudgetWarnMs[system] = nowMs;
                            _logger?.Warning(
                                "Performance budget exceeded: {0} took {1:F2}ms (budget {2:F1}ms).",
                                system.GetType().Name, ms, budget);
                        }
                    }
                }
                catch { }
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
