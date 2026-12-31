using System;
using Extinction.Core;
using Extinction.Loot;
using Extinction.Survival;
using Extinction.World;
using GTA;

namespace Extinction.RotaVHud
{
    /// <summary>
    /// RotaV HUD integrado ao Extinction: desenha GPS (se o player tem o item GPS
    /// no inventário) e combustível (se dirigindo) acima do minimapa vanilla.
    /// Não tem toggle por tecla: é controlado pelo menu F10 (SystemMenuHud) e
    /// pelas condições de visibilidade (item GPS / dentro do veículo).
    ///
    /// Performance: o desenho roda EveryFrame (necessário para fluidez), mas a
    /// amostragem de localização e o cálculo de bounds do minimapa são feitos
    /// no máximo a cada 250 ms, com cache entre frames. Isso evita chamar
    /// natives de tela/safezone/zona/rua a cada frame.
    /// </summary>
    public sealed class RotaVHudManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly RotaVHudConfig _config = new RotaVHudConfig();

        private VehicleFuelManager _fuelManager;
        private SurvivalManager _survivalManager;
        private bool _enabledByMenu = true; // desligado pelo F10 via SystemMenuHud

        // Cache de estado (atualizado a cada ~250 ms, não a cada frame).
        private MinimapBounds _mapCache;
        private LocationSnapshot _locCache;
        private long _mapCacheResX = -1;
        private long _mapCacheResY = -1;
        private long _lastStateUpdateMs;
        private const long StateUpdateIntervalMs = 250;

        public RotaVHudManager(GameContext context) { _context = context; }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        public bool Visible
        {
            get => _enabledByMenu && _config.Enabled;
            set => _enabledByMenu = value;
        }

        private Logger Logger => _context.Logger;

        public void Initialize()
        {
            var cfg = _context.Configuration;

            // Lê as seções [RotaVHud], [RotaVGps], [RotaVFuel] do extinction.ini
            _config.Enabled = cfg.GetBool("RotaVHud", "Enabled", true);
            _config.GapAboveMinimapPx = (float)cfg.GetDouble("RotaVHud", "GapAboveMinimapPx", 8.0);

            _config.GpsEnabled = cfg.GetBool("RotaVGps", "Enabled", true);
            _config.ShowCityName = cfg.GetBool("RotaVGps", "ShowCityName", true);
            _config.ShowZoneName = cfg.GetBool("RotaVGps", "ShowZoneName", true);
            _config.ShowStreetName = cfg.GetBool("RotaVGps", "ShowStreetName", true);
            _config.ShowCompass = cfg.GetBool("RotaVGps", "ShowCompass", true);
            _config.ShowCoordinates = cfg.GetBool("RotaVGps", "ShowCoordinates", true);
            _config.ShowWaypoint = cfg.GetBool("RotaVGps", "ShowWaypoint", true);

            _config.FuelEnabled = cfg.GetBool("RotaVFuel", "Enabled", true);
            string style = cfg.GetString("RotaVFuel", "Style", "bar");
            _config.SegmentedFuelBar = string.Equals(style, "compact", StringComparison.OrdinalIgnoreCase);
            _config.LowThreshold = (float)cfg.GetDouble("RotaVFuel", "LowThreshold", 25.0);
            _config.CriticalThreshold = (float)cfg.GetDouble("RotaVFuel", "CriticalThreshold", 12.0);
            _config.ShowFuelPercentage = cfg.GetBool("RotaVFuel", "ShowPercentage", true);
            _config.ShowRange = cfg.GetBool("RotaVFuel", "ShowRange", true);
            _config.ShowWarningText = cfg.GetBool("RotaVFuel", "ShowWarningText", true);
            _config.ShowVehicleLabel = cfg.GetBool("RotaVFuel", "ShowVehicleLabel", true);
            _config.ShowSpeed = cfg.GetBool("RotaVFuel", "ShowSpeed", true);
            _config.ShowGear = cfg.GetBool("RotaVFuel", "ShowGear", true);
            _config.UseMph = cfg.GetBool("RotaVFuel", "UseMph", false);

            _fuelManager = _context.Services.Resolve<VehicleFuelManager>();
            _survivalManager = _context.Services.Resolve<SurvivalManager>();

            Logger.Info("RotaV HUD initialized (enabled={0}, gps={1}, fuel={2}).",
                _config.Enabled, _config.GpsEnabled, _config.FuelEnabled);
        }

