using System;
using Extinction.Core;

namespace Extinction.UI
{
    public static class Notify
    {
        private static readonly NotifyQueue _queue = new NotifyQueue();
        private static long _durationMs = 4000;

        public static void Configure(long durationMs, int maxVisible)
        {
            _durationMs = Math.Max(1000, durationMs);
            _queue.MaxVisible = maxVisible;
        }

        public static void Show(string text)
        {
            try { _queue.Show(text, Environment.TickCount, _durationMs); } catch { }
        }

        internal static NotifyQueue Queue => _queue;

        internal static long DurationMs => _durationMs;
    }
}
