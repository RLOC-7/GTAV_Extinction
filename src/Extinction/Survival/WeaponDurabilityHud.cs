using System;
using System.Drawing;
using Extinction.Core;
using Extinction.UI;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.Survival
{
    /// <summary>
    /// Shows the durability of the currently equipped firearm. Runs every frame
    /// but only draws when a weapon is equipped and durability tracking is active.
    /// </summary>
    public sealed class WeaponDurabilityHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private SurvivalManager _survivalManager;
        private MenuTheme _theme = MenuTheme.Default();

        private float _hudViewportWidth = 1280f;
        private float _hudViewportHeight = 720f;
        private float _hudSafeInsetX;
        private float _hudSafeInsetY;
        private long _lastViewportRefreshMs;
        private bool _viewportReady;
        private bool _viewportWarningLogged;

        public WeaponDurabilityHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);
        }

        public void Tick()
        {
            var player = GamePlayer.TryGetPed();
            if (player == null || !player.Exists() || player.IsDead) return;

            // Only draw when a firearm is equipped in a weapon slot.
            string equipped = GetEquippedWeaponId(player);
            if (string.IsNullOrEmpty(equipped)) return;

            var survival = Survival();
            if (survival == null) return;

            double durability = survival.GetWeaponDurability(equipped);
            if (durability <= 0) return;

            long nowMs = Environment.TickCount;
            RefreshViewport(nowMs);
            Draw(equipped, durability);
        }

        private static string GetEquippedWeaponId(Ped player)
        {
            try
            {
                var arg = new OutputArgument();
                Function.Call(Hash.GET_CURRENT_PED_WEAPON, player, arg, true);
                var hash = arg.GetResult<WeaponHash>();
                if (hash == WeaponHash.Unarmed) return string.Empty;
                var id = Core.WeaponNames.ToId(hash.ToString());
                if (string.IsNullOrEmpty(id)) return string.Empty;
                return id;
            }
            catch { return string.Empty; }
        }

        private SurvivalManager Survival()
        {
            try
            {
                if (_survivalManager == null)
                    _survivalManager = _context.Services.Resolve<SurvivalManager>();
                return _survivalManager;
            }
            catch { return null; }
        }

        private void Draw(string weaponId, double durability)
        {
            var theme = _theme;
            float s = theme.Scale;

            // Bar size.
            const float barW = 200f;
            const float barH = 12f;
            float x = 20f * s;
            float y = _hudViewportHeight - 80f * s;

            // Background panel.
            var panel = MenuGeometry.Panel(
                barW + 120f, barH + 32f, s,
                _hudViewportWidth, _hudViewportHeight, _hudSafeInsetX, _hudSafeInsetY);
            panel.X = x - 10f * s;
            panel.Y = y - 10f * s;
            MenuChrome.DrawPanel(theme, panel, "DURABILIDADE", "", "");

            // Label.
            var labelTxt = new TextElement(
                "Arma equipada",
                new PointF(x, panel.Y + 8f * s),
                0.25f * s, theme.Text,
                GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
            labelTxt.Draw();

            // Draw durability bar using block characters (█).
            int barLength = 20;
            int filled = (int)(durability / 100.0 * barLength);
            var barBg = new string('░', barLength);
            var barFill = new string('█', filled) + new string('░', barLength - filled);
            var fillColor = durability > 50
                ? Color.FromArgb(255, 100, 220, 100)   // green
                : durability > 25
                ? Color.FromArgb(255, 220, 220, 100)   // yellow
                : Color.FromArgb(255, 220, 80, 80);    // red

            var barBgTxt = new TextElement(
                barBg,
                new PointF(x, y + 20f * s),
                0.26f * s, Color.FromArgb(255, 80, 80, 80),
                GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
            barBgTxt.Draw();

            var barFillTxt = new TextElement(
                barFill,
                new PointF(x, y + 20f * s),
                0.26f * s, fillColor,
                GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
            barFillTxt.Draw();

            // Durability text.
            var pctTxt = new TextElement(
                $"{durability:F0}%",
                new PointF(x + barW * s + 8f * s, y + 20f * s),
                0.26f * s, fillColor,
                GTA.UI.Font.ChaletLondon, Alignment.Left, false, true);
            pctTxt.Draw();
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
                float safeZoneSize = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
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
                    Logger.Warning("WeaponDurabilityHud viewport detection failed; using 1280x720 defaults: {0}", ex.Message);
                    _viewportWarningLogged = true;
                }
            }
        }

        public void Shutdown() { }
    }
}
