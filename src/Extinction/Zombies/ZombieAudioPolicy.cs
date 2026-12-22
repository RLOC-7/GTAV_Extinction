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
    }
}
