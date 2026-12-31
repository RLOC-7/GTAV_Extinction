using System;
using System.Collections.Generic;
using System.Drawing;
using Extinction.Core;
using Extinction.Loot;
using Extinction.UI;
using GTA;
using GTA.Native;
using GTA.UI;
using Font = GTA.UI.Font;

namespace Extinction.Survival
{
    /// <summary>
    /// HUD estilo RotaV HUD Studio integrado ao sistema existente do Extinction.
    /// Desenha GPS e medidor de combustível usando natives SHVDN (DRAW_RECT / SET_TEXT_*)
    /// com coordenadas 0-1, calculando a âncora do minimapa vanilla.
    ///
    /// Regras de visibilidade:
    ///  - GPS: apenas quando o player tem o item GPS (SurvivalManager.HasGps),
    ///    funcionando tanto a pé quanto dentro de veículo.
    ///  - Combustível: apenas dentro de um veículo com combustível.
    ///  - Controlado exclusivamente pelo menu F10 (HUD > GPS + Combustível),
    ///    sem tecla F7.
    ///
    /// GPS e combustível ficam grudados acima do minimapa vanilla com mesma largura,
    /// independentemente da resolução (16:9, 16:10, ultrawide).
    ///
    /// Todas as configurações vêm de [RotaVHud] no extinction.ini com defaults
    /// embutidos - não requer arquivos externos.
    /// </summary>
    public sealed class GpsHud : FrontendHudBase, IGameSystem, IFrequencyTickable
    {
        private SurvivalManager _survivalManager;
        private World.VehicleFuelManager _fuelManager;

        private bool _enabled = true;

        private string _lastCity = string.Empty;
        private string _lastZone = string.Empty;
        private string _lastStreet = string.Empty;
        private long _lastZoneUpdateMs;

        public bool IsOpen => _enabled;

        public GpsHud(GameContext context) : base(context) { }

        public TickFrequency TickFrequency => TickFrequency.EveryFrame;

        protected override InventoryManager InventoryManager()
        {
            // O GpsHud não usa inventário.
            return null;
        }

        public void Initialize()
        {
            var cfg = Context.Configuration;
            _enabled = cfg.GetBool("RotaVHud", "Enabled", true);
            Context.Logger.Info("GPS HUD initialized (enabled={0}).", _enabled);
        }

        public void Shutdown() { }

        /// <summary>
        /// Alterna a visibilidade do HUD GPS + Combustível (chamado pelo menu F10).
        /// </summary>
        public void Toggle()
        {
            _enabled = !_enabled;
            Context.Logger.Info("GPS HUD {0}.", _enabled ? "ativado" : "desativado");
        }

        public void Tick()
        {
            if (!_enabled) return;

            try
            {
                var player = GamePlayer.TryGetPed();
                if (player == null || !player.Exists() || player.IsDead) return;

                _survivalManager ??= Context.Services.Resolve<SurvivalManager>();
                _fuelManager ??= Context.Services.Resolve<World.VehicleFuelManager>();

                bool hasGps = _survivalManager != null && _survivalManager.HasGps;
                bool inVehicle = player.IsInVehicle();
                Vehicle vehicle = null;

                // Só acessa o veículo se realmente estiver dentro de um
                if (inVehicle)
                {
                    vehicle = player.CurrentVehicle;
                    if (vehicle == null || !vehicle.Exists())
                    {
                        inVehicle = false;
                        vehicle = null;
                    }
                }

                // Não desenha nada se não tem GPS e não está em veículo válido
                if (!hasGps && !inVehicle) return;

                DrawHud(hasGps, inVehicle, vehicle);
            }
            catch (Exception ex)
            {
                Context.Logger?.Error("GpsHud.Tick falhou: {0}", ex.Message);
            }
        }

