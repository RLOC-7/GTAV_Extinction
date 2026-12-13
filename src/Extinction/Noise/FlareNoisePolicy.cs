using System;
using Extinction.Core;

namespace Extinction.Noise
{
    /// <summary>
    /// Pure rules for the player flare lure: which weapons start it, where
    /// it lands and how often it re-emits while burning. The bus lifetime
    /// is global and short, so a burning flare re-emits on a refresh
    /// cadence to stay hearable. Unit-tested.
    /// </summary>
    public static class FlareNoisePolicy
    {
        /// <summary>Whether the firing weapon is a player flare.</summary>
        public static bool IsFlareWeapon(string weaponName)
        {
            return string.Equals(weaponName, "FlareGun", StringComparison.OrdinalIgnoreCase)
                || string.Equals(weaponName, "Flare", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Whether a flare starts burning on this shooting edge.</summary>
        public static bool ShouldStart(string weaponName, bool shootingEdge)
        {
            return shootingEdge && IsFlareWeapon(weaponName);
        }

        /// <summary>Estimated landing point ahead of the player.</summary>
        public static Core.WorldPosition Landing(
            double playerX, double playerY, double playerZ,
            double forwardX, double forwardY, double throwDistance)
        {
            return new Core.WorldPosition((float)(playerX + forwardX * throwDistance), (float)(playerY + forwardY * throwDistance), (float)playerZ);
        }

        /// <summary>Whether the flare is still burning.</summary>
        public static bool IsActive(long nowMs, long flareUntilMs)
        {
            return flareUntilMs > 0 && nowMs < flareUntilMs;
        }

        /// <summary>Whether another refresh emission is due.</summary>
        public static bool ShouldRefresh(long nowMs, long lastEmitMs, long refreshMs)
        {
            if (refreshMs <= 0) return true;
            return GameClock.ElapsedMs(nowMs, lastEmitMs) >= refreshMs;
        }
    }
}
