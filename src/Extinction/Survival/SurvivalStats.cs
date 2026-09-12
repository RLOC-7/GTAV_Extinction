using System;
using System.Collections.Generic;

namespace Extinction.Survival
{
    public sealed class SurvivalStats
    {
        public double Hunger { get; set; } = 100.0;
        public double Thirst { get; set; } = 100.0;
        public double Fatigue { get; set; } = 0.0;
        public double Blood { get; set; } = 100.0;

        public List<long> BleedExpiries { get; } = new List<long>();

        public int BleedStacks => BleedExpiries.Count;

        public InfectionStage InfectionStage { get; set; } = InfectionStage.None;

        public long InfectionStageUntilMs { get; set; }

        public bool IsImmune { get; set; }

        public static double Clamp01(double v)
        {
            if (v < 0) return 0;
            if (v > 100) return 100;
            return v;
        }

        public void Clamp()
        {
            Hunger = Clamp01(Hunger);
            Thirst = Clamp01(Thirst);
            Fatigue = Clamp01(Fatigue);
            Blood = Clamp01(Blood);
        }

        public void ClearAfflictions()
        {
            BleedExpiries.Clear();
            InfectionStage = InfectionStage.None;
            InfectionStageUntilMs = 0;
            IsImmune = false;
        }

        public SurvivalStats Clone()
        {
            var clone = new SurvivalStats
            {
                Hunger = Hunger,
                Thirst = Thirst,
                Fatigue = Fatigue,
                Blood = Blood,
                InfectionStage = InfectionStage,
                InfectionStageUntilMs = InfectionStageUntilMs,
                IsImmune = IsImmune
            };
            clone.BleedExpiries.AddRange(BleedExpiries);
            return clone;
        }
    }
}
