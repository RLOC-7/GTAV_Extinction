using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
using Extinction.Vehicles;
using GTA;
using GTA.Native;
using GTA.UI;
using LemonUI.Elements;
using Font = GTA.UI.Font;

namespace Extinction.Loot
{
    /// <summary>
    /// Interface do inventario de veiculo (porta-malas), no mesmo motor visual
    /// e de interacao da mochila (FrontendHudBase / DrawFrontendSlot / drag-and-drop).
    ///
    /// Tela dividida:
    ///  - Esquerda: mochila do jogador (itens).
    ///  - Direita:  porta-malas do veiculo (itens + armas, 1000 slots, sem peso).
    ///
    /// Interacao (igual a mochila):
    ///  - Arrastar item de um painel para o outro: abre confirmacao de quantidade.
    ///  - Duplo clique esquerdo em um item: abre confirmacao de quantidade.
    ///  - Clique simples seleciona o item no painel.
    ///  - Confirmacao com overlay opaco, botoes clicaveis e digitacao numerica.
    ///  - PgUp/PgDn paginam; B / Backspace / Esc fecha.
    /// </summary>
    public sealed class VehicleStorageHud : FrontendHudBase, IGameSystem, IFrequencyTickable
    {
        private const int GridCols = 5;
        private const int GridRows = 4;
        private const int PageSize = GridCols * GridRows; // 20
        private const float DragThreshold = 8f;
        private const int DoubleClickMs = 350;

        private enum Focus
        {
            Player = 0,
            Vehicle = 1
        }

        private enum Pane
        {
            None = -1,
            Player = 0,
            Vehicle = 1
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

        private Vehicle _targetVehicle;
        private VehicleStorage _storage;

        private bool _isOpen;
        private Focus _focus = Focus.Vehicle;
        private int _playerCursor;
        private int _vehicleCursor;
        private int _playerPage;
        private int _vehiclePage;
        private int _categoryFilter = -1; // -1 = Todos; herdado da mochila
        private readonly RectangleF[] _categoryRects = new RectangleF[6];

        // Ponteiro / drag-and-drop / duplo clique.
        private Pane _pressedPane = Pane.None;
        private int _pressedSlot = -1;
        private Pane _dragSourcePane = Pane.None;
        private int _dragSourceSlot = -1;
        private PointF _pointerDown;
        private bool _isDragging;
        private Pane _lastClickPane = Pane.None;
        private int _lastClickSlot = -1;
        private int _lastClickTime;

        // Input de quantidade ao transferir.
        private QtyMode _qtyMode = QtyMode.None;
        private string _qtyText = string.Empty;
        private int _qtyMax = 1;
        private string _qtyItemId;
        private bool _qtyFromVehicle; // true = veiculo -> jogador, false = jogador -> veiculo

        private string _message;
        private long _messageUntilMs;

        private InventoryManager _inventoryManager;

        public bool IsOpen => _isOpen;

        /// <summary>True quando o overlay de quantidade esta aguardando confirmacao.</summary>
        public bool IsQtyAsking => _qtyMode == QtyMode.Asking;

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public VehicleStorageHud(GameContext context) : base(context) { }

        protected override InventoryManager InventoryManager()
        {
            try
            {
                if (_inventoryManager == null) _inventoryManager = Context.Services.Resolve<InventoryManager>();
                return _inventoryManager;
            }
            catch { return null; }
        }

        private SurvivalManager Survival()
        {
            return Context.Services.Resolve<SurvivalManager>();
        }
        private Vehicles.VehicleStorageManager StorageManager()
        {
            return Context.Services.Resolve<Vehicles.VehicleStorageManager>();
        }

        public void Initialize()
        {
            _theme = MenuTheme.FromConfig(Context.Configuration);
            _frontendIcons.SetDirectory(ResolveItemsDir());
            Context.Logger.Info("Vehicle storage HUD initialized.");
        }

        public void Shutdown()
        {
            Close();
        }

