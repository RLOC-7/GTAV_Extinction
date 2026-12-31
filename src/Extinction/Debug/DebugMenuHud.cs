using System;
using Extinction.Core;
using Extinction.UI;
using Extinction.World;
using GTA.UI;
using LemonUI;
using LemonUI.Menus;

namespace Extinction.Debug
{
    /// <summary>
    /// Admin menu (zombies, events, player, items, world) nested under the F10
    /// system menu. LemonUI owns navigation, sounds and control locking while
    /// visible. Dynamic rows (zombie count, event
    /// status, vitals, zone) refresh every tick; text comes from the pure
    /// <see cref="AdminMenuLabels"/>.
    /// </summary>
    public sealed class DebugMenuHud : IGameSystem, IFrequencyTickable
    {
        private static readonly WorldEventType[] EventOrder =
        {
            WorldEventType.SupplyDrop,
            WorldEventType.Outbreak,
            WorldEventType.Convoy,
            WorldEventType.Helicopter,
            WorldEventType.Looters,
            WorldEventType.Rescue,
            WorldEventType.Raiders,
            WorldEventType.Hunters
        };

        private readonly GameContext _context;
        private readonly DebugManager _debugManager;
        private MenuShellState _shell;
        private MenuTheme _theme = MenuTheme.Default();
        private ObjectPool _pool;
        private NativeMenu _menu;
        private NativeMenu _zombieMenu;
        private NativeMenu _eventMenu;
        private NativeMenu _playerMenu;
        private NativeMenu _itemMenu;
        private NativeMenu _worldMenu;
        private NativeItem _zombieInfoItem;
        private readonly NativeItem[] _eventItems = new NativeItem[8];
        private NativeItem _playerInfoItem;
        private NativeCheckboxItem _debugItem;
        private NativeCheckboxItem _overlayItem;
        private NativeItem _zoneItem;
        private bool _suppressRestore;
        private bool _attached;

        public DebugMenuHud(GameContext context, DebugManager debugManager, MenuShellState parentShell = null)
        {
            _context = context;
            _debugManager = debugManager;
            _shell = parentShell;
            Logger.Info("Admin menu ready to attach to F10.");
        }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen => AnyMenuOpen();

        private Logger Logger => _context.Logger;

        /// <summary>True when the main menu or any submenu is visible.</summary>
        private bool AnyMenuOpen()
        {
            try
            {
                return (_menu != null && _menu.Visible)
                    || (_zombieMenu != null && _zombieMenu.Visible)
                    || (_eventMenu != null && _eventMenu.Visible)
                    || (_playerMenu != null && _playerMenu.Visible)
                    || (_itemMenu != null && _itemMenu.Visible)
                    || (_worldMenu != null && _worldMenu.Visible);
            }
            catch { return false; }
        }

        /// <summary>Keeps the admin root hidden while one of its categories is open.</summary>
        private void HideMain()
        {
            try { if (_menu != null && _menu.Visible) _menu.Visible = false; } catch { }
        }

        /// <summary>
        /// Restores the admin root when the last category closes, unless the
        /// whole menu tree is being hidden.
        /// Converges with LemonUI's own Back() parent restore.
        /// </summary>
        private void RestoreMain()
        {
            try { if (_menu != null && !_menu.Visible) _menu.Visible = true; } catch { }
        }

        public void Initialize()
        {
            _theme = MenuTheme.FromConfig(_context.Configuration);
            Logger.Info("Admin menu ready to attach to F10.");
        }

