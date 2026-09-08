namespace Extinction.Survival
{
    public static class PlayerInfectionPolicy
    {
        public static bool ShouldGrantImmunity(double roll, double immunityChance, bool isImmune, InfectionStage stage)
        {
            if (isImmune || stage != InfectionStage.None) return false;
            if (immunityChance <= 0) return false;
            if (immunityChance >= 1) return true;
            return roll < immunityChance;
        }

        public static bool ShouldInfect(double roll, double infectionChance, bool isImmune, InfectionStage stage)
        {
            if (isImmune || stage != InfectionStage.None) return false;
            if (infectionChance <= 0) return false;
            if (infectionChance >= 1) return true;
            return roll < infectionChance;
        }

        public static InfectionStage NextStage(InfectionStage current)
        {
            switch (current)
            {
                case InfectionStage.Exposed: return InfectionStage.Incubating;
                case InfectionStage.Incubating: return InfectionStage.Symptomatic;
                case InfectionStage.Symptomatic: return InfectionStage.Critical;
                default: return current;
            }
        }

        public static long StageDurationMs(InfectionStage stage, long exposedMs, long incubatingMs, long symptomaticMs)
        {
            switch (stage)
            {
                case InfectionStage.Exposed: return exposedMs;
                case InfectionStage.Incubating: return incubatingMs;
                case InfectionStage.Symptomatic: return symptomaticMs;
                default: return 0;
            }
        }

        public static double StageDamagePerSec(InfectionStage stage, double symptomaticDmg, double criticalDmg)
        {
            switch (stage)
            {
                case InfectionStage.Symptomatic: return symptomaticDmg;
                case InfectionStage.Critical: return criticalDmg;
                default: return 0;
            }
        }

        public static double StageFraction(InfectionStage stage)
        {
            switch (stage)
            {
                case InfectionStage.Exposed: return 0.8;
                case InfectionStage.Incubating: return 0.55;
                case InfectionStage.Symptomatic: return 0.35;
                case InfectionStage.Critical: return 0.1;
                default: return 1.0;
            }
        }

        public static bool ShouldLockSprint(double fatigue, double threshold, InfectionStage stage, bool criticalBlocksSprint)
        {
            if (fatigue >= threshold) return true;
            return criticalBlocksSprint && stage == InfectionStage.Critical;
        }
    }
}
