using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Extinction.Core;
using Extinction.Zombies;
using GTA;

namespace Extinction.Debug
{
    /// <summary>
    /// Handles debug-mode state and input. In Phase 0 this provides command
    /// parsing, a toggleable status overlay, and a debug hot-key. It implements
    /// <see cref="IFrequencyTickable"/> so its cheap HUD refresh runs at a
    /// modest cadence rather than every frame.
    /// </summary>
    public sealed class DebugManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private ZombieManager _zombieManager;

        /// <summary>Initializes the debug system bound to a game context.</summary>
        public DebugManager(GameContext context)
        {
            _context = context;
        }

        /// <summary>Whether debug mode is currently enabled.</summary>
        public bool IsDebugEnabled { get; set; }

        /// <summary>Whether the in-game overlay is visible.</summary>
        public bool OverlayVisible { get; set; }

        /// <summary>Key toggling the status overlay (default: F9, configurable).</summary>
        public Keys OverlayToggleKey { get; set; } = Keys.F9;

        /// <summary>Key toggling debug mode (default: F11, configurable).</summary>
        public Keys DebugToggleKey { get; set; } = Keys.F11;

        /// <inheritdoc />
        public TickFrequency TickFrequency => TickFrequency.Regular;

        /// <inheritdoc />
        public void Initialize()
        {
            IsDebugEnabled = _context.Configuration.GetBool("General", "Debug", false);
            OverlayVisible = _context.Configuration.GetBool("Debug", "DrawOverlay", false);

            OverlayToggleKey = ReadKey("Debug", "OverlayKey", OverlayToggleKey);
            DebugToggleKey = ReadKey("Debug", "DebugKey", DebugToggleKey);

            _zombieManager = _context.Services.Resolve<ZombieManager>();

            _context.Logger.Info(
                "Debug system initialized (enabled={0}, overlay key={1}, debug key={2}).",
                IsDebugEnabled,
                OverlayToggleKey,
                DebugToggleKey);
        }

        private Keys ReadKey(string section, string key, Keys fallback)
        {
            var raw = _context.Configuration.GetString(section, key, null);
            return Enum.TryParse<Keys>(raw, true, out var parsed) && parsed != 0
                ? parsed
                : fallback;
        }

        /// <inheritdoc />
        public void Tick()
        {
            if (OverlayVisible)
            {
                DrawOverlay();
            }
        }

        /// <inheritdoc />
        public void Shutdown()
        {
            _context.Logger.Debug("Debug system shut down.");
        }

        /// <summary>
        /// Handles a key press, toggling the debug overlay or debug mode.
        /// </summary>
        public void HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode == OverlayToggleKey)
            {
                OverlayVisible = !OverlayVisible;
                _context.Logger.Info($"Debug overlay {(OverlayVisible ? "shown" : "hidden")}.");
                return;
            }

            if (e.KeyCode == DebugToggleKey)
            {
                IsDebugEnabled = !IsDebugEnabled;
                _context.Logger.Info($"Debug mode {(IsDebugEnabled ? "enabled" : "disabled")}.");
            }
        }

        /// <summary>
        /// Handles a parsed slash command. Returns true when the command was
        /// recognized.
        /// </summary>
        public bool HandleCommand(string command, IReadOnlyList<string> args)
        {
            switch (command)
            {
                case "extinction":
                    return HandleExtinctionCommand(args);
                default:
                    return false;
            }
        }

        private bool HandleExtinctionCommand(IReadOnlyList<string> args)
        {
            if (args == null || args.Count == 0)
            {
                _context.Logger.Info("Extinction usage: debug [on|off], overlay [on|off], status, zombies, spawn zombie [n], clear zombies");
                return true;
            }

            switch (args[0].ToLowerInvariant())
            {
                case "debug":
                    IsDebugEnabled = DebugCommands.ParseFlag(Slice(args, 1), IsDebugEnabled);
                    _context.Logger.Info($"Debug mode {(IsDebugEnabled ? "enabled" : "disabled")}.");
                    return true;

                case "overlay":
                    OverlayVisible = DebugCommands.ParseFlag(Slice(args, 1), OverlayVisible);
                    _context.Logger.Info($"Overlay {(OverlayVisible ? "shown" : "hidden")}.");
                    return true;

                case "status":
                    ShowStatus();
                    return true;

                case "zombies":
                    ShowZombies();
                    return true;

                case "spawn":
                    return HandleSpawnCommand(args);

                case "clear":
                    return HandleClearCommand(args);

                default:
                    return false;
            }
        }

        private bool HandleSpawnCommand(IReadOnlyList<string> args)
        {
            if (args.Count < 2 || !string.Equals(args[1], "zombie", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            DebugCommands.TryGetInt(args, 2, out var count);
            if (count < 1)
            {
                count = 1;
            }

            if (_zombieManager == null)
            {
                _context.Logger.Warning("Zombie system is not available.");
                return true;
            }

            var spawned = _zombieManager.SpawnZombiesNearPlayer(count);
            _context.Logger.Info("Spawned {0}/{1} zombies near the player.", spawned, count);
            return true;
        }

        private bool HandleClearCommand(IReadOnlyList<string> args)
        {
            if (args.Count < 2 || !string.Equals(args[1], "zombies", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (_zombieManager == null)
            {
                _context.Logger.Warning("Zombie system is not available.");
                return true;
            }

            var removed = _zombieManager.ClearAll();
            _context.Logger.Info("Cleared {0} zombies.", removed);
            return true;
        }

        private void ShowZombies()
        {
            var count = _zombieManager?.ZombieCount ?? 0;
            var max = _zombieManager?.MaxGlobal ?? 0;
            _context.Logger.Info("Zombies: {0}/{1} active.", count, max);
        }

        private static IReadOnlyList<string> Slice(IReadOnlyList<string> source, int start)
        {
            if (source == null || start >= source.Count)
            {
                return Array.Empty<string>();
            }

            var result = new List<string>(source.Count - start);
            for (var i = start; i < source.Count; i++)
            {
                result.Add(source[i]);
            }

            return result;
        }

        private void ShowStatus()
        {
            var zombieCount = _zombieManager?.ZombieCount ?? 0;
            var zombieMax = _zombieManager?.MaxGlobal ?? 0;

            _context.Logger.Info(
                "Extinction {0} | running={1} | debug={2} | overlay={3} | zombies={4}/{5}",
                ModInfo.Version,
                _context.IsRunning,
                IsDebugEnabled,
                OverlayVisible,
                zombieCount,
                zombieMax);
        }

        private void DrawOverlay()
        {
            var zombieCount = _zombieManager?.ZombieCount ?? 0;
            var zombieMax = _zombieManager?.MaxGlobal ?? 0;

            var text =
                $"EXTINCTION DEBUG\n" +
                $"Version: {ModInfo.Version}\n" +
                $"Running: {_context.IsRunning}\n" +
                $"Debug: {IsDebugEnabled}\n" +
                $"Zombies: {zombieCount}/{zombieMax}";

            GTA.UI.Screen.ShowSubtitle(text, 1000);
        }
    }
}
