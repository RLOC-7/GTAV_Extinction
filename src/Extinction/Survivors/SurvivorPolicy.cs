namespace Extinction.Survivors
{
    public static class SurvivorPolicy
    {
        public static bool ShouldRecruit(int followerCount, int maxFollowers, SurvivorFaction faction, bool isFollower, SurvivorType type = SurvivorType.Civilian)
        {
            if (isFollower) return false;
            if (faction == SurvivorFaction.Hostile) return false;
            if (type == SurvivorType.Trader) return false;
            if (maxFollowers <= 0) return false;
            return followerCount < maxFollowers;
        }

        public static bool CanAfford(int gold, int price)
        {
            return price <= 0 || gold >= price;
        }
    }
}
