using System;
using System.Drawing;

namespace Extinction.RotaVHud
{
    /// <summary>
    /// Configuração pura de exibição do RotaV HUD (GPS + combustível acima do minimapa).
    /// Carregada de <see cref="Extinction.Core.Configuration"/> sem tipos GTA.
    /// </summary>
    public sealed class RotaVHudConfig
    {
        public bool Enabled = true;
        public float GapAboveMinimapPx = 8f;

        // GPS
        public bool GpsEnabled = true;
        public bool ShowCityName = true;
        public bool ShowZoneName = true;
        public bool ShowStreetName = true;
        public bool ShowCompass = true;
        public bool ShowCoordinates = true;
        public bool ShowWaypoint = true;

        // Combustível
        public bool FuelEnabled = true;
        public bool SegmentedFuelBar = false;
        public float LowThreshold = 25f;
        public float CriticalThreshold = 12f;
        public bool ShowFuelPercentage = true;
        public bool ShowRange = true;
        public bool ShowWarningText = true;
        public bool ShowVehicleLabel = true;
        public bool ShowSpeed = true;
        public bool ShowGear = true;
        public bool UseMph = false;

        // Cores
        public Color GpsBg = Color.FromArgb(230, 12, 15, 20);
        public Color GpsAccent = Color.FromArgb(255, 245, 158, 11);
        public Color FuelBg = Color.FromArgb(202, 12, 15, 20);
        public Color ColorFull = Color.FromArgb(255, 34, 197, 94);
        public Color ColorMid = Color.FromArgb(255, 245, 158, 11);
        public Color ColorLow = Color.FromArgb(255, 239, 68, 68);
    }
}
