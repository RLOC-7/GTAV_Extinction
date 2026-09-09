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
        private PanelMode _mode = PanelMode.Main;
        private int _cursor;
        private readonly List<ChestRow> _chestRows = new List<ChestRow>();
        private readonly List<ChestRow> _stashRows = new List<ChestRow>();
        private readonly ChestView _chestView = new ChestView();
        private readonly InventoryView _wbView = new InventoryView { PageSize = 10 };
        private int _wbCols = 5;

        /// <summary>Craft-grid rows; the rest of the panel shows the detail area.</summary>
        private const int WbGridRows = 2;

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

            PageLeftRight(delta);
        }

        public ShelterHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);
            _wbCols = Math.Max(1, Math.Min(8, cfg.GetInt("Loot", "GridCols", 5)));
            _wbView.PageSize = _wbCols * WbGridRows;
            Logger.Info("Shelter HUD initialized (workbench grid={0}x{1}).", _wbCols, WbGridRows);
        }

        public void Open()
        {
            IsOpen = true;
            _mode = PanelMode.Main;
            _cursor = 0;
        }

        public void OpenWorkbench()
        {
            IsOpen = true;
            _mode = PanelMode.Workbench;
            _cursor = 0;
            _wbView.Reset();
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
                _wbView.MoveCursor(delta * _wbCols, shelter.Recipes.Count);
                return;
            }
            if (_mode == PanelMode.Chest)
            {
                RefreshChest();
                _chestView.Move(delta, _chestRows.Count, _stashRows.Count);
                return;
            }
            int count = RowCount();
            if (count <= 0) return;
            _cursor = Math.Max(0, Math.Min(count - 1, _cursor + delta));
        }

        public void ChangePage(int delta)
        {
            if (!IsOpen || _mode != PanelMode.Workbench) return;
            var shelter = Shelter();
            if (shelter == null) return;
            if (delta > 0) _wbView.NextPage(shelter.Recipes.Count);
            else _wbView.PrevPage(shelter.Recipes.Count);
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
                    case 1: _mode = PanelMode.Chest; _cursor = 0; _chestView.Reset(); break;
                    case 2: _mode = PanelMode.Workbench; _cursor = 0; _wbView.Reset(); break;
                    case 3: shelter.Upgrade(); break;
                    case 4: if (shelter.PickupTent()) Close(); break;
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
            try { if (player.IsInVehicle()) { Close(); return; } } catch { }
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
            if (_mode == PanelMode.Chest) { RefreshChest(); return Math.Max(1, Math.Max(_chestRows.Count, _stashRows.Count)) + 1; }
            _wbView.Clamp(shelter.Recipes.Count);
            return Math.Max(1, Math.Min(6, shelter.Recipes.Count - _wbView.Page * 6)) + 1;
        }

        private void RefreshChest()
        {
            _chestRows.Clear();
            _stashRows.Clear();
            var shelter = Shelter();
            var survival = Survival();
            if (shelter == null || survival == null) return;
            var inv = new List<KeyValuePair<string, int>>(survival.Inventory.Counts);
            inv.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            foreach (var kv in inv) _chestRows.Add(new ChestRow { Id = kv.Key, Count = kv.Value, FromStorage = false });
            var stored = new List<KeyValuePair<string, int>>(shelter.Storage);
            stored.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            foreach (var kv in stored) _stashRows.Add(new ChestRow { Id = kv.Key, Count = kv.Value, FromStorage = true });
            _chestView.Clamp(_chestRows.Count, _stashRows.Count);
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

            bool chestMode = _mode == PanelMode.Chest;
            float lineH = 24f * s;
            int rows = RowCount();
            float w = (chestMode ? 560f : 420f) * s;
            float h = 64f * s + lineH * (rows + (chestMode ? 4 : 2)) + 44f * s;
            var panel = new RectangleF((1280f - w) / 2f, (720f - h) / 2f, w, h);
            float x = panel.X;
            float y = panel.Y;
            float y0 = y + 64f * s;

            string title = _mode == PanelMode.Main ? $"ABRIGO nv.{shelter.Level}"
                : _mode == PanelMode.Chest ? "BAU" : "BANCADA";
            string subtitle = _mode == PanelMode.Chest ? $"Qtd: {_chestView.QuantityLabel}" : null;
            string footer = _mode == PanelMode.Main ? "Setas navega | Enter seleciona | I fecha"
                : _mode == PanelMode.Chest ? "Q qtd | Enter transfere | ←/→ foco | Backspace volta"
                : "Enter fabrica | Backspace volta";
            MenuChrome.DrawPanel(theme, panel, title, subtitle, footer);

            if (_mode == PanelMode.Main)
            {
                string[] options = { "Dormir (cura total)", "Bau", "Bancada", shelter.Level >= shelter.MaxLevel ? "Nivel maximo" : "Melhorar abrigo", "Recolher tenda" };
                for (int i = 0; i < options.Length; i++)
                {
                    bool selected = i == _cursor;
                    DrawLine((selected ? "> " : "  ") + options[i], x + 12f * s, y0 + lineH * i, 0.26f * s,
                        selected ? theme.Accent : theme.Text, Alignment.Left);
                }
                return;
            }

            if (_mode == PanelMode.Chest)
            {
                DrawLine("MOCHILA            BAU", x + w / 2f, y0, 0.2f * s, theme.Muted);
                DrawLine($"TU x{_chestRows.Count} | BAU x{_stashRows.Count}", x + w / 2f, y0 + lineH, 0.2f * s, theme.Muted);
                int both = Math.Max(_chestRows.Count, _stashRows.Count);
                if (both == 0)
                {
                    DrawLine("Vazio", x + w / 2f, y0 + lineH * 2, 0.24f * s, theme.Muted);
                    return;
                }
                float midX = x + w / 2f;
                for (int i = 0; i < both; i++)
                {
                    if (i < _chestRows.Count)
                    {
                        var row = _chestRows[i];
                        bool selected = !_chestView.RightFocus && i == _chestView.LeftCursor;
                        string line = (selected ? "> " : "  ") + InventoryLabels.DisplayName(row.Id) + " x" + row.Count;
                        DrawLine(line, x + 12f * s, y0 + lineH * (i + 2), 0.2f * s,
                            selected ? theme.Accent : theme.Text, Alignment.Left);
                    }
                    if (i < _stashRows.Count)
                    {
                        var row = _stashRows[i];
                        bool selected = _chestView.RightFocus && i == _chestView.RightCursor;
                        string line = (selected ? "> " : "  ") + InventoryLabels.DisplayName(row.Id) + " x" + row.Count;
                        DrawLine(line, midX + 6f * s, y0 + lineH * (i + 2), 0.2f * s,
                            selected ? theme.Accent : theme.Text, Alignment.Left);
                    }
                }
                return;
            }

            DrawWorkbenchGrid(shelter, theme, s);
        }

        private void DrawWorkbenchGrid(ShelterManager shelter, MenuTheme theme, float s)
        {
            var survival = Survival();
            float pw = theme.PanelWidth;
            float ph = theme.PanelHeight;
            var panel = new RectangleF((1280f - pw) / 2f, (720f - ph) / 2f, pw, ph);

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
            for (int i = 0; i < visible; i++)
            {
                var recipe = shelter.Recipes[start + i];
                var cell = cells[i];
                bool selected = i == _wbView.Cursor;
                bool can = shelter.CanCraftWithDiscount(recipe);
                var nameColor = selected ? theme.Accent : can ? theme.Text : theme.Muted;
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
            var parts = CraftingPolicy.IngredientStatus(counts, recipe);

            float lineH = 20f * s;
            float maxY = panel.Y + panel.Height - 44f * s;
            float y = topY;

            bool allOk = parts.Count > 0;
            foreach (var p in parts) allOk &= p.Ok;
            var statusColor = allOk ? theme.Accent : Color.FromArgb(255, 220, 50, 50);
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
                var color = p.Ok ? theme.Accent : Color.FromArgb(255, 220, 50, 50);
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
