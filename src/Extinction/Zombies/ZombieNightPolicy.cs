namespace Extinction.Zombies
{
    public static class ZombieNightPolicy
    {
        public static bool IsNight(float hour)
        {
            return hour >= 20f || hour < 4f;
        }

        public static double RunnerMultiplier(float hour, double nightWeight)
        {
            if (nightWeight < 1.0) nightWeight = 1.0;
            return IsNight(hour) ? nightWeight : 1.0;
        }

        /// <summary>Generic night factor: nightMult at night, 1 by day (floor 1).</summary>
        public static double NightFactor(float hour, double nightMult)
        {
            if (nightMult < 1.0) nightMult = 1.0;
            return IsNight(hour) ? nightMult : 1.0;
        }

        /// <summary>Base chance scaled by the night factor, clamped to 0..1.</summary>
        public static double EffectiveChance(double baseChance, float hour, double nightMult)
        {
            if (baseChance <= 0.0) return 0.0;
            if (baseChance >= 1.0) return 1.0;
            double scaled = baseChance * NightFactor(hour, nightMult);
            if (scaled > 1.0) scaled = 1.0;
            return scaled;
        }
    }
}
