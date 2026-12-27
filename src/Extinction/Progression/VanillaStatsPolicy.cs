using System;
using Extinction.Core;

namespace Extinction.Progression
{
    public enum VanillaStatType
    {
        None = 0,
        Stamina = 1,
        Shooting = 2,
        Strength = 3,
        Stealth = 4,
        Driving = 5,
        Flying = 6,
        LungCapacity = 7
    }

    /// <summary>
    /// Pure mapping between Extinction skills, GTA V vanilla character stats
    /// (SP0_/SP1_/SP2_/MP0_), and sensory/survival buff curves.
    /// No GTA runtime calls; fully unit-testable.
    /// </summary>
    public static class VanillaStatsPolicy
    {
        public static VanillaStatType StatFor(SkillId skill)
        {
            switch (skill)
            {
                case SkillId.Combat: return VanillaStatType.Strength;
                case SkillId.Survival: return VanillaStatType.Stamina;
                case SkillId.Stealth: return VanillaStatType.Stealth;
                case SkillId.Shooting: return VanillaStatType.Shooting;
                case SkillId.Driving: return VanillaStatType.Driving;
                case SkillId.Flying: return VanillaStatType.Flying;
                case SkillId.LungCapacity: return VanillaStatType.LungCapacity;
                default: return VanillaStatType.None;
            }
        }

        public static bool IsVanillaBacked(SkillId skill)
        {
            return StatFor(skill) != VanillaStatType.None;
        }

        public static string StatName(PlayerPedKind kind, VanillaStatType stat)
        {
            string prefix;
            switch (kind)
            {
                case PlayerPedKind.Michael: prefix = "SP0_"; break;
                case PlayerPedKind.Franklin: prefix = "SP1_"; break;
                case PlayerPedKind.Trevor: prefix = "SP2_"; break;
                case PlayerPedKind.Freemode: prefix = "MP0_"; break;
                default: return null;
            }

            switch (stat)
            {
                case VanillaStatType.Stamina: return prefix + "STAMINA";
                case VanillaStatType.Shooting: return prefix + "SHOOTING_ABILITY";
                case VanillaStatType.Strength: return prefix + "STRENGTH";
                case VanillaStatType.Stealth: return prefix + "STEALTH_ABILITY";
                case VanillaStatType.Driving: return prefix + "DRIVING_ABILITY";
                case VanillaStatType.Flying: return prefix + "FLYING_ABILITY";
                case VanillaStatType.LungCapacity: return prefix + "LUNG_CAPACITY";
                default: return null;
            }
        }

        /// <summary>
        /// Converts skill points (0..skillMax) to a 0..100 vanilla stat floor.
        /// Never exceeds 100 or drops below 0.
        /// </summary>
        public static int TargetStatValue(int points, int skillMax)
        {
            if (points <= 0 || skillMax <= 0) return 0;
            int value = (int)Math.Round(points * 100.0 / skillMax);
            if (value < 0) return 0;
            if (value > 100) return 100;
            return value;
        }

        /// <summary>
        /// Returns the stat value to apply without ever lowering a higher
        /// vanilla stat already earned by the player in-game.
        /// </summary>
        public static int MergeVanillaStat(int currentVanilla, int skillTarget)
        {
            int cur = Math.Max(0, Math.Min(100, currentVanilla));
            int tgt = Math.Max(0, Math.Min(100, skillTarget));
            return Math.Max(cur, tgt);
        }

        /// <summary>
        /// Sentido Agucado: radius (meters) at which nearby zombies appear on
        /// the radar even when global hunter blips are disabled.
        /// </summary>
        public static float SenseRevealRadius(int points, int skillMax)
        {
            if (points <= 0 || skillMax <= 0) return 0f;
            float t = Math.Min(1f, (float)points / skillMax);
            return 20f + 70f * t; // 27m at lvl 1 -> 90m at max
        }

        /// <summary>
        /// Olfato/Coleta: radius (meters) for subtle 3D highlights on unlooted
        /// corpses and loot spots nearby.
        /// </summary>
        public static float LootSenseRadius(int points, int skillMax)
        {
            if (points <= 0 || skillMax <= 0) return 0f;
            float t = Math.Min(1f, (float)points / skillMax);
            return 10f + 25f * t; // 12.5m at lvl 1 -> 35m at max
        }

        /// <summary>
        /// Tolerancia/Medicina: multiplier applied to zombie bite infection
        /// chance (1.0 at level 0, down to 0.5 at max bonus 0.5).
        /// </summary>
        public static double InfectionChanceScale(double medicalSkillBonus)
        {
            if (medicalSkillBonus <= 0) return 1.0;
            return Math.Max(0.4, 1.0 - medicalSkillBonus);
        }

        /// <summary>
        /// Tolerancia/Medicina: multiplier applied to zombie bite bleed chance.
        /// </summary>
        public static double BleedChanceScale(double medicalSkillBonus)
        {
            if (medicalSkillBonus <= 0) return 1.0;
            return Math.Max(0.4, 1.0 - medicalSkillBonus * 0.8);
        }
    }
}
