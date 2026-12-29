using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Extinction.Core;
using Extinction.Survival;

namespace Extinction.Loot
{
    public sealed class InventoryManager : IGameSystem, IFrequencyTickable
    {
        private readonly GameContext _context;
        private readonly INuiBridge _nui;
        private readonly Dictionary<string, InventoryItem> _itemRegistry = new(StringComparer.OrdinalIgnoreCase);
        private SurvivalManager _survivalManager;

        public IReadOnlyList<InventorySlot> BackpackSlots => GetBackpackSlots();
        public IReadOnlyList<EquipmentSlot> EquipmentSlots => Survival()?.EquipmentSlots ?? Array.Empty<EquipmentSlot>();
        public IReadOnlyList<InventorySlot> HotbarSlots => GetHotbarSlots();
        public double CurrentWeightKg => CalculateWeight();
        public double CapacityKg => InventoryWeight.CapacityKg(
            BackpackBonus,
            Survival()?.IsBackpackEquipped ?? false,
            Survival()?.StrengthSkillBonus() ?? 0.0);
        public double WeightFraction => CapacityKg > 0 ? CurrentWeightKg / CapacityKg : 0;
        public bool IsOverEncumbered => CapacityKg > 0 && CurrentWeightKg > CapacityKg;

        private int _backpackCapacitySlots = 45;
        private bool _isOpen;

        public InventoryManager(GameContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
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
            Registrar(AmmoCaliberPolicy.Caliber9mm, "Balas 9mm", InventoryItemType.Ammo, 0.02, 500);
            Registrar(AmmoCaliberPolicy.Caliber45Acp, "Balas .45 ACP", InventoryItemType.Ammo, 0.02, 500);
            Registrar(AmmoCaliberPolicy.Caliber50Cal, "Balas .50", InventoryItemType.Ammo, 0.03, 500);
            Registrar(AmmoCaliberPolicy.Caliber556, "Balas 5.56mm", InventoryItemType.Ammo, 0.025, 500);
            Registrar(AmmoCaliberPolicy.Caliber762, "Balas 7.62mm", InventoryItemType.Ammo, 0.03, 500);
            Registrar(AmmoCaliberPolicy.Caliber12g, "Balas 12g", InventoryItemType.Ammo, 0.04, 500);
            Registrar(AmmoCaliberPolicy.CaliberSniper, "Balas Sniper", InventoryItemType.Ammo, 0.04, 500);
            Registrar(AmmoCaliberPolicy.CaliberHeavy, "Balas Pesada", InventoryItemType.Ammo, 0.15, 200);
            Registrar("weaponparts", "Partes de Arma", InventoryItemType.Material, 0.5, 99);
        }

        public void Registrar(string id, string displayName, InventoryItemType type, double unitKg, int maxStack = 99, string iconFile = null)
        {
            _itemRegistry[id.ToUpperInvariant()] = new InventoryItem(id, displayName, type, unitKg, maxStack, iconFile);
        }

