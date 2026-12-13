using System;

namespace Extinction.Progression
{
    /// <summary>
    /// Kill-XP scaling by zone threat (GTA-free so xUnit can cover it).
    /// Rewards hunting in dangerous ground: Wilderness/Low/Medium/Safe pay
    /// base, High +25%, Extreme +50%.
    /// </summary>
    public static class ThreatXpPolicy
    {
        public static double MultiplierForThreat(string threatName, bool inZone)
        {
            if (!inZone || string.IsNullOrEmpty(threatName)) return 1.0;
            switch (threatName.Trim().ToUpperInvariant())
            {
                case "EXTREME": return 1.5;
                case "HIGH": return 1.25;
                default: return 1.0;
            }
        }

        public static int ScaleXp(int baseXp, double multiplier)
        {
            if (baseXp <= 0) return 0;
            if (multiplier <= 0) multiplier = 1.0;
            return Math.Max(1, (int)Math.Round(baseXp * multiplier));
        }
    }
}
