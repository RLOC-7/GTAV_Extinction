using System;
using System.Drawing;
using Extinction.Core;
using Extinction.UI;
using Extinction.Zones;
using GTA;
using GTA.UI;

namespace Extinction.Survival
{
    public sealed class GpsHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private GpsHudConfig _config = new GpsHudConfig();
        private MenuTheme _theme = MenuTheme.Default();
        private SurvivalManager _survival;
        private ZoneManager _zones;
        private float _hudSafeInsetX;
        private float _hudSafeInsetY;
        private long _lastViewportRefreshMs;
        private bool _viewportReady;
        private bool _viewportWarningLogged;

        public GpsHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _theme = MenuTheme.FromConfig(cfg);
            _config = new GpsHudConfig
            {
                Enabled = cfg.GetBool("Gps", "Enabled", true),
                Scale = (float)cfg.GetDouble("Gps", "Scale", 0.8),
                Opacity = cfg.GetInt("Gps", "Opacity", 220),
                OffsetX = (float)cfg.GetDouble("Gps", "OffsetX", 0.0),
                OffsetY = (float)cfg.GetDouble("Gps", "OffsetY", 0.0),
                ShowZone = cfg.GetBool("Gps", "ShowZone", true),
                ShowThreat = cfg.GetBool("Gps", "ShowThreat", true),
                ShowHeading = cfg.GetBool("Gps", "ShowHeading", true),
                Decimals = cfg.GetInt("Gps", "Decimals", 0)
            };
            _config.Scale = Math.Max(0.5f, Math.Min(2f, _config.Scale));
            _config.Opacity = Math.Max(0, Math.Min(255, _config.Opacity));
            _config.Decimals = Math.Max(0, Math.Min(1, _config.Decimals));
            Logger.Info("GPS HUD initialized (enabled={0}, scale={1:F2}).", _config.Enabled, _config.Scale);
        }

        public void Tick()
        {
            if (!_config.Enabled) return;
            try
            {
                if (_survival == null) _survival = _context.Services.Resolve<SurvivalManager>();
                if (_survival == null || !_survival.HasGps) return;
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return;
                RefreshViewport(Environment.TickCount);
                var p = player.Position;
                string zone = "Wilderness";
                ZoneThreat threat = ZoneThreat.Low;
                try
                {
                    if (_zones == null) _zones = _context.Services.Resolve<ZoneManager>();
                    if (_zones != null)
                    {
                        zone = _zones.CurrentZoneName;
                        threat = _zones.CurrentThreat;
                    }
                }
                catch { }
                string text = GpsPolicy.Format(p.X, p.Y, p.Z, zone, threat, _config.ShowZone, _config.ShowThreat, _config.Decimals);
                if (_config.ShowHeading)
                {
                    try { text += " H: " + (int)Math.Round(player.Heading) + "o"; } catch { }
                }
                var pos = GpsPolicy.GpsLayout(
                    _config.OffsetX, _config.OffsetY, _hudSafeInsetX, _hudSafeInsetY);
                float textScale = 0.20f * _config.Scale;
                float panelWidth = Math.Min(
                    480f * _config.Scale,
                    Math.Max(170f * _config.Scale, text.Length * 6.5f * _config.Scale + 20f * _config.Scale));
                var panel = new RectangleF(
                    pos.X - 6f * _config.Scale,
                    pos.Y - 4f * _config.Scale,
                    panelWidth,
                    26f * _config.Scale);
                MenuChrome.DrawCompactPanel(_theme, panel);
                var textPosition = new PointF(pos.X + 3f * _config.Scale, pos.Y + 1f * _config.Scale);
                new TextElement(text, textPosition, textScale, MenuTheme.WithOpacity(_theme.Text, _config.Opacity),
                    GTA.UI.Font.ChaletLondon, Alignment.Left, true, true).Draw();
            }
            catch { }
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
                _hudSafeInsetX = safeInsets.X;
                _hudSafeInsetY = safeInsets.Y;
            }
            catch (Exception ex)
            {
                if (!_viewportWarningLogged)
                {
                    Logger.Warning("GPS viewport detection failed; using 1280x720 defaults: {0}", ex.Message);
                    _viewportWarningLogged = true;
                }
            }
        }

        public void Shutdown() { }
    }
}