        public bool TryGetItem(string id, out InventoryItem item)
        {
            item = null;
            if (string.IsNullOrEmpty(id)) return false;
            string key = id.ToUpperInvariant();
            if (_itemRegistry.TryGetValue(key, out item)) return true;

            var survival = Survival();
            if (survival == null) return false;

            InventoryItemType type = id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)
                ? InventoryItemType.Weapon
                : id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)
                    ? InventoryItemType.Ammo
                    : survival.IsEquipmentItem(id)
                        ? InventoryItemType.Equipment
                        : InventoryLabels.IsUsable(id)
                            ? InventoryItemType.Consumable
                            : InventoryItemType.Material;
            int maxStack = type == InventoryItemType.Weapon || type == InventoryItemType.Equipment
                ? 1
                : survival.Inventory.MaxPerItem;
            item = new InventoryItem(
                id,
                InventoryLabels.DisplayName(id),
                type,
                InventoryWeight.UnitKg(id),
                maxStack);
            _itemRegistry[key] = item;
            return true;
        }

        public IEnumerable<InventoryItem> AllItems => _itemRegistry.Values;

        private SurvivalManager Survival()
        {
            try
            {
                if (_survivalManager == null)
                    _survivalManager = _context.Services.Resolve<SurvivalManager>();
                return _survivalManager;
            }
            catch
            {
                return null;
            }
        }

        private double CalculateWeight()
        {
            var survival = Survival();
            return survival == null
                ? 0
                : InventoryWeight.TotalKg(survival.Inventory.Counts, survival.EquipmentSlots);
        }

        public int BackpackBonus => Survival()?.BackpackBonus ?? 0;

        public int AddItem(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return 0;
            var survival = Survival();
            if (survival == null || !TryGetItem(itemId, out var item)) return 0;

            int current = survival.Inventory.Get(itemId);
            int maxStack = item.IsWeapon || survival.IsEquipmentItem(itemId)
                ? 1
                : Math.Max(item.MaxStack, survival.Inventory.MaxPerItem);
            int space = maxStack - current;
            if (space <= 0) return 0;

            int add = Math.Min(space, count);
            double newWeight = CurrentWeightKg + item.UnitKg * add;
            if (newWeight > CapacityKg)
            {
                double remainingWeight = CapacityKg - CurrentWeightKg;
                int maxByWeight = item.UnitKg > 0
                    ? (int)(remainingWeight / item.UnitKg)
                    : add;
                if (maxByWeight <= 0) return 0;
                add = Math.Min(add, maxByWeight);
            }

            survival.Inventory.Add(itemId, add);
            _nui.SendInventoryUpdate(ToJson());
            return add;
        }

        public bool RemoveItem(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0) return false;
            var survival = Survival();
            if (survival == null) return false;
            int current = survival.Inventory.Get(itemId);
            if (current < count) return false;
            survival.Inventory.Consume(itemId, count);
            _nui.SendInventoryUpdate(ToJson());
            return true;
        }

        private List<InventorySlot> GetBackpackSlots()
        {
            var slots = new List<InventorySlot>();
            var survival = Survival();
            if (survival == null) return slots;

            int index = 0;
            foreach (var kv in survival.Inventory.Counts.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (kv.Value > 0 && TryGetItem(kv.Key, out var item))
                {
                    if (kv.Value > item.MaxStack)
                        item = new InventoryItem(item.Id, item.DisplayName, item.Type, item.UnitKg, kv.Value, item.IconFile);
                    var slot = new InventorySlot(index++);
                    slot.Set(item, kv.Value);
                    slots.Add(slot);
                }
            }
            return slots;
        }

        private List<InventorySlot> GetHotbarSlots()
        {
            var slots = new List<InventorySlot>(QuickSlotBar.SlotCount);
            var survival = Survival();
            for (int i = 0; i < QuickSlotBar.SlotCount; i++)
            {
                var slot = new InventorySlot(i);
                string itemId = survival?.GetQuickSlotItemId(i);
                int count = !string.IsNullOrEmpty(itemId) ? survival.Inventory.Get(itemId) : 0;
                if (count > 0 && TryGetItem(itemId, out var item))
                {
                    if (count > item.MaxStack)
                        item = new InventoryItem(item.Id, item.DisplayName, item.Type, item.UnitKg, count, item.IconFile);
                    slot.Set(item, count);
                }
                slots.Add(slot);
            }
            return slots;
        }

        public bool EquipItem(string itemId)
        {
            var survival = Survival();
            if (survival == null || string.IsNullOrEmpty(itemId)) return false;
            if (!survival.TryEquipItem(itemId)) return false;
            _nui.SendInventoryUpdate(ToJson());
            return true;
        }

        public bool UnequipItem(int slotIndex)
        {
            var survival = Survival();
            if (survival == null || !survival.TryUnequipItem(slotIndex)) return false;
            _nui.SendInventoryUpdate(ToJson());
            return true;
        }

        public bool IsItemEquipped(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return false;
            foreach (var slot in EquipmentSlots)
                if (!slot.IsEmpty && string.Equals(slot.ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public bool SetHotbar(int slotIndex, string itemId, int count)
        {
            var survival = Survival();
            if (survival == null || string.IsNullOrEmpty(itemId) || count <= 0) return false;
            bool usable = itemId.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)
                || itemId.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)
                || survival.IsEquipmentItem(itemId)
                || InventoryLabels.IsUsable(itemId)
                || itemId.Equals("TENT", StringComparison.OrdinalIgnoreCase)
                || itemId.Equals("WORKBENCH", StringComparison.OrdinalIgnoreCase)
                || itemId.Equals("PARKMETER", StringComparison.OrdinalIgnoreCase);
            if (!usable) return false;
            if (!TryGetItem(itemId, out _)) return false;
            if (survival.Inventory.Get(itemId) < count) return false;
            return survival.SetQuickSlot(slotIndex, itemId);
        }

        public bool ClearHotbar(int slotIndex)
        {
            var survival = Survival();
            return survival != null && survival.ClearQuickSlot(slotIndex);
        }

        public bool UseHotbar(int slotIndex)
        {
            var survival = Survival();
            if (survival == null || !survival.UseQuickSlot(slotIndex, Environment.TickCount)) return false;
            _nui.SendInventoryUpdate(ToJson());
            return true;
        }

        public string ToJson()
        {
            var survival = Survival();
            var sb = new StringBuilder();
            sb.Append("{");

            // Backpack
            sb.Append("\"backpack\":[");
            bool first = true;
            if (survival != null)
            {
                foreach (var kv in survival.Inventory.Counts.OrderBy(entry => entry.Key, StringComparer.OrdinalIgnoreCase))
                {
                    if (kv.Value <= 0 || !TryGetItem(kv.Key, out var item)) continue;
                    if (!first) sb.Append(",");
                    first = false;
                    sb.Append("{");
                    sb.Append("\"id\":\"" + EscapeJson(kv.Key) + "\",");
                    sb.Append("\"name\":\"" + EscapeJson(item.DisplayName) + "\",");
                    sb.Append("\"type\":\"" + item.Type + "\",");
                    sb.Append("\"count\":" + kv.Value + ",");
                    sb.Append("\"weight\":" + item.UnitKg.ToString(System.Globalization.CultureInfo.InvariantCulture) + ",");
                    sb.Append("\"icon\":\"" + EscapeJson(item.IconFile) + "\"");
                    sb.Append("}");
                }
            }
            sb.Append("],");

            // Equipment
            sb.Append("\"equipment\":[");
            first = true;
            int equippedCount = 0;
            var equipment = EquipmentSlots;
            for (int i = 0; i < equipment.Count; i++)
            {
                var slot = equipment[i];
                if (!first) sb.Append(",");
                first = false;
                sb.Append("{");
                sb.Append("\"slot\":" + i + ",");
                sb.Append("\"type\":\"" + slot.Type + "\",");
                if (slot.IsEmpty)
                {
                    sb.Append("\"itemId\":null,");
                    sb.Append("\"itemName\":null,");
                    sb.Append("\"isEmpty\":true");
                }
                else
                {
                    equippedCount++;
                    sb.Append("\"itemId\":\"" + EscapeJson(slot.ItemId) + "\",");
                    TryGetItem(slot.ItemId, out var item);
                    sb.Append("\"itemName\":\"" + EscapeJson(item?.DisplayName ?? "") + "\",");
                    sb.Append("\"isEmpty\":false");
                }
                sb.Append("}");
            }
            sb.Append("],");

            // Hotbar
            sb.Append("\"hotbar\":[");
            first = true;
            foreach (var slot in HotbarSlots)
            {
                if (!first) sb.Append(",");
                first = false;
                sb.Append("{");
                if (slot.IsEmpty)
                {
                    sb.Append("\"itemId\":null,");
                    sb.Append("\"itemName\":null,");
                    sb.Append("\"count\":0,");
                    sb.Append("\"isEmpty\":true");
                }
                else
                {
                    sb.Append("\"itemId\":\"" + EscapeJson(slot.Item.Id) + "\",");
                    sb.Append("\"itemName\":\"" + EscapeJson(slot.Item.DisplayName) + "\",");
                    sb.Append("\"count\":" + slot.Count + ",");
                    sb.Append("\"isEmpty\":false");
                }
                sb.Append("}");
            }
            sb.Append("],");

            sb.Append("\"weightKg\":" + Math.Round(CurrentWeightKg, 2).ToString(System.Globalization.CultureInfo.InvariantCulture) + ",");
            sb.Append("\"capacityKg\":" + Math.Round(CapacityKg, 2).ToString(System.Globalization.CultureInfo.InvariantCulture) + ",");
            sb.Append("\"fraction\":" + Math.Round(WeightFraction, 3).ToString(System.Globalization.CultureInfo.InvariantCulture) + ",");
            sb.Append("\"isOverEncumbered\":" + IsOverEncumbered.ToString().ToLowerInvariant() + ",");
            sb.Append("\"backpackSlots\":" + _backpackCapacitySlots + ",");
            sb.Append("\"equippedCount\":" + equippedCount);
            sb.Append("}");

            return sb.ToString();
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

        private static string EscapeJson(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
        }
    }
}