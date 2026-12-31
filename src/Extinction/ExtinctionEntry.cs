using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Extinction.Core;
using Extinction.Debug;
using Extinction.RotaVHud;
using Extinction.Horde;
using Extinction.Noise;
using Extinction.Survival;
using Extinction.Zones;
using Extinction.Zombies;
using Extinction.Zombies.Infection;
using Extinction.World.Events;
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

                var bootstrapper = new SystemBootstrapper(BuildSystemCatalog());
                bootstrapper.Run(_context);

                _debugManager = _context.Services.Resolve<DebugManager>();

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

        /// <summary>
        /// Declares the boot catalog in init/shutdown order (shutdown runs in
        /// reverse). Factories execute sequentially inside
        /// <see cref="SystemBootstrapper.Run"/>, so later entries may consume
        /// instances created by earlier ones (e.g. the debug menu needs the
        /// debug manager; survival subscribes to zombie bites).
        /// </summary>
        private static List<SystemDescriptor> BuildSystemCatalog()
        {
            DebugManager debugManager = null;
            return new List<SystemDescriptor>
            {
                new SystemDescriptor(
                    "Debug",
                    ctx =>
                    {
                        debugManager = new DebugManager(ctx);
                        return debugManager;
                    },
                    new[] { typeof(DebugManager) }),
                new SystemDescriptor(
                    "DebugMenu",
                    ctx => new DebugMenuHud(ctx, debugManager),
                    new[] { typeof(DebugMenuHud) }),
                new SystemDescriptor(
                    "Noise",
                    ctx => new NoiseManager(ctx),
                    new[] { typeof(NoiseManager) }),
                new SystemDescriptor(
                    "Zombies",
                    ctx => new ZombieManager(ctx),
                    new[] { typeof(ZombieManager) }),
                new SystemDescriptor(
                    "Survivors",
                    ctx => new Survivors.SurvivorManager(ctx),
                    new[] { typeof(Survivors.SurvivorManager) }),
                new SystemDescriptor(
                    "StreetRecruitment",
                    ctx => new Survivors.StreetRecruitment(ctx),
                    new[] { typeof(Survivors.StreetRecruitment) }),
                new SystemDescriptor(
                    "SurvivorEvents",
                    ctx =>
                    {
                        var cfg = new SurvivorEventConfig
                        {
                            Enabled = ctx.Configuration.GetBool("SurvivorEvents", "Enabled", false),
                            IntervalSeconds = Math.Max(10, ctx.Configuration.GetInt("SurvivorEvents", "IntervalSeconds", 30)),
                            SpawnChance = Math.Max(0f, Math.Min(1f, (float)ctx.Configuration.GetDouble("SurvivorEvents", "SpawnChance", 0.7))),
                            MerryweatherTimeoutSeconds = Math.Max(30, ctx.Configuration.GetInt("SurvivorEvents", "MerryweatherTimeoutSeconds", 120)),
                            AllowFriendly = ctx.Configuration.GetBool("SurvivorEvents", "AllowFriendly", true),
                            AllowHostile = ctx.Configuration.GetBool("SurvivorEvents", "AllowHostile", true),
                            AllowMerryweather = ctx.Configuration.GetBool("SurvivorEvents", "AllowMerryweather", true)
                        };
                        var rng = new Random();
                        var world = new SurvivorEventWorldAdapter(ctx, rng);
                        return new SurvivorEventController(ctx, cfg, rng, world);
                    },
                    new[] { typeof(SurvivorEventController) }),
                new SystemDescriptor(
                    "Trader",
                    ctx => new Survivors.TraderHud(ctx),
                    new[] { typeof(Survivors.TraderHud) }),
                new SystemDescriptor(
                    "Hordes",
                    ctx => new HordeManager(ctx),
                    new[] { typeof(HordeManager), typeof(IPopulationDirector) }),
                new SystemDescriptor(
                    "Infection",
                    ctx => new InfectionManager(ctx),
                    new[] { typeof(InfectionManager) }),
                new SystemDescriptor(
                    "Apocalypse",
                    ctx => new World.ApocalypseProfile(ctx),
                    new[] { typeof(World.ApocalypseProfile) }),
                new SystemDescriptor(
                    "Survival",
                    ctx => new SurvivalManager(ctx),
                    new[] { typeof(SurvivalManager) },
                    (ctx, system) =>
                    {
                        var zombies = ctx.Services.Resolve<ZombieManager>();
                        zombies.PlayerBitten += ((SurvivalManager)system).ApplyBite;
                    }),
                new SystemDescriptor(
                    "FreemodePlayer",
                    ctx => new Survival.FreemodePlayer(ctx, ctx.Services.Resolve<SurvivalManager>()),
                    new[] { typeof(Survival.FreemodePlayer) }),
                new SystemDescriptor(
                    "Loot",
                    ctx => new Loot.LootManager(ctx),
                    new[] { typeof(Loot.LootManager) }),
                new SystemDescriptor(
                    "WeaponCrate",
                    ctx => new Loot.WeaponCrate(ctx),
                    new[] { typeof(Loot.WeaponCrate) }),
                new SystemDescriptor(
                    "InventoryMgr",
                    ctx => new Loot.InventoryManager(ctx),
                    new[] { typeof(Loot.InventoryManager) }),
                new SystemDescriptor(
                    "Inventory",
                    ctx => new Loot.InventoryHud(ctx),
                    new[] { typeof(Loot.InventoryHud) }),
                new SystemDescriptor(
                    "VehicleStorageHud",
                    ctx => new Loot.VehicleStorageHud(ctx),
                    new[] { typeof(Loot.VehicleStorageHud) }),
                new SystemDescriptor(
                    "SurvivalHud",
                    ctx => new SurvivalHud(ctx),
                    new[] { typeof(SurvivalHud) }),
                new SystemDescriptor(
                    "Notify",
                    ctx => new UI.NotifyHud(ctx),
                    new[] { typeof(UI.NotifyHud) }),
                new SystemDescriptor(
                    "Zones",
                    ctx => new ZoneManager(ctx),
                    new[] { typeof(ZoneManager) }),
                new SystemDescriptor(
                    "Events",
                    ctx => new World.EventManager(ctx),
                    new[] { typeof(World.EventManager) }),
                new SystemDescriptor(
                    "Animals",
                    ctx => new World.AnimalSpawner(ctx),
                    new[] { typeof(World.AnimalSpawner) }),
                new SystemDescriptor(
                    "VehicleStorage",
                    ctx => new Vehicles.VehicleStorageManager(ctx),
                    new[] { typeof(Vehicles.VehicleStorageManager) }),
                new SystemDescriptor(
                    "Garage",
                    ctx => new World.VehicleGarage(ctx),
                    new[] { typeof(World.VehicleGarage) }),
                new SystemDescriptor(
                    "SystemMenu",
                    ctx => new Debug.SystemMenuHud(ctx),
                    new[] { typeof(Debug.SystemMenuHud) }),
                new SystemDescriptor(
                    "Abandoned",
                    ctx => new World.AbandonedVehicles(ctx),
                    new[] { typeof(World.AbandonedVehicles) }),
                new SystemDescriptor(
                    "Fuel",
                    ctx => new World.VehicleFuelManager(ctx),
                    new[] { typeof(World.VehicleFuelManager) }),
                new SystemDescriptor(
                    "RotaVHud",
                    ctx => new RotaVHud.RotaVHudManager(ctx),
                    new[] { typeof(RotaVHud.RotaVHudManager) }),
                new SystemDescriptor(
                    "DistantTraffic",
                    ctx => new World.DistantTraffic(ctx),
                    new[] { typeof(World.DistantTraffic) }),
                new SystemDescriptor(
                    "Shops",
                    ctx => new World.ShopManager(ctx),
                    new[] { typeof(World.ShopManager) }),
                new SystemDescriptor(
                    "Shelter",
                    ctx => new Shelter.ShelterManager(ctx),
                    new[] { typeof(Shelter.ShelterManager) }),
                new SystemDescriptor(
                    "ShelterHud",
                    ctx => new Shelter.ShelterHud(ctx),
                    new[] { typeof(Shelter.ShelterHud) }),
                new SystemDescriptor(
                    "Progression",
                    ctx => new Progression.ProgressionManager(ctx),
                    new[] { typeof(Progression.ProgressionManager) }),
                new SystemDescriptor(
                    "ProgressionHud",
                    ctx => new Progression.ProgressionHud(ctx),
                    new[] { typeof(Progression.ProgressionHud) }),
            };
        }

        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                if (!_initialized)
                {
                    Initialize();
                    return;
                }

                _context?.Tick();
            }
            catch (Exception ex)
            {
                try
                {
                    var logger = _context?.Logger;
                    if (logger != null) logger.Error("Fatal error in tick; skipping frame.", ex);
                }
                catch { }
            }
        }

        private void OnKeyUp(object sender, KeyEventArgs e)
        {
            try
            {
                _debugManager?.HandleKey(e);
            }
            catch (Exception ex)
            {
                try
                {
                    var logger = _context?.Logger;
                    if (logger != null) logger.Error("Fatal error in key handling.", ex);
                }
                catch { }
            }
        }

        private void OnAborted(object sender, EventArgs e)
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
