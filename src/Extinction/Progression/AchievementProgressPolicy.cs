using System;

namespace Extinction.Progression
{
    public struct AchievementProgress
    {
        public int Current { get; }
        public int Target { get; }
        public double Fraction => Target > 0 ? (double)Current / Target : 0.0;

        public AchievementProgress(int current, int target)
        {
            Target = Math.Max(1, target);
            Current = Math.Max(0, Math.Min(Target, current));
        }
    }

    public static class AchievementProgressPolicy
    {
        public static AchievementProgress Get(string achievementId, ProgressionState state, int followerCount, int shelterLevel)
        {
            if (string.IsNullOrWhiteSpace(achievementId))
                return new AchievementProgress(0, 1);

            int current;
            int target;
            switch (achievementId.Trim().ToLowerInvariant())
            {
                case "first_blood":
                    current = state?.Kills ?? 0;
                    target = 1;
                    break;
                case "kills_25":
                    current = state?.Kills ?? 0;
                    target = 25;
                    break;
                case "kills_100":
                    current = state?.Kills ?? 0;
                    target = 100;
                    break;
                case "kills_500":
                    current = state?.Kills ?? 0;
                    target = 500;
                    break;
                case "first_loot":
                    current = state?.Loots ?? 0;
                    target = 1;
                    break;
                case "first_craft":
                    current = state?.Crafts ?? 0;
                    target = 1;
                    break;
                case "first_rescue":
                    current = state?.Rescues ?? 0;
                    target = 1;
                    break;
                case "level_10":
                    current = state?.Level ?? 1;
                    target = 10;
                    break;
                case "full_party":
                    current = followerCount;
                    target = 8;
                    break;
                case "fortified":
                    current = shelterLevel;
                    target = 4;
                    break;
                case "extreme_zone":
                case "safe_haven":
                    current = state != null && state.Achievements.ContainsKey(achievementId.Trim()) ? 1 : 0;
                    target = 1;
                    break;
                default:
                    current = 0;
                    target = 1;
                    break;
            }

            return new AchievementProgress(current, target);
        }
    }
}