        private void DrawHud(bool hasGps, bool inVehicle, Vehicle vehicle)
        {
            // Se não tem GPS e não está em veículo, não desenha nada
            if (!hasGps && vehicle == null) return;

            // Se tem GPS mas não tem veículo, desenha apenas GPS (a pé)
            if (hasGps && vehicle == null)
            {
                DrawGpsPanelOnFoot();
                return;
            }

            // Se está em veículo (com ou sem GPS)
            if (vehicle == null || !vehicle.Exists()) return;

            // Calcula a âncora do minimapa vanilla (mesmo método do estúdio).
            var map = GetVanillaMinimapAnchor();
            float px = 1.0f / map.ResX;
            float py = 1.0f / map.ResY;
            float gapY = 8f * py; // 8px acima do minimapa (conforme estúdio)
            float padX = 0.0045f;

            bool drawFuel = inVehicle && vehicle != null && vehicle.Exists();

            float gpsH = 0f;
            if (hasGps)
            {
                gpsH += 0.020f; // cidade/bairro + bússola
                gpsH += 0.017f; // rua + distância waypoint
                gpsH += 0.017f; // coordenadas X Y Z
                gpsH += 0.008f; // espaço adicional
            }

            float fuelH = drawFuel ? 0.047f : 0f;
            float accentH = 0.0024f;
            float totalH = gpsH + fuelH + accentH;
            if (gpsH + fuelH <= 0f) return;

            float x = map.LeftX;
            float w = map.Width;
            float topY = map.TopY - gapY - totalH;
            float cx = x + w / 2f;

            // Borda externa fina de 1px (fundo do bloco)
            DrawRect(cx, topY + totalH / 2f, w + px * 2f, totalH + py * 2f, Color.FromArgb(60, 255, 255, 255));

            // GPS
            if (hasGps)
            {
                DrawGpsPanel(cx, topY, w, gpsH, padX, py, vehicle);
            }

            // Combustível
            if (drawFuel)
            {
                float fuel = GetFuelPercent(vehicle);
                DrawFuelBar(cx, topY + gpsH, w, fuelH, padX, px, py, vehicle, fuel);
            }

            // Linha de destaque inferior encostada no topo do minimapa vanilla
            DrawRect(cx, topY + gpsH + fuelH + accentH / 2f, w, accentH, _theme.Accent);
        }

