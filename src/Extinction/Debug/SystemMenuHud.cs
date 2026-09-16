using System;
using System.Drawing;
using Extinction.Core;
using GTA;
using GTA.Native;
using GTA.UI;
using LemonUI;
using LemonUI.Menus;

namespace Extinction.Debug
{
    /// <summary>
    /// F10 system menu (global infection, blackout, garage slots, status)
    /// implemented with LemonUI NativeMenu. Item logic is unchanged from the
    /// previous SHVDN-drawn version; LemonUI owns navigation, sounds and
    /// control locking while visible.
    /// </summary>
    public sealed class SystemMenuHud : IGameSystem, IFrequencyTickable
    {
        private static readonly Color Neon = Color.FromArgb(255, 0, 255, 102);

        private readonly GameContext _context;
        private ObjectPool _pool;
        private NativeMenu _menu;
        private NativeCheckboxItem _infectionItem;
        private NativeCheckboxItem _blackoutItem;
        private NativeMenu _vehicleMenu;
        private readonly NativeItem[] _vehicleSlotItems = new NativeItem[World.VehicleGarage.MaxSlots];
        private NativeMenu _partyMenu;
        private NativeItem _partyInfoItem;
        private NativeItem _statusItem;
        private bool _blackout;
        private string _savePath;
        private bool _suppressRestore;

        public SystemMenuHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen => AnyMenuOpen();

        /// <summary>True when the main menu or any submenu is visible.</summary>
        private bool AnyMenuOpen()
        {
            try
            {
                return (_menu != null && _menu.Visible)
                    || (_partyMenu != null && _partyMenu.Visible)
                    || (_vehicleMenu != null && _vehicleMenu.Visible);
            }
            catch { return false; }
        }

        private bool AnySubmenuVisible()
        {
            try
            {
                return (_partyMenu != null && _partyMenu.Visible)
                    || (_vehicleMenu != null && _vehicleMenu.Visible);
            }
            catch { return false; }
        }

        /// <summary>
        /// Keeps exactly one menu visible: opening a submenu hides the
        /// parent even if LemonUI leaves both visible (overlap + dual
        /// navigation). Safe to call redundantly (same-value assigns no-op).
        /// </summary>
        private void OnSubmenuShown(object sender, EventArgs e)
        {
            try { if (_menu != null && _menu.Visible) _menu.Visible = false; } catch { }
        }

        /// <summary>
        /// Restores the parent when a submenu closes, unless the whole
        /// session is being hidden (Toggle/Close suppress the restore).
        /// Converges with LemonUI's own Back() parent restore.
        /// </summary>
        private void OnSubmenuClosed(object sender, EventArgs e)
        {
            try
            {
                if (_suppressRestore) return;
                if (_menu != null && !_menu.Visible && !AnySubmenuVisible()) _menu.Visible = true;
            }
            catch { }
        }

        /// <summary>Selected row, for shift-actions driven by our own key handler.</summary>
        public int SelectedIndex => _menu != null ? _menu.SelectedIndex : -1;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            _pool = new ObjectPool();
            _menu = new NativeMenu("Extinction", "Extinction v" + ModInfo.Version);
            _pool.Add(_menu);

            _infectionItem = new NativeCheckboxItem("Infeccao global", true);
            _infectionItem.CheckboxChanged += (sender, e) => SetInfection(_infectionItem.Checked);
            _menu.Add(_infectionItem);

            _blackoutItem = new NativeCheckboxItem("Blackout", false);
            _blackoutItem.CheckboxChanged += (sender, e) => SetBlackout(!_blackout);
            _menu.Add(_blackoutItem);

            _vehicleMenu = new NativeMenu("Veiculos", "Garagem");
            _pool.Add(_vehicleMenu);
            _vehicleMenu.Shown += OnSubmenuShown;
            _vehicleMenu.Closed += OnSubmenuClosed;

            for (int i = 0; i < _vehicleSlotItems.Length; i++)
            {
                int slot = i;
                var item = new NativeItem($"Slot {slot}: -");
                item.Activated += (sender, e) => ToggleVehicleSlot(slot, false);
                ApplyNeon(item);
                _vehicleMenu.Add(item);
                _vehicleSlotItems[i] = item;
            }

            var placeGarageItem = new NativeItem("Colocar garagem aqui");
            placeGarageItem.Activated += (sender, e) => PlaceGarage();
            ApplyNeon(placeGarageItem);
            _vehicleMenu.Add(placeGarageItem);

