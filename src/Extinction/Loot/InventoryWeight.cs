using System;
using System.Collections.Generic;

namespace Extinction.Loot
{
    /// <summary>
    /// Pure weight model for the backpack weight bar. Unit weights are
    /// bar turns red when overloaded and is used by pickup-capacity checks.
    /// No game API; fully unit-testable.
    /// </summary>
    public static class InventoryWeight
    {
        /// <summary>Base capacity in kg before backpack bonuses.</summary>
        public const double BaseCapacityKg = 30.0;

        /// <summary>Extra kg per backpack bonus point (bonus goes to 200).</summary>
        public const double KgPerBonusPoint = 0.1;

        /// <summary>Fallback unit weight for unlisted ids.</summary>
        public const double DefaultUnitKg = 0.5;

        /// <summary>Unit weight in kg for one unit of the item.</summary>
        public static double UnitKg(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0.0;
            if (id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase)) return 0.02;
            if (id.StartsWith("WEAPON_", StringComparison.OrdinalIgnoreCase)) return 3.0;
            switch (id.ToUpperInvariant())
            {
                case "BANDAGE": return 0.2;
                case "ANTIBIOTIC": return 0.1;
                case "CANNEDFOOD": return 0.5;
                case "WATERBOTTLE": return 0.5;
                case "DIRTYWATER": return 0.5;
                case "MORPHINE": return 0.1;
                case "MEDKIT": return 2.0;
                case "SUPPRESSOR": return 0.3;
                case "BACKPACK": return 1.0;
                case "VEST": return 3.0;
                case "SALINEBAG": return 0.5;
                case "IRONTABLETS": return 0.1;
                case "CLOTH": return 0.2;
                case "SCRAP": return 0.8;
                case "METAL": return 1.5;
                case "PLANK": return 1.2;
                case "TENT": return 3.0;
                case "WORKBENCH": return 4.0;
                case "ROPE": return 0.4;
                case "CANVAS": return 1.0;
                case "CARBONFIBER": return 0.5;
                case "DUCTTAPE": return 0.2;
                case "EMPTYBOTTLE": return 0.2;
                case "CHLORINE": return 0.3;
                case "GOLD": return 0.05;
                case "ELECTRONICS": return 0.3;
                case "PARKMETER": return 4.0;
                case "LOCKPICK": return 0.2;
                case "JERRYCAN": return 1.5;
                case "NAILS": return 0.05;
                case "BARBEDWIRE": return 0.6;
                default:
                    if (id.StartsWith("BUILD_", StringComparison.OrdinalIgnoreCase)) return 2.5;
                    return DefaultUnitKg;
            }
        }

        /// <summary>Total carried weight in kg.</summary>
        public static double TotalKg(IReadOnlyDictionary<string, int> counts)
        {
            if (counts == null) return 0.0;
            double total = 0.0;
            foreach (var kv in counts)
            {
                if (kv.Value > 0) total += kv.Value * UnitKg(kv.Key);
            }
            return total;
        }

        /// <summary>Total carried weight including items moved to equipment slots.</summary>
        public static double TotalKg(IReadOnlyDictionary<string, int> counts, IReadOnlyList<EquipmentSlot> equipment)
        {
            double total = TotalKg(counts);
            if (equipment == null) return total;
            foreach (var slot in equipment)
                if (slot != null && !slot.IsEmpty) total += UnitKg(slot.ItemId);
            return total;
        }

        /// <summary>Capacity in kg for the given backpack bonus.</summary>
        public static double CapacityKg(int backpackBonus)
        {
            return BaseCapacityKg + Math.Max(0, backpackBonus) * KgPerBonusPoint;
        }

        /// <summary>Load fraction 0..1 (may exceed 1 when overloaded).</summary>
        public static double Fraction(double totalKg, double capacityKg)
        {
            if (capacityKg <= 0) return 0.0;
            double f = totalKg / capacityKg;
            return f < 0 ? 0 : f;
        }
    }
}
