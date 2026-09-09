using System;

namespace Extinction.Survival
{
    public static class SurvivalPolicy
    {
        public static void ApplyDrains(SurvivalStats stats, SurvivalConfig config, double deltaSec, bool isMoving, bool isSprinting, bool isWalking = false, bool isRunning = false, InfectionStage infectionStage = InfectionStage.None, double drainScale = 1.0)
        {
            if (stats == null || config == null || deltaSec <= 0) return;
            if (!config.Enabled) return;
            if (drainScale < 0) drainScale = 0;

            stats.Hunger -= config.HungerDrainPerSec * deltaSec * drainScale;
            stats.Thirst -= config.ThirstDrainPerSec * deltaSec * drainScale;

            if (isSprinting)
            {
                double gain = config.FatigueGainPerSecSprinting;
                if (infectionStage == InfectionStage.Symptomatic || infectionStage == InfectionStage.Critical)
                    gain *= config.SymptomaticFatigueMultiplier;
                stats.Fatigue += gain * deltaSec;
            }
            else if (!isMoving)
                stats.Fatigue -= config.FatigueRecoveryPerSecIdle * deltaSec;
            else if (isWalking)
                stats.Fatigue -= config.FatigueRecoveryPerSecWalking * deltaSec;
            else if (isRunning)
                stats.Fatigue -= config.FatigueRecoveryPerSecRunning * deltaSec;
            else
                stats.Fatigue -= config.FatigueRecoveryPerSecRunning * deltaSec;

            stats.Clamp();
        }

        public static double ComputeDamagePerSec(SurvivalStats stats, SurvivalConfig config)
        {
            return ComputeDamagePerSec(stats, config, FatigueMode.Custom);
        }

        public static double ComputeDamagePerSec(SurvivalStats stats, SurvivalConfig config, FatigueMode mode)
        {
            if (stats == null || config == null || !config.Enabled) return 0;
            double dmg = 0;
            if (stats.Hunger <= 0) dmg += config.StarvationDamagePerSec;
            if (stats.Thirst <= 0) dmg += config.DehydrationDamagePerSec;
            if (mode != FatigueMode.Native && stats.Fatigue >= config.ExhaustionThreshold) dmg += config.ExhaustionDamagePerSec;
            return dmg;
        }

        public static bool IsStarving(SurvivalStats stats) => stats != null && stats.Hunger <= 0;
        public static bool IsDehydrated(SurvivalStats stats) => stats != null && stats.Thirst <= 0;
        public static bool IsExhausted(SurvivalStats stats, SurvivalConfig config) => stats != null && config != null && stats.Fatigue >= config.ExhaustionThreshold;

        public static int HealAmount(int maxHealth, double percent)
        {
            if (maxHealth <= 0 || percent <= 0) return 0;
            return Math.Max(1, (int)Math.Round(maxHealth * percent / 100.0));
        }

        public static double NormalizeNativeStamina(double nativeStamina)
        {
            if (double.IsNaN(nativeStamina) || double.IsInfinity(nativeStamina)) return nativeStamina;
            if (nativeStamina < 0) return 0;
            if (nativeStamina > 0 && nativeStamina <= 1.0) return nativeStamina * 100.0;
            if (nativeStamina > 100) return 100;
            return nativeStamina;
        }

        public static double ResolveFatigue(FatigueMode mode, double nativeStamina, double customFatigue)
        {
            if (mode == FatigueMode.Custom) return SurvivalStats.Clamp01(customFatigue);
            if (double.IsNaN(nativeStamina) || double.IsInfinity(nativeStamina)) return SurvivalStats.Clamp01(customFatigue);
            return SurvivalStats.Clamp01(100.0 - NormalizeNativeStamina(nativeStamina));
        }
    }
}
