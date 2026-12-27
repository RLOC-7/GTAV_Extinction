using System;
using System.Collections.Generic;
using System.Windows.Forms;
using Extinction.Core;
using Extinction.Horde;
using Extinction.Loot;
using Extinction.Noise;
using Extinction.Survival;
using Extinction.Zones;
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
        private HordeManager _hordeManager;
        private NoiseManager _noiseManager;
        private SurvivalManager _survivalManager;
        private ZoneManager _zoneManager;

        /// <summary>Initializes the debug system bound to a game context.</summary>
        public DebugManager(GameContext context)
        {
            _context = context;
        }

        /// <summary>Whether debug mode is currently enabled.</summary>
        public bool IsDebugEnabled { get; set; }

        /// <summary>Whether the in-game overlay is visible.</summary>
        public bool OverlayVisible { get; set; }

        /// <summary>Key toggling the system menu and its nested admin menu (default: F10).</summary>
        public Keys SystemMenuKey { get; set; } = Keys.F10;

        /// <summary>Key looting a nearby corpse/vehicle/spot (default: E, configurable).</summary>
        public Keys LootKey { get; set; } = Keys.E;

        /// <summary>Key for fuel interaction: refuel/siphon/unlock (default: X, configurable).</summary>
        public Keys FuelKey { get; set; } = Keys.X;

        /// <summary>Key toggling the inventory panel (default: I, configurable).</summary>
        public Keys InventoryKey { get; set; } = Keys.I;

        /// <summary>Key closing the inventory panel (default: Backspace, configurable).</summary>
        public Keys InventoryCloseKey { get; set; } = Keys.Back;

        /// <summary>Key toggling the vehicle inventory (default: B, configurable).</summary>
        public Keys VehicleStorageKey { get; set; } = Keys.B;

        private int _sunriseHour = 6;
        private int _sunsetHour = 18;

        /// <inheritdoc />
        public TickFrequency TickFrequency => TickFrequency.Regular;

        /// <inheritdoc />
        public void Initialize()
        {
            IsDebugEnabled = _context.Configuration.GetBool("General", "Debug", false);
            OverlayVisible = _context.Configuration.GetBool("Debug", "DrawOverlay", false);

            var legacyMenuKey = _context.Configuration.GetString("Debug", "MenuKey", null);
            if (!string.IsNullOrWhiteSpace(legacyMenuKey))
            {
                _context.Logger.Warning("[Debug] MenuKey is deprecated and ignored; use SystemKey to open the F10 menu.");
            }
            SystemMenuKey = ReadKey("Debug", "SystemKey", SystemMenuKey);
            LootKey = ReadKey("Loot", "LootKey", LootKey);
            FuelKey = ReadKey("Fuel", "FuelKey", FuelKey);
            InventoryKey = ReadKey("Loot", "InventoryKey", InventoryKey);
            InventoryCloseKey = ReadKey("Loot", "InventoryCloseKey", InventoryCloseKey);
            VehicleStorageKey = ReadKey("Vehicles", "VehicleStorageKey", VehicleStorageKey);

            _sunriseHour = _context.Configuration.GetInt("Director", "SunriseHour", 6);
            _sunsetHour = _context.Configuration.GetInt("Director", "SunsetHour", 18);

            _zombieManager = _context.Services.Resolve<ZombieManager>();
            _hordeManager = _context.Services.Resolve<HordeManager>();
            _noiseManager = _context.Services.Resolve<NoiseManager>();
            _survivalManager = _context.Services.Resolve<SurvivalManager>();
            _zoneManager = _context.Services.Resolve<ZoneManager>();
            if (_zoneManager != null) _zoneManager.ZoneChanged += OnZoneChanged;

            _context.Logger.Info(
                "Debug system initialized (enabled={0}, systemMenuKey={1}).",
                IsDebugEnabled,
                SystemMenuKey);
        }

        private Keys ReadKey(string section, string key, Keys fallback)
        {
            var raw = _context.Configuration.GetString(section, key, null);
            if (!string.IsNullOrEmpty(raw))
            {
                if (raw.Equals("Backspace", StringComparison.OrdinalIgnoreCase)) return Keys.Back;
                if (raw.Equals("Esc", StringComparison.OrdinalIgnoreCase)) return Keys.Escape;
                if (Enum.TryParse<Keys>(raw, true, out var parsed) && parsed != 0) return parsed;
            }
            return fallback;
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
            try { if (_zoneManager != null) _zoneManager.ZoneChanged -= OnZoneChanged; } catch { }
            _context.Logger.Debug("Debug system shut down.");
        }

        private bool _wasInSafeZone;

        private void OnZoneChanged(string name, ZoneThreat threat)
        {
            bool safe = threat == ZoneThreat.Safe;
            if (safe && !_wasInSafeZone) Notify("AREA SEGURA - sem ameaca");
            else if (!safe && _wasInSafeZone) Notify("Saindo da area segura");
            _wasInSafeZone = safe;
        }

        /// <summary>
        /// Routes the F10 menu and gameplay hotkeys (Story Mode has no chat,
        /// so the most useful commands are bound to keys).
        /// </summary>
        public void HandleKey(KeyEventArgs e)
        {
            if (e.KeyCode == SystemMenuKey)
            {
                ToggleSystemMenu();
                return;
            }

            if (HandleSystemMenuKey(e.KeyCode, e.Shift))
            {
                return;
            }

            if (HandleFollowerOrderKey(e.KeyCode))
            {
                return;
            }

            if (e.KeyCode == LootKey)
            {
                TryLootNearby(e.Shift);
                return;
            }

            // Quando o inventario do veiculo esta aberto, suas proprias teclas
            // tem prioridade (navegacao, transferencia, fechamento).
            if (HandleVehicleStorageKey(e.KeyCode, e.Shift))
            {
                return;
            }

            if (HandleInventoryKey(e.KeyCode, e.Shift))
            {
                return;
            }

            // After inventory/placement keys on purpose: X rotates the
            // placement ghost while building, and fuels vehicles otherwise.
            if (e.KeyCode == FuelKey)
            {
                TryFuelNearby();
                return;
            }

            if (e.KeyCode == VehicleStorageKey)
            {
                TryOpenVehicleStorage();
                return;
            }

            if (e.KeyCode == Keys.K || e.KeyCode == Keys.U)
            {
                OpenInventoryTab(Loot.InventoryHud.Tab.Skills, "Skills");
                return;
            }

            if (e.KeyCode == Keys.L)
            {
                OpenInventoryTab(Loot.InventoryHud.Tab.Achievements, "Achievements");
                return;
            }

            if (e.KeyCode == Keys.R)
            {
                try { _survivalManager?.TryReloadHeldWeapon(); } catch { }
                return;
            }
        }

        private void OpenInventoryTab(Loot.InventoryHud.Tab tab, string label)
        {
            try
            {
                var hud = _context.Services.Resolve<Loot.InventoryHud>();
                if (hud == null) return;
                hud.OpenTab(tab);
            }
            catch (Exception ex)
            {
                _context.Logger.Debug("{0} hotkey failed: {1}", label, ex.Message);
            }
        }

        private bool HandleInventoryKey(Keys key, bool shift)
        {
            Shelter.ShelterManager shelterManager = null;
            try { shelterManager = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
            if (shelterManager != null && shelterManager.IsPlacing)
            {
                if (key == Keys.Enter) { shelterManager.ConfirmPlacing(); return true; }
                if (key == Keys.Back) { shelterManager.CancelPlacing(); return true; }
                if (key == Keys.R) { shelterManager.RecenterGhost(); return true; }
                if (key == LootKey) { shelterManager.PickupPlacing(); return true; }
                if (shelterManager.NudgePlacing(key, shift)) return true;
                return false;
            }

            Shelter.ShelterHud shelter = null;
            try { shelter = _context.Services.Resolve<Shelter.ShelterHud>(); } catch { }
            if (shelter != null && shelter.IsOpen)
            {
                if (key == InventoryCloseKey || key == InventoryKey) { shelter.Close(); Core.GameAudio.Back(_context.Configuration); return true; }
                if (key == Keys.Q) { shelter.CycleChestQty(); Core.GameAudio.Move(_context.Configuration); return true; }
                if (key == Keys.Up) { shelter.MoveCursor(-1); Core.GameAudio.Move(_context.Configuration); return true; }
                if (key == Keys.Down) { shelter.MoveCursor(1); Core.GameAudio.Move(_context.Configuration); return true; }
                if (key == Keys.Left) { shelter.HandleLeftRight(-1); Core.GameAudio.Move(_context.Configuration); return true; }
                if (key == Keys.Right) { shelter.HandleLeftRight(1); Core.GameAudio.Move(_context.Configuration); return true; }
                if (key == Keys.PageUp) { shelter.ChangePage(-1); Core.GameAudio.Move(_context.Configuration); return true; }
                if (key == Keys.PageDown) { shelter.ChangePage(1); Core.GameAudio.Move(_context.Configuration); return true; }
                if (key == Keys.Enter) { shelter.Select(); Core.GameAudio.Select(_context.Configuration); return true; }
                return false;
            }

            Loot.InventoryHud hud = null;
            try { hud = _context.Services.Resolve<Loot.InventoryHud>(); } catch { }
            if (hud == null) return false;

            if (key == InventoryKey)
            {
                hud.Toggle();
                return true;
            }
            if (!hud.IsOpen)
            {
                Survivors.TraderHud shop = null;
                try { shop = _context.Services.Resolve<Survivors.TraderHud>(); } catch { }
                if (shop != null && shop.IsOpen)
                {
                    if (key == InventoryCloseKey || key == InventoryKey) { shop.Close(); Core.GameAudio.Back(_context.Configuration); return true; }
                    if (key == Keys.Up) { shop.MoveCursor(-1); Core.GameAudio.Move(_context.Configuration); return true; }
                    if (key == Keys.Down) { shop.MoveCursor(1); Core.GameAudio.Move(_context.Configuration); return true; }
                    if (key == Keys.Enter) { shop.BuySelected(); Core.GameAudio.Select(_context.Configuration); return true; }
                    return false;
                }

                int closedQuickSlot = QuickSlotIndex(key);
                if (!shift && closedQuickSlot >= 0 && hud.UseQuickSlot(closedQuickSlot))
                {
                    Core.GameAudio.Select(_context.Configuration);
                    return true;
                }
                return false;
            }
            int quickSlot = QuickSlotIndex(key);
            if (quickSlot >= 0)
            {
                if (shift)
                {
                    if (hud.AssignSelectedToQuickSlot(quickSlot))
                        Core.GameAudio.Select(_context.Configuration);
                    return true;
                }
                if (hud.UseQuickSlot(quickSlot))
                    Core.GameAudio.Select(_context.Configuration);
                return true;
            }
            if (key == Keys.C) { hud.CycleTab(); Core.GameAudio.Move(_context.Configuration); return true; }
            if (key == Keys.K) { hud.OpenTab(Loot.InventoryHud.Tab.Skills); Core.GameAudio.Select(_context.Configuration); return true; }
            if (key == Keys.L) { hud.OpenTab(Loot.InventoryHud.Tab.Achievements); Core.GameAudio.Select(_context.Configuration); return true; }
            if (key == InventoryCloseKey)
            {
                hud.Close();
                Core.GameAudio.Back(_context.Configuration);
                return true;
            }
            if (key == Keys.Up) { if (!hud.TryConsumeRepeat(key)) hud.MoveCursor(-1); Core.GameAudio.Move(_context.Configuration); return true; }
            if (key == Keys.Down) { if (!hud.TryConsumeRepeat(key)) hud.MoveCursor(1); Core.GameAudio.Move(_context.Configuration); return true; }
            if (key == Keys.Left) { if (!hud.TryConsumeRepeat(key)) hud.MoveCursorHorizontal(-1); Core.GameAudio.Move(_context.Configuration); return true; }
            if (key == Keys.Right) { if (!hud.TryConsumeRepeat(key)) hud.MoveCursorHorizontal(1); Core.GameAudio.Move(_context.Configuration); return true; }
            if (key == Keys.PageUp) { hud.ChangePage(-1); Core.GameAudio.Move(_context.Configuration); return true; }
            if (key == Keys.PageDown) { hud.ChangePage(1); Core.GameAudio.Move(_context.Configuration); return true; }
            if (key == Keys.Enter) { hud.UseSelected(); Core.GameAudio.Select(_context.Configuration); return true; }
            return false;
        }

        // ====================================================================
        // Teclas do inventario do veiculo (B abre/fecha, Backspace/Esc fecha,
        // PgUp/PgDn paginam, Enter confirma quantidade, Shift+Enter move 1).
        // Navegacao e transferencia por mouse (drag-and-drop, igual a mochila).
        // ====================================================================
        private bool HandleVehicleStorageKey(Keys key, bool shift)
        {
            VehicleStorageHud hud = null;
            try { hud = _context.Services.Resolve<Loot.VehicleStorageHud>(); } catch { }
            if (hud == null || !hud.IsOpen) return false;

            // Fechamento: B ou Esc.
            if (key == VehicleStorageKey || key == Keys.Escape)
            {
                hud.Close();
                Core.GameAudio.Back(_context.Configuration);
                return true;
            }

            // Backspace: apaga digito na confirmacao; fora dela fecha o inventario.
            if (key == Keys.Back)
            {
                if (hud.IsQtyAsking)
                    hud.HandleQtyBackspace();
                else
                {
                    hud.Close();
                    Core.GameAudio.Back(_context.Configuration);
                }
                return true;
            }

            // Digitacao de quantidade.
            var digit = KeyToDigit(key);
            if (digit >= 0)
            {
                hud.HandleQtyKey((char)('0' + digit));
                return true;
            }

            // Paginacao (setas nao navegam mais; usa-se o mouse como na mochila).
            if (key == Keys.PageUp) { hud.ChangePage(-1); return true; }
            if (key == Keys.PageDown) { hud.ChangePage(1); return true; }

            // Confirmacao / transferencia.
            if (key == Keys.Enter)
            {
                if (shift)
                    hud.MoveOne();
                else if (hud.IsQtyAsking)
                    hud.ConfirmQty();
                else
                    hud.RequestQty();
                return true;
            }

            return false;
        }

        private static int KeyToDigit(Keys key)
        {
            switch (key)
            {
                case Keys.D0: case Keys.NumPad0: return 0;
                case Keys.D1: case Keys.NumPad1: return 1;
                case Keys.D2: case Keys.NumPad2: return 2;
                case Keys.D3: case Keys.NumPad3: return 3;
                case Keys.D4: case Keys.NumPad4: return 4;
                case Keys.D5: case Keys.NumPad5: return 5;
                case Keys.D6: case Keys.NumPad6: return 6;
                case Keys.D7: case Keys.NumPad7: return 7;
                case Keys.D8: case Keys.NumPad8: return 8;
                case Keys.D9: case Keys.NumPad9: return 9;
                default: return -1;
            }
        }

        private static int QuickSlotIndex(Keys key)
        {
            switch (key)
            {
                case Keys.D1:
                case Keys.NumPad1: return 0;
                case Keys.D2:
                case Keys.NumPad2: return 1;
                case Keys.D3:
                case Keys.NumPad3: return 2;
                case Keys.D4:
                case Keys.NumPad4: return 3;
                case Keys.D5:
                case Keys.NumPad5: return 4;
                default: return -1;
            }
        }

        private bool HandleFollowerOrderKey(Keys key)
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) return false;
            if (key == Keys.G)
            {
                survivors.OpenMassOrders();
                return true;
            }
            int option = key == Keys.D1 ? 1 : key == Keys.D2 ? 2 : key == Keys.D3 ? 3 : key == Keys.D4 ? 4 : 0;
            if (option == 0) return false;
            return survivors.ApplyPendingOrder(option);
        }

        public void ToggleSystemMenu()
        {
            try
            {
                var menu = _context.Services.Resolve<SystemMenuHud>();
                menu?.Toggle();
            }
            catch (Exception ex)
            {
                _context.Logger.Debug("System menu failed: {0}", ex.Message);
            }
        }

        private bool HandleSystemMenuKey(Keys key, bool shift)
        {
            SystemMenuHud menu = null;
            try { menu = _context.Services.Resolve<SystemMenuHud>(); } catch { }
            if (menu == null || !menu.IsOpen) return false;
            if (key == SystemMenuKey) { menu.Close(); Core.GameAudio.Back(_context.Configuration); return true; }
            if (key == InventoryCloseKey) { menu.Close(); Core.GameAudio.Back(_context.Configuration); return true; }
            if (key == Keys.Enter && shift) { menu.ClearSelectedSlot(); Core.GameAudio.Select(_context.Configuration); return true; }
            return false;
        }

        public void SpawnZombies(int count)
        {
            SpawnZombiesNearPlayer(count);
        }

        public void SpawnHorde()
        {
            SpawnHordeNearPlayer();
        }

        public void ClearAllZombies()
        {
            ClearZombies();
        }

        public void LogZombies()
        {
            ShowZombies();
        }

        public void LogZone()
        {
            ShowZone();
        }

        public void LogStatus()
        {
            ShowStatus();
        }

        public void BurstNoise()
        {
            NoiseBurst();
        }

        public void ToggleDebug()
        {
            IsDebugEnabled = !IsDebugEnabled;
            _context.Logger.Info($"Debug mode {(IsDebugEnabled ? "enabled" : "disabled")}.");
            Notify($"Debug {(IsDebugEnabled ? "ON" : "OFF")}");
        }

        public void ToggleOverlay()
        {
            OverlayVisible = !OverlayVisible;
            _context.Logger.Info($"Debug overlay {(OverlayVisible ? "shown" : "hidden")}.");
            Notify($"Overlay {(OverlayVisible ? "ON" : "OFF")}");
        }

        public void FireEvent(string name)
        {
            World.EventManager eventsManager = null;
            try { eventsManager = _context.Services.Resolve<World.EventManager>(); } catch { }
            if (eventsManager == null) { Notify("Sem eventos"); return; }
            string key = name.ToLowerInvariant() == "supplydrop" ? "SupplyDrop" : name;
            if (eventsManager.ForceEvent(key, true)) Notify("Evento: " + name);
            else Notify("Falhou");
        }

        public List<World.EventStatus> EventStatuses()
        {
            try
            {
                var eventsManager = _context.Services.Resolve<World.EventManager>();
                return eventsManager != null ? eventsManager.GetStatus() : new List<World.EventStatus>();
            }
            catch { return new List<World.EventStatus>(); }
        }

        public void CheatHeal()
        {
            if (_survivalManager == null) return;
            _survivalManager.HealAll();
            Notify("Healed");
        }

        public void CheatCure()
        {
            if (_survivalManager == null) return;
            _survivalManager.CureAll();
            Notify("Cured");
        }

        public void CheatEat()
        {
            if (_survivalManager == null) return;
            _survivalManager.RestoreHunger(100);
            Notify("Ate");
        }

        public void CheatDrink()
        {
            if (_survivalManager == null) return;
            _survivalManager.RestoreThirst(100);
            Notify("Drank");
        }

        public void CheatXp(int amount)
        {
            try
            {
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                if (progression != null && progression.AddDebugXp(amount)) Notify($"+{amount} XP");
            }
            catch { }
        }

        public void GiveItem(string id, int count)
        {
            if (_survivalManager == null || string.IsNullOrEmpty(id) || count <= 0) return;
            int added = _survivalManager.TryAddCapped(id, count);
            _context.Logger.Info("Admin gave {0} x{1}.", id, added);
            Notify($"+{added} {id}");
        }

        private void TryFuelNearby()
        {
            try
            {
                var fuel = _context.Services.Resolve<World.VehicleFuelManager>();
                fuel?.TryFuelInteract();
            }
            catch (Exception ex)
            {
                _context.Logger.Debug("Fuel hotkey failed: {0}", ex.Message);
            }
        }

        private void TryOpenVehicleStorage()
        {
            try
            {
                var hud = _context.Services.Resolve<Loot.VehicleStorageHud>();
                if (hud == null) return;
                var storageManager = _context.Services.Resolve<Vehicles.VehicleStorageManager>();
                if (storageManager == null) return;

                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists()) return;

                Vehicle veh = null;
                if (player.IsInVehicle())
                {
                    veh = player.CurrentVehicle;
                    if (veh != null && Vehicles.VehicleStorageManager.IsVehicleDestroyed(veh))
                    {
                        Notify("Veiculo destruido! Nao e possivel acessar o inventario.");
                        return;
                    }
                }
                else
                {
                    bool sawDestroyed = false;
                    float bestDist = float.MaxValue;
                    foreach (var candidate in GTA.World.GetNearbyVehicles(player.Position, 3.5f))
                    {
                        if (candidate == null || !candidate.Exists()) continue;
                        if (Vehicles.VehicleStorageManager.IsVehicleDestroyed(candidate))
                        {
                            sawDestroyed = true;
                            continue;
                        }
                        float d = player.Position.DistanceTo(candidate.Position);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            veh = candidate;
                        }
                    }
                    if (veh == null && sawDestroyed)
                    {
                        Notify("Veiculo destruido! Nao e possivel acessar o inventario.");
                        return;
                    }
                }

                if (veh == null || !veh.Exists()) return;
                hud.OpenForVehicle(veh);
            }
            catch (Exception ex)
            {
                _context.Logger.Debug("Open vehicle storage failed: {0}", ex.Message);
            }
        }

        private void TryLootNearby(bool shift)
        {
            try
            {
                var survivorManager = _context.Services.Resolve<Survivors.SurvivorManager>();
                if (survivorManager != null && survivorManager.TryRecruit()) return;
                if (survivorManager != null && survivorManager.TryShop()) return;
                var shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                if (shelterManager != null && shelterManager.TryShelterInteract(shift)) return;
                var vehicleGarage = _context.Services.Resolve<World.VehicleGarage>();
                if (vehicleGarage != null && vehicleGarage.TryGarageInteract()) return;
                var shopManager = _context.Services.Resolve<World.ShopManager>();
                if (shopManager != null && shopManager.TryShopInteract()) return;
            }
            catch (Exception ex)
            {
                _context.Logger.Debug("Recruit hotkey failed: {0}", ex.Message);
            }
            try
            {
                var lootManager = _context.Services.Resolve<Loot.LootManager>();
                if (shift && lootManager != null && lootManager.TryRepair()) return;
                lootManager?.TryLoot();
            }
            catch (Exception ex)
            {
                _context.Logger.Debug("Loot hotkey failed: {0}", ex.Message);
            }
        }

        private void SpawnZombiesNearPlayer(int count)
        {
            if (_zombieManager == null)
            {
                Notify("Zombie system is not available.");
                return;
            }

            var spawned = _zombieManager.SpawnZombiesNearPlayer(count);
            _context.Logger.Info("Hotkey: spawned {0}/{1} zombies near the player.", spawned, count);
            Notify(spawned > 0
                ? $"{spawned} zombie{(spawned == 1 ? "" : "s")} spawned"
                : "Could not spawn zombies now.");
        }

        private void SpawnHordeNearPlayer()
        {
            if (_hordeManager == null)
            {
                Notify("Horde system is not available.");
                return;
            }

            var spawned = _hordeManager.SpawnHordeNearPlayer(null);
            _context.Logger.Info("Hotkey: queued {0} horde.", spawned);
            Notify(spawned > 0 ? "Horde queued." : "Horde could not spawn (population at cap).");
        }

        private void ClearZombies()
        {
            if (_zombieManager == null)
            {
                Notify("Zombie system is not available.");
                return;
            }

            var removed = _zombieManager.ClearAll();
            _context.Logger.Info("Hotkey: cleared {0} zombies.", removed);
            Notify($"{removed} zombie{(removed == 1 ? "" : "s")} cleared");
        }

        private void NoiseBurst()
        {
            if (_noiseManager == null)
            {
                Notify("Noise system is not available.");
                return;
            }

            _noiseManager.EmitBurst();
            _context.Logger.Info("Hotkey: noise burst emitted at the player.");
            Notify("Noise burst emitted");
        }

        private static void Notify(string text)
        {
            UI.Notify.Show(text);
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
                _context.Logger.Info("Extinction usage: debug [on|off], overlay [on|off], status, perf, zombies, spawn zombie [n]|horde [n], clear zombies, noise [on|off|burst], types, survival, eat|drink|heal|cure|bandage|antibiotic|morphine|saline|iron, inv, xp|level|skill|addexp|achievements, event [supplydrop|outbreak|convoy|helicopter|looters|rescue|raiders|hunters], zone, zones, survivors");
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

                case "config":
                    AuditConfig();
                    return true;

                case "perf":
                    ShowPerf(Slice(args, 1));
                    return true;

                case "zombies":
                    ShowZombies();
                    return true;

                case "types":
                    ShowTypes();
                    return true;

                case "survivors":
                    ShowSurvivors();
                    return true;

                case "recipes":
                    ShowRecipes();
                    return true;

                case "xp":
                case "level":
                    ShowProgression();
                    return true;

                case "skill":
                    SpendSkill(args);
                    return true;

                case "addexp":
                    AddDebugXp(args);
                    return true;

                case "achievements":
                    ShowAchievements();
                    return true;

                case "noise":
                    HandleNoiseCommand(args);
                    return true;

                case "survival":
                    ShowSurvival();
                    return true;

                case "eat":
                    SurviveEat();
                    return true;

                case "drink":
                    SurviveDrink();
                    return true;

                case "heal":
                    SurviveHeal();
                    return true;

                case "cure":
                    SurviveCure();
                    return true;

                case "bandage":
                    SurviveBandage();
                    return true;

                case "antibiotic":
                    SurviveAntibiotic();
                    return true;

                case "morphine":
                    SurviveMorphine();
                    return true;

                case "saline":
                    if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return true; }
                    if (_survivalManager.UseSalineBag()) Notify("Soro (+50% sangue)");
                    else { _context.Logger.Info("Saline: none available or full blood."); Notify("Sem soro"); }
                    return true;

                case "iron":
                    if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return true; }
                    if (_survivalManager.UseIron()) Notify("Sulfato ferroso (60s)");
                    else { _context.Logger.Info("Iron: none available."); Notify("Sem sulfato"); }
                    return true;

                case "medkit":
                    if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return true; }
                    if (_survivalManager.UseMedkit()) Notify("Kit medico (HP full)");
                    else { _context.Logger.Info("Medkit: none available."); Notify("Sem kit medico"); }
                    return true;

                case "inv":
                    ShowInventory();
                    return true;

                case "event":
                    return HandleEventCommand(args);

                case "zone":
                    ShowZone();
                    return true;

                case "zones":
                    ShowZones();
                    return true;

                case "spawn":
                    return HandleSpawnCommand(args);

                case "clear":
                    return HandleClearCommand(args);

                default:
                    return false;
            }
        }

        private void HandleNoiseCommand(IReadOnlyList<string> args)
        {
            if (_noiseManager == null)
            {
                _context.Logger.Warning("Noise system is not available.");
                return;
            }

            if (args.Count < 2)
            {
                _context.Logger.Info("Noise is currently {0}.", _noiseManager.Enabled ? "on" : "off");
                return;
            }

            var action = args[1].ToLowerInvariant();
            if (action == "burst")
            {
                _noiseManager.EmitBurst();
                _context.Logger.Info("Noise burst emitted at the player.");
                return;
            }

            _noiseManager.Enabled = DebugCommands.ParseFlag(Slice(args, 1), _noiseManager.Enabled);
            _context.Logger.Info($"Noise {( _noiseManager.Enabled ? "enabled" : "disabled")}.");
        }

        private bool HandleSpawnCommand(IReadOnlyList<string> args)
        {
            if (args.Count < 2)
            {
                return false;
            }

            if (string.Equals(args[1], "zombie", StringComparison.OrdinalIgnoreCase))
            {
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

            if (string.Equals(args[1], "horde", StringComparison.OrdinalIgnoreCase))
            {
                DebugCommands.TryGetInt(args, 2, out var size);
                if (_hordeManager == null)
                {
                    _context.Logger.Warning("Horde system is not available.");
                    return true;
                }

                var spawned = _hordeManager.SpawnHordeNearPlayer(size > 0 ? size : (int?)null);
                _context.Logger.Info("Queued {0} horde{1}.", spawned, spawned == 1 ? "" : "s");
                return true;
            }

            return false;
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
            var max = _zombieManager?.TargetPopulation ?? 0;
            var hordes = _hordeManager?.ActiveHordeCount ?? 0;
            _context.Logger.Info("Zombies: {0}/{1} active, hordes: {2}.", count, max, hordes);
        }

        private void ShowZone()
        {
            if (_zoneManager == null) { _context.Logger.Warning("Zone system is not available."); return; }
            var z = _zoneManager.CurrentZone;
            if (z == null) _context.Logger.Info("Zone: Wilderness (Low) density={0:F2}", _zoneManager.CurrentZombieDensity);
            else _context.Logger.Info("Zone: {0} ({1}) center={2} radius={3:F0} density={4:F2} loot={5:F2}", z.Name, z.Threat, z.Center, z.Radius, z.ZombieDensity, z.LootMultiplier);
        }

        private void ShowZones()
        {
            if (_zoneManager == null) { _context.Logger.Warning("Zone system is not available."); return; }
            foreach (var z in _zoneManager.Zones)
                _context.Logger.Info("Zone {0}: center={1} radius={2:F0} threat={3} density={4:F2}", z.Name, z.Center, z.Radius, z.Threat, z.ZombieDensity);
            if (_zoneManager.Zones.Count == 0) _context.Logger.Info("No zones configured.");
        }

        private void ShowSurvival()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            var s = _survivalManager.Stats;
            _context.Logger.Info("Survival: H={0:F0} T={1:F0} F={2:F0} B={3:F0} bleed={4}x infection={5}{6} bandages={7} antibiotics={8}.",
                s.Hunger, s.Thirst, s.Fatigue, s.Blood, s.BleedStacks, s.InfectionStage,
                s.IsImmune ? " (immune)" : string.Empty, _survivalManager.Bandages, _survivalManager.Antibiotics);
        }

        private void SurviveEat()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            if (_survivalManager.TryEat()) { _context.Logger.Info("Ate: hunger restored."); Notify("Ate (hunger 100)"); }
            else { _context.Logger.Info("Eat: no canned food. Loot one with E."); Notify("Sem comida - saqueie com E"); }
        }

        private void SurviveDrink()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            if (_survivalManager.TryDrink()) { _context.Logger.Info("Drank: thirst restored."); Notify("Drank (thirst 100)"); }
            else { _context.Logger.Info("Drink: no water bottle. Loot one with E."); Notify("Sem agua - saqueie com E"); }
        }

        private void SurviveHeal()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            _survivalManager.HealAll(); _context.Logger.Info("Healed: all vitals restored."); Notify("Healed (all 100/0)");
        }

        private void SurviveMorphine()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            if (_survivalManager.UseMorphine()) Notify("Morfina (+30% HP)");
            else { _context.Logger.Info("Morphine: none available or full health."); Notify("Sem morfina"); }
        }

        private void SurviveCure()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            _survivalManager.CureAll(); _context.Logger.Info("Cured: vitals, bleeding and infection cleared."); Notify("Cured");
        }

        private void SurviveBandage()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            var nowMs = (long)System.Environment.TickCount;
            if (_survivalManager.UseBandage(nowMs)) Notify("Bandaged");
            else { _context.Logger.Info("Bandage: none available or not bleeding."); Notify("No bandage"); }
        }

        private void SurviveAntibiotic()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            var nowMs = (long)System.Environment.TickCount;
            if (_survivalManager.UseAntibiotic(nowMs)) Notify("Antibiotic taken");
            else { _context.Logger.Info("Antibiotic: none available or not infected."); Notify("No antibiotic"); }
        }

        private void ShowInventory()
        {
            if (_survivalManager == null) { _context.Logger.Warning("Survival system is not available."); return; }
            var counts = _survivalManager.Inventory.Counts;
            if (counts.Count == 0) { _context.Logger.Info("Inventory: empty."); return; }
            var parts = new System.Text.StringBuilder();
            foreach (var kv in counts) parts.Append(kv.Key).Append('=').Append(kv.Value).Append(' ');
            _context.Logger.Info("Inventory: {0}", parts.ToString().Trim());
        }

        private bool HandleEventCommand(IReadOnlyList<string> args)
        {
            World.EventManager eventsManager = null;
            try { eventsManager = _context.Services.Resolve<World.EventManager>(); } catch { }
            if (eventsManager == null) { _context.Logger.Warning("Event system is not available."); return true; }
            if (args.Count < 2) { _context.Logger.Info("Usage: event [supplydrop|outbreak|convoy|helicopter|looters|rescue|raiders|hunters]"); return true; }
            string name = args[1].ToLowerInvariant() == "supplydrop" ? "SupplyDrop" : args[1];
            if (eventsManager.ForceEvent(name)) { _context.Logger.Info("Event triggered: {0}.", name); Notify("Evento: " + name); }
            else _context.Logger.Warning("Unknown event or no player: {0}.", args[1]);
            return true;
        }

        private Progression.ProgressionManager ProgressionSystem()
        {
            try { return _context.Services.Resolve<Progression.ProgressionManager>(); }
            catch { return null; }
        }

        private void ShowProgression()
        {
            var progression = ProgressionSystem();
            if (progression == null) { _context.Logger.Warning("Progression system is not available."); return; }
            var s = progression.State;
            _context.Logger.Info("Progression: level={0} xp={1} (+{2}) points={3} kills={4} difficulty=x{5:F2}.",
                s.Level, s.TotalXp, s.XpIntoLevel, s.FreePoints, s.Kills, progression.Difficulty);
        }

        private void SpendSkill(IReadOnlyList<string> args)
        {
            var progression = ProgressionSystem();
            if (progression == null) { _context.Logger.Warning("Progression system is not available."); return; }
            if (args.Count < 2 || !Enum.TryParse<Progression.SkillId>(args[1], true, out var skill))
            {
                _context.Logger.Info("Usage: skill [combat|survival|scavenging|medical|engineering|stealth].");
                return;
            }
            if (progression.SpendSkillPoint(skill)) Notify($"{skill} +1!");
            else { _context.Logger.Info("Skill: no points or maxed."); Notify("Sem pontos"); }
        }

        private void AddDebugXp(IReadOnlyList<string> args)
        {
            var progression = ProgressionSystem();
            if (progression == null) { _context.Logger.Warning("Progression system is not available."); return; }
            int amount = 100;
            if (args.Count >= 2) int.TryParse(args[1], out amount);
            if (progression.AddDebugXp(amount)) Notify($"+{amount} XP");
        }

        private void ShowAchievements()
        {
            var progression = ProgressionSystem();
            if (progression == null) { _context.Logger.Warning("Progression system is not available."); return; }
            foreach (var def in Progression.AchievementDefs.All)
            {
                bool done = progression.State.Achievements.ContainsKey(def.Id);
                _context.Logger.Info("Achievement [{0}] {1} - {2}.", done ? "x" : " ", def.Name, def.Description);
            }
        }

        private void ShowSurvivors()
        {
            Survivors.SurvivorManager survivors = null;
            try { survivors = _context.Services.Resolve<Survivors.SurvivorManager>(); } catch { }
            if (survivors == null) { _context.Logger.Warning("Survivor system is not available."); return; }
            _context.Logger.Info("Survivors: {0} active, {1} followers.", survivors.SurvivorCount, survivors.FollowerCount);
        }

        private void ShowRecipes()
        {
            Shelter.ShelterManager shelter = null;
            try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
            if (shelter == null) { _context.Logger.Warning("Shelter system is not available."); return; }
            foreach (var recipe in shelter.Recipes)
            {
                _context.Logger.Info("Recipe {0} -> {1} x{2}{3}.", recipe.Name, recipe.Result, recipe.Count, recipe.Basic ? " [Basic]" : string.Empty);
            }
        }

        private void ShowTypes()
        {
            if (_zombieManager == null)
            {
                _context.Logger.Warning("Zombie system is not available.");
                return;
            }

            foreach (var type in _zombieManager.ZombieTypes)
            {
                if (type != null)
                {
                    _context.Logger.Info(
                        "Type {0}: hp={1}, dmg={2}, walk={3:F2}, chase={4:F2}, chance={5:P0}, models={6}{7}",
                        type.Type,
                        type.MaxHealth,
                        type.AttackDamage,
                        type.AI.WalkSpeed,
                        type.AI.ChaseSpeed,
                        type.Chance,
                        type.PedModels.Length,
                        type.ScreamRadius > 0f ? $", scream={type.ScreamRadius:F0}m" : string.Empty);
                }
            }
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

        /// <summary>Logs per-system tick costs (top consumers first).</summary>
        private void ShowPerf(IReadOnlyList<string> args)
        {
            try
            {
                var loop = _context?.GameLoop;
                if (loop == null) { Notify("Sem loop!"); return; }

                // Subcomando: perf budget <tipo> [ms] — define ou consulta o
                // orçamento de tempo por tick de um sistema.
                if (args != null && args.Count > 0 && args[0].ToLowerInvariant() == "budget")
                {
                    if (args.Count < 2)
                    {
                        _context.Logger.Info("Uso: extinction perf budget <TipoSistema> [ms]");
                        Notify("Uso no log");
                        return;
                    }
                    var typeName = args[1];
                    Type targetType = null;
                    foreach (var sys in _context?.Systems ?? new List<IGameSystem>())
                    {
                        if (string.Equals(sys.GetType().Name, typeName, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(sys.GetType().FullName, typeName, StringComparison.OrdinalIgnoreCase))
                        {
                            targetType = sys.GetType();
                            break;
                        }
                    }
                    if (targetType == null)
                    {
                        _context.Logger.Warning("Perf: tipo '{0}' não encontrado entre sistemas ativos.", typeName);
                        Notify("Tipo não encontrado (log)");
                        return;
                    }
                    if (args.Count >= 3 && double.TryParse(args[2], out var ms))
                    {
                        loop.SetBudget(targetType, ms);
                        _context.Logger.Info("Perf: orçamento de {0} definido como {1}ms.", targetType.Name, ms);
                        Notify($"Orçamento {targetType.Name}: {ms}ms");
                    }
                    else
                    {
                        var current = loop.GetBudget(targetType);
                        _context.Logger.Info("Perf: orçamento de {0} = {1}ms.", targetType.Name, current);
                        Notify($"Orçamento {targetType.Name}: {current}ms");
                    }
                    return;
                }

                var timings = loop.GetTimings(10);
                if (timings.Count == 0) { Notify("Sem amostras (aguarde ticks)."); return; }
                foreach (var timing in timings)
                    _context.Logger.Info("Perf {0}", timing);
                Notify(timings.Count + " sistema(s) no log");
            }
            catch (Exception ex) { _context.Logger.Debug("Perf failed: {0}", ex.Message); }
        }

        private void ShowStatus()
        {            var zombieCount = _zombieManager?.ZombieCount ?? 0;
            var zombieMax = _zombieManager?.TargetPopulation ?? 0;
            var hordes = _hordeManager?.ActiveHordeCount ?? 0;

            _context.Logger.Info(
                "Extinction {0} | running={1} | debug={2} | overlay={3} | zombies={4}/{5} | hordes={6} | noise={7}",
                ModInfo.Version,
                _context.IsRunning,
                IsDebugEnabled,
                OverlayVisible,
                zombieCount,
                zombieMax,
                hordes,
                _noiseManager?.Enabled == true ? "on" : "off");
        }

        private void AuditConfig()
        {
            try
            {
                var cfg = _context?.Configuration;
                if (cfg == null) { Notify("Sem config!"); return; }
                var issues = ConfigSchema.Audit(cfg);
                const int maxLines = 40;
                for (int i = 0; i < issues.Count && i < maxLines; i++)
                    _context.Logger.Warning("Config {0}", issues[i]);
                if (issues.Count > maxLines)
                    _context.Logger.Warning("Config ... and {0} more issue(s).", issues.Count - maxLines);
                var unread = new System.Collections.Generic.List<string>(cfg.UnreadKeys());
                if (issues.Count == 0 && unread.Count == 0) { Notify("Config limpa!"); return; }
                foreach (var key in unread)
                    _context.Logger.Warning("Config key never read (typo?): {0}", key);
                int total = issues.Count + unread.Count;
                Notify(total + " chave(s) suspeita(s) (log)");
                _context.Logger.Info("Config audit: {0} schema issue(s), {1} unread key(s).", issues.Count, unread.Count);
            }
            catch (Exception ex) { _context.Logger.Debug("Config audit failed: {0}", ex.Message); }
        }

        private void DrawOverlay()
        {
            var zombieCount = _zombieManager?.ZombieCount ?? 0;
            var zombieMax = _zombieManager?.TargetPopulation ?? 0;
            var queue = _zombieManager?.QueuedSpawnCount ?? 0;
            var hordes = _hordeManager?.ActiveHordeCount ?? 0;
            var noise = _noiseManager?.Enabled == true ? "on" : "off";
            var time = FormatTimeOfDay(CurrentHour());
            var mode = IsNight(CurrentHour()) ? "Night" : "Day";

            string survivalLine = "";
            if (_survivalManager != null)
            {
                var s = _survivalManager.Stats;
                survivalLine = $"\nH:{s.Hunger:F0} T:{s.Thirst:F0} F:{s.Fatigue:F0}";
            }

            string zoneLine = "";
            if (_zoneManager != null)
            {
                zoneLine = $"\nZone: {_zoneManager.CurrentZoneName} ({_zoneManager.CurrentThreat})";
            }

            string progressionLine = "";
            try
            {
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                if (progression != null)
                {
                    var p = progression.State;
                    progressionLine = $"\nLvl:{p.Level} XP:{p.TotalXp} Pts:{p.FreePoints} x{progression.Difficulty:F2}";
                }
            }
            catch { }

            var text =
                $"EXTINCTION DEBUG\n" +
                $"Version: {ModInfo.Version}\n" +
                $"Running: {_context.IsRunning}\n" +
                $"Debug: {IsDebugEnabled}\n" +
                $"Time: {time} ({mode})\n" +
                $"Zombies: {zombieCount}/{zombieMax}\n" +
                $"Spawn Queue: {queue}\n" +
                $"Hordes: {hordes}\n" +
                $"Noise: {noise}" +
                survivalLine +
                zoneLine +
                progressionLine;

            GTA.UI.Screen.ShowSubtitle(text, 1000);
        }

        private float CurrentHour()
        {
            try
            {
                return (float)GTA.World.CurrentTimeOfDay.TotalHours;
            }
            catch (Exception)
            {
                return -1f;
            }
        }

        private bool IsNight(float hour)
        {
            return hour >= _sunsetHour || hour < _sunriseHour;
        }

        private static string FormatTimeOfDay(float hour)
        {
            if (hour < 0f)
            {
                return "--:--";
            }

            var totalMinutes = (int)(hour * 60f);
            return $"{totalMinutes / 60:00}:{totalMinutes % 60:00}";
        }
    }
}
