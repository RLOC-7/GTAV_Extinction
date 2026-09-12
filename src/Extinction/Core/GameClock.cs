namespace Extinction.Core
{
    /// <summary>
    /// Wrap-safe game-clock math. <see cref="System.Environment.TickCount"/>
    /// wraps every ~24.9 days, so raw subtraction breaks long sessions;
    /// all time comparisons go through here.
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
