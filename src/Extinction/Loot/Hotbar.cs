using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    /// <summary>
    /// Hotbar de atalhos rápidos (slots 1-9). Cada posição pode conter um item
    /// do inventário para uso rápido via teclado.
    /// </summary>
    public sealed class Hotbar
    {
        public const int SlotCount = 9;
        private readonly InventorySlot[] _slots;

        public IReadOnlyList<InventorySlot> Slots => _slots;

        public Hotbar()
        {
            _slots = new InventorySlot[SlotCount];
            for (int i = 0; i < SlotCount; i++)
                _slots[i] = new InventorySlot(i);
        }

        /// <summary>Coloca um item em um slot específico do hotbar.</summary>
        public bool Set(int slotIndex, InventoryItem item, int count)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount) return false;
            return _slots[slotIndex].Set(item, count);
        }

        /// <summary>Remove o item de um slot do hotbar.</summary>
        public bool Clear(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount) return false;
            _slots[slotIndex].Clear();
            return true;
        }

        /// <summary>Usa o item no slot informado (decrementa 1).</summary>
        public bool Use(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= SlotCount) return false;
            var slot = _slots[slotIndex];
            if (slot.IsEmpty) return false;
            return slot.Remove(1);
        }

        /// <summary>Encontra o primeiro slot do hotbar que contém o item ID informado.</summary>
        public int FindSlot(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return -1;
            for (int i = 0; i < SlotCount; i++)
            {
                if (!_slots[i].IsEmpty && string.Equals(_slots[i].Item.Id, itemId, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        public int CountOccupied()
        {
            int c = 0;
            foreach (var s in _slots) if (!s.IsEmpty) c++;
            return c;
        }
    }
}