            var vehicleEntry = new NativeSubmenuItem(_vehicleMenu, _menu) { Title = "Veiculos" };
            ApplyNeon(vehicleEntry);
            _menu.Add(vehicleEntry);

            _partyMenu = new NativeMenu("Party", "Seguidores");
            _pool.Add(_partyMenu);
            _partyMenu.Shown += OnSubmenuShown;
            _partyMenu.Closed += OnSubmenuClosed;

            _partyInfoItem = new NativeItem("Seguidores: ?");
            _partyInfoItem.Activated += (sender, e) => LogPartyStatus();
            ApplyNeon(_partyInfoItem);
            _partyMenu.Add(_partyInfoItem);

            AddPartyItem("Seguir", () => PartyOrderNearest(Survivors.SurvivorManager.FollowerOrder.Follow));
            AddPartyItem("Guardar", () => PartyOrderNearest(Survivors.SurvivorManager.FollowerOrder.Guard));
            AddPartyItem("Aguardar", () => PartyOrderNearest(Survivors.SurvivorManager.FollowerOrder.Hold));
            AddPartyItem("Dispensar", () => PartyOrderNearest(Survivors.SurvivorManager.FollowerOrder.Dismiss));
            AddPartyItem("Todos: Seguir", () => PartyOrderAll(Survivors.SurvivorManager.FollowerOrder.Follow));
            AddPartyItem("Todos: Guardar", () => PartyOrderAll(Survivors.SurvivorManager.FollowerOrder.Guard));
            AddPartyItem("Todos: Aguardar", () => PartyOrderAll(Survivors.SurvivorManager.FollowerOrder.Hold));
            AddPartyItem("Todos: Dispensar", () => PartyOrderAll(Survivors.SurvivorManager.FollowerOrder.Dismiss));
            AddPartyItem("Dar arma", PartyGiveWeapon);
            AddPartyItem("Tomar arma", PartyTakeWeapon);
            AddPartyItem("Embarcar", PartyBoard);
            AddPartyItem("Desembarcar", PartyExit);
            AddPartyItem("Recrutar", PartyRecruit);
            AddPartyItem("Reagrupar", PartyRegroup);
            AddPartyItem("Curar seguidor", PartyHeal);

            var partyEntry = new NativeSubmenuItem(_partyMenu, _menu) { Title = "Party" };
            ApplyNeon(partyEntry);
            _menu.Add(partyEntry);

            _statusItem = new NativeItem("Status (log)");
            _statusItem.Activated += (sender, e) => LogFullStatus();
            _menu.Add(_statusItem);

            ApplyNeon(_infectionItem);
            ApplyNeon(_blackoutItem);

            _infectionItem.Checked = CurrentInfection();

            var configPath = _context.Configuration?.FilePath;
            _savePath = !string.IsNullOrEmpty(configPath)
                ? System.IO.Path.Combine(System.IO.Path.GetDirectoryName(configPath), "extinction_system.ini")
                : null;
            LoadSavedToggles();
            ApplyBlackoutState(_blackout);

            Logger.Info("System menu initialized (F10, LemonUI).");
        }

        public void Toggle()
        {
            if (_menu == null) return;
            if (AnyMenuOpen())
            {
                _suppressRestore = true;
                try { _pool?.HideAll(); } catch { }
                finally { _suppressRestore = false; }
            }
            else
            {
                _menu.Visible = true;
            }
        }

        public void Close()
        {
            _suppressRestore = true;
            try { _pool?.HideAll(); } catch { }
            finally { _suppressRestore = false; }
        }

        /// <summary>Clears the vehicle slot under the cursor (Shift+Enter inside the Veiculos submenu).</summary>
        public void ClearSelectedSlot()
        {
            if (_vehicleMenu == null || !_vehicleMenu.Visible) return;
            int index = _vehicleMenu.SelectedIndex;
            if (index < 0 || index >= _vehicleSlotItems.Length) return;
            ToggleVehicleSlot(index, true);
        }

        /// <summary>Selected row of the vehicle submenu, or -1.</summary>
        public int SelectedVehicleIndex => _vehicleMenu != null ? _vehicleMenu.SelectedIndex : -1;

        public void Tick()
        {
            if (!IsOpen) return;
            try
            {
                RefreshDynamicLabels();
                _pool.Process();
            }
            catch (Exception ex)
            {
                Logger.Debug("System menu tick failed: {0}", ex.Message);
            }
        }