        public void Tick()
        {
            if (!Visible) return;

            try
            {
                var nowMs = (long)Environment.TickCount;

                // Atualiza estado (localização + minimapa) no máximo a cada 250 ms.
                if (nowMs - _lastStateUpdateMs >= StateUpdateIntervalMs)
                {
                    _lastStateUpdateMs = nowMs;
                    UpdateState();
                }

                // Desenho a cada frame usando dados em cache (barato).
                DrawCached();
            }
            catch (Exception ex)
            {
                // Desenho de HUD é best-effort: nunca quebra o gameplay
                _context.Logger.Debug("RotaV HUD tick failed: {0}", ex.Message);
            }
        }

        /// <summary>
        /// Atualiza o cache de localização e minimapa. Chamado no máximo a cada
        /// 250 ms para evitar natives caros a cada frame.
        /// </summary>
        private void UpdateState()
        {
            try
            {
                var player = GamePlayer.TryGetPed(_context.Logger);
                if (player == null || !player.Exists()) return;

                bool isInVehicle = player.IsInVehicle();
                Vehicle veh = isInVehicle ? player.CurrentVehicle : null;
                bool isDriving = veh != null && veh.Exists() && veh.Driver == player;

                Entity locationEntity = isDriving ? (Entity)veh : player;
                _mapCache = MinimapAnchor.GetBounds();
                _locCache = LocationProvider.Sample(locationEntity, _config.UseMph);

                // Lembre a resolução para saber quando invalidar o cache de minimapa.
                _mapCacheResX = _mapCache.ResX;
                _mapCacheResY = _mapCache.ResY;
            }
            catch (Exception ex)
            {
                _context.Logger.Debug("RotaV HUD state update failed: {0}", ex.Message);
            }
        }

        /// <summary>
        /// Desenha o HUD usando o cache de estado. Executa a cada frame (EveryFrame)
        /// mas apenas faz chamadas de desenho nativas (baratas) sem scans de mundo.
        /// </summary>
        private void DrawCached()
        {
            try
            {
                var player = GamePlayer.TryGetPed(_context.Logger);
                if (player == null || !player.Exists()) return;

                bool isInVehicle = player.IsInVehicle();
                Vehicle veh = isInVehicle ? player.CurrentVehicle : null;
                bool isDriving = veh != null && veh.Exists() && veh.Driver == player;
                bool isBicycle = isDriving && veh.ClassType == VehicleClass.Cycles;
                bool showFuelNow = isDriving && !isBicycle;

                // GPS só se o player tem o item "GPS" no inventário
                bool hasGpsItem = _survivalManager != null &&
                    _survivalManager.Inventory.Get("GPS") > 0;

                if (!hasGpsItem && !showFuelNow) return;

                float fuelPct = 0f;
                float speedDisplay = 0f;

                if (showFuelNow && _fuelManager != null)
                {
                    float speedKmh = veh.Speed * 3.6f;
                    speedDisplay = veh.Speed * (_config.UseMph ? 2.23694f : 3.6f);

                    if (_fuelManager.TryGetPlayerFuel(out double fraction))
                    {
                        fuelPct = (float)Math.Max(0.0, Math.Min(1.0, fraction)) * 100f;
                    }
                }

                HudRenderer.Draw(_config, _mapCache, _locCache, veh, fuelPct, speedDisplay, showFuelNow);
            }
            catch (Exception ex)
            {
                _context.Logger.Debug("RotaV HUD draw failed: {0}", ex.Message);
            }
        }

        public void Shutdown()
        {
            Visible = false;
        }
    }
}
