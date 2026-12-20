using System;

namespace Extinction.World
{
    /// <summary>
    /// Fase B3: pure decision rules for the convoy event ([Event.Convoy]).
    /// All game access stays out; only numbers, distances, rolls and time.
    /// No game API; unit-testable.
    /// </summary>
    public static class ConvoyEventPolicy
    {
        /// <summary>Whether the player is close enough to reveal the cargo blip.</summary>
        public static bool ShouldRevealBlip(float distToPlayer, float revealM)
        {
            if (revealM <= 0f) return false;
            return distToPlayer <= revealM;
        }

        /// <summary>Whether the player is close enough to trigger alert/combat.</summary>
        public static bool ShouldAlert(float distToPlayer, float detectM)
        {
            if (detectM <= 0f) return false;
            return distToPlayer <= detectM;
        }

        /// <summary>Whether the cargo vehicle is gone (destroyed).</summary>
        public static bool IsCargoGone(bool cargoExists)
        {
            return !cargoExists;
        }

        /// <summary>Whether the convoy has finished its route (no more waypoints).</summary>
        public static bool HasEscaped(int nextWaypoint)
        {
            return nextWaypoint < 0;
        }

        /// <summary>Whether it is time to re-task the convoy drivers.</summary>
        public static bool IsRetaskDue(long nowMs, long lastMs, long intervalMs)
        {
            if (intervalMs <= 0) return true;
            return Extinction.Core.GameClock.ElapsedMs(nowMs, lastMs) >= intervalMs;
        }

        /// <summary>Whether all convoy peds are dead (convoy wiped).</summary>
        public static bool IsConvoyWiped(int aliveCount)
        {
            return aliveCount <= 0;
        }
    }
}