        private void RefreshDynamicLabels()
        {
            try
            {
                var infection = _context.Services.Resolve<Zombies.Infection.InfectionManager>();
                if (infection != null && _infectionItem.Checked != infection.IsEnabled)
                {
                    _infectionItem.Checked = infection.IsEnabled;
                }

                var garage = _context.Services.Resolve<World.VehicleGarage>();
                for (int i = 0; i < _vehicleSlotItems.Length; i++)
                {
                    string label = garage != null ? garage.SlotLabel(i) : "-";
                    _vehicleSlotItems[i].Title = $"Slot {i}: {label}";
                }

                try
                {
                    var survivors = _context.Services.Resolve<Survivors.SurvivorManager>();
                    if (_partyInfoItem != null)
                    {
                        _partyInfoItem.Title = "Seguidores: " + (survivors != null ? survivors.PartySummary() : "?");
                    }
                }
                catch { }

                _menu.Name = StatusLine();
            }
            catch (Exception ex)
            {
                Logger.Debug("System menu refresh failed: {0}", ex.Message);
            }
        }

        private static void ApplyNeon(NativeItem item)
        {
            try
            {
                item.Colors.BackgroundHovered = Neon;
                item.Colors.TitleHovered = Color.Black;
            }
            catch { }
        }

        /// <summary>
        /// Applies the infection state coming from the checkbox itself, so a
        /// duplicate event can never invert the toggle.
        /// </summary>
        private void SetInfection(bool enabled)
        {
            try
            {
                var infection = _context.Services.Resolve<Zombies.Infection.InfectionManager>();
                if (infection == null) return;
                infection.SetEnabled(enabled);
                SaveToggles();
                Logger.Info("Global infection {0}.", enabled ? "ON" : "OFF");
                Notification.Show("Infeccao global " + (enabled ? "ON" : "OFF"));
            }
            catch { }
        }

        /// <summary>
        /// Applies the blackout state coming from the checkbox itself, so a
        /// duplicate event can never invert the toggle.
        /// </summary>
        private void SetBlackout(bool enabled)
        {
            _blackout = enabled;

            BlackoutManager.SetEnabled(enabled);

            SaveToggles();

            Logger.Info(
                "Blackout {0}.",
                enabled ? "ON" : "OFF"
            );

            Notification.Show(
                "Blackout " + (enabled ? "ON" : "OFF")
            );
        }

        private static void ApplyBlackoutState(bool enabled)
        {
            // Single source of truth lives in BlackoutManager (city +
            // vehicle natives with the documented mapping); the F10 init
            // path delegates so toggle/load/shutdown can never diverge.
            try { BlackoutManager.SetEnabled(enabled); } catch { }
        }

        private bool CurrentInfection()
        {
            try
            {
                var infection = _context.Services.Resolve<Zombies.Infection.InfectionManager>();
                return infection != null && infection.IsEnabled;
            }
            catch { return false; }
        }

        private void LoadSavedToggles()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                string text = null;
                if (Core.SaveFiles.TryReadText(_savePath, out var main)
                    && Core.SaveFiles.IsSupportedVersion(main)) text = main;
                else if (Core.SaveFiles.TryReadBackupText(_savePath, out var backup)
                    && Core.SaveFiles.IsSupportedVersion(backup)) text = backup;
                if (text == null) return;

                text = Core.SaveMigration.Migrate(text);
                bool curInfection = CurrentInfection();
                if (!SystemMenuSave.TryParse(text, curInfection, _blackout, out var infection, out var blackout)) return;

