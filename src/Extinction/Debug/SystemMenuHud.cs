using System;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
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
        private readonly GameContext _context;
        private readonly MenuShellState _shell = new MenuShellState();
        private DebugMenuHud _adminMenu;
        private ObjectPool _pool;
        private NativeMenu _menu;
        private NativeCheckboxItem _infectionItem;
        private NativeCheckboxItem _blackoutItem;
        private NativeCheckboxItem _buildEditItem;
        private NativeMenu _vehicleMenu;
        private readonly NativeItem[] _vehicleSlotItems = new NativeItem[World.VehicleGarage.MaxSlots];
        private NativeMenu _partyMenu;
        private NativeItem _partyInfoItem;
        private NativeMenu _hudMenu;
        private NativeItem _hudInfoItem;
        private NativeItem _statusItem;
        private RotaVHud.RotaVHudManager _rotaVHud;
        private MenuTheme _theme = MenuTheme.Default();
        private Survival.FreemodePlayer _freemodePlayer;
        private NativeMenu _freemodeMenu;
        private NativeItem _freemodeMaleItem;
        private NativeItem _freemodeFemaleItem;
        private NativeItem _freemodeSaveItem;
        private NativeItem _freemodeLoadItem;
        private NativeItem _freemodeNewLifeItem;
        private NativeCheckboxItem _freemodeAutoRestoreItem;
        private NativeItem _freemodeStatusItem;
        private NativeItem _freemodeGenderMaleItem;
        private NativeItem _freemodeGenderFemaleItem;
        private NativeItem _freemodeGenderNoneItem;
        private bool _blackout;
        private string _savePath;
        private bool _suppressRestore;
        private long _lastLabelRefreshMs;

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
                    || (_vehicleMenu != null && _vehicleMenu.Visible)
                    || (_hudMenu != null && _hudMenu.Visible)
                    || (_freemodeMenu != null && _freemodeMenu.Visible)
                    || (_adminMenu != null && _adminMenu.IsOpen);
            }
            catch { return false; }
        }

        /// <summary>
        /// Keeps exactly one menu visible: opening a submenu hides the
        /// parent even if LemonUI leaves both visible (overlap + dual
        /// navigation). Safe to call redundantly (same-value assigns no-op).
        /// </summary>
        private void HideMain()
        {
            try { if (_menu != null && _menu.Visible) _menu.Visible = false; } catch { }
        }

        /// <summary>
        /// Restores the parent when the last submenu closes, unless the whole
        /// session is being hidden (Toggle/Close suppress the restore).
        /// Converges with LemonUI's own Back() parent restore.
        /// </summary>
        private void RestoreMain()
        {
            try { if (_menu != null && !_menu.Visible) _menu.Visible = true; } catch { }
        }

        private bool SuppressRestore() => _suppressRestore;

        /// <summary>Selected row, for shift-actions driven by our own key handler.</summary>
        public int SelectedIndex => _menu != null ? _menu.SelectedIndex : -1;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            _theme = MenuTheme.FromConfig(_context.Configuration);
            _pool = new ObjectPool();
            _menu = new NativeMenu("Extinction", "Extinction v" + ModInfo.Version);
            _pool.Add(_menu);

            _infectionItem = new NativeCheckboxItem("Infeccao global", true);
            _infectionItem.CheckboxChanged += (sender, e) => SetInfection(_infectionItem.Checked);
            _menu.Add(_infectionItem);

            _blackoutItem = new NativeCheckboxItem("Blackout", false);
            _blackoutItem.CheckboxChanged += (sender, e) => SetBlackout(!_blackout);
            _menu.Add(_blackoutItem);

            _buildEditItem = new NativeCheckboxItem("Modo edicao construcao", false);
            _buildEditItem.CheckboxChanged += (sender, e) => SetBuildEditMode(_buildEditItem.Checked);
            _menu.Add(_buildEditItem);

            _vehicleMenu = new NativeMenu("Veiculos", "Garagem");
            _pool.Add(_vehicleMenu);
            MenuShell.WireSubmenu("Veiculos", _vehicleMenu, _shell, HideMain, SuppressRestore, RestoreMain);

            for (int i = 0; i < _vehicleSlotItems.Length; i++)
            {
                int slot = i;
                var item = new NativeItem($"Slot {slot}: -");
                item.Activated += (sender, e) => ToggleVehicleSlot(slot, false);
                MenuShell.ApplyTheme(item, _theme);
                _vehicleMenu.Add(item);
                _vehicleSlotItems[i] = item;
            }

            var placeGarageItem = new NativeItem("Colocar garagem aqui");
            placeGarageItem.Activated += (sender, e) => PlaceGarage();
            MenuShell.ApplyTheme(placeGarageItem, _theme);
            _vehicleMenu.Add(placeGarageItem);

            var vehicleEntry = new NativeSubmenuItem(_vehicleMenu, _menu) { Title = "Veiculos" };
            MenuShell.ApplyTheme(vehicleEntry, _theme);
            _menu.Add(vehicleEntry);

            _partyMenu = new NativeMenu("Party", "Seguidores");
            _pool.Add(_partyMenu);
            MenuShell.WireSubmenu("Party", _partyMenu, _shell, HideMain, SuppressRestore, RestoreMain);

            _partyInfoItem = new NativeItem("Seguidores: ?");
            _partyInfoItem.Activated += (sender, e) => LogPartyStatus();
            MenuShell.ApplyTheme(_partyInfoItem, _theme);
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
            MenuShell.ApplyTheme(partyEntry, _theme);
            _menu.Add(partyEntry);

            BuildHudMenu();

            // Submenu Personagem Freemode (modelo, aparência e nova vida).
            _freemodePlayer = _context.Services.Resolve<Survival.FreemodePlayer>();
            if (_freemodePlayer != null)
            {
                _freemodeMenu = new NativeMenu("Personagem Freemode", "Modelo e aparência");
                _pool.Add(_freemodeMenu);
                MenuShell.WireSubmenu("Personagem Freemode", _freemodeMenu, _shell, HideMain, SuppressRestore, RestoreMain);

                _freemodeMaleItem = new NativeItem("Modelo masculino");
                _freemodeMaleItem.Activated += (sender, e) =>
                {
                    _freemodePlayer.Enabled = true;
                    _freemodePlayer.ApplyModel("MP_M_Freemode_01");
                    SaveToggles();
                };
                MenuShell.ApplyTheme(_freemodeMaleItem, _theme);
                _freemodeMenu.Add(_freemodeMaleItem);

                _freemodeFemaleItem = new NativeItem("Modelo feminino");
                _freemodeFemaleItem.Activated += (sender, e) =>
                {
                    _freemodePlayer.Enabled = true;
                    _freemodePlayer.ApplyModel("MP_F_Freemode_01");
                    SaveToggles();
                };
                MenuShell.ApplyTheme(_freemodeFemaleItem, _theme);
                _freemodeMenu.Add(_freemodeFemaleItem);

                _freemodeSaveItem = new NativeItem("Salvar aparência atual");
                _freemodeSaveItem.Activated += (sender, e) =>
                {
                    var ped = GamePlayer.TryGetPed();
                    if (ped != null && ped.Exists()) _freemodePlayer.SaveAppearance(ped);
                };
                MenuShell.ApplyTheme(_freemodeSaveItem, _theme);
                _freemodeMenu.Add(_freemodeSaveItem);

                _freemodeLoadItem = new NativeItem("Carregar aparência salva");
                _freemodeLoadItem.Activated += (sender, e) =>
                {
                    var ped = GamePlayer.TryGetPed();
                    if (ped != null && ped.Exists())
                    {
                        bool ok = _freemodePlayer.LoadAppearance(ped);
                        try { GTA.UI.Notification.Show(ok ? "~g~Aparência carregada!" : "~r~Falha ao carregar aparência (arquivo pode estar corrompido)."); } catch { }
                    }
                };
                MenuShell.ApplyTheme(_freemodeLoadItem, _theme);
                _freemodeMenu.Add(_freemodeLoadItem);

                _freemodeNewLifeItem = new NativeItem("Nova vida (reaplicar modelo)");
                _freemodeNewLifeItem.Activated += (sender, e) => _freemodePlayer.ForceNewLife();
                MenuShell.ApplyTheme(_freemodeNewLifeItem, _theme);
                _freemodeMenu.Add(_freemodeNewLifeItem);

                _freemodeAutoRestoreItem = new NativeCheckboxItem("Restaurar aparência ao carregar");
                _freemodeAutoRestoreItem.Checked = _freemodePlayer.AutoRestoreAppearance;
                _freemodeAutoRestoreItem.CheckboxChanged += (sender, e) =>
                {
                    _freemodePlayer.AutoRestoreAppearance = _freemodeAutoRestoreItem.Checked;
                    SaveToggles();
                };
                MenuShell.ApplyTheme(_freemodeAutoRestoreItem, _theme);
                _freemodeMenu.Add(_freemodeAutoRestoreItem);

                _freemodeStatusItem = new NativeItem("Estado: desconhecido");
                MenuShell.ApplyTheme(_freemodeStatusItem, _theme);
                _freemodeMenu.Add(_freemodeStatusItem);

                // Selecao de genero
                _freemodeGenderMaleItem = new NativeItem("Genero: Masculino");
                _freemodeGenderMaleItem.Activated += (sender, e) =>
                {
                    _freemodePlayer.PreferredGender = "Male";
                    SaveToggles();
                    UpdateFreemodeStatus();
                };
                MenuShell.ApplyTheme(_freemodeGenderMaleItem, _theme);
                _freemodeMenu.Add(_freemodeGenderMaleItem);

                _freemodeGenderFemaleItem = new NativeItem("Genero: Feminino");
                _freemodeGenderFemaleItem.Activated += (sender, e) =>
                {
                    _freemodePlayer.PreferredGender = "Female";
                    SaveToggles();
                    UpdateFreemodeStatus();
                };
                MenuShell.ApplyTheme(_freemodeGenderFemaleItem, _theme);
                _freemodeMenu.Add(_freemodeGenderFemaleItem);

                _freemodeGenderNoneItem = new NativeItem("Genero: Manter atual");
                _freemodeGenderNoneItem.Activated += (sender, e) =>
                {
                    _freemodePlayer.PreferredGender = "None";
                    SaveToggles();
                    UpdateFreemodeStatus();
                };
                MenuShell.ApplyTheme(_freemodeGenderNoneItem, _theme);
                _freemodeMenu.Add(_freemodeGenderNoneItem);

                var freemodeEntry = new NativeSubmenuItem(_freemodeMenu, _menu) { Title = "Personagem Freemode" };
                MenuShell.ApplyTheme(freemodeEntry, _theme);
                _menu.Add(freemodeEntry);
            }

            _adminMenu = _context.Services.Resolve<DebugMenuHud>();
            if (_adminMenu == null) throw new InvalidOperationException("Admin menu service is unavailable.");
            _adminMenu.AttachTo(_menu, _pool, _shell, HideMain, SuppressRestore, RestoreMain);

            _rotaVHud = _context.Services.Resolve<RotaVHud.RotaVHudManager>();

            _statusItem = new NativeItem("Status (log)");
            _statusItem.Activated += (sender, e) => LogFullStatus();
            MenuShell.ApplyTheme(_statusItem, _theme);
            _menu.Add(_statusItem);

            MenuShell.ApplyTheme(_infectionItem, _theme);
            MenuShell.ApplyTheme(_blackoutItem, _theme);
            MenuShell.ApplyTheme(_buildEditItem, _theme);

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
                try { _shell.HideAll(); _pool?.HideAll(); _adminMenu?.Close(); } catch { }
                finally { _suppressRestore = false; }
            }
            else
            {
                CloseOtherMenus();
                _shell.ShowMain();
                _menu.Visible = true;
                UpdateFreemodeStatus();
            }
        }

        public void Close()
        {
            _suppressRestore = true;
            try { _shell.HideAll(); _pool?.HideAll(); _adminMenu?.Close(); } catch { }
            finally { _suppressRestore = false; }
        }

        private void CloseOtherMenus()
        {
            try { var m = _context.Services.Resolve<Loot.InventoryHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Survivors.TraderHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Shelter.ShelterHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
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
            if (!IsOpen)
            {
                try { _shell.HideAll(); } catch { }
                return;
            }
            try
            {
                // Rótulos dinâmicos só precisam atualizar periodicamente (~250 ms),
                // não a cada frame. _pool.Process() segue executando todo frame
                // para manter a navegação dos menus LemonUI responsiva.
                var nowMs = (long)Environment.TickCount;
                if (nowMs - _lastLabelRefreshMs >= 250)
                {
                    _lastLabelRefreshMs = nowMs;
                    RefreshDynamicLabels();
                }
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

                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                if (shelter != null && _buildEditItem != null && _buildEditItem.Checked != shelter.BuildEditMode)
                {
                    _buildEditItem.Checked = shelter.BuildEditMode;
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

                try
                {
                    var hud = Hud();
                    if (_hudInfoItem != null)
                    {
                        _hudInfoItem.Title = hud != null
                            ? $"X:{hud.HudOffsetX:F0} Y:{hud.HudOffsetY:F0} S:{hud.HudScale:F1}"
                            : "X:? Y:? S:?";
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

        private bool _buildEditMode;

        private void SetBuildEditMode(bool enabled)
        {
            _buildEditMode = enabled;
            try
            {
                var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                shelter?.SetBuildEditMode(enabled);
            }
            catch { }
            SaveToggles();
            Logger.Info("Build edit mode {0}.", enabled ? "ON" : "OFF");
            Notification.Show("Modo edicao construcao " + (enabled ? "ON" : "OFF"));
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
                if (!SystemMenuSave.TryParse(
                        text,
                        curInfection,
                        _blackout,
                        _buildEditMode,
                        _freemodePlayer != null && _freemodePlayer.Enabled,
                        _freemodePlayer != null && _freemodePlayer.AutoRestoreAppearance,
                        out var infection,
                        out var blackout,
                        out var buildEditMode,
                        out var freemodeEnabled,
                        out var freemodeAutoRestore)) return;

                var manager = _context.Services.Resolve<Zombies.Infection.InfectionManager>();
                if (manager != null) manager.SetEnabled(infection);
                if (_infectionItem != null) _infectionItem.Checked = infection;
                if (_blackoutItem != null) _blackoutItem.Checked = blackout;
                if (_buildEditItem != null) _buildEditItem.Checked = buildEditMode;
                _blackout = blackout;
                _buildEditMode = buildEditMode;
                try
                {
                    var shelter = _context.Services.Resolve<Shelter.ShelterManager>();
                    shelter?.SetBuildEditMode(buildEditMode);
                }
                catch { }

                // Restaura o estado do Freemode salvo entre sessões.
                if (_freemodePlayer != null)
                {
                    _freemodePlayer.Enabled = freemodeEnabled;
                    _freemodePlayer.AutoRestoreAppearance = freemodeAutoRestore;
                    if (_freemodeAutoRestoreItem != null)
                        _freemodeAutoRestoreItem.Checked = freemodeAutoRestore;
                }
                Logger.Info(
                    "System menu toggles restored (infection={0}, blackout={1}, buildEditMode={2}, freemode={3}, freemodeAutoRestore={4}).",
                    infection, blackout, buildEditMode, freemodeEnabled, freemodeAutoRestore);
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
                bool freemodeEnabled = _freemodePlayer != null && _freemodePlayer.Enabled;
                bool freemodeAutoRestore = _freemodePlayer != null && _freemodePlayer.AutoRestoreAppearance;
                string text = "SaveVersion=" + Core.SaveFiles.SaveVersion + "\r\n"
                    + SystemMenuSave.Format(CurrentInfection(), _blackout, _buildEditMode, freemodeEnabled, freemodeAutoRestore);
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
                MenuShell.AddAction(_partyMenu, title, action,
                    ex => Logger.Debug("Party action failed: {0}", ex.Message), _theme);
            }
            catch { }
        }

        private Survival.SurvivalHud Hud()
        {
            try { return _context.Services.Resolve<Survival.SurvivalHud>(); }
            catch { return null; }
        }

        private void BuildHudMenu()
        {
            _hudMenu = new NativeMenu("HUD", "Posicao e escala");
            _pool.Add(_hudMenu);
            MenuShell.WireSubmenu("HUD", _hudMenu, _shell, HideMain, SuppressRestore, RestoreMain);

            _hudInfoItem = new NativeItem("X:0 Y:0 S:1.0");
            MenuShell.ApplyTheme(_hudInfoItem, _theme);
            _hudMenu.Add(_hudInfoItem);

            AddHudItem("Mover esquerda", () => Hud()?.NudgeHud(-10f, 0f));
            AddHudItem("Mover direita", () => Hud()?.NudgeHud(10f, 0f));
            AddHudItem("Mover cima", () => Hud()?.NudgeHud(0f, -10f));
            AddHudItem("Mover baixo", () => Hud()?.NudgeHud(0f, 10f));
            AddHudItem("Saltar esq.", () => Hud()?.NudgeHud(-100f, 0f));
            AddHudItem("Saltar dir.", () => Hud()?.NudgeHud(100f, 0f));
            AddHudItem("Escala +", () => Hud()?.ChangeHudScale(0.1f));
            AddHudItem("Escala -", () => Hud()?.ChangeHudScale(-0.1f));

            var rotaVItem = new NativeCheckboxItem("HUD RotaV (acima minimapa)", true);
            rotaVItem.CheckboxChanged += (sender, e) =>
            {
                try { _rotaVHud.Visible = rotaVItem.Checked; } catch { }
            };
            MenuShell.ApplyTheme(rotaVItem, _theme);
            _hudMenu.Add(rotaVItem);

            AddHudItem("Resetar HUD", () => Hud()?.ResetHud());

            var hudEntry = new NativeSubmenuItem(_hudMenu, _menu) { Title = "HUD" };
            MenuShell.ApplyTheme(hudEntry, _theme);
            _menu.Add(hudEntry);
        }

        private void AddHudItem(string title, Action action)
        {
            try
            {
                MenuShell.AddAction(_hudMenu, title, action,
                    ex => Logger.Debug("HUD action failed: {0}", ex.Message), _theme);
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

        private void UpdateFreemodeStatus()
        {
            try
            {
                if (_freemodePlayer == null || _freemodeStatusItem == null) return;
                bool applied = _freemodePlayer.IsApplied;
                string gender = _freemodePlayer.PreferredGender;
                string model = gender.Equals("Female", StringComparison.OrdinalIgnoreCase) ? "Feminino" :
                               gender.Equals("None", StringComparison.OrdinalIgnoreCase) ? "Manter atual" : "Masculino";
                _freemodeStatusItem.Title = applied ? $"Estado: Aplicado ({model})" : "Estado: Nao aplicado";
            }
            catch { }
        }

        public void Shutdown()
        {
            try { BlackoutManager.Disable(); } catch { }
            try { _shell.HideAll(); _pool?.HideAll(); } catch { }
        }
    }
}
