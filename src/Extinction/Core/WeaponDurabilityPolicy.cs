using System;

namespace Extinction.Core
{
    /// <summary>
    /// Pure durability rules for firearms. No game API; unit-testable.
    /// Durability is 0..100. Each shot wears the weapon down; at 0 the weapon
    /// is unusable until repaired with a GunCleaner plus materials.
    /// </summary>
    public static class WeaponDurabilityPolicy
    {
        /// <summary>Default starting durability for a newly acquired weapon.</summary>
        public const double DefaultDurability = 100.0;

        /// <summary>Durability below which a weapon is considered broken.</summary>
        public const double BrokenThreshold = 0.0;

        /// <summary>Wear per shot for standard firearms (pistols, SMGs, rifles).</summary>
        public const double WearPerShotStandard = 0.05;

        /// <summary>Wear per shot for heavy weapons (LMGs, launchers, shotguns).</summary>
        public const double WearPerShotHeavy = 0.10;

        /// <summary>Durability restored per GunCleaner consumed during repair.</summary>
        public const double RepairPerKit = 25.0;

        /// <summary>Materials consumed per GunCleaner during repair (scrap units).</summary>
        public const int RepairScrapCost = 2;

        /// <summary>Materials consumed per GunCleaner during repair (metal units).</summary>
        public const int RepairMetalCost = 1;

        /// <summary>
        /// Computes wear for a single shot based on weapon class.
        /// Returns wear amount clamped to 0..100.
        /// </summary>
        public static double ComputeWear(string weaponId, double currentDurability, bool isHeavy)
        {
            if (string.IsNullOrEmpty(weaponId)) return 0.0;
            double wear = isHeavy ? WearPerShotHeavy : WearPerShotStandard;
            double next = currentDurability - wear;
            if (next < 0.0) next = 0.0;
            if (next > 100.0) next = 100.0;
            return next;
        }

        /// <summary>
        /// Whether a weapon with the given durability is usable (durability > 0).
        /// </summary>
        public static bool IsUsable(double durability)
        {
            return durability > BrokenThreshold;
        }

        /// <summary>
        /// Computes repair result: how many GunCleaners are needed to reach target
        /// durability, and the resulting durability after consuming available cleaners.
        /// </summary>
        public static RepairResult ComputeRepair(
            double currentDurability,
            int availableCleaners,
            int availableScrap,
            int availableMetal,
            int kitsPerRepair = 1)
        {
            var result = new RepairResult
            {
                CurrentDurability = currentDurability,
                AvailableRepairKits = availableCleaners,
                AvailableScrap = availableScrap,
                AvailableMetal = availableMetal
            };

            if (currentDurability >= 100.0)
            {
                result.Success = true;
                result.ResultingDurability = currentDurability;
                result.KitsConsumed = 0;
                result.ScrapConsumed = 0;
                result.MetalConsumed = 0;
                return result;
            }

            double missing = 100.0 - currentDurability;
            int kitsNeeded = (int)Math.Ceiling(missing / RepairPerKit);
            int kitsAffordable = Math.Min(availableCleaners, kitsNeeded);

            // Material cost scales with cleaners consumed.
            int scrapNeeded = kitsAffordable * RepairScrapCost;
            int metalNeeded = kitsAffordable * RepairMetalCost;

            bool canAfford = availableScrap >= scrapNeeded && availableMetal >= metalNeeded;
            if (!canAfford)
            {
                result.Success = false;
                result.ResultingDurability = currentDurability;
                result.KitsConsumed = 0;
                result.ScrapConsumed = 0;
                result.MetalConsumed = 0;
                result.Message = "Materiais insuficientes para reparo!";
                return result;
            }

            double restored = kitsAffordable * RepairPerKit;
            double newDurability = currentDurability + restored;
            if (newDurability > 100.0) newDurability = 100.0;

            result.Success = true;
            result.ResultingDurability = newDurability;
            result.KitsConsumed = kitsAffordable;
            result.ScrapConsumed = scrapNeeded;
            result.MetalConsumed = metalNeeded;
            result.Message = null;
            return result;
        }
    }

    /// <summary>Outcome of a weapon repair attempt.</summary>
    public sealed class RepairResult
    {
        public double CurrentDurability { get; set; }
        public double ResultingDurability { get; set; }
        public int AvailableRepairKits { get; set; }
        public int AvailableScrap { get; set; }
        public int AvailableMetal { get; set; }
        public int KitsConsumed { get; set; }
        public int ScrapConsumed { get; set; }
        public int MetalConsumed { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; }
    }
}
