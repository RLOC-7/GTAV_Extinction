using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    public sealed class QuickSlotBar
    {
        public const int SlotCount = 5;

        private readonly string[] _itemIds = new string[SlotCount];

        public string Get(int slotIndex)
        {
            return IsValidIndex(slotIndex) ? _itemIds[slotIndex] : null;
        }

        public bool Assign(int slotIndex, string itemId, IReadOnlyDictionary<string, int> inventory)
        {
            if (!IsValidIndex(slotIndex) || string.IsNullOrWhiteSpace(itemId)
                || inventory == null || !inventory.TryGetValue(itemId, out int count) || count <= 0)
                return false;

            _itemIds[slotIndex] = itemId;
            return true;
        }

        public bool Clear(int slotIndex)
        {
            if (!IsValidIndex(slotIndex)) return false;
            _itemIds[slotIndex] = null;
            return true;
        }

        public void Restore(IReadOnlyDictionary<int, string> saved)
        {
            Array.Clear(_itemIds, 0, _itemIds.Length);
            if (saved == null) return;

            foreach (var entry in saved)
            {
                if (!IsValidIndex(entry.Key) || string.IsNullOrWhiteSpace(entry.Value)) continue;
                _itemIds[entry.Key] = entry.Value;
            }
        }

        public Dictionary<int, string> Snapshot()
        {
            var snapshot = new Dictionary<int, string>();
            for (int i = 0; i < _itemIds.Length; i++)
                if (!string.IsNullOrWhiteSpace(_itemIds[i]))
                    snapshot[i] = _itemIds[i];
            return snapshot;
        }

        private static bool IsValidIndex(int slotIndex)
        {
            return slotIndex >= 0 && slotIndex < SlotCount;
        }
    }
}
