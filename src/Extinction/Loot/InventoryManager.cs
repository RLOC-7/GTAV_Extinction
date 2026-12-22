using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Extinction.Core;

namespace Extinction.Loot
{
    public sealed class InventoryManager : IGameSystem, IFrequencyTickable
    {
        private readonly Loot.Inventory _backpack = new Loot.Inventory();
        private readonly EquipmentSlots _equipment = new EquipmentSlots();
        private readonly Hotbar _hotbar = new Hotbar();
        private readonly INuiBridge _nui;
        private readonly Dictionary<string, InventoryItem> _itemRegistry = new(StringComparer.OrdinalIgnoreCase);

        public IReadOnlyList<InventorySlot> BackpackSlots => GetBackpackSlots();
        public IReadOnlyList<EquipmentSlot> EquipmentSlots => _equipment.Slots;
        public IReadOnlyList<InventorySlot> HotbarSlots => _hotbar.Slots;
        public double CurrentWeightKg => CalculateWeight();
        public double CapacityKg => InventoryWeight.CapacityKg(_backpackBonus);
        public double WeightFraction => CapacityKg > 0 ? CurrentWeightKg / CapacityKg : 0;
        public bool IsOverEncumbered => CapacityKg > 0 && CurrentWeightKg > CapacityKg;

        private int _backpackBonus;
        private int _backpackCapacitySlots = 45;
        private bool _isOpen;

        public InventoryManager(GameContext context)
        {
            _nui = new NuiBridge();
            RegisterDefaultItems();
        }

        private void RegisterDefaultItems()
        {
            Registrar("bandage", "Bandagem", InventoryItemType.Consumable, 0.2, 99);
            Registrar("antibiotic", "Antibiotico", InventoryItemType.Consumable, 0.1, 99);
            Registrar("cannedfood", "Comida Enlatada", InventoryItemType.Consumable, 0.5, 99);
            Registrar("waterbottle", "Agua", InventoryItemType.Consumable, 0.5, 99);
            Registrar("morphine", "Morfina", InventoryItemType.Consumable, 0.1, 99);
            Registrar("medkit", "Kit Medico", InventoryItemType.Consumable, 2.0, 10);
            Registrar("vest", "Colete", InventoryItemType.Equipment, 3.0, 1);
            Registrar("backpack", "Mochila", InventoryItemType.Equipment, 1.0, 1);
            Registrar("WEAPON_PISTOL", "Pistola", InventoryItemType.Weapon, 3.0, 1, "items/weapon_pistol.png");
            Registrar("WEAPON_CARBINERIFLE", "Carabina", InventoryItemType.Weapon, 4.0, 1, "items/weapon_carbinerifle.png");
            Registrar("AMMO:WEAPON_PISTOL", "Municao 9mm", InventoryItemType.Ammo, 0.02, 500);
            Registrar("AMMO:WEAPON_CARBINERIFLE", "Municao 5.56", InventoryItemType.Ammo, 0.03, 500);
        }

        public void Registrar(string id, string displayName, InventoryItemType type, double unitKg, int maxStack = 99, string iconFile = null)
        {
            _itemRegistry[id.ToUpperInvariant()] = new InventoryItem(id, displayName, type, unitKg, maxStack, iconFile);
        }

        public bool TryGetItem(string id, out InventoryItem item)
        {
            return _itemRegistry.TryGetValue(id.ToUpperInvariant(), out item);
        }

        public IEnumerable<InventoryItem> AllItems => _itemRegistry.Values;

        private double CalculateWeight()
        {
            double total = 0;
            foreach (var kv in _backpack.Counts)
            {
                if (_itemRegistry.TryGetValue(kv.Key.ToUpperInvariant(), out var item))
                    total += item.UnitKg * kv.Value;
            }
            foreach (var slot in _equipment.Slots)
            {
                if (!slot.IsEmpty && _itemRegistry.TryGetValue(slot.ItemId.ToUpperInvariant(), out var item))
                    total += item.UnitKg;
            }
            return total;
        }

        public int BackpackBonus => _backpackBonus;
        public void SetBackpackBonus(int bonus)
        {
            _backpackBonus = Math.Max(0, Math.Min(200, bonus));
            _backpack.MaxPerItem = 99 + _backpackBonus;
        }

        public int AddItem(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return 0;
            if (!_itemRegistry.TryGetValue(itemId.ToUpperInvariant(), out var item)) return 0;

            int current = _backpack.Get(itemId);
            int space = item.MaxStack - current;
            if (space <= 0) return 0;

            int add = Math.Min(space, count);
            double newWeight = CurrentWeightKg + item.UnitKg * add;
            if (newWeight > CapacityKg)
            {
                double remainingWeight = CapacityKg - CurrentWeightKg;
                int maxByWeight = (int)(remainingWeight / item.UnitKg);
                if (maxByWeight <= 0) return 0;
                add = Math.Min(add, maxByWeight);
            }

            _backpack.Add(itemId, add);
            _nui.SendInventoryUpdate(ToJson());
            return add;
        }

        public bool RemoveItem(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return false;
            int current = _backpack.Get(itemId);
            if (current < count) return false;
            _backpack.Consume(itemId, count);
            _nui.SendInventoryUpdate(ToJson());
            return true;
        }

