using System;
using System.Collections.Generic;
using System.Drawing;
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
        private enum Tab
        {
            Grid = 0,
            List = 1,
            Craft = 2
        }

        private readonly InventoryView _view = new InventoryView();
        private readonly InventoryView _gridView = new InventoryView();
        private readonly InventoryView _craftView = new InventoryView();
        private List<KeyValuePair<string, int>> _items = new List<KeyValuePair<string, int>>();
        private List<Recipe> _basicRecipes = new List<Recipe>();
        private MenuTheme _theme = MenuTheme.Default();
        private Tab _tab = Tab.Grid;
        private int _gridCols = 5;
        private int _gridRows = 3;

        public bool CraftMode => _tab == Tab.Craft;

        public void ToggleCraft()
        {
            if (!IsOpen) return;
            _tab = _tab == Tab.Craft ? Tab.Grid : Tab.Craft;
            _craftView.Reset();
            _gridView.Reset();
        }

        /// <summary>Cycles Grid -&gt; Lista -&gt; Fabricar.</summary>
        public void CycleTab()
        {
            if (!IsOpen) return;
            _tab = (Tab)(((int)_tab + 1) % 3);
            _gridView.Reset();
            _view.Reset();
            _craftView.Reset();
        }

        public InventoryHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _view.PageSize = Math.Max(2, Math.Min(12, cfg.GetInt("Loot", "InventoryPageSize", 6)));
            _craftView.PageSize = _view.PageSize;
            _gridCols = Math.Max(1, Math.Min(8, cfg.GetInt("Loot", "GridCols", 5)));
            _gridRows = Math.Max(1, Math.Min(6, cfg.GetInt("Loot", "GridRows", 3)));
            _gridView.PageSize = _gridCols * _gridRows;
            _theme = MenuTheme.FromConfig(cfg);
            Logger.Info("Inventory HUD initialized (pageSize={0}, grid={1}x{2}).", _view.PageSize, _gridCols, _gridRows);
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            if (IsOpen) { _view.Reset(); _gridView.Reset(); _tab = Tab.Grid; Refresh(); }
        }

        public void Close()
        {
            IsOpen = false;
            _tab = Tab.Grid;
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen) return;
            Refresh();
            if (_tab == Tab.Craft) { _craftView.MoveCursor(delta, _basicRecipes.Count); return; }
            if (_tab == Tab.Grid) { _gridView.MoveCursor(delta * _gridCols, _items.Count); return; }
            _view.MoveCursor(delta, _items.Count);
        }

        /// <summary>
        /// Horizontal moves: cursor between columns on the grid tab,
        /// page turn on the list/craft tabs.
        /// </summary>
        public void MoveCursorHorizontal(int delta)
        {
            if (!IsOpen) return;
            Refresh();
            if (_tab == Tab.Grid)
            {
                int visible = Math.Min(_gridView.PageSize, _items.Count - _gridView.Page * _gridView.PageSize);
                _gridView.SetCursor(GridNav.MoveHorizontal(_gridView.Cursor, delta, _gridCols, visible), _items.Count);
                return;
            }

            ChangePage(delta);
        }

        public void ChangePage(int delta)
        {
            if (!IsOpen) return;
            Refresh();
            if (_tab == Tab.Craft)
            {
                if (delta > 0) _craftView.NextPage(_basicRecipes.Count);
                else _craftView.PrevPage(_basicRecipes.Count);
                return;
            }
            if (_tab == Tab.Grid)
            {
                if (delta > 0) _gridView.NextPage(_items.Count);
                else _gridView.PrevPage(_items.Count);
                return;
            }
            if (delta > 0) _view.NextPage(_items.Count);
            else _view.PrevPage(_items.Count);
        }

        public void UseSelected()
        {
            if (!IsOpen) return;
            Refresh();
            if (CraftMode)
            {
                int craftIndex = _craftView.SelectedIndex(_basicRecipes.Count);
                if (craftIndex < 0) return;
                Shelter.ShelterManager shelter = null;
                try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
                if (shelter != null && shelter.Craft(_basicRecipes[craftIndex].Name)) Refresh();
                return;
            }
            var activeView = _tab == Tab.Grid ? _gridView : _view;
            int index = activeView.SelectedIndex(_items.Count);
            if (index < 0) return;
            string id = _items[index].Key;
            if (!InventoryLabels.IsUsable(id)) return;
            if (id.Equals("TENT", StringComparison.OrdinalIgnoreCase)
                || id.Equals("WORKBENCH", StringComparison.OrdinalIgnoreCase)
                || id.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase))
            {
                if (ActivatePlacement(id)) Close();
                return;
            }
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
            }
            Refresh();
            activeView.Clamp(_items.Count);
            if (_items.Count == 0) Close();
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) { Close(); return; }
            try { if (player.IsInVehicle()) { Close(); return; } } catch { }
            Refresh();
            if (_tab == Tab.Grid) DrawGrid();
            else Draw();
        }

        private void Refresh()
        {
            var survival = Survival();
            _items.Clear();
            if (survival != null)
            {
                var sorted = new List<KeyValuePair<string, int>>(survival.Inventory.Counts);
                sorted.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
                _items.AddRange(sorted);
            }
            _view.Clamp(_items.Count);
            _gridView.Clamp(_items.Count);
            _basicRecipes.Clear();
            Shelter.ShelterManager shelter = null;
            try { shelter = _context.Services.Resolve<Shelter.ShelterManager>(); } catch { }
            if (shelter != null)
            {
                foreach (var recipe in shelter.Recipes)
                {
                    if (recipe.Basic) _basicRecipes.Add(recipe);
                }
            }
            _craftView.Clamp(_basicRecipes.Count);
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
            string footer = $"Pag {_gridView.Page + 1}/{pages} | Setas navega | PgUp/PgDn pagina | Enter usa | C lista";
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
                    var fillColor = frac > 1.0 ? Color.FromArgb(255, 220, 50, 50) : theme.Accent;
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

            SlotGrid.Draw(theme, cells, _gridView.Cursor);

            if (_items.Count == 0)
            {
                DrawLine("Vazia - saqueie com E", panel.X + panel.Width / 2f, oy + 20f * s, 0.25f * s, theme.Muted);
                return;
            }

            for (int i = 0; i < visible; i++)
            {
                var kv = _items[start + i];
                var cell = cells[i];
                bool selected = i == _gridView.Cursor;
                var nameColor = selected ? theme.Accent : theme.Text;
                try
                {
                    var name = new TextElement(
                        ShortCell(InventoryLabels.DisplayName(kv.Key)),
                        new PointF(cell.X + 8f * s, cell.Y + 8f * s),
                        0.24f * s, nameColor, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    name.Draw();
                    var count = new TextElement(
                        "x" + kv.Value,
                        new PointF(cell.X + 8f * s, cell.Y + 8f * s + 22f * s),
                        0.22f * s, theme.Muted, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    count.Draw();
                }
                catch { }
            }
        }

        private static string ShortCell(string name)
        {
            if (string.IsNullOrEmpty(name)) return "?";
            return name.Length > 14 ? name.Substring(0, 13) + "..." : name;
        }

        private void Draw()
        {
            float scale = 1f;
            float x = 1000f;
            float y = 180f;
            float w = 250f;
            float lineH = 24f;
            if (CraftMode)
            {
                DrawCraft(x, y, w, lineH, scale);
                return;
            }
            int visible = Math.Min(_view.PageSize, _items.Count - _view.Page * _view.PageSize);
            if (visible < 0) visible = 0;
            float h = lineH * (visible + 3) + 12f;

            try
            {
                var bg = new ContainerElement(new PointF(x, y), new SizeF(w, h), Color.FromArgb(150, 0, 0, 0));
                bg.Draw();
            }
            catch { }

            DrawLine("MOCHILA (I fecha, C aba)", x + w / 2f, y + 8f, 0.3f, Color.FromArgb(255, 240, 240, 240));
            if (_items.Count == 0)
            {
                DrawLine("Vazia - saqueie com E", x + w / 2f, y + 8f + lineH, 0.25f, Color.FromArgb(255, 180, 180, 180));
                return;
            }
            int pages = _view.PageCount(_items.Count);
            DrawLine($"Pag {_view.Page + 1}/{pages} (setas + Enter)", x + w / 2f, y + 8f + lineH, 0.22f, Color.FromArgb(255, 180, 180, 180));

            for (int i = 0; i < visible; i++)
            {
                int index = _view.Page * _view.PageSize + i;
                var kv = _items[index];
                bool selected = i == _view.Cursor;
                string prefix = selected ? "> " : "  ";
                string suffix = InventoryLabels.IsUsable(kv.Key) ? " [usar]" : "";
                string line = prefix + InventoryLabels.DisplayName(kv.Key) + " x" + kv.Value + suffix;
                var color = selected ? Color.FromArgb(255, 255, 220, 100) : Color.FromArgb(255, 240, 240, 240);
                try
                {
                    var txt = new TextElement(line, new PointF(x + 12f, y + 8f + lineH * (i + 2)), 0.28f * scale, color, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    txt.Draw();
                }
                catch { }
            }
        }

        private void DrawCraft(float x, float y, float w, float lineH, float scale)
        {
            var survival = Survival();
            int visible = Math.Min(_craftView.PageSize, _basicRecipes.Count - _craftView.Page * _craftView.PageSize);
            if (visible < 0) visible = 0;
            float h = lineH * (visible + 3) + 12f;

            try
            {
                var bg = new ContainerElement(new PointF(x, y), new SizeF(w, h), Color.FromArgb(150, 0, 0, 0));
                bg.Draw();
            }
            catch { }

            DrawLine("FABRICAR (C volta)", x + w / 2f, y + 8f, 0.3f, Color.FromArgb(255, 240, 240, 240));
            if (_basicRecipes.Count == 0)
            {
                DrawLine("Sem receitas basicas", x + w / 2f, y + 8f + lineH, 0.25f, Color.FromArgb(255, 180, 180, 180));
                return;
            }
            int craftPages = _craftView.PageCount(_basicRecipes.Count);
            DrawLine($"Pag {_craftView.Page + 1}/{craftPages} (setas + Enter)", x + w / 2f, y + 8f + lineH, 0.22f, Color.FromArgb(255, 180, 180, 180));

            for (int i = 0; i < visible; i++)
            {
                int index = _craftView.Page * _craftView.PageSize + i;
                var recipe = _basicRecipes[index];
                bool selected = i == _craftView.Cursor;
                bool can = survival != null && CraftingPolicy.CanCraft(survival.Inventory.Counts, recipe);
                string line = (selected ? "> " : "  ") + InventoryLabels.DisplayName(recipe.Result) + " (" + CraftCost(recipe) + ")";
                var color = selected ? Color.FromArgb(255, 255, 220, 100)
                    : can ? Color.FromArgb(255, 240, 240, 240) : Color.FromArgb(255, 140, 140, 140);
                try
                {
                    var txt = new TextElement(line, new PointF(x + 12f, y + 8f + lineH * (i + 2)), 0.26f * scale, color, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    txt.Draw();
                }
                catch { }
            }
        }

        private static string CraftCost(Recipe recipe)
        {
            var parts = new List<string>();
            foreach (var kv in recipe.Ingredients) parts.Add(kv.Value + " " + InventoryLabels.DisplayName(kv.Key));
            return string.Join(" + ", parts);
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
