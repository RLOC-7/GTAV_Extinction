using System;

namespace Extinction.Loot
{
    /// <summary>
    /// Tipo geral de um item de inventário.
    /// </summary>
    public enum InventoryItemType
    {
        Consumable,
        Weapon,
        Ammo,
        Equipment,
        Material,
        Quest,
        Other
    }

    /// <summary>
    /// Definição imutável de um tipo de item. Não guarda quantidade — apenas
    /// metadados (peso unitário, ícone, nome de exibição, etc.). É consultada
    /// tanto pela lógica de inventário quanto pela interface NUI.
    /// </summary>
    public sealed class InventoryItem
    {
        public string Id { get; }
        public string DisplayName { get; }
        public InventoryItemType Type { get; }
        public double UnitKg { get; }
        public int MaxStack { get; }
        public string IconFile { get; }
        public bool IsWeapon => Type == InventoryItemType.Weapon;
        public bool IsAmmo => Type == InventoryItemType.Ammo;
        public bool IsConsumable => Type == InventoryItemType.Consumable;

        public InventoryItem(
            string id,
            string displayName,
            InventoryItemType type,
            double unitKg,
            int maxStack = 99,
            string iconFile = null)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            DisplayName = displayName ?? id;
            Type = type;
            UnitKg = unitKg < 0 ? 0 : unitKg;
            MaxStack = maxStack < 1 ? 1 : maxStack;
            IconFile = iconFile ?? $"items/{id}.png";
        }

        public double TotalKg(int count) => UnitKg * count;

        public override string ToString() => $"{DisplayName} ({Id})";
    }
}