        private List<InventorySlot> GetBackpackSlots()
        {
            var slots = new List<InventorySlot>();
            int index = 0;
            foreach (var kv in _backpack.Counts)
            {
                if (_itemRegistry.TryGetValue(kv.Key.ToUpperInvariant(), out var item))
                {
                    var slot = new InventorySlot(index++);
                    slot.Set(item, kv.Value);
                    slots.Add(slot);
                }
            }
            return slots;
        }

        public bool EquipItem(string itemId)
        {
            if (!_itemRegistry.TryGetValue(itemId.ToUpperInvariant(), out var item)) return false;
            if (!_equipment.Accepts(itemId)) return false;
            if (_backpack.Get(itemId) <= 0) return false;

            int slotIdx = _equipment.Equip(itemId);
            if (slotIdx < 0) return false;

            _backpack.Consume(itemId, 1);
            _nui.SendInventoryUpdate(ToJson());
            return true;
        }

        public bool UnequipItem(int slotIndex)
        {
            var itemId = _equipment.GetEquipped(slotIndex);
            if (string.IsNullOrEmpty(itemId)) return false;
            if (!_itemRegistry.TryGetValue(itemId.ToUpperInvariant(), out var item)) return false;

            double newWeight = CurrentWeightKg - item.UnitKg;
            if (newWeight > CapacityKg)
            {
                _nui.SendNotification("Mochila cheia! Libere espaco antes de desequipar.", "error");
                return false;
            }

            _equipment.Unequip(slotIndex);
            _backpack.Add(itemId, 1);
            _nui.SendInventoryUpdate(ToJson());
            return true;
        }

        public bool IsItemEquipped(string itemId)
        {
            return _equipment.Slots.Any(s => !s.IsEmpty && string.Equals(s.ItemId, itemId, StringComparison.OrdinalIgnoreCase));
        }

        public bool SetHotbar(int slotIndex, string itemId, int count)
        {
            if (!_itemRegistry.TryGetValue(itemId.ToUpperInvariant(), out var item)) return false;
            return _hotbar.Set(slotIndex, item, count);
        }

        public bool ClearHotbar(int slotIndex) => _hotbar.Clear(slotIndex);

        public bool UseHotbar(int slotIndex)
        {
            if (!_hotbar.Use(slotIndex)) return false;
            var slot = _hotbar.Slots[slotIndex];
            if (slot.Item == null || slot.Count <= 0) return false;

            if (slot.Item.IsConsumable)
            {
                _nui.SendNotification("Usado: " + slot.Item.DisplayName, "info");
            }
            else if (slot.Item.IsWeapon)
            {
                _nui.SendNotification("Equipado: " + slot.Item.DisplayName, "info");
            }

            _nui.SendInventoryUpdate(ToJson());
            return true;
        }

        public string ToJson()
        {
            var backpackItems = _backpack.Counts
                .Where(kv => kv.Value > 0 && _itemRegistry.TryGetValue(kv.Key.ToUpperInvariant(), out _))
                .Select(kv => new
                {
                    id = kv.Key,
                    name = _itemRegistry[kv.Key.ToUpperInvariant()].DisplayName,
                    type = _itemRegistry[kv.Key.ToUpperInvariant()].Type.ToString(),
                    count = kv.Value,
                    weight = _itemRegistry[kv.Key.ToUpperInvariant()].UnitKg,
                    icon = _itemRegistry[kv.Key.ToUpperInvariant()].IconFile
                })
                .ToList();

            var equipment = _equipment.Slots
                .Select((s, i) => new
                {
                    slot = i,
                    type = s.Type.ToString(),
                    itemId = s.IsEmpty ? null : s.ItemId,
                    itemName = s.IsEmpty ? null : _itemRegistry.TryGetValue(s.ItemId.ToUpperInvariant(), out var it) ? it.DisplayName : null,
                    isEmpty = s.IsEmpty
                })
                .ToList();

            var hotbar = _hotbar.Slots
                .Select((s, i) => new
                {
                    slot = i,
                    itemId = s.IsEmpty ? null : s.Item.Id,
                    itemName = s.IsEmpty ? null : s.Item.DisplayName,
                    count = s.Count,
                    isEmpty = s.IsEmpty
                })
                .ToList();

            var payload = new
            {
                backpack = backpackItems,
                equipment = equipment,
                hotbar = hotbar,
                weightKg = Math.Round(CurrentWeightKg, 2),
                capacityKg = Math.Round(CapacityKg, 2),
                fraction = Math.Round(WeightFraction, 3),
                isOverEncumbered = IsOverEncumbered,
                backpackSlots = _backpackCapacitySlots,
                equippedCount = _equipment.EquippedCount
            };

            return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
        }

        public void Open()
        {
            _isOpen = true;
            _nui.OpenInventory();
            _nui.SendInventoryUpdate(ToJson());
        }

        public void Close()
        {
            _isOpen = false;
            _nui.CloseInventory();
        }

        public void Poll()
        {
            _nui.PollIncomingActions();
        }

        public bool IsOpen => _isOpen;

        public TickFrequency TickFrequency => TickFrequency.Slow;

        public void Initialize() { }

        public void Tick() { Poll(); }

        public void Shutdown() { Close(); }
    }
}