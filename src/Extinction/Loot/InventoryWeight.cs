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
        /// <summary>Base capacity in kg before backpack/strength bonuses.</summary>
        public const double BaseCapacityKg = 30.0;

        /// <summary>Extra kg when a backpack is equipped in the character slot (30 + 30 = 60 kg).</summary>
        public const double BackpackEquippedKg = 30.0;

        /// <summary>Extra kg at max Strength (Combat skill level 10 -> +90 kg, reaching 150 kg with backpack).</summary>
        public const double MaxStrengthBonusKg = 90.0;

        /// <summary>Hard cap on carry capacity in kg.</summary>
        public const double MaxCapacityKg = 150.0;

        /// <summary>Extra per-item stack slots when a backpack is equipped.</summary>
        public const int BackpackEquippedBonusSlots = 50;

        /// <summary>Extra kg per backpack bonus point (bonus goes to 200).</summary>
        public const double KgPerBonusPoint = 0.1;

        /// <summary>Fallback unit weight for unlisted ids.</summary>
        public const double DefaultUnitKg = 0.5;

        /// <summary>Unit weight in kg for one unit of the item.</summary>
        public static double UnitKg(string id)
        {
            if (string.IsNullOrEmpty(id)) return 0.0;
            if (id.StartsWith("AMMO:", StringComparison.OrdinalIgnoreCase))
            {
                switch (Core.AmmoCaliberPolicy.NormalizeAmmoId(id).ToUpperInvariant())
                {
                    case Core.AmmoCaliberPolicy.Caliber9mm: return 0.02;
                    case Core.AmmoCaliberPolicy.Caliber45Acp: return 0.02;
                    case Core.AmmoCaliberPolicy.Caliber50Cal: return 0.03;
                    case Core.AmmoCaliberPolicy.Caliber556: return 0.025;
                    case Core.AmmoCaliberPolicy.Caliber762: return 0.03;
                    case Core.AmmoCaliberPolicy.Caliber12g: return 0.04;
                    case Core.AmmoCaliberPolicy.CaliberSniper: return 0.04;
                    case Core.AmmoCaliberPolicy.CaliberHeavy: return 0.15;
                    default: return 0.02;
                }
            }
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
                case "GOLD": return 0.0;
                case "GUNCLEANER": return 0.2;
                case "ELECTRONICS": return 0.3;
                case "PARKMETER": return 4.0;
                case "LOCKPICK": return 0.2;
                case "JERRYCAN": return 1.5;
                case "EMPTYJERRYCAN": return 0.5;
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

        /// <summary>Capacity in kg for the given backpack bonus (without equipped backpack).</summary>
        public static double CapacityKg(int backpackBonus)
        {
            return CapacityKg(backpackBonus, false);
        }

        /// <summary>Extra carry capacity in kg from Strength/Combat skill bonus (0..0.5 -> 0..90 kg).</summary>
        public static double StrengthBonusKg(double strengthSkillBonus)
        {
            if (strengthSkillBonus <= 0) return 0.0;
            double fraction = Math.Min(1.0, strengthSkillBonus / 0.5);
            return fraction * MaxStrengthBonusKg;
        }

        /// <summary>Capacity in kg for the given backpack bonus and equipped backpack slot.</summary>
        public static double CapacityKg(int backpackBonus, bool backpackEquipped)
        {
            return CapacityKg(backpackBonus, backpackEquipped, 0.0);
        }

        /// <summary>Capacity in kg including Strength skill bonus, capped at 150 kg.</summary>
        public static double CapacityKg(int backpackBonus, bool backpackEquipped, double strengthSkillBonus)
        {
            double total = BaseCapacityKg
                + (backpackEquipped ? BackpackEquippedKg : 0.0)
                + Math.Max(0, backpackBonus) * KgPerBonusPoint
                + StrengthBonusKg(strengthSkillBonus);
            return Math.Min(MaxCapacityKg, total);
        }

        /// <summary>Per-item stack limit based on equipped backpack and bonus.</summary>
        public static int MaxPerItem(int baseMaxPerItem, int backpackBonus, bool backpackEquipped)
        {
            return Math.Max(1, baseMaxPerItem + Math.Max(0, backpackBonus)
                + (backpackEquipped ? BackpackEquippedBonusSlots : 0));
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
