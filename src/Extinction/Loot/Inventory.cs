using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    public sealed class Inventory
    {
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>(System.StringComparer.OrdinalIgnoreCase);

        public int MaxPerItem { get; set; } = 99;

        public int Version { get; private set; }

        public int Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0;
            return _counts.TryGetValue(id, out var count) ? count : 0;
        }

        public int Add(string id, int count)
        {
            if (string.IsNullOrEmpty(id) || count <= 0) return Get(id);
            int current = Get(id);
            int next = current + count;
            if (next > MaxPerItem) next = MaxPerItem;
            _counts[id] = next;
            Version++;
            return next;
        }

        public int AddWithMaximum(string id, int count, int maximum)
        {
            if (string.IsNullOrEmpty(id) || count <= 0 || maximum < 1) return Get(id);
            int current = Get(id);
            int limit = Math.Max(current, maximum);
            int next = (int)Math.Min((long)current + count, limit);
            _counts[id] = next;
            Version++;
            return next;
        }

        public bool Consume(string id, int count = 1)
        {
            int current = Get(id);
            if (current < count) return false;
            int next = current - count;
            if (next <= 0) _counts.Remove(id);
            else _counts[id] = next;
            Version++;
            return true;
        }

        public void Clear()
        {
            if (_counts.Count == 0)
            {
                Version++;
                return;
            }
            _counts.Clear();
            Version++;
        }

        public IReadOnlyDictionary<string, int> Counts => _counts;
    }
}
