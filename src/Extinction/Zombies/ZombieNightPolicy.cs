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
    }
}
