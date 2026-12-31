using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Survival;
using Extinction.UI;
using Extinction.Vehicles;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;
using Font = GTA.UI.Font;

namespace Extinction.Shelter
{
    /// <summary>
    /// Interface do abrigo herdando o motor frontend compartilhado
    /// (FrontendHudBase / canvas virtual 1920x1080).
    ///
    /// Modos:
    ///  - Main: pagina inicial com 5 opcoes (Dormir, Bau, Bancada, Melhorar, Recolher).
    ///  - Chest: tela dividida MOCHILA/BAU (capacidade propria do abrigo).
    ///  - Workbench: grade de receitas de craft com detalhe.
    ///  - Upgrade: informacao de nivel e custo para melhorar.
    ///  - Pickup: confirmacao para desmontar o abrigo e devolver a Tenda.
    ///
    /// Cada modo tem sua propria UI; nao ha sobreposicao de elementos entre modos.
    /// </summary>
    public sealed class ShelterHud : FrontendHudBase, IGameSystem, IFrequencyTickable
    {
        private enum PanelMode
        {
            Main = 0,
            Chest = 1,
            Workbench = 2,
            Upgrade = 3,
            Pickup = 4
        }

        private enum Focus
        {
            Player = 0,
            Chest = 1
        }

        private enum QtyMode
        {
            None,
            Asking
        }

        private enum QtyButton
        {
            None,
            One,
            Minus,
            Plus,
            All,
            Confirm,
            Cancel
        }

        // Configuracao lida do ini.
        private int _gridCols = 5;
        private int _gridRows = 4;
        private int _pageSize => _gridCols * _gridRows; // 20 por default
        private float _slotWidth = 112f;
        private float _slotHeight = 124f;
        private float _slotGapX = 8f;
        private float _slotGapY = 10f;
        private float _slotStartY = 92f;
        private float _panelWidth = 610f;
        private float _panelGap = 20f;
        private float _dragThreshold = 8f;
        private int _doubleClickMs = 350;
        private int _overlayAlpha = 255;
        private float _storageRadius = 3.5f;

        private readonly ShelterManager _shelterManager;
        private SurvivalManager _survivalManager;
        private InventoryManager _inventoryManager;

        private bool _isOpen;
        private PanelMode _panelMode = PanelMode.Main;

        // Navegacao na pagina inicial (Main).
        private int _mainCursor; // 0..4 para as 5 opcoes

        // Navegacao na tela dividida (Chest).
        private Focus _focus = Focus.Player;
        private int _playerCursor;
        private int _chestCursor;
        private int _playerPage;
        private int _chestPage;
        private int _categoryFilter = -1; // -1 = Todos; aplica somente ao painel esquerdo

        // Ponteiro / drag-and-drop / duplo clique (somente Chest).
        private Pane _pressedPane = Pane.None;
        private int _pressedSlot = -1;
        private Pane _dragSourcePane = Pane.None;
        private int _dragSourceSlot = -1;
        private PointF _pointerDown;
        private bool _isDragging;
        private Pane _lastClickPane = Pane.None;
        private int _lastClickSlot = -1;
        private int _lastClickTime;

        // Input de quantidade ao transferir (somente Chest).
        private QtyMode _qtyMode = QtyMode.None;
        private string _qtyText = string.Empty;
        private int _qtyMax = 1;
        private string _qtyItemId;
        private bool _qtyFromChest; // true = baú -> jogador, false = jogador -> baú

        private string _message;
        private long _messageUntilMs;

        private readonly RectangleF[] _categoryRects = new RectangleF[6];
        private readonly RectangleF[] _mainCards = new RectangleF[5];

        public bool IsOpen => _isOpen;

        /// <summary>True quando o overlay de quantidade esta aguardando confirmacao.</summary>
        public bool IsQtyAsking => _qtyMode == QtyMode.Asking;

        public ShelterHud(GameContext context) : base(context)
        {
            _shelterManager = Context.Services.Resolve<ShelterManager>();
        }

        protected override InventoryManager InventoryManager()
        {
            try
            {
                if (_inventoryManager == null) _inventoryManager = Context.Services.Resolve<InventoryManager>();
                return _inventoryManager;
            }
            catch { return null; }
        }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public void Initialize()
        {
            var cfg = Context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);

            _gridCols = Math.Max(1, Math.Min(8, cfg.GetInt("ShelterHud", "GridCols", 5)));
            _gridRows = Math.Max(1, Math.Min(6, cfg.GetInt("ShelterHud", "GridRows", 4)));
            _slotWidth = (float)cfg.GetDouble("ShelterHud", "SlotWidth", 112.0);
            _slotHeight = (float)cfg.GetDouble("ShelterHud", "SlotHeight", 124.0);
            _slotGapX = (float)cfg.GetDouble("ShelterHud", "SlotGapX", 8.0);
            _slotGapY = (float)cfg.GetDouble("ShelterHud", "SlotGapY", 10.0);
            _slotStartY = (float)cfg.GetDouble("ShelterHud", "SlotStartY", 92.0);
            _panelWidth = (float)cfg.GetDouble("ShelterHud", "PanelWidth", 610.0);
            _panelGap = (float)cfg.GetDouble("ShelterHud", "PanelGap", 20.0);
            _dragThreshold = (float)cfg.GetDouble("ShelterHud", "DragThreshold", 8.0);
            _doubleClickMs = Math.Max(100, Math.Min(1000, cfg.GetInt("ShelterHud", "DoubleClickMs", 350)));
            _overlayAlpha = Math.Max(128, Math.Min(255, cfg.GetInt("ShelterHud", "OverlayAlpha", 255)));
            _storageRadius = (float)cfg.GetDouble("ShelterHud", "StorageRadius", 3.5);

            _frontendIcons.SetDirectory(ResolveItemsDir());
            Context.Logger.Info("Shelter HUD initialized (grid={0}x{1}, panel={2}).", _gridCols, _gridRows, _panelWidth);
        }

        public void Shutdown()
        {
            Close();
        }

        public void Open()
        {
            if (_shelterManager == null || !_shelterManager.HasShelter) return;
            CloseOtherMenus();
            _isOpen = true;
            _panelMode = PanelMode.Main;
            _mainCursor = 0;
            _focus = Focus.Player;
            _playerCursor = 0;
            _chestCursor = 0;
            _playerPage = 0;
            _chestPage = 0;
            _categoryFilter = -1;
            ResetPointer();
            ClearClickHistory();
            _qtyMode = QtyMode.None;
            _qtyText = string.Empty;
            _message = null;
            Core.GameAudio.Select(Context.Configuration);
        }

        public void OpenChest()
        {
            if (_shelterManager == null || !_shelterManager.HasShelter) return;
            CloseOtherMenus();
            _isOpen = true;
            _panelMode = PanelMode.Chest;
            _focus = Focus.Player;
            _playerCursor = 0;
            _chestCursor = 0;
            _playerPage = 0;
            _chestPage = 0;
            _categoryFilter = -1;
            ResetPointer();
            ClearClickHistory();
            _qtyMode = QtyMode.None;
            _qtyText = string.Empty;
            _message = null;
            Core.GameAudio.Select(Context.Configuration);
        }

        public void OpenWorkbench()
        {
            if (_shelterManager == null || !_shelterManager.HasShelter) return;
            CloseOtherMenus();
            _isOpen = true;
            _panelMode = PanelMode.Workbench;
            _mainCursor = 0;
            Core.GameAudio.Select(Context.Configuration);
        }

        public void Close()
        {
            _isOpen = false;
            _panelMode = PanelMode.Main;
            _qtyMode = QtyMode.None;
            _qtyText = string.Empty;
            _qtyItemId = null;
            ResetPointer();
            ClearClickHistory();
            _message = null;
            Core.GameAudio.Back(Context.Configuration);
        }

