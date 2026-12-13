namespace Extinction.Loot
{
    /// <summary>
    /// Auto-repeat for held navigation keys (inventory grid): the first
    /// repeat fires after the initial delay, then on a fixed cadence.
    /// Pure time math; the caller tracks held-since and last-repeat stamps.
    /// </summary>
    public static class KeyRepeatPolicy
    {
        /// <summary>Hold time before the first repeat (ms).</summary>
        public const long InitialDelayMs = 400;

        /// <summary>Cadence between repeats (ms).</summary>
        public const long RepeatIntervalMs = 90;

        /// <summary>
        /// Whether a repeat step fires now. lastRepeatMs is negative when no
        /// repeat fired yet for the current hold.
        /// </summary>
        public static bool ShouldFire(long heldMs, long lastRepeatMs)
        {
            if (heldMs < InitialDelayMs) return false;
            if (lastRepeatMs < 0) return true;
            if (lastRepeatMs > heldMs) return true;
            return heldMs - lastRepeatMs >= RepeatIntervalMs;
        }
    }
}