        public void AttachTo(
            NativeMenu parent,
            ObjectPool pool,
            MenuShellState parentShell,
            Action hideParent,
            Func<bool> suppressParentRestore,
            Action restoreParent)
        {
            if (parent == null) throw new ArgumentNullException(nameof(parent));
            if (pool == null) throw new ArgumentNullException(nameof(pool));
            if (parentShell == null) throw new ArgumentNullException(nameof(parentShell));
            if (_attached) throw new InvalidOperationException("Admin menu is already attached.");

            _shell = parentShell;
            _pool = pool;
            _menu = new NativeMenu("ADMINISTRACAO", "Debug, eventos e ferramentas");
            _pool.Add(_menu);

            BuildZombieMenu();
            BuildEventMenu();
            BuildPlayerMenu();
            BuildItemMenu();
            BuildWorldMenu();

            var entry = new NativeSubmenuItem(_menu, parent) { Title = "Administracao (debug)" };
            MenuShell.ApplyTheme(entry, _theme);
            parent.Add(entry);

            _menu.Shown += (sender, e) =>
            {
                try
                {
                    parentShell.SubmenuShown("Admin");
                    if (hideParent != null) hideParent();
                }
                catch { }
            };
            _menu.Closed += (sender, e) =>
            {
                try
                {
                    if (suppressParentRestore != null && suppressParentRestore()) return;
                    if (_shell.OpenSubmenus.Count > 0) return;
                    if (parentShell.SubmenuClosed("Admin") && restoreParent != null) restoreParent();
                }
                catch { }
            };

            _attached = true;
        }

        private NativeMenu NewSubmenu(string title, string subtitle)
        {
            var menu = new NativeMenu(title, subtitle);
            _pool.Add(menu);
            MenuShell.WireSubmenu(title, menu, _shell, HideMain, () => _suppressRestore, RestoreMain);
            var entry = new NativeSubmenuItem(menu, _menu) { Title = title };
            MenuShell.ApplyTheme(entry, _theme);
            _menu.Add(entry);
            return menu;
        }

        private NativeItem AddAction(NativeMenu menu, string title, Action action)
        {
            return MenuShell.AddAction(menu, title, action,
                ex => Logger.Debug("Admin action failed: {0}", ex.Message), _theme);
        }

        private void BuildZombieMenu()
        {
            _zombieMenu = NewSubmenu("Zumbis", "Spawn e limpeza");
            _zombieInfoItem = new NativeItem("Zumbis: ?");
            _zombieInfoItem.Activated += (sender, e) => Safe(() => _debugManager.LogZombies());
            MenuShell.ApplyTheme(_zombieInfoItem, _theme);
            _zombieMenu.Add(_zombieInfoItem);

            AddAction(_zombieMenu, "Spawn 5 zumbis", () => _debugManager.SpawnZombies(5));
            AddAction(_zombieMenu, "Spawn 20 zumbis", () => _debugManager.SpawnZombies(20));
            AddAction(_zombieMenu, "Spawn horda", () => _debugManager.SpawnHorde());
            AddAction(_zombieMenu, "Limpar zumbis", () => _debugManager.ClearAllZombies());
            AddAction(_zombieMenu, "Contar (log)", () => _debugManager.LogZombies());
        }

        private void BuildEventMenu()
        {
            _eventMenu = NewSubmenu("Eventos", "Forcar evento");
            for (int i = 0; i < EventOrder.Length; i++)
            {
                var type = EventOrder[i];
                var item = new NativeItem(AdminMenuLabels.EventLabel(type));
                string id = type.ToString();
                item.Activated += (sender, e) => Safe(() => _debugManager.FireEvent(id));
                MenuShell.ApplyTheme(item, _theme);
                _eventMenu.Add(item);
                _eventItems[i] = item;
            }
        }

        private void BuildPlayerMenu()
        {
            _playerMenu = NewSubmenu("Player", "Cheats e status");
            _playerInfoItem = new NativeItem("H:? T:? F:? Nv:?");
            _playerInfoItem.Activated += (sender, e) => Safe(() => _debugManager.LogStatus());
            MenuShell.ApplyTheme(_playerInfoItem, _theme);
            _playerMenu.Add(_playerInfoItem);

            AddAction(_playerMenu, "Curar tudo", () => _debugManager.CheatHeal());
            AddAction(_playerMenu, "Curar status", () => _debugManager.CheatCure());
            AddAction(_playerMenu, "Comer", () => _debugManager.CheatEat());
            AddAction(_playerMenu, "Beber", () => _debugManager.CheatDrink());
            AddAction(_playerMenu, "+1000 XP", () => _debugManager.CheatXp(1000));

            _debugItem = new NativeCheckboxItem("Debug", _debugManager.IsDebugEnabled);
            _debugItem.CheckboxChanged += (sender, e) => Safe(() =>
            {
                if (_debugManager.IsDebugEnabled != _debugItem.Checked) _debugManager.ToggleDebug();
            });
            _playerMenu.Add(_debugItem);

            _overlayItem = new NativeCheckboxItem("Overlay", _debugManager.OverlayVisible);
            _overlayItem.CheckboxChanged += (sender, e) => Safe(() =>
            {
                if (_debugManager.OverlayVisible != _overlayItem.Checked) _debugManager.ToggleOverlay();
            });
            _playerMenu.Add(_overlayItem);

            MenuShell.ApplyTheme(_debugItem, _theme);
            MenuShell.ApplyTheme(_overlayItem, _theme);
        }

