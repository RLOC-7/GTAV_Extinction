using System;
using System.Drawing;
using System.Globalization;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.RotaVHud
{
    /// <summary>
    /// Renderiza o HUD RotaV (GPS + combustível) integrado acima do minimapa
    /// vanilla, com a mesma largura em qualquer resolução (16:9, 16:10, ultrawide).
    /// Apenas desenha — não gerencia estado de jogo.
    /// </summary>
    public static class HudRenderer
    {
        public static void Draw(
            RotaVHudConfig cfg,
            MinimapBounds map,
            LocationSnapshot loc,
            Vehicle veh,
            float fuelPct,
            float speedDisplay,
            bool showFuelNow)
        {
            float px = 1.0f / map.ResX;
            float py = 1.0f / map.ResY;
            float gapY = cfg.GapAboveMinimapPx * py;
            float padX = 0.0045f;

            bool drawFuelNow = cfg.FuelEnabled && showFuelNow && veh != null;

            float gpsH = 0f;
            if (cfg.GpsEnabled)
            {
                if (cfg.ShowCityName || cfg.ShowCompass) gpsH += 0.021f;
                if (cfg.ShowStreetName) gpsH += 0.018f;
                if (cfg.ShowCoordinates) gpsH += 0.018f;
                gpsH += 0.008f;
            }

            float fuelH = drawFuelNow ? 0.050f : 0f;
            float accentH = 0.0024f;
            float totalH = gpsH + fuelH + accentH;
            if (gpsH + fuelH <= 0f) return;

            float x = map.LeftX;
            float w = map.Width;
            float topY = map.TopY - gapY - totalH;
            float cx = x + w / 2f;

            // Borda externa fina de 1px
            DrawRect(cx, topY + totalH / 2f, w + px * 2f, totalH + py * 2f, Color.FromArgb(60, 255, 255, 255));

            if (cfg.GpsEnabled)
            {
                DrawGpsSection(cfg, loc, x, topY, w, gpsH, cx, padX, py);
            }

            if (drawFuelNow)
            {
                DrawFuelSection(cfg, veh, fuelPct, speedDisplay, x, topY + gpsH, w, fuelH, cx, padX, px, py);
            }

            // Linha de destaque inferior separada abaixo do texto
            DrawRect(cx, topY + gpsH + fuelH + accentH / 2f, w, accentH, cfg.GpsAccent);
        }

        private static void DrawGpsSection(
            RotaVHudConfig cfg,
            LocationSnapshot loc,
            float x,
            float topY,
            float w,
            float gpsH,
            float cx,
            float padX,
            float py)
        {
            DrawRect(cx, topY + gpsH / 2f, w, gpsH, cfg.GpsBg);
            float lineY = topY + 0.004f;

            if (cfg.ShowCityName)
                DrawText($"{loc.City} • {loc.Zone}", x + padX, lineY, 0.26f, Color.White, Alignment.Left);
            if (cfg.ShowCompass)
                DrawText(loc.Compass, x + w - padX, lineY, 0.25f, cfg.GpsAccent, Alignment.Right);
            if (cfg.ShowCityName || cfg.ShowCompass) lineY += 0.020f;

            if (cfg.ShowStreetName)
            {
                DrawText(loc.Street, x + padX, lineY, 0.23f, Color.FromArgb(228, 226, 232, 240), Alignment.Left);
                if (loc.HasWaypoint)
                    DrawText(loc.WaypointDistanceText, x + w - padX, lineY, 0.22f, cfg.GpsAccent, Alignment.Right);
                lineY += 0.018f;
            }

            if (cfg.ShowCoordinates)
            {
                DrawRect(cx, lineY - 0.0005f, w - padX * 2f, py, Color.FromArgb(26, 255, 255, 255));
                string coords = $"X {loc.Position.X.ToString("0", CultureInfo.InvariantCulture)}  Y {loc.Position.Y.ToString("0", CultureInfo.InvariantCulture)}  Z {loc.Position.Z.ToString("0.0", CultureInfo.InvariantCulture)}";
                DrawText(coords, x + padX, lineY + 0.001f, 0.20f, Color.FromArgb(215, 203, 213, 225), Alignment.Left);
                if (cfg.ShowCompass)
                    DrawText($"{loc.HeadingDeg}°", x + w - padX, lineY + 0.001f, 0.20f, Color.FromArgb(180, 148, 163, 184), Alignment.Right);
            }
        }

        private static void DrawFuelSection(
            RotaVHudConfig cfg,
            Vehicle veh,
            float fuelPct,
            float speedDisplay,
            float x,
            float fy,
            float w,
            float fuelH,
            float cx,
            float padX,
            float px,
            float py)
        {
            DrawRect(cx, fy + fuelH / 2f, w, fuelH, cfg.FuelBg);
            DrawRect(cx, fy, w, py, Color.FromArgb(40, 255, 255, 255));

            Color barColor = RotaVHudPolicy.BarColor(fuelPct, cfg.LowThreshold, cfg.CriticalThreshold,
                cfg.ColorFull, cfg.ColorMid, cfg.ColorLow);

            Color textColor;
            string title = RotaVHudPolicy.FuelTitle(
                cfg.ShowVehicleLabel ? veh.LocalizedName : "Combustível",
                cfg.ShowVehicleLabel, cfg.ShowWarningText,
                fuelPct, cfg.LowThreshold, cfg.CriticalThreshold, barColor, out textColor);

            DrawText(title, x + padX, fy + 0.0035f, 0.23f, textColor, Alignment.Left);
            if (cfg.ShowFuelPercentage)
                DrawText($"{(int)fuelPct}%", x + w - padX, fy + 0.0035f, 0.23f, Color.White, Alignment.Right);

            float trackW = w - (padX * 2f);
            float trackH = 0.0068f;
            float trackY = fy + 0.022f;

            if (cfg.SegmentedFuelBar)
            {
                const int segments = 12;
                int filled = (int)Math.Round((fuelPct / 100f) * segments);
                float gap = 0.0012f;
                float segW = (trackW - gap * (segments - 1)) / segments;
                for (int i = 0; i < segments; i++)
                {
                    float sx = x + padX + segW / 2f + i * (segW + gap);
                    Color c = i < filled ? barColor : Color.FromArgb(42, 255, 255, 255);
                    DrawRect(sx, trackY, segW, trackH, c);
                }
            }
            else
            {
                float fillW = trackW * (fuelPct / 100f);
                DrawRect(x + padX + trackW / 2f, trackY, trackW, trackH, Color.FromArgb(62, 255, 255, 255));
                if (fillW > 0.0005f)
                    DrawRect(x + padX + fillW / 2f, trackY, fillW, trackH, barColor);
                for (int t = 1; t <= 3; t++)
                {
                    float tx = x + padX + trackW * (t * 0.25f);
                    DrawRect(tx, trackY, px, trackH, Color.FromArgb(145, 0, 0, 0));
                }
            }

            // Rodapé bem espaçado acima da linha de destaque
            float footerY = fy + 0.028f;

            if (cfg.ShowRange)
            {
                int estRange = RotaVHudPolicy.EstimatedRange(fuelPct, cfg.UseMph);
                string unit = cfg.UseMph ? "mi" : "km";
                DrawText($"Aut. {estRange} {unit}", x + padX, footerY, 0.20f, Color.FromArgb(215, 203, 213, 225), Alignment.Left);
            }

            if (cfg.ShowSpeed || cfg.ShowGear)
            {
                string gearStr = cfg.ShowGear
                    ? (veh.Speed < 0.4f ? "N" : (veh.CurrentGear == 0 ? "R" : "M" + veh.CurrentGear))
                    : "";
                string speedStr = cfg.ShowSpeed ? $"{(int)speedDisplay} {(cfg.UseMph ? "MPH" : "KM/H")}" : "";
                string rightTxt = (cfg.ShowGear && cfg.ShowSpeed) ? $"{gearStr}  {speedStr}" : (gearStr + speedStr);
                DrawText(rightTxt, x + w - padX, footerY, 0.20f, Color.White, Alignment.Right);
            }
        }

        private static void DrawRect(float x, float y, float w, float h, Color color)
        {
            Function.Call(Hash.DRAW_RECT, x, y, w, h, color.R, color.G, color.B, color.A);
        }

        private static void DrawText(string text, float x, float y, float scale, Color color, Alignment align)
        {
            Function.Call(Hash.SET_TEXT_FONT, 4);
            Function.Call(Hash.SET_TEXT_SCALE, scale, scale);
            Function.Call(Hash.SET_TEXT_COLOUR, color.R, color.G, color.B, color.A);
            Function.Call(Hash.SET_TEXT_DROP_SHADOW);
            if (align == Alignment.Center) Function.Call(Hash.SET_TEXT_CENTRE, true);
            if (align == Alignment.Right)
            {
                Function.Call(Hash.SET_TEXT_RIGHT_JUSTIFY, true);
                Function.Call(Hash.SET_TEXT_WRAP, 0.0f, x);
            }
            Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
        }
    }
}
