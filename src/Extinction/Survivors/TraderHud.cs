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
        private float _hudViewportWidth = 1280f;
        private float _hudViewportHeight = 720f;
        private float _hudSafeInsetX;
        private float _hudSafeInsetY;
        private long _lastViewportRefreshMs;
        private bool _viewportReady;
        private bool _viewportWarningLogged;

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
                if (key.Equals("SellRate", StringComparison.OrdinalIgnoreCase)
                    || key.Equals("SellMaxPerItem", StringComparison.OrdinalIgnoreCase)) continue;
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
                int ammo = _context.Configuration.GetInt("Loot.Ammo", weaponName, 20);
                if (!survival.TryStoreWeaponAmmo(weaponName, ammo))
                {
                    survival.Inventory.Add("Gold", offer.Value);
                    Notify.Show("Mochila cheia ou arma incompativel!");
                    Core.GameAudio.Error(_context.Configuration);
                    return;
                }
                Logger.Info("Trader: bought {0} for {1} gold.", offer.Key, offer.Value);
                Notify.Show("Comprou balas! Use-as na mochila.");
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

            long nowMs = Environment.TickCount;
            RefreshViewport(nowMs);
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
            const float panelWidth = 420f;
            float panelHeight = 64f + 24f * visible + 44f;
            float w = panelWidth * s;
            float h = panelHeight * s;
            var panel = MenuGeometry.Panel(
                panelWidth, panelHeight, s,
                _hudViewportWidth, _hudViewportHeight, _hudSafeInsetX, _hudSafeInsetY);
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
                var color = theme.Text;
                try
                {
                    var txt = new TextElement(line, new PointF(x + 12f * s, rowY), 0.26f * s, color, GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
                    txt.Draw();
                }
                catch { }
            }
        }

        private void RefreshViewport(long nowMs)
        {
            if (_viewportReady && Core.GameClock.ElapsedMs(nowMs, _lastViewportRefreshMs) < 1000) return;
            _lastViewportRefreshMs = nowMs;
            _viewportReady = true;

            try
            {
                float width = GTA.UI.Screen.ScaledWidth;
                float height = GTA.UI.Screen.Height;
                float safeZoneSize = GTA.Native.Function.Call<float>(GTA.Native.Hash.GET_SAFE_ZONE_SIZE);
                var safeInsets = HudPolicy.SafeZoneInsets(width, height, safeZoneSize);
                _hudViewportWidth = width;
                _hudViewportHeight = height;
                _hudSafeInsetX = safeInsets.X;
                _hudSafeInsetY = safeInsets.Y;
            }
            catch (Exception ex)
            {
                if (!_viewportWarningLogged)
                {
                    Logger.Warning("Trader viewport detection failed; using 1280x720 defaults: {0}", ex.Message);
                    _viewportWarningLogged = true;
                }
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
