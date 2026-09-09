using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Survival;
using GTA;
using GTA.UI;

namespace Extinction.Loot
{
    public sealed class InventoryHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private SurvivalManager _survivalManager;
        private readonly InventoryView _view = new InventoryView();
        private readonly InventoryView _craftView = new InventoryView();
        private List<KeyValuePair<string, int>> _items = new List<KeyValuePair<string, int>>();
        private List<Recipe> _basicRecipes = new List<Recipe>();

        public bool CraftMode { get; private set; }

        public void ToggleCraft()
        {
            if (!IsOpen) return;
            CraftMode = !CraftMode;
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
            Logger.Info("Inventory HUD initialized (pageSize={0}).", _view.PageSize);
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            if (IsOpen) { _view.Reset(); CraftMode = false; Refresh(); }
        }

        public void Close()
        {
            IsOpen = false;
            CraftMode = false;
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen) return;
            Refresh();
            if (CraftMode) _craftView.MoveCursor(delta, _basicRecipes.Count);
            else _view.MoveCursor(delta, _items.Count);
        }

        public void ChangePage(int delta)
        {
            if (!IsOpen) return;
            Refresh();
            if (CraftMode)
            {
                if (delta > 0) _craftView.NextPage(_basicRecipes.Count);
                else _craftView.PrevPage(_basicRecipes.Count);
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
            int index = _view.SelectedIndex(_items.Count);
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
            _view.Clamp(_items.Count);
            if (_items.Count == 0) Close();
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) { Close(); return; }
            try { if (player.IsInVehicle()) { Close(); return; } } catch { }
            Refresh();
            Draw();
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

            DrawLine("MOCHILA (I fecha, C fabrica)", x + w / 2f, y + 8f, 0.3f, Color.FromArgb(255, 240, 240, 240));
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
