using System;
using System.Drawing;
using System.Globalization;

namespace Extinction.RotaVHud
{
    /// <summary>
    /// Regras puras de exibição do RotaV HUD: cor da barra de combustível por nível,
    /// texto de aviso, estimativa de autonomia e formatação de distância.
    /// Sem tipos GTA — totalmente testável por xUnit.
    /// </summary>
    public static class RotaVHudPolicy
    {
        /// <summary>Cor da barra de combustível conforme o percentual.</summary>
        public static Color BarColor(float fuelPct, float lowThreshold, float criticalThreshold,
            Color colorFull, Color colorMid, Color colorLow)
        {
            if (fuelPct <= criticalThreshold) return colorLow;
            if (fuelPct <= lowThreshold) return colorMid;
            return colorFull;
        }

        /// <summary>Título da seção de combustível com prefixo de aviso quando aplicável.</summary>
        public static string FuelTitle(string vehicleLabel, bool showVehicleLabel, bool showWarningText,
            float fuelPct, float lowThreshold, float criticalThreshold, Color barColor,
            out Color textColor)
        {
            var title = showVehicleLabel ? vehicleLabel : "Combustível";
            textColor = Color.White;

            if (showWarningText && fuelPct <= criticalThreshold)
            {
                title = "RESERVA • " + title;
                textColor = barColor;
            }
            else if (showWarningText && fuelPct <= lowThreshold)
            {
                title = "BAIXO • " + title;
                textColor = barColor;
            }

            return title;
        }

        /// <summary>Estimativa de autonomia em km (ou mi se useMph).</summary>
        public static int EstimatedRange(float fuelPct, bool useMph)
        {
            var km = (int)(fuelPct * 4.2f);
            return useMph ? (int)(km / 1.60934f) : km;
        }

        /// <summary>Formata distância do waypoint.</summary>
        public static string FormatWaypointDistance(float distMeters, bool useMph)
        {
            if (useMph)
                return $"{(distMeters / 1609.34f).ToString("0.0", CultureInfo.InvariantCulture)} mi";
            return distMeters >= 1000f
                ? $"{(distMeters / 1000f).ToString("0.0", CultureInfo.InvariantCulture)} km"
                : $"{(int)distMeters} m";
        }

        /// <summary>Ponto cardeal a partir do heading (graus).</summary>
        public static string Compass(float headingDeg)
        {
            var dirs = new[] { "N", "NE", "L", "SE", "S", "SO", "O", "NO" };
            var deg = (360f - headingDeg) % 360f;
            return dirs[((int)Math.Round(deg / 45f)) % 8];
        }

        /// <summary>Nome da cidade por coordenada (heurística do mapa).</summary>
        public static string ResolveCity(float x, float y)
        {
            if (y > 5200f) return "Paleto Bay";
            if (y > 3600f && x > 1200f) return "Grapeseed";
            if (y > 2800f && x > 900f) return "Sandy Shores";
            if (y > 1250f && x < -2200f) return "Chumash";
            if (y > 1200f) return "Blaine County";
            return "Los Santos";
        }
    }
}
