namespace Extinction.Survival
{
    public static class BloodPolicy
    {
        public static bool ShouldDrainHealth(double blood, double threshold)
        {
            return blood < threshold;
        }

        public static bool ShouldLockSprint(double blood, double threshold)
        {
            return blood < threshold;
        }
    }
}
