using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
using GTA;
using GTA.UI;

namespace Extinction.Loot
{
    public sealed class InventoryHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private SurvivalManager _survivalManager;
        public enum Tab
        {
            Grid = 0,
            Craft = 1,
            Skills = 2,
            Achievements = 3,
            Weapons = 4,
            Equipment = 5
        }

        private const int SkillCols = 3;
        private const int SkillRows = 2;
        private static readonly int SkillCount = Enum.GetValues(typeof(Progression.SkillId)).Length;
        private const int AchCols = 6;
        private const int AchRows = 2;

        private readonly InventoryView _gridView = new InventoryView();
        private readonly InventoryView _craftView = new InventoryView();
        private readonly InventoryView _achView = new InventoryView();
        private readonly InventoryView _weaponsView = new InventoryView();
        private readonly EquipmentSlots _equipmentSlots = new EquipmentSlots();
        private List<WeaponCell> _weapons = new List<WeaponCell>();
        private readonly Dictionary<Keys, long[]> _repeatHeld = new Dictionary<Keys, long[]>();
        private Func<Keys, bool> _keyPressed = Game.IsKeyPressed;
        private int _skillCursor;
        private int _equipmentCursor;
        private int _seenInventoryVersion = -1;
        private bool _refreshDirty = true;
        private Shelter.ShelterManager _shelterManager;
        private List<KeyValuePair<string, int>> _items = new List<KeyValuePair<string, int>>();
        private List<Recipe> _basicRecipes = new List<Recipe>();
        private MenuTheme _theme = MenuTheme.Default();
        private Tab _tab = Tab.Grid;
        private int _gridCols = 5;
        private int _gridRows = 3;
        private string _rankDir;
        private readonly ItemIconCache _icons = new ItemIconCache();

        /// <summary>Craft grid rows; the rest of the panel shows the detail area.</summary>
        private const int CraftGridRows = 2;

        public bool CraftMode => _tab == Tab.Craft;

        /// <summary>Cycles Grid -> Craft -> Skills -> Achievements -> Weapons -> Equipment.</summary>
        public void CycleTab()
        {
            if (!IsOpen) return;
            _tab = (Tab)(((int)_tab + 1) % 6);
            ResetViews();
        }

        /// <summary>Opens the inventory (if closed) directly on the given tab.</summary>
        public void OpenTab(Tab tab)
        {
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
            _weaponsView.Reset();
            _skillCursor = 0;
        }