        private void BuildItemMenu()
        {
            _itemMenu = NewSubmenu("Itens", "Dar item");
            Give("Bandage", 5, "Bandage x5");
            Give("Antibiotic", 3, "Antibiotic x3");
            Give("Medkit", 2, "Medkit x2");
            Give("Morphine", 2, "Morphine x2");
            Give("SalineBag", 2, "Soro x2");
            Give("IronTablets", 3, "Sulfato x3");
            Give("CannedFood", 5, "Comida x5");
            Give("WaterBottle", 5, "Agua x5");
            Give("Gold", 20, "Ouro x20");
            Give("Cloth", 10, "Tecido x10");
            Give("Scrap", 10, "Sucata x10");
            Give("Metal", 5, "Metal x5");
            Give("Plank", 10, "Tabua x10");
            Give("Nails", 20, "Pregos x20");
            Give("BarbedWire", 5, "Arame farpado x5");
            Give("Sand", 10, "Areia x10");
            Give("Stone", 10, "Pedra x10");
            Give("Cement", 5, "Cimento x5");
            Give("Rope", 5, "Corda x5");
            Give("Canvas", 5, "Lona x5");
            Give("DuctTape", 5, "Fita x5");
            Give("Chlorine", 3, "Cloro x3");
            Give("RepairKit", 3, "Kit reparo x3");
            Give("Backpack", 1, "Mochila x1");
            Give("Vest", 1, "Colete x1");
            Give("Suppressor", 1, "Silenciador x1");
            Give("Tent", 1, "Tenda x1");
            Give("DirtyWater", 5, "Agua suja x5");
            Give("Map", 1, "Mapa x1");
            Give("Gps", 1, "GPS x1");
            Give("EmptyBottle", 5, "Garrafa vazia x5");
            Give("CarbonFiber", 5, "Fibra de carbono x5");
            Give("Alcohol", 5, "Alcool x5");
            Give("Battery", 3, "Bateria x3");
            Give("Matches", 5, "Fosforos x5");
            Give("Plastic", 5, "Plastico x5");
            Give("RawMeat", 5, "Carne crua x5");
            Give("CookedMeat", 5, "Carne cozida x5");
            Give("VehicleParts", 5, "Pecas de veiculo x5");
            Give("WeaponsParts", 5, "Pecas de arma x5");
            Give("Wood", 5, "Madeira x5");
            Give("Multivitamin", 3, "Multivitaminico x3");
            Give("IVStartKit", 2, "Kit de acesso venoso x2");
            Give("IVSalineBag", 2, "Bolsa de soro IV x2");
            Give("Rags", 5, "Trapos x5");
            Give("PlasticExplosive", 2, "Explosivo plastico x2");
            Give("RemoteDet", 2, "Detonador remoto x2");
            Give("PipeBomb", 1, "Bomba caseira x1");
            Give("Workbench", 1, "Bancada portatil x1");
            Give("Electronics", 5, "Eletronicos x5");
            Give("Parkmeter", 1, "Parquimetro x1");
            Give("Lockpick", 3, "Gazua x3");
            Give("JerryCan", 2, "Galao de gasolina x2");
        }

        private void Give(string id, int count, string label)
        {
            AddAction(_itemMenu, label, () => _debugManager.GiveItem(id, count));
        }

