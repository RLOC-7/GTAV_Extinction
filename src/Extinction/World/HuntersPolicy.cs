using System;
using Extinction.Core;

namespace Extinction.World
{
    /// <summary>
    /// Fase B2: tunable knobs for the hunter-squad event ([Event.Hunters]).
    /// Ring/squad/dissolve/arrive/retask/life knobs stay as flat Hunters*
    /// keys in [Events]; only the new immersive knobs live here. Defaults
    /// reproduce the legacy hardcoded behavior.
    /// </summary>
    public sealed class HuntersConfig
    {
        public string[] CarModels = new[] { "BLISTA", "PRAIRIE", "SEMINOLE", "DILETTANTE" };
        public float Speed = 25f;
        // Fase C sensorial.
        public string BlipColor = "Red";
        public string BlipName = "Caçadores";
        public string NotifyAlert = "Saqueadores atrás de você!";
        public string NotifyArrived = "Caçadores desembarcaram!";
        // Logica hostil compartilhada (lida no init pelo adapter).
        public bool HostileBlipEnabled = true;
        public float HostileDeleteRangeM = HostileMotorizedPolicy.DefaultHuntersDeleteRangeM;
        public int HostilePedGroupMax = HostileMotorizedPolicy.DefaultPedGroupMax;
    }

    /// <summary>
    /// Pure rules for the hunter-squad event: a motorized bandit crew that
    /// drives to the player, dismounts on arrival and assaults on foot,
    /// dissolving when wiped or outrun. No game API; unit-testable.
    /// </summary>
    public static class HuntersPolicy
    {
        public const int MaxVehicleCrew = 4;

        /// <summary>Whether the squad vehicle reached its target (2D distance).</summary>
        public static bool HasArrived(float dx, float dy, float radiusM)
        {
            if (radiusM <= 0) return false;
            return dx * dx + dy * dy <= radiusM * radiusM;
        }

        /// <summary>Whether the hunt ends: nobody left alive or player too far.</summary>
        public static bool ShouldDissolve(float distToPlayer, float maxDist, int aliveCount)
        {
            if (aliveCount <= 0) return true;
            if (maxDist <= 0) return false;
            return distToPlayer > maxDist;
        }

        /// <summary>Whether the driver needs a fresh DriveTo order.</summary>
        public static bool RetaskDue(long nowMs, long lastMs, long intervalMs)
        {
            if (intervalMs <= 0) return true;
            return GameClock.ElapsedMs(nowMs, lastMs) >= intervalMs;
        }

        /// <summary>Squad size from a 0..1 roll within [min, max].</summary>
        public static int SquadSize(double roll, int min, int max)
        {
            min = Math.Max(1, Math.Min(min, MaxVehicleCrew));
            max = Math.Max(1, Math.Min(max, MaxVehicleCrew));
            if (max < min) max = min;
            if (roll < 0) roll = 0;
            if (roll >= 1) roll = 0.999999;
            return min + (int)Math.Floor(roll * (max - min + 1));
        }
    }
}
