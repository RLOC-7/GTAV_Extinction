using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Extinction.Core;
using Extinction.Debug;
using Extinction.Horde;
using Extinction.Noise;
using Extinction.Survival;
using Extinction.Zones;
using Extinction.Zombies;
using Extinction.Zombies.Infection;
using GTA;

namespace Extinction
{
    /// <summary>
    /// Entry point for the mod. SHVDN instantiates this class when it loads the
    /// assembly. This type stays thin: it wires the SHVDN events to the
    /// testable <see cref="GameContext"/> and never holds gameplay state.
    /// </summary>
    public class ExtinctionEntry : Script
    {
        private GameContext _context;
        private DebugManager _debugManager;
        private ZombieManager _zombieManager;
        private NoiseManager _noiseManager;
        private HordeManager _hordeManager;
        private string _scriptsDirectory;
        private bool _initialized;

        /// <summary>
        /// Resolves the scripts directory. SHVDN loads mod assemblies with
        /// shadow copying enabled, so <c>Assembly.Location</c> may point at a
        /// temporary copy rather than the real <c>scripts</c> folder. To stay
        /// reliable, the deployed <c>config\extinction.ini</c> file is used as
        /// the anchor: the real scripts folder is the one that contains it.
        /// </summary>
        private static string ResolveScriptsDirectory()
        {
            var candidates = new List<string>();

            var assembly = Assembly.GetExecutingAssembly();

            var location = assembly.Location;
            if (!string.IsNullOrWhiteSpace(location))
            {
                candidates.Add(Path.GetDirectoryName(location));
            }

            try
            {
                var codeBase = assembly.CodeBase;
                if (!string.IsNullOrWhiteSpace(codeBase))
                {
                    candidates.Add(Path.GetDirectoryName(new Uri(codeBase).LocalPath));
                }
            }
            catch (UriFormatException)
            {
                // Ignore malformed codebases; other candidates still apply.
            }

            candidates.Add(AppDomain.CurrentDomain.BaseDirectory);
            candidates.Add(Environment.CurrentDirectory);

            // The config file only exists in the real scripts folder (ours is
            // deployed next to the DLL). Prefer the candidate holding it.
            foreach (var candidate in candidates)
            {
                if (string.IsNullOrWhiteSpace(candidate))
                {
                    continue;
                }

                if (File.Exists(Path.Combine(candidate, "config", "extinction.ini")))
                {
                    return candidate;
                }
            }

            // Fallback: shadow copy assembly location (writable, but not the
            // canonical scripts folder) then the app base.
            foreach (var candidate in candidates)
            {
                if (!string.IsNullOrWhiteSpace(candidate))
                {
                    return candidate;
                }
            }

            return ".";
        }

        /// <summary>
        /// Resolves the path to the configuration file, which sits in a
        /// <c>config</c> subfolder next to the loaded script.
        /// </summary>
        private static string GetConfigPath(string scriptsDirectory)
        {
            return Path.Combine(scriptsDirectory, "config", "extinction.ini");
        }

        /// <summary>Resolves the log file path relative to the script folder.</summary>
        private static string GetLogPath(string scriptsDirectory)
        {
            return Path.Combine(scriptsDirectory, "logs", "extinction.log");
        }

        /// <summary>
        /// Script constructor; attaches the SHVDN events. Work is deferred to
        /// <see cref="OnTick"/> on the first frame so the game is in a safe state.
        /// </summary>
        public ExtinctionEntry()
        {
            Tick += OnTick;
            KeyUp += OnKeyUp;
            Aborted += OnAborted;
        }

