using System;
using Extinction.Core;
using GTA;
using GTA.Native;

namespace Extinction
{
    /// <summary>
    /// Shared access to the local player ped. Uses the raw PLAYER_PED_ID native
    /// instead of <c>Game.Player.Character</c> so scripts keep working even in
    /// game states where the higher-level Player object misbehaves (pause / load
    /// transitions). All systems that act on the player go through this helper
    /// so a stalled state is never silent.
    /// </summary>
    public static class GamePlayer
    {
        private static readonly object SyncRoot = new object();
        private static long _lastMissingWarnMs;

        /// <summary>Returns the player ped, or null when no local player exists.</summary>
        public static Ped TryGetPed()
        {
            try
            {
                var handle = Function.Call<int>(Hash.PLAYER_PED_ID);
                if (handle == 0)
                {
                    return null;
                }

                var ped = Entity.FromHandle(handle) as Ped;
                return ped != null && ped.Exists() ? ped : null;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// Same as <see cref="TryGetPed"/>, but logs (throttled) whenever the
        /// player ped is unavailable, so a system waiting on the player is not
        /// silent about being paused.
        /// </summary>
        public static Ped TryGetPed(Logger logger)
        {
            var ped = TryGetPed();
            if (ped == null && logger != null)
            {
                var nowMs = Environment.TickCount;
                lock (SyncRoot)
                {
                    if (Core.GameClock.ElapsedMs(nowMs, _lastMissingWarnMs) > 5000)
                    {
                        _lastMissingWarnMs = nowMs;
                        logger.Warning("Local player ped unavailable; systems that act on the player are paused.");
                    }
                }
            }

            return ped;
        }
    }
}