        private void CloseOtherMenus()
        {
            try { var m = Context.Services.Resolve<Loot.InventoryHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = Context.Services.Resolve<Survivors.TraderHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = Context.Services.Resolve<Debug.SystemMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = Context.Services.Resolve<Debug.DebugMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = Context.Services.Resolve<Loot.VehicleStorageHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
        }

        // ====================================================================
        // Navegacao por teclado (comum a todos os modos)
        // ====================================================================

        public void MoveCursor(int delta)
        {
            if (!_isOpen || _qtyMode != QtyMode.None) return;

            switch (_panelMode)
            {
                case PanelMode.Main:
                    _mainCursor = Math.Max(0, Math.Min(4, _mainCursor + delta * (_gridCols > 2 ? 1 : 0)));
                    // Grid 3 colunas: horizontal = +-1, vertical = +-3
                    if (delta != 0)
                    {
                        int row = _mainCursor / 3;
                        int col = _mainCursor % 3;
                        int newCol = col + Math.Sign(delta);
                        int newRow = row;
                        if (newCol < 0) { newCol = 2; newRow = Math.Max(0, row - 1); }
                        else if (newCol > 2) { newCol = 0; newRow = Math.Min(1, row + 1); }
                        _mainCursor = newRow * 3 + newCol;
                        if (_mainCursor > 4) _mainCursor = 4;
                    }
                    break;

                case PanelMode.Chest:
                    if (_focus == Focus.Player) MovePlayerCursor(delta);
                    else MoveChestCursor(delta);
                    break;

                case PanelMode.Workbench:
                    MoveWorkbenchCursor(delta);
                    break;
            }
        }

        public void ChangePage(int delta)
        {
            if (!_isOpen || _qtyMode != QtyMode.None) return;

            switch (_panelMode)
            {
                case PanelMode.Chest:
                    if (_focus == Focus.Player) ChangePlayerPage(delta);
                    else ChangeChestPage(delta);
                    break;
                case PanelMode.Workbench:
                    ChangeWorkbenchPage(delta);
                    break;
            }
        }

        private void MovePlayerCursor(int delta)
        {
            int total = PlayerTotal();
            if (total <= 0) return;
            int visible = Math.Min(_pageSize, total - _playerPage * _pageSize);
            int cursor = GridNav.MoveHorizontal(_playerCursor, delta, _gridCols, visible);
            _playerCursor = cursor;
        }

        private void MoveChestCursor(int delta)
        {
            int total = ChestTotal();
            if (total <= 0) return;
            int visible = Math.Min(_pageSize, total - _chestPage * _pageSize);
            int cursor = GridNav.MoveHorizontal(_chestCursor, delta, _gridCols, visible);
            _chestCursor = cursor;
        }

        private void MoveWorkbenchCursor(int delta)
        {
            var shelter = _shelterManager;
            if (shelter == null) return;
            int total = shelter.Recipes.Count;
            if (total <= 0) return;
            var wbView = new InventoryView { PageSize = _gridCols * 2 }; // 2 linhas
            // Reusamos cursor local nao persistido para navegacao simples
            int visible = Math.Min(wbView.PageSize, total);
            _mainCursor = Math.Max(0, Math.Min(total - 1, _mainCursor + delta * (_gridCols > 2 ? 1 : 0)));
            if (delta != 0)
            {
                int row = _mainCursor / _gridCols;
                int col = _mainCursor % _gridCols;
                int newCol = col + Math.Sign(delta);
                int newRow = row;
                if (newCol < 0) { newCol = _gridCols - 1; newRow = Math.Max(0, row - 1); }
                else if (newCol >= _gridCols) { newCol = 0; newRow = Math.Min((total - 1) / _gridCols, row + 1); }
                _mainCursor = newRow * _gridCols + newCol;
                if (_mainCursor >= total) _mainCursor = total - 1;
            }
        }

        private void ChangePlayerPage(int delta)
        {
            int total = PlayerTotal();
            if (total <= 0) return;
            int pages = (total + _pageSize - 1) / _pageSize;
            if (delta > 0) { if (_playerPage < pages - 1) _playerPage++; }
            else { if (_playerPage > 0) _playerPage--; }
            _playerCursor = Math.Min(_playerCursor, Math.Max(0, Math.Min(_pageSize - 1, total - _playerPage * _pageSize - 1)));
        }

        private void ChangeChestPage(int delta)
        {
            int total = ChestTotal();
            if (total <= 0) return;
            int pages = (total + _pageSize - 1) / _pageSize;
            if (delta > 0) { if (_chestPage < pages - 1) _chestPage++; }
            else { if (_chestPage > 0) _chestPage--; }
            _chestCursor = Math.Min(_chestCursor, Math.Max(0, Math.Min(_pageSize - 1, total - _chestPage * _pageSize - 1)));
        }

        private void ChangeWorkbenchPage(int delta)
        {
            var shelter = _shelterManager;
            if (shelter == null) return;
            int total = shelter.Recipes.Count;
            if (total <= 0) return;
            int pageSize = _gridCols * 2;
            int pages = (total + pageSize - 1) / pageSize;
            // Navegacao simples: _mainCursor e o indice absoluto da receita
            if (delta > 0)
            {
                if (_mainCursor + pageSize < total) _mainCursor += pageSize;
            }
            else
            {
                if (_mainCursor - pageSize >= 0) _mainCursor -= pageSize;
            }
        }

        // ====================================================================
        // Acoes (Enter / clique)
        // ====================================================================

        public void TrySelect()
        {
            if (!_isOpen) return;

            switch (_panelMode)
            {
                case PanelMode.Main:
                    SelectMainOption();
                    break;
                case PanelMode.Chest:
                    if (_qtyMode == QtyMode.Asking)
                    {
                        ConfirmQty();
                        return;
                    }
                    var pane = _focus == Focus.Player ? Pane.Player : Pane.Chest;
                    int cursor = _focus == Focus.Player ? _playerCursor : _chestCursor;
                    if (GetItemAt(pane, cursor, out _, out _))
                        BeginTransferFromPane(pane, cursor);
                    break;
                case PanelMode.Workbench:
                    CraftSelectedRecipe();
                    break;
                case PanelMode.Upgrade:
                    DoUpgrade();
                    break;
                case PanelMode.Pickup:
                    DoPickup();
                    break;
            }
        }

        private void SelectMainOption()
        {
            var shelter = _shelterManager;
            if (shelter == null) return;

            switch (_mainCursor)
            {
                case 0: // Dormir
                    shelter.Sleep();
                    Close();
                    break;
                case 1: // Bau
                    _panelMode = PanelMode.Chest;
                    _focus = Focus.Player;
                    _playerCursor = 0;
                    _chestCursor = 0;
                    _playerPage = 0;
                    _chestPage = 0;
                    _categoryFilter = -1;
                    ResetPointer();
                    ClearClickHistory();
                    Core.GameAudio.Select(Context.Configuration);
                    break;
                case 2: // Bancada
                    _panelMode = PanelMode.Workbench;
                    _mainCursor = 0;
                    Core.GameAudio.Select(Context.Configuration);
                    break;
                case 3: // Melhorar
                    _panelMode = PanelMode.Upgrade;
                    Core.GameAudio.Select(Context.Configuration);
                    break;
                case 4: // Recolher
                    _panelMode = PanelMode.Pickup;
                    Core.GameAudio.Select(Context.Configuration);
                    break;
            }
        }

        public void DoSleep()
        {
            if (!_isOpen) return;
            var shelter = _shelterManager;
            if (shelter == null || !shelter.HasShelter) return;
            shelter.Sleep();
            Close();
        }

        public void DoWorkbench()
        {
            if (!_isOpen) return;
            _panelMode = PanelMode.Workbench;
            _mainCursor = 0;
            Core.GameAudio.Select(Context.Configuration);
        }

        public void DoUpgrade()
        {
            if (!_isOpen) return;
            var shelter = _shelterManager;
            if (shelter == null || !shelter.HasShelter) return;
            if (shelter.Level >= shelter.MaxLevel)
            {
                Notify.Show("Abrigo ja esta no nivel maximo.");
                return;
            }
            shelter.Upgrade();
            Notify.Show($"Abrigo melhorado para nv. {shelter.Level}!");
            _panelMode = PanelMode.Main;
            Core.GameAudio.Select(Context.Configuration);
        }

        public void DoPickup()
        {
            if (!_isOpen) return;
            var shelter = _shelterManager;
            if (shelter == null || !shelter.HasShelter) return;
            if (shelter.PickupCurrentShelter()) Close();
        }

        private void CraftSelectedRecipe()
        {
            var shelter = _shelterManager;
            if (shelter == null) return;
            int total = shelter.Recipes.Count;
            if (_mainCursor < 0 || _mainCursor >= total) return;
            var recipe = shelter.Recipes[_mainCursor];
            shelter.Craft(recipe.Name);
            Core.GameAudio.Select(Context.Configuration);
        }

        // ====================================================================
        // Voltar para pagina inicial (Backspace dentro de um modo especifico)
        // ====================================================================

        public void ReturnToMain()
        {
            if (!_isOpen) return;
            _panelMode = PanelMode.Main;
            _mainCursor = 0;
            _qtyMode = QtyMode.None;
            _qtyText = string.Empty;
            _qtyItemId = null;
            ResetPointer();
            ClearClickHistory();
            _message = null;
            Core.GameAudio.Back(Context.Configuration);
        }

        // ====================================================================
        // Dados dos itens (somente Chest)
        // ====================================================================

        private List<KeyValuePair<string, int>> PlayerItems()
        {
            var inv = _survivalManager?.Inventory;
            if (inv == null) return new List<KeyValuePair<string, int>>();
            if (_categoryFilter < 0) return new List<KeyValuePair<string, int>>(inv.Counts);

            var manager = InventoryManager();
            var result = new List<KeyValuePair<string, int>>();
            foreach (var kv in inv.Counts)
                if (MatchesCategory(kv.Key, _categoryFilter, manager))
                    result.Add(kv);
            return result;
        }

        private int PlayerTotal() => PlayerItems().Count;

        private int ChestTotal()
        {
            if (_shelterManager == null) return 0;
            return _shelterManager.Storage.Count;
        }

        private bool GetItemAt(Pane pane, int slotIndex, out string itemId, out int count)
        {
            itemId = null;
            count = 0;
            if (slotIndex < 0 || slotIndex >= _pageSize) return false;

            int absolute = (pane == Pane.Player ? _playerPage : _chestPage) * _pageSize + slotIndex;

            if (pane == Pane.Player)
            {
                int i = 0;
                foreach (var kv in PlayerItems())
                {
                    if (i == absolute) { itemId = kv.Key; count = kv.Value; return true; }
                    i++;
                }
                return false;
            }

            if (_shelterManager == null) return false;
            int vi = 0;
            foreach (var kv in _shelterManager.Storage)
            {
                if (vi == absolute) { itemId = kv.Key; count = kv.Value; return true; }
                vi++;
            }
            return false;
        }

        private bool GetSelected(out string itemId, out int count, out bool isWeapon)
        {
            var pane = _focus == Focus.Player ? Pane.Player : Pane.Chest;
            int cursor = _focus == Focus.Player ? _playerCursor : _chestCursor;
            bool found = GetItemAt(pane, cursor, out itemId, out count);
            isWeapon = found && itemId != null && itemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase);
            return found;
        }

