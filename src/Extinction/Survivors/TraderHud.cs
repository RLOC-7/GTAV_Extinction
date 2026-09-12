using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Survival;
using Extinction.UI;
using GTA;
using GTA.UI;

namespace Extinction.Survivors
{
    public sealed class TraderHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private SurvivalManager _survivalManager;
        private readonly List<KeyValuePair<string, int>> _offers = new List<KeyValuePair<string, int>>();
        private MenuTheme _theme = MenuTheme.Default();
        private int _cursor;

        public TraderHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool IsOpen { get; private set; }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _offers.Clear();
            foreach (var key in cfg.GetKeys("Trader"))
            {
                int price = cfg.GetInt("Trader", key, 0);
                if (price <= 0) continue;
                _offers.Add(new KeyValuePair<string, int>(key, price));
            }
            _offers.Sort((a, b) => string.Compare(a.Key, b.Key, StringComparison.OrdinalIgnoreCase));
            _theme = MenuTheme.FromConfig(cfg);
            Logger.Info("Trader HUD initialized ({0} offers).", _offers.Count);
        }

        public void Open()
        {
            if (_offers.Count == 0) return;
            CloseOtherMenus();
            IsOpen = true;
            _cursor = 0;
            Core.GameAudio.Select(_context.Configuration);
        }

        private void CloseOtherMenus()
        {
            try { var m = _context.Services.Resolve<Loot.InventoryHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Shelter.ShelterHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Debug.SystemMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
            try { var m = _context.Services.Resolve<Debug.DebugMenuHud>(); if (m != null && m.IsOpen) m.Close(); } catch { }
        }

        public void Close()
        {
            IsOpen = false;
        }

        public void MoveCursor(int delta)
        {
            if (!IsOpen || _offers.Count == 0) return;
            _cursor = Math.Max(0, Math.Min(_offers.Count - 1, _cursor + delta));
        }

        public void BuySelected()
        {
            if (!IsOpen || _offers.Count == 0) return;
            var survival = Survival();
            if (survival == null) return;
            _cursor = Math.Max(0, Math.Min(_offers.Count - 1, _cursor));
            var offer = _offers[_cursor];
            if (offer.Key.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
            {
                Logger.Debug("Trader: ammo is bill-based, no cap check.");
            }
            else if (survival.Inventory.Get(offer.Key) >= survival.Inventory.MaxPerItem)
            {
                Logger.Info("Trader: {0} full.", offer.Key);
                Notify.Show("Mochila cheia!");
                Core.GameAudio.Error(_context.Configuration);
                return;
            }
            if (!survival.Inventory.Consume("Gold", offer.Value))
            {
                Logger.Info("Trader: not enough gold for {0} ({1}).", offer.Key, offer.Value);
                Notify.Show("Ouro insuficiente!");
                Core.GameAudio.Error(_context.Configuration);
                return;
            }
            if (offer.Key.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase))
            {
                survival.Inventory.Add("Gold", offer.Value);
                Logger.Info("Trader: weapons not sold here.");
                Notify.Show("So consumiveis e balas!");
                return;
            }
            if (offer.Key.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
            {
                string weaponName = Loot.LootItem.AmmoWeaponName(offer.Key);
                if (!TryParseWeapon(weaponName, out var ammoHash))
                {
                    survival.Inventory.Add("Gold", offer.Value);
                    return;
                }
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists())
                {
                    survival.Inventory.Add("Gold", offer.Value);
                    return;
                }
                int ammo = _context.Configuration.GetInt("Loot.Ammo", weaponName, 60);
                try
                {
                    bool owned = GTA.Native.Function.Call<bool>(GTA.Native.Hash.HAS_PED_GOT_WEAPON, player, (uint)ammoHash, false);
                    if (!owned) GTA.Native.Function.Call(GTA.Native.Hash.GIVE_WEAPON_TO_PED, player, (uint)ammoHash, ammo, false, false);
                    else GTA.Native.Function.Call(GTA.Native.Hash.ADD_AMMO_TO_PED, player, (uint)ammoHash, ammo);
                }
                catch (Exception ex) { Logger.Debug("Trader ammo failed: {0}", ex.Message); }
                Logger.Info("Trader: bought {0} for {1} gold.", offer.Key, offer.Value);
                Notify.Show($"Comprou balas!");
                Core.GameAudio.Select(_context.Configuration);
                return;
            }
            survival.Inventory.Add(offer.Key, 1);
            Logger.Info("Trader: bought {0} for {1} gold.", offer.Key, offer.Value);
            Notify.Show($"Comprou {offer.Key}!");
            Core.GameAudio.Select(_context.Configuration);
        }

        public void Tick()
        {
            if (!IsOpen) return;
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) { Close(); return; }
            Draw();
        }

        private void Draw()
        {
            var survival = Survival();
            int gold = survival != null ? survival.Inventory.Get("Gold") : 0;
            var theme = _theme;
            float s = theme.Scale;
            float lineH = 24f * s;
            const int pageSize = 8;
            int pages = Math.Max(1, (_offers.Count + pageSize - 1) / pageSize);
            int page = Math.Max(0, Math.Min(pages - 1, _cursor / pageSize));
            int start = page * pageSize;
            int visible = Math.Min(pageSize, _offers.Count - start);
            float w = 420f * s;
            float h = 64f * s + lineH * visible + 44f * s;
            var panel = new RectangleF((1280f - w) / 2f, (720f - h) / 2f, w, h);
            float x = panel.X;
            float y = panel.Y;

            string pageHint = pages > 1 ? $"Pag {page + 1}/{pages} | " : string.Empty;
            MenuChrome.DrawPanel(theme, panel, "MERCADOR", $"Ouro: {gold}", $"{pageHint}Setas navega | Enter compra | I fecha");

            for (int row = 0; row < visible; row++)
            {
                int i = start + row;
                var offer = _offers[i];
                bool selected = i == _cursor;
                float rowY = y + 64f * s + lineH * row;
                if (selected)
                {
                    MenuChrome.DrawRowHighlight(theme, x, rowY, w, lineH);
                }

                string line = (selected ? "> " : "  ") + InventoryLabels.DisplayName(offer.Key) + $" - {offer.Value} ouro";
                var color = selected ? theme.Accent : theme.Text;
                try
                {
                    var txt = new TextElement(line, new PointF(x + 12f * s, rowY), 0.26f * s, color, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    txt.Draw();
                }
                catch { }
            }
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

        private static bool TryParseWeapon(string name, out WeaponHash hash)
        {
            if (Enum.TryParse<WeaponHash>(Core.WeaponNames.Normalize(name), true, out hash)) return true;
            if (uint.TryParse(name, out var raw)) { hash = (WeaponHash)raw; return true; }
            hash = default;
            return false;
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
