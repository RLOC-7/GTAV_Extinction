using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    /// <summary>
    /// Um slot individual no inventário: um tipo de item mais uma quantidade.
    /// Usado tanto pela mochila principal quanto pelos slots de equipamento.
    /// </summary>
    public sealed class InventorySlot
    {
        public int Index { get; }
        public InventoryItem Item { get; private set; }
        public int Count { get; private set; }
        public bool IsEmpty => Item == null || Count <= 0;
        public double TotalKg => Item == null ? 0 : Item.UnitKg * Count;

        public InventorySlot(int index)
        {
            Index = index;
        }

        public bool Set(InventoryItem item, int count)
        {
            if (item == null) { Item = null; Count = 0; return true; }
            if (count < 0) count = 0;
            if (count > item.MaxStack) count = item.MaxStack;
            Item = item;
            Count = count;
            return true;
        }

        public bool Add(int amount)
        {
            if (Item == null || amount <= 0) return false;
            int space = Item.MaxStack - Count;
            if (space <= 0) return false;
            int add = Math.Min(space, amount);
            Count += add;
            return add > 0;
        }

        public bool Remove(int amount)
        {
            if (Item == null || amount <= 0 || Count < amount) return false;
            Count -= amount;
            if (Count <= 0) { Item = null; Count = 0; }
            return true;
        }

        public void Clear() { Item = null; Count = 0; }

        public override string ToString() => IsEmpty ? "vazio" : $"{Item.DisplayName} x{Count}";
    }
}
