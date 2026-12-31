using System;
using GTA.Native;

namespace Extinction.RotaVHud
{
    /// <summary>
    /// Limites exatos do minimapa vanilla do GTA V, considerando resolução,
    /// aspect ratio e SafeZone configurada pelo jogador.
    /// </summary>
    public struct MinimapBounds
    {
        public float LeftX;
        public float TopY;
        public float Width;
        public float Height;
        public int ResX;
        public int ResY;
    }

    /// <summary>
    /// Calcula as coordenadas exatas do minimapa vanilla do GTA V
    /// considerando resolução atual, aspect ratio e SafeZone configurada pelo jogador.
    /// </summary>
    public static class MinimapAnchor
    {
        public static MinimapBounds GetBounds()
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

            return new MinimapBounds
            {
                LeftX = leftX,
                TopY = topY,
                Width = width,
                Height = height,
                ResX = resX,
                ResY = resY
            };
        }
    }
}
