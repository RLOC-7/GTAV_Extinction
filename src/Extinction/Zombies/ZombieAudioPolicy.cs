using System;
using System.Collections.Generic;
using Extinction.Core;

namespace Extinction.Zombies
{
    /// <summary>Pure timing rules for the shared zombie voice channel.</summary>
    public static class ZombieAudioPolicy
    {
        public static bool CanPlay(
            long nowMs,
            long lastPlayedMs,
            bool hasPlayed,
            long minimumIntervalMs)
        {
            return !hasPlayed
                || minimumIntervalMs <= 0
                || GameClock.ElapsedMs(nowMs, lastPlayedMs) >= minimumIntervalMs;
        }

        public static bool IsVocalState(ZombieState state)
        {
            return state == ZombieState.Chasing || state == ZombieState.Attacking;
        }

        /// <summary>
        /// Whether a sound should be suppressed because the same sound ID was
        /// played recently. Keeps a small ring of the last N sound IDs per
        /// zombie (or globally) so the same groan/scream doesn't repeat
        /// back-to-back. Pure and unit-testable.
        /// </summary>
        /// <param name="soundId">The sound ID being considered.</param>
        /// <param name="recentSounds">Ordered list of recently played sound IDs
        /// (newest last). May be null/empty.</param>
        /// <param name="maxRecent">Maximum number of recent IDs to keep in the
        /// list. Zero or negative disables the check.</param>
        public static bool IsRecentSound(string soundId, IReadOnlyList<string> recentSounds, int maxRecent)
        {
            if (string.IsNullOrEmpty(soundId)) return false;
            if (recentSounds == null || maxRecent <= 0) return false;

            var count = recentSounds.Count;
            if (count == 0) return false;

            var start = Math.Max(0, count - maxRecent);
            for (var i = start; i < count; i++)
            {
                if (string.Equals(recentSounds[i], soundId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
