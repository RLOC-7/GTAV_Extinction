using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
using GTA;
using GTA.Native;
using GTA.UI;
using LemonUI.Elements;
using Font = GTA.UI.Font;

namespace Extinction.Loot
{
    public sealed class InventoryHud : IGameSystem, IFrequencyTickable
    {
        private enum FrontendSlotKind
        {
            None = -1,
            Inventory,
            Equipment,
            QuickSlot
        }

        private readonly GameContext _context;
        private SurvivalManager _survivalManager;
        private InventoryManager _inventoryManager;
        public enum Tab
        {
            Grid = 0,
            // Kept for API compatibility; equipment is shown in the backpack tab.
            Equip = 1,
            Craft = 2,
            Skills = 3,
            Achievements = 4
        }

        private static readonly Tab[] NavigationTabs =
        {
            Tab.Grid,
            Tab.Skills,
            Tab.Craft,
            Tab.Achievements
        };
        private static readonly string[] NavigationLabels = { "MOCHILA", "SKILLS", "CRAFT", "CONQUISTAS" };

        private const int SkillCols = 2;
        private const int SkillRows = 3;
        private static readonly int SkillCount = Enum.GetValues(typeof(Progression.SkillId)).Length;
        private const int AchCols = 1;
        private const int AchRows = 8;
        private const int EquipmentCols = 2;
        private const int EquipmentSlotCount = 8;
        private const int CraftCols = 2;
        private const int CraftRows = 3;

        private readonly InventoryView _gridView = new InventoryView();
        private readonly InventoryView _craftView = new InventoryView();
        private readonly InventoryView _achView = new InventoryView();
        private readonly Dictionary<Keys, long[]> _repeatHeld = new Dictionary<Keys, long[]>();
        private Func<Keys, bool> _keyPressed = Game.IsKeyPressed;
        private int _skillCursor;
        private int _equipmentCursor;
        private bool _equipmentFocus;
        private int _categoryFilter = -1;
        private int _seenInventoryVersion = -1;
        private bool _refreshDirty = true;
        private Shelter.ShelterManager _shelterManager;
        private Survivors.SurvivorManager _survivorManager;
        private List<KeyValuePair<string, int>> _items = new List<KeyValuePair<string, int>>();
        private List<Recipe> _basicRecipes = new List<Recipe>();
        private readonly List<Progression.AchievementDef> _frontendAchievements = new List<Progression.AchievementDef>();
        private int _achievementFilter;
        private MenuTheme _theme = MenuTheme.Default();
        private Tab _tab = Tab.Grid;
        private int _gridCols = 5;
        private int _gridRows = 3;
        private string _rankDir;
        private readonly ItemIconCache _icons = new ItemIconCache();
        private readonly ItemIconCache _frontendIcons = new ItemIconCache();

        private const int CraftGridRows = CraftRows;
        // Frontend uses a 1920x1080 virtual canvas; CustomSprite.ScaledDraw uses 1280x720.
        private const float FrontendToSpriteScale = 1280f / 1920f;
        private const float FrontendWidth = 1240f;
        private const float FrontendHeight = 790f;
        private const float FrontendLeftWidth = 860f;
        private const float FrontendRightWidth = 360f;
        private const float FrontendGap = 20f;

        private readonly RectangleF[] _frontendTabs = new RectangleF[4];
        private readonly RectangleF[] _frontendCategories = new RectangleF[6];
        private readonly RectangleF[] _frontendItems = new RectangleF[20];
        private readonly RectangleF[] _frontendEquipment = new RectangleF[EquipmentSlotCount];
        private readonly RectangleF[] _frontendQuickSlots = new RectangleF[QuickSlotBar.SlotCount];
        private readonly RectangleF[] _frontendSkills = new RectangleF[SkillCount];
        private readonly RectangleF[] _frontendRecipes = new RectangleF[6];
        private readonly RectangleF[] _frontendAchievementCards = new RectangleF[8];
        private readonly RectangleF[] _frontendAchievementFilters = new RectangleF[3];
        private RectangleF _frontendSkillAction;
        private RectangleF _frontendCraftAction;
        private float _frontendWidth = 1920f;
        private float _frontendHeight = 1080f;
        private float _frontendScale = 1f;
        private float _frontendOriginX;
        private float _frontendOriginY;
        private FrontendSlotKind _pressedSlotKind = FrontendSlotKind.None;
        private FrontendSlotKind _pendingDragKind = FrontendSlotKind.None;
        private FrontendSlotKind _dragSourceKind = FrontendSlotKind.None;
        private FrontendSlotKind _lastFrontendClickKind = FrontendSlotKind.None;
        private int _pressedSlotIndex = -1;
        private int _pendingDragIndex = -1;
        private int _dragSourceIndex = -1;
        private int _lastFrontendClickIndex = -1;
        private int _lastFrontendClickTime;
        private PointF _pointerDownPosition;
        private bool _isDragging;

        private const float FrontendDragThreshold = 8f;

        private static readonly Color FrontBackdrop = Color.FromArgb(145, 10, 11, 13);
        private static readonly Color FrontInner = Color.FromArgb(235, 12, 14, 17);
        private static readonly Color FrontEmpty = Color.FromArgb(225, 16, 18, 21);
        private static readonly Color FrontFilled = Color.FromArgb(235, 23, 26, 31);
        private static readonly Color FrontHover = Color.FromArgb(240, 31, 35, 42);
        private static readonly Color FrontSelected = Color.FromArgb(245, 32, 36, 43);
        private static readonly Color FrontBorder = Color.FromArgb(24, 255, 255, 255);
        private static readonly Color FrontSelectedBorder = Color.FromArgb(235, 212, 218, 226);
        private static readonly Color FrontHealth = Color.FromArgb(255, 206, 140, 137);
        private static readonly Color FrontHunger = Color.FromArgb(255, 212, 180, 122);
        private static readonly Color FrontThirst = Color.FromArgb(255, 143, 174, 196);
        private static readonly Color FrontStamina = Color.FromArgb(255, 155, 191, 168);

        public bool CraftMode => _tab == Tab.Craft;

        public bool AssignSelectedToQuickSlot(int slotIndex)
        {
            if (!IsOpen) return false;
            if (_tab != Tab.Grid || _equipmentFocus)
            {
                Notify.Show("Abra a aba Mochila e selecione um item para atribuir.");
                return false;
            }
            RefreshIfDirty();
            int itemIndex = _gridView.SelectedIndex(_items.Count);
            if (itemIndex < 0 || itemIndex >= _items.Count)
            {
                Notify.Show("Selecione um item da mochila primeiro.");
                return false;
            }

            var manager = InventoryManager();
            var item = _items[itemIndex];
            if (manager != null && slotIndex >= 0 && slotIndex < QuickSlotBar.SlotCount)
            {
                var existing = manager.HotbarSlots[slotIndex];
                if (!existing.IsEmpty && string.Equals(existing.Item.Id, item.Key, StringComparison.OrdinalIgnoreCase))
                {
                    if (manager.ClearHotbar(slotIndex))
                    {
                        Notify.Show($"Acesso rapido {slotIndex + 1} removido.");
                        return true;
                    }
                }
            }
            bool assigned = manager != null && manager.SetHotbar(slotIndex, item.Key, item.Value);
            if (assigned)
                Notify.Show($"{InventoryLabels.DisplayName(item.Key)} atribuido ao acesso rapido {slotIndex + 1}.");
            else
                Notify.Show("Nao foi possivel atribuir esse item ao acesso rapido.");
            return assigned;
        }

        public bool UseQuickSlot(int slotIndex)
        {
            var survival = Survival();
            string itemId = survival?.GetQuickSlotItemId(slotIndex);
            if (string.IsNullOrEmpty(itemId) || survival.Inventory.Get(itemId) <= 0) return false;

            bool used;
            if (itemId.Equals("TENT", StringComparison.OrdinalIgnoreCase)
                || itemId.Equals("WORKBENCH", StringComparison.OrdinalIgnoreCase)
                || itemId.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase))
            {
                used = ActivatePlacement(itemId);
                if (used) Close();
            }
            else if (itemId.Equals("PARKMETER", StringComparison.OrdinalIgnoreCase))
            {
                used = ActivateParkMeter();
                if (used) Close();
            }
            else
            {
                var manager = InventoryManager();
                used = manager != null && manager.UseHotbar(slotIndex);
            }
            if (!used) return false;
            if (IsOpen) Refresh();
            return true;
        }

        public void CycleTab()
        {
            if (!IsOpen) return;
            int current = Array.IndexOf(NavigationTabs, _tab);
            _tab = NavigationTabs[(current + 1) % NavigationTabs.Length];
            ResetViews();
        }

        public void OpenTab(Tab tab)
        {
            if (tab == Tab.Equip) tab = Tab.Grid;
            if (Array.IndexOf(NavigationTabs, tab) < 0) return;
            if (!IsOpen)
            {
                Toggle();
            }
            CloseOtherMenus();
            _tab = tab;
            ResetViews();
            Refresh();
        }

        private void ResetViews()
        {
            _gridView.Reset();
            _craftView.Reset();
            _achView.Reset();
            _skillCursor = 0;
            _equipmentCursor = 0;
            _equipmentFocus = false;
            ResetFrontendPointer();
        }