        private void DrawGpsPanelOnFoot()
        {
            // GPS a pé - desenha apenas GPS, sem combustível
            var player = Game.Player.Character;
            if (player == null || !player.Exists()) return;

            var map = GetVanillaMinimapAnchor();
            float px = 1.0f / map.ResX;
            float py = 1.0f / map.ResY;
            float gapY = 8f * py;
            float padX = 0.0045f;

            float gpsH = 0.020f + 0.017f + 0.017f + 0.008f;
            float totalH = gpsH;
            if (totalH <= 0f) return;

            float x = map.LeftX;
            float w = map.Width;
            float topY = map.TopY - gapY - totalH;
            float cx = x + w / 2f;

            // Borda externa fina de 1px
            DrawRect(cx, topY + totalH / 2f, w + px * 2f, totalH + py * 2f, Color.FromArgb(60, 255, 255, 255));

            // Fundo do GPS
            DrawRect(cx, topY + gpsH / 2f, w, gpsH, Color.FromArgb(230, 12, 15, 20));
            DrawRect(cx, topY, w, gpsH, Color.FromArgb(145, 0, 0, 0)); // borda interna sutil

            // Atualiza textos
            UpdateZoneText();

            float lineY = topY + 0.004f;

            // Cidade + Zona (linha 1)
            if (!string.IsNullOrEmpty(_lastCity) || !string.IsNullOrEmpty(_lastZone))
            {
                string label = string.IsNullOrEmpty(_lastCity) || string.IsNullOrEmpty(_lastZone)
                    ? _lastCity + _lastZone
                    : _lastCity + " · " + _lastZone;
                DrawText(label, cx - w / 2f + padX, topY + lineY, 0.25f,
                    _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
                lineY += 0.019f;
            }

            // Bússola (direita, linha 1)
            string compass = GetCompass(player.Heading);
            DrawText(compass, cx + w / 2f - padX, topY + 0.003f, 0.24f, _theme.Accent, Font.ChaletLondon, Alignment.Right);
            if (!string.IsNullOrEmpty(_lastCity) || !string.IsNullOrEmpty(_lastZone)) lineY += 0.019f;

            // Rua (linha 2)
            if (!string.IsNullOrEmpty(_lastStreet))
            {
                DrawText(_lastStreet, cx - w / 2f + padX, topY + lineY, 0.22f,
                    Color.FromArgb(225, 226, 232, 240), Font.ChaletLondon, Alignment.Left);
                lineY += 0.017f;
            }

            // Coordenadas X Y Z (linha 3)
            var p = player.Position;
            string coords = $"X {(int)p.X}  Y {(int)p.Y}  Z {p.Z:0.0}";
            DrawText(coords, cx - w / 2f + padX, topY + lineY, 0.19f,
                Color.FromArgb(215, 203, 213, 225), Font.ChaletLondon, Alignment.Left);
            DrawText(((int)player.Heading) + "°", cx + w / 2f - padX, topY + lineY, 0.19f,
                Color.FromArgb(180, 148, 163, 184), Font.ChaletLondon, Alignment.Right);

            // Velocidade (linha 4, direita)
            string speedTxt = ((int)(player.Speed * 3.6f)) + " KM/H";
            DrawText(speedTxt, cx + w / 2f - padX, topY + gpsH - 0.014f, 0.21f, _theme.Text, Font.ChaletLondon, Alignment.Right);

            // Linha de destaque inferior
            DrawRect(cx, topY + gpsH - 0.001f, w, 0.0022f, _theme.Accent);
        }

        private void DrawGpsPanel(float cx, float topY, float w, float gpsH, float padX, float py, Vehicle vehicle)
        {
            // Segurança: se não tem veículo válido, não desenha GPS
            if (vehicle == null || !vehicle.Exists()) return;

            // Fundo do GPS (mesmo do estúdio)
            DrawRect(cx, topY + gpsH / 2f, w, gpsH, Color.FromArgb(230, 12, 15, 20));
            DrawRect(cx, topY, w, gpsH, Color.FromArgb(145, 0, 0, 0)); // borda interna sutil
            float lineY = topY + 0.004f;

            // Atualiza textos de zona/rua (throttle)
            UpdateZoneText();

            // Cidade + Zona (linha 1)
            if (!string.IsNullOrEmpty(_lastCity) || !string.IsNullOrEmpty(_lastZone))
            {
                string label = string.IsNullOrEmpty(_lastCity) || string.IsNullOrEmpty(_lastZone)
                    ? _lastCity + _lastZone
                    : _lastCity + " · " + _lastZone;
                DrawText(label, cx - w / 2f + padX, topY + lineY, 0.25f,
                    _theme.Text, Font.ChaletComprimeCologne, Alignment.Left);
                lineY += 0.019f;
            }

            // Bússola (direita, linha 1)
            string compass = GetCompass(vehicle.Heading);
            DrawText(compass, cx + w / 2f - padX, topY + 0.003f, 0.24f, _theme.Accent, Font.ChaletLondon, Alignment.Right);
            if (!string.IsNullOrEmpty(_lastCity) || !string.IsNullOrEmpty(_lastZone)) lineY += 0.019f;

            // Rua (linha 2)
            if (!string.IsNullOrEmpty(_lastStreet))
            {
                DrawText(_lastStreet, cx - w / 2f + padX, topY + lineY, 0.22f,
                    Color.FromArgb(225, 226, 232, 240), Font.ChaletLondon, Alignment.Left);

                float dist = 0f;
                if (Game.IsWaypointActive)
                {
                    dist = vehicle.Position.DistanceTo(GTA.World.WaypointPosition);
                    string distTxt = dist >= 1000f
                        ? (dist / 1000f).ToString("0.0") + " km"
                        : ((int)dist) + " m";
                    DrawText(distTxt, cx + w / 2f - padX, topY + lineY, 0.21f, _theme.Accent, Font.ChaletLondon, Alignment.Right);
                }
                lineY += 0.017f;
            }

            // Coordenadas X Y Z (linha 3)
            var p = vehicle.Position;
            string coords = $"X {(int)p.X}  Y {(int)p.Y}  Z {p.Z:0.0}";
            DrawText(coords, cx - w / 2f + padX, topY + lineY, 0.19f,
                Color.FromArgb(215, 203, 213, 225), Font.ChaletLondon, Alignment.Left);
            DrawText(((int)vehicle.Heading) + "°", cx + w / 2f - padX, topY + lineY, 0.19f,
                Color.FromArgb(180, 148, 163, 184), Font.ChaletLondon, Alignment.Right);

            // Velocidade (linha 4, direita)
            string speedTxt = ((int)(vehicle.Speed * 3.6f)) + " KM/H";
            DrawText(speedTxt, cx + w / 2f - padX, topY + gpsH - 0.014f, 0.21f, _theme.Text, Font.ChaletLondon, Alignment.Right);
        }

        private void DrawFuelBar(float cx, float fy, float w, float fuelH, float padX, float px, float py, Vehicle vehicle, float fuelPct)
        {
            // Segurança
            if (vehicle == null || !vehicle.Exists()) return;

            // Fundo da barra de combustível
            DrawRect(cx, fy + fuelH / 2f, w, fuelH, Color.FromArgb(202, 12, 15, 20));
            DrawRect(cx, fy, w, py, Color.FromArgb(40, 255, 255, 255));

            // Cor da barra por nível
            Color barColor = fuelPct <= 10f ? Color.FromArgb(255, 239, 68, 68)
                : (fuelPct <= 25f ? Color.FromArgb(255, 245, 158, 11)
                : Color.FromArgb(255, 34, 197, 94));

            float titleY = fy + 0.0035f;
            string title = "Combustível";
            if (fuelPct <= 10f) title = "RESERVA · " + title;
            else if (fuelPct <= 25f) title = "BAIXO · " + title;

            DrawText(title, cx - w / 2f + padX, fy + titleY, 0.21f,
                fuelPct <= 25f ? barColor : _theme.Text, Font.ChaletLondon, Alignment.Left);
            DrawText(((int)fuelPct) + "%", cx + w / 2f - padX, fy + titleY, 0.21f, _theme.Text, Font.ChaletLondon, Alignment.Right);

            // Barra de preenchimento
            float trackW = w - (padX * 2f);
            float trackH = 0.0068f;
            float trackY = fy + 0.022f;
            float fillW = trackW * (fuelPct / 100f);

            DrawRect(cx - w / 2f + padX + trackW / 2f, trackY, trackW, trackH, Color.FromArgb(62, 255, 255, 255));
            if (fillW > 0.0005f)
            {
                DrawRect(cx - w / 2f + padX + fillW / 2f, trackY, fillW, trackH, barColor);
                // Marcadores de 25%, 50%, 75%
                for (int t = 1; t <= 3; t++)
                {
                    float tx = cx - w / 2f + padX + trackW * (t * 0.25f);
                    DrawRect(tx, trackY, px, trackH, Color.FromArgb(145, 0, 0, 0));
                }
            }

            // Alcance estimado e velocidade (linha inferior da barra)
            int estRange = (int)(fuelPct * 4.2f);
            DrawText("Aut. " + estRange + " km", cx - w / 2f + padX, fy + 0.028f, 0.19f,
                Color.FromArgb(215, 203, 213, 225), Font.ChaletLondon, Alignment.Left);

            string speedStr = ((int)(vehicle.Speed * 3.6f)) + " KM/H";
            DrawText(speedStr, cx + w / 2f - padX, fy + 0.028f, 0.18f, _theme.Text, Font.ChaletLondon, Alignment.Right);
        }

        private void DrawRect(float x, float y, float w, float h, Color color)
        {
            Function.Call(Hash.DRAW_RECT, x, y, w, h, color.R, color.G, color.B, color.A);
        }

        private void DrawText(string text, float x, float y, float scale, Color color, Font font, Alignment alignment)
        {
            Function.Call(Hash.SET_TEXT_FONT, (int)font);
            Function.Call(Hash.SET_TEXT_SCALE, scale, scale);
            Function.Call(Hash.SET_TEXT_COLOUR, color.R, color.G, color.B, color.A);
            Function.Call(Hash.SET_TEXT_DROP_SHADOW);
            if (alignment == Alignment.Center) Function.Call(Hash.SET_TEXT_CENTRE, true);
            if (alignment == Alignment.Right)
            {
                Function.Call(Hash.SET_TEXT_RIGHT_JUSTIFY, true);
                Function.Call(Hash.SET_TEXT_WRAP, 0.0f, x);
            }
            Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_TEXT, "STRING");
            Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
            Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_TEXT, x, y);
        }

