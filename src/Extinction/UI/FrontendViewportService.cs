using System;
using System.Drawing;
using Extinction.Core;
using Extinction.Survival;
using GTA;
using GTA.Native;
using GTA.UI;

namespace Extinction.UI
{
    /// <summary>
    /// Servico compartilhado de viewport e safe-area para todos os HUDs/frontend.
    /// Encapsula a leitura de resolucao, aspect ratio e safe zone do jogo,
    /// atualizando apenas quando necessario (dirty flag de 1s).
    ///
    /// Usado pelo frontend 1920x1080 (FrontendHudBase) e pelos HUDs de
    /// sobrevivencia para garantir que elementos nunca fiquem cortados
    /// pelas bordas da tela em qualquer aspect ratio.
    /// </summary>
    public sealed class FrontendViewportService
    {
        private long _lastRefreshMs;

        public float ViewportWidth { get; private set; } = 1280f;
        public float ViewportHeight { get; private set; } = 720f;
        public float SafeInsetX { get; private set; }
        public float SafeInsetY { get; private set; }
        public float AspectRatio { get; private set; } = 16f / 9f;

        /// <summary>
        /// Atualiza viewport e safe insets. Retorna true se algum valor mudou.
        /// </summary>
        public bool Refresh(long nowMs)
        {
            if (Core.GameClock.ElapsedMs(nowMs, _lastRefreshMs) < 1000)
                return false;

            _lastRefreshMs = nowMs;

            float prevW = ViewportWidth;
            float prevH = ViewportHeight;
            float prevX = SafeInsetX;
            float prevY = SafeInsetY;
            float prevAspect = AspectRatio;

            try
            {
                float width = GTA.UI.Screen.ScaledWidth;
                float height = GTA.UI.Screen.Height;
                float safeZoneSize = Function.Call<float>(Hash.GET_SAFE_ZONE_SIZE);
                var insets = HudPolicy.SafeZoneInsets(width, height, safeZoneSize);

                ViewportWidth = width;
                ViewportHeight = height;
                SafeInsetX = insets.X;
                SafeInsetY = insets.Y;
                AspectRatio = width > 0f && height > 0f ? width / height : 16f / 9f;
            }
            catch
            {
                // mantem valores padrao em caso de falha
            }

            return ViewportWidth != prevW
                || ViewportHeight != prevH
                || SafeInsetX != prevX
                || SafeInsetY != prevY
                || AspectRatio != prevAspect;
        }
    }
}