        public void OpenForVehicle(Vehicle veh)
        {
            try
            {
                if (veh == null || !veh.Exists()) return;
                if (Vehicles.VehicleStorageManager.IsVehicleDestroyed(veh))
                {
                    UI.Notify.Show("Veiculo destruido! Nao e possivel acessar o inventario.");
                    Core.GameAudio.Error(Context.Configuration);
                    return;
                }
                var storageManager = StorageManager();
                if (storageManager == null) return;

                _targetVehicle = veh;
                _storage = storageManager.GetOrCreateForVehicle(veh);
                if (_storage == null) return;

                // Move a munição de armas NÃO equipadas do ped para a mochila e
                // grava imediatamente, garantindo que o arquivo de save exista.
                try { Survival()?.SyncPedAmmoToInventory(); } catch { }
                try { storageManager.SaveAll(); } catch { }

                CloseOtherMenus();
                _isOpen = true;
                _focus = Focus.Vehicle;
                _playerCursor = 0;
                _vehicleCursor = 0;
                _playerPage = 0;
                _vehiclePage = 0;
                _categoryFilter = -1;
                ResetPointer();
                ClearClickHistory();
                _qtyMode = QtyMode.None;
                _qtyText = string.Empty;
                _message = null;
                Core.GameAudio.Select(Context.Configuration);
            }
            catch (Exception ex)
            {
                Context.Logger?.Error("VehicleStorageHud.OpenForVehicle falhou: {0}", ex.Message);
                Close();
            }
        }

        public void Close()
        {
            _isOpen = false;
            _qtyMode = QtyMode.None;
            _qtyText = string.Empty;
            ResetPointer();
            ClearClickHistory();
            _targetVehicle = null;
            _storage = null;
            _message = null;
            Core.GameAudio.Back(Context.Configuration);
        }

        public void ToggleForVehicle(Vehicle veh)
        {
            if (_isOpen && _targetVehicle == veh) { Close(); return; }
            OpenForVehicle(veh);
        }

