using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Survival;
using Extinction.UI;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.Shelter
{
    public sealed class ShelterHud : IGameSystem, IFrequencyTickable
    {
        private enum PanelMode
        {
            Main = 0,
            Chest = 1,
            Workbench = 2
        }

        private readonly GameContext _context;
        private ShelterManager _shelterManager;
        private SurvivalManager _survivalManager;
        private MenuTheme _theme = MenuTheme.Default();
        private readonly ItemIconCache _icons = new ItemIconCache();
        private PanelMode _mode = PanelMode.Main;
        private int _cursor;
        private readonly List<ChestRow> _chestRows = new List<ChestRow>();
        private readonly List<ChestRow> _stashRows = new List<ChestRow>();
        private int _leftPage;
        private int _rightPage;
        private const int ChestCols = 2;
        private const int ChestGridRows = 3;
        private const int ChestPageSize = ChestCols * ChestGridRows;
        private readonly ChestView _chestView = new ChestView();
        private readonly InventoryView _wbView = new InventoryView { PageSize = 10 };
        private int _wbCols = 5;
        private bool _chestDirty = true;
        private int _seenChestInvVersion = -1;
        private int _seenStorageVersion = -1;

        /// <summary>Craft-grid rows; the rest of the panel shows the detail area.</summary>
        private const int WbGridRows = 2;

        private const int MainCols = 3;
        private const int MainRows = 2;

        private static readonly string[] MainIcons =
        {
            "shelter_sleep.png",
            "shelter_chest.png",
            "workbench.png",
            "shelter_upgrade.png",
            "tent.png"
        };

        public void CycleChestQty()
        {
            if (!IsOpen || _mode != PanelMode.Chest) return;
            _chestView.CycleQty();
        }

        public void SwitchChestFocus()
        {
            if (!IsOpen || _mode != PanelMode.Chest) return;
            RefreshChest();
            _chestView.SwitchFocus();
        }

        public void PageLeftRight(int delta)
        {
            if (!IsOpen) return;
            if (_mode == PanelMode.Chest) SwitchChestFocus();
            else ChangePage(delta);
        }

        /// <summary>
        /// Horizontal moves: cursor between columns on the workbench grid,
        /// focus/page elsewhere.
        /// </summary>
        public void HandleLeftRight(int delta)
        {
            if (!IsOpen) return;
            if (_mode == PanelMode.Workbench)
            {
                var shelter = Shelter();
                if (shelter == null) return;
                int visible = Math.Min(_wbView.PageSize, shelter.Recipes.Count - _wbView.Page * _wbView.PageSize);
                _wbView.SetCursor(GridNav.MoveHorizontal(_wbView.Cursor, delta, _wbCols, visible), shelter.Recipes.Count);
                return;
            }

            if (_mode == PanelMode.Main)
            {
                _cursor = GridNav.MoveHorizontal(_cursor, delta, MainCols, 5);
                return;
            }

            if (_mode == PanelMode.Chest)
            {
                MoveChestHorizontal(delta);
                return;
            }

            PageLeftRight(delta);
        }

        /// <summary>
        /// Chest horizontal moves: walks the row inside the focused side and
        /// crosses to the other side at the edge, keeping the same row.
        /// </summary>
        private void MoveChestHorizontal(int delta)
        {
            RefreshChest();
            bool right = _chestView.RightFocus;
            int count = right ? _stashRows.Count : _chestRows.Count;
            if (count <= 0) return;
            int cursor = right ? _chestView.RightCursor : _chestView.LeftCursor;
            int page = GridNav.PageFor(cursor, count, ChestPageSize);
            if (right) _rightPage = page; else _leftPage = page;
            int rel = cursor - page * ChestPageSize;
            int visible = Math.Min(ChestPageSize, count - page * ChestPageSize);
            int moved = GridNav.MoveHorizontal(rel, delta, ChestCols, visible);
            if (moved != rel)
            {
                _chestView.Move(page * ChestPageSize + moved - cursor, _chestRows.Count, _stashRows.Count);
                return;
            }

            int otherCount = right ? _chestRows.Count : _stashRows.Count;
            if (otherCount <= 0) return;
            int otherPage = GridNav.PageFor(right ? _chestView.LeftCursor : _chestView.RightCursor, otherCount, ChestPageSize);
            if (right) _leftPage = otherPage; else _rightPage = otherPage;
            int otherVisible = Math.Min(ChestPageSize, otherCount - otherPage * ChestPageSize);
            int row = rel / ChestCols;
            int entryCol = delta > 0 ? 0 : ChestCols - 1;
            int targetRel = Math.Min(row * ChestCols + entryCol, Math.Max(0, otherVisible - 1));
            _chestView.SwitchFocus();
            int otherCursor = right ? _chestView.LeftCursor : _chestView.RightCursor;
            _chestView.Move(otherPage * ChestPageSize + targetRel - otherCursor, _chestRows.Count, _stashRows.Count);
        }

        public ShelterHud(GameContext context) { _context = context; }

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

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);
            _wbCols = Math.Max(1, Math.Min(8, cfg.GetInt("Loot", "GridCols", 5)));
            _wbView.PageSize = _wbCols * WbGridRows;
            _icons.SetDirectory(ResolveItemsDir());
            _icons.InvalidFile += file => Logger.Warning("Bad HUD icon ignored: {0}.", file);
            Logger.Info("Shelter HUD initialized (workbench grid={0}x{1}).", _wbCols, WbGridRows);
        }

        public void Open()
        {
            CloseOtherMenus();
            IsOpen = true;
            _mode = PanelMode.Main;
            _cursor = 0;
            _chestDirty = true;
            Core.GameAudio.Select(_context.Configuration);
        }

        public void OpenWorkbench()
        {
            CloseOtherMenus();
            IsOpen = true;
            _mode = PanelMode.Workbench;
            _cursor = 0;
            _wbView.Reset();
            _chestDirty = true;
            Core.GameAudio.Select(_context.Configuration);
        }

        public void OpenChest()
        {
            CloseOtherMenus();
            IsOpen = true;
            _mode = PanelMode.Chest;
            _cursor = 0;
            _chestView.Reset();
            _leftPage = 0;
            _rightPage = 0;
            _chestDirty = true;
            Core.GameAudio.Select(_context.Configuration);
        }

        private void CloseOtherMenus()
        {
            try { var m = _context.Services.Resolve<Loot.InventoryHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Survivors.TraderHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Debug.SystemMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Debug.DebugMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen) return;
            var shelter = Shelter();
            if (_mode == PanelMode.Workbench && shelter != null)
            {
                var mv = GridNav.MoveVertical(_wbView.Cursor, _wbView.Page, Math.Sign(delta), _wbCols, shelter.Recipes.Count, _wbView.PageSize);
                _wbView.SetPage(mv.Page, shelter.Recipes.Count);
                _wbView.SetCursor(mv.Cursor, shelter.Recipes.Count);
                return;
            }
            if (_mode == PanelMode.Chest)
            {
                RefreshChest();
                bool right = _chestView.RightFocus;
                int sideCount = right ? _stashRows.Count : _chestRows.Count;
                if (sideCount <= 0) return;
                int page = right ? _rightPage : _leftPage;
                int cursor = right ? _chestView.RightCursor : _chestView.LeftCursor;
                int rel = cursor - page * ChestPageSize;
                var mv = GridNav.MoveVertical(rel, page, Math.Sign(delta), ChestCols, sideCount, ChestPageSize);
                if (right) _rightPage = mv.Page; else _leftPage = mv.Page;
                int targetAbs = mv.Page * ChestPageSize + mv.Cursor;
                _chestView.Move(targetAbs - cursor, _chestRows.Count, _stashRows.Count);
                return;
            }
            int count = RowCount();
            if (count <= 0) return;
            _cursor = Math.Max(0, Math.Min(count - 1, _cursor + delta * MainCols));
        }

        public void ChangePage(int delta)
        {
            if (!IsOpen) return;
            if (_mode == PanelMode.Workbench)
            {
                var shelter = Shelter();
                if (shelter == null) return;
                if (delta > 0) _wbView.NextPage(shelter.Recipes.Count);
                else _wbView.PrevPage(shelter.Recipes.Count);
            }
        }

        public void Select()
        {
            if (!IsOpen) return;
            var shelter = Shelter();
            if (shelter == null || !shelter.HasShelter) { Close(); return; }
            if (_mode == PanelMode.Main)
            {
                switch (_cursor)
                {
                    case 0: shelter.Sleep(); break;
                    case 1: _mode = PanelMode.Chest; _cursor = 0; _chestView.Reset(); _leftPage = 0; _rightPage = 0; break;
                    case 2: _mode = PanelMode.Workbench; _cursor = 0; _wbView.Reset(); break;
                    case 3:
                        if (shelter.IsAtOutpost) Notify.Show("Melhore apenas na base principal!");
                        else shelter.Upgrade();
                        break;
                    case 4: if (shelter.PickupCurrentShelter()) Close(); break;
                }
                return;
            }
            if (_mode == PanelMode.Chest)
            {
                RefreshChest();
                int qty = _chestView.Quantity;
                if (_chestView.RightFocus)
                {
                    if (_chestView.RightCursor < 0 || _chestView.RightCursor >= _stashRows.Count) return;
                    shelter.Withdraw(_stashRows[_chestView.RightCursor].Id, qty);
                }
                else
                {
                    if (_chestView.LeftCursor < 0 || _chestView.LeftCursor >= _chestRows.Count) return;
                    shelter.Deposit(_chestRows[_chestView.LeftCursor].Id, qty);
                }
                RefreshChest();
                if (_chestView.RightFocus) _rightPage = GridNav.PageFor(_chestView.RightCursor, _stashRows.Count, ChestPageSize);
                else _leftPage = GridNav.PageFor(_chestView.LeftCursor, _chestRows.Count, ChestPageSize);
                return;
            }
            if (_mode == PanelMode.Workbench)
            {
                int index = _wbView.SelectedIndex(shelter.Recipes.Count);
                if (index < 0) return;
                shelter.Craft(shelter.Recipes[index].Name);
            }
        }

        public void Tick()
        {
            var shelter = Shelter();
            if (shelter != null && shelter.IsPlacing)
            {
                DrawPlacementHint();
                return;
            }
            if (!IsOpen) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) { Close(); return; }
            Draw();
        }

        private static void DrawPlacementHint()
        {
            DrawLine("Setas movem | Z/X gira | PgUp/PgDn altura (Shift fino) | R traz p/ frente | Enter confirma | E recolhe | Backspace cancela",
                640f, 600f, 0.26f, Color.FromArgb(255, 240, 240, 240));
        }

        private int RowCount()
        {
            var shelter = Shelter();
            if (shelter == null) return 0;
            if (_mode == PanelMode.Main) return 5;
            _wbView.Clamp(shelter.Recipes.Count);
            return Math.Max(1, Math.Min(6, shelter.Recipes.Count - _wbView.Page * 6)) + 1;
        }

        private void RefreshChestIfDirty()
        {
            var shelter = Shelter();
            var survival = Survival();
            int invVersion = survival != null ? survival.Inventory.Version : -1;
            int storageVersion = shelter != null ? shelter.StorageVersion : -1;
            if (!_chestDirty && invVersion == _seenChestInvVersion && storageVersion == _seenStorageVersion)
            {
                _chestView.Clamp(_chestRows.Count, _stashRows.Count);
                return;
            }
            RefreshChest();
        }

        private void RefreshChest()
        {
            _chestDirty = false;
            _chestRows.Clear();
            _stashRows.Clear();
            var shelter = Shelter();
            var survival = Survival();
            if (shelter == null || survival == null) return;
            Dictionary<string, int> owned = null;
            try { owned = shelter.OwnedWeapons(); } catch { }
            foreach (var kv in ShelterPolicy.MergeWeaponRows(survival.Inventory.Counts, owned))
            {
                _chestRows.Add(new ChestRow { Id = kv.Key, Count = kv.Value, FromStorage = false });
            }
            var stored = new List<KeyValuePair<string, int>>(shelter.Storage);
            stored.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            foreach (var kv in stored) _stashRows.Add(new ChestRow { Id = kv.Key, Count = kv.Value, FromStorage = true });
            _chestView.Clamp(_chestRows.Count, _stashRows.Count);
            _seenChestInvVersion = survival != null ? survival.Inventory.Version : -1;
            _seenStorageVersion = shelter != null ? shelter.StorageVersion : -1;
        }

        private void Draw()
        {
            var shelter = Shelter();
            if (shelter == null || (!shelter.HasShelter && _mode != PanelMode.Workbench)) { Close(); return; }
            var theme = _theme;
            float s = theme.Scale;
            if (_mode == PanelMode.Workbench)
            {
                DrawWorkbenchGrid(shelter, theme, s);
                return;
            }

            if (_mode == PanelMode.Main)
            {
                DrawMainGrid(shelter, theme, s);
                return;
            }

            if (_mode == PanelMode.Chest)
            {
                DrawChestGrid(shelter, theme, s);
            }
        }

        private void DrawChestGrid(ShelterManager shelter, MenuTheme theme, float s)
        {
            float gap = 15f * s;
            float w = 560f * s;
            float halfW = (w - 50f * s - gap) / 2f;
            float slot = (halfW - gap) / 2f;
            if (slot <= 0) return;
            float gridH = ChestGridRows * slot + (ChestGridRows - 1) * gap;
            float h = 64f * s + 2f * 24f * s + gridH + 12f * s + 44f * s;
            var panel = new RectangleF((1280f - w) / 2f, (720f - h) / 2f, w, h);
            float x = panel.X;
            float y = panel.Y;
            float y0 = y + 64f * s;
            float lineH = 24f * s;

            string chestTitle = shelter.IsAtOutpost
                ? $"BAU POSTO ({shelter.Storage.Count}/{shelter.ActiveStorageMaxSlots})"
                : "BAU";
            MenuChrome.DrawPanel(theme, panel, chestTitle, $"Qtd: {_chestView.QuantityLabel}",
                "Q qtd | Enter transfere | Setas navega | Backspace volta");

            float midX = x + w / 2f;
            DrawLine("MOCHILA", x + halfW / 2f + 12f * s, y0, 0.2f * s, theme.Muted);
            DrawLine("BAU", midX + halfW / 2f, y0, 0.2f * s, theme.Muted);
            DrawLine($"TU x{_chestRows.Count} | BAU x{_stashRows.Count}", x + w / 2f, y0 + lineH, 0.2f * s, theme.Muted);

            float oy = y0 + 2f * lineH;
            DrawChestSide(x + 25f * s, oy, slot, gap, false, theme, s);
            DrawChestSide(midX + gap / 2f, oy, slot, gap, true, theme, s);
        }

        private void DrawChestSide(float ox, float oy, float slot, float gap, bool right, MenuTheme theme, float s)
        {
            var rows = right ? _stashRows : _chestRows;
            int page = right ? _rightPage : _leftPage;
            int cursor = right ? _chestView.RightCursor : _chestView.LeftCursor;
            bool focused = right == _chestView.RightFocus;
            int start = page * ChestPageSize;
            int visible = Math.Min(ChestPageSize, rows.Count - start);
            if (visible < 0) visible = 0;

            var cells = MenuGeometry.GridCells(ox, oy, ChestCols, ChestGridRows, slot, gap);
            SlotGrid.Draw(theme, cells, focused && visible > 0 ? cursor - start : -1);

            if (rows.Count == 0)
            {
                DrawLine("Vazio", ox + (2f * slot + gap) / 2f, oy + 20f * s, 0.24f * s, theme.Muted);
                return;
            }

            float iconSize = slot - 54f * s;
            for (int i = 0; i < visible; i++)
            {
                var row = rows[start + i];
                var cell = cells[i];
                bool selected = focused && (start + i) == cursor;
                var nameColor = theme.Text;
                if (iconSize > 0)
                {
                    var icon = ItemIcons.Resolve(row.Id);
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
                        InventoryLabels.Short(InventoryLabels.DisplayName(row.Id)),
                        new PointF(cell.X + 8f * s, cell.Y + slot - 46f * s),
                        0.24f * s, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                    var count = new TextElement(
                        "x" + row.Count,
                        new PointF(cell.X + 8f * s, cell.Y + slot - 24f * s),
                        0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    count.Draw();
                }
                catch { }
            }
        }

        private void DrawMainGrid(ShelterManager shelter, MenuTheme theme, float s)
        {
            var survival = Survival();
            var panel = MenuGeometry.Panel(theme.PanelWidth, theme.PanelHeight, s);

            int stored = shelter.Storage.Count;
            int cap = shelter.StorageCapPerItem;
            bool maxed = shelter.Level >= shelter.MaxLevel;
            if (shelter.IsAtOutpost)
            {
                MenuChrome.DrawPanel(theme, panel, $"POSTO AVANCADO #{shelter.ActiveOutpostNumber}",
                    $"Dormir | Craft | Bau {stored}/{shelter.ActiveStorageMaxSlots} slots",
                    "Setas navega | Enter seleciona | I fecha");
            }
            else
            {
                string outpostInfo = shelter.MaxOutposts > 0
                    ? $"Postos {shelter.OutpostCount}/{shelter.MaxOutposts}"
                    : $"Postos nv.{ShelterOutpostPolicy.OutpostUnlockLevel}";
                MenuChrome.DrawPanel(theme, panel, $"ABRIGO nv.{shelter.Level}",
                    $"Nv {shelter.Level}/{shelter.MaxLevel} | {outpostInfo} | Bau {stored}/{cap}",
                    "Setas navega | Enter seleciona | I fecha");
            }

            string[] options = { "Dormir", "Bau", "Bancada", "Melhorar", "Recolher" };
            float gap = 15f * s;
            float ox = panel.X + 25f * s;
            float oy = panel.Y + 64f * s;
            float availW = panel.Width - 50f * s;
            float availH = panel.Height - 64f * s - 44f * s;
            float slot = MenuGeometry.FitSlot(availW, availH - 4f * 22f * s, MainCols, MainRows, gap);
            if (slot <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, MainCols, MainRows, slot, gap);
            SlotGrid.Draw(theme, cells, _cursor);

            float iconSize = slot - 54f * s;
            for (int i = 0; i < options.Length; i++)
            {
                var cell = cells[i];
                bool selected = i == _cursor;
                var nameColor = theme.Text;
                if (iconSize > 0)
                {
                    _icons.Draw(MainIcons[i],
                        cell.X + (slot - iconSize) / 2f, cell.Y + 6f * s,
                        iconSize, Color.FromArgb(255, 255, 255, 255));
                }

                try
                {
                    var name = new TextElement(
                        options[i],
                        new PointF(cell.X + 8f * s, cell.Y + slot - 46f * s),
                        0.24f * s, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                    string sub = i == 3
                        ? (shelter.IsAtOutpost ? "Base" : (maxed ? "MAX" : $"Nv {shelter.Level}->{shelter.Level + 1}"))
                        : string.Empty;
                    if (!string.IsNullOrEmpty(sub))
                    {
                        var subText = new TextElement(
                            sub,
                            new PointF(cell.X + 8f * s, cell.Y + slot - 24f * s),
                            0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                        subText.Draw();
                    }
                }
                catch { }
            }

            DrawMainDetail(theme, panel, oy + MainRows * slot + (MainRows - 1) * gap + 10f * s, s, shelter, survival);
        }

        private void DrawMainDetail(MenuTheme theme, RectangleF panel, float topY, float s, ShelterManager shelter, SurvivalManager survival)
        {
            float lineH = 20f * s;
            float maxY = panel.Y + panel.Height - 44f * s;
            float y = topY;

            if (_cursor == 3 && !shelter.IsAtOutpost && shelter.Level < shelter.MaxLevel)
            {
                var counts = survival != null ? survival.Inventory.Counts : null;
                foreach (var kv in ShelterManager.UpgradeCost(shelter.Level + 1))
                {
                    if (y + lineH > maxY) break;
                    int have = 0;
                    if (counts != null) counts.TryGetValue(kv.Key, out have);
                    bool ok = have >= kv.Value;
                    var color = ok ? theme.Accent : theme.Danger;
                    try
                    {
                        var line = new TextElement(
                            $"{InventoryLabels.Short(InventoryLabels.DisplayName(kv.Key))} {have}/{kv.Value}",
                            new PointF(panel.X + 25f * s, y),
                            0.22f * s, color, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                        line.Draw();
                    }
                    catch { }
                    y += lineH;
                }

                string unlockHint = ShelterOutpostPolicy.UpgradeUnlockMessage(shelter.Level + 1);
                if (!string.IsNullOrEmpty(unlockHint) && y + lineH <= maxY)
                {
                    try
                    {
                        var hintLine = new TextElement(
                            unlockHint,
                            new PointF(panel.X + 25f * s, y),
                            0.22f * s, theme.Accent, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                        hintLine.Draw();
                    }
                    catch { }
                }

                return;
            }

            var ped = GamePlayer.TryGetPed();
            bool nearOutpost = shelter.IsAtOutpost || (ped != null && ped.Exists()
                && shelter.IsNearAnyOutpost(new WorldPosition(ped.Position.X, ped.Position.Y, ped.Position.Z)));
            string storageDetail = shelter.IsAtOutpost
                ? $"{shelter.Storage.Count}/{shelter.ActiveStorageMaxSlots} slots usados | Cap {shelter.StorageCapPerItem}/item"
                : $"{shelter.Storage.Count} tipos guardados | Cap {shelter.StorageCapPerItem}/item";
            string upgradeDetail = shelter.IsAtOutpost
                ? "Upgrade apenas na base principal"
                : $"Nivel maximo | Postos {shelter.OutpostCount}/{shelter.MaxOutposts}";
            string text = _cursor == 0 ? "Cura total + salva o jogo"
                : _cursor == 1 ? storageDetail
                : _cursor == 2 ? $"{shelter.Recipes.Count} receitas na bancada"
                : _cursor == 3 ? upgradeDetail
                : _cursor == 4 ? (nearOutpost ? "Recolhe este posto avancado e devolve a Tenda" : "Desmonta o abrigo e devolve a Tenda")
                : "Guarda a arma atual no bau";
            try
            {
                var detail = new TextElement(
                    text,
                    new PointF(panel.X + 25f * s, y),
                    0.22f * s, theme.Text, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                detail.Draw();
            }
            catch { }
        }

        private void DrawWorkbenchGrid(ShelterManager shelter, MenuTheme theme, float s)
        {
            var survival = Survival();
            float pw = theme.PanelWidth;
            float ph = theme.PanelHeight;
            var panel = MenuGeometry.Panel(pw / s, ph / s, s);

            _wbView.Clamp(shelter.Recipes.Count);
            int pages = Math.Max(1, _wbView.PageCount(shelter.Recipes.Count));
            MenuChrome.DrawPanel(theme, panel, "BANCADA", $"Pag {_wbView.Page + 1}/{pages}", "Setas navega | PgUp/PgDn pagina | Enter fabrica | Backspace volta");

            if (shelter.Recipes.Count == 0)
            {
                DrawLine("Sem receitas", panel.X + panel.Width / 2f, panel.Y + 64f * s, 0.25f * s, theme.Muted);
                return;
            }

            float gap = 15f * s;
            float ox = panel.X + 25f * s;
            float oy = panel.Y + 64f * s;
            float availW = panel.Width - 50f * s;
            float availH = panel.Height - 64f * s - 44f * s;
            float detailReserve = 6f * 22f * s;
            float slot = MenuGeometry.FitSlot(availW, availH - detailReserve, _wbCols, WbGridRows, gap);
            if (slot <= 0) return;

            var cells = MenuGeometry.GridCells(ox, oy, _wbCols, WbGridRows, slot, gap);
            int start = _wbView.Page * _wbView.PageSize;
            int visible = Math.Min(_wbView.PageSize, shelter.Recipes.Count - start);
            if (visible < 0) visible = 0;

            SlotGrid.Draw(theme, cells, _wbView.Cursor);

            var counts = survival != null ? survival.Inventory.Counts : null;
            float wbIcon = slot - 54f * s;
            for (int i = 0; i < visible; i++)
            {
                var recipe = shelter.Recipes[start + i];
                var cell = cells[i];
                bool selected = i == _wbView.Cursor;
                bool can = shelter.CanCraftWithDiscount(recipe);
                var nameColor = selected || can ? theme.Text : theme.Muted;
                if (wbIcon > 0)
                {
                    var icon = ItemIcons.Resolve(recipe.Result);
                    if (icon != null)
                    {
                        _icons.Draw(icon,
                            cell.X + (slot - wbIcon) / 2f, cell.Y + 6f * s,
                            wbIcon, Color.FromArgb(255, 255, 255, 255));
                    }
                }

                try
                {
                    var name = new TextElement(
                        InventoryLabels.Short(InventoryLabels.DisplayName(recipe.Result)),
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

            DrawRecipeDetail(theme, panel, oy + WbGridRows * slot + (WbGridRows - 1) * gap + 10f * s, s, counts);
        }

        private void DrawRecipeDetail(MenuTheme theme, RectangleF panel, float topY, float s, IReadOnlyDictionary<string, int> counts)
        {
            var shelter = Shelter();
            if (shelter == null) return;
            int selected = _wbView.SelectedIndex(shelter.Recipes.Count);
            if (selected < 0 || selected >= shelter.Recipes.Count) return;
            var recipe = shelter.Recipes[selected];
            double discount = shelter.CraftDiscountRate();
            var parts = CraftingPolicy.IngredientStatus(counts, recipe, discount);
            var survival = Survival();
            bool canCraft = shelter.CanCraftWithDiscount(recipe);
            bool canFitResult = survival != null && CraftingPolicy.CanFitResult(survival.Inventory, recipe);

            float lineH = 20f * s;
            float maxY = panel.Y + panel.Height - 44f * s;
            float y = topY;

            bool allOk = parts.Count > 0;
            foreach (var p in parts) allOk &= p.Ok;
            string statusText = !allOk ? "FALTA MATERIAL"
                : !canFitResult ? "LIMITE DO ITEM"
                : canCraft ? "FABRICAVEL (Enter)" : "INDISPONIVEL";
            var statusColor = canCraft ? theme.Accent : theme.Danger;
            try
            {
                var status = new TextElement(
                    statusText,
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
                        $"{InventoryLabels.Short(InventoryLabels.DisplayName(p.Id))} {p.Have}/{p.Need}",
                        new PointF(panel.X + 25f * s, y),
                        0.22f * s, color, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    line.Draw();
                }
                catch { }
                y += lineH;
            }
        }

        private static void DrawLine(string text, float x, float topY, float textScale, Color color, Alignment align = Alignment.Center)
        {
            try
            {
                var txt = new TextElement(text, new PointF(x, topY), textScale, color, GTA.UI.Font.ChaletLondon, align, false, true);
                txt.Draw();
            }
            catch { }
        }

        private ShelterManager Shelter()
        {
            try
            {
                if (_shelterManager == null) _shelterManager = _context.Services.Resolve<ShelterManager>();
                return _shelterManager;
            }
            catch { return null; }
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

        private sealed class ChestRow
        {
            public string Id;
            public int Count;
            public bool FromStorage;
        }

        public void Shutdown() { }
    }
}