        private void UpdateZoneText()
        {
            long now = Environment.TickCount;
            if (now - _lastZoneUpdateMs < 500) return;
            _lastZoneUpdateMs = now;

            try
            {
                var player = Game.Player.Character;
                if (player == null || !player.Exists()) return;
                _lastZone = GTA.World.GetZoneLocalizedName(player.Position);
                _lastCity = player.Position.Y > 1200f ? "Condado de Blaine" : "Los Santos";
                _lastStreet = GTA.World.GetStreetName(player.Position);
            }
            catch { }
        }

        private float GetFuelPercent(Vehicle vehicle)
        {
            if (vehicle == null || !vehicle.Exists()) return 0f;

            if (_fuelManager != null)
            {
                try
                {
                    if (_fuelManager.TryGetPlayerFuel(out double fraction))
                        return (float)(fraction * 100.0);
                }
                catch { }
            }

            float fuel = vehicle.FuelLevel;
            if (fuel <= 0f) fuel = 85f;
            return Math.Max(0f, Math.Min(100f, fuel));
        }

        private string GetCompass(float heading)
        {
            float deg = (360f - heading) % 360f;
            string[] dirs = { "N", "NE", "L", "SE", "S", "SO", "O", "NO" };
            return dirs[((int)Math.Round(deg / 45f)) % 8];
        }

