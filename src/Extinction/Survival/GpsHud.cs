using System;
using System.Drawing;
using Extinction.Core;
using Extinction.Zones;
using GTA;
using GTA.UI;

namespace Extinction.Survival
{
    public sealed class GpsHud : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private GpsHudConfig _config = new GpsHudConfig();
        private SurvivalManager _survival;
        private ZoneManager _zones;

        public GpsHud(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;
            _config = new GpsHudConfig
            {
                Enabled = cfg.GetBool("Gps", "Enabled", true),
                Scale = (float)cfg.GetDouble("Gps", "Scale", 1.0),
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
                var pos = GpsPolicy.GpsLayout(_config.Scale, _config.OffsetX, _config.OffsetY);
                float textScale = 0.22f * _config.Scale;
                new TextElement(text, pos, textScale, Color.FromArgb(_config.Opacity, 240, 240, 240), GTA.UI.Font.ChaletLondon, Alignment.Left, true, true).Draw();
            }
            catch { }
        }

        public void Shutdown() { }
    }
}
