using System;
using System.Collections.Generic;

namespace Extinction.Core
{
    /// <summary>
    /// Central context aggregating the mod's infrastructure: logger,
    /// configuration, service container, and the game loop. Systems receive
    /// this context and pull only what they need, keeping coupling low.
    /// </summary>
    public sealed class GameContext
    {
        private readonly List<IGameSystem> _systems = new List<IGameSystem>();

        /// <summary>Initializes a new game context.</summary>
        public GameContext(Logger logger, Configuration configuration)
        {
            Logger = logger;
            Configuration = configuration;
            Services = new ServiceContainer();
            GameLoop = new GameLoop(logger, ReadLoopIntervals(configuration, logger));
        }

        private static System.Collections.Generic.Dictionary<TickFrequency, System.TimeSpan> ReadLoopIntervals(Configuration configuration, Logger logger)
        {
            var map = new System.Collections.Generic.Dictionary<TickFrequency, System.TimeSpan>();
            if (configuration == null) return map;
            map[TickFrequency.Slow] = ReadLoopMs(configuration, logger, "SlowMs", "SlowTickIntervalMs", 250, 50);
            map[TickFrequency.Regular] = ReadLoopMs(configuration, logger, "RegularMs", "SlowTick2IntervalMs", 1000, 250);
            map[TickFrequency.Infrequent] = ReadLoopMs(configuration, logger, "InfrequentMs", "RegularTickIntervalMs", 5000, 1000);
            return map;
        }

        /// <summary>
        /// Honest [Loop] keys (SlowMs/RegularMs/InfrequentMs) with a fallback
        /// to the historical misleading names. Using a legacy key logs one
        /// deprecation warning at boot; when both are present the new one wins.
        /// </summary>
        private static System.TimeSpan ReadLoopMs(Configuration configuration, Logger logger, string key, string legacyKey, int @default, int min)
        {
            if (configuration.Has("Loop", key))
                return System.TimeSpan.FromMilliseconds(System.Math.Max(min, configuration.GetInt("Loop", key, @default)));
            if (configuration.Has("Loop", legacyKey))
            {
                try { logger?.Warning("Config [Loop] {0} is deprecated; use {1}.", legacyKey, key); } catch { }
                return System.TimeSpan.FromMilliseconds(System.Math.Max(min, configuration.GetInt("Loop", legacyKey, @default)));
            }
            return System.TimeSpan.FromMilliseconds(@default);
        }

        /// <summary>The centralized logger.</summary>
        public Logger Logger { get; }

        /// <summary>The loaded configuration.</summary>
        public Configuration Configuration { get; }

        /// <summary>The service locator.</summary>
        public ServiceContainer Services { get; }

        /// <summary>The game loop dispatcher.</summary>
        public GameLoop GameLoop { get; }

        /// <summary>Registered systems (read-only, registration order).</summary>
        public IReadOnlyList<IGameSystem> Systems => _systems;

        /// <summary>Whether the mod is currently running.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Registers a game system and wires its life cycle.</summary>
        public void RegisterSystem(IGameSystem system)
        {
            if (system == null)
            {
                throw new ArgumentNullException(nameof(system));
            }

            _systems.Add(system);
        }

        /// <summary>
        /// Initializes all registered systems in registration order.
        /// </summary>
        public void Initialize()
        {
            Logger.Info("Initializing Extinction v{0}.", ModInfo.Version);

            foreach (var system in _systems)
            {
                try
                {
                    system.Initialize();
                    Logger.Debug("System initialized: {0}", system.GetType().Name);
                }
                catch (Exception ex)
                {
                    Logger.Error("System failed to initialize: {0}", ex);
                }
            }

            IsRunning = true;
            GameLoop.Start();
            ReportUnreadConfigKeys();
            Logger.Info("Extinction initialized.");
        }

        /// <summary>
        /// One-time boot report of ini keys no system consumed (probable
        /// typos or dead config). Logged at Debug: keys read lazily on
        /// first use (event tuning) appear until their system first runs —
        /// use the `config` debug command for an on-demand audit instead.
        /// </summary>
        private void ReportUnreadConfigKeys()
        {
            try
            {
                if (Configuration == null) return;
                foreach (var key in Configuration.UnreadKeys())
                    Logger.Debug("Config key never read (typo?): {0}", key);
            }
            catch { }
        }

        /// <summary>Advances the game loop by one frame.</summary>
        public void Tick()
        {
            if (!IsRunning)
            {
                return;
            }

            GameLoop.Tick(_systems);
        }

        /// <summary>
        /// Shuts down all systems in reverse order and releases resources.
        /// </summary>
        public void Shutdown()
        {
            if (!IsRunning)
            {
                return;
            }

            Logger.Info("Shutting down Extinction.");

            GameLoop.Stop();

            for (var i = _systems.Count - 1; i >= 0; i--)
            {
                try
                {
                    _systems[i].Shutdown();
                }
                catch (Exception ex)
                {
                    Logger.Error("System failed to shut down: {0}", ex);
                }
            }

            _systems.Clear();
            IsRunning = false;
            Logger.Info("Extinction shut down.");
        }
    }
}
