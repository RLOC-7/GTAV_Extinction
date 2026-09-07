using System;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Extinction.Core;
using Extinction.Debug;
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
        private bool _initialized;

        /// <summary>
        /// Resolves the scripts directory where this assembly is loaded from.
        /// SHVDN loads mod DLLs from the game's <c>scripts</c> folder, so the
        /// assembly location is authoritative.
        /// </summary>
        private static string GetScriptDirectory()
        {
            var location = Assembly.GetExecutingAssembly().Location;
            return Path.GetDirectoryName(location) ?? ".";
        }

        /// <summary>
        /// Resolves the path to the configuration file, which sits in a
        /// <c>config</c> subfolder next to the loaded script.
        /// </summary>
        private static string GetConfigPath()
        {
            return Path.Combine(GetScriptDirectory(), "config", "extinction.ini");
        }

        /// <summary>Resolves the log file path relative to the script folder.</summary>
        private static string GetLogPath()
        {
            return Path.Combine(GetScriptDirectory(), "logs", "extinction.log");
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

            var logger = new Logger(GetLogPath(), line => { }, logToFile: true);

            try
            {
                var configuration = new Configuration(GetConfigPath());
                configuration.Load();

                logger.MinLevel = configuration.GetEnum("General", "LogLevel", logger.MinLevel);

                _context = new GameContext(logger, configuration);

                _debugManager = new DebugManager(_context);
                _context.RegisterSystem(_debugManager);

                _context.Initialize();

                _initialized = true;
                _context.Logger.Info("Extinction v{0} loaded successfully.", ModInfo.Version);
            }
            catch (Exception ex)
            {
                logger.Error("Fatal error during initialization.", ex);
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
            _debugManager?.HandleKey(e);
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