        public InventoryHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _gridCols = Math.Max(1, Math.Min(8, cfg.GetInt("Loot", "GridCols", 5)));
            _gridRows = Math.Max(1, Math.Min(6, cfg.GetInt("Loot", "GridRows", 3)));
            _gridView.PageSize = _gridCols * _gridRows;
            _craftView.PageSize = _gridCols * CraftGridRows;
            _achView.PageSize = AchCols * AchRows;
            _weaponsView.PageSize = _gridCols * _gridRows;
            _theme = MenuTheme.FromConfig(cfg);
            _rankDir = ResolveRankDir();
            _icons.SetDirectory(ResolveItemsDir());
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
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen) return;
            RefreshIfDirty();
            if (_tab == Tab.Craft) { MoveGridVertical(_craftView, delta, _gridCols, _basicRecipes.Count); return; }
            if (_tab == Tab.Weapons) { MoveGridVertical(_weaponsView, delta, _gridCols, _weapons.Count); return; }
            if (_tab == Tab.Equipment) { _equipmentCursor = Math.Max(0, Math.Min(_equipmentSlots.Count - 1, _equipmentCursor + delta)); return; }
            if (_tab == Tab.Skills) { _skillCursor = Math.Max(0, Math.Min(SkillCount - 1, _skillCursor + delta * SkillCols)); return; }
            if (_tab == Tab.Achievements)
            {
                MoveGridVertical(_achView, delta, AchCols, Progression.AchievementDefs.All.Length);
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

        /// <summary>
        /// Horizontal moves: cursor between columns on both grid tabs.
        /// </summary>
        public void MoveCursorHorizontal(int delta)
        {
            if (!IsOpen) return;
            RefreshIfDirty();
            if (_tab == Tab.Craft)
            {
                int visible = Math.Min(_craftView.PageSize, _basicRecipes.Count - _craftView.Page * _craftView.PageSize);
                _craftView.SetCursor(GridNav.MoveHorizontal(_craftView.Cursor, delta, _gridCols, visible), _basicRecipes.Count);
                return;
            }

            if (_tab == Tab.Weapons)
            {
                int weaponsVisible = Math.Min(_weaponsView.PageSize, _weapons.Count - _weaponsView.Page * _weaponsView.PageSize);
                _weaponsView.SetCursor(GridNav.MoveHorizontal(_weaponsView.Cursor, delta, _gridCols, weaponsVisible), _weapons.Count);
                return;
            }

            if (_tab == Tab.Equipment)
            {
                _equipmentCursor = GridNav.MoveHorizontal(_equipmentCursor, delta, 1, _equipmentSlots.Count);
                return;
            }

            if (_tab == Tab.Skills)
            {
                _skillCursor = GridNav.MoveHorizontal(_skillCursor, delta, SkillCols, SkillCount);
                return;
            }

            if (_tab == Tab.Achievements)
            {
                int total = Progression.AchievementDefs.All.Length;
                int visible = Math.Min(_achView.PageSize, total - _achView.Page * _achView.PageSize);
                _achView.SetCursor(GridNav.MoveHorizontal(_achView.Cursor, delta, AchCols, visible), total);
                return;
            }

            int gridVisible = Math.Min(_gridView.PageSize, _items.Count - _gridView.Page * _gridView.PageSize);
            _gridView.SetCursor(GridNav.MoveHorizontal(_gridView.Cursor, delta, _gridCols, gridVisible), _items.Count);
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

            if (_tab == Tab.Weapons)
            {
                if (delta > 0) _weaponsView.NextPage(_weapons.Count);
                else _weaponsView.PrevPage(_weapons.Count);
                return;
            }

            if (_tab == Tab.Equipment) return; // sem paginação nos slots

            if (_tab == Tab.Achievements)
            {
                int total = Progression.AchievementDefs.All.Length;
                if (delta > 0) _achView.NextPage(total);
                else _achView.PrevPage(total);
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

            if (_tab == Tab.Weapons)
            {
                return;
            }

            if (_tab == Tab.Equipment)
            {
                var slot = _equipmentSlots.Slots[_equipmentCursor];
                if (!slot.IsEmpty)
                {
                    var itemId = slot.Unequip();
                    if (!string.IsNullOrEmpty(itemId))
                    {
                        var surv = Survival();
                        if (surv != null)
                        {
                            surv.Inventory.Add(itemId, 1);
                            Core.GameAudio.Select(_context.Configuration);
                        }
                        else
                        {
                            Core.GameAudio.Error(_context.Configuration);
                        }
                    }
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
            if (id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
            {
                var ammoUser = Survival();
                if (ammoUser != null && ammoUser.UseAmmo(id)) { Refresh(); Core.GameAudio.Select(_context.Configuration); }
                else Core.GameAudio.Error(_context.Configuration);
                return;
            }

            // Tenta equipar o item em um slot de equipamento (capacete, colete, arma, faca, rádio, mochila).
            var slotIdx = _equipmentSlots.Equip(id);
            if (slotIdx >= 0)
            {
                var surv = Survival();
                if (surv != null && surv.Inventory.Consume(id, 1))
                {
                    Core.GameAudio.Select(_context.Configuration);
                    Refresh();
                    return;
                }
                // Se não conseguiu remover do inventário, desequipa de volta.
                _equipmentSlots.Unequip(slotIdx);
            }

            if (!InventoryLabels.IsUsable(id)) return;
            var survival = Survival();
            if (survival == null) return;
            long nowMs = Environment.TickCount;
            switch (id.ToUpperInvariant())
            {
                case "CANNEDFOOD": survival.TryEat(); break;
                case "WATERBOTTLE": survival.TryDrink(); break;
                case "BANDAGE": survival.UseBandage(nowMs); break;
                case "ANTIBIOTIC": survival.UseAntibiotic(nowMs); break;
                case "MORPHINE": survival.UseMorphine(); break;
                case "MEDKIT": survival.UseMedkit(); break;
                case "SUPPRESSOR": survival.ApplySuppressor(); break;
                case "VEST": survival.UseVest(); break;
                case "SALINEBAG": survival.UseSalineBag(); break;
                case "IRONTABLETS": survival.UseIron(); break;
                case "BACKPACK": survival.UseBackpack(); break;
                case "DIRTYWATER": survival.TryDrinkDirty(); break;
                case "EMPTYBOTTLE": survival.TryFillBottle(); break;
                case "IVSALINEBAG": survival.UseIVSalineBag(); break;
                case "MULTIVITAMIN": survival.UseMultivitamin(); break;
                case "RAWMEAT": survival.TryEatRaw(); break;
                case "COOKEDMEAT": survival.TryEatCooked(); break;
                case "PIPEBOMB": survival.UsePipeBomb(); break;
            }
            Refresh();
            _gridView.Clamp(_items.Count);
            if (_items.Count == 0) Close();
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) { Close(); return; }
            RefreshIfDirty();
            PollRepeat(Environment.TickCount);
            if (_tab == Tab.Grid) DrawGrid();
            else if (_tab == Tab.Craft) DrawCraft();
            else if (_tab == Tab.Skills) DrawSkills();
            else if (_tab == Tab.Weapons) DrawWeapons();
            else if (_tab == Tab.Equipment) DrawEquipment();
            else DrawAchievements();
        }

        /// <summary>
        /// Auto-repeat for held arrows (400ms delay, 90ms cadence).
        /// KeyUp single steps are guarded by TryConsumeRepeat.
        /// </summary>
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

        /// <summary>
        /// Consumes a fired repeat so the KeyUp handler skips its single
        /// step (avoids a double move on release). Returns true when consumed.
        /// </summary>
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
            _seenInventoryVersion = survival != null ? survival.Inventory.Version : -1;
            _items.Clear();
            if (survival != null)
            {
                var sorted = new List<KeyValuePair<string, int>>(survival.Inventory.Counts);
                sorted.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
                _items.AddRange(sorted);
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
            RefreshWeapons();
        }

        /// <summary>Snapshots owned ped weapons (once per refresh, never per frame).</summary>
        private void RefreshWeapons()
        {
            _weapons.Clear();
            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists()) return;
                _weapons.AddRange(WeaponCells.Build(id => OwnsWeapon(player, id)));
            }
            catch { }
            _weaponsView.Clamp(_weapons.Count);
        }

        private static bool OwnsWeapon(Ped ped, string id)
        {
            try
            {
                if (ped == null || !ped.Exists()) return false;
                GTA.WeaponHash hash;
                if (!System.Enum.TryParse<WeaponHash>(Core.WeaponNames.Normalize(id), true, out hash)) return false;
                return GTA.Native.Function.Call<bool>(GTA.Native.Hash.HAS_PED_GOT_WEAPON, ped, (uint)hash, false);
            }
            catch { return false; }
        }

        private void RefreshIfDirty()
        {
            var survival = Survival();
            int version = survival != null ? survival.Inventory.Version : -1;
            if (_refreshDirty || version != _seenInventoryVersion) Refresh();
            else { _gridView.Clamp(_items.Count); _craftView.Clamp(_basicRecipes.Count); }
        }

        private void DrawGrid()
        {
            var theme = _theme;
            float s = theme.Scale;
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, s);

            var survival = Survival();
            double totalKg = survival != null ? InventoryWeight.TotalKg(survival.Inventory.Counts) : 0.0;
            int bonus = survival != null ? survival.BackpackBonus : 0;
            double capKg = InventoryWeight.CapacityKg(bonus);
            double frac = InventoryWeight.Fraction(totalKg, capKg);

            int pages = Math.Max(1, _gridView.PageCount(_items.Count));
            string subtitle = $"PESO: {totalKg:F1} / {capKg:F1} kg";
            string footer = _items.Count == 0
                ? "Vazia | C troca aba"
                : $"Pag {_gridView.Page + 1}/{pages} | Setas navega | PgUp/PgDn pagina | Enter usa | C troca aba";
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

            float gap = 15f * s;
            float ox = panel.X + 25f * s;
            float oy = panel.Y + 64f * s;
            float availW = panel.Width - 50f * s;
            float availH = panel.Height - 64f * s - 44f * s;
            float slot = MenuGeometry.FitSlot(availW, availH, _gridCols, _gridRows, gap);
            if (slot <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, _gridCols, _gridRows, slot, gap);
            int start = _gridView.Page * _gridView.PageSize;
            int visible = Math.Min(_gridView.PageSize, _items.Count - start);
            if (visible < 0) visible = 0;

            SlotGrid.Draw(theme, cells, visible > 0 ? _gridView.Cursor : -1);

            if (_items.Count == 0)
            {
                DrawLine("Vazia - saqueie com E", panel.X + panel.Width / 2f, oy + 20f * s, 0.25f * s, theme.Muted);
                return;
            }

            float nameScale = 0.24f * s * (_gridCols > 5 ? 5f / _gridCols : 1f);
            float iconSize = slot - 54f * s;
            for (int i = 0; i < visible; i++)
            {
                var kv = _items[start + i];
                var cell = cells[i];
                bool selected = i == _gridView.Cursor;
                var nameColor = theme.Text;
                if (iconSize > 0)
                {
                    var icon = ItemIcons.Resolve(kv.Key);
                    if (icon != null)
                    {
                        _icons.Draw(icon,
                            cell.X + (slot - iconSize) / 2f, cell.Y + 6f * s,
                            iconSize, Color.FromArgb(255, 255, 255, 255));
                    }
                }

                try
                {
                    var name = new TextElement(
                        ShortCell(InventoryLabels.DisplayName(kv.Key)),
                        new PointF(cell.X + 8f * s, cell.Y + slot - 46f * s),
                        nameScale, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                    var count = new TextElement(
                        "x" + kv.Value,
                        new PointF(cell.X + 8f * s, cell.Y + slot - 24f * s),
                        0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    count.Draw();
                }
                catch { }
            }
        }

        private string ShortCell(string name)
        {
            int max = _gridCols <= 5 ? 14 : _gridCols <= 6 ? 12 : 10;
            return InventoryLabels.Short(name, max);
        }

        private void DrawWeapons()
        {
            var theme = _theme;
            float s = theme.Scale;
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, s);

            int pages = Math.Max(1, _weaponsView.PageCount(_weapons.Count));
            string subtitle = _weapons.Count == 1 ? "1 arma" : $"{_weapons.Count} armas";
            string footer = _weapons.Count == 0
                ? "Vazia | C troca aba"
                : $"Pag {_weaponsView.Page + 1}/{pages} | Setas navega | PgUp/PgDn pagina | C troca aba";
            MenuChrome.DrawPanel(theme, panel, "ARMAS", subtitle, footer);

            float gap = 15f * s;
            float ox = panel.X + 25f * s;
            float oy = panel.Y + 64f * s;
            float availW = panel.Width - 50f * s;
            float availH = panel.Height - 64f * s - 44f * s;
            float slot = MenuGeometry.FitSlot(availW, availH, _gridCols, _gridRows, gap);
            if (slot <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, _gridCols, _gridRows, slot, gap);
            int start = _weaponsView.Page * _weaponsView.PageSize;
            int visible = Math.Min(_weaponsView.PageSize, _weapons.Count - start);
            if (visible < 0) visible = 0;

            SlotGrid.Draw(theme, cells, visible > 0 ? _weaponsView.Cursor : -1);

            if (_weapons.Count == 0)
            {
                DrawLine("Mãos vazias - saqueie armas com E", panel.X + panel.Width / 2f, oy + 20f * s, 0.25f * s, theme.Muted);
                return;
            }

            float nameScale = 0.24f * s * (_gridCols > 5 ? 5f / _gridCols : 1f);
            float iconSize = slot - 54f * s;
            for (int i = 0; i < visible; i++)
            {
                var cell = _weapons[start + i];
                var box = cells[i];
                bool selected = i == _weaponsView.Cursor;
                var nameColor = theme.Text;
                if (iconSize > 0 && !string.IsNullOrEmpty(cell.Icon))
                {
                    _icons.Draw(cell.Icon,
                        box.X + (slot - iconSize) / 2f, box.Y + 6f * s,
                        iconSize, Color.FromArgb(255, 255, 255, 255));
                }

                try
                {
                    var name = new TextElement(
                        ShortCell(cell.Label),
                        new PointF(box.X + 8f * s, box.Y + slot - 46f * s),
                        nameScale, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                }
                catch { }
            }
        }

        private void DrawEquipment()
        {
            var theme = _theme;
            float s = theme.Scale;
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, s);

            var survEquip = Survival();
            double weightKg = survEquip != null ? InventoryWeight.TotalKg(survEquip.Inventory.Counts) : 0.0;
            double capKg = survEquip != null ? InventoryWeight.CapacityKg(survEquip.BackpackBonus) : 0.0;
            int equipped = _equipmentSlots.EquippedCount;
            MenuChrome.DrawPanel(theme, panel, "EQUIPAMENTO", $"{equipped}/8 slots | PESO: {weightKg:F1}/{capKg:F1} kg",
                "Setas navega | Enter desequipa | C troca aba | I fecha");

            float gap = 15f * s;
            float ox = panel.X + 25f * s;
            float oy = panel.Y + 64f * s;
            float availW = panel.Width - 50f * s;
            float availH = panel.Height - 64f * s - 44f * s;
            float cellSize = MenuGeometry.FitSlot(availW, availH, 4, 2, gap);
            if (cellSize <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, 4, 2, cellSize, gap);
            string[] slotLabels = { "Capacete", "Colete", "Arma 1", "Arma 2", "Pistola", "Faca", "Radio", "Mochila" };

            for (int i = 0; i < _equipmentSlots.Count; i++)
            {
                var eqSlot = _equipmentSlots.Slots[i];
                var cell = cells[i];
                bool selected = i == _equipmentCursor;
                var nameColor = selected ? theme.AccentText : theme.Text;

                // Desenha o slot (caixa vazia ou com item)
                try
                {
                    new ContainerElement(new PointF(cell.X, cell.Y), new SizeF(cellSize, cellSize), theme.Slot).Draw();
                    if (selected)
                        new ContainerElement(new PointF(cell.X, cell.Y), new SizeF(cellSize, cellSize), theme.Selection).Draw();
                }
                catch { }

                // Nome do slot
                try
                {
                    var name = new TextElement(
                        slotLabels[i],
                        new PointF(cell.X + 8f * s, cell.Y + 10f * s),
                        0.24f * s, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                }
                catch { }

                // Item equipado ou vazio
                if (!eqSlot.IsEmpty)
                {
                    try
                    {
                        var itemName = InventoryLabels.DisplayName(eqSlot.ItemId);
                        var itemText = new TextElement(
                            itemName,
                            new PointF(cell.X + 8f * s, cell.Y + cellSize - 30f * s),
                            0.22f * s, theme.Text, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                        itemText.Draw();

                        var icon = ItemIcons.Resolve(eqSlot.ItemId);
                        if (icon != null)
                        {
                            float iconSize = cellSize - 54f * s;
                            if (iconSize > 0)
                                _icons.Draw(icon,
                                    cell.X + (cellSize - iconSize) / 2f, cell.Y + 36f * s,
                                    iconSize, Color.FromArgb(255, 255, 255, 255));
                        }
                    }
                    catch { }
                }
                else
                {
                    try
                    {
                        var emptyText = new TextElement(
                            "-",
                            new PointF(cell.X + cellSize / 2f, cell.Y + cellSize / 2f - 6f * s),
                            0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Center, false, true);
                        emptyText.Draw();
                    }
                    catch { }
                }
            }

            float infoY = oy + 2 * cellSize + 10f * s;
            try
            {
                var hint = new TextElement(
                    "Equipe itens da mochila (Enter). Desequipe aqui para devolver à mochila.",
                    new PointF(panel.X + 25f * s, infoY),
                    0.2f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                hint.Draw();
            }
            catch { }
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
            float slot = MenuGeometry.FitSlot(availW, availH - detailReserve, _gridCols, CraftGridRows, gap);
            if (slot <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, _gridCols, CraftGridRows, slot, gap);
            int start = _craftView.Page * _craftView.PageSize;
            int visible = Math.Min(_craftView.PageSize, _basicRecipes.Count - start);
            if (visible < 0) visible = 0;

            SlotGrid.Draw(theme, cells, _craftView.Cursor);

            var counts = survival != null ? survival.Inventory.Counts : null;
            float craftIcon = slot - 54f * s;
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
                            cell.X + (slot - craftIcon) / 2f, cell.Y + 6f * s,
                            craftIcon, Color.FromArgb(255, 255, 255, 255));
                    }
                }

                try
                {
                    var name = new TextElement(
                        ShortCell(InventoryLabels.DisplayName(recipe.Result)),
                        new PointF(cell.X + 8f * s, cell.Y + slot - 46f * s),
                        0.24f * s, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                    if (recipe.Count > 1)
                    {
                        var resultCount = new TextElement(
                            "x" + recipe.Count,
                            new PointF(cell.X + 8f * s, cell.Y + slot - 24f * s),
                            0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                        resultCount.Draw();
                    }
                }
                catch { }
            }

            DrawCraftDetail(theme, panel, oy + CraftGridRows * slot + (CraftGridRows - 1) * gap + 10f * s, s, counts);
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
            float slot = MenuGeometry.FitSlot(availW, availH - 4f * 22f * s, SkillCols, SkillRows, gap);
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
            float slot = MenuGeometry.FitSlot(availW, availH - 3f * 22f * s, AchCols, AchRows, gap);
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
            }
            catch { }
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

        public void Shutdown() { }
    }
}
