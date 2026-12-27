using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    /// <summary>
    /// Tipo de slot de equipamento. Cada slot aceita apenas categorias
    /// específicas de itens. Puro e unit-testable.
    /// </summary>
    public enum EquipmentSlotType
    {
        Helmet,      // Capacete
        Vest,        // Colete (VEST)
        Weapon1,     // Arma ombro esquerdo (WEAPON_*)
        Weapon2,     // Arma ombro direito (WEAPON_*)
        Pistol,      // Pistola (pistolas específicas)
        Knife,       // Faca
        Radio,       // Rádio
        Backpack,    // Mochila (BACKPACK)
    }

    /// <summary>
    /// Informação de um slot de equipamento: tipo, item equipado (se houver)
    /// e quais categorias de ID de item são aceitas.
    /// </summary>
    public sealed class EquipmentSlot
    {
        public EquipmentSlotType Type { get; }
        public string ItemId { get; private set; }
        public bool IsEmpty => string.IsNullOrEmpty(ItemId);
        public bool IsEquipped => !IsEmpty;

        public EquipmentSlot(EquipmentSlotType type)
        {
            Type = type;
            ItemId = null;
        }

        /// <summary>Equipa o item no slot. Retorna true se aceito.</summary>
        public bool Equip(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            if (!IsEmpty) return false;
            if (!CanAccept(itemId)) return false;
            ItemId = itemId;
            return true;
        }

        /// <summary>Remove o item do slot. Retorna o ID que estava equipado.</summary>
        public string Unequip()
        {
            var old = ItemId;
            ItemId = null;
            return old;
        }

        /// <summary>Se o slot aceita o item informado.</summary>
        public bool CanAccept(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            var upper = itemId.ToUpperInvariant();

            switch (Type)
            {
                case EquipmentSlotType.Helmet:
                    return upper.StartsWith("HELMET_") || upper == "HELMET";
                case EquipmentSlotType.Vest:
                    return upper == "VEST";
                case EquipmentSlotType.Weapon1:
                case EquipmentSlotType.Weapon2:
                    return upper.StartsWith("WEAPON_", StringComparison.Ordinal)
                        && !IsPistol(upper)
                        && !IsMeleeWeapon(upper);
                case EquipmentSlotType.Pistol:
                    return IsPistol(upper);
                case EquipmentSlotType.Knife:
                    return IsMeleeWeapon(upper);
                case EquipmentSlotType.Radio:
                    return upper == "RADIO" || upper.StartsWith("RADIO_");
                case EquipmentSlotType.Backpack:
                    return upper == "BACKPACK";
                default:
                    return false;
            }
        }

        private static bool IsPistol(string upper)
        {
            return upper.StartsWith("WEAPON_", StringComparison.Ordinal)
                && (upper.IndexOf("PISTOL", StringComparison.Ordinal) >= 0
                    || upper.IndexOf("REVOLVER", StringComparison.Ordinal) >= 0
                    || upper == "WEAPON_STUNGUN"
                    || upper == "WEAPON_FLAREGUN");
        }

        private static bool IsMeleeWeapon(string upper)
        {
            switch (upper)
            {
                case "WEAPON_KNIFE":
                case "WEAPON_NIGHTSTICK":
                case "WEAPON_HAMMER":
                case "WEAPON_BAT":
                case "WEAPON_GOLFCLUB":
                case "WEAPON_CROWBAR":
                case "WEAPON_BOTTLE":
                case "WEAPON_DAGGER":
                case "WEAPON_HATCHET":
                case "WEAPON_KNUCKLE":
                case "WEAPON_MACHETE":
                case "WEAPON_FLASHLIGHT":
                case "WEAPON_SWITCHBLADE":
                case "WEAPON_BATTLEAXE":
                case "WEAPON_POOLCUE":
                case "WEAPON_WRENCH":
                case "WEAPON_KNUCKLEDUSTER":
                case "WEAPON_STONEHATCHET":
                case "WEAPON_STONE_HATCHET":
                    return true;
                default:
                    return false;
            }
        }
    }

    /// <summary>
    /// Gerencia os 8 slots de equipamento do personagem. Puro, sem dependência
    /// de GTA, totalmente unit-testable. Mantido pelo SurvivalManager para
    /// persistir o equipamento e exposto pela InventoryHud.
    /// </summary>
    public sealed class EquipmentSlots
    {
        private readonly EquipmentSlot[] _slots;

        public IReadOnlyList<EquipmentSlot> Slots => _slots;

        public EquipmentSlots()
        {
            _slots = new EquipmentSlot[]
            {
                new EquipmentSlot(EquipmentSlotType.Helmet),
                new EquipmentSlot(EquipmentSlotType.Vest),
                new EquipmentSlot(EquipmentSlotType.Weapon1),
                new EquipmentSlot(EquipmentSlotType.Weapon2),
                new EquipmentSlot(EquipmentSlotType.Pistol),
                new EquipmentSlot(EquipmentSlotType.Knife),
                new EquipmentSlot(EquipmentSlotType.Radio),
                new EquipmentSlot(EquipmentSlotType.Backpack),
            };
        }

        /// <summary>Número total de slots.</summary>
        public int Count => _slots.Length;

        public bool Accepts(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            foreach (var slot in _slots)
                if (slot.CanAccept(itemId)) return true;
            return false;
        }

        /// <summary>Verifica se há um item equipado no slot do tipo informado.</summary>
        public bool IsEquipped(EquipmentSlotType type)
        {
            for (int i = 0; i < _slots.Length; i++)
                if (_slots[i].Type == type && _slots[i].IsEquipped) return true;
            return false;
        }

        /// <summary>Tenta equipar o item no primeiro slot compatível disponível.</summary>
        /// <returns>Índice do slot onde foi equipado, ou -1 se nenhum slot aceita.</returns>
        public int Equip(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return -1;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].CanAccept(itemId) && _slots[i].IsEmpty)
                {
                    _slots[i].Equip(itemId);
                    return i;
                }
            }
            return -1;
        }

        /// <summary>Tenta equipar o item em um slot específico.</summary>
        /// <returns>True se o item foi equipado nesse slot.</returns>
        public bool EquipInSlot(int slotIndex, string itemId)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Length) return false;
            return _slots[slotIndex].Equip(itemId);
        }

        /// <summary>Remove o item de um slot específico.</summary>
        public string Unequip(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Length) return null;
            return _slots[slotIndex].Unequip();
        }

        /// <summary>Retorna o ID do item equipado no slot, ou null se vazio.</summary>
        public string GetEquipped(int slotIndex)
        {
            if (slotIndex < 0 || slotIndex >= _slots.Length) return null;
            return _slots[slotIndex].IsEmpty ? null : _slots[slotIndex].ItemId;
        }

        public Dictionary<string, string> Snapshot()
        {
            var snapshot = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var slot in _slots)
            {
                if (!slot.IsEmpty)
                    snapshot[slot.Type.ToString()] = slot.ItemId;
            }
            return snapshot;
        }

        public void Restore(IReadOnlyDictionary<string, string> items)
        {
            foreach (var slot in _slots) slot.Unequip();
            if (items == null) return;

            foreach (var slot in _slots)
            {
                if (items.TryGetValue(slot.Type.ToString(), out var itemId))
                    slot.Equip(itemId);
            }
        }

        /// <summary>Quantos slots estão ocupados.</summary>
        public int EquippedCount
        {
            get
            {
                int count = 0;
                foreach (var s in _slots)
                    if (!s.IsEmpty) count++;
                return count;
            }
        }

        /// <summary>Quantas armas estão equipadas (Weapon1/Weapon2/Pistol/Knife).</summary>
        public int WeaponCount
        {
            get
            {
                int count = 0;
                if (!_slots[2].IsEmpty) count++; // Weapon1
                if (!_slots[3].IsEmpty) count++; // Weapon2
                if (!_slots[4].IsEmpty) count++; // Pistol
                if (!_slots[5].IsEmpty) count++; // Knife
                return count;
            }
        }

        /// <summary>Se alguma arma está equipada.</summary>
        public bool HasWeapon => WeaponCount > 0;
    }
}
