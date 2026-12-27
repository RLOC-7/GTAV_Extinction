namespace Extinction.Core
{
    /// <summary>
    /// Wrap-safe game-clock math. <see cref="System.Environment.TickCount"/>
    /// becomes negative after ~24.9 days and wraps every ~49.7 days, so raw
    /// comparisons break long sessions; elapsed-time checks go through here.
    /// </summary>
    public static class GameClock
    {
        public static long ElapsedMs(long nowMs, long pastMs)
        {
            unchecked { return (int)(nowMs - pastMs); }
        }

        public static bool HasElapsed(long nowMs, long pastMs, long intervalMs)
        {
            return ElapsedMs(nowMs, pastMs) >= intervalMs;
        }
    }
}
