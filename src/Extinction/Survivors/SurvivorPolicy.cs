namespace Extinction.Survivors
{
    public static class SurvivorPolicy
    {
        public static bool ShouldRecruit(int followerCount, int maxFollowers, SurvivorFaction faction, bool isFollower, SurvivorType type = SurvivorType.Civilian)
        {
            if (isFollower) return false;
            return RecruitBlockReason(followerCount, maxFollowers, faction, type) == null;
        }

        /// <summary>Why recruitment fails, or null when it can proceed. Pure.</summary>
        public static string RecruitBlockReason(int followerCount, int maxFollowers, SurvivorFaction faction, SurvivorType type = SurvivorType.Civilian)
        {
            if (faction == SurvivorFaction.Hostile) return "Facção hostil!";
            if (type == SurvivorType.Trader) return "É trader";
            if (maxFollowers <= 0 || followerCount >= maxFollowers) return "Grupo cheio";
            return null;
        }

        public static bool CanAfford(int gold, int price)
        {
            return price <= 0 || gold >= price;
        }

        /// <summary>Regroup ring spot around the player for follower index/total. Pure.</summary>
        public static Core.WorldPosition RegroupSpot(double playerX, double playerY, double playerZ, int index, int total, float radius)
        {
            if (total < 1) total = 1;
            if (radius < 1f) radius = 1f;
            double angle = (2.0 * System.Math.PI * index) / total;
            return new Core.WorldPosition(
                (float)(playerX + System.Math.Cos(angle) * radius),
                (float)(playerY + System.Math.Sin(angle) * radius),
                (float)playerZ);
        }
    }
}