        // ====================================================================
        // Ponteiro / drag-and-drop / duplo clique (somente Chest)
        // ====================================================================

        private void ResetPointer()
        {
            _pressedPane = Pane.None;
            _pressedSlot = -1;
            _dragSourcePane = Pane.None;
            _dragSourceSlot = -1;
            _isDragging = false;
        }

        private void ClearClickHistory()
        {
            _lastClickPane = Pane.None;
            _lastClickSlot = -1;
            _lastClickTime = 0;
        }

        private void HandleFrontendPointer()
        {
            PointF cursor = FrontendCursor();
            bool justPressed = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)GTA.Control.CursorAccept);
            bool isPressed = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)GTA.Control.CursorAccept);
            bool justReleased = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_RELEASED, 0, (int)GTA.Control.CursorAccept);

            if (_qtyMode == QtyMode.Asking)
            {
                if (justPressed) HandleQtyButtonClick(GetQtyButtonAt(cursor));
                return;
            }

            if (justPressed)
            {
                ResetPointer();

                if (_panelMode == PanelMode.Main)
                {
                    if (HandleMainCardClick(cursor)) return;
                }
                else if (_panelMode == PanelMode.Chest)
                {
                    if (HandleCategoryClick(cursor)) return;
                    if (GetPaneSlotAt(cursor, out var pane, out int slot)
                        && GetItemAt(pane, slot, out _, out _))
                    {
                        _pressedPane = pane;
                        _pressedSlot = slot;
                        _pointerDown = cursor;
                    }
                }
                else if (_panelMode == PanelMode.Workbench)
                {
                    if (GetWorkbenchSlotAt(cursor, out int recipeIndex))
                    {
                        _mainCursor = startOfWorkbenchPage() + recipeIndex;
                        Core.GameAudio.Move(Context.Configuration);
                        return;
                    }
                }
            }

            if (isPressed && _pressedPane != Pane.None && !_isDragging && _panelMode == PanelMode.Chest)
            {
                float dx = cursor.X - _pointerDown.X;
                float dy = cursor.Y - _pointerDown.Y;
                if (dx * dx + dy * dy >= _dragThreshold * _dragThreshold)
                {
                    _isDragging = true;
                    _dragSourcePane = _pressedPane;
                    _dragSourceSlot = _pressedSlot;
                    ClearClickHistory();
                }
            }

            if (justReleased)
            {
                if (_isDragging && _panelMode == PanelMode.Chest)
                {
                    GetPaneSlotAt(cursor, out var targetPane, out _);
                    if (targetPane != Pane.None && targetPane != _dragSourcePane)
                        BeginTransferFromPane(_dragSourcePane, _dragSourceSlot);
                }
                else if (_pressedPane != Pane.None && _panelMode == PanelMode.Chest)
                {
                    GetPaneSlotAt(cursor, out var releasedPane, out int releasedSlot);
                    if (releasedPane == _pressedPane && releasedSlot == _pressedSlot)
                        HandleSlotClick(releasedPane, releasedSlot);
                }
                ResetPointer();
            }
        }

        private bool HandleMainCardClick(PointF cursor)
        {
            for (int i = 0; i < _mainCards.Length; i++)
            {
                if (!_mainCards[i].Contains(cursor)) continue;
                _mainCursor = i;
                SelectMainOption();
                return true;
            }
            return false;
        }

        private bool HandleSlotClick(Pane pane, int slot)
        {
            int now = Environment.TickCount;
            bool doubleClick = pane == _lastClickPane
                && slot == _lastClickSlot
                && unchecked(now - _lastClickTime) <= _doubleClickMs;

            if (doubleClick)
            {
                ClearClickHistory();
                BeginTransferFromPane(pane, slot);
                return true;
            }

            _lastClickPane = pane;
            _lastClickSlot = slot;
            _lastClickTime = now;
            SelectPaneSlot(pane, slot);
            return true;
        }

        private void SelectPaneSlot(Pane pane, int slot)
        {
            _focus = pane == Pane.Player ? Focus.Player : Focus.Chest;
            if (pane == Pane.Player) _playerCursor = slot;
            else _chestCursor = slot;
            Core.GameAudio.Move(Context.Configuration);
        }

        private void BeginTransferFromPane(Pane pane, int slot)
        {
            if (!_isOpen || _shelterManager == null) return;
            if (pane == Pane.Player) { _focus = Focus.Player; _playerCursor = slot; }
            else { _focus = Focus.Chest; _chestCursor = slot; }

            if (!GetSelected(out var itemId, out _, out var isWeapon)) return;

            // Armas sao instancias unicas: transfere direto, sem confirmacao de quantidade.
            if (isWeapon)
            {
                MoveOne();
                return;
            }

            int available;
            bool canMove;
            if (_focus == Focus.Chest)
            {
                // Baú -> jogador (retirada).
                var survival = _survivalManager;
                if (survival == null) return;
                int totalInChest = _shelterManager.Storage.TryGetValue(itemId, out var s) ? s : 0;
                int maxForPlayer = VehicleStoragePolicy.IsAmmoId(itemId)
                    ? SurvivalManager.MaxStoredWeaponAmmo
                    : survival.Inventory.MaxPerItem;
                int free = maxForPlayer - survival.Inventory.Get(itemId);
                available = Math.Min(totalInChest, free);
                canMove = available > 0;
                _qtyFromChest = true;
            }
            else
            {
                // Jogador -> baú (deposito).
                int have = _survivalManager?.Inventory.Get(itemId) ?? 0;
                if (have <= 0)
                {
                    ShowMessage("Voce nao possui esse item.");
                    Core.GameAudio.Error(Context.Configuration);
                    return;
                }
                int space = _shelterManager.StorageCapPerItem -
                    (_shelterManager.Storage.TryGetValue(itemId, out var stored) ? stored : 0);
                if (space <= 0)
                {
                    ShowMessage("Baú cheio para esse item!");
                    Core.GameAudio.Error(Context.Configuration);
                    return;
                }
                available = Math.Min(have, space);
                canMove = true;
                _qtyFromChest = false;
            }

            if (!canMove || available <= 0) return;

            _qtyMode = QtyMode.Asking;
            _qtyText = string.Empty;
            _qtyMax = available;
            _qtyItemId = itemId;
            ClearClickHistory();
            Core.GameAudio.Select(Context.Configuration);
        }

        /// <summary>Move 1 unidade direto (armas ou Shift+Enter).</summary>
        public void MoveOne()
        {
            if (!_isOpen || _shelterManager == null) return;
            if (!GetSelected(out var itemId, out _, out var isWeapon)) return;

            var survival = _survivalManager;
            if (survival == null) return;

            if (_focus == Focus.Chest)
            {
                // Baú -> jogador.
                if (isWeapon)
                {
                    if (_shelterManager.Withdraw(itemId, 1))
                        Core.GameAudio.Select(Context.Configuration);
                    else Core.GameAudio.Error(Context.Configuration);
                }
                else
                {
                    int maxForPlayer = VehicleStoragePolicy.IsAmmoId(itemId)
                        ? SurvivalManager.MaxStoredWeaponAmmo
                        : survival.Inventory.MaxPerItem;
                    int free = maxForPlayer - survival.Inventory.Get(itemId);
                    int take = Math.Min(1, free);
                    if (take <= 0) { ShowMessage("Mochila cheia!"); Core.GameAudio.Error(Context.Configuration); return; }
                    if (_shelterManager.Withdraw(itemId, take)) Core.GameAudio.Select(Context.Configuration);
                    else Core.GameAudio.Error(Context.Configuration);
                }
            }
            else
            {
                // Jogador -> baú.
                if (isWeapon)
                {
                    if (_shelterManager.Deposit(itemId, 1)) Core.GameAudio.Select(Context.Configuration);
                    else Core.GameAudio.Error(Context.Configuration);
                }
                else
                {
                    int space = _shelterManager.StorageCapPerItem -
                        (_shelterManager.Storage.TryGetValue(itemId, out var stored) ? stored : 0);
                    int store = Math.Min(1, space);
                    if (store <= 0) { ShowMessage("Baú cheio!"); Core.GameAudio.Error(Context.Configuration); return; }
                    if (_shelterManager.Deposit(itemId, store)) Core.GameAudio.Select(Context.Configuration);
                    else Core.GameAudio.Error(Context.Configuration);
                }
            }
        }

        public void ConfirmQty()
        {
            try
            {
                if (_qtyMode != QtyMode.Asking || string.IsNullOrEmpty(_qtyItemId)) return;
                if (_shelterManager == null) { _qtyMode = QtyMode.None; _qtyText = string.Empty; _qtyItemId = null; return; }

                int qty = _qtyText.Length > 0 && int.TryParse(_qtyText, out var parsed)
                    ? Math.Max(1, Math.Min(parsed, _qtyMax))
                    : 1;
                if (qty <= 0) return;

                var survival = _survivalManager;
                if (survival == null) return;

                if (_qtyFromChest)
                {
                    bool isWeapon = _qtyItemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase);
                    if (isWeapon)
                    {
                        if (_shelterManager.Withdraw(_qtyItemId, qty))
                            Core.GameAudio.Select(Context.Configuration);
                        else Core.GameAudio.Error(Context.Configuration);
                    }
                    else
                    {
                        int maxForPlayer = VehicleStoragePolicy.IsAmmoId(_qtyItemId)
                            ? SurvivalManager.MaxStoredWeaponAmmo
                            : survival.Inventory.MaxPerItem;
                        int free = maxForPlayer - survival.Inventory.Get(_qtyItemId);
                        int take = Math.Min(qty, free);
                        if (take <= 0) { ShowMessage("Mochila cheia!"); Core.GameAudio.Error(Context.Configuration); return; }
                        if (_shelterManager.Withdraw(_qtyItemId, take))
                            Core.GameAudio.Select(Context.Configuration);
                        else Core.GameAudio.Error(Context.Configuration);
                    }
                }
                else
                {
                    int owned = survival.Inventory.Get(_qtyItemId);
                    int store = Math.Min(qty, owned);
                    if (store <= 0)
                    {
                        ShowMessage("Voce nao possui esse item.");
                        return;
                    }
                    int space = _shelterManager.StorageCapPerItem -
                        (_shelterManager.Storage.TryGetValue(_qtyItemId, out var stored) ? stored : 0);
                    if (!(_shelterManager.Deposit(_qtyItemId, store)))
                    {
                        ShowMessage("Baú cheio!"); Core.GameAudio.Error(Context.Configuration); return;
                    }
                    Core.GameAudio.Select(Context.Configuration);
                }
            }
            finally
            {
                _qtyMode = QtyMode.None;
                _qtyText = string.Empty;
                _qtyItemId = null;
            }
        }

        public void CancelQty()
        {
            if (_qtyMode == QtyMode.None) return;
            _qtyMode = QtyMode.None;
            _qtyText = string.Empty;
            _qtyItemId = null;
            Core.GameAudio.Back(Context.Configuration);
        }

        public void HandleQtyKey(char c)
        {
            if (_qtyMode != QtyMode.Asking) return;
            if (c < '0' || c > '9') return;
            string candidate = _qtyText + c;
            if (candidate.Length > 7) return;
            if (!int.TryParse(candidate, out int parsed)) return;
            if (parsed > _qtyMax) parsed = _qtyMax;
            _qtyText = parsed.ToString();
            Core.GameAudio.Move(Context.Configuration);
        }

        public void HandleQtyBackspace()
        {
            if (_qtyMode != QtyMode.Asking) return;
            _qtyText = _qtyText.Length > 0 ? _qtyText.Substring(0, _qtyText.Length - 1) : string.Empty;
            Core.GameAudio.Move(Context.Configuration);
        }

        // ====================================================================
        // Botoes da confirmacao de quantidade (somente Chest)
        // ====================================================================

        private const float QtyPanelX = 300f;
        private const float QtyPanelY = 175f;
        private const float QtyPanelW = 640f;
        private const float QtyPanelH = 440f;

        private RectangleF QtyButtonRect(QtyButton button)
        {
            const float margin = 30f;
            const float btnH = 54f;
            const float gap = 12f;
            float row1Y = QtyPanelY + 230f;
            float row2Y = row1Y + btnH + gap;
            float usableW = QtyPanelW - margin * 2f;
            float quarter = (usableW - gap * 3f) / 4f;
            float half = (usableW - gap) / 2f;

            switch (button)
            {
                case QtyButton.One: return FrontendRect(QtyPanelX + margin, row1Y, quarter, btnH);
                case QtyButton.Minus: return FrontendRect(QtyPanelX + margin + (quarter + gap), row1Y, quarter, btnH);
                case QtyButton.Plus: return FrontendRect(QtyPanelX + margin + (quarter + gap) * 2f, row1Y, quarter, btnH);
                case QtyButton.All: return FrontendRect(QtyPanelX + margin + (quarter + gap) * 3f, row1Y, quarter, btnH);
                case QtyButton.Confirm: return FrontendRect(QtyPanelX + margin, row2Y, half, btnH);
                case QtyButton.Cancel: return FrontendRect(QtyPanelX + margin + half + gap, row2Y, half, btnH);
                default: return RectangleF.Empty;
            }
        }

        private QtyButton GetQtyButtonAt(PointF cursor)
        {
            var buttons = new[] { QtyButton.One, QtyButton.Minus, QtyButton.Plus, QtyButton.All, QtyButton.Confirm, QtyButton.Cancel };
            for (int i = 0; i < buttons.Length; i++)
                if (QtyButtonRect(buttons[i]).Contains(cursor)) return buttons[i];
            return QtyButton.None;
        }

        private void HandleQtyButtonClick(QtyButton button)
        {
            switch (button)
            {
                case QtyButton.One: SetQtyText(1); return;
                case QtyButton.Minus: SetQtyText(CurrentQty() - 1); return;
                case QtyButton.Plus: SetQtyText(CurrentQty() + 1); return;
                case QtyButton.All: SetQtyText(_qtyMax); return;
                case QtyButton.Confirm: ConfirmQty(); return;
                case QtyButton.Cancel: CancelQty(); return;
                default: return;
            }
        }

        private int CurrentQty()
        {
            return _qtyText.Length > 0 && int.TryParse(_qtyText, out var p)
                ? Math.Max(1, Math.Min(p, _qtyMax))
                : 1;
        }

        private void SetQtyText(int value)
        {
            _qtyText = Math.Max(1, Math.Min(value, _qtyMax)).ToString();
            Core.GameAudio.Move(Context.Configuration);
        }

        // ====================================================================
        // Layout dos slots (compartilhado entre desenho e hit-test do mouse)
        // ====================================================================

        private float PanelX(Pane pane)
        {
            float leftX = (FrontendWidth - _panelWidth * 2f - _panelGap) * 0.5f;
            return pane == Pane.Player ? leftX : leftX + _panelWidth + _panelGap;
        }

        private RectangleF SlotRect(Pane pane, int slotIndex)
        {
            float panelX = PanelX(pane);
            float startX = panelX + (_panelWidth - (_gridCols * _slotWidth + (_gridCols - 1) * _slotGapX)) * 0.5f;
            return FrontendRect(
                startX + (slotIndex % _gridCols) * (_slotWidth + _slotGapX),
                _slotStartY + (slotIndex / _gridCols) * (_slotHeight + _slotGapY),
                _slotWidth, _slotHeight);
        }

        private bool GetPaneSlotAt(PointF cursor, out Pane pane, out int slot)
        {
            pane = Pane.None;
            slot = -1;
            var panes = new[] { Pane.Player, Pane.Chest };
            for (int p = 0; p < panes.Length; p++)
            {
                for (int i = 0; i < _pageSize; i++)
                {
                    if (SlotRect(panes[p], i).Contains(cursor))
                    {
                        pane = panes[p];
                        slot = i;
                        return true;
                    }
                }
            }
            return false;
        }

        private int startOfWorkbenchPage()
        {
            var shelter = _shelterManager;
            if (shelter == null) return 0;
            int total = shelter.Recipes.Count;
            int pages = Math.Max(1, (total + _pageSize - 1) / _pageSize);
            int page = _mainCursor / _pageSize;
            if (page >= pages) page = pages - 1;
            if (page < 0) page = 0;
            return page * _pageSize;
        }

        private bool GetWorkbenchSlotAt(PointF cursor, out int recipeIndex)
        {
            recipeIndex = -1;
            var shelter = _shelterManager;
            if (shelter == null) return false;

            int total = shelter.Recipes.Count;
            int start = startOfWorkbenchPage();
            int visible = Math.Min(_pageSize, total - start);
            if (visible < 0) visible = 0;

            float s = _frontendScale;
            int workCols = 5;
            int workRows = 4;
            float workGap = 10f * s;
            float workAvailW = _panelWidth - 40f * s;
            float workAvailH = FrontendHeight - 160f * s;
            float workSlotW = MenuGeometry.FitSlot(workAvailW, workAvailH, workCols, workRows, workGap);
            float workSlotH = workSlotW;
            if (workSlotW <= 0f) workSlotW = 60f * s;
            if (workSlotH <= 0f) workSlotH = 60f * s;
            float startX = 20f + 20f * s; // leftX + 20f
            float startY = 140f * s;

            for (int i = 0; i < visible; i++)
            {
                int col = i % workCols;
                int row = i / workCols;
                float cx = startX + col * (workSlotW + workGap);
                float cy = startY + row * (workSlotH + workGap);
                var rect = FrontendRect(cx, cy, workSlotW, workSlotH);
                if (rect.Contains(cursor))
                {
                    recipeIndex = start + i;
                    return true;
                }
            }
            return false;
        }

        // ====================================================================
        // Tick / desenho
        // ====================================================================

        public void Tick()
        {
            if (!_isOpen) return;

            try
            {
                var shelter = _shelterManager;
                if (shelter == null || !shelter.HasShelter) { Close(); return; }

                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) { Close(); return; }

                if (shelter.IsPlacing) { Close(); return; }

                float dist = player.Position.DistanceTo(new Vector3(shelter.Position.X, shelter.Position.Y, shelter.Position.Z));
                if (dist > _storageRadius) { Close(); return; }

                _survivalManager = Context.Services.Resolve<SurvivalManager>();

                DisableControls();
                UpdateFrontendLayoutCore(Environment.TickCount);
                HandleFrontendPointer();
                DrawHud();
                Hud.CursorSprite = CursorSprite.Normal;
                Hud.ShowCursorThisFrame();
            }
            catch (Exception ex)
            {
                Context.Logger?.Error("ShelterHud.Tick falhou: {0}", ex.Message);
                Close();
            }
        }

        private static void DisableControls()
        {
            Game.DisableControlThisFrame(GTA.Control.Attack);
            Game.DisableControlThisFrame(GTA.Control.Attack2);
            Game.DisableControlThisFrame(GTA.Control.SelectWeapon);
            Game.DisableControlThisFrame(GTA.Control.Aim);
            Game.DisableControlThisFrame(GTA.Control.FrontendPause);
            Game.DisableControlThisFrame(GTA.Control.FrontendPauseAlternate);
            Game.DisableControlThisFrame(GTA.Control.LookLeftRight);
            Game.DisableControlThisFrame(GTA.Control.LookUpDown);
            Game.DisableControlThisFrame(GTA.Control.CursorX);
            Game.DisableControlThisFrame(GTA.Control.CursorY);
            Game.DisableControlThisFrame(GTA.Control.CursorAccept);
        }

        private void DrawHud()
        {
            try
            {
                if (_shelterManager == null) return;

                if (_qtyMode == QtyMode.Asking)
                {
                    DrawQtyOverlay();
                    return;
                }

                FrontendRectDraw(new RectangleF(0f, 0f, _frontendWidth, _frontendHeight), FrontBackdrop);

                switch (_panelMode)
                {
                    case PanelMode.Main:
                        DrawMainMenu();
                        break;
                    case PanelMode.Chest:
                        DrawChestSplit();
                        break;
                    case PanelMode.Workbench:
                        DrawWorkbench();
                        break;
                    case PanelMode.Upgrade:
                        DrawUpgrade();
                        break;
                    case PanelMode.Pickup:
                        DrawPickup();
                        break;
                }
            }
            catch (Exception ex)
            {
                Context.Logger?.Error("ShelterHud.DrawHud falhou: {0}", ex.Message);
            }
        }

        // ------------------------------------------------------------------
        // Modo Main: pagina inicial com 5 opcoes
        // ------------------------------------------------------------------

        private void DrawMainMenu()
        {
            var shelter = _shelterManager;
            float s = _frontendScale;

            // Painel central da pagina inicial.
            float panelW = 700f * s;
            float panelH = 520f * s;
            var panel = FrontendRect(
                (FrontendWidth - panelW) * 0.5f,
                (FrontendHeight - panelH) * 0.5f,
                panelW, panelH);
            FrontendRectDraw(panel, FrontInner);
            FrontendBorder(panel, FrontBorder, 1f);

            string title = shelter.IsAtOutpost
                ? $"POSTO AVANCADO #{shelter.ActiveOutpostNumber}"
                : $"ABRIGO nv.{shelter.Level}";
            FrontendText(title, panel.X + panel.Width / 2f, panel.Y + 24f * s,
                0.40f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Center);
            FrontendText($"Nivel {shelter.Level}/{shelter.MaxLevel}  ·  Baú {shelter.Storage.Count}/{(shelter.IsAtOutpost ? shelter.ActiveStorageMaxSlots : 1000)}",
                panel.X + panel.Width / 2f, panel.Y + 52f * s,
                0.22f, _theme.Muted, Font.ChaletLondon, Alignment.Center);

            // 5 cards em grade 3x2.
            float cardW = 200f * s;
            float cardH = 110f * s;
            float gap = 20f * s;
            float startX = panel.X + (panel.Width - (3 * cardW + 2 * gap)) * 0.5f;
            float startY = panel.Y + 100f * s;

            string[] labels = { "Dormir", "Bau", "Bancada", "Melhorar", "Recolher" };
            string[] icons = { "shelter_sleep.png", "shelter_chest.png", "workbench.png", "shelter_upgrade.png", "tent.png" };
            string[] hints = { "Cura total + salva o jogo", "Guarde e retire itens", "Fabrique receitas", "Melhore o abrigo", "Desmonte o abrigo" };
            bool[] enabled = { true, true, true, shelter.Level < shelter.MaxLevel, true };

            for (int i = 0; i < 5; i++)
            {
                int row = i / 3;
                int col = i % 3;
                float cx = startX + col * (cardW + gap);
                float cy = startY + row * (cardH + gap);
                var card = new RectangleF(cx, cy, cardW, cardH);
                _mainCards[i] = card;

                bool selected = _mainCursor == i;
                bool hovered = card.Contains(FrontendCursor());
                Color cardBg = selected ? FrontSelected : hovered ? FrontHover : FrontFilled;
                FrontendRectDraw(card, cardBg);
                FrontendBorder(card, selected ? FrontSelectedBorder : FrontBorder, selected ? 1.5f : 1f);

                // Icone.
                string iconFile = icons[i];
                string iconPath = System.IO.Path.Combine(ResolveItemsDir() ?? string.Empty, iconFile);
                if (System.IO.File.Exists(iconPath))
                {
                    float iconSize = 48f * s;
                    _frontendIcons.DrawScaled(iconFile,
                        (cx + (cardW - iconSize) * 0.5f) * FrontendToSpriteScale,
                        (cy + 14f * s) * FrontendToSpriteScale,
                        iconSize * FrontendToSpriteScale,
                        enabled[i] ? _theme.Text : Color.FromArgb(100, _theme.Text));
                }

                FrontendText(labels[i], cx + cardW / 2f, cy + 72f * s,
                    0.30f, enabled[i] ? _theme.Text : _theme.Muted, Font.ChaletComprimeCologne, Alignment.Center);
                FrontendText(hints[i], cx + cardW / 2f, cy + 96f * s,
                    0.17f, _theme.Muted, Font.ChaletLondon, Alignment.Center);
            }

            FrontendText("Setas navegam  ·  Enter seleciona  ·  Backspace/Esc fecha",
                panel.X + panel.Width / 2f, panel.Bottom - 30f * s,
                0.18f, _theme.Muted, Font.ChaletLondon, Alignment.Center);
        }

        // ------------------------------------------------------------------
        // Modo Chest: tela dividida (ja implementada anteriormente)
        // ------------------------------------------------------------------

        private void DrawChestSplit()
        {
            var shelter = _shelterManager;
            float leftX = PanelX(Pane.Player);
            float rightX = PanelX(Pane.Chest);

            FrontendPanel(leftX, 0f, _panelWidth, FrontendHeight);
            FrontendPanel(rightX, 0f, _panelWidth, FrontendHeight);

            // Titulos dos paineis.
            var survival = _survivalManager;
            FrontendText("MOCHILA", _frontendOriginX + (leftX + 20f) * _frontendScale,
                _frontendOriginY + 18f * _frontendScale, 0.39f, _focus == Focus.Player ? _theme.Text : _theme.Muted,
                Font.ChaletComprimeCologne, Alignment.Left);

            string chestLabel = shelter.IsAtOutpost
                ? $"BAU POSTO ({shelter.Storage.Count}/{shelter.ActiveStorageMaxSlots})"
                : $"BAU nv.{shelter.Level}";
            FrontendText(chestLabel, _frontendOriginX + (rightX + 20f) * _frontendScale,
                _frontendOriginY + 18f * _frontendScale, 0.39f, _focus == Focus.Chest ? _theme.Text : _theme.Muted,
                Font.ChaletComprimeCologne, Alignment.Left);

            int used = shelter.Storage.Count;
            int cap = shelter.IsAtOutpost ? shelter.ActiveStorageMaxSlots : 1000;
            FrontendText($"Slots: {used}/{cap}", _frontendOriginX + (rightX + _panelWidth - 20f) * _frontendScale,
                _frontendOriginY + 22f * _frontendScale, 0.25f, used >= cap ? FrontHealth : _theme.Muted,
                Font.ChaletLondon, Alignment.Right);

            // Filtros de categoria (aplicam somente ao painel esquerdo/mochila).
            DrawCategoryFilters(leftX);

            // Grades de slots.
            DrawPaneGrid(Pane.Player);
            DrawPaneGrid(Pane.Chest);

            string hint = "ARRASTE ou DUPLO CLIQUE para mover  ·  PgUp/PgDn paginam  ·  Backspace volta  ·  Esc fecha";
            FrontendText(hint, _frontendOriginX + 20f * _frontendScale,
                _frontendOriginY + 734f * _frontendScale, 0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Left);

            if (!string.IsNullOrEmpty(_message) && Environment.TickCount < _messageUntilMs)
            {
                FrontendText(_message, _frontendOriginX + FrontendWidth * 0.5f * _frontendScale,
                    _frontendOriginY + 762f * _frontendScale, 0.24f, FrontHealth, Font.ChaletComprimeCologne, Alignment.Center);
            }

            if (_isDragging && _qtyMode == QtyMode.None)
                DrawFrontendDragGhost(FrontendCursor());
        }

        // ------------------------------------------------------------------
        // Modo Workbench: grade de receitas (mesmo grid da mochila)
        // ------------------------------------------------------------------

        private void DrawWorkbench()
        {
            var shelter = _shelterManager;
            if (shelter == null) return;
            var survival = _survivalManager;
            float s = _frontendScale;

            // Painel esquerdo: grid de receitas (mesmo layout da mochila).
            float panelW = _panelWidth;
            float panelH = FrontendHeight;
            float leftX = 20f;
            FrontendPanel(leftX, 0f, panelW, panelH);

            int total = shelter.Recipes.Count;
            int pages = Math.Max(1, (total + _pageSize - 1) / _pageSize);
            int page = _mainCursor / _pageSize;
            if (page >= pages) page = pages - 1;
            if (page < 0) page = 0;
            int start = page * _pageSize;
            int visible = Math.Min(_pageSize, total - start);
            if (visible < 0) visible = 0;

            FrontendText("BANCADA", _frontendOriginX + (leftX + 20f) * s,
                _frontendOriginY + 18f * s, 0.39f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText($"Pagina {page + 1}/{pages}  ·  {total} receitas",
                _frontendOriginX + (leftX + panelW - 20f) * s,
                _frontendOriginY + 22f * s, 0.22f, _theme.Muted, Font.ChaletLondon, Alignment.Right);

            // Grid de slots 5x4 no painel esquerdo (mesmo estilo da mochila),
            // com tamanho calculado para nao extrapolar o painel esquerdo (610).
            int workCols = 5;
            int workRows = 4;
            float workGap = 10f * s;
            float workAvailW = panelW - 40f * s; // 20 de margem cada lado
            float workAvailH = FrontendHeight - 160f * s; // espaco acima/abaixo
            float workSlotW = MenuGeometry.FitSlot(workAvailW, workAvailH, workCols, workRows, workGap);
            float workSlotH = workSlotW; // slots quadrados
            if (workSlotW <= 0f) workSlotW = 60f * s;
            if (workSlotH <= 0f) workSlotH = 60f * s;
            float startX = leftX + 20f * s;
            float startY = 140f * s;

            PointF cursor = FrontendCursor();
            int recipeCursor = _mainCursor % _pageSize;

            for (int i = 0; i < visible; i++)
            {
                int col = i % workCols;
                int row = i / workCols;
                float cx = startX + col * (workSlotW + workGap);
                float cy = startY + row * (workSlotH + workGap);
                var slotRect = FrontendRect(cx, cy, workSlotW, workSlotH);

                int recipeIndex = start + i;
                if (recipeIndex >= total) break;
                var recipe = shelter.Recipes[recipeIndex];
                bool selected = i == recipeCursor;
                bool hovered = slotRect.Contains(cursor);
                bool canCraft = shelter.CanCraftWithDiscount(recipe);

                // Desenha o slot usando o mesmo estilo da mochila.
                DrawFrontendSlot(slotRect, recipe.Result, recipe.Count,
                    $"{recipeIndex + 1:00}", selected, hovered, false);

                // Status de craftabilidade no canto inferior direito do slot.
                string status = canCraft ? "OK" : "FALTA";
                FrontendText(status, slotRect.Right - 8f * s, slotRect.Bottom - 16f * s,
                    0.17f, canCraft ? FrontStamina : FrontHealth, Font.ChaletLondon, Alignment.Right);
            }

            // ------------------------------------------------------------------
            // Painel direito: detalhe da receita selecionada.
            // ------------------------------------------------------------------
            float rightX = leftX + panelW + _panelGap;
            float rightW = FrontendRightWidth;
            FrontendPanel(rightX, 0f, rightW, panelH);

            int selIndex = _mainCursor;
            if (selIndex >= 0 && selIndex < total)
            {
                var recipe = shelter.Recipes[selIndex];
                float x = rightX + 16f;
                float y = 18f;

                FrontendText(InventoryLabels.DisplayName(recipe.Result), _frontendOriginX + x * s,
                    _frontendOriginY + y * s, 0.34f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
                y += 40f * s;
                FrontendText($"Produz: {recipe.Result} x{recipe.Count}", _frontendOriginX + x * s,
                    _frontendOriginY + y * s, 0.22f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
                y += 30f * s;

                FrontendText("INGREDIENTES", _frontendOriginX + x * s, _frontendOriginY + y * s,
                    0.24f, _theme.Muted, Font.ChaletComprimeCologne, Alignment.Left);
                y += 24f * s;

                var counts = survival?.Inventory.Counts;
                var parts = CraftingPolicy.IngredientStatus(counts, recipe, shelter.CraftDiscountRate());
                bool canCraft = shelter.CanCraftWithDiscount(recipe);
                foreach (var p in parts)
                {
                    if (y > FrontendHeight - 60f * s) break;
                    var color = p.Ok ? _theme.Text : FrontHealth;
                    FrontendText($"{InventoryLabels.DisplayName(p.Id)}  {p.Have}/{p.Need}", _frontendOriginX + x * s,
                        _frontendOriginY + y * s, 0.22f, color, Font.ChaletLondon, Alignment.Left);
                    y += 24f * s;
                }

                y += 12f * s;
                FrontendRectDraw(new RectangleF(_frontendOriginX + x * s, _frontendOriginY + y * s,
                    (rightW - 32f) * s, 8f * s), Color.FromArgb(40, 255, 255, 255));
                float fillW = (rightW - 32f) * s * (canCraft ? 1f : 0f);
                FrontendRectDraw(new RectangleF(_frontendOriginX + x * s, _frontendOriginY + y * s,
                    fillW, 8f * s), canCraft ? FrontStamina : FrontHealth);
                y += 18f * s;
                FrontendText(canCraft ? "Pronta para fabricar (Enter)" : "Materiais insuficientes",
                    _frontendOriginX + x * s, _frontendOriginY + y * s,
                    0.20f, canCraft ? FrontStamina : FrontHealth, Font.ChaletLondon, Alignment.Left);
            }
            else
            {
                FrontendText("Nenhuma receita selecionada.", _frontendOriginX + (rightX + 16f) * s,
                    _frontendOriginY + 100f * s, 0.22f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            }

            FrontendText("Setas navegam  ·  Enter fabrica  ·  Backspace volta  ·  Esc fecha",
                _frontendOriginX + 20f * s, _frontendOriginY + 734f * s, 0.18f, _theme.Muted,
                Font.ChaletLondon, Alignment.Left);
        }

        // ------------------------------------------------------------------
        // Modo Upgrade: nivel e custo
        // ------------------------------------------------------------------

        private void DrawUpgrade()
        {
            var shelter = _shelterManager;
            if (shelter == null) return;
            float s = _frontendScale;

            float panelW = 560f * s;
            float panelH = 380f * s;
            var panel = FrontendRect(
                (FrontendWidth - panelW) * 0.5f,
                (FrontendHeight - panelH) * 0.5f,
                panelW, panelH);
            FrontendRectDraw(panel, FrontInner);
            FrontendBorder(panel, FrontBorder, 1f);

            FrontendText("MELHORAR ABRIGO", panel.X + panel.Width / 2f, panel.Y + 24f * s,
                0.40f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Center);
            FrontendText($"Nivel atual: {shelter.Level} / {shelter.MaxLevel}",
                panel.X + panel.Width / 2f, panel.Y + 60f * s,
                0.26f, _theme.Muted, Font.ChaletLondon, Alignment.Center);

            if (shelter.Level >= shelter.MaxLevel)
            {
                FrontendText("O abrigo ja esta no nivel maximo.", panel.X + panel.Width / 2f, panel.Y + 120f * s,
                    0.24f, FrontHealth, Font.ChaletLondon, Alignment.Center);
                FrontendText("Backspace volta  ·  Esc fecha",
                    panel.X + panel.Width / 2f, panel.Bottom - 30f * s,
                    0.18f, _theme.Muted, Font.ChaletLondon, Alignment.Center);
                return;
            }

            // Custo do proximo nivel.
            var costs = ShelterManager.UpgradeCost(shelter.Level + 1);
            float dy = panel.Y + 100f * s;
            foreach (var kv in costs)
            {
                int have = 0;
                if (_survivalManager != null)
                    _survivalManager.Inventory.Counts.TryGetValue(kv.Key, out have);
                bool ok = have >= kv.Value;
                FrontendText($"{InventoryLabels.DisplayName(kv.Key)} {have}/{kv.Value}",
                    panel.X + 30f * s, dy, 0.24f, ok ? _theme.Text : FrontHealth, Font.ChaletLondon, Alignment.Left);
                dy += 28f * s;
            }

            string unlockHint = Extinction.Shelter.ShelterOutpostPolicy.UpgradeUnlockMessage(shelter.Level + 1);
            if (!string.IsNullOrEmpty(unlockHint))
            {
                FrontendText(unlockHint, panel.X + panel.Width / 2f, dy + 10f * s,
                    0.18f, _theme.Accent, Font.ChaletLondon, Alignment.Center);
            }

            FrontendText("Enter melhora  ·  Backspace volta  ·  Esc fecha",
                panel.X + panel.Width / 2f, panel.Bottom - 30f * s,
                0.18f, _theme.Muted, Font.ChaletLondon, Alignment.Center);
        }

        // ------------------------------------------------------------------
        // Modo Pickup: confirmacao de desmontagem
        // ------------------------------------------------------------------

        private void DrawPickup()
        {
            var shelter = _shelterManager;
            float s = _frontendScale;

            float panelW = 560f * s;
            float panelH = 300f * s;
            var panel = FrontendRect(
                (FrontendWidth - panelW) * 0.5f,
                (FrontendHeight - panelH) * 0.5f,
                panelW, panelH);
            FrontendRectDraw(panel, FrontInner);
            FrontendBorder(panel, FrontBorder, 1f);

            FrontendText("RECOLHER ABRIGO", panel.X + panel.Width / 2f, panel.Y + 24f * s,
                0.40f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Center);
            FrontendText("Desmontar o abrigo e devolver a Tenda?",
                panel.X + panel.Width / 2f, panel.Y + 80f * s,
                0.26f, _theme.Muted, Font.ChaletLondon, Alignment.Center);
            FrontendText("Itens guardados no baú serão perdidos.",
                panel.X + panel.Width / 2f, panel.Y + 110f * s,
                0.20f, FrontHealth, Font.ChaletLondon, Alignment.Center);

            FrontendText("Enter confirma  ·  Backspace volta  ·  Esc fecha",
                panel.X + panel.Width / 2f, panel.Bottom - 30f * s,
                0.18f, _theme.Muted, Font.ChaletLondon, Alignment.Center);
        }

        // ------------------------------------------------------------------
        // Comuns (filtros, grades, overlay qty, etc.)
        // ------------------------------------------------------------------

        private void DrawCategoryFilters(float panelX)
        {
            const float margin = 16f;
            const float catH = 30f;
            const float gap = 4f;
            float[] widths = { 74f, 116f, 70f, 76f, 108f, 94f };
            float cx = panelX + margin;
            PointF cursor = FrontendCursor();

            for (int i = 0; i < _categoryRects.Length; i++)
            {
                var rect = FrontendRect(cx, 52f, widths[i], catH);
                _categoryRects[i] = rect;
                bool active = _categoryFilter == i - 1;
                bool hovered = rect.Contains(cursor);
                FrontendRectDraw(rect, active ? FrontSelected : hovered ? FrontHover : FrontInner);
                FrontendBorder(rect, FrontBorder, 1f);
                FrontendText(FrontendCategoryNames[i], rect.X + rect.Width / 2f,
                    rect.Y + 5f * _frontendScale, 0.20f, active ? _theme.Text : _theme.Muted,
                    Font.ChaletLondon, Alignment.Center);
                cx += widths[i] + gap;
            }
        }

        private bool HandleCategoryClick(PointF cursor)
        {
            for (int i = 0; i < _categoryRects.Length; i++)
            {
                if (!_categoryRects[i].Contains(cursor)) continue;
                _categoryFilter = i - 1;
                _playerPage = 0;
                _playerCursor = 0;
                ClearClickHistory();
                Core.GameAudio.Move(Context.Configuration);
                return true;
            }
            return false;
        }

        private void DrawPaneGrid(Pane pane)
        {
            bool active = (pane == Pane.Player && _focus == Focus.Player)
                       || (pane == Pane.Chest && _focus == Focus.Chest);
            int total = pane == Pane.Player ? PlayerTotal() : ChestTotal();
            int page = pane == Pane.Player ? _playerPage : _chestPage;
            int cursor = pane == Pane.Player ? _playerCursor : _chestCursor;
            int pages = total <= 0 ? 1 : (total + _pageSize - 1) / _pageSize;
            if (page >= pages) page = pages - 1;
            if (page < 0) page = 0;
            if (total > 0)
            {
                int visible = Math.Min(_pageSize, total - page * _pageSize);
                if (cursor >= visible) cursor = visible - 1;
                if (cursor < 0) cursor = 0;
            }
            else cursor = 0;
            if (pane == Pane.Player) { _playerPage = page; _playerCursor = cursor; }
            else { _chestPage = page; _chestCursor = cursor; }

            PointF cursorPos = FrontendCursor();
            int start = page * _pageSize;

            for (int slot = 0; slot < _pageSize; slot++)
            {
                int itemIndex = start + slot;
                GetItemAt(pane, slot, out string itemId, out int count);

                var rect = SlotRect(pane, slot);
                bool selected = active && itemIndex < total && slot == cursor;
                bool hovered = rect.Contains(cursorPos);
                DrawFrontendSlot(rect, itemId, count, $"{itemIndex + 1:00}", selected, hovered, false);
            }

            FrontendText($"PAGINA {page + 1}/{pages}",
                _frontendOriginX + (PanelX(pane) + 20f) * _frontendScale,
                _frontendOriginY + 700f * _frontendScale,
                0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
        }

        private void DrawFrontendDragGhost(PointF cursor)
        {
            if (!GetItemAt(_dragSourcePane, _dragSourceSlot, out var itemId, out int count)) return;
            string itemName = $"{InventoryLabels.DisplayName(itemId)} ×{count}";
            const float width = 190f;
            const float height = 42f;
            float x = cursor.X + 14f;
            float y = cursor.Y + 14f;
            if (x + width * _frontendScale > _frontendWidth) x = cursor.X - (width + 14f) * _frontendScale;
            if (y + height * _frontendScale > _frontendHeight) y = cursor.Y - (height + 14f) * _frontendScale;
            var rect = new RectangleF(x, y, width * _frontendScale, height * _frontendScale);
            FrontendRectDraw(rect, FrontInner);
            FrontendBorder(rect, FrontSelectedBorder, 1.5f);
            FrontendText(InventoryLabels.Short(itemName, 26), rect.X + 12f * _frontendScale, rect.Y + 10f * _frontendScale,
                0.25f, _theme.Text, Font.ChaletLondon, Alignment.Left);
        }

        private void DrawQtyOverlay()
        {
            FrontendRectDraw(new RectangleF(0f, 0f, _frontendWidth, _frontendHeight), Color.FromArgb(_overlayAlpha, 6, 7, 9));

            var panel = FrontendRect(QtyPanelX, QtyPanelY, QtyPanelW, QtyPanelH);
            FrontendRectDraw(panel, Color.FromArgb(255, 18, 20, 24));
            FrontendBorder(panel, FrontSelectedBorder, 1.5f);

            FrontendText("QUANTIDADE A MOVER", _frontendOriginX + (QtyPanelX + 30f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + 20f) * _frontendScale, 0.42f, _theme.Text,
                Font.ChaletComprimeCologne, Alignment.Left);

            string itemLabel = InventoryLabels.DisplayName(_qtyItemId ?? "?");
            FrontendText(itemLabel, _frontendOriginX + (QtyPanelX + 30f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + 68f) * _frontendScale, 0.28f, _theme.Muted,
                Font.ChaletLondon, Alignment.Left);

            var valueBox = FrontendRect(QtyPanelX + 30f, QtyPanelY + 112f, QtyPanelW - 60f, 78f);
            FrontendRectDraw(valueBox, Color.FromArgb(255, 235, 238, 242));
            FrontendBorder(valueBox, FrontSelectedBorder, 1.5f);
            FrontendText(CurrentQty().ToString(), _frontendOriginX + (QtyPanelX + QtyPanelW * 0.5f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + 126f) * _frontendScale, 0.62f, Color.FromArgb(255, 12, 14, 18),
                Font.ChaletComprimeCologne, Alignment.Center);

            FrontendText($"Maximo disponivel: {_qtyMax}", _frontendOriginX + (QtyPanelX + 30f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + 200f) * _frontendScale, 0.24f, _theme.Muted,
                Font.ChaletLondon, Alignment.Left);

            DrawQtyButton(QtyButton.One, "1", false);
            DrawQtyButton(QtyButton.Minus, "-1", false);
            DrawQtyButton(QtyButton.Plus, "+1", false);
            DrawQtyButton(QtyButton.All, "TODOS", false);
            DrawQtyButton(QtyButton.Confirm, "CONFIRMAR", true);
            DrawQtyButton(QtyButton.Cancel, "CANCELAR", false);

            FrontendText("Digite os numeros ou clique nos botoes  ·  ENTER confirma  ·  ESC cancela",
                _frontendOriginX + (QtyPanelX + 30f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + QtyPanelH - 36f) * _frontendScale, 0.20f,
                Color.FromArgb(255, 160, 166, 178), Font.ChaletLondon, Alignment.Left);
        }

        private void DrawQtyButton(QtyButton button, string label, bool primary)
        {
            var rect = QtyButtonRect(button);
            bool hovered = rect.Contains(FrontendCursor());
            Color fill = primary
                ? FrontActionBgEnabled
                : hovered ? Color.FromArgb(255, 62, 68, 78) : Color.FromArgb(255, 40, 44, 52);
            Color border = hovered ? _theme.Text : Color.FromArgb(255, 120, 128, 140);
            Color text = primary ? FrontActionTextEnabled : _theme.Text;

            FrontendRectDraw(rect, fill);
            FrontendBorder(rect, border, 1f);
            FrontendText(label, rect.X + rect.Width / 2f, rect.Y + 14f * _frontendScale,
                0.26f, text, Font.ChaletComprimeCologne, Alignment.Center);
        }

        private void ShowMessage(string message)
        {
            _message = message;
            _messageUntilMs = Environment.TickCount + 3000;
        }

        private enum Pane
        {
            None = -1,
            Player = 0,
            Chest = 1
        }
    }
}