        public InventoryHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _gridCols = 5;
            _gridRows = 4;
            _gridView.PageSize = _gridCols * _gridRows;
            _craftView.PageSize = CraftCols * CraftRows;
            _achView.PageSize = AchRows;
            _theme = MenuTheme.FromConfig(cfg);
            _rankDir = ResolveRankDir();
            _icons.SetDirectory(ResolveItemsDir());
            _frontendIcons.SetDirectory(ResolveItemsDir());
            Logger.Info("Inventory HUD initialized (grid={0}x{1}).", _gridCols, _gridRows);
        }

        private string ResolveRankDir()
        {
            try
            {
                var cfgPath = _context.Configuration?.FilePath;
                if (!string.IsNullOrEmpty(cfgPath))
                {
                    var scriptsDir = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(cfgPath));
                    if (!string.IsNullOrEmpty(scriptsDir))
                    {
                        var deployed = System.IO.Path.Combine(scriptsDir, "assets", "ranks");
                        if (System.IO.Directory.Exists(deployed)) return deployed;
                    }
                }
                var local = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "ranks");
                if (System.IO.Directory.Exists(local)) return local;
            }
            catch { }
            return null;
        }

        private string ResolveItemsDir()
        {
            try
            {
                var cfgPath = _context.Configuration?.FilePath;
                if (!string.IsNullOrEmpty(cfgPath))
                {
                    var scriptsDir = System.IO.Path.GetDirectoryName(System.IO.Path.GetDirectoryName(cfgPath));
                    if (!string.IsNullOrEmpty(scriptsDir))
                    {
                        var deployed = System.IO.Path.Combine(scriptsDir, "assets", "hud", "items");
                        if (System.IO.Directory.Exists(deployed)) return deployed;
                    }
                }
                var local = System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "hud", "items");
                if (System.IO.Directory.Exists(local)) return local;
            }
            catch { }
            return null;
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            ResetFrontendPointer();
            if (IsOpen) { CloseOtherMenus(); _gridView.Reset(); _craftView.Reset(); _tab = Tab.Grid; Refresh(); Core.GameAudio.Select(_context.Configuration); }
            else Core.GameAudio.Back(_context.Configuration);
        }

        private void CloseOtherMenus()
        {
            try { var m = _context.Services.Resolve<Survivors.TraderHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Shelter.ShelterHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Debug.SystemMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Debug.DebugMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
        }

        public void Close()
        {
            IsOpen = false;
            _tab = Tab.Grid;
            ResetFrontendPointer();
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen) return;
            RefreshIfDirty();
            if (_tab == Tab.Craft) { MoveGridVertical(_craftView, delta, CraftCols, _basicRecipes.Count); return; }
            if (_tab == Tab.Grid && _equipmentFocus)
            {
                _equipmentCursor = Math.Max(0, Math.Min(EquipmentSlotCount - 1, _equipmentCursor + Math.Sign(delta) * EquipmentCols));
                return;
            }
            if (_tab == Tab.Skills) { _skillCursor = Math.Max(0, Math.Min(SkillCount - 1, _skillCursor + delta * SkillCols)); return; }
            if (_tab == Tab.Achievements)
            {
                MoveGridVertical(_achView, delta, AchCols, _frontendAchievements.Count);
                return;
            }

            MoveGridVertical(_gridView, delta, _gridCols, _items.Count);
        }

        private static void MoveGridVertical(InventoryView view, int delta, int cols, int total)
        {
            var mv = GridNav.MoveVertical(view.Cursor, view.Page, Math.Sign(delta), cols, total, view.PageSize);
            view.SetPage(mv.Page, total);
            view.SetCursor(mv.Cursor, total);
        }

        public void MoveCursorHorizontal(int delta)
        {
            if (!IsOpen) return;
            RefreshIfDirty();
            if (_tab == Tab.Craft)
            {
                int visible = Math.Min(_craftView.PageSize, _basicRecipes.Count - _craftView.Page * _craftView.PageSize);
                _craftView.SetCursor(GridNav.MoveHorizontal(_craftView.Cursor, delta, CraftCols, visible), _basicRecipes.Count);
                return;
            }

            if (_tab == Tab.Grid)
            {
                if (_equipmentFocus)
                {
                    int next = GridNav.MoveHorizontal(_equipmentCursor, delta, EquipmentCols, EquipmentSlotCount);
                    if (delta > 0 && next == _equipmentCursor)
                        FocusInventoryRow(_equipmentCursor / EquipmentCols);
                    else
                        _equipmentCursor = next;
                    return;
                }

                int visible = Math.Min(_gridView.PageSize, _items.Count - _gridView.Page * _gridView.PageSize);
                int nextCursor = GridNav.MoveHorizontal(_gridView.Cursor, delta, _gridCols, visible);
                if (delta < 0 && nextCursor == _gridView.Cursor)
                    FocusEquipmentRow(_gridView.Cursor / _gridCols);
                else
                    _gridView.SetCursor(nextCursor, _items.Count);
                return;
            }

            if (_tab == Tab.Skills)
            {
                _skillCursor = GridNav.MoveHorizontal(_skillCursor, delta, SkillCols, SkillCount);
                return;
            }

            if (_tab == Tab.Achievements)
            {
                return;
            }
        }

        private void FocusEquipmentRow(int row)
        {
            _equipmentFocus = true;
            _equipmentCursor = Math.Max(0, Math.Min(EquipmentSlotCount - 1, row * EquipmentCols));
        }

        private void FocusInventoryRow(int row)
        {
            _equipmentFocus = false;
            _gridView.SetCursor(row * _gridCols, _items.Count);
        }

        public void ChangePage(int delta)
        {
            if (!IsOpen) return;
            RefreshIfDirty();
            if (_tab == Tab.Craft)
            {
                if (delta > 0) _craftView.NextPage(_basicRecipes.Count);
                else _craftView.PrevPage(_basicRecipes.Count);
                return;
            }

            if (_tab == Tab.Grid && _equipmentFocus) return;

            if (_tab == Tab.Achievements)
            {
                if (delta > 0) _achView.NextPage(_frontendAchievements.Count);
                else _achView.PrevPage(_frontendAchievements.Count);
                return;
            }

            if (_tab == Tab.Skills) return;

            if (delta > 0) _gridView.NextPage(_items.Count);
            else _gridView.PrevPage(_items.Count);
        }

        public void UseSelected()
        {
            if (!IsOpen) return;
            Refresh();
            if (_tab == Tab.Skills)
            {
                SpendSkill();
                return;
            }

            if (_tab == Tab.Achievements)
            {
                return;
            }

            if (_tab == Tab.Grid && _equipmentFocus)
            {
                var equipmentSurvival = Survival();
                if (equipmentSurvival == null || _equipmentCursor < 0 || _equipmentCursor >= equipmentSurvival.EquipmentSlots.Count)
                    Core.GameAudio.Error(_context.Configuration);
                else if (equipmentSurvival.EquipmentSlots[_equipmentCursor].IsEmpty)
                    Core.GameAudio.Back(_context.Configuration);
                else if (equipmentSurvival.TryUnequipItem(_equipmentCursor))
                    Core.GameAudio.Select(_context.Configuration);
                else
                {
                    Notify.Show("Inventario cheio; libere espaco antes de desequipar.");
                    Core.GameAudio.Error(_context.Configuration);
                }
                Refresh();
                return;
            }

            if (CraftMode)
            {
                int craftIndex = _craftView.SelectedIndex(_basicRecipes.Count);
                if (craftIndex < 0) return;
                Shelter.ShelterManager shelter = null;
                try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
                if (shelter == null) return;
                if (shelter.Craft(_basicRecipes[craftIndex].Name)) { Refresh(); Core.GameAudio.Select(_context.Configuration); }
                else Core.GameAudio.Error(_context.Configuration);
                return;
            }
            int index = _gridView.SelectedIndex(_items.Count);
            if (index < 0) return;
            string id = _items[index].Key;
            if (id.Equals("TENT", StringComparison.OrdinalIgnoreCase)
                || id.Equals("WORKBENCH", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase))
            {
                if (ActivatePlacement(id)) Close();
                return;
            }
            if (id.Equals("PARKMETER", StringComparison.OrdinalIgnoreCase))
            {
                if (ActivateParkMeter()) Close();
                return;
            }
            var survival = Survival();
            if (survival == null) return;
            if (!id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)
                && !id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)
                && !survival.IsEquipmentItem(id)
                && !InventoryLabels.IsUsable(id))
                return;
            bool used = survival.UseInventoryItem(id, Environment.TickCount);
            if (used) Core.GameAudio.Select(_context.Configuration);
            else Core.GameAudio.Error(_context.Configuration);
            Refresh();
            _gridView.Clamp(_items.Count);
            if (_items.Count == 0) Close();
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) { Close(); return; }
            DisableGameplayControls();
            RefreshIfDirty();
            PollRepeat(Environment.TickCount);
            UpdateFrontendLayout();
            HandleFrontendPointer();
            DrawFrontend();
            Hud.CursorSprite = CursorSprite.Normal;
            Hud.ShowCursorThisFrame();
        }

        private static void DisableGameplayControls()
        {
            Game.DisableControlThisFrame(GTA.Control.LookLeftRight);
            Game.DisableControlThisFrame(GTA.Control.LookUpDown);
            Game.DisableControlThisFrame(GTA.Control.SelectWeapon);
            Game.DisableControlThisFrame(GTA.Control.WeaponWheelPrev);
            Game.DisableControlThisFrame(GTA.Control.WeaponWheelNext);
            Game.DisableControlThisFrame(GTA.Control.Attack);
            Game.DisableControlThisFrame(GTA.Control.Attack2);
            Game.DisableControlThisFrame(GTA.Control.MeleeAttackLight);
            Game.DisableControlThisFrame(GTA.Control.MeleeAttackHeavy);
            Game.DisableControlThisFrame(GTA.Control.FrontendPauseAlternate);
            Game.DisableControlThisFrame(GTA.Control.Aim);
            Game.DisableControlThisFrame(GTA.Control.CursorX);
            Game.DisableControlThisFrame(GTA.Control.CursorY);
            Game.DisableControlThisFrame(GTA.Control.CursorAccept);
        }

        private void UpdateFrontendLayout()
        {
            float aspect = GTA.UI.Screen.AspectRatio;
            if (aspect <= 0.1f) aspect = 16f / 9f;
            _frontendHeight = 1080f;
            _frontendWidth = _frontendHeight * aspect;
            _frontendScale = Math.Max(0.65f, Math.Min(1f, _theme.Scale));
            _frontendOriginX = (_frontendWidth - FrontendWidth * _frontendScale) * 0.5f;
            _frontendOriginY = (_frontendHeight - FrontendHeight * _frontendScale) * 0.5f;

            float tabX = 20f;
            float[] tabWidths = { 92f, 72f, 72f, 110f };
            for (int i = 0; i < _frontendTabs.Length; i++)
            {
                _frontendTabs[i] = FrontendRect(tabX, 18f, tabWidths[i], 30f);
                tabX += tabWidths[i] + 4f;
            }

            float categoryX = 20f;
            float[] categoryWidths = { 76f, 116f, 78f, 78f, 108f, 94f };
            for (int i = 0; i < _frontendCategories.Length; i++)
            {
                _frontendCategories[i] = FrontendRect(categoryX, 92f, categoryWidths[i], 32f);
                categoryX += categoryWidths[i] + 4f;
            }

            const float slotWidth = 156f;
            const float slotHeight = 98f;
            const float slotGap = 10f;
            for (int i = 0; i < _frontendItems.Length; i++)
                _frontendItems[i] = FrontendRect(20f + (i % 5) * (slotWidth + slotGap), 140f + (i / 5) * (slotHeight + slotGap), slotWidth, slotHeight);

            const float miniWidth = 72f;
            const float miniHeight = 110f;
            const float miniGap = 8f;
            for (int i = 0; i < _frontendQuickSlots.Length; i++)
                _frontendQuickSlots[i] = FrontendRect(16f + i * (miniWidth + miniGap), 660f, miniWidth, miniHeight);

            float equipmentX = FrontendLeftWidth + FrontendGap + 16f;
            float equipmentWidth = (FrontendRightWidth - 40f) * 0.5f;
            const float equipmentHeight = 58f;
            const float equipmentGap = 8f;
            for (int i = 0; i < _frontendEquipment.Length; i++)
                _frontendEquipment[i] = FrontendRect(equipmentX + (i % 2) * (equipmentWidth + equipmentGap), 142f + (i / 2) * (equipmentHeight + equipmentGap), equipmentWidth, equipmentHeight);

            const float cardWidth = 402f;
            const float skillHeight = 200f;
            for (int i = 0; i < _frontendSkills.Length; i++)
                _frontendSkills[i] = FrontendRect(20f + (i % 2) * 418f, 104f + (i / 2) * 216f, cardWidth, skillHeight);
            _frontendSkillAction = FrontendRect(896f, 734f, 328f, 38f);

            const float recipeHeight = 188f;
            for (int i = 0; i < _frontendRecipes.Length; i++)
                _frontendRecipes[i] = FrontendRect(20f + (i % 2) * 418f, 146f + (i / 2) * 202f, cardWidth, recipeHeight);
            _frontendCraftAction = FrontendRect(896f, 734f, 328f, 38f);

            for (int i = 0; i < _frontendAchievementCards.Length; i++)
                _frontendAchievementCards[i] = FrontendRect(20f, 146f + i * 76f, FrontendLeftWidth - 40f, 68f);
            float filterX = 20f;
            float[] filterWidths = { 76f, 102f, 122f };
            for (int i = 0; i < _frontendAchievementFilters.Length; i++)
            {
                _frontendAchievementFilters[i] = FrontendRect(filterX, 92f, filterWidths[i], 32f);
                filterX += filterWidths[i] + 4f;
            }
        }

        private RectangleF FrontendRect(float x, float y, float width, float height)
        {
            return new RectangleF(
                _frontendOriginX + x * _frontendScale,
                _frontendOriginY + y * _frontendScale,
                width * _frontendScale,
                height * _frontendScale);
        }

        private PointF FrontendPoint(float x, float y)
        {
            return new PointF(
                _frontendOriginX + x * _frontendScale,
                _frontendOriginY + y * _frontendScale);
        }

        private PointF FrontendCursor()
        {
            float x = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, (int)GTA.Control.CursorX);
            float y = Function.Call<float>(Hash.GET_DISABLED_CONTROL_NORMAL, 0, (int)GTA.Control.CursorY);
            return new PointF(x * _frontendWidth, y * _frontendHeight);
        }

        private void HandleFrontendPointer()
        {
            PointF cursor = FrontendCursor();
            bool justPressed = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_PRESSED, 0, (int)GTA.Control.CursorAccept);
            bool isPressed = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, (int)GTA.Control.CursorAccept);
            bool justReleased = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_JUST_RELEASED, 0, (int)GTA.Control.CursorAccept);

            if (justPressed)
            {
                ResetPointerPress();
                HandleFrontendPointerPress(cursor);
            }

            if (isPressed && _pendingDragKind != FrontendSlotKind.None && !_isDragging)
            {
                float dx = cursor.X - _pointerDownPosition.X;
                float dy = cursor.Y - _pointerDownPosition.Y;
                if (dx * dx + dy * dy >= FrontendDragThreshold * FrontendDragThreshold)
                {
                    _isDragging = true;
                    _dragSourceKind = _pendingDragKind;
                    _dragSourceIndex = _pendingDragIndex;
                }
            }

            if (justReleased && _pressedSlotKind != FrontendSlotKind.None)
            {
                if (_isDragging)
                {
                    GetFrontendSlotAt(cursor, out var targetKind, out int targetIndex);
                    CompleteFrontendDrop(_dragSourceKind, _dragSourceIndex, targetKind, targetIndex);
                }
                else
                {
                    GetFrontendSlotAt(cursor, out var releasedKind, out int releasedIndex);
                    if (releasedKind == _pressedSlotKind && releasedIndex == _pressedSlotIndex)
                        CompleteFrontendClick(_pressedSlotKind, _pressedSlotIndex);
                    else
                        ClearFrontendClickHistory();
                }
                ResetPointerPress();
            }
        }

        private bool HandleFrontendPointerPress(PointF cursor)
        {
            for (int i = 0; i < _frontendTabs.Length; i++)
            {
                if (!_frontendTabs[i].Contains(cursor)) continue;
                var next = NavigationTabs[i];
                if (_tab != next)
                {
                    _tab = next;
                    ResetViews();
                    Refresh();
                    Core.GameAudio.Move(_context.Configuration);
                }
                return true;
            }

            if (_tab == Tab.Grid || _tab == Tab.Equip)
            {
                for (int i = 0; i < _frontendCategories.Length; i++)
                {
                    if (!_frontendCategories[i].Contains(cursor)) continue;
                    _categoryFilter = i - 1;
                    _gridView.Reset();
                    Refresh();
                    return true;
                }

                for (int i = 0; i < _frontendItems.Length; i++)
                {
                    if (!_frontendItems[i].Contains(cursor)) continue;
                    int itemIndex = _gridView.Page * _gridView.PageSize + i;
                    if (itemIndex >= _items.Count) return true;
                    _equipmentFocus = false;
                    _gridView.SetCursor(i, _items.Count);
                    BeginFrontendPointerSlot(FrontendSlotKind.Inventory, itemIndex, cursor);
                    return true;
                }

                for (int i = 0; i < _frontendEquipment.Length; i++)
                {
                    if (!_frontendEquipment[i].Contains(cursor)) continue;
                    _equipmentFocus = true;
                    _equipmentCursor = i;
                    BeginFrontendPointerSlot(FrontendSlotKind.Equipment, i, cursor);
                    return true;
                }

                for (int i = 0; i < _frontendQuickSlots.Length; i++)
                {
                    if (!_frontendQuickSlots[i].Contains(cursor)) continue;
                    BeginFrontendPointerSlot(FrontendSlotKind.QuickSlot, i, cursor);
                    return true;
                }
            }
            else if (_tab == Tab.Skills)
            {
                for (int i = 0; i < _frontendSkills.Length; i++)
                {
                    if (!_frontendSkills[i].Contains(cursor)) continue;
                    _skillCursor = i;
                    return true;
                }
                if (_frontendSkillAction.Contains(cursor))
                {
                    UseSelected();
                    return true;
                }
            }
            else if (_tab == Tab.Craft)
            {
                for (int i = 0; i < _frontendRecipes.Length; i++)
                {
                    if (!_frontendRecipes[i].Contains(cursor)) continue;
                    int index = _craftView.Page * _craftView.PageSize + i;
                    if (index >= _basicRecipes.Count) return true;
                    _craftView.SetCursor(i, _basicRecipes.Count);
                    return true;
                }
                if (_frontendCraftAction.Contains(cursor))
                {
                    UseSelected();
                    return true;
                }
            }
            else if (_tab == Tab.Achievements)
            {
                for (int i = 0; i < _frontendAchievementFilters.Length; i++)
                {
                    if (!_frontendAchievementFilters[i].Contains(cursor)) continue;
                    _achievementFilter = i;
                    _achView.Reset();
                    RefreshFrontendAchievements();
                    return true;
                }
                int start = _achView.Page * _achView.PageSize;
                for (int i = 0; i < _frontendAchievementCards.Length; i++)
                {
                    if (!_frontendAchievementCards[i].Contains(cursor)) continue;
                    if (start + i < _frontendAchievements.Count)
                        _achView.SetCursor(i, _frontendAchievements.Count);
                    return true;
                }
            }
            return false;
        }

        private void BeginFrontendPointerSlot(FrontendSlotKind kind, int index, PointF cursor)
        {
            _pressedSlotKind = kind;
            _pressedSlotIndex = index;
            _pointerDownPosition = cursor;
            if (!string.IsNullOrEmpty(GetFrontendSlotItemId(kind, index, out _)))
            {
                _pendingDragKind = kind;
                _pendingDragIndex = index;
            }
        }

        private void CompleteFrontendClick(FrontendSlotKind kind, int index)
        {
            if (string.IsNullOrEmpty(GetFrontendSlotItemId(kind, index, out _)))
            {
                ClearFrontendClickHistory();
                return;
            }

            int now = Environment.TickCount;
            bool isDoubleClick = kind == _lastFrontendClickKind
                && index == _lastFrontendClickIndex
                && unchecked(now - _lastFrontendClickTime) <= 350;

            if (!isDoubleClick)
            {
                _lastFrontendClickKind = kind;
                _lastFrontendClickIndex = index;
                _lastFrontendClickTime = now;
                return;
            }

            ClearFrontendClickHistory();
            if (kind == FrontendSlotKind.QuickSlot)
            {
                if (UseQuickSlot(index)) Core.GameAudio.Select(_context.Configuration);
            }
            else
            {
                UseSelected();
            }
        }

        private void ClearFrontendClickHistory()
        {
            _lastFrontendClickKind = FrontendSlotKind.None;
            _lastFrontendClickIndex = -1;
            _lastFrontendClickTime = 0;
        }

        private void ResetPointerPress()
        {
            _pressedSlotKind = FrontendSlotKind.None;
            _pressedSlotIndex = -1;
            _pendingDragKind = FrontendSlotKind.None;
            _pendingDragIndex = -1;
            _dragSourceKind = FrontendSlotKind.None;
            _dragSourceIndex = -1;
            _isDragging = false;
        }

        private void ResetFrontendPointer()
        {
            ResetPointerPress();
            ClearFrontendClickHistory();
        }

        private void GetFrontendSlotAt(PointF cursor, out FrontendSlotKind kind, out int index)
        {
            kind = FrontendSlotKind.None;
            index = -1;

            if (_tab != Tab.Grid && _tab != Tab.Equip) return;
            for (int i = 0; i < _frontendItems.Length; i++)
            {
                int itemIndex = _gridView.Page * _gridView.PageSize + i;
                if (_frontendItems[i].Contains(cursor))
                {
                    kind = FrontendSlotKind.Inventory;
                    index = itemIndex;
                    return;
                }
            }
            for (int i = 0; i < _frontendEquipment.Length; i++)
            {
                if (!_frontendEquipment[i].Contains(cursor)) continue;
                kind = FrontendSlotKind.Equipment;
                index = i;
                return;
            }
            for (int i = 0; i < _frontendQuickSlots.Length; i++)
            {
                if (!_frontendQuickSlots[i].Contains(cursor)) continue;
                kind = FrontendSlotKind.QuickSlot;
                index = i;
                return;
            }
        }

        private string GetFrontendSlotItemId(FrontendSlotKind kind, int index, out int count)
        {
            count = 0;
            if (kind == FrontendSlotKind.Inventory)
            {
                if (index < 0 || index >= _items.Count) return null;
                count = _items[index].Value;
                return _items[index].Key;
            }

            var survival = Survival();
            if (survival == null) return null;
            if (kind == FrontendSlotKind.Equipment)
            {
                if (index < 0 || index >= survival.EquipmentSlots.Count) return null;
                string itemId = survival.EquipmentSlots[index].ItemId;
                count = string.IsNullOrEmpty(itemId) ? 0 : 1;
                return itemId;
            }
            if (kind == FrontendSlotKind.QuickSlot)
            {
                string itemId = survival.GetQuickSlotItemId(index);
                count = string.IsNullOrEmpty(itemId) ? 0 : survival.Inventory.Get(itemId);
                return count > 0 ? itemId : null;
            }
            return null;
        }

        private void CompleteFrontendDrop(FrontendSlotKind sourceKind, int sourceIndex, FrontendSlotKind targetKind, int targetIndex)
        {
            ClearFrontendClickHistory();
            if (sourceKind == FrontendSlotKind.None || targetKind == FrontendSlotKind.None
                || (sourceKind == targetKind && sourceIndex == targetIndex))
                return;

            var survival = Survival();
            if (survival == null) return;
            string itemId = GetFrontendSlotItemId(sourceKind, sourceIndex, out int count);
            if (string.IsNullOrEmpty(itemId)) return;

            bool moved = false;
            string message = null;
            var inventoryManager = InventoryManager();

            if (targetKind == FrontendSlotKind.Equipment
                && (sourceKind == FrontendSlotKind.Inventory || sourceKind == FrontendSlotKind.QuickSlot))
            {
                if (targetIndex < 0 || targetIndex >= survival.EquipmentSlots.Count)
                    return;
                var target = survival.EquipmentSlots[targetIndex];
                if (!target.IsEmpty)
                    message = "Esse slot de equipamento já está ocupado.";
                else if (!target.CanAccept(itemId))
                    message = "Esse item não é compatível com o slot.";
                else
                {
                    moved = survival.TryEquipItem(itemId, targetIndex);
                    if (moved && sourceKind == FrontendSlotKind.QuickSlot)
                        survival.ClearQuickSlot(sourceIndex);
                }
            }
            else if (targetKind == FrontendSlotKind.QuickSlot
                && (sourceKind == FrontendSlotKind.Inventory || sourceKind == FrontendSlotKind.QuickSlot))
            {
                moved = inventoryManager != null && inventoryManager.SetHotbar(targetIndex, itemId, count);
                if (!moved)
                    message = "Esse item não pode ser atribuído ao acesso rápido.";
                if (moved && sourceKind == FrontendSlotKind.QuickSlot)
                    moved = survival.ClearQuickSlot(sourceIndex);
            }
            else if (targetKind == FrontendSlotKind.Inventory && sourceKind == FrontendSlotKind.Equipment)
            {
                moved = survival.TryUnequipItem(sourceIndex);
                if (!moved) message = "Não foi possível desequipar; verifique o espaço no inventário.";
            }
            else if (targetKind == FrontendSlotKind.Inventory && sourceKind == FrontendSlotKind.QuickSlot)
            {
                moved = survival.ClearQuickSlot(sourceIndex);
            }
            else
            {
                message = "Use equipamentos ou acesso rápido como destino; a mochila organiza os itens automaticamente.";
            }

            if (!moved)
            {
                if (string.IsNullOrEmpty(message))
                    message = "Não foi possível concluir a movimentação desse item.";
                if (!string.IsNullOrEmpty(message)) Notify.Show(message);
                Core.GameAudio.Error(_context.Configuration);
                return;
            }

            _equipmentFocus = false;
            Refresh();
            Core.GameAudio.Select(_context.Configuration);
        }

        private string GetFrontendDragItemName()
        {
            string id = GetFrontendSlotItemId(_dragSourceKind, _dragSourceIndex, out int count);
            return string.IsNullOrEmpty(id) ? null : $"{InventoryLabels.DisplayName(id)} ×{count}";
        }

        private void DrawFrontend()
        {
            FrontendRectDraw(new RectangleF(0f, 0f, _frontendWidth, _frontendHeight), FrontBackdrop);
            DrawFrontendTabs();
            if (_tab == Tab.Grid || _tab == Tab.Equip) DrawFrontendBackpack();
            else if (_tab == Tab.Skills) DrawFrontendSkills();
            else if (_tab == Tab.Craft) DrawFrontendCraft();
            else DrawFrontendAchievements();
            if (_isDragging && (_tab == Tab.Grid || _tab == Tab.Equip))
                DrawFrontendDragGhost(FrontendCursor());
        }

        private void DrawFrontendDragGhost(PointF cursor)
        {
            string itemName = GetFrontendDragItemName();
            if (string.IsNullOrEmpty(itemName)) return;
            const float width = 190f;
            const float height = 42f;
            float x = cursor.X + 14f;
            float y = cursor.Y + 14f;
            if (x + width * _frontendScale > _frontendWidth) x = cursor.X - (width + 14f) * _frontendScale;
            if (y + height * _frontendScale > _frontendHeight) y = cursor.Y - (height + 14f) * _frontendScale;
            var rect = new RectangleF(x, y, width * _frontendScale, height * _frontendScale);
            FrontendRectDraw(rect, FrontInner);
            FrontendBorder(rect, FrontSelectedBorder, 1.5f);
            FrontendText(itemName, rect.X + 12f * _frontendScale, rect.Y + 10f * _frontendScale,
                0.25f, _theme.Text, Font.ChaletLondon, Alignment.Left);
        }

        private void DrawFrontendTabs()
        {
            FrontendRectDraw(FrontendRect(16f, 14f, 366f, 38f), FrontInner);
            FrontendBorder(FrontendRect(16f, 14f, 366f, 38f), FrontBorder, 1f);
            PointF cursor = FrontendCursor();
            for (int i = 0; i < NavigationTabs.Length; i++)
            {
                bool selected = _tab == NavigationTabs[i];
                bool hovered = _frontendTabs[i].Contains(cursor);
                if (selected) FrontendRectDraw(_frontendTabs[i], Color.FromArgb(255, 34, 38, 45));
                else if (hovered) FrontendRectDraw(_frontendTabs[i], Color.FromArgb(40, 255, 255, 255));
                FrontendText(NavigationLabels[i], _frontendTabs[i].X + _frontendTabs[i].Width / 2f, _frontendTabs[i].Y + 5f * _frontendScale,
                    0.27f, selected ? _theme.Text : _theme.Muted, Font.ChaletLondon, Alignment.Center);
            }
        }

        private void DrawFrontendBackpack()
        {
            var inv = InventoryManager();
            var survival = Survival();
            double weight = inv?.CurrentWeightKg ?? 0;
            double capacity = inv?.CapacityKg ?? 0;
            float ratio = capacity > 0 ? (float)(weight / capacity) : 0f;
            FrontendPanel(0f, 0f, FrontendLeftWidth, 588f);
            FrontendPanel(0f, 604f, 422f, 186f);
            FrontendPanel(438f, 604f, 422f, 186f);
            FrontendText($"{_items.Count} itens  ·  {(ratio > 1f ? "Sobrepeso" : ratio >= 0.8f ? "Pesado" : "Normal")}",
                _frontendOriginX + 20f * _frontendScale, _frontendOriginY + 60f * _frontendScale, 0.24f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendText($"{weight:0.00} / {capacity:0} kg", _frontendOriginX + 840f * _frontendScale, _frontendOriginY + 20f * _frontendScale, 0.27f,
                ratio > 1f ? FrontHealth : _theme.Text, Font.ChaletLondon, Alignment.Right);
            FrontendRectDraw(FrontendRect(600f, 46f, 240f, 8f), Color.FromArgb(40, 255, 255, 255));
            FrontendRectDraw(FrontendRect(600f, 46f, 240f * Clamp01(ratio), 8f), ratio > 1f ? FrontHealth : _theme.Accent);

            FrontendRectDraw(FrontendRect(16f, 88f, 578f, 40f), FrontInner);
            FrontendBorder(FrontendRect(16f, 88f, 578f, 40f), FrontBorder, 1f);
            string[] categoryNames = { "Todos", "Suprimentos", "Médico", "Armas", "Ferramentas", "Materiais" };
            PointF cursor = FrontendCursor();
            for (int i = 0; i < _frontendCategories.Length; i++)
            {
                bool active = _categoryFilter == i - 1;
                if (active) FrontendRectDraw(_frontendCategories[i], FrontSelected);
                else if (_frontendCategories[i].Contains(cursor)) FrontendRectDraw(_frontendCategories[i], FrontHover);
                FrontendText(categoryNames[i], _frontendCategories[i].X + _frontendCategories[i].Width / 2f,
                    _frontendCategories[i].Y + 5f * _frontendScale, 0.23f, active ? _theme.Text : _theme.Muted, Font.ChaletLondon, Alignment.Center);
            }

            int start = _gridView.Page * _gridView.PageSize;
            for (int i = 0; i < _frontendItems.Length; i++)
            {
                int itemIndex = start + i;
                string itemId = itemIndex < _items.Count ? _items[itemIndex].Key : null;
                int count = itemIndex < _items.Count ? _items[itemIndex].Value : 0;
                bool selected = !_equipmentFocus && i == _gridView.Cursor && itemId != null;
                DrawFrontendSlot(_frontendItems[i], itemId, count, $"{itemIndex + 1:00}", selected, _frontendItems[i].Contains(cursor), false);
            }
            FrontendText($"PÁGINA {_gridView.Page + 1}/{Math.Max(1, _gridView.PageCount(_items.Count))}  ·  SETAS NAVEGAM  ·  PGUP/PGDN PÁGINAS  ·  ENTER USA/EQUIPA",
                _frontendOriginX + 20f * _frontendScale, _frontendOriginY + 568f * _frontendScale, 0.17f, _theme.Muted, Font.ChaletLondon, Alignment.Left);

            FrontendText("ACESSO RÁPIDO", _frontendOriginX + 16f * _frontendScale, _frontendOriginY + 618f * _frontendScale,
                0.36f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText("TECLAS 1–5", _frontendOriginX + 406f * _frontendScale, _frontendOriginY + 622f * _frontendScale,
                0.22f, _theme.Muted, Font.ChaletLondon, Alignment.Right);
            for (int i = 0; i < QuickSlotBar.SlotCount; i++)
            {
                string id = survival?.GetQuickSlotItemId(i);
                int count = string.IsNullOrEmpty(id) ? 0 : survival.Inventory.Get(id);
                DrawFrontendSlot(_frontendQuickSlots[i], count > 0 ? id : null, count, (i + 1).ToString(),
                    false, _frontendQuickSlots[i].Contains(cursor), true);
            }

            FrontendText("SAQUE AO REDOR", _frontendOriginX + 454f * _frontendScale, _frontendOriginY + 618f * _frontendScale,
                0.36f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText("Aproxime-se de corpos, veículos ou pontos de loot e pressione E.",
                _frontendOriginX + 454f * _frontendScale, _frontendOriginY + 664f * _frontendScale, 0.25f, _theme.Muted, Font.ChaletLondon, Alignment.Left);

            DrawFrontendSurvivalPanel(cursor);
        }

        private void DrawFrontendSurvivalPanel(PointF cursor)
        {
            FrontendPanel(FrontendLeftWidth + FrontendGap, 0f, FrontendRightWidth, FrontendHeight);
            float x = FrontendLeftWidth + FrontendGap + 16f;
            float right = FrontendLeftWidth + FrontendGap + FrontendRightWidth - 16f;
            var survival = Survival();
            var stats = survival?.Stats;
            var player = GamePlayer.TryGetPed();
            float health = player != null && player.Exists() && player.MaxHealth > 0 ? player.Health * 100f / player.MaxHealth : 0f;
            float hunger = stats != null ? (float)stats.Hunger : 0f;
            float thirst = stats != null ? (float)stats.Thirst : 0f;
            float stamina = Function.Call<float>(Hash.GET_PLAYER_SPRINT_STAMINA_REMAINING, Game.Player.Handle);
            FrontendText("SOBREVIVÊNCIA", _frontendOriginX + x * _frontendScale, _frontendOriginY + 18f * _frontendScale, 0.39f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendVital("Vida", health, x, 56f, 150f, FrontHealth);
            FrontendVital("Fome", hunger, x + 172f, 56f, 150f, FrontHunger);
            FrontendVital("Sede", thirst, x, 96f, 150f, FrontThirst);
            FrontendVital("Estamina", stamina, x + 172f, 96f, 150f, FrontStamina);
            FrontendText("EQUIPAMENTO", _frontendOriginX + x * _frontendScale, _frontendOriginY + 128f * _frontendScale, 0.30f, _theme.Muted, Font.ChaletComprimeCologne, Alignment.Left);

            var equipment = survival?.EquipmentSlots;
            int equipped = 0;
            if (equipment != null)
                foreach (var slot in equipment) if (!slot.IsEmpty) equipped++;
            string[] labels = { "Capacete", "Colete", "Arma 1", "Arma 2", "Pistola", "Faca", "Rádio", "Mochila" };
            FrontendText($"{equipped}/8", _frontendOriginX + right * _frontendScale, _frontendOriginY + 130f * _frontendScale, 0.23f, _theme.Muted, Font.ChaletLondon, Alignment.Right);
            for (int i = 0; i < _frontendEquipment.Length; i++)
            {
                string id = equipment != null && i < equipment.Count ? equipment[i].ItemId : null;
                DrawFrontendSlot(_frontendEquipment[i], id, string.IsNullOrEmpty(id) ? 0 : 1, labels[i],
                    _equipmentFocus && _equipmentCursor == i, _frontendEquipment[i].Contains(cursor), true);
            }

            FrontendText("DETALHES", _frontendOriginX + x * _frontendScale, _frontendOriginY + 450f * _frontendScale, 0.30f, _theme.Muted, Font.ChaletComprimeCologne, Alignment.Left);
            string selectedId = null;
            if (_equipmentFocus && equipment != null && _equipmentCursor >= 0 && _equipmentCursor < equipment.Count)
                selectedId = equipment[_equipmentCursor].ItemId;
            else
            {
                int index = _gridView.SelectedIndex(_items.Count);
                if (index >= 0) selectedId = _items[index].Key;
            }
            if (string.IsNullOrEmpty(selectedId))
            {
                FrontendText("Selecione um item para ver os detalhes.", _frontendOriginX + x * _frontendScale, _frontendOriginY + 486f * _frontendScale,
                    0.23f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            }
            else
            {
                var itemManager = InventoryManager();
                InventoryItem item = null;
                if (itemManager != null) itemManager.TryGetItem(selectedId, out item);
                int count = survival != null ? survival.Inventory.Get(selectedId) : 0;
                FrontendText(InventoryLabels.DisplayName(selectedId), _frontendOriginX + x * _frontendScale, _frontendOriginY + 486f * _frontendScale,
                    0.28f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
                FrontendText($"Quantidade {count}  ·  {InventoryWeight.UnitKg(selectedId):0.00} kg/un",
                    _frontendOriginX + x * _frontendScale, _frontendOriginY + 516f * _frontendScale, 0.21f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
                FrontendText(item != null ? item.Type.ToString().ToUpperInvariant() : string.Empty,
                    _frontendOriginX + x * _frontendScale, _frontendOriginY + 540f * _frontendScale, 0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
                FrontendText("Duplo clique ou Enter para usar/equipar.",
                    _frontendOriginX + x * _frontendScale, _frontendOriginY + 572f * _frontendScale, 0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
                FrontendText("←/→ move o foco entre mochila e equipamento.",
                    _frontendOriginX + x * _frontendScale, _frontendOriginY + 600f * _frontendScale, 0.18f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            }
        }

        private void DrawFrontendSkills()
        {
            FrontendPanel(0f, 0f, FrontendLeftWidth, FrontendHeight);
            FrontendPanel(FrontendLeftWidth + FrontendGap, 0f, FrontendRightWidth, FrontendHeight);
            var progression = ProgressionSystem();
            if (progression == null) return;
            var state = progression.State;
            var config = progression.Config;
            FrontendText($"PONTOS LIVRES: {state.FreePoints}  ·  XP: {state.TotalXp}", _frontendOriginX + 840f * _frontendScale,
                _frontendOriginY + 22f * _frontendScale, 0.26f, state.FreePoints > 0 ? FrontStamina : _theme.Muted, Font.ChaletLondon, Alignment.Right);
            FrontendText("Skills ligadas aos efeitos reais de sobrevivência, saque, combate e fabricação.",
                _frontendOriginX + 20f * _frontendScale, _frontendOriginY + 58f * _frontendScale, 0.23f, _theme.Muted, Font.ChaletLondon, Alignment.Left);

            PointF cursor = FrontendCursor();
            for (int i = 0; i < SkillCount; i++)
            {
                var skill = (Progression.SkillId)i;
                int level = progression.SkillPoints(skill);
                int max = config.SkillMax;
                bool selected = _skillCursor == i;
                FrontendCard(_frontendSkills[i], selected, _frontendSkills[i].Contains(cursor));
                FrontendText(Progression.SkillLabels.DisplayName(skill), _frontendSkills[i].X + 18f * _frontendScale,
                    _frontendSkills[i].Y + 18f * _frontendScale, 0.40f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
                FrontendText($"{level}/{max}", _frontendSkills[i].Right - 18f * _frontendScale,
                    _frontendSkills[i].Y + 22f * _frontendScale, 0.24f, level >= max ? FrontStamina : _theme.Muted, Font.ChaletLondon, Alignment.Right);
                FrontendText(Progression.SkillLabels.Effect(skill), _frontendSkills[i].X + 18f * _frontendScale,
                    _frontendSkills[i].Y + 58f * _frontendScale, 0.24f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
                FrontendLevelBar(_frontendSkills[i], level, max);
                FrontendText($"Bonus atual +{progression.SkillBonus(skill):P0}",
                    _frontendSkills[i].X + 18f * _frontendScale, _frontendSkills[i].Bottom - 32f * _frontendScale, 0.24f, _theme.Text, Font.ChaletLondon, Alignment.Left);
            }

            var selectedSkill = (Progression.SkillId)Math.Max(0, Math.Min(SkillCount - 1, _skillCursor));
            int selectedLevel = progression.SkillPoints(selectedSkill);
            bool canUpgrade = state.FreePoints > 0 && selectedLevel < config.SkillMax;
            float x = FrontendLeftWidth + FrontendGap + 16f;
            FrontendText("DETALHES DA SKILL", _frontendOriginX + x * _frontendScale, _frontendOriginY + 18f * _frontendScale,
                0.39f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText(Progression.SkillLabels.DisplayName(selectedSkill), _frontendOriginX + x * _frontendScale,
                _frontendOriginY + 82f * _frontendScale, 0.46f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText($"Nível {selectedLevel}/{config.SkillMax}", _frontendOriginX + x * _frontendScale,
                _frontendOriginY + 120f * _frontendScale, 0.25f, _theme.Accent, Font.ChaletLondon, Alignment.Left);
            FrontendText(Progression.SkillLabels.Effect(selectedSkill), _frontendOriginX + x * _frontendScale,
                _frontendOriginY + 164f * _frontendScale, 0.25f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendText($"Bonus atual  +{progression.SkillBonus(selectedSkill):P0}", _frontendOriginX + x * _frontendScale,
                _frontendOriginY + 272f * _frontendScale, 0.23f, _theme.Text, Font.ChaletLondon, Alignment.Left);
            FrontendText($"Pontos livres  {state.FreePoints}", _frontendOriginX + x * _frontendScale,
                _frontendOriginY + 300f * _frontendScale, 0.23f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendAction(_frontendSkillAction, canUpgrade ? "Melhorar (1 ponto)" : selectedLevel >= config.SkillMax ? "Nível máximo" : "Sem pontos",
                canUpgrade, _frontendSkillAction.Contains(FrontendCursor()));
            FrontendText("Clique para selecionar · Enter para melhorar · C troca aba",
                _frontendOriginX + x * _frontendScale, _frontendOriginY + 700f * _frontendScale, 0.18f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
        }

        private void DrawFrontendCraft()
        {
            FrontendPanel(0f, 0f, FrontendLeftWidth, FrontendHeight);
            FrontendPanel(FrontendLeftWidth + FrontendGap, 0f, FrontendRightWidth, FrontendHeight);
            var survival = Survival();
            int start = _craftView.Page * _craftView.PageSize;
            int visible = Math.Min(_frontendRecipes.Length, Math.Max(0, _basicRecipes.Count - start));
            int readyCount = 0;
            if (survival != null)
                foreach (var recipe in _basicRecipes)
                    if (CraftingPolicy.CanCraft(survival.Inventory, recipe, CraftDiscount())) readyCount++;
            FrontendText($"{readyCount}/{_basicRecipes.Count} RECEITAS DISPONÍVEIS",
                _frontendOriginX + 840f * _frontendScale, _frontendOriginY + 22f * _frontendScale, 0.26f,
                readyCount > 0 ? FrontStamina : _theme.Muted, Font.ChaletLondon, Alignment.Right);
            FrontendText("Receitas de campo existentes no abrigo; materiais consumidos do inventário real.",
                _frontendOriginX + 20f * _frontendScale, _frontendOriginY + 58f * _frontendScale, 0.23f, _theme.Muted, Font.ChaletLondon, Alignment.Left);

            PointF cursor = FrontendCursor();
            for (int i = 0; i < visible; i++)
            {
                var recipe = _basicRecipes[start + i];
                bool selected = i == _craftView.Cursor;
                bool canCraft = survival != null && CraftingPolicy.CanCraft(survival.Inventory, recipe, CraftDiscount());
                FrontendCard(_frontendRecipes[i], selected, _frontendRecipes[i].Contains(cursor));
                FrontendText(recipe.Name, _frontendRecipes[i].X + 16f * _frontendScale, _frontendRecipes[i].Y + 16f * _frontendScale,
                    0.34f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
                FrontendText(canCraft ? "PRONTA" : "FALTA MATERIAL", _frontendRecipes[i].Right - 16f * _frontendScale,
                    _frontendRecipes[i].Y + 20f * _frontendScale, 0.21f, canCraft ? FrontStamina : FrontHealth, Font.ChaletLondon, Alignment.Right);
                DrawFrontendIcon(recipe.Result, FrontendRect(16f + (i % 2) * 418f, 206f + (i / 2) * 202f, 52f, 52f));
                FrontendText($"Resultado: {InventoryLabels.DisplayName(recipe.Result)} ×{recipe.Count}",
                    _frontendRecipes[i].X + 78f * _frontendScale, _frontendRecipes[i].Y + 58f * _frontendScale, 0.23f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
                int ingRow = 0;
                foreach (var ingredient in CraftingPolicy.IngredientStatus(survival?.Inventory.Counts, recipe, CraftDiscount()))
                {
                    if (ingRow >= 3) break;
                    FrontendText($"{InventoryLabels.DisplayName(ingredient.Id)} {ingredient.Have}/{ingredient.Need}",
                        _frontendRecipes[i].X + 78f * _frontendScale, _frontendRecipes[i].Y + (90f + ingRow * 22f) * _frontendScale,
                        0.21f, ingredient.Ok ? _theme.Text : FrontHealth, Font.ChaletLondon, Alignment.Left);
                    ingRow++;
                }
            }

            var selectedIndex = _craftView.SelectedIndex(_basicRecipes.Count);
            if (selectedIndex < 0 || selectedIndex >= _basicRecipes.Count) return;
            var selectedRecipe = _basicRecipes[selectedIndex];
            bool ready = survival != null && CraftingPolicy.CanCraft(survival.Inventory, selectedRecipe, CraftDiscount());
            float x = FrontendLeftWidth + FrontendGap + 16f;
            FrontendText("BANCADA", _frontendOriginX + x * _frontendScale, _frontendOriginY + 18f * _frontendScale, 0.39f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText(selectedRecipe.Name, _frontendOriginX + x * _frontendScale, _frontendOriginY + 78f * _frontendScale, 0.40f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            DrawFrontendIcon(selectedRecipe.Result, FrontendRect(x, 116f, 44f, 44f));
            FrontendText($"Produz {InventoryLabels.DisplayName(selectedRecipe.Result)} ×{selectedRecipe.Count}",
                _frontendOriginX + (x + 54f) * _frontendScale, _frontendOriginY + 126f * _frontendScale, 0.23f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendText("INGREDIENTES", _frontendOriginX + x * _frontendScale, _frontendOriginY + 184f * _frontendScale, 0.24f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            int line = 0;
            foreach (var ingredient in CraftingPolicy.IngredientStatus(survival?.Inventory.Counts, selectedRecipe, CraftDiscount()))
            {
                FrontendText($"{InventoryLabels.DisplayName(ingredient.Id)}  {ingredient.Have}/{ingredient.Need}",
                    _frontendOriginX + x * _frontendScale, _frontendOriginY + (220f + line * 34f) * _frontendScale,
                    0.23f, ingredient.Ok ? _theme.Text : FrontHealth, Font.ChaletLondon, Alignment.Left);
                line++;
            }
            FrontendAction(_frontendCraftAction, ready ? "Fabricar" : "Materiais insuficientes", ready,
                _frontendCraftAction.Contains(cursor));
            FrontendText("Clique na receita ou use setas; Enter fabrica.",
                _frontendOriginX + x * _frontendScale, _frontendOriginY + 700f * _frontendScale, 0.18f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
        }

        private void DrawFrontendAchievements()
        {
            FrontendPanel(0f, 0f, FrontendLeftWidth, FrontendHeight);
            FrontendPanel(FrontendLeftWidth + FrontendGap, 0f, FrontendRightWidth, FrontendHeight);
            RefreshFrontendAchievements();
            int unlocked = 0;
            var progression = ProgressionSystem();
            if (progression != null)
                foreach (var def in Progression.AchievementDefs.All)
                    if (progression.State.Achievements.ContainsKey(def.Id)) unlocked++;
            int followers = CurrentFollowerCount();
            int shelterLevel = CurrentShelterLevel();

            FrontendText($"{unlocked}/{Progression.AchievementDefs.All.Length} CONCLUÍDAS",
                _frontendOriginX + 840f * _frontendScale, _frontendOriginY + 22f * _frontendScale, 0.26f, FrontStamina, Font.ChaletLondon, Alignment.Right);
            PointF cursor = FrontendCursor();
            FrontendRectDraw(FrontendRect(16f, 88f, 316f, 40f), FrontInner);
            FrontendBorder(FrontendRect(16f, 88f, 316f, 40f), FrontBorder, 1f);
            string[] filterLabels = { "Todas", "Concluídas", "Em andamento" };
            for (int i = 0; i < _frontendAchievementFilters.Length; i++)
            {
                var filter = _frontendAchievementFilters[i];
                if (_achievementFilter == i) FrontendRectDraw(filter, FrontSelected);
                else if (filter.Contains(cursor)) FrontendRectDraw(filter, FrontHover);
                FrontendText(filterLabels[i], filter.X + filter.Width / 2f, filter.Y + 5f * _frontendScale,
                    0.22f, _achievementFilter == i ? _theme.Text : _theme.Muted, Font.ChaletLondon, Alignment.Center);
            }
            int start = _achView.Page * _achView.PageSize;
            int count = Math.Min(_frontendAchievementCards.Length, Math.Max(0, _frontendAchievements.Count - start));
            for (int i = 0; i < count; i++)
            {
                var def = _frontendAchievements[start + i];
                var progress = Progression.AchievementProgressPolicy.Get(def.Id, progression?.State, followers, shelterLevel);
                bool done = progression != null && progression.State.Achievements.ContainsKey(def.Id);
                FrontendCard(_frontendAchievementCards[i], i == _achView.Cursor, _frontendAchievementCards[i].Contains(cursor));
                FrontendText(def.Name, _frontendAchievementCards[i].X + 18f * _frontendScale,
                    _frontendAchievementCards[i].Y + 10f * _frontendScale, 0.30f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
                FrontendText(done ? "CONCLUÍDA" : "EM ANDAMENTO", _frontendAchievementCards[i].X + 18f * _frontendScale,
                    _frontendAchievementCards[i].Y + 40f * _frontendScale, 0.20f, done ? FrontStamina : _theme.Muted, Font.ChaletLondon, Alignment.Left);
                FrontendText($"{progress.Current}/{progress.Target}", _frontendAchievementCards[i].Right - 18f * _frontendScale,
                    _frontendAchievementCards[i].Y + 20f * _frontendScale, 0.23f, _theme.Text, Font.ChaletLondon, Alignment.Right);
            }

            int selectedIndex = _achView.SelectedIndex(_frontendAchievements.Count);
            if (selectedIndex < 0 || selectedIndex >= _frontendAchievements.Count) return;
            var selected = _frontendAchievements[selectedIndex];
            var selectedProgress = Progression.AchievementProgressPolicy.Get(selected.Id, progression?.State, followers, shelterLevel);
            bool selectedDone = progression != null && progression.State.Achievements.ContainsKey(selected.Id);
            float x = FrontendLeftWidth + FrontendGap + 16f;
            FrontendText("CONQUISTAS", _frontendOriginX + x * _frontendScale, _frontendOriginY + 18f * _frontendScale,
                0.39f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText($"{unlocked * 100 / Math.Max(1, Progression.AchievementDefs.All.Length)}%",
                _frontendOriginX + x * _frontendScale, _frontendOriginY + 76f * _frontendScale, 0.60f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText($"{unlocked} de {Progression.AchievementDefs.All.Length} desbloqueadas",
                _frontendOriginX + x * _frontendScale, _frontendOriginY + 126f * _frontendScale, 0.23f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendText(selected.Name, _frontendOriginX + x * _frontendScale, _frontendOriginY + 190f * _frontendScale,
                0.38f, _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
            FrontendText(selected.Description, _frontendOriginX + x * _frontendScale, _frontendOriginY + 238f * _frontendScale,
                0.24f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendText(selectedDone ? "DESBLOQUEADA" : "PROGRESSO",
                _frontendOriginX + x * _frontendScale, _frontendOriginY + 324f * _frontendScale, 0.22f,
                selectedDone ? FrontStamina : _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendText($"{selectedProgress.Current}/{selectedProgress.Target}",
                _frontendOriginX + x * _frontendScale, _frontendOriginY + 356f * _frontendScale, 0.26f, _theme.Text, Font.ChaletLondon, Alignment.Left);
            FrontendRectDraw(FrontendRect(x, 392f, 328f, 8f), Color.FromArgb(40, 255, 255, 255));
            FrontendRectDraw(FrontendRect(x, 392f, 328f * (float)selectedProgress.Fraction, 8f), FrontStamina);
        }

        private void RefreshFrontendAchievements()
        {
            var progression = ProgressionSystem();
            _frontendAchievements.Clear();
            foreach (var def in Progression.AchievementDefs.All)
            {
                bool unlocked = progression != null && progression.State.Achievements.ContainsKey(def.Id);
                if (_achievementFilter == 1 && !unlocked) continue;
                if (_achievementFilter == 2 && unlocked) continue;
                _frontendAchievements.Add(def);
            }
            _achView.Clamp(_frontendAchievements.Count);
        }

        private void DrawFrontendSlot(RectangleF rect, string itemId, int count, string label, bool selected, bool hovered, bool compact)
        {
            bool filled = !string.IsNullOrEmpty(itemId) && count > 0;
            Color background = selected ? FrontSelected : hovered ? FrontHover : filled ? FrontFilled : FrontEmpty;
            FrontendRectDraw(rect, background);
            FrontendBorder(rect, selected ? FrontSelectedBorder : hovered ? Color.FromArgb(62, 255, 255, 255) : FrontBorder, selected ? 1.5f : 1f);
            FrontendText(label, rect.X + 8f * _frontendScale, rect.Y + 6f * _frontendScale, 0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
            if (!filled)
            {
                if (compact) FrontendText("VAZIO", rect.X + rect.Width / 2f, rect.Y + rect.Height / 2f - 6f * _frontendScale, 0.20f, _theme.Muted, Font.ChaletLondon, Alignment.Center);
                return;
            }

            var manager = InventoryManager();
            Color category = FrontColorForItem(itemId, manager);
            FrontendRectDraw(new RectangleF(rect.X + 2f * _frontendScale, rect.Y + 2f * _frontendScale, rect.Width - 4f * _frontendScale, 2.5f * _frontendScale), category);
            bool shortSlot = compact && rect.Height < 70f * _frontendScale;
            float iconFrameSize = compact ? (shortSlot ? 30f : 44f) : 52f;
            float iconY = compact ? (shortSlot ? 8f : 12f) : 10f;
            float nameY = compact ? (shortSlot ? 42f : 62f) : 64f;
            var iconFrame = new RectangleF(
                rect.X + (rect.Width - iconFrameSize * _frontendScale) / 2f,
                rect.Y + iconY * _frontendScale,
                iconFrameSize * _frontendScale,
                iconFrameSize * _frontendScale);
            DrawFrontendIcon(itemId, iconFrame);
            string name = InventoryLabels.Short(InventoryLabels.DisplayName(itemId), compact ? 11 : 17);
            FrontendText(name, rect.X + rect.Width / 2f, rect.Y + nameY * _frontendScale, compact ? 0.22f : 0.27f,
                _theme.Text, Font.ChaletLondon, Alignment.Center);
            if (count > 1)
                FrontendText("×" + count, rect.Right - 8f * _frontendScale, rect.Y + 6f * _frontendScale, 0.22f, _theme.Text, Font.ChaletLondon, Alignment.Right);
            if (!compact)
                FrontendText($"{InventoryWeight.UnitKg(itemId):0.00} kg/un", rect.X + 8f * _frontendScale, rect.Bottom - 16f * _frontendScale,
                    0.17f, _theme.Muted, Font.ChaletLondon, Alignment.Left);
        }

        private void DrawFrontendIcon(string itemId, RectangleF frame)
        {
            FrontendRectDraw(frame, Color.FromArgb(22, 255, 255, 255));
            string icon = ItemIcons.Resolve(itemId);
            if (string.IsNullOrEmpty(icon)) return;

            float padding = 5f * _frontendScale;
            float size = Math.Max(0f, Math.Min(frame.Width, frame.Height) - 2f * padding);
            _frontendIcons.DrawScaled(icon,
                (frame.X + (frame.Width - size) / 2f) * FrontendToSpriteScale,
                (frame.Y + (frame.Height - size) / 2f) * FrontendToSpriteScale,
                size * FrontendToSpriteScale,
                Color.White);
        }

        private void DrawFrontendCard(RectangleF rect, bool selected, bool hovered)
        {
            FrontendRectDraw(rect, selected ? FrontSelected : hovered ? FrontHover : FrontFilled);
            FrontendBorder(rect, selected ? FrontSelectedBorder : hovered ? Color.FromArgb(62, 255, 255, 255) : FrontBorder, selected ? 1.5f : 1f);
        }

        private void FrontendCard(RectangleF rect, bool selected, bool hovered) => DrawFrontendCard(rect, selected, hovered);

        private void FrontendVital(string label, float value, float x, float y, float width, Color color)
        {
            float clamped = Clamp01(value / 100f);
            float px = _frontendOriginX + x * _frontendScale;
            float py = _frontendOriginY + y * _frontendScale;
            float pw = width * _frontendScale;
            FrontendText(label, px, py, 0.23f, clamped <= 0.2f ? FrontHealth : _theme.Muted, Font.ChaletLondon, Alignment.Left);
            FrontendText($"{clamped * 100f:0}%", px + pw, py, 0.23f, _theme.Text, Font.ChaletLondon, Alignment.Right);
            FrontendRectDraw(new RectangleF(px, py + 20f * _frontendScale, pw, 6f * _frontendScale), Color.FromArgb(35, 255, 255, 255));
            FrontendRectDraw(new RectangleF(px, py + 20f * _frontendScale, pw * clamped, 6f * _frontendScale), clamped <= 0.2f ? FrontHealth : color);
        }

        private static float Clamp01(float value)
        {
            return Math.Max(0f, Math.Min(1f, value));
        }

        private void FrontendLevelBar(RectangleF card, int level, int max)
        {
            int segments = Math.Max(1, Math.Min(10, max));
            float gap = 6f * _frontendScale;
            float width = (card.Width - 36f * _frontendScale - gap * (segments - 1)) / segments;
            for (int i = 0; i < segments; i++)
            {
                var rect = new RectangleF(card.X + 18f * _frontendScale + i * (width + gap), card.Y + 122f * _frontendScale,
                    width, 8f * _frontendScale);
                FrontendRectDraw(rect, i < level ? _theme.Accent : Color.FromArgb(30, 255, 255, 255));
            }
        }

        private void FrontendAction(RectangleF rect, string label, bool enabled, bool hovered)
        {
            FrontendRectDraw(rect, enabled ? hovered ? Color.FromArgb(255, 245, 247, 250) : Color.FromArgb(255, 226, 230, 236) : Color.FromArgb(140, 24, 27, 31));
            FrontendBorder(rect, enabled ? FrontSelectedBorder : FrontBorder, 1f);
            FrontendText(label, rect.X + rect.Width / 2f, rect.Y + 8f * _frontendScale, 0.27f,
                enabled ? Color.FromArgb(255, 10, 11, 13) : Color.FromArgb(255, 92, 99, 110), Font.ChaletLondon, Alignment.Center);
        }

        private void FrontendPanel(float x, float y, float width, float height)
        {
            var rect = FrontendRect(x, y, width, height);
            FrontendRectDraw(rect, Color.FromArgb(238, 18, 20, 23));
            FrontendBorder(rect, FrontBorder, 1f);
        }

        private void FrontendBorder(RectangleF rect, Color color, float thickness)
        {
            float t = thickness * _frontendScale;
            FrontendRectDraw(new RectangleF(rect.X, rect.Y, rect.Width, t), color);
            FrontendRectDraw(new RectangleF(rect.X, rect.Bottom - t, rect.Width, t), color);
            FrontendRectDraw(new RectangleF(rect.X, rect.Y, t, rect.Height), color);
            FrontendRectDraw(new RectangleF(rect.Right - t, rect.Y, t, rect.Height), color);
        }

        private static void FrontendRectDraw(RectangleF rect, Color color)
        {
            new ScaledRectangle(new PointF(rect.X, rect.Y), new SizeF(rect.Width, rect.Height)) { Color = color }.Draw();
        }

        private void FrontendText(string text, float x, float y, float scale, Color color, Font font, Alignment alignment)
        {
            new ScaledText(new PointF(x, y), text, scale * _frontendScale, font) { Color = color, Alignment = alignment }.Draw();
        }

        private static Color FrontColorForItem(string itemId, InventoryManager manager)
        {
            if (itemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase) || itemId.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
                return Color.FromArgb(255, 202, 181, 139);
            if (itemId.IndexOf("BANDAGE", StringComparison.OrdinalIgnoreCase) >= 0
                || itemId.IndexOf("MED", StringComparison.OrdinalIgnoreCase) >= 0
                || itemId.IndexOf("SALINE", StringComparison.OrdinalIgnoreCase) >= 0)
                return FrontHealth;
            if (manager != null && manager.TryGetItem(itemId, out var item) && item.Type == InventoryItemType.Equipment)
                return Color.FromArgb(255, 154, 177, 196);
            return Color.FromArgb(255, 155, 191, 168);
        }

        private static int FrontendCategory(InventoryItem item)
        {
            if (item == null) return 4;
            if (item.IsWeapon || item.IsAmmo) return 2;
            string id = item.Id;
            if (id.IndexOf("BANDAGE", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("MED", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("ANTIBIOTIC", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("SALINE", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("MORPHINE", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("IRON", StringComparison.OrdinalIgnoreCase) >= 0
                || id.IndexOf("MULTIVITAMIN", StringComparison.OrdinalIgnoreCase) >= 0
                || id.StartsWith("IV", StringComparison.OrdinalIgnoreCase))
                return 1;
            if (item.Type == InventoryItemType.Equipment || id.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase)
                || id.Equals("TENT", StringComparison.OrdinalIgnoreCase) || id.Equals("WORKBENCH", StringComparison.OrdinalIgnoreCase))
                return 3;
            if (id.Equals("REPAIRKIT", StringComparison.OrdinalIgnoreCase)
                || id.Equals("MAP", StringComparison.OrdinalIgnoreCase)
                || id.Equals("GPS", StringComparison.OrdinalIgnoreCase)
                || id.Equals("LOCKPICK", StringComparison.OrdinalIgnoreCase))
                return 3;
            if (item.Type == InventoryItemType.Consumable) return 0;
            return 4;
        }

        private void DrawInlineTabs()
        {
            var theme = _theme;
            float scale = theme.Scale;
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, scale);
            float gap = 6f * scale;
            float x = panel.X + 25f * scale;
            float y = panel.Y + 46f * scale;
            float height = 12f * scale;
            float width = (panel.Width - 50f * scale - gap * (NavigationTabs.Length - 1)) / NavigationTabs.Length;

            for (int i = 0; i < NavigationTabs.Length; i++)
            {
                bool selected = _tab == NavigationTabs[i];
                float tabX = x + i * (width + gap);
                var background = selected
                    ? Color.FromArgb(245, 34, 38, 45)
                    : Color.FromArgb(220, 12, 14, 17);
                try
                {
                    new ContainerElement(new PointF(tabX, y), new SizeF(width, height), background).Draw();
                    if (selected)
                    {
                        new ContainerElement(
                            new PointF(tabX, y + height - 2f * scale),
                            new SizeF(width, 2f * scale),
                            theme.Accent).Draw();
                    }
                    new TextElement(
                        NavigationLabels[i],
                        new PointF(tabX + width / 2f, y + 2f * scale),
                        0.16f * scale,
                        selected ? theme.Text : theme.Muted,
                        GTA.UI.Font.ChaletLondon,
                        Alignment.Center,
                        false,
                        true).Draw();
                }
                catch { }
            }
        }

        private void PollRepeat(long nowMs)
        {
            PollRepeatKey(Keys.Up, nowMs, () => MoveCursor(-1));
            PollRepeatKey(Keys.Down, nowMs, () => MoveCursor(1));
            PollRepeatKey(Keys.Left, nowMs, () => MoveCursorHorizontal(-1));
            PollRepeatKey(Keys.Right, nowMs, () => MoveCursorHorizontal(1));
        }

        private void PollRepeatKey(Keys key, long nowMs, Action step)
        {
            bool held = false;
            try { held = _keyPressed(key); } catch { held = false; }
            if (!held)
            {
                _repeatHeld.Remove(key);
                return;
            }
            long[] stamp;
            if (!_repeatHeld.TryGetValue(key, out stamp))
            {
                _repeatHeld[key] = new long[] { nowMs, -1 };
                return;
            }
            long lastRepeat = stamp[1] < 0 ? -1 : stamp[1] - stamp[0];
            if (KeyRepeatPolicy.ShouldFire(nowMs - stamp[0], lastRepeat))
            {
                stamp[1] = nowMs;
                try { step(); } catch { }
            }
        }

        public bool TryConsumeRepeat(Keys key)
        {
            long[] stamp;
            if (!_repeatHeld.TryGetValue(key, out stamp))
            {
                return false;
            }
            _repeatHeld.Remove(key);
            return stamp[1] >= 0;
        }

        private void SpendSkill()
        {
            var progression = ProgressionSystem();
            if (progression == null) return;
            var skill = (Progression.SkillId)_skillCursor;
            if (progression.SpendSkillPoint(skill))
            {
                Logger.Info("Skill point spent on {0}.", skill);
                Notify.Show($"{Progression.SkillLabels.DisplayName(skill)} +1!");
            }
        }

        private Progression.ProgressionManager ProgressionSystem()
        {
            try { return _context.Services.Resolve<Progression.ProgressionManager>(); }
            catch { return null; }
        }

        private void Refresh()
        {
            _refreshDirty = false;
            var survival = Survival();
            var invMgr = InventoryManager();
            _seenInventoryVersion = survival != null ? survival.Inventory.Version : -1;
            if (invMgr != null)
                _seenInventoryVersion = Math.Max(_seenInventoryVersion, (int)(invMgr.CurrentWeightKg * 100));
            _items.Clear();

            if (survival != null)
            {
                var sorted = new List<KeyValuePair<string, int>>(survival.Inventory.Counts);
                sorted.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
                foreach (var kv in sorted)
                {
                    var existingIdx = _items.FindIndex(k => k.Key == kv.Key);
                    if (existingIdx < 0)
                    {
                        _items.Add(new KeyValuePair<string, int>(kv.Key, kv.Value));
                    }
                    else
                    {
                        _items[existingIdx] = new KeyValuePair<string, int>(kv.Key, Math.Max(_items[existingIdx].Value, kv.Value));
                    }
                }
            }

            if (_categoryFilter >= 0 && invMgr != null)
            {
                for (int i = _items.Count - 1; i >= 0; i--)
                {
                    if (!invMgr.TryGetItem(_items[i].Key, out var item) || FrontendCategory(item) != _categoryFilter)
                        _items.RemoveAt(i);
                }
            }

            _gridView.Clamp(_items.Count);
            _basicRecipes.Clear();
            try
            {
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                if (_shelterManager != null)
                {
                    foreach (var recipe in _shelterManager.Recipes)
                    {
                        if (recipe.Basic) _basicRecipes.Add(recipe);
                    }
                }
            }
            catch { }
            _craftView.Clamp(_basicRecipes.Count);
        }

        private void RefreshIfDirty()
        {
            var survival = Survival();
            var invMgr = InventoryManager();
            int version = survival != null ? survival.Inventory.Version : -1;
            if (invMgr != null)
                version = Math.Max(version, (int)(invMgr.CurrentWeightKg * 100));
            if (_refreshDirty || version != _seenInventoryVersion) Refresh();
            else { _gridView.Clamp(_items.Count); _craftView.Clamp(_basicRecipes.Count); }
        }

        private void DrawGrid()
        {
            var theme = _theme;
            float s = theme.Scale;
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, s);

            var invMgr = InventoryManager();
            var survival = Survival();
            double totalKg = invMgr != null ? invMgr.CurrentWeightKg : (survival != null ? InventoryWeight.TotalKg(survival.Inventory.Counts, survival.EquipmentSlots) : 0.0);
            int bonus = invMgr != null ? invMgr.BackpackBonus : (survival != null ? survival.BackpackBonus : 0);
            double capKg = invMgr != null ? invMgr.CapacityKg : InventoryWeight.CapacityKg(bonus);
            double frac = InventoryWeight.Fraction(totalKg, capKg);

            int pages = Math.Max(1, _gridView.PageCount(_items.Count));
            string subtitle = $"PESO: {totalKg:F1} / {capKg:F1} kg";
            string footer = $"Setas navegam | PgUp/PgDn paginas | Enter usa/equipa | Shift+1-5 atribui/remove | 1-5 usa | C abas";
            MenuChrome.DrawPanel(theme, panel, "MOCHILA", subtitle, footer);

            float barW = 150f * s;
            float barH = 8f * s;
            float barX = panel.X + panel.Width - 25f * s - barW;
            float barY = panel.Y + 36f * s;
            try
            {
                new ContainerElement(new PointF(barX, barY), new SizeF(barW, barH), theme.Slot).Draw();
                float fillW = barW * (float)Math.Min(1.0, frac);
                if (fillW > 0.5f)
                {
                    var fillColor = frac > 1.0 ? theme.Danger : theme.Accent;
                    new ContainerElement(new PointF(barX, barY), new SizeF(fillW, barH), fillColor).Draw();
                }
            }
            catch { }

            float margin = 25f * s;
            float columnGap = 12f * s;
            float equipmentWidth = 190f * s;
            float labelY = panel.Y + 58f * s;
            float gridY = panel.Y + 82f * s;
            float bottom = panel.Y + panel.Height - 86f * s;
            float gridHeight = bottom - gridY;
            float equipmentX = panel.X + margin;
            float inventoryX = equipmentX + equipmentWidth + columnGap;
            float inventoryWidth = panel.X + panel.Width - margin - inventoryX;

            var eqSlots = invMgr != null ? invMgr.EquipmentSlots : (survival != null ? survival.EquipmentSlots : null);
            int equipped = 0;
            if (eqSlots != null)
                for (int i = 0; i < eqSlots.Count; i++)
                    if (!eqSlots[i].IsEmpty) equipped++;
            DrawLine($"EQUIPAMENTO {equipped}/{EquipmentSlotCount}", equipmentX + equipmentWidth / 2f, labelY, 0.19f * s, theme.Muted);
            DrawLine("INVENTARIO", inventoryX + inventoryWidth / 2f, labelY, 0.19f * s, theme.Muted);
            if (eqSlots != null)
                DrawEquipmentSlots(theme, eqSlots, equipmentX, gridY, equipmentWidth, gridHeight, s);

            float gap = 9f * s;
            float slotSize = MenuGeometry.FitSlot(inventoryWidth, gridHeight, _gridCols, _gridRows, gap);
            if (slotSize <= 0) return;

            var cells = MenuGeometry.GridCells(inventoryX, gridY, _gridCols, _gridRows, slotSize, gap);
            int start = _gridView.Page * _gridView.PageSize;
            int visible = Math.Min(_gridView.PageSize, _items.Count - start);
            if (visible < 0) visible = 0;

            SlotGrid.Draw(theme, cells, visible > 0 && !_equipmentFocus ? _gridView.Cursor : -1);

            if (_items.Count == 0)
            {
                DrawLine("Mochila vazia - saqueie com E", inventoryX + inventoryWidth / 2f, gridY + 25f * s, 0.22f * s, theme.Muted);
                DrawQuickBar(theme, panel, s);
                return;
            }

            float nameScale = 0.24f * s * (_gridCols > 5 ? 5f / _gridCols : 1f);
            float iconSize = slotSize - 48f * s;
            for (int i = 0; i < visible; i++)
            {
                var kv = _items[start + i];
                var cell = cells[i];
                if (iconSize > 0)
                {
                    var icon = ItemIcons.Resolve(kv.Key);
                    if (icon != null)
                    {
                        _icons.Draw(icon,
                            cell.X + (slotSize - iconSize) / 2f, cell.Y + 6f * s,
                            iconSize, Color.FromArgb(255, 255, 255, 255));
                    }
                }

                try
                {
                    var name = new TextElement(
                        ShortCell(InventoryLabels.DisplayName(kv.Key)),
                        new PointF(cell.X + 6f * s, cell.Y + slotSize - 38f * s),
                        nameScale, theme.Text, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                    var count = new TextElement(
                        "x" + kv.Value,
                        new PointF(cell.X + 6f * s, cell.Y + slotSize - 20f * s),
                        0.19f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    count.Draw();
                }
                catch { }
            }
            DrawQuickBar(theme, panel, s);
        }

        private void DrawQuickBar(MenuTheme theme, RectangleF panel, float scale)
        {
            var survival = Survival();
            if (survival == null) return;

            float cellSize = 34f * scale;
            float gap = 8f * scale;
            float totalWidth = QuickSlotBar.SlotCount * cellSize + (QuickSlotBar.SlotCount - 1) * gap;
            float x = panel.X + (panel.Width - totalWidth) / 2f;
            float y = panel.Y + panel.Height - 72f * scale;

            DrawLine("ACESSO RAPIDO", panel.X + panel.Width / 2f, y - 15f * scale, 0.16f * scale, theme.Muted);
            for (int i = 0; i < QuickSlotBar.SlotCount; i++)
            {
                var cell = new RectangleF(x + i * (cellSize + gap), y, cellSize, cellSize);
                string itemId = survival.GetQuickSlotItemId(i);
                int count = string.IsNullOrEmpty(itemId) ? 0 : survival.Inventory.Get(itemId);
                bool isEmpty = count <= 0;
                try
                {
                    new ContainerElement(new PointF(cell.X, cell.Y), new SizeF(cell.Width, cell.Height), theme.Slot).Draw();
                    new TextElement(
                        (i + 1).ToString(),
                        new PointF(cell.X + 4f * scale, cell.Y + 2f * scale),
                        0.14f * scale,
                        theme.Muted,
                        GTA.UI.Font.ChaletLondon,
                        Alignment.Left,
                        false,
                        true).Draw();
                    string label = isEmpty ? "VAZIO" : InventoryLabels.Short(InventoryLabels.DisplayName(itemId), 8);
                    new TextElement(
                        label,
                        new PointF(cell.X + cell.Width / 2f, cell.Y + cell.Height / 2f),
                        0.13f * scale,
                        isEmpty ? theme.Muted : theme.Text,
                        GTA.UI.Font.ChaletLondon,
                        Alignment.Center,
                        false,
                        true).Draw();
                    if (!isEmpty)
                    {
                        new TextElement(
                            "x" + count,
                            new PointF(cell.X + cell.Width - 3f * scale, cell.Y + cell.Height - 12f * scale),
                            0.12f * scale,
                            theme.Muted,
                            GTA.UI.Font.ChaletLondon,
                            Alignment.Right,
                            false,
                            true).Draw();
                    }
                }
                catch { }
            }
        }

        private void DrawEquipmentSlots(MenuTheme theme, IReadOnlyList<EquipmentSlot> slots,
            float x, float y, float width, float height, float scale)
        {
            float gap = 8f * scale;
            int rows = (EquipmentSlotCount + EquipmentCols - 1) / EquipmentCols;
            float cellSize = MenuGeometry.FitSlot(width, height, EquipmentCols, rows, gap);
            if (cellSize <= 0f) return;

            var cells = MenuGeometry.GridCells(x, y, EquipmentCols, rows, cellSize, gap);
            SlotGrid.Draw(theme, cells, _equipmentCursor);
            string[] slotLabels = { "Capacete", "Colete", "Arma 1", "Arma 2", "Pistola", "Faca", "Radio", "Mochila" };

            for (int i = 0; i < Math.Min(EquipmentSlotCount, cells.Length); i++)
            {
                var cell = cells[i];
                var equipSlot = slots[i];
                try
                {
                    new ContainerElement(new PointF(cell.X, cell.Y), new SizeF(cellSize, cellSize), theme.Slot).Draw();
                    if (_equipmentCursor == i)
                        new ContainerElement(new PointF(cell.X, cell.Y), new SizeF(cellSize, cellSize), theme.Selection).Draw();

                    new TextElement(slotLabels[i],
                        new PointF(cell.X + 5f * scale, cell.Y + 4f * scale),
                        0.16f * scale, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true).Draw();

                    if (equipSlot.IsEmpty)
                    {
                        new TextElement("VAZIO",
                            new PointF(cell.X + cell.Width / 2f, cell.Y + cell.Height / 2f),
                            0.16f * scale, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Center, false, true).Draw();
                        continue;
                    }

                    float iconSize = Math.Min(cell.Width - 12f * scale, cell.Height * 0.42f);
                    var icon = ItemIcons.Resolve(equipSlot.ItemId);
                    if (icon != null && iconSize > 0f)
                    {
                        _icons.Draw(icon,
                            cell.X + (cell.Width - iconSize) / 2f,
                            cell.Y + (cell.Height - iconSize) / 2f - 3f * scale,
                            iconSize, Color.FromArgb(255, 255, 255, 255));
                    }

                    new TextElement(InventoryLabels.Short(InventoryLabels.DisplayName(equipSlot.ItemId), 10),
                        new PointF(cell.X + cell.Width / 2f, cell.Y + cell.Height - 17f * scale),
                        0.15f * scale, theme.Text, GTA.UI.Font.ChaletLondon, Alignment.Center, false, true).Draw();
                }
                catch { }
            }
        }

        private void DrawCraft()
        {
            var survival = Survival();
            var theme = _theme;
            float s = theme.Scale;
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, s);

            int craftPages = Math.Max(1, _craftView.PageCount(_basicRecipes.Count));
            MenuChrome.DrawPanel(theme, panel, "FABRICAR", $"Pag {_craftView.Page + 1}/{craftPages}", "Setas navega | PgUp/PgDn pagina | Enter fabrica | C mochila");

            if (_basicRecipes.Count == 0)
            {
                DrawLine("Sem receitas basicas", panel.X + panel.Width / 2f, panel.Y + 64f * s, 0.25f * s, theme.Muted);
                return;
            }

            float gap = 15f * s;
            float ox = panel.X + 25f * s;
            float oy = panel.Y + 64f * s;
            float availW = panel.Width - 50f * s;
            float availH = panel.Height - 64f * s - 44f * s;
            float detailReserve = 6f * 22f * s;
            float slotSize = MenuGeometry.FitSlot(availW, availH - detailReserve, _gridCols, CraftGridRows, gap);
            if (slotSize <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, _gridCols, CraftGridRows, slotSize, gap);
            int start = _craftView.Page * _craftView.PageSize;
            int visible = Math.Min(_craftView.PageSize, _basicRecipes.Count - start);
            if (visible < 0) visible = 0;

            SlotGrid.Draw(theme, cells, _craftView.Cursor);

            var counts = survival != null ? survival.Inventory.Counts : null;
            float craftIcon = slotSize - 54f * s;
            for (int i = 0; i < visible; i++)
            {
                var recipe = _basicRecipes[start + i];
                var cell = cells[i];
                bool selected = i == _craftView.Cursor;
                bool can = CraftingPolicy.CanCraft(counts, recipe, CraftDiscount());
                var nameColor = selected || can ? theme.Text : theme.Muted;
                if (craftIcon > 0)
                {
                    var icon = ItemIcons.Resolve(recipe.Result);
                    if (icon != null)
                    {
                        _icons.Draw(icon,
                            cell.X + (slotSize - craftIcon) / 2f, cell.Y + 6f * s,
                            craftIcon, Color.FromArgb(255, 255, 255, 255));
                    }
                }

                try
                {
                    var name = new TextElement(
                        ShortCell(InventoryLabels.DisplayName(recipe.Result)),
                        new PointF(cell.X + 8f * s, cell.Y + slotSize - 46f * s),
                        0.24f * s, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                    if (recipe.Count > 1)
                    {
                        var resultCount = new TextElement(
                            "x" + recipe.Count,
                            new PointF(cell.X + 8f * s, cell.Y + slotSize - 24f * s),
                            0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                        resultCount.Draw();
                    }
                }
                catch { }
            }

            DrawCraftDetail(theme, panel, oy + CraftGridRows * slotSize + (CraftGridRows - 1) * gap + 10f * s, s, counts);
        }

        private void DrawCraftDetail(MenuTheme theme, RectangleF panel, float topY, float s, IReadOnlyDictionary<string, int> counts)
        {
            int selected = _craftView.SelectedIndex(_basicRecipes.Count);
            if (selected < 0 || selected >= _basicRecipes.Count) return;
            var recipe = _basicRecipes[selected];
            var parts = CraftingPolicy.IngredientStatus(counts, recipe);

            float lineH = 20f * s;
            float maxY = panel.Y + panel.Height - 44f * s;
            float y = topY;

            bool allOk = parts.Count > 0;
            foreach (var p in parts) allOk &= p.Ok;
            var statusColor = allOk ? theme.Accent : theme.Danger;
            try
            {
                var status = new TextElement(
                    allOk ? "FABRICAVEL (Enter)" : "FALTA MATERIAL",
                    new PointF(panel.X + 25f * s, y),
                    0.24f * s, statusColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                status.Draw();
            }
            catch { }
            y += lineH;

            foreach (var p in parts)
            {
                if (y + lineH > maxY) break;
                var color = p.Ok ? theme.Accent : theme.Danger;
                try
                {
                    var line = new TextElement(
                        $"{ShortCell(InventoryLabels.DisplayName(p.Id))} {p.Have}/{p.Need}",
                        new PointF(panel.X + 25f * s, y),
                        0.22f * s, color, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    line.Draw();
                }
                catch { }
                y += lineH;
            }
        }

        private void DrawSkills()
        {
            var progression = ProgressionSystem();
            var theme = _theme;
            float s = theme.Scale;
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, s);

            var state = progression != null ? progression.State : null;
            var config = progression != null ? progression.Config : null;
            int free = state != null ? state.FreePoints : 0;
            int level = state != null ? state.Level : 1;
            MenuChrome.DrawPanel(theme, panel, "SKILLS", $"Nv {level} | Pts livres: {free} (+Enter)", "Setas navega | Enter +1 ponto | C aba | I fecha");

            if (progression == null) return;

            float gap = 15f * s;
            float ox = panel.X + 25f * s;
            float oy = panel.Y + 64f * s;
            float availW = panel.Width - 50f * s;
            float availH = panel.Height - 64f * s - 44f * s;
            float slot = MenuGeometry.FitSlot(availW, availH - 4f * 4f * s, SkillCols, SkillRows, gap);
            if (slot <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, SkillCols, SkillRows, slot, gap);
            SlotGrid.Draw(theme, cells, _skillCursor);

            for (int i = 0; i < 6; i++)
            {
                var skill = (Progression.SkillId)i;
                int pts = 0;
                if (state != null) state.Skills.TryGetValue(skill.ToString(), out pts);
                int max = config != null ? config.SkillMax : 10;
                bool selected = i == _skillCursor;
                bool maxed = pts >= max;
                var cell = cells[i];
                var nameColor = theme.Text;
                float skillIcon = slot - 54f * s;
                if (skillIcon > 0)
                {
                    var icon = Progression.SkillLabels.IconFile(skill);
                    if (icon != null)
                    {
                        _icons.Draw(icon,
                            cell.X + (slot - skillIcon) / 2f, cell.Y + 6f * s,
                            skillIcon, Color.FromArgb(255, 255, 255, 255));
                    }
                }

                try
                {
                    var name = new TextElement(
                        ShortCell(Progression.SkillLabels.DisplayName(skill)),
                        new PointF(cell.X + 8f * s, cell.Y + slot - 46f * s),
                        0.24f * s, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                    var sub = new TextElement(
                        $"{pts}/{max}" + (maxed ? " MAX" : string.Empty),
                        new PointF(cell.X + 8f * s, cell.Y + slot - 24f * s),
                        0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    sub.Draw();
                }
                catch { }
            }

            var sel = (Progression.SkillId)_skillCursor;
            int selPts = 0;
            if (state != null) state.Skills.TryGetValue(sel.ToString(), out selPts);
            int selMax = config != null ? config.SkillMax : 10;
            double bonus = progression.SkillBonus(sel);
            float dy = oy + SkillRows * slot + (SkillRows - 1) * gap + 10f * s;
            try
            {
                var effect = new TextElement(
                    Progression.SkillLabels.Effect(sel),
                    new PointF(panel.X + 25f * s, dy),
                    0.22f * s, theme.Text, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                effect.Draw();
                var info = new TextElement(
                    $"Bonus atual: +{bonus:P0} | Custo: 1 pt" + (selPts >= selMax ? " (MAX)" : free <= 0 ? " (sem pontos)" : string.Empty),
                    new PointF(panel.X + 25f * s, dy + 22f * s),
                    0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                info.Draw();
            }
            catch { }

            DrawRankStrip(theme, panel, dy + 44f * s, s, progression);
        }

        private void DrawRankStrip(MenuTheme theme, RectangleF panel, float topY, float s, Progression.ProgressionManager progression)
        {
            if (string.IsNullOrEmpty(_rankDir) || progression == null) return;
            var prog = Progression.ProgressionPolicy.GetLevelProgress(progression.State, progression.Config);

            float icon = 40f * s;
            float gap = 10f * s;
            float barW = panel.Width - 50f * s - 2f * icon - 2f * gap;
            if (barW <= 0) return;
            float ix = panel.X + 25f * s;
            float bx = ix + icon + gap;

            try
            {
                string cur = System.IO.Path.Combine(_rankDir, "rank_" + prog.Level + ".png");
                if (System.IO.File.Exists(cur))
                {
                    var curIcon = new CustomSprite(cur, new SizeF(icon, icon), new PointF(ix, topY), Color.FromArgb(255, 255, 255, 255));
                    curIcon.Draw();
                }

                string next = System.IO.Path.Combine(_rankDir, "rank_" + (prog.Level + 1) + ".png");
                if (System.IO.File.Exists(next))
                {
                    var nextIcon = new CustomSprite(next, new SizeF(icon, icon), new PointF(bx + barW + gap, topY), Color.FromArgb(160, 255, 255, 255));
                    nextIcon.Draw();
                }

                float barH = 14f * s;
                float barY = topY + (icon - barH) / 2f;
                new ContainerElement(new PointF(bx, barY), new SizeF(barW, barH), theme.Slot).Draw();
                float fillW = barW * (float)prog.Fraction;
                if (fillW > 0.5f)
                {
                    new ContainerElement(new PointF(bx, barY), new SizeF(fillW, barH), theme.Accent).Draw();
                }

                var label = new TextElement(
                    $"Nv {prog.Level} - {prog.Into}/{prog.Needed} XP",
                    new PointF(bx + barW / 2f, barY),
                    0.22f * s, theme.Text, GTA.UI.Font.ChaletLondon, Alignment.Center, false, true);
                label.Draw();
            }
            catch { }
        }

        private void DrawAchievements()
        {
            var progression = ProgressionSystem();
            var theme = _theme;
            float s = theme.Scale;
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, s);

            var defs = Progression.AchievementDefs.All;
            int unlocked = 0;
            if (progression != null)
            {
                foreach (var d in defs)
                {
                    if (progression.State.Achievements.ContainsKey(d.Id)) unlocked++;
                }
            }

            int pages = Math.Max(1, _achView.PageCount(defs.Length));
            MenuChrome.DrawPanel(theme, panel, "CONQUISTAS", $"{unlocked}/{defs.Length}", "Setas navega | PgUp/PgDn pagina | C aba | I fecha");

            float gap = 15f * s;
            float ox = panel.X + 25f * s;
            float oy = panel.Y + 64f * s;
            float availW = panel.Width - 50f * s;
            float availH = panel.Height - 64f * s - 44f * s;
            float slot = MenuGeometry.FitSlot(availW, availH - 4f * 22f * s, AchCols, AchRows, gap);
            if (slot <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, AchCols, AchRows, slot, gap);
            int start = _achView.Page * _achView.PageSize;
            int visible = Math.Min(_achView.PageSize, defs.Length - start);
            if (visible < 0) visible = 0;

            SlotGrid.Draw(theme, cells, _achView.Cursor);

            float achIcon = slot - 54f * s;
            for (int i = 0; i < visible; i++)
            {
                var def = defs[start + i];
                var cell = cells[i];
                bool done = progression != null && progression.State.Achievements.ContainsKey(def.Id);
                bool selected = i == _achView.Cursor;
                var nameColor = selected || done ? theme.Text : theme.Muted;
                if (achIcon > 0 && !string.IsNullOrEmpty(def.Icon))
                {
                    _icons.Draw(def.Icon,
                        cell.X + (slot - achIcon) / 2f, cell.Y + 6f * s,
                        achIcon, Color.FromArgb(255, 255, 255, 255));
                }

                try
                {
                    var name = new TextElement(
                        (done ? "[x] " : "[ ] ") + ShortCell(def.Name),
                        new PointF(cell.X + 8f * s, cell.Y + slot - 46f * s),
                        0.22f * s, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                }
                catch { }
            }

            int selIndex = _achView.SelectedIndex(defs.Length);
            if (selIndex < 0 || selIndex >= defs.Length) return;
            var sel = defs[selIndex];
            bool selDone = progression != null && progression.State.Achievements.ContainsKey(sel.Id);
            var progress = Progression.AchievementProgressPolicy.Get(
                sel.Id,
                progression?.State,
                CurrentFollowerCount(),
                CurrentShelterLevel());
            float dy = oy + AchRows * slot + (AchRows - 1) * gap + 10f * s;
            try
            {
                var desc = new TextElement(
                    sel.Description,
                    new PointF(panel.X + 25f * s, dy),
                    0.22f * s, theme.Text, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                desc.Draw();
                var flag = new TextElement(
                    selDone ? "DESBLOQUEADO" : "BLOQUEADO",
                    new PointF(panel.X + 25f * s, dy + 22f * s),
                    0.22f * s, selDone ? theme.Accent : theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                flag.Draw();
                var progressLabel = new TextElement(
                    $"Progresso: {progress.Current}/{progress.Target}",
                    new PointF(panel.X + 25f * s, dy + 44f * s),
                    0.20f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                progressLabel.Draw();

                float barWidth = panel.Width - 50f * s;
                float barY = dy + 66f * s;
                float barHeight = 7f * s;
                new ContainerElement(new PointF(panel.X + 25f * s, barY), new SizeF(barWidth, barHeight), theme.Slot).Draw();
                float fillWidth = barWidth * (float)progress.Fraction;
                if (fillWidth > 0.5f)
                    new ContainerElement(new PointF(panel.X + 25f * s, barY), new SizeF(fillWidth, barHeight), theme.Accent).Draw();
            }
            catch { }
        }

        private int CurrentFollowerCount()
        {
            try
            {
                if (_survivorManager == null)
                    _survivorManager = _context.Services.Resolve<Survivors.SurvivorManager>();
                return _survivorManager != null ? _survivorManager.FollowerCount : 0;
            }
            catch { return 0; }
        }

        private int CurrentShelterLevel()
        {
            try
            {
                if (_shelterManager == null)
                    _shelterManager = _context.Services.Resolve<Shelter.ShelterManager>();
                return _shelterManager != null ? _shelterManager.Level : 1;
            }
            catch { return 1; }
        }

        private static void DrawLine(string text, float cx, float topY, float textScale, Color color)
        {
            try
            {
                var txt = new TextElement(text, new PointF(cx, topY), textScale, color, GTA.UI.Font.ChaletLondon, Alignment.Center, false, true);
                txt.Draw();
            }
            catch { }
        }

        private bool ActivatePlacement(string id)
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try { if (player.IsInVehicle()) return false; } catch { }
            Shelter.ShelterManager shelter = null;
            try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
            if (shelter == null) return false;
            var p = player.Position;
            var playerPos = new Core.WorldPosition(p.X, p.Y, p.Z);
            if (id.Equals("TENT", StringComparison.OrdinalIgnoreCase))
            {
                return shelter.StartTentPlacing(player, playerPos);
            }
            if (id.Equals("WORKBENCH", StringComparison.OrdinalIgnoreCase))
            {
                return shelter.StartWorkbenchPlacing(player, playerPos);
            }
            return shelter.StartPlacing(id, player, playerPos);
        }

        private bool ActivateParkMeter()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return false;
            try { if (player.IsInVehicle()) return false; } catch { }
            World.VehicleGarage garage = null;
            try { garage = _context.Services.Resolve<World.VehicleGarage>(); } catch { }
            if (garage == null) return false;
            if (!garage.PlaceGarage()) return false;
            var survival = Survival();
            try { survival?.Inventory.Consume("PARKMETER", 1); } catch { }
            GTA.UI.Notification.Show("Parquimetro instalado!");
            return true;
        }

        private double CraftDiscount()
        {
            try
            {
                Shelter.ShelterManager shelter = null;
                try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
                if (shelter == null) return 0.0;
                return shelter.CraftDiscountRate();
            }
            catch { return 0.0; }
        }

        private SurvivalManager Survival()
        {
            try
            {
                if (_survivalManager == null) _survivalManager = _context.Services.Resolve<SurvivalManager>();
                return _survivalManager;
            }
            catch { return null; }
        }

        private InventoryManager InventoryManager()
        {
            try
            {
                if (_inventoryManager == null) _inventoryManager = _context.Services.Resolve<InventoryManager>();
                return _inventoryManager;
            }
            catch { return null; }
        }

        public void Shutdown() { }

        private string ShortCell(string name)
        {
            int max = _gridCols <= 5 ? 14 : _gridCols <= 6 ? 12 : 10;
            return InventoryLabels.Short(name, max);
        }
    }
}
