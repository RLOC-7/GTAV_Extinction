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
            GameLoop = new GameLoop(logger, ReadLoopIntervals(configuration));
        }

        private static System.Collections.Generic.Dictionary<TickFrequency, System.TimeSpan> ReadLoopIntervals(Configuration configuration)
        {
            var map = new System.Collections.Generic.Dictionary<TickFrequency, System.TimeSpan>();
            if (configuration == null) return map;
            map[TickFrequency.Slow] = System.TimeSpan.FromMilliseconds(System.Math.Max(50, configuration.GetInt("Loop", "SlowTickIntervalMs", 250)));
            map[TickFrequency.Regular] = System.TimeSpan.FromMilliseconds(System.Math.Max(250, configuration.GetInt("Loop", "SlowTick2IntervalMs", 1000)));
            map[TickFrequency.Infrequent] = System.TimeSpan.FromMilliseconds(System.Math.Max(1000, configuration.GetInt("Loop", "RegularTickIntervalMs", 5000)));
            return map;
        }

        /// <summary>The centralized logger.</summary>
        public Logger Logger { get; }

        /// <summary>The loaded configuration.</summary>
        public Configuration Configuration { get; }

        /// <summary>The service locator.</summary>
        public ServiceContainer Services { get; }

        /// <summary>The game loop dispatcher.</summary>
        public GameLoop GameLoop { get; }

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
            Logger.Info("Extinction initialized.");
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
