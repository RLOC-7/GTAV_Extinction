namespace Extinction.World
{
    /// <summary>
    /// Fase C: safe handling for configurable event notify texts and blip
    /// names. A malformed placeholder in the ini must never break the event
    /// tick, so formatting always falls back instead of throwing. No game
    /// API; unit-testable.
    /// </summary>
    public static class EventText
    {
        /// <summary>Configured value, or the legacy fallback when blank.</summary>
        public static string OrDefault(string value, string fallback)
        {
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }

        /// <summary>
        /// Formats a configured template with args; a malformed template
        /// (bad placeholder) returns the fallback instead of throwing.
        /// </summary>
        public static string SafeFormat(string template, string fallback, params object[] args)
        {
            string fmt = OrDefault(template, fallback);
            if (args == null || args.Length == 0) return fmt;
            try { return string.Format(fmt, args); }
            catch { return OrDefault(fallback, fmt); }
        }
    }
}