        /// <summary>
        /// Calcula a âncora do minimapa vanilla do GTA V
        /// (mesmo método do código do estúdio RotaV HUD).
        /// </summary>
        private (float LeftX, float TopY, float Width, float Height, int ResX, int ResY) GetVanillaMinimapAnchor()
        {
            var wArg = new OutputArgument();
            var hArg = new OutputArgument();
            Function.Call(Hash.GET_ACTUAL_SCREEN_RESOLUTION, wArg, hArg);

            int resX = Math.Max(640, wArg.GetResult<int>());
            int resY = Math.Max(480, hArg.GetResult<int>());

            float safeZone = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
            float aspectRatio = Function.Call<float>(Hash.GET_ASPECT_RATIO, false);
            float xscale = 1.0f / resX;
            float yscale = 1.0f / resY;

            float width = xscale * (resX / (4.0f * aspectRatio));
            float height = yscale * (resY / 5.674f);
            float leftX = xscale * (resX * ((1.0f / 20.0f) * (Math.Abs(safeZone - 1.0f) * 10.0f)));
            float bottomY = 1.0f - yscale * (resY * ((1.0f / 20.0f) * (Math.Abs(safeZone - 1.0f) * 10.0f)));
            float topY = bottomY - height;

            return (leftX, topY, width, height, resX, resY);
        }
    }
}
