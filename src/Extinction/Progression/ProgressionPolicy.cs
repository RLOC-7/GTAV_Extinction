using System;

namespace Extinction.Progression
{
    public sealed class ProgressionConfig
    {
        public int XpBase = 100;
        public double XpExponent = 1.5;
        public int SkillMax = 10;
        public double SkillStep = 0.05;
        public double DifficultyScale = 0.06;
        public double DifficultyCap = 0.6;
        public int XpWalker = 10;
        public int XpRunner = 15;
        public int XpBrute = 25;
        public int XpSoldier = 20;
        public int XpScreamer = 12;
        public int XpLoot = 5;
        public int XpCraft = 8;
        public int XpDiscovery = 25;
        public int XpRescue = 40;
        public int XpSurvivalPerMin = 10;
    }

    public static class ProgressionPolicy
    {
        public static int XpForLevel(int level, int xpBase, double xpExponent)
        {
            if (level < 1) level = 1;
            if (xpBase <= 0) xpBase = 100;
            if (xpExponent <= 0) xpExponent = 1.5;
            return Math.Max(1, (int)Math.Round(xpBase * Math.Pow(level, xpExponent)));
        }

        public static int AddXp(ProgressionState state, ProgressionConfig config, int amount)
        {
            if (state == null || config == null || amount <= 0) return 0;
            try
            {
                checked
                {
                    state.TotalXp += amount;
                    state.XpIntoLevel += amount;
                }
            }
            catch (OverflowException)
            {
                // Saturate instead of wrapping negative (debug-grant abuse).
                state.TotalXp = int.MaxValue;
                state.XpIntoLevel = int.MaxValue;
            }
            int gained = 0;
            while (state.XpIntoLevel >= XpForLevel(state.Level, config.XpBase, config.XpExponent))
            {
                state.XpIntoLevel -= XpForLevel(state.Level, config.XpBase, config.XpExponent);
                state.Level++;
                state.FreePoints++;
                gained++;
                if (gained > 100) break;
            }
            return gained;
        }

        public static bool SpendPoint(ProgressionState state, ProgressionConfig config, SkillId skill)
        {
            if (state == null || config == null || state.FreePoints <= 0) return false;
            string key = skill.ToString();
            state.Skills.TryGetValue(key, out var current);
            if (current >= config.SkillMax) return false;
            state.Skills[key] = current + 1;
            state.FreePoints--;
            return true;
        }

        public static double SkillBonus(ProgressionState state, ProgressionConfig config, SkillId skill)
        {
            if (state == null || config == null) return 0;
            state.Skills.TryGetValue(skill.ToString(), out var points);
            return Math.Max(0, points) * config.SkillStep;
        }

        public static double ScavengingBonusRollChance(double skillBonus)
        {
            return Math.Max(0.0, Math.Min(1.0, skillBonus * 2.0));
        }

        public static double DifficultyMultiplier(int level, double scale, double cap)
        {
            if (level < 1) level = 1;
            double bonus = Math.Max(0, scale) * (level - 1);
            return 1.0 + Math.Min(Math.Max(0, cap), bonus);
        }

        public static int XpForKill(ProgressionConfig config, string zombieType)
        {
            if (config == null || string.IsNullOrEmpty(zombieType)) return 0;
            switch (zombieType.Trim().ToUpperInvariant())
            {
                case "RUNNER": return config.XpRunner;
                case "BRUTE": return config.XpBrute;
                case "SOLDIER": return config.XpSoldier;
                case "SCREAMER": return config.XpScreamer;
                case "WALKER": return config.XpWalker;
                default: return 0;
            }
        }

        public static bool ShouldGrantKillXp(bool isDebugSpawn, bool killerIsPlayer)
        {
            return killerIsPlayer && !isDebugSpawn;
        }

        /// <summary>Snapshot of the current level XP progress (fraction clamped 0..1).</summary>
        public static LevelProgress GetLevelProgress(ProgressionState state, ProgressionConfig config)
        {
            int level = state != null ? Math.Max(1, state.Level) : 1;
            int into = state != null ? Math.Max(0, state.XpIntoLevel) : 0;
            int xpBase = config != null ? config.XpBase : 100;
            double xpExponent = config != null ? config.XpExponent : 1.5;
            int needed = XpForLevel(level, xpBase, xpExponent);
            double fraction = needed > 0 ? Math.Max(0.0, Math.Min(1.0, (double)into / needed)) : 0.0;
            return new LevelProgress { Level = level, Into = into, Needed = needed, Fraction = fraction };
        }

        public struct LevelProgress
        {
            public int Level;
            public int Into;
            public int Needed;
            public double Fraction;
        }
    }
}