        private void CloseOtherMenus()
        {
            try { var m = Context.Services.Resolve<Survivors.TraderHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = Context.Services.Resolve<Shelter.ShelterHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = Context.Services.Resolve<Debug.SystemMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = Context.Services.Resolve<Debug.DebugMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = Context.Services.Resolve<InventoryHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
        }

        // ====================================================================
        // Navegacao (somente paginacao por teclado; selecao e transferencia por mouse)
        // ====================================================================

        public void ChangePage(int delta)
        {
            if (!_isOpen || _qtyMode != QtyMode.None) return;
            if (_focus == Focus.Player)
                ChangePlayerPage(delta);
            else
                ChangeVehiclePage(delta);
            Core.GameAudio.Move(Context.Configuration);
        }

        /// <summary>Itens da mochila aplicando o mesmo filtro de categorias da mochila.</summary>
        private List<KeyValuePair<string, int>> PlayerItems()
        {
            var inv = Survival()?.Inventory;
            if (inv == null) return new List<KeyValuePair<string, int>>();
            if (_categoryFilter < 0)
                return new List<KeyValuePair<string, int>>(inv.Counts);

            var manager = InventoryManager();
            var result = new List<KeyValuePair<string, int>>();
            foreach (var kv in inv.Counts)
                if (MatchesCategory(kv.Key, _categoryFilter, manager))
                    result.Add(kv);
            return result;
        }

        private int PlayerTotal()
        {
            return PlayerItems().Count;
        }

        private int VehicleTotal()
        {
            if (_storage == null) return 0;
            return _storage.Items.Count + _storage.Weapons.Count;
        }

        private void ChangePlayerPage(int delta)
        {
            int total = PlayerTotal();
            if (total <= 0) return;
            int pages = (total + PageSize - 1) / PageSize;
            if (delta > 0) { if (_playerPage < pages - 1) _playerPage++; }
            else { if (_playerPage > 0) _playerPage--; }
            _playerCursor = 0;
        }

        private void ChangeVehiclePage(int delta)
        {
            int total = VehicleTotal();
            if (total <= 0) return;
            int pages = (total + PageSize - 1) / PageSize;
            if (delta > 0) { if (_vehiclePage < pages - 1) _vehiclePage++; }
            else { if (_vehiclePage > 0) _vehiclePage--; }
            _vehicleCursor = 0;
        }

        // ====================================================================
        // Layout dos slots (compartilhado entre desenho e hit-test do mouse)
        // ====================================================================

        private const float PanelWidth = 610f;
        private const float PanelGap = 20f;
        private const float SlotWidth = 112f;
        private const float SlotHeight = 124f;
        private const float SlotGapX = 8f;
        private const float SlotGapY = 10f;
        private const float SlotStartY = 92f;

        private float PanelX(Pane pane)
        {
            float leftX = (FrontendWidth - PanelWidth * 2f - PanelGap) * 0.5f;
            return pane == Pane.Player ? leftX : leftX + PanelWidth + PanelGap;
        }

        private RectangleF SlotRect(Pane pane, int slotIndex)
        {
            float panelX = PanelX(pane);
            float startX = panelX + (PanelWidth - (GridCols * SlotWidth + (GridCols - 1) * SlotGapX)) * 0.5f;
            return FrontendRect(
                startX + (slotIndex % GridCols) * (SlotWidth + SlotGapX),
                SlotStartY + (slotIndex / GridCols) * (SlotHeight + SlotGapY),
                SlotWidth, SlotHeight);
        }

        private bool GetPaneSlotAt(PointF cursor, out Pane pane, out int slot)
        {
            pane = Pane.None;
            slot = -1;
            var panes = new[] { Pane.Player, Pane.Vehicle };
            for (int p = 0; p < panes.Length; p++)
            {
                for (int i = 0; i < PageSize; i++)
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

        // ====================================================================
        // Dados dos itens
        // ====================================================================

        private bool GetItemAt(Pane pane, int slot, out string itemId, out int count)
        {
            itemId = null;
            count = 0;
            if (pane == Pane.None || slot < 0 || slot >= PageSize) return false;

            int absolute = (pane == Pane.Player ? _playerPage : _vehiclePage) * PageSize + slot;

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

            if (_storage == null) return false;
            int vi = 0;
            try
            {
                foreach (var wp in _storage.Weapons)
                {
                    if (vi == absolute) { itemId = wp.WeaponId; count = 1; return true; }
                    vi++;
                }
                foreach (var stack in _storage.Items)
                {
                    if (vi == absolute) { itemId = stack.ItemId; count = stack.Count; return true; }
                    vi++;
                }
            }
            catch
            {
                return false;
            }
            return false;
        }

        private bool GetSelected(out string itemId, out int count, out bool isWeapon)
        {
            var pane = _focus == Focus.Player ? Pane.Player : Pane.Vehicle;
            int cursor = _focus == Focus.Player ? _playerCursor : _vehicleCursor;
            bool found = GetItemAt(pane, cursor, out itemId, out count);
            isWeapon = found && VehicleStoragePolicy.IsWeaponId(itemId);
            return found;
        }

        // ====================================================================
        // Ponteiro / drag-and-drop / duplo clique / botoes da confirmacao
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
                if (justPressed)
                    HandleQtyButtonClick(GetQtyButtonAt(cursor));
                return;
            }

            if (justPressed)
            {
                ResetPointer();
                if (HandleCategoryClick(cursor)) return;
                if (GetPaneSlotAt(cursor, out var pane, out int slot)
                    && GetItemAt(pane, slot, out _, out _))
                {
                    _pressedPane = pane;
                    _pressedSlot = slot;
                    _pointerDown = cursor;
                }
            }

            if (isPressed && _pressedPane != Pane.None && !_isDragging)
            {
                float dx = cursor.X - _pointerDown.X;
                float dy = cursor.Y - _pointerDown.Y;
                if (dx * dx + dy * dy >= DragThreshold * DragThreshold)
                {
                    _isDragging = true;
                    _dragSourcePane = _pressedPane;
                    _dragSourceSlot = _pressedSlot;
                    ClearClickHistory();
                }
            }

            if (justReleased)
            {
                if (_isDragging)
                {
                    GetPaneSlotAt(cursor, out var targetPane, out _);
                    if (targetPane != Pane.None && targetPane != _dragSourcePane)
                        BeginTransferFromPane(_dragSourcePane, _dragSourceSlot);
                }
                else if (_pressedPane != Pane.None)
                {
                    GetPaneSlotAt(cursor, out var releasedPane, out int releasedSlot);
                    if (releasedPane == _pressedPane && releasedSlot == _pressedSlot)
                        HandleSlotClick(releasedPane, releasedSlot);
                }
                ResetPointer();
            }
        }

        private void HandleSlotClick(Pane pane, int slot)
        {
            int now = Environment.TickCount;
            bool doubleClick = pane == _lastClickPane
                && slot == _lastClickSlot
                && unchecked(now - _lastClickTime) <= DoubleClickMs;

            if (doubleClick)
            {
                ClearClickHistory();
                BeginTransferFromPane(pane, slot);
                return;
            }

            _lastClickPane = pane;
            _lastClickSlot = slot;
            _lastClickTime = now;
            SelectPaneSlot(pane, slot);
        }

        private void SelectPaneSlot(Pane pane, int slot)
        {
            _focus = pane == Pane.Player ? Focus.Player : Focus.Vehicle;
            if (pane == Pane.Player) _playerCursor = slot;
            else _vehicleCursor = slot;
            Core.GameAudio.Move(Context.Configuration);
        }

        /// <summary>
        /// Inicia transferencia a partir do slot clicado/arrastado.
        /// "slot" e o indice DENTRO da pagina atual (0..19), entao a pagina
        /// atual do painel e preservada (nao volta para a pagina 1).
        /// </summary>
        private void BeginTransferFromPane(Pane pane, int slot)
        {
            if (pane == Pane.Player)
            {
                _focus = Focus.Player;
                _playerCursor = slot;
            }
            else
            {
                _focus = Focus.Vehicle;
                _vehicleCursor = slot;
            }
            RequestQty();
        }

        // ====================================================================
        // Botoes da confirmacao de quantidade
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

        private int CurrentQty()
        {
            return VehicleStoragePolicy.ResolveTransferQuantity(_qtyText, _qtyMax);
        }

        private void SetQtyText(int value)
        {
            _qtyText = Math.Max(1, Math.Min(value, _qtyMax)).ToString();
            Core.GameAudio.Move(Context.Configuration);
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

        // ====================================================================
        // Transferencia
        // ====================================================================

        /// <summary>Inicia pedido de quantidade (arrastar ou duplo clique).</summary>
        public void RequestQty()
        {
            if (!_isOpen || _storage == null) return;
            if (_targetVehicle == null || !_targetVehicle.Exists() || Vehicles.VehicleStorageManager.IsVehicleDestroyed(_targetVehicle)) return;
            if (!GetSelected(out var itemId, out _, out var isWeapon)) return;

            // Armas são instâncias únicas: transfere direto, sem confirmação de quantidade.
            if (isWeapon)
            {
                MoveOne();
                return;
            }

            int available;
            bool canMove;
            if (_focus == Focus.Vehicle)
            {
                // Veiculo -> jogador.
                if (isWeapon)
                {
                    var survival = Survival();
                    if (survival == null) return;
                    var equippedIds = new List<string>();
                    for (int s = 0; s < survival.EquipmentSlotsInstance.Count; s++)
                    {
                        var id = survival.EquipmentSlotsInstance.GetEquipped(s);
                        if (!string.IsNullOrEmpty(id)) equippedIds.Add(id);
                    }
                    if (VehicleStoragePolicy.PlayerHasWeapon(itemId, survival.Inventory.Counts, equippedIds))
                    {
                        ShowMessage("Voce ja carrega esta arma!");
                        Core.GameAudio.Error(Context.Configuration);
                        return;
                    }
                    available = 1;
                    canMove = true;
                }
                else
                {
                    // Retirada considera o TOTAL de todas as pilhas do item no veiculo,
                    // limitado ao espaco livre na mochila para este item.
                    int totalInVehicle = _storage.GetItemCount(itemId);
                    int maxForPlayer = VehicleStoragePolicy.IsAmmoId(itemId)
                        ? SurvivalManager.MaxStoredWeaponAmmo
                        : Survival().Inventory.MaxPerItem;
                    int free = maxForPlayer - Survival().Inventory.Get(itemId);
                    available = Math.Min(totalInVehicle, free);
                    canMove = available > 0;
                }
                _qtyFromVehicle = true;
            }
            else
            {
                // Jogador -> veiculo (armas desequipadas do inventario tambem podem ser guardadas).
                int have = Survival().Inventory.Get(itemId);
                if (have <= 0)
                {
                    ShowMessage("Desequipe a arma na mochila antes de guardar.");
                    Core.GameAudio.Error(Context.Configuration);
                    return;
                }
                int checkCount = isWeapon ? 1 : have;
                if (!VehicleStoragePolicy.HasSpace(_storage, itemId, checkCount))
                {
                    ShowMessage("Porta-malas cheio (1000 slots)!");
                    Core.GameAudio.Error(Context.Configuration);
                    return;
                }
                available = isWeapon ? 1 : have;
                canMove = true;
                _qtyFromVehicle = false;
            }

            if (!canMove || available <= 0) return;

            _qtyMode = QtyMode.Asking;
            _qtyText = string.Empty; // vazio => 1; primeiro digito substitui
            _qtyMax = available;
            _qtyItemId = itemId;
            ClearClickHistory();
            Core.GameAudio.Select(Context.Configuration);
        }

        /// <summary>Move 1 unidade direto (Shift+Enter).</summary>
        public void MoveOne()
        {
            if (!_isOpen || _storage == null) return;
            if (!GetSelected(out var itemId, out _, out var isWeapon)) return;

            var storageManager = StorageManager();
            var survival = Survival();
            if (survival == null) return;
            if (_targetVehicle == null || !_targetVehicle.Exists() || Vehicles.VehicleStorageManager.IsVehicleDestroyed(_targetVehicle)) return;

            if (_focus == Focus.Vehicle)
            {
                if (isWeapon)
                {
                    var equippedIds = new List<string>();
                    for (int s = 0; s < survival.EquipmentSlotsInstance.Count; s++)
                    {
                        var id = survival.EquipmentSlotsInstance.GetEquipped(s);
                        if (!string.IsNullOrEmpty(id)) equippedIds.Add(id);
                    }
                    if (VehicleStoragePolicy.PlayerHasWeapon(itemId, survival.Inventory.Counts, equippedIds))
                    {
                        ShowMessage("Voce ja carrega esta arma!");
                        Core.GameAudio.Error(Context.Configuration);
                        return;
                    }
                    if (storageManager.TakeWeaponToPlayer(survival, _storage, itemId))
                        Core.GameAudio.Select(Context.Configuration);
                    else
                        Core.GameAudio.Error(Context.Configuration);
                }
                else
                {
                    int maxForPlayer = VehicleStoragePolicy.IsAmmoId(itemId)
                        ? SurvivalManager.MaxStoredWeaponAmmo
                        : survival.Inventory.MaxPerItem;
                    int free = maxForPlayer - survival.Inventory.Get(itemId);
                    int take = Math.Min(1, free);
                    if (take <= 0) { ShowMessage("Mochila cheia!"); Core.GameAudio.Error(Context.Configuration); return; }
                    if (storageManager.TakeItemsToPlayer(_targetVehicle, itemId, take))
                        Core.GameAudio.Select(Context.Configuration);
                    else
                        Core.GameAudio.Error(Context.Configuration);
                }
            }
            else
            {
                if (!VehicleStoragePolicy.HasSpace(_storage, itemId, 1))
                {
                    ShowMessage("Porta-malas cheio (1000 slots)!");
                    Core.GameAudio.Error(Context.Configuration);
                    return;
                }
                if (storageManager.StoreItemsFromPlayer(_targetVehicle, itemId, 1))
                    Core.GameAudio.Select(Context.Configuration);
                else
                    Core.GameAudio.Error(Context.Configuration);
            }
        }

        /// <summary>Confirma transferencia com a quantidade digitada/selecionada.</summary>
        public void ConfirmQty()
        {
            try
            {
                if (_qtyMode != QtyMode.Asking || string.IsNullOrEmpty(_qtyItemId)) return;
                if (_storage == null) { _qtyMode = QtyMode.None; _qtyText = string.Empty; _qtyItemId = null; return; }

                int qty = CurrentQty();
                if (qty <= 0) return;

                var storageManager = StorageManager();
                var survival = Survival();
                if (survival == null) return;

                if (_qtyFromVehicle)
                {
                    bool isWeapon = VehicleStoragePolicy.IsWeaponId(_qtyItemId);
                    if (isWeapon)
                    {
                        var equippedIds = new List<string>();
                        for (int s = 0; s < survival.EquipmentSlotsInstance.Count; s++)
                        {
                            var id = survival.EquipmentSlotsInstance.GetEquipped(s);
                            if (!string.IsNullOrEmpty(id)) equippedIds.Add(id);
                        }
                        if (VehicleStoragePolicy.PlayerHasWeapon(_qtyItemId, survival.Inventory.Counts, equippedIds))
                        {
                            ShowMessage("Voce ja carrega esta arma!");
                            Core.GameAudio.Error(Context.Configuration);
                            return;
                        }
                        if (storageManager.TakeWeaponToPlayer(survival, _storage, _qtyItemId))
                            Core.GameAudio.Select(Context.Configuration);
                        else
                            Core.GameAudio.Error(Context.Configuration);
                    }
                    else
                    {
                        int maxForPlayer = VehicleStoragePolicy.IsAmmoId(_qtyItemId)
                            ? SurvivalManager.MaxStoredWeaponAmmo
                            : survival.Inventory.MaxPerItem;
                        int free = maxForPlayer - survival.Inventory.Get(_qtyItemId);
                        int take = Math.Min(qty, free);
                        if (take <= 0) { ShowMessage("Mochila cheia!"); Core.GameAudio.Error(Context.Configuration); return; }
                        if (storageManager.TakeItemsToPlayer(_targetVehicle, _qtyItemId, take))
                            Core.GameAudio.Select(Context.Configuration);
                        else
                            Core.GameAudio.Error(Context.Configuration);
                    }
                }
                else
                {
                    // Nunca pede ao manager mais do que o jogador realmente possui.
                    int owned = survival.Inventory.Get(_qtyItemId);
                    int store = VehicleStoragePolicy.IsWeaponId(_qtyItemId) ? 1 : Math.Min(qty, owned);
                    if (store <= 0)
                    {
                        ShowMessage("Desequipe a arma na mochila antes de guardar.");
                        return;
                    }
                    if (!VehicleStoragePolicy.HasSpace(_storage, _qtyItemId, store))
                    {
                        ShowMessage("Porta-malas cheio (1000 slots)!");
                        Core.GameAudio.Error(Context.Configuration);
                        return;
                    }
                    if (storageManager.StoreItemsFromPlayer(_targetVehicle, _qtyItemId, store))
                        Core.GameAudio.Select(Context.Configuration);
                    else
                        Core.GameAudio.Error(Context.Configuration);
                }
            }
            finally
            {
                // Sempre limpa o overlay, mesmo em caso de erro.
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
        // Tick / desenho (mesmo motor da mochila)
        // ====================================================================

        public void Tick()
        {
            if (!_isOpen) return;

            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) { Close(); return; }

                if (_targetVehicle == null || !_targetVehicle.Exists() || Vehicles.VehicleStorageManager.IsVehicleDestroyed(_targetVehicle)) { Close(); return; }

                if (_storage == null) { Close(); return; }

                if (!player.IsInVehicle())
                {
                    try
                    {
                        float radius = ReadVehicleStorageRadius();
                        if (player.Position.DistanceTo(_targetVehicle.Position) > radius)
                        {
                            Close();
                            return;
                        }
                    }
                    catch { Close(); return; }
                }

                DisableControls();
                UpdateFrontendLayoutCore();
                HandleFrontendPointer();
                DrawHud();
                Hud.CursorSprite = CursorSprite.Normal;
                Hud.ShowCursorThisFrame();
            }
            catch (Exception ex)
            {
                Context.Logger?.Error("VehicleStorageHud.Tick falhou: {0}", ex.Message);
                Close();
            }
        }

        private float ReadVehicleStorageRadius()
        {
            var cfg = Context.Configuration;
            if (cfg == null) return 3.5f;
            try { return (float)cfg.GetDouble("Vehicles", "VehicleStorageRadius", 3.5); }
            catch { return 3.5f; }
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
                if (_storage == null) return;

                // Confirmacao aberta: desenha APENAS o overlay opaco, sem os paineis
                // do inventario, para que nada se misture ou prejudique a leitura.
                if (_qtyMode == QtyMode.Asking)
                {
                    DrawQtyOverlay();
                    return;
                }

                FrontendRectDraw(new RectangleF(0f, 0f, _frontendWidth, _frontendHeight), FrontBackdrop);

                float leftX = PanelX(Pane.Player);
                float rightX = PanelX(Pane.Vehicle);

                FrontendPanel(leftX, 0f, PanelWidth, FrontendHeight);
                FrontendPanel(rightX, 0f, PanelWidth, FrontendHeight);

                FrontendText("MOCHILA", _frontendOriginX + (leftX + 20f) * _frontendScale,
                    _frontendOriginY + 18f * _frontendScale, 0.39f, _focus == Focus.Player ? _theme.Text : _theme.Muted,
                    Font.ChaletComprimeCologne, Alignment.Left);

                string vehLabel = _targetVehicle != null ? (_targetVehicle.DisplayName ?? _targetVehicle.Model.ToString()) : "?";
                FrontendText("VEICULO - " + vehLabel, _frontendOriginX + (rightX + 20f) * _frontendScale,
                    _frontendOriginY + 18f * _frontendScale, 0.39f, _focus == Focus.Vehicle ? _theme.Text : _theme.Muted,
                    Font.ChaletComprimeCologne, Alignment.Left);

                int used = _storage.UsedSlots;
                FrontendText($"Slots: {used}/1000", _frontendOriginX + (rightX + PanelWidth - 20f) * _frontendScale,
                    _frontendOriginY + 22f * _frontendScale, 0.25f, used >= 1000 ? FrontHealth : _theme.Muted,
                    Font.ChaletLondon, Alignment.Right);

                DrawCategoryFilters(leftX);
                DrawPanelGrid(Pane.Player);
                DrawPanelGrid(Pane.Vehicle);

                string hint = "ARRASTE ou DÊ DUPLO CLIQUE para mover  ·  PgUp/PgDn paginam  ·  B/Backspace/Esc fecha";
                FrontendText(hint, _frontendOriginX + 20f * _frontendScale,
                    _frontendOriginY + 734f * _frontendScale, 0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Left);

                if (!string.IsNullOrEmpty(_message) && Environment.TickCount < _messageUntilMs)
                {
                    FrontendText(_message, _frontendOriginX + FrontendWidth * 0.5f * _frontendScale,
                        _frontendOriginY + 762f * _frontendScale, 0.24f, FrontHealth, Font.ChaletComprimeCologne, Alignment.Center);
                }

                if (_isDragging && _qtyMode == QtyMode.None)
                    DrawFrontendDragGhost(FrontendCursor());

                if (_qtyMode == QtyMode.Asking)
                    DrawQtyOverlay();
            }
            catch (Exception ex)
            {
                Context.Logger?.Error("VehicleStorageHud.DrawHud falhou: {0}", ex.Message);
            }
        }

        /// <summary>
        /// Barra de filtros de categorias herdada da mochila (FrontendCategoryNames).
        /// Aplica-se somente ao painel da mochila; o veiculo mostra tudo.
        /// </summary>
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

        private void DrawPanelGrid(Pane pane)
        {
            bool active = (pane == Pane.Player && _focus == Focus.Player)
                       || (pane == Pane.Vehicle && _focus == Focus.Vehicle);
            int total = pane == Pane.Player ? PlayerTotal() : VehicleTotal();
            int page = pane == Pane.Player ? _playerPage : _vehiclePage;
            int cursor = pane == Pane.Player ? _playerCursor : _vehicleCursor;
            int pages = total <= 0 ? 1 : (total + PageSize - 1) / PageSize;
            if (page >= pages) page = pages - 1;
            if (page < 0) page = 0;
            if (total > 0)
            {
                int visible = Math.Min(PageSize, total - page * PageSize);
                if (cursor >= visible) cursor = visible - 1;
                if (cursor < 0) cursor = 0;
            }
            else cursor = 0;
            if (pane == Pane.Player) { _playerPage = page; _playerCursor = cursor; }
            else { _vehiclePage = page; _vehicleCursor = cursor; }

            PointF cursorPos = FrontendCursor();
            int start = page * PageSize;

            for (int slot = 0; slot < PageSize; slot++)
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

        /// <summary>
        /// Overlay TOTALMENTE OPACO (alpha 255) com campo de quantidade de alto
        /// contraste e botoes clicaveis. Nenhum elemento do inventario aparece atras.
        /// </summary>
        private void DrawQtyOverlay()
        {
            // Cobre todo o canvas com preto solido (sem transparencia).
            FrontendRectDraw(new RectangleF(0f, 0f, _frontendWidth, _frontendHeight), Color.FromArgb(255, 6, 7, 9));

            var panel = FrontendRect(QtyPanelX, QtyPanelY, QtyPanelW, QtyPanelH);
            FrontendRectDraw(panel, Color.FromArgb(255, 18, 20, 24));
            FrontendBorder(panel, Color.FromArgb(255, 212, 218, 226), 1.5f);

            // Cabecalho.
            FrontendText("QUANTIDADE A MOVER", _frontendOriginX + (QtyPanelX + 30f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + 20f) * _frontendScale, 0.42f, Color.FromArgb(255, 240, 242, 245),
                Font.ChaletComprimeCologne, Alignment.Left);

            string itemLabel = InventoryLabels.DisplayName(_qtyItemId ?? "?");
            FrontendText(itemLabel, _frontendOriginX + (QtyPanelX + 30f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + 68f) * _frontendScale, 0.28f, Color.FromArgb(255, 190, 196, 206),
                Font.ChaletLondon, Alignment.Left);

            // Campo de valor com alto contraste (fundo claro, texto escuro).
            var valueBox = FrontendRect(QtyPanelX + 30f, QtyPanelY + 112f, QtyPanelW - 60f, 78f);
            FrontendRectDraw(valueBox, Color.FromArgb(255, 235, 238, 242));
            FrontendBorder(valueBox, Color.FromArgb(255, 212, 218, 226), 1.5f);
            FrontendText(CurrentQty().ToString(), _frontendOriginX + (QtyPanelX + QtyPanelW * 0.5f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + 126f) * _frontendScale, 0.62f, Color.FromArgb(255, 12, 14, 18),
                Font.ChaletComprimeCologne, Alignment.Center);

            FrontendText($"Maximo disponivel: {_qtyMax}", _frontendOriginX + (QtyPanelX + 30f) * _frontendScale,
                _frontendOriginY + (QtyPanelY + 200f) * _frontendScale, 0.24f, Color.FromArgb(255, 190, 196, 206),
                Font.ChaletLondon, Alignment.Left);

            // Botoes.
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
                ? Color.FromArgb(255, 226, 230, 236)
                : hovered ? Color.FromArgb(255, 62, 68, 78) : Color.FromArgb(255, 40, 44, 52);
            Color border = hovered ? Color.FromArgb(255, 240, 242, 245) : Color.FromArgb(255, 120, 128, 140);
            Color text = primary ? Color.FromArgb(255, 12, 14, 18) : Color.FromArgb(255, 240, 242, 245);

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
    }
}