        private void Initialize()
        {
            if (_initialized)
            {
                return;
            }

            Logger logger = null;

            try
            {
                _scriptsDirectory = ResolveScriptsDirectory();

                var configuration = new Configuration(GetConfigPath(_scriptsDirectory));
                configuration.Load();

                var logToFile = configuration.GetBool("General", "LogToFile", true);
                logger = new Logger(GetLogPath(_scriptsDirectory), null, logToFile);
                logger.MinLevel = configuration.GetEnum("General", "LogLevel", LogLevel.Info);

                if (configuration.FileExists)
                {
                    logger.Info("Configuration loaded from {0}.", configuration.FilePath);
                }
                else
                {
                    logger.Warning(
                        "Configuration file not found at {0}; using defaults. Deploy config/ into the scripts folder.",
                        configuration.FilePath);
                }

                _context = new GameContext(logger, configuration);

                _debugManager = new DebugManager(_context);
                _context.RegisterSystem(_debugManager);

                var debugMenuHud = new DebugMenuHud(_context, _debugManager);
                _context.RegisterSystem(debugMenuHud);
                _context.Services.Register(debugMenuHud);

                _noiseManager = new NoiseManager(_context);
                _context.RegisterSystem(_noiseManager);
                _context.Services.Register(_noiseManager);

                _zombieManager = new ZombieManager(_context);
                _context.RegisterSystem(_zombieManager);
                _context.Services.Register(_zombieManager);

                var survivorManager = new Survivors.SurvivorManager(_context);
                _context.RegisterSystem(survivorManager);
                _context.Services.Register(survivorManager);

                var traderHud = new Survivors.TraderHud(_context);
                _context.RegisterSystem(traderHud);
                _context.Services.Register(traderHud);

                _hordeManager = new HordeManager(_context);
                _context.RegisterSystem(_hordeManager);
                _context.Services.Register(_hordeManager);
                _context.Services.Register<IPopulationDirector>(_hordeManager);

                var infectionManager = new InfectionManager(_context);
                _context.RegisterSystem(infectionManager);
                _context.Services.Register(infectionManager);

                var apocalypseProfile = new World.ApocalypseProfile(_context);
                _context.RegisterSystem(apocalypseProfile);
                _context.Services.Register(apocalypseProfile);

                var survivalManager = new SurvivalManager(_context);
                _context.RegisterSystem(survivalManager);
                _context.Services.Register(survivalManager);
                _zombieManager.PlayerBitten += survivalManager.ApplyBite;

                var lootManager = new Loot.LootManager(_context);
                _context.RegisterSystem(lootManager);
                _context.Services.Register(lootManager);

                var inventoryHud = new Loot.InventoryHud(_context);
                _context.RegisterSystem(inventoryHud);
                _context.Services.Register(inventoryHud);

                var survivalHud = new SurvivalHud(_context);
                _context.RegisterSystem(survivalHud);
                _context.Services.Register(survivalHud);

                var notifyHud = new UI.NotifyHud(_context);
                _context.RegisterSystem(notifyHud);
                _context.Services.Register(notifyHud);

                var gpsHud = new Survival.GpsHud(_context);
                _context.RegisterSystem(gpsHud);
                _context.Services.Register(gpsHud);

                var zoneManager = new ZoneManager(_context);
                _context.RegisterSystem(zoneManager);
                _context.Services.Register(zoneManager);

                var eventManager = new World.EventManager(_context);
                _context.RegisterSystem(eventManager);
                _context.Services.Register(eventManager);

                var animalSpawner = new World.AnimalSpawner(_context);
                _context.RegisterSystem(animalSpawner);
                _context.Services.Register(animalSpawner);

                var vehicleGarage = new World.VehicleGarage(_context);
                _context.RegisterSystem(vehicleGarage);
                _context.Services.Register(vehicleGarage);

                var systemMenuHud = new Debug.SystemMenuHud(_context);
                _context.RegisterSystem(systemMenuHud);
                _context.Services.Register(systemMenuHud);

                var abandonedVehicles = new World.AbandonedVehicles(_context);
                _context.RegisterSystem(abandonedVehicles);
                _context.Services.Register(abandonedVehicles);

                var distantTraffic = new World.DistantTraffic(_context);
                _context.RegisterSystem(distantTraffic);
                _context.Services.Register(distantTraffic);

                var shopManager = new World.ShopManager(_context);
                _context.RegisterSystem(shopManager);
                _context.Services.Register(shopManager);

                var shelterManager = new Shelter.ShelterManager(_context);
                _context.RegisterSystem(shelterManager);
                _context.Services.Register(shelterManager);

                var shelterHud = new Shelter.ShelterHud(_context);
                _context.RegisterSystem(shelterHud);
                _context.Services.Register(shelterHud);

                var progressionManager = new Progression.ProgressionManager(_context);
                _context.RegisterSystem(progressionManager);
                _context.Services.Register(progressionManager);

                var progressionHud = new Progression.ProgressionHud(_context);
                _context.RegisterSystem(progressionHud);
                _context.Services.Register(progressionHud);

                _context.Initialize();

                _initialized = true;
                _context.Logger.Info("Extinction v{0} loaded successfully (scripts dir: {1}).", ModInfo.Version, _scriptsDirectory);
            }
            catch (Exception ex)
            {
                logger?.Error("Fatal error during initialization.", ex);

                // Last-resort diagnostic when even the logger failed.
                try
                {
                    using (var fallback = new Logger(GetLogPath(Environment.CurrentDirectory), null, true))
                    {
                        fallback.Error("Fatal error during initialization.", ex);
                    }
                }
                catch (Exception)
                {
                    // Nothing more we can do.
                }

                throw;
            }
        }

        private void OnTick(object sender, EventArgs e)
        {
            if (!_initialized)
            {
                Initialize();
                return;
            }

            _context?.Tick();
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            try { _debugManager?.HandleKey(e); } catch { }
        }

        private void OnAborted(object sender, EventArgs e)
        {
            Shutdown();
        }

        private void OnUnload(object sender, EventArgs e)
        {
            Shutdown();
        }

        private void Shutdown()
        {
            if (_context == null)
            {
                return;
            }

            try
            {
                _context.Shutdown();
            }
            finally
            {
                _context = null;
                _initialized = false;
            }
        }
    }
}
