using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Survival;
using Extinction.UI;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.Loot
{
    /// <summary>
    /// Craft de munição no mapa: pressione C para abrir/fechar o menu e
    /// converter Partes de Arma em munição para o inventário. Sem necessidade
    /// de workbench/abrigo — útil no campo.
    /// </summary>
    public sealed class AmmoCraftMenu : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private const string OpenKeyLabel = "C Craft Munição";

        private bool _enabled = true;
        private bool _menuOpen;
        private int _selectedIndex = 0;
        private readonly List<AmmoRecipe> _recipes = new List<AmmoRecipe>();

        private Logger Logger => _context.Logger;

        public AmmoCraftMenu(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool Enabled
        {
            get => _enabled;
            set { _enabled = value; }
        }

        public void Initialize()
        {
            _enabled = _context.Configuration.GetBool("Loot", "AmmoCraftEnabled", true);
            LoadRecipes();
            Logger.Info("Ammo craft menu initialized (enabled={0}, recipes={1}).", _enabled, _recipes.Count);
        }

        public void Tick()
        {
            if (!_enabled) return;
            var player = GamePlayer.TryGetPed(_context.Logger);
            if (player == null || !player.Exists() || player.IsDead || player.IsInVehicle()) return;

            if (_menuOpen)
            {
                DrawMenu();
                HandleMenuInput(player);
                return;
            }

            Game.DisableControlThisFrame(Control.Context);
            MenuChrome.DrawPrompt(MenuTheme.Default(), OpenKeyLabel, new PointF(640f, 640f), 0.35f);

            if (Game.IsControlJustPressed(Control.Context))
            {
                _menuOpen = true;
                _selectedIndex = 0;
            }
        }

        private void LoadRecipes()
        {
            _recipes.Clear();
            var cfg = _context.Configuration;
            foreach (var key in cfg.GetKeys("Recipe"))
            {
                if (!key.StartsWith("Ammo", StringComparison.OrdinalIgnoreCase)) continue;
                if (!key.EndsWith("_Parts", StringComparison.OrdinalIgnoreCase)) continue;
                var result = cfg.GetString("Recipe", key, string.Empty);
                if (!result.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)) continue;
                int count = Math.Max(1, cfg.GetInt(key, "Count", 10));
                int cost = Math.Max(1, cfg.GetInt(key, "Cost", 1));
                _recipes.Add(new AmmoRecipe(key, result, count, cost));
            }
            if (_recipes.Count == 0)
            {
                _recipes.Add(new AmmoRecipe("9mm", "AMMO:9MM", 30, 1));
                _recipes.Add(new AmmoRecipe(".45 ACP", "AMMO:45ACP", 24, 1));
                _recipes.Add(new AmmoRecipe("5.56mm", "AMMO:556", 30, 1));
                _recipes.Add(new AmmoRecipe("7.62mm", "AMMO:762", 30, 1));
                _recipes.Add(new AmmoRecipe("12g", "AMMO:12G", 20, 1));
                _recipes.Add(new AmmoRecipe("Sniper", "AMMO:SNIPER", 15, 2));
            }
        }

        private void DrawMenu()
        {
            var theme = MenuTheme.Default();
            float scale = theme.Scale;
            float panelW = 420f * scale;
            float panelH = 80f + (_recipes.Count * 26f * scale);
            float x = 1920f / 2f - panelW / 2f;
            float y = 1080f / 3f;

            MenuChrome.DrawPanel(theme, new System.Drawing.RectangleF(x, y, panelW, panelH),
                "Craft de Munição", $"Partes: {GetWeaponPartsCount()}", "↑/↓ selecionar | Enter craftar | Esc fechar");

            for (int i = 0; i < _recipes.Count; i++)
            {
                var r = _recipes[i];
                bool canCraft = GetWeaponPartsCount() >= r.PartsCost;
                var prefix = i == _selectedIndex ? "► " : "  ";
                var cost = canCraft ? $"-{r.PartsCost}p" : $"{r.PartsCost}p";
                MenuChrome.DrawPrompt(theme, prefix + r.Name + " x" + r.AmmoCount + " [" + cost + "]",
                    new PointF(x + 20f * scale, y + 50f * scale + i * 26f * scale), 0.35f * scale);
            }
        }

        private void HandleMenuInput(Ped player)
        {
            try
            {
                Game.DisableControlThisFrame(Control.FrontendUp);
                Game.DisableControlThisFrame(Control.FrontendDown);
                Game.DisableControlThisFrame(Control.FrontendAccept);
                Game.DisableControlThisFrame(Control.FrontendCancel);
                Game.DisableControlThisFrame(Control.Enter);

                if (Game.IsControlJustPressed(Control.FrontendUp))
                {
                    _selectedIndex = (_selectedIndex - 1 + _recipes.Count) % _recipes.Count;
                }
                else if (Game.IsControlJustPressed(Control.FrontendDown))
                {
                    _selectedIndex = (_selectedIndex + 1) % _recipes.Count;
                }
                else if (Game.IsControlJustPressed(Control.FrontendAccept) || Game.IsControlJustPressed(Control.Enter))
                {
                    CraftSelected(player);
                }
                else if (Game.IsControlJustPressed(Control.FrontendCancel))
                {
                    _menuOpen = false;
                }
            }
            catch { }
        }

        private void CraftSelected(Ped player)
        {
            if (_selectedIndex < 0 || _selectedIndex >= _recipes.Count) return;
            var r = _recipes[_selectedIndex];
            if (GetWeaponPartsCount() < r.PartsCost)
            {
                Notify.Show($"Falta partes de arma ({r.PartsCost} necessário).");
                return;
            }

            var survival = _context.Services.Resolve<SurvivalManager>();
            if (survival == null) return;

            if (survival.Inventory.Get("WeaponParts") < r.PartsCost) return;
            survival.Inventory.Consume("WeaponParts", r.PartsCost);

            string ammoId = r.Result.Substring("AMMO:".Length);
            int current = survival.Inventory.Get(ammoId);
            int maxStack = 500;
            int toAdd = Math.Min(r.AmmoCount, maxStack - current);
            if (toAdd > 0)
            {
                survival.Inventory.Add(ammoId, toAdd);
                Notify.Show($"Craftado: {r.Name} x{toAdd}");
            }
            else
            {
                Notify.Show("Inventário de munição cheio!");
            }

            Logger.Info("Ammo crafted: {0} x{1} (cost {2} WeaponParts).", r.Name, toAdd, r.PartsCost);
        }

        private int GetWeaponPartsCount()
        {
            var survival = _context.Services.Resolve<SurvivalManager>();
            return survival != null ? survival.Inventory.Get("WeaponParts") : 0;
        }

        public void Shutdown()
        {
        }

        private sealed class AmmoRecipe
        {
            public string Name { get; }
            public string Result { get; }
            public int AmmoCount { get; }
            public int PartsCost { get; }

            public AmmoRecipe(string name, string result, int ammoCount, int partsCost)
            {
                Name = name;
                Result = result;
                AmmoCount = ammoCount;
                PartsCost = partsCost;
            }
        }
    }
}