                var manager = _context.Services.Resolve<Zombies.Infection.InfectionManager>();
                if (manager != null) manager.SetEnabled(infection);
                if (_infectionItem != null) _infectionItem.Checked = infection;
                if (_blackoutItem != null) _blackoutItem.Checked = blackout;
                _blackout = blackout;
                Logger.Info("System menu toggles restored (infection={0}, blackout={1}).", infection, blackout);
            }
            catch (Exception ex)
            {
                Logger.Debug("System menu load failed: {0}", ex.Message);
            }
        }

        private void SaveToggles()
        {
            if (string.IsNullOrEmpty(_savePath)) return;
            try
            {
                string text = "SaveVersion=" + Core.SaveFiles.SaveVersion + "\r\n"
                    + SystemMenuSave.Format(CurrentInfection(), _blackout);
                Core.SaveFiles.WriteAtomic(_savePath, text);
            }
            catch (Exception ex)
            {
                Logger.Debug("System menu save failed: {0}", ex.Message);
            }
        }

        private void ToggleVehicleSlot(int index)
        {
            ToggleVehicleSlot(index, false);
        }

        private void ToggleVehicleSlot(int index, bool shift)
        {
            try
            {
                var garage = _context.Services.Resolve<World.VehicleGarage>();
                if (garage == null) return;
                if (!garage.HasSlot(index))
                {
                    if (garage.SaveSlot(index)) Notification.Show($"Veiculo salvo [{index}]!");
                    else Notification.Show("Sem veiculo perto!");
                }
                else if (shift)
                {
                    if (garage.ClearSlot(index)) Notification.Show($"Slot [{index}] livre!");
                }
                else if (garage.IsStored(index))
                {
                    if (garage.SpawnSlot(index)) Notification.Show($"Veiculo [{index}] chamado!");
                    else Notification.Show("Falhou!");
                }
                else if (garage.IsActiveLive(index))
                {
                    if (garage.GoToSlotVehicle(index)) Notification.Show($"Indo ate [{index}]!");
                    else Notification.Show("Saia do veiculo!");
                }
                else
                {
                    if (garage.SpawnSlot(index)) Notification.Show($"Veiculo [{index}] chamado!");
                    else Notification.Show("Falhou!");
                }
            }
            catch { }
        }

        private void PlaceGarage()
        {
            try
            {
                var garage = _context.Services.Resolve<World.VehicleGarage>();
                if (garage == null) return;
                if (garage.PlaceGarage()) Notification.Show("Garagem colocada!");
                else Notification.Show("Falhou!");
            }
            catch { }
        }

        private void AddPartyItem(string title, Action action)
        {
            try
            {
                var item = new NativeItem(title);
                item.Activated += (sender, e) =>
                {
                    try { action(); } catch (Exception ex) { Logger.Debug("Party action failed: {0}", ex.Message); }
                };
                ApplyNeon(item);
                _partyMenu.Add(item);
            }
            catch { }
        }

        private Survivors.SurvivorManager PartyManager()
        {
            try { return _context.Services.Resolve<Survivors.SurvivorManager>(); }
            catch { return null; }
        }

        private void PartyOrderNearest(Survivors.SurvivorManager.FollowerOrder order)
        {
            try { PartyManager()?.OrderNearest(order); } catch { }
        }

        private void PartyOrderAll(Survivors.SurvivorManager.FollowerOrder order)
        {
            try { PartyManager()?.OrderAll(order); } catch { }
        }

        private void PartyGiveWeapon()
        {
            try { PartyManager()?.GiveWeaponToFollower(); } catch { }
        }

        private void PartyTakeWeapon()
        {
            try { PartyManager()?.TakeWeaponFromFollower(); } catch { }
        }

        private void PartyBoard()
        {
            try { PartyManager()?.BoardFollowers(); } catch { }
        }

        private void PartyExit()
        {
            try { PartyManager()?.ExitFollowers(); } catch { }
        }

        private void PartyRecruit()
        {
            try { PartyManager()?.TryRecruit(); } catch { }
        }

        private void PartyRegroup()
        {
            try { PartyManager()?.Regroup(); } catch { }
        }

        private void PartyHeal()
        {
            try { PartyManager()?.HealNearestFollower(); } catch { }
        }

        private void LogPartyStatus()
        {
            try { PartyManager()?.LogPartyStatus(); } catch { }
        }

        private string StatusLine()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                var survival = _context.Services.Resolve<Survival.SurvivalManager>();
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                var s = survival?.Stats;
                var p = progression?.State;
                return $"HP:{(player != null ? player.Health : 0)} H:{s?.Hunger ?? 0:F0} T:{s?.Thirst ?? 0:F0} Nv:{p?.Level ?? 1}";
            }
            catch { return string.Empty; }
        }

        private void LogFullStatus()
        {
            try
            {
                var player = GamePlayer.TryGetPed();
                var survival = _context.Services.Resolve<Survival.SurvivalManager>();
                var progression = _context.Services.Resolve<Progression.ProgressionManager>();
                var s = survival?.Stats;
                var p = progression?.State;
                _context.Logger.Info("Status: hp={0} H={1:F0} T={2:F0} F={3:F0} B={4:F0} lvl={5} pos={6}.",
                    player != null ? player.Health : -1,
                    s != null ? s.Hunger : -1, s != null ? s.Thirst : -1,
                    s != null ? s.Fatigue : -1, s != null ? s.Blood : -1,
                    p != null ? p.Level : -1,
                    player != null ? player.Position.ToString() : "?");
                Notification.Show("Status no log!");
            }
            catch { }
        }

        public void Shutdown()
        {
            try { BlackoutManager.Disable(); } catch { }
            try { _pool?.HideAll(); } catch { }
        }
    }
}