        private void BuildWorldMenu()
        {
            _worldMenu = NewSubmenu("Mundo", "Ruido, zona e status");
            _zoneItem = new NativeItem("Zona: ?");
            _zoneItem.Activated += (sender, e) => Safe(() => _debugManager.LogZone());
            MenuShell.ApplyTheme(_zoneItem, _theme);
            _worldMenu.Add(_zoneItem);

            AddAction(_worldMenu, "Noise burst", () => _debugManager.BurstNoise());
            AddAction(_worldMenu, "Zona atual (log)", () => _debugManager.LogZone());
            AddAction(_worldMenu, "Status (log)", () => _debugManager.LogStatus());
        }

        private void Safe(Action action)
        {
            try { action(); } catch (Exception ex) { Logger.Debug("Admin action failed: {0}", ex.Message); }
        }

        public void Close()
        {
            _suppressRestore = true;
            try
            {
                _shell.HideAll();
                HideAdminMenus();
            }
            finally { _suppressRestore = false; }
        }

        public void Tick()
        {
            if (!IsOpen)
            {
                try { _shell.HideAll(); } catch { }
                return;
            }
            try
            {
                RefreshDynamicLabels();
            }
            catch (Exception ex)
            {
                Logger.Debug("Admin menu tick failed: {0}", ex.Message);
            }
        }

        private void RefreshDynamicLabels()
        {
            try
            {
                var zombies = Resolve<Zombies.ZombieManager>();
                if (_zombieInfoItem != null)
                {
                    _zombieInfoItem.Title = zombies != null
                        ? AdminMenuLabels.ZombieLine(zombies.ZombieCount, zombies.TargetPopulation)
                        : "Zumbis: ?";
                }

                var events = Resolve<World.EventManager>();
                var statuses = events != null ? events.GetStatus() : null;
                for (int i = 0; i < EventOrder.Length; i++)
                {
                    if (_eventItems[i] == null) continue;
                    var type = EventOrder[i];
                    string title = AdminMenuLabels.EventLabel(type);
                    if (statuses != null)
                    {
                        foreach (var s in statuses)
                        {
                            if (s.Type == type) { title += AdminMenuLabels.EventSuffix(s); break; }
                        }
                    }
                    _eventItems[i].Title = title;
                }

                var survival = Resolve<Survival.SurvivalManager>();
                int level = 1;
                try
                {
                    var progression = Resolve<Progression.ProgressionManager>();
                    if (progression != null) level = progression.State.Level;
                }
                catch { }
                if (_playerInfoItem != null)
                {
                    var s = survival != null ? survival.Stats : null;
                    _playerInfoItem.Title = s != null
                        ? AdminMenuLabels.PlayerLine(s.Hunger, s.Thirst, s.Fatigue, level)
                        : "H:? T:? F:? Nv:?";
                }

                var zones = Resolve<Zones.ZoneManager>();
                if (_zoneItem != null)
                {
                    _zoneItem.Title = zones != null
                        ? AdminMenuLabels.ZoneLine(zones.CurrentZoneName, zones.CurrentThreat.ToString())
                        : "Zona: ?";
                }

                if (_debugItem != null && _debugItem.Checked != _debugManager.IsDebugEnabled)
                {
                    _debugItem.Checked = _debugManager.IsDebugEnabled;
                }
                if (_overlayItem != null && _overlayItem.Checked != _debugManager.OverlayVisible)
                {
                    _overlayItem.Checked = _debugManager.OverlayVisible;
                }
            }
            catch (Exception ex)
            {
                Logger.Debug("Admin menu refresh failed: {0}", ex.Message);
            }
        }

        private T Resolve<T>() where T : class
        {
            try { return _context.Services.Resolve<T>(); }
            catch { return null; }
        }

        public void Shutdown()
        {
            _shell.HideAll();
            HideAdminMenus();
        }

        private void HideAdminMenus()
        {
            try { if (_menu != null) _menu.Visible = false; } catch { }
            try { if (_zombieMenu != null) _zombieMenu.Visible = false; } catch { }
            try { if (_eventMenu != null) _eventMenu.Visible = false; } catch { }
            try { if (_playerMenu != null) _playerMenu.Visible = false; } catch { }
            try { if (_itemMenu != null) _itemMenu.Visible = false; } catch { }
            try { if (_worldMenu != null) _worldMenu.Visible = false; } catch { }
        }
    }
}
